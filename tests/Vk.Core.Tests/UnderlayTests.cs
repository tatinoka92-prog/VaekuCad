using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using ACadSharp.Types.Units;
using CSMath;
using Vk.Core;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Export;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Plani i arkitektit në sfond: leximi i DWG/DXF dhe vendosja nën planin e katit.</summary>
public class UnderlayTests
{
    /// <summary>Një plan i vogël në cm, larg zeros: kontura 12 × 8 m, një hark, një derë si bllok i pasqyruar brenda një blloku, shkrim, shtresë e fikur.</summary>
    static CadDocument Plan(UnitsType unit = UnitsType.Centimeters, double k = 1)
    {
        var doc = new CadDocument(ACadVersion.AC1032); doc.Header.InsUnits = unit; const double X = 400000, Y = 4500000;
        Layer L(string n, bool on = true) { var l = new Layer(n) { IsOn = on }; doc.Layers.Add(l); return l; }
        var wall = L("A-MUR"); var door = L("A-DERE"); var hid = L("A-MOBILIE", false); var txt = L("A-TEKST");
        XYZ P(double x, double y) => new((X + x) * k, (Y + y) * k, 0);
        var ring = new LwPolyline { Layer = wall, IsClosed = true }; foreach (var (x, y, b) in new[] { (0.0, 0.0, 0.0), (1200, 0, 0), (1200, 800, 1.0), (1000, 800, 0), (0, 800, 0) }) ring.Vertices.Add(new LwPolyline.Vertex(new XY((X + x) * k, (Y + y) * k)) { Bulge = b });
        doc.Entities.Add(ring); doc.Entities.Add(new Line(P(400, 0), P(400, 800)) { Layer = wall }); doc.Entities.Add(new Arc(P(600, 400), 100 * k, 0, Math.PI / 2) { Layer = wall });
        doc.Entities.Add(new Circle { Center = P(900, 300), Radius = 25 * k, Layer = hid });
        var leaf = new BlockRecord("FLETA"); leaf.Entities.Add(new Line(new XYZ(0, 0, 0), new XYZ(90 * k, 0, 0))); doc.BlockRecords.Add(leaf);
        var dr = new BlockRecord("DERA"); dr.Entities.Add(new Insert(leaf) { InsertPoint = new XYZ(0, 10 * k, 0) }); doc.BlockRecords.Add(dr);
        doc.Entities.Add(new Insert(dr) { InsertPoint = P(400, 200), XScale = -1, Rotation = Math.PI / 2, Layer = door });
        doc.Entities.Add(new TextEntity { InsertPoint = P(100, 100), Height = 20 * k, Value = "DHOMA %%c12", Rotation = 0, Layer = txt });
        return doc;
    }

    /// <summary>Muri si vijë shumëfishe (MLINE) me qoshe dhe hapje, dhe spline-i i vizatuar me pika kalimi.</summary>
    [Fact]
    public void Multilines_and_splines_through_points_are_read()
    {
        var doc = new CadDocument(ACadVersion.AC1032); doc.Header.InsUnits = UnitsType.Millimeters; var ml = new MLine { Flags = MLineFlags.HasVertices }; double r = Math.Sqrt(2);
        MLine.Vertex V(double x, double y, XYZ dir, XYZ mit, double k, params double[] cut) { var v = new MLine.Vertex { Position = new XYZ(x, y, 0), Direction = dir, Miter = mit }; foreach (double d in new[] { 125 * k, -125 * k }) { var s = new MLine.Vertex.Segment(); s.Parameters.Add(d); s.Parameters.AddRange(cut); v.Segments.Add(s); } return v; }
        ml.Vertices.Add(V(0, 0, new XYZ(1, 0, 0), new XYZ(0, 1, 0), 1, 0, 2000, 2900)); ml.Vertices.Add(V(6000, 0, new XYZ(0, 1, 0), new XYZ(-1 / r, 1 / r, 0), r, 0)); ml.Vertices.Add(V(6000, 4000, new XYZ(0, 1, 0), new XYZ(-1, 0, 0), 1, 0));
        doc.Entities.Add(ml); var sp = new Spline { Degree = 3 }; foreach (var (x, y) in new[] { (0.0, 5000.0), (2000, 6000), (4000, 5000) }) sp.FitPoints.Add(new XYZ(x, y, 0)); doc.Entities.Add(sp);
        var d = UnderRead.Read(doc, "m.dwg"); List<P2> Of(UnderPath p) => p.Pts.Select(q => q + d.Origin).ToList(); bool Has(params (double X, double Y)[] q) => d.Paths.Any(p => Of(p) is { } l && l.Count == q.Length && l.Zip(q).All(z => (z.First - new P2(z.Second.X, z.Second.Y)).Len < 0.2));
        Assert.True(Has((0, 125), (2000, 125))); Assert.True(Has((0, -125), (2000, -125))); Assert.True(Has((2900, 125), (5875, 125), (5875, 4000))); Assert.True(Has((2900, -125), (6125, -125), (6125, 4000)));
        var c = Of(Assert.Single(d.Paths, p => p.Count > 8)); Assert.True((c[0] - new P2(0, 5000)).Len < 1 && (c[^1] - new P2(4000, 5000)).Len < 1); Assert.InRange(c.Max(q => q.Y), 5990, 6020); Assert.Equal(5, d.Paths.Count);
    }

