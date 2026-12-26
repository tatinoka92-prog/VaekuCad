using System.Globalization;
using System.Text;
using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Analysis;

/// <summary>
/// Pozicionet (①, ②…) e armimit për një grup muresh (kafazi, një mur, ose të gjitha muret e bazamentit):
/// shufrat me të njëjtën Ø dhe formë marrin të njëjtin numër, që tabela e hekurit të jetë e shkurtër.
/// </summary>
public sealed class WallBook
{
    public List<WallStack> Stacks { get; } = new();
    public List<Position> Positions { get; } = new();
    public Dictionary<RebarSet, int> PosOf { get; } = new(ReferenceEqualityComparer.Instance);
    /// <summary>Për çdo pozicion: pjesa e murit (për emrat në tabelë dhe në pamje).</summary>
    public Dictionary<int, string> PartOf { get; } = new();

    static readonly string[] Order =
    {
        WallPart.Starter, WallPart.EndVert, WallPart.Vert, WallPart.HorHoop, WallPart.HorU, WallPart.Hor, WallPart.EndCap, WallPart.Corner,
        WallPart.Hoop, WallPart.Link, WallPart.TopCap, WallPart.Trim, WallPart.Diag, WallPart.Lintel, WallPart.LintelHoop, WallPart.Own,
    };

    public static WallBook Number(IEnumerable<WallStack> stacks)
    {
        var b = new WallBook();
        b.Stacks.AddRange(stacks);
        var byKey = new Dictionary<string, Position>();
        var sets = new List<(WallStack S, int K, RebarSet R)>();
        foreach (var s in b.Stacks)
            for (int k = 0; k < s.Storeys.Count; k++)
                foreach (var x in s.Storeys[k].Bars) sets.Add((s, k, x));
        int Rank(string part) { int i = Array.IndexOf(Order, part); return i < 0 ? Order.Length : i; }
        // radha: sipas pjesës (ankerat, skajet, trupi, …), pastaj katit nga poshtë lart, pastaj Ø zbritës
        foreach (var (s, k, x) in sets.OrderBy(t => Rank(t.R.Part)).ThenBy(t => t.K).ThenByDescending(t => t.R.Dia).ThenByDescending(t => t.R.BarLength))
        {
            var key = Key(s, x);
            if (!byKey.TryGetValue(key, out var pos))
            {
                pos = new Position
                {
                    Nr = byKey.Count + 1, Role = x.Role, Dia = x.Dia, Shape = x.Shape,
                    Length = Num.Up(x.BarLength, 10), Sketch = Sketch(s, x), Sample = x,
                    Note = WallPart.Name(x.Part) + (Radius(s, x) is { } rad ? rad > 0 ? $", hark R={Num.Cm(rad)}" : ", hark" : ""),
                };
                byKey[key] = pos;
                b.Positions.Add(pos);
                b.PartOf[pos.Nr] = x.Part;
            }
            pos.PerElement += x.Pieces;
            b.PosOf[x] = pos.Nr;
        }
        return b;
    }

    /// <summary>Tabela e hekurit e grupit (gjithsej për të gjitha muret e tij: një "element").</summary>
    public BarSchedule Schedule()
    {
        var sch = new BarSchedule();
        foreach (var p in Positions)
            sch.Rows.Add(new BarRow(p.Nr, p.Dia, p.Shape, p.Role, p.Length, p.PerElement, 1, p.Sketch) { Note = p.Note });
        sch.Summarize();
        return sch;
    }

    /// <summary>Tabela e hekurit vetëm për bashkësitë e dhëna (p.sh. një mur i kafazit), me numrat e grupit.</summary>
    public BarSchedule Schedule(IEnumerable<RebarSet> sets)
    {
        var count = new Dictionary<int, int>();
        foreach (var x in sets)
            if (PosOf.TryGetValue(x, out var nr)) count[nr] = count.GetValueOrDefault(nr) + x.Pieces;
        var sch = new BarSchedule();
        foreach (var p in Positions.Where(q => count.ContainsKey(q.Nr)))
            sch.Rows.Add(new BarRow(p.Nr, p.Dia, p.Shape, p.Role, p.Length, count[p.Nr], 1, p.Sketch) { Note = p.Note });
        sch.Summarize();
        return sch;
    }

    /// <summary>Çelësi i formës: Ø, forma dhe gjatësitë e brinjëve (10 mm).</summary>
    static string Key(WallStack s, RebarSet x)
    {
        var sb = new StringBuilder();
        sb.Append(x.Role).Append('|').Append(x.Dia.ToString(CultureInfo.InvariantCulture)).Append('|').Append(x.Shape).Append('|');
        // te muri me hark brinjët maten në vijën e hapur, që e njëjta stafë të mos dalë me dy numra brenda dhe jashtë harkut
        var c = s.Axis is null ? x.Curve : Local(s, x).Select(q => new P3(q.U, q.V, q.Z)).ToList();
        for (int i = 1; i < c.Count; i++) sb.Append(Num.K((c[i] - c[i - 1]).Len, 10)).Append(',');
        sb.Append('|').Append(Num.K(x.BarLength, 10)); if (Radius(s, x) is { } rad) sb.Append("|R").Append(Num.K(rad, 10));
        return sb.ToString();
    }

