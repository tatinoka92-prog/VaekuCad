using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>
/// Krahu që kthehet: helikoidal (vija e ecjes hark) ose me shkelës të kthyer (L, U në një krah). Jep vendin e çdo pike përgjatë vijës së ecjes,
/// copat e drejta (këmbët) me kthesat ndërmjet tyre dhe rrjetën e elementeve të fundme me skajet e mbështetjet.
/// </summary>
public sealed class CurvedFlight
{
    /// <summary>Copa e drejtë ndërmjet dy kthesave: skajet djathtas dhe majtas në fillim (0) dhe në fund (1).</summary>
    public sealed record Leg(P2 R0, P2 L0, P2 R1, P2 L1)
    {
        public double W => (L0 - R0).Len;
        public double Len => Math.Max(0, ((R1 + L1) / 2 - (R0 + L0) / 2).Dot(U));
        /// <summary>Drejtimi i ngjitjes (pingul me skajin).</summary>
        public P2 U => (L0 - R0).Unit.Perp * -1;
    }

    /// <summary>Kthesa: qoshja e brendshme, e jashtmja dhe këmbët e së brendshmes te dy brinjët e jashtme.</summary>
    public sealed record Turn(P2 In, P2 Out, P2 F0, P2 F1, bool Right);

    public string Id { get; init; } = "";
    public string Mark { get; init; } = "";
    public string Type { get; init; } = "";
    public string Level { get; init; } = "";
    public bool Helical { get; init; }
    public List<P2> Outline { get; init; } = new();
    /// <summary>Vija e ecjes nga poshtë lart.</summary>
    public List<P2> Walk { get; init; } = new();
    public double Len { get; init; }
    public double B { get; init; }
    public double T { get; init; }
    public int N { get; init; }
    public double Z0 { get; init; }
    public double Z1 { get; init; }
    public double R => (Z1 - Z0) / N;
    /// <summary>Shkelësi në vijën e ecjes.</summary>
    public double G => Len / (N - 1);
    /// <summary>Pjerrësia e pllakës në vijën e ecjes.</summary>
    public double Slope => R / G;
    public double CosA => 1 / Math.Sqrt(1 + Slope * Slope);
    /// <summary>Trashësia vertikale e pllakës te vija e ecjes.</summary>
    public double Tv => T / CosA;
    public StairPlate Lower { get; init; } = new();
    public StairPlate Upper { get; init; } = new();
    public List<Leg> Legs { get; init; } = new();
    public List<Turn> Turns { get; init; } = new();

    internal CurvedFlight With(double t)
    {
        StairPlate Pl(StairPlate x) => x.Landing && Math.Abs(x.T - T) < 1 ? x.At(t) : x;
        return new() { Id = Id, Mark = Mark, Type = Type, Level = Level, Helical = Helical, Outline = Outline, Walk = Walk, Len = Len, B = B, T = t, N = N, Z0 = Z0, Z1 = Z1, Lower = Pl(Lower), Upper = Pl(Upper), Legs = Legs, Turns = Turns };
    }

