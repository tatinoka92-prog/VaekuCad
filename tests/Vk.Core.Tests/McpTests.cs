using System.Text.Json.Nodes;
using Vk.Core.Mcp;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Ura MCP: protokolli (initialize, tools/list, tools/call) dhe kanali lokal deri te "pluginu".</summary>
public class McpTests
{
    static JsonObject Req(int id, string method, JsonObject? p = null) =>
        new() { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = p ?? new JsonObject() };

    static JsonObject Echo(string name, JsonObject args) =>
        McpProtocol.Text($"ok {name} " + string.Join(" ", args.Select(kv => $"{kv.Key}={kv.Value?.GetValue<string>()}")));

    [Fact]
    public void InitializeListAndCall()
    {
        var init = McpProtocol.Handle(Req(1, "initialize", new JsonObject { ["protocolVersion"] = "2025-03-26" }), Echo, "1.2.3")!;
        Assert.Equal("2025-03-26", init["result"]!["protocolVersion"]!.GetValue<string>());
        Assert.Equal(McpCatalog.ServerName, init["result"]!["serverInfo"]!["name"]!.GetValue<string>());
        Assert.NotNull(init["result"]!["capabilities"]!["tools"]);

        var unknownVersion = McpProtocol.Handle(Req(2, "initialize", new JsonObject { ["protocolVersion"] = "1999-01-01" }), Echo, "1")!;
        Assert.Equal(McpProtocol.Versions[0], unknownVersion["result"]!["protocolVersion"]!.GetValue<string>());

        var list = McpProtocol.Handle(Req(3, "tools/list"), Echo, "1")!;
        var tools = list["result"]!["tools"]!.AsArray();
        Assert.Equal(McpCatalog.Tools.Count, tools.Count);
        Assert.Contains(tools, t => t!["name"]!.GetValue<string>() == "draw_columns");
        Assert.All(tools, t => Assert.Equal("object", t!["inputSchema"]!["type"]!.GetValue<string>()));

        var call = McpProtocol.Handle(Req(4, "tools/call", new JsonObject { ["name"] = "check", ["arguments"] = new JsonObject { ["where"] = "K1" } }), Echo, "1")!;
        Assert.Contains("ok check", call["result"]!["content"]![0]!["text"]!.GetValue<string>());
        Assert.Contains("K1", call["result"]!["content"]![0]!["text"]!.GetValue<string>());
        Assert.False(call["result"]!["isError"]!.GetValue<bool>());
    }

    [Fact]
    public void ErrorsAndNotifications()
    {
        Assert.Null(McpProtocol.Handle(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/initialized" }, Echo, "1"));
        var unknown = McpProtocol.Handle(Req(5, "resources/list"), Echo, "1")!;
        Assert.Equal(-32601, unknown["error"]!["code"]!.GetValue<int>());
        var badTool = McpProtocol.Handle(Req(6, "tools/call", new JsonObject { ["name"] = "erase_everything" }), Echo, "1")!;
        Assert.Equal(-32602, badTool["error"]!["code"]!.GetValue<int>());
        // gabimi brenda mjetit kthehet si rezultat me isError, jo si gabim protokolli
        var boom = McpProtocol.Handle(Req(7, "tools/call", new JsonObject { ["name"] = "status" }),
                                      (_, _) => throw new InvalidOperationException("s'ka vizatim"), "1")!;
        Assert.True(boom["result"]!["isError"]!.GetValue<bool>());
        Assert.Contains("s'ka vizatim", boom["result"]!["content"]![0]!["text"]!.GetValue<string>());
    }

    [Fact]
    public void PipeRoundTripAndOffline()
    {
        string pipe = "VAEKU_TEST_" + Guid.NewGuid().ToString("N")[..8];
        // pa server: klienti kthen null (AutoCAD-i i mbyllur)
        Assert.Null(McpPipe.Send(pipe, Req(1, "ping"), connectMs: 200));

        using var cts = new CancellationTokenSource();
        McpPipe.Serve(pipe, m => McpProtocol.Handle(m, Echo, "9"), null, cts.Token);
        JsonObject? r = null;
        for (int i = 0; i < 50 && r is null; i++)
        {
            r = McpPipe.Send(pipe, Req(2, "tools/call", new JsonObject { ["name"] = "status", ["arguments"] = new JsonObject { ["x"] = "ë Ø ≥" } }), 200);
            if (r is null) Thread.Sleep(50);
        }
        Assert.NotNull(r);
        Assert.Equal(2, r!["id"]!.GetValue<int>());
        Assert.Contains("ë Ø ≥", r["result"]!["content"]![0]!["text"]!.GetValue<string>());
        // lidhje e dytë pas mbylljes së së parës
        var r2 = McpPipe.Send(pipe, Req(3, "tools/list"), 2000);
        Assert.Equal(McpCatalog.Tools.Count, r2!["result"]!["tools"]!.AsArray().Count);
        cts.Cancel();
    }
}
