using System.Text.Json;
using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Kuotat e përdoruesit në plan: paralele me elementin, maten sërish kur ai ndryshon; fshirja e një kuote të vetme nga një rresht.</summary>
public class PlanDimsTests
{
    static readonly VkProject P = Demo.Plans(); static readonly Urim R = Urim.Default.For(P.Info);
    static readonly List<PlanSheet.Floor> F = PlanSheet.Floors(P, R); static readonly PlanSheet.Floor Fl = F[1]; static Level Lv => Fl.Levels[0];
    static Vk.Core.Drawing.Drawing View(PlanNotes? n, VkProject? p = null, int sc = 100) => PlanSheet.View(p ?? P, p is null ? Fl : PlanSheet.Floors(p, R).First(f => f.Levels.Any(l => l.Id == Lv.Id)), sc, R, null, out _, notes: n);
    static List<Dim> Own(Vk.Core.Drawing.Drawing d, string key = "kuotë|k1") => d.Items.OfType<Dim>().Where(x => x.Note == key).ToList();
    static PlanEditor Ed(out PlanSession s, VkProject? p = null) { s = new PlanSession(p ?? P, new PlanFile(), new PlanNotes(), Urim.Default); return new PlanEditor(s, s.Live.Levels.First(l => l.Id == Lv.Id)); }
    static double Cm(Dim d, int sc = 100) => Math.Round((d.B - d.A).Len * sc / 10, 1);
    static PlanEl Col(PlanEditor ed) => ed.Lv.Els.First(e => e.Cat == Cat.Column && !e.Below && e.E.H != e.E.B);
    static PlanEl Beam(PlanEditor ed) => ed.Lv.Els.Where(e => e.Cat == Cat.Beam).MinBy(e => e.E.PlanLength)!;

    [Fact]
    public void Kuota_është_paralele_me_traun_edhe_kur_ai_është_i_pjerrët()
    {
        // trau i kthyer 25°: kuota e gjatësisë ka po atë kënd, gjerësia është pingul
        var p = PlanEdit.GeoClone(P); p = p.With(p.Elements.Append(new Element { Id = "TX", Cat = Cat.Beam, Mark = "TX", Type = "30x50", B = 300, H = 500, P1 = new P3(40000, 0, Lv.Elev), P2 = new P3(40000 + 6000 * Math.Cos(25 * Math.PI / 180), 6000 * Math.Sin(25 * Math.PI / 180), Lv.Elev), BaseLevel = Lv.Id, TopLevel = Lv.Id }).ToList());
        var u = new P2(1, 0).Rot(25 * Math.PI / 180); var m = new PlanDim { Level = Lv.Id, Els = { "TX" }, Off = 900 }; var l = PlanSheet.Measure(p, null, m)!;
        Assert.InRange(Math.Abs(l.U.Dot(u)), 0.9999, 1.0001); Assert.Equal(6000, l.At[^1] - l.At[0], 0); m.Across = true; l = PlanSheet.Measure(p, null, m)!; Assert.InRange(Math.Abs(l.U.Dot(u)), 0, 1e-4); Assert.Equal(300, l.At[^1] - l.At[0], 0);
    }

    [Fact]
    public void Klikimi_mbi_kolonë_dhe_pastaj_vendi_e_vendos_kuotën()
    {
        var ed = Ed(out var s); var c = Col(ed); ed.SetTool(PlanTool.Dim); ed.Click(c.C, 100); Assert.Equal(new[] { c.Id }, ed.DimEls); Assert.Empty(s.Notes.Dims);
        var u = new P2(1, 0).Rot(c.E.Angle); var q = c.C + u.Perp * 1500; ed.Move(q, 100); Assert.NotNull(ed.DimDraft); Assert.False(ed.DimDraft!.Across); Assert.True(ed.DimPut()); var m = Assert.Single(s.Notes.Dims); Assert.Equal("k1", m.Id); Assert.Empty(ed.DimEls); Assert.Equal(PlanTool.Dim, ed.Tool);
        var d = Assert.Single(Own(View(s.Notes))); Assert.Equal(c.E.B / 10, Cm(d), 1); Assert.StartsWith("+ kuotë ", ed.Message); Assert.Equal(1500, m.Off, 0);
        // te koka e saj matet ana tjetër
        ed.Click(c.C, 100); ed.Move(c.C + u * 1500, 100); Assert.True(ed.DimDraft!.Across); Assert.True(ed.DimPut()); Assert.Equal(c.E.H / 10, Cm(Assert.Single(Own(View(s.Notes), "kuotë|k2"))), 1);
        ed.Undo(); Assert.Single(s.Notes.Dims); ed.Undo(); Assert.Empty(s.Notes.Dims); ed.Redo(); Assert.Single(s.Notes.Dims);
    }

