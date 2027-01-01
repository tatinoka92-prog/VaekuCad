using Vk.Core.Rules;
using Vk.Core.Sources;

namespace Vk.Core.Analysis;

/// <summary>
/// Çfarë kërkon analiza nga një tra, për çdo skaj shufre të MIDAS-it (dy vlera për shufër, si <see cref="MemberForces.S"/>): mbështjellësja e
/// momentit dhe prerjes në kombinimet e gjendjes së fundit, prerja e ngarkesave te kombinimi sizmik dhe hekuri që del prej tyre.
/// </summary>
public sealed class BeamDemand
{
    public double[] S { get; init; } = Array.Empty<double>();
    /// <summary>Momenti më i madh dhe më i vogël (kNm, pozitiv kur tërhiqet poshtë).</summary>
    public double[] MMax { get; init; } = Array.Empty<double>();
    public double[] MMin { get; init; } = Array.Empty<double>();
    /// <summary>Momenti nga G + ψ2·Q (kNm, pozitiv kur tërhiqet poshtë), për uljen; bosh kur asnjë kombinim nuk e jep.</summary>
    public double[] Mq { get; init; } = Array.Empty<double>();
    /// <summary>Momenti nga pesha vetjake e strukturës (kNm, e njëjta shenjë): ajo që trau mban kur ndërtohen muret ndarëse; bosh kur nuk dihet.</summary>
    public double[] Own { get; init; } = Array.Empty<double>();
    /// <summary>|VEd| (kN) dhe |V| nga G + ψ2·Q te kombinimi sizmik.</summary>
    public double[] V { get; init; } = Array.Empty<double>();
    public double[] Vg { get; init; } = Array.Empty<double>();
    /// <summary>|TEd| (kNm).</summary>
    public double[] T { get; init; } = Array.Empty<double>();
    public double[] AsTop { get; init; } = Array.Empty<double>();
    public double[] AsBot { get; init; } = Array.Empty<double>();
    /// <summary>Ka kombinim sizmik: prerja nga kapaciteti llogaritet.</summary>
    public bool Quake { get; init; }
    /// <summary>Asw/s (mm²/m) për 1 kN prerje.</summary>
    public double PerKn { get; init; }
    /// <summary>Pjesa e dritës me stafa të dendura te çdo skaj (<see cref="Urim.BeamDenseFraction"/>): kufiri mes prerjes së skajeve dhe të mesit.</summary>
    public double Dense { get; init; } = 0.25;
    /// <summary>Momenti i vlerësuar i skajit i ulur, se shufrat nuk e ankorojnë dot (<see cref="BeamGravity.Ease"/>): nga–deri përgjatë linjës dhe sa pjesë mbeti.</summary>
    public IReadOnlyList<(double S0, double S1, double K)> Eased { get; private init; } = Array.Empty<(double, double, double)>();

    /// <summary>E njëjta kërkesë me momentet e lehtësuara dhe me momentin Mq për plasaritjen.</summary>
    internal BeamDemand With(IReadOnlyList<(double, double, double)> eased, double[] mq) =>
        new() { S = S, MMax = MMax, MMin = MMin, Mq = mq, Own = Own, V = V, Vg = Vg, T = T, AsTop = AsTop, AsBot = AsBot, Quake = Quake, PerKn = PerKn, Dense = Dense, Eased = eased };

    /// <summary>Vlera më e madhe e një madhësie ndërmjet dy vendeve, me interpolim te kufijtë.</summary>
    public static double Peak(double[] s, double[] v, double a, double b)
    {
        double best = 0; if (a > b) (a, b) = (b, a);
        for (int i = 0; i + 1 < s.Length; i += 2)
        {
            double x0 = s[i], x1 = s[i + 1], v0 = v[i], v1 = v[i + 1]; if (x0 > x1) (x0, x1, v0, v1) = (x1, x0, v1, v0); if (x1 < a - 1 || x0 > b + 1) continue;
            double At(double x) => x1 - x0 < 1 ? Math.Max(v0, v1) : v0 + (v1 - v0) * Math.Clamp((x - x0) / (x1 - x0), 0, 1); best = Math.Max(best, Math.Max(At(Math.Max(a, x0)), At(Math.Min(b, x1))));
        }
        return best;
    }
}

/// <summary>Forcat e një hapësire trau (kN, kNm): prerja te I, M, J, ajo e ngarkesave te kombinimi sizmik në faqe, momentet dhe përdredhja.</summary>
public sealed record SpanForce(double VI, double VM, double VJ, double GI, double GM, double GJ, double MTop, double MBot, double T, bool Quake)
{
    public double V => Math.Max(VI, Math.Max(VM, VJ));
}

/// <summary>Zhvendosja e një kati nga tërmeti: dr·ν/h kundrejt kufirit (EC8 4.4.3.2).</summary>
public sealed record StoreyDrift(string Level, double Z, double H, double Dr, double Ratio, double Limit, string Column) { public bool Ok => Ratio <= Limit + 1e-9; /* drejtimi më i keq: 0 = X, 1 = Y */ public int Dir { get; init; } }

