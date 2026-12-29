using System.Text.RegularExpressions;
using Vk.Core.Checks;

namespace Vk.Core.Rules;

/// <summary>
/// Pishina e projektuar. Koordinatat e prerjeve: x nga faqja e ujit e murit të majtë drejt qendrës (muri në x ∈ [−tw, 0]),
/// z nga faqja e poshtme e fundit (fundi z ∈ [0, hb], muri z ∈ [hb, hb + H]).
/// </summary>
public sealed class PoolCase
{
    /// <summary>Betoni i llogaritjes (klasa më e ulët e fundit dhe e mureve).</summary>
    public string Concrete { get; set; } = "";
    public string Id { get; init; } = "";
    public string Mark { get; init; } = "";
    public string Level { get; init; } = "";
    public List<string> Ids { get; } = new();
    public List<string> WallIds { get; } = new();
    /// <summary>Qendra e brendshme dhe drejtimet në plan (Ux = gjatësia, Uy = gjerësia).</summary>
    public P2 O { get; init; }
    public P2 Ux { get; init; }
    public P2 Uy => Ux.Perp;
    /// <summary>Përmasat e brendshme, trashësitë, lartësia e murit mbi fund, dalja e fundit jashtë murit (mm).</summary>
    public double Lx { get; init; }
    public double Ly { get; init; }
    public double Tw { get; init; }
    /// <summary>Trashësia e çdo muri: majtas, djathtas (muret e shkurtra), poshtë, sipër (muret e gjata); Tw = më e madhja.</summary>
    public double[] T { get; init; } = new double[4];
    public List<double> Ts => T.Distinct().OrderByDescending(t => t).ToList();
    public string TText => string.Join("/", Ts.Select(t => Num.Cm(t)));
    /// <summary>Emri i pozicionit për murin me trashësi t; shtesa del vetëm kur muret nuk janë njësoj.</summary>
    public string Nm(string name, double t) => Ts.Count == 1 ? name : $"{name} – muri {Num.Cm(t)}";
    public bool On(PitBar b, double t) => !b.Name.Contains(" – muri ") || b.Name.EndsWith($" – muri {Num.Cm(t)}");
    public double Hb { get; init; }
    public double H { get; init; }
    public double Proj { get; init; }
    public double ZBot { get; init; }
    public double ZTop => ZBot + H;
    public bool Suspended { get; init; }
    public double Hw { get; set; }
    public double CW { get; set; }
    public double CE { get; set; }
    public double CB { get; set; }
    public double CT => CW;

    // projektimi
    public double MA { get; set; }
    public double MB { get; set; }
    public double VA { get; set; }
    public double VB { get; set; }
    public double VRdc { get; set; }
    public double AsMinWall { get; set; }
    public double AsMinBot { get; set; }
    public double AsReqW { get; set; }
    public double AsReqE { get; set; }
    public double Wk1 { get; set; }
    public double WkRestraint { get; set; }
    public double WkFlexW { get; set; }
    public double WkFlexE { get; set; }
    public double Sr { get; set; }
    public double Upl { get; set; } = double.NaN;
    public double Stb { get; set; } = double.NaN;
    /// <summary>Vertikalet nga uji / nga dheu, horizontalet (të dy faqet), fundi poshtë, fundi sipër, diagonalet.</summary>
    public double DiaVW { get; set; }
    public double SVW { get; set; }
    public double DiaVE { get; set; }
    public double SVE { get; set; }
    public double DiaH { get; set; }
    public double SH { get; set; }
    public double DiaBB { get; set; }
    public double SBB { get; set; }
    public double DiaBT { get; set; }
    public double SBT { get; set; }
    public double DiaDg { get; set; }
    public bool Manual { get; set; }
    public List<PitBar> Bars { get; } = new();
    public List<CheckLine> Checks { get; } = new();
    public List<string> Warnings { get; } = new();
    public double Weight => Bars.Sum(b => b.Weight);
    public bool Fail => Checks.Any(c => !c.Ok);
    public double Area(double d, double s) => Urim.Area(d) * 1000 / s;
    /// <summary>Kuotat e shtresave (mm): x i vertikaleve në murin e majtë, z i rrjetave të fundit.</summary>
    public double XVW => -(CW + DiaH + DiaVW / 2);
    public double XVE(double t) => -t + CE + DiaH + DiaVE / 2;
    public double XHW => -(CW + DiaH / 2);
    public double XHE(double t) => -t + CE + DiaH / 2;
    public double ZBX => CB + DiaBB / 2;
    public double ZBY => CB + DiaBB + DiaBB / 2;
    public double ZTX => Hb - CT - DiaBT / 2;
    public double ZTY => Hb - CT - DiaBT - DiaBT / 2;
    public double ZWallTop => Hb + H;
    public P2 PlanAt(double x, double y) => O + Ux * x + Uy * y;
}

/// <summary>
/// Armimi i pishinave (docs/PISHINAT_MODELET.md, R-PI1…R-PI14; EN 1992-3):
/// - njohja: soleta PISHIN/POOL/BASEN me muret mbi të (tipi PISHIN ose me bazën te fundi brenda konturit); vaskë drejtkëndëshe;
/// - muret konsolë nga fundi: rasti A (bosh + dhé K0·γ + q), rasti B (plot, pa dhé – prova e mbushjes), faktori 1.35; VRd,c te baza;
/// - hekuri në çdo faqe ≥ max(As(MEd), kc·k·fctm·(h/2)·1000/fyk), Ø12–16, hapi ≤ 150; plasaritja nga pengimi i bazës
///   wk = sr,max·0.5·(αc·T1 + εca) ≤ wk1 = 0.225(1 − hD/45h) (klasa 1), plasaritja nga përkulja (7.3.4) ≤ wk1;
/// - fundi: hb ≥ max(hw, 25 cm), rrjeta poshtë/sipër ≥ minimumi dhe momenti i murit; UPL kur ka ujë nëntokësor;
/// - nyja mur–fund: vertikalet e të dy faqeve me këmbë në rrjetën e poshtme ≥ lbd, rrjeta e sipërme me këmbë lart te faqja e jashtme,
///   diagonale në pjerrësimin 15×15, kicker 15 cm me kordon hidrofil; qoshet vertikale me U horizontale (këmbët l0) + diagonale;
/// - maja e murit: U si vertikalet + 2Ø12; lidhëset vetëm të mbyllura (kalorës për rrjetën e sipërme të fundit).
/// </summary>
public static class PoolDesign
{
    public const string Kind = "pishinë";
    static readonly Regex PoolRx = new(@"PISHIN|POOL|BASEN|PISCIN", RegexOptions.IgnoreCase);