    [Fact]
    public void Tab_e_kthen_dhe_Esc_e_heq()
    {
        var ed = Ed(out var s); var c = Col(ed); ed.SetTool(PlanTool.Dim); ed.Click(c.C, 100); ed.Move(c.C + new P2(1, 0).Rot(c.E.Angle).Perp * 1500, 100); bool was = ed.DimDraft!.Across; ed.DimTurn(); Assert.Equal(!was, ed.DimDraft!.Across);
        ed.Key("Escape"); Assert.Empty(ed.DimEls); Assert.Null(ed.DimDraft); Assert.Equal(PlanTool.Dim, ed.Tool); ed.Key("Escape"); Assert.Equal(PlanTool.Select, ed.Tool); Assert.True(s.Notes.Empty);
    }

    [Fact]
    public void Dy_kolona_dhe_dy_akse()
    {
        var ed = Ed(out var s); var a = Col(ed); var b = ed.Lv.Els.Where(e => e.Cat == Cat.Column && !e.Below && e.Id != a.Id && Math.Abs(e.C.Y - a.C.Y) < 60).MinBy(e => (e.C - a.C).Len)!;
        double gap = Math.Abs(a.E.P1.X - b.E.P1.X); bool flat = Math.Abs(new P2(1, 0).Rot(a.E.Angle).X) > 0.9; var m = new PlanDim { Level = Lv.Id, Els = { a.Id, b.Id }, Across = !flat, Off = 1200, Points = DimPoints.Centres }; Assert.True(ed.AddDim(m), ed.Message);
        Assert.Equal(gap / 10, Cm(Assert.Single(Own(View(s.Notes)))), 1);
        m.Points = DimPoints.Faces; Assert.Equal(3, Own(View(s.Notes)).Count); m.Points = DimPoints.Total; Assert.Single(Own(View(s.Notes)));
        // aksi matet pingul me vete
        var g = s.Live.Grids.Where(x => x.C is null && Math.Abs((x.B - x.A).Unit.X) < 0.01).OrderBy(x => x.A.X).Take(2).ToList(); var ax = new PlanDim { Level = Lv.Id, Els = g.Select(x => PlanDim.AxisPrefix + PlanNotes.AxisKey(x)).ToList(), Off = 500 }; Assert.True(ed.AddDim(ax), ed.Message);
        Assert.Equal((g[1].A.X - g[0].A.X) / 10, Cm(Assert.Single(Own(View(s.Notes), ax.Key))), 1);
    }

    [Fact]
    public void Trau_mbi_disa_mbështetje_del_me_dritat_e_hapësirave()
    {
        // fasada B169…B173 e modeluar si një tra i vetëm mbi gjashtë kolona
        var p = P.With(P.Elements.Where(e => e.Id is not ("B170" or "B171" or "B172" or "B173")).ToList()); int at = p.Elements.FindIndex(e => e.Id == "B169"); var one = p.Elements[at].Shell(); one.P2 = P.Elements.First(e => e.Id == "B173").P2; p.Elements[at] = one;
        string b = "B169"; var fl = PlanSheet.Floors(p, R).First(f => f.Beams.Any(x => x.Id == b)); var sp = fl.Beams.Where(x => x.Id == b).ToList(); Assert.Equal(5, sp.Count); var m = new PlanDim { Level = fl.Levels[0].Id, Els = { b }, Off = 700 }; var l = PlanSheet.Measure(p, fl, m)!;
        Assert.InRange(l.At.Count, 9, 10);
        foreach (var x in sp) Assert.Contains(l.At.Zip(l.At.Skip(1), (p, q) => q - p), w => Math.Abs(w - x.Ln) < 6);
        m.Points = DimPoints.Centres; var c = PlanSheet.Measure(p, fl, m)!.At; Assert.Equal(6, c.Count); Assert.Equal(new[] { 5000.0, 5500, 5500, 5500, 5000 }, c.Zip(c.Skip(1), (x, y) => Math.Round((y - x) / 100) * 100)); m.Points = DimPoints.Total; Assert.Equal(2, PlanSheet.Measure(p, fl, m)!.At.Count);
        // te muri i bazamentit nën trau, klikimi merr trarin
        var s = new PlanSession(p, new PlanFile(), new PlanNotes(), Urim.Default); var ed = new PlanEditor(s, s.Live.Levels.First(x => x.Id == fl.Levels[0].Id)); Assert.Equal(b, ed.DimUnder(sp[1].Mid, 60));
    }

