using Vk.Core.Edit;

namespace Vk.Core.Analysis;

/// <summary>Si lidhet skaji: në një pikë, me lidhje të ngurtë, skaj i lirë (konsol) ose pa lidhje (gabim).</summary>
public enum LinkKind { Direct, Rigid, Free, Open }

/// <summary>
/// Lidhja e një elementi te mbështetja e vet: <see cref="Node"/> është nyja e mbështetjes (qendra e kolonës, pika te aksi i murit ose e
/// trarit), <see cref="Axis"/> pika e aksit të elementit. Kur largësia mes tyre kalon rregullin, mes tyre ka lidhje të ngurtë.
/// </summary>
public sealed record ALink(string Elem, Cat Cat, int End, string Host, Cat HostCat, P2 Node, P2 Axis, double Z, double Dz, LinkKind Kind)
{
    /// <summary>Zhvendosja në plan nga nyja e mbështetjes te aksi i elementit (mm).</summary>
    public P2 E => Axis - Node;
    /// <summary>Kufiri bc/4 i trarit te kolona (EC8 5.4.1.2.1(2)); 0 kur nuk vlen.</summary>
    public double Limit { get; init; }
    /// <summary>Jashtëqendërsia fizike, mes aksit të trarit dhe qendrës së kolonës, kur pikat analitike janë zhvendosur me dorë; kufiri bc/4 vlen për të.</summary>
    public double? Real { get; init; }
    public bool Ok => Kind != LinkKind.Open && (Limit <= 0 || (Real ?? E.Len) <= Limit + 0.5);
}

/// <summary>Pjesa e aksit analitik mes dy nyjeve (trau) ose gjithë aksi (muri).</summary>
public sealed record ABar(string Elem, Cat Cat, IReadOnlyList<P2> Pts);

/// <summary>
/// Modeli analitik i një kati, nga modeli fizik: kolona e ka nyjen në mes; trau dhe muri që vizatohen te cepi ose te faqja e saj lidhen vetë
/// te nyja, me lidhje të ngurtë sa zhvendosja. Trau që mbaron te muri kapet te aksi i murit, trau mbi tra te aksi i atij që e mban.
/// Asgjë nuk ndryshon te modeli fizik.
/// </summary>
public sealed class AnalyticFloor
{
    public Level Level { get; init; } = new();
    public List<ALink> Links { get; } = new();
    public List<ABar> Bars { get; } = new();
    /// <summary>
    /// Lidhjet e një elementi: të vetat dhe ato të elementeve që mbështeten te ai. Kolona e planit niset nga kati, kurse trarët i mban ajo poshtë
    /// saj: nyja është e njëjta, prandaj lidhjet e tyre dalin te të dyja; vazhdimi i thjeshtë i kolonës nuk përmendet.
    /// </summary>
    public List<ALink> Of(string id)
    {
        var foot = Links.FirstOrDefault(l => l.Elem == id && l.Cat == Cat.Column && l.HostCat == Cat.Column);
        return Links.Where(l => l == foot ? l.Kind != LinkKind.Direct : l.Elem == id || l.Host == id || foot is not null && l.Host == foot.Host).ToList();
    }
    public int Count(LinkKind k) => Links.Count(l => l.Kind == k);
}

public static class Analytic
{
    /// <summary>Sa larg skajit kërkohet mbështetja (mm): elementet e vizatuara deri te faqja, me pasaktësi të vogla.</summary>
    const double Gap = 60;

