using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Report;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Vk.Export;
using Vk.Ui;

/// <summary>
/// Një projekt i tërë nga Revit-i: rindërtimi te programi, krahasimi i shifrave element për element dhe të gjitha fletët.
/// Eksporti i Revit-it lexohet dy herë – njëherë nga programi dhe njëherë këtu, drejt nga JSON-i – që krahasimi të jetë i pavarur.
/// </summary>
static class Projekt
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string N(double v, int d = 1) => v.ToString("#,##0." + new string('0', d), Inv).Replace(',', ' ');

    /// <summary>Një element siç e shkroi Revit-i: vetëm numrat që hyjnë te sasitë (mm).</summary>
    sealed record Raw(string Id, string Cat, string Type, double B, double H, double Len, double Area, double Kg, int Sets)
    {
        /// <summary>Vëllimi bruto (m³), pa hequr takimet me fqinjët.</summary>
        public double Vol => (Cat is "slab" or "foundation" && Area > 0 ? Area * B : B * H * Len) / 1e9;
    }

    static double D(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
    static string S(JsonElement e, string k) => e.TryGetProperty(k, out var v) ? v.ValueKind == JsonValueKind.String ? v.GetString()! : v.ToString() : "";
    static double[] P(JsonElement e) => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray().Select(x => x.GetDouble()).ToArray()
        : new[] { D(e, "x"), D(e, "y"), D(e, "z") };

    static double Area(IReadOnlyList<double[]> q)
    {
        double a = 0; for (int i = 0; i < q.Count; i++) { var (u, v) = (q[i], q[(i + 1) % q.Count]); a += u[0] * v[1] - v[0] * u[1]; }
        return Math.Abs(a) / 2;
    }

    static List<Raw> Read(string json)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(json)); var res = new List<Raw>();
        foreach (var e in doc.RootElement.GetProperty("elements").EnumerateArray())
        {
            double len = 0, area = 0, kg = 0; int sets = 0;
            if (e.TryGetProperty("p1", out var a) && e.TryGetProperty("p2", out var b)) { var (u, v) = (P(a), P(b)); len = Math.Sqrt(u.Zip(v, (x, y) => (x - y) * (x - y)).Sum()); }
            if (e.TryGetProperty("outline", out var o) && o.ValueKind == JsonValueKind.Array && o.GetArrayLength() > 2)
            {
                area = Area(o.EnumerateArray().Select(P).ToList());
                // konturi më i madh është i jashtmi, edhe kur eksporti i ka ndërruar vendet
                if (e.TryGetProperty("holes", out var hs) && hs.ValueKind == JsonValueKind.Array)
                {
                    var all = hs.EnumerateArray().Select(h => Area(h.EnumerateArray().Select(P).ToList())).Append(area).ToList();
                    area = 2 * all.Max() - all.Sum();
                }
            }
            if (e.TryGetProperty("rebar", out var rb) && rb.ValueKind == JsonValueKind.Array)
                foreach (var x in rb.EnumerateArray()) { sets++; double d = D(x, "dia"), l = D(x, "length"); kg += Urim.KgPerM(d) * l / 1000 * Math.Max(1, D(x, "count")); }
            res.Add(new Raw(S(e, "id"), S(e, "cat").ToLowerInvariant(), S(e, "type"), D(e, "b"), D(e, "h"), len, area, kg, sets));
        }
        return res;
    }

    static double AreaOf(Element e) => Math.Abs(Geo.Area(e.Outline.Select(x => x.XY).ToList())) - e.Holes.Sum(h => Math.Abs(Geo.Area(h.Select(x => x.XY).ToList())));

    /// <summary>Rindërton projektin te <paramref name="dir"/> dhe shkruan krahasimin, kontrollin, sasitë dhe skedarin .vaeku.</summary>
    public static int Build(string json, string dir, string? raw)
    {
        var sw = Stopwatch.StartNew(); Directory.CreateDirectory(dir); var sb = new StringBuilder(); void W(string s = "") { sb.AppendLine(s); Console.WriteLine(s); }
        // emri i një modeli të provës (p.sh. "mure") në vend të eksportit: provohet rruga pa asnjë projekt
        if (!File.Exists(json) && !json.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) { var demo = Models.Of(json); json = Path.Combine(dir, "modeli_i_proves.json"); VkJson.Save(demo, json); }
        var log = new List<string>(); var src = Read(json); var p = Pipeline.Load(json, raw, log); var r = new Urim().For(p.Info);
        W($"PROJEKTI: {p.Info.Name} {p.Info.Object} · {ConcreteClass.All(p)}, {p.Info.Steel} · {p.Levels.Count} nivele, {p.Grids.Count} akse · nga {json}");

        // 1. element për element
        W("\n1. ELEMENTET: Revit → programi (numri dhe vëllimi bruto b × h × L ose sipërfaqja × trashësia, m³)");
        var by = p.Elements.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var g in src.GroupBy(x => x.Cat).OrderBy(g => g.Key))
        {
            var mine = g.Where(x => by.ContainsKey(x.Id)).SelectMany(x => by[x.Id].Take(1)).ToList();
            double v = mine.Sum(e => (e.Outline.Count > 2 && e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count > 2 ? AreaOf(e) * e.B : e.B * e.H * (e.P2 - e.P1).Len) / 1e9);
            W($"  {g.Key,-11} {g.Count(),5} → {mine.Count,5}   {N(g.Sum(x => x.Vol), 2),10} → {N(v, 2),10}   shufra 3D {g.Sum(x => x.Sets),6} grupe, {N(g.Sum(x => x.Kg), 0),9} kg");
        }
        var ids = src.Select(x => x.Id).ToHashSet(); var added = p.Elements.Where(e => !ids.Contains(e.Id)).ToList(); var lost = src.Where(x => !by.ContainsKey(x.Id)).ToList();
        W($"  shtuar nga programi: {added.Count}{(added.Count > 0 ? " (" + string.Join(", ", added.GroupBy(e => $"{e.Cat} {e.Type}").Take(12).Select(g => $"{g.Count()} × {g.Key}")) + ")" : "")}");
        W($"  mungojnë te programi: {lost.Count}{(lost.Count > 0 ? " (" + string.Join(", ", lost.Take(20).Select(x => $"{x.Cat} {x.Type} {x.Id}")) + ")" : "")}");
        int same = 0; var diff = new List<string>();
        foreach (var x in src)
        {
            if (!by.TryGetValue(x.Id, out var es)) continue;
            var e = es[0]; double len = (e.P2 - e.P1).Len, a = e.Outline.Count > 2 ? AreaOf(e) : 0; var d = new List<string>();
            if (Math.Abs(e.B - x.B) > 0.5) d.Add($"b {x.B:0} → {e.B:0}"); if (Math.Abs(e.H - x.H) > 0.5) d.Add($"h {x.H:0} → {e.H:0}"); if (Math.Abs(len - x.Len) > 1) d.Add($"L {x.Len:0} → {len:0}");
            if (Math.Abs(a - x.Area) > 1e4) d.Add($"S {x.Area / 1e6:0.00} → {a / 1e6:0.00} m²"); if (d.Count == 0) same++; else diff.Add($"{x.Cat} {x.Type} {x.Id}: {string.Join(", ", d)}");
        }
        W($"  me të njëjtat përmasa: {same} nga {src.Count}; të ndryshuara: {diff.Count}"); foreach (var x in diff.Take(60)) W("    " + x);

        // 2. modeli i MIDAS-it, kur jepet
        if (raw is { Length: > 0 })
        {
            var md = MidasSource.Load(raw, new List<string>()); W("\n2. MIDAS → programi (shufrat e modelit analitik, gjatësia gjithsej m sipas seksionit)");
            static string K(Element e) => $"{e.Cat} {Math.Min(e.B, e.H):0}x{Math.Max(e.B, e.H):0}";
            var m1 = md.Elements.Where(e => e.Cat is Cat.Column or Cat.Beam).GroupBy(K).ToDictionary(g => g.Key, g => (g.Count(), g.Sum(e => (e.P2 - e.P1).Len) / 1000)); var m2 = p.Elements.Where(e => e.Cat is Cat.Column or Cat.Beam).GroupBy(K).ToDictionary(g => g.Key, g => (g.Count(), g.Sum(e => (e.P2 - e.P1).Len) / 1000));
            foreach (var k in m1.Keys.Union(m2.Keys).OrderBy(x => x)) { var (u, v) = (m1.GetValueOrDefault(k), m2.GetValueOrDefault(k)); W($"  {k,-18} MIDAS {u.Item1,5} · {N(u.Item2),9} m   programi {v.Item1,5} · {N(v.Item2),9} m   {(u.Item2 > 0 ? N((v.Item2 / u.Item2 - 1) * 100) + " %" : "–")}"); }
        }
        W("\nSHËNIME TË NGARKIMIT"); foreach (var x in log.Distinct().Take(80)) W("  " + x);

        // kopja e projektit: origjinalet nuk preken më
        var root = Path.Combine(dir, "projekti"); Directory.CreateDirectory(root); File.Copy(json, Path.Combine(root, WorkFolder.RevitName), true);
        if (raw is { Length: > 0 }) { var to = Path.Combine(root, WorkFolder.MidasName); Directory.CreateDirectory(to); foreach (var f in Directory.GetFiles(raw, "*.json")) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true); }
        // rregullat dhe të dhënat e projektit që janë pranë eksportit; ato të dosjes, kur ka, mbeten
        foreach (var f in new[] { RuleStore.FileName, ProjectFile.FileName, PlanFile.FileName, "vk_manual.json", WorkFolder.SheetsName }) if (Path.Combine(Path.GetDirectoryName(Path.GetFullPath(json))!, f) is var at && File.Exists(at) && !File.Exists(Path.Combine(root, f))) File.Copy(at, Path.Combine(root, f));
        File.WriteAllText(Path.Combine(dir, "krahasimi.txt"), sb.ToString()); Console.WriteLine($"[{sw.Elapsed.TotalSeconds:0} s] krahasimi.txt"); return Solve(dir);
    }

    /// <summary>Skedari .vaeku, armimi, kontrolli dhe sasitë e projektit te dosja; me forcat e MIDAS-it kur janë marrë.</summary>
    public static int Solve(string dir)
    {
        var sw = Stopwatch.StartNew(); var sb = new StringBuilder(); void W(string s = "") { sb.AppendLine(s); Console.WriteLine(s); }
        var log = new List<string>(); var root = Path.Combine(dir, "projekti"); var (p, r, hand) = Load(dir, log);
        var work = WorkFolder.Create(Path.Combine(dir, "pune")); foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) { var to = Path.Combine(work.Dir, Path.GetRelativePath(root, f)); Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Copy(f, to, true); }
        var pack = Path.Combine(dir, "Projekti.vaeku"); ProjectArchive.Save(pack, work, new ArchiveHead { Program = "VAEKU struct (prova)", Name = p.Info.Object.Length > 0 ? p.Info.Object : p.Info.Name, Saved = DateTime.UtcNow }); Directory.Delete(work.Dir, true);
        W(p.Results is { } fs ? $"FORCAT: nga MIDAS, {fs.Members.Count} kolona dhe trarë, {fs.Walls.Count} mure, rastet {string.Join(" ", fs.Cases)}" : "FORCAT: pa analizë të re");
        Pipeline.Detail(p, r, log, hand); var checks = Pipeline.Check(p, r, log); File.WriteAllText(Path.Combine(dir, "kontrolli.txt"), Checker.Report(checks, Checker.NoForces(p, checks))); File.WriteAllText(Path.Combine(dir, "kontrolli.csv"), Checker.Csv(checks));
        W("\n3. KONTROLLI: kalojnë / nuk kalojnë / pa armim"); foreach (var g in checks.GroupBy(c => c.Cat).OrderBy(g => g.Key)) W($"  {g.Key,-11} {g.Count(c => c.Verdict == "KALON"),5} / {g.Count(c => c.Verdict == "NUK KALON"),4} / {g.Count(c => c.Verdict == "PA ARMIM"),4}");
        W($"  gjithsej    {checks.Count(c => c.Verdict == "KALON"),5} / {checks.Count(c => c.Verdict == "NUK KALON"),4} / {checks.Count(c => c.Verdict == "PA ARMIM"),4}");
        var conc = ConcreteTakeoff.Of(p, r); var steel = Quantities.All(p, r, log, asSheets: true); W("\n4. SASITË E PROGRAMIT: betoni neto (m³), kallëpi (m²), hekuri (kg), kg/m³");
        // betoni i varfër nën themele nuk është strukturë: rresht më vete, jashtë shumës dhe jashtë kg/m³
        double lean = conc.Where(c => c.What == ConcreteTakeoff.Lean).Sum(c => c.Volume); conc = conc.Where(c => c.What != ConcreteTakeoff.Lean).ToList();
        foreach (var g in Quantities.Order) { double v = conc.Where(c => c.Group == g).Sum(c => c.Volume), f = conc.Where(c => c.Group == g).Sum(c => c.Formwork), k = steel.Where(q => q.Group == g).Sum(q => Kg(q)); if (v + k > 0) W($"  {g,-24} {N(v, 2),10} {N(f),10} {N(k, 0),10} {(v > 0 ? N(k / v, 0) : "–"),6}"); }
        W($"  {"GJITHSEJ",-24} {N(conc.Sum(c => c.Volume), 2),10} {N(conc.Sum(c => c.Formwork)),10} {N(steel.Sum(Kg), 0),10}"); if (lean > 0) W($"  {ConcreteTakeoff.Lean + " " + ConcreteTakeoff.LeanClass,-24} {N(lean, 2),10}"); QuantityBook.Build(p, r, log, checks).Save(Path.Combine(dir, "Tabelat.xlsx"));
        File.WriteAllText(Path.Combine(dir, "llogaritja.txt"), sb.ToString()); Console.WriteLine($"[{sw.Elapsed.TotalSeconds:0} s] llogaritja.txt, kontrolli.txt, Tabelat.xlsx dhe {pack}"); return 0;
    }

    /// <summary>
    /// Raporti teknik i projektit si Word (Raporti.docx) nga i njëjti model, kontroll dhe analizë si fletët. Çfarë di vetëm projektuesi shkruhet te
    /// projekti/vk_raporti.json.
    /// </summary>
    public static int Report(string dir)
    {
        var sw = Stopwatch.StartNew(); var log = new List<string>(); var (p, r, hand) = Load(dir, log); Pipeline.Detail(p, r, log, hand); var checks = Pipeline.Check(p, r, log); var said = new List<string>();
        var d = ReportBuilder.Build(p, r, checks, ReportInput.Load(Path.Combine(dir, "projekti")), said); var f = Path.Combine(dir, "Raporti.docx"); Docx.Save(d, f, SheetImage.Png);
        foreach (var c in d.Chapters) Console.WriteLine($"  {c.No,-3} {c.Title,-45} {c.Blocks.Count,3} blloqe{(c.Missing.Any() ? ", për plotësim: " + string.Join("; ", c.Missing) : "")}"); foreach (var x in said) Console.WriteLine("  GABIM " + x);
        Console.WriteLine($"[{sw.Elapsed.TotalSeconds:0} s] {f}, {new FileInfo(f).Length / 1024} KB"); return said.Count == 0 ? 0 : 1;
    }

    /// <summary>
    /// Kolonat, trarët, soletat dhe shkallët që nuk kalojnë, me kontrollin e parë që nuk plotësohet dhe seksionin (trashësinë) më të vogël që kalon me
    /// forcat e tanishme (seksionet.txt); në fund elementet e tjera që nuk kalojnë dhe ato pa armim.
    /// Modeli nuk ndryshon: ndryshimi bëhet te programi ose me "plani", dhe pas tij duhet analiza e re.
    /// </summary>
    public static int Sections(string dir)
    {
        var picks = new List<SectionPick>();
        var sw = Stopwatch.StartNew(); var sb = new StringBuilder(); void W(string s = "") { sb.AppendLine(s); Console.WriteLine(s); } var log = new List<string>(); var (p, r, hand) = Load(dir, log);
        Pipeline.Detail(p, r, log, hand); var checks = Pipeline.Check(p, r, log); var l = SectionSuggest.Advice(p, r, hand, checks); string Sz(double b, double h, Element e) => Thick(e) ? $"t={b / 10:0.#}" : e.Profile is not null ? $"Ø{b / 10:0.#}" : $"{b / 10:0.#}x{h / 10:0.#}";
        W($"SEKSIONET QË NUK KALOJNË, {(p.Results is null ? "pa analizë nga MIDAS" : "me forcat nga MIDAS")}: {l.Count(a => a.Of.Cat == Cat.Column)} kolona, {l.Count(a => a.Of.Cat == Cat.Beam)} trarë, {l.Count(a => a.Of.Cat == Cat.Wall)} mure, {l.Count(a => a.Of.Cat is Cat.Slab or Cat.Foundation)} soleta, {l.Count(a => a.Of.Cat == Cat.Stair)} shkallë; kalojnë më të mëdhenj: {l.Count(a => (a.Pass ?? a.Flat) is not null)}");
        foreach (var c in l.GroupBy(a => a.Of.Cat))
        {
            W(); W(c.Key switch
            {
                Cat.Column => "KOLONAT (nga themeli deri te kati i shkruar)", Cat.Beam => "TRARËT (seksioni më i vogël | më i gjerë me të njëjtën lartësi)",
                Cat.Wall => "MURET (trashësia nga themeli deri te kati i shkruar, cm)", Cat.Stair => "SHKALLËT (një trashësi për krahët dhe sheshpushimet, cm)", Cat.Foundation => "RADIERI (trashësia, cm)", _ => "SOLETAT (trashësia, cm)",
            });
            foreach (var g in c.GroupBy(a => (Mark: c.Key is Cat.Column or Cat.Beam ? a.Check.Mark.Split('-')[0] : c.Key == Cat.Stair ? a.Check.Mark.Split(" krahu ")[0] : a.Check.Mark, a.Check.Level, Now: Sz(a.Of.B, a.Of.H, a.Of), New: a.Pass is { } o ? Sz(o.B, o.H, a.Of) : "asnjë i provuar", Flat: a.Flat is { } f ? Sz(f.B, f.H, a.Of) : "")).OrderBy(g => g.Key.New == "asnjë i provuar" ? 0 : 1).ThenByDescending(g => g.Count()))
            {
                List<PlanOp> Ops(Func<SectionAdvice, SectionOption?> of) => g.Where(a => of(a) is not null).Select(a => new PlanOp { Kind = PlanKinds.Section, Ids = a.Ids.ToList(), B = of(a)!.B, H = of(a)!.H, Level = a.Check.Level, Text = $"{g.Key.Mark} {g.Key.Now} → {Sz(of(a)!.B, of(a)!.H, a.Of)}" }).ToList();
                int nr = picks.Count + 1; var of = g.First().Of; picks.Add(new SectionPick(nr, Ops(a => a.Pass), Ops(a => a.Flat),
                    g.Select(a => new PlanOp { Kind = PlanKinds.Section, Ids = a.Ids.ToList(), Level = a.Check.Level, Text = $"{g.Key.Mark} {g.Key.Now} → " }).ToList(), Thick(of), of.Profile is not null));
                W($"  [{nr}]  {g.Count()} × {g.Key.Mark} {g.Key.Level}  {g.Key.Now} → {g.Key.New}{(g.Key.Flat.Length > 0 ? " | " + g.Key.Flat : "")}   te {string.Join("; ", g.SelectMany(a => a.Fails).Select(c => c.Where).Distinct())}");
                foreach (var x in g.SelectMany(a => a.Fails).Select(c => c.Lines.FirstOrDefault(x => !x.Ok)).OfType<CheckLine>().GroupBy(x => x.Name.Split(" (")[0])) W($"        {x.Key}: {x.First().Value} (kufiri {x.First().Limit}){(x.Count() > 1 ? $", dhe {x.Count() - 1} të tjerë" : "")}{(g.Key.New == "asnjë i provuar" && g.Key.Flat.Length == 0 && x.First().Fix is { Length: > 0 } fix ? " – " + fix : "")}");
                // pse nuk mjafton as më i madhi i provuar
                if (g.Key.New == "asnjë i provuar" && SectionSuggest.Sizes(g.First().Of).Concat(SectionSuggest.Larger(g.First().Of)).MaxBy(x => x.B * Math.Max(x.H, 1)) is { B: > 0 } big && SectionSuggest.Try(p, r, hand, of, g.First().Ids, big.B, big.H) is { Why.Length: > 0 } t)
                    W($"        Edhe {Sz(big.B, big.H, g.First().Of)} bie te: {t.Why}");
            }
        }
        // themelet, rampat, muret që u mungon vetëm hekuri …: për to programi nuk propozon seksion; dhe elementet pa armim
        var mine = l.SelectMany(a => a.Fails).ToHashSet();
        foreach (var (st, title) in new[] { (Status.Fail, "TË TJERAT QË NUK KALOJNË (pa propozim)"), (Status.NoRebar, "PA ARMIM") })
        {
            var rest = checks.Where(c => c.Status == st && !mine.Contains(c)).ToList(); if (rest.Count == 0) continue; W(); W(title);
            foreach (var g in rest.GroupBy(c => (c.Cat, c.Mark, c.Level, c.Section))) W($"  {g.Count()} × {g.Key.Mark} {g.Key.Level}  {g.Key.Section}   te {string.Join("; ", g.Select(c => c.Where).Distinct())}{(g.First().Lines.FirstOrDefault(x => !x.Ok) is { } x ? $"\n        {x.Name}: {x.Value}{(x.Limit.Length > 0 ? $" (kufiri {x.Limit})" : "")}{(x.Fix is { Length: > 0 } f ? " – " + f : "")}" : "")}");
        }
        if (l.Count(a => a.Now.Ok) is > 0 and var odd) { W(); W($"Kujdes: te {odd} prej tyre prova e pjesës së vetme del e rregullt edhe me seksionin e sotëm ({string.Join("; ", l.Where(a => a.Now.Ok).Take(6).Select(a => $"{a.Check.Mark} te {a.Check.Where}, {a.Check.Level}"))}); për to vlen kontrolli i projektit."); }
        File.WriteAllText(Path.Combine(dir, PicksName), JsonSerializer.Serialize(picks, VkJson.Options)); W(); W("Për t'i vënë te modeli: seksionet <dosja> zbato <numrat, p.sh. 1,3,5>; pas numrit \"g\" = më i gjerë me të njëjtën lartësi (p.sh. 4g).");
        W("Me përmasën tënde në cm: 7=18 (trashësia), 1=50x90 (seksioni).");
        W("Pas ndryshimit të seksionit ndryshon ngurtësia: modeli dërgohet dhe analizohet përsëri te MIDAS-i, dhe forcat merren nga e para.");
        File.WriteAllText(Path.Combine(dir, "seksionet.txt"), sb.ToString()); Console.WriteLine($"[{sw.Elapsed.TotalSeconds:0} s] seksionet.txt"); return 0;
    }

    /// <summary>Soleta, radieri, shkalla dhe muri: seksioni është trashësia.</summary>
    static bool Thick(Element e) => e.Cat == Cat.Wall || SectionSuggest.Plate(e);

    static double Kg(QuantityPart q) => q.Sched.Rows.Sum(b => Urim.KgPerM(b.Dia) * b.LengthMm / 1000 * b.PerElement * b.Elements);

    /// <summary>
    /// Projekti i rindërtuar te dosja, si do ta hapte programi: me të njëjtët skedarë pranë modelit (ndryshimet e planit, të dhënat e projektit,
    /// rregullat e studios dhe të projektit, hekuri me dorë), që shifrat të jenë të njëjtat në të dy vendet.
    /// </summary>
    public static (VkProject P, Urim R, ManualFile Hand) Load(string dir, List<string> log)
    {
        var root = Path.Combine(dir, "projekti"); var src = Source(dir, log); var p = PlanSession.Geometry(src, PlanFile.Load(Path.Combine(root, PlanFile.FileName)), log); ProjectFile.Load(Path.Combine(root, ProjectFile.FileName)).Apply(p.Info, src.Info);
        if (File.Exists(Path.Combine(root, OutName))) { p.Midas ??= new(); p.Midas.Skip.AddRange(File.ReadAllLines(Path.Combine(root, OutName)).Select(x => x.Trim()).Where(x => x.Length > 0).Except(p.Midas.Skip).ToList()); }
        return (p, Rules(root).For(p.Info), ManualFile.Load(Path.Combine(root, "vk_manual.json")));
    }

    static Urim Rules(string root) => RuleStore.Load(Session.StudioRulesPath, Path.Combine(root, RuleStore.FileName));
    static SheetOptions Options(string dir) => Path.Combine(dir, "projekti", WorkFolder.SheetsName) is var f && File.Exists(f) ? JsonSerializer.Deserialize<SheetOptions>(File.ReadAllText(f), VkJson.Options)! : new SheetOptions();

    /// <summary>
    /// Ndryshimet e planit me të njëjtat hapa si mjeti "edit_plan" i programit: {"level": "KATI 1", "all_storeys": true, "steps": [ … ]}. Ruhen te
    /// projekti\vk_plani.json (elementet, ngarkesat) dhe projekti\vk_fletet.json (vijat e prerjeve, shënimet), si t'i kishte bërë përdoruesi.
    /// </summary>
    public static int Edit(string dir, string steps)
    {
        var log = new List<string>(); var root = Path.Combine(dir, "projekti"); var opt = Options(dir); var a = JsonNode.Parse(File.ReadAllText(steps))!.AsObject();
        var hand = ManualFile.Load(Path.Combine(root, "vk_manual.json"));
        var s = new PlanSession(Source(dir, log), PlanFile.Load(Path.Combine(root, PlanFile.FileName)), opt.Plan, Rules(root), hand);
        var (ok, text) = PlanScript.Run(s, a["steps"]!.AsArray(), (string?)a["level"], (bool?)a["all_storeys"] ?? true); Console.WriteLine(text); if (!ok) return 1;
        s.File.Save(Path.Combine(root, PlanFile.FileName)); var man = s.ManualFor(s.File); if (!ReferenceEquals(man, hand)) man.Save(Path.Combine(root, "vk_manual.json"));
        opt.Plan = s.Notes.Empty ? null : s.Notes.Clone(); File.WriteAllText(Path.Combine(root, WorkFolder.SheetsName), JsonSerializer.Serialize(opt.Stored(), VkJson.Options)); Console.WriteLine($"U ruajt te {root}; pastaj \"llogarit\"."); return 0;
    }

    const string PicksName = "seksionet.json";
    /// <summary>Një rresht i listës; All = të gjithë elementet e tij, për përmasën që jep inxhinieri vetë.</summary>
    sealed record SectionPick(int Nr, List<PlanOp> Pass, List<PlanOp> Flat, List<PlanOp>? All = null, bool Plate = false, bool Round = false);

    /// <summary>
    /// Vë te lista e ndryshimeve të planit (vk_plani.json) seksionet e zgjedhura nga lista e fundit e "seksionet"; lista e mëparshme ruhet pranë saj.
    /// Asgjë nuk ndryshon kur një numër nuk është te lista ose nuk ka seksion që kalon.
    /// </summary>
    public static int Apply(string dir, string which)
    {
        var src = Path.Combine(dir, PicksName); if (!File.Exists(src)) { Console.WriteLine("Nuk ka listë: së pari \"seksionet <dosja>\"."); return 1; }
        var picks = JsonSerializer.Deserialize<List<SectionPick>>(File.ReadAllText(src), VkJson.Options)!; var ops = new List<PlanOp>();
        foreach (var t in which.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            // "7=18", "1=50x90": numri i listës me përmasën që jep inxhinieri
            if (t.Split('=') is { Length: 2 } own)
            {
                var v = own[1].Split('x').Select(x => double.TryParse(x, System.Globalization.CultureInfo.InvariantCulture, out double cm) ? cm * 10 : 0).ToList(); var q = int.TryParse(own[0], out int nr) ? picks.FirstOrDefault(p => p.Nr == nr) : null;
                if (q is null || q.All is not { Count: > 0 } || v.Count != (q.Plate ? 1 : 2) && !(v.Count == 1 && q.Round) || v.Any(x => x is < 80 or > 3000)) { Console.WriteLine($"{t}: {(q is null ? "nuk është te lista" : q.Plate ? "jep trashësinë në cm, p.sh. 7=18" : "jep seksionin në cm, p.sh. 1=50x90")}; nuk u ndryshua asgjë."); return 1; }
                foreach (var a in q.All) { a.B = v[0]; a.H = v.Count > 1 ? v[1] : q.Round ? v[0] : 0; a.Text += (q.Plate ? "t=" : "") + string.Join("x", v.Select(x => $"{x / 10:0.#}")); ops.Add(a); }
                continue;
            }
            bool wide = t.EndsWith('g'); var o = int.TryParse(t.TrimEnd('g'), out int n) && picks.FirstOrDefault(p => p.Nr == n) is { } p ? wide ? p.Flat : p.Pass : null;
            if (o is null || o.Count == 0) { Console.WriteLine($"{t}: {(o is null ? "nuk është te lista" : wide ? "nuk ka seksion më të gjerë që kalon" : "asnjë seksion i provuar nuk kalon")}; nuk u ndryshua asgjë."); return 1; }
            ops.AddRange(o);
        }
        if (ops.Count == 0) { Console.WriteLine("Mungojnë numrat, p.sh. 1,3,5."); return 1; }
        var path = Path.Combine(dir, "projekti", PlanFile.FileName); var f = PlanFile.Load(path); var had = f.Ops.Where(o => o.Kind == PlanKinds.Section).Select(o => string.Join(",", o.Ids) + $"|{o.B}|{o.H}").ToHashSet();
        ops.RemoveAll(o => had.Contains(string.Join(",", o.Ids) + $"|{o.B}|{o.H}")); if (ops.Count == 0) { Console.WriteLine("Këto seksione janë vënë tashmë."); return 0; }
        if (File.Exists(path)) File.Copy(path, Path.Combine(dir, "projekti", $"vk_plani_para_{DateTime.Now:yyyyMMdd_HHmmss}.json"));
        for (int i = 1; i < ops.Count; i++) ops[i].With = true; f.Ops.AddRange(ops); f.Save(path);
        foreach (var o in ops) Console.WriteLine($"  {o.Text}   {o.Level} ({o.Ids.Count} {(o.Ids.Count == 1 ? "element" : "elemente")})"); Console.WriteLine($"U vunë {ops.Count} ndryshime te {path}. Tani: \"llogarit\", dhe modeli i ri te MIDAS-i (\"tabelat\", \"dergo\", \"analizo\", \"merr\")."); return 0;
    }

    /// <summary>Elementet e një kati si te plani (id, emri, përmasat, vendi) dhe lista e ndryshimeve.</summary>
    public static int Show(string dir, string level)
    {
        var log = new List<string>(); var root = Path.Combine(dir, "projekti"); var s = new PlanSession(Source(dir, log), PlanFile.Load(Path.Combine(root, PlanFile.FileName)), Options(dir).Plan, Rules(root), new ManualFile());
        var (ok, text) = PlanScript.List(s, level); Console.WriteLine(text); Console.WriteLine(PlanScript.Changes(s.File)); return ok ? 0 : 1;
    }

    /// <summary>Modeli siç erdhi nga Revit-i, me forcat e MIDAS-it kur janë marrë.</summary>
    static VkProject Source(string dir, List<string> log)
    {
        var root = Path.Combine(dir, "projekti"); var midas = Path.Combine(root, WorkFolder.MidasName);
        var p = Pipeline.Load(Path.Combine(root, WorkFolder.RevitName), Directory.Exists(midas) ? midas : null, log); p.Results = MidasForces.Load(root); JoistPanels.Again(p, Rules(root), log); return p;
    }

    const string OutName = "pa_analize.txt";

    /// <summary>Elementet që nuk shkojnë te MIDAS (p.sh. ato që nuk lidhen me strukturën); "-" e boshatis listën.</summary>
    public static int LeaveOut(string dir, string ids)
    {
        var f = Path.Combine(dir, "projekti", OutName); var now = ids == "-" ? new List<string>() : (File.Exists(f) ? File.ReadAllLines(f) : Array.Empty<string>()).Concat(ids.Split(',').Select(x => x.Trim())).Where(x => x.Length > 0).Distinct().ToList();
        File.WriteAllLines(f, now); Console.WriteLine($"Jashtë analizës: {now.Count}"); return 0;
    }

    /// <summary>Rezultatet e një prove kalojnë te projekti; pastaj "llogarit" i përdor.</summary>
    public static int Take(string dir, string trial)
    {
        foreach (var f in new[] { MidasMap.FileName, MidasForces.FileName }) File.Copy(Path.Combine(trial, f), Path.Combine(dir, "projekti", f), true); return Solve(dir);
    }

    /// <summary>
    /// Forcat që mban programi përballë tabelave të MIDAS-it, të kërkuara dhe të lexuara këtu më vete: çdo shufër, çdo rast, të dy skajet, gjashtë forcat.
    /// <paramref name="ask"/> = kërkesa te post/table.
    /// </summary>
    public static async Task<int> Compare(string trial, Func<string, Task<string>> ask)
    {
        var map = MidasMap.Load(trial)!; var f = MidasForces.Load(trial) ?? throw new InvalidOperationException("Dosja nuk ka midas_forcat.json: bëj më parë \"merr\"."); var back = map.Back.ToHashSet(); string[] names = { "AXIAL", "SHEARY", "SHEARZ", "TORSION", "MOMENTY", "MOMENTZ" };
        var at = new Dictionary<int, (string El, int I)>(); foreach (var (id, l) in map.Bars) if (f.Members.ContainsKey(id)) for (int i = 0; i < l.Count; i++) at[l[i]] = (id, i);
        long n = 0, bad = 0; double worst = 0; string where = ""; var seen = new HashSet<(int, string, bool)>(); var most = new double[6]; var mostAt = new string[6];
        foreach (var part in at.Keys.Order().Chunk(200))
        {
            var body = await ask(JsonSerializer.Serialize(new { Argument = new Dictionary<string, object> { ["TABLE_NAME"] = "Kontroll", ["TABLE_TYPE"] = "BEAMFORCE", ["UNIT"] = new { FORCE = "kN", DIST = "m" }, ["STYLES"] = new { FORMAT = "Fixed", PLACE = 6 }, ["NODE_ELEMS"] = new { KEYS = part }, ["PARTS"] = new[] { "PartI", "PartJ" }, ["LOAD_CASE_NAMES"] = f.Cases.Select((c, i) => $"{c}({(f.Types[i] == "RS" ? "RS" : "ST")})").ToArray() } }));
            using var doc = JsonDocument.Parse(body); var t = doc.RootElement.EnumerateObject().Select(x => x.Value).First(x => x.ValueKind == JsonValueKind.Object && x.TryGetProperty("DATA", out _));
            var head = t.GetProperty("HEAD").EnumerateArray().Select(x => x.ToString().ToUpperInvariant().Replace("-", "").Replace(" ", "")).ToList(); int Col(string k) => head.FindIndex(x => x.StartsWith(k)); int el = Col("ELEM"), lc = Col("LOAD"), pt = Col("PART"); var cols = names.Select(Col).ToArray();
            if (cols.Any(c => c < 0)) throw new InvalidOperationException("Tabela BEAMFORCE ka kolona të tjera: " + string.Join(", ", head));
            foreach (var row in t.GetProperty("DATA").EnumerateArray())
            {
                double V(int i) => row[i].ValueKind == JsonValueKind.Number ? row[i].GetDouble() : double.Parse(row[i].ToString(), Inv); var name = row[lc].ToString(); int k = name.IndexOf('('); if (k > 0) name = name[..k]; int c = f.Cases.IndexOf(name.Trim()); if (c < 0 || !at.TryGetValue((int)V(el), out var b)) continue;
                bool j = row[pt].ToString().ToUpperInvariant().Contains('J'); if (!seen.Add(((int)V(el), name, j))) continue; int s = (2 * b.I + (j != back.Contains((int)V(el)) ? 1 : 0)) * 6;
                for (int q = 0; q < 6; q++)
                {
                    // programi i mban me 2 shifra pas presjes (mbi 100: 1 shifër); shenja ndryshon te shufra e kthyer mbrapsht
                    double his = V(cols[q]), mine = f.Members[b.El].F[c][s + q], d = Math.Abs(Math.Abs(his) - Math.Abs(mine)), lim = Math.Abs(his) >= 100 ? 0.051 : 0.0051; n++; if (d > lim) { bad++; if (d > worst) { worst = d; where = $"{b.El} rasti {name} {names[q]}: MIDAS {his}, programi {mine}"; } }
                    if (Math.Abs(his) > Math.Abs(most[q])) { most[q] = his; mostAt[q] = $"{b.El} ({name})"; }
                }
            }
        }
        long all = (long)at.Count * f.Cases.Count * 2; Console.WriteLine($"FORCAT: {n} vlera të krahasuara ({seen.Count} nga {all} rreshta), {bad} të ndryshme{(bad > 0 ? $"; më e madhja {worst:0.###}: {where}" : "")}"); for (int q = 0; q < 6; q++) Console.WriteLine($"  {names[q],-8} më e madhja {N(most[q], 2),12}  {mostAt[q]}");
        var (wn, wall, wbad) = await Plates(map, f, ask); if (wall > 0) Console.WriteLine($"MURET: {wn} vlera të krahasuara te {f.Walls.Count} mure, {wbad} të ndryshme{(wn < wall ? $"; mungojnë {wall - wn}" : "")}"); else Console.WriteLine("MURET: pa forca" + string.Concat(f.Notes.Where(x => x.Contains("mureve")).Select(x => " – " + x)));
        foreach (var b in f.Balance) Console.WriteLine($"  reaksionet {b.Case,-4} Z: programi {N(b.Load[2], 2),14} kN, MIDAS {N(b.Got[2], 2),14} kN  {(b.Ok ? "po" : "JO")}"); foreach (var m in f.Modes.Take(9)) Console.WriteLine($"  forma {m.No}: T = {m.T:0.0000} s, masa X {m.MassX:0.0} %, Y {m.MassY:0.0} %");
        return bad == 0 && seen.Count == all && wbad == 0 && wn == wall && f.Balance.All(b => b.Ok) ? 0 : 7;
    }

    /// <summary>Forca vertikale dhe ajo përgjatë murit te çdo nyje e prerjeve, përballë tabelës PLATEFORCEG të lexuar më vete.</summary>
    static async Task<(long N, long All, long Bad)> Plates(MidasMap map, MidasForces f, Func<string, Task<string>> ask)
    {
        var at = new Dictionary<(int, int), List<(List<double[]> F, int K, double X, double Y, bool Up)>>(); void Put(int plate, int node, (List<double[]>, int, double, double, bool) s) { if (!at.TryGetValue((plate, node), out var to)) at[(plate, node)] = to = new(); to.Add(s); } if (f.Walls.Count == 0) return (0, 0, 0);
        foreach (var (id, l) in map.Cuts) if (f.Walls.TryGetValue(id, out var w)) for (int i = 0; i < l.Count; i++) for (int k = 0; k < l[i].Nodes.Count; k++) { int q = k / 2 * 4; double x = l[i].X[q + 2] - l[i].X[q], y = l[i].X[q + 3] - l[i].X[q + 1], n = Math.Sqrt(x * x + y * y); Put(l[i].Plates[k / 2], l[i].Nodes[k], (w[i].F, k * WallForces.Comp, x / n, y / n, false)); }
        foreach (var (id, l) in map.Lintels) if (f.Lintels.TryGetValue(id, out var w)) for (int i = 0; i < l.Count; i++) for (int k = 0; k < l[i].Nodes.Count; k++) { double x = l[i].X[2] - l[i].X[0], y = l[i].X[3] - l[i].X[1], n = Math.Sqrt(x * x + y * y); Put(l[i].Plates[k / 2], l[i].Nodes[k], (w[i].F, k * LintelForces.Comp, x / n, y / n, true)); }
        long got = 0, bad = 0;
        foreach (var part in at.Keys.Select(k => k.Item1).Distinct().Order().Chunk(200))
        {
            var body = await ask(JsonSerializer.Serialize(new { Argument = new Dictionary<string, object> { ["TABLE_NAME"] = "Kontroll", ["TABLE_TYPE"] = "PLATEFORCEG", ["UNIT"] = new { FORCE = "kN", DIST = "m" }, ["STYLES"] = new { FORMAT = "Fixed", PLACE = 6 }, ["NODE_ELEMS"] = new { KEYS = part }, ["LOAD_CASE_NAMES"] = f.Cases.Select((c, i) => $"{c}({(f.Types[i] == "RS" ? "RS" : "ST")})").ToArray() } }));
            using var doc = JsonDocument.Parse(body); var t = doc.RootElement.EnumerateObject().Select(x => x.Value).First(x => x.ValueKind == JsonValueKind.Object && x.TryGetProperty("DATA", out _));
            var head = t.GetProperty("HEAD").EnumerateArray().Select(x => x.ToString().ToUpperInvariant()).ToList(); int el = head.FindIndex(x => x.StartsWith("ELEM")), lc = head.FindIndex(x => x.StartsWith("LOAD")), nd = head.IndexOf("NODE"), fx = head.IndexOf("FX"), fy = head.IndexOf("FY"), fz = head.IndexOf("FZ");
            foreach (var row in t.GetProperty("DATA").EnumerateArray())
            {
                double V(int i) => row[i].ValueKind == JsonValueKind.Number ? row[i].GetDouble() : double.TryParse(row[i].ToString(), System.Globalization.NumberStyles.Float, Inv, out var d) ? d : double.NaN; var name = row[lc].ToString(); int b = name.IndexOf('('); if (b > 0) name = name[..b]; int c = f.Cases.IndexOf(name.Trim());
                if (c < 0 || double.IsNaN(V(nd)) || !at.TryGetValue(((int)V(el), (int)V(nd)), out var all)) continue; got++; // prerja e spektrit vjen nga forca për metër (tabelë tjetër), jo nga nyjet
                foreach (var a in all) { var v = a.F[c]; bool rs = f.Types[c] == "RS"; double s = V(fx) * a.X + V(fy) * a.Y; if (a.Up ? !rs && (Off(s, v[a.K]) || Off(V(fz), v[a.K + 1])) : Off(V(fz), v[a.K]) || !rs && Off(s, v[a.K + 1])) { bad++; break; } } static bool Off(double his, double mine) => Math.Abs(Math.Abs(his) - Math.Abs(mine)) > (Math.Abs(his) >= 100 ? 0.051 : 0.0051);
            }
        }
        return (got, (long)at.Count * f.Cases.Count, bad);
    }

    /// <summary>Të gjitha fletët: lista me formatet dhe vërejtjet, figurat PNG dhe një DWG për çdo lloj.</summary>
    public static int Sheets(string dir, string only, int width)
    {
        var sw = Stopwatch.StartNew(); var log = new List<string>(); var (p, r, hand) = Load(dir, log); Pipeline.Detail(p, r, log, hand);
        var opt = Options(dir);
        var fail = new List<string>(); var packs = new List<SheetPack>(); var want = only is "-" or "" ? null : only.Split(',').Select(x => x.Trim().ToUpperInvariant()).ToHashSet();
        foreach (var k in SheetKinds.All)
        {
            if (want is not null && !k.Prefixes.Any(x => want.Contains(x.TrimEnd('-')))) continue; var t = sw.Elapsed.TotalSeconds;
            try { packs.AddRange(SheetKinds.Packs(k, p, r, opt, hand, null, log, (code, ex) => fail.Add($"{code}: {ex.GetBaseException().Message}"))); }
            catch (Exception ex) { fail.Add($"{k.Name}: {ex.GetBaseException().Message}"); }
            Console.WriteLine($"[{sw.Elapsed.TotalSeconds,5:0} s] {k.Name}: {packs.Where(x => k.Prefixes.Contains(x.Prefix)).Sum(x => x.Sheets.Count)} fletë ({sw.Elapsed.TotalSeconds - t:0.0} s)");
        }
        if (want is null) packs = CoverSheet.Whole(packs, p, r);
        var outDir = Path.Combine(dir, "fletet"); Directory.CreateDirectory(outDir); var sb = new StringBuilder();
        foreach (var s in packs.SelectMany(x => x.Sheets)) sb.AppendLine($"{s.Code}\t{s.Format}\t{s.Scales}\t{s.Title.Replace('\n', ' ')}");
        foreach (var x in packs.SelectMany(x => x.Errors).Concat(fail)) sb.AppendLine("GABIM\t" + x); File.WriteAllText(Path.Combine(dir, want is null ? "fletet.txt" : $"fletet_{only.Replace(',', '_')}.txt"), sb.ToString());
        foreach (var pk in packs.Where(x => x.Sheets.Count > 0))
        {
            var done = SheetExport.Write(Path.Combine(outDir, pk.Prefix.TrimEnd('-') + ".dwg"), new[] { pk }, p.Info.Object); foreach (var n in done.Notes) Console.WriteLine($"  {pk.Prefix} {n}");
            if (width > 0) Parallel.ForEach(pk.Sheets, new ParallelOptions { MaxDegreeOfParallelism = 6 }, s => File.WriteAllBytes(Path.Combine(outDir, s.Code + ".png"), SheetImage.Png(s.Drawing.Items, new Vk.Core.Box(0, 0, s.Format.W, s.Format.H), width)));
        }
        Console.WriteLine($"[{sw.Elapsed.TotalSeconds:0} s] {packs.Sum(x => x.Sheets.Count)} fletë te {outDir}; gabime: {packs.Sum(x => x.Errors.Count) + fail.Count}"); foreach (var x in fail) Console.WriteLine("  GABIM " + x); return fail.Count == 0 ? 0 : 6;
    }
}
