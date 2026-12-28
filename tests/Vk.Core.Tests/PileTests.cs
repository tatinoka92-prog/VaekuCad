using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>
/// Pilotat dhe kokat mbi pilota (demo Piles: 7 kate, 15 koka me 1/2/3/4/6 pilota Ø60/Ø80, majat në −18.00):
/// njohja nga Revit/MIDAS, armimi i pilotës (EC2 9.8.5, EN 1536, EC8-1 5.8.4), modeli shtyllë–tërheqëse i kokave dhe fletët K-TH.
/// </summary>
public class PileTests(ITestOutputHelper output)
{
    static readonly Urim R = Urim.Default;
    static readonly Lazy<VkProject> P = new(() => Demo.Piles());
    static readonly Lazy<(List<PileDesign> Piles, List<CapDesign> Caps)> D = new(() => PileDesign.Run(P.Value, R));
    static readonly Lazy<List<Sheet>> Sheets = new(() => Pipeline.SlabSheets(P.Value, R, new List<string>())
        .Where(s => s.Title.Contains("PILOT")).ToList());

    static List<string> Texts(Sheet s) =>
        s.Build(new ProjectInfo { Object = "PROVË", Engineer = "Ing.", Date = "12.2026" }).Items.OfType<Text>().Select(t => t.S).ToList();

    [Fact]
    public void Revit_piles_and_midas_columns_below_the_lowest_level_become_piles_under_their_caps()
    {
        var p = P.Value;
        var piles = p.Elements.Where(PileDesign.IsPile).ToList();
        Assert.Equal(42, piles.Count);
        Assert.All(piles, e =>
        {
            Assert.Equal(Cat.Foundation, e.Cat);
            Assert.True(e.P2.Z > e.P1.Z, "P1 = maja, P2 = koka");
            Assert.True(e.B is 600 or 800);
        });
        Assert.Equal(15, p.Elements.Count(PileDesign.IsCap));
        // kolonat e ndërtesës mbeten kolona
        Assert.DoesNotContain(p.Elements.Where(e => e.Cat == Cat.Column), e => e.Type.Contains("PILOT"));

        // MIDAS: kolonë pa emër krejt nën nivelin më të ulët → pilotë; radieri i madh mbi të mbetet radier
        var m = new VkProject();
        m.Levels.Add(new Level { Name = "THEMELI", Elev = -1500 });
        m.Levels.Add(new Level { Name = "PERDHE", Elev = 0 });
        m.Elements.Add(new Element { Id = "M1", Cat = Cat.Column, B = 800, H = 800, P1 = new P3(0, 0, -2500), P2 = new P3(0, 0, -20000) });
        m.Elements.Add(new Element { Id = "M2", Cat = Cat.Column, B = 500, H = 500, P1 = new P3(0, 0, -1500), P2 = new P3(0, 0, 0) });
        m.Elements.Add(new Element
        {
            Id = "F", Cat = Cat.Foundation, Type = "Radier 100", B = 1000,
            Outline = new() { new P3(-15000, -15000, -1500), new P3(15000, -15000, -1500), new P3(15000, 15000, -1500), new P3(-15000, 15000, -1500) },
        });
        PileDesign.Normalize(m);
        var pile = m.Elements.Single(e => e.Id == "M1");
        Assert.True(PileDesign.IsPile(pile));
        Assert.Equal(-20000, pile.P1.Z);
        Assert.Equal(Cat.Column, m.Elements.Single(e => e.Id == "M2").Cat);
        Assert.False(PileDesign.IsCap(m.Elements.Single(e => e.Id == "F")));
        Assert.Equal(SlabKind.Raft, PlanSheet.KindOf(m.Elements.Single(e => e.Id == "F")));
    }

