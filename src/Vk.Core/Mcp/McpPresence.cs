using System.Text.Json.Nodes;

namespace Vk.Core.Mcp;

/// <summary>
/// A është Claude i lidhur? Ura (VkMcp.exe) i dërgon pluginit një "rrahje zemre" çdo 3 s sa kohë që
/// Claude Desktop / Claude Code është hapur; pluginu e quan Claude-in të lidhur nëse rrahja e fundit
/// është më e re se 10 s. Kur Claude mbyllet normalisht, ura dërgon "bye" dhe drita fiket menjëherë.
/// </summary>
public sealed class McpPresence
{
    public const string Heartbeat = "vaeku/heartbeat", Bye = "vaeku/bye";
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    readonly object _lock = new();
    // sipas procesit të urës (pid): emri i klientit mund të vijë pas rrahjes së parë
    readonly Dictionary<string, (string Name, DateTime At)> _seen = new();
    readonly Dictionary<string, DateTime> _gone = new();      // urat e mbyllura (pid) dhe koha
    (string Tool, DateTime At)? _last;

    public static JsonObject HeartbeatMsg(string client, int pid, int id) => new()
    {
        ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = Heartbeat,
        ["params"] = new JsonObject { ["client"] = client, ["pid"] = pid },
    };

    /// <summary>Lajmi i mbylljes; me <paramref name="id"/> programi përgjigjet, që ura të dijë se u lexua.</summary>
    public static JsonObject ByeMsg(string client, int pid, int? id = null)
    {
        var m = new JsonObject { ["jsonrpc"] = "2.0", ["method"] = Bye, ["params"] = new JsonObject { ["client"] = client, ["pid"] = pid } };
        if (id is { } i) m["id"] = i;
        return m;
    }

    /// <summary>Emri i lexueshëm nga clientInfo.name i MCP-së.</summary>
    public static string Pretty(string? clientName) => (clientName ?? "").Trim().ToLowerInvariant() switch
    {
        "" => "Claude",
        "claude-ai" or "claude desktop" => "Claude Desktop",
        "claude-code" or "claude code" => "Claude Code",
        var c when c.Contains("codex") || c.Contains("chatgpt") || c.Contains("openai") => "ChatGPT / Codex",
        _ => clientName!.Trim(),
    };

    static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : n?.ToJsonString();

    /// <summary>Trajton mesazhet e pranisë; false për çdo mesazh tjetër (i shkon protokollit MCP).</summary>
    public bool TryHandle(JsonObject msg, DateTime utcNow, out JsonObject? response)
    {
        response = null;
        var method = Str(msg["method"]);
        if (method is not (Heartbeat or Bye)) return false;
        var p = msg["params"] as JsonObject;
        string key = Str(p?["pid"]) ?? "0", name = Str(p?["client"]) ?? "Claude";
        lock (_lock)
        {
            // rrahja e nisur para mbylljes mund të mbërrijë pas saj: ura e mbyllur nuk e ndez më dritën
            if (method == Bye) { _seen.Remove(key); _gone[key] = utcNow; }
            else if (!_gone.TryGetValue(key, out var left) || utcNow - left > Timeout) { _gone.Remove(key); _seen[key] = (name, utcNow); }
        }
        if (msg["id"] is { } id)
            response = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id.DeepClone(), ["result"] = new JsonObject() };
        return true;
    }

    /// <summary>Shënon thirrjen e fundit të një mjeti (për tooltip-in dhe VKCLAUDE).</summary>
    public void Called(string tool, DateTime utcNow) { lock (_lock) _last = (tool, utcNow); }

    public (string Tool, DateTime At)? LastCall { get { lock (_lock) return _last; } }

    /// <summary>Klientët e lidhur tani (p.sh. "Claude Desktop").</summary>
    public IReadOnlyList<string> Clients(DateTime utcNow)
    {
        lock (_lock)
        {
            foreach (var k in _seen.Where(kv => utcNow - kv.Value.At > Timeout).Select(kv => kv.Key).ToList()) _seen.Remove(k);
            return _seen.Values.Select(v => v.Name).Distinct().OrderBy(x => x).ToList();
        }
    }

    public bool IsOn(DateTime utcNow) => Clients(utcNow).Count > 0;
}