/// <summary>
/// Efekti i rendit të dytë i një kati (EC8 4.4.2.2): θ = Ptot·dr/(Vtot·h). P = pesha sizmike mbi kat, V = prerja e katit (kN), Dr = q·de mesatare e kolonave (mm).
/// </summary>
public sealed record StoreyTheta(string Level, double Z, double H, double P, double VX, double VY, double DrX, double DrY)
{
    /// <summary>Deri këtu efekti nuk merret; deri te i dyti mjafton 1/(1 − θ); i treti nuk lejohet.</summary>
    public const double Free = 0.1, Simple = 0.2, Never = 0.3;
    double Of(double dr, double v) => v > 0 && H > 0 ? P * Math.Max(0, dr) / (v * H) : 0;
    public double X => Of(DrX, VX);
    public double Y => Of(DrY, VY);
    public double Worst => Math.Max(X, Y);
    /// <summary>Sa rriten forcat e tërmetit te ky kat.</summary>
    public static double Factor(double theta) => theta <= Free ? 1 : Math.Round(1 / (1 - Math.Min(theta, Never)), 3);
}

/// <summary>
/// Kalon forcat e MIDAS-it te elementet e projektit: kolonat marrin forcat e skajeve për çdo kombinim, trarët As sipër e poshtë dhe prerjen.
/// Llogaritet nga e para sa herë që ndryshon seksioni, betoni ose rregullat; forcat mbeten ato të analizës së fundit.
/// </summary>
public static class ForceDesign
{
    public const string SourceTag = "MIDAS (forcat e analizës)";

    /// <summary>Vendos kërkesat te elementet që kanë forca. Kthen sa kolona dhe sa trarë.</summary>
    public static (int Columns, int Beams) Apply(VkProject p, Urim r)
    {
        if (p.Results is not { } f || f.Members.Count == 0) return (0, 0); r = r.For(p.Info); var mix = f.Mixes; if (mix.Count == 0) return (0, 0); int nc = 0, nb = 0; double sign = Sagging(f); var up = new Second(p, f); var quasi = f.Mixed("SGJP").LastOrDefault();
        foreach (var e in p.Elements)
        {
            if (!f.Members.TryGetValue(e.Id, out var m)) continue;
            if (e.Cat == Cat.Column) { Column(e, f, m, up); nc++; }
            else if (e.Cat == Cat.Beam && e.Role.Length == 0 && Beam(e, m, up.Mix(e), sign, p.Info.CoverBeam, r, quasi, f.Cases.IndexOf("G1")) is { } d)
            {
                double l = d.S.DefaultIfEmpty(0).Max(), a = d.S.DefaultIfEmpty(0).Min(), q1 = a + (l - a) / 4, q3 = l - (l - a) / 4; double[] Imj(double[] v) => new[] { BeamDemand.Peak(d.S, v, a, q1), BeamDemand.Peak(d.S, v, q1, q3), BeamDemand.Peak(d.S, v, q3, l) }.Select(x => Math.Round(x)).ToArray();
                e.Req = new Requirement { AsTop = Imj(d.AsTop), AsBot = Imj(d.AsBot), AsShear = Math.Round(Asw(d.V.DefaultIfEmpty(0).Max(), e.H, p.Info.CoverBeam, r)), Source = SourceTag, Beam = d }; nb++;
            }
        }
        return (nc, nb);
    }

    // ================================================================= kolonat

    static void Column(Element e, MidasForces f, MemberForces m, Second up)
    {
        var list = f.ColumnRows.GetOrAdd(up.Key(e), _ => Rows(m, up.Mix(e))); if (!ReferenceEquals(e.Req?.Forces, list)) e.Req = Needs(e, f, m, list, up);
    }

    static Requirement Needs(Element e, MidasForces f, MemberForces m, List<ColumnForce> list, Second up)
    {
        string key = up.Key(e);
        var sei = list.Where(x => x.Seismic).ToList(); var sl = sei.Count > 0 ? sei : list;
        return new Requirement { Forces = list, NSls = Math.Round(Math.Max(0, Rows(m, f.Mixed("SGJP")).Select(x => x.N).DefaultIfEmpty(0).Max())), NEd = Math.Round(Math.Max(0, sl.Max(x => x.N))), NEdMin = Math.Round(sl.Min(x => x.N)), Source = SourceTag, Cache = f.ColumnRuns.GetOrAdd(key, _ => new()), Feet = f.FootRows.GetOrAdd(key, _ => Feet(m, up.Mix(e), f.Mixed("SGJP"), up.Turn)), Heads = f.FootRows.GetOrAdd(key + "|maja", _ => Feet(m, up.Mix(e), f.Mixed("SGJP"), up.Turn, true)) };
    }

    /// <summary>Forcat e kolonave nga analiza e fundit, pa i ndryshuar elementet: për themelet që vizatohen te plani.</summary>
    public static IEnumerable<(Element E, Requirement Req)> Columns(VkProject p)
    {
        if (p.Results is not { } f || f.Members.Count == 0 || f.Mixes is not { Count: > 0 }) yield break; var up = new Second(p, f);
        foreach (var e in p.Of(Cat.Column)) if (f.Members.TryGetValue(e.Id, out var m)) yield return (e, Needs(e, f, m, f.ColumnRows.GetOrAdd(up.Key(e), _ => Rows(m, up.Mix(e))), up));
    }

