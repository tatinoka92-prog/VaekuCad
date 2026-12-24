using Vk.Core.Drawing;

namespace Vk.Core.Rules;

/// <summary>
/// Një brinjë e panelit nga faqja në faqe: skajet, mbështetja te secili dhe, te skaji i lirë, gjatësia e konsolës. Te travetat e
/// kryqëzuara konsola mbaron aty ku e mbajnë brinjët pingul (ato që mbështeten në të dy skajet).
/// </summary>
sealed class RibLine
{
    public P2 A { get; init; }
    public P2 B { get; init; }
    public double Ln => (B - A).Len;
    public JoistEnd[] Ends { get; } = new JoistEnd[2];
    public double[] T { get; } = new double[2];
    public double[] Hs { get; } = new double[2];
    /// <summary>Konsola nga skaji i lirë k (mm); 0 = skaji mbështetet, ∞ = asgjë nuk e mban.</summary>
    public double[] Tip { get; } = new double[2];
    public bool Held => Ends[0] != JoistEnd.Free && Ends[1] != JoistEnd.Free;
    public bool Loose => Ends[0] == JoistEnd.Free && Ends[1] == JoistEnd.Free;
}

public static partial class JoistDesign
{
    /// <summary>Brinjët e një paneli të çfarëdoshëm përgjatë <paramref name="w"/>, një çdo hap travetash.</summary>
    static List<RibLine> Lines(PlanSheet.Floor fl, List<IReadOnlyList<P2>> obs, PlanSheet.Panel pn, P2 w, double step, double rib)
    {
        var n = w.Perp; var all = new List<RibLine>(); var wide = new List<RibLine>();
        // brinjët bien mes blloqeve, si në plan
        foreach (var (a, b) in PlanSheet.Chords(pn, w, step, pn.Grid(n, step - rib) + step / 2))
        {
            var mid = (a + b) / 2;
            var (fa, fb) = PlanSheet.ClearAlong(mid, w, fl, obs) is { } e ? (e.B - e.A).Dot(w) >= 0 ? (e.A, e.B) : (e.B, e.A) : (a, b);
            // rripi i ngushtë që del nga paneli (buza pranë murit) nuk e zgjat brinjën
            if ((a - fa).Dot(w) > 400) fa = a; if ((fb - b).Dot(w) > 400) fb = b;
            fa = ToSupport(obs, fa, w * -1); fb = ToSupport(obs, fb, w);
            var l = new RibLine { A = fa, B = fb };
            for (int k = 0; k < 2; k++) { var pr = Probe(fl, obs, k == 0 ? fa : fb, k == 0 ? w * -1 : w); l.Ends[k] = pr.K; l.T[k] = pr.T; l.Hs[k] = pr.Hs; }
            all.Add(l);
            // rripi më i ngushtë se hapi i travetave (p.sh. buza e soletës jashtë traut të skajit) derdhet i plotë, pa brinjë
            double len = (b - a).Len; int m = Math.Max(3, (int)(len / 500)), thin = 0;
            for (int i = 0; i < m; i++) if (pn.Area.Width(a + w * ((i + 0.5) / m * len), n, step) < 0.9 * step) thin++;
            if (2 * thin <= m) wide.Add(l);
        }
        return wide.Count > 0 ? wide : all;
    }

    /// <summary>Brinja që kalon te <paramref name="q"/> (brenda gjysmë hapi).</summary>
    static RibLine? LineAt(List<RibLine> ls, P2 w, P2 q, double step)
    {
        RibLine? best = null; double d0 = step / 2 + 60;
        foreach (var l in ls)
        {
            // w mund të jetë edhe i kundërt me drejtimin e brinjëve (pinguli i drejtimit të dytë)
            double x = q.Dot(w), a = l.A.Dot(w), b = l.B.Dot(w), d = Math.Abs((q - l.A).Dot(w.Perp));
            if (d < d0 && x > Math.Min(a, b) - 100 && x < Math.Max(a, b) + 100) { best = l; d0 = d; }
        }
        return best;
    }

    /// <summary>Gjatësitë e konsolave: nga skaji i lirë deri te mbështetja, ose deri te brinja e parë pingul që mbështetet vetë.</summary>
    static void Tips(List<RibLine> ls, P2 w, List<RibLine>? other, double step)
    {
        foreach (var l in ls)
            for (int k = 0; k < 2; k++)
            {
                if (l.Ends[k] != JoistEnd.Free) continue;
                l.Tip[k] = l.Loose ? double.PositiveInfinity : l.Ln;
                if (other is null) continue;
                var (o, dir) = k == 0 ? (l.A, w) : (l.B, w * -1);
                for (double t = 50; t < l.Ln; t += 100)
                    if (LineAt(other, w.Perp, o + dir * t, step) is { Held: true }) { l.Tip[k] = t - 50; break; }
            }
    }

