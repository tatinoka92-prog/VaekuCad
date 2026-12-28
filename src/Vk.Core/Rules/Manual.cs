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
    /// <summary>Kolona e çdo emri boshti (<see cref="ManualFile.Follow"/>); null = skedar i vjetër ose emër i shkruar me dorë, vlen emri.</summary>
    public List<ColumnPlace>? Places { get; set; }
    /// <summary>Hapi i stafave në mbivendosjen mbi soletë (mm); 0 = pluginu (EC8 5.6.3).</summary>
    public double SLap { get; set; }
    /// <summary>Hapi i stafave në zonën kritike lart dhe në nyje (mm); 0 = pluginu.</summary>
    public double STop { get; set; }
    /// <summary>Forma e stafave: bosh = pluginu; perimetri, çifte, romb, rrjetë (<see cref="TieForms"/>).</summary>
    public string Ties { get; set; } = "";
    /// <summary>Mbivendosja e shufrave mbi soletën poshtë këtij kati, në Ø (p.sh. 56); 0 = EC2 8.7.3.</summary>
    public int LapDia { get; set; }
    /// <summary>Shufrat te themeli: bosh = pluginu (këmba jashtë); jashtë, brenda, drejt.</summary>
    public string Foot { get; set; } = "";
    /// <summary>Shufrat te maja e kolonës: bosh = pluginu (kthim 90° brenda); brenda, jashtë, drejt.</summary>
    public string Top { get; set; } = "";
    /// <summary>Seksioni i kolonës i ndryshuar në plugin: "50x60" (cm, b × h); bosh = si në Revit/MIDAS. Vetëm drejtkëndësh.</summary>
    public string Section { get; set; } = "";
    /// <summary>Këmbët e stafave sipas b (vendet në b ku një krah stafe kalon paralel me h), 2…numri i shufrave; 0 = pluginu.</summary>
    public int LegsB { get; set; }
    /// <summary>Këmbët e stafave sipas h; 0 = pluginu.</summary>
    public int LegsH { get; set; }
    /// <summary>Shufrat e vendosura një nga një te "Armimi" (<see cref="ColumnHand"/>); bosh = sipas <see cref="Long"/> ose programit.</summary>
    public string Bars { get; set; } = "";
    /// <summary>Stafat e brendshme të vizatuara me dorë (<see cref="ColumnHand"/>); bosh = sipas formës ose programit; "-" = vetëm e jashtmja.</summary>
    public string Hoops { get; set; } = "";
    /// <summary>Lartësia e zonës së dendur poshtë dhe lart (mm, nga faqja e soletës ose e traut); 0 = lcr e programit (EC8 5.4.3.2.2(4)).</summary>
    public double ZoneBot { get; set; }
    public double ZoneTop { get; set; }

    /// <summary>"50x60" / "50×60" / "500x600" → (b, h) në mm; numrat ≤ 300 janë cm.</summary>
    public static (double B, double H)? ParseSection(string s)
    {
        var m = Regex.Match(Norm(s), @"^(\d+(?:[.,]\d+)?)\s*[X×*]\s*(\d+(?:[.,]\d+)?)$");
        if (!m.Success) return null;
        double V(Group g) { var x = double.Parse(g.Value.Replace(',', '.'), CultureInfo.InvariantCulture); return x <= 300 ? x * 10 : x; }
        double b = V(m.Groups[1]), h = V(m.Groups[2]);
        return b >= 150 && h >= 150 && b <= 3000 && h <= 3000 ? (b, h) : null;
    }

    /// <summary>Format e stafave të seksionit drejtkëndësh (dritarja: ikonat te "Forma").</summary>
    public static readonly string[] TieForms = { "perimetri", "çifte", "romb", "rrjetë" };
    public static readonly string[] FootModes = { "jashtë", "brenda", "drejt" };
    public static readonly string[] TopModes = { "brenda", "jashtë", "drejt" };

    public bool Matches(string revitMark, string grid, string level)
    {
        bool who = Target == "*" || Eq(Target, revitMark) || Eq(Target, grid) || Locations.Any(l => Eq(l, grid));
        bool lev = Level is "" or "*" || Eq(Level, level) || Eq(Sources.LevelNames.Bare(Level), level);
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

    /// <summary>"Ø8/10/15" → (8, 100, 150); "Ø8/10" → (8, 100, 100). Numrat ≤ <paramref name="cmTo"/> janë cm.</summary>
    public static (int Dia, double SCrit, double SNormal)? ParseStirrups(string s, double cmTo = 50)
    {
        s = Norm(s);
        var m = Regex.Match(s, @"^(?:SPIRALE|SP|ST)?\s*Ø?\s*(\d+)\s*/\s*(\d+(?:\.\d+)?)(?:\s*/\s*(\d+(?:\.\d+)?))?$");
        if (!m.Success) return null;
        double Mm(string v) { var x = double.Parse(v, CultureInfo.InvariantCulture); return x <= cmTo ? x * 10 : x; }
        double sc = Mm(m.Groups[2].Value);
        double sn = m.Groups[3].Success ? Mm(m.Groups[3].Value) : sc;
        return (I(m.Groups[1]), sc, sn);
    }

    static int I(Group g) => int.Parse(g.Value, CultureInfo.InvariantCulture);
    static string Norm(string s) => s.Trim().ToUpperInvariant().Replace("%%C", "Ø").Replace("FI", "Ø").Replace("Φ", "Ø").Replace("ø", "Ø")
                                     .Replace("D", "Ø").Replace(",", ".");
}

