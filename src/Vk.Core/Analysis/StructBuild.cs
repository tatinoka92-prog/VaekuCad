using System.Text.RegularExpressions;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>
/// Ndërton <see cref="StructModel"/>: akset e çdo kati bëhen një rrjet vijash pa kryqëzime të fshehta, muret ndahen njësoj në të gjitha
/// katet, dhe soletat, muret, trarët e kolonat përdorin të njëjtat nyje. Modeli fizik nuk ndryshon.
/// </summary>
internal sealed class StructBuild
{
    static readonly Regex RaftRx = new(@"RADIER|RAFT|PLATEA|THEMEL|FOUNDATION", RegexOptions.IgnoreCase);

    /// <summary>Tie: trupi i kolonës ose i murit mes dy akseve që nuk bien njëri mbi tjetrin; hyn vetëm te rrjeta e soletës.</summary>
    enum Kind { Wall, Beam, Edge, Tie }
    sealed record Seg(int A, int B, string Elem, Kind Kind);
    /// <summary>Një kuotë e modelit: kati, ose lartësia e trarëve që nuk bien në asnjë kat.</summary>
    internal sealed class Plane
    {
        public double Z; public PlanLevel Lv = null!; public PlanSheet.Floor? Floor; public AnalyticFloor Links = null!; public bool Extra;
        /// <summary>Kalimi nga plani i kullës së parë te kulla tip (zhvendosje, kthim ose pasqyrim) dhe i kundërti.</summary>
        public Func<P2, P2> To = q => q, Back = q => q;
        public List<PlanSheet.SlabEl> Slabs = new(); public HashSet<int> Free = new(); public List<object> Raw = new();
        public List<(int A, int B, string Elem, bool Beam)> Edges = new(); public List<Face> Faces = new();
        /// <summary>Pilotat nën themelet e këtij kati: pika e planit → (pllaka, kN/m).</summary>
        public Dictionary<int, (string Slab, double K)> Piles = new(); public List<(string Id, int Pt)> PileIds = new();
        /// <summary>Fundi i një pishine mbi kat: kuota e vet, me ngarkesat nga plani i këtij kati.</summary>
        public Plane? Host;
    }
    internal sealed class Face { public int[] P = Array.Empty<int>(); public P2 C; public PlanSheet.SlabEl? Slab; public bool Out; public int Plate; }
    sealed class WallEl { public Element E = null!; public List<int> Chain = new(); public double Z0, Z1; public Func<P2, double> U = null!; }
    sealed class ColEl { public Element E = null!; public int Pt; public double Z0, Z1; }

    readonly Dictionary<string, NodeMove> _mv; readonly VkProject _p; readonly Urim _r; readonly StructOptions _o; readonly StructModel _m; readonly LevelBook _book;
    readonly List<P2> _pts = new(); readonly Dictionary<(int, int), List<int>> _grid = new(); readonly HashSet<int> _onWall = new();
    readonly Dictionary<(int, int), int[]> _sub = new(); readonly Dictionary<(int, int), int> _node = new(); readonly Dictionary<int, SortedSet<int>> _at = new();
    readonly List<Plane> _planes = new(); readonly List<WallEl> _walls = new(); readonly List<ColEl> _cols = new(); readonly List<(int M, int S)> _rigid = new();
    int _next = 1;