    /// <summary>
    /// Ballkoni me traveta të kryqëzuara (asnjë brinjë nuk mbështetet në të dy skajet): çdo pikë mbahet nga brinja me mbështetjen më të afërt,
    /// kështu konsola e një brinje shkon vetëm deri ku nuk e mban më parë ajo pingul (ballkoni në L, rripi pranë murit).
    /// </summary>
    static RibLine Carried(RibLine l, P2 w, List<RibLine> other, double step)
    {
        if (l.Held || l.Loose) return l;
        int k = l.Ends[0] == JoistEnd.Free ? 1 : 0; var o = k == 0 ? l.A : l.B; var dir = k == 0 ? w : w * -1; double eff = 0;
        for (double t = 50; t < l.Ln; t += 100)
        {
            var q = o + dir * t;
            if (LineAt(other, w.Perp, q, step) is { Loose: false } x && (x.Held || (q - (x.Ends[0] == JoistEnd.Free ? x.B : x.A)).Len < t)) continue;
            eff = t + 50;
        }
        if (eff >= l.Ln - 100) return l;
        eff = Math.Max(eff, 300); var tip = o + dir * eff;
        var r = new RibLine { A = k == 0 ? l.A : tip, B = k == 0 ? tip : l.B };
        r.Ends[k] = l.Ends[k]; r.Ends[1 - k] = JoistEnd.Free; r.T[k] = l.T[k]; r.Hs[k] = l.Hs[k]; r.Tip[1 - k] = eff;
        return r;
    }

    static double SpanK(int cont) => cont == 0 ? 8 : cont == 1 ? 11 : 16;

    /// <summary>
    /// Brinja që përfaqëson panelin: nga ato që mbështeten në të dy skajet, më e ngarkuara (l²/8, /11 ose /16) ndër mënyrat e mbështetjes që
    /// zënë të paktën 20 % të panelit. Kur pothuaj asnjë nuk mbështetet në të dy skajet: më e gjata e grupit më të madh (ballkoni).
    /// </summary>
    static RibLine Rep(List<RibLine> ls, bool cross, P2 w = default, List<RibLine>? other = null, double step = 0)
    {
        // ballkoni: secila brinjë me konsolën që mban vërtet
        if (other is not null && !ls.Concat(other).Any(l => l.Held)) ls = ls.Select(l => Carried(l, w, other, step)).ToList();
        // brinja pa asnjë mbështetje nuk përfaqëson dot panelin kur të tjerat e kanë (cepi i saj kontrollohet te Zones)
        if (ls.Any(l => !l.Loose)) ls = ls.Where(l => !l.Loose).ToList();
        double total = ls.Sum(l => l.Ln), held = ls.Where(l => l.Held).Sum(l => l.Ln);
        var pool = held >= (cross ? 0.2 : 0.05) * total && held > 0 ? ls.Where(l => l.Held).ToList()
            : ls.GroupBy(l => (l.Ends[0] == JoistEnd.Free, l.Ends[1] == JoistEnd.Free)).MaxBy(g => g.Sum(l => l.Ln))!.ToList();
        double sum = pool.Sum(l => l.Ln);
        var kinds = pool.GroupBy(l => (l.Ends[0], l.Ends[1])).Where(g => g.Sum(l => l.Ln) >= 0.2 * sum).SelectMany(g => g).ToList();
        if (kinds.Count > 0) pool = kinds;
        return pool.OrderByDescending(l => Math.Round(l.Ln * l.Ln / (l.Held ? SpanK(l.Ends.Count(e => e == JoistEnd.Cont)) : 2) / 1000)).ThenByDescending(l => l.Ln).First();
    }