    static UnderDrawing Through(CadDocument doc, string ext)
    {
        var f = Path.Combine(Path.GetTempPath(), $"vk_sfond_{Guid.NewGuid():N}{ext}");
        try { if (ext == ".dwg") DwgWriter.Write(f, doc); else DxfWriter.Write(f, doc, false); return UnderRead.Read(f); } finally { File.Delete(f); }
    }

    [Theory]
    [InlineData(".dwg")]
    [InlineData(".dxf")]
    public void The_architects_plan_is_read_in_real_size(string ext)
    {
        var d = Through(Plan(), ext); Assert.Equal(10, d.Unit); Assert.False(d.Guessed);
        IEnumerable<UnderPath> On(string l) => d.Paths.Where(p => d.Layers[p.L] == l); P2 W(P2 p) => p + d.Origin - new P2(4e6, 45e6);    // mm nga cepi i planit
        var b = d.Bounds; Assert.Equal(12000, b.W, 0); Assert.Equal(9000, b.H, 0);                                                         // harku i derdhur mbi konturë: r = 1 m
        var ring = On("A-MUR").Single(p => p.C); Assert.Contains(ring.Pts, p => (W(p) - new P2(12000, 0)).Len < 0.2); Assert.All(ring.Pts.Where(p => W(p).Y > 8001), p => Assert.Equal(1000, (W(p) - new P2(11000, 8000)).Len, 0));
        Assert.Contains(On("A-MUR"), p => p.Count == 2 && Math.Abs((p.At(1) - p.At(0)).Len - 8000) < 0.2);
        var arc = On("A-MUR").Single(p => !p.C && p.Count > 3); Assert.All(arc.Pts, p => Assert.Equal(1000, (W(p) - new P2(6000, 4000)).Len, 0)); Assert.InRange(arc.Pts.Zip(arc.Pts.Skip(1), (x, y) => (y - x).Len).Sum(), 1565, 1571);
        // dera: blloku brenda bllokut, i pasqyruar dhe i kthyer 90° → (x, y) = (400 − 10, 200 − t)
        var leaf = On("A-DERE").Single(); Assert.True((W(leaf.At(0)) - new P2(3900, 2000)).Len < 0.2, W(leaf.At(0)).ToString()); Assert.True((W(leaf.At(1)) - new P2(3900, 1100)).Len < 0.2, W(leaf.At(1)).ToString());
        var t = Assert.Single(d.Texts); Assert.Equal("DHOMA Ø12", t.S); Assert.Equal(200, t.H, 0); Assert.True((W(new P2(t.X, t.Y)) - new P2(1000, 1000)).Len < 0.2);
        Assert.Equal(new[] { "A-MOBILIE" }, d.Hidden);
    }

