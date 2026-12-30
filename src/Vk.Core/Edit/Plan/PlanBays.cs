using Vk.Core.Analysis;
using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>Një fushë e mbyllur nga trarët, muret dhe kolonat e një kati.</summary>
/// <param name="Clear">Kontura mes faqeve (kundër akrepave).</param>
/// <param name="Poly">Kontura e soletës: deri te boshti i traut që e ndan nga fusha tjetër, deri te faqja e jashtme e traut në skaj.</param>
/// <param name="Slab">Soleta që e mbulon tashmë; bosh = fushë pa soletë.</param>
/// <param name="Shaft">Pusi i ashensorit, shkalla që e zë të gjithën, pishina ose rampa: nuk mbushet vetë.</param>
/// <param name="Holes">Hapjet brenda fushës: pusi i ashensorit në mes të saj dhe shkalla që mbërrin në këtë kat.</param>
public sealed record PlanBay(List<P2> Clear, List<P2> Poly, string Slab, bool Shaft, List<List<P2>> Holes)
{
    /// <summary>Fushë mes kolonave pa trarë: soleta është një e vetme për gjithë pjesën, prandaj vendoset e gjitha me një klikim.</summary>
    public bool Flat { get; init; }
    /// <summary>Sipërfaqja pa hapjet, mm².</summary>
    public double Area => Math.Abs(Geo.Area(Poly)) - Holes.Sum(h => Math.Abs(Geo.Area(h)));
}

/// <summary>
/// Fushat e strukturës për soletën me një klikim. Trarët, muret dhe kolonat bashkohen në një sipërfaqe; vrimat e saj janë fushat. Punon
/// me çdo formë: këndet, harqet, trarët dytësorë, kolonat që dalin brenda fushës.
/// </summary>
public static class PlanBays
{
    /// <summary>Trarët që nuk arrijnë fiks te mbështetja (mm): çarja më e vogël se kaq mbyllet.</summary>
    const double Gap = 120;

    sealed record Part(PlanEl E, List<P2> Poly);

    static List<Part> Parts(PlanLevel lv)
    {
        var els = lv.Els.Where(e => e.Poly.Count >= 3 && (e.Cat is Cat.Wall or Cat.Column || e.Cat == Cat.Beam && !e.Below)).ToList(); var res = new List<Part>();
        foreach (var e in els)
        {
            var poly = e.Poly;
            if (e.Line && e.Poly.Count == 4 && (e.B - e.A).Len > 1)
            {
                // skaji që mbetet pak para mbështetjes zgjatet deri te ajo
                P2 u = (e.B - e.A).Unit, n = u.Perp; double w = poly.Max(q => Math.Abs((q - e.A).Dot(n))), t0 = poly.Min(q => (q - e.A).Dot(u)), t1 = poly.Max(q => (q - e.A).Dot(u));
                double More(P2 at) => els.Any(o => o.Id != e.Id && Geo.Inside(o.Poly, at)) ? 0 : els.Where(o => o.Id != e.Id).Select(o => Geo.DistToPoly(o.Poly, at)).DefaultIfEmpty(1e9).Min() is <= Gap and var d ? d + 5 : 0;
                t0 -= More(e.A + u * t0); t1 += More(e.A + u * t1); poly = new() { e.A + u * t0 - n * w, e.A + u * t1 - n * w, e.A + u * t1 + n * w, e.A + u * t0 + n * w };
            }
            res.Add(new(e, poly));
        }
        return res;
    }

    /// <summary>Hapësira më e madhe mes dy kolonave (mm) që mbyllet pa tra.</summary>
    const double MaxFlat = 12000;

