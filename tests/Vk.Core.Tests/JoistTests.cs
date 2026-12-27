using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Soletat me traveta: panelet, brinja si tra T, Poz. 1–6, brezat e plotë, tipet, fleta K-ST, kontrolli dhe redaktori.</summary>
public class JoistTests
{
    readonly ITestOutputHelper _o;
    public JoistTests(ITestOutputHelper o) => _o = o;
    static readonly Urim R = Urim.Default;
    static readonly Urim Pre = new() { JoistPrecast = true };

    [Fact]
    public void One_way_and_cross_joists_are_designed_per_rib()
    {
        var p = Demo.Joists();
        var log = new List<string>();
        var floors = JoistDesign.Run(p, Pre, log);
        foreach (var l in log) _o.WriteLine(l);
        var jf = Assert.Single(floors);
        Assert.Equal(2, jf.Same);                       // KATI 1 ÷ KATI 2 (TIP)
        Assert.Equal(6, jf.Panels.Count);
        Assert.Equal(4, jf.Types.Count);                 // TR1 skaji (pasqyrë), TR2 mesi, TR3/TR4 të kryqëzuara
        foreach (var pn in jf.Panels)
            foreach (var d in pn.Dirs)
                _o.WriteLine($"{pn.Type} {(pn.Cross ? "K" : "N")} W=({d.W.X:0},{d.W.Y:0}) ln={d.Ln:0} {d.EndName(0)}/{d.EndName(1)} M+={d.MSpan:0.0} " +
                             $"M-={d.MSup[0]:0.0}/{d.MSup[1]:0.0} V={d.V.Max():0.0}/{d.VRdc.Min():0.0} {d.BotText} {d.TopText(0)}/{d.TopText(1)} brez {d.Band[0]}/{d.Band[1]} shp {d.DistRibs}");

        // njëdrejtimëshe: brinjët gjatë dritës së shkurtër (X), të vazhduara mbi trarët 2 dhe 3
        var one = jf.Panels.Where(x => !x.Cross).OrderBy(x => x.Box.MinX).ToList();
        Assert.Equal(3, one.Count);
        Assert.All(one, x => Assert.True(Math.Abs(x.Dirs.Single().W.X) > 0.9));
        Assert.Equal(new[] { JoistEnd.Edge, JoistEnd.Cont }, one[0].Dirs[0].Ends);
        Assert.Equal(new[] { JoistEnd.Cont, JoistEnd.Cont }, one[1].Dirs[0].Ends);
        Assert.Equal(one[0].Type, one[2].Type);         // skajet pasqyrë = i njëjti tip
        Assert.NotEqual(one[0].Type, one[1].Type);
        // q_r = pEd·i; M+ e hapësirës së skajit q·l²/11, e mesit /16; sipër te mbështetja e parë e brendshme q·lm²/9
        var e0 = one[0].Dirs[0];
        Assert.InRange(e0.Q, 6.0, 7.0);
        Assert.Equal(e0.Q * Math.Pow(e0.L / 1000, 2) / 11, e0.MSpan, 3);
        Assert.True(e0.MSup[1] > e0.MSpan);
        Assert.True(e0.MSup[0] >= 0.25 * e0.MSpan - 1e-9);   // skaji monolit
        // l = 4.7 / 5.7 m > 4.5 m: një brinjë shpërndarëse
        Assert.All(one, x => Assert.Equal(1, x.Dirs[0].DistRibs));
        // traveta jep 2Ø10 (Poz. 1); s'duhet shtesë kur As,req ≤ 157 mm²
        Assert.All(one, x => Assert.True(x.Dirs[0].AsBotProv >= x.Dirs[0].AsBot - 1));
        // prerja pa stafa: ku VEd > VRd,c, brez i plotë i rrumbullakosur në 25 cm, dhe me b = i kalon
        foreach (var d in jf.Panels.SelectMany(x => x.Dirs))
            for (int k = 0; k < 2; k++)
            {
                if (d.V[k] > d.VRdc[k] + 0.05) Assert.True(d.Band[k] >= 250 && d.Band[k] % 250 == 0, $"brezi {d.Band[k]}");
                Assert.True(d.Band[k] == 0 || d.V[k] <= d.VRdcFull[k] + 0.05);
            }

        // e kryqëzuara: ndarja Marcus (X më e shkurtër merr më shumë), Y kufizohet nga soleta njëdrejtimëshe me brinjë paralele → skaj
        var cr = jf.Panels.Where(x => x.Cross).OrderBy(x => x.Box.MinX).ToList();
        Assert.Equal(3, cr.Count);
        Assert.All(cr, x => Assert.True(x.Dirs[0].Share > x.Dirs[1].Share));
        Assert.All(cr, x => Assert.InRange(x.Dirs[0].Share + x.Dirs[1].Share, 0.999, 1.001));
        Assert.All(cr, x => Assert.Equal(new[] { JoistEnd.Edge, JoistEnd.Edge }, x.Dirs[1].Ends));
        Assert.Equal(new[] { JoistEnd.Cont, JoistEnd.Cont }, cr[1].Dirs[0].Ends);

        // sizmiciteti ag·S ≥ 0.25 g → rrjeta Ø8/20, s ≥ 5 cm; të gjitha kontrollet kalojnë
        Assert.All(jf.Panels, x => Assert.Equal(8, x.MeshDia));
        Assert.All(jf.Panels, x => Assert.False(x.Fail, string.Join("; ", x.Checks.Where(c => !c.Ok).Select(c => c.Name))));

        // hekurat: gjatësi të rrumbullakosura në 5 cm, ≤ 12 m, segmentet mblidhen në L; Poz. 3 te çdo mbështetje
        foreach (var b in jf.Bars) _o.WriteLine($"  {b.Nr,2} {b.Name} {b.Count}Ø{b.Dia} L={b.Length:0} [{b.Text}] {b.Note}");
        Assert.All(jf.Bars, b => Assert.Equal(0, b.Length % 50));
        Assert.All(jf.Bars, b => Assert.True(b.Length <= R.MaxBarLength));
        Assert.All(jf.Bars, b => Assert.Equal(b.Length / 10, b.Text.Split('+').Sum(int.Parse)));
        Assert.Contains(jf.Bars, b => b.Name == "Poz. 3 lidhëse poshtë" && b.Dia == 12);
        Assert.Contains(jf.Bars, b => b.Name == "Poz. 3 lidhëse skaj" && b.Shape == "e përkulur");
        Assert.Contains(jf.Bars, b => b.Name.StartsWith("Poz. 4 sipër vazhd."));
        Assert.Contains(jf.Bars, b => b.Name.StartsWith("Poz. 5 rrjeta") && b.Dia == 8);
        Assert.Contains(jf.Bars, b => b.Name == "Poz. 6 shpërndarëse poshtë" && b.Count == 2 * 3);
        // monkonat mbi mbështetjen e përbashkët numërohen një herë (12 brinjë × 2 mbështetje të brendshme)
        var cont = RibCount(jf, "Poz. 3 lidhëse poshtë");
        _o.WriteLine($"lidhëse poshtë: {cont}");
        Assert.Equal(12 * 2 + 9 * 2, cont);
    }

