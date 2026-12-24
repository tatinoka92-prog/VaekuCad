using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vk.Core.Mcp;

/// <summary>Një server MCP i shkruar te konfigurimi i një programi (Claude Desktop, Claude Code).</summary>
public sealed record McpEntry(string File, string Name, string Command, IReadOnlyList<string> Args, IReadOnlyDictionary<string, string> Env)
{
    public override string ToString() => $"{Name}: {Command} {string.Join(" ", Args)}".TrimEnd();   // pa variablat: aty mund të ketë çelësa
}

/// <summary>
/// Lista e serverëve MCP te Claude (claude_desktop_config.json) dhe te ChatGPT / Codex (~/.codex/config.toml). Çdo gjë tjetër në
/// skedar mbetet siç është; para çdo ndryshimi lihet kopja .bak dhe skedari zëvendësohet njëherësh. Një skedar që nuk lexohet nuk preket.
/// </summary>
public static class McpConfig
{
    static readonly UTF8Encoding Utf8 = new(false);
    static readonly JsonDocumentOptions Lax = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // ================================================================= Claude

    /// <summary>
    /// Skedarët e konfigurimit të Claude Desktop në këtë kompjuter: ai i zakonshmi dhe ai i versionit nga Microsoft Store. Vetëm ata që
    /// kanë dosjen; bosh = Claude Desktop nuk është instaluar (ose nuk është hapur asnjëherë).
    /// </summary>
    public static List<string> ClaudeFiles(string? roaming = null, string? local = null)
    {
        roaming ??= Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        local ??= Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var dirs = new List<string> { Path.Combine(roaming, "Claude") };
        var pk = Path.Combine(local, "Packages");
        if (Directory.Exists(pk))
            dirs.AddRange(Directory.GetDirectories(pk, "Claude_*").Select(d => Path.Combine(d, "LocalCache", "Roaming", "Claude")));
        return dirs.Where(Directory.Exists).Select(d => Path.Combine(d, "claude_desktop_config.json")).ToList();
    }

    static JsonObject Read(string file)
    {
        if (!File.Exists(file)) return new JsonObject();
        var text = File.ReadAllText(file);
        if (text.Trim().Length == 0) return new JsonObject();
        try { return JsonNode.Parse(text, documentOptions: Lax) as JsonObject ?? throw new InvalidDataException($"{file} nuk ka formën e pritur; nuk u prek."); }
        catch (JsonException ex) { throw new InvalidDataException($"{file} nuk lexohet ({ex.Message}); nuk u prek."); }
    }

    /// <summary>E shton ose e përditëson serverin. false = ishte tashmë i njëjtë.</summary>
    public static bool Register(string file, string name, string command, params string[] args)
    {
        var root = Read(file);
        if (root["mcpServers"] is not JsonObject servers)
        {
            if (root["mcpServers"] is not null) throw new InvalidDataException($"{file}: \"mcpServers\" nuk ka formën e pritur; nuk u prek.");
            root["mcpServers"] = servers = new JsonObject();
        }
        var want = servers[name] is JsonObject old ? (JsonObject)old.DeepClone() : new JsonObject();   // env dhe të tjera të shtuara me dorë mbeten
        want["command"] = command;
        want["args"] = new JsonArray(args.Select(a => (JsonNode)JsonValue.Create(a)!).ToArray());
        if (JsonNode.DeepEquals(want, servers[name])) return false;
        servers[name] = want;
        Write(file, root.ToJsonString(Pretty));
        return true;
    }

    /// <summary>E heq serverin nga lista. false = nuk ishte.</summary>
    public static bool Remove(string file, string name)
    {
        if (!File.Exists(file)) return false;
        var root = Read(file);
        if (root["mcpServers"] is not JsonObject servers || !servers.Remove(name)) return false;
        Write(file, root.ToJsonString(Pretty));
        return true;
    }

