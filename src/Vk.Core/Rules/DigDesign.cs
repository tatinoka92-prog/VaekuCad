namespace Vk.Core.Rules;

/// <summary>Një kontroll i gropës; Ok = null: kalon, por duhet kujdes ose leje.</summary>
public sealed record DigCheck(string Name, string Value, string Limit, bool? Ok, string Fix = "");
public sealed record DigQty(string Name, double Value, string Unit);
/// <summary>Një pilotë e murit: qendra (mm plani), me armim, numri dhe radha e shpimit (1–4).</summary>
public sealed record DigPile(P2 C, double D, bool Steel, int Nr, int Order);
/// <summary>Një fazë pune: kuota ku arrin gërmimi (m nga toka).</summary>
public sealed record DigPhase(string Title, string Text, double Dug);

/// <summary>Një radhë ankerash ose puntelash e llogaritur.</summary>
public sealed class DigTie
{
    public double Z, Along, Tilt, Rk, Fd, Free, Bond, Lock; public int Strands; public string Section = "";
    /// <summary>Gjatësia e plotë e ankerit ose drita e puntelit (m).</summary>
    public double Len;
}

/// <summary>Një anë e gropës e llogaritur: përmasat, muri, mbështetjet, kontrollet, fazat dhe sasitë.</summary>
public sealed class DigPart
{
    public int I; public P2 A, B; public DigSide Side = new(); public double H, Length;
    /// <summary>Përmasat e përdorura (mm): diametri ose trashësia, hapi, hapi i pilotave me armim, sa boshti është jashtë konturës.</summary>
    public double D, Step, StepR, Off; public int Plain = 1; public string Profile = "";
    /// <summary>Gjatësia e murit, ngulitja, ngulitja e nevojshme (m).</summary>
    public double Wall, Embed, Need;
    public DigWall? Sls; public List<DigTie> Ties = new();
    /// <summary>Për metër murit dhe për një pilotë (kNm, kN).</summary>
    public double MEd, VEd, MPile, VPile, MRd, VRd; public int Bars; public double Dia, DiaSp, StepSp; public string Steel = "";
    /// <summary>Trashësia e dërrasave (mm); shpati: sa zë jashtë konturës (m) dhe pikat e profilit nga fundi lart (m).</summary>
    public double Lag, Reach; public List<P2> Face = new(); public double Ratio;
    /// <summary>Gozhdët: gjatësia (m).</summary>
    public double Nail;
    public double MaxU, LimU;
    public List<DigCheck> Checks = new(); public List<DigPile> Piles = new(); public List<DigPhase> Phases = new(); public List<DigQty> Qty = new();
    public bool Ok => Checks.All(c => c.Ok != false); public bool Warn => Checks.Any(c => c.Ok is null);
    public string Kind => DigSide.NameOf(Side.Kind);
    static string Cm(double mm) => Num.Cm(mm);
    /// <summary>"Ø80 çdo 65, L 9.50 m, 1 radhë ankera".</summary>
    public string Label => Side.Kind switch
    {
        DigKind.Slope or DigKind.Berms => $"1 : {Num.F(Ratio, "0.##")}{(Side.Kind == DigKind.Berms ? ", berma 1 m" : "")}",
        DigKind.Diaphragm => $"t {Cm(D)}", DigKind.SheetPile => Profile, DigKind.Berlin => $"{Profile} çdo {Cm(Step)}", DigKind.Micropiles => $"Ø{Cm(D)}/{Cm(Step)}, tub {Profile}",
        DigKind.Nails => $"Ø25 L {Num.F(Nail, "0.0")} m, {Cm(Step)}×{Cm(Step)}", DigKind.Panels => $"parcela {Cm(Step)}, t {Cm(D)}", _ => $"Ø{Cm(D)}/{Cm(Step)}",
    } + (Side.Embedded ? $", L {Num.F(Wall, "0.0#")} m" : "") + (Ties.Count == 0 || !Side.Embedded ? "" : Side.Hold == DigHold.Anchors ? $", {Ties.Count} radhë ankera" : Side.Hold == DigHold.Struts ? $", {Ties.Count} radhë puntela" : ", mbahet nga soletat");
}

/// <summary>
/// Llogaritja e gropës për çdo anë më vete (EC7, mënyra 1): kombinimi 1 = veprimet × 1.35, kombinimi 2 = dheu me tan φ′ dhe c′ / 1.25; tepërgërmimi
/// 10 % (9.3.2.2); ngulitja me ekuilibër kufi, momentet dhe zhvendosja me susta dhe faza (<see cref="DigWall"/>). Pilotat me EC2 dhe EN 1536.
/// Vlera paraprake për projektuesin: dheu i listës zëvendësohet me raportin gjeologjik.
/// </summary>
public sealed class DigDesign
{
    public required Dig Dig { get; init; }
    public List<DigPart> Parts { get; } = new();
    public List<DigQty> Qty { get; } = new();
    public bool Ok => Parts.All(p => p.Ok);
    /// <summary>Dheu që del (m³, në vend).</summary>
    public double Volume;

    public static readonly (string Name, double W, double I, double Kg)[] Sheets =
    { ("PU12", 1200, 21600, 110), ("PU18", 1800, 38650, 128), ("PU22", 2200, 49460, 144), ("PU28", 2840, 64460, 170), ("PU32", 3200, 72320, 190) };
    /// <summary>Tubat: diametri, trashësia (mm).</summary>
    public static readonly (double D, double T)[] Tubes = { (88.9, 8), (114.3, 8), (139.7, 10), (168.3, 10), (168.3, 12.5), (219.1, 10), (219.1, 16) };
    static readonly (double D, double T)[] Struts = { (219.1, 8), (273, 8), (323.9, 10), (406.4, 10), (508, 12), (610, 14), (711, 16), (813, 16) };
    static (double A, double I, double W) Tube(double d, double t) { double i = d - 2 * t, a = Math.PI * (d * d - i * i) / 4, j = Math.PI * (Math.Pow(d, 4) - Math.Pow(i, 4)) / 64; return (a, j, 2 * j / d); }
    static string TubeName((double D, double T) t) => $"Ø{Num.F(t.D, "0.#")}x{Num.F(t.T, "0.#")}";
    static (double A, double I, double W) Heb(SteelProfile p) { double hw = p.H - 2 * p.Tf, i = (p.B * Math.Pow(p.H, 3) - (p.B - p.Tw) * Math.Pow(hw, 3)) / 12; return (2 * p.B * p.Tf + hw * p.Tw, i, 2 * i / p.H); }
    static readonly string[] Hebs = { "HEB160", "HEB180", "HEB200", "HEB220", "HEB240", "HEB260", "HEB280", "HEB300", "HEB320", "HEB340", "HEB360", "HEB400" };

    static string M(double m) => Num.F(m, "0.0#");
    static double Up5(double v) => Math.Ceiling(v / 0.5 - 1e-6) * 0.5;

    // ================================================================= gjithë gropa

    public static DigDesign Run(VkProject? p, Dig dig, Urim r)
    {
        dig = dig.Copy().Tidy(); var d = new DigDesign { Dig = dig }; if (dig.Error.Length > 0) return d;
        var part = new DigPart[dig.P.Count]; Parallel.For(0, part.Length, i => part[i] = Part(p, dig, i, r)); d.Parts.AddRange(part);
        d.Place(); d.Sum(); return d;
    }

    static readonly object Gate = new(); static readonly List<(string Key, DigDesign D)> Cache = new();
    /// <summary>Llogaritja e ruajtur: rillogaritet vetëm kur ndryshon gropa, kuotat e kateve ose rregullat e saj.</summary>
    public static DigDesign Of(VkProject? p, Dig g, Urim r)
    {
        string key = System.Text.Json.JsonSerializer.Serialize(g, VkJson.Options) + string.Join(",", p?.Levels.Select(l => l.Elev) ?? Array.Empty<double>()) + $"|{r.DigOver}|{r.DigDelta}|{r.DigFloorLoad}|{r.DigMoveNear}|{r.DigTol}|{r.DigAnchorHole}|{r.DigBerlinConcrete}|{r.Fcd}|{r.Fyd}|{r.PileCover}|{r.PileKf}|{string.Join("-", r.PileDia)}";
        lock (Gate) if (Cache.FirstOrDefault(c => c.Key == key).D is { } hit) return hit;
        var d = Run(p, g, r); lock (Gate) { Cache.Add((key, d)); if (Cache.Count > 12) Cache.RemoveAt(0); } return d;
    }

