using Vk.Core;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>"Merr muret": dy vija paralele të planit të arkitektit bëhen mur, me qoshet, bashkimet, dyert dhe harqet.</summary>
public class UnderWallsTests
{
    const double Tol = 60;
    static UnderDrawing Draw(params string[] layers) => new() { Name = "a.dxf", Layers = layers.ToList() };
    static void Path(UnderDrawing d, int l, bool closed, params (double X, double Y)[] q) => d.Paths.Add(new UnderPath { L = l, C = closed, P = q.SelectMany(x => new[] { (int)Math.Round(x.X * 10), (int)Math.Round(x.Y * 10) }).ToArray() });
    static PlanUnder At(double rot = 0, double scale = 1) => new() { Id = "u1", Drawing = "s1", At = new P2(12000, -7000), Rot = rot, Scale = scale };
    /// <summary>Kafazi 250×250 brenda, t = 25, dera 100 në murin poshtë: një konturë e vetme e mbyllur.</summary>
    static void Core(UnderDrawing d, int l, double k = 1)
    {
        var q = new (double, double)[] { (1000, 0), (0, 0), (0, 3000), (3000, 3000), (3000, 0), (2000, 0), (2000, 250), (2750, 250), (2750, 2750), (250, 2750), (250, 250), (1000, 250) }; Path(d, l, true, q.Select(x => (x.Item1 * k, x.Item2 * k)).ToArray());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(30, 1)]
    [InlineData(-12.7, 10)]
    public void Kafazi_me_dere_ka_kater_mure_dhe_nje_dere(double rot, double scale)
    {
        var d = Draw("MUR"); Core(d, 0, 1 / scale); var u = At(rot, scale); var w = UnderWalls.Joints(UnderWalls.Read(d, u, 0)); Assert.Equal(4, w.Count); Assert.All(w, x => { Assert.Equal(250, x.T, 0.5); Assert.Equal(2750, x.Len, 1.0); });
        var door = Assert.Single(w.SelectMany(x => x.Doors)); Assert.Equal(1000, door.Width, 1.0); Assert.True((u.Back(door.At) * scale - new P2(1500, 125)).Len < 1);
        // pa dyer: muri poshtë është dy pjesë
        Assert.Equal(5, UnderWalls.Read(d, u, 0, doors: false).Count);
    }

