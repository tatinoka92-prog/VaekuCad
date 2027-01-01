using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>
/// Betoni përreth një pike: a mbetet brenda tij këmba a zgjatimi i një shufre që del nga elementi i vet (këmba e traut më të gjerë se kolona,
/// kthimi i kolonës së fundit, kthimi i murit pranë hapësirës së ashensorit)? Kolonat, muret me hapjet, trarët, soletat dhe themelet e modelit;
/// te nyja ku takohen dy trarë a dy mure qoshja e jashtme është e mbushur, sepse derdhen bashkë.
/// </summary>
public sealed class Concrete
{
    /// <summary>Një trup vertikal; <see cref="Top"/> jep kuotën e sipërme te pika (trau dhe soleta e pjerrët).</summary>
    sealed record Body(List<P2> Poly, List<List<P2>> Holes, Func<P2, double> Top, double H, bool Wall = false, double Sill = 0, double Head = 0);

    readonly List<Body> bodies = new();
    readonly List<Body> voids = new();

    /// <summary>Betoni brenda <paramref name="reach"/> nga <paramref name="at"/> dhe ndërmjet dy kuotave.</summary>
    public static Concrete Near(VkProject p, P2 at, double reach, double z0, double z1)
    {
        var c = new Concrete(); var lo = at - new P2(reach, reach); var hi = at + new P2(reach, reach);
        bool Close(IEnumerable<P2> q)
        {
            double x0 = 1e18, y0 = 1e18, x1 = -1e18, y1 = -1e18; foreach (var a in q) { x0 = Math.Min(x0, a.X); y0 = Math.Min(y0, a.Y); x1 = Math.Max(x1, a.X); y1 = Math.Max(y1, a.Y); }
            return x0 <= hi.X && x1 >= lo.X && y0 <= hi.Y && y1 >= lo.Y;
        }
        var beams = new List<Element>(); var walls = new List<(Element E, double Top)>(); var cols = new List<List<P2>>();
        foreach (var e in p.Around)
        {
            double half = Math.Max(e.B, 1000);
            switch (e.Cat)
            {
                case Cat.Column:
                    if ((e.P2.XY - at).Len > reach + 2000 || Math.Max(e.P1.Z, e.P2.Z) < z0 || Math.Min(e.P1.Z, e.P2.Z) > z1) break;
                    var f = Beams.ColumnFootprint(e); if (!Close(f)) break; double zt = Math.Max(e.P1.Z, e.P2.Z), zb = Math.Min(e.P1.Z, e.P2.Z);
                    c.bodies.Add(new(f, new(), _ => zt, zt - zb)); cols.Add(f); break;
                case Cat.Beam:
                    if (Math.Max(e.P1.Z, e.P2.Z) < z0 || Math.Min(e.P1.Z, e.P2.Z) - e.H > z1 || (e.P2.XY - e.P1.XY).Len < 1 || !Close(new[] { e.P1.XY - new P2(half, half), e.P1.XY + new P2(half, half), e.P2.XY - new P2(half, half), e.P2.XY + new P2(half, half) })) break;
                    c.bodies.Add(new(Strip(p, e), new(), Along(e), e.H)); beams.Add(e); break;
                case Cat.Wall:
                    double w0 = e.P1.Z, w1 = Beams.WallTop(p, e); if (w1 < z0 || w0 > z1 || (e.P2.XY - e.P1.XY).Len < 1) break;
                    var wf = Edit.PlanEl.Outline(e); if (!Close(wf)) break;
                    c.bodies.Add(new(wf, new(), _ => w1, w1 - w0)); if (CurveAxis.Of(e) is not null) break; walls.Add((e, w1));
                    var wu = (e.P2.XY - e.P1.XY).Unit; var wn = wu.Perp * (e.B / 2 + 1);
                    foreach (var o in e.Openings) { var a = e.P1.XY + wu * o.Offset; var b = a + wu * o.Width; c.voids.Add(new(new() { a - wn, b - wn, b + wn, a + wn }, new(), _ => 0, 0, true, w0 + o.Sill, w0 + o.Head)); }
                    break;
                case Cat.Slab or Cat.Foundation when e.Outline.Count >= 3:
                    double t = e.B > 0 ? e.B : Urim.Default.DefaultSlab; if (e.Outline.Max(q => q.Z) < z0 || e.Outline.Min(q => q.Z) - t > z1) break;
                    var sp = e.Outline.Select(q => q.XY).ToList(); if (!Close(sp)) break;
                    c.bodies.Add(new(sp, e.Holes.Select(h => h.Select(q => q.XY).ToList()).ToList(), Plane(e), t)); break;
            }
        }
        // nyja e dy trarëve: prerja e brezave të tyre mbushet kur derdhet (qoshja e ndërtesës, kur trau është më i gjerë se kolona)
        for (int i = 0; i < beams.Count; i++)
            for (int j = i + 1; j < beams.Count; j++)
            {
                var a = beams[i]; var b = beams[j];
                foreach (var x in new[] { a.P1, a.P2 })
                    foreach (var y in new[] { b.P1, b.P2 })
                    {
                        if (Math.Abs(x.Z - y.Z) > 100 || (x.XY - y.XY).Len > 1500 || !cols.Any(q => In(q, x.XY, 50) && In(q, y.XY, 50))) continue;
                        if (Cross(a, b) is { } k) { double z = Math.Min(x.Z, y.Z); c.bodies.Add(new(k, new(), _ => z, Math.Min(a.H, b.H))); }
                    }
            }
        // qoshja e mureve: aksi i secilit ndalon te aksi i tjetrit, betoni shkon deri te faqja e jashtme
        for (int i = 0; i < walls.Count; i++)
            for (int j = i + 1; j < walls.Count; j++)
            {
                var (a, ta) = walls[i]; var (b, tb) = walls[j]; double lo2 = Math.Max(a.P1.Z, b.P1.Z), hi2 = Math.Min(ta, tb); if (hi2 - lo2 < 50) continue;
                if (new[] { a.P1, a.P2 }.Any(x => new[] { b.P1, b.P2 }.Any(y => (x.XY - y.XY).Len <= (a.B + b.B) / 2 + 50)) && Cross(a, b) is { } k) c.bodies.Add(new(k, new(), _ => hi2, hi2 - lo2));
            }
        return c;
    }

