using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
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
        var log = new List<string>(); var src = Read(json); var p = Pipeline.Load(json, raw, log); var r = new Urim().For(p.Info);
        W($"PROJEKTI: {p.Info.Name} {p.Info.Object} · {p.Info.Concrete}, {p.Info.Steel} · {p.Levels.Count} nivele, {p.Grids.Count} akse · nga {json}");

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

        // 3. dosja e projektit dhe .vaeku, para armimit: programi e llogarit vetë sa herë hapet
        var root = Path.Combine(dir, "projekti"); Directory.CreateDirectory(root); File.Copy(json, Path.Combine(root, WorkFolder.RevitName), true);
        var work = WorkFolder.Create(Path.Combine(dir, "pune")); File.Copy(json, Path.Combine(work.Dir, WorkFolder.RevitName), true);
        if (raw is { Length: > 0 }) foreach (var to in new[] { Path.Combine(root, WorkFolder.MidasName), Path.Combine(work.Dir, WorkFolder.MidasName) }) { Directory.CreateDirectory(to); foreach (var f in Directory.GetFiles(raw, "*.json")) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true); }
        var pack = Path.Combine(dir, "Projekti.vaeku"); ProjectArchive.Save(pack, work, new ArchiveHead { Program = "VAEKU struct (prova)", Name = p.Info.Object.Length > 0 ? p.Info.Object : p.Info.Name, Saved = DateTime.UtcNow });

        // 4. armimi, kontrolli, sasitë
        Pipeline.Detail(p, r, log); var checks = Pipeline.Check(p, r, log); File.WriteAllText(Path.Combine(dir, "kontrolli.txt"), Checker.Report(checks)); File.WriteAllText(Path.Combine(dir, "kontrolli.csv"), Checker.Csv(checks));
        W("\n3. KONTROLLI: kalojnë / nuk kalojnë / pa armim"); foreach (var g in checks.GroupBy(c => c.Cat).OrderBy(g => g.Key)) W($"  {g.Key,-11} {g.Count(c => c.Verdict == "KALON"),5} / {g.Count(c => c.Verdict == "NUK KALON"),4} / {g.Count(c => c.Verdict == "PA ARMIM"),4}");
        W($"  gjithsej    {checks.Count(c => c.Verdict == "KALON"),5} / {checks.Count(c => c.Verdict == "NUK KALON"),4} / {checks.Count(c => c.Verdict == "PA ARMIM"),4}");
        var conc = ConcreteTakeoff.Of(p, r); var steel = Quantities.All(p, r, log, asSheets: true); W("\n4. SASITË E PROGRAMIT: betoni neto (m³), kallëpi (m²), hekuri (kg), kg/m³");
        foreach (var g in Quantities.Order) { double v = conc.Where(c => c.Group == g).Sum(c => c.Volume), f = conc.Where(c => c.Group == g).Sum(c => c.Formwork), k = steel.Where(q => q.Group == g).Sum(q => Kg(q)); if (v + k > 0) W($"  {g,-24} {N(v, 2),10} {N(f),10} {N(k, 0),10} {(v > 0 ? N(k / v, 0) : "–"),6}"); }
        W($"  {"GJITHSEJ",-24} {N(conc.Sum(c => c.Volume), 2),10} {N(conc.Sum(c => c.Formwork)),10} {N(steel.Sum(Kg), 0),10}"); QuantityBook.Build(p, r, log, checks).Save(Path.Combine(dir, "Tabelat.xlsx"));
        File.WriteAllText(Path.Combine(dir, "krahasimi.txt"), sb.ToString()); Console.WriteLine($"[{sw.Elapsed.TotalSeconds:0} s] krahasimi.txt, kontrolli.txt, Tabelat.xlsx dhe {pack}"); return 0;
    }

    static double Kg(QuantityPart q) => q.Sched.Rows.Sum(b => Urim.KgPerM(b.Dia) * b.LengthMm / 1000 * b.PerElement * b.Elements);

    /// <summary>Projekti i rindërtuar te dosja, si do ta hapte programi.</summary>
    public static VkProject Open(string dir, List<string> log)
    {
        var root = Path.Combine(dir, "projekti"); var midas = Path.Combine(root, WorkFolder.MidasName);
        return Pipeline.Load(Path.Combine(root, WorkFolder.RevitName), Directory.Exists(midas) ? midas : null, log);
    }

    /// <summary>Të gjitha fletët: lista me formatet dhe vërejtjet, figurat PNG dhe një DWG për çdo lloj.</summary>
    public static int Sheets(string dir, string only, int width)
    {
        var sw = Stopwatch.StartNew(); var log = new List<string>(); var p = Open(dir, log); var r = new Urim().For(p.Info); Pipeline.Detail(p, r, log);
        var opt = File.Exists(Path.Combine(dir, "projekti", WorkFolder.SheetsName)) ? JsonSerializer.Deserialize<SheetOptions>(File.ReadAllText(Path.Combine(dir, "projekti", WorkFolder.SheetsName)), VkJson.Options)! : new SheetOptions();
        var fail = new List<string>(); var packs = new List<SheetPack>(); var want = only is "-" or "" ? null : only.Split(',').Select(x => x.Trim().ToUpperInvariant()).ToHashSet();
        foreach (var k in SheetKinds.All)
        {
            if (want is not null && !k.Prefixes.Any(x => want.Contains(x.TrimEnd('-')))) continue; var t = sw.Elapsed.TotalSeconds;
            try { packs.AddRange(SheetKinds.Packs(k, p, r, opt, new ManualFile(), null, log, (code, ex) => fail.Add($"{code}: {ex.GetBaseException().Message}"))); }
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
