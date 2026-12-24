namespace Vk.Core.Analysis;

/// <summary>
/// Takimi i dy mureve të drejta në plan, për çdo kënd: skaji i murit pritet nga vija e faqes së murit tjetër, që qoshja të dalë e
/// plotë dhe pa pjesë që dalin jashtë (te këndi i ngushtë maja del deri ku takohen faqet e jashtme, si në Revit).
/// </summary>
public static class WallCorners
{
    /// <summary>Maja më e gjatë e lejuar, në trashësi muri (muret pothuajse paralele nuk zgjaten pa fund).</summary>
    const double MaxTip = 8;

    /// <summary>
    /// Dy cepat e skajit të murit (faqja majtas dhe djathtas drejtimit <paramref name="ds"/>, i cili shkon nga qoshja brenda murit).
    /// a, b: nga një pikë në boshtin e secilit mur; dO: drejtimi i murit tjetër nga qoshja (te T-ja cilado anë).
    /// far: të dy cepat te faqja e largët e murit tjetër (për bashkimin në vizatim); përndryshe te T-ja faqja e afërt, te L-ja prerja
    /// gjysmë për gjysmë (vëllimi numërohet një herë).
    /// </summary>
    public static (P2 Left, P2 Right)? Cut(P2 a, P2 ds, double t, P2 b, P2 dO, double t2, bool tee, bool far)
    {
        double sin = ds.Cross(dO); if (Math.Abs(sin) < 0.1) return null;
        var m = dO.Perp; if (m.Dot(ds) > 0) m = m * -1;   // nga trupi i murit tonë jashtë
        int inner = ds.Perp.Dot(dO) > 0 ? 1 : -1;
        P2 Pt(int side)
        {
            bool f = far || !tee && side != inner;
            P2 q = a + ds.Perp * (side * t / 2), w = b + m * ((f ? 1 : -1) * t2 / 2);
            return q + ds * ((w - q).Cross(dO) / sin);
        }
        P2 l = Pt(1), r = Pt(-1), x = a + ds * ((b - a).Cross(dO) / sin);
        double lim = MaxTip * Math.Max(t, t2);
        return (l - x).Len > lim || (r - x).Len > lim ? null : (l, r);
    }

    /// <summary>
    /// Konturi i një pjese të murit në plan (u nga a te b): skajet e lidhura me një mur tjetër (L, T) shkojnë deri te faqja e largët e
    /// tij. Përdoret nga planet dhe prerjet, ku konturet e mureve bashkohen.
    /// </summary>
    public static List<P2> Outline(WallStack s, WallStorey st, double a, double b, bool end0, bool end1)
    {
        var q = s.Outline(st, a, b);   // a− … b−, b+ … a+ (te harku me pikat e tij ndërmjet)
        var axis = s.Axis; bool cut0 = false, cut1 = false;
        foreach (int e in new[] { 0, 1 })
        {
            if (!(e == 0 ? end0 : end1) || st.Ends[e] is not { } j) continue;
            var o = j.Other; var ost = o.Storeys.FirstOrDefault(x => Math.Abs(x.Z0 - st.Z0) < 100) ?? o.Storeys.MaxBy(x => Math.Min(x.Z1, st.Z1) - Math.Max(x.Z0, st.Z0))!;
            // te harku drejtimi është tangjentja në skaj
            double ue = e == 0 ? st.U0 : st.U1, uo = o.Local(s.At(ue, st.Off)).X, un = Math.Clamp(uo, ost.U0, ost.U1);
            var ds = s.Dir(ue) * (e == 0 ? 1 : -1); var dO = o.Dir(un) * (Math.Abs(uo - ost.U0) <= Math.Abs(ost.U1 - uo) ? 1 : -1);
            if (Cut(s.At(axis is null ? a : ue, st.Off), ds, st.T, o.At(un, ost.Off), dO, ost.T, j.Kind == "T", true) is not { } c) continue;
            // majtas drejtimit brenda murit: te skaji 0 faqja +N, te skaji 1 faqja −N
            int n = q.Count;
            if (e == 0) { q[n - 1] = c.Left; q[0] = c.Right; cut0 = true; } else { q[n / 2 - 1] = c.Left; q[n / 2] = c.Right; cut1 = true; }
        }
        // harku që vazhdon drejt me murin tjetër: 1 cm brenda tij, që të mos mbetet vijë ndarëse
        if (axis is not null && (end0 && !cut0 || end1 && !cut1))
        {
            var w = s.Outline(st, end0 && !cut0 ? a - 10 : a, end1 && !cut1 ? b + 10 : b); int n = q.Count;
            if (w.Count == n) { if (!cut0) { q[0] = w[0]; q[n - 1] = w[n - 1]; } if (!cut1) { q[n / 2 - 1] = w[n / 2 - 1]; q[n / 2] = w[n / 2]; } }
        }
        return q;
    }

    /// <summary>
    /// Cepat e skajeve të çdo muri të drejtë të modelit që takohet me një mur tjetër të po asaj lartësie; çelësi (id, 0 = P1 ose 1 = P2),
    /// cepat majtas dhe djathtas drejtimit P1 → P2.
    /// </summary>
    public static Dictionary<(string Id, int End), (P2 Left, P2 Right)> Of(IEnumerable<Element> elements)
    {
        var res = new Dictionary<(string, int), (P2, P2)>();
        var walls = elements.Where(e => e.Cat == Cat.Wall && (e.P2 - e.P1).XY.Len > 50 && CurveAxis.Of(e) is null).ToList();
        foreach (var g in walls.GroupBy(e => Math.Round(Math.Min(e.P1.Z, e.P2.Z) / 100)))
        {
            var ws = g.ToList();
            foreach (var s in ws)
            {
                double t = T(s); P2 a = s.P1.XY, b = s.P2.XY, u = (b - a).Unit;
                foreach (int end in new[] { 0, 1 })
                {
                    P2 e = end == 0 ? a : b, ds = end == 0 ? u : u * -1;
                    var hits = new List<(Element O, bool Tee, P2 D)>();
                    foreach (var o in ws)
                    {
                        if (ReferenceEquals(o, s) || Math.Abs(o.H - s.H) > 100) continue;
                        double t2 = T(o); P2 oa = o.P1.XY, ob = o.P2.XY, ou = (ob - oa).Unit;
                        if (Math.Abs(u.Cross(ou)) < 0.1) { if ((oa - e).Len < 30 && ou.Dot(ds) < 0 || (ob - e).Len < 30 && ou.Dot(ds) > 0) hits.Add((o, true, new P2(0, 0))); continue; }
                        if (Columns.DistToSeg(e, oa, ob) > t2 / 2 + 30) continue;
                        double tol = t / 2 + t2 / 2 + 30, d0 = (oa - e).Len, d1 = (ob - e).Len;
                        hits.Add(Math.Min(d0, d1) <= tol ? (o, false, d0 <= d1 ? ou : ou * -1) : (o, true, ou));
                    }
                    // vetëm takimi i dy mureve; muri që vazhdon drejt ose nyja me shumë mure mbetet te boshti
                    if (hits.Count != 1 || hits[0].D.Len < 0.5) continue;
                    var (w, tee, dO) = hits[0];
                    if (Cut(e, ds, t, w.P1.XY, dO, T(w), tee, false) is not { } c) continue;
                    res[(s.Id, end)] = end == 0 ? (c.Left, c.Right) : (c.Right, c.Left);
                }
            }
        }
        return res;
        static double T(Element e) => e.B > 0 ? e.B : 250;
    }
}
