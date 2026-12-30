using Vk.Core.Analysis;

namespace Vk.Core.Edit;

/// <summary>Nga cila vijë vizatohet trau ose muri: vija që klikohet është mesi, faqja e jashtme ose faqja e brendshme (Urimi).</summary>
public enum LineLoc { Mid, Outer, Inner }

/// <summary>
/// Trau dhe muri me një vijë: vendi i boshtit sipas faqes së zgjedhur, ndarja e traut te kolonat dhe muret që e presin ("nga kolona e parë
/// deri te e fundit") dhe lidhja e skajeve te vendi i duhur (qendra e kolonës, boshti i murit ose traut tjetër). Gjatësitë në mm.
/// </summary>
public static class LineDraw
{
    /// <summary>Pjesa më e shkurtër që bëhet element.</summary>
    const double Min = 300;
    /// <summary>Mbështetjet më afër se kaq janë një (kolona ngjitur me murin).</summary>
    const double Touch = 100;

    /// <summary>
    /// Boshti i elementit për vijën e klikuar a→b: <paramref name="center"/> = mesi i objektit, që ndan faqen e brendshme nga e jashtmja;
    /// pa të, brenda = majtas drejtimit. <paramref name="off"/>: largësia e vijës nga faqja (ose nga mesi), drejt pjesës së brendshme.
    /// </summary>
    public static P2 Shift(P2 a, P2 b, double w, LineLoc loc, double off, P2? center)
    {
        if ((b - a).Len < 1) return default;
        var n = (b - a).Unit.Perp;
        if (center is { } c && (c - (a + b) / 2).Dot(n) is var s && s < -50) n = n * -1;
        return n * (loc switch { LineLoc.Outer => w / 2 + off, LineLoc.Inner => -w / 2 - off, _ => off });
    }

    /// <summary>Mesi i objektit në një plan: soletat sipas sipërfaqes, përndryshe kolonat dhe muret.</summary>
    public static P2? Center(PlanLevel lv)
    {
        double sum = 0; var c = new P2(0, 0);
        foreach (var e in lv.Els.Where(e => e.Plate)) { double a = Math.Abs(Geo.Area(e.Poly)); sum += a; c += Geo.Centroid(e.Poly) * a; }
        if (sum > 1e6) return c / sum;
        var v = lv.Els.Where(e => e.Cat is Cat.Column or Cat.Wall).Select(e => e.C).ToList();
        return v.Count > 2 ? Geo.BoundsOf(v).Center : null;
    }

    /// <summary>Një mbështetje përgjatë vijës: zë Lo…Hi; trau para saj mbaron te End, ai pas saj nis te Start.</summary>
    sealed record Stop(double Lo, double Hi, double End, double Start, Element El, bool Along);

