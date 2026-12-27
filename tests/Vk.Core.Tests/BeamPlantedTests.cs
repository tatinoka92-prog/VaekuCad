using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Kolonat dhe muret që mbillen mbi tra: njohja, ankerat në tra, stafat e dendura nën to, kontrolli dhe fleta K-B.</summary>
public class BeamPlantedTests(ITestOutputHelper output)
{
    static readonly Urim R = Urim.Default;

    static (VkProject P, List<BeamLine> L) Detailed(Action<VkProject>? edit = null)
    {
        var p = Demo.PlantedOnBeams();
        edit?.Invoke(p);
        Pipeline.Detail(p, R, new List<string>());
        return (p, Beams.Lines(p));
    }

    static BeamLine On(List<BeamLine> ls, string axis, double z) => ls.Single(l => l.Axis == axis && Math.Abs(l.Z - z) < 1);

    /// <summary>Pozitat (s) e stafave të linjës, një për çdo stafë.</summary>
    static List<double> StirrupsOf(BeamLine ln) =>
        ln.Rebar.Where(x => x.Part == BeamPart.Stirrup)
                .SelectMany(x => Enumerable.Range(0, Math.Max(1, x.Count)).Select(i => Math.Round(ln.SOf(x.Curve[0] + x.Offset(i)))))
                .Distinct().OrderBy(v => v).ToList();

    [Fact]
    public void Columns_and_walls_that_start_on_a_beam_are_recognised()
    {
        var p = Demo.PlantedOnBeams();
        var ls = Beams.Lines(p);
        var a = On(ls, "A", 3400);
        var col = Assert.Single(a.Planted);
        Assert.False(col.Wall);
        Assert.Equal(3000, (a.A + a.U * a.PlanS(col.S)).X, 1);
        Assert.Equal(400, col.W, 1);
        Assert.Equal(400, col.T, 1);
        Assert.Equal(520, col.N, 1);
        var c = On(ls, "C", 3400);
        var wall = Assert.Single(c.Planted);
        Assert.True(wall.Wall);
        Assert.Equal(4000, wall.W, 1);
        Assert.Equal(250, wall.T, 1);
        // asnjë tjetër: kolonat mbi kolona dhe trarët e katit të dytë nuk mbajnë asgjë
        Assert.Equal(2, ls.Sum(l => l.Planted.Count));
        // kolona K-T e mban trau i katit të dytë si mbështetje (ajo nuk është "mbi" të)
        var a2 = On(ls, "A", 6800);
        Assert.Contains(a2.Supports, x => x.Kind == SupportKind.Column && Math.Abs((a2.A + a2.U * a2.PlanS(x.S)).X - 3000) < 1);
        // kolona dhe muri e njohin traun si bazë
        var st = Columns.Stacks(p, R).Single(s => Math.Abs(s.At.X - 3000) < 1);
        Assert.True(st.OnTransferBeam);
        var ws = Walls.Build(p, R).Stacks.Single();
        Assert.True(ws.OnBeam);
        Assert.Equal(3400, ws.FoundTop, 1);
        Assert.Equal(2600, ws.FoundBot, 1);
    }

