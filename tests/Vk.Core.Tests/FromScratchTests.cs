using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Ndërtesa e vizatuar nga zero me mjetet e programit: gjetjet e provës me ndërtesa të rastësishme, secila me një rast të vogël.
/// </summary>
public class FromScratchTests
{
    static PlanSession New(string x = "5 5", string y = "5 5", int above = 2, int below = 0, double ground = 3200) =>
        new(NewProject.Create(new StartSpec { Name = "PROVA", X = x, Y = y, Above = above, Below = below, Roof = true, Ground = ground, Height = 3000, Under = 3000, Depth = 1200, Concrete = "C30/37" }), new PlanFile(), null, Urim.Default.Copy());

    static (bool Ok, string Text) Do(PlanSession s, string steps, string level = "PERDHE") { var r = PlanScript.Run(s, JsonNode.Parse("[" + steps + "]")!.AsArray(), level); return (r.Item1, r.Item2); }
    static void Must(PlanSession s, string steps, string level = "PERDHE") { var (ok, t) = Do(s, steps, level); Assert.True(ok, t); }

    static string Cols(int nx, int ny, int step = 500, int b = 40, int h = 40) => string.Join(",", from i in Enumerable.Range(0, nx) from j in Enumerable.Range(0, ny) select $"{{\"do\":\"add_column\",\"b\":{b},\"h\":{h},\"x\":{i * step},\"y\":{j * step}}}");
    const string Axes = "{\"do\":\"add_beam\",\"at\":\"axes\",\"b\":30,\"h\":50}";
    static List<Element> BeamsAt(PlanSession s, double z) => s.Live.Of(Cat.Beam).Where(e => Math.Abs(Math.Max(e.P1.Z, e.P2.Z) - z) < 5).ToList();

    // ------------------------------------------------------------------------------------------------ muri mbi tra

    [Fact]
    public void AWallDrawnOverABeamTakesItsPlace()
    {
        // i njëjti plan në dy radhë: muri para trarëve dhe pas tyre
        string wall = "{\"do\":\"add_wall\",\"b\":25,\"x\":0,\"y\":0,\"x2\":500,\"y2\":0}";
        var before = New(); Must(before, Cols(3, 3)); Must(before, wall); Must(before, Axes); Must(before, Axes, "KATI 1");
        var after = New(); Must(after, Cols(3, 3)); Must(after, Axes); Must(after, Axes, "KATI 1"); int n = BeamsAt(after, 0).Count, up = BeamsAt(after, after.Live.Levels.Single(l => l.Name == "KATI 1").Elev).Count; Must(after, wall);
        double z = after.Live.Levels.Single(l => l.Name == "KATI 1").Elev;
        // muri nis te themeli: zë vendin e një trau në çdo kat, të tjerët mbeten
        Assert.Equal((n - 1, up - 1), (BeamsAt(after, 0).Count, BeamsAt(after, z).Count));
        static IEnumerable<string> Key(IEnumerable<Element> l) => l.Select(e => string.Join(" ", new[] { e.P1.XY, e.P2.XY }.Select(q => $"{q.X:0},{q.Y:0}").OrderBy(x => x))).OrderBy(x => x);
        Assert.Equal(Key(BeamsAt(before, z)), Key(BeamsAt(after, z))); Assert.Equal(Key(BeamsAt(before, 0)), Key(BeamsAt(after, 0)));
    }

    [Fact]
    public void AShortWallShortensTheBeam_AndOneInTheMiddleSplitsIt()
    {
        var s = New("8", "5", above: 1); Must(s, "{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":0,\"y\":0},{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":800,\"y\":0}"); Must(s, "{\"do\":\"add_beam\",\"b\":30,\"h\":50,\"x\":0,\"y\":0,\"x2\":800,\"y2\":0}");
        double top = s.Live.Levels.Max(l => l.Elev); int all = s.Live.Of(Cat.Beam).Count(); Assert.True(all >= 1);
        Must(s, "{\"do\":\"add_wall\",\"b\":25,\"x\":0,\"y\":0,\"x2\":200,\"y2\":0}");
        var up = s.Live.Of(Cat.Beam).Where(e => Math.Max(e.P1.Z, e.P2.Z) > 100).ToList(); Assert.NotEmpty(up); Assert.All(up, e => Assert.Equal(6000, e.PlanLength, 0));
        Assert.True(top > 0); Assert.All(up, e => { Assert.Equal(2000, Math.Min(e.P1.X, e.P2.X), 0); Assert.Equal(8000, Math.Max(e.P1.X, e.P2.X), 0); });
        Must(s, "{\"do\":\"add_wall\",\"b\":25,\"x\":400,\"y\":0,\"x2\":500,\"y2\":0}");
        Assert.All(s.Live.Of(Cat.Beam).Where(e => Math.Max(e.P1.Z, e.P2.Z) > 100).GroupBy(e => e.P1.Z), g => Assert.Equal(new[] { "2000–4000", "5000–8000" }, g.Select(e => $"{Math.Min(e.P1.X, e.P2.X):0}–{Math.Max(e.P1.X, e.P2.X):0}").OrderBy(x => x)));
        Assert.Equal(s.Live.Elements.Count, s.Live.Elements.Select(e => e.Id).Distinct().Count());
        // një Ctrl+Z e kthen traun siç ishte
        Assert.True(s.Undo()); Assert.All(s.Live.Of(Cat.Beam).Where(e => Math.Max(e.P1.Z, e.P2.Z) > 100), e => Assert.Equal(6000, e.PlanLength, 0));
    }

