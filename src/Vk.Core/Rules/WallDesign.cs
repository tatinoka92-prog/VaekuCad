namespace Vk.Core.Rules;

/// <summary>Rezultati i llogaritjes së murit të bazamentit për një metër gjatësi (docs/MURET_MODELET.md §5).</summary>
public sealed record BasementResult
{
    /// <summary>Momentet ULS (kNm/m): + tërheq faqen e brendshme (hapësira), − faqen nga dheu (mbështetjet, baza).</summary>
    public double MSpan { get; init; }
    public double MSupport { get; init; }
    /// <summary>Forca prerëse ULS maksimale në largësinë d nga mbështetja (kN/m).</summary>
    public double VEd { get; init; }
    /// <summary>Momentet e kombinimit pothuajse të përhershëm (kNm/m), për çarjet.</summary>
    public double MSpanQp { get; init; }
    public double MSupportQp { get; init; }
    /// <summary>Presioni ULS te baza (kPa).</summary>
    public double PBase { get; init; }
    /// <summary>Shtesa sizmike e shtytjes (kPa) dhe a e përcakton ajo hekurin.</summary>
    public double PQuake { get; init; }
    public bool QuakeRules { get; init; }
    /// <summary>As e nevojshme (mm²/m) në çdo faqe: brenda (hapësira), jashtë (mbështetjet).</summary>
    public double AsIn { get; init; }
    public double AsOut { get; init; }
    /// <summary>Hekuri i zgjedhur: vertikalet brenda / jashtë dhe horizontalet (Ø, hapi), në çdo faqe.</summary>
    public (int Dia, double S) VIn { get; init; }
    public (int Dia, double S) VOut { get; init; }
    public (int Dia, double S) H { get; init; }
    /// <summary>Sforcimi në çelik nën kombinimin pothuajse të përhershëm (MPa) dhe kufiri sipas Tab. 7.2N/7.3N.</summary>
    public double SigmaIn { get; init; }
    public double SigmaOut { get; init; }
    public double SigmaMaxIn { get; init; }
    public double SigmaMaxOut { get; init; }
    /// <summary>VRd,c (kN/m) sipas EC2 6.2.2.</summary>
    public double VRdc { get; init; }
    /// <summary>As minimale horizontale kundër çarjeve nga pengimi (mm²/m, në çdo faqe), EC2 7.3.2.</summary>
    public double AsHCrack { get; init; }
    /// <summary>Përshkrimi i skemës: "3 hapësira, baza e ngulitur, soletat mbështetje".</summary>
    public string Scheme { get; init; } = "";
}

/// <summary>
/// Rregullat e mureve sipas EC2 9.6, EC8 5.4.3.4 / 5.5.3.4 dhe EC2 7.3 (bazamenti).
/// Formulat janë të pastra (pa gjeometri), që të testohen më vete.
/// </summary>
public static class WallDesign
{
    /// <summary>EC8 5.4.3.4.2(1): hcr = max(lw, hw/6) ≤ 2lw, ≤ hs (n ≤ 6) ose ≤ 2hs (n ≥ 7).</summary>
    public static double Hcr(double lw, double hw, double hs, int storeys)
    {
        double h = Math.Max(lw, hw / 6);
        h = Math.Min(h, 2 * lw);
        return Math.Min(h, storeys <= 6 ? hs : 2 * hs);
    }

    /// <summary>EC8 5.4.3.4.2(6): lc ≥ max(0.15·lw, 1.5·bw), rrumbullakosur lart 50 mm.</summary>
    public static double BoundaryLength(double lw, double bw) => Num.Up(Math.Max(0.15 * lw, 1.5 * bw), 50);

    /// <summary>EC8 5.4.1.2.3(1): bw0 ≥ max(150 mm, hs/20).</summary>
    public static double MinThickness(double hs) => Math.Max(150, hs / 20);

