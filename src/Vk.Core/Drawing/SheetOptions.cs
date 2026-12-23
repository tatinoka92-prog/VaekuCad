namespace Vk.Core.Drawing;

/// <summary>
/// Zgjedhja me dorë e fletës (VKKOLONA → Formati): një format për të gjitha fletët
/// ose për një markë të caktuar ("K1" → "A1V"). Null = automatik (A2 → A1V → A0V).
/// </summary>
public sealed class SheetOptions
{
    public string? Format { get; set; }
    /// <summary>Shkalla e prerjeve (10, 20, 25); null = automatike.</summary>
    public int? SectionScale { get; set; }
    /// <summary>Shkalla e pamjes (kolonat/muret 50, 75, 100); null = automatike (fleta më e vogël që e nxë).</summary>
    public int? ViewScale { get; set; }
    /// <summary>Shkalla e detajeve (nyjet e kolonës, arkitrat: 20, 25, 50); null = automatike (1:25, 1:50 kur nuk nxë).</summary>
    public int? DetailScale { get; set; }
    /// <summary>
    /// Formati për një element ("K1" → "A1V", "KAFAZI 1" → "A1V") ose për një lloj flete ("K-M" → "A1V"). Formati, shkallët
    /// <see cref="Format"/>, <see cref="ViewScale"/>, <see cref="SectionScale"/> pa markë vlejnë vetëm për kolonat (K-K).
    /// </summary>
    public Dictionary<string, string> PerMark { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Shkalla e pamjes për një element ose lloj flete (si <see cref="PerMark"/>).</summary>
    public Dictionary<string, int> ViewPerMark { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Shkalla e prerjeve për një element ose lloj flete (si <see cref="PerMark"/>).</summary>
    public Dictionary<string, int> SectionPerMark { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Shkalla e detajeve për një element ose lloj flete (si <see cref="PerMark"/>).</summary>
    public Dictionary<string, int> DetailPerMark { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static SheetOptions Auto { get; } = new();

    public SheetFormat? FormatFor(string mark) =>
        Parse(PerMark.TryGetValue(mark, out var f) ? f : Format);

    /// <summary>
    /// Zgjedhja me dorë për elementin: markat me radhë (p.sh. muri, pastaj kafazi), pastaj lloji i fletës ("K-M").
    /// Për kolonat (K-K) vlejnë edhe zgjedhjet pa markë.
    /// </summary>
    public SheetFormat? FormatFor(string sheet, params string[] marks)
    {
        foreach (var m in marks.Append(sheet)) if (m.Length > 0 && PerMark.TryGetValue(m, out var f)) return Parse(f);
        return sheet == "K-K" ? Parse(Format) : null;
    }
    public int? ViewFor(string sheet, params string[] marks) => Pick(ViewPerMark, sheet, marks) ?? (sheet == "K-K" ? ViewScale : null);
    public int? SectionFor(string sheet, params string[] marks) => Pick(SectionPerMark, sheet, marks) ?? (sheet == "K-K" ? SectionScale : null);
    public int? DetailFor(string sheet, params string[] marks) => Pick(DetailPerMark, sheet, marks) ?? (sheet == "K-K" ? DetailScale : null);
    static int? Pick(Dictionary<string, int> d, string sheet, string[] marks)
    {
        foreach (var m in marks.Append(sheet)) if (m.Length > 0 && d.TryGetValue(m, out var v) && v > 0) return v;
        return null;
    }

    /// <summary>
    /// Vendos zgjedhjen për një markë ose lloj flete (bosh = të gjitha kolonat). "Auto" / 0 / null fshin zgjedhjen.
    /// Kthen gabimin kur formati ose shkalla nuk njihen.
    /// </summary>
    public string? Set(string? key, string? format, int? view, int? section, int? detail = null)
    {
        key = (key ?? "").Trim();
        if (format is not null)
        {
            var name = Names.FirstOrDefault(n => n.Equals(format.Trim(), StringComparison.OrdinalIgnoreCase));
            if (name is null && Parse(format) is null) return $"Format i panjohur: {format}. Të mundshmit: {string.Join(", ", Names)}.";
            name ??= Parse(format)!.Name;
            bool auto = name == "Auto";
            if (key.Length == 0) Format = auto ? null : name;
            else if (auto) PerMark.Remove(key); else PerMark[key] = name;
        }
        if (view is int v)
        {
            if (v != 0 && !ViewScales.Contains(v)) return $"Shkalla e pamjes 1:{v} nuk lejohet (1:{string.Join(", 1:", ViewScales)}).";
            if (key.Length == 0) ViewScale = v == 0 ? null : v;
            else if (v == 0) ViewPerMark.Remove(key); else ViewPerMark[key] = v;
        }
        if (section is int c)
        {
            if (c != 0 && !SectionScales.Contains(c)) return $"Shkalla e prerjeve 1:{c} nuk lejohet (1:{string.Join(", 1:", SectionScales)}).";
            if (key.Length == 0) SectionScale = c == 0 ? null : c;
            else if (c == 0) SectionPerMark.Remove(key); else SectionPerMark[key] = c;
        }
        if (detail is int dt)
        {
            if (dt != 0 && !DetailScales.Contains(dt)) return $"Shkalla e detajeve 1:{dt} nuk lejohet (1:{string.Join(", 1:", DetailScales)}).";
            if (key.Length == 0) DetailScale = dt == 0 ? null : dt;
            else if (dt == 0) DetailPerMark.Remove(key); else DetailPerMark[key] = dt;
        }
        return null;
    }

    public static readonly int[] ViewScales = { 50, 75, 100 };
    public static readonly int[] SectionScales = { 10, 20, 25 };
    public static readonly int[] DetailScales = { 20, 25, 50 };

    public static SheetFormat? Parse(string? name) =>
        (name ?? "").Trim().ToUpperInvariant().Replace(" ", "").Replace("VERTIKAL", "V").Replace("HORIZONTAL", "H") switch
        {
            "A3" => Formats.A3,
            "A3V" => Formats.A3V,
            "A2" or "A2V" => Formats.A2,
            "A2H" => Formats.A2H,
            "A1" or "A1H" => Formats.A1,
            "A1V" => Formats.A1V,
            "A0" or "A0H" => Formats.A0,
            "A0V" => Formats.A0V,
            _ => null,
        };

    public static readonly string[] Names = { "Auto", "A3V", "A2", "A1V", "A0V", "A3", "A2H", "A1", "A0" };
}