    static double DefStep(DigKind k, double d) => k switch { DigKind.Secant => Math.Round(d * 0.815 / 10) * 10, DigKind.Tangent => d, DigKind.Spaced or DigKind.TwoRows => Num.Up(1.5 * d, 50), DigKind.Berlin => 2000, DigKind.Diaphragm => 2500, DigKind.SheetPile => 600, DigKind.Micropiles => d + 100, DigKind.Jet => Math.Round(d * 0.75 / 10) * 10, DigKind.Nails => 1500, DigKind.Panels => 1200, _ => 0 };
    static double DefD(DigKind k, double h) => k switch { DigKind.Diaphragm => h <= 8 ? 600 : 800, DigKind.Micropiles => 200, DigKind.Jet => 800, DigKind.Nails => 150, DigKind.Panels => 500, DigKind.Berlin => 500, _ => h <= 4 ? 600 : h <= 9 ? 800 : 1000 };

    public static DigPart Part(VkProject? p, Dig dig, int i, Urim r)
    {
        var (a, b) = dig.Edge(i); var s = dig.Sides[i]; double h = dig.H / 1000;
        var q = new DigPart { I = i, A = a, B = b, Side = s, H = h, Length = (b - a).Len / 1000 };
        q.D = s.D > 0 ? s.D : DefD(s.Kind, h); q.Step = s.Step > 0 ? s.Step : DefStep(s.Kind, q.D); q.Plain = Math.Clamp(s.Plain, 1, 2);
        if (s.Kind == DigKind.Berlin) q.Off = 150; else if (s.Kind is DigKind.SheetPile) q.Off = 225; else if (s.Kind == DigKind.TwoRows) q.Off = q.D / 2; else if (s.Embedded) q.Off = q.D / 2;
        q.StepR = s.Kind switch { DigKind.Secant => q.Step * (q.Plain + 1), DigKind.Jet => q.Step * 2, DigKind.TwoRows => q.Step / 2, _ => q.Step };
        if (s.Open) Slope(dig, q, r); else if (s.Kind == DigKind.Nails) Nails(dig, q, r); else if (s.Kind == DigKind.Panels) Panels(dig, q, r); else Embedded(p, dig, q, r);
        return q;
    }

    static double Water(Dig d) => d.Water is { } w ? Math.Max(0, (d.Ground - w) / 1000) : double.PositiveInfinity;
    static (double A, double B, double D, double P)? NearOf(DigSide s, Urim r) => s.HasNear ? (s.Near / 1000, 10, s.NearDepth / 1000, s.NearFloors * r.DigFloorLoad) : null;
    static DigSoil SoilAt(Dig d, double z) => d.Layers().First(l => z < l.Z1).S;

    // ================================================================= muri i ngulur