    /// <param name="merge">Zhvendosja (mm) deri ku aksi çohet te nyja pa lidhje të ngurtë.</param>
    public static AnalyticFloor Floor(VkProject p, PlanLevel lv, double merge = 50)
    {
        var res = new AnalyticFloor { Level = lv.Level }; double z = lv.Z; var mv = NodeMoves.Of(p);
        var cols = p.Of(Cat.Column).Where(c => c.Role.Length == 0).Select(c => new Post(c, PlanEl.Outline(c, true), c.P1.Z, c.P2.Z, mv)).ToList();
        var walls = p.Of(Cat.Wall).Where(w => w.Role.Length == 0).Select(w => new Post(w, PlanEl.Outline(w), Math.Min(w.P1.Z, w.P2.Z), Beams.WallTop(p, w), mv)).ToList();
        var beams = lv.Els.Where(e => e.Cat == Cat.Beam).Select(e => new Bar(e.E, mv)).Where(b => b.L > 50).ToList();
        foreach (var b in beams) Beam(res, b, cols, walls, beams, z, merge);
        // trau i zhvendosur me dorë që mban të tjerë: ata lidhen te vija e tij e re
        if (beams.Any(b => b.Pulled))
        {
            foreach (var b in beams.Where(b => b.Pulled)) { var l = res.Bars.First(x => x.Elem == b.E.Id).Pts; b.Line(l[0], l[^1]); }
            res.Links.Clear(); res.Bars.Clear(); foreach (var b in beams) Beam(res, b, cols, walls, beams, z, merge);
        }
        foreach (var e in lv.Els.Where(e => !e.Below && e.Cat == Cat.Column)) Column(res, p, e, cols, walls, beams, z, merge, mv);
        foreach (var e in lv.Els.Where(e => !e.Below && e.Cat == Cat.Wall)) Wall(res, e, cols, walls, z, merge);
        return res;
    }

    sealed class Post
    {
        /// <summary>C = nyja, Mid = qendra e trupit; te muri Axis është vija analitike dhe Set tregon skajet e vendosura me dorë.</summary>
        public Element E; public List<P2> Poly; public double Z0, Z1; public Box Box; public P2 C, Mid; public List<P2> Axis = new(); public bool Set0, Set1;
        public Post(Element e, List<P2> poly, double z0, double z1, Dictionary<string, NodeMove> mv)
        {
            E = e; if (Geo.Area(poly) < 0) poly.Reverse(); Poly = poly; Z0 = z0; Z1 = z1; Box = Geo.BoundsOf(poly); C = Mid = Geo.Centroid(poly); if (e.Cat == Cat.Column) C = NodeMoves.Column(e, poly, mv);
            if (e.Cat != Cat.Wall) return; Axis = CurveAxis.Of(e)?.Pts.ToList() ?? new() { e.P1.XY, e.P2.XY };
            if (NodeMoves.End(e, false, mv) is { } a) { Axis[0] = a; Set0 = true; } if (NodeMoves.End(e, true, mv) is { } b) { Axis[^1] = b; Set1 = true; }
        }
        /// <summary>Gjerësia pingul me drejtimin <paramref name="u"/>.</summary>
        public double Across(P2 u) { var w = Poly.Select(q => q.Dot(u.Perp)).ToList(); return w.Max() - w.Min(); }
        public double Along(P2 u) { var w = Poly.Select(q => q.Dot(u)).ToList(); return w.Max() - w.Min(); }
    }

    /// <summary>Trau me aksin e vet në mes të trupit.</summary>
    sealed class Bar
    {
        public Element E; public P2 A, U; public double L, B, Zt, Zb; public List<P2> Reach; public Box Box;
        /// <summary>Skajet e vendosura me dorë, dhe vija ku lidhen trarët që mban ky (pa to: aksi i trupit).</summary>
        public P2? M0, M1; public P2 HA, HU; public double HL; public bool Pulled => M0 is not null || M1 is not null;
        public void Line(P2 a, P2 b) { HA = a; HL = (b - a).Len; HU = (b - a).Unit; }
        public Bar(Element e, Dictionary<string, NodeMove>? mv = null)
        {
            E = e; var d = e.P2.XY - e.P1.XY; L = d.Len; U = L > 0 ? d.Unit : new P2(1, 0); var o = PlanEl.Outline(e).Select(q => (q - e.P1.XY).Dot(U.Perp)).ToList();
            B = o.Max() - o.Min(); A = e.P1.XY + U.Perp * ((o.Max() + o.Min()) / 2); Zt = Math.Max(e.P1.Z, e.P2.Z); Zb = Math.Min(e.P1.Z, e.P2.Z) - e.H;
            var n = U.Perp * (B / 2 - 5); P2 a = A - U * Gap, b = A + U * (L + Gap); Reach = new() { a - n, b - n, b + n, a + n }; Box = Geo.BoundsOf(Reach); (HA, HU, HL) = (A, U, L);
            if (mv is { Count: > 0 } && L > 50) { M0 = NodeMoves.End(e, false, mv); M1 = NodeMoves.End(e, true, mv); }
        }
        public P2 At(double t) => A + U * t;
        public double T(P2 q) => (q - A).Dot(U);
        public double Z(double t) => E.P1.Z + (E.P2.Z - E.P1.Z) * Math.Clamp(t / L, 0, 1);
    }

