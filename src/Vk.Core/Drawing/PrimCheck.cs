namespace Vk.Core.Drawing;

/// <summary>
/// Kontrolli i gjeometrisë para se t'i jepet AutoCAD-it. Disa entitete të pavlefshme (mbushje me kontur të
/// degjeneruar, koordinata NaN/∞, tekst me lartësi zero) e rrëzojnë AutoCAD-in pa gabim .NET që të kapet,
/// prandaj renderer-i i anashkalon dhe i shënon në ditar.
/// </summary>
public static class PrimCheck
{
    /// <summary>Toleranca (mm letre): pikat më afër se kaq quhen e njëjta pikë.</summary>
    public const double Tol = 1e-3;
    /// <summary>Sipërfaqja minimale e një mbushjeje (mm² letre).</summary>
    public const double MinArea = 0.01;

    public static bool Finite(double v) => double.IsFinite(v) && Math.Abs(v) < 1e9;
    public static bool Finite(P2 p) => Finite(p.X) && Finite(p.Y);

    /// <summary>
    /// Konturi i pastruar për mbushje: pa pika të njëpasnjëshme të njëjta dhe pa pikën mbyllëse (= e para).
    /// null kur nuk mbetet kontur i vlefshëm (koordinata të pavlefshme, &lt; 3 pika ose sipërfaqe ≈ 0).
    /// </summary>
    public static List<P2>? Loop(IReadOnlyList<P2> pts)
    {
        var r = new List<P2>();
        foreach (var p in pts)
        {
            if (!Finite(p)) return null;
            if (r.Count == 0 || (p - r[^1]).Len > Tol) r.Add(p);
        }
        while (r.Count > 1 && (r[0] - r[^1]).Len <= Tol) r.RemoveAt(r.Count - 1);
        if (r.Count < 3 || Math.Abs(Geo.Area(r)) < MinArea) return null;
        return r;
    }

    /// <summary>Teksti pa karaktere kontrolli (DBText është një rresh).</summary>
    public static string CleanText(string s) =>
        new(s.Select(c => char.IsControl(c) ? ' ' : c).ToArray());

    /// <summary>Përse elementi nuk mund të vizatohet në AutoCAD; null kur është në rregull.</summary>
    public static string? Problem(Prim it) => it switch
    {
        Line l when !Finite(l.A) || !Finite(l.B) => "vijë me koordinata të pavlefshme",
        PLine pl when pl.Pts.Any(p => !Finite(p)) || !Finite(pl.Width) || pl.Width < 0 => "polilinjë me koordinata të pavlefshme",
        PLine pl when pl.Pts.Count < 2 => "polilinjë me më pak se 2 pika",
        Circle c when !Finite(c.C) || !Finite(c.R) => "rreth me koordinata të pavlefshme",
        Circle c when c.R <= Tol => "rreth me rreze zero",
        Text t when !Finite(t.At) || !Finite(t.H) || !Finite(t.Rot) => "tekst me koordinata të pavlefshme",
        Text t when t.H <= Tol => "tekst me lartësi zero",
        Text t when string.IsNullOrWhiteSpace(t.S) => "tekst bosh",
        Dim d when !Finite(d.A) || !Finite(d.B) || !Finite(d.Off) || !Finite(d.Scale) => "kuotë me koordinata të pavlefshme",
        Dim d when (d.B - d.A).Len <= Tol => "kuotë me gjatësi zero",
        Dim d when d.Scale <= 0 => "kuotë me shkallë zero",
        Dim d when !(d.TextH > 0) || !Finite(d.TextH) => "kuotë pa lartësi shkrimi",
        Hatch h when Loop(h.Boundary) is null => "mbushje me kontur të degjeneruar",
        _ => null,
    };

    /// <summary>Përshkrim i shkurtër për ditarin.</summary>
    public static string Describe(Prim it) => it switch
    {
        Line l => $"Line {l.A}–{l.B} [{l.Layer}]",
        PLine pl => $"PLine {pl.Pts.Count} pika, e para {(pl.Pts.Count > 0 ? pl.Pts[0].ToString() : "-")} [{pl.Layer}]",
        Circle c => $"Circle {c.C} R={c.R} [{c.Layer}]",
        Text t => $"Text \"{t.S}\" {t.At} H={t.H} [{t.Layer}]",
        Dim d => $"Dim {d.A}–{d.B} [{d.Layer}]",
        Hatch h => $"Hatch {h.Boundary.Count} pika, e para {(h.Boundary.Count > 0 ? h.Boundary[0].ToString() : "-")} [{h.Layer}]",
        _ => it.GetType().Name,
    };
}
