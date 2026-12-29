namespace Vk.Core.Drawing;

/// <summary>Kalimi i fundit mbi kuotat brenda planit: shifra që bie mbi një shkrim tjetër rrëshqet përgjatë vijës së vet ose del një rresht më lart.</summary>
public static partial class PlanSheet
{
    /// <summary>Katër qoshet e shkrimit (mm letre), edhe kur është i pjerrët; null kur elementi nuk ka shkrim.</summary>
    internal static P2[]? TextQuad(Prim it)
    {
        if (it is Dim m)
        {
            var u = (m.B - m.A).Unit * (TextMetrics.Width(m.Value, m.TextH) / 2); var t = m.TextBase; var h = m.Up * m.TextH;
            return new[] { t - u, t + u, t + u + h, t - u + h };
        }
        if (it is not Text x || x.S.Trim().Length == 0) return null;
        double w = x.Width, x0 = x.Ha switch { HA.Left => 0, HA.Center => -w / 2, _ => -w }, y0 = x.Va switch { VA.Bottom => 0, VA.Middle => -x.H / 2, _ => -x.H };
        return new[] { new P2(x0, y0), new P2(x0 + w, y0), new P2(x0 + w, y0 + x.H), new P2(x0, y0 + x.H) }.Select(c => x.At + c.Rot(x.Rot)).ToArray();
    }

    /// <summary>Dy shkrime të drejta a të pjerrëta mbivendosen më shumë se <paramref name="tol"/> mm në çdo drejtim.</summary>
    internal static bool QuadsMeet(P2[] a, P2[] b, double tol = 0.1)
    {
        foreach (var q in new[] { a, b })
            for (int i = 0; i < 2; i++)
            {
                var n = (q[i + 1] - q[i]).Unit;
                if (a.Max(p => p.Dot(n)) - tol <= b.Min(p => p.Dot(n)) || b.Max(p => p.Dot(n)) - tol <= a.Min(p => p.Dot(n))) return false;
            }
        return true;
    }

    /// <summary>
    /// Kuotat nga <paramref name="from"/> e tutje (muret, kafazi, dritat, travetat) kundrejt çdo shkrimi të planit. Kuota e gjatë: shifra
    /// rrëshqet te vendi i lirë më i afërt mes shenjave. Kuota e shkurtër, me shifrën anash: një rresht më lart mbi segmentin e vet; ajo që
    /// është tashmë në rreshtin tjetër lëviz pak anash ose më larg. Emri i traut rrëshqet deri 3 mm përgjatë tij.
    /// Kur s'ka vend të lirë, mbetet si ishte.
    /// </summary>
    internal static void Declash(Drawing d, int from)
    {
        var all = d.Items.Select(TextQuad).ToList(); var box = all.Select(q => q is null ? Box.Empty : Geo.BoundsOf(q)).ToList();
        bool Hit(int i, P2[] q) { var b = Geo.BoundsOf(q); for (int j = 0; j < all.Count; j++) if (j != i && all[j] is { } o && box[j].Overlaps(b, 0) && QuadsMeet(q, o)) return true; return false; }
        for (int i = from; i < all.Count; i++)
        {
            if (all[i] is not { } own || d.Items[i] is Text && (d.Items[i].Note is not { } nt || PlanNotes.ClassOf(nt) != PlanNotes.Beam) || !Hit(i, own)) continue;
            if (d.Items[i] is Text x)
            {
                var ux = new P2(1, 0).Rot(x.Rot);
                if (Enumerable.Range(1, 6).SelectMany(s => new[] { x with { At = x.At + ux * (0.5 * s) }, x with { At = x.At - ux * (0.5 * s) } }).FirstOrDefault(t => !Hit(i, TextQuad(t)!)) is { } mv) { d.Items[i] = mv; all[i] = TextQuad(mv); box[i] = Geo.BoundsOf(all[i]!); }
                continue;
            }
            var m = (Dim)d.Items[i]; double tw = TextMetrics.Width(m.Value, m.TextH), room = ((m.B - m.A).Len - tw) / 2 - 1;
            var tries = m.Lift > 0 ? new[] { 0.7, -0.7, 1.2, -1.2 }.Select(s => m with { Shift = m.Shift + s * tw })
                      : m.Lift < 0 ? new[] { m with { Lift = 1.2 }, m with { Lift = m.Lift - 1.5 }, m with { Lift = m.Lift - 3 } }
                      : room >= 1 ? Enumerable.Range(1, (int)room).SelectMany(s => new[] { m with { Shift = s }, m with { Shift = -s } })
                                  : m.Shift != 0 ? new[] { m with { Shift = 0, Lift = m.TextH + 0.7 } } : Enumerable.Empty<Dim>();
            if (tries.FirstOrDefault(t => !Hit(i, TextQuad(t)!)) is not { } ok) continue;
            d.Items[i] = ok; all[i] = TextQuad(ok); box[i] = Geo.BoundsOf(all[i]!);
        }
    }
}
