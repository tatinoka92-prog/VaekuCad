using System.Text.RegularExpressions;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>
/// Themelet e veçuara, të përbashkëta, ekscentrikë me tra balancues, shiritat nën mure dhe trarët lidhës (demo Footings:
/// 5 kate, σlej = 200 kN/m², aksi A në kufirin e pronës): njohja, presioni i tokës (EC7 Aneksi D), përkulja (EC2 9.8.2.1),
/// prerja, shpimi (EC2 6.4.4(2)), fitilat, trarët lidhës (EC8-1 5.8.2, EC8-5 5.4.1.2), fletët K-TH dhe plani K-SP.
/// </summary>
public class FootingTests(ITestOutputHelper output)
{
    static readonly Urim R = Urim.Default;
    static readonly Lazy<VkProject> P = new(() => Demo.Footings());
    static readonly Lazy<(List<FootingDesign> Pads, List<FootingDesign> Strips)> D = new(() => Footings.Run(P.Value, R));

    static FootingDesign Pad(string kind, int cols, double lu, double lv) =>
        D.Value.Pads.Single(x => x.Kind == kind && x.Columns.Count == cols && Math.Abs(x.Lu - lu) < 1 && Math.Abs(x.Lv - lv) < 1);

    static List<string> Texts(Sheet s) =>
        s.Build(new ProjectInfo { Object = "PROVË", Engineer = "Ing.", Date = "12.2026" }).Items.OfType<Text>().Select(t => t.S).ToList();

    [Fact]
    public void Footings_strips_and_ties_are_recognized_and_rafts_stay_rafts()
    {
        var p = P.Value;
        _ = D.Value;
        Assert.Equal(14, p.Elements.Count(Footings.IsPad));
        Assert.Equal(2, p.Elements.Count(Footings.IsStrip));
        Assert.Equal(21, p.Elements.Count(Footings.IsTie));
        Assert.All(p.Elements.Where(e => Footings.IsPad(e) || Footings.IsStrip(e)), e => Assert.Equal(SlabKind.Footing, PlanSheet.KindOf(e)));
        Assert.Equal(7, D.Value.Pads.Count);
        Assert.Single(D.Value.Strips);
        Assert.Equal(14, D.Value.Pads.Sum(x => x.Same));
        // markat shkruhen te elementet
        Assert.All(p.Elements.Where(Footings.IsPad), e => Assert.Matches(@"^TH\d+$", e.Mark));
        Assert.All(p.Elements.Where(Footings.IsStrip), e => Assert.Equal("TS1", e.Mark));

        // radieri me kolona mbetet radier, trarët mbi të nuk bëhen lidhës
        var raft = Demo.Raft();
        PileDesign.Normalize(raft);
        Assert.DoesNotContain(raft.Elements, e => Footings.IsPad(e) || Footings.IsStrip(e) || Footings.IsTie(e));
    }

    [Fact]
    public void Soil_pressure_uses_sls_load_self_weight_and_backfill()
    {
        foreach (var fd in D.Value.Pads.Concat(D.Value.Strips))
        {
            output.WriteLine($"{fd.Mark} {fd.Kind} ×{fd.Same} {fd.Lu:0}x{fd.Lv:0}x{fd.H:0} N={fd.NEd:0} σ={fd.SigmaSls:0} V={fd.VRatio:0.00} P={fd.PunchRatio:0.00}");
            Assert.True(fd.SigmaSls <= R.SoilAllow, $"{fd.Mark}: σ = {fd.SigmaSls:0}");
            Assert.False(fd.Fail, $"{fd.Mark}: {string.Join("; ", fd.Warnings)}");
        }
        // TH i brendshëm 2.8×2.8×0.8, kolona 60x60, N = 1650 kN, dheu 1.35 m mbi themel
        var fdi = Pad("i veçuar", 1, 2800, 2800);
        double a = 2.8 * 2.8, g = 25 * a * 0.8 + 18 * (a - 0.36) * 1.35;
        Assert.Equal(1650, fdi.NEd, 0);
        Assert.Equal(g, fdi.G, 0);
        Assert.Equal((1650 / 1.4 + g) / a, fdi.SigmaSls, 0);
        Assert.Equal(1650 / a, fdi.SigmaEd, 0);
    }

