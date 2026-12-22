namespace Vk.Core.Rules;

/// <summary>
/// Konsola e kolonës sipas EC2 6.5 (modelet me shufra e lidhëse) dhe Aneksit J.3 (fig. J.5, J.6):
///  - z0: krahu ndërmjet lidhjes (shufrat lart) dhe nyjës së shtypur CCC te faqja e kolonës (fundi i konsolës).
///    Nyja ka thellësinë x me σ = ν'·fcd (EC2 6.5.4(4)a, k1 = 1.0) dhe z0 = d − x/2:
///    z0 = (d + √(d² − 2M/(bc·ν'fcd)))/2, M = FEd·ac + HEd·aH; kufizohet z0 ≤ 0.9·d (në anën e sigurisë).
///  - shtylla: 1.0 ≤ tanθ = z0/ac ≤ 2.5 (EC2 J.3(1)); kur tanθ &gt; 2.5 merret ac,ef = z0/2.5.
///  - lidhja: Ftd = FEd·ac/z0 + HEd·(1 + aH/z0) (momenti rreth nyjës së poshtme), As,main = Ftd/fyd.
///    Pa As,min të veçantë: EC2 J.3 nuk jep minimum për konsolat.
///  - nyja nën pllakë CCT: σ = FEd/(a·b) ≤ k2·ν'·fcd, k2 = 0.85 (EC2 6.5.4(4)b).
///  - lidhëset: ac ≤ 0.5hc → horizontale të mbyllura ΣAs,lnk ≥ k1·As,main, k1 = 0.25 (J.3(2));
///    ac &gt; 0.5hc dhe FEd &gt; VRd,c → vertikale të mbyllura ΣAs,lnk ≥ k2·FEd/fyd, k2 = 0.5 (J.3(3)).
///  - ankorimi (J.3(4)): në kolonë deri te faqja e largët, lbd matet nga shufrat vertikale të faqes së afërt;
///    në konsol me lak horizontal (U në plan), laku fillon jashtë pllakës.
/// </summary>
public static class CorbelDesign
{
    /// <summary>EC2 J.3(2): vlera e rekomanduar k1.</summary>
    public const double K1 = 0.25;
    /// <summary>EC2 J.3(3): vlera e rekomanduar k2.</summary>
    public const double K2 = 0.5;
    /// <summary>EC2 6.5.4(4)b: nyja CCT.</summary>
    public const double KCct = 0.85;
    /// <summary>Diametrat e lidhjes kryesore (lak), sipas radhës së preferencës (pak diametra, si trarët).</summary>
    public static readonly int[] TieDia = { 16, 20 };
    /// <summary>Hapi maksimal i lidhëseve horizontale brenda 2/3·d (praktikë).</summary>
    public const double LinkMaxSpacing = 150;

    /// <summary>Gjeometria e faqes në koordinatat lokale të kolonës (origjina te boshti).</summary>
    public sealed record Frame(P2 N, P2 T, double Face, double Back, double Tc, double ColWidth)
    {
        /// <summary>Pika lokale (x, y) nga largësia sipas normales u dhe sipas faqes v.</summary>
        public P2 At(double u, double v) => N * u + T * v;
        public double Depth => Face - Back;
    }

    public static Frame FrameOf(Section sec, Corbel c)
    {
        var n = c.Normal; var t = n.Perp;
        double f = sec.Outline.Max(q => q.Dot(n)), b = sec.Outline.Min(q => q.Dot(n));
        double t1 = sec.Outline.Max(q => q.Dot(t)), t0 = sec.Outline.Min(q => q.Dot(t));
        return new Frame(n, t, f, b, (t0 + t1) / 2, t1 - t0);
    }

    public sealed record Result
    {
        public Corbel C { get; init; } = null!;
        public double Bc { get; init; }
        public double Hc { get; init; }
        public double Ho { get; init; }
        public double Lc { get; init; }
        public double Ac { get; init; }
        /// <summary>ac i përdorur për lidhjen (≥ z0/2.5, EC2 J.3(1)).</summary>
        public double AcEff { get; init; }
        public double FEd { get; init; }
        public double HEd { get; init; }
        public int Dia { get; init; }
        public int LinkDia { get; init; }
        /// <summary>Lartësia efektive d dhe largësia e lidhjes nga sipërfaqja aH = hc − d (mm).</summary>
        public double D { get; init; }
        public double AH { get; init; }
        /// <summary>z0 sipas nyjës CCC (pa kufirin 0.9d) dhe z0 i përdorur.</summary>
        public double ZNode { get; init; }
        public double Z0 { get; init; }
        public double TanTheta { get; init; }
        public double Ftd { get; init; }
        public double AsReq { get; init; }
        /// <summary>Forca e shtypjes horizontale te nyja e poshtme C = Ftd − HEd (kN) dhe thellësia e saj x = 2(d − z0).</summary>
        public double C0 { get; init; }
        public double X { get; init; }
        public double SigmaNode { get; init; }
        public double SigmaNodeRd { get; init; }
        public double PlateA { get; init; }
        public double PlateB { get; init; }
        public double SigmaPlate { get; init; }
        public double SigmaPlateRd { get; init; }
        /// <summary>ac ≤ 0.5hc → lidhëse horizontale (J.3(2)); përndryshe vertikale kur FEd &gt; VRd,c (J.3(3)).</summary>
        public bool Horizontal { get; init; }
        public double VRdc { get; init; }
        public bool NeedVertical => !Horizontal && FEd > VRdc;
        /// <summary>Lidhja nga shufrat vertikale të faqes së afërt deri te skaji në faqen e largët (mm).</summary>
        public double LStraight { get; init; }
        public double LbdStraight { get; init; }
        public double LbdBent { get; init; }
        /// <summary>Krahu poshtë në faqen e largët (0 = drejt): lbd me kthesë − pjesa e drejtë, ≥ 10Ø.</summary>
        public double DownLeg { get; init; }
        public double Fyd { get; init; }
        public double LinkNeed(double asMainProv) => Horizontal ? K1 * asMainProv : NeedVertical ? K2 * FEd * 1000 / Fyd : 0;
    }