    static int RibCount(JoistFloor jf, string name) => jf.Bars.Where(b => b.Name == name).Sum(b => b.Count);

    [Fact]
    public void Joist_sheet_checks_and_live_editor()
    {
        var p = Demo.Joists();
        var log = new List<string>();
        var sheets = Pipeline.JoistSheets(p, R, log);
        foreach (var l in log) _o.WriteLine(l);
        var sh = Assert.Single(sheets);
        // këndi i shkrimeve është në radianë: numrat anash skicave të stafave dalin drejt, vertikalisht
        Assert.All(sh.Content.Items.OfType<Text>(), t => Assert.True(Math.Abs(t.Rot) <= 2 * Math.PI, $"{t.S}: {t.Rot}"));
        Assert.Equal(Formats.A1, sh.Format);
        Assert.Equal("K-ST-01", sh.Code);
        Assert.True(sh.Format.W >= sh.Format.H);
        Assert.Contains("TRAVETA", sh.Title);
        var d = sh.Build(new ProjectInfo { Object = "PROVË" });
        var texts = d.Items.OfType<Text>().Select(t => t.S).ToList();
        // si Objekti D K.29
        foreach (var t in new[] { "FRAGMENT SOLETE ME TRAVETA NË NJË DREJTIM", "FRAGMENT SOLETE ME TRAVETA NË DY DREJTIME", "PRERJE E SOLETËS NË HAPËSIRË", "BRINJA SHPËRNDARËSE 20×30", "SPECIFIKIMI I STAFAVE", "PRERJA GJATË BRINJËS – TR2" })
            Assert.Contains(texts, x => x.StartsWith(t));
        Assert.DoesNotContain(texts, t => t.Contains("Poz."));      // numrat e fletës = numrat e tabelës
        Assert.Contains(texts, t => t.StartsWith("PLANI I TIPEVE"));
        Assert.Contains(texts, t => t.StartsWith("TABELA E BRINJËVE"));

        // kontrolli: një rresht për çdo tip, soletat me traveta jo si soletë e plotë
        var checks = Checker.Run(p, R);
        var rows = checks.Where(c => c.Mark.StartsWith("Traveta")).ToList();
        foreach (var c in rows) _o.WriteLine($"{c.Mark} {c.Level} {c.Section} {c.Status} {c.Provided}");
        Assert.Equal(4, rows.Count);
        Assert.All(rows, c => Assert.Equal(Status.Ok, c.Status));
        Assert.DoesNotContain(checks, c => c.Cat == Cat.Slab && c.Mark.StartsWith("ST 30") && c.Status == Status.NoRebar);

        // plani K-SP: klikimi te soleta me traveta hap redaktorin
        var slab = p.Elements.First(e => e.Cat == Cat.Slab && e.Type.Contains("një drejtim"));
        var s = RebarEditor.Open(p, R, "traveta:" + slab.Id)!;
        Assert.NotNull(s);
        var v0 = s.View;
        _o.WriteLine($"{v0.Title} | {v0.Section} | {v0.Where}");
        foreach (var fl in v0.Fields) _o.WriteLine($"  {fl.Key} = {fl.Value} ({fl.Auto})");
        Assert.StartsWith("SOLETA ME TRAVETA", v0.Title);
        Assert.Contains(v0.Fields, x => x.Key == "rrjeta" && x.Auto == "Ø8/20");
        Assert.Contains(v0.Fields, x => x.Key == "stafat" && x.Auto == "Ø8/25");
        Assert.NotNull(v0.Preview);
        // monkona shumë të vogla → nuk kalon; shtesa poshtë 1Ø12 ruhet
        var v1 = s.Update(new Dictionary<string, string> { ["sipër"] = "1Ø10" });
        Assert.Contains(v1.Checks, x => !x.Ok);
        s.Update(new Dictionary<string, string> { ["poshtë"] = "1Ø12" });
        s.Commit();
        Assert.Contains(p.Manual.Edits, m => m.Kind == JoistDesign.Kind);
        var after = JoistDesign.Run(p, R).Single().Panels.Where(x => x.S.Id == slab.Id).ToList();
        Assert.All(after, x => Assert.True(x.Manual));
        Assert.All(after, x => Assert.Equal((1, 12), (x.Dirs[0].NBot, x.Dirs[0].DiaBot)));
        var s2 = RebarEditor.Open(p, R, "traveta:" + slab.Id)!;
        s2.Update(new Dictionary<string, string>());
        s2.Commit();
        Assert.All(JoistDesign.Run(p, R).Single().Panels, x => Assert.False(x.Manual));
    }

