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
/// Moduli "Kullat": disa objekte mbi një nëntokë të përbashkët. Kullat gjenden nga modeli ose shtohen si kopje – tip (ndjek origjinalin)
/// ose variant (ndryshohet më vete). Pamja e vendosjes tregon kush ku qëndron; kulla zvarritet me maus.
/// Çdo veprim zbatohet menjëherë te modeli dhe zbrapset me Ctrl+Z.
/// </summary>
sealed class TowersWindow : Window
{
    static readonly Color[] Hues = { Color.FromRgb(21, 101, 192), Color.FromRgb(46, 140, 74), Color.FromRgb(200, 110, 20), Color.FromRgb(123, 78, 163), Color.FromRgb(0, 131, 143), Color.FromRgb(173, 60, 100) };
    static Color Hue(int i) => Hues[Math.Max(0, i) % Hues.Length];

    readonly PlanEditor _ed; string _sel = "";
    readonly StackPanel _rows = new(), _side = new(), _fx = new(); readonly SiteView _view;
    readonly TextBlock _note = new() { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.B(Ui.Sub) };
    readonly Button _back = Ui.Flat("↶ Zbraps");
    readonly int _from;

    VkProject P => _ed.S.Live;
    List<Tower> Towers => P.Towers ?? new();
    Tower? Sel => Towers.FirstOrDefault(t => t.Name == _sel);

    public static void Ask(Window owner, PlanEditor ed) => new TowersWindow(ed) { Owner = owner }.ShowDialog();