    static void Embedded(VkProject? p, Dig dig, DigPart q, Urim r)
    {
        var s = q.Side; double h = q.H, zw = Water(dig), da = 0; var soil = dig.Layers();
        // ---- mbështetjet
        var zs = Levels(p, dig, s, h); double across = Across(dig, q.I);
        double along = s.Along > 0 ? s.Along / 1000 : s.Hold == DigHold.Struts ? 4 : s.Hold == DigHold.Slabs ? 1 : s.Kind == DigKind.Berlin ? q.Step / 1000 : s.Kind is DigKind.Secant or DigKind.Jet or DigKind.Tangent or DigKind.Spaced ? Math.Max(1, Math.Round(2600 / q.StepR)) * q.StepR / 1000 : 2.5;
        double tilt = TiltOf(s), cos = Math.Cos(tilt * Math.PI / 180), tan = Math.Tan(tilt * Math.PI / 180);
        da = Math.Min(0.5, 0.01 * r.DigOver * (zs.Count > 0 ? h - zs[^1] : h));
        // uji: muri që e lëshon do ujin të ulur edhe jashtë
        double wo = s.Tight ? zw : double.IsInfinity(zw) ? zw : Math.Max(zw, h + 0.5), share = s.Kind switch { DigKind.Berlin => Math.Min(1, 3 * (r.DigBerlinConcrete ? q.D : 240) / q.Step), DigKind.Spaced or DigKind.Micropiles => Math.Min(1, 3 * q.D / q.Step), _ => 1 };
        const double Ec = 33e6, Es = 210e6; double ei = 1;
        void Stiff(string prof)
        {
            double pile = Math.PI * Math.Pow(q.D / 1000, 4) / 64, sr = q.StepR / 1000;
            ei = s.Kind switch
            {
                DigKind.Diaphragm => 0.7 * Ec * Math.Pow(q.D / 1000, 3) / 12, DigKind.SheetPile => Es * Sheets.First(x => x.Name == prof).I * 1e-8,
                DigKind.Berlin => Es * Heb(SteelProfile.Parse(prof)!).I * 1e-12 / sr, DigKind.Micropiles or DigKind.Jet => Es * TubeOf(prof).I * 1e-12 / sr,
                _ => (prof.Length > 0 ? 0.35 * Ec * pile + Es * Heb(SteelProfile.Parse(prof)!).I * 1e-12 : 0.7 * Ec * pile) / sr,
            };
        }
        DigWall Make(double hh, double l, double gm, double gq, IReadOnlyList<DigProp> pr) => new()
        { Soil = soil, L = l, H = hh, EI = ei, Q = s.Load, Near = NearOf(s, r), WaterOut = wo, WaterIn = double.IsInfinity(wo) ? wo : h + 0.5, Share = share, Props = pr, Delta = r.DigDelta, Gm = gm, Gq = gq };
        // ---- profili kur e zgjedh programi
        var tries = Profiles(s); string given = s.Profile is { Length: > 0 } g && tries.Contains(g) ? g : ""; if (given.Length > 0) tries = new[] { given };
        var bare = zs.Select(z => new DigProp(z, 1e6, 0)).ToList(); q.Need = Make(h + da, h + 1, 1.25, 1.3, bare).Need();
        double min = Math.Max(1.5, 0.25 * h), l0 = double.IsInfinity(q.Need) ? 2.5 * h : Up5(h + da + Math.Max(min, q.Need)); q.Wall = s.Len > 0 ? Math.Max(s.Len / 1000, h + 0.5) : l0;
        double heave = Make(h, q.Wall, 1, 1, bare).Heave();
        if (s.Len <= 0) for (int k = 0; k < 30 && heave < 1.5; k++) { q.Wall += 0.5; heave = Make(h, q.Wall, 1, 1, bare).Heave(); }
        q.Embed = q.Wall - h;
        DigWall sls = null!; double[] rk = Array.Empty<double>(), rd = rk;
        foreach (var prof in tries)
        {
            q.Profile = prof; Stiff(prof); var props = zs.Select((z, k) => new DigProp(z, Prop(k, 4, 6), 0, s.Hold == DigHold.Anchors)).ToList(); double lf(int k) => q.Ties.Count > k && q.Ties[k].Free > 0 ? q.Ties[k].Free : 6;
            for (int pass = 0; pass < (zs.Count > 0 ? 2 : 1); pass++)
            {
                if (pass == 1)
                {
                    var r0 = sls.MaxR; Ties(r0, r0.Select(x => 1.35 * x).ToArray());
                    props = zs.Select((z, k) => new DigProp(z, Prop(k, q.Ties[k].Strands, lf(k)), s.Hold == DigHold.Anchors ? 0.8 * r0[k] : 0, s.Hold == DigHold.Anchors)).ToList();
                }
                sls = Make(h, q.Wall, 1, 1, props).Run();
            }
            var c1 = Make(h + da, q.Wall, 1, 1.11, props).Run(); var c2 = Make(h + da, q.Wall, 1.25, 1.3, props).Run();
            q.Sls = sls; q.MaxU = sls.MaxU * 1000; rk = sls.MaxR; rd = c1.MaxR.Select((x, k) => Math.Max(1.35 * x, c2.Stable ? c2.MaxR[k] : 0)).ToArray();
            // kombinimi 2 pa ekuilibër: ngulitja e thotë vetë; momenti merret nga kombinimi 1
            q.MEd = Math.Max(1.35 * c1.MaxM, c2.Stable ? c2.MaxM : 0); q.VEd = Math.Max(1.35 * c1.MaxV, c2.Stable ? c2.MaxV : 0); if (zs.Count > 0) Ties(rk, rd);
            Strength(q, r); if (q.MPile <= q.MRd) break;
        }
        double Prop(int k, int strands, double free) => s.Hold switch
        {
            DigHold.Anchors => 195e6 * strands * 140e-6 * cos * cos / free / along,
            DigHold.Struts => 2 * 210e6 * Tube(406.4, 10).A * 1e-6 / Math.Max(4, across) / along, _ => 30e6 * 0.2 / Math.Max(2, across / 2),
        };
        void Ties(double[] k0, double[] d0)
        {
            q.Ties.Clear();
            for (int k = 0; k < zs.Count; k++)
            {
                var t = new DigTie { Z = zs[k], Along = along, Tilt = s.Hold == DigHold.Anchors ? tilt : 0, Rk = k0[k] }; q.Ties.Add(t);
                if (s.Hold == DigHold.Slabs) { t.Fd = d0[k]; t.Len = across; continue; }
                t.Fd = d0[k] * along / (s.Hold == DigHold.Anchors ? cos : 1);
                if (s.Hold == DigHold.Struts) { t.Len = across; t.Section = Strut(t.Fd, across > 14 ? across / 2 : across); continue; }
                // koka e lirë përtej prizmit aktiv nga fundi i gropës (EN 1537: të paktën 5 m)
                double f = SoilAt(dig, h / 2).Phi * Math.PI / 180, w = Math.Tan(Math.PI / 4 - f / 2), x = (h - t.Z) * w / (1 + tan * w); t.Free = Up5(Math.Max(5, x / cos + Math.Max(1.5, 0.2 * h)));
                t.Lock = 0.8 * k0[k] * along / cos; t.Strands = Math.Max(2, Math.Max((int)Math.Ceiling(t.Fd / 199.7), (int)Math.Ceiling(t.Lock / 156.2)));
                double mid = t.Z + (t.Free + 3) * Math.Sin(tilt * Math.PI / 180); t.Bond = Up5(Math.Max(4, 1.5 * t.Fd / (Math.PI * r.DigAnchorHole / 1000 * SoilAt(dig, mid).Bond))); t.Len = t.Free + t.Bond;
            }
        }

        // ---- kontrollet
        double need = Math.Max(q.Need, 0); bool near = s.HasNear && s.Near / 1000 < 2 * h; q.LimU = near ? r.DigMoveNear : Math.Min(50, Math.Max(25, 5 * h));
        q.Checks.Add(new("Futja nën gropë", $"{M(q.Embed)} m", double.IsInfinity(need) ? "dheu nuk e mban" : $"≥ {M(Math.Ceiling((need + da) * 10) / 10)} m", !double.IsInfinity(need) && q.Embed >= need + da - 0.051, zs.Count == 0 ? "vër ankera ose puntela" : "zgjate murin"));
        bool st = sls.Stable; q.Checks.Add(new("Zhvendosja e murit", st ? $"{Num.F(q.MaxU, "0")} mm" : "rrëzohet", $"≤ {Num.F(q.LimU, "0")} mm", st && q.MaxU <= q.LimU + 0.5, zs.Count == 0 ? "vër ankera ose puntela, ose mur më të trashë" : "mur më i trashë ose një radhë më shumë"));
        q.Checks.Add(new(q.Side.Kind == DigKind.Diaphragm ? "Momenti në mur" : q.Side.Kind == DigKind.SheetPile ? "Momenti në palankola" : q.Side.Piles ? "Momenti në pilotë" : "Momenti në profil", $"{Num.F(q.MPile, "0")}", $"≤ {Num.F(q.MRd, "0")} kNm{(PerM(s) ? "/m" : "")}", q.MPile <= q.MRd * 1.005, s.Bars is not null ? "më shumë hekur" : "përmasë më e madhe ose hap më i vogël"));
        if (q.VRd > 0) q.Checks.Add(new("Prerja", $"{Num.F(q.VPile, "0")}", $"≤ {Num.F(q.VRd, "0")} kN{(PerM(s) ? "/m" : "")}", q.VPile <= q.VRd * 1.005, "spirale më e dendur ose përmasë më e madhe"));
        if (s.Piles && q.Bars > 0 && 2 * Math.PI * (q.D / 2 - r.PileCover - (q.D <= 600 ? 8 : q.D <= 1000 ? 10 : 12) - q.Dia / 2) / q.Bars - q.Dia is var free && free is < 79.5 or > 200.5) q.Checks.Add(new("Mes shufrave", $"{Cm(free)} cm", "8 … 20 cm", false, free > 200 ? "më shumë shufra (EC2 9.8.5)" : "më pak shufra, betoni duhet të kalojë"));
        if (s.Kind == DigKind.Secant)
        {
            double end = q.D - q.Step - 2 * r.DigTol / 100 * q.Wall * 1000; q.Checks.Add(new("Kafshimi në fund", $"{Cm(end)} cm", "> 0 cm", end > 0, "hap më i vogël ose diametër më i madh"));
            q.Checks.Add(new("Hapi / diametri", Num.F(q.Step / q.D, "0.00"), "≤ 0.85", q.Step / q.D <= 0.855, "hap më i vogël"));
        }
        if (zs.Count > 0 && s.Hold == DigHold.Anchors)
        {
            var w = q.Ties.MaxBy(t => t.Bond)!; q.Checks.Add(new("Trupi i ankerit", $"{M(w.Bond)} m", "≤ 12 m", w.Bond <= 12, "ankera më të dendur ose një radhë më shumë"));
            q.Checks.Add(new("Kavot e ankerit", $"{q.Ties.Max(t => t.Strands)} × 0.6″", "≤ 7", q.Ties.Max(t => t.Strands) <= 7, "ankera më të dendur ose një radhë më shumë"));
            if (s.HasNear)
            {
                double reach = q.Ties.Max(t => t.Len) * cos, nx = s.Near / 1000; var hi = q.Ties.MinBy(t => t.Z)!; double under = hi.Z + nx * tan - s.NearDepth / 1000;
                if (reach > nx) q.Checks.Add(under < 1.5 ? new("Ankeri nën fqinjin", $"{M(under)} m nën themelin e tij", "≥ 1.5 m", false, "ul radhën e parë ose rrit pjerrësinë") : new("Ankeri del nën fqinjin", "duhet leja e tij", "", null));
            }
        }
        if (zs.Count > 0 && s.Hold == DigHold.Struts)
        {
            bool none = q.Ties.Any(t => t.Section.Length == 0); q.Checks.Add(new("Punteli", none ? "asnjë tub" : q.Ties.MaxBy(t => t.Fd)!.Section, $"{Num.F(q.Ties.Max(t => t.Fd), "0")} kN", !none, "puntela më të dendur"));
            if (across > 14) q.Checks.Add(new("Drita e puntelit", $"{M(across)} m", "≤ 14 m pa kolonë në mes", null));
        }
        WaterChecks(dig, q, heave, zw);
        double cu = SoilAt(dig, h + 0.1).Cu;
        if (cu > 0) { double load = Enumerable.Range(0, 50).Sum(k => SoilAt(dig, h * (k + 0.5) / 50).Gamma * h / 50) + s.Load, f = 5.7 * cu / load; q.Checks.Add(new("Fundi në argjilë", Num.F(f, "0.0"), "≥ 1.5", f >= 1.5, "ngul murin në shtresë më të fortë ose gërmo me parcela")); }
        if (s.Kind == DigKind.Berlin && s.HasNear) q.Checks.Add(new("Berlinezi pranë fqinjit", "lëviz më shumë", "", null, "te fqinji zgjidh pilota ose diafragmë"));
        if (s.Kind == DigKind.SheetPile && s.HasNear) q.Checks.Add(new("Ngulja me dridhje pranë fqinjit", "me presim", "", null, "ngul me presë hidraulike, jo me vibrator"));
        PhasesOf(q);
    }

