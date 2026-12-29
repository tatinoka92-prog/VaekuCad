using Vk.Core.Analysis;
using Vk.Core.Checks;

namespace Vk.Core.Rules;

/// <summary>Një pozicion me shufrat e veta në hapësirë: nga këto dalin gjatësitë, planet, prerjet dhe pamja 3D.</summary>
public sealed class CurveSet
{
    public PitBar Bar { get; init; } = new();
    public List<List<P3>> Lines { get; } = new();
    /// <summary>Vendi i shufrave tërthore në prerjen e shpalosur (s, z nga nisja e krahut).</summary>
    public List<P2> Marks { get; } = new();
    public bool Top { get; init; }
    public bool Cross { get; init; }
    public bool Closed { get; init; }
    /// <summary>Këmba e krahut (0 = e para); −1 = gjithë krahu.</summary>
    public int Leg { get; init; } = -1;
    /// <summary>Shufrat e shkurtra që lidhin krahun me pllakën e skajit.</summary>
    public bool Knee { get; init; }
}

/// <summary>Krahu helikoidal ose me shkelës të kthyer: analiza, hekuri dhe kontrollet.</summary>
public sealed class CurveDesign
{
    public CurvedFlight F { get; init; } = new();
    public string Mark => F.Mark;
    public string Level => F.Level;
    public string LevelTo { get; init; } = "";
    public List<string> Levels { get; } = new();
    public List<string> Ids { get; } = new();
    public List<string> Flights { get; } = new();
    public List<CurvedFlight> All { get; } = new();
    public int Same { get; set; } = 1;
    public string At { get; set; } = "";
    public string Concrete { get; init; } = "";
    public string Key { get; set; } = "";
    public List<string> Floors => Levels.Distinct().ToList();
    /// <summary>Krahu i shpalosur përgjatë vijës së ecjes, me të njëjtat gjunjë si krahu i drejtë (prerja gjatësore).</summary>
    public FlightDesign Line { get; set; } = new();
    public CurvedForces Forces { get; set; } = new();
    public double Cover { get; init; }
    public double PFlight { get; set; }
    public double PLanding { get; set; }
    public double DiaB { get; set; }
    public double SB { get; set; }
    public double DiaT { get; set; }
    public double ST { get; set; }
    /// <summary>Stafat e mbyllura (te copat e drejta dhe te krahu helikoidal).</summary>
    public double DiaD { get; set; }
    public double SD { get; set; }
    public double D { get; set; }
    public double VRdc { get; set; }
    public double AsMin { get; set; }
    public bool Manual { get; set; }
    public double AsProvB => Urim.Area(DiaB) * 1000 / SB;
    public double AsProvT => Urim.Area(DiaT) * 1000 / ST;
    public double AsProvD => Urim.Area(DiaD) * 1000 / SD;
    public List<CurveSet> Sets { get; } = new();
    public List<StairPlate> Landings { get; } = new();
    public List<CheckLine> Checks { get; } = new();
    public List<string> Warnings { get; } = new();
    public double TNeed { get; set; }
    public bool Fail => Checks.Any(c => !c.Ok);
    public string Why => string.Join(", ", Checks.Where(c => !c.Ok).Select(c => c.Name.Split(" (")[0]));
    public IEnumerable<PitBar> Bars => Sets.Select(s => s.Bar);
    public double Weight => Bars.Sum(b => b.Weight) * Same;
    public string Title => $"{Mark} {Level} → {LevelTo}" + (At.Length > 0 ? $" ({At})" : "");
}

/// <summary>
/// Armimi i krahëve helikoidalë dhe me shkelës të kthyer (docs/SHKALLET_MODELET.md §4, §9):
/// - krahu helikoidal: sipërfaqe në hapësirë me elementë të fundmë (përkulja, përdredhja, përkulja anësore dhe forca normale bashkë);
///   krahu i kthyer: pllakë në planin e vet;
/// - skajet: një herë të inkastruara te pllakat e kateve (hekuri sipër), një herë me kthimin 70 % të lirë (hekuri poshtë); muret që prekin
///   krahun anash e mbajnë, me shufra të lidhura në mur;
/// - kryesoret poshtë dhe sipër përgjatë gjithë krahut: te helikoidalja sipas rrezes, te krahu i kthyer drejt në çdo këmbë, deri te faqja e
///   jashtme e kthesës, ku shufrat e dy këmbëve kryqëzohen; stafa të mbyllura tërthore; gjunjët te pllakat si te krahu i drejtë.
/// </summary>
public static class StairCurve
{
    public static bool Is(Element e) => StairForms.IsFlight(e) && StairForms.Of(e) is StairForm.Helikoidale or StairForm.Kthyer && e.Outline.Count >= 3;

    static bool Reads(Element e) => StairForms.Of(e) switch { StairForm.Helikoidale => StairForms.Curved(e), StairForm.Kthyer => StairForms.WinderWalk(e) is not null, _ => false };

    /// <summary>Krahët që lexohen si helikoidalë ose të kthyer, me pllakat e skajeve.</summary>
    public static List<CurvedFlight> Flights(VkProject p, Urim r)
    {
        var all = p.Of(Cat.Stair).Where(e => e.Outline.Count >= 3).ToList(); var mine = all.Where(e => Is(e) && Reads(e)).ToList(); if (mine.Count == 0) return new();
        var land = all.Where(e => !StairForms.IsFlight(e)).ToList(); var book = new LevelBook(p); var marks = StairTowers.Marks(p);
        return mine.Select(e => CurvedFlight.Of(p, r, e, land, book.For(e), marks[e.Id])).Where(f => f is not null).Select(f => f!).ToList();
    }