    /// <summary>
    /// Të gjithë serverët e skedarit; edhe ata të Claude Code (~/.claude.json: për përdoruesin dhe për çdo projekt). Skedari që mungon ose
    /// nuk lexohet jep listë bosh.
    /// </summary>
    public static List<McpEntry> Entries(string file)
    {
        var res = new List<McpEntry>();
        JsonObject root;
        try { root = Read(file); } catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) { return res; }
        void Add(JsonNode? servers)
        {
            if (servers is not JsonObject o) return;
            foreach (var (name, v) in o)
            {
                if (v is not JsonObject s || Text(s["command"]) is not { Length: > 0 } cmd) continue;     // serverët me URL nuk nisen si program
                var args = (s["args"] as JsonArray)?.Select(x => Text(x) ?? "").ToList() ?? new();
                var env = (s["env"] as JsonObject)?.ToDictionary(x => x.Key, x => Text(x.Value) ?? "") ?? new();
                if (!res.Any(r => r.Name == name && r.Command == cmd && r.Args.SequenceEqual(args))) res.Add(new McpEntry(file, name, cmd, args, env));
            }
        }
        Add(root["mcpServers"]);
        if (root["projects"] is JsonObject projects)
            foreach (var (_, pr) in projects) Add((pr as JsonObject)?["mcpServers"]);
        return res;
    }

    static string? Text(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : n?.ToJsonString();

    /// <summary>A është serveri i regjistruar me pikërisht këtë program.</summary>
    public static bool Has(string file, string name, string command) =>
        Entries(file).Any(e => e.Name == name && e.Command.Equals(command, StringComparison.OrdinalIgnoreCase));

    // ================================================================= ChatGPT / Codex

    /// <summary>
    /// Skedari i përbashkët i aplikacionit ChatGPT për desktop, Codex CLI dhe shtesës së VS Code: %USERPROFILE%\.codex\config.toml
    /// (ose dosja e CODEX_HOME).
    /// </summary>
    public static string CodexFile(string? home = null)
    {
        if (home is null && Environment.GetEnvironmentVariable("CODEX_HOME") is { Length: > 0 } ch) return Path.Combine(ch, "config.toml");
        return Path.Combine(home ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex", "config.toml");
    }

    /// <summary>E shton ose e përditëson tabelën [mcp_servers.emri]. false = ishte tashmë e njëjtë.</summary>
    public static bool RegisterCodex(string file, string name, string command, params string[] args)
    {
        var text = File.Exists(file) ? File.ReadAllText(file) : "";
        var nl = text.Contains("\r\n") ? "\r\n" : "\n";
        var block = string.Join(nl, $"[mcp_servers.{name}]", $"command = {Toml(command)}", $"args = [{string.Join(", ", args.Select(Toml))}]",
                                    "startup_timeout_sec = 30", "tool_timeout_sec = 1800");
        var (a, b) = Find(text, name, file);
        string next;
        if (a < 0) next = text.Trim().Length == 0 ? block + nl : text.TrimEnd() + nl + nl + block + nl;
        else
        {
            if (text[a..b].TrimEnd() == block) return false;
            next = text[..a] + block + nl + (b < text.Length ? nl + text[b..] : "");
        }
        Write(file, next);
        return true;
    }

    public static bool RemoveCodex(string file, string name)
    {
        if (!File.Exists(file)) return false;
        var text = File.ReadAllText(file);
        var (a, b) = Find(text, name, file);
        if (a < 0) return false;
        Write(file, text[..a] + text[b..]);
        return true;
    }

    public static bool HasCodex(string file, string name, string command)
    {
        try
        {
            if (!File.Exists(file)) return false;
            var text = File.ReadAllText(file);
            var (a, b) = Find(text, name, file);
            return a >= 0 && text[a..b].Contains(Toml(command), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Vargu TOML: 'pa ndryshime' për rrugët e Windows-it, ose me thonjëza kur vetë teksti ka apostrof.</summary>
    static string Toml(string s) => !s.Contains('\'') && !s.Any(char.IsControl)
        ? $"'{s}'" : "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t") + "\"";

    /// <summary>Vendi i tabelës [mcp_servers.emri] bashkë me nëntabelat e saj: fillimi dhe fundi, ose −1.</summary>
    static (int A, int B) Find(string text, string name, string file)
    {
        var heads = Headers(text, file);
        int a = -1, b = text.Length;
        foreach (var (at, key) in heads)
        {
            bool mine = key.Count >= 2 && key[0] == "mcp_servers" && key[1] == name;
            if (a < 0) { if (mine) a = at; }
            else if (!mine) { b = at; break; }
        }
        // "mcp_servers = {…}" ose "mcp_servers.x.command = …" para tabelave: një tabelë e re do ta prishte skedarin
        if (a < 0 && System.Text.RegularExpressions.Regex.IsMatch(text[..(heads.Count > 0 ? heads[0].At : text.Length)], @"(?m)^[ \t]*[""']?mcp_servers[""']?[ \t]*[.=]"))
            throw new InvalidDataException($"{file}: serverët janë shkruar në një formë që programi nuk e ndryshon (mcp_servers = …); nuk u prek.");
        return (a, a < 0 ? a : b);
    }

    /// <summary>Titujt e tabelave ([a.b], [[a]]) me vendin e rreshtit; vargjet shumërreshtëshe dhe komentet nuk ngatërrohen me ta.</summary>
    static List<(int At, List<string> Key)> Headers(string t, string file)
    {
        var res = new List<(int, List<string>)>();
        int i = 0, depth = 0, line = 0; bool start = true;
        InvalidDataException Bad() => new($"{file} nuk lexohet (rreshti {t[..Math.Min(i, t.Length)].Count(c => c == '\n') + 1}); nuk u prek.");
        string Quoted(char q)
        {
            // hyn te thonjëza hapëse, del pas asaj mbyllëse
            bool triple = i + 2 < t.Length && t[i + 1] == q && t[i + 2] == q; int from = i += triple ? 3 : 1;
            while (i < t.Length)
            {
                if (q == '"' && t[i] == '\\') { i += 2; continue; }
                if (!triple && t[i] == '\n') throw Bad();
                if (t[i] == q && (!triple || i + 2 < t.Length && t[i + 1] == q && t[i + 2] == q)) { var s = t[from..i]; i += triple ? 3 : 1; return s; }
                i++;
            }
            throw Bad();
        }
        while (i < t.Length)
        {
            char c = t[i];
            if (c == '\n') { i++; start = true; line = i; continue; }
            if (c is ' ' or '\t' or '\r' or '\uFEFF') { i++; continue; }
            if (c == '#') { while (i < t.Length && t[i] != '\n') i++; continue; }
            if (start && depth == 0 && c == '[')
            {
                int at = line; i++; bool arr = i < t.Length && t[i] == '['; if (arr) i++;
                var key = new List<string>(); var part = new StringBuilder();
                while (true)
                {
                    if (i >= t.Length || t[i] == '\n') throw Bad();
                    if (t[i] is '"' or '\'') { part.Append(Quoted(t[i])); continue; }
                    if (t[i] == '.') { key.Add(part.ToString()); part.Clear(); i++; continue; }
                    if (t[i] == ']') { key.Add(part.ToString()); i += arr ? 2 : 1; break; }
                    if (t[i] is not (' ' or '\t')) part.Append(t[i]);
                    i++;
                }
                res.Add((at, key)); start = false; continue;
            }
            start = false;
            if (c is '"' or '\'') { Quoted(c); continue; }
            if (c is '[' or '{') depth++;
            else if (c is ']' or '}') depth--;
            i++;
        }
        if (depth != 0) throw Bad();
        return res;
    }

    // ================================================================= shkrimi

    static void Write(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        if (File.Exists(file)) File.Copy(file, file + ".bak", true);
        var tmp = file + ".vaeku.tmp";
        File.WriteAllText(tmp, text, Utf8);
        File.Move(tmp, file, true);
    }
}