    /// <summary>
    /// Sa vazhdon trau përtej aksit te secili skaj (mm): deri te faqja e jashtme e kolonës më të ngushtë se ai dhe e murit që e mban, me gjithë gjerësinë –
    /// kështu derdhet; përndryshe anash kolonës a te cepi i murit do të mbetej një dhëmb bosh. 0 kur e mbulon vetë kolona.
    /// </summary>
    public static (double T1, double T2) Past(VkProject p, Element b)
    {
        var u = (b.P2.XY - b.P1.XY); if (u.Len < 1 || b.B <= 0) return (0, 0); u = u.Unit; double One(P3 end, P2 way)
        {
            double t = 0; var q = end.XY;
            foreach (var e in p.Around)
            {
                if (e.Cat is not (Cat.Column or Cat.Wall) || Math.Min(e.P1.Z, e.P2.Z) > end.Z - 50) continue;
                if (e.Cat == Cat.Column)
                {
                    if ((e.P2.XY - q).Len > 2000 || Math.Max(e.P1.Z, e.P2.Z) < end.Z - b.H - 50) continue; var f = Beams.ColumnFootprint(e); if (!In(f, q, 50)) continue;
                    var o = f.Select(x => x - q).ToList(); if (b.B / 2 > Math.Min(o.Max(x => x.Dot(way.Perp)), -o.Min(x => x.Dot(way.Perp))) + 5) t = Math.Max(t, o.Max(x => x.Dot(way)));
                }
                else
                {
                    var w = e.P2.XY - e.P1.XY; if (w.Len < 1 || CurveAxis.Of(e) is not null || Math.Min((e.P1.XY - q).Len, (e.P2.XY - q).Len) > b.B + e.B || Beams.WallTop(p, e) < end.Z - b.H - 50) continue;
                    double cr = Math.Abs(w.Unit.Cross(way)), s = (q - e.P1.XY).Dot(w.Unit); if (cr < 0.9 || s < -50 || s > w.Len + 50 || Math.Abs((q - e.P1.XY).Cross(w.Unit)) > e.B / 2 + 50) continue;
                    if (b.B / 2 > Math.Min(s, w.Len - s) + 5) t = Math.Max(t, e.B / 2 / cr);
                }
            }
            return t;
        }
        return (One(b.P1, u * -1), One(b.P2, u));
    }

