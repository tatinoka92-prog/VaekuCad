using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Analysis;

/// <summary>
/// Ngarkesat e modelit: fushat e hapit 3 si trysni mbi pllaka, muret ndarëse dhe vijat te nyjet e pllakës ku bien, shkallët dhe rampat te
/// mbështetjet e tyre, bora, era, spektri i projektimit dhe kombinimet.
/// </summary>
internal sealed partial class StructLoads
{
    readonly StructBuild _b; readonly StructModel _m; readonly VkProject _p; readonly Urim _r; readonly Dictionary<int, StructModel.Plate> _plate;
    readonly Dictionary<StructBuild.Plane, List<(int A, int B)>> _axes = new(); readonly Dictionary<(int, int), List<int>> _near = new();
    readonly Dictionary<StructBuild.Plane, Dictionary<(int, int), List<StructBuild.Face>>> _cells = new();

    public StructLoads(StructBuild b, StructModel m, VkProject p, Urim r) { _b = b; _m = m; _p = p; _r = r; _plate = m.Plates.ToDictionary(x => x.Id); }

    public void Apply()
    {
        _m.Axis = StructModel.AxisOf(_p); _m.Cases.Add(new("G1", "D", "Pesha vetjake", 1, 1)); _m.Cases.Add(new("G2", "D", "Shtresat dhe parapetet", 1, 1)); _m.Cases.Add(new("G3", "D", "Muret ndares dhe vijat", 1, 1));
        foreach (var n in _m.Nodes) if (!_b.Soft.Contains(n.Id)) { var c = ((int)Math.Floor(n.P.X / 2000), (int)Math.Floor(n.P.Y / 2000)); if (!_near.TryGetValue(c, out var l)) _near[c] = l = new(); l.Add(n.Id); }
        var vol = _b.Vol;
        foreach (var pl in _b.Planes.Where(x => x.Floor is not null)) Floor(pl);
        Others(vol); Snow(); Wind(); Soil(); Floats(); Quake(); Combine();
        // MIDAS nuk pranon ngarkesë me vlerë zero: p.sh. përdredhja e rastit te nyja që bie në qendër të masës
        foreach (var k in _m.NodeLoads.Where(x => Math.Max(Math.Abs(x.Value.X), Math.Max(Math.Abs(x.Value.Y), Math.Abs(x.Value.Z))) < 5e-6).Select(x => x.Key).ToList()) _m.NodeLoads.Remove(k); _m.PlateLoads.RemoveAll(x => Math.Abs(x.P) < 5e-6);
        foreach (var c in _m.Cases.Where(c => c.Name != "G1" && !_m.NodeLoads.Keys.Any(k => k.Case == c.Name) && !_m.PlateLoads.Any(x => x.Case == c.Name)).ToList()) { _m.Cases.Remove(c); for (int i = 0; i < _m.Combos.Count; i++) _m.Combos[i] = _m.Combos[i] with { Parts = _m.Combos[i].Parts.Where(x => x.Case != c.Name).ToList() }; }
    }

    // ================================================================= ku bie një forcë

    void Add(string c, int node, P3 f) { var k = (c, node); _m.NodeLoads[k] = _m.NodeLoads.TryGetValue(k, out var o) ? o + f : f; }
    void Down(string c, int node, double kn) { if (Math.Abs(kn) > 1e-9) Add(c, node, new P3(0, 0, -kn)); }

    /// <summary>Forca në një pikë të aksit a–b ndahet te dy skajet me rregullin e levës.</summary>
    void Lever(StructBuild.Plane pl, string c, int a, int b, P2 q, double kn)
    {
        P2 p = _b.At(a), v = _b.At(b) - p; double t = Math.Clamp((q - p).Dot(v) / Math.Max(1, v.Dot(v)), 0, 1); int? x = _b.Find(a, pl.Z), y = _b.Find(b, pl.Z);
        if (x is { } i && y is { } j) { Down(c, i, kn * (1 - t)); Down(c, j, kn * t); } else if ((x ?? y) is { } k) Down(c, k, kn); else Nearest(c, q, pl.Z, kn);
    }
    List<(int A, int B)> Axes(StructBuild.Plane pl) => _axes.TryGetValue(pl, out var l) ? l : _axes[pl] = _b.Pieces(pl, false).ToList();