    /// <summary>
    /// Forcat e skajeve për çdo kombinim. Tërmeti jep dy rreshta, ":max" dhe ":min": analiza e kolonës i kryqëzon ato për N, Mb dhe Mh, pra
    /// provohen të tetë shenjat. Kolona me nyje në mes (tra i sheshpushimit) ka edhe një palë
    /// rreshtash poshtë çdo nyjeje dhe një sipër saj.
    /// </summary>
    static List<ColumnForce> Rows(MemberForces m, List<MidasForces.Mix> mix)
    {
        var res = new List<ColumnForce>(); int last = m.S.Length - 1;
        foreach (var c in mix)
        {
            void Put(string combo, int end, string side, double s)
            {
                double V(int k) { var (g, e) = c.At(m, end, k); return Math.Round(g + s * e, 2); } // N: MIDAS e jep tërheqjen pozitive
                double N() { var (g, e) = c.At(m, end, 0); return Math.Round(-g + s * e, 2); }
                res.Add(new() { Combo = combo, End = side, N = N(), Mb = V(4), Mh = V(5), Vb = V(2), Vh = V(1), Seismic = c.Seismic });
            }
            var ends = new List<(string Tag, int I, int J)> { ("", 0, last) }; for (int i = 1; i + 1 < last; i += 2)
            {
                // poshtë dhe sipër nyjes veç e veç: momenti i traut e bën kërcimin aty. I = J, që hollësia të mos i lexojë si dy skajet e kolonës
                string at = $" në +{m.S[i] / 1000:0.00} m"; ends.Add((at, i, i)); if (Jump(m, i)) ends.Add((at + " sipër", i + 1, i + 1));
            }
            foreach (var (tag, i, j) in ends) foreach (var (v, s) in c.Seismic ? new[] { (":max", 1.0), (":min", -1.0) } : new[] { ("", 0.0) }) { string n = $"{c.Name}{tag}(MIDAS{v})"; Put(n, i, "I", s); Put(n, j, "J", s); }
        }
        return res;
    }

    /// <summary>Këmba e kolonës (ose maja e saj) për çdo kombinim të gjendjes së fundit dhe të shfrytëzimit: ajo që i jepet themelit ose që vjen nga soleta.</summary>
    static List<FootAct> Feet(MemberForces m, List<MidasForces.Mix> last, List<MidasForces.Mix> serve, double[] turn, bool head = false)
    {
        var res = new List<FootAct>(); if (m.S.Length < 2) return res; double tb = turn[0], th = turn[1]; double l = Math.Max(0.1, Math.Abs(m.S[1] - m.S[0]) / 1000); static double R(double v) => Math.Round(v, 3); int o = head ? m.S.Length - 1 : 0, i = head ? o - 1 : 1;
        foreach (var (c, sls) in last.Select(c => (c, false)).Concat(serve.Select(c => (c, true))))
        {
            var n = c.At(m, o, 0); var b0 = c.At(m, o, 4); var b1 = c.At(m, i, 4); var h0 = c.At(m, o, 5); var h1 = c.At(m, i, 5);
            res.Add(new(c.Name, c.Seismic, sls, R(-n.G), R(tb * b0.G), R(th * h0.G), R(tb * (b0.G - b1.G) / l), R(th * (h0.G - h1.G) / l), R(n.E), R(b0.E), R(h0.E), R(c.At(m, o, 2).E), R(c.At(m, o, 1).E)) { Sure = turn[2] > 0 });
        }
        return res;
    }

    /// <summary>
    /// Shenjat që i kthejnë momentet e kolonave në zhvendosje të forcës drejt +b dhe +h, dhe 1 kur edhe ajo e h është e sigurt. Dalin nga era:
    /// momenti i kolonës rritet nga lart poshtë në drejtimin ku fryn ajo. Pa erë: b si te trarët (<see cref="Sagging"/>), h e panjohur.
    /// </summary>
    internal static double[] Turns(VkProject p, MidasForces f)
    {
        double sag = Sagging(f); var sum = new double[2]; var all = new double[2]; var cols = p.Around.Where(e => e.Cat == Cat.Column).ToList();
        foreach (var (name, dir) in new[] { ("WX", new P2(1, 0)), ("WY", new P2(0, 1)) })
        {
            int k = f.Cases.IndexOf(name); if (k < 0) continue;
            foreach (var e in cols)
            {
                if (!f.Members.TryGetValue(e.Id, out var m) || m.S.Length < 2 || m.S[1] - m.S[0] < 100) continue; var v = m.F[k]; double l = (m.S[1] - m.S[0]) / 1000; var b = new P2(Math.Cos(e.Angle), Math.Sin(e.Angle));
                for (int j = 0; j < 2; j++) { double x = (v[4 + j] - v[MemberForces.Comp + 4 + j]) / l * (j == 0 ? b : b.Perp).Dot(dir); sum[j] += x; all[j] += Math.Abs(x); }
            }
        }
        double Of(int j) => all[j] > 0.5 && Math.Abs(sum[j]) > 0.3 * all[j] ? Math.Sign(sum[j]) : 0; double tb = Of(0), th = Of(1); return new[] { tb != 0 ? tb : sag, th != 0 ? th : sag, th != 0 ? 1.0 : 0 };
    }

