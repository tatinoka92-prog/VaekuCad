using System.Text.Json;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Shkrimi i lirë dhe shënimi me shigjetë i përdoruesit: vendi, shigjeta te faqja e elementit, lidhja me të, ndryshimet dhe fleta.</summary>
public class PlanTextsTests
{
    static readonly VkProject P = Demo.Plans(); static readonly Urim R = Urim.Default.For(P.Info);
    static readonly List<PlanSheet.Floor> F = PlanSheet.Floors(P, R); static readonly PlanSheet.Floor Fl = F[1]; static Level Lv => Fl.Levels[0];
    static Vk.Core.Drawing.Drawing View(PlanNotes? n, VkProject? p = null) => PlanSheet.View(p ?? P, p is null ? Fl : PlanSheet.Floors(p, R).First(f => f.Levels.Any(l => l.Id == Lv.Id)), 100, R, null, out _, notes: n);
    static List<Prim> Own(Vk.Core.Drawing.Drawing d, string key = "shkrim|s1") => d.Items.Where(x => x.Note == key).ToList();
    static PlanEditor Ed(out PlanSession s, VkProject? p = null) { var q = p ?? P; s = new PlanSession(q, new PlanFile(), new PlanNotes(), Urim.Default); return new PlanEditor(s, s.Live.Levels.First(l => l.Id == Lv.Id)); }
    static PlanEl Col(PlanEditor ed) => ed.Lv.Els.First(e => e.Cat == Cat.Column && !e.Below);
    /// <summary>Klikon dhe shkruan, si kutia e shkrimit.</summary>
    static PlanText Put(PlanEditor ed, string text, params P2[] at)
    {
        PlanText? asked = null; void Take(PlanText t) => asked = t; ed.TextAsked += Take; foreach (var q in at) ed.Click(q, 100); ed.TextAsked -= Take;
        Assert.NotNull(asked); Assert.True(ed.TextEnd(text)); return ed.S.Notes.Texts[^1];
    }

    [Fact]
    public void Shkrimi_i_lirë_del_ku_u_klikua_me_madhësinë_e_vet()
    {
        var ed = Ed(out var s); ed.SetTool(PlanTool.Text); ed.TextH = 3.5; var at = new P2(3000, 2500); var t = Put(ed, "Betoni C30/37\nhekuri B500C\n", at);
        Assert.Equal("Betoni C30/37\nhekuri B500C", t.Text); Assert.Null(t.Tip); Assert.Equal(PlanTool.Text, ed.Tool);
        var l = Own(View(s.Notes)).OfType<Text>().ToList(); Assert.Equal(2, l.Count); Assert.All(l, x => Assert.Equal(3.5, x.H));
        Assert.InRange((l[0].At - at * 0.01).Len, 0, 0.02); Assert.Equal(HA.Left, l[0].Ha); Assert.Equal(l[0].At.X, l[1].At.X, 6); Assert.True(l[1].At.Y < l[0].At.Y - 3.5);
        Assert.Equal(2, Own(View(s.Notes)).Count);          // pa vijë dhe pa kornizë
        ed.Undo(); Assert.Empty(s.Notes.Texts); ed.Redo(); Assert.Single(s.Notes.Texts);
    }

