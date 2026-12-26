using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët K-PO: prerja e objektit 1-1 për të gjitha katet ose vetëm një kat, pa ose me armim, me detajin e zmadhuar, tabelën e hekurit në
/// prerje dhe vendin e vijës në plan. E njëjta pamje del në ekran (mënyra "Prerjet") dhe në fletë.
/// </summary>
public static class CutSheet
{
    static P2 V(double x, double y) => new(x, y);

    /// <summary>Blloqet e një fletë prerjeje, para se të vendosen në format.</summary>
    public sealed class Parts
    {
        public CutModel Model = null!; public List<CutRun> Runs = new(); public CutNames Names = null!; public List<CutDetail> Details = new(); public string Title = "";
        /// <summary>Detajet i zgjodhi programi: i pari del gjithmonë, të tjerët vetëm kur fleta ka vend.</summary>
        public bool Auto;
        /// <summary>Detajet që dolën në fletë, me shkronjat A, B, C sipas radhës; null = ende pa fletë.</summary>
        public List<CutDetail>? Shown;
        /// <summary>N detajet më të rëndësishme; shkronjat ecin nga e majta në të djathtë, lart poshtë.</summary>
        public Parts First(int n) { var x = (Parts)MemberwiseClone(); x.Details = Details.Take(n).ToList(); if (Auto) x.Details = x.Details.OrderBy(d => Math.Round((d.S0 + d.S1) / 2000)).ThenByDescending(d => d.Z1).ToList(); return x; }
    }

    /// <summary>Titulli: "PRERJA 1-1", "PRERJA 1-1, KATI 1, ME ARMIM".</summary>
    public static string Title(VkProject p, ObjectCut c, CutPage pg)
    {
        string t = $"PRERJA {c.Title}"; if (pg.Levels is { Count: > 0 } l) { var lv = p.Levels.Where(x => l.Contains(x.Id)).OrderBy(x => x.Elev).Select(x => x.Name).Distinct().ToList(); if (lv.Count > 0) t += ", " + (lv.Count > 3 ? $"{lv[0]} ÷ {lv[^1]}" : string.Join(", ", lv)); }
        return pg.Bars ? t + ", ME ARMIM" : t;
    }

    public static Parts Prepare(VkProject p, Urim r, ObjectCut c, CutPage pg, CutModel? model = null, CutNames? names = null, Edit.BarDesigns? ds = null)
    {
        r = r.For(p.Info); var m = model ?? CutModel.Of(p, r, c); var x = new Parts { Model = m, Names = names ?? CutNames.From(p, r), Title = Title(p, c, pg) };
        if (pg.Bars && !m.Box.IsEmpty) { x.Runs = CutBars.Of(p, r, m, CutView.Window(m, pg), ds).Where(q => pg.On(q.Part)).ToList(); for (int i = 0; i < x.Runs.Count; i++) x.Runs[i].Nr = i + 1; }
        x.Auto = pg.Details is null; x.Details = pg.Details ?? (pg.Bars ? Nodes(m, CutView.Window(m, pg)) : new()); return x;
    }

