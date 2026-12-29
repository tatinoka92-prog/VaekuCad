using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Schedule;

/// <summary>
/// Libri Excel i sasive (Urimi: "pjesën e Excel-it që të bëjë tabelat e hekurit, të betonit etj., çfarë përmban struktura"):
/// përmbledhja, betoni e kallëpi për çdo element dhe kat, tabelat e hekurit si në fletë (me skica), hekuri sipas Ø, plani i
/// prerjes 12 m dhe kontrolli. Shumat janë formula, që të ndjekin çdo ndryshim që bëhet në tabelë.
/// </summary>
public static class QuantityBook
{
    const string Dark = "2F2F2F", Soft = "EDE6DA", Sub = "F5F2EC", Red = "8B0000";
    static readonly XStyle Title = new(Bold: true, Size: 16), Sub1 = new(Size: 10, Color: "666666"), Head = new(Bold: true, Size: 9, Color: "FFFFFF", Fill: Dark, Border: true, Align: HA.Center, Wrap: true),
        Txt = new(Border: true, Wrap: true), Mid = new(Border: true, Align: HA.Center), Int = new("0", Border: true, Align: HA.Center), Dia = new("\"Ø\"0", Border: true, Align: HA.Center),
        N1 = new("#,##0.0", Border: true, Align: HA.Right), N2 = new("#,##0.00", Border: true, Align: HA.Right), N3 = new("0.000", Border: true, Align: HA.Right), N0 = new("#,##0", Border: true, Align: HA.Right),
        Nr = new("0", Bold: true, Color: Red, Border: true, Align: HA.Center), Block = new(Bold: true, Size: 11, Fill: Soft), H2 = new(Bold: true, Size: 12), Note = new(Size: 9, Color: "666666", Italic: true, Wrap: true);
    /// <summary>Zerat si vizë, që të lexohen vetëm vlerat.</summary>
    static readonly XStyle Z2 = N2 with { Fmt = "#,##0.00;-#,##0.00;–" };
    static XStyle Tot(XStyle s) => s with { Bold = true, Fill = Sub };

    /// <summary>Grupet e hekurit dhe të betonit që i përkasin një skede të dritares së armimit.</summary>
    public static string[] GroupsOf(string component) => component switch
    {
        Components.Columns => new[] { Quantities.Columns },
        Components.Walls or Components.Cores or Components.BasementWalls => new[] { Quantities.Walls },
        Components.Beams => new[] { Quantities.Beams },
        Components.Slabs => new[] { Quantities.Slabs, Quantities.Joists },
        Components.Foundations => new[] { Quantities.Raft },
        Components.Stairs => new[] { Quantities.Stairs },
        Components.Ramps => new[] { Quantities.Ramps },
        Components.Pools => new[] { Quantities.Pools },
        _ => Quantities.Order,
    };

