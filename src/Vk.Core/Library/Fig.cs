using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Library;

using Dwg = Vk.Core.Drawing.Drawing;

/// <summary>
/// Pjesët e vizatuara të bibliotekës (mm letre): prerja me stafat me qoshe të lakuara dhe grepa 135° rreth shufrës, format e
/// stafave një nga një me kuota, pamja në lartësi / gjatësi me zonat e hapave.
/// </summary>
static class Fig
{
    public static string Cm(double mm) => Num.F(mm / 10, "0.#");

    static P2 Rot(P2 v, double a) => new(v.X * Math.Cos(a) - v.Y * Math.Sin(a), v.X * Math.Sin(a) + v.Y * Math.Cos(a));
    static double Turn(P2 a, P2 b) => Math.Atan2(a.X * b.Y - a.Y * b.X, a.Dot(b));

    static IEnumerable<P2> Arc(P2 c, P2 from, double ang, double minStep = 0.2)
    {
        int n = Math.Max(2, (int)Math.Ceiling(Math.Abs(ang) / minStep));
        for (int i = 0; i <= n; i++) yield return c + Rot(from - c, ang * i / n);
    }

    static List<P2> Ccw(IReadOnlyList<P2> p) => Geo.Area(p) >= 0 ? p.ToList() : p.Reverse().ToList();

    /// <summary>Qoshja e grepave: 90°, sa më lart-majtas; <paramref name="turn"/> kalon te qoshja tjetër (alternimi).</summary>
    static int HookCorner(List<P2> c, int turn)
    {
        var b = Geo.BoundsOf(c);
        double Ang(int i) => Math.Abs(Turn((c[i] - c[(i - 1 + c.Count) % c.Count]).Unit, (c[(i + 1) % c.Count] - c[i]).Unit)) * 180 / Math.PI;
        var ok = Enumerable.Range(0, c.Count).Where(i => Math.Abs(Ang(i) - 90) < 3).ToList();
        if (ok.Count == 0) ok = Enumerable.Range(0, c.Count).ToList();
        int q = ok.OrderBy(i => (c[i] - new P2(b.MinX, b.MaxY)).Len).First();
        return ok[(ok.IndexOf(q) + turn) % ok.Count];
    }

    /// <summary>
    /// Vija qendrore e stafës së mbyllur si shufër e vetme: krahu i grepit → 135° rreth shufrës së qoshes → brinjët me qoshe të
    /// lakuara (rrezja ρ) → 135° → krahu tjetër.
    /// </summary>
    public static List<P2> HoopPath(IReadOnlyList<P2> corners, double rho, double hook, int turn = 0, double hookAngle = 0)
    {
        var c = Ccw(corners); int n = c.Count, h = HookCorner(c, turn);
        P2 At(int i) => c[((i % n) + n) % n];
        (P2 C, double R) Fillet(int i)
        {
            var u = (At(i) - At(i - 1)); var v = (At(i + 1) - At(i));
            double th = Math.Abs(Turn(u.Unit, v.Unit)), r = Math.Min(rho, 0.45 * Math.Min(u.Len, v.Len) / Math.Max(Math.Tan(th / 2), 1e-3));
            // qendra: në brendësi, r larg të dy brinjëve
            var p = At(i) - u.Unit * (r * Math.Tan(th / 2)) + new P2(-u.Unit.Y, u.Unit.X) * r;
            return (p, r);
        }
        var res = new List<P2>();
        var hu = (At(h) - At(h - 1)).Unit; var hv = (At(h + 1) - At(h)).Unit;
        var (hc, hr) = Fillet(h);
        var bis = (hv - hu).Unit;                                    // drejt brendësisë
        if (hookAngle != 0) bis = Rot(hu, hookAngle);
        // skaji i parë (udhëton mbrapsht −v, kthehet djathtas deri te drejtimi i krahut)
        var back = hv * -1;
        var s0 = hc + new P2(-back.Y, back.X) * hr;
        double a0 = Turn(back, bis); if (a0 > 0) a0 -= 2 * Math.PI;
        var arc0 = Arc(hc, s0, a0).ToList();
        res.Add(arc0[^1] + bis * hook);
        arc0.Reverse(); res.AddRange(arc0);
        for (int j = 1; j < n; j++)
        {
            var (fc, fr) = Fillet(h + j);
            var u = (At(h + j) - At(h + j - 1)).Unit; var v = (At(h + j + 1) - At(h + j)).Unit;
            if (Math.Abs(Turn(u, v)) < 0.02) continue;
            var st = fc + new P2(u.Y, -u.X) * fr;
            res.AddRange(Arc(fc, st, Turn(u, v)));
        }
        var s1 = hc + new P2(hu.Y, -hu.X) * hr;
        double a1 = Turn(hu, bis); if (a1 < 0) a1 += 2 * Math.PI;
        var arc1 = Arc(hc, s1, a1).ToList();
        res.AddRange(arc1);
        res.Add(arc1[^1] + bis * hook);
        return res;
    }