    public static List<CurveDesign> Run(VkProject p, Urim r, List<string>? log = null)
    {
        r = r.For(p.Info); var res = new List<CurveDesign>(); var flights = Flights(p, r); if (flights.Count == 0) return res;
        var straight = StairDesign.Flights(p, r).Where(f => f.Form == StairForm.Monolit).SelectMany(f => new[] { f.Lower, f.Upper }).Where(x => x.Landing).Select(x => x.Id).ToHashSet();
        var book = new LevelBook(p); var walls = p.Of(Cat.Wall).ToList();
        foreach (var f in flights.OrderBy(f => f.Mark).ThenBy(f => f.Z0).ThenBy(f => f.Id))
        {
            var rc = r.Of(p, new[] { f.Id }); var levels = book.Of(p.TowerAt(f.At(f.Len / 2, 0))?.Name ?? ""); var man = StairDesign.Hand(p.Manual, f.Mark, new[] { f.Id });
            string to = levels.FirstOrDefault(l => Math.Abs(l.Elev - f.Z1) < 60)?.Name ?? Num.Level(f.Z1); var side = r.StairWallHold ? walls : null;
            var c = Design(p, rc, f, side, man, to);
            // mbështetja që mungon në model nuk zgjidhet me trashësi: këshilla del vetëm nga kontrollet e tjera
            static bool Weak(CurveDesign x) => x.Checks.Any(k => !k.Ok && !k.Name.StartsWith("Mbështetja"));
            if (Weak(c))
            {
                for (double t = Math.Ceiling(f.T / 10 + 0.05) * 10; t <= f.T + 200 && c.TNeed == 0; t += 10) if (!Weak(Design(p, rc, f.With(t), side, man, to))) c.TNeed = t;
                if (c.TNeed > 0) for (int j = 0; j < c.Checks.Count; j++) if (!c.Checks[j].Ok && c.Checks[j].Fix.StartsWith("rrit t")) c.Checks[j] = c.Checks[j] with { Fix = $"rrit t në {Num.Cm(c.TNeed)} cm" };
                c.Warnings.Insert(0, $"krahu nuk kalon me t = {Num.Cm(f.T)} cm ({c.Why}): " + (c.TNeed > 0 ? $"duhen t = {Num.Cm(c.TNeed)} cm – rrite pllakën te modeli ose shto një mbështetje." : "nuk mjafton as pllaka më e trashë; vër një mur ose tra anash ose te kthesa."));
            }
            // pushimet që i kanë edhe krahët e drejtë armohen atje
            foreach (var ld in new[] { f.Lower, f.Upper }.Where(x => x.Landing && straight.Add(x.Id))) { c.Landings.Add(ld); c.Ids.Add(ld.Id); Landing(c, rc, ld); }
            c.Ids.Add(f.Id); c.Flights.Add(f.Id); c.All.Add(f); c.Levels.Add(f.Level); Number(c);
            c.Key = rc.Own + $"{f.Mark}|{f.Helical}|{f.N}|{Num.K(f.R, 1)}|{Num.K(f.G, 1)}|{Num.K(f.B, 10)}|{f.T}|{Num.K(c.Forces.SideLen, 10)}|{Shape(f)}|" + string.Join(",", c.Bars.Select(b => $"{b.Dia}/{Num.K(b.Spacing, 1)}/{b.Count}/{Num.K(b.Length, 5)}"));
            p.Chosen.TryAdd($"{StairDesign.Kind}:{StairDesign.Key(f.Mark)}", Chosen(c));
            if (res.FirstOrDefault(x => x.Key == c.Key) is { } same) { same.Same++; same.Levels.AddRange(c.Levels); same.Ids.AddRange(c.Ids); same.Flights.AddRange(c.Flights); same.All.AddRange(c.All); continue; }
            res.Add(c);
        }
        foreach (var c in res) if (res.Any(x => x != c && x.Mark == c.Mark && x.Levels.Intersect(c.Levels).Any())) c.At = GridRef.Label(p, Geo.BoundsOf(c.F.Outline).Center, 1e9);
        log?.Add($"Shkallët helikoidale dhe të kthyera: {flights.Count} krahë, {res.Count} tipe, {res.Sum(c => c.Weight):0} kg hekur" + (res.Any(c => c.Fail) ? $"; NUK KALOJNË: {string.Join(", ", res.Where(c => c.Fail).Select(c => c.Title))}" : "."));
        return res;

        // e njëjta formë në plan, pa vendin e saj; e pasqyruara mbetet tip më vete
        static string Shape(CurvedFlight f) => string.Join(";", Enumerable.Range(0, 9).Select(i => { var (a, d) = WinderPath.At(f.Walk, 0); var q = f.At(f.Len * i / 8, 0) - a; return $"{Num.K(q.Dot(d), 10)},{Num.K(q.Dot(d.Perp), 10)}"; }));
    }

    /// <summary>Tipi që ka këtë krah ose pushim.</summary>
    public static CurveDesign? Find(IEnumerable<CurveDesign> l, string id) => l.FirstOrDefault(c => c.Ids.Contains(id));

    /// <summary>Katet e një tipi nga poshtë lart, për vlerat me dorë të një kati të vetëm; i njëjti kat dy herë merr edhe vendin.</summary>
    public static List<(string Name, List<string> Flights)> Storeys(VkProject p, IEnumerable<CurveDesign> l)
    {
        var all = l.SelectMany(c => c.All).OrderBy(f => f.Z0).ThenBy(f => f.Id).ToList();
        return all.Select(f => (all.Count(x => x.Level == f.Level) > 1 ? $"{f.Level} ({GridRef.Label(p, Geo.BoundsOf(f.Outline).Center, 1e9)})" : f.Level, new List<string> { f.Id })).ToList();
    }

    /// <summary>Si quhet krahu te kontrolli: "krahu helikoidal" ose "krahu i kthyer".</summary>
    public static string Kind(CurveDesign c) => c.F.Helical ? "krahu helikoidal" : "krahu i kthyer";

    public static Dictionary<string, string> Chosen(CurveDesign c) => new() { ["kryesoret"] = $"Ø{c.DiaB:0}/{Num.Cm5(c.SB)}", ["sipër"] = $"Ø{c.DiaT:0}/{Num.Cm5(c.ST)}", ["shpërndarëse"] = $"Ø{c.DiaD:0}/{Num.Cm5(c.SD)}" };