    /// <summary>Nyja më e afërt e strukturës; para të gjithash ato në të njëjtën kuotë.</summary>
    void Nearest(string c, P2 q, double z, double kn)
    {
        int best = 0; double d = double.MaxValue; var o = ((int)Math.Floor(q.X / 2000), (int)Math.Floor(q.Y / 2000));
        for (int ring = 0; ring < 12; ring++)
        {
            for (int i = -ring; i <= ring; i++) for (int j = -ring; j <= ring; j++) if (Math.Max(Math.Abs(i), Math.Abs(j)) == ring && _near.TryGetValue((o.Item1 + i, o.Item2 + j), out var l))
                        foreach (int n in l) { var p = _m.At(n); double dz = Math.Abs(p.Z - z), x = (p.XY - q).Len + (dz <= 600 ? 0.2 * dz : 2 * dz); if (x < d) { d = x; best = n; } }
            if (best > 0 && d < ring * 2000) break;
        }
        if (best > 0) Down(c, best, kn);
    }

    /// <summary>Te soleta me traveta në një drejtim: ngarkesa shkon te dy trarët që i mbajnë travetat, sipas largësisë.</summary>
    void Along(StructBuild.Plane pl, string c, P2 q, P2 u, double kn)
    {
        (double T, int A, int B)? f = null, g = null;
        foreach (var (a, b) in Axes(pl))
        {
            P2 p = _b.At(a), w = _b.At(b) - p; double den = u.Cross(w); if (Math.Abs(den) < 0.05 * w.Len) continue; double t = (p - q).Cross(w) / den, m = (p - q).Cross(u) / den; if (m < -1e-6 || m > 1 + 1e-6) continue;
            if (t >= 0 && (f is null || t < f.Value.T)) f = (t, a, b); if (t < 0 && (g is null || t > g.Value.T)) g = (t, a, b);
        }
        if (f is { } x && g is { } y) { double s = x.T - y.T; Lever(pl, c, x.A, x.B, q + u * x.T, kn * -y.T / s); Lever(pl, c, y.A, y.B, q + u * y.T, kn * x.T / s); } else if ((f ?? g) is { } o) Lever(pl, c, o.A, o.B, q + u * o.T, kn); else Nearest(c, q, pl.Z, kn);
    }

    StructBuild.Face? FaceAt(StructBuild.Plane pl, P2 q)
    {
        if (!_cells.TryGetValue(pl, out var d))
        {
            _cells[pl] = d = new(); foreach (var f in pl.Faces) { var b = Geo.BoundsOf(f.P.Select(_b.At).ToList()); for (int i = (int)Math.Floor(b.MinX / 1000); i <= (int)Math.Floor(b.MaxX / 1000); i++) for (int j = (int)Math.Floor(b.MinY / 1000); j <= (int)Math.Floor(b.MaxY / 1000); j++) { if (!d.TryGetValue((i, j), out var l)) d[(i, j)] = l = new(); l.Add(f); } }
        }
        return d.TryGetValue(((int)Math.Floor(q.X / 1000), (int)Math.Floor(q.Y / 1000)), out var c) ? c.FirstOrDefault(f => Geo.Inside(f.P.Select(_b.At).ToList(), q)) : null;
    }

    void Drop(StructBuild.Plane pl, string c, P2 q, double kn, LoadPlan plan)
    {
        var f = FaceAt(pl, q);
        if (f is { Out: true }) { Along(pl, c, q, Rib(pl, plan, f.C), kn); return; }
        if (f is not null)
        {
            // koordinatat e trekëndëshit ku bie pika: rezultantja dhe vendi i saj ruhen
            for (int k = 1; k + 1 < f.P.Length; k++)
            {
                P2 a = _b.At(f.P[0]), u = _b.At(f.P[k]) - a, v = _b.At(f.P[k + 1]) - a, w = q - a; double d = u.Cross(v), s = w.Cross(v) / d, t = u.Cross(w) / d; if (k + 2 < f.P.Length && (s < -1e-6 || t < -1e-6 || s + t > 1 + 1e-6)) continue;
                var n = _plate[f.Plate].N; Down(c, n[0], kn * (1 - s - t)); Down(c, n[k], kn * s); Down(c, n[k + 1], kn * t); return;
            }
        }
        var e = Axes(pl).Select(x => (x.A, x.B, D: Geo.DistToSeg(q, _b.At(x.A), _b.At(x.B)))).OrderBy(x => x.D).FirstOrDefault(); if (e.D < 1500 && (e.A, e.B) != (0, 0)) Lever(pl, c, e.A, e.B, q, kn); else Nearest(c, q, pl.Z, kn);
    }