    /// <summary>Polilinja e hapur me qoshe të lakuara (rrezja ρ në vijën qendrore).</summary>
    public static List<P2> Fillet(IReadOnlyList<P2> p, double rho)
    {
        var res = new List<P2> { p[0] };
        for (int i = 1; i + 1 < p.Count; i++)
        {
            var u = p[i] - p[i - 1]; var v = p[i + 1] - p[i]; double t = Turn(u.Unit, v.Unit);
            if (Math.Abs(t) < 0.02) { res.Add(p[i]); continue; }
            double tn = Math.Tan(Math.Abs(t) / 2), r = Math.Min(rho, 0.49 * Math.Min(u.Len, v.Len) / tn);
            var st = p[i] - u.Unit * (r * tn); var c = st + (t > 0 ? u.Unit.Perp : u.Unit.Perp * -1) * r;
            res.AddRange(Arc(c, st, t));
        }
        res.Add(p[^1]);
        return res;
    }

    /// <summary>
    /// Grepi 135° rreth një shufre: vija vjen me drejtimin <paramref name="u"/>, kthehet majtas (+1) ose djathtas (−1) dhe vazhdon me krahun.
    /// </summary>
    public static List<P2> HookAt(P2 bar, P2 u, int turn, double rho, double tail, double deg = 135)
    {
        var st = bar + (turn > 0 ? u.Perp * -1 : u.Perp) * rho;
        var a = Arc(bar, st, turn * deg * Math.PI / 180).ToList();
        a.Add(a[^1] + Rot(u, turn * deg * Math.PI / 180) * tail);
        return a;
    }

    /// <summary>Shufër e lirë (jo stafë poligonale) me kuotat jashtë–jashtë të kutisë, numrin dhe gjatësinë.</summary>
    public static Dwg Free(int nr, IReadOnlyList<P2> path, double dia, double len, double k, string label = "", (double W, double H) size = default, string mark = "StØ")
    {
        var d = new Dwg($"forma{nr}"); const double th = 1.9;
        Bar(d, path, default, k, dia);
        var b = Geo.BoundsOf(path); double o = dia / 2 * k + 0.9;
        if (size.W > 0) d.T(new P2(b.Center.X * k, b.MaxY * k + o), th, Num.Cm5(size.W), Layers.Text, HA.Center);
        if (size.H > 0) d.T(new P2(b.MaxX * k + o, b.Center.Y * k), th, Num.Cm5(size.H), Layers.Text, HA.Center, VA.Top, Math.PI / 2);
        Label(d, nr, $"{mark}{Num.F(dia)}  L={Num.Cm(len)}", label);
        return d.Normalized();
    }

    static void Label(Dwg d, int nr, string t, string label)
    {
        var e = d.Extents;
        d.Bubble(new P2(e.MinX + 2, e.MinY - 3.6), nr, 1.9);
        d.T(new P2(e.MinX + 4.8, e.MinY - 3.6), 2.0, t, Layers.Text, HA.Left, VA.Middle, 0, true);
        if (label.Length > 0) d.T(new P2(e.MinX, e.MinY - 6.4), 1.7, label, Layers.Text, HA.Left, VA.Top);
    }