    [Theory]
    [InlineData(1, 10)]        // cm
    [InlineData(10, 1)]        // mm
    [InlineData(0.01, 1000)]   // m
    public void The_unit_is_found_from_the_size_when_the_file_does_not_say(double k, double unit)
    {
        var d = UnderRead.Read(Plan(UnitsType.Unitless, k), "p.dwg"); Assert.Equal(unit, d.Unit); Assert.True(d.Guessed); Assert.Equal(12000, d.Bounds.W, 0);
        // "inch" i mbetur nga shablloni: godina 1.2 km, prandaj njësia merret nga madhësia
        if (unit == 1) { var w = UnderRead.Read(Plan(UnitsType.Feet, k), "p.dwg"); Assert.Equal(1, w.Unit); Assert.True(w.Guessed); }
    }

    [Fact]
    public void Two_points_put_the_background_in_its_place()
    {
        var u = new PlanUnder { At = new P2(500, 700), Rot = 12, Scale = 1 }; P2 p = new(3000, -1000), q = new(9000, 2500);
        Assert.True((u.Back(u.Map(p)) - p).Len < 1e-6);
        u.Align(u.Map(p), new P2(0, 0)); Assert.True(u.Map(p).Len < 1e-6); Assert.Equal(12, u.Rot);
        // çifti i dytë: drejtimi sipas x-it, madhësia mbetet
        u.Align(u.Map(p), new P2(0, 0), u.Map(q), new P2(5000, 0)); Assert.True(u.Map(p).Len < 1e-6); Assert.True(Math.Abs(u.Map(q).Y) < 1e-3); Assert.Equal((q - p).Len, u.Map(q).X, 3); Assert.Equal(1, u.Scale);
        u.Align(u.Map(p), new P2(0, 0), u.Map(q), new P2(5000, 0), true); Assert.True((u.Map(q) - new P2(5000, 0)).Len < 1e-3);
        var fix = u.Map(q); u.Around(fix, 90, 2); Assert.True((u.Map(q) - fix).Len < 1e-6); Assert.Equal(90, u.Rot); Assert.Equal(180, PlanUnder.Norm(-180)); Assert.Equal(-90, PlanUnder.Norm(270));
    }

    [Fact]
    public void The_drawings_are_kept_with_the_project()
    {
        var f = Path.Combine(Path.GetTempPath(), $"vk_sfondet_{Guid.NewGuid():N}.json");
        try
        {
            var d = UnderRead.Read(Plan(), "plani.dwg"); d.Id = "s1"; new UnderFile { Drawings = { d } }.Save(f); var b = Assert.Single(UnderFile.Load(f).Drawings);
            Assert.Equal(d.Paths.Count, b.Paths.Count); Assert.Equal(d.Bounds, b.Bounds); Assert.Equal(d.Layers, b.Layers); Assert.Equal(d.Origin, b.Origin); Assert.Equal(d.Texts[0].S, b.Texts[0].S);
            new UnderFile().Save(f); Assert.False(File.Exists(f)); Assert.Empty(UnderFile.Load(f).Drawings);
        }
        finally { File.Delete(f); }
    }
}