    [Fact]
    public void Plans_demo_joists_share_one_sheet_for_identical_floors()
    {
        var p = Demo.Plans();
        var floors = JoistDesign.Run(p, R);
        var jf = Assert.Single(floors);
        _o.WriteLine($"{jf.Name} ×{jf.Same}");
        Assert.Equal("KATI 1 ÷ KATI 3", jf.Name);
        Assert.Equal(3, jf.Same);
        var pn = Assert.Single(jf.Panels);
        Assert.True(pn.Cross);
        var sh = Assert.Single(Pipeline.JoistSheets(p, R, new List<string>()));
        Assert.Equal(Formats.A2H, sh.Format);
        // soleta e plotë nuk e armon panelin me traveta dhe e dërgon te K-ST
        var sd = SlabDesign.Run(p, R);
        Assert.Contains(sd.SelectMany(x => x.Notes), n => n.Contains("K-ST"));
    }

    /// <summary>Traveta me tralicë mbeten si më parë: prerja tip 1:5 me travetën, detajet 2 dhe 3.</summary>
    [Fact]
    public void Precast_joists_keep_their_sheet()
    {
        var sh = Assert.Single(Pipeline.JoistSheets(Demo.Joists(), Pre, new List<string>()));
        var texts = sh.Build(new ProjectInfo { Object = "PROVË" }).Items.OfType<Text>().Select(t => t.S).ToList();
        foreach (var t in new[] { "PRERJA TIP 1-1", "PRERJA GJATË BRINJËS – TR2", "DETAJI 2", "DETAJI 3" }) Assert.Contains(texts, x => x.StartsWith(t));
        Assert.DoesNotContain(texts, t => t.StartsWith("SPECIFIKIMI I STAFAVE"));
    }