    /// <summary>Rrethi i mbyllur me mbivendosje dhe grepa 135° në të dy skajet.</summary>
    public static List<P2> RingPath(P2 c, double r, double lap, double dst, double hook, double start = 100)
    {
        double a = start * Math.PI / 180, dl = lap / r, tot = 2 * Math.PI + dl;
        var res = new List<P2>();
        P2 P(double t, double rr) => c + new P2(Math.Cos(t), Math.Sin(t)) * rr;
        var h0 = Rot(new P2(-Math.Sin(a), Math.Cos(a)) * -1, -135 * Math.PI / 180);
        res.Add(P(a, r) + h0 * hook);
        int n = 72;
        for (int i = 0; i <= n; i++)
        {
            double t = tot * i / n;
            double rr = t < 2 * Math.PI - 0.15 ? r : r - dst * Math.Min(1, (t - 2 * Math.PI + 0.15) / 0.15);
            res.Add(P(a + t, rr));
        }
        double e = a + tot;
        res.Add(P(e, r - dst) + Rot(new P2(-Math.Sin(e), Math.Cos(e)), 135 * Math.PI / 180) * hook);
        return res;
    }

    /// <summary>
    /// Brinjët që bien mbi stafat e mëparshme futen brenda me trashësinë e stafës (në vepër rrinë njëra mbi tjetrën), që në
    /// prerje të shihen të gjitha.
    /// </summary>
    public static List<P2> Aside(IReadOnlyList<P2> hoop, IReadOnlyList<IReadOnlyList<P2>> before, double step)
    {
        var c = Ccw(hoop); int n = c.Count;
        var off = new double[n];
        for (int i = 0; i < n; i++)
        {
            var a = c[i]; var b = c[(i + 1) % n]; var u = (b - a).Unit;
            foreach (var o in before)
                for (int j = 0; j < o.Count; j++)
                {
                    var p = o[j]; var q = o[(j + 1) % o.Count]; var w = (q - p).Unit;
                    if (Math.Abs(u.X * w.Y - u.Y * w.X) > 0.02 || Math.Abs((p - a).Dot(u.Perp)) > 2) continue;
                    double p0 = (p - a).Dot(u), p1 = (q - a).Dot(u), len = (b - a).Len;
                    if (Math.Min(Math.Max(p0, p1), len) - Math.Max(Math.Min(p0, p1), 0) > 5) { off[i] += step; break; }
                }
        }
        var res = new List<P2>();
        for (int i = 0; i < n; i++)
        {
            int pv = (i - 1 + n) % n;
            var u = (c[i] - c[pv]).Unit; var v = (c[(i + 1) % n] - c[i]).Unit;
            var a = c[pv] + new P2(-u.Y, u.X) * off[pv]; var b = c[i] + new P2(-v.Y, v.X) * off[i];
            res.Add(Cross(a, u, b, v) ?? c[i] + new P2(-u.Y, u.X) * off[pv]);
        }
        return res;
    }

    /// <summary>Kryqëzimi i dy drejtëzave (pika, drejtimi); null kur janë paralele.</summary>
    public static P2? Cross(P2 a, P2 u, P2 b, P2 v)
    {
        double den = u.X * v.Y - u.Y * v.X;
        if (Math.Abs(den) < 1e-6) return null;
        var w = b - a;
        return a + u * ((w.X * v.Y - w.Y * v.X) / den);
    }

    public static void Bar(Dwg d, IEnumerable<P2> pts, P2 at, double k, double dia, string layer = Layers.Stirrup, bool closed = false) =>
        d.Add(new PLine(pts.Select(p => at + p * k).ToList(), closed, layer, Math.Max(0.3, dia * k)));

