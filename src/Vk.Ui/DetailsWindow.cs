using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Details;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Skeda "Detajet": biblioteka majtas, fletët K-D (dhe ajo e detajeve të gërmimit, që del vetë me fletët K-GR) në mes, përmasat e detajit të zgjedhur djathtas. Detajet tërhiqen me maus; pa vende të caktuara
/// programi i rreshton vetë, u vë numrat dhe zgjedh formatin. Çdo ndryshim ruhet menjëherë me projektin; Ctrl+Z e kthen.
/// </summary>
public sealed class DetailsWindow : Window
{
    static DetailsWindow? _one; bool _closed; Action? _afterClose; const string K = DetailSheet.Kind;
    readonly StackPanel _tabs = new() { Orientation = Orientation.Horizontal }, _lights = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
    readonly WrapPanel _pages = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 4, 8, 4) }; readonly TextBlock _busy = Ui.T("", 12, false, Ui.Orange, new Thickness(8, 0, 12, 0)), _warn = Ui.T("", 12, false, Ui.Red, new Thickness(12, 5, 12, 5)), _status = Ui.T("", 12, false, Ui.Sub, new Thickness(16, 0, 16, 0));
    readonly SheetView _view = new() { Placeholder = "" }; readonly DetailLibraryPane _lib = new(); readonly DetailPanel _panel = new(); readonly StackPanel _page = new(); readonly DetailDrag _drag; readonly TextBlock _empty = new() { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, FontSize = 14, Foreground = Ui.B(Ui.Sub), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 420, IsHitTestVisible = false };
    readonly Button _out = Ui.Flat("Eksporto në CAD / PDF…", primary: true), _design = Ui.Flat("Design → AutoCAD"); readonly DispatcherTimer _lightTimer = new() { Interval = TimeSpan.FromSeconds(2) };

    List<Sheet> _sheets = new(); List<SheetScene> _scenes = new(); int _at; string _open = ""; string? _select; bool _keep, _stale = true; int _job; readonly List<SheetOptions.Edits> _undo = new();
    readonly object _lock = new(); VkProject? _copy; int _digs = -1;
    Sheet? Picked => _at >= 0 && _at < _sheets.Count ? _sheets[_at] : null;

    // ================================================================= hapja, mbyllja

    /// <summary>Hap skedën "Detajet"; <paramref name="page"/> = faqja ("D1") ose kodi i fletës ("K-D-02") që hapet.</summary>
    public static DetailsWindow? Show(string? page = null)
    {
        if (Session.Project is null) return null;
        if (_one is null || _one._closed) { _one = new DetailsWindow { _open = page ?? "" }; Shell.Place(_one); Shell.Track(_one); Host.ShowModeless(_one); return _one; }
        if (!_one.IsVisible) ((Window)_one).Show(); if (_one.WindowState == WindowState.Minimized) _one.WindowState = WindowState.Normal; Shell.Place(_one); _one.Activate(); if (page is not null) _one._open = page; _one.Build(); return _one;
    }
    public static void CloseThen(Action then) { if (_one is not { _closed: false } w) { then(); return; } w._afterClose = then; w.Close(); }
    internal static DetailsWindow? Current => _one is { _closed: false } w ? w : null;
    /// <summary>Detajet ndryshuan nga jashtë (Claude, një dritare tjetër).</summary>
    public static void RefreshAll() { if (Current is { IsVisible: true } w) w.Build(); }
    /// <summary>Armimi u ruajt te një dritare tjetër: përmasat lexohen prapë kur kjo dritare duket.</summary>
    internal static void Outdate() => Current?.Stale();
    internal void Note(string s) => _status.Text = s;
    internal bool Idle => _busy.Text.Length == 0; internal IReadOnlyList<Sheet> Sheets => _sheets;
    internal void AddReady(string id) => Ready(DetailSheet.Ready.First(r => r.Id == id));

    DetailsWindow()
    {
        Title = Host.Standalone ? $"{Host.Name} – Detajet" : "VAEKU – Detajet konstruktive"; Icon = Icons.Get(Icons.Library, 32); Ui.Theme(this); AutomationProperties.SetAutomationId(_status, "gjendja"); AutomationProperties.SetAutomationId(_warn, "detVerejtje"); AutomationProperties.SetAutomationId(_view, "fletaDetaje");
        Width = Math.Min(1760, SystemParameters.WorkArea.Width * 0.94); Height = Math.Min(1040, SystemParameters.WorkArea.Height * 0.92); WindowStartupLocation = WindowStartupLocation.CenterScreen; if (SystemParameters.WorkArea.Width < 1500) WindowState = WindowState.Maximized; Background = Ui.B(Ui.Paper); FontFamily = new FontFamily("Segoe UI");
        _drag = new DetailDrag(_view, () => Picked, Model); _panel.Model = Model; _panel.Wide = 148; _panel.Guard = Guard; _panel.Change = Change; _panel.Remove = d => Remove(new[] { d.Name });
        var root = new Grid(); foreach (var h in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) root.RowDefinitions.Add(new RowDefinition { Height = h });
        void Put(UIElement e, int r) { Grid.SetRow(e, r); root.Children.Add(e); } Put(Shell.Header(_tabs, _lights), 0); Put(Body(), 1); Put(Bottom(), 2); Content = root;
        Loaded += (_, _) => { Shell.FillTabs(_tabs, Components.Details, k => Shell.Open(k)); Shell.FillLights(_lights); _lightTimer.Start(); _status.Text = $"{DetailCatalog.All.Count} detaje: tërhiqi me maus mbi fletë, ose klik i dyfishtë. Ctrl+Z e kthen."; Build(); }; _lightTimer.Tick += (_, _) => Shell.FillLights(_lights);
        Session.RulesChanged += Stale; Session.FitChanged += Fit; Activated += (_, _) => { if (_stale && IsLoaded) Build(); }; Closed += (_, _) => { _closed = true; _job++; _lightTimer.Stop(); Session.RulesChanged -= Stale; Session.FitChanged -= Fit; if (_afterClose is { } go) { _afterClose = null; Dispatcher.BeginInvoke(go); } };
        PreviewKeyDown += (_, e) =>
        {
            if (Shell.FileKey(this, e, false)) return; bool ctrl = Keyboard.Modifiers == ModifierKeys.Control; if (ctrl && e.Key == Key.F) { _lib.FocusSearch(); e.Handled = true; } else if (ctrl && e.Key == Key.Z && Keyboard.FocusedElement is not TextBox) { Guard("MBRAPSHT", Undo); e.Handled = true; }
        };
    }

    void Guard(string what, Action a) { try { a(); } catch (Exception ex) { VkLog.Write(what, ex); _status.Text = "GABIM: " + ex.GetBaseException().Message; } }

    // ================================================================= projekti

    /// <summary>Modeli, armimi ose rregullat ndryshuan: përmasat e detajeve lexohen prapë.</summary>
    void Stale() => Dispatcher.BeginInvoke(new Action(() => { if (_closed) return; lock (_lock) { _copy = null; _digs = -1; } if (Session.Project is null) return; _stale = true; _undo.Clear(); Shell.FillTabs(_tabs, Components.Details, k => Shell.Open(k)); if (IsActive) Build(); }));
    void Fit(IReadOnlyList<string> prefixes, string? target) => Dispatcher.BeginInvoke(new Action(() => { if (_closed || !prefixes.Contains(K) && !prefixes.Contains("K-GR")) return; lock (_lock) _digs = -1; Build(); }));
    /// <summary>Një kopje e projektit për gjithë dritaren: burimet e detajeve mbahen për të (<see cref="DetailSources.For"/>).</summary>
    VkProject? Model() { lock (_lock) return _copy ??= SheetFitPanel.Source.Copy(); }

    /// <summary>Fletët K-D në sfond; duket vetëm ndërtimi i fundit.</summary>
    void Build(bool keep = false)
    {
        int job = ++_job; _stale = false; var opt = Session.CopySheetOpt(); var rules = Session.Rules; _keep = keep; _busy.Text = _sheets.Count == 0 ? "duke lexuar projektin…" : "duke rreshtuar…"; if (!opt.Pages.Any(x => !x.IsDig) && opt.Plan is not { Digs.Count: > 0 }) { Take(new(), new()); return; }
        Task.Run(() =>
        {
            var l = new List<Sheet>(); var sc = new List<SheetScene>(); string err = "";
            try { if (Model() is { } p) { l = Pipeline.DetailSheets(p, rules, new List<string>(), 1, opt); lock (_lock) l.AddRange(Pipeline.DigDetailSheets(p, rules, opt, ref _digs)); foreach (var s in l) { if (job != _job) return; sc.Add(new SheetScene(s, p.Info)); } double w = SheetScene.MinW(1.2); foreach (var s in sc.Take(1)) s.Warm(w); } } catch (Exception ex) { VkLog.Write("DETAJET", ex); err = ex.GetBaseException().Message; }
            Dispatcher.BeginInvoke(new Action(() => { if (_closed || job != _job) return; if (err.Length > 0) { _busy.Text = ""; _status.Text = "GABIM: " + err; return; } Take(l, sc); }));
        });
    }

    void Take(List<Sheet> l, List<SheetScene> sc)
    {
        string was = Picked?.Key ?? ""; _sheets = l; _scenes = sc; _busy.Text = ""; _drag.Forget(); int n = -1; if (_select is { } d) n = l.FindIndex(s => s.Content.Items.Any(i => d.Equals(i.Blk, StringComparison.OrdinalIgnoreCase)));
        if (n < 0 && _open.Length > 0) n = l.FindIndex(s => s.Key == _open || s.Code == _open || s.Owners.Contains(_open)); if (n < 0) n = l.FindIndex(s => s.Key == was); _open = ""; _at = Math.Max(0, n); bool keep = _keep && Picked?.Key == was; Look(keep); if (_select is { } b) { _select = null; _view.Select(new[] { b }); } Side();
    }

    void Look(bool keep)
    {
        _view.Show(_at < _scenes.Count ? _scenes[_at] : null, keep); _drag.Forget(); var s = Picked; _warn.Text = s is null ? "" : string.Join("\n", s.Warnings.Select(w => "! " + w)); _warn.Visibility = _warn.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed; Pages(); Hint();
        AutomationProperties.SetHelpText(_view, s is null ? "" : $"{s.Code} {s.Format.Name} detaje {s.Content.BlockBoxes().Count}");
    }
    void Hint() { bool none = _sheets.Count == 0, bare = Picked is { } s && s.Content.BlockBoxes().Count == 0; _empty.Text = none ? "Ende asnjë fletë me detaje.\n\nTërhiq një detaj nga biblioteka këtu, ose shto djathtas një fletë gati." : bare ? "Tërhiq këtu detajet nga biblioteka: programi i rreshton vetë, u vë numrat dhe zgjedh formatin." : ""; _empty.Visibility = none || bare ? Visibility.Visible : Visibility.Collapsed; }

    // ================================================================= pamja

    UIElement Body()
    {
        var g = new Grid(); foreach (var w in new[] { 310.0, 0, -1, 0, 390 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w < 0 ? new GridLength(1, GridUnitType.Star) : w > 0 ? new GridLength(w) : GridLength.Auto, MinWidth = w < 0 ? 320 : w > 0 ? 220 : 0 });
        void Put(UIElement e, int c) { Grid.SetColumn(e, c); g.Children.Add(e); } GridSplitter Split() => new() { Width = 4, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Ui.B(Ui.Line) };
        Put(_lib, 0); Put(Split(), 1); Put(Middle(), 2); Put(Split(), 3); var side = new StackPanel(); side.Children.Add(_panel); side.Children.Add(_page); Put(new Border { Background = Ui.B(Ui.Paper), Child = new ScrollViewer { Content = side, Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled } }, 4);
        Put(_drag.Far, 0); Grid.SetColumnSpan(_drag.Far, 5); Panel.SetZIndex(_drag.Far, 9);
        _lib.Dragging = (e, q) => Guard("DETAJI", () => _drag.Over(e, q)); _lib.Dropped = (e, q) => Guard("DETAJI", () => Drop(e, q)); _lib.Add = e => Guard("DETAJI", () => Add(e, null)); _lib.SaveOwn = () => Guard("DETAJI IM", SaveOwn); _lib.Deleted = e => _status.Text = $"{e.Name}: u fshi nga biblioteka; te fletët ku është përdorur mbetet."; return g;
    }

    UIElement Middle()
    {
        var g = new Grid { Background = Ui.B(Color.FromRgb(228, 229, 231)) }; for (int i = 0; i < 3; i++) g.RowDefinitions.Add(new RowDefinition { Height = i == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto }); void Put(UIElement e, int r) { Grid.SetRow(e, r); g.Children.Add(e); }
        var top = new DockPanel { Background = Brushes.White, MinHeight = 42 }; var zoom = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        void Z(string s, Action a) { var b = new Button { BorderThickness = new Thickness(1), Content = s, MinWidth = 28, Height = 26, Margin = new Thickness(2, 0, 2, 0), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Cursor = Cursors.Hand, Padding = new Thickness(8, 0, 8, 0) }; b.Click += (_, _) => a(); zoom.Children.Add(b); }
        zoom.Children.Add(ComponentWindow.ThinToggle()); Z("−", () => _view.ZoomBy(1 / 1.25)); Z("Gjithë fleta", _view.Fit); Z("+", () => _view.ZoomBy(1.25)); DockPanel.SetDock(zoom, Dock.Right); _busy.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(_busy, Dock.Right); top.Children.Add(zoom); top.Children.Add(_busy); top.Children.Add(_pages);
        Put(new Border { Child = top, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 0, 1) }, 0); Put(_view, 1); Put(_empty, 1); _warn.TextWrapping = TextWrapping.Wrap; Put(new Border { Child = _warn, Background = Brushes.White }, 2);
        _view.BlocksMoved += m => Guard("LËVIZ", () => Moved(m)); _view.BlocksDeleted += k => Guard("FSHIJ", () => Remove(k)); _view.UndoAsked += () => Guard("MBRAPSHT", Undo); _view.SelectionChanged += () => Guard("ZGJEDHJA", Side);
        _view.HoverChanged += k => { if (k is not null && Session.SheetOpt.DetailAt(k) is { } d) _status.Text = $"{Name(d)}: tërhiqe ku e do (ngjitet te të tjerët; me Shift lëviz lirshëm), klik për përmasat, Delete e heq."; }; return g;
    }

    UIElement Bottom()
    {
        var g = new DockPanel { Background = Brushes.White, MinHeight = 48 }; var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 10, 6) }; DockPanel.SetDock(btns, Dock.Right); g.Children.Add(btns); if (Host.Design is not null) btns.Children.Add(_design); if (Host.ExportSheets is not null) btns.Children.Add(_out);
        _out.Click += (_, _) => Send(Host.ExportSheets is { } go ? () => go(this, Components.Details, null) : null, _out); _design.Click += (_, _) => Send(Host.Design is { } go ? () => go(Components.Details, null, false) : null, _design); _out.ToolTip = "Gjithë fletët K-D në DWG, DXF ose PDF; detajet e gërmimit dalin me fletët K-GR."; _design.ToolTip = "Vizaton në AutoCAD gjithë fletët K-D."; AutomationProperties.SetAutomationId(_out, "detEksporto");
        _status.VerticalAlignment = VerticalAlignment.Center; _status.TextWrapping = TextWrapping.Wrap; g.Children.Add(_status); return new Border { Child = g, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0) };
    }
    async void Send(Func<Task<string>>? go, Button b)
    {
        if (go is null) return; if (Session.SheetOpt.Pages.All(x => x.IsDig)) { _status.Text = _sheets.Count > 0 ? "Detajet e gërmimit dalin bashkë me fletët K-GR: Plani → Eksporto." : "Ende asnjë fletë K-D për t'u nxjerrë."; return; } b.IsEnabled = false; try { _status.Text = await go(); } catch (Exception ex) { VkLog.Write("DETAJET-EKSPORTI", ex); _status.Text = "GABIM: " + ex.GetBaseException().Message; } finally { b.IsEnabled = true; }
    }

    /// <summary>Fletët sipër: një çip për secilën, me titullin te shpjegimi.</summary>
    void Pages()
    {
        _pages.Children.Clear(); for (int i = 0; i < _sheets.Count; i++)
        {
            int n = i; var s = _sheets[i]; bool on = i == _at; var b = new Button { BorderThickness = new Thickness(1), Content = on ? $"{s.Code} · {s.Title} · {s.Format.Name}" : s.Code, Height = 26, Margin = new Thickness(2), Padding = new Thickness(9, 0, 9, 0), Cursor = Cursors.Hand, ToolTip = $"{s.Title} · {s.Format.Name}", Background = on ? Ui.B(Ui.Red) : Brushes.White, Foreground = on ? Brushes.White : Ui.B(Ui.Ink), BorderBrush = Ui.B(on ? Ui.Red : Ui.Line) };
            AutomationProperties.SetAutomationId(b, "detFleta_" + s.Code); b.Click += (_, _) => { if (n == _at) return; _at = n; _view.Select(Array.Empty<string>()); Look(false); Side(); }; _pages.Children.Add(b);
        }
        var add = new Button { BorderThickness = new Thickness(1), Content = "+ Fletë e re", Height = 26, Margin = new Thickness(2), Padding = new Thickness(9, 0, 9, 0), Cursor = Cursors.Hand, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), ToolTip = "Një fletë K-D bosh" }; AutomationProperties.SetAutomationId(add, "detFleteRe"); add.Click += (_, _) => Guard("FLETA", () => { Remember(); _open = Session.SheetOpt.NewPage().Id; Saved("Fletë e re: tërhiq mbi të detajet nga biblioteka."); }); _pages.Children.Add(add);
    }

    /// <summary>Djathtas: detaji i zgjedhur, përndryshe fleta dhe fletët gati.</summary>
    void Side()
    {
        var sel = _view.Selected; var d = sel.Count == 1 ? Session.SheetOpt.DetailAt(sel[0]) : null; _panel.Show(d, Picked); _panel.Visibility = d is null ? Visibility.Collapsed : Visibility.Visible; _page.Visibility = d is null ? Visibility.Visible : Visibility.Collapsed; if (d is null) PageCards();
        if (sel.Count > 1) { _status.Text = $"Zgjedhur {sel.Count} detaje: tërhiqi bashkë, rreshtoji djathtas, Delete i heq."; var (card, c, right) = Ui.Card("Rreshto"); card.Margin = new Thickness(12, 12, 12, 10); right.Text = $"{sel.Count} detaje"; (_align.Parent as Panel)?.Children.Remove(_align); _align.Look(); c.Children.Add(_align); _page.Children.Insert(0, card); }
    }

    /// <summary>Rreshtimi, shpërndarja dhe grupet e detajeve (<see cref="AlignBar"/>).</summary>
    AlignBar? _alignBar; AlignBar _align => _alignBar ??= MakeAlign();
    AlignBar MakeAlign()
    {
        _view.Groups = () => Picked is { } s ? Session.SheetOpt.BoundFor(s.EditKey) : Array.Empty<IReadOnlyList<string>>();
        var bar = new AlignBar(new AlignHost
        {
            Keys = () => _view.Selected, Groups = () => _view.Groups!(), Units = _view.Units, Guard = Guard, Back = () => _view.Focus(), Say = t => _status.Text = t, Area = () => _view.Scene?.Sheet.Format.Area, Many = "detaje",
            Apply = (by, what) => { var keep = _view.Selected.ToList(); _view.MoveBlocks(by); _view.Select(keep); _status.Text = $"{what}. Ctrl+Z e kthen."; },
            Regroup = (g, say) => { if (Picked is not { } s) return; _undo.Add(Session.SheetOpt.Snapshot(s)); Session.SheetOpt.SetBound(s.EditKey, g); Session.SaveSheetOpt(); _view.InvalidateVisual(); _status.Text = say; },
        }, title: false) { MaxWidth = 250, Margin = new Thickness(0, 2, 0, 0) };
        _view.GroupAsked += on => Guard("GRUPI", () => { if (on) bar.Bind(); else bar.Loose(); }); return bar;
    }

    void PageCards()
    {
        _page.Children.Clear(); if (Picked is { Page: { } id } s && Find(id) is { } pg)
        {
            var (card, c, right) = Ui.Card("Fleta"); card.Margin = new Thickness(12, 12, 12, 10); right.Text = $"{s.Code} · {s.Content.BlockBoxes().Count} detaje"; _page.Children.Add(card); var tb = new TextBox { Width = 236, MinHeight = 25, Margin = new Thickness(4, 0, 4, 0), Padding = new Thickness(3, 2, 3, 2), TextWrapping = TextWrapping.Wrap, Text = pg.Title }; AutomationProperties.SetAutomationId(tb, "detFletaTitulli");
            void Go() { string t = tb.Text.Trim(); if (t == pg.Title || t.Length == 0) return; Remember(); Page(pg.Id).Title = t; Saved("Titulli i fletës u ndryshua."); } tb.LostKeyboardFocus += (_, _) => Guard("FLETA", Go); tb.PreviewKeyDown += (_, a) => { if (a.Key == Key.Enter) { a.Handled = true; Guard("FLETA", Go); } }; c.Children.Add(Ui.Row("Titulli", tb, null, 84));
            var chips = new WrapPanel { MaxWidth = 240, Margin = new Thickness(4, 0, 0, 0) }; foreach (var (text, name) in new (string, string?)[] { ("Auto", null), ("A3", "A3"), ("A2", "A2H"), ("A1", "A1"), ("A0", "A0") }) { bool on = (pg.Format ?? "") == (name ?? ""); var b = Small(text, on, "detFormati" + text, () => { Remember(); Page(pg.Id).Format = name; Session.SheetOpt.Unfreeze(pg.Id); Saved(name is null ? "Formatin e zgjedh programi: më e vogla që i mban detajet." : $"Fleta {text}: detajet u rreshtuan sërish."); }); chips.Children.Add(b); } c.Children.Add(Ui.Row("Formati", chips, null, 84));
            bool hand = Session.SheetOpt.Details.Any(d => d.Kind == K && d.Sheet == pg.Id && d.X is not null); var links = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) }; if (hand) links.Children.Add(Link("Rreshtoji vetë", "detRreshto", "Vendet me maus hiqen: detajet rreshtohen prapë dhe numrat ndjekin radhën.", () => { Remember(); Session.SheetOpt.Unfreeze(pg.Id); Saved("Detajet u rreshtuan vetë."); })); links.Children.Add(Link("Hiqe fletën", "detFletaHiq", "Hiqet fleta me detajet e saj; Ctrl+Z e kthen.", () => { Remember(); Session.SheetOpt.DropPage(pg.Id); Saved($"{s.Code} u hoq. Ctrl+Z e kthen."); })); c.Children.Add(links);
        }
        var (ready, body, _) = Ui.Card("Fletë gati me detaje"); if (_page.Children.Count == 0) ready.Margin = new Thickness(12, 12, 12, 10); _page.Children.Add(ready); if (Session.Project is not { } p) return; foreach (var set in DetailSheet.Ready)
        {
            if (set.Id == "germimi" && Session.SheetOpt.Plan is { Digs.Count: > 0 }) { DigRow(set, body); continue; }
            bool have = Session.SheetOpt.Pages.Any(q => q.Title == set.Title); var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) }; var b = Small(have ? "edhe një" : "shto", !have, "detGati_" + set.Id, () => Ready(set)); b.VerticalAlignment = VerticalAlignment.Center; b.MinWidth = 58; DockPanel.SetDock(b, Dock.Right); row.Children.Add(b); var t = new StackPanel(); t.Children.Add(Ui.T(set.Name, 12.5, true)); t.Children.Add(new TextBlock { Text = set.About, FontSize = 11, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap }); row.Children.Add(t); body.Children.Add(row);
        }
        var note = new TextBlock { Text = "Detajet mbeten të lidhura me projektin: kur ndryshon hekuri ose përmasa, ndryshon edhe detaji.", FontSize = 11.5, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) }; body.Children.Add(note);
    }
    /// <summary>Me gropa detajet e gërmimit dalin vetë: rreshti vetëm i hap, ose i kthen kur fleta është hequr.</summary>
    void DigRow(DetailSet set, StackPanel body)
    {
        bool off = Session.SheetOpt.Pages.Any(x => x.Id == DetailPage.Dig && x.Off); int at = _sheets.FindIndex(s => s.Page == DetailPage.Dig); var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
        var b = Small(off ? "ktheje" : "hap", off, "detGati_" + set.Id, () => { if (off) { Ready(set); return; } if (at < 0 || at == _at) return; _at = at; _view.Select(Array.Empty<string>()); Look(false); Side(); }); b.VerticalAlignment = VerticalAlignment.Center; b.MinWidth = 58; DockPanel.SetDock(b, Dock.Right); row.Children.Add(b);
        var t = new StackPanel(); t.Children.Add(Ui.T(set.Name, 12.5, true)); t.Children.Add(new TextBlock { Text = off ? "fleta është hequr nga K-GR" : $"{(at < 0 ? "" : _sheets[at].Code + ": ")}del vetë me gropën dhe ndjek mbrojtjen e saj", FontSize = 11, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap }); row.Children.Add(t); body.Children.Add(row);
    }
    /// <summary>Faqja; ajo e gërmimit hyn te zgjedhjet herën e parë që preket.</summary>
    static DetailPage? Find(string id) { var o = Session.SheetOpt; if (id == DetailPage.Dig && o.Pages.All(p => p.Id != id)) o.Settle(); return o.Pages.FirstOrDefault(p => p.Id == id); }
    DetailPage Page(string id) => Find(id)!;
    Button Small(string text, bool on, string id, Action go) { var b = new Button { BorderThickness = new Thickness(1), Content = text, Height = 24, Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(0, 0, 3, 3), FontSize = 12, Cursor = Cursors.Hand, Background = on ? Ui.B(Ui.Red) : Brushes.White, Foreground = on ? Brushes.White : Ui.B(Ui.Ink), BorderBrush = Ui.B(on ? Ui.Red : Ui.Line) }; AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Guard("DETAJET", go); return b; }
    Button Link(string text, string id, string tip, Action go) { var x = new Button { Content = text, ToolTip = tip, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.B(Ui.Red), Padding = new Thickness(0), FontSize = 12, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 18, 0) }; AutomationProperties.SetAutomationId(x, id); x.Click += (_, _) => Guard("DETAJET", go); return x; }

    // ================================================================= veprimet

    static string Name(PlacedDetail d) => string.IsNullOrWhiteSpace(d.Title) ? Session.SheetOpt.EntryOf(d.Detail)?.Name ?? d.Detail : d.Title!;
    void Remember() { _undo.Add(Session.SheetOpt.SnapshotDetails(K)); if (_undo.Count > 100) _undo.RemoveAt(0); }
    void Saved(string say, bool keep = false) { Session.SaveSheetOpt(); _status.Text = say; Build(keep); }

    void Undo()
    {
        if (_undo.Count == 0) { _status.Text = "Asnjë ndryshim i detajeve për t'u kthyer."; return; } var was = _undo[^1]; _undo.RemoveAt(_undo.Count - 1); Session.SheetOpt.Restore(was); Saved("U kthye ndryshimi i fundit i detajeve.", keep: true);
    }

    void Drop(DetailEntry e, Point screen)
    {
        // pa asnjë fletë: vendi i zbrazët i pamjes merr fletën e parë
        if (Picked is null) { var q = _view.PointFromScreen(screen); if (q.X >= 0 && q.Y >= 0 && q.X <= _view.ActualWidth && q.Y <= _view.ActualHeight) Add(e, null); return; }
        if (_drag.Drop(screen, out var top)) Add(e, top); else _status.Text = $"{e.Name}: lëshoje mbi fletë.";
    }

    void Add(DetailEntry e, P2? at)
    {
        Remember(); var opt = Session.SheetOpt; if (e.Own && _lib.Own.FirstOrDefault(o => o.Id == e.Id) is { } own) opt.Own.TryAdd(own.Id, own); string page = Picked is null ? opt.NewPage().Id : ""; var d = Picked is { } s ? opt.AddDetail(e.Id, s, at) : opt.AddDetail(e.Id, page);
        if (d is null) { _undo.RemoveAt(_undo.Count - 1); _status.Text = $"{e.Id}: ky detaj nuk njihet."; return; } _select = d.Name; Saved($"+ {e.Name} (Ctrl+Z e kthen).", keep: true); _view.Focus();
    }

    void Ready(DetailSet set)
    {
        if (Session.Project is not { } p) return; Remember(); var pg = DetailSheet.Add(set, p, Session.SheetOpt); _open = pg.Id; _view.Select(Array.Empty<string>()); Saved($"+ {set.Name}: {Session.SheetOpt.Details.Count(d => d.Sheet == pg.Id && d.Kind == K)} detaje me përmasat e projektit.");
    }

    void Moved(IReadOnlyDictionary<string, P2> moves)
    {
        if (Picked is not { } s || moves.Count == 0) return; Remember(); var away = Session.SheetOpt.MoveDetails(s, moves); string key = s.Owners.Count > 0 ? s.Owners[0] : s.Key; _open = key; _keep = true; string? sel = _view.Selected.Count == 1 ? _view.Selected[0] : null; _select = sel; Saved(away.Count == 1 ? $"U zhvendos; {Name(away[0])} mori vend tjetër vetë. Ctrl+Z i kthen." : away.Count > 1 ? $"U zhvendos; {away.Count} detaje morën vend tjetër vetë. Ctrl+Z i kthen." : moves.Count == 1 ? "Detaji u zhvendos; numrat ndjekin radhën. Ctrl+Z e kthen." : $"{moves.Count} detaje u zhvendosën bashkë. Ctrl+Z i kthen.", keep: true);
    }

    void Remove(IEnumerable<string> blocks)
    {
        var l = blocks.Select(b => Session.SheetOpt.DetailAt(b)).OfType<PlacedDetail>().ToList(); if (l.Count == 0) return; Remember(); foreach (var d in l) Session.SheetOpt.RemoveDetail(d); _view.Select(Array.Empty<string>()); Saved(l.Count == 1 ? $"{Name(l[0])}: u hoq nga fleta. Ctrl+Z e kthen." : $"{l.Count} detaje u hoqën. Ctrl+Z i kthen.", keep: true);
    }

    void Change(string what, Action<PlacedDetail> edit)
    {
        if (_panel.Detail is not { } at || Session.SheetOpt.Details.FirstOrDefault(d => d.Id == at.Id) is not { } d) return; Remember(); edit(d); _select = d.Name; Saved(what + ". Ctrl+Z e kthen.", keep: true);
    }

    /// <summary>Blloqet e zgjedhura të fletës bëhen një detaj i yti, për çdo projekt.</summary>
    void SaveOwn()
    {
        if (Picked is not { } s || _view.Selected.Count == 0) { _status.Text = "Zgjidh më parë te fleta detajin (ose disa, me Ctrl+klik) që do të ruash; te fletët e tjera (Trarët, Muret …) zgjidhen blloqet e tyre."; return; }
        if (OwnDetailSave.Ask(this, s, _view.Selected, _lib) is { } o) _status.Text = $"{o.Name}: u ruajt te \"Të miat\" dhe del te çdo projekt.";
    }
}