    [Fact]
    public void Minimum_pile_steel_follows_table_9_6N()
    {
        Assert.Equal(0.005 * Math.PI * 600 * 600 / 4, PileDesign.AsMinPile(600), 1);    // Ac ≤ 0.5 m²
        Assert.Equal(2500, PileDesign.AsMinPile(1000), 1);                              // 0.5 < Ac ≤ 1.0 m²
        Assert.Equal(0.0025 * Math.PI * 1200 * 1200 / 4, PileDesign.AsMinPile(1200), 1); // Ac > 1.0 m²
        Assert.Equal(330, PileDesign.DesignDiameter(350), 1);                            // D < 400: D − 20
        Assert.Equal(570, PileDesign.DesignDiameter(600), 1);                            // 400…1000: 0.95·D
        Assert.Equal(950, PileDesign.DesignDiameter(1000), 1);
        Assert.Equal(1150, PileDesign.DesignDiameter(1200), 1);
    }

    [Fact]
    public void Pile_cages_have_six_or_more_bars_spirals_dense_at_the_head_and_equal_pieces_within_12_m()
    {
        var (piles, _) = D.Value;
        Assert.Equal(5, piles.Count);
        foreach (var pd in piles)
        {
            output.WriteLine($"{pd.Mark}: Ø{pd.D} L{pd.L} {pd.NHead}/{pd.NLow}Ø{pd.Dia} sp Ø{pd.DSp}/{pd.SCr}/{pd.S} copa {pd.Pieces.Count} l0 {pd.Lap} NEd {pd.NEd:0} NRd {pd.NRd:0}");
            Assert.False(pd.Fail, string.Join("; ", pd.Warnings));
            Assert.True(pd.NHead >= R.PileMinBars && pd.Dia >= 16);
            Assert.True(pd.NHead * Urim.Area(pd.Dia) >= pd.AsMin - 1);
            double clear = Math.PI * pd.DBars / pd.NHead - pd.Dia;
            Assert.InRange(clear, R.PileClearMin - 1, R.PileClearMax + 1);
            // spiralja: Ø ≥ φ/4 dhe ≥ 8; hapi kritik ≤ min(8φ, 175), jashtë ≤ 250
            Assert.True(pd.DSp >= Math.Max(8, pd.Dia / 4));
            Assert.True(pd.SCr <= Math.Min(8 * pd.Dia, 175) && pd.S <= R.PileSpiralMax && pd.SCr < pd.S);
            Assert.Equal(Math.Min(pd.L, Num.Up(2 * pd.D, 50)), pd.LCr);
            // kafazi: copat e barabarta ≤ 12 m, mbivendosja ≥ l0 e rregullit, deri te maja dhe lbd në kokë
            Assert.All(pd.Pieces, q => Assert.True(q.BarLength <= R.StockLength));
            Assert.Single(pd.Pieces.Select(q => Math.Round(q.Len)).Distinct());
            Assert.True(pd.Lap >= R.Lap(pd.Dia) - 1);
            Assert.Equal(pd.ZTip + pd.Cover, pd.Pieces[^1].Bot, 0);
            Assert.Equal(pd.CapBottom + pd.Anchor, pd.Pieces[0].Top, 0);
            Assert.True(pd.NEd > 0 && pd.NEd <= pd.NRd);
        }
        // Ø80 nën kokën me 1 pilotë: As,min = 25 cm² → 14Ø16, spiralja Ø10
        var big = piles.Single(x => x.D == 800);
        Assert.Equal(14, big.NHead);
        Assert.Equal(10, big.DSp);
        Assert.Equal(2, big.Same);
    }