    /// <summary>Stafa e një prerjeje: drejtkëndësh / poligon, rreth, ovale.</summary>
    static void DrawHoop(Dwg d, Hoop h, IReadOnlyList<P2> shifted, P2 at, double k, double dst, double dia, double hook, int turn, bool spiral = false)
    {
        if (h.Open) Bar(d, Hoop.TiePath(h.Corners[0], h.Corners[1], (dia + dst) / 2, hook), at, k, dst);
        else if (h.Round)
        {
            var c = Geo.Centroid(h.Corners);
            if (spiral) Bar(d, Geo.CirclePts(c, h.Radius, 72), at, k, dst, closed: true);
            else Bar(d, RingPath(c, h.Radius, h.Lap, dst, hook), at, k, dst);
        }
        else if (h.Arcs.Count > 0) { Bar(d, Ccw(h.Corners), at, k, dst, closed: true); OvalHook(d, h, at, k, dst, hook); }
        else Bar(d, HoopPath(shifted, (dia + dst) / 2, hook, turn), at, k, dst);
    }

    static void OvalHook(Dwg d, Hoop h, P2 at, double k, double dst, double hook)
    {
        // grepat te fillimi i harkut (pjesa e drejtë sipër)
        var b = Geo.BoundsOf(h.Corners); bool lx = b.W >= b.H;
        var p = lx ? new P2(b.Center.X, b.MaxY) : new P2(b.MinX, b.Center.Y);
        foreach (var sg in new[] { -1, 1 })
        {
            var s = p + (lx ? new P2(sg * dst * 1.2, 0) : new P2(0, sg * dst * 1.2));
            var dir = lx ? new P2(-sg * 0.7, -1).Unit : new P2(1, -sg * 0.7).Unit;
            Bar(d, new[] { s, s + dir * hook }, at, k, dst);
        }
    }

    /// <summary>Prerja: betoni, stafat (secila e dukshme), shufrat. <paramref name="at"/> = vendi i (0,0) të prerjes.</summary>
    public static void Section(Dwg d, Section sec, SectionBars sb, double dst, double hook, P2 at, double k, bool spiral = false, bool dims = true)
    {
        List<P2> M(IEnumerable<P2> p) => p.Select(q => at + q * k).ToList();
        var o = M(sec.Outline); var holes = sec.Holes.Select(h => (IReadOnlyList<P2>)M(h)).ToList();
        d.Add(new Hatch(o, Layers.ConcreteFill) { Holes = holes });
        d.Add(new PLine(o, true, Layers.Concrete));
        foreach (var h in holes) d.Add(new PLine(h, true, Layers.Concrete));
        var before = new List<IReadOnlyList<P2>>();
        int i = 0;
        foreach (var h in sb.Hoops)
        {
            var sh = h.Open || h.Round || h.Arcs.Count > 0 ? h.Corners : Aside(h.Corners, before, dst);
            DrawHoop(d, h, sh, at, k, dst, sb.Dia, hook, i++ == 0 ? 0 : i, spiral);
            before.Add(h.Corners);
        }
        foreach (var p in sb.Pos) d.Add(new Circle(at + p * k, sb.Dia / 2.0 * k, Layers.BarDot, true));
        if (!dims) return;
        var b = Geo.BoundsOf(sec.Outline);
        if (sec.Kind == ShapeKind.Circle)
        {
            d.Add(new Dim(at + new P2(b.MinX, b.MinY) * k, at + new P2(b.MaxX, b.MinY) * k, -6, 1 / k, Layers.Dim, "Ø" + Cm(sec.D)));
            return;
        }
        d.Add(new Dim(at + new P2(b.MinX, b.MinY) * k, at + new P2(b.MaxX, b.MinY) * k, -6, 1 / k, Layers.Dim));
        d.Add(new Dim(at + new P2(b.MinX, b.MinY) * k, at + new P2(b.MinX, b.MaxY) * k, 6, 1 / k, Layers.Dim));
        // krahët e L / T / + : trashësitë
        if (sec.Kind is not (ShapeKind.Rect or ShapeKind.Oval) && sec.Arms is null && Geo.IsOrtho(sec.Outline))
        {
            var xs = sec.Outline.Select(p => p.X).Distinct().OrderBy(x => x).ToList(); var ys = sec.Outline.Select(p => p.Y).Distinct().OrderBy(y => y).ToList();
            if (xs.Count > 2) for (int j = 0; j + 1 < xs.Count; j++) d.Add(new Dim(at + new P2(xs[j], b.MaxY) * k, at + new P2(xs[j + 1], b.MaxY) * k, 5, 1 / k, Layers.Dim));
            if (ys.Count > 2) for (int j = 0; j + 1 < ys.Count; j++) d.Add(new Dim(at + new P2(b.MaxX, ys[j]) * k, at + new P2(b.MaxX, ys[j + 1]) * k, -5, 1 / k, Layers.Dim));
        }
    }

