using System.Text.Json.Serialization;
using Vk.Core.Analysis;

namespace Vk.Core.Sources;

/// <summary>
/// Dy prerjet vertikale të arkitrës mbi një hapje te modeli i analizës: pllakat nga koka e hapjes lart, te faqja majtas dhe te ajo djathtas. Aty arkitra
/// lidhet me copat e murit dhe aty tërmeti i jep momentin dhe prerjen më të madhe.
/// </summary>
public sealed class LintelCut
{
    /// <summary>Koka e hapjes, fundi i arkitrës (mm).</summary>
    public double Z { get; set; }
    /// <summary>Faqet e hapjes në plan, sipas boshtit të murit: x0, y0, x1, y1 (mm).</summary>
    public List<double> X { get; set; } = new();
    /// <summary>
    /// Pllakat e faqes majtas nga poshtë lart, pastaj ato të faqes djathtas dhe ato në mes të dritës, <see cref="Left"/> për secilën. Në mes momenti i
    /// tërmetit është afër zeros, prandaj aty lexohet forca normale e spektrit.
    /// </summary>
    public List<int> Plates { get; set; } = new();
    public int Left { get; set; }
    /// <summary>Mesi i dritës bie te vija mes dy kolonave të pllakave (numër çift): aty lexohen nyjet; përndryshe mesi i pllakës.</summary>
    public bool Line { get; set; }
    /// <summary>Dy nyje për çdo pllakë te faqja e saj, e poshtmja dhe e sipërmja, me kuotat e tyre (mm).</summary>
    public List<int> Nodes { get; set; } = new();
    public List<double> H { get; set; } = new();

    /// <summary>Sa lart merren pllakat kur muri vazhdon pa hapje tjetër: arkitra vetë mbaron te kati i saj.</summary>
    const double Most = 3500;

    /// <summary>Arkitrat e çdo muri: vendet ku nën një rresht pllakash ka hapje.</summary>
    public static Dictionary<string, List<LintelCut>> Of(StructModel m)
    {
        var res = new Dictionary<string, List<LintelCut>>();
        foreach (var g in m.Plates.Where(q => q.Cat == Cat.Wall && q.N.Length == 4).GroupBy(q => q.Elem))
        {
            // rrjeta e murit: kolonat e pllakave sipas aksit (radha e tyre te modeli), rreshtat sipas kuotës
            var cols = new Dictionary<(double, double), int>(); int Col(StructModel.Plate q) { var p = m.At(q.N[0]); var k = (Math.Round(p.X), Math.Round(p.Y)); if (!cols.TryGetValue(k, out int c)) cols[k] = c = cols.Count; return c; }
            var zs = g.Select(q => Math.Round(m.At(q.N[0]).Z)).Distinct().Order().ToList(); var at = new Dictionary<(int C, int R), StructModel.Plate>(); foreach (var q in g) at[(Col(q), zs.IndexOf(Math.Round(m.At(q.N[0]).Z)))] = q; var l = new List<LintelCut>();
            for (int r = 1; r < zs.Count; r++)
                for (int c = 0; c < cols.Count; c++)
                {
                    bool Over(int k) => at.ContainsKey((k, r)) && !at.ContainsKey((k, r - 1)); if (!Over(c)) continue; int e = c; while (Over(e + 1) && at[(e, r)].N[1] == at[(e + 1, r)].N[0]) e++;
                    P3 a = m.At(at[(c, r)].N[0]), b = m.At(at[(e, r)].N[1]); if ((b - a).XY.Len >= 300)
                    {
                        int top = r; while (top + 1 < zs.Count && zs[top + 1] < zs[r] + Most && Enumerable.Range(c, e - c + 1).All(k => at.ContainsKey((k, top + 1)))) top++;
                        var cut = new LintelCut { Line = (c + e) % 2 == 1, Z = zs[r], Left = top - r + 1, X = new() { Math.Round(a.X, 1), Math.Round(a.Y, 1), Math.Round(b.X, 1), Math.Round(b.Y, 1) } };
                        foreach (var (k, lo, hi) in new[] { (c, 0, 3), (e, 1, 2), ((c + e + 1) / 2, 0, 3) }) for (int i = r; i <= top; i++) { var q = at[(k, i)]; cut.Plates.Add(q.Id); foreach (int n in new[] { q.N[lo], q.N[hi] }) { cut.Nodes.Add(n); cut.H.Add(Math.Round(m.At(n).Z, 1)); } }
                        l.Add(cut);
                    }
                    c = e;
                }
            if (l.Count > 0) res[g.Key] = l;
        }
        return res;
    }
}

/// <summary>Forcat e nyjeve te dy faqet e një arkitre (<see cref="LintelCut"/>), siç i jep MIDAS për çdo pllakë.</summary>
public sealed class LintelForces
{
    /// <summary>
    /// Për çdo nyje: forca sipas murit (normale për prerjen), forca lart (prerja), momenti rreth vertikales dhe ai në rrafshin e murit; kN, kNm. Te
    /// spektri, pa shenjë, e treta është momenti në rrafsh dhe e katërta forca normale e gjithë pllakës (0 kur MIDAS nuk e dha).
    /// </summary>
    public const int Comp = WallForces.Comp;
    public double Z { get; set; }
    public double[] X { get; set; } = Array.Empty<double>();
    public int Left { get; set; }
    public bool Line { get; set; }
    public double[] H { get; set; } = Array.Empty<double>();
    public List<double[]> F { get; set; } = new();
    [JsonIgnore] public int Plates => H.Length / 2;
    internal bool Sound(int cases) => X.Length == 4 && H.Length % 2 == 0 && Left > 0 && Plates == 3 * Left && F.Count == cases && F.All(a => a.Length == Plates * 2 * Comp);
}

public sealed partial class MidasForces
{
    /// <summary>Forcat e arkitrave mbi hapjet, sipas murit; bosh kur modeli u dërgua ose u mor me një version që nuk i kërkonte.</summary>
    public Dictionary<string, List<LintelForces>> Lintels { get; set; } = new();

    /// <summary>Vendi i një nyjeje pllake te rezultatet: këmba ose koka e një prerjeje muri, ose faqja e një arkitre (<paramref name="Up"/>).</summary>
    /// <param name="W">Gjatësia e pllakës te prerja (m).</param>
    readonly record struct Slot(List<double[]> F, int K, double Sx, double Sy, double W, bool Up);
}