    [Fact]
    public void Kuota_matet_sërish_kur_kolona_lëviz_dhe_zhduket_me_të()
    {
        var ed = Ed(out var s); var a = Col(ed); var b = ed.Lv.Els.Where(e => e.Cat == Cat.Column && !e.Below && e.Id != a.Id && Math.Abs(e.C.Y - a.C.Y) < 60 && e.C.X > a.C.X).MinBy(e => e.C.X)!; bool flat = Math.Abs(new P2(1, 0).Rot(a.E.Angle).X) > 0.9;
        Assert.True(ed.AddDim(new PlanDim { Level = Lv.Id, Els = { a.Id, b.Id }, Across = !flat, Off = 1200, Points = DimPoints.Centres })); double w = Cm(Assert.Single(Own(View(s.Notes, s.Live))));
        var (ok, text) = PlanScript.Run(s, (JsonArray)JsonNode.Parse("[{\"do\":\"move\",\"ids\":[\"" + b.Id + "\"],\"dx\":30,\"dy\":0}]")!, s.Live.Levels.First(l => l.Id == Lv.Id).Name); Assert.True(ok, text);
        Assert.Equal(w + 30, Cm(Assert.Single(Own(View(s.Notes, s.Live)))), 1);
        var gone = s.Live.With(s.Live.Elements.Where(e => e.Id != a.Id).ToList()); Assert.Empty(Own(View(s.Notes, gone)));     // pa elementin e parë kuota nuk del, dhe plani hapet
    }

    [Theory]
    [InlineData(50)]
    [InlineData(100)]
    [InlineData(200)]
    public void Shkalla_nuk_e_ndryshon_masën(int sc)
    {
        var ed = Ed(out var s); var c = Col(ed); Assert.True(ed.AddDim(new PlanDim { Level = Lv.Id, Els = { c.Id }, Off = 1500 })); var d = Assert.Single(Own(View(s.Notes, sc: sc))); Assert.Equal(c.E.B / 10, Cm(d, sc), 1); Assert.Equal(sc, d.Scale); Assert.Equal(PlanDim.H0, d.TextH, 2);
    }

    [Fact]
    public void Fshihet_vetëm_njëra_kuotë_e_rreshtit_dhe_e_fundit_e_fik_rreshtin()
    {
        var n = new PlanNotes(); var d = View(n); var row = d.Items.OfType<Dim>().Where(x => x.Note?.StartsWith("kuota-jashtë|") == true).GroupBy(x => x.Note!).First(g => g.Count() is >= 4 and < 12); var l = row.ToList(); var cut = l[1];
        n.DropDim(row.Key, cut, 100, l.Count - 1); var now = View(n).Items.OfType<Dim>().Where(x => x.Note == row.Key).ToList(); Assert.Equal(l.Count - 1, now.Count); Assert.DoesNotContain(now, x => (x.A - cut.A).Len < 0.01 && (x.B - cut.B).Len < 0.01);
        // edhe në shkallë tjetër hiqet po ajo
        var half = View(n, sc: 50).Items.OfType<Dim>().Where(x => x.Note == row.Key).ToList(); Assert.Equal(l.Count - 1, half.Count);
        // ruhet me zgjedhjet e fletës dhe kthehet me "kthe në vend"
        var again = JsonSerializer.Deserialize<PlanNotes>(JsonSerializer.Serialize(n, VkJson.Options), VkJson.Options)!; Assert.Equal(l.Count - 1, View(again).Items.OfType<Dim>().Count(x => x.Note == row.Key));
        foreach (var x in now.ToList()) { var left = View(n).Items.OfType<Dim>().Count(q => q.Note == row.Key) - 1; n.DropDim(row.Key, x, 100, left); }
        Assert.DoesNotContain(View(n).Items, x => x.Note == row.Key); Assert.True(n.Items[row.Key].Off);
    }

