using Vk.Core.Analysis;

namespace Vk.Core.Edit;

/// <summary>Pikë analitike që kapet: nyja e kolonës, një skaj i vijës së trarit a të murit, ose mesi i saj (gjithë vija anash).</summary>
/// <param name="End">0 = nisja ose kolona, 1 = fundi, 2 = mesi i vijës.</param>
/// <param name="Set">E vendosur me dorë.</param>
public sealed record ANode(string Elem, Cat Cat, int End, P2 At, bool Set);

/// <summary>Zvarritja e një pike: vendi i ri, ku u ngjit dhe lidhjet që dalin. Asgjë nuk ka ndryshuar ende.</summary>
public sealed class NodePull
{
    public ANode Node { get; init; } = null!;
    public P2 To { get; set; }
    /// <summary>Ku u ngjit ("nyja e K3", "aksi i murit M1"); bosh = pa ngjitje.</summary>
    public string Snap { get; set; } = "";
    public MidasChoice Choice { get; set; } = new();
    public AnalyticFloor Floor { get; set; } = null!;
    internal P2? Auto; internal string Seen = "";
}

/// <summary>
/// Hapi 4: pikat dhe vijat analitike lëvizin me maus ose me numra, brenda trupit të elementit; struktura nuk preket. Çdo pikë ngjitet te nyjet dhe
/// akset e tjera, dhe lidhjet rillogariten menjëherë, prandaj te MIDAS elementet shkojnë të lidhura.
/// </summary>
public sealed partial class PlanEditor
{
    /// <summary>Pamja analitike është hapur: kapen pikat e modelit, jo trupat.</summary>
    public bool NodesOn { get => _nodesOn; set { _nodesOn = value; if (!value) { Pull = null; NodePick = null; } } }
    bool _nodesOn; bool NodesNow => _nodesOn && Tool == PlanTool.Select && Base is null;
    /// <summary>Pika e zgjedhur (elementi dhe skaji).</summary>
    public (string Elem, int End)? NodePick { get => _nodePick is { } p && Sel.Contains(p.Elem) ? p : null; private set => _nodePick = value; }
    (string Elem, int End)? _nodePick; List<ANode>? _nodes; (AnalyticFloor? F, string Sel) _nodesFor;
    public ANode? NodeOn => NodePick is { } p ? Nodes().FirstOrDefault(n => n.Elem == p.Elem && n.End == p.End) : null;
    public NodePull? Pull { get; private set; }

    /// <summary>Pikat e katit: nyjet e kolonave dhe skajet e vijave; mesi i vijës vetëm te elementi i zgjedhur.</summary>
    public List<ANode> Nodes()
    {
        var f = Links(); string sel = string.Join(",", Sel); if (_nodes is not null && ReferenceEquals(_nodesFor.F, f) && _nodesFor.Sel == sel) return _nodes;
        var mv = NodeMoves.Of(S.Live); var res = new List<ANode>(); bool Set(string id, int end) => mv.ContainsKey(NodeMove.KeyOf(id, end)); var byId = S.Live.Elements.ToDictionary(e => e.Id);
        foreach (var e in Lv.Els.Where(e => !e.Below && e.Cat == Cat.Column)) res.Add(new(e.Id, Cat.Column, 0, NodeMoves.Column(e.E, e.Poly, mv), Set(e.Id, 0)));
        // te kati i fundit kolonat mbarojnë këtu: nyja e tyre është ajo ku lidhen trarët
        foreach (var l in f.Links.Where(l => l.HostCat == Cat.Column && l.Host.Length > 0)) if (!res.Any(n => n.Cat == Cat.Column && (n.At - l.Node).Len < 400)) res.Add(new(l.Host, Cat.Column, 0, l.Node, Set(l.Host, 0)));
        foreach (var b in f.Bars)
        {
            if (!byId.TryGetValue(b.Elem, out var e) || NodeMoves.Body(e) is null) continue; P2 a = b.Pts[0], z = b.Pts[^1]; res.Add(new(b.Elem, b.Cat, 0, a, Set(b.Elem, 0))); res.Add(new(b.Elem, b.Cat, 1, z, Set(b.Elem, 1)));
            if (Sel.Contains(b.Elem)) res.Add(new(b.Elem, b.Cat, 2, (a + z) / 2, false));
        }
        _nodesFor = (f, sel); return _nodes = res;
    }

