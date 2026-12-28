using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Moduli "Kullat": disa objekte në një projekt mbi kate nëntokë të përbashkëta, si tip ose si variante.</summary>
public class PlanTowersTests
{
    static PlanSession New() => new(Demo.TwoBuildings(), new PlanFile(), null, Urim.Default);
    static PlanSession Two() { var s = New(); var r = s.Do(PlanTowers.Split(s.Live, PlanTowers.Propose(s.Live))); Assert.True(r.Ok, r.Error); return s; }
    static PlanSession Three(bool link = true)
    {
        var s = Two(); var r = s.Do(PlanTowers.Copy(s, "KULLA A", "KULLA C", new P2(15000, 5000), 90, link)); Assert.True(r.Ok, r.Error); return s;
    }

    [Fact]
    public void Kullat_gjenden_vetë_nga_pjesët_që_nuk_preken()
    {
        var t = PlanTowers.Propose(Demo.TwoBuildings());
        Assert.Equal(new[] { "KULLA A", "KULLA B" }, t.Select(x => x.Name));
        Assert.True(Geo.Inside(t[0].Zone, new P2(5000, 10000)) && !Geo.Inside(t[0].Zone, new P2(20000, 2500)));
        Assert.True(Geo.Inside(t[1].Zone, new P2(20000, 2500)));
        Assert.Single(PlanTowers.Propose(Demo.Build()));          // një objekt i vetëm
    }

    [Fact]
    public void Ndarja_u_jep_kateve_emrin_e_kullës_dhe_nëntoka_mbetet_e_përbashkët()
    {
        var s = Two(); var p = s.Live;
        Assert.Equal(new[] { "KATI -1", "PERDHE" }, p.LevelsOf("").Select(l => l.Name));
        Assert.Equal(new[] { "KATI 1", "KATI 2", "KATI 3", "KATI 4", "TARRACA A" }, p.Levels.Where(l => l.Tower == "KULLA A").Select(PlanTowers.Short));
        Assert.Equal(new[] { "KATI 1", "KATI 2 B", "TARRACA B" }, p.Levels.Where(l => l.Tower == "KULLA B").Select(PlanTowers.Short));
        // kati 1 është në të njëjtën kuotë te të dyja, por secila ka të vetin
        var c = p.Of(Cat.Column).First(e => e.P1.XY == new P2(15000, 0) && e.P2.Z == 3000); Assert.Equal("KULLA B · KATI 1", c.TopLevel);
        // çdo element del vetëm në planin e kullës së vet
        var fl = s.Floors();
        Assert.Equal(new[] { "KATI -1", "PERDHE", "KULLA A · KATI 1", "KULLA A · KATI 4", "KULLA A · TARRACA A", "KULLA B · KATI 1" }.OrderBy(x => x), fl.Select(f => f.Levels[0].Name).OrderBy(x => x));
        Assert.All(fl.Where(f => f.Tower == "KULLA A"), f => Assert.All(f.Beams, b => Assert.True(b.Mid.X < 11000)));
        Assert.All(fl.Where(f => f.Tower == "KULLA B"), f => Assert.All(f.Cuts, b => Assert.True(b.C.X > 14000)));
        s.Undo(); Assert.Null(s.Live.Towers); Assert.Equal(9, s.Live.Levels.Count);
    }

