using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>"Kopjo armimin te…" i kolonave: armimi i katit (ose i gjithë kolonës, kat për kat) vihet te kolona të tjera me të njëjtin seksion.</summary>
public class ColumnCopyTests
{
    static readonly Urim R = new();
    static readonly Lazy<VkProject> Towers = new(() => { var p = Demo.Towers(); Pipeline.Detail(p, R, new List<string>(), new ManualFile()); return p; });
    static VkProject Project() => RebarEditor.Clone(Towers.Value, chosen: true);
    static List<ColumnStack> Stacks(VkProject p) { var s = Columns.Stacks(p, R.For(p.Info)); Columns.Group(s); return s; }
    static EditSession Session(VkProject p, string mark, int storey) => RebarEditor.Open(p, R, $"kolonë:{Stacks(p).First(s => s.Mark == mark).Storeys[storey].Col.Id}")!;
    static string Bars(Storey t) => string.Join(" ", t.Long.GroupBy(x => x.Dia).Select(g => $"{g.Key:0}x{g.Sum(x => x.Count)}").Concat(t.Stirrups.GroupBy(x => (x.Dia, S: Math.Round(x.Spacing))).Select(g => $"S{g.Key.Dia:0}x{g.Sum(x => x.Count)}/{g.Key.S:0}")).OrderBy(x => x, StringComparer.Ordinal));
    static ColumnBench Bench(EditSession es) => ColumnBench.Of(es, R)!;

    [Fact]
    public void Lista_ka_vetem_kolona_me_te_njejtin_seksion_dhe_jo_veten()
    {
        var p = Project(); var b = Bench(Session(p, "K1", 1)); var (fit, others) = b.Targets(); var all = Stacks(p); Assert.NotEmpty(fit); Assert.True(others > 0);
        Assert.All(fit.SelectMany(t => t.Axes), a => { var s = all.First(x => x.Where == a); Assert.NotEqual(b.S.Where, a); Assert.Equal(b.Sec.Key, s.Storeys.First(t => t.BaseName == b.St.BaseName).Sec.Key); });
        Assert.Equal(all.Count - 1, fit.Sum(t => t.Axes.Count) + others); int one = fit.Sum(t => t.Axes.Count); b.WholeType = true; Assert.Equal(one - (b.Copies - 1), b.Targets().Fit.Sum(t => t.Axes.Count));
    }

    [Fact]
    public void Kati_i_kopjuar_del_si_ai_i_hapur_dhe_katet_e_tjera_nuk_ndryshojne()
    {
        var p = Project(); var es = Session(p, "K1", 1); es.Set("gjatësor", "4x4Ø20"); var b = Bench(es); var before = System.Text.Json.JsonSerializer.Serialize(b.P, VkJson.Options);
        var t = b.Targets().Fit.First(x => x.Mark != "K1" && b.TryOn(x).Status == Status.Ok); Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(b.P, VkJson.Options)); string axis = t.Axes[0]; var was = Stacks(p).First(s => s.Where == axis).Storeys.Select(Bars).ToList();
        b.CopyTo(new[] { t }); Assert.Equal(t.Axes, b.Also); Assert.True(b.CanUndo); es.Update(b.Values); var ids = es.ApplyTo(p, new List<string>())!; var now = Stacks(p); var src = now.First(s => s.Where == b.S.Where); var dst = now.First(s => s.Where == axis);
        Assert.Contains("20x12", Bars(dst.Storeys[1])); Assert.Equal(Bars(src.Storeys[1]), Bars(dst.Storeys[1])); Assert.Contains(dst.Storeys[1].Col.Id, ids); Assert.Equal(was.Skip(3), dst.Storeys.Skip(3).Select(Bars)); Assert.Equal(src.Storeys.Skip(2).Select(Bars), dst.Storeys.Skip(2).Select(Bars));
        Assert.All(Checker.Run(p, R, Cat.Column, new HashSet<string> { dst.Storeys[1].Col.Id }), c => Assert.NotEqual(Status.Fail, c.Status));
    }

    [Fact]
    public void Gjithe_kolona_kopjohet_kat_per_kat_edhe_pa_ndryshime_me_dore()
    {
        var one = Project(); var es = Session(one, "K1", 1); var b = Bench(es); b.Scope = EditSession.ColAll; var t = b.Targets().Fit[0]; b.CopyTo(new[] { t }); es.Update(b.Values); es.ApplyTo(one, new List<string>());
        var now = Stacks(one); var src = now.First(s => s.Where == b.S.Where); Assert.True(src.Storeys.Select(Bars).Distinct().Count() > 1);
        // asnjë kat i kopjuar nuk ka formë stafash të caktuar me dorë: stafat dalin njësoj, sepse shufrat janë të njëjta
        foreach (var a in t.Axes) { var dst = now.First(s => s.Where == a); for (int i = 0; i < src.Storeys.Count; i++) Assert.Equal(Bars(src.Storeys[i]), Bars(dst.Storeys[i])); }
    }

    [Fact]
    public void Kopjimi_hiqet_zbrapset_dhe_ndjek_kolonen_te_kati_tjeter()
    {
        var p = Project(); var es = Session(p, "K1", 1); es.Set("gjatësor", "4x4Ø20"); var b = Bench(es); var t = b.Targets().Fit[0]; b.CopyTo(new[] { t }); Assert.NotEmpty(b.Also); b.CopyTo(Array.Empty<ColumnTarget>()); Assert.Empty(b.Also); b.Undo(); Assert.NotEmpty(b.Also);
        b.FromPanel(new Dictionary<string, string> { ["gjatësor"] = "4x4Ø22" }); Assert.NotEmpty(b.Also); es.Update(b.Values); var carry = es.Carry()!; Assert.All(t.Axes, a => Assert.Contains(a, carry.Axes));
        var up = RebarEditor.Open(p, R, $"kolonë:{b.S.Storeys[2].Col.Id}", carry: carry)!; up.ApplyTo(p, new List<string>()); var now = Stacks(p); Assert.All(t.Axes, a => Assert.Contains("22x12", Bars(now.First(s => s.Where == a).Storeys[1])));
    }
}
