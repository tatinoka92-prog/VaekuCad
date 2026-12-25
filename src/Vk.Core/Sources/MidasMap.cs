using System.Text.Json;
using Vk.Core.Analysis;

namespace Vk.Core.Sources;

/// <summary>
/// Cili element i projektit është cili numër te MIDAS (midas_elementet.json te dosja e projektit, edhe brenda .vaeku). Shkruhet pasi modeli u
/// dërgua: me të forcat kthehen te i njëjti element, edhe te ata që u vizatuan nga zero.
/// </summary>
public sealed class MidasMap
{
    public const string FileName = "midas_elementet.json";

    public DateTime When { get; set; }
    /// <summary>Skedari .mgbx që u ruajt; bosh = nuk u ruajt.</summary>
    public string File { get; set; } = "";
    public int Nodes { get; set; }
    public int Elements { get; set; }
    public bool Analysed { get; set; }
    /// <summary>Shufrat e një kolone ose trari, me radhë nga P1 te P2.</summary>
    public Dictionary<string, List<int>> Bars { get; set; } = new();
    /// <summary>Pllakat e një soletë ose muri.</summary>
    public Dictionary<string, List<int>> Plates { get; set; } = new();
    /// <summary>Kombinimet e dërguara: emri dhe lloji (SGJK, SGJP, SIZ).</summary>
    public Dictionary<string, string> Combos { get; set; } = new();

    public static MidasMap Of(StructModel m, VkProject p, DateTime when)
    {
        var res = new MidasMap { When = when, Nodes = m.Nodes.Count, Elements = m.Bars.Count + m.Plates.Count }; var el = p.Elements.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var g in m.Bars.GroupBy(b => b.Elem)) { P3 o = el.TryGetValue(g.Key, out var e) ? e.P1 : m.At(g.First().A); res.Bars[g.Key] = g.OrderBy(b => (m.At(b.A) - o).Len + (m.At(b.B) - o).Len).Select(b => b.Id).ToList(); }
        foreach (var g in m.Plates.GroupBy(b => b.Elem)) res.Plates[g.Key] = g.Select(b => b.Id).ToList();
        foreach (var c in m.Combos) res.Combos[c.Name] = c.Kind; return res;
    }

    public static MidasMap? Load(string? dir)
    {
        if (dir is null || Path.Combine(dir, FileName) is var f && !System.IO.File.Exists(f)) return null;
        try { return JsonSerializer.Deserialize<MidasMap>(System.IO.File.ReadAllText(f), VkJson.Options); } catch (JsonException) { return null; }
    }

    public void Save(string dir) => SafeFile.Write(Path.Combine(dir, FileName), JsonSerializer.Serialize(this, VkJson.Options));
}
