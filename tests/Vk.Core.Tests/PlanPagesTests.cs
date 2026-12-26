using System.Text.Json;
using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Fleta e planit të strukturave me dorë: shkalla, formati, prerja e pamjes, vendi i planit dhe i legjendës, plani i vetëm.</summary>
public class PlanPagesTests
{
    static readonly VkProject P = Demo.Plans(); static readonly Urim R = Urim.Default.For(P.Info); static readonly List<PlanSheet.Floor> F = PlanSheet.Floors(P, R);
    static List<Sheet> Sheets(PlanNotes? n, List<string>? log = null, VkProject? p = null) => Pipeline.PlanSheets(p ?? P, R, log ?? new(), 1, n is null ? null : new SheetOptions { Plan = n });
    static PlanNotes With(Action<PlanPage> f, PlanSheet.Floor? own = null) { var n = new PlanNotes(); if (own is not null) n.SplitPage(own, true); n.EditPage(own ?? F[0], f); return n; }
    static string Dump(Sheet s) => s.Format.Name + "\n" + string.Join("\n", s.Content.Items.Select(x => x.ToString()));
    static Box Paper(SheetPlan x) { var e = x.View.Extents; return new Box(e.MinX + x.At.X, e.MinY + x.At.Y, e.MaxX + x.At.X, e.MaxY + x.At.Y); }

    [Fact]
    public void Pa_zgjedhje_fletët_janë_si_më_parë()
    {
        var a = Sheets(null); Assert.Equal(a.Select(Dump), Sheets(new PlanNotes()).Select(Dump)); Assert.All(a, s => Assert.All(s.Plans, x => Assert.Equal(100, x.Sc)));
        Assert.Equal(F.Count, a.Sum(s => s.Plans.Count)); var n = With(g => g.Scale = 50); n.AutoPage(F[0]); Assert.True(n.Empty); Assert.Equal(a.Select(Dump), Sheets(n).Select(Dump));
    }

    [Theory]
    [InlineData(50)]
    [InlineData(75)]
    [InlineData(150)]
    public void Shkalla_vlen_për_të_gjitha_planet_dhe_plani_nxë(int sc)
    {
        var l = Sheets(With(g => g.Scale = sc)); Assert.Equal(F.Count, l.Sum(s => s.Plans.Count));
        Assert.All(l, s => Assert.All(s.Plans, x => { Assert.Equal(sc, x.Sc); var b = Paper(x); Assert.True(b.MinX > 0 && b.MinY > 0 && b.MaxX < s.Format.W && b.MaxY < s.Format.H, $"{s.Code} {b}"); }));
        Assert.All(l, s => Assert.Contains(s.Content.Items.OfType<Text>(), t => t.S.Contains($"1:{sc}")));
        // katet bien njëri mbi tjetrin: i njëjti vend në çdo fletë me një plan
        var one = l.Where(s => s.Plans.Count == 1).GroupBy(s => s.Format.Name).ToList(); Assert.All(one, g => Assert.All(g, s => Assert.InRange((s.Plans[0].At - g.First().Plans[0].At).Len, 0, 0.01)));
    }

    [Fact]
    public void Kati_me_fletën_e_vet_nuk_prek_të_tjerat()
    {
        var n = With(g => g.Scale = 50, F[2]); var l = Sheets(n); Assert.Equal(50, l.SelectMany(s => s.Plans).Single(x => x.Floor.Label == F[2].Label).Sc); Assert.All(l.SelectMany(s => s.Plans).Where(x => x.Floor.Label != F[2].Label), x => Assert.Equal(100, x.Sc));
        Assert.True(n.OwnPage(F[2])); Assert.False(n.OwnPage(F[1])); n.SharePage(F, F[2]); Assert.False(n.OwnPage(F[2])); Assert.Equal(50, n.PageOf(F[1]).Sc); n.SplitPage(F[1], true); n.SplitPage(F[1], false); Assert.False(n.OwnPage(F[1]));
    }

