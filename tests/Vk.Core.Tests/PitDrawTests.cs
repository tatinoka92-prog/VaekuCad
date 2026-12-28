using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using System.Text.Json.Nodes;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Gropa e ashensorit e vizatuar: një klikim brenda kafazit, dy cepa pa kafaz, hapja e radierit, fleta K-TH, analiza dhe lëvizja me kafazin.</summary>
public class PitDrawTests(ITestOutputHelper o)
{
    const double Z = -3200;

    /// <summary>Radier 20×14 m h=80 me tetë kolona; kafazet shtohen nga prova.</summary>
    static PlanEditor Open(Action<VkProject>? more = null, bool raft = true, int level = 0)
    {
        var p = new VkProject { Info = new ProjectInfo { Name = "X", Concrete = "C30/37" }, Levels = { new Level { Name = "THEMELI", Elev = Z }, new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 } } };
        foreach (double x in new[] { 1000.0, 7000, 13000, 19000 }) foreach (double y in new[] { 1000.0, 13000 }) for (int i = 0; i < 2; i++)
            p.Elements.Add(new Element { Id = $"C{x:0}_{y:0}_{i}", Cat = Cat.Column, Type = "K 50x50", B = 500, H = 500, P1 = new(x, y, i == 0 ? Z : 0), P2 = new(x, y, i == 0 ? 0 : 3000), BaseLevel = i == 0 ? "THEMELI" : "PERDHE" });
        if (raft) p.Elements.Add(new Element { Id = "raft", Cat = Cat.Foundation, Type = "Radier 80", B = 800, Outline = new() { new(0, 0, Z), new(20000, 0, Z), new(20000, 14000, Z), new(0, 14000, Z) }, BaseLevel = "THEMELI" });
        more?.Invoke(p); var s = new PlanSession(p, new PlanFile(), null, new Urim()); return new PlanEditor(s, s.Live.Levels[level]) { SnapOn = false, TrackOn = false, Ortho = false };
    }

    /// <summary>Kafaz me mure 25 cm: drita nga (x, y) me përmasat bx × by, në dy kate; derë te muri i poshtëm.</summary>
    static void Core(VkProject p, string id, double x, double y, double bx, double by, double turn = 0, double split = 0)
    {
        P2 T(double u, double v) => new P2(x, y) + new P2(u, v).Rot(turn); const double t = 250, h = t / 2;
        void W(string n, P2 a, P2 b, bool door = false) { foreach (var (z, l) in new[] { (Z, "THEMELI"), (0.0, "PERDHE") }) { var e = new Element { Id = $"{id}{n}{l[0]}", Cat = Cat.Wall, Type = "MUR 25", B = t, H = z < 0 ? 3200 : 3000, P1 = new(a.X, a.Y, z), P2 = new(b.X, b.Y, z), BaseLevel = l }; if (door) e.Openings.Add(new Opening { Offset = (b - a).Len / 2 - 450, Width = 900, Sill = 0, Head = 2100 }); p.Elements.Add(e); } }
        W("p", T(-h, -h), T(bx + h, -h), true); W("d", T(bx + h, -h), T(bx + h, by + h)); W("l", T(bx + h, by + h), T(-h, by + h)); W("m", T(-h, by + h), T(-h, -h)); if (split > 0) W("n", T(split, -h), T(split, by + h));
    }

    static List<Element> Pits(PlanEditor e) => FoundDraw.Pits(e.S.Live).ToList();
    static PlanEditor Tool(PlanEditor e, double depth = 1400) { e.FoundMode = FoundMode.Pit; e.PitNew = new PitSpec(depth); e.SetTool(PlanTool.Found); return e; }
    void Show(PlanEditor e) { var (c, k, s) = e.Drawing(); o.WriteLine(e.Prompt); o.WriteLine(s); Rows(c, k); }
    void Rows(List<DrawCheck> c, List<DrawLink> k) { foreach (var x in c) o.WriteLine($"  {(x.Ok ? "ok" : x.Soft ? "!!" : "XX")} {x.Name}: {x.Value} {x.Limit} {x.Why}"); foreach (var x in k) o.WriteLine($"  -> {x.Ok} {x.Text}"); }
    static void Go(PlanEditor e, double dx, double dy) { e.Start(PlanTool.Move); if (e.Base is null) e.Click(new P2(0, 0), 50); e.Click(e.Base!.Value + new P2(dx, dy), 50); }
    static Box Bb(Element e) => Geo.BoundsOf(e.Outline.Select(q => q.XY));

    [Fact]
    public void Nje_klikim_brenda_kafazit_vendos_gropen()
    {
        var e = Tool(Open(p => Core(p, "A", 9000, 6000, 1800, 2000))); Assert.Contains("brenda kafazit", e.Prompt); e.Move(new P2(9900, 7000), 50); Show(e);
        var (c, k, sum) = e.Drawing(); Assert.All(c, x => Assert.True(x.Ok || x.Soft, x.Name)); Assert.Contains("180×200", sum); Assert.Contains("-4.60", sum.Replace('−', '-')); Assert.Contains(k, x => x.Text.Contains("hapjen"));
        e.Click(new P2(9900, 7000), 50); var g = Assert.Single(Pits(e)); var bb = Bb(g); Assert.Equal((9000.0, 6000.0, 1800.0, 2000.0), (bb.MinX, bb.MinY, bb.W, bb.H)); Assert.Equal(-4600, g.Outline[0].Z); Assert.Equal((800.0, 800.0), (g.B, g.H)); Assert.Equal("GROPA ASHENSORI 80", g.Type);
        // radieri ka hapjen, fleta K-TH ka gropën, dhe një klikim i dytë nuk vendos tjetër
        var fl = PlanSheet.Floors(e.S.Live, new Urim()).Single(f => f.Slabs.Any(s => s.Kind == SlabKind.Raft)); Assert.Single(fl.Slabs.Single(s => s.Kind == SlabKind.Raft).Holes); Assert.Equal("G1", fl.Slabs.Single(s => s.Kind == SlabKind.Pit).Mark);
        var d = Assert.Single(PitDesign.Run(PlanEdit.GeoClone(e.S.Live), new Urim())); Assert.True(d.HasRaft); Assert.Equal((1400.0, 800.0, 800.0), (d.Depth, d.Tf, d.Tw)); Assert.False(d.Fail);
        e.Click(new P2(9900, 7000), 50); Assert.Single(Pits(e)); Assert.Contains("është vizatuar", e.Message); e.Undo(); Assert.Empty(Pits(e));
    }

    [Fact]
    public void Paneli_tregon_armimin_e_fletes_edhe_kur_radieri_ka_Ø_tjeter()
    {
        // radier 120 cm: rrjeta e tij del më e trashë se Ø e rregullave dhe hyn te U-të e gropës
        var e = Tool(Open(p => { Core(p, "A", 9000, 6000, 1800, 2000); var f = p.Elements.First(x => x.Id == "raft"); f.B = 1200; f.Type = "Radier 120"; })); var raft = SlabDesign.Run(PlanEdit.GeoClone(e.S.Live), new Urim(), null, f => f.Lowest); double dia = raft.Where(x => x.Raft).SelectMany(x => x.Sets).Where(s => s.Role == SlabSet.Mesh).Max(s => s.Dia); o.WriteLine($"radieri Ø{dia}"); Assert.True(dia > 16);
        e.Move(new P2(9900, 7000), 50); var hover = Assert.Single(e.FoundAll).Pit!.Design!; e.Click(new P2(9900, 7000), 50); var sheet = Assert.Single(PitDesign.Run(PlanEdit.GeoClone(e.S.Live), new Urim())); e.SetTool(PlanTool.Select); e.Click(new P2(9900, 7000), 50); var sel = e.PitSel!.Design!;
        foreach (var d in new[] { hover, sel }) Assert.Equal((sheet.DU, sheet.SU, sheet.DL, sheet.SL, sheet.Q, Math.Round(sheet.AsFloorReq), Math.Round(sheet.AsWallReq)), (d.DU, d.SU, d.DL, d.SL, d.Q, Math.Round(d.AsFloorReq), Math.Round(d.AsWallReq))); Assert.True(sel.DU >= dia);
    }

    [Fact]
    public void Radieri_llogaritet_jashte_fijes_dhe_paneli_mbushet_pastaj()
    {
        var e = Open(p => Core(p, "A", 9000, 6000, 1800, 2000)); var jobs = new List<(Action Work, Action Then)>(); e.Aside = (w, t) => jobs.Add((w, t)); Tool(e); e.Move(new P2(9900, 7000), 50);
        Assert.Contains(e.Drawing().Checks, x => x.Value.StartsWith("po llogaritet") && x.Ok); e.Move(new P2(9950, 7050), 50); e.Drawing(); var j = Assert.Single(jobs); j.Work(); j.Then(); e.Move(new P2(9900, 7000), 50); var c = e.Drawing().Checks; Assert.DoesNotContain(c, x => x.Value.StartsWith("po llogaritet")); Assert.Contains(c, x => x.Name.StartsWith("Fundi 80 cm: Ø"));
        // përgjigjja e një gjendjeje të vjetër nuk hyn te e reja
        e.Click(new P2(9900, 7000), 50); e.SetTool(PlanTool.Select); e.Click(new P2(9900, 7000), 50);
        Assert.Contains(e.PitState().Checks, x => x.Value.StartsWith("po llogaritet"));
        Assert.Equal(2, jobs.Count); Assert.True(e.EditPit(s => s with { Depth = 1500 })); e.PitState(); Assert.Equal(3, jobs.Count);
        jobs[1].Work(); jobs[1].Then(); Assert.Contains(e.PitState().Checks, x => x.Value.StartsWith("po llogaritet")); jobs[2].Work(); jobs[2].Then(); Assert.DoesNotContain(e.PitState().Checks, x => x.Value.StartsWith("po llogaritet"));
    }

    [Fact]
    public void Dy_ashensore_ngjitur_marrin_nje_grope_me_mur_ndares()
    {
        var e = Tool(Open(p => Core(p, "A", 9000, 6000, 3850, 2000, split: 1925))); e.Click(new P2(9500, 7000), 50); var g = Assert.Single(Pits(e)); Assert.Equal((3850.0, 2000.0), (Bb(g).W, Bb(g).H));
        var d = Assert.Single(PitDesign.Run(PlanEdit.GeoClone(e.S.Live), new Urim())); Assert.Equal(1925 + 9000, Assert.Single(d.Dividers).At);
    }

    [Fact]
    public void Enter_vendos_gropat_e_te_gjithe_kafazeve_pa_shkalle()
    {
        var e = Tool(Open(p =>
        {
            Core(p, "A", 3000, 6000, 1800, 2000); Core(p, "B", 9000, 6000, 1800, 2000, 0.3); Core(p, "S", 14500, 5000, 2600, 5000);
            p.Elements.Add(new Element { Id = "sh", Cat = Cat.Stair, Type = "Shkallë 18", B = 180, P1 = new(15000, 5200, Z), P2 = new(15000, 9000, -1600), Outline = new() { new(14500, 5200, Z), new(15700, 5200, Z), new(15700, 9000, Z), new(14500, 9000, Z) } });
        }));
        e.Move(new P2(1000, 4000), 50); Show(e); Assert.Equal(2, e.FoundAll.Count); Assert.True(e.CanPlace); e.Key("Enter"); Assert.Equal(2, Pits(e).Count); Assert.Single(e.S.File.Ops); Assert.Contains("2 gropa", e.Message);
        Assert.Contains(Pits(e), g => Math.Abs(PitDesign.Turn(g.Outline.Select(q => q.XY).ToList()) - 0.3) < 1e-4); e.Key("Enter"); Assert.Equal(2, Pits(e).Count); Assert.Contains("Asnjë kafaz pa gropë", e.Message);
    }

    [Fact]
    public void Pa_kafaz_vizatohet_me_dy_cepa_ose_me_permasa()
    {
        var e = Tool(Open()); Assert.Contains("dy cepa", e.Prompt); e.Click(new P2(9000, 6000), 50); e.Move(new P2(10000, 7000), 50); Show(e); foreach (var c in "180") Assert.True(e.Type(c)); e.Key("Tab"); foreach (var c in "210") Assert.True(e.Type(c)); e.Key("Enter");
        var g = Assert.Single(Pits(e)); Assert.Equal((9000.0, 6000.0, 1800.0, 2100.0), (Bb(g).MinX, Bb(g).MinY, Bb(g).W, Bb(g).H)); Assert.Empty(e.Points);
        // cepi mbi radier por anësorja jashtë tij, dhe kolona brenda
        e.Click(new P2(200, 6000), 50); e.Click(new P2(2200, 8000), 50); Assert.Single(Pits(e)); Assert.Contains("jashtë radierit", e.Message); e.Key("Escape"); e.Click(new P2(6500, 12000), 50); e.Click(new P2(8300, 12950), 50); Assert.Single(Pits(e));
        e.Key("Escape"); e.Click(new P2(10500, 6500), 50); e.Click(new P2(12500, 8500), 50); Assert.Single(Pits(e)); Assert.Contains("mbivendoset", e.Message);
    }

    [Fact]
    public void Pa_radier_nuk_vendoset() { var e = Tool(Open(p => Core(p, "A", 9000, 6000, 1800, 2000), raft: false)); Assert.Contains("vizato më parë radierin", e.Prompt); e.Click(new P2(9900, 7000), 50); Assert.Empty(Pits(e)); Assert.Contains("radier", e.Message); }

    [Fact]
    public void Gropa_e_zgjedhur_ndryshohet_dhe_pershtatet_te_kafazi()
    {
        var e = Tool(Open(p => Core(p, "A", 9000, 6000, 1800, 2000))); e.Click(new P2(9900, 7000), 50); string id = Pits(e)[0].Id; e.SetTool(PlanTool.Select); e.Click(new P2(9900, 7000), 50); Assert.Equal(id, Assert.Single(e.Sel)); Assert.NotNull(e.PitSel); Assert.Null(e.PitRefit); var (c, k) = e.PitState(); Rows(c, k);
        Assert.True(e.EditPit(s => s with { Depth = 1600, H = 600, Wall = 400 })); var g = Pits(e)[0]; Assert.Equal((id, -4800.0, 600.0, 400.0, "GROPA ASHENSORI 60"), (g.Id, g.Outline[0].Z, g.B, g.H, g.Type)); Assert.Equal(new PitSpec(1600, 600, 400), e.PitSel!.Spec);
        Assert.True(e.EditPit(s => s, (1700, 1900))); Assert.Equal((1700.0, 1900.0), (Bb(Pits(e)[0]).W, Bb(Pits(e)[0]).H)); Assert.NotNull(e.PitRefit); Assert.True(e.EditPit(s => s, refit: true)); Assert.Equal((1800.0, 2000.0), (Bb(Pits(e)[0]).W, Bb(Pits(e)[0]).H));
        Assert.False(e.EditPit(s => s with { Depth = 100 })); Assert.Contains("thellësia", e.Message);
    }

    [Fact]
    public void Gropa_ndjek_kafazin()
    {
        var e = Tool(Open(p => Core(p, "A", 9000, 6000, 1800, 2000))); e.Click(new P2(9900, 7000), 50); e.SetTool(PlanTool.Select); var core = new[] { "ApT", "AdT", "AlT", "AmT" };
        e.Select(core); Go(e, 500, 0); Assert.Equal(9500, Bb(Pits(e)[0]).MinX); e.Undo(); Assert.Equal(9000, Bb(Pits(e)[0]).MinX);
        // vetëm një mur: gropa mbetet
        e.Select(core[..1]); Go(e, 0, -200); Assert.Equal(6000, Bb(Pits(e)[0]).MinY); e.Undo();
        e.Select(core); e.Delete(); Assert.Empty(Pits(e)); e.Undo(); Assert.Single(Pits(e));
    }

    [Fact]
    public void Analiza_e_merr_gropen_mbi_susta()
    {
        var e = Tool(Open(p => Core(p, "A", 9000, 6000, 1800, 2000))); var r = new Urim(); var a = StructModel.Of(PlanEdit.GeoClone(e.S.Live), r); e.Click(new P2(9900, 7000), 50); var b = StructModel.Of(PlanEdit.GeoClone(e.S.Live), r);
        o.WriteLine($"susta {a.Springs.Values.Sum():0} -> {b.Springs.Values.Sum():0}; pllaka {a.Plates.Count} -> {b.Plates.Count}"); Assert.Equal(a.Springs.Values.Sum(), b.Springs.Values.Sum(), a.Springs.Values.Sum() * 0.001);
        Assert.Contains(b.Plates, x => x.Elem == Pits(e)[0].Id);
    }

    [Fact]
    public void Claude_vendos_dhe_ndryshon_gropen()
    {
        var p = Open(q => Core(q, "A", 9000, 6000, 1800, 2000)).S; var (ok, text) = PlanScript.Run(p, (JsonArray)JsonNode.Parse("""[{"do":"add_pit","points":[[990,700]],"depth":150}]""")!, "THEMELI"); o.WriteLine(text); Assert.True(ok); Assert.Contains("180×200", text); var g = FoundDraw.Pits(p.Live).Single(); Assert.Equal(-4700, g.Outline[0].Z);
        (ok, text) = PlanScript.Run(p, (JsonArray)JsonNode.Parse($$"""[{"do":"set_pit","id":"{{g.Id}}","depth":120,"t":70}]""")!, "THEMELI"); o.WriteLine(text); Assert.True(ok); g = FoundDraw.Pits(p.Live).Single(); Assert.Equal((-4400.0, 700.0), (g.Outline[0].Z, g.B));
        (ok, text) = PlanScript.Run(p, (JsonArray)JsonNode.Parse("""[{"do":"add_pit","points":[[300,300]]}]""")!, "THEMELI"); Assert.False(ok); Assert.Contains("dy cepat", text);
    }
}
