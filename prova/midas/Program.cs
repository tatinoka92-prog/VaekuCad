using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Vk.Ui;

// Prova e lidhjes me MIDAS Gen NX. Shkruan vetëm te një dokument bosh; modeli i hapur nuk preket. Çelësi nuk shfaqet asnjëherë.
//   shiko                              çfarë është hapur te MIDAS (vetëm lexon)
//   tabelat <modeli> <dosja>           tabelat që do të dërgoheshin, pa MIDAS
//   dergo   <modeli> <dosja> [pa]      dërgon te dokumenti bosh, e ruan te <dosja>\<modeli>.mgbx dhe nis analizën; "pa" = vetëm dërgon (modelet e mëdha: pastaj "analizo")
//   merr    <dosja>                    forcat e modelit të dërguar → midas_forcat.json
//   tabele  <modeli> <dosja> <TABELA>  dërgon përsëri një tabelë të vetme, vetëm kur te MIDAS është hapur modeli i kësaj prove
//   analizo <dosja>                    përsërit analizën, vetëm kur te MIDAS është hapur modeli i kësaj prove
//   ri      <dosja>                    ruan modelin e kësaj prove dhe hap një dokument bosh, vetëm kur nyjet e hapura te MIDAS janë pikërisht të provës
//   permbledh <dosja>                  shumat e reaksioneve dhe të forcave për çdo rast, për krahasim me llogaritjen e pavarur
//   lexo    <dosja> <TABELA,…>         tabelat e modelit siç i kthen MIDAS (GET db/…)
//   projekt <vk_cad.json> <dosja> [raw]   rindërton një projekt të tërë nga Revit-i dhe i krahason shifrat (krahasimi.txt, .vaeku, Excel)
//   llogarit <dosja>                   armimi, kontrolli dhe sasitë përsëri, me ndryshimet dhe forcat që ka dosja
//   pa <dosja> <id,id…|->              elementet që nuk shkojnë te MIDAS
//   rezultatet <dosja> <dosja e provës>  forcat e marra nga MIDAS kalojnë te projekti dhe armimi llogaritet me to
//   krahaso <dosja e provës>           çdo forcë e programit përballë tabelave të MIDAS-it, të lexuara më vete
//   fletet  <dosja> [K-SP,K-K,…|-] [px]    të gjitha fletët e projektit të rindërtuar: DWG dhe PNG (0 = pa PNG)
//   plani   <dosja> [kati | hapat.json]    elementet e një kati, ose ndryshimet e planit me hapat e mjetit "edit_plan" (elementet, ngarkesat, vijat e prerjeve)
//   raport  <dosja>                    raporti teknik i projektit: Raporti.docx
//   seksionet <dosja>                  çdo element që nuk kalon; kolonat, trarët, soletat dhe shkallët me seksionin (trashësinë) më të vogël që kalon: seksionet.txt
//   seksionet <dosja> zbato <1,3,4g>   vë te modeli seksionet e zgjedhura nga ajo listë (g = më i gjerë me të njëjtën lartësi; 7=18 ose 1=50x90 = përmasa jote në cm)
//   Modeli i komandave të tjera është një emër prove ose dosja e një projekti të rindërtuar.
//   rezultat <dosja> <TABELA> <numrat|shufrat|nyjet> [rastet] [skajet]   një tabelë rezultatesh siç e kthen MIDAS
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture; Console.OutputEncoding = Encoding.UTF8;
if (args.Length == 0) { Console.WriteLine("shiko | tabelat | dergo | merr | lexo | rezultat"); return 1; }
var url = Environment.GetEnvironmentVariable("VK_MIDAS_URL") ?? VkSettings.Load().MidasUrl; var sw = Stopwatch.StartNew();
string Key() => MidasLink.Find(out _) ?? throw new InvalidOperationException("Mungon çelësi i MIDAS-it.");
var progress = new Say(sw);
try
{
    switch (args[0])
    {
        case "shiko": { var o = await MidasSend.LookAsync(Key(), url); Console.WriteLine($"{o.State}: {o.Text} (nyje {o.Nodes}, elemente {o.Elements})"); return o.State == MidasSource.LinkState.Ok ? 0 : 2; }
        case "tabelat": { Build(args[1], args[2]); return 0; }
        case "dergo":
        {
            var (p, r, m, tables) = Build(args[1], args[2]); foreach (var c in MidasSend.Before(m)) Console.WriteLine($"  {(c.Ok ? "po" : c.Stops ? "JO" : "kujdes")}: {c.Text}"); if (MidasSend.Before(m).Any(c => !c.Ok && c.Stops)) return 3;
            var res = await MidasSend.RunAsync(Key(), url, tables, Path.Combine(Path.GetFullPath(args[2]), Path.GetFileName(args[1].TrimEnd('/', '\\')) + ".mgbx"), args.Length < 4, progress);
            var map = MidasMap.Of(m, p, DateTime.Now, r); map.File = res.File; map.Analysed = res.Analysed; map.Save(args[2]);
            Console.WriteLine($"[{sw.Elapsed.TotalSeconds:0} s] {res.Nodes} nyje, {res.Elements} elemente, skedari {res.File}, analiza {(res.Analysed ? "po" : "jo")}"); foreach (var n in res.Notes) Console.WriteLine("  shënim: " + n); return 0;
        }
        case "merr":
        {
            var map = MidasMap.Load(args[1]) ?? throw new InvalidOperationException("Dosja nuk ka midas_elementet.json."); if (args.Length > 2 && map.OldWalls) { var (now, rules) = Models.With(args[2]); Console.WriteLine(map.Renew(StructModel.Of(now, rules)) ? "prerjet e mureve u morën nga modeli i sotëm" : "modeli i sotëm nuk është ai i dërguar: pa forcat e mureve"); } var f = await MidasForces.PullAsync(Key(), url, map, progress); f.Save(args[1]);
            Console.WriteLine($"[{sw.Elapsed.TotalSeconds:0} s] {f.Members.Count} elemente, rastet {string.Join(" ", f.Cases)}"); foreach (var x in f.Modes) Console.WriteLine($"  forma {x.No}: T={x.T:0.0000} s, masa X {x.MassX:0.00} %, Y {x.MassY:0.00} %"); foreach (var n in f.Notes) Console.WriteLine("  shënim: " + n); return 0;
        }
        case "tabele":
        {
            var (_, _, _, tables) = Build(args[1], args[2]); var map = MidasMap.Load(args[2]) ?? throw new InvalidOperationException("Dosja nuk ka midas_elementet.json."); var o = await MidasSend.LookAsync(Key(), url);
            if (o.State != MidasSource.LinkState.Ok || o.Nodes != map.Nodes || o.Elements != map.Elements) throw new InvalidOperationException($"Te MIDAS nuk është hapur modeli i provës ({map.Nodes} nyje, {map.Elements} elemente). {o.Text}");
            foreach (var t in tables.Where(t => t.Path.EndsWith("/" + args[3], StringComparison.OrdinalIgnoreCase))) { var (code, body) = await Call(HttpMethod.Put, t.Path.TrimStart('/'), t.Json); Console.WriteLine($"{t.Path}: {code}, {Cut(body, 300)}"); } return 0;
        }
        case "analizo":
        {
            var map = MidasMap.Load(args[1]) ?? throw new InvalidOperationException("Dosja nuk ka midas_elementet.json."); var o = await MidasSend.LookAsync(Key(), url);
            if (o.State != MidasSource.LinkState.Ok || o.Nodes != map.Nodes || o.Elements != map.Elements) throw new InvalidOperationException($"Te MIDAS nuk është hapur modeli i provës ({map.Nodes} nyje, {map.Elements} elemente). {o.Text}");
            var (code, body) = await Call(HttpMethod.Post, "doc/ANAL", "{\"Assign\":{}}"); Console.WriteLine($"[{sw.Elapsed.TotalSeconds:0} s] analiza: {code}, {Cut(body, 300)}"); return 0;
        }
        case "ri":
        {
            var o = await MidasSend.LookAsync(Key(), url); if (o.State != MidasSource.LinkState.Ok) throw new InvalidOperationException(o.Text); if (o.Ready) { Console.WriteLine(o.Text); return 0; }
            var (code, body) = await Call(HttpMethod.Get, "db/NODE", null); var mine = Directory.GetFiles(args[1], "t??_NODE.json").SelectMany(f => Nodes(File.ReadAllText(f), "Assign")).ToDictionary(x => x.Key, x => x.Value); var open = code == 200 ? Nodes(body, "NODE") : new();
            if (mine.Count == 0 || open.Count != mine.Count || mine.Any(n => !open.TryGetValue(n.Key, out var q) || Math.Abs(q.X - n.Value.X) + Math.Abs(q.Y - n.Value.Y) + Math.Abs(q.Z - n.Value.Z) > 1e-3)) throw new InvalidOperationException("Te MIDAS është hapur një model tjetër, jo i kësaj prove: nuk preket.");
            // modeli i ngecur në mes nuk ka ende skedar: ruhet me emër, që MIDAS të mos hapë dritaren "Save As"
            (code, body) = MidasMap.Load(args[1]) is { File.Length: > 0 } ? await Call(HttpMethod.Post, "doc/SAVE", "{\"Argument\":{}}") : await Call(HttpMethod.Post, "doc/SAVEAS", JsonSerializer.Serialize(new { Argument = Path.Combine(Path.GetFullPath(args[1]), $"i_paperfunduar_{DateTime.Now:HHmmss}.mgbx") })); Console.WriteLine($"ruajtja: {code}, {Cut(body)}"); if (code != 200) return 5;
            (code, body) = await Call(HttpMethod.Post, "doc/NEW", "{\"Argument\":{}}"); Console.WriteLine($"dokumenti i ri: {code}, {Cut(body)}"); o = await MidasSend.LookAsync(Key(), url); Console.WriteLine(o.Text); return o.Ready ? 0 : 5;
        }
        case "projekt": return Projekt.Build(args[1], args[2], args.Length > 3 ? args[3] : null);
        case "llogarit": return Projekt.Solve(args[1]);
        case "pa": return Projekt.LeaveOut(args[1], args[2]);
        case "rezultatet": return Projekt.Take(args[1], args[2]);
        case "krahaso": return await Projekt.Compare(args[1], async q => { var (code, body) = await Call(HttpMethod.Post, "post/table", q); return code == 200 ? body : throw new InvalidOperationException($"BEAMFORCE: {code}, {Cut(body)}"); });
        case "fletet": return Projekt.Sheets(args[1], args.Length > 2 ? args[2] : "-", args.Length > 3 ? int.Parse(args[3]) : 2400);
        case "raport": return Projekt.Report(args[1]);
        case "seksionet": return args.Length > 2 && args[2] == "zbato" ? Projekt.Apply(args[1], string.Join(",", args.Skip(3))) : Projekt.Sections(args[1]);
        case "plani": return args.Length > 2 && args[2].EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? Projekt.Edit(args[1], args[2]) : Projekt.Show(args[1], args.Length > 2 ? args[2] : "");
        case "permbledh": Sums(args[1]); return 0;
        case "lexo":
            foreach (var t in args[2].Split(',')) { var (code, body) = await Call(HttpMethod.Get, "db/" + t, null); await File.WriteAllTextAsync(Path.Combine(args[1], $"db_{t}.json"), body); Console.WriteLine($"{t}: {code}, {body.Length} shkronja, {Cut(body)}"); }
            return 0;
        case "rezultat":
        {
            var map = MidasMap.Load(args[1]); var keys = args[3] switch { "shufrat" => map!.Bars.Values.SelectMany(x => x).Order().ToArray(), "nyjet" => Enumerable.Range(1, map!.Nodes).ToArray(), var s => s.Split(',').Select(int.Parse).ToArray() };
            var a = new Dictionary<string, object> { ["TABLE_NAME"] = "SS_Table", ["TABLE_TYPE"] = args[2], ["UNIT"] = new { FORCE = "kN", DIST = "m" }, ["STYLES"] = new { FORMAT = "Fixed", PLACE = 6 }, ["NODE_ELEMS"] = new { KEYS = keys } };
            if (args.Length > 4 && args[4] != "-") a["LOAD_CASE_NAMES"] = args[4].Split(','); if (args.Length > 5) a["PARTS"] = args[5].Split(',');
            var (code, body) = await Call(HttpMethod.Post, "post/table", JsonSerializer.Serialize(new { Argument = a })); var f = Path.Combine(args[1], $"rez_{args[2]}.json"); await File.WriteAllTextAsync(f, body); Console.WriteLine($"{args[2]}: {code}, {body.Length} shkronja → {f}\n{Cut(body, 900)}"); return 0;
        }
        default: Console.WriteLine("Nuk e njoh: " + args[0]); return 1;
    }
}
catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or TaskCanceledException or IOException) { Console.WriteLine($"[{sw.Elapsed.TotalSeconds:0} s] GABIM: {ex.GetBaseException().Message}"); return 4; }