/// <summary>Sfondi te redaktori i planit: vendoset me pika, mausi ngjitet te vijat e tij, vijat merren për të ndërtuar mbi to.</summary>
public class UnderlayEditorTests
{
    const double Tol = 80;
    /// <summary>Vizatimi i arkitektit: rrjeta 6 × 5 m, një kolonë 40 × 40, një kolonë rrethore Ø50, një mur me hark, shtresa e mobilies.</summary>
    static UnderDrawing Drawing(P2 origin = default)
    {
        static int[] P(params double[] v) => v.Select(x => (int)Math.Round(x * 10)).ToArray(); double[] Arc(P2 c, double r, double a, double b, int n) => Enumerable.Range(0, n + 1).SelectMany(i => { var q = c + new P2(r, 0).Rot(a + (b - a) * i / n); return new[] { q.X, q.Y }; }).ToArray();
        return new UnderDrawing
        {
            Name = "arkitekti.dwg", Origin = origin, Layers = { "AKSE", "KOLONA", "MURE", "MOBILIE" },
            Paths = { new() { L = 0, P = P(-7000, -5000, 7000, -5000) }, new() { L = 0, P = P(-6000, -6000, -6000, 6000) }, new() { L = 1, P = P(-6200, -5200, -5800, -5200, -5800, -4800, -6200, -4800), C = true },
                      new() { L = 1, P = P(Arc(new P2(0, 0), 250, 0, 2 * Math.PI * 47 / 48, 47)), C = true }, new() { L = 2, P = P(new double[] { 0, 3000 }.Concat(Arc(new P2(3000, 4000), 1000, -Math.PI / 2, 0, 9)).ToArray()) }, new() { L = 3, P = P(1000, 1000, 1300, 1400) } },
        };
    }
    static PlanEditor Ed()
    {
        var p = MiniFrame.Build(); foreach (var (n, a, b) in new[] { ("1", new P2(0, -1000), new P2(0, 11000)), ("2", new P2(6000, -1000), new P2(6000, 11000)), ("A", new P2(-1000, 0), new P2(13000, 0)), ("B", new P2(-1000, 5000), new P2(13000, 5000)) }) p.Grids.Add(new Grid { Name = n, A = a, B = b });
        return new PlanEditor(new PlanSession(p, new PlanFile(), null, new Urim()), p.Levels[1]);
    }
    static P2 On(PlanUnder u, double x, double y) => u.Map(new P2(x, y));

    [Fact]
    public void One_click_on_the_background_and_one_on_the_axes_place_it()
    {
        var e = Ed(); e.SetTool(PlanTool.Back); Assert.Contains("Hap", e.Prompt); var u = e.AddUnder(Drawing()); Assert.Equal(u.Id, e.OneUnder!.Id); Assert.True(On(u, 0, 0).Len > 7000); e.EditUnder(x => x.At += new P2(730, -410)); Assert.Contains("një ose dy pika", e.Prompt);
        e.UnderMode = UnderMode.Point; e.Click(On(e.OneUnder, -5960, -5030), Tol); Assert.Single(e.Points); Assert.Contains("struktura", e.Prompt);
        e.Move(new P2(40, 30), Tol); Assert.Equal(SnapMode.Cross, e.Hit?.Mode); Assert.NotNull(e.GhostUnder); Assert.True(On(e.GhostUnder!, -6000, -5000).Len < 0.2);
        e.Click(new P2(40, 30), Tol); Assert.Null(e.GhostUnder); Assert.Equal(UnderMode.None, e.UnderMode); Assert.True(On(e.OneUnder!, -6000, -5000).Len < 0.2);
        e.S.Undo(); Assert.False(On(e.OneUnder!, -6000, -5000).Len < 0.2); e.S.Redo(); Assert.True(On(e.OneUnder!, -6000, -5000).Len < 0.2);
        // te një kat tjetër nuk duket; me "çdo kat" po
        e.Open(e.S.Live.Levels[2]); Assert.Empty(e.Unders); e.Open(e.S.Live.Levels[1]); e.EditUnder(x => x.All = true); e.Open(e.S.Live.Levels[2]); Assert.Single(e.Unders);
        e.RemoveUnder(); Assert.Empty(e.Unders); e.S.Undo(); Assert.Single(e.Unders);
    }

    [Fact]
    public void Two_points_also_turn_it()
    {
        var e = Ed(); e.SetTool(PlanTool.Back); e.AddUnder(Drawing()); e.EditUnder(x => x.Around(new P2(0, 0), 90)); e.UnderMode = UnderMode.Two; void Go(P2 q) => e.Click(q, Tol);
        Go(On(e.OneUnder!, -6000, -5000)); Go(new P2(0, 0)); Go(On(e.OneUnder!, 0, 0)); Assert.Equal(3, e.Points.Count); Go(new P2(6000, 5000));
        Assert.True(On(e.OneUnder!, -6000, -5000).Len < 0.2); Assert.True((On(e.OneUnder!, 0, 0) - new P2(6000, 5000)).Len < 0.2); Assert.Equal(0, e.OneUnder!.Rot, 2); Assert.Equal(1, e.OneUnder!.Scale);
    }