    static CurveDesign Design(VkProject p, Urim r, CurvedFlight f, List<Element>? walls, IReadOnlyDictionary<string, string> man, string to)
    {
        double c = p.Info.CoverSlab, fck = r.Fck, fyk = r.Fyk, fyd = r.Fyd, fctm = Eurocode.Fctm(fck), ecm = StructModel.Ecm(r.Concrete ?? p.Info.Concrete); var cd = new CurveDesign { F = f, Cover = c, LevelTo = to, Concrete = r.Concrete ?? "" };
        // ngarkesat në plan (kN/m²)
        double g1 = 25 * (f.T / 1000 / f.CosA + f.R / 2000), tl = f.Upper.Landing ? f.Upper.T : f.Lower.Landing ? f.Lower.T : f.T, g2 = 25 * tl / 1000, qp = 0.3 * r.StairLive;
        cd.PFlight = 1.35 * (g1 + r.StairFinish) + 1.5 * r.StairLive; cd.PLanding = 1.35 * (g2 + r.StairFinish) + 1.5 * r.StairLive;
        double sMax = Math.Min(2 * f.T, f.Helical ? 150 : 200); var spac = new double[] { 200, 175, 150, 125, 100 }.Where(s => s <= sMax + 1e-6).ToList(); var dias = new double[] { 10, 12, 14, 16, 18, 20 };
        double dl = r.StairLinkDia, db = 12, dt = r.StairTopMinDia, sb = 150, st = 150, sd = r.StairLinkSpacing; CurvedForces fo = new();
        // krahu i kthyer: te kthesa shufrat e dy këmbëve janë njëra mbi tjetrën, llogaritet lartësia më e vogël
        double Depth() => f.T - c - dl - (f.Helical ? 0.5 : 1.5) * Math.Max(db, dt);
        bool hB = false, hT = false, hD = false;
        void Hand() { if (ManualValues.Mesh(man, "kryesoret") is { } a) { (db, sb) = (a.D, a.S); hB = true; } if (ManualValues.Mesh(man, "sipër") is { } b) { (dt, st) = (b.D, b.S); hT = true; } if (ManualValues.Mesh(man, "shpërndarëse") is { } d) { (dl, sd) = (d.D, d.S); hD = true; } cd.Manual = hB || hT || hD; }
        Hand(); double Min(double d) => Math.Max(0.26 * fctm / fyk, 0.0013) * 1000 * d; double lim = f.Len / 250;
        for (int it = 0; it < 14; it++)
        {
            double d = Depth(); var was = (db, sb, dt, st, dl, sd);
            fo = CurvedForces.Of(f, new(cd.PFlight, cd.PLanding, g1 + r.StairFinish + qp, g2 + r.StairFinish + qp, ecm, fck, fyd, 0.9 * d, d, Urim.Area(db) * 1000 / sb, Urim.Area(dt) * 1000 / st), walls); if (!fo.Stable) break;
            double boost = fo.Deflection > lim && it > 0 ? 1.15 : 1;
            if (!hB) (db, sb) = StairDesign.Pick(Math.Max(Math.Max(fo.LongB, Min(d)), boost > 1 && fo.MSpan >= fo.MSup ? Math.Min(boost * Urim.Area(db) * 1000 / sb, 2 * Math.Max(fo.LongB, Min(d))) : 0), dias.Where(x => x >= r.StairMinDia), spac);
            if (!hT) (dt, st) = StairDesign.Pick(Math.Max(Math.Max(fo.LongT, Min(d)), boost > 1 && fo.MSup > fo.MSpan ? Math.Min(boost * Urim.Area(dt) * 1000 / st, 2 * Math.Max(fo.LongT, Min(d))) : 0), dias.Where(x => x >= r.StairTopMinDia), spac.Where(s => s <= r.StairTopMaxSpacing + 1e-6));
            if (!hD) (dl, sd) = StairDesign.Pick(Math.Max(Math.Max(fo.CrossB, fo.CrossT), 0.2 * Math.Max(Urim.Area(db) / sb, Urim.Area(dt) / st) * 1000), new[] { r.StairLinkDia, 10, 12 }.Where(x => x >= r.StairLinkDia).Distinct(), new[] { r.StairLinkSpacing, 150, 125, 100 }.Where(s => s <= r.StairLinkSpacing + 1e-6).Distinct());
            if (was == (db, sb, dt, st, dl, sd)) break;
        }
        cd.Forces = fo; (cd.DiaB, cd.SB, cd.DiaT, cd.ST, cd.DiaD, cd.SD) = (db, sb, dt, st, dl, sd); cd.D = Depth(); cd.AsMin = Min(cd.D); double dv = f.T - c - dl - Math.Max(db, dt) / 2;
        double k = Math.Min(2, 1 + Math.Sqrt(200 / dv)), rho = Math.Min(0.02, Math.Min(cd.AsProvB, cd.AsProvT) / (1000 * dv)), sig = -Math.Min(fo.Pull, 3);
        cd.VRdc = Math.Max(0, Math.Max(0.12 * k * Math.Pow(100 * rho * fck, 1.0 / 3), 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(fck)) + 0.15 * sig) * dv;
        Line(p, cd, r); if (f.Helical) Helix(cd, r); else Winder(cd, r); if (fo.SideLen > 0) Dowels(cd, r);
        Check(cd, r, sMax, lim); return cd;
    }

