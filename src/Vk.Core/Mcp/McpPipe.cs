using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;

namespace Vk.Core.Mcp;

/// <summary>
/// Kanali lokal ndërmjet urës (VkMcp.exe) dhe pluginit: named pipe vetëm për përdoruesin aktual,
/// një mesazh JSON-RPC për rresht. Pa port rrjeti, pa firewall.
/// </summary>
public static class McpPipe
{
    static readonly UTF8Encoding Utf8 = new(false);

    /// <summary>
    /// Serveri (brenda AutoCAD-it): pret lidhje njëra pas tjetrës; çdo rresht i dërgohet <paramref name="handle"/>
    /// dhe përgjigjja (nëse ka) kthehet në një rresht. Punon në një thread të vetin derisa të anulohet.
    /// </summary>
    public static Thread Serve(string pipeName, Func<JsonObject, JsonObject?> handle, Action<Exception>? onError, CancellationToken ct)
    {
        // instanca e radhës hapet sapo pranohet një lidhje, që kanali të mos mbetet kurrë pa server
        // (përndryshe një klient që lidhet në atë çast merr "connection reset"); çdo lidhje trajtohet më vete
        var t = new Thread(() =>
        {
            while (!ct.IsCancellationRequested)
            {
                NamedPipeServerStream? server = null;
                try
                {
                    server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    server.WaitForConnectionAsync(ct).GetAwaiter().GetResult();
                    var conn = server;
                    server = null;
                    Task.Run(() => Session(conn, handle, onError, ct));
                }
                catch (OperationCanceledException) { break; }
                catch (Exception e) { onError?.Invoke(e); Thread.Sleep(200); }
                finally { server?.Dispose(); }
            }
        }) { IsBackground = true, Name = "VAEKU MCP" };
        t.Start();
        return t;
    }

    static void Session(NamedPipeServerStream conn, Func<JsonObject, JsonObject?> handle, Action<Exception>? onError, CancellationToken ct)
    {
        try
        {
            using (conn)
            using (var reader = new StreamReader(conn, Utf8, false, 1 << 16, leaveOpen: true))
            using (var writer = new StreamWriter(conn, Utf8, 1 << 16, leaveOpen: true) { AutoFlush = true, NewLine = "\n" })
            {
                string? line;
                while (!ct.IsCancellationRequested && (line = reader.ReadLine()) is not null)
                {
                    if (line.Trim().Length == 0) continue;
                    JsonObject? resp;
                    try
                    {
                        resp = JsonNode.Parse(line) is JsonObject msg ? handle(msg)
                             : McpProtocol.Error(null, -32600, "Invalid request");
                    }
                    catch (Exception e) { resp = McpProtocol.Error(null, -32700, "Parse error: " + e.Message); }
                    if (resp is not null) writer.WriteLine(resp.ToJsonString());
                }
            }
        }
        catch (IOException) { /* klienti u mbyll */ }
        catch (Exception e) { onError?.Invoke(e); }
    }

    /// <summary>
    /// Klienti (ura): dërgon një mesazh dhe pret përgjigjen. null kur pluginu nuk përgjigjet
    /// (AutoCAD-i i mbyllur ose pluginu i pangarkuar).
    /// </summary>
    public static JsonObject? Send(string pipeName, JsonObject msg, int connectMs = 1500)
    {
        using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
        try { client.Connect(connectMs); }
        catch (TimeoutException) { return null; }
        catch (IOException) { return null; }
        using var writer = new StreamWriter(client, Utf8, 1 << 16, leaveOpen: true) { AutoFlush = true, NewLine = "\n" };
        using var reader = new StreamReader(client, Utf8, false, 1 << 16, leaveOpen: true);
        writer.WriteLine(msg.ToJsonString());
        if (msg["id"] is null) return null;               // njoftim: pa përgjigje
        var line = reader.ReadLine();
        return line is null ? null : JsonNode.Parse(line) as JsonObject;
    }
}