    /// <summary>Pika nën maus: ato të elementit të zgjedhur kanë përparësi, pastaj nyja e kolonës, sepse ajo i merr trarët me vete.</summary>
    public ANode? NodeAt(P2 q, double tol) => !NodesOn || Busy || Tool != PlanTool.Select ? null : Nodes().Where(n => (n.At - q).Len <= tol).OrderBy(n => Sel.Contains(n.Elem) ? 0 : n.Cat == Cat.Column ? 1 : 2).ThenBy(n => (n.At - q).Len).FirstOrDefault();

    /// <summary>
    /// Elementet nën maus. Te pamja analitike ai që ka vijën aty del para trupave pa vijë te ky kat (muri i bazamentit nën traun), pas kolonave.
    /// </summary>
    public List<PlanEl> Under(P2 q, double tol)
    {
        var at = Lv.At(q, tol); if (!NodesNow) return at; double near = Math.Max(tol * 2, 60);
        var on = Links().Bars.Select(b => (b.Elem, D: Enumerable.Range(0, Math.Max(0, b.Pts.Count - 1)).Select(i => Geo.DistToSeg(q, b.Pts[i], b.Pts[i + 1])).DefaultIfEmpty(1e9).Min())).Where(x => x.D <= near).GroupBy(x => x.Elem).ToDictionary(g => g.Key, g => g.Min(x => x.D)); if (on.Count == 0) return at;
        foreach (var id in on.Keys) if (!at.Any(e => e.Id == id) && Lv.Get(id) is { } e) at.Add(e);
        return at.OrderBy(e => e.Cat == Cat.Column && !e.Below ? 0 : on.ContainsKey(e.Id) ? 1 : 2).ThenBy(e => on.GetValueOrDefault(e.Id)).ToList();
    }

    /// <summary>Klikimi pa lëvizje: zgjidhet elementi dhe pika e tij.</summary>
    public void PickNode(ANode n) { if (!Sel.Contains(n.Elem) || Sel.Count != 1) Select(new[] { n.Elem }); NodePick = (n.Elem, n.End); Changed?.Invoke(); }

    /// <summary>Tastet te pamja analitike: shigjetat lëvizin pikën, Del e kthen te vendi automatik, Esc e lëshon; trupat nuk preken.</summary>
    bool NodeKey(string key)
    {
        if (Pull is not null) { if (key == "Escape") { StopPull(); return true; } return key == "Delete"; }
        if (!NodesNow) return false; if (key == "Escape" && NodePick is not null) { NodePick = null; Message = ""; Changed?.Invoke(); return true; }
        if (key != "Delete" || Sel.Count == 0) return false; Message = NodeOn is not { } n ? "Nuk fshihet struktura këtu: kalo te pamja Fizik" : !(n.End == 2 ? NodeMoves.Of(S.Live).Keys.Any(k => k == NodeMove.KeyOf(n.Elem, 0) || k == NodeMove.KeyOf(n.Elem, 1)) : n.Set) ? "Pika është te vendi automatik" : (n.End < 2 && AutoOf(n) is { } au ? MoveNode(n, au) : NodesAuto(new[] { n.Elem })) ? "Pika u kthye te vendi automatik" : "Pika është te vendi automatik"; Changed?.Invoke(); return true;
    }

