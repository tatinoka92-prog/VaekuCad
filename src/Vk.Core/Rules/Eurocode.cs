using System.Globalization;
using System.Text.RegularExpressions;

namespace Vk.Core.Rules;

/// <summary>Klasa e duktilitetit sipas EN 1998-1.</summary>
public enum Ductility { DCM, DCH }

/// <summary>
/// Llogaritjet e EN 1992-1-1 (EC2) dhe EN 1998-1 (EC8) që përdor armimi.
/// Parametrat e Aneksit Kombëtar: vlerat e rekomanduara (γc = 1.5, γs = 1.15, αct = 1.0).
/// </summary>
public static class Eurocode
{
    public const double GammaC = 1.5, GammaS = 1.15, AlphaCt = 1.0;

    /// <summary>EC2 Tab. 3.1: fck (MPa) → fctk,0.05 (MPa).</summary>
    static readonly (double Fck, double Fctk005)[] Table31 =
    {
        (12, 1.1), (16, 1.3), (20, 1.5), (25, 1.8), (30, 2.0), (35, 2.2), (40, 2.5),
        (45, 2.7), (50, 2.9), (55, 3.0), (60, 3.1), (70, 3.2), (80, 3.4), (90, 3.5),
    };

    /// <summary>"C30/37" → fck = 30 MPa (parazgjedhur C30/37).</summary>
    public static double Fck(string concrete) => _fck.GetOrAdd(concrete ?? "", ReadFck);
    // klasat pyeten mijëra herë për çdo projekt, por janë vetëm disa
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, double> _fck = new(), _fyk = new();
    static double ReadFck(string concrete)
    {
        var m = Regex.Match(concrete ?? "", @"C\s*(\d+)\s*/\s*\d+", RegexOptions.IgnoreCase);
        return m.Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 30;
    }

    public static double Fctk005(double fck)
    {
        if (fck <= Table31[0].Fck) return Table31[0].Fctk005;
        for (int i = 1; i < Table31.Length; i++)
            if (fck <= Table31[i].Fck)
            {
                var (f0, t0) = Table31[i - 1]; var (f1, t1) = Table31[i];
                return t0 + (t1 - t0) * (fck - f0) / (f1 - f0);
            }
        return Table31[^1].Fctk005;
    }

    /// <summary>EC2 Tab. 3.1: fctm = 0.30·fck^(2/3) (≤ C50/60), përndryshe 2.12·ln(1 + fcm/10).</summary>
    /// <summary>
    /// l/d kufi (EC2 7.4.2, (7.16a)/(7.16b) pa hekur në shtypje, σs = 310 MPa): K = 1.0 e lirë, 1.3 skaj i vazhduar, 1.5 e brendshme, 1.2 pa trarë,
    /// 0.4 konsol; ρ = As,req/(b·d). Shumëzohet jashtë me 500/fyk·As,prov/As,req dhe me 7/leff (8.5/leff pa trarë).
    /// </summary>
    public static double SpanDepth(double k, double rho, double fck)
    {
        double q = Math.Sqrt(fck), r0 = q * 1e-3 / Math.Max(1e-5, rho); return k * (11 + 1.5 * q * r0 + (r0 > 1 ? 3.2 * q * Math.Pow(r0 - 1, 1.5) : 0));
    }
    public static double Fctm(double fck) => fck <= 50 ? 0.30 * Math.Pow(fck, 2.0 / 3.0) : 2.12 * Math.Log(1 + (fck + 8) / 10);

    /// <summary>EC2 9.2.1.1(1): As,min = max(0.26 fctm/fyk, 0.0013)·bt·d.</summary>
    public static double AsMinFlexure(double bt, double d, double fck, double fyk) =>
        Math.Max(0.26 * Fctm(fck) / fyk, 0.0013) * bt * d;

    /// <summary>"B500C" → fyk = 500 MPa.</summary>
    public static double Fyk(string steel) => _fyk.GetOrAdd(steel ?? "", ReadFyk);
    static double ReadFyk(string steel)
    {
        var m = Regex.Match(steel ?? "", @"(\d{3})");
        return m.Success ? double.Parse(m.Value, CultureInfo.InvariantCulture) : 500;
    }

