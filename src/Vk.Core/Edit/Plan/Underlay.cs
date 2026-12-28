using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vk.Core.Edit;

/// <summary>Një vijë e sfondit: shtresa dhe pikat si numra të plotë në 0.1 mm nga origjina e vizatimit (x0, y0, x1, y1 …).</summary>
public sealed class UnderPath
{
    public int L { get; set; }
    public int[] P { get; set; } = Array.Empty<int>();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool C { get; set; }
    [JsonIgnore] public int Count => P.Length / 2;
    public P2 At(int i) => new(P[2 * i] / 10.0, P[2 * i + 1] / 10.0);
    [JsonIgnore] public IEnumerable<P2> Pts => Enumerable.Range(0, Count).Select(At);
}

/// <summary>Një shkrim i sfondit: cepi poshtë majtas, lartësia (mm) dhe këndi (gradë).</summary>
public sealed class UnderText
{
    public int L { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double H { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double A { get; set; }
    public string S { get; set; } = "";
}

/// <summary>
/// Një vizatim i lexuar nga DWG ose DXF: vetëm vijat dhe shkrimet, në mm, me origjinën te mesi i tyre (vizatimet me koordinata shtetërore janë
/// miliona metra larg zeros). Ndryshon vetëm kur lexohet përsëri nga skedari.
/// </summary>
public sealed class UnderDrawing
{
    public string Id { get; set; } = "";
    /// <summary>Emri i skedarit, pa dosjen.</summary>
    public string Name { get; set; } = "";
    /// <summary>Ku ishte origjina jonë te skedari (mm).</summary>
    public P2 Origin { get; set; }
    /// <summary>Njësia: sa mm është një njësi e skedarit.</summary>
    public double Unit { get; set; } = 1;
    /// <summary>Njësia u mor nga madhësia e vizatimit, jo nga skedari.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Guessed { get; set; }
    public List<string> Layers { get; set; } = new();
    /// <summary>Shtresat që ishin të fikura te skedari.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Hidden { get; set; }
    public List<UnderPath> Paths { get; set; } = new();
    public List<UnderText> Texts { get; set; } = new();

    [JsonIgnore] public Box Bounds { get { var b = Box.Empty; foreach (var p in Paths) for (int i = 0; i < p.Count; i++) b.Add(p.At(i)); return b; } }
    /// <summary>Sa vija ka çdo shtresë.</summary>
    public int[] Counts() { var n = new int[Layers.Count]; foreach (var p in Paths) n[p.L]++; foreach (var t in Texts) n[t.L]++; return n; }

    /// <summary>
    /// Njësia kur skedari nuk e thotë: ajo (mm, cm, m) që e bën vizatimin më afër 30 m, d.m.th. mes 10 dhe 95 m për mm dhe cm.
    /// </summary>
    public static double GuessUnit(double size) => new[] { 10.0, 1, 1000 }.MinBy(u => Math.Abs(Math.Log(Math.Max(size, 1e-6) * u / 30000)));
}

/// <summary>Skedari i sfondeve të projektit (vk_sfondet.json): vizatimet e lexuara. Vendosja e tyre te planet është te shënimet (<see cref="PlanUnder"/>).</summary>
public sealed class UnderFile
{
    public const string FileName = "vk_sfondet.json";
    public string Schema { get; set; } = "vk-sfondet/1";
    public List<UnderDrawing> Drawings { get; set; } = new();
    static readonly JsonSerializerOptions Tight = new(VkJson.Options) { WriteIndented = false };

    public static UnderFile Load(string? path)
    {
        if (path is null || !File.Exists(path)) return new();
        using var s = File.OpenRead(path); var f = JsonSerializer.Deserialize<UnderFile>(s, VkJson.Options) ?? new();
        (f.Drawings ??= new()).RemoveAll(d => d is null || d.Id.Length == 0);
        foreach (var d in f.Drawings) { d.Paths.RemoveAll(p => p.L < 0 || p.L >= d.Layers.Count || p.Count < 2); d.Texts.RemoveAll(t => t.L < 0 || t.L >= d.Layers.Count); }
        return f;
    }
    /// <summary>Ruan vizatimet; pa asnjë, skedari hiqet.</summary>
    public void Save(string path)
    {
        if (Drawings.Count == 0) { if (File.Exists(path)) File.Delete(path); return; }
        Sources.SafeFile.Write(path, JsonSerializer.Serialize(this, Tight));
    }
}

/// <summary>Vendosja e një vizatimi nën planin e një kati: pika p e vizatimit bie te At + p·Scale e kthyer me Rot.</summary>
public sealed class PlanUnder
{
    public string Id { get; set; } = "";
    /// <summary>Vizatimi te <see cref="UnderFile"/>.</summary>
    public string Drawing { get; set; } = "";
    /// <summary>Kati (id e nivelit); të gjitha katet kur <see cref="All"/>.</summary>
    public string Level { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool All { get; set; }
    public P2 At { get; set; }
    /// <summary>Gradë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Rot { get; set; }
    public double Scale { get; set; } = 1;
    /// <summary>Shtresat e fikura.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Off { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Hide { get; set; }
    /// <summary>Mausi nuk ngjitet te vijat e tij.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool NoSnap { get; set; }

    public PlanUnder Copy() { var c = (PlanUnder)MemberwiseClone(); c.Off = Off?.ToList(); return c; }
    public bool On(Level l) => All || Level == l.Id || l.Id.StartsWith(Level + "@@", StringComparison.Ordinal);
    public P2 Map(P2 p) => At + (p * Scale).Rot(Rot * Math.PI / 180);
    public P2 Back(P2 q) => (q - At).Rot(-Rot * Math.PI / 180) / Scale;

    /// <summary>
    /// Vendosja me pika: <paramref name="a"/> (ku duket tani) shkon te <paramref name="toA"/>. Me çiftin e dytë kthehet që drejtimi a→b të bjerë te toA→toB;
    /// <paramref name="scale"/> = ndryshon edhe madhësia, që edhe b të bjerë fiks te toB.
    /// </summary>
    public void Align(P2 a, P2 toA, P2? b = null, P2? toB = null, bool scale = false)
    {
        var p = Back(a);
        if (b is { } b1 && toB is { } b2 && (b1 - a).Len > 1 && (b2 - toA).Len > 1)
        {
            P2 u = b1 - a, v = b2 - toA; Rot = Norm(Rot + (Math.Atan2(v.Y, v.X) - Math.Atan2(u.Y, u.X)) * 180 / Math.PI); if (scale) Scale *= v.Len / u.Len;
        }
        At = toA - (p * Scale).Rot(Rot * Math.PI / 180);
    }
    /// <summary>Këndi në (−180, 180], i rrumbullakosur kur është praktikisht i plotë.</summary>
    public static double Norm(double d) { d %= 360; if (d > 180) d -= 360; if (d <= -180) d += 360; double r = Math.Round(d, 2); return (Math.Abs(d - r) < 5e-4 ? r : d) + 0.0; }
    /// <summary>Kthen ose zmadhon rreth një pike që mbetet në vend.</summary>
    public void Around(P2 fix, double? rot = null, double? scale = null) { var p = Back(fix); if (rot is { } r) Rot = Norm(r); if (scale is > 0 and var s) Scale = s; At = fix - (p * Scale).Rot(Rot * Math.PI / 180); }
}