/// <summary>
/// Ndryshim me dorë për një element që nuk është kolonë (redaktori live): lloji ("tra", "mur", "soletë", "themel"), objektivi
/// (id e elementit ose e linjës) dhe vlerat sipas çelësave të redaktorit, p.sh. "sipër" = "3Ø16", "stafat" = "Ø8/10/20".
/// </summary>
public sealed class ManualEdit
{
    public string Kind { get; set; } = "";
    public string Target { get; set; } = "";
    /// <summary>Përshkrimi për njeriun (marka dhe vendi), vetëm për lexim në vk_manual.json.</summary>
    public string Label { get; set; } = "";
    public Dictionary<string, string> Values { get; set; } = new();
}

/// <summary>Hekur i vizatuar me dorë dhe i njohur si hekur (VKHEKURVIZ): forma në mm reale, Ø, numri dhe elementi.</summary>
public sealed class DrawnBar
{
    public string Id { get; set; } = "";
    /// <summary>Elementi ku bën pjesë ("kolonë:C12", "tra:B3"…); bosh = hekur i lirë i fletës.</summary>
    public string Ref { get; set; } = "";
    public string Sheet { get; set; } = "";
    public int Dia { get; set; }
    public int Count { get; set; } = 1;
    /// <summary>Hapi kur shufrat shpërndahen (mm); 0 = numri i dhënë.</summary>
    public double Spacing { get; set; }
    public string Note { get; set; } = "";
    /// <summary>Kulmet e formës në mm reale (vizatimi × shkalla).</summary>
    public List<P2> Pts { get; set; } = new();
    /// <summary>Formë e mbyllur (stafë): gjatësia merr edhe dy grepat 135°.</summary>
    public bool Closed { get; set; }
    /// <summary>Numri i pozicionit në tabelë (101, 102… që të mos përplaset me pozicionet e pluginit).</summary>
    public int Nr { get; set; }
    /// <summary>Shkalla e pamjes ku u vizatua (1:n).</summary>
    public int Scale { get; set; }
    /// <summary>Copë të njëjta (elementet e tipit).</summary>
    public int Elements { get; set; } = 1;
}

/// <summary>Leximi i vlerave të redaktorit: "3Ø16", "Ø16"/"16", "Ø10/20" (Ø dhe hapi në cm), "Ø8/10/20", numra.</summary>
public static class ManualValues
{
    public static (int N, int D)? Bars(IReadOnlyDictionary<string, string> v, string key) =>
        v.TryGetValue(key, out var s) ? ManualSpec.ParseCount(s) is { } c && c.N > 0 && c.Dia > 0 ? c : null : null;

    public static int? Dia(IReadOnlyDictionary<string, string> v, string key)
    {
        if (!v.TryGetValue(key, out var s)) return null;
        var m = Regex.Match(s.Trim().Replace("%%C", "Ø").Replace("ø", "Ø").Replace("Φ", "Ø"), @"^Ø?\s*(\d+)$");
        return m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : null;
    }

    public static int? Int(IReadOnlyDictionary<string, string> v, string key) =>
        v.TryGetValue(key, out var s) && int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= 0 ? n : null;

