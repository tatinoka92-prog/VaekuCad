using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Kolona çelik–beton me N dhe momente (EN 1994-1-1 6.7.3): Mpl,N,Rd plastik i prerjes me profilin dhe shufrat, momentet me imperfeksionin
/// e0 = l/150 (lakorja c, në anën e sigurisë edhe për aksin e fortë) dhe rendin e dytë k = 1/(1 − NEd/Ncr,eff), (EI)eff,II = 0.9·(Ea·Ia + Es·Is + 0.5·Ecm·Ic).
/// </summary>
public static class CompositeBending
{
    public sealed record Dir(string Combo, string End, double N, double M, double MRd, double K);

    /// <summary>αM: 0.9 për S235–S355, 0.8 për S420 dhe S460 (6.7.3.6(1)).</summary>
    public static double AlphaM(string grade) => grade.Contains("42") || grade.Contains("46") ? 0.8 : 0.9;

    /// <summary>(EI)eff,II (N·mm²) për përkuljen në drejtimin u.</summary>
    public static double Stiffness(Section s, EncasedSteel st, IReadOnlyList<(P2 At, double Dia)> bars, P2 u, Urim r)
    {
        u = u.Unit; var c = s.Center; double t0 = c.Dot(u);
        double I(IReadOnlyList<P2> o) { double a = 0; for (int i = 0; i < o.Count; i++) { P2 p = o[i] - c, q = o[(i + 1) % o.Count] - c; double x = p.Dot(u), y = q.Dot(u); a += p.Cross(q) * (x * x + x * y + y * y) / 12; } return Math.Abs(a); }
        double ia = st.Parts.Sum(I), ib = bars.Sum(b => Urim.Area(b.Dia) * Math.Pow(b.At.Dot(u) - t0, 2)), ic = Math.Max(0, I(s.Outline) - s.Holes.Sum(I) - ia - ib);
        return 0.9 * (210000 * ia + 200000 * ib + 0.5 * 22000 * Math.Pow((r.Fck + 8) / 10, 0.3) * ic);
    }

    /// <summary>Rreshti më i rëndë në secilin drejtim dhe në të dy bashkë; l0 në mm. Boshti b = momenti me krah sipas b.</summary>
    public static (Dir B, Dir H, (string Combo, string End, double U) Both) Worst(Section s, EncasedSteel st, IReadOnlyList<(P2 At, double Dia)> bars, IReadOnlyList<ColumnForce> forces, double l0, Urim r)
    {
        P2 ub = new(1, 0), uh = new(0, 1); double cb = Math.PI * Math.PI * Stiffness(s, st, bars, ub, r) / (l0 * l0) / 1000, ch = Math.PI * Math.PI * Stiffness(s, st, bars, uh, r) / (l0 * l0) / 1000;
        var seen = new Dictionary<(double, bool), double>();
        double Rd(double n, bool b) { double q = Math.Round(n / 5) * 5; if (seen.TryGetValue((q, b), out var m)) return m; var u = b ? ub : uh; return seen[(q, b)] = Math.Max(0, Math.Min(Capacity.MRc(s, bars, q, u, r), Capacity.MRc(s, bars, q, u * -1, r))); }
        double K(double n, double cr) => n <= 0 ? 1 : n >= 0.95 * cr ? 20 : 1 / (1 - n / cr);
        Dir? wb = null, wh = null; (string Combo, string End, double U) both = ("", "", 0); static double Use(Dir d) => d.M / Math.Max(d.MRd, 1e-3);
        foreach (var f in forces)
        {
            double e = Math.Max(0, f.N) * l0 / 150 / 1000, kb = K(f.N, cb), kh = K(f.N, ch), rb = Rd(f.N, true), rh = Rd(f.N, false), mb = kb * Math.Abs(f.Mb), mh = kh * Math.Abs(f.Mh);
            var b = new Dir(f.Combo, f.End, f.N, mb + kb * e, rb, kb); var h = new Dir(f.Combo, f.End, f.N, mh + kh * e, rh, kh);
            if (wb is null || Use(b) > Use(wb)) wb = b; if (wh is null || Use(h) > Use(wh)) wh = h;
            // imperfeksioni vetëm në drejtimin më të keq (6.7.3.7(1))
            double u = Math.Max(Use(b) + mh / Math.Max(rh, 1e-3), Use(h) + mb / Math.Max(rb, 1e-3)); if (u > both.U) both = (f.Combo, f.End, u);
        }
        return (wb!, wh!, both);
    }
}