    /// <summary>Rrezja (mm, plotë në cm) e shufrës që ndjek murin me hark; 0 kur boshti nuk është rreth; null kur shufra nuk lakohet.</summary>
    static double? Radius(WallStack s, RebarSet x)
    {
        if (s.Axis is not { } ax || x.Curve.Count < 3 || x.Role == BarRole.Stirrup || x.Shape == "U" || x.Curve.Max(q => q.Z) - x.Curve.Min(q => q.Z) > 1) return null;
        return ax.R is null ? 0 : Math.Round((x.Curve[x.Curve.Count / 2].XY - ax.Center).Len / 10) * 10;
    }

    /// <summary>Koordinatat lokale (u, v, z) të kurbës së shufrës së parë.</summary>
    public static List<(double U, double V, double Z)> Local(WallStack s, RebarSet x) =>
        Unbent(s, x.Curve.Select(q => { var l = s.Local(q.XY); return (l.X, l.Y, q.Z); }).ToList());

    /// <summary>Muri me hark: kulmet e harkut nuk janë kthesa të shufrës (te vija e hapur ajo është e drejtë).</summary>
    static List<(double U, double V, double Z)> Unbent(WallStack s, List<(double U, double V, double Z)> c)
    {
        if (s.Axis is null) return c;
        for (int i = c.Count - 2; i > 0; i--)
        {
            var (a, b, e) = (new P3(c[i - 1].U, c[i - 1].V, c[i - 1].Z), new P3(c[i].U, c[i].V, c[i].Z), new P3(c[i + 1].U, c[i + 1].V, c[i + 1].Z)); double l = (e - a).Len;
            if (l > 1 && (b - a).Len + (e - b).Len - l < 0.05) c.RemoveAt(i);
        }
        return c;
    }

    /// <summary>
    /// Skica 2D (mm reale) për tabelën: stafat në rrafshin e tyre; shufrat e hapura si (anësor, gjatësor) me boshtin
    /// gjatësor sipas brinjës më të gjatë (si te kolonat).
    /// </summary>
    public static List<P2> Sketch(WallStack s, RebarSet x)
    {
        var loc = Local(s, x);
        if (loc.Count < 2) return new();
        double[] R(Func<(double U, double V, double Z), double> f) => new[] { loc.Min(f), loc.Max(f) };
        var ranges = new[] { R(q => q.U), R(q => q.V), R(q => q.Z) }.Select(a => a[1] - a[0]).ToArray();
        double C((double U, double V, double Z) q, int ax) => ax == 0 ? q.U : ax == 1 ? q.V : q.Z;
        if (x.Role == BarRole.Stirrup)
        {
            var ax = Enumerable.Range(0, 3).OrderByDescending(i => ranges[i]).Take(2).OrderBy(i => i).ToArray();
            var pts = loc.Select(q => new P2(C(q, ax[0]), C(q, ax[1]))).ToList();
            if (pts.Count > 2 && (pts[0] - pts[^1]).Len < 1) pts.RemoveAt(pts.Count - 1);
            return pts;
        }
        // boshti gjatësor: drejtimi i brinjës më të gjatë
        int best = 1; double bl = 0;
        for (int i = 1; i < loc.Count; i++)
        {
            double l = Math.Sqrt(Math.Pow(loc[i].U - loc[i - 1].U, 2) + Math.Pow(loc[i].V - loc[i - 1].V, 2) + Math.Pow(loc[i].Z - loc[i - 1].Z, 2));
            if (l > bl) { bl = l; best = i; }
        }
        var d = new[] { loc[best].U - loc[best - 1].U, loc[best].V - loc[best - 1].V, loc[best].Z - loc[best - 1].Z };
        int along = Enumerable.Range(0, 3).OrderByDescending(i => Math.Abs(d[i])).First();
        int lat = Enumerable.Range(0, 3).Where(i => i != along).OrderByDescending(i => ranges[i]).First();
        var p0 = loc[0];
        var res = loc.Select(q => new P2(C(q, lat) - C(p0, lat), C(q, along) - C(p0, along))).ToList();
        // shufra e drejtë e pjerrët (diagonalja): gjatësia e vërtetë
        if (loc.Count == 2) return new() { new P2(0, 0), new P2(0, bl) };
        return res;
    }
}
