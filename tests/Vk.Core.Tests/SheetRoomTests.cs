using System.Text.RegularExpressions;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Fletët gjysmë bosh: një tra tjetër, një mur tjetër ose detaji i radierit zë vendin bosh, pa e zmadhuar fletën dhe pa mbivendosje.</summary>
public class SheetRoomTests
{
    static List<string> Texts(Sheet s) => s.Content.Items.OfType<Text>().Select(t => t.S).ToList();
    static List<string> Marks(Sheet s) => Texts(s).Select(t => Regex.Match(t, @"^ELEMENTI – (\S+)")).Where(m => m.Success).Select(m => m.Groups[1].Value).Distinct().ToList();

    /// <summary>Blloqet brenda fushës së vizatimit dhe asnjë mbi tjetrin.</summary>
    static void Neat(Sheet s)
    {
        var b = s.Content.BlockBoxes().ToList(); var a = s.Format.Area.Inflate(0.6);
        foreach (var (n, x) in b) Assert.True(x.MinX >= a.MinX && x.MaxX <= a.MaxX && x.MinY >= a.MinY && x.MaxY <= a.MaxY, $"{s.Code}: {n} jashtë fletës");
        for (int i = 0; i < b.Count; i++) for (int j = i + 1; j < b.Count; j++) Assert.False(b[i].Value.Overlaps(b[j].Value, -0.5), $"{s.Code}: {b[i].Key} mbi {b[j].Key}");
    }

    [Theory]
    [InlineData("organic", 6)]
    [InlineData("wing", 7)]
    [InlineData("build", 2)]
    public void A_beam_that_does_not_fit_in_the_columns_takes_the_blank_place(string demo, int most)
    {
        var p = demo switch { "organic" => Demo.PlansOrganic(), "wing" => Demo.Wing(), _ => Demo.Build() }; var log = new List<string>(); Pipeline.Detail(p, new Urim(), log);
        var sheets = Pipeline.BeamSheets(p, new Urim(), log); Assert.InRange(sheets.Count, 1, most);
        // çdo tra një herë, me pamjen, tabelën dhe prerjet e tij; prerjet numërohen pa kapërcyer
        var all = sheets.SelectMany(Marks).ToList(); Assert.Equal(all.Count, all.Distinct().Count());
        foreach (var s in sheets)
        {
            Neat(s); Assert.Empty(s.Warnings); var tx = Texts(s); var m = Marks(s);
            Assert.All(m, x => Assert.Contains(tx, t => Regex.IsMatch(t, $@"^ARMIMI I TRAUT {x}\b"))); Assert.All(m, x => Assert.Contains(x, s.Owners));
            var no = tx.Select(t => Regex.Match(t, @"^PRERJA (\d+)-\1$")).Where(x => x.Success).Select(x => int.Parse(x.Groups[1].Value)).OrderBy(x => x).ToList(); Assert.Equal(Enumerable.Range(1, no.Count), no);
            Assert.Single(tx, t => t.StartsWith("VENDNDODHJA"));
        }
    }

