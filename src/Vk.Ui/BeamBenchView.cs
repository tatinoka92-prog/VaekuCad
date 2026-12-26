using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Skeda "Armimi" e traut (Urimi: "tek armimi i elementeve dua ikon per vizatim stafash per vizatim hekurash"): sipër për çfarë
/// vlen ndryshimi dhe shiriti me ikona, në mes vizatimi (<see cref="BeamBenchCanvas"/>), poshtë rreshti i udhëzimit me vlerat e
/// shufrës që vizatohet. Fleta nuk preket këtu.
/// </summary>
sealed class BeamBenchView : Grid
{
    readonly BeamBenchCanvas _cv = new(); readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Background = Brushes.White, Focusable = false };
    readonly List<(Button B, Func<bool> On, Func<bool>? Can)> _rib = new(); readonly StackPanel _ribbon = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 0) };
    readonly Button _one = Chip("vlenSegmenti"), _whole = Chip("vlenTrau"); readonly CheckBox _copies = new() { VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), FontSize = 12 };
    readonly TextBlock _prompt = Ui.T("", 12.5, false, null, new Thickness(12, 0, 10, 0)), _title = Ui.T("", 13, true, null, new Thickness(12, 0, 14, 0)); readonly StackPanel _values = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBox _len = Box("vizGjatesia", 56), _count = Box("vizCopa", 36); readonly ComboBox _dia = Pick("vizDia", 62), _face = Pick("vizVendi", 104), _layer = Pick("vizShtresa", 52);
    readonly StackPanel _lenBox = new() { Orientation = Orientation.Horizontal }, _faceBox = new() { Orientation = Orientation.Horizontal };
    BeamBench? _b; bool _fill;

    /// <summary>Një gabim i papritur gjatë një veprimi shkon te shiriti i dritares.</summary>
    public Action<string, Action> Guard { get; set; } = (_, a) => a();
    public event Action? SaveAsked { add => _cv.SaveAsked += value; remove => _cv.SaveAsked -= value; }

    public BeamBenchView()
    {
        Background = Brushes.White; AutomationProperties.SetAutomationId(_copies, "vlenKopjet"); AutomationProperties.SetAutomationId(_prompt, "udhezimi");
        for (int i = 0; i < 4; i++) RowDefinitions.Add(new RowDefinition { Height = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        void Put(UIElement e, int r) { SetRow(e, r); Children.Add(e); }
        Border Band(UIElement c, double bottom, double top = 0) => new() { Child = c, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, top, 0, bottom) };

        var sub = new DockPanel { Height = 36 }; var zoom = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        Button Z(string s, string id, string tip, Action go) { var b = new Button { Content = s, MinWidth = 28, Height = 25, Margin = new Thickness(2, 0, 2, 0), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Cursor = Cursors.Hand, Padding = new Thickness(8, 0, 8, 0), ToolTip = tip, Focusable = false }; AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Go("ZMADHIMI", go); return b; }
        zoom.Children.Add(Z("−", "segZvogelo", "Zvogëlo (rrota mbi pamje)", () => _cv.Zoom(1 / 1.3))); zoom.Children.Add(Z("Gjithë segmenti", "segGjithe", "I gjithë segmenti i zgjedhur (dyklik me rrotën)", () => _cv.Fit(false))); zoom.Children.Add(Z("Gjithë trari", "trauGjithe", "I gjithë trau nga skaji në skaj", () => _cv.Fit(true))); zoom.Children.Add(Z("+", "segZmadho", "Zmadho (rrota mbi pamje)", () => _cv.Zoom(1.3)));
        DockPanel.SetDock(zoom, Dock.Right); sub.Children.Add(zoom);
        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; left.Children.Add(_title); left.Children.Add(Ui.T("Vlen për", 12, false, Ui.Sub, new Thickness(0, 0, 6, 0)));
        left.Children.Add(new Border { BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _one, _whole } } }); left.Children.Add(_copies); sub.Children.Add(left); Put(Band(sub, 1), 0);
        _one.ToolTip = "Ndryshimi i stafave dhe shufrat shtesë hyjnë vetëm te segmenti i zgjedhur."; _whole.ToolTip = "Ndryshimi i stafave dhe shufrat shtesë hyjnë te të gjitha segmentet e traut."; _copies.ToolTip = "Trarët e njëjtë (i njëjti tip) marrin të njëjtin armim kur e ruan.\nPa shenjë: vetëm ky tra, që merr shenjën e vet (p.sh. T7a).";
        _one.Click += (_, _) => Go("VLEN PËR", () => { if (_b is { } b) { b.WholeBeam = false; Look(); } }); _whole.Click += (_, _) => Go("VLEN PËR", () => { if (_b is { } b) { b.WholeBeam = true; Look(); } }); _copies.Click += (_, _) => { if (_b is { } b && !_fill) b.AllCopies = _copies.IsChecked == true; };

        Ribbon(); Put(RibbonBand(), 1);
        _scroll.Content = _cv; _scroll.SizeChanged += (_, _) => _cv.Room = _scroll.ActualHeight; Put(_scroll, 2);

        // rreshti i komandës: udhëzimi dhe vlerat e shufrës që vizatohet
        var cmd = new DockPanel { MinHeight = 38 }; DockPanel.SetDock(_values, Dock.Right); cmd.Children.Add(_values); cmd.Children.Add(_prompt);
        void V(Panel to, string s) => to.Children.Add(Ui.T(s, 12, false, Ui.Sub, new Thickness(8, 0, 4, 0)));
        V(_lenBox, "gjatësia"); _lenBox.Children.Add(_len); _lenBox.Children.Add(Ui.T("cm", 12, false, Ui.Sub, new Thickness(4, 0, 0, 0))); _values.Children.Add(_lenBox);
        V(_values, "Ø"); _values.Children.Add(_dia); V(_values, "copa"); _values.Children.Add(_count); V(_faceBox, "vendi"); _faceBox.Children.Add(_face); V(_faceBox, "shtresa"); _faceBox.Children.Add(_layer); _values.Children.Add(_faceBox); _values.Margin = new Thickness(0, 5, 12, 5);
        foreach (int d in Dias) _dia.Items.Add(d); foreach (string s in new[] { "ku klikoj", "sipër", "poshtë", "anash" }) _face.Items.Add(s); foreach (int i in new[] { 1, 2, 3 }) _layer.Items.Add(i);
        _dia.SelectionChanged += (_, _) => Set(b => b.DrawDia = (int)_dia.SelectedItem); _layer.SelectionChanged += (_, _) => Set(b => b.DrawLayer = (int)_layer.SelectedItem); _face.SelectionChanged += (_, _) => Set(b => b.DrawFace = _face.SelectedIndex switch { 1 => BarFace.Top, 2 => BarFace.Bottom, 3 => BarFace.Side, _ => null });
        void Count() => Set(b => { if (int.TryParse(_count.Text, out int n) && n > 0) b.DrawCount = n; _count.Text = b.DrawCount.ToString(); });
        _count.LostKeyboardFocus += (_, _) => Count(); _count.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { Count(); _cv.Focus(); e.Handled = true; } };
        _len.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { _len.Text = ""; _cv.Focus(); e.Handled = true; }
            if (e.Key == Key.Enter) { e.Handled = true; Go("GJATËSIA", () => { if (_b is { } b && Mm(_len.Text, out double mm) && mm > 0) b.TypeLength(mm); _len.Text = ""; _cv.Focus(); }); }
        };
        Put(Band(cmd, 0, 1), 3);
        _cv.Hinted += Hint; _cv.Digit += s => { if (!_len.IsVisible) return; _len.Text = s; _len.Focus(); _len.CaretIndex = 1; };
    }
    /// <summary>Teksti në cm te milimetrat (pikë ose presje).</summary>
    public static bool Mm(string s, out double mm) { bool ok = double.TryParse(s.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out mm); mm *= 10; return ok; }
    public static readonly int[] Dias = { 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32 };
    static TextBox Box(string id, double w) { var t = new TextBox { Width = w, Height = 24, TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(2, 0, 4, 0) }; AutomationProperties.SetAutomationId(t, id); return t; }
    static ComboBox Pick(string id, double w) { var c = Ui.Combo(w); c.Margin = new Thickness(0); c.Height = 24; AutomationProperties.SetAutomationId(c, id); return c; }
    static Button Chip(string id) { var b = new Button { Padding = new Thickness(10, 2, 10, 2), BorderThickness = new Thickness(0), Cursor = Cursors.Hand, Focusable = false, FontSize = 12 }; AutomationProperties.SetAutomationId(b, id); return b; }
    void Go(string what, Action a) => Guard(what, a);
    void Set(Action<BeamBench> a) { if (!_fill && _b is { } b) Go("VLERA", () => a(b)); }

    public void Show(BeamBench? b)
    {
        if (_b is not null) _b.Changed -= Look; _b = b; if (b is not null) b.Changed += Look; _cv.Show(b); Look();
    }
    public void Grab() { if (IsVisible) _cv.Focus(); }

    // ================================================================= shiriti

    void Ribbon()
    {
        Panel Group(string caption, bool small = false)
        {
            Panel p = small ? new WrapPanel { Orientation = Orientation.Vertical, Height = 68, VerticalAlignment = VerticalAlignment.Center } : new StackPanel { Orientation = Orientation.Horizontal, Height = 72 };
            var g = new DockPanel(); var t = Ui.T(caption, 10.5, false, Color.FromRgb(138, 138, 138), new Thickness(0, 0, 0, 2)); t.HorizontalAlignment = HorizontalAlignment.Center; DockPanel.SetDock(t, Dock.Bottom); g.Children.Add(t); g.Children.Add(new Border { Child = p, Height = 72 });
            _ribbon.Children.Add(new Border { Child = g, BorderBrush = Ui.B(Color.FromRgb(226, 226, 226)), BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(5, 0, 5, 0) }); return p;
        }
        void Add(Panel to, string icon, string id, string name, string tip, Func<bool> on, Action<BeamBench> go, Func<bool>? can = null)
        {
            bool small = icon[0] != 'r'; UIElement body = small ? SvgIcons.Of(icon, 23, 23) : new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { SvgIcons.Of(icon, 48, 40), new TextBlock { Text = name, FontSize = 11, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 2, 0, 0) } } };
            var b = new Button { Content = body, Cursor = Cursors.Hand, ToolTip = $"{name}\n{tip}", Focusable = false, Padding = new Thickness(0), BorderThickness = new Thickness(1) }; ToolTipService.SetShowOnDisabled(b, true);
            if (small) { b.Width = 32; b.Height = 30; b.Margin = new Thickness(2); } else { b.MinWidth = 55; b.Height = 69; b.Margin = new Thickness(0, 1, 1, 0); }
            AutomationProperties.SetName(b, name); AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Go(name.ToUpperInvariant(), () => { if (_b is { } x) { go(x); _cv.Focus(); } }); to.Children.Add(b); _rib.Add((b, on, can));
        }
        bool Is(BenchTool t) => _b?.Tool == t; Func<bool> never = () => false; void T(Panel to, string icon, string id, string name, string tip, BenchTool t) => Add(to, icon, id, name, tip, () => Is(t), b => b.Tool = b.Tool == t ? BenchTool.Select : t, Free);
        bool Free() => _b is { Locked.Length: 0 };

        var sh = Group("Shufra");
        T(sh, "r-h-drejt", "hekurDrejt", "Drejt", "Kliko dy skajet, ose pikën e parë dhe shkruaj gjatësinë", BenchTool.Straight);
        T(sh, "r-h-grep", "hekurGrep", "Me grep", "E drejtë me kthim 90° në të dy skajet", BenchTool.Hook);
        T(sh, "r-h-perthyer", "hekurPerthyer", "E përthyer", "Kthen 45° nga poshtë lart (ose anasjelltas): fillimi, vendi i kthesës, fundi", BenchTool.Crank);
        T(sh, "r-h-u", "hekurU", "U", "Kapëse te skaji: ana e mbyllur, pastaj fundi i krahëve", BenchTool.U);
        T(sh, "r-h-poli", "hekurPoli", "Polilinjë", "Çfarëdo forme me kulme; Enter e mbaron", BenchTool.Poly);
        T(sh, "r-h-shtese", "hekurShtese", "Shtesë", "Një klik pranë mbështetjes e vë sipër, në mes të segmentit poshtë; gjatësia del nga momenti", BenchTool.Extra);
        var st = Group("Stafa");
        T(st, "r-s-mbyllur", "stafaMbyllur", "E mbyllur", "Te një prerje kliko dy shufrat që rrethon stafa", BenchTool.Loop);
        Add(st, "r-s-kembe", "stafa4", "4 këmbë", "Stafa e jashtme dhe një e brendshme: te zona e zgjedhur, ose te të gjitha", never, b => b.SetLegs(b.Zone, 4), Free);
        T(st, "r-s-c", "stafaC", "C", "Lidhëse e hapur C mes dy shufrave (grepa 135° në të dy skajet)", BenchTool.Tie);
        T(st, "r-s-kende", "stafaKende", "Me kënde", "Stafë e mbyllur nëpër 3 a më shumë shufra; Enter e mbyll", BenchTool.Rhomb);
        T(st, "r-s-zone", "stafaZone", "Zonë", "Kliko ku ndahet zona e stafave; hapi i secilës ndryshohet djathtas", BenchTool.Zone);
        var ed = Group("Ndrysho", true);
        T(ed, "n-zgjidh", "benkZgjidh", "Zgjidh", "Kliko një shufër, një stafë ose një zonë (Esc)", BenchTool.Select);
        T(ed, "n-leviz", "benkLeviz", "Lëviz", "Pika e kapjes, pastaj vendi i ri ose distanca në cm", BenchTool.Move);
        T(ed, "n-kopjo", "benkKopjo", "Kopjo", "Pika e kapjes, pastaj vendi i ri; mund të shkojë edhe te një segment tjetër", BenchTool.Copy);
        Add(ed, "n-pasqyro", "benkPasqyro", "Pasqyro", "Shufra e zgjedhur te ana tjetër e mesit të segmentit", () => Is(BenchTool.Mirror), b => { if (b.Selected is not null) b.Mirror(); else b.Tool = BenchTool.Mirror; }, Free);
        T(ed, "n-shtrij", "benkZgjat", "Zgjat", "Kliko pranë skajit, pastaj fundin e ri ose shkruaj sa cm", BenchTool.Stretch);
        T(ed, "n-prit", "benkPrit", "Prit", "Kliko shufrën ku ndahet; mbivendosja l0 vihet vetë (Shift: pa mbivendosje)", BenchTool.Cut);
        Add(ed, "n-zbraps", "benkZbraps", "Zbraps", "Ctrl+Z", never, b => b.Undo(), () => _b?.CanUndo == true);
        Add(ed, "n-perserit", "benkPerserit", "Përsërit", "Ctrl+Y", never, b => b.Redo(), () => _b?.CanRedo == true);
        Add(ed, "n-fshi", "benkFshi", "Fshi", "Del: shufra, stafa ose zona e zgjedhur", never, b => b.DeletePicked(), () => Free() && (_b!.Bar is not null || _b.Zone is not null));
        var kn = Group("Kontrolli"); Add(kn, "r-diagram", "benkDiagrama", "Diagrama", "Sa hekur duhet dhe sa ka përgjatë traut, sipër dhe poshtë", () => _b?.ShowDiagram == true, b => { b.ShowDiagram = !b.ShowDiagram; _cv.Fit(false); });
    }

    /// <summary>Kur dritarja është e ngushtë, shiriti zvogëlohet në vend që të pritet.</summary>
    UIElement RibbonBand()
    {
        var k = new ScaleTransform(1, 1); _ribbon.LayoutTransform = k; var host = new Border { Child = _ribbon, Background = Ui.B(Color.FromRgb(252, 252, 251)), BorderBrush = Ui.B(Color.FromRgb(217, 217, 217)), BorderThickness = new Thickness(0, 0, 0, 1), ClipToBounds = true };
        host.SizeChanged += (_, _) =>
        {
            var all = new Size(double.PositiveInfinity, double.PositiveInfinity); _ribbon.Measure(all); double w = _ribbon.DesiredSize.Width / k.ScaleX, room = host.ActualWidth; if (w < 1 || room < 1) return;
            // shkrimet nuk zvogëlohen saktësisht njësoj: matet sërish derisa hyn
            for (double q = Math.Clamp(Math.Floor(room / w * 50) / 50, 0.6, 1); ; q -= 0.02) { if (Math.Abs(q - k.ScaleX) > 0.001) k.ScaleX = k.ScaleY = q; _ribbon.Measure(all); if (_ribbon.DesiredSize.Width <= room + 0.5 || q <= 0.56) break; }
        };
        return host;
    }

    // ================================================================= gjendja

    /// <summary>Butonat dhe fushat sipas gjendjes së tanishme.</summary>
    void Look()
    {
        if (_b is not { } b) { IsEnabled = false; _title.Text = ""; _prompt.Text = ""; return; }
        IsEnabled = true; _fill = true;
        try
        {
            _title.Text = b.SpanMark; _one.Content = $"vetëm {b.SpanMark}"; _whole.Content = $"gjithë {b.Mark}"; foreach (var (c, on) in new[] { (_one, !b.WholeBeam), (_whole, b.WholeBeam) }) { c.Background = on ? Ui.B(Ui.Red) : Brushes.White; c.Foreground = on ? Brushes.White : Ui.B(Ui.Ink); }
            bool many = b.Ln.Spans.Count > 1; ((FrameworkElement)_one.Parent).Visibility = Visibility.Visible; _whole.Visibility = many ? Visibility.Visible : Visibility.Collapsed; _copies.Visibility = b.Copies.Count > 1 ? Visibility.Visible : Visibility.Collapsed; _copies.Content = b.Copies.Count == 2 ? "të dy trarët e njëjtë" : $"të {b.Copies.Count} trarët e njëjtë"; _copies.IsChecked = b.AllCopies;
            foreach (var (c, on, can) in _rib)
            {
                bool lit = on(); c.IsEnabled = can?.Invoke() != false; c.Background = lit ? Ui.B(Ui.RedSoft) : Brushes.Transparent; c.BorderBrush = lit ? Ui.B(Ui.Red) : Brushes.Transparent; c.Opacity = c.IsEnabled ? 1 : 0.4;
            }
            bool draw = b.Tool is BenchTool.Straight or BenchTool.Hook or BenchTool.Crank or BenchTool.U or BenchTool.Poly or BenchTool.Extra; bool len = b.Tool is BenchTool.Straight or BenchTool.Hook or BenchTool.Crank or BenchTool.U or BenchTool.Poly or BenchTool.Move or BenchTool.Copy or BenchTool.Stretch;
            foreach (UIElement e in _values.Children) e.Visibility = draw ? Visibility.Visible : Visibility.Collapsed; _lenBox.Visibility = len ? Visibility.Visible : Visibility.Collapsed; _faceBox.Visibility = draw && b.Tool is not (BenchTool.Extra or BenchTool.U or BenchTool.Crank or BenchTool.Poly) ? Visibility.Visible : Visibility.Collapsed;
            if (!Dias.Contains(b.DrawDia) && !_dia.Items.Contains(b.DrawDia)) _dia.Items.Add(b.DrawDia); _dia.SelectedItem = b.DrawDia; _count.Text = b.DrawCount.ToString(); _layer.SelectedItem = b.DrawLayer; _face.SelectedIndex = b.DrawFace switch { BarFace.Top => 1, BarFace.Bottom => 2, BarFace.Side => 3, _ => 0 };
        }
        finally { _fill = false; }
        Hint();
    }
    void Hint() { if (_b is not { } b) return; string s = b.Prompt; if (_prompt.Text != s) { _prompt.Text = s; _prompt.ToolTip = s; } _len.IsEnabled = b.Typing; }
}
