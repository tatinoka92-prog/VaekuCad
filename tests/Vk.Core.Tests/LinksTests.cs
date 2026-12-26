using System.Net;
using System.Text.Json.Nodes;
using Vk.Core.Mcp;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Lidhjet e VAEKU struct: konfigurimi i Claude-it dhe ChatGPT-së, ura, MIDAS (çelësi, prova) dhe Revit me MCP.</summary>
public sealed class LinksTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("vk_lidhje_").FullName;
    string F(string name) => Path.Combine(_dir, name);
    public void Dispose() => Directory.Delete(_dir, true);

    // ================================================================= Claude Desktop

    [Fact]
    public void Claude_config_keeps_everything_else_and_a_backup()
    {
        var f = F("claude_desktop_config.json");
        File.WriteAllText(f, "{\n  // komenti i përdoruesit\n  \"globalShortcut\": \"Ctrl+Ë\",\n  \"mcpServers\": { \"revit\": { \"command\": \"rvt.exe\", \"args\": [\"-x\"], \"env\": { \"K\": \"sekret\" } }, },\n}");
        var before = File.ReadAllText(f);
        Assert.True(McpConfig.Register(f, "vaeku-studio", @"C:\VAEKU\VkMcp.exe", "--studio", @"C:\A B\VaekuStudio.exe"));
        Assert.Equal(before, File.ReadAllText(f + ".bak"));
        var root = JsonNode.Parse(File.ReadAllText(f))!;
        Assert.Equal("Ctrl+Ë", root["globalShortcut"]!.ToString());
        Assert.Equal("sekret", root["mcpServers"]!["revit"]!["env"]!["K"]!.ToString());
        Assert.Equal(@"C:\A B\VaekuStudio.exe", root["mcpServers"]!["vaeku-studio"]!["args"]![1]!.ToString());
        Assert.True(McpConfig.Has(f, "vaeku-studio", @"c:\vaeku\vkmcp.exe"));
        // herën e dytë nuk preket asgjë
        var at = File.GetLastWriteTimeUtc(f);
        Assert.False(McpConfig.Register(f, "vaeku-studio", @"C:\VAEKU\VkMcp.exe", "--studio", @"C:\A B\VaekuStudio.exe"));
        Assert.Equal(at, File.GetLastWriteTimeUtc(f));
        // çelësat e serverëve të tjerë nuk dalin te teksti i listës
        Assert.DoesNotContain("sekret", string.Join(" ", McpConfig.Entries(f)));
        Assert.True(McpConfig.Remove(f, "vaeku-studio")); Assert.False(McpConfig.Remove(f, "vaeku-studio"));
        Assert.Equal("revit", Assert.Single(McpConfig.Entries(f)).Name);
    }

    [Theory]
    [InlineData("{ \"mcpServers\": { ")]
    [InlineData("[1, 2]")]
    [InlineData("{ \"mcpServers\": [] }")]
    public void Claude_config_that_does_not_read_is_never_touched(string text)
    {
        var f = F("claude_desktop_config.json"); File.WriteAllText(f, text);
        Assert.Throws<InvalidDataException>(() => McpConfig.Register(f, "vaeku-studio", "x.exe"));
        Assert.Equal(text, File.ReadAllText(f)); Assert.False(File.Exists(f + ".bak"));
        Assert.Empty(McpConfig.Entries(f));
    }

    [Fact]
    public void Claude_config_missing_or_blank_becomes_a_new_file()
    {
        var f = F("ri.json");
        Assert.True(McpConfig.Register(f, "a", "x.exe")); Assert.False(File.Exists(f + ".bak"));
        File.WriteAllText(f, "  \n"); Assert.True(McpConfig.Register(f, "a", "x.exe"));
        Assert.True(McpConfig.Has(f, "a", "x.exe"));
        // vetëm programet e instaluara: dosja e zakonshme dhe ajo e Microsoft Store
        string roam = F("Roaming"), local = F("Local");
        Assert.Empty(McpConfig.ClaudeFiles(roam, local));
        Directory.CreateDirectory(Path.Combine(roam, "Claude")); Directory.CreateDirectory(Path.Combine(local, "Packages", "Claude_abc", "LocalCache", "Roaming", "Claude"));
        Assert.Equal(2, McpConfig.ClaudeFiles(roam, local).Count);
    }

    [Fact]
    public void Servers_of_claude_code_projects_are_read_too()
    {
        var f = F(".claude.json");
        File.WriteAllText(f, """{ "mcpServers": { "a": { "command": "a.exe" }, "web": { "type": "http", "url": "https://x" } }, "projects": { "C:/p": { "mcpServers": { "rvt-mcp": { "command": "node", "args": ["srv.js"] } } }, "C:/q": {} } }""");
        Assert.Equal(new[] { "a", "rvt-mcp" }, McpConfig.Entries(f).Select(e => e.Name));
        Assert.Equal("rvt-mcp", Assert.Single(RevitMcp.Guess(McpConfig.Entries(f))).Name);
    }

    // ================================================================= ChatGPT / Codex

    [Fact]
    public void Codex_config_changes_only_its_own_table()
    {
        var f = F("config.toml");
        const string user = "model = \"o\"  # komenti [jo tabelë]\nnotes = \"\"\"\n[mcp_servers.vaeku-studio]\n\"\"\"\n\n[mcp_servers.github]\ncommand = \"gh\"\nargs = [\n  \"a\",\n  \"[b]\",\n]\n\n[mcp_servers.github.env]\nTOKEN = \"t\"\n";
        File.WriteAllText(f, user);
        Assert.True(McpConfig.RegisterCodex(f, "vaeku-studio", @"C:\VAEKU\VkMcp.exe", "--studio", @"C:\O'Neil\VaekuStudio.exe"));
        var t = File.ReadAllText(f);
        Assert.StartsWith(user.TrimEnd(), t); Assert.Contains("command = 'C:\\VAEKU\\VkMcp.exe'", t); Assert.Contains("\"C:\\\\O'Neil\\\\VaekuStudio.exe\"", t);
        Assert.True(McpConfig.HasCodex(f, "vaeku-studio", @"C:\VAEKU\VkMcp.exe"));
        Assert.False(McpConfig.RegisterCodex(f, "vaeku-studio", @"C:\VAEKU\VkMcp.exe", "--studio", @"C:\O'Neil\VaekuStudio.exe"));
        // tabela në mes të skedarit ndryshohet në vend, me nëntabelat e saj
        File.WriteAllText(f, "[mcp_servers.vaeku-studio]\ncommand = 'vjeter.exe'\n[mcp_servers.\"vaeku-studio\".env]\nA = '1'\n[tjeter]\nx = 1\n");
        Assert.True(McpConfig.RegisterCodex(f, "vaeku-studio", "ri.exe"));
        t = File.ReadAllText(f);
        Assert.DoesNotContain("vjeter", t); Assert.EndsWith("[tjeter]\nx = 1\n", t);
        Assert.True(McpConfig.RemoveCodex(f, "vaeku-studio")); Assert.Equal("[tjeter]\nx = 1\n", File.ReadAllText(f));
    }

    [Theory]
    [InlineData("mcp_servers = { a = { command = 'x' } }\n")]
    [InlineData("mcp_servers.a.command = 'x'\n")]
    [InlineData("a = \"pa fund\n")]
    [InlineData("[tabela\n")]
    public void Codex_config_in_another_form_is_never_touched(string text)
    {
        var f = F("config.toml"); File.WriteAllText(f, text);
        Assert.Throws<InvalidDataException>(() => McpConfig.RegisterCodex(f, "vaeku-studio", "x.exe"));
        Assert.Equal(text, File.ReadAllText(f)); Assert.False(McpConfig.HasCodex(f, "vaeku-studio", "x.exe"));
    }

    // ================================================================= ura

    [Fact]
    public void Bridge_file_is_replaced_only_when_it_differs()
    {
        string s = F("burimi.exe"), t = Path.Combine(_dir, "Claude", "VkMcp.exe");
        File.WriteAllText(s, "v1"); Assert.True(BridgeFile.Refresh(s, t)); Assert.False(BridgeFile.Refresh(s, t));
        File.WriteAllText(s, "v2");
        // ura e hapur nga Claude: skedari lexohet dhe mund të riemërtohet, si një .exe që punon
        using (new FileStream(t, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)) Assert.True(BridgeFile.Refresh(s, t));
        Assert.Equal("v2", File.ReadAllText(t));
        BridgeFile.Refresh(s, t);
        Assert.Equal("VkMcp.exe", Path.GetFileName(Assert.Single(Directory.GetFiles(Path.GetDirectoryName(t)!))));
    }

    /// <summary>Ura e vërtetë me stdio, siç e nis Claude: pa programin, pastaj me një program që përgjigjet te kanali i Studio-s.</summary>
    [Fact]
    public async Task The_real_bridge_reaches_the_program()
    {
        var dll = Path.Combine(AppContext.BaseDirectory, "VkMcp.dll");
        var e = new McpEntry("test", "vaeku-studio", "dotnet", new[] { dll, "--studio", F("nuk_ka.exe") }, new Dictionary<string, string>());
        var wait = TimeSpan.FromSeconds(30);
        using var c = await McpClient.StartAsync(e, wait);
        Assert.StartsWith(StudioCatalog.ServerName, c.ServerName);
        Assert.Equal(StudioCatalog.Tools.Select(t => t.Name), (await c.ToolsAsync(wait)).Select(t => t["name"]!.ToString()));
        if (!CadClient.IsUp(StudioCatalog.PipeName))
        {
            var (ok, text) = await c.CallAsync("status", new JsonObject(), wait); Assert.False(ok); Assert.Contains("start", text);
            (ok, text) = await c.CallAsync("start", new JsonObject(), wait); Assert.False(ok); Assert.Contains("nuk_ka.exe", text);
            var seen = new McpPresence(); using var stop = new CancellationTokenSource();
            McpPipe.Serve(StudioCatalog.PipeName, m => seen.TryHandle(m, DateTime.UtcNow, out var r) ? r
                : McpProtocol.Handle(m, (n, a) => McpProtocol.Text($"{n} Ø ë {a["kind"]}"), "1", StudioCatalog.Server), null, stop.Token);
            (ok, text) = await c.CallAsync("list_elements", new JsonObject { ["kind"] = "columns" }, wait);
            Assert.True(ok, text); Assert.Equal("list_elements Ø ë columns", text);
            for (int i = 0; i < 80 && !seen.IsOn(DateTime.UtcNow); i++) await Task.Delay(100);
            Assert.Equal("vaeku-studio", Assert.Single(seen.Clients(DateTime.UtcNow)));
            c.Dispose();                                   // Claude u mbyll: drita fiket menjëherë; kur makina është e ngarkuar dhe ura ndërpritet, pas 10 s
            for (int i = 0; i < 130 && seen.IsOn(DateTime.UtcNow); i++) await Task.Delay(100);
            Assert.False(seen.IsOn(DateTime.UtcNow)); stop.Cancel();
        }
    }

    [Fact]
    public void Catalogs_are_complete_and_separate()
    {
        Assert.NotEqual(McpCatalog.PipeName, StudioCatalog.PipeName); Assert.NotEqual(McpCatalog.ServerName, StudioCatalog.ServerName);
        foreach (var s in new[] { McpCatalog.Server, StudioCatalog.Server })
        {
            Assert.Equal(s.Tools.Count, s.Tools.Select(t => t.Name).Distinct().Count());
            foreach (var t in s.Tools)
            {
                var props = (JsonObject)t.Schema["properties"]!;
                Assert.All(t.Schema["required"] as JsonArray ?? new JsonArray(), r => Assert.True(props.ContainsKey(r!.ToString()), $"{t.Name}: {r}"));
            }
        }
        foreach (var k in "columns, beams, walls, cores, basement, slabs, foundations, stairs, ramps, pools, details, plan".Split(", ")) Assert.NotNull(StudioCatalog.Component(k));
        Assert.Null(StudioCatalog.Component("dyer"));
        Assert.Equal("ChatGPT / Codex", McpPresence.Pretty("codex-mcp-client"));
    }

    // ================================================================= MIDAS

    sealed class Midas(Func<HttpRequestMessage, (HttpStatusCode, string)> go) : HttpMessageHandler
    {
        public readonly List<string> Asked = new(); public string? Key;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Asked.Add(r.RequestUri!.ToString()); Key = r.Headers.TryGetValues("MAPI-Key", out var k) ? k.Single() : null;
            var (code, body) = go(r); return Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body) });
        }
    }

    [Theory]
    [InlineData("  abcDEF123456  ", "abcDEF123456")]
    [InlineData("MAPI-Key: \"abcDEF123456\"\r\n", "abcDEF123456")]
    [InlineData("MAPI_KEY=abcDEF.123-456", "abcDEF.123-456")]
    [InlineData("abcDEF\r\n123456", "abcDEF123456")]
    [InlineData("shkurt", null)]
    [InlineData("çelësi im i MIDAS-it", null)]
    [InlineData("", null)]
    public void Pasted_key_is_cleaned(string pasted, string? key) => Assert.Equal(key, MidasSource.CleanKey(pasted));

    [Theory]
    [InlineData("", MidasSource.DefaultBase)]
    [InlineData("moa-engineers.midasit.com:443", "https://moa-engineers.midasit.com:443/gen")]
    [InlineData(" https://x.midasit.com/gen/ ", "https://x.midasit.com/gen")]
    [InlineData("http://127.0.0.1:5000/gen", "http://127.0.0.1:5000/gen")]
    [InlineData("http://moa-engineers.midasit.com/gen", null)]
    [InlineData("https://dikush@moa.com/gen", null)]
    [InlineData("jo adresë", null)]
    public void Address_is_checked_so_the_key_never_leaves_in_the_open(string url, string? want)
    {
        Assert.Equal(want, MidasSource.CleanUrl(url, out var err)); Assert.Equal(want is null, err.Length > 0);
    }

    [Fact]
    public async Task Midas_ping_tells_what_is_wrong()
    {
        async Task<(MidasSource.Link, Midas)> Ping(HttpStatusCode c, string body) { var h = new Midas(_ => (c, body)); return (await MidasSource.PingAsync("abcDEF123456", null, h), h); }
        var (ok, h1) = await Ping(HttpStatusCode.OK, """{"PJCF":{"1":{"PROJECT":"Pallati 7"}}}""");
        Assert.Equal(MidasSource.LinkState.Ok, ok.State); Assert.Contains("Pallati 7", ok.Text);
        Assert.Equal("abcDEF123456", h1.Key); Assert.Equal(MidasSource.DefaultBase.Replace(":443", "") + "/db/UNIT", h1.Asked[0]);
        Assert.Equal(MidasSource.LinkState.BadKey, (await Ping(HttpStatusCode.Unauthorized, "")).Item1.State);
        Assert.Equal(MidasSource.LinkState.NotConnected, (await Ping(HttpStatusCode.NotFound, "{\"message\":\"client does not exist\"}")).Item1.State);
        Assert.Equal(MidasSource.LinkState.Other, (await Ping(HttpStatusCode.InternalServerError, "x")).Item1.State);
        var off = new Midas(_ => throw new HttpRequestException("pa internet"));
        var l = await MidasSource.PingAsync("abcDEF123456", null, off);
        Assert.Equal(MidasSource.LinkState.Offline, l.State);
        Assert.All(new[] { ok.Text, l.Text }, t => Assert.DoesNotContain("abcDEF123456", t));
    }

    [Fact]
    public async Task Midas_pull_with_a_refused_key_stops_at_once_and_leaves_the_old_tables()
    {
        File.WriteAllText(F("NODE.json"), "vjetër");
        var h = new Midas(_ => (HttpStatusCode.Unauthorized, ""));
        var ex = await Assert.ThrowsAsync<MidasSource.RefusedException>(() => MidasSource.PullAsync(_dir, key: "abcDEF123456", handler: h));
        Assert.Equal(MidasSource.LinkState.BadKey, ex.State); Assert.Single(h.Asked); Assert.Equal("vjetër", File.ReadAllText(F("NODE.json")));
    }

    [Fact]
    public void Secret_file_never_holds_the_plain_value()
    {
        static byte[] Flip(byte[] b) => b.Select(x => (byte)(x ^ 0x5A)).ToArray();
        var s = new SecretFile(F("nën/midas.key"), Flip, Flip);
        Assert.Null(s.Load()); Assert.Null(s.SavedAt);
        s.Save("abcDEF123456"); Assert.Equal("abcDEF123456", s.Load()); Assert.NotNull(s.SavedAt);
        Assert.DoesNotContain("abcDEF", File.ReadAllText(s.FilePath));
        s.Save("tjeterCeles1"); Assert.Equal("tjeterCeles1", s.Load());
        // i kopjuar nga një kompjuter tjetër: nuk hapet, dhe nuk rrëzon asgjë
        Assert.Null(new SecretFile(s.FilePath, Flip, _ => throw new InvalidOperationException()).Load());
        s.Delete(); Assert.Null(s.Load());
        // shifrimi i vërtetë i Windows-it
        if (OperatingSystem.IsWindows())
        {
            var w = new SecretFile(F("win.key")); w.Save("abcDEF123456");
            Assert.DoesNotContain("abcDEF", File.ReadAllText(w.FilePath)); Assert.Equal("abcDEF123456", w.Load());
        }
    }

    // ================================================================= Revit

    [Fact]
    public async Task Revit_exports_through_the_users_own_server()
    {
        string work = F("Revit"); var wait = TimeSpan.FromSeconds(60);
        var test = await RevitMcp.TestAsync(FakeRevit.Entry("zhurme")); Assert.True(test.Ok, test.Text);
        var (res, path) = await RevitMcp.ExportAsync(FakeRevit.Entry("ok"), work, t => RevitMcp.Place(t, null, work), wait);
        Assert.True(res.Ok, res.Text); Assert.Equal(Path.Combine(work, "projekti prove", "vk_cad.json"), path);
        Assert.Contains(path!, res.Text); Assert.Empty(Directory.GetFiles(work));
        // i njëjti dokument: përditësohet skedari i projektit të hapur, i vjetri mbetet pranë
        var open = F("vk_cad.json"); File.WriteAllText(open, """{"info":{"doc":"Projekti Prove"},"vjeter":1}""");
        (res, path) = await RevitMcp.ExportAsync(FakeRevit.Entry("ok"), work, t => RevitMcp.Place(t, open, work), wait);
        Assert.Equal(open, path); Assert.Contains("vjeter", File.ReadAllText(open + ".bak")); Assert.DoesNotContain("vjeter", File.ReadAllText(open));
        // një dokument tjetër nuk e prek projektin e hapur
        File.WriteAllText(open, """{"info":{"doc":"Tjetër"}}""");
        Assert.NotEqual(open, (await RevitMcp.ExportAsync(FakeRevit.Entry("ok"), work, t => RevitMcp.Place(t, open, work), wait)).Path);
    }

    [Theory]
    [InlineData("gabim", "vk_cadexport nuk u gjet")]
    [InlineData("bosh", "nuk e shkroi modelin")]
    [InlineData("pakod", "nuk ka mjet")]
    [InlineData("mbyllur", "Revit nuk është instaluar")]
    public async Task Revit_that_fails_says_why_and_changes_nothing(string mode, string why)
    {
        var (res, path) = await RevitMcp.ExportAsync(FakeRevit.Entry(mode), F("Revit"), _ => throw new Exception("nuk duhej"), TimeSpan.FromSeconds(60));
        Assert.False(res.Ok); Assert.Null(path); Assert.Contains(why, res.Text); Assert.Empty(Directory.GetFiles(F("Revit")));
    }

    [Fact]
    public async Task A_server_that_does_not_exist_is_named()
    {
        var r = await RevitMcp.TestAsync(new McpEntry("t", "revit", F("nuk_ka.exe"), Array.Empty<string>(), new Dictionary<string, string>()));
        Assert.False(r.Ok); Assert.Contains("nuk_ka.exe", r.Text);
    }
}