    /// <summary>Fusha e vetë soletës kur pishina dhe soleta mbi të bien njëra mbi tjetrën në plan.</summary>
    internal static LoadField? Own(LoadField? d, StructBuild.Plane pl, LoadPlan plan, P2 q, PlanSheet.SlabEl? s)
    {
        if (d is null || s is null || d.Slab.Id == s.Id || d.Slab.Kind != SlabKind.Pool && s.Kind != SlabKind.Pool) return d;
        var o = pl.Back(q); return plan.Fields.Where(f => f.Slab.Id == s.Id).MinBy(f => (f.At - o).Len) ?? d;
    }
    static LoadField? FieldOf(StructBuild.Plane pl, LoadPlan plan, P2 q) { var o = pl.Back(q); return plan.FieldAt(o) ?? plan.Fields.MinBy(f => (f.At - o).Len); }
    P2 Rib(StructBuild.Plane pl, LoadPlan plan, P2 q) { var f = FieldOf(pl, plan, q); if (f is null || f.Rib.Len < 0.5) return new P2(1, 0); return (pl.To(f.At + f.Rib * 1000) - pl.To(f.At)).Unit; }

    // ================================================================= një kat

    /// <summary>Rasti i ngarkesës së përkohshme sipas kategorisë, me ψ-të e saj.</summary>
    string Live(LoadUse u)
    {
        bool water = u.Cat.Length == 0 || !char.IsLetter(u.Cat[0]); string n = water ? "QW" : "Q" + u.Cat[0]; if (_m.Cases.All(c => c.Name != n)) _m.Cases.Add(new(n, "L", water ? "Uji" : $"E perkohshme, kategoria {u.Cat[0]}", u.Psi0, u.Psi2)); return n;
    }