    /// <summary>Një mur 9 m me 4 krahë 2.5 m, 12 kate: prerjet dalin në fletët e tyre, pamjet e krahëve dy nga dy.</summary>
    /// <summary>Trarë me tri hapësira, secili me seksion tjetër: vetëm zënë gjysmën e një A2; në A1 hyjnë tre, ndaj dalin aty.</summary>
    [Fact]
    public void Beams_that_leave_half_an_A2_blank_go_together_on_an_A1()
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3200 }); int id = 1; double[] h = { 500, 550, 600, 650, 700, 750 };
        for (int j = 0; j < h.Length; j++)
        {
            for (int i = 0; i < 4; i++) p.Elements.Add(new Element { Id = $"C{id++}", Cat = Cat.Column, Type = "K40x40", B = 400, H = 400, P1 = new P3(i * 6000, j * 5000, 0), P2 = new P3(i * 6000, j * 5000, 3200) });
            for (int i = 0; i < 3; i++) p.Elements.Add(new Element { Id = $"B{id++}", Cat = Cat.Beam, Type = $"T30x{h[j] / 10}", B = 300, H = h[j], P1 = new P3(i * 6000, j * 5000, 3200), P2 = new P3((i + 1) * 6000, j * 5000, 3200) });
        }
        var r = new Urim(); var log = new List<string>(); Pipeline.Detail(p, r, log); var sheets = Pipeline.BeamSheets(p, r, log); string all = string.Join(" | ", sheets.Select(s => $"{s.Code} {s.Format.Name} {s.Used:0.00} {s.Key}"));
        Assert.True(sheets.Count <= 3, all); Assert.True(sheets.Take(sheets.Count - 1).All(s => s.Used > 0.5), all); Assert.All(sheets, Neat); Assert.Equal(h.Length, sheets.SelectMany(Marks).Distinct().Count());
        // formati që zgjedh Urimi nuk zmadhohet
        r.BeamSheetMax = "A2"; Assert.All(Pipeline.BeamSheets(p, r, log), s => Assert.StartsWith("A2", s.Format.Name));
    }

    [Fact]
    public void Connected_walls_stand_side_by_side_when_their_sections_have_their_own_sheets()
    {
        var p = new VkProject(); int id = 1; const double h = 3000;
        for (int k = 0; k <= 12; k++) p.Levels.Add(new Level { Name = k == 0 ? "PERDHE" : $"KATI {k}", Elev = k * h });
        for (int k = 0; k < 12; k++)
        {
            void W(double x0, double y0, double x1, double y1) => p.Elements.Add(new Element { Id = $"W{id++}", Cat = Cat.Wall, Type = "MUR 25", B = 250, H = h, P1 = new P3(x0, y0, k * h), P2 = new P3(x1, y1, k * h) });
            W(0, 0, 9000, 0); foreach (double x in new[] { 0, 3000.0, 6000, 9000 }) W(x, 0, x, 2500);
        }
        var log = new List<string>(); Pipeline.Detail(p, new Urim(), log); var sheets = Pipeline.WallSheets(p, new Urim(), log);
        var views = sheets.Where(s => Marks(s).Count > 0).ToList(); Assert.Equal(3, views.Count); Assert.Equal(new[] { "M1", "M2", "M3", "M4", "M5" }, views.SelectMany(Marks).OrderBy(x => x));
        Assert.Equal(2, views.Count(s => Marks(s).Count == 2)); Assert.All(sheets, s => { Neat(s); Assert.Empty(s.Warnings); });
    }

    /// <summary>Kokat me dy pilota nuk rrinë më një për fletë gjysmë bosh: dy të tilla hyjnë në të njëjtin A2, me tabelat në fund.</summary>
    [Fact]
    public void Two_caps_with_two_piles_share_one_A2()
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "THEMELI", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3200 }); int id = 0; var r = new Urim();
        for (int i = 0; i < 2; i++)
        {
            double x = i * 8000, h = 1000 + 200 * i; string n = $"{id++}";
            p.Elements.Add(new Element { Id = "k" + n, Cat = Cat.Column, Mark = $"K{i + 1}", Type = "K40x40", B = 400, H = 400, P1 = new(x, 0, 0), P2 = new(x, 0, 3200) });
            p.Elements.Add(new Element { Id = "c" + n, Cat = Cat.Foundation, Type = $"KOKË 2P h{h / 10:0}", B = h, Outline = new() { new(x - 1350, -450, 0), new(x + 1350, -450, 0), new(x + 1350, 450, 0), new(x - 1350, 450, 0) } });
            foreach (double dx in new[] { -900.0, 900 }) p.Elements.Add(new Element { Id = $"p{n}{dx}", Cat = Cat.Foundation, Mark = "PL1", Type = "PILOTA D60", B = 600, H = 600, P1 = new(x + dx, 0, -h - 18000), P2 = new(x + dx, 0, -h + 100) });
        }
        var log = new List<string>(); Pipeline.Detail(p, r, log); var caps = Pipeline.SlabSheets(p, r, log, 1, 1, null, "K-TH").Where(s => s.Title.StartsWith("KOK")).ToList();
        var one = Assert.Single(caps); Assert.Equal(Formats.A2H, one.Format); Assert.Equal(2, one.Owners.Count); Neat(one); Assert.Single(Texts(one), t => t.StartsWith("TABELA E HEKURIT")); Assert.Single(Texts(one), t => t.StartsWith("KONTROLLI I KOKAVE"));
    }

    [Fact]
    public void The_lone_raft_detail_goes_to_the_blank_place_of_a_raft_plan()
    {
        var p = Demo.PlansOrganic(); var r = new Urim(); var log = new List<string>(); Pipeline.Detail(p, r, log);
        var raft = Pipeline.SlabSheets(p, r, log).Where(s => s.Code.StartsWith("K-TH-")).ToList();
        Assert.DoesNotContain(raft, s => s.Title.StartsWith("RADIERI: DETAJI")); Assert.All(raft, Neat);
        var with = Assert.Single(raft, s => Texts(s).Any(t => t.StartsWith("DETAJ – SHTESAT NËN KOLONËN"))); Assert.Contains("E POSHTME", with.Title);
        // fleta e shtesave thotë ku është detaji
        var extras = Assert.Single(raft, s => s.Title.Contains("SHTESAT E POSHTME")); if (extras != with) Assert.Contains($"Detaji i shtesave nën kolonat: fleta {with.Code}.", extras.Notes);
        Assert.DoesNotContain(raft.SelectMany(s => s.Notes), n => n.Contains('«'));
        Assert.Equal(Enumerable.Range(1, raft.Count).Select(i => $"K-TH-{i:00}"), raft.Select(s => s.Code));
    }
}
