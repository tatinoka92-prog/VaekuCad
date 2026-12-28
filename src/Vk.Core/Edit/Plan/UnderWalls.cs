using Vk.Core.Analysis;

namespace Vk.Core.Edit;

/// <summary>Një mur i gjetur te sfondi: boshti (dy pika, ose pikat e harkut), trashësia dhe dyert ku faqet ndërpriten.</summary>
public sealed record UnderWall(IReadOnlyList<P2> Axis, double T)
{
    public IReadOnlyList<(P2 At, double Width)> Doors { get; init; } = Array.Empty<(P2, double)>();
    public bool Arc => Axis.Count > 2;
    public P2 A => Axis[0];
    public P2 B => Axis[^1];
    public double Len { get { double s = 0; for (int i = 1; i < Axis.Count; i++) s += (Axis[i] - Axis[i - 1]).Len; return s; } }
    public double Dist(P2 q) { double d = double.MaxValue; for (int i = 1; i < Axis.Count; i++) d = Math.Min(d, Geo.DistToSeg(q, Axis[i - 1], Axis[i])); return d; }
    /// <summary>Muret takohen: skaji i njërit bie te tjetri, ose boshtet priten.</summary>
    public bool Meets(UnderWall o)
    {
        double tol = (T + o.T) / 2 + 60; if (o.Dist(A) <= tol || o.Dist(B) <= tol || Dist(o.A) <= tol || Dist(o.B) <= tol) return true;
        return !Arc && !o.Arc && Geo.Intersect(A, B, o.A, o.B, out _);
    }
    /// <summary>Kontura e murit; te muri i drejtë: faqja nga A te B, pastaj tjetra mbrapsht.</summary>
    public List<P2> Contour()
    {
        var l = new List<P2>(); var r = new List<P2>();
        for (int i = 0; i < Axis.Count; i++) { var n = (Axis[Math.Min(i + 1, Axis.Count - 1)] - Axis[Math.Max(i - 1, 0)]).Unit.Perp * (T / 2); l.Add(Axis[i] - n); r.Add(Axis[i] + n); }
        r.Reverse(); l.AddRange(r); return l;
    }
}

/// <summary>
/// Muret e planit të arkitektit: dy vija paralele të së njëjtës shtresë, 8 deri 65 cm larg, janë faqet e një muri. Ku muri tjetër e takon, faqja
/// ndërpritet dhe muri vazhdon; ku ndërpriten të dyja mes dy ballëve, është derë. Harqet me të njëjtën qendër bëhen mur me hark.
/// </summary>
public static class UnderWalls
{
    public const double Min = 80, Max = 650;
    /// <summary>Hapësira më e madhe që mbetet derë në të njëjtin mur; më shumë = dy mure.</summary>
    public const double DoorMax = 2000;
    const double Bridge = 700, DoorMin = 400;

    sealed class Face
    {
        public P2 O, U; public readonly List<(double A, double B)> L = new(); public readonly List<(double A, double B)> Used = new();
        public double S(P2 p) => (p - O).Dot(U);
        public P2 At(double s) => O + U * s;
        public bool Covers(double a, double b) => L.Any(x => x.A <= a && x.B >= b);
        public void Merge() { L.Sort(); for (int i = 1; i < L.Count;) if (L[i].A <= L[i - 1].B + 5) { L[i - 1] = (L[i - 1].A, Math.Max(L[i - 1].B, L[i].B)); L.RemoveAt(i); } else i++; }
        public double UsedOn(double a, double b) => Used.Sum(x => Math.Max(0, Math.Min(x.B, b) - Math.Max(x.A, a)));
    }
    sealed record Band(Face F, Face G, double S0, double S1, double T, double Off, List<(double S, double W)> Doors);

    /// <summary>Muret e shtresës <paramref name="layer"/>, në koordinatat e planit. <paramref name="stops"/> = pikat ku ka kolonë: muri nuk kalon nëpër të.</summary>
    public static List<UnderWall> Read(UnderDrawing d, PlanUnder u, int layer, bool doors = true, Func<P2, bool>? stops = null)
    {
        var segs = new List<(P2 A, P2 B)>(); var arcs = new List<List<P2>>();
        foreach (var p in d.Paths)
        {
            if (p.L != layer) continue; var l = UnderIndex.Line(p, u); if (l.Form == LineForm.Circle || Column(l)) continue;
            foreach (var (a, b, path) in l.Edges()) if (path is not null) arcs.Add(path); else if ((b - a).Len > 5) segs.Add((a, b));
        }
        var res = Straight(segs, doors, stops); res.AddRange(Curved(arcs)); return res;
    }