    public static bool IsPoolSlab(Element e) => e.Cat == Cat.Slab && e.Outline.Count >= 3 && Drawing.PlanSheet.KindOf(e) == Drawing.SlabKind.Pool;

    /// <summary>Muret e pishinës: bazë te fundi i saj dhe brenda konturit të fundit (ose me tipin PISHIN pranë tij).</summary>
    public static List<Element> WallsOf(VkProject p, Element slab)
    {
        var ol = slab.Outline.Select(q => q.XY).ToList();
        double z = slab.Outline.Max(q => q.Z);
        var res = new List<Element>();
        foreach (var w in p.Of(Cat.Wall))
        {
            var mid = (w.P1.XY + w.P2.XY) / 2;
            double t = w.B > 0 ? w.B : 250, zb = Math.Min(w.P1.Z, w.P2.Z);
            bool near = Geo.Inside(ol, mid) || Geo.DistToPoly(ol, mid) < t / 2 + 300;
            if (!near) continue;
            if (Math.Abs(zb - z) < 120 || PoolRx.IsMatch(w.Type + " " + w.Mark) && Math.Abs(zb - z) < 600) res.Add(w);
        }
        return res;
    }

    /// <summary>Pse kjo pishinë nuk projektohet si vaskë drejtkëndëshe; bosh kur projektohet (K-PI). Muret dhe fundi i saj mbeten atëherë te muret dhe soletat.</summary>
    public static string Why(VkProject p, Element slab) => Geometry(p, slab, 1).Why;

    /// <summary>Id-të e mureve që i armon pishina (muret nuk dalin te fletët K-M).</summary>
    public static HashSet<string> PoolWallIds(VkProject p) =>
        p.Elements.Where(e => IsPoolSlab(e) && Why(p, e).Length == 0).SelectMany(s => WallsOf(p, s)).Select(w => w.Id).ToHashSet();

    public static List<PoolCase> Run(VkProject p, Urim r, List<string>? log = null)
    {
        r = r.For(p.Info);
        var res = new List<PoolCase>();
        int n = 0;
        foreach (var e in p.Elements.Where(IsPoolSlab))
        {
            var (pc, why) = Geometry(p, e, ++n);
            if (pc is null) { log?.Add($"Pishina {(e.Mark.Length > 0 ? e.Mark : $"P{n}")}: {why} – nuk projektohet për ujin; fundi armohet si soletë, muret si mure."); continue; }
            var own = r.Of(p, pc.Ids.Concat(pc.WallIds).Append(pc.Id)); pc.Concrete = own.Concrete ?? ""; Design(p, own, pc);
            res.Add(pc);
            p.Chosen[$"{Kind}:{pc.Id}"] = new Dictionary<string, string>
            {
                ["vertikale ujë"] = $"Ø{pc.DiaVW:0}/{Num.Cm5(pc.SVW)}", ["vertikale dhé"] = $"Ø{pc.DiaVE:0}/{Num.Cm5(pc.SVE)}",
                ["horizontale"] = $"Ø{pc.DiaH:0}/{Num.Cm5(pc.SH)}", ["fundi poshtë"] = $"Ø{pc.DiaBB:0}/{Num.Cm5(pc.SBB)}",
                ["fundi sipër"] = $"Ø{pc.DiaBT:0}/{Num.Cm5(pc.SBT)}",
            };
        }
        if (res.Count > 0)
            log?.Add($"Pishinat: {res.Count} ({string.Join(", ", res.Select(x => $"{x.Mark} {x.Lx / 1000:0.00}×{x.Ly / 1000:0.00} m H={Num.Cm(x.H)} cm"))}), {res.Sum(x => x.Weight):0} kg hekur.");
        return res;
    }

    // ------------------------------------------------------------------------------------------------------------
    // gjeometria
    // ------------------------------------------------------------------------------------------------------------