    /// <param name="p">Projekti i armuar (<see cref="Pipeline.Detail"/>).</param>
    /// <param name="checks">Rezultatet e kontrollit; null = pa fletën KONTROLLI.</param>
    /// <param name="groups">Vetëm këto grupe; null = gjithë struktura.</param>
    public static Xlsx Build(VkProject p, Urim r, List<string> log, IReadOnlyList<ElementCheck>? checks = null, IReadOnlyCollection<string>? groups = null)
    {
        bool Want(string g) => groups is null || groups.Contains(g);
        var conc = ConcreteTakeoff.Of(p, r).Where(c => Want(c.Group)).ToList();
        var steel = Quantities.All(p, r, log, asSheets: true).Where(q => Want(q.Group)).ToList();
        var order = Quantities.Order.Where(g => conc.Any(c => c.Group == g) || steel.Any(q => q.Group == g)).ToList();
        string obj = p.Info.Object.Length > 0 ? p.Info.Object : p.Info.Name;
        var x = new Xlsx { Title = $"Tabelat e sasive – {obj}" };

        var sum = x.Add("PËRMBLEDHJA", 52, 26, 26, 28, 24, 30);
        var con = Concrete(x, conc, order, out int c0, out int c1);
        if (groups is null) Floors(x, conc, order, con, c0, c1);
        var bars = order.Where(g => steel.Any(q => q.Group == g)).Select(g => Steel(x, g, steel.Where(q => q.Group == g).ToList(), p, r)).ToList();
        var dias = steel.SelectMany(q => q.Sched.Rows.Where(b => b.Total > 0).Select(b => b.Dia)).Distinct().OrderBy(d => d).ToList();
        List<CutPlan>? plans = null;
        if (steel.Count > 0)
            try { plans = Cutting.Optimize(Quantities.Pieces(Quantities.All(p, r, null).Where(q => Want(q.Group))), r.For(p.Info).StockLength); }
            catch (Exception ex) { log.Add("KUJDES: plani i prerjes nuk doli në Excel: " + ex.Message); }
        if (plans is { Count: > 0 }) Cut(x, plans);
        if (checks is { Count: > 0 }) Checks(x, checks, groups);

        // ---- përmbledhja ----
        int y = 1;
        sum.Set(y, 1, "TABELAT E SASIVE", Title); sum.Height(y++, 9);
        foreach (var (k, v) in new[] { ("Objekti", obj), ("Investitori", p.Info.Investor), ("Vendndodhja", p.Info.Location), ("Materialet", $"betoni {ConcreteClass.KindText(p.Info, p.Elements)}, çeliku {p.Info.Steel}"), ("Data", DateTime.Now.ToString("dd.MM.yyyy")) })
            if (v.Trim(' ', '-', '–', '—').Length > 0) { sum.Set(y, 1, k, Sub1); sum.Set(y, 2, v, new XStyle()); y++; }
        y++;
        sum.Row(y++, 1, Head, "Elementet", "Betoni (m³)", "Kallëpi (m²)", "Hekuri (kg)", "kg/m³", "Pjesa e hekurit (%)");
        int g0 = y, gT = g0 + order.Count;
        bool Main(ConcreteItem c) => c.What != ConcreteTakeoff.Lean;
        double kgAll = steel.Sum(q => q.Sched.TotalWeight), vAll = conc.Where(Main).Sum(c => c.Volume), fAll = conc.Sum(c => c.Formwork);
        string Rng(string col) => $"{con.Ref}${col}${c0}:${col}${c1}";
        foreach (var g in order)
        {
            double v = conc.Where(c => c.Group == g && Main(c)).Sum(c => c.Volume), f = conc.Where(c => c.Group == g).Sum(c => c.Formwork), kg = steel.Where(q => q.Group == g).Sum(q => q.Sched.TotalWeight);
            sum.Set(y, 1, g, Txt);
            sum.Calc(y, 2, $"SUMIFS({Rng("J")},{Rng("A")},$A{y},{Rng("B")},\"<>{ConcreteTakeoff.Lean}\")", v, N2);
            sum.Calc(y, 3, $"SUMIFS({Rng("K")},{Rng("A")},$A{y})", f, N1);
            if (bars.FirstOrDefault(b => b.Group == g) is { S: { } bs } bg) sum.Calc(y, 4, $"{bs.Ref}$K${bg.Total}", kg, N0); else sum.Set(y, 4, null, N0);
            sum.Calc(y, 5, $"IF(B{y}>0,D{y}/B{y},\"\")", v > 0 ? kg / v : 0, N0);
            sum.Calc(y, 6, $"IF(D${gT}>0,100*D{y}/D${gT},0)", kgAll > 0 ? 100 * kg / kgAll : 0, N1);
            y++;
        }
        sum.Set(y, 1, "GJITHSEJ", Tot(Txt));
        sum.Calc(y, 2, $"SUM(B{g0}:B{y - 1})", vAll, Tot(N2)); sum.Calc(y, 3, $"SUM(C{g0}:C{y - 1})", fAll, Tot(N1)); sum.Calc(y, 4, $"SUM(D{g0}:D{y - 1})", kgAll, Tot(N0));
        sum.Calc(y, 5, $"IF(B{y}>0,D{y}/B{y},\"\")", vAll > 0 ? kgAll / vAll : 0, Tot(N0)); sum.Set(y, 6, null, Tot(N1));
        y += 2;

        sum.Set(y++, 1, "Betoni sipas klasës", H2);
        sum.Row(y++, 1, Head, "Klasa", "Betoni (m³)");
        foreach (var g in conc.GroupBy(c => (c.Class, Lean: !Main(c))).OrderBy(g => g.Key.Lean).ThenBy(g => g.Key.Class, NaturalComparer.Instance))
        {
            sum.Set(y, 1, g.Key.Class + (g.Key.Lean ? " (beton i varfër nën themele)" : ""), Txt);
            sum.Calc(y, 2, $"SUMIFS({Rng("J")},{Rng("F")},\"{g.Key.Class}\",{Rng("B")},\"{(g.Key.Lean ? "" : "<>")}{ConcreteTakeoff.Lean}\")", g.Sum(c => c.Volume), N2);
            y++;
        }
        foreach (var b in Blocks(p, r, Want))
        { sum.Set(y, 1, $"{b.What} {b.Size} te travetat, {b.Count} copë", Txt); sum.Set(y, 2, b.Volume, N2); y++; }
        y++;

        if (dias.Count > 0)
        {
            sum.Set(y++, 1, "Hekuri sipas diametrit", H2);
            sum.Row(y++, 1, Head, "Diametri", "Gjatësia (m)", "kg/m", "Hekuri (kg)", "Shufra 12 m", "Firo e vërtetë (%)");
            int d0 = y;
            foreach (var d in dias)
            {
                var rows = steel.SelectMany(q => q.Sched.Rows).Where(b => b.Dia == d).ToList(); var pl = plans?.FirstOrDefault(q => q.Dia == d);
                string S(string col) => string.Join("+", bars.Select(b => $"SUMIFS({b.S.Ref}${col}${b.First}:${col}${b.Total - 1},{b.S.Ref}$D${b.First}:$D${b.Total - 1},$A{y})"));
                sum.Set(y, 1, d, Dia with { Align = HA.Left }); sum.Calc(y, 2, S("I"), rows.Sum(b => b.TotalM), N1); sum.Set(y, 3, Urim.KgPerM(d), N3);
                sum.Calc(y, 4, S("K"), rows.Sum(b => b.Weight), N0);
                sum.Set(y, 5, pl is null ? null : pl.Bars, Int); sum.Set(y, 6, pl is null || pl.Bars == 0 ? null : pl.ScrapPct(1000), N1);
                y++;
            }
            sum.Set(y, 1, "GJITHSEJ", Tot(Txt)); sum.Calc(y, 2, $"SUM(B{d0}:B{y - 1})", steel.Sum(q => q.Sched.Rows.Sum(b => b.TotalM)), Tot(N1)); sum.Set(y, 3, null, Tot(N3));
            sum.Calc(y, 4, $"SUM(D{d0}:D{y - 1})", kgAll, Tot(N0)); sum.Calc(y, 5, $"SUM(E{d0}:E{y - 1})", plans?.Sum(q => q.Bars) ?? 0, Tot(Int)); sum.Set(y, 6, null, Tot(N1));
            y += 2;
        }
        foreach (var t in new[]
        {
            "Betoni llogaritet nga modeli 3D pa dyfishime: te kryqëzimet e merr themeli, pastaj kolona, muri, trau dhe në fund soleta. Hapjet janë zbritur.",
            "Kallëpi është sipërfaqja e betonit që nuk prek beton tjetër: anët kudo, fundi te trarët, soletat dhe shkallët; pa fundin e themeleve dhe pa pilotat.",
            $"Betoni i varfër: {Num.Cm(ConcreteTakeoff.LeanT)} cm nën themele, {Num.Cm(ConcreteTakeoff.LeanOut)} cm jashtë në çdo anë.",
            "Hekuri është ai i tabelave të fletëve (me mbivendosjet). Firoja e vërtetë = mbetjet nën 1 m nga shufrat 12 m; nuk përfshihet te kg.",
        })
        { sum.Set(y, 1, t, Note); sum.Merge(y, 1, y, 6); sum.Height(y++, 9); }
        sum.Landscape = false;
        return x;
    }

