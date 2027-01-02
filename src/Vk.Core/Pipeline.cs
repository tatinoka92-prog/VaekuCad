using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Schedule;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;

namespace Vk.Core;

/// <summary>
/// Zinxhiri i plotë: burimet (Revit / MIDAS) → projekti → armimi sipas Urimit → fletët.
/// Përdoret nga komandat e AutoCAD-it dhe nga vk-preview.
/// </summary>
public static class Pipeline
{
    /// <summary>
    /// Ngarkon projektin. Revit-i jep gjeometrinë dhe armimin 3D; MIDAS-i jep As,nev
    /// (ose, pa Revit, edhe gjeometrinë). Të dyja bashkohen sipas pozitës.
    /// </summary>
    public static VkProject Load(string? revitJson, string? midasRaw, List<string> log)
    {
        VkProject? rv = null, md = null;
        if (!string.IsNullOrWhiteSpace(revitJson)) { rv = VkJson.Load(revitJson); log.Add($"Revit: {rv.Elements.Count} elemente, {rv.Elements.Sum(e => e.Rebar.Count)} bashkësi shufrash."); LevelNames.Clean(rv); }
        if (!string.IsNullOrWhiteSpace(midasRaw)) { md = MidasSource.Load(midasRaw, log); LevelNames.Clean(md); }
        if (rv is null && md is null) throw new ArgumentException("Jep të paktën një burim: vk_cad.json (Revit) ose dosjen raw të MIDAS-it.");
        if (rv is null) { Align(md!, log); PileDesign.Normalize(md!); CorePits.Normalize(md!, log); log.AddRange(ModelWarnings(md!, new Urim())); return md!; }
        SlabLoops(rv);
        Analysis.StairLandings.Normalize(rv, log);   // sheshpushimet e modeluara si dysheme
        CutColumns(rv, log);
        if (md is not null) { MergeRequirements(rv, md, log); rv.Source = "revit+midas"; }
        Class(rv, md, log);
        Align(rv, log);
        // pilotat (kolona "PILOTA…" ose nën nivelin më të ulët) dhe kokat mbi to: themele me rol
        PileDesign.Normalize(rv);
        // muret që fillojnë brenda radierit dhe gropa e ashensorit që mungon në model
        CorePits.Normalize(rv, log);
        SlabLevels.Fill(rv, log);
        RevitRebar.Normalize(rv, log);
        log.AddRange(ModelWarnings(rv, new Urim()));
        return rv;
    }

    /// <summary>
    /// Klasa e betonit nga Revit-i nën C16/20 është ajo e betonit të varfër ose e një materiali pa vlerë, jo e strukturës (EC8 5.4.1.1(1)P):
    /// merret ajo e MIDAS-it, kur ka. Elementet me klasë të vetën nuk preken.
    /// </summary>
    internal static void Class(VkProject rv, VkProject? md, List<string> log)
    {
        static double Fck(string s) => double.TryParse(new string(s.SkipWhile(c => !char.IsDigit(c)).TakeWhile(char.IsDigit).ToArray()), out double v) ? v : 0;
        string was = rv.Info.Concrete; double f = Fck(was); if (f <= 0 || f >= 16) return; string now = md is not null && Fck(md.Info.Concrete) >= 16 ? md.Info.Concrete.Split('_', ' ')[0] : "";
        if (now.Length > 0) rv.Info.Concrete = now;
        log.Add($"{Warn}betoni i strukturës te eksporti i Revit-it është {was}, nën C16/20 që kërkon EC8. " + (now.Length > 0 ? $"U mor {now} nga MIDAS-i." : "Vendos klasën te Rregullat (RG-02)."));
    }