    static (PoolCase? Case, string Why) Geometry(VkProject p, Element e, int n)
    {
        var walls = WallsOf(p, e);
        if (walls.Any(w => w.Path is { Count: > 2 })) return (null, "vaska ka mure me hark");
        if (walls.Count < 4) return (null, $"duhen 4 mure, u gjetën {walls.Count}");
        var ol = e.Outline.Select(q => q.XY).ToList();
        var o = Geo.Centroid(ol);
        var lw = walls.MaxBy(w => (w.P2.XY - w.P1.XY).Len)!;
        var ux = (lw.P2.XY - lw.P1.XY).Unit;
        if (Math.Abs(ux.X) >= Math.Abs(ux.Y)) { if (ux.X < 0) ux = ux * -1; } else if (ux.Y < 0) ux = ux * -1;
        var uy = ux.Perp;
        var cx = new List<(double C, double T, double L)>(); var cy = new List<(double C, double T, double L)>();
        foreach (var w in walls)
        {
            var d = (w.P2.XY - w.P1.XY).Unit; var mid = (w.P1.XY + w.P2.XY) / 2; double t = w.B > 0 ? w.B : 250;
            if (Math.Abs(d.Dot(ux)) > 0.95) cy.Add(((mid - o).Dot(uy), t, (w.P2.XY - w.P1.XY).Len));
            else if (Math.Abs(d.Dot(uy)) > 0.95) cx.Add(((mid - o).Dot(ux), t, (w.P2.XY - w.P1.XY).Len));
            else return (null, "muret nuk janë pingul me njëri-tjetrin");
        }
        if (cx.Count < 2 || cy.Count < 2) return (null, "forma nuk është drejtkëndëshe");
        var xl = cx.MinBy(q => q.C); var xr = cx.MaxBy(q => q.C); var yb = cy.MinBy(q => q.C); var yt = cy.MaxBy(q => q.C);
        double x0 = xl.C + xl.T / 2, x1 = xr.C - xr.T / 2, y0 = yb.C + yb.T / 2, y1 = yt.C - yt.T / 2;
        double lx = x1 - x0, ly = y1 - y0;
        // çdo anë duhet të ketë mur në tërë gjatësinë; fundi me formë L, T ose me hark nuk është vaskë drejtkëndëshe
        bool Side(List<(double C, double T, double L)> c, double at, double len) => c.Where(q => Math.Abs(q.C - at) < 150).Sum(q => q.L) >= 0.85 * len;
        if (lx < 500 || ly < 500 || !Side(cx, xl.C, ly) || !Side(cx, xr.C, ly) || !Side(cy, yb.C, lx) || !Side(cy, yt.C, lx)) return (null, walls.Count > 4 ? $"forma nuk është drejtkëndëshe ({walls.Count} mure)" : "vaska nuk mbyllet me mur në të katër anët");
        if (new[] { (0.02, 0.02), (0.98, 0.02), (0.98, 0.98), (0.02, 0.98), (0.5, 0.5) }.Any(q => !Geo.Inside(ol, o + ux * (x0 + lx * q.Item1) + uy * (y0 + ly * q.Item2)))) return (null, "fundi nuk është drejtkëndësh");
        if (cx.Any(q => q.C > xl.C + 500 && q.C < xr.C - 500) || cy.Any(q => q.C > yb.C + 500 && q.C < yt.C - 500)) return (null, "vaska ka mure ndarëse brenda");
        double tw = walls.Max(w => w.B > 0 ? w.B : 250); var ts = new[] { xl.T, xr.T, yb.T, yt.T };
        var oc = o + ux * ((x0 + x1) / 2) + uy * ((y0 + y1) / 2);
        double sx0 = ol.Min(q => (q - oc).Dot(ux)), sx1 = ol.Max(q => (q - oc).Dot(ux)), sy0 = ol.Min(q => (q - oc).Dot(uy)), sy1 = ol.Max(q => (q - oc).Dot(uy));
        double proj = Math.Max(0, new[] { -sx0 - lx / 2 - ts[0], sx1 - lx / 2 - ts[1], -sy0 - ly / 2 - ts[2], sy1 - ly / 2 - ts[3] }.Min());
        if (proj < 50) proj = 0;
        double zb = e.Outline.Max(q => q.Z), hb = e.B > 0 ? e.B : 300;
        double zt = walls.Max(w => Math.Min(w.P1.Z, w.P2.Z) + w.H);
        bool susp = Hung(p, e, walls);
        var lv = p.Levels.OrderBy(l => Math.Abs(l.Elev - zt)).FirstOrDefault();
        var pc = new PoolCase
        {
            Id = e.Id, Mark = e.Mark.Length > 0 ? e.Mark : $"P{n}", Level = lv?.Name ?? Num.Level(zt), O = oc, Ux = ux,
            Lx = lx, Ly = ly, Tw = tw, T = ts, Hb = hb, H = zt - zb, Proj = proj, ZBot = zb, Suspended = susp,
        };
        pc.Ids.Add(e.Id);
        foreach (var w in walls) { pc.Ids.Add(w.Id); pc.WallIds.Add(w.Id); }
        return (pc, "");
    }

    /// <summary>Trashësia më e vogël e murit sipas lartësisë së tij.</summary>
    internal static double MinWall(double h) => h <= 1800 ? 250 : h <= 2500 ? 300 : h <= 3000 ? 350 : 400;
    /// <summary>Nën fundin e saj ka kat: soletë ose themel të paktën 80 cm më poshtë.</summary>
    internal static bool Over(VkProject p, Element e)
    {
        var ol = e.Outline.Select(q => q.XY).ToList(); double lo = e.Outline.Max(q => q.Z) - (e.B > 0 ? e.B : 300) - 800, a = Math.Abs(Geo.Area(ol)) / 2; var c = Geo.Centroid(ol);
        return p.Elements.Any(s => s.Cat is Cat.Slab or Cat.Foundation && s.Id != e.Id && s.Outline.Count > 2 && s.Outline.Max(q => q.Z) < lo && s.Outline.Select(q => q.XY).ToList() is var o && Geo.Inside(o, c) && Math.Abs(Geo.Area(o)) > a);
    }
    /// <summary>Fundi mbështetet vetë mbi tokë: as kat poshtë, as trarë, kolona ose mure që e mbajnë.</summary>
    internal static bool OnSoil(VkProject p, Element e) => !Hung(p, e, WallsOf(p, e)) && !Over(p, e);
    /// <summary>Uji mbi fundin (kN/m²): 10 kN/m³ × thellësia nga kati; vlera e rregullave kur është ndryshuar me dorë ose thellësia nuk dihet.</summary>
    internal static double Water(double floor, double bottom, Urim r) => floor - bottom >= 300 && Math.Abs(r.SlabQPool - 15) < 0.01 ? Math.Round((floor - bottom) / 100, 2) : r.SlabQPool;

    /// <summary>E varur: trarë, kolona ose mure që mbarojnë te fundi i saj (te faqja e poshtme ose te kuota e tij, si i vendos modeli).</summary>
    internal static bool Hung(VkProject p, Element e, List<Element> walls)
    {
        var ol = e.Outline.Select(q => q.XY).ToList(); double zb = e.Outline.Max(q => q.Z), zs = zb - (e.B > 0 ? e.B : 300); bool At(double z) => z > zs - 150 && z < zb + 150;
        var own = walls.Select(w => w.Id).ToHashSet(); bool In(P2 q) => Geo.Inside(ol, q) || Geo.DistToPoly(ol, q) < 300;
        return p.Of(Cat.Beam).Any(b => At(Math.Max(b.P1.Z, b.P2.Z)) && In((b.P1.XY + b.P2.XY) / 2))
               || p.Of(Cat.Column).Any(c => At(Math.Max(c.P1.Z, c.P2.Z)) && In(c.P1.XY))
               || p.Of(Cat.Wall).Any(w => !own.Contains(w.Id) && At(Math.Min(w.P1.Z, w.P2.Z) + w.H) && In((w.P1.XY + w.P2.XY) / 2));
    }

    // ------------------------------------------------------------------------------------------------------------
    // projektimi
    // ------------------------------------------------------------------------------------------------------------

    static (int D, double S) Pick(double asReq, IEnumerable<double> dias, IEnumerable<double> spacings)
    {
        foreach (var d in dias)
            foreach (var s in spacings.OrderByDescending(x => x))
                if (Urim.Area(d) * 1000 / s >= asReq - 1e-6) return ((int)d, s);
        return ((int)dias.Last(), spacings.Min());
    }