    void Floor(StructBuild.Plane pl)
    {
        var lv = pl.Lv.Level; var fl = pl.Floor!; var at = fl.Levels.Contains(lv) ? lv : fl.Levels.FirstOrDefault(l => Math.Abs(l.Elev - lv.Elev) < 1) ?? fl.Levels[0]; var plan = LoadPlan.Of(_p, fl, at, _r, 0); var zones = Loads.On(_p, at.Id).Where(l => l.Kind == LoadKinds.Zone && l.Pts.Count >= 3).ToList();
        var tip = new HashSet<(int, int)>();
        foreach (var f in pl.Faces.Concat(_b.Planes.Where(x => x.Host == pl).SelectMany(x => x.Faces)))
        {
            if (Own(FieldOf(pl, plan, f.C), pl, plan, f.C, f.Slab) is not { } d) continue; var z = zones.LastOrDefault(l => Geo.Inside(l.Pts, pl.Back(f.C))); double g = z?.G ?? d.G2, q = z is null ? d.Q : z.Q ?? (z.Use.Length > 0 ? Loads.Use(z.Use).Of(_r) : d.Q); double own = _b.JoistOwn(f.Slab!) is { } w ? w.Concrete + w.Fill : d.G1; string live = Live(z is { Use.Length: > 0 } ? Loads.Use(z.Use) : d.Use);
            if (d.Tip) for (int i = 0; i < f.P.Length; i++) tip.Add((Math.Min(f.P[i], f.P[(i + 1) % f.P.Length]), Math.Max(f.P[i], f.P[(i + 1) % f.P.Length])));
            if (f.Out) { double a = Math.Abs(Geo.Area(f.P.Select(_b.At).ToList())) / 1e6; var u = _rib[f] = Rib(pl, plan, f.C); Along(pl, "G1", f.C, u, own * a); Along(pl, "G2", f.C, u, g * a); Along(pl, live, f.C, u, q * a); continue; }
            if (f.Slab!.Kind == SlabKind.JoistCross) _m.PlateLoads.Add((f.Plate, "G1", own)); if (g > 0) _m.PlateLoads.Add((f.Plate, "G2", g)); if (q > 0) _m.PlateLoads.Add((f.Plate, live, q));
        }
        // parapeti i ballkonit te skaji i lirë
        if (_r.SlabEdgeG > 0) foreach (var (a, b) in _b.Pieces(pl, true)) if (tip.Contains((Math.Min(a, b), Math.Max(a, b)))) { P2 x = _b.At(a), y = _b.At(b); Drop(pl, "G2", (x + y) / 2, _r.SlabEdgeG * (y - x).Len / 1000, plan); }
        foreach (var it in plan.Items)
        {
            void At(P2 q, double k) { q = pl.To(q); if (it.G > 0) Drop(pl, "G3", q, it.G * k, plan); if (it.Q > 0) Drop(pl, Live(Loads.Uses[0]), q, it.Q * k, plan); }
            var pts = it.Item.Pts; if (it.Item.Kind == LoadKinds.Point) { if (pts.Count > 0) At(pts[0], 1); continue; }
            for (int i = 1; i < pts.Count; i++) { var v = pts[i] - pts[i - 1]; int n = Math.Max(1, (int)Math.Ceiling(v.Len / 200)); for (int j = 0; j < n; j++) At(pts[i - 1] + v * ((j + 0.5) / n), v.Len / n / 1000); }
        }
        // rampa: çdo copë e saj te nyja më e afërt e murit ose traut
        foreach (var d in plan.Fields.Where(f => f.Slab.Kind == SlabKind.Ramp))
        {
            string live = Live(d.Use); var s = d.Slab; if (s.Id.Length > 0 && !_m.AsLoad.Contains(s.Id)) _m.AsLoad.Add(s.Id); double lo = double.IsNaN(s.ZLow) ? s.Z : s.ZLow, k = d.Clear > 0 ? d.Gross / d.Clear : 1; var ds = s.Outer.Select(q => q.Dot(s.Down)).ToList();
            foreach (var g in d.Area.Cells.GroupBy(c => ((int)Math.Floor(c.X / 500), (int)Math.Floor(c.Y / 500)))) { var q = g.Aggregate(new P2(0, 0), (a, c) => a + c) / g.Count(); double a = g.Count() * d.Area.G * d.Area.G / 1e6 * k, z = s.Z - (s.Z - lo) * (ds.Max() - ds.Min() < 1 ? 0.5 : (q.Dot(s.Down) - ds.Min()) / (ds.Max() - ds.Min())); q = pl.To(q); Nearest("G1", q, z, d.G1 * a); Nearest("G2", q, z, d.G2 * a); Nearest(live, q, z, d.Q * a); }
        }
    }

