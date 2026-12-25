using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Çfarë shfaqet te modeli analitik (hapi 4 dhe 5).</summary>
[Flags]
enum ModelPart { Columns = 1, Beams = 2, Rigid = 4, Walls = 8, Slabs = 16, Nodes = 32, Supports = 64, Loads = 128, Model = Columns | Beams | Rigid | Walls | Slabs | Nodes | Supports }

/// <summary>
/// Modeli që shkon te MIDAS si vizatim 3D (m): kolonat dhe trarët si vija, muret dhe soletat si pllaka me rrjetën e tyre, nyjet, lidhjet e
/// ngurta, mbështetjet dhe ngarkesat. Rrjeta vizatohet si model mbi pllakë, që edhe 70 000 elemente të rrotullohen lehtë. Ndërtohet në sfond.
/// </summary>
static class Analytic3D
{
    public static readonly Color ColC = Color.FromRgb(178, 34, 34), BeamC = Color.FromRgb(21, 101, 192), RigidC = Color.FromRgb(222, 132, 26), WallC = Color.FromRgb(70, 140, 90), SlabC = Color.FromRgb(120, 126, 134), NodeC = Color.FromRgb(30, 30, 30),
                                 SupC = Color.FromRgb(46, 140, 74), LoadC = Color.FromRgb(123, 63, 160), SelC = Color.FromRgb(40, 120, 220);

    /// <summary>Një rrjetë trekëndëshash me elementet e saj, për klikimin.</summary>
    sealed class Mesh
    {
        public readonly List<Point3D> V = new(); public readonly List<int> I = new(); public readonly List<Point> T = new(); public readonly List<(int, string)> Parts = new(); string _last = "";
        public void At(string id) { if (id != _last) { Parts.Add((V.Count, id)); _last = id; } }
        public MeshGeometry3D Done() { var m = new MeshGeometry3D { Positions = new Point3DCollection(V), TriangleIndices = new Int32Collection(I) }; if (T.Count > 0) m.TextureCoordinates = new PointCollection(T); m.Freeze(); return m; }
    }