    [Fact]
    public void Kulla_tip_ndjek_origjinalin_dhe_nuk_vizatohet_dy_herë()
    {
        var s = Three(); var p = s.Live;
        int a = p.Elements.Count(e => p.TowerOf(e)?.Name == "KULLA A" && e.P2.Z > 700 || e.Outline.Count > 2 && p.TowerOf(e)?.Name == "KULLA A" && e.Outline.Max(q => q.Z) > 700);
        Assert.True(p.Elements.Count(e => e.Id.EndsWith("@t1")) >= a);
        var f1 = s.Floors(); Assert.DoesNotContain(f1, f => f.Tower == "KULLA C");
        var k1 = f1.First(f => f.Tower == "KULLA A"); Assert.Equal(2 * k1.Levels.Count, k1.Copies);
        Assert.Same(k1, s.FloorOf(p.Levels.First(l => l.Tower == "KULLA C" && l.Elev == 3000)));
        // ndryshimi te A shkon te C; ndryshimi te C nuk lejohet
        var col = p.Of(Cat.Column).First(e => e.P1 == new P3(5000, 10000, 0));
        Assert.True(s.Do(new PlanOp { Kind = PlanKinds.Section, Ids = new() { col.Id }, B = 600, H = 600 }).Ok);
        Assert.Equal(600, s.Live.Elements.Single(e => e.Id == col.Id + "@t1").B);
        var no = s.Do(new PlanOp { Kind = PlanKinds.Section, Ids = new() { col.Id + "@t1" }, B = 300, H = 300 });
        Assert.False(no.Ok); Assert.Contains("tip", no.Error);
        // kat i ri te A: edhe C merr një kat
        var t = s.Levels(); Assert.DoesNotContain(t.Rows, r => r.Tower == "KULLA C");
        t.AddAbove(t.Rows.First(r => r.Name == "KULLA A · KATI 3")); int n = s.Live.Levels.Count(l => l.Tower == "KULLA C");
        var add = s.Do(t.ToOp()!); Assert.True(add.Ok, add.Error); Assert.Equal(n + 1, s.Live.Levels.Count(l => l.Tower == "KULLA C"));
        Assert.Equal(3, s.Live.Levels.Count(l => l.Tower == "KULLA B"));
    }

    [Fact]
    public void Varianti_ndryshohet_më_vete_dhe_kthehet_përsëri_tip()
    {
        var s = Three(); var id = s.Live.Of(Cat.Column).First(e => e.P1 == new P3(5000, 10000, 0)).Id;
        Assert.True(s.Link("KULLA C", false).Ok);
        Assert.Contains(s.Floors(), f => f.Tower == "KULLA C");
        Assert.True(s.Do(new PlanOp { Kind = PlanKinds.Section, Ids = new() { id + "@t1" }, B = 700, H = 700 }).Ok);
        Assert.True(s.Do(new PlanOp { Kind = PlanKinds.Section, Ids = new() { id }, B = 600, H = 600 }).Ok);
        Assert.Equal((600.0, 700.0), (s.Live.Elements.Single(e => e.Id == id).B, s.Live.Elements.Single(e => e.Id == id + "@t1").B));
        var back = s.Link("KULLA C", true); Assert.True(back.Ok, back.Error); Assert.Contains(back.Effects, e => e.What.Contains("hiqet"));
        Assert.Equal(600, s.Live.Elements.Single(e => e.Id == id + "@t1").B);
        s.Undo(); Assert.Equal(700, s.Live.Elements.Single(e => e.Id == id + "@t1").B);
    }

    [Fact]
    public void Kulla_lëviz_riemërtohet_dhe_fshihet_me_një_Ctrl_Z()
    {
        var s = Three(); var id = s.Live.Of(Cat.Column).First(e => e.P1 == new P3(5000, 10000, 0)).Id + "@t1"; var q = s.Live.Elements.Single(e => e.Id == id).P1.XY;
        var m = s.MoveTower("KULLA C", new P2(500, -200)); Assert.True(m.Ok, m.Error);
        Assert.True((s.Live.Elements.Single(e => e.Id == id).P1.XY - q - new P2(500, -200)).Len < 1);
        Assert.False(s.MoveTower("KULLA C", new P2(-15000, -5000)).Ok);          // mbi KULLA A
        Assert.True(s.RenameTower("KULLA C", "OBJEKTI 3").Ok); Assert.Contains(s.Live.Levels, l => l.Name == "OBJEKTI 3 · KATI 1");
        Assert.True(s.RenameTower("KULLA A", "OBJEKTI 1").Ok); Assert.Contains(s.Live.Levels, l => l.Name == "OBJEKTI 1 · KATI 1"); Assert.Equal("OBJEKTI 1", s.Live.Towers!.Single(t => t.Name == "OBJEKTI 3").Like);
        Assert.False(s.DeleteTower("OBJEKTI 1").Ok);
        int before = s.Live.Elements.Count; Assert.True(s.DeleteTower("OBJEKTI 3").Ok); Assert.DoesNotContain(s.Live.Elements, e => e.Id.EndsWith("@t1")); Assert.True(s.Live.Elements.Count < before);
        Assert.True(s.DeleteTower("KULLA B").Ok); Assert.DoesNotContain(s.Live.Levels, l => l.Tower == "KULLA B");
        s.Undo(); s.Undo(); Assert.Equal(before, s.Live.Elements.Count);
    }

