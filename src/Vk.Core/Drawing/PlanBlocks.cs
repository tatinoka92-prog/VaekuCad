using Vk.Core.Rules;

namespace Vk.Core.Drawing;

public static partial class PlanSheet
{
    /// <summary>Pjesa më e ngushtë e një blloku të prerë që ia vlen të vihet (mm) dhe pjesa e bllokut të plotë; më e vogël = derdhet beton.</summary>
    internal const double MinCut = 100, MinPart = 0.10;

    /// <summary>
    /// Blloqet e një paneli të çfarëdoshëm (mm reale), në rrjetën e vet. Brinjët shkojnë deri te trau, prandaj te trau i pjerrët, me hark ose te
    /// skaji i kthyer blloku pritet sipas tij (trekëndësh, trapez) dhe lë një brez të plotë sa brinja. Ana paralele me brinjët ndjek panelet
    /// drejtkëndëshe: më pak se gjysmë blloku derdhet i plotë. <c>Put</c> = vendet (i, j) me bllok të plotë te të kryqëzuarat.
    /// </summary>
    internal static (List<List<P2>> List, HashSet<(int I, int J)> Put, P2 U, double Cu, double Cv, bool Cross) Blocks(Panel pn, Urim r, List<IReadOnlyList<P2>> obstacles)
    {
        double rib = r.JoistRib, blk = r.JoistBlock, m = rib + blk;
        var dirs = JoistDirs(pn); var a = pn.Area; var list = new List<List<P2>>(); var put = new HashSet<(int I, int J)>();
        var u = dirs[0]; var v = u.Perp;
        double cu = pn.Grid(u, blk, rib), cv = pn.Grid(v, blk, rib);
        if (a.Cells.Count == 0) return (list, put, u, cu, cv, dirs.Length == 2);
        var bb = Geo.BoundsOf(a.Cells).Inflate(300);
        // hapja e vogël (tub) mes dy brinjëve mbetet brenda bllokut
        bool Clear(IReadOnlyList<P2> h)
        {
            bool Between(P2 w, double c) { double a = h.Min(q => q.Dot(w)) - c + blk / 2, b = h.Max(q => q.Dot(w)) - c + blk / 2, j = Math.Floor(a / m) * m; return a >= j - 1 && b <= j + blk + 1; }
            return h.Count >= 3 && InBlock(h.Max(q => q.Dot(u)) - h.Min(q => q.Dot(u)), h.Max(q => q.Dot(v)) - h.Min(q => q.Dot(v)), blk) && Between(v, cv) && (pn.S.Kind == SlabKind.JoistOne || Between(u, cu));
        }
        // rreth hapjes: brinja tërthore në buzë të saj (brezi i plotë i çdo pengese është sa një brinjë; pjesa tjetër e gjerësisë shtohet këtu)
        var trims = Trims(pn, r, obstacles);
        var heads = trims.SelectMany(t => t.Heads).Select(h => { double f = h.Face, e = h.Face + h.Side * Math.Max(h.Wd - rib, 2); return (IReadOnlyList<P2>)new List<P2> { u * f + v * h.A, u * e + v * h.A, u * e + v * h.B, u * f + v * h.B }; });
        var cut = new BlockCut(pn, u, rib, obstacles.Where(o => Geo.BoundsOf(o).Overlaps(bb)).Concat(pn.S.Holes.Where(h => !Clear(h))).Concat(heads));
        double umin = a.Cells.Min(q => q.Dot(u)), umax = a.Cells.Max(q => q.Dot(u)), vmin = a.Cells.Min(q => q.Dot(v)), vmax = a.Cells.Max(q => q.Dot(v));
        int j0 = (int)Math.Floor((vmin - cv) / m) - 1, j1 = (int)Math.Ceiling((vmax - cv) / m) + 1;
        if (dirs.Length == 2)
        {
            int i0 = (int)Math.Floor((umin - cu) / m) - 1, i1 = (int)Math.Ceiling((umax - cu) / m) + 1;
            // brinja që zhvendoset deri te buza e një hapjeje: blloqet e atij rreshti ngushtohen aq
            double sign = dirs[1].Perp.Dot(u) > 0 ? 1 : -1; var alongV = trims.SelectMany(t => t.Moves).Select(x => x.To).ToList(); var alongU = Trims(pn, r, obstacles, 1).SelectMany(t => t.Moves).Select(x => x.To * sign).ToList();
            (double A, double B) Left(double a, List<double> ribs) { double b = a + blk; foreach (double t in ribs) if (t + rib / 2 > a + 1 && t - rib / 2 < b - 1) { if (t < (a + b) / 2) a = t + rib / 2; else b = t - rib / 2; } return (a, b); }
            for (int i = i0; i <= i1; i++) for (int j = j0; j <= j1; j++)
            {
                var (x0, x1) = Left(cu + i * m - blk / 2, alongU); var (y0, y1) = Left(cv + j * m - blk / 2, alongV);
                if (cut.Piece(x0, x1, y0, y1, blk / 2, blk / 2, blk * blk * MinPart) is not { } b) continue;
                list.Add(b.Poly); if (b.Whole && x1 - x0 > blk - 1 && y1 - y0 > blk - 1) put.Add((i, j));
            }
            return (list, put, u, cu, cv, true);
        }
        // një drejtim: shirit blloqesh nga mbështetja në mbështetje, i prerë sipas saj; brinjët shpërndarëse e ndajnë
        const double g = 50;
        // fusha drejtkëndëshe me një kanal: brinjët shpërndarëse në të njëjtën vijë në gjithë fushën, edhe te brinjët e prera
        var dist = pn.Whole is { } all ? DistBands(all.Box, u, r) : null;
        for (int j = j0; j <= j1; j++)
        {
            double y0 = cv + j * m - blk / 2, y1 = y0 + blk;
            // anash hapjes brinja është e dyfishtë: blloku ngushtohet sa një brinjë
            foreach (var t in trims.SelectMany(x => x.Twins.Select(q => q.Twin).Concat(x.Moves.Select(q => q.To))))
                if (t + rib / 2 > y0 + 1 && t - rib / 2 < y1 - 1) { if (t < (y0 + y1) / 2) y0 = t + rib / 2; else y1 = t - rib / 2; }
            if (y1 - y0 < 150) continue;
            // pjesët e shiritit: 2 = i lirë në gjithë gjerësinë, 1 = pjesërisht, 0 = i zënë
            int n = (int)Math.Ceiling((umax - umin + 400) / g); var st = new int[n + 1];
            for (int i = 0; i < n; i++)
            {
                int free = 0; for (int q = 0; q < 6; q++) if (cut.Free(u * (umin - 200 + (i + 0.5) * g) + v * (y0 + 1 + q * (y1 - y0 - 2) / 5))) free++;
                st[i] = free == 6 ? 2 : free > 0 ? 1 : 0;
            }
            for (int i = 0; i < n; i++)
            {
                if (st[i] == 0) continue;
                int e = i; while (st[e] != 0) e++;
                // bërthamat e lira; secila zgjatet te pjesët e prera deri te bërthama tjetër (kolona në mes të shiritit e ndan, gjysma secilës)
                var core = new List<(int A, int B)>();
                for (int q = i; q < e; q++) if (st[q] == 2) { int f = q; while (st[f] == 2) f++; if (f - q >= 6) core.Add((q, f)); q = f; }
                if (core.Count == 0) core.Add((i, e));
                for (int c = 0; c < core.Count; c++)
                {
                    double x0 = umin - 200 + (c == 0 ? i - 1 : (core[c - 1].B + core[c].A) / 2.0) * g, x1 = umin - 200 + (c == core.Count - 1 ? e + 1 : (core[c].B + core[c + 1].A) / 2.0) * g;
                    if (cut.Piece(x0, x1, y0, y1, 0, Math.Min(blk / 2, y1 - y0 - 1), 300 * blk * 0.5) is not { } b) continue;
                    var (p0, p1) = Across(b.Poly, u, v, (y0 + y1) / 2);
                    double len = p1 - p0; int nd = JoistDesign.DistRibs(len + 2 * rib); double wd = r.JoistPrecast ? rib : r.JoistDistWidth, piece = (len - nd * wd) / (nd + 1);
                    var bands = dist is null ? Enumerable.Range(1, nd).Select(q => (A: p0 + q * (piece + wd) - wd, B: p0 + q * (piece + wd))).ToList() : dist.Where(q => q.B > p0 && q.A < p1).ToList();
                    for (int q = 0; q <= bands.Count; q++)
                    {
                        double s0 = q == 0 ? x0 : bands[q - 1].B, s1 = q == bands.Count ? x1 : bands[q].A;
                        if (dist is not null && Math.Min(s1, p1) - Math.Max(s0, p0) < 150) continue;   // copa e vogël mes dy brinjëve derdhet e plotë
                        var part = Tidy(Footings.ClipPoly(b.Poly, new[] { u * s0 + v * (y0 - 10), u * s1 + v * (y0 - 10), u * s1 + v * (y1 + 10), u * s0 + v * (y1 + 10) }));
                        if (part.Count >= 3 && Math.Abs(Geo.Area(part)) > 1e4) list.Add(part);
                    }
                }
                i = e;
            }
        }
        return (list, put, u, cu, cv, false);

        // gjatësia e shiritit në mes të tij; kur mesi del jashtë pjesës së prerë, gjatësia e saj e plotë
        static (double A, double B) Across(List<P2> b, P2 u, P2 v, double y)
        {
            double lo = double.MaxValue, hi = double.MinValue;
            for (int i = 0; i < b.Count; i++)
            {
                var (p, q) = (b[i], b[(i + 1) % b.Count]); double a = p.Dot(v) - y, c = q.Dot(v) - y;
                if (a * c > 0 || Math.Abs(a - c) < 1e-9) continue;
                double x = (p + (q - p) * (a / (a - c))).Dot(u); lo = Math.Min(lo, x); hi = Math.Max(hi, x);
            }
            return hi - lo > 100 ? (lo, hi) : (b.Min(q => q.Dot(u)), b.Max(q => q.Dot(u)));
        }
    }

