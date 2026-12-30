using Vk.Core.Drawing;

namespace Vk.Core.Rules;

/// <summary>Kufiri ndërmjet dy zonave të rrjetës: vija mbi pllakë dhe a e ka vënë inxhinieri.</summary>
public sealed record SlabCut(PlanSheet.SlabEl Slab, List<P2> Pts, bool Hand);

/// <summary>Një zonë e pllakës: kontura (pa hapjet) dhe këndi i rrjetës (gradë, −45 … 45]; null = si e gjen programi nga faqja më e afërt.</summary>
public sealed record SlabZone(List<P2> Poly, double? Ang);

/// <summary>
/// Zonat e radierit dhe të soletës pa trarë mbi dy rrjeta aksesh (Urimi: "armimi ndjek këndin e elementeve"): shufrat janë paralele me
/// kolonat, muret dhe akset e zonës së vet. Vija e ndarjes propozohet aty ku ndan më mirë mbështetjet sipas këndit dhe kalon sa më larg
/// kolonave (jo mbi to, ku momenti është më i madh); inxhinieri e zhvendos, e thyen ose e heq.
/// </summary>
public static class SlabZones
{
    /// <summary>Pesha më e vogël e mbështetjeve (kolona = 1) që një kënd të bëjë zonë më vete.</summary>
    const double MinWeight = 3;
    const double Step = 250, Clear = 300;

    readonly record struct Sup(P2 C, double Half, double Ang, double W, bool Col);

    /// <summary>Zonat e pllakës (e para = më e madhja) dhe vijat ndërmjet tyre. <paramref name="hand"/>: vijat e inxhinierit; bosh = pa ndarje; null = automatik.</summary>
    public static (List<SlabZone> Zones, List<List<P2>> Cuts) Of(PlanSheet.SlabEl s, IEnumerable<PlanSheet.CutEl> supports, IEnumerable<Grid> grids, IReadOnlyList<List<P2>>? hand = null)
    {
        var outer = Geo.Clean(s.Outer); var cuts = new List<List<P2>>(); var ax = Axes(grids);
        var sups = Supports(s, supports, ax); var pieces = new List<List<P2>> { outer };
        if (hand is not null) foreach (var h in hand) pieces = pieces.SelectMany(q => Split(q, h, cuts)).ToList();
        else pieces = Auto(outer, sups, ax, cuts, 0);
        var one = pieces.Count == 1 && hand is null;
        var zones = pieces.OrderByDescending(q => Math.Round(Math.Abs(Geo.Area(q)) / 1e6)).ThenBy(q => Geo.Centroid(q).Y).ThenBy(q => Geo.Centroid(q).X)
                          .Select(q => new SlabZone(q, Families(In(sups, q)) is { Count: > 0 } f && (!one || f[0].W >= 0.6 * f.Sum(x => x.W) && f[0].W >= MinWeight) ? f[0].Ang : null)).ToList();
        return (zones, cuts);
    }

    /// <summary>Këndi në (−45, 45]: rrjeta ka dy drejtime pingul.</summary>
    public static double Quarter(double deg) { double a = deg % 90; if (a <= -45 + 1e-9) a += 90; else if (a > 45 + 1e-9) a -= 90; return Math.Abs(a) < 1e-9 ? 0 : a; }
    public static double Turn(double a, double b) { double d = Math.Abs(a - b) % 90; return Math.Min(d, 90 - d); }
    static double Deg(P2 u) => Quarter(Math.Atan2(u.Y, u.X) * 180 / Math.PI);
    public static P2 Dir(double deg) => new P2(1, 0).Rot(deg * Math.PI / 180);

    /// <summary>Akset e drejta: këndi i saktë dhe vija, për të kapur këndin e vërtetë dhe për ta matur ndarjen nga një aks.</summary>
    static List<(double Ang, P2 A, P2 U)> Axes(IEnumerable<Grid> grids) => grids.Where(g => g.C is null && (g.B - g.A).Len > 1000).Select(g => (Deg(g.B - g.A), g.A, (g.B - g.A).Unit)).ToList();