    static void Check(CurveDesign cd, Urim r, double sMax, double lim)
    {
        var f = cd.F; var fo = cd.Forces; var ch = cd.Checks; double tMin = f.Helical ? 180 : 160, press = 0.36 * cd.D * r.Fcd;
        ch.Add(new("Skema e krahut", "R-SH21", !fo.Stable ? "krahu nuk qëndron" : fo.NeedsFix ? "inkastrim te skajet" : fo.SideLen > 0 ? $"skajet dhe muri anash {Num.F(fo.SideLen / 1000, "0.00")} m" : "skajet te pllakat", "mbështetje të mjaftueshme", fo.Stable,
            "krahu rrotullohet rreth mbështetjeve: vazhdoje pllakën te skajet ose vizato murin a traun që e mban anash"));
        ch.Add(new("Trashësia e pllakës t", "R-SH21", $"{Num.Cm(f.T)} cm", $"≥ {Num.Cm(tMin)} cm (dy rrjeta me stafa)", f.T >= tMin - 0.5, $"rrit t në {Num.Cm(tMin)} cm"));
        if (!fo.Stable) return;
        string M(double m) => Num.F(m, "0.0");
        ch.Add(new($"As poshtë (MEd = {M(fo.MSpan)} kNm/m, MT = {M(fo.MTwist)})", "EC2 6.1, 6.3", $"{cd.AsProvB:0} mm²/m", $"≥ {fo.LongB:0} mm²/m", cd.AsProvB >= fo.LongB - 1, $"rrit t ose hekurin: duhen {fo.LongB:0} mm²/m"));
        ch.Add(new($"As sipër te mbështetjet (MEd = {M(fo.MSup)} kNm/m)", "EC2 6.1, 6.3", $"{cd.AsProvT:0} mm²/m", $"≥ {fo.LongT:0} mm²/m", cd.AsProvT >= fo.LongT - 1, $"rrit t ose hekurin: duhen {fo.LongT:0} mm²/m"));
        ch.Add(new("As,min poshtë dhe sipër", "EC2 9.3.1.1 / 9.2.1.1", $"{Math.Min(cd.AsProvB, cd.AsProvT):0} mm²/m", $"≥ {cd.AsMin:0} mm²/m", Math.Min(cd.AsProvB, cd.AsProvT) >= cd.AsMin - 1, "dendëso hapin"));
        ch.Add(new("Hapi i kryesoreve", "EC2 9.3.1.1(3)", $"{Math.Max(cd.SB, cd.ST):0} mm", $"≤ {sMax:0} mm", Math.Max(cd.SB, cd.ST) <= sMax + 0.5, $"hapi ≤ {sMax:0} mm"));
        double cross = Math.Max(Math.Max(fo.CrossB, fo.CrossT), 0.2 * Math.Max(cd.AsProvB, cd.AsProvT));
        ch.Add(new("Shpërndarëset: stafat e mbyllura", "EC2 6.3, 9.3.1.1(2)", $"{cd.AsProvD:0} mm²/m për faqe", $"≥ {cross:0} mm²/m", cd.AsProvD >= cross - 1, "dendëso stafat"));
        ch.Add(new("Betoni në shtypje (përkulje, përdredhje dhe forca në plan)", "EC2 6.1", $"{fo.Press:0} kN/m", $"≤ {press:0} kN/m", fo.Press <= press + 0.5, "rrit t"));
        ch.Add(new("Prerja VEd ≤ VRd,c", "EC2 6.2.2", $"{fo.VEd:0.0} kN/m ({fo.VAt})", $"≤ {cd.VRdc:0.0} kN/m", fo.VEd <= cd.VRdc + 0.05, "rrit t"));
        // përdredhja: tubi me mure t_ef = A/u (EC2 6.3.2), θ = 45°; këmbët e stafave te dy skajet dhe betoni me prerjen bashkë
        double tb = f.B, tef = Math.Max(tb * f.T / (2 * (tb + f.T)), 2 * (cd.Cover + cd.DiaD + Math.Max(cd.DiaB, cd.DiaT) / 2)), ak = Math.Max(1, (tb - tef) * (f.T - tef)), leg = fo.TEd * 1e6 / (2 * ak * r.Fyd) * 1000, nu1 = 0.6 * (1 - r.Fck / 250), tmax = 2 * nu1 * r.Fcd * ak * tef * 0.5 / 1e6, vmax = nu1 * r.Fcd * 0.9 * cd.D * 0.5, use = fo.TEd / tmax + fo.VEd / vmax;
        ch.Add(new($"Përdredhja: këmbët e stafave (TEd = {Num.F(fo.TEd, "0.0")} kNm)", "EC2 6.3.2", $"{cd.AsProvD:0} mm²/m", $"≥ {leg:0} mm²/m", cd.AsProvD >= leg - 1, "dendëso stafat"));
        ch.Add(new("Përdredhja + prerja: TEd/TRd,max + VEd/VRd,max", "EC2 6.3.2(4)", Num.F(use, "0.00"), "≤ 1", use <= 1.0005, "rrit t"));
        ch.Add(new("Ulja nga elementët e fundmë", "EC2 7.4.1(4), 7.4.3", $"{Num.F(fo.Deflection, "0.0")} mm", $"≤ L/250 = {Num.F(lim, "0.0")} mm", fo.Deflection <= lim + 0.05, "rrit t me 1–2 cm ose hekurin"));
        ch.Add(new("Gjunjët: kryqëzim ≥ lbd pas faqeve", "R-SH9 / EC2 8.4.4", $"{Num.Cm(cd.Line.Knee.Got)} cm", $"≥ {Num.Cm(cd.Line.Knee.Need)} cm", cd.Line.Knee.Got >= cd.Line.Knee.Need - 5, "zgjat pushimin ose zgjidh Ø më të vogël me hap më të dendur"));
        foreach (var x in new[] { f.Lower, f.Upper }.Where(x => x.Missing))
            ch.Add(new("Mbështetja e krahut", "R-SH2", $"asgjë te {Num.Level(x.Z)}", "soletë, pushim, tra ose mur", false, "vizato soletën, pushimin ose traun ku mbështetet krahu; armimi supozon një pllakë që mungon në model"));
        double bl = 2 * f.R + f.G; if (bl is < 590 or > 660) cd.Warnings.Add($"2r + g = {Num.Cm(bl)} cm në vijën e ecjes, jashtë 60–65 cm (Blondel)");
        if (f.R > 177.5) cd.Warnings.Add($"r = {f.R / 10:0.0} cm > 17.5 cm");
        if (f.Helical && f.T < 200) cd.Warnings.Add("krah helikoidal nën 20 cm: stafat dhe dy rrjetat hyjnë ngushtë");
        if (fo.NeedsFix) cd.Warnings.Add("krahun e mban vetëm inkastrimi te pllakat e skajeve: hekuri sipër vazhdon në soletë dhe aty duhet tra ose pllakë që e merr momentin");
        if (fo.Uplift > 0.02 * fo.Load) cd.Warnings.Add($"njëri skaj ngrihet me {fo.Uplift:0} kN: kryesoret e të dy faqeve ankorohen në pllakën ose traun e skajit, që e mban me peshën e vet");
        if (f.Helical && Math.Max(fo.Low.H, fo.High.H) > 1) cd.Warnings.Add($"shtytja horizontale te skajet {Math.Max(fo.Low.H, fo.High.H):0} kN: e marrin soletat (lidhja me trarët e hapjes)");
        if (fo.SideLen > 0) cd.Warnings.Add("krahu mbështetet anash në mur: shufrat lidhëse lihen kur derdhet muri; me fugë te muri hiqe mbështetjen te Rregullat (RL-12)");
        foreach (var x in new[] { f.Lower, f.Upper }.Where(x => x.Landing && !x.SupportFound)) cd.Warnings.Add($"pushimi në {Num.Level(x.Z)}: pa mbështetje në model te skaji i largët – supozohet tra pushimi 25×40 ose mur");
    }

    // ------------------------------------------------------------------------------------------------------------ shufrat

    static double Len(IReadOnlyList<P3> l) { double s = 0; for (int i = 1; i < l.Count; i++) s += (l[i] - l[i - 1]).Len; return s; }

