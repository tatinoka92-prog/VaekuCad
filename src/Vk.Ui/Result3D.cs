using System.Windows.Media;
using System.Windows.Media.Media3D;
using Vk.Core;
using Vk.Core.Analysis;

namespace Vk.Ui;

/// <summary>
/// Rezultatet e analizës mbi modelin 3D (m): mbështjellëset N, My dhe Vz si breza përgjatë elementeve dhe kolonat e zhvendosura nga
/// tërmeti. Ndërtohet në sfond dhe ngrihet.
/// </summary>
static class Result3D
{
    public static readonly Color Plus = Color.FromRgb(21, 101, 192), Minus = Color.FromRgb(200, 36, 36);
    /// <summary>Gjatësia e vlerës më të madhe në pamje (m).</summary>
    const double Tall = 1.5;

    sealed class Mesh { public readonly List<Point3D> V = new(); public readonly List<int> I = new(); }

    static void Add(Model3DGroup g, Mesh m, Color c, byte a)
    {
        if (m.V.Count == 0) return; var geo = new MeshGeometry3D { Positions = new Point3DCollection(m.V), TriangleIndices = new Int32Collection(m.I) }; geo.Freeze();
        var b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B)); b.Freeze(); var mat = new DiffuseMaterial(b); mat.Freeze(); g.Children.Add(new GeometryModel3D(geo, mat) { BackMaterial = mat });
    }

    /// <summary>Drejtimi ku vizatohet vlera pozitive: te trau poshtë për momentin (ana e tërhequr) dhe lart për prerjen, te kolona anash.</summary>
    static Vector3D Side(Element e, int comp)
    {
        if (e.Cat == Cat.Beam) return new(0, 0, comp == 4 ? -1 : 1); double a = e.Angle; return new(Math.Cos(a), Math.Sin(a), 0);
    }

    /// <summary>Brezat e diagramës mbi modelin; vlera më e madhe e gjithë pamjes merr të njëjtën gjatësi.</summary>
    public static Model3DGroup? Bands(IReadOnlyList<ForceDesign.Diagram> all, int comp, Building3D.Frame fr)
    {
        double max = all.Select(d => d.Peak).DefaultIfEmpty(0).Max(); if (max < 1e-6) return null; double k = Tall / max; var fill = new Dictionary<Color, Mesh> { [Plus] = new(), [Minus] = new() }; var line = new Dictionary<Color, Mesh> { [Plus] = new(), [Minus] = new() }; var axis = new Mesh();
        foreach (var d in all)
        {
            var u = Side(d.E, comp);
            for (int i = 0; i + 1 < d.At.Length; i += 2)
            {
                var (a, b) = (fr.P(d.At[i]), fr.P(d.At[i + 1])); Building3D.Tube(axis.V, axis.I, a, b, 0.05);
                void Band(Color c, double va, double vb)
                {
                    if (Math.Abs(va) + Math.Abs(vb) < max * 0.002) return; var (p, q) = (a + u * (va * k), b + u * (vb * k)); var m = fill[c]; int n = m.V.Count; foreach (var x in new[] { a, b, q, p }) m.V.Add(x); foreach (int x in new[] { 0, 1, 2, 0, 2, 3 }) m.I.Add(n + x);
                    var l = line[c]; Building3D.Tube(l.V, l.I, p, q, 0.035); if (i == 0) Building3D.Tube(l.V, l.I, a, p, 0.025); if (i + 2 >= d.At.Length) Building3D.Tube(l.V, l.I, b, q, 0.025);
                }
                Band(Plus, Math.Max(0, d.Max[i]), Math.Max(0, d.Max[i + 1])); Band(Minus, Math.Min(0, d.Min[i]), Math.Min(0, d.Min[i + 1]));
            }
        }
        var g = new Model3DGroup(); Add(g, axis, Color.FromRgb(60, 60, 60), 255); foreach (var (c, m) in line) Add(g, m, c, 255); foreach (var (c, m) in fill) Add(g, m, c, 90); g.Freeze(); return g;
    }

    /// <summary>Një kolonë e zhvendosur: skajet (mm) dhe zhvendosja e secilit (mm), ngjyra sipas kufirit.</summary>
    public readonly record struct Moved(P3 A, P3 B, P2 Da, P2 Db, Color Color);

    /// <summary>Kolonat e zhvendosura, të zmadhuara <paramref name="scale"/> herë.</summary>
    public static Model3DGroup? Shape(IReadOnlyList<Moved> all, double scale, Building3D.Frame fr)
    {
        if (all.Count == 0) return null; var by = new Dictionary<Color, Mesh>(); static P3 To(P3 q, P2 d, double k) => new(q.X + d.X * k, q.Y + d.Y * k, q.Z);
        foreach (var m in all) { if (!by.TryGetValue(m.Color, out var to)) by[m.Color] = to = new(); Building3D.Tube(to.V, to.I, fr.P(To(m.A, m.Da, scale)), fr.P(To(m.B, m.Db, scale)), 0.16); }
        var g = new Model3DGroup(); foreach (var (c, m) in by) Add(g, m, c, 255); g.Freeze(); return g;
    }
}
