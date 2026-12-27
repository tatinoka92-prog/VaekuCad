using System.Globalization;
using System.Text.RegularExpressions;

namespace Vk.Core.Sources;

/// <summary>
/// Katet që në Revit quhen bashkë me kuotën ("KATI 1 +2.72"): në fletë kuota shkruhet gjithmonë pranë emrit, prandaj emri mbetet "KATI 1".
/// Emri i Revit-it rri te <see cref="Level.Key"/>, që ndryshimet e ruajtura të planit ta gjejnë katin.
/// </summary>
public static class LevelNames
{
    static readonly Regex Tail = new(@"^(?<n>.*?\S)[\s_:·,;(–-]*(?<![\d.,])(?<v>[±+−-]\s?\d+[.,]\d{1,3})\s*m?\s*\)?$", RegexOptions.CultureInvariant);

    /// <summary>Emri pa kuotën në fund; me <paramref name="elev"/> (mm) vetëm kur është kuota e vetë katit.</summary>
    public static string Bare(string name, double? elev = null)
    {
        var m = Tail.Match(name.Trim()); if (!m.Success) return name;
        string t = m.Groups["v"].Value.Replace(" ", "").Replace(',', '.').Replace('−', '-').TrimStart('±', '+');
        if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || elev is { } z && Math.Abs(v * 1000 - z) > 6) return name;
        string n = m.Groups["n"].Value.TrimEnd(' ', '_', ':', '·', ',', ';', '(', '–', '-'); return n.Any(char.IsLetter) ? n : name;
    }

    /// <summary>Pastron emrat e kateve të burimit dhe katet e elementeve. Kur dy kate do të quheshin njësoj, mbeten si në burim.</summary>
    public static int Clean(VkProject p)
    {
        var to = p.Levels.Select(l => (L: l, N: Bare(l.Name, l.Elev))).ToList(); if (to.All(x => x.N == x.L.Name)) return 0;
        if (to.GroupBy(x => (x.L.Tower, N: x.N.ToUpperInvariant())).Any(g => g.Count() > 1)) return 0;
        var map = new Dictionary<string, string>(StringComparer.Ordinal); int n = 0;
        foreach (var (l, nm) in to) if (nm != l.Name) { map.TryAdd(l.Name, nm); if (l.Key.Length == 0) l.Key = l.Name; l.Name = nm; n++; }
        foreach (var e in p.Elements) { if (map.TryGetValue(e.BaseLevel, out var b)) e.BaseLevel = b; if (map.TryGetValue(e.TopLevel, out var t)) e.TopLevel = t; }
        return n;
    }

    /// <summary>Emri i burimit → emri në fletë, për shënimet e ruajtura me emrin e burimit.</summary>
    public static Dictionary<string, string> Cleaned(VkProject p) =>
        p.Levels.Where(l => l.Key.Length > 0 && l.Key != l.Name && Bare(l.Key, l.Elev) == l.Name).GroupBy(l => l.Key).ToDictionary(g => g.Key, g => g.First().Name);
}