    /// <summary>
    /// Kati pa trarë: kolona dhe fqinja e saj në drejtimin e akseve (kolonë, mur ose tra) mbyllen me një brez sa gjerësia e kolonave, i sillet fushës si
    /// një tra: soleta del deri te faqja e jashtme e kolonave. Vetëm në drejtimin ku kolona nuk ka asnjë tra a mur, në asnjërën anë: skaji i një kati me trarë dhe
    /// oborri mes dy krahëve nuk mbyllen.
    /// </summary>
    /// <param name="loose">Mbyll edhe hapësirën mes dy kolonave që nga ana tjetër kanë tra: vetëm për të gjetur ku mungon një tra.</param>
    static List<Part> Strips(VkProject p, List<Part> parts, bool loose = false)
    {
        var res = new List<Part>(); var seen = new HashSet<(string, string)>(); var cols = parts.Where(x => x.E.Cat == Cat.Column).ToList(); if (cols.Count < 3 && parts.Count < 4) return res; int no = 0;
        foreach (var c in cols)
        {
            var box = Geo.BoundsOf(c.Poly).Inflate(Gap); var line = parts.Where(x => x.E.Line && (x.E.B - x.E.A).Len > 1 && Geo.BoundsOf(x.Poly).Overlaps(box) && (x.Poly.Any(q => box.Contains(q)) || c.Poly.Any(q => Geo.Inside(x.Poly, q) || Geo.DistToPoly(x.Poly, q) < Gap))).ToList();
            var at = c.E.A; var axes = p.GridsAt(at).Where(g => (g.B - g.A).Len > 1 && Math.Abs((at - g.A).Dot((g.B - g.A).Unit.Perp)) < 600).Select(g => (g.B - g.A).Unit.Canon).ToList(); var dirs = new List<P2>();
            foreach (var u in axes.Count > 0 ? axes : new() { new P2(Math.Cos(c.E.E.Angle), Math.Sin(c.E.E.Angle)) }) foreach (var v in new[] { u, u.Perp.Canon }) if (dirs.All(d => Math.Abs(d.Cross(v)) > 0.05)) dirs.Add(v);
            foreach (var u in dirs)
            {
                var n = u.Perp; static (double A, double B) Span(List<P2> l, P2 o, P2 d) { var q = l.Select(x => (x - o).Dot(d)).ToList(); return (q.Min(), q.Max()); }
                var (n0, n1) = Span(c.Poly, at, n); var (u0, u1) = Span(c.Poly, at, u); double w = n1 - n0; if (w < 1) continue;
                // trau ose muri që niset nga kolona në këtë drejtim (edhe pjerrtas): vetëm ai tërthor nuk e mbyll fushën
                var along = line.Where(x => Math.Abs((x.E.B - x.E.A).Unit.Dot(u)) > 0.2).ToList(); if (along.Count > 0 && !loose) continue;
                foreach (int s in new[] { 1, -1 })
                {
                    if (along.Any(x => Span(x.Poly, at, u * s).B > (s > 0 ? u1 : -u0) + 2 * Gap)) continue;
                    P2 d = u * s; double own = s > 0 ? u1 : -u0; (Part X, double T, double N0, double N1)? best = null;
                    foreach (var x in parts)
                    {
                        // trau tërthor mbi vetë kolonën, edhe kur është më i gjerë se ajo (80x30), nuk është përballja
                        if (ReferenceEquals(x, c) || line.Contains(x)) continue; var (all0, all1) = Span(x.Poly, at, n); var (d0, d1) = Span(x.Poly, at, d); if (all1 < n0 || all0 > n1 || d1 < own || d0 > own + MaxFlat || best is not null && d0 > best.Value.T) continue; var near = Region2.And(new[] { Region2.Of(x.Poly) }, new[] { Region2.Of(new[] { at + n * n0 + d * own, at + n * n1 + d * own, at + n * n1 + d * (own + MaxFlat), at + n * n0 + d * (own + MaxFlat) }) }); if (near.Count == 0) continue;
                        var on = near.SelectMany(l => l).ToList(); var (a, b) = Span(on, at, n); if (b - a < 0.5 * Math.Min(w, all1 - all0)) continue; double t = on.Min(q => (q - at).Dot(d)); if (best is null || t < best.Value.T) best = (x, t, all0, all1);
                    }
                    if (best is not { } h || h.T - own < Gap) continue; var key = string.CompareOrdinal(c.E.Id, h.X.E.Id) < 0 ? (c.E.Id, h.X.E.Id) : (h.X.E.Id, c.E.Id); bool col = h.X.E.Cat == Cat.Column; if (col && !seen.Add(key)) continue;
                    double lo = col ? Math.Min(n0, h.N0) : n0, hi = col ? Math.Max(n1, h.N1) : n1, mid = (lo + hi) / 2, half = (hi - lo) / 2; P2 A = at + n * mid, B = A + d * (col ? (h.X.E.A - at).Dot(d) : h.T + 20);
                    var poly = new List<P2> { A - n * half, B - n * half, B + n * half, A + n * half }; if (Geo.Area(poly) < 0) poly.Reverse();
                    res.Add(new(new PlanEl { E = new Element { Id = $"~{++no}", Cat = Cat.Beam, B = hi - lo }, Poly = poly, A = A, B = B }, poly));
                }
            }
        }
        return res;
    }

