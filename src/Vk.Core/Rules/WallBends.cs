using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Koloncina te kthesa e murit (qoshe e hapur, këndi &gt; 100°): një stafë e vetme e mbyllur që thyhet bashkë me murin dhe kap vertikalet
/// e të dy krahëve. Te kthesa ka një vertikale në secilën faqe, të lidhura me stafë C, sepse te këndi i futur stafa e tendosur ikën nga betoni.
/// Qoshet deri në 100° mbeten me dy stafa drejtkëndëshe që kapërthehen.
/// </summary>
public sealed class WallBend
{
    /// <summary>Muri që e mban stafën në listën e vet të hekurave dhe muri tjetër.</summary>
    public WallPlan Own { get; init; } = null!;
    public WallPlan Other { get; init; } = null!;
    public WallZone OwnZone { get; init; } = null!;
    public WallZone OtherZone { get; init; } = null!;
    /// <summary>Vija qendrore e stafës në plan (6 kulme): skaji i këtij krahu, kthesa, skaji i krahut tjetër dhe kthimi.</summary>
    public List<P2> Ring { get; init; } = new();
    /// <summary>Dy vertikalet te kthesa.</summary>
    public (P2 A, P2 B) Pair { get; init; }
    public int Dst { get; init; }
    public List<(double Z0, int N, double S)> Runs { get; init; } = new();
    public int Bars => 2 * (OwnZone.Bars.Count + OtherZone.Bars.Count);
    public bool Owner(WallPlan pl) => ReferenceEquals(pl.S, Own.S);

    /// <summary>Stafat e jashtme të elementit skajor në kat: drejtkëndëshi i vet ose stafa e thyer (te muri që e mban).</summary>
    public static List<RebarSet> Outer(WallPlan pl, WallLevel L, WallZone z)
    {
        var s = pl.S;
        if (z.Bend is not { } b)
            return L.St.Bars.Where(x => x.Part == WallPart.Hoop && x.Curve.Count > 2 && Math.Abs(x.Curve.Min(q => s.Local(q.XY).X) - z.Min) < 2 && Math.Abs(x.Curve.Max(q => s.Local(q.XY).X) - z.Max) < 2).ToList();
        return b.Own.S.Storeys.Where(q => Math.Abs(q.Z0 - L.St.Z0) < 150).SelectMany(q => q.Bars)
                .Where(x => x.Part == WallPart.Hoop && x.Curve.Count > 2 && (x.Curve[0].XY - b.Ring[0]).Len < 5).ToList();
    }
}

public static partial class WallDetailer
{
    /// <summary>Këndi i brendshëm nga i cili stafa bëhet një e vetme.</summary>
    const double BendFrom = 100;

    static bool Kept(WallStack s) => s.Storeys.Any(st => st.Els.Any(e => e.Rebar.Any(x => x.Origin != "auto")));

    /// <summary>Bashkon elementet skajore të dy mureve te çdo kthesë; plani i murit tjetër llogaritet vetë, pa kthesat e tij.</summary>
    static void Bends(VkProject p, Walls.Result res, WallPlan pl, Urim r)
    {
        var s = pl.S; if (!r.WallJointColumns || Kept(s)) return;
        var plans = new Dictionary<WallStack, WallPlan>();
        foreach (int e in new[] { 0, 1 })
            foreach (var L in pl.Levels.OrderBy(x => x.K))
            {
                var en = e == 0 ? L.E0 : L.E1;
                if (en.Kind is not (EndKind.CornerOwn or EndKind.CornerOther) || en.Other is not { } o || ReferenceEquals(o, s)) continue;
                double ue = e == 0 ? L.St.U0 : L.St.U1;
                if ((s.Dir(ue) * en.In).Dot(en.OtherDir) > Math.Cos(BendFrom * Math.PI / 180) || Kept(o)) continue;
                if (!plans.TryGetValue(o, out var op)) plans[o] = op = Core(p, res, o, r);
                var M = op.Levels.FirstOrDefault(x => Math.Abs(x.St.Z0 - L.St.Z0) < 150 && Math.Abs(x.St.Z1 - L.St.Z1) < 150); if (M is null) continue;
                var twin = en.Kind == EndKind.CornerOwn ? EndKind.CornerOther : EndKind.CornerOwn;
                int f = M.E0.Kind == twin && ReferenceEquals(M.E0.Other, s) ? 0 : M.E1.Kind == twin && ReferenceEquals(M.E1.Other, s) ? 1 : -1; if (f < 0) continue;
                if (Single(L, en) is not { } za || Single(M, f == 0 ? M.E0 : M.E1) is not { } zb) continue;
                if (en.Kind == EndKind.CornerOwn) Bend(pl, L, za, e, op, M, zb, f, r); else Bend(op, M, zb, f, pl, L, za, e, r);
            }
    }

