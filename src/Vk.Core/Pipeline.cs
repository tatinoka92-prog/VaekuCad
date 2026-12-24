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
        if (!string.IsNullOrWhiteSpace(revitJson)) { rv = VkJson.Load(revitJson); log.Add($"Revit: {rv.Elements.Count} elemente, {rv.Elements.Sum(e => e.Rebar.Count)} bashkësi shufrash."); }
        if (!string.IsNullOrWhiteSpace(midasRaw)) md = MidasSource.Load(midasRaw, log);
        if (rv is null && md is null) throw new ArgumentException("Jep të paktën një burim: vk_cad.json (Revit) ose dosjen raw të MIDAS-it.");
        if (rv is null) { Align(md!, log); PileDesign.Normalize(md!); return md!; }
        if (md is not null) { MergeRequirements(rv, md, log); rv.Source = "revit+midas"; }
        Align(rv, log);
        // pilotat (kolona "PILOTA…" ose nën nivelin më të ulët) dhe kokat mbi to: themele me rol
        PileDesign.Normalize(rv);
        return rv;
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

    /// <summary>Plotëson armimin që mungon sipas rregullave të Urimit: trarët, kolonat dhe muret.</summary>
    public static void Detail(VkProject p, Urim r, List<string> log, ManualFile? manual = null)
    {
        if (manual is not null) p.Manual = manual;
        manual = p.Manual;
        PileDesign.Normalize(p);
        r = r.For(p.Info);
        // seksionet e kolonave të ndryshuara në plugin: para trarëve (faqet e mbështetjeve) dhe kolonave
        ColumnAnalysis.ApplySections(p, manual, r);
        // trarët para kolonave: kolona e fortë – tra i dobët (EC8 4.4.2.3) llogaritet me hekurin e vërtetë të trarëve
        if (p.Of(Cat.Beam).Any()) BeamDetailer.Run(p, r, log);
        int n = ColumnDetailer.Run(p, r, log, manual);
        if (n > 0) log.Add($"Rregullat e Urimit: u armuan {n} kolona pa armim.");
        if (p.Of(Cat.Wall).Any()) WallDetailer.Run(p, r, log);
    }

    /// <summary>
    /// Fletët K-M të mureve: për çdo kafaz ashensori dhe grup muresh sizmikë prerjet + pamjet; muret e bazamentit
    /// gjithmonë në NJË fletë tip (detaji, pamja tip, qoshja, tabelat për të gjitha muret).
    /// </summary>
    public static List<Sheet> WallSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null)
    {
        PileDesign.Normalize(p);
        r = r.For(p.Info);
        var res = Walls.Build(p, r, pools: false);
        var sheets = new List<Sheet>();
        int no = firstNo;
        string Next() => $"K-M-{no++:00}";
        foreach (var a in res.Assemblies.Where(a => a.Kind != WallKind.Basement)
                                        .OrderBy(a => a.Kind == WallKind.Core ? 0 : 1).ThenBy(a => a.Mark, NaturalComparer.Instance))
        {
            if (a.Stacks.All(s => s.Storeys.All(st => st.Bars.Count == 0))) { log.Add($"Muri {a.Mark}: pa armim – u kalua."); continue; }
            foreach (var sh in WallSheet.Assembly(p, res, a, r, Next, opt))
            {
                sh.Owners.Add(a.Mark);
                sh.Owners.AddRange(a.Stacks.Select(s => s.Mark));
                opt?.Apply(sh);
                sheets.Add(sh);
                foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
            }
        }
        if (WallSheet.Basement(p, res, r, Next(), opt) is { } bs)
        {
            bs.Owners.Add(Edit.Components.Basement);
            opt?.Apply(bs);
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
    public static List<Sheet> BeamSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null)
    {
        PileDesign.Normalize(p);
        int no = firstNo;
        var sheets = BeamSheet.All(p, r, () => $"K-B-{no++:00}", log, opt);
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
        r = r.For(p.Info);
        int no = firstNo;
        var sheets = PlanSheet.All(p, r, () => $"K-SP-{no++:00}", log, opt?.Plan);
        if (sheets.Count > 0)
            log.Add($"Planet e strukturave: {sheets.Count} ({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}).");
        return sheets;
    }

    /// <summary>
    /// Armimi i soletave (K-S) dhe i radierit (K-TH) mbi bazën e planeve K-SP: rrjetat poshtë/sipër në X dhe Y, shtesat
    /// mbi trarë, shufrat rreth hapjeve; tabela e hekurit sipër legjendës.
    /// </summary>
    public static List<Sheet> SlabSheets(VkProject p, Urim r, List<string> log, int firstSlab = 1, int firstRaft = 1, SheetOptions? opt = null)
    {
        PileDesign.Normalize(p);
        r = r.For(p.Info);
        int ns = firstSlab, nt = firstRaft;
        var designs = SlabDesign.Run(p, r, log);
        var sheets = SlabSheet.All(p, r, raft => raft ? $"K-TH-{nt++:00}" : $"K-S-{ns++:00}", log, designs, opt);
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
        if (sheets.Count > 0)
            log.Add($"Armimi i soletave: {sheets.Count} fletë ({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}), " +
                    $"{designs.Sum(d => d.Weight):0} kg hekur.");
        return sheets;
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
        r = r.For(p.Info);
        var cases = StairDesign.Run(p, r, log);
        var towers = heights ? StairTowers.Of(p) : new List<StairTower>();
        if (only is not null) { cases = cases.Where(c => c.Mark == only).ToList(); towers = towers.Where(t => t.Mark == only).ToList(); }
        if (cases.Count == 0 && towers.Count == 0) return new List<Sheet>();
        int n = firstNo;
        var sheets = new List<Sheet>();
        // për çdo shkallë: fleta e prerjeve në lartësi, pastaj fletët e armimit të saj
        var done = new HashSet<StairCaseDesign>();
        foreach (var tw in towers)
        {
            var mine = cases.Where(c => c.Mark == tw.Mark).ToList();
            string code = $"K-SH-{n++:00}";
            var arm = mine.Count > 0 ? StairSheet.All(p, r, mine, () => $"K-SH-{n++:00}", log, opt) : new List<Sheet>();
            done.UnionWith(mine);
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
        log.Add($"Shkallët: {sheets.Count} fletë ({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}).");
        return sheets;
    }

    /// <summary>
    /// Armimi i rampave (K-RA): skema tërthore/gjatësore/mbi tokë, gjunjët te radieri/soleta, skaji i lirë, prerja gjatësore 1:50
    /// me hekurat e shpalosur, plani 1:100, prerja tërthore dhe detajet 1:20, tabelat.
    /// </summary>
    public static List<Sheet> RampSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null)
    {
        r = r.For(p.Info);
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
        r = r.For(p.Info);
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
        r = r.For(p.Info);
        var floors = JoistDesign.Run(p, r, log);
        if (floors.Count == 0) return new List<Sheet>();
        int n = firstNo;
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
        return res;
    }

    /// <summary>Plani i prerjes nga shufrat 12 m për të gjitha elementet e armuara.</summary>
    public static List<CutPlan> CutPlans(VkProject p, Urim r, List<string> log)
    {
        PileDesign.Normalize(p);
        r = r.For(p.Info);
        var groups = Columns.Group(Columns.Stacks(p, r));
        // edhe hekurat e vizatuar me dorë (VKHEKURVIZ)
        var plans = Cutting.Optimize(Cutting.PiecesOf(groups).Concat(Edit.DrawnBars.Pieces(p.Manual.Drawn, r)), r.StockLength);
        double kg = plans.Sum(x => x.BoughtKg), w = plans.Sum(x => x.ScrapM(1000) * Urim.KgPerM(x.Dia));
        log.Add($"Prerja: {plans.Sum(x => x.Bars)} shufra 12 m, firo e vërtetë {w:0} kg ({(kg > 0 ? 100 * w / kg : 0):0.0}%).");
        return plans;
    }

    /// <summary>Fleta e planit të prerjes (tabela në majtas-lart, formati më i vogël vertikal që e nxë).</summary>
    public static Sheet CuttingSheet(List<CutPlan> plans, string code = "K-PR-01")
    {
        var t = Blocks.CuttingTable(plans);
        var e = t.Extents;
        foreach (var f in Formats.VER)
        {
            var a = f.Area;
            if (e.W > a.W || e.H > a.H) continue;
            var c = new Drawing.Drawing(); c.Add(t, new P2(a.MinX - e.MinX, a.MaxY - e.MaxY));
            return new Sheet { Code = code, Format = f, Content = c, Title = "PLANI I PRERJES SË HEKURIT", Scales = "—" };
        }
        var big = Formats.A0V; var cc = new Drawing.Drawing(); cc.Add(t, new P2(big.Area.MinX - e.MinX, big.Area.MaxY - e.MaxY));
        var sh = new Sheet { Code = code, Format = big, Content = cc, Title = "PLANI I PRERJES SË HEKURIT", Scales = "—" };
        sh.Warnings.Add("Plani i prerjes nuk nxë në A0 vertikal.");
        return sh;
    }

    /// <summary>Fletët K-K për çdo grup kolonash identike.</summary>
    public static List<Sheet> ColumnSheets(VkProject p, Urim r, List<string> log, int firstNo = 1, SheetOptions? opt = null)
    {
        PileDesign.Normalize(p);
        r = r.For(p.Info);
        var stacks = Columns.Stacks(p, r);
        var groups = Columns.Group(stacks);
        var sheets = new List<Sheet>();
        int no = firstNo;
        foreach (var g in groups)
        {
            if (g.Rep.Storeys.All(st => st.Long.Count == 0)) { log.Add($"Kolona {g.Mark}: pa armim gjatësor – u kalua."); continue; }
            var sh = ColumnSheet.Make(p, g, stacks, r, $"K-K-{no++:00}", opt);
            opt?.Apply(sh);
            sheets.Add(sh);
            foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
        }
        log.Add($"Fletët e kolonave: {sheets.Count} ({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}).");
        return sheets;
    }
}
