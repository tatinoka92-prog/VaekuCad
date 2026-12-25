using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>"Kontrolli gjatë vizatimit": rreshtat dalin para klikimit, me gjeometrinë e elementit nën maus.</summary>
public class DrawChecksTests
{
    const double Tol = 100;
    static PlanEditor Open(PlanTool tool, int floor = 1)
    {
        var s = new PlanSession(Demo.Plans(), new PlanFile(), null, Urim.Default); var e = new PlanEditor(s, s.Floors()[floor].Levels[0]) { SnapOn = false, TrackOn = false, StepOn = false, Ortho = false, Polar = false }; e.SetTool(tool); return e;
    }
    static (List<DrawCheck> Checks, List<DrawLink> Links, string Sum) Two(PlanEditor e, double x1, double y1, double x2, double y2) { if (e.Points.Count > 0) e.Key("Escape"); e.Click(new P2(x1, y1), Tol); e.Move(new P2(x2, y2), Tol); return e.Drawing(); }
    static DrawCheck C(IEnumerable<DrawCheck> all, string starts) => Assert.Single(all, c => c.Name.StartsWith(starts));

    [Fact]
    public void Pa_asgje_nen_maus_nuk_ka_rreshta() { var d = Open(PlanTool.Beam).Drawing(); Assert.Empty(d.Checks); Assert.Empty(d.Links); Assert.Equal("", d.Sum); }

    [Fact]
    public void Trau_mbahet_edhe_te_traret_qe_kryqezon()
    {
        // aksi C nga aksi 1 te 5 (21.50 m): hapësira më e madhe mes trarëve që e presin është 5.50 m
        var d = Two(Open(PlanTool.Beam), 5000, 13500, 21500, 13500); var h = C(d.Checks, "Lartësia");
        Assert.Contains("5.50 m / 12", h.Name); Assert.Equal("50", h.Value); Assert.True(h.Ok); Assert.True(C(d.Checks, "Skajet").Ok); Assert.Contains("16.50 m", d.Sum); Assert.Contains(d.Links, l => l.Text.StartsWith("Kryqëzohet me"));
    }

    [Fact]
    public void Trau_i_ulet_nuk_mjafton()
    {
        var e = Open(PlanTool.Beam); e.BeamH = 300; var h = C(Two(e, 16000, 13500, 21500, 13500).Checks, "Lartësia"); Assert.False(h.Ok); Assert.Contains("46", h.Limit);
    }

    [Fact]
    public void Trau_me_nje_skaj_te_lire_eshte_konsol()
    {
        var d = Two(Open(PlanTool.Beam), 10500, 15500, 10500, 20500); var h = C(d.Checks, "Konsoli"); Assert.False(h.Ok); Assert.Contains("84", h.Limit); Assert.Contains(d.Links, l => l.Text.StartsWith("Skaji i lirë")); Assert.DoesNotContain(d.Checks, c => c.Name.StartsWith("Lartësia"));
    }

    [Fact]
    public void Muri_i_shkurter_eshte_kolone_dhe_jo_mur()
    {
        var e = Open(PlanTool.Wall); Assert.True(C(Two(e, 0, 0, 0, 5500).Checks, "Gjatësia / trashësia").Ok);
        var s = C(Two(e, -9000, 0, -9000, 700).Checks, "Gjatësia / trashësia"); Assert.False(s.Ok); Assert.Equal("2.8", s.Value);
    }

    [Theory]
    [InlineData(400, 400, true)]
    [InlineData(300, 1500, false)]
    public void Kolona_me_raport_mbi_4_eshte_mur(double b, double h, bool ok)
    {
        var e = Open(PlanTool.Column); e.ColB = b; e.ColH = h; e.Move(new P2(5000, 13500), Tol); var d = e.Drawing(); Assert.Equal(ok, C(d.Checks, "Raporti").Ok); Assert.Contains(d.Links, l => l.Text.StartsWith("Kapen këtu: T-3"));
    }

    [Fact]
    public void Soleta_numeron_skajet_mbi_trare()
    {
        var e = Open(PlanTool.Slab); e.SlabForm = SlabForm.Rect; Assert.Equal("4 nga 4", C(Two(e, 5000, 10000, 10500, 15500).Checks, "Skajet").Value); Assert.Equal("1 nga 4", C(Two(e, 0, 15500, 5000, 20500).Checks, "Skajet").Value);
        e.Key("Escape"); e.SlabForm = SlabForm.Cantilever; e.Move(new P2(13000, 15600), 600); Assert.StartsWith("Ballkon", e.Drawing().Sum);
    }

    [Fact]
    public void Hapja_qe_pret_nje_tra_e_thote()
    {
        var e = Open(PlanTool.Hole); Assert.All(Two(e, 6000, 11000, 7500, 12000).Checks, c => Assert.True(c.Ok, c.Name)); var cut = C(Two(e, 4500, 11000, 7500, 12000).Checks, "Nuk pret trarë"); Assert.False(cut.Ok); Assert.Equal("T-3", cut.Value);
    }

    [Fact]
    public void Dera_te_fundi_i_murit_nuk_ka_cope_nga_ajo_ane()
    {
        var e = Open(PlanTool.Opening); e.Move(new P2(26500, 9000), Tol); var d = e.Drawing(); Assert.StartsWith("Derë 90×210", d.Sum); Assert.True(C(d.Checks, "Copa majtas / trashësia").Ok); Assert.Contains("nis te faqja", C(d.Checks, "Copa djathtas").Value); Assert.Equal("4 kate", C(d.Checks, "Njëra mbi").Value);
    }

    [Fact]
    public void Kafazi_tregon_pusin_dhe_kabinen()
    {
        var e = Open(PlanTool.Line); e.LineForm = LineForm.Rect; e.Into = LineTo.Wall; var d = Two(e, -9000, 0, -6800, 2400); Assert.Equal("195×215", C(d.Checks, "Brenda mureve").Value); Assert.True(C(d.Checks, "Kabina").Ok); Assert.False(C(Two(e, -9000, 0, -7500, 1800).Checks, "Kabina").Ok);
    }

    [Fact]
    public void Enter_e_vendos_ate_qe_shihet()
    {
        var e = Open(PlanTool.Beam); Assert.False(e.CanPlace); int n = e.Lv.Els.Count; Two(e, 5000, 13500, 10500, 13500); Assert.True(e.CanPlace); e.Place(); Assert.True(e.Lv.Els.Count > n);
    }
}
