using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Hapi 3, ngarkesat: fushat sipas përdorimit, muret ndarëse, shumat e katit, katet dhe si shkojnë te armimi e te kolonat.</summary>
public class LoadsTests
{
    readonly ITestOutputHelper output;
    public LoadsTests(ITestOutputHelper o) => output = o;
    static PlanSession Start(VkProject? p = null) => new(p ?? Demo.Plans(), new PlanFile(), null, Urim.Default);
    static (PlanSheet.Floor Fl, Level Lv) Kat(PlanSession s, string name) { var lv = s.Live.Levels.First(l => l.Name == name); return (s.FloorOf(lv)!, lv); }
    static LoadPlan Plan(PlanSession s, string name) { var (fl, lv) = Kat(s, name); return LoadPlan.Of(s.Live, fl, lv, s.Rules); }
    static string Mid(PlanSession s) => s.Live.Levels.Where(l => s.FloorOf(l) is { Slabs.Count: > 0, Lowest: false }).Skip(1).First().Name;

    [Fact]
    public void Pa_ngarkesa_te_vizatuara_vlejne_rregullat_dhe_asgje_nuk_ndryshon()
    {
        var s = Start(); var plan = Plan(s, Mid(s)); foreach (var f in plan.Fields) output.WriteLine($"Line {f.Where} {f.Slab.Kind} tip={f.Tip} {f.Use.Key} G1 {f.G1:0.00} G2 {f.G2} Q {f.Q} neto {f.Clear:0.0} bruto {f.Gross:0.0} R {f.R:0} rings {f.Rings.Count}");
        foreach (var c in plan.Checks) output.WriteLine($"Line {(c.Ok ? "✓" : "!")} {c.Text}");
        Assert.NotEmpty(plan.Fields); Assert.All(plan.Fields, f => Assert.Null(f.Item)); Assert.All(plan.Fields.Where(f => f.Use.Key == "banim"), f => { Assert.Equal(3.0, f.G2); Assert.Equal(2.0, f.Q); });
        // fushat mbulojnë gjithë soletën: me gjysmat e trarëve dalin sa sipërfaqja e saj
        var slabs = plan.Fields.GroupBy(f => f.Slab).ToList(); foreach (var g in slabs.Where(g => g.Key.Holes.Count == 0)) Assert.InRange(g.Sum(f => f.Gross), Math.Abs(Geo.Area(g.Key.Outer)) / 1e6 * 0.8, Math.Abs(Geo.Area(g.Key.Outer)) / 1e6 * 1.02);
        Assert.All(plan.Fields, f => Assert.True(f.Rings.Count == 0 || Geo.Inside(f.Rings[0], f.At)));
        Assert.Equal(plan.Fields.Sum(f => f.G1 * f.Gross), plan.Self, 6); Assert.Equal(0, plan.Partition);
    }