    /// <summary>Nyja e mesit ka forca të tjera sipër saj (mbi 0.5 kN ose kNm në të paktën një rast).</summary>
    static bool Jump(MemberForces m, int i) { const int n = MemberForces.Comp; return m.F.Any(f => Enumerable.Range(0, n).Any(k => Math.Abs(f[i * n + k] - f[(i + 1) * n + k]) > 0.5)); }

    // ================================================================= trarët

    /// <summary>
    /// +1 kur te MIDAS momenti pozitiv tërheq fibrën e poshtme, −1 kur e kundërta. Lexohet nga vetë rezultatet: nën peshën vetjake një tra
    /// ka moment më pozitiv në mes sesa në skaje. Kështu një marrëveshje tjetër shenje nuk e kthen hekurin përmbys.
    /// </summary>
    public static double Sagging(MidasForces f)
    {
        int g = f.Cases.IndexOf("G1"); if (g < 0) return 1; double sum = 0;
        foreach (var m in f.Members.Values)
        {
            // vetëm shufrat e shtrira: kolona nuk ka moment nga pesha e vet
            int n = m.S.Length; if (n < 4 || m.D is not null) continue; var v = m.F[g]; double M(int i) => v[i * MemberForces.Comp + 4]; double a = m.S[0], b = m.S[^1]; if (Math.Abs(b - a) < 1000) continue;
            double mid = 0; int k = 0; for (int i = 0; i < n; i++) if (Math.Abs(m.S[i] - (a + b) / 2) < Math.Abs(b - a) / 4) { mid += M(i); k++; } if (k > 0) sum += (mid / k - (M(0) + M(n - 1)) / 2) * Math.Abs(b - a);
        }
        return sum < 0 ? -1 : 1;
    }

    internal static BeamDemand? Beam(Element e, MemberForces m, List<MidasForces.Mix> mix, double sign, double cover, Urim r, MidasForces.Mix? quasi = null, int own = -1)
    {
        r = r.Of(e); int n = m.S.Length; if (n < 2 || e.B <= 0 || e.H <= 0) return null; double[] New() => new double[n]; var (mx, mn, v, vg, t, at, ab) = (New(), New(), New(), New(), New(), New(), New());
        for (int i = 0; i < n; i++)
        {
            foreach (var c in mix)
            {
                var (g, q) = c.At(m, i, 4); g *= sign; mx[i] = Math.Max(mx[i], g + q); mn[i] = Math.Min(mn[i], g - q); var (sg, sq) = c.At(m, i, 2); v[i] = Math.Max(v[i], Math.Abs(sg) + sq); if (c.Seismic) vg[i] = Math.Max(vg[i], Math.Abs(sg)); var (tg, tq) = c.At(m, i, 3); t[i] = Math.Max(t[i], Math.Abs(tg) + tq);
            }
            // As poshtë dhe sipër; hekuri i shtypur që kërkon njëra anë i shtohet tjetrës
            var (b1, b2) = Flexure(mx[i], e.B, e.H, cover, r); var (t1, t2) = Flexure(-mn[i], e.B, e.H, cover, r); ab[i] = Math.Max(b1, t2); at[i] = Math.Max(t1, b2);
            if (BeamTorsion.Of(t[i], e.B, e.H, cover, r) is { } z) { ab[i] += z.Asl / 2; at[i] += z.Asl / 2; }      // përdredhja: hekuri gjatësor përgjysmë sipër e poshtë
        }
        // tërmeti shoqërohet nga G + ψ2·Q: e njëjta pjesë statike si te kombinimi gati i përhershëm (EN 1990 6.4.3.4, 6.5.3)
        var mq = (mix.FirstOrDefault(c => c.Seismic) ?? quasi) is { } qp ? Enumerable.Range(0, n).Select(i => sign * qp.At(m, i, 4).G).ToArray() : Array.Empty<double>();
        // plasaritja (EC2 7.3.4) me shufrat më të trasha të studios: hekuri që duhet mbi atë të përkuljes
        if (r.BeamCrack > 0 && mq.Length == n) { double big = r.BeamDia.Append(r.BeamDiaMain).Max(); for (int i = 0; i < n; i++) { ab[i] = Math.Max(ab[i], Crack.BeamSteel(mq[i], e.B, e.H, big, cover, r, r.BeamCrack)); at[i] = Math.Max(at[i], Crack.BeamSteel(-mq[i], e.B, e.H, big, cover, r, r.BeamCrack)); } }
        var g1 = own >= 0 && own < m.F.Count ? Enumerable.Range(0, n).Select(i => sign * m.F[own][i * MemberForces.Comp + 4]).ToArray() : Array.Empty<double>();
        return new() { Mq = mq, Own = g1, S = m.S, MMax = mx, MMin = mn, V = v, Vg = vg, T = t, AsTop = at, AsBot = ab, Quake = mix.Any(c => c.Seismic), PerKn = Asw(1, e.H, cover, r), Dense = Math.Clamp(r.BeamDenseFraction, 0, 0.45) };
    }

    /// <summary>x/d ≤ 0.45 (EC2 5.5, pa rishpërndarje): μlim = 0.8·0.45·(1 − 0.4·0.45).</summary>
    public const double MuLim = 0.2952;