    /// <summary>EC8 5.4.3.4.2(10): elementi skajor bw ≥ 200; ≥ hs/15 kur lc ≤ max(2bw, 0.2lw), përndryshe ≥ hs/10.</summary>
    public static double BoundaryMinThickness(double lc, double bw, double lw, double hs) =>
        Math.Max(200, lc <= Math.Max(2 * bw, 0.2 * lw) ? hs / 15 : hs / 10);

    /// <summary>Hapi i stafave të elementit skajor në hcr (EC8 5.4.3.2.2(11)), rrumbullakosur poshtë me hapin e Urimit.</summary>
    public static double HoopCrit(double b0, double dbL, Urim r) =>
        Math.Max(50, Num.Down(Eurocode.CritSpacing(b0, dbL, r.Class, r.StirrupDia), r.SpacingStep));

    /// <summary>Hapi i stafave jashtë hcr: EC2 9.5.3(3) min(20Ø, t, 400) dhe kufiri praktik.</summary>
    public static double HoopNormal(double dbL, double t, Urim r) =>
        Num.Down(Math.Min(r.WallHoopNormal, Eurocode.NormalSpacing(dbL, t)), r.SpacingStep);

    /// <summary>Hapi maksimal i trupit: EC2 min(3t, 400); DCH ≤ min(250, 25Ø) (EC8 5.5.3.4.5(15)).</summary>
    public static double BodyMax(double t, Ductility dc, double dia) => Math.Min(Math.Min(3 * t, 400), dc == Ductility.DCH ? Math.Min(250, 25 * dia) : 400);

    // ------------------------------------------------------------------ bazamenti

    /// <summary>
    /// EC2 Tab. 7.2N: Ø maksimal (mm) për σs dhe wk. Kthen σs maksimal (MPa) për Ø e dhënë (interpolim linear).
    /// </summary>
    public static double SigmaForDia(double dia, double wk)
    {
        double[] s = { 160, 200, 240, 280, 320, 360, 400, 450 };
        double[] w4 = { 40, 32, 20, 16, 12, 10, 8, 6 }, w3 = { 32, 25, 16, 12, 10, 8, 6, 5 }, w2 = { 25, 16, 12, 8, 6, 5, 4, 0 };
        double At(double[] d)
        {
            if (dia >= d[0]) return s[0];
            for (int i = 1; i < s.Length; i++)
                if (dia >= d[i] && d[i] > 0) return s[i - 1] + (s[i] - s[i - 1]) * (d[i - 1] - dia) / (d[i - 1] - d[i]);
            return s[^1];
        }
        double a2 = At(w2), a3 = At(w3), a4 = At(w4);
        if (wk <= 0.2) return a2;
        if (wk <= 0.3) return a2 + (a3 - a2) * (wk - 0.2) / 0.1;
        if (wk <= 0.4) return a3 + (a4 - a3) * (wk - 0.3) / 0.1;
        return a4;
    }

    /// <summary>EC2 Tab. 7.3N: σs maksimal (MPa) për hapin e shufrave s (mm) dhe wk.</summary>
    public static double SigmaForSpacing(double sp, double wk)
    {
        double[] s = { 160, 200, 240, 280, 320, 360 };
        double[] w4 = { 300, 300, 250, 200, 150, 100 }, w3 = { 300, 250, 200, 150, 100, 50 }, w2 = { 200, 150, 100, 50, 0, 0 };
        double At(double[] d)
        {
            if (sp <= d[^1] && d[^1] > 0) return s[^1];
            for (int i = s.Length - 1; i >= 1; i--)
            {
                if (d[i] <= 0) continue;
                if (sp <= d[i - 1]) return d[i - 1] == d[i] ? s[i] : s[i - 1] + (s[i] - s[i - 1]) * (d[i - 1] - sp) / (d[i - 1] - d[i]);
            }
            return sp <= d[0] ? s[0] : 0;
        }
        double a2 = At(w2), a3 = At(w3), a4 = At(w4);
        if (wk <= 0.2) return a2;
        if (wk <= 0.3) return a2 + (a3 - a2) * (wk - 0.2) / 0.1;
        if (wk <= 0.4) return a3 + (a4 - a3) * (wk - 0.3) / 0.1;
        return a4;
    }