    bool NodeNudge(int x, int y, bool big)
    {
        if (!NodesNow || Sel.Count == 0) return false; if (NodeOn is not { } n) { Message = "Nuk lëviz struktura këtu: kap një pikë ose kalo te pamja Fizik"; Changed?.Invoke(); return true; }
        if (!MoveNode(n, n.At + new P2(x, y) * (big ? 100 : 10))) { Message = "Nuk lëviz më: pika është te kufiri i trupit"; Changed?.Invoke(); } return true;
    }

    /// <summary>Skajet e vijës çohen te nyjet e kolonave ku mbështeten, aq sa lejon trupi; kthen sa u lidhën.</summary>
    public int NodesToHosts(string id)
    {
        int n = 0; foreach (int end in new[] { 0, 1 }) { var l = Links().Links.FirstOrDefault(l => l.Elem == id && l.End == end && l.HostCat == Cat.Column && l.Kind == LinkKind.Rigid); if (l is null || Nodes().FirstOrDefault(x => x.Elem == id && x.End == end) is not { } a) continue; if (MoveNode(a, l.Node)) n++; }
        if (n == 0) { Message = "Vija është e lidhur sa lejon trupi"; Changed?.Invoke(); } return n;
    }

    // ================================================================= zvarritja

    public void StartPull(ANode n)
    {
        Pull = new NodePull { Node = n, To = n.At, Floor = Links() };
        if (n.End < 2) Pull.Auto = AutoOf(n);
    }
    public void StopPull() { if (Pull is null) return; Pull = null; Changed?.Invoke(); }

    /// <summary>Vendi automatik i një pike: ai që del pa vendosjen me dorë.</summary>
    public P2? AutoOf(ANode n)
    {
        if (n.Cat == Cat.Column) return El(n.Elem) is { } c ? Geo.Centroid(PlanEl.Outline(c)) : null; if (!n.Set) return n.At; var f = Analytic.Floor(NodeMoves.With(S.Live, NodeMoves.Of(S.Live).Values.Where(m => m.Key != NodeMove.KeyOf(n.Elem, n.End))), Lv, S.Rules.AnalyticMerge); return f.Bars.FirstOrDefault(b => b.Elem == n.Elem) is { } b ? n.End == 1 ? b.Pts[^1] : b.Pts[0] : null;
    }
    Element? El(string id) => Lv.Get(id)?.E ?? S.Live.Elements.FirstOrDefault(e => e.Id == id);

    /// <summary>Pika ndjek mausin: ngjitet te nyjet, akset dhe faqet brenda <paramref name="tol"/> dhe mbetet brenda trupit.</summary>
    public void PullTo(P2 q, double tol)
    {
        if (Pull is not { } p || El(p.Node.Elem) is not { } e) return; var (to, snap) = SnapOn ? Magnet(p, e, q, tol) : (q, ""); to = Allowed(e, p.Node, to); p.To = to; p.Snap = snap;
        string key = $"{to.X:0},{to.Y:0}"; if (key == p.Seen) return; p.Seen = key; p.Choice = ChoiceOf(p.Node, to, p.Auto); p.Floor = NodeFloor(p.Choice); Changed?.Invoke();
    }

    /// <summary>Lëshimi: një ndryshim i vetëm, që zbrapset me Ctrl+Z.</summary>
    public bool DropPull()
    {
        if (Pull is not { } p) return false; Pull = null; if ((p.To - p.Node.At).Len < 1) { Changed?.Invoke(); return false; }
        return NodeDo(p.Node, p.Choice, p.Floor);
    }

    bool NodeDo(ANode n, MidasChoice c, AnalyticFloor f)
    {
        if (c.Nodes is null && c.Auto is null || El(n.Elem) is not { } e) return false; var keep = Sel.ToList(); var pick = (n.Elem, n.End); int before = Links().Count(LinkKind.Rigid), now = f.Count(LinkKind.Rigid); bool auto = c.Nodes is not { Count: > 0 };
        bool ok = Apply(new[] { new PlanOp { Kind = PlanKinds.Midas, Midas = c, Level = Level.Name, Text = $"{S.Name(e)}: {(n.Cat == Cat.Column ? "nyja analitike" : n.End == 2 ? "vija analitike" : n.End == 1 ? "fundi i vijës analitike" : "nisja e vijës analitike")} {(auto ? "→ automatike" : Say(n, c))}" } });
        if (!ok) return false; Select(keep.Count > 0 ? keep : new[] { n.Elem }); NodePick = pick; Message = $"{f.Count(LinkKind.Direct)} lidhje në një pikë · {now} të ngurta{(now == before ? "" : now < before ? $" (ishin {before})" : $" (ishin {before})")}"; Changed?.Invoke(); return true;
    }

