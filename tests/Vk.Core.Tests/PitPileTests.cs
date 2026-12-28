using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Pilotat nën gropën e ashensorit: koka ndjek fundin e gropës, dhe pilota mbetet e lidhur në llogaritje, në fletë dhe në modelin analitik.</summary>
public class PitPileTests(ITestOutputHelper o)
{
    const double Z = -3200, RaftBottom = -4000, PitBottom = -5400, Embed = 100;

    static Element Pile(string id, double x, double y, double head = RaftBottom + Embed, double len = 12000) => new() { Id = id, Cat = Cat.Foundation, Role = "pilotë", Type = "PILOTA D60", B = 600, H = 600, P1 = new(x, y, head - len), P2 = new(x, y, head), Profile = new Profile { Kind = ShapeKind.Circle, D = 600 } };

    /// <summary>Radier 20×14 m h=80 mbi pilota çdo 2 m, me një kafaz 180×200 nga (9000, 6000).</summary>
    static PlanEditor Open(Action<VkProject>? more = null, bool piles = true)
    {
        var p = new VkProject { Info = new ProjectInfo { Name = "X", Concrete = "C30/37" }, Levels = { new Level { Name = "THEMELI", Elev = Z }, new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 } } };
        foreach (double x in new[] { 1000.0, 7000, 13000, 19000 }) foreach (double y in new[] { 1000.0, 13000 }) for (int i = 0; i < 2; i++)
            p.Elements.Add(new Element { Id = $"C{x:0}_{y:0}_{i}", Cat = Cat.Column, Type = "K 50x50", B = 500, H = 500, P1 = new(x, y, i == 0 ? Z : 0), P2 = new(x, y, i == 0 ? 0 : 3000), BaseLevel = i == 0 ? "THEMELI" : "PERDHE" });
        p.Elements.Add(new Element { Id = "raft", Cat = Cat.Foundation, Type = "Radier 80", B = 800, Outline = new() { new(0, 0, Z), new(20000, 0, Z), new(20000, 14000, Z), new(0, 14000, Z) }, BaseLevel = "THEMELI" });
        void W(string n, double x0, double y0, double x1, double y1) => p.Elements.Add(new Element { Id = n, Cat = Cat.Wall, Type = "MUR 25", B = 250, H = 3200, P1 = new(x0, y0, Z), P2 = new(x1, y1, Z), BaseLevel = "THEMELI" });
        W("w1", 8875, 5875, 10925, 5875); W("w2", 10925, 5875, 10925, 8125); W("w3", 10925, 8125, 8875, 8125); W("w4", 8875, 8125, 8875, 5875);
        if (piles) for (int i = 0; i < 10; i++) for (int j = 0; j < 7; j++) p.Elements.Add(Pile($"P{i}_{j}", 1000 + 2000 * i, 1000 + 2000 * j));
        more?.Invoke(p); var s = new PlanSession(p, new PlanFile(), null, new Urim()); return new PlanEditor(s, s.Live.Levels[0]) { SnapOn = false, TrackOn = false, Ortho = false };
    }

    static PlanEditor WithPit(PlanEditor e) { e.FoundMode = FoundMode.Pit; e.PitNew = new PitSpec(1400); e.SetTool(PlanTool.Found); e.Move(new P2(9900, 7100), 50); e.Click(new P2(9900, 7100), 50); return e; }
    static List<Element> Piles(PlanEditor e) => e.S.Live.Of(Cat.Foundation).Where(PileDesign.IsPile).ToList();
    static List<Element> Low(PlanEditor e) => Piles(e).Where(x => Math.Abs(x.P2.Z - (PitBottom + Embed)) < 1).ToList();
    static Element Pit(PlanEditor e) => FoundDraw.Pits(e.S.Live).Single();

    [Fact]
    public void Koka_ulet_te_fundi_i_gropes_dhe_ngrihet_kur_gropa_fshihet()
    {
        var e = Open(); e.FoundMode = FoundMode.Pit; e.PitNew = new PitSpec(1400); e.SetTool(PlanTool.Found); e.Move(new P2(9900, 7100), 50); var row = e.Drawing().Checks.Single(c => c.Name == "Pilota nën gropë"); o.WriteLine($"{row.Name} {row.Value} {row.Limit}"); Assert.True(row.Ok); Assert.Contains("ulet vetë", row.Limit);
        e.Click(new P2(9900, 7100), 50); var b = PitDesign.BlockOf(Pit(e)); Assert.Equal(PitBottom, b.Bottom); var low = Low(e); Assert.Equal(Piles(e).Count(x => b.Over(x.P2.XY)), low.Count); Assert.Equal(row.Value, $"{low.Count}"); Assert.True(low.Count >= 2);
        Assert.All(low, x => Assert.Equal(RaftBottom + Embed - 12000, x.P1.Z)); Assert.All(Piles(e).Except(low), x => Assert.Equal(RaftBottom + Embed, x.P2.Z)); Assert.Equal(70, Piles(e).Count);
        // Ctrl+Z i kthen të gjitha
        e.Undo(); Assert.Empty(Low(e)); e.Redo(); Assert.Equal(low.Count, Low(e).Count);
        // gropa e fshirë: pilotat mbeten dhe ngrihen te radieri
        e.SetTool(PlanTool.Select); e.Click(new P2(9900, 7100), 50); Assert.NotNull(e.PitSel); e.Key("Delete"); Assert.Empty(FoundDraw.Pits(e.S.Live)); Assert.Equal(70, Piles(e).Count); Assert.All(Piles(e), x => Assert.Equal(RaftBottom + Embed, x.P2.Z));
    }

    [Fact]
    public void Thellesia_dhe_kafazi_qe_leviz_i_marrin_kokat_me_vete()
    {
        var e = WithPit(Open()); int n = Low(e).Count; e.SetTool(PlanTool.Select); e.Click(new P2(9900, 7100), 50); Assert.Contains(e.PitState().Links, k => k.Text == "Fundi pjesë e radierit, mbi pilota"); Assert.True(e.EditPit(s => s with { Depth = 1700 })); Assert.Equal(n, Piles(e).Count(x => Math.Abs(x.P2.Z - (PitBottom - 300 + Embed)) < 1)); Assert.True(e.EditPit(s => s with { Depth = 1400 })); Assert.Equal(n, Low(e).Count);
        e.Key("Escape"); e.Select(new[] { "w1", "w2", "w3", "w4" }); Assert.Contains("w1", e.Sel); e.Start(PlanTool.Move); if (e.Base is null) e.Click(new P2(0, 0), 50); e.Click(e.Base!.Value + new P2(3000, 0), 50);
        var b = PitDesign.BlockOf(Pit(e)); foreach (var x in Piles(e)) o.WriteLine($"{x.Id} {x.P2.X:0} {x.P2.Y:0} {x.P2.Z:0}"); Assert.True(b.Poly.Min(q => q.X) > 11000); Assert.All(Piles(e), x => Assert.Equal((b.Over(x.P2.XY) ? PitBottom : RaftBottom) + Embed, x.P2.Z)); Assert.NotEmpty(Low(e));
    }

    [Fact]
    public void Pilotat_e_vizatuara_pas_gropes_ulen_vete()
    {
        var e = WithPit(Open(piles: false)); Assert.Empty(Piles(e)); e.SetTool(PlanTool.Select); e.Click(new P2(9900, 7100), 50); Assert.Contains(e.PitState().Links, k => k.Text.StartsWith("Fundi mbi susta")); var ids = e.S.NewIds(2); var els = new List<Element> { Pile(ids[0], 9900, 7000), Pile(ids[1], 3000, 3000) };
        e.S.Do(new PlanOp { Kind = PlanKinds.AddEls, Els = els, New = ids, Level = "THEMELI", Text = "+ pilota" }); Assert.Equal(ids[0], Assert.Single(Low(e)).Id); Assert.Equal(RaftBottom + Embed, Piles(e).Single(x => x.Id == ids[1]).P2.Z);
    }

    [Fact]
    public void Pilota_nen_grope_mbetet_e_lidhur_ne_llogaritje_ne_flete_dhe_ne_analize()
    {
        var e = WithPit(Open()); var low = Low(e).Select(x => x.Id).ToHashSet(); var r = new Urim(); var d = PileDesign.Run(PlanEdit.GeoClone(e.S.Live), r).Piles; foreach (var x in d) o.WriteLine($"{x.Mark} {x.CapMark} {x.Same} L={x.L:0} embed={x.Embed:0} {string.Join(" | ", x.Warnings.Take(2))}");
        Assert.All(d, x => { Assert.True(x.UnderRaft); Assert.Equal(Embed, x.Embed); Assert.DoesNotContain(x.Warnings, w => w.Contains("pa kokë") || w.Contains("mbi fundin")); });
        var g = Assert.Single(d, x => x.PitMark.Length > 0); Assert.Equal("gropa G1", g.CapMark); Assert.True(low.SetEquals(g.Ids)); Assert.Equal((-4600.0, 800.0), (g.CapTop, g.CapH));
        var before = StructModel.Of(PlanEdit.GeoClone(Open().S.Live), r); var m = StructModel.Of(PlanEdit.GeoClone(e.S.Live), r); o.WriteLine($"{before.Piles} → {m.Piles} pilota, {m.Springs.Count} susta"); Assert.Equal(70, before.Piles); Assert.Equal(70, m.Piles); Assert.Equal(70, m.Springs.Count);
    }

    [Fact]
    public void Pilota_e_modelit_qe_del_mbi_fundin_e_gropes_tregohet()
    {
        // si nga Revit-i: gropa dhe pilotat vijnë gati, pa u përputhur
        var e = Open(p => { var g = FoundDraw.PitElement("g", new[] { new P2(9000, 6000), new(10800, 6000), new(10800, 8000), new(9000, 8000) }, new PitSpec(1400), Z, 800, 800); p.Elements.Add(g); });
        var w = PileDesign.Run(PlanEdit.GeoClone(e.S.Live), new Urim()).Piles.SelectMany(x => x.Warnings).ToList(); foreach (var x in w) o.WriteLine(x); Assert.Contains(w, x => x.Contains("mbi fundin e gropës G1") && x.Contains(Num.Level(PitBottom + Embed)));
        e.Click(new P2(9900, 7100), 50); Assert.NotNull(e.PitSel); var c = e.PitState().Checks.Single(x => x.Name == "Pilota nën gropë"); Assert.True(c.Soft); Assert.False(c.Ok);
        // ndryshimi i gropës i vendos në vend
        Assert.True(e.EditPit(s => s with { Depth = 1500 })); Assert.DoesNotContain(PileDesign.Run(PlanEdit.GeoClone(e.S.Live), new Urim()).Piles.SelectMany(x => x.Warnings), x => x.Contains("mbi fundin")); Assert.DoesNotContain(e.PitState().Checks, x => x.Name == "Pilota nën gropë");
    }
}