    static bool Touch(Box a, List<P2> poly, Box b, List<P2> convex) => a.Overlaps(b) && Drawing.PlanSheet.ClipConvex(poly, convex) is { Count: > 2 } c && Math.Abs(Geo.Area(c)) > 25;

    static double Common(List<P2> a, List<P2> b) => Region2.Area(Region2.And(new[] { Region2.Of(a) }, new[] { Region2.Of(b) }));

    /// <summary>Pika e aksit të murit më afër q.</summary>
    internal static P2 On(IReadOnlyList<P2> axis, P2 q)
    {
        P2 best = axis[0]; double d = double.MaxValue;
        for (int i = 0; i + 1 < axis.Count; i++) { P2 a = axis[i], v = axis[i + 1] - a; double l = v.Dot(v); if (l < 1) continue; var x = a + v * Math.Clamp((q - a).Dot(v) / l, 0, 1); if ((x - q).Len < d) { d = (x - q).Len; best = x; } }
        return best;
    }

    static LinkKind Kind(P2 e, double dz, double merge) => e.Len <= merge + 0.5 && Math.Abs(dz) <= merge + 0.5 ? LinkKind.Direct : LinkKind.Rigid;

    // ================================================================= trarët

    static void Beam(AnalyticFloor res, Bar b, List<Post> cols, List<Post> walls, List<Bar> beams, double z, double merge)
    {
        bool ground = Rules.Footings.IsTie(b.E) || Rules.Footings.IsRib(b.E); var hits = new List<(double T, P2 Node, Element Host, double Room, double Limit)>();
        // mban trarin nga poshtë; trarët në tokë i kanë kolonat sipër
        bool ColHolds(Post c) => Beams.Holds(c.E, b.Zt, b.Zb) || ground && c.Z1 > b.Zt + 300 && c.Z0 <= b.Zt + 150 && c.Z0 >= b.Zb - 150;
        bool WallHolds(Post w) => w.Z0 <= b.Zt - 150 && w.Z1 >= b.Zb + 50 || ground && w.Z0 <= b.Zt + 150 && w.Z0 >= b.Zb - 150;
        bool BeamHolds(Bar o) => o != b && o.Zb <= b.Zt - 50 && o.Zt >= b.Zb + 50;
        foreach (var c in cols)
        {
            if (!ColHolds(c) || !Touch(c.Box, c.Poly, b.Box, b.Reach)) continue;
            // kolona e katit sipër në të njëjtin vend nuk numërohet dy herë
            double t = b.T(c.C); if (hits.Any(h => h.Host.Cat == Cat.Column && Math.Abs(h.T - t) < 100)) continue;
            hits.Add((t, c.C, c.E, c.Along(b.U) / 2, c.Across(b.U) / 4));
        }
        // skaji i traut përbri murit, faqe me faqe (njësoj si te Beams.Build): i njëjti beton, jo skaj i lirë
        bool Beside(Post w)
        {
            if (w.Axis.Count != 2 || Math.Abs((w.Axis[1] - w.Axis[0]).Unit.Cross(b.U)) > 0.17) return false; double t0 = b.T(w.Axis[0]), t1 = b.T(w.Axis[1]), lo = Math.Max(0, Math.Min(t0, t1)), hi = Math.Min(b.L, Math.Max(t0, t1));
            return hi - lo >= 50 && hi - lo <= 0.4 * b.L && (lo < 1 || hi > b.L - 1) && Math.Min(Math.Abs((w.Axis[0] - b.A).Dot(b.U.Perp)), Math.Abs((w.Axis[1] - b.A).Dot(b.U.Perp))) <= (w.E.B + b.B) / 2 + 20;
        }
        var grazed = new List<Post>();
        foreach (var w in walls)
        {
            if (!WallHolds(w) || !Touch(w.Box, w.Poly, b.Box, b.Reach) && !Beside(w)) continue;
            void Add(double t, P2 node, double room) { if (!hits.Any(h => Math.Abs(h.T - t) < h.Room + 100)) hits.Add((t, node, w.E, room, 0)); }
            // seksioni i aksit të murit ku e pret trau
            bool cross = false, along = false;
            for (int i = 0; i + 1 < w.Axis.Count && !cross; i++)
            {
                P2 p0 = w.Axis[i], v = w.Axis[i + 1] - p0; double l = v.Len; if (l < 1) continue; v = v / l; double den = b.U.Cross(v); if (Math.Abs(den) < 0.26) { along = true; continue; }
                double t = (p0 - b.A).Cross(v) / den, s = (b.At(t) - p0).Dot(v), room = w.E.B / 2 / Math.Abs(den); if (t < -Gap - room - 1 || t > b.L + Gap + room + 1) continue;
                double ext = (w.E.B + b.B) / 2 + Gap, s0 = i == 0 ? -ext : -1, s1 = i + 2 == w.Axis.Count ? l + ext : l + 1; if (s < s0 || s > s1) continue;
                cross = true; Add(t, p0 + v * Math.Clamp(s, 0, l), room);
            }
            if (cross) continue; if (!along) { grazed.Add(w); continue; }
            // muri paralel: skajet e pjesës së përbashkët
            var ts = w.Axis.Select(b.T).ToList(); double lo = Math.Max(ts.Min(), 0), hi = Math.Min(ts.Max(), b.L); if (hi < lo) (lo, hi) = lo > b.L ? (ts.Min(), ts.Min()) : (ts.Max(), ts.Max());
            // balli i murit përballë vetëm një cepi të traut (nën gjysmën e trashësisë): jo mbështetje, si te Beams
            double side = Math.Min(Math.Abs((w.Axis[0] - b.A).Dot(b.U.Perp)), Math.Abs((w.Axis[^1] - b.A).Dot(b.U.Perp))); if (hi - lo < 50 && side > w.E.B / 2 + 50 && (w.E.B + b.B) / 2 - side < Math.Min(w.E.B, b.B) / 2) continue;
            Add(lo, On(w.Axis, b.At(lo)), 0); if (hi - lo > 300) Add(hi, On(w.Axis, b.At(hi)), 0);
        }
        // muri që preket vetëm me cep të trarit (akset nuk priten): skaji i trarit te pika më e afërt e murit, kur nuk e mban diçka tjetër
        foreach (var w in grazed)
        {
            double t = (On(w.Axis, b.At(0)) - b.At(0)).Len < (On(w.Axis, b.At(b.L)) - b.At(b.L)).Len ? 0 : b.L; if (hits.Any(h => Math.Abs(h.T - t) < h.Room + Gap + 100)) continue;
            var node = On(w.Axis, b.At(t)); if ((node - b.At(t)).Len <= (w.E.B + b.B) / 2 + Gap) hits.Add((t, node, w.E, 0, 0));
        }
        // skajet pa kolonë dhe pa mur: te trau që i mban
        bool Held(bool end) => hits.Any(h => end ? h.T >= b.L - h.Room - Gap - 100 : h.T <= h.Room + Gap + 100);
        foreach (bool end in new[] { false, true })
        {
            if (Held(end)) continue; double te = end ? b.L : 0; (double T, P2 Node, Element E, double Rank, double Room)? best = null;
            foreach (var o in beams)
            {
                if (!BeamHolds(o) || !Touch(o.Box, o.Reach, b.Box, b.Reach)) continue; double den = b.U.Cross(o.HU);
                if (Math.Abs(den) >= 0.17)
                {
                    double t = (o.HA - b.A).Cross(o.HU) / den, s = (b.At(t) - o.HA).Dot(o.HU), room = (o.Pulled ? o.B : o.B / 2) / Math.Abs(den); if (Math.Abs(t - te) > room + Gap + 100 || s < -(b.B / 2 + Gap + 100) || s > o.HL + b.B / 2 + Gap + 100) continue;
                    double rank = o.E.H + 1000; if (best is null || rank > best.Value.Rank) best = (t, o.HA + o.HU * Math.Clamp(s, 0, o.HL), o.E, rank, room);
                }
                else
                {
                    // vazhdim i të njëjtit tra: skajet takohen
                    double s0 = b.T(o.A), s1 = b.T(o.At(o.L)); double s = Math.Abs(s0 - te) < Math.Abs(s1 - te) ? s0 : s1; if (Math.Abs(s - te) > Gap + 100) continue;
                    if (best is null) best = (te, s == s0 ? o.M0 ?? o.A : o.M1 ?? o.At(o.L), o.E, 0, 0);
                }
            }
            if (best is { } x) hits.Add((x.T, x.Node, x.E, x.Room, 0));
        }
        hits.Sort((x, y) => x.T.CompareTo(y.T)); double t0 = 0, t1 = b.L;
        // jashtëqendërsia fizike mbetet ajo e trupave edhe kur pikat lëvizen me dorë
        double? Real(Element host, double limit) => limit > 0 && cols.FirstOrDefault(c => c.E == host) is { } c && (b.Pulled || (c.C - c.Mid).Len > 0.5) ? Math.Abs((c.Mid - b.A).Dot(b.U.Perp)) : null;
        if (b.Pulled && Drawn()) return;
        foreach (var h in hits)
        {
            bool first = h.T <= h.Room + Gap + 100, last = h.T >= b.L - h.Room - Gap - 100; var ax = b.At(h.T); double dz = Math.Abs(b.Z(h.T) - z) < 650 ? b.Z(h.T) - z : 0; if (h.Host.Cat != Cat.Column) dz = 0;
            res.Links.Add(new ALink(b.E.Id, Cat.Beam, first ? 0 : last ? 1 : 2, h.Host.Id, h.Host.Cat, h.Node, ax, z, dz, Kind(ax - h.Node, dz, merge)) { Limit = h.Limit, Real = Real(h.Host, h.Limit) });
        }
        if (hits.Count > 0) { t0 = Held(false) ? hits[0].T : 0; t1 = Held(true) ? hits[^1].T : b.L; }
        foreach (bool end in new[] { false, true }) if (!Held(end)) { var q = b.At(end ? b.L : 0); res.Links.Add(new ALink(b.E.Id, Cat.Beam, end ? 1 : 0, "", Cat.Beam, q, q, z, 0, hits.Count > 0 ? LinkKind.Free : LinkKind.Open)); }
        var ps = new List<P2> { b.At(t0) }; ps.AddRange(hits.Where(h => h.T > t0 + 1 && h.T < t1 - 1).Select(h => b.At(h.T))); ps.Add(b.At(t1)); res.Bars.Add(new ABar(b.E.Id, Cat.Beam, ps));

        // vija me skaj të vendosur me dorë: e drejtë mes dy skajeve; mbështetja e skajit është ajo te pika, përndryshe ajo që e mban trupi
        bool Drawn()
        {
            bool h0 = Held(false), h1 = Held(true); P2 q0 = b.M0 ?? b.At(h0 ? hits[0].T : 0), q1 = b.M1 ?? b.At(h1 ? hits[^1].T : b.L), d = q1 - q0; double l = d.Len; if (l < 100) return false; var u = d / l;
            P2 Of(Element host, P2 node, P2 q) => host.Cat == Cat.Column ? node : host.Cat == Cat.Wall ? On(walls.First(w => w.E == host).Axis, q) : beams.FirstOrDefault(o => o.E == host) is { } o ? On(new[] { o.HA, o.HA + o.HU * o.HL }, q) : node;
            void Put(int end, P2 q, Element host, P2 node, double limit) { double z1 = b.Z(b.T(q)), dz = host.Cat == Cat.Column && Math.Abs(z1 - z) < 650 ? z1 - z : 0; res.Links.Add(new ALink(b.E.Id, Cat.Beam, end, host.Id, host.Cat, node, q, z, dz, Kind(q - node, dz, merge)) { Limit = limit, Real = Real(host, limit) }); }
            foreach (bool end in new[] { false, true })
            {
                P2 q = end ? q1 : q0; bool set = (end ? b.M1 : b.M0) is not null, held = end ? h1 : h0; (Element E, P2 Node, double Limit, double D)? best = null;
                void Try(Element e, P2 node, double limit, double room) { double x = (q - node).Len; if (x <= room && (best is null || x < best.Value.D - 0.5)) best = (e, node, limit, x); }
                if (held) { var h = hits[end ? ^1 : 0]; var node = set ? Of(h.Host, h.Node, q) : h.Node; best = (h.Host, node, h.Limit, (q - node).Len); }
                if (set && best is not { D: <= 1 })
                {
                    foreach (var c in cols.Where(c => ColHolds(c) && (Geo.Inside(c.Poly, q) || Geo.DistToPoly(c.Poly, q) <= Gap))) Try(c.E, c.C, c.Across(b.U) / 4, 1e6);
                    foreach (var w in walls.Where(WallHolds)) Try(w.E, On(w.Axis, q), 0, w.E.B / 2 + merge); foreach (var o in beams.Where(BeamHolds)) Try(o.E, On(new[] { o.HA, o.HA + o.HU * o.HL }, q), 0, o.B / 2 + merge);
                }
                if (best is { } x) Put(end ? 1 : 0, q, x.E, x.Node, x.Limit); else res.Links.Add(new ALink(b.E.Id, Cat.Beam, end ? 1 : 0, "", Cat.Beam, q, q, z, 0, hits.Count > 0 ? LinkKind.Free : LinkKind.Open));
            }
            var ps = new List<(double S, P2 Q)>(); int n0 = h0 ? 1 : 0, n1 = hits.Count - (h1 ? 1 : 0); if (h0 && h1 && hits.Count == 1) n1 = 0;
            for (int i = n0; i < n1; i++) { var h = hits[i]; double s = (h.Node - q0).Dot(u); if (s < 100 || s > l - 100) continue; var q = q0 + u * s; Put(2, q, h.Host, h.Node, h.Limit); ps.Add((s, q)); }
            res.Bars.Add(new ABar(b.E.Id, Cat.Beam, ps.OrderBy(x => x.S).Select(x => x.Q).Prepend(q0).Append(q1).ToList())); return true;
        }
    }