    /// <summary>BETONI: një rresht për çdo markë dhe kat.</summary>
    static Xlsx.Sheet Concrete(Xlsx x, List<ConcreteItem> conc, List<string> order, out int first, out int last)
    {
        var s = x.Add("BETONI", 26, 34, 40, 34, 24, 20, 16, 22, 18, 24, 24);
        s.Set(1, 1, "TABELA E BETONIT DHE KALLËPIT", Title); s.Height(1, 9);
        s.Set(2, 1, "Një rresht për çdo tip në çdo kat. Filtri te koka zgjedh grupin, katin ose klasën.", Sub1);
        s.Row(4, 1, Head, "Grupi", "Elementi", "Marka", "Kati", "Seksioni (cm)", "Klasa", "Copë", "Madhësia", "Njësia", "Betoni (m³)", "Kallëpi (m²)");
        s.Freeze = 4; s.Height(4, 8);
        int y = first = 5;
        foreach (var g in conc.GroupBy(c => (c.Group, c.What, c.Mark, c.Level, c.LevelZ, c.Section, c.Class, c.Unit))
                              .OrderBy(g => order.IndexOf(g.Key.Group)).ThenBy(g => g.Key.What == ConcreteTakeoff.Lean).ThenBy(g => g.Key.LevelZ).ThenBy(g => g.Key.What).ThenBy(g => g.Key.Mark, NaturalComparer.Instance))
        {
            s.Row(y, 1, Txt, g.Key.Group, g.Key.What, g.Key.Mark, g.Key.Level); s.Row(y, 5, Mid, g.Key.Section, g.Key.Class);
            s.Set(y, 7, g.Count(), Int); s.Set(y, 8, g.Sum(c => c.Size), g.Key.Unit == "ngritje" ? N0 : N2); s.Set(y, 9, g.Key.Unit, Mid); s.Set(y, 10, g.Sum(c => c.Volume), N2); s.Set(y, 11, g.Sum(c => c.Formwork), N1);
            y++;
        }
        last = Math.Max(first, y - 1);
        s.Filter = $"A4:K{last}";
        s.Set(y, 1, "GJITHSEJ (rreshtat e dukshëm)", Tot(Txt)); for (int c = 2; c <= 9; c++) s.Set(y, c, null, Tot(Txt));
        s.Calc(y, 10, $"SUBTOTAL(109,J{first}:J{last})", conc.Sum(c => c.Volume), Tot(N2)); s.Calc(y, 11, $"SUBTOTAL(109,K{first}:K{last})", conc.Sum(c => c.Formwork), Tot(N1));
        return s;
    }

