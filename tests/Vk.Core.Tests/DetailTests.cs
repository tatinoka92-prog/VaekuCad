using System.Text.Json;
using Vk.Core;
using Vk.Core.Details;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Biblioteka e detajeve konstruktive (Urimi): çdo detaj vizatohet, merr përmasat nga projekti dhe hyn në çdo fletë.</summary>
public class DetailTests
{
    static VkProject Project(string demo)
    {
        var p = demo switch { "walls" => Demo.Walls(), "raft" => Demo.Raft(), "piles" => Demo.Piles(), "stairs" => Demo.StairTypes(), _ => Demo.Build(4) }; Pipeline.Detail(p, new Urim(), new List<string>()); return p;
    }
    static List<Sheet> Pages(VkProject p, SheetOptions o) => Pipeline.DetailSheets(p, new Urim(), new(), 1, o);
    static List<Sheet> Beams(VkProject p, SheetOptions o) => Pipeline.BeamSheets(p, new Urim(), new(), opt: o);
    static string Look(Sheet s) => $"{s.Format.Name}|{s.Scales}|{s.Key}|" + string.Join("\n", s.Content.Items);
    static List<(string N, Box B)> Placed(Sheet s) => s.Content.BlockBoxes().Where(x => x.Key.StartsWith(PlacedDetail.Block)).Select(x => (x.Key, x.Value)).ToList();
    static void Clean(Sheet s)
    {
        var l = s.Content.BlockBoxes().ToList(); var a = s.Format.Area; foreach (var (n, b) in Placed(s)) { Assert.True(b.MinX >= a.MinX - 0.1 && b.MaxX <= a.MaxX + 0.1 && b.MinY >= a.MinY - 0.1 && b.MaxY <= a.MaxY + 0.1, $"{s.Code}: {n} del jashtë"); foreach (var x in l) Assert.False(x.Key != n && x.Value.Overlaps(b, -0.5), $"{s.Code}: {n} mbi {x.Key}"); }
    }

    [Fact]
    public void Cdo_detaj_vizatohet_ne_cdo_shkalle_me_cdo_permase()
    {
        Assert.True(DetailCatalog.All.Count >= 79); Assert.Equal(DetailCatalog.All.Count, DetailCatalog.All.Select(e => e.Id).Distinct().Count()); Assert.Equal(DetailCatalog.All.Count, DetailCatalog.All.Select(e => e.Name).Distinct().Count()); Assert.All(DetailCatalog.Cats, c => Assert.Contains(DetailCatalog.All, e => e.Cat == c));
        Parallel.ForEach(DetailCatalog.All, e =>
        {
            Assert.False(string.IsNullOrWhiteSpace(e.About)); Assert.Contains(e.Scale, e.Scales);
            foreach (var over in new[] { null, e.Inputs.ToDictionary(i => i.Key, i => i.Min), e.Inputs.ToDictionary(i => i.Key, i => i.Max) }) foreach (int sc in e.Scales)
            {
                var d = e.Build(new DetailValues(e, null, over), sc); var x = d.Extents; Assert.True(double.IsFinite(x.W) && double.IsFinite(x.H) && x.W > 10 && x.H > 5, $"{e.Id} 1:{sc} {x.W} x {x.H}");
                var t = d.Items.OfType<Text>().Select(q => { var b = Box.Empty; q.Extend(ref b); return (q.S, B: b); }).ToList();
                for (int i = 0; i < t.Count; i++) for (int j = i + 1; j < t.Count; j++) Assert.False(t[i].B.Overlaps(t[j].B, -0.3), $"{e.Id} 1:{sc}: '{t[i].S}' mbi '{t[j].S}'");
            }
        });
    }

    [Fact]
    public void Kerkimi_gjen_pa_e_me_dy_pika()
    {
        Assert.Contains(DetailCatalog.Search("nyje kolone"), e => e.Id is "T-01" or "T-02"); Assert.Contains(DetailCatalog.Search("waterstop"), e => e.Id == "W-01"); Assert.Contains(DetailCatalog.Search("koke"), e => e.Cat == DetailCatalog.Piles); Assert.Contains(DetailCatalog.Search("ujëndalës"), e => e.Id == "W-01");
        Assert.All(DetailCatalog.Search("", DetailCatalog.Walls), e => Assert.Equal(DetailCatalog.Walls, e.Cat)); Assert.Empty(DetailCatalog.Search("xyzq")); Assert.Equal(DetailCatalog.All.Count, DetailCatalog.Search("").Count());
    }

