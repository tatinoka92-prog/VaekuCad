using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët e para të projektit në A3 (si dokumentet e Urimit): K-00 kopertina, lista e fletëve dhe specifikimet teknike
/// (materialet, shtresat mbrojtëse, mbivendosjet dhe kthesat për çdo Ø). Lista ndërtohet nga fletët e vërteta, prandaj këto
/// fletë vijnë të fundit në ndërtim dhe të parat në listë, në PDF dhe në layout-et.
/// </summary>
public static class CoverSheet
{
    public const string Prefix = "K-0";
    const double Gap = 9;

    /// <summary>Një rresht i listës së fletëve.</summary>
    public sealed record Entry(string Code, string Title, string Format, string Scales);

    /// <summary>Rendi i vizatimeve në listë dhe në PDF: planet, themelet, elementet vertikale, trarët, soletat, pjesa tjetër.</summary>
    static readonly (string Prefix, string Name)[] Order =
    {
        ("K-0", "TË PËRGJITHSHME"), ("K-KP-", "PIKETIMI"), ("K-GR-", "GËRMIMI"), ("K-SP-", "PLANET E STRUKTURAVE"), ("K-TH-", "THEMELET"), ("K-K-", "KOLONAT"), ("K-M-", "MURET"),
        ("K-B-", "TRARËT"), ("K-S-", "SOLETAT"), ("K-ST-", "SOLETAT ME TRAVETA"), ("K-SH-", "SHKALLËT"), ("K-RA-", "RAMPAT"), ("K-PI-", "PISHINAT"),
        ("K-PR-", "HEKURI DHE PRERJA"), ("K-RR-", "RREGULLAT"), ("K-BIB-", "BIBLIOTEKA"),
    };

    static int Rank(string code)
    {
        int i = Array.FindIndex(Order, o => code.StartsWith(o.Prefix, StringComparison.OrdinalIgnoreCase));
        return i < 0 ? Order.Length : i;
    }

    /// <summary>Fletët në rendin e listës: sipas llojit, pastaj me renditje natyrore (K-B-9, K-B-10, K-B-100).</summary>
    public static IEnumerable<T> Sorted<T>(IEnumerable<T> items, Func<T, string> code) =>
        items.OrderBy(x => Rank(code(x))).ThenBy(code, NaturalComparer.Instance);

