using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>
/// Çdo hekur i kolonave, trarëve dhe mureve është brenda betonit, me mbulesë: matet shufra për shufër kundrejt trupave 3D të ndërtesës.
/// </summary>
public class InsideConcreteTests(ITestOutputHelper output)
{
    // ------------------------------------------------------------------------------------------------ matja

    sealed class Mass
    {
        readonly Solid _s; readonly P3 _a1, _a2, _a3, _lo, _hi; readonly bool _ok;
        public Mass(Solid x)
        {
            _s = x; double det = Solid.Dot(x.U, Solid.Cross(x.V, x.D)); _ok = Math.Abs(det) > 1e-9;
            if (_ok) { _a1 = Solid.Cross(x.V, x.D) * (1 / det); _a2 = Solid.Cross(x.D, x.U) * (1 / det); _a3 = Solid.Cross(x.U, x.V) * (1 / det); }
            var q = x.Outer.Select(x.At).SelectMany(z => new[] { z, z + x.D * x.Depth }).ToList();
            _lo = new(q.Min(z => z.X), q.Min(z => z.Y), q.Min(z => z.Z)); _hi = new(q.Max(z => z.X), q.Max(z => z.Y), q.Max(z => z.Z));
        }
        public bool Near(double x, double y, double d) => _ok && _hi.X >= x - 1 && _lo.X <= x + d + 1 && _hi.Y >= y - 1 && _lo.Y <= y + d + 1;
        public bool Has(P3 q)
        {
            if (!_ok || q.X < _lo.X - 1 || q.X > _hi.X + 1 || q.Y < _lo.Y - 1 || q.Y > _hi.Y + 1 || q.Z < _lo.Z - 1 || q.Z > _hi.Z + 1) return false;
            var w = q - _s.O; double t = Solid.Dot(w, _a3); if (t < -0.6 || t > _s.Depth + 0.6) return false; var z = new P2(Solid.Dot(w, _a1), Solid.Dot(w, _a2));
            return (Geo.Inside(_s.Outer, z) || Geo.DistToPoly(_s.Outer, z) < 0.6) && !_s.Holes.Any(h => Geo.Inside(h, z) && Geo.DistToPoly(h, z) > 0.6);
        }
    }

    /// <summary>Betoni i gjithë ndërtesës: trupat 3D, trarët dhe muret si në plan, nyja ku takohen dy trarë.</summary>
    static List<Mass> Concrete(VkProject p, Urim r)
    {
        var res = Solids.Of(p, r).SelectMany(x => x.Solid3D.Select(q => new Mass(q))).ToList();
        foreach (var fl in PlanSheet.Floors(p, r)) foreach (var b in fl.Beams.Where(b => b.Poly.Count >= 3 && b.H > 0)) foreach (var lv in fl.Levels) { double z = lv.Elev + b.Dz; res.Add(new(Solid.Up(b.Poly, z - b.H, z))); }
        foreach (var w in Walls.Build(p, r, true).Stacks) foreach (var st in w.Storeys)
        {
            double u = st.U0;
            void Piece(double a, double b) { if (b - a > 1 && WallCorners.Outline(w, st, a, b, a == st.U0, b == st.U1) is { Count: >= 3 } o) res.Add(new(Solid.Up(o, st.Z0, st.Z1))); }
            foreach (var o in st.Openings.OrderBy(o => o.U0)) { Piece(u, o.U0); u = o.U1; } Piece(u, st.U1);
        }
        var bs = p.Elements.Where(e => e.Cat == Cat.Beam && (e.P1.XY - e.P2.XY).Len > 50).ToList();
        for (int i = 0; i < bs.Count; i++) for (int j = i + 1; j < bs.Count; j++)
        {
            var a = bs[i]; var b = bs[j]; var u = (a.P2.XY - a.P1.XY).Unit; var v = (b.P2.XY - b.P1.XY).Unit; double cr = u.Cross(v); if (Math.Abs(a.P1.Z - b.P1.Z) > 100 || Math.Abs(cr) < 0.3) continue;
            if (!new[] { a.P1.XY, a.P2.XY }.Any(x => new[] { b.P1.XY, b.P2.XY }.Any(y => (y - x).Len < 400))) continue;
            double ka = a.B / 2 / Math.Abs(cr), kb = b.B / 2 / Math.Abs(cr), z = a.P1.Z; var o = a.P1.XY + u * ((b.P1.XY - a.P1.XY).Cross(v) / cr);
            res.Add(new(Solid.Up(new[] { o + u * kb + v * ka, o - u * kb + v * ka, o - u * kb - v * ka, o + u * kb - v * ka }, z - Math.Min(a.H, b.H), z)));
        }
        return res;
    }

