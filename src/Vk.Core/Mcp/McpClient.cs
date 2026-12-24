using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace Vk.Core.Mcp;

/// <summary>
/// Klient MCP me stdio: nis serverin e përdoruesit (p.sh. atë të Revit-it) siç e nis Claude, i thërret mjetet dhe në fund e mbyll. Mbyllet
/// vetëm procesi që u nis këtu.
/// </summary>
public sealed class McpClient : IDisposable
{
    readonly Process _p;
    readonly ConcurrentDictionary<int, TaskCompletionSource<JsonObject>> _wait = new();
    readonly StringBuilder _err = new();
    readonly object _write = new();
    /// <summary>Rrjedha e gabimeve mbaroi: vetëm atëherë dihet i gjithë shpjegimi i një serveri që u mbyll.</summary>
    readonly ManualResetEventSlim _errEnd = new();
    volatile bool _ended;
    int _id;

    /// <summary>Emri dhe versioni që tha serveri.</summary>
    public string ServerName { get; private set; } = "";

    McpClient(Process p) => _p = p;

    /// <summary>Nis serverin dhe bën "initialize". Gabimi thotë çfarë nuk shkoi (programi nuk gjendet, u mbyll menjëherë …).</summary>
    public static async Task<McpClient> StartAsync(McpEntry e, TimeSpan timeout, CancellationToken ct = default)
    {
        var si = Launch(e.Command, e.Args);
        si.RedirectStandardInput = si.RedirectStandardOutput = si.RedirectStandardError = true;
        si.UseShellExecute = false; si.CreateNoWindow = true;
        si.StandardInputEncoding = new UTF8Encoding(false); si.StandardOutputEncoding = si.StandardErrorEncoding = new UTF8Encoding(false);
        foreach (var (k, v) in e.Env) si.Environment[k] = v;
        Process p;
        try { p = Process.Start(si) ?? throw new InvalidOperationException($"\"{e.Name}\" nuk u nis ({e.Command})."); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or FileNotFoundException or DirectoryNotFoundException)
        { throw new InvalidOperationException($"\"{e.Name}\" nuk u nis: {e.Command} nuk gjendet ose nuk hapet."); }
        var c = new McpClient(p);
        try
        {
            c.Listen();
            var init = await c.Request("initialize", new JsonObject
            {
                ["protocolVersion"] = McpProtocol.Versions[0], ["capabilities"] = new JsonObject(),
                ["clientInfo"] = new JsonObject { ["name"] = "vaeku-studio", ["version"] = typeof(McpClient).Assembly.GetName().Version?.ToString(3) ?? "0" },
            }, timeout, ct);
            c.ServerName = $"{init["serverInfo"]?["name"]} {init["serverInfo"]?["version"]}".Trim();
            c.Send(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/initialized" });
            return c;
        }
        catch { c.Dispose(); throw; }
    }

    /// <summary>
    /// Komanda siç e shkruan Claude te konfigurimi. Te Windows-i "npx", "uvx" … janë skedarë .cmd, që nisen vetëm me cmd.exe.
    /// </summary>
    static ProcessStartInfo Launch(string command, IReadOnlyList<string> args)
    {
        command = Environment.ExpandEnvironmentVariables(command);
        var si = new ProcessStartInfo(command);
        if (OperatingSystem.IsWindows())
        {
            var full = Which(command);
            if (full is not null && Path.GetExtension(full).ToLowerInvariant() is ".cmd" or ".bat")
            {
                si.FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe");
                si.Arguments = "/d /s /c \"" + string.Join(" ", args.Prepend(full).Select(a => $"\"{a.Replace("\"", "\"\"")}\"")) + "\"";
                return si;
            }
            if (full is not null) si.FileName = full;
        }
        foreach (var a in args) si.ArgumentList.Add(Environment.ExpandEnvironmentVariables(a));
        return si;
    }

    static string? Which(string command)
    {
        var exts = Path.HasExtension(command) ? new[] { "" } : new[] { ".exe", ".cmd", ".bat" };
        var dirs = Path.IsPathRooted(command) ? new[] { "" } : (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        foreach (var d in dirs)
            foreach (var x in exts)
                try { var f = Path.Combine(d.Trim('"'), command + x); if (File.Exists(f)) return f; } catch (ArgumentException) { }
        return null;
    }

    void Listen()
    {
        _p.ErrorDataReceived += (_, e) => { if (e.Data is { } l) lock (_err) { if (_err.Length < 8000) _err.AppendLine(l); } else _errEnd.Set(); };
        _p.BeginErrorReadLine();
        new Thread(() =>
        {
            try
            {
                while (_p.StandardOutput.ReadLine() is { } line)
                {
                    if (line.Trim().Length == 0) continue;
                    JsonObject? m;
                    try { m = JsonNode.Parse(line) as JsonObject; } catch (System.Text.Json.JsonException) { continue; }     // një rresht që nuk është JSON (p.sh. një mesazh nisjeje)
                    if (m is null) continue;
                    if (m["method"] is not null)
                    {
                        // serveri mund të pyesë (ping, roots/list): përgjigje, që të mos mbetet në pritje
                        if (m["id"] is { } q)
                            Send(m["method"]!.GetValue<string>() == "ping"
                                ? new JsonObject { ["jsonrpc"] = "2.0", ["id"] = q.DeepClone(), ["result"] = new JsonObject() }
                                : McpProtocol.Error(q, -32601, "Method not found"));
                        continue;
                    }
                    if (m["id"] is JsonValue v && v.TryGetValue<int>(out var id) && _wait.TryRemove(id, out var t)) t.TrySetResult(m);
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException) { }
            _ended = true;
            if (_wait.IsEmpty) return;
            var why = Closed();
            foreach (var k in _wait.Keys) if (_wait.TryRemove(k, out var t)) t.TrySetException(why);
        }) { IsBackground = true, Name = "MCP klienti" }.Start();
    }

    /// <summary>Gabimi "u mbyll" me shpjegimin e serverit, që mund të vijë pak pas mbylljes.</summary>
    IOException Closed() { _errEnd.Wait(2000); return new IOException($"Serveri u mbyll. {Stderr()}".TrimEnd()); }

    string Stderr() { lock (_err) { var s = _err.ToString().Trim(); return s.Length <= 600 ? s : "…" + s[^600..]; } }

    void Send(JsonObject m)
    {
        try { lock (_write) { _p.StandardInput.Write(m.ToJsonString() + "\n"); _p.StandardInput.Flush(); } }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) { }     // e thotë fundi i leximit
    }

    async Task<JsonObject> Request(string method, JsonObject ps, TimeSpan timeout, CancellationToken ct)
    {
        int id = Interlocked.Increment(ref _id);
        var t = new TaskCompletionSource<JsonObject>(TaskCreationOptions.RunContinuationsAsynchronously);
        _wait[id] = t;
        if (_ended || _p.HasExited) { _wait.TryRemove(id, out _); throw await Task.Run(Closed, ct); }
        Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = ps });
        JsonObject r;
        try { r = await t.Task.WaitAsync(timeout, ct); }
        catch (TimeoutException) { _wait.TryRemove(id, out _); throw new TimeoutException($"Serveri nuk u përgjigj për {timeout.TotalSeconds:0} s ({method}). {Stderr()}".TrimEnd()); }
        if (r["error"] is JsonObject e) throw new InvalidOperationException(e["message"]?.ToString() ?? e.ToJsonString());
        return r["result"] as JsonObject ?? new JsonObject();
    }

    public async Task<List<JsonObject>> ToolsAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        var res = new List<JsonObject>(); string? cursor = null;
        for (int page = 0; page < 50; page++)
        {
            var r = await Request("tools/list", cursor is null ? new JsonObject() : new JsonObject { ["cursor"] = cursor }, timeout, ct);
            if (r["tools"] is JsonArray l) res.AddRange(l.OfType<JsonObject>());
            cursor = r["nextCursor"]?.ToString();
            if (string.IsNullOrEmpty(cursor)) break;
        }
        return res;
    }

    /// <summary>Thërret një mjet; kthen tekstin e tij dhe nëse ai vetë tha gabim.</summary>
    public async Task<(bool Ok, string Text)> CallAsync(string tool, JsonObject args, TimeSpan timeout, CancellationToken ct = default)
    {
        var r = await Request("tools/call", new JsonObject { ["name"] = tool, ["arguments"] = args }, timeout, ct);
        var text = string.Join("\n", (r["content"] as JsonArray)?.OfType<JsonObject>().Where(c => c["type"]?.ToString() == "text").Select(c => c["text"]?.ToString() ?? "") ?? Array.Empty<string>());
        if (text.Length == 0 && r["structuredContent"] is { } sc) text = sc.ToJsonString();
        return (!(r["isError"] is JsonValue v && v.TryGetValue<bool>(out var bad) && bad), text);
    }

    public void Dispose()
    {
        try { _p.StandardInput.Close(); } catch (Exception ex) when (ex is IOException or InvalidOperationException) { }
        try { if (!_p.WaitForExit(2000)) _p.Kill(true); } catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        _p.Dispose();
    }
}