    [Fact]
    public void Bashkimi_T_dhe_kryqi_nuk_e_ndajne_murin_dhe_hapesira_mes_mureve_nuk_eshte_mur()
    {
        // muri i gjatë 10 m, poshtë tij një T në mes; dy mure 25 me 50 cm mes tyre; një mur 10 dhe një kolonë 40×40
        var d = Draw("MUR"); Path(d, 0, false, (0, 250), (10000, 250)); Path(d, 0, false, (0, 0), (4000, 0), (4000, -3000)); Path(d, 0, false, (4250, -3000), (4250, 0), (10000, 0));
        Path(d, 0, false, (0, 750), (10000, 750)); Path(d, 0, false, (0, 1000), (10000, 1000)); Path(d, 0, false, (6000, 0), (6000, -2000)); Path(d, 0, false, (6100, 0), (6100, -2000)); Path(d, 0, true, (8000, -2000), (8400, -2000), (8400, -1600), (8000, -1600));
        var u = At(); var w = UnderWalls.Joints(UnderWalls.Read(d, u, 0)); var t = w.OrderBy(x => x.T).ThenByDescending(x => x.Len).Select(x => ($"{x.T:0}", $"{x.Len:0}")).ToList();
        Assert.Equal(new[] { ("100", "2125"), ("250", "10000"), ("250", "10000"), ("250", "3125") }, t);
        // kryqi: katër qoshe, asnjë vijë në mes
        d = Draw("MUR"); foreach (var (sx, sy) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) }) Path(d, 0, false, (3000 * sx, 125 * sy), (125 * sx, 125 * sy), (125 * sx, 3000 * sy)); w = UnderWalls.Read(d, u, 0); Assert.Equal(2, w.Count); Assert.All(w, x => Assert.Equal(6000, x.Len, 1.0));
    }

    [Fact]
    public void Suvaja_nuk_e_trash_murin_dhe_kolona_e_ndan_ate()
    {
        var d = Draw("MUR"); foreach (double y in new[] { 0.0, 20, 270, 290 }) Path(d, 0, false, (0, y), (8000, y)); var u = At(); var one = Assert.Single(UnderWalls.Read(d, u, 0)); Assert.Equal(250, one.T, 0.5); Assert.True(Math.Abs(u.Back(one.A).Y - 145) < 0.5);
        d = Draw("MUR"); foreach (double y in new[] { 0.0, 250 }) { Path(d, 0, false, (0, y), (3750, y)); Path(d, 0, false, (4250, y), (8000, y)); } Assert.Single(UnderWalls.Read(d, u, 0)); var c = u.Map(new P2(4000, 125));
        var two = UnderWalls.Read(d, u, 0, stops: q => (q - c).Len < 200); Assert.Equal(2, two.Count); Assert.All(two, x => Assert.Equal(3750, x.Len, 1.0));
    }

    [Fact]
    public void Dy_harqe_me_te_njejten_qender_jane_mur_me_hark()
    {
        var d = Draw("MUR"); (double, double)[] Arc(double r) => Enumerable.Range(0, 25).Select(i => new P2(r, 0).Rot(i * Math.PI / 24)).Select(p => (p.X, p.Y)).ToArray(); Path(d, 0, false, Arc(5000)); Path(d, 0, false, Arc(5250));
        var w = Assert.Single(UnderWalls.Read(d, At(20), 0)); Assert.True(w.Arc); Assert.Equal(250, w.T, 1.0); Assert.Equal(Math.PI * 5125, w.Len, 30.0);
    }

    static PlanEditor Ed(UnderDrawing d)
    {
        var p = new VkProject { Levels = { new Level { Name = "THEMELI", Elev = -3000 }, new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 }, new Level { Name = "KATI 2", Elev = 6000 } } };
        var e = new PlanEditor(new PlanSession(p, new PlanFile(), null, new Urim()), p.Levels[1]); e.SetTool(PlanTool.Back); e.AddUnder(d); e.UnderMode = UnderMode.Walls; return e;
    }
    static P2 On(PlanEditor e, double x, double y) => e.OneUnder!.Map(new P2(x, y));

    [Fact]
    public void Nje_klikim_merr_kafazin_me_deren_dhe_zbrapset_me_nje_hap()
    {
        var d = Draw("MUR", "TULLA"); Core(d, 0); foreach (double y in new[] { 6000.0, 6200 }) Path(d, 1, false, (0, y), (5000, y)); foreach (double y in new[] { 8000.0, 8300 }) Path(d, 0, false, (0, y), (5000, y));
        var e = Ed(d); int n = e.S.Depth; e.Move(On(e, 125, 1500), Tol); Assert.Equal(4, e.WallsHot.Count); Assert.Equal(4, e.GhostParts.Count); Assert.Equal("4 mure t=25 · 11.00 m · 1 derë", e.WallsText(e.WallsHot));
        e.Click(On(e, 125, 1500), Tol); Assert.Equal("4 mure nga sfondi, 1 derë", e.Message); Assert.Equal(n + 1, e.S.Depth);
        var w = e.S.Live.Elements.Where(x => x.Cat == Cat.Wall).ToList(); int floors = w.Select(x => x.P1.Z).Distinct().Count(); Assert.Equal(4 * floors, w.Count); Assert.All(w, x => Assert.Equal(250, x.B, 0.1)); Assert.Equal(floors, w.Sum(x => x.Openings.Count)); Assert.All(w.SelectMany(x => x.Openings), o => Assert.Equal(1000, o.Width, 0.5));
        // qoshet: çdo skaj muri bie te një skaj tjetër
        var ends = w.Where(x => x.P1.Z == w[0].P1.Z).SelectMany(x => new[] { x.P1.XY, x.P2.XY }).ToList(); Assert.All(ends, a => Assert.Equal(2, ends.Count(b => (a - b).Len < 1.5)));
        // përsëri te i njëjti vend: asgjë e re
        e.SetTool(PlanTool.Back); e.UnderMode = UnderMode.Walls; e.Move(On(e, 125, 1500), Tol); Assert.Empty(e.GhostParts); Assert.Contains("janë marrë", e.Prompt); e.Click(On(e, 125, 1500), Tol); Assert.Contains("ka tashmë mur", e.Message); Assert.Equal(n + 1, e.S.Depth); e.S.Undo(); Assert.Empty(e.S.Live.Elements);
    }

    [Fact]
    public void Sa_mure_merren_me_nje_klikim()
    {
        var d = Draw("MUR"); Core(d, 0); foreach (double y in new[] { 8000.0, 8250, 9000, 9400 }) Path(d, 0, false, (0, y), (5000, y)); var e = Ed(d); var q = On(e, 125, 1500);
        e.WallScope = UnderScope.One; Assert.Single(e.WallsAt(q)); e.WallScope = UnderScope.Layer; Assert.Equal(5, e.WallsAt(q).Count); e.WallSameT = false; Assert.Equal(6, e.WallsAt(q).Count); Assert.Empty(e.WallsAt(On(e, 1500, 1500)));
        // trashësia e shkruar dhe pa dyer
        e.WallTakeT = 300; e.WallDoorH = 0; e.Click(q, Tol); var w = e.S.Live.Elements.Where(x => x.Cat == Cat.Wall).ToList(); Assert.All(w, x => Assert.Equal(300, x.B, 0.1)); Assert.All(w, x => Assert.Empty(x.Openings)); Assert.Equal(0, w.Count % 7);
    }

    [Fact]
    public void Muret_e_bazamentit_shkojne_te_katet_nen_toke()
    {
        var d = Draw("MUR"); Path(d, 0, true, (0, 0), (12000, 0), (12000, 8000), (0, 8000)); Path(d, 0, true, (300, 300), (11700, 300), (11700, 7700), (300, 7700)); var e = Ed(d); e.WallsBasement = true; e.Click(On(e, 150, 4000), Tol);
        var w = e.S.Live.Elements.Where(x => x.Cat == Cat.Wall).ToList(); Assert.Equal(4, w.Count); Assert.All(w, x => { Assert.Contains("BAZAMENTI", x.Type); Assert.Equal(300, x.B, 0.1); Assert.True(Math.Max(x.P1.Z, x.P2.Z) <= 3000); });
    }
}