static Dictionary<string, P3> Nodes(string json, string root)
{
    using var d = JsonDocument.Parse(json); return d.RootElement.TryGetProperty(root, out var t) && t.ValueKind == JsonValueKind.Object ? t.EnumerateObject().ToDictionary(x => x.Name, x => new P3(x.Value.GetProperty("X").GetDouble(), x.Value.GetProperty("Y").GetDouble(), x.Value.GetProperty("Z").GetDouble())) : new();
}

static string Cut(string s, int n = 160) => s.Length <= n ? s : s[..n] + "…";

async Task<(int, string)> Call(HttpMethod how, string path, string? json)
{
    using var http = MidasSource.Client(Key(), url, TimeSpan.FromMinutes(10), null); using var q = new HttpRequestMessage(how, path); if (json is not null) q.Content = new StringContent(json, Encoding.UTF8, "application/json"); using var r = await http.SendAsync(q); return ((int)r.StatusCode, await r.Content.ReadAsStringAsync());
}

// Për çdo rast: reaksionet ndaj ngarkesës (kN) dhe norma e çdo force √Σf² te kolonat dhe trarët. Dy llogaritje që japin të njëjtat norma japin të njëjtat forca.
void Sums(string dir)
{
    var f = MidasForces.Load(dir) ?? throw new InvalidOperationException("Dosja nuk ka midas_forcat.json: bëj më parë \"merr\"."); static string N(double v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).PadLeft(10);
    Console.WriteLine("rasti | reaksioni X, Y, Z | ngarkesa e programit X, Y, Z"); foreach (var b in f.Balance) Console.WriteLine($"{b.Case,-4}|{string.Concat(b.Got.Select(N))} |{string.Concat(b.Load.Select(N))} {(b.Ok ? "po" : "JO")}");
    Console.WriteLine("rasti | √Σ: N, Vy, Vz, T, My, Mz | zhvendosja më e madhe dx, dy e kolonave (mm)");
    for (int i = 0; i < f.Cases.Count; i++)
    {
        var s = new double[6]; foreach (var m in f.Members.Values) for (int k = 0; k < m.F[i].Length; k++) s[k % 6] += m.F[i][k] * m.F[i][k]; var mv = f.Members.Values.Where(m => m.D is not null).Select(m => m.D![i]).ToList();
        Console.WriteLine($"{f.Cases[i],-4}|{string.Concat(s.Select(v => N(Math.Sqrt(v))))} |{N(mv.Select(x => Math.Abs(x[3])).DefaultIfEmpty().Max())}{N(mv.Select(x => Math.Abs(x[4])).DefaultIfEmpty().Max())}");
    }
}