    /// <summary>EC2 8.4.2: fbd = 2.25 η1 η2 fctd (η1 = 1 kushte të mira; η2 = 1 për Ø ≤ 32).</summary>
    public static double Fbd(double fck, double dia, bool goodBond = true)
    {
        double fctd = AlphaCt * Fctk005(fck) / GammaC;
        double eta1 = goodBond ? 1.0 : 0.7;
        double eta2 = dia <= 32 ? 1.0 : (132 - dia) / 100.0;
        return 2.25 * eta1 * eta2 * fctd;
    }

    /// <summary>EC2 8.4.3: lb,rqd = (Ø/4)(σsd/fbd), me σsd = fyd.</summary>
    public static double LbRqd(double dia, double fck, double fyk = 500, bool goodBond = true) =>
        dia / 4.0 * (fyk / GammaS) / Fbd(fck, dia, goodBond);

    /// <summary>
    /// EC2 8.7.3: l0 = α1α2α3α5α6·lb,rqd ≥ l0,min = max(0.3α6·lb,rqd, 15Ø, 200 mm).
    /// α6 = 1.5 kur të gjitha shufrat mbivendosen në të njëjtën prerje (kolonat për kat).
    /// α1…α5 = 1 (në anën e sigurisë).
    /// </summary>
    public static double Lap(double dia, double fck, double fyk = 500, double alpha6 = 1.5, bool goodBond = true)
    {
        double lb = LbRqd(dia, fck, fyk, goodBond);
        return Math.Max(alpha6 * lb, Math.Max(0.3 * alpha6 * lb, Math.Max(15 * dia, 200)));
    }

    /// <summary>EC2 8.4.4: lbd = α1·lb,rqd ≥ lb,min; me kthesë α1 = 0.7 (cd &gt; 3Ø).</summary>
    public static double Anchorage(double dia, double fck, double fyk = 500, bool bent = true)
    {
        double lb = LbRqd(dia, fck, fyk);
        double lbd = (bent ? 0.7 : 1.0) * lb;
        return Math.Max(lbd, Math.Max(0.3 * lb, Math.Max(10 * dia, 100)));
    }

    /// <summary>EC2 8.3 (Tab. 8.1N): diametri minimal i mandrinës: 4Ø për Ø ≤ 16, 7Ø për Ø &gt; 16.</summary>
    public static double Mandrel(double dia) => dia <= 16 ? 4 * dia : 7 * dia;

    // ---------------------------------------------------------------- EC8 kolonat

    /// <summary>EC8 5.4.3.2.2(4) / 5.5.3.2.2(4): gjatësia e zonës kritike.</summary>
    public static double Lcr(double hc, double lclear, Ductility dc) => dc == Ductility.DCH
        ? Math.Max(1.5 * hc, Math.Max(lclear / 6, 600))
        : Math.Max(hc, Math.Max(lclear / 6, 450));

    /// <summary>EC8: nëse lcl/hc &lt; 3 e gjithë kolona është zonë kritike.</summary>
    public static bool AllCritical(double hc, double lclear) => lclear / hc < 3;

    /// <summary>
    /// EC8 5.4.3.2.2(11)a DCM: min(b0/2, 175, 8dbL); 5.5.3.2.2(12)b DCH: min(b0/3, 125, 6dbL).
    /// b0 jepet deri te mesi i stafës; te DCH teksti e mat deri te faqja e brendshme, prandaj zbritet Ø i stafës (dst).
    /// </summary>
    public static double CritSpacing(double b0, double dbL, Ductility dc, double dst = 0) => dc == Ductility.DCH
        ? Math.Min((b0 - dst) / 3, Math.Min(125, 6 * dbL))
        : Math.Min(b0 / 2, Math.Min(175, 8 * dbL));