    [Fact]
    public void Column_that_goes_into_tension_in_an_earthquake_pulls_its_piles()
    {
        var p = Demo.Piles(); var r = Urim.Default.Copy().For(p.Info); var (_, caps) = PileDesign.Run(p, r); Assert.All(caps, c => Assert.Equal(0, c.Pull));
        // kolona mbi kokën e parë: NEd,min = −2000 kN; pesha e kokës zbritet, pjesa tjetër ndahet mes pilotave
        var cap = p.Elements.First(e => e.Id == caps[0].Ids[0]); var poly = cap.Outline.Select(q => q.XY).ToList(); double top = cap.Outline.Max(q => q.Z);
        var cols = p.Of(Cat.Column).Where(c => !PileDesign.IsPile(c) && Geo.Inside(poly, c.P1.XY) && Math.Abs(c.P1.Z - top) < 100).ToList(); Assert.Single(cols); cols[0].Req!.Forces = null; cols[0].Req!.NEdMin = -2000;
        var log = new List<string>(); var (piles, again) = PileDesign.Run(p, r, log); var hit = Assert.Single(again, c => c.Pull > 0); int n = hit.PileIds.Count / hit.Ids.Count; double w = 25 * Math.Abs(Geo.Area(poly)) / 1e6 * cap.B / 1000;
        Assert.Equal((2000 - w) / n, hit.Pull, 1); Assert.Contains(log, l => l.Contains("del në tërheqje nga tërmeti"));
        var pulled = piles.Where(x => x.NEdMin < 0).ToList(); Assert.NotEmpty(pulled); Assert.All(pulled, x => Assert.True(x.AsLow >= hit.Pull * 1000 / r.Fyd - 1));
    }

    [Fact]
    public void Caps_carry_the_column_load_by_struts_and_ties_over_the_pile_lines()
    {
        var (_, caps) = D.Value;
        foreach (var c in caps)
            output.WriteLine($"{c.Mark} ×{c.Same} {c.Layout} h{c.H} θ{c.ThetaMin:0.0} V{c.VRatio:0.00} N{c.NodeRatio:0.00} " +
                             string.Join(" ", c.Bands.Select(b => $"{b.Kind}:{b.N}Ø{b.Dia}/{b.S}")));
        Assert.Equal(5, caps.Count);
        Assert.Equal(15, caps.Sum(c => c.Same));
        Assert.All(caps, c => Assert.False(c.Fail, $"{c.Mark}: {string.Join("; ", c.Warnings)}"));
        // reaksionet: ΣR ≥ N e kolonës + pesha e kokës ×1.35
        foreach (var c in caps)
        {
            double g = 1.35 * 25 * Math.Abs(Geo.Area(c.Outline)) / 1e6 * c.H / 1000;
            Assert.True(c.NCol > 0);
            Assert.True(c.R.Sum() >= c.NCol + g - 1, $"{c.Mark}: ΣR {c.R.Sum():0} < {c.NCol + g:0}");
        }
        var six = caps.Single(c => c.Piles.Count == 6);
        Assert.Equal(2, six.Bands.Count(b => b.Kind == "u"));
        Assert.Equal(3, six.Bands.Count(b => b.Kind == "v"));
        var four = caps.Single(c => c.Piles.Count == 4);
        Assert.Equal(2, four.Same);
        Assert.Equal(4, four.Bands.Count);
        Assert.True(four.ThetaMin >= 45);
        // 3 pilota: tri breza anësore të njëjta; kokat e rrotulluara 180° janë i njëjti tip
        var three = caps.Single(c => c.Piles.Count == 3);
        Assert.Equal(6, three.Same);
        Assert.Equal(3, three.Bands.Count(b => b.Kind == "anë"));
        Assert.Single(three.Bands.Select(b => (b.N, b.Dia, b.S)).Distinct());
        var two = caps.Single(c => c.Piles.Count == 2);
        Assert.Equal(4, two.Same);
        Assert.Single(two.Bands);
        Assert.Contains(two.Checks, t => t.Contains("20 % e brezit"));   // drejtimi tërthor pa përkulje: hekur shpërndarës (EC2 9.3.1.1(2))
        var one = caps.Single(c => c.Piles.Count == 1);
        Assert.Empty(one.Bands);
        // brezat: Ø nga lista, hapi ≥ max(2.5Ø, 75), ≥ 3 shufra, të paktën T/fyd
        foreach (var b in caps.SelectMany(c => c.Bands))
        {
            Assert.Contains((int)b.Dia, R.CapDia);
            Assert.True(b.N >= 3 && b.S >= Math.Max(75, 2.5 * b.Dia) - 1);
            Assert.True(b.N * Urim.Area(b.Dia) >= b.T * 1000 / R.Fyd - 1);
        }
        // pilotat marrin markat dhe kokat në element
        Assert.All(P.Value.Elements.Where(PileDesign.IsCap), e => Assert.StartsWith("KK", e.Mark));
        Assert.All(P.Value.Elements.Where(PileDesign.IsPile), e => Assert.StartsWith("PL", e.Mark));
    }

