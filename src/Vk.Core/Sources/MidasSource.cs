using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Vk.Core.Sources;

/// <summary>
/// Burimi MIDAS Gen NX: lexon tabelat e bazës (NODE, ELEM, SECT, STOR, UNIT, THIK, MATL)
/// dhe tabelat e projektimit (As,nev) nga dosja raw/ (si VkMidas.Pull) ose direkt nga API.
/// Skedarët njihen nga përmbajtja (çelësi i parë: "NODE", "ELEM"…), jo nga emri.
/// </summary>
public static class MidasSource
{
    public const string DefaultBase = "https://moa-engineers.midasit.com:443/gen";
    static readonly string[] DbTables = { "UNIT", "NODE", "ELEM", "SECT", "STOR", "THIK", "MATL", "PJCF", "STLD", "LCOM-CONC", "LCOM-GEN" };
    /// <summary>Skedari me forcat e kolonave (post/table BEAMFORCE), i shkruar nga PullAsync.</summary>
    public const string ForcesFile = "FORCAT_KOLONAT.json";
    const string ForcesKey = "VK_FORCAT_KOLONAT";
    /// <summary>Skedarët që shkruan <see cref="PullAsync"/> te dosja raw.</summary>
    internal static readonly string[] OwnFiles = DbTables.Select(t => t + ".json").Append(ForcesFile).ToArray();

    // ------------------------------------------------------------------ API

    /// <summary>
    /// Shkarkon tabelat nga MIDAS (duhet MIDAS i hapur dhe i lidhur). Çelësi: <paramref name="key"/> (ai i dritares "Lidhjet"),
    /// përndryshe variabli MAPI_KEY ose një .env (MAPI_KEY=…); këtu nuk shkruhet asgjëkundi. Tabelat e reja zënë vendin e të vjetrave vetëm kur
    /// erdhën nyjet, elementet dhe seksionet (<see cref="MidasFolder"/>); përndryshe dosja mbetet siç ishte. Kthen çfarë u mor dhe vërejtjet.
    /// </summary>
    public static async Task<List<string>> PullAsync(string rawDir, string? envFile = null, string? baseUrl = null,
                                                      CancellationToken ct = default, string? key = null, HttpMessageHandler? handler = null)
    {
        key ??= ApiKey(envFile) ?? throw new InvalidOperationException(
            "Mungon çelësi MAPI_KEY" + (envFile is { Length: > 0 } ? $": te {envFile} nuk ka rresht MAPI_KEY=…" : " (variabël mjedisi ose .env te midas_api_tools)") + ".");
        using var http = Client(key, baseUrl, TimeSpan.FromMinutes(5), handler);
        var got = new List<string>(); var miss = new List<string>(); var notes = new List<string>();
        var tmp = MidasFolder.Temp(rawDir); Directory.CreateDirectory(tmp);
        try
        {
            foreach (var t in DbTables)
            {
                var resp = await http.GetAsync("db/" + t, ct);
                var body = await resp.Content.ReadAsStringAsync(ct);
                if (!resp.IsSuccessStatusCode)
                {
                    if (Refused(resp.StatusCode, body) is { } why) throw new RefusedException(why);
                    miss.Add((int)resp.StatusCode >= 500 ? $"{t} (gabim {(int)resp.StatusCode})" : t);
                    if ((int)resp.StatusCode >= 500 && !Needed.Contains(t)) notes.Add($"{Pipeline.Warn}MIDAS nuk e dha tabelën {t} (gabim {(int)resp.StatusCode}): merre modelin përsëri");
                    continue;
                }
                if (!IsTable(body, t, Needed.Contains(t))) { miss.Add(t); continue; }
                await File.WriteAllTextAsync(Path.Combine(tmp, t + ".json"), body, ct);
                got.Add(t);
            }
            if (Needed.Any(t => !got.Contains(t)))
                throw new InvalidOperationException($"MIDAS nuk dha nyjet, elementet dhe seksionet (u morën: {(got.Count > 0 ? string.Join(", ", got) : "asnjë")}; mungojnë: {string.Join(", ", miss)}). A është modeli i hapur? Tabelat e mëparshme nuk u prekën.");
            // forcat e kolonave për analizën në plugin (pa to mbetet As,nev i tabelave të projektimit, kur ka)
            try
            {
                int n = await PullForcesAsync(http, tmp, ct);
                if (n > 0) got.Add($"forcat e kolonave ({n} rreshta)");
                else if (ColumnElementIds(ReadDir(tmp)).Count > 0) notes.Add(NoForces);
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { notes.Add(Pipeline.Warn + "pa forca kolonash: " + ex.GetBaseException().Message); }
            notes.AddRange(MidasFolder.Swap(rawDir, tmp));
        }
        finally { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); }
        got.AddRange(notes);
        return got;
    }

    const string NoForces = Pipeline.Warn + "pa forca kolonash (analiza nuk është bërë): kolonat armohen pa analizën e MIDAS-it";
    /// <summary>Pa këto tabela nuk ka model.</summary>
    static readonly string[] Needed = { "NODE", "ELEM", "SECT" };