    [Fact]
    public void Edhe_nga_kuota_ime_fshihet_një_pjesë()
    {
        var ed = Ed(out var s); var a = Col(ed); var b = ed.Lv.Els.Where(e => e.Cat == Cat.Column && !e.Below && e.Id != a.Id && Math.Abs(e.C.Y - a.C.Y) < 60).MinBy(e => (e.C - a.C).Len)!; bool flat = Math.Abs(new P2(1, 0).Rot(a.E.Angle).X) > 0.9;
        Assert.True(ed.AddDim(new PlanDim { Level = Lv.Id, Els = { a.Id, b.Id }, Across = !flat, Off = 1200 })); var l = Own(View(s.Notes)); Assert.Equal(3, l.Count); s.Notes.DropDim("kuotë|k1", l[0], 100, 2); Assert.Equal(2, Own(View(s.Notes)).Count);
        var copy = s.Notes.Clone(); copy.Dims[0].Gone!.Clear(); Assert.Single(s.Notes.Dims[0].Gone!);     // kopja është e veta
        s.Notes.DropDim("kuotë|k1", l[1], 100, 0); Assert.Empty(s.Notes.Dims);
    }

    [Fact]
    public void Kuotat_ruhen_dalin_në_fletë_dhe_nuk_prekin_planin_kur_nuk_ka()
    {
        var o = new SheetOptions { Plan = new PlanNotes() }; var c = Fl.Cuts.First(x => x.Column && !x.Below); o.Plan.Dims.Add(new PlanDim { Id = "k1", Level = Lv.Id, Els = { c.Id }, Off = 1500, Points = DimPoints.Total });
        Assert.False(o.Plan.Empty); var again = JsonSerializer.Deserialize<PlanNotes>(JsonSerializer.Serialize(o.Plan, VkJson.Options), VkJson.Options)!; var m = Assert.Single(again.Dims); Assert.Equal((c.Id, 1500.0, DimPoints.Total), (m.Els[0], m.Off, m.Points));
        var log = new List<string>(); var sheets = Pipeline.PlanSheets(P, R, log, 1, o); Assert.Single(sheets.SelectMany(s => s.Content.Items).OfType<Dim>(), x => x.Note == "kuotë|k1");
        o.Plan.Off.Add(PlanNotes.Mine); Assert.DoesNotContain(View(o.Plan).Items, x => x.Note == "kuotë|k1");
        static string Dump(Vk.Core.Drawing.Drawing d) => string.Join("\n", d.Items.Select(x => x.ToString())); Assert.Equal(Dump(View(null)), Dump(View(new PlanNotes())));
    }

    [Fact]
    public void Komandat_add_dim_dhe_delete_dim()
    {
        var ed = Ed(out var s); var c = Col(ed); string lv = s.Live.Levels.First(l => l.Id == Lv.Id).Name; static JsonArray J(string x) => (JsonArray)JsonNode.Parse(x)!;
        var (ok, text) = PlanScript.Run(s, J("[{\"do\":\"add_dim\",\"ids\":[\"" + c.Id + "\"],\"off\":120,\"size\":2.5}]"), lv); Assert.True(ok, text); Assert.Contains("[k1]", text); var m = Assert.Single(s.Notes.Dims); Assert.Equal((1200.0, 2.5), (m.Off, m.TextH));
        (ok, text) = PlanScript.Run(s, J("[{\"do\":\"add_dim\",\"axes\":[\"1\",\"2\"],\"off\":0}]"), lv); Assert.True(ok, text); Assert.Equal(2, s.Notes.Dims.Count); Assert.Contains("Kuotat e përdoruesit", PlanScript.List(s, lv).Text);
        (ok, _) = PlanScript.Run(s, J("[{\"do\":\"add_dim\",\"axes\":[\"99\"]}]"), lv); Assert.False(ok); (ok, _) = PlanScript.Run(s, J("[{\"do\":\"add_dim\",\"ids\":[\"nuk ka\"]}]"), lv); Assert.False(ok);
        (ok, text) = PlanScript.Run(s, J("[{\"do\":\"delete_dim\",\"id\":\"k1\"}]"), lv); Assert.True(ok, text); Assert.Equal("k2", Assert.Single(s.Notes.Dims).Id);
    }
}
