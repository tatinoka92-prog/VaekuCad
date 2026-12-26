using System.Text.Json.Serialization;

namespace Vk.Core.Drawing;

/// <summary>
/// Si del plani i strukturave në fletë, kur përdoruesi e ndryshon vetë: shkalla, formati, pjesa që duket (prerja e pamjes) dhe vendi i
/// planit, i legjendës dhe i çelësit të kuotave. Vlerat e paprekura i zgjedh programi (1:100, fleta më e vogël që e nxë, legjenda djathtas
/// poshtë).
/// </summary>
public sealed class PlanPage
{
    /// <summary>Shkallët e gatshme; me dorë lejohet çdo 1:20 … 1:500.</summary>
    public static readonly int[] Scales = { 50, 75, 100, 125, 150, 200 };
    /// <summary>Emri i formatit si te <see cref="SheetOptions.Names"/> (vetëm fletë horizontale).</summary>
    public static readonly (string Key, SheetFormat F)[] Formats_ = { ("A3", Formats.A3), ("A2", Formats.A2H), ("A1", Formats.A1), ("A0", Formats.A0) };

    /// <summary>Shkalla 1:n; 0 = e zgjedh programi.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Scale { get; set; }
    /// <summary>"A3", "A2", "A1", "A0"; null = më e vogla që e nxë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Format { get; set; }
    /// <summary>Pjesa e planit që duket: x0, y0, x1, y1 në mm reale; null = gjithë plani.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double[]? Crop { get; set; }
    /// <summary>Pa vijën e hollë rreth pjesës së prerë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool NoFrame { get; set; }
    /// <summary>Zhvendosja e planit nga vendi i programit (mm letre).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Dx { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Dy { get; set; }
    /// <summary>Një plan për fletë, edhe kur nxënë dy.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool One { get; set; }
    /// <summary>Legjenda dhe çelësi i kuotave: të fikura, ose të zhvendosura (dx, dy mm letre).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool NoLegend { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool NoKey { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double[]? Legend { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double[]? Key { get; set; }

    [JsonIgnore] public bool Auto => Scale == 0 && Format is null && Window is null && Math.Abs(Dx) < 0.05 && Math.Abs(Dy) < 0.05 && !One && !NoLegend && !NoKey && Shift(Legend).Len < 0.05 && Shift(Key).Len < 0.05;

    /// <summary>Pjesa që duket (mm reale), së paku 1 × 1 m.</summary>
    [JsonIgnore] public Box? Window
    {
        get => Crop is { Length: 4 } c && c.All(double.IsFinite) && Math.Abs(c[2] - c[0]) >= 1000 && Math.Abs(c[3] - c[1]) >= 1000 ? new Box(Math.Min(c[0], c[2]), Math.Min(c[1], c[3]), Math.Max(c[0], c[2]), Math.Max(c[1], c[3])) : null;
        set => Crop = value is { } b ? new[] { Math.Round(b.MinX), Math.Round(b.MinY), Math.Round(b.MaxX), Math.Round(b.MaxY) } : null;
    }
    /// <summary>Formati i zgjedhur me dorë; null = automatik.</summary>
    [JsonIgnore] public SheetFormat? Sheet => Formats_.FirstOrDefault(f => string.Equals(f.Key, Format, StringComparison.OrdinalIgnoreCase)).F;
    /// <summary>Shkalla e vlefshme; 0 = automatike.</summary>
    [JsonIgnore] public int Sc => Scale <= 0 ? 0 : Math.Clamp(Scale, 20, 500);

    /// <summary>"1:50 · A2 · pjesa 12.40 × 8.00 m".</summary>
    public string Text()
    {
        var l = new List<string> { Sc > 0 ? $"1:{Sc}" : "shkalla automatike", Sheet?.Name ?? "fleta automatike" }; if (Window is { } w) l.Add($"pjesa {Num.F(w.W / 1000, "0.00")} × {Num.F(w.H / 1000, "0.00")} m");
        if (One) l.Add("një plan për fletë"); if (NoLegend) l.Add("pa legjendë"); if (NoKey) l.Add("pa çelësin e kuotave"); return string.Join(" · ", l);
    }

    public static P2 Shift(double[]? v) => v is { Length: 2 } && v.All(double.IsFinite) ? new P2(v[0], v[1]) : default;
    public static double[]? Pack(P2 v) => v.Len < 0.05 ? null : new[] { Math.Round(v.X, 1), Math.Round(v.Y, 1) };
    public PlanPage Copy() { var c = (PlanPage)MemberwiseClone(); c.Crop = Crop?.ToArray(); c.Legend = Legend?.ToArray(); c.Key = Key?.ToArray(); return c; }
}

