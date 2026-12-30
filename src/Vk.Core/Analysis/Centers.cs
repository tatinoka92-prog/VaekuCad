using System.Collections.Concurrent;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>Qendrat e një kati: masa (CM), ngurtësia (CR), ekscentriciteti mes tyre dhe rregulli i EC8 4.2.3.2(6).</summary>
/// <param name="W">Pesha sizmike G + ψ2·Q e katit (kN).</param>
/// <param name="Cr">Pika ku forca horizontale e katit nuk e përdredh; null kur kati nuk ka çfarë ta mbajë.</param>
/// <param name="Ls">Rrezja e inercisë e masës në plan; <paramref name="Rx"/>, <paramref name="Ry"/> rrezet e përdredhjes (mm).</param>
public sealed record FloorCenter(Level Level, double Z, double W, P2 Cm, P2? Cr, double Ls, double Rx, double Ry, double Lx, double Ly)
{
    public const double Limit = 0.30;
    /// <summary>Nga qendra e masës te qendra e ngurtësisë (mm).</summary>
    public P2 E => Cr is { } c ? c - Cm : default;
    /// <summary>|e0| ≤ 0.30·r.</summary>
    public bool OkX => Cr is null || Math.Abs(E.X) <= Limit * Rx;
    public bool OkY => Cr is null || Math.Abs(E.Y) <= Limit * Ry;
    /// <summary>r ≥ ls: përndryshe ndërtesa përdridhet lehtë.</summary>
    public bool Stiff => Cr is null || Rx >= Ls && Ry >= Ls;
    public bool Ok => OkX && OkY && Stiff;
    /// <summary>Kutia e pjesës së katit (soletat e lidhura bashkë).</summary>
    public Box Area { get; init; } = Box.Empty;
}

/// <summary>Një formë lëkundjeje e vlerësuar: perioda (s) dhe pjesët e masës (0 – 1) në X, Y dhe përdredhje.</summary>
public sealed record CenterMode(double T, double X, double Y, double R);

/// <summary>Zhvendosja mes dy kateve nga tërmeti te kolona ose muri që lëviz më shumë: dr·ν / h (0.005 = 0.5 %).</summary>
public sealed record CenterDrift(Level Level, double H, double X, double Y, int Floor = -1);

/// <summary>
/// Qendra e masës dhe e ngurtësisë së çdo kati gjatë punës, pa dërguar gjë te MIDAS. Kolonat, muret, trarët dhe një rrip solete bëhen një kornizë
/// hapësinore me kate të ngurta në planin e tyre; ngurtësia mblidhet te tre lëvizjet e çdo kati (ux, uy, θ) dhe forca në një kat jep pikën ku ai
/// nuk përdridhet. Baza merret e ngulur. Është vlerësim: numrat e projektit vijnë nga analiza.
/// </summary>
public sealed class Centers
{
    public List<FloorCenter> Floors { get; } = new();
    public List<CenterMode> Modes { get; } = new();
    public List<CenterDrift> Drifts { get; } = new();

    /// <summary>
    /// Emri i katit; kur kati ka disa pjesë të ndara (dy kulla mbi një bazament), edhe akset që i ka brenda vetëm ajo: "KATI 3, A–C".
    /// </summary>
    public string Name(VkProject p, FloorCenter x)
    {
        var o = Floors.Where(f => f.Level.Id == x.Level.Id && !ReferenceEquals(f, x)).ToList(); if (o.Count == 0) return x.Level.Name;
        string Range(bool ux)
        {
            double At(Grid g) => ux ? (g.A.X + g.B.X) / 2 : (g.A.Y + g.B.Y) / 2; (double A, double B) Of(Box b) => ux ? (b.MinX, b.MaxX) : (b.MinY, b.MaxY);
            var me = Of(x.Area); if (o.Select(f => Of(f.Area)).Any(q => q.A < me.B - 1000 && q.B > me.A + 1000)) return "";      // mbi të njëjtat akse
            var l = p.Grids.Where(g => g.C is null && (ux ? Math.Abs(g.A.X - g.B.X) < 1 : Math.Abs(g.A.Y - g.B.Y) < 1) && At(g) > me.A - 600 && At(g) < me.B + 600).OrderBy(At).Select(g => g.Name).Distinct().ToList();
            return l.Count == 0 ? "" : l.Count == 1 ? l[0] : $"{l[0]}–{l[^1]}";
        }
        var s = new[] { Range(true), Range(false) }.Where(t => t.Length > 0).ToList(); if (s.Count > 0) return $"{x.Level.Name}, {s[0]}";
        return $"{x.Level.Name}, pjesa {Floors.Where(f => f.Level.Id == x.Level.Id).OrderBy(f => f.Area.MinX).ThenBy(f => f.Area.MinY).ToList().IndexOf(x) + 1}";
    }
    /// <summary>Sa zgjati llogaritja (ms), sipas pjesëve.</summary>
    public string Time { get; internal set; } = "";

    /// <summary>Kati në këtë kuotë; te disa kulla ai më afër pikës.</summary>
    public FloorCenter? At(Level lv, P2? near = null) => Floors.Where(f => f.Level == lv || f.Level.Id == lv.Id).OrderBy(f => near is { } q ? (f.Cm - q).Len : -f.W).FirstOrDefault();
    internal readonly Dictionary<string, List<FloorCenter>> Held = new();
    /// <summary>
    /// Kati që mbajnë kolonat dhe muret e këtij plani: ato ngrihen nga kuota e tij, prandaj lëvizja e tyre ndryshon qendrën e katit sipër. I pari është ai
    /// ku shkojnë më shumë elemente; te taraca, ku nuk ngrihet asgjë, vetë kati.
    /// </summary>
    public IReadOnlyList<FloorCenter> For(Level lv) => Held.TryGetValue(lv.Id, out var l) ? l : Floors.Where(f => f.Level == lv || f.Level.Id == lv.Id).OrderByDescending(f => f.W).ToList();
    /// <summary>Plani (kati) kolonat dhe muret e të cilit mbajnë këtë kat.</summary>
    public string? PlanOf(FloorCenter f) => Held.Where(h => h.Value.Contains(f)).OrderBy(h => h.Value.IndexOf(f)).Select(h => h.Key).FirstOrDefault();
    public CenterDrift? Drift(FloorCenter f) { int i = Floors.IndexOf(f); return i < 0 ? null : Drifts.FirstOrDefault(d => d.Floor == i); }

    /// <summary>Ngarkesat e kateve nga llogaritja e fundit: gjatë tërheqjes ndryshon vetëm një kat.</summary>
    public sealed class Cache
    {
        internal sealed record Floor(LoadPlan.Mass[] Slabs, LoadPlan.Mass Lines, double Finish);
        internal volatile ConcurrentDictionary<string, Floor> Floors = new();
        internal static ConcurrentDictionary<string, Floor> Current(Cache? c) => c?.Floors ?? new();