    /// <summary>Hekuri minimal për faqe kundër ngurtësimit (EC2 7.3.2): kc = 1, k = 1.0 → 0.65 (h 300 → 800), fct,eff = fctm.</summary>
    public static double AsMinFace(double h, double fck, double fyk)
    {
        double k = h <= 300 ? 1.0 : h >= 800 ? 0.65 : 1.0 - 0.35 * (h - 300) / 500;
        return 1.0 * k * Eurocode.Fctm(fck) * (h / 2) * 1000 / fyk;
    }

    /// <summary>sr,max (EC2 7.3.4(3)): 3.4c + 0.425·k1·k2·Ø/ρp,ef, hc,ef = min(2.5(c + Ø/2), h/2).</summary>
    static double SrMax(double c, double dia, double asPerM, double h, double k2)
    {
        double hc = Math.Min(2.5 * (c + dia / 2), h / 2);
        double rho = asPerM / (hc * 1000);
        return 3.4 * c + 0.425 * 0.8 * k2 * dia / rho;
    }

    /// <summary>Plasaritja nga përkulja (EC2 7.3.4) me M në kNm/m (pothuajse i përhershëm).</summary>
    static double WkFlex(double mk, double h, double c, double dia, double s, double fck)
    {
        if (mk <= 1e-6) return 0;
        double asP = Urim.Area(dia) * 1000 / s, d = h - c - dia / 2;
        double sig = mk * 1e6 / (0.9 * d * asP);
        double fct = Eurocode.Fctm(fck), es = 200000, ecm = 22000 * Math.Pow((fck + 8) / 10, 0.3), ae = es / ecm;
        double hc = Math.Min(Math.Min(2.5 * (h - d), h / 2), h / 3);
        double rho = asP / (hc * 1000);
        double eps = Math.Max((sig - 0.4 * fct / rho * (1 + ae * rho)) / es, 0.6 * sig / es);
        double sr = 3.4 * c + 0.425 * 0.8 * 0.5 * dia / rho;
        return sr * eps;
    }

    /// <summary>Momenti dhe prerja në bazë (kNm/m, kN/m) nga p(z) (kN/m²), z nga maja poshtë, Hs në m.</summary>
    static (double M, double V) Integrate(Func<double, double> p, double hs)
    {
        const int N = 200; double m = 0, v = 0, dz = hs / N;
        for (int i = 0; i < N; i++) { double z = (i + 0.5) * dz, q = p(z); v += q * dz; m += q * (hs - z) * dz; }
        return (m, v);
    }

