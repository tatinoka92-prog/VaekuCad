using System.Collections.Concurrent;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;

namespace Vk.Core.Analysis;

/// <summary>
/// Trarët që nuk kanë forca nga analiza: momentet dhe prerja nga ngarkesat vertikale. Trarët e një kati punojnë si grilë (tra mbi tra, kolonat dhe
/// muret poshtë si mbështetje me ngurtësinë e tyre në përkulje), ngarkesa e soletës shkon te trau ose muri më i afërt, travetat në një drejtim e
/// çojnë te trarët që i mbajnë. 1.35·G + 1.5·Q, me Q në të gjitha fushat dhe në fushat një po, një jo. Tërmeti nuk hyn: ai del vetëm nga analiza;
/// prerja nga kapaciteti (EC8 5.4.2.2) llogaritet, se varet vetëm nga hekuri dhe G + ψ2·Q.
/// </summary>
internal static class BeamGravity
{
    /// <summary>Copa e traut ku ngarkesa merret e njëtrajtshme (mm) dhe qeliza e soletës.</summary>
    const double Bin = 125, Cell = 250;
    /// <summary>Ngurtësia në përdredhje pas plasaritjes, pjesë e asaj elastike.</summary>
    const double Torsion = 0.1;
    const double Stiff = 1e9;

    /// <summary>Trarët e zakonshëm pa As dhe pa forca (jo lidhësit dhe brinjët e themelit, që kanë llogaritjen e vet).</summary>
    static bool Wants(Element e) => e.Cat == Cat.Beam && e.Role.Length == 0 && e.Ground is null && e.B > 0 && e.H > 0 && e.Req is not { Beam: not null } && e.Req is not { AsTop.Length: 3, AsBot.Length: 3 };