    static double Snap(double ang, List<(double Ang, P2 A, P2 U)> ax) => ax.Where(x => Turn(x.Ang, ang) < 1).OrderBy(x => Turn(x.Ang, ang)).Select(x => (double?)x.Ang).FirstOrDefault() ?? Math.Round(ang, 2);

    static List<Sup> Supports(PlanSheet.SlabEl s, IEnumerable<PlanSheet.CutEl> supports, List<(double Ang, P2 A, P2 U)> ax)
    {
        var res = new List<Sup>(); var round = new List<Sup>(); bool Solid(P2 q) => (Geo.Inside(s.Outer, q) || Geo.DistToPoly(s.Outer, q) < 50) && !s.Holes.Any(h => Geo.Inside(h, q));
        foreach (var c in supports)
        {
            var q = c.Poly;
            // kolona e rrumbullakët nuk ka kënd: merr atë të akseve ku qëndron
            if (c.Column && q.Count > 12 && Solid(c.C) && ax.Where(x => Math.Abs((c.C - x.A).Dot(x.U.Perp)) < 300).ToList() is { Count: > 0 } on && on.All(x => Turn(x.Ang, on[0].Ang) <= 3)) round.Add(new(c.C, q.Max(v => (v - c.C).Len), on[0].Ang, 1, true));
            if (q.Count is < 3 or > 12) continue;
            var (a, b) = Enumerable.Range(0, q.Count).Select(i => (A: q[i], B: q[(i + 1) % q.Count])).MaxBy(e => (e.B - e.A).Len); double len = (b - a).Len, ang = Snap(Deg(b - a), ax);
            if (c.Column) { if (Solid(c.C)) res.Add(new(c.C, q.Max(v => (v - c.C).Len), ang, 1, true)); continue; }
            // muri: pesha e shpërndarë në gjatësi, deri sa një kolonë
            if (len < 1000) continue; int n = Math.Max(1, (int)(len / 1000)); double w = Math.Min(1, len / 6000) / n; var off = c.C - (a + b) / 2;
            for (int i = 0; i < n; i++) { var p = a + (b - a) * ((i + 0.5) / n) + off; if (Solid(p)) res.Add(new(p, 0, ang, w, false)); }
        }
        // akset rrezore japin nga një kënd për çdo kolonë: ato nuk vendosin
        if (round.Count > 0 && round.All(x => Turn(x.Ang, round[0].Ang) <= 3)) res.AddRange(round);
        return res;
    }

    static List<Sup> In(List<Sup> sups, List<P2> poly) => sups.Where(x => Geo.Inside(poly, x.C)).ToList();

    /// <summary>Këndet e mbështetjeve sipas peshës (gradë nga −45 deri 45), i pari më i rëndi.</summary>
    static List<(double Ang, double W)> Families(List<Sup> sups)
    {
        var res = new List<(double Ang, double W)>(); var left = sups.GroupBy(x => x.Ang).Select(g => (Ang: g.Key, W: g.Sum(x => x.W))).OrderByDescending(x => x.W).ThenBy(x => x.Ang).ToList();
        while (left.Count > 0)
        {
            var top = left[0]; var mine = left.Where(x => Turn(x.Ang, top.Ang) <= 3).ToList(); res.Add((top.Ang, mine.Sum(x => x.W))); left.RemoveAll(x => Turn(x.Ang, top.Ang) <= 3);
        }
        return res.OrderByDescending(x => x.W).ToList();
    }

