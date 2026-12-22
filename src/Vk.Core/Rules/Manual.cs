using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Hekuri i futur me dorë nga inxhinieri (komanda VKHEKUR) – ruhet në vk_manual.json pranë vk_cad.json.
/// Pluginu e vendos ashtu siç është dhe e kontrollon (kalon / nuk kalon, sa mungon).
/// </summary>
public sealed class ManualSpec
{
    /// <summary>Marka (K1), aksi (B/3) ose "*".</summary>
    public string Target { get; set; } = "";
    /// <summary>Emri i katit (PERDHE, KATI 1…) ose "*" për të gjitha.</summary>
    public string Level { get; set; } = "*";
    /// <summary>Hekuri gjatësor: "12Ø20" ose "4x3Ø20" (shufra në b × në h).</summary>
    public string Long { get; set; } = "";
    /// <summary>Stafat: "Ø8/10/15" (zona kritike / mesi, cm) ose "Ø8/10".</summary>
    public string Stirrups { get; set; } = "";
    /// <summary>Akset e kolonave kur Target ishte marka e grupit (zgjidhen në kohën e futjes).</summary>
    public List<string> Locations { get; set; } = new();

    public bool Matches(string revitMark, string grid, string level)
    {
        bool who = Target == "*" || Eq(Target, revitMark) || Eq(Target, grid) || Locations.Any(l => Eq(l, grid));
        bool lev = Level is "" or "*" || Eq(Level, level);
        return who && lev;
    }

    static bool Eq(string a, string b) => a.Length > 0 && string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>"12Ø20" → (Ø20, nx, ny) i shpërndarë sipas b/h; "4x3Ø20" → nx=4, ny=3.</summary>
    public static ColumnBars? ParseLong(string s, double b, double h)
    {
        s = Norm(s);
        var m = Regex.Match(s, @"^(\d+)\s*[X×*]\s*(\d+)\s*Ø\s*(\d+)$");
        if (m.Success) return new ColumnBars(I(m.Groups[3]), Math.Max(2, I(m.Groups[1])), Math.Max(2, I(m.Groups[2])));
        m = Regex.Match(s, @"^Ø\s*(\d+)\s+(\d+)\s*[X×*]\s*(\d+)$");
        if (m.Success) return new ColumnBars(I(m.Groups[1]), Math.Max(2, I(m.Groups[2])), Math.Max(2, I(m.Groups[3])));
        m = Regex.Match(s, @"^(\d+)\s*Ø\s*(\d+)$");
        if (!m.Success) return null;
        int n = I(m.Groups[1]), d = I(m.Groups[2]);
        if (n < 4 || n % 2 != 0) return null;
        // 2nx + 2ny − 4 = n, ndarja sipas raportit b/h (në brinjën më të gjatë më shumë shufra)
        int half = n / 2 + 2;          // nx + ny
        ColumnBars? best = null; double bestErr = double.MaxValue;
        for (int nx = 2; nx <= half - 2; nx++)
        {
            int ny = half - nx;
            double err = Math.Abs((nx - 1) / (double)(ny - 1) - b / h);
            if (nx >= 3 && ny >= 3) err -= 10;          // preferohen ≥ 3 për faqe
            if (err < bestErr) { bestErr = err; best = new ColumnBars(d, nx, ny); }
        }
        return best;
    }

    /// <summary>Numri dhe Ø: "12Ø20" → (12, 20); "4x3Ø20" → (10, 20) (drejtkëndësh nx × ny).</summary>
    public static (int N, int Dia)? ParseCount(string s)
    {
        var m = Regex.Match(Norm(s), @"^(\d+)\s*Ø\s*(\d+)$");
        if (m.Success) return (I(m.Groups[1]), I(m.Groups[2]));
        var g = ParseLong(s, 1, 1);
        return g is null ? null : (g.Count, g.Dia);
    }

    /// <summary>"Ø8/10/15" → (8, 100, 150); "Ø8/10" → (8, 100, 100). Numrat ≤ 50 janë cm.</summary>
    public static (int Dia, double SCrit, double SNormal)? ParseStirrups(string s)
    {
        s = Norm(s);
        var m = Regex.Match(s, @"^(?:SPIRALE|SP|ST)?\s*Ø?\s*(\d+)\s*/\s*(\d+(?:\.\d+)?)(?:\s*/\s*(\d+(?:\.\d+)?))?$");
        if (!m.Success) return null;
        double Mm(string v) { var x = double.Parse(v, CultureInfo.InvariantCulture); return x <= 50 ? x * 10 : x; }
        double sc = Mm(m.Groups[2].Value);
        double sn = m.Groups[3].Success ? Mm(m.Groups[3].Value) : sc;
        return (I(m.Groups[1]), sc, sn);
    }

    static int I(Group g) => int.Parse(g.Value, CultureInfo.InvariantCulture);
    static string Norm(string s) => s.Trim().ToUpperInvariant().Replace("%%C", "Ø").Replace("FI", "Ø").Replace("Φ", "Ø").Replace("ø", "Ø")
                                     .Replace("D", "Ø").Replace(",", ".");
}

public sealed class ManualFile
{
    public List<ManualSpec> Columns { get; set; } = new();

    public static string PathFor(string? projectFile) =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(projectFile ?? "vk_cad.json")) ?? ".", "vk_manual.json");

    public static ManualFile Load(string? path)
    {
        if (path is null || !File.Exists(path)) return new ManualFile();
        return JsonSerializer.Deserialize<ManualFile>(File.ReadAllText(path), VkJson.Options) ?? new ManualFile();
    }

    public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, VkJson.Options));

    /// <summary>Specifikimi i fundit që përputhet (i futuri më vonë fiton).</summary>
    public ManualSpec? For(string revitMark, string grid, string level) =>
        Columns.LastOrDefault(c => c.Matches(revitMark, grid, level));
}