    [Fact]
    public void Sheshpushimi_para_ashensorit_nuk_eshte_ballkon()
    {
        var s = Start(); var plan = Plan(s, "PERDHE"); var stair = plan.Fields.Where(f => f.Use.Key == "shkallë").ToList(); var balcony = plan.Fields.Where(f => f.Use.Key == "ballkon").ToList();
        foreach (var f in stair.Concat(balcony)) output.WriteLine($"Line {f.Where} {f.Short} Q {f.Q} tip={f.Tip}");
        // skaji i lirë te shkalla: sheshpushim me Q të shkallës; skaji i lirë jashtë: ballkon
        var a = Assert.Single(stair); Assert.True(a.Tip); Assert.Equal(4.0, a.Q); Assert.All(balcony, f => Assert.Equal(f.Tip ? "Ballkon" : "Tarracë", f.Short)); Assert.Contains(balcony, f => f.Tip);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Soleta_pa_trare_me_skaj_te_lire_nuk_eshte_ballkon(bool wall)
    {
        // 12 × 10 m mbi 9 kolona, 40 cm jashtë tyre: banim me Q = 2, edhe kur një mur brenda e takon vijën e mesit
        var p = new VkProject { Source = "demo", Info = new ProjectInfo { Name = "X", Object = "X", Concrete = "C30/37" }, Levels = { new Level { Name = "PERDHE", Elev = 0 }, new Level { Name = "KATI 1", Elev = 3000 }, new Level { Name = "KATI 2", Elev = 6000 } } };
        for (int l = 0; l < 2; l++)
        {
            foreach (double x in new[] { 0.0, 6000, 12000 }) foreach (double y in new[] { 0.0, 5000, 10000 }) p.Elements.Add(new Element { Id = $"K{l}{x:0}{y:0}", Cat = Cat.Column, Type = "K50x50", B = 500, H = 500, P1 = new(x, y, 3000 * l), P2 = new(x, y, 3000 * l + 3000), BaseLevel = p.Levels[l].Name, TopLevel = p.Levels[l + 1].Name });
            if (wall) p.Elements.Add(new Element { Id = $"M{l}", Cat = Cat.Wall, Type = "MUR25", B = 250, H = 3000, P1 = new(4000, 3500, 3000 * l), P2 = new(4000, 6500, 3000 * l), BaseLevel = p.Levels[l].Name, TopLevel = p.Levels[l + 1].Name });
            p.Elements.Add(new Element { Id = $"S{l}", Cat = Cat.Slab, Type = "S22", B = 220, BaseLevel = p.Levels[l + 1].Name, Outline = new() { new(-400, -400, 3000 * l + 3000), new(12400, -400, 3000 * l + 3000), new(12400, 10400, 3000 * l + 3000), new(-400, 10400, 3000 * l + 3000) } });
        }
        var plan = Plan(Start(p), "KATI 1"); foreach (var f in plan.Fields) output.WriteLine($"Line {f.Where} {f.Short} Q {f.Q} tip={f.Tip}"); Assert.NotEmpty(plan.Fields); Assert.All(plan.Fields, f => { Assert.False(f.Tip); Assert.Equal(2.0, f.Q); });
    }

    [Fact]
    public void Nentoka_me_rampe_kujton_garazhin()
    {
        var s = Start(); var lv = s.Live.Levels.First(l => l.Name == "PERDHE"); var fl = s.FloorOf(lv)!; Assert.DoesNotContain(LoadPlan.Of(s.Live, fl, lv, s.Rules).Checks, c => c.Text.Contains("garazh"));
        // i njëjti kat 5 m nën tokë: fushat që mbetën "banim" thuhen, dhe mesazhi ikën kur vihen garazh
        var p = Demo.Plans(); foreach (var l in p.Levels) l.Elev -= 5000; foreach (var e in p.Elements) { P3 D(P3 q) => new(q.X, q.Y, q.Z - 5000); e.P1 = D(e.P1); e.P2 = D(e.P2); e.Outline = e.Outline.Select(D).ToList(); foreach (var h in e.Holes) for (int i = 0; i < h.Count; i++) h[i] = D(h[i]); }
        var t = Start(p); var low = Plan(t, "PERDHE"); Assert.Contains(low.Checks, c => !c.Ok && c.Text.Contains("garazh"));
        Assert.Equal("", t.Do(new[] { PlanLoads.SetFields(t, low.Fields.Where(f => f.Use.Key == "banim").ToList(), new[] { low.Level.Id }, "garazh", null, null)! }).Error); Assert.DoesNotContain(Plan(t, "PERDHE").Checks, c => c.Text.Contains("garazh"));
    }

    [Fact]
    public void Fusha_merr_perdorimin_dhe_zbrapset()
    {
        var s = Start(); string k = Mid(s); var plan = Plan(s, k); var f = plan.Fields.Where(x => x.Use.Key == "banim").MaxBy(x => x.Clear)!;
        var op = PlanLoads.SetFields(s, new[] { f }, new[] { plan.Level.Id }, "dyqan", 2.5, null)!; Assert.Equal("", s.Do(new[] { op }).Error); output.WriteLine("Line " + op.Text);
        var a = Plan(s, k); var g = a.FieldAt(f.At)!; Assert.Equal(("dyqan", 2.5, 4.0), (g.Use.Key, g.G2, g.Q)); Assert.True(g.Design.Set); Assert.Equal(plan.Fields.Count, a.Fields.Count);
        Assert.Equal(plan.Live + 2.0 * f.Gross, a.Live, 3); Assert.Equal(plan.Finish - 0.5 * f.Gross, a.Finish, 3);
        // e njëjta fushë sërish: ngarkesa ndryshon, nuk shtohet e dyta
        s.Do(new[] { PlanLoads.SetFields(s, new[] { g }, new[] { plan.Level.Id }, "magazinë", null, null)! }); Assert.Single(s.Live.Loads!); Assert.Equal(7.5, Plan(s, k).FieldAt(f.At)!.Q);
        s.Do(new[] { PlanLoads.SetFields(s, new[] { g }, new[] { plan.Level.Id }, "", null, null)! }); Assert.Null(s.Live.Loads); Assert.Equal(2.0, Plan(s, k).FieldAt(f.At)!.Q);
        s.Undo(); s.Undo(); Assert.Equal("dyqan", Plan(s, k).FieldAt(f.At)!.Use.Key); s.Undo(); Assert.Null(s.Live.Loads);
        // skedari i planit i mban
        s.Do(new[] { op }); string file = Path.Combine(Path.GetTempPath(), "vk_" + Guid.NewGuid().ToString("N") + ".json");
        try { s.File.Save(file); var again = new PlanSession(Demo.Plans(), PlanFile.Load(file), null, Urim.Default); Assert.Equal("dyqan", Assert.Single(again.Live.Loads!).Use); } finally { File.Delete(file); }
    }

    [Fact]
    public void Muri_ndares_ben_kN_per_meter_nga_lartesia_e_vet()
    {
        var s = Start(); string k = Mid(s); var plan = Plan(s, k); var f = plan.Fields.Where(x => x.Use.Key == "banim").MaxBy(x => x.Clear)!; var bb = Geo.BoundsOf(f.Rings[0]);
        var a = new P2(f.At.X - 1000, f.At.Y); var b = new P2(f.At.X + 1000, f.At.Y);
        s.Do(new[] { PlanLoads.Add(s, new LoadItem { Kind = LoadKinds.Wall, Use = "tullë 12", Levels = new() { plan.Level.Id }, Pts = new() { a, b } }) });
        var n = Plan(s, k); var w = Assert.Single(n.Items); double h = Loads.WallHeight(s.Live, plan.Level, w.Item); output.WriteLine($"Line lartësia {h:0}, {w.G:0.00} kN/m, {PlanLoads.Text(s.Live, w.Item, s.Rules)}");
        Assert.Equal((7.0 * 0.12 + 0.8) * h / 1000, w.G, 6); Assert.InRange(h, 2000, 4000); Assert.Equal((0.0, 2.0, 0.0), (w.Beam, Math.Round(w.Slab, 2), w.Air)); Assert.Equal(w.G * 2, n.Partition, 6);
        // te fusha: G2 pa pjesën e ndarëseve, muri ×2 i shpërndarë; fushat e tjera si ishin
        var g = n.FieldAt(f.At)!; Assert.Equal(2.0, g.G2); Assert.Equal(2.0 + w.G * 2 / f.Clear * 2, g.Design.G, 3); Assert.Equal(plan.Fields.Count - 1, n.Fields.Count(x => x.G2 == 3.0 || x.Use.Key != "banim"));
        Assert.Equal(1.64 * 2.7, Loads.WallKn(new LoadItem { Use = "tullë 12" }, s.Rules) * 2.7, 6);
        // jashtë soletës: programi e thotë
        s.Do(new[] { PlanLoads.Add(s, new LoadItem { Kind = LoadKinds.Line, G = 3, Levels = new() { plan.Level.Id }, Pts = new() { new(-9000, -9000), new(-7000, -9000) } }) });
        Assert.Contains(Plan(s, k).Checks, c => !c.Ok && c.Text.Contains("jashtë"));
    }

    [Fact]
    public void Ngarkesa_shkon_te_armimi_i_soletes_dhe_te_kolonat()
    {
        var s = Start(); string k = Mid(s); var plan = Plan(s, k); var f = plan.Fields.Where(x => x.Use.Key == "banim" && x.Slab.Kind == SlabKind.Solid).MaxBy(x => x.Clear)!;
        double P(PlanSession x) => SlabDesign.Floor(x.Live, Kat(x, k).Fl, x.Rules).Panels.Where(q => q.P.Area.Contains(f.At)).Select(q => q.PEd).Single(); double N(PlanSession x)
        {
            var n = Takedown.Of(x.Live, x.Rules); var up = x.Live.Elements.Where(e => e.Cat is Cat.Column or Cat.Wall && n.ContainsKey(e.Id)).ToList(); double z = up.Min(e => Math.Min(e.P1.Z, e.P2.Z)); return up.Where(e => Math.Min(e.P1.Z, e.P2.Z) < z + 100).Sum(e => n[e.Id]);
        }
        double p0 = P(s), n0 = N(s); s.Do(new[] { PlanLoads.SetFields(s, new[] { f }, new[] { plan.Level.Id }, "magazinë", 4.0, null)! }); double p1 = P(s), n1 = N(s); output.WriteLine($"Line pEd {p0:0.00} → {p1:0.00}, N {n0:0} → {n1:0}");
        Assert.Equal(1.35 * (4.0 - 3.0) + 1.5 * (7.5 - 2.0), p1 - p0, 3); Assert.InRange(n1 - n0, (1.0 + 0.8 * 7.5 - 0.3 * 2) * f.Gross * 0.85, (1.0 + 0.8 * 7.5 - 0.3 * 2) * f.Gross * 1.15);
    }

    [Fact]
    public void Ngarkesat_ndjekin_katet()
    {
        var s = Start(); string k = Mid(s); var plan = Plan(s, k); var f = plan.Fields.MaxBy(x => x.Clear)!; s.Do(new[] { PlanLoads.SetFields(s, new[] { f }, new[] { plan.Level.Id }, "zyrë", null, null)! });
        var all = s.Live.Levels.Select(l => l.Id).ToList(); s.Do(new[] { PlanLoads.Spread(s, plan.Level.Id, all)! }); Assert.Equal(all.Count, Assert.Single(s.Live.Loads!).Levels.Count);
        // vetëm ky kat ndryshon: ngarkesa ndahet
        s.Do(new[] { PlanLoads.SetFields(s, new[] { f }, new[] { plan.Level.Id }, "banim", null, null)! }); Assert.Equal(2, s.Live.Loads!.Count); Assert.Equal(all.Count - 1, s.Live.Loads.First(l => l.Use == "zyrë").Levels.Count); Assert.Equal("banim", Plan(s, k).FieldAt(f.At)!.Use.Key);
        // kati i ri sipër i merr
        var t = s.Levels(); var row = t.Rows.OrderBy(r => r.Elev).Last(); t.AddAbove(row, 3000, null, false); s.Do(new[] { t.ToOp()! }); Assert.Equal(all.Count, s.Live.Loads.First(l => l.Use == "zyrë").Levels.Count);
        Assert.Contains("kate", PlanLoads.LevelsText(s.Live, all.Where((_, i) => i != 1).ToList())); Assert.Contains("→", PlanLoads.LevelsText(s.Live, all.Take(3).ToList()));
    }

    // ================================================================= mjeti "Ngarkesë"

    static (PlanSession S, PlanEditor Ed, LoadField F) Tool()
    {
        var s = Start(); string k = Mid(s); var ed = new PlanEditor(s, s.Live.Levels.First(l => l.Name == k)); ed.SetTool(PlanTool.Load); return (s, ed, ed.LoadsNow!.Fields.Where(x => x.Use.Key == "banim").MaxBy(x => x.Clear)!);
    }
    static void Click(PlanEditor ed, P2 q, bool shift = false) { ed.Move(q, 100, shift); ed.Click(q, 100, shift); }

    [Fact]
    public void Klikimi_zgjedh_fushen_dhe_paneli_e_ndryshon()
    {
        var (s, ed, f) = Tool(); ed.Move(f.At, 100); Assert.Equal(f.Where, ed.HoverField!.Where); Click(ed, f.At); Assert.Equal(f.Where, Assert.Single(ed.SelFields).Where);
        ed.LoadFor = LoadScope.Here; Assert.True(ed.SetUse("zyrë")); Assert.Equal(("zyrë", 3.0), (ed.SelFields[0].Use.Key, ed.SelFields[0].Q)); Assert.Equal(new[] { ed.Level.Id }, Assert.Single(s.Live.Loads!).Levels);
        Assert.True(ed.SetFieldValues(2.5, null)); Assert.Equal((2.5, 3.0, "zyrë"), (ed.SelFields[0].G2, ed.SelFields[0].Q, ed.SelFields[0].Use.Key)); Assert.True(ed.SetFieldValues(null, 3.5)); Assert.Equal((2.5, 3.5), (ed.SelFields[0].G2, ed.SelFields[0].Q));
        foreach (var o in s.File.Ops) output.WriteLine("Line " + o.Text);
        // Shift: disa fusha; secila e mban përdorimin e vet kur ndryshon vetëm G2
        var g = ed.LoadsNow!.Fields.First(x => x.Where != f.Where && x.Use.Key == "banim"); Click(ed, g.At, true); Assert.Equal(2, ed.SelFields.Count); int n = s.File.Ops.Count;
        Assert.True(ed.SetFieldValues(1.8, null)); Assert.Equal(n + 1, s.File.Ops.Count); Assert.Equal(new[] { "banim", "zyrë" }, ed.SelFields.Select(x => x.Use.Key).OrderBy(x => x)); Assert.All(ed.SelFields, x => Assert.Equal(1.8, x.G2)); output.WriteLine("Line " + s.File.Ops[^1].Text);
        // Del: si te rregullat; Ctrl+Z e kthen dhe mjeti mbetet i hapur
        ed.Key("Delete"); Assert.Null(s.Live.Loads); ed.Undo(); Assert.Equal(PlanTool.Load, ed.Tool); Assert.Equal(2, s.Live.Loads!.Count);
        ed.Key("Escape"); Assert.Empty(ed.SelFields); Assert.Equal(PlanTool.Load, ed.Tool); ed.Key("Escape"); Assert.Equal(PlanTool.Select, ed.Tool);
    }

    [Fact]
    public void Muri_vizatohet_me_dy_klikime_dhe_vazhdon_nga_skaji()
    {
        var (s, ed, f) = Tool(); ed.SnapOn = false; ed.LoadFor = LoadScope.Here; ed.LoadMode = LoadMode.Wall; ed.NewWall = "tullë 25"; var a = f.At - new P2(1000, 0);
        Click(ed, a); ed.Move(f.At, 100); Assert.StartsWith("mur 25 cm: ", ed.GhostLoad.ToLowerInvariant()); output.WriteLine("Line " + ed.GhostLoad + " | " + ed.Prompt); Click(ed, f.At); Assert.Single(s.Live.Loads!); Assert.Single(ed.Points);
        ed.Move(f.At + new P2(0, 1500), 100); foreach (char c in "120") ed.Type(c); ed.Key("Enter"); Assert.Equal(2, s.Live.Loads!.Count); Assert.Equal(1200, (s.Live.Loads[1].Pts[1] - s.Live.Loads[1].Pts[0]).Len, 0);
        ed.Key("Escape"); Assert.Empty(ed.Points); Assert.Equal(PlanTool.Load, ed.Tool); ed.Key("Escape"); Assert.Equal(LoadMode.Field, ed.LoadMode);
        // muri zgjidhet me klikim; shigjetat e lëvizin; lartësia dhe hapjet te paneli; Del e fshin
        Click(ed, f.At - new P2(500, 0)); Assert.NotNull(ed.SelLoad); double w = Loads.WallKn(ed.SelLoad!, s.Rules), y = ed.SelLoad!.Pts[0].Y; ed.Nudge(0, 1, false); ed.Nudge(0, 1, true); Assert.Equal(y + 110, ed.SelLoad!.Pts[0].Y, 0);
        Assert.True(ed.EditLoad(l => { l.H = 2700; l.Open = 0.2; })); Assert.Equal(w * 2.7 * 0.8, Loads.G(s.Live, ed.Level, ed.SelLoad!, s.Rules), 6); ed.Key("Delete"); Assert.Single(s.Live.Loads!); Assert.Null(ed.SelLoad);
        // pika
        ed.LoadMode = LoadMode.Point; Click(ed, f.At + new P2(800, -800)); var p = s.Live.Loads!.Last(); Assert.Equal((LoadKinds.Point, 5.0, "bojler"), (p.Kind, p.G!.Value, p.Name)); output.WriteLine("Line " + PlanLoads.Text(s.Live, p, s.Rules, ed.Level));
    }

    [Fact]
    public void Zona_dhe_tasti_K()
    {
        var (s, ed, f) = Tool(); ed.SnapOn = false; ed.LoadFor = LoadScope.Here; ed.LoadMode = LoadMode.Zone; ed.NewZone = "magazinë"; double live = ed.LoadsNow!.Live;
        foreach (var q in new P2[] { new(-1000, -1000), new(1000, -1000), new(1000, 1000), new(-1000, 1000) }) Click(ed, f.At + q); Assert.Null(s.Live.Loads); ed.Key("Enter"); var z = Assert.Single(s.Live.Loads!); Assert.Equal(4e6, Math.Abs(Geo.Area(z.Pts)), 0);
        Assert.InRange(ed.LoadsNow!.Live - live, 4 * (7.5 - 2.0) * 0.95, 4 * (7.5 - 2.0) * 1.05);
        Assert.True(ed.SpreadLoads()); Assert.True(s.Live.Loads!.Single().Levels.Count > 1); output.WriteLine("Line " + s.File.Ops[^1].Text + " | " + ed.LoadScopeText(LoadScope.All)); Assert.False(ed.SpreadLoads()); Assert.Contains("njëjtat", ed.Message);
        // pesha e betonit të katit: kolonat, trarët dhe soletat
        output.WriteLine($"Line betoni {ed.LoadsNow!.Self:0} kN, shtresat {ed.LoadsNow.Finish:0}, muret {ed.LoadsNow.Partition:0}, lëvizëse {ed.LoadsNow.Live:0}"); Assert.True(ed.LoadsNow.Self > ed.LoadsNow.Fields.Sum(x => x.G1 * x.Clear));
    }

    [Fact]
    public void Hapat_e_Claude_vendosin_ngarkesat_dhe_ruhen_te_plani()
    {
        var s = Start(); var kat = Mid(s); (bool Ok, string Text) Run(string j) => PlanScript.Run(s, System.Text.Json.Nodes.JsonNode.Parse(j)!.AsArray(), kat, true);
        var plan = Plan(s, kat); var f = plan.Fields.First(x => x.Use.Key == "banim" && x.Clear > 8); string at = $"[{f.At.X / 10:0},{f.At.Y / 10:0}]";
        // një fushë: përdorimi sjell Q-në e vet, G2 e dhënë mbetet
        var r = Run($$"""[{"do":"load","points":[{{at}}],"use":"zyrë","g":4.5,"on":"this"}]"""); Assert.True(r.Ok, r.Text); output.WriteLine("Line " + r.Text);
        f = Plan(s, kat).FieldAt(f.At)!; Assert.Equal("zyrë", f.Use.Key); Assert.Equal(4.5, f.G2, 6); Assert.Equal(3.0, f.Q, 6);
        // të gjitha fushat, muri ndarës, vija dhe pika
        r = Run($$"""[{"do":"load","g":5.0,"q":2.5,"on":"this"},{"do":"load","kind":"wall","points":[{{at}},[{{f.At.X / 10 + 100:0}},{{f.At.Y / 10:0}}]],"use":"tullë 20","h":280,"on":"this"},{"do":"load","kind":"point","x":{{f.At.X / 10:0}},"y":{{f.At.Y / 10:0}},"g":5,"name":"bojler","on":"this"}]""");
        Assert.True(r.Ok, r.Text); output.WriteLine("Line " + r.Text); plan = Plan(s, kat); Assert.All(plan.Fields, x => Assert.Equal((5.0, 2.5), (Math.Round(x.G2, 6), Math.Round(x.Q, 6)))); Assert.Equal("zyrë", plan.FieldAt(f.At)!.Use.Key);
        var wall = s.Live.Loads!.Single(l => l.Kind == LoadKinds.Wall); Assert.Equal((200.0, 2800.0, 1000.0), (wall.T, wall.H, Math.Round(wall.Len))); Assert.Single(s.Live.Loads!, l => l.Kind == LoadKinds.Point);
        var list = PlanScript.List(s, kat).Text; Assert.Contains("Ngarkesat:", list); Assert.Contains(wall.Id + " |", list); Assert.Contains("bojler", list);
        // ruhen te vk_plani.json dhe dalin njësoj pas hapjes
        var again = System.Text.Json.JsonSerializer.Deserialize<PlanFile>(System.Text.Json.JsonSerializer.Serialize(s.File, VkJson.Options), VkJson.Options)!; var p2 = PlanSession.Geometry(Demo.Plans(), again, new()); Assert.Equal(s.Live.Loads!.Count, p2.Loads!.Count);
        Assert.Equal(PlanLoads.Text(s.Live, wall, s.Rules), PlanLoads.Text(p2, p2.Loads!.Single(l => l.Kind == LoadKinds.Wall), s.Rules));
        // fshirja dhe gabimet: asgjë nuk ndryshon kur hapi nuk lexohet
        r = Run($$"""[{"do":"delete_load","id":"{{wall.Id}}"}]"""); Assert.True(r.Ok, r.Text); Assert.DoesNotContain(s.Live.Loads!, l => l.Kind == LoadKinds.Wall); int n = s.Live.Loads!.Count;
        foreach (var bad in new[] { """[{"do":"load"}]""", """[{"do":"load","use":"çati e gjelbër"}]""", """[{"do":"load","kind":"wall","points":[[0,0]]}]""", """[{"do":"load","points":[[-90000,0]],"g":1}]""", """[{"do":"load","g":-1}]""", """[{"do":"load","g":1,"on":"kurrë"}]""", """[{"do":"delete_load","id":"x9"}]""" })
        { r = Run(bad); Assert.False(r.Ok, bad); output.WriteLine("Line " + r.Text.Split('\n')[0]); }
        Assert.Equal(n, s.Live.Loads!.Count); r = Run("""[{"do":"load","use":"rules","on":"all"}]"""); Assert.True(r.Ok, r.Text); Assert.All(Plan(s, kat).Fields, x => Assert.Null(x.Item));
    }
}