    static void Design(VkProject p, Urim r, PoolCase pc)
    {
        double fck = r.Fck, fyk = r.Fyk, fyd = r.Fyd;
        var man = p.Manual.Get(Kind, pc.Id);
        pc.CW = r.PoolCoverWater; pc.CE = pc.Suspended ? r.PoolCoverEarth : r.PoolCoverEarth; pc.CB = r.PoolCoverBottom;
        pc.Hw = Math.Max(0, pc.H - r.PoolFreeboard);
        double tw = pc.Tw, tn = pc.T.Min(), hb = pc.Hb;      // muret me trashësi të ndryshme: e njëjta rrjetë; momentin e vendos muri më i hollë, minimumin më i trashi
        double hs = (pc.H + hb / 2) / 1000, hwb = (pc.Hw + hb / 2) / 1000;
        double zw = r.WaterDepth;      // m nën majën e murit (terreni)
        double k0 = r.SoilK0, g = r.SoilGamma, q = r.PoolSurcharge;
        (double M, double V) A = pc.Suspended ? (0, 0) : Integrate(z =>
        {
            double soil = zw >= 0 && z > zw ? k0 * (g * zw + (g - 10) * (z - zw)) + 10 * (z - zw) : k0 * g * z;
            return soil + k0 * q;
        }, hs);
        var B = Integrate(z => z <= hwb ? 10 * (z - (hs - hwb)) : 0, hs);
        B = Integrate(z => { double zz = z - (hs - hwb); return zz > 0 ? 10 * zz : 0; }, hs);
        pc.MA = 1.35 * A.M; pc.VA = 1.35 * A.V; pc.MB = 1.35 * B.M; pc.VB = 1.35 * B.V;
        var dias = new double[] { 12, 14, 16, 20 }.Where(d => d >= r.PoolMinDia).ToArray();
        var sp = new double[] { 150, 125, 100 }.Where(s => s <= r.PoolMaxSpacing + 1e-6).ToArray();
        if (sp.Length == 0) sp = new[] { 100.0 };
        pc.AsMinWall = AsMinFace(tw, fck, fyk);
        pc.AsMinBot = AsMinFace(hb, fck, fyk);
        // klasa 1: wk1 = 0.225(1 − hD/45h), [0.05; 0.20]; klasa 2 → 0.05 (pa plasaritje që kalojnë) + paralajmërim
        pc.Wk1 = r.PoolTightness >= 2 ? 0.05 : Math.Clamp(0.225 * (1 - pc.Hw / (45 * tn)), 0.05, 0.20);
        double dW = tn - pc.CW - 14 - 7, dE = tn - pc.CE - 14 - 7;
        pc.AsReqW = pc.MB * 1e6 / (0.9 * dW * fyd);
        pc.AsReqE = pc.MA * 1e6 / (0.9 * dE * fyd);
        var vw = Pick(Math.Max(pc.AsReqW, pc.AsMinWall), dias, sp);
        var ve = Pick(Math.Max(pc.AsReqE, pc.AsMinWall), dias, sp);
        var hh = Pick(pc.AsMinWall, dias, sp);
        // pengimi i bazës: horizontalet në shtresën e jashtme; rrit derisa wk ≤ wk1
        double T1(double t) => t <= 300 ? r.PoolT1Thin : r.PoolT1Thick;
        double eca = 2.5 * (fck - 10) * 1e-6 * (1 - Math.Exp(-0.2 * Math.Sqrt(3)));
        double Wt((int D, double S) x, double t) => SrMax(pc.CW, x.D, Urim.Area(x.D) * 1000 / x.S, t, 1.0) * 0.5 * (10e-6 * T1(t) + eca);
        double Wr((int D, double S) x) => pc.Ts.Max(t => Wt(x, t));
        var ladder = dias.SelectMany(d => sp.OrderByDescending(s => s).Select(s => ((int)d, s))).OrderBy(x => Urim.Area(x.Item1) / x.s).ToList();
        foreach (var c in ladder.Where(x => Urim.Area(x.Item1) * 1000 / x.s >= Urim.Area(hh.D) * 1000 / hh.S - 1e-6))
        { hh = c; if (Wr(hh) <= pc.Wk1 + 1e-9) break; }
        // përkulja: SLS ≈ MEd/1.35
        double Wf((int D, double S) x, double m, double c) => pc.Ts.Max(t => WkFlex(m / 1.35, t, c + hh.D, x.D, x.S, fck));
        foreach (var c in ladder.Where(x => Urim.Area(x.Item1) * 1000 / x.s >= Urim.Area(vw.D) * 1000 / vw.S - 1e-6))
        { vw = c; if (Wf(vw, pc.MB, pc.CW) <= pc.Wk1 + 1e-9) break; }
        foreach (var c in ladder.Where(x => Urim.Area(x.Item1) * 1000 / x.s >= Urim.Area(ve.D) * 1000 / ve.S - 1e-6))
        { ve = c; if (Wf(ve, pc.MA, pc.CE) <= pc.Wk1 + 1e-9) break; }
        if (ManualValues.Mesh(man, "vertikale ujë") is { } m1) { vw = m1; pc.Manual = true; }
        if (ManualValues.Mesh(man, "vertikale dhé") is { } m2) { ve = m2; pc.Manual = true; }
        if (ManualValues.Mesh(man, "horizontale") is { } m3) { hh = m3; pc.Manual = true; }
        pc.DiaVW = vw.D; pc.SVW = vw.S; pc.DiaVE = ve.D; pc.SVE = ve.S; pc.DiaH = hh.D; pc.SH = hh.S;
        double tg = pc.Ts.MaxBy(t => Wt(hh, t)), t1 = T1(tg);
        pc.Sr = SrMax(pc.CW, hh.D, pc.Area(hh.D, hh.S), tg, 1.0);
        pc.WkRestraint = Wr(hh);
        pc.WkFlexW = Wf(vw, pc.MB, pc.CW); pc.WkFlexE = Wf(ve, pc.MA, pc.CE);
        // fundi: minimumi dhe momenti i murit te brezat pranë mureve (A → poshtë, B → sipër)
        double dB = hb - pc.CB - 14, dT = hb - pc.CT - 14;
        var bb = Pick(Math.Max(pc.AsMinBot, pc.MA * 1e6 / (0.9 * dB * fyd)), dias, sp);
        var bt = Pick(Math.Max(pc.AsMinBot, pc.MB * 1e6 / (0.9 * dT * fyd)), dias, sp);
        if (ManualValues.Mesh(man, "fundi poshtë") is { } m4) { bb = m4; pc.Manual = true; }
        if (ManualValues.Mesh(man, "fundi sipër") is { } m5) { bt = m5; pc.Manual = true; }
        pc.DiaBB = bb.D; pc.SBB = bb.S; pc.DiaBT = bt.D; pc.SBT = bt.S;
        pc.DiaDg = new double[] { 10, 12, 14, 16 }.First(d => Urim.Area(d) >= 0.5 * Urim.Area(pc.DiaH) - 1e-6);
        // prerja te baza
        double asT = Math.Max(pc.Area(pc.DiaVW, pc.SVW), pc.Area(pc.DiaVE, pc.SVE)), dd = Math.Min(dW, dE);
        double kk = Math.Min(2, 1 + Math.Sqrt(200 / dd)), rho = Math.Min(0.02, asT / (1000 * dd));
        pc.VRdc = Math.Max(0.18 / 1.5 * kk * Math.Pow(100 * rho * fck, 1.0 / 3), 0.035 * Math.Pow(kk, 1.5) * Math.Sqrt(fck)) * dd;
        // UPL (bosh + ujë nëntokësor)
        double ox = pc.Lx + pc.T[0] + pc.T[1], oy = pc.Ly + pc.T[2] + pc.T[3];
        double aOut = (ox + 2 * pc.Proj) * (oy + 2 * pc.Proj) / 1e6;
        double depth = (pc.H + hb) / 1000;
        if (zw >= 0 && zw < depth && !pc.Suspended)
        {
            pc.Upl = 10 * (depth - zw) * aOut;
            double vc = aOut * hb / 1000 + (ox * oy - pc.Lx * pc.Ly) / 1e6 * pc.H / 1000;
            double soil = pc.Proj > 0 ? (aOut - ox * oy / 1e6) * pc.H / 1000 * (g - 10) : 0;
            pc.Stb = 25 * vc + soil;
        }

        Bars(pc, r);

        // ---- kontrollet
        var ch = pc.Checks;
        double hwMin = MinWall(pc.H);
        ch.Add(new("Trashësia e murit hw", "R-PI2", $"{pc.TText} cm", $"≥ {Num.Cm(hwMin)} cm (H = {Num.Cm(pc.H)})", tn >= hwMin - 0.5, $"hw = {Num.Cm(hwMin)} cm"));
        double hbMin = Math.Max(tw, 250);
        ch.Add(new("Trashësia e fundit hb", "R-PI2", $"{Num.Cm(hb)} cm", $"≥ {Num.Cm(hbMin)} cm", hb >= hbMin - 0.5, $"hb = {Num.Cm(hbMin)} cm"));
        if (!pc.Suspended)
            ch.Add(new($"Vertikalet nga dheu – rasti A (MEd = {pc.MA:0.0} kNm/m)", "EC2 6.1 / R-PI3", $"{pc.Area(pc.DiaVE, pc.SVE):0} mm²/m",
                       $"≥ {Math.Max(pc.AsReqE, pc.AsMinWall):0} mm²/m", pc.Area(pc.DiaVE, pc.SVE) >= Math.Max(pc.AsReqE, pc.AsMinWall) - 1, "rrit Ø ose dendëso"));
        ch.Add(new($"Vertikalet nga uji – rasti B (MEd = {pc.MB:0.0} kNm/m)", "EC2 6.1 / R-PI3", $"{pc.Area(pc.DiaVW, pc.SVW):0} mm²/m",
                   $"≥ {Math.Max(pc.AsReqW, pc.AsMinWall):0} mm²/m", pc.Area(pc.DiaVW, pc.SVW) >= Math.Max(pc.AsReqW, pc.AsMinWall) - 1, "rrit Ø ose dendëso"));
        ch.Add(new("Horizontalet ≥ As,min (ngurtësimi)", "EC2 7.3.2 / R-PI4", $"{pc.Area(pc.DiaH, pc.SH):0} mm²/m", $"≥ {pc.AsMinWall:0} mm²/m",
                   pc.Area(pc.DiaH, pc.SH) >= pc.AsMinWall - 1, "Ø12/15 → Ø14/15"));
        double smax = r.PoolMaxSpacing;
        ch.Add(new("Hapi i shufrave", "R-PI4", $"{new[] { pc.SVW, pc.SVE, pc.SH, pc.SBB, pc.SBT }.Max():0} mm", $"≤ {smax:0} mm",
                   new[] { pc.SVW, pc.SVE, pc.SH, pc.SBB, pc.SBT }.Max() <= smax + 0.5, $"hapi ≤ {smax:0}"));
        ch.Add(new($"Plasaritja nga pengimi i bazës (T1 = {t1:0} °C)", "EN 1992-3 M.1 / R-PI5", $"wk = {pc.WkRestraint:0.000} mm", $"≤ wk1 = {pc.Wk1:0.000} mm",
                   pc.WkRestraint <= pc.Wk1 + 1e-6, "dendëso horizontalet"));
        ch.Add(new("Plasaritja nga përkulja, faqja e ujit", "EC2 7.3.4 / R-PI5", $"wk = {pc.WkFlexW:0.000} mm", $"≤ {pc.Wk1:0.000} mm", pc.WkFlexW <= pc.Wk1 + 1e-6, "dendëso vertikalet e ujit"));
        if (!pc.Suspended)
            ch.Add(new("Plasaritja nga përkulja, faqja e dheut", "EC2 7.3.4 / R-PI5", $"wk = {pc.WkFlexE:0.000} mm", $"≤ {pc.Wk1:0.000} mm", pc.WkFlexE <= pc.Wk1 + 1e-6, "dendëso vertikalet e dheut"));
        double vEd = Math.Max(pc.VA, pc.VB);
        ch.Add(new("Prerja te baza VEd ≤ VRd,c", "EC2 6.2.2", $"{vEd:0.0} kN/m", $"≤ {pc.VRdc:0.0} kN/m", vEd <= pc.VRdc + 0.05, "rrit hw"));
        ch.Add(new("Fundi: rrjetat ≥ As,min dhe momenti i murit", "EC2 7.3.2 / R-PI4", $"poshtë {pc.Area(pc.DiaBB, pc.SBB):0}, sipër {pc.Area(pc.DiaBT, pc.SBT):0} mm²/m",
                   $"≥ {pc.AsMinBot:0} mm²/m", Math.Min(pc.Area(pc.DiaBB, pc.SBB), pc.Area(pc.DiaBT, pc.SBT)) >= pc.AsMinBot - 1, "rrit rrjetën e fundit"));
        // e varur: momenti i fundit mes mbështetjeve nuk llogaritet këtu; rreshti kalon vetëm kur të dy rrjetat e fundit janë dhënë me dorë
        if (pc.Suspended)
        {
            bool given = ManualValues.Mesh(man, "fundi poshtë") is not null && ManualValues.Mesh(man, "fundi sipër") is not null;
            ch.Add(new("Fundi i varur mes mbështetjeve", "EC2 6.1, 6.4", given ? "rrjetat e fundit me dorë" : "përkulja dhe shpimi nuk llogariten nga programi",
                       $"q = {1.35 * (25 * hb / 1000 + 10 * pc.Hw / 1000):0} kN/m² (pesha + uji), nga MIDAS", given, "llogarit fundin dhe muret si trarë të lartë në MIDAS, pastaj jep rrjetën poshtë dhe sipër me dorë"));
        }
        if (!double.IsNaN(pc.Upl))
            ch.Add(new("Ngritja nga uji nëntokësor (bosh)", "EN 1997-1 2.4.7.4 / R-PI11", $"Vdst = {pc.Upl:0} kN", $"≤ 0.9·G = {0.9 * pc.Stb:0} kN",
                       pc.Upl <= 0.9 * pc.Stb + 0.5, "dalje e fundit 50 cm jashtë murit me dhé sipër, fund më i trashë ose ankera/drenazh"));
        else if (!pc.Suspended) pc.Warnings.Add("uji nëntokësor nuk është dhënë (rregulli WaterDepth): kontrollo ngritjen UPL kur ka ujë");
        if (fck < 30) pc.Warnings.Add($"betoni {pc.Concrete}: pishina kërkon C30/37 XD2, w/c ≤ 0.50 (EN 206, EC2 Aneksi E)");
        if (r.PoolTightness >= 2) pc.Warnings.Add("klasa 2 e papërshkueshmërisë: zona e shtypur ≥ min(50 mm, 0.2h) ose membranë/veshje e nevojshme");
        if (pc.Suspended) pc.Warnings.Add("pishinë e varur: fundi dhe muret mbahen nga trarët/kolonat poshtë – muret si trarë të lartë, ulja ≤ l/500, masa konvektive EN 1998-4 (kontroll në MIDAS)");
        if (tn < 300) pc.Warnings.Add($"hw = {Num.Cm(tn)} cm < 30 cm: pa shirit PVC në mes – nyja me kordon hidrofil (≥ 75 mm beton nga secila faqe)");
    }

