using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Soletat, radieri dhe shkallët që nuk kalojnë: trashësia më e vogël që kalon, si te kolonat dhe trarët seksioni.</summary>
public class PlateAdviceTests(ITestOutputHelper o)
{
    static (VkProject P, List<ElementCheck> Checks) Live(VkProject p, PlanFile? f = null) { var (live, checks, _) = PlanSession.Build(p, f ?? new PlanFile(), new Urim(), new ManualFile()); return (live, checks); }

    /// <summary>Çdo element që nuk kalon ka një propozim, dhe pasi vihen të gjithë te projekti i tërë, asnjëri prej tyre nuk bie më.</summary>
    void Holds(VkProject p, Cat cat)
    {
        var r = new Urim(); var (live, checks) = Live(p); var bad = checks.Where(c => c.Cat == cat && c.Status == Status.Fail && c.Ids.Any(i => live.Elements.Any(e => e.Id == i && SectionSuggest.Plate(e)))).ToList(); Assert.NotEmpty(bad);
        var l = SectionSuggest.Advice(live, r, new ManualFile(), checks.Where(c => c.Cat == cat));
        foreach (var a in l) o.WriteLine($"{a.Check.Mark} {a.Check.Level}: {a.Now.B:0} ({a.Now.Why}) -> {a.Pass?.B:0}; {a.Ids.Count} elemente, {a.Fails.Count} kontrolle");
        Assert.True(bad.All(c => l.Any(a => a.Fails.Contains(c)))); Assert.All(l, a => { Assert.False(a.Now.Ok); Assert.Null(a.Flat); });
        var ok = l.Where(a => a.Pass is not null).ToList(); Assert.NotEmpty(ok); Assert.All(ok, a => Assert.True(a.Pass!.B > a.Of.B && a.Pass.B % 10 == 0, $"{a.Pass!.B}"));
        var f = new PlanFile(); f.Ops.AddRange(ok.Select(a => new PlanOp { Kind = PlanKinds.Section, Ids = a.Ids.ToList(), B = a.Pass!.B })); var (after, now) = Live(p, f); var ids = ok.SelectMany(a => a.Ids).ToHashSet();
        Assert.Empty(now.Where(c => c.Cat == cat && c.Status == Status.Fail && c.Ids.Any(ids.Contains)).Select(c => c.Mark + " " + string.Join("; ", c.Lines.Where(x => !x.Ok).Select(x => x.Name + " " + x.Value))));
        foreach (var a in ok) Assert.All(a.Ids, i => Assert.Equal(a.Pass!.B, after.Elements.First(e => e.Id == i).B));
        // një centimetër më pak nuk mjafton: vërtet më e vogla
        foreach (var a in ok.Where(a => a.Pass!.B - a.Of.B <= 160).Take(2)) if (a.Pass!.B - SectionSuggest.PlateStep(a.Of) > a.Of.B) Assert.False(SectionSuggest.Try(live, r, new ManualFile(), a.Of, a.Ids, a.Pass.B - SectionSuggest.PlateStep(a.Of), 0).Ok);
    }

    [Fact]
    public void Shkalla_e_holle_merr_trashesine_qe_kalon()
    {
        var p = Demo.Plans(); foreach (var e in p.Of(Cat.Stair)) e.B = 100; Holds(p, Cat.Stair);
    }

    [Fact]
    public void Soleta_e_holle_merr_trashesine_qe_kalon()
    {
        var p = Demo.SlabCases(); foreach (var e in p.Of(Cat.Slab)) e.B = 90; Holds(p, Cat.Slab);
    }

    [Fact]
    public void Koka_e_ulet_mbi_pilota_merr_lartesine_qe_kalon()
    {
        var p = Demo.Piles(); foreach (var e in p.Elements.Where(PileDesign.IsCap)) e.B = 500; Holds(p, Cat.Foundation);
    }

    [Fact]
    public void Themeli_i_ulet_merr_lartesine_qe_kalon()
    {
        var p = Demo.Footings(); foreach (var e in p.Elements.Where(Footings.IsPad)) e.B = 300; Holds(p, Cat.Foundation);
    }

    [Fact]
    public void Nyja_te_kolona_nuk_keshillon_lartesine()
    {
        // kolona e vogël me forcë të madhe: sforcimi nën kolonë nuk varet nga lartësia e kokës
        var p = Demo.Piles(); foreach (var c in p.Of(Cat.Column).Where(e => !PileDesign.IsPile(e))) c.Req = new Requirement { NEd = 9000, NSls = 900, Source = "prova" };
        var bad = PileDesign.Run(p, new Urim()).Caps.Where(c => c.NodeRatio > 1).ToList(); Assert.NotEmpty(bad); Assert.Contains(bad, c => c.NodeAtColumn); Assert.All(bad.Where(c => c.NodeAtColumn), c => { Assert.Contains("kolonës", c.NodeFix); Assert.DoesNotContain("rrit h", c.NodeFix); });
    }

    [Fact]
    public void Trashesia_e_shkalles_nderron_tipin_dhe_mbahet_kur_shkalla_ndryshohet_me_pas()
    {
        var p = Demo.Plans(); var s = new PlanSession(p, new PlanFile(), null, new Urim()); var g = StairPlan.Groups(s.Live).First(x => StairPlan.Read(x) is { Legs.Count: > 1 }); var ids = g.Select(e => e.Id).ToList(); double t0 = g[0].B;
        s.Do(new PlanOp { Kind = PlanKinds.Section, Ids = ids, B = t0 + 30 }); Assert.All(ids, i => Assert.Equal(t0 + 30, s.Live.Elements.First(e => e.Id == i).B));
        var ed = new PlanEditor(s, s.Live.Levels.OrderBy(l => Math.Abs(l.Elev - g.Min(e => Math.Min(e.P1.Z, e.P2.Z)))).First()); ed.SelectStair(ids[0]); Assert.NotNull(ed.Stair?.Spec); Assert.Equal(t0 + 30, ed.Stair!.Spec!.T); double w = ed.Stair.Spec.Legs[0].W;
        Assert.True(ed.SetStair(x => { foreach (var q in x.Legs) q.W = w - 50; }, "gjerësia"), ed.Message); Assert.Equal(t0 + 30, s.Live.Elements.First(e => e.Id == ids[0]).B);
    }

    [Fact]
    public void Hapi_i_trashesise_sipas_llojit()
    {
        var p = Demo.Joists(); var j = p.Of(Cat.Slab).First(JoistDesign.IsJoistSlab); Assert.Equal(50, SectionSuggest.PlateStep(j)); Assert.All(SectionSuggest.Sizes(j), x => { Assert.Equal(0, x.B % 50); Assert.True(x.B > j.B); });
        var s = new Element { Id = "S", Cat = Cat.Stair, B = 155 }; Assert.Equal(160, SectionSuggest.Sizes(s)[0].B); Assert.Empty(SectionSuggest.Larger(s)); Assert.Empty(SectionSuggest.Widths(s));
    }
}