    /// <summary>Të gjitha fushat e mbyllura të planit.</summary>
    /// <param name="flat">Edhe fushat mes kolonave pa trarë.</param>
    public static List<PlanBay> Of(VkProject p, PlanLevel lv, double z, bool flat = true)
    {
        var parts = Parts(lv); var res = new List<PlanBay>(); if (parts.Count < 3) return res;
        static List<List<P2>> Rings(List<Part> l) => Region2.Union(l.Select(x => Region2.Of(x.Poly))).Where(q => Geo.Area(q) < -1e5).Select(q => { q.Reverse(); return q; }).ToList();
        var rings = Rings(parts); int real = rings.Count; var wide = parts;
        // mbi themel (radier, koka, themele të veçuara) nuk ka soletë kati
        if (flat && !lv.Els.Any(e => e.Plate && !e.Below && (e.Cat == Cat.Foundation || PlanSheet.IsRaft(e.E))) && Strips(p, parts) is { Count: > 0 } strips)
        {
            wide = parts.Concat(strips).ToList(); var on = rings.Select(Region2.Of).ToList();
            rings.AddRange(Rings(wide).Where(l => real == 0 || Region2.Area(Region2.And(new[] { Region2.Of(l) }, on)) < 0.5 * Geo.Area(l)).ToList());
        }
        var slabs = lv.Els.Where(e => e.Cat == Cat.Slab && !JoistPanels.Is(e.E) && !e.Below && e.Poly.Count >= 3 && PlanSheet.KindOf(e.E) is not (SlabKind.Ramp or SlabKind.Pit or SlabKind.Pool or SlabKind.Raft)).ToList();
        // çfarë zë vendin në këtë kat: shkalla që mbërrin këtu; pishina, gropa dhe rampa nën të
        var stairs = StairPlan.Shafts(p, p.Of(Cat.Stair).Select(e => e.Id)).Where(x => Math.Abs(x.Z - z) <= 200).Select(x => x.Foot).ToList();
        var pits = p.Of(Cat.Slab).Where(e => e.Outline.Count >= 3 && PlanSheet.KindOf(e) is SlabKind.Ramp or SlabKind.Pit or SlabKind.Pool && e.Outline.Max(q => q.Z) >= z - 4500 && e.Outline.Min(q => q.Z) <= z + 100).Select(e => e.Outline.Select(q => q.XY).ToList()).ToList();
        double Part(List<P2> r, List<P2> o) => !Geo.BoundsOf(r).Overlaps(Geo.BoundsOf(o)) ? 0 : Region2.Area(Region2.And(new[] { Region2.Of(r) }, new[] { Region2.Of(o) })) / Geo.Area(r);
        var info = rings.Select((r, no) =>
        {
            double area = Geo.Area(r); var on = slabs.Select(s => (s.Id, A: Region2.Area(Region2.And(new[] { Region2.Of(r) }, new[] { Region2.Of(new[] { s.Poly }.Concat(s.Holes)) })))).Where(s => s.A > 0).OrderByDescending(s => s.A).ToList(); var edges = Edges(r, no < real ? parts : wide);
            // pusi: i vogël dhe i rrethuar pothuajse krejt nga mure
            double len = edges.Sum(e => (e.B - e.A).Len), wall = edges.Where(e => e.E is { Cat: Cat.Wall }).Sum(e => (e.B - e.A).Len);
            // vendi i shkallës nuk kërkon soletë: fusha që e ka soletën rreth hapjes së shkallës është e mbushur
            double open = Math.Min(0.6, stairs.Sum(f => Part(r, f))) * area;
            return (R: r, Flat: no >= real, Edges: edges, Slab: on.Sum(s => s.A) > (area - open) * 0.6 ? on[0].Id : "", Shaft: area < 12e6 && wall > 0.7 * len || stairs.Any(f => Part(r, f) > 0.6) || pits.Any(f => Part(r, f) > 0.6));
        }).ToList();
        foreach (var x in info) foreach (var e in x.Edges) e.Shared = Shared(e, info.Where(o => o.R != x.R).SelectMany(o => o.Edges));
        foreach (var x in info)
        {
            foreach (var e in x.Edges) e.S = Shift(e, info.Where(o => o.R != x.R).SelectMany(o => o.Edges), slabs);
            var poly = Outer(x.R, x.Edges);
            // një soletë që zë një pjesë të fushës (ose del mbi trarin e përbashkët) nuk mbulohet dy herë
            if (x.Slab.Length == 0 && slabs.Count > 0) poly = Free(poly, slabs) ?? poly;
            var holes = x.Shaft ? new() : info.Where(o => o.Shaft && o.R != x.R && Geo.Area(o.R) < Geo.Area(x.R) && Geo.Inside(x.R, Geo.Centroid(o.R))).Select(o => o.R)
                .Concat(stairs.Where(f => Part(x.R, f) > 0.01).SelectMany(f => Region2.And(new[] { Region2.Of(x.R) }, new[] { Region2.Of(f) })).Where(h => Geo.Area(h) > 1e5).Select(Clean)).ToList();
            res.Add(new(x.R, poly, x.Slab, x.Shaft, holes) { Flat = x.Flat });
        }
        return res;
    }

