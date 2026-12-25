using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vk.Core.Mcp;

// VkMcp.exe – server MCP (stdio) që i kalon thirrjet e Claude-it (ose ChatGPT-së) programit VAEKU në të njëjtin kompjuter.
//   VkMcp.exe                          ura me pluginun në AutoCAD (e nis Claude Desktop / Claude Code)
//   VkMcp.exe --studio "VaekuStudio.exe"  ura me VAEKU struct; mjeti "start" e hap programin kur është i mbyllur
//   VkMcp.exe --install                e shton te konfigurimi i Claude Desktop (VAEKU struct e bën vetë nga dritarja "Lidhjet")
//   VkMcp.exe --test                   kontrollon nëse programi përgjigjet

var utf8 = new UTF8Encoding(false);
string version = typeof(McpCatalog).Assembly.GetName().Version?.ToString(3) ?? "0";
int at = Array.IndexOf(args, "--studio");
bool studio = at >= 0;
string? exe = studio && at + 1 < args.Length && !args[at + 1].StartsWith("--") ? args[at + 1] : null;
var server = studio ? StudioCatalog.Server : McpCatalog.Server;

if (args.Contains("--install")) return Install();
if (args.Contains("--test")) return Test();

// drita "Claude i lidhur" te programi: rrahje zemre çdo 3 s sa kohë që Claude e mban urën hapur
string client = "Claude";
int pid = Environment.ProcessId;
new Thread(() =>
{
    for (int n = 1; ; n++)
    {
        try { McpPipe.Send(server.Pipe, McpPresence.HeartbeatMsg(client, pid, n), 500); } catch { }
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
            resp = McpProtocol.Handle(msg, Forward, version, server);
        }
        else resp = McpProtocol.Error(null, -32600, "Invalid request");
    }
    catch (JsonException e) { resp = McpProtocol.Error(null, -32700, "Parse error: " + e.Message); }
    if (resp is not null) stdout.WriteLine(resp.ToJsonString());
}
// Claude u mbyll: fik dritën menjëherë
// me përgjigje: njoftimi pa pritur mund të humbiste kur ura mbyllej para se programi ta lexonte
for (int i = 0; i < 2; i++)
    try { if (McpPipe.Send(server.Pipe, McpPresence.ByeMsg(client, pid, 1), 500) is not null) break; } catch { }
return 0;

// tools/call → programi i hapur
JsonObject Forward(string name, JsonObject a)
{
    if (studio && name == StudioCatalog.Start && Start() is { } problem) return McpProtocol.Text(problem, true);
    JsonObject? r;
    try { r = McpPipe.Send(server.Pipe, CallMsg(name, a)); }
    catch (Exception e) { return McpProtocol.Text($"Lidhja me {(studio ? "VAEKU struct" : "AutoCAD-in")} u ndërpre: " + e.Message, true); }
    if (r is null)
        return McpProtocol.Text(studio
            ? "VAEKU struct nuk është i hapur. Thirr mjetin \"start\" për ta hapur."
            : "AutoCAD-i nuk është hapur ose pluginu VAEKU nuk është ngarkuar. " +
              "Hap AutoCAD 2025 (pluginu ngarkohet vetë, skeda \"VAEKU Armimi\") dhe provo sërish.", true);
    if (r["result"] is JsonObject res) return (JsonObject)res.DeepClone();
    return McpProtocol.Text($"GABIM nga {(studio ? "programi" : "pluginu")}: " + (r["error"]?["message"]?.GetValue<string>() ?? r.ToJsonString()), true);
}

static JsonObject CallMsg(string name, JsonObject a) => new()
{
    ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = "tools/call",
    ["params"] = new JsonObject { ["name"] = name, ["arguments"] = a.DeepClone() },
};

// hap VAEKU struct dhe pret sa të përgjigjet; null = gati
string? Start()
{
    if (CadClient.IsUp(server.Pipe)) return null;
    if (exe is null || !File.Exists(exe)) return "VAEKU struct nuk gjendet" + (exe is null ? "" : $" te {exe}") + ". Hape vetë programin; te \"Lidhjet\" shtyp sërish \"Lidh\".";
    // jo si fëmijë i urës: programi mbetet i hapur edhe kur mbyllet Claude, dhe nuk i trashëgon kanalet e saj
    try { using var p = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe)! }); }
    catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) { return "VAEKU struct nuk u hap: " + e.Message; }
    for (var end = DateTime.UtcNow.AddSeconds(60); DateTime.UtcNow < end; Thread.Sleep(300))
        if (CadClient.IsUp(server.Pipe)) return null;
    return "VAEKU struct u nis, por nuk u përgjigj për 60 s.";
}

int Test()
{
    var r = McpPipe.Send(server.Pipe, CallMsg("status", new JsonObject()));
    if (r is null)
    {
        Console.WriteLine(studio ? "VAEKU struct nuk përgjigjet. Hape programin dhe provo sërish." : "AutoCAD-i me pluginun VAEKU nuk përgjigjet. Hap AutoCAD-in dhe provo sërish.");
        return 1;
    }
    Console.WriteLine(r["result"]?["content"]?[0]?["text"]?.GetValue<string>() ?? r.ToJsonString());
    return 0;
}

int Install()
{
    string me = Environment.ProcessPath ?? throw new InvalidOperationException("rruga e VkMcp.exe");
    var a = new List<string>();
    // e nisur me "dotnet VkMcp.dll": regjistro dotnet + dll-në
    if (Path.GetFileNameWithoutExtension(me).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) a.Add(Path.Combine(AppContext.BaseDirectory, "VkMcp.dll"));
    if (studio) { a.Add("--studio"); if (exe is not null) a.Add(exe); }
    var files = McpConfig.ClaudeFiles();
    if (files.Count == 0) files.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Claude", "claude_desktop_config.json"));
    foreach (var f in files)
    {
        try { Console.WriteLine($"{(McpConfig.Register(f, server.Name, me, a.ToArray()) ? "U shtua" : "Ishte tashmë")} \"{server.Name}\" te {f}"); }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { Console.WriteLine("GABIM: " + e.Message); return 1; }
    }
    Console.WriteLine();
    Console.WriteLine("Claude Desktop: mbylle plotësisht (edhe nga ikona pranë orës) dhe hape sërish.");
    Console.WriteLine($"Claude Code:    claude mcp add {server.Name} -s user -- \"{me}\"" + string.Concat(a.Select(x => $" \"{x}\"")));
    return 0;
}