    [Fact]
    public void Teksti_bosh_dhe_Esc_nuk_lënë_asgjë()
    {
        var ed = Ed(out var s); ed.SetTool(PlanTool.Text); ed.Click(new P2(3000, 2500), 100); Assert.NotNull(ed.TextDraft); Assert.False(ed.TextEnd("  \n ")); Assert.Null(ed.TextDraft); Assert.Empty(s.Notes.Texts); Assert.False(s.CanUndo);
        ed.TextKind = TextKind.Arrow; ed.Click(new P2(3000, 2500), 100); Assert.True(ed.Busy); ed.Key("Escape"); Assert.False(ed.Busy); Assert.Equal(PlanTool.Text, ed.Tool); ed.Key("Escape"); Assert.Equal(PlanTool.Select, ed.Tool); Assert.True(s.Notes.Empty);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Shigjeta_mbaron_te_faqja_e_kolonës(bool frame)
    {
        foreach (var (dx, dy) in new[] { (2500.0, 1800.0), (-2500, 1800), (2200, -1500), (-2400, -1700) })
        {
            var ed = Ed(out var s); ed.SetTool(PlanTool.Text); ed.TextKind = TextKind.Arrow; ed.TextFrame = frame; var c = Col(ed); var m = PlanText.Middle(c.E); var t = Put(ed, "Kolona rritet te kati sipër", m, m + new P2(dx, dy));
            Assert.Equal(c.Id, t.El); Assert.False(t.Dot); var l = Own(View(s.Notes)); var tip = Assert.Single(l.OfType<Hatch>()).Boundary[0]; var o = PlanEl.Outline(c.E).Select(q => q * 0.01).ToList();
            Assert.InRange(Geo.DistToPoly(o, tip), 0, 0.02); Assert.InRange((tip - m * 0.01).Len, 0.5, 10); Assert.Equal(frame ? 1 : 0, l.OfType<PLine>().Count());
            // shkrimi është në anën e klikuar dhe shigjeta nuk kalon mbi të
            var x = l.OfType<Text>().Single(); Assert.Equal(dx > 0 ? HA.Left : HA.Right, x.Ha); var lead = l.OfType<Line>().Single(q => q.Lead); Assert.True((lead.A - lead.B).Len > 5);
        }
    }

    [Fact]
    public void Te_soleta_vija_mbaron_me_pikë_aty_ku_u_klikua()
    {
        var ed = Ed(out var s); ed.SetTool(PlanTool.Text); ed.TextKind = TextKind.Arrow; var sl = ed.Lv.Els.First(e => e.Plate); var q = Enumerable.Range(1, 400).Select(i => Geo.BoundsOf(sl.Poly) is var b ? new P2(b.MinX + b.W * (i % 20) / 20, b.MinY + b.H * (i / 20) / 20.0) : default).First(p => ed.Lv.At(p, 1).FirstOrDefault()?.Plate == true);
        var t = Put(ed, "Hapje për ventilim", q, q + new P2(1500, 1500)); Assert.True(t.Dot); var dot = Assert.Single(Own(View(s.Notes)).OfType<Circle>()); Assert.InRange((dot.C - q * 0.01).Len, 0, 1e-6);
    }

    [Fact]
    public void Shënimi_ndjek_kolonën_dhe_mbetet_kur_ajo_fshihet()
    {
        var ed = Ed(out var s); ed.SetTool(PlanTool.Text); ed.TextKind = TextKind.Arrow; var c = Col(ed); var m = PlanText.Middle(c.E); Put(ed, "K e re", m, m + new P2(1800, 1600));
        P2 At(VkProject p) => Own(View(s.Notes, p)).OfType<Text>().Single().At; var was = At(P);
        foreach (var (dx, dy) in new[] { (600.0, 0.0), (-350, 500) })
        {
            var p = PlanEdit.GeoClone(P); var r = PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Move, Ids = { c.Id }, Dx = dx, Dy = dy }); Assert.True(r.Ok, r.Error); Assert.InRange((At(p) - was - new P2(dx, dy) * 0.01).Len, 0, 0.02);
        }
        var q = PlanEdit.GeoClone(P); q.Elements.RemoveAll(e => e.Id == c.Id); Assert.InRange((At(q) - was).Len, 0, 1e-6); Assert.Single(Own(View(s.Notes, q)).OfType<Hatch>());
    }

    [Fact]
    public void Lëviz_rrotullohet_zmadhohet_dhe_fshihet_si_shënimet_e_tjera()
    {
        var ed = Ed(out var s); ed.SetTool(PlanTool.Text); Put(ed, "Shkrim prove", new P2(3000, 2500)); const string K = "shkrim|s1"; var d = View(s.Notes); var pk = new PlanNotePick(d.Items, d.Notes, s.Notes); var t0 = Own(d).OfType<Text>().Single();
        var mid = PlanNotes.Centre(Own(d)); Assert.Equal(K, pk.At(mid, 0.5, PlanNotes.Own)); Assert.Null(pk.At(mid + new P2(0, 30), 0.5, PlanNotes.Own)); Assert.True(pk.CanTurn(K));
        // hija gjatë zvarritjes dhe rrotullimit = ajo që del pas lëshimit
        void Same(List<Prim> g) { var n = Own(View(s.Notes)); Assert.Equal(g.Count, n.Count); foreach (var (a, b) in g.OfType<Text>().Zip(n.OfType<Text>())) { Assert.InRange((a.At - b.At).Len, 0, 0.02); Assert.Equal(a.Rot, b.Rot, 4); Assert.Equal(a.H, b.H, 4); } }
        var g1 = pk.Moved(K, new P2(12, -7.5)); s.EditNotes(n => n.MoveAll(new[] { K }, pk.Info, new P2(12, -7.5))); Same(g1); Assert.InRange((Own(View(s.Notes)).OfType<Text>().Single().At - t0.At - new P2(12, -7.5)).Len, 0, 0.02);
        d = View(s.Notes); pk = new PlanNotePick(d.Items, d.Notes, s.Notes); var g2 = pk.Turned(K, 21.3); s.EditNotes(n => n.Edit(K, e => e.Angle = pk.AngleFor(K, 21.3))); Same(g2);
        d = View(s.Notes); pk = new PlanNotePick(d.Items, d.Notes, s.Notes); Assert.Equal(21.3, pk.Pose(K).Rot, 3); Assert.InRange((pk.Pose(K).C - d.Notes[K].C).Len, 0, 1e-9);
        s.EditNotes(n => n.Edit(K, e => e.Scale += 0.2)); Assert.Equal(3.0, s.Notes.Texts[0].H, 6); s.EditNotes(n => n.SetScale(PlanNotes.Own, 2)); Assert.Equal(6.0, Own(View(s.Notes)).OfType<Text>().Single().H, 6);
        s.EditNotes(n => n.SetOff(PlanNotes.Own, true)); Assert.Empty(Own(View(s.Notes))); s.EditNotes(n => n.SetOff(PlanNotes.Own, false));
        s.EditNotes(n => n.Edit(K, e => e.Off = true)); Assert.Empty(s.Notes.Texts); s.Undo(); Assert.Single(s.Notes.Texts);
    }

    [Fact]
    public void Teksti_i_ri_nis_nga_i_njëjti_vend_dhe_shigjeta_kalon_te_element_tjetër()
    {
        var ed = Ed(out var s); ed.SetTool(PlanTool.Text); var t = Put(ed, "Shkurt", new P2(3000, 2500)); var h = t.Hook(100); ed.SetText(t.Key, "Një tekst shumë më i gjatë\nme dy rreshta"); Assert.InRange((s.Notes.Texts[0].Hook(100) - h).Len, 0, 0.3);
        var c = Col(ed); var m = PlanText.Middle(c.E); ed.PointText(t.Key, m); Assert.Equal((c.Id, false), (s.Notes.Texts[0].El, s.Notes.Texts[0].Dot)); Assert.Single(Own(View(s.Notes)).OfType<Hatch>());
        ed.PointText(t.Key, null); Assert.Null(s.Notes.Texts[0].Tip); Assert.Null(s.Notes.Texts[0].El); Assert.Single(ed.CopyTexts(new[] { t.Key })); Assert.Equal(new[] { "s1", "s2" }, s.Notes.Texts.Select(x => x.Id));
        ed.SetText(t.Key, " "); Assert.Equal("s2", Assert.Single(s.Notes.Texts).Id);
    }

    [Fact]
    public void Ruhet_me_projektin_dhe_del_vetëm_te_kati_i_vet()
    {
        var n = new PlanNotes(); Assert.True(n.Empty); n.Texts.Add(new PlanText { Id = "s1", Level = Lv.Id, Text = "Këtu\nçarje", At = new P2(3000, 2500), Frame = true, Tip = new P2(1000, 1000), El = "x", Q = new P2(1, 2), Angle = 20 }); Assert.False(n.Empty);
        var json = JsonSerializer.Serialize(n, VkJson.Options); var q = JsonSerializer.Deserialize<PlanNotes>(json, VkJson.Options)!; var (a, b) = (n.Texts[0], Assert.Single(q.Texts));
        Assert.Equal((a.Text, a.At, a.Tip, a.El, a.Q, a.Angle, a.Frame, a.H, a.Level), (b.Text, b.At, b.Tip, b.El, b.Q, b.Angle, b.Frame, b.H, b.Level)); Assert.DoesNotContain("MyTexts", JsonSerializer.Serialize(new PlanNotes(), VkJson.Options), StringComparison.OrdinalIgnoreCase);
        var c = n.Clone(); c.Texts[0].Text = "tjetër"; Assert.Equal("Këtu\nçarje", n.Texts[0].Text);
        Vk.Core.Drawing.Drawing On(PlanNotes x, int i) => PlanSheet.View(P, F[i], 100, R, null, out _, notes: x); Assert.NotEmpty(Own(On(n, 1))); Assert.Empty(Own(On(n, 2))); n.Texts[0].All = true; Assert.NotEmpty(Own(On(n, 2)));
        // pa shkrime plani del pikërisht si më parë
        Assert.Equal(View(null).Items.Count, View(new PlanNotes()).Items.Count);
    }

    [Fact]
    public void Del_te_fleta_dhe_te_eksporti()
    {
        var o = new SheetOptions { Plan = new PlanNotes() }; o.Plan.Texts.Add(new PlanText { Id = "s1", Level = Lv.Id, Text = "SHËNIM IM", At = new P2(3000, 2500), Tip = new P2(2000, 1200) });
        var pack = SheetKinds.Packs(SheetKinds.Plans, P, Urim.Default, o, new ManualFile(), null, new List<string>())[0]; Assert.Single(pack.Sheets.SelectMany(s => s.Drawing.Items).OfType<Text>(), t => t.S == "SHËNIM IM");
        using var ms = new MemoryStream(); pack.Write(ms); ms.Position = 0; Assert.Single(SheetPack.Read(ms).Sheets.SelectMany(s => s.Drawing.Items).OfType<Text>(), t => t.S == "SHËNIM IM");
    }

    [Fact]
    public void Komandat_add_text_dhe_delete_text()
    {
        var ed = Ed(out var s); var c = Col(ed); string lv = s.Live.Levels.First(l => l.Id == Lv.Id).Name; System.Text.Json.Nodes.JsonArray J(string x) => (System.Text.Json.Nodes.JsonArray)System.Text.Json.Nodes.JsonNode.Parse(x)!;
        var (ok, text) = PlanScript.Run(s, J("[{\"do\":\"add_text\",\"text\":\"Nga Claude\",\"x\":600,\"y\":500,\"id\":\"" + c.Id + "\",\"size\":3.5}]"), lv); Assert.True(ok, text); Assert.Contains("[s1]", text);
        var t = Assert.Single(s.Notes.Texts); Assert.Equal((c.Id, 3.5), (t.El, t.H)); (ok, text) = PlanScript.Run(s, J("[{\"do\":\"delete_text\",\"id\":\"s1\"}]"), lv); Assert.True(ok, text); Assert.Empty(s.Notes.Texts);
    }
}