    [Fact]
    public void Bending_is_taken_at_015c_inside_the_column_face()
    {
        var fd = Pad("i veçuar", 1, 2800, 2800);
        double s = fd.SigmaEd, b = 2.8, c = 0.6, l = (2.8 - c) / 2 + 0.15 * c;
        // presioni mbi konsolin minus pjesa e kolonës (e shpërndarë në gjerësinë e saj) ndërmjet faqes dhe prerjes
        double m = s * b * l * l / 2 - fd.NEd / c * Math.Pow(0.15 * c, 2) / 2;
        Assert.Equal(m, fd.Mu, 0);
        Assert.Equal(m, fd.Mv, 0);
        // As ≥ max(M/z·fyd, As,min) dhe shufrat Ø/s brenda 10–20 cm
        Assert.InRange(fd.SU, R.FootMinSpacing, R.FootMaxSpacing);
        double prov = Urim.Area(fd.DiaU) * 1000 / fd.SU;
        Assert.True(prov >= Eurocode.AsMinFlexure(1000, fd.Du, R.Fck, R.Fyk) - 1);
        // U me këmbët lart deri afër faqes së sipërme
        var u = fd.Bars.Single(x => x.Name == "poshtë u");
        Assert.Equal("U", u.Shape);
        Assert.True(fd.Leg >= fd.H - 2 * fd.Cover - 2 * fd.DiaU - 10 && fd.Leg <= fd.H - 2 * fd.Cover);
        Assert.Null(fd.Bars.FirstOrDefault(x => x.Name.StartsWith("sipër")));      // pa tërheqje sipër, h < 1.0 m
    }

    [Fact]
    public void Eccentric_footing_with_strap_beam_gets_uniform_pressure_and_the_tie_takes_N_e()
    {
        var fd = Pad("ekscentrik", 1, 2200, 2200);
        Assert.Equal("v", fd.Strap);
        Assert.Equal(850, fd.StrapE, 0);
        Assert.Equal(5500, fd.StrapL, 0);
        double rr = fd.NEd * 5500 / (5500 - 850);
        Assert.Equal(rr, fd.R, 0);
        Assert.Equal(rr / (2.2 * 2.2), fd.SigmaEd, 0);
        // trau balancues (aksi 2, A–B, 40x80): sipër te kolona ≥ N·e/(z·fyd), dhe jo nën ρmin (minimumi nuk mblidhet me nevojën)
        var tie = P.Value.Elements.Single(e => Footings.IsTie(e) && e.P1.XY.X == 5000 && e.P1.XY.Y == 0 && e.P2.XY.Y == 5500);
        double d = 800 - P.Value.Info.CoverBeam - 18;
        double asM = fd.NEd * 0.85 * 1e6 / (0.9 * d * R.Fyd);
        Assert.InRange(tie.Req!.AsTop[0], Math.Max(asM, R.TieRhoMin * 400 * d) - 1, 1.15 * asM);
        Assert.True(tie.Req.AsTop[1] < tie.Req.AsTop[0] && tie.Req.AsTop[2] < tie.Req.AsTop[1]);
        Assert.True(tie.Req.AsShear > 0);
        // shpimi te kolona në skaj: perimetri i prerë nga skaji, β = 1.4
        Assert.InRange(fd.PunchRatio, 0.05, 1.0);
    }

    [Fact]
    public void Combined_footing_and_wall_strip()
    {
        var fd = Pad("i përbashkët", 2, 5600, 2200);
        Assert.Equal(2, fd.Columns.Count);
        Assert.Equal(fd.NCol.Sum(), fd.NEd, 0);
        Assert.True(fd.Mu > 0 && fd.Mv > 0);

        var s = D.Value.Strips.Single();
        Assert.Equal(2, s.Ids.Count);
        Assert.Equal(250, s.WallT);
        Assert.Equal(210, s.NEd, 0);
        double l = (1200 - 250) / 2.0 + 0.15 * 250;
        Assert.Equal(s.SigmaEd * l * l / 2 / 1e6, s.Mv, 1);
        double trans = Urim.Area(s.DiaV) * 1000 / s.SV * 1.2;
        Assert.True(s.LongN * Urim.Area(s.LongDia) >= R.StripLongRatio * trans - 1);
        Assert.Equal(10400, s.Length, 0);
    }