    /// <summary>Elementi skajor i këtij skaji, kur nuk e zë tërë shtyllën deri te një mur tjetër.</summary>
    static WallZone? Single(WallLevel L, WallEnd en)
    {
        var z = L.Zones.FirstOrDefault(x => ReferenceEquals(x.End, en)); if (z is null || z.Bars.Count < 2 || z.Bend is not null) return null;
        var q = L.Piers.FirstOrDefault(x => ReferenceEquals(x.EA, en) || ReferenceEquals(x.EB, en)); var far = ReferenceEquals(q.EA, en) ? q.EB : q.EA;
        return z.Lc >= q.B - q.A - 1 && (far.Meets || far.Kind == EndKind.Jamb) ? null : z;
    }

    static P2 Cross(P2 a, P2 da, P2 b, P2 db) => a + da * ((b - a).Cross(db) / da.Cross(db));

    static void Bend(WallPlan pa, WallLevel La, WallZone za, int ea, WallPlan pb, WallLevel Lb, WallZone zb, int eb, Urim r)
    {
        WallStack a = pa.S, b = pb.S; WallStorey sa = La.St, sb = Lb.St; int dst = Math.Max(pa.DstOf(La), pb.DstOf(Lb));
        double ua = ea == 0 ? sa.U0 : sa.U1, ub = eb == 0 ? sb.U0 : sb.U1;
        P2 da = a.Dir(ua) * (ea == 0 ? 1 : -1), db = b.Dir(ub) * (eb == 0 ? 1 : -1);      // nga kthesa brenda secilit krah
        // ana: +1 majtas kur ecet nga krahu i parë te i dyti
        int Fa(int side) => Math.Sign(a.Dir(ua).Perp.Dot((da * -1).Perp * side)); int Fb(int side) => Math.Sign(b.Dir(ub).Perp.Dot(db.Perp * side));
        P2 Knee(int side, Func<WallPlan, WallStorey, int, double> v) => Cross(a.At(ua, v(pa, sa, Fa(side))), da, b.At(ub, v(pb, sb, Fb(side))), db);
        double Hoop(WallPlan q, WallStorey st, int f) => q.VHoop(st, f, dst); double Vert(WallPlan q, WallStorey st, int f) => q.VVert(st, f, true);
        P2 k1 = Knee(+1, Hoop), k2 = Knee(-1, Hoop), v1 = Knee(+1, Vert), v2 = Knee(-1, Vert);
        // kryqëzimi larg mureve (trashësi ose zhvendosje shumë të ndryshme): mbeten dy stafat e zakonshme
        var node = Cross(a.At(ua, sa.Off), da, b.At(ub, sb.Off), db); double lim = 2 * Math.Max(sa.T, sb.T);
        if (new[] { k1, k2, v1, v2 }.Any(q => (q - node).Len > lim) || (node - a.At(ua, sa.Off)).Len > lim) return;
        double na = a.Local(node).X, nb = b.Local(node).X, shift = Math.Max(Math.Abs((v1 - node).Dot(da)), Math.Abs((v2 - node).Dot(da)));
        double step = Math.Max(80, Math.Min(Math.Min(pa.EndStep(La.K, r), pb.EndStep(Lb.K, r)), Eurocode.MaxRestrainedDistance(r.Class) - shift));
        var la = za.ByHand ? Rows(za, na) : Spread(pa, La, za, ea, na, step); var lb = zb.ByHand ? Rows(zb, nb) : Spread(pb, Lb, zb, eb, nb, step); if (la is null || lb is null) return;
        za.Bars.Clear(); za.Bars.AddRange(la); zb.Bars.Clear(); zb.Bars.AddRange(lb.Where(u => Math.Abs(u - nb) > 1));
        za.Knee = (na, a.Local(Fa(+1) > 0 ? v1 : v2).X, a.Local(Fa(+1) > 0 ? v2 : v1).X);
        double fa = za.End.In > 0 ? za.Max : za.Min, fb = zb.End.In > 0 ? zb.Max : zb.Min;
        var ring = new List<P2> { a.At(fa, Hoop(pa, sa, Fa(1))), k1, b.At(fb, Hoop(pb, sb, Fb(1))), b.At(fb, Hoop(pb, sb, Fb(-1))), k2, a.At(fa, Hoop(pa, sa, Fa(-1))) };
        List<(double, int, double)> ra = HoopRuns(pa, sa, r).ToList(), rb = HoopRuns(pb, sb, r).ToList();
        za.Bend = zb.Bend = new WallBend
        {
            Own = pa, Other = pb, OwnZone = za, OtherZone = zb, Ring = ring, Pair = (v1, v2), Dst = dst, Runs = La.Hand is { Runs: true } ? ra : Lb.Hand is { Runs: true } || rb.Sum(x => x.Item2) > ra.Sum(x => x.Item2) ? rb : ra,
        };
        za.Turn = na; zb.Turn = nb;
        foreach (var (L, z) in new[] { (La, za), (Lb, zb) })
        {
            if (z.AutoTies) { z.Ties = null; z.AutoTies = false; }
            z.Bars.Sort(); L.Us.RemoveAll(x => ReferenceEquals(x.Zone, z)); L.Us.AddRange(z.Bars.Select(u => (u, (WallZone?)z))); L.Us.Sort((x, y) => x.U.CompareTo(y.U));
        }
    }