    /// <param name="bodies">Trupat e modelit fizik, gjysmë të tejdukshëm ("Të dyja"); null = vetëm modeli analitik.</param>
    /// <param name="top">Kuota (mm) mbi të cilën modeli hiqet, që të shihet një gjetje brenda tij.</param>
    /// <param name="loads">Rasti i ngarkesës që tregohet me shigjeta; bosh = gjithë ngarkesat vertikale.</param>
    public static Building3D.Model? Build(StructModel m, Building3D.Frame fr, ModelPart show, IReadOnlySet<string> selected, IReadOnlySet<string> focus, IReadOnlyList<ElSolid>? bodies, string loads = "", double top = double.MaxValue)
    {
        if (m.Nodes.Count == 0) return null; bool Has(ModelPart p) => (show & p) != 0; Point3D P(int n) => fr.P(m.At(n)); bool Low(params int[] n) => n.Average(i => m.At(i).Z) <= top;
        double x0 = m.Nodes.Min(n => n.P.X), x1 = m.Nodes.Max(n => n.P.X), y0 = m.Nodes.Min(n => n.P.Y), y1 = m.Nodes.Max(n => n.P.Y), size = Math.Max(x1 - x0, y1 - y0) / 1000, d = Math.Clamp(size / 420, 0.035, 0.11);
        var solid = new Dictionary<Color, Mesh>(); Mesh Of(Color c) { if (!solid.TryGetValue(c, out var x)) solid[c] = x = new(); return x; } var fb = Rect3D.Empty;

        // shufrat dhe skajet e tyre
        var ends = new Dictionary<(string, int), int>();
        foreach (var b in m.Bars)
        {
            if (!Low(b.A, b.B)) continue; foreach (int n in new[] { b.A, b.B }) ends[(b.Elem, n)] = ends.GetValueOrDefault((b.Elem, n)) + 1; if (focus.Contains(b.Elem)) { fb.Union(P(b.A)); fb.Union(P(b.B)); }
            if (!Has(b.Cat == Cat.Column ? ModelPart.Columns : ModelPart.Beams)) continue; var to = Of(selected.Contains(b.Elem) ? SelC : b.Cat == Cat.Column ? ColC : BeamC); to.At(b.Elem); Building3D.Tube(to.V, to.I, P(b.A), P(b.B), b.Cat == Cat.Column ? d * 1.25 : d);
        }
        if (Has(ModelPart.Rigid)) foreach (var (a, l) in m.Rigids) if (Low(a)) foreach (int n in l) { var to = Of(RigidC); Building3D.Tube(to.V, to.I, P(a), P(n), d * 1.7); }
        if (Has(ModelPart.Nodes)) foreach (int n in ends.Where(e => e.Value == 1).Select(e => e.Key.Item2).Concat(m.Rigids.Select(r => r.Master).Where(n => Low(n))).Distinct()) Cube(Of(NodeC), P(n), d * 1.9);
        if (Has(ModelPart.Supports))
        {
            foreach (int n in m.Fixed) Pyramid(Of(SupC), P(n), new Vector3D(0, 0, -1), 0.5, 0.26);
            foreach (int n in Thin(m.Springs.Keys.OrderBy(n => n).ToList(), n => m.At(n), 500)) Pyramid(Of(SupC), P(n), new Vector3D(0, 0, -1), 0.42, 0.2);
        }
        if (Has(ModelPart.Loads)) Arrows(m, P, Of(LoadC), loads, d);

        var g = new Model3DGroup(); var parts = new Dictionary<MeshGeometry3D, List<(int, string)>>();
        void Add(Mesh x, Material mat, bool pick) { if (x.V.Count == 0) return; var geo = x.Done(); if (pick) parts[geo] = x.Parts; g.Children.Add(new GeometryModel3D(geo, mat) { BackMaterial = mat }); }
        foreach (var (c, x) in solid) Add(x, Paint(c, 255), x.Parts.Count > 0);

        // pllakat janë gjysmë të tejdukshme: pas shufrave, nga poshtë lart
        var walls = new Mesh(); var slabs = new Mesh(); var picked = new Mesh();
        foreach (var (p, _) in m.Plates.Select(p => (p, m.At(p.N[0]).Z)).OrderBy(x => x.Z).ThenBy(x => x.p.Elem, StringComparer.Ordinal))
        {
            if (!Low(p.N)) continue; if (focus.Contains(p.Elem)) foreach (int n in p.N) fb.Union(P(n)); if (!Has(p.Cat == Cat.Wall ? ModelPart.Walls : ModelPart.Slabs)) continue; var to = selected.Contains(p.Elem) ? picked : p.Cat == Cat.Wall ? walls : slabs; to.At(p.Elem); int i = to.V.Count;
            foreach (int n in p.N) to.V.Add(P(n)); to.T.Add(new(0, 0)); to.T.Add(new(1, 0)); to.T.Add(p.N.Length > 3 ? new(1, 1) : new(0, 1)); if (p.N.Length > 3) to.T.Add(new(0, 1)); to.I.Add(i); to.I.Add(i + 1); to.I.Add(i + 2); if (p.N.Length > 3) { to.I.Add(i); to.I.Add(i + 2); to.I.Add(i + 3); }
        }
        Add(slabs, Grid(SlabC, 46, 150), true); Add(walls, Grid(WallC, 70, 190), true); Add(picked, Grid(SelC, 110, 220), true);

        if (bodies is not null)
        {
            var t = new Mesh(); foreach (var s in bodies) if ((s.E.Outline.Count > 0 ? s.E.Outline.Min(q => q.Z) : Math.Min(s.E.P1.Z, s.E.P2.Z)) + (s.E.Cat is Cat.Column or Cat.Wall ? 1000 : 0) <= top) foreach (var b in s.Solid3D.Count > 0 ? s.Solid3D : s.Parts) foreach (var q in b.Mesh().Tris) { int i = t.V.Count; t.V.Add(fr.P(q.A)); t.V.Add(fr.P(q.B)); t.V.Add(fr.P(q.C)); t.I.Add(i); t.I.Add(i + 1); t.I.Add(i + 2); }
            Add(t, Paint(Color.FromRgb(150, 146, 138), 58), false);
        }
        g.Freeze(); return new(g, g.Bounds, fb.IsEmpty ? g.Bounds : fb, parts);
    }

