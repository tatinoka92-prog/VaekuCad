using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Hapi 3 i modulit "Modeli" (faqja "Ngarkesat" e PDF-së): galeria e llojeve majtas, fusha e zgjedhur me përdorimin dhe vlerat, muret
/// ndarëse, shumat e katit dhe kontrolli. Çdo vlerë zbatohet me Enter dhe zbrapset me Ctrl+Z.
/// </summary>
public sealed partial class PlanWindow
{
    static readonly (LoadMode M, string Name, string Id, string Tip)[] LoadModes =
    {
        (LoadMode.Field, "Sipas dhomave", "ngarkesaFusha", "Kliko fushat mes trarëve; Shift: disa njëherësh"), (LoadMode.Zone, "Zonë", "ngarkesaZona", "Një pjesë e soletës: kulmet me radhë, Enter e mbyll"),
        (LoadMode.Wall, "Mur ndarës", "ngarkesaMuri", "Dy pika: trashësia dhe lartësia japin kN/m"), (LoadMode.Line, "Në vijë", "ngarkesaVija", "Dy pika: kN/m që shkruan ti"), (LoadMode.Point, "Në pikë", "ngarkesaPika", "Një klik: kN"),
    };

    static string Kn(double v) => Num.F(v, "0.0#");
    static string Kn0(double v) => v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');

    void LoadGallery(ref string title, ref string sizesTitle, Action<string, string, string?, bool, Action, string> add, Action<string, bool, Action> size, Action<(string, string, string, bool, Action, string)> key)
    {
        title = "LLOJET E NGARKESAVE"; bool glass = _ed.NewWall == "xham"; var m = _ed.LoadMode;
        add("g-ngk-siperfaqe", "Mbi sipërfaqe", "llojiSiperfaqe", m == LoadMode.Field, () => _ed.LoadMode = LoadMode.Field, "Përdorimi i fushës: shtresat dhe e përkohshmja, kN/m²"); add("g-ngk-zone", "Zonë", "llojiZone", m == LoadMode.Zone, () => _ed.LoadMode = LoadMode.Zone, "Pjesë e soletës me përdorim tjetër");
        add("g-ngk-mur", "Mur ndarës", "llojiMur", m == LoadMode.Wall && !glass, () => { if (glass) _ed.NewWall = "tullë 12"; _ed.LoadMode = LoadMode.Wall; }, "Tullë, bllok ose kartongips: bëhet kN/m"); add("g-ngk-fasada", "Fasada", "llojiFasada", m == LoadMode.Wall && glass, () => { _ed.NewWall = "xham"; _ed.LoadMode = LoadMode.Wall; }, "Fasadë xhami mbi traun e skajit");
        add("g-ngk-vije", "Në vijë", "llojiVije", m == LoadMode.Line, () => _ed.LoadMode = LoadMode.Line, "Parapet, tubacion, çdo kN/m"); add("g-ngk-pike", "Në pikë", "llojiPike", m == LoadMode.Point, () => _ed.LoadMode = LoadMode.Point, "Bojler, rezervuar, këmbë metalike: kN");
        key(("k-ngarkese", "Muri → kN/m", "Vizato murin me dy pika:\npesha del nga lloji dhe lartësia.", m == LoadMode.Wall, () => _ed.LoadMode = m == LoadMode.Wall ? LoadMode.Field : LoadMode.Wall, "ngarkesaKarta"));
        if (m == LoadMode.Wall) { sizesTitle = "MURET E MIA (kN/m² faqe)"; foreach (var w in Loads.Walls) size($"{w.Key} {Kn(w.Kn(_s.Rules, w.T))}", _ed.NewWall == w.Key, () => _ed.NewWall = w.Key); return; }
        if (m is LoadMode.Line or LoadMode.Point) return;
        sizesTitle = "VLERAT E MIA (Q, kN/m²)"; var now = m == LoadMode.Zone ? new HashSet<string> { _ed.NewZone } : _ed.SelFields.Select(f => f.Use.Key).ToHashSet();
        foreach (var k in new[] { "banim", "ballkon", "zyrë", "dyqan", "garazh", "magazinë", "palestër", "çati" }) { var u = Loads.Use(k); size($"{u.Key} {Kn(u.Of(_s.Rules))}", now.Count == 1 && now.Contains(k), () => { if (_ed.LoadMode == LoadMode.Zone) _ed.NewZone = k; else if (!_ed.SetUse(k)) Say(_ed.Message); }); }
    }