    /// <summary>
    /// Kur pika nuk bie në asnjë fushë: vendet mes dy kolonave ku mungon trau që do ta mbyllte. Bosh kur edhe me to fusha nuk mbyllet.
    /// </summary>
    public static List<(P2 A, P2 B)> Missing(VkProject p, PlanLevel lv, P2 q)
    {
        var parts = Parts(lv); if (parts.Count < 3) return new(); var all = Strips(p, parts, true); if (all.Count == 0) return new();
        var ring = Region2.Union(parts.Concat(all).Select(x => Region2.Of(x.Poly))).Where(r => Geo.Area(r) < -1e5).Select(r => { r.Reverse(); return r; }).Where(r => Geo.Inside(r, q)).OrderBy(r => Geo.Area(r)).FirstOrDefault(); if (ring is null) return new();
        var have = Strips(p, parts);
        return all.Where(x => !have.Any(h => ((h.E.A - x.E.A).Len < 50 && (h.E.B - x.E.B).Len < 50) || ((h.E.A - x.E.B).Len < 50 && (h.E.B - x.E.A).Len < 50)) && Geo.DistToPoly(ring, (x.E.A + x.E.B) * 0.5) < x.E.E.B / 2 + 5).Select(x => (x.E.A, x.E.B)).ToList();
    }

    /// <summary>Fusha ku bie pika; ajo më e vogla kur ka një brenda tjetrës.</summary>
    public static PlanBay? At(IEnumerable<PlanBay> l, P2 q) => l.Where(b => Geo.Inside(b.Clear, q)).OrderBy(b => Geo.Area(b.Clear)).FirstOrDefault();

    /// <summary>Gjithë kati si një soletë: fushat pa soletë bashkohen; puset dhe shkallët mbeten hapje. Konturat e jashtme, secila me hapjet e saj.</summary>
    public static List<(List<P2> Poly, List<List<P2>> Holes)> Whole(IEnumerable<PlanBay> l)
    {
        var bays = l.Where(b => b.Slab.Length == 0 && !b.Shaft).ToList(); if (bays.Count == 0) return new();
        // boshtet e trarëve që nuk takohen fiks te kolona lënë çarje të vogla brenda saj: nuk janë hapje
        var all = Region2.Union(bays.Select(b => Region2.Of(b.Poly))).Select(Clean).Where(r => r.Count >= 3).ToList();
        return all.Where(r => Geo.Area(r) > 5e5).Select(r => (r, all.Where(h => Geo.Area(h) < -5e5 && Geo.Inside(r, h[0])).Select(h => { var c = h.ToList(); c.Reverse(); return c; }).Concat(bays.Where(b => Geo.Inside(r, Geo.Centroid(b.Clear))).SelectMany(b => b.Holes)).ToList())).ToList();
    }

