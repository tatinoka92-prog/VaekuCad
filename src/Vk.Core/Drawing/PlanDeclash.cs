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

    /// <summary>Rombat e soletave si dy kuti secili (mesi i lartë dhe mesi i gjerë): qoshet e kutisë së rombit janë bosh.</summary>
    static IEnumerable<Box> Diamonds(Drawing d) => d.Items.OfType<Hatch>().Where(h => h.Layer == Layers.PlanMask && h.Boundary.Count == 4).SelectMany(h =>
    {
        var b = Geo.BoundsOf(h.Boundary); var c = b.Center; double x = b.W / 2, y = b.H / 2;
        return new[] { new Box(c.X - x * 0.45, c.Y - y * 0.9, c.X + x * 0.45, c.Y + y * 0.9), new Box(c.X - x * 0.8, c.Y - y * 0.45, c.X + x * 0.8, c.Y + y * 0.45) };
    });

    /// <summary>Drejtkëndëshi rreth një forme sipas brinjës së saj më të gjatë; rombi mbetet romb.</summary>
    static P2[] Around(IReadOnlyList<P2> p)
    {
        if (p.Count == 4) return p.ToArray();
        var e = Enumerable.Range(0, p.Count).Select(i => p[(i + 1) % p.Count] - p[i]).MaxBy(v => v.Len); var u = e.Unit; var n = u.Perp;
        double a0 = p.Min(q => q.Dot(u)), a1 = p.Max(q => q.Dot(u)), b0 = p.Min(q => q.Dot(n)), b1 = p.Max(q => q.Dot(n));
        return new[] { u * a0 + n * b0, u * a1 + n * b0, u * a1 + n * b1, u * a0 + n * b1 };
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

    /// <summary>Shifra e <paramref name="a"/> do të lexohej si vlera e segmentit <paramref name="b"/>: rri në vijë te ai, kurse shifra e tij është diku tjetër.</summary>
    static bool ReadsAs(Dim a, Dim b)
    {
        if (a.Shift == 0 || a.Lift != 0 || b.Lift == 0 && Math.Abs(b.Shift) <= (b.DB - b.DA).Len / 2) return false;
        var u = (a.B - a.A).Unit; var at = (a.DA + a.DB) / 2 + u * a.Shift; var w = b.DB - b.DA; double s = (at - b.DA).Dot(w.Unit);
        return Math.Abs(w.Unit.Cross(u)) < 0.01 && Math.Abs((at - b.DA).Cross(w.Unit)) < 0.05 && s > 0.02 && s < w.Len - 0.02;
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
        // edhe rombi i soletës dhe kornizat e etiketave (të forta), shigjetat e rombit (vetëm kur ka vend tjetër)
        int count = all.Count, hard;
        foreach (var m in d.Items.Take(count).OfType<Hatch>().Where(h => h.Layer == Layers.PlanMask && h.Boundary.Count >= 4)) { all.Add(Around(m.Boundary)); box.Add(Geo.BoundsOf(all[^1]!)); }
        hard = all.Count;
        foreach (var l in d.Items.Take(count).OfType<Line>().Where(l => l.Note is { } n && PlanNotes.ClassOf(n) == PlanNotes.Slab && (l.B - l.A).Len > 1))
        {
            var n = (l.B - l.A).Unit.Perp * 0.35; all.Add(new[] { l.A + n, l.B + n, l.B - n, l.A - n }); box.Add(Geo.BoundsOf(all[^1]!));
        }
        bool Meets(int i, P2[] q, int n, double tol = 0.1) { var b = Geo.BoundsOf(q).Inflate(0.5); for (int j = 0; j < n; j++) if (j != i && all[j] is { } o && box[j].Overlaps(b, 0) && QuadsMeet(q, o, tol)) return true; return false; }
        bool Hit(int i, P2[] q) => Meets(i, q, hard);
        for (int i = from; i < count; i++)
        {
            if (all[i] is not { } own || d.Items[i] is Text && (d.Items[i].Note is not { } nt || PlanNotes.ClassOf(nt) != PlanNotes.Beam) || !Meets(i, own, all.Count)) continue;
            bool must = Hit(i, own);
            if (d.Items[i] is Text x)
            {
                var ux = new P2(1, 0).Rot(x.Rot);
                if (Enumerable.Range(1, 6).SelectMany(s => new[] { x with { At = x.At + ux * (0.5 * s) }, x with { At = x.At - ux * (0.5 * s) } }).FirstOrDefault(t => must && !Hit(i, TextQuad(t)!)) is { } mv) { d.Items[i] = mv; all[i] = TextQuad(mv); box[i] = Geo.BoundsOf(all[i]!); }
                continue;
            }
            var m = (Dim)d.Items[i]; double tw = TextMetrics.Width(m.Value, m.TextH), room = ((m.B - m.A).Len - tw) / 2 - 1;
            IEnumerable<Dim> tries = m.Lift > 0 ? new[] { (0, 0.7), (0, -0.7), (0, 1.2), (0, -1.2), (1, 0.0), (1, 0.7), (1, -0.7), (0, 1.8), (0, -1.8), (1, 1.2), (1, -1.2) }.Select(s => m with { Lift = m.Lift + s.Item1 * (m.TextH + 0.7), Shift = m.Shift + s.Item2 * tw })
                      : m.Lift < 0 ? new[] { m with { Lift = 1.2 }, m with { Lift = m.Lift - 1.5 }, m with { Lift = m.Lift - 3 } }
                      : room >= 1 ? Enumerable.Range(1, (int)room).SelectMany(s => new[] { m with { Shift = s }, m with { Shift = -s } })
                                       // pastaj jashtë shenjave, në njërën ose tjetrën anë
                                       .Concat(new[] { 1, -1 }.Select(s => m with { Shift = s * (((m.B - m.A).Len + tw) / 2 + 0.9) }))
                      : m.Shift != 0 ? new[] { (1, 0.0), (0, -1), (1, 0.7), (1, -0.7), (1, 1.2), (1, -1.2) }.Select(s => s.Item1 == 0 ? m with { Shift = -m.Shift } : m with { Shift = s.Item2 * tw, Lift = m.TextH + 0.7 })
                                     : Enumerable.Empty<Dim>();
            // shifra nuk kalon te një segment tjetër i zinxhirit, vlera e të cilit është diku tjetër
            tries = tries.Where(t => { for (int j = 0; j < count; j++) if (j != i && d.Items[j] is Dim o && (ReadsAs(t, o) || ReadsAs(o, t))) return false; return true; });
            // vendi i ri me pak hapësirë rreth shifrës; kur s'ka, mjafton të mos preket me një shkrim
            if ((tries.FirstOrDefault(t => !Meets(i, TextQuad(t)!, all.Count, -0.4)) ?? tries.FirstOrDefault(t => must && !Hit(i, TextQuad(t)!))) is not { } ok) continue;
            d.Items[i] = ok; all[i] = TextQuad(ok); box[i] = Geo.BoundsOf(all[i]!);
        }
    }
}
