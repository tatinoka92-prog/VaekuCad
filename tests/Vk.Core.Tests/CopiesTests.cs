using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Pasqyro, Varg dhe kolonat te kryqëzimet: ato që vizatohen një herë dhe përsëriten.</summary>
public class CopiesTests
{
    const double Tol = 100;
    static PlanEditor Open(VkProject p, int floor = 1) { var s = new PlanSession(p, new PlanFile(), null, new Urim()); return new PlanEditor(s, s.Floors()[floor].Levels[0]) { SnapOn = false, TrackOn = false, Ortho = false }; }
    static void Type(PlanEditor e, string s) { foreach (var c in s) Assert.True(e.Type(c), $"'{c}' nuk u mor"); }
    static bool Same(IReadOnlyList<P2> a, IReadOnlyList<P2> b, double tol = 0.5) => a.Count == b.Count && a.All(q => b.Any(w => (w - q).Len < tol)) && b.All(q => a.Any(w => (w - q).Len < tol));

    [Theory]
    [InlineData(20, 35)] [InlineData(0, 90)] [InlineData(0, 0)] [InlineData(90, 45)] [InlineData(-130, 171.3)]
    public void Kolona_L_me_konsol_pasqyrohet_si_ne_pasqyre(double angle, double axis)
    {
        var l = new List<P2> { new(-300, -300), new(300, -300), new(300, -50), new(-50, -50), new(-50, 500), new(-300, 500) };
        var p = new VkProject { Levels = { new Level { Name = "KATI 1", Elev = 0 }, new Level { Name = "KATI 2", Elev = 3000 } } };
        var c = new Element { Id = "k", Cat = Cat.Column, B = 600, H = 800, P1 = new P3(4000, 1000, 0), P2 = new P3(4000, 1000, 3000), Angle = angle * Math.PI / 180, Profile = new Profile { Kind = ShapeKind.Polygon, Outline = l }, Corbels = { new Corbel { Face = "+y", Top = 2000 }, new Corbel { Face = "-x", Top = 2000 } } };
        p.Elements.Add(c); var o = new P2(700, -200);
        var r = PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Mirror, Ids = { "k" }, New = new() { "n" }, Base = o, Angle = axis }); Assert.True(r.Ok, r.Error);
        var n = p.Elements.Single(e => e.Id == "n"); var want = Beams.ColumnFootprint(c).Select(q => PlanEdit.Across(q, o, axis)).ToList();
        Assert.True(Same(want, Beams.ColumnFootprint(n)), "kontura nuk është pasqyra"); Assert.True(Geo.Area(n.Profile!.Outline) > 0); Assert.InRange(n.Angle, -Math.PI / 2 - 1e-6, Math.PI / 2 + 1e-6);
        // konsolat dalin nga e njëjta faqe, e parë në pasqyrë
        for (int i = 0; i < 2; i++) { var was = c.P1.XY + c.Corbels[i].Normal.Rot(c.Angle) * 1000; var now = n.P1.XY + n.Corbels[i].Normal.Rot(n.Angle) * 1000; Assert.True((PlanEdit.Across(was, o, axis) - now).Len < 0.5, $"konsola {i}"); }
        Assert.Equal("+y", c.Corbels[0].Face); Assert.Equal(6, c.Profile!.Outline.Count); Assert.Equal(new P2(-300, -300), c.Profile.Outline[0]);     // origjinali nuk preket
    }

    [Fact]
    public void Gjithe_kati_kalon_pertej_boshtit_dhe_kthehet_njesoj()
    {
        var p = Demo.StairTypes(); var ids = p.Elements.Select(e => e.Id).ToList(); PlanOp Op() => new() { Kind = PlanKinds.Mirror, Ids = ids.ToList(), Base = new P2(1234, 0), Angle = 90 };
        var was = p.Elements.Select(e => (e.Id, e.P1, e.P2, O: e.Outline.ToList(), e.Angle)).ToList(); var specs = StairPlan.Groups(p).Select(g => StairPlan.Read(g)).ToList(); Assert.Contains(specs, s => s is not null && s.Legs.Count > 1);
        var r = PlanEdit.Apply(p, Op()); Assert.True(r.Ok, r.Error); Assert.Equal(ids.Count, p.Elements.Count);
        // shkallët lexohen si më parë, me kthesën nga ana tjetër
        var now = StairPlan.Groups(p).Select(g => StairPlan.Read(g)).ToList(); Assert.Equal(specs.Count, now.Count);
        for (int i = 0; i < specs.Count; i++)
        {
            Assert.Equal(specs[i] is null, now[i] is null); if (specs[i] is not { } a || now[i] is not { } b) continue;
            Assert.Equal(a.Legs.Select(l => l.N), b.Legs.Select(l => l.N)); Assert.Equal(a.N, b.N);
            for (int k = 1; k < a.Legs.Count; k++) Assert.True(Math.Abs(Math.Abs(a.Legs[k].Turn) - Math.Abs(b.Legs[k].Turn)) < 1 && (Math.Abs(a.Legs[k].Turn) < 1 || Math.Sign(a.Legs[k].Turn) == -Math.Sign(b.Legs[k].Turn)), $"shkalla {i}, krahu {k}: {a.Legs[k].Turn} → {b.Legs[k].Turn}");
        }
        foreach (var e in p.Elements.Where(e => e.Outline.Count > 2)) { var o = was.First(w => w.Id == e.Id).O; Assert.Equal(Math.Sign(Geo.Area(o.Select(q => q.XY).ToList())), Math.Sign(Geo.Area(e.Outline.Select(q => q.XY).ToList()))); }
        r = PlanEdit.Apply(p, Op()); Assert.True(r.Ok, r.Error);
        foreach (var w in was) { var e = p.Elements.First(x => x.Id == w.Id); Assert.True((e.P1 - w.P1).Len < 0.01 && (e.P2 - w.P2).Len < 0.01, w.Id); Assert.True(e.Outline.Zip(w.O).All(q => (q.First - q.Second).Len < 0.01), w.Id); }
    }

    [Fact]
    public void Pasqyra_me_dy_klikime_mban_origjinalin_dhe_nuk_dyfishon_ate_mbi_bosht()
    {
        var e = Open(Demo.Plans()); var cols = e.Lv.Els.Where(x => x.Cat == Cat.Column && !x.Below).ToList(); var mid = cols[0]; double x0 = mid.A.X;
        var set = cols.Where(c => Math.Abs(c.A.X - x0) < 1).Take(1).Concat(cols.Where(c => Math.Abs(c.A.X - x0) > 2000).Take(1)).ToList(); Assert.Equal(2, set.Count); double y = 1e5;
        e.Select(set.Select(c => c.Id).ToList()); int all = e.S.Live.Elements.Count, storeys = PlanLevel.Stack(e.S.Live, set[1].E).Count;
        // boshti vertikal shumë larg kolonave të tjera nuk ka dyfishim; te kolona e parë: ajo bie mbi veten
        e.Start(PlanTool.Mirror); Assert.Equal(PlanTool.Mirror, e.Tool); Assert.Null(e.Base); Assert.Contains("Boshti", e.Prompt);
        e.Click(new P2(x0, y), Tol); Assert.NotNull(e.Base); e.Move(new P2(x0, y + 3000), Tol); Assert.NotEmpty(e.Ghost); Assert.NotNull(e.MirrorLine);
        e.Click(new P2(x0, y + 3000), Tol); Assert.Equal(PlanTool.Select, e.Tool); Assert.Equal(2, e.Sel.Count);
        var twin = new P2(2 * x0 - set[1].A.X, set[1].A.Y); bool there = cols.Any(c => (c.A - twin).Len < 5);
        if (there) Assert.Equal(all, e.S.Live.Elements.Count);
        else { Assert.Equal(all + storeys, e.S.Live.Elements.Count); Assert.Contains(e.Lv.Els, c => c.Cat == Cat.Column && (c.A - twin).Len < 1); Assert.Contains(e.Last!.Effects, f => f.What.Contains("nuk u dyfishua")); Assert.Contains("pasqyrë · majtas–djathtas", e.S.File.Ops[^1].Text); e.Undo(); Assert.Equal(all, e.S.Live.Elements.Count); }
        // vetëm ajo mbi bosht: nuk ka çfarë të pasqyrohet
        e.Select(new[] { set[0].Id }); int ops = e.S.File.Ops.Count; Assert.False(e.MirrorAt(new P2(x0, 0), 90)); Assert.Contains("tashmë", e.Message); Assert.Equal(ops, e.S.File.Ops.Count);
        // këndi i shkruar, pa origjinalin
        e.MirrorKeep = false; e.Select(new[] { set[1].Id }); e.Start(PlanTool.Mirror); e.Click(new P2(0, 0), Tol); e.Move(new P2(400, 100), Tol); Type(e, "45"); e.Key("Enter");
        Assert.Equal(all, e.S.Live.Elements.Count); Assert.Equal(set[1].A.Y, e.Lv.Get(set[1].Id)!.A.X, 2); Assert.Equal(set[1].A.X, e.Lv.Get(set[1].Id)!.A.Y, 2);
    }

    [Fact]
    public void Pasqyra_sipas_aksit_te_projektit_dhe_heqja_e_origjinalit_nga_lista()
    {
        var e0 = new PlanSession(NewProject.Create(), new PlanFile(), null, new Urim()); var e = new PlanEditor(e0, e0.Live.Levels.OrderBy(l => l.Elev).ElementAt(1)); e.SetTool(PlanTool.Column); var free = e.FreeCrossings(); Assert.True(free.Count >= 4); int n = e.ColumnsAtCrossings(); Assert.Equal(free.Count, n);
        Assert.EndsWith("te kryqëzimet e akseve", Assert.Single(e.S.File.Steps()).Text); Assert.Empty(e.FreeCrossings()); Assert.Equal(0, e.ColumnsAtCrossings());
        var at = e.Lv.Els.Where(c => c.Cat == Cat.Column).Select(c => c.A).ToList(); Assert.All(free, q => Assert.Contains(at, a => (a - q.At).Len < 1)); Assert.All(free, q => Assert.Equal(0, q.Deg));
        Assert.Equal(e.S.Live.Elements.Count, e.S.Live.Elements.Select(x => x.Id).Distinct().Count());
        // sipas aksit të fundit: gjithë kolonat përtej tij, ato mbi aks një herë
        var g = e.S.Live.Grids.Where(x => Math.Abs(x.A.X - x.B.X) < 1).OrderBy(x => x.A.X).Last(); int on = at.Count(a => Math.Abs(a.X - g.A.X) < 1), was = at.Count; Assert.True(on > 0);
        e.Select(e.Lv.Els.Where(c => c.Cat == Cat.Column).Select(c => c.Id).ToList()); Assert.True(e.MirrorBy(g), e.Message); Assert.Equal(2 * was - on, e.Lv.Els.Count(c => c.Cat == Cat.Column)); Assert.Contains($"sipas aksit {g.Name}", e.S.File.Ops[^1].Text);
        // kolonat e para hiqen nga lista: bashkë me to ikin edhe pasqyrat e tyre
        e.S.Remove(0); Assert.Empty(e.S.Live.Of(Cat.Column)); Assert.Empty(e.S.File.Ops);
    }

    [Fact]
    public void Trare_ne_cdo_hapesire_te_lire_te_akseve_me_nje_klikim()
    {
        var s = new PlanSession(NewProject.Create(), new PlanFile(), null, new Urim()); var e = new PlanEditor(s, s.Live.Levels.Single(l => l.Name == "KATI 1")); e.SetTool(PlanTool.Beam); Assert.Empty(e.FreeSpans()); Assert.Equal(0, e.BeamsOnAxes());
        e.SetTool(PlanTool.Column); int cols = e.ColumnsAtCrossings(); int nx = s.Live.Grids.Count(g => Math.Abs(g.A.X - g.B.X) < 1), ny = s.Live.Grids.Count - nx; Assert.Equal(nx * ny, cols); int all = (nx - 1) * ny + (ny - 1) * nx;
        // një tra i vizatuar me dorë mbetet si është
        var g1 = s.Live.Grids.First(g => Math.Abs(g.A.Y - g.B.Y) < 1); var on = e.Lv.Els.Where(c => c.Cat == Cat.Column && Math.Abs(c.A.Y - g1.A.Y) < 1).OrderBy(c => c.A.X).Take(2).Select(c => c.A).ToList(); e.BeamB = 400; e.BeamH = 600; Assert.True(e.Add(PlanTool.Beam, on)); e.BeamB = 300; e.BeamH = 500;
        Assert.Equal(all - 1, e.FreeSpans().Sum(x => x.Spans)); int steps = s.File.Steps().Count(), was = s.Live.Of(Cat.Beam).Count(); e.Split = false; int n = e.BeamsOnAxes(); Assert.Equal(all - 1, n); Assert.False(e.Split);
        int floors = was; Assert.True(floors > 1); Assert.Equal(steps + 1, s.File.Steps().Count()); Assert.Equal($"+ {n} trarë 30×50 te akset · {floors} kate", s.File.Steps().Last().Text); Assert.Equal(floors * all, s.Live.Of(Cat.Beam).Count());
        Assert.Equal(s.Live.Elements.Count, s.Live.Elements.Select(x => x.Id).Distinct().Count()); Assert.Equal(floors, s.Live.Of(Cat.Beam).Count(b => b.B == 400)); Assert.Empty(e.FreeSpans()); Assert.Equal(0, e.BeamsOnAxes());
        // çdo tra nga kolona në kolonë, si ai me dorë
        var at = e.Lv.Els.Where(c => c.Cat == Cat.Column).Select(c => c.A).ToList(); Assert.All(e.Lv.Els.Where(b => b.Cat == Cat.Beam && !b.Below), b => { Assert.Contains(at, a => (a - b.A).Len < 1); Assert.Contains(at, a => (a - b.B).Len < 1); });
        e.Undo(); Assert.Equal(was, s.Live.Of(Cat.Beam).Count());
    }

    [Fact]
    public void Trare_te_akset_nuk_futen_brenda_kafazit_dhe_mbi_murin()
    {
        var s = new PlanSession(NewProject.Create(), new PlanFile(), null, new Urim()); var e = new PlanEditor(s, s.Live.Levels.Single(l => l.Name == "KATI 1")); e.SetTool(PlanTool.Column); e.ColumnsAtCrossings(); e.SetTool(PlanTool.Beam); int all = e.FreeSpans().Sum(x => x.Spans);
        var h = s.Live.Grids.Where(g => Math.Abs(g.A.Y - g.B.Y) < 1).OrderBy(g => g.A.Y).ToList(); var x = e.Lv.Els.Where(c => c.Cat == Cat.Column).Select(c => c.A.X).Distinct().OrderBy(v => v).ToList(); double y = h[1].A.Y;
        // kafaz 2 × 2 m mbi aksin e dytë, mes kolonës së parë dhe të dytë; mur mes dy kolonave mbi aksin e tretë
        var k = new[] { new P2(x[0] + 2000, y - 1000), new P2(x[0] + 4000, y - 1000), new P2(x[0] + 4000, y + 1000), new P2(x[0] + 2000, y + 1000) }; for (int i = 0; i < 4; i++) Assert.True(e.Add(PlanTool.Wall, new[] { k[i], k[(i + 1) % 4] }), e.Message);
        Assert.True(e.Add(PlanTool.Wall, new[] { new P2(x[0], h[2].A.Y), new P2(x[1], h[2].A.Y) }), e.Message);
        e.SetTool(PlanTool.Beam); Assert.Equal(all - 1 + 2 - 1, e.FreeSpans().Sum(q => q.Spans)); Assert.True(e.BeamsOnAxes() > 0); var c = (k[0] + k[2]) / 2;
        Assert.DoesNotContain(e.Lv.Els.Where(b => b.Cat == Cat.Beam), b => Geo.Inside(b.Poly, c) || Geo.Inside(b.Poly, new P2((x[0] + x[1]) / 2, h[2].A.Y))); Assert.Contains(e.Lv.Els.Where(b => b.Cat == Cat.Beam), b => Geo.Inside(b.Poly, new P2(x[0] + 1000, y)));
    }

    [Fact]
    public void Kolonat_te_kryqezimet_e_dy_rrjetave_me_kend()
    {
        // rrjeta A–B / 1–2 drejt; C–D / 3–4 e kthyer 20° dhe mbi të parën; aksi 5 diagonal
        static Grid G(string n, P2 a, P2 b) => new() { Name = n, A = a, B = b };
        P2 T(double x, double y) => new P2(x, y).Rot(20 * Math.PI / 180) + new P2(4000, 1000);
        var g = new List<Grid> { G("A", new(-1000, 0), new(7000, 0)), G("B", new(-1000, 5000), new(7000, 5000)), G("1", new(0, -1000), new(0, 6000)), G("2", new(6000, -1000), new(6000, 6000)),
                                 G("C", T(-1000, 0), T(7000, 0)), G("D", T(-1000, 5000), T(7000, 5000)), G("3", T(0, -1000), T(0, 6000)), G("4", T(6000, -1000), T(6000, 6000)) };
        var l = PlanSnap.Crossings(g); Assert.Equal(8, l.Count); Assert.Equal(4, l.Count(c => c.Deg == 0)); Assert.Equal(4, l.Count(c => Math.Abs(c.Deg - 20) < 0.01));
        foreach (var q in new[] { T(0, 0), T(6000, 0), T(0, 5000), T(6000, 5000) }) Assert.Contains(l, c => (c.At - q).Len < 1 && Math.Abs(c.Deg - 20) < 0.01);
        g.RemoveRange(4, 4); g.Add(G("5", new(-1000, 1000), new(7000, 4000))); l = PlanSnap.Crossings(g); Assert.Equal(6, l.Count);      // diagonalja: edhe me 1 dhe 2
        var p = NewProject.Create(); p.Grids.Clear(); p.Grids.AddRange(new[] { G("C", T(-1000, 0), T(7000, 0)), G("D", T(-1000, 5000), T(7000, 5000)), G("3", T(0, -1000), T(0, 6000)) });
        var s = new PlanSession(p, new PlanFile(), null, new Urim()); var e = new PlanEditor(s, s.Live.Levels.OrderBy(x => x.Elev).ElementAt(1)); e.SetTool(PlanTool.Column); Assert.Equal(2, e.ColumnsAtCrossings()); Assert.Equal(0, e.ColAngle);
        Assert.All(s.Live.Of(Cat.Column), c => Assert.Equal(20, c.Angle * 180 / Math.PI, 2));
    }

    [Fact]
    public void Orto_ndjek_edhe_akset_e_kthyera()
    {
        static P2 D(double deg, double l) => new P2(l, 0).Rot(deg * Math.PI / 180);
        var o = new P2(100, 200); double[] a = { 20 }; void Is(P2 want, P2 got) => Assert.True((want - got).Len < 0.01, $"{got} ≠ {want}");
        Is(o + D(20, 1000), PlanSnap.Constrain(o, o + D(20, 1000), true, along: a)); Is(o + D(110, 700), PlanSnap.Constrain(o, o + D(110, 700), true, along: a));
        Is(o + D(0, 1000 * Math.Cos(8 * Math.PI / 180)), PlanSnap.Constrain(o, o + D(8, 1000), true, along: a)); Is(o + D(20, 1000 * Math.Cos(8 * Math.PI / 180)), PlanSnap.Constrain(o, o + D(12, 1000), true, along: a));
        // te programi: trau i ri nga një kryqëzim i rrjetës së kthyer shkon sipas aksit të saj; te rrjeta e drejtë vetëm X/Y
        var p = NewProject.Create(); p.Grids.Clear(); P2 T(double x, double y) => new P2(x, y).Rot(20 * Math.PI / 180) + new P2(30000, 0);
        p.Grids.AddRange(new[] { new Grid { Name = "A", A = new(-1000, 0), B = new(9000, 0) }, new Grid { Name = "1", A = new(0, -1000), B = new(0, 9000) }, new Grid { Name = "B", A = T(-1000, 0), B = T(9000, 0) }, new Grid { Name = "2", A = T(0, -1000), B = T(0, 9000) } });
        var s = new PlanSession(p, new PlanFile(), null, new Urim()); var e = new PlanEditor(s, s.Live.Levels.OrderBy(x => x.Elev).ElementAt(1)) { Ortho = true, SnapOn = false, TrackOn = false }; e.SetTool(PlanTool.Beam);
        e.Click(T(0, 0), Tol); e.Move(T(5000, 300), Tol); Is(T(5000, 0), e.Cursor); e.Move(T(-200, 4000), Tol); Is(T(0, 4000), e.Cursor); e.Key("Escape"); e.Key("Escape"); e.SetTool(PlanTool.Beam);
        e.Click(new P2(0, 0), Tol); e.Move(D(20, 5000), Tol); Is(new P2(D(20, 5000).X, 0), e.Cursor);
    }

    [Fact]
    public void Claude_pasqyron_perserit_dhe_vendos_kolona_te_akset()
    {
        var s = new PlanSession(NewProject.Create(), new PlanFile(), null, new Urim()); string lv = s.Live.Levels.OrderBy(l => l.Elev).ElementAt(1).Name; int N() => s.Live.Of(Cat.Column).Count();
        (bool Ok, string T) Run(string j) { var r = PlanScript.Run(s, System.Text.Json.Nodes.JsonNode.Parse(j)!.AsArray(), lv); return (r.Item1, r.Item2); }
        var (ok, t) = Run("""[{"do":"add_column","x":-1000,"y":-1000,"b":40,"h":60}]"""); Assert.True(ok, t); int one = N(); string id = new PlanEditor(s, s.Live.Levels.First(l => l.Name == lv)).Lv.Els.First(c => c.Cat == Cat.Column && !c.Below).Id; Assert.True(one > 0);
        (ok, t) = Run($$"""[{"do":"mirror","ids":["{{id}}"],"x":-1500,"y":0,"angle":90}]"""); Assert.True(ok, t); Assert.Equal(2 * one, N()); Assert.Contains(s.Live.Of(Cat.Column), c => Math.Abs(c.P1.X + 20000) < 1);
        (ok, t) = Run($$"""[{"do":"array","ids":["{{id}}"],"n":3,"dx":0,"dy":-500},{"do":"array","ids":["{{id}}"],"n":4,"x":-1000,"y":-3000}]"""); Assert.True(ok, t); Assert.Equal((2 + 2 + 3) * one, N()); Assert.Contains(s.Live.Of(Cat.Column), c => (c.P1.XY - new P2(10000, -30000)).Len < 1);
        (ok, t) = Run("""[{"do":"add_column","at":"axes","b":50,"h":50}]"""); Assert.True(ok, t); Assert.True(N() > 7 * one);
        (ok, t) = Run($$"""[{"do":"mirror","ids":["{{id}}"],"axis":"ZZ"}]"""); Assert.False(ok); Assert.Contains("ZZ", t); (ok, t) = Run($$"""[{"do":"array","ids":["{{id}}"],"n":3}]"""); Assert.False(ok); Assert.Contains("dx", t);
    }

    [Fact]
    public void Vargu_ne_rresht_ne_rrjete_dhe_ne_rreth()
    {
        var e = Open(Demo.Plans()); var c = e.Lv.Els.First(x => x.Cat == Cat.Column && !x.Below); int st = PlanLevel.Stack(e.S.Live, c.E).Count, all = e.S.Live.Elements.Count; var far = new P2(0, -60000);
        e.Select(new[] { c.Id }); Assert.True(e.By(far, PlanTool.Copy)); all += st; c = e.Lv.Els.First(x => x.Cat == Cat.Column && (x.A - c.A - far).Len < 1); int Count() => e.Lv.Els.Count(x => x.Cat == Cat.Column && x.A.Y < -30000);
        // rresht: 4 me hap 350 cm
        e.Select(new[] { c.Id }); e.ArrayN = 4; e.Start(PlanTool.Array); Assert.Equal(c.A, e.Base); e.Move(c.A + new P2(900, 0), Tol); Assert.Equal(3, e.Ghost.Count); Type(e, "350"); e.Key("Enter");
        Assert.Equal(4, Count()); for (int k = 1; k < 4; k++) Assert.Contains(e.Lv.Els, x => (x.A - c.A - new P2(3500 * k, 0)).Len < 1); Assert.Contains("varg 4 · çdo 350 cm", e.S.File.Ops[^1].Text); Assert.Equal(all + 3 * st, e.S.Live.Elements.Count);
        // i dyti herë: të njëjtat vende janë zënë
        int ops = e.S.File.Ops.Count; e.Select(new[] { c.Id }); Assert.False(e.ArrayBy(new P2(3500, 0))); Assert.Equal(ops, e.S.File.Ops.Count); e.Undo(); Assert.Equal(1, Count());
        // distanca gjithsej, dhe rrjeta 3 × 2
        e.Select(new[] { c.Id }); e.ArrayTotal = true; Assert.True(e.ArrayBy(new P2(9000, 0))); Assert.Contains(e.Lv.Els, x => (x.A - c.A - new P2(3000, 0)).Len < 1); e.Undo(); e.ArrayTotal = false;
        e.Select(new[] { c.Id }); e.ArrayForm = ArrayForm.Grid; e.ArrayN = 3; e.ArrayM = 2; e.ArrayRow = -4000; Assert.True(e.ArrayBy(new P2(5000, 0))); Assert.Equal(6, Count()); Assert.Contains(e.Lv.Els, x => (x.A - c.A - new P2(10000, -4000)).Len < 1); e.Undo();
        // në rreth: 6 kolona çdo 60°, secila e kthyer nga qendra
        e.Select(new[] { c.Id }); e.ArrayForm = ArrayForm.Ring; e.ArrayN = 6; e.Start(PlanTool.Array); Assert.Null(e.Base); Assert.Contains("qendrën", e.Prompt); var o = c.A + new P2(0, 5000); e.Move(o, Tol); Assert.Equal(5, e.Ghost.Count); e.Click(o, Tol);
        Assert.Equal(6, Count()); var ring = e.Lv.Els.Where(x => x.Cat == Cat.Column && x.A.Y < -30000).ToList(); Assert.All(ring, x => Assert.Equal(5000, (x.A - o).Len, 1)); Assert.Equal(6, ring.Select(x => Math.Round(((Math.Atan2(x.A.Y - o.Y, x.A.X - o.X) - x.E.Angle) * 180 / Math.PI + 720) % 180, 1) % 180).Count()); Assert.Single(ring.Select(x => Math.Round(((Math.Atan2(x.A.Y - o.Y, x.A.X - o.X) - x.E.Angle) * 180 / Math.PI + 720.001) % 180, 1)).Distinct());
        Assert.Equal(PlanTool.Select, e.Tool); e.ArrayForm = ArrayForm.Row; e.ArrayN = 200; e.Select(e.Lv.Els.Select(x => x.Id).ToList()); Assert.False(e.ArrayBy(new P2(3000, 0))); Assert.Contains("ul numrin", e.Message);
    }

    [Fact]
    public void Vijat_me_hark_pasqyrohen_dhe_perseriten()
    {
        var e = Open(Demo.Plans()); e.S.Notes.Lines.Clear(); var l = new PlanLine { Id = "v1", Level = e.Level.Id, Form = LineForm.Poly, P = { new P2(0, 0), new P2(4000, 0), new P2(4000, 3000) }, Bulge = new() { 0.4, 0 } }; e.S.Notes.Lines.Add(l); e.Refresh(true);
        var pts = l.Pts().Select(q => PlanEdit.Across(q, new P2(-1000, 0), 90)).ToList(); e.SelectLines(new[] { "v1" }); Assert.True(e.MirrorAt(new P2(-1000, 0), 90), e.Message); Assert.Equal(2, e.Lines.Count());
        Assert.True(Same(pts, e.Lines.First(x => x.Id != "v1").Pts(), 2)); e.SelectLines(new[] { "v1" }); e.ArrayN = 3; e.Start(PlanTool.Array); e.Move(e.Base!.Value + new P2(100, 0), Tol); Type(e, "500"); e.Key("Enter"); Assert.Equal(4, e.Lines.Count());
    }

    /// <summary>Një ndërtesë dhe pasqyra e saj kanë të njëjtën strukturë: çdo element merr të njëjtin gjykim.</summary>
    [Theory]
    [InlineData("Plans", 90)] [InlineData("Plans", 30)] [InlineData("PlansOrganic", 0)]
    public void Ndertesa_e_pasqyruar_ka_te_njejtat_kontrolle(string demo, double axis)
    {
        VkProject P() => demo == "Plans" ? Demo.Plans() : Demo.PlansOrganic();
        var a = PlanSession.Build(P(), new PlanFile(), new Urim(), new()); var src = P(); var f = new PlanFile { Ops = { new PlanOp { Kind = PlanKinds.Mirror, Ids = src.Elements.Select(e => e.Id).ToList(), Base = new P2(0, 0), Angle = axis } } };
        foreach (var g in src.Grids) { g.A = PlanEdit.Across(g.A, new P2(0, 0), axis); g.B = PlanEdit.Across(g.B, new P2(0, 0), axis); if (g.C is { } c) { g.C = PlanEdit.Across(c, new P2(0, 0), axis); (g.A, g.B) = (g.B, g.A); } }
        var b = PlanSession.Build(src, f, new Urim(), new()); Assert.DoesNotContain(b.Log, l => l.Contains("nuk u zbatua"));
        string Sum(List<Vk.Core.Checks.ElementCheck> r) => string.Join(" · ", r.GroupBy(i => (i.Cat, i.Status)).OrderBy(g => g.Key.ToString()).Select(g => $"{g.Key}: {g.Count()}"));
        Assert.Equal(Sum(a.Checks), Sum(b.Checks));
    }
}