        /// <summary>Gjithçka nga varet pesha e katit: konturat, mbështetjet, ngarkesat dhe rregullat.</summary>
        internal static string Key(VkProject p, PlanSheet.Floor fl, Level lv, string rules)
        {
            ulong h = 14695981039346656037; void N(double v) { h = (h ^ (ulong)BitConverter.DoubleToInt64Bits(Math.Round(v, 1) + 0.0)) * 1099511628211; h ^= h >> 29; } void T(string s) { foreach (char c in s) h = (h ^ c) * 1099511628211; N(s.Length); }
            void Poly(IReadOnlyList<P2> o) { N(o.Count); foreach (var q in o) { N(q.X); N(q.Y); } } T(rules); N(fl.Lowest ? 1 : 0);
            foreach (var s in fl.Slabs) { N((int)s.Kind); N(s.H); N(s.Off ? 1 : 0); T(s.Joist is null ? "" : JsonSerializer.Serialize(s.Joist, VkJson.Options)); Poly(s.Outer); N(s.Holes.Count); foreach (var o in s.Holes) Poly(o); }
            N(-1); foreach (var o in fl.Supports) Poly(o); N(-2); foreach (var b in fl.Beams) { N(b.Free ? 1 : 0); Poly(b.Poly); } N(-3); foreach (var s in fl.Stairs) Poly(s.Poly);
            N(-4); foreach (var l in Loads.On(p, lv.Id)) { T(l.Kind); T(l.Use); N(l.G ?? -1e9); N(l.Q ?? -1e9); N(l.H); N(l.T); N(l.Open); Poly(l.Pts); } return h.ToString("x");
        }
    }

    public static Centers Of(VkProject p, Urim r, Cache? cache = null) => new CenterSolve(Bodies(p, r), r.For(p.Info), cache).Run();

    /// <summary>
    /// CM dhe CR janë të strukturës, jo të pikave: nyja e zhvendosur brenda seksionit nuk i lëviz. Nga pikat me dorë mbetet vetëm skaji i zgjatur ose i
    /// shkurtuar, sepse ai vendos nëse trau ose muri takohet me fqinjin.
    /// </summary>
    static VkProject Bodies(VkProject p, Urim r)
    {
        if (p.Midas?.Nodes is not { Count: > 0 } l) return p; var lines = p.Elements.Where(e => e.Cat is Cat.Beam or Cat.Wall).Select(e => e.Id).ToHashSet();
        return NodeMoves.With(p, l.Where(m => lines.Contains(m.Elem) && Math.Abs(m.Dx) > r.AnalyticMerge).Select(m => new NodeMove { Elem = m.Elem, End = m.End, Dx = m.Dx }));
    }
}

/// <summary>Matrica të plota sipas rreshtave dhe faktorizimi me blloqe: nyjet e çdo kati janë një bllok.</summary>
internal sealed class BlockMatrix
{
    readonly int[] _n; readonly Dictionary<(int, int), double[]> _a = new();
    public BlockMatrix(int[] sizes) => _n = sizes;
    public int Size(int b) => _n[b];
    double[] Block(int i, int j) => _a.TryGetValue((i, j), out var m) ? m : _a[(i, j)] = new double[_n[i] * _n[j]];
    public void Add(int bi, int i, int bj, int j, double v) { if (bi >= bj) Block(bi, bj)[i * _n[bj] + j] += v; }

    static double Dot(double[] a, int ia, double[] b, int ib, int n)
    {
        int w = Vector<double>.Count, i = 0; double s = 0;
        if (n >= w) { var v = Vector<double>.Zero; for (; i <= n - w; i += w) v += new Vector<double>(a, ia + i) * new Vector<double>(b, ib + i); s = Vector.Sum(v); }
        for (; i < n; i++) s += a[ia + i] * b[ib + i]; return s;
    }
    static void Rows(int n, int work, Action<int> f) { if ((long)n * work < 200_000) for (int i = 0; i < n; i++) f(i); else Parallel.For(0, n, f); }

    /// <summary>A = L·Lᵀ në vend; kthen false kur nuk është pozitive.</summary>
    public static bool Factor(double[] a, int n)
    {
        for (int j = 0; j < n; j++)
        {
            double d = a[j * n + j] - Dot(a, j * n, a, j * n, j); if (!(d > 0)) return false; d = Math.Sqrt(d); a[j * n + j] = d; int k = j;
            Rows(n - j - 1, j + 1, i => { i += k + 1; a[i * n + k] = (a[i * n + k] - Dot(a, i * n, a, k * n, k)) / d; });
        }
        return true;
    }

    /// <summary>Heq të gjitha blloqet përveç të fundit dhe kthen ngurtësinë e tij.</summary>
    public double[]? Condense()
    {
        int last = _n.Length - 1;
        for (int k = 0; k < last; k++)
        {
            int n = _n[k]; if (n == 0) continue; var l = Block(k, k); if (!Factor(l, n)) return null; var below = Enumerable.Range(k + 1, last - k).Where(i => _a.ContainsKey((i, k))).ToList();
            foreach (int i in below) { var x = _a[(i, k)]; Rows(_n[i], n * n / 2, q => { int o = q * n, s = 0; while (s < n && x[o + s] == 0) s++; for (int j = s; j < n; j++) x[o + j] = (x[o + j] - Dot(x, o + s, l, j * n + s, j - s)) / l[j * n + j]; }); }
            foreach (int i in below) foreach (int j in below.Where(j => j <= i)) { var c = Block(i, j); var x = _a[(i, k)]; var y = _a[(j, k)]; int m = _n[j]; Rows(_n[i], m * n, q => { for (int t = 0; t < (i == j ? q + 1 : m); t++) c[q * m + t] -= Dot(x, q * n, y, t * n, n); }); }
            foreach (int i in below) _a.Remove((i, k));
        }
        var d = Block(last, last); int z = _n[last]; for (int i = 0; i < z; i++) for (int j = 0; j < i; j++) d[j * z + i] = d[i * z + j]; return d;
    }

    /// <summary>E anasjella e një matrice simetrike pozitive.</summary>
    public static double[]? Inverse(double[] a, int n)
    {
        var l = (double[])a.Clone(); if (!Factor(l, n)) return null; var inv = new double[n * n];
        for (int c = 0; c < n; c++)
        {
            var x = new double[n]; for (int i = c; i < n; i++) { double s = i == c ? 1 : 0; for (int k = c; k < i; k++) s -= l[i * n + k] * x[k]; x[i] = s / l[i * n + i]; }
            for (int i = n - 1; i >= 0; i--) { double s = x[i]; for (int k = i + 1; k < n; k++) s -= l[k * n + i] * x[k]; x[i] = s / l[i * n + i]; } for (int i = 0; i < n; i++) inv[i * n + c] = x[i];
        }
        return inv;
    }

    /// <summary>Vlerat dhe vektorët e vet (kolonat e V) të një matrice simetrike, metoda e Jakobit.</summary>
    public static (double[] L, double[] V) Eigen(double[] a, int n)
    {
        a = (double[])a.Clone(); var v = new double[n * n]; for (int i = 0; i < n; i++) v[i * n + i] = 1;
        for (int sweep = 0; sweep < 60; sweep++)
        {
            double off = 0, all = 0; for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) { double q = a[i * n + j] * a[i * n + j]; all += q; if (i != j) off += q; } if (off <= 1e-22 * all) break;
            for (int p = 0; p < n; p++) for (int q = p + 1; q < n; q++)
                {
                    double g = a[p * n + q]; if (g == 0) continue; double h = (a[q * n + q] - a[p * n + p]) / (2 * g), t = (h >= 0 ? 1 : -1) / (Math.Abs(h) + Math.Sqrt(h * h + 1)), c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                    for (int k = 0; k < n; k++) { double x = a[k * n + p], y = a[k * n + q]; a[k * n + p] = c * x - s * y; a[k * n + q] = s * x + c * y; }
                    for (int k = 0; k < n; k++) { double x = a[p * n + k], y = a[q * n + k]; a[p * n + k] = c * x - s * y; a[q * n + k] = s * x + c * y; }
                    for (int k = 0; k < n; k++) { double x = v[k * n + p], y = v[k * n + q]; v[k * n + p] = c * x - s * y; v[k * n + q] = s * x + c * y; }
                }
        }
        return (Enumerable.Range(0, n).Select(i => a[i * n + i]).ToArray(), v);
    }
}

