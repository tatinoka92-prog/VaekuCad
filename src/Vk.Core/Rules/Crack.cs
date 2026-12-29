namespace Vk.Core.Rules;

/// <summary>Gjerësia e plasaritjes nga përkulja (EC2 7.3.4), për një brez 1 m me ngarkesa të gjata (kt = 0.4).</summary>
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
        double dia = Mean(bars.ToArray()), c = Math.Max(0, h - d - dia / 2), s = 1000 / bars.Where(b => b.As > 0).Sum(b => b.As / Urim.Area(b.Dia));
        // seksioni i plasaritur me αe = 15 (rrjedhja e betonit)
        double q = 15 * area / (1000 * d), x = d * (Math.Sqrt(q * q + 2 * q) - q), sig = m * 1e6 / (area * (d - x / 3));
        double ae = Es / (22000 * Math.Pow((fck + 8) / 10, 0.3)), hc = Math.Min(Math.Min(2.5 * (h - d), (h - x) / 3), h / 2), rho = area / (hc * 1000);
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
}