    /// <summary>
    /// Forma e një stafe më vete: vija me grepa, brinjët jashtë–jashtë (cm), krahu i grepit dhe poshtë "① StØ8 L=…".
    /// Kthen vizatimin me këndin poshtë-majtas te (0,0).
    /// </summary>
    public static Dwg Shape(int nr, Hoop h, double dst, double dia, double hook, double len, double k, string label = "", bool spiral = false)
    {
        var d = new Dwg($"forma{nr}");
        DrawHoop(d, h, h.Corners, default, k, dst, dia, hook, 0, spiral);
        var b = Geo.BoundsOf(h.Corners); const double th = 1.9;
        double o = dst / 2 * k + 0.9;
        if (h.Open)
        {
            // stafa C: krahu jashtë–jashtë në anën pa grepa
            var p = h.Corners[0]; var q = h.Corners[1]; var u = (q - p).Unit; var nrm = u.Perp * -1;
            double ang = Math.Atan2(u.Y, u.X);
            if (ang > Math.PI / 2 + 1e-6) ang -= Math.PI; else if (ang <= -Math.PI / 2 + 1e-6) ang += Math.PI;
            var up = new P2(-Math.Sin(ang), Math.Cos(ang));
            d.T((p + q) / 2 * k + nrm * o, th, Num.Cm5((q - p).Len + dst), Layers.Text, HA.Center, up.Dot(nrm) > 0 ? VA.Bottom : VA.Top, ang);
        }
        else if (h.Round)
        {
            d.T(Geo.Centroid(h.Corners) * k + new P2(0, -h.Radius * k * 0.35), th, "Ø" + Num.Cm5(2 * h.Radius + dst), Layers.Text, HA.Center, VA.Middle);
            if (h.Lap > 0 && !spiral) d.T(new P2(b.Center.X * k, b.MaxY * k + o), th, "mbivendosje " + Cm(h.Lap), Layers.Text, HA.Center);
        }
        else
        {
            var c = Ccw(h.Corners); var outer = Geo.Offset(c, -dst / 2);
            if (Geo.BoundsOf(outer).W < b.W) outer = Geo.Offset(c, dst / 2);
            bool rect = c.Count == 4 && Geo.IsOrtho(c);
            var arcs = h.Arcs;
            bool OnArc(P2 q) => arcs.Any(a => Math.Abs((q - a.C).Len - a.R) < 0.03 * a.R + 1);
            var said = new HashSet<string>();
            for (int i = 0; i < c.Count; i++)
            {
                var p = c[i]; var q = c[(i + 1) % c.Count];
                double l = (outer[(i + 1) % c.Count] - outer[i]).Len;
                if (l * k < 4 || OnArc(p) && OnArc(q) && (q - p).Len < 0.6 * Math.Min(b.W, b.H)) continue;
                var u = (q - p).Unit; var nrm = new P2(u.Y, -u.X);     // jashtë (CCW)
                // drejtkëndëshi: një herë çdo përmasë (sipër dhe djathtas); poligoni: brinjët e barabarta një herë
                if (rect && Math.Abs(u.X) > 0.999 && nrm.Y < 0 || rect && Math.Abs(u.Y) > 0.999 && nrm.X < 0) continue;
                if (!rect && !said.Add(Cm(l))) continue;
                double ang = Math.Atan2(u.Y, u.X);
                if (ang > Math.PI / 2 + 1e-6) ang -= Math.PI; else if (ang <= -Math.PI / 2 + 1e-6) ang += Math.PI;
                var up = new P2(-Math.Sin(ang), Math.Cos(ang));
                d.T((p + q) / 2 * k + nrm * o, th, Num.Cm5(l), Layers.Text, HA.Center, up.Dot(nrm) > 0 ? VA.Bottom : VA.Top, ang);
            }
            if (arcs.Count > 0) d.T(arcs[0].C * k, th, "R" + Num.Cm5(arcs[0].R + dst / 2), Layers.Text, HA.Center, VA.Middle);
        }
        Label(d, nr, spiral ? $"SpØ{Num.F(dst)}  L={Num.F(len / 1000, "0.0")} m" : $"StØ{Num.F(dst)}  L={Num.Cm(len)}", label);
        return d.Normalized();
    }