    /// <summary>
    /// Detajet vetë: nyjat ku soleta e katit të sipërm takon trarin, murin ose kolonën, një për çdo lloj; e para është ajo me më shumë
    /// elemente bashkë. Dritarja rreth 2.0 × 1.6 m.
    /// </summary>
    static List<CutDetail> Nodes(CutModel m, Box w)
    {
        var top = m.Pieces.Where(x => x.E.Cat == Cat.Slab && !x.Found && x.Box.MaxY <= w.MaxY && x.Box.MinY > w.MinY).ToList(); if (top.Count == 0) top = m.Pieces.Where(x => x.Found && x.Box.MaxY <= w.MaxY).ToList(); if (top.Count == 0) return new();
        double z = top.Max(x => x.Box.MaxY), mid = (w.MinX + w.MaxX) / 2; var at = m.Pieces.Where(x => x.E.Cat is Cat.Beam or Cat.Wall or Cat.Column && (x.Across || x.E.Cat == Cat.Column) && x.Box.MinY < z - 50 && x.Box.MaxY > z - 400 && x.Box.W is > 100 and < 1300).ToList();
        bool With(CutBody x, Cat c) => m.Pieces.Any(y => y != x && y.E.Cat == c && Math.Abs(y.Box.Center.X - x.Box.Center.X) < 300 && Math.Abs(y.Box.MaxY - z) < 400);
        // skaji: soleta vetëm nga njëra anë
        bool End(CutBody x) => !(top.Any(s => s.Box.MinX < x.Box.MinX - 300 && s.Box.MaxX > x.Box.MinX - 100) && top.Any(s => s.Box.MaxX > x.Box.MaxX + 300 && s.Box.MinX < x.Box.MaxX + 100));
        var res = new List<CutDetail>();
        foreach (var g in at.GroupBy(x => (x.E.Cat, End: End(x))).Select(g => g.MaxBy(x => (With(x, Cat.Column) || With(x, Cat.Beam) ? 1 : 0) - Math.Abs(x.Box.Center.X - mid) / Math.Max(1, w.W))!).OrderByDescending(x => (x.E.Cat == Cat.Column ? 3 : x.E.Cat == Cat.Beam ? 2 : 1) + (With(x, Cat.Column) ? 1 : 0) - (End(x) ? 1.5 : 0)))
        {
            double c = g.Box.Center.X, low = m.Pieces.Where(x => x.E.Cat == Cat.Beam && Math.Abs(x.Box.Center.X - c) < 600 && Math.Abs(x.Box.MaxY - z) < 400).Select(x => x.Box.MinY).DefaultIfEmpty(z - 300).Min(), half = Math.Max(1000, g.Box.W / 2 + 650);
            var d = new CutDetail { S0 = c - half, S1 = c + half, Z0 = Math.Max(w.MinY, low - 550), Z1 = Math.Min(m.Box.MaxY + 60, z + 550) }; if (!res.Any(x => x.Box.Overlaps(d.Box, 0))) res.Add(d);
        }
        // themeli: kolona ose muri mbi të, i plotë kur është deri 3 m
        foreach (var f in m.Pieces.Where(x => x.Found && x.E.Cat != Cat.Beam && x.Box.MinY >= w.MinY && x.Box.MaxY <= w.MaxY).Select(x => (F: x, On: m.Pieces.Where(y => !y.Found && y.E.Cat is Cat.Column or Cat.Wall && (y.Across || y.E.Cat == Cat.Column) && Math.Abs(y.Box.MinY - x.Box.MaxY) < 60 && y.Box.Center.X > x.Box.MinX && y.Box.Center.X < x.Box.MaxX).ToList())).Where(x => x.On.Count > 0).OrderBy(x => x.On[0].E.Cat == Cat.Column ? 0 : 1).ThenBy(x => Math.Abs(x.F.Box.Center.X - mid)).Take(1))
        {
            var o = f.On.MinBy(y => Math.Min(y.Box.MinX - f.F.Box.MinX, f.F.Box.MaxX - y.Box.MaxX))!; double c = o.Box.Center.X, a = c - 1200, b = c + 1200; if (f.F.Box.W <= 3000) { a = f.F.Box.MinX - 250; b = f.F.Box.MaxX + 250; } else { if (f.F.Box.MinX > a) a = f.F.Box.MinX - 250; if (f.F.Box.MaxX < b) b = f.F.Box.MaxX + 250; }
            var d = new CutDetail { S0 = a, S1 = b, Z0 = Math.Max(w.MinY, f.F.Box.MinY - 250), Z1 = f.F.Box.MaxY + 600, Scale = b - a > 2600 ? 25 : 20 }; if (!res.Any(x => x.Box.Overlaps(d.Box, 0))) res.Insert(Math.Min(1, res.Count), d);
        }
        return res.Take(4).ToList();
    }

    static CutRun In(CutRun x, Box w) { var y = new CutRun { Part = x.Part, Where = x.Where, Spec = x.Spec, Len = x.Len, Stirrup = x.Stirrup, Nr = x.Nr }; y.Lines.AddRange(x.Lines); y.Dots.AddRange(x.Dots.Where(q => w.Contains(q.C))); return y; }