    /// <summary>Hekuri i tërhequr dhe ai i shtypur (mm²) për momentin M (kNm), prerje drejtkëndëshe (EC2 6.1). Soleta nuk numërohet te brezi i shtypur.</summary>
    public static (double Tens, double Comp) Flexure(double m, double b, double h, double cover, Urim r)
    {
        if (m <= 0) return (0, 0); double fyd = r.Fyk / Eurocode.GammaS, d2 = cover + r.StirrupDia + 10, d = h - d2; if (d <= d2) return (0, 0);
        (double T, double C) At(double dd) { double mu = m * 1e6 / (b * dd * dd * r.Fcd), k = Math.Min(mu, MuLim), c = Math.Max(0, mu - MuLim) * b * dd * dd * r.Fcd / (fyd * Math.Max(dd - d2, 50)); return (b * dd * r.Fcd / fyd * (1 - Math.Sqrt(1 - 2 * k)) + c, c); }
        var x = At(d); if (x.T > BeamDetailer.MaxPerLayer(b, cover, r.StirrupDia, 20, r.MinClearSpacing) * Urim.Area(20)) x = At(Math.Max(d - 25, d2 + 50)); return x;       // dy shtresa: krahu 2.5 cm më i vogël
    }

    // ================================================================= prerja

    static double Arm(double h, double cover, Urim r) => 0.9 * (h - cover - r.StirrupDia - 10);

    /// <summary>Asw/s (mm²/m) që mban prerjen V (kN), EC2 6.2.3(3).</summary>
    public static double Asw(double v, double h, double cover, Urim r) => v * 1e6 / (Math.Max(Arm(h, cover, r), 1) * r.Fyk / Eurocode.GammaS * r.BeamCot);

    /// <summary>Prerja që mbajnë stafat Asw/s (kN).</summary>
    public static double VRds(double asw, double h, double cover, Urim r) => asw * Arm(h, cover, r) * r.Fyk / Eurocode.GammaS * r.BeamCot / 1e6;

    /// <summary>Prerja që mban betoni i shtypur (kN), EC2 6.2.3(3).</summary>
    public static double VRdMax(double b, double h, double cover, Urim r) => b * Arm(h, cover, r) * 0.6 * (1 - r.Fck / 250) * r.Fcd / (r.BeamCot + 1 / r.BeamCot) / 1000;

    /// <summary>Momenti (kNm) që mban hekuri As.</summary>
    public static double MRb(double a, double h, double cover, Urim r) => a * r.Fyk / Eurocode.GammaS * Arm(h, cover, r) / 1e6;

    /// <summary>
    /// Prerja nga kapaciteti e një trau sizmik (EC8 5.4.2.2, 5.5.2.1): γRd·(MRb,i + MRb,j)/lcl nga çernierat te kolonat ose muret, plus prerja e
    /// ngarkesave te kombinimi sizmik. Kthen VEd te I, M, J (kN); zero kur trau nuk ka asnjë skaj te kolonë ose mur. Pa forca ose pa kombinim
    /// sizmik çernierat llogariten njësoj, vetëm pjesa e ngarkesave merret nga <see cref="Gravity"/>.
    /// </summary>
    public static double[] Capacity(BeamSpan s, double topI, double botI, double topJ, double botJ, double cover, Urim r)
    {
        if (s.Ln < 1 || s.Req.F is null && (s.El.Ground is not null || Footings.IsRib(s.El) || Footings.IsTie(s.El))) return new double[3]; bool i = s.Left?.Critical == true, j = s.Right?.Critical == true; if (!i && !j || s.Cantilever) return new double[3];
        var f = Gravity(s.Req);
        double M(double a, bool on) => on ? MRb(a, s.H, cover, r) : 0; double v = r.GammaRdBeam * Math.Max(M(topI, i) + M(botJ, j), M(botI, i) + M(topJ, j)) / (s.Ln / 1000); return new[] { v + f.I, v + f.M, v + f.J };
    }

    /// <summary>
    /// Prerja e ngarkesave te kombinimi sizmik (kN) te I, M, J: nga analiza; kur asaj i mungon tërmeti VEd/1.35, kufiri i sipërm i (G + ψ2·Q)/(1.35G + 1.5Q);
    /// pa forca 0 dhe Known = false – kontrolli e thotë që pjesa e ngarkesave mungon.
    /// </summary>
    public static (double I, double M, double J, bool Known) Gravity(SpanReq q) => q.F is not { } f ? (0, 0, 0, false) : f.Quake ? (f.GI, f.GM, f.GJ, true) : (f.VI / 1.35, f.VM / 1.35, f.VJ / 1.35, true);

    /// <summary>Përdredhja që mban betoni pa plasaritje TRd,c (kNm), EC2 6.3.2(5): nën të mjaftojnë stafat më të pakta.</summary>
    public static double TRdc(double b, double h, Urim r) { double t = b * h / (2 * (b + h)), ak = (b - t) * (h - t); return 0.7 * Eurocode.Fctm(r.Fck) / Eurocode.GammaC * t * 2 * ak / 1e6; }

    // ================================================================= hapësira e traut

