namespace Vk.Core.Rules;

/// <summary>Gjerësia e plasaritjes nga përkulja (EC2 7.3.4) me ngarkesa të gjata (kt = 0.4): për një brez 1 m pllake ose për seksionin e një trau.</summary>
public static class Crack
{
    const double Es = 200000;

    /// <summary>
    /// wk (mm) nga momenti <paramref name="m"/> (kNm/m). <paramref name="bars"/>: Ø dhe As (mm²/m) i çdo grupi në faqen e tërhequr, të gjitha në lartësinë
    /// efektive <paramref name="d"/>. Shtresa e tyre merret h − d − Ø/2.
    /// </summary>
    public static double Width(double m, double h, double d, IReadOnlyList<(double Dia, double As)> bars, double fck)
    {
        if (m <= 1e-6) return 0; double area = bars.Sum(b => b.As); if (area <= 0 || d <= 0) return double.PositiveInfinity;
        double dia = Mean(bars.ToArray()), c = Math.Max(0, h - d - dia / 2); return Wk(m, 1000, h, d, area, dia, c, 1000 / bars.Where(b => b.As > 0).Sum(b => b.As / Urim.Area(b.Dia)), fck);
    }

    /// <summary>wk (mm) e seksionit b × h me As (mm²) gjithsej; <paramref name="c"/> = mbulesa e shufrës, <paramref name="s"/> = hapi i shufrave të shtresës së jashtme.</summary>
    static double Wk(double m, double b, double h, double d, double area, double dia, double c, double s, double fck)
    {
        // seksioni i plasaritur me αe = 15 (rrjedhja e betonit)
        double q = 15 * area / (b * d), x = d * (Math.Sqrt(q * q + 2 * q) - q), sig = m * 1e6 / (area * (d - x / 3));
        double ae = Es / (22000 * Math.Pow((fck + 8) / 10, 0.3)), hc = Math.Min(Math.Min(2.5 * (h - d), (h - x) / 3), h / 2), rho = area / (hc * b);
        double eps = Math.Max((sig - 0.4 * Eurocode.Fctm(fck) / rho * (1 + ae * rho)) / Es, 0.6 * sig / Es), sr = 3.4 * c + 0.425 * 0.8 * 0.5 * dia / rho;
        // shufra të rralla: 1.3(h − x) (7.14)
        return (s > 5 * (c + dia / 2) + 1e-6 ? Math.Max(sr, 1.3 * (h - x)) : sr) * eps;
    }

    /// <summary>Ø i barazvlershëm i disa grupeve: Σn·Ø² / Σn·Ø (7.12).</summary>
    public static double Mean(params (double Dia, double As)[] bars)
    {
        var on = bars.Where(b => b.As > 0 && b.Dia > 0).ToList(); return on.Count == 0 ? 0 : on.Sum(b => b.As) / on.Sum(b => b.As / b.Dia);
    }

    public static bool Holds(double m, double h, double d, IReadOnlyList<(double Dia, double As)> bars, double fck, double limit) => Width(m, h, d, bars, fck) <= limit + 1e-6;

    /// <summary>As (mm²/m) me shufra <paramref name="dia"/> që plasaritja të mbetet brenda kufirit; ∞ kur nuk mjafton as 4%.</summary>
    public static double Steel(double m, double h, double d, double dia, double fck, double limit)
    {
        if (m <= 1e-6 || limit <= 0) return 0; bool Ok(double a) => Holds(m, h, d, new[] { (dia, a) }, fck, limit); double lo = 1, hi = 40 * d; if (!Ok(hi)) return double.PositiveInfinity;
        for (int i = 0; i < 40; i++) { double a = (lo + hi) / 2; if (Ok(a)) hi = a; else lo = a; } return hi;
    }

    /// <summary>
    /// wk (mm) në faqen e tërhequr të një trau nga momenti <paramref name="m"/> (kNm) me As (mm²) shufra <paramref name="dia"/>. Shufrat që nuk nxënë në një
    /// shtresë vihen në të dytën: krahu del 2.5 cm më i vogël, mbulesa dhe hapi maten te shtresa e jashtme. Soleta nuk numërohet. 0 nën 0.7·Mcr:
    /// aty as ngarkesa karakteristike nuk e plasarit betonin (7.1(2)).
    /// </summary>
    public static double Beam(double m, double b, double h, double area, double dia, double cover, Urim r)
    {
        if (m * 1e6 <= 0.7 * Eurocode.Fctm(r.Fck) * b * h * h / 6) return 0; if (area <= 0 || dia <= 0) return double.PositiveInfinity; double c = cover + r.StirrupDia, n = Math.Max(2, area / Urim.Area(dia)); int row = Math.Max(2, BeamDetailer.MaxPerLayer(b, cover, r.StirrupDia, dia, r.MinClearSpacing));
        double d = h - c - dia / 2 - (n > row + 0.01 ? 25 : 0), s = (b - 2 * c - dia) / (Math.Min(n, row) - 1); return d <= 0 ? double.PositiveInfinity : Wk(m, b, h, d, area, dia, c, s, r.Fck);
    }

    /// <summary>As (mm²) i traut që plasaritja të mbetet brenda <paramref name="limit"/>; 0 kur nuk kërkohet, kufiri 4% kur nuk mjafton asgjë.</summary>
    public static double BeamSteel(double m, double b, double h, double dia, double cover, Urim r, double limit)
    {
        if (m <= 1e-6 || limit <= 0) return 0; double lo = 0, hi = 0.04 * b * h; bool Ok(double a) => Beam(m, b, h, a, dia, cover, r) <= limit; if (!Ok(hi)) return hi;
        for (int i = 0; i < 30; i++) { double a = (lo + hi) / 2; if (Ok(a)) hi = a; else lo = a; } return hi;
    }
}