    /// <summary>Brezat e brinjëve shpërndarëse të një fushe drejtkëndëshe përgjatë <paramref name="u"/>: 1 për l = 4.5–6.5 m, 2 më tej, në largësi të barabarta.</summary>
    internal static List<(double A, double B)> DistBands(Box bx, P2 u, Urim r)
    {
        double half = Math.Abs(u.X) * bx.W / 2 + Math.Abs(u.Y) * bx.H / 2, c = bx.Center.Dot(u), rib = r.JoistRib, wd = r.JoistPrecast ? rib : r.JoistDistWidth; int nd = JoistDesign.DistRibs(2 * half);
        double piece = (2 * half - 2 * rib - nd * wd) / (nd + 1);
        return Enumerable.Range(1, nd).Select(i => (c - half + rib + i * (piece + wd) - wd, c - half + rib + i * (piece + wd))).ToList();
    }

    /// <summary>Kulmet e përsëritura (deri 2 mm) hiqen pas prerjes.</summary>
    static List<P2> Tidy(List<P2> p) => p.Count < 3 ? p : Geo.Clean(p, 2);

    /// <summary>Prerja e blloqeve të një paneli sipas trarëve, kolonave, mureve, hapjeve dhe skajit të soletës.</summary>
    sealed class BlockCut
    {
        readonly record struct Side(P2 A, P2 B, P2 N, bool AlongU, bool AlongV);
        readonly P2 _u, _v; readonly double _band; readonly PanelArea _area; readonly SlabEl _slab;
        readonly List<(IReadOnlyList<P2> Poly, Box Box, List<Side> Sides)> _obs = new();
        readonly List<Side> _edge;