    /// <summary>Kërkesa e një hapësire nga forcat: vlerat te faqet e mbështetjeve, jo te aksi (EC2 5.3.2.2(3)). Null kur trarët e saj nuk kanë forca.</summary>
    /// <param name="est">Nga vlerësimi i ngarkesave (<see cref="Element.Gravity"/>) në vend të forcave të analizës.</param>
    internal static SpanReq? Span(BeamLine ln, BeamSpan sp, bool est = false)
    {
        double a = sp.Face0, b = sp.Face1, q1 = a + (b - a) / 4, q3 = b - (b - a) / 4; if (b - a < 1) return null; double[] top = new double[3], bot = new double[3], v = new double[3], g = new double[3]; double mt = 0, mb = 0, t = 0, kn = 0, ease = 1; bool any = false, quake = false;
        foreach (var e in ln.Elements)
        {
            if ((est ? e.Gravity : e.Req?.Beam) is not { S.Length: > 1 } d) continue; double s0 = ln.SOf(e.P1), s1 = ln.SOf(e.P2), l = e.Path is { Count: > 2 } ? d.S.Max() : (e.P2 - e.P1).XY.Len; if (l < 1) continue; var s = d.S.Select(x => s0 + (s1 - s0) * x / l).ToArray(); if (s.Max() < a + 1 || s.Min() > b - 1) continue; any = true; quake |= d.Quake; foreach (var q in d.Eased) if (q.S0 < (a + b) / 2 && q.S1 > (a + b) / 2) ease = Math.Min(ease, q.K); kn = Math.Max(kn, d.PerKn);
            foreach (var (k, x0, x1) in new[] { (0, a, q1), (1, q1, q3), (2, q3, b) }) { void Up(double[] to, double[] of) => to[k] = Math.Max(to[k], BeamDemand.Peak(s, of, x0, x1)); Up(top, d.AsTop); Up(bot, d.AsBot); }
            double w = (b - a) * d.Dense; foreach (var (k, x0, x1) in new[] { (0, a, a + w), (1, a + w, b - w), (2, b - w, b) }) { v[k] = Math.Max(v[k], BeamDemand.Peak(s, d.V, x0, x1)); g[k] = Math.Max(g[k], BeamDemand.Peak(s, d.Vg, x0, x1)); }
            mt = Math.Max(mt, BeamDemand.Peak(s, d.MMin.Select(x => -x).ToArray(), a, b)); mb = Math.Max(mb, BeamDemand.Peak(s, d.MMax, a, b)); t = Math.Max(t, BeamDemand.Peak(s, d.T, a, b));
        }
        if (!any) return null; var f = new SpanForce(v[0], v[1], v[2], g[0], g[1], g[2], mt, mb, t, quake); return new SpanReq(top[0], top[1], top[2], bot[0], bot[1], bot[2], f.V * kn, true) { F = f, Est = est, Ease = ease };
    }

    // ================================================================= për pamjen

    /// <summary>Mbështjellësja e një madhësie përgjatë elementit (kN, kNm): më e madhja dhe më e vogla te çdo skaj shufre. Tërheqja dhe barkëzimi janë pozitivë.</summary>
    /// <param name="kind">"" = gjithë kombinimet e gjendjes së fundit, "SGJK" = pa tërmet, "SIZ" = vetëm me tërmet.</param>
    public static (double[] Max, double[] Min) Envelope(MidasForces f, MemberForces m, int comp, string kind = "", double sign = 1)
    {
        int n = m.S.Length; var hi = Enumerable.Repeat(double.MinValue, n).ToArray(); var lo = Enumerable.Repeat(double.MaxValue, n).ToArray(); double k = comp == 4 ? sign : 1;
        foreach (var c in f.Mixes.Where(c => kind.Length == 0 || c.Seismic == (kind == "SIZ"))) for (int i = 0; i < n; i++) { var (g, e) = c.At(m, i, comp); hi[i] = Math.Max(hi[i], k * g + e); lo[i] = Math.Min(lo[i], k * g - e); }
        if (n > 0 && hi[0] < lo[0]) { Array.Clear(hi); Array.Clear(lo); } return (hi, lo);
    }

    /// <summary>Diagrama e një elementi: pikat e aksit (dy për çdo shufër) dhe vlera më e madhe e më e vogël te secila.</summary>
    public sealed record Diagram(Element E, P3[] At, double[] Max, double[] Min) { public double Peak => Max.Concat(Min).Select(Math.Abs).DefaultIfEmpty(0).Max(); }

    /// <summary>Mbështjellëset e gjithë elementeve me forca: 0 = N (vetëm kolonat), 2 = Vz, 4 = My.</summary>
    public static List<Diagram> Diagrams(VkProject p, int comp, string kind = "")
    {
        var res = new List<Diagram>(); if (p.Results is not { } f) return res; double sign = Sagging(f);
        foreach (var e in p.Elements)
        {
            if (e.Cat != Cat.Column && (e.Cat != Cat.Beam || comp == 0) || !f.Members.TryGetValue(e.Id, out var m) || m.S.Length < 2) continue;
            var (hi, lo) = Envelope(f, m, comp, kind, e.Cat == Cat.Beam ? sign : 1); res.Add(new(e, m.S.Select(s => PointAt(e, s)).ToArray(), hi, lo));
        }
        return res;
    }

