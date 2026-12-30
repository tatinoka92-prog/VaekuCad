using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Një seksion i provuar: përmasat, a kalon, hekuri që del dhe kontrolli i parë që nuk kalon.</summary>
public sealed record SectionOption(double B, double H, Status Status, string Provided, string Why)
{
    public bool Ok => Status == Status.Ok;
    /// <summary>Shfrytëzimi më i madh me këtë seksion dhe çfarë e jep; 0 kur nuk ka forca nga analiza.</summary>
    public double Use { get; init; }
    public string UseBy { get; init; } = "";
    /// <summary>Kolona: νd dhe kufiri i saj.</summary>
    public double Nu { get; init; }
    public double NuMax { get; init; }
}

/// <summary>
/// Një element që nuk kalon te lista e projektit: kontrolli i tij, ç'pjesë do të zmadhoheshin (kolona nga themeli deri te kati që nuk kalon),
/// seksioni i parë që kalon dhe, për trarët e sheshtë, më i ngushti që kalon me të njëjtën lartësi. Null = asnjë nga të provuarit.
/// </summary>
public sealed record SectionAdvice(ElementCheck Check, Element Of, IReadOnlyList<string> Ids, SectionOption? Pass, SectionOption? Flat)
{
    /// <summary>Seksioni i tanishëm te e njëjta provë: duhet të dalë "nuk kalon", si te kontrolli i projektit.</summary>
    public required SectionOption Now { get; init; }
    /// <summary>Të gjitha pjesët e tij që nuk kalojnë (hapësirat e një trau që kalon mbi disa kolona, katet e një kolone); i pari është <see cref="Check"/>.</summary>
    public required IReadOnlyList<ElementCheck> Fails { get; init; }
}

/// <summary>
/// "Zmadho sipas analizës": rrit seksionin me hap 5 cm derisa elementi kalon të njëjtat kontrolle si projekti, me forcat e fundit të
/// MIDAS-it. Llogaritet vetëm pjesa e modelit rreth elementit (kolona me trarët e saj, linja e trarit me mbështetjet), jo gjithë godina.
/// Soleta, radieri dhe shkalla rriten në trashësi: krahët e një shkalle dhe sheshpushimet e saj marrin të njëjtën trashësi.
/// Pas zmadhimit ndryshon ngurtësia: forcat duhen marrë përsëri nga MIDAS-i.
/// </summary>
public static class SectionSuggest
{
    const double Step = 50;

    /// <summary>Seksioni i tanishëm (i pari) dhe provat, deri te i pari që kalon dhe një më i madh se ai.</summary>
    public static List<SectionOption> For(VkProject live, Urim r, ManualFile manual, Element e, IReadOnlyList<string> ids) => For(live, r, manual, e, ids, null);

    static List<SectionOption> For(VkProject live, Urim r, ManualFile manual, Element e, IReadOnlyList<string> ids, List<BeamLine>? lines, Walls.Result? walls = null)
    {
        if (Plate(e))
        {
            var t = new List<SectionOption> { Eval(live, r, e, ids, 0) }; int need = 2;
            foreach (var batch in Sizes(e).Chunk(4))
            {
                var o = new SectionOption[batch.Length]; Parallel.For(0, batch.Length, i => o[i] = Eval(live, r, e, ids, batch[i].B));
                foreach (var x in o) { t.Add(x); if (x.Ok && --need == 0) return t; }
            }
            return t;
        }
        if (e.Cat is not (Cat.Column or Cat.Beam or Cat.Wall) || e.Cat == Cat.Column && e.Profile is { } pr && pr.Kind != ShapeKind.Circle) return new();
        var part = Part(live, r, e, ids, lines ?? Beams.Lines(live), walls);
        var res = new List<SectionOption> { Eval(part, r, manual, e, ids, 0, 0) };
        if (!Run(Sizes(e), 2)) Run(Larger(e), 1);
        Run(Widths(e), 1);
        return res;

        // true kur u gjet të paktën një që kalon
        bool Run(List<(double B, double H)> sizes, int enough)
        {
            bool any = false;
            foreach (var batch in sizes.Chunk(4))
            {
                var o = new SectionOption[batch.Length];
                Parallel.For(0, batch.Length, i => o[i] = Eval(part, r, manual, e, ids, batch[i].B, batch[i].H));
                foreach (var x in o) { res.Add(x); any |= x.Ok; if (x.Ok && --enough == 0) return true; }
            }
            return any;
        }
    }