    static List<P2>? Free(List<P2> poly, List<PlanEl> slabs)
    {
        var on = slabs.Select(s => Region2.Of(new[] { s.Poly }.Concat(s.Holes))).ToList(); if (Region2.Area(Region2.And(new[] { Region2.Of(poly) }, on)) < 2e4) return null;
        return Region2.Minus(new[] { Region2.Of(poly) }, on).Select(Clean).Where(r => r.Count >= 3 && Geo.Area(r) > 1e5).OrderByDescending(r => Geo.Area(r)).FirstOrDefault();
    }

    /// <summary>Elementi që e ka këtë copë në faqen e tij; trari dhe muri para kolonës.</summary>
    static PlanEl? At(List<Part> parts, P2 a, P2 b)
    {
        P2 m = (a + b) / 2, u = (b - a).Unit; PlanEl? best = null; double score = 3;
        foreach (var x in parts)
            for (int i = 0; i < x.Poly.Count; i++)
            {
                P2 c = x.Poly[i], d = x.Poly[(i + 1) % x.Poly.Count]; if ((d - c).Len < 1 || Math.Abs((d - c).Unit.Cross(u)) > 0.01) continue; double off = Geo.DistToSeg(m, c, d) + (x.E.Line ? 0 : 1);
                if (off < score) { score = off; best = x.E; }
            }
        return best;
    }

    /// <summary>Një copë e konturit të fushës. <see cref="Along"/>: faqja e gjatë e një trau ose muri (jo fundi i tij, jo kolona).</summary>
    sealed class Edge
    {
        public P2 A, B; public PlanEl? E; public double S, Shared;
        public P2 U => (B - A).Unit; public P2 N => new(U.Y, -U.X); public double Len => (B - A).Len;
        public bool Along => E is { Line: true } && Math.Abs((E.B - E.A).Unit.Cross(U)) < 0.05;
    }

    static List<Edge> Edges(List<P2> ring, List<Part> parts)
    {
        var l = new List<Edge>(); for (int i = 0; i < ring.Count; i++) { P2 a = ring[i], b = ring[(i + 1) % ring.Count]; if ((b - a).Len > 0.5) l.Add(new() { A = a, B = b, E = At(parts, a, b) }); }
        return l;
    }

    static IEnumerable<(Edge E, double Over)> Across(Edge e, IEnumerable<Edge> others) => !e.Along ? Array.Empty<(Edge, double)>() : others.Where(o => o.Along && o.E!.Id == e.E!.Id && o.U.Dot(e.U) < -0.9).Select(o =>
    {
        double a = (o.A - e.A).Dot(e.U), b = (o.B - e.A).Dot(e.U); return (o, Math.Min(Math.Max(a, b), e.Len) - Math.Max(Math.Min(a, b), 0));
    }).Where(x => x.Item2 > 1);

    /// <summary>Sa e gjatësisë së kësaj faqeje ka fushë edhe përtej traut (0…1).</summary>
    static double Shared(Edge e, IEnumerable<Edge> others) => e.Len < 1 ? 0 : Math.Min(1, Across(e, others).Sum(x => x.Over) / e.Len);