    string LoadState() => $"ngarkesa|{_ed.LoadMode}|{string.Join(";", _ed.SelFields.Select(f => f.Where + f.At))}|{_ed.SelLoad?.Id}|{_ed.LoadFor}|{_ed.LoadMap}|{_ed.Busy}|{_s.Version}|{_level.Id}";

    void LoadsPanel()
    {
        Head("Ngarkesat e katit", _level.Name); void Set(Action f) { f(); ToolsRow(); RefreshRight(); Prompt(); _cv.InvalidateVisual(); }
        if (_ed.LoadsNow is not { } p || p.Fields.Count == 0) { Card("Ky kat nuk ka soletë").Children.Add(Hint("Vizato soletën te hapi 2: ngarkesat vendosen mbi fushat e saj.")); return; }
        if (_ed.SelLoad is { } l) ItemCard(p, l, Set); else if (_ed.LoadMode != LoadMode.Field) NewLoadCard(Set); else FieldCard(p, Set);
        SumCard(p); LoadChecks(p);
        var a = Card("Ku shkojnë"); a.Children.Add(Hint("Armimi i soletave dhe i travetave i merr nga këtu. Edhe N i kolonave dhe i mureve, kur nuk ka forca nga MIDAS. Kati tip armohet me katin më të ngarkuar."));
    }

    TextBox KnBox(string id, double v, Action<double> set, double max = 100) => Txt(id, Kn(v), 62, s => { if (!Read(s, out var x) || x < 0 || x > max) { Say($"Shkruaj një numër nga 0 deri {max:0}"); return false; } set(x); return true; });

    ComboBox Pick(string id, IEnumerable<(string Key, string Name)> all, string now, Action<string> set)
    {
        var l = all.ToList(); var cb = Ui.Combo(200); cb.Height = 26; cb.Margin = new Thickness(0); cb.HorizontalAlignment = HorizontalAlignment.Stretch; cb.Width = double.NaN; foreach (var x in l) cb.Items.Add(x.Name); cb.SelectedIndex = l.FindIndex(x => x.Key == now); AutomationProperties.SetAutomationId(cb, id);
        int was = cb.SelectedIndex; cb.SelectionChanged += (_, _) => { int i = cb.SelectedIndex; if (i < 0 || i == was) return; was = i; Guard("NGARKESA", () => { set(l[i].Key); _cv.Focus(); }); }; return cb;
    }

    static IEnumerable<(string, string)> UseNames() => Loads.Uses.Select(u => (u.Key, u.Name));

    /// <summary>"Vlen për": ky kat, katet e njëjta ose të gjitha pa tarracën.</summary>
    void ScopeRow(StackPanel c, Action<Action> set)
    {
        var l = new List<(string, string, bool, Action)>(); void S(LoadScope s, string text, string id) => l.Add((text, id, _ed.LoadFor == s, () => set(() => _ed.LoadFor = s)));
        S(LoadScope.Here, "vetëm " + _level.Name, "ngarkesaKetu"); if (_ed.Floor is { Levels.Count: > 1 }) S(LoadScope.Same, _ed.LoadScopeText(LoadScope.Same), "ngarkesaTip"); else if (_ed.LoadFor == LoadScope.Same) l[0] = (l[0].Item1, l[0].Item2, true, l[0].Item4);
        if (_ed.LoadLevels(LoadScope.All).Count > 1) S(LoadScope.All, "gjithë katet", "ngarkesaGjitha"); c.Children.Add(Ui.Row("Vlen për", Chips(l.ToArray()), null, 78));
    }

