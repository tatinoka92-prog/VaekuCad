using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Cad;

/// <summary>
/// Dritarja e komponentëve (Urimi, si NAVIATE Column Reinforcement): majtas lista e elementeve me gjendjen e kontrollit,
/// në mes fleta me pamjen dhe prerjet (blloqet lëvizen me dorë), djathtas paneli i armimit. Fleta dhe shkallët zgjidhen
/// sipër. Asgjë nuk shkon në AutoCAD pa DESIGN.
/// </summary>
public sealed class ComponentWindow : Window
{
    static readonly Dictionary<string, ComponentWindow> Open0 = new();

    readonly string _kind;
    List<ComponentItem> _items = new();
    ComponentItem? _item;
    EditSession? _session;
    List<Sheet> _sheets = new();
    bool _dirty, _loading;

    // majtas
    readonly TextBox _search = new() { Margin = new Thickness(6, 6, 6, 4), Padding = new Thickness(3) };
    readonly TextBlock _counts = new() { Margin = new Thickness(8, 0, 8, 4), Foreground = Brushes.DimGray, FontSize = 11 };
    readonly ListBox _list = new() { BorderThickness = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch };
    // sipër
    readonly ComboBox _fmt = Combo(SheetOptions.Names, 90);
    readonly ComboBox _view = Combo(Scales(SheetOptions.ViewScales), 64);
    readonly ComboBox _sec = Combo(Scales(SheetOptions.SectionScales), 64);
    readonly ComboBox _det = Combo(Scales(SheetOptions.DetailScales), 64);
    readonly ComboBox _sheetPick = new() { MinWidth = 260, Margin = new Thickness(4, 0, 8, 0) };
    readonly Button _fit = Btn("Përshtat");
    readonly Button _resetMoves = Btn("Rikthe vendet e blloqeve");
    // mes
    readonly SheetView _sheetView = new();
    readonly TextBlock _warn = new() { Foreground = new SolidColorBrush(Color.FromRgb(190, 90, 0)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 4, 8, 4) };
    // djathtas
    readonly EditorView _editor = new();
    // poshtë
    readonly TextBlock _status = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0), Foreground = Brushes.DimGray };
    readonly CheckBox _layouts = new() { Content = "Krijo layout për çdo fletë", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
    readonly Button _design = new()
    {
        Content = "DESIGN  →  vizato në AutoCAD", Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(4, 6, 8, 6), FontWeight = FontWeights.Bold,
        Foreground = Brushes.White, Background = new SolidColorBrush(Color.FromRgb(133, 0, 0)),
    };

    static string[] Scales(int[] s) => new[] { "Auto" }.Concat(s.Select(x => $"1:{x}")).ToArray();

    static ComboBox Combo(IEnumerable<string> items, double w)
    {
        var cb = new ComboBox { Width = w, Margin = new Thickness(2, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        foreach (var i in items) cb.Items.Add(i);
        cb.SelectedIndex = 0;
        return cb;
    }

    static Button Btn(string s) => new() { Content = s, Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(2, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };

    static TextBlock Label(string s, bool bold = false) => new()
    {
        Text = s, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 2, 0),
        FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, Foreground = bold ? new SolidColorBrush(Color.FromRgb(133, 0, 0)) : Brushes.Black,
    };

    /// <summary>Hap (ose sjell përpara) dritaren e llojit; <paramref name="mark"/> zgjedh elementin.</summary>
    public static ComponentWindow? Show(string kind, string? mark = null)
    {
        if (Session.Project is null) return null;
        if (!Open0.TryGetValue(kind, out var w) || w._closed)
        {
            w = new ComponentWindow(kind) { _pendingMark = mark };
            Open0[kind] = w;
            AcApp.ShowModelessWindow(w);   // Loaded → Reload
        }
        else
        {
            w._pendingMark = mark;
            if (!w.IsVisible) w.Show();
            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
            w.Activate();
            w.Guard("HAPJA", w.Reload);
        }
        return w;
    }

    /// <summary>Dritaret e hapura rifreskohen pas ndryshimeve nga jashtë (Claude, VKFLETA, VKEDITO).</summary>
    public static void RefreshAll()
    {
        foreach (var w in Open0.Values.Where(w => !w._closed && w.IsVisible)) w.Guard("RIFRESKO", w.Reload);
    }

    public static IEnumerable<string> OpenKinds => Open0.Where(kv => !kv.Value._closed && kv.Value.IsVisible).Select(kv => kv.Key);

    bool _closed;
    string? _pendingMark;

    ComponentWindow(string kind)
    {
        _kind = kind;
        Title = $"VAEKU – {Components.Title(kind)} · dritarja e armimit";
        Width = Math.Min(1700, SystemParameters.WorkArea.Width * 0.92);
        Height = Math.Min(1000, SystemParameters.WorkArea.Height * 0.9);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(246, 246, 244));
        Closed += (_, _) => _closed = true;

        // ---------------- sipër: titulli dhe FLETA DHE SHKALLA
        var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 6, 6, 6) };
        top.Children.Add(new TextBlock { Text = Components.Title(kind).ToUpperInvariant(), FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(4, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center });
        top.Children.Add(Label("FLETA DHE SHKALLA", true));
        top.Children.Add(Label("Formati")); top.Children.Add(_fmt);
        top.Children.Add(Label("Pamja")); top.Children.Add(_view);
        top.Children.Add(Label("Prerjet")); top.Children.Add(_sec);
        top.Children.Add(Label("Detajet")); top.Children.Add(_det);
        top.Children.Add(Label("Fleta")); top.Children.Add(_sheetPick);
        top.Children.Add(_fit); top.Children.Add(_resetMoves);
        var topBorder = new Border { Child = new ScrollViewer { Content = top, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled }, BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(0, 0, 0, 1), Background = Brushes.White };

        // ---------------- majtas: lista
        var left = new DockPanel { Background = Brushes.White };
        var head = new StackPanel();
        head.Children.Add(new TextBlock { Text = "ELEMENTET", FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(133, 0, 0)), Margin = new Thickness(8, 8, 8, 0), FontSize = 11 });
        head.Children.Add(_search);
        head.Children.Add(_counts);
        DockPanel.SetDock(head, Dock.Top);
        left.Children.Add(head);
        left.Children.Add(_list);
        _search.ToolTip = "Kërko sipas markës, aksit ose seksionit";

        // ---------------- mes: fleta
        var mid = new DockPanel();
        DockPanel.SetDock(_warn, Dock.Bottom);
        mid.Children.Add(_warn);
        mid.Children.Add(new Border { Child = _sheetView, BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(1, 0, 1, 0) });

        // ---------------- djathtas: paneli
        _editor.ApplyText = "Ruaj ndryshimet";
        _editor.CommitAction = s => Guard("RUAJ", () => Save(s));
        _editor.ResetAction = s => Guard("RIKTHE", () => Save(s));
        _editor.Recomputed += s => Guard("LIVE", () => { _dirty = true; BuildSheets(keepView: true); });

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(290), MinWidth = 180 });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 300 });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(460), MinWidth = 320 });
        void Put(UIElement e, int c) { Grid.SetColumn(e, c); grid.Children.Add(e); }
        Put(left, 0);
        Put(new GridSplitter { Width = 5, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Brushes.Gainsboro }, 1);
        Put(mid, 2);
        Put(new GridSplitter { Width = 5, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Brushes.Gainsboro }, 3);
        Put(_editor, 4);

        // ---------------- poshtë: gjendja dhe DESIGN
        var bottom = new DockPanel { Background = Brushes.White };
        var right = new StackPanel { Orientation = Orientation.Horizontal };
        right.Children.Add(_layouts);
        right.Children.Add(_design);
        DockPanel.SetDock(right, Dock.Right);
        bottom.Children.Add(right);
        bottom.Children.Add(_status);

        var root = new DockPanel();
        DockPanel.SetDock(topBorder, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(topBorder);
        root.Children.Add(new Border { Child = bottom, BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(0, 1, 0, 0) });
        root.Children.Add(grid);
        Content = root;

        // ---------------- ngjarjet
        _search.TextChanged += (_, _) => Guard("KËRKO", FillList);
        _list.SelectionChanged += (_, _) => Guard("ZGJIDH", () => { if (!_loading && _list.SelectedItem is ListBoxItem { Tag: ComponentItem it }) Select(it); });
        foreach (var cb in new[] { _fmt, _view, _sec, _det }) cb.SelectionChanged += (_, _) => Guard("FLETA", OptionsChanged);
        _sheetPick.SelectionChanged += (_, _) => Guard("FLETA", () => { if (!_loading) { ShowPicked(keepView: false); ShowOptions(); } });
        _fit.Click += (_, _) => _sheetView.Fit();
        _resetMoves.Click += (_, _) => Guard("VENDET", ResetMoves);
        _sheetView.BlockMoved += (k, dx, dy) => Guard("LËVIZ", () => Moved(k, dx, dy));
        _sheetView.HoverChanged += k => _status.Text = k is null ? Hint : $"Blloku: {k} – tërhiqe me të majtën ose lëvize me shigjetat (Shift = 5 mm).";
        _design.Click += (_, _) => Guard("DESIGN", Design);
        Loaded += (_, _) => Guard("HAPJA", Reload);
        _sheetView.BlockClicked += (k, rf) => Guard("ELEMENTI", () => PanelFor(rf));
    }

    const string Hint = "Rrota zmadhon · e majta mbi bllok e lëviz · e majta në bosh / e mesit lëviz fletën · klikim dyfish përshtat.";

    void Guard(string what, Action a)
    {
        try { a(); }
        catch (System.Exception ex)
        {
            VkLog.Write("DRITARJA-" + what, ex);
            _status.Text = "GABIM: " + ex.GetBaseException().Message + $" (detajet te {VkLog.PathText})";
        }
    }

    void Busy(string msg, Action a)
    {
        _status.Text = msg;
        Mouse.OverrideCursor = Cursors.Wait;
        try { a(); }
        finally { Mouse.OverrideCursor = null; }
    }

    // ================================================================= lista

    void Reload()
    {
        var p = Session.Project;
        if (p is null) { _status.Text = "Asnjë projekt i ngarkuar (VKIMPORT / VKMIDAS)."; return; }
        Busy("duke ngarkuar…", () =>
        {
            p.Manual = Session.Manual;
            var log = new List<string>();
            Pipeline.Detail(p, Session.Rules, log, Session.Manual);
            Session.Checks = Pipeline.Check(p, Session.Rules, log);
            _items = Components.List(p, Session.Rules, _kind, Session.Checks);
        });
        var keep = _item is null ? null : _items.FirstOrDefault(i => i.ElementId == _item.ElementId) ?? _items.FirstOrDefault(i => i.Mark == _item.Mark);
        if (_pendingMark is { } pm)
        {
            keep = _items.FirstOrDefault(i => i.Mark.Equals(pm, StringComparison.OrdinalIgnoreCase))
                ?? _items.FirstOrDefault(i => i.Group.Equals(pm, StringComparison.OrdinalIgnoreCase)) ?? keep;
            _pendingMark = null;
        }
        _dirty = false;
        _item = null;
        Select(keep ?? _items.FirstOrDefault());
        FillList();
        _status.Text = Hint;
    }

    void FillList()
    {
        _loading = true;
        try
        {
            string q = _search.Text.Trim();
            _list.Items.Clear();
            string? lastGroup = null;
            foreach (var it in _items.Where(i => q.Length == 0 || (i.Mark + " " + i.Group + " " + i.Sub).Contains(q, StringComparison.OrdinalIgnoreCase)))
            {
                if (it.Group.Length > 0 && it.Group != lastGroup)
                    _list.Items.Add(new ListBoxItem { Content = new TextBlock { Text = it.Group, FontWeight = FontWeights.Bold, Foreground = Brushes.DimGray, Margin = new Thickness(2, 6, 0, 0) }, IsEnabled = false });
                lastGroup = it.Group.Length > 0 ? it.Group : lastGroup;
                var li = new ListBoxItem { Tag = it, Content = Row(it), Padding = new Thickness(4, 3, 4, 3) };
                _list.Items.Add(li);
                if (_item is not null && it.ElementId == _item.ElementId) li.IsSelected = true;
            }
            int ok = _items.Count(i => i.Status == Status.Ok), bad = _items.Count(i => i.Status == Status.Fail), none = _items.Count(i => i.Status == Status.NoRebar);
            _counts.Text = $"{_items.Count} {(_kind == Components.Columns ? "tipe kolonash" : "mure")} · {ok} kalojnë · {bad} nuk kalojnë" + (none > 0 ? $" · {none} pa armim" : "");
        }
        finally { _loading = false; }
    }

    static UIElement Row(ComponentItem it)
    {
        var c = it.Status switch { Status.Ok => Color.FromRgb(30, 140, 60), Status.Fail => Color.FromRgb(190, 30, 30), Status.NoRebar => Color.FromRgb(150, 150, 150), _ => Color.FromRgb(200, 200, 200) };
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var dot = new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Fill = new SolidColorBrush(c), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) };
        var txt = new StackPanel();
        txt.Children.Add(new TextBlock { Text = it.Mark, FontWeight = FontWeights.SemiBold });
        txt.Children.Add(new TextBlock { Text = it.Sub, FontSize = 11, Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap });
        var ver = new TextBlock { Text = it.Verdict, FontSize = 10, Foreground = new SolidColorBrush(c), FontWeight = FontWeights.Bold, Margin = new Thickness(6, 2, 0, 0) };
        Grid.SetColumn(dot, 0); Grid.SetColumn(txt, 1); Grid.SetColumn(ver, 2);
        g.Children.Add(dot); g.Children.Add(txt); g.Children.Add(ver);
        return g;
    }

    void Select(ComponentItem? it)
    {
        if (it is null) { _item = null; _session = null; _editor.Bind(null); _sheets.Clear(); _sheetView.Show(null, Session.Project!.Info, false); return; }
        if (_dirty && _item is not null && _session is not null && it.ElementId != _item.ElementId)
        {
            var r = MessageBox.Show(this, $"Ndryshimet e {_item.Mark} nuk janë ruajtur. T'i ruaj?", "VAEKU", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (r == MessageBoxResult.Cancel) { Dispatcher.BeginInvoke(FillList); return; }
            if (r == MessageBoxResult.Yes) Save(_session);
        }
        bool same = _item?.ElementId == it.ElementId;
        _item = it;
        _dirty = false;
        Busy($"duke hapur {it.Mark}…", () =>
        {
            Session.Project!.Manual = Session.Manual;
            _session = it.Ref.Length > 0 ? RebarEditor.Open(Session.Project!, Session.Rules, it.Ref) : null;
            _editor.Bind(_session);
            BuildSheets(keepView: same);
            ShowOptions();
        });
        _status.Text = Hint;
    }

    /// <summary>
    /// Klikimi mbi një prerje / pamje në fletë: paneli kalon te kati ose muri i saj (p.sh. PRERJA 3-3 → KATI 3).
    /// </summary>
    void PanelFor(string? reference)
    {
        if (reference is null || Session.Project is null || _item is null) return;
        if (RebarEditor.Parse(reference) is not { } q) return;
        if (_session is not null && _session.Id == q.Id) return;
        if (_dirty && _session is not null)
        {
            var r = MessageBox.Show(this, "Ndryshimet e panelit nuk janë ruajtur. T'i ruaj?", "VAEKU", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (r == MessageBoxResult.Cancel) return;
            if (r == MessageBoxResult.Yes) Save(_session);
        }
        Busy("duke hapur panelin…", () =>
        {
            Session.Project.Manual = Session.Manual;
            var s = RebarEditor.Open(Session.Project, Session.Rules, $"{q.Kind}:{q.Id}{(q.Level.Length > 0 ? "|" + q.Level : "")}");
            if (s is null) return;
            _session = s;
            _dirty = false;
            _editor.Bind(s);
        });
        _status.Text = _session is null ? Hint : $"Paneli: {_session.View.Title}";
    }

    // ================================================================= fleta

    void BuildSheets(bool keepView)
    {
        if (_item is null || Session.Project is null) return;
        var log = new List<string>();
        var p = _session?.Current ?? Session.Project;
        string? keepKey = (_sheetPick.SelectedItem as ComboBoxItem)?.Tag as string;
        _sheets = Components.Sheets(p, Session.Rules, _kind, _item.ElementId, Session.SheetOpt, log);
        _loading = true;
        try
        {
            _sheetPick.Items.Clear();
            foreach (var s in _sheets) _sheetPick.Items.Add(new ComboBoxItem { Content = $"{s.Format.Name.Replace(" vertikal", "V").Replace(" horizontal", "H")} · {s.Title}", Tag = s.Key });
            int idx = _sheets.FindIndex(s => s.Key == keepKey);
            if (idx < 0) idx = _sheets.FindIndex(s => s.Key.Equals(_item.SheetKey, StringComparison.OrdinalIgnoreCase));
            _sheetPick.SelectedIndex = _sheets.Count == 0 ? -1 : Math.Max(0, idx);
            _sheetPick.IsEnabled = _sheets.Count > 1;
        }
        finally { _loading = false; }
        ShowPicked(keepView);
        if (_sheets.Count == 0) _warn.Text = string.Join("\n", log.DefaultIfEmpty("Elementi nuk ka fletë."));
    }

    Sheet? Picked => _sheetPick.SelectedIndex >= 0 && _sheetPick.SelectedIndex < _sheets.Count ? _sheets[_sheetPick.SelectedIndex] : null;

    void ShowPicked(bool keepView)
    {
        var s = Picked;
        _sheetView.Show(s, Session.Project!.Info, keepView);
        _resetMoves.IsEnabled = s is not null && Session.SheetOpt.MovesFor(s.Key) is { Count: > 0 };
        _warn.Text = s is null ? "" : string.Join("\n", s.Warnings.Select(w => "! " + w));
    }

    // ================================================================= FLETA DHE SHKALLA

    /// <summary>
    /// Çelësi i zgjedhjes së fletës: marka e elementit; te fletët e prerjeve të kafazit (ose të grupit të mureve) marka e grupit.
    /// </summary>
    string OptKey => _item is null ? "" :
        Picked is { } s && !s.Key.Equals(_item.SheetKey, StringComparison.OrdinalIgnoreCase) && _item.Group.Length > 0 ? _item.Group : _item.SheetKey;

    void ShowOptions()
    {
        _loading = true;
        try
        {
            var o = Session.SheetOpt;
            string k = OptKey;
            string fmt = o.PerMark.TryGetValue(k, out var f) ? f : "Auto";
            _fmt.SelectedItem = SheetOptions.Names.FirstOrDefault(n => n.Equals(fmt, StringComparison.OrdinalIgnoreCase)) ?? "Auto";
            static string Sc(Dictionary<string, int> d, string key) => d.TryGetValue(key, out var v) && v > 0 ? $"1:{v}" : "Auto";
            _view.SelectedItem = Sc(o.ViewPerMark, k);
            _sec.SelectedItem = Sc(o.SectionPerMark, k);
            _det.SelectedItem = Sc(o.DetailPerMark, k);
            if (_fmt.SelectedIndex < 0) _fmt.SelectedIndex = 0;
            foreach (var cb in new[] { _view, _sec, _det }) if (cb.SelectedIndex < 0) cb.SelectedIndex = 0;
            // fleta tip e bazamentit ka formatin dhe shkallët e veta (1:20 / 1:50)
            bool can = _item?.Mark != Components.Basement;
            foreach (var cb in new[] { _fmt, _view, _sec, _det })
            {
                cb.IsEnabled = can;
                cb.ToolTip = can ? $"Zgjedhja vlen për {k} (Auto = pluginu zgjedh fletën më të vogël që e nxë)." : "Fleta tip e bazamentit zgjidhet vetë.";
            }
        }
        finally { _loading = false; }
    }

    static int ScaleOf(ComboBox cb) => cb.SelectedItem is string s && s.StartsWith("1:") && int.TryParse(s[2..], out var v) ? v : 0;

    void OptionsChanged()
    {
        if (_loading || _item is null) return;
        var err = Session.SheetOpt.Set(OptKey, _fmt.SelectedItem as string ?? "Auto", ScaleOf(_view), ScaleOf(_sec), ScaleOf(_det));
        if (err is not null) { _status.Text = err; return; }
        Commands.SaveSheetOpt();
        Busy("duke rindërtuar fletën…", () => BuildSheets(keepView: false));
        _status.Text = $"Zgjedhja u ruajt për {OptKey} (vk_fletet.json).";
    }

    void Moved(string block, double dx, double dy)
    {
        var s = Picked;
        if (s is null) return;
        Session.SheetOpt.MoveBlock(s.Key, block, dx, dy);
        Commands.SaveSheetOpt();
        Busy("", () => BuildSheets(keepView: true));
        var m = Session.SheetOpt.MovesFor(s.Key);
        _status.Text = m is not null && m.TryGetValue(block, out var v) ? $"{block}: zhvendosur {v[0]:0.#} / {v[1]:0.#} mm nga vendi i pluginit." : $"{block}: në vendin e pluginit.";
    }

    void ResetMoves()
    {
        var s = Picked;
        if (s is null) return;
        if (Session.SheetOpt.ClearMoves(s.Key)) Commands.SaveSheetOpt();
        Busy("duke rindërtuar fletën…", () => BuildSheets(keepView: true));
        _status.Text = "Blloqet u kthyen në vendet e pluginit.";
    }

    // ================================================================= ruajtja dhe DESIGN

    /// <summary>Ruan ndryshimet e panelit te projekti dhe vk_manual.json (pa vizatuar në CAD).</summary>
    void Save(EditSession s)
    {
        var p = Session.Project;
        if (p is null) return;
        Busy("duke ruajtur…", () =>
        {
            var log = new List<string>();
            p.Manual = Session.Manual;
            s.Commit(log);
            if (Session.ManualPath is { } path) Session.Manual.Save(path);
            Pipeline.Detail(p, Session.Rules, log, Session.Manual);
            Session.Checks = Pipeline.Check(p, Session.Rules, log);
            _items = Components.List(p, Session.Rules, _kind, Session.Checks);
        });
        _dirty = false;
        var keep = _item;
        if (keep is not null) _item = _items.FirstOrDefault(i => i.ElementId == keep.ElementId) ?? keep;
        FillList();
        // paneli rihapet nga projekti i ruajtur (vlerat me dorë tani janë te vk_manual.json)
        var again = RebarEditor.Open(p, Session.Rules, s.Ref);
        if (ReferenceEquals(s, _session)) { _session = again; Dispatcher.BeginInvoke(() => _editor.Bind(_session)); }
        if (_item is not null) BuildSheets(keepView: true);
        _status.Text = Session.ManualPath is null ? "U ruajt në projekt (demo: pa skedar). Në AutoCAD shkon me DESIGN."
                                                  : "U ruajt te vk_manual.json. Në AutoCAD shkon me DESIGN.";
    }

    void Design()
    {
        if (_dirty && _session is not null && _item is not null)
        {
            var r = MessageBox.Show(this, $"Ndryshimet e {_item.Mark} nuk janë ruajtur. T'i ruaj para DESIGN?", "VAEKU", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (r == MessageBoxResult.Cancel) return;
            if (r == MessageBoxResult.Yes) Save(_session);
        }
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null) { _status.Text = "Nuk ka vizatim të hapur në AutoCAD."; return; }
        string cmd = _kind == Components.Columns ? "VKKOLONACAD" : "VKMURCAD";
        doc.SendStringToExecute($"{cmd} {(_layouts.IsChecked == true ? "Po" : "Jo")} ", true, false, true);
        _status.Text = $"U dërgua në AutoCAD ({cmd}): fletët {Components.SheetType(_kind)} vizatohen me ndryshimet dhe zgjedhjet e kësaj dritareje.";
    }
}