    /// <summary>Shkallët dhe soletat që nuk bien në asnjë kat (sheshpushimet): pesha dhe ngarkesa e tyre te nyjet ku mbështeten.</summary>
    void Others(Dictionary<string, double> vol)
    {
        var on = _m.Bars.Select(b => b.Elem).Concat(_m.Plates.Select(x => x.Elem)).Concat(_m.AsLoad).Concat(_b.Planes.SelectMany(x => x.Faces).Where(f => f.Out).Select(f => f.Slab!.Id)).ToHashSet(); string live = ""; double lowest = _b.Planes.Count > 0 ? _b.Planes.Min(x => x.Z) : 0; var side = Rules.StairOther.Roots(_p, _r);
        foreach (var e in _p.Elements.Where(e => vol.ContainsKey(e.Id) && !on.Contains(e.Id) && e.Cat is Cat.Stair or Cat.Slab && e.Outline.Count >= 3))
        {
            if (e.Cat == Cat.Slab && e.Outline.Max(q => q.Z) <= lowest + 50 || PileDesign.IsCap(e) || _b.Ground.Contains(e.Id)) continue; var o = e.Outline.Select(q => q.XY).ToList(); double a = Math.Abs(Geo.Area(o)) / 1e6, g = vol.GetValueOrDefault(e.Id); if (live == "") live = Live(Loads.Use("shkallë")); _m.AsLoad.Add(e.Id);
            if (e.Cat == Cat.Slab && _b.Planes.Any(x => x.Slabs.Any(s => s.Id == e.Id))) _m.Issues.Add(new(IssueKind.Ask, "Soleta nuk mori rrjetë: pesha e saj shkon te kulmet. Shiko konturën e saj", new[] { e.Id }, e.Outline[0], IssueCode.NoMesh));
            // krahu i shkallës i mbështetur te dy skajet (konsoli dhe tërthorja te muri anash, shkelës për shkelës); sheshpushimi te kulmet e tij
            var at = side.TryGetValue(e.Id, out var root) ? root.ToArray() : e.Cat == Cat.Stair && (e.P2.XY - e.P1.XY).Len > 300 ? new[] { e.P1, e.P2 } : e.Outline.ToArray(); foreach (var q in at) { Nearest("G1", q.XY, q.Z, g / at.Length); Nearest("G2", q.XY, q.Z, _r.StairFinish * a / at.Length); Nearest(live, q.XY, q.Z, _r.StairLive * a / at.Length); }
        }
        var set = on.Concat(_m.AsLoad).ToHashSet(); var fill = _b.Planes.SelectMany(x => x.Faces).Select(f => f.Slab!).GroupBy(s => s.Id).ToDictionary(g => g.Key, g => _b.JoistOwn(g.First()) is { } w ? w.Fill * _b.Gross[g.Key] : 0);
        double Sum(Func<string, bool> of) => vol.Where(x => set.Contains(x.Key) && of(x.Key)).Sum(x => x.Value + fill.GetValueOrDefault(x.Key)); _m.Concrete = Sum(_ => true);
        // radieri, themelet dhe kokat janë aq të rënda sa e fshehin një gabim te katet: krahasimi i peshës bëhet pa to
        var low = _b.Planes.SelectMany(x => x.Faces.Where(f => _b.OnSoil(f.Slab!, x)).Select(f => f.Slab!.Id)).Concat(_p.Elements.Where(e => e.Cat == Cat.Foundation || PileDesign.IsCap(e)).Select(e => e.Id)).ToHashSet(); _m.ConcreteAbove = Sum(x => !low.Contains(x));
        var th = _m.Thicknesses.ToDictionary(x => x.Id); var mt = _m.Materials.ToDictionary(x => x.Id); _m.GroundWeight = _m.Plates.Where(x => low.Contains(x.Elem)).Sum(x => x.Area * th[x.Thk].T * mt[x.Mat].Gamma) / 1e9;
    }

    /// <summary>Drejtimi i brinjëve te çdo fushë me traveta në një drejtim: edhe bora shkon te trarët që i mbajnë.</summary>
    readonly Dictionary<StructBuild.Face, P2> _rib = new();

    void Snow()
    {
        if (_r.SnowS <= 0) return; _m.Cases.Add(new("S", "S", "Bora", 0.5, 0));
        foreach (var pl in _b.Planes) { var up = _b.Planes.Where(x => x.Z > pl.Z + 1000).SelectMany(x => x.Slabs).ToList(); foreach (var f in pl.Faces) if (!f.Out && pl.Z > -500 && !up.Any(s => Geo.Inside(s.Outer, f.C))) _m.PlateLoads.Add((f.Plate, "S", _r.SnowS)); else if (f.Out && pl.Z > -500 && !up.Any(s => Geo.Inside(s.Outer, f.C))) { double a = Math.Abs(Geo.Area(f.P.Select(_b.At).ToList())) / 1e6; if (_rib.TryGetValue(f, out var u)) Along(pl, "S", f.C, u, _r.SnowS * a); else Nearest("S", f.C, pl.Z, _r.SnowS * a); } }
    }

    // ================================================================= era dhe tërmeti

    /// <summary>Nyjet e kolonave dhe mureve në kuotën e një kati: aty shpërndahen forcat horizontale.</summary>
    List<int> Posts(StructBuild.Plane pl)
    {
        var box = Geo.BoundsOf(pl.Lv.Els.SelectMany(e => e.Poly).ToList()).Inflate(500); return _m.Bars.Where(b => b.Cat == Cat.Column).SelectMany(b => new[] { b.A, b.B }).Concat(_m.Plates.Where(p => p.Cat == Cat.Wall).SelectMany(p => p.N)).Distinct().Where(n => { var p = _m.At(n); return Math.Abs(p.Z - pl.Z) < 1 && p.X > box.MinX && p.X < box.MaxX && p.Y > box.MinY && p.Y < box.MaxY; }).OrderBy(n => n).ToList();
    }