    /// <summary>Pamja kryesore në shkallën <paramref name="sc"/>, me kutitë e detajeve.</summary>
    public static Drawing Main(Parts x, CutPage pg, double sc) =>
        CutView.Draw(x.Model, pg, sc, x.Names, pg.Bars ? x.Runs : null, x.Title, null, x.Details);
    static string Letter(int i) => ((char)('A' + i % 26)).ToString();

    public static Drawing Detail(Parts x, CutPage pg, int i) { var t = x.Details[i]; var d = CutView.Draw(x.Model, pg, t.Scale, x.Names, x.Runs.Select(q => In(q, t.Box)).ToList(), $"DETAJI {Letter(i)}", t.Box); d.Name = $"detaji {Letter(i)}"; return d; }

    /// <summary>Ku kalon vija: muret, kolonat dhe soleta e katit, me shigjetat e drejtimit ku shikohet.</summary>
    public static Drawing Place(VkProject p, CutModel m, CutPage pg, double maxW = 74, double maxH = 74)
    {
        var d = new Drawing("vendndodhja"); var c = m.Cut; var lv = pg.Levels is { Count: > 0 } l ? p.Levels.Where(x => l.Contains(x.Id)).MaxBy(x => x.Elev) : p.Levels.Where(x => x.Elev >= -500).MinBy(x => x.Elev) ?? p.Levels.MaxBy(x => x.Elev); if (lv is null) return d;
        double z = lv.Elev - 400; var cut = p.Elements.Where(e => e.Cat is Cat.Column or Cat.Wall && Math.Min(e.P1.Z, e.P2.Z) < z && Math.Max(e.P1.Z, e.P2.Z) + (e.Cat == Cat.Wall ? e.H : 0) > z).ToList(); var slab = p.Of(Cat.Slab).Where(e => e.Outline.Count > 2 && Math.Abs(e.Outline.Max(q => q.Z) - lv.Elev) < 300).ToList();
        var ext = Box.Empty; foreach (var e in slab) foreach (var q in e.Outline) ext.Add(q.XY); foreach (var e in cut) { ext.Add(e.P1.XY); ext.Add(e.P2.XY); } foreach (var q in c.P) ext.Add(q); if (ext.IsEmpty) return d;
        int sc = new[] { 200, 250, 300, 400, 500, 750, 1000, 1500, 2000, 3000 }.FirstOrDefault(s => ext.W / s <= maxW - 12 && ext.H / s <= maxH - 18); if (sc == 0) sc = 5000; P2 T(P2 q) => (q - ext.Min) / sc;
        foreach (var o in Region2.Union(slab.Select(e => Region2.Of(e.Outline.Select(q => q.XY).ToList())))) d.Add(new PLine(o.Select(T).ToList(), true, Layers.Thin));
        foreach (var e in cut) { var o = Edit.PlanEl.Outline(e).Select(T).ToList(); if (o.Count < 3) continue; d.Add(new Hatch(o, Layers.PlanCut)); d.Add(new PLine(o, true, Layers.PlanEdge)); }
        d.Add(new PLine(c.P.Select(T).ToList(), false, Layers.Highlight, 0.5));
        foreach (var (q, leg, sg) in new[] { (c.Flip ? c.P[^1] : c.P[0], m.Legs[0], -1), (c.Flip ? c.P[0] : c.P[^1], m.Legs[^1], 1) })
        {
            var a = T(q); var u = leg.U; var n = leg.N; d.Add(new PLine(new[] { a, a + n * 3.4 }, false, Layers.Highlight, 0.5)); d.Add(new Hatch(new[] { a + n * 5.6, a + n * 3.2 + u * 1.0, a + n * 3.2 - u * 1.0 }, Layers.Highlight)); d.T(a + u * (sg * 2.8) + n * 1.0, 2.8, c.Name, Layers.Title, HA.Center, VA.Middle, 0, true);
        }
        var x0 = d.Extents; d.ViewTitle(V(x0.MinX, x0.MaxY + 4), "VENDI I PRERJES", $"SH. 1:{sc}", 2.8); return d;
    }

