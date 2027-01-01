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

    /// <summary>"Kopjo në kate" te THEMELI: trau dhe soleta e katit nuk bien mbi trarët lidhës a radierin, as me "zëvendëso".</summary>
    [Theory]
    [InlineData(FoundMode.Pads, false)]
    [InlineData(FoundMode.Pads, true)]
    [InlineData(FoundMode.Raft, false)]
    [InlineData(FoundMode.Raft, true)]
    public void CopyingToTheFoundationKeepsTheFoundation(FoundMode found, bool replace)
    {
        var s = New("6", "6", above: 1); Must(s, Cols(2, 2, 600)); Must(s, Axes); Must(s, "{\"do\":\"fill_slab\",\"whole\":true,\"h\":20}");
        var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { All = true }; ed.OpenFound(); ed.SetTool(PlanTool.Found); ed.FoundMode = found; ed.WithTies = true; ed.Key("Enter");
        var low = s.Live.Levels.MinBy(l => l.Elev)!; bool Low(Element e) => (e.Outline.Count > 2 ? e.Outline.Max(q => q.Z) : Math.Max(e.P1.Z, e.P2.Z)) is var z && Math.Abs(z - low.Elev) < 700;
        var before = s.Live.Elements.Where(Low).Select(e => e.Id).OrderBy(x => x).ToList(); Assert.NotEmpty(before); if (found == FoundMode.Pads) Assert.Equal(4, s.Live.Of(Cat.Beam).Count(e => e.Role.Length > 0));
        var ids = PlanLevel.Of(s.Live, PlanScript.LevelOf(s.Live, "PERDHE")!).Els.Where(e => !e.Below && e.Cat == (found == FoundMode.Pads ? Cat.Beam : Cat.Slab)).Select(e => $"\"{e.Id}\"").ToList(); Assert.NotEmpty(ids);
        var (ok, text) = Do(s, $"{{\"do\":\"copy_to_levels\",\"ids\":[{string.Join(",", ids)}],\"to\":[\"{low.Name}\"],\"replace\":{(replace ? "true" : "false")}}}");
        Assert.False(ok, text); Assert.Contains("aty është themeli", text); Assert.Equal(before, s.Live.Elements.Where(Low).Select(e => e.Id).OrderBy(x => x)); Assert.Empty(SamePlace.Warnings(s.Live));
    }

    [Fact]
    public void AColumnWithASingleLevelSaysThatTheFloorIsMissing()
    {
        var s = New(above: 0); foreach (var l in s.Live.Levels.Select(l => l.Name).Where(x => x != "PERDHE").ToList()) Must(s, $"{{\"do\":\"level_delete\",\"name\":\"{l}\"}}"); Assert.Single(s.Live.Levels);
        var ed = new PlanEditor(s, s.Live.Levels[0]) { All = true }; int n = s.Live.Elements.Count;
        Assert.False(ed.Add(PlanTool.Column, new[] { new P2(5000, 5000) })); Assert.Contains("nuk ka kat sipër", ed.Message); Assert.Equal(n, s.Live.Elements.Count);
        ed.SetTool(PlanTool.Column); ed.Click(new P2(5000, 5000), 100); Assert.Contains("nuk ka kat sipër", ed.Message); Assert.Equal(n, s.Live.Elements.Count);
    }

    [Fact]
    public void ASlabCopiedOverAnotherSaysSoAtOnce()
    {
        var s = New("6 6", "6", above: 0); Must(s, Cols(3, 2, 600)); Must(s, Axes); Must(s, "{\"do\":\"fill_slab\",\"x\":300,\"y\":300,\"h\":20}");
        var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { All = false }; string id = Assert.Single(ed.Lv.Els, e => e.Cat == Cat.Slab && !e.Below).Id;
        ed.Select(new[] { id }); Assert.True(ed.By(new P2(6000, 0), PlanTool.Copy)); Assert.DoesNotContain(ed.Last!.Effects, e => e.What.StartsWith("mbulon"));
        ed.Undo(); ed.Select(new[] { id }); Assert.True(ed.By(new P2(3000, 0), PlanTool.Copy)); Assert.Contains(ed.Last!.Effects, e => e.What.StartsWith("mbulon") && e.Impact == Impact.Bad && e.Value.EndsWith("m²"));
    }

    /// <summary>Qendra e një kolone L bie jashtë betonit të saj: kopja te një kat që e ka tashmë e njeh prapë si të njëjtin vend.</summary>
    [Theory]
    [InlineData("l")]
    [InlineData("t")]
    [InlineData("plus")]
    [InlineData("round")]
    [InlineData("rect")]
    public void AShapedColumnIsNotCopiedOverItself(string shape)
    {
        var s = New(above: 2); Must(s, $"{{\"do\":\"add_column\",\"shape\":\"{shape}\",\"b\":65,\"h\":65,\"x\":0,\"y\":0}}"); int n = s.Live.Of(Cat.Column).Count(); Assert.True(n > 2);
        string id = s.Live.Of(Cat.Column).MinBy(e => e.P1.Z)!.Id, low = s.Live.Levels.MinBy(l => l.Elev)!.Name;
        var (ok, text) = Do(s, $"{{\"do\":\"copy_to_levels\",\"ids\":[\"{id}\"],\"to\":[\"KATI 1\"]}}", low); Assert.False(ok, text); Assert.Contains("ka tashmë kolonë", text);
        Must(s, $"{{\"do\":\"copy_to_levels\",\"ids\":[\"{id}\"],\"to\":[\"KATI 1\"],\"replace\":true}}", low); Assert.Equal(n, s.Live.Of(Cat.Column).Count()); Assert.Empty(SamePlace.Find(s.Live, Cat.Column));
    }

    /// <summary>Kopja e një trau themeli që nuk ka më kolona mbi vete është tra i zakonshëm: llogaritja nuk ndalet.</summary>
    [Fact]
    public void AGroundBeamCopiedAwayFromItsColumnsIsAPlainBeam()
    {
        var s = New(above: 1); Must(s, Cols(3, 3)); Must(s, Axes); Must(s, Axes, s.Live.Levels.MinBy(l => l.Elev)!.Name); var log = new List<string>(); Pipeline.Detail(s.Live, s.Rules, log);
        var g = s.Live.Of(Cat.Beam).First(e => e.Role == GroundBeams.Role); Assert.NotNull(g.Ground); string low = s.Live.Levels.MinBy(l => l.Elev)!.Name;
        Must(s, $"{{\"do\":\"copy\",\"ids\":[\"{g.Id}\"],\"dx\":170,\"dy\":140}}", low); Assert.All(s.Live.Of(Cat.Beam).Where(e => e.Role == GroundBeams.Role), e => Assert.NotNull(e.Ground));
        foreach (var st in SelfTest.Run(s.Live, s.Rules, log)) Assert.True(st.Ok, $"{st.Stage} {st.Error}");
    }

    /// <summary>Kolona dhe muri që kalojnë disa kate bosh fshihen bashkë me to: asnjë element me lartësi zero, dhe kati i ri nuk i dyfishon.</summary>
    /// <summary>Lloji që programi nuk e armon e thotë menjëherë te ndryshimi dhe te kontrolli; të tjerat armohen.</summary>
    [Theory]
    [InlineData("solid", false)] [InlineData("cross", false)] [InlineData("joists", false)] [InlineData("waffle", true)] [InlineData("voided", true)] [InlineData("hollow", true)] [InlineData("predalle", true)] [InlineData("deck", true)]
    public void ASlabTypeThatIsNotDesignedSaysSo(string type, bool told)
    {
        var s = New(above: 0); Must(s, Cols(3, 3)); Must(s, Axes); Must(s, "{\"do\":\"fill_slab\",\"whole\":true,\"h\":25}"); var slab = Assert.Single(s.Live.Of(Cat.Slab), e => Math.Abs(e.Outline.Max(q => q.Z)) < 1);
        var (ok, text) = Do(s, $"{{\"do\":\"slab\",\"ids\":[\"{slab.Id}\"],\"type\":\"{type}\",\"h\":25}}"); Assert.True(ok, text); Assert.Equal(told, text.Contains("nuk armohet nga programi"));
        var c = PlanSession.Build(s.Live, new PlanFile(), Urim.Default.Copy(), new ManualFile()).Checks.Where(x => x.Cat == Cat.Slab).ToList(); Assert.NotEmpty(c);
        Assert.Equal(told, c.Any(x => x.Lines.Any(l => l.Value == "nuk llogaritet nga programi" && l.Fix.Length > 20))); Assert.Equal(!told, c.All(x => x.HasRebar));
    }

    /// <summary>Themeli që mbetet pa kolonë e thotë, në vend të "mungon rrjeta".</summary>
    [Fact]
    public void APadWithoutItsColumnAsksForTheColumn()
    {
        var s = New(above: 0); Must(s, Cols(2, 2)); Must(s, Axes); var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, "THEMELI")!); ed.SetTool(PlanTool.Found); ed.FoundMode = FoundMode.Pads; ed.Move(new P2(-90000, -90000), 50); ed.Place(); Assert.NotEmpty(s.Live.Of(Cat.Foundation));
        var col = s.Live.Of(Cat.Column).First(); var p = PlanEdit.GeoClone(s.Live); p.Elements.RemoveAll(e => e.Cat == Cat.Column && (e.P1.XY - col.P1.XY).Len < 1);
        var c = PlanSession.Build(p, new PlanFile(), Urim.Default.Copy(), new ManualFile()).Checks; Assert.True(c.Any(x => x.Cat == Cat.Foundation && x.Lines.Any(l => l.Name == "Kolona ose muri mbi themelin")), string.Join(" | ", c.Where(x => x.Cat == Cat.Foundation).Select(x => $"{x.Mark} {x.Section} {x.Where} {x.Status}")) + string.Join(" / ", p.Of(Cat.Foundation).Select(e => $"{e.Id} {e.Type} {e.Role}")));
        Assert.DoesNotContain(c, x => x.Cat == Cat.Foundation && x.Lines.Any(l => l.Name.StartsWith("Rrjeta e poshtme")));
    }

    /// <summary>Kolona e shkurtër mbi themelin që mbaron te përdhesja: shufrat me këmbë dhe kapak janë gjatësoret e saj.</summary>
    [Theory]
    [InlineData("round", 30, 30)] [InlineData("rect", 30, 60)]
    public void AShortColumnKeepsItsBars(string shape, int b, int h)
    {
        var s = New(above: 0, ground: 850); foreach (var (x, y) in new[] { (0, 0), (500, 0), (0, 500), (500, 500) }) Must(s, $"{{\"do\":\"add_column\",\"shape\":\"{shape}\",\"b\":{b},\"h\":{h},\"x\":{x},\"y\":{y}}}"); Must(s, Axes);
        var c = PlanSession.Build(s.Live, new PlanFile(), Urim.Default.Copy(), new ManualFile()).Checks.Where(x => x.Cat == Cat.Column).ToList(); Assert.NotEmpty(c); Assert.All(c, x => Assert.True(x.HasRebar, x.Mark));
    }

    /// <summary>Trau i pjerrët që hyn në ballkon nuk ia heq ballkonit hekurin.</summary>
    [Theory]
    [InlineData(5.0)] [InlineData(5.6)] [InlineData(5.7)] [InlineData(5.8)]
    public void ASkewedBeamAcrossABalconyKeepsItsBars(double m)
    {
        var p = new VkProject { Levels = { new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 } } }; int k = 0;
        for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) p.Elements.Add(new Element { Id = $"k{k++}", Cat = Cat.Column, Type = "K 40x40", B = 400, H = 400, P1 = new P3(i * 5000, j * 5000, 0), P2 = new P3(i * 5000, j * 5000, 3000) });
        void Beam(double x1, double y1, double x2, double y2) => p.Elements.Add(new Element { Id = $"t{k++}", Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = new P3(x1, y1, 3000), P2 = new P3(x2, y2, 3000) });
        Beam(0, 0, 5000, 0); Beam(5000, 0, 10000, 0); Beam(0, 5000, 5000, 5000); Beam(m * 1000 - 1900, 5950, m * 1000 + 1900, 5000); for (int i = 0; i < 3; i++) Beam(i * 5000, 0, i * 5000, 5000);
        void Slab(string id, double x0, double y0, double x1, double y1) => p.Elements.Add(new Element { Id = id, Cat = Cat.Slab, Type = "Soletë 16", B = 160, Outline = { new P3(x0, y0, 3000), new P3(x1, y0, 3000), new P3(x1, y1, 3000), new P3(x0, y1, 3000) } });
        Slab("s", -150, -150, 10150, 5150); Slab("b", -150, 5150, 10150, 6150);
        var s = PlanSession.Build(p, new PlanFile(), Urim.Default.Copy(), new ManualFile()); Assert.All(s.Checks.Where(c => c.Ids.Contains("b")), c => Assert.True(c.HasRebar, "ballkoni pa hekur"));
        Assert.Contains(s.Checks, c => c.Ids.Contains("b"));
    }

    /// <summary>Muri me majë nën kat ose me fund të ulur (nën tra, −30 cm) është mur i plotë, jo hapje: armohet në çdo kat.</summary>
    [Theory]
    [InlineData("KATI 1", "base", -30)] [InlineData("KATI 1", "base", -50)] [InlineData("KATI 1", "base", 40)] [InlineData("PERDHE", "top", -30)] [InlineData("PERDHE", "top", -50)] [InlineData("PERDHE", "top", -90)]
    [InlineData("KATI 1", "top", -60)] [InlineData("KATI 2", "top", -60)] [InlineData("PERDHE", "top", -150)] [InlineData("KATI 2", "base", 100)]
    public void AWallThatStopsShortOfTheFloorIsReinforced(string level, string end, int cm)
    {
        var s = New(above: 3); Must(s, Cols(3, 2)); Must(s, "{\"do\":\"add_wall\",\"b\":25,\"points\":[[500,100],[500,400]]}"); Must(s, Axes);
        var lv = s.Live.Levels.First(l => l.Name == level); string id = s.Live.Of(Cat.Wall).First(w => Math.Abs(w.P1.Z - lv.Elev) < 1).Id; var before = s.Live.Of(Cat.Wall).Count();
        var r = PlanScript.Run(s, JsonNode.Parse($"[{{\"do\":\"height\",\"ids\":[\"{id}\"],\"{end}\":{cm}}}]")!.AsArray(), level, false); Assert.True(r.Item1, r.Item2);
        var t = PlanSession.Build(s.Live, new PlanFile(), s.Rules, new ManualFile()); Assert.Equal(before, t.P.Of(Cat.Wall).Count());
        foreach (var w in t.P.Of(Cat.Wall))
        {
            Assert.True(w.Rebar.Count > 0, $"muri {w.P1.Z:0}…{w.P1.Z + w.H:0} pa hekur");
            // hekuri nuk del jashtë betonit të mureve të vijës: poshtë te këmba, sipër deri te kati i fundit
            Assert.All(w.Rebar.SelectMany(x => x.Curve), q => Assert.InRange(q.Z, s.Live.Levels.Min(l => l.Elev) - 1500, s.Live.Levels.Max(l => l.Elev) + 1500));
        }
    }

    /// <summary>Koka e zhvendosur pa pilotën: kontrolli thotë që mungon pilota, jo vetëm rrjeta.</summary>
    [Fact]
    public void ACapWithoutItsPilesAsksForThePiles()
    {
        var p = new VkProject { Levels = { new Level { Name = "THEMELI", Elev = 0 }, new Level { Name = "PERDHE", Elev = 3000 } } };
        p.Elements.Add(new Element { Id = "k", Cat = Cat.Column, Type = "K 40x40", B = 400, H = 400, P1 = new P3(0, 0, 0), P2 = new P3(0, 0, 3000) });
        p.Elements.Add(new Element { Id = "f", Cat = Cat.Foundation, Type = "KOKË 1P h80", B = 800, Outline = { new P3(-450, -450, 0), new P3(450, -450, 0), new P3(450, 450, 0), new P3(-450, 450, 0) } });
        p.Elements.Add(new Element { Id = "pl", Cat = Cat.Foundation, Type = "PILOTA D60", B = 600, H = 600, P1 = new P3(5000, 0, -18800), P2 = new P3(5000, 0, -800) });
        var s = PlanSession.Build(p, new PlanFile(), Urim.Default.Copy(), new ManualFile()); var c = s.Checks.First(x => x.Ids.Contains("f"));
        Assert.Contains(c.Lines, l => l.Name == "Pilotat nën kokë" && !l.Ok); Assert.DoesNotContain(c.Lines, l => l.Name.StartsWith("Rrjeta"));
    }

    /// <summary>Copa e traut midis një muri dhe një trau: me 15 cm dritë thuhet hapur, me 50 cm armohet.</summary>
    [Theory]
    [InlineData(400, true)] [InlineData(750, false)]
    public void ABeamStubBetweenTwoSupportsSaysHowShortItIs(double y, bool tooShort)
    {
        var p = Frame(new[] { 0.0, 3450 }, 2, 2);
        p.Elements.Add(new Element { Id = "w", Cat = Cat.Wall, Type = "MUR 25", B = 250, H = 3450, P1 = new P3(1500, y, 0), P2 = new P3(3500, y, 0) });
        p.Elements.Add(new Element { Id = "t", Cat = Cat.Beam, Type = "T 25x50", B = 250, H = 500, P1 = new P3(2500, 0, 3450), P2 = new P3(2500, y, 3450) });
        var c = PlanSession.Build(p, new PlanFile(), Urim.Default.Copy(), new ManualFile()).Checks.Single(k => k.Ids.Contains("t")); Assert.Equal(!tooShort, c.HasRebar);
        Assert.Equal(tooShort, c.Lines.Any(l => l.Name == "Drita e traut" && !l.Ok)); var m = BeamEnds.Warnings(p).Where(x => x.Contains("25x50")).ToList();
        if (tooShort) Assert.Contains(m, x => x.Contains("vetëm")); Assert.DoesNotContain(m, x => x.Contains("tra pa mbështetje"));
    }

    /// <summary>Kolona e lëvizur ose e rrotulluar fiks mbi një tjetër thuhet menjëherë, si te soletat.</summary>
    [Theory]
    [InlineData("{\"do\":\"move\",\"ids\":[\"A\"],\"dx\":500,\"dy\":0,\"follow\":false}", true)]
    [InlineData("{\"do\":\"rotate\",\"ids\":[\"A\",\"B\"],\"angle\":180}", false)]
    [InlineData("{\"do\":\"move\",\"ids\":[\"A\"],\"dx\":30,\"dy\":0,\"follow\":false}", false)]
    public void AColumnMovedOntoAnotherIsToldAtOnce(string step, bool told)
    {
        var s = New(above: 0); Must(s, Cols(2, 1)); var c = PlanLevel.Of(s.Live, PlanScript.LevelOf(s.Live, "PERDHE")!).Els.Where(e => e.Cat == Cat.Column && !e.Below).OrderBy(e => e.E.P1.X).ToList(); Assert.Equal(2, c.Count);
        var (ok, text) = Do(s, step.Replace("\"A\"", $"\"{c[0].Id}\"").Replace("\"B\"", $"\"{c[1].Id}\"")); Assert.True(ok, text); Assert.Equal(told, text.Contains("bie fiks mbi"));
    }

    /// <summary>Konsola 65 cm armohet me U: këmbët janë bashkë më të gjata se pjesa përgjatë, kontrolli duhet ta shohë hekurin.</summary>
    [Fact]
    public void AShortCantileverWithUBarsIsNotCalledBare()
    {
        var p = Frame(new[] { 0.0, 3450 }, 2, 2); p.Elements.Add(new Element { Id = "t", Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = new P3(-650, 0, 3450), P2 = new P3(0, 0, 3450) });
        var s = PlanSession.Build(p, new PlanFile(), Urim.Default.Copy(), new ManualFile()); Assert.NotEmpty(s.P.Elements.Single(e => e.Id == "t").Rebar);
        Assert.All(s.Checks.Where(k => k.Ids.Contains("t")), k => Assert.True(k.HasRebar, $"{k.Mark} {k.Where}: {string.Join("; ", k.Lines.Select(l => $"{l.Name} {l.Value}"))}"));
    }

    /// <summary>
    /// Kat i ri "si tarraca": soleta e re mbahet nga të gjitha kolonat edhe kur mbi tarracë vazhdon vetëm koka e shkallës (0) ose ka një kat bosh (1);
    /// kolona që kalon përmes një kati bosh (2) nuk merr një të dytë në të njëjtin vend.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AddedFloorsStandOnAllColumnsOnce(int k)
    {
        var p = Frame(new[] { 0.0, 3200, 6400, 8800 }, 3, 3); bool Top(Element e) => e.Id[1] == '3';
        if (k == 0) p.Elements.RemoveAll(e => Top(e) && new[] { e.P1, e.P2 }.Any(q => q.X > 5001 || q.Y > 5001)); else p.Elements.RemoveAll(Top);
        if (k == 2) { p.Elements.RemoveAll(e => e.Cat == Cat.Beam && e.Id[1] == '2'); foreach (var e in p.Of(Cat.Column).Where(e => e.Id[1] == '2')) e.P2 = new P3(e.P2.X, e.P2.Y, 8800); }
        var s = new PlanSession(p, new PlanFile(), null, Urim.Default.Copy()); Must(s, $"{{\"do\":\"level_add\",\"above\":\"{(k == 2 ? "KATI 3200" : "KATI 6400")}\",\"h\":300,\"count\":2,\"empty\":false}}", "KATI 0");
        var lv = s.Live.Levels.Select(l => l.Elev).OrderBy(z => z).ToList(); Assert.Equal(6, lv.Count); int[] want = k == 0 ? new[] { 9, 9, 9, 9, 4 } : k == 1 ? new[] { 9, 9, 9, 9, 0 } : new[] { 9, 9, 9, 9, 9 };
        for (int i = 0; i < want.Length; i++) { double z = (lv[i] + lv[i + 1]) / 2; Assert.Equal(want[i], s.Live.Of(Cat.Column).Count(e => e.P1.Z < z && e.P2.Z > z)); }
        Assert.Equal(k == 2 ? 3 * 12 : 4 * 12 + (k == 0 ? 4 : 0), s.Live.Of(Cat.Beam).Count()); Assert.Equal(s.Live.Elements.Count, s.Live.Elements.Select(e => e.Id).Distinct().Count());
    }

    /// <summary>Nëntokë e re me strukturë mbi nëntoka bosh: kolona që i kalon nuk dyfishohet; pa to, çdo nëntokë e re ka kolonat e veta.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ANewBasementDoesNotDoubleTheColumns(int empties)
    {
        var s = New(above: 2, below: 1); Must(s, Cols(3, 3)); foreach (var l in s.Live.Levels.Select(l => l.Name).ToList()) Do(s, Axes, l); string Low() => s.Live.Levels.OrderBy(l => l.Elev).Last(l => l.Elev < -100).Name;
        if (empties > 0) Must(s, $"{{\"do\":\"level_add\",\"above\":\"{Low()}\",\"h\":280,\"count\":{empties},\"empty\":true}}");
        foreach (var way in new[] { "above", "below" })
        {
            Must(s, $"{{\"do\":\"level_add\",\"{way}\":\"{Low()}\",\"h\":280,\"count\":1,\"empty\":false}}"); Assert.Empty(SamePlace.Find(s.Live, Cat.Column));
            var lv = s.Live.Levels.Select(l => l.Elev).OrderBy(z => z).ToList(); for (int i = 0; i + 1 < lv.Count; i++) { double z = (lv[i] + lv[i + 1]) / 2; Assert.Equal(9, s.Live.Of(Cat.Column).Count(e => e.P1.Z < z && e.P2.Z > z)); }
        }
    }

    /// <summary>Numri i kateve kur kolonat kalojnë kate bosh: katet hiqen dhe shtohen njëkohësisht, çdo kat ka çdo kolonë një herë.</summary>
    [Theory]
    [InlineData("THEMELI", "THEMELI", 4, 0)]
    [InlineData("PERDHE", "PERDHE", 7, 1)]
    [InlineData("THEMELI", "PERDHE", 3, 0)]
    [InlineData("PERDHE", "PERDHE", 6, 0)]
    public void SettingTheNumberOfFloorsKeepsOneColumnPerFloor(string empty1, string empty2, int above, int below)
    {
        var s = New(above: 2, below: 1); Must(s, Cols(3, 3)); foreach (var l in s.Live.Levels.Select(l => l.Name).ToList()) Do(s, Axes, l);
        foreach (var l in new[] { empty1, empty2 }.Distinct()) Must(s, $"{{\"do\":\"level_add\",\"above\":\"{l}\",\"h\":280,\"count\":{(empty1 == empty2 ? 2 : 1)},\"empty\":true}}");
        Must(s, $"{{\"do\":\"levels\",\"above\":{above},\"below\":{below}}}"); Assert.Empty(SamePlace.Find(s.Live, Cat.Column));
        var lv = s.Live.Levels.Select(l => l.Elev).OrderBy(z => z).ToList(); Assert.Equal(above + below + 1, lv.Count);
        for (int i = 0; i + 1 < lv.Count; i++) { double z = (lv[i] + lv[i + 1]) / 2; Assert.Equal(9, s.Live.Of(Cat.Column).Count(e => e.P1.Z < z && e.P2.Z > z)); }
    }

    /// <summary>Kopja në kate e një kolone që kalon disa kate: katet në mes e kanë tashmë, kopjet sipër ndalen te njëra-tjetra dhe origjinali mbetet.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CopyingATallColumnToAllFloorsLeavesOnePerFloor(bool replace)
    {
        var p = Frame(new[] { 0.0, 3200, 6400, 9600, 12800, 16000, 19200 }, 2, 2); p.Elements.RemoveAll(e => e.Cat == Cat.Column && e.P1.X < 1 && e.P1.Y < 1);
        p.Elements.Add(new Element { Id = "x", Cat = Cat.Column, Type = "K 50x50", B = 500, H = 500, P1 = new P3(0, 0, 3200), P2 = new P3(0, 0, 9600) });
        var s = new PlanSession(p, new PlanFile(), null, Urim.Default.Copy()); Must(s, $"{{\"do\":\"copy_to_levels\",\"ids\":[\"x\"],\"to\":\"all\",\"replace\":{(replace ? "true" : "false")}}}", "KATI 3200");
        var c = s.Live.Of(Cat.Column).Where(e => e.P1.X < 1 && e.P1.Y < 1).OrderBy(e => e.P1.Z).ToList(); Assert.Contains(c, e => e.Id == "x"); Assert.Empty(SamePlace.Find(s.Live, Cat.Column));
        Assert.Equal(0, c[0].P1.Z, 0); Assert.Equal(19200, c[^1].P2.Z, 0); for (int i = 1; i < c.Count; i++) Assert.Equal(c[i - 1].P2.Z, c[i].P1.Z, 0);
        // kolona e një kati mbi atë që kalon dy: nuk e fshin
        var (ok, text) = Do(s, $"{{\"do\":\"copy_to_levels\",\"ids\":[\"{c[0].Id}\"],\"to\":[\"KATI 6400\"],\"replace\":true}}", "KATI 0"); Assert.True(!ok || text.Contains("kalon disa kate"), text); Assert.Contains(s.Live.Elements, e => e.Id == "x");
    }

    /// <summary>Muret e bazamentit më të ulët se prerja e zakonshme 1.20 m (ose që nisin në kuota të ndryshme): fleta del, me detajet e qoshes dhe të kolonës.</summary>
    [Theory]
    [InlineData(-1100, -1100, true)]
    [InlineData(-1100, -1100, false)]
    [InlineData(-700, -700, true)]
    [InlineData(-3000, -900, true)]
    [InlineData(-3000, -900, false)]
    [InlineData(-3000, -3000, true)]
    public void LowBasementWallsHaveTheirSheet(double bot, double other, bool columns)
    {
        var p = Frame(new[] { bot, 0, 3200 }, 2, 2); if (!columns) p.Elements.RemoveAll(e => e.Cat == Cat.Column && e.P1.Z < -1); int n = 0;
        void Wall(double x1, double y1, double x2, double y2, double z) => p.Elements.Add(new Element { Id = $"w{n++}", Cat = Cat.Wall, Type = "MUR 25", B = 250, H = -z, P1 = new P3(x1, y1, z), P2 = new P3(x2, y2, z), BaseLevel = p.Levels[0].Name, TopLevel = p.Levels[1].Name });
        Wall(0, 0, 10000, 0, bot); Wall(10000, 0, 10000, 10000, other); Wall(10000, 10000, 0, 10000, bot); Wall(0, 10000, 0, 0, other);
        var r = Urim.Default.Copy(); var s = PlanSession.Build(p, new PlanFile(), r, new Vk.Core.Rules.ManualFile()); var log = new List<string>();
        for (int i = 0; i < 4; i++) Assert.NotEmpty(Vk.Core.Edit.Components.Sheets(s.P, r, "bazamenti", $"w{i}", null, log));
        var t = SelfTest.Run(s.P, r, log); Assert.All(t, x => Assert.True(x.Ok, $"{x.Stage}: {x.Error}"));
    }

    /// <summary>Copa e traut që nuk prek asgjë: kontrolli thotë se nuk e mban asgjë, jo se i mungon hekuri.</summary>
    [Fact]
    public void ABeamThatTouchesNothingSaysSo()
    {
        var p = Frame(new[] { 0.0, 3450 }, 2, 2); p.Elements.Add(new Element { Id = "t", Cat = Cat.Beam, Type = "T 25x45", B = 250, H = 450, P1 = new P3(2000, 2500, 3450), P2 = new P3(2700, 2500, 3450) });
        var c = PlanSession.Build(p, new PlanFile(), Urim.Default.Copy(), new ManualFile()).Checks; var t = c.Single(k => k.Ids.Contains("t")); Assert.True(t.Lines.Any(l => l.Name == "Mbështetja e traut" && !l.Ok), string.Join("; ", t.Lines.Select(l => $"{l.Name} {l.Value}")) + $" {t.HasRebar}");
        Assert.DoesNotContain(c.Where(k => !k.Ids.Contains("t")).SelectMany(k => k.Lines), l => l.Name == "Mbështetja e traut");
    }

    /// <summary>Kolona që kalon tre kate dhe një kolonë e një kati në të njëjtin vend: betoni aty numërohet dy herë, prandaj thuhet. Njëra mbi tjetrën jo.</summary>
    [Fact]
    public void AColumnInsideATallerOneIsTold()
    {
        var p = Frame(new[] { 0.0, 3200, 6400, 9600 }, 2, 2); Assert.Empty(SamePlace.Find(p, Cat.Column));
        p.Elements.Add(new Element { Id = "x", Cat = Cat.Column, Type = "K 40x40", B = 400, H = 400, P1 = new P3(5000, 0, 0), P2 = new P3(5000, 0, 9600) });
        Assert.Contains("x", SamePlace.Find(p, Cat.Column).SelectMany(g => g).Select(e => e.Id)); Assert.Contains(SamePlace.Warnings(p), w => w.Contains("në të njëjtin vend"));
        var w1 = new Element { Id = "w1", Cat = Cat.Wall, Type = "MUR 25", B = 250, H = 3200, P1 = new P3(1000, 2000, 0), P2 = new P3(3000, 2000, 0) }; var w2 = PlanEdit.Fresh(w1, "w2"); w2.P1 = new P3(1000, 2000, 3200); w2.P2 = new P3(3000, 2000, 3200); p.Elements.Add(w1); p.Elements.Add(w2);
        Assert.Empty(SamePlace.Find(p, Cat.Wall)); w1.H = 6400; Assert.Single(SamePlace.Find(p, Cat.Wall));
    }

    /// <summary>Cepi i murit që bie brenda një muri tjetër: kontrolli thotë sa mbetet i lirë dhe çfarë të bëjë, jo thjesht "rrjeta mungon".</summary>
    [Theory]
    [InlineData(1980, 7600, 16)] [InlineData(2150, 7600, 1)]
    public void AWallStubInsideAnotherWallSaysSo(double x, double y, int free)
    {
        var p = new VkProject { Levels = { new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3450 } } };
        Element W(string id, P2 a, P2 b) => new() { Id = id, Cat = Cat.Wall, Type = "MUR 25", B = 250, H = 3450, P1 = new P3(a.X, a.Y, 0), P2 = new P3(b.X, b.Y, 0) };
        p.Elements.Add(W("a", new(2250, 4900), new(2250, 7600))); p.Elements.Add(W("b", new(2250, 7600), new(x, y)));
        var c = PlanSession.Build(p, new PlanFile(), Urim.Default.Copy(), new ManualFile()).Checks; Assert.True(c.Single(k => k.Ids.Contains("a")).HasRebar);
        var s = c.Single(k => k.Ids.Contains("b")); Assert.Equal(Status.NoRebar, s.Status); var l = Assert.Single(s.Lines, k => !k.Ok); Assert.Equal(("Gjatësia e lirë e murit", $"{free} cm", "≥ 50 cm"), (l.Name, l.Value, l.Limit)); Assert.Contains("MUR 25", l.Fix);
    }

    /// <summary>Kolonat e poshtme të zhvendosura vetëm në katin e tyre: trau mbi to mbetet tra kati, dhe asnjë tra i kateve nuk bëhet lidhës themeli.</summary>
    [Fact]
    public void MovingTheColumnsOfOneStoreyKeepsTheFloorBeams()
    {
        var p = Frame(new[] { -3000.0, 0, 3000, 6000 }, 3, 2); foreach (var c in p.Of(Cat.Column).Where(c => c.P1.Z == -3000).ToList()) Pad(p, "f" + c.Id, c.P1.XY, -3000);
        foreach (var c in p.Of(Cat.Column).Where(c => c.P1.Z == 0 && c.P1.Y == 0)) { c.P1 = c.P1 with { Y = 1100 }; c.P2 = c.P2 with { Y = 1100 }; }
        PileDesign.Normalize(p); Assert.All(p.Of(Cat.Beam).Where(b => b.P1.Z > -3000), b => Assert.Equal("", b.Role));
    }

    /// <summary>Bodrum vetëm nën gjysmën e ndërtesës: themelet e sipërme kanë lidhësit e tyre, por trarët e katit nëntokë në të njëjtën lartësi mbeten trarë kati.</summary>
    [Fact]
    public void ABasementUnderHalfTheBuildingKeepsItsFloorBeams()
    {
        var p = Stepped();
        PileDesign.Normalize(p); Assert.Equal(new[] { "t1", "t2", "t3", "t4", "t5" }, p.Elements.Where(Footings.IsTie).Select(e => e.Id).Order());
        Assert.All(p.Of(Cat.Beam).Where(b => !b.Id.StartsWith("t")), b => Assert.Equal("", b.Role));
    }

    /// <summary>Lista e ndryshimeve të kateve jep të njëjtin model kur projekti rihapet, edhe me themele e lidhës (roli i tyre nuk ruhet në skedar).</summary>
    [Theory]
    [InlineData("{\"do\":\"level_add\",\"above\":\"KATI -3000\",\"h\":280}")]
    [InlineData("{\"do\":\"level_add\",\"below\":\"KATI -3000\",\"h\":280}")]
    [InlineData("{\"do\":\"levels\",\"above\":4,\"below\":3}")]
    [InlineData("{\"do\":\"level_delete\",\"name\":\"KATI -3000\"}")]
    public void ChangingTheFloorsReopensTheSame(string step)
    {
        var p = Stepped(); var s = new PlanSession(p, new PlanFile(), null, Urim.Default.Copy()); s.Floors(); Must(s, step, "KATI 0"); var z = new PlanSession(s.Source, s.File.Clone(), null, s.Rules);
        static IEnumerable<string> Of(VkProject q) => q.Elements.Select(e => $"{e.Id} {e.Cat} {e.P1.Z:0} {e.P2.Z:0}").Order();
        Assert.Equal(Of(s.Live), Of(z.Live)); Assert.True(s.Live.Elements.Count != p.Elements.Count, "asgjë nuk ndryshoi");
    }

    /// <summary>Dy kate nën tokë nën gjysmën e majtë; djathtas themele në −2.90 me lidhësit e tyre t1 ÷ t5.</summary>
    static VkProject Stepped()
    {
        var p = Frame(new[] { -6000.0, -3000, 0, 3000 }, 2, 2); foreach (var c in p.Of(Cat.Column).Where(c => c.P1.Z == -6000).ToList()) Pad(p, "f" + c.Id, c.P1.XY, -6000);
        foreach (int j in new[] { 0, 1 }) foreach (int i in new[] { 0, 1 }) { var at = new P2(12000 + 5000 * i, 5000 * j); Pad(p, $"u{i}{j}", at, -2900); p.Elements.Add(new Element { Id = $"cu{i}{j}", Cat = Cat.Column, Type = "K 40x40", B = 400, H = 400, P1 = new P3(at.X, at.Y, -2900), P2 = new P3(at.X, at.Y, 0) }); }
        void Tie(string id, P2 a, P2 b) => p.Elements.Add(new Element { Id = id, Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = new P3(a.X, a.Y, -2900), P2 = new P3(b.X, b.Y, -2900) });
        Tie("t1", new P2(12000, 0), new P2(17000, 0)); Tie("t2", new P2(12000, 0), new P2(12000, 5000)); Tie("t3", new P2(14500, 0), new P2(14500, 5000)); Tie("t4", new P2(12000, 5000), new P2(17000, 5000)); Tie("t5", new P2(5000, 0), new P2(12000, 0));
        return p;
    }

    static void Pad(VkProject p, string id, P2 c, double z) =>
        p.Elements.Add(new Element { Id = id, Cat = Cat.Foundation, Type = "THEMEL 180x180", B = 500, Outline = { new P3(c.X - 900, c.Y - 900, z), new P3(c.X + 900, c.Y - 900, z), new P3(c.X + 900, c.Y + 900, z), new P3(c.X - 900, c.Y + 900, z) } });

    /// <summary>Kornizë 5 × 5 m: kolona në çdo kryqëzim dhe trarë në çdo kat mbi të parin.</summary>
    static VkProject Frame(double[] z, int nx, int ny)
    {
        var p = new VkProject(); foreach (double v in z) p.Levels.Add(new Level { Name = $"KATI {v:0}", Elev = v });
        for (int k = 1; k < z.Length; k++)
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    p.Elements.Add(new Element { Id = $"c{k}{i}{j}", Cat = Cat.Column, Type = "K 40x40", B = 400, H = 400, P1 = new P3(5000 * i, 5000 * j, z[k - 1]), P2 = new P3(5000 * i, 5000 * j, z[k]) });
                    if (i + 1 < nx) p.Elements.Add(new Element { Id = $"x{k}{i}{j}", Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = new P3(5000 * i, 5000 * j, z[k]), P2 = new P3(5000 * i + 5000, 5000 * j, z[k]) });
                    if (j + 1 < ny) p.Elements.Add(new Element { Id = $"y{k}{i}{j}", Cat = Cat.Beam, Type = "T 30x50", B = 300, H = 500, P1 = new P3(5000 * i, 5000 * j, z[k]), P2 = new P3(5000 * i, 5000 * j + 5000, z[k]) });
                }
        return p;
    }

    /// <summary>Mur 70 cm pranë kolonës nën të njëjtin tra: hekuri i ankorimit nuk rritet pa fund dhe armimi mbaron.</summary>
    [Fact]
    public void ABeamOverAWallNearTheColumnIsFinished()
    {
        var p = new VkProject { Levels = { new Level { Name = "THEMELI", Elev = -2900 }, new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3550 } } };
        p.Elements.Add(new Element { Id = "k", Cat = Cat.Column, Type = "K 35x55", B = 350, H = 550, P1 = new P3(0, 5000, -400), P2 = new P3(0, 5000, 3550) });
        p.Elements.Add(new Element { Id = "k2", Cat = Cat.Column, Type = "K 35x55", B = 350, H = 550, P1 = new P3(0, 15000, -2900), P2 = new P3(0, 15000, 0) });
        for (int i = 0; i < 3; i++) p.Elements.Add(new Element { Id = $"t{i}", Cat = Cat.Beam, Type = "T 25x60", B = 250, H = 600, P1 = new P3(0, i * 5000, 0), P2 = new P3(0, i * 5000 + 5000, 0) });
        p.Elements.Add(new Element { Id = "m", Cat = Cat.Wall, Type = "MUR 25", B = 250, H = 2900, P1 = new P3(-50, 5700, -2900), P2 = new P3(-2200, 5700, -2900) });
        var run = Task.Run(() => PlanSession.Build(p, new PlanFile(), Urim.Default.Copy(), new ManualFile())); Assert.True(run.Wait(TimeSpan.FromSeconds(60)), "armimi i traut nuk mbaron");
        Assert.All(run.Result.P.Of(Cat.Beam), e => Assert.InRange(e.Rebar.Sum(x => Math.Max(1, x.Count)), 1, 300));
    }

    [Fact]
    public void RemovingManyFloorsLeavesNothingWithoutHeight()
    {
        // elementi që kalon disa kate mbaron te kati i fundit që mbetet; ai që ishte i gjithi më lart hiqet
        foreach (int keep in new[] { 1, 2, 3, 4 })
        {
            var t = New(above: 4); Must(t, Cols(3, 3)); Must(t, Axes); Must(t, "{\"do\":\"add_wall\",\"b\":25,\"points\":[[100,1000],[400,1000]]}");
            foreach (var l in new[] { "KATI 2", "PERDHE" }) Must(t, $"{{\"do\":\"level_add\",\"above\":\"{l}\",\"h\":320,\"count\":2,\"empty\":true}}");
            Must(t, $"{{\"do\":\"levels\",\"above\":{keep},\"below\":0}}"); double top = t.Live.Levels.Max(l => l.Elev); Assert.Equal(keep + 1, t.Live.Levels.Count);
            foreach (var e in t.Live.Elements.Where(e => e.Cat is Cat.Column or Cat.Wall)) { Assert.True(PlanLevel.Top(e) <= top + 1, $"{keep}: {e.Id} {PlanLevel.Top(e):0} > {top:0}"); Assert.True(PlanLevel.Top(e) - e.P1.Z > 1000, e.Id); }
            Assert.Equal(9, t.Live.Of(Cat.Column).Count(e => Math.Abs(PlanLevel.Top(e) - top) < 1)); Assert.Single(t.Live.Of(Cat.Wall), e => Math.Abs(PlanLevel.Top(e) - top) < 1);
        }
        var s = New(above: 3); Must(s, Cols(3, 3)); Must(s, Axes); Must(s, "{\"do\":\"add_wall\",\"b\":25,\"points\":[[100,1000],[400,1000]]}");
        Must(s, "{\"do\":\"level_add\",\"above\":\"PERDHE\",\"h\":320,\"count\":2,\"empty\":true}"); Assert.Contains(s.Live.Of(Cat.Column), e => e.P2.Z - e.P1.Z > 9000);
        Must(s, "{\"do\":\"levels\",\"above\":1,\"below\":0}"); Assert.Equal(2, s.Live.Levels.Count);
        Assert.All(s.Live.Of(Cat.Column), e => Assert.True(Math.Abs(e.P2.Z - e.P1.Z) > 1000, e.Id)); Assert.All(s.Live.Of(Cat.Wall), e => Assert.True(e.H > 1000, e.Id));
        Must(s, "{\"do\":\"level_add\",\"above\":\"TARRACA\",\"h\":320,\"count\":1}"); foreach (var c in new[] { Cat.Column, Cat.Wall, Cat.Beam }) Assert.Empty(SamePlace.Find(s.Live, c));
        // nëntoka dhe katet lart hiqen njëkohësisht: kolona që kalonte katin bosh nuk mbetet me fundin te maja e saj
        var b = new PlanSession(Frame(new[] { -3000.0, 0, 4050, 7470, 10890 }, 2, 2), new PlanFile(), null, Urim.Default.Copy()); Must(b, "{\"do\":\"level_add\",\"above\":\"KATI 0\",\"h\":280,\"count\":1,\"empty\":true}", "KATI 0"); Must(b, "{\"do\":\"levels\",\"above\":1,\"below\":0}", "KATI 0");
        Assert.NotEmpty(b.Live.Of(Cat.Column)); Assert.All(b.Live.Of(Cat.Column), e => Assert.True(Math.Abs(e.P2.Z - e.P1.Z) > 1000, $"{e.Id} {e.P1.Z:0}÷{e.P2.Z:0}"));
    }

    /// <summary>Kolona që nis nën soletë, sepse ajo poshtë saj u shkurtua: kur hiqen katet, nuk mbetet pa lartësi dhe nuk ngrihet mbi katin e fundit.</summary>
    [Theory]
    [InlineData("KATI 6400", "KATI 9600")]
    [InlineData("KATI 9600", "KATI 12800")]
    [InlineData("KATI 9600")]
    [InlineData("KATI 6400")]
    public void AColumnThatStartsBelowTheFloorFollowsWhenFloorsAreRemoved(params string[] gone)
    {
        var s = new PlanSession(Frame(new[] { 0.0, 3200, 6400, 9600, 12800 }, 2, 2), new PlanFile(), null, Urim.Default.Copy());
        var low = PlanScript.Run(s, JsonNode.Parse("[{\"do\":\"height\",\"ids\":[\"c300\"],\"h\":232}]")!.AsArray(), "KATI 6400", false); Assert.True(low.Ok, low.Text); Assert.Equal(8720, s.Live.Elements.Single(e => e.Id == "c400").P1.Z, 0);
        Must(s, string.Join(",", gone.Select(g => $"{{\"do\":\"level_delete\",\"name\":\"{g}\",\"close\":true}}")), "KATI 0"); double top = s.Live.Levels.Max(l => l.Elev); Assert.Equal(5 - gone.Length, s.Live.Levels.Count);
        var here = s.Live.Of(Cat.Column).Where(e => e.P1.X < 1 && e.P1.Y < 1).OrderBy(e => e.P1.Z).ToList(); Assert.All(here, e => Assert.True(e.P2.Z - e.P1.Z > 100, $"{e.Id} {e.P1.Z:0}÷{e.P2.Z:0}"));
        Assert.Equal(0, here[0].P1.Z, 0); Assert.Equal(top, here[^1].P2.Z, 0); for (int i = 1; i < here.Count; i++) Assert.Equal(here[i - 1].P2.Z, here[i].P1.Z, 0);
    }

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

    /// <summary>Hapja e shkallës pranë traut lë një rrip të ngushtë travetash: një drejtim brinjësh ose asnjë. Kontrolli dhe fletët dalin gjithmonë.</summary>
    [Theory]
    [InlineData("cross")]
    [InlineData("joists")]
    public void ANarrowStripOfJoistsBesideAnOpeningIsDesigned(string kind)
    {
        foreach (int w in new[] { 15, 30, 45, 60, 62, 75, 100, 130 }) foreach (bool turned in new[] { false, true })
        {
            var s = New(above: 0); Must(s, Cols(3, 3)); Must(s, Axes); Must(s, "{\"do\":\"fill_slab\",\"whole\":true,\"h\":20}"); string id = PlanLevel.Of(s.Live, PlanScript.LevelOf(s.Live, "PERDHE")!).Els.Single(e => e.Cat == Cat.Slab && !e.Below).Id;
            string hole = turned ? $"\"x\":120,\"y\":{25 + w},\"x2\":380,\"y2\":485" : $"\"x\":{25 + w},\"y\":120,\"x2\":485,\"y2\":380";
            Must(s, $"{{\"do\":\"slab\",\"ids\":[\"{id}\"],\"type\":\"{kind}\",\"h\":30}}"); Must(s, $"{{\"do\":\"opening\",{hole}}}");
            var log = new List<string>(); foreach (var st in SelfTest.Run(s.Live, s.Rules, log)) Assert.True(st.Ok, $"{kind} {w} {turned}: {st.Stage} {st.Error}");
            foreach (var pn in JoistDesign.Run(s.Live, s.Rules).SelectMany(f => f.Panels)) { Assert.NotEmpty(pn.Dirs); Assert.Equal(pn.Cross, pn.Dirs.Count == 2); }
        }
    }

    /// <summary>Cepi trekëndësh i prerë nga një tra i pjerrët: kur është shumë i vogël nuk merr asnjë brinjë dhe hiqet; panelet e tjera i gjejnë fqinjët e tyre si më parë.</summary>
    [Fact]
    public void AFieldTooSmallForARibDoesNotMixUpTheNeighbours()
    {
        int none = 0;
        foreach (int c in new[] { 90, 100, 110, 120, 130, 140, 150, 170, 200 })
        {
            var s = New(above: 0); Must(s, Cols(3, 3)); Must(s, Axes); Must(s, "{\"do\":\"fill_slab\",\"whole\":true,\"h\":20}"); string id = PlanLevel.Of(s.Live, PlanScript.LevelOf(s.Live, "PERDHE")!).Els.Single(e => e.Cat == Cat.Slab && !e.Below).Id;
            Must(s, $"{{\"do\":\"slab\",\"ids\":[\"{id}\"],\"type\":\"cross\",\"h\":30}}"); Must(s, $"{{\"do\":\"add_beam\",\"b\":30,\"h\":50,\"x\":{500 - c},\"y\":1000,\"x2\":500,\"y2\":{1000 - c}}}");
            var log = new List<string>(); var l = JoistDesign.Run(s.Live, s.Rules, log).Single().Panels; if (log.Any(x => x.Contains("nuk hyn asnjë brinjë"))) none++;
            Assert.Equal(Enumerable.Range(0, l.Count), l.Select(x => x.Index)); int seen = 0;
            foreach (var pn in l) foreach (var d in pn.Dirs) for (int k = 0; k < 2; k++) if (d.Nb[k] >= 0) { seen++; Assert.True(l[d.Nb[k]].Contains(d.Face[k] + d.W * (k == 0 ? -600 : 600)), $"{c}: fqinji i panelit {pn.Index}"); }
            Assert.True(seen >= 4, $"{c}: {seen} fqinjë");
        }
        Assert.True(none > 0, "asnjë rast pa brinjë");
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