    /// <summary>Krahu i shpalosur përgjatë vijës së ecjes: gjunjët te pllakat dhe prerja gjatësore janë ato të krahut të drejtë.</summary>
    static void Line(VkProject p, CurveDesign cd, Urim r)
    {
        var f = cd.F; double lap = Num.Up(r.Lap((int)cd.DiaT), 50);
        var fd = new FlightDesign
        {
            F = new StairFlight { Id = f.Id, Mark = f.Mark, Type = f.Type, Level = f.Level, N = f.N, R = f.R, G = f.G, B = f.B, T = f.T, Z0 = f.Z0, Z1 = f.Z1, From = new(0, 0), To = new(f.Len, 0), W0 = -f.B / 2, W1 = f.B / 2, Outline = new() { new(0, -f.B / 2), new(f.Len, -f.B / 2), new(f.Len, f.B / 2), new(0, f.B / 2) }, Lower = f.Lower, Upper = f.Upper, Form = f.Helical ? StairForm.Helikoidale : StairForm.Kthyer },
            Cover = cd.Cover + cd.DiaD, L = f.Len + (f.Lower.Landing ? f.Lower.Depth : 0) + (f.Upper.Landing ? f.Upper.Depth : 0), DiaB = cd.DiaB, SB = cd.SB, DiaT = cd.DiaT, ST = cd.ST, DiaD = cd.DiaD, SD = cd.SD, SDT = cd.SD, D = cd.D,
            AsReq = cd.Forces.LongB, AsTopReq = cd.Forces.LongT, MonoLo = cd.Forces.MonoLo, MonoHi = cd.Forces.MonoHi, MSpan = cd.Forces.MSpan, VEd = cd.Forces.VEd, VRdc = cd.VRdc, PFlight = cd.PFlight, PLanding = cd.PLanding,
            Lbd = Math.Max(Num.Up(Eurocode.LbRqd(cd.DiaB, r.Fck, r.Fyk), 50), 40 * cd.DiaB),
        };
        // hekuri sipër shkon nga të dy gjunjët deri në mes, ku bashkohet me mbivendosje
        fd.ReachLo = fd.ReachHi = f.Len / 2 + lap * f.CosA / 2; StairDesign.BarsOf(fd, r); cd.Line = fd;
    }

    static List<double> Offsets(double b, double edge, double s, out double step) { int n = Math.Max(2, (int)Math.Ceiling((b - 2 * edge) / s - 1e-6) + 1); double h = step = (b - 2 * edge) / (n - 1); return Enumerable.Range(0, n).Select(i => -b / 2 + edge + h * i).ToList(); }

    /// <summary>Krahu helikoidal: çdo shufër e prerjes së shpalosur ndjek rrezen e vet; pjesa te pllakat vazhdon drejt.</summary>
    static void Helix(CurveDesign cd, Urim r)
    {
        var f = cd.F; double c = cd.Cover, cl = c + cd.DiaD;
        foreach (var b in cd.Line.Bars.Where(b => b.Path.Count > 1 && !b.Name.StartsWith("shp") && !b.Name.StartsWith("shtesë")))
        {
            bool top = b.Name.StartsWith("sipër"), knee = b.Name.StartsWith("poshtë") || b.Name.StartsWith("sipër soleta") || b.Name.StartsWith("sipër pushimi"); var ws = Offsets(f.B, cl + b.Dia / 2, top ? cd.ST : cd.SB, out _);
            double lap = Num.Up(r.Lap((int)b.Dia), 50);
            // shufrat më të gjata se 12 m ndahen: secila copë është pozicion më vete, me skicën dhe gjatësinë e saj
            foreach (var g in ws.SelectMany(w => { var l = Cut(Bend(f, b.Path, w), 11950, lap); return l.Select((x, i) => (Line: x, N: l.Count, I: i)); }).GroupBy(x => (x.N, x.I)).OrderBy(g => g.Key.N).ThenBy(g => g.Key.I))
            {
                var lines = g.Select(x => x.Line).ToList(); var path = b.Path; if (g.Key.N > 1) { double all = Rules.SlabBar.Len(path), one = (all + (g.Key.N - 1) * lap) / g.Key.N, a = g.Key.I * (one - lap); path = Edit.HandShape.Part(path, a, a + one); }
                var runs = lines.Select(l => new ArcRun(0, 0, Num.Up(Len(l), 50), path)).ToList(); double len = runs.Average(x => x.Length);
                var bar = new PitBar { Name = b.Name, Part = b.Part, Shape = "shkallë", Role = BarRole.Long, Dia = b.Dia, Spacing = top ? cd.ST : cd.SB, Count = lines.Count, Path = path, Text = g.Key.N > 1 ? StairDesign.SegText(path) : b.Text, Note = "e lakuar sipas rrezes", Sketch = Reach(g.Key.N > 1 ? Edit.DrawnBars.ProfileSketch(path, false) : b.Sketch, len), Runs = runs, Length = len };
                var set = new CurveSet { Bar = bar, Top = top, Knee = knee }; set.Lines.AddRange(lines); cd.Sets.Add(set);
            }
        }
        // stafat e mbyllura: radiale; hapi në anën e jashtme jo më i madh se 25 cm
        double out0 = Outer(f), sl = Math.Min(cd.SD, 250 / out0); int n = Math.Max(2, (int)Math.Ceiling(f.Len / sl - 1e-6) + 1); double z = f.Slope;
        Links(cd, r, "shpërndarëse: stafa të mbyllura", -1, Enumerable.Range(0, n).Select(i => { double s = f.Len * i / (n - 1); return (At: f.At(s, 0), N: WinderPath.At(f.Walk, s).Dir.Perp, Z: f.Z0 + z * s); }), f.B, f.Len / (n - 1));
        Extra(cd, r);
    }

    /// <summary>Sa zgjatet boshti në skajin e jashtëm (rrezja e jashtme / rrezja e boshtit).</summary>
    public static double Outer(CurvedFlight f) { double Side(double w) => Enumerable.Range(0, 48).Sum(i => (f.At(f.Len * (i + 1) / 48, w) - f.At(f.Len * i / 48, w)).Len); return Math.Max(1, Math.Max(Side(f.B / 2), Side(-f.B / 2)) / f.Len); }

    /// <summary>Rruga (s, z) e prerjes së shpalosur, e kthyer në hapësirë në largësinë w nga boshti; harku ndahet çdo 10 cm.</summary>
    static List<P3> Bend(CurvedFlight f, IReadOnlyList<P2> path, double w)
    {
        var res = new List<P3>(); void Add(double s, double z) { var q = f.At(s, w); res.Add(new(q.X, q.Y, f.Z0 + z)); }
        for (int i = 0; i < path.Count; i++)
        {
            if (i > 0) { var a = path[i - 1]; var b = path[i]; double lo = Math.Clamp(Math.Min(a.X, b.X), 0, f.Len), hi = Math.Clamp(Math.Max(a.X, b.X), 0, f.Len); int n = (int)Math.Ceiling((hi - lo) / 100); var at = n < 1 ? new List<double>() : Enumerable.Range(0, n + 1).Select(k => lo + (hi - lo) * k / n).Where(s => Math.Abs(s - a.X) > 1 && Math.Abs(s - b.X) > 1).ToList(); if (a.X > b.X) at.Reverse(); foreach (double s in at) Add(s, a.Y + (b.Y - a.Y) * (s - a.X) / (b.X - a.X)); }
            Add(path[i].X, path[i].Y);
        }
        return res;
    }