    /// <summary>
    /// Mbështetja më e afërt përpara një skaji të lirë të traut, deri <paramref name="max"/> mm: kolonë, mur ose tra. Gap = sa mungon deri te
    /// faqja e saj, To = ku duhet të arrijë aksi (mesi i trupit). Null = nuk ka asgjë përpara.
    /// </summary>
    public static (Element Host, double Gap, P2 To)? Ahead(VkProject p, PlanLevel lv, string beam, bool end, double max)
    {
        if (lv.Els.FirstOrDefault(e => e.Id == beam && e.Cat == Cat.Beam) is not { } el) return null; var b = new Bar(el.E); if (b.L < 50) return null; P2 q = b.At(end ? b.L : 0), u = end ? b.U : b.U * -1; (Element, double, P2)? best = null;
        void Try(Element host, List<P2> poly)
        {
            foreach (double off in new[] { 0, -0.35, 0.35 })
            {
                P2 a = q + u.Perp * (off * b.B); var t = new List<double>();
                for (int i = 0; i < poly.Count; i++) { P2 c = poly[i], v = poly[(i + 1) % poly.Count] - c; double den = u.Cross(v); if (Math.Abs(den) < 1e-6) continue; double s = (c - a).Cross(v) / den, k = (c - a).Cross(u) / den; if (k is >= 0 and <= 1) t.Add(s); }
                if (t.Count < 2) continue; double lo = t.Min(), hi = t.Max(); if (hi < 1 || lo > max || best is { } x && x.Item2 <= Math.Max(lo, 0) + 1) continue; best = (host, Math.Max(lo, 0), q + u * ((lo + hi) / 2)); return;
            }
        }
        foreach (var c in p.Of(Cat.Column).Where(c => c.Role.Length == 0 && Beams.Holds(c, b.Zt, b.Zb))) if ((c.P1.XY - q).Len < max + 3000) Try(c, PlanEl.Outline(c, true));
        foreach (var w in p.Of(Cat.Wall).Where(w => w.Role.Length == 0 && Math.Min(w.P1.Z, w.P2.Z) <= b.Zt - 150 && Beams.WallTop(p, w) >= b.Zb + 50)) Try(w, PlanEl.Outline(w));
        foreach (var o in lv.Els.Where(o => o.Cat == Cat.Beam && o.Id != beam)) { var k = new Bar(o.E); if (k.L > 50 && k.Zb <= b.Zt - 50 && k.Zt >= b.Zb + 50) Try(o.E, o.Poly); }
        return best;
    }

