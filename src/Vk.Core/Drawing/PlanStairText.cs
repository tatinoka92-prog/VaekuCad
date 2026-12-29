namespace Vk.Core.Drawing;

/// <summary>Vendet e shkrimeve të shkallës në plan: ngjitjet e krahut të shkurtër dhe kuota ku nis krahu.</summary>
public static partial class PlanSheet
{
    /// <summary>
    /// Krahu më i shkurtër se teksti i ngjitjeve (p.sh. 3×17/28 ndërmjet dy pushimeve): teksti del në krah të tij, te vrima mes krahëve ose
    /// në anën tjetër, që të mos bjerë mbi kuotat e pushimeve. Kur s'ka vend, false dhe teksti mbetet brenda krahut.
    /// </summary>
    static bool ShortFlight(Drawing d, StairEl t, List<P2> poly, double k, P2 a, P2 b, string mark, string dim, List<Box> occupied, Floor fl)
    {
        var mid = (a + b) / 2; var u = (b - a).Unit; var n = u.Perp;
        if (Chord(poly, mid, n) is not { } ch) return false;
        double rot = Math.Atan2(n.Y, n.X); if (rot > Math.PI / 2 + 1e-6) rot -= Math.PI; else if (rot <= -Math.PI / 2 + 1e-6) rot += Math.PI;
        var stairs = fl.Stairs.Select(x => x.Poly.Select(q => q * k).ToList()).ToList(); var cuts = fl.Cuts.Select(x => x.Poly.Select(q => q * k).ToList()).ToList();
        // marka shkruhet vetëm te krahu i shkurtër që s'ka krah tjetër pranë me të njëjtën markë
        bool named = fl.Stairs.Any(x => !ReferenceEquals(x, t) && x.Steps > 1 && x.Mark == t.Mark && (Geo.BoundsOf(x.Poly).Center - Geo.BoundsOf(t.Poly).Center).Len < 6000);
        foreach (var (s, h) in new[] { MinText, 2.1, TightText }.SelectMany(z => (named ? new[] { dim } : new[] { $"{mark}  {dim}", dim }).Select(q => (q, z))))
        {
            double w = TextMetrics.Width(s, h, true); (P2 At, double Cost)? best = null;
            foreach (var (face, dir) in new[] { (ch.Item2, n), (ch.Item1, n * -1) })
                foreach (double off in new[] { 0, 0.5, -0.5, 1, -1, 1.5, -1.5, 2, -2, 3, -3, 4, -4 })
                {
                    var at = face + dir * (0.8 + w / 2) + u * off;
                    var c = new[] { -1.0, 0, 1 }.SelectMany(i => new[] { -1.0, 1 }.Select(j => at + n * (i * (w / 2 + 0.2)) + u * (j * (h / 2 + 0.2)))).ToList(); var bx = Geo.BoundsOf(c);
                    if (occupied.Any(o => o.Overlaps(bx, 0.1)) || c.Any(q => stairs.Any(x => Geo.Inside(x, q)) || cuts.Any(x => Geo.Inside(x, q)))) continue;
                    // te vrima e shkallës më mirë se mbi soletë; pastaj sa më pranë mesit të krahut
                    double cost = Math.Abs(off) + (fl.Slabs.Any(x => Geo.Inside(x.Outer, at / k) && !x.Holes.Any(o => Geo.Inside(o, at / k))) ? 20 : 0) + (Lines(fl, k).Any(l => Crosses(bx, l.A, l.B)) ? 10 : 0);
                    if (best is null || cost < best.Value.Cost - 1e-9) best = (at, cost);
                }
            if (best is not { } ok) continue;
            var tb = Box.Empty; d.T(ok.At, h, s, Layers.Text, HA.Center, VA.Middle, rot, true).Extend(ref tb); occupied.Add(tb); return true;
        }
        return false;
    }

    /// <summary>Vijat që një kuotë nuk duhet t'i presë: faqet e trarëve dhe konturet e soletave me hapjet, në mm letre.</summary>
    static IEnumerable<(P2 A, P2 B)> Lines(Floor fl, double k) =>
        fl.Beams.Select(b => b.Poly).Concat(fl.Slabs.SelectMany(s => s.Holes.Prepend(s.Outer))).SelectMany(p => p.Select((q, i) => (q * k, p[(i + 1) % p.Count] * k)));

    /// <summary>Segmenti hyn në kuti.</summary>
    static bool Crosses(Box b, P2 a, P2 c)
    {
        if (b.Contains(a) || b.Contains(c)) return true;
        if (Math.Max(a.X, c.X) < b.MinX || Math.Min(a.X, c.X) > b.MaxX || Math.Max(a.Y, c.Y) < b.MinY || Math.Min(a.Y, c.Y) > b.MaxY) return false;
        var v = c - a; double Side(double x, double y) => v.Cross(new P2(x, y) - a);
        var s = new[] { Side(b.MinX, b.MinY), Side(b.MaxX, b.MinY), Side(b.MaxX, b.MaxY), Side(b.MinX, b.MaxY) };
        return s.Min() < 0 && s.Max() > 0;
    }

    /// <summary>
    /// Kuota ku nis krahu, e gjitha jashtë tij para ngjitjes së parë. Kur krahu nis nga një pushim, kuota është te pushimi dhe nuk
    /// përsëritet. Kur aty kalon faqja e një trau ose një shkrim tjetër, kuota shkon te vendi i lirë më i afërt.
    /// </summary>
    static void StartLevel(Drawing d, StairEl t, P2 a, P2 u, double k, List<Box> occupied, Floor fl)
    {
        if (fl.Stairs.Any(o => o.Steps <= 1 && Math.Abs(o.Z0 - t.Z0) < 60 && Geo.Inside(o.Poly, a * (1 / k) - u * 150))) return;
        string s = Num.Level(t.Z0); double h = MinText, w = 0; var n = u.Perp;
        P2 At(double off, double side) => a - u * (1.2 + off + Math.Abs(u.X) * w / 2 + Math.Abs(u.Y) * h / 2) + n * side;
        Box B(P2 q) => new(q.X - w / 2, q.Y - h / 2, q.X + w / 2, q.Y + h / 2);
        var near = Lines(fl, k).Where(l => Crosses(new Box(a.X - 16, a.Y - 16, a.X + 16, a.Y + 16), l.A, l.B)).ToList();
        bool Free(P2 q) { var b = B(q).Inflate(0.2); return !occupied.Any(o => o.Overlaps(b, 0)) && !near.Any(l => Crosses(b, l.A, l.B)) && !fl.Cuts.Any(c => Geo.Inside(c.Poly, q / k)) && !fl.Stairs.Any(x => Geo.Inside(x.Poly, q / k)); }
        P2? at = null;
        foreach (double z in new[] { MinText, 2.1, TightText })
        {
            h = z; w = TextMetrics.Width(s, h);
            var spots = Enumerable.Range(0, 13).SelectMany(i => new[] { 0, 1.0, -1, 2, -2, 3, -3, 4, -4 }.Select(j => (Q: At(i * 0.5, j), Cost: i * 0.5 + Math.Abs(j)))).OrderBy(x => x.Cost).Select(x => (P2?)x.Q);
            if ((at = spots.FirstOrDefault(q => Free(q!.Value))) is not null) break;
        }
        var b = Box.Empty; d.T(at ?? At(0, 0), h, s, Layers.Text, HA.Center, VA.Middle).Extend(ref b); occupied.Add(b);
    }
}