    [Fact]
    public void Starter_bars_go_down_to_the_bottom_bars_with_feet_inside_the_beam()
    {
        var (p, _) = Detailed();
        double cb = p.Info.CoverBeam;
        // kolona 40x40 mbi traun 50x90 (A 1–2, maja +3.40, fundi +2.50)
        var tb = p.Of(Cat.Beam).Single(b => b.Type == "TT 50x90");
        var col = p.Of(Cat.Column).Single(c => Math.Abs(c.P1.X - 3000) < 1);
        var bars = col.Rebar.Where(x => x.Shape is not ("stafe" or "kapak" or "rreth" or "spirale") && x.Curve.Min(q => q.Z) < 3400).ToList();
        Assert.NotEmpty(bars);
        foreach (var x in bars)
        {
            double d = x.Dia, zf = 3400 - tb.H + cb + R.StirrupDia + R.BeamDia.Max() + d / 2;
            Assert.Equal(zf, x.Curve.Min(q => q.Z), 0);
            for (int i = 0; i < Math.Max(1, x.Count); i++)
                foreach (var q in x.Curve.Select(q => q + x.Offset(i)).Where(q => q.Z < 3400))
                    Assert.True(Math.Abs(q.Y - tb.P1.Y) <= tb.B / 2 - cb - R.StirrupDia - d / 2 + 1, $"{x.Id}: këmba jashtë traut ({q.Y:0})");
            Assert.True(3400 - zf >= R.Anchorage(x.Dia) - 10);
        }
        // muri M1 mbi traun 40x80: ankerat me këmbë mbi hekurin poshtë, brenda gjerësisë së traut
        var wb = p.Of(Cat.Beam).Single(b => b.Type == "TT 40x80");
        var w = p.Of(Cat.Wall).Single();
        var an = w.Rebar.Where(x => x.Part == WallPart.Starter).ToList();
        Assert.NotEmpty(an);
        foreach (var x in an)
        {
            Assert.Equal(3400 - wb.H + cb + R.StirrupDia + 20 + x.Dia / 2.0, x.Curve.Min(q => q.Z), 0);
            Assert.All(x.Curve, q => Assert.True(Math.Abs(q.Y - wb.P1.Y) <= wb.B / 2 - cb - R.StirrupDia - x.Dia / 2.0 + 1, $"{x.Id}: këmba jashtë traut ({q.Y:0})"));
        }
    }

    [Fact]
    public void Beam_gets_dense_stirrups_and_no_laps_under_the_planted_element()
    {
        var (_, ls) = Detailed();
        foreach (var ln in new[] { On(ls, "A", 3400), On(ls, "C", 3400) })
        {
            var pz = ln.Planted.Single();
            var sp = ln.SpanAt(pz.S);
            var xs = StirrupsOf(ln).Where(x => x >= Math.Max(pz.S0 - 2 * sp.H, sp.Face0) - 1 && x <= Math.Min(pz.S1 + 2 * sp.H, sp.Face1) + 1).ToList();
            Assert.True(xs.Count > 3);
            double gmax = Enumerable.Range(1, xs.Count - 1).Max(i => xs[i] - xs[i - 1]);
            Assert.True(gmax <= R.BeamStirrupCrit + 1, $"{ln.Axis}: hapi nën {pz.Label} {gmax:0} mm");
            // pa skaje të shufrave kryesore nën elementin
            foreach (var x in ln.Rebar.Where(x => x.Part is BeamPart.BotCont or BeamPart.TopCont))
                foreach (var s in new[] { ln.SOf(x.Curve[0]), ln.SOf(x.Curve[^1]) })
                    Assert.False(s > pz.S0 - 50 && s < pz.S1 + 50, $"{ln.Axis}: {x.Id} mbaron nën {pz.Label}");
        }
        // trau transferues: e gjithë hapësira e dendur, pa copa mesi ndërmjet zonave (bashkohen)
        var a = On(ls, "A", 3400);
        Assert.DoesNotContain(a.Rebar, x => x.Part == BeamPart.Stirrup && x.Comment.StartsWith("z0:M"));
    }