    /// <summary>Vendos <see cref="Element.Gravity"/> te trarët pa forca; kthen sa morën vlerësim.</summary>
    public static int Apply(VkProject p, Urim r)
    {
        foreach (var e in p.Of(Cat.Beam)) e.Gravity = null; r = r.For(p.Info); if (!r.BeamFromLoads) return 0;
        var want = p.Elements.Where(Wants).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First()); if (want.Count == 0) return 0;
        if (p.GravityHeld) { foreach (var (id, e) in want) if (p.GravityForces?.GetValueOrDefault(id) is { } m) e.Gravity = ForceDesign.Beam(e, m, Mixes, 1, p.Info.CoverBeam, r, null, Weight); return want.Values.Count(e => e.Gravity is not null); }
        var b = new StructBuild(p, r, new StructOptions { Merge = r.AnalyticMerge, Ask = r.AnalyticAsk, Mesh = r.MeshStep, Cracked = r.CrackedE }).Lines(); var res = new ConcurrentDictionary<string, (MemberForces M, BeamDemand D)>();
        var planes = b.Planes.Where(x => x.Edges.Any(e => e.Beam && want.ContainsKey(e.Elem))).ToList(); if (planes.Count == 0) return 0; var g0 = Takedown.Of(p, r, 0); var g1 = Takedown.Of(p, r, 1);
        Parallel.ForEach(planes, pl => { foreach (var (id, m) in new Grid(p, r, b, pl, g0, g1).Run()) if (want.TryGetValue(id, out var e) && ForceDesign.Beam(e, m, Mixes, 1, p.Info.CoverBeam, r, null, Weight) is { } d) res.TryAdd(id, (m, d)); });
        foreach (var (id, x) in res) want[id].Gravity = x.D; p.GravityForces = res.ToDictionary(x => x.Key, x => x.Value.M); return res.Count;
    }

    /// <summary>
    /// Ul momentin e vlerësuar sipër te skajet ku shufrat nuk e ankorojnë dot, dhe e çon te hapësira: momenti i çdo rasti × K te faqja, ndryshimi bie drejt deri te
    /// mbështetja tjetër, prerja me të (ekuilibri mbahet). Te kolona dhe muri në drejtim të traut është rishpërndarja e EC2 5.5(4), δ ≥ 0.7, dhe plasaritja mbetet me
    /// momentin elastik; muri tërthor dhe trau nuk e pengojnë rrotullimin, atje ndryshon vetë skema (5.3.2.2(2)).
    /// </summary>
    public static void Ease(VkProject p, BeamLine ln, Urim r, IReadOnlyList<(int Span, bool Left, double K, bool Elastic, double Gain)> at)
    {
        if (p.GravityForces is not { } raw) return; r = r.For(p.Info); var of = new List<(Element E, MemberForces M, double[] S)>();
        foreach (var e in ln.Elements)
        {
            if (e.Gravity is null || !raw.TryGetValue(e.Id, out var m) || m.S.Length < 2) continue; double s0 = ln.SOf(e.P1), s1 = ln.SOf(e.P2), l = e.Path is { Count: > 2 } ? m.S.Max() : (e.P2 - e.P1).XY.Len; if (l < 1) continue; of.Add((e, m, m.S.Select(x => s0 + (s1 - s0) * x / l).ToArray()));
        }
        if (of.Count == 0 || at.Count == 0 && of.All(x => x.E.Gravity!.Eased.Count == 0)) return;
        // momenti i çdo rasti te faqja që lehtësohet
        double Face(double x, double inside, int c)
        {
            foreach (var (_, m, s) in of) for (int i = 0; i + 1 < s.Length; i += 2) if (Math.Min(s[i], s[i + 1]) - 1 <= x && Math.Max(s[i], s[i + 1]) + 1 >= x && ((s[i] + s[i + 1]) / 2 - x) * (inside - x) >= 0) return m.F[c][i * MemberForces.Comp + 4] + (m.F[c][(i + 1) * MemberForces.Comp + 4] - m.F[c][i * MemberForces.Comp + 4]) * (Math.Abs(s[i + 1] - s[i]) < 1 ? 0 : Math.Clamp((x - s[i]) / (s[i + 1] - s[i]), 0, 1));
            // faqja e murit të pjerrët mund të bjerë pak para fillimit të traut: vlera te skaji i tij
            return of.SelectMany(o => o.S.Select((s, i) => (D: Math.Abs(s - x), V: o.M.F[c][i * MemberForces.Comp + 4]))).MinBy(o => o.D).V;
        }
        var ends = at.Select(x => { var sp = ln.Spans[x.Span]; double a = x.Left ? sp.Face0 : sp.Face1, b = x.Left ? sp.Face1 : sp.Face0, back = x.Left ? sp.S0 : sp.S1; return (A: a, B: b, Back: back, x.K, x.Elastic, D: Enumerable.Range(0, Cases).Select(c => (1 - x.K) * Math.Max(0, -Face(a, b, c))).ToArray()); }).ToList();
        foreach (var (e, m, s) in of)
        {
            var f = m.F.Select(q => (double[])q.Clone()).ToList(); var hold = new bool[s.Length]; var eased = new List<(double, double, double)>();
            foreach (var x in ends)
            {
                double lo = Math.Min(x.Back, Math.Min(x.A, x.B)) - 1, hi = Math.Max(x.Back, Math.Max(x.A, x.B)) + 1; bool any = false;
                for (int i = 0; i + 1 < s.Length; i += 2)
                {
                    double mid = (s[i] + s[i + 1]) / 2; if (mid < lo || mid > hi) continue; any = true; double K(double q) => Math.Clamp(1 - (q - x.A) / (x.B - x.A), 0, 1); double k0 = K(s[i]), k1 = K(s[i + 1]), dx = (m.S[i + 1] - m.S[i]) / 1000;
                    for (int c = 0; c < Cases && c < f.Count; c++)
                    {
                        int a = i * MemberForces.Comp, b = (i + 1) * MemberForces.Comp; f[c][a + 4] += x.D[c] * k0; f[c][b + 4] += x.D[c] * k1; if (Math.Abs(dx) < 1e-6) continue;
                        // shenja e prerjes lexohet nga vetë forcat: V = ±dM/dx
                        double dv = x.D[c] * (k1 - k0) / dx * Sign(m, c); f[c][a + 2] += dv; f[c][b + 2] += dv;
                    }
                    if (x.Elastic) hold[i] = hold[i + 1] = true;
                }
                if (any) eased.Add((Math.Min(x.A, x.B), Math.Max(x.A, x.B), x.K));
            }
            if (ForceDesign.Beam(e, new MemberForces { S = m.S, F = f }, Mixes, 1, p.Info.CoverBeam, r, null, Weight) is not { } d || ForceDesign.Beam(e, m, Mixes, 1, p.Info.CoverBeam, r, null, Weight) is not { } was) continue;
            e.Gravity = d.With(eased, d.Mq.Select((q, i) => hold[i] && was.Mq[i] < 0 ? Math.Min(q, was.Mq[i]) : q).ToArray());
        }
        foreach (var sp in ln.Spans) if (sp.Req.Est && ForceDesign.Span(ln, sp, true) is { } q) sp.Req = q;
    }

    static int Sign(MemberForces m, int c)
    {
        double sum = 0; var v = m.F[c]; for (int i = 0; i + 1 < m.S.Length; i += 2) { int a = i * MemberForces.Comp, b = (i + 1) * MemberForces.Comp; sum += (v[a + 2] + v[b + 2]) * (v[b + 4] - v[a + 4]) * Math.Sign(m.S[i + 1] - m.S[i]); } return sum < 0 ? -1 : 1;
    }

    /// <summary>Rasti i peshës vetjake të strukturës (pa shtresat dhe parapetet) dhe sa raste ka gjithsej.</summary>
    const int Weight = 4, Cases = 5;
    /// <summary>Rastet: G, Q te fushat çift, Q te fushat tek, ψ2·Q, pesha vetjake.</summary>
    static readonly List<MidasForces.Mix> Mixes = new()
    {
        new("1.35·G + 1.5·Q", false, new[] { 1.35, 1.5, 1.5, 0, 0 }, new double[Cases]), new("1.35·G + 1.5·Q (një po)", false, new[] { 1.35, 1.5, 0, 0, 0 }, new double[Cases]),
        new("1.35·G + 1.5·Q (një jo)", false, new[] { 1.35, 0, 1.5, 0, 0 }, new double[Cases]), new("G + ψ2·Q", true, new[] { 1.0, 0, 0, 1, 0 }, new double[Cases]),
    };

    /// <summary>Një copë trau mes dy nyjeve: ngarkesa (kN) e çdo pjese, për çdo rast.</summary>
    sealed class Bar
    {
        public int A, B; public string Elem = ""; public Element E = null!; public P2 Pa, Pb; public double L; public double[][] P = null!; public double Ei, Gj; public double[,] F = null!;
        public int N => P[0].Length;
        public void Add(int c, double t, double kn) => P[c][Math.Clamp((int)(t * N), 0, N - 1)] += kn;
    }
    readonly record struct Load(double G, double Q, double Psi, bool Odd, double Own = 0);
    /// <summary>Ku shkon ngarkesa: trau, ose një mur/kolonë që e çon poshtë.</summary>
    readonly record struct Line(P2 A, P2 B, Bar? Bar);

    sealed class Grid
    {
        readonly VkProject _p; readonly Urim _r; readonly StructBuild _b; readonly StructBuild.Plane _pl; readonly Dictionary<string, double> _g0, _g1;
        readonly List<Bar> _bars = new(); readonly List<Line> _lines = new(); readonly Dictionary<int, (int Root, P2 D)> _n = new(); LoadPlan? _plan; readonly List<LoadItem> _zones = new(); readonly List<Func<P2, bool>> _under = new();
        public Grid(VkProject p, Urim r, StructBuild b, StructBuild.Plane pl, Dictionary<string, double> g0, Dictionary<string, double> g1) { _p = p; _r = r; _b = b; _pl = pl; _g0 = g0; _g1 = g1; }

        public Dictionary<string, MemberForces> Run()
        {
            var el = _p.Of(Cat.Beam).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
            foreach (var (a, b, id, beam) in _pl.Edges)
            {
                P2 x = _b.At(a), y = _b.At(b); double l = (y - x).Len; if (!beam || !el.TryGetValue(id, out var e)) { _lines.Add(new(x, y, null)); continue; } if (l < 1) continue;
                double w = e.B / 1000, h = e.H / 1000, s = Math.Min(w, h), t = Math.Max(w, h), j = t * s * s * s * (1.0 / 3 - 0.21 * s / t * (1 - s * s * s * s / (12 * t * t * t * t))), ec = Ec(e);
                var bar = new Bar { A = a, B = b, Elem = id, E = e, Pa = x, Pb = y, L = l / 1000, P = Enumerable.Range(0, Cases).Select(_ => new double[Math.Max(1, (int)Math.Ceiling(l / Bin))]).ToArray(), Ei = ec * w * h * h * h / 12, Gj = ec / 2.4 * j * Torsion };
                _bars.Add(bar); _lines.Add(new(x, y, bar));
            }
            var res = new Dictionary<string, MemberForces>(); if (_bars.Count == 0) return res; Roots(); var sup = Supports(); Loads(); if (!Solve(sup, out var u, out var held)) return res;
            foreach (var g in _bars.GroupBy(x => x.Elem)) if (g.All(x => held.Contains(_n[x.A].Root)) && Forces(g.First().E, g.ToList(), u) is { } m) res[g.Key] = m; return res;
        }

        double Ec(Element e) => StructModel.Ecm(_r.ClassOf(e)) * 1000;

        // ============================================================= nyjet dhe mbështetjet

        /// <summary>Lidhjet e ngurta: skaji i traut lëviz bashkë me nyjen e mbështetjes.</summary>
        void Roots()
        {
            foreach (var x in _bars) { _n.TryAdd(x.A, (x.A, default)); _n.TryAdd(x.B, (x.B, default)); }
            foreach (var l in _pl.Links.Links.Where(l => l.Kind == LinkKind.Rigid && l.Cat == Cat.Beam))
            {
                int m = _b.PtOf(l.Node), s = _b.PtOf(l.Axis); if (m == s || !_n.ContainsKey(s)) continue; _n.TryAdd(m, (m, default)); int a = _n[m].Root, b = _n[s].Root; if (a == b) continue;
                foreach (int k in _n.Keys.Where(k => _n[k].Root == b).ToList()) _n[k] = (a, _b.At(k) - _b.At(a));
            }
        }

        /// <summary>Kolonat dhe muret poshtë: pika, sa e mban rrotullimin (kNm/rad rreth X, XY, Y).</summary>
        List<(int Pt, double X, double XY, double Y)> Supports()
        {
            var res = new List<(int, double, double, double)>(); double z = _pl.Z;
            foreach (var (e, pt, z0, z1) in _b.ColumnLines)
            {
                if (z0 > z + 1 || z1 < z - 1 || !_b.Has(_pl, e) && !_pl.Extra) continue; bool below = z0 < z - 300; if (!below && !_b.ColumnLines.Any(c => c.Pt == pt && c.Z0 < z - 300 && c.Z1 >= z - 1)) continue;
                double h = Math.Clamp(z1 - z0, 1000, 6000) / 1000 * (z0 < z - 300 && z1 > z + 300 ? 0.5 : 1), k = 4 * Ec(e) / h; var (ix, ixy, iy) = Inertia(PlanEl(e));
                var o = PlanEl(e); if (below) _under.Add(q => Geo.Inside(o, q)); if (_n.ContainsKey(pt)) res.Add((pt, k * ix, -k * ixy, k * iy)); _lines.Add(new(_b.At(pt), _b.At(pt), null));
            }
            foreach (var (e, chain, z0, z1, _) in _b.WallLines)
            {
                if (z0 > z - 300 || z1 < z - 1) continue; P2 d = (_b.At(chain[^1]) - _b.At(chain[0])).Unit; double h = Math.Clamp(z1 - z0, 1000, 6000) / 1000, soft = 4 * Ec(e) * Math.Pow(e.B / 1000, 3) / 12 / h, hard = 1e7;
                foreach (var (i, j) in chain.Zip(chain.Skip(1))) { P2 a = _b.At(i), c = _b.At(j); double t = e.B / 2 + 5; _under.Add(q => Geo.DistToSeg(q, a, c) <= t); }
                // rreth vijës së murit është i butë (përkulje jashtë planit), pingul me të i ngurtë
                foreach (int pt in chain.Where(_n.ContainsKey)) res.Add((pt, soft * d.X * d.X + hard * d.Y * d.Y, (soft - hard) * d.X * d.Y, soft * d.Y * d.Y + hard * d.X * d.X));
            }
            return res;
        }
        /// <summary>Pika brenda kolonës ose murit që mban katin nga poshtë.</summary>
        bool Within(P2 q) => _under.Any(f => f(q));
        static List<P2> PlanEl(Element e) => Edit.PlanEl.Outline(e);
        /// <summary>∫y², ∫xy, ∫x² (m⁴) rreth qendrës.</summary>
        static (double X, double XY, double Y) Inertia(List<P2> o)
        {
            var c = Geo.Centroid(o); double x = 0, y = 0, xy = 0; int n = o.Count; double sg = Math.Sign(Geo.Area(o));
            for (int i = 0; i < n; i++) { P2 a = (o[i] - c) / 1000, b = (o[(i + 1) % n] - c) / 1000; double k = a.Cross(b) * sg; x += k * (a.Y * a.Y + a.Y * b.Y + b.Y * b.Y) / 12; y += k * (a.X * a.X + a.X * b.X + b.X * b.X) / 12; xy += k * (a.X * b.Y + 2 * a.X * a.Y + 2 * b.X * b.Y + b.X * a.Y) / 24; }
            return (x, xy, y);
        }

        // ============================================================= ngarkesat

        void Put(P2 q, in Load l, P2 rib = default)
        {
            if (rib.Len > 0.5) { Along(q, l, rib); return; }
            var near = Near(q); double min = double.MaxValue; int same = 0; Span<double> d = stackalloc double[near.Length]; for (int i = 0; i < d.Length; i++) { d[i] = Geo.DistToSeg(q, _lines[near[i]].A, _lines[near[i]].B); min = Math.Min(min, d[i]); }
            for (int i = 0; i < d.Length; i++) if (d[i] <= min + 1) same++; for (int i = 0; i < d.Length; i++) if (d[i] <= min + 1) Give(_lines[near[i]], q, l, 1.0 / same);
        }
        readonly Dictionary<(int, int), int[]> _near = new();
        /// <summary>Vijat që mund të jenë më të afërtat për një pikë: për çdo kuti 1.5 m mbahen vetëm ato (asnjë tjetër s'mund të jetë më afër).</summary>
        int[] Near(P2 q)
        {
            const double box = 1500; var k = ((int)Math.Floor(q.X / box), (int)Math.Floor(q.Y / box)); if (_near.TryGetValue(k, out var res)) return res;
            var c = new P2((k.Item1 + 0.5) * box, (k.Item2 + 0.5) * box); var d = _lines.Select(x => Geo.DistToSeg(c, x.A, x.B)).ToArray(); double far = d.Min() + box * 1.4143 + 2; return _near[k] = Enumerable.Range(0, d.Length).Where(i => d[i] <= far).ToArray();
        }
        static void Give(in Line x, P2 q, in Load l, double k)
        {
            if (x.Bar is not { } b) return; P2 v = x.B - x.A; double t = Math.Clamp((q - x.A).Dot(v) / Math.Max(1, v.Dot(v)), 0, 1); b.Add(0, t, l.G * k); b.Add(l.Odd ? 2 : 1, t, l.Q * k); b.Add(3, t, l.Q * l.Psi * k); b.Add(Weight, t, l.Own * k);
        }
        void Along(P2 q, in Load l, P2 u)
        {
            (double T, Line X)? f = null, g = null;
            foreach (var x in _lines)
            {
                P2 w = x.B - x.A; double den = u.Cross(w); if (Math.Abs(den) < 0.05 * w.Len || w.Len < 1) continue; double t = (x.A - q).Cross(w) / den, m = (x.A - q).Cross(u) / den; if (m < -1e-6 || m > 1 + 1e-6) continue;
                if (t >= 0 && (f is null || t < f.Value.T)) f = (t, x); if (t < 0 && (g is null || t > g.Value.T)) g = (t, x);
            }
            if (f is { } a && g is { } b) { double s = a.T - b.T; Give(a.X, q + u * a.T, l, -b.T / s); Give(b.X, q + u * b.T, l, a.T / s); } else if ((f ?? g) is { } o) Give(o.X, q + u * o.T, l, 1); else Put(q, l);
        }

        static LoadField? FieldOf(StructBuild.Plane pl, LoadPlan plan, P2 q) { var o = pl.Back(q); return plan.FieldAt(o) ?? plan.Fields.MinBy(f => (f.At - o).Len - f.R); }
        /// <summary>Shtresat dhe e përkohshmja te një pikë (kN/m²), me zonat e vizatuara.</summary>
        Load At(LoadField f, P2 q)
        {
            var z = _zones.Count == 0 ? null : _zones.LastOrDefault(l => Geo.Inside(l.Pts, _pl.Back(q))); var u = z is { Use.Length: > 0 } ? Analysis.Loads.Use(z.Use) : f.Use;
            return new(z?.G ?? f.G2, z is null ? f.Q : z.Q ?? (z.Use.Length > 0 ? u.Of(_r) : f.Q), u.Psi2, Odd(f));
        }
        readonly Dictionary<LoadField, bool> _odd = new();
        /// <summary>Fushat si shahu: sipas akseve ku bie mesi i fushës.</summary>
        bool Odd(LoadField f)
        {
            if (_odd.TryGetValue(f, out bool o)) return o; int n = 0; foreach (var g in _p.Grids) { P2 a = g.A, v = (g.B - a).Unit; if (Math.Abs(v.Y) > Math.Abs(v.X) ? v.Y < 0 : v.X < 0) v = v * -1; if (v.Cross(f.At - a) > 0) n++; } return _odd[f] = n % 2 == 1;
        }

        void Loads()
        {
            var home = _pl.Host ?? _pl; if (home.Floor is { } fl)      // fundi i pishinës merr ngarkesat nga plani i katit të vet
            {
                var lv = home.Lv.Level; var at = fl.Levels.Contains(lv) ? lv : fl.Levels.FirstOrDefault(l => Math.Abs(l.Elev - lv.Elev) < 1) ?? fl.Levels[0]; _plan = LoadPlan.Of(_p, fl, at, _r, 0); _zones.AddRange(Analysis.Loads.On(_p, at.Id).Where(l => l.Kind == LoadKinds.Zone && l.Pts.Count >= 3));
            }
            if (_plan is { Fields.Count: > 0 } plan)
            {
                foreach (var s in _pl.Slabs) Slab(s, plan);
                if (_pl.Host is null) foreach (var f in plan.Fields.Where(f => f.Slab.Kind == SlabKind.Ramp)) Ramp(f);
                if (_pl.Host is null) foreach (var it in plan.Items)
                {
                    void One(P2 q, double k) => Put(_pl.To(q), new(it.G * k, it.Q * k, 0.3, FieldOf(_pl, plan, _pl.To(q)) is { } f && Odd(f))); var pts = it.Item.Pts; if (it.Item.Kind == LoadKinds.Point) { if (pts.Count > 0) One(pts[0], 1); continue; }
                    for (int i = 1; i < pts.Count; i++) { var v = pts[i] - pts[i - 1]; int n = Math.Max(1, (int)Math.Ceiling(v.Len / 200)); for (int j = 0; j < n; j++) One(pts[i - 1] + v * ((j + 0.5) / n), v.Len / n / 1000); }
                }
            }
            Own(); Stairs(); Planted();
        }

        void Slab(PlanSheet.SlabEl s, LoadPlan plan)
        {
            var bb = Geo.BoundsOf(s.Outer); double area = Math.Abs(Geo.Area(s.Outer)); int nx = Math.Max(1, (int)Math.Ceiling(bb.W / Cell)), ny = Math.Max(1, (int)Math.Ceiling(bb.H / Cell)); double gx = bb.W / nx, gy = bb.H / ny, a = gx * gy / 1e6;
            var over = _pl.Slabs.Where(o => o != s && Math.Abs(Geo.Area(o.Outer)) < area && Geo.BoundsOf(o.Outer).Overlaps(bb)).ToList();
            for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++)
                {
                    var q = new P2(bb.MinX + (i + 0.5) * gx, bb.MinY + (j + 0.5) * gy); if (!Geo.Inside(s.Outer, q) || s.Holes.Any(h => Geo.Inside(h, q)) || over.Any(o => Geo.Inside(o.Outer, q)) || StructLoads.Own(FieldOf(_pl, plan, q), _pl, plan, q, s) is not { } f) continue;
                    var l = At(f, q); Put(q, new((f.G1 + l.G) * a, l.Q * a, l.Psi, l.Odd, f.G1 * a), f.Rib.Len < 0.5 ? default : (_pl.To(f.At + f.Rib * 1000) - _pl.To(f.At)).Unit);
                }
            // parapeti i ballkonit te skaji i lirë
            if (_r.SlabEdgeG <= 0 || !plan.Fields.Any(f => f.Tip)) return; for (int i = 0; i < s.Outer.Count; i++)
            {
                P2 x = s.Outer[i], v = s.Outer[(i + 1) % s.Outer.Count] - x; int n = Math.Max(1, (int)Math.Ceiling(v.Len / 250)); var inn = v.Unit.Perp * (Geo.Area(s.Outer) > 0 ? 100 : -100);
                for (int k = 0; k < n; k++) { var q = x + v * ((k + 0.5) / n); if (plan.FieldAt(_pl.Back(q + inn)) is { Tip: true } f && _lines.All(l => Geo.DistToSeg(q, l.A, l.B) > 300)) Put(q, new(_r.SlabEdgeG * v.Len / n / 1000, 0, 0, Odd(f))); }
            }
        }

        void Ramp(LoadField d)
        {
            var s = d.Slab; double lo = double.IsNaN(s.ZLow) ? s.Z : s.ZLow, k = d.Clear > 0 ? d.Gross / d.Clear : 1; var ds = s.Outer.Select(q => q.Dot(s.Down)).ToList(); double d0 = ds.Min(), d1 = ds.Max();
            foreach (var c in d.Area.Cells) { double a = d.Area.G * d.Area.G / 1e6 * k, z = s.Z - (s.Z - lo) * (d1 - d0 < 1 ? 0.5 : (c.Dot(s.Down) - d0) / (d1 - d0)); if (Math.Abs(z - _pl.Z) <= 600) Put(_pl.To(c), new((d.G1 + d.G2) * a, d.Q * a, d.Use.Psi2, Odd(d), d.G1 * a)); }
        }

        /// <summary>Pesha e traut pa pjesën që e zë soleta; kur soleta mbaron te faqja e tij, trau mban edhe shtresat dhe ngarkesën mbi vete.</summary>
        void Own()
        {
            foreach (var x in _bars)
            {
                P2 v = x.Pb - x.Pa, n = v.Unit.Perp; double len = x.L / x.N; for (int i = 0; i < x.N; i++)
                {
                    double t = (i + 0.5) / x.N, w = 25 * x.E.B * x.E.H / 1e6; var q = x.Pa + v * t; x.Add(0, t, w * len); x.Add(Weight, t, w * len); if (_plan is not { Fields.Count: > 0 } plan) continue;
                    bool On(P2 k) => _pl.Slabs.Any(s => Geo.Inside(s.Outer, k) && !s.Holes.Any(h => Geo.Inside(h, k))); if (On(q)) { if (FieldOf(_pl, plan, q) is { } f) { double less = -Math.Min(w, f.G1 * x.E.B / 1000) * len; x.Add(0, t, less); x.Add(Weight, t, less); } continue; }
                    foreach (int sd in new[] { -1, 1 }) { var k = q + n * (sd * (x.E.B / 2 + 150)); if (!On(k) || FieldOf(_pl, plan, k) is not { } f) continue; var l = At(f, k); double b = x.E.B / 2000 * len; x.Add(0, t, l.G * b); x.Add(l.Odd ? 2 : 1, t, l.Q * b); x.Add(3, t, l.Q * l.Psi * b); }
                }
            }
        }

        void Stairs()
        {
            foreach (var e in _p.Of(Cat.Stair).Concat(_p.Of(Cat.Slab).Where(s => _pl.Extra && !_b.Planes.Any(x => x.Slabs.Any(y => y.Id == s.Id)))).Where(e => e.Outline.Count >= 3))
            {
                double a = Math.Abs(Geo.Area(e.Outline.Select(q => q.XY).ToList())) / 1e6, g = (25 * ((e.B > 0 ? e.B : 180) * (e.Steps > 0 ? 1.18 : 1) + (e.Steps > 0 ? 85 : 0)) / 1000 + _r.StairFinish) * a, w0 = g - _r.StairFinish * a, q0 = _r.StairLive * a;
                bool run = e.Cat == Cat.Stair && (e.P2.XY - e.P1.XY).Len > 300; var at = run ? new[] { e.P1, e.P2 } : e.Outline.ToArray();
                foreach (var q in at.Where(q => Math.Abs(q.Z - _pl.Z) <= 600))
                {
                    var side = run ? (e.P2.XY - e.P1.XY).Unit.Perp : default; double w = run ? a * 1e6 / (e.P2.XY - e.P1.XY).Len : 0; int n = run ? Math.Max(1, (int)Math.Round(w / 250)) : 1;
                    for (int i = 0; i < n; i++) { var k = q.XY + side * (w * ((i + 0.5) / n - 0.5)); if (_lines.Any(l => Geo.DistToSeg(k, l.A, l.B) < 2000)) Put(k, new(g / at.Length / n, q0 / at.Length / n, 0.3, false, w0 / at.Length / n)); }
                }
            }
        }

        /// <summary>Kolona ose muri që mbillet mbi trarët e këtij kati: N nga katet sipër (G dhe Q sipas sipërfaqes së ndikimit).</summary>
        void Planted()
        {
            double z = _pl.Z, bare = _plan is { Fields.Count: > 0 } lp ? lp.Fields.Average(f => f.G1 / Math.Max(0.1, f.G1 + f.G2)) : 0.7; var legs = _b.ColumnLines.Where(c => c.Z0 < z - 300 && c.Z1 >= z - 1).Select(c => _b.At(c.Pt)).ToList(); var low = _b.WallLines.Where(w => w.Z0 < z - 300 && w.Z1 >= z - 1).SelectMany(w => w.Chain.Zip(w.Chain.Skip(1))).Select(x => (A: _b.At(x.First), B: _b.At(x.Second))).ToList();
            bool Held(P2 q) => legs.Any(c => (c - q).Len < 300) || low.Any(w => Geo.DistToSeg(q, w.A, w.B) < 300);
            void Rest(Element e, P2 q, double k) { if (!Held(q)) { double g = _g0.GetValueOrDefault(e.Id), n = _g1.GetValueOrDefault(e.Id); if (g > 0 && _lines.Any(l => l.Bar is not null && Geo.DistToSeg(q, l.A, l.B) < 1500)) Put(q, new(g * k, Math.Max(0, n - g) * k, 0.3, false, g * bare * k)); } }
            foreach (var c in _b.ColumnLines.Where(c => Math.Abs(c.Z0 - z) <= 300 && (_b.Has(_pl, c.E) || _pl.Extra))) Rest(c.E, _b.At(c.Pt), 1);
            foreach (var w in _b.WallLines.Where(w => Math.Abs(w.Z0 - z) <= 300 && (_b.Has(_pl, w.E) || _pl.Extra)))
            {
                double len = w.Chain.Zip(w.Chain.Skip(1)).Sum(x => (_b.At(x.First) - _b.At(x.Second)).Len); if (len < 1) continue;
                foreach (var (i, j) in w.Chain.Zip(w.Chain.Skip(1))) { P2 a = _b.At(i), v = _b.At(j) - a; int n = Math.Max(1, (int)Math.Ceiling(v.Len / 250)); for (int k = 0; k < n; k++) Rest(w.E, a + v * ((k + 0.5) / n), v.Len / n / len); }
            }
        }

        // ============================================================= zgjidhja

        /// <summary>Nga lëvizja e nyjes kryesore (w lart, θx, θy) te ajo e skajit: w, rrotullimi që përkul traun dhe ai që e përdredh.</summary>
        double[,] Turn(int pt, P2 u) { var d = _n[pt].D / 1000; return new[,] { { 1, d.Y, -d.X }, { 0, u.Y, -u.X }, { 0, u.X, u.Y } }; }

        /// <summary>Forcat te skajet e copës me skaje të inkastruara, si ngarkesa nyjesh (w1, φ1, w2, φ2); P poshtë.</summary>
        static double[] Fixed(Bar b, int c)
        {
            var f = new double[4]; double l = b.L; for (int i = 0; i < b.N; i++) { double p = b.P[c][i]; if (p == 0) continue; double a = (i + 0.5) / b.N * l, o = l - a; f[0] -= p * o * o * (3 * a + o) / (l * l * l); f[1] -= p * a * o * o / (l * l); f[2] -= p * a * a * (a + 3 * o) / (l * l * l); f[3] += p * a * a * o / (l * l); } return f;
        }
        static double[,] Stiffness(Bar b)
        {
            double l = b.L, k = b.Ei / (l * l * l), t = b.Gj / l; var m = new double[6, 6]; void S(int i, int j, double v) { m[i, j] = v; m[j, i] = v; }
            // renditja: w1, φ1, τ1, w2, φ2, τ2
            S(0, 0, 12 * k); S(0, 1, 6 * k * l); S(0, 3, -12 * k); S(0, 4, 6 * k * l); S(1, 1, 4 * k * l * l); S(1, 3, -6 * k * l); S(1, 4, 2 * k * l * l); S(3, 3, 12 * k); S(3, 4, -6 * k * l); S(4, 4, 4 * k * l * l); S(2, 2, t); S(2, 5, -t); S(5, 5, t); return m;
        }

        bool Solve(List<(int Pt, double X, double XY, double Y)> sup, out Dictionary<int, double[,]> u, out HashSet<int> held)
        {
            u = new(); held = new(); var roots = _n.Values.Select(x => x.Root).Distinct().ToList(); if (roots.Count == 0 || sup.Count == 0) return false;
            // pjesët e lidhura me të paktën një mbështetje
            var next = _bars.SelectMany(b => new[] { (A: _n[b.A].Root, B: _n[b.B].Root), (A: _n[b.B].Root, B: _n[b.A].Root) }).ToLookup(x => x.A, x => x.B); var todo = new Stack<int>(sup.Select(s => _n[s.Pt].Root).Distinct()); while (todo.Count > 0) { int k = todo.Pop(); if (held.Add(k)) foreach (int o in next[k]) todo.Push(o); }
            var ok = held; var bb = Geo.BoundsOf(roots.Select(_b.At).ToList()); roots = roots.Where(ok.Contains).OrderBy(k => bb.W >= bb.H ? _b.At(k).X : _b.At(k).Y).ThenBy(k => bb.W >= bb.H ? _b.At(k).Y : _b.At(k).X).ToList(); var ix = roots.Select((k, i) => (k, i)).ToDictionary(x => x.k, x => x.i); int n = roots.Count * 3;
            var bars = _bars.Where(b => ok.Contains(_n[b.A].Root)).ToList(); var first = Enumerable.Range(0, n).ToArray();
            foreach (var b in bars) { int i = ix[_n[b.A].Root] * 3, j = ix[_n[b.B].Root] * 3, lo = Math.Min(i, j), hi = Math.Max(i, j); for (int k = 0; k < 3; k++) { first[hi + k] = Math.Min(first[hi + k], lo); first[lo + k] = Math.Min(first[lo + k], lo); } } for (int i = 0; i < n; i++) first[i] = Math.Min(first[i], i / 3 * 3);
            var a = new double[n][]; for (int i = 0; i < n; i++) a[i] = new double[i - first[i] + 1]; void Add(int i, int j, double v) { if (i >= j) a[i][j - first[i]] += v; } var f = new double[Cases][]; for (int c = 0; c < Cases; c++) f[c] = new double[n];
            foreach (var b in bars)
            {
                P2 d = (b.Pb - b.Pa).Unit; var t = new double[6, 6]; var (ta, tb) = (Turn(b.A, d), Turn(b.B, d)); for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) { t[i, j] = ta[i, j]; t[i + 3, j + 3] = tb[i, j]; }
                var s = Stiffness(b); var id = new int[6]; for (int k = 0; k < 3; k++) { id[k] = ix[_n[b.A].Root] * 3 + k; id[k + 3] = ix[_n[b.B].Root] * 3 + k; }
                for (int i = 0; i < 6; i++) for (int j = 0; j < 6; j++) { double v = 0; for (int k = 0; k < 6; k++) { if (t[k, i] == 0) continue; double w = 0; for (int m = 0; m < 6; m++) w += s[k, m] * t[m, j]; v += t[k, i] * w; } if (v != 0) Add(id[i], id[j], v); }
                for (int c = 0; c < Cases; c++) { var q = Fixed(b, c); for (int i = 0; i < 6; i++) f[c][id[i]] += t[0, i] * q[0] + t[1, i] * q[1] + t[3, i] * q[2] + t[4, i] * q[3]; }
            }
            foreach (var (pt, x, xy, y) in sup)
            {
                int i = ix[_n[pt].Root] * 3; var d = _n[pt].D / 1000; double[] w = { 1, d.Y, -d.X }; for (int k = 0; k < 3; k++) for (int m = 0; m < 3; m++) Add(i + k, i + m, Stiff * w[k] * w[m]); Add(i + 1, i + 1, x); Add(i + 2, i + 1, xy); Add(i + 1, i + 2, xy); Add(i + 2, i + 2, y);
            }
            for (int i = 0; i < n; i++) Add(i, i, 1e-3);       // trau që mbahet vetëm nga përdredhja e tij
            for (int i = 0; i < n; i++)
            {
                for (int j = first[i]; j <= i; j++) { double v = a[i][j - first[i]]; for (int k = Math.Max(first[i], first[j]); k < j; k++) v -= a[i][k - first[i]] * a[j][k - first[j]]; if (i == j) { if (v <= 0) return false; a[i][j - first[i]] = Math.Sqrt(v); } else a[i][j - first[i]] = v / a[j][j - first[j]]; }
            }
            foreach (int k in roots) u[k] = new double[Cases, 3]; for (int c = 0; c < Cases; c++)
            {
                var x = f[c]; for (int i = 0; i < n; i++) { for (int k = first[i]; k < i; k++) x[i] -= a[i][k - first[i]] * x[k]; x[i] /= a[i][^1]; }
                for (int i = n - 1; i >= 0; i--) { x[i] /= a[i][^1]; for (int k = first[i]; k < i; k++) x[k] -= a[i][k - first[i]] * x[i]; } for (int i = 0; i < n; i++) u[roots[i / 3]][c, i % 3] = x[i];
            }
            return true;
        }

        /// <summary>Prerja, përdredhja dhe momenti (pozitiv kur tërhiqet poshtë) përgjatë elementit, dy vlera për çdo copë.</summary>
        MemberForces? Forces(Element e, List<Bar> bars, Dictionary<int, double[,]> u)
        {
            var cur = CurveAxis.Of(e); P2 o = e.P1.XY, dir = (e.P2.XY - o).Unit; double S(P2 q) => cur?.Local(q).X ?? (q - o).Dot(dir); var res = new List<(double S0, double S1, double[][] F0, double[][] F1)>();
            foreach (var b in bars)
            {
                // copa e shkurtër brenda murit ose kolonës: çifti i forcave atje nuk është prerje e traut
                bool inside = b.L < 0.6 && Within(b.Pa) && Within(b.Pb);
                P2 d = (b.Pb - b.Pa).Unit; double sa = S(b.Pa), sb = S(b.Pb); bool rev = sa > sb; var k = Stiffness(b); var (ta, tb) = (Turn(b.A, d), Turn(b.B, d)); int n = b.N; var v = new double[Cases, 2 * n]; var m = new double[Cases, 2 * n]; var t = new double[Cases]; double w = b.L / n;
                for (int c = 0; c < Cases; c++)
                {
                    var x = new double[6]; for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) { x[i] += ta[i, j] * u[_n[b.A].Root][c, j]; x[i + 3] += tb[i, j] * u[_n[b.B].Root][c, j]; }
                    var q = Fixed(b, c); double At(int i) { double s = 0; for (int j = 0; j < 6; j++) s += k[i, j] * x[j]; return s; } double vv = At(0) - q[0], mm = -(At(1) - q[1]); t[c] = Math.Abs(At(2));
                    for (int i = 0; i < n; i++) { double p = b.P[c][i]; v[c, 2 * i] = vv; m[c, 2 * i] = mm; mm += vv * w - p * w / 2; vv -= p; v[c, 2 * i + 1] = vv; m[c, 2 * i + 1] = mm; }
                }
                for (int i = 0; i < n; i++)
                {
                    double[][] F(int j) => Enumerable.Range(0, Cases).Select(c => new[] { 0, 0, inside ? 0 : rev ? -v[c, j] : v[c, j], inside ? 0 : t[c], m[c, j], 0 }).ToArray(); double s0 = sa + (sb - sa) * i / n, s1 = sa + (sb - sa) * (i + 1) / n; if (rev) res.Add((s1, s0, F(2 * i + 1), F(2 * i))); else res.Add((s0, s1, F(2 * i), F(2 * i + 1)));
                }
            }
            if (res.Count == 0) return null; res = res.OrderBy(x => x.S0).ToList(); return new MemberForces { S = res.SelectMany(x => new[] { x.S0, x.S1 }).ToArray(), F = Enumerable.Range(0, Cases).Select(c => res.SelectMany(x => x.F0[c].Concat(x.F1[c])).ToArray()).ToList() };
        }
    }
}