    /// <summary>
    /// Pjesët e një trari a→b me gjerësi <paramref name="w"/> dhe majë <paramref name="z"/>: ndahet në qendrën e çdo kolone dhe në boshtin e çdo
    /// muri nën të; muri që shkon përgjatë vijës e zëvendëson traun. Skaji që bie në një kolonë shkon te qendra e saj.
    /// <paramref name="at"/>: elementet që e ndajnë, me radhë.
    /// </summary>
    public static List<(P2 A, P2 B)> Parts(VkProject p, P2 a, P2 b, double w, double h, double z, List<Element>? at = null)
    {
        var res = new List<(P2, P2)>(); double len = (b - a).Len; if (len < 1) return res;
        var u = (b - a) / len; var n = u.Perp; var stops = new List<Stop>();
        foreach (var c in p.Of(Cat.Column).Where(c => c.Role.Length == 0 && Beams.Holds(c, z, z - h)))
            if (Band(Beams.ColumnFootprint(c)) is { } r) { double s = (c.P2.XY - a).Dot(u); stops.Add(new Stop(r.Lo, r.Hi, s, s, c, false)); }
        foreach (var m in p.Of(Cat.Wall).Where(m => m.Role.Length == 0 && Beams.WallTop(p, m) >= z - 150 && m.P1.Z <= z - 150))
        {
            var pts = CurveAxis.Of(m) is { } ax ? ax.Pts : new[] { m.P1.XY, m.P2.XY };
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                var d = pts[i + 1] - pts[i]; double wl = d.Len; if (wl < 1) continue; d = d / wl; double cr = u.Cross(d);
                if (Math.Abs(cr) > 0.17)
                {
                    double s = (pts[i] - a).Cross(d) / cr, t = (pts[i] - a).Cross(u) / cr, hw = Math.Min(500, m.B / 2 / Math.Abs(cr));
                    double ext = pts.Count == 2 ? w / 2 : 0;
                    if (t >= -ext && t <= wl + ext) stops.Add(new Stop(s - hw, s + hw, s, s, m, false));
                }
                else if (Math.Abs((pts[i] - a).Dot(n) + (pts[i + 1] - a).Dot(n)) / 2 < (m.B + w) / 2 - Math.Min(m.B, w) / 2 + 1)
                {
                    double t0 = (pts[i] - a).Dot(u), t1 = (pts[i + 1] - a).Dot(u); if (t0 > t1) (t0, t1) = (t1, t0);
                    stops.Add(new Stop(t0, t1, t0, t1, m, true));
                }
            }
        }
        // mbështetjet që preken bëhen një; te kolona trau shkon deri në qendër, te muri përgjatë vijës deri te balli i tij
        var one = new List<Stop>();
        foreach (var s in stops.Where(s => s.Hi > -50 && s.Lo < len + 50).OrderBy(s => s.Lo))
        {
            if (one.Count == 0 || s.Lo - one[^1].Hi > Touch) { one.Add(s); continue; }
            var o = one[^1]; double lo = Math.Min(o.Lo, s.Lo), hi = Math.Max(o.Hi, s.Hi);
            if (o.Along || s.Along) one[^1] = new Stop(lo, hi, Math.Min(o.End, s.End), Math.Max(o.Start, s.Start), (o.Along ? o : s).El, true);
            else { var k = o.El.Cat == Cat.Column || s.El.Cat != Cat.Column ? o : s; one[^1] = k with { Lo = lo, Hi = hi }; }
        }
        double from = 0; bool open = true;       // open: pjesa nis pa mbështetje (konsol)
        double clear = 0;
        foreach (var s in one)
        {
            if (s.Lo - clear > (open ? Min : Touch) && s.End - from > Min) res.Add((a + u * from, a + u * s.End));
            if (s.Lo > 50 && s.Hi < len - 50 || s.Along) at?.Add(s.El);
            from = s.Start; clear = s.Hi; open = false;
        }
        if (len - clear > (open ? 1 : Min) && len - from > Math.Min(Min, len - 1)) res.Add((a + u * from, b));
        return res;

