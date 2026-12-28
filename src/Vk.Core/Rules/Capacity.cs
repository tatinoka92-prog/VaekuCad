using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Projektimi me kapacitet i kolonave (EC8 4.4.2.3, 5.4.2.3, 5.5.2.2):
///  - MRc i prerjes nën forcën aksiale N (EC2 6.1: εcu2 = 0.0035, bllok drejtkëndor λ = 0.8, η = 1, çelik elastik–plastik fyd);
///  - MRb i trarëve në nyje nga hekuri i vendosur (Revit) ose, kur trau s'ka hekur, nga As,nev i MIDAS-it;
///  - ΣMRc ≥ 1.3·ΣMRb në të dy drejtimet dhe të dy kahet;
///  - VEd = γRd·ΣMRc·min(1, ΣMRb/ΣMRc)/lcl kundrejt VRd,s dhe VRd,max (EC2 6.2.3).
/// </summary>
public static class Capacity
{
    public const double Es = 200000, EpsCu = 0.0035, Lambda = 0.8, Eta = 1.0, Overstrength = 1.3;

    /// <summary>
    /// MRd (kNm) i prerjes për përkulje me anën e shtypur nga drejtimi u (koordinatat e prerjes), nën shtypjen N (kN).
    /// Vrimat (kolona e zbrazët) zbriten nga betoni. 0 kur N kalon kapacitetin aksial.
    /// </summary>
    public static double MRc(Section s, IReadOnlyList<(P2 At, double Dia)> bars, double nKn, P2 u, Urim r)
    {
        u = u.Unit;
        var poly = s.Outline;
        var holes = s.Holes;
        var c = s.Center;
        double tc = c.Dot(u), tmax = poly.Max(q => q.Dot(u)), tmin = poly.Min(q => q.Dot(u));
        double h = tmax - tmin, fcd = r.Fcd, fyd = r.Fyd, n = nKn * 1000;
        (double F, double M) Eval(double x)
        {
            double tn = tmax - x, tb = tmax - Lambda * x;
            var (a, ct) = Clip(poly, u, tb);
            double ac = a, mc = a * (ct - tc);
            foreach (var hole in holes)
            {
                var (ah, cth) = Clip(hole, u, tb);
                ac -= ah; mc -= ah * (cth - tc);
            }
            double f = Eta * fcd * ac, m = Eta * fcd * mc;
            // profili i çelikut (çelik–beton): plastik, +fya mbi aksin neutral, −fya poshtë; heq betonin e zënë
            if (s.Steel is { } stl)
            {
                double fya = stl.FyFor(r.ProfileSteel) / r.GammaM0;
                foreach (var part in stl.Parts)
                {
                    double ap = Math.Abs(Geo.Area(part)), tp = Geo.Centroid(part).Dot(u);
                    var (acmp, tcmp) = Clip(part, u, tn);
                    double aten = ap - acmp, tten = aten > 1e-6 ? (ap * tp - acmp * tcmp) / aten : tp;
                    f += fya * acmp - fya * aten;
                    m += fya * acmp * (tcmp - tc) - fya * aten * (tten - tc);
                    var (ad, td) = Clip(part, u, tb);
                    f -= Eta * fcd * ad; m -= Eta * fcd * ad * (td - tc);
                }
            }
            foreach (var (at, dia) in bars)
            {
                double t = at.Dot(u), asb = Urim.Area(dia);
                double sig = Math.Clamp(Es * EpsCu * (t - tn) / x, -fyd, fyd);
                if (t >= tb) sig -= Eta * fcd;           // betoni i zënë nga shufra
                f += sig * asb; m += sig * asb * (t - tc);
            }
            return (f, m);
        }
        double lo = 1e-3 * h, hi = 20 * h;
        if (Eval(hi).F < n) return 0;                  // shtypje përtej kapacitetit
        if (Eval(lo).F > n) return Math.Max(0, Eval(lo).M) / 1e6;
        for (int k = 0; k < 80; k++)
        {
            double mid = (lo + hi) / 2;
            if (Eval(mid).F < n) lo = mid; else hi = mid;
        }
        return Math.Max(0, Eval((lo + hi) / 2).M) / 1e6;
    }

    /// <summary>Më i vogli i MRc për të dy kahet e drejtimit u dhe për NEd max/min (EC8 4.4.2.3(4): vlera më e pafavorshme e N, edhe tërheqja).</summary>
    public static double MRcMin(Section s, IReadOnlyList<(P2 At, double Dia)> bars, Requirement? req, P2 u, Urim r) =>
        new[] { req?.NEd ?? 0, NMin(req) }.Distinct().SelectMany(n => new[] { MRc(s, bars, n, u, r), MRc(s, bars, n, u * -1, r) }).Min();