    /// <summary>Drejtimet X dhe Y të godinës (<see cref="StructModel.Axis"/>) dhe kutia e kulmeve sipas tyre.</summary>
    P2 Dir(double x, double y) { if (_m.Axis == 0) return new(x, y); double a = _m.Axis * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a); return new(x * c - y * s, x * s + y * c); }
    Box Span(IEnumerable<P2> q) { if (_m.Axis == 0) return Geo.BoundsOf(q.ToList()); P2 x = Dir(1, 0), y = Dir(0, 1); return Geo.BoundsOf(q.Select(k => new P2(k.Dot(x), k.Dot(y))).ToList()); }

    void Wind()
    {
        if (_r.WindVb <= 0) return; _m.Cases.Add(new("WX", "W", "Era +X", 0.6, 0)); _m.Cases.Add(new("WY", "W", "Era +Y", 0.6, 0));
        foreach (var t in _b.Planes.Where(x => !x.Extra).GroupBy(x => x.Lv.Level.Tower))
        {
            var l = t.OrderBy(x => x.Z).ToList();
            for (int i = 0; i < l.Count; i++)
            {
                if (l[i].Z < 1000 || l[i].Lv.Els.Count == 0) continue; double lo = i > 0 ? Math.Max(0, (l[i].Z + l[i - 1].Z) / 2) : 0, hi = i + 1 < l.Count ? (l[i].Z + l[i + 1].Z) / 2 : l[i].Z, q = Pressure(l[i].Z / 1000) * 1.3; var b = Span(l[i].Lv.Els.SelectMany(e => e.Poly)); var n = Posts(l[i]); if (n.Count == 0) continue; P2 wx = Dir(q * b.H * (hi - lo) / 1e6 / n.Count, 0), wy = Dir(0, q * b.W * (hi - lo) / 1e6 / n.Count);
                foreach (int k in n) { Add("WX", k, new P3(wx.X, wx.Y, 0)); Add("WY", k, new P3(wy.X, wy.Y, 0)); }
            }
        }
    }

    /// <summary>Trysnia e kulmit qp(z), kN/m² (EN 1991-1-4, 4.3–4.5), pa orografi.</summary>
    double Pressure(double z)
    {
        var (z0, zm) = _r.WindTerrain switch { "0" => (0.003, 1.0), "I" => (0.01, 1.0), "II" => (0.05, 2.0), "IV" => (1.0, 10.0), _ => (0.3, 5.0) }; z = Math.Max(z, zm); double ln = Math.Log(z / z0), cr = 0.19 * Math.Pow(z0 / 0.05, 0.07) * ln; return (1 + 7 / ln) * 0.5 * 1.25 * Math.Pow(cr * _r.WindVb, 2) / 1000;
    }

    /// <summary>Sd(T)/g, spektri i projektimit tip 1 (EC8 3.2.2.5).</summary>
    public static double Sd(double t, Urim r)
    {
        var (tb, tc, td) = r.Corners; double a = r.SeismicAg * r.ImportanceI, s = a * r.SoilS, q = Math.Max(1, r.SpectrumQ);
        return t < tb ? s * (2.0 / 3 + t / tb * (2.5 / q - 2.0 / 3)) : t <= tc ? s * 2.5 / q : t <= td ? Math.Max(s * 2.5 / q * tc / t, 0.2 * a) : Math.Max(s * 2.5 / q * tc * td / (t * t), 0.2 * a);
    }

    void Quake()
    {
        if (_r.SeismicAg <= 0 || _m.Nodes.Count == 0) return; for (double t = 0; t <= 4.001; t += t < 1 ? 0.05 : 0.1) _m.Spectrum.Add((Math.Round(t, 2), Math.Round(Sd(t, _r), 5)));
        // përdredhja rastësore ±5 % (EC8 4.3.2, 4.3.3.3.3) si momente statike nga forcat e metodës së thjeshtë
        _m.Cases.Add(new("TX", "E", "Perdredhja rastesore per EX", 0, 0)); _m.Cases.Add(new("TY", "E", "Perdredhja rastesore per EY", 0, 0)); var w = Weights(); int towers = 0;
        // pesha e çdo kati, siç e merr analiza: çdo nyje te kuota më e afërt; nyjet e mbështetura nuk lëvizin
        var held = _m.Fixed.Concat(_m.Springs.Keys).ToHashSet(); var zs = _b.Planes.Where(x => !x.Extra).Select(x => x.Z).Distinct().Order().ToList(); if (zs.Count > 0) foreach (var g in _m.Nodes.Where(n => !held.Contains(n.Id)).GroupBy(n => zs.MinBy(z => Math.Abs(z - n.P.Z))).OrderBy(g => g.Key)) _m.Tiers.Add((g.Key, Math.Round(g.Sum(n => w[n.Id]), 1)));
        foreach (var t in _b.Planes.Where(x => !x.Extra).GroupBy(x => x.Lv.Level.Tower))
        {
            double zb = _b.Planes.Min(x => x.Z); var l = t.Where(x => x.Z > zb + 500).OrderBy(x => x.Z).Select(x => (P: x, N: Posts(x), B: Geo.BoundsOf(x.Lv.Els.SelectMany(e => e.Poly).ToList()))).Where(x => x.N.Count > 1).ToList(); if (l.Count == 0) continue; double z0 = Math.Max(zb, 0) is var g && l[^1].P.Z > g + 500 ? g : zb;
            var ws = l.Select(x => _m.Nodes.Where(n => Math.Abs(n.P.Z - x.P.Z) < 1501 && n.P.X > x.B.MinX - 100 && n.P.X < x.B.MaxX + 100 && n.P.Y > x.B.MinY - 100 && n.P.Y < x.B.MaxY + 100).Sum(n => w[n.Id])).ToList(); double hz = (l[^1].P.Z - z0) / 1000, t1 = 0.05 * Math.Pow(hz, 0.75), fb = Sd(t1, _r) * ws.Sum(), s = l.Select((x, i) => ws[i] * Math.Max(0, x.P.Z - z0)).Sum(); if (s <= 0) continue; _m.TwistT = towers++ == 0 ? t1 : 0;
            for (int i = 0; i < l.Count; i++) { double f = fb * ws[i] * Math.Max(0, l[i].P.Z - z0) / s; var b = _m.Axis == 0 ? l[i].B : Span(l[i].P.Lv.Els.SelectMany(e => e.Poly)); Twist("TX", l[i].N, f * 0.05 * b.H / 1000); Twist("TY", l[i].N, f * 0.05 * b.W / 1000); }
        }
        void Twist(string c, List<int> n, double m)
        {
            var o = n.Aggregate(new P2(0, 0), (a, k) => a + _m.At(k).XY) / n.Count; double rr = n.Sum(k => (_m.At(k).XY - o).Dot(_m.At(k).XY - o)) / 1e6; if (rr < 1 || m < 1e-6) return; foreach (int k in n) { var d = (_m.At(k).XY - o) / 1000; Add(c, k, new P3(-d.Y * m / rr, d.X * m / rr, 0)); }
        }
    }

    /// <summary>Pesha sizmike e çdo nyjeje, G + ψ2·Q (kN).</summary>
    double[] Weights()
    {
        var w = new double[_m.Nodes.Count + 1]; var s = _m.Sections.ToDictionary(x => x.Id); var th = _m.Thicknesses.ToDictionary(x => x.Id); var mt = _m.Materials.ToDictionary(x => x.Id); var psi = _m.Cases.ToDictionary(c => c.Name, c => c.Psi2);
        foreach (var b in _m.Bars) { double k = s[b.Sec].Area * (_m.At(b.A) - _m.At(b.B)).Len * b.Weight * mt[b.Mat].Gamma / 2e9; w[b.A] += k; w[b.B] += k; }
        foreach (var x in _m.Plates) foreach (int n in x.N) w[n] += x.Area * th[x.Thk].T * mt[x.Mat].Gamma / 1e9 / x.N.Length;
        foreach (var (id, c, q) in _m.PlateLoads) { var x = _plate[id]; foreach (int n in x.N) w[n] += psi[c] * q * x.Area / 1e6 / x.N.Length; } foreach (var (k, f) in _m.NodeLoads) w[k.Node] -= psi[k.Case] * f.Z; return w;
    }

    // ================================================================= kombinimet

    void Combine()
    {
        var g = _m.Cases.Where(c => c.Type == "D").Select(c => c.Name).ToList(); var q = _m.Cases.Where(c => c.Type == "L").ToList(); bool snow = _m.Cases.Any(c => c.Name == "S"), wind = _m.Cases.Any(c => c.Name == "WX"), eq = _m.Spectrum.Count > 0;
        void Put(string n, string k, double fg, Func<StructModel.Case, double> fq, params (string, double)[] more) => _m.Combos.Add(new(n, k, g.Select(x => (x, fg)).Concat(q.Select(c => (c.Name, Math.Round(fq(c), 3)))).Concat(more.Where(x => x.Item2 != 0)).ToList()));
        // dheu dhe uji: 1.35·EP + UW; ngritja e radierit veç, me G 1.0 dhe 1.35·UW
        (string, double)[] Ground(double ep, double uw = 1, double epe = 0) => new[] { ("EP", ep), ("UW", uw), ("EPE", epe) }.Where(x => _m.Cases.Any(c => c.Name == x.Item1)).ToArray(); bool water = _m.Cases.Any(c => c.Name == "UW");
        double sn = snow ? 1 : 0; int i = 1; Put($"SGJK{i++}", "SGJK", 1.35, c => 1.5, Ground(1.35).Prepend(("S", 0.75 * sn)).ToArray()); if (snow) Put($"SGJK{i++}", "SGJK", 1.35, c => 1.5 * c.Psi0, Ground(1.35).Prepend(("S", 1.5)).ToArray());
        if (wind) foreach (var (n, s) in new[] { ("WX", 1), ("WX", -1), ("WY", 1), ("WY", -1) }) { Put($"SGJK{i++}", "SGJK", 1.35, c => 1.5 * c.Psi0, Ground(1.35).Prepend(("S", 0.75 * sn)).Prepend((n, 1.5 * s)).ToArray()); Put($"SGJK{i++}", "SGJK", 1.0, c => 0, Ground(1).Prepend((n, 1.5 * s)).ToArray()); }
        if (water) Put($"SGJK{i++}", "SGJK", 1.0, c => 0, Ground(1, 1.35));
        // era si veprim shoqërues (ψ0 = 0.6) kur kryeson ngarkesa e përkohshme ose bora (EN 1990, 6.10)
        if (wind) foreach (var (n, s) in new[] { ("WX", 1), ("WX", -1), ("WY", 1), ("WY", -1) }) { Put($"SGJK{i++}", "SGJK", 1.35, c => 1.5, Ground(1.35).Prepend(("S", 0.75 * sn)).Prepend((n, 0.9 * s)).ToArray()); if (snow) Put($"SGJK{i++}", "SGJK", 1.35, c => 1.5 * c.Psi0, Ground(1.35).Prepend(("S", 1.5)).Prepend((n, 0.9 * s)).ToArray()); }
        Put("SGJP1", "SGJP", 1, c => 1, Ground(1).Prepend(("S", 0.5 * sn)).ToArray()); Put("SGJP2", "SGJP", 1, c => c.Psi2, Ground(1));
        if (eq) { i = 1; foreach (bool x in new[] { true, false }) foreach (int a in new[] { 1, -1 }) foreach (int b in new[] { 1, -1 }) foreach (int t in new[] { 1, -1 }) Put($"SIZ{i++}", "SIZ", 1, c => c.Psi2, new[] { ("EX", a * (x ? 1 : 0.3)), ("EY", b * (x ? 0.3 : 1)), ("TX", t * (x ? 1 : 0.3)), ("TY", t * (x ? 0.3 : 1)) }.Concat(Ground(1, 1, 1)).ToArray()); }
        foreach (var (n, k) in new[] { ("MB-SGJK", "SGJK"), ("MB-SIZ", "SIZ") }) if (_m.Combos.Where(c => c.Kind == k).ToList() is { Count: > 0 } l) _m.Combos.Add(new(n, "MBESHTJELLESE", l.Select(c => (c.Name, 1.0)).ToList()));
    }
}