    [Fact]
    public void NoBeamStaysInsideTheLiftShaft()
    {
        // trau përmes fushës, pastaj kafazi 200 × 200 mbi të
        var s = New("6", "6", above: 1); Must(s, Cols(2, 2, 600)); Must(s, "{\"do\":\"add_beam\",\"b\":30,\"h\":50,\"x\":0,\"y\":0,\"x2\":600,\"y2\":0},{\"do\":\"add_beam\",\"b\":30,\"h\":50,\"x\":0,\"y\":600,\"x2\":600,\"y2\":600},{\"do\":\"add_beam\",\"b\":25,\"h\":50,\"x\":300,\"y\":0,\"x2\":300,\"y2\":600}");
        Must(s, string.Join(",", new[] { (200, 200, 400, 200), (400, 200, 400, 400), (400, 400, 200, 400), (200, 400, 200, 200) }.Select(w => $"{{\"do\":\"add_wall\",\"b\":20,\"x\":{w.Item1},\"y\":{w.Item2},\"x2\":{w.Item3},\"y2\":{w.Item4}}}")));
        foreach (var g in s.Live.Of(Cat.Beam).Where(e => Math.Max(e.P1.Z, e.P2.Z) > 100 && Math.Abs(e.P1.X - 3000) < 1 && Math.Abs(e.P2.X - 3000) < 1).GroupBy(e => e.P1.Z))
            Assert.Equal(new[] { "0–2000", "4000–6000" }, g.Select(e => $"{Math.Min(e.P1.Y, e.P2.Y):0}–{Math.Max(e.P1.Y, e.P2.Y):0}").OrderBy(x => x));
        Assert.Contains(s.Live.Of(Cat.Beam), e => Math.Max(e.P1.Z, e.P2.Z) > 100 && Math.Abs(e.P1.X - 3000) < 1);
    }

    [Fact]
    public void NoStubIsLeftBetweenTheColumnAndTheCoreWall()
    {
        // kafazi 40 cm nga boshti i kolonës: copa mes tyre nuk është tra
        var s = New("6", "6", above: 1); Must(s, Cols(2, 2, 600)); Must(s, Axes); Do(s, Axes, "KATI 1");
        Must(s, string.Join(",", new[] { (0, 40, 220, 40), (220, 40, 220, 260), (220, 260, 0, 260), (0, 260, 0, 40) }.Select(w => $"{{\"do\":\"add_wall\",\"b\":25,\"x\":{w.Item1},\"y\":{w.Item2},\"x2\":{w.Item3},\"y2\":{w.Item4}}}")));
        var left = s.Live.Of(Cat.Beam).Where(e => Math.Abs(e.P1.X) < 1 && Math.Abs(e.P2.X) < 1).ToList(); Assert.NotEmpty(left);
        Assert.All(left, e => { Assert.Equal(2600, Math.Min(e.P1.Y, e.P2.Y), 0); Assert.Equal(6000, Math.Max(e.P1.Y, e.P2.Y), 0); });
        var p = PlanSession.Build(s.Live, new PlanFile(), s.Rules, new ManualFile()); Assert.DoesNotContain(p.Checks, c => c.Status == Status.NoRebar);
    }

    [Fact]
    public void TheClearDistanceDecidesWhatIsABeam()
    {
        // trau 30 mes një kolone 70 cm të thellë dhe murit: 100 cm nga boshti lënë 52.5 cm tra, 70 cm lënë vetëm 22.5 cm
        List<Element> Left(int wall)
        {
            var s = New("6", "6", above: 1); Must(s, "{\"do\":\"add_column\",\"b\":70,\"h\":40,\"x\":0,\"y\":0},{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":600,\"y\":0}"); Must(s, "{\"do\":\"add_beam\",\"b\":30,\"h\":50,\"x\":0,\"y\":0,\"x2\":600,\"y2\":0}");
            Must(s, $"{{\"do\":\"add_wall\",\"b\":25,\"x\":{wall},\"y\":0,\"x2\":{wall + 200},\"y2\":0}}"); return s.Live.Of(Cat.Beam).Where(e => Math.Max(e.P1.Z, e.P2.Z) > 100 && Math.Min(e.P1.X, e.P2.X) < 1000).ToList();
        }
        Assert.All(Left(100), e => Assert.Equal(1000, e.PlanLength, 0)); Assert.NotEmpty(Left(100)); Assert.Empty(Left(60));
    }