    static Drawing Legend(CutModel m, CutPage pg)
    {
        var w = CutView.Window(m, pg); bool Any(List<List<P2>> l) => l.Any(q => Geo.BoundsOf(q).Overlaps(w, -5));
        var d = new Drawing("legjenda"); d.T(V(0, 0), 2.8, "LEGJENDA", Layers.Title, HA.Left, VA.Top, 0, true); double y = -5.5;
        void Row(string text, Action<double> draw) { draw(y); d.T(V(11, y - 1.75), 1.8, text, Layers.Text, HA.Left, VA.Middle); y -= 5; }
        List<P2> Q(double t) => new() { V(0, t - 3.5), V(9, t - 3.5), V(9, t), V(0, t) };
        Row("betoni që pret vija", t => { d.Add(new Hatch(Q(t), Layers.ConcreteFill)); d.Add(new PLine(Q(t), true, Layers.Concrete)); });
        if (pg.On(CutPage.Behind) && m.Back.Count > 0) Row(m.Cut.Depth > 0 ? $"pas vijës, deri {Num.Cm(m.Cut.Depth)} cm" : "pas vijës", t => d.Add(new PLine(Q(t), true, Layers.Thin)));
        if (pg.On(CutPage.Earth) && Any(m.Soil)) Row("toka", t => d.Add(new Hatch(Q(t), Layers.DigFill)));
        if (pg.On(CutPage.Earth) && Any(m.Lean)) Row("betoni i varfër 10 cm", t => { d.Add(new Hatch(Q(t), Layers.LeanFill)); d.Add(new PLine(Q(t), true, Layers.Thin)); });
        return d;
    }

    static SettingOutSheet.Table? Steel(Parts x, CutPage pg)
    {
        if (x.Runs.Count == 0 || !pg.On(CutPage.Table)) return null; var t = new SettingOutSheet.Table { Name = "tabela", Title = "HEKURI NË PRERJE", Head = new[] { "Nr.", "Vendi", "Ø / hapi", "L (cm)" }, W = SettingOutSheet.Widths(9, 56, 21) };
        foreach (var q in x.Runs) t.Add(q.Nr.ToString(), q.Where, q.Spec, q.Len); return t;
    }

    static List<string> Notes(CutPage pg)
    {
        var l = new List<string> { "Kuotat e kateve në metra, përmasat në centimetra.", "Prerja del nga modeli: çdo ndryshim në plan, seksione ose kuota e ndryshon edhe këtë fletë." };
        if (pg.Bars) { l.Add("Hekuri është i njëjtë me fletët K-B, K-K, K-M, K-S dhe K-TH; sasitë numërohen vetëm atje."); l.Add("Shufrat që kalojnë tërthor prerjes janë pika, ato përgjatë saj janë vija."); }
        return l;
    }

    static readonly int[] Whole = { 100, 150, 200, 250 }, Floor = { 50, 75, 100, 150 };

