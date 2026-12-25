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

/// <summary>Drita e Claude-it: rrahjet e zemrës nga ura, skadimi pas 10 s dhe "bye".</summary>
public class McpPresenceTests
{
    static readonly DateTime T0 = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void HeartbeatTimeoutAndBye()
    {
        var p = new McpPresence();
        Assert.False(p.IsOn(T0));
        Assert.True(p.TryHandle(McpPresence.HeartbeatMsg("Claude Desktop", 11, 1), T0, out var r));
        Assert.NotNull(r!["result"]);
        Assert.True(p.IsOn(T0.AddSeconds(9)));
        Assert.Equal(new[] { "Claude Desktop" }, p.Clients(T0.AddSeconds(9)));
        Assert.False(p.IsOn(T0.AddSeconds(11)));               // Claude u mbyll pa "bye": fiket pas 10 s

        // emri vjen pas rrahjes së parë (initialize): e njëjta urë, jo dy klientë
        p.TryHandle(McpPresence.HeartbeatMsg("Claude", 11, 2), T0, out _);
        Assert.Equal(new[] { "Claude" }, p.Clients(T0));
        p.TryHandle(McpPresence.HeartbeatMsg("Claude Desktop", 11, 3), T0, out _);
        p.TryHandle(McpPresence.HeartbeatMsg("Claude Code", 22, 1), T0, out _);
        Assert.Equal(new[] { "Claude Code", "Claude Desktop" }, p.Clients(T0.AddSeconds(1)));
        Assert.True(p.TryHandle(McpPresence.ByeMsg("Claude Desktop", 11), T0.AddSeconds(1), out var none));
        Assert.Null(none);                                       // "bye" është njoftim: pa përgjigje
        Assert.Equal(new[] { "Claude Code" }, p.Clients(T0.AddSeconds(1)));
        // mbyllja me përgjigje; rrahja e vonuar e së njëjtës urë nuk e ndez më dritën, një urë tjetër po
        p.TryHandle(McpPresence.ByeMsg("Claude Code", 22, 5), T0.AddSeconds(1), out var read); Assert.Equal(5, (int)read!["id"]!);
        p.TryHandle(McpPresence.HeartbeatMsg("Claude Code", 22, 9), T0.AddSeconds(2), out _); Assert.False(p.IsOn(T0.AddSeconds(2)));
        p.TryHandle(McpPresence.HeartbeatMsg("Claude Code", 23, 1), T0.AddSeconds(2), out _); Assert.True(p.IsOn(T0.AddSeconds(2)));
        p.TryHandle(McpPresence.ByeMsg("Claude Code", 23), T0.AddSeconds(2), out _);
        Assert.False(p.IsOn(T0.AddSeconds(1)));
    }

    [Fact]
    public void OtherMessagesGoToMcpAndNamesArePretty()
    {
        var p = new McpPresence();
        Assert.False(p.TryHandle(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = "tools/list" }, T0, out _));
        Assert.False(p.IsOn(T0));
        p.Called("draw_columns", T0);
        Assert.Equal("draw_columns", p.LastCall!.Value.Tool);
        Assert.Equal("Claude Desktop", McpPresence.Pretty("claude-ai"));
        Assert.Equal("Claude Code", McpPresence.Pretty("claude-code"));
        Assert.Equal("Claude", McpPresence.Pretty(null));
    }

    [Fact]
    public void HeartbeatThroughThePipe()
    {
        string pipe = "VAEKU_TEST_" + Guid.NewGuid().ToString("N")[..8];
        var p = new McpPresence();
        using var cts = new CancellationTokenSource();
        McpPipe.Serve(pipe, m => p.TryHandle(m, DateTime.UtcNow, out var r) ? r : McpProtocol.Handle(m, (_, _) => McpProtocol.Text("ok"), "1"), null, cts.Token);
        JsonObject? resp = null;
        for (int i = 0; i < 50 && resp is null; i++)
        {
            resp = McpPipe.Send(pipe, McpPresence.HeartbeatMsg("Claude Desktop", 7, i + 1), 200);
            if (resp is null) Thread.Sleep(50);
        }
        Assert.NotNull(resp!["result"]);
        Assert.True(p.IsOn(DateTime.UtcNow));
        // si ura: mbyllja pret përgjigjen, që drita të jetë fikur me siguri (edhe kur makina është e ngarkuar)
        Assert.NotNull(McpPipe.Send(pipe, McpPresence.ByeMsg("Claude Desktop", 7, 99), 10000)?["result"]);
        Assert.False(p.IsOn(DateTime.UtcNow));
        cts.Cancel();
    }
}
