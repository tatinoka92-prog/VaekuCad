using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>Paneli i djathtë i planit: gjeometria, armimi, kontrolli dhe ndikimi i elementit të zgjedhur; elementet e reja; shënimet.</summary>
public sealed partial class PlanWindow
{
    readonly StackPanel _right = new();
    readonly StackPanel _rightHead = new() { Margin = new Thickness(14, 12, 10, 8) };
    readonly StackPanel _rightFoot = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 6, 8, 8) };
    /// <summary>Kartat që ndjekin mausin pa u rindërtuar paneli: dx/dy dhe "çfarë ndjek".</summary>
    TextBox? _dx, _dy; StackPanel? _fx; TextBlock? _fxRight;
    // sugjerimet e seksionit: elementi dhe versioni për të cilin u llogaritën
    (string Id, int V, List<SectionOption> L)? _sug; string _sugRun = "";

    UIElement Right()
    {
        var g = new Grid { Background = Ui.B(Ui.Paper) };
        foreach (var h in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.RowDefinitions.Add(new RowDefinition { Height = h });
        g.Children.Add(new Border { Child = _rightHead, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 0, 1) });
        var sv = new ScrollViewer { Content = _right, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 10, 0, 0) };
        Grid.SetRow(sv, 1); g.Children.Add(sv);
        var foot = new Border { Child = _rightFoot, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0) };
        Grid.SetRow(foot, 2); g.Children.Add(foot);
        return new Border { Child = g, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1, 0, 0, 0) };
    }

    // ================================================================= ndihma

    static readonly Color Blue = Color.FromRgb(21, 101, 192);
    static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");
    static bool Read(string s, out double cm) => double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out cm);

    /// <summary>Kutia e një mase në cm: Enter ose dalja nga kutia e zbaton; vlera që nuk lexohet kthehet.</summary>
    TextBox Num0(string id, double mm, Action<double> set, double min, double max, Action? enter = null)
    {
        var t = new TextBox { Text = Cm(mm), Width = 58, Height = 24, TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(2, 0, 4, 0) };
        System.Windows.Automation.AutomationProperties.SetAutomationId(t, id);
        string was = t.Text;
        void Go()
        {
            if (t.Text == was) return;
            if (!Read(t.Text, out var v) || v * 10 < min || v * 10 > max) { Say($"'{t.Text}': shkruaj cm, nga {Cm(min)} deri {Cm(max)}"); t.Text = was; return; }
            was = t.Text; Guard("VLERA", () => set(v * 10));
        }
        t.LostKeyboardFocus += (_, _) => Go();
        t.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Go(); enter?.Invoke(); } if (e.Key == Key.Escape) { t.Text = was; _cv.Focus(); e.Handled = true; } };
        t.GotKeyboardFocus += (_, _) => t.SelectAll();
        return t;
    }

    static UIElement Line(params UIElement[] e) { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var x in e) p.Children.Add(x); return p; }
    static TextBlock Unit(string s) => Ui.T(s, 12, false, Ui.Sub, new Thickness(5, 0, 8, 0));
    static TextBlock Wrap(string s, Color? c = null, double size = 12) => new() { Text = s, TextWrapping = TextWrapping.Wrap, FontSize = size, Foreground = Ui.B(c ?? Ui.Ink), Margin = new Thickness(0, 2, 0, 2) };

    RadioButton Radio(string text, bool on, Action go, string group)
    {
        var r = new RadioButton { Content = text, IsChecked = on, GroupName = group, Margin = new Thickness(0, 2, 12, 2), VerticalAlignment = VerticalAlignment.Center };
        r.Click += (_, _) => Guard("ZGJEDHJA", go);
        return r;
    }

    StackPanel Card(string title, string right = "")
    {
        var (card, body, r) = Ui.Card(title); r.Text = right; _right.Children.Add(card); return body;
    }

    /// <summary>"kolonë 50×50", "tra 40×50 · L 5.20 m", "soletë h=20 · Monolite".</summary>
    static string Describe(Element e)
    {
        string L() => $"L {Num.F((e.P2 - e.P1).XY.Len / 1000, "0.00")} m";
        return e.Cat switch
        {
            Cat.Column => e.Profile is { Kind: ShapeKind.Circle } ? $"kolonë Ø{Cm(e.B)}" : e.Profile is not null ? $"kolonë {Cm(e.B)}×{Cm(e.H)} (formë e veçantë)" : $"kolonë {Cm(e.B)}×{Cm(e.H)}",
            Cat.Beam => $"tra {Cm(e.B)}×{Cm(e.H)} · {L()}",
            Cat.Wall => $"mur t={Cm(e.B)} · {L()}",
            Cat.Slab => $"soletë h={Cm(e.B)} · {SlabTypes.Name(PlanSheet.KindOf(e))}",
            Cat.Foundation => $"themel h={Cm(e.B)}",
            Cat.Stair => Vk.Core.Analysis.StairForms.IsFlight(e) ? $"krahu, {e.Steps} ngritje" : "sheshpushimi",
            _ => "",
        };
    }

    // ================================================================= paneli

    void RefreshRight()
    {
        _right.Children.Clear(); _rightHead.Children.Clear(); _rightFoot.Children.Clear(); _dx = _dy = null; _fx = null; _fxRight = null; _stairBox = null;
        if (_cv.NotesMode) { NotesPanel(); return; }
        if (_ed.EdgeKind.Length > 0) { EdgePanel(); Foot(); return; }
        if (_ed.Tool is PlanTool.Column or PlanTool.Beam or PlanTool.Wall or PlanTool.Slab or PlanTool.Hole or PlanTool.Opening or PlanTool.Line or PlanTool.Stair or PlanTool.Dig) { NewPanel(); Foot(); return; }
        if (_ed.Tool is PlanTool.Measure or PlanTool.Area) { MeasurePanel(); Foot(); return; }
        if (_ed.OpeningOf() is { } op) { OpeningPanel(op); Foot(); return; }
        var sel = _ed.Selected.ToList();
        if (sel.Count == 0 && _ed.SelLines.Count > 0) { LinesPanel(); Foot(); return; }
        if (_ed.OneDig is { } dig) { DigPanel(dig); Foot(); return; }
        if (sel.Count == 0) { Nothing(); Foot(); return; }
        var e = sel[0]; var stair = _ed.Stair; bool one = sel.Count == 1 || stair is not null;
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        string name = one ? _s.Name(e.E) : $"{sel.Count} elemente";
        head.Children.Add(Ui.T(name, 16, true));
        head.Children.Add(Ui.T(stair is not null ? $"{(stair.Spec is { } sc ? $"shkallë {sc.Shape} · {string.Join(" + ", sc.Legs.Select(l => l.N))} ngritje" : "shkallë")} · {_level.Name}" : one ? $"{Describe(e.E)} · {_level.Name}" : string.Join(", ", sel.GroupBy(x => x.Cat).Select(g => $"{g.Count()} {CatName(g.Key, g.Count())}")), 12, false, Ui.Sub, new Thickness(10, 3, 0, 0)));
        _rightHead.Children.Add(head);
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-6, 8, 0, -8) };
        foreach (var t in new[] { "Gjeometria", "Armimi", "Kontrolli", "Ndikimi" })
        {
            bool on = t == _tab;
            var b = new Button { Content = t, Background = Brushes.Transparent, BorderBrush = Ui.B(on ? Ui.Red : Colors.Transparent), BorderThickness = new Thickness(0, 0, 0, 2), Padding = new Thickness(8, 3, 8, 5), Foreground = Ui.B(on ? Ui.Red : Ui.Ink), FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, Cursor = Cursors.Hand };
            b.Click += (_, _) => { _tab = t; Guard("PANELI", RefreshRight); };
            tabs.Children.Add(b);
        }
        _rightHead.Children.Add(tabs);
        switch (_tab)
        {
            case "Armimi": RebarTab(e, one); break;
            case "Kontrolli": CheckTab(e, one); break;
            case "Ndikimi": EffectsTab(); break;
            default: Geometry(sel); break;
        }
        Foot();
    }

    static string CatName(Cat c, int n) => c switch
    {
        Cat.Column => n == 1 ? "kolonë" : "kolona", Cat.Beam => n == 1 ? "tra" : "trarë", Cat.Wall => n == 1 ? "mur" : "mure", Cat.Slab => n == 1 ? "soletë" : "soleta", Cat.Stair => "shkallë", _ => n == 1 ? "themel" : "themele",
    };

    void Foot()
    {
        bool busy = _ed.Busy || _ed.Tool != PlanTool.Select;
        var no = Ui.Flat("Anulo (Esc)"); no.IsEnabled = busy; no.Click += (_, _) => Guard("ANULO", () => { _ed.Key("Escape"); ToolsRow(); RefreshRight(); _cv.Focus(); });
        var yes = Ui.Flat("Zbato (Enter)", primary: true); yes.IsEnabled = _ed.Busy; yes.Click += (_, _) => Guard("ZBATO", () => { if (!ApplyFields()) _ed.Key("Enter"); ToolsRow(); RefreshRight(); _cv.Focus(); });
        _rightFoot.Children.Add(no); _rightFoot.Children.Add(yes);
    }

    /// <summary>Paneli ndjek veprimin (mausin) pa u rindërtuar; rindërtohet vetëm kur ndryshon zgjedhja ose mjeti.</summary>
    string _rightState = "";
    void LiveRight()
    {
        string st = $"{_ed.Tool}|{string.Join(",", _ed.Sel)}|{string.Join(",", _ed.SelLines)}|{_ed.LineForm}|{_ed.Into}|{_ed.SelHole}|{_ed.SelOpening}|{_ed.Measured?.Text}|{_ed.Busy}|{_ed.Grip}|{_ed.Points.Count}|{_ed.EdgeKind}|{_ed.EdgeMode}|{_ed.ArcNext}|{_ed.SlabForm}|{_ed.StairShape}{_ed.StairSide}{_ed.StairRight}|{_ed.OneDig?.Id}{string.Join(",", _ed.SelSides)}{_ed.DigForm}";
        if (st != _rightState) { _rightState = st; ToolsRow(); RefreshRight(); }
        if (_ed.Base is { } b && _dx is not null && _dy is not null && !_dx.IsKeyboardFocused && !_dy.IsKeyboardFocused && _ed.Tool != PlanTool.Rotate)
        { var v = _ed.Cursor - b; _dx.Text = Cm(v.X); _dy.Text = Cm(v.Y); }
        if (_measureNow is { } now && _ed.Tool is PlanTool.Measure or PlanTool.Area) now.Text = _ed.MeasureNow;
        if (_fx is not null) FillEffects();
        FillStair();
    }

    // ================================================================= gjeometria

    void Geometry(List<PlanEl> sel)
    {
        var e = sel[0]; bool one = sel.Count == 1; var cats = sel.Select(x => x.Cat).Distinct().ToList();
        FilterCard();
        if (_ed.Stair is { } st) StairPanel(st); else if (_ed.OneLanding) LandingPanel(e);
        if (e.Cat != Cat.Stair)
        {
            var c = Card(_ed.Tool switch { PlanTool.Copy => "Kopjo (C) · pika bazë", PlanTool.Rotate => "Rrotullo (R)", PlanTool.Stretch => "Shtrij (S)", _ => "Lëviz (M) · pika bazë" }, e.Plate ? "kulmet, brinjët, qendra" : "9 pika kapjeje");
            var row = new DockPanel();
            if (!e.Plate) { var pick = GripPicker(_ed.Grip, i => { _ed.Grip = i; if (_ed.Tool is PlanTool.Move or PlanTool.Copy) _ed.Start(_ed.Tool); _cv.InvalidateVisual(); RefreshRight(); }); DockPanel.SetDock(pick, Dock.Left); row.Children.Add(pick); }
            var txt = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            txt.Children.Add(Wrap(e.Plate ? "Kliko një pikë blu në plan: kulmi, mesi i brinjës ose harku. Pastaj zgjidh: lëviz, shto pikë ose bëj hark. Qendra lëviz gjithë soletën." : $"{Cap(PlanEl.GripNames[_ed.Grip])} (e kuqe = pika që kape)", null, 12));
            if (!e.Plate) txt.Children.Add(Wrap("Kap cilëndo në plan ose këtu.", Ui.Sub, 11));
            row.Children.Add(txt); c.Children.Add(row);
            _dx = Num0("dx", 0, _ => { }, -1e6, 1e6, MoveByFields); _dy = Num0("dy", 0, _ => { }, -1e6, 1e6, MoveByFields);
            var go = Ui.Flat("Lëviz"); go.Padding = new Thickness(10, 3, 10, 3); go.Click += (_, _) => MoveByFields();
            c.Children.Add(Ui.Row("dx / dy", Line(_dx, Unit("cm"), _dy, Unit("cm"), go), null, 62));
        }
        if (one && _ed.LinksOn) LinksCard(e);
        if (cats.Count == 1) Section(sel, e);
        if (cats.All(k => k is Cat.Column or Cat.Wall)) HeightCard(sel);
        if (_ed.Crossing() is { Count: > 0 } cross) SpansCard(cross);
        if (one && !_ed.LinksOn) LinksCard(e);
        if (_ed.SelHole is null) FloorsCard(sel);
        if ((one || _ed.Stair is not null) && _ed.SelHole is null) { FxCard(e); }
        ScopeCard(e);
        SnapCard();
        if (one) KeysCard();
    }

    static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    /// <summary>dx / dy të shkruara te paneli: zbatohen si një lëvizje (ose kopje).</summary>
    void MoveByFields() => Guard("LËVIZ", () => { if (ApplyFields()) { ToolsRow(); RefreshRight(); _cv.Focus(); } });
    bool ApplyFields()
    {
        if (_dx is null || _dy is null || !Read(_dx.Text, out var x) || !Read(_dy.Text, out var y) || Math.Abs(x) + Math.Abs(y) < 0.01) return false;
        if (_ed.Tool is PlanTool.Rotate) return false;
        if (!_ed.Busy) _ed.Start(_ed.Tool == PlanTool.Copy ? PlanTool.Copy : PlanTool.Move);
        // si të shkruhej pranë mausit: "20;-15" (cm)
        foreach (var ch in FormattableString.Invariant($"@{x:0.##};{y:0.##}")) _ed.Type(ch);
        return _ed.Key("Enter");
    }

    /// <summary>Katet ku shkon trau i ri: grupi TIP ose vetëm ky.</summary>
    void Storeys0()
    {
        if (_ed.Floor is not { Typical: true } f) return;
        var s = Card("Vlen për");
        s.Children.Add(Radio($"{f.Levels[0].Name} ÷ {f.Levels[^1].Name}", _ed.All, () => _ed.All = true, "vlen")); s.Children.Add(Radio("vetëm " + _level.Name, !_ed.All, () => _ed.All = false, "vlen"));
    }

    CheckBox Check(string text, string id, bool on, Action<bool> set)
    {
        var c = new CheckBox { Content = text, IsChecked = on, Margin = new Thickness(0, 3, 0, 3), FontSize = 12, Focusable = false };
        System.Windows.Automation.AutomationProperties.SetAutomationId(c, id); c.Click += (_, _) => set(c.IsChecked == true); return c;
    }

    /// <summary>Pesë pikat e vendosjes (Urimi): qendra dhe 4 cepat, me numrat e 9 pikave.</summary>
    UIElement Five(int on, Action<int> pick) { var g = GripPicker(on, pick, true); if (g is FrameworkElement f) f.Margin = new Thickness(0, 0, 12, 0); return g; }

    UIElement GripPicker(int on, Action<int> pick, bool five = false)
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = 3, Columns = 3, Width = 66, Height = 66 };
        for (int j = 2; j >= 0; j--)
            for (int i = 0; i < 3; i++)
            {
                int k = j * 3 + i;
                if (five && k % 2 == 1) { g.Children.Add(new Border()); continue; }
                var b = new Button { Width = 15, Height = 15, Background = k == on ? Ui.B(Ui.Red) : Brushes.White, BorderBrush = Ui.B(k == on ? Ui.Red : Blue), BorderThickness = new Thickness(1.5), Padding = new Thickness(0), Cursor = Cursors.Hand, ToolTip = Cap(PlanEl.GripNames[k]), Focusable = false };
                System.Windows.Automation.AutomationProperties.SetAutomationId(b, "kapja" + k);
                b.Click += (_, _) => Guard("KAPJA", () => pick(k));
                g.Children.Add(b);
            }
        return new Border { Child = g, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), Padding = new Thickness(3), Background = Ui.B(Ui.Paper), VerticalAlignment = VerticalAlignment.Top };
    }

    void Section(List<PlanEl> sel, PlanEl e)
    {
        var el = e.E; bool same = sel.All(x => Math.Abs(x.E.B - el.B) < 0.5 && Math.Abs(x.E.H - el.H) < 0.5);
        void Size(double b, double h) { if (_ed.Resize(b, h)) return; Say(_ed.Message); }
        switch (e.Cat)
        {
            case Cat.Column when el.Profile is { } pr && pr.Kind != ShapeKind.Circle:
                Card("Seksioni").Children.Add(Wrap("Forma e veçantë (L, T, ovale …) vjen nga burimi; ndryshohet te Revit-i.", Ui.Sub)); break;
            case Cat.Column when el.Profile is not null:
                Card("Diametri", same ? "" : "të ndryshme").Children.Add(Ui.Row("Ø", Line(Num0("sekB", el.B, v => Size(v, 0), 200, 3000), Unit("cm")), null, 62)); break;
            case Cat.Column or Cat.Beam:
            {
                var c = Card("Seksioni", same ? "" : "të ndryshme");
                c.Children.Add(Ui.Row("b × h", Line(Num0("sekB", el.B, v => Size(v, 0), 150, 3000), Unit("×"), Num0("sekH", el.H, v => Size(0, v), 150, 4000), Unit("cm")), null, 62));
                var steps = new WrapPanel(); foreach (var (t, db, dh) in e.Cat == Cat.Column ? new[] { ("+5 b", 50, 0), ("+5 h", 0, 50), ("+5 b×h", 50, 50), ("−5 b×h", -50, -50) } : new[] { ("+5 h", 0, 50), ("−5 h", 0, -50), ("+5 b", 50, 0) })
                { var b = Ui.Flat(t); b.Padding = new Thickness(8, 2, 8, 2); b.Margin = new Thickness(0, 4, 6, 0); b.Click += (_, _) => Guard("SEKSIONI", () => Size(db == 0 ? 0 : el.B + db, dh == 0 ? 0 : el.H + dh)); steps.Children.Add(b); }
                c.Children.Add(steps);
                c.Children.Add(Wrap("Pika bazë (e kuqja) mbetet në vend kur rritet seksioni.", Ui.Sub, 11));
                break;
            }
            case Cat.Wall: Card("Trashësia").Children.Add(Ui.Row("t", Line(Num0("sekB", el.B, v => Size(v, 0), 100, 2000), Unit("cm")), null, 62)); break;
            case Cat.Foundation: Card("Trashësia").Children.Add(Ui.Row("h", Line(Num0("sekB", el.B, v => Size(v, 0), 200, 4000), Unit("cm")), null, 62)); break;
            case Cat.Slab: SlabCard(PlanSheet.KindOf(el), el.B, el.Joist, (k, h, j) => { if (!_ed.SetSlab(k, h, j)) Say(_ed.Message); }, el); JoistCard(e); break;
        }
    }

    /// <summary>Lartësia e kolonës ose murit: fundi dhe maja nga kati i vet (cm, plus = mbi kat), ose lartësia si vlerë.</summary>
    void HeightCard(List<PlanEl> sel)
    {
        var all = sel.Select(_ed.Heights).ToList(); var h = all[0];
        bool same = all.All(x => Math.Abs(x.Off0 - h.Off0) < 0.5 && Math.Abs(x.Off1 - h.Off1) < 0.5 && Math.Abs(x.Z1 - x.Z0 - h.Z1 + h.Z0) < 0.5);
        var c = Card("Lartësia", same ? $"{Num.F((h.Z1 - h.Z0) / 1000, "0.00")} m" : "të ndryshme");
        void Go(double? lo, double? hi, double? t = null) { if (!_ed.SetHeight(lo, hi, t)) Say(_ed.Message); }
        string At(Level? l, double z) => l is null ? $"cm nga {Num.Level(z)}" : $"cm nga {l.Name}";
        c.Children.Add(Ui.Row("Maja", Line(Num0("majaZbr", h.Off1, v => Go(null, v), -5000, 5000), Unit(At(h.High, h.Z1))), null, 62));
        c.Children.Add(Ui.Row("Fundi", Line(Num0("fundiZbr", h.Off0, v => Go(v, null), -5000, 5000), Unit(At(h.Low, h.Z0))), null, 62));
        c.Children.Add(Ui.Row("Lartësia", Line(Num0("lartesia", h.Z1 - h.Z0, v => Go(null, null, v), 200, 200000), Unit("cm")), null, 62));
        c.Children.Add(Wrap("+ ngrihet, − ulet. Kolona ose muri që vazhdon sipër a poshtë ndjek.", Ui.Sub, 11));
    }

    /// <summary>Trau që kalon mbi kolona: ndahet, që të lëvizë vetëm një hapësirë.</summary>
    void SpansCard(List<(PlanEl E, List<P2> Cuts, List<Element> At)> cross)
    {
        int n = cross.Sum(x => x.Cuts.Count + 1); var c = Card("Hapësirat", $"{n} në {(cross.Count == 1 ? "një tra" : cross.Count + " trarë")}");
        c.Children.Add(Wrap($"Kalon mbi {string.Join(", ", cross.SelectMany(x => x.At).Distinct().Take(4).Select(_s.Name))}: lëviz i gjithi. I ndarë, çdo hapësirë lëviz dhe ndryshon më vete; armimi mbetet i njëjtë.", Ui.Sub));
        var b = Ui.Flat("Ndaje te kolonat"); b.Padding = new Thickness(10, 4, 10, 4); b.Margin = new Thickness(0, 6, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Left;
        System.Windows.Automation.AutomationProperties.SetAutomationId(b, "ndajTraun"); b.Click += (_, _) => Guard("NDAJ TRAUN", SplitNow); c.Children.Add(b);
    }
    void SplitNow() { if (!_ed.SplitBeams()) Say(_ed.Message); }

    /// <summary>"Kopjo në kate…": kopja merr lartësinë e katit ku shkon.</summary>
    void FloorsCard(List<PlanEl> sel)
    {
        var b = Ui.Flat("Kopjo në kate…"); b.Padding = new Thickness(10, 4, 10, 4); b.HorizontalAlignment = HorizontalAlignment.Left; b.ToolTip = "Kopja në katet që zgjedh; kolona dhe muri marrin lartësinë e secilit kat";
        System.Windows.Automation.AutomationProperties.SetAutomationId(b, "kopjoNeKate"); b.Click += (_, _) => Guard("KOPJO NË KATE", () => CopyFloors(sel));
        Card("Kate").Children.Add(b);
    }
    void CopyFloors(List<PlanEl> sel)
    {
        string what = sel.Count == 1 ? $"{_s.Name(sel[0].E)} · {Describe(sel[0].E)} · nga {_level.Name}" : $"{string.Join(", ", sel.GroupBy(x => x.Cat).Select(g => $"{g.Count()} {CatName(g.Key, g.Count())}"))} · nga {_level.Name}";
        if (CopyFloorsWindow.Ask(this, _ed, what)) { ToolsRow(); RefreshRight(); } _cv.Focus();
    }

    /// <summary>Zbritja nga kati te kolona dhe muri i ri.</summary>
    void NewHeight(Action<Action> set)
    {
        var c = Card("Lartësia", "nga kati në kat");
        c.Children.Add(Ui.Row("Maja", Line(Num0("reMaja", _ed.NewOff1, v => set(() => _ed.NewOff1 = v), -5000, 5000), Unit("cm nga kati sipër")), null, 62));
        c.Children.Add(Ui.Row("Fundi", Line(Num0("reFundi", _ed.NewOff0, v => set(() => _ed.NewOff0 = v), -5000, 5000), Unit("cm nga ky kat")), null, 62));
    }

    /// <summary>Këndi i travetave: automatik, sipas aksit, traut ose skajit, me dy pika ose me gradë; nisja e blloqeve dhe katet e tjera.</summary>
    void JoistCard(PlanEl e)
    {
        if (_ed.Joists(e) is not { } st) return;
        var c = Card("Këndi i travetave", st.Manual ? "me dorë" : "automatik");
        void Go(string id, string text, string tip, Action go, StackPanel row, bool on = false)
        {
            var b = Ui.Flat(text, on); b.Padding = new Thickness(8, 3, 8, 3); b.Margin = new Thickness(0, 0, 4, 4); b.ToolTip = tip;
            System.Windows.Automation.AutomationProperties.SetAutomationId(b, id);
            b.Click += (_, _) => Guard("TRAVETAT", go); row.Children.Add(b);
        }
        void Pick(PlanTool t) { _ed.SetTool(t); ToolsRow(); Prompt(); _cv.Focus(); }
        void Done(bool ok) { if (!ok) Say(_ed.Message); }
        string first = Num.F(Math.Round(st.Angle, 1), "0.#");
        var box = new TextBox { Text = first, Width = 58, Height = 24, TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(2, 0, 4, 0) };
        System.Windows.Automation.AutomationProperties.SetAutomationId(box, "kendiTravetave");
        void Typed()
        {
            if (box.Text.Trim() == first) return;
            if (!Read(box.Text.Replace("°", ""), out var v) || Math.Abs(v) > 360) { Say($"'{box.Text}': shkruaj gradë, p.sh. 21.3"); box.Text = first; return; }
            first = box.Text.Trim(); Guard("TRAVETAT", () => Done(_ed.SetJoistAngle(v)));
        }
        box.LostKeyboardFocus += (_, _) => Typed();
        box.PreviewKeyDown += (_, k) => { if (k.Key == Key.Enter) { k.Handled = true; Typed(); } if (k.Key == Key.Escape) { box.Text = first; _cv.Focus(); k.Handled = true; } };
        var auto = new StackPanel { Orientation = Orientation.Horizontal };
        Go("travetatAuto", "Automatik", "Sipas trarëve ku mbështeten; kur nuk janë paralelë, sipas hapësirës më të shkurtër", () => Done(_ed.SetJoistAngle(null)), auto, !st.Manual);
        c.Children.Add(Ui.Row("Këndi", Line(box, Unit("° nga X"), auto), null, 84));
        var by = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        Go("travetatAksi", "Sipas aksit", "Kliko mbi një aks", () => Pick(PlanTool.JoistAxis), by);
        Go("travetatTrau", "Sipas traut / skajit", "Kliko mbi një tra, mur ose skaj të soletës", () => Pick(PlanTool.JoistEdge), by);
        Go("travetatPika", "Dy pika", "Kliko dy pika: drejtimi i brinjëve", () => Pick(PlanTool.JoistLine), by);
        c.Children.Add(by);
        if (st.Panels > 1)
            c.Children.Add(Ui.Row("Vlen për", Line(Radio("panelin e klikuar", !_ed.JoistWhole, () => { _ed.JoistWhole = false; RefreshRight(); }, "travetatPaneli"),
                Radio($"gjithë soletën ({st.Panels} panele)", _ed.JoistWhole, () => { _ed.JoistWhole = true; RefreshRight(); }, "travetatPaneli")), null, 84));
        var start = new StackPanel { Orientation = Orientation.Horizontal };
        Go("travetatNisja", st.Start is null ? "Vendos cepin" : "Ndrysho cepin", "Kliko cepin e bllokut të parë: rrjeta e blloqeve nis aty, te skajet blloqet priten", () => Pick(PlanTool.JoistStart), start);
        if (st.Start is not null) Go("travetatQendra", "Në mes", "Blloqet të qendërzuara te paneli", () => Done(_ed.SetJoistStart(null)), start);
        c.Children.Add(Ui.Row("Blloku i parë", start, null, 84));
        if (st.Others > 0)
        {
            var all = new StackPanel { Orientation = Orientation.Horizontal };
            Go("travetatKatet", $"Zbato te {st.Others} kate të tjera", "Këndi dhe blloku i parë shkojnë te panelet e njëjta në të gjitha katet", () => Done(_ed.JoistsToAllFloors()), all);
            c.Children.Add(all);
        }
        c.Children.Add(Wrap("Këndi ndryshon planin K-SP, dritat, hekurin, kontrollin dhe fletën K-ST.", Ui.Sub, 11));
    }

    static bool Joisty(SlabKind k) => k is SlabKind.JoistCross or SlabKind.JoistOne or SlabKind.Waffle;

    /// <summary>Lloji i soletës, trashësia dhe travetat: drejtimi, mbushja, blloku, brinja, kapaku.</summary>
    void SlabCard(SlabKind kind, double h, JoistSpec? joist, Action<SlabKind, double, JoistSpec?> set, Element? el)
    {
        var c = Card("Lloji i soletës");
        if (el is not null && !SlabTypes.All.Any(t => t.Kind == kind) && kind is not SlabKind.Other) { c.Children.Add(Wrap(SlabTypes.Name(kind))); c.Children.Add(Ui.Row("Trashësia", Line(Num0("sekB", h, v => _ed.Resize(v, 0), 80, 2000), Unit("cm")), null, 84)); return; }
        var shown = kind == SlabKind.Other ? SlabKind.Solid : kind;
        var cb = new ComboBox { Width = 250, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 4) }; System.Windows.Automation.AutomationProperties.SetAutomationId(cb, "llojiSoletes");
        foreach (var t in SlabTypes.All) cb.Items.Add(new ComboBoxItem { Content = t.Name, Tag = t.Kind, IsSelected = t.Kind == shown });
        cb.SelectionChanged += (_, _) =>
        {
            if (cb.SelectedItem is not ComboBoxItem { Tag: SlabKind k } || k == shown) return;
            // traveta: trashësia e zakonshme e rregullave kur vjen nga një pllakë e plotë, dhe anasjelltas
            double nh = Joisty(k) && !Joisty(shown) ? Math.Max(h, _s.Rules.JoistDepth) : !Joisty(k) && Joisty(shown) ? 200 : h;
            Guard("SOLETA", () => set(k, nh, Joisty(k) ? joist ?? new JoistSpec() : null));
        };
        c.Children.Add(cb);
        c.Children.Add(Ui.Row("Trashësia h", Line(Num0("sekB", h, v => set(shown, v, joist), 80, 1500), Unit("cm")), null, 84));
        if (!Joisty(shown)) return;
        var r = _s.Rules.WithJoist(joist); var j = joist?.Copy() ?? new JoistSpec();
        void J(Action<JoistSpec> f) { f(j); set(shown, h, j); }
        if (shown == SlabKind.JoistOne)
            c.Children.Add(Ui.Row("Drejtimi", Line(Radio("drita e shkurtër", j.Dir.Length == 0, () => J(q => q.Dir = ""), "dir"), Radio("X", j.Dir == "x", () => J(q => q.Dir = "x"), "dir"), Radio("Y", j.Dir == "y", () => J(q => q.Dir = "y"), "dir")), null, 84));
        if (shown != SlabKind.Waffle)
            c.Children.Add(Ui.Row("Mbushja", Line(Radio("polisterol", !r.JoistBrick, () => J(q => q.Fill = "polisterol"), "mbushja"), Radio("tullë", r.JoistBrick, () => J(q => q.Fill = "tullë"), "mbushja")), null, 84));
        c.Children.Add(Ui.Row(shown == SlabKind.Waffle ? "Kaseta" : "Blloku", Line(Num0("blloku", r.JoistBlock, v => J(q => q.Block = v), 200, 1500), Unit("cm = hapësira mes travetave")), null, 84));
        c.Children.Add(Ui.Row("Traveta b", Line(Num0("brinja", r.JoistRib, v => J(q => q.Rib = v), 80, 400), Unit("cm")), null, 84));
        c.Children.Add(Ui.Row("Kapaku", Line(Num0("kapaku", r.JoistTopping, v => J(q => q.Topping = v), 40, 200), Unit("cm beton sipër")), null, 84));
        c.Children.Add(Wrap($"Hapi i travetave {Cm(r.JoistBlock + r.JoistRib)} cm · h = {Cm(h)} = {Cm(h - r.JoistTopping)} + {Cm(r.JoistTopping)}", Ui.Sub, 11));
    }

    void ScopeCard(PlanEl e)
    {
        // trau, soleta, shkalla te kati jo tip: të dy zgjedhjet janë i njëjti kat
        if (e.Cat is not (Cat.Column or Cat.Wall) && _ed.Scope(e, true) == _ed.Level.Name) return;
        var c = Card("Vlen për");
        // te kolona dhe muri lartësia e treguar është e gjithë kolonës ose vetëm e këtij kati
        void All(bool v) { _ed.All = v; if (!_ed.Busy && e.Cat is Cat.Column or Cat.Wall) RefreshRight(); }
        c.Children.Add(Radio(_ed.Scope(e, true), _ed.All, () => All(true), "vlen"));
        c.Children.Add(Radio(_ed.Scope(e, false), !_ed.All, () => All(false), "vlen"));
        if (e.Cat == Cat.Column)
        {
            c.Children.Add(Ui.T("Trarët pingul me lëvizjen", 11, false, Ui.Sub, new Thickness(0, 6, 0, 0)));
            c.Children.Add(Line(Radio("mbeten në aks", !_ed.Follow, () => { _ed.Follow = false; Again(); }, "ndjek"), Radio("ndjekin kolonën", _ed.Follow, () => { _ed.Follow = true; Again(); }, "ndjek")));
        }
        void Again() { if (_ed.Busy) _ed.Move(_ed.Cursor, 0.001); }
    }

    void SnapCard()
    {
        var c = Card("Ngjitja (F3) · Orto (F8)", "si në AutoCAD");
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        foreach (var (m, n) in new[] { (SnapMode.End, "□ Fundi / cepi"), (SnapMode.Mid, "△ Mesi"), (SnapMode.Center, "○ Qendra"), (SnapMode.Cross, "✕ Kryqëzimi"), (SnapMode.Perp, "⊥ Pingul"), (SnapMode.Face, "▭ Faqja e elementit"), (SnapMode.Axis, "⌖ Akset") })
        {
            var b = new CheckBox { Content = n, IsChecked = (_ed.Modes & m) != 0, IsEnabled = _ed.SnapOn, Margin = new Thickness(0, 2, 4, 2) };
            b.Click += (_, _) => _ed.Modes ^= m;
            g.Children.Add(b);
        }
        c.Children.Add(g);
    }

    void KeysCard()
    {
        var c = Card("Tastet");
        c.Children.Add(Wrap("Enter pranon · Esc anulon · Tab: distanca → këndi\nShift = orto për një çast · Ctrl gjatë lëvizjes = kopje\nShigjetat 1 cm (Shift 10 cm) · Ctrl+Z / Ctrl+Y", Ui.Sub, 11.5));
    }

    // ================================================================= ndikimi

    void FxCard(PlanEl e)
    {
        var (card, body, right) = Ui.Card(e.Cat == Cat.Column ? "Çfarë ndjek kolonën" : "Çfarë ndryshon bashkë");
        _fx = body; _fxRight = right; _right.Children.Add(card); FillEffects();
    }

    void FillEffects()
    {
        if (_fx is null) return;
        var r = _ed.Preview ?? _ed.Last; _fx.Children.Clear();
        if (_fxRight is not null) _fxRight.Text = _ed.Preview is not null ? "live" : _ed.Last is not null ? "ndryshimi i fundit" : "";
        if (r is null) { _fx.Children.Add(Wrap("Lëvize elementin: këtu duken trarët që zgjaten, soletat që ndjekin dhe ekscentricitetet.", Ui.Sub, 11.5)); return; }
        if (!r.Ok) { _fx.Children.Add(Wrap(r.Error, Ui.Red)); return; }
        if (r.Effects.Count == 0) { _fx.Children.Add(Wrap("Asgjë tjetër nuk ndryshon.", Ui.Sub)); return; }
        foreach (var x in r.Effects.Take(14)) _fx.Children.Add(EffectRow(x));
        if (r.Effects.Count > 14) _fx.Children.Add(Ui.T($"… edhe {r.Effects.Count - 14}", 11, false, Ui.Sub));
    }

    static UIElement EffectRow(PlanEffect x)
    {
        var g = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        var c = x.Impact switch { Impact.Bad => Ui.Red, Impact.Warn => Ui.Orange, _ => Blue };
        var ic = Ui.T(x.Impact switch { Impact.Bad => "✗", Impact.Warn => "⚠", _ => "↔" }, 12, true, c); ic.Width = 20; DockPanel.SetDock(ic, Dock.Left); g.Children.Add(ic);
        var v = Ui.T(x.Value, 12, false, x.Impact == Impact.Info ? Ui.Ink : c); DockPanel.SetDock(v, Dock.Right); g.Children.Add(v);
        var t = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 6, 0) };
        t.Inlines.Add(new System.Windows.Documents.Run(x.Name) { FontWeight = FontWeights.SemiBold }); t.Inlines.Add(new System.Windows.Documents.Run(" " + x.What));
        g.Children.Add(t); return g;
    }

    void EffectsTab()
    {
        var (card, body, right) = Ui.Card("Pasojat e ndryshimit"); _fx = body; _fxRight = right; _right.Children.Add(card); FillEffects();
        var c = Card("Forcat");
        c.Children.Add(Wrap(_s.File.Ops.Count == 0 ? "Modeli është si te burimi." :
            "Forcat janë ende të modelit të vjetër. Pas ndryshimeve të mëdha bëji edhe te MIDAS-i (Eksporto → lista e ndryshimeve), rinise analizën dhe merr forcat përsëri.", _s.File.Ops.Count == 0 ? Ui.Sub : Ui.Orange));
    }

    // ================================================================= armimi dhe kontrolli

    ElementCheck? CheckOf(string id) => _built?.Checks.Where(c => c.Ids.Contains(id)).OrderByDescending(c => c.Status == Status.Fail).FirstOrDefault();
    bool Fresh => _builtFor == _s.Version;

    void RebarTab(PlanEl e, bool one)
    {
        var c = Card("Armimi", Fresh ? "" : "duke rillogaritur…");
        if (!one) { c.Children.Add(Wrap("Zgjidh një element.", Ui.Sub)); return; }
        var k = CheckOf(e.Id);
        c.Children.Add(Wrap(k is null ? "Ky element nuk ka kontroll armimi në program." : k.Provided.Length > 0 ? k.Provided : "Pa armim."));
        if (k is { AsReq: > 0 }) c.Children.Add(Wrap($"As e nevojshme {k.AsReq:0} mm² · e vendosur {k.AsProv:0} mm²", Ui.Sub));
        if (RebarKind(e) is { } kind)
        {
            var b = Ui.Flat($"Hap armimin ({Label(kind)})", primary: true); b.Margin = new Thickness(0, 6, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Left; b.Click += (_, _) => Guard("HAP", () => OpenRebar(e)); c.Children.Add(b);
        }
        else c.Children.Add(Wrap("Ky element nuk armohet më vete.", Ui.Sub, 11));
    }

    /// <summary>Dritarja e armimit të elementit (çdo komponent ka të vetën); një element i vizatuar tani njihet pas ruajtjes.</summary>
    string? RebarKind(PlanEl e) => ComponentKinds.For(_s.Live, Session.Rules, e.E)?.Key;
    static string Label(string kind) => ComponentKinds.Get(kind).Title;

    void CheckTab(PlanEl e, bool one)
    {
        if (!one) { Card("Kontrolli").Children.Add(Wrap("Zgjidh një element.", Ui.Sub)); return; }
        var k = CheckOf(e.Id);
        var c = Card("Kontrolli", Fresh ? k?.Section ?? "" : "duke rillogaritur…");
        if (k is null) { c.Children.Add(Wrap("Ky element nuk kontrollohet në program.", Ui.Sub)); return; }
        bool ok = k.Status == Status.Ok;
        c.Children.Add(new Border
        {
            Background = Ui.B(ok ? Ui.GreenSoft : Ui.RedSoft), BorderBrush = Ui.B(ok ? Ui.Green : Ui.Red), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 6),
            Child = new TextBlock { Text = (ok ? "✓ " : "✗ ") + k.Verdict + (k.Need.Length > 0 ? " · " + k.Need : ""), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, Foreground = Ui.B(ok ? Ui.Green : Ui.Red) },
        });
        foreach (var l in k.Lines.OrderBy(l => l.Ok))
        {
            var g = new DockPanel { Margin = new Thickness(0, 2, 0, 2), ToolTip = l.Ref };
            var ic = Ui.T(l.Ok ? "✓" : "✗", 12, true, l.Ok ? Ui.Green : Ui.Red); ic.Width = 18; DockPanel.SetDock(ic, Dock.Left); g.Children.Add(ic);
            var v = new TextBlock { Text = l.Text, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, MaxWidth = 190, TextAlignment = TextAlignment.Right, Foreground = Ui.B(l.Ok ? Ui.Ink : Ui.Red) }; DockPanel.SetDock(v, Dock.Right); g.Children.Add(v);
            g.Children.Add(new TextBlock { Text = l.Name, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 6, 0) });
            c.Children.Add(g);
        }
        if (e.Cat is Cat.Column or Cat.Beam or Cat.Wall && !(e.E.Profile is { } pr && pr.Kind != ShapeKind.Circle)) SuggestCard(e, ok);
    }

    void SuggestCard(PlanEl e, bool ok)
    {
        var c = Card("Seksioni sipas analizës", "hap 5 cm");
        if (_sug is not { } s || s.Id != e.Id || s.V != _s.Version)
        {
            if (!Fresh) { c.Children.Add(Wrap("Pret kontrollin e modelit të ri…", Ui.Sub)); return; }
            if (ok) { var b = Ui.Flat("Provo seksione të tjera"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Click += (_, _) => Suggest(e); c.Children.Add(b); return; }
            c.Children.Add(Wrap("duke provuar seksione më të mëdha…", Ui.Sub)); Suggest(e); return;
        }
        if (s.L.Count == 0) { c.Children.Add(Wrap("Për këtë formë seksioni nuk ka propozim.", Ui.Sub)); return; }
        string Sz(SectionOption o) => e.Cat == Cat.Wall ? $"t={Cm(o.B)}" : e.E.Profile is not null ? $"Ø{Cm(o.B)}" : $"{Cm(o.B)}×{Cm(o.H)}";
        for (int i = 0; i < s.L.Count; i++)
        {
            var o = s.L[i]; var g = new DockPanel { Margin = new Thickness(0, 2, 0, 2), ToolTip = o.Why.Length > 0 ? o.Why : null };
            var z = Ui.T((i == 0 ? "tani " : "") + Sz(o), 12, i == 0 || o.Ok); z.Width = 92; DockPanel.SetDock(z, Dock.Left); g.Children.Add(z);
            var v = Ui.T(o.Ok ? "kalon" : o.Status == Status.NoRebar ? "pa armim" : "nuk kalon", 12, true, Ui.Of(o.Status)); v.Width = 70; DockPanel.SetDock(v, Dock.Left); g.Children.Add(v);
            g.Children.Add(Ui.T(o.Provided, 11, false, Ui.Sub)); c.Children.Add(g);
        }
        var row = new WrapPanel { Margin = new Thickness(-4, 6, 0, 0) };
        foreach (var (o, i) in s.L.Skip(1).Where(o => o.Ok).Select((o, i) => (o, i)))
        { var b = Ui.Flat($"Zmadho në {Sz(o)}", primary: i == 0 && !ok); b.Click += (_, _) => Guard("ZMADHO", () => Enlarge(e, o)); row.Children.Add(b); }
        if (row.Children.Count > 0) c.Children.Add(row);
        else if (!ok) c.Children.Add(Wrap("Asnjë nga seksionet e provuara nuk kalon: duhet zgjidhje tjetër (më shumë kolona, mur, klasë më e lartë betoni).", Ui.Red));
        c.Children.Add(Wrap("Vlen për: " + _ed.Scope(e, _ed.All) + ". Pas zmadhimit ndryshon ngurtësia: rinise analizën te MIDAS-i dhe merr forcat përsëri.", Ui.Sub, 11));
    }

    void Enlarge(PlanEl e, SectionOption o)
    {
        _ed.Select(new[] { e.Id });
        if (!_ed.Resize(o.B, e.Cat == Cat.Wall || e.E.Profile is not null ? 0 : o.H)) Say(_ed.Message);
    }

    async void Suggest(PlanEl e)
    {
        string key = $"{e.Id}|{_s.Version}"; if (_sugRun == key || _built is null) return;
        _sugRun = key; _jobs++;
        try
        {
            var p = _built.Value.P; int v = _s.Version; var r = _s.Rules; var man = _s.ManualFor(_s.File); var ids = _ed.Group(e).Select(x => x.Id).ToList();
            var l = await Task.Run(() => { lock (Session.Gate) { var el = p.Elements.FirstOrDefault(x => x.Id == e.Id); return el is null ? new List<SectionOption>() : SectionSuggest.For(p, r, man, el, ids); } });
            if (_closed || v != _s.Version) return;
            _sug = (e.Id, v, l);
            if (_ed.One?.Id == e.Id && _tab == "Kontrolli") RefreshRight();
        }
        catch (Exception ex) { VkLog.Write("PLANI-SEKSIONI", ex); Say("GABIM te propozimi: " + ex.GetBaseException().Message); }
        finally { _jobs--; if (_sugRun == key) _sugRun = ""; Busy(); }
    }

    /// <summary>Zmadhon çdo element që nuk kalon në këtë kat, secilin te seksioni i parë që kalon. Një Ctrl+Z e kthen gjithë veprimin.</summary>
    async void EnlargeAll()
    {
        if (!Fresh || _built is null) { Say("Prit sa të mbarojë kontrolli i modelit të ri."); return; }
        _jobs++; IsEnabled = false; Say("duke provuar seksionet…");
        try
        {
            var p = _built.Value.P; int v = _s.Version; var r = _s.Rules; var man = _s.ManualFor(_s.File);
            var bad = _ed.Lv.Els.Where(e => !e.Below && _ck.TryGetValue(e.Id, out var c) && c.S == Status.Fail && e.Cat is Cat.Column or Cat.Beam or Cat.Wall && _ck.TryGetValue(e.Id, out var c2) && c2.S == Status.Fail).ToList();
            var jobs = new List<(PlanEl E, List<string> Ids)>(); var seen = new HashSet<string>();
            foreach (var e in bad) { var ids = _ed.Group(e).Select(x => x.Id).ToList(); if (!ids.Any(seen.Contains)) { seen.UnionWith(ids); jobs.Add((e, ids)); } }
            var found = await Task.Run(() => { lock (Session.Gate) return jobs.Select(j => (j.E, j.Ids, O: p.Elements.FirstOrDefault(x => x.Id == j.E.Id) is { } el ? SectionSuggest.For(p, r, man, el, j.Ids).Skip(1).FirstOrDefault(o => o.Ok) : null)).ToList(); });
            if (_closed || v != _s.Version) return;
            var ops = found.Where(f => f.O is not null).Select(f => new PlanOp
            {
                Kind = PlanKinds.Section, Ids = f.Ids, B = f.O!.B, H = f.E.Cat == Cat.Wall || f.E.E.Profile is not null ? 0 : f.O.H, Anchor = 4, Level = _level.Name,
                Text = $"{_s.Name(f.E.E)} → {(f.E.Cat == Cat.Wall ? $"t={Cm(f.O.B)}" : f.E.E.Profile is not null ? $"Ø{Cm(f.O.B)}" : $"{Cm(f.O.B)}×{Cm(f.O.H)}")} (analiza)",
            }).ToList();
            var none = found.Where(f => f.O is null).Select(f => _s.Name(f.E.E)).ToList();
            string rest = none.Count == 0 ? "" : $" Pa zgjidhje me zmadhim: {string.Join(", ", none.Take(5))}{(none.Count > 5 ? "…" : "")}.";
            if (ops.Count == 0) { Say("Asnjë element nuk u zmadhua." + rest); return; }
            var res = _ed.Apply(ops);
            Say(res ? $"U zmadhuan {ops.Count} elemente." + rest : _ed.Message);
        }
        catch (Exception ex) { VkLog.Write("PLANI-ZMADHO", ex); Say("GABIM: " + ex.GetBaseException().Message); }
        finally { IsEnabled = true; _jobs--; Busy(); _cv.Focus(); }
    }

    // ================================================================= element i ri / asgjë e zgjedhur

    void NewPanel()
    {
        var (t, sub) = _ed.Tool switch
        {
            PlanTool.Column => ("Kolonë e re", "kliko vendin"), PlanTool.Line => (_ed.Into == LineTo.None ? "Vijë e re" : $"{Cap(PlanEditor.NameOf(_ed.Into))} me vijë", LineForms.First(f => f.Form == _ed.LineForm).Name), PlanTool.Beam => ("Tra i ri", "dy pika"), PlanTool.Dig => ("Gërmim", _ed.DigForm switch { DigForm.Raft => "rreth radierit", DigForm.Rect => "dy cepa", _ => "kulmet me radhë" }), PlanTool.Stair => ("Shkallë e re", _ed.StairBoxNow ? "dy cepa" : "nisja dhe drejtimi"), PlanTool.Wall => (_ed.Basement ? "Mur bazamenti i ri" : "Mur i ri", "dy pika"), PlanTool.Slab => _ed.SlabForm == SlabForm.Cantilever ? ("Konsol i ri", "kliko skajin") : ("Soletë e re", _ed.SlabForm switch { SlabForm.Rect => "dy cepa", SlabForm.Circle => "qendra dhe rrezja", _ => "kulmet me radhë" }), PlanTool.Opening => ("Hapje në mur", "kliko murin"), _ => ("Çarje në soletë", "dy cepa"),
        };
        _rightHead.Children.Add(Line(Ui.T(t, 16, true), Ui.T(sub, 12, false, Ui.Sub, new Thickness(10, 3, 0, 0))));
        void Set(Action f) { f(); if (_ed.Tool == PlanTool.Column || _ed.Busy) _ed.Move(_ed.Cursor, 0.001); RefreshRight(); }
        switch (_ed.Tool)
        {
            case PlanTool.Column:
            {
                ColumnForm(Set);
                var g = Card("Pika bazë", "ku bie kursori");
                g.Children.Add(Line(Five(_ed.Grip, i => Set(() => _ed.Grip = i)), Wrap(PlanEl.GripNames[Math.Clamp(_ed.Grip, 0, 8)] + "\nTab: pika tjetër", Ui.Sub)));
                NewHeight(Set);
                var s = Card("Vlen për");
                s.Children.Add(Radio("të gjitha katet, si kolona më e afërt", _ed.All, () => _ed.All = true, "vlen")); s.Children.Add(Radio("vetëm " + _level.Name, !_ed.All, () => _ed.All = false, "vlen"));
                break;
            }
            case PlanTool.Beam:
            {
                Card("Seksioni").Children.Add(Ui.Row("b × h", Line(Num0("reB", _ed.BeamB, v => Set(() => _ed.BeamB = v), 150, 2000), Unit("×"), Num0("reH", _ed.BeamH, v => Set(() => _ed.BeamH = v), 150, 3000), Unit("cm")), null, 62));
                // 5 pikat e seksionit: majtas = faqja e jashtme, djathtas = e brendshme; poshtë = trau i përmbysur
                var c = Card("Pika e vendosjes", "vija që klikon");
                int on = _ed.Loc == LineLoc.Mid ? 4 : (_ed.Loc == LineLoc.Outer ? 0 : 2) + (_ed.Upstand ? 0 : 6);
                c.Children.Add(Line(Five(on, i => Set(() => { _ed.Loc = i == 4 ? LineLoc.Mid : i % 3 == 0 ? LineLoc.Outer : LineLoc.Inner; _ed.Upstand = i < 3; })),
                                    Wrap($"{_ed.LocName}\n{(_ed.Upstand ? "fundi me fundin e soletës" : "maja me soletën")}\nTab: pika tjetër", Ui.Sub)));
                c.Children.Add(Ui.T("majtas: jashtë · djathtas: brenda objektit", 11, false, Ui.Sub, new Thickness(0, 4, 0, 0)));
                c.Children.Add(Ui.Row("Largësia", Line(Num0("vijaLarg", _ed.LocOff, v => Set(() => _ed.LocOff = v), -5000, 5000), Unit("cm")), null, 62));
                var d = Card("Me një vijë");
                d.Children.Add(Check("ndahet te çdo kolonë dhe mur", "vijaNdaj", _ed.Split, v => Set(() => _ed.Split = v)));
                d.Children.Add(Check("vazhdon nga skaji i fundit", "vijaVazhdo", _ed.ChainBeams, v => _ed.ChainBeams = v));
                Storeys0(); break;
            }
            case PlanTool.Wall:
            {
                Card("Trashësia").Children.Add(Ui.Row("t", Line(Num0("reB", _ed.WallT, v => Set(() => _ed.WallT = v), 100, 2000), Unit("cm")), null, 62));
                var c = Card("Vija e vendosjes", "Tab e ndërron");
                foreach (var (l, n, id) in new[] { (LineLoc.Mid, "mesi i murit", "vijaMesi"), (LineLoc.Outer, "faqja e jashtme (muri rritet brenda)", "vijaJashte"), (LineLoc.Inner, "faqja e brendshme (muri rritet jashtë)", "vijaBrenda") })
                {
                    var r = Radio(n, _ed.Loc == l, () => Set(() => _ed.Loc = l), "vija"); System.Windows.Automation.AutomationProperties.SetAutomationId(r, id); c.Children.Add(r);
                }
                c.Children.Add(Ui.Row("Largësia", Line(Num0("vijaLarg", _ed.LocOff, v => Set(() => _ed.LocOff = v), -5000, 5000), Unit("cm")), null, 62));
                c.Children.Add(Check("vazhdon nga skaji i fundit", "vijaVazhdo", _ed.ChainWalls, v => _ed.ChainWalls = v));
                NewHeight(Set);
                var s = Card("Vlen për");
                s.Children.Add(Radio(_ed.Basement ? "të gjitha katet nën tokë" : "të gjitha katet, si kolona më e afërt", _ed.All, () => _ed.All = true, "vlen")); s.Children.Add(Radio(_ed.Basement ? "vetëm një kat nëntokë" : "vetëm " + _level.Name, !_ed.All, () => _ed.All = false, "vlen"));
                if (_ed.Basement) Card("Muri i bazamentit").Children.Add(Wrap("Kliko perimetrin me radhë. Dheu është jashtë; muri armohet si tip (MP) me hidroizolimin, drenazhin dhe fugën e betonimit te fleta e bazamentit.", Ui.Sub, 11));
                break;
            }
            case PlanTool.Slab:
                NewSlabForm(Set);
                SlabCard(_ed.NewSlab, _ed.SlabH, _ed.NewJoist, (k, h, j) => { _ed.NewSlab = k; _ed.SlabH = h; _ed.NewJoist = j; RefreshRight(); }, null);
                Storeys0(); break;
            case PlanTool.Opening: NewOpeningPanel(Set); break;
            case PlanTool.Line: NewLinePanel(Set); break;
            case PlanTool.Dig: NewDigPanel(Set); break;
            case PlanTool.Stair: NewStairPanel(Set); break;
            default:
                Card("Si vizatohet").Children.Add(Wrap("Kliko cepin e parë, pastaj cepin e dytë. Përmasat mund t'i shkruash: 80 Tab 60 Enter = 80×60 cm. Hapja pret soletën dhe armimi rreth saj llogaritet vetë. Një hapje kliko dhe Del e fshin.")); break;
        }
        SnapCard();
    }

    void Nothing()
    {
        if (_ed.SelHole is not null)
        {
            _rightHead.Children.Add(Ui.T("Hapje në soletë", 16, true));
            var d = Card("Hapja"); d.Children.Add(Wrap("M ose butoni Lëviz e zhvendos · Del e fshin.", Ui.Sub));
            var b = Ui.Flat("Fshi hapjen", outlineRed: true); b.HorizontalAlignment = HorizontalAlignment.Left; b.Click += (_, _) => Guard("FSHI", () => _ed.Delete()); d.Children.Add(b);
            SnapCard(); return;
        }
        _rightHead.Children.Add(Line(Ui.T(_level.Name, 16, true), Ui.T(Num.Level(_level.Elev), 13, false, Ui.Sub, new Thickness(10, 2, 0, 0))));
        var c = Card("Kati");
        foreach (var g in _ed.Lv.Els.Where(e => !e.Below).GroupBy(e => e.Cat).OrderBy(g => g.Key))
        {
            var kinds = g.Key is Cat.Column or Cat.Beam ? string.Join(", ", g.GroupBy(e => e.E.Profile is { Kind: ShapeKind.Circle } ? $"Ø{Cm(e.E.B)}" : $"{Cm(e.E.B)}×{Cm(e.E.H)}").OrderByDescending(x => x.Count()).Take(4).Select(x => x.Key)) : string.Join(", ", g.Select(e => $"{(e.Plate ? "h=" : "t=")}{Cm(e.E.B)}").Distinct().Take(4));
            c.Children.Add(Ui.Row(Cap(CatName(g.Key, g.Count())), Ui.T(g.Count().ToString(), 12, true), g.Key == Cat.Stair ? null : Ui.T(kinds, 11, false, Ui.Sub, new Thickness(12, 0, 0, 0)), 84));
        }
        LinksFloor(); DigsFloor(); SnapCard(); KeysCard();
    }

    // ================================================================= shënimet

    void NotesPanel()
    {
        _rightHead.Children.Add(Line(Ui.T("Shënimet", 16, true), Ui.T("etiketat dhe kuotat e planit", 12, false, Ui.Sub, new Thickness(10, 3, 0, 0))));
        void Do(Action<PlanNotes> f) => Guard("SHËNIMET", () => { _s.EditNotes(f); NotesChanged(); });
        Button Small(string t, string tip, Action go) { var b = Ui.Flat(t); b.Padding = new Thickness(7, 1, 7, 1); b.Margin = new Thickness(2, 0, 0, 0); b.ToolTip = tip; b.Click += (_, _) => go(); return b; }
        if (_cv.Note is { } n)
        {
            var l = _cv.Notes.ToList(); bool many = l.Count > 1, label = l.Any(_cv.Pick.CanTurn);
            string cls = PlanNotes.ClassOf(n); _s.Notes.Items.TryGetValue(n, out var ed); double sc = ed?.Scale ?? 1;
            var c = Card(many ? $"{l.Count} shënime të zgjedhura" : "Shënimi i zgjedhur", many ? "e para = referenca" : PlanNotes.Name(cls));
            string Txt(string k) => string.Join(" ", _cv.Pick.Items(k).OfType<Text>().Select(t => t.S)) is { Length: > 0 } s ? s : $"rresht me {_cv.Pick.Items(k).OfType<Dim>().Count()} kuota";
            c.Children.Add(Wrap(many ? string.Join(" · ", l.Take(6).Select(Txt)) + (l.Count > 6 ? " …" : "") : Txt(n)));
            void Each(Action<NoteEdit> f, IEnumerable<string>? of = null) => Do(x => { foreach (var k in of ?? l) x.Edit(k, f); });
            if (!many) c.Children.Add(Ui.Row("Zhvendosja", Ui.T(ed is null ? "0" : _cv.Pick.DimNormal(n) is not null ? $"{Num.F(new P2(ed.Dx, ed.Dy).Len, "0.#")} mm paralel" : $"{Num.F(ed.Dx, "0.#")}; {Num.F(ed.Dy, "0.#")} mm" + (ed.Mid ? " nga qendra" : ""), 12), null, 84));
            c.Children.Add(Ui.Row("Madhësia", Line(Small("A−", "Zvogëlo", () => Each(y => y.Scale = Math.Max(0.4, y.Scale - 0.1))), Ui.T($"{sc * 100:0}%", 12, true, null, new Thickness(8, 0, 6, 0)), Small("A+", "Zmadho", () => Each(y => y.Scale = Math.Min(2.5, y.Scale + 0.1)))), null, 84));
            if (label)
            {
                var first = l.First(_cv.Pick.CanTurn); double rot = _cv.Pick.Pose(first).Rot;
                var tb = new TextBox { Text = Num.F(rot, "0.#"), Width = 46, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Këndi i shkrimit në gradë (Enter)" };
                System.Windows.Automation.AutomationProperties.SetAutomationId(tb, "kendi_etiketes");
                tb.KeyDown += (_, e) =>
                {
                    if (e.Key != System.Windows.Input.Key.Enter) return; e.Handled = true;
                    if (double.TryParse(tb.Text.Replace(',', '.').Trim('°', ' '), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) && Math.Abs(v) <= 360) Guard("SHËNIMET", () => TurnNotes(l, PlanNotePick.Upright(v)));
                    else Say("Këndi nuk lexohet: shkruaj p.sh. 90 ose 21.3");
                };
                c.Children.Add(Ui.Row("Rrotullimi", Line(tb, Ui.T("°", 12, false, null, new Thickness(2, 0, 4, 0)), Small("0°", "Horizontale", () => TurnNotes(l, 0)), Small("90°", "Vertikale (R)", () => TurnNotes(l, 90)), Small("Sipas elementit", "Në drejtimin e traut, murit ose soletës", () => AlongElement(l))), null, 84));
                bool mid = l.Where(_cv.Pick.CanTurn).All(k => _s.Notes.Items.TryGetValue(k, out var q) && q.Mid);
                c.Children.Add(Ui.Row("Vendi", Line(Small(cls == PlanNotes.Slab ? "Në qendër të soletës" : "Në qendër të elementit", "Etiketa shkon në qendër dhe e ndjek elementin kur ndryshon", () => ToMiddle(l, true)), mid ? Small("Vendi i programit", "Heq vendosjen në qendër", () => ToMiddle(l, false)) : Ui.T("", 11)), null, 84));
            }
            else c.Children.Add(Wrap("Kuota lëviz vetëm paralel, brenda elementit që mat" + (cls == PlanNotes.Span ? "; drita matet sërish në vendin e ri." : "."), Ui.Sub, 11));
            if (many)
            {
                var al = new WrapPanel { Margin = new Thickness(-2, 6, 0, 0) };
                foreach (var (t, how, tip) in new[] { ("Majtas", NoteAlign.Left, "Skajet e majta me të parën"), ("Qendër |", NoteAlign.CenterX, "Një mbi një"), ("Djathtas", NoteAlign.Right, "Skajet e djathta me të parën"), ("Lart", NoteAlign.Top, "Skajet e sipërme me të parën"), ("Qendër —", NoteAlign.CenterY, "Në një rresht"), ("Poshtë", NoteAlign.Bottom, "Skajet e poshtme me të parën") })
                    al.Children.Add(Small(t, tip, () => Guard("SHËNIMET", () => AlignNotes(how))));
                c.Children.Add(Wrap("Rreshto me të parën", Ui.Sub, 11)); c.Children.Add(al);
            }
            var row = new WrapPanel { Margin = new Thickness(-2, 6, 0, 0) };
            row.Children.Add(Small("Fike", many ? "Të zgjedhurat (Del)" : "Vetëm këtë (Del)", () => Each(y => y.Off = true)));
            row.Children.Add(Small("Kthe në vend", "Vendi, këndi dhe madhësia automatike", () => Do(x => { foreach (var k in l) x.Items.Remove(k); })));
            if (!many) row.Children.Add(Small("Fike të gjitha si kjo", PlanNotes.Name(cls), () => Do(x => x.SetOff(cls, true))));
            row.Children.Add(Small("Zgjidh të gjitha si kjo", PlanNotes.Name(cls), () => _cv.PickNotes(l.Concat(_cv.Pick.Keys.Where(k => PlanNotes.ClassOf(k) == cls)))));
            c.Children.Add(row);
        }
        var rh = _cv.Pick.Keys.Where(k => PlanNotes.ClassOf(k) == PlanNotes.Slab).ToList();
        if (rh.Count > 0 && _cv.Notes.Count == 0)
        {
            var c = Card("Rombet e soletave", $"{rh.Count} te ky plan"); var row = new WrapPanel { Margin = new Thickness(-2, 0, 0, 0) };
            row.Children.Add(Small("Të gjitha në qendër të soletës", "Çdo romb në qendër të panelit të vet", () => Guard("SHËNIMET", () => ToMiddle(rh))));
            if (rh.Any(k => _s.Notes.Items.TryGetValue(k, out var q) && q.Mid)) row.Children.Add(Small("Vendi i programit", "Rombet larg kuotave dhe etiketave", () => Guard("SHËNIMET", () => ToMiddle(rh, false))));
            c.Children.Add(row);
        }
        var all = Card("Të gjitha sipas llojit", "shiko · madhësia");
        foreach (var (key, name, _) in PlanNotes.Classes)
        {
            bool off = _s.Notes.Off.Contains(key); double sc = _s.Notes.ScaleOf(key); int moved = _s.Notes.Items.Keys.Count(k => PlanNotes.ClassOf(k) == key);
            bool here = off || _cv.Pick.Keys.Any(k => PlanNotes.ClassOf(k) == key); if (!here && sc == 1 && moved == 0) continue;
            var g = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var bt = Line(Small("A−", "Zvogëlo të gjitha", () => Do(x => x.SetScale(key, Math.Round(sc - 0.1, 2)))), Ui.T($"{sc * 100:0}%", 11.5, sc != 1, null, new Thickness(6, 0, 4, 0)), Small("A+", "Zmadho të gjitha", () => Do(x => x.SetScale(key, Math.Round(sc + 0.1, 2)))));
            DockPanel.SetDock(bt, Dock.Right); g.Children.Add(bt);
            var cb = new CheckBox { Content = name + (moved > 0 ? $"  ({moved} me dorë)" : ""), IsChecked = !off, VerticalAlignment = VerticalAlignment.Center };
            cb.Click += (_, _) => Do(x => x.SetOff(key, !off));
            g.Children.Add(cb); all.Children.Add(g);
        }
        if (_s.Notes.Off.Count + _s.Notes.Items.Values.Count(x => x.Off) > 0) all.Children.Add(Wrap("Shënimet e fikura nuk dalin as në fletë, as në DWG / PDF.", Ui.Sub, 11));
        var h = Card("Si punohet");
        h.Children.Add(Wrap("Zvarrit etiketën me maus (Shift: vetëm X ose Y); doreza e rrethit mbi të e rrotullon (Shift: kënd i lirë), R e kthen 0° / 90°. Ctrl ose dritarja me maus zgjedh disa bashkë. Rreshti i kuotave lëviz vetëm paralel, pa dalë nga elementi që mat. Etiketa e larguar merr vijë drejt elementit. Vlen edhe për fletën K-SP, DWG dhe PDF.", Ui.Sub, 11.5));
        var re = Ui.Flat("Kthe të gjitha shënimet"); re.IsEnabled = !_s.Notes.Plain; re.Click += (_, _) => Do(x => x.Reset()); _rightFoot.Children.Add(re);
        var ok = Ui.Flat("Mbaro (Esc)", primary: true); ok.Click += (_, _) => Guard("KAP", () => NotesMode(false)); _rightFoot.Children.Add(ok);
    }

    // ================================================================= menuja e djathtë dhe kalimi te armimi

    /// <summary>Klik i djathtë: armimi i elementit, zmadhimi sipas analizës, veprimet.</summary>
    void Menu(PlanEl? e)
    {
        var m = new ContextMenu();
        MenuItem I(string h, string key, Action go, bool bold = false, bool on = true)
        {
            var i = new MenuItem { Header = h, InputGestureText = key, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, IsEnabled = on };
            i.Click += (_, _) => Guard("MENUJA", go); m.Items.Add(i); return i;
        }
        // etiketa nën mausin kapet direkt, pa kaluar më parë te "Shënimet"
        void NoteItem()
        {
            if (_seg != "Plani" || _cv.NoteUnder is not { } k) return;
            string t = string.Join(" ", _cv.Pick.Items(k).OfType<Text>().Select(x => x.S)); if (t.Length > 26) t = t[..25] + "…";
            I(t.Length > 0 ? $"Kap etiketën \"{t}\"" : "Kap këtë rresht kuotash", "", () => { NotesMode(true); _cv.PickNote(k); }); m.Items.Add(new Separator());
        }
        if (_cv.NotesMode)
        {
            if (_cv.Note is { } nn && _cv.Pick.CanTurn(nn))
            {
                var l = _cv.Notes.ToList();
                I(PlanNotes.ClassOf(nn) == PlanNotes.Slab ? "Në qendër të soletës" : "Në qendër të elementit", "", () => ToMiddle(l), true);
                I("Rrotullo 0° / 90°", "R", () => NoteKey(Key.R, false)); I("Sipas drejtimit të elementit", "", () => AlongElement(l)); m.Items.Add(new Separator());
            }
            if (_cv.Note is { } n) { I("Fike këtë shënim", "Del", () => NoteKey(Key.Delete, false)); I("Fike të gjitha si kjo", "", () => { _s.EditNotes(x => x.SetOff(PlanNotes.ClassOf(n), true)); NotesChanged(); }); I("Kthe në vend", "", () => { _s.EditNotes(x => x.Items.Remove(n)); NotesChanged(); }); m.Items.Add(new Separator()); }
            I("Mbaro shënimet", "Esc", () => NotesMode(false));
        }
        else if (e is null)
        {
            NoteItem();
            I("Gjithë plani", "", () => _cv.Fit());
            I("Shiko në 3D", "", () => Segment("3D")); I("Shiko fletën", "", () => Segment("Fleta"));
            m.Items.Add(new Separator());
            I("Kap shënimet (etiketat, kuotat)", "", () => NotesMode(true));
            I("Kontrolli me ngjyra", "", () => CheckMode(!_check));
            m.Items.Add(new Separator());
            I("Zbraps", "Ctrl+Z", Undo, false, _s.CanUndo); I("Përsërit", "Ctrl+Y", Redo, false, _s.CanRedo);
        }
        else
        {
            var head = new StackPanel(); head.Children.Add(Ui.T($"{_s.Name(e.E)} · {Describe(e.E)} · {_level.Name}", 12.5, true));
            if (_ck.TryGetValue(e.Id, out var c)) head.Children.Add(Ui.T(c.S == Status.Fail ? "Nuk kalon: " + c.Why : c.S == Status.Ok ? "Kalon" : "Pa armim", 11.5, true, Ui.Of(c.S)));
            m.Items.Add(new MenuItem { Header = head, IsHitTestVisible = false, StaysOpenOnClick = true }); m.Items.Add(new Separator());
            NoteItem();
            if (RebarKind(e) is { } kind) I($"Hap armimin ({Label(kind)})", "", () => OpenRebar(e), true);
            if (c.S == Status.Fail && _ck.ContainsKey(e.Id) && e.Cat is Cat.Column or Cat.Beam or Cat.Wall && c.S == Status.Fail)
                I("Zmadho sipas analizës…", "", () => { _tab = "Kontrolli"; RefreshRight(); });
            // elementet e lidhura: trarët mbi kolonë, kolonat e traut
            foreach (var b in Linked(e).Take(6)) I($"Zgjidh {_s.Name(b.E)}", "", () => { _ed.Select(new[] { b.Id }); RefreshRight(); });
            if (_ed.Stair is { Spec: { } sp }) foreach (var (ld, i) in _ed.Stair.Els.Where(x => !Vk.Core.Analysis.StairForms.IsFlight(x) && _ed.Lv.Get(x.Id) is not null).Select((x, i) => (x, i))) I(sp.Legs.Count > 2 ? $"Kontura e sheshpushimit {i + 1}" : "Kontura e sheshpushimit", "", () => { _ed.Select(new[] { ld.Id }); RefreshRight(); });
            I("Zgjidh të gjitha si ky", "", () => { _ed.SelectLike(e); RefreshRight(); });
            if (_seg != "3D") I("Shiko në 3D", "", () => Segment("3D")); else I("Shiko në plan", "", () => { Segment("Plani"); GoTo(e.Id); });
            m.Items.Add(new Separator());
            if (_seg == "Plani") { I("Lëviz", "M", () => Tool(PlanTool.Move)); I("Kopjo", "C", () => Tool(PlanTool.Copy)); I("Kopjo në kate…", "", () => CopyFloors(_ed.Selected.ToList())); if (e.Line) I("Shtrij skajin", "S", () => Tool(PlanTool.Stretch)); I("Rrotullo", "R", () => Tool(PlanTool.Rotate)); }
            if (_seg == "Plani" && _ed.Crossing().Count > 0) I("Ndaje te kolonat", "", SplitNow);
            I("Fshi", "Del", () => _ed.Delete());
        }
        m.PlacementTarget = this; m.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint; m.IsOpen = true;
    }

    /// <summary>Elementet që takojnë këtë në plan: trarët e kolonës, mbështetjet e traut.</summary>
    IEnumerable<PlanEl> Linked(PlanEl e)
    {
        bool Near(PlanEl v, PlanEl b) => Geo.Inside(v.Poly, b.A) || Geo.Inside(v.Poly, b.B) || Geo.DistToPoly(v.Poly, b.A) < 60 || Geo.DistToPoly(v.Poly, b.B) < 60;
        return e.Cat switch
        {
            Cat.Column or Cat.Wall => _ed.Lv.Els.Where(b => b.Cat == Cat.Beam && Near(e, b)),
            Cat.Beam => _ed.Lv.Els.Where(v => v.Cat is Cat.Column or Cat.Wall && !v.Below && Near(v, e)),
            _ => Array.Empty<PlanEl>(),
        };
    }

    /// <summary>Kalon te dritarja e armimit të elementit. Ndryshimet e paruajtura ruhen më parë, që armimi të jetë i modelit të ri.</summary>
    void OpenRebar(PlanEl e)
    {
        if (RebarKind(e) is not { } kind) { _tab = "Armimi"; RefreshRight(); return; }
        void Go()
        {
            // pas ruajtjes lloji mund të ketë ndryshuar (muri u bë pjesë e kafazit); soleta e katit tip gjendet nga përfaqësuesja
            var p = Session.Project!;
            string k = p.Elements.FirstOrDefault(x => x.Id == e.Id) is { } now && ComponentKinds.For(p, Session.Rules, now) is { } q ? q.Key : kind;
            if (!Shell.Has(k)) { _tab = "Armimi"; RefreshRight(); return; }
            string grid = e.Cat == Cat.Column ? Vk.Core.Analysis.GridRef.Label(_s.Live, e.A) : "";
            Shell.Open(k, grid.Length > 0 ? grid : Vk.Core.Analysis.Columns.BaseMark(e.E.Mark), e.Id);
        }
        if (_s.Dirty) SaveThen(Go); else Go();
    }
}
