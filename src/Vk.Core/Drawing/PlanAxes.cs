using System.Text;
using System.Text.RegularExpressions;
using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Akset e planit kur objekti ka më shumë se një rrjetë (p.sh. një krah drejt dhe një krah i kthyer): çdo rrjetë merr zinxhirët e
/// vet, paralelë me drejtimin që maten, jashtë konturit; boshtet mbarojnë jashtë zinxhirëve me rreth, ose brenda objektit pa rreth
/// kur përtej tyre fillon rrjeta tjetër. Pozicionet llogariten nga të gjitha katet bashkë, që aksi të bjerë njësoj në çdo plan.
/// </summary>
public static class PlanAxes
{
    /// <summary>Rrjeta: U dhe V drejtimet e saj; Across = akset sipas V (maten sipas U), Along = akset sipas U (maten sipas V).</summary>
    public sealed record Family(P2 U, P2 V, List<(Grid G, double At)> Across, List<(Grid G, double At)> Along)
    {
        public bool Ortho => Math.Abs(U.Y) < 1e-3;
        public bool Has(Grid g) => Across.Any(x => x.G == g) || Along.Any(x => x.G == g);
        /// <summary>A ka poligoni (kolonë, mur) të njëjtin drejtim me rrjetën; rrethi i shkon çdo rrjete.</summary>
        public bool Fits(IReadOnlyList<P2> poly)
        {
            if (poly.Count >= 9) return true;
            var e = Enumerable.Range(0, poly.Count).Select(i => poly[(i + 1) % poly.Count] - poly[i]).MaxBy(v => v.Len);
            return e.Len < 1 || Fits(e.Unit);
        }
        public bool Fits(P2 u) => Math.Min(Math.Abs(u.Cross(U)), Math.Abs(u.Dot(U))) < 0.035;   // 2°
    }

    /// <summary>
    /// Ana me zinxhir: akset që kuotohen (Axes, të renditura), drejtimi i matjes M, normalja nga jashtë N, buza e konturit në atë
    /// anë (Edge, mm sipas N) dhe aksi i jashtëm i rrjetës (Outer, mm sipas N) që u jep faqet zinxhirit të parë.
    /// </summary>
    public sealed record Side(Family F, P2 M, P2 N, List<(Grid G, double At)> Axes, double Edge, double Outer);

    /// <summary>Vija e një aksi në plan (mm) dhe skajet që marrin rreth.</summary>
    public sealed record Line(Grid G, P2 A, P2 B, bool AtA, bool AtB);

    /// <summary>Skaji i një aksi sipas N të rrjetës (S = ±1): elementi i fundit, konturi më i largët dhe a del jashtë objektit.</summary>
    public sealed record End(Grid G, int S, double Last, double Far, bool Free);

    public sealed record Layout(List<Family> Families, List<End> Ends, List<Side> Sides, List<Line> Lines)
    {
        public Line? Of(Grid g) => Lines.FirstOrDefault(x => x.G == g);
        public bool Has(Grid g) => Families.Any(f => f.Has(g));
    }