    static bool PerM(DigSide s) => s.Kind is DigKind.Diaphragm or DigKind.SheetPile;
    static string Cm(double mm) => Num.Cm(mm);
    static string[] Profiles(DigSide s) => s.Kind switch
    {
        DigKind.Berlin => Hebs, DigKind.SheetPile => Sheets.Select(x => x.Name).ToArray(), DigKind.Micropiles or DigKind.Jet => Tubes.Select(TubeName).ToArray(),
        _ when s.Kind != DigKind.Diaphragm && s.Profile is { Length: > 0 } => Hebs, _ => new[] { "" },
    };
    /// <summary>Profilet që mund të zgjidhen për këtë mënyrë (bosh = nuk ka profil).</summary>
    public static IReadOnlyList<string> ProfilesOf(DigKind k) => Profiles(new DigSide { Kind = k }) is { } l && l[0].Length > 0 ? l : k is DigKind.Secant or DigKind.Tangent or DigKind.Spaced ? Hebs : Array.Empty<string>();
    static (double A, double I, double W) TubeOf(string n) { var t = Tubes.First(x => TubeName(x) == n); return Tube(t.D, t.T); }

    /// <summary>Thellësitë e mbështetjeve (m): ankerat dhe puntelat nga 1.5 m, çdo 3 m, e fundit 2 m mbi fund; top-down te soletat e kateve.</summary>
    static List<double> Levels(VkProject? p, Dig dig, DigSide s, double h)
    {
        if (s.Hold == DigHold.None) return new();
        if (s.Hold == DigHold.Slabs)
        {
            var z = (p?.Levels ?? new()).Select(l => (dig.Ground - l.Elev) / 1000).Where(x => x > -0.3 && x < h - 1.5).Select(x => Math.Round(Math.Max(0.1, x + 0.1), 2)).Distinct().OrderBy(x => x).ToList(); if (z.Count > 0) return z;
            return Enumerable.Range(0, Math.Max(1, (int)Math.Floor((h - 1.5) / 3) + 1)).Select(k => 0.1 + 3.0 * k).ToList();
        }
        double z0 = Math.Min(1.5, 0.35 * h);
        // pranë fqinjit ankeri i parë kalon 1.5 m nën themelin e tij
        if (s.Hold == DigHold.Anchors && s.HasNear) z0 = Math.Round(Math.Clamp(s.NearDepth / 1000 + 1.55 - s.Near / 1000 * Math.Tan(TiltOf(s) * Math.PI / 180), z0, Math.Max(z0, 0.45 * h)), 1);
        int n = s.Rows > 0 ? Math.Min(s.Rows, 8) : Math.Max(1, (int)Math.Ceiling((h - z0 - 2.5) / 3 - 1e-6)) + (h - z0 - 2.5 > 3 && (h - z0 - 2.5) % 3 < 1e-6 ? 1 : 0);
        double last = Math.Max(z0, h - 2.2), step = n > 1 ? Math.Min(3, (last - z0) / (n - 1)) : 0; return Enumerable.Range(0, n).Select(k => Math.Round(z0 + k * step, 1)).Distinct().ToList();
    }

    static double TiltOf(DigSide s) => s.Tilt > 0 ? Math.Clamp(s.Tilt, 5, 45) : s.HasNear && s.Near < 6000 ? 25 : 20;

    /// <summary>Largësia deri te ana përballë (m), për puntelat dhe soletat.</summary>
    static double Across(Dig dig, int i) { var (a, b) = dig.Edge(i); var m = (a + b) / 2; var n = dig.Out(i) * -1; return Geo.Ray(dig.P, m + n * 10, n) is { } q ? (q - m).Len / 1000 : 20; }

    /// <summary>Tubi më i lehtë S355 që mban forcën me përkulje anësore (EC3 6.3.1, lakorja c); "" = asnjë.</summary>
    static string Strut(double fd, double l)
    {
        foreach (var t in Struts)
        {
            var (a, i, _) = Tube(t.D, t.T); double lam = l * 1000 / Math.Sqrt(i / a) / (Math.PI * Math.Sqrt(210000.0 / 355)), f = 0.5 * (1 + 0.49 * (lam - 0.2) + lam * lam), x = Math.Min(1, 1 / (f + Math.Sqrt(Math.Max(0, f * f - lam * lam))));
            if (lam <= 2 && x * a * 355 / 1.1 / 1000 >= fd) return TubeName(t);
        }
        return "";
    }

    // ================================================================= rezistenca

    static void Strength(DigPart q, Urim r)
    {
        var s = q.Side; double sr = q.StepR / 1000; q.VRd = 0; q.Bars = 0;
        switch (s.Kind)
        {
            case DigKind.SheetPile: { var x = Sheets.First(x => x.Name == q.Profile); q.MPile = q.MEd; q.VPile = q.VEd; q.MRd = x.W * 1000 * 355 / 1e6; q.Steel = $"{x.Name} S355, {Num.F(x.Kg, "0")} kg/m²"; return; }
            case DigKind.Berlin: { var x = Heb(SteelProfile.Parse(q.Profile)!); q.MPile = q.MEd * sr; q.VPile = q.VEd * sr; q.MRd = x.W * 355 / 1e6; q.Steel = $"{q.Profile} S355 çdo {Cm(q.Step)} cm"; Lagging(q); return; }
            case DigKind.Micropiles or DigKind.Jet: { var x = TubeOf(q.Profile); q.MPile = q.MEd * sr; q.VPile = q.VEd * sr; q.MRd = x.W * 355 / 1e6; q.Steel = $"tub {q.Profile} S355 çdo {Cm(q.StepR)} cm"; return; }
            case DigKind.Diaphragm:
            {
                q.MPile = q.MEd; q.VPile = q.VEd; double d = q.D - r.PileCover - 25, fcd = r.Fcd / r.PileKf; var best = (As: double.MaxValue, Dia: 32.0, S: 100.0);
                double Mr(double asl) => asl * r.Fyd * (d - asl * r.Fyd / (2 * 1000 * fcd)) / 1e6;
                if (Parse(s.Bars) is { } own) best = (1000 / own.N * Urim.Area(own.D), own.D, own.N);
                else foreach (double dia in new[] { 16.0, 20, 25, 28, 32 }) foreach (double st in new[] { 100.0, 150, 200 }) { double asl = Urim.Area(dia) * 1000 / st; if (asl >= 0.0015 * q.D * 1000 && Mr(asl) >= q.MPile && asl < best.As) best = (asl, dia, st); }
                if (best.As == double.MaxValue) best.As = Urim.Area(32) * 10; q.MRd = Mr(best.As); q.Dia = best.Dia; q.StepSp = best.S; q.Steel = $"Ø{Num.F(best.Dia, "0")}/{Cm(best.S)} në të dy faqet";
                q.VRd = Shear(best.As, 1000 * d, d, r, 0); if (q.VRd < q.VPile) { q.VRd = q.VPile; q.Steel += $", kapëse sipas V = {Num.F(q.VPile, "0")} kN/m"; }
                return;
            }
        }
        q.MPile = q.MEd * sr; q.VPile = q.VEd * sr; double dd = PileDesign.DesignDiameter(q.D);
        if (q.Profile.Length > 0) { var x = Heb(SteelProfile.Parse(q.Profile)!); q.MRd = x.W * 355 / 1e6; q.Steel = $"{q.Profile} S355 te çdo pilotë me armim"; return; }
        var rr = r.Copy(); rr.AlphaCc /= r.PileKf; var sec = Section.Circle(dd); double sp = q.D <= 600 ? 8 : q.D <= 1000 ? 10 : 12, asMin = PileDesign.AsMinPile(q.D);
        (double, double, int) Try(double dia, int n) { double rad = q.D / 2 - r.PileCover - sp - dia / 2; var bars = Enumerable.Range(0, n).Select(k => (new P2(rad * Math.Cos(2 * Math.PI * k / n), rad * Math.Sin(2 * Math.PI * k / n)), dia)).ToList(); return (Capacity.MRc(sec, bars, 0, new P2(1, 0), rr), 2 * Math.PI * rad / n - dia, n); }
        if (Parse(s.Bars) is { } b) { q.Bars = (int)b.N; q.Dia = b.D; q.MRd = Try(b.D, q.Bars).Item1; }
        else
        {
            double w = double.MaxValue;
            foreach (double dia in r.PileDia.Where(x => x >= 16).Select(x => (double)x))
                for (int n = Math.Max(6, r.PileMinBars); n <= 40; n += 2)
                {
                    var (m, clear, _) = Try(dia, n); if (clear < 80) break; if (clear > 200.5) continue; double asl = n * Urim.Area(dia); if (asl < asMin || m < q.MPile) continue;
                    if (asl < w * 0.98) { w = asl; q.Bars = n; q.Dia = dia; q.MRd = m; } break;
                }
            if (q.Bars == 0) { int n = 6; while (Try(28, n + 2).Item2 >= 80) n += 2; q.Bars = n; q.Dia = 28; q.MRd = Try(28, n).Item1; }
        }
        // prerja: seksioni rrethor si drejtkëndësh i barasvlershëm; spiralja 45°–, z = 0.9 d, dy degë × 0.85
        double rs = q.D / 2 - r.PileCover - sp - q.Dia / 2, d1 = dd / 2 + 2 * rs / Math.PI, bw = 0.9 * dd; q.DiaSp = Math.Max(sp, q.Dia / 4); q.StepSp = 200; double vc = Shear(q.Bars * Urim.Area(q.Dia) / 2, bw * d1, d1, r, 0);
        foreach (double st in new[] { 200.0, 150, 100 }) { q.StepSp = st; q.VRd = Math.Max(vc, 2 * Urim.Area(q.DiaSp) / st * 0.85 * 0.9 * d1 * r.Fyd * 1.5 / 1000); if (q.VRd >= q.VPile) break; }
        q.Steel = $"{q.Bars}Ø{Num.F(q.Dia, "0")}, spirale Ø{Num.F(q.DiaSp, "0")}/{Cm(q.StepSp)}";
    }