    /// <summary>Një fletë e një prerjeje: shkalla më e madhe që nxë në A1 (pastaj A0), formati më i vogël për atë shkallë.</summary>
    public static Sheet Make(VkProject p, Urim r, ObjectCut c, CutPage pg, Parts x, string? forced = null)
    {
        var text = Notes(pg); var own = SheetOptions.Parse(pg.Format ?? "") ?? SheetOptions.Parse(forced ?? ""); var sheet = new Sheet { Title = x.Title, Key = $"{c.Id}.{pg.Id}", Format = own ?? Formats.A3 }; sheet.Notes.AddRange(text); sheet.Owners.Add($"PRERJA {c.Title}");
        if (x.Model.Pieces.Count == 0 && x.Model.Behind.Count == 0) { sheet.Warnings.Add($"PRERJA {c.Title}: {(c.Error.Length > 0 ? c.Error : "vija nuk pret asnjë element")}."); return sheet; }
        var std = pg.Whole ? Whole : Floor; var scales = pg.Scale > 0 ? new[] { pg.Scale } : std; var key = pg.On(CutPage.Key) ? Place(p, x.Model, pg) : null; var leg = Legend(x.Model, pg); var steel = Steel(x, pg);
        var fmts = Formats.HOR.Concat(Formats.VER).OrderBy(f => f.W * f.H).ThenBy(f => f.Vertical).ToList(); var set = new Dictionary<int, (Parts P, List<Drawing> D)>();
        (Parts P, List<Drawing> D) Set(int k) => set.TryGetValue(k, out var q) ? q : set[k] = x.First(k) is var y ? (y, y.Details.Select((_, i) => Detail(y, pg, i)).ToList()) : default;
        int must = x.Auto ? Math.Min(1, x.Details.Count) : x.Details.Count;
        (SheetFormat F, int Sc, Drawing Body, Drawing Main, int N)? Try(int sc, Func<SheetFormat, bool> ok)
        {
            var main = Main(Set(must).P, pg, sc); bool tall = main.Extents.H > main.Extents.W;
            foreach (var f in own is not null ? new List<SheetFormat> { own } : fmts.Where(ok).OrderBy(f => f.W * f.H).ThenBy(f => f.Vertical != tall).ToList())
            {
                if (!TitleBlock.NotesFit(f, text) || Compose(f, main, Set(must).D, steel, leg, key) is not { } body) continue;
                for (int k = x.Details.Count; k > must; k--) if (Main(Set(k).P, pg, sc) is var m && Compose(f, m, Set(k).D, steel, leg, key) is { } more) return (f, sc, more, m, k);
                return (f, sc, body, main, must);
            }
            return null;
        }
        static double Size(SheetFormat f) => f.W * f.H; static double Full(SheetFormat f, Drawing d) => d.BlockBoxes().Values.Sum(b => b.W * b.H) / (f.Area.W * f.Area.H);
        foreach (var big in own is null ? new[] { false, true } : new[] { true })
            foreach (int sc in scales)
            {
                if (Try(sc, f => big || Size(f) < 841 * 595) is not { } q) continue;
                // një fletë e madhe gjysmë bosh: provohet shkalla tjetër në një fletë më të vogël
                if (own is null && Size(q.F) > 600 * 425 && Full(q.F, q.Body) < 0.5 && Array.IndexOf(scales, sc) is var at && at >= 0 && at + 1 < scales.Length && Try(scales[at + 1], f => Size(f) < Size(q.F) * 0.75) is { } less) q = less;
                x.Shown = Set(q.N).P.Details; sheet.Format = q.F; sheet.Content = q.Body; sheet.Section = new CutPlace(q.Sc, q.Main.Extents.Min); Moved(sheet, pg); sheet.Scales = string.Join(", ", new[] { q.Sc }.Concat(x.Shown.Select(d => d.Scale)).Distinct().Select(k => $"1:{k}")); return sheet;
            }
        // nuk nxë as në formatin e kërkuar: del e plotë dhe thuhet
        int last = scales[^1]; sheet.Format = own ?? Formats.A0; sheet.Content = new Drawing { Blocks = true }; var a = sheet.Format.Area; var mn = Main(x, pg, last); sheet.Content.Add(mn, V(a.MinX, a.MaxY) - V(mn.Extents.MinX, mn.Extents.MaxY)); sheet.Section = new CutPlace(last, mn.Extents.Min); sheet.Scales = $"1:{last}"; sheet.Warnings.Add($"{x.Title}: nuk nxë në {sheet.Format.Name} me shkallë 1:{last}."); return sheet;
    }

    static void Moved(Sheet s, CutPage pg)
    {
        if (pg.Moves is not { Count: > 0 } mv || pg.MovedOn != s.Format.Name) return; var o = new SheetOptions(); foreach (var (k, v) in mv) if (v.Length == 2) o.MoveBlock(s.EditKey, k, v[0], v[1]); o.Apply(s);
    }