    /// <summary>Si Objekti D K.29: 2Ø12 poshtë dhe 2Ø12 sipër për travetë, stafa të mbyllura Ø8/25 (një për bllok në dy drejtime).</summary>
    [Fact]
    public void Cast_in_place_ribs_like_the_reference()
    {
        var jf = JoistDesign.Run(Demo.Joists(), R).Single();
        foreach (var pn in jf.Panels)
            foreach (var d in pn.Dirs)
            {
                Assert.Equal(0, d.NBase);
                Assert.Equal((2, 12), (d.NBot, d.DiaBot));
                Assert.All(d.Top, t => Assert.Equal((2, 12), t));
                Assert.Equal((8, pn.Cross ? pn.I : 250.0), (d.StDia, d.StS));
                // stafat: e para dhe e fundit pranë faqes, hapi nuk e kalon atë të shënuar
                Assert.True(d.StX.Count > 3);
                for (int q = 1; q < d.StX.Count; q++) Assert.InRange(d.StX[q] - d.StX[q - 1], 40, d.StS + 1);
                if (!pn.Cross) { Assert.Equal(50, d.StX[0], 3); Assert.Equal(d.Ln - 50, d.StX[^1], 3); }
                Assert.True(d.AsBotProv >= d.AsBot && d.AsTopProv(0) >= d.AsTop[0] && d.AsTopProv(1) >= d.AsTop[1]);
            }
        Assert.All(jf.Panels, x => Assert.False(x.Fail));
        foreach (var b in jf.Bars) _o.WriteLine($"  {b.Nr,2} {b.Name} {b.Count}Ø{b.Dia} L={b.Length:0} [{b.Text}] {b.Note}");
        Assert.All(jf.Bars, b => Assert.Equal(0, b.Length % 50));
        Assert.All(jf.Bars, b => Assert.True(b.Length <= R.MaxBarLength));
        // e njëjta shufër nga ana tjetër (pasqyra) nuk del dy herë në tabelë
        Assert.Equal(jf.Bars.Count, jf.Bars.Select(b => (b.Name, b.Dia, b.Length, b.Text)).Distinct().Count());
        // stafat e brinjëve: numri i tabelës = numri i stafave në çdo brinjë
        Assert.Equal(jf.Panels.Sum(x => x.Dirs.Sum(d => d.StX.Count * d.Ribs)), jf.Bars.Single(b => b.Note == "stafë e brinjës").Count);
        Assert.All(jf.Bars.Where(b => b.Role == BarRole.Stirrup), b => Assert.Equal("stafe", b.Shape));
        // shpërndarësja Tvl 20×30: 4Ø12 dhe stafat e saj
        Assert.Equal(4 * 3, jf.Bars.Single(b => b.Name == "Poz. 6 shpërndarëse").Count);
        Assert.Contains(jf.Bars, b => b.Note == "stafë e brinjës shpërndarëse");
    }

