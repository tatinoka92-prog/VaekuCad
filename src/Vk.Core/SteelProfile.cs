namespace Vk.Core;

/// <summary>
/// Profil çeliku I (HEA, HEB, IPE) për kolonat çelik–beton (EN 1994-1-1): h, b, tw, tf (mm).
/// Në koordinatat e profilit: shpina sipas y (lartësia h), fllanxhat sipas x (gjerësia b).
/// </summary>
public sealed record SteelProfile(string Name, double H, double B, double Tw, double Tf)
{
    static readonly Dictionary<string, (double H, double B, double Tw, double Tf)> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["HEA200"] = (190, 200, 6.5, 10), ["HEA220"] = (210, 220, 7, 11), ["HEA240"] = (230, 240, 7.5, 12),
        ["HEA260"] = (250, 260, 7.5, 12.5), ["HEA280"] = (270, 280, 8, 13), ["HEA300"] = (290, 300, 8.5, 14),
        ["HEA320"] = (310, 300, 9, 15.5), ["HEA340"] = (330, 300, 9.5, 16.5), ["HEA360"] = (350, 300, 10, 17.5),
        ["HEA400"] = (390, 300, 11, 19),
        ["HEB160"] = (160, 160, 8, 13), ["HEB180"] = (180, 180, 8.5, 14), ["HEB200"] = (200, 200, 9, 15), ["HEB220"] = (220, 220, 9.5, 16), ["HEB240"] = (240, 240, 10, 17),
        ["HEB260"] = (260, 260, 10, 17.5), ["HEB280"] = (280, 280, 10.5, 18), ["HEB300"] = (300, 300, 11, 19),
        ["HEB320"] = (320, 300, 11.5, 20.5), ["HEB340"] = (340, 300, 12, 21.5), ["HEB360"] = (360, 300, 12.5, 22.5),
        ["HEB400"] = (400, 300, 13.5, 24),
        ["IPE300"] = (300, 150, 7.1, 10.7), ["IPE330"] = (330, 160, 7.5, 11.5), ["IPE360"] = (360, 170, 8, 12.7),
        ["IPE400"] = (400, 180, 8.6, 13.5), ["IPE450"] = (450, 190, 9.4, 14.6), ["IPE500"] = (500, 200, 10.2, 16),
    };

    /// <summary>"HEB300", "HE 300 B", "heb 300" → profili; null kur nuk njihet.</summary>
    public static SteelProfile? Parse(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var n = name.Replace(" ", "").ToUpperInvariant();
        // "HE300B" → "HEB300"
        if (n.StartsWith("HE") && n.Length > 3 && char.IsDigit(n[2]) && (n[^1] is 'A' or 'B'))
            n = "HE" + n[^1] + n[2..^1];
        return Table.TryGetValue(n, out var t) ? new SteelProfile(n, t.H, t.B, t.Tw, t.Tf) : null;
    }

    public double Area => 2 * B * Tf + (H - 2 * Tf) * Tw;

    /// <summary>Fllanxhat dhe shpina si drejtkëndësha (CCW), të vendosura në c dhe të rrotulluara me ang (gradë).</summary>
    public List<List<P2>> Parts(P2 c, double ang)
    {
        double hb = B / 2, hh = H / 2, hw = Tw / 2, hi = hh - Tf;
        var res = new List<List<P2>>
        {
            Box(-hb, -hh, hb, -hi), Box(-hb, hi, hb, hh), Box(-hw, -hi, hw, hi),
        };
        return res.Select(q => q.Select(p => c + p.Rot(ang * Math.PI / 180)).ToList()).ToList();
    }

    /// <summary>Kontura I (12 kulme, CCW), e vendosur në c dhe e rrotulluar me ang (gradë).</summary>
    public List<P2> Outline(P2 c, double ang)
    {
        double hb = B / 2, hh = H / 2, hw = Tw / 2, hi = hh - Tf;
        var pts = new List<P2>
        {
            new(-hb, -hh), new(hb, -hh), new(hb, -hi), new(hw, -hi), new(hw, hi), new(hb, hi),
            new(hb, hh), new(-hb, hh), new(-hb, hi), new(-hw, hi), new(-hw, -hi), new(-hb, -hi),
        };
        return pts.Select(p => c + p.Rot(ang * Math.PI / 180)).ToList();
    }

    static List<P2> Box(double x0, double y0, double x1, double y1) =>
        new() { new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1) };

    /// <summary>fy (MPa) nga klasa: S235, S275, S355, S420, S460 (t ≤ 40 mm).</summary>
    public static double Fy(string? grade)
    {
        var g = (grade ?? "S355").Trim().ToUpperInvariant().TrimStart('S');
        var digits = new string(g.TakeWhile(char.IsDigit).ToArray());
        return double.TryParse(digits, out var v) && v > 100 ? v : 355;
    }
}

/// <summary>Profili i çelikut brenda prerjes (koordinatat e prerjes): kontura I, pjesët drejtkëndëshe, klasa dhe fy.</summary>
public sealed record EncasedSteel(SteelProfile Prof, string Grade, double Fy, IReadOnlyList<P2> Outline, IReadOnlyList<IReadOnlyList<P2>> Parts)
{
    public double Area => Prof.Area;
    public string Label => $"{Prof.Name} {Grade}".Trim();
    /// <summary>fy i profilit; kur Revit s'jep klasë → klasa e rregullave (Urim.ProfileSteel).</summary>
    public double FyFor(string def) => Fy > 0 ? Fy : SteelProfile.Fy(def);
    public string GradeFor(string def) => Grade.Length > 0 ? Grade : def;
    public EncasedSteel Map(Func<P2, P2> f)
    {
        var o = Outline.Select(f).ToList();
        if (Geo.Area(o) < 0) o.Reverse();
        return this with
        {
            Outline = o,
            Parts = Parts.Select(q => { var m = q.Select(f).ToList(); if (Geo.Area(m) < 0) m.Reverse(); return (IReadOnlyList<P2>)m; }).ToList(),
        };
    }
}
