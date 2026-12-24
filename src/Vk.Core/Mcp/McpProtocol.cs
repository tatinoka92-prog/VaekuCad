using System.Text.Json.Nodes;

namespace Vk.Core.Mcp;

/// <summary>
/// JSON-RPC 2.0 i MCP: initialize, ping, tools/list, tools/call. Thirrja e mjeteve i delegohet funksionit
/// <c>call(emri, argumentet)</c>, që kthen objektin "result" të MCP (content + isError).
/// </summary>
public static class McpProtocol
{
    public static readonly string[] Versions = { "2025-06-18", "2025-03-26", "2024-11-05" };

    /// <summary>Përgjigjja për një mesazh; null për njoftimet (pa id). <paramref name="server"/> = null: pluginu i AutoCAD-it.</summary>
    public static JsonObject? Handle(JsonObject msg, Func<string, JsonObject, JsonObject> call, string version, McpServer? server = null)
    {
        server ??= McpCatalog.Server;
        var id = msg["id"]?.DeepClone();
        string method = msg["method"]?.GetValue<string>() ?? "";
        if (id is null) return null;                       // njoftim (p.sh. notifications/initialized)
        try
        {
            JsonNode result = method switch
            {
                "initialize" => Initialize(msg["params"] as JsonObject, version, server),
                "ping" => new JsonObject(),
                "tools/list" => new JsonObject { ["tools"] = server.ToolsJson() },
                "tools/call" => Call(msg["params"] as JsonObject, call, server),
                _ => throw new McpError(-32601, $"Method not found: {method}"),
            };
            return new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = result };
        }
        catch (McpError e) { return Error(id, e.Code, e.Message); }
        catch (Exception e) { return Error(id, -32603, e.Message); }
    }

    static JsonObject Initialize(JsonObject? p, string version, McpServer server)
    {
        string want = p?["protocolVersion"]?.GetValue<string>() ?? Versions[0];
        return new JsonObject
        {
            ["protocolVersion"] = Versions.Contains(want) ? want : Versions[0],
            ["capabilities"] = new JsonObject { ["tools"] = new JsonObject { ["listChanged"] = false } },
            ["serverInfo"] = new JsonObject { ["name"] = server.Name, ["version"] = version },
            ["instructions"] = server.Instructions,
        };
    }

    static JsonObject Call(JsonObject? p, Func<string, JsonObject, JsonObject> call, McpServer server)
    {
        string name = p?["name"]?.GetValue<string>() ?? throw new McpError(-32602, "Missing tool name");
        if (server.Tools.All(t => t.Name != name)) throw new McpError(-32602, $"Unknown tool: {name}");
        var args = p?["arguments"] as JsonObject ?? new JsonObject();
        try { return call(name, args); }
        catch (Exception e) { return Text("GABIM: " + e.GetBaseException().Message, true); }
    }

    public static JsonObject Error(JsonNode? id, int code, string message) => new()
    {
        ["jsonrpc"] = "2.0", ["id"] = id?.DeepClone(),
        ["error"] = new JsonObject { ["code"] = code, ["message"] = message },
    };

    /// <summary>Rezultat mjeti me tekst.</summary>
    public static JsonObject Text(string text, bool isError = false) => new()
    {
        ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
        ["isError"] = isError,
    };

    /// <summary>Rezultat mjeti me figurë PNG dhe një tekst shoqërues.</summary>
    public static JsonObject Image(byte[] png, string caption) => new()
    {
        ["content"] = new JsonArray(
            new JsonObject { ["type"] = "image", ["data"] = Convert.ToBase64String(png), ["mimeType"] = "image/png" },
            new JsonObject { ["type"] = "text", ["text"] = caption }),
        ["isError"] = false,
    };

    // ---- argumentet ----
    public static string? Str(JsonObject a, string k) => a[k] is JsonValue v && v.TryGetValue<string>(out var s) && s.Trim().Length > 0 ? s.Trim() : null;
    public static bool Bool(JsonObject a, string k, bool def) => a[k] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : def;
    public static int Int(JsonObject a, string k, int def) =>
        a[k] is JsonValue v ? (v.TryGetValue<int>(out var i) ? i : v.TryGetValue<double>(out var d) ? (int)d : def) : def;
    public static double Num(JsonObject a, string k, double def) =>
        a[k] is JsonValue v ? (v.TryGetValue<double>(out var d) ? d : v.TryGetValue<int>(out var i) ? i :
                               v.TryGetValue<string>(out var s) && double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x) ? x : def) : def;

    sealed class McpError(int code, string message) : Exception(message) { public int Code { get; } = code; }
}