    /// <summary>
    /// Pjesët e panelit ku asnjë brinjë nuk mbështetet në të dy skajet (cepi i lirë pranë kafazit, buza përtej traut): konsola në drejtimin më të
    /// shkurtër, me shufrat e veta sipër. <c>null</c> te lista = zonë që nuk mbahet në asnjë drejtim.
    /// </summary>
    static List<JoistDir?> Zones(PlanSheet.Panel pn, List<(P2 W, List<RibLine> L)> dirs, bool cross, double h, double step)
    {
        var res = new List<JoistDir?>(); var a = pn.Area; double g = a.G;
        if (!dirs.Any(d => d.L.Any(l => l.Held)))
        {
            // ballkoni: e gjithë pjesa është konsol dhe e mban brinja përfaqësuese, përveç cepit ku asnjë brinjë nuk arrin te një mbështetje
            if (a.Cells.Count(q => dirs.All(d => LineAt(d.L, d.W, q, step) is null or { Loose: true })) * g * g >= 1e6) res.Add(null);
            return res;
        }
        var cells = new Dictionary<(int, int), (RibLine? L, int K)[]>();
        foreach (var q in a.Cells)
        {
            var hit = new (RibLine? L, int K)[dirs.Count]; bool open = true;
            for (int i = 0; i < dirs.Count && open; i++)
            {
                var (w, ls) = dirs[i];
                if (LineAt(ls, w, q, step) is not { Held: false } l) { open = false; break; }
                double x0 = (q - l.A).Dot(w), x1 = l.Ln - x0;
                if (l.Ends[0] == JoistEnd.Free && x0 <= l.Tip[0] + g / 2) hit[i] = (l, 0);
                if (l.Ends[1] == JoistEnd.Free && x1 <= l.Tip[1] + g / 2 && (hit[i].L is null || l.Tip[1] < l.Tip[0])) hit[i] = (l, 1);
            }
            if (open && hit.Any(x => x.L is not null)) cells[((int)Math.Floor((q.X - a.Origin.X) / g), (int)Math.Floor((q.Y - a.Origin.Y) / g))] = hit;
        }
        var seen = new HashSet<(int, int)>();
        foreach (var c0 in cells.Keys.OrderBy(c => c.Item1).ThenBy(c => c.Item2))
        {
            if (!seen.Add(c0)) continue;
            var comp = new List<(RibLine? L, int K)[]>(); var st = new Stack<(int, int)>(); st.Push(c0);
            while (st.Count > 0)
            {
                var (i, j) = st.Pop(); comp.Add(cells[(i, j)]);
                foreach (var nb in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) }) if (cells.ContainsKey(nb) && seen.Add(nb)) st.Push(nb);
            }
            // drejtimi që mban (pothuaj) të gjithë pjesën me konsolën më të shkurtër; çfarë mbetet jashtë tij mbahet nga tjetri
            static double Tip((RibLine? L, int K) x) => x.L is { } l ? l.Tip[x.K] : double.PositiveInfinity;
            while (comp.Count * g * g >= 1e6)
            {
                var held = Enumerable.Range(0, dirs.Count).Select(d => comp.Where(x => !double.IsInfinity(Tip(x[d]))).ToList()).ToList();
                int most = held.Max(x => x.Count); if (most == 0) { res.Add(null); break; }
                int di = Enumerable.Range(0, dirs.Count).Where(d => held[d].Count >= 0.8 * most).MinBy(d => held[d].Max(x => Tip(x[d])));
                comp = comp.Except(held[di]).ToList();
                if (held[di].Max(x => Tip(x[di])) < 300) continue;
                // te cepi mund të ketë konsolë nga të dy anët e së njëjtës brinjë: secila më vete
                foreach (var side in held[di].GroupBy(x => x[di].K))
                {
                    var (l, k) = side.Select(x => x[di]).MaxBy(x => x.L!.Tip[x.K]);
                    int ribs = side.Select(x => x[di].L).Distinct().Count(); double lc = l!.Tip[k];
                    if (lc < 300) continue;
                    var w = dirs[di].W; bool support = lc >= l.Ln - 1;
                    var tip = k == 0 ? l.A : l.B; var root = tip + w * (k == 0 ? lc : -lc);
                    var z = new JoistDir { W = w, Ln = lc, Across = ribs * step, First = di == 0 ? cross || Math.Abs(w.X) >= Math.Abs(w.Y) : false, Second = cross && di == 1, Zone = true };
                    z.Face[k] = tip; z.Face[1 - k] = root; z.Ends[k] = JoistEnd.Free;
                    z.Ends[1 - k] = support ? l.Ends[1 - k] : JoistEnd.Cont; z.T[1 - k] = support ? l.T[1 - k] : 0; z.Hs[1 - k] = support ? l.Hs[1 - k] : 0;
                    z.Ribs = ribs; z.L = lc + (support ? Math.Min(h, z.T[1 - k]) : h) / 2;
                    foreach (var x in side.Select(q => q[di].L!).Distinct()) { var t = k == 0 ? x.A : x.B; z.ZoneRibs.Add((t, t + w * (k == 0 ? x.Tip[k] : -x.Tip[k]))); }
                    res.Add(z);
                }
            }
        }
        return res;
    }

    /// <summary>Shufrat sipër të konsolës së një cepi: këmbë poshtë te maja, pastaj brenda panelit sa vetë konsola (të paktën lbd), ose këmbë në traun e skajit.</summary>
    static List<P2> ZoneBar(Urim r, JoistPanel pn, JoistDir z, double c)
    {
        int k = 1 - z.Tip; var (_, d) = z.Top[k]; double h = pn.H, leg = h - 2 * c - 10, zt = h - c - z.StDia - d / 2.0 - (z.Second ? pn.Dirs[0].Top.Max(t => t.D) : 0);
        double sg = k == 0 ? -1 : 1, x0 = k == 0 ? 0 : z.Ln, tip = k == 0 ? z.Ln - 30 : 30;
        var path = new List<P2>();
        if (z.Ends[k] == JoistEnd.Edge) { double u = x0 + sg * Math.Max(0, z.T[k] - 30); path.Add(new P2(u, zt - leg)); path.Add(new P2(u, zt)); }
        else path.Add(new P2(x0 + sg * (z.T[k] + Math.Max(z.Ln, Lbd(r, d))), zt));
        path.Add(new P2(tip, zt)); path.Add(new P2(tip, zt - leg));
        return path;
    }
}