    /// <summary>VRd,c pa stafa (EC2 6.2.2), kN.</summary>
    static double Shear(double asl, double bwd, double d, Urim r, double _) { double k = Math.Min(2, 1 + Math.Sqrt(200 / d)), rho = Math.Min(0.02, asl / bwd), v = 0.12 * k * Math.Cbrt(100 * rho * r.Fck); return Math.Max(v, 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(r.Fck)) * bwd / 1000; }

    /// <summary>"14Ø20" → (14, 20); te diafragma "Ø25/15" → (150, 25).</summary>
    public static (double N, double D)? Parse(string? t)
    {
        if (string.IsNullOrWhiteSpace(t)) return null; var m = System.Text.RegularExpressions.Regex.Match(t, @"(\d+)\s*[ØøΦφ]\s*(\d+)|[ØøΦφ]\s*(\d+)\s*/\s*(\d+)"); if (!m.Success) return null;
        return m.Groups[1].Success ? (Math.Clamp(int.Parse(m.Groups[1].Value), 4, 60), Math.Clamp(int.Parse(m.Groups[2].Value), 10, 40)) : (Math.Clamp(int.Parse(m.Groups[4].Value) * 10, 50, 400), Math.Clamp(int.Parse(m.Groups[3].Value), 10, 40));
    }

    /// <summary>Dërrasat mes profileve: tra i thjeshtë mbi dritën e lirë, C24, shtytja e fundit të gropës (jo më shumë se 40 kN/m²: dheu bën hark).</summary>
    static void Lagging(DigPart q)
    {
        var w = q.Sls!; int at = Array.FindLastIndex(w.Z, z => z <= q.H); double pr = Math.Min(40, w.Stages[^1].Out.Take(Math.Max(1, at)).DefaultIfEmpty(10).Max()) * 1.35, l = (q.Step - SteelProfile.Parse(q.Profile)!.B) / 1000 + 0.05, m = pr * l * l / 8;
        q.Lag = Math.Max(60, Num.Up(Math.Sqrt(6 * m * 1e6 / (1000 * 24 * 0.8 / 1.3)), 10));
    }

    // ================================================================= uji

    static void WaterChecks(Dig dig, DigPart q, double heave, double zw)
    {
        if (double.IsInfinity(zw) || zw >= q.H + 0.5) return; double over = q.H - zw;
        if (!q.Side.Tight) { q.Checks.Add(new("Uji", over > 0 ? $"{M(over)} m mbi fund" : "afër fundit", "muri e lëshon ujin", q.Side.HasNear && over > 0 ? false : null, "ul ujin edhe jashtë gropës, ose zgjidh pilota të kafshuara, diafragmë a palankola")); return; }
        if (!double.IsInfinity(heave)) q.Checks.Add(new("Fundi nuk ngrihet nga uji", Num.F(heave, "0.0"), "≥ 1.5", heave >= 1.5, "zgjate murin poshtë gropës"));
    }

    // ================================================================= shpati

    static void Slope(Dig dig, DigPart q, Urim r)
    {
        var s = q.Side; bool berms = s.Kind == DigKind.Berms; double h = q.H; double f = 0;
        foreach (double m in s.Ratio > 0 ? new[] { Math.Clamp(s.Ratio, 0, 4) } : new[] { 0.5, 0.75, 1, 1.25, 1.5, 2, 2.5 }) { q.Ratio = m; q.Face = FaceOf(h, m, berms); f = Bishop(dig, q.Face, h, s, r); if (f >= 1.25) break; }
        q.Reach = q.Face[^1].X;
        q.Checks.Add(new("Shpati nuk rrëshqet", Num.F(f, "0.00"), "≥ 1.25", f >= 1.25, "shpat më i butë ose berma"));
        if (s.HasNear) q.Checks.Add(new("Vendi deri te fqinji", $"{M(s.Near / 1000)} m", $"≥ {M(q.Reach + 1.5)} m", s.Near / 1000 >= q.Reach + 1.5, "s’ka vend për shpat: zgjidh pilota"));
        double zw = Water(dig); if (zw < h) q.Checks.Add(new("Uji", $"{M(h - zw)} m mbi fund", "nën fund", null, "ul ujin me puse para gërmimit"));
        q.Phases.Add(new("Gërmim me shtresa", "deri 1.5 m njëherësh, shpati mbulohet me plastmas ose rrjetë", h));
    }

    /// <summary>Profili i shpatit nga fundi (0, 0) lart; bermat 1 m çdo 3 m.</summary>
    static List<P2> FaceOf(double h, double m, bool berms)
    {
        var p = new List<P2> { new(0, 0) }; int n = berms ? Math.Max(2, (int)Math.Ceiling(h / 3)) : 1; double x = 0;
        for (int i = 1; i <= n; i++) { x += h / n * m; p.Add(new(x, h * i / n)); if (berms && i < n) { x += 1; p.Add(new(x, h * i / n)); } }
        return p;
    }

