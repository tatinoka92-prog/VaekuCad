using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Kontura e soletës me vija dhe harqe: njohja, harku me rreze, kulmet, soleta e re dhe konsoli.</summary>
public class ContourTests
{
    static readonly Urim R = Urim.Default;
    static List<P2> Box5() => new() { new(0, 0), new(5000, 0), new(5000, 4000), new(0, 4000) };
    static double A(IReadOnlyList<P2> p) => Math.Abs(Geo.Area(p.ToList())) / 1e6;

    static VkProject One(List<P2>? poly = null)
    {
        var p = new VkProject { Levels = new() { new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 } } };
        p.Elements.Add(new Element { Id = "S", Cat = Cat.Slab, Type = "S20", B = 200, Outline = (poly ?? Box5()).Select(q => new P3(q.X, q.Y, 3000)).ToList() });
        return p;
    }
    static Element S(VkProject p) => p.Elements.First(e => e.Id == "S");
    static List<P2> Poly(Element e) => e.Outline.Select(q => q.XY).ToList();
    static PlanOp Op(string type, P2 at, double r = 0, P2 v = default, bool big = false) => new() { Kind = PlanKinds.Outline, Type = type, Ids = { "S" }, Base = at, R = r, Dx = v.X, Dy = v.Y, End = big ? 1 : 0 };

    [Fact]
    public void Harqet_njihen_nga_pikat_dhe_kthehen_njësoj()
    {
        // drejtkëndësh: asnjë hark
        var c = Contour.Of(Box5()); Assert.Equal(4, c.Count); Assert.All(c.N, n => Assert.Equal(0, n.Bulge));
        // brinja e djathtë hark R 3 m, me 24 korda (si nga Revit-i)
        double b = Contour.BulgeOf(4000, 3000); P2 o = Contour.CenterOf(new(5000, 0), new(5000, 4000), b); double t0 = Math.Atan2(0 - o.Y, 5000 - o.X), t = 4 * Math.Atan(b);
        var raw = new List<P2> { new(0, 0), new(5000, 0) }; for (int i = 1; i < 24; i++) raw.Add(o + new P2(3000, 0).Rot(t0 + t * i / 24)); raw.Add(new(5000, 4000)); raw.Add(new(0, 4000));
        c = Contour.Of(raw); Assert.Equal(4, c.Count); Assert.Equal(3000, c.Radius(1), 1); Assert.True(c.N[1].Bulge > 0);
        Assert.Equal(raw, c.Points());                     // i paprekur: pikat e veta
        // rrethi: dy gjysma, sipërfaqja e njëjtë
        var circle = Geo.CirclePts(new P2(1000, 2000), 2500, 48); c = Contour.Of(circle); Assert.Equal(2, c.Count); Assert.Equal(2500, c.Radius(0), 1); Assert.Equal(A(circle), A(c.Points()), 6);
        // poligoni me kënde të vërteta (tetëkëndësh: 45°) nuk bëhet hark
        Assert.Equal(8, Contour.Of(Geo.CirclePts(new P2(0, 0), 3000, 8)).Count);
    }

    [Fact]
    public void Brinja_bëhet_hark_me_rreze_dhe_drejtohet_prapë()
    {
        var p = One(); var r = PlanEdit.Apply(p, Op(ContourOps.Arc, new P2(5000, 2000), 2500)); Assert.True(r.Ok, r.Error);
        // segmenti i rrethit R 2.5 m me kordë 4 m
        double seg = 2.5 * 2.5 * Math.Asin(0.8) - 0.8 * 2.5 * 1.5; Assert.Equal(20 + seg, A(Poly(S(p))), 1); Assert.All(S(p).Outline, q => Assert.Equal(3000, q.Z));
        // rrezja ndryshohet te harku; minus = brenda soletës
        Assert.True(PlanEdit.Apply(p, Op(ContourOps.Arc, Contour.Of(Poly(S(p))).Mid(1), -2500)).Ok); Assert.Equal(20 - seg, A(Poly(S(p))), 1);
        // më i vogël se gjysma e brinjës: mesazh, asgjë nuk ndryshon
        r = PlanEdit.Apply(p, Op(ContourOps.Arc, Contour.Of(Poly(S(p))).Mid(1), 1500)); Assert.False(r.Ok); Assert.Contains("200 cm", r.Error);
        Assert.True(PlanEdit.Apply(p, Op(ContourOps.Line, Contour.Of(Poly(S(p))).Mid(1))).Ok); Assert.Equal(4, S(p).Outline.Count); Assert.Equal(20, A(Poly(S(p))), 6);
    }

    [Fact]
    public void Kulm_i_ri_hark_në_kulm_dhe_heqja_e_kulmit()
    {
        var p = One(); Assert.True(PlanEdit.Apply(p, Op(ContourOps.Insert, new P2(5000, 2000), 0, new P2(1000, 0))).Ok);
        Assert.Equal(5, S(p).Outline.Count); Assert.Equal(22, A(Poly(S(p))), 6);
        Assert.True(PlanEdit.Apply(p, Op(ContourOps.Remove, new P2(6000, 2000))).Ok); Assert.Equal(20, A(Poly(S(p))), 6);
        // hark R 1 m në kulmin (0,0): hiqet 1 − π/4 m²
        Assert.True(PlanEdit.Apply(p, Op(ContourOps.Corner, new P2(0, 0), 1000)).Ok); Assert.Equal(20 - (1 - Math.PI / 4), A(Poly(S(p))), 0.01);
        var c = Contour.Of(Poly(S(p))); Assert.Equal(5, c.Count); int k = Enumerable.Range(0, 5).First(i => c.N[i].Bulge != 0); Assert.Equal(1000, c.Radius(k), 0);
        var r = PlanEdit.Apply(p, Op(ContourOps.Corner, new P2(5000, 4000), 4500)); Assert.False(r.Ok); Assert.Contains("400 cm", r.Error);
    }

    [Fact]
    public void Harku_ruhet_kur_lëviz_kulmi_ose_brinja()
    {
        var p = One(); PlanEdit.Apply(p, Op(ContourOps.Arc, new P2(5000, 2000), 2500));
        Assert.True(PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Vertex, Ids = { "S" }, Base = new P2(5000, 4000), Dx = 0, Dy = 1000 }).Ok);
        var c = Contour.Of(Poly(S(p))); Assert.Equal(4, c.Count); Assert.Single(c.N, n => n.Bulge != 0); Assert.Contains(c.N, n => (n.P - new P2(5000, 5000)).Len < 1);
        // brinja me hark lëviz e tëra 50 cm jashtë: kulmet rrinë mbi brinjët fqinje (sipër e pjerrët: korda 5.00 → 5.10 m), forma e njëjtë
        int i = c.N.FindIndex(n => n.Bulge != 0); double r0 = c.Radius(i);
        Assert.True(PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Edge, Ids = { "S" }, Base = c.Mid(i), Dx = 500 }).Ok);
        c = Contour.Of(Poly(S(p))); Assert.Equal(r0 * 5.1 / 5, c.Radius(c.N.FindIndex(n => n.Bulge != 0)), 5.0); Assert.Contains(c.N, n => Math.Abs(n.P.X - 5500) < 1 && Math.Abs(n.P.Y) < 1);
    }

    static (PlanSession S, PlanEditor Ed) Studio()
    {
        var p = Demo.Plans(); var s = new PlanSession(p, new PlanFile(), null, R); return (s, new PlanEditor(s, p.Levels.First(l => l.Elev > 100)));
    }
    static void Text(PlanEditor ed, string t) { foreach (var c in t) Assert.True(ed.Type(c)); Assert.True(ed.Key("Enter")); }

    [Fact]
    public void Soleta_e_re_me_polilinjë_dhe_hark()
    {
        var (s, ed) = Studio(); int n = s.Live.Of(Cat.Slab).Count(); ed.All = false; ed.SnapOn = false; ed.TrackOn = false; ed.SetTool(PlanTool.Slab); ed.SlabDrop = -150;
        P2 o = new(60000, 0); ed.Click(o, 10); ed.Click(o + new P2(4000, 0), 10); ed.Click(o + new P2(4000, 3000), 10);
        // brinja e fundit hark: Tab, klikohet fundi, pastaj rrezja
        ed.Key("Tab"); Assert.True(ed.ArcNext); ed.Click(o + new P2(0, 3000), 10); Assert.True(ed.ArcOpen); ed.Move(o + new P2(2000, 3500), 10); Assert.Equal("R", ed.Readout()!.Value.B);
        Text(ed, "250"); Assert.False(ed.ArcOpen); Assert.True(ed.Key("Enter")); Assert.Equal(n + 1, s.Live.Of(Cat.Slab).Count());
        var e = s.Live.Of(Cat.Slab).Last(); Assert.All(e.Outline, q => Assert.Equal(ed.Level.Elev - 150, q.Z)); var c = Contour.Of(Poly(e)); Assert.Equal(4, c.Count); Assert.Equal(2500, c.N.Select((x, i) => c.Radius(i)).Max(), 0); Assert.True(A(Poly(e)) > 12.5);
        // Backspace heq pikën e fundit
        ed.ArcNext = false; ed.Click(o + new P2(0, 9000), 10); ed.Click(o + new P2(1000, 9000), 10); ed.Click(o + new P2(9000, 9900), 10); Assert.True(ed.Key("Back")); Assert.Equal(2, ed.Points.Count); ed.Key("Escape");
        // drejtkëndësh me përmasa dhe kënde me hark; rreth me rreze
        ed.SlabForm = SlabForm.Rect; ed.SlabRound = 500; ed.Click(o + new P2(0, 9000), 10); ed.Move(o + new P2(900, 9900), 10); Text(ed, "400;300");
        Assert.Equal(12 - 4 * 0.25 * (1 - Math.PI / 4), A(Poly(s.Live.Of(Cat.Slab).Last())), 0.01);
        ed.SlabForm = SlabForm.Circle; ed.Click(o + new P2(0, 20000), 10); ed.Move(o + new P2(900, 20000), 10); Text(ed, "300"); Assert.Equal(9 * Math.PI, A(Poly(s.Live.Of(Cat.Slab).Last())), 1);
        s.Undo(); s.Undo(); s.Undo(); Assert.Equal(n, s.Live.Of(Cat.Slab).Count());
    }

    [Fact]
    public void Pikat_e_konturës_me_mausin()
    {
        var (s, ed) = Studio(); ed.All = false; ed.SnapOn = false; ed.TrackOn = false; ed.Add(PlanTool.Slab, Box5().Select(q => q + new P2(60000, 0)).ToList()); var id = s.Live.Of(Cat.Slab).Last().Id; Element E() => s.Live.Elements.First(e => e.Id == id);
        ed.Select(new[] { id }); P2 mid = new(65000, 2000); ed.Click(mid, 50); Assert.Equal("brinja", ed.EdgeKind); ed.Key("Tab"); Assert.Equal(ContourMode.Point, ed.EdgeMode); ed.Key("Tab"); Assert.Equal(ContourMode.Arc, ed.EdgeMode);
        ed.Move(mid + new P2(600, 0), 50); Assert.NotEmpty(ed.Ghost); Text(ed, "300"); Assert.Equal("", ed.EdgeKind); var c = Contour.Of(Poly(E())); int i = c.N.FindIndex(x => x.Bulge != 0); Assert.Equal(3000, c.Radius(i), 0); Assert.True(A(Poly(E())) > 20);
        // tani mesi është pika "harku": tërhiqet dhe ndryshon rrezen; "drejtoje" e kthen
        ed.Select(new[] { id }); var g = ed.GripsOf(ed.One!); Assert.Equal(4, g.Count(x => x.Kind == "kulmi")); var h = Assert.Single(g, x => x.Kind == "harku"); ed.Click(h.At, 50); Assert.Equal(("harku", ContourMode.Arc), (ed.EdgeKind, ed.EdgeMode));
        Assert.True(ed.EdgeOnce(ContourOps.Line)); Assert.Equal(4, E().Outline.Count);
        ed.Select(new[] { id }); ed.Click(new P2(60000, 0), 50); Assert.Equal("kulmi", ed.EdgeKind); ed.Key("Tab"); Assert.Equal(ContourMode.Arc, ed.EdgeMode); Text(ed, "80"); Assert.Equal(20 - 0.64 * (1 - Math.PI / 4), A(Poly(E())), 0.01);
    }

    [Fact]
    public void Hapat_e_shkruar_soletë_konsol_dhe_kontura()
    {
        var p = Demo.Plans(); var s = new PlanSession(p, new PlanFile(), null, R); var lv = p.Levels.First(l => l.Elev > 100);
        (bool Ok, string Text) Run(string j) => PlanScript.Run(s, (System.Text.Json.Nodes.JsonArray)System.Text.Json.Nodes.JsonNode.Parse(j)!, lv.Name, false);
        int n = s.Live.Of(Cat.Slab).Count();
        var r = Run("[{\"do\":\"add_slab\",\"points\":[[6000,0],[6500,0,250],[6500,400],[6000,400]],\"h\":20,\"drop\":-15}]"); Assert.True(r.Ok, r.Text);
        var e = s.Live.Of(Cat.Slab).Last(); Assert.All(e.Outline, q => Assert.Equal(lv.Elev - 150, q.Z)); var c = Contour.Of(Poly(e)); Assert.Equal(2500, c.N.Select((x, i) => c.Radius(i)).Max(), 0); Assert.True(A(Poly(e)) > 20);
        r = Run($"[{{\"do\":\"contour\",\"id\":\"{e.Id}\",\"op\":\"corner\",\"x\":6000,\"y\":0,\"radius\":100}}]"); Assert.True(r.Ok, r.Text); Assert.Contains("R 100 cm", r.Text);
        r = Run("[{\"do\":\"add_cantilever\",\"x\":6200,\"y\":0,\"out\":120,\"h\":18}]"); Assert.True(r.Ok, r.Text); Assert.Equal(180, s.Live.Of(Cat.Slab).Last().B);
        r = Run("[{\"do\":\"add_slab\",\"shape\":\"circle\",\"x\":6000,\"y\":2000,\"radius\":300}]"); Assert.True(r.Ok, r.Text); Assert.Equal(9 * Math.PI, A(Poly(s.Live.Of(Cat.Slab).Last())), 0.1);
        Assert.Contains("250", Run("[{\"do\":\"add_slab\",\"points\":[[7000,0,100],[7500,0],[7500,400]]}]").Text + " 250"); Assert.False(Run("[{\"do\":\"add_slab\",\"points\":[[7000,0,100],[7500,0],[7500,400]]}]").Ok);
        Assert.Equal(n + 3, s.Live.Of(Cat.Slab).Count());
    }

    [Fact]
    public void Konsoli_nga_skaji_i_soletës_armohet_sipër()
    {
        // një fushë 5×5 m me trarë 30×50 dhe soletë deri te faqja e jashtme
        var p = new VkProject { Levels = new() { new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 } } };
        P2[] k = { new(0, 0), new(5000, 0), new(5000, 5000), new(0, 5000) };
        for (int i = 0; i < 4; i++)
        {
            p.Elements.Add(new Element { Id = "C" + i, Cat = Cat.Column, B = 400, H = 400, P1 = new P3(k[i].X, k[i].Y, 0), P2 = new P3(k[i].X, k[i].Y, 3000) }); var b = k[(i + 1) % 4];
            p.Elements.Add(new Element { Id = "B" + i, Cat = Cat.Beam, B = 300, H = 500, P1 = new P3(k[i].X, k[i].Y, 3000), P2 = new P3(b.X, b.Y, 3000) });
        }
        p.Elements.Add(new Element { Id = "S", Cat = Cat.Slab, Type = "S20", B = 200, Outline = new() { new(-150, -150, 3000), new(5150, -150, 3000), new(5150, 5150, 3000), new(-150, 5150, 3000) } });
        var s = new PlanSession(p, new PlanFile(), null, R); var ed = new PlanEditor(s, p.Levels[1]) { SnapOn = false, TrackOn = false }; ed.SetTool(PlanTool.Slab); ed.SlabForm = SlabForm.Cantilever; ed.CantOut = 1200;
        ed.Move(new P2(2000, -300), 100); Assert.NotNull(ed.CantAt); Assert.Equal("S", ed.CantAt!.Value.Slab); Assert.Equal(5.3 * 1.2, A(ed.CantAt.Value.Poly), 2);
        ed.Move(new P2(2500, 2500), 100); Assert.Null(ed.CantAt);          // në mes të fushës: asnjë skaj
        ed.Move(new P2(2000, -300), 100); Text(ed, "150"); var c = s.Live.Of(Cat.Slab).Last(); Assert.NotEqual("S", c.Id); Assert.Equal(5.3 * 1.5, A(Poly(c)), 2); Assert.Equal(-1650, c.Outline.Min(q => q.Y), 0);
        // skaji i zënë nuk ofrohet më
        ed.Move(new P2(2000, -160), 100); Assert.True(ed.CantAt is null || ed.CantAt.Value.Slab != "S");
        var d = SlabDesign.Run(s.Live, R).SelectMany(f => f.Panels).Where(x => x.Kind.Contains("konsol")).ToList(); Assert.NotEmpty(d); Assert.Contains(d, x => x.Kind[1] == "konsol" && Math.Max(x.AsSup[1, 0], x.AsSup[1, 1]) > 0);
    }
}