    /// <summary>
    /// Fleta e gjallë e një prerjeje, ajo që del te eksporti: me "Optimizo fletët" merret ajo që programi rregulloi në atë format (kur
    /// fleta u bashkua me tjera, del e bashkuara).
    /// </summary>
    public static Sheet? Live(VkProject p, Urim r, PlanNotes notes, ObjectCut c, CutPage pg, Parts x, string code)
    {
        string key = $"{c.Id}.{pg.Id}"; Sheet s;
        if (notes.FitOf("K-PO") is not null && Pipeline.SectionSheets(p, r, new List<string>(), 1, new SheetOptions { Plan = notes }) is { Count: > 0 } all && (all.FirstOrDefault(q => q.Key == key) ?? all.FirstOrDefault(q => q.Atoms?.Contains(key) == true) ?? all.FirstOrDefault(q => q.Key.StartsWith(key))) is { } fit) return fit;
        s = Make(p, r.For(p.Info), c, pg, x); s.Code = code; return s;
    }

    /// <summary>Prerja lart majtas, vendi i prerjes poshtë djathtas, detajet, tabela dhe legjenda në vendet e lira.</summary>
    static Drawing? Compose(SheetFormat f, Drawing main, List<Drawing> details, SettingOutSheet.Table? steel, Drawing legend, Drawing? key)
    {
        var a = f.Area; var e = main.Extents; if (e.W > a.W || e.H > a.H) return null; var d = new Drawing { Blocks = true }; var free = new SheetFit.Free(a);
        void Set(Drawing b, P2 at) { var x = b.Extents; d.Add(b, at - x.Min); free.Take(at, x.W, x.H); }
        bool Put(Drawing b) { var x = b.Extents; if (free.Find(x.W, x.H) is not { } at) return false; Set(b, at); return true; }
        Set(main, V(a.MinX, a.MaxY - e.H));
        if (key is not null) { var k = key.Extents; var at = V(a.MaxX - k.W, a.MinY); if (free.Has(at, k.W, k.H)) Set(key, at); else if (!Put(key)) return null; }
        foreach (var x in details) if (!Put(x)) return null;
        if (steel is not null)
        {
            // tabela e plotë, ose në 2–4 pjesë pranë njëra-tjetrës
            bool ok = false;
            for (int n = 1; n <= 4 && !ok; n++)
            {
                double all = steel.Take(0, 1e9)!.Value.H, h = n == 1 ? 1e9 : all / n + 16; var parts = new List<Drawing>(); int at = 0; while (at < steel.Rows.Count) { if (steel.Take(at, h) is not { } t) break; parts.Add(t.D); at = t.Next; }
                if (at < steel.Rows.Count || parts.Count != n) continue; var trial = free.Copy(); var pos = new List<P2>(); foreach (var t in parts) { var x = t.Extents; if (trial.Find(x.W, x.H) is not { } q) break; pos.Add(q); trial.Take(q, x.W, x.H); }
                if (pos.Count < n) continue; for (int i = 0; i < n; i++) Set(parts[i], pos[i]); ok = true;
            }
            if (!ok) return null;
        }
        return Put(legend) ? d : null;
    }

    public static List<Sheet> All(VkProject p, Urim r, Func<string> next, PlanNotes notes, SheetOptions? opt = null)
    {
        var res = new List<Sheet>(); r = r.For(p.Info); if (!notes.Cuts.Any(c => c.Pages.Count > 0)) return res;
        // "Optimizo" provon disa formate: modeli dhe hekurat e prerjes llogariten një herë
        List<(ObjectCut C, CutPage P, Parts X)> all; if (opt?.Memo is { } memo && memo.TryGetValue(notes, out var had)) all = (List<(ObjectCut, CutPage, Parts)>)had;
        else
        {
            var ds = new Edit.BarDesigns(p, r); var solids = Edit.Solids.Of(p, ds.R, ds.Floors); var names = CutNames.From(p, r, ds.Floors); all = new();
            foreach (var c in notes.Cuts.Where(c => c.Pages.Count > 0)) { var m = CutModel.Of(p, r, c, solids); foreach (var pg in c.Pages) all.Add((c, pg, Prepare(p, r, c, pg, m, names, ds))); }
            if (opt?.Memo is { } keep) keep[notes] = all;
        }
        foreach (var (c, pg, x) in all) { var s = Make(p, r, c, pg, x, opt?.For("K-PO").Format?.Name); s.Code = next(); opt?.Apply(s, p, r); res.Add(s); }
        return res;
    }
}