    /// <summary>BETONI – KATET: m³ për çdo kat dhe grup.</summary>
    static void Floors(Xlsx x, List<ConcreteItem> conc, List<string> order, Xlsx.Sheet con, int c0, int c1)
    {
        var gs = order.Where(g => conc.Any(c => c.Group == g)).ToList();
        var s = x.Add("BETONI SIPAS KATEVE", new[] { 40.0, 20 }.Concat(gs.Select(_ => 24.0)).Append(26).ToArray());
        s.Set(1, 1, "BETONI SIPAS KATEVE (m³)", Title); s.Height(1, 9);
        s.Set(2, 1, "Soletat dhe trarët te kati që mbajnë; kolonat dhe muret te kati ku nisin. Me betonin e varfër te themeli.", Sub1);
        s.Row(4, 1, Head, new object?[] { "Kati", "Kuota (m)" }.Concat(gs).Append("Gjithsej").ToArray()); s.Freeze = 4;
        int y = 5, n = gs.Count; string R(string c) => $"{con.Ref}${c}${c0}:${c}${c1}";
        foreach (var l in conc.GroupBy(c => (c.Level, c.LevelZ)).OrderBy(g => g.Key.LevelZ))
        {
            s.Set(y, 1, l.Key.Level, Txt); s.Set(y, 2, Num.Level(l.Key.LevelZ), Mid);
            for (int i = 0; i < n; i++) s.Calc(y, 3 + i, $"SUMIFS({R("J")},{R("D")},$A{y},{R("A")},{Xlsx.Col(3 + i)}$4)", l.Where(c => c.Group == gs[i]).Sum(c => c.Volume), Z2);
            s.Calc(y, 3 + n, $"SUM(C{y}:{Xlsx.Col(2 + n)}{y})", l.Sum(c => c.Volume), Tot(N2)); y++;
        }
        s.Set(y, 1, "GJITHSEJ", Tot(Txt)); s.Set(y, 2, null, Tot(Mid));
        for (int i = 0; i <= n; i++) { string c = Xlsx.Col(3 + i); s.Calc(y, 3 + i, $"SUM({c}5:{c}{y - 1})", i < n ? conc.Where(q => q.Group == gs[i]).Sum(q => q.Volume) : conc.Sum(q => q.Volume), Tot(N2)); }
    }

