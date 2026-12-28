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
    /// <summary>Lartësia e dheut që muri mban si konsol mbi mbështetjen e fundit (mm); 0 kur soleta e mban lart.</summary>
    public double Free { get; init; }
    /// <summary>Momenti horizontal (kNm/m) ku muri mbahet anash, ndërmjet dy mureve tërthorë, sepse s'ka soletë; 0 përndryshe.</summary>
    public double MAcross { get; init; }
    /// <summary>Katet nën tokë me trashësinë dhe forcat e tyre: hekuri kontrollohet në secilin.</summary>
    public IReadOnlyList<SoilPart> Parts { get; init; } = Array.Empty<SoilPart>();
    public SoilPart? PartAt(double z0) => Parts.FirstOrDefault(q => Math.Abs(q.Z0 - z0) < 1);
}

/// <summary>Një kat i murit kundër dheut: kuotat (mm), trashësia dhe forcat për 1 m gjatësi (kNm/m, kN/m).</summary>
public sealed record SoilPart(double Z0, double Z1, double T)
{
    public double MSpan { get; init; }
    public double MSupport { get; init; }
    public double MSpanQp { get; init; }
    public double MSupportQp { get; init; }
    /// <summary>Prerja ULS në largësinë d (e hekurit të zgjedhur) nga mbështetja më e ngarkuar e katit.</summary>
    public double VEd { get; init; }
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
    { var b = Beam(supports, load, perSpan); return (b.M, b.V.Max(x => Math.Max(Math.Abs(x.Va), Math.Abs(x.Vb)))); }

    /// <summary>Momentet në nyje dhe prerja te fundet e çdo elementi të trarit vertikal.</summary>
    sealed record Strip(List<(double Z, double M)> M, List<(double Za, double Va, double Zb, double Vb)> V)
    {
        /// <summary>|V| (kN/m) në kuotën z.</summary>
        public double At(double z) { var e = V.OrderBy(x => z >= x.Za && z <= x.Zb ? 0 : Math.Min(Math.Abs(z - x.Za), Math.Abs(z - x.Zb))).First(); return Math.Abs(e.Va + (e.Vb - e.Va) * Math.Clamp((z - e.Za) / (e.Zb - e.Za), 0, 1)); }
    }

