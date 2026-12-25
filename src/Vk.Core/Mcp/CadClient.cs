using System.Text.Json.Nodes;
using Vk.Core.Drawing;

namespace Vk.Core.Mcp;

/// <summary>
/// VAEKU struct → AutoCAD: fletët e gatshme i dërgohen pluginit VaekuCad nga i njëjti kanal lokal që përdor Claude
/// (named pipe, vetëm përdoruesi aktual). Pluginu vetëm i vizaton (mjeti draw_pack).
/// </summary>
public static class CadClient
{
    /// <summary>A është hapur AutoCAD-i me pluginun? (ping; pa prekur vizatimin).</summary>
    public static bool IsUp(string pipe = McpCatalog.PipeName, int connectMs = 300)
    {
        try { return McpPipe.Send(pipe, new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = "ping" }, connectMs)?["result"] is not null; }
        catch (Exception) { return false; }
    }

    /// <summary>
    /// Dërgon paketat një nga një. Kthen true kur u vizatuan të gjitha, me tekstin e pluginit; false me arsyen (AutoCAD-i i mbyllur,
    /// një komandë në mes, asnjë vizatim i hapur, plugin i vjetër). Skedarët e përkohshëm fshihen gjithmonë.
    /// </summary>
    public static (bool Ok, string Text) Draw(IEnumerable<SheetPack> packs, bool layouts, string pipe = McpCatalog.PipeName, string? tempDir = null)
    {
        var dir = tempDir ?? Path.Combine(Path.GetTempPath(), "VAEKU");
        var texts = new List<string>();
        foreach (var pack in packs)
        {
            var file = Path.Combine(dir, $"{pack.Prefix}{Guid.NewGuid():N}.vkpack");
            try
            {
                pack.Save(file);
                var res = McpPipe.Send(pipe, new JsonObject
                {
                    ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = "tools/call",
                    ["params"] = new JsonObject
                    {
                        ["name"] = "draw_pack",
                        ["arguments"] = new JsonObject { ["path"] = file, ["layouts"] = layouts },
                    },
                }, 3000);
                if (res is null)
                    return (false, "AutoCAD-i nuk u përgjigj. Hape AutoCAD-in me pluginun VaekuCad dhe një vizatim, pastaj provo sërish.");
                if (res["error"]?["message"]?.GetValue<string>() is { } err)
                    return (false, err.Contains("draw_pack") ? "Pluginu VaekuCad në AutoCAD është version i vjetër: instalo versionin e fundit." : err);
                string text = res["result"]?["content"]?[0]?["text"]?.GetValue<string>() ?? "";
                if (res["result"]?["isError"]?.GetValue<bool>() == true) return (false, text);
                texts.Add(text.TrimEnd());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return (false, "Lidhja me AutoCAD-in u ndërpre: " + ex.Message);
            }
            finally { try { File.Delete(file); } catch (IOException) { } }
        }
        return (true, string.Join("\n", texts));
    }
}