    /// <summary>
    /// Llogaritja për një Ø të dhënë të lidhjes. dl = Ø i lidhëseve, dst = Ø i stafave të kolonës, dbL = Ø i shufrave
    /// gjatësore të kolonës (për vendin e shufrave të faqes së afërt).
    /// </summary>
    public static Result Design(Corbel c, Section sec, double cover, Urim r, int dia, int dl, int dst, double dbL)
    {
        var fr = FrameOf(sec, c);
        double bc = c.Width > 0 ? c.Width : fr.ColWidth;
        double hc = c.Depth, lc = c.Length, ac = c.LoadAt;
        bool horizontal = ac <= 0.5 * hc;
        // lidhja lart, nën mbulesën (dhe nën shiritin e sipërm të lidhëseve vertikale kur ka)
        double aH = cover + (horizontal ? 0 : dl) + dia / 2.0;
        double d = hc - aH;
        double fcd = r.Fcd, fyd = r.Fyd, nu = 1 - r.Fck / 250;
        double sNode = 1.0 * nu * fcd;
        double fEd = c.FEd, hEd = c.HEdEff;
        // z0 nga nyja CCC: z0² − d·z0 + M/(2·bc·σ) = 0
        double M = fEd * 1000 * Math.Max(ac, 0) + hEd * 1000 * aH;
        double disc = d * d - 2 * M / (bc * sNode);
        double zNode = disc >= 0 ? (d + Math.Sqrt(disc)) / 2 : d / 2;
        double z0 = Math.Min(zNode, 0.9 * d);
        double acEff = Math.Max(ac, z0 / 2.5);
        double tan = ac > 0 ? z0 / ac : double.PositiveInfinity;
        double ftd = fEd * acEff / z0 + hEd * (1 + aH / z0);       // kN
        double asReq = ftd * 1000 / fyd;
        double c0 = ftd - hEd;
        double x = 2 * (d - z0);
        double sigNode = x > 0 ? c0 * 1000 / (bc * x) : double.PositiveInfinity;
        double pa = c.PlateL, pb = c.PlateWidth > 0 ? c.PlateWidth : bc;
        double sigPlate = fEd * 1000 / (pa * pb);
        // EC2 6.2.2(1): VRd,c pa armaturë tërthore (pa rritjen β të 6.2.2(6) – në anën e sigurisë për kërkesën e lidhëseve)
        double k = Math.Min(2, 1 + Math.Sqrt(200 / d));
        double rho = Math.Min(0.02, asReq / (bc * d));
        double vmin = 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(r.Fck);
        double vrdc = Math.Max(0.18 / Eurocode.GammaC * k * Math.Pow(100 * rho * r.Fck, 1.0 / 3), vmin) * bc * d / 1000;
        // ankorimi në kolonë: nga shufrat vertikale të faqes së afërt te skaji (brenda stafës së faqes së largët)
        double uNear = fr.Face - (cover + dst + dbL / 2);
        double uFar = fr.Back + cover + dst + dia / 2.0;
        double ls = uNear - uFar;
        double lbS = Num.Up(Eurocode.Anchorage(dia, r.Fck, r.Fyk, bent: false), 10);
        double lbB = r.Anchorage(dia);
        double down = ls >= lbS ? 0 : Num.Up(Math.Max(lbB - ls, 10 * dia), r.LengthStep);
        return new Result
        {
            C = c, Bc = bc, Hc = hc, Ho = c.Ho, Lc = lc, Ac = ac, AcEff = acEff, FEd = fEd, HEd = hEd, Dia = dia, LinkDia = dl,
            D = d, AH = aH, ZNode = zNode, Z0 = z0, TanTheta = tan, Ftd = ftd, AsReq = asReq, C0 = c0, X = x,
            SigmaNode = sigNode, SigmaNodeRd = sNode, PlateA = pa, PlateB = pb, SigmaPlate = sigPlate, SigmaPlateRd = KCct * nu * fcd,
            Horizontal = horizontal, VRdc = vrdc, LStraight = ls, LbdStraight = lbS, LbdBent = lbB, DownLeg = down, Fyd = fyd,
        };
    }