    /// <summary>Rrjetat e projektit: të paktën 3 akse të drejta, pingule ndërmjet tyre, nga të cilat dy paralele.</summary>
    public static List<Family> Families(IEnumerable<Grid> grids)
    {
        var res = new List<Family>();
        var gs = grids.Where(g => g.C is null && (g.B - g.A).Len > 1).Select(g =>
        {
            var u = (g.B - g.A).Unit;
            // drejtimi i rrjetës: këndi i sjellë në (−45°, 45°]
            double a = Math.Atan2(u.Y, u.X) * 180 / Math.PI; a -= 90 * Math.Round(a / 90); if (a <= -45 + 1e-6) a += 90;
            return (G: g, Ang: a);
        }).ToList();
        foreach (var g in gs)
        {
            if (res.Any(f => f.Has(g.G))) continue;
            var same = gs.Where(x => { double q = Math.Abs(x.Ang - g.Ang); return Math.Min(q, 90 - q) < 0.3; }).ToList();
            double ang = Math.Abs(g.Ang) < 0.3 ? 0 : g.Ang * Math.PI / 180;
            var u = new P2(Math.Cos(ang), Math.Sin(ang)); var v = u.Perp;
            var across = new List<(Grid G, double At)>(); var along = new List<(Grid G, double At)>();
            foreach (var x in same)
            {
                var t = x.G.B - x.G.A; var m = (x.G.A + x.G.B) * 0.5;
                if (Math.Abs(t.Dot(v)) > Math.Abs(t.Dot(u))) across.Add((x.G, m.Dot(u))); else along.Add((x.G, m.Dot(v)));
            }
            across = across.OrderBy(x => x.At).ToList(); along = along.OrderBy(x => x.At).ToList();
            if (across.Count + along.Count < 3 || across.Count == 0 || along.Count == 0) continue;
            if (Math.Max(across[^1].At - across[0].At, along[^1].At - along[0].At) < 1000) continue;
            res.Add(new Family(u, v, across, along));
        }
        return res;
    }

    /// <summary>A u duhet planit kjo mënyrë: ka një rrjetë të pjerrët (me rrjetë vetëm drejt mbetet mënyra e zakonshme).</summary>
    public static bool Needed(IReadOnlyList<Family> fam) => fam.Any(f => !f.Ortho);

    const double Near = 7500,       // përtej elementit të fundit, konturi afër: aksi del jashtë me rreth
                 Cantilever = 3500, // soleta që del konsolë përtej aksit të fundit futet te zinxhiri
                 Over = 1000;       // aksi që mbaron brenda del kaq përtej elementit të fundit

    /// <summary>Brezi i zinxhirëve jashtë konturit (mm letre): vija ndihmëse, tre rreshtat, vendi i rrethit.</summary>
    internal const double Row = 6, Ring = 16;

    /// <summary>Skajet e zinxhirit sipas M: aksi i parë/i fundit, elementet mbi aksin e jashtëm dhe konsola e soletës.</summary>
    internal static (double Lo, double Hi) Range(Side s, IReadOnlyList<PlanSheet.Floor> fls) => Range(s.F, s.M, s.N, s.Axes, s.Outer, fls);

    static (double Lo, double Hi) Range(Family f, P2 m, P2 n, List<(Grid G, double At)> axes, double outer, IReadOnlyList<PlanSheet.Floor> fls)
    {
        double lo = axes[0].At, hi = axes[^1].At;
        foreach (var q in OnOuter(f, m, n, axes, outer, fls)) { lo = Math.Min(lo, q.A); hi = Math.Max(hi, q.B); }
        double l0 = lo, h0 = hi;
        foreach (var s in fls.SelectMany(x => x.Slabs))
        {
            var hits = PlanSheet.RayAll(s.Outer, n * outer + m * ((l0 + h0) / 2), m).Concat(PlanSheet.RayAll(s.Outer, n * outer + m * ((l0 + h0) / 2), m * -1));
            foreach (var q in hits) { double a = q.Dot(m); if (a > h0 && a < h0 + Cantilever) hi = Math.Max(hi, a); if (a < l0 && a > l0 - Cantilever) lo = Math.Min(lo, a); }
        }
        return (lo, hi);
    }

    /// <summary>Emri i anës në shënimet me dorë: "A–F' lart".</summary>
    internal static string NameOf(Side s) => $"{s.Axes[0].G.Name}–{s.Axes[^1].G.Name} " + (Math.Abs(s.N.Y) >= Math.Abs(s.N.X) ? s.N.Y > 0 ? "lart" : "poshtë" : s.N.X < 0 ? "majtas" : "djathtas");

    /// <summary>Faqet (sipas M) e kolonave dhe mureve të rrjetës mbi aksin e jashtëm të anës.</summary>
    internal static List<(double A, double B)> Faces(Side s, IReadOnlyList<PlanSheet.Floor> fls) => OnOuter(s.F, s.M, s.N, s.Axes, s.Outer, fls);

