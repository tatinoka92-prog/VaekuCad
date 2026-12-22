using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vk.Core.Mcp;

// VkMcp.exe – server MCP (stdio) që i kalon thirrjet e Claude-it pluginit VAEKU brenda AutoCAD-it.
//   VkMcp.exe            ura (e nis Claude Desktop / Claude Code)
//   VkMcp.exe --install  e shton te konfigurimi i Claude Desktop
//   VkMcp.exe --test     kontrollon nëse AutoCAD-i me pluginun përgjigjet

var utf8 = new UTF8Encoding(false);
string version = typeof(McpCatalog).Assembly.GetName().Version?.ToString(3) ?? "0";

if (args.Contains("--install")) return Install();
if (args.Contains("--test")) return Test();

// drita "Claude i lidhur" te pluginu: rrahje zemre çdo 3 s sa kohë që Claude e mban urën hapur
string client = "Claude";
int pid = Environment.ProcessId;
new Thread(() =>
{
    for (int n = 1; ; n++)
    {
        try { McpPipe.Send(McpCatalog.PipeName, McpPresence.HeartbeatMsg(client, pid, n), 500); } catch { }
        Thread.Sleep(McpPresence.Interval);
    }
}) { IsBackground = true, Name = "VAEKU heartbeat" }.Start();

Console.InputEncoding = utf8;
var stdin = new StreamReader(Console.OpenStandardInput(), utf8);
var stdout = new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true, NewLine = "\n" };
string? line;
while ((line = stdin.ReadLine()) is not null)
{
    if (line.Trim().Length == 0) continue;
    JsonObject? resp;
    try
    {
        if (JsonNode.Parse(line) is JsonObject msg)
        {
            if (msg["method"]?.GetValue<string>() == "initialize")
                client = McpPresence.Pretty(msg["params"]?["clientInfo"]?["name"]?.GetValue<string>());
            resp = McpProtocol.Handle(msg, Forward, version);
        }
        else resp = McpProtocol.Error(null, -32600, "Invalid request");
    }
    catch (JsonException e) { resp = McpProtocol.Error(null, -32700, "Parse error: " + e.Message); }
    if (resp is not null) stdout.WriteLine(resp.ToJsonString());
}
// Claude u mbyll: fik dritën menjëherë
try { McpPipe.Send(McpCatalog.PipeName, McpPresence.ByeMsg(client, pid), 500); } catch { }
return 0;

// tools/call → pluginu në AutoCAD
static JsonObject Forward(string name, JsonObject args)
{
    var req = new JsonObject
    {
        ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = "tools/call",
        ["params"] = new JsonObject { ["name"] = name, ["arguments"] = args.DeepClone() },
    };
    JsonObject? r;
    try { r = McpPipe.Send(McpCatalog.PipeName, req); }
    catch (Exception e) { return McpProtocol.Text("Lidhja me AutoCAD-in u ndërpre: " + e.Message, true); }
    if (r is null)
        return McpProtocol.Text("AutoCAD-i nuk është hapur ose pluginu VAEKU nuk është ngarkuar. " +
                                "Hap AutoCAD 2025 (pluginu ngarkohet vetë, skeda \"VAEKU Armimi\") dhe provo sërish.", true);
    if (r["result"] is JsonObject res) return (JsonObject)res.DeepClone();
    return McpProtocol.Text("GABIM nga pluginu: " + (r["error"]?["message"]?.GetValue<string>() ?? r.ToJsonString()), true);
}

static int Test()
{
    var r = McpPipe.Send(McpCatalog.PipeName, new JsonObject
    {
        ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = "tools/call",
        ["params"] = new JsonObject { ["name"] = "status", ["arguments"] = new JsonObject() },
    });
    if (r is null) { Console.WriteLine("AutoCAD-i me pluginun VAEKU nuk përgjigjet. Hap AutoCAD-in dhe provo sërish."); return 1; }
    Console.WriteLine(r["result"]?["content"]?[0]?["text"]?.GetValue<string>() ?? r.ToJsonString());
    return 0;
}

static int Install()
{
    string exe = Environment.ProcessPath ?? throw new InvalidOperationException("rruga e VkMcp.exe");
    var cmdArgs = new JsonArray();
    // e nisur me "dotnet VkMcp.dll": regjistro dotnet + dll-në
    if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        cmdArgs.Add(typeof(McpCatalog).Assembly.Location.Replace("Vk.Core.dll", "VkMcp.dll"));
    string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    var targets = new List<string> { Path.Combine(roaming, "Claude", "claude_desktop_config.json") };
    var pk = Path.Combine(local, "Packages");
    if (Directory.Exists(pk))
        foreach (var d in Directory.GetDirectories(pk, "Claude_*"))
            targets.Add(Path.Combine(d, "LocalCache", "Roaming", "Claude", "claude_desktop_config.json"));
    var existing = targets.Where(t => Directory.Exists(Path.GetDirectoryName(t))).ToList();
    if (existing.Count == 0) existing.Add(targets[0]);
    foreach (var f in existing)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(f)!);
        JsonObject root;
        if (File.Exists(f))
        {
            File.Copy(f, f + ".bak", true);
            root = JsonNode.Parse(File.ReadAllText(f), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject ?? new JsonObject();
        }
        else root = new JsonObject();
        if (root["mcpServers"] is not JsonObject servers) root["mcpServers"] = servers = new JsonObject();
        servers[McpCatalog.ServerName] = new JsonObject { ["command"] = exe, ["args"] = cmdArgs.DeepClone() };
        File.WriteAllText(f, root.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }), new UTF8Encoding(false));
        Console.WriteLine($"U shtua \"{McpCatalog.ServerName}\" te {f}");
    }
    Console.WriteLine();
    Console.WriteLine("Claude Desktop: mbylle plotësisht (edhe nga ikona pranë orës) dhe hape sërish.");
    Console.WriteLine("Claude Code:    claude mcp add " + McpCatalog.ServerName + " -s user -- \"" + exe + "\"" +
                      string.Concat(cmdArgs.Select(x => " \"" + x!.GetValue<string>() + "\"")));
    return 0;
}