public sealed partial class PlanNotes
{
    /// <summary>
    /// Zgjedhjet e fletëve: "*" + kulla = të gjitha planet (të njëjta, që katet të bien njëri mbi tjetrin), emri i katit = vetëm fleta e tij.
    /// </summary>
    [JsonIgnore] public Dictionary<string, PlanPage> Pages { get; private set; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, PlanPage>? PagesSaved { get => Pages.Count > 0 ? Pages : null; set => Pages = value ?? new(); }

    static string Common(string tower) => "*" + tower;
    static string? OwnKey(PlanNotes n, PlanSheet.Floor fl) => fl.Levels.Select(l => l.Name).FirstOrDefault(n.Pages.ContainsKey);

    /// <summary>Kati ka fletën e vet, me zgjedhje të ndryshme nga të tjerat.</summary>
    public bool OwnPage(PlanSheet.Floor fl) => OwnKey(this, fl) is not null;
    /// <summary>Zgjedhjet që vlejnë për katin.</summary>
    public PlanPage PageOf(PlanSheet.Floor fl) => OwnKey(this, fl) is { } k ? Pages[k] : CommonPage(fl.Tower);
    /// <summary>"Optimizo fletët" për planet: formati i përbashkët kur nuk është zgjedhur me dorë ("A3" … "A0"; null = jo).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Fit { get; set; }
    /// <summary>"Optimizo fletët" për fletët e tjera të dritares Plani (piketimi, gërmimi, prerjet): prefiksi → formati. Ruhen dhe kthehen me Ctrl+Z bashkë me planin.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, string>? Fits { get; set; }
    /// <summary>Lloji i mban zgjedhjet e fletës te shënimet e planit.</summary>
    public static bool Holds(string kind) => kind.ToUpperInvariant() is "K-SP" or "K-KP" or "K-GR" or "K-PO";
    /// <summary>Formati i "Optimizo" për një nga këto lloje; null = automatik.</summary>
    public string? FitOf(string kind) => kind.ToUpperInvariant() is var k && k == "K-SP" ? Fit : Fits?.GetValueOrDefault(k);
    /// <summary>Vendos ose heq (null) formatin e llojit.</summary>
    public void SetFit(string kind, string? target)
    {
        string k = kind.ToUpperInvariant(); string? t = target?.ToUpperInvariant() is { } u && SheetFit.Targets.Contains(u) ? u : null; if (k == "K-SP") { Fit = t; return; }
        if (t is not null) (Fits ??= new())[k] = t; else if (Fits is not null) { Fits.Remove(k); if (Fits.Count == 0) Fits = null; }
    }

    /// <summary>Fleta e përbashkët e planeve, me formatin e "Optimizo" kur nuk ka tjetër.</summary>
    public PlanPage CommonPage(string tower) { var c = Raw(tower); if (Fit is null || c.Format is not null) return c; c = c.Copy(); c.Format = Fit; return c; }
    PlanPage Raw(string tower) => Pages.TryGetValue(Common(tower), out var c) ? c : new PlanPage();

    /// <summary>Ndryshon fletën e katit: vetëm atë kur e ka të vetën, përndryshe të gjitha planet.</summary>
    public void EditPage(PlanSheet.Floor fl, Action<PlanPage> f)
    {
        if (OwnKey(this, fl) is { } k) { f(Pages[k]); return; }
        string c = Common(fl.Tower); var g = Raw(fl.Tower).Copy();
        // "Auto" te formati e heq edhe "Optimizo"
        if (Fit is not null) { var seen = CommonPage(fl.Tower).Copy(); f(seen); if (seen.Format is null) Fit = null; }
        f(g); if (g.Auto && !g.NoFrame) Pages.Remove(c); else Pages[c] = g;
    }

    /// <summary>Kati merr fletën e vet, nga zgjedhjet e sotme; me <paramref name="on"/> = false kthehet te ato të përbashkëta.</summary>
    public void SplitPage(PlanSheet.Floor fl, bool on)
    {
        if (on) { if (!OwnPage(fl) && fl.Levels.Count > 0) Pages[fl.Levels[0].Name] = CommonPage(fl.Tower).Copy(); }
        else while (OwnKey(this, fl) is { } k) Pages.Remove(k);
    }

    /// <summary>Zgjedhjet e këtij kati u jepen të gjitha planeve (edhe atyre me fletën e vet).</summary>
    public void SharePage(IEnumerable<PlanSheet.Floor> all, PlanSheet.Floor fl)
    {
        var g = (OwnKey(this, fl) is { } own ? Pages[own] : Raw(fl.Tower)).Copy(); foreach (var f in all.Where(f => f.Tower == fl.Tower)) SplitPage(f, false);
        if (g.Auto && !g.NoFrame) Pages.Remove(Common(fl.Tower)); else Pages[Common(fl.Tower)] = g;
    }

    /// <summary>Kthen fletën e katit si e bën programi.</summary>
    public void AutoPage(PlanSheet.Floor fl) { if (OwnKey(this, fl) is { } k) Pages.Remove(k); else { Pages.Remove(Common(fl.Tower)); Fit = null; } }
}
