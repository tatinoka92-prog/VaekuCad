using Vk.Core.Analysis;
using Vk.Core.Drawing;

namespace Vk.Core.Rules;

/// <summary>
/// Hekuri sipër i soletës paralel me traun, brenda beff, që shtohet te MRb i nyjes (EC8 5.2.3.3(3), 5.4.3.1.1(3)): te kolona e skajit beff = bc, te
/// e brendshmja + 2·hf në çdo anë, dhe edhe + 2·hf kur ka tra tërthor të njëjtë në lartësi. Soleta llogaritet pas kolonave, prandaj merret hekuri i modelit
/// kur ka, përndryshe më i pakti që e jep rregulli i soletave (As,min me Ø dhe hapat e tyre).
/// </summary>
public static class SlabFlange
{
    /// <summary>As (mm²) jashtë gjerësisë së trarit, beff (mm) dhe nga u mor.</summary>
    public sealed record Steel(double As, double Beff, string From);

    public static Steel? Of(VkProject p, Element b, P2 w, P2 at, double half, double bc, bool interior, bool transverse, Urim r)
    {
        var a = b.P1.XY; var u = (b.P2.XY - a).Unit; double L = (b.P2.XY - a).Len, x = Math.Clamp((at + w * (half + 100) - a).Dot(u), 0, L), zt = b.P1.Z + (b.P2.Z - b.P1.Z) * (L < 1 ? 0 : x / L);
        var c = a + u * x; var perp = w.Perp.Unit; double sum = 0, beff = 0; string from = "";
        var near = p.Of(Cat.Slab).Where(s => s.Outline.Count > 2 && Math.Abs(s.Outline.Max(q => q.Z) - zt) <= 100).ToList(); if (near.Count == 0) return null;
        foreach (int side in new[] { 1, -1 })
        {
            Element? On(double v) { var q = c + perp * (side * v); return near.FirstOrDefault(s => Geo.Inside(s.Outline.Select(z => z.XY).ToList(), q) && !s.Holes.Any(h => Geo.Inside(h.Select(z => z.XY).ToList(), q))); }
            if (On(b.B / 2 + 50) is not { } sl) continue; var kind = PlanSheet.KindOf(sl); double t = sl.B > 0 ? sl.B : r.DefaultSlab, hf = kind == SlabKind.Solid ? t : Math.Min(t, r.WithJoist(sl.Joist).JoistTopping);
            double v1 = bc / 2 + (interior ? 2 * hf : 0) + (transverse ? 2 * hf : 0), v0 = b.B / 2; beff = Math.Max(beff, 2 * v1); if (v1 <= v0 + 1) continue;
            // soleta mbaron para beff (balkon i ngushtë, hapje): numërohet deri aty
            double v2 = v0; while (v2 + 50 <= v1 && ReferenceEquals(On(v2 + 25), sl)) v2 += 50; if (v1 - v2 < 50 && ReferenceEquals(On(v1 - 1), sl)) v2 = v1;
            if (sl.Rebar.Count > 0) { sum += Drawn(sl, c, w, perp * side, v0, v2, zt - t / 2); from = "hekuri i modelit"; continue; }
            double min = Eurocode.AsMinFlexure(1000, 0.85 * hf, r.Of(sl).Fck, r.Fyk);
            if (kind == SlabKind.Solid) { var (d, s) = SlabDesign.Pick(min, r.SlabDia.Select(q => (double)q).ToArray(), r.SlabSpacing); min = Urim.Area(d) * 1000 / s; from = $"Ø{d:0}/{s / 10:0.#}, më i pakti i rregullave"; } else if (from.Length == 0) from = "As,min e pllakës";
            sum += min * (v2 - v0) / 1000;
        }
        return sum < 1 ? null : new(sum, beff, from);
    }

    /// <summary>As e shufrave të modelit në gjysmën e sipërme të soletës që presin vijën c + perp·v, v0 ≤ v ≤ v1.</summary>
    static double Drawn(Element sl, P2 c, P2 w, P2 perp, double v0, double v1, double zMid)
    {
        double sum = 0;
        foreach (var x in sl.Rebar)
            for (int i = 0; i < Math.Max(1, x.Count); i++)
                for (int k = 1; k < x.Curve.Count; k++)
                {
                    var a = x.Curve[k - 1] + x.Offset(i); var b = x.Curve[k] + x.Offset(i); var d = b.XY - a.XY; if (d.Len < 1 || Math.Abs(d.Unit.Dot(w)) < 0.9) continue;
                    double sa = (a.XY - c).Dot(w), sb = (b.XY - c).Dot(w); if (sa * sb > 0) continue; double f = Math.Abs(sb - sa) < 1e-6 ? 0 : -sa / (sb - sa); var q = a + (b - a) * f; double v = (q.XY - c).Dot(perp);
                    if (q.Z > zMid && v >= v0 - 1 && v <= v1 + 1) { sum += Urim.Area(x.Dia); break; }
                }
        return sum;
    }
}