    /// <summary>Shufrat me mbulesë nën <paramref name="least"/> mm (0 = vetëm ato që dalin nga betoni), një rresht për çdo bashkësi.</summary>
    internal static List<string> Faults(VkProject p, Urim r, double least = 0)
    {
        const double cell = 2000; var grid = new Dictionary<(int, int), List<Mass>>(); var all = Concrete(p, r); var res = new List<string>();
        bool In(P3 q)
        {
            var k = ((int)Math.Floor(q.X / cell), (int)Math.Floor(q.Y / cell));
            if (!grid.TryGetValue(k, out var l)) grid[k] = l = all.Where(m => m.Near(k.Item1 * cell, k.Item2 * cell, cell)).ToList(); return l.Any(x => x.Has(q));
        }
        foreach (var e in p.Elements.Where(e => e.Cat is Cat.Column or Cat.Beam or Cat.Wall)) foreach (var b in e.Rebar.Where(b => !b.IsSpiral))
        {
            string? at = null;
            foreach (int c in new[] { 0, b.Count / 2, b.Count - 1 }.Where(c => c >= 0).Distinct())
            {
                var d = b.Count > 1 ? b.Dist * (c / (double)(b.Count - 1)) : default;
                for (int i = 1; i < b.Curve.Count && at is null; i++)
                {
                    P3 a = b.Curve[i - 1] + d, v = b.Curve[i] + d - a; double len = v.Len; if (len < 8 * b.Dia) continue; var t = v * (1 / len);
                    var n1 = Solid.Cross(t, Math.Abs(t.Z) > 0.9 ? new P3(1, 0, 0) : new P3(0, 0, 1)); n1 = n1 * (1 / n1.Len); var n2 = Solid.Cross(t, n1); double m = 4 * b.Dia, rad = least > 0 ? b.Dia / 2.0 + least : 0; int n = Math.Max(1, (int)((len - 2 * m) / 250));
                    for (int k = 0; k <= n && at is null; k++) { var q = a + t * (m + (len - 2 * m) * k / n); if (!Enumerable.Range(0, rad > 0 ? 8 : 1).All(j => In(q + n1 * (rad * Math.Cos(j * Math.PI / 4)) + n2 * (rad * Math.Sin(j * Math.PI / 4))))) at = $"{q.X:0},{q.Y:0},{q.Z:0}"; }
                }
            }
            if (at is not null) res.Add($"{e.Cat} {e.Id} {e.BaseLevel} {b.Part} Ø{b.Dia}×{b.Count} {b.Comment} @{at}");
        }
        return res;
    }

    // ------------------------------------------------------------------------------------------------ ndërtesa të tëra

    /// <summary>26: trarë e kolona te kafazi; 41, 53: mur mbi dy themele me trashësi të ndryshme; 44: kafazi pranë kolonës së skajit; 97: kolona të rrumbullakëta.</summary>
    [Theory]
    [InlineData(26)]
    [InlineData(41)]
    [InlineData(44)]
    [InlineData(53)]
    [InlineData(97)]
    public void NoBarLeavesTheConcreteOfAWholeBuilding(int seed)
    {
        var inf = new RandomBuilding.Info(); var s = RandomBuilding.Make(seed, inf); output.WriteLine(inf.Text); Pipeline.Detail(s.Live, s.Rules, new List<string>());
        var bad = Faults(s.Live, s.Rules); foreach (var b in bad.Take(20)) output.WriteLine(b); Assert.Empty(bad);
    }

    // ------------------------------------------------------------------------------------------------ trau më i gjerë se kolona