    static string Say(ANode n, MidasChoice c)
    {
        static string Cm(double mm) => (mm < 0 ? "−" : "+") + Num.F(Math.Abs(mm) / 10, "0.#"); if (c.Nodes!.FirstOrDefault(m => m.Elem == n.Elem && (n.End == 2 || m.End == n.End)) is not { } m) return "";
        return n.Cat == Cat.Column ? $"{Cm(m.Dx)} / {Cm(m.Dy)} cm" : n.End == 2 ? $"{Cm(m.Dy)} cm anash" : $"{Cm(n.End == 1 ? m.Dx : -m.Dx)} cm përgjatë, {Cm(m.Dy)} cm anash";
    }

    // ================================================================= çfarë lejohet dhe ku ngjitet

    P2 Allowed(Element e, ANode n, P2 q)
    {
        if (n.Cat == Cat.Column) return NodeMoves.Inside(PlanEl.Outline(e), q); if (NodeMoves.Body(e) is not { } b) return n.At;
        // vija e murit është një për të gjitha katet: anash lejon trupi më i hollë
        if (e.Cat == Cat.Wall && NodeMoves.Line(S.Live, e) is { Count: > 1 } line) { double lo = -b.B / 2, hi = b.B / 2; foreach (var w in line) if (NodeMoves.Body(w) is { } o) { double c = (o.A - b.A).Dot(b.U.Perp); lo = Math.Max(lo, c - o.B / 2); hi = Math.Min(hi, c + o.B / 2); } if (hi >= lo) q += b.U.Perp * (Math.Clamp((q - b.A).Dot(b.U.Perp), lo, hi) - (q - b.A).Dot(b.U.Perp)); }
        if (n.End == 2) return n.At + b.U.Perp * (Math.Clamp((q - b.A).Dot(b.U.Perp), -b.B / 2, b.B / 2) - (n.At - b.A).Dot(b.U.Perp));
        return NodeMoves.ForEnd(e, n.End == 1, q) is { } m && NodeMoves.End(e, n.End == 1, new Dictionary<string, NodeMove> { [m.Key] = m }) is { } x ? x : n.At;
    }