/// <summary>Korniza e reduktuar. Njësitë: kN, m, rad; pikat e planit mbeten në mm deri te elementet.</summary>
internal sealed class CenterSolve
{
    /// <summary>Sa nga gjerësia e soletës punon me trarin, dhe sa kur soleta mbështetet direkt te kolonat.</summary>
    internal static double WithBeam = 1.0, Flat = 0.5;

    readonly VkProject _p; readonly Urim _r; readonly Centers.Cache? _cache; readonly StructBuild _b; readonly System.Diagnostics.Stopwatch _w = System.Diagnostics.Stopwatch.StartNew(); readonly List<string> _time = new();

    /// <summary>Një kat i ngurtë në planin e vet: soletat, trarët dhe muret që prekin njëri-tjetrin.</summary>
    sealed class Disc { public int K; public P2 O; public bool Ground, Kept; public int Block = -1, Index; public readonly List<int> Pts = new(); public readonly List<PlanSheet.SlabEl> Slabs = new(); public LoadPlan.Mass M; }
    sealed class Node { public int Root; public P2 D; public bool Fixed, Vertical; public int Block = -1, Index; public Disc Disc = null!; public double Beams; }
    sealed class Pl { public StructBuild.Plane P = null!; public readonly Dictionary<int, Node> N = new(); public readonly List<Disc> Discs = new(); public readonly List<Strip> Strips = new(); public double Finish; public readonly Dictionary<(int, int), (double W, double T)> Slab = new(); }
    readonly record struct Strip(int A, int B, double Width, double T, double E);
    /// <summary>Një lëvizje e elementit si shumë e lëvizjeve të modelit.</summary>
    readonly record struct Term(int Block, int Index, double C);

    readonly List<Pl> _k = new(); BlockMatrix _m = null!;

    public CenterSolve(VkProject p, Urim r, Centers.Cache? cache) { _p = p; _r = r; _cache = cache; _b = new StructBuild(p, r, new StructOptions { Merge = r.AnalyticMerge, Ask = r.AnalyticAsk, Mesh = r.MeshStep, Cracked = r.CrackedE }).Lines(); Lap("vijat"); }
    void Lap(string s) { _time.Add($"{s} {_w.ElapsedMilliseconds}"); _w.Restart(); }
    double Ec(Element? e) => StructModel.Ecm(_r.ClassOf(e)) * 1000;

    sealed record Piece(Element E, int K0, int K1, int[] Pts, Func<P2, double>? U);
    readonly List<Piece> _cols = new(), _walls = new();

    public Centers Run()
    {
        var res = new Centers(); foreach (var pl in _b.Planes.Where(x => !x.Extra)) _k.Add(new Pl { P = pl });
        Pieces(); Discs(); Lap("katet"); Strips(); Lap("soletat"); Masses(); Lap("masat"); if (!Number(out var kept)) return res;
        Assemble(); Lap("ngurtësia"); var k = _m.Condense(); Lap("zgjidhja"); if (k is null) return res; int n = kept.Count * 3; var f = BlockMatrix.Inverse(k, n); if (f is null) return res;
        for (int i = 0; i < kept.Count; i++)
        {
            var d = kept[i]; double F(int a, int b) => f[(3 * i + a) * n + 3 * i + b]; double tt = F(2, 2); P2? cr = null; double rx = 0, ry = 0;
            if (tt > 0 && tt < 1) { cr = d.O + new P2(-F(1, 2) / tt, F(0, 2) / tt) * 1000; rx = Math.Sqrt(Math.Max(0, F(1, 1) / tt - F(1, 2) * F(1, 2) / tt / tt)) * 1000; ry = Math.Sqrt(Math.Max(0, F(0, 0) / tt - F(0, 2) * F(0, 2) / tt / tt)) * 1000; }
            var bb = Geo.BoundsOf(d.Slabs.SelectMany(s => s.Outer).ToList()); var pl = _k[d.K].P; res.Floors.Add(new FloorCenter(pl.Lv.Level, pl.Z, d.M.W, d.M.At, cr, d.M.Radius, rx, ry, bb.W, bb.H) { Area = bb });
        }
        Above(res, kept); Dynamic(res, kept, f, n); Lap("format"); res.Time = string.Join(" · ", _time); return res;
    }

    // ================================================================= copat vertikale dhe katet

    void Pieces()
    {
        void Cut(Element e, double z0, double z1, int[] pts, Func<P2, double>? u, List<Piece> to)
        {
            var at = Enumerable.Range(0, _k.Count).Where(i => _k[i].P.Z >= z0 - 1 && _k[i].P.Z <= z1 + 1 && _b.Has(_k[i].P, e)).ToList(); if (at.Count == 0) return;
            // këmba nën planin më të ulët ku shkon elementi: baza e vet
            if (_k[at[0]].P.Z > z0 + 300 && !Below(pts.Select(_b.At), z0)) to.Add(new(e, -1, at[0], pts, u)); for (int i = 0; i + 1 < at.Count; i++) to.Add(new(e, at[i], at[i + 1], pts, u));
        }
        foreach (var c in _b.ColumnLines) Cut(c.E, c.Z0, c.Z1, new[] { c.Pt }, null, _cols); foreach (var w in _b.WallLines) Cut(w.E, w.Z0, w.Z1, w.Chain.ToArray(), w.U, _walls);
        _foot = _cols.Concat(_walls).Where(x => x.K0 < 0).GroupBy(x => x.E.Id).ToDictionary(g => g.Key, g => Math.Min(g.First().E.P1.Z, g.First().E.P2.Z));
    }
    Dictionary<string, double> _foot = new();
    bool Below(IEnumerable<P2> pts, double z) { var q = pts.ToList(); return _k.Any(x => x.P.Z < z - 1500 && x.P.Slabs.Any(s => q.Any(a => Geo.Inside(s.Outer, a)))); }
    double Z0(Piece x) => x.K0 < 0 ? _foot[x.E.Id] : _k[x.K0].P.Z;
    double Height(Piece x) => (_k[x.K1].P.Z - Z0(x)) / 1000;

    Node At(int k, int pt) { var n = _k[k].N; if (!n.TryGetValue(pt, out var x)) n[pt] = x = new Node { Root = pt }; return x; }
    static bool Near(IReadOnlyList<P2> o, P2 q, double d) { var b = Geo.BoundsOf(o); return q.X > b.MinX - d && q.X < b.MaxX + d && q.Y > b.MinY - d && q.Y < b.MaxY + d && (Geo.Inside(o, q) || Geo.DistToPoly(o, q) <= d); }