    [Fact]
    public void The_mouse_snaps_to_it_while_drawing_and_its_lines_become_elements()
    {
        var e = Ed(); e.SetTool(PlanTool.Back); e.AddUnder(Drawing()); e.EditUnder(x => { x.At = new P2(20300, 20000); });
        e.SetTool(PlanTool.Beam); e.Move(On(e.OneUnder!, 1020, 1015), Tol); Assert.Equal(SnapMode.End, e.Hit?.Mode); Assert.True((e.Cursor - On(e.OneUnder!, 1000, 1000)).Len < 0.2); Assert.Contains("sfondi", e.Hit!.Label);
        e.Move(On(e.OneUnder!, 20, -30), Tol); Assert.Equal(SnapMode.Center, e.Hit?.Mode); Assert.True((e.Cursor - On(e.OneUnder!, 0, 0)).Len < 0.3);
        e.EditUnder(x => x.Off = new() { "MOBILIE" }); e.Move(On(e.OneUnder!, 1020, 1015), Tol); Assert.Null(e.Hit); e.EditUnder(x => x.NoSnap = true); e.Move(On(e.OneUnder!, 20, -30), Tol); Assert.Null(e.Hit); e.EditUnder(x => x.NoSnap = false);
        // harku i thyer në copa bëhet përsëri një hark i vetëm; rrethi rreth
        e.SetTool(PlanTool.Back); e.UnderMode = UnderMode.Take; e.Click(On(e.OneUnder!, 1500, 3010), Tol); var l = Assert.Single(e.LinesOf()); Assert.Equal(3, l.P.Count); Assert.Equal(Math.Tan(Math.PI / 8), l.Bulge![1], 3); Assert.InRange(l.Len, 4565, 4571);
        e.Click(On(e.OneUnder!, 250, 0), Tol); l = Assert.Single(e.LinesOf()); Assert.Equal(LineForm.Circle, l.Form); Assert.Equal(250, l.R, 0); Assert.Equal(2, e.Lines.Count()); Assert.True(e.ConvertSelected(LineTo.Column, false)); Assert.Contains(e.S.Live.Elements, x => x.Cat == Cat.Column && (x.P1.XY - On(e.OneUnder!, 0, 0)).Len < 1);
        e.SetTool(PlanTool.Back); e.UnderMode = UnderMode.Take; e.Click(On(e.OneUnder!, -5990, -5200), Tol); Assert.True(Assert.Single(e.LinesOf()).Ring); Assert.Equal(160000, e.LinesOf().Single().Area, 0);
    }

