using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Vk.Core.Rules;

/// <summary>
/// Ndryshimi i rregullave me një objekt JSON të pjesshëm ({"concrete":"C35/45","class":"DCH"}): Claude, ChatGPT dhe pluginu (get_rules / set_rules).
/// Vlerat që rrjedhin nga të tjerat (fck, fyd …) tregohen, por nuk jepen.
/// </summary>
public static class RulesPatch
{
    /// <summary>Edhe vlerat bosh shkruhen: pa këtë "concrete" i pacaktuar mungonte dhe refuzohej si rregull i panjohur.</summary>
    static readonly JsonSerializerOptions All = new(VkJson.Options) { DefaultIgnoreCondition = JsonIgnoreCondition.Never };

    static readonly HashSet<string> Writable = typeof(Urim).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.SetMethod is { IsPublic: true }).Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
    static readonly (string Class, double Fck)[] Classes = new[] { "C12/15", "C16/20", "C20/25", "C25/30", "C28/35", "C30/37", "C32/40", "C35/45", "C40/50", "C45/55", "C50/60", "C55/67", "C60/75", "C70/85", "C80/95", "C90/105" }.Select(c => (c, Eurocode.Fck(c))).ToArray();

    public static JsonObject Json(Urim r) => (JsonObject)JsonNode.Parse(JsonSerializer.Serialize(r, All))!;

    /// <summary>Rregullat me ndryshimet e dhëna, ose gabimi (çelës i panjohur, vlerë që nuk lexohet). Asgjë nuk zbatohet këtu.</summary>
    public static (Urim? Rules, string Error) Apply(Urim now, JsonObject? patch)
    {
        if (patch is null || patch.Count == 0) return (null, "Jep rules si objekt JSON, p.sh. {\"class\":\"DCH\"}.");
        var cur = Json(now); var keys = cur.Select(x => x.Key).ToList();
        foreach (var kv in patch)
        {
            // "LapFactor" dhe "lapFactor" janë e njëjta fushë
            if (keys.FirstOrDefault(k => k.Equals(kv.Key, StringComparison.OrdinalIgnoreCase)) is not { } key)
            {
                var near = keys.Where(k => Writable.Contains(k) && (k.Contains(kv.Key, StringComparison.OrdinalIgnoreCase) || kv.Key.Contains(k, StringComparison.OrdinalIgnoreCase))).Take(6).ToList();
                return (null, $"Rregull i panjohur: {kv.Key}.{(near.Count > 0 ? " Të ngjashëm: " + string.Join(", ", near) + "." : "")} Emrat i jep get_rules.");
            }
            if (!Writable.Contains(key))
            {
                string from = key is "fck" or "fcd" ? " Jep concrete, p.sh. {\"concrete\":\"C35/45\"}." : key is "fyk" or "fyd" ? " Jep steel, p.sh. {\"steel\":\"B500C\"}." : "";
                return (null, $"{key} llogaritet nga rregullat e tjera dhe nuk ndryshohet vetë.{from}");
            }
            var v = kv.Value?.DeepClone();
            if (key is "concrete" or "steel" && v is not null)
            {
                string s = v.ToString().Trim().ToUpperInvariant().Replace(" ", ""); var (ok, fixedValue, hint) = key == "concrete" ? Concrete(s) : Steel(s);
                if (!ok) return (null, hint); v = fixedValue is null ? null : JsonValue.Create(fixedValue);
            }
            cur[key] = v;
        }
        try { return (JsonSerializer.Deserialize<Urim>(cur.ToJsonString(), VkJson.Options) ?? throw new JsonException("bosh"), ""); }
        catch (JsonException ex) { return (null, $"Vlera nuk lexohet: {ex.Message}"); }
    }

    /// <summary>"C35/45", "C35" ose "35" (fck) → klasa e EC2 Tab. 3.1; bosh = si te modeli.</summary>
    static (bool Ok, string? Value, string Hint) Concrete(string s)
    {
        if (s.Length == 0) return (true, null, "");
        var m = Regex.Match(s, @"^C?(\d+)(?:/(\d+))?$");
        if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out double f) && Classes.FirstOrDefault(c => c.Fck == f).Class is { } c0 && (!m.Groups[2].Success || c0 == $"C{m.Groups[1].Value}/{m.Groups[2].Value}")) return (true, c0, "");
        return (false, null, $"Klasa e betonit '{s}' nuk njihet: {string.Join(", ", Classes.Select(c => c.Class))}.");
    }

    /// <summary>"B500C", "S500", "500" … (fyk 400–600 MPa, EC2 3.2.2(3)); bosh = si te modeli.</summary>
    static (bool Ok, string? Value, string Hint) Steel(string s)
    {
        if (s.Length == 0) return (true, null, "");
        var m = Regex.Match(s, @"^([A-Z]*)(\d{3})([ABC]?)$");
        if (m.Success && double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) is >= 400 and <= 600) return (true, m.Groups[1].Length == 0 ? $"B{m.Groups[2].Value}{(m.Groups[3].Length > 0 ? m.Groups[3].Value : "C")}" : s, "");
        return (false, null, $"Çeliku '{s}' nuk njihet: p.sh. B500C, B500B, B450C (fyk 400–600 MPa).");
    }
}