    /// <summary>
    /// Për çdo kolonë, tra dhe mur që nuk kalon: seksioni më i vogël që kalon me forcat e tanishme. Kolona dhe muri zmadhohen nga themeli deri te kati më i lartë
    /// që nuk kalon (nuk ngushtohet poshtë); trau vetëm te hapësira e vet. Për soletat, radierin dhe shkallët: trashësia më e vogël.
    /// </summary>
    public static List<SectionAdvice> Advice(VkProject live, Urim r, ManualFile manual, IEnumerable<ElementCheck> checks)
    {
        var todo = new List<(ElementCheck C, Element E, List<string> Ids)>(); var by = live.Elements.ToDictionary(e => e.Id); var done = new HashSet<string>(); var lines = Beams.Lines(live); Walls.Result? walls = null;
        var bad = checks.Where(c => c.Status == Status.Fail && (c.Cat is Cat.Column or Cat.Beam || c.Cat == Cat.Wall && c.Lines.Any(l => !l.Ok && WallStrength.Lines.Contains(l.Name)) || c.Ids.Any(i => by.TryGetValue(i, out var x) && Plate(x)))).OrderBy(c => c.Cat).ThenByDescending(c => c.Ids.Where(by.ContainsKey).Select(i => PlanLevel.Top(by[i])).DefaultIfEmpty(0).Max()).ToList();
        foreach (var c in bad)
        {
            if (c.Ids.FirstOrDefault(i => by.TryGetValue(i, out var x) && (c.Cat is Cat.Column or Cat.Beam or Cat.Wall || Plate(x))) is not { } id || done.Contains(id)) continue;
            var e = by[id]; var ids = c.Cat == Cat.Column ? PlanLevel.Stack(live, e).TakeWhile(x => x.Id != id).Select(x => x.Id).Append(id).ToList() : c.Cat == Cat.Wall ? Below(e) : c.Ids.Where(by.ContainsKey).ToList(); done.UnionWith(ids); todo.Add((c, e, ids));
        }
        // çdo element ka pjesën e vet të modelit: provohen njëkohësisht, radha mbetet ajo e listës
        var res = new SectionAdvice?[todo.Count];
        Parallel.For(0, todo.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
        {
            var (c, e, ids) = todo[i]; var all = For(live, r, manual, e, ids, lines, walls); if (all.Count == 0) return; var l = all.Skip(1).Where(o => o.Ok).ToList();
            var own = Own(live, ids); res[i] = new SectionAdvice(c, e, ids, l.FirstOrDefault(o => !Wider(e, o)), l.FirstOrDefault(o => Wider(e, o))) { Now = all[0], Fails = bad.Where(x => x.Cat == c.Cat && x.Ids.Any(own.Contains)).ToList() };
        });
        return res.OfType<SectionAdvice>().ToList();
        // muri trashet nga themeli deri te kati që nuk kalon
        List<string> Below(Element e)
        {
            walls ??= Walls.Build(live, r, pools: false); var s = walls.Stacks.FirstOrDefault(x => x.Els.Contains(e)); if (s is null) return new() { e.Id }; int k = s.Storeys.FindLastIndex(x => x.Els.Any(q => q == e || bad.Any(b => b.Cat == Cat.Wall && b.Ids.Contains(q.Id))));
            return s.Storeys.Take(k + 1).SelectMany(x => x.Els).Select(x => x.Id).ToList();
        }
        static bool Wider(Element e, SectionOption o) => e.Cat == Cat.Beam && Math.Abs(o.H - e.H) < 1;
    }

    /// <summary>Trau i sheshtë (në trashësinë e soletës me traveta): e njëjta lartësi, më i gjerë me nga 10 cm; kufirin e gjerësisë ndaj kolonës e thotë kontrolli.</summary>
    public static List<(double B, double H)> Widths(Element e) => e.Cat == Cat.Beam && e.B > 1.5 * e.H ? Enumerable.Range(1, 8).Select(i => (Math.Floor(e.B / Step + 1e-6) * Step + i * 100, e.H)).ToList() : new();

