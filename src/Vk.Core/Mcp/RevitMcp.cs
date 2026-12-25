using System.Text.Json.Nodes;

namespace Vk.Core.Mcp;

/// <summary>
/// VAEKU struct → Revit me MCP: i njëjti server që Urimi ka te Claude për Revit-in. Programi e nis vetë, i dërgon thirrjen e modulit
/// vk_cadexport (me vk_loader) dhe merr vk_cad.json. Serveri dhe modulet mbeten të përdoruesit: programi vetëm i thërret.
/// </summary>
public static class RevitMcp
{
    /// <summary>Çfarë doli nga lidhja: rezultati dhe teksti për përdoruesin.</summary>
    public sealed record Result(bool Ok, string Text);

    /// <summary>Serverët që duken të Revit-it: emri, komanda ose argumentet përmendin "revit" ose "rvt".</summary>
    public static List<McpEntry> Guess(IEnumerable<McpEntry> all) => all.Where(e =>
        new[] { e.Name, e.Command }.Concat(e.Args).Any(s => s.Contains("revit", StringComparison.OrdinalIgnoreCase) || s.Contains("rvt", StringComparison.OrdinalIgnoreCase))).ToList();

    /// <summary>Kodi C# që i shkon Revit-it: kontrollon që moduli kompilohet, pastaj shkruan skedarin.</summary>
    public static string Code(string jsonPath) =>
        "var c = VkLoad.Check(\"vk_cadexport\"); if (!c.StartsWith(\"OK\")) return c; " +
        $"return VkLoad.Run(new[]{{\"vk_cadexport\"}}, \"VkCad.Export\", app, @\"{jsonPath.Replace("\"", "\"\"")}\") + \"\";";

    /// <summary>Mjeti i serverit që ekzekuton kod C# në Revit.</summary>
    static JsonObject? CodeTool(IEnumerable<JsonObject> tools) =>
        tools.Where(t => (t["name"]?.ToString() ?? "") is var n && (n.Contains("send_code", StringComparison.OrdinalIgnoreCase) || n.Contains("execute_code", StringComparison.OrdinalIgnoreCase)
                                                                    || n.Contains("run_code", StringComparison.OrdinalIgnoreCase)))
             .OrderByDescending(t => t["name"]!.ToString().Contains("send_code_to_revit", StringComparison.OrdinalIgnoreCase)).FirstOrDefault();

    /// <summary>Argumentet sipas skemës që jep vetë serveri. Gabim kur ai kërkon diçka që programi nuk e njeh.</summary>
    internal static JsonObject Args(JsonObject tool, string code)
    {
        var schema = tool["inputSchema"] as JsonObject; var props = schema?["properties"] as JsonObject ?? new JsonObject();
        var a = new JsonObject();
        foreach (var (k, v) in props)
        {
            var key = k.ToLowerInvariant().Replace("_", "");
            if (key is "code" or "csharpcode" or "script" or "source") a[k] = code;
            else if (key == "modules") a[k] = new JsonArray("vk_loader");
            else if (key is "usagecontext" or "context") a[k] = v?["enum"] is JsonArray en && !en.Any(x => x?.ToString() == "project") ? en[0]?.DeepClone() : JsonValue.Create("project");
            else if (key is "description" or "purpose" or "reason" or "title" or "taskdescription") a[k] = "VAEKU: eksporti i modelit dhe i armimit te vk_cad.json";
        }
        if (!a.Any(x => x.Value?.ToString() == code)) throw new InvalidOperationException($"Mjeti {tool["name"]} i serverit nuk e ka fushën e kodit; programi nuk di ta thërrasë.");
        var miss = (schema?["required"] as JsonArray)?.Select(x => x!.ToString()).Where(r => !a.ContainsKey(r)).ToList() ?? new();
        if (miss.Count > 0) throw new InvalidOperationException($"Mjeti {tool["name"]} kërkon edhe: {string.Join(", ", miss)}; programi nuk di çfarë t'i japë.");
        return a;
    }

    /// <summary>Provon lidhjen: niset serveri dhe ka mjetin e kodit. Revit-i vetë kontrollohet vetëm te eksporti.</summary>
    public static async Task<Result> TestAsync(McpEntry e, CancellationToken ct = default)
    {
        try
        {
            using var c = await McpClient.StartAsync(e, TimeSpan.FromSeconds(30), ct);
            var tools = await c.ToolsAsync(TimeSpan.FromSeconds(30), ct);
            return CodeTool(tools) is { } t
                ? new(true, $"Serveri \"{e.Name}\" u përgjigj ({(c.ServerName.Length > 0 ? c.ServerName + ", " : "")}{tools.Count} mjete); eksporti bëhet me {t["name"]}.")
                : new(false, $"Serveri \"{e.Name}\" u përgjigj, por asnjë nga {tools.Count} mjetet nuk ekzekuton kod në Revit (p.sh. revit_send_code_to_revit). Duhet ai që përdor Claude për modulet VAEKU.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { return new(false, ex.GetBaseException().Message); }
    }

    /// <summary>
    /// Ku ruhet modeli i sapo marrë: <paramref name="current"/> (skedari i projektit të hapur) kur është i njëjti dokument i Revit-it, që
    /// hekuri me dorë, plani dhe rregullat pranë tij të mbeten; përndryshe një dosje më vete me emrin e dokumentit.
    /// </summary>
    public static string Place(string exported, string? current, string baseDir)
    {
        string name = NameOf(exported);
        if (current is not null && name.Length > 0 && File.Exists(current) && NameOf(current).Equals(name, StringComparison.OrdinalIgnoreCase)) return current;
        var safe = new string(name.Select(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '.' or '(' or ')' ? c : '_').ToArray()).Trim(' ', '.');
        return Path.Combine(baseDir, safe.Length == 0 ? "Revit" : safe[..Math.Min(80, safe.Length)].Trim(' ', '.'), "vk_cad.json");
    }

    /// <summary>Emri i dokumentit te vk_cad.json; te eksportet e vjetra emri i projektit.</summary>
    static string NameOf(string json)
    {
        try
        {
            using var d = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(json));
            if (d.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object || !d.RootElement.TryGetProperty("info", out var i) || i.ValueKind != System.Text.Json.JsonValueKind.Object) return "";
            foreach (var k in new[] { "doc", "name" })
                if (i.TryGetProperty(k, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String && v.GetString() is { } s && s.Trim().Length > 0) return s.Trim();
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or IOException or UnauthorizedAccessException) { }
        return "";
    }

    /// <summary>
    /// Eksporti nga Revit-i i hapur. Modeli shkruhet më parë mënjanë te <paramref name="workDir"/>; <paramref name="place"/> thotë ku shkon
    /// (<see cref="Place"/>). Skedari i vjetër mbetet i paprekur kur eksporti dështon, përndryshe ruhet pranë si .bak.
    /// </summary>
    public static async Task<(Result Res, string? Path)> ExportAsync(McpEntry e, string workDir, Func<string, string> place, TimeSpan timeout, CancellationToken ct = default)
    {
        var tmp = Path.Combine(workDir, $"vk_cad_{Guid.NewGuid():N}.tmp.json");
        try
        {
            Directory.CreateDirectory(workDir);
            using var c = await McpClient.StartAsync(e, TimeSpan.FromSeconds(30), ct);
            var tools = await c.ToolsAsync(TimeSpan.FromSeconds(30), ct);
            var tool = CodeTool(tools) ?? throw new InvalidOperationException($"Serveri \"{e.Name}\" nuk ka mjet që ekzekuton kod në Revit.");
            var (ok, text) = await c.CallAsync(tool["name"]!.ToString(), Args(tool, Code(tmp)), timeout, ct);
            if (!File.Exists(tmp) || new FileInfo(tmp).Length < 20)
                return (new(false, $"Revit-i nuk e shkroi modelin. {(ok ? "Përgjigjja" : "Gabimi")}: {Short(text)}"), null);
            var path = place(tmp);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            if (File.Exists(path)) File.Copy(path, path + ".bak", true);
            File.Move(tmp, path, true);
            return (new(true, Short(text).Replace(tmp, path)), path);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { return (new(false, ex.GetBaseException().Message), null); }
        finally { try { File.Delete(tmp); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }
    }

    static string Short(string s) { s = s.Trim(); return s.Length <= 700 ? s : s[..700] + "…"; }
}