    /// <summary>Tabela e hekurit e një grupi: një bllok për çdo element, si TABELA E HEKURIT në fletë.</summary>
    static (string Group, Xlsx.Sheet S, int First, int Total) Steel(Xlsx x, string group, List<QuantityPart> parts, VkProject p, Urim r)
    {
        var s = x.Add("HEKURI " + group.ToUpperInvariant(), 13, 60, 30, 14, 18, 20, 18, 20, 24, 18, 24, 44);
        s.Set(1, 1, $"TABELA E HEKURIT: {group.ToUpperInvariant()}", Title); s.Height(1, 9);
        s.Set(2, 1, $"Çeliku {p.Info.Steel}. Pozicionet, skicat dhe gjatësitë si në fletët.", Sub1);
        s.Row(4, 1, Head, "Nr", "Skica (cm)", "Forma", "Ø", "L (cm)", "Copë / element", "Elemente", "Copë gjithsej", "L gjithsej (m)", "kg/m", "Pesha (kg)", "Shënim");
        s.Height(4, 9); s.Freeze = 4;
        var info = new Dictionary<string, ComponentItem>();
        foreach (var k in ComponentKinds.All.Select(k => k.Key).Where(k => GroupsOf(k).Length < 9 && GroupsOf(k).Contains(group) && ComponentKinds.Get(k).Has(p)))
            try { foreach (var it in Components.List(p, r, k)) info.TryAdd(it.Mark, it); } catch (Exception) { }
        int y = 5, first = y;
        double page = s.PageRows, used = 0;   // blloku i një elementi nuk ndahet në dy faqe kur ka vend te një e vetme
        foreach (var q in parts.OrderBy(q => q.Mark.StartsWith("S ") || q.Mark.StartsWith("RAD") ? 0 : 1).ThenBy(q => q.Mark.StartsWith("S ") ? "" : q.Mark, NaturalComparer.Instance))
        {
            string t = q.Title.Length > 0 ? q.Title : q.Mark;
            if (q.Title.Length == 0 && info.TryGetValue(q.Mark, out var it))
                t = string.Join("  ·  ", new[] { it.Mark, it.Section, it.Copies > 1 ? $"{it.Copies} copë" : "", it.Axes.Count is > 0 and <= 12 ? string.Join(", ", it.Axes) : "" }.Where(v => v.Length > 0));
            var pics = q.Sched.Rows.Where(b => b.Total > 0).Select(b => (B: b, P: Picture(b))).ToList();
            double H(int n) => 7 + pics.Take(n).Sum(v => RowMm(v.P)) + (n >= pics.Count ? 5.3 : 0);
            double all = H(pics.Count);
            if (used > 0 && used + (all <= page ? all : H(3)) > page) { s.BreakBefore(y); used = 0; }
            for (used += all + 5.3; used > page; used -= page) { }
            if (all > 0.88 * page && used < 0.12 * page) used = page;   // sa një faqe e plotë: tjetri nis gjithsesi në faqe të re
            for (int c = 2; c <= 12; c++) s.Set(y, c, null, Block);
            s.Set(y, 1, t, Block); s.Height(y++, 7);
            int b0 = y;
            foreach (var (b, pic) in pics)
            {
                var (sketch, box, shape) = pic;
                s.Set(y, 1, b.Nr, Nr); s.Set(y, 2, null, Txt); s.Set(y, 3, shape, Mid with { Wrap = true });
                s.Set(y, 4, b.Dia, Dia); s.Set(y, 5, b.LengthMm / 10, new XStyle("0.#", Border: true, Align: HA.Center)); s.Set(y, 6, b.PerElement, Int); s.Set(y, 7, b.Elements, Int);
                s.Calc(y, 8, $"F{y}*G{y}", b.Total, Int); s.Calc(y, 9, $"H{y}*E{y}/100", b.TotalM, N2); s.Set(y, 10, Urim.KgPerM(b.Dia), N3); s.Calc(y, 11, $"I{y}*J{y}", b.Weight, N1);
                s.Set(y, 12, string.Join(", ", new[] { b.Note, b.Code.Length > 0 && b.Code != "99" ? "BS 8666: " + b.Code : "" }.Where(v => v.Length > 0)), Txt with { Size = 9 });
                if (sketch is not null) s.Draw(y, 2, sketch, box);
                s.Height(y++, RowMm(pic));
            }
            s.Set(y, 1, "Σ", Tot(Mid)); s.Set(y, 2, q.Title.Length > 0 ? "Gjithsej" : "Gjithsej " + q.Mark, Tot(Txt)); for (int c = 3; c <= 12; c++) s.Set(y, c, null, Tot(Txt));
            s.Calc(y, 8, $"SUM(H{b0}:H{y - 1})", q.Sched.Rows.Sum(b => b.Total), Tot(Int)); s.Calc(y, 9, $"SUM(I{b0}:I{y - 1})", q.Sched.Rows.Sum(b => b.TotalM), Tot(N2)); s.Calc(y, 11, $"SUM(K{b0}:K{y - 1})", q.Sched.TotalWeight, Tot(N1));
            s.Height(y + 1, 5.3); y += 2;
        }
        int total = y;
        var big = new XStyle("#,##0", Bold: true, Size: 11, Color: "FFFFFF", Fill: Dark, Border: true, Align: HA.Right);
        for (int c = 1; c <= 12; c++) s.Set(y, c, null, big);
        s.Set(y, 1, $"GJITHSEJ {group.ToUpperInvariant()}", big with { Align = HA.Left }); s.Merge(y, 1, y, 8);
        s.Calc(y, 9, $"SUMIFS(I{first}:I{y - 1},A{first}:A{y - 1},\"Σ\")", parts.Sum(q => q.Sched.Rows.Sum(b => b.TotalM)), big); s.Calc(y, 11, $"SUMIFS(K{first}:K{y - 1},A{first}:A{y - 1},\"Σ\")", parts.Sum(q => q.Sched.TotalWeight), big);
        s.Height(y, 8);
        return (group, s, first, total);
    }