    [Fact]
    public void Prerja_lë_vetëm_pjesën_e_zgjedhur_me_akset_e_saj()
    {
        var w = new Box(-1500, -1500, 12500, 8500); var l = Sheets(With(g => { g.Window = w; g.Scale = 50; })); Assert.NotEmpty(l);
        foreach (var x in l.SelectMany(s => s.Plans))
        {
            Assert.Equal(w, x.Window); var paper = new Box(w.MinX / 50, w.MinY / 50, w.MaxX / 50, w.MaxY / 50);
            // jashtë kutisë mbeten vetëm akset, zinxhiri i tyre dhe titulli
            var e = x.View.Extents; Assert.True(e.MinX > paper.MinX - 40 && e.MaxX < paper.MaxX + 40 && e.MinY > paper.MinY - 40 && e.MaxY < paper.MaxY + 60, $"{x.Floor.Label}: {e} · {paper}");
            foreach (var h in x.View.Items.OfType<Hatch>().Where(h => h.Layer != "VK-PLAN-MASKE"))      { /* maska = rrethi i aksit */ var b = Geo.BoundsOf(h.Boundary); Assert.True(b.MinX > paper.MinX - 0.1 && b.MaxX < paper.MaxX + 0.1 && b.MinY > paper.MinY - 0.1 && b.MaxY < paper.MaxY + 0.1); }
        }
        Assert.All(l, s => Assert.True(s.Format.W < Formats.A0.W)); Assert.Contains(l[0].Plans[0].View.Items.OfType<Dim>(), d => d.Note?.Contains("|prerja|") == true);
        // pa vijën rreth saj
        int Lines(bool frame) => Sheets(With(g => { g.Window = w; g.NoFrame = !frame; }))[0].Plans[0].View.Items.Count; Assert.True(Lines(true) > Lines(false));
    }

    [Fact]
    public void Prerja_shumë_e_vogël_nuk_merret()
    {
        var g = new PlanPage { Crop = new double[] { 0, 0, 500, 9000 } }; Assert.Null(g.Window); g.Crop = new[] { 0, 0, double.NaN, 9000 }; Assert.Null(g.Window); g.Crop = new double[] { 9000, 8000, 0, 0 }; Assert.Equal(new Box(0, 0, 9000, 8000), g.Window); Assert.False(g.Auto);
    }

    [Fact]
    public void Formati_me_dorë_dhe_paralajmërimi_kur_nuk_nxë()
    {
        Assert.All(Sheets(With(g => g.Format = "A0")), s => Assert.Equal(Formats.A0.Name, s.Format.Name)); var bad = Sheets(With(g => { g.Format = "A3"; g.Scale = 50; })); Assert.All(bad, s => Assert.Contains(s.Warnings, w => w.Contains("nuk nxë"))); Assert.Equal(F.Count, bad.Sum(s => s.Plans.Count));
    }

    [Fact]
    public void Legjenda_çelësi_dhe_plani_i_vetëm()
    {
        var on = Sheets(null); Assert.Contains(on[0].Parts, x => x.Name == SheetPart.Legend); Assert.Contains(on[0].Parts, x => x.Name == SheetPart.Key); var off = Sheets(With(g => { g.NoLegend = true; g.NoKey = true; })); Assert.All(off, s => Assert.Empty(s.Parts));
        Assert.All(Sheets(With(g => { g.One = true; g.Format = "A0"; })), s => Assert.Single(s.Plans)); Assert.Equal(F.Count, Sheets(With(g => g.One = true)).Count);
    }

    [Fact]
    public void Plani_dhe_legjenda_zhvendosen_në_letër()
    {
        var a = Sheets(With(g => g.One = true)); var b = Sheets(With(g => { g.One = true; g.Dx = 12; g.Dy = -7; g.Legend = new double[] { -20, 5 }; }));
        Assert.Equal(a.Count, b.Count); Assert.Equal(new P2(12, -7).X, (b[0].Plans[0].At - a[0].Plans[0].At).X, 3); Assert.Equal(-7, (b[0].Plans[0].At - a[0].Plans[0].At).Y, 3);
        Box Lg(Sheet s) => s.Parts.First(x => x.Name == SheetPart.Legend).Box; Assert.Equal(-20, Lg(b[0]).MinX - Lg(a[0]).MinX, 3); Assert.Equal(5, Lg(b[0]).MinY - Lg(a[0]).MinY, 3);
    }