    [Fact]
    public void Shear_from_the_column_force_sets_the_stirrups_when_midas_gives_none()
    {
        var (p, ls) = Detailed(pr =>
        {
            pr.Of(Cat.Beam).Single(b => b.Type == "TT 50x90").Req!.AsShear = 0;
            pr.Of(Cat.Column).Single(c => Math.Abs(c.P1.X - 3000) < 1).Req!.NEd = 2000;
        });
        var a = On(ls, "A", 3400);
        var pz = a.Planted.Single();
        Assert.Equal(2000, pz.N, 1);
        var sp = a.SpanAt(pz.S);
        // VEd = N/2 = 1000 kN, 4 degë, z = 0.9d, fywd = 435, cotθ = 1: Ø8 do të donte 6.7 cm (< 7.5), prandaj Ø10 çdo 10 cm
        Assert.Contains(a.Rebar, x => x.Part == BeamPart.Stirrup && x.Comment.StartsWith($"z{sp.I}:") && x.Dia == 10);
        Assert.All(a.Rebar.Where(x => x.Part == BeamPart.Stirrup && x.Comment.StartsWith($"z{sp.I}:K:")), x => Assert.True(x.Spacing <= 101));
        var ec = Checker.Run(p, R).Single(c => c.Cat == Cat.Beam && c.Ids.Contains(sp.El.Id) && c.Level == a.Level);
        var ln = Assert.Single(ec.Lines, l => l.Name.StartsWith("Asw/s nga NEd"));
        Assert.True(ln.Ok, $"{ln.Value} {ln.Limit}");
        Assert.Equal(1000, Checker.PlantedShear(sp, pz), 0);
    }

    [Fact]
    public void Check_reports_the_connection_and_everything_passes()
    {
        var (p, ls) = Detailed();
        var ch = Checker.Run(p, R);
        Assert.All(ch, c => Assert.True(c.Status == Status.Ok, $"{c.Cat} {c.Mark} {c.Where} {c.Level}: {c.Need}"));
        foreach (var ln in ls.Where(l => l.Planted.Count > 0))
        {
            var pz = ln.Planted.Single();
            var ec = ch.Single(c => c.Cat == Cat.Beam && c.Ids.Contains(ln.SpanAt(pz.S).El.Id));
            Assert.Contains(ec.Lines, l => l.Name.StartsWith("Stafa të dendura nën") && l.Ok);
            Assert.Contains(ec.Lines, l => l.Name.StartsWith("Pa mbivendosje të shufrave kryesore nën") && l.Ok);
            Assert.Contains(ec.Lines, l => l.Name.StartsWith("Gjerësia e traut nën") && l.Ok);
            Assert.Contains(ec.Lines, l => l.Ref.Contains("EC8 4.2.3.3"));
            // EC8 5.4.1.2.5: kolona mbi aksin e traut dhe dy mbështetje; muri sizmik nuk mbështetet mbi tra
            if (pz.Wall) Assert.Contains(ec.Lines, l => l.Ref.StartsWith("EC8 5.4.1.2.5(1)P"));
            else Assert.Equal(2, ec.Lines.Count(l => l.Ref.StartsWith("EC8 5.4.1.2.5(2)P") && l.Ok));
        }
        // kolona 10 cm larg aksit të traut: EC8 nuk e lejon
        var (p3, _) = Detailed(pr => { var c = pr.Of(Cat.Column).Single(x => Math.Abs(x.P1.X - 3000) < 1); c.P1 = new P3(c.P1.X, c.P1.Y + 100, c.P1.Z); c.P2 = new P3(c.P2.X, c.P2.Y + 100, c.P2.Z); });
        Assert.Contains(Checker.Run(p3, R).Where(c => c.Cat == Cat.Beam).SelectMany(c => c.Lines), l => l.Name.StartsWith("Aksi i kolonës") && !l.Ok);
        var wc = ch.Single(c => c.Cat == Cat.Wall);
        Assert.Contains(wc.Lines, l => l.Name.StartsWith("Ankerat në traun") && l.Ok);
        var cc = ch.First(c => c.Cat == Cat.Column && c.Ids.Contains(p.Of(Cat.Column).Single(x => Math.Abs(x.P1.X - 3000) < 1).Id));
        Assert.Contains(cc.Lines, l => l.Name.StartsWith("Ankorimi në traun transferues") && l.Ok);
        // muri më i gjerë se trau: kontrolli e kap
        var (p2, _) = Detailed(pr => pr.Of(Cat.Wall).Single().B = 450);
        var bad = Checker.Run(p2, R).Where(c => c.Cat == Cat.Beam).SelectMany(c => c.Lines).Single(l => l.Name.StartsWith("Gjerësia e traut nën muri"));
        Assert.False(bad.Ok);
    }