    static double RowMm((Drawing.Drawing? D, Box Cell, string Shape) p) => p.D is null ? 6 : p.Cell.H * 1.3;

    /// <summary>Skica e fletës në mes të qelizës; emri i formës ("stafë e mbyllur") shkon te kolona e vet.</summary>
    static (Drawing.Drawing? D, Box Cell, string Shape) Picture(BarRow b)
    {
        bool st = b.Role == BarRole.Stirrup || b.Shape is "C" or "lak";
        string shape = b.Shape == "kthese" ? "me kthesë" : b.Shape == "hark" ? "me hark" : b.Shape;
        if (b.Sketch.Count < 2) return (null, default, shape);
        var cell = new Box(0, 0, 40, st ? 12.5 : b.Sketch.Count == 2 ? 6 : 9.5); var inner = new Box(2, st ? 1.4 : 1.8, 38, st ? 10 : 6.9);
        var d = new Drawing.Drawing("skica");
        Drawing.Blocks.DrawSketch(d, b with { Note = "" }, inner);
        if (st)
            foreach (var t in d.Items.OfType<Text>().Where(t => t.Ha == HA.Right && Math.Abs(t.At.X - inner.MaxX) < 0.01 && t.S.Any(char.IsLetter)).ToList()) { shape = t.S; d.Items.Remove(t); }
        if (d.Items.Count == 0) return (null, default, shape);
        var bb = d.Extents; var c = bb.Center;
        return (d, new Box(c.X - cell.W / 2, c.Y - cell.H / 2, c.X + cell.W / 2, c.Y + cell.H / 2), shape);
    }

