namespace Vk.Core.Rules;

/// <summary>Ngujimi i një elementi skajor të murit: vlerat e EC8 5.4.3.4.2.</summary>
public sealed record WallConfined
{
    /// <summary>νd = NEd/(lw·bw·fcd) dhe ωv = ρv·fyd,v/fcd e trupit.</summary>
    public double Nu { get; init; }
    public double OmV { get; init; }
    /// <summary>Bërthama e ngujuar (vija qendrore e stafës së jashtme): b0 sipas trashësisë, h0 sipas gjatësisë.</summary>
    public double B0 { get; init; }
    public double H0 { get; init; }
    public double Alpha { get; init; }
    public double Omega { get; init; }
    /// <summary>Ana e djathtë: 30·μφ·(νd + ωv)·εsy,d·bc/b0 − 0.035.</summary>
    public double Need { get; init; }
    /// <summary>ωwd minimale (0.08 DCM, 0.12 DCH).</summary>
    public double OmegaMin { get; init; }
    /// <summary>Lartësia e zonës së shtypur xu dhe gjatësia e ngujuar që kërkohet: xu·(1 − εcu2/εcu2,c).</summary>
    public double Xu { get; init; }
    public double LcStrain { get; init; }
    public bool Ok => Alpha * Omega >= Need - 1e-9 && Omega >= OmegaMin - 1e-9;
}

/// <summary>
/// Ngujimi i elementeve skajore në zonën kritike (EC8 5.4.3.4.2(4), (6), (9), (12); DCH 5.5.3.4.5). Muri merret drejtkëndësh me
/// gjatësi lw (shtylla ndërmjet dyerve më vete); fllanxhat e lidhura e ulin zonën e shtypur, pra është në anën e sigurt.
/// </summary>
public static class WallConfinement
{
    /// <summary>Nën këtë νd mjaftojnë rregullat e EC2 për elementin skajor (5.4.3.4.2(12)a).</summary>
    public const double NuFree = 0.15;
    public static double NuMax(Ductility dc) => dc == Ductility.DCH ? 0.35 : 0.40;

    /// <summary>ωv = ρv·fyd,v/fcd nga vertikalet e trupit (mm²/m në të dy faqet).</summary>
    public static double OmegaV(double asvPerM, double t, Urim r) => asvPerM / (1000 * t) * r.Fyd / r.Fcd;

    /// <param name="bars">Vendet e shufrave të njërës faqe (mm, përgjatë murit).</param>
    /// <param name="hoops">Stafat (A, B): shtrirja e vijës qendrore përgjatë murit; e para = e jashtmja.</param>
    /// <param name="b0">Largësia ndërmjet vijave qendrore të krahëve të gjatë të stafës.</param>
    public static WallConfined Of(IReadOnlyList<double> bars, IReadOnlyList<(double A, double B)> hoops, double b0, int dst, int dv, double s,
                                  double nu, double omV, double t, double lw, Urim r)
    {
        double h0 = hoops.Max(h => h.B) - hoops.Min(h => h.A);
        // shufrat e mbajtura: te qoshet e një stafe (në të dy faqet njësoj)
        double tol = (dv + dst) / 2.0 * Math.Sqrt(2) + 15;
        var held = bars.Where(u => hoops.Any(h => Math.Abs(h.A - u) <= tol || Math.Abs(h.B - u) <= tol)).OrderBy(u => u).ToList();
        // te qoshja dhe T-ja stafa del në katrorin e murit tjetër: atje shufrat i ka ai
        double e0 = hoops.Min(h => h.A) + (dv + dst) / 2.0, e1 = hoops.Max(h => h.B) - (dv + dst) / 2.0;
        if (held.Count == 0 || held[0] > e0 + tol) held.Insert(0, e0);
        if (held[^1] < e1 - tol) held.Add(e1);
        double sum = 0, across = Math.Max(0, b0 - dst - dv);
        for (int i = 0; i + 1 < held.Count; i++) sum += 2 * Math.Pow(held[i + 1] - held[i], 2);
        sum += 2 * across * across;
        double an = Math.Max(0, 1 - sum / (6 * b0 * h0));
        double asf = Math.Max(0, 1 - s / (2 * b0)) * Math.Max(0, 1 - s / (2 * h0));
        double vol = hoops.Sum(h => h.B - h.A < 1 ? b0 : 2 * (h.B - h.A + b0)) * Urim.Area(dst);      // stafa C: një krah
        double om = vol / (b0 * h0 * Math.Max(s, 1)) * r.Fyd / r.Fcd, a = an * asf;
        double xu = (nu + omV) * lw * t / b0, ecc = 0.0035 + 0.1 * a * om;
        return new WallConfined
        {
            Nu = nu, OmV = omV, B0 = b0, H0 = h0, Alpha = a, Omega = om, OmegaMin = ColumnDesign.OmegaMin(r.Class),
            Need = Eurocode.ConfinementNeed(r.MuPhi, nu + omV, Eurocode.EpsSyd(r.Fyk), t, b0), Xu = xu, LcStrain = xu * (1 - 0.0035 / ecc),
        };
    }

    /// <summary>Stafat e një elementi skajor siç i vë detajuesi: e jashtmja dhe të brendshmet mbi shufrat 2–3, 4–5, …</summary>
    public static List<(double A, double B)> Hoops(WallZone z, int dv, int dst)
    {
        var l = new List<(double, double)> { (z.Min, z.Max) };
        if (z.Ties is { } own) { foreach (var (a, c) in own) l.Add(c - a > 1 ? (a - (dv + dst) / 2.0, c + (dv + dst) / 2.0) : (a, a)); return l; }
        var b = z.Bars.OrderBy(x => x).ToList();
        for (int i = 1; i + 1 <= b.Count - 2; i += 2) l.Add((b[i] - (dv + dst) / 2.0, b[i + 1] + (dv + dst) / 2.0));
        return l;
    }
}