    /// <param name="free">Kuota e fundit nuk është mbështetje: maja e lirë.</param>
    /// <param name="cuts">Kuota të tjera ku duhet nyje: ku ndryshon trashësia, toka.</param>
    /// <param name="ei">Ngurtësia (relative) e murit në kuotën z.</param>
    static Strip Beam(IReadOnlyList<double> supports, Func<double, double> load, int perSpan = 12, bool free = false, IEnumerable<double>? cuts = null, Func<double, double>? ei = null)
    {
        var marks = supports.Concat((cuts ?? Array.Empty<double>()).Where(z => z > supports[0] + 1 && z < supports[^1] - 1 && supports.All(q => Math.Abs(q - z) > 1))).Distinct().OrderBy(z => z).ToList();
        var zs = new List<double>();
        for (int i = 0; i + 1 < marks.Count; i++)
            for (int j = 0; j < perSpan; j++) zs.Add(marks[i] + (marks[i + 1] - marks[i]) * j / perSpan);
        zs.Add(marks[^1]);
        int n = zs.Count, dof = 2 * n;
        var K = new double[dof, dof];
        var F = new double[dof];
        var elems = new List<(int A, double L, double Pa, double Pb, double E)>();
        for (int e = 0; e + 1 < n; e++)
        {
            double L = (zs[e + 1] - zs[e]) / 1000.0;  // m
            // brenda elementit: te toka ngarkesa bie në zero me kërcim
            double pa = load(zs[e] + 0.01), pb = load(zs[e + 1] - 0.01), E = ei?.Invoke((zs[e] + zs[e + 1]) / 2) ?? 1;
            elems.Add((e, L, pa, pb, E));
            var k = Ke(L);
            int[] ix = { 2 * e, 2 * e + 1, 2 * e + 2, 2 * e + 3 };
            for (int a = 0; a < 4; a++) for (int b = 0; b < 4; b++) K[ix[a], ix[b]] += E * k[a, b];
            var f = Fe(L, pa, pb);
            for (int a = 0; a < 4; a++) F[ix[a]] += f[a];
        }
        var fixedDof = new HashSet<int>();
        foreach (var zsup in free ? supports.Take(supports.Count - 1) : supports)
        {
            int i = zs.FindIndex(z => Math.Abs(z - zsup) < 1e-6);
            fixedDof.Add(2 * i);
        }
        fixedDof.Add(1); // baza e ngulitur
        var open = Enumerable.Range(0, dof).Where(d => !fixedDof.Contains(d)).ToArray();
        int m = open.Length;
        var A = new double[m, m + 1];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < m; j++) A[i, j] = K[open[i], open[j]];
            A[i, m] = F[open[i]];
        }
        var x = Solve(A, m);
        var u = new double[dof];
        for (int i = 0; i < m; i++) u[open[i]] = x[i];
        var mom = new List<(double, double)>(); var shear = new List<(double, double, double, double)>();
        foreach (var (a, L, pa, pb, E) in elems)
        {
            var k = Ke(L); var f = Fe(L, pa, pb);
            var ue = new[] { u[2 * a], u[2 * a + 1], u[2 * a + 2], u[2 * a + 3] };
            var rr = new double[4];
            for (int i = 0; i < 4; i++) { double s = -f[i]; for (int j = 0; j < 4; j++) s += E * k[i, j] * ue[j]; rr[i] = s; }
            mom.Add((zs[a], rr[1]));
            if (a == elems.Count - 1) mom.Add((zs[a + 1], -rr[3]));
            shear.Add((zs[a], rr[0], zs[a + 1], -rr[2]));
        }
        return new Strip(mom, shear);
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
    /// uji 10·(zw − z). Faktorët: dheu dhe uji <paramref name="gG"/>, mbingarkesa <paramref name="gQ"/>. Mbi tokë zero.
    /// </summary>
    public static Func<double, double> EarthLoad(double zg, Urim r, double gG, double gQ)
    {
        double zw = r.WaterDepth >= 0 ? zg - r.WaterDepth * 1000 : double.NegativeInfinity;
        return z =>
        {
            if (z > zg + 0.1) return 0;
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
    /// Trupi i diafragmës në një kat nën tokë, i njëjtë në të dy faqet: hapi i kateve lart mbahet kur një Ø më i madh mjafton (shufrat
    /// vazhdojnë drejt), përndryshe hapi i <see cref="BasementResult.VOut"/>.
    /// Horizontalet dendësohen sa kërkon pengimi te baza dhe, ku s'ka soletë, momenti anash.
    /// </summary>
    public static (int Dv, double Sv, int Dh, double Sh) SoilMesh(BasementResult b, SoilPart q, int dv, double sv, int dh, double sh, double coverIn, double coverOut, int linkDia, Urim r)
    {
        double t = q.T; bool Bend(int d, double s) => Face(d, s, q.MSpan, q.MSpanQp, t, coverIn, linkDia, r) is not null && Face(d, s, q.MSupport, q.MSupportQp, t, coverOut, linkDia, r) is not null;
        bool Both(int d, double s) => Bend(d, s) && (b.VRdc < b.VEd || SoilShear(t, d, s, coverOut, linkDia, r) >= q.VEd);
        var all = r.BasementDia.Append(dv).Distinct().OrderBy(x => x).Where(x => x >= dv).ToList(); int d0 = all.FirstOrDefault(x => Both(x, sv)); double s0 = sv;
        if (d0 == 0) (d0, s0) = (Math.Max(dv, Math.Max(b.VIn.Dia, b.VOut.Dia)), Math.Min(sv, Math.Min(b.VIn.S, b.VOut.S)));
        double asv = Urim.Area(d0) * 1000 / s0;
        foreach (var d in r.BasementDia.Append(dh).Concat(Thick).Distinct().OrderBy(x => x).Where(x => x >= dh))
            for (double s = sh; s >= 100; s -= r.SpacingStep) if (Urim.Area(d) * 1000 / s >= HorNeed(asv, t, d, r) && Anash(b.MAcross, t, d, s, coverOut + linkDia + d0, r)) return (d0, s0, d, s);
        return (d0, s0, Math.Max(dh, b.H.Dia), Math.Min(sh, b.H.S));
    }
    /// <summary>Ø që shtohen vetëm kur ata të rregullit nuk mjaftojnë edhe çdo 10 cm (muri konsol pa soletë lart).</summary>
    static readonly int[] Thick = { 20, 25 };
    /// <summary>A e mban horizontalja Ø d çdo s momentin anash, në çdo faqe.</summary>
    static bool Anash(double m, double t, int d, double s, double cover, Urim r) => m <= 0 || Urim.Area(d) * 1000 / s >= AsBending(m, t - cover - d / 2.0, r);
    /// <summary>VRd,c (kN/m) e murit me Ø d çdo s nga ana e dheut.</summary>
    public static double SoilShear(double t, double d, double s, double coverOut, int linkDia, Urim r) => VRdc(t - coverOut - linkDia - d / 2, Urim.Area(d) * 1000 / s, r.Fck);
    /// <summary>As (mm²/m) që shtytja e dheut kërkon në një faqe me Ø d çdo s: ULS, minimumi dhe çarjet.</summary>
    public static double FaceNeed(double mU, double mQ, double t, double d, double s, double cover, int linkDia, Urim r)
    { double dd = t - cover - linkDia - d / 2; return Math.Max(Math.Max(AsBending(mU, dd, r), Eurocode.AsMinFlexure(1000, dd, r.Fck, r.Fyk)), mQ * 1e6 / (0.9 * dd * SigmaMax(d, s, r.CrackWidth))); }
    /// <summary>As (mm²/m) që shtytja e dheut kërkon në çdo faqe të rrjetës simetrike Ø d çdo s: faqja më e ngarkuar.</summary>
    public static double SoilNeed(SoilPart q, double d, double s, double coverIn, double coverOut, int linkDia, Urim r) =>
        Math.Max(FaceNeed(q.MSpan, q.MSpanQp, q.T, d, s, coverIn, linkDia, r), FaceNeed(q.MSupport, q.MSupportQp, q.T, d, s, coverOut, linkDia, r));
    static double HorNeed(double asv, double t, int d, Urim r) => Math.Max(Math.Max(0.25 * asv, 0.0005 * 1000 * t), AsRestraint(t, d, r));

    /// <summary>Muri i bazamentit me një trashësi, i mbajtur nga soletat në kuotat <paramref name="supports"/>.</summary>
    public static BasementResult Basement(double t, IReadOnlyList<double> supports, double zg, Urim r, double coverIn, double coverOut, int linkDia, double zf = double.NaN) =>
        Basement(new[] { new SoilPart(supports[0], supports[^1], t) }, new[] { (supports.ToList(), false) }, zg, r, coverIn, coverOut, linkDia, zf);

    /// <summary>
    /// Muri i bazamentit: momentet nga shtytja e dheut (ULS 1.35/1.50, pothuajse i përhershëm 1.0/0.3), hekuri në të dy
    /// faqet, kontrolli i çarjeve (Tab. 7.2N/7.3N), prerja dhe hekuri horizontal kundër pengimit. Rrjeta është një për tërë murin dhe e mban
    /// momentin në çdo kat me trashësinë e vet; ku maja s'ka soletë, muri punon konsol.
    /// </summary>
    /// <param name="parts">Katet nën tokë me trashësitë e tyre, nga poshtë.</param>
    /// <param name="props">Skemat e mbështetjes përgjatë murit (<see cref="Analysis.WallStack.Props"/>): merret mbështjellësja.</param>
    /// <param name="zg">Toka (mm).</param>
    /// <param name="zf">Fundi i themelit: lartësia e kutisë së futur në tokë, për shtytjen sizmike.</param>
    /// <param name="across">Pjesët e mbajtura horizontalisht: gjatësia dhe kuota e poshtme.</param>
    /// <param name="both">Ana e dheut nuk dihet: i njëjti hekur në të dy faqet.</param>
    public static BasementResult Basement(IReadOnlyList<SoilPart> parts, IReadOnlyList<(List<double> Z, bool Free)> props, double zg, Urim r, double coverIn, double coverOut, int linkDia, double zf = double.NaN, IEnumerable<(double L, double Z)>? across = null, bool both = false)
    {
        double z0 = props[0].Z[0], dp = r.SoilSeismic && r.SeismicAg > 0 ? EarthQuake(zg - (double.IsNaN(zf) ? z0 : Math.Min(zf, z0)), r) : 0;
        Func<double, double> lu = EarthLoad(zg, r, 1.35, 1.5), still = EarthLoad(zg, r, 1.0, 0.3), le = z => z > zg + 0.1 ? 0 : still(z) + dp;
        var cuts = parts.Select(q => q.Z1).Append(zg).ToList(); double t0 = parts[0].T; double Ei(double z) => Math.Pow((parts.FirstOrDefault(q => z >= q.Z0 && z <= q.Z1) ?? parts[^1]).T / t0, 3);
        // për çdo skemë: ULS, tërmeti dhe pothuajse i përhershëm
        var runs = props.Select(x => (x.Z, x.Free, U: Beam(x.Z, lu, 12, x.Free, cuts, Ei), E: dp > 0 ? Beam(x.Z, le, 12, x.Free, cuts, Ei) : null, Q: Beam(x.Z, still, 12, x.Free, cuts, Ei))).ToList();
        double Env(SoilPart q, Func<(List<double> Z, bool Free, Strip U, Strip? E, Strip Q), Strip?> of, int sg) => runs.Select(of).OfType<Strip>().SelectMany(b => b.M).Where(m => m.Z >= q.Z0 - 1 && m.Z <= q.Z1 + 1).Select(m => sg * m.M).DefaultIfEmpty(0).Max() is > 0 and var v ? v : 0;
        bool quake = parts.Any(q => Env(q, x => x.E, 1) > Env(q, x => x.U, 1) || Env(q, x => x.E, -1) > Env(q, x => x.U, -1));
        var ps = parts.Select(q =>
        {
            double sp = Math.Max(Env(q, x => x.U, 1), Env(q, x => x.E, 1)), su = Math.Max(Env(q, x => x.U, -1), Env(q, x => x.E, -1)), qp = Env(q, x => x.Q, 1), qu = Env(q, x => x.Q, -1);
            return both ? q with { MSpan = Math.Max(sp, su), MSupport = Math.Max(sp, su), MSpanQp = Math.Max(qp, qu), MSupportQp = Math.Max(qp, qu) } : q with { MSpan = sp, MSupport = su, MSpanQp = qp, MSupportQp = qu };
        }).ToList();
        // EC2 6.2.1(8): për ngarkesë të shpërndarë prerja kontrollohet në largësinë d nga mbështetja, mbi dhe nën çdo mbështetje të katit
        // hapësira nën 4d (rampa pranë themelit) e çon forcën drejt te mbështetja me diagonale betoni (6.2.2(6)): nuk është prerje përkuljeje
        double Shear(SoilPart q, double dd) => runs.SelectMany(x => Enumerable.Range(0, x.Z.Count - 1).Where(i => x.Z[i + 1] - x.Z[i] >= 4 * dd)
            .SelectMany(i => x.Free && i == x.Z.Count - 2 ? new[] { x.Z[i] + dd } : new[] { x.Z[i] + dd, x.Z[i + 1] - dd }).Where(z => z > q.Z0 && z < q.Z1)
            .SelectMany(z => new[] { x.U, x.E }.OfType<Strip>().Select(b => b.At(z)))).DefaultIfEmpty(0).Max();
        double tMin = parts.Min(q => q.T), dIn = both ? coverOut : coverIn;
        // vertikalet: zgjedh Ø dhe hapin më të lehtë që plotëson ULS, minimumin dhe çarjet në çdo kat
        (int Dia, double S)? Pick(IEnumerable<int> dias, bool outer, bool shear)
        {
            (int, double)? best = null; double bestW = double.MaxValue;
            foreach (var d in dias)
                for (double s = Math.Min(r.WallBodySpacing, BodyMax(tMin, r.Class, d)); s >= 100; s -= r.SpacingStep)
                {
                    double asP = Urim.Area(d) * 1000 / s; if (ps.Any(q => Face(d, s, outer ? q.MSupport : q.MSpan, outer ? q.MSupportQp : q.MSpanQp, q.T, outer ? coverOut : dIn, linkDia, r) is null)) continue;
                    // faqja nga dheu: shufrat më të dendura rritin edhe VRd,c, që muri të mos ketë nevojë për stafa prerjeje
                    if (shear && ps.Any(q => q.T - coverOut - linkDia - d / 2.0 is var dv && VRdc(dv, asP, r.Fck) < Shear(q, dv))) continue;
                    double w = asP * (1 + d / 200.0);   // pesha, me pak preferencë për Ø më të vogël
                    if (w < bestW) { bestW = w; best = (d, s); }
                    break;
                }
            return best;
        }
        var vout = Pick(r.BasementDia, true, true) ?? Pick(r.BasementDia, true, false) ?? Pick(Thick, true, true) ?? Pick(Thick, true, false) ?? (Thick[^1], 100);
        var vin = both ? vout : Pick(r.BasementDia, false, false) ?? Pick(Thick, false, false) ?? (Thick[^1], 100);
        // horizontalet: max(25% Asv, 0.001Ac/2), pengimi te baza dhe momenti anash ku s'ka soletë
        double asv = Math.Max(Urim.Area(vin.Dia) * 1000 / vin.S, Urim.Area(vout.Dia) * 1000 / vout.S), ma = (across ?? Array.Empty<(double, double)>()).Select(x => Math.Max(lu(x.Z), le(x.Z)) * x.L * x.L / 12e6).DefaultIfEmpty(0).Max();
        (int Dia, double S) hbest = (r.WallBodyDia, 100); double hw = double.MaxValue; double hCrack = 0;
        foreach (var dias in new[] { r.BasementDia, Thick })
            foreach (var d in hw < double.MaxValue ? Array.Empty<int>() : dias)
            {
                double need = ps.Max(q => HorNeed(asv, q.T, d, r));
                for (double s = Math.Min(r.WallBodySpacing, BodyMax(tMin, r.Class, d)); s >= 100; s -= r.SpacingStep)
                {
                    double asP = Urim.Area(d) * 1000 / s;
                    if (asP < need || !Anash(ma, tMin, d, s, coverOut + linkDia + vout.Dia, r)) continue;
                    double w = asP * (1 + d / 200.0);
                    if (w < hw) { hw = w; hbest = (d, s); hCrack = ps.Max(q => AsRestraint(q.T, d, r)); }
                    break;
                }
            }
        double Out(SoilPart q) => q.T - coverOut - linkDia - vout.Dia / 2.0;
        ps = ps.Select(q => q with { VEd = Shear(q, Out(q)) }).ToList();
        var gv = ps.MaxBy(q => q.VEd / VRdc(Out(q), Urim.Area(vout.Dia) * 1000 / vout.S, r.Fck))!; double free = props.Max(x => x.Free ? x.Z[^1] - x.Z[^2] : 0); int spans = props.Max(x => x.Z.Count - (x.Free ? 2 : 1));
        // hekuri i kërkuar dhe sforcimi te kati që i përcakton
        (double As, double Sig, double Max) At((int Dia, double S) v, bool outer) => ps.Select(q =>
        {
            double c = outer ? coverOut : dIn, dd = q.T - c - linkDia - v.Dia / 2.0, mU = outer ? q.MSupport : q.MSpan, mQ = outer ? q.MSupportQp : q.MSpanQp;
            return Face(v.Dia, v.S, mU, mQ, q.T, c, linkDia, r) ?? (AsBending(mU, dd, r), mQ * 1e6 / (Urim.Area(v.Dia) * 1000 / v.S * 0.9 * dd), SigmaMax(v.Dia, v.S, r.CrackWidth));
        }).MaxBy(x => x.Item1);
        var fi = At(vin, false); var fo = At(vout, true);
        return new BasementResult
        {
            MSpan = ps.Max(q => q.MSpan), MSupport = ps.Max(q => q.MSupport), VEd = gv.VEd, MSpanQp = ps.Max(q => q.MSpanQp), MSupportQp = ps.Max(q => q.MSupportQp),
            PBase = lu(z0), PQuake = dp, QuakeRules = quake, Parts = ps, Free = free, MAcross = ma,
            AsIn = fi.As, AsOut = fo.As, VIn = vin, VOut = vout, H = hbest,
            SigmaIn = fi.Sig, SigmaOut = fo.Sig, SigmaMaxIn = fi.Max, SigmaMaxOut = fo.Max,
            VRdc = VRdc(Out(gv), Urim.Area(vout.Dia) * 1000 / vout.S, r.Fck), AsHCrack = hCrack,
            Scheme = (spans > 0 ? $"{spans} hapësir{(spans == 1 ? "ë" : "a")}, " : "") + "baza e ngulitur, " + (spans > 0 ? "soletat mbështetje" : "pa soletë") + (free > 0 ? $", maja e lirë {free / 1000:0.00} m (konsol)" : ""),
        };
    }
}
