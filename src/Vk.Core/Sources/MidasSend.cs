using System.Net;
using System.Text;
using System.Text.Json;
using Vk.Core.Analysis;

namespace Vk.Core.Sources;

/// <summary>Ecuria e dërgimit: hapi, sa rreshta u pranuan nga gjithsej dhe një shënim.</summary>
public sealed record MidasProgress(string Step, int Done, int Total, string Note = "");

/// <summary>Një kontroll para dërgimit, me rezultatin e vet.</summary>
public sealed record MidasCheck(bool Ok, string Text, bool Stops);

/// <summary>
/// Dërgimi i modelit te MIDAS Gen NX i hapur. Shkruan vetëm te një dokument bosh: modeli që përdoruesi ka hapur nuk preket kurrë, as nuk
/// mbyllet. Çdo tabelë pranohet nga MIDAS para se të niset tjetra, në fund numrat lexohen mbrapsht.
/// </summary>
public static class MidasSend
{
    public const string Check = "Kontrolli te MIDAS", Save = "Ruajtja e modelit", Analyse = "Analiza";

    /// <param name="Nodes">Nyjet që ka dokumenti i hapur te MIDAS.</param>
    public sealed record Open(MidasSource.LinkState State, int Nodes, int Elements, string Text) { public bool Ready => State == MidasSource.LinkState.Ok && Nodes == 0 && Elements == 0; }
    public sealed record Result(int Nodes, int Elements, string File, bool Analysed, IReadOnlyList<string> Notes);
    /// <summary>MIDAS nuk e pranoi një tabelë; modeli atje është i përgjysmuar.</summary>
    public sealed class RejectedException(string table, string text) : InvalidOperationException(text) { public string Table { get; } = table; }

    /// <summary>Tabelat që mund të mungojnë pa e prishur modelin: kombinimet e projektimit dhe katet.</summary>
    static readonly HashSet<string> Optional = new() { "/db/LCOM-CONC", "/db/STOR" };

    /// <summary>Kontrollet para dërgimit. Ato që e ndalin (Stops) janë gabime që MIDAS nuk i zgjidh dot.</summary>
    public static List<MidasCheck> Before(StructModel m)
    {
        var res = new List<MidasCheck>(); var err = m.Issues.Where(i => i.Kind == IssueKind.Error).ToList(); int ask = m.Issues.Count(i => i.Kind == IssueKind.Ask);
        res.Add(new(err.Count == 0, err.Count == 0 ? "Asnjë element i shkëputur" : $"{err.Count} {(err.Count == 1 ? "gabim" : "gabime")} te lidhjet: {err[0].Text}", true));
        if (ask > 0) res.Add(new(false, $"{ask} {(ask == 1 ? "lidhje pret" : "lidhje presin")} vendimin tënd", false));
        int twice = m.Nodes.GroupBy(n => (Math.Round(n.P.X), Math.Round(n.P.Y), Math.Round(n.P.Z))).Count(g => g.Count() > 1); res.Add(new(twice == 0, twice == 0 ? "Asnjë nyje e dyfishtë" : $"{twice} nyje të dyfishta", true));
        res.Add(new(m.Fixed.Count + m.Springs.Count > 0, m.Fixed.Count + m.Springs.Count > 0 ? "Mbështetjet poshtë janë vendosur" : "Modeli nuk ka asnjë mbështetje poshtë", true));
        var live = m.PlateLoads.Select(x => x.Plate).ToHashSet(); var bare = m.Plates.Where(x => x.Cat == Cat.Slab && !x.Skin).GroupBy(x => x.Elem).Count(g => !g.Any(x => live.Contains(x.Id))); if (m.Plates.Any(x => x.Cat == Cat.Slab && !x.Skin)) res.Add(new(bare == 0, bare == 0 ? "Çdo soletë ka ngarkesë" : $"{bare} soleta pa ngarkesë", false));
        var (vol, own) = m.WeightCheck; double d = vol > 0 ? own / vol - 1 : 0; res.Add(new(Math.Abs(d) <= 0.05, $"Pesha{(m.GroundWeight > 0 && m.ConcreteAbove > 0 ? " pa themelet" : "")}: vëllimi × 25 = {vol:0} kN, modeli {own:0} kN ({d * 100:+0.0;-0.0;0.0} %)", false)); return res;
    }