    /// <summary>σs,max për çarjet: plotësohet njëra nga Tab. 7.2N (Ø) ose 7.3N (hapi).</summary>
    public static double SigmaMax(double dia, double sp, double wk) => Math.Max(SigmaForDia(dia, wk), SigmaForSpacing(sp, wk));

    /// <summary>As (mm²/m) për momentin M (kNm/m) me lartësi efektive d (mm), blloku drejtkëndor EC2 3.1.7.</summary>
    public static double AsBending(double mKnm, double d, Urim r)
    {
        if (mKnm <= 0) return 0;
        double m = mKnm * 1e6, b = 1000;
        double mu = m / (b * d * d * r.Fcd);
        if (mu >= 0.5) return double.PositiveInfinity;
        double om = 1 - Math.Sqrt(1 - 2 * mu);
        return om * b * d * r.Fcd / r.Fyd;
    }

    /// <summary>EC2 6.2.2(1): VRd,c (kN/m) për pllakë pa stafa.</summary>
    public static double VRdc(double d, double asl, double fck)
    {
        double k = Math.Min(2, 1 + Math.Sqrt(200 / d));
        double rho = Math.Min(0.02, asl / (1000 * d));
        double v = 0.18 / Eurocode.GammaC * k * Math.Pow(100 * rho * fck, 1.0 / 3);
        double vmin = 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(fck);
        return Math.Max(v, vmin) * 1000 * d / 1000;
    }

    /// <summary>
    /// EC2 7.3.2 ek. (7.1): As,min = kc·k·fct,eff·Act/σs në çdo faqe për pengimin te baza (kc = 1.0, Act = t/2 për faqe).
    /// k = 1.0 për t ≤ 300, 0.65 për t ≥ 800 (interpolim); fct,eff = fctm·EarlyAgeFct.
    /// </summary>
    public static double AsRestraint(double t, double dia, Urim r)
    {
        double k = t <= 300 ? 1.0 : t >= 800 ? 0.65 : 1.0 - 0.35 * (t - 300) / 500;
        double fct = Eurocode.Fctm(r.Fck) * r.EarlyAgeFct;
        double act = 1000 * t / 2;
        return 1.0 * k * fct * act / SigmaForDia(dia, r.CrackWidth);
    }

