using System.Text.Json.Serialization;

namespace Vk.Core;

/// <summary>
/// Konsola e kolonës (bazament për tra parafabrikat, urë vinçi…), EC2 6.5 dhe Aneksi J.3.
/// Nga Revit (vk_cadexport: forma "konsol" e lidhur me kolonën) ose nga JSON. Gjatësitë në mm, forcat në kN.
/// </summary>
public sealed class Corbel
{
    /// <summary>Faqja e kolonës ku del konsola, në akset lokale të kolonës: "+x" | "-x" | "+y" | "-y".</summary>
    public string Face { get; set; } = "+x";
    /// <summary>Kuota e sipërme e konsolës (absolute, mm).</summary>
    public double Top { get; set; }
    /// <summary>Gjerësia bc sipas faqes; 0 → gjerësia e faqes së kolonës.</summary>
    public double Width { get; set; }
    /// <summary>Lartësia hc te faqja e kolonës.</summary>
    public double Depth { get; set; }
    /// <summary>Lartësia në skaj (fundi i pjerrët); 0 → e njëjtë me hc.</summary>
    public double OuterDepth { get; set; }
    /// <summary>Dalja lc nga faqja e kolonës.</summary>
    public double Length { get; set; }
    /// <summary>Largësia ac e ngarkesës nga faqja e kolonës.</summary>
    public double LoadAt { get; set; }
    /// <summary>Forca vertikale e projektimit FEd (kN).</summary>
    public double FEd { get; set; }
    /// <summary>Forca horizontale e projektimit HEd (kN); mungon → 0.2·FEd (praktikë, si ACI 318 16.5.3.5).</summary>
    public double? HEd { get; set; }
    /// <summary>Pllaka e mbështetjes: gjatësia sipas daljes; 0 → max(100, 0.2·hc).</summary>
    public double PlateLength { get; set; }
    /// <summary>Pllaka e mbështetjes: gjerësia sipas faqes; 0 → bc.</summary>
    public double PlateWidth { get; set; }
    public string Mark { get; set; } = "";
    public string Source { get; set; } = "";

    /// <summary>Normalja e faqes (nga kolona drejt konsolës) në koordinatat lokale të kolonës.</summary>
    [JsonIgnore]
    public P2 Normal => Face.Trim().ToLowerInvariant() switch
    {
        "-x" => new P2(-1, 0),
        "+y" or "y" => new P2(0, 1),
        "-y" => new P2(0, -1),
        _ => new P2(1, 0),
    };
    public Corbel Copy() => (Corbel)MemberwiseClone();
    [JsonIgnore] public bool AlongY => Math.Abs(Normal.Y) > 0.5;
    [JsonIgnore] public double Ho => OuterDepth > 0 ? Math.Min(OuterDepth, Depth) : Depth;
    [JsonIgnore] public double HEdEff => HEd ?? 0.2 * FEd;
    [JsonIgnore] public bool HEdDefault => HEd is null;
    [JsonIgnore] public double PlateL => PlateLength > 0 ? PlateLength : Math.Max(100, 0.2 * Depth);

    /// <summary>Lartësia e konsolës në largësinë x nga faqja (fundi i pjerrët nga hc te faqja në ho te skaji).</summary>
    public double DepthAt(double x) => Length <= 0 ? Depth : Depth - (Depth - Ho) * Math.Clamp(x / Length, 0, 1);
}
