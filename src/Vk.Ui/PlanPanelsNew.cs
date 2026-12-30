using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Paneli i elementit që po vizatohet, si te faqet e PDF-së "Moduli Modeli": fushat me çipa, "Kontrolli gjatë vizatimit" dhe
/// "Lidhja analitike" që ndjekin mausin, dhe butoni "Vendos …" te shiriti i poshtëm. Modelet janë majtas, mënyrat e vizatimit sipër planit.
/// </summary>
public sealed partial class PlanWindow
{
    const double LabelW = 96;
    /// <summary>Kartat live: rindërtohen vetëm rreshtat e tyre, jo paneli (fushat mbajnë kursorin).</summary>
    StackPanel? _ckBody, _lkBody; TextBlock? _ckRight; string _ckSeen = ""; Border? _ckCard, _lkCard;
    readonly System.Windows.Threading.DispatcherTimer _ckWait = new() { Interval = TimeSpan.FromMilliseconds(70) };
    readonly StackPanel _act = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 10, 6) };
    readonly TextBlock _sum = Ui.T("", 12.5, true, Ui.Ink, new Thickness(14, 0, 8, 0));
    StackPanel? _fileButtons;

    WrapPanel Chips(params (string Text, string Id, bool On, Action Go)[] all)
    {
        var w = new WrapPanel { Margin = new Thickness(0, 1, 0, -5) };
        foreach (var (t, id, on, go) in all) w.Children.Add(Id(Chip(t, on, () => Guard("ZGJEDHJA", () => { go(); _cv.Focus(); })), id));
        return w;
    }

    static StackPanel Col(params UIElement[] e) { var p = new StackPanel(); foreach (var x in e) p.Children.Add(x); return p; }
    static TextBlock Hint(string s) => Wrap(s, Ui.Sub, 11.5);

    // ================================================================= paneli

    void NewPanel()
    {
        void Set(Action f) { f(); if (_ed.Tool == PlanTool.Column || _ed.Busy) _ed.Move(_ed.Cursor, 0.001); ToolsRow(); RefreshRight(); }
        string rib = Rib(); bool line = _ed.Tool == PlanTool.Line; string at = _level.Name;
        var (t, sub) = rib switch
        {
            "kolone" => ("Kolonë e re", line ? "me polilinjë" : at), "tra" => ("Tra i ri", _ed.Split || line ? "ndahet te mbështetjet" : at), "mur" => ("Mur i ri", at), "bazament" => ("Muret e bazamentit", "kundër dheut"), "kafaz" => ("Kafaz i ri", at),
            "solete" => (_ed.SlabForm == SlabForm.Cantilever ? "Ballkon i ri" : "Soletë e re", at), "traveta" => ("Soletë me traveta", SlabTypes.Name(_ed.NewSlab).ToLowerInvariant()), "shkalle" => ("Shkallë e re", _ed.StairBoxNow ? "dy cepa" : "nisja dhe drejtimi"),
            "hapje" => ("Hapje e re", "në soletë"), "dere" => (_ed.NewOpening.Kind == "derë" ? "Derë në mur" : "Dritare në mur", at), "germim" => ("Gërmimi", "mbrojtja e gropës"), "radier" or "themel" or "pilote" => FoundHead(rib), "kuote" => ("Kuotë e re", at), "shkrim" => (_ed.TextKind == TextKind.Arrow ? "Shënim i ri" : "Shkrim i ri", _ed.TextAll ? "në çdo kat" : at), "rampe" => ("Rampë e re", RampSub()), "pishine" => ("Pishinë e re", at), _ => ("Vijë e re", LineForms.First(f => f.Form == _ed.LineForm).Name),
        };
        Head(t, sub);
        switch (rib)
        {
            case "kolone": ColumnForm(Set); if (!line) ColumnPlace(Set); break;
            case "tra": BeamForm(Set); break;
            case "mur" or "bazament" or "kafaz": WallForm(Set, rib); break;
            case "solete" or "traveta":
                if (line) ArcCard(Set);
                SlabCard(_ed.NewSlab, _ed.SlabH, _ed.NewJoist, (k, h, j) => { _ed.NewSlab = k; _ed.SlabH = h; _ed.NewJoist = j; Set(() => { }); }, null, c => SlabPlace(c, Set)); break;
            case "hapje": HoleForm(Set); break;
            case "dere": NewOpeningPanel(Set); break;
            case "shkalle": NewStairPanel(Set); break;
            case "germim": NewDigPanel(Set); break;
            case "radier" or "themel" or "pilote": FoundForm(rib, Set); break;
            case "rampe": RampPanel(Set); break;
            case "pishine": PoolPanel(Set); break;
            case "shkrim": NewTextPanel(Set); break;
            case "kuote": NewDimPanel(Set); break;
            default: NewLinePanel(Set); break;
        }
        if (rib is not ("germim" or "shkrim" or "kuote" or "shkalle") && !(rib == "vija" && _ed.Into == LineTo.None)) LiveCards();
    }

    void Head(string t, string sub) => _rightHead.Children.Add(Line(Ui.T(t, 17, true), Ui.T(sub, 12.5, false, Ui.Sub, new Thickness(10, 4, 0, 0))));

    /// <summary>"Vlen për": të gjitha katet ose vetëm ky, si dy çipa.</summary>
    void ForFloors(StackPanel c, string all) => c.Children.Add(Ui.Row("Vlen për", Chips((all, "vlenGjitha", _ed.All, () => Again(() => _ed.All = true)), ("vetëm " + _level.Name, "vlenKetu", !_ed.All, () => Again(() => _ed.All = false))), null, LabelW));
    void Again(Action f) { f(); if (_ed.Tool == PlanTool.Column || _ed.Busy) _ed.Move(_ed.Cursor, 0.001); RefreshRight(); }

    // ================================================================= kolona

    void ColumnPlace(Action<Action> set)
    {
        var c = Card("Vendosja");
        c.Children.Add(Ui.Row("Pika që klikon", Line(Five(_ed.Grip, i => set(() => _ed.Grip = i)), Col(Ui.T(Cap(PlanEl.GripNames[Math.Clamp(_ed.Grip, 0, 8)]), 12.5), Ui.T("Tab: pika tjetër", 11.5, false, Ui.Sub, new Thickness(0, 3, 0, 0)))), null, LabelW));
        UpDown(c, set); ForFloors(c, "të gjitha katet");
        int free = _ed.FreeCrossings().Count; if (free < 2) return;
        var all = Ui.Flat($"Te {free} kryqëzimet e lira të akseve"); AutomationProperties.SetAutomationId(all, "kolonaKryqezimet"); all.Focusable = false; all.Margin = new Thickness(0, 8, 0, 0); all.Padding = new Thickness(10, 5, 10, 6); all.HorizontalAlignment = HorizontalAlignment.Left;
        all.ToolTip = "Një kolonë me këto përmasa te çdo kryqëzim ku nuk ka ende kolonë ose mur; Ctrl+Z i heq të gjitha"; all.Click += (_, _) => Guard("KOLONAT", () => { _ed.ColumnsAtCrossings(); ToolsRow(); RefreshRight(); _cv.Focus(); }); c.Children.Add(all);
    }

    /// <summary>Maja dhe fundi ndaj kateve: 0 = nga kati në kat.</summary>
    void UpDown(StackPanel c, Action<Action> set)
    {
        c.Children.Add(Ui.Row("Maja", Line(Num0("reMaja", _ed.NewOff1, v => set(() => _ed.NewOff1 = v), -5000, 5000), Unit("cm nga kati sipër")), null, LabelW));
        c.Children.Add(Ui.Row("Fundi", Line(Num0("reFundi", _ed.NewOff0, v => set(() => _ed.NewOff0 = v), -5000, 5000), Unit("cm nga ky kat")), null, LabelW));
    }

    // ================================================================= trau

    void BeamForm(Action<Action> set)
    {
        var s = Card("Seksioni");
        s.Children.Add(Ui.Row("Gjerësia", Line(Num0("reB", _ed.BeamB, v => set(() => _ed.BeamB = v), 150, 3000), Unit("cm")), null, LabelW));
        s.Children.Add(Ui.Row("Lartësia", Line(Num0("reH", _ed.BeamH, v => set(() => _ed.BeamH = v), 150, 3000), Unit("cm")), null, LabelW));
        var c = Card("Vendosja", "Tab e ndërron");
        c.Children.Add(Chips(("Në aks", "vijaMesi", _ed.Loc == LineLoc.Mid, () => set(() => _ed.Loc = LineLoc.Mid)), ("Faqja jashtë", "vijaJashte", _ed.Loc == LineLoc.Outer, () => set(() => _ed.Loc = LineLoc.Outer)), ("Faqja brenda", "vijaBrenda", _ed.Loc == LineLoc.Inner, () => set(() => _ed.Loc = LineLoc.Inner))));
        // 5 pikat e seksionit (Urimi): majtas = faqja e jashtme, djathtas = e brendshme; poshtë = trau i përmbysur
        int on = _ed.Loc == LineLoc.Mid ? 4 : (_ed.Loc == LineLoc.Outer ? 0 : 2) + (_ed.Upstand ? 0 : 6);
        c.Children.Add(Ui.Row("Pika e trarit", Line(Five(on, i => set(() => { _ed.Loc = i == 4 ? LineLoc.Mid : i % 3 == 0 ? LineLoc.Outer : LineLoc.Inner; if (i != 4) _ed.Upstand = i < 3; })),
            Col(Ui.T(Cap(_ed.LocName), 12.5), Ui.T(_ed.Upstand ? "fundi me fundin e soletës" : "maja me soletën", 11.5, false, Ui.Sub, new Thickness(0, 3, 0, 0)))), null, LabelW));
        c.Children.Add(Ui.Row("Largësia", Line(Num0("vijaLarg", _ed.LocOff, v => set(() => _ed.LocOff = v), -5000, 5000), Unit("cm nga vija që klikon")), null, LabelW));
        c.Children.Add(Check("ndahet te çdo kolonë dhe mur", "vijaNdaj", _ed.Split, v => set(() => _ed.Split = v)));
        if (_ed.Tool == PlanTool.Line) { ArcCard(set); return; }
        c.Children.Add(Check("vazhdon nga skaji i fundit", "vijaVazhdo", _ed.ChainBeams, v => _ed.ChainBeams = v));
        if (_ed.LinkedText is { Length: > 0 } lt) ForFloors(c, lt);
        int free = _ed.FreeSpans().Sum(x => x.Spans); if (free < 2) return;
        var all = Ui.Flat($"Në {free} hapësirat e lira të akseve"); AutomationProperties.SetAutomationId(all, "traAkset"); all.Focusable = false; all.Margin = new Thickness(0, 8, 0, 0); all.Padding = new Thickness(10, 5, 10, 6); all.HorizontalAlignment = HorizontalAlignment.Left;
        all.ToolTip = "Një tra me këto përmasa mes çdo dy kolonave ose mureve të një aksi ku nuk ka ende tra; Ctrl+Z i heq të gjithë"; all.Click += (_, _) => Guard("TRARËT", () => { _ed.BeamsOnAxes(); ToolsRow(); RefreshRight(); _cv.Focus(); }); c.Children.Add(all);
    }

    // ================================================================= muri, bazamenti, kafazi

    void WallForm(Action<Action> set, string rib)
    {
        bool bz = rib == "bazament", line = _ed.Tool == PlanTool.Line;
        void T(double v) { bool was = _ed.Basement; _ed.Basement = bz; _ed.WallT = v; if (line) _ed.Basement = was; }
        var c = Card(rib == "kafaz" ? "Muret e kafazit" : "Trupi", "Tab ndërron vijën");
        c.Children.Add(Ui.Row("Trashësia", Line(Num0("reB", Thick(bz), v => set(() => T(v)), 100, 2000), Unit("cm")), null, LabelW));
        c.Children.Add(Ui.Row("Vija ime është", Chips(("Boshti", "vijaMesi", _ed.Loc == LineLoc.Mid, () => set(() => _ed.Loc = LineLoc.Mid)), (rib == "kafaz" ? "Faqja jashtë" : "Jashtë", "vijaJashte", _ed.Loc == LineLoc.Outer, () => set(() => _ed.Loc = LineLoc.Outer)), (rib == "kafaz" ? "Pusi i lirë" : "Brenda", "vijaBrenda", _ed.Loc == LineLoc.Inner, () => set(() => _ed.Loc = LineLoc.Inner))), null, LabelW));
        c.Children.Add(Ui.Row("Largësia", Line(Num0("vijaLarg", _ed.LocOff, v => set(() => _ed.LocOff = v), -5000, 5000), Unit("cm nga vija që klikon")), null, LabelW));
        if (!line) c.Children.Add(Check("vazhdon nga skaji i fundit", "vijaVazhdo", _ed.ChainWalls, v => _ed.ChainWalls = v));
        if (line) ArcCard(set);
        var h = Card("Lartësia", "nga kati në kat"); UpDown(h, set); ForFloors(h, bz ? "gjithë nëntoka" : "të gjitha katet");
        if (bz) h.Children.Add(Hint("Dheu është jashtë. Muri armohet si tip (MP), me hidroizolimin, drenazhin dhe fugën e betonimit te fleta e bazamentit."));
        if (rib == "kafaz") h.Children.Add(Hint("Përmasat shkruhen: 180 Tab 210 Enter. Qoshet dalin koloncina; dera hapet pastaj te \"Derë\"."));
    }

    /// <summary>Pjesa tjetër e polilinjës (vijë ose hark) dhe këndi i drejtkëndëshit.</summary>
    void ArcCard(Action<Action> set)
    {
        switch (_ed.LineForm)
        {
            case LineForm.Poly:
                var c = Card("Vija", "Enter e mbaron"); c.Children.Add(Ui.Row("Pjesa tjetër", Chips(("Vijë", "brinjaVije", !_ed.ArcNext, () => set(() => _ed.ArcNext = false)), ("Hark", "brinjaHark", _ed.ArcNext, () => set(() => _ed.ArcNext = true))), null, LabelW));
                c.Children.Add(Hint(_ed.ArcNext ? "Kliko fundin e harkut, pastaj një pikë të tij ose shkruaj rrezen në cm." : "Kliko pikën e parë për ta mbyllur. Backspace heq pikën e fundit.")); break;
            case LineForm.Rect: Card("Drejtkëndëshi").Children.Add(Ui.Row("Këndi", Line(Deg("vijaKendi", _ed.RectAngle, v => set(() => _ed.RectAngle = v)), Unit("°"), GridAngles(a => set(() => _ed.RectAngle = a))), null, LabelW)); break;
        }
    }

    // ================================================================= soleta dhe hapja

    void SlabPlace(StackPanel c, Action<Action> set)
    {
        if (_ed.SlabForm == SlabForm.Cantilever && _ed.Tool == PlanTool.Slab)
        {
            c.Children.Add(Ui.Row("Dalja", Line(Num0("konsolDalja", _ed.CantOut, v => set(() => _ed.CantOut = v), 200, 6000), Unit("cm nga faqja e traut")), null, LabelW));
            c.Children.Add(Ui.Row("Gjatësia", Chips(("Gjithë skaji", "konsolGjithe", _ed.CantWhole, () => set(() => _ed.CantWhole = true)), ("Mes mbështetjeve", "konsolMes", !_ed.CantWhole, () => set(() => _ed.CantWhole = false))), null, LabelW));
        }
        c.Children.Add(Ui.Row("Kuota", Line(Num0("soletaZbr", _ed.SlabDrop, v => set(() => _ed.SlabDrop = v), -600, 600), Unit("cm nga kati (−15 = poshtë)")), null, LabelW));
        if (_ed.Tool == PlanTool.Slab && _ed.SlabForm is SlabForm.Poly or SlabForm.Rect) c.Children.Add(Ui.Row("Hark në kënde", Line(Num0("soletaR", _ed.SlabRound, v => set(() => _ed.SlabRound = v), 0, 20000), Unit("cm rreze (0 = të mprehta)")), null, LabelW));
        if (_ed.Tool == PlanTool.Slab && _ed.SlabForm == SlabForm.Poly) c.Children.Add(Ui.Row("Brinja tjetër", Chips(("Vijë", "brinjaVije", !_ed.ArcNext, () => set(() => _ed.ArcNext = false)), ("Hark", "brinjaHark", _ed.ArcNext, () => set(() => _ed.ArcNext = true))), null, LabelW));
        if (_ed.LinkedText is { Length: > 0 } lt) ForFloors(c, lt);
        c.Children.Add(Hint(_ed.SlabForm switch { SlabForm.Bay when _ed.BayNow => "Kliko brenda një fushe të mbyllur nga trarët, muret ose kolonat. Skajet shkojnë deri te boshti i traut, në skaj të objektit deri te faqja e jashtme.", SlabForm.Floor when _ed.BayNow => "Kliko në plan ose Enter: një soletë për gjithë fushat pa soletë; pusi dhe shkalla mbeten hapje.", SlabForm.Cantilever => "Afro mausin te skaji i soletës, edhe me hark, dhe kliko.", SlabForm.Rect => "Dy cepa, ose përmasat: 500 Tab 300 Enter = 5.00×3.00 m.", SlabForm.Circle => "Kliko qendrën, pastaj rrezen me maus ose në cm.", _ => "Kulmet me radhë; Tab kalon te harku, Enter e mbyll." }));
    }

    void HoleForm(Action<Action> set)
    {
        if (_ed.Tool == PlanTool.Line) ArcCard(set);
        var c = Card("Hapja", "pret soletën"); c.Children.Add(Hint(_ed.Tool == PlanTool.Hole || _ed.LineForm == LineForm.Rect ? "Dy cepa, ose përmasat: 80 Tab 60 Enter = 80×60 cm." : _ed.LineForm == LineForm.Circle ? "Kliko qendrën, pastaj rrezen me maus ose në cm." : "Kulmet me radhë; Enter e mbyll."));
        c.Children.Add(Hint("Armimi rreth saj llogaritet vetë te fleta e soletës. Për ta fshirë: kliko mbi të dhe Del."));
    }

    // ================================================================= kartat live

    void LiveCards()
    {
        var (a, ab, ar) = Ui.Card("Kontrolli gjatë vizatimit"); var (b, bb, br) = Ui.Card("Lidhja analitike"); br.Text = "krijohet vetë"; ar.Text = "live";
        (_ckCard, _ckBody, _ckRight, _lkCard, _lkBody) = (a as Border, ab, ar, b as Border, bb); _right.Children.Add(a); _right.Children.Add(b); _ckSeen = ""; FillChecks();
    }

    /// <summary>Provon elementin nën maus dhe rishkruan rreshtat; thirret pasi mausi ndalet një çast.</summary>
    void FillChecks()
    {
        _ckWait.Stop(); var (ck, lk, sum) = _seg == "Plani" && !_cv.NotesMode && _ed.Tool != PlanTool.Dim ? _ed.Drawing() : (new(), new(), ""); LiveCenters();   // modeli i provës për vendin ku ndaloi mausi del këtu
        if (_sum.Text != sum) _sum.Text = sum; ActEnabled(); if (_ckBody is null || _lkBody is null) return;
        string seen = string.Join("|", ck) + "§" + string.Join("|", lk); if (seen == _ckSeen) return; _ckSeen = seen; _ckBody.Children.Clear(); _lkBody.Children.Clear();
        foreach (var c in ck) _ckBody.Children.Add(CheckLine(c));
        if (ck.Count == 0) _ckBody.Children.Add(Hint(_ed.Tool is PlanTool.Column or PlanTool.Opening ? "Afro mausin në plan: del këtu para se të klikosh." : _ed.Tool == PlanTool.Found ? _ed.Message.Length > 0 ? _ed.Message : "Asgjë nuk mungon këtu: kolonat dhe muret kanë themelin e tyre, ose nuk janë vizatuar ende." : "Nis vizatimin: përmasat dhe rregullat EC2/EC8 dalin këtu para se ta vendosësh."));
        foreach (var l in lk)
        {
            var g = new DockPanel { Margin = new Thickness(0, 2, 0, 2) }; var dot = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = Ui.B(l.Ok ? Blue : Ui.Red), Margin = new Thickness(3, 6, 9, 0), VerticalAlignment = VerticalAlignment.Top };
            DockPanel.SetDock(dot, Dock.Left); g.Children.Add(dot); g.Children.Add(new TextBlock { Text = l.Text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(l.Ok ? Ui.Ink : Ui.Red) }); _lkBody.Children.Add(g);
        }
        if (_lkCard is not null) _lkCard.Visibility = lk.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_ckRight is not null) { int bad = ck.Count(c => !c.Ok && !c.Soft); bool note = ck.Any(c => !c.Ok); _ckRight.Text = ck.Count == 0 ? "" : bad == 0 ? note ? "kalon, me vërejtje" : "kalon" : bad == 1 ? "1 nuk kalon" : $"{bad} nuk kalojnë"; _ckRight.Foreground = Ui.B(bad > 0 ? Ui.Red : ck.Count == 0 ? Ui.Sub : note ? Ui.Orange : Ui.Green); }
    }

    /// <summary>✓ kalon · ✗ nuk kalon · ! për t'u parë; vlera me të zezë, kufiri me gri.</summary>
    static UIElement CheckLine(DrawCheck c)
    {
        var col = c.Ok ? Ui.Green : c.Soft ? Ui.Orange : Ui.Red; var g = new Grid { Margin = new Thickness(0, 2, 0, 2), ToolTip = c.Why.Length > 0 ? c.Why : null, Background = Brushes.Transparent };
        foreach (var w in new[] { new GridLength(20), new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        void Put(UIElement e, int i) { Grid.SetColumn(e, i); g.Children.Add(e); }
        Put(Ui.T(c.Ok ? "✓" : c.Soft ? "!" : "✗", 13, true, col), 0); Put(new TextBlock { Text = c.Name, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 8, 0) }, 1);
        var v = Ui.T(c.Value, 12.5, true, c.Ok ? Ui.Ink : col); var l = Ui.T(c.Limit.Length > 0 ? " " + c.Limit : "", 12, false, Ui.Sub); v.VerticalAlignment = l.VerticalAlignment = VerticalAlignment.Top; Put(Line(v, l), 2);
        if (c.Ok || c.Why.Length == 0) return g;
        return Col(g, new TextBlock { Text = c.Why, FontSize = 11, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(20, 0, 0, 3) });
    }

    // ================================================================= butonat poshtë: Anulo dhe Vendos …

    Button? _go;

    /// <summary>Emri i butonit kryesor për veprimin e tanishëm; bosh kur nuk ka veprim.</summary>
    string GoText() => _ed.EdgeKind.Length > 0 ? "Zbato" : _ed.Tool switch
    {
        PlanTool.Select => _ed.Busy ? "Zbato" : "", PlanTool.Move => "Zhvendos", PlanTool.Copy => "Vendos kopjen", PlanTool.Stretch => "Shtrij", PlanTool.Rotate => "Rrotullo", PlanTool.Mirror => _ed.Base is null ? "" : "Pasqyro", PlanTool.Array => _ed.Base is null ? "" : "Vendos vargun", PlanTool.Measure or PlanTool.Area => "Mbaro matjen",
        PlanTool.JoistAxis or PlanTool.JoistEdge or PlanTool.JoistLine or PlanTool.JoistStart => "Zbato",
        _ => Rib() switch
        {
            "kolone" => "Vendos kolonën", "tra" => _ed.Split ? "Vendos trarët" : "Vendos traun", "mur" => "Vendos murin", "bazament" => "Vendos murin", "kafaz" => "Vendos kafazin", "solete" => _ed.SlabForm == SlabForm.Cantilever ? "Vendos ballkonin" : "Vendos soletën", "traveta" => "Vendos travetat",
            "aks" => "Vendos aksin", "ngarkese" => _ed.LoadMode == LoadMode.Zone ? "Mbyll zonën" : "Mbaro vijën", "shkalle" => "Vendos shkallën", "rampe" => "Vendos rampën", "pishine" => "Vendos pishinën", "hapje" => "Vendos hapjen", "dere" => _ed.NewOpening.Kind == "derë" ? "Vendos derën" : "Vendos dritaren", "germim" => "Krijo gropën", "radier" or "themel" or "pilote" => FoundGo(Rib()), "vija" => "Mbaro vijën", "shkrim" or "kuote" => "", _ => "Zbato",
        },
    };

    void Foot()
    {
        bool stage = _stage > 0 && !_cv.NotesMode && _seg != "Fleta" && !OnPo; if (!stage) _sum.Foreground = Ui.B(Ui.Ink);
        if (stage && GoText().Length == 0) { _act.Children.Clear(); _go = null; StageFoot(); return; }
        string go = _cv.NotesMode || OnPo ? _ed.CutGoText : _seg != "Plani" ? "" : GoText(); _act.Children.Clear(); _go = null; _out.Visibility = _design.Visibility = Visibility.Visible; bool on = go.Length > 0, step = on && _ed.Tool is PlanTool.Axis or PlanTool.Load && !_ed.Busy; if (!on) _sum.Text = "";
        _act.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (_fileButtons is not null) _fileButtons.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        _source.Visibility = on ? Visibility.Collapsed : Visibility.Visible; _sum.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (!on) return;
        if (step)       // hapi 1 dhe 3 pa vizatim në punë: vazhdon te hapi tjetër
        {
            bool axes = _ed.Tool == PlanTool.Axis; var next = Ui.Flat(axes ? "Vazhdo: Vizato  →" : "Vazhdo: Lidhjet analitike  →", primary: true); AutomationProperties.SetAutomationId(next, axes ? "vazhdoVizato" : "vazhdoLidhjet"); next.Click += (_, _) => Guard("HAPI", () => { if (axes) { Tool(PlanTool.Column); return; } Tool(PlanTool.Select); ShowLinks(true); StepsRow(); }); next.Focusable = false;
            next.Padding = new Thickness(16, 7, 16, 8); next.Margin = new Thickness(8, 0, 0, 0); next.FontWeight = FontWeights.SemiBold; _act.Children.Add(next); if (_fileButtons is not null) _fileButtons.Visibility = Visibility.Visible; _out.Visibility = _design.Visibility = Visibility.Collapsed; return;
        }
        var no = Ui.Flat("Anulo (Esc)"); no.Click += (_, _) => Guard("ANULO", () => { _ed.Key("Escape"); ToolsRow(); RefreshRight(); _cv.Focus(); });
        _go = Ui.Flat(go + " (Enter)", primary: true); AutomationProperties.SetAutomationId(_go, _ed.Tool == PlanTool.Dig && _ed.DigForm == DigForm.Raft ? "gropaKrijo" : "vendos");
        _go.Click += (_, _) => Guard("VENDOS", () => { if (OnPo) { _ed.Key("Enter"); _cv.Focus(); return; } if (_ed.Tool is PlanTool.Select or PlanTool.Move or PlanTool.Copy or PlanTool.Stretch ? !ApplyFields() : true) _ed.Place(); ToolsRow(); RefreshRight(); _cv.Focus(); });
        foreach (var b in new[] { no, _go }) { b.Padding = new Thickness(16, 7, 16, 8); b.Margin = new Thickness(8, 0, 0, 0); b.FontWeight = FontWeights.SemiBold; b.Focusable = false; _act.Children.Add(b); }
        ActEnabled();
    }

    void ActEnabled() { if (_go is not null) _go.IsEnabled = _ed.CanPlace; }
}