    [Fact]
    public void TheSlabFollowsTheWallThatTookTheBeamsPlace()
    {
        // trarë 60 × 30 rrotull, soleta deri te faqja e tyre e jashtme; muri i bazamentit 25 cm zë vendin e trarëve
        var s = New("6", "6", above: 1, below: 1); Must(s, Cols(2, 2, 600)); Must(s, "{\"do\":\"add_beam\",\"at\":\"axes\",\"b\":60,\"h\":30}");
        Assert.True(new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { SlabH = 180, All = false }.FillBay(default, true)); var slab = s.Live.Of(Cat.Slab).Single(); Box Around() => Geo.BoundsOf(s.Live.Of(Cat.Slab).Single().Outline.Select(q => q.XY)); double a = Around().W;
        Assert.Equal(6600, a, 0); Must(s, "{\"do\":\"add_wall\",\"basement\":true,\"b\":25,\"points\":[[0,0],[600,0],[600,600],[0,600],[0,0]]}");
        var walls = s.Live.Of(Cat.Wall).Where(w => Math.Abs(Beams.WallTop(s.Live, w)) < 5).ToList(); Assert.NotEmpty(walls); double outer = walls.Max(w => Math.Max(w.P1.X, w.P2.X)) - walls.Min(w => Math.Min(w.P1.X, w.P2.X)) + 250;
        Assert.Empty(BeamsAt(s, 0)); Assert.Equal(outer, Around().W, 0); Assert.Equal(outer, Around().H, 0); Assert.Equal(4, s.Live.Of(Cat.Slab).Single().Outline.Count);
        // muri i shkurtër: soleta bën shkallë te fundi i tij, ana tjetër mbetet te trau
        var h = New("9", "6", above: 1, below: 1); Must(h, "{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":0,\"y\":0},{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":900,\"y\":0},{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":0,\"y\":600},{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":900,\"y\":600}"); Must(h, "{\"do\":\"add_beam\",\"at\":\"axes\",\"b\":60,\"h\":30}");
        Assert.True(new PlanEditor(h, PlanScript.LevelOf(h.Live, "PERDHE")!) { SlabH = 180, All = false }.FillBay(default, true)); double full = Geo.Area(h.Live.Of(Cat.Slab).Single().Outline.Select(q => q.XY).ToList());
        Must(h, "{\"do\":\"add_wall\",\"basement\":true,\"b\":25,\"x\":0,\"y\":0,\"x2\":400,\"y2\":0}"); var cut = h.Live.Of(Cat.Slab).Single().Outline.Select(q => q.XY).ToList(); Assert.Equal(6, cut.Count);
        Assert.Equal((300 - 125) * 4300 / 1e6, (Math.Abs(full) - Math.Abs(Geo.Area(cut))) / 1e6, 2); Assert.True(h.Undo()); Assert.Equal(4, h.Live.Of(Cat.Slab).Single().Outline.Count);
    }

    [Fact]
    public void TheSlabReachesTheBeamAxisAlsoBesideAnLColumn()
    {
        // kolona L në qoshe del brenda fushës: soleta shkon prapë deri te faqja e jashtme e trarëve
        var s = New("6", "6", above: 1); foreach (var (x, y) in new[] { (0, 0), (600, 0), (0, 600), (600, 600) }) Must(s, $"{{\"do\":\"add_column\",\"b\":90,\"h\":90,\"t\":25,\"shape\":\"l\",\"x\":{x},\"y\":{y}}}"); Must(s, "{\"do\":\"add_beam\",\"at\":\"axes\",\"b\":60,\"h\":30}");
        Assert.True(new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { SlabH = 180, All = false }.FillBay(new P2(3000, 3000))); var b = Geo.BoundsOf(s.Live.Of(Cat.Slab).Single().Outline.Select(q => q.XY));
        Assert.True(b.W >= 6550 && b.H >= 6550, $"{b.W:0} × {b.H:0}");
    }

    [Fact]
    public void ASecondCantileverIsNotPutOnTheFirst()
    {
        // soletë e vetme mbi tri fusha: konsoli i fushës së parë zihet, i dyti po aty nuk vihet, te fusha tjetër po
        var s = New("5 5 5", "5", above: 1); Must(s, Cols(4, 2)); Must(s, Axes); Assert.True(new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { SlabH = 180, All = false }.FillBay(default, true)); int n = s.Live.Of(Cat.Slab).Count();
        static string At(int x, bool whole = false) => $"{{\"do\":\"add_cantilever\",\"x\":{x},\"y\":0,\"out\":120,\"whole\":{(whole ? "true" : "false")}}}";
        Must(s, At(250)); Assert.Equal(n + 1, s.Live.Of(Cat.Slab).Count()); var (ok, text) = Do(s, At(250)); Assert.False(ok); Assert.Contains("konsol", text);
        Assert.False(Do(s, At(1250, whole: true)).Ok); Assert.Equal(n + 1, s.Live.Of(Cat.Slab).Count());
        Must(s, At(750)); Must(s, At(1250)); Assert.Equal(n + 3, s.Live.Of(Cat.Slab).Count()); Assert.Empty(SamePlace.Slabs(s.Live));
    }

    [Fact]
    public void TheStairOpeningIsNotFilledWithASecondSlab()
    {
        // shkalla zë pothuaj gjysmën e fushës; "soleta e gjithë katit" sërish nuk e mbush hapjen e saj
        var s = New("4", "7.5", above: 2); Must(s, "{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":0,\"y\":0},{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":400,\"y\":0},{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":0,\"y\":750},{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":400,\"y\":750}"); Must(s, Axes); Do(s, Axes, "KATI 1");
        bool Fill() => new PlanEditor(s, PlanScript.LevelOf(s.Live, "KATI 1")!) { SlabH = 160, All = false }.FillBay(default, true);
        Assert.True(Fill()); Must(s, "{\"do\":\"add_stair\",\"shape\":\"u\",\"x\":30,\"y\":105,\"x2\":290,\"y2\":590}"); int n = s.Live.Of(Cat.Slab).Count(); double z = s.Live.Levels.Single(l => l.Name == "KATI 1").Elev;
        Assert.Contains(s.Live.Of(Cat.Slab), e => Math.Abs(e.Outline[0].Z - z) < 5 && e.Holes.Count == 1); Assert.False(Fill()); Assert.Equal(n, s.Live.Of(Cat.Slab).Count());
        Assert.False(new PlanEditor(s, PlanScript.LevelOf(s.Live, "KATI 1")!) { SlabH = 160, All = false }.FillBay(new P2(3500, 1000)));
    }