    static VkProject Wide(double b, double cx, double cy, double cross = 0, double slab = 0)
    {
        var p = new VkProject(); p.Levels.AddRange(new[] { new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 } }); int n = 0;
        void Col(double x, double y) => p.Elements.Add(new() { Id = $"C{++n}", Cat = Cat.Column, Mark = "K1", Type = "K", BaseLevel = "PERDHE", B = cx, H = cy, P1 = new(x, y, 0), P2 = new(x, y, 3000) });
        void Beam(double x, double y, double x2, double y2, double w) => p.Elements.Add(new() { Id = $"B{++n}", Cat = Cat.Beam, Type = "T", BaseLevel = "KATI 1", B = w, H = 300, P1 = new(x, y, 3000), P2 = new(x2, y2, 3000) });
        Col(0, 0); Col(6000, 0); Col(0, 5000); Col(6000, 5000); Beam(0, 0, 6000, 0, b); Beam(0, 5000, 6000, 5000, b); if (cross > 0) { Beam(0, 0, 0, 5000, cross); Beam(6000, 0, 6000, 5000, cross); }
        p.Elements.Add(new() { Id = "F1", Cat = Cat.Foundation, Type = "Radier 60", BaseLevel = "PERDHE", B = 600, Outline = new() { new(-900, -900, 0), new(6900, -900, 0), new(6900, 5900, 0), new(-900, 5900, 0) } });
        if (slab > 0) p.Elements.Add(new() { Id = "S1", Cat = Cat.Slab, Type = "S20", BaseLevel = "KATI 1", B = slab, Outline = new() { new(-cx / 2, -cy / 2, 3000), new(6000 + cx / 2, -cy / 2, 3000), new(6000 + cx / 2, 5000 + cy / 2, 3000), new(-cx / 2, 5000 + cy / 2, 3000) } });
        return p;
    }

    [Theory]
    [InlineData(600, 400, 400, 0, 0)]
    [InlineData(600, 400, 400, 300, 0)]
    [InlineData(700, 800, 500, 0, 200)]
    [InlineData(700, 800, 500, 900, 200)]
    [InlineData(800, 400, 400, 300, 200)]
    public void AWideBeamReachesTheFarFaceAndKeepsItsBarsInside(double b, double cx, double cy, double cross, double slab)
    {
        var p = Wide(b, cx, cy, cross, slab); var r = Urim.Default.Copy(); Pipeline.Detail(p, r, new List<string>());
        // këmbët e shufrave të skajit, që bien anash kolonës, mbeten në beton me mbulesën e tyre
        var bad = Faults(p, r, 15); foreach (var x in bad) output.WriteLine(x); Assert.Empty(bad); Assert.Contains(p.Elements.SelectMany(e => e.Rebar), x => x.Shape is "L" or "U");
        // në plan trau shkon deri te faqja e jashtme e kolonës
        var poly = PlanSheet.Floors(p, r).Single(f => Math.Abs(f.Z - 3000) < 1).Beams.Single(x => x.Id == "B5").Poly; double half = Math.Max(cx, cross) / 2;
        Assert.Equal((-half, 6000 + half), (Math.Round(poly.Min(q => q.X)), Math.Round(poly.Max(q => q.X)))); Assert.Equal(b, Math.Round(poly.Max(q => q.Y) - poly.Min(q => q.Y)));
    }

    // ------------------------------------------------------------------------------------------------ kolona

    [Theory]
    [InlineData(300, 300)]
    [InlineData(300, 600)]
    [InlineData(250, 500)]
    public void TheTopLegsOfAFacadeColumnStayInside(double b, double h)
    {
        var p = Wide(250, b, h); var r = Urim.Default.Copy(); Pipeline.Detail(p, r, new List<string>()); var bad = Faults(p, r, 15); foreach (var x in bad) output.WriteLine(x); Assert.Empty(bad);
        // kolonat e njëjta marrin të njëjtat shufra, kudo që janë
        static string Key(Element e) => string.Join("|", e.Rebar.Select(x => $"{x.Part} {x.Dia} {x.Count} {x.Length:0}").OrderBy(x => x)); Assert.Single(p.Of(Cat.Column).Select(Key).Distinct());
        // gjatësia në numër fiks, këmba në centimetra të plotë; deri te Ø20 këmba rri te e njëjta kuotë (30 + 320, jo 31 + 319 sipas diametrit)
        foreach (var x in p.Of(Cat.Column).SelectMany(e => e.Rebar).Where(x => x.Role == BarRole.Long && x.Curve.Count >= 3))
        {
            var (q0, q1) = x.Curve[0].Z > x.Curve[^1].Z ? (x.Curve[1], x.Curve[0]) : (x.Curve[^2], x.Curve[^1]); if (Math.Abs(q0.Z - q1.Z) > 1) continue;
            double leg = Math.Round((q1.XY - q0.XY).Len); output.WriteLine($"{x.Part} Ø{x.Dia} L={x.Length:0} këmba {leg:0}"); Assert.Equal(0, leg % 10); Assert.Equal(0, Math.Round(x.Length) % r.LengthStep); double top = p.Of(Cat.Column).Max(e => e.P2.Z); if (x.Dia <= 20) { double low = Math.Round(top - p.Info.CoverColumn - q0.Z); Assert.InRange(low, 0, 50); Assert.Equal(0, low % 10); }
        }
    }

    [Theory]
    [InlineData(900)]
    [InlineData(1200)]
    [InlineData(1500)]
    [InlineData(1380)]
    [InlineData(1730)]
    public void TheLastStirrupOfAShortColumnIsInTheColumn(double height)
    {
        var p = new VkProject(); p.Levels.AddRange(new[] { new Level { Name = "THEMELI", Elev = -height }, new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 } });
        p.Elements.Add(new() { Id = "C0", Cat = Cat.Column, Mark = "K1", BaseLevel = "THEMELI", B = 400, H = 400, P1 = new(0, 0, -height), P2 = new(0, 0, 0) });
        p.Elements.Add(new() { Id = "C1", Cat = Cat.Column, Mark = "K1", BaseLevel = "PERDHE", B = 400, H = 400, P1 = new(0, 0, 0), P2 = new(0, 0, 3000) });
        p.Elements.Add(new() { Id = "F", Cat = Cat.Foundation, Type = "THEMEL", BaseLevel = "THEMELI", B = 600, Outline = new() { new(-900, -900, -height), new(900, -900, -height), new(900, 900, -height), new(-900, 900, -height) } });
        var r = Urim.Default.Copy(); Pipeline.Detail(p, r, new List<string>()); var low = p.Elements.Single(e => e.Id == "C0");
        var z = low.Rebar.Where(x => x.Role == BarRole.Stirrup).SelectMany(x => new[] { x.Curve[0].Z, x.Curve[0].Z + x.Dist.Z }).ToList(); Assert.NotEmpty(z); Assert.InRange(z.Min(), -height - 600, 0); Assert.InRange(z.Max(), -height, 0);
        // pa boshllëk te maja: stafa e fundit deri 15 cm nga nyja
        Assert.True(z.Max() >= -150 - 1, $"stafa e fundit te {z.Max():0}");
        // zonat e stafave në numra fiks (me hapin 7.5 cm edhe gjysmë centimetri, p.sh. 13×7.5 = 97.5)
        foreach (var q in Columns.StirrupZones(Columns.Stacks(p, r).Single().Storeys[0])) Assert.Equal(0, Math.Round(q.Z1 - q.Z0) % 25);
    }

    // ------------------------------------------------------------------------------------------------ themelet

    /// <summary>Kafazi në vijën e fasadës, 12 cm larg kolonës së skajit: kontura e radierit do të hynte prej asaj hapësire brenda ndërtesës.</summary>
    static VkProject CoreOnTheFacade(double gap)
    {
        var p = new VkProject(); p.Levels.AddRange(new[] { new Level { Name = "THEMELI", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 } }); int n = 0;
        void Col(double x, double y) => p.Elements.Add(new() { Id = $"C{++n}", Cat = Cat.Column, Mark = "K1", BaseLevel = "THEMELI", B = 300, H = 300, P1 = new(x, y, 0), P2 = new(x, y, 3000) });
        void Beam(double x, double y, double x2, double y2) => p.Elements.Add(new() { Id = $"B{++n}", Cat = Cat.Beam, BaseLevel = "KATI 1", B = 300, H = 500, P1 = new(x, y, 3000), P2 = new(x2, y2, 3000) });
        void Wall(double x, double y, double x2, double y2) => p.Elements.Add(new() { Id = $"W{++n}", Cat = Cat.Wall, BaseLevel = "THEMELI", TopLevel = "KATI 1", B = 250, H = 3000, P1 = new(x, y, 0), P2 = new(x2, y2, 0) });
        var xs = new[] { 0.0, 5000, 10000, 15000 }; foreach (var x in xs) foreach (var y in new[] { 0.0, 5000, 10000 }) Col(x, y);
        foreach (var y in new[] { 0.0, 5000, 10000 }) for (int i = 0; i < 3; i++) if (y > 0 || i != 1) Beam(xs[i], y, xs[i + 1], y);
        foreach (var x in xs) { Beam(x, 0, x, 5000); Beam(x, 5000, x, 10000); }
        double a = 5000 + 150 + gap + 125, b = a + 2250; Wall(a, 0, b, 0); Wall(b, 0, b, 2400); Wall(b, 2400, a, 2400); Wall(a, 2400, a, 0); Beam(b + 125, 0, 10000, 0); return p;
    }

    [Theory]
    [InlineData(20)]
    [InlineData(120)]
    [InlineData(400)]
    public void TheRaftGoesPastTheGapBesideACore(double gap)
    {
        var p = CoreOnTheFacade(gap); var q = FoundDraw.Raft(p, 0, 500)!.Poly; output.WriteLine(string.Join(" ", q.Select(v => $"{v.X:0},{v.Y:0}")));
        Assert.False(PlanEdit.SelfCuts(q)); Assert.InRange(Math.Abs(Geo.Area(q)) / 1e6, 0.97 * 16.3 * 11.3, 1.02 * 16.3 * 11.3);
        Assert.All(p.Elements.Where(e => e.Cat is Cat.Column or Cat.Wall), e => Assert.True(Geo.Inside(q, e.P1.XY), e.Id));
    }

    static void Pads(VkProject p, bool core)
    {
        foreach (var c in p.Of(Cat.Column).ToList()) Plate($"F{c.Id}", c.P1.X - 700, c.P1.Y - 700, c.P1.X + 700, c.P1.Y + 700); var w = p.Of(Cat.Wall).ToList();
        if (core) Plate("FK", w.Min(e => Math.Min(e.P1.X, e.P2.X)) - 125, -800, w.Max(e => Math.Max(e.P1.X, e.P2.X)) + 600, 3200);
        void Plate(string id, double x0, double y0, double x1, double y1) => p.Elements.Add(new() { Id = id, Cat = Cat.Foundation, Type = "THEMEL", BaseLevel = "THEMELI", B = 600, Outline = new() { new(x0, y0, 0), new(x1, y0, 0), new(x1, y1, 0), new(x0, y1, 0) } });
    }

    [Fact]
    public void AColumnOrACoreLeftWithoutAFoundationIsSaid()
    {
        var r = Urim.Default.Copy(); static List<string> Said(VkProject p, Urim r) => Pipeline.ModelWarnings(p, r).Where(x => x.Contains("pa themel")).ToList();
        // pa asnjë themel: ende nuk janë vizatuar, nuk thuhet gjë
        var none = CoreOnTheFacade(1200); Assert.Empty(Said(none, r));
        var all = CoreOnTheFacade(1200); Pads(all, true); Assert.Empty(Said(all, r)); Assert.DoesNotContain(StructModel.Of(all, r).Issues, i => i.Text.Contains("pa themel"));
        // kafazi i mbetur: thuhet te kontrolli i modelit dhe para dërgimit për analizë, me muret e tij
        var core = CoreOnTheFacade(1200); Pads(core, false); var t = Assert.Single(Said(core, r)); output.WriteLine(t); Assert.Contains("4 mure pa themel", t);
        var i = Assert.Single(StructModel.Of(core, r).Issues, x => x.Text.Contains("pa themel")); Assert.Equal(core.Of(Cat.Wall).Select(e => e.Id).OrderBy(x => x), i.Elems.OrderBy(x => x));
        // një kolonë e harruar
        var one = CoreOnTheFacade(1200); Pads(one, true); one.Elements.RemoveAll(e => e.Id == "FC1"); t = Assert.Single(Said(one, r)); output.WriteLine(t); Assert.Contains("1 kolonë pa themel: K1 te ", t);
    }

    [Fact]
    public void AWallCapDoesNotGrowWhenHeightDoesNotHelp()
    {
        var s = RandomBuilding.Make(28, new RandomBuilding.Info()); var h = s.Live.Of(Cat.Foundation).Where(PileDesign.IsCap).Select(e => e.B).ToList(); output.WriteLine(string.Join(" ", h)); Assert.NotEmpty(h); Assert.All(h, x => Assert.True(x < 2000, $"koka {x:0} mm"));
    }
}