    /// <summary>Vendos vizatimet në rreshta brenda gjerësisë; kthen lartësinë e zënë. <paramref name="top"/> = këndi lart-majtas.</summary>
    public static double Flow(Dwg d, IEnumerable<Dwg> items, P2 top, double width, double gap = 7)
    {
        double x = 0, y = 0, h = 0;
        foreach (var it in items)
        {
            var e = it.Extents;
            if (x > 0 && x + e.W > width) { x = 0; y += h + gap; h = 0; }
            d.Add(it, new P2(top.X + x - e.MinX, top.Y - y - e.MaxY));
            x += e.W + gap; h = Math.Max(h, e.H);
        }
        return y + h;
    }

    /// <summary>Titulli i vogël i një pamjeje.</summary>
    public static void Head(Dwg d, P2 at, string s, string scale = "")
    {
        var t = d.T(at, 2.6, s, Layers.Title, HA.Left, VA.Bottom, 0, true);
        d.L(at + new P2(0, -0.9), at + new P2(t.Width, -0.9), Layers.Title);
        if (scale.Length > 0) d.T(at + new P2(t.Width + 2.5, 0), 2.0, scale, Layers.Text);
    }

    /// <summary>Një zonë stafash përgjatë aksit: nga, deri, hapi, emri.</summary>
    public sealed record Zone(double A, double B, double S, string Name);

    /// <summary>Pozicionet e stafave: e para te <paramref name="first"/>, hapi i zonës ku bie stafa tjetër, e fundit ≤ <paramref name="end"/>.</summary>
    public static List<double> Positions(IReadOnlyList<Zone> zones, double first, double end)
    {
        var res = new List<double>();
        double z = first;
        while (z <= end + 0.5 && res.Count < 2000)
        {
            res.Add(z);
            // hapi i zonës ku ndodhet stafa; në kufi merret më i vogli
            var here = zones.FirstOrDefault(q => z < q.B - 0.5) ?? zones[^1];
            double nx = z + here.S;
            var next = zones.FirstOrDefault(q => nx < q.B - 0.5) ?? zones[^1];
            if (next.S < here.S && nx > here.B) nx = Math.Max(z + next.S, Math.Min(nx, here.B));
            z = nx;
        }
        return res;
    }