    [Fact]
    public void Checker_reports_piles_and_caps_as_designed_not_missing_rebar()
    {
        var res = Checker.Run(P.Value, R).Where(c => c.Cat == Cat.Foundation).ToList();
        Assert.Equal(10, res.Count);                                        // 5 tipe pilotash + 5 tipe kokash
        Assert.All(res, c => Assert.Equal(Status.Ok, c.Status));
        Assert.Contains(res, c => c.Mark == "PL1" && c.Section.StartsWith("pilotë Ø80"));
    }

    [Fact]
    public void Sheets_show_piles_on_vertical_and_caps_on_horizontal_sheets()
    {
        var sh = Sheets.Value;
        foreach (var s in sh) output.WriteLine($"{s.Code} {s.Format.Name} {s.Title}");
        Assert.Contains(sh, s => s.Title.StartsWith("PILOTA"));
        Assert.Contains(sh, s => s.Title.StartsWith("KOKA"));
        // pilota është element vertikal (fletë vertikale, si kolona); kokat janë horizontale si themeli
        Assert.All(sh, s => Assert.Contains(s.Format, s.Title.StartsWith("PILOTA") ? new[] { Formats.A3V, Formats.A2 } : new[] { Formats.A2H, Formats.A1 }));
        Assert.Equal(2, sh.Count(s => s.Title.StartsWith("PILOTA")));      // 5 tipe në 2 fletë A2
        Assert.Equal(5, sh.Where(s => s.Title.StartsWith("PILOTA")).SelectMany(Texts).Count(t => t.StartsWith("PILOTA PL") && !t.Contains("ARMIMI")));
        Assert.Equal(5, sh.Where(s => s.Title.StartsWith("KOKA")).SelectMany(Texts).Count(t => t.StartsWith("KOKA KK") && !t.Contains("MBI PILOTA")));
        var all = sh.SelectMany(Texts).ToList();
        Assert.Contains("TABELA E PILOTAVE", all);
        Assert.Contains("KONTROLLI I KOKAVE", all);
        Assert.Contains(all, t => t.StartsWith("PRERJA 1-1"));
        Assert.Contains(all, t => t.StartsWith("PRERJA a-a"));
        // kokat i referojnë fletët e pilotave për gjatësoret
        var pileCodes = sh.Where(s => s.Title.StartsWith("PILOTA")).Select(s => s.Code).ToList();
        Assert.Contains(all, t => t.StartsWith("gjatësoret e PL") && pileCodes.Any(c => t.EndsWith(c)));
        foreach (var s in sh) PitTests.NoOverlaps(s, output);
    }

    [Fact]
    public void Lowest_plan_shows_piles_dashed_with_their_marks_and_caps_with_diamonds()
    {
        var plans = Pipeline.PlanSheets(P.Value, R, new List<string>());
        var t = Texts(plans[0]);
        Assert.Contains(t, x => x.StartsWith("PL"));
        Assert.Contains(t, x => x == "KK1");
        Assert.Contains(t, x => x.StartsWith("Pilotë nën kokë"));
        Assert.DoesNotContain(Texts(plans[^1]), x => x.StartsWith("PL") && x.Length <= 4);
    }
}