    /// <summary>
    /// Trau vertikal i vazhduar (për 1 m gjatësi murri) nën shtytjen e dheut. <paramref name="supports"/> janë kuotat
    /// (mm) e mbështetjeve nga poshtë lart: baza (radieri, e ngulitur) dhe soletat (të lira në rrotullim).
    /// <paramref name="load"/>(z) jep presionin (kPa) në kuotën z. Kthen momentet në nyje (kNm/m, + tërheq faqen e
    /// brendshme) dhe prerjet (kN/m). Elemente të fundme trau me 2 shkallë lirie për nyje.
    /// </summary>
    public static (List<(double Z, double M)> Moments, double VMax) ContinuousBeam(IReadOnlyList<double> supports, Func<double, double> load, int perSpan = 12)
    {
        var zs = new List<double>();
        for (int i = 0; i + 1 < supports.Count; i++)
            for (int j = 0; j < perSpan; j++) zs.Add(supports[i] + (supports[i + 1] - supports[i]) * j / perSpan);
        zs.Add(supports[^1]);
        int n = zs.Count, dof = 2 * n;
        var K = new double[dof, dof];
        var F = new double[dof];
        var elems = new List<(int A, double L, double Pa, double Pb)>();
        for (int e = 0; e + 1 < n; e++)
        {
            double L = (zs[e + 1] - zs[e]) / 1000.0;  // m
            double pa = load(zs[e]), pb = load(zs[e + 1]);
            elems.Add((e, L, pa, pb));
            var k = Ke(L);
            int[] ix = { 2 * e, 2 * e + 1, 2 * e + 2, 2 * e + 3 };
            for (int a = 0; a < 4; a++) for (int b = 0; b < 4; b++) K[ix[a], ix[b]] += k[a, b];
            var f = Fe(L, pa, pb);
            for (int a = 0; a < 4; a++) F[ix[a]] += f[a];
        }
        var fixedDof = new HashSet<int>();
        foreach (var zsup in supports)
        {
            int i = zs.FindIndex(z => Math.Abs(z - zsup) < 1e-6);
            fixedDof.Add(2 * i);
        }
        fixedDof.Add(1); // baza e ngulitur
        var free = Enumerable.Range(0, dof).Where(d => !fixedDof.Contains(d)).ToArray();
        int m = free.Length;
        var A = new double[m, m + 1];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < m; j++) A[i, j] = K[free[i], free[j]];
            A[i, m] = F[free[i]];
        }
        var x = Solve(A, m);
        var u = new double[dof];
        for (int i = 0; i < m; i++) u[free[i]] = x[i];
        var mom = new List<(double, double)>();
        double vmax = 0;
        foreach (var (a, L, pa, pb) in elems)
        {
            var k = Ke(L); var f = Fe(L, pa, pb);
            var ue = new[] { u[2 * a], u[2 * a + 1], u[2 * a + 2], u[2 * a + 3] };
            var rr = new double[4];
            for (int i = 0; i < 4; i++) { double s = -f[i]; for (int j = 0; j < 4; j++) s += k[i, j] * ue[j]; rr[i] = s; }
            mom.Add((zs[a], rr[1]));
            if (a == elems.Count - 1) mom.Add((zs[a + 1], -rr[3]));
            vmax = Math.Max(vmax, Math.Max(Math.Abs(rr[0]), Math.Abs(rr[2])));
        }
        return (mom, vmax);
    }

    static double[,] Ke(double L) => new double[,]
    {
        { 12 / (L * L * L), 6 / (L * L), -12 / (L * L * L), 6 / (L * L) },
        { 6 / (L * L), 4 / L, -6 / (L * L), 2 / L },
        { -12 / (L * L * L), -6 / (L * L), 12 / (L * L * L), -6 / (L * L) },
        { 6 / (L * L), 2 / L, -6 / (L * L), 4 / L },
    };

    /// <summary>Ngarkesat nyjore ekuivalente për ngarkesë lineare pa → pb (kPa) mbi gjatësinë L (m).</summary>
    static double[] Fe(double L, double pa, double pb) => new[]
    {
        L * (7 * pa + 3 * pb) / 20, L * L * (3 * pa + 2 * pb) / 60,
        L * (3 * pa + 7 * pb) / 20, -L * L * (2 * pa + 3 * pb) / 60,
    };

    static double[] Solve(double[,] a, int n)
    {
        for (int c = 0; c < n; c++)
        {
            int p = c;
            for (int r = c + 1; r < n; r++) if (Math.Abs(a[r, c]) > Math.Abs(a[p, c])) p = r;
            if (p != c) for (int k = 0; k <= n; k++) (a[c, k], a[p, k]) = (a[p, k], a[c, k]);
            double d = a[c, c];
            if (Math.Abs(d) < 1e-14) continue;
            for (int r = 0; r < n; r++)
            {
                if (r == c) continue;
                double f = a[r, c] / d;
                if (f == 0) continue;
                for (int k = c; k <= n; k++) a[r, k] -= f * a[c, k];
            }
        }
        var x = new double[n];
        for (int i = 0; i < n; i++) x[i] = Math.Abs(a[i, i]) < 1e-14 ? 0 : a[i, n] / a[i, i];
        return x;
    }

    /// <summary>
    /// Presioni i dheut (kPa) në kuotën z: K0·γ·(zg − z) + K0·q, me ujë nën thellësinë WaterDepth: dheu me γ′ = γ − 10 dhe
    /// uji 10·(zw − z). Faktorët: dheu dhe uji <paramref name="gG"/>, mbingarkesa <paramref name="gQ"/>.
    /// </summary>
    public static Func<double, double> EarthLoad(double zg, Urim r, double gG, double gQ)
    {
        double zw = r.WaterDepth >= 0 ? zg - r.WaterDepth * 1000 : double.NegativeInfinity;
        return z =>
        {
            double h = Math.Max(0, (zg - z) / 1000);
            double hw = Math.Max(0, (zw - z) / 1000);
            double soil = r.SoilK0 * (r.SoilGamma * h - 10 * hw);
            return gG * (soil + 10 * hw) + gQ * r.SoilK0 * r.Surcharge;
        };
    }

    /// <summary>
    /// Shtesa sizmike e shtytjes mbi murin e ngurtë, e njëtrajtshme në lartësi (kPa): ΔP = α·S·γ·H, me α = ag·γI / g (EC8-5 E.9).
    /// <paramref name="h"/> (mm): nga toka deri te fundi i themelit.
    /// </summary>
    public static double EarthQuake(double h, Urim r) => Math.Max(0, r.SeismicAg * r.ImportanceI * r.SoilS * r.SoilGamma * h / 1000);

    /// <summary>
    /// Një faqe e murit kundër dheut me Ø d çdo s: As e kërkuar (ULS, gjysma e 0.002·Ac, As,min), σs dhe kufiri i saj për çarjet; null kur nuk mjafton.
    /// </summary>
    static (double As, double Sig, double Max)? Face(int d, double s, double mU, double mQ, double t, double cover, int linkDia, Urim r)
    {
        double dd = t - cover - linkDia - d / 2.0, asP = Urim.Area(d) * 1000 / s, asR = Math.Max(0.001 * 1000 * t, Math.Max(AsBending(mU, dd, r), Eurocode.AsMinFlexure(1000, dd, r.Fck, r.Fyk)));
        if (asP < asR) return null; double sig = mQ > 0 ? mQ * 1e6 / (asP * 0.9 * dd) : 0, max = SigmaMax(d, s, r.CrackWidth); return sig > max ? null : (asR, sig, max);
    }

    /// <summary>
    /// Trupi i diafragmës në katet nën tokë, i njëjtë në të dy faqet: hapi i kateve lart mbahet kur një Ø më i madh mjafton (shufrat
    /// vazhdojnë drejt), përndryshe hapi i <see cref="Basement"/>. Horizontalet dendësohen sa kërkon pengimi te baza.
    /// </summary>
    public static (int Dv, double Sv, int Dh, double Sh) SoilMesh(BasementResult b, double t, int dv, double sv, int dh, double sh, double coverIn, double coverOut, int linkDia, Urim r)
    {
        bool Both(int d, double s) => Face(d, s, b.MSpan, b.MSpanQp, t, coverIn, linkDia, r) is not null && Face(d, s, b.MSupport, b.MSupportQp, t, coverOut, linkDia, r) is not null && (b.VRdc < b.VEd || SoilShear(t, d, s, coverOut, linkDia, r) >= b.VEd);
        int d0 = r.BasementDia.Append(dv).Distinct().OrderBy(x => x).FirstOrDefault(x => x >= dv && Both(x, sv)); double s0 = sv;
        if (d0 == 0) (d0, s0) = (Math.Max(dv, Math.Max(b.VIn.Dia, b.VOut.Dia)), Math.Min(sv, Math.Min(b.VIn.S, b.VOut.S)));
        double asv = Urim.Area(d0) * 1000 / s0;
        foreach (var d in r.BasementDia.Append(dh).Distinct().OrderBy(x => x).Where(x => x >= dh))
            for (double s = sh; s >= 100; s -= r.SpacingStep) if (Urim.Area(d) * 1000 / s >= HorNeed(asv, t, d, r)) return (d0, s0, d, s);
        return (d0, s0, Math.Max(dh, b.H.Dia), Math.Min(sh, b.H.S));
    }
    /// <summary>VRd,c (kN/m) e murit me Ø d çdo s nga ana e dheut.</summary>
    public static double SoilShear(double t, double d, double s, double coverOut, int linkDia, Urim r) => VRdc(t - coverOut - linkDia - d / 2, Urim.Area(d) * 1000 / s, r.Fck);
    /// <summary>As (mm²/m) që shtytja e dheut kërkon në çdo faqe të rrjetës simetrike Ø d çdo s: ULS, minimumi dhe çarjet, faqja më e ngarkuar.</summary>
    public static double SoilNeed(BasementResult b, double t, double d, double s, double coverIn, double coverOut, int linkDia, Urim r)
    {
        double One(double mU, double mQ, double c) { double dd = t - c - linkDia - d / 2; return Math.Max(Math.Max(AsBending(mU, dd, r), Eurocode.AsMinFlexure(1000, dd, r.Fck, r.Fyk)), mQ * 1e6 / (0.9 * dd * SigmaMax(d, s, r.CrackWidth))); }
        return Math.Max(One(b.MSpan, b.MSpanQp, coverIn), One(b.MSupport, b.MSupportQp, coverOut));
    }
    static double HorNeed(double asv, double t, int d, Urim r) => Math.Max(Math.Max(0.25 * asv, 0.0005 * 1000 * t), AsRestraint(t, d, r));

    /// <summary>
    /// Murri i bazamentit: momentet nga shtytja e dheut (ULS 1.35/1.50, pothuajse i përhershëm 1.0/0.3), hekuri në të dy
    /// faqet, kontrolli i çarjeve (Tab. 7.2N/7.3N), prerja dhe hekuri horizontal kundër pengimit.
    /// <paramref name="supports"/>: kuotat e radierit dhe të soletave (mm), nga poshtë lart; <paramref name="zg"/>: toka.
    /// </summary>
    /// <param name="zf">Fundi i themelit: lartësia e kutisë së futur në tokë, për shtytjen sizmike.</param>
    public static BasementResult Basement(double t, IReadOnlyList<double> supports, double zg, Urim r, double coverIn, double coverOut, int linkDia, double zf = double.NaN)
    {
        double dp = r.SoilSeismic && r.SeismicAg > 0 ? EarthQuake(zg - (double.IsNaN(zf) ? supports[0] : Math.Min(zf, supports[0])), r) : 0; var still = EarthLoad(zg, r, 1.0, 0.3); var siz = ContinuousBeam(supports, z => still(z) + dp);
        var uls = ContinuousBeam(supports, EarthLoad(zg, r, 1.35, 1.5));
        var qp = ContinuousBeam(supports, EarthLoad(zg, r, 1.0, 0.3));
        double mSp = Math.Max(0, uls.Moments.Max(x => x.M)), mSu = Math.Max(0, -uls.Moments.Min(x => x.M)); bool quake = false;
        if (dp > 0) { double a = Math.Max(0, siz.Moments.Max(x => x.M)), b = Math.Max(0, -siz.Moments.Min(x => x.M)); quake = a > mSp || b > mSu; mSp = Math.Max(mSp, a); mSu = Math.Max(mSu, b); }
        double qSp = Math.Max(0, qp.Moments.Max(x => x.M)), qSu = Math.Max(0, -qp.Moments.Min(x => x.M));
        // vertikalet: zgjedh Ø dhe hapin më të lehtë që plotëson ULS, minimumin dhe çarjet
        // EC2 6.2.1(8): për ngarkesë të shpërndarë prerja kontrollohet në largësinë d nga faqja e mbështetjes
        double pBase = EarthLoad(zg, r, 1.35, 1.5)(supports[0]);
        double Shear(double dd) { double v = Math.Max(0, uls.VMax - pBase * dd / 1000); return dp > 0 ? Math.Max(v, siz.VMax - (still(supports[0]) + dp) * dd / 1000) : v; }
        (int Dia, double S, double As, double Sig, double SigMax) Pick(double mU, double mQ, double cover, bool shear = false)
        {
            (int, double, double, double, double) best = default; double bestW = double.MaxValue;
            foreach (var d in r.BasementDia)
                for (double s = Math.Min(r.WallBodySpacing, BodyMax(t, r.Class, d)); s >= 100; s -= r.SpacingStep)
                {
                    double asP = Urim.Area(d) * 1000 / s; if (Face(d, s, mU, mQ, t, cover, linkDia, r) is not { } fc) continue; var (asR, sig, sMax) = fc;
                    // faqja nga dheu: shufrat më të dendura rritin edhe VRd,c, që muri të mos ketë nevojë për stafa prerjeje
                    if (shear && t - cover - linkDia - d / 2.0 is var dv && VRdc(dv, asP, r.Fck) < Shear(dv)) continue;
                    double w = asP * (1 + d / 200.0);   // pesha, me pak preferencë për Ø më të vogël
                    if (w < bestW) { bestW = w; best = (d, s, asR, sig, sMax); }
                    break;
                }
            if (bestW == double.MaxValue)
            {
                if (shear) return Pick(mU, mQ, cover);
                int d = r.BasementDia.Max(); double dd = t - cover - linkDia - d / 2.0;
                return (d, 100, AsBending(mU, dd, r), mQ * 1e6 / (Urim.Area(d) * 10000 * 0.9 * dd), SigmaMax(d, 100, r.CrackWidth));
            }
            return best;
        }
        var vin = Pick(mSp, qSp, coverIn);
        var vout = Pick(mSu, qSu, coverOut, true);
        // horizontalet: max(25% Asv, 0.001Ac/2) dhe pengimi te baza
        double asv = Math.Max(Urim.Area(vin.Dia) * 1000 / vin.S, Urim.Area(vout.Dia) * 1000 / vout.S);
        (int Dia, double S) hbest = (r.WallBodyDia, 100); double hw = double.MaxValue; double hCrack = 0;
        foreach (var d in r.BasementDia)
        {
            double need = HorNeed(asv, t, d, r);
            for (double s = Math.Min(r.WallBodySpacing, BodyMax(t, r.Class, d)); s >= 100; s -= r.SpacingStep)
            {
                double asP = Urim.Area(d) * 1000 / s;
                if (asP < need) continue;
                double w = asP * (1 + d / 200.0);
                if (w < hw) { hw = w; hbest = (d, s); hCrack = AsRestraint(t, d, r); }
                break;
            }
        }
        double dOut = t - coverOut - linkDia - vout.Dia / 2.0;
        double vEd = Shear(dOut);
        return new BasementResult
        {
            MSpan = mSp, MSupport = mSu, VEd = vEd, MSpanQp = qSp, MSupportQp = qSu,
            PBase = pBase, PQuake = dp, QuakeRules = quake,
            AsIn = vin.As, AsOut = vout.As, VIn = (vin.Dia, vin.S), VOut = (vout.Dia, vout.S), H = hbest,
            SigmaIn = vin.Sig, SigmaOut = vout.Sig, SigmaMaxIn = vin.SigMax, SigmaMaxOut = vout.SigMax,
            VRdc = VRdc(dOut, Urim.Area(vout.Dia) * 1000 / vout.S, r.Fck), AsHCrack = hCrack,
            Scheme = $"{supports.Count - 1} hapësir{(supports.Count - 1 == 1 ? "ë" : "a")}, baza e ngulitur, soletat mbështetje",
        };
    }
}