    static List<(double A, double B)> OnOuter(Family f, P2 m, P2 n, List<(Grid G, double At)> axes, double outer, IReadOnlyList<PlanSheet.Floor> fls)
    {
        var res = new List<(double, double)>();
        foreach (var c in fls.SelectMany(x => x.Cuts))
        {
            if (!f.Fits(c.Poly)) continue;
            double n0 = c.Poly.Min(q => q.Dot(n)), n1 = c.Poly.Max(q => q.Dot(n));
            if (n0 - 800 > outer || n1 + 800 < outer) continue;
            double a = c.Poly.Min(q => q.Dot(m)), b = c.Poly.Max(q => q.Dot(m));
            if (b < axes[0].At - 15000 || a > axes[^1].At + 15000) continue;
            res.Add((a, b));
        }
        return res;
    }

    static readonly Func<Family, IEnumerable<(List<(Grid G, double At)> Axes, P2 M, P2 N, List<(Grid G, double At)> Cross)>> Dirs =
        f => new[] { (f.Across, f.U, f.V, f.Along), (f.Along, f.V, f.U, f.Across) };

    /// <summary>Shtrirja e rrjetës: kontura që përfshin kryqëzimet e akseve (pa kryqëzime: skajet e tyre).</summary>
    public static List<P2> Site(IReadOnlyList<Grid> grids)
    {
        var pts = new List<P2>(); var seg = grids.Select(g => g.C is null ? new List<P2> { g.A, g.B } : PlanSheet.ArcPts(g, 32)).ToList();
        for (int i = 0; i < seg.Count; i++)
            for (int j = i + 1; j < seg.Count; j++)
                for (int a = 1; a < seg[i].Count; a++)
                    for (int b = 1; b < seg[j].Count; b++) if (Geo.Intersect(seg[i][a - 1], seg[i][a], seg[j][b - 1], seg[j][b], out var x)) pts.Add(x);
        if (pts.Count < 3) pts.AddRange(seg.SelectMany(s => s));
        return Rules.Dig.Hull(pts);
    }

    static List<List<P2>> Contours(IEnumerable<PlanSheet.Floor> fls) =>
        fls.SelectMany(f => f.Slabs.Select(s => s.Outer).Concat(f.Beams.Select(b => b.Poly)).Concat(f.Cuts.Select(c => c.Poly)).Concat(f.Stairs.Select(t => t.Poly)).Append(f.Site)).Where(q => q.Count >= 3).ToList();