    /// <summary>Një seksion i vetëm, i zgjedhur nga përdoruesi; 0 × 0 = i tanishmi.</summary>
    public static SectionOption Try(VkProject live, Urim r, ManualFile manual, Element e, IReadOnlyList<string> ids, double b, double h) => Plate(e) ? Eval(live, r, e, ids, b) : Eval(Part(live, r, e, ids, Beams.Lines(live), null), r, manual, e, ids, b, h);

    /// <summary>Përmasat që provohen, nga sipërfaqja më e vogël: kolona katrore mbetet katrore, trau rritet së pari në lartësi.</summary>
    public static List<(double B, double H)> Sizes(Element e)
    {
        double Up(double v, int k) => Math.Floor(v / Step + 1e-6) * Step + k * Step;
        var q = new List<(double B, double H)>();
        if (Plate(e))
        {
            // travetat rriten me lartësinë e bllokut, radieri me 5 cm, themeli dhe koka e pilotave me 10 cm; soleta dhe shkalla me 1 cm
            double s = PlateStep(e), t0 = e.B > 0 ? e.B : 180; int n = e.Cat == Cat.Foundation ? 10 : s > 10 ? 6 : 16; for (int i = 1; i <= n; i++) q.Add((Math.Floor(t0 / s + 1e-6) * s + i * s, 0));
            // soleta transferuese ose pa trarë: pas 16 cm hapat bëhen më të mëdhenj
            if (e.Cat == Cat.Slab && s < Step) foreach (var d in new[] { 200, 250, 300, 400, 500 }) q.Add((Math.Ceiling((t0 + d) / Step - 1e-6) * Step, 0)); return q;
        }
        if (e.Cat == Cat.Wall) { for (int i = 1; i <= 5; i++) q.Add((Up(e.B, i), 0)); return q; }
        if (e.Cat == Cat.Column)
        {
            if (e.Profile is not null) { for (int i = 1; i <= 8; i++) q.Add((Up(e.B, i), 0)); return q; }
            if (Math.Abs(e.B - e.H) < 1) { for (int i = 1; i <= 8; i++) q.Add((Up(e.B, i), Up(e.H, i))); return q; }
            for (int i = 0; i <= 5; i++) for (int j = 0; j <= 6; j++)
                if (i + j > 0 && Up(e.B, i) >= e.B && Up(e.H, j) >= e.H && Math.Abs(i - j) <= 3) q.Add((i == 0 ? e.B : Up(e.B, i), j == 0 ? e.H : Up(e.H, j)));
        }
        else
        {
            for (int i = 0; i <= 2; i++) for (int j = 0; j <= 6; j++)
                if (i + j > 0 && j >= i) q.Add((i == 0 ? e.B : Up(e.B, i), j == 0 ? e.H : Up(e.H, j)));
        }
        return q.OrderBy(x => x.B * x.H).ThenBy(x => Math.Abs(x.B - x.H)).Take(12).ToList();
    }

    /// <summary>Kur asnjë nga hapat e vegjël nuk kalon: me hap 10 cm, deri +40 cm në gjerësi dhe +60 cm në lartësi, vetëm ato që nuk u provuan.</summary>
    public static List<(double B, double H)> Larger(Element e)
    {
        if (e.Cat == Cat.Wall || e.Profile is not null || Plate(e)) return new();
        double Up(double v, int k) => k == 0 ? v : Math.Floor(v / Step + 1e-6) * Step + k * 100; var had = Sizes(e); double most = had.Max(x => x.B * x.H); var q = new List<(double B, double H)>();
        for (int i = 0; i <= 4; i++) for (int j = 0; j <= 6; j++) { var x = (B: Up(e.B, i), H: Up(e.H, j)); if (i + j > 0 && !had.Contains(x) && (x.B * x.H > most || i > 1) && (e.Cat == Cat.Beam || Math.Abs(i - j) <= 4)) q.Add(x); }
        return q.OrderBy(x => x.B * x.H).Take(24).ToList();
    }