    (P2 To, string Snap) Magnet(NodePull p, Element e, P2 q, double tol)
    {
        var n = p.Node; var f = Links(); var pts = new List<(P2 At, string Name)>(); var lines = new List<(P2 A, P2 U, double L, string Name)>(); string Name(string id) => El(id) is { } x ? S.Name(x) : id; string Host(string id, Cat c) => c == Cat.Column ? Name(id) : $"{(c == Cat.Wall ? "murit" : "traut")} {Name(id)}";
        if (n.Cat == Cat.Column)
        {
            // akset që vijnë te kjo kolonë, dhe kryqëzimet e tyre
            var poly = PlanEl.Outline(e); pts.Add((Geo.Centroid(poly), "qendra")); var ids = PlanLevel.Stack(S.Live, e).Select(x => x.Id).ToHashSet(); var ax = new List<(P2 A, P2 U, double L, string Name)>();
            foreach (var l in f.Links.Where(l => ids.Contains(l.Host) && l.Cat is Cat.Beam or Cat.Wall)) if (El(l.Elem) is { } o && NodeMoves.Body(o) is { } b) { var a = l.Axis - b.U * 3000; if (!ax.Any(x => Math.Abs(x.U.Cross(b.U)) < 0.01 && Math.Abs((x.A - a).Dot(b.U.Perp)) < 5)) ax.Add((a, b.U, 6000, $"aksi i {Host(l.Elem, l.Cat)}")); }
            for (int i = 0; i < ax.Count; i++) for (int j = i + 1; j < ax.Count; j++) if (Meet(ax[i].A, ax[i].U, ax[j].A, ax[j].U) is { } x && Geo.DistToPoly(poly, x) < 5 | Geo.Inside(poly, x)) pts.Add((x, "kryqëzimi i akseve"));
            lines.AddRange(ax); foreach (var g in S.Live.Grids.Where(g => g.C is null && (g.B - g.A).Len > 1)) lines.Add((g.A, (g.B - g.A).Unit, (g.B - g.A).Len, $"aksi {g.Name}"));
            for (int i = 0; i < poly.Count && poly.Count <= 12; i++) { P2 a = poly[i], b = poly[(i + 1) % poly.Count]; pts.Add((a, "cepi")); if ((b - a).Len > 100) pts.Add(((a + b) / 2, "mesi i faqes")); }
        }
        else if (NodeMoves.Body(e) is { } b)
        {
            var c = b.A + b.U * (n.End == 1 ? b.L : 0); if (p.Auto is { } au) pts.Add((au, "vendi automatik"));
            foreach (var x in Nodes().Where(x => x.Cat == Cat.Column)) pts.Add((x.At, $"nyja e {Name(x.Elem)}"));
            foreach (var o in f.Bars.Where(o => o.Elem != n.Elem)) for (int i = 0; i + 1 < o.Pts.Count; i++)
                {
                    P2 a = o.Pts[i], v = o.Pts[i + 1] - a; if (v.Len < 1) continue; lines.Add((a, v.Unit, v.Len, $"aksi i {Host(o.Elem, o.Cat)}"));
                    if (n.End < 2 && Meet(b.A, b.U, a, v.Unit) is { } x && (x - a).Dot(v.Unit) is var s && s > -b.B && s < v.Len + b.B) pts.Add((x, $"aksi i {Host(o.Elem, o.Cat)}"));
                }
            if (n.End < 2) { pts.Add((c, "skaji i trupit")); lines.Add((b.A - b.U * NodeMoves.MaxOut, b.U, b.L + 2 * NodeMoves.MaxOut, "mesi i trupit")); foreach (int k in new[] { -1, 1 }) lines.Add((b.A - b.U * NodeMoves.MaxOut + b.U.Perp * (k * b.B / 2), b.U, b.L + 2 * NodeMoves.MaxOut, "faqja")); }
            else
            {
                // gjithë vija anash: vlen vetëm largësia pingul me të
                double at = (q - b.A).Dot(b.U.Perp); (double T, string Name)? best = null; void Lat(double t, string name) { if (Math.Abs(t) <= b.B / 2 + 1 && Math.Abs(t - at) <= tol && (best is null || Math.Abs(t - at) < Math.Abs(best.Value.T - at) - 0.5)) best = (t, name); }
                Lat(0, "mesi i trupit"); foreach (var l in f.Links.Where(l => l.Elem == n.Elem && l.HostCat == Cat.Column)) Lat((l.Node - b.A).Dot(b.U.Perp), $"nyja e {Name(l.Host)}"); Lat(-b.B / 2, "faqja"); Lat(b.B / 2, "faqja"); return best is { } z ? (q + b.U.Perp * (z.T - at), z.Name) : (q, "");
            }
        }
        if (pts.Select(x => (x.At, x.Name, D: (x.At - q).Len)).Where(x => x.D <= tol).OrderBy(x => x.D).Select(x => ((P2, string)?)(x.At, x.Name)).FirstOrDefault() is { } pt) return pt;
        var near = lines.Select(l => { var x = l.A + l.U * Math.Clamp((q - l.A).Dot(l.U), 0, l.L); return (At: x, l.Name, D: (x - q).Len); }).Where(x => x.D <= tol * 0.7).OrderBy(x => x.D).ToList(); return near.Count > 0 ? (near[0].At, near[0].Name) : (q, "");
    }
    static P2? Meet(P2 a, P2 u, P2 b, P2 v) { double den = u.Cross(v); return Math.Abs(den) < 0.17 ? null : a + u * ((b - a).Cross(v) / den); }