    /// <summary>
    /// Soleta ku eksporti ka ndërruar vendet e konturit të jashtëm dhe të një hapjeje (hapja me shumë kthesa ka perimetër më të gjatë):
    /// kontur i jashtëm është ai me sipërfaqen më të madhe, kur tjetri është brenda tij.
    /// </summary>
    static void SlabLoops(VkProject p)
    {
        foreach (var e in p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count >= 3 && e.Holes.Count > 0))
        {
            double A(List<P3> q) => Math.Abs(Geo.Area(q.Select(x => x.XY).ToList()));
            int i = Enumerable.Range(0, e.Holes.Count).MaxBy(j => A(e.Holes[j]));
            var big = e.Holes[i].Select(x => x.XY).ToList();
            if (A(e.Holes[i]) <= A(e.Outline) || !Geo.Inside(big, Geo.Centroid(e.Outline.Select(x => x.XY).ToList()))) continue;
            (e.Outline, e.Holes[i]) = (e.Holes[i], e.Outline);
        }
    }

    /// <summary>
    /// Kolona drejtkëndëshe që Revit-i e ka prerë te muri i bashkuar (Join Geometry): seksioni merret i plotë b × h, sepse kolona ka
    /// përparësi ndaj murit (stafat dhe shufrat shkojnë në gjithë seksionin). Kolona në formë L ose T nuk preket: pjesa që i mungon
    /// drejtkëndëshit duhet të jetë brenda një muri.
    /// </summary>
    static void CutColumns(VkProject p, List<string> log)
    {
        var walls = p.Of(Cat.Wall).Where(w => (w.P2.XY - w.P1.XY).Len > 1 && w.B > 0).ToList(); int n = 0;
        foreach (var c in p.Of(Cat.Column).Where(c => c.B > 0 && c.H > 0 && c.Profile is { Kind: ShapeKind.Polygon, Holes.Count: 0, Steel: null or "" } q && q.Outline.Count >= 3))
        {
            var o = c.Profile!.Outline; double hb = c.B / 2, hh = c.H / 2, area = Math.Abs(Geo.Area(o));
            if (o.Any(q => Math.Abs(q.X) > hb + 3 || Math.Abs(q.Y) > hh + 3) || area > c.B * c.H * 0.995 || area < c.B * c.H * 0.2) continue;
            double z0 = Math.Min(c.P1.Z, c.P2.Z), z1 = Math.Max(c.P1.Z, c.P2.Z);
            var near = walls.Where(w => Math.Min(w.P1.Z, w.P2.Z) < z1 - 100 && Math.Max(w.P1.Z, w.P2.Z) + w.H > z0 + 100).Select(w =>
            {
                // muri i bashkuar vazhdon deri te faqja tjetër e kolonës, edhe kur boshti i tij mbaron në mes të saj
                var d = (w.P2.XY - w.P1.XY).Unit; double x = Math.Max(c.B, c.H); var s = d.Perp * (w.B / 2); var a = w.P1.XY - d * x; var b = w.P2.XY + d * x;
                return new List<P2> { a - s, b - s, b + s, a + s };
            }).ToList();
            int miss = 0, inWall = 0;
            for (double x = -hb + 12.5; x < hb; x += 25)
                for (double y = -hh + 12.5; y < hh; y += 25)
                {
                    var q = new P2(x, y); if (Geo.Inside(o, q)) continue;
                    miss++; var g = q.Rot(c.Angle) + c.P2.XY;
                    if (near.Any(w => Geo.Inside(w, g) || Geo.DistToPoly(w, g) < 15)) inWall++;
                }
            if (miss == 0 || inWall < miss * 0.9) continue;
            c.Profile = null; n++;
        }
        if (n > 0) log.Add($"Kolona të prera nga muri në modelin e Revit-it, të marra me seksionin e plotë: {n}");
    }

    /// <summary>Fillimi i mesazheve që tregojnë një mungesë ose dyshim te modeli (Studio i nxjerr te faqja e projektit).</summary>
    public const string Warn = "KUJDES: ";

    /// <summary>
    /// Mungesat e modelit që i plotëson armimi me supozime ose që e lënë një element pa mbështetje: panelet e hapura, trarët
    /// pa mbështetje, pushimet e shkallëve pa tra, gropat e supozuara. Llogariten nga modeli, prandaj zhduken sapo plotësohet ai.
    /// </summary>
    public static List<string> ModelWarnings(VkProject p, Urim r)
    {
        var res = PlanGaps.Warnings(p);
        if (p.Skipped.Count > 0) res.Insert(0, $"{Warn}{Edit.PlanEdit.SkippedText(p.Skipped)}. Janë ende te NDRYSHIMET e planit: hiqi, ose ktheji si ishin.");
        res.AddRange(SamePlace.Warnings(p)); res.AddRange(BeamEnds.Warnings(p)); res.AddRange(Footings.BareTexts(p, r).Select(x => Warn + x.Text)); if (Footings.OverText(p, r) is { Length: > 0 } over) res.Add(Warn + over);
        res.AddRange(p.Manual.Orphans(p, r.For(p.Info)).Select(x => Warn + x + ". Shikoje te \"Armimi\"."));
        foreach (var g in StairDesign.Unsupported(p, r).GroupBy(x => x.Flight.Mark))
            res.Add($"{Warn}shkalla {g.Key}: {(g.Count() == 1 ? "pushimi" : "pushimet")} në {string.Join(", ", g.OrderBy(x => x.Landing.Z).Select(x => Num.Level(x.Landing.Z)).Distinct())} pa tra ose mur te skaji i largët. " +
                    $"Armimi e supozon traun {Num.Cm(StairPlate.SupposedB)}×{Num.Cm(StairPlate.SupposedH)} (në plan me vijë të kuqe të ndërprerë): konfirmoje ose modeloje.");
        // krahu që nuk e prek soletën, ose niset pa themel: një rresht për çdo shkallë dhe tekst
        foreach (var g in StairDesign.Flights(p, r).SelectMany(f => new[] { f.Lower, f.Upper }.Select(x => (f.Mark, Text: StairDesign.Loose(p, x)))).Where(x => x.Text.Length > 0).Distinct().GroupBy(x => x.Mark))
            res.Add($"{Warn}shkalla {g.Key}: {string.Join("; ", g.Take(3).Select(x => x.Text))}{(g.Count() > 3 ? $"; dhe {g.Count() - 3} vende të tjera" : "")}.");
        // krahët që nuk kalojnë: trashësia e nevojshme, një rresht për çdo shkallë
        var flights = StairDesign.Run(p, r).SelectMany(c => c.Flights.Where(f => f.Fail).Select(f => (Case: c, Flight: f))).ToList();
        // skaji pa soletë, tra ose mur: mungon në model, trashësia nuk ka faj
        foreach (var g in flights.GroupBy(x => x.Case.Mark).Select(g => (g.Key, Z: g.SelectMany(x => new[] { x.Flight.F.Lower, x.Flight.F.Upper }).Where(x => x.Missing).Select(x => x.Z).Distinct().OrderBy(z => z).ToList())).Where(g => g.Z.Count > 0))
            res.Add($"{Warn}shkalla {g.Key}: krahu nuk ka ku të mbështetet në {string.Join(", ", g.Z.Select(z => Num.Level(z)).Distinct())}: vizato soletën, traun ose murin.");
        foreach (var g in flights.Where(x => x.Flight.Thin).GroupBy(x => x.Case.Mark))
        {
            var ts = g.Select(x => x.Flight.F.T).Distinct().OrderBy(t => t).Select(Num.Cm);
            double need = g.Max(x => x.Flight.TNeed); int n = g.Sum(x => x.Case.Same);
            res.Add($"{Warn}shkalla {g.Key}: {(n == 1 ? "1 krah nuk kalon" : n + " krahë nuk kalojnë")} me t = {string.Join(" / ", ts)} cm " +
                    $"(l deri {g.Max(x => x.Flight.L) / 1000:0.00} m; {string.Join(", ", g.SelectMany(x => x.Flight.Why.Split(", ")).Where(x => x != FlightDesign.NoRest).Distinct())}). " +
                    (need > 0 && g.All(x => x.Flight.TNeed > 0) ? $"Duhen t = {Num.Cm(need)} cm: rrite pllakën te modeli ose shto një mbështetje."
                        : "Trashësia vetëm nuk mjafton: shto një mbështetje ose ndrysho skemën."));
        }
        foreach (var c in StairOther.Run(p, r).Where(c => c.Fail))
            res.Add($"{Warn}shkalla {c.Mark}: {StairOther.Kind(c)} {c.Level}{(c.Same > 1 ? $" (×{c.Same})" : "")} nuk kalon me t = {Num.Cm(c.IsLanding ? c.Landing!.L.T : c.F.T)} cm ({c.Why}). " +
                    (c.TNeed > 0 ? $"Duhen t = {Num.Cm(c.TNeed)} cm: rrite pllakën te modeli." : string.Join(" ", c.Checks.Where(x => !x.Ok && x.Fix.Length > 0).Select(x => char.ToUpper(x.Fix[0]) + x.Fix[1..] + ".").Distinct())));
        foreach (var c in StairCurve.Run(p, r).Where(c => c.Fail))
            res.Add($"{Warn}shkalla {c.Mark}: {StairCurve.Kind(c)} {c.Level} → {c.LevelTo}{(c.Same > 1 ? $" (×{c.Same})" : "")} nuk kalon me t = {Num.Cm(c.F.T)} cm ({c.Why}). " +
                    (c.TNeed > 0 ? $"Duhen t = {Num.Cm(c.TNeed)} cm: rrite pllakën te modeli ose shto një mbështetje." : c.Checks.All(x => x.Ok || x.Name.StartsWith("Mbështetja")) ? "Vizato soletën, pushimin ose traun ku mbështetet." : "Trashësia vetëm nuk mjafton: vër një mur ose tra anash ose te kthesa, ose ndrysho skemën."));
        return res;
    }

    /// <summary>Drejton planin sipas akseve dhe e afron te origjina (ModelFrame); të dhënat e këqija lajmërohen.</summary>
    static void Align(VkProject p, List<string> log)
    {
        if (ModelFrame.Align(p) is { } msg) log.Add(msg);
        foreach (var w in Validate(p)) log.Add("KUJDES: " + w);
    }

    /// <summary>
    /// Kontrolli i të dhënave para armimit: elementet pa përmasa, me gjatësi zero ose pa nivele kalohen me një mesazh
    /// në vend që të rrëzojnë fletët më vonë.
    /// </summary>
    public static List<string> Validate(VkProject p)
    {
        var res = new List<string>();
        bool Finite(P3 q) => double.IsFinite(q.X) && double.IsFinite(q.Y) && double.IsFinite(q.Z);
        var bad = new List<Element>();
        foreach (var e in p.Elements)
        {
            string? why = null;
            if (!Finite(e.P1) || !Finite(e.P2) || e.Outline.Any(q => !Finite(q)) || (e.Path?.Any(q => !Finite(q)) ?? false)) why = "koordinata të pavlefshme";
            else if (e.Cat is Cat.Column or Cat.Beam or Cat.Wall && e.Length < 1) why = "gjatësi zero";
            else if (e.Cat is Cat.Column or Cat.Beam && (!(e.B > 0) || !(e.H > 0)) && e.Profile is null) why = "pa përmasa (b/h)";
            else if (e.Cat == Cat.Wall && !(e.B > 0)) why = "pa trashësi";
            else if (e.Cat is Cat.Slab && e.Outline.Count < 3) why = "pa kontur";
            else if (e.Cat is Cat.Slab && !(e.B > 0)) why = "pa trashësi";
            if (why is null) continue;
            bad.Add(e);
            if (bad.Count <= 12) res.Add($"{CatText(e.Cat)} {(e.Mark.Length > 0 ? e.Mark : e.Id)} ({e.Type}): {why} – u la jashtë.");
        }
        if (bad.Count > 12) res.Add($"… gjithsej {bad.Count} elemente me të dhëna të pavlefshme u lanë jashtë.");
        foreach (var e in bad) p.Elements.Remove(e);
        foreach (var e in p.Elements) foreach (var rb in e.Rebar.Where(rb => !(rb.Dia > 0) || rb.Curve.Count == 0 || rb.Curve.Any(q => !Finite(q))).ToList()) e.Rebar.Remove(rb);
        if (p.Levels.Count == 0 && p.Elements.Count > 0) res.Add("Projekti nuk ka nivele: katet merren nga kuotat e elementeve.");
        return res;
    }

    static string CatText(Cat c) => c switch
    {
        Cat.Column => "Kolona", Cat.Beam => "Trau", Cat.Wall => "Muri", Cat.Slab => "Soleta", Cat.Foundation => "Themeli", Cat.Stair => "Shkalla", _ => "Elementi"
    };

    /// <summary>Kalon As,nev nga kolonat e MIDAS-it te kolonat e Revit-it (XY ±150 mm, mbivendosje në z).</summary>
    public static int MergeRequirements(VkProject revit, VkProject midas, List<string> log, double tol = 150)
    {
        int n = 0;
        var mcols = midas.Of(Cat.Column).Where(c => c.Req is not null).ToList();
        foreach (var c in revit.Of(Cat.Column))
        {
            var mid = (c.P1.Z + c.P2.Z) / 2;
            var m = mcols.Where(x => (x.P1.XY - c.P1.XY).Len <= tol && x.P1.Z - 100 <= mid && mid <= x.P2.Z + 100)
                         .OrderBy(x => (x.P1.XY - c.P1.XY).Len).FirstOrDefault();
            if (m is null) continue;
            // forcat janë në boshtet e kolonës së MIDAS-it: kur kolona e Revit-it është e kthyer ~90°, b ↔ h
            double da = Math.Abs(Math.IEEERemainder(c.Angle - m.Angle, Math.PI));
            c.Req = m.Req!.Clone(da > Math.PI / 4); c.MidasIds = m.MidasIds; n++;
        }
        log.Add($"Revit+MIDAS: As,nev u lidh me {n} kolona.");
        return n;
    }

    /// <summary>
    /// Rregullat e projektit: betoni dhe çeliku që mungojnë merren nga modeli, dhe ata të dhënë shkruhen te të dhënat e projektit,
    /// që shënimet e çdo flete të thonë të njëjtën klasë me llogaritjen.
    /// </summary>
    internal static Urim Rules(VkProject p, Urim r)
    {
        // rregulla e kopjuar më parë nga modeli (For) nuk është e dhënë nga përdoruesi: mos e shkruaj si të tillë
        if (!r.ConcreteFromModel || r.Steel != p.Info.Steel) p.Info.Materials(r.ConcreteFromModel ? null : r.Concrete, r.Steel);
        return r.For(p.Info);
    }

    /// <summary>Plotëson armimin që mungon sipas rregullave të Urimit: trarët, kolonat dhe muret.</summary>
    public static void Detail(VkProject p, Urim r, List<string> log, ManualFile? manual = null)
    {
        if (manual is not null) p.Manual = manual;
        // hekuri me dorë ndjek kolonën e vet edhe kur ajo quhet ndryshe
        p.DeadN = null; p.Manual.Stamp(p, Rules(p, r)); manual = p.Manual = Edit.PlanTowers.Mirror(p, p.Manual.Follow(p, Rules(p, r)));
        PileDesign.Normalize(p); RevitRebar.Use(p, r.RevitRebar, log);
        r = Rules(p, r);
        // forcat e analizës së fundit te MIDAS, kur janë marrë (hapi 6)
        if (ForceDesign.Apply(p, r) is { Columns: > 0 } or { Beams: > 0 }) log.Add($"MIDAS: forcat e analizës për {p.Results!.Members.Count} kolona dhe trarë{(p.Results.Walls.Count > 0 ? $" dhe {p.Results.Walls.Count} mure" : "")}{(p.Results.Slabs.Count > 0 ? $"; momentet e {p.Results.Slabs.Count} soletave dhe themeleve" : "")} (marrë më {p.Results.When:dd.MM.yyyy HH:mm}).");
        // seksionet e kolonave të ndryshuara në plugin: para trarëve (faqet e mbështetjeve) dhe kolonave
        ColumnAnalysis.ApplySections(p, manual, r);
        if (p.Results is { Members.Count: > 0 } mf && mf.Since(p, r) is { Text.Length: > 0 } stale) log.Add($"MIDAS: {stale.Text}.");
        if (ForceDesign.Thetas(p).MaxBy(t => t.Worst) is { Worst: > StoreyTheta.Free } pd) log.Add($"MIDAS: efekti P-Δ te {pd.Level}, θ = {Num.F(pd.Worst, "0.00")}{(pd.Worst > StoreyTheta.Simple ? " mbi 0.20: struktura duhet ngurtësuar" : "")}; forcat e tërmetit u rritën deri {Num.F(StoreyTheta.Factor(pd.Worst), "0.00")} herë (EC8 4.4.2.2).");
        // trarët pa forca: vlerësimi nga ngarkesat vertikale, që hekuri të mos mbetet te minimumi
        if (BeamGravity.Apply(p, r) is > 0 and var est) log.Add($"Trarët: {est} pa forca nga MIDAS u llogaritën nga ngarkesat vertikale (1.35·G + 1.5·Q, pa tërmet) – vlerësim, derisa të vijnë forcat e analizës.");
        // trarët para kolonave: kolona e fortë – tra i dobët (EC8 4.4.2.3) llogaritet me hekurin e vërtetë të trarëve
        if (p.Of(Cat.Beam).Any()) BeamDetailer.Run(p, r, log, late: true);
        int n = ColumnDetailer.Run(p, r, log, manual);
        BeamDetailer.Again(p, r, log);
        if (n > 0) log.Add($"Rregullat e Urimit: u armuan {n} kolona pa armim.");
        if (p.Of(Cat.Wall).Any()) WallDetailer.Run(p, r, log);
    }

    /// <summary>
    /// "Optimizo fletët": lloji me formatin e zgjedhur te <see cref="SheetOptions.Fit"/> (<see cref="SheetFit"/>). Nga ndërtimi i parë mbeten
    /// mesazhet për elementet (pa armim …); numrat e fletëve dhe paralajmërimet janë ato të fletëve të reja.
    /// </summary>
    static List<Sheet> Fitted(VkProject p, Urim r, string kind, SheetOptions opt, List<string> log, Func<SheetOptions, List<string>, List<Sheet>> build, Func<SheetOptions, List<string>, List<Sheet>>? direct = null)
    {
        List<string>? first = null; var own = new List<string>();
        List<Sheet> Do(Func<SheetOptions, List<string>, List<Sheet>> f, SheetOptions o) { var l = new List<string>(); var s = f(o, l); first ??= l; return s; }
        var res = SheetFit.Run(kind, opt.FitFor(kind), opt, own, o => Do(build, o), direct is null ? null : o => Do(direct, o));
        log.AddRange(first!.Where(x => !x.StartsWith("K-", StringComparison.Ordinal) && !x.Contains("×A", StringComparison.Ordinal))); log.AddRange(own);
        if (opt.Details.Count > 0) { var had = res.Select(s => s.Warnings.Count).ToList(); opt.PutDetails(res, p, r); foreach (var (s, n) in res.Zip(had)) foreach (var w in s.Warnings.Skip(n)) log.Add($"{s.Code}: {w}"); }
        return res;
    }

    /// <summary>
    /// Fletët K-M të mureve: për çdo kafaz ashensori dhe grup muresh sizmikë prerjet + pamjet; muret e bazamentit
    /// gjithmonë në NJË fletë tip (detaji, pamja tip, qoshja, tabelat për të gjitha muret).
    /// </summary>
    public static List<Sheet> WallSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null)
    {
        PileDesign.Normalize(p);
        r = Rules(p, r);
        var res = Walls.Build(p, r, pools: false);
        return opt?.Arranged("K-M") == true ? Fitted(p, r, "K-M", opt, log, (o, l) => WallPages(p, r, res, l, firstNo, o)) : WallPages(p, r, res, log, firstNo, opt);
    }

    static List<Sheet> WallPages(VkProject p, Urim r, Walls.Result res, List<string> log, int firstNo, SheetOptions? opt)
    {
        var sheets = new List<Sheet>();
        int no = firstNo;
        string Next() => $"K-M-{no++:00}";
        foreach (var a in res.Assemblies.Where(a => a.Kind != WallKind.Basement)
                                        .OrderBy(a => a.Kind == WallKind.Core ? 0 : 1).ThenBy(a => a.Mark, NaturalComparer.Instance))
        {
            if (opt?.Only is { } few && !few.Contains(a.Mark)) continue;
            if (a.Stacks.All(s => s.Storeys.All(st => st.Bars.Count == 0))) { log.Add($"Muri {a.Mark}: pa armim – u kalua."); continue; }
            foreach (var sh in WallSheet.Assembly(p, res, a, r, Next, opt))
            {
                sh.Owners.Add(a.Mark);
                sh.Owners.AddRange(a.Stacks.Select(s => s.Mark));
                opt?.Apply(sh, p, r);
                sheets.Add(sh);
                foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
            }
        }
        if (opt?.Only?.Contains(Edit.Components.Basement) != false && WallSheet.Basement(p, res, r, Next(), opt) is { } bs)
        {
            bs.Owners.Add(Edit.Components.Basement);
            opt?.Apply(bs, p, r);
            sheets.Add(bs);
            foreach (var w in bs.Warnings) log.Add($"{bs.Code}: {w}");
        }
        else no--;
        log.Add($"Fletët e mureve: {sheets.Count} ({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}).");
        return sheets;
    }

    /// <summary>
    /// Fletët K-B të trarëve (horizontale, si Objekti D K.30/K.31): pamjet 1:50 majtas, ≤ 2 hapësira në rresht dhe pjesa
    /// tjetër poshtë; prerjet 1:20 dhe specifikimi i stafave në mes; tabelat djathtas. Disa trarë në një fletë kur nuk e
    /// zmadhojnë atë; trau që nuk nxë as në formatin më të madh vazhdon në fletën tjetër.
    /// </summary>
    public static List<Sheet> BeamSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null, ICollection<string>? only = null)
    {
        if (opt?.Arranged("K-B") == true)
        {
            if (opt.FitFor("K-B") is not { } fit) return Fitted(p, r, "K-B", opt, log, (o, l) => BeamPages(p, r, l, firstNo, o, only));
            // trarët i mbush vetë rregulli i fletës (rresht pas rreshti, prerjet dhe tabelat e përbashkëta), vetëm me formatin e zgjedhur
            var one = r.Copy(); one.BeamSheetMin = one.BeamSheetMax = fit;
            return Fitted(p, r, "K-B", opt, log, (o, l) => BeamPages(p, r, l, firstNo, o, only), (o, l) => BeamPages(p, one, l, firstNo, o, only));
        }
        return BeamPages(p, r, log, firstNo, opt, only);
    }

    static List<Sheet> BeamPages(VkProject p, Urim r, List<string> log, int firstNo, SheetOptions? opt, ICollection<string>? only)
    {
        PileDesign.Normalize(p);
        int no = firstNo;
        var sheets = BeamSheet.All(p, r, () => $"K-B-{no++:00}", log, opt, only);
        if (sheets.Count > 0)
            log.Add($"Fletët e trarëve: {sheets.Count} ({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}).");
        return sheets;
    }

    /// <summary>
    /// Fletët K-SP: plani i strukturave për çdo nivel në 1:100 (si Union Bank K-KP-07, ngjyrat e matura nga fleta), katet
    /// identikë një plan TIP; formati sipas planit, 1:150/1:200 vetëm kur nuk nxë as në A0.
    /// </summary>
    public static List<Sheet> PlanSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null)
    {
        PileDesign.Normalize(p);
        r = Rules(p, r);
        if (opt?.FitFor("K-SP") is { } fit)
        {
            // planet e kateve bien njëri mbi tjetrin në çdo fletë: formati i përbashkët, shkalla rritet vetëm kur plani nuk nxë
            var made = Plans(opt.Plan, log);
            if (opt.OnFit is { } tell)
            {
                var free = opt.Plan!.Clone(); free.Fit = null; var was = Plans(free, new List<string>()); int cls = SheetFit.Class(SheetFit.Of(fit, false));
                SheetBrief B(Sheet s, bool now) => new(s.Code, s.Key, s.Format.Name, s.Scales, SheetFit.Fill(s), !now ? "" : s.Warnings.Any(w => w.StartsWith("Plani nuk nxë", StringComparison.Ordinal) && w.Contains("zgjidh")) || SheetFit.Class(s.Format) < cls ? SheetFit.TooBig : s.Scales != was[0].Scales ? $"shkalla {was[0].Scales} → {s.Scales}" : "");
                tell(new FitReport("K-SP", fit, was.Select(s => B(s, false)).ToList(), made.Select(s => B(s, true)).ToList()));
            }
            return made;
        }
        return Plans(opt?.Plan, log);

        List<Sheet> Plans(PlanNotes? notes, List<string> log)
        {
            int no = firstNo; var sheets = PlanSheet.All(p, r, () => $"K-SP-{no++:00}", log, notes);
            if (opt is { Details.Count: > 0 }) foreach (var s in sheets) opt.PutDetails(s, p, r);
            if (sheets.Count > 0)
                log.Add($"Planet e strukturave: {sheets.Count} ({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}).");
            return sheets;
        }
    }

    /// <summary>Fletët K-KP: plani i piketimit të themelit 1:100 me tabelat e largësive nga akset (kolonat, muret, themelet, pilotat).</summary>
    public static List<Sheet> SettingOutSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null)
    {
        if (opt?.FitFor("K-KP") is not null) return Fitted(p, r, "K-KP", opt, log, (o, l) => SettingOutSheets(p, r, l, firstNo, o));
        PileDesign.Normalize(p);
        r = Rules(p, r);
        int no = firstNo;
        var sheets = SettingOutSheet.All(p, r, () => $"K-KP-{no++:00}", opt);
        if (sheets.Count > 0) log.Add($"Plani i piketimit: {sheets.Count} fletë ({string.Join(", ", sheets.Select(s => s.Format.Name))}).");
        return sheets;
    }

    /// <summary>Fletët K-GR: plani i gërmimit me mbrojtjen e çdo ane dhe prerjet me dheun, fazat, kontrollin dhe diagramet; bosh pa gropa.</summary>
    public static List<Sheet> DigSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null)
    {
        if (opt?.Plan is not { Digs.Count: > 0 } notes) return new();
        string? to = opt.FitFor("K-GR"); List<Sheet> Digs(SheetOptions o, List<string> l) { int n = firstNo; return DigSheet.All(p, Rules(p, r), () => $"K-GR-{n++:00}", notes, o); }
        List<Sheet> Own(int from, string? fit) { int n = from; return Details.DetailSheet.OfDigs(p, Rules(p, r), () => $"K-GR-{n++:00}", opt, fit); }
        // planet dhe prerjet rregullohen në formatin e zgjedhur; detajet rreshtohen vetë prapa tyre
        List<Sheet> sheets; var tell = opt.OnFit;
        if (to is null) sheets = Digs(opt, log);
        else try
        {
            if (tell is not null) opt.OnFit = f => tell(f with { Before = f.Before.Concat(Own(firstNo + f.Before.Count, null).Select(SheetFit.BriefOf)).ToList(), After = f.After.Concat(Own(firstNo + f.After.Count, to).Select(SheetFit.BriefOf)).ToList() });
            sheets = Fitted(p, r, "K-GR", opt, log, Digs);
        }
        finally { opt.OnFit = tell; }
        if (sheets.Count > 0) { var own = Own(firstNo + sheets.Count, to); sheets.AddRange(own); foreach (var s in own) foreach (var w in s.Warnings) log.Add($"{s.Code}: {w}"); }
        if (sheets.Count > 0) log.Add($"Gërmimi: {sheets.Count} fletë ({string.Join(", ", sheets.Select(s => s.Format.Name))}).");
        return sheets;
    }

    /// <summary>Vetëm fletët K-GR me detajet e gërmimit. <paramref name="before"/> = sa plane dhe prerje kanë para tyre (−1: llogaritet).</summary>
    public static List<Sheet> DigDetailSheets(VkProject p, Urim r, SheetOptions opt, ref int before)
    {
        if (opt.Plan is not { Digs.Count: > 0 } notes) return new(); string? to = opt.FitFor("K-GR"); r = Rules(p, r);
        if (before < 0) before = to is null ? notes.Digs.Sum(g => DigDesign.Of(p, g, r) is var d && (g.Error.Length > 0 || d.Parts.Count == 0) ? 0 : 1 + DigSheet.Groups(d).Count) : DigSheets(p, r, new List<string>(), 1, opt).Count(s => s.Page is null);
        if (before == 0) return new(); int no = before + 1; return Details.DetailSheet.OfDigs(p, r, () => $"K-GR-{no++:00}", opt, to);
    }

    /// <summary>Fletët K-PO: prerjet e objektit (1-1, 2-2 …) që ka vizatuar përdoruesi në plan, me projektin e armuar; bosh pa vija.</summary>
    public static List<Sheet> SectionSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null)
    {
        if (opt?.Plan is not { Cuts.Count: > 0 } notes) return new();
        if (opt.FitFor("K-PO") is not null) return Fitted(p, r, "K-PO", opt, log, (o, l) => SectionSheets(p, r, l, firstNo, o));
        r = Rules(p, r); int no = firstNo; var sheets = CutSheet.All(p, r, () => $"K-PO-{no++:00}", notes, opt);
        if (sheets.Count > 0) log.Add($"Prerjet e objektit: {sheets.Count} fletë ({string.Join(", ", sheets.Select(s => s.Format.Name))}).");
        return sheets;
    }

    /// <summary>Fletët K-D: detajet konstruktive nga biblioteka, me përmasat dhe hekurin e projektit; bosh pa faqe me detaje.</summary>
    public static List<Sheet> DetailSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null)
    {
        if (opt?.Pages.Any(x => !x.IsDig) != true) return new();
        r = Rules(p, r).Of(p.Elements); int no = firstNo; List<Sheet> Make(string? fit) { no = firstNo; return Details.DetailSheet.All(p, r, () => $"K-D-{no++:00}", opt, fit); }
        string? to = opt.FitFor("K-D"); var sheets = Make(to);
        if (opt.OnFit is { } tell && to is not null) { tell(new FitReport("K-D", to, Make(null).Select(SheetFit.BriefOf).ToList(), sheets.Select(SheetFit.BriefOf).ToList())); }
        foreach (var s in sheets) foreach (var w in s.Warnings) log.Add($"{s.Code}: {w}");
        log.Add($"Detajet konstruktive: {sheets.Count} fletë ({string.Join(", ", sheets.Select(s => s.Format.Name))}).");
        return sheets;
    }

    /// <summary>
    /// Armimi i soletave (K-S) dhe i radierit (K-TH) mbi bazën e planeve K-SP: rrjetat poshtë/sipër në X dhe Y, shtesat
    /// mbi trarë, shufrat rreth hapjeve; tabela e hekurit sipër legjendës.
    /// </summary>
    /// <param name="only">"K-TH" = vetëm themelet, "K-S" = vetëm soletat; null = të gjitha.</param>
    public static List<Sheet> SlabSheets(VkProject p, Urim r, List<string> log, int firstSlab = 1, int firstRaft = 1, SheetOptions? opt = null, string? only = null)
    {
        if (opt is not null && (opt.Arranged("K-TH") || opt.Arranged("K-S")))
        {
            var both = new List<Sheet>();
            foreach (var k in new[] { "K-TH", "K-S" }.Where(k => only is null || only == k))
                both.AddRange(opt.Arranged(k) ? Slabs(k) : Plain(k));
            return both;
        }
        PileDesign.Normalize(p);
        r = Rules(p, r);
        return SlabPages(p, r, Designs(only, log), log, firstSlab, firstRaft, opt, only);

        List<SlabFloorDesign> Designs(string? k, List<string> l) => k is null ? SlabDesign.Run(p, r, l) : SlabDesign.Run(p, r, l, fl => fl.Slabs.Any(s => s.Kind == SlabKind.Raft) == (k == "K-TH"));
        List<Sheet> Plain(string k) { PileDesign.Normalize(p); var r1 = Rules(p, r); return SlabPages(p, r1, SlabDesign.Run(p, r1, log, fl => fl.Slabs.Any(s => s.Kind == SlabKind.Raft) == (k == "K-TH")), log, firstSlab, firstRaft, opt!.NoFit(), k); }
        // projektimi i soletave bëhet një herë për të gjitha provat e fletës
        List<Sheet> Slabs(string k)
        {
            PileDesign.Normalize(p); r = Rules(p, r); var said = new List<string>(); var fds = Designs(k, said);
            return Fitted(p, r, k, opt!, log, (o, l) => { l.AddRange(said); return SlabPages(p, r, fds, l, firstSlab, firstRaft, o, k); });
        }
    }

    static List<Sheet> SlabPages(VkProject p, Urim r, List<SlabFloorDesign> designs, List<string> log, int firstSlab, int firstRaft, SheetOptions? opt, string? only)
    {
        int ns = firstSlab, nt = firstRaft;
        var sheets = SlabSheet.All(p, r, raft => raft ? $"K-TH-{nt++:00}" : $"K-S-{ns++:00}", log, designs, opt);
        if (only == "K-S") return Told();
        // gropat e ashensorit: pas fletëve të radierit, me referencën te to për shufrat e pllakës
        var pits = PitDesign.Run(p, r, log, designs);
        if (pits.Count > 0)
        {
            var th = sheets.Where(s => s.Code.StartsWith("K-TH")).Select(s => s.Code).ToList();
            sheets.AddRange(PitSheet.All(p, r, pits, () => $"K-TH-{nt++:00}", RaftRef(th), log, opt));
        }
        // pilotat dhe kokat mbi pilota: pas radierit dhe gropave
        var (piles, caps) = PileDesign.Run(p, r, log);
        if (piles.Count > 0) sheets.AddRange(PileSheet.All(p, r, piles, caps, () => $"K-TH-{nt++:00}", log, opt));
        // themelet e veçuara dhe shiritat (trarët lidhës janë te fletët K-B)
        var (pads, strips) = Footings.Run(p, r, log);
        if (pads.Count + strips.Count > 0) sheets.AddRange(FootingSheet.All(p, r, pads, strips, () => $"K-TH-{nt++:00}", log, opt));
        return Told();

        List<Sheet> Told()
        {
            if (sheets.Count > 0)
                log.Add($"Armimi i soletave: {sheets.Count} fletë ({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}), " +
                        $"{designs.Sum(d => d.Weight):0} kg hekur.");
            return sheets;
        }
    }

    /// <summary>Referenca te fletët e radierit në fletën e gropës: "K-TH-01÷02".</summary>
    public static string RaftRef(IReadOnlyList<string> codes) =>
        codes.Count == 0 ? "fletët e radierit" : codes.Count == 1 ? codes[0] : $"{codes[0]}÷{codes[^1][^2..]}";

    /// <summary>
    /// Armimi i shkallëve (K-SH): krahët dhe pushimet nga Revit, projektimi EC2 (gjunjët me kryqëzim), prerjet 1:25 me hekurat
    /// e shpalosur, plani 1:50, prerja tërthore dhe tabelat; shkallët e njëjta në disa kate një fletë (×n).
    /// </summary>
    public static List<Sheet> StairSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, bool heights = true, SheetOptions? opt = null, string? only = null)
    {
        // fletët e bashkuara mbajnë disa shkallë: ndërtohen të gjitha, pastaj merren ato të shkallës
        if (opt?.Arranged("K-SH") == true)
            return Fitted(p, r, "K-SH", opt, log, (o, l) => StairSheets(p, r, l, only is null ? firstNo : 1, heights, o)).Where(s => only is null || s.OwnedBy(new[] { only })).ToList();
        r = Rules(p, r);
        var cases = StairDesign.Run(p, r, log); var curves = StairCurve.Run(p, r, log); var forms = StairOther.Run(p, r, log);
        var towers = heights ? StairTowers.Of(p) : new List<StairTower>();
        if (only is not null) { cases = cases.Where(c => c.Mark == only).ToList(); curves = curves.Where(c => c.Mark == only).ToList(); forms = forms.Where(c => c.Mark == only).ToList(); towers = towers.Where(t => t.Mark == only).ToList(); }
        if (cases.Count == 0 && curves.Count == 0 && forms.Count == 0 && towers.Count == 0) return new List<Sheet>();
        int n = firstNo;
        var sheets = new List<Sheet>();
        // për çdo shkallë: fleta e prerjeve në lartësi, pastaj fletët e armimit të saj
        var done = new HashSet<StairCaseDesign>(); var turned = new HashSet<CurveDesign>(); var formed = new HashSet<FormDesign>();
        foreach (var tw in towers)
        {
            var mine = cases.Where(c => c.Mark == tw.Mark && !done.Contains(c) && c.Ids.Any(tw.Ids.Contains)).ToList();
            var bent = curves.Where(c => c.Mark == tw.Mark && !turned.Contains(c) && c.Ids.Any(tw.Ids.Contains)).ToList();
            var own = forms.Where(c => c.Mark == tw.Mark && !formed.Contains(c) && c.Ids.Any(tw.Ids.Contains)).ToList();
            string code = $"K-SH-{n++:00}";
            var arm = mine.Count > 0 ? StairSheet.All(p, r, mine, () => $"K-SH-{n++:00}", log, opt) : new List<Sheet>();
            if (bent.Count > 0) arm.AddRange(StairCurveSheet.All(p, r, bent, () => $"K-SH-{n++:00}", log, opt));
            if (own.Count > 0) arm.AddRange(StairOtherSheet.All(p, r, own, () => $"K-SH-{n++:00}", log, opt));
            done.UnionWith(mine); turned.UnionWith(bent); formed.UnionWith(own);
            Sheet? sec = null;
            Guard.Try(log, $"prerjet e shkallës {tw.Mark}", () => sec = StairHeight.Sheet(p, r, tw, mine, arm.Select(x => x.Code).ToList(), log, opt));
            if (sec is not null)
            {
                sec.Code = code;
                foreach (var w in sec.Warnings) log.Add($"{code}: {w}");
                sheets.Add(sec);
            }
            else
            {
                // pa fletë prerjesh: numrat e armimit zhvendosen një vend
                n--; foreach (var a in arm) a.Code = $"K-SH-{int.Parse(a.Code[5..]) - 1:00}";
            }
            sheets.AddRange(arm);
        }
        var rest = cases.Where(c => !done.Contains(c)).ToList();
        if (rest.Count > 0) sheets.AddRange(StairSheet.All(p, r, rest, () => $"K-SH-{n++:00}", log, opt));
        if (curves.Where(c => !turned.Contains(c)).ToList() is { Count: > 0 } left) sheets.AddRange(StairCurveSheet.All(p, r, left, () => $"K-SH-{n++:00}", log, opt));
        if (forms.Where(c => !formed.Contains(c)).ToList() is { Count: > 0 } last) sheets.AddRange(StairOtherSheet.All(p, r, last, () => $"K-SH-{n++:00}", log, opt));
        log.Add($"Shkallët: {sheets.Count} fletë ({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}).");
        return sheets;
    }

    /// <summary>
    /// Armimi i rampave (K-RA): skema tërthore/gjatësore/mbi tokë, gjunjët te radieri/soleta, skaji i lirë, prerja gjatësore 1:50
    /// me hekurat e shpalosur, plani 1:100, prerja tërthore dhe detajet 1:20, tabelat.
    /// </summary>
    public static List<Sheet> RampSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null)
    {
        if (opt?.Arranged("K-RA") == true) return Fitted(p, r, "K-RA", opt, log, (o, l) => RampSheets(p, r, l, firstNo, o));
        r = Rules(p, r);
        var cases = RampDesign.Run(p, r, log);
        if (cases.Count == 0) return new List<Sheet>();
        int n = firstNo;
        var sheets = RampSheet.All(p, r, cases, () => $"K-RA-{n++:00}", log, opt);
        log.Add($"Rampat: {sheets.Count} fletë ({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}).");
        return sheets;
    }

    /// <summary>
    /// Armimi i pishinave (K-PI, EN 1992-3): fundi + muret si vaskë e papërshkueshme, rastet bosh/plot, minimumi kundër ngurtësimit,
    /// plasaritja wk ≤ wk1, fitilat L te nyja mur–fund, qoshet me U dhe diagonale; prerjet 1:25, plani 1:50, detajet 1:20/1:10.
    /// </summary>
    public static List<Sheet> PoolSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null)
    {
        if (opt?.Arranged("K-PI") == true) return Fitted(p, r, "K-PI", opt, log, (o, l) => PoolSheets(p, r, l, firstNo, o));
        r = Rules(p, r);
        var cases = PoolDesign.Run(p, r, log);
        if (cases.Count == 0) return new List<Sheet>();
        int n = firstNo;
        var sheets = PoolSheet.All(p, r, cases, () => $"K-PI-{n++:00}", log, opt);
        log.Add($"Pishinat: {sheets.Count} fletë ({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}).");
        return sheets;
    }

    /// <summary>Detajet e soletave me traveta K-ST: një fletë për çdo plan (ose plan TIP) me panele me traveta.</summary>
    public static List<Sheet> JoistSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null)
    {
        r = Rules(p, r);
        var floors = JoistDesign.Run(p, r, log);
        if (floors.Count == 0) return new List<Sheet>();
        return opt?.Arranged("K-ST") == true ? Fitted(p, r, "K-ST", opt, log, (o, l) => JoistPages(p, r, floors, l, firstNo, o)) : JoistPages(p, r, floors, log, firstNo, opt);
    }

    static List<Sheet> JoistPages(VkProject p, Urim r, List<JoistFloor> all, List<string> log, int firstNo, SheetOptions? opt)
    {
        int n = firstNo; var floors = opt?.Only is { } few ? all.Where(f => few.Contains(JoistSheet.Owner(f))).ToList() : all;
        var sheets = JoistSheet.All(p, r, floors, () => $"K-ST-{n++:00}", log, opt);
        log.Add($"Travetat: {sheets.Count} fletë ({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}).");
        return sheets;
    }

    /// <summary>Kontrolli i armimit për çdo element (kalon / nuk kalon / pa armim, sa mungon).</summary>
    public static List<ElementCheck> Check(VkProject p, Urim r, List<string> log)
    {
        PileDesign.Normalize(p);
        var res = Checker.Run(p, r);
        log.Add($"Kontrolli: {res.Count(x => x.Status == Status.Ok)} kalojnë, {res.Count(x => x.Status == Status.Fail)} nuk kalojnë, " +
                $"{res.Count(x => x.Status == Status.NoRebar)} pa armim (nga {res.Count}).");
        if (Checker.NoForces(p, res) is { Length: > 0 } nf) log.Add(nf);
        return res;
    }

    /// <summary>Plani i prerjes nga shufrat 12 m për të gjitha elementet e armuara (dhe hekurat e vizatuar me dorë).</summary>
    public static List<CutPlan> CutPlans(VkProject p, Urim r, List<string> log) => CutPlans(p, r, log, out _);

    /// <param name="parts">Hekuri i çdo elementi, për tabelën e sasive.</param>
    public static List<CutPlan> CutPlans(VkProject p, Urim r, List<string> log, out List<QuantityPart> parts)
    {
        r = Rules(p, r);
        parts = Quantities.All(p, r, log);
        var plans = Cutting.Optimize(Quantities.Pieces(parts), r.StockLength);
        double kg = plans.Sum(x => x.BoughtKg), w = plans.Sum(x => x.ScrapM(1000) * Urim.KgPerM(x.Dia));
        log.Add($"Prerja: {plans.Sum(x => x.Bars)} shufra 12 m, {kg / 1000:0.0} t, firo e vërtetë {w:0} kg ({(kg > 0 ? 100 * w / kg : 0):0.0}%).");
        return plans;
    }

    /// <summary>Fletët K-PR: hekuri i projektit (kg për çdo Ø dhe grup) dhe plani i prerjes nga shufrat 12 m.</summary>
    public static List<Sheet> CuttingSheets(VkProject p, Urim r, List<string> log, out List<CutPlan> plans, int firstNo = 1, SheetOptions? opt = null)
    {
        var cut = plans = CutPlans(p, r, log, out var parts);
        if (plans.Count == 0) return new();
        List<Sheet> Make(string? fit = null) { int n = firstNo; return CuttingSheet.All(cut, parts, r.For(p.Info), () => $"K-PR-{n++:00}", fit: fit); }
        // rreshtat e skemave ndahen vetë në çdo format
        if (opt?.FitFor("K-PR") is { } to) return Fitted(p, r, "K-PR", opt, log, (_, _) => Make(), (_, _) => Make(to));
        var sheets = Make();
        foreach (var s in sheets) foreach (var w in s.Warnings) log.Add($"{s.Code}: {w}");
        return sheets;
    }

    /// <summary>Fletët K-K për çdo grup kolonash identike.</summary>
    public static List<Sheet> ColumnSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null, ICollection<string>? only = null)
    {
        if (opt?.Arranged("K-K") == true) return Fitted(p, r, "K-K", opt, log, (o, l) => ColumnSheets(p, r, l, firstNo, o, only));
        PileDesign.Normalize(p);
        r = Rules(p, r);
        var stacks = Columns.Stacks(p, r);
        var groups = Columns.Group(stacks);
        foreach (var g in groups.Where(g => g.Rep.Storeys.All(st => st.Long.Count == 0))) log.Add($"Kolona {g.Mark}: pa armim gjatësor – u kalua.");
        var sheets = ColumnSheet.All(p, groups.Where(g => g.Rep.Storeys.Any(st => st.Long.Count > 0) && (only is null || only.Contains(g.Mark))).ToList(), stacks, r, firstNo, opt);
        foreach (var sh in sheets)
        {
            opt?.Apply(sh, p, r);
            foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
        }
        log.Add($"Fletët e kolonave: {sheets.Count} ({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}).");
        return sheets;
    }
}