    /// <summary>Siguria e shpatit me Bishop të thjeshtuar: rrathët që kalojnë nga fundi ose pak nën të; dheu dhe uji me vlera karakteristike, ngarkesa × 1.3.</summary>
    static double Bishop(Dig dig, List<P2> face, double h, DigSide s, Urim r)
    {
        double w = face[^1].X, zw = Water(dig), best = 99; double Top(double x) { if (x <= 0) return 0; for (int i = 1; i < face.Count; i++) if (x <= face[i].X + 1e-9) { var (a, b) = (face[i - 1], face[i]); return b.X - a.X < 1e-9 ? b.Y : a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X); } return h; }
        var soil = dig.Layers(); DigSoil At(double y) { double z = h - y; foreach (var l in soil) if (z < l.Z1) return l.S; return soil[^1].S; }
        double Weigh(double y0, double y1) { double sum = 0; foreach (var l in soil) { double a = Math.Max(y0, h - l.Z1), b = Math.Min(y1, h - l.Z0); if (b > a) sum += (b - a) * l.S.Gamma; } return sum; }
        for (int i = 0; i < 15; i++) for (int j = 0; j < 14; j++) for (int k = 0; k < 2; k++)
        {
            double xc = -0.6 * h + i * (w + 1.4 * h) / 14, yc = h * 0.55 + j * 2.2 * h / 13, toe = k == 0 ? 0 : -0.15 * h; var c = new P2(xc, yc); double rad = k == 0 ? c.Len : yc - toe; if (rad <= yc - h + 0.05 || k == 1 && rad < c.Len) continue;
            // ku e pret rrethi fytyrën: majtas te fundi, djathtas te toka sipër
            double dx1 = Math.Sqrt(Math.Max(0, rad * rad - (yc - h) * (yc - h))), x1 = xc + dx1, x0 = k == 0 ? 0 : xc - Math.Sqrt(Math.Max(0, rad * rad - yc * yc)); if (x1 < w * 0.6 || x1 - x0 < 0.3) continue;
            const int n = 24; double b = (x1 - x0) / n, drive = 0; var sl = new (double W, double A, double Phi, double C, double U)[n]; bool bad = false;
            for (int e = 0; e < n; e++)
            {
                double x = x0 + (e + 0.5) * b, y = yc - Math.Sqrt(Math.Max(0, rad * rad - (x - xc) * (x - xc))), t = Top(x); if (t - y < -1e-6) { bad = true; break; } var so = At(y);
                double q = x >= w ? s.Load * 1.3 : 0; if (s.HasNear && x >= w && x - 0 >= s.Near / 1000 && x <= s.Near / 1000 + 10) q += s.NearFloors * r.DigFloorLoad;
                double sin = (x - xc) / rad, wt = (Weigh(y, t) + q) * b; sl[e] = (wt, Math.Asin(Math.Clamp(sin, -0.99, 0.99)), so.Phi * Math.PI / 180, so.C, double.IsInfinity(zw) ? 0 : 10 * Math.Max(0, Math.Min(h - zw, t) - y)); drive += wt * sin;
            }
            if (bad || drive < 1e-3) continue; double f = 1.3;
            for (int it = 0; it < 12; it++) { double num = 0; foreach (var (wt, a, phi, co, u) in sl) { double m = Math.Cos(a) + Math.Sin(a) * Math.Tan(phi) / f; if (m < 0.2) m = 0.2; num += (co * b + Math.Max(0, wt - u * b) * Math.Tan(phi)) / m; } double nf = num / drive; if (Math.Abs(nf - f) < 1e-3) { f = nf; break; } f = Math.Max(0.05, nf); }
            best = Math.Min(best, f);
        }
        return best;
    }

    // ================================================================= gozhdët dhe parcelat

    /// <summary>Gozhdim toke: prizmi i rrafshët nga fundi, me këndin më të keq; gozhda mban përtej tij (kombinimi 2 i EC7).</summary>
    static void Nails(Dig dig, DigPart q, Urim r)
    {
        var s = q.Side; double h = q.H, st = q.Step / 1000, tilt = (s.Tilt > 0 ? Math.Clamp(s.Tilt, 5, 30) : 15) * Math.PI / 180, bar = Urim.Area(25) * r.Fyd / 1000, f = 0; var soil = dig.Layers(); var near = NearOf(s, r);
        int rows = Math.Max(1, (int)Math.Round((h - 0.5) / st)); q.Ties.Clear(); var zs = Enumerable.Range(0, rows).Select(k => 0.5 + k * st).Where(z => z < h - 0.3).ToList();
        for (double l = s.Len > 0 ? s.Len / 1000 : Math.Max(3, Up5(0.6 * h)); ; l += 0.5) { q.Nail = l; f = Safe(l); if (f >= 1 || s.Len > 0 || l >= 1.6 * h) break; }
        double Safe(double l)
        {
            double worst = 99;
            for (double deg = 25; deg <= 80; deg += 2.5)
            {
                double t = deg * Math.PI / 180, wdt = h / Math.Tan(t), w = 0, res = 0; const int n = 30;
                for (int k = 0; k < n; k++)
                {
                    double z = h * (k + 0.5) / n, so = SoilAt(dig, z).Gamma; w += so * (h - z) / Math.Tan(t) * h / n;
                }
                w += s.Load * 1.3 * wdt; if (near is { } nb && wdt > nb.A) w += nb.P * Math.Min(nb.B, wdt - nb.A);
                double phi = 0, c = 0; for (int k = 0; k < n; k++) { var so = SoilAt(dig, h * (k + 0.5) / n); phi += Math.Tan(so.Phi * Math.PI / 180) / 1.25 / n; c += so.C / 1.25 / n; }
                double tn = 0, tt = 0; foreach (double z in zs) { double x = (h - z) / (Math.Tan(t) + Math.Tan(tilt)) / Math.Cos(tilt), le = Math.Max(0, l - x), so = SoilAt(dig, z + l / 2 * Math.Sin(tilt)).Bond; double pull = Math.Min(bar, Math.PI * 0.11 * le * so / 1.5) / st; tt += pull * Math.Cos(t + tilt); tn += pull * Math.Sin(t + tilt); }
                res = c * h / Math.Sin(t) + (w * Math.Cos(t) + tn) * phi + tt; worst = Math.Min(worst, res / (w * Math.Sin(t)));
            }
            return worst;
        }
        q.Steel = $"gozhdë Ø25, L {M(q.Nail)} m, çdo {Cm(q.Step)}×{Cm(q.Step)} cm; beton i spërkatur {Cm(q.D)} cm me dy rrjeta Q188"; foreach (double z in zs) q.Ties.Add(new DigTie { Z = z, Along = st, Tilt = tilt * 180 / Math.PI, Len = q.Nail });
        q.Checks.Add(new("Prizmi i gozhduar", Num.F(f, "0.00"), "≥ 1.00 (EC7, komb. 2)", f >= 1, "gozhdë më të gjata ose më të dendura"));
        q.Checks.Add(new("Gjatësia e gozhdës", $"{M(q.Nail)} m", $"≥ {M(0.6 * h)} m", q.Nail >= 0.6 * h - 0.051, "gozhdë më të gjata"));
        if (s.HasNear && q.Nail * Math.Cos(tilt) > s.Near / 1000) q.Checks.Add(new("Gozhdët dalin nën fqinjin", "duhet leja e tij", "", null)); if (s.HasNear) q.Checks.Add(new("Gozhdimi pranë fqinjit", "lëviz më shumë", "", null, "te fqinji zgjidh pilota ose diafragmë"));
        WaterChecks(dig, q, double.PositiveInfinity, Water(dig)); q.Reach = q.Nail * Math.Cos(tilt);
        for (int k = 0; k < zs.Count; k++) q.Phases.Add(new($"Radha {k + 1}", $"gërmim deri {M(Math.Min(h, zs[k] + 0.5))} m, betoni i spërkatur, gozhdët, rrjeta", Math.Min(h, zs[k] + 0.5))); if (zs.Count == 0 || zs[^1] + 0.5 < h) q.Phases.Add(new("Deri në fund", "gërmim dhe beton i spërkatur", h));
    }