    /// <summary>Çdo prerje përgjatë brinjës ka hekur sipër dhe poshtë, dhe shufrat mbivendosen ≥ l0.</summary>
    [Fact]
    public void Cast_ribs_have_continuous_bars_with_full_laps()
    {
        var p = Demo.Joists();
        var jf = JoistDesign.Run(p, R).Single();
        var r = R.For(p.Info);
        double lap = r.Lap(12);
        foreach (var pn in jf.Panels)
            foreach (var d in pn.Dirs)
            {
                var bars = JoistDesign.RibBarsNumbered(r, jf, pn, d);
                (double A, double B) X((int, string, int, int, List<P2> Path, int, int) b) => (b.Path.Min(q => q.X), b.Path.Max(q => q.X));
                var bot = bars.Single(b => b.Poz == 2);
                for (int k = 0; k < 2; k++)
                {
                    double beyond = k == 0 ? -bot.Path.Min(q => q.X) : bot.Path.Max(q => q.X) - d.Ln;
                    // te vazhdimi kalon mesin e traut me gjysmën e mbivendosjes; te skaji hyn në tra me këmbë
                    if (d.Ends[k] == JoistEnd.Cont) Assert.True(beyond >= d.T[k] / 2 + lap / 2 - 1); else Assert.Equal(d.T[k] - 30, beyond, 1);
                }
                var top = bars.Where(b => b.Poz == 4).ToList();
                Assert.InRange(top.Count, 1, 2);
                if (top.Count == 1) { Assert.True(top[0].Path.Min(q => q.X) < 0 && top[0].Path.Max(q => q.X) > d.Ln); Assert.Equal(4, top[0].Path.Count); }
                else
                {
                    var a = top.Single(b => b.End == 0); var b1 = top.Single(b => b.End == 1);
                    Assert.True(a.Path.Max(q => q.X) - b1.Path.Min(q => q.X) >= lap - 1);
                }
                Assert.All(bars, b => Assert.True(b.Nr > 0));
            }
    }

    /// <summary>Prerja: ku VEd > VRd,c stafat dendësohen; kur nuk mjafton as Ø8/10, bëhet brez i plotë.</summary>
    [Fact]
    public void Stirrups_get_denser_where_shear_needs_them()
    {
        var jf = JoistDesign.Run(Demo.Joists(), new Urim { SlabQ = 6, JoistStirrupSpacing = 300 }).Single();
        var hot = jf.Panels.SelectMany(x => x.Dirs.Select(d => (x, d))).Where(t => t.d.V.Max() > t.d.VRdc.Max()).ToList();
        Assert.NotEmpty(hot);
        foreach (var (pn, d) in hot)
            for (int k = 0; k < 2; k++)
            {
                _o.WriteLine($"{pn.Type} V={d.V[k]:0.0} Rc={d.VRdc[k]:0.0} Rs={d.VRds[k]:0.0} {d.StText} L={d.StLen[k]:0} brez {d.Band[k]:0}");
                Assert.True(d.V[k] <= d.VRd(k) + 0.1);
                if (d.V[k] <= d.VRdc[k] || d.Band[k] > 0) continue;
                Assert.True(d.StEnd[k] <= 0.75 * d.DTop + 1);
                var near = d.StX.Where(x => k == 0 ? x <= d.StLen[0] + 1 : x >= d.Ln - d.StLen[1] - 1).ToList();
                for (int q = 1; q < near.Count; q++) Assert.True(near[q] - near[q - 1] <= d.StEnd[k] + 1);
                // në fund të zonës betoni vetë e mban prerjen
                Assert.True(d.V[k] - d.Q * d.StLen[k] / 1000 <= d.VRdc[k] + 0.1);
            }
        Assert.All(jf.Panels, x => Assert.DoesNotContain(x.Checks, c => c.Name.StartsWith("Prerja") && !c.Ok));
    }