    static List<P2> Strip(VkProject p, Element b)
    {
        var (t1, t2) = Past(p, b); var u = (b.P2.XY - b.P1.XY).Unit; var n = u.Perp * (b.B / 2); P2 x = b.P1.XY - u * t1, y = b.P2.XY + u * t2; return new() { x - n, y - n, y + n, x + n };
    }

    /// <summary>Prerja e dy brezave (trarë a mure) në plan; null kur janë gati paralelë.</summary>
    static List<P2>? Cross(Element a, Element b)
    {
        var u = (a.P2.XY - a.P1.XY).Unit; var v = (b.P2.XY - b.P1.XY).Unit; double cr = u.Cross(v); if (Math.Abs(cr) < 0.3) return null;
        double ka = a.B / 2 / Math.Abs(cr), kb = b.B / 2 / Math.Abs(cr); var o = a.P1.XY + u * ((b.P1.XY - a.P1.XY).Cross(v) / cr);
        return new() { o + u * kb + v * ka, o - u * kb + v * ka, o - u * kb - v * ka, o + u * kb - v * ka };
    }

    static bool In(List<P2> poly, P2 q, double tol = 1) => Geo.Inside(poly, q) || Geo.DistToPoly(poly, q) <= tol;

    static Func<P2, double> Along(Element e)
    {
        var a = e.P1.XY; var d = e.P2.XY - a; double l = d.Len, z0 = e.P1.Z, k = (e.P2.Z - z0) / l; var u = d * (1 / l); if (Math.Abs(k) < 1e-6) return _ => z0;
        return q => z0 + k * Math.Clamp((q - a).Dot(u), 0, l);
    }

    /// <summary>Rrafshi i faqes së sipërme (konturi i soletës së pjerrët nuk është në një kuotë).</summary>
    static Func<P2, double> Plane(Element e)
    {
        double lo = e.Outline.Min(q => q.Z), hi = e.Outline.Max(q => q.Z); if (hi - lo < 1) return _ => hi;
        var n = new P3(0, 0, 0); for (int i = 0; i < e.Outline.Count; i++) { var a = e.Outline[i]; var b = e.Outline[(i + 1) % e.Outline.Count]; n += new P3((a.Y - b.Y) * (a.Z + b.Z), (a.Z - b.Z) * (a.X + b.X), (a.X - b.X) * (a.Y + b.Y)); }
        if (Math.Abs(n.Z) < 1e-6) return _ => hi; var o = e.Outline[0]; double gx = -n.X / n.Z, gy = -n.Y / n.Z;
        return q => Math.Clamp(o.Z + gx * (q.X - o.X) + gy * (q.Y - o.Y), lo, hi);
    }

    /// <summary>A ka beton te pika (jo brenda një dere a dritareje, kur aty nuk ka edhe trup tjetër)?</summary>
    public bool Has(P2 q, double z)
    {
        bool Body(Body b) { double t = b.Top(q); return z <= t + 1 && z >= t - b.H - 1 && In(b.Poly, q) && !b.Holes.Any(h => Geo.Inside(h, q) && Geo.DistToPoly(h, q) > 1); }
        return bodies.Any(b => Body(b) && !voids.Any(v => z > v.Sill + 1 && z < v.Head - 1 && Geo.Inside(v.Poly, q)));
    }

    /// <summary>Sa larg vazhdon betoni nga pika në drejtimin <paramref name="u"/> (mm, me hapa 10), deri në <paramref name="most"/>.</summary>
    public double Room(P2 q, double z, P2 u, double most)
    {
        double k = 0; while (k < most && Has(q + u * (k + 10), z)) k += 10; return k;
    }
}