    [Fact]
    public void Permasat_vijne_nga_elementi_i_projektit()
    {
        var p = Project("demo"); var r = new Urim().For(p.Info); var src = DetailSources.For(p, r, new SheetOptions()); var t = src.Items("tra").First(i => i.Mark == "T1"); Assert.NotNull(t); var v = src.Values("tra", "T1")!; Assert.Equal(500, v["bh"]); Assert.True(v["bk"] <= v["bm"]); Assert.Equal(0, v["bk"] % 5);
        var k = src.Values("kolonë", src.Items("kolonë")[0].Mark)!; Assert.Equal(600, k["cb"]); Assert.True(k["cn"] >= 3); Assert.Null(src.Values("kolonë", "K99"));
        // çdo vlerë i përket një fushe që ekziston te ndonjë detaj
        var known = DetailCatalog.All.SelectMany(e => e.Inputs).Select(i => i.Key).ToHashSet();
        foreach (var d in new[] { "demo", "walls", "raft", "piles", "stairs" })
        {
            var q = Project(d); var s = DetailSources.For(q, r, new SheetOptions()); foreach (var kind in DetailSources.Kinds) foreach (var i in s.Items(kind.Kind).Take(3)) foreach (var x in s.Values(kind.Kind, i.Mark)!) { Assert.Contains(x.Key, known); Assert.True(double.IsFinite(x.Value) && x.Value > 0, $"{d} {i.Mark} {x.Key}={x.Value}"); }
        }
        Assert.NotEmpty(DetailSources.For(Project("piles"), r, new SheetOptions()).Items("pilotë")); Assert.NotEmpty(DetailSources.For(Project("stairs"), r, new SheetOptions()).Items("shkallë")); Assert.NotEmpty(DetailSources.For(Project("walls"), r, new SheetOptions()).Items("bazament"));
    }

    [Fact]
    public void Kur_ndryshon_elementi_ndryshon_edhe_detaji()
    {
        var p = Project("demo"); var o = new SheetOptions(); var pg = o.NewPage(); var d = o.AddDetail("T-01", pg.Id)!; d.From = new() { ["tra"] = "T1" }; string T() => string.Join("|", Pages(p, o)[0].Content.Items.OfType<Dim>().Select(x => x.Value)); Assert.Contains("50", T().Split('|'));
        foreach (var e in p.Of(Cat.Beam)) e.H = 700; Pipeline.Detail(p, new Urim(), new()); Assert.Contains("70", T().Split('|'));
        // vlera me dorë fiton mbi projektin; "" = përmasat e vetë detajit
        d.Values = new() { ["bh"] = 550 }; Assert.Contains("55", T().Split('|')); d.Values = null; d.From["tra"] = ""; Assert.Contains("60", T().Split('|'));
    }

    [Theory]
    [InlineData("demo")]
    [InlineData("piles")]
    [InlineData("walls")]
    public void Fletet_gati_dalin_pa_mbivendosje(string demo)
    {
        var p = Project(demo); var o = new SheetOptions(); foreach (var s in DetailSheet.Ready) { var pg = DetailSheet.Add(s, p, o); Assert.True(o.Details.Count(d => d.Sheet == pg.Id) >= 4, s.Id); }
        var l = Pages(p, o); Assert.True(l.Count >= DetailSheet.Ready.Count); Assert.Equal(o.Details.Count, l.Sum(s => Placed(s).Count)); Assert.All(l, Clean); Assert.All(l, s => Assert.Empty(s.Warnings)); Assert.Equal(l.Select((_, i) => $"K-D-{i + 1:00}"), l.Select(s => s.Code));
        // numrat ndjekin radhën e leximit
        foreach (var s in l) Assert.Equal(Enumerable.Range(1, Placed(s).Count).Select(i => $"{i}"), o.DetailsIn(s).Select(d => s.Content.Items.OfType<Text>().First(t => t.Blk == d.Name && t.Layer == Layers.Bar && t.Bold).S));
        // dhe në çdo format të kërkuar nuk humbet asnjë
        foreach (var f in new[] { "A3", "A2" }) { o.SetFit("K-D", f); var q = Pages(p, o); Assert.Equal(o.Details.Count, q.Sum(s => Placed(s).Count)); Assert.All(q, Clean); }
    }