    [Fact]
    public void Zgjedhjet_ruhen_kopjohen_dhe_ndjekin_emrin_e_katit()
    {
        var n = With(g => { g.Scale = 50; g.Format = "A1"; g.Window = new Box(0, 0, 9000, 8000); g.NoKey = true; }, F[2]); n.EditPage(F[0], g => g.Scale = 75); var again = JsonSerializer.Deserialize<PlanNotes>(JsonSerializer.Serialize(n, VkJson.Options), VkJson.Options)!;
        Assert.Equal(n.PageOf(F[2]).Text(), again.PageOf(F[2]).Text()); Assert.Equal(75, again.PageOf(F[0]).Sc); var c = n.Clone(); c.EditPage(F[2], g => g.Crop![0] = -5000); Assert.Equal(0, n.PageOf(F[2]).Crop![0]);
        string old = F[2].Levels[0].Name; n.RenameLevels(new Dictionary<string, string> { [old] = "KATI I RI" }); Assert.True(n.Pages.ContainsKey("KATI I RI")); Assert.False(n.Pages.ContainsKey(old));
    }

    [Fact]
    public void Fleta_në_ekran_ka_planin_e_katit_dhe_pjesën_tjetër_veç()
    {
        var n = With(g => { g.Scale = 50; g.Window = new Box(-1500, -1500, 12500, 8500); }); var sheets = Sheets(n);
        foreach (var fl in F)
        {
            var x = PlanPaper.Of(sheets, fl.Levels[0], P.Info); Assert.NotNull(x); Assert.Equal(fl.Label, x!.Plan.Floor.Label); int all = x.Sheet.Build(P.Info).Items.Count, own = x.Plan.To - x.Plan.From; Assert.Equal(all - own, x.Ground.Count);
            Assert.True(x.View.MinX > x.Page.MinX && x.View.MaxX < x.Page.MaxX && x.View.MinY > x.Page.MinY && x.View.MaxY < x.Page.MaxY); var lg = x.Parts.First(p => p.Name == SheetPart.Legend); Assert.Equal(SheetPart.Legend, x.PartAt(lg.Box.Center)); Assert.Null(x.PartAt(x.View.Center));
        }
        Assert.Null(PlanPaper.Of(sheets, new Level { Name = "nuk ka", Elev = 99999 }, P.Info));
    }

    [Fact]
    public void Komanda_sheet_ndryshon_fletën()
    {
        var s = new PlanSession(P, new PlanFile(), new PlanNotes(), Urim.Default); string lv = F[1].Levels[0].Name; static JsonArray J(string x) => (JsonArray)JsonNode.Parse(x)!;
        var (ok, text) = PlanScript.Run(s, J("[{\"do\":\"sheet\",\"scale\":50,\"format\":\"a1\",\"crop\":[0,0,900,800]}]"), lv); Assert.True(ok, text); var fl = s.Floors().First(f => f.Levels.Any(l => l.Name == lv)); var g = s.Notes.PageOf(fl); Assert.Equal((50, "A1", new Box(0, 0, 9000, 8000)), (g.Sc, g.Format, g.Window!.Value)); Assert.False(s.Notes.OwnPage(fl));
        (ok, text) = PlanScript.Run(s, J("[{\"do\":\"sheet\",\"own\":true,\"scale\":0,\"crop\":null,\"legend\":false}]"), lv); Assert.True(ok, text); g = s.Notes.PageOf(fl); Assert.True(s.Notes.OwnPage(fl)); Assert.Equal((0, true, (Box?)null), (g.Sc, g.NoLegend, g.Window));
        (ok, _) = PlanScript.Run(s, J("[{\"do\":\"sheet\",\"scale\":5}]"), lv); Assert.False(ok); (ok, _) = PlanScript.Run(s, J("[{\"do\":\"sheet\",\"format\":\"B2\"}]"), lv); Assert.False(ok); (ok, _) = PlanScript.Run(s, J("[{\"do\":\"sheet\",\"crop\":[0,0,50,50]}]"), lv); Assert.False(ok);
        (ok, _) = PlanScript.Run(s, J("[{\"do\":\"sheet\",\"auto\":true}]"), lv); Assert.True(ok); Assert.False(s.Notes.OwnPage(fl)); Assert.Equal(50, s.Notes.PageOf(fl).Sc);
    }
}