    /// <summary>Faqet e fushës shtyhen jashtë: deri te boshti i traut kur përtej tij ka fushë tjetër, deri te faqja e jashtme kur nuk ka.</summary>
    static List<P2> Outer(List<P2> ring, List<Edge> l)
    {
        // trau ose muri që hyn në fushë (konsol, mur i shkurtër): soleta kalon mbi të
        var stub = l.Where(e => e.Along).GroupBy(e => e.E!).Where(g => g.Any(a => g.Any(b => a.U.Dot(b.U) < -0.99))).Select(g => g.Key).ToHashSet();
        var keep = l.Where(e => e.E is null || !stub.Contains(e.E)).ToList(); if (keep.Count(e => e.Along) < 3) keep = l.ToList();
        // faqet e kolonave dhe fundet e trarëve bien: vijat e trarëve takohen te kolona; mbeten kur kolona vetë e mbyll fushën
        for (int i = 0; i < keep.Count; i++)
        {
            if (keep[i].Along) continue; int n = keep.Count, k = 1; while (k < n && !keep[(i + k) % n].Along) k++; if (k >= n) break;
            int a = i; while (!keep[(a - 1 + n) % n].Along) a = (a - 1 + n) % n; int c = 1; while (!keep[(a + c) % n].Along) c++;
            var run = Enumerable.Range(0, c).Select(j => keep[(a + j) % n]).ToList(); Edge pre = keep[(a - 1 + n) % n], nxt = keep[(a + c) % n]; var box = Geo.BoundsOf(run.SelectMany(e => new[] { e.A, e.B })); double reach = Math.Max(box.W, box.H) + 700; bool drop;
            if (Math.Abs(pre.U.Cross(nxt.U)) > 0.05) drop = Meet(pre, nxt, false) is var q && (q - box.Center).Len < reach; else drop = pre.U.Dot(nxt.U) > 0 && Math.Abs((nxt.A + nxt.N * nxt.S - pre.A - pre.N * pre.S).Dot(pre.N)) < 600;
            if (drop) { foreach (var e in run) keep.Remove(e); i = -1; continue; }
            i = Math.Max(i, (a + c - 1) % n); if (a + c - 1 >= n) break;
        }
        if (keep.Count < 3) return ring;
        var res = new List<P2>();
        for (int i = 0; i < keep.Count; i++)
        {
            Edge a = keep[i], b = keep[(i + 1) % keep.Count]; double cr = a.U.Cross(b.U);
            if (Math.Abs(cr) > 0.05) { res.Add(Meet(a, b)); continue; }
            // pothuajse në një vijë: harku (e njëjta shtyrje) ndjek kulmin, shtyrja tjetër bën shkallë te vendi i takimit
            P2 v = (a.B + b.A) / 2, qa = a.A + a.N * a.S + a.U * (v - a.A).Dot(a.U), qb = b.A + b.N * b.S + b.U * (v - b.A).Dot(b.U); if ((qa - qb).Len < 5) res.Add((qa + qb) / 2); else { res.Add(qa); res.Add(qb); }
        }
        var poly = Clean(res); return poly.Count >= 3 && Geo.Area(poly) >= Geo.Area(ring) * 0.98 && !PlanEdit.SelfCuts(poly) ? poly : ring;
    }

    static double Shift(Edge e, IEnumerable<Edge> others, List<PlanEl> slabs)
    {
        if (e.E is null) return 0; double w = e.Along ? e.E.E.B : e.E.Poly.Max(q => (q - e.A).Dot(e.N)); int hit = 0;
        foreach (double t in new[] { 0.25, 0.5, 0.75 }) if (slabs.Any(s => Geo.Inside(s.Poly, e.A + (e.B - e.A) * t + e.N * (w + 150)))) hit++;
        if (!e.Along) return w; if (hit >= 2 || e.Shared >= 0.4) return w / 2;
        // fqinji i madh e merr trarin të gjithë kur kjo fushë zë vetëm një copë të tij; të dyja soletat puthiten te faqja
        return Across(e, others).Any(x => x.E.Shared < 0.4) && e.Shared > 0 ? 0 : w;
    }

    /// <summary>Ku takohen dy faqet, të shtyra jashtë ose (<paramref name="shifted"/> = false) ku janë: kolona L në qoshe nuk e largon takimin.</summary>
    static P2 Meet(Edge a, Edge b, bool shifted = true) { double k = shifted ? 1 : 0; P2 p = a.A + a.N * (a.S * k), q = b.A + b.N * (b.S * k); double t = (q - p).Cross(b.U) / a.U.Cross(b.U); return p + a.U * t; }

    /// <summary>Pa kulme të dyfishta dhe pa kulme në mes të një vije të drejtë.</summary>
    static List<P2> Clean(List<P2> l)
    {
        var r = new List<P2>(); foreach (var q in l) if (r.Count == 0 || (q - r[^1]).Len > 2) r.Add(new(Math.Round(q.X, 1), Math.Round(q.Y, 1))); while (r.Count > 1 && (r[^1] - r[0]).Len <= 2) r.RemoveAt(r.Count - 1);
        for (int i = 0; i < r.Count && r.Count > 3;) { P2 a = r[(i - 1 + r.Count) % r.Count], b = r[(i + 1) % r.Count]; if (Geo.DistToSeg(r[i], a, b) < 0.5) { r.RemoveAt(i); i = Math.Max(0, i - 1); } else i++; }
        return r;
    }
}