    static Material Paint(Color c, byte a) { var b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B)); b.Freeze(); var m = new DiffuseMaterial(b); m.Freeze(); return m; }

    /// <summary>Pllaka me vijat e rrjetës: një figurë 64×64 me buzë më të errët, e njëjtë për çdo element të rrjetës.</summary>
    static Material Grid(Color c, byte fill, byte line)
    {
        const int n = 64; var px = new byte[n * n * 4];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { int i = (y * n + x) * 4; px[i] = c.B; px[i + 1] = c.G; px[i + 2] = c.R; px[i + 3] = x < 2 || y < 2 || x >= n - 2 || y >= n - 2 ? line : fill; }
        var bmp = BitmapSource.Create(n, n, 96, 96, PixelFormats.Bgra32, null, px, n * 4); bmp.Freeze(); var b = new ImageBrush(bmp) { ViewportUnits = BrushMappingMode.Absolute }; RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality); b.Freeze(); var m = new DiffuseMaterial(b); m.Freeze(); return m;
    }

    /// <summary>Nga shumë pika mbeten më së shumti <paramref name="max"/>, të shpërndara njësoj mbi plan.</summary>
    static List<int> Thin(List<int> all, Func<int, P3> at, int max)
    {
        for (double step = 1000; all.Count > max; step *= 1.5) { double s = step; all = all.GroupBy(n => { var q = at(n); return (Math.Floor(q.X / s), Math.Floor(q.Y / s), Math.Round(q.Z / 500)); }).Select(g => g.First()).ToList(); }
        return all;
    }

    /// <summary>Shigjetat: gjatësia sipas vlerës, drejtimi i vërtetë (era dhe përdredhja janë horizontale).</summary>
    static void Arrows(StructModel m, Func<int, Point3D> at, Mesh to, string one, double d)
    {
        var on = m.Cases.Where(c => one.Length > 0 ? c.Name == one : c.Type is "D" or "L").Select(c => c.Name).ToHashSet(); var all = new List<(Point3D At, Vector3D F)>();
        var press = m.PlateLoads.Where(x => on.Contains(x.Case)).GroupBy(x => x.Plate).ToDictionary(g => g.Key, g => g.Sum(x => x.P)); var plates = m.Plates.Where(p => press.TryGetValue(p.Id, out double q) && Math.Abs(q) > 0.01).ToList();
        if (plates.Count > 0)
        {
            var by = plates.DistinctBy(p => p.N[0]).ToDictionary(p => p.N[0]); var keep = Thin(by.Keys.OrderBy(n => n).ToList(), m.At, 420); double max = press.Values.Max(Math.Abs);
            foreach (int n in keep) { var p = by[n]; var q = p.N.Select(at).Aggregate(new Vector3D(), (a, x) => a + (Vector3D)x) / p.N.Length; all.Add(((Point3D)q, new Vector3D(0, 0, -(0.35 + 0.9 * press[p.Id] / max)))); }
        }
        var nodes = m.NodeLoads.Where(x => on.Contains(x.Key.Case)).GroupBy(x => x.Key.Node).ToDictionary(g => g.Key, g => g.Aggregate(new Vector3D(), (a, x) => a + new Vector3D(x.Value.X, x.Value.Y, x.Value.Z))).Where(x => x.Value.Length > 0.05).ToDictionary(x => x.Key, x => x.Value);
        if (nodes.Count > 0) { double max = nodes.Values.Max(v => v.Length); foreach (int n in Thin(nodes.Keys.OrderBy(n => n).ToList(), m.At, 420)) { var v = nodes[n]; all.Add((at(n), v / v.Length * (0.35 + 0.9 * v.Length / max))); } }
        foreach (var (p, f) in all) { var u = f; u.Normalize(); Building3D.Tube(to.V, to.I, p - f, p - u * 0.16, d * 0.7); Pyramid(to, p, -u, 0.2, 0.07); }
    }

    static void Cube(Mesh m, Point3D p, double s) => Building3D.Tube(m.V, m.I, p - new Vector3D(0, 0, s / 2), p + new Vector3D(0, 0, s / 2), s * 1.414);

    /// <summary>Piramidë me majën te <paramref name="tip"/> dhe bazën në drejtimin <paramref name="u"/>.</summary>
    static void Pyramid(Mesh m, Point3D tip, Vector3D u, double h, double r)
    {
        var a = Vector3D.CrossProduct(u, Math.Abs(u.Z) < 0.9 ? new Vector3D(0, 0, 1) : new Vector3D(1, 0, 0)); a.Normalize(); var b = Vector3D.CrossProduct(u, a); var c = tip + u * h; int i = m.V.Count; m.V.Add(tip); foreach (var (x, y) in new[] { (1, 1), (-1, 1), (-1, -1), (1, -1) }) m.V.Add(c + a * (r * x) + b * (r * y));
        for (int k = 0; k < 4; k++) { m.I.Add(i); m.I.Add(i + 1 + k); m.I.Add(i + 1 + (k + 1) % 4); } foreach (int k in new[] { 1, 2, 3, 1, 3, 4 }) m.I.Add(i + k);
    }
}