    /// <summary>Shikon dokumentin e hapur te MIDAS, pa ndryshuar asgjë.</summary>
    public static async Task<Open> LookAsync(string key, string? baseUrl = null, HttpMessageHandler? handler = null, CancellationToken ct = default)
    {
        var ping = await MidasSource.PingAsync(key, baseUrl, handler, ct); if (ping.State != MidasSource.LinkState.Ok) return new(ping.State, 0, 0, ping.Text);
        try
        {
            using var http = MidasSource.Client(key, baseUrl, TimeSpan.FromMinutes(2), handler); int n = await Count(http, "NODE", ct), e = await Count(http, "ELEM", ct);
            return new(ping.State, n, e, n + e == 0 ? "MIDAS është i lidhur dhe dokumenti është bosh." : $"Te MIDAS është hapur një model me {n:0} nyje dhe {e:0} elemente. Ai nuk preket: hap një dokument të ri (File → New Project) dhe provo përsëri.");
        }
        catch (MidasSource.RefusedException ex) { return new(ex.State, 0, 0, ex.Message); }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException || ex is TaskCanceledException && !ct.IsCancellationRequested) { return new(MidasSource.LinkState.Offline, 0, 0, "MIDAS nuk u përgjigj: " + ex.GetBaseException().Message); }
    }

    /// <summary>Sa rreshta ka një tabelë. MIDAS kthen {"message":""} kur tabela është bosh.</summary>
    static async Task<int> Count(HttpClient http, string table, CancellationToken ct)
    {
        var r = await http.GetAsync("db/" + table, ct); var body = await r.Content.ReadAsStringAsync(ct); if (MidasSource.Refused(r.StatusCode, body) is { } why) throw new MidasSource.RefusedException(why);
        // një përgjigje që nuk kuptohet nuk merret kurrë si "bosh": përndryshe do të shkruhej mbi një model të hapur
        using var doc = JsonDocument.Parse(body); var root = doc.RootElement; if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(table, out var t) && t.ValueKind == JsonValueKind.Object) return t.EnumerateObject().Count();
        if (r.IsSuccessStatusCode && root.ValueKind == JsonValueKind.Object && (!root.EnumerateObject().Any() || root.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String && m.GetString()!.Length == 0)) return 0;
        throw new InvalidOperationException($"tabela {table} nuk u lexua ({Message(body) ?? "gabim " + (int)r.StatusCode})");
    }

    internal static string? Message(string body)
    {
        try { using var d = JsonDocument.Parse(body); if (d.RootElement.ValueKind == JsonValueKind.Object && d.RootElement.TryGetProperty("error", out var e)) return e.ValueKind == JsonValueKind.Object && e.TryGetProperty("message", out var m) ? m.ToString() : e.ToString(); } catch (JsonException) { }
        return null;
    }

    /// <summary>Dërgon tabelat te dokumenti bosh, i lexon numrat mbrapsht, e ruan modelin dhe (kur kërkohet) nis analizën.</summary>
    /// <param name="saveAs">Rruga e skedarit .mgbx te kompjuteri ku punon MIDAS; bosh = nuk ruhet.</param>
    /// <param name="wait">Pritja para se të provohet përsëri një kërkesë që ra nga rrjeti.</param>
    public static async Task<Result> RunAsync(string key, string? baseUrl, IReadOnlyList<MidasTable> tables, string saveAs = "", bool analyse = true,
        IProgress<MidasProgress>? progress = null, HttpMessageHandler? handler = null, CancellationToken ct = default, TimeSpan? wait = null)
    {
        progress?.Report(new(Check, 0, 1)); var open = await LookAsync(key, baseUrl, handler, ct); if (!open.Ready) throw new InvalidOperationException(open.Text); progress?.Report(new(Check, 1, 1));
        using var http = MidasSource.Client(key, baseUrl, TimeSpan.FromMinutes(10), handler); var notes = new List<string>(); var pause = wait ?? TimeSpan.FromSeconds(3);
        bool built = false;
        foreach (var step in tables.GroupBy(t => t.Step))
        {
            int done = 0, all = step.Sum(t => t.Count); progress?.Report(new(step.Key, 0, all));
            foreach (var t in step)
            {
                try { await Send(http, HttpMethod.Put, t.Path, t.Json, pause, ct); }
                catch (RejectedException ex) when (Optional.Contains(t.Path)) { notes.Add(ex.Message); }
                catch (RejectedException ex) { throw new RejectedException(ex.Table, ex.Message + (built ? " Modeli te MIDAS mbeti i përgjysmuar: mbylle pa e ruajtur, hap një dokument të ri dhe dërgoje përsëri." : " Te MIDAS nuk u krijua asnjë nyje: dokumenti është ende bosh.")); }
                built |= t.Path is "/db/NODE" or "/db/ELEM"; done += t.Count; progress?.Report(new(step.Key, done, all));
            }
        }
        int nodes = tables.Where(t => t.Path == "/db/NODE").Sum(t => t.Count), elems = tables.Where(t => t.Path == "/db/ELEM").Sum(t => t.Count), gn = await Count(http, "NODE", ct), ge = await Count(http, "ELEM", ct);
        if (gn != nodes || ge != elems) throw new RejectedException("/db/ELEM", $"U dërguan {nodes} nyje dhe {elems} elemente, te MIDAS u gjetën {gn} dhe {ge}. Mos e përdor atë model: mbylle pa e ruajtur dhe dërgoje përsëri.");
        string file = "";
        if (saveAs.Length > 0)
        {
            progress?.Report(new(Save, 0, 1));
            try { await Send(http, HttpMethod.Post, "/doc/SAVEAS", JsonSerializer.Serialize(new { Argument = saveAs }), pause, ct); file = saveAs; progress?.Report(new(Save, 1, 1, saveAs)); }
            catch (RejectedException ex) { notes.Add(ex.Message + " Ruaje vetë te MIDAS (File → Save As), pastaj nis analizën atje."); progress?.Report(new(Save, 0, 1, "nuk u ruajt")); }
        }
        bool ran = false;
        if (analyse && (file.Length > 0 || saveAs.Length == 0))
        {
            progress?.Report(new(Analyse, 0, 1));
            // analiza nuk përsëritet vetë: kërkesa mund të ketë arritur edhe kur përgjigjja nuk u kthye
            try { await Send(http, HttpMethod.Post, "/doc/ANAL", "{\"Assign\":{}}", TimeSpan.Zero, ct, 1); ran = true; progress?.Report(new(Analyse, 1, 1)); }
            catch (Exception ex) when (ex is RejectedException or HttpRequestException || ex is TaskCanceledException && !ct.IsCancellationRequested) { notes.Add("Analiza: " + (ex is TaskCanceledException ? "MIDAS nuk u përgjigj për 10 minuta; mund të jetë ende duke llogaritur" : ex.Message)); progress?.Report(new(Analyse, 0, 1, "nuk u krye")); }
        }
        return new(nodes, elems, file, ran, notes);
    }

    static async Task Send(HttpClient http, HttpMethod how, string path, string json, TimeSpan pause, CancellationToken ct, int tries = 3)
    {
        for (int i = 1; ; i++)
        {
            HttpResponseMessage r; string body;
            try
            {
                using var q = new HttpRequestMessage(how, path.TrimStart('/')) { Content = new StringContent(json, Encoding.UTF8, "application/json") }; r = await http.SendAsync(q, ct); body = await r.Content.ReadAsStringAsync(ct);
                if ((int)r.StatusCode >= 500 && Message(body) is null && i < tries) { await Task.Delay(pause, ct); continue; }
            }
            catch (HttpRequestException) when (i < tries) { await Task.Delay(pause, ct); continue; }
            if (MidasSource.Refused(r.StatusCode, body) is { } why) throw new MidasSource.RefusedException(why);
            if (Message(body) is { } m || !r.IsSuccessStatusCode && (m = $"gabim {(int)r.StatusCode}").Length > 0) throw new RejectedException(path, $"MIDAS nuk e pranoi {path[(path.LastIndexOf('/') + 1)..]}: {m.TrimEnd('.')}.");
            return;
        }
    }
}