    /// <summary>Katërkëndësh i vogël: kolonë e vizatuar te shtresa e mureve.</summary>
    static bool Column(PlanLine l)
    {
        if (!l.Ring || l.P.Count != 4 || l.Bulge is not null) return false; double a = (l.P[1] - l.P[0]).Len, b = (l.P[2] - l.P[1]).Len; return Math.Max(a, b) <= 1200 && Math.Max(a, b) < 4 * Math.Min(a, b);
    }

    static List<UnderWall> Straight(List<(P2 A, P2 B)> segs, bool doors, Func<P2, bool>? stops)
    {
        var by = new List<Face>[180]; for (int i = 0; i < 180; i++) by[i] = new();
        foreach (var (a, b) in segs.OrderByDescending(s => (s.B - s.A).Len))
        {
            var v = (b - a).Unit; if (v.Y < 0 || v.Y == 0 && v.X < 0) v = v * -1; int k = (int)(Math.Atan2(v.Y, v.X) * 180 / Math.PI) % 180; Face? f = null;
            for (int j = 0; j < 3 && f is null; j++) f = by[(k + (j == 0 ? 0 : j == 1 ? 1 : 179)) % 180].FirstOrDefault(x => Math.Abs(x.U.Cross(v)) < 0.01 && Math.Abs((a - x.O).Dot(x.U.Perp)) <= 2.5 && Math.Abs((b - x.O).Dot(x.U.Perp)) <= 2.5);
            if (f is null) by[k].Add(f = new Face { O = a, U = v }); double s = f.S(a), t = f.S(b); f.L.Add((Math.Min(s, t), Math.Max(s, t)));
        }
        foreach (var l in by) foreach (var f in l) f.Merge();
        // ballët: vijat që mbyllin murin te dera ose te skaji i lirë
        const double cell = 500; var grid = new Dictionary<(int, int), List<(P2 A, P2 B)>>(); static (int, int) C(P2 p) => ((int)Math.Floor(p.X / cell), (int)Math.Floor(p.Y / cell));
        foreach (var s in segs) if ((s.B - s.A).Len is var len and <= 2 * Max) { int n = (int)(len / 200) + 1; foreach (var c in Enumerable.Range(0, n + 1).Select(i => C(s.A + (s.B - s.A) * ((double)i / n))).Distinct()) { if (!grid.TryGetValue(c, out var l)) grid[c] = l = new(); l.Add(s); } }
        bool Cap(P2 p, P2 dir) { var (x, y) = C(p); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (grid.TryGetValue((x + i, y + j), out var l) && l.Any(s => Math.Abs((s.B - s.A).Unit.Cross(dir)) > 0.5 && Geo.DistToSeg(p, s.A, s.B) <= 10)) return true; return false; }

        var all = new List<Band>(); var ext = Box.Empty; foreach (var (a, b) in segs) { ext.Add(a); ext.Add(b); } double near = Max + 400 + 0.035 * (ext.W + ext.H);
        for (int k = 0; k < 180; k++)
        {
            // vetëm vijat pranë njëra-tjetrës: të renditura sipas largësisë pingul me drejtimin
            if (by[k].Count == 0) continue; var n = new P2(1, 0).Rot((k + 0.5) * Math.PI / 180).Perp; var next = by[(k + 1) % 180];
            var l = by[k].Select(f => (F: f, O: f.O.Dot(n), Own: true)).Concat(next.Select(f => (F: f, O: f.O.Dot(n), Own: false))).OrderBy(x => x.O).ToList();
            for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count && l[j].O - l[i].O <= near; j++) if (l[i].Own) Pair(l[i].F, l[j].F); else if (l[j].Own) Pair(l[j].F, l[i].F);
        }
        void Pair(Face f, Face g)
        {
            if (Math.Abs(f.U.Cross(g.U)) > 0.006) return; var n = f.U.Perp; double off0 = (g.O - f.O).Dot(n); if (Math.Abs(off0) > Max + 400) return;
            double sg = f.S(g.O), dir = Math.Sign(f.U.Dot(g.U)); if (dir == 0) return; List<(double A, double B, double Off)>? raw = null;
            foreach (var x in f.L)
                foreach (var y in g.L)
                {
                    double a = sg + dir * y.A, b = sg + dir * y.B; if (a > b) (a, b) = (b, a); a = Math.Max(a, x.A); b = Math.Min(b, x.B); if (b - a < 30) continue;
                    double off = (g.At(dir * ((a + b) / 2 - sg)) - f.O).Dot(n); if (Math.Abs(off) is >= Min and <= Max) (raw ??= new()).Add((a, b, off));
                }
            if (raw is null) return; raw.Sort(); var cur = raw[0]; var gaps = new List<(double S, double W)>();
            for (int i = 1; i <= raw.Count; i++)
            {
                if (i < raw.Count)
                {
                    var y = raw[i]; double w = y.A - cur.B, mid = (y.A + cur.B) / 2; var h = n * (cur.Off / 2); bool same = Math.Abs(y.Off - cur.Off) < 5, blocked = stops?.Invoke(f.At(mid) + h) == true;
                    if (same && !blocked)
                    {
                        double ga = dir * (cur.B + 1 - sg), gb = dir * (y.A - 1 - sg); bool whole = f.Covers(cur.B + 1, y.A - 1) || g.Covers(Math.Min(ga, gb), Math.Max(ga, gb));
                        bool caps = !whole && Cap(f.At(cur.B) + h, f.U) && Cap(f.At(y.A) + h, f.U);
                        if (w <= Bridge && !caps) { cur.B = y.B; continue; }
                        if (doors && !whole && w <= DoorMax && w >= (caps ? DoorMin : Bridge)) { gaps.Add((mid, w)); cur.B = y.B; continue; }
                    }
                }
                double t = Math.Abs(cur.Off); if (cur.B - cur.A - gaps.Sum(x => x.W) > Math.Max(250, 1.2 * t)) all.Add(new Band(f, g, cur.A, cur.B, t, cur.Off, gaps)); gaps = new(); if (i < raw.Count) cur = raw[i];
            }
        }
        // muri i vërtetë është çifti më i ngushtë: hapësira mes dy mureve dhe suvaja jashtë tij nuk janë mure
        var ok = new List<Band>(); var there = new Dictionary<(int, int), HashSet<Band>>(); const double step = 1500;
        IEnumerable<(int, int)> Cells(Band b) { P2 a = b.F.At(b.S0) + b.F.U.Perp * (b.Off / 2), c = b.F.At(b.S1) + b.F.U.Perp * (b.Off / 2); int m = (int)((c - a).Len / 1000) + 1; return Enumerable.Range(0, m + 1).Select(i => a + (c - a) * ((double)i / m)).Select(p => ((int)Math.Floor(p.X / step), (int)Math.Floor(p.Y / step))).Distinct(); }
        IEnumerable<Band> Beside(Band b) => Cells(b).SelectMany(c => Enumerable.Range(0, 9).Select(i => (c.Item1 + i % 3 - 1, c.Item2 + i / 3 - 1))).Distinct().SelectMany(c => there.TryGetValue(c, out var l) ? l : Enumerable.Empty<Band>()).Distinct();
        foreach (var b in all.OrderBy(b => b.T).ThenByDescending(b => b.S1 - b.S0))
        {
            double len = b.S1 - b.S0, dir = Math.Sign(b.F.U.Dot(b.G.U)), g0 = b.G.S(b.F.At(b.S0)), g1 = b.G.S(b.F.At(b.S1)); (g0, g1) = (Math.Min(g0, g1), Math.Max(g0, g1));
            if (b.F.UsedOn(b.S0, b.S1) > 0.7 * len && b.G.UsedOn(g0, g1) > 0.7 * len) continue;
            double lo = Math.Min(0, b.Off) - 2, hi = Math.Max(0, b.Off) + 2; var n = b.F.U.Perp;
            if (Beside(b).Any(o => Math.Abs(o.F.U.Cross(b.F.U)) < 0.01 && Inside(o) > 0.3 * len)) continue;
            ok.Add(b); foreach (var c in Cells(b)) { if (!there.TryGetValue(c, out var l)) there[c] = l = new(ReferenceEqualityComparer.Instance); l.Add(b); } b.F.Used.Add((b.S0, b.S1)); b.G.Used.Add((g0, g1));
            double Inside(Band o)
            {
                P2 a = o.F.At(o.S0), c = o.F.At(o.S1); double y0 = (a - b.F.O).Dot(n), y1 = (a + o.F.U.Perp * o.Off - b.F.O).Dot(n); if (Math.Min(y0, y1) < lo || Math.Max(y0, y1) > hi) return 0;
                double s0 = b.F.S(a), s1 = b.F.S(c); return Math.Max(0, Math.Min(Math.Max(s0, s1), b.S1) - Math.Max(Math.Min(s0, s1), b.S0));
            }
        }
        return ok.Select(b => { var h = b.F.U.Perp * (b.Off / 2); return new UnderWall(new[] { b.F.At(b.S0) + h, b.F.At(b.S1) + h }, b.T) { Doors = b.Doors.Select(x => (b.F.At(x.S) + h, x.W)).ToList() }; }).ToList();
    }

    static List<UnderWall> Curved(List<List<P2>> arcs)
    {
        var l = new List<(P2 C, double R, double A0, double A1)>();
        foreach (var p in arcs)
        {
            if (CurveAxis.Through(p) is not { Center: { } c, R: { } r }) continue; double a = Math.Atan2(p[0].Y - c.Y, p[0].X - c.X), sweep = 0;
            for (int i = 1; i < p.Count; i++) { P2 x = p[i - 1] - c, y = p[i] - c; sweep += Math.Atan2(x.Cross(y), x.Dot(y)); }
            if (sweep < 0) (a, sweep) = (a + sweep, -sweep); a -= 2 * Math.PI * Math.Floor(a / (2 * Math.PI)); int k = l.FindIndex(x => (x.C - c).Len < 20 && Math.Abs(x.R - r) < 3 && Overlap(x.A0, x.A1, a, a + sweep, -20 / r) is not null);
            if (k < 0) l.Add((c, r, a, a + sweep)); else { var x = l[k]; double sh = Turn(x.A0, x.A1, a, a + sweep); l[k] = (x.C, x.R, Math.Min(x.A0, a + sh), Math.Max(x.A1, a + sweep + sh)); }
        }
        var res = new List<UnderWall>(); var kept = new List<(P2 C, double R0, double R1, double A0, double A1)>();
        foreach (var (x, y) in l.SelectMany((x, i) => l.Skip(i + 1).Select(y => x.R < y.R ? (x, y) : (y, x))).Where(z => z.Item2.R - z.Item1.R is >= Min and <= Max && (z.Item1.C - z.Item2.C).Len < 20).OrderBy(z => z.Item2.R - z.Item1.R))
        {
            if (Overlap(x.A0, x.A1, y.A0, y.A1, 0) is not { } o) continue; double t = y.R - x.R, r = (x.R + y.R) / 2; if ((o.B - o.A) * r < Math.Max(250, 1.2 * t)) continue;
            if (kept.Any(k => (k.C - x.C).Len < 20 && k.R0 > x.R - 2 && k.R1 < y.R + 2 && Overlap(k.A0, k.A1, o.A, o.B, 0) is { } c && c.B - c.A > 0.3 * (o.B - o.A))) continue;
            kept.Add((x.C, x.R, y.R, o.A, o.B)); int n = Math.Max(6, (int)Math.Ceiling((o.B - o.A) / (Math.PI / 36))); res.Add(new UnderWall(Enumerable.Range(0, n + 1).Select(i => x.C + new P2(r, 0).Rot(o.A + (o.B - o.A) * i / n)).ToList(), t));
        }
        return res;
        static double Turn(double a0, double a1, double b0, double b1) => new[] { 0, 2 * Math.PI, -2 * Math.PI }.MaxBy(s => Math.Min(a1, b1 + s) - Math.Max(a0, b0 + s));
        static (double A, double B)? Overlap(double a0, double a1, double b0, double b1, double min) { double s = Turn(a0, a1, b0, b1), a = Math.Max(a0, b0 + s), b = Math.Min(a1, b1 + s); return b - a > min ? (a, b) : null; }
    }

    /// <summary>Boshtet e mureve të zgjedhura shkojnë deri te boshti i murit që takojnë (qoshet L, bashkimet T), si te muret e vizatuara me dorë.</summary>
    public static List<UnderWall> Joints(IReadOnlyList<UnderWall> l)
    {
        return l.Select((w, i) => w.Arc ? w : w with { Axis = new[] { End(w, i, w.A, (w.A - w.B).Unit), End(w, i, w.B, (w.B - w.A).Unit) } }).ToList();
        P2 End(UnderWall w, int i, P2 e, P2 u)
        {
            double best = double.MaxValue, at = 0;
            for (int j = 0; j < l.Count; j++)
            {
                var o = l[j]; if (j == i || o.Arc) continue; var v = (o.B - o.A).Unit; double cr = u.Cross(v); if (Math.Abs(cr) < 0.17) continue; double tol = (w.T + o.T) / 2 / Math.Abs(cr) + 60, len = (o.B - o.A).Len;
                double s = (o.A - e).Cross(v) / cr, t = (o.A - e).Cross(u) / cr; if (Math.Abs(s) > tol || t < -tol || t > len + tol || Math.Abs(s) >= best) continue; best = Math.Abs(s); at = s;
            }
            return best < double.MaxValue ? e + u * at : e;
        }
    }
}