    /// <summary>Shufra më e gjatë se 12 m pritet në copa të barabarta me mbivendosje.</summary>
    /// <summary>Skica me brinjën e gjatë (ajo që ndryshon me rrezen) aq sa shuma të jetë gjatësia mesatare e shufrave.</summary>
    static List<P2> Reach(List<P2> sk, double len)
    {
        if (sk.Count < 2) return sk; int k = 1; for (int i = 2; i < sk.Count; i++) if ((sk[i] - sk[i - 1]).Len > (sk[k] - sk[k - 1]).Len) k = i; double now = (sk[k] - sk[k - 1]).Len, add = len - Rules.SlabBar.Len(sk); if (now + add < 100) return sk;
        var v = (sk[k] - sk[k - 1]).Unit * add; return sk.Select((q, i) => i >= k ? q + v : q).ToList();
    }

    static List<List<P3>> Cut(List<P3> l, double max, double lap)
    {
        double all = Len(l); if (all <= max) return new() { l }; int n = 2; while ((all + (n - 1) * lap) / n > max) n++; double one = (all + (n - 1) * lap) / n; var res = new List<List<P3>>();
        for (int i = 0; i < n; i++) res.Add(Piece(l, i * (one - lap), i * (one - lap) + one)); return res;
        static List<P3> Piece(List<P3> l, double a, double b)
        {
            var r = new List<P3>(); double s = 0;
            for (int i = 1; i < l.Count; i++) { double d = (l[i] - l[i - 1]).Len, e = s + d; if (e > a && s < b && d > 0) { if (r.Count == 0) r.Add(l[i - 1] + (l[i] - l[i - 1]) * Math.Max(0, (a - s) / d)); r.Add(l[i - 1] + (l[i] - l[i - 1]) * Math.Min(1, (b - s) / d)); } s = e; }
            return r;
        }
    }

    /// <summary>Lartësia e faqes: vija e shkelësve (faqja e sipërme e pllakës) te një pikë e planit; te pllakat e skajeve ajo e pllakës.</summary>
    static double Top(CurvedFlight f, P2 q) => f.Z0 + f.Slope * Math.Clamp(f.S(q), 0, f.Len);

    /// <summary>Krahu me shkelës të kthyer: në çdo këmbë shufra drejt nga pllaka ose faqja e jashtme e kthesës së mëparshme te faqja e jashtme e tjetrës.</summary>
    static void Winder(CurveDesign cd, Urim r)
    {
        var f = cd.F; double c = cd.Cover, cl = c + cd.DiaD, leg = Num.Round(f.Tv - 2 * cl, 10); var line = cd.Line.Bars; var p1 = line[0].Path; double half = f.Len / 2; char Name(int k) => (char)('a' + k);
        for (int k = 0; k < f.Legs.Count; k++)
        {
            var g = f.Legs[k]; var u = g.U; bool first = k == 0, last = k == f.Legs.Count - 1, wide = g.Len > 30; var mid = (g.R0 + g.L0 + g.R1 + g.L1) * 0.25; string nm = f.Legs.Count > 1 ? $" – këmba {Name(k)}" : "";
            foreach (bool top in new[] { false, true })
            {
                double dia = top ? cd.DiaT : cd.DiaB, off = cl + dia / 2 + (k % 2 == 1 ? dia : 0), sg = top ? -1 : 1; var ws = Offsets(g.W, cl + dia / 2, top ? cd.ST : cd.SB, out _); var lines = new List<List<P3>>();
                var lo = top ? line.First(b => b.Name.StartsWith("sipër te gjuri i poshtëm")).Path.Skip(1).Reverse().ToList() : p1.Where(q => q.X < half).ToList(); var hi = top ? line.First(b => b.Name.StartsWith("sipër te gjuri i sipërm")).Path.Skip(1).ToList() : p1.Where(q => q.X >= half).ToList();
                foreach (double w in ws)
                {
                    var o = mid + u.Perp * w; var pts = new List<P3>(); double Z(P2 q) => Top(f, q) + (top ? -off / f.CosA : off / f.CosA - f.Tv);
                    P2 a, b; double xa, xb;
                    if (first) { a = g.R0 + u.Perp * (w + g.W / 2); xa = lo.Max(q => q.X); foreach (var q in lo) { var s = a + u * q.X; pts.Add(new(s.X, s.Y, f.Z0 + q.Y)); } }
                    else { if (Geo.Ray(f.Outline, o, u * -1) is not { } h) continue; a = h; xa = cl + dia / 2; var s = a + u * xa; double z = Z(s); pts.Add(new(s.X, s.Y, z + sg * leg)); pts.Add(new(s.X, s.Y, z)); }
                    if (last) { b = g.R1 + u.Perp * (w + g.W / 2); xb = hi.Min(q => q.X) - f.Len; } else { if (Geo.Ray(f.Outline, o, u) is not { } h) continue; b = h; xb = -cl - dia / 2; }
                    // te kthesa pjerrësia ndryshon: pikat çdo 15 cm; te copa e drejtë mjaftojnë skajet
                    P2 s0 = a + u * xa, s1 = b + u * xb; double l = (s1 - s0).Dot(u); int n = Math.Max(1, (int)Math.Ceiling(l / 150)); for (int i = 1; i < n; i++) { var q = s0 + u * (l * i / n); double x = (q - (g.R0 + g.L0) / 2).Dot(u); if (x < -1 && !first || x > g.Len + 1 && !last) pts.Add(new(q.X, q.Y, Z(q))); }
                    // kufijtë e kthesës; te pllakat e skajeve shufra vazhdon me të njëjtën pjerrësi
                    for (int e = first ? 1 : 0; e < (last ? 1 : 2); e++) { double x = e == 0 ? 0 : g.Len; var q = s0 + u * ((g.R0 + g.L0) * 0.5 + u * x - s0).Dot(u); if ((q - s0).Dot(u) > 60 && (s1 - q).Dot(u) > 60) pts.Add(new(q.X, q.Y, Z(q))); }
                    int head = first ? lo.Count : 2; pts = pts.Take(head).Concat(pts.Skip(head).OrderBy(q => (q.XY - s0).Dot(u))).ToList();
                    if (last) foreach (var q in hi) { var s = b + u * (q.X - f.Len); pts.Add(new(s.X, s.Y, f.Z0 + q.Y)); }
                    else { double z = Z(s1); pts.Add(new(s1.X, s1.Y, z)); pts.Add(new(s1.X, s1.Y, z + sg * leg)); }
                    lines.Add(pts);
                }
                if (lines.Count == 0) continue;
                Straight(cd, (top ? "sipër" : "kryesoret poshtë") + nm, top ? "sipër" : "kryesoret", dia, top ? cd.ST : cd.SB, lines, u, top, k, false);
            }
            if (first) Knee(line.First(b => b.Name.StartsWith("sipër soleta") || b.Name.StartsWith("sipër pushimi")), g.R0, 0, true); if (last) Knee(line.First(b => b.Name.StartsWith("poshtë")), g.R1, f.Len, false);
            void Knee(PitBar b, P2 at, double s0, bool top) => Straight(cd, b.Name, b.Part!, b.Dia, b.Spacing, Offsets(g.W, cl + b.Dia / 2, b.Spacing, out _).Select(w => b.Path.Select(q => { var s = at + u.Perp * (w + g.W / 2) + u * (q.X - s0); return new P3(s.X, s.Y, f.Z0 + q.Y); }).ToList()).ToList(), u, top, k, true);
            if (g.Len > 150)
            {
                int n = Math.Max(2, (int)Math.Ceiling((g.Len - 60) / cd.SD - 1e-6) + 1); double st = (g.Len - 60) / (n - 1); var o0 = (g.R0 + g.L0) / 2;
                Links(cd, r, "shpërndarëse: stafa të mbyllura" + nm, k, Enumerable.Range(0, n).Select(i => { var q = o0 + u * (30 + st * i); return (q, u.Perp, Top(f, q)); }), g.W, st);
            }
        }
        Extra(cd, r);
    }

