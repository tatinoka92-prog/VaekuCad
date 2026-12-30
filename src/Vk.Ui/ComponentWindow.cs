using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Grid = System.Windows.Controls.Grid;
using Path = System.IO.Path;

namespace Vk.Ui;

/// <summary>
/// Dritarja e komponentëve (mockup-i i Urimit), një skedë për çdo lloj (<see cref="ComponentKinds"/>): kolonat, trarët, muret,
/// kafazi, bazamenti, soletat, themeli, shkallët, rampa, pishina. Sipër skedat dhe dritat e lidhjeve;
/// majtas lista me filtrat; në mes fleta (Fleta / Pamja / Prerjet / 3D) me FLETA DHE SHKALLA; djathtas paneli i armimit;
/// poshtë burimi, "Ruaj ndryshimet", "Eksporto tabelën" dhe "Design → AutoCAD". AutoCAD nuk preket deri te Design.
/// <para>
/// Shpejtësia: çdo llogaritje (armimi i panelit, fleta, 3D) bëhet në sfond mbi një kopje të projektit, një nga një, dhe
/// shfaqet vetëm e fundit; dritarja nuk ngrin. Fleta vizatohet si figurë dhe lëviz pa u rivizatuar.
/// </para>
/// </summary>
public sealed partial class ComponentWindow : Window
{
    static ComponentWindow? _one;

    string _kind = Components.Columns;
    ComponentKind K => ComponentKinds.Get(_kind);
    bool Col => _kind == Components.Columns;
    List<ComponentItem> _items = new();
    ComponentItem? _item;
    // pamja e fundit e ardhur nga sfondi
    EditSession? _session;
    EditView? _view;
    Dictionary<string, string> _values = new();
    IReadOnlyDictionary<string, string> _autoOf = new Dictionary<string, string>();
    List<Sheet> _sheets = new();
    List<SheetScene> _scenes = new();
    int _sheetIdx = -1;
    bool _dirty, _loading;
    string _filter = "all", _floor = "";
    string _seg = "Fleta";
    Dictionary<int, string> _viewFmt = new();
    string? _pendingMark, _pendingId;
    bool _closed;