    /// <summary>Soleta, radieri ose shkalla që armon programi: seksioni i saj është trashësia.</summary>
    public static bool Plate(Element e) => e.Cat == Cat.Stair || e.Rebar.Count == 0 && (SlabChecks.Designed(e) || JoistDesign.IsJoistSlab(e) || Foot(e));

    /// <summary>Themeli i veçuar, shiriti ose koka mbi pilota: rritet në lartësi si radieri.</summary>
    public static bool Foot(Element e) => e.Cat == Cat.Foundation && e.Outline.Count >= 3 && (Footings.IsPad(e) || Footings.IsStrip(e) || PileDesign.IsCap(e));

    /// <summary>Hapi i trashësisë që provohet (mm).</summary>
    public static double PlateStep(Element e) => Foot(e) ? 100 : e.Cat == Cat.Foundation || JoistDesign.IsJoistSlab(e) ? Step : 10;

    /// <summary>
    /// Elementet që marrin të njëjtën trashësi me <paramref name="id"/>: ata të rreshtit të kontrollit (soleta në katet tip, krahët dhe sheshpushimet e
    /// shkallës), se provohen dhe armohen bashkë.
    /// </summary>
    public static List<string> PlateIds(IEnumerable<ElementCheck> checks, string id) => checks.Where(c => c.Ids.Contains(id)).SelectMany(c => c.Ids).Where(i => i.Length > 0).Append(id).Distinct().ToList();

    /// <summary>
    /// Elementet që e dallojnë rreshtin e kontrollit: te shkalla vetëm krahët, sepse sheshpushimi i katit u përket dy shkallëve (asaj poshtë dhe asaj
    /// lart) dhe e tjetra ka propozimin e vet.
    /// </summary>
    static HashSet<string> Own(VkProject p, IReadOnlyList<string> ids) { var f = p.Of(Cat.Stair).Where(x => ids.Contains(x.Id) && StairForms.IsFlight(x)).Select(x => x.Id).ToHashSet(); return f.Count > 0 ? f : ids.ToHashSet(); }