    /// <summary>PRERJA 12 m: si priten shufrat e tregut.</summary>
    static void Cut(Xlsx x, List<CutPlan> plans)
    {
        var s = x.Add("PRERJA 12 m", 16, 22, 120, 26, 26);
        s.Set(1, 1, "PLANI I PRERJES NGA SHUFRAT 12 m", Title); s.Height(1, 9);
        s.Set(2, 1, "Çdo rresht: sa shufra 12 m priten njësoj dhe në çfarë copash (m). Etiketat e plota janë te fletët K-PR.", Sub1);
        s.Row(4, 1, Head, "Ø", "Shufra 12 m", "Prerja (m)", "Mbetja (cm)", "Mbetja gjithsej (m)"); s.Freeze = 4;
        int y = 5;
        foreach (var pl in plans.OrderBy(q => q.Dia))
        {
            if (pl.Patterns.Count == 0 && pl.Coil.Count == 0) continue;
            for (int c = 1; c <= 5; c++) s.Set(y, c, null, Block);
            s.Set(y, 1, $"Ø{Num.F(pl.Dia)}: {pl.Bars} shufra, {Num.F(pl.BoughtKg, "0")} kg; firo e vërtetë {Num.F(pl.ScrapPct(1000), "0.0")}%{(pl.CoilM > 0 ? $"; {Num.F(pl.CoilM, "0")} m nga rrotulla" : "")}", Block); y++;
            foreach (var pt in pl.Patterns.GroupBy(t => t.Text).Select(g => (Text: g.Key, Reps: g.Sum(t => t.Reps), Left: pl.Stock - g.First().Used)).OrderByDescending(t => t.Reps))
            {
                s.Set(y, 1, pl.Dia, Dia); s.Set(y, 2, pt.Reps, Int); s.Set(y, 3, pt.Text, Txt); s.Set(y, 4, Math.Max(0, pt.Left) / 10, N1); s.Calc(y, 5, $"B{y}*D{y}/100", pt.Reps * Math.Max(0, pt.Left) / 1000, N2); y++;
            }
        }
    }

