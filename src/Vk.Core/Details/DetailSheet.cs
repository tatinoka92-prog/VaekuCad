using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Details;

/// <summary>Një fletë gati me detaje: titulli dhe cilat detaje i duhen këtij projekti.</summary>
public sealed record DetailSet(string Id, string Name, string Title, string About, Func<VkProject, SheetOptions, IEnumerable<string>> Pick);

/// <summary>
/// Fletët K-D me detaje konstruktive, dhe detajet e vendosura në çdo fletë tjetër: titulli me numrin në rreth, shkalla, vendi dhe
/// formati. Numrat ndjekin radhën e leximit, prandaj janë të saktë edhe pasi detajet lëvizen.
/// </summary>
public static class DetailSheet
{
    public const string Kind = "K-D";
    const double Gap = 13;

    // ---------------------------------------------------------------------------------------------------------------- figurat

    /// <summary>Nga cili element i merr përmasat detaji: ai që zgjodhi përdoruesi, përndryshe ai i fletës ose më i shpeshti.</summary>
    public static Dictionary<string, string> From(PlacedDetail d, DetailEntry e, DetailSources src, IEnumerable<string>? near)
    {
        var res = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var k in e.Needs)
        {
            if (d.From is { } f && f.TryGetValue(k, out var m)) { if (m.Length > 0 && src.Items(k).Any(i => i.Mark.Equals(m, StringComparison.OrdinalIgnoreCase))) res[k] = m; if (m.Length == 0 || res.ContainsKey(k)) continue; }
            if (src.Default(k, e, near) is { } own) res[k] = own;
        }
        return res;
    }
    /// <summary>Vlerat e detajit: të programit, mbi to ato të projektit, mbi to ato të shkruara me dorë.</summary>
    public static DetailValues Values(PlacedDetail d, DetailEntry e, DetailSources src, Urim r, IEnumerable<string>? near = null) =>
        new(e, r, From(d, e, src, near).Select(x => src.Values(x.Key, x.Value)).Append(d.Values).ToArray());

    /// <summary>Detaji i vizatuar; null kur kodi nuk njihet më.</summary>
    public static DetailFigure? Figure(PlacedDetail d, SheetOptions opt, DetailSources src, Urim r, IEnumerable<string>? near = null, int? scale = null)
    {
        if (opt.EntryOf(d.Detail) is not { } e) return null; int sc = scale ?? (e.Own || (d.Scale ?? d.Kept) is not { } s || !e.Scales.Contains(s) ? e.Scale : s);
        var body = e.Build(Values(d, e, src, r, near), sc, !d.NoDims, !d.NoLabels); string text = e.Own ? opt.Own.GetValueOrDefault(e.Id)?.Scale ?? "" : e.Id is "D-02" or "D-03" ? "" : $"1:{sc}";
        return new(d, e, body, string.IsNullOrWhiteSpace(d.Title) ? e.Name : d.Title.Trim(), text);
    }

    /// <summary>Kutitë sipas radhës së leximit: rreshtat nga lart (maja me ndryshim deri 15 mm është i njëjti rresht), pastaj nga e majta.</summary>
    public static List<T> Reading<T>(IEnumerable<T> l, Func<T, Box> box)
    {
        var rest = l.OrderByDescending(x => box(x).MaxY).ToList(); var res = new List<T>();
        while (rest.Count > 0) { double top = box(rest[0]).MaxY; var row = rest.TakeWhile(x => box(x).MaxY > top - 15).ToList(); res.AddRange(row.OrderBy(x => box(x).MinX)); rest.RemoveRange(0, row.Count); }
        return res;
    }

    /// <summary>Vë figurat në fletë me numrat, dhe shkallët e tyre te shiriti i titullit. <c>At</c> = cepi poshtë-majtas.</summary>
    internal static void Put(Sheet s, IReadOnlyList<(DetailFigure F, P2 At)> l)
    {
        // te fletët e elementeve "D1", "D2": numrat e thjeshtë në rreth atje janë pozicionet e hekurit
        string pre = s.Page is not null ? "" : "D"; int n = 1; foreach (var (f, at) in Reading(l, x => new Box(x.At.X, x.At.Y, x.At.X + x.F.W, x.At.Y + x.F.H))) foreach (var i in f.Draw($"{pre}{n++}").Items) s.Content.Items.Add(i.Move(at) with { Blk = f.Placed.Name });
        var sc = s.Scales.Split(", ", StringSplitOptions.RemoveEmptyEntries).ToList(); foreach (var f in l.Select(x => x.F.Scale).Where(x => x.Length > 0).GroupBy(x => x).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, NaturalComparer.Instance)) if (!sc.Contains(f.Key)) sc.Add(f.Key); // e para = e shumicës: në DWG ato detaje dalin në përmasa reale
        if (sc.Count > 0) s.Scales = string.Join(", ", sc);
    }

    // ---------------------------------------------------------------------------------------------------------------- vendosja vetë

    /// <summary>Si rreshtohen figurat në një fletë; null kur nuk nxënë. Së pari me rreshta në radhën e tyre, pastaj sipas lartësisë, në fund kudo ku ka vend.</summary>
    static List<(DetailFigure F, P2 At)>? Arrange(IReadOnlyList<DetailFigure> l, Box a)
    {
        return Rows(l) ?? Rows(l.OrderByDescending(f => f.H).ToList()) ?? Any(f => f.H) ?? Any(f => f.W * f.H) ?? Any(f => f.W) ?? Any(f => Math.Max(f.W / a.W, f.H / a.H)) ?? Any(f => f.W + f.H);
        List<(DetailFigure, P2)>? Rows(IReadOnlyList<DetailFigure> q)
        {
            var rows = new List<List<DetailFigure>>(); double w = 0;
            foreach (var f in q) { if (f.W > a.W || f.H > a.H) return null; if (rows.Count == 0 || w + Gap + f.W > a.W) { rows.Add(new()); w = -Gap; } rows[^1].Add(f); w += Gap + f.W; }
            double high = rows.Sum(x => x.Max(f => f.H)), free = a.H - high; if (free < (rows.Count - 1) * Gap - 0.01) return null;
            double gy = Math.Min(26, rows.Count > 1 ? free / (rows.Count - 1) : 0), y = a.MaxY, gx0 = rows.Where(x => x.Count > 1).Select(x => (a.W - x.Sum(f => f.W)) / (x.Count - 1)).DefaultIfEmpty(30).Min(); var res = new List<(DetailFigure, P2)>();
            foreach (var row in rows)
            {
                double x = a.MinX, gx = Math.Min(60, row.Count > 1 ? (a.W - row.Sum(f => f.W)) / (row.Count - 1) : gx0), h = row.Max(f => f.H); if (row == rows[^1]) gx = Math.Min(gx, Math.Max(gx0, Gap));
                foreach (var f in row) { res.Add((f, new P2(x, y - f.H))); x += f.W + gx; } y -= h + gy;
            }
            return res;
        }
        List<(DetailFigure, P2)>? Any(Func<DetailFigure, double> by)
        {
            var free = new SheetFit.Free(a); var res = new List<(DetailFigure, P2)>(); foreach (var f in l.OrderByDescending(by)) { if (free.Find(f.W, f.H) is not { } at) return null; at = new(Math.Min(at.X, a.MaxX - f.W), Math.Max(at.Y, a.MinY)); free.Take(at, f.W, f.H); res.Add((f, at)); } return res;
        }
    }

    /// <summary>
    /// Fletët e një faqeje kur vendet i zgjedh programi: një fletë, ose disa më të vogla kur kursejnë letër (një fletë më shumë duhet të kursejë së paku
    /// 15 %). Kur nuk nxënë as në formatin më të madh, vazhdon te një fletë tjetër.
    /// </summary>
    static List<(SheetFormat Format, List<(DetailFigure F, P2 At)> At)> Pages(List<DetailFigure> l, IReadOnlyList<SheetFormat> sizes, Func<DetailFigure, DetailFigure?> smaller)
    {
        var (best, cost) = Least(l);
        // fleta që del më shumë se gjysmë bosh: me një hap shkalle më pak detajet mund të nxënë në formatin më të vogël
        if (best.Count == 1)
        {
            int at = sizes.ToList().IndexOf(best[0].Format); if (at <= 0 || l.Sum(f => f.W * f.H) > 0.45 * best[0].Format.Area.W * best[0].Format.Area.H) return best;
            var t = l.ToList(); foreach (var f in l.OrderByDescending(f => f.W * f.H)) { if (smaller(f) is not { } less) continue; t[t.IndexOf(f)] = less; if (Arrange(t, sizes[at - 1].Area) is { } fits) return new() { (sizes[at - 1], fits) }; }
            return best;
        }
        // një detaj i vetëm që tepron nuk hap fletë të re: detajet më të mëdha zbresin një hap shkalle (1:20 → 1:25) kur kështu del një fletë më pak
        var q = l.ToList(); int n = 0;
        foreach (var f in l.OrderByDescending(f => f.W * f.H))
        {
            if (n == 3 || smaller(f) is not { } less) continue; q[q.IndexOf(f)] = less; n++; var (x, c) = Least(q); if (x.Count < best.Count && c < cost - 1) return x;
        }
        return best;

        (List<(SheetFormat Format, List<(DetailFigure F, P2 At)> At)>, double) Least(List<DetailFigure> l)
        {
            List<(SheetFormat Format, List<(DetailFigure F, P2 At)> At)>? best = null; double cost = 0;
            for (int n = sizes.Count; n > 0; n--) { var x = Split(l, sizes.Take(n).ToList()); double c = x.Sum(q => q.Format.W * q.Format.H) * (1 + 0.15 * (x.Count - 1)); if (best is null || c < cost - 1) { best = x; cost = c; } }
            return (best!, cost);
        }
    }
    static List<(SheetFormat Format, List<(DetailFigure F, P2 At)> At)> Split(List<DetailFigure> l, IReadOnlyList<SheetFormat> sizes)
    {
        var res = new List<(SheetFormat, List<(DetailFigure, P2)>)>();
        while (l.Count > 0)
        {
            SheetFormat? f = null; List<(DetailFigure, P2)>? got = null; foreach (var x in sizes) if (Arrange(l, x.Area) is { } g) { f = x; got = g; break; }
            if (got is not null) { res.Add((f!, got)); break; }
            // sa më shumë me radhë në formatin më të madh; një detaj më i madh se fleta merr formatin e parë ku nxë
            var big = sizes[^1]; int n = 1; while (n < l.Count && Arrange(l.Take(n + 1).ToList(), big.Area) is not null) n++; var part = l.Take(n).ToList(); var fits = Arrange(part, big.Area);
            if (fits is null) { big = Formats.HOR.FirstOrDefault(x => Arrange(part, x.Area) is not null) ?? Formats.A0; fits = Arrange(part, big.Area) ?? new() { (part[0], new P2(big.Area.MinX, big.Area.MaxY - part[0].H)) }; }
            res.Add((big, fits)); l = l.Skip(n).ToList();
        }
        return res;
    }

    // ---------------------------------------------------------------------------------------------------------------- fletët K-D

    /// <summary>Fletët K-D të projektit: për çdo faqe detajet e saj.</summary>
    public static List<Sheet> All(VkProject p, Urim r, Func<string> next, SheetOptions opt, string? fit = null)
    {
        var pages = opt.Pages.Where(x => !x.IsDig).Select(x => (x, opt.Details.Where(d => d.Kind == Kind && d.Sheet == x.Id).ToList())).ToList(); return pages.Count == 0 ? new() : Build(p, r, next, opt, fit, pages);
    }
    /// <summary>Detajet e gërmimit, me kodet K-GR pas planit dhe prerjeve të gropave.</summary>
    public static List<Sheet> OfDigs(VkProject p, Urim r, Func<string> next, SheetOptions opt, string? fit = null) => opt.DigPages() is { Count: > 0 } l ? Build(p, r, next, opt, fit, l) : new();

    static List<Sheet> Build(VkProject p, Urim r, Func<string> next, SheetOptions opt, string? fit, List<(DetailPage Page, List<PlacedDetail> Details)> pages)
    {
        var res = new List<Sheet>(); var src = DetailSources.For(p, r, opt);
        foreach (var (pg, own0) in pages)
        {
            var l = own0.Select(d => Figure(d, opt, src, r)).OfType<DetailFigure>().ToList(); int part = 1;
            var own = SheetOptions.Parse(pg.Format); var to = own ?? (fit is null ? null : SheetFit.Of(fit, false)); var sizes = to is not null ? own is not null ? new[] { own } : Formats.HOR.Where(f => SheetFit.Class(f) >= SheetFit.Class(to)).ToArray() : new[] { Formats.A3, Formats.A2H, Formats.A1 };
            var fixt = l.Where(f => f.Placed.X is not null).ToList(); var free = l.Where(f => f.Placed.X is null).ToList();
            if (fixt.Count > 0)
            {
                // vendet e caktuara me maus mbajnë formatin ku u caktuan; detajet e reja zënë vendet bosh, sa ka
                // (kur s'ka më, fleta rritet deri te A1: vendet maten nga cepi lart-majtas, prandaj nuk lëvizin)
                var f = own ?? fixt.Select(x => SheetOptions.Parse(x.Placed.On)).OfType<SheetFormat>().OrderByDescending(x => x.W * x.H).FirstOrDefault() ?? Formats.A2H; var got = Fill(f);
                if (own is null && got.Left.Count > 0) foreach (var big in Formats.HOR.Where(x => x.W >= f.W && x.H >= f.H && x != f && x != Formats.A0)) if (Fill(big) is { Left.Count: 0 } q) { f = big; got = q; break; }
                free = got.Left; Add(f, got.At);
            }
            if (free.Count > 0) foreach (var (f, at) in Pages(free, sizes, f =>
            {
                if (f.Placed.Scale is not null || f.Entry.Own) return null; int now = int.TryParse(f.Scale.Split(':')[^1], out int v) ? v : f.Entry.Scale; int to = f.Entry.Scales.Where(s => s > now && s <= 1.7 * now).DefaultIfEmpty(0).Min(); return to == 0 ? null : Figure(f.Placed, opt, src, r, null, to);
            })) Add(f, at);
            if (l.Count == 0) Add(own ?? Formats.A3, new());

            (List<(DetailFigure F, P2 At)> At, List<DetailFigure> Left) Fill(SheetFormat f)
            {
                var a = f.Area; var at = new List<(DetailFigure F, P2 At)>(); var rest = new List<DetailFigure>(); var room = new SheetFit.Free(a); foreach (var x in fixt) { var q = Spot(x, a); at.Add((x, q)); room.Take(q, x.W, x.H); }
                foreach (var x in free) if (room.Find(x.W, x.H) is { } q) { at.Add((x, q)); room.Take(q, x.W, x.H); } else rest.Add(x); return (at, rest);
            }
            void Add(SheetFormat f, List<(DetailFigure F, P2 At)> at)
            {
                var s = new Sheet { Code = next(), Title = pg.Title, Key = part == 1 ? pg.Id : $"{pg.Id} ({part})", Page = pg.Id, Format = f }; part++; s.Owners.Add(pg.Id); if (pg.IsDig) foreach (var g in opt.Plan!.Digs) s.Owners.Add(g.Name); s.Notes.AddRange(Notes(p, r, opt, pg.IsDig, at.Select(x => x.F))); Put(s, at); opt.WarnDetails(s, at.Select(x => x.F.Placed)); res.Add(s);
            }
        }
        return res;
    }

    /// <summary>Shënimet e fletës: materialet e projektit dhe, te gërmimi, vetëm ato që u duhen mbrojtjeve të gropës.</summary>
    static List<string> Notes(VkProject p, Urim r, SheetOptions opt, bool dig, IEnumerable<DetailFigure> on)
    {
        var i = p.Info; var l = new List<string> { "Përmasat në cm, kuotat në m, diametrat në mm. Shkalla shkruhet nën titullin e çdo detaji.", $"Betoni {i.Concrete ?? "C30/37"}, çeliku {i.Steel}, përveç kur shkruhet ndryshe te detaji." }; var ids = on.Select(f => f.Placed.Detail).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!dig) { l.Add("Përmasat e elementeve, armimi i tyre dhe pozicionet lexohen te fletët e armimit; këtu tregohet mënyra e ndërtimit."); l.Add("Mbivendosjet dhe ankorimet sipas EN 1992-1-1, 8.4 dhe 8.7; stafat mbyllen me grepa 135°."); return l; }
        var s = opt.Plan!.Digs.SelectMany(g => g.Sides).ToList(); l.Add("Vendi, gjatësia dhe hapi i mbrojtjes lexohen te plani dhe prerjet e gërmimit (K-GR).");
        if (s.Any(x => x.Piles || x.Kind == DigKind.Diaphragm)) l.Add($"Mbulesa e kafazit {Num.Cm5(r.PileCover)} cm; koka e pilotave pritet deri te betoni i shëndoshë para se të betonohet trau kurorë.");
        if (ids.Contains("G-03") || ids.Contains("G-09")) l.Add("Ankorat provohen një nga një para tendosjes (EN 1537) dhe lirohen kur soletat e zëvendësojnë mbështetjen."); if (ids.Contains("G-04")) l.Add("Puntelat hiqen vetëm kur pllaka ose soleta që i zëvendëson ka arritur rezistencën.");
        if (ids.Contains("G-10")) l.Add("Gërmohet me breza; brezi tjetër fillon kur gozhdët dhe betoni i spërkatur i brezit sipër kanë arritur rezistencën."); if (ids.Contains("G-07")) l.Add("Kreu i skarpatës mbahet pa ngarkesa dhe shpatet mbulohen kundër shiut."); if (ids.Contains("G-05")) l.Add("Pompimi mbahet në punë derisa pesha e objektit e kalon shtytjen e ujit."); return l;
    }

    /// <summary>Vendi i detajit brenda fushës: sa ishte caktuar, por pa dalë jashtë saj.</summary>
    internal static P2 Spot(DetailFigure f, Box a) => new(Math.Clamp(a.MinX + (f.Placed.X ?? 0), a.MinX, Math.Max(a.MinX, a.MaxX - f.W)), Math.Clamp(a.MaxY - (f.Placed.Y ?? 0) - f.H, Math.Min(a.MinY, a.MaxY - f.H), a.MaxY - f.H));

    // ---------------------------------------------------------------------------------------------------------------- fletët gati

    public const string DigTitle = "DETAJET E GËRMIMIT DHE TË MBROJTJES";
    /// <summary>Cilat detaje i duhen mbrojtjes së gropave; pa gropa: ato të një mbrojtjeje me pilota.</summary>
    internal static IEnumerable<string> DigDetails(SheetOptions o)
    {
        var s = (o.Plan?.Digs ?? new()).SelectMany(g => g.Sides).ToList(); bool any = s.Count == 0; DigKind[] body = { DigKind.Secant, DigKind.Tangent, DigKind.Spaced, DigKind.TwoRows, DigKind.Diaphragm, DigKind.Micropiles }, steel = { DigKind.Berlin, DigKind.SheetPile };
        bool Is(params DigKind[] k) => s.Any(x => k.Contains(x.Kind)); bool Held(DigHold h, DigKind[] k) => s.Any(x => (x.Held ?? x.Hold) == h && k.Contains(x.Kind));
        if (any || Is(body)) yield return "G-01"; if (any) yield return "G-02"; if (any || Held(DigHold.Anchors, body)) yield return "G-03"; if (Held(DigHold.Anchors, steel)) yield return "G-09"; if (Held(DigHold.Struts, body)) yield return "G-04";      // pilotat e kafshuara në plan i ka prerja e gropës
        if (Is(DigKind.Spaced)) yield return "G-11"; if (Is(DigKind.Nails)) yield return "G-10"; if (any || Is(DigKind.Slope, DigKind.Berms)) yield return "G-07"; if (any || Is(body)) { yield return "G-06"; yield return "G-08"; } yield return "G-05"; yield return "F-07";
    }
    static bool Raft(VkProject p) => p.Elements.Any(e => e.Cat is Cat.Foundation || e.Cat == Cat.Slab && PlanSheet.KindOf(e) == SlabKind.Raft);

    /// <summary>Fletët gati: me një klikim dalin me detajet që i duhen projektit.</summary>
    public static IReadOnlyList<DetailSet> Ready { get; } = new DetailSet[]
    {
        new("germimi", "Detajet e gërmimit", DigTitle, "trau kurorë, pilotat, ankorat, drenazhi", (_, o) => DigDetails(o)),
        new("themelet", "Themelet", "DETAJET E THEMELEVE", "skaji, kalorësi, gropa, shtresat, fugat", (p, _) => Found(p)),
        new("hidro", "Hidroizolimi dhe drenazhi", "DETAJET E HIDROIZOLIMIT", "bazamenti, kalimi i tubave, tarraca", (_, _) => new[] { "M-09", "M-10", "W-05", "W-03", "W-04", "W-01" }),
        new("fugat", "Fugat dhe shiriti ujëndalës", "FUGAT DHE SHIRITI UJËNDALËS", "fugat e betonimit, dilatacioni, fuga sizmike", (_, _) => new[] { "W-01", "F-08", "S-11", "T-11", "W-02", "W-06" }),
        new("nyjet", "Nyjet tra–kolonë", "NYJET TRA–KOLONË", "skaji, mesi, kati i fundit, mbivendosjet", (_, _) => new[] { "T-01", "T-02", "T-03", "K-01", "K-03", "K-04", "T-04", "K-05" }),
        new("muret", "Muret dhe koloncinat", "DETAJET E MUREVE", "koloncina, qoshja, bashkimi T, arkitra, hapjet", (_, _) => new[] { "M-01", "M-02", "M-03", "M-04", "M-05", "M-06", "M-07", "M-08" }),
        new("soletat", "Soletat", "DETAJET E SOLETAVE", "skaji, mbështetja, hapja, ballkoni, kalorësi", (p, _) => new[] { "S-01", "S-02", "S-03", "S-04", "S-05", "S-06", "S-10" }.Concat(p.Of(Cat.Slab).Any(JoistDesign.IsJoistSlab) ? new[] { "S-07", "S-08" } : Array.Empty<string>())),
        new("shkallet", "Shkallët", "DETAJET E SHKALLËVE", "këmba, nyja me sheshpushimin, koka", (_, _) => new[] { "H-01", "H-02", "H-03", "H-04", "H-05" }),
        new("tip", "Detaje të përgjithshme", "DETAJE TË PËRGJITHSHME", "grepat, ankorimi, mbulesat, rrjetat", (_, _) => new[] { "D-01", "D-02", "D-03", "D-04" }),
    };
    /// <summary>Vetëm themelet që ka projekti: pllaka, të veçuarat, shiritat, trarët lidhës, pilotat, kokat. Pa themele ende: ato të pllakës.</summary>
    static IEnumerable<string> Found(VkProject p)
    {
        bool Any(Func<Element, bool> f) => p.Elements.Any(f); bool pads = Any(Footings.IsPad), strips = Any(Footings.IsStrip), caps = Any(PileDesign.IsCap), raft = Any(e => PlanSheet.KindOf(e) == SlabKind.Raft) || !pads && !strips && !caps, piles = Any(PileDesign.IsPile);
        if (raft) foreach (var id in new[] { "F-01", "F-02", "F-06", "F-07", "F-10", "F-08" }) yield return id; if (pads) yield return "F-03"; if (strips) yield return "F-04"; if (Any(Footings.IsTie)) yield return "F-05"; if (raft) yield return "K-02";
        if (piles && raft) yield return "P-01"; if (caps) yield return "P-04"; if (piles) { yield return "P-02"; yield return "P-03"; }
    }
    /// <summary>Shton një fletë gati; kthen faqen e re.</summary>
    public static DetailPage Add(DetailSet set, VkProject p, SheetOptions opt)
    {
        // detajet e gërmimit dalin vetë me fletët K-GR: butoni vetëm i ndez prapë
        if (set.Id == "germimi" && opt.Plan is { Digs.Count: > 0 }) { if (opt.Pages.FirstOrDefault(x => x.Id == DetailPage.Dig) is { } g) { g.Off = false; g.Skip = null; } opt.Settle(); return opt.Pages.First(x => x.Id == DetailPage.Dig); }
        var pg = opt.NewPage(set.Title); foreach (var id in set.Pick(p, opt).Distinct()) opt.AddDetail(id, pg.Id); return pg;
    }
}