    /// <summary>Me parcela (nën themelin e fqinjit): copa të ngushta që hapen me radhë, jo ngjitur me njëra-tjetrën.</summary>
    static void Panels(Dig dig, DigPart q, Urim r)
    {
        var s = q.Side; q.Steel = $"beton C25/30, t {Cm(q.D)} cm, rrjetë Ø12/20 në të dy faqet";
        q.Checks.Add(new("Gjerësia e parcelës", $"{Cm(q.Step)} cm", "≤ 125 cm", q.Step <= 1250, "parcelë më e ngushtë")); q.Checks.Add(new("Thellësia me parcela", $"{M(q.H)} m", "≤ 4 m", q.H <= 4, "zgjidh pilota ose diafragmë"));
        // muri si bllok: shtytja aktive me dheun e pakësuar ndaj peshës, me përmbysje rreth këmbës
        var w = new DigWall { Soil = dig.Layers(), L = q.H, H = q.H, EI = 1e5, Q = s.Load }; double ka = DigWall.Ka(SoilAt(dig, q.H / 2).Phi * Math.PI / 180, 0), g = SoilAt(dig, q.H / 2).Gamma, c = SoilAt(dig, q.H / 2).C;
        double push = Math.Max(0, ka * g * q.H - 2 * c * Math.Sqrt(ka)), over = push * q.H * q.H / 6 * 1.35 + ka * s.Load * q.H * q.H / 2 * 1.5, own = (25 * q.D / 1000 * q.H + (s.HasNear ? 0.35 * s.NearFloors * r.DigFloorLoad * 3 : 0)) * q.D / 2000;
        q.Checks.Add(new("Parcela qëndron vetë", $"{Num.F(own, "0")}", $"≥ {Num.F(over, "0")} kNm/m", own >= over ? true : null, "mbaje me puntel ose anker derisa të mbyllet radieri")); _ = w;
        WaterChecks(dig, q, double.PositiveInfinity, Water(dig));
        for (int k = 0; k < 4; k++) q.Phases.Add(new($"Parcelat {new[] { "1, 5, 9…", "3, 7, 11…", "2, 6, 10…", "4, 8, 12…" }[k]}", "gërmim, hekuri, betoni; tjetra pas 3 ditësh", q.H));
    }

    // ================================================================= fazat e murit

    static void PhasesOf(DigPart q)
    {
        var s = q.Side; string wall = s.Kind switch
        {
            DigKind.Secant => "pilotat pa armim një po një jo, pastaj ato me armim që i kafshojnë", DigKind.Diaphragm => "panelet një po një jo, me lëng bentonit", DigKind.SheetPile => "ngulen palankolat", DigKind.Berlin => "shpohen vrimat dhe vihen profilet",
            DigKind.Jet => "kolonat me jet, tubi vihet sa është i freskët", DigKind.Micropiles => "shpohen dhe injektohen mikropilotat", _ => "shpohen pilotat një po një jo",
        };
        q.Phases.Add(new("Muri", wall, 0)); if (s.Kind is not (DigKind.SheetPile or DigKind.Berlin)) q.Phases.Add(new("Trau i kokës", $"{Cm(q.D + 300)}×{Cm(CapH(q))} cm i lidh të gjitha", 0));
        for (int k = 0; k < q.Ties.Count; k++)
        {
            var t = q.Ties[k];
            if (s.Hold == DigHold.Slabs) { q.Phases.Add(new($"Soleta {k + 1}", t.Z < 0.5 ? "betonohet mbi tokë; nën të gërmohet nga hapja" : $"gërmim deri {M(t.Z + 0.5)} m, pastaj soleta", t.Z < 0.5 ? 0 : Math.Min(q.H, t.Z + 0.5))); continue; }
            q.Phases.Add(new(s.Hold == DigHold.Anchors ? $"Ankerat {k + 1}" : $"Puntelat {k + 1}", s.Hold == DigHold.Anchors ? $"gërmim deri {M(t.Z + 0.5)} m, shpimi, injektimi, prova dhe tendosja {Num.F(Math.Round(t.Lock / 10) * 10, "0")} kN" : $"gërmim deri {M(t.Z + 0.5)} m, vendosen tubat", Math.Min(q.H, t.Z + 0.5)));
        }
        q.Phases.Add(new("Deri në fund", "gërmim, betoni i varfër menjëherë, radieri", q.H));
        if (s.Hold == DigHold.Struts) q.Phases.Add(new("Heqja e puntelave", "pasi radieri dhe soleta e katit t’i zëvendësojnë", q.H));
    }

    public static double CapH(DigPart q) => q.D <= 300 ? 400 : q.D <= 650 ? 600 : 800;

    // ================================================================= pilotat në plan

    /// <summary>Boshti i murit të anës i: fillimi dhe fundi, ku takohet me fqinjët.</summary>
    public (P2 A, P2 B) Axis(int i)
    {
        int n = Dig.P.Count; var (a, b) = Dig.Edge(i); var o = Dig.Out(i) * Parts[i].Off; P2 End(int j, P2 at) { var s = Parts[j]; if (!s.Side.Embedded) return at + o; var (c, d) = Dig.Edge(j); var v = Dig.Out(j) * s.Off; var x = Cross(a + o, b + o, c + v, d + v); return x is { } y && (y - at).Len < 6 * Math.Max(s.Off, Parts[i].Off) + 500 ? y : at + o; }
        return (End((i + n - 1) % n, a), End((i + 1) % n, b));
    }
    static P2? Cross(P2 a, P2 b, P2 c, P2 d) { var u = b - a; var v = d - c; double k = u.Cross(v); return Math.Abs(k) < 0.02 * u.Len * v.Len ? null : a + u * ((c - a).Cross(v) / k); }

    void Place()
    {
        int nr = 0, n = Parts.Count;
        foreach (var q in Parts)
        {
            var s = q.Side; if (!(s.Piles || s.Kind is DigKind.Berlin or DigKind.Micropiles or DigKind.Jet)) continue; var (a, b) = Axis(q.I); double len = (b - a).Len; if (len < q.Step * 0.5) continue; var u = (b - a).Unit; var o = Dig.Out(q.I);
            int cyc = s.Kind == DigKind.Secant ? q.Plain + 1 : s.Kind == DigKind.Jet ? 2 : 1, m = Math.Max(1, (int)Math.Ceiling(len / q.Step - 0.05)); if (s.Kind == DigKind.Secant && q.Plain == 2) while (m % 3 != 2) m++; else if (cyc == 2 && m % 2 == 1) m++;
            // qoshja është e përbashkët kur ana para saj ka të njëjtin mur
            var prev = Parts[(q.I + n - 1) % n]; bool shared = Same(prev, q) && q.I > 0, closes = q.I == n - 1 && Same(q, Parts[0]); double st = len / m;
            for (int k = shared ? 1 : 0; k <= (closes ? m - 1 : m); k++)
            {
                bool steel = s.Kind == DigKind.Secant ? q.Plain == 2 ? k % 3 == 1 : k % 2 == 1 : s.Kind != DigKind.Jet || k % 2 == 1; int grp = k / cyc % 2;
                q.Piles.Add(new(a + u * (k * st), s.Kind == DigKind.Berlin ? q.D : q.D, steel, ++nr, cyc == 1 ? 1 + k % 2 : (steel ? 3 : 1) + grp));
            }
            if (s.Kind == DigKind.TwoRows) for (int k = 0; k < m; k++) q.Piles.Add(new(a + u * ((k + 0.5) * st) + o * Num.Up(1.2 * q.D, 50), q.D, true, ++nr, 3 + k % 2));
        }
        static bool Same(DigPart x, DigPart y) => x.Side.Kind == y.Side.Kind && Math.Abs(x.D - y.D) < 1 && Math.Abs(x.Step - y.Step) < 1;
    }

    // ================================================================= sasitë

