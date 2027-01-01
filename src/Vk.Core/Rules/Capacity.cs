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
        // betonarme: diagrama parabolë–drejtkëndësh; çelik–beton: shpërndarja plastike (EN 1994-1-1 6.7.3.2) me bllok
        var law = ConcreteLaw.Of(r.Fck, fcd); double turn = Math.Sign(Geo.Area(poly)); var turns = holes.Select(x => -Math.Sign(Geo.Area(x))).ToArray();
        (double F, double M) Plain(double x)
        {
            double k = law.Curvature(x, h), tn = tmax - x, f = 0, m = 0;
            void Part(IReadOnlyList<P2> part, double sg) { double a = 0, mx = 0, my = 0; law.Add(part, u, tn, k, ref a, ref mx, ref my); f += sg * a; m += sg * (mx * u.X + my * u.Y - a * tc); }
            Part(poly, turn); for (int i = 0; i < turns.Length; i++) Part(holes[i], turns[i]);
            foreach (var (at, dia) in bars) { double t = at.Dot(u), eps = k * (t - tn), fs = (Math.Clamp(Es * eps, -fyd, fyd) - law.Stress(eps)) * Urim.Area(dia); f += fs; m += fs * (t - tc); }
            return (f, m);
        }
        (double F, double M) Eval(double x)
        {
            if (s.Steel is null) return Plain(x); double tn = tmax - x, tb = tmax - Lambda * x;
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
    public sealed record BeamSide(Element Beam, P2 W, double MTop, double MBot, bool FromReq, double AsTop = 0, double AsBot = 0, SlabFlange.Steel? Slab = null);

    /// <summary>Krahët gjeometrikë të trarëve në nyjen sipër katit (pa hekur): trau, drejtimi nga kolona, x te faqja + 100 mm.</summary>
    public static List<(Element Beam, P2 W, double X)> Sides(VkProject p, ColumnStack s, Storey st)
    {
        // kolona e pjerrët: nyja është te boshti në majë të katit
        return Sides(p.Of(Cat.Beam).Where(b => Math.Abs(Math.Max(b.P1.Z, b.P2.Z) - st.Z1) <= 100), s.AxisAt(st.Z1), Math.Max(st.Sec.B, st.Sec.H) / 2).ToList();
    }

    /// <summary>Krahët e trarëve të dhënë që takojnë kolonën me bosht at dhe gjysmëprerje half.</summary>
    public static List<(Element Beam, P2 W, double X)> Sides(IEnumerable<Element> beams, P2 at, double half)
    {
        var res = new List<(Element, P2, double)>(); double reach = half + 100;
        foreach (var b in beams)
        {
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
    public static List<BeamSide>? JointBeams(VkProject p, ColumnStack s, Storey st, Urim r) => JointBeams(p, Sides(p, s, st), r, st);

    /// <summary>MRb i trarëve të ndërmjetëm të katit (sheshpushimi, gjysmëkati): fundi, maja dhe krahët; null kur s'kanë hekur.</summary>
    public static List<(double Bot, double Top, List<BeamSide>? Beams)> MidJoints(VkProject p, Storey st, Urim r) =>
        st.Mid.Select(m => (m.Bot, m.Top, JointBeams(p, m.Sides, r, st))).ToList();

    static List<BeamSide>? JointBeams(VkProject p, List<(Element Beam, P2 W, double X)> sides, Urim r, Storey st)
    {
        var res = new List<BeamSide>();
        bool unknown = false; var foot = r.SlabInMRb && sides.Count > 0 ? Analysis.Beams.ColumnFootprint(st.Col) : new(); var at = st.Col.P2.XY; double half = Math.Max(st.Sec.B, st.Sec.H) / 2;
        foreach (var (b, w, x) in sides)
        {
            var (top, bot, ok, fromReq) = BeamAs(p, b, x, r);
            if (!ok) { unknown = true; continue; }
            double d = b.H - p.Info.CoverBeam - r.StirrupDia - 10;
            double k = r.Fyd * 0.9 * d / 1e6;
            // hekuri i soletës brenda beff tërhiqet bashkë me shufrat sipër (EC8 5.2.3.3(3))
            var sl = foot.Count == 0 ? null : SlabFlange.Of(p, b, w, at, half, foot.Max(q => q.Dot(w.Perp)) - foot.Min(q => q.Dot(w.Perp)), sides.Any(o => o.W.Dot(w) < -Near),
                sides.Any(o => Math.Abs(o.W.Dot(w)) < 0.5 && o.Beam.H >= 0.75 * b.H), r);
            res.Add(new BeamSide(b, w, (top + (sl?.As ?? 0)) * k, bot * k, fromReq, top, bot, sl));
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

    /// <summary>cos 30° (pak më i vogël): trau deri 30° larg drejtimit d numërohet i gjithi te d.</summary>
    public const double Near = 0.866;

    /// <summary>
    /// Drejtimet e kontrollit të nyjes dhe të prerjes: boshtet x, y të prerjes dhe drejtimi i çdo trau që është më shumë se 30° larg të dyve
    /// (kolona e kthyer ndaj trarëve, kolona rrethore, trarët e pjerrët në plan), që asnjë tra të mos mbetet pa kontroll (EC8 4.4.2.3(4)).
    /// </summary>
    public static List<(string Name, P2 D)> Dirs(ColumnStack s, params IEnumerable<BeamSide>?[] joints)
    {
        var res = new List<(string Name, P2 D)> { ("x", s.Ux), ("y", s.Uy) };
        foreach (var w in joints.SelectMany(j => j ?? Array.Empty<BeamSide>()).Select(b => b.W))
        {
            if (res.Take(2).Any(q => Math.Abs(q.D.Dot(w)) >= Near) || res.Skip(2).Any(q => Math.Abs(q.D.Dot(w)) > 0.985)) continue;
            double a = Math.Atan2(s.Ux.Cross(w), s.Ux.Dot(w)) * 180 / Math.PI; if (a <= -89.5) a += 180; else if (a > 90.5) a -= 180;
            res.Add(($"{a:0}°", w));
        }
        return res;
    }

    /// <summary>ΣMRb për drejtimin d (global): max i dy kaheve (krahu në +d sipër + krahu në −d poshtë, ose anasjelltas).</summary>
    public static double SumMRb(IEnumerable<BeamSide> sides, P2 d)
    {
        double a = 0, b = 0;
        foreach (var x in sides)
        {
            double c = x.W.Dot(d);
            if (Math.Abs(c) < Near) continue;          // vetëm trarët afërsisht në këtë drejtim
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
        var plus = sides.Where(x => x.W.Dot(d) >= Near).ToList();
        var minus = sides.Where(x => x.W.Dot(d) <= -Near).ToList();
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
    /// (EC8 5.4.2.3(2) / 5.5.2.2(3), ek. 5.9); themeli dhe nyjet pa trarë → f = 1. MRc në N të tërmetit (5.4.2.3(3)): merret më e madhja
    /// për N min, N max dhe N te pika e balancës (0.4·Ac·fcd), kur bie mes tyre, sepse MRc i madh jep VEd të madhe.
    /// barsOf(j): shufrat e katit j në koordinatat e prerjes (null → kati s'ka shufra).
    /// </summary>
    public static double VEd(ColumnStack s, int i, P2 d, Urim r, Func<int, IReadOnlyList<(P2 At, double Dia)>?> barsOf,
                             List<BeamSide>? top, List<BeamSide>? bot, IReadOnlyList<(double Bot, double Top, List<BeamSide>? Beams)>? mid = null) =>
        VEdParts(s, i, d, r, barsOf, top, bot, mid).Select(q => q.V).DefaultIfEmpty(0).Max();

    /// <summary>
    /// <see cref="VEd"/> për çdo pjesë të lirë të katit: trau i ndërmjetëm sipas d (mid) e ndan kolonën dhe lcl është gjatësia e pjesës; te ai tra
    /// ΣMRc = kolona sipër + kolona poshtë tij.
    /// </summary>
    public static List<(double Z0, double Z1, double V)> VEdParts(ColumnStack s, int i, P2 d, Urim r, Func<int, IReadOnlyList<(P2 At, double Dia)>?> barsOf,
                             List<BeamSide>? top, List<BeamSide>? bot, IReadOnlyList<(double Bot, double Top, List<BeamSide>? Beams)>? mid = null)
    {
        var st = s.Storeys[i]; var res = new List<(double, double, double)>();
        if (st.Height <= st.JointDepth || barsOf(i) is not { Count: > 0 }) return res;
        var u = ToLocal(s, d);
        static (double N0, double N1) Range(Requirement? q) { double a = NMin(q); return (a, Math.Max(a, q?.NEd ?? 0)); }
        // MRc i katit j me anën e shtypur nga v, kur N e tërmetit është te pjesa t mes min dhe max
        double M(int j, double t, P2 v)
        {
            if (j < 0 || j >= s.Storeys.Count || barsOf(j) is not { Count: > 0 } bj) return 0;
            var (a, b) = Range(s.Storeys[j].Col.Req); return MRc(s.Storeys[j].Sec, bj, a + t * (b - a), v, r.Of(s.Storeys[j].Col));
        }
        double F(List<BeamSide>? beams, double mine, double other) =>
            beams is { Count: > 0 } && SumMRb(beams, d) is > 0 and var mb ? Math.Min(1, mb / Math.Max(mine + other, 1e-6)) : 1;
        var (n0, n1) = Range(st.Col.Req); double nb = 0.4 * st.Sec.Area * r.Of(st.Col).Fcd / 1000;
        var at = new List<double> { 0 }; if (n1 > n0 + 1) { at.Add(1); if (nb > n0 && nb < n1) at.Add((nb - n0) / (n1 - n0)); }
        // lakimi i kundërt: lart shtypet ana v, poshtë ana −v; kolonat përtej nyjeve anasjelltas
        var ms = at.SelectMany(t => new[] { u, u * -1 }.Select(v => (Mt: M(i, t, v), Mb: M(i, t, v * -1), Up: M(i + 1, t, v * -1), Lo: M(i - 1, t, v)))).ToList();
        foreach (var (z0, z1) in st.Clear(d))
        {
            var mt = mid?.Where(m => Math.Abs(m.Bot - z1) < 1).ToList(); var mb = mid?.Where(m => Math.Abs(m.Top - z0) < 1).ToList();
            double best = ms.Max(m => m.Mt * (mt is { Count: > 0 } ? F(mt[0].Beams, m.Mt, m.Mb) : F(top, m.Mt, m.Up)) + m.Mb * (mb is { Count: > 0 } ? F(mb[0].Beams, m.Mb, m.Mt) : F(bot, m.Mb, m.Lo)));
            res.Add((z0, z1, r.GammaRdShear * best / ((z1 - z0) / 1000)));
        }
        return res;
    }

    /// <summary>Hapi maksimal i stafave që VRd,s ≥ VEd (mm); 0 kur VRd,max &lt; VEd (duhet seksion më i madh).</summary>
    public static double MaxSpacing(Section s, IReadOnlyList<Hoop> hoops, int dst, double dbL, double nKn, double vEd, P2 u, double cover, Urim r)
    {
        vEd -= SteelShear(s, u, r);                                   // çelik–beton: shpina/fllanxhat e profilit marrin pjesën e vet
        if (vEd <= 0) return double.MaxValue;
        if (SkewArms(s, hoops, u) is { } arms) return arms.Min(a => MaxSpacing(a.S, a.H, dst, dbL, nKn * a.S.Area / s.Area, vEd * a.K, a.U, cover, r));
        if (Oblique(s, u))
        {
            u = u.Unit; double sx = MaxSpacing(s, hoops, dst, dbL, nKn, vEd * Math.Abs(u.X), new P2(1, 0), cover, r), sy = MaxSpacing(s, hoops, dst, dbL, nKn, vEd * Math.Abs(u.Y), new P2(0, 1), cover, r);
            return Math.Min(sx, sy) <= 0 ? 0 : 1 / Math.Sqrt(1 / (sx * sx) + 1 / (sy * sy));
        }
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
        if (SkewArms(s, hoops, u) is { } arms)
            return arms.Select(a => { var (x, c) = ShearResistance(a.S, a.H, dst, sp, dbL, nKn * a.S.Area / s.Area, vEd * a.K, a.U, cover, r); return (x / a.K, c); }).MinBy(x => x.Item1);
        if (Oblique(s, u))
        {
            // drejtimi i pjerrët te kolona me brinjë b, h: (Vx/VRx)² + (Vy/VRy)² ≤ 1
            u = u.Unit; var (vx, cx) = ShearRc(s, hoops, dst, sp, dbL, nKn, Math.Max(0, vEd - va) * Math.Abs(u.X), new P2(1, 0), cover, r); var (vy, cy) = ShearRc(s, hoops, dst, sp, dbL, nKn, Math.Max(0, vEd - va) * Math.Abs(u.Y), new P2(0, 1), cover, r);
            return (Math.Min(vx, vy) <= 0 ? 0 : 1 / Math.Sqrt(Math.Pow(u.X / vx, 2) + Math.Pow(u.Y / vy, 2)) + va, Math.Min(cx, cy));
        }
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

    static bool Oblique(Section s, P2 u) => s.Kind is ShapeKind.Rect or ShapeKind.Ortho && Math.Min(Math.Abs(u.Unit.X), Math.Abs(u.Unit.Y)) > 0.1;

    /// <summary>
    /// L-ja e pjerrët: prerja V·u ndahet te dy krahët sipas ekuilibrit (V·u = V1·u1 + V2·u2), çdo krah mban pjesën e vet sipas gjatësisë së tij
    /// me stafat e tij. K = pjesa e krahut (|Vi|/V). Null për format e tjera.
    /// </summary>
    static List<(Section S, IReadOnlyList<Hoop> H, P2 U, double K)>? SkewArms(Section s, IReadOnlyList<Hoop> hoops, P2 u)
    {
        if (s.Arms is not { Count: 2 } a || a[0].U.Cross(a[1].U) is var den && Math.Abs(den) < 0.1) return null;
        u = u.Unit; var k = new[] { Math.Abs(u.Cross(a[1].U) / den), Math.Abs(a[0].U.Cross(u) / den) };
        var res = new List<(Section, IReadOnlyList<Hoop>, P2, double)>();
        for (int i = 0; i < 2; i++)
        {
            var m = a[i]; if (k[i] < 0.05) continue;
            var own = hoops.Where(h => h.Corners.All(q => m.Q(q) > -5 && m.Q(q) < m.T + 5)).ToList();
            res.Add((Section.FromOutline(new[] { m.O, m.At(m.Len, 0), m.At(m.Len, m.T), m.At(0, m.T) }), own, m.U, k[i]));
        }
        return res;
    }

    /// <summary>Gjatësia e betonit në vijën p·u = t (tërthor ndaj u), mm.</summary>
    static double Chord(IReadOnlyList<P2> poly, P2 u, double t)
    {
        var v = u.Perp; var at = new List<double>();
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % poly.Count]; double ta = a.Dot(u) - t, tb = b.Dot(u) - t;
            if (ta < 0 != tb < 0) at.Add((a + (b - a) * (ta / (ta - tb))).Dot(v));
        }
        at.Sort(); double w = 0; for (int i = 0; i + 1 < at.Count; i += 2) w += at[i + 1] - at[i];
        return w;
    }

    static (double VRd, double Cot) ShearRc(Section s, IReadOnlyList<Hoop> hoops, int dst, double sp, double dbL,
                                            double nKn, double vEd, P2 u, double cover, Urim r)
    {
        u = u.Unit; var v = u.Perp;
        var pts = s.Outline;
        double depth = pts.Max(q => q.Dot(u)) - pts.Min(q => q.Dot(u));
        double bw = Math.Abs(Geo.Area(pts)) / depth;                     // gjerësia mesatare (drejtkëndësh: b)
        // L, T, +, U: gjerësia më e vogël mes brezit të shtypur dhe hekurit të tërhequr (EC2 6.2.3) = trashësia e krahut paralel me u
        if (s.Kind == ShapeKind.Ortho) { double t0 = pts.Min(q => q.Dot(u)); bw = Enumerable.Range(2, 17).Min(k => Chord(pts, u, t0 + depth * k / 20)); }
        if (s.Kind == ShapeKind.Circle) bw = 0.9 * s.D;                 // rreth: përafërsisht
        // kolona e zbrazët: vetëm muret paralel me u (gjerësia e jashtme − gjerësia e vrimave, tërthor ndaj u)
        if (s.Hollow)
            bw = pts.Max(q => q.Dot(v)) - pts.Min(q => q.Dot(v)) - s.Holes.Sum(h => h.Max(q => q.Dot(v)) - h.Min(q => q.Dot(v)));
        double d = depth - cover - dst - dbL / 2, z = 0.9 * d;
        double asw = ColumnDesign.Legs(hoops, u, s) * Urim.Area(dst);
        double sigma = nKn * 1000 / s.Area, fcd = r.Fcd;
        double acw = sigma < fcd ? 1 : 0;                                // EC2 6.2.3(3): αcw = 1 pa paranderje; σcp ≥ fcd: betoni s'ka më rezervë, VRd = 0
        double nu1 = 0.6 * (1 - r.Fck / 250);
        double cot = 2.5;
        double VMax(double ct) => acw * bw * z * nu1 * fcd / (ct + 1 / ct) / 1000;
        while (cot > 1 && VMax(cot) < vEd) cot = Math.Max(1, cot - 0.1);
        double vs = asw / Math.Max(sp, 1) * z * r.Fyd * cot / 1000;
        return (Math.Min(vs, VMax(cot)), cot);
    }
}