        public BlockCut(Panel pn, P2 u, double band, IEnumerable<IReadOnlyList<P2>> obstacles)
        {
            _u = u; _v = u.Perp; _band = band; _area = pn.Area; _slab = pn.S;
            foreach (var o in obstacles) if (o.Count >= 3) _obs.Add((o, Geo.BoundsOf(o), Sides(o, false)));
            _edge = Sides(pn.S.Outer, true);
        }

        /// <summary>Brinjët me normalen nga ana e lirë; paralelet (≤ 1.5°) me brinjët e panelit shënohen.</summary>
        List<Side> Sides(IReadOnlyList<P2> p, bool inner)
        {
            double sg = (Geo.Area(p) > 0 ? -1 : 1) * (inner ? -1 : 1); var res = new List<Side>();
            for (int i = 0; i < p.Count; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Count]; if ((b - a).Len < 1) continue;
                var d = (b - a).Unit;
                res.Add(new Side(a, b, d.Perp * sg, Math.Abs(d.Cross(_u)) < 0.026, Math.Abs(d.Cross(_v)) < 0.026));
            }
            return res;
        }

        public bool Free(P2 q) => Geo.Inside(_slab.Outer, q) && !_obs.Any(o => o.Box.Contains(q) && Geo.Inside(o.Poly, q));