    /// <summary>Gjerësia e lirë për krahët e lakëve (qendër–qendër e krahëve skajorë).</summary>
    public static double LegWidth(Result d, double cover) => d.Bc - 2 * (cover + d.LinkDia) - d.Dia;

    /// <summary>Hapi minimal qendër–qendër i krahëve: laku (mandrina 4Ø/7Ø + Ø) dhe hapësira e lirë (EC2 8.2).</summary>
    public static double MinLegSpacing(int dia, Urim r) => Math.Max(Eurocode.Mandrel(dia) + dia, dia + Math.Max(dia, r.MinClearSpacing));

    /// <summary>
    /// Vendet e krahëve sipas faqes (koordinata t, qendra tc): të baraslarguar ndërmjet skajeve; krahu që bie mbi një
    /// shufër të kolonës (krahët kalojnë nëpër gjithë kolonën) zhvendoset pranë saj, nga mesi i konsolës.
    /// Null kur pas zhvendosjes krahët s'kanë hapin minimal.
    /// </summary>
    public static List<double>? Legs(Result d, int loops, double cover, double tc, IEnumerable<double> colBarsT, double dbL, Urim r)
    {
        int n = 2 * loops;
        double half = LegWidth(d, cover) / 2;
        double lo = tc - half, hi = tc + half;
        double sp = n > 1 ? (hi - lo) / (n - 1) : 0;
        var bars = colBarsT.Select(t => Math.Round(t, 1)).Distinct().ToList();
        double clr = (dbL + d.Dia) / 2.0;
        var res = new List<double>();
        for (int k = 0; k < n; k++)
        {
            double p = n > 1 ? lo + k * sp : tc;
            for (int it = 0; it < 4; it++)
            {
                var hit = bars.Where(o => Math.Abs(o - p) < clr - 1e-6).OrderBy(o => Math.Abs(o - p)).Cast<double?>().FirstOrDefault();
                if (hit is not double o) break;
                // nga mesi: krahu në anën e jashtme të shufrës lëviz brenda saj
                p = o >= tc ? o - clr : o + clr;
            }
            res.Add(p);
        }
        double minIn = MinLegSpacing(d.Dia, r), minAll = d.Dia + Math.Max(d.Dia, r.MinClearSpacing);
        res.Sort();
        for (int k = 1; k < n; k++)
            if (res[k] - res[k - 1] < (k % 2 == 1 ? minIn : minAll) - 1e-6) return null;
        if (res.Any(p => p < lo - 1e-6 || p > hi + 1e-6)) return null;
        return res;
    }

    /// <summary>
    /// Zgjedh Ø dhe numrin e lakëve (çdo lak = 2 krahë, laqet krah për krah në të njëjtën shtresë): Ø16 nëse nxënë, pastaj Ø20.
    /// </summary>
    public static (Result D, int Loops, double Spacing) Choose(Corbel c, Section sec, double cover, Urim r, int dl, int dst, double dbL)
    {
        (Result, int, double)? last = null;
        foreach (var dia in TieDia)
        {
            var res = Design(c, sec, cover, r, dia, dl, dst, dbL);
            int minLoops = res.Bc >= 300 ? 2 : 1;
            int loops = Math.Max(minLoops, (int)Math.Ceiling(res.AsReq / (2 * Urim.Area(dia)) - 1e-9));
            double w = LegWidth(res, cover);
            double sp = 2 * loops > 1 ? w / (2 * loops - 1) : 0;
            last = (res, loops, sp);
            if (sp >= MinLegSpacing(dia, r) - 1e-6) return last.Value;
        }
        return last!.Value;
    }

    /// <summary>Numri dhe hapi i lidhëseve horizontale brenda 2/3·d nën lidhjen (J.3(2), fig. J.6a).</summary>
    public static (int N, double S) HorizontalLinks(Result d, double asMainProv)
    {
        double span = 2.0 / 3 * d.D;
        double one = 2 * Urim.Area(d.LinkDia);
        int n = Math.Max(2, Math.Max((int)Math.Ceiling(K1 * asMainProv / one - 1e-9), (int)Math.Ceiling(span / LinkMaxSpacing - 1e-9)));
        double s = Math.Max(50, Num.Down(span / n, 25));
        return (n, s);
    }

    /// <summary>Numri i lidhëseve vertikale (J.3(3), fig. J.6b): ΣAs ≥ k2·FEd/fyd, të paktën 2.</summary>
    public static int VerticalLinks(Result d) =>
        Math.Max(2, (int)Math.Ceiling(K2 * d.FEd * 1000 / d.Fyd / (2 * Urim.Area(d.LinkDia)) - 1e-9));
}