    static List<List<P2>> Auto(List<P2> poly, List<Sup> all, List<(double Ang, P2 A, P2 U)> ax, List<List<P2>> cuts, int depth)
    {
        var keep = new List<List<P2>> { poly }; var sups = In(all, poly); var fam = Families(sups);
        if (depth > 2 || fam.Count < 2 || fam[1].W < MinWeight || Best(poly, sups, fam, ax) is not { } line) return keep;
        // vija mund ta presë pllakën në disa vende: mbetet vetëm aty ku të dy anët kanë kënd të ndryshëm
        var chords = new List<List<P2>>(); var parts = Split(poly, line, chords); if (parts.Count < 2) return keep;
        double all2 = Math.Abs(Geo.Area(poly));
        foreach (var ch in chords)
        {
            var two = Split(poly, ch, new()); if (two.Count != 2) continue;
            var f = two.Select(q => Families(In(all, q))).ToList();
            if (f.Any(x => x.Count == 0 || x[0].W < MinWeight) || Turn(f[0][0].Ang, f[1][0].Ang) <= 3 || two.Any(q => Math.Abs(Geo.Area(q)) < Math.Max(40e6, 0.08 * all2))) continue;
            cuts.Add(ch); return two.SelectMany(q => Auto(q, all, ax, cuts, depth + 1)).ToList();
        }
        return keep;
    }

    /// <summary>Vija e drejtë, paralele me një nga dy këndet, që lë më pak mbështetje në anën e gabuar; mes të barabartave ajo më larg kolonave.</summary>
    static List<P2>? Best(List<P2> poly, List<Sup> sups, List<(double Ang, double W)> fam, List<(double Ang, P2 A, P2 U)> ax)
    {
        double total = sups.Sum(x => x.W), bad0 = total - fam[0].W; (double Bad, double Room, P2 U, double At)? best = null;
        foreach (double ang in new[] { fam[0].Ang, fam[1].Ang }) foreach (var u in new[] { Dir(ang), Dir(ang).Perp })
        {
            var n = u.Perp; double lo = poly.Min(q => q.Dot(n)), hi = poly.Max(q => q.Dot(n)); var at = sups.Select(x => (T: x.C.Dot(n), x)).ToList();
            for (double t = lo + 2000; t <= hi - 2000; t += Step)
            {
                double[] side(bool up) { double w = 0, a = 0, b = 0; foreach (var (q, x) in at) if (q > t == up) { w += x.W; if (Turn(x.Ang, fam[0].Ang) <= 3) a += x.W; else if (Turn(x.Ang, fam[1].Ang) <= 3) b += x.W; } return new[] { w, a, b }; }
                var l = side(false); var r = side(true); double bad = Math.Min(l[0] - l[1] + r[0] - r[2], l[0] - l[2] + r[0] - r[1]);
                double room = 2000; foreach (var (q, x) in at) if (x.Col) room = Math.Min(room, Math.Abs(q - t) - x.Half);
                if (room < Clear) bad += 0.5;
                if (best is { } b0 && (bad > b0.Bad + 0.25 || bad > b0.Bad - 0.25 && room <= b0.Room + 1)) continue;
                best = (bad, room, u, t);
            }
        }
        if (best is not { } h || h.Bad > 0.6 * bad0) return null;
        // largësia nga aksi paralel më i afërt në 10 cm
        double off = h.At; var pn = h.U.Perp; var near = ax.Where(x => Math.Abs(x.U.Dot(h.U)) > 0.99999).Select(x => x.A.Dot(pn)).OrderBy(x => Math.Abs(x - off)).Select(x => (double?)x).FirstOrDefault();
        if (near is { } g && Math.Abs(off - g) < 6000) off = g + Num.Round(off - g, 100);
        double m0 = poly.Min(q => q.Dot(h.U)) - 1000, m1 = poly.Max(q => q.Dot(h.U)) + 1000; return new() { pn * off + h.U * m0, pn * off + h.U * m1 };
    }