        /// <summary>
        /// Drejtkëndëshi [x0, x1] × [y0, y1] (sipas brinjëve) i prerë nga gjithçka që e prek; null kur mbetet pak. Prerja paralele me brinjët mban
        /// të paktën <paramref name="minU"/> / <paramref name="minV"/> të gjatësisë përkatëse (0 = pa kufi).
        /// </summary>
        public (List<P2> Poly, bool Whole)? Piece(double x0, double x1, double y0, double y1, double minU, double minV, double minArea)
        {
            P2 At(double x, double y) => _u * x + _v * y;
            var poly = new List<P2> { At(x0, y0), At(x1, y0), At(x1, y1), At(x0, y1) }; bool whole = true;
            // pikat e lira të këtij paneli: prerja që mban më shumë prej tyre është ajo e duhura (trau që kalon mes për mes blloqit ka dy anë)
            var own = new List<P2>(); int nx = Math.Clamp((int)((x1 - x0) / 60), 8, 150), ny = Math.Clamp((int)((y1 - y0) / 60), 8, 20);
            for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) { var q = At(x0 + (x1 - x0) * (i + 0.5) / nx, y0 + (y1 - y0) * (j + 0.5) / ny); if (_area.Contains(q) && Free(q)) own.Add(q); }
            if (own.Count == 0) return null;
            var bb = Geo.BoundsOf(poly).Inflate(_band + 5);
            var near = _obs.Where(o => o.Box.Overlaps(bb)).SelectMany(o => o.Sides).Concat(_edge).Where(s => Geo.BoundsOf(new[] { s.A, s.B }).Overlaps(bb)).ToList();
            for (int step = 0; near.Count > 0; step++)
            {
                var hit = near.Where(s => Touches(s, poly)).ToList();
                if (hit.Count == 0) break;
                if (step == 12) return null;
                (List<P2> P, double A, int N, Side S) best = (new(), 0, -1, default);
                foreach (var s in hit)
                {
                    var p = s.A + s.N * _band; var d = s.N.Perp * -1;   // ana e lirë majtas drejtimit d
                    var c = Footings.ClipPoly(poly, HalfPlane(p, d, bb));
                    double area = c.Count < 3 ? 0 : Math.Abs(Geo.Area(c));
                    if (area < minArea) continue;
                    int kept = own.Count(q => (q - p).Dot(s.N) >= 0);
                    if (kept > best.N || kept == best.N && area > best.A + 1) best = (c, area, kept, s);
                }
                if (best.N <= 0) return null;
                // ana paralele: sa mbetet nga gjerësia e plotë
                var at = best.S.A + best.S.N * _band; double u = at.Dot(_u), v = at.Dot(_v);
                if (best.S.AlongV && (best.S.N.Dot(_u) > 0 ? x1 - u : u - x0) < minU - 1) return null;
                if (best.S.AlongU && (best.S.N.Dot(_v) > 0 ? y1 - v : v - y0) < minV - 1) return null;
                poly = best.P; whole = false; var b0 = best.S.A + best.S.N * _band; own.RemoveAll(q => (q - b0).Dot(best.S.N) < 0);
            }
            poly = Tidy(poly);
            if (poly.Count < 3 || Math.Abs(Geo.Area(poly)) < minArea || Thin(poly)) return null;
            var m = Geo.Centroid(poly);
            if (!Free(m) || !_area.Contains(m)) return null;
            // pjesa e prerë rri e gjitha te ky panel (jo te rripi i plotë pranë tij ose nën një soletë tjetër)
            return !whole && poly.Any(q => { var d = m - q; return !Near(q + d * Math.Min(0.5, 150 / Math.Max(1, d.Len))); }) ? null : (poly, whole);
        }

        /// <summary>Pika brenda zonës së panelit, ose një qelizë larg saj.</summary>
        bool Near(P2 q)
        {
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (_area.Contains(q + new P2(i, j) * _area.G)) return true;
            return false;
        }

        /// <summary>
        /// Brinja prek pjesën: e pjerrëta kur i afrohet më shumë se brezi; paralelja vetëm kur hyn në të (blloku i plotë pranë traut
        /// mbetet i plotë, si te panelet drejtkëndëshe).
        /// </summary>
        bool Touches(Side s, List<P2> poly)
        {
            double tol = s.AlongU || s.AlongV ? -1 : _band - 1;
            // segmenti i prerë nga poligoni konveks i zmadhuar me tol
            double t0 = 0, t1 = 1; var d = s.B - s.A;
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i]; var e = poly[(i + 1) % poly.Count] - a; double l = e.Len; if (l < 1e-6) continue;
                var n = e.Perp * (1 / l);   // drejt brendësisë (poly CCW)
                double fa = (s.A - a).Dot(n) + tol, fd = d.Dot(n);
                if (Math.Abs(fd) < 1e-9) { if (fa < 0) return false; continue; }
                double t = -fa / fd; if (fd > 0) t0 = Math.Max(t0, t); else t1 = Math.Min(t1, t);
                if (t0 > t1) return false;
            }
            return true;
        }

        /// <summary>Gjysmërrafshi majtas vijës p + d·t, si drejtkëndësh CCW që mbulon kutinë.</summary>
        static P2[] HalfPlane(P2 p, P2 d, Box bb)
        {
            double L = 2 * (bb.W + bb.H) + (bb.Center - p).Len; var o = p + d * (bb.Center - p).Dot(d); var n = d.Perp;
            return new[] { o - d * L, o + d * L, o + d * L + n * L, o - d * L + n * L };
        }

        /// <summary>Gjerësia më e vogël e pjesës (konvekse) nën <see cref="MinCut"/>.</summary>
        static bool Thin(List<P2> p)
        {
            double min = double.MaxValue;
            for (int i = 0; i < p.Count; i++)
            {
                var e = p[(i + 1) % p.Count] - p[i]; if (e.Len < 1) continue;
                var n = e.Unit.Perp; double lo = p.Min(q => q.Dot(n)), hi = p.Max(q => q.Dot(n)); min = Math.Min(min, hi - lo);
            }
            return min < MinCut;
        }
    }
}