    // ---------------- sipër
    readonly StackPanel _tabs = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(24, 0, 0, 0) };
    readonly StackPanel _lights = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
    readonly DispatcherTimer _lightTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    // ---------------- majtas
    readonly TextBlock _leftHead = Ui.T("", 12, true, null, new Thickness(12, 12, 12, 6));
    readonly TextBox _search = new() { Margin = new Thickness(12, 0, 12, 6), Padding = new Thickness(6, 4, 6, 4), BorderBrush = Ui.B(Ui.Line) };
    readonly TextBlock _searchHint = Ui.T("Kërko: K1, A/1, 40×60…", 12, false, Ui.Grey, new Thickness(20, 0, 0, 6));
    readonly WrapPanel _chips = new() { Margin = new Thickness(10, 0, 10, 6) };
    readonly ListBox _list = new() { BorderThickness = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch, Background = Brushes.White };
    readonly WrapPanel _footCounts = new() { Margin = new Thickness(12, 6, 12, 2) };
    readonly TextBlock _footSheets = Ui.T("", 11, false, Ui.Sub, new Thickness(12, 0, 12, 8));
    // ---------------- mes
    readonly StackPanel _segs = new() { Orientation = Orientation.Horizontal };
    readonly TextBlock _sheetText = Ui.T("", 12, true, null, new Thickness(14, 0, 0, 0));
    readonly ComboBox _sheetPick = new() { MinWidth = 220, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    readonly TextBlock _busy = Ui.T("", 11, false, Ui.Orange, new Thickness(0, 0, 10, 0));
    readonly ComboBox _fmt = Ui.Combo(170), _applies = Ui.Combo(190);
    /// <summary>Kutitë e shkallëve: pamja, prerjet dhe (shkallët, rampa, pishina) plani; emrat vijnë nga lloji i fletës.</summary>
    readonly (ScaleSlot Slot, ComboBox Box, TextBlock Label)[] _scales =
        new[] { (ScaleSlot.View, 120), (ScaleSlot.Section, 110), (ScaleSlot.Detail, 110) }.Select(x => (x.Item1, Ui.Combo(x.Item2), Ui.T("", 12, false, Ui.Sub, new Thickness(6, 0, 2, 0)))).ToArray();
    readonly SheetView _sheetView = new();
    readonly Rebar3DView _view3d = new() { Visibility = Visibility.Collapsed };
    readonly TextBlock _warn = new() { Foreground = Ui.B(Ui.Orange), TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(10, 3, 10, 3) };
    readonly Button _resetMoves = new() { Content = "↺ blloqet në vendet e pluginit", Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(10, 0, 0, 4), FontSize = 11, Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Left, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line) };
    readonly Button _autoFmt = new() { Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(10, 2, 0, 6), FontSize = 12, FontWeight = FontWeights.SemiBold, Background = Brushes.White, Foreground = Ui.B(Ui.Red), BorderBrush = Ui.B(Ui.Red), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = "Heq formatin dhe shkallën e zgjedhur me dorë" };
    // ---------------- djathtas
    readonly ContentControl _right = new();
    readonly ColumnPanelView _colPanel = new();
    readonly EditorView _editor = new();
    readonly StackPanel _wallBox = new();
    readonly Button _wallReset = Ui.Flat("Kthe automatikun");
    readonly TextBlock _rightEmpty = Ui.T("Zgjidh një element majtas.", 12, false, Ui.Sub, new Thickness(16));
    // ---------------- poshtë
    readonly TextBlock _source = Ui.T("", 11, false, Ui.Sub, new Thickness(12, 0, 12, 0));
    readonly TextBlock _status = Ui.T(Hint, 11, false, Ui.Sub);
    readonly Button _save = Ui.Flat("Ruaj ndryshimet");
    readonly Button _export = Ui.Flat("Eksporto tabelën");   // Excel: hekuri dhe betoni; ose CSV
    readonly Button _sheetsOut = Ui.Flat("Eksporto në CAD / PDF…", primary: true);
    readonly Button _design = Ui.Flat("Design → AutoCAD", primary: !Host.Standalone);
    readonly MenuItem _layouts = new() { Header = "Krijo edhe layout për çdo fletë", IsCheckable = true };

    /// <summary>Udhëzimi kur s'ka gjë tjetër për të thënë: te Armimi flitet për shufrat, te fleta për blloqet.</summary>
    string Tips => _seg == Bench && OnFields ? "Klik = zgjidh shufrën · tërhiq pikën blu për gjatësinë · ↑ ↓ = Ø · ← → = hapi · Delete = si programi · rrota = zmadho · Ctrl+Z = kthe" : _seg == Bench && OnSlabs ? "Klik = zgjidh shufrat ose panelin · tërhiq grupin, skajin ose zonën · dyklik = të njëjtat · Delete = fshi · Ctrl+Z = kthe" : _seg == Bench && OnWalls ? "Klik = zgjidh · tërhiq rreshtin, fundin e koloncinës ose shufrën · Delete = fshi · PageUp / PageDown = kati tjetër · Ctrl+Z = kthe" : _seg == Bench && Col ? "Klik = zgjidh · tërhiq shufrën ose kufirin e zonës · Delete = fshi · PageUp / PageDown = kati tjetër · Ctrl+Z = kthe" : _seg == Bench ? "Klik = zgjidh · tërhiq skajin e shufrës ose kufirin e stafave · Delete = fshi · rrota = zmadho · Ctrl+Z = kthe" : Hint;
    static string Hint => Host.Standalone ? "Klik në fletë → zgjidhet në panel · blloqet i tërheq me maus · Ctrl+klik ose dritare me maus = disa bashkë" : "Klik në fletë → zgjidhet në panel · AutoCAD nuk preket deri te \"Design\"";

    /// <summary>
    /// Hap (ose sjell përpara) dritaren në skedën e llojit; <paramref name="mark"/> (marka, grupi ose aksi) ose
    /// <paramref name="id"/> (elementi i klikuar në plan) zgjedh rreshtin.
    /// </summary>
    /// <param name="draft">Ndryshimet e paruajtura të panelit nga ruajtja automatike: rikthehen si të paruajtura.</param>
    public static ComponentWindow? Show(string kind, string? mark = null, string? id = null, PanelDraft? draft = null)
    {
        if (Session.Project is null) return null;
        if (_one is null || _one._closed)
        {
            _one = new ComponentWindow { _kind = kind, _pendingMark = mark, _pendingId = id, _pendingDraft = draft };
            _one.Tabs(); _one.FirstSegment(); _one.Loading();
            Shell.Place(_one); Shell.Track(_one); Host.ShowModeless(_one);   // Loaded → Reload
        }
        else
        {
            var w = _one;
            if (!w.IsVisible) w.Show();
            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
            Shell.Place(w); w.Activate();
            void Go()
            {
                w._pendingMark = mark; w._pendingId = id; w._pendingDraft = draft;
                if (w._kind != kind) w.SwitchKind(kind);
                else w.Reload(detail: false);
            }
            // një element tjetër (p.sh. nga plani): ndryshimet e paruajtura pyeten; pa zgjedhje të re paneli mbetet ku është
            if (w._kind == kind && mark is null && id is null && draft is null) Go(); else w.Ask(Go, null);
        }
        return _one;
    }

    /// <summary>Dritarja rifreskohet pas ndryshimeve nga jashtë (Claude, VKFLETA, VKEDITO, importi).</summary>
    public static void RefreshAll()
    {
        if (_one is { _closed: false, IsVisible: true } w) w.Reload(detail: false);
    }

    public static IEnumerable<string> OpenKinds => _one is { _closed: false, IsVisible: true } w ? new[] { w._kind } : Array.Empty<string>();

    /// <summary>Mbyll dritaren (kur është hapur) dhe vazhdon me <paramref name="then"/>; "Anulo" te pyetja e ruajtjes e ndal.</summary>
    public static void CloseThen(Action then)
    {
        if (_one is not { _closed: false } w) { then(); return; }
        // pyetja "T'i ruaj?" është e hapur: përgjigjja e saj vendos, një mbyllje e dytë do të jepte gabim
        if (w._closing) { w.Activate(); return; }
        w._afterClose = then;
        w.Close();
    }

    /// <summary>Për provën automatike: dritarja e hapur, a ka mbaruar sfondi, kalimi te një pamje (Fleta, Prerjet, 3D).</summary>
    internal static ComponentWindow? Current => _one is { _closed: false } w ? w : null;
    internal bool Idle => _running == 0 && _item is not null;
    internal string StatusText => _status.Text;
    internal bool Unsaved => _dirty;
    internal void Note(string s) => _status.Text = s;
    internal void ShowSegment(string s) => Segment(s);

    PanelDraft? _pendingDraft;
    /// <summary>Ndryshimet e panelit që nuk janë ruajtur ende, për ruajtjen automatike; null = asnjë.</summary>
    public static PanelDraft? Draft() =>
        _one is { _closed: false, _dirty: true, _session: { } s } w ? new PanelDraft(w._kind, s.Ref, w._view?.Title ?? w._item?.Mark ?? "", w.CurrentValues(), w._bench is { Dirty: true } b ? b.Result() : null, w._colBench?.Carry, w._wallBench is { Dirty: true } q ? q.Result() : null, w._slabBench is { Dirty: true } z ? z.Result() : null) : _one is { _closed: false } o ? o._pendingDraft : null;

    /// <summary>Ruan panelin e hapur, kur ka ndryshime, dhe vazhdon.</summary>
    internal static void SaveAll(Action then)
    {
        if (_one is { _closed: false, _dirty: true, _session: not null } w) w.Save(null, then); else then();
    }

    Action? _afterClose;
    bool _closeOk, _closing;

    /// <summary>Mbyllja me ndryshime të paruajtura: pyet, si kur kalon te një element tjetër.</summary>
    void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_closeOk || !_dirty || _session is null || Host.Ending) return;
        MessageBoxResult r;
        _closing = true;
        try { r = MessageBox.Show(this, $"Ndryshimet e {Edited} nuk janë ruajtur. T'i ruaj para mbylljes?", "VAEKU", MessageBoxButton.YesNoCancel, MessageBoxImage.Question); }
        finally { _closing = false; }
        if (r == MessageBoxResult.No) return;
        e.Cancel = true;
        if (r == MessageBoxResult.Cancel) { _afterClose = null; return; }
        Save(null, () => { _closeOk = true; Close(); });
    }

    ComponentWindow()
    {
        Title = !Host.Standalone ? "VAEKU – Armimi · dritarja e komponentëve" : $"{Host.Name} – Armimi";
        Icon = Icons.Get(Icons.Column, 32);
        Ui.Theme(this);
        System.Windows.Automation.AutomationProperties.SetAutomationId(_status, "gjendja");
        Width = Math.Min(1760, SystemParameters.WorkArea.Width * 0.94);
        Height = Math.Min(1040, SystemParameters.WorkArea.Height * 0.92);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        if (SystemParameters.WorkArea.Width < 1500) WindowState = WindowState.Maximized;   // laptop: gjithë ekrani
        Background = Ui.B(Ui.Paper);
        FontFamily = new FontFamily("Segoe UI");
        Closing += OnClosing;
        Closed += (_, _) =>
        {
            _closed = true; _cardJob++; Session.FitChanged -= FitChanged; _fit.Stop(); _lightTimer.Stop();
            if (_afterClose is { } go) { _afterClose = null; Dispatcher.BeginInvoke(go); }
        };

        // tre rreshta: koka | trupi | shiriti poshtë (rreshta, jo DockPanel: shiriti rri gjithmonë poshtë)
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var header = Header(); Grid.SetRow(header, 0); root.Children.Add(header);
        var body = Body(); Grid.SetRow(body, 1); root.Children.Add(body);
        var bottom = Bottom(); Grid.SetRow(bottom, 2); root.Children.Add(bottom);
        Content = root;

        Session.FitChanged += FitChanged;
        Loaded += (_, _) => { Lights(); _lightTimer.Start(); Reload(detail: false); };
        _lightTimer.Tick += (_, _) => Lights();
        PreviewKeyDown += (_, e) =>
        {
            if (Shell.FileKey(this, e, _dirty)) return;
            if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control) { Save(); e.Handled = true; return; }
            if (SheetKeys(e)) { e.Handled = true; return; }
            if (_seg == Bench) ToBench(e);
        };
    }

    // ================================================================= ndërtimi i pamjes

    UIElement Header() => Shell.Header(_tabs, _lights);
    void Tabs() => Shell.FillTabs(_tabs, _kind, k => { if (Components.Kinds.Contains(k)) SwitchKind(k); else Shell.Open(k); });
    void Lights() => Shell.FillLights(_lights);

    UIElement Body()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(310), MinWidth = 220 });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 320 });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(450), MinWidth = 340 });
        void Put(UIElement e, int c) { Grid.SetColumn(e, c); g.Children.Add(e); }
        Put(ListPane(), 0);
        Put(new GridSplitter { Width = 4, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Ui.B(Ui.Line) }, 1);
        Put(Middle(), 2);
        Put(_rightSplit = new GridSplitter { Width = 4, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Ui.B(Ui.Line) }, 3);
        Put(Right(), 4); _rightCol = g.ColumnDefinitions[4];
        LibSetup(g); Put(_ghosts, 0); Grid.SetColumnSpan(_ghosts, 5); Panel.SetZIndex(_ghosts, 9);   // hija e elementit që tërhiqet nga lista "Fletët"
        return g;
    }

    UIElement ListPane()
    {
        var g = new Grid { Background = Brushes.White };
        for (int i = 0; i < 6; i++) g.RowDefinitions.Add(new RowDefinition { Height = i == 4 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        void Put(UIElement e, int r) { Grid.SetRow(e, r); g.Children.Add(e); }
        Put(ListMode(), 0);
        Put(_leftHead, 1);
        var sg = new Grid();
        sg.Children.Add(_search);
        _searchHint.IsHitTestVisible = false;
        sg.Children.Add(_searchHint);
        Put(sg, 2);
        Put(_chips, 3);
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
        Put(_list, 4);
        var foot = new StackPanel();
        foot.Children.Add(_footCounts);
        foot.Children.Add(_footSheets);
        Put(new Border { Child = foot, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0) }, 5);
        Put(_cards, 1); Grid.SetRowSpan(_cards, 4); _cards.Margin = new Thickness(0, 8, 0, 0); Put(_lib, 1); Grid.SetRowSpan(_lib, 5);

        _search.TextChanged += (_, _) => { _searchHint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; FillList(); };
        _list.SelectionChanged += (_, _) =>
        {
            if (_loading || _list.SelectedItem is not ListBoxItem { Tag: ComponentItem it }) return;
            if (_item is not null && it.RowKey == _item.RowKey) return;
            if (SameFloor(it)) return; Ask(() => Select(it), FillList);
        };
        return g;
    }

    UIElement Middle()
    {
        var g = new Grid { Background = Ui.B(Color.FromRgb(228, 229, 231)) };
        for (int i = 0; i < 4; i++) g.RowDefinitions.Add(new RowDefinition { Height = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        void Put(UIElement e, int r) { Grid.SetRow(e, r); g.Children.Add(e); }

        // skedat Fleta | Pamja | Prerjet | 3D, fleta dhe zmadhimi
        var top = new DockPanel { Background = Brushes.White, Height = 42 };
        var zoom = _zoomBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        Button Z(string s, Action a)
        {
            var b = new Button { Content = s, MinWidth = 28, Height = 26, Margin = new Thickness(2, 0, 2, 0), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Cursor = Cursors.Hand, Padding = new Thickness(8, 0, 8, 0) };
            b.Click += (_, _) => a();
            return b;
        }
        zoom.Children.Add(ThinToggle());
        zoom.Children.Add(Z("−", () => { if (_seg == "3D") _view3d.Zoom(1 / 1.25); else _sheetView.ZoomBy(1 / 1.25); }));
        zoom.Children.Add(Z("Gjithë fleta", () => Segment("Fleta")));
        zoom.Children.Add(Z("+", () => { if (_seg == "3D") _view3d.Zoom(1.25); else _sheetView.ZoomBy(1.25); }));
        DockPanel.SetDock(zoom, Dock.Right); DockPanel.SetDock(_busy, Dock.Right);
        top.Children.Add(zoom); top.Children.Add(_busy);
        var leftTop = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        leftTop.Children.Add(new Border { BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = _segs });
        leftTop.Children.Add(_sheetText);
        leftTop.Children.Add(_sheetPick);
        top.Children.Add(leftTop);
        Segs();
        Put(new Border { Child = top, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 0, 1) }, 0);

        // FLETA DHE SHKALLA
        var opt = new WrapPanel { Margin = new Thickness(12, 6, 12, 6), VerticalAlignment = VerticalAlignment.Center };
        opt.Children.Add(Ui.T("FLETA DHE SHKALLA", 11, true, Ui.DarkRed, new Thickness(0, 0, 14, 0)));
        void O(string l, ComboBox cb)
        {
            // emri dhe kutia rrinë bashkë kur rreshti thyhet në ekran të vogël
            var one = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
            one.Children.Add(Ui.T(l, 12, false, Ui.Sub, new Thickness(6, 0, 2, 0))); one.Children.Add(cb);
            opt.Children.Add(one);
        }
        O("Fleta", _fmt);
        foreach (var (_, cb, l) in _scales)
        {
            var one = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
            one.Children.Add(l); one.Children.Add(cb); opt.Children.Add(one);
        }
        O("Vlen për", _applies);
        opt.Children.Add(_align = MakeAlign());
        opt.Children.Add(_cutBar = CutBar());
        opt.Children.Add(FitButton());
        foreach (var cb in _scales.Select(x => x.Box).Prepend(_fmt))
        {
            cb.IsEditable = true; cb.IsReadOnly = true;   // kutia tregon tekstin e shkurtër, lista përshkrimet
            cb.SelectionChanged += (_, _) => Guard("FLETA", OptionsChanged);
        }
        _applies.SelectionChanged += (_, _) => { if (!_loading) ShowOptions(); };
        var optRow = new Border { Child = opt, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 0, 1) };
        Put(optRow, 1);

        var host = new Grid();
        host.Children.Add(_sheetView);
        host.Children.Add(_view3d);
        Put(host, 2);
        var warn = new StackPanel { Background = Brushes.White };
        warn.Children.Add(_tryBar); warn.Children.Add(_guests);
        // paralajmërimet nuk e mbulojnë fletën: katër rreshta, pjesa tjetër me rrotë
        warn.Children.Add(new ScrollViewer { Content = _warn, MaxHeight = 72, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        _autoFmt.Click += (_, _) => Guard("fleta", () => ToAuto()); warn.Children.Add(_autoFmt);
        warn.Children.Add(_resetMoves);
        Put(warn, 3);
        _sheetRows = new UIElement[] { optRow, host, warn }; Put(BenchPane(), 1); Grid.SetRowSpan(_benchView, 3); Put(_colView, 1); Grid.SetRowSpan(_colView, 3); Put(_wallView, 1); Grid.SetRowSpan(_wallView, 3); Put(_slabView, 1); Grid.SetRowSpan(_slabView, 3); Put(_fieldView, 1); Grid.SetRowSpan(_fieldView, 3);

        _sheetView.BlocksMoved += m => Guard("LËVIZ", () => Moved(m));
        _sheetView.BlockClicked += (_, rf) => Guard("ELEMENTI", () => PanelFor(rf));
        _sheetView.BlocksDeleted += k => Guard("FSHIJ", () => Deleted(k));
        _sheetView.UndoAsked += () => Guard("MBRAPSHT", UndoSheet);
        _sheetView.CutPicked += c => Guard("PRIT", () => CutRow(c));
        _sheetView.CutEnded += () => Guard("PRIT", SelectionText);
        _sheetView.SelectionChanged += () => Guard("ZGJEDHJA", SelectionText);
        _sheetView.HoverChanged += k => { if (k is null || k == _detSaid.Block) SelectionText(); else _status.Text = $"Blloku: {BlockText(k)} – tërhiqe me të majtën ose lëvize me shigjetat (Shift = 5 mm); Ctrl+klik e shton te grupi; Delete e fshin nga fleta."; };
        _resetMoves.Click += (_, _) => Guard("VENDET", ResetMoves);
        _sheetPick.SelectionChanged += (_, _) =>
        {
            if (_loading || _sheetPick.SelectedIndex < 0) return;
            EndTry(show: false); _sheetIdx = _sheetPick.SelectedIndex; ShowSheet(false); ShowOptions();
        };
        return g;
    }

    /// <summary>Butoni "Vija të holla" (si Thin Lines te Revit): vetëm për ekranin, i njëjtë për të gjitha dritaret dhe mbahet mend.</summary>
    internal static Button ThinToggle()
    {
        var b = new Button { MinWidth = 28, Height = 26, Margin = new Thickness(2, 0, 10, 0), Cursor = Cursors.Hand, Padding = new Thickness(8, 0, 8, 0), Content = "Vija të holla" };
        b.ToolTip = "Gjatë punës çdo vijë del e hollë. Trashësitë e vërteta dalin në PDF dhe në printim; te DWG/DXF rrinë te shtresat.\nKlik: shfaq trashësitë edhe në ekran.";
        System.Windows.Automation.AutomationProperties.SetAutomationId(b, "vijat_e_holla");
        void Look()
        {
            bool on = SheetPainter.Thin;
            b.Background = on ? Ui.B(Color.FromRgb(21, 101, 192)) : Brushes.White; b.Foreground = on ? Brushes.White : Ui.B(Ui.Ink); b.BorderBrush = Ui.B(on ? Color.FromRgb(21, 101, 192) : Ui.Line);
        }
        Look();
        b.Loaded += (_, _) => { SheetPainter.ThinChanged -= Look; SheetPainter.ThinChanged += Look; Look(); };
        b.Unloaded += (_, _) => SheetPainter.ThinChanged -= Look;
        b.Click += (_, _) => { SheetPainter.Thin = !SheetPainter.Thin; var s = VkSettings.Load(); s.LineWeights = !SheetPainter.Thin; s.Save(); };
        return b;
    }

    /// <summary>Rreshtimi i blloqeve të zgjedhura, shpërndarja dhe grupet (<see cref="AlignBar"/>); grupet ruhen me fletën.</summary>
    AlignBar MakeAlign()
    {
        _sheetView.Groups = () => Picked is { } s ? Session.SheetOpt.BoundFor(s.EditKey) : Array.Empty<IReadOnlyList<string>>();
        var bar = new AlignBar(new AlignHost
        {
            Keys = () => _sheetView.Selected, Groups = () => _sheetView.Groups!(), Units = _sheetView.Units, Guard = Guard, Back = () => _sheetView.Focus(), Say = t => _status.Text = t, Area = () => _sheetView.Scene?.Sheet.Format.Area,
            Apply = (by, what) => { _aligning = what; try { _sheetView.MoveBlocks(by); } finally { _aligning = null; } _sheetView.Focus(); },
            Regroup = (g, say) => { if (Picked is not { } s) return; Remember(s); Session.SheetOpt.SetBound(s.EditKey, g); Session.SaveSheetOpt(); _sheetView.InvalidateVisual(); SelectionText(); _status.Text = say; _sheetView.Focus(); },
        }) { Margin = new Thickness(10, 1, 0, 1) };
        _sheetView.GroupAsked += on => Guard("GRUPI", () => { if (on) bar.Bind(); else bar.Loose(); }); return bar;
    }

    // ================================================================= rreshtat e traut: Prit dhe Bashko

    StackPanel _cutBar = null!;
    Button _cut = null!, _join = null!;

    /// <summary>"Prit" dhe "Bashko" te fleta e trarëve (Urimi): pamja e traut ndahet te një aks, ose dy pjesë bëhen një rresht.</summary>
    StackPanel CutBar()
    {
        var one = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 1, 0, 1), Visibility = Visibility.Collapsed };
        one.Children.Add(Ui.T("Trau në fletë", 12, false, Ui.Sub, new Thickness(6, 0, 4, 0)));
        Button B(string id, string text, string tip, Action a)
        {
            var b = new Button { Content = text, Height = 24, Margin = new Thickness(2, 0, 2, 0), Padding = new Thickness(8, 0, 8, 0), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Cursor = Cursors.Hand, ToolTip = tip };
            ToolTipService.SetShowOnDisabled(b, true);
            System.Windows.Automation.AutomationProperties.SetAutomationId(b, id);
            b.Click += (_, _) => Guard(text.ToUpperInvariant(), a);
            one.Children.Add(b); return b;
        }
        _cut = B("trau_prit", "✂ Prit", "Ndaj pamjen e traut te një aks: kliko butonin, pastaj vijën e kuqe ku do ta presësh. Pjesa tjetër vazhdon në rreshtin poshtë dhe lëviz më vete.\nTrau dhe armimi i tij nuk ndryshojnë. Ctrl+Z e kthen.", CutMode);
        _join = B("trau_bashko", "⧉ Bashko", "Bashko pjesët e traut në një rresht: zgjidh rreshtat me Ctrl+klik (ose vetëm njërin: bashkohet me atë poshtë tij).\nTrau dhe armimi i tij nuk ndryshojnë. Ctrl+Z e kthen.", JoinRows);
        return one;
    }

    /// <summary>Rreshtat e traut që janë zgjedhur në fletë.</summary>
    List<BeamRow> SelectedRows() => Picked is { } s ? _sheetView.Selected.Select(k => s.Rows.FirstOrDefault(r => r.Block.Equals(k, StringComparison.OrdinalIgnoreCase))).OfType<BeamRow>().ToList() : new();

    void CutBarState()
    {
        var s = Picked;
        _cutBar.Visibility = _kind == Components.Beams && s is { Rows.Count: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        if (_cutBar.Visibility != Visibility.Visible) return;
        _cut.IsEnabled = s!.Rows.Any(r => r.Joints.Count > 0);
        _join.IsEnabled = s.Rows.Any(r => r.Of > 1);
    }

    void CutMode()
    {
        if (Picked is not { } s) return;
        if (_sheetView.CutLines is not null) { _sheetView.CutLines = null; SelectionText(); return; }
        var mv = Session.SheetOpt.MovesFor(s.EditKey); var hid = Session.SheetOpt.HiddenFor(s.EditKey); var boxes = _sheetView.Scene?.Boxes;
        var lines = new List<SheetView.CutLine>();
        foreach (var r in s.Rows)
        {
            if (hid?.Contains(r.Block, StringComparer.OrdinalIgnoreCase) == true || boxes is null || !boxes.TryGetValue(r.Block, out var bb)) continue;
            var d = mv?.FirstOrDefault(kv => kv.Key.Equals(r.Block, StringComparison.OrdinalIgnoreCase)).Value;
            double dx = d is { Length: 2 } ? d[0] : 0;
            foreach (var j in r.Joints) lines.Add(new(r.Block, r.Mark, j, r.XOf(j) + dx, bb.MinX, bb.MaxX, bb.MinY, bb.MaxY));
        }
        if (lines.Count == 0) { _status.Text = "Asnjë rresht i kësaj flete nuk ka aks ku të pritet."; return; }
        _sheetView.CutLines = lines;
        _sheetView.Focus();
        _status.Text = "PRIT: kliko vijën e kuqe te aksi ku do të ndahet trau (Esc e lë).";
    }

    void CutRow(SheetView.CutLine c) => EditRows(c.Mark, (o, key) => BeamRows.Cut(Session.Project!, Session.Rules, o, c.Mark, c.S, key), $"{c.Mark}: u pre; pjesa tjetër vazhdon në rreshtin poshtë. Ctrl+Z e kthen.");

    void JoinRows()
    {
        var rows = SelectedRows();
        if (rows.Count == 0) { _status.Text = "BASHKO: zgjidh më parë një rresht të traut (bashkohet me atë poshtë tij) ose disa me Ctrl+klik."; return; }
        EditRows(rows[0].Mark, (o, key) => BeamRows.Join(Session.Project!, Session.Rules, o, rows, key), $"{rows[0].Mark}: pjesët u bashkuan në një rresht. Ctrl+Z e kthen.");
    }

    /// <summary>Ndryshon rreshtat e traut, e ruan dhe rindërton fletën; kur nuk bëhet, arsyeja del poshtë dhe asgjë nuk ndryshon.</summary>
    void EditRows(string mark, Func<SheetOptions, string, string?> edit, string done)
    {
        if (Picked is not { } s || Session.Project is null) return;
        var before = Session.SheetOpt.Snapshot(s);
        if (edit(Session.SheetOpt, s.EditKey) is { } why) { Session.SheetOpt.Restore(before); _status.Text = why; return; }
        Remember(before);
        Session.SaveSheetOpt();
        _cutOf = (s.EditKey, mark);
        PostSheets();
        _status.Text = done;
    }
    /// <summary>Çelësi i fletës para prerjes dhe trau: fleta e re merr zhvendosjet e blloqeve të tjera.</summary>
    (string Key, string Mark)? _cutOf;

    AlignBar _align = null!;
    string? _aligning;

    /// <summary>Teksti poshtë për zgjedhjen e tanishme dhe butonat e rreshtimit.</summary>
    void SelectionText()
    {
        var l = _sheetView.Selected;
        _align.Look();
        CutBarState(); DetailLook();
        if (_detSaid.Block is { } own && (_wantBlock == own || l.Count == 1 && l[0] == own)) { _status.Text = _detSaid.Say; return; }      // "+ detaji … Ctrl+Z e kthen" mbetet derisa zgjidhet diçka tjetër
        _detSaid = default;
        _status.Text = l.Count switch
        {
            0 => Tips,
            1 => $"Zgjedhur: {BlockText(l[0])} – Ctrl+klik shton blloqe të tjera; shigjetat e lëvizin 1 mm (Shift = 5 mm).",
            _ => $"Zgjedhur {l.Count} blloqe: {string.Join(", ", l.Take(4).Select(BlockText))}{(l.Count > 4 ? " …" : "")} – tërhiqi bashkë, rreshtoji me butonat sipër, Delete i fshin.",
        };
    }

    void Segs()
    {
        _segs.Children.Clear();
        foreach (var s in Benched ? new[] { Bench, "Fleta", "Pamja", "Prerjet", "3D" } : new[] { "Fleta", "Pamja", "Prerjet", "3D" })
        {
            bool on = s == _seg, has = s is Bench or "Fleta" or "3D" || Scene is null || Blocks(s).Any() || _scenes.Any(x => Blocks(s, x).Any());
            var b = new Button
            {
                Content = s, IsEnabled = has || on, ToolTip = has ? null : "Kjo fletë nuk ka blloqe të tilla.", Padding = new Thickness(12, 3, 12, 3), BorderThickness = new Thickness(0), Cursor = Cursors.Hand,
                Background = on ? Ui.B(Ui.Red) : Brushes.White, Foreground = on ? Brushes.White : Ui.B(Ui.Ink), FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal,
            };
            string k = s;
            ToolTipService.SetShowOnDisabled(b, true);
            System.Windows.Automation.AutomationProperties.SetAutomationId(b, "pamja_" + s);
            b.Click += (_, _) => Segment(k);
            _segs.Children.Add(b);
        }
    }

    /// <summary>Blloqet e fletës që i përkasin pamjes (pamja, plani, trau, brinja, pilota) ose prerjeve dhe detajeve.</summary>
    IEnumerable<string> Blocks(string seg, SheetScene? of = null)
    {
        if ((of ?? Scene) is not { } sc) return Array.Empty<string>();
        string[] views = _kind is Components.Ramps or Components.Pools ? new[] { "plani" } : new[] { "pamja", "plani", "tra-", "brinja ", "pilota" };
        string[] cuts = { "prerja", "detaji", "kryqezimi", "brinja shperndarese", "stafat" };
        bool At(string k, string[] w) => w.Any(x => k.StartsWith(x, StringComparison.OrdinalIgnoreCase));
        static string Own(string k) => k.IndexOf(" · ", StringComparison.Ordinal) is > 0 and var i ? k[(i + 3)..] : k;   // te fletët e bashkuara: "M17 · pamja"
        return sc.Boxes.Keys.Where(b => { var k = Own(b); return seg == "Pamja" ? At(k, views) && !At(k, cuts) && k is not "plani i tipeve" and not "plani i prerjeve" : At(k, cuts) && (!Col || k.StartsWith("prerja", StringComparison.OrdinalIgnoreCase)); });
    }

    void Segment(string s)
    {
        _away = false; if (s == Bench && !Benched) s = "Fleta";
        string was = Tips; _seg = s;
        Segs();
        Layout();
        if (_status.Text == was) _status.Text = Tips;
        if (s == Bench) { if (_status.Text.StartsWith("3D:")) _status.Text = Tips; Grab(); return; }
        bool d3 = s == "3D";
        _view3d.Visibility = d3 ? Visibility.Visible : Visibility.Collapsed;
        _sheetView.Visibility = d3 ? Visibility.Collapsed : Visibility.Visible;
        if (d3) _status.Text = "3D: e majta rrotullon, rrota zmadhon, e djathta lëviz; klik dyfish = gjithë elementi ose vetëm ky kat.";
        else if (_status.Text.StartsWith("3D:")) _status.Text = Tips;
        if (d3) { if (_model3d is null && _item is not null) Post3D(); return; }
        if (SheetsLate) { PostSheets(); return; }   // pamja zgjidhet kur vjen fleta
        var sc = _sheetView.Scene;
        if (sc is null) return;
        if (s == "Fleta") { _sheetView.Fit(); return; }
        // fleta e ndarë: pamja ose prerjet janë te fleta tjetër e të njëjtit element
        if (!Blocks(s).Any() && _scenes.FindIndex(x => Blocks(s, x).Any()) is >= 0 and var at) { _sheetIdx = at; FillSheetPick(); ShowSheet(false); ShowOptions(); return; }
        var keys = Blocks(s).ToList();
        if (keys.Count == 0) { _sheetView.Fit(); return; }
        var b = Box.Empty;
        foreach (var k in keys) { var x = sc.Boxes[k]; b.Add(new P2(x.MinX, x.MinY)); b.Add(new P2(x.MaxX, x.MaxY)); }
        _sheetView.FitBox(b);
    }

    UIElement Right()
    {
        _editor.ButtonsVisible = false;
        _editor.UpdateAsync = PostUpdate;
        _colPanel.Changed += vals => FromColumnPanel(vals);
        _colPanel.ResetClicked += () =>
        {
            // "Kthe automatikun": vetëm shtrirja mbetet; ruhet me "Ruaj ndryshimet"
            var v = _values.Where(kv => kv.Key == EditSession.Scope).ToDictionary(kv => kv.Key, kv => kv.Value);
            FromColumnPanel(v);
            _status.Text = "U kthye te armimi i programit – shtyp \"Ruaj ndryshimet\" që të hiqen ndryshimet me dorë nga projekti.";
        };
        _wallBox.Children.Add(_editor);
        _wallReset.HorizontalAlignment = HorizontalAlignment.Left;
        _wallReset.Margin = new Thickness(12, 4, 12, 12);
        _wallReset.ToolTip = "Heq ndryshimet me dorë të këtij elementi (ruhet me \"Ruaj ndryshimet\").";
        _wallReset.Click += (_, _) =>
        {
            if (_session is null) return;
            var v = _values.Where(kv => EditSession.Meta(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
            PostUpdate(v).ContinueWith(t => { if (t.Result is { } ev) _editor.ShowView(ev, keepEditors: false); }, TaskScheduler.FromCurrentSynchronizationContext());
        };
        _wallBox.Children.Add(_wallReset);
        // klikimi në një vend bosh të panelit nuk ia merr tastet vizatimit
        var sv = new ScrollViewer { Content = _right, Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        _right.Content = _rightEmpty;
        var both = new Grid(); both.Children.Add(_panelPane = sv); both.Children.Add(FitPane()); both.Children.Add(DetailPane());
        return new Border { Child = both, Background = Ui.B(Ui.Paper), BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1, 0, 0, 0) };
    }

    UIElement Bottom()
    {
        var g = new Grid { Background = Brushes.White, MinHeight = 48 };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_source, 0); g.Children.Add(_source);
        Grid.SetColumn(_status, 1); g.Children.Add(_status);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 10, 6) };
        btns.Children.Add(_save); btns.Children.Add(_export); btns.Children.Add(_design);
        if (Host.ExportSheets is not null) btns.Children.Add(_sheetsOut);   // te programi më vete ky është butoni kryesor, në fund
        _sheetsOut.Padding = new Thickness(16, 6, 16, 6);
        _sheetsOut.ToolTip = "Fletët në DWG, DXF ose PDF, pa AutoCAD: në DWG/DXF elementet në përmasa reale dhe prerjet në shkallë; PDF si letra.";
        _sheetsOut.Click += (_, _) => Guard("EKSPORTO FLETËT", SheetsOut);
        Grid.SetColumn(btns, 3); g.Children.Add(btns);
        _design.Padding = Host.Standalone ? new Thickness(12, 5, 12, 5) : new Thickness(16, 6, 16, 6);
        _design.ContextMenu = new ContextMenu();
        _design.ContextMenu.Items.Add(_layouts);
        _design.ToolTip = "Vizaton në AutoCAD fletët me ndryshimet dhe zgjedhjet e kësaj dritareje. Klik i djathtë: layout për çdo fletë.";
        _save.Click += (_, _) => Save();
        _export.Click += (_, _) => Guard("EKSPORTO", Export);
        _design.Click += (_, _) => Guard("DESIGN", Design);
        return new Border { Child = g, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0) };
    }

    void Guard(string what, Action a)
    {
        try { a(); }
        catch (System.Exception ex)
        {
            VkLog.Write("DRITARJA-" + what, ex);
            _status.Text = "GABIM: " + ex.GetBaseException().Message + $" (detajet te {VkLog.PathText})";
        }
    }

    // ================================================================= puna në sfond

    /// <summary>Nivelet e punëve: një punë e re e të njëjtit nivel (ose më të lartë) e bën të vjetrën të panevojshme.</summary>
    enum Lvl { Hint = 0, Sheets = 1, Update = 2, Open = 3 }

    readonly object _tk = new();
    int _ticket;
    readonly int[] _last = new int[4];
    Task _chain = Task.CompletedTask;
    int _running;

    // gjendja e sfondit: prekët vetëm brenda punëve (që ecin një nga një)
    VkProject? _wBase, _wLive;
    EditSession? _wSession;
    ComponentItem? _wItem;
    string _wKind = Components.Columns;
    /// <summary>Numrat e fletëve si te eksporti (muret, kafazi, bazamenti, shkallët); llogariten në sfond pas hapjes.</summary>
    Dictionary<string, string>? _wCodes;
    Model3DGroup? _model3d;

    sealed class Snap
    {
        public List<ComponentItem>? Items;
        public List<ElementCheck>? Checks;
        public ComponentItem? Item;
        public bool HasSession;
        public EditSession? Session;
        public EditView? View;
        public Dictionary<string, string> Values = new();
        public Dictionary<string, string> Auto = new();
        public List<Sheet>? Sheets;
        public List<SheetScene>? Scenes;
        /// <summary>Prova "nga fletë tjetër": si del fleta me elementin e sjellë.</summary>
        public SheetPlace.Trial? Trial;
        public SheetScene? TrialScene;
        public Dictionary<int, string>? ViewFmt;
        public Model3DGroup? Model;
        public Rect3D Bounds, Focus;
        public bool Has3D;
        /// <summary>Elementi u zgjodh duke klikuar në fletën e hapur: pamja (fleta, zmadhimi) mbetet ku është.</summary>
        public bool KeepView;
        public bool Codes;
        /// <summary>"Optimizo fletët" ndryshoi: numrat e fletëve vijnë prapë.</summary>
        public bool Refit;
        /// <summary>Skeda "Armimi": tavolina e re, segmenti i klikuar dhe nëse armimi i saj nuk është ruajtur ende.</summary>
        public BeamBench? Bench;
        public int? BenchSpan;
        public bool BenchUnsaved;
        /// <summary>Armimi i paruajtur i trarëve, edhe i atyre ku u kopjua ("Kopjo te…").</summary>
        public List<HandBeam>? BenchAll;
        /// <summary>Muret, kafazi, bazamenti: tavolina e murit.</summary>
        public WallBench? Wall;
        /// <summary>Soletat dhe radieri: tavolina e katit.</summary>
        public SlabBench? Slab;
        /// <summary>Shkallët: tavolina me fushat dhe cilit ndryshim i përgjigjet.</summary>
        public FieldBench? Field;
        public int? FieldJob;
        /// <summary>Kolonat: tavolina e katit të hapur dhe nëse kolona ka ndryshime të paruajtura (edhe te katet e tjera).</summary>
        public ColumnBench? Col;
        public bool Unsaved;
        /// <summary>Fleta nuk u ndërtua: ndërtohet kur hapet.</summary>
        public bool Late;
        /// <summary>Armimi (versioni i tavolinës) me të cilin u ndërtua fleta.</summary>
        public int? For;
        public string? Message;
        public bool Fresh, Saved;
        /// <summary>Vlerat e panelit u rikthyen nga ruajtja automatike dhe nuk janë ruajtur ende.</summary>
        public bool Restored;
        /// <summary>Pse projekti nuk u ruajt te skedari .vaeku.</summary>
        public string? DocError;
        public Action? Then;
    }

    bool Stale(int t, Lvl level)
    {
        lock (_tk) { for (int l = (int)level; l < _last.Length; l++) if (_last[l] > t) return true; return false; }
    }

    /// <summary>
    /// Nis një punë në sfond (pas të tjerave, një nga një). Kalohet dhe nuk shfaqet kur ndërkohë ka ardhur një punë më e re
    /// e të njëjtit nivel ose më të lartë; <paramref name="mustRun"/> (ruajtja) bëhet gjithmonë.
    /// </summary>
    Task<bool> Post(Lvl level, string busy, Func<Snap?> work, bool mustRun = false)
    {
        int t;
        lock (_tk) { t = ++_ticket; if (!mustRun) _last[(int)level] = t; }
        var tcs = new TaskCompletionSource<bool>();
        _running++;
        if (busy.Length > 0) _busy.Text = busy;
        double zoom = _sheetView.Zoom;
        _chain = _chain.ContinueWith(_ =>
        {
            Snap? res = null; System.Exception? err = null;
            if (mustRun || !Stale(t, level))
            {
                try
                {
                    res = work();
                    res?.TrialScene?.Warm(SheetScene.MinW(zoom)); if (res?.Scenes is { } sc) foreach (var s in sc) s.Warm(SheetScene.MinW(zoom));
                }
                catch (System.Exception ex) { err = ex; }
            }
            Dispatcher.BeginInvoke(() =>
            {
                if (--_running <= 0) { _running = 0; _busy.Text = ""; }
                if (err is not null)
                {
                    VkLog.Write("DRITARJA-SFONDI", err);
                    _status.Text = "GABIM: " + err.GetBaseException().Message + $" (detajet te {VkLog.PathText})";
                    Hold(false); if (_await) { _await = false; Chips(); FillList(); ShowPanel(true); ShowSheet(keepView: false); }
                    tcs.TrySetResult(false);
                    return;
                }
                if (res is null || !mustRun && Stale(t, level)) { if (level == Lvl.Open && !Stale(t, level)) Hold(false); tcs.TrySetResult(false); return; }
                Guard("SHFAQ", () => Apply(res));
                tcs.TrySetResult(true);
                if (res.Then is { } then) Guard("PASTAJ", then);
            });
        }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        return tcs.Task;
    }

    static SheetOptions CloneOpt() => Session.CopySheetOpt();

    /// <summary>Kopja e projektit për sfondin (nën kyçin e sesionit: Claude dhe komandat e ndryshojnë projektin në AutoCAD).</summary>
    void WBase(bool detail, Snap snap)
    {
        List<ElementCheck> checks;
        lock (Session.Gate)
        {
            var live = Session.Project ?? throw new InvalidOperationException($"Asnjë projekt i ngarkuar ({Host.LoadHint}).");
            live.Manual = Session.Manual;
            checks = Session.Checks;
            if (detail || checks.Count == 0)
            {
                var log = new List<string>();
                Pipeline.Detail(live, Session.Rules, log, Session.Manual);
                checks = Pipeline.Check(live, Session.Rules, log);
                Session.Checks = checks;   // nën kyç: puna e radhës e sheh menjëherë
                snap.Checks = checks;
            }
            _wBase = RebarEditor.Clone(live, chosen: true);
            _wLive = live;
            _wCodes = null;
        }
        snap.Items = Components.List(_wBase, Session.Rules, _wKind, checks);
    }

    /// <summary>Hap panelin e elementit dhe ndërton fletët e tij.</summary>
    void WOpen(Snap snap, ComponentItem? it, string? reference, SheetOptions opt, string? beam = null, PanelDraft? draft = null, ColumnCarry? carry = null, Dictionary<string, string>? values = null)
    {
        _wItem = it;
        // rreshti i listës është tipi (T1 ×4, TR1 ×3 …): ndryshimi vlen për gjithë tipin; kolonat kanë zgjedhjen e tyre te paneli
        _wSession = it is null || it.Ref.Length == 0 || _wBase is null ? null : RebarEditor.Open(_wBase, Session.Rules, reference ?? it.Ref, type: _wKind != Components.Columns, carry: draft?.Columns ?? carry, bench: true);
        if (values is not null) _wSession?.Update(values);
        snap.Item = it;
        snap.Fresh = true;
        if (draft is not null && _wSession is not null)
        {
            _wSession.Update(draft.Values); snap.Restored = true;
            if (draft.Beams is { Count: > 0 } own) { _wSession.SetHand(own); snap.BenchUnsaved = true; }
            if (draft.Walls is { Count: > 0 } mine) { _wSession.SetWalls(mine); snap.BenchUnsaved = true; }
            if (draft.Slabs is { Count: > 0 } floor) { _wSession.SetSlabs(floor); snap.BenchUnsaved = true; }
        }
        WSnapSession(snap);
        WBench(snap, beam);
        WSheets(snap, opt);
    }

    void WSnapSession(Snap snap)
    {
        snap.HasSession = true;
        snap.Session = _wSession;
        snap.View = _wSession?.View;
        snap.Values = _wSession is null ? new() : new Dictionary<string, string>(_wSession.Values);
        snap.Auto = _wSession is null ? new() : new Dictionary<string, string>(_wSession.Auto);
    }

    void WSheets(Snap snap, SheetOptions opt)
    {
        if (_inBench && HasBench(_wKind) && (!SlabKind(_wKind) && !FieldTab(_wKind) || _wItem is { } at && (SlabRef(at) || FieldRef(at)))) { snap.Late = true; return; }
        if (_wItem is null || _wBase is null) { snap.Sheets = new(); snap.Scenes = new(); return; }
        var p = _wSession?.Current ?? _wBase;
        var log = new List<string>();
        var sheets = Components.Sheets(p, Session.Rules, _wKind, _wItem.ElementId, opt, log, _wCodes);
        snap.Sheets = sheets;
        snap.Scenes = sheets.Select(s => new SheetScene(s, p.Info)).ToList();
        if (sheets.Count == 0) snap.Message = string.Join(" ", log.DefaultIfEmpty("Elementi nuk ka fletë."));
    }

    // ---------------- punët

    void Reload(bool detail)
    {
        if (Session.Project is null) { _status.Text = $"Asnjë projekt i ngarkuar ({Host.LoadHint})."; return; }
        _fit.Reset(); string kind = _kind;
        string? mark = _pendingMark, id = _pendingId; _pendingMark = _pendingId = null;
        // modeli ndryshoi nga jashtë (plani, rregullat): ndryshimet e paruajtura të panelit i jepen të njëjtit element te modeli i ri
        var draft = _pendingDraft ?? (mark is null && id is null ? Draft() : null); _pendingDraft = null;
        string? keepId = _item?.RowKey, keepRef = _session?.Ref, keepBeam = BenchOn;
        var opt = CloneOpt();
        Hold(true);
        _model3d = null;
        Post(Lvl.Open, detail ? "duke armuar…" : "duke ngarkuar…", () =>
        {
            var snap = new Snap();
            _wKind = kind;
            WBase(detail, snap);
            var items = snap.Items!;
            ComponentItem? it = null;
            if (id is not null) it = items.FirstOrDefault(i => i.ElementId == id) ?? items.FirstOrDefault(i => i.Ids.Contains(id));
            // kolona e klikuar në plan: paneli hapet te ajo dhe te kati i saj, jo te përfaqësuesja e tipit
            string? at = it is not null && _wKind == Components.Columns ? $"{ColumnDetailer.Kind}:{id}" : null;
            if (it is null && mark is not null)
                it = items.FirstOrDefault(i => i.Mark.Equals(mark, StringComparison.OrdinalIgnoreCase))
                  ?? items.FirstOrDefault(i => i.Group.Equals(mark, StringComparison.OrdinalIgnoreCase))
                  ?? items.FirstOrDefault(i => i.Axes.Any(a => a.Equals(mark, StringComparison.OrdinalIgnoreCase)));
            it ??= keepId is null ? null : items.FirstOrDefault(i => i.RowKey == keepId);
            it ??= items.FirstOrDefault();
            if (draft is not null && RebarEditor.Parse(draft.Ref) is { } q)
                if ((items.FirstOrDefault(i => i.Ref == draft.Ref) ?? items.FirstOrDefault(i => i.Ids.Contains(q.Id))) is { } was) { it = was; at = draft.Ref; }
                else { snap.Message = $"Ndryshimi i paruajtur i {draft.Title} nuk u rikthye: elementi nuk është më te modeli."; draft = null; }
            bool same = it is not null && it.RowKey == keepId && keepRef is not null;
            // trau i klikuar në plan hapet te segmenti i tij
            string? beam = id is not null && it?.Ids.Contains(id) == true ? id : draft?.Beams is { Count: > 0 } own ? own[0].Key : same ? keepBeam : null;
            WOpen(snap, it, at ?? (same ? keepRef : null), opt, beam, draft);
            if (id is not null && beam == id) snap.BenchSpan = snap.Bench?.Span ?? snap.Wall?.I;
            return snap;
        });
    }

    void SwitchKind(string kind, SheetCard? open = null, string? mark = null)
    {
        Ask(() =>
        {
            _kind = kind;
            _item = null; _session = null; _view = null; _filter = "all"; _floor = ""; if (_search.Text.Length > 0) _search.Text = "";      // kërkimi i skedës tjetër e linte listën bosh
            EndTry(show: false); _cards.Show(new(), ""); _cardsOld = true; _cardJob++;
            _sheets.Clear(); _scenes.Clear(); _sheetIdx = -1; _libOld = true;
            _sheetView.Show(null, false);
            ShowBench(null); ShowColumn(null); ShowWall(null); ShowSlab(null); ShowField(null); _away = false;
            Tabs(); FirstSegment(); _fit.Reset(); if (open is not null) { _pendingMark = mark; Want(open); _seg = "Fleta"; Segs(); Layout(); }      // nga lista "Fletët": skeda tjetër hapet te po ajo fletë
            Loading(); Reload(detail: false);
        }, null);
    }

    /// <summary>Lista e re ende s'ka ardhur: nuk mbeten as elementet e skedës së mëparshme, as paneli i tyre.</summary>
    bool _await;
    void Loading()
    {
        _await = true; _items = new();
        Chips(); FillList(); ShowPanel(true); ShowOptions(); ShowSheet(keepView: false); Footer();
    }

    void Select(ComponentItem it, string? reference = null, bool keepView = false)
    {
        _item = it;
        _dirty = false;
        _model3d = null;
        FillList();
        var opt = CloneOpt();
        Hold(true);
        Post(Lvl.Open, $"duke hapur {it.Mark}…", () => { var snap = new Snap { KeepView = keepView }; WOpen(snap, it, reference, opt); return snap; });
    }

    /// <summary>Paneli kalon te një kat tjetër (skedat e kateve, klikimi në fletë) pa ndryshuar elementin e listës.</summary>
    void OpenRef(string reference)
    {
        if (_item is null) return;
        var it = _item;
        var opt = CloneOpt();
        Hold(true);
        _model3d = null;
        // fleta është e njëjta: zmadhimi dhe vendi i pamjes mbeten siç i la përdoruesi
        Post(Lvl.Open, "duke hapur panelin…", () => { var snap = new Snap { KeepView = true }; WOpen(snap, it, reference, opt); return snap; });
    }

    /// <summary>Kolona e tipit në një aks tjetër (çipat e akseve te lista), në të njëjtin kat.</summary>
    void OpenAxis(string axis)
    {
        if (_item is null) return;
        string level = _view?.Column?.Storey ?? "";
        Ask(() =>
        {
            var it = _item;
            var opt = CloneOpt();
            Hold(true);
            _model3d = null;
            Post(Lvl.Open, $"duke hapur {axis}…", () =>
            {
                if (_wBase is null) return null;
                var r = Session.Rules.For(_wBase.Info);
                var st = Vk.Core.Analysis.Columns.Stacks(_wBase, r).FirstOrDefault(s => s.Where == axis);
                var t = st?.Storeys.FirstOrDefault(x => x.BaseName == level) ?? st?.Storeys.FirstOrDefault();
                var snap = new Snap();
                WOpen(snap, it, t is null ? null : $"{ColumnDetailer.Kind}:{t.Col.Id}", opt);
                return snap;
            });
        }, null);
    }

    TaskCompletionSource<EditView?>? _pendingView;

    /// <summary>Ndryshim në panel: armimi dhe fleta live rillogariten në sfond (shfaqet vetëm e fundit).</summary>
    Task<EditView?> PostUpdate(Dictionary<string, string> vals)
    {
        if (_session is null) return Task.FromResult<EditView?>(null);
        string rf = _session.Ref;
        var opt = CloneOpt();
        _dirty = true;
        _model3d = null;
        var hand = Pending(); string? beam = BenchOn; bool own = BenchDirty; int job = _fieldJob;
        _pendingView?.TrySetResult(null);
        var tcs = _pendingView = new TaskCompletionSource<EditView?>();
        Post(Lvl.Update, "duke llogaritur…", () =>
        {
            if (_wSession is null || _wSession.Ref != rf) return null;
            var snap = new Snap { BenchUnsaved = own, FieldJob = job };
            WHand(hand);
            _wSession.Update(vals);
            WSnapSession(snap);
            WBench(snap, beam);
            WSheets(snap, opt);
            return snap;
        }).ContinueWith(t => { if (!t.Result) tcs.TrySetResult(null); }, TaskScheduler.FromCurrentSynchronizationContext());
        return tcs.Task;
    }

    void PostSheets()
    {
        if (_item is null) return;
        var opt = CloneOpt(); var hand = Pending();
        int ver = BenchVersion;
        Post(Lvl.Sheets, "duke ndërtuar fletën…", () => { var snap = new Snap { For = ver }; WHand(hand); WSheets(snap, opt); return snap; });
    }
    void Post3D() { var hand = Pending(); Post(Lvl.Hint, "3D…", () => { WHand(hand); return Job3D(); }); }

    Snap? Job3D()
    {
        if (_wItem is null || _wBase is null) return null;
        var p = _wSession?.Current ?? _wBase;
        var (bars, conc) = Components.Model3D(p, Session.Rules, _wItem, _wSession?.Id ?? _wItem.ElementId);
        var (m, b, f) = Rebar3DView.Build(bars, conc, zoom: _wKind is Components.Columns or Components.Walls or Components.Cores or Components.BasementWalls);
        return new Snap { Model = m, Bounds = b, Focus = f, Has3D = true };
    }

    /// <summary>Numrat e vërtetë të fletëve (K-M-04 dhe jo K-M-01) kur fleta e elementit ndërtohet më vete; fleta rivizatohet vetëm kur ndryshojnë.</summary>
    Snap? JobCodes(SheetOptions opt)
    {
        if (_wBase is null || _wCodes is not null) return null;
        _wCodes = Components.Codes(_wBase, Session.Rules, _wKind, opt) ?? new();
        return new Snap { Codes = true };
    }

    /// <summary>Përshkrimet e shkallëve të pamjes (1:75 → A3 vertikal …): fletët ndërtohen në sfond me secilën shkallë.</summary>
    Snap? JobHints(SheetOptions opt)
    {
        if (_wItem is null || _wBase is null || _wKind != Components.Columns) return null;
        var p = _wSession?.Current ?? _wBase;
        var res = new Dictionary<int, string>();
        string key = _wItem.SheetKey;
        foreach (var sc in SheetOptions.ViewScales)
        {
            var o = JsonSerializer.Deserialize<SheetOptions>(JsonSerializer.Serialize(opt, VkJson.Options), VkJson.Options)!;
            o.ViewPerMark[key] = sc;
            o.PerMark.Remove(key);
            var sh = Components.Sheets(p, Session.Rules, _wKind, _wItem.ElementId, o, new List<string>()).FirstOrDefault();
            if (sh is not null) res[sc] = FmtText(sh.Format);
        }
        return new Snap { ViewFmt = res };
    }

    // ================================================================= shfaqja e rezultatit

    SheetScene? Scene => _sheetIdx >= 0 && _sheetIdx < _scenes.Count ? _scenes[_sheetIdx] : null;
    Sheet? Picked => _sheetIdx >= 0 && _sheetIdx < _sheets.Count ? _sheets[_sheetIdx] : null;

    void Apply(Snap s)
    {
        // klikimi mbi një prerje ndërron panelin; tastiera mbetet te fleta (shigjetat, Delete, Ctrl+Z)
        bool onSheet = _sheetView.IsKeyboardFocused;
        ApplyCore(s);
        if (onSheet && !_sheetView.IsKeyboardFocused) _sheetView.Focus();
    }

    void ApplyCore(Snap s)
    {
        if (s.Trial is { } t) { ShowTry(t, s.TrialScene); return; }
        if (s.Has3D) { _model3d = s.Model; _view3d.Show(s.Model, s.Bounds, s.Focus); return; }
        if (s.ViewFmt is not null) { _viewFmt = s.ViewFmt; ShowOptions(); return; }
        if (s.Codes) { PostSheets(); return; }
        if (s.Message is { } msg && s.Sheets is null) _status.Text = msg;
        if (s.Items is not null)
        {
            _items = s.Items; _await = false;
            _item = s.Item ?? (_item is null ? _items.FirstOrDefault() : _items.FirstOrDefault(i => i.RowKey == _item.RowKey) ?? _items.FirstOrDefault());
            Chips();
        }
        else if (s.Item is not null) _item = s.Item;
        if (s.HasSession)
        {
            _session = s.Session;
            _view = s.View;
            _values = s.Values;
            _autoOf = s.Auto;
            if (s.Fresh || s.Saved) _dirty = s.Restored || s.Unsaved;
            TakeBench(s);
            ShowPanel(s.Fresh || s.Saved);
            Hold(false);
        }
        if (s.Late) LateSheets(s);
        if (s.Sheets is not null)
        {
            EndTry(show: false); string? keepKey = Picked?.Key;
            bool keep = keepKey is not null && s.Sheets.Any(x => x.Key == keepKey);
            _sheets = s.Sheets; _sheetsFor = s.For ?? BenchVersion; bool first = _noSheets; _noSheets = false;
            _scenes = s.Scenes ?? new();
            int idx = keep ? _sheets.FindIndex(x => x.Key == keepKey) : -1;
            if (idx < 0 && _item is not null) idx = _sheets.FindIndex(x => x.Key.Equals(_item.SheetKey, StringComparison.OrdinalIgnoreCase));
            if (Wanted() is >= 0 and var w) { idx = w; keep |= !s.Fresh; }
            _sheetIdx = _sheets.Count == 0 ? -1 : Math.Max(0, idx);
            if (_cutOf is { } was)
            {
                _cutOf = null;
                int at = _sheets.FindIndex(x => x.Rows.Any(q => q.Mark.Equals(was.Mark, StringComparison.OrdinalIgnoreCase)));
                if (at >= 0)
                {
                    if (idx < 0) { _sheetIdx = at; keep = true; }
                    if (Session.SheetOpt.Carry(was.Key, _sheets[_sheetIdx], was.Mark)) { Session.SaveSheetOpt(); PostSheets(); }
                }
            }
            FillSheetPick();
            ShowSheet(keepView: keep && (!s.Fresh || s.Saved || s.KeepView));
            if (s.Message is { } m) _warn.Text = m;
            if (s.Fresh) _viewFmt = new();
            ShowOptions();
            if (_seg == "3D") Post3D();
            else if ((s.Fresh || s.Saved || s.Refit || Col && _viewFmt.Count == 0 || OnWalls && first) && _item is not null)
            {
                var o = CloneOpt();
                if (Col) Post(Lvl.Hint, "", () => JobHints(o));
                else if (OnWalls || _kind == Components.Stairs) Post(Lvl.Hint, "", () => JobCodes(o));
            }
        }
        // te Armimi dhe 3D fleta vjen më vonë: kutitë e fletës dhe të shkallëve mbushen sapo dihet elementi
        if (s.Sheets is null && (s.Items is not null || s.Fresh)) ShowOptions();
        if (s.Items is not null || s.Fresh || s.Saved) FillList();
        Footer();
        if (s.Items is not null || s.Saved) OldCards();
        if (s.Saved) { _fit.Reset(); Host.Saved?.Invoke(); _libOld = true; DetailsWindow.Outdate(); }
        if (s.Saved)
            _status.Text = s.Message ?? (s.DocError is { } de ? $"U ruajt në projekt, por jo te skedari: {de}" : $"U ruajt {Session.SavedTo("vk_manual.json")}.{Next}");
        if (s.Restored) _status.Text = $"U rikthyen ndryshimet e paruajtura të {_view?.Title ?? _item?.Mark}: shikoji dhe shtyp \"Ruaj ndryshimet\".";
        if (_pendingView is { } pv && s.HasSession) { _pendingView = null; pv.TrySetResult(_view); }
    }

    static string Next => Host.Standalone ? "" : " Në AutoCAD shkon me Design.";

    /// <summary>"Zgjidh një element…", ose që projekti nuk ka fare elemente të këtij lloji.</summary>
    string EmptyText => _await ? "Duke ngarkuar…" : _items.Count > 0 ? "Zgjidh një element majtas." : $"Ky projekt nuk ka {K.Many}.";

    void ShowPanel(bool fresh)
    {
        if (_session is null || _view is null)
        {
            _rightEmpty.Text = _item is null ? EmptyText : $"{_item.Mark}: ky element nuk ka panel armimi.";
            _right.Content = _rightEmpty;
            return;
        }
        if (_view.Column is not null)
        {
            _right.Content = _colPanel;
            _colPanel.Show(_view, _values, _autoOf, fresh);
        }
        else if (_fieldBench is not null) _right.Content = _fieldPanel;
        else if (_slabBench is not null) _right.Content = _slabPanel;
        else if (_bench is not null || _wallBench is not null)
        {
            _right.Content = _wallBench is null ? _benchPanel : _wallPanel;
            if (fresh) (_wallBench is null ? _beamFields : _wallFields).Attach(_session, _view);
        }
        else
        {
            _right.Content = _wallBox;
            // ndryshimet e panelit i tregon vetë paneli kur kthehet llogaritja; këtu vetëm hapja / ruajtja
            if (fresh) _editor.Attach(_session, _view);
        }
    }

    void FillSheetPick()
    {
        _loading = true;
        try
        {
            _sheetPick.Items.Clear();
            foreach (var s in _sheets) _sheetPick.Items.Add($"{s.Code} · {s.Title}");
            _sheetPick.SelectedIndex = _sheetIdx;
            _sheetPick.Visibility = _sheets.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally { _loading = false; }
    }

    void ShowSheet(bool keepView)
    {
        _sheetView.Placeholder = EmptyText;
        _sheetView.Show(Scene, keepView);
        var s = Picked;
        int total = _items.Count(i => i.Status != Status.NoRebar);
        string who = _item is null ? "" : _item.Group.Length > 0 && _kind is Components.Walls or Components.Cores ? _item.Group : _item.Owner;
        _sheetText.Text = s is null ? "—" : Col ? $"{s.Code} · {total} fletë K-K" : _sheets.Count > 1 ? $"{s.Code} · {_sheets.Count} fletë për {who}" : $"{s.Code} · {who}";
        Segs();
        _warn.Text = s is null ? "" : string.Join("\n", s.Warnings.Select(w => "! " + w));
        _resetMoves.Visibility = s is not null && Session.SheetOpt.HasEdits(s) ? Visibility.Visible : Visibility.Collapsed;
        CutBarState(); GuestLook(); DetailShown(); if (_cards.Visibility == Visibility.Visible) MarkCards();
        if (!keepView && _seg is "Pamja" or "Prerjet") Segment(_seg);
    }

    // ================================================================= lista

    void Chips()
    {
        _chips.Children.Clear();
        int bad = _items.Count(i => i.Status == Status.Fail), man = _items.Count(i => i.Manual);
        Button Chip(string text, bool on)
        {
            return new Button
            {
                Content = text, Padding = new Thickness(9, 2, 9, 2), Margin = new Thickness(2), Cursor = Cursors.Hand, FontSize = 11,
                Background = on ? Ui.B(Ui.Red) : Brushes.White, Foreground = on ? Brushes.White : Ui.B(Ui.Ink), BorderBrush = Ui.B(on ? Ui.Red : Ui.Line),
            };
        }
        void C(string key, string text)
        {
            var b = Chip(text, _filter == key);
            b.Click += (_, _) => { _filter = key; Chips(); FillList(); };
            _chips.Children.Add(b);
        }
        C("all", "Të gjitha");
        C("fail", $"Nuk kalojnë ({bad})");
        C("manual", $"Me dorë ({man})");
        var fb = Chip(_floor.Length > 0 ? _floor + " ▾" : "Kati ▾", _floor.Length > 0);
        var cm = new ContextMenu();
        var allF = new MenuItem { Header = "Të gjitha katet", IsChecked = _floor.Length == 0 };
        allF.Click += (_, _) => { _floor = ""; Chips(); FillList(); };
        cm.Items.Add(allF);
        foreach (var f in _items.SelectMany(i => i.Floors).Distinct())
        {
            var mi = new MenuItem { Header = f, IsChecked = f == _floor };
            string ff = f;
            mi.Click += (_, _) => { _floor = ff; Chips(); FillList(); };
            cm.Items.Add(mi);
        }
        fb.ContextMenu = cm;
        fb.Click += (_, _) => { cm.PlacementTarget = fb; cm.Placement = PlacementMode.Bottom; cm.IsOpen = true; };
        _chips.Children.Add(fb);
    }

    void FillList()
    {
        _loading = true;
        try
        {
            string q = _search.Text.Trim().Replace("x", "×").Replace("X", "×");
            int nc = _items.Sum(i => i.Copies);
            _leftHead.Text = K.Title.ToUpperInvariant() + " · " + (_kind == Components.Foundations ? $"{_items.Count} {(_items.Count == 1 ? "element" : "elemente")}" : _kind == Components.Slabs || nc == _items.Count ? $"{_items.Count} {(_items.Count == 1 ? K.One : K.Many)}" : $"{_items.Count} tipe, {nc} {K.Many}");
            _list.Items.Clear(); if (_await) { _leftHead.Text = K.Title.ToUpperInvariant(); _list.Items.Add(new ListBoxItem { Content = Ui.T("Duke ngarkuar…", 12, false, Ui.Sub, new Thickness(12, 8, 0, 4)), IsEnabled = false, Focusable = false }); return; }
            string? lastGroup = null;
            foreach (var it in _items)
            {
                if (_filter == "fail" && it.Status != Status.Fail) continue;
                if (_filter == "manual" && !it.Manual) continue;
                if (_floor.Length > 0 && !it.Floors.Contains(_floor)) continue;
                if (q.Length > 0 && !(it.Mark + " " + it.Group + " " + it.Section + " " + it.Bars + " " + string.Join(" ", it.Axes) + " " + it.Sub)
                        .Replace("x", "×").Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
                if (it.Group.Length > 0 && it.Group != lastGroup)
                    _list.Items.Add(new ListBoxItem { Content = Ui.T(it.Group, 11, true, Ui.Sub, new Thickness(10, 8, 0, 2)), IsEnabled = false, Focusable = false });
                // muri pa grup pas një grupi: titulli i mësipërm nuk vlen për të
                else if (it.Group.Length == 0 && !string.IsNullOrEmpty(lastGroup) && _kind == Components.Walls)
                    _list.Items.Add(new ListBoxItem { Content = Ui.T("Më vete", 11, true, Ui.Sub, new Thickness(10, 8, 0, 2)), IsEnabled = false, Focusable = false });
                lastGroup = _kind == Components.Walls || it.Group.Length > 0 ? it.Group : lastGroup;
                bool sel = _item is not null && it.RowKey == _item.RowKey;
                var li = new ListBoxItem { Tag = it, Content = Row(it, sel), Padding = new Thickness(0), BorderThickness = new Thickness(0) };
                _list.Items.Add(li);
                if (sel) li.IsSelected = true;
            }
        }
        finally { _loading = false; }
        Footer();
    }

    UIElement Row(ComponentItem it, bool sel)
    {
        var g = new Grid { Margin = new Thickness(10, 6, 10, 6) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var dot = Ui.Dot(Ui.Of(it.Status, it.Manual));
        dot.VerticalAlignment = VerticalAlignment.Top; dot.Margin = new Thickness(0, 5, 0, 0);
        var txt = new StackPanel();
        var l1 = new TextBlock { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Ui.B(Ui.Ink) };   // rreshti i zgjedhur ka sfond të çelët
        l1.Inlines.Add(new System.Windows.Documents.Run(it.Mark) { FontWeight = FontWeights.SemiBold });
        if (it.Section.Length > 0) l1.Inlines.Add(new System.Windows.Documents.Run("  " + it.Section));
        txt.Children.Add(l1);
        string l2 = string.Join(" · ", new[] { it.Bars, it.Levels }.Where(x => x.Length > 0));
        txt.Children.Add(new TextBlock { Text = l2.Length > 0 ? l2 : it.Sub, FontSize = 11, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap });
        if (it.Status == Status.NoRebar)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            p.Children.Add(Ui.T("pa armim ende – shtyp ", 11, false, Ui.Grey));
            var armo = new Button { Content = "Armo", FontSize = 11, Padding = new Thickness(6, 0, 6, 0), Background = Brushes.White, BorderBrush = Ui.B(Ui.Red), Foreground = Ui.B(Ui.Red), Cursor = Cursors.Hand };
            armo.Click += (_, e) => { e.Handled = true; Reload(detail: true); };
            p.Children.Add(armo);
            txt.Children.Add(p);
        }
        else if (it.Status == Status.Fail && it.Reason.Length > 0)
            txt.Children.Add(new TextBlock { Text = "× " + it.Reason, FontSize = 11, Foreground = Ui.B(Ui.Red), TextWrapping = TextWrapping.Wrap });
        if (it.Manual) txt.Children.Add(Ui.T("· ndryshuar me dorë", 11, false, Ui.Orange));
        if (sel && Benched) txt.Children.Add(SegmentRows(it));
        if (sel && it.Axes.Count > 1 && Col)
        {
            var wp = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            string cur = _view?.Column?.Axis ?? it.Axes[0];
            foreach (var a in it.Axes)
            {
                bool on = a == cur;
                var b = new Button
                {
                    Content = a, FontSize = 11, Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(0, 0, 4, 3), Cursor = Cursors.Hand,
                    Background = Brushes.White, BorderBrush = Ui.B(on ? Ui.Red : Ui.Line), BorderThickness = new Thickness(on ? 1.5 : 1),
                    Foreground = Ui.B(on ? Ui.Red : Ui.Ink), ToolTip = on ? "kolona në panel" : $"hap kolonën te {a}",
                };
                string ax = a;
                if (!on) b.Click += (_, e) => { e.Handled = true; OpenAxis(ax); };
                wp.Children.Add(b);
            }
            txt.Children.Add(wp);
        }
        var cnt = Ui.T(it.Copies > 1 ? $"×{it.Copies}" : "", 12, false, Ui.Sub, new Thickness(6, 0, 0, 0));
        cnt.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(dot, 0); Grid.SetColumn(txt, 1); Grid.SetColumn(cnt, 2);
        g.Children.Add(dot); g.Children.Add(txt); g.Children.Add(cnt);
        return new Border
        {
            Child = g, Background = sel ? Ui.B(Ui.RedSoft) : Brushes.Transparent,
            BorderBrush = Ui.B(sel ? Ui.Red : Color.FromRgb(240, 240, 240)), BorderThickness = sel ? new Thickness(3, 0, 0, 1) : new Thickness(0, 0, 0, 1),
        };
    }

    void Footer()
    {
        bool col = Col;
        int W(Status s) => _items.Where(i => i.Status == s).Sum(i => col ? i.Copies : 1);
        _footCounts.Children.Clear();
        void F(Color c, string t)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 12, 0) };
            p.Children.Add(Ui.Dot(c, 8));
            p.Children.Add(Ui.T(t, 11, false, Ui.Sub, new Thickness(4, 0, 0, 0)));
            _footCounts.Children.Add(p);
        }
        F(Ui.Green, $"{W(Status.Ok)} kalojnë");
        F(Ui.Red, $"{W(Status.Fail)} nuk kalon");
        F(Ui.Grey, $"{W(Status.NoRebar)} pa armim");
        int nsh = _items.Count(i => i.Status != Status.NoRebar);
        string fmt = Picked is { } s ? FmtText(s.Format) : "";
        _footSheets.Text = col ? (nsh > 0 && Picked is { } ps ? $"Fleta {ps.Code}" + (ps.Owners.Count > 1 ? $": {string.Join(", ", ps.Owners)}" : "") + (fmt.Length > 0 ? $" ({fmt})" : "") : nsh > 0 ? $"Fletët {K.Codes}" : "Fletët: —")
                               : $"Fletët {(_item is null ? K.Codes : _item.SheetType)}" + (fmt.Length > 0 ? $" ({fmt})" : "");
        // shiriti poshtë: burimi dhe Design
        string src = Session.MidasRaw is { } m ? "MIDAS (" + Safe(() => MidasSource.Stamp(m)) + ")" : "";
        string rv = NewProject.Is(Session.Source) ? "i vizatuar te programi" : Session.RevitJson is { } rj ? $"Revit ({Path.GetFileName(rj)})" : "";
        var info = Session.Project?.Info;
        string mat = info is null ? "" : $"{ConcreteClass.All(Session.Project!)}, {info.Steel}, {(Session.Rules.Class == Ductility.DCH ? "DCH" : "DCM")}";
        _source.Text = "Burimi: " + string.Join(" · ", new[] { src.Replace(" ()", ""), rv, mat }.Where(x => x.Length > 0).DefaultIfEmpty("demo"));
        _source.ToolTip = _source.Text;
        _design.IsEnabled = _sheetsOut.IsEnabled = _export.IsEnabled = nsh > 0;
        _design.Content = Host.Standalone ? "Design → AutoCAD" : col ? $"Design → AutoCAD ({_items.Sum(i => i.Copies)} kolona, {nsh} tipe)" : $"Design → AutoCAD ({_items.Count} {(_kind == Components.Foundations ? "elemente" : K.Many)})";
        _save.IsEnabled = _session is not null;
    }

    static string Safe(Func<string> f) { try { return f(); } catch { return ""; } }

    static string FmtText(SheetFormat f)
    {
        string n = f.Name;
        if (n.Contains("vertikal") || n.Contains("horizontal")) return n;
        return f.Vertical ? n + " vertikal" : n + " horizontal";
    }

    // ================================================================= FLETA DHE SHKALLA

    /// <summary>Çelësi i zgjedhjes: elementi, grupi (kafazi) ose gjithë lloji ("K-K", "K-M").</summary>
    string OptKey => _applies.SelectedItem is ComboBoxItem { Tag: string k } ? k : _item?.SheetKey ?? "";

    void FillApplies()
    {
        if (_item is null) return;
        var keys = new List<(string Key, string Label)>();
        if (Picked?.OptKey is { } own) keys.Add((own, "prerjet në lartësi (këto fletë)"));   // fletë me zgjedhjet e veta
        else
        {
            bool shared = _items.Any(i => i != _item && i.SheetKey == _item.SheetKey);   // kati i soletave, fleta tip e bazamentit
            keys.Add((_item.SheetKey, shared ? (_item.Owner == Components.Basement ? "fleta tip e bazamentit" : _item.Owner) : _item.Copies > 1 ? $"{_item.Mark} ({_item.Copies} {K.Many})" : _item.Mark));
            if (_kind is Components.Walls or Components.Cores && _item.Group.Length > 0) keys.Add((_item.Group, _item.Group));
            keys.Add((_item.SheetType, _item.SheetType == "K-ST" ? "të gjitha travetat (K-ST)" : K.AllText));
        }
        string? cur = (_applies.SelectedItem as ComboBoxItem)?.Tag as string;
        var o = Session.SheetOpt;
        // te fletët e prerjeve të kafazit vlen grupi
        string def = Picked is { } s && !s.Key.Equals(_item.SheetKey, StringComparison.OrdinalIgnoreCase) && keys.Any(k => k.Key == _item.Group) ? _item.Group : keys[0].Key;
        string pick = cur is not null && keys.Any(k => k.Key == cur) ? cur : keys.Where(k => o.Holds(k.Key)).Select(k => k.Key).FirstOrDefault() ?? def;
        _applies.Items.Clear();
        foreach (var (k, l) in keys) _applies.Items.Add(new ComboBoxItem { Content = l, Tag = k });
        _applies.SelectedItem = _applies.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == pick) ?? _applies.Items[0];
    }

    static ComboBoxItem Opt(string box, string main, string desc, object tag, bool check)
    {
        var p = new StackPanel { Margin = new Thickness(0, 1, 0, 1) };
        p.Children.Add(new TextBlock { Text = (check ? "✓ " : "") + main, FontWeight = check ? FontWeights.SemiBold : FontWeights.Normal });
        if (desc.Length > 0) p.Children.Add(new TextBlock { Text = desc, FontSize = 11, Foreground = Ui.B(Ui.Sub) });
        var it = new ComboBoxItem { Content = p, Tag = tag };
        TextSearch.SetText(it, box);
        return it;
    }

    void ShowOptions()
    {
        if (_item is null)
        {
            _loading = true; _autoFmt.Visibility = Visibility.Collapsed;
            foreach (var cb in _scales.Select(x => x.Box).Append(_fmt).Append(_applies)) { cb.Items.Clear(); cb.Items.Add(new ComboBoxItem { Content = _await ? "…" : "—" }); cb.SelectedIndex = 0; cb.IsEnabled = false; }
            _loading = false;
            return;
        }
        _loading = true;
        try
        {
            FillApplies(); AutoLook();
            var o = Session.SheetOpt;
            string k = OptKey;
            var s = Picked;
            string actual = s is null ? "" : FmtText(s.Format);

            // Fleta
            string fmt = o.PerMark.TryGetValue(k, out var f) ? f : "Auto";
            _fmt.Items.Clear();
            string? fit = o.FitFor(_item.SheetType);
            _fmt.Items.Add(Opt(actual.Length > 0 ? $"{actual} · {(fit is null ? "auto" : "optimizuar")}" : "auto", "Auto", fit is not null ? $"si e vendos \"Optimizo fletët\" ({fit})" : "fleta më e vogël që e nxë" + (actual.Length > 0 ? $" ({actual})" : ""), "Auto", fmt == "Auto"));
            foreach (var n in new[] { "A3V", "A2", "A1V", "A0V", "A3", "A2H", "A1", "A0" })
            {
                var sf = SheetOptions.Parse(n);
                string disp = sf is null ? n : FmtText(sf);
                _fmt.Items.Add(Opt(disp, disp, sf is { Vertical: false } ? "horizontale – zakonisht për trarët dhe planet" : "", n, fmt.Equals(n, StringComparison.OrdinalIgnoreCase)));
            }
            _fmt.SelectedItem = _fmt.Items.Cast<ComboBoxItem>().FirstOrDefault(i => ((string)i.Tag).Equals(fmt, StringComparison.OrdinalIgnoreCase)) ?? _fmt.Items[0];

            var want = ComponentKinds.Scales(_item, s);
            foreach (var (slot, box, label) in _scales)
            {
                var ch = want.FirstOrDefault(x => x.Slot == slot);
                ((UIElement)box.Parent).Visibility = ch is null ? Visibility.Collapsed : Visibility.Visible;
                box.Items.Clear();
                if (ch is null) continue;
                label.Text = ch.Label;
                var map = slot == ScaleSlot.View ? o.ViewPerMark : slot == ScaleSlot.Section ? o.SectionPerMark : o.DetailPerMark;
                int man = map.TryGetValue(k, out var v) ? v : 0;
                // shkalla e tanishme: nga fleta kur e zgjedh vetë, përndryshe ajo e pluginit
                int now = ch.Index >= 0 && s is not null && ScaleAt(s.Scales, ch.Index) is > 0 and var x0 ? x0 : man > 0 ? man : ch.Default;
                bool colView = Col && slot == ScaleSlot.View;
                box.Items.Add(Opt($"1:{now} · auto", $"Auto — 1:{(man > 0 ? ch.Default : now)}" + (colView && actual.Length > 0 ? $" – fleta më e vogël që e nxë ({actual})" : ""),
                                  colView ? "" : "si zakonisht në fletët e VAEKU-t", 0, man == 0));
                foreach (var sc in ch.Options)
                {
                    string d = colView && _viewFmt.TryGetValue(sc, out var x) ? x : "";
                    string desc = colView ? sc switch
                    {
                        50 => d.Length > 0 ? $"{d} – shkalla e Urimit për kolonat" : "shkalla e Urimit për kolonat",
                        75 => d.Length > 0 ? $"kolona më e vogël, del {d}" : "kolona më e vogël, mund të dalë fletë më e vogël",
                        _ => d.Length > 0 ? $"vetëm kur nuk nxë ndryshe – {d}" : "vetëm kur nuk nxë ndryshe",
                    } : sc == ch.Default ? "si zakonisht" : sc < ch.Default ? "më e madhe – fleta mund të rritet" : "më e vogël";
                    box.Items.Add(Opt($"1:{sc}", $"1:{sc}", desc, sc, man == sc));
                }
                box.SelectedItem = box.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (int)i.Tag == man) ?? box.Items[0];
            }
            foreach (var cb in _scales.Select(x => x.Box).Append(_fmt).Append(_applies)) cb.IsEnabled = true;
        }
        finally { _loading = false; }
    }

    /// <summary>"1:50, 1:20" → 50 (i = 0) ose 20 (i = 1).</summary>
    static int ScaleAt(string scales, int i)
    {
        var p = scales.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return i < p.Length && p[i].StartsWith("1:") && int.TryParse(p[i][2..], out var v) ? v : 0;
    }

    void OptionsChanged()
    {
        if (_loading || _item is null) return;
        string fmt = (_fmt.SelectedItem as ComboBoxItem)?.Tag as string ?? "Auto";
        // kutia që nuk vlen për këtë fletë (e fshehur) e lë vlerën siç ishte
        int Of(int i) => _scales[i].Box.Items.Count == 0
            ? (i == 0 ? Session.SheetOpt.ViewPerMark : i == 1 ? Session.SheetOpt.SectionPerMark : Session.SheetOpt.DetailPerMark).GetValueOrDefault(OptKey)
            : (_scales[i].Box.SelectedItem as ComboBoxItem)?.Tag is int v ? v : 0;
        var err = Session.SheetOpt.Set(OptKey, fmt, Of(0), Of(1), Of(2));
        if (err is not null) { _status.Text = err; return; }
        Session.SaveSheetOpt(); OldCards();
        _status.Text = $"Zgjedhja u ruajt për {(_applies.SelectedItem as ComboBoxItem)?.Content ?? OptKey} (vk_fletet.json).";
        PostSheets();
    }

    /// <summary>Fleta dhe shkallët me dorë të këtij elementi hiqen: programi zgjedh fletën më të vogël që e nxë.</summary>
    void ToAuto()
    {
        if (_item is null || HandKey is not { } k) return;
        Session.SheetOpt.Free(k); Session.SaveSheetOpt(); OldCards(); _status.Text = "Fleta zgjidhet vetë, më e vogla që e nxë."; PostSheets();
    }

    /// <summary>Formati ose shkalla me dorë nuk e nxë më përmbajtjen (hekuri u shtua, elementi u rrit): një klikim e kthen te zgjedhja vetë.</summary>
    void AutoLook()
    {
        var k = Picked is { } s && s.Warnings.Any(w => w.StartsWith("Zgjedhja me dorë")) ? HandKey : null;
        _autoFmt.Visibility = k is null ? Visibility.Collapsed : Visibility.Visible; if (k is not null) _autoFmt.Content = k.Length > 0 ? $"Auto për {k}: fleta më e vogël që e nxë" : "Auto: fleta më e vogël që e nxë";
    }

    /// <summary>Çelësi i parë me zgjedhje me dorë, si i lexon fleta: elementi, kafazi, lloji i fletës, pastaj zgjedhjet e përgjithshme të kolonave.</summary>
    string? HandKey => _applies.Items.Cast<ComboBoxItem>().Select(i => (string)i.Tag).Concat(Col ? new[] { "" } : Array.Empty<string>()).FirstOrDefault(Session.SheetOpt.Holds);

    /// <summary>Blloku u tërhoq në fletë: zhvendosja ruhet dhe fleta nuk rindërtohet (pamja është zhvendosur tashmë).</summary>
    void Moved(IReadOnlyDictionary<string, P2> moves)
    {
        var s = Picked;
        if (s is null || moves.Count == 0) return;
        Remember(s);
        foreach (var kv in moves) Session.SheetOpt.MoveBuilt(s, kv.Key, kv.Value.X, kv.Value.Y);
        Session.SaveSheetOpt();
        string block = moves.Keys.First();
        var m = Session.SheetOpt.MovesFor(s.EditKey);
        _warn.Text = string.Join("\n", s.Warnings.Select(w => "! " + w));
        _resetMoves.Visibility = Session.SheetOpt.HasEdits(s) ? Visibility.Visible : Visibility.Collapsed;
        if (moves.Count == 1 && Session.SheetOpt.DetailAt(block) is not null) _status.Text = $"{BlockText(block)}: u zhvendos. Ctrl+Z e kthen.";
        else if (_aligning is { } how) _status.Text = $"{how}: u rreshtuan {_sheetView.Selected.Count} blloqe (Ctrl+Z i kthen).";
        else if (moves.Count > 1) _status.Text = $"{moves.Count} blloqe: zhvendosur bashkë {moves[block].X:0.#} / {moves[block].Y:0.#} mm (Ctrl+Z i kthen).";
        else _status.Text = m is not null && m.TryGetValue(block, out var v) ? $"{BlockText(block)}: zhvendosur {v[0]:0.#} / {v[1]:0.#} mm nga vendi i pluginit." : $"{BlockText(block)}: në vendin e pluginit.";
    }

    /// <summary>Blloku u fshi me Delete: ruhet te vk_fletet.json dhe vlen edhe te Design; "↺" e kthen.</summary>
    void Deleted(IReadOnlyList<string> blocks)
    {
        var s = Picked;
        if (s is null || blocks.Count == 0) return;
        Remember(s);
        foreach (var b in blocks) Session.SheetOpt.HideBuilt(s, b);
        Session.SaveSheetOpt();
        _warn.Text = string.Join("\n", s.Warnings.Select(w => "! " + w));
        _resetMoves.Visibility = Visibility.Visible;
        _status.Text = blocks.Count == 1
            ? $"{BlockText(blocks[0])}: u fshi nga fleta (vlen edhe te eksporti). Ctrl+Z ose \"↺ blloqet në vendet e pluginit\" e kthen."
            : $"{blocks.Count} blloqe: u fshinë nga fleta (vlen edhe te eksporti). Ctrl+Z ose \"↺ blloqet në vendet e pluginit\" i kthen.";
    }

    // Ctrl+Z për blloqet e fletës: gjendja para çdo zhvendosjeje, rreshtimi ose fshirjeje
    readonly List<SheetOptions.Edits> _undo = new();
    VkProject? _undoOf;
    void Remember(Sheet s) => Remember(Session.SheetOpt.Snapshot(s));
    void Remember(SheetOptions.Edits e)
    {
        if (!ReferenceEquals(_undoOf, Session.Project)) { _undo.Clear(); _undoOf = Session.Project; }
        _undo.Add(e);
        if (_undo.Count > 100) _undo.RemoveAt(0);
    }

    void UndoSheet()
    {
        if (Picked is not { } s) return;
        if (!ReferenceEquals(_undoOf, Session.Project)) _undo.Clear();
        int i = _undo.FindLastIndex(x => x.Of(s));
        if (i < 0) { _status.Text = "Asnjë ndryshim i blloqeve të kësaj flete për t'u kthyer."; return; }
        var was = _undo[i]; if (was.Groups is not null) _wantAtoms = SheetOptions.Atoms(KindOf(s), s).Take(1).ToList();
        Session.SheetOpt.Restore(was);
        _undo.RemoveAt(i);
        Session.SaveSheetOpt();
        if (was.Groups is not null) { Placed(); _status.Text = "U kthye vendosja e fundit: elementet janë te fletët ku ishin."; return; }
        PostSheets();
        _status.Text = "U kthye ndryshimi i fundit i blloqeve të fletës.";
    }

    void ResetMoves()
    {
        var s = Picked;
        if (s is null) return;
        Remember(s);
        bool any = Session.SheetOpt.ClearMoves(s);
        foreach (var m in s.Rows.Select(r => r.Mark).Distinct()) if (Session.SheetOpt.CutsFor(m) is not null) { Session.SheetOpt.SetCuts(m, null); any = true; }
        if (any) Session.SaveSheetOpt();
        PostSheets();
        _status.Text = "Blloqet u kthyen në vendet e pluginit (edhe ato të fshira).";
    }

    /// <summary>Klikimi mbi një prerje / pamje në fletë: paneli kalon te kati i saj (PRERJA 3-3 → KATI 3).</summary>
    void PanelFor(string? reference)
    {
        if (reference is null || _item is null) return;
        if (RebarEditor.Parse(reference) is not { } q) return;
        string rf = $"{q.Kind}:{q.Id}{(q.Level.Length > 0 ? "|" + q.Level : "")}";
        if (_session is not null && (_session.Ref == rf || _session.Id == q.Id && q.Level.Length == 0)) return;
        // një kat tjetër i së njëjtës kolonë: ndryshimet e paruajtura e ndjekin
        if (_colBench is { } cb && cb.S.Storeys.FindIndex(t => t.Col.Id == q.Id) is >= 0 and var at) { OpenStorey(at); return; }
        // zgjedhja e një blloku nuk e ndërpret punën: me ndryshime të paruajtura paneli mbetet ku është
        if (_dirty && _session is not null)
        {
            _status.Text = $"Paneli mbeti te {_view?.Title ?? _item.Mark}: ka ndryshime të paruajtura. Ruaji me Ctrl+S dhe kliko sërish prerjen.";
            return;
        }
        if (Col || RebarEditor.Parse(_item.Ref)?.Kind is { } mine && mine == q.Kind && (_item.Ref == rf || _item.Ids.Contains(q.Id) && q.Level.Length == 0)) { Ask(() => OpenRef(rf), null); return; }
        // një element tjetër i së njëjtës fletë (soleta S15 e katit, muri tjetër i kafazit): zgjidhet në listë, fleta mbetet ku është
        var it = _items.FirstOrDefault(i => i.Ref == rf) ?? _items.FirstOrDefault(i => RebarEditor.Parse(i.Ref)?.Kind == q.Kind && i.Ids.Contains(q.Id));
        if (it is not null) { if (it.RowKey != _item.RowKey) Ask(() => Select(it, null, keepView: true), null); return; }
        if (Session.Project is { } p && p.Elements.FirstOrDefault(e => e.Id == q.Id) is { } el && ComponentKinds.For(p, Session.Rules, el) is { } other && other.Key != _kind)
            _status.Text = $"{(el.Mark.Length > 0 ? el.Mark : "Ky element")} armohet te skeda {other.Tab}.";
    }

    // ================================================================= ruajtja, eksporti, Design

    /// <summary>Ndryshime të paruajtura: pyet para se të largohesh nga paneli (Po = ruaj, pastaj vazhdo).</summary>
    void Ask(Action go, Action? cancelled)
    {
        if (!_dirty || _session is null) { go(); return; }
        var r = MessageBox.Show(this, $"Ndryshimet e {Edited} nuk janë ruajtur. T'i ruaj?", "VAEKU", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (r == MessageBoxResult.Cancel) { cancelled?.Invoke(); return; }
        if (r == MessageBoxResult.Yes) { Save(null, go); return; }
        _dirty = false; _forget = true;
        go();
    }

    Dictionary<string, string> CurrentValues() => Col && _colBench is { } cb ? new(cb.Values) : _fieldBench is { } fb ? new(fb.Values) :
        ReferenceEquals(_right.Content, _colPanel) ? _colPanel.Values : ReferenceEquals(_right.Content, _benchPanel) ? _beamFields.Read() : ReferenceEquals(_right.Content, _wallPanel) ? Program(_wallFields) : ReferenceEquals(_right.Content, _wallBox) ? _editor.Read() : new Dictionary<string, string>(_values);

    /// <summary>
    /// "Ruaj ndryshimet": vlerat e panelit shkojnë te projekti dhe vk_manual.json; riarmohet dhe rikontrollohet vetëm elementi
    /// (ose tipi), në sfond. AutoCAD nuk preket.
    /// </summary>
    void Save(Dictionary<string, string>? values = null, Action? then = null)
    {
        if (_session is null || _item is null) { then?.Invoke(); return; }
        var vals = values ?? CurrentValues();
        string rf = _session.Ref, title = _view?.Title ?? _item.Mark;
        var it = _item;
        var opt = CloneOpt(); var hand = Pending(); string? beam = BenchOn, col = Col ? _session.Id : _fieldBench?.At; bool field = _fieldBench is not null; var carry = _colBench?.Carry;
        _status.Text = "duke ruajtur…";
        Post(Lvl.Open, "duke ruajtur…", () =>
        {
            var snap = new Snap { Saved = true, Then = then };
            lock (Session.Gate)
            {
                // projekti u ringarkua ndërkohë: vlerat i jepen të njëjtit element te modeli i ri
                if (Session.Project is not null && !ReferenceEquals(Session.Project, _wLive)) { WBase(false, snap); _wSession = null; }
                if (_wSession?.Ref != rf && _wBase is not null) _wSession = RebarEditor.Open(_wBase, Session.Rules, rf, type: _wKind != Components.Columns, carry: carry, bench: true);
            }
            if (_wSession is null) { snap.Message = $"Ndryshimet e {title} nuk u ruajtën: elementi nuk është më te modeli."; return snap; }
            WHand(hand);
            if (!Same(vals, _wSession.Values)) _wSession.Update(vals);
            lock (Session.Gate)
            {
                var live = Session.Project;
                if (live is null || !ReferenceEquals(live, _wLive)) { snap.Message = "Projekti u ringarkua ndërkohë – hape sërish elementin."; return snap; }
                live.Manual = Session.Manual;
                var log = new List<string>();
                var ids = _wSession.ApplyTo(live, log);
                if (Session.ManualPath is { } path) Session.Manual.Save(path);
                var all = Session.Checks.ToList();
                foreach (var cat in ComponentKinds.Get(_wKind).Cats)
                {
                    all.RemoveAll(c => c.Cat == cat && (ids is null || c.Ids.Any(ids.Contains)));
                    all.AddRange(Checker.Run(live, Session.Rules, cat, ids));
                }
                Session.Checks = all;
                snap.Checks = all;
                if (Session.FollowSheets()) { opt = CloneOpt(); _undoOf = null; }      // markat pas ndryshimit (T7 → T7a, T5 → T6): zbrapsja e fletëve mban ato të vjetrat
                _wBase = RebarEditor.Clone(live, chosen: true);
                _wCodes = null;
            }
            snap.DocError = Host.SaveDoc?.Invoke();
            snap.Items = Components.List(_wBase, Session.Rules, _wKind, snap.Checks);
            // një tra ose kolonë e ndryshuar veç nga të njëjtat (T7 → T7a) merr rreshtin e vet te lista
            var item = ((beam ?? col) is not { } own ? null : snap.Items.FirstOrDefault(i => i.Ids.Contains(own))) ?? snap.Items.FirstOrDefault(i => i.RowKey == it.RowKey) ?? snap.Items.FirstOrDefault(i => i.Ids.Contains(it.ElementId)) ?? snap.Items.FirstOrDefault(i => i.Mark == it.Mark) ?? it;
            _wItem = item;
            snap.Item = item;
            _wSession = RebarEditor.Open(_wBase, Session.Rules, beam is null && !field || item.Ref.Length == 0 ? rf : item.Ref, type: _wKind != Components.Columns, bench: true);
            WSnapSession(snap);
            WBench(snap, beam);
            WSheets(snap, opt);
            return snap;
        }, mustRun: true);
    }

    static bool Same(IReadOnlyDictionary<string, string> a, IReadOnlyDictionary<string, string> b) =>
        a.Count == b.Count && a.All(kv => b.TryGetValue(kv.Key, out var v) && v == kv.Value);

    void Export()
    {
        if (_items.Count == 0) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Eksporto tabelën", Filter = ExcelOut.Filter + "|Vetëm lista e elementeve (*.csv)|*.csv", FileName = ExcelOut.FileName(_kind), AddExtension = true,
            InitialDirectory = Session.OutFolder is { } f && Directory.Exists(f) ? f : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(this) != true) return;
        if (Path.GetExtension(dlg.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            File.WriteAllText(dlg.FileName, Components.Csv(_items), new System.Text.UTF8Encoding(true));
            _status.Text = $"Tabela u ruajt: {dlg.FileName}";
            return;
        }
        // tabelat e plota merren nga projekti i ruajtur: ndryshimet në punë ruhen më parë
        SavedThen("eksportit", async () =>
        {
            _export.IsEnabled = false; _status.Text = $"duke llogaritur betonin dhe hekurin për {Path.GetFileName(dlg.FileName)}…";
            try { _status.Text = await ExcelOut.ToFile(dlg.FileName, _kind); }
            catch (Exception ex) { VkLog.Write("EXCEL", ex); _status.Text = "GABIM: " + ex.GetBaseException().Message; }
            finally { Footer(); }
        });
    }

    void Design()
    {
        async void Go()
        {
            if (Host.Design is null) { _status.Text = "Design nuk është i lidhur me AutoCAD-in."; return; }
            // zgjedhja: cilat elemente vizatohen (ose të gjitha)
            var pick = new DesignPickWindow(_items, _kind, _item, _layouts.IsChecked) { Owner = this };
            if (pick.ShowDialog() != true) { _status.Text = "Design u anulua."; return; }
            _layouts.IsChecked = pick.Layouts;
            _status.Text = "duke ndërtuar fletët për AutoCAD-in…";
            _design.IsEnabled = false;
            try { _status.Text = await Host.Design(_kind, pick.Marks, pick.Layouts); }
            catch (Exception ex) { VkLog.Write("DESIGN", ex); _status.Text = "GABIM: " + ex.GetBaseException().Message; }
            finally { Footer(); }
        }
        SavedThen("Design", Go);
    }

    /// <summary>"Eksporto fletët…": zgjedhja e elementeve, pastaj programi (VAEKU struct) i shkruan në DWG / DXF / PDF.</summary>
    void SheetsOut()
    {
        async void Go()
        {
            if (Host.ExportSheets is null) return;
            var pick = new DesignPickWindow(_items, _kind, _item, false, export: true) { Owner = this };
            if (pick.ShowDialog() != true) { _status.Text = "Eksporti u anulua."; return; }
            _sheetsOut.IsEnabled = false;
            try { _status.Text = await Host.ExportSheets(this, _kind, pick.Marks); }
            catch (Exception ex) { VkLog.Write("EKSPORTO", ex); _status.Text = "GABIM: " + ex.GetBaseException().Message; }
            finally { Footer(); }
        }
        SavedThen("eksportit", Go);
    }

    /// <summary>Ndryshimet e paruajtura: pyet (Po = ruaj, pastaj vazhdo; Jo = vazhdo pa to).</summary>
    void SavedThen(string what, Action go)
    {
        if (_dirty && _session is not null)
        {
            var r = MessageBox.Show(this, $"Ndryshimet e {Edited} nuk janë ruajtur. T'i ruaj para {what}?", "VAEKU", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (r == MessageBoxResult.Cancel) return;
            if (r == MessageBoxResult.Yes) { Save(null, go); return; }
        }
        go();
    }
}