    [Fact]
    public void TheJoistSlabAndItsCantileverFollowTheWallTogether()
    {
        // trau 80 cm zëvendësohet nga muri 25 cm: soleta me traveta dhe konsoli përtej saj vijnë të dyja te faqja e murit, pa u mbuluar
        var s = New("6", "6", above: 1, below: 1); Must(s, Cols(2, 2, 600)); Must(s, "{\"do\":\"add_beam\",\"at\":\"axes\",\"b\":80,\"h\":30}");
        Assert.True(new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { NewSlab = SlabKind.JoistOne, SlabH = 300, All = false }.FillBay(default, true)); Must(s, "{\"do\":\"add_cantilever\",\"x\":300,\"y\":0,\"out\":120,\"h\":20}");
        Must(s, "{\"do\":\"add_wall\",\"basement\":true,\"b\":25,\"x\":0,\"y\":0,\"x2\":600,\"y2\":0}"); Assert.Empty(SamePlace.Slabs(s.Live));
        var main = s.Live.Of(Cat.Slab).Single(e => PlanSheet.KindOf(e) == SlabKind.JoistOne); Assert.Equal(-125, main.Outline.Min(q => q.Y), 0); Assert.Equal(-125, s.Live.Of(Cat.Slab).Single(e => e.Id != main.Id).Outline.Max(q => q.Y), 0);
    }

    [Fact]
    public void ACantileverBeyondAOneWayJoistFloorIsHeldByTheBeam()
    {
        // travetat njëdrejtimëshe nuk janë pllakë te modeli: konsoli i plotë përtej traut lidhet me traun
        var s = New("6", "6", above: 1); Must(s, Cols(2, 2, 600)); Must(s, "{\"do\":\"add_beam\",\"at\":\"axes\",\"b\":80,\"h\":30}");
        Assert.True(new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { NewSlab = SlabKind.JoistOne, SlabH = 300, All = false }.FillBay(default, true)); Must(s, "{\"do\":\"add_cantilever\",\"x\":300,\"y\":0,\"out\":120,\"h\":20}");
        var can = s.Live.Of(Cat.Slab).Single(e => PlanSheet.KindOf(e) == SlabKind.Solid); var m = StructModel.Of(s.Live, s.Rules); Assert.DoesNotContain(m.Issues, i => i.Code == IssueCode.Loose);
        // pllaka e konsolit ka nyje të përbashkëta me traun
        var own = m.Plates.Where(q => q.Elem == can.Id && !q.Skin).SelectMany(q => q.N).ToHashSet(); Assert.True(m.Bars.Where(b => Math.Abs(m.At(b.A).Y) < 1 && Math.Abs(m.At(b.A).Z - m.At(b.B).Z) < 1).SelectMany(b => new[] { b.A, b.B }).Distinct().Count(own.Contains) >= 5);
    }

    [Fact]
    public void ThePanelBesideTheCoreIsNotACantilever()
    {
        // kafazi te cepi i fushës sipër: fusha poshtë tij mbahet nga katër anët, pa moment konsoli 6 m
        var s = New("5.1 6.5", "5.8 4.2 4.55", above: 1); Must(s, string.Join(",", new[] { 0, 510, 1160 }.SelectMany(x => new[] { 0, 580, 1000, 1455 }.Select(y => $"{{\"do\":\"add_column\",\"b\":60,\"h\":60,\"x\":{x},\"y\":{y}}}")))); Must(s, "{\"do\":\"add_beam\",\"at\":\"axes\",\"b\":30,\"h\":60}");
        Must(s, string.Join(",", new[] { (510, 1000, 710, 1000), (710, 1000, 710, 1245), (710, 1245, 510, 1245), (510, 1245, 510, 1000) }.Select(w => $"{{\"do\":\"add_wall\",\"b\":30,\"x\":{w.Item1},\"y\":{w.Item2},\"x2\":{w.Item3},\"y2\":{w.Item4}}}")));
        Assert.True(new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { SlabH = 160, All = false }.FillBay(default, true)); var p = PlanSession.Build(s.Live, new PlanFile(), s.Rules, new ManualFile()).P;
        var fd = SlabDesign.Run(p, s.Rules).Single(f => Math.Abs(f.Fl.Z) < 5); Assert.True(fd.Panels.Count >= 6); Assert.All(fd.Panels, x => { Assert.Equal(0, x.Nib.Max(), 1); Assert.All(x.Kind, k => Assert.Equal("hapësirë", k)); });
    }

    [Fact]
    public void ARingWithOneWalledSideIsClosedByTheOthers()
    {
        var s = New("6", "6", above: 1, below: 1); Must(s, Cols(2, 2, 600)); Must(s, "{\"do\":\"add_wall\",\"basement\":true,\"b\":30,\"x\":0,\"y\":0,\"x2\":600,\"y2\":0}"); int one = s.Live.Of(Cat.Wall).Count();
        var (ok, text) = Do(s, "{\"do\":\"add_wall\",\"basement\":true,\"b\":30,\"points\":[[0,0],[600,0],[600,600],[0,600],[0,0]]}"); Assert.True(ok, text); Assert.Contains("1 anë kishte tashmë mur", text);
        Assert.Equal(4 * one, s.Live.Of(Cat.Wall).Count()); Assert.Empty(SamePlace.Find(s.Live, Cat.Wall));
        // muri i dytë në të njëjtin vend nuk vihet; ai më i gjatë vihet vetëm ku mungon
        Assert.False(Do(s, "{\"do\":\"add_wall\",\"basement\":true,\"b\":30,\"x\":0,\"y\":0,\"x2\":600,\"y2\":0}").Ok);
        var part = LineDraw.Unwalled(s.Live, new P2(0, 0), new P2(9000, 0), s.Live.Levels.Min(l => l.Elev), 0); Assert.Single(part); Assert.Equal(6000, part[0].A.X, 0); Assert.Equal(9000, part[0].B.X, 0);
    }

