using Vk.Core.Analysis;
using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>
/// Muret e fasadës me një klikim: ngrihen mbi një kat dhe mbajnë deri te trarët e skajit të katit sipër. Linja e tyre është ajo e trarëve të
/// perimetrit sipër; ku kati sipër del konsol mbi këtë, ajo e perimetrit të këtij kati. Ku ka mur betoni nuk vihet fasadë.
/// </summary>
public static class PlanFacade
{
    /// <summary>Një copë e drejtë e fasadës mbi boshtin e traut.</summary>
    public sealed record Run(P2 A, P2 B)
    {
        public double Len => (B - A).Len;
    }

    const double Step = 100, MinRun = 400;

    /// <summary>Kati si sipërfaqe: fushat e mbyllura dhe elementet mes tyre.</summary>
    sealed class Plate
    {
        public PlanLevel Lv; readonly List<(Box Box, List<P2> Poly)> _bays, _parts, _under;
        public Plate(VkProject p, Level l)
        {
            Lv = PlanLevel.Of(p, l); static (Box, List<P2>) B(List<P2> q) => (Geo.BoundsOf(q), q); _bays = PlanBays.Of(p, Lv, l.Elev, flat: false).Select(x => B(x.Clear)).ToList();
            _parts = Lv.Els.Where(e => e.Poly.Count >= 3 && (e.Cat is Cat.Wall or Cat.Column || e.Cat == Cat.Beam && !e.Below)).Select(e => B(e.Poly)).ToList();
            _under = Lv.Els.Where(e => e.Poly.Count >= 3 && (e.Cat == Cat.Wall || e.Cat == Cat.Beam && !e.Below)).Select(e => B(e.Poly)).ToList();
        }
        public bool Bay(P2 q) => _bays.Any(x => x.Box.Contains(q) && Geo.Inside(x.Poly, q));
        public bool In(P2 q) => Bay(q) || _parts.Any(x => x.Box.Contains(q) && Geo.Inside(x.Poly, q));
        /// <summary>Sipërfaqe në këtë vend të murit, edhe kur ai qëndron pak mënjanë boshtit: shikohet vetëm tërthor, që muri të mos dalë përtej skajit.</summary>
        public bool Beside(P2 q, P2 n, double d) => In(q) || new[] { d / 3, d * 2 / 3, d }.Any(k => In(q + n * k) || In(q - n * k));
        /// <summary>Mbi çfarë rri muri: soletë, tra ose mur. Vetëm një kolonë nuk e mban.</summary>
        public bool Holds(P2 q, P2 n, double d) => new[] { 0, d / 3, d * 2 / 3, d }.Any(k => new[] { q + n * k, q - n * k }.Any(x => Bay(x) || _under.Any(b => b.Box.Contains(x) && Geo.Inside(b.Poly, x))));

        /// <summary>Copat e trarëve që kanë fushë vetëm në njërën anë.</summary>
        public IEnumerable<(P2 At, P2 U, PlanEl Beam)> Edge()
        {
            foreach (var b in Lv.Els.Where(e => e.Cat == Cat.Beam && !e.Below && e.Line && e.Poly.Count >= 3 && (e.B - e.A).Len > MinRun))
            {
                P2 u = (b.B - b.A).Unit, n = u.Perp; double L = (b.B - b.A).Len, off = b.Poly.Max(q => Math.Abs((q - b.A).Dot(n))) + 150; int k = Math.Max(1, (int)Math.Round(L / Step));
                for (int i = 0; i < k; i++) { var q = b.A + u * (L * (i + 0.5) / k); bool l = In(q + n * off), r = In(q - n * off); if (l != r) yield return (q, u, b); }
            }
        }
    }

