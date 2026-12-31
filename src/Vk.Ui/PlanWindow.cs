using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Dritarja "Plani i strukturave": majtas katet, shtresat dhe ndryshimet; në mes plani (ose fleta K-SP, ose 3D) me mjetet e lëvizjes;
/// djathtas gjeometria, armimi, kontrolli dhe ndikimi i elementit. Modeli burim nuk preket: ndryshimet ruhen te vk_plani.json dhe shënimet
/// te vk_fletet.json. Paneli i djathtë është te PlanPanels.cs.
/// </summary>
public sealed partial class PlanWindow : Window
{
    static PlanWindow? _one;

    PlanSession _s = null!;
    PlanEditor _ed = null!;
    readonly PlanCanvas _cv = new(); readonly Grid _views = new();
    readonly Rebar3DView _v3 = new() { EmptyText = "3D…" };
    readonly SheetView _sv = new() { AllowMove = false, Placeholder = "duke ndërtuar fletën…" };

    // ---------------- koka, mesi
    readonly StackPanel _tabs = new() { Orientation = Orientation.Horizontal }, _lights = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
    readonly StackPanel _segs = new() { Orientation = Orientation.Horizontal }, _modes = new() { Orientation = Orientation.Horizontal };
    readonly TextBlock _title = Ui.T("", 13, true, null, new Thickness(10, 0, 0, 0)), _prompt = Ui.T("", 12.5, false, Ui.Sub, new Thickness(8, 0, 8, 0)), _busy = Ui.T("", 11, false, Ui.Orange, new Thickness(0, 0, 8, 0));
    readonly StackPanel _toggles = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 5, 0, 5) };
    readonly TextBlock _coords = new() { FontFamily = new FontFamily("Consolas"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0), Foreground = Ui.B(Ui.Ink) };
    // ---------------- majtas
    readonly TextBlock _leftHead = Ui.T("", 12, true, Color.FromRgb(51, 51, 51), new Thickness(16, 13, 8, 8));
    readonly TextBox _search = new() { Margin = new Thickness(12, 0, 12, 8), Padding = new Thickness(6, 5, 4, 5), ToolTip = "Ctrl+F; Enter hap të parin" };
    readonly TextBlock _searchHint = Ui.T("Kërko: K3, T9-2, S20, B/4…", 12, false, Ui.Grey, new Thickness(22, 0, 0, 8));
    readonly StackPanel _floors = new(), _changes = new();
    readonly Border _galleryBox = new() { BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 0, 1), Visibility = Visibility.Collapsed };
    readonly TextBlock _changesHead = Ui.T("", 12, true, Color.FromRgb(51, 51, 51), new Thickness(16, 10, 8, 4));
    readonly WrapPanel _layersBox = new() { Margin = new Thickness(16, 2, 8, 6) };
    readonly StackPanel _checkFoot = new() { Margin = new Thickness(12, 6, 12, 6) };
    // ---------------- poshtë
    readonly TextBlock _source = Ui.T("", 11, false, Ui.Sub, new Thickness(12, 0, 12, 0)), _status = Ui.T("", 11.5, false, Ui.Sub);
    readonly Button _save = Ui.Flat("Ruaj ndryshimet"), _out = Ui.Flat("Eksporto  ▾", primary: Host.Standalone), _design = Ui.Flat("Design → AutoCAD", primary: !Host.Standalone);

    string _seg = "Plani", _tab = "Gjeometria", _filter = "fail";
    bool _check, _closed, _own, _closeOk, _asking;
    PlanLayers _layers = PlanLayers.All;
    /// <summary>Fleta e fundit kishte vija të vizatuara me dorë.</summary>
    bool _printed;
    /// <summary>Kati i hapur: ndjek redaktorin edhe kur katet ndryshojnë emër, kuotë ose fshihen.</summary>
    Level _level => _ed?.Level ?? new();
    readonly DispatcherTimer _recheck = new() { Interval = TimeSpan.FromMilliseconds(600) }, _lightTimer = new() { Interval = TimeSpan.FromSeconds(2) };

    // ---------------- puna në sfond
    int _drawJob, _sheetJob, _jobs;
    bool _checking, _checkAgain;
    (VkProject P, List<ElementCheck> Checks)? _built; int _builtFor = -1;
    readonly Dictionary<string, (Status S, string Why)> _ck = new();
    List<ElSolid>? _solids; int _solidsFor = -1;

    Action? _afterClose;

    // ================================================================= hapja, mbyllja

    /// <summary>Hap (ose sjell përpara) dritaren; <paramref name="id"/> = elementi që zgjidhet.</summary>
    public static PlanWindow? Show(string? id = null)
    {
        if (Session.Project is null || Session.Source is null) return null;
        if (_one is null || _one._closed)
        {
            _one = new PlanWindow(); Shell.Place(_one); Shell.Track(_one);
            Host.ShowModeless(_one);
        }
        else
        {
            if (!_one.IsVisible) ((Window)_one).Show();
            if (_one.WindowState == WindowState.Minimized) _one.WindowState = WindowState.Normal;
            Shell.Place(_one); _one.Activate();
        }
        if (id is not null) _one.GoTo(id);
        return _one;
    }

    public static void CloseThen(Action then)
    {
        if (_one is not { _closed: false } w) { then(); return; }
        if (w._asking) { w.Activate(); return; }
        w._afterClose = then;
        w.Close();
    }

    /// <summary>Ndryshimet e planit që nuk janë ruajtur ende, për ruajtjen automatike; null = asnjë.</summary>
    public static PlanDraft? Draft() => _one is { _closed: false } w && w._s.Dirty ? new PlanDraft(w._s.File.Clone(), w._s.Notes.Clone()) : null;

    /// <summary>Hap planin me ndryshimet e paruajtura nga ruajtja automatike (mbeten të paruajtura; Ctrl+Z i heq).</summary>
    public static void Restore(PlanDraft d)
    {
        if (Show() is not { } w) return;
        w._s.Restore(d.File, d.Notes); w._ed.Refresh(true);
        w.GeometryChanged(); w.SaveState();
        w.Say("U rikthyen ndryshimet e paruajtura të planit: shikoji dhe shtyp \"Ruaj ndryshimet\".");
    }

    /// <summary>Ruan planin e hapur, kur ka ndryshime, dhe vazhdon.</summary>
    internal static void SaveAll(Action then) { if (_one is { _closed: false } w && w._s.Dirty) w.SaveThen(then); else then(); }

    internal static PlanWindow? Current => _one is { _closed: false } w ? w : null;
    internal bool Idle => _jobs == 0 && !_checking && !_recheck.IsEnabled;
    internal string StatusText => _status.Text;
    internal void Note(string s) => Say(s);
    internal PlanEditor Editor => _ed;
    internal PlanSession Plan => _s;
    internal void ShowSegment(string s) => Segment(s);
    internal void ShowCheck(bool on) => CheckMode(on);
    internal void ShowNotes(bool on) => NotesMode(on);

    PlanWindow()
    {
        Title = Host.Standalone ? $"{Host.Name} – Plani i strukturave" : "VAEKU – Plani i strukturave";
        Icon = Icons.Get(Icons.Plan, 32);
        Ui.Theme(this);
        Width = Math.Min(1760, SystemParameters.WorkArea.Width * 0.94); Height = Math.Min(1040, SystemParameters.WorkArea.Height * 0.92);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        if (SystemParameters.WorkArea.Width < 1500) WindowState = WindowState.Maximized;
        Background = Ui.B(Ui.Paper); FontFamily = new FontFamily("Segoe UI");
        System.Windows.Automation.AutomationProperties.SetAutomationId(_status, "gjendja");
        System.Windows.Automation.AutomationProperties.SetAutomationId(_coords, "koordinatat");
        System.Windows.Automation.AutomationProperties.SetAutomationId(_search, "kerko");

        var root = new Grid();
        foreach (var h in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) root.RowDefinitions.Add(new RowDefinition { Height = h });
        void Put(UIElement e, int r) { Grid.SetRow(e, r); root.Children.Add(e); }
        Put(Shell.Header(_tabs, _lights), 0); Put(StepsBand(), 1); Put(RibbonBand(), 2); Put(Body(), 3); Put(Bottom(), 4);
        Content = root;

        _cv.MenuAsked += e => Guard("MENUJA", () => Menu(e));
        _cv.Opened += e => Guard("HAP", () => OpenRebar(e));
        _cv.NoteGroups = () => _s.Notes.Bound; _cv.NotePicked += () => Guard("SHËNIMI", () => { RefreshRight(); Prompt(); });
        _cv.NotesMoved += (l, v) => Guard("SHËNIMI", () => MoveNotes(l, v));
        _cv.NotesTurned += (l, a) => Guard("SHËNIMI", () => TurnNotes(l, a));
        _cv.AxisPicked += () => Guard("AKSI", () => { RefreshRight(); Prompt(); });
        _cv.AxisPulled += (l, by) => Guard("AKSI", () => PullAxes(l, by));
        _cv.AxisHead += (m, b, on) => Guard("AKSI", () => EditAxes(new[] { m.Key }, e => { if (b) e.HeadB = on; else e.HeadA = on; }));
        _cv.TextOpened += n => Guard("SHKRIMI", () => EditText(n));
        _cv.PartMoved += (k, v) => Guard("FLETA", () => PartMoved(k, v)); _cv.OtherPicked += f => Guard("FLETA", () => OtherPlan(f)); _cv.CropChanged += () => Guard("PRERJA", () => { RefreshRight(); Prompt(); }); _sheetWait.Tick += (_, _) => DrawWholeSheet();
        _cv.TextPointed += (n, q) => Guard("SHKRIMI", () => _ed.PointText(n, q, _cv.Tol * 0.4));
        // klik jashtë kutisë së shkrimit: mbaron shkrimin, nuk vendos një tjetër
        _cv.PreviewMouseDown += (_, e) => { if (_tbox is null) return; e.Handled = true; Guard("SHKRIMI", () => CloseText(true)); _cv.Focus(); };
        _cv.AddHandler(MouseWheelEvent, new MouseWheelEventHandler((_, _) => PlaceText()), true); _views.SizeChanged += (_, _) => PlaceText();
        _cv.Moved += Coords;
        _v3.Picked += (id, right) => Guard("3D", () => Pick3D(id, right));
        _recheck.Tick += (_, _) => { _recheck.Stop(); Recheck(); };
        _lightTimer.Tick += (_, _) => Shell.FillLights(_lights);
        PreviewKeyDown += OnKeys;
        PreviewTextInput += (_, e) => { if ((_seg == "Plani" || OnSheet || OnPo) && !_cv.NotesMode && !_cropping && Keyboard.FocusedElement is not TextBox && e.Text.Length == 1 && (_ed.Tool == PlanTool.Found && e.Text[0] is '+' or '-' or '=' && FoundKey(e.Text[0]) || _ed.Type(e.Text[0]))) { _cv.Focus(); e.Handled = true; } };
        Attach(true);
        Loaded += (_, _) => { Shell.FillLights(_lights); _lightTimer.Start(); _cv.Focus(); };
        Session.RulesChanged += Outside; Session.FitChanged += FitOutside;
        Closing += OnClosing;
        Closed += (_, _) =>
        {
            _closed = true; _lightTimer.Stop(); _recheck.Stop(); _sheetWait.Stop(); Session.RulesChanged -= Outside; Session.FitChanged -= FitOutside; _fitCard?.Stop();
            if (_afterClose is { } go) { _afterClose = null; Dispatcher.BeginInvoke(go); }
        };
    }

    void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_sending && !Host.Ending) { e.Cancel = true; _afterClose = null; Say("Modeli po dërgohet te MIDAS: prit të mbarojë, ose shtyp \"Ndale\"."); return; }
        if (_closeOk || !_s.Dirty || Host.Ending) return;
        MessageBoxResult r; _asking = true;
        int steps = _s.File.Steps().Count; string what = steps == 0 ? "Ndryshimet e fletës (shkalla, kuotat, etiketat)" : $"Ndryshimet e planit ({steps} gjithsej)";
        try { r = MessageBox.Show(this, $"{what} nuk janë ruajtur. T'i ruaj para mbylljes?", "VAEKU", MessageBoxButton.YesNoCancel, MessageBoxImage.Question); }
        finally { _asking = false; }
        if (r == MessageBoxResult.No) return;
        e.Cancel = true;
        if (r == MessageBoxResult.Cancel) { _afterClose = null; return; }
        SaveThen(() => { _closeOk = true; Close(); });
    }

    /// <summary>Projekt ose rregulla të reja nga jashtë (ngjarja vjen edhe nga fijet e sfondit).</summary>
    void Outside() => Dispatcher.BeginInvoke(() =>
    {
        if (_own || _closed) return;
        Guard("RIFRESKIMI", () =>
        {
            if (Session.Source is null) return;
            if (!ReferenceEquals(Session.Source, _s.Source)) { Attach(true); return; }
            // plani u ndryshua nga jashtë (Claude): merret ai i ri, që ruajtja këtu të mos e kthejë mbrapsht
            if (!_s.Dirty && Stamp(Session.Plan) != Stamp(_s.File)) { var at = _level.Name; Attach(false); if (_s.Live.Levels.FirstOrDefault(l => l.Name == at) is { } l0) OpenLevel(l0, false); return; }
            _s.Use(Session.Rules, Session.Manual); _ed.Refresh(true);
            _builtFor = _s.Dirty ? -1 : _s.Version; if (!_s.Dirty) TakeSession();
            Redraw(false); FillLeft(); RefreshRight(); if (_builtFor < 0) _recheck.Start(); if (_stage > 0) { FillGallery(); Struct(); } NewCenters(false);
        });
    });

    /// <summary>Skedat ndjekin modelin e gjallë: kolona ose themeli i parë i vizatuar e ndez skedën e vet menjëherë.</summary>
    string _tabsFor = "";
    void TabsRow(bool changed = true)
    {
        string now = string.Join(",", Shell.Tabs.Select(t => t.Kind).Where(k => Shell.Has(k) || Shell.Has(k, _s.Live)));
        if (!changed && now == _tabsFor) return;
        _tabsFor = now; Shell.FillTabs(_tabs, Components.Plan, k => Guard("HAP", () => OpenTab(k)), _s.Live);
    }

    /// <summary>Lloji që ekziston vetëm te ndryshimet e paruajtura: ruhen më parë, si te klikimi dyfish mbi elementin.</summary>
    void OpenTab(string kind) { if (_s.Dirty && !Shell.Has(kind)) SaveThen(() => { if (Shell.Has(kind)) Shell.Open(kind); }); else Shell.Open(kind); }

    static string Stamp(PlanFile f) => System.Text.Json.JsonSerializer.Serialize(f, VkJson.Options);

    /// <summary>Merr projektin e sesionit: gjeometria burim me ndryshimet e ruajtura.</summary>
    void Attach(bool fit)
    {
        lock (Session.Gate)
        {
            _s = new PlanSession(Session.Source!, Session.Plan, Session.SheetOpt.Plan, Session.Rules, Session.Manual) { Under = Session.Under };
            _built = null;
        }
        var fl = _s.Floors();
        var start = fl.FirstOrDefault(f => !f.Lowest && f.Beams.Count > 0) ?? fl.LastOrDefault();
        var old = _ed;
        _ed = new PlanEditor(_s, start?.Levels[0] ?? _s.Live.Levels.FirstOrDefault(l => _s.Live.Levels.Any(o => o.Tip == l.Name)) ?? _s.Live.Levels.FirstOrDefault() ?? new Level());     // projekti bosh hapet te kati tip
        if (old is not null) { _ed.Ortho = old.Ortho; _ed.SnapOn = old.SnapOn; _ed.Polar = old.Polar; _ed.TrackOn = old.TrackOn; _ed.StepOn = old.StepOn; _ed.Modes = old.Modes; }
        else _ed.Ortho = true;
        _ed.Changed += () => { Prompt(); Hear(); if (OnPo) { LivePo(); return; } LiveRight(); LiveCenters(); }; _ed.CutsChanged += CutsChanged; _ckWait.Tick += (_, _) => Guard("KONTROLLI", FillChecks);
        _ed.Applied += GeometryChanged; _ed.Aside = (work, then) => System.Threading.Tasks.Task.Run(() => { try { lock (Session.Gate) work(); } catch (Exception x) { VkLog.Write("GROPA", x); } Dispatcher.BeginInvoke(() => Guard("GROPA", () => { then(); _cv.InvalidateVisual(); FillPit(); if (!_ckWait.IsEnabled) _ckWait.Start(); })); });
        _ed.OpeningAsked += AskOpening;
        _ed.LinesChanged += () => Guard("VIJA", () => { bool sheet = _s.Notes.Lines.Any(l => l.Print) || _printed; _printed = _s.Notes.Lines.Any(l => l.Print); if (sheet) NotesChanged(); else { FillChanges(); RefreshRight(); } _cv.InvalidateVisual(); Say(_ed.Message); });
        _ed.TextAsked += t => Guard("SHKRIMI", () => OpenText(t, null)); _ed.TextsChanged += () => Guard("SHKRIMI", TextsChanged); _ed.DimsChanged += () => Guard("KUOTA", DimsChanged);
        _ed.DigsChanged += DigsChanged; _digs.Clear(); _digWas = false; _poSolids = null; _poNames = null; _poModel = null; _poDesigns = null; _poShows = ""; _poSeen = ""; _poSheet = null; _poParts = null; if (OnPo) _ed.CutsMode = true; _baseSheets = new(); _baseScenes.Clear(); _baseFor = ""; _baseUndo.Clear(); if (OnBase) { _base = ""; BaseLeft(); SyncSheet(); }
        _cv.Attach(_ed);
        TakeSession();
        TabsRow();
        _source.Text = $"Burimi: {(NewProject.Is(Session.Source) ? "i vizatuar te programi" : Session.MidasRaw is not null && Session.RevitJson is not null ? "Revit + MIDAS" : Session.MidasRaw is not null ? "MIDAS" : Session.RevitJson is not null ? "Revit (vk_cad.json)" : "demo")} · {ConcreteClass.All(_s.Live)}, {_s.Live.Info.Steel}, {(Session.Rules.Class == Ductility.DCH ? "DCH" : "DCM")}";
        Segs(); ToolsRow(); Toggles(); LayersRow(); FillLeft(); RefreshRight(); Prompt(); Redraw(fit); RedrawDig(); NewCenters(true);
        // "34 nga 34 ndryshime" nuk është vërejtje
        if (_s.Log.Where(l => !System.Text.RegularExpressions.Regex.IsMatch(l, @": (\d+) nga \1 ndryshime")).Take(2).ToList() is { Count: > 0 } warn) Say("Kujdes: " + string.Join(" · ", warn));
    }

    /// <summary>Kontrolli i projektit të ruajtur vlen edhe këtu derisa të ndryshojë gjeometria.</summary>
    void TakeSession() { lock (Session.Gate) SetBuilt((Session.Project!, Session.Checks), _s.Version); }

    void SetBuilt((VkProject, List<ElementCheck>) b, int version)
    {
        _built = b; _builtFor = version; _ed.Detailed = b.Item1; _ck.Clear(); _worst.Clear(); if (_ed.Tool == PlanTool.Found) { _cv.InvalidateVisual(); FillChecks(); }
        static int Rank(Status s) => s switch { Status.Fail => 2, Status.NoRebar => 1, _ => 0 };
        foreach (var c in b.Item2)
        {
            var bad = c.Lines.FirstOrDefault(l => !l.Ok); string why = c.Status == Status.NoRebar ? "pa armim" : bad is null ? "" : $"{bad.Name}: {bad.Value}{(bad.Limit.Length > 0 ? $" ({bad.Limit})" : "")}";
            foreach (var id in c.Ids) if (!_ck.TryGetValue(id, out var o) || Rank(c.Status) > Rank(o.S)) _ck[id] = (c.Status, why);
            foreach (var id in c.Ids) if (!_worst.TryGetValue(id, out var o) || Rank(c.Status) > Rank(o.Status) || Rank(c.Status) == Rank(o.Status) && c.Shown.U > o.Shown.U) _worst[id] = c;
        }
        if (_check) _cv.SetCheck(_ck); if (_stage == 6) ResultsNew(); if (OnPo) DrawPo(); if (_seg == "Fleta") DrawBase(true);
        TakeMarks(b.Item1, version);
    }

    /// <summary>
    /// Emrat e planit janë ata të fletëve K-K, K-B dhe K-M: ndarja K1, K3 varet edhe nga hekuri, prandaj dihet vetëm pasi modeli armohet. Deri atëherë
    /// plani numëron sipas përmasave.
    /// </summary>
    async void TakeMarks(VkProject armed, int version)
    {
        try
        {
            var s = _s; var r = _s.Rules; var m = await Task.Run(() => { lock (Session.Gate) return PlanSession.MarksOf(armed, r); });
            if (_closed || s != _s || version != _s.Version || !_s.UseMarks(m)) return;
            _ed.Refresh(true); Redraw(false); FillLeft(); if (_stage == 6) ResultsNew(); else RefreshRight(); if (_seg == "Fleta") Sheet(true);
        }
        catch (Exception ex) { VkLog.Write("PLANI-MARKAT", ex); }
    }

    void Guard(string what, Action a)
    {
        try { a(); }
        catch (Exception ex) { VkLog.Write("PLANI-" + what, ex); Say("GABIM: " + ex.GetBaseException().Message + $" (detajet te {VkLog.PathText})"); }
    }

    void Say(string s) { _status.Text = s; _status.Foreground = Ui.B(Ui.Sub); }

    /// <summary>Çfarë thotë mjeti (pse nuk u vendos, çfarë pritet): te rreshti poshtë, derisa mjeti ta heqë.</summary>
    string _heard = "";
    void Hear()
    {
        if (_ed.Message == _heard) return; string was = _heard; _heard = _ed.Message;
        if (_heard.Length > 0) { Say(_heard); _status.Foreground = Ui.B(_heard.StartsWith("Nuk ") || _heard.Contains("nuk lexohet") ? Ui.Red : Ui.Ink); } else if (_status.Text == was) Say("");
    }

    // ================================================================= puna në sfond

    void Busy() => _busy.Text = _checking ? "duke armuar dhe kontrolluar…" : _jobs > 0 ? "duke vizatuar…" : "";

    /// <summary>Vizaton planin e katit në sfond; rezultati i vjetër hidhet kur ka një më të ri.</summary>
    string _viewFor = "";
    /// <summary>Akset dhe ngarkesat kanë pamjen e tyre: pa shënimet që do t'i mbulonin.</summary>
    string ViewFor() => _ed.Tool switch { PlanTool.Axis => "akset", PlanTool.Load => "ngarkesat", _ => "" };
    async void Redraw(bool fit)
    {
        if (OnSheet) { _viewFor = ViewFor(); DrawSheet(); return; }
        int job = ++_drawJob; _jobs++; Busy();
        try
        {
            var (live, fl, notes, r, layers) = (_s.Live, _ed.Floor, _s.Notes.Clone(), _s.Rules.For(_s.Live.Info), _layers);
            double w = _cv.MinW; if (_ed.DigsShown) notes.Off.Add(PlanNotes.Outer);     // vendin rreth objektit e merr gropa
            _viewFor = ViewFor(); bool loads = _viewFor == "ngarkesat"; if (loads) foreach (var (k, _, _) in PlanNotes.Classes) if (k is not (PlanNotes.Axis or PlanNotes.Title)) notes.Off.Add(k);     // fushat me ngjyrë dhe vlerat e tyre i vizaton mjeti
            if (_viewFor == "akset") { notes.Off.Add(PlanNotes.Outer); notes.Off.Add(PlanNotes.Axis); notes.Off.Add(PlanNotes.Title); }   // rrathët dhe hapësirat i vizaton mjeti, me madhësi ekrani
            var res = await Task.Run(() =>
            {
                if (fl is null) return (Items: new List<Prim>(), Pick: new PlanNotePick(Array.Empty<Prim>()), G: (DrawingGroup?)null, Ax: new AxisPick(Array.Empty<AxisMark>()));
                var d = PlanSheet.View(live.Scope(fl.Tower), fl, 100, r, null, out _, notes: notes);
                var items = layers == PlanLayers.All ? d.Items : d.Items.Where(p => (PlanLayer.Of(p) & layers) != 0).ToList();
                if (loads) items = items.Where(p => p.Layer is not (Layers.PlanBlock or Layers.PlanSlab or Layers.PlanSlabOther)).ToList();
                return (Items: items, Pick: new PlanNotePick(items, d.Notes, notes), G: (DrawingGroup?)SheetPainter.Build(items, w), Ax: new AxisPick(d.Axes));
            });
            if (job != _drawJob || _closed) return;
            if (OnSheet) return; if (!BackToPlan(res.Items, res.Pick, res.G, w, res.Ax)) _cv.Show(res.Items, res.Pick, res.G, w, fit, res.Ax); if (_pickAfter is { } pa) { _pickAfter = null; _cv.PickNotes(pa); }
            if (_cv.NotesMode || _cv.AxisSel.Count > 0 || _cv.Notes.Count > 0) RefreshRight();
        }
        catch (Exception ex) { VkLog.Write("PLANI", ex); Say("GABIM te plani: " + ex.GetBaseException().Message); }
        finally { _jobs--; Busy(); }
    }

    /// <summary>Armon dhe kontrollon projektin me ndryshimet e paruajtura (pas 0.6 s qetësi). Një herë njëkohësisht.</summary>
    async void Recheck()
    {
        if (_closed) return;
        if (_checking) { _checkAgain = true; return; }
        _checking = true; Busy();
        try
        {
            int v = _s.Version; var s = _s; var (src, file, r) = (_s.Source, _s.File.Clone(), _s.Rules); var man = _s.ManualFor(file);
            var b = await Task.Run(() => PlanSession.Build(src, file, r, man));
            if (_closed || v != _s.Version || s != _s) { _checkAgain = true; return; }
            SetBuilt((b.P, b.Checks), v);
            FillLeft(); RefreshRight();
        }
        catch (Exception ex) { VkLog.Write("PLANI-KONTROLLI", ex); Say("GABIM te armimi: " + ex.GetBaseException().Message); }
        finally { _checking = false; Busy(); if (_checkAgain) { _checkAgain = false; if (!_closed) Recheck(); } }
    }

    /// <summary>Fleta e hapur: K-SP e katit te e njëjta pamje ku punohet, ose një fletë e bazës (K-KP, K-GR).</summary>
    void Sheet(bool keep)
    {
        SyncSheet(); if (OnSheet) { if (!keep) _pageSeen = ""; DrawSheet(); }
        DrawBase(keep);
    }

    int _job3;
    async void Draw3D()
    {
        if (_stage == 6) { DrawResults(); return; } if (_stage > 0 && _look != "Fizik") { DrawModel(); return; }
        int job = ++_job3; _jobs++; Busy();
        try
        {
            int v = _s.Version; var live = _s.Live; var r = _s.Rules.For(live.Info); var have = _solidsFor == v ? _solids : null; var layers = _layers;
            var sel = _ed.Sel.ToHashSet(); var here = _ed.Lv.Els.Where(e => !e.Below).Select(e => e.Id).ToHashSet(); var ck = _check ? new Dictionary<string, (Status, string)>(_ck) : null;
            var res = await Task.Run(() =>
            {
                var so = have ?? Solids.Of(live, r);
                bool Vis(ElSolid s) => s.E.Cat switch { Cat.Column or Cat.Wall => (layers & PlanLayers.Columns) != 0, Cat.Beam => (layers & PlanLayers.Beams) != 0, _ => (layers & PlanLayers.Slabs) != 0 };
                return (so, m: Building3D.Build(so, Vis, sel, here, ck));
            });
            if (_closed) return;
            _solids = res.so; _solidsFor = v;
            if (job != _job3) return;
            _v3.Parts = res.m?.Parts;
            _v3.Show(res.m?.Group, res.m?.Bounds ?? Rect3D.Empty, res.m?.Focus ?? Rect3D.Empty); if (_stage > 0 && _sm is { } sm) Marks(sm, Building3D.FrameOf(res.so.Select(s => s.E))); else _v3.SetMarks(Array.Empty<Rebar3DView.Mark>());
            Say($"3D: {res.so.Count} elemente, {Num.F(res.so.Sum(s => s.Volume) / 1e9, "0.0")} m³ beton · e majta rrotullon, rrota zmadhon, e djathta lëviz · klik = zgjidh, klik dyfish = kati / gjithë godina");
        }
        catch (Exception ex) { VkLog.Write("PLANI-3D", ex); Say("GABIM te 3D: " + ex.GetBaseException().Message); }
        finally { _jobs--; Busy(); }
    }

    void Pick3D(string? id, bool right)
    {
        if (id is null) { _ed.Select(Array.Empty<string>()); Draw3D(); RefreshRight(); return; }
        id = _s.Home(id); if (_ed.Lv.Get(id) is null || _ed.Lv.Get(id)!.Below) OpenLevelOf(id);
        if (!_ed.SelectStair(id)) _ed.Select(new[] { id }); RefreshRight(); Draw3D();
        if (right && _ed.Lv.Get(id) is { } e) Menu(e);
    }

    // ================================================================= ndryshimet

    void GeometryChanged() => Guard("NDRYSHIMI", () =>
    {
        _solids = null; if (!OnSheet) _codes.Clear(); Redraw(_ed.Tool == PlanTool.Axis && _cv.Whole); RedrawDig(); if (_seg == "3D") Draw3D(); if (_seg == "Fleta" && !OnSheet) Sheet(true); if (OnPo) DrawPo();
        FillLeft(); if (_stage > 0) Struct(); if (_viewFor == "ngarkesat" || _stage == 0 && _galKind != Rib()) FillGallery(); RefreshRight(); StepsRow(); TabsRow(false); StripRow(); Prompt(); _recheck.Stop(); _recheck.Start(); LiveCenters();
        string warn = _ed.Last?.Effects.FirstOrDefault(x => x.Impact == Impact.Bad) is { } b ? $"  ⚠ {b.Name} {b.What} {b.Value}" : "";
        Say(_ed.Message + warn);
    });

    void NotesChanged() { Redraw(false); if (_seg == "Fleta" && !OnSheet) Sheet(true); if (OnPo) DrawPo(); FillChanges(); RefreshRight(); SaveState(); }

    void Undo() { if (BaseBack()) return; int v = _s.Version; _ed.Undo(); if (v == _s.Version) NotesChanged(); }
    void Redo() { int v = _s.Version; _ed.Redo(); if (v == _s.Version) NotesChanged(); }

    void SaveState() { _save.IsEnabled = _s.Dirty; _save.Foreground = Ui.B(_s.Dirty ? Ui.Red : Ui.Ink); _save.BorderBrush = Ui.B(_s.Dirty ? Ui.Red : Ui.Line); }

    /// <summary>Ruan: armon projektin me ndryshimet (kur s'është bërë tashmë) dhe ua jep dritareve të tjera.</summary>
    async void SaveThen(Action? then)
    {
        if (!_s.Dirty) { Say("Asgjë për të ruajtur."); then?.Invoke(); return; }
        _jobs++; IsEnabled = false; Say("duke ruajtur…"); bool away = false;
        try
        {
            var file = _s.File.Clone(); var notes = _s.Notes.Clone(); var man = _s.ManualFor(file); int v = _s.Version;
            if (_builtFor != v || _built is null)
            {
                var (src, r) = (_s.Source, _s.Rules);
                var b = await Task.Run(() => PlanSession.Build(src, file, r, man));
                SetBuilt((b.P, b.Checks), v);
            }
            _own = true;
            try { Session.ApplyPlan(file, notes, man, _built); } finally { _own = false; }
            _s.Saved();
            var failed = Host.SaveDoc is { } doc ? await Task.Run(doc) : null;
            ComponentWindow.RefreshAll();
            TabsRow(); StepsRow();     // projekti i nisur bosh tani ka kolona, trarë, soleta
            FillLeft(); RefreshRight();
            int done = file.Steps().Count; string many = done == 1 ? "1 ndryshim" : $"{done} ndryshime";
            Say(failed is not null ? $"U {(done == 1 ? "ruajt" : "ruajtën")} {many} në projekt, por jo te skedari: {failed}"
                : $"U ruajt {Session.SavedTo(PlanFile.FileName)}: {many}. Kolonat, muret dhe fletët e marrin modelin e ri.");
            IsEnabled = true;
            if (then is not null) { _cv.Focus(); then(); away = true; }    // dritarja që hap vazhdimi mbetet përpara
        }
        catch (Exception ex) { VkLog.Write("PLANI-RUAJTJA", ex); _afterClose = null; Say("GABIM: nuk u ruajt – " + ex.GetBaseException().Message); }
        finally { IsEnabled = true; _jobs--; Busy(); if (!away) _cv.Focus(); }
    }

    // ================================================================= tastiera

    void OnKeys(object? sender, KeyEventArgs e)
    {
        var k = e.Key == Key.System ? e.SystemKey : e.Key; bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0, shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        bool text = Keyboard.FocusedElement is TextBox;
        void Did() => e.Handled = true;
        Guard("TASTI", () =>
        {
            if (Shell.FileKey(this, e, _s.Dirty)) return;
            if (ctrl && k == Key.S) { SaveThen(null); Did(); return; }
            if (ctrl && k == Key.F) { _search.Focus(); _search.SelectAll(); Did(); return; }
            switch (k)
            {
                case Key.F3: _ed.SnapOn = !_ed.SnapOn; Toggled(); Did(); return;
                case Key.F8: _ed.Ortho = !_ed.Ortho; if (_ed.Ortho) _ed.Polar = false; Toggled(); Did(); return;
                case Key.F9: _ed.StepOn = !_ed.StepOn; Toggled(); Did(); return;
                case Key.F10: _ed.Polar = !_ed.Polar; if (_ed.Polar) _ed.Ortho = false; Toggled(); Did(); return;
                case Key.F11: _ed.TrackOn = !_ed.TrackOn; Toggled(); Did(); return;
                case Key.F12: _cv.Dyn = !_cv.Dyn; Toggled(); Did(); return;
            }
            if (text || Keyboard.FocusedElement is ComboBoxItem or ComboBox { IsDropDownOpen: true }) return;   // në kutitë dhe listat e panelit tastet janë të tyret
            if (ctrl && k == Key.Z) { Undo(); Did(); return; }
            if (ctrl && k == Key.Y) { Redo(); Did(); return; }
            if (_cropping) { if (k == Key.Enter) EndCrop(true); else if (k == Key.Escape) EndCrop(false); else return; Did(); return; }
            if (OnPo && (_po.IsKeyboardFocusWithin || _po.Boxing)) { if (k == Key.Escape && _po.Boxing) { _po.Boxing = false; Did(); } return; }     // blloqet e fletës i merr vetë ajo
            if (_seg != "Plani" && !OnSheet && !OnPo) return;
            if (ctrl && k == Key.G && _cv.Notes.Count > 0) { Guard("GRUPI", () => GroupNotes(!shift)); Did(); return; }
            if (_cv.NotesMode) { if (NoteKey(k, shift)) Did(); return; }
            if (TextKey(k, shift, ctrl)) { Did(); return; }
            string? name = k switch { Key.Enter => "Enter", Key.Escape => "Escape", Key.Tab => "Tab", Key.Back => "Back", Key.Delete => "Delete", _ => null };
            if (k == Key.Space && _ed.Busy) name = "Enter";
            if (_ed.Tool == PlanTool.Select && !_ed.Busy && _cv.AxisSel.Count > 0 && name is "Escape" or "Delete") { if (name == "Escape") _cv.PickAxes(Array.Empty<string>()); else Say("Aksi fshihet te hapi 1 (Akset dhe katet); këtu ndryshojnë vetëm skajet dhe treguesit."); Did(); return; }
            if (name is not null) { bool was = _ed.Tool != PlanTool.Select || _ed.Busy; if (_ed.Key(name)) { Did(); ToolsRow(); RefreshRight(); } else if (name == "Tab" && was) Did(); return; }
            if (OnSheet) return;     // te fleta: vetëm kuotat, shkrimet dhe etiketat; elementet ndryshohen te "Plani"
            (int X, int Y)? n = k switch { Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, 1), Key.Down => (0, -1), _ => null };
            if (n is { } a) { _ed.Nudge(a.X, a.Y, shift); Did(); return; }
            if (OnPo) return;
            if (ctrl && k == Key.C) { Tool(PlanTool.Copy); Did(); return; }
            if (ctrl && k == Key.G) { if (shift) UngroupWalls(); else GroupWalls(); Did(); return; }
            if (ctrl && k == Key.A) { _ed.SetTool(PlanTool.Select); SelectAll(); Did(); return; }
            if (ctrl || (Keyboard.Modifiers & ModifierKeys.Alt) != 0) return;
            if (k == Key.K && _ed.Tool == PlanTool.Load) { _ed.SpreadLoads(); Say(_ed.Message); Did(); return; }
            if (_ed.Tool == PlanTool.Found && k is Key.R or Key.B && FoundKey(k == Key.R ? 'R' : 'B')) { Did(); return; }
            PlanTool? t = k switch { Key.M => PlanTool.Move, Key.C => PlanTool.Copy, Key.S => PlanTool.Stretch, Key.R => PlanTool.Rotate, Key.P => PlanTool.Mirror, Key.V => PlanTool.Array, _ => null };
            if (t is { } tt) { Tool(tt); Did(); }
        });
    }

    bool NoteKey(Key k, bool shift)
    {
        if (k == Key.Escape) { if (_cv.Note is not null) _cv.PickNote(null); else if (OnSheet) return false; else NotesMode(false); return true; }
        if (_cv.Note is null) return false;
        var l = _cv.Notes.ToList(); double s = shift ? 5 : 1;
        P2? v = k switch { Key.Left => new P2(-s, 0), Key.Right => new P2(s, 0), Key.Up => new P2(0, s), Key.Down => new P2(0, -s), _ => null };
        if (v is { } d) { MoveNotes(l, d); return true; }
        if (k == Key.R && _cv.Pick.CanTurn(l[0])) { TurnNotes(l, _cv.Pick.Pose(l[0]).Rot > 45 ? 0 : 90); return true; }
        if (k == Key.Delete)
        {
            if (!shift && DropOneDim()) return true;
            _s.EditNotes(x => { foreach (var n in l) x.Edit(n, y => y.Off = true); }); NotesChanged();
            Say(l.All(n => PlanNotes.ClassOf(n) == PlanNotes.Mine) ? (l.Count > 1 ? $"{l.Count} kuota u fshinë" : "Kuota u fshi") + " (Ctrl+Z e kthen)." : l.All(n => PlanNotes.ClassOf(n) == PlanNotes.Own) ? l.Count > 1 ? $"{l.Count} shkrime u fshinë (Ctrl+Z i kthen)." : "Shkrimi u fshi (Ctrl+Z e kthen)." : l.Count > 1 ? $"{l.Count} shënime u fikën (kthehen me Ctrl+Z ose te paneli)." : $"{PlanNotes.Name(PlanNotes.ClassOf(l[0]))}: shënimi u fik (kthehet me Ctrl+Z ose te paneli)."); return true;
        }
        return false;
    }

    /// <summary>Lëviz shënimet bashkë (një Ctrl+Z); rreshti i kuotave ndalet te skaji i elementit që mat.</summary>
    void MoveNotes(IReadOnlyList<string> l, P2 v)
    {
        var info = _cv.Pick.Info; (int Moved, int Stopped) r = default;
        // vetëm kuota: lëvizja përgjatë vijës së saj nuk bën asgjë
        if (l.All(n => info.TryGetValue(n, out var i) && i.N is { } nr && Math.Abs(v.Dot(nr)) < 0.05)) { Say("Kuota lëviz vetëm paralel me veten."); return; }
        var probe = _s.Notes.Clone(); r = probe.MoveAll(l, info, v);
        if (r.Moved > 0) { _s.EditNotes(x => x.MoveAll(l, info, v)); NotesChanged(); }
        if (r.Stopped > 0) Say("Kuota është te skaji i elementit që mat: nuk del jashtë tij.");
    }

    void TurnNotes(IReadOnlyList<string> l, double deg)
    {
        var turn = l.Where(_cv.Pick.CanTurn).ToList(); if (turn.Count == 0) { Say("Rreshti i kuotave nuk rrotullohet: ndjek elementin që mat."); return; }
        _s.EditNotes(x => { foreach (var n in turn) x.Edit(n, y => y.Angle = _cv.Pick.AngleFor(n, deg)); }); NotesChanged();
        Say($"{(turn.Count > 1 ? $"{turn.Count} etiketa" : "Etiketa")}: {Num.F(deg, "0.#")}°");
    }

    /// <summary>Etiketa sipas drejtimit të elementit të vet (trau, muri, soleta e pjerrët).</summary>
    void AlongElement(IReadOnlyList<string> l)
    {
        var go = l.Where(n => _cv.Pick.CanTurn(n) && _cv.Pick.Info.TryGetValue(n, out var i) && i.Dir is not null).ToList();
        if (go.Count == 0) { Say("Ky shënim nuk ka drejtim elementi."); return; }
        _s.EditNotes(x => { foreach (var n in go) { var d = _cv.Pick.Info[n].Dir!.Value; x.Edit(n, y => y.Angle = _cv.Pick.AngleFor(n, PlanNotePick.Upright(Math.Atan2(d.Y, d.X) * 180 / Math.PI))); } }); NotesChanged();
    }

    /// <summary>Etiketat në qendër të elementit të tyre: rombi në qendër të panelit të soletës.</summary>
    void ToMiddle(IReadOnlyList<string> l, bool on = true)
    {
        int n = 0; _s.EditNotes(x => n = x.ToMiddle(l, _cv.Pick.Info, on)); NotesChanged();
        Say(n == 0 ? "Ky shënim nuk ka qendër elementi." : on ? $"{n} {(n == 1 ? "etiketë" : "etiketa")} në qendër të elementit." : $"{n} etiketa te vendi i programit.");
    }

    /// <summary>Rreshtimi i etiketave dhe i kuotave (<see cref="AlignBar"/>): këndi dhe masat janë ato të letrës.</summary>
    AlignBar? _noteAlign; AlignBar NoteAlignBar => _noteAlign ??= new AlignBar(new AlignHost
    {
        Keys = () => _cv.Notes, Groups = () => _s.Notes.Bound ?? new(), Guard = Guard, Back = () => _cv.Focus(), Say = Say, Grids = () => _s.Live.Grids, Apart = false, Digits = 2, Many = "etiketa",
        Units = (inside, rad) => AlignTools.Units(_cv.Notes, _s.Notes.Bound, inside, _cv.Pick.Solid, rad),
        Apply = (by, what) => { var r = (Moved: 0, Stopped: 0); _s.EditNotes(x => r = x.MoveEach(by, _cv.Pick.Info)); NotesChanged(); Say($"{what}: {r.Moved} u zhvendosën{(r.Stopped > 0 ? $"; {r.Stopped} kuota lëvizin vetëm paralel, brenda elementit" : "")}. Ctrl+Z e kthen."); },
        Regroup = (g, say) => { _s.EditNotes(x => x.SetBound(g)); NotesChanged(); Say(say); },
    }, title: false);
    void GroupNotes(bool on) { if (on) NoteAlignBar.Bind(); else NoteAlignBar.Loose(); }

    // ================================================================= pamja

    void Tool(PlanTool t)
    {
        EndCrop(false); if (!(OnSheet && t is PlanTool.Text or PlanTool.Dim or PlanTool.Select)) { if (_seg != "Plani") Segment("Plani"); if (_cv.NotesOn) NotesMode(false); }
        if (t == PlanTool.Slab && _ed.NewSlab == SlabKind.Raft) NewKind(SlabKind.Solid);     // radieri ka butonin e vet
        if (t is PlanTool.Move or PlanTool.Copy or PlanTool.Rotate or PlanTool.Mirror or PlanTool.Array) _ed.Start(t); else _ed.SetTool(t);
        ToolsRow(); RefreshRight(); Prompt(); _cv.Focus();
    }

    /// <summary>+ − R B te themelet: numri i pilotave, rrotullimi i kokës, themeli i përbashkët.</summary>
    bool FoundKey(char c)
    {
        if (_ed.Tool != PlanTool.Found || !_ed.FoundKey(c)) return false; ToolsRow(); RefreshRight(); Prompt(); _cv.InvalidateVisual(); return true;
    }

    void Toggled() { Toggles(); _cv.InvalidateVisual(); }

    /// <summary>Pikat ku ngjitet mausi (si OSNAP te AutoCAD): menuja e butonit SNAP.</summary>
    void SnapMenu(UIElement at)
    {
        var m = new ContextMenu { PlacementTarget = at, Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
        foreach (var (k, n) in new[] { (SnapMode.End, "□  Fundi / cepi"), (SnapMode.Mid, "△  Mesi"), (SnapMode.Center, "○  Qendra"), (SnapMode.Cross, "✕  Kryqëzimi"), (SnapMode.Perp, "⊥  Pingul"), (SnapMode.Face, "▭  Faqja e elementit"), (SnapMode.Axis, "⌖  Akset") })
        {
            var i = new MenuItem { Header = n, IsCheckable = true, IsChecked = (_ed.Modes & k) != 0, StaysOpenOnClick = true }; i.Click += (_, _) => { _ed.Modes ^= k; if (!_ed.SnapOn) { _ed.SnapOn = true; Toggled(); } }; m.Items.Add(i);
        }
        m.IsOpen = true;
    }

    void Prompt()
    {
        int i = _s.Floors().FindIndex(f => f.Has(_level));
        var f = _ed.Floor; string name = f?.Has(_level) == true && _level.Tower.Length > 0 || f is { Typical: true } ? f.Label : _level.Name;
        _title.Text = OnBase && _baseFor.Length > 0 && BaseSheet is { } bs ? $"{bs.Code} · {(bs.Page is null && bs.Code.StartsWith("K-GR", StringComparison.Ordinal) ? bs.Key : BaseName(bs, 1))}" : $"{(i >= 0 ? $"{SheetCode(i)} · " : "")}{name} {Num.Level(_level.Elev)}";
        if (_title.Parent is FrameworkElement at) at.ToolTip = _title.Text + "\nKliko për të hapur një kat tjetër";
        _prompt.Text = _cropping ? "Zvarrit anët e kutisë, ose vizato një të re jashtë saj · Enter e vendos · Esc anulon" : _tbox is not null ? "Enter mbaron · Shift+Enter rresht i ri · Esc anulon" : !_cv.NotesMode && _cv.Notes.Count > 0 && _ed.Tool == PlanTool.Select ? "Zvarrite · klik i dyfishtë: teksti · doreza e rrethit ose R: rrotullo · Ctrl+C kopje · Del: fshi" : _cv.NotesMode ? _cv.Notes.Count > 1 ? $"{_cv.Notes.Count} shënime: zvarriti bashkë · rreshtoji te paneli · R rrotullon · Del i fik" : _cv.Note is { } nt && _cv.Pick.CanTurn(nt) ? "Zvarrite · doreza e rrethit ose R e rrotullon · shigjetat 1 mm · Ctrl zgjedh edhe të tjera" : _cv.Note is not null ? "Kuota lëviz vetëm paralel, brenda elementit që mat · shigjetat 1 mm · Del e fik" : "Kap një etiketë ose rresht kuotash, ose tërhiq një dritare" : _ed.Tool == PlanTool.Select && !_ed.Busy && _cv.AxisSel.Count > 0 ? "Zvarrit rrethin e bardhë përgjatë aksit: zgjatet ose shkurtohet · katrori ✓ ndez dhe fik treguesin · Ctrl zgjedh edhe akse të tjera" : _stage == 6 ? "" : _stage > 0 && _seg == "3D" ? _stage == 4 ? _sm is { } sm && CutAt(sm) is { } cut ? $"Prerë mbi {Num.Level(cut - 900)} për ta parë · kliko rreshtin përsëri për gjithë modelin" : "Modeli analitik · del vetë nga ai fizik" : "Kështu shkon në MIDAS · rrjeta " + Cm(_s.Rules.MeshStep) + " cm" : _seg != "Plani" && !OnSheet ? "" : _ed.Prompt;
        _prompt.ToolTip = _prompt.Text.Length > 0 ? _prompt.Text : null;
    }

    void Coords()
    {
        var q = _ed.Busy || _ed.Tool != PlanTool.Select ? _ed.Cursor : _cv.At;
        _coords.Text = $"X {Num.F(q.X / 10, "0.0")} · Y {Num.F(q.Y / 10, "0.0")} cm{(_slim ? "" : $" · 1:{_cv.Scale}")}";
    }

    void Segment(string s)
    {
        string was = _seg; _seg = s; _base = s == "Fleta" ? _baseNext ?? (was == s ? _base : DigKey(_ed.OneDig)) : ""; _baseNext = null; BaseLeft(); Segs(); SyncSheet(); PoSync(was);
        _v3.Visibility = s == "3D" ? Visibility.Visible : Visibility.Collapsed;
        _toggles.IsEnabled = s == "Plani" || OnSheet || OnPo; ToolsRow();
        ShowCenters(); UnderRow(); if (s == "Fleta") Sheet(false);
        if (s == "3D") Draw3D(); else if (StatusText.StartsWith("3D:")) Say("");
        if (s == "Plani" || OnSheet || OnPo) _cv.Focus(); if (OnSheet || OnPo || was is PoSeg or "Fleta" || OnBase) RefreshRight(); if (OnPo) DrawPo(); if (s == "Fleta" || was == "Fleta") FillLeft();
        if (_stage == 4 && _ed.Sel.Count == 0) RefreshRight();
        Prompt(); Foot();
    }

    void CheckMode(bool on)
    {
        _check = on; _cv.SetCheck(on ? _ck : null); Segs(); FillLeft();
        if (on && _ed.One is not null) _tab = "Kontrolli";
        RefreshRight(); if (_seg == "3D") Draw3D();
    }

    void NotesMode(bool on)
    {
        if (!on && OnSheet) { Segment("Plani"); RefreshRight(); return; }      // te fleta shënimet janë gjithmonë të kapshme: butoni kthen te elementet
        if (on) { EndCrop(false); _ed.SetTool(PlanTool.Select); if (_seg != "Plani" && !OnSheet) Segment("Plani"); }
        _cv.SetNotes(on); ShowCenters(); ToolsRow(); RefreshRight(); Prompt(); _cv.Focus();
    }

    static Button Seg(string text, bool on, Action go)
    {
        var b = new Button
        {
            Content = text, Padding = new Thickness(12, 4, 12, 5), BorderThickness = new Thickness(0), Cursor = Cursors.Hand, Background = on ? Ui.B(Ui.Red) : Brushes.White, FontSize = 12.5,
            Foreground = on ? Brushes.White : Ui.B(Color.FromRgb(68, 68, 68)), FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal,
        };
        b.Click += (_, _) => go();
        return b;
    }

    void Segs()
    {
        _segs.Children.Clear(); _modes.Children.Clear();
        foreach (var s in new[] { "Plani", "Fleta", PoSeg, "3D" }) _segs.Children.Add(Seg(s, s == _seg, () => Guard("PAMJA", () => Segment(s))));
        _modes.Children.Add(Seg("Normale", !_check, () => Guard("PAMJA", () => CheckMode(false))));
        _modes.Children.Add(Seg("Kontrolli", _check, () => Guard("PAMJA", () => CheckMode(true))));
    }

    /// <summary>Dritarja e ngushtë: çelësat poshtë pa shkurtoret F, që të nxënë të gjithë (shkurtorja mbetet te shpjegimi).</summary>
    bool _slim;
    void Toggles()
    {
        _toggles.Children.Clear();
        void T(string text, string key, bool on, string tip, Action flip, Action<UIElement>? menu = null)
        {
            var c = on ? Color.FromRgb(21, 101, 192) : Color.FromRgb(200, 200, 200);
            var b = new Button { Content = _slim ? text.Replace("HAPI ", "") : $"{text} {key}", Padding = new Thickness(_slim ? 5 : 8, 2, _slim ? 5 : 8, 3), Margin = new Thickness(0, 0, _slim ? 3 : 6, 0), FontSize = 11, Cursor = Cursors.Hand, ToolTip = $"{key} · {tip}", Background = on ? Ui.B(c) : Brushes.White, Foreground = on ? Brushes.White : Ui.B(Ui.Sub), BorderBrush = Ui.B(c), BorderThickness = new Thickness(1), FontWeight = FontWeights.SemiBold, Focusable = false };
            System.Windows.Automation.AutomationProperties.SetName(b, $"{text} {key}"); b.Click += (_, _) => { flip(); Toggled(); };
            _toggles.Children.Add(b); if (menu is null) return;
            b.MouseRightButtonUp += (_, e) => { e.Handled = true; menu(b); }; b.Margin = new Thickness(0, 0, 1, 0);
            var d = new Button { Content = "▾", Padding = new Thickness(4, 2, 4, 3), Margin = new Thickness(0, 0, _slim ? 3 : 6, 0), FontSize = 11, Cursor = Cursors.Hand, ToolTip = "Cilat pika kapen", Background = b.Background, Foreground = b.Foreground, BorderBrush = b.BorderBrush, BorderThickness = new Thickness(1), Focusable = false }; System.Windows.Automation.AutomationProperties.SetName(d, "Pikat e ngjitjes"); d.Click += (_, _) => menu(d); _toggles.Children.Add(d);
        }
        T("ORTO", "F8", _ed.Ortho, "Lëvizja vetëm sipas X, Y ose akseve të kthyera aty pranë (Shift e kthen për një çast)", () => { _ed.Ortho = !_ed.Ortho; if (_ed.Ortho) _ed.Polar = false; });
        T("NGJITJA", "F3", _ed.SnapOn, "Cepat, meset, qendrat, kryqëzimet, faqet, akset · klik djathtas ose ▾: cilat pika", () => _ed.SnapOn = !_ed.SnapOn, SnapMenu);
        T("POLAR", "F10", _ed.Polar, "Këndet çdo 15°", () => { _ed.Polar = !_ed.Polar; if (_ed.Polar) _ed.Ortho = false; });
        T("GJURMIMI", "F11", _ed.TrackOn, "Rreshtim me elementet e tjera", () => _ed.TrackOn = !_ed.TrackOn);
        T("DYN", "F12", _cv.Dyn, "Kutia e distancës pranë mausit", () => _cv.Dyn = !_cv.Dyn);
        T("HAPI 5 cm", "F9", _ed.StepOn, "Distancat rrumbullakosen me 5 cm", () => _ed.StepOn = !_ed.StepOn);
    }

    void LayersRow()
    {
        _layersBox.Children.Clear();
        foreach (var (l, name) in new[] { (PlanLayers.Columns, "Kolonat dhe muret"), (PlanLayers.Beams, "Trarët"), (PlanLayers.Slabs, "Soletat"), (PlanLayers.Notes, "Akset dhe kuotat"), (PlanLayers.Lines, "Vijat") })
        {
            var c = new CheckBox { Content = name, IsChecked = (_layers & l) != 0, Margin = new Thickness(0, 2, 12, 2), ToolTip = "Vetëm në ekran: fleta nuk ndryshon" };
            c.Click += (_, _) => Guard("SHTRESAT", () => { _layers ^= l; _cv.ShowLines = (_layers & PlanLayers.Lines) != 0; Redraw(false); if (_seg == "3D") Draw3D(); });
            _layersBox.Children.Add(c);
        }
        DigsRow(); LinksRow(); CentersRow();
    }

    UIElement Body()
    {
        var g = new Grid();
        foreach (var w in new[] { new GridLength(284), GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, new GridLength(384) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        g.ColumnDefinitions[0].MinWidth = 236; g.ColumnDefinitions[2].MinWidth = 320; g.ColumnDefinitions[4].MinWidth = 330;
        void Put(UIElement e, int c) { Grid.SetColumn(e, c); g.Children.Add(e); }
        Put(Left(), 0);
        Put(new GridSplitter { Width = 3, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Ui.B(Color.FromRgb(232, 232, 232)) }, 1);
        Put(Middle(), 2);
        Put(new GridSplitter { Width = 3, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Ui.B(Color.FromRgb(232, 232, 232)) }, 3);
        Put(Right(), 4); Grid.SetColumnSpan(_baseDrag.Far, 5); Panel.SetZIndex(_baseDrag.Far, 9); g.Children.Add(_baseDrag.Far);
        return g;
    }

    readonly Grid _left = new() { Background = Brushes.White }; readonly List<UIElement> _leftRest = new();

    /// <summary>Majtas: galeria e modeleve kur një mjet vizatimi është ndezur, poshtë saj katet; përndryshe katet, shtresat dhe ndryshimet.</summary>
    UIElement Left()
    {
        var g = _left;
        foreach (var h in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto }) g.RowDefinitions.Add(new RowDefinition { Height = h });
        void Put(UIElement e, int r) { Grid.SetRow(e, r); g.Children.Add(e); }
        static ScrollViewer Scroll(UIElement e) => new() { Content = e, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        _galleryBox.Child = Scroll(_gallery); Put(_galleryBox, 0); Put(_leftHead, 1);
        var sg = new Grid(); sg.Children.Add(_search); _searchHint.IsHitTestVisible = false; sg.Children.Add(_searchHint); Put(sg, 2);
        Put(Scroll(_floors), 3); Put(_checkFoot, 4);
        var ly = new StackPanel(); ly.Children.Add(Ui.T("SHTRESAT", 12, true, Color.FromRgb(51, 51, 51), new Thickness(16, 10, 8, 4))); ly.Children.Add(_layersBox); ly.Children.Add(_changesHead);
        var layers = new Border { Child = ly, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0) }; Put(layers, 5);
        var ch = Scroll(_changes); ch.MaxHeight = 210; ch.Margin = new Thickness(0, 0, 0, 8); Put(ch, 6); _leftRest.Add(layers); _leftRest.Add(ch); var pl = PoLeft(); Grid.SetRowSpan(pl, 7); g.Children.Add(pl); var bl = BaseLibrary(); Grid.SetRowSpan(bl, 7); g.Children.Add(bl);
        g.SizeChanged += (_, _) => _galleryBox.MaxHeight = Math.Max(220, g.ActualHeight * 0.72);
        _search.TextChanged += (_, _) => { _searchHint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Guard("KËRKIMI", FillLeft); };
        _search.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { _search.Text = ""; _cv.Focus(); e.Handled = true; }
            if (e.Key == Key.Enter && Found().FirstOrDefault() is { E: not null } f) { GoTo(f.E.Id); e.Handled = true; }
        };
        return g;
    }

    UIElement Middle()
    {
        var g = new Grid { Background = Ui.B(Color.FromRgb(228, 229, 231)) };
        foreach (var h in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto }) g.RowDefinitions.Add(new RowDefinition { Height = h });
        void Put(UIElement e, int r) { Grid.SetRow(e, r); g.Children.Add(e); }
        static Border Line(UIElement e, double top, double bottom) => new() { Child = e, Background = Brushes.White, BorderBrush = Ui.B(Color.FromRgb(230, 230, 230)), BorderThickness = new Thickness(0, top, 0, bottom) };
        static Border Frame(UIElement e, Thickness m) => new() { Child = e, BorderBrush = Ui.B(Edge), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Margin = m, VerticalAlignment = VerticalAlignment.Center };

        // sipër: pamja, mënyra e vizatimit, kati dhe udhëzimi; djathtas kontrolli
        var top = new DockPanel { Height = 41 };
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; right.Children.Add(_busy); _modeFrame.Child = _modes; right.Children.Add(_modeFrame);
        DockPanel.SetDock(right, Dock.Right); top.Children.Add(right);
        var seg = Frame(_segs, new Thickness(14, 0, 0, 0)); DockPanel.SetDock(seg, Dock.Left); top.Children.Add(seg);
        _drawFrame.Child = _draw; DockPanel.SetDock(_drawFrame, Dock.Left); top.Children.Add(_drawFrame);
        // emri i katit shkurtohet me "…" kur shiriti është i ngushtë; i plotë te udhëzimi dhe te lista majtas
        var at = new DockPanel { Background = Brushes.Transparent, Cursor = Cursors.Hand }; var more = Ui.T("▾", 10, false, Ui.Sub, new Thickness(4, 1, 6, 0)); more.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(more, Dock.Right); at.Children.Add(more); _title.TextTrimming = TextTrimming.CharacterEllipsis; _title.VerticalAlignment = VerticalAlignment.Center; at.Children.Add(_title);
        at.MouseLeftButtonUp += (_, e) => { e.Handled = true; Guard("KATI", () => FloorMenu(at)); }; DockPanel.SetDock(at, Dock.Left); top.Children.Add(at);
        // kur për udhëzimin nuk mbetet vend, fshihet i gjithi (jo një shkronjë e prerë); i plotë del kur mausi rri mbi të
        _prompt.SizeChanged += (_, _) => _prompt.Opacity = _prompt.ActualWidth < 70 ? 0 : 1; top.Children.Add(_prompt);
        Put(Line(top, 0, 1), 0);
        var host = new DockPanel(); var strip = Strip(); DockPanel.SetDock(strip, Dock.Right); host.Children.Add(strip); var views = _views; host.Children.Add(views); views.Children.Add(_cv); CentersBox(); views.Children.Add(_sv); views.Children.Add(_v3); PoView();
        _sv.Visibility = _v3.Visibility = Visibility.Collapsed;
        Put(host, 1);

        // poshtë: ndihmat e vizatimit; djathtas koordinatat dhe zmadhimi
        Button Z(string s, string tip, Action a)
        {
            var b = new Button { Content = s, MinWidth = 26, Height = 23, Margin = new Thickness(0, 0, 4, 0), Background = Brushes.White, BorderBrush = Ui.B(Edge), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, Padding = new Thickness(8, 0, 8, 1), ToolTip = tip, FontSize = 11.5, Focusable = false };
            b.Click += (_, _) => a(); return b;
        }
        var zoom = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        zoom.Children.Add(_coords); var thin = ComponentWindow.ThinToggle(); thin.Height = 23; thin.FontSize = 11.5; thin.Margin = new Thickness(0, 0, 4, 0); zoom.Children.Add(thin);
        zoom.Children.Add(Z("−", "Zvogëlo", () => Zoom(1 / 1.3)));
        zoom.Children.Add(Z("Gjithë plani", "Përshtat (klik dyfish me butonin e mesit)", () => { if (_seg == "3D") _v3.FitWhole(); else if (OnPo) { if (_cv.IsVisible) _cv.Fit(); PoFit(); } else if (_sv.Visibility == Visibility.Visible) _sv.Fit(); else _cv.Fit(); PlaceText(); }));
        zoom.Children.Add(Z("+", "Zmadho", () => Zoom(1.3)));
        var foot = new DockPanel { ClipToBounds = true }; DockPanel.SetDock(zoom, Dock.Right); foot.Children.Add(zoom); foot.Children.Add(_toggles); foot.SizeChanged += (_, _) => { bool s = foot.ActualWidth < 900; if (s != _slim) { _slim = s; Toggles(); Coords(); } };
        Put(_under, 2); Put(Line(foot, 1, 0), 3);
        return g;
        void Zoom(double k) { if (_seg == "3D") _v3.Zoom(k); else if (OnPo && _poTouched) _po.ZoomBy(k); else if (_sv.Visibility == Visibility.Visible) _sv.ZoomBy(k); else _cv.ZoomBy(k); PlaceText(); }
    }

    /// <summary>Katet te titulli i planit: hapen edhe ndërsa majtas është galeria.</summary>
    void FloorMenu(UIElement at)
    {
        var m = new ContextMenu { PlacementTarget = at, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var l in _s.Live.Levels.OrderByDescending(l => l.Elev))
        {
            bool on = l == _level; var i = new MenuItem { Header = $"{l.Name}   {Num.Level(l.Elev)}", IsChecked = on, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal }; i.Click += (_, _) => Guard("KATI", () => { if (!on) OpenLevel(l, false); _cv.Focus(); }); m.Items.Add(i);
        }
        m.IsOpen = true;
    }

    UIElement Bottom()
    {
        var g = new Grid { Background = Brushes.White, MinHeight = 50 };
        foreach (var w in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        g.Children.Add(_source);
        _status.TextWrapping = TextWrapping.Wrap; _status.TextTrimming = TextTrimming.CharacterEllipsis; _status.MaxHeight = 34; _status.Margin = new Thickness(8, 0, 8, 0);
        Grid.SetColumn(_status, 1); g.Children.Add(_status);
        var b = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 10, 6) };
        _save.ToolTip = "Ctrl+S: ndryshimet te vk_plani.json; projekti riarmohet dhe fletët e tjera e marrin modelin e ri";
        _save.Click += (_, _) => SaveThen(null);
        _out.Click += (_, _) => Guard("EKSPORTO", OutMenu);
        _design.ToolTip = "Vizaton planet K-SP në AutoCAD-in e hapur";
        _design.Click += (_, _) => SaveFirst(async () => { if (Host.Design is { } d) Say(await d(Components.Plan, null, false)); });
        foreach (var x in new[] { _save, _out, _design }) { x.Padding = new Thickness(15, 7, 15, 8); x.FontWeight = FontWeights.SemiBold; }
        _fileButtons = b; Grid.SetColumn(_act, 3); g.Children.Add(_act); _act.Visibility = _sum.Visibility = Visibility.Collapsed; _sum.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(_sum);
        b.Children.Add(_save); if (Host.Standalone) { b.Children.Add(_design); b.Children.Add(_out); } else { b.Children.Add(_out); b.Children.Add(_design); }
        Grid.SetColumn(b, 2); g.Children.Add(b);
        return new Border { Child = g, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0) };
    }

    /// <summary>Fletët dhe dritaret e tjera marrin projektin e ruajtur: ndryshimet ruhen më parë.</summary>
    void SaveFirst(Func<Task> go)
    {
        async void Go() { _jobs++; try { await go(); } catch (Exception ex) { VkLog.Write("PLANI-DALJA", ex); Say("GABIM: " + ex.GetBaseException().Message); } finally { _jobs--; Busy(); } }
        if (_s.Dirty) SaveThen(Go); else Go();
    }

    void OutMenu()
    {
        var m = new ContextMenu { PlacementTarget = _out, Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
        void I(string h, string tip, Action go) { var i = new MenuItem { Header = h, ToolTip = tip }; i.Click += (_, _) => Guard("EKSPORTO", go); m.Items.Add(i); }
        if (Host.ExportSheets is { } ex) I("Planet K-SP: DWG, DXF ose PDF…", "Të gjitha katet, piketimi, gërmimi dhe prerjet; ndryshimet ruhen më parë", () => SaveFirst(async () => Say(await ex(this, Components.Plan, null))));
        if (Host.ExportSheets is { } ec && _ed.AllCuts.Count > 0) I("Prerjet e objektit K-PO: DWG, DXF ose PDF…", string.Join(", ", _ed.AllCuts.Select(c => c.Title)), () => PoOut(_ed.AllCuts.Select(c => $"PRERJA {c.Title}").ToArray()));
        if (Host.SaveIfc is { } ifc) I("Modeli 3D: IFC4…", "Për Revit, ArchiCAD, Tekla: gjeometria me ndryshimet", () => SaveFirst(async () => Say(await ifc(this, _s.Live, _s.Rules.For(_s.Live.Info), Session.OutName("MODELI")))));
        I("Lista e ndryshimeve për MIDAS / Revit (CSV)…", "Çdo ndryshim me elementet e tij: programi nuk shkruan vetë te MIDAS-i ose Revit-i", ChangesOut);
        m.IsOpen = true;
    }

    void ChangesOut()
    {
        if (_s.File.Ops.Count == 0) { Say("Nuk ka ndryshime në plan."); return; }
        var d = new Microsoft.Win32.SaveFileDialog { Title = "Lista e ndryshimeve", Filter = "CSV (*.csv)|*.csv", FileName = "VAEKU_ndryshimet_plani.csv", InitialDirectory = Session.OutFolder is { } f && Directory.Exists(f) ? f : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
        if (d.ShowDialog(this) != true) return;
        File.WriteAllText(d.FileName, PlanReport.Csv(_s), new System.Text.UTF8Encoding(true));
        Say($"U ruajt lista me {_s.File.Steps().Count} ndryshime: {d.FileName}");
    }

    // ================================================================= majtas

    Status? FloorStatus(PlanSheet.Floor f)
    {
        var ids = f.Cuts.Where(c => !c.Below).Select(c => c.Id).Concat(f.Beams.Select(b => b.Id)).Concat(f.Slabs.Select(s => s.Id));
        Status? w = null;
        foreach (var id in ids) if (_ck.TryGetValue(id, out var c)) { if (c.S == Status.Fail) return Status.Fail; if (w is null || c.S == Status.NoRebar) w = c.S; }
        return w;
    }

    IEnumerable<(PlanSheet.Floor F, Element E, string Name)> Found()
    {
        string q = _search.Text.Trim(); if (q.Length == 0) yield break;
        var by = _s.Live.Elements.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var f in _s.Floors().OrderByDescending(f => f.Has(_level)))   // kati i hapur i pari
            foreach (var id in f.Cuts.Where(c => !c.Below).Select(c => c.Id).Concat(f.Beams.Select(b => b.Id)).Concat(f.Slabs.Select(s => s.Id)).Where(i => i.Length > 0).Distinct())
                if (by.TryGetValue(id, out var e) && _s.Name(e) is var n && n.Contains(q, StringComparison.OrdinalIgnoreCase)) yield return (f, e, n);
    }

    /// <summary>Hap katin e elementit, e zgjedh dhe e sjell në mes.</summary>
    void GoTo(string id)
    {
        id = _s.Home(id);
        if (_ed.Lv.Get(id) is not { Below: false }) OpenLevelOf(id);
        _ed.Select(new[] { id }); if (_seg == "Fleta") Segment("Plani");
        if (_ed.One is { } e) { _cv.FitModel(Geo.BoundsOf(e.Poly)); RefreshRight(); }
        _cv.Focus();
    }

    void OpenLevelOf(string id)
    {
        var f = _s.Floors().FirstOrDefault(f => f.Cuts.Any(c => !c.Below && c.Id == id) || f.Beams.Any(b => b.Id == id) || f.Slabs.Any(s => s.Id == id));
        if (f is not null) { OpenLevel(f.Levels[0], false); return; }
        // element i një kati tjetër të grupit TIP
        var e = _s.Live.Elements.FirstOrDefault(x => x.Id == id); if (e is null) return;
        var lv = _s.Live.LevelsAt(e.Outline.Count > 0 ? e.Outline[0].XY : (e.P1.XY + e.P2.XY) / 2).OrderBy(l => Math.Abs(l.Elev - e.P1.Z)).FirstOrDefault(); if (lv is not null) OpenLevel(lv, false);
    }

    void OpenLevel(Level l, bool fit)
    {
        EndCrop(false); _ed.Open(l); _digWas = _ed.DigsShown; if (_seg == "Fleta") Sheet(false); else Redraw(fit); RedrawDig(); if (_seg == "3D") Draw3D();
        ShowCenters(); ToolsRow(); FillLeft(); RefreshRight(); Prompt(); if (_stage == 6) ResultPlan(); else if (_stage > 0) FillNet();
    }

    static Border RowOf(UIElement child, bool on, Action go, string name)
    {
        var b = new Border { Child = child, Padding = new Thickness(12, 7, 8, 7), Cursor = Cursors.Hand, Background = on ? Ui.B(Ui.RedSoft) : Brushes.White, BorderBrush = Ui.B(on ? Ui.Red : Ui.Line), BorderThickness = new Thickness(on ? 3 : 0, 0, 0, 1) };
        b.MouseLeftButtonDown += (_, e) => { go(); e.Handled = true; };
        System.Windows.Automation.AutomationProperties.SetName(b, name);
        return b;
    }

    static UIElement Row2(Color dot, string head, string right, string sub, string? note = null, Color? noteColor = null, Color? rightColor = null)
    {
        var g = new DockPanel();
        var rt = Ui.T(right, 11, false, rightColor ?? Ui.Sub); rt.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(rt, Dock.Right); g.Children.Add(rt);
        var d = Ui.Dot(dot); d.VerticalAlignment = VerticalAlignment.Top; d.Margin = new Thickness(0, 5, 7, 0); DockPanel.SetDock(d, Dock.Left); g.Children.Add(d);
        var sp = new StackPanel(); sp.Children.Add(Ui.T(head, 12.5, true));
        if (sub.Length > 0) sp.Children.Add(new TextBlock { Text = sub, FontSize = 11, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap });
        if (note is { Length: > 0 }) sp.Children.Add(new TextBlock { Text = note, FontSize = 11, Foreground = Ui.B(noteColor ?? Ui.Orange), TextWrapping = TextWrapping.Wrap });
        g.Children.Add(sp); return g;
    }

    void FillLeft()
    {
        SaveState(); _floors.Children.Clear(); _checkFoot.Children.Clear();
        var fl = _s.Floors();
        if (_search.Text.Trim().Length > 0)
        {
            var hits = Found().Take(60).ToList();
            _leftHead.Text = hits.Count == 0 ? "ASNJË ELEMENT" : $"KËRKIMI · {hits.Count}{(hits.Count == 60 ? "+" : "")} elemente";
            foreach (var (f, e, n) in hits)
                _floors.Children.Add(RowOf(Row2(Ui.Of(_ck.TryGetValue(e.Id, out var c) ? c.S : null), n, f.Levels[0].Name, Describe(e)), _ed.Sel.Contains(e.Id), () => GoTo(e.Id), n));
        }
        else if (_check) FillCheck();
        else
        {
            _leftHead.Text = $"KATET · {_s.Live.Levels.Count} · {fl.Count} {(fl.Count == 1 ? "plan" : "plane")}";
            var blank = new List<Level>();
            void Blank(double above) { while (blank.Count > 0 && blank[0].Elev > above) { var l = blank[0]; blank.RemoveAt(0); bool sel = l == _level && !OnBase; _floors.Children.Add(RowOf(Row2(Ui.Line, PlanTowers.Short(l), "", $"{Num.Level(l.Elev)} · bosh"), sel, () => { if (!sel) Guard("KATI", () => { LeaveBase(); OpenLevel(l, true); }); }, l.Name)); } }
            // te kullat: secila me katet e veta, poshtë pjesa e përbashkët
            var tw = _s.Live.Towers ?? new();
            foreach (var tower in tw.Where(t => t.Like.Length == 0).Select(t => t.Name).Append(""))
            {
                blank = _s.Live.Levels.Where(l => l.Tower == tower && fl.All(f => !f.Has(l))).OrderByDescending(l => l.Elev).ToList();
                if (tw.Count > 0)
                {
                    var tips = tw.Where(t => t.Like == tower && tower.Length > 0).Select(t => t.Name).ToList();
                    _floors.Children.Add(new Border { Child = Ui.T(tower.Length == 0 ? "KATET E PËRBASHKËTA" : tips.Count > 0 ? $"{tower} · ×{tips.Count + 1} ({string.Join(", ", tips)})" : tower, 11.5, true, Color.FromRgb(21, 101, 192)), Background = Ui.B(Ui.Paper), Padding = new Thickness(12, 5, 8, 5), BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 1) });
                }
                for (int i = fl.Count - 1; i >= 0; i--)
                {
                    var f = fl[i]; if (f.Tower != tower) continue; Blank(f.Levels[^1].Elev); bool on = f.Has(_level) && !OnBase; int ch = _s.File.Steps().Count(o => f.Levels.Any(l => l.Name == o.Level || l.Id == o.Level));
                    string name = f.Typical ? $"{PlanTowers.Short(f.Levels[0])} ÷ {PlanTowers.Short(f.Levels[^1])} (TIP)" : PlanTowers.Short(f.Levels[0]);
                    string lev = f.Typical ? $"{Num.Level(f.Levels[0].Elev)} ÷ {Num.Level(f.Levels[^1].Elev)}" : Num.Level(f.Levels[0].Elev);
                    var parts = new List<string> { lev };
                    void N(int n, string one, string many) { if (n > 0) parts.Add($"{n} {(n == 1 ? one : many)}"); }
                    N(f.Cuts.Count(c => c.Column && !c.Below), "kolonë", "kolona"); N(f.Beams.Select(x => x.Id).Distinct().Count(), "tra", "trarë"); N(f.Slabs.Where(x => x.Kind is not (SlabKind.Pit or SlabKind.Raft or SlabKind.Footing or SlabKind.Cap)).Select(x => x.Id).Distinct().Count(), "soletë", "soleta"); N(f.Slabs.Where(x => x.Kind == SlabKind.Raft).Select(x => x.Id).Distinct().Count(), "pllakë themeli", "pllaka themeli"); N(f.Slabs.Where(x => x.Kind == SlabKind.Footing).Select(x => x.Id).Distinct().Count(), "themel", "themele"); N(f.Slabs.Where(x => x.Kind == SlabKind.Cap).Select(x => x.Id).Distinct().Count(), "kokë pilotash", "koka pilotash"); N(f.Slabs.Where(x => x.Kind == SlabKind.Pit).Select(x => x.Id).Distinct().Count(), "gropë ashensori", "gropa ashensori"); N(f.Piles.Count, "pilotë", "pilota"); N(f.StairCount, "shkallë", "shkallë");
                    _floors.Children.Add(RowOf(Row2(Ui.Of(FloorStatus(f)), name, $"K-SP-{i + 1:00}", string.Join(" · ", parts), ch > 0 ? $"{ch} ndryshime" : null), on, () => { if (on) return; Guard("KATI", () => { bool here = f.Has(_level); LeaveBase(); if (here) BaseTurn(); else OpenLevel(f.Levels[0], true); }); }, name));
                    if (!on || !f.Typical) continue;
                    // katet e njëjta një nga një: hapet vetëm njëri, p.sh. për ta bërë ndryshe
                    var each = new WrapPanel { Margin = new Thickness(18, 4, 6, 6) };
                    foreach (var l in f.Levels.AsEnumerable().Reverse())
                    {
                        var b = Seg(PlanTowers.Short(l), l == _level, () => { if (l != _level) Guard("KATI", () => OpenLevel(l, false)); }); b.FontSize = 10.5; b.Padding = new Thickness(6, 2, 6, 3); b.Margin = new Thickness(2); b.BorderThickness = new Thickness(1); b.BorderBrush = Ui.B(Ui.Line);
                        System.Windows.Automation.AutomationProperties.SetName(b, "hap " + PlanTowers.Short(l)); each.Children.Add(b);
                    }
                    _floors.Children.Add(each);
                }
                Blank(double.MinValue);
            }
        }
        BaseRows(); FillChanges();
    }

    void FillCheck()
    {
        var els = _ed.Lv.Els.Where(e => !e.Below && _ck.ContainsKey(e.Id)).ToList();
        int bad = els.Count(e => _ck[e.Id].S == Status.Fail), none = els.Count(e => _ck[e.Id].S == Status.NoRebar);
        _leftHead.Text = $"KONTROLLI · {_level.Name} {Num.Level(_level.Elev)}";
        var chips = new WrapPanel { Margin = new Thickness(10, 0, 8, 6) };
        foreach (var (k, t) in new[] { ("fail", $"Nuk kalojnë ({bad})"), ("none", $"Pa armim ({none})"), ("all", $"Të gjitha ({els.Count})") })
        {
            var b = Seg(t, _filter == k, () => { _filter = k; FillLeft(); }); b.BorderThickness = new Thickness(1); b.BorderBrush = Ui.B(Ui.Line); b.Margin = new Thickness(2); b.FontSize = 11; chips.Children.Add(b);
        }
        _floors.Children.Add(chips);
        var show = els.Where(e => _filter == "all" || _ck[e.Id].S == (_filter == "fail" ? Status.Fail : Status.NoRebar)).OrderBy(e => e.Cat).ToList();
        if (show.Count == 0) _floors.Children.Add(new TextBlock { Text = _filter == "fail" ? "Të gjitha elementet e këtij kati kalojnë." : "Asnjë.", Margin = new Thickness(14, 8, 8, 8), Foreground = Ui.B(_filter == "fail" ? Ui.Green : Ui.Sub), TextWrapping = TextWrapping.Wrap });
        foreach (var e in show)
        {
            var c = _ck[e.Id]; string n = _s.Name(e.E);
            _floors.Children.Add(RowOf(Row2(Ui.Of(c.S), n, c.S == Status.Fail ? "NUK KALON" : c.S == Status.Ok ? "kalon" : "", Describe(e.E), c.Why, c.S == Status.Fail ? Ui.Red : Ui.Sub, c.S == Status.Fail ? Ui.Red : Ui.Green), _ed.Sel.Contains(e.Id), () => Guard("ZGJEDHJA", () => { _ed.Select(new[] { e.Id }); _tab = "Kontrolli"; if (_seg == "3D") Draw3D(); FillLeft(); RefreshRight(); }), n));
        }
        if (els.Any(e => _ck[e.Id].S == Status.Fail && (e.Cat is Cat.Column or Cat.Beam or Cat.Wall || SectionSuggest.Plate(e.E))))
        {
            var b = Ui.Flat("Zmadho të gjitha sipas analizës", primary: true); b.Margin = new Thickness(0, 0, 0, 4); b.Click += (_, _) => EnlargeAll();
            _checkFoot.Children.Add(b);
            _checkFoot.Children.Add(new TextBlock { Text = "Seksioni rritet me hap 5 cm (soleta dhe shkalla 1 cm) derisa elementi kalon; vlen për gjithë kolonën ose katet TIP.", FontSize = 11, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap });
        }
    }

    void FillChanges()
    {
        SaveState(); _changes.Children.Clear(); var steps = _s.File.Steps(); int n = steps.Count;
        System.Windows.Automation.AutomationProperties.SetItemStatus(_status, $"{n} ndryshime");     // lexohet edhe kur lista është nën galeri
        _changesHead.Text = n == 0 ? "NDRYSHIMET · asnjë" : $"NDRYSHIMET · {n}";
        for (int i = n - 1; i >= 0; i--)
        {
            var o = steps[i]; int ix = o.Index;
            var d = new DockPanel { Margin = new Thickness(12, 2, 8, 2) };
            var u = new Button { Content = "↶", Width = 24, Height = 22, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Foreground = Ui.B(Color.FromRgb(21, 101, 192)), Cursor = Cursors.Hand, ToolTip = "Kthe vetëm këtë ndryshim", Padding = new Thickness(0) };
            u.Click += (_, _) => Guard("KTHIMI", () => { int k = _ed.Remove(ix) - o.Count; var say = string.Join(" ", new[] { k > 0 ? $"U kthye bashkë me {k} ndryshime që mbështeteshin tek ai." : "", _s.RemovedNote }.Where(t => t.Length > 0)); if (say.Length > 0) Say(say); });
            DockPanel.SetDock(u, Dock.Right); d.Children.Add(u);
            var lv = Ui.T(o.Level, 10.5, false, Ui.Grey, new Thickness(6, 0, 6, 0)); DockPanel.SetDock(lv, Dock.Right); d.Children.Add(lv);
            d.Children.Add(new TextBlock { Text = o.Text, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            _changes.Children.Add(d);
        }
        int nl = _s.Notes.Lines.Count; if (nl > 0) _changes.Children.Add(Ui.T($"Vijat: {nl}{(nl == _ed.Lines.Count() ? "" : $", {_ed.Lines.Count()} në këtë kat")}", 11, false, Ui.Sub, new Thickness(12, 4, 8, 0)));
        foreach (var g in _s.Notes.Digs) _changes.Children.Add(Ui.T($"{g.Name}: {Num.F(g.Area / 1e6, "0")} m², {Num.F(g.H / 1000, "0.00")} m", 11, false, Ui.Sub, new Thickness(12, 4, 8, 0)));
        int nn = _s.Notes.Items.Count + _s.Notes.Off.Count + _s.Notes.Scale.Count;
        if (nn > 0) _changes.Children.Add(Ui.T($"Shënimet: {nn} ndryshime (te shiriti: Shënimet)", 11, false, Ui.Sub, new Thickness(12, 4, 8, 4)));
    }
}