    // ------------------------------------------------------------------------------------------------ soleta dy herë

    [Fact]
    public void CopyingToAFloorDoesNotPutASecondSlab()
    {
        var s = New("6", "6", above: 1); Must(s, Cols(2, 2, 600)); Must(s, Axes); foreach (var l in new[] { "PERDHE", "KATI 1" }) { Do(s, Axes, l); var fe = new PlanEditor(s, PlanScript.LevelOf(s.Live, l)!) { SlabH = 180, All = false }; Assert.True(fe.FillBay(new P2(3000, 3000)), l + " " + fe.Message); }
        var slab = s.Live.Of(Cat.Slab).Single(e => Math.Abs(e.Outline.Max(q => q.Z)) < 1); int n = s.Live.Of(Cat.Slab).Count();
        var (ok, text) = Do(s, $"{{\"do\":\"copy_to_levels\",\"ids\":[\"{slab.Id}\"],\"to\":[\"KATI 1\"]}}"); Assert.False(ok); Assert.Contains("ka tashmë soletë", text); Assert.Equal(n, s.Live.Of(Cat.Slab).Count());
        Assert.Empty(SamePlace.Slabs(s.Live));
        // kur ndodh në një model tjetër, programi e thotë
        var p = PlanEdit.GeoClone(s.Live); var x = PlanEdit.GeoClone(s.Live).Elements.Single(e => e.Id == slab.Id); x.Id = "dyfish"; p.Elements.Add(x); var two = Assert.Single(SamePlace.Slabs(p)); Assert.Equal("dyfish", two.B.Id);
        Assert.Contains(SamePlace.Warnings(p), w => w.Contains("dy soleta mbulojnë njëra-tjetrën") && w.Contains("m²"));
        // soleta brenda vrimës së tjetrës nuk është dyfish
        x.Outline = x.Outline.Select(q => new P3(3000 + (q.X - 3000) * 0.4, 3000 + (q.Y - 3000) * 0.4, q.Z)).ToList(); p.Elements.Single(e => e.Id == slab.Id).Holes.Add(x.Outline.ToList()); Assert.Empty(SamePlace.Slabs(p));
    }

    /// <summary>Pa trarë: kolonat e mbyllin fushën dhe një klikim vë gjithë soletën, deri te faqja e jashtme e kolonave.</summary>
    [Fact]
    public void AFloorWithoutBeamsTakesItsSlabWithOneClick()
    {
        var s = New(above: 1); Must(s, Cols(3, 3)); var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { All = false, SlabH = 220 };
        Assert.True(ed.FillBay(new P2(2500, 2500)), ed.Message); var slab = Assert.Single(s.Live.Of(Cat.Slab)); Assert.Equal(10.4 * 10.4, Math.Abs(Geo.Area(slab.Outline.Select(q => q.XY).ToList())) / 1e6, 1);
        Assert.False(ed.FillBay(new P2(7500, 7500))); Assert.Contains("e ka soletën", ed.Message);
        // forma L: këndi pa kolonë mbetet jashtë
        var l = New(above: 1); Must(l, Cols(3, 2) + "," + Cols(2, 1).Replace("\"y\":0", "\"y\":1000")); ed = new PlanEditor(l, PlanScript.LevelOf(l.Live, "PERDHE")!) { All = false, SlabH = 220 };
        Assert.False(ed.FillBay(new P2(7500, 7500))); Assert.True(ed.FillBay(default, true), ed.Message); slab = Assert.Single(l.Live.Of(Cat.Slab)); Assert.Equal(10.4 * 5.4 + 5.4 * 5, Math.Abs(Geo.Area(slab.Outline.Select(q => q.XY).ToList())) / 1e6, 1);
    }

    /// <summary>Trarë të sheshtë vetëm në skaje, më të gjerë se kolona: në drejtimin tjetër fushat i mbyllin kolonat.</summary>
    [Fact]
    public void WideEdgeBeamsDoNotKeepTheFlatFloorOpen()
    {
        var s = New("5 6", "7", above: 1); Must(s, string.Join(",", from x in new[] { 0, 500, 1100 } from y in new[] { 0, 700 } select $"{{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":{x},\"y\":{y}}}"));
        foreach (int y in new[] { 0, 700 }) Must(s, $"{{\"do\":\"add_beam\",\"b\":80,\"h\":30,\"points\":[[0,{y}],[500,{y}],[1100,{y}]]}}");
        var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { All = false, SlabH = 250 }; Assert.True(ed.FillBay(new P2(8000, 3500)), ed.Message); Assert.True(ed.FillBay(default, true) || s.Live.Of(Cat.Slab).Count() == 1, ed.Message);
        Assert.Equal(11.4 * 7.8, s.Live.Of(Cat.Slab).Sum(e => Math.Abs(Geo.Area(e.Outline.Select(q => q.XY).ToList()))) / 1e6, 0);
    }