    /// <summary>Pika e aksit në largësinë <paramref name="s"/> nga P1 (mm; te kolona lartësia, te trau me hark gjatësia e harkut).</summary>
    public static P3 PointAt(Element e, double s)
    {
        if (e.Cat == Cat.Column) { double h = e.P2.Z - e.P1.Z; return Math.Abs(h) < 1 ? e.P1 : e.P1 + (e.P2 - e.P1) * (s / h); }
        if (e.Path is { Count: > 2 } w)
        {
            for (int i = 0; i + 1 < w.Count; i++) { double d = (w[i + 1] - w[i]).XY.Len; if (s <= d || i + 2 == w.Count) return w[i] + (w[i + 1] - w[i]) * (d < 1 ? 0 : Math.Min(1, s / d)); s -= d; }
        }
        double l = (e.P2 - e.P1).XY.Len; return l < 1 ? e.P1 : e.P1 + (e.P2 - e.P1) * Math.Clamp(s / l, 0, 1);
    }

    /// <summary>ν·dr/h i një kolone, sa pjesë e kufirit; 0 kur zhvendosjet nuk janë marrë.</summary>
    public static double DriftUse(MidasForces f, MemberForces m, Urim r)
    {
        double h = m.S.Length > 1 ? Math.Abs(m.S[^1] - m.S[0]) : 0; if (m.D is null || h < 1000 || r.DriftLimit <= 0) return 0;
        return f.Q * f.Mixes.Where(c => c.Seismic).Select(c => Math.Max(c.Move(m, 0), c.Move(m, 1))).DefaultIfEmpty(0).Max() * Nu(f) / h / r.DriftLimit;
    }

    /// <summary>ν: zhvendosja e tërmetit që i takon kufizimit të dëmtimit (EC8 4.4.3.2(2)).</summary>
    static double Nu(MidasForces f) => f.GammaI > 1.1 ? 0.4 : 0.5;

    // ================================================================= rendi i dytë

    /// <summary>Kolonat me majat deri kaq larg njëra-tjetrës (mm) janë i njëjti kat.</summary>
    const double SameTier = 600;

    /// <summary>
    /// θ i çdo kati nga poshtë lart. Prerja e katit: ajo e bazës nga masat modale, e ndarë në lartësi si W·z (EC8 4.3.3.2.3), sepse forcat e kateve nuk
    /// vijnë nga MIDAS. Bosh kur mungojnë periodat, zhvendosjet ose peshat (dërgimet e vjetra). Disa kulla llogariten bashkë, sipas kuotës.
    /// </summary>
    public static List<StoreyTheta> Thetas(VkProject p)
    {
        var res = new List<StoreyTheta>(); if (p.Results is not { Tiers.Count: > 0, Shear.Length: 2 } f || f.Cases.IndexOf("EX") is not (>= 0 and var ex) || f.Cases.IndexOf("EY") is not (>= 0 and var ey)) return res;
        var cols = new List<(double Z, double H, double X, double Y, Element E)>(); double low = double.MaxValue;
        foreach (var e in p.Around.Where(e => e.Cat == Cat.Column)) if (f.Members.TryGetValue(e.Id, out var m) && m.D is { } d && Math.Abs(m.S[^1] - m.S[0]) is >= 1000 and var h) { double Go(int c, int a) => f.Q * (Math.Abs(d[c][3 + a]) - Math.Abs(d[c][a])); cols.Add((Math.Max(e.P1.Z, e.P2.Z), h, Go(ex, 0), Go(ey, 1), e)); low = Math.Min(low, Math.Min(e.P1.Z, e.P2.Z)); }
        double all = f.Tiers.Sum(t => t[1] * Math.Max(0, t[0] - low)); if (cols.Count == 0 || all <= 0) return res; var g = new List<(double Z, double H, double X, double Y, Element E)>();
        void Close()
        {
            if (g.Count == 0) return; double z = g.Min(c => c.Z), h = g.Average(c => c.H), part = f.Tiers.Where(t => t[0] > z - 50).Sum(t => t[1] * Math.Max(0, t[0] - low)) / all; var at = g.MaxBy(c => c.Z).E; P3 top = at.P1.Z > at.P2.Z ? at.P1 : at.P2;
            res.Add(new(p.LevelAt(top.Z, top.XY, 400)?.Name ?? Num.Level(top.Z), top.Z, h, f.Tiers.Where(t => t[0] > z - 50).Sum(t => t[1]), f.Shear[0] * part, f.Shear[1] * part, g.Average(c => c.X / c.H) * h, g.Average(c => c.Y / c.H) * h)); g.Clear();
        }
        foreach (var c in cols.OrderBy(c => c.Z)) { if (g.Count > 0 && c.Z - g[0].Z > SameTier) Close(); g.Add(c); } Close(); return res;
    }