    /// <summary>Trashësia e provuar; kontrolli i njëjtë me atë të projektit, vetëm për këto elemente. 0 = e tanishmja.</summary>
    static SectionOption Eval(VkProject live, Urim r, Element e, IReadOnlyList<string> ids, double t)
    {
        // pllaka provohet te modeli i tërë, pa e armuar përsëri: hekuri i kolonave dhe i mureve mbetet ai i projektit (edhe emrat K1, K2 te mesazhet)
        var p = Copy(live); for (int i = 0; i < p.Elements.Count; i++) if (p.Elements[i].Rebar.Count == 0) p.Elements[i].Rebar.AddRange(live.Elements[i].Rebar);
        try
        {
            if (t > 0) PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Section, Ids = ids.ToList(), B = t });
            var own = Own(live, ids); var ck = Checker.Run(p, r, e.Cat, own).Where(c => c.Ids.Any(own.Contains)).ToList(); var bad = ck.FirstOrDefault(c => c.Status == Status.Fail);
            var st = ck.Count == 0 ? Status.NoRebar : bad is not null ? Status.Fail : ck.Any(c => c.Status == Status.NoRebar) ? Status.NoRebar : Status.Ok; var l = bad?.Lines.FirstOrDefault(x => !x.Ok);
            return new SectionOption(t > 0 ? t : e.B, 0, st, (bad ?? ck.FirstOrDefault(c => c.Ids.Contains(e.Id)) ?? ck.FirstOrDefault())?.Provided ?? "", l is null ? "" : $"{l.Name}: {l.Value} ({l.Limit})");
        }
        catch (Exception ex) { return new SectionOption(t, 0, Status.NoRebar, "", ex.Message); }
    }

    static SectionOption Eval(VkProject part, Urim r, ManualFile manual, Element e, IReadOnlyList<string> ids, double b, double h)
    {
        var p = Copy(part);
        if (b > 0) PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Section, Ids = ids.ToList(), B = b, H = h });
        var log = new List<string>();
        try
        {
            // hekuri dhe seksioni me dorë i përkasin seksionit të vjetër: prova bëhet me armimin e programit
            Pipeline.Detail(p, r, log, b > 0 ? new ManualFile() : manual);
            // vetëm lloji i këtij elementi: soletat dhe trarët përreth nuk e ndryshojnë verdiktin e tij
            var ck = (e.Cat == Cat.Beam && BeamDetailer.OnSoil(e) ? Checker.Run(p, r) : Checker.Run(p, r, e.Cat, e.Cat == Cat.Beam ? null : ids.ToHashSet())).Where(c => c.Cat == e.Cat && c.Ids.Any(ids.Contains)).ToList();
            var bad = ck.FirstOrDefault(c => c.Status == Status.Fail);
            var here = ck.FirstOrDefault(c => c.Ids.Contains(e.Id)) ?? ck.FirstOrDefault();
            var st = ck.Count == 0 ? Status.NoRebar : bad is not null ? Status.Fail : ck.Any(c => c.Status == Status.NoRebar) ? Status.NoRebar : Status.Ok;
            var l = bad?.Lines.FirstOrDefault(x => !x.Ok);
            var top = ck.OrderByDescending(c => c.Shown.U).FirstOrDefault(); var an = p.Elements.Where(x => ids.Contains(x.Id)).Select(x => x.Req?.Analysis).Where(x => x is not null).OrderByDescending(x => x!.Nu).FirstOrDefault();
            return new SectionOption(b > 0 ? b : e.B, h > 0 ? h : e.H, st, here?.Provided ?? "", l is null ? "" : $"{l.Name}: {l.Value} ({l.Limit})") { Use = top?.Shown.U ?? 0, UseBy = top?.Shown.By ?? "", Nu = an?.Nu ?? 0, NuMax = an?.NuMax ?? 0 };
        }
        catch (Exception ex) { return new SectionOption(b, h, Status.NoRebar, "", ex.Message); }
    }

    /// <summary>
    /// Elementet që ndikojnë te kontrolli: grupi, linjat e trarëve që mbështeten te ai (ose linja e vet e traut) me të gjitha mbështetjet e tyre
    /// – edhe kolonat në mes, kur trau kalon pa u ndërprerë – trarët që kryqëzojnë, kolonat mbi dhe nën nyjë, soletat.
    /// </summary>
    static VkProject Part(VkProject p, Urim r, Element e, IReadOnlyList<string> ids, List<BeamLine> lines, Walls.Result? walls)
    {
        var set = p.Elements.Where(x => ids.Contains(x.Id) || x.Id == e.Id).ToHashSet();
        if (e.Cat is Cat.Column or Cat.Wall) foreach (var s in PlanLevel.Stack(p, e)) set.Add(s);
        // muri me gjithë kafazin ose muret e lidhura: ngujimi, krahët dhe forcat janë të përbashkëta
        if (e.Cat == Cat.Wall) foreach (var a in (walls ?? Walls.Build(p, r, pools: false)).Assemblies.Where(a => a.Stacks.Any(s => s.Els.Any(set.Contains)))) foreach (var s in a.Stacks) { set.UnionWith(s.Els); set.UnionWith(s.Storeys.SelectMany(x => x.Columns).Select(x => x.El)); foreach (var j in s.Joints) set.UnionWith(j.Other.Els); }
        var own = lines.Where(l => e.Cat == Cat.Beam ? l.Elements.Any(set.Contains) : l.Supports.Any(s => s.El is { } x && set.Contains(x)) || l.Planted.Any(q => set.Contains(q.E))).ToList();
        void Take(BeamLine l) { set.UnionWith(l.Elements); foreach (var s in l.Supports) if (s.El is { } x) set.Add(x); foreach (var q in l.Planted) set.Add(q.E); }
        // trarët lidhës e ndajnë mes tyre rrëshqitjen e themeleve dhe armohen sipas tipit: provohen të gjithë bashkë
        if (e.Cat == Cat.Beam && own.Any(BeamDetailer.OnSoil)) own.AddRange(lines.Where(l => BeamDetailer.OnSoil(l) && !own.Contains(l)).ToList());
        foreach (var l in own) Take(l);
        // trarët ku mbështetet linja dhe ata që mbështeten te ajo: me mbështetjet e tyre, por pa vazhduar më tej
        foreach (var l in lines.Where(l => !own.Contains(l) && l.Elements.Any(set.Contains)).Concat(own.SelectMany(l => l.Carried.Select(c => c.Line))).Distinct().ToList()) Take(l);
        // kolona mbi dhe nën nyjë, dhe ku mbështetet: themeli, pllaka e themelit ose muri i bazamentit (gjatësia e lirë, shufrat që zbresin)
        var cols = p.Of(Cat.Column).ToList();
        foreach (var s in set.Where(x => x.Cat == Cat.Column).ToList())
            foreach (var o in cols) if ((o.P1.XY - s.P2.XY).Len < 300 && Math.Abs(o.P1.Z - s.P2.Z) < 300 || (o.P2.XY - s.P1.XY).Len < 300 && Math.Abs(o.P2.Z - s.P1.Z) < 300) set.Add(o);
        var feet = set.Where(x => x.Cat == Cat.Column).Select(x => (At: x.P1.XY, Z: x.P1.Z)).ToList();
        foreach (var o in p.Elements.Where(x => x.Cat is Cat.Foundation or Cat.Wall && !set.Contains(x)).ToList())
        {
            double top = o.Cat == Cat.Wall ? PlanLevel.Top(o) : o.Outline.Count > 0 ? o.Outline.Max(q => q.Z) : Math.Max(o.P1.Z, o.P2.Z); var near = feet.Where(f => Math.Abs(f.Z - top) < 1500).ToList(); if (near.Count == 0) continue;
            var line = PlanEl.Outline(o); if (line.Count > 2 && near.Any(f => Geo.Inside(line, f.At) || Geo.DistToPoly(line, f.At) < 300)) set.Add(o);
        }
        var c = new VkProject { Source = p.Source, Info = p.Info, Levels = p.Levels, Grids = p.Grids, Manual = p.Manual, Towers = p.Towers, Loads = p.Loads, Midas = p.Midas, WallGroups = p.WallGroups, PanelsFilled = p.PanelsFilled, Results = p.Results };
        // soletat pranë trarëve dhe kolonave: hekuri i tyre brenda beff hyn te kolona e fortë – tra i dobët, trashësia te lartësia e lirë
        var mine = set.Where(x => x.Cat is Cat.Beam or Cat.Column).Select(b => (b.P1, b.P2, Box: Geo.BoundsOf(new[] { b.P1.XY, b.P2.XY }))).ToList();
        foreach (var s in p.Of(Cat.Slab).Where(s => s.Outline.Count > 2))
        {
            double z = s.Outline.Max(q => q.Z); var o = Geo.BoundsOf(s.Outline.Select(q => q.XY));
            if (mine.Any(b => Math.Min(Math.Abs(b.P1.Z - z), Math.Abs(b.P2.Z - z)) < 700 && b.Box.MinX < o.MaxX + 1000 && b.Box.MaxX > o.MinX - 1000 && b.Box.MinY < o.MaxY + 1000 && b.Box.MaxY > o.MinY - 1000)) set.Add(s);
        }
        c.Elements.AddRange(p.Elements.Where(set.Contains)); c.GravityForces = p.GravityForces; c.GravityHeld = true; c.Building = p; c.BuildingLoads = new();
        return c;
    }

    static VkProject Copy(VkProject p)
    {
        var c = PlanEdit.GeoClone(p); c.GravityForces = p.GravityForces; c.GravityHeld = p.GravityHeld; c.Building = p.Building; c.BuildingLoads = p.BuildingLoads;
        for (int i = 0; i < c.Elements.Count; i++) if (p.Elements[i].Cat == Cat.Slab) c.Elements[i].Rebar.AddRange(p.Elements[i].Rebar);
        // analiza e shkruan rezultatin te kërkesat: çdo provë ka të vetat
        for (int i = 0; i < c.Elements.Count; i++) { c.Elements[i].Req = p.Elements[i].Req?.Clone(false); c.Elements[i].MidasReq = p.Elements[i].MidasReq?.Clone(false); }
        return c;
    }
}