    /// <summary>Klikimi që nuk vendos gjë e thotë pse; klikimi tjetër nuk e mban mesazhin e vjetër.</summary>
    [Fact]
    public void AClickThatPlacesNothingSaysWhy()
    {
        var s = New("5 5 5", "5", above: 1); Must(s, Cols(4, 2)); foreach (int x in new[] { 0, 1000 }) Must(s, $"{{\"do\":\"add_beam\",\"b\":30,\"h\":50,\"points\":[[{x},0],[{x + 500},0],[{x + 500},500],[{x},500],[{x},0]]}}");
        var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { All = false }; ed.SetTool(PlanTool.Slab); ed.SlabForm = SlabForm.Bay; int was = s.Version;
        ed.Click(new P2(7500, 2500), 100); Assert.Contains("e hapur mes", ed.Message); Assert.Equal(was, s.Version);
        ed.Click(new P2(2500, 2500), 100); Assert.DoesNotContain("e hapur", ed.Message); Assert.Single(s.Live.Of(Cat.Slab));
        ed.SetTool(PlanTool.Slab); ed.SlabForm = SlabForm.Bay; ed.Click(new P2(7500, 2500), 100); Assert.Contains("e hapur mes", ed.Message); ed.SlabForm = SlabForm.Rect; ed.Click(new P2(6000, 1000), 100); Assert.Equal("", ed.Message); Assert.Single(ed.Points);
    }

    /// <summary>Klikimi i dyfishtë me mjetin Kolonë: një kolonë, jo dy njëra mbi tjetrën; te kati tjetër i të njëjtit aks vendoset.</summary>
    [Fact]
    public void AColumnIsNotPlacedOverAnother()
    {
        var s = New("5 5", "5", above: 2); var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { All = false }; ed.SetTool(PlanTool.Column);
        ed.Click(new P2(5000, 0), 100); int n = s.Live.Of(Cat.Column).Count(); Assert.Equal(1, n); Assert.StartsWith("+ kolonë", ed.Message);
        ed.Click(new P2(5000, 0), 100); Assert.Equal(n, s.Live.Of(Cat.Column).Count()); Assert.Equal("Kolona: këtu ka tashmë kolonë", ed.Message);
        ed.Click(new P2(5600, 0), 10); Assert.Equal(n + 1, s.Live.Of(Cat.Column).Count());      // ngjitur me të parën: kolonë tjetër
        ed.All = true; ed.Click(new P2(5000, 0), 100); Assert.Equal(n + 1, s.Live.Of(Cat.Column).Count()); Assert.Equal("Kolona: këtu ka tashmë kolonë", ed.Message);
        var up = new PlanEditor(s, PlanScript.LevelOf(s.Live, "KATI 1")!) { All = false }; up.SetTool(PlanTool.Column); up.Click(new P2(5000, 0), 100);      // kati tjetër në të njëjtin aks: ka vend
        Assert.Empty(SamePlace.Find(s.Live, Cat.Column)); Assert.True(s.Live.Of(Cat.Column).Count() == n + 2, up.Message);
        up.All = true; up.Click(new P2(5600, 0), 10); Assert.Equal(n + 2, s.Live.Of(Cat.Column).Count()); Assert.Contains("vetëm KATI 1", up.Message);      // kjo mbaron te KATI 1
    }

    /// <summary>"Te kryqëzimet e lira" te një plan ku kolonat mbarojnë: me "gjithë katet" thotë pse nuk vendos gjë, me "vetëm ky kat" i vazhdon lart.</summary>
    [Fact]
    public void ColumnsAtTheCrossingsContinueUpwardsOnlyInThisStorey()
    {
        var s = New("5 5", "5", above: 2); var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { All = false }; ed.SetTool(PlanTool.Column); Assert.Equal(6, ed.ColumnsAtCrossings());
        var up = new PlanEditor(s, PlanScript.LevelOf(s.Live, "KATI 1")!); up.SetTool(PlanTool.Column); Assert.Equal(0, up.ColumnsAtCrossings()); Assert.Contains("vetëm KATI 1", up.Message);
        up.All = false; Assert.Equal(6, up.ColumnsAtCrossings()); Assert.Equal(12, s.Live.Of(Cat.Column).Count()); Assert.Empty(SamePlace.Find(s.Live, Cat.Column));
    }

    /// <summary>Vizatimi kat pas kati, "vetëm ky kat": kolona dhe muri i planit të KATIT 1 qëndrojnë mbi KATIN 1, jo në katin poshtë ku janë ato të vizatuara më parë.</summary>
    [Fact]
    public void FloorByFloorTheNewStoreyIsTheOneAboveThePlan()
    {
        var s = New("5 5", "5", above: 2); double Z(Element e) => Math.Min(e.P1.Z, e.P2.Z);
        foreach (string name in new[] { "PERDHE", "KATI 1" })
        {
            var l = PlanScript.LevelOf(s.Live, name)!; var ed = new PlanEditor(s, l) { All = false }; int c = s.Live.Of(Cat.Column).Count(), w = s.Live.Of(Cat.Wall).Count();
            ed.SetTool(PlanTool.Column); foreach (int x in new[] { 0, 5000 }) { ed.Click(new P2(x, 0), 100); Assert.StartsWith("+ kolonë", ed.Message); }
            Assert.True(ed.Add(PlanTool.Wall, new[] { new P2(0, 5000), new P2(5000, 5000) }), ed.Message);
            Assert.Equal(c + 2, s.Live.Of(Cat.Column).Count()); Assert.Equal(w + 1, s.Live.Of(Cat.Wall).Count());
            Assert.Equal(2, s.Live.Of(Cat.Column).Count(e => Math.Abs(Z(e) - l.Elev) < 1)); Assert.Equal(1, s.Live.Of(Cat.Wall).Count(e => Math.Abs(Z(e) - l.Elev) < 1));
        }
        Assert.Empty(SamePlace.Find(s.Live, Cat.Column)); Assert.Empty(SamePlace.Find(s.Live, Cat.Wall));
    }