    // ------------------------------------------------------------------------------------------------------------
    // shufrat
    // ------------------------------------------------------------------------------------------------------------

    static double Len(List<P2> pts) { double s = 0; for (int i = 1; i < pts.Count; i++) s += (pts[i] - pts[i - 1]).Len; return s; }

    static PitBar Bar(string name, double dia, double spacing, int count, List<P2> path, string note = "", BarRole role = BarRole.Long)
    {
        double len = Num.Up(Len(path), 50);
        return new PitBar
        {
            Name = name, Shape = path.Count > 2 ? "e përkulur" : "drejt", Role = role, Dia = dia, Spacing = spacing, Count = count, Length = len,
            Path = path, Text = string.Join("+", Enumerable.Range(1, path.Count - 1).Select(i => Num.Cm((path[i] - path[i - 1]).Len))), Note = note,
            Sketch = Edit.DrawnBars.ProfileSketch(path, false),
        };
    }

    /// <summary>Shufër e drejtë L → copa ≤ 12 m me mbivendosje (numri i copave për shufër).</summary>
    static List<(double L, int N)> Split(double l, double lap, double max)
    {
        if (l <= max) return new() { (l, 1) };
        int n = (int)Math.Ceiling((l - lap) / (max - lap));
        double lp = Num.Up((l + (n - 1) * lap) / n, 50);
        return new() { (lp, n) };
    }

