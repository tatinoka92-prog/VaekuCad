using System.Text.Json.Serialization;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>
/// Një pikë analitike e vendosur me dorë: nyja e kolonës ose një skaj i vijës së trarit a të murit. Zhvendosja matet në boshtet e vetë
/// elementit, prandaj pika e ndjek kur elementi lëviz ose rrotullohet. Elementi fizik nuk preket.
/// </summary>
public sealed class NodeMove
{
    public string Elem { get; set; } = "";
    /// <summary>Trau, muri: 0 = nisja, 1 = fundi; kolona: 0.</summary>
    public int End { get; set; }
    /// <summary>Kolona: nga qendra e seksionit përgjatë b. Trau, muri: nga skaji i trupit përgjatë aksit, + = drejt fundit (mm).</summary>
    public double Dx { get; set; }
    /// <summary>Kolona: përgjatë h. Trau, muri: anash, + = majtas drejtimit (mm).</summary>
    public double Dy { get; set; }
    [JsonIgnore] public string Key => KeyOf(Elem, End);
    public static string KeyOf(string elem, int end) => $"{elem}|{end}";
}

/// <summary>Vendosja e propozuar e pikave: sa lidhje të ngurta kishte dhe sa mbeten.</summary>
/// <param name="Before">Lidhje të ngurta te kolonat, me pikat në vendin automatik.</param>
/// <param name="Lever">Krahu më i madh që del nga llogaria (mm): momenti i tij nuk hyn më te kolona.</param>
/// <param name="Now">Lidhje të ngurta te kolonat siç është projekti tani.</param>
public sealed record NodeFit(List<NodeMove> Moves, int Before, int After, double Lever, int Now);

/// <summary>Pikat e vendosura me dorë mbi modelin analitik dhe vendi i tyre më i mirë.</summary>
public static class NodeMoves
{
    /// <summary>Sa jashtë trupit zgjatet vija e trarit ose e murit (mm).</summary>
    public const double MaxOut = 2000;

    public static Dictionary<string, NodeMove> Of(VkProject p) { var d = new Dictionary<string, NodeMove>(); if (p.Midas?.Nodes is { } l) foreach (var m in l) d[m.Key] = m; return d; }

    /// <summary>I njëjti projekt me pika të tjera (null = të gjitha automatike), pa prekur origjinalin.</summary>
    public static VkProject With(VkProject p, IEnumerable<NodeMove>? nodes)
    {
        var c = p.With(p.Elements); var l = nodes?.ToList(); c.Midas = new MidasChoice { Skip = p.Midas?.Skip ?? new(), Ok = p.Midas?.Ok ?? new(), Nodes = l is { Count: > 0 } ? l : null }; return c;
    }

    // ================================================================= kolona

    /// <summary>Nyja e kolonës: qendra e seksionit, ose vendi me dorë brenda tij.</summary>
    internal static P2 Column(Element e, List<P2> poly, IReadOnlyDictionary<string, NodeMove> moves) { var c = Geo.Centroid(poly); return moves.Count > 0 && moves.TryGetValue(NodeMove.KeyOf(e.Id, 0), out var m) ? Inside(poly, c + new P2(m.Dx, m.Dy).Rot(e.Angle)) : c; }

    /// <summary>Pika brenda konturës; ajo jashtë çohet te faqja më e afërt.</summary>
    public static P2 Inside(List<P2> poly, P2 q)
    {
        if (Geo.Inside(poly, q)) return q; P2 best = q; double d = double.MaxValue;
        for (int i = 0; i < poly.Count; i++) { P2 a = poly[i], v = poly[(i + 1) % poly.Count] - a; double l = v.Dot(v); if (l < 1e-6) continue; var x = a + v * Math.Clamp((q - a).Dot(v) / l, 0, 1); if ((x - q).Len < d) { d = (x - q).Len; best = x; } }
        return best;
    }

    /// <summary>Zhvendosja e kolonës në boshtet e saj, për një pikë të planit.</summary>
    public static NodeMove ForColumn(Element e, P2 q)
    {
        var poly = PlanEl.Outline(e); var v = (Inside(poly, q) - Geo.Centroid(poly)).Rot(-e.Angle); return new() { Elem = e.Id, Dx = Math.Round(v.X, 1), Dy = Math.Round(v.Y, 1) };
    }

    // ================================================================= trau dhe muri