    void Discs()
    {
        var wide = _p.Elements.Where(e => e.Cat is Cat.Beam or Cat.Wall).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First().B / 2);
        for (int k = 0; k < _k.Count; k++) foreach (var (a, b, _, _) in _k[k].P.Edges) { At(k, a); At(k, b); }
        foreach (var x in _cols.Concat(_walls)) foreach (int pt in x.Pts) { if (x.K0 >= 0) At(x.K0, pt).Vertical = true; At(x.K1, pt).Vertical = true; }
        // lidhjet e ngurta: aksi i traut ose i murit që nuk bie te mesi i kolonës
        for (int k = 0; k < _k.Count; k++)
        {
            var n = _k[k].N; foreach (var l in _k[k].P.Links.Links.Where(l => l.Kind == LinkKind.Rigid))
            {
                int m = _b.PtOf(l.Node), s = l.Cat == Cat.Column ? _cols.FirstOrDefault(c => c.E.Id == l.Elem)?.Pts[0] ?? -1 : _b.PtOf(l.Axis); if (s < 0 || m == s || !n.ContainsKey(m) || !n.ContainsKey(s)) continue;
                int a = Root(n, m), b = Root(n, s); if (a != b) n[b].Root = a;
            }
            foreach (var (_, up, lo) in _b.Stands.Where(x => Math.Abs(x.Z - _k[k].P.Z) < 1)) if (n.ContainsKey(up) && n.ContainsKey(lo) && Root(n, lo) is var a && Root(n, up) is var b && a != b) n[b].Root = a;
            foreach (int pt in n.Keys) { int o = Root(n, pt); n[pt].D = (_b.At(pt) - _b.At(o)) / 1000; if (n[pt].Vertical) n[o].Vertical = true; }
        }
        var under = _cols.Concat(_walls).SelectMany(x => x.Pts.Select(q => (x.K1, q))).ToHashSet();
        for (int k = 0; k < _k.Count; k++)
        {
            var pl = _k[k]; var n = pl.N; var ids = n.Keys.ToList(); var up = Enumerable.Range(0, ids.Count + pl.P.Slabs.Count).ToArray(); int Top(int x) { while (up[x] != x) x = up[x] = up[up[x]]; return x; } void Join(int a, int b) => up[Top(a)] = Top(b);
            var ix = ids.Select((q, i) => (q, i)).ToDictionary(x => x.q, x => x.i); foreach (var (a, b, _, _) in pl.P.Edges) Join(ix[a], ix[b]); foreach (int q in ids) Join(ix[q], ix[Root(n, q)]);
            for (int s = 0; s < pl.P.Slabs.Count; s++)
            {
                var o = pl.P.Slabs[s].Outer; foreach (int q in ids) if (Near(o, _b.At(q), 300)) Join(ids.Count + s, ix[q]);
                // paneli mbaron te faqja e traut ose e murit
                foreach (var (a, b, id, _) in pl.P.Edges) { if (Top(ids.Count + s) == Top(ix[a])) continue; P2 p = _b.At(a), v = _b.At(b) - p; double d = wide.GetValueOrDefault(id, 150) + 150; if (Near(o, p + v * 0.5, d) || Near(o, p + v * 0.2, d) || Near(o, p + v * 0.8, d)) Join(ids.Count + s, ix[a]); }
                 for (int t = 0; t < s; t++) if (o.Any(q => Near(pl.P.Slabs[t].Outer, q, 50)) || pl.P.Slabs[t].Outer.Any(q => Near(o, q, 50))) Join(ids.Count + s, ids.Count + t);
            }
            foreach (var g in Enumerable.Range(0, up.Length).GroupBy(Top))
            {
                var d = new Disc { K = k }; foreach (int i in g) if (i < ids.Count) { d.Pts.Add(ids[i]); n[ids[i]].Disc = d; } else d.Slabs.Add(pl.P.Slabs[i - ids.Count]);
                d.O = d.Slabs.Count > 0 ? Geo.Centroid(d.Slabs.MaxBy(s => Math.Abs(Geo.Area(s.Outer)))!.Outer) : d.Pts.Aggregate(default(P2), (a, q) => a + _b.At(q)) / Math.Max(1, d.Pts.Count); d.Ground = d.Slabs.Any(s => _b.OnGround(s, pl.P)); pl.Discs.Add(d);
            }
            // këmba që nuk ka asgjë poshtë: themeli i vet
            foreach (int q in ids) if (n[q].Vertical && !under.Contains((k, q)) && !ids.Any(o => o != q && Root(n, o) == Root(n, q) && under.Contains((k, o))) && !Below(new[] { _b.At(q) }, pl.P.Z)) n[Root(n, q)].Fixed = true;
            foreach (int q in ids) n[q].Fixed = n[Root(n, q)].Fixed; foreach (var d in pl.Discs) if (d.Slabs.Count == 0 && d.Pts.Where(q => n[q].Vertical).All(q => n[q].Fixed) && d.Pts.Any(q => n[q].Fixed)) d.Ground = true;
        }
    }
    static int Root(Dictionary<int, Node> n, int x) { while (n[x].Root != x) x = n[x].Root; return x; }

    // ================================================================= soleta si rripa

    /// <summary>Trashësia që punon në përkulje: travetat e kryqëzuara si pllakë e barazvlershme, ato në një drejtim jo.</summary>
    double Bend(PlanSheet.SlabEl s) { double h = s.H > 0 ? s.H : _r.DefaultSlab; return s.Kind switch { SlabKind.JoistOne => 0, SlabKind.JoistCross => StructBuild.WaffleT(h, _r.WithJoist(s.Joist)), _ => h }; }

    /// <summary>Çdo pjesë e soletës i takon vijës më të afërt: trarit, ose rripit mes dy mbështetjeve kur soleta s'ka trarë.</summary>
    void Strips()
    {
        var el = _p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        Parallel.ForEach(_k, pl =>
        {
            var edges = pl.P.Edges.Select(e => (e.A, e.B, e.Beam, Strip: false)).DistinctBy(e => (Math.Min(e.A, e.B), Math.Max(e.A, e.B))).ToList();
            foreach (var d in pl.Discs.Where(d => !d.Ground && d.Slabs.Count > 0))
            {
                var sup = d.Pts.Where(q => pl.N[q].Vertical && pl.N[q].Root == q).ToList(); var mine = edges.Where(e => !e.Strip && pl.N[e.A].Disc == d).ToList();
                for (int i = 0; i < sup.Count; i++) for (int j = i + 1; j < sup.Count; j++)
                    {
                        P2 a = _b.At(sup[i]), b = _b.At(sup[j]), v = b - a, c = (a + b) / 2; double l = v.Len; if (l < 300 || l > 14000) continue;
                        if (sup.Any(q => q != sup[i] && q != sup[j] && (_b.At(q) - c).Len < l / 2 * 0.999 + 1)) continue;
                        if (mine.Any(e => Geo.DistToSeg(c, _b.At(e.A), _b.At(e.B)) < Math.Max(150, 0.12 * l) || Hits(a, b, _b.At(e.A), _b.At(e.B))) || !d.Slabs.Any(s => Geo.Inside(s.Outer, c) && !s.Holes.Any(h => Geo.Inside(h, c)))) continue; edges.Add((sup[i], sup[j], false, true));
                    }
            }
            var m = new double[edges.Count]; var th = new double[edges.Count]; var ec = new double[edges.Count]; var box = edges.Select(e => (A: _b.At(e.A), B: _b.At(e.B))).ToList();
            foreach (var d in pl.Discs.Where(d => !d.Ground)) foreach (var s in d.Slabs)
                {
                    double t = Bend(s); if (t <= 0) continue; var bb = Geo.BoundsOf(s.Outer); double g = Math.Clamp(Math.Sqrt(bb.W * bb.H / 2500), 250, 1000), e = Ec(el.GetValueOrDefault(s.Id)); var near = Enumerable.Range(0, edges.Count).Where(i => edges[i].Strip || pl.N[edges[i].A].Disc == d).ToList(); if (near.Count == 0) continue;
                    // qelizat e plota nga skaji në skaj dhe pjesa në mes e ndarë njësoj: ndërtesa simetrike del simetrike
                    int nx = Math.Max(1, (int)Math.Ceiling(bb.W / g)), ny = Math.Max(1, (int)Math.Ceiling(bb.H / g)); double gx = bb.W / nx, gy = bb.H / ny, area = gx * gy; var dist = new double[near.Count];
                    for (int ix = 0; ix < nx; ix++) for (int iy = 0; iy < ny; iy++)
                        {
                            var q = new P2(bb.MinX + (ix + 0.5) * gx, bb.MinY + (iy + 0.5) * gy); if (!Geo.Inside(s.Outer, q) || s.Holes.Any(h => Geo.Inside(h, q))) continue; double min = double.MaxValue; for (int n = 0; n < dist.Length; n++) min = Math.Min(min, dist[n] = Geo.DistToSeg(q, box[near[n]].A, box[near[n]].B));
                            int same = dist.Count(z => z <= min + 1); for (int n = 0; n < dist.Length; n++) if (dist[n] <= min + 1) { double part = area / same; int i = near[n]; m[i] += part; th[i] += part * t; ec[i] += part * e; }
                        }
                }
            for (int i = 0; i < edges.Count; i++)
            {
                double l = (box[i].B - box[i].A).Len; if (m[i] <= 0 || l < 1) continue; var e = edges[i]; double t = th[i] / m[i], w = 2 * m[i] / l; pl.Slab[(Math.Min(e.A, e.B), Math.Max(e.A, e.B))] = (w, t);
                if (e.Beam || e.Strip) pl.Strips.Add(new(e.A, e.B, w * (e.Strip ? Flat : WithBeam), t, ec[i] / m[i]));
            }
        });
    }
    static bool Hits(P2 a, P2 b, P2 c, P2 d) { P2 u = b - a, v = d - c; double den = u.Cross(v); if (Math.Abs(den) < 1e-6 * u.Len * v.Len) return false; double t = (c - a).Cross(v) / den, s = (c - a).Cross(u) / den; return t > 0.02 && t < 0.98 && s > 0.001 && s < 0.999; }

    // ================================================================= masat

    void Masses()
    {
        // ngarkesat e çdo kati: vetëm ato që ndryshuan nga llogaritja e mëparshme
        var at = _k.Where(x => x.P.Floor is not null && x.Discs.Any(d => !d.Ground && d.Slabs.Count > 0)).ToList(); string rules = JsonSerializer.Serialize(_r, VkJson.Options);
        var key = at.ToDictionary(x => x, x => Centers.Cache.Key(_p, x.P.Floor!, x.P.Lv.Level, rules)); var fresh = new ConcurrentDictionary<string, Centers.Cache.Floor>(); var all = Centers.Cache.Current(_cache);
        Parallel.ForEach(at.GroupBy(x => key[x]).Select(g => g.First()), x =>
        {
            if (!all.TryGetValue(key[x], out var m))
            {
                var lp = LoadPlan.Of(_p, x.P.Floor!, x.P.Lv.Level, _r, 0); var by = lp.Masses(_p, _r); m = new(x.P.Floor!.Slabs.Select(s => by.GetValueOrDefault(s)).ToArray(), lp.Lines(), lp.Fields.Select(f => f.G2 + f.Use.Psi2 * f.Q).DefaultIfEmpty(0).Average());
            }
            fresh[key[x]] = m;
        });
        if (_cache is not null) _cache.Floors = fresh;
        foreach (var pl in at)
        {
            var x = fresh[key[pl]]; pl.Finish = x.Finish; var src = pl.P.Floor!.Slabs.Select((s, i) => (S: s, M: x.Slabs[i])).Where(s => s.S.Kind != SlabKind.Ramp).ToList(); var main = pl.Discs.Where(d => !d.Ground && d.Slabs.Count > 0).MaxBy(d => d.Slabs.Sum(s => Math.Abs(Geo.Area(s.Outer))))!;
            LoadPlan.Mass Moved(LoadPlan.Mass m) { if (m.W <= 0) return m; var at = pl.P.To(m.At); double r = m.Radius / 1000; var q = at / 1000; return new(m.W, q * m.W, m.W * (r * r + q.Dot(q))); }
            for (int i = 0; i < Math.Min(src.Count, pl.P.Slabs.Count); i++) if (src[i].M.W > 0) pl.Discs.First(d => d.Slabs.Contains(pl.P.Slabs[i])).M += Moved(src[i].M);
            main.M += Moved(x.Lines);
        }
        for (int k = 0; k < _k.Count; k++)
        {
            var pl = _k[k]; var beams = _p.Of(Cat.Beam).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
            foreach (var (a, b, id, beam) in pl.P.Edges) if (beam && beams.TryGetValue(id, out var e)) 
                {
                    // ku kontura e soletës mbaron te faqja e traut, trau mban edhe shtresat dhe ngarkesën e vet
                    P2 p = _b.At(a), v = _b.At(b) - p; var d = pl.N[a].Disc; double t = pl.Slab.GetValueOrDefault((Math.Min(a, b), Math.Max(a, b))).T; int on = 0; if (t > 0) foreach (double u in new[] { 0.2, 0.5, 0.8 }) if (d.Slabs.Any(s => Geo.Inside(s.Outer, p + v * u))) on++;
                    d.M = d.M.Add((25 * (e.H - t * on / 3) + pl.Finish * 1000 * (d.Slabs.Count == 0 ? 0 : 3 - on) / 3) * e.B * v.Len / 1e9, p + v / 2);
                }
        }
        foreach (var c in _cols) { double w = 25 * Section.Of(c.E).Area / 1e6 * Height(c); Half(c, w, _b.At(c.Pts[0])); }
        foreach (var x in _walls) for (int i = 0; i + 1 < x.Pts.Length; i++) { P2 a = _b.At(x.Pts[i]), b = _b.At(x.Pts[i + 1]); double h = Height(x) - Hole(x, a, b) / 1000; Half(x, 25 * x.E.B * (b - a).Len / 1e6 * h, (a + b) / 2); }
        foreach (var e in _p.Of(Cat.Stair))
        {
            // shkalla peshon gjysmë te kati poshtë dhe gjysmë te ai sipër
            var o = PlanEl.Outline(e); if (o.Count < 3) continue; double a = Math.Abs(Geo.Area(o)) / 1e6, w = a * (25 * ((e.B is > 80 and < 400 ? e.B : 180) / 1000 * 1.15 + 0.08) + _r.StairFinish + 0.3 * _r.StairLive), lo = Math.Min(e.P1.Z, e.P2.Z), hi = Math.Max(e.P1.Z, e.P2.Z); var q = Geo.Centroid(o);
            foreach (double z in new[] { lo, hi }) if (_k.Where(x => Math.Abs(x.P.Z - z) < 900).MinBy(x => Math.Abs(x.P.Z - z)) is { } pl && pl.Discs.Where(d => d.Slabs.Any(s => Near(s.Outer, q, 1500))).MaxBy(d => d.Slabs.Count) is { } d) d.M = d.M.Add(w / 2, q);
        }
        void Half(Piece x, double w, P2 at) { foreach (int k in new[] { x.K0, x.K1 }) if (k >= 0) { var d = _k[k].N[x.Pts[0]].Disc; d.M = d.M.Add(w / 2, at); } }
    }
    /// <summary>Lartësia e hapjes që mbulon copën a–b të murit në këtë kat (mm).</summary>
    double Hole(Piece x, P2 a, P2 b) => Open(x, a, b) is { } o ? o.Head - o.Sill : 0;
    (double Sill, double Head)? Open(Piece x, P2 a, P2 b)
    {
        double u = x.U!((a + b) / 2), b0 = Math.Min(x.E.P1.Z, x.E.P2.Z), z0 = Z0(x), z1 = _k[x.K1].P.Z; foreach (var o in x.E.Openings) if (u > o.Offset && u < o.Offset + o.Width) { double s = Math.Max(z0, b0 + o.Sill), h = Math.Min(z1, b0 + o.Head); if (h - s > 50) return (s, h); } return null;
    }

    // ================================================================= ngurtësia

    /// <summary>Numërimi: për çdo kat nyjet vetëm me trarë, pastaj ato me kolona e mure; në fund tre lëvizjet e kateve me masë.</summary>
    bool Number(out List<Disc> kept)
    {
        int n = _k.Count; var size = new int[2 * n + 1]; kept = new();
        for (int k = 0; k < n; k++)
        {
            foreach (var (pt, x) in _k[k].N) { if (x.Root != pt || x.Fixed || x.Disc.Ground) continue; x.Block = x.Vertical ? n + k : k; x.Index = size[x.Block]; size[x.Block] += 3; }
            foreach (var d in _k[k].Discs.Where(d => !d.Ground)) if (d.Slabs.Count > 0 && d.M.W > 0 && d.Pts.Any(q => _k[k].N[q].Vertical)) { d.Kept = true; d.Block = 2 * n; d.Index = size[2 * n]; size[2 * n] += 3; kept.Add(d); } else if (d.Pts.Count > 0) { d.Block = n + k; d.Index = size[n + k]; size[n + k] += 3; }
        }
        _m = new BlockMatrix(size); return kept.Count > 0;
    }

    /// <summary>Lëvizja vertikale (0) ose pjerrësia sipas një drejtimi (1) e nyjes.</summary>
    void Vert(List<Term> to, int k, int pt, int what, P2 u, double c)
    {
        var x = _k[k].N[pt]; var o = _k[k].N[Root(_k[k].N, pt)]; if (o.Block < 0) return;
        if (what == 0) { to.Add(new(o.Block, o.Index, c)); if (x.D.X != 0) to.Add(new(o.Block, o.Index + 1, c * x.D.X)); if (x.D.Y != 0) to.Add(new(o.Block, o.Index + 2, c * x.D.Y)); } else { if (u.X != 0) to.Add(new(o.Block, o.Index + 1, c * u.X)); if (u.Y != 0) to.Add(new(o.Block, o.Index + 2, c * u.Y)); }
    }
    /// <summary>Zhvendosja horizontale e pikës q sipas u: kati i ngurtë.</summary>
    void Flat2(List<Term> to, int k, int pt, P2 q, P2 u, double c)
    {
        var d = _k[k].N[pt].Disc; if (d.Block < 0) return; var r = (q - d.O) / 1000; to.Add(new(d.Block, d.Index, c * u.X)); to.Add(new(d.Block, d.Index + 1, c * u.Y)); to.Add(new(d.Block, d.Index + 2, c * (r.X * u.Y - r.Y * u.X)));
    }
    void Add(List<Term>[] d, double[,] k)
    {
        for (int i = 0; i < d.Length; i++) for (int j = 0; j < d.Length; j++) { double v = k[i, j]; if (v == 0) continue; foreach (var a in d[i]) foreach (var b in d[j]) _m.Add(a.Block, a.Index, b.Block, b.Index, v * a.C * b.C); }
    }
    void Spring(List<Term> d, double k) { foreach (var a in d) foreach (var b in d) _m.Add(a.Block, a.Index, b.Block, b.Index, k * a.C * b.C); }

    /// <summary>Shufra me prerje (Timoshenko): zhvendosja dhe pjerrësia te të dy skajet.</summary>
    static double[,] Bar(double ei, double ga, double l)
    {
        double f = ga > 0 ? 12 * ei / (ga * l * l) : 0, c = ei / (l * l * l * (1 + f)); return new[,] { { 12 * c, 6 * l * c, -12 * c, 6 * l * c }, { 6 * l * c, (4 + f) * l * l * c, -6 * l * c, (2 - f) * l * l * c }, { -12 * c, -6 * l * c, 12 * c, -6 * l * c }, { 6 * l * c, (2 - f) * l * l * c, -6 * l * c, (4 + f) * l * l * c } };
    }
    static double Torsion(double b, double h) { if (b > h) (b, h) = (h, b); return b * b * b * h * (1.0 / 3 - 0.21 * b / h * (1 - Math.Pow(b / h, 4) / 12)); }

    /// <summary>Tra ose rrip mes dy nyjeve të një kati.</summary>
    void Beam(int k, int a, int b, double ei, double ga, double gj)
    {
        P2 v = _b.At(b) - _b.At(a); double l = v.Len / 1000; if (l < 0.01) return; v = v.Unit; var d = Enumerable.Range(0, 4).Select(_ => new List<Term>()).ToArray(); Vert(d[0], k, a, 0, v, 1); Vert(d[1], k, a, 1, v, 1); Vert(d[2], k, b, 0, v, 1); Vert(d[3], k, b, 1, v, 1); Add(d, Bar(ei, ga, l));
        var t = new List<Term>(); Vert(t, k, a, 1, v.Perp, 1); Vert(t, k, b, 1, v.Perp, -1); Spring(t, gj / l); foreach (int q in new[] { a, b }) _k[k].N[Root(_k[k].N, q)].Beams += ei / Math.Max(l, 0.3);
    }

    /// <summary>Kolona (ose muri jashtë planit të vet) në një drejtim: pjerrësia e nyjes është ajo e trarëve me shenjë të kundërt.</summary>
    void Column(Piece x, int pt, P2 u, double ei, double ga, double h)
    {
        var d = Enumerable.Range(0, 4).Select(_ => new List<Term>()).ToArray(); var q = _b.At(pt); if (x.K0 >= 0) { Flat2(d[0], x.K0, pt, q, u, 1); Vert(d[1], x.K0, pt, 1, u, -1); } Flat2(d[2], x.K1, pt, q, u, 1); Vert(d[3], x.K1, pt, 1, u, -1); Add(d, Bar(ei, ga, h));
    }

    void Assemble()
    {
        double cr = _r.CrackedE; const double Nu = 0.2; double G(double e) => e / 2 / (1 + Nu); int n = _k.Count; var beams = _p.Of(Cat.Beam).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        for (int k = 0; k < n; k++)
        {
            foreach (var (a, b, id, beam) in _k[k].P.Edges) if (beam && beams.TryGetValue(id, out var e) && e.B > 0 && e.H > 0) { double b0 = e.B / 1000, h0 = e.H / 1000, ec = Ec(e) * cr; Beam(k, a, b, ec * b0 * h0 * h0 * h0 / 12, G(ec) * 5 / 6 * b0 * h0, G(ec) * Torsion(b0, h0)); }
            foreach (var s in _k[k].Strips) { double w = s.Width / 1000, t = s.T / 1000, ec = s.E * cr; Beam(k, s.A, s.B, ec * w * t * t * t / 12, G(ec) * 5 / 6 * w * t, G(ec) * w * t * t * t / 6); }
        }
        foreach (var c in _cols)
        {
            var s = Section.Of(c.E); double h = Height(c), ec = Ec(c.E) * cr, a = s.Area / 1e6; if (h < 0.05) continue; var (i1, i2, u) = Inertia(c.E, s); var ax = new List<Term>(); Vert(ax, c.K1, c.Pts[0], 0, u, 1); if (c.K0 >= 0) Vert(ax, c.K0, c.Pts[0], 0, u, -1); Spring(ax, ec * a / h);
            Column(c, c.Pts[0], u, ec * i1, G(ec) * 5 / 6 * a, h); Column(c, c.Pts[0], u.Perp, ec * i2, G(ec) * 5 / 6 * a, h);
        }
        var ties = new Dictionary<(int, int, int), P2>();
        foreach (var x in _walls)
        {
            double h = Height(x), t = x.E.B / 1000, ec = Ec(x.E) * cr; if (h < 0.05 || t <= 0) continue;
            for (int i = 0; i + 1 < x.Pts.Length; i++)
            {
                int a = x.Pts[i], b = x.Pts[i + 1]; P2 p = _b.At(a), q = _b.At(b), v = (q - p).Unit; double l = (q - p).Len / 1000; if (l < 0.02) continue;
                if (Open(x, p, q) is { } o)
                {
                    double top = (_k[x.K1].P.Z - o.Head) / 1000, sill = (o.Sill - Z0(x)) / 1000; if (top > 0.1) Beam(x.K1, a, b, ec * t * top * top * top / 12, G(ec) * 5 / 6 * t * top, G(ec) * Torsion(t, top)); if (sill > 0.1 && x.K0 >= 0) Beam(x.K0, a, b, ec * t * sill * sill * sill / 12, G(ec) * 5 / 6 * t * sill, G(ec) * Torsion(t, sill)); continue;
                }
                // pllaka e murit: w te dy vijat e saj, zhvendosja e katit sipas murit
                var ax = new List<Term>(); foreach (int e in new[] { a, b }) { Vert(ax, x.K1, e, 0, v, 0.5); if (x.K0 >= 0) Vert(ax, x.K0, e, 0, v, -0.5); } Spring(ax, ec * t * l / h);
                var d = Enumerable.Range(0, 4).Select(_ => new List<Term>()).ToArray(); var c = (p + q) / 2; void End(int k, int at) { Flat2(d[at], k, a, c, v, 1); Vert(d[at + 1], k, b, 0, v, -1 / l); Vert(d[at + 1], k, a, 0, v, 1 / l); ties.TryAdd((k, a, b), v); } if (x.K0 >= 0) End(x.K0, 0); End(x.K1, 2);
                Add(d, Bar(ec * t * l * l * l / 12, G(ec) * 5 / 6 * t * l, h)); foreach (int e in new[] { a, b }) Column(x, e, v.Perp, ec * l * t * t * t / 24, G(ec) * 5 / 12 * t * l, h);
            }
        }
        foreach (var ((k, a, b), v) in ties)
        {
            double l = (_b.At(b) - _b.At(a)).Len / 1000; foreach (int e in new[] { a, b }) { var d = new List<Term>(); Vert(d, k, e, 1, v, 1); Vert(d, k, b, 0, v, -1 / l); Vert(d, k, a, 0, v, 1 / l); Spring(d, Math.Clamp(50 * _k[k].N[Root(_k[k].N, e)].Beams, 1e4, 1e8)); }
        }
        for (int k = 0; k < n; k++)
        {
            foreach (var (pt, x) in _k[k].N)
            {
                // këmba me themel te një kat që ka edhe soletë: aty kati nuk lëviz
                if (x.Fixed && x.Vertical && !x.Disc.Ground) foreach (var u in new[] { new P2(1, 0), new P2(0, 1) }) { var d = new List<Term>(); Flat2(d, k, pt, _b.At(pt), u, 1); Spring(d, 1e7); }
                if (x.Block >= 0) for (int i = 0; i < 3; i++) _m.Add(x.Block, x.Index + i, x.Block, x.Index + i, 1);
            }
            foreach (var d in _k[k].Discs) if (d.Block >= 0) for (int i = 0; i < 3; i++) _m.Add(d.Block, d.Index + i, d.Block, d.Index + i, d.Kept ? 1e-3 : 1);
        }
    }

    /// <summary>Inercitë rreth boshteve kryesore (m⁴) dhe drejtimi i zhvendosjes për të parën.</summary>
    static (double I1, double I2, P2 U) Inertia(Element e, Section s)
    {
        P2 x = new P2(1, 0).Rot(e.Angle); if (s.Kind == ShapeKind.Circle) { double i = Math.PI * Math.Pow(s.D / 1000, 4) / 64; return (i, i, x); } if (s.IsRect) { double b = s.B / 1000, h = s.H / 1000; return (h * b * b * b / 12, b * h * h * h / 12, x); }
        var o = s.Outline; var c = Geo.Centroid(o.ToList()); double ix = 0, iy = 0, ixy = 0; for (int i = 0; i < o.Count; i++) { P2 a = (o[i] - c) / 1000, b = (o[(i + 1) % o.Count] - c) / 1000; double k = a.Cross(b); ix += k * (a.Y * a.Y + a.Y * b.Y + b.Y * b.Y) / 12; iy += k * (a.X * a.X + a.X * b.X + b.X * b.X) / 12; ixy += k * (a.X * b.Y + 2 * a.X * a.Y + 2 * b.X * b.Y + b.X * a.Y) / 24; }
        if (ix < 0) (ix, iy, ixy) = (-ix, -iy, -ixy); double m = (ix + iy) / 2, r = Math.Sqrt((iy - ix) * (iy - ix) / 4 + ixy * ixy), g = 0.5 * Math.Atan2(2 * ixy, iy - ix); return (m + r, m - r, x.Rot(g));
    }

    // ================================================================= periodat dhe zhvendosjet

    void Dynamic(Centers res, List<Disc> kept, double[] f, int n)
    {
        // rrënja e masës së çdo kati: C·Cᵀ = M rreth pikës së referimit
        var c = new double[n * n]; var m = new double[n * n]; for (int i = 0; i < kept.Count; i++)
        {
            var d = kept[i]; double w = d.M.W / 9.81; if (w <= 0) return; var o = (d.M.At - d.O) / 1000; double j = w * Math.Pow(d.M.Radius / 1000, 2), a = Math.Sqrt(w), b = Math.Sqrt(Math.Max(j, 1e-6)); int q = 3 * i;
            c[q * n + q] = a; c[(q + 1) * n + q + 1] = a; c[(q + 2) * n + q] = -a * o.Y; c[(q + 2) * n + q + 1] = a * o.X; c[(q + 2) * n + q + 2] = b;
        }
        double[] Mul(double[] a, double[] b, bool ta = false) { var x = new double[n * n]; for (int i = 0; i < n; i++) for (int k = 0; k < n; k++) { double v = ta ? a[k * n + i] : a[i * n + k]; if (v != 0) for (int j = 0; j < n; j++) x[i * n + j] += v * b[k * n + j]; } return x; }
        var (l, v2) = BlockMatrix.Eigen(Mul(c, Mul(f, c), true), n); var ord = Enumerable.Range(0, n).OrderByDescending(i => l[i]).Where(i => l[i] > 0).ToList(); double mt = kept.Sum(d => d.M.W / 9.81), it = kept.Sum(d => d.M.W / 9.81 * Math.Pow(d.M.Radius / 1000, 2));
        var fc = Mul(f, c); var phi = new List<(double T, double L, double[] U, double X, double Y)>();
        foreach (int i in ord)
        {
            // Γ = φᵀ·M·r, me φ = F·C·v / λ dhe Cᵀ·K·… = v: forma e normuar me masën
            double gx = 0, gy = 0, gr = 0; for (int k = 0; k < kept.Count; k++) { double a = c[3 * k * n + 3 * k], b = c[(3 * k + 2) * n + 3 * k + 2]; gx += a * v2[3 * k * n + i]; gy += a * v2[(3 * k + 1) * n + i]; gr += b * v2[(3 * k + 2) * n + i]; }
            double t = 2 * Math.PI * Math.Sqrt(l[i]); res.Modes.Add(new(t, gx * gx / mt, gy * gy / mt, gr * gr / Math.Max(1e-9, it))); var u = new double[n]; for (int k = 0; k < n; k++) { double s = 0; for (int q = 0; q < n; q++) s += fc[k * n + q] * v2[q * n + i]; u[k] = s / l[i]; } phi.Add((t, l[i], u, gx, gy));
        }
        // përdredhja rastësore ±5 % si te modeli i analizës: momente statike nga forcat e metodës së thjeshtë, me periodën e çdo drejtimi
        double[] Twist(bool x)
        {
            var p = new double[n]; if (phi.Count == 0) return p; double sd = StructLoads.Sd(phi.MaxBy(o => Math.Abs(x ? o.X : o.Y)).T, _r), zb = _k.Min(o => o.P.Z);
            foreach (var g in Enumerable.Range(0, kept.Count).GroupBy(i => _k[kept[i].K].P.Lv.Level.Tower))
            {
                double Z(int i) => _k[kept[i].K].P.Z; double z0 = Math.Max(zb, 0); if (g.Max(Z) <= z0 + 500) z0 = zb; double s = g.Sum(i => kept[i].M.W * Math.Max(0, Z(i) - z0)), w = g.Sum(i => kept[i].M.W); if (s <= 0) continue;
                foreach (int i in g) { var b = res.Floors[i].Area; p[3 * i + 2] = sd * w * kept[i].M.W * Math.Max(0, Z(i) - z0) / s * 0.05 * (x ? b.H : b.W) / 1000; }
            }
            var u = new double[n]; for (int i = 0; i < n; i++) for (int k = 2; k < n; k += 3) u[i] += f[i * n + k] * p[k]; return u;
        }
        var tw = new[] { Twist(true), Twist(false) };
        // CQC e zhvendosjeve mes kateve te çdo kolonë dhe mur; pastaj si te kombinimet sizmike: 100 % e një drejtimi + 30 % e tjetrit, me përdredhjen
        for (int i = 0; i < kept.Count; i++)
        {
            var d = kept[i]; var low = Lower(d); int j = low.D is null ? -1 : kept.IndexOf(low.D); double h = _k[d.K].P.Z - low.Z; if (h < 500) continue;
            var at = d.Pts.Where(q => _k[d.K].N[q].Vertical).Select(_b.At).Append(d.M.At).ToList();
            double Uat(double[] u, int k, P2 q, bool x) { if (k < 0) return 0; var o = (q - kept[k].O) / 1000; return x ? u[3 * k] - u[3 * k + 2] * o.Y : u[3 * k + 1] + u[3 * k + 2] * o.X; }
            double Drift(bool x)
            {
                double max = 0; var ps = phi.Take(24).ToList(); var v = new double[ps.Count]; var a = new[] { true, false }.Select(e => ps.Select(p => (e ? p.X : p.Y) * StructLoads.Sd(p.T, _r) * 9.81 * p.L).ToArray()).ToArray();
                foreach (var q in at)
                {
                    double sum = 0; var d0 = ps.Select(p => Uat(p.U, i, q, x) - Uat(p.U, j, q, x)).ToArray();
                    for (int e = 0; e < 2; e++)
                    {
                        double s = 0; for (int m = 0; m < v.Length; m++) v[m] = a[e][m] * d0[m]; for (int g = 0; g < v.Length; g++) if (v[g] != 0) for (int o = 0; o < v.Length; o++) s += Cqc(ps[g].T, ps[o].T) * v[g] * v[o];
                        sum += (e == 0 == x ? 1 : 0.3) * (Math.Sqrt(Math.Max(0, s)) + Math.Abs(Uat(tw[e], i, q, x) - Uat(tw[e], j, q, x)));
                    }
                    max = Math.Max(max, sum);
                }
                return max * 1000 * _r.SpectrumQ * (_r.ImportanceI > 1.1 ? 0.4 : 0.5) / h;
            }
            res.Drifts.Add(new(_k[d.K].P.Lv.Level, h, Drift(true), Drift(false), i));
        }
    }
    /// <summary>Për çdo plan: katet që mbajnë kolonat dhe muret që ngrihen prej tij, sipas numrit të elementeve.</summary>
    void Above(Centers res, List<Disc> kept)
    {
        var all = _cols.Concat(_walls).ToList(); var next = all.Where(x => x.K0 >= 0).ToLookup(x => (x.K0, x.Pts[0]));
        Disc? Up(Piece x) { for (int i = 0; i < _k.Count; i++) { var d = _k[x.K1].N[x.Pts[0]].Disc; if (d.Kept) return d; if (next[(x.K1, x.Pts[0])].FirstOrDefault() is not { } y) return null; x = y; } return null; }
        foreach (var pl in _k.Select((p, i) => (p, i)))
        {
            // edhe ato që nisin nga themeli i vet pranë kësaj kuote
            var votes = all.Where(x => x.K0 == pl.i || x.K0 < 0 && Math.Abs(_foot[x.E.Id] - pl.p.P.Z) < 900).Select(Up).OfType<Disc>().GroupBy(d => d).OrderByDescending(g => g.Count()).ToList(); if (votes.Count == 0) continue;
            res.Held[pl.p.P.Lv.Level.Id] = votes.Where(g => g.Count() >= 0.1 * votes[0].Count()).Select(g => res.Floors[kept.IndexOf(g.Key)]).ToList();
        }
    }

    /// <summary>Kati ku zbresin kolonat dhe muret e këtij kati; pa të, baza.</summary>
    (Disc? D, double Z) Lower(Disc d)
    {
        var votes = new Dictionary<Disc, int>(); double z = double.MaxValue; var seen = new HashSet<Disc> { d }; var todo = new Queue<Disc>(seen); var by = _cols.Concat(_walls).ToLookup(x => _k[x.K1].N[x.Pts[0]].Disc);
        while (todo.Count > 0) foreach (var x in by[todo.Dequeue()])
            {
                if (x.K0 < 0) { z = Math.Min(z, Z0(x)); continue; } var o = _k[x.K0].N[x.Pts[0]].Disc; if (o.Kept) votes[o] = votes.GetValueOrDefault(o) + 1; else if (seen.Add(o)) { todo.Enqueue(o); z = Math.Min(z, _k[o.K].P.Z); }
            }
        return votes.Count > 0 && votes.OrderByDescending(v => _k[v.Key.K].P.Z).ThenByDescending(v => v.Value).First().Key is { } best ? (best, _k[best.K].P.Z) : (null, z == double.MaxValue ? _k[d.K].P.Z : z);
    }
    static double Cqc(double t1, double t2) { double b = t1 < t2 ? t1 / t2 : t2 / t1, z = 0.05; return 8 * z * z * (1 + b) * Math.Pow(b, 1.5) / (Math.Pow(1 - b * b, 2) + 4 * z * z * b * Math.Pow(1 + b, 2)); }
}