    [Fact]
    public void Faqja_rreshtohet_vete_derisa_levizet_me_maus()
    {
        var p = Project("demo"); var o = new SheetOptions(); var pg = o.NewPage("NYJET"); foreach (var x in new[] { "T-01", "T-02", "D-01", "S-02" }) o.AddDetail(x, pg.Id); var s = Pages(p, o).Single(); Assert.True(o.AutoPage(s)); Clean(s);
        // lëshimi para detajit të dytë: hyn në radhë aty
        var before = Placed(s); var second = o.DetailsIn(s)[1]; var b = s.Content.BlockBoxes()[second.Name]; var add = o.AddDetail("M-01", s, new P2(b.MinX + 2, b.MaxY - 2))!; Assert.Null(add.X); Assert.Equal(o.Details.IndexOf(second) - 1, o.Details.IndexOf(add)); Assert.All(Pages(p, o), Clean);
        // lëvizja: të tjerat mbeten ku janë
        s = Pages(p, o)[0]; var was = Placed(s).ToDictionary(x => x.N, x => x.B); var snap = o.Snapshot(s); var one = o.DetailsIn(s)[0]; o.MoveBuilt(s, one.Name, 7, -3); Assert.False(o.AutoPage(s)); Assert.Empty(o.Moves); Assert.True(o.HasEdits(s));
        var now = Placed(Pages(p, o)[0]).ToDictionary(x => x.N, x => x.B); foreach (var (n, w) in was) { Assert.Equal(w.MinX + (n == one.Name ? 7 : 0), now[n].MinX, 0.11); Assert.Equal(w.MaxY + (n == one.Name ? -3 : 0), now[n].MaxY, 0.11); }
        o.Restore(snap); Assert.True(o.AutoPage(s)); Assert.Equal(was.Keys.Order(), Placed(Pages(p, o)[0]).Select(x => x.N).Order());
        o.MoveBuilt(Pages(p, o)[0], one.Name, 5, 0); s = Pages(p, o)[0]; Assert.True(o.ClearMoves(s)); Assert.True(o.AutoPage(s)); Assert.False(o.ClearMoves(s));
        // fshirja dhe Ctrl+Z
        s = Pages(p, o)[0]; snap = o.Snapshot(s); int c = o.Details.Count; o.HideBuilt(s, one.Name); Assert.Equal(c - 1, o.Details.Count); Assert.Empty(o.Hidden); o.Restore(snap); Assert.Equal(c, o.Details.Count);
    }

    [Fact]
    public void Vazhdimi_behet_faqe_me_vete_kur_levizet()
    {
        var p = Project("demo"); var o = new SheetOptions(); var pg = o.NewPage(); pg.Format = "A3"; foreach (var x in new[] { "T-01", "T-02", "T-03", "T-05", "S-02", "M-06" }) o.AddDetail(x, pg.Id); var l = Pages(p, o); Assert.True(l.Count >= 2); Assert.All(l, s => Assert.Equal("A3", s.Format.Name)); Assert.Equal("D1 (2)", l[1].Key);
        var d = o.DetailsIn(l[1]); o.MoveBuilt(l[1], d[0].Name, 4, 0); Assert.Equal(2, o.Pages.Count); Assert.Equal("D2", o.Pages[1].Id); Assert.All(d, x => Assert.Equal("D2", x.Sheet)); var q = Pages(p, o); Assert.Equal(l.Count, q.Count); Assert.Equal(6, q.Sum(s => Placed(s).Count)); Assert.True(o.DropPage("D2")); Assert.Equal(6 - d.Count, o.Details.Count);
    }

    [Fact]
    public void Detaji_hyn_te_fleta_e_traut_dhe_rri_aty()
    {
        var p = Project("demo"); var o = new SheetOptions(); var l = Beams(p, o); var bare = l.Select(Look).ToList(); var h = l[0]; var d = o.AddDetail("T-01", h, null)!; Assert.Equal("K-B", d.Kind); Assert.Equal(h.Key, d.Sheet); var n = Beams(p, o); Assert.Equal(bare.Skip(1), n.Skip(1).Select(Look)); Clean(n[0]); Assert.Contains("1:20", n[0].Scales); Assert.Contains(n[0].Content.Items.OfType<Text>(), t => t.S == "D1" && t.Blk == d.Name);
        // pa e caktuar vendi, merret përmasa e traut të fletës
        Assert.Equal(h.Owners[0], DetailSheet.From(d, DetailCatalog.Find("T-01")!, DetailSources.For(p, new Urim().For(p.Info), o), h.Owners)["tra"]);
        // vendi me maus, pastaj fshirja
        var b = n[0].Content.BlockBoxes()[d.Name]; o.MoveBuilt(n[0], d.Name, 12, -4); Assert.Empty(o.Moves); var m = Beams(p, o)[0].Content.BlockBoxes()[d.Name]; Assert.Equal(b.MinX + 12, m.MinX, 0.11); Assert.Equal(b.MinY - 4, m.MinY, 0.11);
        // te "Optimizo fletët" shkon me traun e vet
        foreach (var f in new[] { "A3", "A2", "A1" }) { o.SetFit("K-B", f); var q = Beams(p, o).Where(s => Placed(s).Count > 0).ToList(); Assert.Single(q); Assert.Contains(d.Atoms![0], SheetOptions.Atoms("K-B", q[0])); } o.SetFit("K-B", null);
        o.HideBuilt(Beams(p, o)[0], d.Name); Assert.Empty(o.Details); Assert.Equal(bare, Beams(p, o).Select(Look));
    }

