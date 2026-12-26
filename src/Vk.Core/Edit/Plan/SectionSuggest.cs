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
/// "Zmadho sipas analizës": rrit seksionin me hap 5 cm derisa elementi kalon të njëjtat kontrolle si projekti, me forcat e fundit të
/// MIDAS-it. Llogaritet vetëm pjesa e modelit rreth elementit (kolona me trarët e saj, linja e trarit me mbështetjet), jo gjithë godina.
/// Pas zmadhimit ndryshon ngurtësia: forcat duhen marrë përsëri nga MIDAS-i.
/// </summary>
public static class SectionSuggest
{
    const double Step = 50;

    /// <summary>Seksioni i tanishëm (i pari) dhe provat, deri te i pari që kalon dhe një më i madh se ai.</summary>
    public static List<SectionOption> For(VkProject live, Urim r, ManualFile manual, Element e, IReadOnlyList<string> ids)
    {
        if (e.Cat is not (Cat.Column or Cat.Beam or Cat.Wall) || e.Cat == Cat.Column && e.Profile is { } pr && pr.Kind != ShapeKind.Circle) return new();
        var part = Part(live, e, ids);
        var res = new List<SectionOption> { Eval(part, r, manual, e, ids, 0, 0) };
        int after = 0;
        foreach (var batch in Sizes(e).Chunk(4))
        {
            var o = new SectionOption[batch.Length];
            Parallel.For(0, batch.Length, i => o[i] = Eval(part, r, manual, e, ids, batch[i].B, batch[i].H));
            foreach (var x in o) { res.Add(x); if (x.Ok && ++after == 2) return res; }
        }
        return res;
    }

    /// <summary>Një seksion i vetëm, i zgjedhur nga përdoruesi; 0 × 0 = i tanishmi.</summary>
    public static SectionOption Try(VkProject live, Urim r, ManualFile manual, Element e, IReadOnlyList<string> ids, double b, double h) => Eval(Part(live, e, ids), r, manual, e, ids, b, h);

    /// <summary>Përmasat që provohen, nga sipërfaqja më e vogël: kolona katrore mbetet katrore, trau rritet së pari në lartësi.</summary>
    public static List<(double B, double H)> Sizes(Element e)
    {
        double Up(double v, int k) => Math.Floor(v / Step + 1e-6) * Step + k * Step;
        var q = new List<(double B, double H)>();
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

    static SectionOption Eval(VkProject part, Urim r, ManualFile manual, Element e, IReadOnlyList<string> ids, double b, double h)
    {
        var p = Copy(part);
        if (b > 0) PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Section, Ids = ids.ToList(), B = b, H = h });
        var log = new List<string>();
        try
        {
            // hekuri dhe seksioni me dorë i përkasin seksionit të vjetër: prova bëhet me armimin e programit
            Pipeline.Detail(p, r, log, b > 0 ? new ManualFile() : manual);
            var ck = Pipeline.Check(p, r, log).Where(c => c.Cat == e.Cat && c.Ids.Any(ids.Contains)).ToList();
            var bad = ck.FirstOrDefault(c => c.Status == Status.Fail);
            var here = ck.FirstOrDefault(c => c.Ids.Contains(e.Id)) ?? ck.FirstOrDefault();
            var st = ck.Count == 0 ? Status.NoRebar : bad is not null ? Status.Fail : ck.Any(c => c.Status == Status.NoRebar) ? Status.NoRebar : Status.Ok;
            var l = bad?.Lines.FirstOrDefault(x => !x.Ok);
            var top = ck.OrderByDescending(c => c.Shown.U).FirstOrDefault(); var an = p.Elements.Where(x => ids.Contains(x.Id)).Select(x => x.Req?.Analysis).Where(x => x is not null).OrderByDescending(x => x!.Nu).FirstOrDefault();
            return new SectionOption(b > 0 ? b : e.B, h > 0 ? h : e.H, st, here?.Provided ?? "", l is null ? "" : $"{l.Name}: {l.Value} ({l.Limit})") { Use = top?.Shown.U ?? 0, UseBy = top?.Shown.By ?? "", Nu = an?.Nu ?? 0, NuMax = an?.NuMax ?? 0 };
        }
        catch (Exception ex) { return new SectionOption(b, h, Status.NoRebar, "", ex.Message); }
    }

    /// <summary>Elementet që ndikojnë te kontrolli: grupi, trarët mbi të, mbështetjet e tyre dhe trarët e së njëjtës linjë.</summary>
    static VkProject Part(VkProject p, Element e, IReadOnlyList<string> ids)
    {
        var set = p.Elements.Where(x => ids.Contains(x.Id) || x.Id == e.Id).ToHashSet();
        if (e.Cat == Cat.Column) foreach (var s in PlanLevel.Stack(p, e)) set.Add(s);
        if (e.Cat == Cat.Wall) foreach (var s in PlanLevel.Stack(p, e)) set.Add(s);
        bool On(Element sup, P3 q) => q.Z >= sup.P1.Z - 300 && q.Z <= PlanLevel.Top(sup) + 300 && (Geo.Inside(PlanEl.Outline(sup), q.XY) || Geo.DistToPoly(PlanEl.Outline(sup), q.XY) < 100);
        var beams = p.Of(Cat.Beam).ToList();
        if (e.Cat is Cat.Column or Cat.Wall) foreach (var b in beams) if (set.Where(s => s.Cat == e.Cat).ToList().Any(s => On(s, b.P1) || On(s, b.P2))) set.Add(b);
        // linja: trarët në të njëjtin drejtim që takohen me skajet
        bool grew = true;
        while (grew)
        {
            grew = false;
            foreach (var b in beams.Where(b => !set.Contains(b)))
                foreach (var o in set.Where(x => x.Cat == Cat.Beam).ToList())
                    if (Math.Abs(b.P1.Z - o.P1.Z) < 650 && Math.Abs((b.P2 - b.P1).XY.Unit.Cross((o.P2 - o.P1).XY.Unit)) < 0.05
                        && new[] { b.P1, b.P2 }.Any(q => (q - o.P1).XY.Len < 800 || (q - o.P2).XY.Len < 800)) { set.Add(b); grew = true; break; }
        }
        foreach (var sup in p.Elements.Where(x => x.Cat is Cat.Column or Cat.Wall && !set.Contains(x)))
            if (set.Where(x => x.Cat == Cat.Beam).ToList().Any(b => On(sup, b.P1) || On(sup, b.P2))) set.Add(sup);
        var c = new VkProject { Source = p.Source, Info = p.Info, Levels = p.Levels, Grids = p.Grids, Manual = p.Manual, Towers = p.Towers, Loads = p.Loads, Midas = p.Midas, WallGroups = p.WallGroups, PanelsFilled = p.PanelsFilled, Results = p.Results };
        c.Elements.AddRange(p.Elements.Where(set.Contains));
        return c;
    }

    static VkProject Copy(VkProject p)
    {
        var c = PlanEdit.GeoClone(p);
        // analiza e shkruan rezultatin te kërkesat: çdo provë ka të vetat
        for (int i = 0; i < c.Elements.Count; i++) { c.Elements[i].Req = p.Elements[i].Req?.Clone(false); c.Elements[i].MidasReq = p.Elements[i].MidasReq?.Clone(false); }
        return c;
    }
}