    /// <summary>Krahu helikoidal ose i kthyer i elementit; null kur vija ose kontura nuk lexohet.</summary>
    public static CurvedFlight? Of(VkProject p, Urim r, Element e, IReadOnlyList<Element> landings, IReadOnlyList<Level> levels, string mark)
    {
        if (e.Outline.Count < 3 || StairForms.Of(e) is not (StairForm.Helikoidale or StairForm.Kthyer)) return null;
        double z0 = Math.Min(e.P1.Z, e.P2.Z), z1 = Math.Max(e.P1.Z, e.P2.Z), t = e.B > 0 ? e.B : 180; var ol = Geo.Clean(e.Outline.Select(q => q.XY).ToList()); if (z1 - z0 < 300) return null;
        int n = e.Steps > 1 ? e.Steps : Math.Max(2, (int)Math.Round((z1 - z0) / 175)); if (n < 3) return null;
        var legs = new List<Leg>(); var turns = new List<Turn>(); List<P2> walk; bool hel = StairForms.Curved(e); double b;
        if (hel)
        {
            var path = e.Path!.ToList(); if (path[0].Z > path[^1].Z) path.Reverse(); walk = Geo2(path.Select(q => q.XY)); if (walk.Count < 3) return null; b = Math.Abs(Geo.Area(ol)) / WinderPath.Length(walk);
        }
        else
        {
            if (StairForms.WinderWalk(e) is not { } w) return null; walk = w; if (WinderPath.Sides(ol, walk[0], walk[^1]) is not { } sd) return null; var (rs, ls) = sd; b = (rs[0] - ls[0]).Len; int m = rs.Count - 2;
            P2 r0 = rs[0], l0 = ls[0];
            for (int i = 1; i <= m; i++)
            {
                bool right = (rs[i] - rs[i - 1]).Cross(rs[i + 1] - rs[i]) < 0; var inn = right ? rs[i] : ls[i]; var o = right ? ls : rs;
                P2 Foot(P2 a, P2 c) => a + (c - a).Unit * (inn - a).Dot((c - a).Unit); P2 f0 = Foot(o[i - 1], o[i]), f1 = Foot(o[i], o[i + 1]);
                legs.Add(right ? new(r0, l0, inn, f0) : new(r0, l0, f0, inn)); turns.Add(new(inn, o[i], f0, f1, right)); (r0, l0) = right ? (inn, f1) : (f1, inn);
            }
            legs.Add(new(r0, l0, rs[^1], ls[^1]));
            // kthesat që mbulojnë njëra-tjetrën ose krahu që ngushtohet: forma nuk është ajo e njohur
            if (legs.Any(l => ((l.R1 + l.L1) / 2 - (l.R0 + l.L0) / 2).Dot(l.U) < -30 || l.W < 400) || legs.Max(l => l.W) > 1.6 * legs.Min(l => l.W)) return null;
        }
        double len = WinderPath.Length(walk); var (p0, d0) = WinderPath.At(walk, 0); var (p1, d1) = WinderPath.At(walk, len); var lv = levels.LastOrDefault(l => l.Elev <= z0 + 50);
        return new()
        {
            Id = e.Id, Mark = mark, Type = e.Type, Level = lv?.Name ?? Num.Level(z0), Helical = hel, Outline = ol, Walk = walk, Len = len, B = b, T = t, N = n, Z0 = z0, Z1 = z1, Legs = legs, Turns = turns,
            Lower = StairDesign.Plate(p, r, landings.ToList(), z0, p0, d0 * -1, t, levels.ToList(), -b / 2, b / 2, StairDesign.Foot(t, (z1 - z0) / n, len / Math.Max(1, n - 1))), Upper = StairDesign.Plate(p, r, landings.ToList(), z1, p1, d1, t, levels.ToList(), -b / 2, b / 2),
        };
        static List<P2> Geo2(IEnumerable<P2> l) { var res = new List<P2>(); foreach (var q in l) if (res.Count == 0 || (q - res[^1]).Len > 1) res.Add(q); return res; }
    }

    /// <summary>Pika në largësinë s të vijës së ecjes dhe w majtas saj; para nisjes dhe pas mbërritjes vija vazhdon drejt (pllakat e skajeve).</summary>
    public P2 At(double s, double w)
    {
        var (q, d) = WinderPath.At(Walk, Math.Clamp(s, 0, Len)); if (s < 0) q += d * s; else if (s > Len) q += d * (s - Len); return q + d.Perp * w;
    }

    List<(double S, P2 R, P2 L)>? _rays;
    /// <summary>Vendi i një pike përgjatë vijës së ecjes: ngritja (rrezja) që kalon nëpër të; në pllakat e skajeve &lt; 0 ose &gt; gjatësia.</summary>
    public double S(P2 q)
    {
        var (a, da) = WinderPath.At(Walk, 0); var (b, db) = WinderPath.At(Walk, Len); double s0 = (q - a).Dot(da), s1 = (q - b).Dot(db);
        if (s0 <= 0 && Math.Abs((q - a).Dot(da.Perp)) < 0.75 * B) return s0; if (s1 >= 0 && Math.Abs((q - b).Dot(db.Perp)) < 0.75 * B) return Len + s1;
        _rays ??= Enumerable.Range(0, 241).Select(i => { double s = Len * i / 240; var h = Helical ? (Right: At(s, -B / 2), Left: At(s, B / 2)) : WinderPath.Nosing(Outline, Walk, s); return (s, h.Right, h.Left); }).ToList();
        double best = double.MaxValue, at = 0;
        for (int i = 0; i < _rays.Count - 1; i++)
        {
            var (s, r, l) = _rays[i]; var (z, r2, l2) = _rays[i + 1]; var u = (l - r).Unit; var v = (l2 - r2).Unit; double f0 = (q - r).Cross(u), f1 = (q - r2).Cross(v), w = (q - r).Dot(u), over = Math.Max(0, Math.Max(-w, w - (l - r).Len));
            double miss = f0 >= 0 && f1 <= 0 ? over : over + Math.Min(Math.Abs(f0), Math.Abs(f1)); if (miss >= best - 1e-9) continue;
            best = miss; at = f0 >= 0 && f1 <= 0 && f0 - f1 > 1e-9 ? s + (z - s) * f0 / (f0 - f1) : Math.Abs(f0) < Math.Abs(f1) ? s : z;
        }
        return at;
    }

    // ---- rrjeta ----