    static void Bars(PoolCase pc, Urim r)
    {
        double hb = pc.Hb, top = pc.ZWallTop, ct = 50;
        double Lbd(double d) => Math.Max(Num.Up(Eurocode.LbRqd(d, r.Fck, r.Fyk), 50), 40 * d);
        double Lap(double d) => Num.Up(r.Lap(d), 50);
        double tx = pc.T[0] + pc.T[1], ty = pc.T[2] + pc.T[3], perIn = 2 * (pc.Lx + pc.Ly);
        // gjatësia e mureve me trashësi t: e brendshme + pjesa e mureve fqinje (1 = deri te faqja e jashtme, 0.5 = deri te boshti)
        double Per(double t, double f) => Enumerable.Range(0, 4).Where(k => pc.T[k] == t).Sum(k => k < 2 ? pc.Ly + f * ty : pc.Lx + f * tx);
        int Rows(double s) => (int)Math.Floor((pc.H - 50 - 75) / s + 1e-9) + 1;
        // 1. vertikalet nga uji: këmba në rrjetën e poshtme drejt qendrës ≥ lbd
        {
            double x = pc.XVW, z0 = pc.ZBY + pc.DiaBB / 2 + pc.DiaVW / 2 + 1;
            var path = new List<P2> { new(x + Lbd(pc.DiaVW), z0), new(x, z0), new(x, top - ct) };
            pc.Bars.Add(Bar("vertikale faqja e ujit (fitila L)", pc.DiaVW, pc.SVW, (int)Math.Ceiling(perIn / pc.SVW), path, "këmba drejt qendrës ≥ lbd"));
        }
        // 2. vertikalet nga dheu: këmba në rrjetën e poshtme drejt qendrës (qoshja që mbyll, rasti A)
        foreach (double t in pc.Ts)
        {
            double x = pc.XVE(t), z0 = pc.ZBY + pc.DiaBB / 2 + pc.DiaVE / 2 + 1;
            double leg = Math.Max(Lbd(pc.DiaVE), t + 300);
            var path = new List<P2> { new(x + leg, z0), new(x, z0), new(x, top - ct) };
            pc.Bars.Add(Bar(pc.Nm("vertikale faqja e dheut (fitila L)", t), pc.DiaVE, pc.SVE, (int)Math.Ceiling(Per(t, 1) / pc.SVE), path, "rreth qoshes së jashtme"));
        }
        // 3–4. horizontalet: faqja e ujit dhe e dheut, muret e gjata dhe të shkurtra (shtresa e jashtme)
        int rows = Rows(pc.SH);
        double lapH = Lap(pc.DiaH);
        foreach (var (name, l, face) in new[]
                 {
                     ("horizontale uji – muret e gjata", pc.Lx - 2 * pc.CW, "ujë"), ("horizontale uji – muret e shkurtra", pc.Ly - 2 * pc.CW, "ujë"),
                     ("horizontale dheu – muret e gjata", pc.Lx + tx - 2 * pc.CE, "dhé"), ("horizontale dheu – muret e shkurtra", pc.Ly + ty - 2 * pc.CE, "dhé"),
                 })
        {
            foreach (var (lp, np) in Split(l, lapH, r.MaxBarLength))
                pc.Bars.Add(Bar(name, pc.DiaH, pc.SH, 2 * rows * np, new List<P2> { new(0, 0), new(lp, 0) }, np > 1 ? $"{np} copa, mbivendosje {Num.Cm(lapH)}" : "", BarRole.Long));
        }
        // 5. U horizontale te qoshet vertikale (2 për qoshe në çdo rresht), këmbët l0 = 60Ø
        foreach (double t in pc.Ts)
        {
            double leg = Math.Max(Num.Up(60 * pc.DiaH, 50), lapH), w = t - pc.CW - pc.CE - pc.DiaH;
            var path = new List<P2> { new(leg, 0), new(0, 0), new(0, w), new(leg, w) };
            pc.Bars.Add(Bar(pc.Nm("U horizontale te qoshet", t), pc.DiaH, pc.SH, 2 * rows * pc.T.Count(q => q == t), path, "këmbët 60Ø, 2 për qoshe"));
        }
        // 6–7. shufrat e pjerrësimit: segmenti paralel me pjerrësimin 15×15 (mbulesa e ujit), këmbët ≥ lbd brenda shtresave të faqes së ujit
        {
            double dg = pc.DiaDg, leg = Lbd(dg), hc = r.PoolHaunch;
            double K = hc - (pc.CW + dg / 2) * Math.Sqrt(2);
            double eW = pc.CW + pc.DiaH + pc.DiaVW + dg / 2;                 // thellësia në mur (brenda vertikaleve të ujit)
            double eB = pc.CT + 2 * pc.DiaBT + dg / 2;                       // thellësia në fund (nën rrjetën e sipërme)
            // qoshet vertikale (plan): muri B në x < 0, muri A në y < 0
            var pv = new List<P2> { new(-eW, K + eW + leg), new(-eW, K + eW), new(K + eW, -eW), new(K + eW + leg, -eW) };
            pc.Bars.Add(Bar("diagonale te qoshet vertikale", dg, pc.SH, 4 * rows, pv, $"As ≥ 0.5·As,h, pjerrësim {Num.Cm(hc)}×{Num.Cm(hc)}"));
            // nyja mur–fund (prerje): x nga faqja e ujit, z nga poshtë
            var pj = new List<P2> { new(-eW, hb + K + eW + leg), new(-eW, hb + K + eW), new(K + eB, hb - eB), new(K + eB + leg, hb - eB) };
            pc.Bars.Add(Bar("diagonale mur–fund", dg, pc.SVW, (int)Math.Ceiling(perIn / pc.SVW), pj, $"pjerrësim {Num.Cm(hc)}×{Num.Cm(hc)}"));
        }
        // 8. U në majë të murit (si vertikalet), këmbët l0
        foreach (double t in pc.Ts)
        {
            double dU = Math.Max(pc.DiaVW, pc.DiaVE), sU = Math.Min(pc.SVW, pc.SVE), leg = Lap(dU);
            // këmbët e U-së në kontakt me vertikalet, nga brenda (mbivendosje l0)
            double xi = pc.XVW - pc.DiaVW / 2 - dU / 2 - 1, xo = pc.XVE(t) + pc.DiaVE / 2 + dU / 2 + 1;
            double zt = top - ct + 10;
            var path = new List<P2> { new(xo, zt - leg), new(xo, zt), new(xi, zt), new(xi, zt - leg) };
            pc.Bars.Add(Bar(pc.Nm("U në majë të murit", t), dU, sU, (int)Math.Ceiling(Per(t, 0.5) / sU), path, "mbyll majën"));
        }
        // 9. 2Ø12 gjatësore brenda U-së së majës
        {
            foreach (var (name, l) in new[] { ("muret e gjata", pc.Lx + tx - 2 * pc.CE), ("muret e shkurtra", pc.Ly + ty - 2 * pc.CE) })
            {
                var (lp, np) = Split(l, Lap(12), r.MaxBarLength)[0];
                pc.Bars.Add(Bar("2Ø12 në majë – " + name, 12, 0, 2 * 2 * np, new List<P2> { new(0, 0), new(lp, 0) }, "brenda U-së" + (np > 1 ? $", {np} copa, mbivendosje {Num.Cm(Lap(12))}" : "")));
            }
        }
        // 10–13. fundi: poshtë X/Y drejt; sipër X/Y me këmbë lart te faqja e jashtme e murit ≥ lbd (qoshja që hap, rasti B)
        double cSide = 50;
        double wX = pc.Lx + tx + 2 * pc.Proj, wY = pc.Ly + ty + 2 * pc.Proj;
        foreach (var (name, k, inner, across, z, dia, s, isTop) in new[]
                 {
                     ("fundi poshtë X", 0, pc.Lx, wY, pc.ZBX, pc.DiaBB, pc.SBB, false), ("fundi poshtë Y", 2, pc.Ly, wX, pc.ZBY, pc.DiaBB, pc.SBB, false),
                     ("fundi sipër X", 0, pc.Lx, wY, pc.ZTX, pc.DiaBT, pc.SBT, true), ("fundi sipër Y", 2, pc.Ly, wX, pc.ZTY, pc.DiaBT, pc.SBT, true),
                 })
        {
            int cnt = (int)Math.Floor((across - 2 * cSide) / s + 1e-9) + 1;
            double x0 = -pc.T[k] - pc.Proj + cSide, x1 = inner + pc.T[k + 1] + pc.Proj - cSide;
            List<P2> path;
            if (isTop && pc.Proj < 50)
            {
                double leg = Math.Max(Lbd(dia) - 0, 300);
                double off = pc.CE + pc.DiaH + Math.Max(pc.DiaVE, 12) + dia / 2 + 2, xo0 = -pc.T[k] + off, xo1 = inner + pc.T[k + 1] - off;
                path = new List<P2> { new(xo0, z + leg), new(xo0, z), new(xo1, z), new(xo1, z + leg) };
            }
            else if (isTop)
                path = new List<P2> { new(x0, z - (z - pc.ZBX) + 0), new(x0, z), new(x1, z), new(x1, pc.ZBX) };
            else path = new List<P2> { new(x0, z), new(x1, z) };
            double l = Len(path);
            if (l > r.MaxBarLength)
            {
                double lap = Lap(dia);
                var (lp, np) = Split(l, lap, r.MaxBarLength)[0];
                // sipër: dy copat e skajeve me nga një këmbë, të mesit drejt; poshtë: të gjitha drejt
                string note = $"{np} copa, mbivendosje {Num.Cm(lap)}"; double leg = Math.Abs(path[0].Y - path[1].Y);
                pc.Bars.Add(Bar(name, dia, s, isTop ? 2 * cnt : cnt * np, isTop ? new List<P2> { path[0], path[1], new(path[1].X + lp - leg, z) } : new List<P2> { new(x0, z), new(x0 + lp, z) }, note));
                if (isTop && np > 2) pc.Bars.Add(Bar(name + " – copa e mesit", dia, s, cnt * (np - 2), new List<P2> { new(0, z), new(lp, z) }, note));
            }
            else pc.Bars.Add(Bar(name, dia, s, cnt, path, isTop ? "këmbët lart në mur ≥ lbd" : ""));
        }
        // 14. U në skajin e fundit kur del jashtë murit (EC2 9.3.1.4)
        if (pc.Proj >= 50)
        {
            double hU = pc.ZTX - pc.ZBX, leg = Math.Max(Num.Up(2 * hb, 50), 400);
            double xL = -pc.T[0] - pc.Proj + 30;
            var path = new List<P2> { new(xL + leg, pc.ZBX), new(xL, pc.ZBX), new(xL, pc.ZTX), new(xL + leg, pc.ZTX) };
            pc.Bars.Add(Bar("U në skajin e fundit", 12, 150, (int)Math.Ceiling(2 * (wX + wY) / 150), path, "EC2 9.3.1.4"));
        }
        // 15. kalorësit e rrjetës së sipërme të fundit (1/m²), lidhëse e mbyllur
        {
            double hc = pc.ZTY - pc.DiaBT / 2 - (pc.ZBY + pc.DiaBB / 2) - 12;
            var path = new List<P2> { new(-150, 0), new(0, 0), new(0, hc), new(250, hc), new(250, 0), new(400, 0) };
            int cnt = (int)Math.Ceiling(pc.Lx * pc.Ly / 1e6);
            pc.Bars.Add(Bar("kalorës për rrjetën e sipërme", 12, 0, cnt, path, "1 copë/m²", BarRole.Other));
        }
        int nr = 1;
        foreach (var b in pc.Bars) b.Nr = nr++;
    }
}