    // ================================================================= kolonat dhe muret

    /// <summary>Këmba e kolonës: kolona poshtë (edhe kur është zhvendosur), muri, trau ose soleta që e mban. Te themeli nuk ka lidhje për të bërë.</summary>
    static void Column(AnalyticFloor res, VkProject p, PlanEl e, List<Post> cols, List<Post> walls, List<Bar> beams, double z, double merge, Dictionary<string, NodeMove> mv)
    {
        var poly = e.Poly; var c = NodeMoves.Column(e.E, poly, mv); double z0 = e.E.P1.Z; var bb = Geo.BoundsOf(poly);
        void Add(Element host, P2 node) => res.Links.Add(new ALink(e.Id, Cat.Column, 0, host.Id, host.Cat, node, c, z, 0, Kind(c - node, 0, merge)));
        bool Over(Post o) => o.E != e.E && Math.Abs(o.Z1 - z0) <= 300 && o.Z0 < z0 - 300 && o.Box.Overlaps(bb) && Common(poly, o.Poly) > 100;
        if (cols.Where(Over).OrderBy(o => (o.C - c).Len).FirstOrDefault() is { } dn) { Add(dn.E, dn.C); return; }
        if (walls.Where(Over).OrderBy(o => (On(o.Axis, c) - c).Len).FirstOrDefault() is { } w) { Add(w.E, On(w.Axis, c)); return; }
        if (beams.Where(o => Math.Abs(o.Zt - z0) <= 150 && Geo.DistToSeg(c, o.A, o.At(o.L)) < o.B / 2 + 50 && !Rules.Footings.IsTie(o.E) && !Rules.Footings.IsRib(o.E)).OrderByDescending(o => o.E.H).FirstOrDefault() is { } b) { Add(b.E, b.HA + b.HU * Math.Clamp((c - b.HA).Dot(b.HU), 0, b.HL)); return; }
        // mbi soletë (transferuese); radieri dhe themelet janë mbështetja e vërtetë
        var under = p.Of(Cat.Slab).FirstOrDefault(s => s.Outline.Count >= 3 && Math.Abs(s.Outline.Max(q => q.Z) - z0) <= 150 && Geo.Inside(s.Outline.Select(q => q.XY).ToList(), c));
        if (under is not null && cols.Concat(walls).Any(o => o.Z0 < z0 - 1000)) res.Links.Add(new ALink(e.Id, Cat.Column, 0, under.Id, Cat.Slab, c, c, z, 0, LinkKind.Direct));
    }

