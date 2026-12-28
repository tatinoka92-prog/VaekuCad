using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Skeda "Armimi" e dritares: armimi bëhet veçmas nga fleta (Urimi: "ne traret e gjata dua te zgjedh nje seksion trari i ndryshoj
/// armimin … ne flet merremi vetem me gjerat e fletes"). Tavolina (<see cref="BeamBench"/>) punon mbi kopjen e saj; fleta dhe 3D
/// ndërtohen me armimin e ri vetëm kur hapen, dhe projekti ndryshon me "Ruaj ndryshimet".
/// </summary>
public sealed partial class ComponentWindow
{
    const string Bench = "Armimi";
    /// <summary>Llojet që e kanë armimin në skedë më vete (te soletat dhe themeli: vetëm soletat e plota dhe radieri).</summary>
    public static bool HasBench(string kind) => kind is Components.Beams or Components.Columns || WallKind(kind) || SlabKind(kind) || FieldTab(kind);
    static bool WallKind(string kind) => kind is Components.Walls or Components.Cores or Components.BasementWalls;
    /// <summary>Muret, kafazi ose bazamenti: tavolina është <see cref="WallBench"/>.</summary>
    bool OnWalls => WallKind(_kind);
    bool Benched => BenchFor(_kind, _item);

    BeamBench? _bench; readonly BeamBenchView _benchView = new(); BeamBenchPanel _benchPanel = null!; readonly EditorView _beamFields = new() { ButtonsVisible = false, Compact = true };
    UIElement[] _sheetRows = Array.Empty<UIElement>(); StackPanel _zoomBar = null!; ColumnDefinition _rightCol = null!; GridSplitter _rightSplit = null!; double _rightWidth = 450;
    /// <summary>Skeda "Armimi" është hapur (ose hapet sapo elementi ta ketë): puna në sfond nuk e ndërton fletën.</summary>
    volatile bool _inBench;
    /// <summary>Armimi (versioni i tavolinës) me të cilin është ndërtuar fleta që duket.</summary>
    int _sheetsFor; bool _noSheets;
    /// <summary>Përdoruesi i la ndryshimet pa ruajtur: zbrapsja e tyre nuk kalon te tavolina e re.</summary>
    bool _forget;
    bool SheetsLate => Col || _fieldBench is not null ? _noSheets : _slabBench is { } sb ? _noSheets || sb.Dirty && _sheetsFor != sb.Version : _wallBench is { } w ? _noSheets || w.Dirty && _sheetsFor != w.Version : _bench is { } b && (_noSheets || b.Dirty && _sheetsFor != b.Version);
    /// <summary>Elementi i hapur te tavolina e traut ose e murit dhe versioni i armimit të saj.</summary>
    string? BenchOn => _bench?.Key ?? _wallBench?.St.El.Id ?? _slabBench?.S.Id;
    int BenchVersion => _bench?.Version ?? _wallBench?.Version ?? _slabBench?.Version ?? 0;
    /// <summary>Si quhet në pyetje ajo që po ndryshohet: muri i tërë te dritarja "Armimi" (jo kati ku u hap).</summary>
    string? Edited => _wallBench is { } w ? $"MURI {w.Mark}" : _slabBench is { } s ? $"SOLETAVE · {s.FloorName}" : _view?.Title ?? _item?.Mark;
    bool BenchDirty => _bench?.Dirty == true || _wallBench?.Dirty == true || _slabBench?.Dirty == true;

    UIElement BenchPane()
    {
        var reset = Ui.Flat("Kthe automatikun"); reset.HorizontalAlignment = HorizontalAlignment.Left; reset.Margin = new Thickness(0, 6, 0, 0); reset.ToolTip = "Kthen vlerat e mësipërme te ato që zgjedh programi (ruhet me \"Ruaj ndryshimet\").";
        reset.Click += (_, _) =>
        {
            if (_session is null) return; var v = _values.Where(kv => EditSession.Meta(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
            PostUpdate(v).ContinueWith(t => { if (t.Result is { } ev) _beamFields.ShowView(ev, keepEditors: false); }, TaskScheduler.FromCurrentSynchronizationContext());
        };
        _beamFields.UpdateAsync = PostUpdate; _benchPanel = new BeamBenchPanel(_beamFields, reset) { Guard = Guard, Done = _benchView.Grab }; _benchView.Guard = Guard; _benchView.CopyAsked += () => _benchPanel.Copying = !_benchPanel.Copying; _benchView.CopyOn = () => _benchPanel.Copying; _benchView.SaveAsked += () => Save(); _benchView.Visibility = Visibility.Collapsed; WallPane(); SlabPane(); FieldPane();
        _colPanel.Copy.Guard = Guard; _colPanel.Copy.Done = _colView.Grab; _colView.CopyAsked += () => _colPanel.Copy.Open = !_colPanel.Copy.Open; _colView.CopyOn = () => _colPanel.Copy.Open;
        _colView.Guard = Guard; _colView.SaveAsked += () => Save(); _colView.StoreyAsked += i => Guard("KATI", () => OpenStorey(i)); _colView.Released += () => { if (_colNext is { } n) { _colNext = null; if (_colBench is { } was && Same(was.Values, n.Values)) { n.Adopt(was); ShowColumn(n); } } }; _colView.Visibility = Visibility.Collapsed; return _benchView;
    }

    /// <summary>Skeda me të cilën hapet lloji: armimi kur e ka, përndryshe fleta.</summary>
    void FirstSegment() { _seg = Benched ? Bench : _seg == Bench ? "Fleta" : _seg; Segs(); Layout(); }

    /// <summary>Çfarë duket te "Armimi" dhe te fleta: te fleta e trarëve paneli i armimit hiqet, vendin e merr fleta.</summary>
    bool _fieldsLaid;      // radieri dhe pilotat janë në të njëjtën listë: rreshti tjetër mund të ketë tavolinë tjetër
    void Layout()
    {
        bool on = _seg == Bench; _inBench = on || _away; _fieldsLaid = OnFields; _slabView.Visibility = on && OnSlabs && !OnFields ? Visibility.Visible : Visibility.Collapsed; _wallView.Visibility = on && OnWalls ? Visibility.Visible : Visibility.Collapsed; _benchView.Visibility = on && !Col && !OnWalls && !OnSlabs && !OnFields ? Visibility.Visible : Visibility.Collapsed; _fieldView.Visibility = on && OnFields ? Visibility.Visible : Visibility.Collapsed; _colView.Visibility = on && Col ? Visibility.Visible : Visibility.Collapsed; foreach (var e in _sheetRows) e.Visibility = on || _seg == "3D" && e == _sheetRows[0] ? Visibility.Collapsed : Visibility.Visible; _zoomBar.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        _sheetText.Visibility = on ? Visibility.Collapsed : Visibility.Visible; _sheetPick.Visibility = !on && _sheets.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        bool det = DetailOn, fit = _fitOn && !det && !on && _seg != "3D"; _detPane.Visibility = det ? Visibility.Visible : Visibility.Collapsed; _fitPane.Visibility = fit ? Visibility.Visible : Visibility.Collapsed; _panelPane.Visibility = fit || det ? Visibility.Collapsed : Visibility.Visible; FitLook();
        ListLook(); bool right = on || !Benched || fit || det; if (right == _rightSplit.IsVisible && _rightCol.MinWidth > 0 == right) return;
        if (right) { _rightCol.MinWidth = 340; _rightCol.Width = new GridLength(_rightWidth); _rightSplit.Visibility = Visibility.Visible; }
        else { if (_rightCol.ActualWidth > 1) _rightWidth = _rightCol.ActualWidth; _rightCol.MinWidth = 0; _rightCol.Width = new GridLength(0); _rightSplit.Visibility = Visibility.Collapsed; }
    }

    // ================================================================= sfondi

    /// <summary>Armimi i paruajtur i tavolinës, për punën në sfond; null = asnjë ndryshim.</summary>
    Hand? Pending() => _session is not { } s ? null : _bench is { Dirty: true } b ? new(s.Ref, b.Result(), null) : _wallBench is { Dirty: true } w ? new(s.Ref, null, w.Result()) : _slabBench is { Dirty: true } q ? new(s.Ref, null, null, q.Result()) : null;
    sealed record Hand(string Ref, List<HandBeam>? Beams, List<HandWall>? Walls, List<HandSlab>? Slabs = null);
    void WHand(Hand? hand) { if (hand is null || _wSession is not { } s || s.Ref != hand.Ref) return; if (hand.Beams is { } b) s.SetHand(b); if (hand.Walls is { } w) s.SetWalls(w); if (hand.Slabs is { } q) s.SetSlabs(q); }
    void WBench(Snap snap, string? beam)
    {
        if (_wKind == Components.Columns) { snap.Col = _wSession is null ? null : ColumnBench.Of(_wSession, Session.Rules); return; }
        if (WallKind(_wKind) && _wItem is not null && _wBase is not null) { var at = _wSession?.Current ?? _wBase; snap.Wall = (beam is null ? null : WallBench.Open(at, Session.Rules, beam)) ?? WallBench.Open(at, Session.Rules, _wItem.ElementId); return; }
        if (_wItem is { } fi && FieldRef(fi)) { snap.Field = _wSession is null ? null : FieldBench.Of(_wSession); return; }
        if (SlabKind(_wKind) && _wItem is not null && _wBase is not null) { WSlab(snap, beam); return; }
        if (_wKind != Components.Beams || _wItem is null || _wBase is null) return; var p = _wSession?.Current ?? _wBase; snap.BenchAll = _wSession?.Hand; snap.Bench = (beam is null ? null : BeamBench.Open(p, Session.Rules, beam)) ?? BeamBench.Open(p, Session.Rules, _wItem.ElementId);
    }

    // ================================================================= shfaqja

    void TakeBench(Snap s)
    {
        if (_colBench is not null && !Col) ShowColumn(null); if (Col) { TakeColumn(s); return; }
        if (_wallBench is not null && !OnWalls) ShowWall(null); if (OnWalls) { TakeWall(s); return; }
        if (_slabBench is not null && (!OnSlabs || OnFields)) ShowSlab(null); if (_fieldBench is not null && !OnFields) ShowField(null); if (_seg == Bench && _fieldsLaid != OnFields) Layout(); if (OnFields) { TakeField(s); return; } if (OnSlabs) { TakeSlab(s); return; }
        if (!Benched) { if (_bench is not null) ShowBench(null); return; }
        if (s.Bench is { } b)
        {
            if (_bench is { } was && !_forget) b.Adopt(was); if (s.BenchSpan is { } i) b.GoTo(i); if (s.BenchUnsaved) b.Unsaved(s.BenchAll); _noSheets = true; ShowBench(b);
        }
        else if (s.Fresh || s.Saved) ShowBench(null);
        _forget = false;
    }

    /// <summary>Fleta e elementit të mëparshëm hiqet; e reja ndërtohet kur hapet skeda e saj.</summary>
    void LateSheets(Snap s)
    {
        if (s.Fresh || s.Saved || s.Items is not null) { if (!s.Saved) { _sheets.Clear(); _scenes.Clear(); _sheetIdx = -1; _sheetView.Show(null, false); FillSheetPick(); _sheetPick.Visibility = Visibility.Collapsed; } _viewFmt = new(); }
        _noSheets = true; _model3d = null; Segs(); if (_seg == "3D") Post3D(); else if (_seg != Bench) PostSheets();
    }

    void ShowBench(BeamBench? b)
    {
        if (_bench is not null) _bench.Changed -= BenchChanged; _bench = b; if (b is not null) b.Changed += BenchChanged; _benchView.Show(b); _benchPanel.Show(b); RefreshRows();
        if (b is { Message.Length: > 0 }) _status.Text = b.Message; else if (b is not null && _status.Text == Hint) _status.Text = Tips;
    }

    void BenchChanged()
    {
        if (_bench is not { } b) return; if (b.Dirty && !_dirty) _dirty = true; if (b.Dirty) _model3d = null; if (b.Message.Length > 0) _status.Text = b.Message;
        RefreshRows();
    }

    // ================================================================= segmentet te lista

    StackPanel? _segRows; bool _segQueued;
    void RefreshRows() { if (_segQueued) return; _segQueued = true; Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { _segQueued = false; FillSegments(); })); }
    /// <summary>Trau i zgjedhur hapet te lista në segmentet e tij: një klik e çon te segmenti.</summary>
    UIElement SegmentRows(ComponentItem it) { _segRows = new StackPanel { Margin = new Thickness(0, 5, 0, 2), Tag = it }; FillSegments(); return _segRows; }
    void FillSegments()
    {
        if (_segRows is not { } p) return; p.Children.Clear(); if (Col) { FillStoreys(p); return; } if (OnWalls) { FillWall(p); return; } if (OnFields) { FillScopes(p); return; } if (OnSlabs) { FillLayers(p); return; } if (_bench is not { } b || p.Tag is not ComponentItem it || !it.Ids.Contains(b.Key)) return;
        foreach (var sp in b.Ln.Spans)
        {
            int i = sp.I; bool on = i == b.Span; var st = b.Check(i).Status; bool hand = b.HandSpan(i); var g = new DockPanel(); g.Children.Add(Ui.Dot(st == Status.Fail ? Ui.Red : st == Status.NoRebar ? Ui.Grey : hand ? Blue : Ui.Green, 7));
            g.Children.Add(Ui.T(sp.Label(b.Mark), 12, true, on ? Ui.DarkRed : Ui.Ink, new Thickness(7, 0, 0, 0))); g.Children.Add(Ui.T(string.Join(" · ", b.SpanText(i).Split(" · ").Where((_, k) => k != 1)) + (hand ? " · me dorë" : ""), 11, false, Ui.Sub, new Thickness(6, 0, 0, 0)));
            var x = new Button { Content = g, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 4, 3), BorderThickness = new Thickness(on ? 2 : 0, 0, 0, 0), BorderBrush = Ui.B(Ui.Red), Background = on ? Brushes.White : Brushes.Transparent, Cursor = Cursors.Hand, Focusable = false };
            AutomationProperties.SetName(x, "segmenti " + sp.Label(b.Mark)); AutomationProperties.SetAutomationId(x, $"segmenti{i + 1}"); x.Click += (_, e) => { e.Handled = true; Guard("SEGMENTI", () => { if (_seg != Bench) Segment(Bench); b.GoTo(i); _benchView.Grab(); }); }; p.Children.Add(x);
        }
    }
    static readonly Color Blue = Color.FromRgb(21, 101, 192);
}