    /// <summary>E njëjta ndërtesë e vizatuar njëherësh ("gjithë katet") dhe plan pas plani ("vetëm ky kat"): të njëjtat elemente, në të njëjtat kuota.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FloorByFloorGivesTheSameBuildingAsAllAtOnce(int below)
    {
        const string Core = "{\"do\":\"add_wall\",\"b\":25,\"points\":[[600,500],[600,750],[850,750],[850,500]]}", Fill = "{\"do\":\"fill_slab\",\"whole\":true,\"h\":20}";
        static List<string> Of(PlanSession s) => s.Live.Elements.Select(e => { P2 a = e.P1.XY, b = e.P2.XY; if (a.X > b.X + 1 || Math.Abs(a.X - b.X) <= 1 && a.Y > b.Y) (a, b) = (b, a);
            string z = e.Outline.Count > 2 ? $"{e.Outline.Max(q => q.Z):0} {Math.Abs(Geo.Area(e.Outline.Select(q => q.XY).ToList())) / 1e4:0}" : $"{a.X:0},{a.Y:0} {b.X:0},{b.Y:0} {Math.Min(e.P1.Z, e.P2.Z):0} {Math.Max(e.P1.Z, e.P2.Z):0}"; return $"{e.Cat} {e.B:0}x{e.H:0} {z}"; }).OrderBy(x => x, StringComparer.Ordinal).ToList();
        PlanSession Built() => New("6 5", "5 5", above: 3, below: below);
        string cols = string.Join(",", from x in new[] { 0, 600, 1100 } from y in new[] { 0, 500, 1000 } select $"{{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":{x},\"y\":{y}}}");
        // trarët dhe soleta me "gjithë katet" vlejnë për katet tip: PERDHE, KATI 1 e sipër, taraca
        var all = Built(); Must(all, cols); Must(all, Core); foreach (string at in new[] { "PERDHE", "KATI 1", "TARRACA" }) { Must(all, Axes, at); Must(all, Fill, at); }
        var one = Built(); var lv = one.Live.LevelsOf(""); for (int i = 0; i < lv.Count; i++) foreach (string step in new[] { cols, Core, Axes, Fill })
        {
            if (step is Axes or Fill ? i == 0 : i == lv.Count - 1) continue;       // te themeli nuk ka soletë, mbi taracë nuk ka kat
            var (ok, t) = PlanScript.Run(one, JsonNode.Parse("[" + step + "]")!.AsArray(), lv[i].Name, false); Assert.True(ok, $"{lv[i].Name}: {t}");
        }
        Assert.Empty(SamePlace.Find(one.Live, Cat.Column)); Assert.Empty(SamePlace.Find(one.Live, Cat.Wall)); var (a, b) = (Of(all), Of(one));
        Assert.True(a.SequenceEqual(b), $"{a.Count} dhe {b.Count}\nvetëm njëherësh:\n{string.Join("\n", a.Except(b).Take(12))}\nvetëm kat pas kati:\n{string.Join("\n", b.Except(a).Take(12))}");
    }