    /// <summary>Vendosja e akseve dhe zinxhirëve për katet <paramref name="fls"/> në shkallën <paramref name="sc"/>; null = mjafton mënyra e zakonshme.</summary>
    /// <param name="compact">Fletët e armimit: një zinxhir për çdo drejtim (lart / majtas kur mundet).</param>
    public static Layout? Plan(VkProject p, IReadOnlyList<PlanSheet.Floor> fls, int sc, Urim r, bool compact = false)
    {
        var fam = Families(p.Grids);
        if (!Needed(fam) || fls.Count == 0) return null;
        // konturi: soletat, trarët, elementet e prera dhe shkallët e të gjitha kateve
        var polys = Contours(fls);
        if (polys.Count == 0) return null;
        var own = fls.SelectMany(f => f.Beams.Select(b => (b.Poly, Fits: (Func<Family, bool>)(x => x.Fits(b.U)))).Concat(f.Cuts.Select(c => (c.Poly, Fits: (Func<Family, bool>)(x => x.Fits(c.Poly)))))).ToList();
        var solid = own.Select(e => e.Poly).ToList();

        // ---- skajet: sa larg del çdo aks nga elementi i fundit i rrjetës së vet te konturi ----
        var ends = new List<End>();
        foreach (var f in fam)
            foreach (var (axes, m, n, cross) in Dirs(f))
            {
                double h0 = cross[0].At, h1 = cross[^1].At;
                var mine = own.Where(e => e.Fits(f)).Select(e => (M0: e.Poly.Min(q => q.Dot(m)), M1: e.Poly.Max(q => q.Dot(m)), N0: e.Poly.Min(q => q.Dot(n)), N1: e.Poly.Max(q => q.Dot(n))))
                              .Where(e => e.N1 > h0 - 15000 && e.N0 < h1 + 15000).ToList();
                foreach (var (g, at) in axes)
                {
                    // nyjet e rrjetës ku ka element, pastaj elementet mbi aks njëri pas tjetrit (pa boshllëk më të madh se 10 m)
                    var nodes = cross.Select(c => c.At).Where(c => solid.Any(q => Geo.Inside(q, m * at + n * c) || Geo.DistToPoly(q, m * at + n * c) < 1000)).ToList();
                    var on = mine.Where(e => e.M0 - 150 <= at && e.M1 + 150 >= at && e.N1 > h0 - 1000 && e.N0 < h1 + 1000 || e.M0 - 150 <= at && e.M1 + 150 >= at).ToList();
                    double lo = nodes.Count > 0 ? nodes[0] : h0, hi = nodes.Count > 0 ? nodes[^1] : h1;
                    foreach (var e in on.OrderBy(e => e.N0)) if (e.N0 < hi + 10000) hi = Math.Max(hi, e.N1);
                    foreach (var e in on.OrderByDescending(e => e.N1)) if (e.N1 > lo - 10000) lo = Math.Min(lo, e.N0);
                    if (fls.Any(x => x.Site.Count > 0)) { lo = Math.Min(lo, h0); hi = Math.Max(hi, h1); }
                    double fl = lo, fh = hi; var o = m * at + n * ((lo + hi) / 2);
                    foreach (var q in polys)
                        foreach (var x in PlanSheet.RayAll(q, o, n).Concat(PlanSheet.RayAll(q, o, n * -1))) { fl = Math.Min(fl, x.Dot(n)); fh = Math.Max(fh, x.Dot(n)); }
                    bool b0 = lo - fl <= Near, b1 = fh - hi <= Near;
                    // brenda në të dy anët: rrethi del nga ana më e shkurtër, që aksi të ketë gjithmonë emrin
                    if (!b0 && !b1) { if (lo - fl <= fh - hi) b0 = true; else b1 = true; }
                    ends.Add(new End(g, -1, -lo, -fl, b0)); ends.Add(new End(g, 1, hi, fh, b1));
                }
            }
        return Lay(fam, ends, fls, sc, r, compact, null);
    }

    /// <summary>
    /// Vendosja për një kat: vetëm akset që kanë punë në të; buzët e zinxhirëve mbeten ato të përbashkëtat, përveç kur kati është
    /// shumë më i vogël se objekti (&gt; 5 m): atëherë akset priten te kati.
    /// </summary>
    public static Layout For(Layout all, PlanSheet.Floor fl, int sc, Urim r, bool compact = false) => Lay(all.Families, all.Ends, new[] { fl }, sc, r, compact, all);