    // ================================================================= ndryshimi

    AnalyticFloor NodeFloor(MidasChoice c) => Analytic.Floor(NodeMoves.With(S.Live, NodeMoves.Of(S.Live).Values.Where(m => c.Auto?.Contains(m.Key) != true && c.Nodes?.Any(x => x.Key == m.Key) != true).Concat(c.Nodes ?? new())), Lv, S.Rules.AnalyticMerge);

    /// <summary>Çfarë ruhet kur pika shkon te <paramref name="to"/>: e njëjta nyje te gjithë kolona, e njëjta vijë te gjithë muri, trari te katet e lidhura.</summary>
    MidasChoice ChoiceOf(ANode n, P2 to, P2? auto)
    {
        var set = new Dictionary<string, NodeMove>(); var off = new HashSet<string>(); if (El(n.Elem) is not { } e) return new();
        void Put(NodeMove? m, bool back) { if (m is null) return; if (back) off.Add(m.Key); else set[m.Key] = m; }
        if (n.Cat == Cat.Column) { foreach (var x in All ? PlanLevel.Stack(S.Live, e) : new() { e }) { var m = NodeMoves.ForColumn(x, to); Put(m, Math.Abs(m.Dx) < 1 && Math.Abs(m.Dy) < 1); } }
        else if (Links().Bars.FirstOrDefault(b => b.Elem == n.Elem) is { } bar && NodeMoves.Body(e) is { } b)
        {
            var mv = NodeMoves.Of(S.Live); P2 v = to - n.At, a = n.End is 0 ? to : n.End == 2 ? bar.Pts[0] + v : bar.Pts[0], z = n.End is 1 ? to : n.End == 2 ? bar.Pts[^1] + v : bar.Pts[^1]; bool home = auto is { } au && (au - to).Len < 1; bool[] mine = { n.End != 1, n.End != 0 };
            if (n.Cat == Cat.Beam) foreach (var x in Group(Lv.Get(n.Elem) ?? new PlanEl { E = e, Poly = PlanEl.Outline(e), A = e.P1.XY, B = e.P2.XY })) foreach (int k in new[] { 0, 1 }) { if (mine[k]) Put(NodeMoves.ForEnd(x, k == 1, k == 0 ? a : z), home); }
            else
            {
                // muri: vija e re vlen në gjithë lartësinë; skaji që bie te i njëjti vend merr pikën, të tjerët rrinë mbi të njëjtën vijë
                foreach (var (m, same) in NodeMoves.Rows(NodeMoves.Line(S.Live, e), b, a, z)) if (same < 0) Put(m, Math.Abs(m.Dx) < 1 && Math.Abs(m.Dy) < 1); else if (mine[same]) Put(m, home);
            }
        }
        var now = S.Live.Midas?.Nodes?.Select(m => m.Key).ToHashSet() ?? new(); var back = off.Where(now.Contains).ToList(); return new() { Nodes = set.Count > 0 ? set.Values.ToList() : null, Auto = back.Count > 0 ? back : null };
    }

    /// <summary>Pika te një vend i dhënë (paneli me numra).</summary>
    public bool MoveNode(ANode n, P2 to) { if (El(n.Elem) is not { } e) return false; var c = ChoiceOf(n, Allowed(e, n, to), n.End < 2 ? AutoOf(n) : null); return NodeDo(n, c, NodeFloor(c)); }