    public enum Part { Landing, Leg, Turn }
    /// <summary>Një copë rrjete n×m: u tërthor (nga e djathta te e majta), v përgjatë; te kthesa u dhe v nisin nga qoshja e brendshme.</summary>
    public sealed class Block { public Part Kind; public int K; public int[,] Id = new int[0, 0]; public int[,] Tri = new int[0, 0]; public P3[] Dir = Array.Empty<P3>(); public P2 In, Out; public double Lu, Lv; public bool Low; }

    public sealed class Mesh
    {
        public ShellFe Fe { get; init; } = new();
        public List<Block> Blocks { get; } = new();
        public int[] Start = Array.Empty<int>(), End = Array.Empty<int>();
        /// <summary>Nyjet e skajit anësor që prekin një mur dhe gjatësia e mbështetur (mm).</summary>
        public HashSet<int> Side { get; } = new();
        public double SideLen { get; set; }
        public List<(P2 A, P2 B, string Wall)> SideLines { get; } = new();
        /// <summary>Sipërfaqja në plan e çdo trekëndëshi (mm²) dhe a është pushim.</summary>
        public List<(double A, bool Landing)> Area { get; } = new();
    }

    /// <summary>
    /// Rrjeta. Helikoidalja është sipërfaqe në hapësirë; krahu me shkelës të kthyer llogaritet si pllakë në planin e vet horizontal (ngarkesat në plan, trashësia
    /// pingul), skemë statikisht e lejuar që lë jashtë ndihmën e përthyerjes.
    /// </summary>
    public Mesh Build(double e, IEnumerable<Element>? walls, int nu = 8)
    {
        var m = new Mesh { Fe = new ShellFe { E = e, Nu = 0.2 } }; var fe = m.Fe; double step = B / nu; double Zs(double s) => Helical ? Z0 + (Z1 - Z0 - R) * Math.Clamp(s / Len, 0, 1) : 0;
        int Node(P2 q, double z) { fe.Nodes.Add(new(q.X, q.Y, z)); return fe.Nodes.Count - 1; }
        int[] Row(P2 r, P2 l, double z) => Enumerable.Range(0, nu + 1).Select(j => Node(r + (l - r) * (j / (double)nu), z)).ToArray();
        void Cells(Block b, double t, bool landing)
        {
            int n = b.Id.GetLength(0) - 1, k = b.Id.GetLength(1) - 1; b.Tri = new int[n, k];
            for (int i = 0; i < n; i++) for (int j = 0; j < k; j++)
            {
                int a = b.Id[i, j], c = b.Id[i + 1, j], d = b.Id[i + 1, j + 1], f = b.Id[i, j + 1]; b.Tri[i, j] = fe.Tris.Count;
                foreach (var (x, y, z) in (i + j) % 2 == 0 ? new[] { (a, c, d), (a, d, f) } : new[] { (a, c, f), (c, d, f) })
                { fe.Tris.Add((x, y, z, t)); P2 p = fe.Nodes[x].XY; m.Area.Add((Math.Abs((fe.Nodes[y].XY - p).Cross(fe.Nodes[z].XY - p)) / 2, landing)); }
            }
            m.Blocks.Add(b);
        }
        Block Strip(Part kind, int k, List<int[]> rows, double lv, bool low = false)
        {
            var b = new Block { Kind = kind, K = k, Id = new int[nu + 1, rows.Count], Dir = new P3[rows.Count - 1], Lu = (fe.Nodes[rows[0][0]] - fe.Nodes[rows[0][nu]]).Len, Lv = lv, Low = low };
            for (int j = 0; j < rows.Count; j++) for (int i = 0; i <= nu; i++) b.Id[i, j] = rows[j][i];
            for (int j = 0; j + 1 < rows.Count; j++) b.Dir[j] = (fe.Nodes[rows[j + 1][nu / 2]] - fe.Nodes[rows[j][nu / 2]]); return b;
        }
        int Div(double l) => Math.Max(1, (int)Math.Ceiling(l / step - 0.05));

        var (a0, u0) = WinderPath.At(Walk, 0); var (a1, u1) = WinderPath.At(Walk, Len); P2 r0 = Helical ? At(0, -B / 2) : Legs[0].R0, l0 = Helical ? At(0, B / 2) : Legs[0].L0;
        var cur = new List<int[]>(); double dl = Lower.Landing ? Lower.Depth : 0, dh = Upper.Landing ? Upper.Depth : 0;
        int[] row;
        if (dl > 50)
        {
            int k = Div(dl); for (int i = 0; i <= k; i++) { var o = u0 * -(dl * (k - i) / k); cur.Add(Row(r0 + o, l0 + o, Zs(0))); }
            Cells(Strip(Part.Landing, -1, cur, dl, true), Lower.T, true); m.Start = cur[0]; row = cur[^1];
        }
        else { row = Row(r0, l0, Zs(0)); m.Start = row; }
        if (Helical)
        {
            int k = Math.Max(8, Div(Len)); cur = new() { row }; for (int i = 1; i <= k; i++) { double s = Len * i / k; cur.Add(Row(At(s, -B / 2), At(s, B / 2), Zs(s))); }
            Cells(Strip(Part.Leg, 0, cur, Len), T, false); row = cur[^1];
        }
        else
            for (int k = 0; k < Legs.Count; k++)
            {
                var g = Legs[k];
                if (g.Len > 30)
                {
                    int c = Div(g.Len); cur = new() { row }; for (int i = 1; i <= c; i++) { double f = i / (double)c; cur.Add(Row(g.R0 + (g.R1 - g.R0) * f, g.L0 + (g.L1 - g.L0) * f, 0)); }
                    Cells(Strip(Part.Leg, k, cur, g.Len), T, false); row = cur[^1];
                }
                if (k == Turns.Count) break;
                // kthesa: katërkëndëshi qoshja e brendshme – këmba 0 – e jashtmja – këmba 1
                var t = Turns[k]; var b = new Block { Kind = Part.Turn, K = k, Id = new int[nu + 1, nu + 1], Lu = (t.F0 - t.In).Len, Lv = (t.F1 - t.In).Len, In = (t.F1 - t.In).Unit, Out = (t.In - t.F0).Unit };
                for (int j = 0; j <= nu; j++) for (int i = 0; i <= nu; i++)
                {
                    double x = i / (double)nu, y = j / (double)nu;
                    b.Id[i, j] = j == 0 ? row[t.Right ? i : nu - i] : Node(t.In + (t.F0 - t.In) * x + (t.F1 - t.In) * y + (t.Out - t.F0 - t.F1 + t.In) * (x * y), 0);
                }
                Cells(b, T, false); row = Enumerable.Range(0, nu + 1).Select(j => b.Id[0, t.Right ? j : nu - j]).ToArray();
            }
        m.End = row;
        if (dh > 50)
        {
            int k = Div(dh); cur = new() { row }; P2 q0 = fe.Nodes[row[0]].XY, q1 = fe.Nodes[row[nu]].XY; double z = fe.Nodes[row[0]].Z; for (int i = 1; i <= k; i++) { var o = u1 * (dh * i / k); cur.Add(Row(q0 + o, q1 + o, z)); }
            Cells(Strip(Part.Landing, 1, cur, dh), Upper.T, true); m.End = cur[^1];
        }
        if (walls is not null) Sides(m, walls.ToList());
        return m;
    }