    static Layout Lay(List<Family> fam, List<End> ends, IReadOnlyList<PlanSheet.Floor> fls, int sc, Urim r, bool compact, Layout? common)
    {
        const double bubble = 2.6;
        double off = r.PlanDimOffset, ring = off + Ring * sc, bh = Stadium.Height(bubble);
        double Bw(Grid g) => Math.Max(Stadium.Width(g.Name, bubble, true), bh * 1.6);
        End At(Grid g, int s) => ends.First(e => e.G == g && e.S == s);
        var polys = Contours(fls);
        if (common is not null)
        {
            var cut = fam.Select(f => new Family(f.U, f.V, Used(f, f.Across, f.U, f.V, f.Along), Used(f, f.Along, f.V, f.U, f.Across))).ToList();
            List<(Grid G, double At)> Used(Family f, List<(Grid G, double At)> axes, P2 m, P2 n, List<(Grid G, double At)> cross) =>
                axes.Where(a => On(f, m * a.At + n * -At(a.G, -1).Last, m * a.At + n * At(a.G, 1).Last, fls[0])).ToList();
            fam = cut;
        }

        // ---- anët me zinxhir: ana ku dalin më shumë akse; të dyja kur dalin njësoj ----
        var deco = new List<List<P2>>();
        var sides = new List<Side>();
        foreach (var (f, fi) in fam.Select((f, i) => (f, i)).OrderBy(x => x.f.Ortho))
            foreach (var (axes, m, n, cross) in Dirs(f))
            {
                List<(P2 N, List<(Grid G, double At)> Ax)> pick;
                if (common is null)
                {
                    var free = new[] { 1, -1 }.Select(s => (S: s, Ax: axes.Where(a => At(a.G, s).Free).ToList())).ToList();
                    int max = free.Max(x => x.Ax.Count); if (max < 2) continue;
                    // e para: lart te matjet sipas U, majtas te matjet sipas V
                    var best = free.Where(x => x.Ax.Count == max).OrderBy(x => x.S == (n == f.V ? 1 : -1) ? 0 : 1).ToList();
                    pick = (compact ? best.Take(1) : best).Select(x => (n * x.S, x.Ax)).ToList();
                }
                else pick = common.Sides.Where(x => x.F.U == f.U && x.M == m).Select(x => (x.N, x.Axes.Where(a => axes.Contains(a)).ToList())).Where(x => x.Item2.Count > 0).ToList();
                foreach (var (nn, ax) in pick)
                {
                    int s = nn.Dot(n) > 0 ? 1 : -1;
                    var cr = cross.Count > 0 ? cross : common!.Families[fi] is var cf && m == cf.U ? cf.Along : cf.Across;
                    double outer = s > 0 ? cr[^1].At : -cr[0].At;
                    var (lo, hi) = Range(f, m, nn, ax, outer, fls);
                    // buza: konturi (dhe zinxhirët e rrjetave të tjera) në gjithë gjatësinë e zinxhirit
                    double edge = Math.Max(outer, Reach(polys.Concat(deco), m, nn, lo - 500, hi + 500, outer - 100));
                    if (common?.Sides.FirstOrDefault(x => x.F.U == f.U && x.N == nn && x.M == m) is { } cs && cs.Edge >= edge && cs.Edge - edge <= 5000) edge = cs.Edge;
                    var sd = new Side(f, m, nn, ax, edge, outer); sides.Add(sd);
                    deco.Add(new() { m * (lo - 400) + nn * edge, m * (hi + 400) + nn * edge, m * (hi + 400) + nn * (edge + ring + (bh + 3) * sc), m * (lo - 400) + nn * (edge + ring + (bh + 3) * sc) });
                }
            }

        // ---- vijat dhe rrathët ----
        var lines = new List<Line>();
        var taken = new List<Box>();
        foreach (var f in fam.OrderBy(f => f.Ortho))
            foreach (var (axes, m, n, _) in Dirs(f))
                foreach (var (g, at) in axes)
                {
                    var e = new (P2 P, bool B)[2];
                    Side? SideOf(int s) => sides.FirstOrDefault(x => x.F == f && (x.N - n * s).Len < 1e-9 && x.Axes.Any(a => a.G == g));
                    foreach (int s in new[] { -1, 1 })
                    {
                        var nn = n * s; var o = m * at; var end = At(g, s); int i = s < 0 ? 0 : 1;
                        var sd = SideOf(s);
                        if (sd is null && !end.Free) { e[i] = (o + nn * (end.Last + Over), false); continue; }
                        // rrethi shtyhet jashtë sa të gjejë vend; aksi që e ka emrin te ana me zinxhir mbaron brenda kur s'gjen afër
                        bool named = s < 0 ? SideOf(1) is not null : e[0].B, placed = false;
                        double w = Bw(g), ext = Math.Abs(nn.X) * w / 2 + Math.Abs(nn.Y) * bh / 2 + 0.5;
                        double t = sd is not null ? sd.Edge + ring : Math.Max(end.Last, end.Far) + 4 * sc;
                        for (int k = 0; k < (sd is null && named ? 12 : 60); k++, t += 2 * sc)
                        {
                            var c = (o + nn * t) * (1.0 / sc) + nn * ext; var b = new Box(c.X - w / 2, c.Y - bh / 2, c.X + w / 2, c.Y + bh / 2);
                            if (taken.Any(x => x.Overlaps(b, 0.8)) || sd is null && (deco.Any(q => Overlaps(q, b, sc)) || polys.Any(q => Overlaps(q, b, sc)))) continue;
                            taken.Add(b); placed = true; break;
                        }
                        e[i] = placed || !named ? (o + nn * t, true) : (o + nn * (end.Last + Over), false);
                    }
                    lines.Add(new Line(g, e[0].P, e[1].P, e[0].B, e[1].B));
                }
        return new Layout(fam, ends, sides, lines);
    }