    static void Wall(AnalyticFloor res, PlanEl e, List<Post> cols, List<Post> walls, double z, double merge)
    {
        var me = walls.First(w => w.E == e.E); var ax = me.Axis.ToList(); double zm = Math.Min(me.Z1, me.Z0 + 3000) - 500; bool Same(Post o) => o.E != e.E && o.Z0 < zm && o.Z1 > zm;
        foreach (bool end in new[] { false, true })
        {
            bool set = end ? me.Set1 : me.Set0; P2 q = end ? ax[^1] : ax[0], u = (end ? ax[^1] - ax[^2] : ax[0] - ax[1]).Unit, n = u.Perp * (me.E.B / 2 - 5); List<P2> Tip(P2 q) => new() { q - u * 20 - n, q + u * Gap - n, q + u * Gap + n, q - u * 20 + n }; var tip = Tip(q); var tb = Geo.BoundsOf(tip);
            // skaji me dorë pa asgjë te pika e re: mbështetja mbetet ajo që prek trupi
            if (set && !cols.Concat(walls).Any(o => Same(o) && Touch(o.Box, o.Poly, tb, tip))) { tip = Tip(end ? me.E.P2.XY : me.E.P1.XY); tb = Geo.BoundsOf(tip); }
            if (cols.Where(o => Same(o) && Touch(o.Box, o.Poly, tb, tip)).OrderBy(o => (o.C - q).Len).FirstOrDefault() is { } c)
            {
                res.Links.Add(new ALink(e.Id, Cat.Wall, end ? 1 : 0, c.E.Id, Cat.Column, c.C, q, z, 0, Kind(q - c.C, 0, merge))); continue;
            }
            (Post W, P2 X, double D)? best = null;
            foreach (var o in walls.Where(o => Same(o) && Touch(o.Box, o.Poly, tb, tip)))
            {
                // aksi zgjatet deri te aksi i murit tjetër; muret në vazhdim takohen te skaji. Skaji me dorë rri ku u vu
                var near = On(o.Axis, q); P2 x = near; double d = double.MaxValue;
                for (int i = 0; !set && i + 1 < o.Axis.Count; i++)
                {
                    P2 a = o.Axis[i], v = (o.Axis[i + 1] - a).Unit; double den = u.Cross(v); if (Math.Abs(den) < 0.17) continue; double t = (a - q).Cross(v) / den, s = (q + u * t - a).Dot(v), l = (o.Axis[i + 1] - a).Len;
                    if (Math.Abs(t) > o.E.B / Math.Abs(den) + Gap || s < -me.E.B - Gap || s > l + me.E.B + Gap || Math.Abs(t) > d) continue; d = Math.Abs(t); x = q + u * t;
                }
                if (best is null || (x - q).Len < best.Value.D) best = (o, x, (x - q).Len);
            }
            if (best is not { } b) continue; if (set) { res.Links.Add(new ALink(e.Id, Cat.Wall, end ? 1 : 0, b.W.E.Id, Cat.Wall, b.X, q, z, 0, Kind(q - b.X, 0, merge))); continue; }
            // nyja e përbashkët është te kryqëzimi i akseve; kur muret janë paralelë mbetet zhvendosja mes akseve
            var node = On(b.W.Axis, b.X); bool corner = (node - b.X).Len <= (b.W.E.B + me.E.B) / 2 + Gap && (b.X - q).Len > 1; if (corner) node = b.X;
            res.Links.Add(new ALink(e.Id, Cat.Wall, end ? 1 : 0, b.W.E.Id, Cat.Wall, node, b.X, z, 0, Kind(b.X - node, 0, merge)));
            if (end) ax[^1] = b.X; else ax[0] = b.X;
        }
        // kolona brenda gjatësisë së murit
        foreach (var c in cols.Where(o => Same(o) && o.Box.Overlaps(me.Box)))
        {
            var x = On(me.Axis, c.C); if ((x - ax[0]).Len < c.Along((ax[1] - ax[0]).Unit) / 2 + Gap || (x - ax[^1]).Len < c.Along((ax[^1] - ax[^2]).Unit) / 2 + Gap || (x - c.C).Len > c.Across((ax[1] - ax[0]).Unit) / 2 + me.E.B / 2) continue;
            if (Common(c.Poly, me.Poly) < 100 && Geo.DistToPoly(me.Poly, c.C) > c.Across((ax[1] - ax[0]).Unit) / 2 + Gap) continue;
            res.Links.Add(new ALink(e.Id, Cat.Wall, 2, c.E.Id, Cat.Column, c.C, x, z, 0, Kind(x - c.C, 0, merge)));
        }
        res.Bars.Add(new ABar(e.Id, Cat.Wall, ax));
    }