    /// <summary>Pozicioni i shufrave të drejta në plan: forma nga shufra e mesit, gjatësia mesatare kur kontura i pret ndryshe.</summary>
    static void Straight(CurveDesign cd, string name, string part, double dia, double spacing, List<List<P3>> lines, P2 u, bool top, int leg, bool knee)
    {
        var m = lines[lines.Count / 2]; var path = m.Select(q => new P2((q.XY - m[0].XY).Dot(u), q.Z - m[0].Z)).ToList(); double lo = lines.Min(Len), hi = lines.Max(Len), len = Num.Up(hi - lo > 60 ? lines.Average(Len) : hi, 50);
        // te tabela: brinjët kryesore, pa pikat e ndërmjetme të kthesës
        var key = Simplify(path); var bar = new PitBar { Name = name, Part = part, Shape = key.Count > 2 ? "shkallë" : "drejt", Role = BarRole.Long, Dia = dia, Spacing = spacing, Count = lines.Count, Length = len, Path = key, Text = StairDesign.SegText(key), Note = hi - lo > 60 ? "L mesatare" : knee ? "kryqëzim te gjuri" : "", Sketch = Edit.DrawnBars.ProfileSketch(key, false) };
        var set = new CurveSet { Bar = bar, Top = top, Leg = leg, Knee = knee }; set.Lines.AddRange(lines); cd.Sets.Add(set);
    }

    /// <summary>Hiq pikat ku rruga kthehet pak (≤ 12°): shufra përkulet lehtë në vend, nuk është kthesë e makinës.</summary>
    static List<P2> Simplify(List<P2> l)
    {
        var r = new List<P2>(l); for (int i = 1; i < r.Count - 1; ) { var a = r[i] - r[i - 1]; var b = r[i + 1] - r[i]; if (a.Len < 1 || b.Len < 1 || Math.Abs(Math.Atan2(a.Cross(b), a.Dot(b))) < 12 * Math.PI / 180) r.RemoveAt(i); else i++; } return r;
    }

    static void Links(CurveDesign cd, Urim r, string name, int leg, IEnumerable<(P2 At, P2 N, double Z)> at, double width, double step)
    {
        var f = cd.F; double c = cd.Cover, d = cd.DiaD, w = width - 2 * c, h = f.T - 2 * c; var lines = new List<List<P3>>();
        foreach (var (q, n, z) in at)
        {
            // pingul me pllakën: rrethi i stafës ndjek pjerrësinë
            var u = n.Perp * -1; double e = c + d / 2, sn = f.Slope * f.CosA; P3 P(double y, double t) { var v = q + n * y + u * (t * sn); return new(v.X, v.Y, z - t * f.CosA); }
            double y0 = width / 2 - e; lines.Add(new() { P(-y0, f.T - e), P(y0, f.T - e), P(y0, e), P(-y0, e) });
        }
        var o = new List<P2> { new(0, 0), new(w, 0), new(w, h), new(0, h) };
        var bar = new PitBar { Name = name, Part = "shpërndarëse", Shape = "stafe", Role = BarRole.Stirrup, Dia = d, Spacing = cd.SD, Count = lines.Count, Length = JoistDesign.StirrupLen(r, w, h, (int)d), Path = o, Sketch = JoistDesign.StirrupAxis(w, h, d), Text = $"{Num.Cm5(w)}×{Num.Cm5(h)}", Note = step < cd.SD - 10 ? $"në bosht çdo {Num.Cm(Num.Down(step, 10))} cm" : "" };
        var set = new CurveSet { Bar = bar, Cross = true, Closed = true, Leg = leg }; set.Lines.AddRange(lines); cd.Sets.Add(set);
    }

    /// <summary>2Ø8 te çdo gju konkav, tërthor (si te krahu i drejtë).</summary>
    static void Extra(CurveDesign cd, Urim r)
    {
        var f = cd.F; var fd = cd.Line; double c = cd.Cover, lw = Num.Up(f.B - 2 * c, 50), d = cd.DiaD; var marks = new List<P2>(); var hi = new StairDesign.Geom(fd.F).SoffitHi; var lines = new List<List<P3>>();
        foreach (var q in new[] { new P2(0, -fd.Cover - fd.DiaT - d / 2), hi + new P2(0, fd.Cover + fd.DiaB + d / 2) }) foreach (double dx in new[] { 0.0, 40 }) { P2 a = f.At(q.X + dx, -f.B / 2 + c), b = f.At(q.X + dx, f.B / 2 - c); lines.Add(new() { new(a.X, a.Y, f.Z0 + q.Y), new(b.X, b.Y, f.Z0 + q.Y) }); marks.Add(new(q.X + dx, q.Y)); }
        var bar = new PitBar { Name = "shtesë te gjunjtë", Shape = "drejt", Role = BarRole.Long, Dia = d, Count = 4, Length = lw, Path = new() { new(0, 0), new(lw, 0) }, Text = Num.Cm(lw), Note = $"2Ø{d:0} te çdo gju", Sketch = Edit.DrawnBars.ProfileSketch(new() { new(0, 0), new(lw, 0) }, false) };
        var set = new CurveSet { Bar = bar, Cross = true }; set.Lines.AddRange(lines); set.Marks.AddRange(marks); cd.Sets.Add(set);
    }