    void FieldCard(LoadPlan p, Action<Action> set)
    {
        var sel = _ed.SelFields;
        if (sel.Count == 0)
        {
            var c0 = Card("Fushat", $"{p.Fields.Count} · {Kn0(p.Area)} m²"); c0.Children.Add(Hint("Kliko një fushë në plan për ta ndryshuar; Shift ose një dritare me maus për disa njëherësh."));
            // legjenda: përdorimet e katit me ngjyrën dhe sipërfaqen; klikimi i zgjedh të gjitha
            foreach (var g in p.Fields.GroupBy(f => f.Use.Key).OrderByDescending(g => g.Sum(f => f.Gross)))
            {
                var u = g.First().Use; var row = new DockPanel { Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 4, 0, 0), ToolTip = "Zgjidhi të gjitha" }; var dot = new Border { Width = 15, Height = 15, CornerRadius = new CornerRadius(3), Background = Ui.B(PlanCanvas.UseColor(u.Key)), BorderBrush = Ui.B(Color.FromRgb(170, 170, 170)), BorderThickness = new Thickness(1), Margin = new Thickness(0, 1, 8, 0) };
                DockPanel.SetDock(dot, Dock.Left); row.Children.Add(dot); var qs = g.Select(f => Kn(f.Q)).Distinct().ToList(); var r = Ui.T($"Q {(qs.Count == 1 ? qs[0] : "…")} · {Kn0(g.Sum(f => f.Gross))} m²", 12, true); DockPanel.SetDock(r, Dock.Right); row.Children.Add(r); row.Children.Add(new TextBlock { Text = string.Join(", ", g.Select(f => f.Short).Distinct()), FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis });
                row.MouseLeftButtonUp += (_, _) => Guard("NGARKESA", () => set(() => _ed.SelectFields(u.Key))); c0.Children.Add(row);
            }
            Spread(c0); return;
        }
        var f0 = sel[0]; bool one = sel.Count == 1; string use = sel.Select(f => f.Use.Key).Distinct().Count() == 1 ? f0.Use.Key : ""; bool auto = sel.All(f => f.Item is null);
        var c = Card(one ? "Fusha e zgjedhur" : $"{sel.Count} fusha të zgjedhura", one ? f0.Where : $"{Kn0(sel.Sum(f => f.Gross))} m²");
        c.Children.Add(Wide("Përdorimi", Pick("ngarkesaPerdorimi", UseNames(), use, k => { if (!_ed.SetUse(k)) Say(_ed.Message); }), ""));
        if (use.Length > 0) c.Children.Add(new Border { Margin = new Thickness(78, 0, 0, 2), Child = Hint($"Kategoria {f0.Use.Cat} · {f0.Use.Hint} · ψ2 {Kn(f0.Use.Psi2)}") });
        double G = sel.Select(f => f.G2).Distinct().Count() == 1 ? f0.G2 : double.NaN, Q = sel.Select(f => f.Q).Distinct().Count() == 1 ? f0.Q : double.NaN;
        TextBox Box(string id, double v, Action<double> go) { var t = KnBox(id, double.IsNaN(v) ? 0 : v, go); if (double.IsNaN(v)) t.Text = ""; return t; }
        c.Children.Add(Ui.Row("Shtresat G2", Line(Box("ngarkesaG", G, v => _ed.SetFieldValues(v, null)), Unit("kN/m²")), null, 78)); c.Children.Add(Ui.Row("Lëvizëse Q", Line(Box("ngarkesaQ", Q, v => _ed.SetFieldValues(null, v)), Unit("kN/m²")), null, 78));
        c.Children.Add(Wide("Emri", Txt("ngarkesaEmri", one ? f0.Item?.Name ?? "" : "", 0, s => _ed.NameFields(s), "Emri i dhomës, p.sh. Dhoma e ditës (jo i detyrueshëm)"), "")); ScopeRow(c, set);
        if (one)
        {
            c.Children.Add(Hint($"Pesha e soletës {Kn(f0.G1)} kN/m² · {Kn(f0.Gross)} m²{(f0.Design.Walls > 0 ? $" · muret brenda {Kn(f0.Design.Walls)} kN/m² (të barazvlershme)" : "")}")); c.Children.Add(Hint($"Projektimi: 1.35·{Kn(f0.G1 + f0.Design.G)} + 1.5·{Kn(f0.Design.Q)} = {Kn(1.35 * (f0.G1 + f0.Design.G) + 1.5 * f0.Design.Q)} kN/m²"));
        }
        if (auto) c.Children.Add(Hint("Vlerat janë ato të rregullave të studios; ndryshoji këtu vetëm për këtë vend."));
        else { var b = Ui.Flat("Si te rregullat"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 6, 0, 0); b.ToolTip = "Del"; AutomationProperties.SetAutomationId(b, "ngarkesaRregullat"); b.Click += (_, _) => Guard("NGARKESA", () => { _ed.DeleteLoad(); _cv.Focus(); }); c.Children.Add(b); }
        Spread(c);
    }

    void Spread(StackPanel c)
    {
        if (_ed.LoadLevels(LoadScope.All).Count < 2 || !Loads.On(_s.Live, _level.Id).Any()) return; var b = Ui.Flat("Këto ngarkesa në gjithë katet (K)"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 9, 0, 0); b.ToolTip = _ed.LoadScopeText(LoadScope.All) + ", pa tarracën"; AutomationProperties.SetAutomationId(b, "ngarkesaKatet");
        b.Click += (_, _) => Guard("NGARKESA", () => { _ed.SpreadLoads(); Say(_ed.Message); _cv.Focus(); }); c.Children.Add(b);
    }

    void NewLoadCard(Action<Action> set)
    {
        switch (_ed.LoadMode)
        {
            case LoadMode.Zone: { var c = Card("Zonë e re", "kulmet, pastaj Enter"); c.Children.Add(Wide("Përdorimi", Pick("zonaPerdorimi", UseNames(), _ed.NewZone, k => set(() => _ed.NewZone = k)), "")); c.Children.Add(Hint($"Q {Kn(Loads.Use(_ed.NewZone).Of(_s.Rules))} kN/m². Pjesa tjetër e fushës mbetet si është.")); ScopeRow(c, set); break; }
            case LoadMode.Wall: WallFields(Card("Mur i ri", "dy pika"), _ed.NewWall, _ed.NewWallH, _ed.NewWallOpen, null, k => set(() => _ed.NewWall = k), h => set(() => _ed.NewWallH = h), o => set(() => _ed.NewWallOpen = o), set); break;
            case LoadMode.Line: Values(Card("Vijë e re", "dy pika"), "kN/m", "Parapet, tubacion…", _ed.NewLineName, _ed.NewLineG, _ed.NewLineQ, s => _ed.NewLineName = s, v => _ed.NewLineG = v, v => _ed.NewLineQ = v, set); break;
            default: Values(Card("Pikë e re", "një klik"), "kN", "Bojler, rezervuar…", _ed.NewPointName, _ed.NewPointG, _ed.NewPointQ, s => _ed.NewPointName = s, v => _ed.NewPointG = v, v => _ed.NewPointQ = v, set, 5000); break;
        }
    }

    void Values(StackPanel c, string unit, string hint, string name, double g, double q, Action<string> setName, Action<double> setG, Action<double> setQ, Action<Action> set, double max = 500)
    {
        c.Children.Add(Wide("Emri", Txt("vijaEmri", name, 0, s => { set(() => setName(s)); return true; }, hint), "")); c.Children.Add(Ui.Row("E përhershme", Line(KnBox("vijaG", g, v => set(() => setG(v)), max), Unit(unit)), null, LabelW)); c.Children.Add(Ui.Row("Lëvizëse Q", Line(KnBox("vijaQ", q, v => set(() => setQ(v)), max), Unit(unit)), null, LabelW)); if (_ed.SelLoad is null) ScopeRow(c, set);
    }

    void WallFields(StackPanel c, string kind, double h, double open, LoadItem? of, Action<string> setKind, Action<double> setH, Action<double> setOpen, Action<Action> set)
    {
        var w = Loads.Wall(kind); c.Children.Add(Wide("Lloji", Pick("muriLloji", Loads.Walls.Select(x => (x.Key, x.Name)), w.Key, setKind), ""));
        double real = of is null ? h : Loads.WallHeight(_s.Live, _level, of); var hb = Txt("muriLartesia", h > 0 ? Cm(h) : of is null ? "auto" : Cm(real), 62, s => { if (s.Length == 0 || s.StartsWith("a", StringComparison.OrdinalIgnoreCase)) { setH(0); return true; } if (!Read(s, out var x) || x is < 20 or > 1500) { Say("Lartësia: cm, nga 20 deri 1500; bosh = deri te trau"); return false; } setH(x * 10); return true; }, "Bosh ose \"auto\": deri te trau ose soleta sipër tij");
        c.Children.Add(Ui.Row("Lartësia", Line(hb, Unit(h > 0 ? "cm" : of is null ? "deri te trau sipër" : "cm, deri te trau sipër")), null, 78));
        c.Children.Add(Ui.Row("Hapjet", Line(Txt("muriHapjet", Num.F(open * 100, "0"), 62, s => { if (!Read(s, out var x) || x is < 0 or > 90) { Say("Hapjet: nga 0 deri 90 % e faqes"); return false; } setOpen(x / 100); return true; }, "Dyer dhe dritare: pjesa e faqes që mungon"), Unit("% e faqes")), null, 78));
        double kn = w.Kn(_s.Rules, of is { T: > 0 } ? of.T : w.T); c.Children.Add(Hint(of is null ? $"{Kn(kn)} kN/m² faqe, me suva: shtyp dy pika në plan." : $"{Kn(kn)} kN/m² × {Num.F(real / 1000, "0.00")} m{(open > 0 ? $" × {Num.F(1 - open, "0.00")}" : "")} = {Kn(Loads.G(_s.Live, _level, of, _s.Rules))} kN/m"));
        if (of is not null) return; ScopeRow(c, set);
        var b = Ui.Flat("Vëre në gjithë perimetrin"); b.Padding = new Thickness(10, 4, 10, 4); b.Margin = new Thickness(0, 6, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Left; AutomationProperties.SetAutomationId(b, "ngarkesaPerimetri");
        b.ToolTip = "Muret e fasadës mbi trarët e skajit, secili deri te trau sipër tij. Ku ka mur betoni ose mur të vënë më parë, nuk shtohet."; b.Click += (_, _) => Guard("NGARKESA", () => { set(() => _ed.Facade(_ed.LoadFor)); Say(_ed.Message); }); c.Children.Add(b);
    }

    void ItemCard(LoadPlan p, LoadItem l, Action<Action> set)
    {
        void Ed(Action<LoadItem> f) { if (!_ed.EditLoad(f)) Say(_ed.Message); }
        string len = l.Linear ? $"{Num.F(l.Len / 1000, "0.00")} m" : l.Kind == LoadKinds.Zone ? $"{Kn(Math.Abs(Geo.Area(l.Pts)) / 1e6)} m²" : ""; var c = Card(l.Kind switch { LoadKinds.Wall => "Mur ndarës", LoadKinds.Line => "Ngarkesë në vijë", LoadKinds.Point => "Ngarkesë në pikë", _ => "Zonë" }, len);
        if (l.Kind == LoadKinds.Wall) WallFields(c, l.Use, l.H, l.Open, l, k => Ed(x => { x.Use = k; x.T = Loads.Wall(k).T; }), h => Ed(x => x.H = h), o => Ed(x => x.Open = o), set);
        else if (l.Kind == LoadKinds.Zone)
        {
            var u = Loads.Use(l.Use); c.Children.Add(Wide("Përdorimi", Pick("zonaPerdorimi", UseNames(), u.Key, k => Ed(x => { x.Use = k; x.Q = null; })), "")); c.Children.Add(Ui.Row("Lëvizëse Q", Line(KnBox("zonaQ", l.Q ?? u.Of(_s.Rules), v => Ed(x => x.Q = v)), Unit("kN/m²")), null, 78));
            c.Children.Add(Ui.Row("Shtresat G2", Line(KnBox("zonaG", l.G ?? _s.Rules.SlabG2, v => Ed(x => x.G = v)), Unit("kN/m²")), null, 78)); c.Children.Add(Wide("Emri", Txt("zonaEmri", l.Name, 0, s => _ed.EditLoad(x => x.Name = s)), ""));
        }
        else Values(c, l.Kind == LoadKinds.Point ? "kN" : "kN/m", "", l.Name, l.G ?? 0, l.Q ?? 0, s => Ed(x => x.Name = s), v => Ed(x => x.G = v), v => Ed(x => x.Q = v), f => f(), 5000);
        if (p.Items.FirstOrDefault(i => i.Item.Id == l.Id) is { } on)
        {
            string M(double v) => $"{Num.F(v, "0.0")} m"; var where = new List<string>(); if (on.Beam > 0.05) where.Add(l.Linear ? $"{M(on.Beam)} mbi tra" : "mbi tra"); if (on.Wall > 0.05) where.Add(l.Linear ? $"{M(on.Wall)} mbi mur ose kolonë" : "mbi mur ose kolonë"); if (on.Slab > 0.05) where.Add(l.Linear ? $"{M(on.Slab)} mbi soletë" : "mbi soletë"); if (on.Air > 0.05) where.Add(l.Linear ? $"{M(on.Air)} në ajër" : "në ajër");
            var t = Hint($"Mbështetet: {string.Join(", ", where)}. Gjithsej {Kn0(on.Total)} kN."); if (on.Air > 0.05) t.Foreground = Ui.B(Ui.Red); c.Children.Add(t);
        }
        c.Children.Add(Hint("Vlen për: " + PlanLoads.LevelsText(_s.Live, l.Levels)));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 7, 0, 0) }; void B(string s, string id, bool red, Action go) { var b = Ui.Flat(s, outlineRed: red); b.Margin = new Thickness(0, 0, 8, 0); AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Guard("NGARKESA", () => { go(); _cv.Focus(); }); row.Children.Add(b); }
        var all = _ed.LoadLevels(LoadScope.All); if (all.Except(l.Levels).Any()) B("Edhe te katet e tjera", "ngarkesaKatet", false, () => Ed(x => x.Levels = x.Levels.Union(all).ToList())); if (l.Levels.Count > 1) B("Vetëm " + _level.Name, "ngarkesaKetu", false, () => Ed(x => x.Levels = new() { _level.Id })); B("Fshi (Del)", "ngarkesaFshi", true, () => _ed.DeleteLoad()); c.Children.Add(row);
    }

    void SumCard(LoadPlan p)
    {
        var c = Card("Shuma e katit", $"{Kn0(p.Area)} m²");
        void R(string t, double v, string tip, bool bold = false) { var d = new DockPanel { Margin = new Thickness(0, 3, 0, 3), ToolTip = tip, Background = Brushes.Transparent }; var n = Line(Ui.T(Kn0(v), 13, true), Unit("kN")); DockPanel.SetDock(n, Dock.Right); d.Children.Add(n); d.Children.Add(Ui.T(t, 12.5, bold)); c.Children.Add(d); }
        R("Pesha vetjake (vetë)", p.Self, "Betoni i soletave, trarëve dhe shkallëve të katit, dhe i kolonave e mureve mbi të, × 25 kN/m³"); R("Shtresat", p.Finish, "G2 × sipërfaqja e fushave"); R("Muret, vijat, pikat", p.Partition, "Ngarkesat e vizatuara"); R("Lëvizëse", p.Live, "Q × sipërfaqja e fushave");
        c.Children.Add(new Border { Height = 1, Background = Ui.B(Ui.Line), Margin = new Thickness(0, 4, 0, 4) }); R("Për tërmetin: G + ψ2·Q", p.Seismic, "Masa sizmike e katit, EC8 3.2.4", true);
        if (p.Area > 1) c.Children.Add(Hint($"Mesatarja {Kn((p.Self + p.Finish + p.Partition + p.Live) / p.Area)} kN/m² gjithsej"));
    }

    void LoadChecks(LoadPlan p)
    {
        int bad = p.Checks.Count(x => !x.Ok); var c = Card("Kontrolli gjatë vizatimit", bad == 0 ? "kalon" : bad == 1 ? "1 për t'u parë" : $"{bad} për t'u parë");
        foreach (var (text, ok, at) in p.Checks)
        {
            var g = new DockPanel { Margin = new Thickness(0, 2, 0, 2), Background = Brushes.Transparent }; var m = Ui.T(ok ? "✓" : "!", 13, true, ok ? Ui.Green : Ui.Orange); m.Width = 20; DockPanel.SetDock(m, Dock.Left); g.Children.Add(m); g.Children.Add(new TextBlock { Text = text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap });
            if (at is { } q) { g.Cursor = Cursors.Hand; g.ToolTip = "Tregoje në plan"; g.MouseLeftButtonUp += (_, _) => _cv.FitModel(new Box(q.X, q.Y, q.X, q.Y)); } c.Children.Add(g);
        }
    }
}