    /// <summary>Vija në mes të trupit: nisja, drejtimi, gjatësia dhe gjerësia. Null te muri me hark dhe te elementet e tjera.</summary>
    public static (P2 A, P2 U, double L, double B)? Body(Element e)
    {
        if (e.Cat == Cat.Wall && CurveAxis.Of(e) is not null || e.Cat is not (Cat.Beam or Cat.Wall)) return null; var d = e.P2.XY - e.P1.XY; if (d.Len < 50) return null; var u = d.Unit;
        if (e.Cat == Cat.Wall) return (e.P1.XY, u, d.Len, e.B);
        var o = PlanEl.Outline(e).Select(q => (q - e.P1.XY).Dot(u.Perp)).ToList(); return (e.P1.XY + u.Perp * ((o.Max() + o.Min()) / 2), u, d.Len, o.Max() - o.Min());
    }

    static (double S, double T) Clamp(double s, double t, double l, double b, bool end)
    {
        double more = l / 2 - 100; s = end ? Math.Clamp(s, -Math.Max(0, more), MaxOut) : Math.Clamp(s, -MaxOut, Math.Max(0, more)); return (s, Math.Clamp(t, -b / 2, b / 2));
    }

    /// <summary>Skaji i vendosur me dorë i një vije; null = automatik.</summary>
    internal static P2? End(Element e, bool end, IReadOnlyDictionary<string, NodeMove> moves)
    {
        if (moves.Count == 0 || !moves.TryGetValue(NodeMove.KeyOf(e.Id, end ? 1 : 0), out var m) || Body(e) is not { } x) return null; var (s, t) = Clamp(m.Dx, m.Dy, x.L, x.B, end); return x.A + x.U * ((end ? x.L : 0) + s) + x.U.Perp * t;
    }

    /// <summary>Zhvendosja e një skaji për një pikë të planit: anash mbetet brenda trupit, përgjatë aksit zgjatet ose shkurtohet.</summary>
    public static NodeMove? ForEnd(Element e, bool end, P2 q)
    {
        if (Body(e) is not { } x) return null; var v = q - (x.A + x.U * (end ? x.L : 0)); var (s, t) = Clamp(v.Dot(x.U), v.Dot(x.U.Perp), x.L, x.B, end); return new() { Elem = e.Id, End = end ? 1 : 0, Dx = Math.Round(s, 1), Dy = Math.Round(t, 1) };
    }

    /// <summary>
    /// Vija a–z e një trari ose muri, te të gjitha pjesët e tij në lartësi: skaji mbi të njëjtën pikë merr pikën vetë, të tjerët rrinë mbi të njëjtën vijë.
    /// End: 0 dhe 1 = skaji i njëjtë me nisjen dhe fundin e <paramref name="b"/>, −1 = skaj tjetër.
    /// </summary>
    internal static IEnumerable<(NodeMove M, int Same)> Rows(IEnumerable<Element> group, (P2 A, P2 U, double L, double B) b, P2 a, P2 z)
    {
        P2 u = (z - a).Unit; foreach (var x in group)
        {
            if (Body(x) is not { } o) continue; foreach (int k in new[] { 0, 1 })
            {
                var pe = o.A + o.U * (k == 1 ? o.L : 0); int same = (pe - b.A).Len < 60 ? 0 : (pe - (b.A + b.U * b.L)).Len < 60 ? 1 : -1;
                if (ForEnd(x, k == 1, same == 0 ? a : same == 1 ? z : a + u * (pe - a).Dot(u)) is { } m) yield return (m, same);
            }
        }
    }

    /// <summary>
    /// Muret që qëndrojnë mbi njëri-tjetrin në të njëjtën vijë: katet e të njëjtit mur dhe muri i bazamentit që i mban. Vija analitike e tyre lëviz bashkë,
    /// përndryshe muri lart humbet bazën. Muri me hark dhe elementet e tjera: vetëm ai.
    /// </summary>
    public static List<Element> Line(VkProject p, Element e)
    {
        var res = new List<Element> { e }; if (e.Cat != Cat.Wall || Body(e) is null) return res; var left = p.Of(Cat.Wall).Where(w => w.Id != e.Id && w.Role == e.Role).Select(w => (W: w, X: Body(w), Z0: Math.Min(w.P1.Z, w.P2.Z), Z1: Beams.WallTop(p, w))).Where(w => w.X is not null).ToList();
        for (int i = 0; i < res.Count; i++)
        {
            var a = Body(res[i])!.Value; double z0 = Math.Min(res[i].P1.Z, res[i].P2.Z), z1 = Beams.WallTop(p, res[i]);
            foreach (var w in left.ToList())
            {
                var o = w.X!.Value; if (Math.Min(Math.Abs(w.Z0 - z1), Math.Abs(w.Z1 - z0)) > 300 || Math.Abs(a.U.Cross(o.U)) > 0.02 || Math.Abs((o.A - a.A).Dot(a.U.Perp)) > Math.Max(a.B, o.B) / 2 + 20) continue;
                double s0 = (o.A - a.A).Dot(a.U), s1 = s0 + o.L * o.U.Dot(a.U); if (Math.Min(a.L, Math.Max(s0, s1)) - Math.Max(0, Math.Min(s0, s1)) < 100) continue; res.Add(w.W); left.Remove(w);
            }
        }
        return res;
    }