    [Fact]
    public void Sheet_draws_the_planted_element_with_its_starters_in_the_elevation_and_a_section()
    {
        var p = Demo.PlantedOnBeams();
        var log = new List<string>();
        Pipeline.Detail(p, R, log);
        var sheets = Pipeline.BeamSheets(p, R, log);
        var texts = sheets.SelectMany(s => s.Content.Items.OfType<Text>()).Select(t => t.S).ToList();
        Assert.Contains(texts, t => t == "K 40x40 MBI TRA");
        Assert.Contains(texts, t => t == "M1 t=25 MBI TRA");
        Assert.Contains(texts, t => t.StartsWith("K 40x40 – ankerat Ø18 deri te hekuri poshtë"));
        Assert.Contains(texts, t => t.StartsWith("M1 t=25 – ankerat Ø16 deri te hekuri poshtë"));
        Assert.Contains(sheets.SelectMany(s => s.Notes), n => n.StartsWith("Kolonat / muret mbi tra"));
        foreach (var s in sheets)
        {
            Assert.Empty(s.Warnings);
            Assert.Contains(s.Format, Formats.HOR);
            Assert.All(s.Build(p.Info).Items, it => Assert.Null(PrimCheck.Problem(it)));
        }
        // prerja nëpër kolonën: veçmas nga prerja e zakonshme e mesit
        var a = On(Beams.Lines(p), "A", 3400);
        var pz = a.Planted.Single();
        Assert.Same(pz, BeamSheet.PlantedAt(a, pz.S));
        Assert.Null(BeamSheet.PlantedAt(a, pz.S1 + 100));
        Assert.NotEmpty(BeamSheet.PlantedBars(a, pz));
        output.WriteLine(string.Join(", ", sheets.Select(s => $"{s.Code} {s.Format.Name}")));
    }

    /// <summary>Muri mbi skajin e lirë të konsolës: fundi i shufrës te maja e konsolës nuk është mbivendosje, një skaj më brenda është.</summary>
    [Fact]
    public void Bar_end_at_the_tip_of_a_cantilever_is_not_a_lap_under_the_wall()
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "T", Elev = -3000 }); p.Levels.Add(new Level { Name = "P", Elev = 0 }); p.Levels.Add(new Level { Name = "K1", Elev = 3000 });
        foreach (double x in new[] { 0.0, 8000 }) p.Elements.Add(new Element { Id = "K" + x, Cat = Cat.Column, Type = "K 50x80", B = 500, H = 800, P1 = new P3(x, 0, -3000), P2 = new P3(x, 0, 0) });
        p.Elements.Add(new Element { Id = "TK", Cat = Cat.Beam, Type = "T 80x100", B = 800, H = 1000, P1 = new P3(-5700, 0, 0), P2 = new P3(0, 0, 0) });
        p.Elements.Add(new Element { Id = "T2", Cat = Cat.Beam, Type = "T 80x60", B = 800, H = 600, P1 = new P3(0, 0, 0), P2 = new P3(8000, 0, 0) });
        p.Elements.Add(new Element { Id = "M", Cat = Cat.Wall, Type = "M 25", B = 250, H = 3000, P1 = new P3(-5700, 0, 0), P2 = new P3(-3250, 0, 0) });
        Pipeline.Detail(p, R, new List<string>());
        CheckLine Lap() => Checker.Run(p, R, Cat.Beam).SelectMany(c => c.Lines).Single(l => l.Name.StartsWith("Pa mbivendosje të shufrave kryesore nën muri"));
        Assert.True(Lap().Ok, Lap().Name);
        var ln = Beams.Lines(p).Single(l => l.Planted.Count > 0);
        var bot = ln.Rebar.First(x => x.Part == BeamPart.BotCont && x.Curve.Min(q => q.X) < -5400);
        for (int i = 0; i < bot.Curve.Count; i++) if (bot.Curve[i].X < -5400) bot.Curve[i] = new P3(-4500, bot.Curve[i].Y, bot.Curve[i].Z);
        Assert.False(Lap().Ok);
    }
}