    void Sum()
    {
        double vol = Dig.Area / 1e6 * Dig.H / 1000;
        foreach (var q in Parts)
        {
            var s = q.Side; void Add(string n, double v, string u) { if (v > 0) q.Qty.Add(new(n, v, u)); } double bar = 0;
            if (s.Open) { double a = Geo.Area(q.Face.Append(new P2(0, q.H)).ToList()); vol += Math.Abs(a) * q.Length; Add("Dheu i shpatit", Math.Abs(a) * q.Length, "m³"); continue; }
            if (s.Kind == DigKind.Nails) { double nn = q.Ties.Count * Math.Ceiling(q.Length / (q.Step / 1000)); Add("Gozhdë Ø25", nn, "copë"); Add("Shpimi i gozhdëve", nn * q.Nail, "m"); Add("Beton i spërkatur", q.Length * q.H * q.D / 1000, "m³"); continue; }
            if (s.Kind == DigKind.Panels) { Add("Parcela", Math.Ceiling(q.Length / (q.Step / 1000)), "copë"); Add("Betoni i parcelave", q.Length * q.H * q.D / 1000, "m³"); continue; }
            if (q.Piles.Count > 0)
            {
                int me = q.Piles.Count(x => x.Steel), pa = q.Piles.Count - me; double area = Math.PI * q.D * q.D / 4e6;
                if (s.Kind == DigKind.Berlin) { Add($"Profile {q.Profile}", me, "copë"); bar = me * q.Wall * Heb(SteelProfile.Parse(q.Profile)!).A * 7.85e-3; Add("Dërrasa", q.Length * q.H, "m²"); }
                else
                {
                    if (pa > 0) Add(s.Kind == DigKind.Jet ? "Kolona jet pa tub" : "Pilota pa armim", pa, "copë"); Add(s.Kind == DigKind.Jet ? "Kolona jet me tub" : s.Kind == DigKind.Micropiles ? "Mikropilota" : "Pilota me armim", me, "copë");
                    Add("Shpimi", q.Piles.Count * q.Wall, "m"); Add("Betoni i pilotave", q.Piles.Count * q.Wall * area, "m³");
                    bar = q.Profile.Length > 0 ? me * q.Wall * (s.Kind is DigKind.Micropiles or DigKind.Jet ? TubeOf(q.Profile).A : Heb(SteelProfile.Parse(q.Profile)!).A) * 7.85e-3
                        : me * (q.Bars * Urim.Area(q.Dia) * 7.85e-3 * (q.Wall + 0.5) + Urim.Area(q.DiaSp) * 7.85e-3 * Math.PI * (q.D - 150) / q.StepSp * q.Wall);
                }
            }
            if (s.Kind == DigKind.Diaphragm) { Add("Betoni i diafragmës", q.Length * q.Wall * q.D / 1000, "m³"); bar = q.Length * q.Wall * 2.4 * Urim.Area(q.Dia) * 1000 / q.StepSp * 7.85e-3; }
            if (s.Kind == DigKind.SheetPile) { Add("Palankola", q.Length * q.Wall, "m²"); bar = q.Length * q.Wall * Sheets.First(x => x.Name == q.Profile).Kg; }
            if (s.Kind is not (DigKind.SheetPile or DigKind.Berlin)) Add("Trau i kokës", q.Length * (q.D + 300) / 1000 * CapH(q) / 1000, "m³");
            if (s.Hold == DigHold.Anchors && q.Ties.Count > 0) { double c = q.Ties.Sum(t => Math.Max(1, Math.Round(q.Length / t.Along))); Add("Ankera", c, "copë"); Add("Gjatësia e ankerave", q.Ties.Sum(t => Math.Max(1, Math.Round(q.Length / t.Along)) * t.Len), "m"); }
            if (s.Hold == DigHold.Struts && q.Ties.Count > 0) Add("Puntela", q.Ties.Sum(t => Math.Max(1, Math.Round(q.Length / t.Along))), "copë"); Add("Çeliku", bar, "kg");
        }
        Volume = vol; Qty.Add(new("Dheu që del", vol, "m³")); Qty.AddRange(Parts.SelectMany(p => p.Qty).Where(x => x.Name != "Dheu i shpatit").GroupBy(x => (x.Name, x.Unit)).Select(g => new DigQty(g.Key.Name, g.Sum(x => x.Value), g.Key.Unit)));
    }

    // ================================================================= çfarë shkon me vendin

    /// <summary>Mënyrat e renditura për anën i: ajo që shkon me ujin, fqinjin dhe thellësinë para; arsyeja me dy fjalë.</summary>
    public static List<(DigKind Kind, bool Ok, string Why)> Suggest(Dig dig, int i)
    {
        var s = dig.Sides[i]; double h = dig.H / 1000, zw = Water(dig), near = s.HasNear ? s.Near / 1000 : 99; bool wet = zw < h, tight = near < 1.5 * h, free = near > h * 1.2 + 1.5; var soft = SoilAt(dig, h * 0.7);
        var l = new List<(DigKind, bool, string, int)>
        {
            (DigKind.Slope, free && !wet && h <= 6, !free ? "s’ka vend" : wet ? "ka ujë" : h > 6 ? "shumë e thellë" : "më e lira", 0), (DigKind.Berms, free && !wet, !free ? "s’ka vend" : wet ? "ka ujë" : "ka vend", h > 6 ? 0 : 2),
            (DigKind.Secant, true, wet && tight ? "uji dhe fqinji" : wet ? "mban ujin" : tight ? "e ngurtë te fqinji" : "shkon kudo", wet || tight ? 0 : 3), (DigKind.Diaphragm, true, "më e shtrenjtë", h > 10 ? 0 : 4),
            (DigKind.Tangent, !wet, wet ? "lëshon ujin" : "pa ujë", tight ? 1 : 3), (DigKind.Spaced, !wet && soft.C >= 5, wet ? "lëshon ujin" : soft.C < 5 ? "dheu bie mes pilotave" : "më pak pilota", tight ? 2 : 1), (DigKind.TwoRows, !wet, wet ? "lëshon ujin" : "pa ankera", 4),
            (DigKind.Berlin, !wet && !tight, wet ? "lëshon ujin" : tight ? "lëviz te fqinji" : "e shpejtë", 1), (DigKind.SheetPile, !tight && soft.C < 40, tight ? "dridhje te fqinji" : soft.C >= 40 ? "nuk ngulet" : "mban ujin", wet ? 1 : 3),
            (DigKind.Micropiles, !wet, wet ? "lëshon ujin" : "makineri e vogël", 4), (DigKind.Jet, soft.C < 40, soft.C >= 40 ? "dheu shumë i fortë" : "mban ujin", 5), (DigKind.Nails, !wet && !tight && soft.C >= 5, wet ? "ka ujë" : tight ? "lëviz te fqinji" : soft.C < 5 ? "dheu nuk rri vetë" : "pa pilota", 2),
            (DigKind.Panels, tight && !wet && h <= 4, wet ? "ka ujë" : h > 4 ? "deri 4 m" : tight ? "nën fqinjin" : "vetëm nën fqinjin", 3),
        };
        return l.OrderByDescending(x => x.Item2).ThenBy(x => x.Item4).Select(x => (x.Item1, x.Item2, x.Item3)).ToList();
    }

    /// <summary>Mbrojtja e parë e një ane: mënyra që shkon me vendin, me përmasat që kalojnë.</summary>
    public static DigSide First(VkProject? p, Dig dig, int i, Urim r) { var s = dig.Sides[i].Copy(); s.Kind = Suggest(dig, i)[0].Kind; return Fit(p, dig, i, s, r); }

    /// <summary>
    /// "Zgjidhi vetë": për të njëjtën mënyrë provon përmasat nga më e vogla, pa mbështetje kur gropa është e cekët, pastaj me ankera (ose siç është
    /// zgjedhur), deri sa kalojnë të gjitha; nëse asnjë, kthen më të mirën.
    /// </summary>
    public static DigSide Fit(VkProject? p, Dig dig, int i, DigSide side, Urim r)
    {
        var d = dig.Copy(); double h = dig.H / 1000; DigSide? best = null; int bad = int.MaxValue;
        double[] ds = side.Kind switch { DigKind.Secant or DigKind.Tangent or DigKind.Spaced or DigKind.TwoRows => new[] { 600.0, 800, 1000, 1200 }, DigKind.Diaphragm => new[] { 600.0, 800, 1000 }, _ => new[] { 0.0 } };
        var holds = !side.CanHold ? new[] { DigHold.None } : side.Held is { } held ? new[] { held } : h <= 5 ? new[] { DigHold.None, DigHold.Anchors } : new[] { DigHold.Anchors };
        foreach (var hold in holds)
            foreach (int rows in hold is DigHold.Anchors or DigHold.Struts ? new[] { 0, Math.Max(2, (int)Math.Ceiling((h - 1.5) / 2.2)) } : new[] { 0 })
                foreach (double dia in ds)
                {
                    var s = side.Copy(); s.Hold = hold; s.D = dia; s.Step = dia > 0 && s.Kind != DigKind.Diaphragm ? DefStep(s.Kind, dia) : 0; s.Len = 0; s.Rows = rows; s.Along = 0; s.Bars = null; s.Ratio = 0; if (!side.Piles) s.Profile = null;
                    d.Sides[i] = s; var q = Part(p, d, i, r); int no = q.Checks.Count(c => c.Ok == false); if (no == 0) return s; if (no < bad) { bad = no; best = s; }
                }
        return best ?? side;
    }
}