    /// <summary>Kolona ose skaji i murit në lartësi: betoni, stafat në vend, shufrat me mbivendosjen, zonat me hapat.</summary>
    public static Dwg Tall(double b, double storey, double joint, IReadOnlyList<Zone> zones, IReadOnlyList<double> pos, double dst, double dia, double cover,
                           double lap, double k, IReadOnlyList<double> barX, bool spiral = false, string jointName = "nyja")
    {
        var d = new Dwg("lartesia");
        double hb = b / 2, ext = Math.Max(lap, 300) + 250, slab = Math.Min(joint, 250);
        P2 P(double x, double z) => new(x * k, z * k);
        double wing = Math.Max(250, b * 0.45);
        // soleta poshtë dhe sipër, kolona
        foreach (var z in new[] { 0.0, storey })
        {
            double h = z == 0 ? slab : joint;
            var o = new[] { P(-hb - wing, z - h), P(hb + wing, z - h), P(hb + wing, z), P(-hb - wing, z) };
            d.Add(new Hatch(o, Layers.ConcreteFill));
            d.L(o[0], o[1], Layers.Concrete); d.L(o[3], o[2], Layers.Concrete);
        }
        d.Add(new Hatch(new[] { P(-hb, 0), P(hb, 0), P(hb, storey + ext), P(-hb, storey + ext) }, Layers.ConcreteFill));
        d.L(P(-hb, 0), P(-hb, storey - joint), Layers.Concrete); d.L(P(hb, 0), P(hb, storey - joint), Layers.Concrete);
        d.L(P(-hb, storey), P(-hb, storey + ext), Layers.Concrete); d.L(P(hb, storey), P(hb, storey + ext), Layers.Concrete);
        d.L(P(-hb - 60, storey + ext), P(hb + 60, storey + ext), Layers.Thin);
        // stafat
        double w = hb - cover;
        foreach (var z in pos)
        {
            if (spiral)
            {
                double s = zones.FirstOrDefault(q => z < q.B - 0.5)?.S ?? zones[^1].S;
                d.Add(new PLine(new[] { P(-w, z), P(w, z + s / 2) }, false, Layers.Stirrup, Math.Max(0.25, dst * k)));
                d.Add(new PLine(new[] { P(w, z + s / 2), P(-w, z + s) }, false, Layers.Stirrup, 0.13));
            }
            else d.Add(new PLine(new[] { P(-w, z), P(w, z) }, false, Layers.Stirrup, Math.Max(0.25, dst * k)));
        }
        // shufrat: e katit (0 → kati + l0) dhe ajo e katit poshtë që del l0 mbi soletë, ngjitur
        double bw = Math.Max(0.35, dia * k);
        foreach (var x in barX)
        {
            double side = x > 0 ? -1 : 1;
            d.Add(new PLine(new[] { P(x, 0), P(x, storey - 300), P(x + side * dia, storey - 50), P(x + side * dia, storey + lap) }, false, Layers.Bar, bw));
            if (lap > 0) d.Add(new PLine(new[] { P(x + side * dia, -slab), P(x + side * dia, lap) }, false, Layers.Bar, bw));
            d.Add(new PLine(new[] { P(x, storey), P(x, storey + ext - 40) }, false, Layers.Bar, bw));
        }
        // kuotat e zonave majtas, etiketat djathtas
        double xd = -hb - wing;
        foreach (var z in zones)
        {
            if (z.B - z.A < 1) continue;
            d.Add(new Dim(P(xd, z.A), P(xd, z.B), 5, 1 / k, Layers.Dim));
            int n = pos.Count(p => p >= z.A - 0.5 && p < z.B - 0.5);
            double yt = (z.A + z.B) / 2 * k, xt = (hb + wing) * k + 3;
            bool two = (z.B - z.A) * k > 5.2;
            d.T(new P2(xt, yt + (two ? 0.3 : 0)), 1.9, spiral ? $"SpØ{Num.F(dst)}/{Cm(z.S)}" : $"{n} StØ{Num.F(dst)}/{Cm(z.S)}", Layers.Text, HA.Left, two ? VA.Bottom : VA.Middle, 0, true);
            if (two) d.T(new P2(xt, yt - 0.5), 1.6, z.Name, Layers.Text, HA.Left, VA.Top);
            d.L(new P2((hb + wing) * k + 1, z.B * k), new P2((hb + wing) * k + 6, z.B * k), Layers.Thin);
        }
        d.Add(new Dim(P(xd, 0), P(xd, storey), 12, 1 / k, Layers.Dim));
        if (lap > 0)
        {
            d.Add(new Dim(P(hb, storey), P(hb, storey + lap), -4, 1 / k, Layers.Dim));
            d.T(P(hb, storey + lap / 2) + new P2(6.5, 0), 1.7, "l0 mbi soletë", Layers.Text, HA.Left, VA.Middle);
        }
        return d.Normalized();
    }