    [Fact]
    public void Heqja_e_ndryshimit_të_ndarjes_i_heq_të_gjitha_kullat()
    {
        var s = Three(false); s.Do(PlanTowers.Rename("KULLA B", "KULLA VERI")); var t = s.Levels(); t.SetHeight(t.Rows.First(r => r.Name == "KULLA C · KATI 1"), 3500); Assert.True(s.Do(t.ToOp()!).Ok);
        Assert.Equal(4, s.File.Ops.Count); s.Remove(0);
        Assert.Empty(s.File.Ops); Assert.Null(s.Live.Towers); Assert.Equal(s.Source.Elements.Count, s.Live.Elements.Count);
    }

    [Fact]
    public void Vendi_i_parë_i_kopjes_bie_te_kolonat_e_nëntokës_pa_prekur_kullat()
    {
        var s = Two(); var v = PlanTowers.Spot(s.Live, "KULLA A");
        Assert.True(v.Len > 5000);
        var r = s.Do(PlanTowers.Copy(s, "KULLA A", "KULLA C", v, 0, true)); Assert.True(r.Ok, r.Error);
        Assert.Equal(new P2(5000, 0), PlanTowers.Snap(s.Live, "KULLA A", new P2(4800, 150)));          // kapet te kolona 5 m djathtas
        Assert.Equal(new P2(2450, 0), PlanTowers.Snap(s.Live, "KULLA A", new P2(2460, 10)));
    }

    [Fact]
    public void Planet_tregojnë_kullat_dhe_çdo_element_kalon()
    {
        var s = Two(); Assert.True(s.Do(PlanTowers.Copy(s, "KULLA A", "KULLA C", PlanTowers.Spot(s.Live, "KULLA A"), 0, true)).Ok);
        var b = PlanSession.Build(Demo.TwoBuildings(), s.File, Urim.Default, new ManualFile());
        // edhe trau i nëntokës nën murin e kullës së re: stafa të dendura pa boshllëk. Kolonat e kullës së re mbi murin rrethues dalin të kuqe derisa të zgjaten deri te radieri.
        static bool OnWall(CheckLine l) => l.Name.StartsWith("Kolona nis mbi murin"); Assert.DoesNotContain(b.Checks, c => c.Status != Status.Ok && !c.Lines.Any(l => !l.Ok && OnWall(l))); Assert.DoesNotContain(b.Checks, c => c.Lines.Any(l => !l.Ok && !OnWall(l)));
        var sheets = Pipeline.PlanSheets(b.P, Urim.Default, new List<string>());
        // kati i përbashkët: gjurma dhe emri i secilës kullë; fleta e kullës: vendndodhja dhe titulli me kullat që e kanë atë plan
        var low = sheets.Single(x => x.Title.Contains("PERDHE")).Content.Items;
        Assert.Equal(3, low.OfType<PLine>().Count(l => l.Layer == Layers.PlanTower && l.Closed));
        foreach (var n in new[] { "KULLA A", "KULLA B", "KULLA C" }) Assert.Contains(low.OfType<Text>(), t => t.Layer == Layers.PlanTower && t.S == n);
        var up = sheets.Single(x => x.Title.Contains("KULLA A, KULLA C · KATI 1 ÷ KATI 3"));
        Assert.Contains(up.Content.Items.OfType<Text>(), t => t.S == "VENDNDODHJA E KULLAVE");
        Assert.DoesNotContain(up.Content.Items, i => i.Layer == Layers.PlanTower);
        Assert.Equal(6, sheets.Count);
    }

    [Fact]
    public void Kullat_punojnë_edhe_me_hapa_nga_Claude()
    {
        var s = New(); (bool Ok, string Text) Run(string js) => PlanScript.Run(s, (System.Text.Json.Nodes.JsonArray)System.Text.Json.Nodes.JsonNode.Parse(js)!, null);
        var a = Run("[{\"do\":\"towers\"},{\"do\":\"tower_add\",\"from\":\"KULLA A\",\"type\":\"tip\",\"dx\":1500,\"dy\":500,\"angle\":90},{\"do\":\"levels\",\"tower\":\"KULLA B\",\"above\":5}]");
        Assert.True(a.Ok, a.Text); Assert.Equal(3, s.Live.Towers!.Count); Assert.Equal(5, s.Live.Levels.Count(l => l.Tower == "KULLA B")); Assert.Equal(5, s.Live.Levels.Count(l => l.Tower == "KULLA A"));
        Assert.Contains("KULLA C (tip i KULLA A", PlanScript.List(s, "KULLA A").Text);
        var b = Run("[{\"do\":\"tower_link\",\"name\":\"KULLA C\",\"type\":\"variant\"},{\"do\":\"tower_move\",\"name\":\"KULLA C\",\"dx\":-1500}]");
        Assert.False(b.Ok); Assert.Contains("bie mbi", b.Text); Assert.NotEmpty(s.Live.Towers!.Single(t => t.Name == "KULLA C").Like);   // asnjë hap nuk mbetet
    }