    /// <summary>Skajet anësore që prekin një mur (deri 6 cm larg faqes), në lartësinë e murit.</summary>
    void Sides(Mesh m, List<Element> walls)
    {
        if (walls.Count == 0) return; var fe = m.Fe; var edges = new Dictionary<(int, int), int>();
        foreach (var (a, b, c, _) in fe.Tris) foreach (var (x, y) in new[] { (a, b), (b, c), (c, a) }) { var k = (Math.Min(x, y), Math.Max(x, y)); edges[k] = edges.GetValueOrDefault(k) + 1; }
        var ends = m.Start.Concat(m.End).ToHashSet(); var hits = new List<(int A, int B, string W, double L)>();
        foreach (var ((x, y), _) in edges.Where(q => q.Value == 1 && !(ends.Contains(q.Key.Item1) && ends.Contains(q.Key.Item2))))
        {
            P2 a = fe.Nodes[x].XY, b = fe.Nodes[y].XY, q = (a + b) / 2; double z = Z0 + (Z1 - Z0) * Math.Clamp(S(q) / Len, 0, 1);
            foreach (var w in walls)
            {
                double zb = Math.Min(w.P1.Z, w.P2.Z); if (z - T < zb - 50 || z > zb + w.H + 50) continue;
                var ax = w.Path is { Count: > 2 } pa ? pa.Select(v => v.XY).ToList() : new List<P2> { w.P1.XY, w.P2.XY };
                if (!Enumerable.Range(1, ax.Count - 1).Any(i => (ax[i] - ax[i - 1]).Len > 1 && Math.Abs((ax[i] - ax[i - 1]).Unit.Dot((b - a).Unit)) > 0.9 && Geo.DistToSeg(q, ax[i - 1], ax[i]) <= w.B / 2 + 60)) continue;
                hits.Add((x, y, w.Mark.Length > 0 ? w.Mark : w.Type, (b - a).Len)); break;
            }
        }
        double all = hits.Sum(h => h.L); if (all < 500) return;
        m.SideLen = all; foreach (var h in hits) { m.Side.Add(h.A); m.Side.Add(h.B); m.SideLines.Add((fe.Nodes[h.A].XY, fe.Nodes[h.B].XY, h.W)); }
    }
}
