using System.Text.Json.Nodes;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>set_rules: betoni, çeliku, vlerat që llogariten dhe gabimet e shkrimit.</summary>
public class RulesPatchTests
{
    static (Urim? Rules, string Error) Do(string json, Urim? now = null) => RulesPatch.Apply(now ?? new Urim(), (JsonObject)JsonNode.Parse(json)!);

    [Theory, InlineData("C35/45", "C35/45"), InlineData("c 35/45", "C35/45"), InlineData("C35", "C35/45"), InlineData("40", "C40/50")]
    public void Concrete_is_accepted_although_the_rules_leave_it_to_the_model(string given, string cls)
    {
        Assert.Null(new Urim().Concrete);
        var (r, err) = Do($$"""{"class":"DCH","concrete":"{{given}}"}"""); Assert.Equal("", err); Assert.Equal(cls, r!.Concrete); Assert.Equal(Eurocode.Fck(cls), r.Fck); Assert.Equal(Ductility.DCH, r.Class);
        // bosh ose null: përsëri si te modeli; rregullat e tjera mbeten
        foreach (var none in new[] { "\"\"", "null" }) { var (b, e2) = Do($$"""{"concrete":{{none}}}""", r); Assert.Equal("", e2); Assert.Null(b!.Concrete); Assert.Equal(Ductility.DCH, b.Class); }
    }

    [Theory, InlineData("""{"concrete":"C31/38"}""", "C30/37"), InlineData("""{"concrete":"C35/40"}""", "C35/45"), InlineData("""{"steel":"B800"}""", "B500C"), InlineData("""{"fck":40}""", "concrete"), InlineData("""{"fyd":435}""", "steel"), InlineData("""{"concret":"C30/37"}""", "concrete"), InlineData("""{"lapfac":1}""", "get_rules"), InlineData("""{"columnDia":"x"}""", "nuk lexohet"), InlineData("{}", "rules")]
    public void What_cannot_be_used_is_refused_with_the_right_hint(string json, string hint)
    {
        var (r, err) = Do(json); Assert.Null(r); Assert.Contains(hint, err);
    }

    [Fact]
    public void Steel_and_numbers_are_read()
    {
        var (r, err) = Do("""{"Steel":"b450c","columnDia":[16,20]}"""); Assert.Equal("", err); Assert.Equal("B450C", r!.Steel); Assert.Equal(450, r.Fyk); Assert.Equal(new[] { 16, 20 }, r.ColumnDia);
        Assert.Equal("B500C", Do("""{"steel":"500"}""").Rules!.Steel); Assert.Equal("B500B", Do("""{"steel":"500B"}""").Rules!.Steel);
    }

    [Fact]
    public void The_list_shows_the_concrete_also_when_nobody_has_set_it() => Assert.True(RulesPatch.Json(new Urim()).ContainsKey("concrete"));

    [Fact]
    public void The_new_concrete_reaches_the_project_and_its_notes()
    {
        var p = Demo.Build(2); string was = p.Info.Concrete;
        Pipeline.Detail(p, new Urim(), new List<string>()); Assert.Equal(was, p.Info.Concrete); Assert.NotEqual("C50/60", was);
        var (r, _) = Do("""{"concrete":"C50/60"}"""); var q = Demo.Build(2); Pipeline.Detail(q, r!, new List<string>());
        Assert.Equal("C50/60", q.Info.Concrete); Assert.Equal(50, new Urim().For(q.Info).Fck);
        // mbivendosje më të shkurtra me beton më të fortë
        Assert.True(new Urim().For(q.Info).WallLap(20) < new Urim().For(p.Info).WallLap(20));
    }
}
