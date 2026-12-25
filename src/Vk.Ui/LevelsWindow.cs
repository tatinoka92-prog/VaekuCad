using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Moduli "Katet": sa kate ka, lartësitë dhe emrat; kat i ri sipër, poshtë ose në mes; prerja e objektit ndjek çdo shifër.
/// "Zbato" i kalon te modeli me një veprim të vetëm (një Ctrl+Z).
/// </summary>
sealed class LevelsWindow : Window
{
    static readonly Color Blue = Color.FromRgb(21, 101, 192);

    readonly PlanEditor _ed; LevelTable _t; LevelRow? _sel;
    readonly StackPanel _rows = new(); readonly List<RowUi> _ui = new();
    readonly SectionView _view; readonly TextBlock _note = new() { FontSize = 11.5, TextWrapping = TextWrapping.Wrap };
    readonly StackPanel _fx = new(); readonly Button _ok = Ui.Flat("Zbato", primary: true);
    readonly TextBox _above, _below, _typ; readonly ComboBox _under = new() { Width = 128, Height = 24, ItemsSource = new[] { "KATI -1, KATI -2", "NËNTOKA -1, -2" }, SelectedIndex = 0, VerticalAlignment = VerticalAlignment.Center };
    bool _busy;

    sealed record RowUi(LevelRow R, Border Frame, TextBox Name, TextBox Height, TextBox Elev, TextBlock What);

    /// <summary>Hap dritaren; true = katet u ndryshuan.</summary>
    public static bool Ask(Window owner, PlanEditor ed) => new LevelsWindow(ed) { Owner = owner }.ShowDialog() == true;