    /// <summary>Pika e dytë tepër afër të parës: mjeti thotë çfarë mungon; klikimi i dyfishtë në të njëjtin vend nuk thotë gjë.</summary>
    [Theory]
    [InlineData(PlanTool.Beam, "Trau: shumë i shkurtër")]
    [InlineData(PlanTool.Wall, "Muri: shumë i shkurtër")]
    [InlineData(PlanTool.Stair, "Shkalla: kutia është shumë e ngushtë")]
    [InlineData(PlanTool.Ramp, "Rampa: shumë e shkurtër")]
    public void ASecondPointTooCloseSaysWhatIsMissing(PlanTool tool, string text)
    {
        var s = New("5 5 5", "5", above: 1); var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!); ed.SetTool(tool); int was = s.Version;
        ed.Click(new P2(-9000, -9000), 100); Assert.Equal("", ed.Message); ed.Click(new P2(-9000, -9000), 100); Assert.Equal("", ed.Message);
        ed.Click(new P2(-8950, -8950), 100); Assert.StartsWith(text, ed.Message); Assert.Equal(was, s.Version); Assert.Single(ed.Points);
    }

    /// <summary>Vendi bosh mes dy pjesëve me trarë nuk është fushë.</summary>
    [Fact]
    public void TheYardBetweenTwoWingsWithBeamsIsNotABay()
    {
        var s = New("5 5 5", "5", above: 1); Must(s, Cols(4, 2)); foreach (int x in new[] { 0, 1000 }) Must(s, $"{{\"do\":\"add_beam\",\"b\":30,\"h\":50,\"points\":[[{x},0],[{x + 500},0],[{x + 500},500],[{x},500],[{x},0]]}}");
        var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { All = false }; Assert.False(ed.FillBay(new P2(7500, 2500)), ed.Message); Assert.Contains("e hapur mes", ed.Message); Assert.False(ed.FillBay(new P2(-3000, 2500))); Assert.Contains("kliko brenda", ed.Message); Assert.True(ed.FillBay(new P2(2500, 2500)), ed.Message); Assert.True(ed.FillBay(new P2(12500, 2500)), ed.Message); Assert.Equal(2, s.Live.Of(Cat.Slab).Count());
    }

    /// <summary>Mbështetjet që e mbajnë trupin të qëndrojë: tri pilota jo në një vijë po, një ose dy jo.</summary>
    [Fact]
    public void APartOnOnePileOrOnALineOfPilesTips()
    {
        static (P3, bool) V(double x, double y, double z = 0) => (new P3(x, y, z), true); static (P3, bool) H(double x, double y) => (new P3(x, y, 0), false);
        Assert.False(StructBuild.Steady(new[] { V(0, 0), H(500, 500), H(-500, 500), H(500, -500), H(-500, -500) })); Assert.False(StructBuild.Steady(new[] { V(0, 0), V(1800, 0) })); Assert.False(StructBuild.Steady(new[] { V(0, 0), V(1800, 1800), V(3600, 3600) }));
        Assert.True(StructBuild.Steady(new[] { V(0, 0), V(1800, 0), V(900, 1500) })); Assert.True(StructBuild.Steady(new[] { V(40000, 30000), V(41800, 30000), V(40000, 31800), V(41800, 31800) }));
    }

    /// <summary>Kolona e lirë mbi një pilotë thuhet para dërgimit te MIDAS; me soletën sipër vërejtja hiqet.</summary>
    [Fact]
    public void AFreeColumnOnOnePileIsReported()
    {
        VkProject Built(bool slab)
        {
            var s = New(above: 1); Must(s, Cols(3, 3)); if (slab) { var e = new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { All = true, SlabH = 220 }; Assert.True(e.FillBay(default, true), e.Message); }
            var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { All = true }; ed.OpenFound(); ed.SetTool(PlanTool.Found); ed.FoundMode = FoundMode.Caps; ed.WithTies = false; ed.Key("Enter"); return PlanSession.Build(s.Live, new PlanFile(), s.Rules, new ManualFile()).P;
        }
        var free = Built(false); var one = free.Elements.Count(PileDesign.IsPile) == free.Of(Cat.Foundation).Count(PileDesign.IsCap); Assert.True(one, "kokat duhet të kenë nga një pilotë");
        Assert.Contains(StructModel.Of(free, Urim.Default).Issues, i => i.Code == IssueCode.Tilts && i.Kind == IssueKind.Error); Assert.DoesNotContain(StructModel.Of(Built(true), Urim.Default).Issues, i => i.Code == IssueCode.Tilts);
    }

    // ------------------------------------------------------------------------------------------------ shkalla

    [Fact]
    public void TheStairTakesTheThicknessThatPasses_EvenBeforeTheFloorAbove()
    {
        const string stair = "{\"do\":\"add_stair\",\"shape\":\"u\",\"x\":30,\"y\":30,\"x2\":290,\"y2\":770";
        VkProject Drawn(string more) { var s = New("6", "8", above: 1, ground: 4400); Must(s, "{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":0,\"y\":0},{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":600,\"y\":0},{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":0,\"y\":800},{\"do\":\"add_column\",\"b\":40,\"h\":40,\"x\":600,\"y\":800}"); Must(s, stair + more + "}"); return s.Live; }
        var auto = Drawn(""); double t = auto.Of(Cat.Stair).Max(e => e.B); Assert.True(t > 180, $"{t}");
        // kati sipër mungon: kontrolli e thotë, por trashësia nuk ka faj
        var f = StairDesign.Run(auto, Urim.Default).SelectMany(c => c.Flights).ToList(); Assert.Contains(f, x => x.Fail && !x.Thin); Assert.DoesNotContain(f, x => x.Thin); Assert.All(f, x => Assert.Equal(0, x.TNeed));
        var say = Pipeline.ModelWarnings(auto, Urim.Default); Assert.Contains(say, w => w.Contains("nuk ka ku të mbështetet")); Assert.DoesNotContain(say, w => w.Contains("Trashësia vetëm nuk mjafton"));
        // vlera e shkruar mbetet ajo e përdoruesit
        Assert.All(Drawn(",\"t\":18").Of(Cat.Stair), e => Assert.Equal(180, e.B, 0));
    }

    // ------------------------------------------------------------------------------------------------ kokat e pilotave

    [Fact]
    public void WallCapsMeetAtTheCornerWithoutLyingOnEachOther()
    {
        var s = New("6 6 6", "6 6", above: 1, below: 1); Must(s, Cols(4, 3, 600)); Must(s, "{\"do\":\"add_wall\",\"basement\":true,\"b\":30,\"points\":[[0,0],[1800,0],[1800,1200],[0,1200],[0,0]]}");
        var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { All = true }; ed.OpenFound(); ed.SetTool(PlanTool.Found); ed.FoundMode = FoundMode.WallCaps; Assert.NotEmpty(ed.FoundAll); ed.Key("Enter");
        var done = PlanSession.Build(s.Live, new PlanFile(), s.Rules, new ManualFile()).P; var caps = done.Of(Cat.Foundation).Where(PileDesign.IsCap).ToList(); Assert.True(caps.Count >= 2, $"{caps.Count} · {ed.Message} · {string.Join(", ", s.Live.Of(Cat.Foundation).Select(e => e.Type + "|" + e.Role).Distinct())}");
        var piles = done.Elements.Where(PileDesign.IsPile).ToList(); Assert.NotEmpty(piles); double d = piles[0].B;
        for (int i = 0; i < caps.Count; i++) for (int j = i + 1; j < caps.Count; j++)
            Assert.True(Region2.Area(Region2.And(new[] { Region2.Of(caps[i].Outline.Select(q => q.XY).ToList()) }, new[] { Region2.Of(caps[j].Outline.Select(q => q.XY).ToList()) })) < 1e4, $"kokat {i} dhe {j}");
        for (int i = 0; i < piles.Count; i++) for (int j = i + 1; j < piles.Count; j++) Assert.True((piles[i].P2.XY - piles[j].P2.XY).Len >= 3 * d - 5, $"{(piles[i].P2.XY - piles[j].P2.XY).Len:0}");
    }
}