    /// <summary>
    /// Ndarja e konturës me një vijë: skajet e saj zgjaten deri te kontura, por pritet vetëm pjesa ku vija është vizatuar vërtet. Copat e
    /// vijës që presin shtohen te <paramref name="chords"/>.
    /// </summary>
    public static List<List<P2>> Split(List<P2> poly, IReadOnlyList<P2> line, List<List<P2>> chords)
    {
        var pts = line.Where((q, i) => i == 0 || (q - line[i - 1]).Len > 1).ToList(); if (pts.Count < 2) return new() { poly };
        const double Far = 1e6; double len = 0; for (int i = 1; i < pts.Count; i++) len += (pts[i] - pts[i - 1]).Len;
        var ext = pts.ToList(); ext[0] = pts[0] + (pts[0] - pts[1]).Unit * Far; ext[^1] = pts[^1] + (pts[^1] - pts[^2]).Unit * Far;
        return Pieces(poly, ext, Far, Far + len, chords);
    }

    static List<List<P2>> Pieces(List<P2> poly, List<P2> line, double s0, double s1, List<List<P2>> chords)
    {
        var hits = new List<(double S, P2 At, int Edge)>(); double run = 0;
        for (int i = 0; i + 1 < line.Count; i++)
        {
            for (int k = 0; k < poly.Count; k++) if (Geo.Intersect(line[i], line[i + 1], poly[k], poly[(k + 1) % poly.Count], out var x)) hits.Add((run + (x - line[i]).Len, x, k));
            run += (line[i + 1] - line[i]).Len;
        }
        hits = hits.OrderBy(h => h.S).ToList();
        for (int h = 0; h + 1 < hits.Count; h++)
        {
            var (a, b) = (hits[h], hits[h + 1]); if (b.S - a.S < 300 || Math.Min(b.S, s1) - Math.Max(a.S, s0) < Math.Min(100, (s1 - s0) / 2)) continue;
            var mid = At(line, (a.S + b.S) / 2); if (!Geo.Inside(poly, mid) || Geo.DistToPoly(poly, mid) < 10) continue;
            var chord = new List<P2> { a.At }; double s = 0; for (int i = 1; i + 1 < line.Count; i++) { s += (line[i] - line[i - 1]).Len; if (s > a.S + 1 && s < b.S - 1) chord.Add(line[i]); } chord.Add(b.At);
            var one = Walk(poly, b, a); one.AddRange(chord); var two = Walk(poly, a, b); two.AddRange(Enumerable.Reverse(chord));
            one = Tidy(one); two = Tidy(two); if (one.Count < 3 || two.Count < 3 || Math.Abs(Geo.Area(one)) < 1e5 || Math.Abs(Geo.Area(two)) < 1e5) continue;
            chords.Add(chord); return Pieces(one, line, s0, s1, chords).Concat(Pieces(two, line, s0, s1, chords)).ToList();
        }
        return new() { poly };
    }

    /// <summary>Kulmet e konturës nga prerja <paramref name="a"/> te <paramref name="b"/>, sipas radhës së konturës.</summary>
    static List<P2> Walk(List<P2> poly, (double S, P2 At, int Edge) a, (double S, P2 At, int Edge) b)
    {
        var res = new List<P2>(); int n = poly.Count; double ta = (a.At - poly[a.Edge]).Len, tb = (b.At - poly[b.Edge]).Len;
        int count = a.Edge == b.Edge && tb > ta ? 0 : (b.Edge - a.Edge + n) % n; if (a.Edge == b.Edge && tb <= ta) count = n;
        for (int k = 1; k <= count; k++) res.Add(poly[(a.Edge + k) % n]);
        return res;
    }

    static List<P2> Tidy(List<P2> q) { var res = new List<P2>(); foreach (var p in q) if (res.Count == 0 || (p - res[^1]).Len > 0.5) res.Add(p); while (res.Count > 1 && (res[0] - res[^1]).Len <= 0.5) res.RemoveAt(res.Count - 1); return res; }

    static P2 At(List<P2> line, double s) { for (int i = 0; i + 1 < line.Count; i++) { double l = (line[i + 1] - line[i]).Len; if (s <= l || i + 2 == line.Count) return line[i] + (line[i + 1] - line[i]) * (s / Math.Max(1e-9, l)); s -= l; } return line[^1]; }
}