(VkProject, Urim, StructModel, List<MidasTable>) Build(string name, string dir)
{
    Directory.CreateDirectory(dir); var (p, r) = Models.With(name); var m = StructModel.Of(p, r); var t = MidasExport.Tables(m, r); int k = 0;
    foreach (var f in Directory.GetFiles(dir, "t??_*.json")) File.Delete(f); foreach (var x in t) File.WriteAllText(Path.Combine(dir, $"t{k++:00}_{x.Path[(x.Path.LastIndexOf('/') + 1)..].ToUpperInvariant()}.json"), x.Json);
    var sums = m.Cases.ToDictionary(c => c.Name, c => { var f = m.NodeLoads.Where(x => x.Key.Case == c.Name).Select(x => x.Value).ToList(); return new[] { f.Sum(x => x.X), f.Sum(x => x.Y), -m.Total(c.Name) - (c.Name == "G1" ? m.SelfWeight : 0) }; });
    File.WriteAllText(Path.Combine(dir, "modeli.json"), JsonSerializer.Serialize(new { Modeli = name, m.Concrete, m.ModelWeight, m.SelfWeight, Shuma = sums, Themeli = m.Fixed.Concat(m.Springs.Keys).Order().ToArray(), Nyje = m.Nodes.Count, Shufra = m.Bars.Count, Pllaka = m.Plates.Count, Gjetjet = m.Issues.Select(i => i.Kind + ": " + i.Text) }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    foreach (var i in m.Issues.Where(i => i.Kind != IssueKind.Solved).Take(40)) Console.WriteLine($"  {(i.Kind == IssueKind.Error ? "GABIM" : "pyetje")}: {i.Text} [{string.Join(",", i.Elems.Take(8))}]");
    Console.WriteLine($"{name}: {m.Nodes.Count} nyje, {m.Bars.Count} shufra, {m.Plates.Count} pllaka, {m.Cases.Count} raste, {m.Combos.Count} kombinime, {t.Count} tabela, pesha {m.ModelWeight:0} kN"); return (p, r, m, t);
}

/// <summary>Ecuria në një rresht për çdo hap.</summary>
sealed class Say(Stopwatch sw) : IProgress<MidasProgress>
{
    public void Report(MidasProgress p) { if (p.Done == 0 || p.Done >= p.Total || p.Note.Length > 0) Console.WriteLine($"[{sw.Elapsed.TotalSeconds,5:0.0} s] {p.Step}: {p.Done} nga {p.Total} {p.Note}"); }
}

/// <summary>Ndërtesat e provës: një kornizë që llogaritet edhe me dorë dhe modelet e shembujve.</summary>
static class Models
{
    /// <summary>Modeli me rregullat e veta: një projekt i rindërtuar ka rregullat dhe ndryshimet e ruajtura te dosja e tij.</summary>
    public static (VkProject P, Urim R) With(string name)
    {
        if (File.Exists(Path.Combine(name, "projekti", "vk_cad.json"))) { var x = Projekt.Load(name, new()); return (x.P, x.R); }
        var p = Of(name); return (p, new Urim().For(p.Info));
    }

    public static VkProject Of(string name) => name switch
    {
        "kornize" => Frame(), "plane" => Demo.Plans(), "organike" => Demo.PlansOrganic(), "mure" => Demo.Walls(), "radier" => Demo.Raft(), "pilota" => Demo.Piles(), "themele" => Demo.Footings(), "kolona" => Demo.Models(), "kulla" => Demo.Towers(),
        _ => throw new InvalidOperationException("Modelet: kornize, plane, organike, mure, radier, pilota, themele, kolona, kulla"),
    };

    /// <summary>Dy kate 3 m, një fushë 6 × 5 m, kolona 40x40, trarë 30x50, soletë 20 cm.</summary>
    static VkProject Frame()
    {
        var p = new VkProject { Info = { Name = "Kornizë prove", Concrete = "C30/37" } }; string[] lv = { "THEMELI", "KATI 1", "KATI 2" };
        for (int i = 0; i < 3; i++) p.Levels.Add(new Level { Name = lv[i], Elev = 3000 * i });
        for (int f = 1; f <= 2; f++)
        {
            double z = 3000 * f; P3 At(double x, double y, double h) => new(x, y, h); int n = 0;
            foreach (var (x, y) in new[] { (0.0, 0.0), (6000, 0), (6000, 5000), (0, 5000) }) p.Elements.Add(new Element { Id = $"K{++n}-{f}", Cat = Cat.Column, Mark = "K" + n, Type = "K 40x40", B = 400, H = 400, P1 = At(x, y, z - 3000), P2 = At(x, y, z) });
            var c = new[] { At(0, 0, z), At(6000, 0, z), At(6000, 5000, z), At(0, 5000, z) }; for (int i = 0; i < 4; i++) p.Elements.Add(new Element { Id = $"T{i + 1}-{f}", Cat = Cat.Beam, Mark = $"T{f}-{i + 1}", Type = "T 30x50", B = 300, H = 500, P1 = c[i], P2 = c[(i + 1) % 4] });
            p.Elements.Add(new Element { Id = $"S1-{f}", Cat = Cat.Slab, Mark = "S1", Type = "S20", B = 200, Outline = { At(150, 150, z), At(5850, 150, z), At(5850, 4850, z), At(150, 4850, z) } });
        }
        return p;
    }
}