    /// <summary>Përgjigjja është tabela që u kërkua (jo një mesazh); <paramref name="filled"/> = duhet të ketë edhe rreshta.</summary>
    static bool IsTable(string body, string table, bool filled)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.EnumerateObject().Any(p => p.Name.Equals(table, StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.Object && (!filled || p.Value.EnumerateObject().Any()));
        }
        catch (JsonException) { return false; }
    }

    /// <summary>Skedari ka një tabelë modeli të MIDAS-it (NODE, ELEM, …), sido që të quhet.</summary>
    internal static bool HasTables(string file)
    {
        try { using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { AllowTrailingCommas = true }); return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.EnumerateObject().Any(p => DbTables.Contains(p.Name.ToUpperInvariant()) && p.Value.ValueKind == JsonValueKind.Object); }
        catch (JsonException) { return false; }
    }

    /// <summary>Emri i projektit (PJCF) dhe skajet e elementeve BEAM në mm (kur s'ka, dy nyjet e para të çdo elementi): shenja e ndërtesës.</summary>
    internal static (string Name, Dictionary<int, (P3 A, P3 B)> Ends) Identity(string dir)
    {
        var res = new Dictionary<int, (P3, P3)>(); if (!Directory.Exists(dir)) return ("", res);
        var raw = ReadDir(dir, false); if (!raw.Db.TryGetValue("NODE", out var nj) || !raw.Db.TryGetValue("ELEM", out var ej)) return ("", res);
        double f = LenFactor(raw); var nodes = new Dictionary<int, P3>(); var rest = new Dictionary<int, (P3, P3)>();
        foreach (var n in nj.EnumerateObject()) if (int.TryParse(n.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var k) && n.Value.ValueKind == JsonValueKind.Object) nodes[k] = new P3(Num(n.Value, "X") * f, Num(n.Value, "Y") * f, Num(n.Value, "Z") * f);
        foreach (var e in ej.EnumerateObject())
        {
            if (!int.TryParse(e.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) || e.Value.ValueKind != JsonValueKind.Object || Prop(e.Value, "NODE") is not { ValueKind: JsonValueKind.Array } na) continue;
            var nid = na.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Number).Select(x => x.TryGetInt32(out var i) ? i : 0).Where(x => x > 0).ToList();
            if (nid.Count >= 2 && nodes.TryGetValue(nid[0], out var a) && nodes.TryGetValue(nid[1], out var b)) (Str(e.Value, "TYPE").ToUpperInvariant() == "BEAM" ? res : rest)[id] = (a, b);
        }
        string name = "";
        if (raw.Db.TryGetValue("PJCF", out var pj)) foreach (var e in pj.EnumerateObject()) if (e.Value.ValueKind == JsonValueKind.Object) { name = Str(e.Value, "PROJECT").Trim(); break; }
        return (name, res.Count > 0 ? res : rest);
    }

    internal static HttpClient Client(string key, string? baseUrl, TimeSpan timeout, HttpMessageHandler? handler)
    {
        key = CleanKey(key) ?? throw new InvalidOperationException("Çelësi i MIDAS-it nuk ka formën e duhur: kopjoje përsëri nga MIDAS-i (Apps → API Settings).");
        var url = CleanUrl(baseUrl, out var bad) ?? throw new InvalidOperationException(bad);
        var http = handler is null ? new HttpClient() : new HttpClient(handler, false);
        http.BaseAddress = new Uri(url + "/"); http.Timeout = timeout;
        http.DefaultRequestHeaders.TryAddWithoutValidation("MAPI-Key", key);
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return http;
    }

    /// <summary>Çelësi siç u ngjit: pa "MAPI-Key:", thonjëza, hapësira ose rresht të ri. Null = nuk është çelës.</summary>
    public static string? CleanKey(string? pasted)
    {
        var s = (pasted ?? "").Trim();
        var m = System.Text.RegularExpressions.Regex.Match(s, @"^\W*(?:MAPI|MIDAS|API)[\w\-]*KEY\W*[:=]\s*(.*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
        if (m.Success) s = m.Groups[1].Value;
        s = new string(s.Trim().Trim('"', '\'').Where(c => !char.IsWhiteSpace(c)).ToArray());
        return s.Length is >= 8 and <= 4096 && s.All(c => c is > ' ' and < (char)127) ? s : null;
    }

    /// <summary>Adresa e API-së siç shkruhet te MIDAS → API Settings; bosh = ajo e zakonshmja. Vetëm https, që çelësi të mos dalë i hapur.</summary>
    public static string? CleanUrl(string? url, out string error)
    {
        error = "";
        var s = (url ?? "").Trim().Trim('"', '\'').TrimEnd('/');
        if (s.Length == 0) return DefaultBase;
        if (!s.Contains("://")) s = "https://" + s;
        if (!Uri.TryCreate(s, UriKind.Absolute, out var u) || u.Host.Length == 0 || u.UserInfo.Length > 0 || u.Query.Length > 0) { error = $"Adresa '{url}' nuk lexohet. Shembull: {DefaultBase}"; return null; }
        if (u.Scheme != Uri.UriSchemeHttps && !u.IsLoopback) { error = "Adresa duhet të fillojë me https:// (çelësi nuk dërgohet në një lidhje të hapur)."; return null; }
        return u.AbsolutePath.Trim('/').Length == 0 ? s + "/gen" : s;     // vetëm serveri: MIDAS Gen NX
    }

    /// <summary>Gjendja e lidhjes me MIDAS-in.</summary>
    public enum LinkState { Ok, BadKey, NotConnected, Offline, Other }
    public sealed record Link(LinkState State, string Text);
    /// <summary>MIDAS-i nuk e pranoi lidhjen: çelësi i gabuar ose MIDAS-i i palidhur.</summary>
    public sealed class RefusedException(Link link) : InvalidOperationException(link.Text) { public LinkState State { get; } = link.State; }

    /// <summary>Përgjigjja që i ndal të gjitha kërkesat: çelësi i gabuar, ose MIDAS-i i palidhur.</summary>
    internal static Link? Refused(System.Net.HttpStatusCode code, string body) =>
        body.Contains("client does not exist", StringComparison.OrdinalIgnoreCase)
            ? new(LinkState.NotConnected, "MIDAS nuk është i lidhur me API-në (\"client does not exist\"): te MIDAS-i i hapur, Apps → API Settings → Connect. Nëse është i lidhur, çelësi është i një lidhjeje tjetër: kopjoje përsëri.")
        : code is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden
            ? new(LinkState.BadKey, "MIDAS nuk e pranoi çelësin (ka ndryshuar ose ka skaduar): te MIDAS-i, Apps → API Settings, kopjo MAPI-Key dhe ngjite te dritarja \"Lidhjet\".")
        : null;

    /// <summary>Provon çelësin: njësitë dhe emri i projektit të hapur te MIDAS. Asgjë nuk ndryshon te modeli.</summary>
    public static async Task<Link> PingAsync(string key, string? baseUrl = null, HttpMessageHandler? handler = null, CancellationToken ct = default)
    {
        try
        {
            using var http = Client(key, baseUrl, TimeSpan.FromSeconds(30), handler);
            var resp = await http.GetAsync("db/UNIT", ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
                return Refused(resp.StatusCode, body) ?? new(LinkState.Other, $"MIDAS u përgjigj me gabim {(int)resp.StatusCode}. Kontrollo adresën dhe që modeli është i hapur.");
            string name = "";
            try
            {
                var pj = await http.GetAsync("db/PJCF", ct);
                if (pj.IsSuccessStatusCode && JsonDocument.Parse(await pj.Content.ReadAsStringAsync(ct)).RootElement is { ValueKind: JsonValueKind.Object } root
                    && root.TryGetProperty("PJCF", out var t) && t.ValueKind == JsonValueKind.Object)
                    foreach (var row in t.EnumerateObject())
                        if (row.Value.ValueKind == JsonValueKind.Object && (Str(row.Value, "PROJECT") is { Length: > 0 } s || (s = Str(row.Value, "TITLE")).Length > 0)) { name = s; break; }
            }
            catch (JsonException) { }
            return new(LinkState.Ok, "MIDAS u përgjigj: i lidhur" + (name.Length > 0 ? $", projekti \"{name}\"." : "."));
        }
        catch (InvalidOperationException ex) { return new(LinkState.Other, ex.Message); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        { return new(LinkState.Offline, "Serveri i MIDAS-it nuk arrihet: " + (ex is TaskCanceledException ? "nuk u përgjigj për 30 s" : ex.GetBaseException().Message) + ". Kontrollo internetin dhe adresën."); }
    }

    /// <summary>
    /// Forcat në skajet e kolonave (elementet BEAM vertikale) për kombinimet e projektimit të betonit (LCOM-CONC, "…(CBC)") ose,
    /// kur s'ka, për kombinimet e përgjithshme (LCOM-GEN, "…(CB)"): POST post/table, TABLE_TYPE BEAMFORCE, PartI/PartJ, kN dhe m.
    /// Provohet së pari pa emra ngarkimesh (të gjitha), pastaj me emrat e kombinimeve. Kthen numrin e rreshtave.
    /// </summary>
    static async Task<int> PullForcesAsync(HttpClient http, string rawDir, CancellationToken ct)
    {
        var raw = ReadDir(rawDir);
        var ids = ColumnElementIds(raw);
        if (ids.Count == 0) return 0;
        var conc = ComboNames(raw, "LCOM-CONC");
        var gen = ComboNames(raw, "LCOM-GEN");
        List<JsonElement>? head = null;
        var rows = new List<JsonElement>();
        async Task<bool> Ask(IReadOnlyList<int> keys, IReadOnlyList<string>? loads)
        {
            var arg = new Dictionary<string, object?>
            {
                ["TABLE_NAME"] = "VK", ["TABLE_TYPE"] = "BEAMFORCE",
                ["UNIT"] = new Dictionary<string, string> { ["FORCE"] = "kN", ["DIST"] = "m" },
                ["STYLES"] = new Dictionary<string, object> { ["FORMAT"] = "Fixed", ["PLACE"] = 6 },
                ["NODE_ELEMS"] = new Dictionary<string, object> { ["KEYS"] = keys },
                ["PARTS"] = new[] { "PartI", "PartJ" },
            };
            if (loads is not null) arg["LOAD_CASE_NAMES"] = loads;
            var json = JsonSerializer.Serialize(new Dictionary<string, object> { ["Argument"] = arg });
            using var resp = await http.PostAsync("post/table", new StringContent(json, System.Text.Encoding.UTF8, "application/json"), ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode) return false;
            using var doc = JsonDocument.Parse(body);
            bool any = false;
            foreach (var t in doc.RootElement.EnumerateObject())
            {
                if (Prop(t.Value, "HEAD") is not { ValueKind: JsonValueKind.Array } h || Prop(t.Value, "DATA") is not { ValueKind: JsonValueKind.Array } d) continue;
                head ??= h.EnumerateArray().Select(x => x.Clone()).ToList();
                foreach (var row in d.EnumerateArray()) rows.Add(row.Clone());
                any = true;
            }
            return any;
        }
        var chunks = ids.Chunk(250).ToList();
        bool ok = true;
        foreach (var c in chunks) ok &= await Ask(c, null);
        bool useful = rows.Any(r => IsCombo(LoadOf(head, r)));
        if (!ok || !useful)
        {
            // pa emra nuk u dha (ose dha vetëm rastet e thjeshta): kërkohen kombinimet një nga një, me mbështjellëset max/min
            rows.Clear();
            var names = conc.Count > 0 ? conc.Select(n => (n, "CBC")).ToList() : gen.Select(n => (n, "CB")).ToList();
            foreach (var (n, tag) in names)
                foreach (var c in chunks)
                    if (!await Ask(c, new[] { $"{n}({tag})" }))
                        await Ask(c, new[] { $"{n}({tag}:max)", $"{n}({tag}:min)" });
        }
        if (head is null || rows.Count == 0) return 0;
        var outDoc = new Dictionary<string, object>
        {
            [ForcesKey] = new Dictionary<string, object> { ["FORCE"] = "kN", ["DIST"] = "m", ["HEAD"] = head, ["DATA"] = rows },
        };
        await File.WriteAllTextAsync(Path.Combine(rawDir, ForcesFile), JsonSerializer.Serialize(outDoc), ct);
        return rows.Count;
    }

    static string LoadOf(List<JsonElement>? head, JsonElement row)
    {
        if (head is null) return "";
        int i = head.FindIndex(h => h.ToString().Equals("Load", StringComparison.OrdinalIgnoreCase));
        var cells = row.EnumerateArray().ToList();
        return i >= 0 && i < cells.Count ? cells[i].ToString() : "";
    }

    /// <summary>Emri i ngarkimit është kombinim: "…(CBC)", "…(CB)", me ose pa ":max"/":min".</summary>
    static bool IsCombo(string load)
    {
        var u = load.ToUpperInvariant().Replace(" ", "");
        return u.EndsWith("(CBC)") || u.EndsWith("(CBC:MAX)") || u.EndsWith("(CBC:MIN)")
            || u.EndsWith("(CB)") || u.EndsWith("(CB:MAX)") || u.EndsWith("(CB:MIN)");
    }

    /// <summary>Elementet BEAM vertikale (kolonat) të modelit.</summary>
    static List<int> ColumnElementIds(Raw raw)
    {
        var res = new List<int>();
        if (!raw.Db.TryGetValue("NODE", out var nj) || !raw.Db.TryGetValue("ELEM", out var ej)) return res;
        var nodes = new Dictionary<int, P3>();
        foreach (var n in nj.EnumerateObject())
            if (int.TryParse(n.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var k)) nodes[k] = new P3(Num(n.Value, "X"), Num(n.Value, "Y"), Num(n.Value, "Z"));
        foreach (var e in ej.EnumerateObject())
        {
            if (!int.TryParse(e.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)) continue;
            if (Str(e.Value, "TYPE").ToUpperInvariant() != "BEAM") continue;
            var nid = Prop(e.Value, "NODE") is { ValueKind: JsonValueKind.Array } na ? na.EnumerateArray().Select(x => x.GetInt32()).Where(x => x > 0).ToList() : new();
            if (nid.Count < 2 || !nodes.TryGetValue(nid[0], out var a) || !nodes.TryGetValue(nid[1], out var b)) continue;
            var d = b - a;
            if (Math.Abs(d.Z) > 3 * Math.Max(Math.Abs(d.X), Math.Abs(d.Y))) res.Add(id);
        }
        return res;
    }

    /// <summary>Emrat e kombinimeve aktive të një tabele LCOM.</summary>
    static List<string> ComboNames(Raw raw, string table)
    {
        var res = new List<string>();
        if (!raw.Db.TryGetValue(table, out var t)) return res;
        foreach (var c in t.EnumerateObject())
        {
            if (c.Value.ValueKind != JsonValueKind.Object) continue;
            var name = Str(c.Value, "NAME");
            var act = Str(c.Value, "ACTIVE").ToUpperInvariant();
            if (name.Length > 0 && act is not ("INACTIVE" or "NONE")) res.Add(name);
        }
        return res;
    }

    /// <summary>
    /// Kombinimet me sizëm: përmbajnë spektër reagimi (ANAL "RS"), rast statik të tipit E (STLD) ose emër sizmik (EX, EY, RX, RY, EQ),
    /// ose një kombinim tjetër sizmik.
    /// </summary>
    static HashSet<string> SeismicCombos(Raw raw)
    {
        var eq = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (raw.Db.TryGetValue("STLD", out var sl))
            foreach (var c in sl.EnumerateObject())
                if (c.Value.ValueKind == JsonValueKind.Object && Str(c.Value, "TYPE").ToUpperInvariant() is "E" or "EQ" or "EARTHQUAKE")
                    eq.Add(Str(c.Value, "NAME"));
        static bool SeisName(string n)
        {
            var u = n.ToUpperInvariant();
            return u.Contains("EQ") || u.Contains("SEIS") || System.Text.RegularExpressions.Regex.IsMatch(u, @"(^|[^A-Z])(E|R|RS|S)[XY]");
        }
        var combos = new Dictionary<string, List<(string Anal, string Name)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var table in new[] { "LCOM-GEN", "LCOM-CONC" })
            if (raw.Db.TryGetValue(table, out var t))
                foreach (var c in t.EnumerateObject())
                {
                    if (c.Value.ValueKind != JsonValueKind.Object) continue;
                    var list = new List<(string, string)>();
                    if (Prop(c.Value, "vCOMB") is { ValueKind: JsonValueKind.Array } v)
                        foreach (var x in v.EnumerateArray()) list.Add((Str(x, "ANAL").ToUpperInvariant(), Str(x, "LCNAME")));
                    combos[Str(c.Value, "NAME")] = list;
                }
        var res = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var (name, parts) in combos)
            {
                if (res.Contains(name)) continue;
                bool s = parts.Any(q => q.Anal == "RS" || q.Anal == "ST" && (eq.Contains(q.Name) || eq.Count == 0 && SeisName(q.Name))
                                        || q.Anal.StartsWith("CB") && res.Contains(q.Name));
                if (s) { res.Add(name); changed = true; }
            }
        }
        return res;
    }

    public static string? ApiKey(string? envFile)
    {
        var v = Environment.GetEnvironmentVariable("MAPI_KEY");
        if (!string.IsNullOrWhiteSpace(v)) return v.Trim();
        return KeyIn(envFile);
    }

    /// <summary>
    /// Çelësi i MIDAS-it nga një skedar .env / keys.txt, ose null. Pranon "MAPI_KEY=…", "MAPI-Key: …",
    /// "export MAPI_KEY=…", "$env:MAPI_KEY = '…'", "set MAPI_KEY=…", thonjëzat, BOM-in dhe komentet #.
    /// Emri: MAPI_KEY, MIDAS_API_KEY, MIDAS_KEY ose API_KEY (vetëm te .env). Çelësi nuk shkruhet asgjëkundi.
    /// </summary>
    public static string? KeyIn(string? file)
    {
        if (file is null || !File.Exists(file)) return null;
        string[] lines;
        try { lines = File.ReadAllLines(file); } catch { return null; }
        bool env = Path.GetFileName(file).StartsWith(".env", StringComparison.OrdinalIgnoreCase)
                   || Path.GetExtension(file).Equals(".env", StringComparison.OrdinalIgnoreCase);
        foreach (var raw in lines)
        {
            var line = raw.Trim().TrimStart('\uFEFF').Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            foreach (var pre in new[] { "export ", "set ", "$env:" })
                if (line.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) line = line[pre.Length..].TrimStart();
            int i = line.IndexOfAny(new[] { '=', ':' });
            if (i <= 0) continue;
            var k = new string(line[..i].Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
            bool ok = k is "MAPIKEY" or "MIDASAPIKEY" or "MIDASKEY" or "MIDASMAPIKEY" || (env && k == "APIKEY");
            if (!ok) continue;
            var val = line[(i + 1)..].Trim();
            if (val.Length > 1 && (val[0] == '"' || val[0] == '\'') && val.IndexOf(val[0], 1) is var q and > 0) val = val[1..q];
            else { int h = val.IndexOf(" #", StringComparison.Ordinal); if (h >= 0) val = val[..h]; }
            val = val.Trim().Trim('"', '\'');
            if (val.Length > 0) return val;
        }
        return null;
    }

    /// <summary>
    /// I pari nga skedarët e dhënë që ka çelës MIDAS-i (rendi ruhet), ose null. Variabli MAPI_KEY i mjedisit ka përparësi:
    /// atëherë kthehet "" (s'ka nevojë për skedar).
    /// </summary>
    public static string? KeyFile(IEnumerable<string?> candidates)
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MAPI_KEY"))) return "";
        foreach (var c in candidates)
            if (KeyIn(c) is not null) return c;
        return null;
    }

    /// <summary>Data e tabelave (NODE/ELEM) dhe emri i projektit nga PJCF, për t'u treguar kur ngarkohen.</summary>
    public static string Stamp(string rawDir)
    {
        var parts = new List<string>();
        var files = Directory.EnumerateFiles(rawDir, "*.json", SearchOption.TopDirectoryOnly).ToList();
        if (files.Count > 0)
            parts.Add("tabelat e " + files.Max(File.GetLastWriteTime).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture));
        if (ReadDir(rawDir).Db.TryGetValue("PJCF", out var pj))
            foreach (var e in pj.EnumerateObject())
            {
                if (e.Value.ValueKind != JsonValueKind.Object) continue;
                var name = Str(e.Value, "PROJECT");
                if (name.Length == 0) name = Str(e.Value, "TITLE");
                if (name.Length > 0) parts.Add($"modeli \"{name}\"");
                break;
            }
        return string.Join(", ", parts);
    }

    // ------------------------------------------------------------------ leximi

    sealed class Raw
    {
        public Dictionary<string, JsonElement> Db { get; } = new();
        public List<JsonElement> Others { get; } = new();
        /// <summary>Tabelat e forcave të elementeve (HEAD me Load dhe Moment-y): FORCAT_KOLONAT.json ose eksport i MIDAS-it.</summary>
        public List<JsonElement> Forces { get; } = new();
    }

    static bool IsForceTable(JsonElement t) =>
        Prop(t, "HEAD") is { ValueKind: JsonValueKind.Array } h
        && h.EnumerateArray().Any(x => Key(x.ToString()) == "LOAD") && h.EnumerateArray().Any(x => Key(x.ToString()) == "MOMENTY");

    internal static string Key(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    static Raw ReadDir(string rawDir, bool settle = true)
    {
        if (settle) MidasFolder.Settle(rawDir);
        var raw = new Raw();
        foreach (var f in Directory.EnumerateFiles(rawDir, "*.json", SearchOption.TopDirectoryOnly))
        {
            JsonDocument doc;
            try { doc = JsonDocument.Parse(File.ReadAllText(f), new JsonDocumentOptions { AllowTrailingCommas = true }); }
            catch (JsonException) { continue; }
            var root = doc.RootElement;
            bool used = false;
            if (root.ValueKind == JsonValueKind.Object)
                foreach (var p in root.EnumerateObject())
                    if (DbTables.Contains(p.Name.ToUpperInvariant()) && p.Value.ValueKind == JsonValueKind.Object)
                    { raw.Db[p.Name.ToUpperInvariant()] = p.Value; used = true; }
            if (!used && root.ValueKind == JsonValueKind.Object)
                foreach (var p in root.EnumerateObject())
                    if (IsForceTable(p.Value)) { raw.Forces.Add(p.Value); used = true; }
            if (!used) raw.Others.Add(root);
        }
        return raw;
    }

    static double Num(JsonElement o, string name, double def = 0)
    {
        foreach (var p in o.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                return p.Value.ValueKind switch
                {
                    JsonValueKind.Number => p.Value.GetDouble(),
                    JsonValueKind.String when double.TryParse(p.Value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) => v,
                    _ => def,
                };
        return def;
    }

    internal static string Str(JsonElement o, string name)
    {
        foreach (var p in o.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                return p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() ?? "" : p.Value.ToString();
        return "";
    }

    internal static JsonElement? Prop(JsonElement o, string name)
    {
        if (o.ValueKind != JsonValueKind.Object) return null;
        foreach (var p in o.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p.Value;
        return null;
    }

    /// <summary>Faktori i njësisë së gjatësisë → mm.</summary>
    static double LenFactor(Raw raw)
    {
        if (!raw.Db.TryGetValue("UNIT", out var u)) return 1000;   // MIDAS: parazgjedhur m
        foreach (var r in u.EnumerateObject())
            return Str(r.Value, "DIST").ToUpperInvariant() switch
            {
                "MM" => 1, "CM" => 10, "M" => 1000, "IN" => 25.4, "FT" => 304.8, _ => 1000,
            };
        return 1000;
    }

    /// <summary>Ndërton projektin nga dosja raw/ e MIDAS-it.</summary>
    public static VkProject Load(string rawDir, List<string> log)
    {
        var raw = ReadDir(rawDir);
        if (!raw.Db.ContainsKey("NODE") || !raw.Db.ContainsKey("ELEM"))
            throw new InvalidDataException($"Në {rawDir} mungojnë NODE/ELEM të MIDAS-it.");
        double f = LenFactor(raw);
        var p = new VkProject { Source = "midas" };

        var nodes = new Dictionary<int, P3>();
        foreach (var n in raw.Db["NODE"].EnumerateObject())
            nodes[int.Parse(n.Name, CultureInfo.InvariantCulture)] = new P3(Num(n.Value, "X") * f, Num(n.Value, "Y") * f, Num(n.Value, "Z") * f);

        // seksionet DB/User: SHAPE + vSIZE (SB [H, B], SR [D], L/T [H, B, tw, tf], SOCT/STRK/SHTRK [H, B]) në njësitë e MIDAS-it
        var sect = new Dictionary<int, (string Name, double H, double B, Profile? Prof)>();
        if (raw.Db.TryGetValue("SECT", out var sj))
            foreach (var s in sj.EnumerateObject())
            {
                var name = Str(s.Value, "SECT_NAME");
                var before = Prop(s.Value, "SECT_BEFORE");
                var shape = before is { } b0 ? Str(b0, "SHAPE").ToUpperInvariant() : "";
                var si = before is { } bf ? Prop(bf, "SECT_I") : null;
                var vs = si is { } sii ? Prop(sii, "vSIZE") : null;
                double[] v = vs is { ValueKind: JsonValueKind.Array } arr
                    ? arr.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Number ? x.GetDouble() * f : 0).ToArray()
                    : Array.Empty<double>();
                var (h, b, prof) = Shape(shape, v);
                if (h <= 0 || b <= 0) { (h, b) = SizeFromName(name); prof = null; }
                if (shape is not ("" or "SB" or "SR" or "L" or "T" or "SOCT" or "STRK" or "SHTRK"))
                    log.Add($"MIDAS: seksioni '{name}' me formë {shape} – u mor si drejtkëndësh {h:0}x{b:0}.");
                if (prof is { } && before is { } bo && Str(bo, "OFFSET_PT") is { Length: > 0 } off && off.ToUpperInvariant() != "CC")
                    log.Add($"MIDAS: seksioni '{name}' ka offset {off} – profili u vendos me qendër të rëndesës te nyja (kontrollo).");
                sect[int.Parse(s.Name, CultureInfo.InvariantCulture)] = (name, h, b, prof);
            }

        var thik = new Dictionary<int, double>();
        if (raw.Db.TryGetValue("THIK", out var tj))
            foreach (var t in tj.EnumerateObject())
                thik[int.Parse(t.Name, CultureInfo.InvariantCulture)] = Num(t.Value, "T_IN") * f;

        if (raw.Db.TryGetValue("MATL", out var mj))
            foreach (var m in mj.EnumerateObject())
                if (Str(m.Value, "TYPE").ToUpperInvariant().StartsWith("CONC") && Str(m.Value, "NAME") is { Length: > 0 } nm)
                { p.Info.Concrete = nm; break; }

        if (raw.Db.TryGetValue("STOR", out var stj))
            foreach (var s in stj.EnumerateObject())
                p.Levels.Add(new Level { Name = Str(s.Value, "STORY_NAME"), Elev = Num(s.Value, "STORY_LEVEL") * f });
        p.Levels.Sort((a, b) => a.Elev.CompareTo(b.Elev));

        // elementet
        var colPieces = new List<(int Id, P3 A, P3 B, int Sect, double Angle)>();
        var upward = new Dictionary<int, bool>();    // nyja I poshtë (true) apo lart
        foreach (var e in raw.Db["ELEM"].EnumerateObject())
        {
            int id = int.Parse(e.Name, CultureInfo.InvariantCulture);
            var type = Str(e.Value, "TYPE").ToUpperInvariant();
            var nid = Prop(e.Value, "NODE") is { ValueKind: JsonValueKind.Array } na
                ? na.EnumerateArray().Select(x => x.GetInt32()).Where(x => x > 0).ToList() : new List<int>();
            if (nid.Any(x => !nodes.ContainsKey(x))) continue;
            int sid = (int)Num(e.Value, "SECT");
            double ang = Num(e.Value, "ANGLE") * Math.PI / 180;
            if (type == "BEAM" && nid.Count >= 2)
            {
                var a = nodes[nid[0]]; var b = nodes[nid[1]];
                var dlt = b - a;
                bool vertical = Math.Abs(dlt.Z) > 3 * Math.Max(Math.Abs(dlt.X), Math.Abs(dlt.Y));
                sect.TryGetValue(sid, out var sc);
                if (vertical) { colPieces.Add((id, dlt.Z > 0 ? a : b, dlt.Z > 0 ? b : a, sid, ang)); upward[id] = dlt.Z > 0; }
                else if (Math.Abs(dlt.Z) < 50)
                    p.Elements.Add(new Element
                    {
                        Id = "M" + id, Cat = Cat.Beam, Type = sc.Name, B = sc.B, H = sc.H, P1 = a, P2 = b, MidasIds = { id },
                    });
            }
            else if (type == "WALL" && nid.Count >= 4)
            {
                var pts = nid.Take(4).Select(x => nodes[x]).OrderBy(q => q.Z).ToList();
                var a = pts[0]; var b = pts[1];
                double top = pts.Max(q => q.Z);
                thik.TryGetValue((int)Num(e.Value, "SECT"), out var t);
                p.Elements.Add(new Element
                {
                    Id = "M" + id, Cat = Cat.Wall, B = t > 0 ? t : 250, H = top - a.Z, P1 = a, P2 = b with { Z = a.Z }, MidasIds = { id },
                });
            }
        }

        // kolonat: bashko copat e njëpasnjëshme deri te niveli i katit
        var levelZ = p.Levels.Select(l => l.Elev).ToList();
        bool AtLevel(double z) => levelZ.Count == 0 || levelZ.Any(l => Math.Abs(l - z) <= 50);
        foreach (var grp in colPieces.GroupBy(c => (Math.Round(c.A.X / 50), Math.Round(c.A.Y / 50))))
        {
            var list = grp.OrderBy(c => c.A.Z).ToList();
            int i = 0;
            while (i < list.Count)
            {
                var first = list[i]; var cur = first; var ids = new List<int> { first.Id };
                while (!AtLevel(cur.B.Z) && i + 1 < list.Count && Math.Abs(list[i + 1].A.Z - cur.B.Z) < 10 && list[i + 1].Sect == first.Sect)
                { i++; cur = list[i]; ids.Add(cur.Id); }
                sect.TryGetValue(first.Sect, out var sc);
                // MIDAS (β=0, element vertikal): z lokal ∥ X global → H sipas X, B sipas Y. Kontrollo orientimin te VENDNDODHJA.
                var col = new Element
                {
                    Id = "M" + first.Id, Cat = Cat.Column, Type = sc.Name, B = sc.H, H = sc.B, Profile = sc.Prof,
                    P1 = first.A, P2 = cur.B, Angle = first.Angle, MidasIds = ids,
                    BaseLevel = p.LevelAt(first.A.Z, 50)?.Name ?? "", TopLevel = p.LevelAt(cur.B.Z, 50)?.Name ?? "",
                };
                if (col.B <= 0 || col.H <= 0) { log.Add($"Kolona M{first.Id}: seksioni '{sc.Name}' pa përmasa – u kalua."); }
                else p.Elements.Add(col);
                i++;
            }
        }

        ApplyDesign(p, raw.Others, log, ForceFactor(raw));
        ApplyForces(p, raw, upward, log);
        if (p.Of(Cat.Column).Any() && p.Of(Cat.Column).All(c => c.Req is null)) log.Add(NoForces);
        if (p.Grids.Count == 0) p.Grids.AddRange(GridsFromColumns(p));
        var stamp = Stamp(rawDir);
        log.Add($"MIDAS: {p.Of(Cat.Column).Count()} kolona, {p.Of(Cat.Beam).Count()} trarë, {p.Of(Cat.Wall).Count()} mure, {p.Levels.Count} kate" +
                (stamp.Length > 0 ? $" ({stamp})." : "."));
        return p;
    }

    /// <summary>
    /// Forma e seksionit MIDAS (DB/User) → (H, B, profili). Seksioni vizatohet në (y, z) lokale; për kolonë vertikale
    /// me β = 0 aksi z lokal ∥ X global dhe y lokal ∥ −Y global, prandaj profili (u, v) = (z, −y). Origjina = qendra
    /// e rëndesës (offset CC, si zakonisht te kolonat). SB nuk ka profil (drejtkëndësh B × H).
    /// </summary>
    public static (double H, double B, Profile? Prof) Shape(string shape, IReadOnlyList<double> v)
    {
        double V(int i) => i < v.Count ? v[i] : 0;
        double h = V(0), b = V(1);
        Profile Poly(IEnumerable<(double Y, double Z)> yz)
        {
            var pts = yz.Select(q => new P2(q.Z, -q.Y)).ToList();
            var c = Geo.Centroid(Geo.Area(pts) < 0 ? Enumerable.Reverse(pts).ToList() : pts);
            return new Profile { Kind = ShapeKind.Polygon, Outline = pts.Select(p => p - c).ToList() };
        }
        IEnumerable<(double, double)> Arc(double cy, double cz, double r, double a0, double a1, int n) =>
            Enumerable.Range(0, n + 1).Select(k => { double t = a0 + (a1 - a0) * k / n; return (cy + r * Math.Cos(t), cz + r * Math.Sin(t)); });
        switch (shape)
        {
            case "SR":
                return h > 0 ? (h, h, new Profile { Kind = ShapeKind.Circle, D = h }) : (0, 0, null);
            case "L" when h > 0 && b > 0 && V(2) > 0 && V(3) > 0:
            {
                double tw = V(2), tf = V(3);   // krahu vertikal (z) me trashësi tw, krahu horizontal (y) me trashësi tf
                return (h, b, Poly(new (double, double)[] { (0, 0), (b, 0), (b, tf), (tw, tf), (tw, h), (0, h) }));
            }
            case "T" when h > 0 && b > 0 && V(2) > 0 && V(3) > 0:
            {
                double tw = V(2), tf = V(3);   // fllanxha sipër (gjerësi B, trashësi tf), brinja poshtë (tw)
                return (h, b, Poly(new (double, double)[]
                {
                    (-tw / 2, 0), (tw / 2, 0), (tw / 2, h - tf), (b / 2, h - tf), (b / 2, h), (-b / 2, h), (-b / 2, h - tf), (-tw / 2, h - tf),
                }));
            }
            case "SOCT" when h > 0 && b > 0:
            {
                double c = (1 - 1 / Math.Sqrt(2)) * Math.Min(h, b);   // tetëkëndësh i rregullt i brendashkruar në B × H
                double y = b / 2, z = h / 2;
                return (h, b, Poly(new (double, double)[]
                {
                    (-y + c, -z), (y - c, -z), (y, -z + c), (y, z - c), (y - c, z), (-y + c, z), (-y, z - c), (-y, -z + c),
                }));
            }
            case "STRK" when h > 0 && b > 0 && Math.Abs(h - b) > 1:
            {
                // pistë: drejtkëndësh me gjysmërrathë në skajet e anës së gjatë
                var pts = new List<(double, double)>();
                if (b > h)
                {
                    double r = h / 2, a = b / 2 - r;
                    pts.AddRange(Arc(a, 0, r, -Math.PI / 2, Math.PI / 2, 12));
                    pts.AddRange(Arc(-a, 0, r, Math.PI / 2, 3 * Math.PI / 2, 12));
                }
                else
                {
                    double r = b / 2, a = h / 2 - r;
                    pts.AddRange(Arc(0, a, r, 0, Math.PI, 12));
                    pts.AddRange(Arc(0, -a, r, Math.PI, 2 * Math.PI, 12));
                }
                return (h, b, Poly(pts));
            }
            case "STRK" when h > 0:
                return (h, h, new Profile { Kind = ShapeKind.Circle, D = h });
            case "SHTRK" when h > 0 && b > 0:
            {
                // gjysmë-piste: një skaj i rrumbullakët (sipas anës së gjatë), tjetri i drejtë
                var pts = new List<(double, double)>();
                if (b >= h)
                {
                    double r = h / 2, a = b / 2 - r;
                    pts.AddRange(Arc(a, 0, r, -Math.PI / 2, Math.PI / 2, 12));
                    pts.Add((-b / 2, h / 2)); pts.Add((-b / 2, -h / 2));
                }
                else
                {
                    double r = b / 2, a = h / 2 - r;
                    pts.AddRange(Arc(0, a, r, 0, Math.PI, 12));
                    pts.Add((-b / 2, -h / 2)); pts.Add((b / 2, -h / 2));
                }
                return (h, b, Poly(pts));
            }
            default:
                return (h, b, null);
        }
    }

    /// <summary>"K 40x60", "C40X60", "40/60" → (H=600, B=400) në mm.</summary>
    public static (double H, double B) SizeFromName(string name)
    {
        var m = System.Text.RegularExpressions.Regex.Match(name, @"(\d+(?:[.,]\d+)?)\s*[xX/×]\s*(\d+(?:[.,]\d+)?)");
        if (!m.Success) return (0, 0);
        double a = double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
        double b = double.Parse(m.Groups[2].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
        double k = Math.Max(a, b) < 10 ? 1000 : Math.Max(a, b) < 300 ? 10 : 1;   // m / cm / mm
        return (b * k, a * k);
    }

    // ------------------------------------------------------------------ As,nev

    /// <summary>
    /// Kërkon në tabelat e tjera (p.sh. DESIGN_CD-TABLE.json) rreshta me MEMB/ELEM dhe Ast/As,
    /// qoftë si {HEAD,DATA}, qoftë si listë objektesh. Vendos te kolonat Req.AsLong (mm²) dhe,
    /// kur tabela ka kolonë force aksiale (N_Ed, Pu, Axial, Fx, N), Req.NEd / NEdMin (kN, shtypja pozitive).
    /// </summary>
    static void ApplyDesign(VkProject p, List<JsonElement> tables, List<string> log, double kN = 1)
    {
        var req = new Dictionary<int, Row>();
        foreach (var t in tables) Walk(t, req);
        if (req.Count == 0) return;
        int n = 0, nn = 0;
        foreach (var c in p.Of(Cat.Column))
        {
            var rows = c.MidasIds.Where(req.ContainsKey).Select(id => req[id]).ToList();
            double v = rows.Select(x => x.As).DefaultIfEmpty(0).Max();
            double nmax = rows.Where(x => x.HasN).Select(x => x.NMax).DefaultIfEmpty(0).Max() * kN;
            double nmin = rows.Where(x => x.HasN).Select(x => x.NMin).DefaultIfEmpty(0).Min() * kN;
            if (v <= 0 && nmax <= 0) continue;
            c.Req = new Requirement { AsLong = Math.Round(v), NEd = Math.Round(Math.Max(nmax, 0)), NEdMin = Math.Round(nmin), Source = "MIDAS" };
            if (v > 0) n++;
            if (nmax > 0) nn++;
        }
        log.Add($"MIDAS: As,nev për {n} kolona" + (nn > 0 ? $", NEd për {nn}." : " (pa forcë aksiale – νd dhe α·ωwd nuk kontrollohen)."));
    }

    /// <summary>
    /// Forcat e kolonave nga tabelat BEAMFORCE: për çdo kombinim (CBC, përndryshe CB) skaji i poshtëm dhe i sipërm i katit
    /// (copa e parë/e fundit e kolonës, sipas drejtimit I → J). N = −Axial (MIDAS: tërheqja pozitive), Mb = Moment-y, Mh = Moment-z,
    /// Vb = Shear-z, Vh = Shear-y (kolona vertikale me β: z lokal ∥ b, y lokal ∥ h, si te seksioni).
    /// </summary>
    static void ApplyForces(VkProject p, Raw raw, Dictionary<int, bool> upward, List<string> log)
    {
        if (raw.Forces.Count == 0) return;
        var seis = SeismicCombos(raw);
        // (elementi, ngarkimi, pjesa) → rreshti
        var map = new Dictionary<(int, string, string), (double N, double Vy, double Vz, double My, double Mz)>();
        var loads = new HashSet<string>();
        foreach (var t in raw.Forces)
        {
            double kf = Str(t, "FORCE").ToUpperInvariant() switch { "N" => 0.001, "MN" => 1000, "TONF" => 9.80665, "KGF" => 0.00980665, _ => 1 };
            double lf = Str(t, "DIST").ToUpperInvariant() switch { "MM" => 0.001, "CM" => 0.01, _ => 1 };
            var head = Prop(t, "HEAD")!.Value.EnumerateArray().Select(x => Key(x.ToString())).ToList();
            int iE = head.FindIndex(h => h is "ELEM" or "ELEMENT"), iL = head.IndexOf("LOAD"), iP = head.IndexOf("PART"),
                iN = head.IndexOf("AXIAL"), iVy = head.IndexOf("SHEARY"), iVz = head.IndexOf("SHEARZ"), iMy = head.IndexOf("MOMENTY"), iMz = head.IndexOf("MOMENTZ");
            if (iE < 0 || iL < 0 || iP < 0 || iN < 0 || iMy < 0 || iMz < 0 || Prop(t, "DATA") is not { ValueKind: JsonValueKind.Array } data) continue;
            foreach (var row in data.EnumerateArray())
            {
                var c = row.EnumerateArray().ToList();
                double V(int i) => i >= 0 && i < c.Count ? Cell(c[i]) : 0;
                if (c.Count <= Math.Max(iE, Math.Max(iL, iP))) continue;
                int e = (int)V(iE);
                string load = c[iL].ToString().Trim(), part = Key(c[iP].ToString());
                part = part.Contains('J') ? "J" : part.Contains('I') ? "I" : part;
                map[(e, load, part)] = (V(iN) * kf, V(iVy) * kf, V(iVz) * kf, V(iMy) * kf * lf, V(iMz) * kf * lf);
                loads.Add(load);
            }
        }
        static string Tag(string l) { var u = l.ToUpperInvariant().Replace(" ", ""); int i = u.LastIndexOf('('); return i >= 0 ? u[(i + 1)..].TrimEnd(')').Split(':')[0] : ""; }
        var use = loads.Where(l => Tag(l) == "CBC").ToList();
        if (use.Count == 0) use = loads.Where(l => Tag(l) == "CB").ToList();
        if (use.Count == 0) { log.Add("MIDAS: tabela e forcave nuk ka kombinime (CBC/CB) – analiza e kolonave nuk bëhet."); return; }
        static string Name(string l) { int i = l.IndexOf('('); return i > 0 ? l[..i].Trim() : l; }
        int n = 0;
        foreach (var col in p.Of(Cat.Column))
        {
            if (col.MidasIds.Count == 0) continue;
            int first = col.MidasIds[0], last = col.MidasIds[^1];
            string pb = upward.GetValueOrDefault(first, true) ? "I" : "J", pt = upward.GetValueOrDefault(last, true) ? "J" : "I";
            var list = new List<Rules.ColumnForce>();
            foreach (var l in use)
            {
                bool s = seis.Contains(Name(l)) || l.Contains(":max", StringComparison.OrdinalIgnoreCase) || l.Contains(":min", StringComparison.OrdinalIgnoreCase);
                foreach (var (id, part, end) in new[] { (first, pb, "I"), (last, pt, "J") })
                    if (map.TryGetValue((id, l, part), out var f))
                        list.Add(new Rules.ColumnForce { Combo = l, End = end, N = -f.N, Mb = f.My, Mh = f.Mz, Vb = f.Vz, Vh = f.Vy, Seismic = s });
            }
            if (list.Count == 0) continue;
            col.Req ??= new Requirement { Source = "MIDAS" };
            col.Req.Forces = list;
            // νd nga kombinimet sizmike (EC8); pa to, nga të gjitha
            var sei = list.Where(f => f.Seismic).ToList();
            var sl = sei.Count > 0 ? sei : list;
            col.Req.NEd = Math.Round(Math.Max(0, sl.Max(f => f.N)));
            col.Req.NEdMin = Math.Round(sl.Min(f => f.N));
            n++;
        }
        log.Add($"MIDAS: forcat e {use.Select(Name).Distinct().Count()} kombinimeve për {n} kolona – pluginu i projekton vetë (EC2/EC8).");
    }

    /// <summary>Rreshti i projektimit të një elementi: As (mm²) dhe shtypja max/min (në njësinë e MIDAS-it).</summary>
    sealed class Row { public double As; public double NMax = double.MinValue; public double NMin = double.MaxValue; public bool HasN; }

    static void Walk(JsonElement e, Dictionary<int, Row> req)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            var head = Prop(e, "HEAD"); var data = Prop(e, "DATA");
            if (head is { ValueKind: JsonValueKind.Array } h && data is { ValueKind: JsonValueKind.Array } d)
            {
                var names = h.EnumerateArray().Select(x => x.ToString()).ToList();
                int im = names.FindIndex(IsMemb), ia = names.FindIndex(IsAst), iN = names.FindIndex(IsAxial);
                if (im >= 0 && (ia >= 0 || iN >= 0))
                    foreach (var row in d.EnumerateArray())
                    {
                        var cells = row.EnumerateArray().ToList();
                        if (cells.Count <= Math.Max(im, Math.Max(ia, iN))) continue;
                        Put(req, Cell(cells[im]), ia >= 0 ? Cell(cells[ia]) : 0, ia >= 0 ? names[ia] : "",
                            iN >= 0 ? Cell(cells[iN]) : (double?)null, iN >= 0 ? names[iN] : "");
                    }
                return;
            }
            string? mk = null, ak = null, nk = null;
            foreach (var pr in e.EnumerateObject())
            {
                if (IsMemb(pr.Name)) mk = pr.Name;
                else if (IsAst(pr.Name)) ak = pr.Name;
                else if (IsAxial(pr.Name)) nk = pr.Name;
            }
            if (mk is not null && (ak is not null || nk is not null))
            {
                Put(req, Num(e, mk), ak is null ? 0 : Num(e, ak), ak ?? "", nk is null ? null : Num(e, nk), nk ?? "");
                return;
            }
            foreach (var pr in e.EnumerateObject()) Walk(pr.Value, req);
        }
        else if (e.ValueKind == JsonValueKind.Array)
            foreach (var x in e.EnumerateArray()) Walk(x, req);
    }

    static bool IsMemb(string s) { var u = s.Trim().ToUpperInvariant(); return u is "MEMB" or "MEMBER" or "ELEM" or "ELEMENT" or "ELEM ID"; }
    static bool IsAst(string s) { var u = s.Trim().ToUpperInvariant().Replace(" ", ""); return u.StartsWith("AST") || u is "AS" or "AS_REQ" or "ASREQ" or "AS,REQ"; }
    static bool IsAxial(string s)
    {
        var u = s.Trim().ToUpperInvariant().Replace(" ", "").Replace("-", "_");
        return u is "N_ED" or "NED" or "N" or "PU" or "P_U" or "AXIAL" or "FX" or "N_EDMAX" or "NEDMAX" or "N(KN)" or "N_ED(KN)";
    }

    internal static double Cell(JsonElement c) => c.ValueKind switch
    {
        JsonValueKind.Number => c.GetDouble(),
        JsonValueKind.String when double.TryParse(c.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) => v,
        _ => 0,
    };

    /// <summary>
    /// Njësitë e As: &lt; 0.1 → m²; me "cm" në kokë ose &lt; 500 → cm²; përndryshe mm².
    /// N: MIDAS e jep shtypjen negative te forcat e elementeve (Axial, Fx) dhe pozitive te tabelat e projektimit (N_Ed, Pu):
    /// merret vlera absolute; shumë rreshta për element → max dhe min.
    /// </summary>
    static void Put(Dictionary<int, Row> req, double memb, double ast, string head, double? nv, string nhead)
    {
        if (memb <= 0) return;
        int id = (int)memb;
        if (!req.TryGetValue(id, out var row)) req[id] = row = new Row();
        if (ast > 0)
        {
            double mm2 = ast < 0.1 ? ast * 1e6 : head.Contains("cm", StringComparison.OrdinalIgnoreCase) || ast < 500 ? ast * 100 : ast;
            row.As = Math.Max(row.As, mm2);
        }
        if (nv is { } nval && nval != 0)
        {
            double a = Math.Abs(nval);
            row.NMax = Math.Max(row.NMax, a); row.NMin = Math.Min(row.NMin, a); row.HasN = true;
        }
    }

    /// <summary>Faktori i njësisë së forcës → kN (UNIT.FORCE).</summary>
    static double ForceFactor(Raw raw)
    {
        if (!raw.Db.TryGetValue("UNIT", out var u)) return 1;
        foreach (var r in u.EnumerateObject())
            return Str(r.Value, "FORCE").ToUpperInvariant() switch
            {
                "N" => 0.001, "KN" => 1, "MN" => 1000, "TONF" => 9.80665, "KGF" => 0.00980665, "KIPS" => 4.44822, "LBF" => 0.00444822, _ => 1,
            };
        return 1;
    }

    // ------------------------------------------------------------------ akset

    /// <summary>Akse nga pozitat e kolonave kur burimi nuk ka akse: X → 1,2,3…; Y → A,B,C…</summary>
    public static List<Grid> GridsFromColumns(VkProject p)
    {
        var cols = p.Of(Cat.Column).Select(c => c.P1.XY).ToList();
        if (cols.Count == 0) return new();
        var xs = Cluster(cols.Select(c => c.X)); var ys = Cluster(cols.Select(c => c.Y));
        double x0 = xs.Min() - 1500, x1 = xs.Max() + 1500, y0 = ys.Min() - 1500, y1 = ys.Max() + 1500;
        var g = new List<Grid>();
        for (int i = 0; i < xs.Count; i++) g.Add(new Grid { Name = (i + 1).ToString(), A = new P2(xs[i], y0), B = new P2(xs[i], y1) });
        for (int i = 0; i < ys.Count; i++) g.Add(new Grid { Name = Letter(i), A = new P2(x0, ys[i]), B = new P2(x1, ys[i]) });
        return g;
    }

    static List<double> Cluster(IEnumerable<double> v, double tol = 300)
    {
        var res = new List<double>();
        foreach (var x in v.OrderBy(x => x))
            if (res.Count == 0 || x - res[^1] > tol) res.Add(x);
        return res;
    }

    static string Letter(int i) => i < 26 ? ((char)('A' + i)).ToString() : Letter(i / 26 - 1) + (char)('A' + i % 26);
}