    public static double? Num(IReadOnlyDictionary<string, string> v, string key) =>
        v.TryGetValue(key, out var s) && double.TryParse(s.Trim().Replace(",", "."), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : null;

    /// <summary>"Ø10/20" → (10, 200 mm): rrjetë ose hap i njëtrajtshëm.</summary>
    public static (int D, double S)? Mesh(IReadOnlyDictionary<string, string> v, string key) =>
        v.TryGetValue(key, out var s) && ManualSpec.ParseStirrups(s) is { } t ? (t.Dia, t.SCrit) : null;

    /// <summary>"Ø8/10/20" → (8, 100, 200).</summary>
    public static (int Dia, double SCrit, double SNormal)? Stirrups(IReadOnlyDictionary<string, string> v, string key, double cmTo = 50) =>
        v.TryGetValue(key, out var s) ? ManualSpec.ParseStirrups(s, cmTo) : null;
}

public sealed partial class ManualFile
{
    public List<ManualSpec> Columns { get; set; } = new();
    public List<ManualEdit> Edits { get; set; } = new();
    public List<DrawnBar> Drawn { get; set; } = new();
    /// <summary>Trarët e armuar me dorë te dritarja "Armimi": shufrat dhe stafat e vizatuara (<see cref="HandBeam"/>).</summary>
    public List<HandBeam> Beams { get; set; } = new();
    /// <summary>Muret e armuara me dorë te dritarja "Armimi", kat për kat (<see cref="HandWall"/>).</summary>
    public List<HandWall> Walls { get; set; } = new();

    /// <summary>Soletat e armuara me dorë te dritarja "Armimi": rrjetat e paneleve dhe grupet e shufrave (<see cref="HandSlab"/>).</summary>
    public List<HandSlab> Slabs { get; set; } = new();

    /// <summary>Vlerat me dorë të një elementi (bosh kur s'ka).</summary>
    public IReadOnlyDictionary<string, string> Get(string kind, string target) =>
        Edits.LastOrDefault(e => e.Kind == kind && e.Target == target)?.Values ?? (IReadOnlyDictionary<string, string>)new Dictionary<string, string>();

    /// <summary>Vendos (ose fshin kur vlerat janë bosh) ndryshimet e një elementi.</summary>
    public void Set(string kind, string target, IDictionary<string, string> values, string label = "")
    {
        Edits.RemoveAll(e => e.Kind == kind && e.Target == target);
        var v = values.Where(x => !string.IsNullOrWhiteSpace(x.Value)).ToDictionary(x => x.Key, x => x.Value.Trim());
        if (v.Count > 0) Edits.Add(new ManualEdit { Kind = kind, Target = target, Label = label, Values = v });
    }

    public ManualFile Clone() =>
        JsonSerializer.Deserialize<ManualFile>(JsonSerializer.Serialize(this, VkJson.Options), VkJson.Options) ?? new ManualFile();

    public static string PathFor(string? projectFile) =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(projectFile ?? "vk_cad.json")) ?? ".", "vk_manual.json");

    public static ManualFile Load(string? path)
    {
        if (path is null || !File.Exists(path)) return new ManualFile();
        return (JsonSerializer.Deserialize<ManualFile>(File.ReadAllText(path), VkJson.Options) ?? new ManualFile()).Whole();
    }

    /// <summary>Listat që skedari i ka null (ose me rreshta null) bëhen bosh.</summary>
    ManualFile Whole()
    {
        static List<T> L<T>(List<T>? l) where T : class { l ??= new(); l.RemoveAll(x => x is null); return l; }
        Columns = L(Columns); Edits = L(Edits); Drawn = L(Drawn); Beams = L(Beams); Walls = L(Walls); Slabs = L(Slabs);
        foreach (var c in Columns) c.Locations ??= new(); foreach (var e in Edits) e.Values ??= new(); foreach (var w in Walls) w.Levels = L(w.Levels);
        return this;
    }

    public void Save(string path) => Sources.SafeFile.Write(path, JsonSerializer.Serialize(this, VkJson.Options));

    /// <summary>Specifikimi i fundit që përputhet (i futuri më vonë fiton).</summary>
    public ManualSpec? For(string revitMark, string grid, string level) =>
        Columns.LastOrDefault(c => c.Matches(revitMark, grid, level));
}