    public StructBuild(VkProject p, Urim r, StructOptions o) { _p = p; _r = r; _o = o; _mv = NodeMoves.Of(p); _m = new StructModel { Options = o }; _book = new LevelBook(p); }
    internal IReadOnlyList<Plane> Planes => _planes;
    Dictionary<string, double>? _vol, _gross;
    /// <summary>Betoni i çdo elementi nga sasitë × 25 (kN), pa betonin e varfër.</summary>
    internal Dictionary<string, double> Vol => _vol ??= Schedule.ConcreteTakeoff.Of(_p, _r).Where(i => i.What != Schedule.ConcreteTakeoff.Lean).GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.Sum(i => i.Volume) * 25);
    /// <summary>Sipërfaqja e fushave të çdo solete te rrjeta (m²).</summary>
    internal Dictionary<string, double> Gross => _gross ??= _planes.SelectMany(pl => pl.Faces).Where(f => f.Slab is not null).GroupBy(f => f.Slab!.Id).ToDictionary(g => g.Key, g => g.Sum(f => Math.Abs(Geo.Area(f.P.Select(At).ToList()))) / 1e6);
    /// <summary>
    /// Pesha vetjake e soletës me traveta (kN/m² mbi fushat e rrjetës): betoni i sasive, me brezat e plotë dhe shpërndarëset, dhe tulla e blloqeve kur ka. Sasitë nuk e
    /// numërojnë betonin mbi trarë, prandaj ata mbajnë gjithë peshën e tyre. Null te soletat e tjera ose kur sasia nuk dihet.
    /// </summary>
    internal (double Concrete, double Fill)? JoistOwn(PlanSheet.SlabEl s) { if (!_own.TryGetValue(s.Id, out var w)) _own[s.Id] = w = OwnOf(s); return w; }
    readonly Dictionary<string, (double, double)?> _own = new();
    (double, double)? OwnOf(PlanSheet.SlabEl s)
    {
        if (s.Kind is not (SlabKind.JoistOne or SlabKind.JoistCross) || Vol.GetValueOrDefault(s.Id) is not (> 0 and var kn) || Gross.GetValueOrDefault(s.Id) is not (> 0 and var a)) return null;
        var j = _r.WithJoist(s.Joist); double h = s.H > 0 ? s.H : _r.DefaultSlab, b = j.JoistBlock / (j.JoistRib + j.JoistBlock); return (kn / a, j.JoistBrick ? j.JoistBrickG * Math.Max(0, h - j.JoistTopping) / 1000 * (s.Kind == SlabKind.JoistCross ? b * b : b) : 0);
    }
    internal P2 At(int pt) => _pts[pt];

    public StructModel Run()
    {
        FindPlanes(); Columns(); Walls(); Beams();
        // vijat e një kati krijojnë nyje të reja te muret; muri duhet ndarë njësoj sipër e poshtë, prandaj përsëritet derisa të qetësohet
        for (int k = 0; k < 5; k++) { int n = _pts.Count, w = _onWall.Count; foreach (var pl in _planes) Net(pl); foreach (var x in _walls) x.Chain = Split(x.Chain); if (n == _pts.Count && w == _onWall.Count) break; }
        foreach (var pl in _planes) Mesh(pl);
        WallPlates(); ColumnBars(); BeamBars(); SlabPlates(); Links(); Supports(); Connected();
        foreach (var l in _planes.Where(x => !x.Extra).GroupBy(x => x.Z).OrderBy(g => g.Key)) _m.Stories.Add((l.First().Lv.Level.Name, l.Key));
        foreach (var l in _planes) _m.Floors.Add((l.Extra ? "" : l.Lv.Level.Id, l.Z));
        new StructLoads(this, _m, _p, _r).Apply(); Sums();
        return _m;
    }

    /// <summary>
    /// Vetëm vijat: kolonat, muret dhe trarët me pikat ku takohen, pa pllaka dhe pa ngarkesa. Është i njëjti skelet që shkon te MIDAS; mbi të
    /// llogariten qendrat e kateve gjatë punës (<see cref="Centers"/>).
    /// </summary>
    internal StructBuild Lines()
    {
        FindPlanes(); Columns(); Walls(); Beams(); Stand(); var slabs = _planes.Select(pl => pl.Slabs).ToList(); foreach (var pl in _planes) pl.Slabs = new();
        for (int k = 0; k < 5; k++) { int n = _pts.Count, w = _onWall.Count; foreach (var pl in _planes) Net(pl); foreach (var x in _walls) x.Chain = Split(x.Chain); if (n == _pts.Count && w == _onWall.Count) break; }
        for (int i = 0; i < _planes.Count; i++) _planes[i].Slabs = slabs[i]; return this;
    }
    /// <summary>
    /// Muri që qëndron mbi trupin e murit poshtë, por jo mbi vijën e tij (faqet në një vijë, trashësi të ndryshme): skaji i tij dhe pika përballë te muri
    /// poshtë. Te modeli i plotë i lidh soleta; te vlerësimi i qendrave lëvizin bashkë.
    /// </summary>
    internal readonly List<(double Z, int Up, int Low)> Stands = new();
    void Stand()
    {
        foreach (var up in _walls.ToList()) foreach (var lo in _walls.Where(w => Math.Abs(w.Z1 - up.Z0) < 1).ToList()) foreach (int k in new[] { up.Chain[0], up.Chain[^1] })
                {
                    if (lo.Chain.Contains(k)) continue; for (int i = 0; i + 1 < lo.Chain.Count; i++)
                    {
                        P2 a = _pts[lo.Chain[i]], v = _pts[lo.Chain[i + 1]] - a; double l = v.Len; if (l < 1) continue; v = v / l; double t = (_pts[k] - a).Dot(v), d = Math.Abs(v.Cross(_pts[k] - a)); if (d <= _o.Merge || d > lo.E.B / 2 + 20 || t < -100 || t > l + 100) continue;
                        int q = Pt(a + v * Math.Clamp(t, 0, l), _o.Merge); if (q == k) break; _onWall.Add(q); Stands.Add((up.Z0, k, q)); break;
                    }
                }
    }
    internal IEnumerable<(Element E, int Pt, double Z0, double Z1)> ColumnLines => _cols.Select(c => (c.E, c.Pt, c.Z0, c.Z1));
    internal IEnumerable<(Element E, IReadOnlyList<int> Chain, double Z0, double Z1, Func<P2, double> U)> WallLines => _walls.Select(w => (w.E, (IReadOnlyList<int>)w.Chain, w.Z0, w.Z1, w.U));
    internal bool Has(Plane pl, Element e) => _book.For(e).Contains(pl.Lv.Level);
    internal int PtOf(P2 q) => Pt(q, _o.Merge);
    internal bool OnGround(PlanSheet.SlabEl s, Plane pl) => Raft(s, pl);
    internal static double WaffleT(double h, Urim j) => Waffle(h, j);

    // ================================================================= pikat

    static (int, int) Cell(P2 q) => ((int)Math.Floor(q.X / 100), (int)Math.Floor(q.Y / 100));
    /// <summary>Pika e planit: ajo ekzistuese brenda <paramref name="tol"/> (≤ 100 mm), ose një e re.</summary>
    int Pt(P2 q, double tol)
    {
        var (cx, cy) = Cell(q); int best = -1; double d = tol + 1e-6;
        for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (_grid.TryGetValue((cx + i, cy + j), out var l)) foreach (int k in l) if ((_pts[k] - q).Len <= d) { d = (_pts[k] - q).Len; best = k; }
        return best >= 0 ? best : New(q, true);
    }
    int New(P2 q, bool main) { _pts.Add(q); int k = _pts.Count - 1; if (main) { var c = Cell(q); if (!_grid.TryGetValue(c, out var l)) _grid[c] = l = new(); l.Add(k); } return k; }
    static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);
    /// <summary>Nyjet nga a te b, me hapin e rrjetës; e njëjta vijë ndahet njësoj kudo.</summary>
    int[] Sub(int a, int b)
    {
        if (!_sub.TryGetValue(Key(a, b), out var s))
        {
            var (x, y) = Key(a, b); P2 p = _pts[x], v = _pts[y] - p; int n = Math.Max(1, (int)Math.Ceiling(v.Len / _o.Mesh - 0.15)); s = new int[n + 1]; s[0] = x; s[n] = y; for (int i = 1; i < n; i++) s[i] = New(p + v * ((double)i / n), false); _sub[Key(a, b)] = s;
        }
        return a < b ? s : s.Reverse().ToArray();
    }
    int NodeOf(int pt, double z)
    {
        int iz = (int)Math.Round(z); if (_node.TryGetValue((pt, iz), out int n)) return n; n = _m.Nodes.Count + 1; _m.Nodes.Add(new(n, new P3(_pts[pt].X, _pts[pt].Y, iz))); _node[(pt, iz)] = n;
        if (!_at.TryGetValue(pt, out var l)) _at[pt] = l = new(); l.Add(iz); return n;
    }
    bool On(int k, int a, int b, out double t)
    {
        P2 p = _pts[a], v = _pts[b] - p; double l = v.Len; t = 0; if (l < 1 || k == a || k == b) return false; v = v / l; var w = _pts[k] - p; t = w.Dot(v); return t > 5 && t < l - 5 && Math.Abs(v.Cross(w)) <= _o.Merge;
    }
    List<int> Split(List<int> chain)
    {
        var res = new List<int> { chain[0] };
        for (int i = 0; i + 1 < chain.Count; i++) { int a = chain[i], b = chain[i + 1]; foreach (int k in _onWall.Select(k => (k, Ok: On(k, a, b, out double t), t)).Where(x => x.Ok).OrderBy(x => x.t).Select(x => x.k)) if (!res.Contains(k)) res.Add(k); if (res[^1] != b) res.Add(b); }
        return res;
    }

    // ================================================================= kuotat, kolonat, muret, trarët

    void FindPlanes()
    {
        var floors = PlanSheet.Floors(_p, _r); var seen = new HashSet<string>();
        foreach (var lv in _book.All)
        {
            var on = PlanLevel.Of(_p, lv); if (on.Els.Count == 0) continue; var fl = floors.FirstOrDefault(f => f.Has(lv)); var pl = new Plane { Z = lv.Elev, Lv = on, Floor = fl };
            // kulla tip: plani është ai i kullës së parë, i zhvendosur
            bool twin = fl is not null && fl.Twins.Contains(lv); if (twin && _p.Towers is { } tw && tw.FirstOrDefault(t => t.Name == fl!.Tower) is { } a && tw.FirstOrDefault(t => t.Name == lv.Tower) is { } b && a.Zone.Count == b.Zone.Count && a.Zone.Count >= 3) { pl.To = Move(a.Zone, b.Zone); pl.Back = Move(b.Zone, a.Zone); }
            if (fl is not null) pl.Slabs = fl.Slabs.Where(s => s.Kind != SlabKind.Ramp).Select(s => !twin ? s : s with { Outer = s.Outer.Select(pl.To).ToList(), Holes = s.Holes.Select(h => h.Select(pl.To).ToList()).ToList() }).ToList();
            // te katet e përsëritura plani është i njëjti, por çdo soletë është element më vete
            if (fl is not null && fl.Levels.FirstOrDefault() != lv) pl.Slabs = pl.Slabs.Select(s => on.Els.Where(e => e.Plate && e.Id != s.Id && Math.Abs(Math.Abs(Geo.Area(e.Poly)) - Math.Abs(Geo.Area(s.Outer))) < 1e5).OrderBy(e => (Geo.Centroid(e.Poly) - Geo.Centroid(s.Outer)).Len).FirstOrDefault() is { } m && (Geo.Centroid(m.Poly) - Geo.Centroid(s.Outer)).Len < 100 ? s with { Id = m.Id } : s).ToList();
            foreach (var e in on.Els) seen.Add(e.Id); _planes.Add(pl); if (fl is not null) Pools(pl, lv.Elev - fl.Levels[0].Elev);
        }
        // trarët pranë fundit të një pishine janë te kuota e saj
        var pools = _planes.Where(x => x.Host is not null).ToList(); foreach (var b in _p.Of(Cat.Beam).Where(b => !seen.Contains(b.Id) && (b.P2.XY - b.P1.XY).Len > 300))
            if (pools.Where(x => Math.Abs(x.Z - Math.Max(b.P1.Z, b.P2.Z)) <= 450).MinBy(x => Math.Abs(x.Z - Math.Max(b.P1.Z, b.P2.Z))) is { } at) { seen.Add(b.Id); at.Lv.Els.Add(new PlanEl { E = b, Poly = PlanEl.Outline(b), A = b.P1.XY, B = b.P2.XY }); }
        foreach (var g in _p.Of(Cat.Beam).Where(b => !seen.Contains(b.Id) && (b.P2.XY - b.P1.XY).Len > 300).OrderBy(b => Math.Max(b.P1.Z, b.P2.Z)).ThenBy(b => b.Id).GroupBy(b => Math.Round(Math.Max(b.P1.Z, b.P2.Z) / 100) * 100))
        {
            var lv = new PlanLevel { Level = new Level { Name = "", Elev = g.Key } }; foreach (var e in g) lv.Els.Add(new PlanEl { E = e, Poly = PlanEl.Outline(e), A = e.P1.XY, B = e.P2.XY }); _planes.Add(new Plane { Z = g.Key, Lv = lv, Extra = true });
        }
        _planes.Sort((a, b) => a.Z.CompareTo(b.Z));
        foreach (var pl in _planes) pl.Links = Analytic.Floor(_p, pl.Lv, _o.Merge);
    }

    /// <summary>Pishinat që mbështeten vetë mbi tokë: fundi nuk hyn te modeli; muret po, kur mbajnë buzën e një solete.</summary>
    internal readonly HashSet<string> Ground = new(); readonly HashSet<string> _yard = new();

    /// <summary>
    /// Fundi i pishinës nuk është në kuotën e katit. Mbi kat merr kuotën e vet, me muret e saj dhe ato që e mbajnë nga poshtë; mbi tokë pesha dhe uji
    /// shkojnë direkt në tokë, dhe pishina e oborrit nuk është pjesë e strukturës.
    /// </summary>
    void Pools(Plane pl, double up)
    {
        foreach (var s in pl.Slabs.Where(s => s.Kind == SlabKind.Pool && s.Z + up < pl.Z - 300).ToList())
        {
            if (_p.Elements.FirstOrDefault(e => e.Id == s.Id) is not { } e) continue; pl.Slabs.Remove(s); var walls = PoolDesign.WallsOf(_p, e); double z = Math.Round(e.Outline.Max(q => q.Z)); var ol = s.Outer.ToList();
            if (PoolDesign.OnSoil(_p, e)) { Ground.Add(e.Id); if (!pl.Slabs.Any(o => Geo.Inside(o.Outer, Geo.Centroid(ol)) || ol.Any(q => Geo.DistToPoly(o.Outer, q) < 300 || Geo.Inside(o.Outer, q)))) foreach (var w in walls) { Ground.Add(w.Id); _yard.Add(w.Id); } continue; }
            var x = _planes.FirstOrDefault(q => q.Host == pl && Math.Abs(q.Z - z) < 1); if (x is null) _planes.Add(x = new Plane { Z = z, Extra = true, Host = pl, To = pl.To, Back = pl.Back, Lv = new PlanLevel { Level = new Level { Name = "", Elev = z } } });
            x.Slabs.Add(s); x.Lv.Els.Add(new PlanEl { E = e, Poly = ol }); bool In(P2 q) => Geo.Inside(ol, q) || Geo.DistToPoly(ol, q) < 300; bool At(double t) => t > z - (e.B > 0 ? e.B : 300) - 150 && t < z + 150;
            foreach (var w in walls.Concat(_p.Of(Cat.Wall).Where(w => w.Role.Length == 0 && At(Analysis.Beams.WallTop(_p, w)) && In((w.P1.XY + w.P2.XY) / 2))).Concat(_p.Of(Cat.Column).Where(c => At(Math.Max(c.P1.Z, c.P2.Z)) && In(c.P1.XY))).DistinctBy(w => w.Id))
                if (x.Lv.Get(w.Id) is null) x.Lv.Els.Add(new PlanEl { E = w, Poly = PlanEl.Outline(w), A = w.P1.XY, B = w.P2.XY });
        }
    }

    static Func<P2, P2> Move(List<P2> a, List<P2> b)
    {
        P2 u = a[1] - a[0], v = a[2] - a[1], x = b[1] - b[0], y = b[2] - b[1]; double d = u.Cross(v); if (Math.Abs(d) < 1) return q => q + (b[0] - a[0]);
        return q => { var w = q - a[0]; return b[0] + x * (w.Cross(v) / d) + y * (u.Cross(w) / d); };
    }

    /// <summary>Kuota e nyjes: ajo e katit deri 60 cm larg (si te planet), përndryshe e vetë elementit.</summary>
    double SnapZ(Element e, double z) => _book.For(e).Select(l => l.Elev).Concat(_planes.Where(x => x.Extra).Select(x => x.Z)).Where(q => Math.Abs(q - z) <= 600).OrderBy(q => Math.Abs(q - z)).Select(q => (double?)q).FirstOrDefault() ?? Math.Round(z);
    IEnumerable<double> Between(Element e, double z0, double z1) => _book.For(e).Select(l => l.Elev).Concat(_planes.Where(x => x.Extra).Select(x => x.Z)).Where(z => z > z0 + 1 && z < z1 - 1).Append(z0).Append(z1).Distinct().OrderBy(z => z);

    void Columns()
    {
        foreach (var e in _p.Of(Cat.Column).Where(e => e.Role.Length == 0 && e.P2.Z - e.P1.Z > 300).OrderBy(e => e.P1.Z).ThenBy(e => e.Id, StringComparer.Ordinal))
        {
            double z0 = SnapZ(e, e.P1.Z), z1 = SnapZ(e, e.P2.Z); if (z1 - z0 < 300) continue; _cols.Add(new ColEl { E = e, Pt = Pt(NodeMoves.Column(e, PlanEl.Outline(e), _mv), _o.Merge), Z0 = z0, Z1 = z1 });
        }
    }

    void Walls()
    {
        var axes = new Dictionary<string, IReadOnlyList<P2>>(); foreach (var pl in _planes) foreach (var b in pl.Links.Bars.Where(b => b.Cat == Cat.Wall)) axes.TryAdd(b.Elem, b.Pts);
        var segs = new List<(int A, int B)>();
        // muri i katit tjetër me aks pak të zhvendosur bie mbi të njëjtën vijë
        int Put(P2 q)
        {
            int n = _pts.Count, k = Pt(q, _o.Merge); if (k < n) return k; double d = _o.Merge; P2? best = null;
            foreach (var (a, b) in segs) { P2 p = _pts[a], v = _pts[b] - p; double l = v.Len; if (l < 1) continue; v = v / l; double t = (q - p).Dot(v); if (t < 0 || t > l) continue; double c = Math.Abs(v.Cross(q - p)); if (c < d) { d = c; best = p + v * t; } }
            if (best is { } x) { _grid[Cell(q)].Remove(k); _pts[k] = x; var c = Cell(x); if (!_grid.TryGetValue(c, out var l)) _grid[c] = l = new(); l.Add(k); } return k;
        }
        foreach (var e in _p.Of(Cat.Wall).Where(e => e.Role.Length == 0 && !_yard.Contains(e.Id)).OrderBy(e => Math.Min(e.P1.Z, e.P2.Z)).ThenBy(e => e.Id, StringComparer.Ordinal))
        {
            double b = Math.Min(e.P1.Z, e.P2.Z), z0 = SnapZ(e, b), z1 = SnapZ(e, Analysis.Beams.WallTop(_p, e)); if (z1 - z0 < 300) continue;
            var cur = CurveAxis.Of(e); P2 o = e.P1.XY, u = (e.P2.XY - o).Unit; var ax = axes.GetValueOrDefault(e.Id) ?? cur?.Pts ?? new[] { e.P1.XY, e.P2.XY };
            var chain = new List<int>(); foreach (var q in ax) { int k = Put(q); if (chain.Count == 0 || chain[^1] != k) chain.Add(k); _onWall.Add(k); }
            if (chain.Count < 2) { _m.Issues.Add(new(IssueKind.Ask, "Muri është më i shkurtër se bashkimi i nyjeve: nuk hyn te modeli", new[] { e.Id }, e.P1, IssueCode.ShortWall)); continue; }
            for (int i = 0; i + 1 < chain.Count; i++) segs.Add((chain[i], chain[i + 1])); _walls.Add(new WallEl { E = e, Chain = chain, Z0 = z0, Z1 = z1, U = cur is null ? q => (q - o).Dot(u) : q => cur.Local(q).X });
        }
        // kryqëzimet e mureve, skajet e hapjeve dhe kolonat mbi aks
        for (int i = 0; i < segs.Count; i++) for (int j = i + 1; j < segs.Count; j++) if (Cross(segs[i].A, segs[i].B, segs[j].A, segs[j].B) is { } x) _onWall.Add(Pt(x, _o.Merge));
        foreach (var c in _cols) if (segs.Any(s => On(c.Pt, s.A, s.B, out _))) _onWall.Add(c.Pt);
        foreach (var w in _walls)
            foreach (var op in w.E.Openings) foreach (double u in new[] { op.Offset, op.Offset + op.Width })
                {
                    double l = CurveAxis.Of(w.E)?.Len ?? (w.E.P2.XY - w.E.P1.XY).Len; if (u < 60 || u > l - 60) continue; var q = CurveAxis.Of(w.E)?.At(u) ?? w.E.P1.XY + (w.E.P2.XY - w.E.P1.XY).Unit * u; if (_mv.Count > 0 && axes.TryGetValue(w.E.Id, out var ax) && (_mv.ContainsKey(NodeMove.KeyOf(w.E.Id, 0)) || _mv.ContainsKey(NodeMove.KeyOf(w.E.Id, 1)))) q = Analytic.On(ax, q); _onWall.Add(Pt(q, 100));
                }
        // lidhjet e mureve me kolonat: nyja e murit te aksi i vet
        foreach (var l in _planes.SelectMany(pl => pl.Links.Links).Where(l => l.Cat == Cat.Wall)) _onWall.Add(Pt(l.Kind == LinkKind.Rigid ? l.Axis : l.Node, _o.Merge));
    }

    void Beams()
    {
        foreach (var pl in _planes)
        {
            foreach (var b in pl.Links.Bars.Where(b => b.Cat == Cat.Beam))
            {
                var links = pl.Links.Links.Where(l => l.Elem == b.Elem).ToList(); int last = -1;
                foreach (var q in b.Pts)
                {
                    // nyja e mbështetjes kur aksi bie mbi të; përndryshe pika e vetë trarit dhe lidhja e ngurtë
                    var l = links.FirstOrDefault(l => (l.Axis - q).Len < 1); int k = Pt(l is { Kind: LinkKind.Direct } ? l.Node : q, _o.Merge); if (l is { HostCat: Cat.Wall }) _onWall.Add(Pt(l.Node, _o.Merge));
                    if (last >= 0 && last != k) pl.Raw.Add(new Seg(last, k, b.Elem, Kind.Beam)); last = k;
                }
            }
            foreach (var l in pl.Links.Links.Where(l => l.Kind != LinkKind.Open && l.Host.Length > 0)) if (l.HostCat != Cat.Wall || l.Cat != Cat.Wall) Pt(l.Node, _o.Merge);
        }
    }

    // ================================================================= rrjeti i vijave të një kati

    P2? Cross(int a, int b, int c, int d)
    {
        if (a == c || a == d || b == c || b == d) return null; P2 p = _pts[a], u = _pts[b] - p, q = _pts[c], v = _pts[d] - q; double den = u.Cross(v); if (Math.Abs(den) < 1e-6 * u.Len * v.Len) return null;
        double t = (q - p).Cross(v) / den, s = (q - p).Cross(u) / den; return t > 1e-9 && t < 1 - 1e-9 && s > 1e-9 && s < 1 - 1e-9 ? p + u * t : null;
    }
    static bool Apart(P2 a, P2 b, P2 c, P2 d, double g) => Math.Max(a.X, b.X) < Math.Min(c.X, d.X) - g || Math.Max(c.X, d.X) < Math.Min(a.X, b.X) - g || Math.Max(a.Y, b.Y) < Math.Min(c.Y, d.Y) - g || Math.Max(c.Y, d.Y) < Math.Min(a.Y, b.Y) - g;

    /// <summary>Ndan vijat te çdo pikë që bie mbi to dhe te kryqëzimet, derisa asnjë të mos presë tjetrën.</summary>
    List<Seg> Planar(List<Seg> l, HashSet<int> free)
    {
        for (int pass = 0; pass < 8; pass++)
        {
            bool any = false; var ids = l.SelectMany(e => new[] { e.A, e.B }).Concat(free).Distinct().ToList(); var res = new List<Seg>();
            foreach (var e in l)
            {
                if (e.A == e.B) continue; var on = ids.Select(k => (k, Ok: On(k, e.A, e.B, out double t), t)).Where(x => x.Ok).OrderBy(x => x.t).ToList(); if (on.Count == 0) { res.Add(e); continue; }
                any = true; int a = e.A; foreach (var x in on) { if (e.Kind == Kind.Wall) _onWall.Add(x.k); res.Add(e with { A = a, B = x.k }); a = x.k; } res.Add(e with { A = a });
            }
            l = res.GroupBy(e => (Key(e.A, e.B), e.Kind == Kind.Beam ? e.Elem : e.Kind.ToString())).Select(g => g.First()).ToList();
            for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) if (!Apart(_pts[l[i].A], _pts[l[i].B], _pts[l[j].A], _pts[l[j].B], 0) && Cross(l[i].A, l[i].B, l[j].A, l[j].B) is { } x)
                    {
                        int k = Pt(x, _o.Merge); bool wall = l[i].Kind == Kind.Wall || l[j].Kind == Kind.Wall; if (wall) _onWall.Add(k); if (free.Add(k)) any = true;
                    }
            if (!any) break;
        }
        // një skaj solete që prapë pret një aks hiqet: akset kanë përparësi
        for (int i = l.Count - 1; i >= 0; i--) if (l[i].Kind >= Kind.Edge && l.Any(e => e.Kind < Kind.Edge && Cross(l[i].A, l[i].B, e.A, e.B) is not null)) l.RemoveAt(i);
        return l;
    }

    IEnumerable<WallEl> WallsAt(Plane pl) => _walls.Where(w => w.Z0 <= pl.Z + 1 && w.Z1 >= pl.Z - 1 && (_book.For(w.E).Contains(pl.Lv.Level) || pl.Extra));

    void Net(Plane pl)
    {
        var beams = pl.Raw.Cast<Seg>().ToList(); var walls = WallsAt(pl).ToList(); if (pl.Extra) { var near = beams.SelectMany(b => new[] { b.A, b.B }).ToHashSet(); walls = walls.Where(w => pl.Links.Links.Any(l => l.Host == w.E.Id) || w.Chain.Any(near.Contains) || pl.Host is not null && pl.Lv.Get(w.E.Id) is not null).ToList(); }
        var l = walls.SelectMany(w => Enumerable.Range(0, w.Chain.Count - 1).Select(i => new Seg(w.Chain[i], w.Chain[i + 1], w.E.Id, Kind.Wall))).Concat(beams).ToList();
        var free = new HashSet<int>(); foreach (var k in pl.Links.Links.Where(k => k.Kind != LinkKind.Open && k.Host.Length > 0)) free.Add(Pt(k.Kind == LinkKind.Direct ? k.Node : k.HostCat == Cat.Column ? k.Axis : k.Node, _o.Merge));
        var tied = pl.Links.Links.Where(k => k.Kind == LinkKind.Rigid && k.HostCat == Cat.Column).Select(k => Pt(k.Node, _o.Merge)).ToHashSet(); if (!pl.Extra) foreach (var c in _cols.Where(c => c.Z0 <= pl.Z + 1 && c.Z1 >= pl.Z - 1 && _book.For(c.E).Contains(pl.Lv.Level))) if (!tied.Contains(c.Pt)) free.Add(c.Pt);
        if (pl.Host is not null) foreach (var c in _cols.Where(c => pl.Lv.Get(c.E.Id) is not null)) if (!tied.Contains(c.Pt)) free.Add(c.Pt);
        // koka e çdo pilote është nyje e pllakës: aty mban susta e saj
        pl.Piles.Clear(); pl.PileIds.Clear(); foreach (var s in pl.Slabs.Where(s => s.Kind is SlabKind.Raft or SlabKind.Cap)) if (_p.Elements.FirstOrDefault(e => e.Id == s.Id) is { } cap) foreach (var q in PlanEdit.PilesOf(_p, cap)) { int k = Pt(q.P2.XY, _o.Merge); free.Add(k); double b = PileDemand.Spring(q, _r); pl.PileIds.Add((q.Id, k)); pl.Piles[k] = (s.Id, b + (pl.Piles.TryGetValue(k, out var was) ? was.K : 0)); }
        l = Planar(l, free); if (pl.Slabs.Count > 0) { l.AddRange(Outline(pl, l, walls, free)); foreach (var k in pl.Links.Links.Where(k => k.Kind == LinkKind.Rigid)) { int a = Pt(k.Axis, _o.Merge), b = Pt(k.Node, _o.Merge); if (a != b) l.Add(new Seg(a, b, "", Kind.Tie)); } l = Planar(l, free); var ties = Ties(pl, l, walls); if (ties.Count > 0) { l.AddRange(ties); l = Planar(l, free); } }
        pl.Free = free; pl.Edges = l.Select(e => (e.A, e.B, e.Elem, e.Kind == Kind.Beam)).ToList(); _kinds[pl] = l;
    }
    /// <summary>Skaji i një aksi që mbaron brenda trupit të një elementi tjetër, pa e takuar aksin e tij: lidhja më e shkurtër brenda trupit e mbyll fushën.</summary>
    List<Seg> Ties(Plane pl, List<Seg> net, List<WallEl> walls)
    {
        var body = Body(pl, walls); var res = new List<Seg>(); var at = net.SelectMany(e => new[] { (K: e.A, E: e), (K: e.B, E: e) }).ToLookup(x => x.K, x => x.E);
        foreach (var g in at.Where(g => g.Select(e => Key(e.A, e.B)).Distinct().Count() == 1))
        {
            int k = g.Key, o = g.First().A == k ? g.First().B : g.First().A; P2 q = _pts[k], back = _pts[o] - q; if (back.Len < 700 && at[o].Select(e => Key(e.A, e.B)).Distinct().Count() > 2) continue; double best = 900; P2? hit = null;
            foreach (var e in net)
            {
                if (e.A == k || e.B == k) continue; P2 a = _pts[e.A], v = _pts[e.B] - a; double t = Math.Clamp((q - a).Dot(v) / Math.Max(1, v.Dot(v)), 0, 1); var h = a + v * t; var d = h - q; if (d.Len < 1 || d.Len >= best || d.Unit.Dot(back.Unit) > 0.95 || !body(q + d * 0.5, 100) || !body(q + d * 0.25, 100) || !body(q + d * 0.75, 100)) continue; best = d.Len; hit = h;
            }
            if (hit is { } x) { int j = Pt(x, _o.Merge); if (j != k) res.Add(new Seg(k, j, "", Kind.Tie)); }
        }
        // kulmi i soletës te qoshja e një muri: aksi është gjysmë trashësie më brenda
        foreach (var g in at.Where(g => g.All(e => e.Kind == Kind.Edge)))
        {
            P2 q = _pts[g.Key]; double best = 260; P2? hit = null; foreach (var e in net.Where(e => e.Kind < Kind.Edge)) { P2 a = _pts[e.A], v = _pts[e.B] - a; var h = a + v * Math.Clamp((q - a).Dot(v) / Math.Max(1, v.Dot(v)), 0, 1); if ((h - q).Len < best) { best = (h - q).Len; hit = h; } }
            if (hit is { } x && body(q, 150)) { int j = Pt(x, _o.Merge); if (j != g.Key) res.Add(new Seg(g.Key, j, "", Kind.Tie)); }
        }
        return res;
    }

    readonly Dictionary<Plane, List<Seg>> _kinds = new();
    /// <summary>Copat e trarëve dhe mureve (ose skajet e lira) të një kati, sipas nyjeve të rrjetës.</summary>
    internal IEnumerable<(int A, int B)> Pieces(Plane pl, bool edge) => _kinds[pl].Where(e => edge ? e.Kind == Kind.Edge : e.Kind < Kind.Edge).SelectMany(e => { var s = Sub(e.A, e.B); return Enumerable.Range(0, s.Length - 1).Select(i => (s[i], s[i + 1])); }).Distinct();
    internal int? Find(int pt, double z) => _node.TryGetValue((pt, (int)Math.Round(z)), out int n) ? n : null;
    readonly Dictionary<Plane, Func<P2, double, bool>> _body = new();

    /// <summary>A bie pika brenda (ose deri <c>gap</c> larg) trupit të një trau, muri ose kolone të katit.</summary>
    Func<P2, double, bool> Body(Plane pl, List<WallEl> walls)
    {
        if (_body.TryGetValue(pl, out var f)) return f;
        var polys = pl.Lv.Els.Where(e => e.Cat is Cat.Beam or Cat.Column or Cat.Wall).Select(e => e.Poly).Concat(walls.Select(w => PlanEl.Outline(w.E))).Select(o => (O: o, B: Geo.BoundsOf(o))).ToList();
        return _body[pl] = (q, gap) => polys.Any(x => q.X > x.B.MinX - gap && q.X < x.B.MaxX + gap && q.Y > x.B.MinY - gap && q.Y < x.B.MaxY + gap && (Geo.Inside(x.O, q) || gap > 0 && Geo.DistToPoly(x.O, q) <= gap));
    }

    /// <summary>Skajet e lira të soletave (ballkonet, hapjet): pjesa e konturit që nuk shtrihet mbi tra ose mur, e zgjatur deri te aksi më i afërt.</summary>
    List<Seg> Outline(Plane pl, List<Seg> net, List<WallEl> walls, HashSet<int> free)
    {
        var body = Body(pl, walls); var res = new List<Seg>();
        foreach (var s in pl.Slabs) foreach (var ring in s.Holes.Prepend(s.Outer))
            {
                var o = Thin(ring); int n = o.Count; if (n < 3) continue; double s0 = 0, per = Enumerable.Range(0, n).Sum(i => (o[(i + 1) % n] - o[i]).Len); var got = new List<(double S0, int A, double S1, int B)>();
                var open = new List<(int I, P2 A, P2 V, double Len, double S0, double From, double To)>();
                for (int i = 0; i < n; i++)
                {
                    P2 a = o[i], b = o[(i + 1) % n], v = b - a; double len = v.Len; if (len < 20) { s0 += len; continue; } v = v / len; int k = Math.Max(1, (int)Math.Ceiling(len / 50)); double from = -1;
                    for (int j = 0; j <= k; j++)
                    {
                        bool clear = j < k && !body(a + v * (len * (j + 0.5) / k), 60); if (clear && from < 0) from = len * j / k; if (clear || from < 0) continue; open.Add((i, a, v, len, s0, from, len * j / k)); from = -1;
                    }
                    s0 += len;
                }
                // copa nën 15 cm nuk duhet, veç kur është bishti i një skaji të hapur te qoshja: pa të kontura nuk mbyllet dhe gjithë brezi jashtë mureve do të humbiste
                bool Long((int I, P2 A, P2 V, double Len, double S0, double From, double To) x) => x.To - x.From > 150 || x.To - x.From > x.Len - 1;
                for (int i = 0; i < open.Count; i++)
                {
                    var x = open[i]; var (y, z) = (open[(i + 1) % open.Count], open[(i - 1 + open.Count) % open.Count]); double Ring(double s) => Math.Min((s % per + per) % per, (-s % per + per) % per);
                    bool tail = x.To > x.Len - 1 && y.From < 1 && Long(y) && Ring(y.S0 - x.S0 - x.Len) < 21 || x.From < 1 && z.To > z.Len - 1 && Long(z) && Ring(x.S0 - z.S0 - z.Len) < 21;
                    if (Long(x) || tail && y.I != x.I) { var g = Put(x.A, x.V, x.Len, x.From, x.To); got.Add((x.S0 + x.From, g.A, x.S0 + x.To, g.B)); }
                }
                // pjesa e shkurtër mes dy copave (kolona ose fundi i murit te skaji) mbyllet, që fusha të mos mbetet e hapur
                for (int i = 0; i < got.Count; i++) { var x = got[i]; var y = got[(i + 1) % got.Count]; double gap = (y.S0 - x.S1 + per) % per; if (x.B != y.A && gap < 1500) res.Add(new Seg(x.B, y.A, "", Kind.Edge)); }
            }
        return res;
        (int A, int B) Put(P2 a, P2 v, double len, double t0, double t1)
        {
            int x = End(a + v * t0, v * -1, t0 > 1), y = End(a + v * t1, v, t1 < len - 1); if (x == y) return (x, y); res.Add(new Seg(x, y, "", Kind.Edge)); return (x, y);
        }
        int End(P2 q, P2 u, bool cut)
        {
            // skaji që hyn te një trup shkon te aksi i tij; kulmi i lirë mbetet kulm
            if (!cut && !body(q, 60)) return Pt(q, _o.Merge); double best = 700; P2? hit = null;
            foreach (var e in net) { P2 p = _pts[e.A], w = _pts[e.B] - p; double den = u.Cross(w); if (Math.Abs(den) < 0.1 * w.Len) continue; double t = (p - q).Cross(w) / den, m = (p - q).Cross(u) / den; if (t < -60 || t > best || m < -0.001 || m > 1.001) continue; best = Math.Max(t, 0); hit = p + w * m; }
            if (hit is { } h) return Pt(h, _o.Merge); int near = net.SelectMany(e => new[] { e.A, e.B }).Concat(free).Distinct().Where(i => (_pts[i] - q).Len < 600).OrderBy(i => (_pts[i] - q).Len).FirstOrDefault(-1); return near >= 0 ? near : Pt(q, _o.Merge);
        }
    }

    /// <summary>Kontura pa kulmet që nuk e ndryshojnë formën me më shumë se 40 mm (harqet me shumë copa).</summary>
    static List<P2> Thin(IReadOnlyList<P2> o)
    {
        int n = o.Count; if (n < 8) return o.ToList(); int far = Enumerable.Range(0, n).MaxBy(i => (o[i] - o[0]).Len); var res = new List<P2>(); Part(0, far); Part(far, n); return res;
        void Part(int i, int j)
        {
            P2 a = o[i], b = o[j % n]; int k = -1; double d = 40; for (int m = i + 1; m < j; m++) { double x = Geo.DistToSeg(o[m], a, b); if (x > d) { d = x; k = m; } }
            if (k < 0) res.Add(a); else { Part(i, k); Part(k, j); }
        }
    }

    void Mesh(Plane pl)
    {
        if (pl.Slabs.Count == 0) return; var body = Body(pl, WallsAt(pl).ToList()); var ids = new List<int>(); var idx = new Dictionary<int, int>(); int I(int k) { if (!idx.TryGetValue(k, out int i)) { idx[k] = i = ids.Count; ids.Add(k); } return i; }
        var edges = new HashSet<(int, int)>(); foreach (var (a, b, _, _) in pl.Edges) { var s = Sub(a, b); for (int i = 0; i + 1 < s.Length; i++) edges.Add(Key(I(s[i]), I(s[i + 1]))); } foreach (int k in pl.Free) I(k);
        var sl = pl.Slabs.Select(s => (S: s, B: Geo.BoundsOf(s.Outer), A: Math.Abs(Geo.Area(s.Outer)))).OrderBy(x => x.A).ToList();
        PlanSheet.SlabEl? Which(P2 q) { foreach (var (s, b, _) in sl) if (q.X >= b.MinX && q.X <= b.MaxX && q.Y >= b.MinY && q.Y <= b.MaxY && Geo.Inside(s.Outer, q) && !s.Holes.Any(h => Geo.Inside(h, q))) return s; return null; }
        if (ids.Count < 3) return; var m = MeshPlan.Of(ids.Select(k => _pts[k]).ToList(), edges.ToList(), _o.Mesh, q => Which(q) is not null ? 1 : body(q, 0) ? -1 : 0);
        var map = ids.ToList(); for (int i = ids.Count; i < m.Pts.Count; i++) map.Add(New(m.Pts[i], false));
        var fs = m.Faces.Select(f => { var c = f.Aggregate(new P2(0, 0), (s, i) => s + m.Pts[i]) / f.Length; return new Face { P = f.Select(i => map[i]).ToArray(), C = c, Slab = Which(c) }; }).ToList();
        // pjesa mbi trarë dhe mure merr soletën e fushës së vet
        foreach (var z in Enumerable.Range(0, fs.Count).GroupBy(i => m.Zone[i])) { var main = z.Where(i => fs[i].Slab is not null).GroupBy(i => fs[i].Slab).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key ?? sl.OrderBy(x => Geo.DistToPoly(x.S.Outer, fs[z.First()].C)).First().S; foreach (int i in z) fs[i].Slab ??= main;
            // konsoli i plotë përtej traut të një dyshemeje me traveta njëdrejtimëshe: brezi mbi traun është i konsolit, përndryshe ai mbetet pa lidhje me traun (travetat njëdrejtimëshe nuk janë pllakë)
            if (main.Kind != SlabKind.JoistOne) foreach (int i in z) if (fs[i].Slab!.Kind == SlabKind.JoistOne && body(fs[i].C, 0)) fs[i].Slab = main; }
        pl.Faces = fs; Lost(pl, m, Which, body);
    }

    /// <summary>
    /// Pjesa e një plake që nuk mori rrjetë (kontura nuk u mbyll): thuhet me sipërfaqen dhe vendin, se përndryshe pesha dhe ngurtësia e saj do të mungonin pa u
    /// vënë re. Rrjeta shkon deri te akset, ndaj rripi i ngushtë përtej tyre nuk është mungesë: numërohet kur ka pjesë më larg se 40 cm prej saj, jashtë trupit të trarëve e mureve.
    /// </summary>
    void Lost(Plane pl, MeshPlan m, Func<P2, PlanSheet.SlabEl?> which, Func<P2, double, bool> body)
    {
        const double cell = 1000, near = 400; var at = new Dictionary<(int, int), List<List<P2>>>();
        foreach (var f in m.Faces) { var q = f.Select(i => m.Pts[i]).ToList(); var b = Geo.BoundsOf(q); for (int i = (int)Math.Floor((b.MinX - near) / cell); i <= (int)Math.Floor((b.MaxX + near) / cell); i++) for (int j = (int)Math.Floor((b.MinY - near) / cell); j <= (int)Math.Floor((b.MaxY + near) / cell); j++) { if (!at.TryGetValue((i, j), out var l)) at[(i, j)] = l = new(); l.Add(q); } }
        bool In(P2 q, double gap) => at.TryGetValue(((int)Math.Floor(q.X / cell), (int)Math.Floor(q.Y / cell)), out var l) && l.Any(t => Geo.Inside(t, q) || Geo.DistToPoly(t, q) < gap);
        foreach (var s in pl.Slabs)
        {
            double all = Math.Abs(Geo.Area(s.Outer)) - s.Holes.Sum(h => Math.Abs(Geo.Area(h))); if (all < 1e6) continue; double d = Math.Max(250, Math.Sqrt(all / 4000)); var b = Geo.BoundsOf(s.Outer); var none = new List<P2>();
            for (double x = b.MinX + d / 2; x < b.MaxX; x += d) for (double y = b.MinY + d / 2; y < b.MaxY; y += d) { var q = new P2(x, y); if (!In(q, 20) && which(q)?.Id == s.Id) none.Add(q); }
            double lost = none.Count * d * d / 1e6; if (none.Count(q => !In(q, near) && !body(q, 0)) * d * d < 1e6) continue; var c = none.Aggregate(new P2(0, 0), (u, q) => u + q) / none.Count; c = none.MinBy(q => (q - c).Len);
            _m.Issues.Add(new(IssueKind.Ask, $"{Num.F(lost)} m² nga {Num.F(all / 1e6)} m² të pllakës nuk hynë te modeli i analizës: kontura e saj nuk mbyllet te akset e trarëve ose mureve. Zgjate deri te ato, ose ndaje pllakën", new[] { s.Id }, new P3(pl.Back(c).X, pl.Back(c).Y, pl.Z), IssueCode.Other));
        }
    }

    // ================================================================= elementet

    int MatOf(Element? e, bool bare = false)
    {
        string c = _r.ClassOf(e); double g = bare ? 0 : 25;
        if (_m.Materials.FirstOrDefault(m => m.Class == c && m.Gamma == g) is { } f) return f.Id; _m.Materials.Add(new(_m.Materials.Count + 1, c, StructModel.Ecm(c), g)); return _m.Materials.Count;
    }
    int ThkOf(double t) { t = Math.Round(t); if (_m.Thicknesses.FirstOrDefault(x => x.T == t) is { } f) return f.Id; _m.Thicknesses.Add(new(_m.Thicknesses.Count + 1, $"t={Num.Cm(t)}", t)); return _m.Thicknesses.Count; }
    int SecOf(string name, bool round, double h, double b) { h = Math.Round(h); b = Math.Round(b); if (_m.Sections.FirstOrDefault(x => x.Round == round && x.H == h && x.B == b && x.Name == name) is { } f) return f.Id; _m.Sections.Add(new(_m.Sections.Count + 1, name, round, h, b)); return _m.Sections.Count; }
    double AreaOf(int[] n) { var p = n.Select(i => _m.At(i)).ToList(); P3 X(P3 a, P3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); double s = X(p[1] - p[0], p[2] - p[0]).Len / 2; return n.Length == 4 ? s + X(p[2] - p[0], p[3] - p[0]).Len / 2 : s; }

    void WallPlates()
    {
        // rreshtat: kuotat e kateve, pragjet dhe arkitrat e të gjithë mureve të atij kati, pastaj hapi i rrjetës
        var marks = _walls.SelectMany(w => w.E.Openings.SelectMany(o => new[] { Math.Min(w.E.P1.Z, w.E.P2.Z) + o.Sill, Math.Min(w.E.P1.Z, w.E.P2.Z) + o.Head })).Select(z => Math.Round(z)).Distinct().OrderBy(z => z).ToList(); var rows = new Dictionary<(double, double), List<double>>();
        List<double> Rows(double a, double b)
        {
            if (rows.TryGetValue((a, b), out var r)) return r; var main = new List<double> { a }; foreach (double z in marks) if (z > main[^1] + 100 && z < b - 100) main.Add(z); main.Add(b); r = new();
            for (int i = 0; i + 1 < main.Count; i++) { int n = Math.Max(1, (int)Math.Ceiling((main[i + 1] - main[i]) / _o.Mesh - 0.15)); for (int k = 0; k < n; k++) r.Add(Math.Round(main[i] + (main[i + 1] - main[i]) * k / n)); } r.Add(b); return rows[(a, b)] = r;
        }
        foreach (var w in _walls)
        {
            var zs = Between(w.E, w.Z0, w.Z1).ToList(); var l = Enumerable.Range(0, zs.Count - 1).SelectMany(i => Rows(zs[i], zs[i + 1]).Skip(i > 0 ? 1 : 0)).ToList(); var ks = new List<int> { w.Chain[0] }; for (int i = 0; i + 1 < w.Chain.Count; i++) ks.AddRange(Sub(w.Chain[i], w.Chain[i + 1]).Skip(1));
            double b = Math.Min(w.E.P1.Z, w.E.P2.Z); int mat = MatOf(w.E), thk = ThkOf(w.E.B), made = 0;
            for (int i = 0; i + 1 < ks.Count; i++) for (int j = 0; j + 1 < l.Count; j++)
                {
                    double u = w.U((_pts[ks[i]] + _pts[ks[i + 1]]) / 2), z = (l[j] + l[j + 1]) / 2 - b; if (w.E.Openings.Any(o => u > o.Offset && u < o.Offset + o.Width && z > o.Sill && z < o.Head)) continue;
                    var n = new[] { NodeOf(ks[i], l[j]), NodeOf(ks[i + 1], l[j]), NodeOf(ks[i + 1], l[j + 1]), NodeOf(ks[i], l[j + 1]) }; _m.Plates.Add(new() { Id = _next++, Elem = w.E.Id, Cat = Cat.Wall, N = n, Thk = thk, Mat = mat, Area = AreaOf(n) }); made++;
                }
            if (made == 0) _m.Issues.Add(new(IssueKind.Ask, "Muri mbulohet i gjithi nga hapjet: nuk hyn te modeli", new[] { w.E.Id }, w.E.P1, IssueCode.HiddenWall));
        }
    }

    void ColumnBars()
    {
        // kolona te muri ndahet në të njëjtat kuota me rrjetën e tij
        var tie = _planes.SelectMany(pl => pl.Links.Links).Where(l => l.Cat == Cat.Wall && l.HostCat == Cat.Column && l.Kind == LinkKind.Rigid).Select(l => (Host: l.Host, W: Pt(l.Axis, _o.Merge))).Distinct().ToLookup(x => x.Host, x => x.W);
        foreach (var c in _cols)
        {
            var zs = Between(c.E, c.Z0, c.Z1).ToHashSet(); foreach (int k in tie[c.E.Id].Append(c.Pt)) if (_at.TryGetValue(k, out var l)) foreach (int z in l) if (z > c.Z0 && z < c.Z1) zs.Add(z);
            var s = Vk.Core.Section.Of(c.E); int sec; double ang = c.E.Angle * 180 / Math.PI;
            if (s.Kind == ShapeKind.Circle) sec = SecOf($"K {s.Label}", true, s.D, s.D);
            else if (s.IsRect) sec = SecOf($"K {s.Label}", false, s.B, s.H);
            else
            {
                // drejtkëndëshi me të njëjtën sipërfaqe dhe të njëjtin raport inercish
                var (ix, iy) = Inertia(s); double k = Math.Sqrt(iy / ix), a = s.Area; double bx = Math.Sqrt(a * k), by = a / bx; sec = SecOf($"K {s.Label}", false, bx, by); if (_odd.Add(s.Label)) _m.Issues.Add(new(IssueKind.Solved, $"Kolona {s.Label}: seksion i barazvlershëm {Num.Cm(bx)}x{Num.Cm(by)} me të njëjtën sipërfaqe", new[] { c.E.Id }, c.E.P1, IssueCode.Shape));
            }
            var o = zs.OrderBy(z => z).ToList(); int mat = MatOf(c.E); for (int i = 0; i + 1 < o.Count; i++) _m.Bars.Add(new() { Id = _next++, Elem = c.E.Id, Cat = Cat.Column, A = NodeOf(c.Pt, o[i]), B = NodeOf(c.Pt, o[i + 1]), Sec = sec, Mat = mat, Angle = Math.Round(ang, 3) });
        }
    }
    readonly HashSet<string> _odd = new();
    static (double Ix, double Iy) Inertia(Section s)
    {
        var o = s.Outline; var c = Geo.Centroid(o.ToList()); double ix = 0, iy = 0; for (int i = 0; i < o.Count; i++) { P2 a = o[i] - c, b = o[(i + 1) % o.Count] - c; double k = a.Cross(b); ix += k * (a.Y * a.Y + a.Y * b.Y + b.Y * b.Y) / 12; iy += k * (a.X * a.X + a.X * b.X + b.X * b.X) / 12; }
        return (Math.Abs(ix), Math.Abs(iy));
    }

    void BeamBars()
    {
        var el = _p.Of(Cat.Beam).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var pl in _planes)
        {
            // soleta në çdo anë të trarit: betoni i saj mbi tra numërohet te pllaka
            var side = new Dictionary<(int, int), double>(); foreach (var f in pl.Faces) for (int i = 0; i < f.P.Length; i++) { var k = Key(f.P[i], f.P[(i + 1) % f.P.Length]); if (JoistOwn(f.Slab!) is null) side[k] = side.GetValueOrDefault(k) + 20 * Takedown.SlabOwn(f.Slab!.Kind, f.Slab.H > 0 ? f.Slab.H : _r.DefaultSlab, f.Slab.Joist, _r); }
            var cols = _cols.Where(c => c.Z1 >= pl.Z - 1 && c.Z0 < pl.Z - 1).Select(c => PlanEl.Outline(c.E, true)).Select(o => (O: o, B: Geo.BoundsOf(o))).ToList(); var used = new HashSet<(int, int)>();
            foreach (var (a, b, id, beam) in pl.Edges)
            {
                if (!beam || !el.TryGetValue(id, out var e)) continue; var s = Sub(a, b); int sec = SecOf($"T {Num.Cm(e.B)}x{Num.Cm(e.H)}", false, e.H, e.B), mat = MatOf(e);
                for (int i = 0; i + 1 < s.Length; i++)
                {
                    P2 p = _pts[s[i]], q = _pts[s[i + 1]]; int air = Enumerable.Range(0, 10).Count(j => { var x = p + (q - p) * ((j + 0.5) / 10); return !cols.Any(c => x.X > c.B.MinX && x.X < c.B.MaxX && x.Y > c.B.MinY && x.Y < c.B.MaxY && Geo.Inside(c.O, x)); });
                    // dy trarë mbi të njëjtën vijë: i dyti nuk peshon dy herë
                    double w = used.Add(Key(s[i], s[i + 1])) ? Math.Max(0, 1 - side.GetValueOrDefault(Key(s[i], s[i + 1])) / Math.Max(1, e.H)) * air / 10 : 0;
                    _m.Bars.Add(new() { Id = _next++, Elem = id, Cat = Cat.Beam, A = NodeOf(s[i], pl.Z), B = NodeOf(s[i + 1], pl.Z), Sec = sec, Mat = mat, Weight = Math.Round(w, 3) });
                }
            }
        }
    }

    void SlabPlates()
    {
        var el = _p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        var thin = new List<(Plane Pl, Face F, double T)>(); var top = new Dictionary<string, double>(); foreach (var pl in _planes) foreach (var f in pl.Faces)
            {
                // travetat në një drejtim nuk janë pllakë: ngarkesa e tyre shkon te trarët që i mbajnë; shtresa mbi to vetëm i lidh në plan
                var s = f.Slab!; if (s.Kind == SlabKind.JoistOne) { f.Out = true; if (!top.TryGetValue(s.Id, out double ct)) top[s.Id] = ct = _r.JoistDiaphragm ? Math.Min(_r.WithJoist(s.Joist).JoistTopping, s.H > 0 ? s.H : _r.DefaultSlab) : 0; if (ct >= 20) thin.Add((pl, f, ct)); continue; } double h = s.H > 0 ? s.H : _r.DefaultSlab, t = h; bool cross = s.Kind == SlabKind.JoistCross; if (cross) t = Waffle(h, _r.WithJoist(s.Joist));
                var n = f.P.Select(k => NodeOf(k, pl.Z)).ToArray(); f.Plate = _next; _m.Plates.Add(new() { Id = _next++, Elem = s.Id, Cat = Cat.Slab, N = n, Thk = ThkOf(t), Mat = MatOf(el.GetValueOrDefault(s.Id), cross), Area = AreaOf(n) });
            }
        Skins(thin, el);
    }

    /// <summary>
    /// Diafragma e travetave në një drejtim: shtresa mbi blloqe si pllakë pa peshë, me rrjetën e soletës, deri te trarët dhe muret. Në plan është e ngurtë, në përkulje
    /// e hollë (5 cm: rreth 0.3 % e një trau 30x50 për metër). Çdo pjesë e lidhur e soletës është diafragmë më vete: vrimat, pusetat, kullat dhe katet e ndara mbeten siç
    /// janë vizatuar. Pjesa që nuk prek të paktën dy nyje të strukturës nuk shkon.
    /// </summary>
    void Skins(List<(Plane Pl, Face F, double T)> thin, Dictionary<string, Element> el)
    {
        if (thin.Count == 0) return; var hard = _m.Bars.SelectMany(b => new[] { b.A, b.B }).Concat(_m.Plates.SelectMany(p => p.N)).ToHashSet();
        foreach (var g in thin.GroupBy(x => x.Pl))
        {
            var up = new Dictionary<int, int>(); int Root(int x) { while (up.TryGetValue(x, out int y) && y != x) x = y; return x; } foreach (var (_, f, _) in g) foreach (int k in f.P) { up.TryAdd(k, k); up[Root(k)] = Root(f.P[0]); }
            int z = (int)Math.Round(g.Key.Z); var on = up.Keys.Where(k => _node.TryGetValue((k, z), out int n) && hard.Contains(n)).GroupBy(Root).Where(x => x.Count() > 1).Select(x => x.Key).ToHashSet();
            foreach (var (pl, f, t) in g) if (on.Contains(Root(f.P[0]))) { var n = f.P.Select(k => NodeOf(k, pl.Z)).ToArray(); _m.Plates.Add(new() { Id = _next++, Elem = f.Slab!.Id, Cat = Cat.Slab, N = n, Thk = ThkOf(t), Mat = MatOf(el.GetValueOrDefault(f.Slab.Id), true), Area = AreaOf(n), Skin = true }); }
        }
        foreach (int n in _m.Plates.Where(p => p.Skin).SelectMany(p => p.N)) if (!hard.Contains(n)) Soft.Add(n);
    }
    /// <summary>Nyjet që i mban vetëm shtresa e hollë: asnjë ngarkesë nuk bie mbi to.</summary>
    internal readonly HashSet<int> Soft = new();

    /// <summary>Trashësia e pllakës së plotë me të njëjtën ngurtësi në përkulje si travetat e kryqëzuara (mm).</summary>
    static double Waffle(double h, Urim j)
    {
        double i = j.JoistRib + j.JoistBlock, tf = Math.Min(j.JoistTopping, h), hw = h - tf, a1 = i * tf, a2 = j.JoistRib * hw, y = (a1 * tf / 2 + a2 * (tf + hw / 2)) / (a1 + a2), inertia = i * tf * tf * tf / 12 + a1 * Math.Pow(y - tf / 2, 2) + j.JoistRib * hw * hw * hw / 12 + a2 * Math.Pow(tf + hw / 2 - y, 2);
        return Math.Pow(12 * inertia / i, 1.0 / 3);
    }

    // ================================================================= lidhjet dhe mbështetjet

    void Links()
    {
        void Tie(int m, int s, double z) { int iz = (int)Math.Round(z); if (m != s && _node.TryGetValue((m, iz), out int a) && _node.TryGetValue((s, iz), out int b)) _rigid.Add((a, b)); }
        foreach (var pl in _planes) foreach (var l in pl.Links.Links.Where(l => l.Kind == LinkKind.Rigid))
            {
                int m = Pt(l.Node, _o.Merge), s = l.Cat == Cat.Column ? _cols.FirstOrDefault(c => c.E.Id == l.Elem)?.Pt ?? -1 : Pt(l.Axis, _o.Merge); if (s < 0) continue;
                if (l.Cat == Cat.Wall) { if (l.HostCat == Cat.Column && _at.TryGetValue(s, out var zs)) foreach (int z in zs) Tie(m, s, z); else Tie(m, s, pl.Z); } else Tie(m, s, pl.Z);
            }
        var col = _m.Bars.Where(b => b.Cat == Cat.Column).SelectMany(b => new[] { b.A, b.B }).ToHashSet(); var up = new Dictionary<int, int>(); int Root(int x) { while (up.TryGetValue(x, out int y) && y != x) x = y; return x; }
        foreach (var (m, s) in _rigid) { int a = Root(m), b = Root(s); if (a == b) continue; if (col.Contains(b) && !col.Contains(a)) (a, b) = (b, a); up[b] = a; up.TryAdd(a, a); }
        foreach (var g in up.Keys.GroupBy(Root).OrderBy(g => g.Key)) { var l = g.Where(x => x != g.Key).OrderBy(x => x).ToList(); if (l.Count > 0) _m.Rigids.Add((g.Key, l)); }
    }

    internal bool OnSoil(PlanSheet.SlabEl s, Plane pl) => Raft(s, pl);
    /// <summary>Mbi tokë: radieri, themelet, kokat dhe fundi i gropës së ashensorit (kur kati është i themelit, jo gropë e varur).</summary>
    bool Raft(PlanSheet.SlabEl s, Plane pl) => s.Kind is SlabKind.Raft or SlabKind.Footing or SlabKind.Cap || s.Kind == SlabKind.Pit && (pl.Floor is { Lowest: true } || pl.Slabs.Any(x => x.Kind is SlabKind.Raft or SlabKind.Footing or SlabKind.Cap)) || pl.Floor is { Lowest: true } && (RaftRx.IsMatch(s.Type + " " + s.Mark) || s.H >= 400 && _cols.Any(c => c.Z0 <= pl.Z + 1 && c.Z1 > pl.Z && Geo.Inside(s.Outer, _pts[c.Pt])));

    void Supports()
    {
        var area = new Dictionary<int, double>(); var t = _m.Plates.ToDictionary(x => x.Id);
        // pllaka mbi pilota: susta e çdo pilote te koka e saj, jo toka nën pllakë
        var on = _planes.ToDictionary(pl => pl, pl => pl.Piles.Where(x => _node.ContainsKey((x.Key, (int)Math.Round(pl.Z)))).ToList());
        foreach (var pl in _planes) foreach (var (k, x) in on[pl]) _m.Springs[_node[(k, (int)Math.Round(pl.Z))]] = Math.Round(x.K, 1);
        foreach (var pl in _planes) foreach (var (id, k) in pl.PileIds) if (_node.TryGetValue((k, (int)Math.Round(pl.Z)), out int nd)) _m.PileNodes[id] = nd;
        // gropa brenda radierit mbi pilota: e mban radieri
        bool Piled(PlanSheet.SlabEl s, Plane pl) => on[pl].Any(x => x.Value.Slab == s.Id || s.Kind == SlabKind.Pit && pl.Slabs.Any(b => b.Id == x.Value.Slab && Geo.Inside(b.Outer, Geo.Centroid(s.Outer))));
        _m.Piles = on.Values.Sum(x => x.Count); var capped = _planes.SelectMany(pl => pl.Faces.Where(f => !f.Out && f.Slab is { } s && Piled(s, pl))).SelectMany(f => t[f.Plate].N).ToHashSet();
        foreach (var pl in _planes) foreach (var f in pl.Faces.Where(f => !f.Out && Raft(f.Slab!, pl) && !Piled(f.Slab!, pl))) { var p = t[f.Plate]; foreach (int n in p.N) area[n] = area.GetValueOrDefault(n) + p.Area / p.N.Length; }
        foreach (var (n, a) in area) _m.Springs[n] = Math.Round(a / 1e6 * _r.SoilKs, 1);
        // një nyje e vetme e mbajtur nuk e ndal pllakën të rrotullohet në planin e vet
        foreach (var pl in _planes) foreach (var g in on[pl].GroupBy(x => x.Value.Slab).Where(g => g.Count() == 1))
                _m.Held.AddRange(pl.Faces.Where(f => !f.Out && f.Slab?.Id == g.Key).SelectMany(f => t[f.Plate].N).Where(n => !_m.Springs.ContainsKey(n)));
        var once = _m.Held.Distinct().Order().ToList(); _m.Held.Clear(); _m.Held.AddRange(once);
        // këmbët e tjera që nuk i mban asgjë poshtë: themeli i vet
        var low = new Dictionary<int, double>(); var foot = _walls.GroupBy(w => w.E.Id).ToDictionary(g => g.Key, g => g.First().Z0); foreach (var b in _m.Bars.Where(b => b.Cat == Cat.Column)) Low(b.A, b.B, true);
        foreach (var p in _m.Plates.Where(p => p.Cat == Cat.Wall)) { bool at = Math.Abs(_m.At(p.N[0]).Z - foot[p.Elem]) < 2; Low(p.N[0], p.N[3], at); Low(p.N[1], p.N[2], at); }
        // fundi i vërtetë i elementit, jo pjesa mbi një derë
        // muret e pishinës mbi kat i mban fundi i saj
        var pool = _planes.Where(x => x.Host is not null).SelectMany(x => x.Faces).SelectMany(f => t[f.Plate].N).ToHashSet();
        void Low(int a, int b, bool at) { low[b] = double.MaxValue; if (at && !low.ContainsKey(a)) low[a] = _m.At(a).Z; }
        var held = _m.Bars.Where(b => b.Cat == Cat.Beam).SelectMany(b => new[] { b.A, b.B }).Concat(_m.Rigids.SelectMany(r => r.Slaves)).ToHashSet(); var slab = _m.Plates.Where(p => p.Cat == Cat.Slab && !p.Skin).SelectMany(p => p.N).ToHashSet(); var air = new List<int>();
        foreach (var (n, z) in low.Where(x => x.Value < double.MaxValue && !_m.Springs.ContainsKey(x.Key) && !capped.Contains(x.Key) && !pool.Contains(x.Key)))
        {
            // ka kat poshtë saj: ose e mban trau dhe soleta, ose i mungon mbështetja
            var q = _m.At(n).XY; bool below = _planes.Any(pl => pl.Z < z - 1500 && pl.Slabs.Any(s => Geo.Inside(s.Outer, q))); if (!below) _m.Fixed.Add(n); else if (!held.Contains(n) && !slab.Contains(n)) air.Add(n);
        }
        // pa themel ndërsa të tjerat janë mbi tokë: në analizë mbahet fiks dhe merr forca që nuk i ka, prandaj thuhet para dërgimit
        if (_m.Springs.Count > 0 || capped.Count > 0) foreach (var (text, l) in Footings.BareTexts(_p, _r)) _m.Issues.Add(new(IssueKind.Ask, text + " Deri atëherë analiza e mban si të inkastruar.", l.Select(x => x.E.Id).ToArray(), l[0].At));
        _m.Fixed.Sort(); var el = new Dictionary<int, string>(); foreach (var b in _m.Bars) { el.TryAdd(b.A, b.Elem); } foreach (var p in _m.Plates.Where(p => p.Cat == Cat.Wall)) foreach (int n in p.N) el.TryAdd(n, p.Elem);
        foreach (var g in air.GroupBy(n => el.GetValueOrDefault(n) ?? ""))
        {
            if (_p.Elements.FirstOrDefault(e => e.Id == g.Key)?.Cat == Cat.Column) { _m.Issues.Add(new(IssueKind.Error, "Kolona nuk ka asgjë poshtë: as kolonë, as tra, as soletë", new[] { g.Key }, _m.At(g.First()), IssueCode.ColumnAir)); continue; }
            // muri i mbajtur te një pjesë e fundit të tij është në rregull; përndryshe e mbajnë vetëm anët
            int all = _m.Plates.Where(p => p.Elem == g.Key).SelectMany(p => p.N).Distinct().Count(n => low.TryGetValue(n, out double z) && Math.Abs(_m.At(n).Z - foot[g.Key]) < 2); if (g.Count() >= all) _m.Issues.Add(new(IssueKind.Ask, "Muri nuk ka asgjë poshtë: e mbajnë vetëm elementet anash", new[] { g.Key }, _m.At(g.First()), IssueCode.WallAir));
        }
    }

    /// <summary>
    /// A qëndron trupi i ngurtë mbi mbështetjet e tij: susta mban vertikalisht dhe në plan, nyja tjetër e kokës me një pilotë vetëm në plan. Matrica 6×6 e
    /// zhvendosjeve të lira (në metra, me qendër te mbështetjet) nuk duhet të ketë drejtim pa ngurtësi; krahu më i vogël që vlen është 5 cm.
    /// </summary>
    internal static bool Steady(IReadOnlyList<(P3 At, bool Vertical)> on)
    {
        if (on.Count == 0) return false; double cx = on.Average(q => q.At.X), cy = on.Average(q => q.At.Y), cz = on.Average(q => q.At.Z); var m = new double[6, 6];
        void Row(params double[] v) { for (int i = 0; i < 6; i++) for (int j = 0; j < 6; j++) m[i, j] += v[i] * v[j]; }
        foreach (var (q, vertical) in on)
        {
            double x = (q.X - cx) / 1000, y = (q.Y - cy) / 1000, z = (q.Z - cz) / 1000;
            Row(1, 0, 0, 0, z, -y); Row(0, 1, 0, -z, 0, x); Row(0, 0, 0, 0, 0, 1); if (vertical) Row(0, 0, 1, y, -x, 0);
        }
        // eliminimi me pivotin më të madh të diagonales: matrica është simetrike dhe jonegative
        var left = Enumerable.Range(0, 6).ToList();
        while (left.Count > 0)
        {
            int k = left.MaxBy(i => m[i, i]); if (m[k, k] < 0.0025) return false; left.Remove(k);
            foreach (int i in left) { double f = m[i, k] / m[k, k]; foreach (int j in left) m[i, j] -= f * m[k, j]; }
        }
        return true;
    }

    /// <summary>Çdo pjesë duhet të arrijë te një mbështetje; pjesët e shkëputura janë gabim.</summary>
    void Connected()
    {
        var up = Enumerable.Range(0, _m.Nodes.Count + 1).ToArray(); int Root(int x) { while (up[x] != x) x = up[x] = up[up[x]]; return x; } void Join(int a, int b) => up[Root(a)] = Root(b);
        foreach (var b in _m.Bars) Join(b.A, b.B); var solid = _m.Plates.Where(p => !p.Skin).ToList(); foreach (var p in solid) for (int i = 1; i < p.N.Length; i++) Join(p.N[0], p.N[i]); foreach (var (m, s) in _m.Rigids) foreach (int x in s) Join(m, x);
        var ok = _m.Fixed.Concat(_m.Springs.Keys).Select(Root).ToHashSet(); foreach (var g in _m.Bars.Select(b => (N: b.A, b.Elem)).Concat(solid.Select(p => (N: p.N[0], p.Elem))).Where(x => !ok.Contains(Root(x.N))).GroupBy(x => Root(x.N)))
            { var ids = g.Select(x => x.Elem).Distinct().ToList(); _m.Issues.Add(new(IssueKind.Error, ids.Count == 1 ? "Elementi nuk lidhet me strukturën" : $"{ids.Count} elemente nuk lidhen me pjesën tjetër të strukturës", ids, _m.At(g.First().N), IssueCode.Loose)); }
        // pjesa që mbështetet, por rrotullohet lirisht (kolona mbi një pilotë pa tra a soletë sipër): MIDAS nuk e zgjidh dot modelin
        var fix = _m.Fixed.ToHashSet(); var elems = new Dictionary<int, HashSet<string>>(); void In(int n, string e) { int k = Root(n); if (!elems.TryGetValue(k, out var h)) elems[k] = h = new(); h.Add(e); }
        foreach (var b in _m.Bars) In(b.A, b.Elem); foreach (var p in solid) In(p.N[0], p.Elem); var stand = _m.Springs.Keys.Select(n => (N: n, Z: true)).Concat(_m.Held.Select(n => (N: n, Z: false))).ToLookup(x => Root(x.N)); var free = _m.Fixed.Select(Root).ToHashSet();
        foreach (var (k, of) in elems.Where(x => ok.Contains(x.Key) && !free.Contains(x.Key)))
        {
            if (Steady(stand[k].Select(x => (_m.At(x.N), x.Z)).ToList())) continue;
            var ids = of.OrderBy(i => _p.Elements.FirstOrDefault(e => e.Id == i)?.Cat switch { Cat.Column => 0, Cat.Wall => 1, Cat.Beam => 2, _ => 3 }).ThenBy(i => i, StringComparer.Ordinal).ToList(); bool col = _p.Elements.FirstOrDefault(e => e.Id == ids[0])?.Cat == Cat.Column; int piles = _m.PileNodes.Values.Count(n => Root(n) == k);
            _m.Issues.Add(new(IssueKind.Error, $"{(col ? "Kolona" : "Pjesa")} rrëzohet: poshtë e {(piles == 0 ? "mban vetëm një vijë mbështetjesh" : piles == 1 ? "mban vetëm një pilotë" : $"mbajnë vetëm {piles} pilota në një vijë")} dhe sipër nuk e lidh asnjë tra a soletë. Vizato soletën ose traun, ose vendosi pilota edhe në drejtimin tjetër", ids, _m.At(stand[k].First().N), IssueCode.Tilts));
        }
        // skaji që nuk arrin askund, ose konsoli që mbaron fare pranë një mbështetjeje
        foreach (var pl in _planes) foreach (var l in pl.Links.Links.Where(l => l.Kind is LinkKind.Open or LinkKind.Free))
            {
                var near = Analytic.Ahead(_p, pl.Lv, l.Elem, l.End == 1, _o.Ask); if (l.Kind == LinkKind.Free && near is null) continue;
                string text = near is { } n ? $"Skaji i traut mbaron {Num.F(Math.Max(n.Gap, 0) / 10, "0.#")} cm para {(n.Host.Cat == Cat.Column ? "kolonës" : n.Host.Cat == Cat.Wall ? "murit" : "traut tjetër")}: duket si lidhje" : "Skaji i traut nuk arrin te asnjë kolonë, mur ose tra";
                _m.Issues.Add(new(IssueKind.Ask, text, new[] { l.Elem }, new P3(l.Axis.X, l.Axis.Y, pl.Z), IssueCode.BeamEnd, l.End));
            }
        // trau përbri murit: lidhet, por dy trupat preken vetëm me faqe
        var el = _p.Elements.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var pl in _planes) foreach (var l in pl.Links.Links.Where(l => l.Cat == Cat.Beam && l.HostCat == Cat.Wall && l.Kind == LinkKind.Rigid && el.ContainsKey(l.Elem) && el.ContainsKey(l.Host)))
            {
                var b = el[l.Elem]; var w = el[l.Host]; if (w.Path is not null) continue; var u = (b.P2.XY - b.P1.XY).Unit; if (Math.Abs(u.Cross((w.P2.XY - w.P1.XY).Unit)) > 0.17) continue;
                double side = Math.Abs(l.E.Dot(u.Perp)), both = (b.B + w.B) / 2 - side; if (both >= 50) continue;
                _m.Issues.Add(new(IssueKind.Ask, $"Trau e prek murin vetëm anash: aksi i tij është {Num.F(side / 10, "0.#")} cm larg aksit të murit, dhe {(both < 1 ? "asnjë cm" : Num.F(both / 10, "0.#") + " cm")} beton i përbashkët. Zhvendose traun mbi mur, ose vendos kolonë te skaji", new[] { l.Elem }, new P3(l.Axis.X, l.Axis.Y, pl.Z), IssueCode.BeamSide, l.End));
            }
    }

    /// <summary>Çfarë u zgjidh vetë, sipas llojit: për t'u parë te hapi 4.</summary>
    void Sums()
    {
        var all = _planes.SelectMany(p => p.Links.Links).ToList(); static string Cm(double mm) => Num.F(mm / 10, "0.#");
        void S(string title, IEnumerable<ALink> of, Func<List<ALink>, string> text) { var l = of.ToList(); if (l.Count > 0) _m.Solved.Add(new(title, text(l), l.Count, l.Select(x => x.Elem).Distinct().ToList())); }
        string Rigid(List<ALink> l, string direct) { var r = l.Where(x => x.Kind == LinkKind.Rigid).ToList(); return r.Count == 0 ? direct : $"{r.Count} me lidhje të ngurtë, deri {Cm(r.Max(x => x.E.Len))} cm; {(r.Count == l.Count ? "përdredhja llogaritet" : "të tjerat direkt në nyje")}"; }
        bool To(ALink l, Cat c, Cat host) => l.Cat == c && l.HostCat == host && l.Kind is LinkKind.Direct or LinkKind.Rigid;
        S("Trarët te kolonat", all.Where(l => To(l, Cat.Beam, Cat.Column)), l => Rigid(l, "Direkt te nyja e kolonës")); S("Trarët te muret", all.Where(l => To(l, Cat.Beam, Cat.Wall)), _ => "Nyje e përbashkët me rrjetën e murit"); S("Trarët mbi trarë", all.Where(l => To(l, Cat.Beam, Cat.Beam)), _ => "Trau që mban ndahet në nyjen e tyre");
        S("Muret që takohen", all.Where(l => To(l, Cat.Wall, Cat.Wall)), _ => "Nyje të përbashkëta në gjithë lartësinë"); S("Muret te kolonat", all.Where(l => To(l, Cat.Wall, Cat.Column)), l => Rigid(l, "Nyje të përbashkëta në gjithë lartësinë"));
        S("Kolonat mbi kolona", all.Where(l => To(l, Cat.Column, Cat.Column)), l => Rigid(l, "E njëjta nyje në çdo kat")); S("Kolonat mbi tra", all.Where(l => To(l, Cat.Column, Cat.Beam)), _ => "Trau ndahet në nyjen e kolonës së mbjellur"); S("Kolonat mbi mur", all.Where(l => To(l, Cat.Column, Cat.Wall)), _ => "Nyje te rrjeta e murit");
        S("Skajet e lira", all.Where(l => l.Kind == LinkKind.Free), _ => "Konsolat mbeten pa mbështetje në fund");
        var one = _planes.SelectMany(p => p.Slabs).Where(s => s.Kind == SlabKind.JoistOne).Select(s => s.Id).Distinct().ToList(); if (one.Count > 0) _m.Solved.Add(new("Traveta në një drejtim", "Pesha dhe ngarkesat shkojnë te trarët që mbajnë brinjët" + (_m.Plates.Any(p => p.Skin) ? "; shtresa mbi blloqe i lidh në plan" : ""), one.Count, one));
        var over = _planes.Where(x => x.Host is not null).SelectMany(x => x.Slabs).Select(s => s.Id).Distinct().ToList(); if (over.Count > 0) _m.Solved.Add(new("Pishinat mbi kat", "Fundi është pllakë në kuotën e vet dhe uji peshon mbi të; shtytja e ujit te muret llogaritet te K-PI", over.Count, over));
        var soil = Ground.Where(i => _p.Elements.Any(e => e.Id == i && e.Cat != Cat.Wall)).ToList(); if (soil.Count > 0) _m.Solved.Add(new("Pishinat mbi tokë", "Fundi me ujin mbështetet vetë mbi tokë dhe llogaritet te K-PI: nuk ngarkon strukturën", soil.Count, soil));
        if (_m.AsLoad.Count > 0) _m.Solved.Add(new("Shkallët dhe rampat", "Shkojnë si ngarkesë te mbështetjet, jo si pllaka", _m.AsLoad.Count, _m.AsLoad.ToList()));
        foreach (var g in _m.Issues.Where(i => i.Code == IssueCode.Shape).GroupBy(i => i.Text).Take(8)) _m.Solved.Add(new("Seksion i veçantë", g.Key, g.Count(), g.SelectMany(i => i.Elems).ToList()));
    }
}