    /// <summary>Kolona: ex, ey në boshtet e saj; trau dhe muri: sa zgjatet skaji (+ = jashtë trupit) dhe sa anash. Null = mbetet si është.</summary>
    public (double X, double Y) NodeXY(ANode n)
    {
        static double Z(double v) => Math.Abs(v) < 0.05 ? 0 : v; if (El(n.Elem) is not { } e) return default; if (n.Cat == Cat.Column) { var v = (n.At - Geo.Centroid(PlanEl.Outline(e))).Rot(-e.Angle); return (Z(v.X), Z(v.Y)); }
        if (NodeMoves.Body(e) is not { } b) return default; var w = n.At - (b.A + b.U * (n.End == 1 ? b.L : 0)); return (Z((n.End == 1 ? 1 : -1) * w.Dot(b.U)), Z(w.Dot(b.U.Perp)));
    }
    public bool NodeTo(ANode n, double? x, double? y)
    {
        if (El(n.Elem) is not { } e) return false; var (x0, y0) = NodeXY(n); double u = x ?? x0, t = y ?? y0; if (n.Cat == Cat.Column) return MoveNode(n, Geo.Centroid(PlanEl.Outline(e)) + new P2(u, t).Rot(e.Angle));
        return NodeMoves.Body(e) is { } b && MoveNode(n, b.A + b.U * (n.End == 1 ? b.L + u : -u) + b.U.Perp * t);
    }

    /// <summary>Të gjitha pikat e elementeve të dhëna (me katet e tyre) kthehen te vendi automatik; null = gjithë projekti.</summary>
    public bool NodesAuto(IReadOnlyCollection<string>? ids = null)
    {
        if (S.Live.Midas?.Nodes is not { Count: > 0 } now) return false; var keep = Sel.ToList(); MidasChoice c; string text;
        if (ids is null) { c = new() { Auto = new() { "*" } }; text = $"Pikat analitike → automatike ({now.Count})"; }
        else { var all = ids.Select(El).OfType<Element>().SelectMany(e => e.Cat == Cat.Wall ? NodeMoves.Line(S.Live, e) : e.Cat == Cat.Column ? PlanLevel.Stack(S.Live, e) : Lv.Get(e.Id) is { } pe ? Group(pe) : new() { e }).Select(e => e.Id).ToHashSet(); var k = now.Where(m => all.Contains(m.Elem)).Select(m => m.Key).ToList(); if (k.Count == 0) return false; c = new() { Auto = k }; text = $"{string.Join(", ", ids.Take(3).Select(i => El(i) is { } e ? S.Name(e) : i))}: pikat analitike → automatike"; }
        bool ok = Apply(new[] { new PlanOp { Kind = PlanKinds.Midas, Midas = c, Level = Level.Name, Text = text } }); if (ok && keep.Count > 0) Select(keep); return ok;
    }

    /// <summary>Vendosja e propozuar bëhet ndryshim i projektit.</summary>
    public bool Fit(NodeFit f, string what)
    {
        var now = NodeMoves.Of(S.Live); var set = f.Moves.Where(m => !now.TryGetValue(m.Key, out var o) || Math.Abs(o.Dx - m.Dx) + Math.Abs(o.Dy - m.Dy) > 0.5).ToList(); var back = now.Keys.Except(f.Moves.Select(m => m.Key)).ToList(); if (set.Count + back.Count == 0) { Message = "Pikat janë tashmë te vendi më i mirë"; Changed?.Invoke(); return false; }
        var keep = Sel.ToList(); bool ok = Apply(new[] { new PlanOp { Kind = PlanKinds.Midas, Midas = new() { Nodes = set.Count > 0 ? set : null, Auto = back.Count > 0 ? back : null }, Level = Level.Name, Text = $"{what}: pikat analitike te vendi më i mirë ({f.Now} → {f.After} të ngurta)" } });
        if (ok) { if (keep.Count > 0) Select(keep); Message = $"{f.Now} lidhje të ngurta → {f.After}; struktura nuk lëvizi"; Changed?.Invoke(); } return ok;
    }
}