    /// <summary>Trau në gjatësi: hapësira me stafat në vend, hekurat sipër e poshtë, zonat me hapat.</summary>
    public static Dwg Long(double h, double ln, double bc, IReadOnlyList<Zone> zones, IReadOnlyList<double> pos, double dst, double dia, double diaTop, double cover, double k)
    {
        var d = new Dwg("gjatesia");
        P2 P(double x, double y) => new(x * k, y * k);
        double stub = Math.Max(350, h * 0.5), over = bc + 250;
        d.Add(new Hatch(new[] { P(-over, 0), P(ln + over, 0), P(ln + over, h), P(-over, h) }, Layers.ConcreteFill));
        foreach (var x in new[] { -bc, ln })
            d.Add(new Hatch(new[] { P(x, -stub), P(x + bc, -stub), P(x + bc, h + stub), P(x, h + stub) }, Layers.ConcreteFill));
        foreach (var x in new[] { -bc, 0.0, ln, ln + bc })
        {
            d.L(P(x, -stub), P(x, 0), Layers.Concrete); d.L(P(x, h), P(x, h + stub), Layers.Concrete);
        }
        foreach (var y in new[] { 0.0, h })
        {
            d.L(P(-over, y), P(-bc, y), Layers.Concrete); d.L(P(0, y), P(ln, y), Layers.Concrete); d.L(P(ln + bc, y), P(ln + over, y), Layers.Concrete);
        }
        foreach (var x in pos) d.Add(new PLine(new[] { P(x, cover), P(x, h - cover) }, false, Layers.Stirrup, Math.Max(0.25, dst * k)));
        d.Add(new PLine(new[] { P(-over, cover + dst + dia / 2), P(ln + over, cover + dst + dia / 2) }, false, Layers.Bar, Math.Max(0.35, dia * k)));
        d.Add(new PLine(new[] { P(-over, h - cover - dst - diaTop / 2), P(ln + over, h - cover - dst - diaTop / 2) }, false, Layers.Bar, Math.Max(0.35, diaTop * k)));
        double yd = -stub;
        foreach (var z in zones)
        {
            if (z.B - z.A < 1) continue;
            d.Add(new Dim(P(z.A, yd), P(z.B, yd), -4, 1 / k, Layers.Dim));
            // stafa në kufi numërohet te zona e mesit
            bool first = z == zones[0], last = z == zones[^1];
            int n = pos.Count(p => p >= z.A + (last && !first ? 0.5 : -0.5) && p <= z.B - (first && !last ? 0.5 : -0.5));
            var c = new P2((z.A + z.B) / 2 * k, h * k + 1.2);
            d.T(c + new P2(0, 2.6), 1.9, $"{n} StØ{Num.F(dst)}/{Cm(z.S)}", Layers.Text, HA.Center, VA.Bottom, 0, true);
            d.T(c, 1.6, z.Name, Layers.Text, HA.Center);
        }
        d.Add(new Dim(P(0, yd), P(ln, yd), -11, 1 / k, Layers.Dim));
        d.Add(new Dim(P(-over, 0), P(-over, h), 4, 1 / k, Layers.Dim));
        return d.Normalized();
    }

    /// <summary>Shkalla standarde më e madhe që e fut madhësinë (mm) në hapësirën e dhënë (mm letre).</summary>
    public static double Pick(double real, double paper, params int[] scales)
    {
        foreach (var s in scales) if (real / s <= paper) return 1.0 / s;
        return 1.0 / scales[^1];
    }
    public static string Sc(double k) => $"1:{Math.Round(1 / k)}";
}