    /// <summary>
    /// Forca aksiale më e vogël e kolonës në kombinimet e tërmetit (kN, negative = tërheqje): nga forcat e analizës, përndryshe NEdMin i
    /// tabelës; kur nuk dihet, NEd.
    /// </summary>
    public static double NMin(Requirement? q) => q?.Forces is { Count: > 0 } f
        ? (f.Any(x => x.Seismic) ? f.Where(x => x.Seismic) : f).Min(x => x.N) : q is { NEdMin: not 0 } ? q.NEdMin : q?.NEd ?? 0;

    /// <summary>EC8 5.6.2.1(2)P: kolona në tërheqje nga tërmeti → gjatësitë e ankorimit 50% më të mëdha.</summary>
    public static double TensionAnchorage(Requirement? q) => NMin(q) < -1 && q!.Forces?.Any(x => x.Seismic) != false ? 1.5 : 1;

    /// <summary>Pjesa e poligonit me t = p·u ≥ tb (Sutherland–Hodgman): sipërfaqja dhe t e qendrës.</summary>
    static (double A, double T) Clip(IReadOnlyList<P2> poly, P2 u, double tb)
    {
        var res = new List<P2>();
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % poly.Count];
            double ta = a.Dot(u) - tb, tbb = b.Dot(u) - tb;
            if (ta >= 0) res.Add(a);
            if (ta * tbb < 0) res.Add(a + (b - a) * (ta / (ta - tbb)));
        }
        if (res.Count < 3) return (0, 0);
        double area = Math.Abs(Geo.Area(res));
        if (area < 1e-6) return (0, 0);
        return (area, Geo.Centroid(res).Dot(u));
    }

    // =============================================================== trarët në nyje

    /// <summary>Një krah trau në nyje: drejtimi nga kolona në tra (global) dhe MRb sipër/poshtë (kNm).</summary>
    public sealed record BeamSide(Element Beam, P2 W, double MTop, double MBot, bool FromReq, double AsTop = 0, double AsBot = 0);

    /// <summary>Krahët gjeometrikë të trarëve në nyjen sipër katit (pa hekur): trau, drejtimi nga kolona, x te faqja + 100 mm.</summary>
    public static List<(Element Beam, P2 W, double X)> Sides(VkProject p, ColumnStack s, Storey st)
    {
        var res = new List<(Element, P2, double)>();
        double half = Math.Max(st.Sec.B, st.Sec.H) / 2, reach = half + 100;
        var at = s.AxisAt(st.Z1);   // kolona e pjerrët: nyja është te boshti në majë të katit
        foreach (var b in p.Of(Cat.Beam))
        {
            if (Math.Abs(Math.Max(b.P1.Z, b.P2.Z) - st.Z1) > 100) continue;
            var a = b.P1.XY; var u = b.P2.XY - a; double L = u.Len; if (L < 1) continue; u = u.Unit;
            double t = (at - a).Dot(u);
            if ((a + u * t - at).Len > reach || t < -reach || t > L + reach) continue;
            foreach (var sign in new[] { 1, -1 })
            {
                double x = t + sign * (half + 100);
                if (x >= 0 && x <= L) res.Add((b, u * sign, x));
            }
        }
        return res;
    }

    /// <summary>
    /// EC8 5.4.3.3(2): trarë në të katër anët, secili me gjerësi ≥ 3/4 e përmasës paralele të kolonës
    /// → hapi i stafave në nyje mund të dyfishohet (≤ 150 mm).
    /// </summary>
    public static bool FourSided(VkProject p, ColumnStack s, Storey st)
    {
        var sides = Sides(p, s, st);
        foreach (var (dir, dim) in new[] { (s.Ux, st.Sec.H), (s.Ux * -1, st.Sec.H), (s.Uy, st.Sec.B), (s.Uy * -1, st.Sec.B) })
            if (!sides.Any(x => x.W.Dot(dir) > 0.87 && x.Beam.B >= 0.75 * dim - 1)) return false;
        return true;
    }

    /// <summary>
    /// Trarët që hyjnë në nyjen në kuotën z (maja e katit): çdo tra që kalon nëpër kolonë jep dy krahë,
    /// ai që mbaron te kolona një krah. MRb = As·fyd·0.9d te faqja e kolonës (+100 mm).
    /// Null kur ka trarë pa hekur dhe pa As,nev (s'mund të kontrollohet ende).
    /// </summary>
    public static List<BeamSide>? JointBeams(VkProject p, ColumnStack s, Storey st, Urim r)
    {
        var res = new List<BeamSide>();
        bool unknown = false;
        foreach (var (b, w, x) in Sides(p, s, st))
        {
            var (top, bot, ok, fromReq) = BeamAs(p, b, x, r);
            if (!ok) { unknown = true; continue; }
            double d = b.H - p.Info.CoverBeam - r.StirrupDia - 10;
            double k = r.Fyd * 0.9 * d / 1e6;
            res.Add(new BeamSide(b, w, top * k, bot * k, fromReq, top, bot));
        }
        return unknown && res.Count == 0 ? null : res;
    }

    /// <summary>As sipër/poshtë i trarit në largësinë x nga P1: nga hekuri (Revit) ose nga As,nev I/M/J i MIDAS-it.</summary>
    static (double Top, double Bot, bool Ok, bool FromReq) BeamAs(VkProject p, Element e, double x, Urim r)
    {
        var a = e.P1.XY; var u = (e.P2.XY - a).Unit; double L = (e.P2.XY - a).Len;
        // copat e trarëve kalojnë nga një element te tjetri: merret hekuri i gjithë linjës
        var lng = Analysis.Beams.LineRebar(p, e).Where(z => z.Shape is not ("stafe" or "C" or "kapak" or "rreth" or "spirale") && Checks.Checker.AlongAxisOf(z, u) >= 0.5 && z.Part != BeamPart.Side).ToList();
        if (lng.Count > 0)
        {
            double zTop = e.P1.Z + (e.P2.Z - e.P1.Z) * x / L, zc = zTop - e.H / 2;
            // copat e poshtme mbivendosen mbi mbështetje: në faqe numërohet vetëm njëra (forca kalon, nuk mblidhet)
            var (top, bot, _, _) = Checks.Checker.AsAcross(lng, a, u, x, zc);
            return (top, bot, top + bot > 0, false);
        }
        if (e.Req is { AsTop.Length: 3, AsBot.Length: 3 } q)
        {
            int j = x < 0.25 * L ? 0 : x > 0.75 * L ? 2 : -1;
            double tp = j >= 0 ? q.AsTop[j] : Math.Max(q.AsTop[0], q.AsTop[2]);
            double bt = j >= 0 ? q.AsBot[j] : Math.Max(q.AsBot[0], q.AsBot[2]);
            // As,min i EC8 5.4.3.1.2(4): poshtë te mbështetja ≥ gjysma e sipërmes
            bt = Math.Max(bt, 0.5 * tp);
            return (tp, bt, tp + bt > 0, true);
        }
        return (0, 0, false, false);
    }

    /// <summary>ΣMRb për drejtimin d (global): max i dy kaheve (krahu në +d sipër + krahu në −d poshtë, ose anasjelltas).</summary>
    public static double SumMRb(IEnumerable<BeamSide> sides, P2 d)
    {
        double a = 0, b = 0;
        foreach (var x in sides)
        {
            double c = x.W.Dot(d);
            if (Math.Abs(c) < Math.Cos(Math.PI / 6)) continue;          // vetëm trarët afërsisht në këtë drejtim
            if (c > 0) { a += x.MTop; b += x.MBot; } else { a += x.MBot; b += x.MTop; }
        }
        return Math.Max(a, b);
    }

    /// <summary>
    /// Nyja DCH në drejtimin d (EC8 5.5.2.3, 5.5.3.3): As1 + As2 i trarëve (max i dy kaheve; nyje e jashtme: vetëm As sipër),
    /// a është e brendshme, dhe gjerësia e trarëve. Null kur s'ka trarë në këtë drejtim.
    /// </summary>
    public static (double As12, double As2, bool Interior, double Bw, double Hb)? JointSteel(IEnumerable<BeamSide> sides, P2 d)
    {
        var plus = sides.Where(x => x.W.Dot(d) > 0.87).ToList();
        var minus = sides.Where(x => x.W.Dot(d) < -0.87).ToList();
        if (plus.Count == 0 && minus.Count == 0) return null;
        double tp = plus.Sum(x => x.AsTop), bp = plus.Sum(x => x.AsBot), tm = minus.Sum(x => x.AsTop), bm = minus.Sum(x => x.AsBot);
        bool interior = plus.Count > 0 && minus.Count > 0;
        double as12 = interior ? Math.Max(tp + bm, tm + bp) : Math.Max(tp, tm);
        double as2 = interior ? Math.Max(bp, bm) : Math.Max(bp, bm);
        var all = plus.Concat(minus).ToList();
        return (as12, as2, interior, all.Max(x => x.Beam.B), all.Max(x => x.Beam.H));
    }

    /// <summary>γRd i nyjeve DCH (EC8 5.5.2.3).</summary>
    public const double GammaRdJoint = 1.2;

    /// <summary>
    /// Ash·fywd i nevojshëm në nyjen DCH (EC8 5.5.3.3(4) ek. 5.36):
    /// e brendshme γRd·(As1 + As2)·fyd·(1 − 0.8νd); e jashtme γRd·As2·fyd·(1 − 0.8νd). νd merret nga kolona sipër; te nyja e jashtme EC8 lejon atë poshtë, që është më e madhe. Kthen Ash (mm²).
    /// </summary>
    public static double AshNeed(double as12, double as2, bool interior, double nud, Urim r) =>
        GammaRdJoint * (interior ? as12 : as2) * r.Fyd * Math.Max(0, 1 - 0.8 * nud) / r.Fyd;

    /// <summary>
    /// Prerja e nyjes DCH (EC8 5.5.3.3(2) ek. 5.33): Vjhd = γRd·As·fyd (Vc = 0, në anën e sigurt) ≤ η·fcd·√(1 − νd/η)·bj·hjc;
    /// nyje e jashtme 80%. bj = min(max(bc, bw), min(bc, bw) + 0.5hc) (ek. 5.34). Kthen (Vjhd, VRd) në kN.
    /// </summary>
    public static (double V, double VRd) JointShear(double as12, bool interior, double nud, double bc, double hc, double bw, double hjc, Urim r)
    {
        double eta = 0.6 * (1 - r.Fck / 250);
        double bj = Math.Min(Math.Max(bc, bw), Math.Min(bc, bw) + 0.5 * hc);
        double vrd = eta * r.Fcd * Math.Sqrt(Math.Max(0, 1 - nud / eta)) * bj * hjc / 1000 * (interior ? 1 : 0.8);
        return (GammaRdJoint * as12 * r.Fyd / 1000, vrd);
    }

    /// <summary>Drejtimi global d në koordinatat e prerjes së kolonës.</summary>
    public static P2 ToLocal(ColumnStack s, P2 d) => new(d.Dot(s.Ux), d.Dot(s.Uy));

    // =============================================================== prerja tërthore

    /// <summary>
    /// VEd,cd i katit i në drejtimin global d (kN): γRd·MRc·(fsipër + fposhtë)/lcl, f = min(1, ΣMRb/ΣMRc) në çdo nyje
    /// (EC8 5.4.2.3(2) / 5.5.2.2(3), ek. 5.9); themeli dhe nyjet pa trarë → f = 1.
    /// barsOf(j): shufrat e katit j në koordinatat e prerjes (null → kati s'ka shufra).
    /// </summary>
    public static double VEd(ColumnStack s, int i, P2 d, Urim r, Func<int, IReadOnlyList<(P2 At, double Dia)>?> barsOf,
                             List<BeamSide>? top, List<BeamSide>? bot)
    {
        var st = s.Storeys[i];
        double lcl = st.Height - st.JointDepth;
        var dl = ToLocal(s, d);
        double M(int j) => barsOf(j) is { Count: > 0 } bj ? MRcMin(s.Storeys[j].Sec, bj, s.Storeys[j].Col.Req, dl, r) : 0;
        double mc = M(i);
        if (mc <= 0 || lcl <= 0) return 0;
        double F(List<BeamSide>? beams, int other)
        {
            if (beams is not { Count: > 0 }) return 1;
            double mb = SumMRb(beams, d); if (mb <= 0) return 1;
            double sum = mc + (other >= 0 && other < s.Storeys.Count ? M(other) : 0);
            return Math.Min(1, mb / sum);
        }
        return r.GammaRdShear * mc * (F(top, i + 1) + F(bot, i - 1)) / (lcl / 1000);
    }

    /// <summary>Hapi maksimal i stafave që VRd,s ≥ VEd (mm); 0 kur VRd,max &lt; VEd (duhet seksion më i madh).</summary>
    public static double MaxSpacing(Section s, IReadOnlyList<Hoop> hoops, int dst, double dbL, double nKn, double vEd, P2 u, double cover, Urim r)
    {
        vEd -= SteelShear(s, u, r);                                   // çelik–beton: shpina/fllanxhat e profilit marrin pjesën e vet
        if (vEd <= 0) return double.MaxValue;
        var (v1, cot) = ShearRc(s, hoops, dst, 1, dbL, nKn, vEd, u, cover, r);
        if (v1 < vEd) return 0;                                       // VRd,max
        var (vs, _) = ShearRc(s, hoops, dst, 1000, dbL, nKn, 0, u, cover, r);   // VRd,s për s = 1 m (cotθ = 2.5)
        double vsCot = vs * cot / 2.5;                                // me cotθ e kufizuar nga VRd,max
        return vsCot * 1000 / vEd;
    }

    /// <summary>
    /// VRd = min(VRd,s; VRd,max) (kN) për prerjen në drejtimin u (koordinatat e prerjes): Asw/s·z·fywd·cotθ,
    /// θ sa më i vogël (cotθ ≤ 2.5) që VRd,max = αcw·bw·z·ν1·fcd/(cotθ + tanθ) ≥ VEd (EC2 6.2.3).
    /// </summary>
    public static (double VRd, double Cot) ShearResistance(Section s, IReadOnlyList<Hoop> hoops, int dst, double sp, double dbL,
                                                            double nKn, double vEd, P2 u, double cover, Urim r)
    {
        double va = SteelShear(s, u, r);
        var (v, cot) = ShearRc(s, hoops, dst, sp, dbL, nKn, Math.Max(0, vEd - va), u, cover, r);
        return (v + va, cot);
    }

    /// <summary>
    /// Kolona çelik–beton: Vpl,a,Rd = Av·fy/(√3·γM0) i profilit në drejtimin u (EN 1993-1-1 6.2.6; EN 1994-1-1 6.7.3.4(2)):
    /// Av = pllakat e profilit me brinjën e gjatë sipas u (shpina kur prerja është sipas shpinës, fllanxhat kur është tërthor).
    /// </summary>
    public static double SteelShear(Section s, P2 u, Urim r)
    {
        if (s.Steel is not { } st) return 0;
        u = u.Unit; var v = u.Perp;
        double av = 0;
        foreach (var part in st.Parts)
        {
            double lu = part.Max(q => q.Dot(u)) - part.Min(q => q.Dot(u)), lv = part.Max(q => q.Dot(v)) - part.Min(q => q.Dot(v));
            if (lu > lv) av += Math.Abs(Geo.Area(part));
        }
        return av * st.FyFor(r.ProfileSteel) / (Math.Sqrt(3) * r.GammaM0) / 1000;
    }

    static (double VRd, double Cot) ShearRc(Section s, IReadOnlyList<Hoop> hoops, int dst, double sp, double dbL,
                                            double nKn, double vEd, P2 u, double cover, Urim r)
    {
        u = u.Unit; var v = u.Perp;
        var pts = s.Outline;
        double depth = pts.Max(q => q.Dot(u)) - pts.Min(q => q.Dot(u));
        double bw = Math.Abs(Geo.Area(pts)) / depth;                     // gjerësia mesatare (drejtkëndësh: b)
        if (s.Kind == ShapeKind.Circle) bw = 0.9 * s.D;                 // rreth: përafërsisht
        // kolona e zbrazët: vetëm muret paralel me u (gjerësia e jashtme − gjerësia e vrimave, tërthor ndaj u)
        if (s.Hollow)
            bw = pts.Max(q => q.Dot(v)) - pts.Min(q => q.Dot(v)) - s.Holes.Sum(h => h.Max(q => q.Dot(v)) - h.Min(q => q.Dot(v)));
        double d = depth - cover - dst - dbL / 2, z = 0.9 * d;
        double asw = ColumnDesign.Legs(hoops, u, s) * Urim.Area(dst);
        double sigma = nKn * 1000 / s.Area, fcd = r.Fcd;
        double acw = sigma <= 0 ? 1 : sigma <= 0.25 * fcd ? 1 + sigma / fcd : sigma <= 0.5 * fcd ? 1.25 : Math.Max(0, 2.5 * (1 - sigma / fcd));   // σcp ≥ fcd: betoni s'ka më rezervë, VRd = 0
        double nu1 = 0.6 * (1 - r.Fck / 250);
        double cot = 2.5;
        double VMax(double ct) => acw * bw * z * nu1 * fcd / (ct + 1 / ct) / 1000;
        while (cot > 1 && VMax(cot) < vEd) cot = Math.Max(1, cot - 0.1);
        double vs = asw / Math.Max(sp, 1) * z * r.Fyd * cot / 1000;
        return (Math.Min(vs, VMax(cot)), cot);
    }
}