    /// <summary>Kopertina, lista (sa fletë duhen) dhe specifikimet; <paramref name="drawings"/> = fletët e tjera të projektit.</summary>
    public static List<Sheet> All(VkProject p, Urim r, IEnumerable<Entry> drawings, IReadOnlyDictionary<string, List<string>>? notes = null)
    {
        var info = p.Info;
        r = r.For(info);
        var rest = Sorted(drawings.Where(e => !e.Code.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)), e => e.Code).ToList();
        var spec = Specs(p, r);
        // numrat varen nga sa fletë zë vetë lista
        for (int pages = 1; ; pages++)
        {
            var cover = Cover(p, r); cover.Code = "K-00";
            var all = new List<Entry> { new("K-00", cover.Title, cover.Format.Name, cover.Scales) };
            for (int i = 0; i < pages; i++) all.Add(new($"K-{i + 1:00}", ListTitle(i, pages), Formats.A3.Name, "—"));
            spec.Code = $"K-{pages + 1:00}";
            all.Add(new(spec.Code, spec.Title, spec.Format.Name, spec.Scales));
            all.AddRange(rest);
            var list = List(all, notes);
            if (list.Count != pages && pages < 8) continue;
            var res = new List<Sheet> { cover };
            for (int i = 0; i < list.Count; i++) { list[i].Code = $"K-{i + 1:00}"; list[i].Title = ListTitle(i, list.Count); }
            res.AddRange(list); res.Add(spec);
            return res;
        }
    }

    /// <summary>
    /// Paketat e projektit të plotë: K-00, lista dhe specifikimet të parat, pastaj llojet në rendin e listës (faqet e PDF-së dhe
    /// layout-et ndjekin këtë rend; vendet në model space nuk ndryshojnë).
    /// </summary>
    /// <param name="typical">Kolonat dhe trarët janë vetëm tipikë: lista tregon cilat marka mbulon secili.</param>
    public static List<SheetPack> Whole(IEnumerable<SheetPack> packs, VkProject p, Urim r, bool typical = false)
    {
        var list = Sorted(packs, k => k.Prefix).ToList();
        if (list.All(k => k.Sheets.Count == 0)) return list;
        list.Insert(0, Pack(p, r, list.SelectMany(k => k.Sheets).Select(s => new Entry(s.Code, s.Title.Replace('\n', ' '), s.Format.Name, s.Scales)), typical ? Edit.Typical.Notes(p, r) : null));
        return list;
    }

    /// <summary>Paketa e K-00, K-01 … për këto fletë.</summary>
    public static SheetPack Pack(VkProject p, Urim r, IEnumerable<Entry> drawings, IReadOnlyDictionary<string, List<string>>? notes = null) =>
        SheetPack.Make(All(p, r, drawings, notes), Prefix, p.Info);

    static string ListTitle(int i, int n) => "LISTA E FLETËVE" + (n > 1 ? $" ({i + 1}/{n})" : "");

    // ------------------------------------------------------------------ K-00

    static Sheet Cover(VkProject p, Urim r)
    {
        var info = p.Info;
        var s = new Sheet { Format = Formats.A3, Title = "KOPERTINA", Key = "KOPERTINA", Scales = "—" };
        var a = s.Format.Area; var d = s.Content;
        double cx = (a.MinX + a.MaxX) / 2, w = a.W - 40;
        double y = a.MaxY - 18;
        d.T(new P2(cx, y), 13, "VAEKU", Layers.Title, HA.Center, VA.Top, 0, true); y -= 18;
        d.T(new P2(cx, y), 3, "STUDIO PROJEKTIMI", Layers.Text, HA.Center, VA.Top); y -= 16;
        d.L(new P2(cx - w / 2, y), new P2(cx + w / 2, y), Layers.Frame); y -= 18;
        d.T(new P2(cx, y), 8, "PROJEKTI KONSTRUKTIV", Layers.Title, HA.Center, VA.Top, 0, true); y -= 14;
        if (info.Phase.Length > 0) { d.T(new P2(cx, y), 4, info.Phase, Layers.Title, HA.Center, VA.Top); y -= 14; }
        y -= 6;
        double h = 10;
        string obj = info.Object.Length > 0 ? info.Object : info.Name;
        while (h > 5 && TitleBlock.Wrap(obj, w, h, true).Count > 3) h -= 0.5;
        foreach (var ln in TitleBlock.Wrap(obj, w, h, true).Take(5)) { d.T(new P2(cx, y), h, ln, Layers.Title, HA.Center, VA.Top, 0, true); y -= h * 1.5; }
        if (info.Location.Length > 0) { y -= 3; d.T(new P2(cx, y), 4, info.Location, Layers.Title, HA.Center, VA.Top); }

        // poshtë: të dhënat e shkurtra të strukturës dhe palët
        var lv = p.Levels.OrderBy(l => l.Elev).ToList();
        var rows = new List<(string, string)>
        {
            ("Investitori", info.Investor), ("Projektuesi", info.Engineer), ("Kontrolloi", info.Checker), ("Data", info.Date),
        };
        var facts = new List<(string, string)>
        {
            ("Materialet", $"beton {ConcreteClass.All(p)}, çelik {r.Steel}"),
            ("Projektimi", $"EC2, EC8 klasa {(r.Class == Ductility.DCH ? "DCH" : "DCM")}"),
            ("Kuotat", lv.Count > 1 ? $"{Num.Level(lv[0].Elev)} deri {Num.Level(lv[^1].Elev)} m, {lv.Count} nivele" : ""),
            ("Elementet", string.Join(", ", new (Cat C, string N)[] { (Cat.Column, "kolona"), (Cat.Beam, "trarë"), (Cat.Wall, "mure") }
                .Select(c => (N: p.Of(c.C).Count(), c.N)).Where(c => c.N > 0).Select(c => $"{c.N} {c.Item2}"))),
        };
        if (p.Towers is { Count: > 0 } tw) facts.Add(("Kullat", string.Join(", ", tw.Select(t => t.Like.Length > 0 ? $"{t.Name} (si {t.Like})" : t.Name))));
        double yb = a.MinY + 12 + Math.Max(4, facts.Count) * 7;
        d.L(new P2(cx - w / 2, yb + 8), new P2(cx + w / 2, yb + 8), Layers.Frame);
        void Col(double x, double cw, List<(string K, string V)> q)
        {
            double yy = yb;
            foreach (var (key, v) in q)
            {
                d.T(new P2(x, yy), 2.2, key, Layers.Text, HA.Left, VA.Top);
                d.T(new P2(x + 26, yy), 2.5, Cut(v.Length > 0 ? v : "—", cw - 26, 2.5), Layers.Title, HA.Left, VA.Top);
                yy -= 7;
            }
        }
        Col(cx - w / 2, w / 2 - 6, rows);
        Col(cx + 4, w / 2 - 4, facts);
        return s;
    }

    // ------------------------------------------------------------------ lista

    static List<Sheet> List(IReadOnlyList<Entry> all, IReadOnlyDictionary<string, List<string>>? notes)
    {
        const double rh = 5.4, hh = 7, th = 1.9;
        var res = new List<Sheet>();
        var a = Formats.A3.Area;
        double cw = (a.W - Gap) / 2;
        double[] w = { 9, 17, cw - 9 - 17 - 23 - 24, 23, 24 };
        string[] head = { "Nr.", "Fleta", "Përmbajtja", "Formati", "Shkalla" };
        // rreshtat: grupi, pastaj fletët e tij; titulli i gjatë në dy rreshta
        var rows = new List<(string? Group, Entry? E, int Nr, List<string> Lines)>();
        int nr = 0; int last = -1;
        // tipikët: pas fletëve të grupit, një rresht për çdo përfaqësues me markat që mbulon
        void Typicals()
        {
            if (last < 0 || last >= Order.Length || notes is null || !notes.TryGetValue(Order[last].Prefix, out var l)) return;
            foreach (var t in l) rows.Add((null, null, 0, TitleBlock.Wrap(t, cw - 5, th)));
        }
        foreach (var e in all)
        {
            int k = Rank(e.Code);
            if (k != last)
            {
                Typicals();
                bool typ = k < Order.Length && notes?.ContainsKey(Order[k].Prefix) == true;
                rows.Add(((k < Order.Length ? Order[k].Name : "TË TJERA") + (typ ? " (VETËM TIPIKË)" : ""), null, 0, new())); last = k;
            }
            var lines = TitleBlock.Wrap(e.Title, w[2] - 3, th);
            if (lines.Count > 2) lines = new() { lines[0], Cut(string.Join(" ", lines.Skip(1)), w[2] - 3, th) };
            rows.Add((null, e, ++nr, lines));
        }
        Typicals();
        double H((string? Group, Entry? E, int Nr, List<string> Lines) x) => x.Lines.Count > 1 ? rh + 2.9 * (x.Lines.Count - 1) : rh;
        int i = 0;
        while (i < rows.Count)
        {
            var s = new Sheet { Format = Formats.A3, Key = $"LISTA {res.Count + 1}", Scales = "—" };
            var d = s.Content;
            d.T(new P2(a.MinX, a.MaxY), 4, "LISTA E FLETËVE", Layers.Title, HA.Left, VA.Top, 0, true);
            for (int c = 0; c < 2 && i < rows.Count; c++)
            {
                double x0 = a.MinX + c * (cw + Gap), y = a.MaxY - 9, top = y;
                double x = x0;
                for (int q = 0; q < w.Length; q++) { d.T(new P2(x + w[q] / 2, y - hh / 2), 1.9, head[q], Layers.Text, HA.Center, VA.Middle, 0, true); x += w[q]; }
                y -= hh;
                d.L(new P2(x0, y), new P2(x0 + cw, y), Layers.Table);
                var bands = new List<(double Y0, double Y1)>();
                while (i < rows.Count)
                {
                    var row = rows[i];
                    // titulli i grupit nuk mbetet i vetëm në fund të kolonës
                    double need = H(row) + (row.Group is not null && i + 1 < rows.Count ? H(rows[i + 1]) : 0);
                    if (y - need < a.MinY - 0.01) break;
                    double h = H(row);
                    if (row.Group is { } g)
                    {
                        d.Add(new Hatch(new[] { new P2(x0, y), new P2(x0 + cw, y), new P2(x0 + cw, y - h), new P2(x0, y - h) }, Layers.ConcreteFill));
                        d.T(new P2(x0 + 2, y - h / 2), 1.9, g, Layers.Text, HA.Left, VA.Middle, 0, true);
                        bands.Add((y, y - h));
                    }
                    else if (row.E is null)
                    {
                        for (int l = 0; l < row.Lines.Count; l++) d.T(new P2(x0 + 2.5, y - h / 2 + ((row.Lines.Count - 1) / 2.0 - l) * 2.9), th, row.Lines[l], Layers.Text, HA.Left, VA.Middle);
                        bands.Add((y, y - h));
                    }
                    else
                    {
                        var e = row.E;
                        x = x0;
                        d.T(new P2(x + w[0] / 2, y - h / 2), th, row.Nr.ToString(), Layers.Text, HA.Center, VA.Middle); x += w[0];
                        d.T(new P2(x + w[1] / 2, y - h / 2), th, e.Code, Layers.Text, HA.Center, VA.Middle, 0, true); x += w[1];
                        if (row.Lines.Count > 1) { d.T(new P2(x + 1.5, y - h / 2 + 1.5), th, row.Lines[0], Layers.Text, HA.Left, VA.Middle); d.T(new P2(x + 1.5, y - h / 2 - 1.5), th, row.Lines[1], Layers.Text, HA.Left, VA.Middle); }
                        else d.T(new P2(x + 1.5, y - h / 2), th, row.Lines.FirstOrDefault() ?? "", Layers.Text, HA.Left, VA.Middle);
                        x += w[2];
                        d.T(new P2(x + w[3] / 2, y - h / 2), th, e.Format, Layers.Text, HA.Center, VA.Middle); x += w[3];
                        d.T(new P2(x + w[4] / 2, y - h / 2), th, Cut(e.Scales, w[4] - 2, th), Layers.Text, HA.Center, VA.Middle);
                    }
                    y -= h;
                    d.L(new P2(x0, y), new P2(x0 + cw, y), Layers.Thin);
                    i++;
                }
                d.Rect(new P2(x0, y), new P2(x0 + cw, top), Layers.Table);
                // vijat e kolonave nuk kalojnë mbi titujt e grupeve
                x = x0;
                for (int q = 0; q < w.Length - 1; q++)
                {
                    x += w[q];
                    double from = top;
                    foreach (var (b0, b1) in bands) { if (from > b0 + 0.01) d.L(new P2(x, from), new P2(x, b0), Layers.Table); from = b1; }
                    if (from > y + 0.01) d.L(new P2(x, from), new P2(x, y), Layers.Table);
                }
            }
            res.Add(s);
        }
        return res;
    }

    // ------------------------------------------------------------------ specifikimet

    /// <summary>Shkrimi sa ta mbushë A3-in: nga 2.9 mm deri në 1.9 mm.</summary>
    static Sheet Specs(VkProject p, Urim r)
    {
        for (double k = 1.5; ; k -= 0.05)
            if (Specs(p, r, k) is var s && (s.Warnings.Count == 0 || k <= 1.0)) return s;
    }

    static Sheet Specs(VkProject p, Urim r, double k)
    {
        double Gap = CoverSheet.Gap * k, th = 1.9 * k;
        var info = p.Info;
        var s = new Sheet { Format = Formats.A3, Title = "SPECIFIKIME TEKNIKE", Key = "SPECIFIKIME", Scales = "—" };
        var a = s.Format.Area; var d = s.Content;
        double cw = (a.W - CoverSheet.Gap) / 2, xl = a.MinX, xr = a.MinX + cw + CoverSheet.Gap;

        double Table(double x0, double y, double width, string title, string[] head, double[] share, List<string[]> rows)
        {
            d.T(new P2(x0, y), 2.8 * k, title, Layers.Title, HA.Left, VA.Top, 0, true); y -= 6 * k;
            double sum = share.Sum(); var w = share.Select(v => v / sum * width).ToArray();
            double top = y;
            void Line(string[] c, bool bold)
            {
                var cells = c.Select((t, i) => TitleBlock.Wrap(t, w[i] - 2.4, th, bold)).ToList();
                double h = Math.Max(5.4 * k, cells.Max(q => q.Count) * th * 1.5 + 2.4), x = x0;
                for (int i = 0; i < c.Length; i++)
                {
                    double yy = y - h / 2 + (cells[i].Count - 1) * th * 0.75;
                    foreach (var ln in cells[i]) { d.T(i == 0 ? new P2(x + 1.2, yy) : new P2(x + w[i] / 2, yy), th, ln, Layers.Text, i == 0 ? HA.Left : HA.Center, VA.Middle, 0, bold); yy -= th * 1.5; }
                    x += w[i];
                }
                y -= h;
                d.L(new P2(x0, y), new P2(x0 + width, y), bold ? Layers.Table : Layers.Thin);
            }
            Line(head, true);
            foreach (var q in rows) Line(q, false);
            d.Rect(new P2(x0, y), new P2(x0 + width, top), Layers.Table);
            double xx = x0;
            for (int i = 0; i < w.Length - 1; i++) { xx += w[i]; d.L(new P2(xx, y), new P2(xx, top), Layers.Table); }
            return y - Gap;
        }
        double Text(double x0, double y, double width, string title, IEnumerable<string> notes)
        {
            d.T(new P2(x0, y), 2.8 * k, title, Layers.Title, HA.Left, VA.Top, 0, true); y -= 6 * k;
            int n = 0;
            foreach (var t in notes)
            {
                d.T(new P2(x0, y), th, $"{++n}.", Layers.Text, HA.Left, VA.Top);
                foreach (var ln in TitleBlock.Wrap(t, width - 5 * k, th)) { d.T(new P2(x0 + 5 * k, y), th, ln, Layers.Text, HA.Left, VA.Top); y -= th * 1.5; }
                y -= 1.2 * k;
            }
            return y - Gap;
        }

        string C(double mm) => Num.Cm5(mm) + " cm";
        // një rresht për çdo klasë betoni; kur janë disa, poshtë saj elementet ku përdoret
        var cols = ConcreteClass.Mixed(p) ? Columns.Group(Columns.Stacks(p, r)).SelectMany(g => g.Members.SelectMany(m => m.Storeys.Select(t => (t.Col.Id, g.Mark)))).GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First().Mark) : new(); string Name(Element e) => cols.TryGetValue(e.Id, out var m) ? m : e.Mark;
        var kinds = ConcreteClass.Kinds(info, p.Elements, Name); if (kinds.Count == 0) kinds.Add((r.Concrete!, ""));
        double yl = Table(xl, a.MaxY, cw, "MATERIALET", new[] { "Materiali", "Klasa", "Vlerat e llogaritjes" }, new[] { 30.0, 22, 60 }, new(kinds.Select(k => r.With(k.Class)).Select(q => new[] { "Betoni", q.Concrete!, $"fck = {q.Fck:0} MPa; fcd = {q.Fcd:0.0} MPa; γc = {Eurocode.GammaC:0.0#}" }))
        {
            new[] { "Çeliku", r.Steel!, $"fyk = {r.Fyk:0} MPa; fyd = {r.Fyk / Eurocode.GammaS:0} MPa; γs = {Eurocode.GammaS:0.0#}" },
        });
        var cov = new List<string[]>();
        void Cov(bool on, string n, double c, string why) { if (on) cov.Add(new[] { n, C(c), why }); }
        Cov(p.Of(Cat.Column).Any(), "Kolonat", info.CoverColumn, "deri te stafa");
        Cov(p.Of(Cat.Beam).Any(), "Trarët", info.CoverBeam, "deri te stafa");
        Cov(p.Of(Cat.Wall).Any(), "Muret", info.CoverWall, "deri te shufra e jashtme");
        Cov(p.Of(Cat.Slab).Any(), "Soletat", info.CoverSlab, "deri te shufra e parë");
        Cov(p.Of(Cat.Foundation).Any(), "Themelet", info.CoverFoundation, "mbi betonin e varfër");
        if (cov.Count > 0) yl = Table(xl, yl, cw, "SHTRESA MBROJTËSE (EC2 4.4.1)", new[] { "Elementi", "c nom", "Matet" }, new[] { 40.0, 26, 46 }, cov);
        yl = Text(xl, yl, cw, "SHËNIME TË PËRGJITHSHME", (kinds.Count > 1 ? new[] { $"Betoni: {ConcreteClass.KindText(info, p.Elements, Name)}." } : Array.Empty<string>()).Concat(new[]
        {
            $"Llogaritja sipas EN 1990, EN 1991, EN 1992-1-1, EN 1997-1 dhe EN 1998-1, me vlerat e rekomanduara. Klasa e duktilitetit {(r.Class == Ductility.DCH ? "DCH" : "DCM")}.",
            "Stafat janë të mbyllura, me grepa 135° brenda bërthamës; lidhësja me dy shufra është C e hapur me grepa 135° në të dy skajet.",
            $"Shufra e tregut është {r.StockLength / 1000:0.#} m. Gjatësitë në tabela matën nga jashtë dhe janë shumëfisha të 5 cm.",
            "Mbivendosjet në trarë dhe soleta: poshtë te mbështetjet, sipër në mes të dritës; jo më shumë se gjysma e shufrave në një prerje kur vizatimi nuk thotë ndryshe.",
            "Shtresa mbrojtëse mbahet me distancues; rrjeta e sipërme mbahet me kalorës.",
            "Para betonimit kontrollohen Ø, hapat, shtresa mbrojtëse dhe pastërtia e armimit; betoni vibrohet dhe mbahet i lagur të paktën 7 ditë.",
            "Përmasat në vizatime janë në cm, kuotat në m, Ø në mm. Çdo ndryshim në kantier miratohet nga projektuesi.",
        }).ToArray());

        var low = r.With(kinds[0].Class); double yr = Table(xr, a.MaxY, cw, kinds.Count > 1 ? $"ANKORIMET DHE MBIVENDOSJET PËR {kinds[0].Class} (cm)" : "ANKORIMET DHE MBIVENDOSJET (cm)", new[] { "Ø (mm)", "Ankorimi me kthesë", "Mbivendosja, lidhje e mirë", "Mbivendosja sipër te trarët", "Muret" },
            new[] { 16.0, 25, 27, 27, 18 },
            new[] { 8, 10, 12, 14, 16, 18, 20, 22, 25 }.Select(q => new[] { $"Ø{q}", Num.Cm(low.Anchorage(q)), Num.Cm(low.Lap(q)), Num.Cm(low.BeamLap(q, true)), Num.Cm(low.WallLap(q)) }).ToList());
        yr = Table(xr, yr, cw, "KTHESAT DHE GREPAT", new[] { "Ø (mm)", "Diametri i boshtit (mm)", "Grepi i stafës (cm)" }, new[] { 16.0, 44, 44 },
            new[] { 8, 10, 12, 16, 20, 25 }.Select(q => new[] { $"Ø{q}", $"{Eurocode.Mandrel(q):0}", q <= 12 ? Num.Cm(r.StirrupHook(q)) : "—" }).ToList());
        yr = Text(xr, yr, cw, "SI LEXOHEN TABELAT", new[]
        {
            $"Mbivendosja sipas EC2 8.7.3 me α6 = {r.LapAlpha6:0.0} (të gjitha shufrat në një prerje), e rrumbullakosur lart në 5 cm. Lidhje e mirë: shufrat vertikale dhe ato poshtë (EC2 8.4.2).",
            "Sipër te trarët mbi 25 cm lidhja është e dobët (η1 = 0.7), prandaj mbivendosja është më e gjatë.",
            "Boshti i kthesës sipas EC2 tab. 8.1N: 4Ø deri Ø16, 7Ø mbi Ø16.",
            "Fleta e elementit vlen mbi këto tabela kur jep një gjatësi tjetër.",
        });
        if (Math.Min(yl, yr) + Gap < a.MinY - 0.5) s.Warnings.Add("Specifikimet nuk nxënë në A3.");
        return s;
    }

    static string Cut(string s, double w, double h)
    {
        if (TextMetrics.Width(s, h) <= w) return s;
        while (s.Length > 1 && TextMetrics.Width(s + "…", h) > w) s = s[..^1];
        return s.TrimEnd() + "…";
    }
}