    /// <summary>Konsol me traveta: gjithë momenti sipër, shufrat e fqinjit vazhdojnë deri në majë, brezi 25 cm në majë.</summary>
    [Fact]
    public void Cantilever_joists_take_the_moment_on_top_and_get_a_tip_band()
    {
        var p = Demo.Joists(tip: true);
        var jf = JoistDesign.Run(p, R).Single();
        var pn = jf.Panels.Single(x => x.Dirs.Any(d => d.Tip >= 0)); var t = pn.Dirs.Single();
        Assert.Equal(1, t.Tip);
        var r = R.For(p.Info);
        double l = t.L / 1000, pt = 1.35 * (R.SlabEdgeG * 0.625 + 25 * 0.25 * 0.25 * 0.5);
        Assert.Equal(1.35 * (pn.G1 + R.SlabG2) + 1.5 * R.SlabQOther, pn.PEd, 3);     // ballkon
        Assert.Equal(t.Q * l * l / 2 + pt * l, t.MSup[0], 2);
        Assert.Equal(0, t.MSpan); Assert.Equal(0, t.Top[1].N);
        var top = Assert.Single(JoistDesign.RibBarsNumbered(r, jf, pn, t).Where(b => b.Poz == 4));
        Assert.Equal(t.Ln - 30, top.Path.Max(q => q.X), 1);
        // paneli pas traut: e njëjta shufër (i njëjti numër), M− te ai tra ≥ ai i konsolit
        var back = jf.Panels.SelectMany(x => x.Dirs.Select(d => (x, d))).Single(q => q.d.NbTip[1] || q.d.NbTip[0]);
        int k = back.d.NbTip[1] ? 1 : 0;
        Assert.True(back.d.MSup[k] >= t.MSup[0] - 0.1);
        Assert.Contains(JoistDesign.RibBarsNumbered(r, jf, back.x, back.d), b => b.Poz == 4 && b.Nr == top.Nr);
        Assert.Contains(jf.Bars, b => b.Name == "Poz. 8 brezi i majës" && b.Count == 6);
        var texts = Pipeline.JoistSheets(p, R, new List<string>()).SelectMany(s => s.Build(p.Info).Items).OfType<Text>().Select(x => x.S).ToList();
        Assert.Contains(texts, x => x.StartsWith("BREZI I KONSOLËS 25×30"));
        Assert.All(jf.Panels, x => Assert.False(x.Fail));
    }

    /// <summary>Stafat me dorë: Ø8/10/20 = 10 cm te mbështetja, 20 cm në mes; ruhet dhe hyn në tabelë.</summary>
    [Fact]
    public void Rib_stirrups_can_be_set_by_hand()
    {
        var p = Demo.Joists();
        var slab = p.Elements.First(e => e.Cat == Cat.Slab && e.Type.Contains("një drejtim"));
        var s = RebarEditor.Open(p, R, "traveta:" + slab.Id)!;
        s.Update(new Dictionary<string, string> { ["stafat"] = "Ø10/10/20" });
        s.Commit();
        var jf = JoistDesign.Run(p, R).Single();
        var d = jf.Panels.First(x => x.S.Id == slab.Id).Dirs[0];
        Assert.Equal((10, 200.0, 100.0), (d.StDia, d.StS, d.StEnd[0]));
        Assert.True(d.StLen[0] >= d.Ln / 5 - 1);
        Assert.Contains(jf.Bars, b => b.Note == "stafë e brinjës" && b.Dia == 10);
    }
}