    TowersWindow(PlanEditor ed)
    {
        _ed = ed; _from = ed.S.File.Ops.Count; _view = new SiteView(Pick, Drop);
        Title = "Vaeku Studio – Kullat"; Width = 1130; Height = 740; MinWidth = 900; MinHeight = 480; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Ui.B(Ui.Paper); FontFamily = new FontFamily("Segoe UI"); ShowInTaskbar = false; Ui.Theme(this);

        var root = new DockPanel { Margin = new Thickness(16, 12, 16, 14) };
        var foot = new DockPanel { Margin = new Thickness(0, 10, 0, 0) }; DockPanel.SetDock(foot, Dock.Bottom); root.Children.Add(foot);
        var btns = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(btns, Dock.Right); foot.Children.Add(btns);
        _back.Click += (_, _) => Undo(); AutomationProperties.SetAutomationId(_back, "kullat_zbraps"); btns.Children.Add(_back);
        var close = Ui.Flat("Mbyll", primary: true); close.IsCancel = true; AutomationProperties.SetAutomationId(close, "kullat_mbyll"); btns.Children.Add(close);
        foot.Children.Add(_note);
        var title = Ui.T("Kullat", 18, true, null, new Thickness(0, 0, 0, 10)); DockPanel.SetDock(title, Dock.Top); root.Children.Add(title);

        var body = new Grid(); root.Children.Add(body);
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(430) }); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var left = new DockPanel { Margin = new Thickness(0, 0, 4, 0) }; body.Children.Add(Frame(left));
        DockPanel.SetDock(_side, Dock.Bottom); left.Children.Add(_side);
        left.Children.Add(new ScrollViewer { Content = _rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        var right = new DockPanel(); var rf = Frame(right); Grid.SetColumn(rf, 1); body.Children.Add(rf);
        var fx = new Border { Child = _fx, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(12, 8, 12, 8), MaxHeight = 150 }; DockPanel.SetDock(fx, Dock.Bottom); right.Children.Add(fx);
        right.Children.Add(_view);
        Content = root;
        _sel = Towers.FirstOrDefault(t => t.Name == ed.Level.Tower)?.Name ?? Towers.FirstOrDefault()?.Name ?? "";
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && Keyboard.FocusedElement is not TextBox) { Undo(); e.Handled = true; } };
        Fill(); Say(Towers.Count == 0 ? "" : "Zvarrite kullën te pamja, ose shkruaj zhvendosjen.");
    }

    // ================================================================= pjesët

    static Border Frame(UIElement e) => new() { Child = e, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 10, 0) };
    static bool Read(string s, out double v) => double.TryParse(s.Trim().Replace(',', '.').TrimStart('+'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);

    static Button Small(string s, string id, string tip, Action go)
    {
        var b = new Button { Content = s, Height = 26, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 6, 6), Background = Brushes.White, BorderBrush = Ui.B(Color.FromRgb(200, 200, 200)), Cursor = Cursors.Hand, ToolTip = tip };
        AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => go(); return b;
    }

    static TextBox Box(string id, double w, string text, string tip)
    {
        var t = new TextBox { Width = w, Height = 24, Text = text, TextAlignment = TextAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, BorderBrush = Ui.B(Ui.Line), ToolTip = tip };
        AutomationProperties.SetAutomationId(t, id); t.GotKeyboardFocus += (_, _) => t.SelectAll(); return t;
    }

    void Say(string s, bool bad = false) { _note.Text = s; _note.Foreground = Ui.B(bad ? Ui.Red : Ui.Sub); }

    /// <summary>"origjinal", "tip i KULLA A", "variant i KULLA A".</summary>
    string KindOf(Tower t) => t.Like.Length > 0 ? $"tip i {t.Like}" : _ed.S.TowerOp(t.Name) is { Tower: { } w } ? $"variant i {w.From}" : "nga modeli";

    // ================================================================= lista dhe paneli

    void Fill()
    {
        _rows.Children.Clear(); _side.Children.Clear(); _back.IsEnabled = _ed.S.CanUndo && _ed.S.File.Ops.Count >= _from; var l = Towers;
        if (Sel is null) _sel = l.FirstOrDefault()?.Name ?? "";
        for (int i = 0; i < l.Count; i++) _rows.Children.Add(Row(l[i], i));
        if (l.Count == 0) Empty(); else Panel(Sel!);
        _view.Show(P, _sel);
    }

    UIElement Row(Tower t, int i)
    {
        bool on = t.Name == _sel; var g = new Grid { Margin = new Thickness(8, 7, 10, 7) };
        foreach (var w in new[] { new GridLength(20), new GridLength(150), new GridLength(1, GridUnitType.Star) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        g.Children.Add(new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(3), Background = Ui.B(Hue(i)), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left });
        var name = Box($"kulla_emri_{i}", double.NaN, t.Name, "Emri i kullës; del para emrit të çdo kati të saj"); name.TextAlignment = TextAlignment.Left; name.Padding = new Thickness(4, 0, 4, 0); name.FontWeight = FontWeights.SemiBold;
        void Rename() { string to = name.Text.Trim(); if (to == t.Name || to.Length == 0) { name.Text = t.Name; return; } if (Do(() => _ed.S.RenameTower(t.Name, to), $"{t.Name} quhet {to}", to)) return; name.Text = t.Name; }
        name.LostKeyboardFocus += (_, _) => Rename(); name.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Rename(); e.Handled = true; } };
        Grid.SetColumn(name, 1); g.Children.Add(name);
        var tx = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        tx.Children.Add(Ui.T(PlanTowers.Range(P, t.Name), 11.5)); tx.Children.Add(Ui.T(KindOf(t), 11, false, t.Like.Length > 0 ? Color.FromRgb(21, 101, 192) : Ui.Sub));
        Grid.SetColumn(tx, 2); g.Children.Add(tx);
        var f = new Border { Child = g, Background = on ? Ui.B(Ui.RedSoft) : Brushes.White, BorderBrush = Ui.B(on ? Ui.Red : Ui.Line), BorderThickness = new Thickness(3, 0, 0, 1), Cursor = Cursors.Hand };
        AutomationProperties.SetAutomationId(f, $"kulla_{i}"); f.MouseLeftButtonDown += (_, _) => Pick(t.Name); return f;
    }

    /// <summary>Projekti nuk ka ende kulla: gjenden nga modeli.</summary>
    void Empty()
    {
        var s = new StackPanel { Margin = new Thickness(16, 14, 16, 14) }; _rows.Children.Add(s);
        s.Children.Add(new TextBlock { Text = "Projekti është një objekt i vetëm. Programi i gjen vetë objektet që ngrihen mbi nëntokën (pjesët që nuk preken mes tyre) dhe i jep secilit katet e veta.", TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 0, 0, 12) });
        var lv = P.Levels.OrderBy(l => l.Elev).ToList(); var ground = lv.OrderBy(l => Math.Abs(l.Elev)).FirstOrDefault();
        var cb = new ComboBox { Height = 26, ItemsSource = lv.Select(l => $"{l.Name}  {Num.Level(l.Elev)}").ToList(), SelectedIndex = ground is null ? -1 : lv.IndexOf(ground), Margin = new Thickness(0, 0, 0, 12), ToolTip = "Kati i fundit i përbashkët: mbi të fillojnë kullat" };
        AutomationProperties.SetAutomationId(cb, "kullat_deri");
        s.Children.Add(Ui.T("Katet e përbashkëta deri te", 11.5, false, Ui.Sub, new Thickness(0, 0, 0, 4))); s.Children.Add(cb);
        var go = Ui.Flat("Gjej kullat", primary: true); go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = new Thickness(0); AutomationProperties.SetAutomationId(go, "kullat_gjej"); s.Children.Add(go);
        go.Click += (_, _) =>
        {
            var g = cb.SelectedIndex >= 0 ? lv[cb.SelectedIndex] : null; var z = PlanTowers.Propose(P, g);
            if (z.Count == 0) { Say("Mbi këtë kat nuk ka strukturë.", true); return; }
            Do(() => _ed.S.Do(PlanTowers.Split(P, z, g)), z.Count == 1 ? "U gjet një objekt. Shto të tjerat me \"+ Kullë tip\" ose \"+ Kullë variant\"." : $"U gjetën {z.Count} kulla.");
        };
    }

    void Panel(Tower t)
    {
        var s = new StackPanel { Margin = new Thickness(14, 10, 10, 8) };
        _side.Children.Add(new Border { Child = s, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0) });
        s.Children.Add(Ui.T(t.Name, 13, true, null, new Thickness(0, 0, 0, 8)));
        var add = new WrapPanel(); s.Children.Add(add);
        add.Children.Add(Small("+ Kullë tip", "kulla_tip", $"Kullë e re e njëjtë me {t.Name}: çdo ndryshim te origjinali vlen edhe te ajo, planet vizatohen një herë", () => Add(t.Name, true)));
        add.Children.Add(Small("+ Kullë variant", "kulla_variant", $"Kullë e re që nis si {t.Name} dhe pastaj ndryshohet më vete", () => Add(t.Name, false)));
        add.Children.Add(Small("Katet…", "kulla_katet", "Numri, lartësia dhe emrat e kateve të kësaj kulle", () => { _ed.OpenTower(t.Name); if (LevelsWindow.Ask(this, _ed)) Fill(); }));
        add.Children.Add(Small("Fshi", "kulla_fshi", "Hiqen katet dhe elementet e kullës mbi nëntokë", () => Do(() => _ed.S.DeleteTower(t.Name), $"{t.Name} u fshi")));
        if (_ed.S.TowerOp(t.Name) is { Tower: { } w })
        {
            var k = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) }; s.Children.Add(k);
            foreach (var (tx, on, id, tip) in new[] { ($"Tip: ndjek {w.From}", true, "kulla_eshte_tip", "Ndryshimet e veta të kësaj kulle hiqen"), ("Variant: ndryshohet më vete", false, "kulla_eshte_variant", "Mbetet si është tani dhe nuk ndjek më origjinalin") })
            {
                var r = new RadioButton { Content = tx, IsChecked = w.Link == on, GroupName = "lloji", Margin = new Thickness(0, 0, 16, 0), FontSize = 12, ToolTip = tip, VerticalContentAlignment = VerticalAlignment.Center };
                AutomationProperties.SetAutomationId(r, id); r.Click += (_, _) => { if (w.Link != on) Do(() => _ed.S.Link(t.Name, on), on ? $"{t.Name} ndjek {w.From}" : $"{t.Name} ndryshohet më vete"); }; k.Children.Add(r);
            }
        }
        var mv = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) }; s.Children.Add(mv);
        TextBox B(string label, string id, string unit, string tip) { mv.Children.Add(Ui.T(label, 12, false, Ui.Sub, new Thickness(0, 0, 5, 0))); var b = Box(id, 54, "0", tip); mv.Children.Add(b); mv.Children.Add(Ui.T(unit, 12, false, Ui.Sub, new Thickness(4, 0, 10, 0))); return b; }
        var dx = B("djathtas", "kulla_dx", "m", "Zhvendosja djathtas (− majtas)"); var dy = B("lart", "kulla_dy", "m", "Zhvendosja lart (− poshtë)"); var da = B("këndi", "kulla_kendi", "°", "Rrotullimi kundër orës, rreth qendrës së kullës");
        void Go()
        {
            if (!Read(dx.Text, out var x) || !Read(dy.Text, out var y) || !Read(da.Text, out var a) || Math.Abs(x) > 2000 || Math.Abs(y) > 2000) { Say("Zhvendosja: shkruaj metra, p.sh. 12.5", true); return; }
            if (x == 0 && y == 0 && a == 0) return;
            Do(() => _ed.S.MoveTower(t.Name, new P2(x * 1000, y * 1000), a), $"{t.Name} u zhvendos");
        }
        foreach (var b in new[] { dx, dy, da }) b.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Go(); e.Handled = true; } };
        var go = Small("Lëviz", "kulla_leviz", "Zhvendos dhe rrotullo", Go); go.Margin = new Thickness(0); go.Height = 24; mv.Children.Add(go);
    }

    // ================================================================= veprimet

    void Pick(string name) { if (_sel == name || Towers.All(t => t.Name != name)) return; _sel = name; Fill(); }

    void Add(string from, bool link)
    {
        string name = PlanTowers.FreeName(P); var v = PlanTowers.Spot(P, from);
        Do(() => _ed.S.Do(PlanTowers.Copy(_ed.S, from, name, v, 0, link)), $"{name} u shtua: zvarrite te vendi i saj", name);
    }

    void Drop(string name, P2 v)
    {
        if (v.Len < 40) return;
        Do(() => _ed.S.MoveTower(name, v), $"{name} u zhvendos {Num.F(v.X / 1000, "0.00")}; {Num.F(v.Y / 1000, "0.00")} m");
    }

    bool Do(Func<PlanResult> f, string text, string? sel = null)
    {
        Mouse.OverrideCursor = Cursors.Wait; PlanResult r;
        try { r = _ed.Towers(f, text); } finally { Mouse.OverrideCursor = null; }
        if (!r.Ok) { Say("Nuk u zbatua: " + r.Error, true); _view.Show(P, _sel); return false; }
        if (sel is not null) _sel = sel;
        Fill(); Say(text); Effects(r); return true;
    }

    void Undo() { if (!_back.IsEnabled) return; _ed.Undo(); Fill(); _fx.Children.Clear(); Say("U kthye mbrapsht"); }

    void Effects(PlanResult r)
    {
        _fx.Children.Clear();
        foreach (var e in r.Effects.OrderByDescending(e => e.Impact).Take(6))
            _fx.Children.Add(new TextBlock { Text = $"{(e.Impact == Impact.Bad ? "✗" : e.Impact == Impact.Warn ? "!" : "·")} {e.Name}: {e.What} {e.Value}".TrimEnd(), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(e.Impact == Impact.Bad ? Ui.Red : e.Impact == Impact.Warn ? Color.FromRgb(170, 95, 10) : Ui.Ink), Margin = new Thickness(0, 0, 0, 2) });
        if (r.Effects.Count > 6) _fx.Children.Add(Ui.T($"… edhe {r.Effects.Count - 6}", 11, false, Ui.Sub));
    }

    // ================================================================= pamja e vendosjes

    /// <summary>Plani i vendosjes: nëntoka e përbashkët, akset dhe gjurma e çdo kulle; kulla zvarritet me maus dhe kapet te kolonat poshtë.</summary>
    sealed class SiteView : FrameworkElement
    {
        readonly Action<string> _pick; readonly Action<string, P2> _drop; VkProject? _p; string _sel = "";
        sealed record Foot(string Name, int Index, List<P2> Zone, List<List<P2>> Slabs, List<List<P2>> Solid, string Text);
        readonly List<Foot> _feet = new(); readonly List<List<P2>> _low = new(), _lowSolid = new(); Vk.Core.Box _box;
        P2? _down; P2 _v; Foot? _drag;

        public SiteView(Action<string> pick, Action<string, P2> drop) { _pick = pick; _drop = drop; ClipToBounds = true; Cursor = Cursors.Hand; AutomationProperties.SetAutomationId(this, "kullat_pamja"); }

        public void Show(VkProject p, string sel)
        {
            _sel = sel; _drag = null; _down = null; if (ReferenceEquals(_p, p)) { InvalidateVisual(); return; }
            _p = p; _feet.Clear(); _low.Clear(); _lowSolid.Clear(); double z0 = PlanTowers.Base(p); var tw = p.Towers ?? new();
            foreach (var e in p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count > 2 && e.Outline.Max(q => q.Z) <= z0 + 60)) _low.Add(e.Outline.Select(q => q.XY).ToList());
            foreach (var e in p.Elements.Where(e => e.Cat is Cat.Column or Cat.Wall && Math.Min(e.P1.Z, e.P2.Z) < z0 - 300)) _lowSolid.Add(PlanEl.Outline(e));
            for (int i = 0; i < tw.Count; i++)
            {
                var t = tw[i]; var l = p.Levels.Where(x => x.Tower == t.Name).OrderBy(x => x.Elev).ToList(); double z1 = l.FirstOrDefault()?.Elev ?? z0 + 3000;
                var own = p.Elements.Where(e => e.Role.Length == 0 && p.TowerOf(e) == t).ToList();
                _feet.Add(new Foot(t.Name, i, t.Zone.ToList(), own.Where(e => e.Cat == Cat.Slab && e.Outline.Count > 2 && Math.Abs(e.Outline.Max(q => q.Z) - z1) < 700).Select(e => e.Outline.Select(q => q.XY).ToList()).ToList(),
                    own.Where(e => e.Cat is Cat.Column or Cat.Wall && Math.Abs(Math.Min(e.P1.Z, e.P2.Z) - z0) < 700).Select(e => PlanEl.Outline(e)).ToList(), $"{l.Count} kate{(t.Like.Length > 0 ? " · tip" : "")}"));
            }
            if (tw.Count == 0) foreach (var e in p.Elements.Where(e => e.Cat is Cat.Column or Cat.Wall && Math.Min(e.P1.Z, e.P2.Z) >= z0 - 300)) _lowSolid.Add(PlanEl.Outline(e));
            _box = Vk.Core.Box.Empty; foreach (var q in _low.SelectMany(x => x).Concat(_feet.SelectMany(f => f.Zone)).Concat(_lowSolid.SelectMany(x => x))) _box.Add(q);
            InvalidateVisual();
        }

        (double K, double X0, double Y0) Fit()
        {
            double w = Math.Max(1000, _box.W), h = Math.Max(1000, _box.H), k = Math.Max(1e-6, Math.Min((ActualWidth - 90) / w, (ActualHeight - 112) / h));
            return (k, ActualWidth / 2 - (_box.MinX + _box.MaxX) / 2 * k, ActualHeight / 2 + 11 + (_box.MinY + _box.MaxY) / 2 * k);
        }
        P2 At(MouseEventArgs e) { var (k, x0, y0) = Fit(); var q = e.GetPosition(this); return new P2((q.X - x0) / k, (y0 - q.Y) / k); }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if (_p is null) return; var q = At(e); if (_feet.FirstOrDefault(f => Geo.Inside(f.Zone, q)) is not { } hit) return;
            if (hit.Name != _sel) { _pick(hit.Name); hit = _feet.First(f => f.Name == hit.Name); }
            _drag = hit; _down = q; _v = default; CaptureMouse();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_down is not { } a || _drag is null || _p is null) return;
            var v = At(e) - a; if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) v = Math.Abs(v.X) > Math.Abs(v.Y) ? new P2(v.X, 0) : new P2(0, v.Y);
            _v = PlanTowers.Snap(_p, _drag.Name, v); InvalidateVisual();
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (_down is null || _drag is null) return; var (n, v) = (_drag.Name, _v); ReleaseMouseCapture(); _drag = null; _down = null; _v = default; InvalidateVisual(); _drop(n, v);
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight)); if (_p is null || ActualWidth < 120 || ActualHeight < 90) return;
            var (k, x0, y0) = Fit(); double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip; Point S(P2 q) => new(x0 + q.X * k, y0 - q.Y * k);
            static Pen Pn(Color c, double w, bool dash = false) { var p = new Pen(Ui.B(c), w); if (dash) p.DashStyle = DashStyles.Dash; p.Freeze(); return p; }
            static Color A(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
            void Poly(IReadOnlyList<P2> q, Brush? f, Pen? p, P2 d) { if (q.Count < 3) return; var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(S(q[0] + d), true, true); x.PolyLineTo(q.Skip(1).Select(v => S(v + d)).ToList(), true, true); } g.Freeze(); dc.DrawGeometry(f, p, g); }
            FormattedText F(string s, double size, Color c, bool bold = false) => new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, Ui.B(c), dpi);
            foreach (var s in _low) Poly(s, Ui.B(Color.FromRgb(243, 241, 236)), Pn(Color.FromRgb(150, 145, 135), 1.2), default);
            // akset: vijat e holla dhe emrat në skaj
            foreach (var g in _p.Grids.Where(g => g.C is null))
            {
                var p1 = S(g.A); var p2 = S(g.B); dc.DrawLine(Pn(Color.FromRgb(214, 198, 198), 0.7, true), p1, p2);
                foreach (var (q, o) in new[] { (p1, p2), (p2, p1) }) { var d = q - o; if (d.Length < 1) continue; d.Normalize(); var c = q + d * 9; if (c.X < 9 || c.Y < 9 || c.X > ActualWidth - 9 || c.Y > ActualHeight - 9) continue; var t = F(g.Name, 9, Ui.Sub); dc.DrawEllipse(Brushes.White, Pn(Color.FromRgb(200, 180, 180), 0.8), c, 8.5, 8.5); dc.DrawText(t, new Point(c.X - t.Width / 2, c.Y - t.Height / 2)); }
            }
            foreach (var s in _lowSolid) Poly(s, Ui.B(Color.FromRgb(196, 192, 184)), null, default);
            foreach (var f in _feet)
            {
                bool on = f.Name == _sel, mv = f == _drag; var c = Hue(f.Index); var d = mv ? _v : default;
                if (mv && _v.Len > 40) Poly(f.Zone, null, Pn(Color.FromRgb(170, 170, 170), 1, true), default);
                Poly(f.Zone, Ui.B(A(c, (byte)(on ? 56 : 30))), Pn(on ? Ui.Red : c, on ? 2 : 1.2, f.Text.EndsWith("tip")), d);
                foreach (var s in f.Slabs) Poly(s, null, Pn(A(c, 150), 1), d);
                foreach (var s in f.Solid) Poly(s, Ui.B(c), null, d);
                var b = Geo.BoundsOf(f.Zone); var m = S(b.Center + d); var n = F(f.Name, 14, on ? Ui.Red : c, true); var t = F(f.Text, 11, Ui.Ink);
                double w = Math.Max(n.Width, t.Width) + 14; dc.DrawRoundedRectangle(Ui.B(Color.FromArgb(225, 255, 255, 255)), null, new Rect(m.X - w / 2, m.Y - 19, w, 38), 4, 4);
                dc.DrawText(n, new Point(m.X - n.Width / 2, m.Y - 18)); dc.DrawText(t, new Point(m.X - t.Width / 2, m.Y + 1));
            }
            if (_drag is not null && _v.Len > 40) { var t = F($"{Num.F(_v.X / 1000, "+0.00;-0.00;0.00")} ; {Num.F(_v.Y / 1000, "+0.00;-0.00;0.00")} m", 12, Ui.Red, true); dc.DrawText(t, new Point(12, 10)); }
            else { var t = F(_feet.Count == 0 ? "Plani i vendosjes" : "Zvarrite kullën · Shift: vetëm drejt", 11, Ui.Sub); dc.DrawText(t, new Point(12, 10)); }
        }
    }
}
