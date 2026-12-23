using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vk.Core.Rules;

/// <summary>
/// Rregullat në skedar (vk_rregullat.json). Dy nivele: rregullat e studios, që vlejnë për çdo projekt, dhe ato të projektit, që i
/// mbulojnë. Në skedar rrinë vetëm vlerat që ndryshojnë; fushat e tjera marrin vlerën e paracaktuar.
/// </summary>
public static class RuleStore
{
    public const string FileName = "vk_rregullat.json";

    static readonly JsonDocumentOptions Loose = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>Përmbajtja e skedarit; bosh kur nuk ekziston. Skedari i prishur jep gabim me emrin e tij, që të mos punohet me rregulla të gabuara.</summary>
    public static JsonObject Read(string? file)
    {
        if (file is null || !File.Exists(file)) return new JsonObject();
        try
        {
            var text = File.ReadAllText(file);
            return string.IsNullOrWhiteSpace(text) ? new JsonObject() : JsonNode.Parse(text, null, Loose) as JsonObject ?? throw new JsonException("duhet një objekt { … }");
        }
        catch (JsonException ex) { throw new InvalidDataException($"Rregullat te {file} nuk lexohen: {ex.Message}", ex); }
    }

    /// <summary>Rregullat nga skedarët me radhë (studio, projekti): i mëvonshmi mbulon të parin.</summary>
    public static Urim Load(params string?[] files)
    {
        var all = new JsonObject();
        foreach (var f in files) foreach (var kv in Read(f)) Put(all, kv.Key, kv.Value?.DeepClone());
        try { return all.Deserialize<Urim>(VkJson.Options) ?? new Urim(); }
        catch (JsonException ex) { throw new InvalidDataException($"Rregullat te {string.Join(", ", files.Where(f => f is not null && File.Exists(f)))} nuk lexohen: {ex.Message}", ex); }
    }

    // emrat krahasohen pa dallim shkronjash, si te leximi ("LapFactor" = "lapFactor")
    static string? Has(JsonObject o, string key) => o.Select(kv => kv.Key).FirstOrDefault(k => k.Equals(key, StringComparison.OrdinalIgnoreCase));
    static void Put(JsonObject o, string key, JsonNode? v) { if (Has(o, key) is { } old) o.Remove(old); o[key] = v; }

    /// <summary>
    /// Shkruan vlerat e librit te skedari. Ruhen ato që ndryshojnë nga të paracaktuarat, ato që skedari i kishte tashmë, dhe (te
    /// projekti) ato që studio i ka ndryshuar: kështu projekti nuk ndryshon kur më vonë ndryshojnë rregullat e studios. Fushat që libri
    /// nuk i njeh mbeten si janë.
    /// </summary>
    public static void Save(string file, Urim now, Urim? studio = null)
    {
        var o = Read(file);
        var std = new Urim();
        foreach (var f in RuleBook.Fields)
        {
            bool keep = !f.Same(now, std) || (studio is not null && !f.Same(studio, std)) || Has(o, f.JsonKey) is not null;
            if (keep) Put(o, f.JsonKey, JsonSerializer.SerializeToNode(f.Get(now), VkJson.Options));
        }
        if (Path.GetDirectoryName(file) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
        // shkrim i plotë ose aspak: skedari i vjetër mbetet kur shkrimi ndërpritet
        var tmp = file + ".tmp";
        File.WriteAllText(tmp, o.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        File.Move(tmp, file, true);
    }
}