    LevelsWindow(PlanEditor ed)
    {
        _ed = ed; _t = ed.S.Levels(); _t.Tower = Own(ed); _view = new SectionView(ed.S.Live, r => Pick(r));
        Title = "Vaeku Studio – Katet"; Width = 1130; Height = 740; MinWidth = 920; MinHeight = 480; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Ui.B(Ui.Paper); FontFamily = new FontFamily("Segoe UI"); ShowInTaskbar = false; Ui.Theme(this);
        _above = Box("katet_mbi", 44, "Sa kate ka mbi përdhesë", Count); _below = Box("katet_nen", 44, "Sa nëntoka ka", Count);
        _typ = Box("katet_tip", 54, "Lartësia që marrin katet e reja (cm)", () => { });
        var last = _t.Shown.LastOrDefault(r => _t.Height(r) is not null && !LevelTable.IsRoof(r.Name)); _typ.Text = Cm(last is null ? 3000 : _t.Height(last)!.Value);

        var root = new DockPanel { Margin = new Thickness(16, 12, 16, 14) };
        var head = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) }; DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);
        head.Children.Add(Ui.T("Katet", 18, true, null, new Thickness(0, 0, 24, 0)));
        void Counter(string label, TextBox b, Func<int> now, Action<int> set)
        {
            head.Children.Add(Ui.T(label, 12, false, Ui.Sub, new Thickness(0, 0, 6, 0)));
            foreach (var (s, d) in new[] { ("−", -1), ("+", 1) })
            {
                var k = Small(s, d < 0 ? "Një kat më pak" : "Një kat më shumë", () => set(Math.Max(0, now() + d))); AutomationProperties.SetAutomationId(k, AutomationProperties.GetAutomationId(b) + (d < 0 ? "_minus" : "_plus"));
                if (d > 0) head.Children.Add(b); head.Children.Add(k);
            }
            head.Children.Add(new Border { Width = 18 });
        }
        if (_t.Towers is { Count: > 0 } tws)
        {
            // çdo kullë ka katet e veta: tabela tregon të përbashkëtat dhe ato të kullës së zgjedhur
            var cb = new ComboBox { Height = 24, MinWidth = 110, ItemsSource = tws, SelectedItem = _t.Tower, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0), ToolTip = "Katet e cilës kullë shihen; nëntoka është e përbashkët. Kullat tip ndjekin origjinalin." };
            AutomationProperties.SetAutomationId(cb, "katet_kulla");
            cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is string t && t != _t.Tower) { _t.Tower = t; if (_sel is { } s && !_t.Shown.Contains(s)) _sel = _t.Shown.LastOrDefault(); Fill(); Refresh(); } };
            head.Children.Add(Ui.T("Kulla", 12, false, Ui.Sub, new Thickness(0, 0, 6, 0))); head.Children.Add(cb);
        }
        Counter("Mbi përdhesë", _above, () => _t.Above, n => SetCount(n, _t.Below)); Counter("Nëntoka", _below, () => _t.Below, n => SetCount(_t.Above, n));
        head.Children.Add(Ui.T("Lartësia e katit të ri", 12, false, Ui.Sub, new Thickness(0, 0, 6, 0))); head.Children.Add(_typ); head.Children.Add(Ui.T("cm", 12, false, Ui.Sub, new Thickness(5, 0, 0, 0)));

        var foot = new DockPanel { Margin = new Thickness(0, 10, 0, 0) }; DockPanel.SetDock(foot, Dock.Bottom); root.Children.Add(foot);
        var btns = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(btns, Dock.Right); foot.Children.Add(btns);
        var cancel = Ui.Flat("Anulo"); cancel.IsCancel = true; btns.Children.Add(cancel); btns.Children.Add(_ok);
        AutomationProperties.SetAutomationId(_ok, "katet_zbato"); _ok.Click += (_, _) => Apply();
        foot.Children.Add(_note);

        var body = new Grid(); root.Children.Add(body);
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(620) }); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var left = new DockPanel { Margin = new Thickness(0, 0, 10, 0) }; body.Children.Add(Frame(left));
        var tools = new WrapPanel { Margin = new Thickness(8, 8, 8, 6) }; DockPanel.SetDock(tools, Dock.Top); left.Children.Add(tools);
        Button Tool(string s, string id, string tip, Action go) { var b = Small(s, tip, go); b.Margin = new Thickness(0, 0, 6, 4); AutomationProperties.SetAutomationId(b, id); tools.Children.Add(b); return b; }
        Tool("+ Kat sipër", "katet_siper", "Kat i ri mbi atë të zgjedhur, me të njëjtën strukturë; katet sipër ngrihen", () => Rows(() => _sel = _t.AddAbove(Sel(), Typical())));
        Tool("+ Kat poshtë", "katet_poshte", "Kat i ri nën atë të zgjedhur; nën përdhesë katet poshtë zbresin", () => Rows(() => _sel = _t.AddBelow(Sel(), Typical())));
        Tool("+ Kat bosh", "katet_bosh", "Kat i ri sipër, pa elemente: vizatohet nga fillimi", () => Rows(() => _sel = _t.AddAbove(Sel(), Typical(), null, true)));
        Tool("Fshi katin", "katet_fshi", "Hiqet kati i zgjedhur me trarët, soletat, kolonat dhe muret e tij; të tjerët afrohen", () => Rows(() => { int i = _t.Rows.IndexOf(Sel()); if (_t.Remove(Sel()) is { } why) Say(why, true); _sel = _t.Rows[Math.Clamp(i, 0, _t.Rows.Count - 1)]; }));
        Tool("Emërto me radhë", "katet_emrat", "KATI -1, PERDHE, KATI 1, KATI 2 …; tarraca e mban emrin", () => Change(() => _t.AutoName(under: _under.SelectedIndex == 1 ? "NËNTOKA" : "KATI")));
        AutomationProperties.SetAutomationId(_under, "katet_nentoka"); _under.Margin = new Thickness(0, 0, 0, 4); tools.Children.Add(_under);
        var hd = Line(); DockPanel.SetDock(hd, Dock.Top); left.Children.Add(hd);
        foreach (var (s, c, a) in new[] { ("Emri", 0, HorizontalAlignment.Left), ("Lartësia cm", 1, HorizontalAlignment.Center), ("Kuota m", 2, HorizontalAlignment.Center), ("Struktura", 3, HorizontalAlignment.Left) })
        { var x = Ui.T(s, 11, true, Ui.Sub); x.HorizontalAlignment = a; Grid.SetColumn(x, c); hd.Children.Add(x); }
        left.Children.Add(new ScrollViewer { Content = _rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        var right = new DockPanel(); var rf = Frame(right); Grid.SetColumn(rf, 1); body.Children.Add(rf);
        var fx = new Border { Child = _fx, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(12, 8, 12, 8), MaxHeight = 190 }; DockPanel.SetDock(fx, Dock.Bottom); right.Children.Add(fx);
        right.Children.Add(_view);
        Content = root;
        if (_t.Rows.Any(r => r.Name.StartsWith("NËNTOK", StringComparison.OrdinalIgnoreCase))) _under.SelectedIndex = 1;
        _sel = _t.Shown.FirstOrDefault(r => r.Key == ed.Level.Id) ?? _t.Shown.LastOrDefault();
        Fill(); Refresh();
        Loaded += (_, _) => _ui.FirstOrDefault(u => u.R == _sel)?.Frame.BringIntoView();
    }

    /// <summary>Kulla e katit të hapur te plani (te kulla tip origjinali i saj); "" = projekt me një objekt.</summary>
    static string Own(PlanEditor ed)
    {
        if (ed.S.Live.Towers is not { Count: > 0 } l) return "";
        string t = ed.Level.Tower; if (l.FirstOrDefault(x => x.Name == t) is { Like.Length: > 0 } tip) t = tip.Like;
        return t.Length > 0 ? t : l[0].Name;
    }

    // ================================================================= pjesët

    static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");
    static bool Read(string s, out double v) => double.TryParse(s.Trim().Replace(',', '.').TrimStart('±', '+'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    static Border Frame(UIElement e) => new() { Child = e, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 10, 0) };

    static Button Small(string s, string tip, Action go)
    {
        var b = new Button { Content = s, Height = 24, MinWidth = 26, Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(2, 0, 2, 0), Background = Brushes.White, BorderBrush = Ui.B(Color.FromRgb(200, 200, 200)), Cursor = Cursors.Hand, ToolTip = tip };
        b.Click += (_, _) => go(); return b;
    }

    static Grid Line()
    {
        var g = new Grid { Margin = new Thickness(10, 3, 10, 3) };
        foreach (var w in new[] { new GridLength(210), new GridLength(84), new GridLength(84), new GridLength(1, GridUnitType.Star) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        return g;
    }

    /// <summary>Kuti që zbatohet me Enter ose kur largohesh prej saj.</summary>
    static TextBox Box(string id, double w, string tip, Action go)
    {
        var t = new TextBox { Width = w, Height = 24, TextAlignment = TextAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, BorderBrush = Ui.B(Ui.Line), ToolTip = tip };
        AutomationProperties.SetAutomationId(t, id);
        t.LostKeyboardFocus += (_, _) => go();
        t.KeyDown += (_, e) => { if (e.Key == Key.Enter) { go(); t.SelectAll(); e.Handled = true; } };
        t.GotKeyboardFocus += (_, _) => t.SelectAll();
        return t;
    }

    double? Typical() => Read(_typ.Text, out var v) && v is >= 10 and <= 2000 ? v * 10 : null;
    LevelRow Sel() => _sel is { } s && _t.Rows.Contains(s) ? s : _t.Shown[^1];

    // ================================================================= tabela

    void Fill()
    {
        _rows.Children.Clear(); _ui.Clear(); var shown = _t.Shown; int i = shown.Count;
        foreach (var r in Enumerable.Reverse(shown).ToList())
        {
            i--; var g = Line(); g.Margin = new Thickness(7, 2, 10, 2); RowUi? u = null;
            var name = Box($"kati_emri_{i}", double.NaN, "Emri i katit", () => { if (u!.Name.Text.Trim() != r.Name) Change(() => r.Name = u.Name.Text.Trim()); });
            name.TextAlignment = TextAlignment.Left; name.Padding = new Thickness(4, 0, 4, 0); name.HorizontalAlignment = HorizontalAlignment.Stretch; name.Margin = new Thickness(0, 0, 8, 0);
            var h = Box($"kati_lartesia_{i}", 74, "Nga ky kat te kati tjetër sipër. Mbi tokë ngrihen katet sipër, nën tokë zbresin ata poshtë.", () => { if (u!.Height.IsEnabled && u.Height.Text != Hs(r)) Value(u.Height.Text, 10, 3000, "Lartësia: shkruaj cm, nga 10 deri 3000", v => _t.SetHeight(r, v * 10)); });
            var z = Box($"kati_kuota_{i}", 74, "Kuota e këtij kati; të tjerët nuk lëvizin.", () => { if (u!.Elev.Text != Zs(r)) Value(u.Elev.Text, -200, 1500, "Kuota: shkruaj metra, p.sh. 6.25", v => _t.SetElev(r, Math.Round(v * 1000, 1))); });
            var what = Ui.T("", 11, false, Ui.Sub, new Thickness(8, 0, 0, 0)); what.TextTrimming = TextTrimming.CharacterEllipsis;
            foreach (var (e, c) in new (UIElement, int)[] { (name, 0), (h, 1), (z, 2), (what, 3) }) { Grid.SetColumn(e, c); g.Children.Add(e); }
            var f = new Border { Child = g, Background = Brushes.White, BorderThickness = new Thickness(3, 0, 0, 1) };
            f.PreviewMouseLeftButtonDown += (_, _) => Pick(r);
            name.GotKeyboardFocus += (_, _) => Pick(r); h.GotKeyboardFocus += (_, _) => Pick(r); z.GotKeyboardFocus += (_, _) => Pick(r);
            _ui.Add(u = new RowUi(r, f, name, h, z, what)); _rows.Children.Add(f);
        }
    }

    string Hs(LevelRow r) => _t.Height(r) is { } h ? Cm(h) : "–";
    static string Zs(LevelRow r) => Num.F(r.Elev / 1000, "0.00#");

    void Pick(LevelRow r) { if (_sel == r) return; _sel = r; Paint(); }

    void Paint()
    {
        foreach (var u in _ui)
        {
            bool on = u.R == _sel; u.Frame.Background = on ? Ui.B(Ui.RedSoft) : Brushes.White; u.Frame.BorderBrush = Ui.B(on ? Ui.Red : Ui.Line);
        }
        _view.Show(_t, _sel);
    }

    void Value(string s, double min, double max, string why, Action<double> set)
    {
        if (!Read(s, out var v) || v < min || v > max) { Refresh(); Say(why, true); return; }
        Change(() => set(v));
    }

    void Count()
    {
        if (_busy) return;
        if (!int.TryParse(_above.Text.Trim(), out var a) || !int.TryParse(_below.Text.Trim(), out var b) || a < 0 || b < 0 || a > 150 || b > 15) { Refresh(); Say("Numri i kateve: 0 deri 150 mbi përdhesë, 0 deri 15 nëntoka", true); return; }
        if (a != _t.Above || b != _t.Below) SetCount(a, b);
    }

    void SetCount(int above, int below) => Rows(() => _t.SetCount(above, below, Typical()));

    /// <summary>Ndryshon numrin e kateve; emrat që janë me radhë rinumërohen, ata të vetët (MEZANIN) mbeten.</summary>
    void Rows(Action f) => Change(() => { var word = _t.Pattern(); f(); if (word is not null) _t.AutoName(under: word); });

    /// <summary>Një ndryshim i tabelës: rreshtat, prerja dhe pasojat rifreskohen.</summary>
    void Change(Action f)
    {
        if (_busy) return;
        var before = _t.Rows.ToList(); string say = _note.Text; f();
        if (!before.SequenceEqual(_t.Rows)) Fill();
        Refresh(); if (_said) { _said = false; } else if (_note.Text == say) _note.Text = _note.Text;
    }
    bool _said;
    void Say(string s, bool bad = false) { _note.Text = s; _note.Foreground = Ui.B(bad ? Ui.Red : Ui.Sub); _said = true; }

    void Refresh()
    {
        _busy = true;
        try
        {
            _above.Text = _t.Above.ToString(CultureInfo.InvariantCulture); _below.Text = _t.Below.ToString(CultureInfo.InvariantCulture);
            var fl = _ed.S.Floors();
            foreach (var u in _ui)
            {
                var r = u.R; bool ren = r.Was is { } w && w.Name != r.Name; double? h = _t.Height(r); bool moved = r.Was is { } w2 && Math.Abs(w2.Elev - r.Elev) > 0.5;
                u.Name.Text = r.Name; u.Name.Foreground = Ui.B(r.New || ren ? Blue : Ui.Ink); u.Name.FontWeight = r == _t.Ground ? FontWeights.SemiBold : FontWeights.Normal;
                u.Height.Text = Hs(r); u.Height.IsEnabled = h is not null; u.Elev.Text = Zs(r); u.Elev.Foreground = Ui.B(r.New || moved ? Blue : Ui.Ink);
                u.What.Text = r.New ? r.Like is { } k ? $"i ri, si {_t.Rows.FirstOrDefault(x => x.Key == k)?.Name ?? k}" : "i ri, bosh" : r.Was is { } l && fl.FirstOrDefault(f => f.Has(l)) is { } f0 ? Holds(f0) : "bosh";
                u.What.Foreground = Ui.B(r.New ? Blue : Ui.Sub);
            }
            Paint(); Effects();
        }
        finally { _busy = false; }
    }

    static string Holds(PlanSheet.Floor f)
    {
        var l = new List<string>(); void N(int n, string s) { if (n > 0) l.Add($"{n} {s}"); }
        N(f.Cuts.Count(c => c.Column && !c.Below), "kol."); N(f.Beams.Count, "tra"); N(f.Slabs.Count, "sol."); N(f.Stairs.Count, "shk.");
        return l.Count > 0 ? string.Join(" · ", l) : "bosh";
    }

    /// <summary>Çfarë i ndodh modelit: provohet mbi një kopje, asgjë nuk ruhet derisa të shtypet "Zbato".</summary>
    void Effects()
    {
        _fx.Children.Clear(); _note.Foreground = Ui.B(Ui.Sub);
        string? err = _t.Error; var op = err is null ? _t.ToOp() : null; PlanResult? res = null;
        if (op is not null) { res = _ed.S.Try(new[] { op }).Res; err = res.Ok ? null : res.Error; }
        _ok.IsEnabled = op is not null && err is null;
        _note.Text = err is not null ? "Nuk zbatohet: " + err : op?.Text ?? "Shkruaj numrin e kateve, ose ndrysho emrin, lartësinë dhe kuotën te rreshti."; if (err is not null) _note.Foreground = Ui.B(Ui.Red);
        if (res is null || err is not null) { _fx.Children.Add(Ui.T(err is null ? "Pa ndryshime" : "", 11.5, false, Ui.Sub)); return; }
        var l = res.Effects.OrderByDescending(e => e.Impact).ToList();
        foreach (var e in l.Take(7))
            _fx.Children.Add(new TextBlock { Text = $"{(e.Impact == Impact.Bad ? "✗" : e.Impact == Impact.Warn ? "!" : "·")} {e.Name}: {e.What} {e.Value}".TrimEnd(), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(e.Impact == Impact.Bad ? Ui.Red : e.Impact == Impact.Warn ? Ui.Orange : Ui.Ink) });
        if (l.Count > 7) _fx.Children.Add(Ui.T($"… edhe {l.Count - 7}", 11, false, Ui.Sub));
    }

    void Apply()
    {
        if (Keyboard.FocusedElement is TextBox) _ok.Focus();
        if (!_ok.IsEnabled) return;
        if (_ed.SetLevels(_t)) DialogResult = true; else Say(_ed.Message, true);
    }

    // ================================================================= prerja

    /// <summary>Prerja skematike e objektit: katet në shkallë, kolonat dhe soletat e tyre, kuotat dhe lartësitë.</summary>
    sealed class SectionView : FrameworkElement
    {
        readonly Action<LevelRow> _pick; LevelTable? _t; LevelRow? _sel;
        readonly Dictionary<string, (double X0, double X1, List<double> Cols)> _ext = new(); double _x0, _x1;

        public SectionView(VkProject p, Action<LevelRow> pick)
        {
            _pick = pick; ClipToBounds = true; Cursor = Cursors.Hand; AutomationProperties.SetAutomationId(this, "katet_prerja");
            foreach (var l in p.Levels.OrderBy(l => l.Elev))
            {
                var lv = p.LevelsOf(l.Tower);
                bool In(Element e) => p.Towers is not { Count: > 0 } || l.Tower.Length == 0 || p.TowerOf(e)?.Name == l.Tower;
                var x = p.Of(Cat.Slab).Concat(p.Of(Cat.Foundation)).Where(e => e.Outline.Count > 2 && In(e) && PlanSheet.Owner(e, lv) == l).SelectMany(e => e.Outline.Select(q => q.X)).ToList();
                var up = p.Of(Cat.Column).Where(e => In(e) && Math.Min(e.P1.Z, e.P2.Z) < l.Elev + 700 && Math.Max(e.P1.Z, e.P2.Z) > l.Elev + 900).Select(e => e.P1.X).ToList();
                if (x.Count == 0) x = p.Of(Cat.Beam).Where(e => In(e) && PlanSheet.LevelOf(Math.Max(e.P1.Z, e.P2.Z), lv) == l).SelectMany(e => new[] { e.P1.X, e.P2.X }).Concat(up).ToList();
                if (x.Count > 0) _ext[l.Id] = (x.Min(), x.Max(), up.Select(c => Math.Round(c / 1000) * 1000).Distinct().OrderBy(c => c).ToList());
            }
            _x0 = _ext.Count > 0 ? _ext.Values.Min(e => e.X0) : 0; _x1 = _ext.Count > 0 ? _ext.Values.Max(e => e.X1) : 10000;
        }

        public void Show(LevelTable t, LevelRow? sel) { _t = t; _sel = sel; InvalidateVisual(); }

        (double K, double Y0) Fit()
        {
            double lo = _t!.Shown.Min(r => r.Elev), hi = _t.Shown.Max(r => r.Elev), k = (ActualHeight - 56) / Math.Max(3000, hi - lo); k = Math.Min(k, 0.05);
            return (k, ActualHeight - 28 + lo * k);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if (_t is null || _t.Rows.Count == 0) return;
            var (k, y0) = Fit(); double z = (y0 - e.GetPosition(this).Y) / k; _pick(_t.Shown.LastOrDefault(r => r.Elev <= z + 200) ?? _t.Shown[0]);
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
            if (_t is null || _t.Rows.Count == 0 || ActualWidth < 150 || ActualHeight < 90) return;
            var (k, y0) = Fit(); double left = 58, right = ActualWidth - 176, dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            double kx = (right - left) / Math.Max(1000, _x1 - _x0); if (kx > k * 1.6) { double m = (left + right) / 2; kx = k * 1.6; left = m - (_x1 - _x0) * kx / 2; right = m + (_x1 - _x0) * kx / 2; }
            double X(double x) => left + (x - _x0) * kx; double Y(double z) => y0 - z * k;
            static Pen P(Color c, double w, bool dash = false) { var p = new Pen(Ui.B(c), w); if (dash) p.DashStyle = DashStyles.Dash; p.Freeze(); return p; }
            FormattedText F(string s, double size, Color c, bool bold = false) => new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, Ui.B(c), dpi);
            var grey = Color.FromRgb(120, 120, 120);
            if (_t.Rows[0].Elev < -200) dc.DrawRectangle(Ui.B(Color.FromRgb(243, 238, 228)), null, new Rect(new Point(8, Y(0)), new Point(ActualWidth - 8, ActualHeight - 6)));
            dc.DrawLine(P(Color.FromRgb(150, 120, 80), 1.2), new Point(8, Y(0)), new Point(ActualWidth - 168, Y(0)));
            double last = double.MaxValue, lastH = double.MaxValue;
            foreach (var r in _t.Shown)
            {
                bool has = _ext.TryGetValue(r.New ? r.Like ?? "" : r.Key, out var e); double y = Y(r.Elev); var next = _t.Next(r);
                if (!has) { e = (_x0, _x1, new()); }
                var col = r.New ? Blue : grey;
                if (r == _sel && next is not null) dc.DrawRectangle(Ui.B(Ui.RedSoft), null, new Rect(new Point(X(_x0) - 6, Y(next.Elev)), new Point(X(_x1) + 6, y)));
                if (next is not null) foreach (var c in e.Cols) dc.DrawLine(P(r.New ? Color.FromRgb(144, 184, 226) : Color.FromRgb(200, 200, 200), 2), new Point(X(c), y), new Point(X(c), Y(next.Elev)));
                dc.DrawLine(P(r == _sel ? Ui.Red : col, r == _sel ? 3.4 : 2.6, !has), new Point(X(e.X0), y), new Point(X(e.X1), y));
                dc.DrawLine(P(Color.FromRgb(210, 210, 210), 0.8, true), new Point(X(e.X1) + 4, y), new Point(ActualWidth - 168, y));
                // emri dhe kuota; kur katet janë afër njëri-tjetrit shkrimi hiqet, jo mbivendoset
                if (last - y >= 12.5 || r == _sel)
                {
                    var t = F($"{Num.Level(r.Elev)}  {r.Name}", 11, r == _sel ? Ui.Red : r.New ? Blue : Ui.Ink, r == _sel); t.MaxTextWidth = 158; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis;
                    if (last - y < 12.5) dc.DrawRectangle(Brushes.White, null, new Rect(ActualWidth - 164, y - 8, 160, 15));
                    dc.DrawText(t, new Point(ActualWidth - 164, y - t.Height / 2)); last = y;
                }
                if (next is null) continue;
                double yn = Y(next.Elev), xd = 40; var ph = P(Color.FromRgb(140, 140, 140), 0.8);
                dc.DrawLine(ph, new Point(xd, y), new Point(xd, yn)); dc.DrawLine(ph, new Point(xd - 4, y + 4), new Point(xd + 4, y - 4)); dc.DrawLine(ph, new Point(xd - 4, yn + 4), new Point(xd + 4, yn - 4));
                bool ch = r.New || r.Was is not null && _was(r) is { } h0 && Math.Abs(h0 - (next.Elev - r.Elev)) > 0.5;
                if (y - yn >= 12 && lastH - (y + yn) / 2 >= 11) { var t = F(Num.F((next.Elev - r.Elev) / 1000, "0.00"), 10.5, ch ? Blue : Ui.Sub, ch); dc.DrawText(t, new Point(xd - 6 - t.Width, (y + yn) / 2 - t.Height / 2)); lastH = (y + yn) / 2; }
            }
        }

        /// <summary>Lartësia e katit para ndryshimeve.</summary>
        double? _was(LevelRow r)
        {
            var o = _t!.Before; return o.Rows.FirstOrDefault(x => x.Was == r.Was) is { } b ? o.Height(b) : null;
        }
    }
}