    /// <summary>Rreshtat që dha inxhinieri, pas atij të kthesës (u0).</summary>
    static List<double> Rows(WallZone z, double u0) => z.Bars.Where(u => (u - u0) * z.End.In > 45).OrderBy(u => (u - u0) * z.End.In).Prepend(u0).ToList();

    /// <summary>Vertikalet e krahut nga kthesa (u0) deri te shufra e fundit, me hap të barabartë; mbi një kat me kthesë mbeten vijat e tij.</summary>
    static List<double>? Spread(WallPlan pl, WallLevel L, WallZone z, int end, double u0, double step)
    {
        int d = z.End.In; double want = (z.Bars.Max(u => u * d) - u0 * d); if (want < 60) return null;
        if (L.K > 0 && pl.Levels.FirstOrDefault(x => x.K == L.K - 1) is { } lo && lo.Zones.FirstOrDefault(x => x.Bend is not null && ReferenceEquals(x.End, end == 0 ? lo.E0 : lo.E1)) is { } low)
        {
            var bars = low.Bars.Where(u => Math.Abs(u - u0) > 1).OrderBy(u => u * d).ToList(); int m = bars.FindIndex(u => (u - u0) * d >= want - 20);
            if (m >= 0) return bars.Take(m + 1).Prepend(u0).ToList();
        }
        // koloncina e bashkuar me një T aty pranë i mban shufrat e saj
        var at = z.Bars.OrderBy(u => u * d).ToList(); var gaps = at.Zip(at.Skip(1), (x, y) => Math.Abs(y - x)).ToList(); var res = new List<double> { u0 };
        if (gaps.Max() - gaps.Min() < 2) at = new() { u0 + d * want }; else at.RemoveAll(u => (u - u0) * d < 0.6 * step);
        foreach (var u in at)
        {
            double x = res[^1]; int n = Math.Max(1, (int)Math.Ceiling(Math.Abs(u - x) / step - 1e-9));
            for (int i = 1; i <= n; i++) res.Add(x + (u - x) * i / n);
        }
        return res;
    }
}
