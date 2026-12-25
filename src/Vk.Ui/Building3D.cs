using System.Windows.Media;
using System.Windows.Media.Media3D;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Modeli 3D i gjithë strukturës për Viewport3D (m), nga trupat e <see cref="Solids"/>. Ndërtohet në sfond dhe ngrihet.</summary>
static class Building3D
{
    public sealed record Model(Model3DGroup Group, Rect3D Bounds, Rect3D Focus, Dictionary<MeshGeometry3D, List<(int, string)>> Parts);

    /// <summary>Qendra e ndërtesës në plan dhe fundi i saj: e njëjtë për modelin fizik dhe atë analitik.</summary>
    public readonly record struct Frame(double X, double Y, double Z) { public Point3D P(P3 q) => new((q.X - X) / 1000, (q.Y - Y) / 1000, (q.Z - Z) / 1000); }

    public static Frame FrameOf(IEnumerable<Element> els)
    {
        double x0 = double.MaxValue, x1 = double.MinValue, y0 = double.MaxValue, y1 = double.MinValue, z0 = double.MaxValue;
        foreach (var e in els) foreach (var q in new[] { e.P1, e.P2 }) { if (q.X == 0 && q.Y == 0 && q.Z == 0) continue; x0 = Math.Min(x0, q.X); x1 = Math.Max(x1, q.X); y0 = Math.Min(y0, q.Y); y1 = Math.Max(y1, q.Y); z0 = Math.Min(z0, Math.Min(q.Z, z0)); }
        if (x0 > x1) { x0 = x1 = y0 = y1 = 0; }
        double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2; if (z0 == double.MaxValue) z0 = 0;
        return new(cx, cy, z0);
    }

    static readonly Color Col = Color.FromRgb(214, 128, 84), Beam = Color.FromRgb(170, 180, 184), Slab = Color.FromRgb(238, 231, 218), Found = Color.FromRgb(196, 192, 184), Stair = Color.FromRgb(205, 214, 222),
                          Sel = Color.FromRgb(40, 120, 220), Edge = Color.FromRgb(70, 70, 70);

    static Color Of(Cat c) => c switch { Cat.Column or Cat.Wall => Col, Cat.Beam => Beam, Cat.Slab => Slab, Cat.Stair => Stair, _ => Found };