/// <summary>Travetat e zgjedhura në plan: çdo solet me brinjën, bllokun, shtresën, mbushjen dhe drejtimin e vet.</summary>
public class JoistSpecTests
{
    static VkProject Two(JoistSpec? a, JoistSpec? b)
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        foreach (var x in new[] { 0, 5000, 10000 }) foreach (var y in new[] { 0, 6000 })
            p.Elements.Add(new Element { Id = $"C{x}{y}", Cat = Cat.Column, B = 400, H = 400, P1 = new P3(x, y, 0), P2 = new P3(x, y, 3000) });
        void B(string id, double x0, double y0, double x1, double y1) => p.Elements.Add(new Element { Id = id, Cat = Cat.Beam, B = 300, H = 500, P1 = new P3(x0, y0, 3000), P2 = new P3(x1, y1, 3000) });
        B("b1", 0, 0, 10000, 0); B("b2", 0, 6000, 10000, 6000); B("b3", 0, 0, 0, 6000); B("b4", 5000, 0, 5000, 6000); B("b5", 10000, 0, 10000, 6000);
        foreach (var (k, j) in new[] { (0, a), (1, b) })
            p.Elements.Add(new Element { Id = $"S{k}", Cat = Cat.Slab, Type = Vk.Core.Edit.SlabTypes.TypeOf(SlabKind.JoistOne, 300), B = 300, Joist = j, Outline = new() { new P3(k * 5000, 0, 3000), new P3((k + 1) * 5000, 0, 3000), new P3((k + 1) * 5000, 6000, 3000), new P3(k * 5000, 6000, 3000) } });
        return p;
    }

    [Fact]
    public void Çdo_solet_me_travetat_e_veta_dhe_dy_prerje_tip()
    {
        var p = Two(new JoistSpec { Rib = 100, Block = 400, Topping = 50, Fill = "tullë" }, null);
        var jf = Assert.Single(JoistDesign.Run(p, Urim.Default));
        var a = jf.Panels.First(x => x.S.Id == "S0"); var b = jf.Panels.First(x => x.S.Id == "S1");
        Assert.Equal((100.0, 500.0), (a.Bw, a.I)); Assert.Equal((125.0, 625.0), (b.Bw, b.I));
        // tulla: 7 kN/m³ × 25 cm × 40/50 = 1.4 kN/m² mbi betonin
        double beton = 25 * (100 * 250.0 / 500 + 50) / 1000;
        Assert.Equal(beton + 1.4, a.G1, 3);
        Assert.Equal(2, jf.Types.Count);
        var log = new List<string>();
        var sheets = Pipeline.JoistSheets(p, Urim.Default, log);
        var txt = sheets.SelectMany(s => s.Build(p.Info).Items).OfType<Text>().Select(t => t.S).ToList();
        // një fragment dhe një prerje për çdo lloj: tulla dhe polisteroli
        Assert.Equal(2, txt.Count(t => t.StartsWith("FRAGMENT SOLETE ME TRAVETA NË NJË DREJTIM – TR"))); Assert.Equal(2, txt.Count(t => t.StartsWith("PRERJE E SOLETËS NË HAPËSIRË")));
        Assert.Contains(txt, t => t == "tullë"); Assert.Contains(txt, t => t == "polisterol");
        var pre = Pipeline.JoistSheets(p, new Urim { JoistPrecast = true }, log).SelectMany(s => s.Build(p.Info).Items).OfType<Text>().Select(t => t.S).ToList();
        Assert.Contains(pre, t => t.StartsWith("PRERJA TIP 1-1")); Assert.Contains(pre, t => t.StartsWith("PRERJA TIP 2-2"));
        Assert.Contains(pre, t => t.StartsWith("bllok tulle 40×25")); Assert.Contains(pre, t => t.Contains("bllok EPS 50×25"));
        Assert.All(sheets, s => Assert.DoesNotContain(s.Warnings, w => w.Contains("mbivendos")));
    }

    [Fact]
    public void Drejtimi_i_travetave_zgjidhet()
    {
        var jf = JoistDesign.Run(Two(new JoistSpec { Dir = "y" }, null), Urim.Default)[0];
        Assert.Equal(new P2(0, 1), jf.Panels.First(x => x.S.Id == "S0").Dirs[0].W);   // i detyruar: drita 6 m
        Assert.Equal(new P2(1, 0), jf.Panels.First(x => x.S.Id == "S1").Dirs[0].W);   // vetë: drita e shkurtër 5 m
        // brinja paralele me traun e përbashkët: S1 nuk vazhdon te S0
        Assert.Contains(JoistEnd.Edge, jf.Panels.First(x => x.S.Id == "S1").Dirs[0].Ends);
    }

    [Fact]
    public void Plani_i_ndan_soletat_me_traveta_të_ndryshme()
    {
        var p = Two(new JoistSpec { Rib = 100, Block = 400, Fill = "tullë" }, null);
        var fl = PlanSheet.Floors(p, Urim.Default).First(f => f.Slabs.Any());
        Assert.NotNull(fl.Slabs.First(s => s.Id == "S0").Joist);
        var sheets = Pipeline.PlanSheets(p, Urim.Default, new List<string>());
        var txt = sheets.SelectMany(s => s.Build(p.Info).Items).OfType<Text>().Select(t => t.S).ToList();
        Assert.True(txt.Count(t => t.Contains("Soleta me traveta")) >= 2, string.Join("\n", txt.Where(t => t.Contains("traveta"))));
        Assert.Contains(txt, t => t.Contains("tulle 40"));
    }
}