    // ================================================================= vendi më i mirë

    /// <summary>
    /// Vendi ku lidhet më shumë në një pikë: nyja e çdo kolone çohet, brenda seksionit të saj dhe njësoj në të gjitha katet, te kryqëzimi i akseve
    /// të trarëve e mureve që vijnë te ajo, por jo më larg se bc/4 nga mesi (EC8 5.4.1.2.1): më larg momenti është i madh dhe lidhja e ngurtë e mban. Skajet që mbeten anash çohen te nyja, kur ajo bie brenda trupit të tyre. Kolona pa fitim rri në mes.
    /// </summary>
    /// <param name="only">Vetëm këto kolona (cilido kat i tyre); null = i gjithë modeli.</param>
    public static NodeFit Best(VkProject p, Urim r, IReadOnlyCollection<string>? only = null)
    {
        double merge = r.AnalyticMerge; var moves = Of(p); if (only is null) moves.Clear(); var book = new LevelBook(p); var levels = book.All.Select(l => PlanLevel.Of(p, l)).Where(l => l.Els.Count > 0).ToList(); var by = p.Elements.ToDictionary(e => e.Id);
        List<ALink> Links(VkProject x) => levels.SelectMany(l => Analytic.Floor(x, l, merge).Links).ToList(); static bool OnColumn(ALink l) => l.HostCat == Cat.Column && l.Cat is Cat.Beam or Cat.Wall;
        var picked = only?.ToHashSet(); var stacks = new List<List<Element>>(); var seen = new HashSet<string>(); foreach (var c in p.Of(Cat.Column).Where(c => c.Role.Length == 0).OrderBy(c => c.P1.Z)) { if (seen.Contains(c.Id)) continue; var st = PlanLevel.Stack(p, c); foreach (var e in st) seen.Add(e.Id); if (picked is null || st.Any(e => picked.Contains(e.Id))) stacks.Add(st); }
        var mine = stacks.SelectMany(s => s).Select(e => e.Id).ToHashSet(); foreach (var id in mine) moves.Remove(NodeMove.KeyOf(id, 0));
        var auto = Links(With(p, moves.Values)); if (only is not null) foreach (var l in auto.Where(l => OnColumn(l) && mine.Contains(l.Host) && l.End < 2)) moves.Remove(NodeMove.KeyOf(l.Elem, l.End)); if (only is not null) auto = Links(With(p, moves.Values));
        int Rigid(List<ALink> l) => l.Count(x => x.Kind == LinkKind.Rigid && (OnColumn(x) || x.HostCat == Cat.Column) && mine.Contains(x.Host)); int before = Rigid(auto), now = Rigid(Links(p)); double lever = 0;
        foreach (var st in stacks)
        {
            static bool Near(Element e, P2 q) { var m = ForColumn(e, q); return Math.Abs(m.Dx) <= e.B / 4 + 1 && Math.Abs(m.Dy) <= (e.H > 0 ? e.H : e.B) / 4 + 1; }
            var ids = st.Select(e => e.Id).ToHashSet(); var at = auto.Where(l => OnColumn(l) && ids.Contains(l.Host)).ToList(); if (at.All(l => l.Kind != LinkKind.Rigid)) continue;
            // çdo tra ose mur që vjen te kolona është një vijë; i njëjti aks në disa kate peshon sa herë përsëritet
            var lines = at.Select(l => (L: l, X: Body(by[l.Elem]))).Where(x => x.X is not null).Select(x => (x.L, P: x.L.Axis, U: x.X!.Value.U)).ToList(); var polys = st.Select(e => PlanEl.Outline(e)).ToList(); var mid = Geo.Centroid(polys[0]);
            double Off(P2 q, (ALink L, P2 P, P2 U) x) => Math.Abs((q - x.P).Dot(x.U.Perp)); (int N, double Sum, double Far) Cost(P2 q) => (lines.Count(x => Off(q, x) > merge + 0.5), lines.Sum(x => Off(q, x)), (q - mid).Len);
            var cand = new List<P2>(); foreach (var x in lines) { cand.Add(x.P + x.U * (mid - x.P).Dot(x.U)); foreach (var y in lines) { double den = x.U.Cross(y.U); if (Math.Abs(den) > 0.26) cand.Add(x.P + x.U * ((y.P - x.P).Cross(y.U) / den)); } }
            var best = mid; var cost = Cost(mid);
            foreach (var q in cand.Where(q => st.Select((e, i) => (e, o: polys[i])).All(x => (Geo.Inside(x.o, q) || Geo.DistToPoly(x.o, q) < 1) && Near(x.e, q))))
            {
                var c = Cost(q); if (c.N > cost.N || c.N == cost.N && (best == mid || c.Sum > cost.Sum + 1 || c.Sum > cost.Sum - 1 && c.Far >= cost.Far - 1)) continue; best = q; cost = c;
            }
            if (best != mid) foreach (var e in st) { var m = ForColumn(e, best); if (Math.Abs(m.Dx) + Math.Abs(m.Dy) >= 1) { moves[m.Key] = m; lever = Math.Max(lever, new P2(m.Dx, m.Dy).Len); } }
        }
        // vijat që mbeten anash: skajet (ose gjithë vija, kur kolona ka edhe në mes) çohen te nyjet, brenda trupit; muri bashkë me katet e tij
        var left = Links(With(p, moves.Values)); int all = left.Count(l => l.Kind == LinkKind.Rigid); var kept = new Dictionary<string, NodeMove>(moves); double leverWas = lever; var done = new HashSet<string>();
        var onCol = left.Where(l => OnColumn(l)).ToLookup(l => l.Elem);
        foreach (var id in left.Where(l => OnColumn(l) && mine.Contains(l.Host) && l.Kind == LinkKind.Rigid && l.Ok).Select(l => l.Elem).Distinct())
        {
            if (done.Contains(id)) continue; var e = by[id]; var group = Line(p, e); foreach (var x in group) done.Add(x.Id); if (Body(e) is not { } b) continue;
            var ls = group.SelectMany(x => onCol[x.Id]).ToList(); if (ls.Any(l => !l.Ok)) continue; double At(P2 q) => (q - b.A).Dot(b.U); double Side(P2 q) => (q - b.A).Dot(b.U.Perp);
            P2 a, z; bool first = ls.Any(l => l.End == 0), last = ls.Any(l => l.End == 1);
            if (group.Count == 1 && ls.All(l => l.End < 2))
            {
                // pa kolonë në mes: secili skaj më vete
                foreach (var l in ls.Where(l => l.Kind == LinkKind.Rigid && mine.Contains(l.Host))) if (ForEnd(e, l.End == 1, l.Node) is { } m && End(e, l.End == 1, new Dictionary<string, NodeMove> { [m.Key] = m }) is { } q && (q - l.Node).Len <= merge) { moves[m.Key] = m; lever = Math.Max(lever, l.E.Len); }
                continue;
            }
            // një vijë e drejtë nëpër të gjitha nyjet e veta
            var row = ls.Select(l => l.Node).OrderBy(At).ToList(); P2 p0 = row[0], p1 = row[^1], u = (p1 - p0).Len > 1000 ? (p1 - p0).Unit : b.U; P2 On(double s) => p0 + u * ((s - At(p0)) / u.Dot(b.U));
            a = first ? ls.Where(l => l.End == 0).Select(l => l.Node).First() : On(0); z = last ? ls.Where(l => l.End == 1).Select(l => l.Node).First() : On(b.L); if (Math.Max(Math.Abs(Side(a)), Math.Abs(Side(z))) > b.B / 2 + 1 || row.Any(q => Math.Abs((q - p0).Dot(u.Perp)) > merge)) continue;
            // të gjitha muret e vijës duhet ta kenë brenda trupit të tyre: përndryshe njëri do të mbetej prapa
            var rows = Rows(group, b, a, z).ToList(); if (rows.Any(x => End(by[x.M.Elem], x.M.End == 1, new Dictionary<string, NodeMove> { [x.M.Key] = x.M }) is { } q && Math.Abs((q - a).Dot((z - a).Unit.Perp)) > 5)) continue;
            foreach (var x in rows) moves[x.M.Key] = x.M; lever = Math.Max(lever, ls.Max(l => l.E.Len));
        }
        // muret bashkohen edhe me njëri-tjetrin: vijat lëvizin vetëm kur lidhjet e ngurta pakësohen vërtet
        if (Links(With(p, moves.Values)).Count(l => l.Kind == LinkKind.Rigid) > all) { moves = kept; lever = leverWas; }
        return new(moves.Values.ToList(), before, Rigid(Links(With(p, moves.Values))), lever, now);
    }
}