    static void Checks(Xlsx x, IReadOnlyList<ElementCheck> checks, IReadOnlyCollection<string>? groups)
    {
        static string G(ElementCheck c) => c.Cat switch { Cat.Column => Quantities.Columns, Cat.Beam => Quantities.Beams, Cat.Wall => Quantities.Walls, Cat.Foundation => Quantities.Raft, Cat.Slab => Quantities.Slabs, Cat.Stair => Quantities.Stairs, _ => "" };
        var list = checks.Where(c => groups is null || groups.Contains(G(c))).ToList();
        if (list.Count == 0) return;
        var s = x.Add("KONTROLLI", 30, 34, 34, 30, 28, 62, 62, 28);
        s.Set(1, 1, "KONTROLLI I ARMIMIT (EC2 / EC8)", Title); s.Height(1, 9);
        s.Set(2, 1, $"{list.Count(c => c.Status == Status.Ok)} kalojnë, {list.Count(c => c.Status == Status.Fail)} nuk kalojnë, {list.Count(c => c.Status == Status.NoRebar)} pa armim.", Sub1);
        s.Row(4, 1, Head, "Lloji", "Marka", "Vendi", "Kati", "Seksioni", "Armimi", "Kërkesa", "Gjendja"); s.Freeze = 4;
        int y = 5;
        foreach (var c in list)
        {
            s.Row(y, 1, Txt, c.CatName, c.Mark, c.Where, c.Level, c.Section, c.Provided, c.Need);
            s.Set(y, 8, c.Verdict, Mid with { Bold = true, Color = c.Status == Status.Ok ? "2E7D32" : c.Status == Status.Fail ? "C62828" : "B26A00" }); y++;
        }
        s.Filter = $"A4:H{y - 1}";
    }

    /// <summary>Blloqet mbushëse të travetave (polisterol ose tullë).</summary>
    static IEnumerable<(string What, string Size, int Count, double Volume)> Blocks(VkProject p, Urim r, Func<string, bool> want)
    {
        if (!want(Quantities.Joists) || !p.Elements.Any(JoistDesign.IsJoistSlab)) return Array.Empty<(string, string, int, double)>();
        var q = new List<(string What, string Size, double V)>();
        foreach (var s in Solids.Of(p, r).Where(s => JoistDesign.IsJoistSlab(s.E) && s.Parts.Count == 2))
        {
            var jr = r.For(p.Info).WithJoist(s.E.Joist);
            foreach (var h in s.Parts[1].Holes.Skip(s.Parts[0].Holes.Count))
            {
                q.Add((jr.JoistBrick ? "Blloqe tulle" : "Blloqe polisteroli", BlockSize(h, jr.JoistBlock, s.Parts[1].Depth), Math.Abs(Geo.Area(h)) * s.Parts[1].Depth / 1e9));
            }
        }
        return q.GroupBy(b => (b.What, b.Size)).Select(g => (g.Key.What, g.Key.Size, g.Count(), g.Sum(b => b.V))).ToList();
    }

    /// <summary>Përmasat e një blloku në drejtimin e vet; ai i prerë te trau i pjerrët ose te skaji numërohet më vete, me emrin e bllokut të plotë.</summary>
    internal static string BlockSize(IReadOnlyList<P2> h, double full, double depth)
    {
        var e = Enumerable.Range(0, h.Count).Select(i => h[(i + 1) % h.Count] - h[i]).ToList();
        bool rect = h.Count == 4 && Math.Abs(e[0].Unit.Dot(e[1].Unit)) < 0.01 && Math.Abs(e[0].Len - e[2].Len) < 2 && Math.Abs(e[1].Len - e[3].Len) < 2;
        double lo = rect ? Math.Min(e[0].Len, e[1].Len) : 0, hi = rect ? Math.Max(e[0].Len, e[1].Len) : 0;
        if (rect && hi > 2.5 * lo) return $"{Num.Cm(lo)}x{Num.Cm(depth)} cm (shirita)";
        // kolona e parë e bllokut: ana sipas X-it, si më parë
        if (rect && Math.Abs(lo - full) < 5) return $"{Num.Cm(Math.Abs(e[0].X) >= Math.Abs(e[0].Y) ? e[0].Len : e[1].Len)}x{Num.Cm(Math.Abs(e[0].X) >= Math.Abs(e[0].Y) ? e[1].Len : e[0].Len)}x{Num.Cm(depth)} cm";
        return $"të prera (nga {Num.Cm(full)}x{Num.Cm(depth)} cm)";
    }
}
