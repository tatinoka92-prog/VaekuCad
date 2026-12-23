using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Library;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Biblioteka e stafave dhe hekurave: majtas lista e modeleve me figurën e vogël (kërkim, grupe), në mes fleta K-BIB e modelit
/// (figura, ku përdoret, si vendoset, llogaritja), djathtas vlerat që ndryshohen dhe kontrollet EC2/EC8 live. Lart eksporti i këtij
/// modeli ose i gjithë bibliotekës. Nuk i duhet projekt i hapur.
/// </summary>
public sealed class LibraryWindow : Window
{
    static LibraryWindow? _one;
    bool _closed;

    readonly TextBox _search = new() { Margin = new Thickness(12, 12, 12, 6), Padding = new Thickness(6, 5, 6, 5), BorderBrush = Ui.B(Ui.Line) };
    readonly TextBlock _hint = Ui.T("Kërko: rrethore, nyje, 135°, KS-05…", 12, false, Ui.Grey, new Thickness(20, 6, 0, 0));
    readonly StackPanel _list = new();
    readonly ScrollViewer _listScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly SheetView _sheet = new() { AllowMove = false, Placeholder = "Zgjidh një model majtas." };
    readonly StackPanel _inputs = new();
    readonly StackPanel _result = new();
    readonly TextBlock _name = new() { FontSize = 17, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(Ui.Ink) };
    readonly TextBlock _use = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) };
    readonly TextBlock _verdict = Ui.T("", 12, true);
    readonly Button _reset = Ui.Flat("Kthe vlerat e fillimit");
    readonly TextBlock _status = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(Ui.Sub), Margin = new Thickness(16, 7, 16, 7) };
    readonly Button _out = Ui.Flat("Eksporto  ▾", primary: true);
    readonly DispatcherTimer _delay = new() { Interval = TimeSpan.FromMilliseconds(180) };

    /// <summary>Një rresht i listës: modeli, kutia e tij dhe vendi i figurës së vogël.</summary>
    readonly List<(LibEntry E, Border Box, Image Pic, FrameworkElement Head)> _rows = new();
    /// <summary>Vlerat e ndryshuara nga përdoruesi, për çdo model (mbahen sa kohë dritarja është e hapur).</summary>
    readonly Dictionary<string, Dictionary<string, double>> _given = new();
    LibEntry? _e;
    int _ask, _shown;          // kërkesa e fundit dhe ajo që është në ekran
    bool _busy;

    /// <summary>Hap dritaren (ose e sjell përpara), me modelin e dhënë.</summary>
    public static LibraryWindow Show(string? id = null)
    {
        if (_one is null || _one._closed)
        {
            _one = new LibraryWindow();
            Host.ShowModeless(_one);
        }
        else { if (_one.WindowState == WindowState.Minimized) _one.WindowState = WindowState.Normal; _one.Activate(); }
        if (id is not null && LibCatalog.Find(id) is { } e) _one.Select(e);
        return _one;
    }

    LibraryWindow()
    {
        Title = Host.Name == "AutoCAD" ? "VAEKU – Biblioteka e armimit" : $"{Host.Name} – Biblioteka e armimit";
        Icon = Icons.Get(Icons.Library, 32);
        Ui.Theme(this);
        System.Windows.Automation.AutomationProperties.SetAutomationId(_status, "gjendja");
        Width = Math.Min(1560, SystemParameters.WorkArea.Width * 0.94);
        Height = Math.Min(920, SystemParameters.WorkArea.Height * 0.92);
        MinWidth = 960; MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Ui.B(Ui.Paper);
        FontFamily = new FontFamily("Segoe UI");

        var root = new DockPanel();
        void Put(UIElement el, Dock side) { DockPanel.SetDock(el, side); root.Children.Add(el); }
        Put(Header(), Dock.Top);
        Put(new Border { Child = _status, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0) }, Dock.Bottom);
        Put(Left(), Dock.Left);
        Put(Right(), Dock.Right);
        root.Children.Add(Middle());
        Content = root;

        _delay.Tick += (_, _) => { _delay.Stop(); Rebuild(true); };
        Closed += (_, _) => { _closed = true; _delay.Stop(); };
        Loaded += (_, _) => { Thumbs(); if (_e is null) Select(LibCatalog.All[0]); };
        PreviewKeyDown += (_, k) =>
        {
            if (k.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { _search.Focus(); _search.SelectAll(); k.Handled = true; }
            else if (k.Key is Key.Down or Key.Up && (_search.IsKeyboardFocusWithin || Keyboard.FocusedElement is SheetView or Window)) { Step(k.Key == Key.Down ? 1 : -1); k.Handled = true; }
        };
        int n = LibCatalog.All.Count(x => x.Use != LibUse.KnowOnly);
        _status.Text = $"{LibCatalog.All.Count} modele: {n} që i përdorim dhe {LibCatalog.All.Count - n} vetëm për njohje. Ndrysho vlerat djathtas dhe fleta llogaritet vetë.";
    }

    // ================================================================= pamja

    UIElement Header()
    {
        var g = new DockPanel { Background = Brushes.White, Height = 50 };
        _out.Click += (_, _) => OutMenu();
        _out.Margin = new Thickness(0, 0, 16, 0);
        DockPanel.SetDock(_out, Dock.Right);
        g.Children.Add(_out);
        var t = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
        t.Children.Add(Ui.T(Host.Name == "AutoCAD" ? "VAEKU" : Host.Name.ToUpperInvariant(), 18, true, Ui.DarkRed));
        t.Children.Add(Ui.T("Biblioteka e stafave dhe hekurave", 14, false, Ui.Sub, new Thickness(12, 2, 0, 0)));
        g.Children.Add(t);
        return new Border { Child = g, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    UIElement Left()
    {
        var d = new DockPanel { Width = 330 };
        var s = new Grid();
        _hint.IsHitTestVisible = false;
        s.Children.Add(_search); s.Children.Add(_hint);
        _search.TextChanged += (_, _) => { _hint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Filter(); };
        DockPanel.SetDock(s, Dock.Top);
        d.Children.Add(s);
        foreach (var grp in LibCatalog.All.GroupBy(x => x.Group))
        {
            var head = Ui.T(grp.Key, 12, true, Ui.Sub, new Thickness(14, 12, 10, 4));
            _list.Children.Add(head);
            foreach (var e in grp)
            {
                var pic = new Image { Width = 64, Height = 46, Stretch = Stretch.Uniform };
                var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Width = 214 };
                t.Children.Add(new TextBlock { Text = e.Name, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(Ui.Ink) });
                var sub = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
                sub.Children.Add(Ui.Dot(ColorOf(e.Use), 7));
                sub.Children.Add(Ui.T($"{e.Id} · {UseShort(e.Use)}", 11, false, Ui.Sub, new Thickness(5, 0, 0, 0)));
                t.Children.Add(sub);
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new Border { Child = pic, Background = Brushes.White, Padding = new Thickness(2) });
                row.Children.Add(t);
                var box = new Border
                {
                    Child = row, Padding = new Thickness(9, 5, 6, 5), BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent,
                    Cursor = Cursors.Hand, ToolTip = e.Where.Length > 0 ? e.Where[0] : null,
                };
                var me = e;
                box.MouseLeftButtonDown += (_, _) => Select(me);
                _list.Children.Add(box);
                _rows.Add((e, box, pic, head));
            }
        }
        _listScroll.Content = _list;
        d.Children.Add(_listScroll);
        return new Border { Child = d, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 1, 0) };
    }

    UIElement Middle()
    {
        // butonat kanë shiritin e tyre sipër fletës, që të mos mbulojnë titujt kur figura zmadhohet
        var g = new DockPanel();
        var tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 10, 8) };
        void B(string s, string tip, Action go) { var b = Ui.Flat(s); b.ToolTip = tip; b.Margin = new Thickness(4, 0, 0, 0); b.Click += (_, _) => go(); tools.Children.Add(b); }
        B("−", "Zvogëlo", () => _sheet.ZoomBy(1 / 1.25));
        B("+", "Zmadho (ose rrota e miut)", () => _sheet.ZoomBy(1.25));
        B("Figura", "Zmadho figurën", () => { if (_sheet.Scene?.Boxes.TryGetValue("figura", out var b) == true) _sheet.FitBox(b); });
        B("Llogaritja", "Zmadho llogaritjen", () => { if (_sheet.Scene?.Boxes.TryGetValue("llogaritja", out var b) == true) _sheet.FitBox(b); });
        B("Gjithë fleta", "Përshtat fletën (ose dy klikime)", () => _sheet.Fit());
        DockPanel.SetDock(tools, Dock.Top);
        g.Children.Add(tools);
        g.Children.Add(_sheet);
        return g;
    }

    UIElement Right()
    {
        var d = new DockPanel { Width = 372 };
        var head = new StackPanel { Margin = new Thickness(16, 14, 14, 10) };
        head.Children.Add(_name); head.Children.Add(_use);
        DockPanel.SetDock(head, Dock.Top);
        d.Children.Add(head);
        var body = new StackPanel();
        var (c1, b1, _) = Ui.Card("Vlerat");
        b1.Children.Add(_inputs);
        _reset.HorizontalAlignment = HorizontalAlignment.Left; _reset.Margin = new Thickness(0, 8, 0, 0);
        _reset.Click += (_, _) => { if (_e is null) return; _given.Remove(_e.Id); Fields(); Rebuild(true); };
        b1.Children.Add(_reset);
        body.Children.Add(c1);
        var (c2, b2, _) = Ui.Card("Llogaritja");
        b2.Children.Add(_verdict);
        b2.Children.Add(_result);
        body.Children.Add(c2);
        d.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        return new Border { Child = d, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1, 0, 0, 0) };
    }

    static Color ColorOf(LibUse u) => u switch { LibUse.Yes => Ui.Green, LibUse.Conditional => Ui.Orange, _ => Ui.Grey };
    static string UseShort(LibUse u) => u switch { LibUse.Yes => "përdoret", LibUse.Conditional => "me kushte", _ => "vetëm për njohje" };

    /// <summary>Figurat e vogla ndërtohen në sfond, një nga një, që dritarja të hapet menjëherë.</summary>
    void Thumbs()
    {
        var todo = _rows.Select(r => (r.E, r.Pic)).ToList();
        Task.Run(() =>
        {
            foreach (var (e, pic) in todo)
            {
                if (_closed) return;
                try
                {
                    var t = LibThumb.Of(e); var x = t.Extents;
                    double k = Math.Min(60 / Math.Max(x.W, 1), 42 / Math.Max(x.H, 1));   // piksel për mm
                    var img = new DrawingImage(SheetPainter.Build(t.Items, 0.9 / k)); img.Freeze();
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, () => pic.Source = img);
                }
                catch (Exception ex) { VkLog.Write("biblioteka: figura " + e.Id, ex); }
            }
        });
    }

    // ================================================================= lista

    /// <summary>
    /// Çdo fjalë e kërkimit duhet të gjendet te kodi, emri, grupi ose përdorimi; kur asnjë model nuk e ka aty, kërkohet edhe te
    /// "ku përdoret" dhe "si vendoset" (pa dallim ë/e, ç/c).
    /// </summary>
    void Filter()
    {
        var words = Plain(_search.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool In(LibEntry e, bool full)
        {
            string all = Plain($"{e.Id} {e.Name} {e.Group} {UseShort(e.Use)}" + (full ? $" {e.ShapeCode} {string.Join(' ', e.Where)} {string.Join(' ', e.Place)}" : ""));
            return words.All(all.Contains);
        }
        bool deep = !_rows.Any(r => In(r.E, false));
        foreach (var r in _rows) r.Box.Visibility = In(r.E, deep) ? Visibility.Visible : Visibility.Collapsed;
        foreach (var g in _rows.GroupBy(r => r.Head)) g.Key.Visibility = g.Any(r => r.Box.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
        var seen = _rows.Where(r => r.Box.Visibility == Visibility.Visible).ToList();
        // modeli i zgjedhur mbetet kur është në listë; përndryshe zgjidhet i pari
        if (words.Length > 0 && seen.Count > 0 && seen.All(r => r.E != _e)) Select(seen[0].E);
        if (words.Length > 0) _status.Text = seen.Count == 0 ? $"Asnjë model për \"{_search.Text}\"." : $"{seen.Count} modele për \"{_search.Text}\".";
    }

    static string Plain(string s) => s.ToLowerInvariant().Replace('ë', 'e').Replace('ç', 'c');

    void Step(int d)
    {
        var seen = _rows.Where(r => r.Box.Visibility == Visibility.Visible).ToList();
        int i = seen.FindIndex(r => r.E == _e) + d;
        if (i >= 0 && i < seen.Count) Select(seen[i].E);
    }

    internal void Select(LibEntry e)
    {
        if (_e == e) return;
        _e = e;
        foreach (var r in _rows)
        {
            bool on = r.E == e;
            r.Box.Background = on ? Ui.B(Ui.RedSoft) : Brushes.Transparent;
            r.Box.BorderBrush = on ? Ui.B(Ui.Red) : Brushes.Transparent;
            if (on) r.Box.BringIntoView();
        }
        _name.Text = $"{e.Id}  {e.Name}";
        _use.Text = e.Use == LibUse.Yes ? "Përdoret" + (e.UseNote.Length > 0 ? ": " + e.UseNote : ".") : (e.Use == LibUse.Conditional ? "Me kushte: " : "Vetëm për njohje: ") + e.UseNote;
        _use.Foreground = Ui.B(e.Use == LibUse.Yes ? Ui.Green : e.Use == LibUse.Conditional ? Ui.Orange : Ui.Red);
        Fields();
        Rebuild(false);
    }

    // ================================================================= vlerat

    /// <summary>Përmasat futen në cm (si në fletë); brenda bibliotekës janë mm.</summary>
    static double Scale(LibInput i) => i.Unit == "mm" ? 10 : 1;
    static string UnitText(LibInput i) => i.Unit == "mm" ? "cm" : i.Unit;
    static string Num0(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    void Fields()
    {
        _inputs.Children.Clear();
        if (_e is not { } e) return;
        var now = new LibValues(e, _given.GetValueOrDefault(e.Id));
        foreach (var i in e.Inputs)
        {
            void Put(double v)
            {
                if (!_given.TryGetValue(e.Id, out var g)) _given[e.Id] = g = new Dictionary<string, double>();
                if (g.TryGetValue(i.Key, out var old) && Math.Abs(old - v) < 1e-9) return;
                g[i.Key] = v;
                _delay.Stop(); _delay.Start();
            }
            FrameworkElement ctl; UIElement? after = null;
            if (i.Options is { } o)
            {
                var cb = Ui.Combo(136);
                foreach (var (text, v) in o) cb.Items.Add(new ComboBoxItem { Content = text, Tag = v });
                cb.SelectedIndex = Math.Max(0, o.ToList().FindIndex(q => Math.Abs(q.Value - now[i.Key]) < 1e-9));
                cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is ComboBoxItem { Tag: double v }) Put(v); };
                ctl = cb;
            }
            else
            {
                double k = Scale(i);
                var tb = new TextBox { Width = 80, Height = 25, Margin = new Thickness(4, 0, 6, 0), TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center, Text = Num0(now[i.Key] / k) };
                string range = $"{Num0(i.Min / k)} – {Num0(i.Max / k)} {UnitText(i)}";
                tb.ToolTip = i.Tip.Length > 0 ? $"{i.Tip} ({range})" : range;
                var note = Ui.T(UnitText(i), 11, false, Ui.Sub);
                // ndërsa shkruan: vlera e lexueshme brenda kufijve zbatohet; jashtë kufijve kutia bëhet e kuqe dhe thotë kufijtë
                void Read(bool done)
                {
                    bool ok = double.TryParse(tb.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v);
                    double mm = ok ? v * k : now[i.Key];
                    bool inside = ok && mm >= i.Min - 1e-9 && mm <= i.Max + 1e-9;
                    if (done)
                    {
                        mm = Math.Clamp(mm, i.Min, i.Max);
                        tb.Text = Num0(mm / k); inside = true;
                        Put(mm);
                    }
                    else if (inside) Put(mm);
                    tb.BorderBrush = Ui.B(inside ? Color.FromRgb(171, 173, 179) : Ui.Red);
                    note.Text = inside ? UnitText(i) : range; note.Foreground = Ui.B(inside ? Ui.Sub : Ui.Red);
                }
                tb.TextChanged += (_, _) => { if (tb.IsKeyboardFocusWithin) Read(false); };
                tb.LostKeyboardFocus += (_, _) => Read(true);
                tb.KeyDown += (_, a) => { if (a.Key == Key.Enter) { Read(true); tb.SelectAll(); } };
                tb.GotKeyboardFocus += (_, _) => tb.SelectAll();
                ctl = tb; after = note;
            }
            _inputs.Children.Add(Ui.Row(i.Label, ctl, after, 156));
        }
    }

    // ================================================================= llogaritja

    /// <summary>Fleta dhe kontrollet në sfond; shfaqet vetëm kërkesa e fundit.</summary>
    async void Rebuild(bool keepView)
    {
        if (_e is not { } e) return;
        int me = ++_ask;
        var given = _given.TryGetValue(e.Id, out var g) ? new Dictionary<string, double>(g) : null;
        _reset.IsEnabled = given is { Count: > 0 };
        double zoom = _sheet.Zoom;
        try
        {
            var (res, scene) = await Task.Run(() =>
            {
                var r = e.Build(given);
                var s = new SheetScene(LibSheet.Make(e, r, new LibValues(e, given), LibSheet.Code(e)), Info());
                s.Warm(SheetScene.MinW(zoom));
                return (r, s);
            });
            if (me != _ask || _closed) return;
            _sheet.Show(scene, keepView);
            Results(res);
        }
        catch (Exception ex)
        {
            VkLog.Write("biblioteka " + e.Id, ex);
            if (me != _ask) return;
            _sheet.Show(null, false);
            _verdict.Text = "Me këto vlera modeli nuk ndërtohet"; _verdict.Foreground = Ui.B(Ui.Red);
            _result.Children.Clear();
            _status.Text = $"{e.Id}: {ex.GetBaseException().Message}";
        }
        finally { _shown = Math.Max(_shown, me); }
    }

    static ProjectInfo Info() => Session.Project?.Info ?? new ProjectInfo();

    void Results(LibResult r)
    {
        _result.Children.Clear();
        _verdict.Text = r.Ok switch { true => "KALON: të gjitha kontrollet", false => $"NUK KALON: {r.Lines.Count(l => l.Ok == false)} kontrolle", _ => "Pa kontrolle: vetëm llogaritje" };
        _verdict.Foreground = Ui.B(r.Ok switch { true => Ui.Green, false => Ui.Red, _ => Ui.Sub });
        TextBlock W(string s, double h, bool bold, Color c, Thickness m) => new() { Text = s, FontSize = h, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Ui.B(c), TextWrapping = TextWrapping.Wrap, Margin = m };
        foreach (var l in r.Lines)
        {
            if (l.Kind == LineKind.Head) { _result.Children.Add(W(l.Text, 12, true, Ui.Ink, new Thickness(0, 12, 0, 3))); continue; }
            if (l.Kind == LineKind.Note) { _result.Children.Add(W(l.Text, 11.5, false, Ui.Sub, new Thickness(0, 3, 0, 3))); continue; }
            var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MaxWidth = 165 });
            if (l.Ok is { } ok) { var dot = Ui.Dot(ok ? Ui.Green : Ui.Red, 7); dot.VerticalAlignment = VerticalAlignment.Top; dot.Margin = new Thickness(0, 5, 0, 0); dot.HorizontalAlignment = HorizontalAlignment.Left; g.Children.Add(dot); }
            var t = new StackPanel();
            t.Children.Add(W(l.Text, 12, false, Ui.Ink, new Thickness(0)));
            if (l.Clause.Length > 0) t.Children.Add(W(l.Clause, 10.5, false, Ui.Sub, new Thickness(0)));
            Grid.SetColumn(t, 1); g.Children.Add(t);
            var v = W(l.Result, 12, true, l.Ok == false ? Ui.Red : Ui.Ink, new Thickness(8, 0, 0, 0));
            v.TextAlignment = TextAlignment.Right;
            Grid.SetColumn(v, 2); g.Children.Add(v);
            string full = string.Join("\n", new[] { l.Formula, l.Numbers }.Where(x => x.Length > 0));
            if (full.Length > 0) g.ToolTip = full;
            g.Background = Brushes.Transparent;   // që shpjegimi të dalë mbi gjithë rreshtin
            _result.Children.Add(g);
        }
        if (r.Bars.Count > 0)
            _result.Children.Add(W($"Hekuri për {r.Per}: {Num0(Math.Round(r.Bars.Sum(b => b.Kg), 1))} kg", 12, true, Ui.Ink, new Thickness(0, 12, 0, 0)));
    }

    // ================================================================= daljet

    void OutMenu()
    {
        if (_busy || _e is not { } e) return;
        var m = new ContextMenu { PlacementTarget = _out, Placement = PlacementMode.Bottom };
        void Head(string s) => m.Items.Add(new MenuItem { Header = s, IsEnabled = false, FontWeight = FontWeights.SemiBold });
        void I(string h, Func<Task<string>> go) { var i = new MenuItem { Header = h }; i.Click += async (_, _) => await Run(go); m.Items.Add(i); }
        foreach (var all in new[] { false, true })
        {
            if (all) m.Items.Add(new Separator());
            Head(all ? $"Gjithë biblioteka ({LibCatalog.All.Count} fletë)" : $"Vetëm {e.Id}");
            Func<SheetPack> make = Maker(all ? LibCatalog.All : new[] { e });
            if (Host.SavePack is { } save)
                foreach (var ext in new[] { "dwg", "dxf", "pdf" }) I(ext.ToUpperInvariant() + "…", () => save(this, all ? "BIBLIOTEKA" : e.Id, ext, make));
            if (Host.DrawPack is { } draw)
            {
                I("Vizato në AutoCAD-in e hapur", async () => await draw(await Task.Run(make), false));
                I("Vizato në AutoCAD-in e hapur, me layout", async () => await draw(await Task.Run(make), true));
            }
        }
        m.IsOpen = true;
    }

    /// <summary>Ndërtimi i paketës me vlerat e kësaj dritareje (kopje: punon në sfond).</summary>
    Func<SheetPack> Maker(IEnumerable<LibEntry> which)
    {
        var given = _given.ToDictionary(k => k.Key, k => (IReadOnlyDictionary<string, double>)new Dictionary<string, double>(k.Value));
        var list = which.ToList(); var info = Info();
        return () => LibSheet.Pack(list, given, info, (id, ex) => VkLog.Write("biblioteka " + id, ex));
    }

    async Task Run(Func<Task<string>> work)
    {
        if (_busy) return;
        _busy = true; _out.IsEnabled = false; _status.Text = "duke ndërtuar fletët…";
        try { _status.Text = await work(); }
        catch (Exception ex) { VkLog.Write("BIBLIOTEKA", ex); _status.Text = $"GABIM: {ex.GetBaseException().Message} (detajet te {VkLog.PathText})"; }
        finally { _busy = false; _out.IsEnabled = true; }
    }

    // ================================================================= për provën pa njeri (Vaeku Studio --prova)

    internal bool Idle => _shown == _ask && _e is not null && !_delay.IsEnabled && _rows.All(r => r.Pic.Source is not null);
    internal string VerdictText => _verdict.Text;
    internal string Id => _e?.Id ?? "";
    internal void ShowFigure() { if (_sheet.Scene?.Boxes.TryGetValue("figura", out var b) == true) _sheet.FitBox(b); }
    internal void Find(string text) => _search.Text = text;
    /// <summary>Vendos një vlerë si përdoruesi (mm, kN …) dhe rillogarit.</summary>
    internal void Set(string key, double v)
    {
        if (_e is null) return;
        if (!_given.TryGetValue(_e.Id, out var g)) _given[_e.Id] = g = new Dictionary<string, double>();
        g[key] = v; Fields(); Rebuild(true);
    }
}