    /// <summary>Linjat e fasadës që qëndrojnë mbi këtë kat; bosh kur sipër tij nuk ka kat.</summary>
    public static List<Run> Of(VkProject p, Level lv)
    {
        if (p.LevelsOf(lv.Tower).Where(l => l.Elev > lv.Elev + 1000).OrderBy(l => l.Elev).FirstOrDefault() is not { } up) return new();
        var on = new Plate(p, lv); var top = new Plate(p, up); double z = lv.Elev;
        var walls = p.Of(Cat.Wall).Where(w => Math.Min(w.P1.Z, w.P2.Z) <= z + 400 && Math.Min(w.P1.Z, w.P2.Z) + w.H >= z + 1200).ToList();
        bool Concrete(P2 q) => walls.Any(w => CurveAxis.Of(w) is { } ax ? ax.Pts.Zip(ax.Pts.Skip(1)).Any(s => Geo.DistToSeg(q, s.First, s.Second) <= w.B / 2 + 150) : Geo.DistToSeg(q, w.P1.XY, w.P2.XY) <= w.B / 2 + 150);
        // trarët e skajit të katit sipër, ku poshtë tyre ka strukturë; pastaj skaji i këtij kati aty ku kati sipër vazhdon jashtë tij
        var cells = top.Edge().Where(x => on.Beside(x.At, x.U.Perp, 300)).Concat(on.Edge().Where(x => top.Bay(x.At) || top.In(x.At + x.U.Perp * 700) && top.In(x.At - x.U.Perp * 700))).Where(x => !Concrete(x.At)).ToList();
        var res = new List<Run>(); var done = new List<Run>();
        foreach (var g in cells.GroupBy(x => x.Beam.Id))
        {
            var l = g.ToList(); int i = 0; double st = Pitch(l[0].Beam);
            while (i < l.Count)
            {
                int j = i; while (j + 1 < l.Count && (l[j + 1].At - l[j].At).Len < 1.5 * st) j++;
                var r = new Run(l[i].At - l[i].U * (st / 2), l[j].At + l[j].U * (st / 2)); bool held = l.GetRange(i, j - i + 1).Any(x => on.Holds(x.At, x.U.Perp, 300)); i = j + 1; if (!held) continue;
                // dy trarë në të njëjtën linjë, njëri mbi tjetrin (kati sipër dhe ky): një fasadë
                if (r.Len >= MinRun && !done.Any(o => Geo.DistToSeg((r.A + r.B) / 2, o.A, o.B) < 700 && Math.Abs((o.B - o.A).Unit.Cross((r.B - r.A).Unit)) < 0.1)) done.Add(r);
            }
        }
        // copat e një vije që vazhdojnë njëra-tjetrën bashkohen kur kanë të njëjtin tra sipër
        double Depth(Run r) { var m = (r.A + r.B) / 2; return p.Of(Cat.Beam).Where(b => Math.Abs(Math.Max(b.P1.Z, b.P2.Z) - up.Elev) < 600 && Geo.DistToSeg(m, b.P1.XY, b.P2.XY) <= b.B / 2 + 30).Select(b => b.H).DefaultIfEmpty(0).Max(); }
        foreach (var r in done.OrderByDescending(r => r.Len))
        {
            int k = res.FindIndex(o => Math.Abs((o.B - o.A).Unit.Cross((r.B - r.A).Unit)) < 0.002 && Math.Abs((r.A - o.A).Cross((o.B - o.A).Unit)) < 5 && new[] { o.A, o.B }.Any(a => new[] { r.A, r.B }.Any(b => (a - b).Len < 5)) && Math.Abs(Depth(o) - Depth(r)) < 1);
            if (k < 0) { res.Add(r); continue; } var u = (res[k].B - res[k].A).Unit; var q = new[] { res[k].A, res[k].B, r.A, r.B }.OrderBy(x => x.Dot(u)).ToList(); res[k] = new(q[0], q[^1]);
        }
        return res;
    }

    static double Pitch(PlanEl b) { double L = (b.B - b.A).Len; return L / Math.Max(1, (int)Math.Round(L / Step)); }
}
