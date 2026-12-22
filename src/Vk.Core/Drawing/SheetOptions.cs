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
    public Dictionary<string, string> PerMark { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static SheetOptions Auto { get; } = new();

    public SheetFormat? FormatFor(string mark) =>
        Parse(PerMark.TryGetValue(mark, out var f) ? f : Format);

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