    /// <summary>EC8: largësia maksimale ndërmjet shufrave të mbajtura nga stafa (DCM 200, DCH 150 mm).</summary>
    public static double MaxRestrainedDistance(Ductility dc) => dc == Ductility.DCH ? 150 : 200;

    /// <summary>
    /// EC8 5.6.2.2(2): Ø më i madh i shufrës së trarit që kalon nëpër nyjen tra–kolonë me thellësi hc (paralel me shufrat).
    /// E brendshme: hc·7.5 fctm/(γRd fyd)·(1 + 0.8νd)/(1 + 0.75 kD ρ'/ρmax); e jashtme: hc·7.5 fctm/(γRd fyd)·(1 + 0.8νd).
    /// γRd = 1.2 DCH / 1.0 DCM, kD = 1 DCH / 2/3 DCM; νd = 0 kur nuk dihet (në anën e sigurisë).
    /// </summary>
    public static double JointBarMax(double hc, double fck, double fyk, bool dch, bool interior, double rhoRatio, double nud = 0)
    {
        double fyd = fyk / 1.15, g = dch ? 1.2 : 1.0, kd = dch ? 1.0 : 2.0 / 3.0;
        double lim = 7.5 * Fctm(fck) / (g * fyd) * (1 + 0.8 * Math.Max(0, nud));
        if (interior) lim /= 1 + 0.75 * kd * Math.Clamp(rhoRatio, 0, 1);
        return hc * lim;
    }

    /// <summary>EC8 5.4.3.1.2(2): trau që mban kolonë ose mur është zonë kritike deri 2·hw nga secila anë e tij.</summary>
    public static double PlantedReach(double hw) => 2 * hw;

    /// <summary>EC8 5.4.3.1.2(4): ρmax = ρ' + 0.0018/(μφ εsy,d)·fcd/fyd.</summary>
    public static double RhoMax(double rhoC, double fck, double fyk, double muPhi)
    {
        double fyd = fyk / 1.15, fcd = fck / 1.5, esy = fyd / 200000.0;
        return rhoC + 0.0018 / (muPhi * esy) * fcd / fyd;
    }

    /// <summary>EC8 5.2.3.4(3): μφ = 2q0 − 1 (T1 ≥ TC) ose 1 + 2(q0 − 1)·TC/T1.</summary>
    public static double MuPhi(double q0, double t1, double tc) =>
        t1 <= 0 || t1 >= tc ? 2 * q0 - 1 : 1 + 2 * (q0 - 1) * tc / t1;
    /// <summary>EC2 9.2.2(5): ρw,min = 0.08·√fck/fyk.</summary>
    public static double RhoWMin(double fck, double fyk) => 0.08 * Math.Sqrt(fck) / fyk;
    /// <summary>εsy,d = fyd / Es.</summary>
    public static double EpsSyd(double fyk) => fyk / GammaS / 200000;
    /// <summary>νd maksimal i kolonave: 0.65 DCM (EC8 5.4.3.2.1(3)P), 0.55 DCH (5.5.3.2.1(3)P).</summary>
    public static double NuMax(Ductility dc) => dc == Ductility.DCH ? 0.55 : 0.65;
    /// <summary>
    /// EC8 5.4.3.2.2(8) / 5.5.3.2.2(9): α·ωwd ≥ 30·μφ·νd·εsy,d·bc/b0 − 0.035
    /// (bc = gjerësia e prerjes, b0 = gjerësia e bërthamës deri te vija qendrore e stafës).
    /// </summary>
    public static double ConfinementNeed(double muPhi, double nud, double epsSyd, double bc, double b0) =>
        30 * muPhi * nud * epsSyd * bc / b0 - 0.035;

    /// <summary>EC2 9.5.3(3): scl,tmax = min(20Ømin, bmin, 400); ×0.6 pranë trarëve/soletave dhe në mbivendosje (Ø &gt; 14).</summary>
    public static double NormalSpacing(double dbLmin, double bmin) => Math.Min(20 * dbLmin, Math.Min(bmin, 400));
}