    /// <summary>A ka aksi punë në këtë kat: një kolonë, mur a tra i rrjetës së vet mbi të, ose soletë nën të (≥ 1 m).</summary>
    static bool On(Family f, P2 a, P2 b, PlanSheet.Floor fl)
    {
        if (fl.Site.Count > 0) return true;
        var m = (b - a).Unit; var n = m.Perp; double at = a.Dot(n), a0 = a.Dot(m) - 1000, a1 = b.Dot(m) + 1000;
        bool Touch(List<P2> q) => q.Min(x => x.Dot(n)) - 150 <= at && q.Max(x => x.Dot(n)) + 150 >= at && q.Max(x => x.Dot(m)) > a0 && q.Min(x => x.Dot(m)) < a1;
        return fl.Cuts.Any(c => f.Fits(c.Poly) && Touch(c.Poly)) || fl.Beams.Any(x => f.Fits(x.U) && Touch(x.Poly))
            || fl.Slabs.Any(s => PlanSheet.ClipOutside(a, b, new[] { (IReadOnlyList<P2>)s.Outer }).Sum(x => (x.B - x.A).Len) < (b - a).Len - 1000);
    }

    /// <summary>Sa larg sipas N arrin përmbajtja brenda brezit [lo, hi] sipas M (vetëm përtej <paramref name="from"/>).</summary>
    static double Reach(IEnumerable<List<P2>> polys, P2 m, P2 n, double lo, double hi, double from)
    {
        double best = double.MinValue; const double Far = 1e6;
        var band = new List<P2> { m * lo + n * from, m * hi + n * from, m * hi + n * Far, m * lo + n * Far };
        if (Geo.Area(band) < 0) band.Reverse();
        foreach (var q in polys) foreach (var x in PlanSheet.ClipConvex(q, band)) best = Math.Max(best, x.Dot(n));
        return best;
    }

    /// <summary>A prek kutia (mm letre) poligonin (mm reale).</summary>
    static bool Overlaps(List<P2> poly, Box b, int sc)
    {
        var bb = new Box(b.MinX * sc, b.MinY * sc, b.MaxX * sc, b.MaxY * sc);
        if (!Geo.BoundsOf(poly).Overlaps(bb)) return false;
        var c = new[] { bb.Min, new P2(bb.MaxX, bb.MinY), bb.Max, new P2(bb.MinX, bb.MaxY) };
        if (c.Any(q => Geo.Inside(poly, q)) || poly.Any(bb.Contains)) return true;
        for (int i = 0; i < poly.Count; i++) for (int j = 0; j < 4; j++) if (Geo.Intersect(poly[i], poly[(i + 1) % poly.Count], c[j], c[(j + 1) % 4], out _)) return true;
        return false;
    }
}