    [Fact]
    public void Tabela_e_kateve_numëron_vetëm_kullën_e_zgjedhur()
    {
        var s = Three(); var t = s.Levels(); Assert.Equal(new[] { "KULLA A", "KULLA B" }, t.Towers);
        t.Tower = "KULLA B"; Assert.Equal((3, 1), (t.Above, t.Below)); t.SetCount(4, 1); Assert.Equal(4, t.Above);
        t.Tower = "KULLA A"; Assert.Equal(5, t.Above); Assert.Null(t.Error);
        Assert.True(s.Do(t.ToOp()!).Ok);
        // kati i hapur i kullës tip është ai i origjinalit
        Assert.Equal("KULLA A", s.Home(s.Live.Levels.First(l => l.Tower == "KULLA C")).Tower);
        Assert.Equal("C30", s.Home("C30@t1")); Assert.Equal("C30", s.Home("C30"));
    }

    [Fact]
    public void Nëntoka_merr_kolonat_dhe_hapjet_e_kullës_së_re()
    {
        var s = Three(); var p = s.Live;
        // çdo kolonë e C-së ka poshtë kolonë ose mur në nëntokë
        var low = p.Elements.Where(e => e.Cat is Cat.Column or Cat.Wall && e.P1.Z < -2000).ToList();
        foreach (var c in p.Of(Cat.Column).Where(e => e.Id.EndsWith("@t1") && e.P1.Z == 0))
            Assert.Contains(low, e => e.Cat == Cat.Column ? (e.P1.XY - c.P1.XY).Len < 600 : Geo.DistToSeg(c.P1.XY, e.P1.XY, e.P2.XY) < 300);
        Assert.DoesNotContain(s.Log, l => l.Contains("u kalua"));
    }

    [Fact]
    public void Planet_ndahen_sipas_kullave_me_kornizën_e_vet_dhe_armimi_i_tipit_është_i_njëjtë()
    {
        var p = Demo.Towers(); var log = new List<string>(); var r = Urim.Default;
        var sh = Pipeline.PlanSheets(p, r, log);
        Assert.Contains(sh, x => x.Title.Contains("KULLA A, KULLA C · KATI 1") && !x.Title.Contains("KULLA B"));   // tipi: një fletë, me të dy emrat
        Assert.Contains(sh, x => x.Title.Contains("KULLA B"));
        Assert.DoesNotContain(sh, x => x.Title.Contains("KULLA C") && !x.Title.Contains("KULLA A"));
        Assert.True(sh.First(x => x.Title.Contains("KULLA B")).Format.W <= sh[0].Format.W);
        Pipeline.Detail(p, r, log); var ck = Pipeline.Check(p, r, log);
        // trarët e tipit kanë të njëjtin hekur; kolona varet edhe nga nëntoka ku mbështetet (këtu kulla është e rrotulluar 90° mbi një tjetër)
        int same = 0;
        foreach (var c in p.Elements.Where(e => e.Id.EndsWith("@t1") && e.Cat == Cat.Beam))
        {
            var o = p.Elements.Single(e => e.Id == c.Id[..^3]); Assert.Equal(o.Rebar.Sum(b => b.Count), c.Rebar.Sum(b => b.Count)); same++;
        }
        Assert.All(p.Of(Cat.Column).Where(e => e.Id.EndsWith("@t1")), c => Assert.NotEmpty(c.Rebar));
        Assert.True(same >= 30, $"{same}");
        // nuk ka trarë që kalojnë nga një kullë te tjetra
        Assert.All(Vk.Core.Analysis.Beams.Lines(p).Where(l => l.Z > 1000), l => Assert.Single(l.Spans.Select(x => p.TowerOf(x.El)?.Name).Distinct()));
        Assert.DoesNotContain(ck, c => c.Status == Status.NoRebar && c.Cat is Cat.Column or Cat.Wall && c.Status == Status.NoRebar);
    }
}