    [Fact]
    public void Tie_beams_get_ec8_minimum_and_tie_force_and_keep_midas_separate()
    {
        var p = P.Value;
        _ = D.Value;
        foreach (var t in p.Elements.Where(Footings.IsTie))
        {
            double d = t.H - p.Info.CoverFoundation - 18;
            Assert.StartsWith("lidhës", t.Req!.Source);
            Assert.All(t.Req.AsBot, a => Assert.True(a >= R.TieRhoMin * t.B * d - 1));
            Assert.All(t.Req.AsTop, a => Assert.True(a >= R.TieRhoMin * t.B * d - 1));
            Assert.True(t.Req.NEd > 0);
        }
        // N = 0.4·α·S·NEd (toka C): trau B–C në aksin 2 lidh kolonat 1650 dhe 825 kN
        var t2 = p.Elements.Single(e => Footings.IsTie(e) && e.P1.XY.X == 5000 && e.P2.XY.X == 5000 && e.P1.XY.Y == 5500);
        Assert.Equal(0.4 * 0.25 * 1.15 * (1650 + 825) / 2, t2.Req!.NEd, 0);
        // idempotent: një thirrje e dytë nuk i mbledh kërkesat
        var before = p.Elements.Where(Footings.IsTie).Select(e => e.Req!.AsTop[0]).ToList();
        Footings.Run(p, R);
        Assert.Equal(before, p.Elements.Where(Footings.IsTie).Select(e => e.Req!.AsTop[0]).ToList());

        // MIDAS: kërkesa më e madhe mbetet
        var q = Demo.Footings();
        var tm = q.Elements.First(e => e.Cat == Cat.Beam);
        tm.Req = new Requirement { AsTop = new[] { 3000.0, 3000, 3000 }, AsBot = new[] { 100.0, 100, 100 }, Source = "midas" };
        Footings.Run(q, R);
        Assert.Equal(3000, tm.Req!.AsTop[1]);
        Assert.True(tm.Req.AsBot[1] > 100);
        Assert.Equal("midas", tm.MidasReq!.Source);
        Assert.Equal("lidhës + MIDAS", tm.Req.Source);
    }

    [Fact]
    public void Thin_heavily_loaded_footing_fails_punching_and_starter_anchorage()
    {
        var p = new VkProject();
        p.Levels.Add(new Level { Name = "THEMELI", Elev = -1500 });
        p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 });
        p.Elements.Add(new Element
        {
            Id = "F", Cat = Cat.Foundation, Type = "THEMEL", B = 400,
            Outline = new() { new P3(-1800, -1800, -1500), new P3(1800, -1800, -1500), new P3(1800, 1800, -1500), new P3(-1800, 1800, -1500) },
        });
        p.Elements.Add(new Element
        {
            Id = "C", Cat = Cat.Column, B = 400, H = 400, P1 = new P3(0, 0, -1500), P2 = new P3(0, 0, 0),
            Req = new Requirement { NEd = 3000, Source = "test" },
        });
        var (pads, _) = Footings.Run(p, R);
        var fd = Assert.Single(pads);
        Assert.True(fd.PunchRatio > 1, $"shpimi {fd.PunchRatio:0.00}");
        Assert.True(fd.StarterAvail < fd.StarterLb);
        Assert.True(fd.Fail);
        Assert.Contains(fd.Warnings, w => w.Contains("Shpimi"));
    }

    [Fact]
    public void Sheets_plan_and_checks()
    {
        var p = Demo.Footings();
        var log = new List<string>();
        var sheets = Pipeline.SlabSheets(p, R, log).Where(s => s.Title.Contains("THEMEL")).ToList();
        foreach (var s in sheets) output.WriteLine($"{s.Code} {s.Format.Name} {s.Title}");
        Assert.InRange(sheets.Count, 1, 5);
        Assert.All(sheets, s => Assert.Equal(Formats.A2H, s.Format));
        var texts = sheets.SelectMany(Texts).ToList();
        for (int i = 1; i <= 7; i++) Assert.Contains(texts, t => t.StartsWith($"THEMELI TH{i}") && t.Contains("ARMIMI POSHTË"));
        Assert.Contains(texts, t => t.StartsWith("PRERJA TIP TS1"));
        Assert.Contains("TABELA E THEMELEVE TË VEÇUARA", texts);
        Assert.Contains("TABELA E THEMELEVE SHIRIT", texts);

        // plani K-SP i themelit: një romb për çdo themel/shirit
        var plans = PlanSheet.All(p, R, () => "K-SP-01", new List<string>());
        var pt = Texts(plans.First(s => s.Title.Contains("-1.50")));
        Assert.Equal(16, pt.Count(t => Regex.IsMatch(t, @"^T[HS]\d+$")));

        // kontrolli: një rresht për çdo themel, të gjithë kalojnë
        var checks = Checker.Run(p, R).Where(c => c.Cat == Cat.Foundation).ToList();
        Assert.Equal(16, checks.Count);
        Assert.All(checks, c => Assert.Equal(Status.Ok, c.Status));
    }
}