        // brezi i mbështetjes nën gjerësinë e traut
        (double Lo, double Hi)? Band(List<P2> poly)
        {
            double far = len + 1e5; var win = new List<P2> { new(-far, -w / 2), new(far, -w / 2), new(far, w / 2), new(-far, w / 2) };
            var c = Rules.Footings.ClipPoly(poly.Select(q => new P2((q - a).Dot(u), (q - a).Dot(n))).ToList(), win);
            if (c.Count < 3) return null;
            double v0 = c.Min(q => q.Y), v1 = c.Max(q => q.Y); if (v1 - v0 < 30) return null;
            return (c.Min(q => q.X), c.Max(q => q.X));
        }
    }

    /// <summary>A ka tashmë një tra në këtë vend (i njëjti bosht, e njëjta kuotë, mbi 80 % e gjatësisë).</summary>
    public static bool Taken(VkProject p, P2 a, P2 b, double w, double z)
    {
        double len = (b - a).Len; if (len < 1) return false; var u = (b - a) / len; double sum = 0;
        foreach (var e in p.Of(Cat.Beam).Where(e => Math.Abs(Math.Max(e.P1.Z, e.P2.Z) - z) < 100 && Math.Abs((e.P2.XY - e.P1.XY).Unit.Cross(u)) < 0.05))
        {
            if (Math.Abs(((e.P1.XY + e.P2.XY) / 2 - a).Dot(u.Perp)) > Math.Max(e.B, w) / 2) continue;
            double t0 = (e.P1.XY - a).Dot(u), t1 = (e.P2.XY - a).Dot(u); if (t0 > t1) (t0, t1) = (t1, t0);
            sum += Math.Max(0, Math.Min(len, t1) - Math.Max(0, t0));
        }
        return sum > 0.8 * len;
    }

    /// <summary>
    /// Pusi që mbyll muri i ri a→b bashkë me muret e tjera të katit (3–8 mure me skajet te njëra-tjetra): kontura e brendshme e pastër,
    /// ose null kur nuk mbyllet ose kur është më i madh se një kafaz (<paramref name="max"/>, p.sh. perimetri i bazamentit).
    /// </summary>
    public static List<P2>? Shaft(IEnumerable<Element> walls, P2 a, P2 b, double t, double max = 5500)
    {
        var segs = walls.Where(e => Analysis.CurveAxis.Of(e) is null && e.PlanLength <= max + 600).Select(e => (A: e.P1.XY, B: e.P2.XY, T: e.B)).ToList();
        // rruga më e shkurtër nga b te a nëpër skajet e mureve
        var from = new Dictionary<(int S, bool End), (int S, bool End)?>(); var q = new Queue<(int S, bool End)>(); const double tol = 80; (int S, bool End)? last = null;
        for (int i = 0; i < segs.Count; i++) foreach (var end in new[] { true, false }) if (((end ? segs[i].A : segs[i].B) - b).Len < tol && from.TryAdd((i, end), null)) q.Enqueue((i, end));
        while (q.Count > 0 && last is null)
        {
            var n = q.Dequeue(); var at = n.End ? segs[n.S].B : segs[n.S].A; if ((at - a).Len < tol) { last = n; break; }
            for (int i = 0; i < segs.Count; i++) if (i != n.S) foreach (var end in new[] { true, false }) if (((end ? segs[i].A : segs[i].B) - at).Len < tol && from.TryAdd((i, end), n)) q.Enqueue((i, end));
        }
        if (last is null) return null;
        var ring = new List<(P2 A, P2 B, double T)>(); for (var n = last; n is { } k; n = from[k]) { var s = segs[k.S]; ring.Insert(0, k.End ? (s.A, s.B, s.T) : (s.B, s.A, s.T)); }
        ring.Insert(0, (a, b, t)); if (ring.Count is < 3 or > 8) return null;
        if (Geo.Area(ring.Select(r => r.A).ToList()) < 0) { ring.Reverse(); ring = ring.Select(r => (r.B, r.A, r.T)).ToList(); }
        // brinjët zhvendosen brenda me gjysmën e trashësisë; kontura kundër orës e ka brendësinë majtas
        var inner = new List<P2>();
        for (int i = 0; i < ring.Count; i++)
        {
            var (p, n) = (ring[(i + ring.Count - 1) % ring.Count], ring[i]); var (u, v) = ((p.B - p.A).Unit, (n.B - n.A).Unit); var (p0, n0) = (p.A + u.Perp * (p.T / 2), n.A + v.Perp * (n.T / 2));
            double cr = u.Cross(v); inner.Add(Math.Abs(cr) < 0.05 ? n0 : p0 + u * ((n0 - p0).Cross(v) / cr));
        }
        var bb = Geo.BoundsOf(inner); return Geo.Area(inner) < 0.5e6 || Math.Min(bb.W, bb.H) < 600 || Math.Max(bb.W, bb.H) > max ? null : inner;
    }

    /// <summary>A mbulohet ky mur krejt nga një mur që është tashmë aty, në këtë kat (p.sh. muri lart mbi murin e bazamentit).</summary>
    public static bool Walled(VkProject p, P2 a, P2 b, double z0, double z1) => (b - a).Len >= 1 && Unwalled(p, a, b, z0, z1).Count == 0;

    /// <summary>
    /// Pjesët e vijës ku nuk ka mur në këtë kat, të paktën 30 cm: muri i ri që bie mbi një mur në të njëjtën vijë vihet vetëm ku ai mungon, se dy
    /// mure në të njëjtin vend do të numëroheshin dy herë. Vija e lirë kthehet siç është.
    /// </summary>
    public static List<(P2 A, P2 B)> Unwalled(VkProject p, P2 a, P2 b, double z0, double z1)
    {
        double len = (b - a).Len; if (len < 1) return new() { (a, b) }; var u = (b - a) / len; var got = new List<(double A, double B)>();
        foreach (var e in p.Of(Cat.Wall).Where(e => Analysis.CurveAxis.Of(e) is null && Math.Abs((e.P2.XY - e.P1.XY).Unit.Cross(u)) < 0.02))
        {
            if (Math.Min(Beams.WallTop(p, e), z1) - Math.Max(e.P1.Z, z0) < 0.8 * (z1 - z0) || Math.Abs((e.P1.XY - a).Dot(u.Perp)) > e.B / 2 + 5) continue;
            double t0 = (e.P1.XY - a).Dot(u), t1 = (e.P2.XY - a).Dot(u); got.Add((Math.Min(t0, t1), Math.Max(t0, t1)));
        }
        // muri që e prek vijën vetëm te skaji (vazhdimi i tij) nuk e pret
        got.RemoveAll(q => Math.Min(q.B, len) - Math.Max(q.A, 0) < 300); if (got.Count == 0) return new() { (a, b) };
        var res = new List<(P2, P2)>(); double at = 0;
        foreach (var (x, y) in got.OrderBy(q => q.A).Append((len, len))) { if (x - at >= 300) res.Add((at < 1 ? a : a + u * at, x > len - 1 ? b : a + u * x)); at = Math.Max(at, y); }
        return res;
    }

    /// <summary>
    /// Lidhja e skajeve: skaji i ri që bie te një mur (ose tra) tjetër shkon te boshti i tij; kur edhe tjetri mbaron aty (qoshe), skaji i
    /// tij vjen te e njëjta pikë, që qoshja të mbyllet. Kthen boshtin e ri dhe skajet që zhvendosen: elementi, skaji (1/2), zhvendosja.
    /// </summary>
    public static (P2 A, P2 B, List<(Element E, int End, P2 V)> Others) Joined(IEnumerable<Element> others, P2 a, P2 b, double w)
    {
        var moved = new List<(Element, int, P2)>(); double len = (b - a).Len; if (len < 1) return (a, b, moved);
        var u = (b - a) / len; double s0 = 0, s1 = len, d0 = double.MaxValue, d1 = double.MaxValue;
        foreach (var e in others.Where(e => e.Path is null))
        {
            var ea = e.P1.XY; double el = (e.P2.XY - ea).Len; if (el < 1) continue; var v = (e.P2.XY - ea) / el; double cr = u.Cross(v);
            if (Math.Abs(cr) < 0.17) continue;
            double s = (ea - a).Cross(v) / cr, t = (ea - a).Cross(u) / cr, tol = (w + e.B) / 2 / Math.Abs(cr) + 60;
            if (s < -tol || s > len + tol || t < -tol || t > el + tol) continue;
            if (Math.Abs(s) <= tol && Math.Abs(s) < d0) { d0 = Math.Abs(s); s0 = s; }
            else if (Math.Abs(s - len) <= tol && Math.Abs(s - len) < d1) { d1 = Math.Abs(s - len); s1 = s; }
            if (Math.Abs(t) <= tol && Math.Abs(t) > 1) moved.Add((e, 1, v * t));
            else if (Math.Abs(t - el) <= tol && Math.Abs(t - el) > 1) moved.Add((e, 2, v * (t - el)));
        }
        return (a + u * s0, a + u * s1, moved);
    }

    /// <summary>Skaji që bie brenda një kolone shkon te qendra e saj, përgjatë vijës: lidhja është në kolonë edhe kur vija kalon nga cepi.</summary>
    public static P2 ToColumn(PlanLevel lv, P2 q, P2 u, double w)
    {
        foreach (var c in lv.Els.Where(e => e.Cat == Cat.Column))
            if (Geo.Inside(c.Poly, q) || Geo.DistToPoly(c.Poly, q) < w / 2 && Math.Abs((c.A - q).Dot(u)) < 600 && Geo.DistToPoly(c.Poly, q + u * (c.A - q).Dot(u)) < 1) return q + u * (c.A - q).Dot(u);
        return q;
    }
}