    [Fact]
    public void One_click_takes_every_column_of_the_layer()
    {
        // 12 kolona 50×30 (njëra e kthyer 30°), një rrethore Ø50, të njëjtat edhe si mbushje; konturi i godinës te e njëjta shtresë nuk është kolonë
        var d = new UnderDrawing { Name = "k.dxf", Layers = { "KOLONA", "MURE" } }; void Ring(int l, P2 c, double deg, params P2[] q) => d.Paths.Add(new() { L = l, C = true, P = q.Select(x => c + x.Rot(deg * Math.PI / 180)).SelectMany(x => new[] { x.X, x.Y }).Select(v => (int)Math.Round(v * 10)).ToArray() });
        P2[] R(double b, double h) => new[] { new P2(-b / 2, -h / 2), new P2(b / 2, -h / 2), new P2(b / 2, h / 2), new P2(-b / 2, h / 2) }; for (int i = 0; i < 12; i++) for (int k = 0; k < 2; k++) Ring(0, new P2(i % 4 * 5000, i / 4 * 5000), i == 5 ? 30 : 0, R(500, 300));
        Ring(0, new P2(2500, 2500), 0, Enumerable.Range(0, 48).Select(i => new P2(250, 0).Rot(i * Math.PI / 24)).ToArray()); Ring(0, new P2(7500, 5000), 0, R(16000, 11000)); Ring(1, new P2(7500, 2500), 0, R(400, 400));
        var p = new VkProject { Levels = { new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 } } }; var e = new PlanEditor(new PlanSession(p, new PlanFile(), null, new Urim()), p.Levels[1]); e.SetTool(PlanTool.Back); e.AddUnder(d); int n = e.S.Depth;
        e.UnderMode = UnderMode.Columns; e.Click(On(e.OneUnder!, 7500, 10500), Tol); Assert.Contains("nuk është kontur", e.Message); Assert.Empty(e.S.Live.Elements); e.Click(On(e.OneUnder!, 100, 150), Tol); Assert.Equal("13 kolona nga shtresa KOLONA", e.Message);
        var c = e.S.Live.Elements.Where(x => x.Cat == Cat.Column).ToList(); Assert.Equal(13, c.Count); Assert.Equal(n + 1, e.S.Depth); Assert.Empty(e.Lines); Assert.Equal(12, c.Count(x => Math.Abs(x.B * x.H - 150000) < 1000 && x.Profile is null)); Assert.Single(c, x => x.Profile is not null);
        foreach (var x in new[] { new P2(0, 0), new P2(5000, 5000), new P2(2500, 2500) }) Assert.Contains(c, k => (k.P1.XY - e.OneUnder!.Map(x)).Len < 1);
        // përsëri: asgjë e re; dhe ↶ i heq të gjitha me një hap
        e.SetTool(PlanTool.Back); e.UnderMode = UnderMode.Columns; e.Click(On(e.OneUnder!, 100, 150), Tol); Assert.Contains("janë vendosur", e.Message); e.S.Undo(); Assert.Empty(e.S.Live.Elements);
    }

    /// <summary>"Merr kolonat" kat pas kati: te plani i KATIT 1 kolonat që mbarojnë aty janë të katit poshtë, të rejat vihen mbi to.</summary>
    [Fact]
    public void Columns_taken_floor_by_floor_stand_on_each_plan()
    {
        var d = new UnderDrawing { Name = "k.dxf", Layers = { "KOLONA" } }; foreach (int x in new[] { 0, 5000 }) d.Paths.Add(new() { L = 0, C = true, P = new[] { x - 200, -150, x + 200, -150, x + 200, 150, x - 200, 150 }.Select(v => v * 10).ToArray() });
        var p = new VkProject { Levels = { new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 }, new Level { Name = "KATI 2", Elev = 6000 } } }; var e = new PlanEditor(new PlanSession(p, new PlanFile(), null, new Urim()), p.Levels[0]) { All = false };
        e.SetTool(PlanTool.Back); e.AddUnder(d, all: true);
        for (int k = 0; k < 2; k++)
        {
            e.Open(e.S.Live.Levels[k]); e.SetTool(PlanTool.Back); e.UnderMode = UnderMode.Columns; e.Click(On(e.S.Notes.Unders[0], 200, 0), Tol); Assert.Equal("2 kolona nga shtresa KOLONA", e.Message);
            Assert.Equal(2, e.S.Live.Of(Cat.Column).Count(c => Math.Abs(c.P1.Z - 3000 * k) < 1));
        }
        Assert.Equal(4, e.S.Live.Of(Cat.Column).Count());
    }

    [Fact]
    public void A_second_file_of_the_same_building_falls_on_the_first()
    {
        var e = Ed(); e.SetTool(PlanTool.Back); e.AddUnder(Drawing(new P2(4e8, 4.5e9))); e.EditUnder(x => { x.At = new P2(6000, 5000); x.Rot = 30; }); e.Open(e.S.Live.Levels[2]);
        var b = e.AddUnder(Drawing(new P2(4e8 + 500, 4.5e9 - 200))); Assert.Equal(30, b.Rot); Assert.True((b.At - (new P2(6000, 5000) + new P2(500, -200).Rot(Math.PI / 6))).Len < 1e-6);
        // ruajtja: shënimet e kthyera nga skedari kanë të njëjtën vendosje, dhe pa sfond nuk shkruhet asgjë
        var n = System.Text.Json.JsonSerializer.Deserialize<Vk.Core.Drawing.PlanNotes>(System.Text.Json.JsonSerializer.Serialize(e.S.Notes, VkJson.Options), VkJson.Options)!; Assert.Equal(2, n.Unders.Count); Assert.True((b.At - n.Unders[1].At).Len < 0.02);
        Assert.DoesNotContain("back", System.Text.Json.JsonSerializer.Serialize(new Vk.Core.Drawing.PlanNotes(), VkJson.Options), StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Akset nga plani i arkitektit: rrathët me emra, akset e ndërprera, vizatimi i kthyer, njësia e gabuar.</summary>
public class UnderAxesTests
{
    static readonly double[] X = { 0, 5200, 11400, 16600 }, Y = { 0, 4800, 10000 };
    /// <summary>Rrjeta 1–4 / A–C e arkitektit në mm, me rrathë te një anë; <paramref name="rot"/> = vizatimi i kthyer, <paramref name="k"/> = zmadhimi i gabuar.</summary>
    static UnderDrawing Drawing(double rot = 0, double k = 1, bool bubbles = true, string layer = "S-AXES", bool noise = true)
    {
        var d = new UnderDrawing { Name = "a.dxf", Layers = { layer, "MOBILIE" }, Unit = 1 }; double a = rot * Math.PI / 180; P2 Q(double x, double y) => new P2((x - 8300) * k, (y - 5000) * k).Rot(a);
        void Line(double x0, double y0, double x1, double y1, int l = 0) { P2 p = Q(x0, y0), q = Q(x1, y1); d.Paths.Add(new() { L = l, P = new[] { p.X, p.Y, q.X, q.Y }.Select(v => (int)Math.Round(v * 10)).ToArray() }); }
        void Bubble(double x, double y, string s, int l = 0, double r = 300)
        {
            d.Paths.Add(new() { L = l, C = true, P = Enumerable.Range(0, 47).SelectMany(i => { var q = Q(x + r * Math.Cos(i * 2 * Math.PI / 48), y + r * Math.Sin(i * 2 * Math.PI / 48)); return new[] { q.X, q.Y }; }).Select(v => (int)Math.Round(v * 10)).ToArray() });
            var t = Q(x - 0.36 * 280 * s.Length, y - 140); d.Texts.Add(new() { L = l, S = s, X = t.X, Y = t.Y, H = 280 * k, A = rot });
        }
        for (int i = 0; i < 4; i++) { Line(X[i], -1600, X[i], i == 1 ? 4000 : 11600); if (i == 1) Line(X[i], 5000, X[i], 11600); if (bubbles) Bubble(X[i], -1900, (i + 1).ToString()); }
        for (int i = 0; i < 3; i++) { Line(-1600, Y[i], 18200, Y[i]); if (bubbles) Bubble(-1900, Y[i], ((char)('A' + i)).ToString()); }
        if (noise) { for (int i = 0; i < 6; i++) Bubble(2000 + 2100 * i, 2300, "D" + i, 1, 180); Line(0, 0, 16600, 0, 1); Line(3000, 1000, 3000, 9000, 1); Line(-1600, -1600, 18200, -1600, 1); }
        return d;
    }
    static string Spans(IEnumerable<Grid> l) => string.Join(" | ", PlanGrids.Families(new VkProject { Grids = l.ToList() }).Select(f => f.Names + ": " + string.Join(" ", f.Mm.Select(m => Math.Round(m)))));
    static List<Grid> Plan(bool names = true) => PlanGrids.Make(new GridSet { X = { 5200, 6200, 5200 }, Y = { 4800, 5200 }, FirstX = names ? "1" : "7", FirstY = names ? "A" : "M" });

    [Fact]
    public void Lines_that_end_at_a_named_bubble_are_the_axes()
    {
        var l = UnderAxes.Read(Drawing()); Assert.Equal("1–4: 5200 6200 5200 | A–C: 4800 5200", Spans(l));
        // aksi 2 është vizatuar me dy copa: merret i tëri
        var g = l.Single(x => x.Name == "2"); Assert.InRange((g.B - g.A).Len, 13000, 13300);
        // pa rrathë: shtresa e akseve, emrat me radhë; pa rrathë dhe pa shtresë akseshash, asgjë
        Assert.Equal("1–4: 5200 6200 5200 | A–C: 4800 5200", Spans(UnderAxes.Named(UnderAxes.Read(Drawing(bubbles: false, noise: false))))); Assert.Empty(UnderAxes.Read(Drawing(bubbles: false, layer: "0", noise: false)));
        Assert.Empty(UnderAxes.Read(new UnderDrawing()));
    }

    [Theory]
    [InlineData(0, 1.0, true), InlineData(90, 1.0, true), InlineData(180, 1.0, true), InlineData(-17.35, 1.0, true), InlineData(0, 0.1, true), InlineData(0, 1.0, false)]
    public void The_background_finds_its_place_on_the_axes(double rot, double k, bool names)
    {
        var d = Drawing(rot, k); var plan = Plan(names); var f = UnderAxes.Fit(UnderAxes.Read(d), plan, new[] { 1.0, 10, 1000 }); Assert.NotNull(f); Assert.Equal(7, f!.Value.Hits);
        var u = new PlanUnder { At = f.Value.At, Rot = f.Value.Rot, Scale = f.Value.Scale }; Assert.Equal(1 / k, u.Scale, 6); Assert.Equal(PlanUnder.Norm(-rot), u.Rot, 1);
        var a1 = u.Map(new P2(-8300 * k, -5000 * k).Rot(rot * Math.PI / 180)); Assert.True(a1.Len < 3, a1.ToString()); var c4 = u.Map(new P2(8300 * k, 5000 * k).Rot(rot * Math.PI / 180)); Assert.True((c4 - new P2(16600, 10000)).Len < 5, c4.ToString());
        // rrjetë tjetër: nuk vendoset vetë
        Assert.Null(UnderAxes.Fit(UnderAxes.Read(Drawing()), PlanGrids.Make(new GridSet { X = { 3000, 3300 }, Y = { 7000 }, FirstX = "11", FirstY = "P" })));
    }

    [Theory]
    [InlineData(0), InlineData(12)]
    public void An_empty_project_takes_its_axes_in_one_step(double rot)
    {
        var p = new VkProject { Levels = { new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 } }, Grids = PlanGrids.Make(new GridSet { X = { 6000, 6000, 5000, 6000 }, Y = { 5500, 5500, 5500 } }) };
        var e = new PlanEditor(new PlanSession(p, new PlanFile(), null, new Urim()), p.Levels[1]); e.SetTool(PlanTool.Back); e.AddUnder(Drawing(rot)); int n = e.S.Depth; string was = Spans(e.S.Live.Grids); Assert.StartsWith("1–5", was);
        Assert.True(e.TakeAxes(), e.Message); Assert.Equal("1–4: 5200 6200 5200 | A–C: 4800 5200", Spans(e.S.Live.Grids)); Assert.Contains("plani i arkitektit", e.Message); Assert.Equal(n + 1, e.S.Depth);
        var g1 = e.S.Live.Grids.Single(g => g.Name == "1"); var ga = e.S.Live.Grids.Single(g => g.Name == "A"); Assert.Equal(0, g1.A.X, 1); Assert.Equal(0, ga.A.Y, 1); Assert.Equal(-2000, g1.A.Y, 0); Assert.Equal(12000, g1.B.Y, 0);
        Assert.True(e.OneUnder!.Map(new P2(-8300, -5000).Rot(rot * Math.PI / 180)).Len < 3); e.S.Undo(); Assert.Equal(was, Spans(e.S.Live.Grids)); e.S.Redo(); Assert.StartsWith("1–4", Spans(e.S.Live.Grids));
        // kati tjetër i të njëjtit projekt: sfondi i tij bie vetë mbi akset
        e.Open(e.S.Live.Levels[0]); var u = e.AddUnder(Drawing()); Assert.Equal(7, e.UnderPlaced); Assert.True(u.Map(new P2(-8300, -5000)).Len < 3);
    }
}