    /// <summary>Lidhja me murin anash: U të mbyllura nga ana e murit, me krahët poshtë dhe sipër në pllakë.</summary>
    static void Dowels(CurveDesign cd, Urim r)
    {
        var f = cd.F; double d = Math.Max(cd.DiaD, 8), c = cd.Cover, h = f.T - 2 * c - 2 * cd.DiaD, wall = 200, len = Num.Up(r.Lap((int)d), 50); var lines = new List<List<P3>>();
        foreach (var (a, b) in Merge(cd.Forces.SideLines))
        {
            var u = (b - a).Unit; var n = u.Perp; var m = (a + b) / 2; if (!Geo.Inside(f.Outline, m + n * 60)) n *= -1; int k = Math.Max(1, (int)Math.Round((b - a).Len / cd.SD));
            for (int i = 0; i < k; i++) { var q = a + (b - a) * ((i + 0.5) / k); double z = Top(f, q); P2 i0 = q - n * wall, i1 = q + n * len; lines.Add(new() { new(i1.X, i1.Y, z - (f.T - c - cd.DiaD) / f.CosA), new(i0.X, i0.Y, z - (f.T - c - cd.DiaD) / f.CosA), new(i0.X, i0.Y, z - (c + cd.DiaD) / f.CosA), new(i1.X, i1.Y, z - (c + cd.DiaD) / f.CosA) }); }
        }
        var path = new List<P2> { new(wall + len, 0), new(0, 0), new(0, h), new(wall + len, h) };
        var bar = new PitBar { Name = "lidhëse te muri", Shape = "U", Role = BarRole.Long, Dia = d, Spacing = cd.SD, Count = lines.Count, Length = Num.Up(2 * (wall + len) + h, 50), Path = path, Text = StairDesign.SegText(path), Note = "lihen kur derdhet muri", Sketch = Edit.DrawnBars.ProfileSketch(path, false) };
        var set = new CurveSet { Bar = bar, Cross = true }; set.Lines.AddRange(lines); cd.Sets.Add(set);
    }

    /// <summary>Copat e skajit të rrjetës që bien në një vijë bëhen një brinjë.</summary>
    static List<(P2 A, P2 B)> Merge(IEnumerable<(P2 A, P2 B, string Wall)> l)
    {
        var res = new List<(P2 A, P2 B)>();
        foreach (var g in l.Select(x => (x.A, x.B, U: (x.B - x.A).Unit.Canon)).GroupBy(x => (Math.Round(x.U.X, 2), Math.Round(x.U.Y, 2), Math.Round(x.A.Dot(x.U.Perp) / 20))))
        {
            var u = g.First().U; var o = g.First().A; double lo = 0, hi = -1; void Put() { if (hi > lo) res.Add((o + u * lo, o + u * hi)); }
            foreach (var (s0, s1) in g.Select(x => ((x.A - o).Dot(u), (x.B - o).Dot(u))).Select(x => (Math.Min(x.Item1, x.Item2), Math.Max(x.Item1, x.Item2))).OrderBy(x => x.Item1)) { if (hi > lo && s0 <= hi + 5) hi = Math.Max(hi, s1); else { Put(); (lo, hi) = (s0, s1); } }
            Put();
        }
        return res;
    }

    /// <summary>Hekurat tërthorë të pushimit, në të dy faqet (si te krahët e drejtë).</summary>
    static void Landing(CurveDesign cd, Urim r, StairPlate ld)
    {
        var f = cd.F; double c = cd.Cover, s = r.StairDistSpacing, d = r.StairDistDia; bool low = f.Lower.Id == ld.Id; var (o, dir) = WinderPath.At(f.Walk, low ? 0 : f.Len); var u = low ? dir * -1 : dir; int n = (int)Math.Floor((ld.Depth - 2 * c) / s + 1e-9) + 1; if (n < 1) return; var lines = new List<List<P3>>(); var marks = new List<P2>();
        for (int i = 0; i < n; i++) foreach (double z in new[] { ld.Z - ld.T + c + cd.DiaB + d / 2, ld.Z - c - cd.DiaT - d / 2 })
        {
            var q = o + u * (c + i * s); P2 a = Geo.Ray(ld.Outline, q + u * 1, u.Perp) ?? q + u.Perp * (f.B / 2), b = Geo.Ray(ld.Outline, q + u * 1, u.Perp * -1) ?? q - u.Perp * (f.B / 2); var v = (b - a).Unit; a += v * c; b -= v * c; lines.Add(new() { new(a.X, a.Y, z), new(b.X, b.Y, z) }); marks.Add(new(low ? -c - i * s : f.Len + c + i * s, z - f.Z0));
        }
        double len = Num.Up(lines.Average(Len), 50); var path = new List<P2> { new(0, 0), new(len, 0) };
        var bar = new PitBar { Name = "pushimi tërthor", Part = "shpërndarëse", Shape = "drejt", Role = BarRole.Long, Dia = d, Spacing = s, Count = lines.Count, Length = len, Path = path, Text = Num.Cm(len), Note = "poshtë e sipër", Sketch = Edit.DrawnBars.ProfileSketch(path, false) };
        var set = new CurveSet { Bar = bar, Cross = true }; set.Lines.AddRange(lines); set.Marks.AddRange(marks); cd.Sets.Add(set);
    }

    static void Number(CurveDesign cd)
    {
        int nr = 1; var seen = new Dictionary<string, int>();
        foreach (var b in cd.Bars) { string k = b.Runs is null ? $"{b.Dia}|{b.Shape}|{Num.K(b.Length)}|{string.Join(";", b.Sketch.Select(q => $"{Num.K(q.X, 5)},{Num.K(q.Y, 5)}"))}" : $"#{nr}"; if (!seen.TryGetValue(k, out int n)) seen[k] = n = nr++; b.Nr = n; }
    }
}