    /// <summary>Kombinimet e një elementi me tërmetin e rritur 1/(1 − θ) kur θ i katit të tij kalon 0.1 (EC8 4.4.2.2(3)): EX dhe TX me θ sipas X, EY dhe TY sipas Y.</summary>
    internal sealed class Second
    {
        readonly MidasForces _f; readonly List<StoreyTheta> _t; readonly Dictionary<(double, double), List<MidasForces.Mix>> _mix = new();
        readonly Lazy<double[]> _turn; public double[] Turn => _turn.Value;
        public Second(VkProject p, MidasForces f) { _f = f; _turn = new(() => Turns(p, f)); _t = Thetas(p); if (_t.All(x => x.Worst <= StoreyTheta.Free)) _t.Clear(); }
        /// <summary>Kolona merr katin e saj; trau më të keqin nga kati poshtë dhe ai sipër tij.</summary>
        (double X, double Y) Of(Element e) => At(Math.Max(e.P1.Z, e.P2.Z), e.Cat == Cat.Beam);
        (double X, double Y) At(double z, bool beam)
        {
            if (_t.Count == 0) return (1, 1); int i = _t.FindIndex(t => z < t.Z + SameTier); if (i < 0) return beam ? (StoreyTheta.Factor(_t[^1].X), StoreyTheta.Factor(_t[^1].Y)) : (1, 1);
            var a = _t[i]; var b = beam && i + 1 < _t.Count ? _t[i + 1] : a; return (StoreyTheta.Factor(Math.Max(a.X, b.X)), StoreyTheta.Factor(Math.Max(a.Y, b.Y)));
        }
        public string Key(Element e) => Of(e) is var (x, y) && x == 1 && y == 1 ? e.Id : FormattableString.Invariant($"{e.Id}|{x}|{y}");
        public List<MidasForces.Mix> Mix(Element e) => Mix(Of(e));
        /// <summary>Kombinimet e murit që mbaron në kuotën <paramref name="top"/>: si kolona e të njëjtit kat.</summary>
        public List<MidasForces.Mix> Wall(double top) => Mix(At(top, false));
        /// <summary>Kombinimet e soletës në kuotën <paramref name="z"/>: më i keqi nga kati poshtë dhe ai sipër saj, si te trari.</summary>
        public List<MidasForces.Mix> Slab(double z) => Mix(At(z, true));
        public string WallKey(double top) { var (x, y) = At(top, false); return FormattableString.Invariant($"{x}|{y}"); }
        List<MidasForces.Mix> Mix((double X, double Y) k)
        {
            var (x, y) = k; if (x == 1 && y == 1) return _f.Mixes; if (_mix.TryGetValue((x, y), out var l)) return l;
            return _mix[(x, y)] = _f.Mixes.Select(c => c.Seismic ? c with { Quake = c.Quake.Select((q, i) => q * (_f.Cases[i] is "EX" or "TX" ? x : _f.Cases[i] is "EY" or "TY" ? y : 1)).ToArray() } : c).ToList();
        }
    }

    // ================================================================= zhvendosja e katit

    /// <summary>Zhvendosja e çdo kati te kolona më e lëvizshme: dr = q·de (EC8 4.3.4, 4.4.2.2), me ν sipas rëndësisë (4.4.3.2).</summary>
    public static List<StoreyDrift> Drifts(VkProject p, Urim r)
    {
        if (p.Results is not { } f) return new(); var mix = f.Mixes.Where(c => c.Seismic).ToList(); if (mix.Count == 0) return new(); double nu = Nu(f); var res = new Dictionary<string, StoreyDrift>();
        foreach (var e in p.Of(Cat.Column))
        {
            if (!f.Members.TryGetValue(e.Id, out var m) || m.D is null) continue; double h = Math.Abs(m.S[^1] - m.S[0]); if (h < 1000) continue; double dx = mix.Max(c => c.Move(m, 0)), dy = mix.Max(c => c.Move(m, 1)), dr = f.Q * Math.Max(dx, dy); double z = Math.Max(e.P1.Z, e.P2.Z); string lv = p.LevelAt(z, e.P1.XY, 400)?.Name ?? Num.Level(z);
            if (!res.TryGetValue(lv, out var was) || dr * nu / h > was.Ratio) res[lv] = new(lv, z, h, dr, dr * nu / h, r.DriftLimit, e.Id) { Dir = dy > dx ? 1 : 0 };
        }
        return res.Values.OrderByDescending(x => x.Z).ToList();
    }

    /// <summary>
    /// Çfarë ndihmon kur kati lëviz më shumë se kufiri, null kur të gjithë kalojnë. Zhvendosja bie me 1/K te pjesa e sheshtë e spektrit (T ≤ TC) dhe me
    /// 1/√K mbi TC, ndaj ngurtësia që duhet rri mes raportit dhe katrorit të tij.
    /// </summary>
    public static string? DriftAdvice(IReadOnlyList<StoreyDrift> drifts)
    {
        var bad = drifts.Where(d => !d.Ok).ToList(); if (bad.Count == 0) return null; var w = bad.MaxBy(d => d.Ratio / d.Limit)!; double k = w.Ratio / w.Limit; string ax = w.Dir == 0 ? "X" : "Y"; string F(double v, string f) => Num.F(v, f);
        string need = F(k, "0.0") == F(k * k, "0.0") ? F(k * k, "0.0") : $"{F(k, "0.0")}–{F(k * k, "0.0")}";
        return $"{(bad.Count == 1 ? "Një kat kalon" : $"{bad.Count} kate kalojnë")} kufirin, më shumë {w.Level} në drejtimin {ax}: {F(100 * w.Ratio, "0.00")} % nga {F(100 * w.Limit, "0.0#")} %. Struktura duhet rreth {need} herë më e ngurtë në {ax}: shto ose zgjat një mur në këtë drejtim, ose zmadho kolonat dhe trarët e tij.";
    }
}
