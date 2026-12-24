using System.Text.Json.Nodes;
using Vk.Core.Mcp;

namespace Vk.Core.Tests;

/// <summary>
/// Serveri MCP i Revit-it për provat: "dotnet Vk.Core.Tests.dll revit [mënyra]". Mënyra: ok (shkruan vk_cad.json), gabim (Revit-i kthen
/// gabim), bosh (thotë OK pa shkruar), pakod (pa mjetin e kodit), zhurme (rreshta që nuk janë JSON), mbyllur (del menjëherë).
/// </summary>
public static class FakeRevit
{
    public static McpEntry Entry(string mode, string name = "revit") =>
        new("test", name, "dotnet", new[] { typeof(FakeRevit).Assembly.Location, "revit", mode }, new Dictionary<string, string> { ["VK_FAKE"] = "projekti prove" });

    public static int Main(string[] a)
    {
        if (a.Length < 2 || a[0] != "revit") return 0;
        string mode = a[1]; var utf8 = new System.Text.UTF8Encoding(false);     // si serverët e vërtetë, jo faqja e kodit e konsolës
        using var cin = new StreamReader(Console.OpenStandardInput(), utf8);
        using var cout = new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true };
        using var cerr = new StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush = true };
        if (mode == "mbyllur") { cerr.WriteLine("Revit nuk është instaluar"); return 3; }
        if (mode == "zhurme") cout.WriteLine("Duke u nisur… (kjo nuk është JSON)");
        var tool = new McpCatalog.Tool("revit_send_code_to_revit", "Runs C# in Revit", McpCatalog.Obj(new[]
            { ("code", "string", "C#"), ("modules", "array", "modules"), ("usage_context", "string", "test/project") }, new[] { "code", "usage_context" }));
        var other = new McpCatalog.Tool("revit_get_views", "Views", McpCatalog.Obj(Array.Empty<(string, string, string)>()), true);
        var server = new McpServer("rvt-mcp", "", "Revit", "", mode == "pakod" ? new[] { other } : new[] { other, tool });
        while (cin.ReadLine() is { } line)
        {
            if (JsonNode.Parse(line) is not JsonObject m) continue;
            var r = McpProtocol.Handle(m, (name, args) => Call(mode, name, args), "1.0", server);
            if (r is not null) cout.WriteLine(r.ToJsonString());
        }
        return 0;
    }

    static JsonObject Call(string mode, string tool, JsonObject a)
    {
        var code = a["code"]?.ToString() ?? "";
        if (tool != "revit_send_code_to_revit" || a["usage_context"]?.ToString() != "project" || (a["modules"] as JsonArray)?[0]?.ToString() != "vk_loader") return McpProtocol.Text("argumente të gabuara: " + a.ToJsonString(), true);
        if (mode == "gabim") return McpProtocol.Text("GABIM: moduli vk_cadexport nuk u gjet", true);
        if (mode == "bosh") return McpProtocol.Text("OK pa skedar");
        var path = System.Text.RegularExpressions.Regex.Match(code, "app, @\"((?:[^\"]|\"\")*)\"").Groups[1].Value.Replace("\"\"", "\"");
        File.WriteAllText(path, new JsonObject { ["info"] = new JsonObject { ["doc"] = Environment.GetEnvironmentVariable("VK_FAKE"), ["name"] = "Pallati" }, ["elements"] = new JsonArray() }.ToJsonString());
        return McpProtocol.Text($"OK 12 elemente → {path}");
    }
}