    [Fact]
    public void Pa_detaje_asnje_flete_nuk_ndryshon_dhe_K_D_nuk_ekziston()
    {
        var p = Project("demo"); Assert.False(SheetKinds.Details.In(p, new SheetOptions())); Assert.Empty(Pages(p, new SheetOptions())); var o = new SheetOptions(); o.AddDetail("T-01", o.NewPage().Id); Assert.True(SheetKinds.Details.In(p, o)); Assert.Equal(Beams(p, new SheetOptions()).Select(Look), Beams(p, o).Select(Look)); Assert.Contains(SheetKinds.Details, SheetKinds.Of(Components.Details)); Assert.Equal("detajet", SheetKinds.NameOf("K-D"));
        o.Pages.Clear(); o.Details.Clear(); o.NewPage(); var s = Assert.Single(Pages(p, o)); Assert.Equal("A3", s.Format.Name); Assert.Empty(s.Content.Items);
    }

    [Fact]
    public void Ruhen_te_projekti_bashke_me_detajet_e_mia()
    {
        var p = Project("demo"); var o = new SheetOptions(); var beam = Beams(p, o)[0]; var name = beam.Content.BlockBoxes().Keys.First(k => k.StartsWith("prerja")); var own = OwnDetail.From(beam, new[] { name }, "Prerja ime", "1:20")!; string dir = Path.Combine(Path.GetTempPath(), "vk_detaje_" + Guid.NewGuid().ToString("N"));
        try { own.Save(dir); Assert.Equal("VE-1", own.Id); File.WriteAllText(Path.Combine(dir, "VE-7.json"), "{ prishur"); var back = Assert.Single(OwnDetail.Load(dir)); Assert.Equal("Prerja ime", back.Entry.Name); o.Own[back.Id] = back; OwnDetail.Delete(dir, "VE-1"); Assert.Empty(OwnDetail.Load(dir)); } finally { Directory.Delete(dir, true); }
        var pg = o.NewPage("TË MIAT"); o.AddDetail("VE-1", pg.Id); var d = o.AddDetail("S-01", pg.Id)!; d.Title = "Skaji im"; d.Scale = 20; d.NoLabels = true; d.Values = new() { ["sh"] = 250 }; o.AddDetail("T-02", beam, new P2(200, 200)); Assert.Null(o.AddDetail("nuk-ka", pg.Id));
        var q = JsonSerializer.Deserialize<SheetOptions>(JsonSerializer.Serialize(o, VkJson.Options), VkJson.Options)!; Assert.Equal(Pages(p, o).Select(Look), Pages(p, q).Select(Look)); Assert.Equal(Beams(p, o).Select(Look), Beams(p, q).Select(Look));
        var s = Pages(p, q)[0]; Assert.Contains(s.Content.Items.OfType<Text>(), t => t.S == "Skaji im"); Assert.Contains(s.Content.Items.OfType<Text>(), t => t.S == "Prerja ime"); var c = q.Copy(); Assert.Equal(3, c.Details.Count); Assert.Single(c.Own);
        // vizatimi i ruajtur është i njëjti
        var was = beam.Content.Items.Where(i => i.Blk == name).ToList(); var got = q.Own["VE-1"].Entry.Build(new DetailValues(q.Own["VE-1"].Entry)); Assert.Equal(was.Count, got.Items.Count);
    }

    [Fact]
    public void Kodi_i_panjohur_nuk_prish_fleten()
    {
        var p = Project("demo"); var o = new SheetOptions(); var pg = o.NewPage(); o.AddDetail("T-01", pg.Id); o.Details.Add(new PlacedDetail { Id = "d9", Detail = "VE-99", Sheet = pg.Id }); var s = Assert.Single(Pages(p, o)); Assert.Single(Placed(s));
    }
}