    // ================================================================= tekstet

    public static string Name(LinkKind k) => k switch { LinkKind.Direct => "direkt", LinkKind.Rigid => "e ngurtë", LinkKind.Free => "skaj i lirë", _ => "nuk lidhet" };

    /// <summary>Zhvendosja në boshtet e kolonës (ex përgjatë b, ey përgjatë h), në mm; për mbështetjet e tjera në X, Y.</summary>
    public static P2 Local(ALink l, Element? host) => host is { Cat: Cat.Column } ? l.E.Rot(-host.Angle) : l.E;

    /// <summary>Përmbledhja e katit: "52 direkt · 9 të ngurta · 3 skaje të lira · 1 pa lidhje".</summary>
    public static string Sum(AnalyticFloor f)
    {
        var s = new List<string> { $"{f.Count(LinkKind.Direct)} direkt" }; int r = f.Count(LinkKind.Rigid), l = f.Count(LinkKind.Free), o = f.Count(LinkKind.Open), m = f.Links.Count(x => x.Limit > 0 && x.E.Len > x.Limit + 0.5);
        if (r > 0) s.Add($"{r} {(r == 1 ? "e ngurtë" : "të ngurta")}"); if (l > 0) s.Add($"{l} {(l == 1 ? "skaj i lirë" : "skaje të lira")}"); if (o > 0) s.Add($"{o} pa lidhje"); if (m > 0) s.Add($"{m} mbi bc/4"); return string.Join(" · ", s);
    }
}