    /// <param name="show">Cilat elemente duken.</param>
    /// <param name="focus">Elementet e katit të hapur: klikimi dyfish i përshtat.</param>
    /// <param name="check">Kontrolli: e kuqe kush nuk kalon, jeshile kush kalon. Null = ngjyrat e zakonshme.</param>
    /// <param name="paint">Ngjyra e çdo elementi (te rezultatet e analizës); ngjyra e tejdukshme vizatohet e fundit, me vija të çelëta.</param>
    public static Model? Build(IReadOnlyList<ElSolid> solids, Func<ElSolid, bool> show, IReadOnlySet<string> selected, IReadOnlySet<string> focus, IReadOnlyDictionary<string, (Status S, string Why)>? check, Func<Element, Color>? paint = null)
    {
        if (solids.Count == 0) return null;
        // qendra nga i gjithë modeli: pamja nuk lëviz kur fshihen shtresa
        var fr = FrameOf(solids.Select(s => s.E)); Point3D P(P3 q) => fr.P(q);

        var meshes = new Dictionary<Color, (List<Point3D> V, List<(int, string)> Parts)>();
        var ev = new List<Point3D>(); var et = new List<int>(); var gv = new List<Point3D>(); var gt = new List<int>(); int edges = 0;
        var fb = Rect3D.Empty;
        foreach (var s in solids)
        {
            if (!show(s)) continue;
            var col = paint is not null ? paint(s.E) : selected.Contains(s.E.Id) ? Sel : check is not null ? check.TryGetValue(s.E.Id, out var c) ? Ui.Of(c.S) : Color.FromRgb(225, 225, 225) : Of(s.E.Cat);
            if (!meshes.TryGetValue(col, out var m)) meshes[col] = m = (new(), new());
            m.Parts.Add((m.V.Count, s.E.Id));
            // trarët 3 mm më të ngushtë dhe më poshtë: faqet e njëjta me soletën dhe kolonën nuk dridhen
            var ax = s.E.Cat == Cat.Beam ? (s.E.P2 - s.E.P1).XY.Unit.Perp : default;
            P3 Nudge(P3 q)
            {
                if (s.E.Cat == Cat.Column) return q with { Z = q.Z - 1.5 };
                if (s.E.Cat != Cat.Beam) return q;
                double side = (q - s.E.P1).XY.Dot(ax), k = Math.Sign(side) * Math.Min(3, Math.Abs(side));
                return new P3(q.X - ax.X * k, q.Y - ax.Y * k, q.Z - 3);
            }
            foreach (var b in s.Solid3D.Count > 0 ? s.Solid3D : s.Parts)
            {
                var (tris, lines) = b.Mesh();
                foreach (var t in tris)
                {
                    var (p, q, w) = (P(Nudge(t.A)), P(Nudge(t.B)), P(Nudge(t.C)));
                    m.V.Add(p); m.V.Add(q); m.V.Add(w);
                    if (focus.Contains(s.E.Id)) fb.Union(p);
                }
                if (edges < 30000) foreach (var (a, d) in lines) { if (col.A < 255) Tube(gv, gt, P(Nudge(a)), P(Nudge(d)), 0.012); else Tube(ev, et, P(Nudge(a)), P(Nudge(d)), 0.014); edges++; }
            }
        }
        var g = new Model3DGroup(); var parts = new Dictionary<MeshGeometry3D, List<(int, string)>>();
        foreach (var (col, m) in meshes.OrderByDescending(x => x.Key.A))
        {
            if (col.A < 255) Lines();
            if (m.V.Count == 0) continue;
            var mesh = new MeshGeometry3D { Positions = new Point3DCollection(m.V), TriangleIndices = new Int32Collection(Enumerable.Range(0, m.V.Count)) };
            mesh.Freeze(); parts[mesh] = m.Parts;
            var br = new SolidColorBrush(col); br.Freeze(); var mat = new DiffuseMaterial(br); mat.Freeze();
            g.Children.Add(new GeometryModel3D(mesh, mat) { BackMaterial = mat });
        }
        Lines(); g.Freeze();
        return new Model(g, g.Bounds, fb.IsEmpty ? g.Bounds : fb, parts);

        // vijat para trupave të tejdukshëm: përndryshe pas tyre nuk do të dukeshin
        void Lines()
        {
            foreach (var (v, t, c) in new[] { (ev, et, Edge), (gv, gt, Color.FromRgb(176, 178, 182)) })
            {
                if (v.Count == 0) continue; var mesh = new MeshGeometry3D { Positions = new Point3DCollection(v), TriangleIndices = new Int32Collection(t) }; mesh.Freeze();
                var br = new SolidColorBrush(c); br.Freeze(); var mat = new DiffuseMaterial(br); mat.Freeze(); g.Children.Add(new GeometryModel3D(mesh, mat)); v.Clear();
            }
        }
    }

    internal static void Tube(List<Point3D> v, List<int> ix, Point3D a, Point3D b, double d)
    {
        var ax = b - a; double len = ax.Length; if (len < 1e-4) return; ax /= len;
        var u = Vector3D.CrossProduct(ax, Math.Abs(ax.Z) < 0.9 ? new Vector3D(0, 0, 1) : new Vector3D(1, 0, 0)); u.Normalize();
        var w = Vector3D.CrossProduct(ax, u); u *= d / 2; w *= d / 2;
        int i0 = v.Count; var c = new[] { u + w, -u + w, -u - w, u - w };
        foreach (var o in c) v.Add(a + o);
        foreach (var o in c) v.Add(b + o);
        for (int k = 0; k < 4; k++)
        {
            int n = (k + 1) % 4;
            ix.Add(i0 + k); ix.Add(i0 + n); ix.Add(i0 + 4 + n);
            ix.Add(i0 + k); ix.Add(i0 + 4 + n); ix.Add(i0 + 4 + k);
        }
    }
}
