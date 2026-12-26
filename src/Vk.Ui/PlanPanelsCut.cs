using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Box = Vk.Core.Box;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Mënyra "Prerjet": vija 1-1 në plan dhe prerja e gjallë pranë saj. Majtas prerjet dhe katet që dalin, djathtas vija, shënimet dhe fleta K-PO.
/// </summary>
public sealed partial class PlanWindow
{
    const string PoSeg = "Prerjet";
    bool OnPo => _seg == PoSeg;
    /// <summary>0 vetëm plani · 1 plani dhe prerja · 2 vetëm prerja (gjithë fleta).</summary>
    int _poLook = 1;
    readonly SheetView _po = new() { AllowMove = true, Placeholder = "" }; readonly Border _poPane = new() { Visibility = Visibility.Collapsed, BorderBrush = Ui.B(Edge), BorderThickness = new Thickness(1, 0, 0, 0) };
    readonly TextBlock _poHead = Ui.T("", 13, true, null, new Thickness(12, 6, 8, 6)), _poNote = Ui.T("", 11.5, false, Ui.Sub, new Thickness(0, 7, 10, 6));
    readonly GridSplitter _poSplit = new() { Width = 4, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Ui.B(Color.FromRgb(214, 214, 214)), Visibility = Visibility.Collapsed };
    readonly StackPanel _poList = new(); Border _poLeft = null!; Action? _ribFit;
    // ---------------- prerja e gjallë: një punë njëkohësisht, vlen gjithmonë gjendja e fundit
    bool _poRun, _poAgain, _poTouched; string _poSeen = "", _poGhost = "", _poId = ""; Sheet? _poSheet; CutSheet.Parts? _poParts;
    (VkProject P, List<ElSolid> L)? _poSolids; (VkProject P, CutNames N)? _poNames; (VkProject P, string Key, CutModel M)? _poModel; BarDesigns? _poDesigns; string _poShows = "";

    // ================================================================= pamja

    /// <summary>Plani majtas dhe prerja djathtas brenda së njëjtës pamje; ndarja lëviz me maus.</summary>
    void PoView()
    {
        foreach (var w in new[] { new GridLength(1, GridUnitType.Star), GridLength.Auto, new GridLength(0) }) _views.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        var head = new DockPanel { Background = Brushes.White }; DockPanel.SetDock(_poNote, Dock.Right); head.Children.Add(_poNote); _poHead.TextTrimming = TextTrimming.CharacterEllipsis; head.Children.Add(_poHead);
        var d = new DockPanel(); var top = new Border { Child = head, BorderBrush = Ui.B(Color.FromRgb(230, 230, 230)), BorderThickness = new Thickness(0, 0, 0, 1) }; DockPanel.SetDock(top, Dock.Top); d.Children.Add(top); d.Children.Add(_po); _poPane.Child = d;
        Grid.SetColumn(_poSplit, 1); Grid.SetColumn(_poPane, 2); _views.Children.Add(_poSplit); _views.Children.Add(_poPane); AutomationProperties.SetAutomationId(_po, "poFleta"); AutomationProperties.SetAutomationId(_poHead, "poKoka");
        _po.PreviewMouseDown += (_, _) => _poTouched = true; _cv.PreviewMouseDown += (_, _) => _poTouched = false;
        _po.UndoAsked += () => Guard("PRERJET", Undo); _po.BoxingChanged += () => Guard("PRERJET", () => { ToolsRow(); Prompt(); });
        _po.BlocksMoved += m => Guard("PRERJET", () => PoMoved(m)); _po.BlocksDeleted += l => Guard("PRERJET", () => PoDeleted(l)); _po.BlockOpened += (k, q) => Guard("PRERJET", () => PoOpened(k, q)); _po.BoxDrawn += b => Guard("PRERJET", () => PoBox(b));
    }

    /// <summary>Lista e prerjeve dhe katet, mbi panelin majtas.</summary>
    Border PoLeft() => _poLeft = new Border { Child = new ScrollViewer { Content = _poList, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }, Background = Brushes.White, Visibility = Visibility.Collapsed };

    void PoLayout()
    {
        bool on = OnPo; var c = _views.ColumnDefinitions; bool plan = !on || _poLook != 2, cut = on && _poLook != 0; double was = _views.ActualWidth;
        c[0].Width = plan ? new GridLength(1, GridUnitType.Star) : new GridLength(0); c[2].Width = cut ? new GridLength(plan ? 1.35 : 1, GridUnitType.Star) : new GridLength(0); c[0].MinWidth = on && plan && cut ? 220 : 0; c[2].MinWidth = on && plan && cut ? 260 : 0;
        _poPane.Visibility = cut ? Visibility.Visible : Visibility.Collapsed; _poSplit.Visibility = plan && cut ? Visibility.Visible : Visibility.Collapsed; if (on) _cv.Visibility = plan ? Visibility.Visible : Visibility.Collapsed; _poLeft.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (!cut) _po.Boxing = false; _poTouched = cut && !plan;
    }

    /// <summary>Hyrja dhe dalja nga mënyra, para se të vizatohen shiriti dhe panelet.</summary>
    void PoSync(string was)
    {
        if (OnPo == (was == PoSeg)) return; _rib.Clear();
        if (OnPo)
        {
            EndCrop(false); CloseText(true); if (_cv.NotesMode) NotesMode(false); if (_stage > 0) { if (_ed.LinksOn) ShowLinks(false); Stage(0); } _cv.PickAxes(Array.Empty<string>()); _ed.CutsMode = true; if (_ed.AllCuts.Count == 0) { _ed.CutBreaks = false; _ed.SetTool(PlanTool.Cut); } FillPo();
        }
        else { _ed.CutsMode = false; _po.Boxing = false; _poGhost = ""; }
        PoLayout(); if (OnPo) Dispatcher.BeginInvoke(() => { if (OnPo && _cv.IsVisible) _cv.Fit(); }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    void PoLookTo(int k) { _poLook = k; PoLayout(); _poSeen = ""; Dispatcher.BeginInvoke(() => { if (!OnPo) return; if (_cv.IsVisible) _cv.Fit(); PoFit(); }, System.Windows.Threading.DispatcherPriority.Loaded); DrawPo(); }

    /// <summary>Pranë planit duket vetë prerja; e vetme, gjithë fleta.</summary>
    void PoFit()
    {
        if (_po.Scene is not { } sc) return; if (_poLook == 1 && PoKey(sc, "prerja") is { } k && sc.Boxes[k] is { IsEmpty: false } b) { b.Inflate(4); _po.FitBox(b); } else _po.Fit();
    }
    /// <summary>Blloku i prerjes së hapur: te fletët e optimizuara emri ka përpara çelësin e fletës.</summary>
    string? PoKey(SheetScene sc, string block) { string own = _ed.OneCut is { } c && _ed.OnePage is { } pg ? $"{c.Id}.{pg.Id} · {block}" : block; return sc.Boxes.Keys.FirstOrDefault(k => k == own) ?? sc.Boxes.Keys.FirstOrDefault(k => k == block) ?? sc.Boxes.Keys.FirstOrDefault(k => k.EndsWith("· " + block)); }

    // ================================================================= prerja e gjallë

    static string Stamp(ObjectCut c) => $"{string.Join(";", c.P.Select(q => $"{q.X:0.0},{q.Y:0.0}"))}|{c.Flip}|{c.Depth:0}";

    /// <summary>
    /// Prerja nga modeli. Gjatë zvarritjes del pa armim; me armim pritet deri sa ndryshimet e fundit të jenë armuar.
    /// </summary>
    async void DrawPo()
    {
        if (!OnPo || _closed) return; if (_poRun) { _poAgain = true; return; }
        _poRun = true; _jobs++; Busy();
        try
        {
            do
            {
                _poAgain = false; var ghost = _ed.GhostCut; var c = (ghost ?? _ed.OneCut)?.Copy(); if (_poLook == 0) break; if (ghost is null && _ed.Tool == PlanTool.Cut && _ed.AllCuts.Count == 0 || c is null || c.Error.Length > 0) { if (ghost is null) { _poSheet = null; _poParts = null; _po.Show(null, false); _poSeen = ""; _po.Placeholder = _ed.AllCuts.Count == 0 ? "Kliko dy pika në plan:\nprerja del këtu." : ""; PoTitle(); } break; }
                bool draft = ghost is not null, fresh = _built is not null && _builtFor == _s.Version; var p = fresh ? _built!.Value.P : _s.Live; var notes = _s.Notes.Clone(); var r = _s.Rules.For(p.Info);
                var pg = (_ed.Tool == PlanTool.Cut && draft ? new CutPage() : _ed.OnePage)?.Copy(); if (pg is null) break; bool wait = pg.Bars && (!fresh || draft); if (wait) pg.Bars = false; if (draft) pg.Details = new();
                var code = _ed.OneCut is { } o && _ed.OnePage is { } q ? _ed.CutCode(o, q) : "K-PO"; string key = $"{c.Id}|{c.Name}|{Stamp(c)}", seen = $"{c.Id}.{pg.Id}|{_poLook}"; double w = SheetScene.MinW(_poLook == 1 ? 2 : 1);
                var (so, nm, md, dg) = (_poSolids, _poNames, _poModel, _poDesigns is { } g0 && ReferenceEquals(g0.P, p) ? _poDesigns : _poDesigns = new BarDesigns(p, r)); var have = _solidsFor == _s.Version ? _solids : null;
                var res = await Task.Run(() =>
                {
                    var l = so is { } a && ReferenceEquals(a.P, p) ? a.L : have is not null && !fresh ? have : Solids.Of(p, r, dg.Floors); var n = nm is { } b && ReferenceEquals(b.P, p) ? b.N : CutNames.From(p, r, dg.Floors); var m = md is { } x && ReferenceEquals(x.P, p) && x.Key == key ? x.M : CutModel.Of(p, r, c, l);
                    var parts = CutSheet.Prepare(p, r, c, pg, m, n, dg); var s = draft ? CutSheet.Make(p, r, c, pg, parts) : CutSheet.Live(p, r, notes, c, pg, parts, code); if (s is null) return (l, n, m, parts, s, sc: (SheetScene?)null); if (draft) s.Code = code; var sc = new SheetScene(s, p.Info); sc.Warm(w); return (l, n, m, parts, s, sc);
                });
                if (_closed) return; _poSolids = (p, res.l); _poNames = (p, res.n); _poModel = (p, key, res.m); if (!OnPo) break;
                if (_ed.GhostCut is null && draft && !_poAgain) _poAgain = true;     // zvarritja mbaroi ndërkohë
                bool keep = seen == _poSeen && _po.Scene is { } old && old.W == res.sc?.W && old.H == res.sc.H; _poSheet = res.s; _poParts = res.parts; _poId = draft ? "" : c.Id; _po.Show(res.sc, keep); if (!keep) { _poSeen = seen; PoFit(); } PoTitle(wait && !draft); // paneli rindërtohet vetëm kur ndryshon çfarë tregon: kutia ku po shkruhet nuk humbet
                string shows = $"{key}|{pg.Id}|{res.m.Levels.Count}|{res.parts.Runs.Count}|{res.s?.Scales}|{res.s?.Format.Name}|{string.Join(";", (res.parts.Shown ?? res.parts.Details).Select(d => $"{d.S0:0},{d.Z0:0},{d.Scale}"))}";
                if (!draft && shows != _poShows) { FillPo(); if (!_right.IsKeyboardFocusWithin) { _poShows = shows; RefreshRight(); } } else if (draft) _poShows = "";
            } while (_poAgain && !_closed);
        }
        catch (Exception ex) { VkLog.Write("PLANI-PRERJA", ex); Say("GABIM te prerja: " + ex.GetBaseException().Message); }
        finally { _poRun = false; _jobs--; Busy(); }
    }

    /// <summary>Fleta e prerjes që shihet, për provat: "K-PO-01 A1 50 hekura 40".</summary>
    internal string? CutSheetText => _poSheet is { } s ? $"{s.Code} {s.Format.Name} {s.Section?.Sc:0} hekura {_poParts?.Runs.Count ?? 0}" : null;

    void PoTitle(bool wait = false)
    {
        if (_poSheet is not { } s || _ed.OneCut is not { } c || _ed.OnePage is not { } pg) { _poHead.Text = _ed.GhostCut is { } g ? $"PRERJA {g.Title}" : ""; _poNote.Text = ""; return; }
        _poHead.Text = _ed.GhostCut is not null ? $"PRERJA {(_ed.Tool == PlanTool.Cut ? _ed.GhostCut : c).Title} · duke lëvizur" : $"{s.Code} · PRERJA {c.Title} · {pg.Text(_s.Live)} · {s.Scales} · {s.Format.Name}"; _poHead.ToolTip = _poHead.Text;
        _poNote.Foreground = Ui.B(wait ? Ui.Orange : Ui.Sub); _poNote.Text = wait ? "duke armuar ndryshimet…" : _po.Boxing ? "vizato kutinë e detajit" : "";
        AutomationProperties.SetHelpText(_po, $"{s.Code} {s.Format.Name} shkalla {s.Section?.Sc:0} elemente {_poParts?.Model.Pieces.Count} hekura {_poParts?.Runs.Count} detaje {(_poParts?.Shown ?? _poParts?.Details)?.Count}");
    }

    /// <summary>Redaktori lëvizi: vija që zvarritet rinovon prerjen, dhe butonat poshtë ndjekin gjendjen.</summary>
    void LivePo()
    {
        string g = _ed.GhostCut is { } c ? Stamp(c) : ""; if (g != _poGhost) { _poGhost = g; DrawPo(); }
        string st = $"{_ed.Tool}|{_ed.OneCut?.Id}|{_ed.OnePage?.Id}|{_ed.CutGoText}"; if (st == _rightState) { if (_go is not null) ActEnabled(); return; } _rightState = st; ToolsRow(); FillPo(); RefreshRight(); DrawPo();
    }

    void CutsChanged() => Guard("PRERJET", () => { FillPo(); SaveState(); _cv.InvalidateVisual(); if (!OnPo) return; RefreshRight(); ToolsRow(); DrawPo(); Say(_ed.Message); });

    // ================================================================= blloqet e fletës K-PO

    static string PoName(string block) => block.Contains(" · ") ? block[(block.LastIndexOf(" · ") + 3)..] : block;
    bool PoFitted() { if (_s.Notes.FitOf("K-PO") is not { } f) return false; Say($"Fletët K-PO janë optimizuar në {f}: vendosjen e bën programi. Te \"Fleta\" shtyp \"Auto\" për t'i lëvizur vetë."); _poSeen = ""; DrawPo(); return true; }

    void PoMoved(IReadOnlyDictionary<string, P2> m)
    {
        if (_poSheet is not { } s || PoFitted()) return; _ed.EditPage(x => { foreach (var (k, v) in m) x.Move(k, v, s.Format.Name); }, m.Count > 1 ? $"{m.Count} blloqe u lëvizën" : $"{m.Keys.First()} u lëviz", null);
    }

    void PoDeleted(IReadOnlyList<string> l)
    {
        if (PoFitted()) return; var auto = _poParts?.Shown ?? _poParts?.Details; int gone = 0;
        bool ok = _ed.EditPage(x =>
        {
            foreach (var n in l.Select(PoName).OrderByDescending(n => n))
                if (n.StartsWith("detaji ") && n.Length > 7) { x.Details ??= auto?.Select(d => d.Copy()).ToList() ?? new(); int i = n[7] - 'A'; if (i >= 0 && i < x.Details.Count) { x.Details.RemoveAt(i); gone++; } }
                else if (n == "vendndodhja") { x.Set(CutPage.Key, false); gone++; } else if (n == "tabela") { x.Set(CutPage.Table, false); gone++; }
        }, "u hoq " + string.Join(", ", l.Select(PoName)));
        if (gone == 0) { _ed.Undo(); Say("Prerja dhe legjenda mbeten; prerja hiqet nga lista majtas."); _poSeen = ""; DrawPo(); } else if (!ok) DrawPo();
    }

    /// <summary>Klik i dyfishtë mbi një kat të prerjes: del ai kat i zmadhuar, me armim.</summary>
    void PoOpened(string block, P2 q)
    {
        if (_poSheet?.Section is not { } at || PoName(block) != "prerja" || _po.Scene is not { } sc || !sc.Boxes.TryGetValue(block, out var b) || _poParts?.Model.Levels is not { Count: > 0 } lv) return;
        double z = at.At(b, q).Y; var l = lv.FirstOrDefault(x => x.Z + 100 >= z) ?? lv[^1]; if (_ed.OnePage is { } now && now.Bars && now.Levels is { } had && had.Count > 0 && l.Ids.Any(had.Contains) && lv.Count(x => x.Ids.Any(had.Contains)) == 1) { OpenStorey(l); return; } _ed.AddPage(true, l.Ids); AfterPage();
    }
    void OpenStorey(CutLevel l) { if (_s.Live.Levels.FirstOrDefault(x => l.Ids.Contains(x.Id)) is { } lv && lv.Id != _level.Id) OpenLevel(lv, false); }
    void AfterPage() { FillPo(); RefreshRight(); ToolsRow(); DrawPo(); Say(_ed.Message); }

    void PoBox(Box w)
    {
        if (_poSheet?.Section is not { } at || _po.Scene is not { } sc || PoKey(sc, "prerja") is not { } k) return; var b = sc.Boxes[k]; if (!b.Overlaps(w, 0)) { Say("Vizato kutinë mbi prerje."); return; }
        var a = at.At(b, w.Min); var c = at.At(b, w.Max); double wd = c.X - a.X, h = c.Y - a.Y; if (wd < 200 || h < 200) { Say("Kutia është shumë e vogël: të paktën 20 × 20 cm."); return; }
        // detaji del deri 18 cm i gjerë në letër
        int scale = SheetOptions.SectionScales.Append(50).OrderBy(s => s).FirstOrDefault(s => Math.Max(wd, h) / s <= 180); if (scale == 0) scale = 50; var now = _poParts?.Shown ?? _poParts?.Details; double R(double v) => Math.Round(v / 10) * 10;
        _ed.EditPage(x => { x.Details ??= now?.Select(d => d.Copy()).ToList() ?? new(); x.Details.Add(new CutDetail { S0 = R(a.X), Z0 = R(a.Y), S1 = R(c.X), Z1 = R(c.Y), Scale = scale }); }, $"+ detaj 1:{scale}");
    }

    // ================================================================= majtas

    void FillPo()
    {
        if (_poLeft is null || !OnPo) return; _poList.Children.Clear(); TextBlock Cap0(string s, double top) => Ui.T(s, 12, true, Color.FromRgb(51, 51, 51), new Thickness(16, top, 8, 8));
        _poList.Children.Add(Cap0("PRERJET E OBJEKTIT", 13)); bool draw = _ed.Tool == PlanTool.Cut;
        if (_ed.AllCuts.Count == 0) _poList.Children.Add(new TextBlock { Text = "Kliko dy pika në plan, ose merr një vijë të gatshme:", FontSize = 12, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 0, 12, 8) });
        foreach (var c in _ed.AllCuts)
        {
            bool one = c.Id == _ed.OneCut?.Id && !draw; var body = new StackPanel(); var top = new DockPanel { Margin = new Thickness(10, 8, 8, 4) };
            var no = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), BorderBrush = Ui.B(Blue), BorderThickness = new Thickness(1.6), Margin = new Thickness(0, 0, 9, 0), Child = Centre(Ui.T(c.Title, 11, true, Blue)) }; DockPanel.SetDock(no, Dock.Left); top.Children.Add(no);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; string at = _ed.CutText(c); tx.Children.Add(Ui.T($"Prerja {c.Title}", 13, true)); tx.Children.Add(new TextBlock { Text = at.Length > 0 ? at : $"L {Num.F(c.Length / 1000, "0.0")} m", FontSize = 11, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap }); top.Children.Add(tx); body.Children.Add(top);
            foreach (var pg in c.Pages)
            {
                bool on = one && pg.Id == _ed.OnePage?.Id; string code = _ed.CutCode(c, pg); var row = new DockPanel(); var cid = c.Id; var pid = pg.Id;
                var x = new Button { Content = "✕", Width = 22, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.B(Ui.Grey), Cursor = Cursors.Hand, ToolTip = c.Pages.Count > 1 ? "Hiq këtë fletë" : "Hiq prerjen", Focusable = false }; AutomationProperties.SetAutomationId(x, "poHiq_" + code); x.Click += (_, _) => Guard("PRERJET", () => { _ed.DeletePage(cid, pid); AfterPage(); }); DockPanel.SetDock(x, Dock.Right); row.Children.Add(x);
                var b = new Button { Content = new TextBlock { Text = $"{code}  ·  {pg.Text(_s.Live)}", TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Ui.B(on ? Ui.Red : Ui.Ink) }, HorizontalContentAlignment = HorizontalAlignment.Left, Background = Ui.B(on ? Ui.RedSoft : Colors.White), BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = Ui.B(on ? Ui.Red : Colors.White), Padding = new Thickness(9, 5, 4, 6), FontSize = 12, Cursor = Cursors.Hand, Focusable = false };
                AutomationProperties.SetAutomationId(b, "po_" + code); AutomationProperties.SetName(b, $"{code} {pg.Text(_s.Live)}{(on ? " hapur" : "")}"); b.Click += (_, _) => Guard("PRERJET", () => { _ed.SelectCut(cid, pid); AfterPage(); _cv.Focus(); }); row.Children.Add(b); body.Children.Add(row);
            }
            _poList.Children.Add(new Border { Child = body, BorderBrush = Ui.B(one ? Ui.Red : Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Margin = new Thickness(12, 0, 12, 8), Padding = new Thickness(0, 0, 0, 5), Background = Brushes.White });
        }
        var auto = new WrapPanel { Margin = new Thickness(12, 0, 8, 4) }; if (_ed.AllCuts.Count < 2) foreach (var (t, id, along) in new[] { ("+ Përgjatë objektit", "poPergjate", true), ("+ Tërthor", "poTerthor", false) }) auto.Children.Add(Id(Chip(t, false, () => Guard("PRERJET", () => { if (_ed.CutProposal(along) is { } n) _ed.AddCut(n); else Say("Nuk ka ende elemente për të prerë."); AfterPage(); _cv.Focus(); })), id)); _poList.Children.Add(auto);

        if (draw || _ed.OneCut is null || _ed.OnePage is not { } page) return; var lv = _poParts is { } pt && _poId == _ed.OneCut.Id ? pt.Model.Levels : new List<CutLevel>(); if (lv.Count == 0) return;
        _poList.Children.Add(new Border { Height = 1, Background = Ui.B(Ui.Line), Margin = new Thickness(0, 4, 0, 0) }); _poList.Children.Add(Cap0("KATET NË PRERJE", 11));
        foreach (var l in lv.OrderByDescending(l => l.Z))
        {
            bool on = page.Levels is null || l.Ids.Any(page.Levels.Contains); var row = new DockPanel { Margin = new Thickness(16, 1, 12, 1) }; var ids = l.Ids;
            var ck = new CheckBox { IsChecked = on, VerticalAlignment = VerticalAlignment.Center, Focusable = false, Margin = new Thickness(0, 0, 8, 0), ToolTip = "Shto ose hiq katin nga kjo fletë" }; AutomationProperties.SetAutomationId(ck, "poKati_" + l.Name.Replace(" ", "")); ck.Click += (_, _) => Guard("PRERJET", () => PoLevel(ids, ck.IsChecked == true, lv)); DockPanel.SetDock(ck, Dock.Left); row.Children.Add(ck);
            var z = Ui.T(Num.Level(l.Z), 11.5, false, Ui.Sub); z.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(z, Dock.Right); row.Children.Add(z);
            var nm = new Button { Content = Ui.T(l.Name, 12.5, on && page.Levels is not null, on ? Ui.Ink : Ui.Grey), HorizontalContentAlignment = HorizontalAlignment.Left, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0, 4, 0, 5), Cursor = Cursors.Hand, ToolTip = "Vetëm ky kat", Focusable = false }; AutomationProperties.SetAutomationId(nm, "poVetem_" + l.Name.Replace(" ", "")); nm.Click += (_, _) => Guard("PRERJET", () => _ed.EditPage(x => x.Levels = ids.ToList(), l.Name)); row.Children.Add(nm); _poList.Children.Add(row);
        }
        _poList.Children.Add(new TextBlock { Text = "Klik mbi emrin: vetëm ai kat. Klik i dyfishtë mbi një kat te prerja: fletë e re e atij kati, me armim.", FontSize = 11, Foreground = Ui.B(Ui.Grey), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 6, 12, 14) });
    }
    static UIElement Centre(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; return t; }

    void PoLevel(IReadOnlyList<string> ids, bool on, List<CutLevel> all)
    {
        var now = all.Where(l => _ed.OnePage!.Levels is not { } x || l.Ids.Any(x.Contains)).SelectMany(l => l.Ids).ToHashSet(); if (on) now.UnionWith(ids); else now.ExceptWith(ids); if (now.Count == 0) { Say("Duhet të paktën një kat."); FillPo(); return; }
        bool whole = all.All(l => l.Ids.Any(now.Contains)); _ed.EditPage(x => x.Levels = whole ? null : now.ToList(), "katet");
    }

    /// <summary>Një kat: ai që është hapur në plan, kur vija e pret; përndryshe i mesit.</summary>
    void PoOneLevel()
    {
        if (_poParts?.Model.Levels is not { Count: > 0 } lv) return; var l = lv.FirstOrDefault(x => x.Ids.Contains(_level.Id)) ?? lv.Where(x => x.Z > 0).DefaultIfEmpty(lv[^1]).First(); _ed.EditPage(x => x.Levels = l.Ids.ToList(), l.Name);
    }

    // ================================================================= shiriti

    void PoRibbon(Func<string, bool, bool, Panel> group, Action<Panel, string, string, string, string, Func<bool>, Action, string?> big, Action<Panel, string, string, string, Func<bool>, Action, string?> small)
    {
        bool Draw(bool br) => _ed.Tool == PlanTool.Cut && _ed.CutBreaks == br; void Cut(bool br) { _po.Boxing = false; if (_poLook == 2) PoLookTo(1); _ed.CutBreaks = br; _ed.SetTool(PlanTool.Cut); ToolsRow(); RefreshRight(); FillPo(); Prompt(); _cv.Focus(); }
        void Need(Action a) { if (_ed.OneCut is null) { Say("Vendos më parë vijën e prerjes."); return; } if (_ed.Tool == PlanTool.Cut) _ed.SetTool(PlanTool.Select); a(); ToolsRow(); FillPo(); RefreshRight(); }
        bool Page(Func<CutPage, bool> f) => _ed.Tool != PlanTool.Cut && _ed.OnePage is { } p && f(p);
        var v = group("Vija e prerjes", false, false);
        big(v, "prerje", "Prerja", "Prerja", "Vija e re e prerjes: dy pika në plan; Tab kthen drejtimin ku shikohet", () => Draw(false), () => Cut(false), "poVija");
        big(v, "thyerje", "Me thyerje", "Me thyerje", "Vija e re me thyerje: kliko kulmet, Enter e mbaron", () => Draw(true), () => Cut(true), "poThyerje");
        var w = group("Çfarë del në fletë", false, false);
        big(w, "gjithe", "Gjithë katet", "Gjithë katet", "Prerja e gjithë objektit, nga themeli te taraca", () => Page(p => p.Levels is null), () => Need(() => _ed.EditPage(x => x.Levels = null, "të gjitha katet")), "poGjithe");
        big(w, "njekat", "Një kat", "Një kat", "Vetëm kati që është hapur në plan; të tjerët zgjidhen majtas", () => Page(p => p.Levels is { Count: > 0 }), () => Need(PoOneLevel), "poNjeKat");
        big(w, "paarmim", "Pa armim", "Pa armim", "Betoni, përmasat, kuotat dhe etiketat", () => Page(p => !p.Bars), () => Need(() => _ed.EditPage(x => x.Bars = false, "pa armim")), "poPaArmim");
        big(w, "mearmim", "Me armim", "Me armim", "Hekuri i soletave, trarëve, kolonave dhe mureve aty ku kalon vija, me numrat dhe tabelën", () => Page(p => p.Bars), () => Need(() => _ed.EditPage(x => x.Bars = true, "me armim")), "poMeArmim");
        var d = group("Detaj", false, false);
        big(d, "detaj", "Detaj", "Detaj", "Vizato një kuti mbi prerje: ajo pjesë del e zmadhuar në fletë", () => _po.Boxing, () => Need(() => { if (_poLook == 0) PoLookTo(1); _po.Boxing = !_po.Boxing; PoTitle(); if (_po.Boxing) Say("Vizato me maus një kuti mbi prerje (Esc del)."); }), "poDetaj");
        var n = group("Ndrysho", true, true);
        small(n, "n-shiko", "Kthe shikimin", "Shikon nga ana tjetër e vijës (Tab)", () => false, () => Need(() => _ed.FlipCut()), "poKthe");
        small(n, "n-fshi", "Fshi prerjen", "Vija me të gjitha fletët e saj (Del)", () => false, () => Need(() => _ed.DeleteCut()), "poFshi");
        small(n, "n-zbraps", "Zbraps", "Ctrl+Z", () => false, Undo, "poZbraps");
        small(n, "n-perserit", "Përsërit", "Ctrl+Y", () => false, Redo, "poPerserit");
    }

    // ================================================================= djathtas

    void PoPanel()
    {
        if (_ed.Tool == PlanTool.Cut)
        {
            _rightHead.Children.Add(Ui.T($"Prerja {_s.Notes.NextCutName()}-{_s.Notes.NextCutName()}", 16, true)); var n = Card("Vija e re", _ed.CutBreaks ? "me thyerje" : "dy pika");
            n.Children.Add(Wrap(_ed.CutBreaks ? "Kliko kulmet e vijës; Enter e mbaron. Pjesët pingul me drejtimin e shikimit janë vetëm kalime." : "Kliko ku nis dhe ku mbaron vija. ORTO (F8) e mban drejt; numri i shkruar është gjatësia në cm."));
            n.Children.Add(Hint("Shigjetat tregojnë ku shikohet: Tab i kthen. Prerja duket e gjallë sapo vendoset pika e parë.")); return;
        }
        if (_ed.OneCut is not { } c || _ed.OnePage is not { } pg) { _rightHead.Children.Add(Ui.T("Prerjet e objektit", 16, true)); Card("Si punohet").Children.Add(Wrap("Shtyp ikonën \"Prerja\" dhe kliko dy pika në plan, ose merr një vijë të gatshme majtas.")); return; }
        string code = _ed.CutCode(c, pg); var head = new StackPanel(); head.Children.Add(Ui.T($"Prerja {c.Title}  ·  {pg.Text(_s.Live)}", 16, true)); head.Children.Add(Ui.T(_ed.CutText(c), 12, false, Ui.Sub, new Thickness(0, 2, 0, 0))); _rightHead.Children.Add(head);

        var v = Card("Vija", $"L {Num.F(c.Length / 1000, "0.00")} m"); v.Children.Add(Ui.Row("Emri", Line(Txt("poEmri", c.Name, 58, s => PoRename(s), "1, 2, A …"), Unit($"→ {c.Title}")), null, LabelW));
        if (_ed.CutAxis(c) is { } ax) v.Children.Add(Ui.Row("Nga aksi " + ax.G.Name, Line(Num0("poAksi", Math.Abs(ax.D), mm => _ed.SetCutAxis(mm), 0, 1e6), Unit("cm")), null, LabelW));
        // çipat mbajnë vendin: ndryshon vetëm cili është i ndezur
        string here = PlanEditor.LookName(c), there = PlanEditor.LookName(c, true); var look = new[] { (here, "poShikon", true, (Action)(() => { })), (there, "poShikonTjeter", false, (Action)(() => _ed.FlipCut())) }.OrderBy(q => "↑→".Contains(q.Item1[0]) ? 0 : 1).ToArray();
        v.Children.Add(Ui.Row("Shikon", Chips(look), null, LabelW));
        v.Children.Add(Ui.Row("Thellësia", Line(Num0("poThellesia", c.Depth > 0 ? c.Depth : ObjectCut.DepthDefault, mm => _ed.EditCut(x => x.Depth = mm, $"thellësia {Cm(mm)} cm"), 200, 1e6), Unit("cm"), Chips(("deri në fund", "poGjitheThellesia", c.Depth <= 0, () => _ed.EditCut(x => x.Depth = c.Depth <= 0 ? ObjectCut.DepthDefault : 0, "thellësia")))), null, LabelW));

        UIElement Parts(bool bars) { var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 }; foreach (var (k, name, b) in CutPage.Parts.Where(x => x.Bars == bars)) g.Children.Add(Check(name, "po-" + k, pg.On(k), on => _ed.EditPage(x => x.Set(k, on), (on ? "+ " : "− ") + name))); return g; }
        Card("Dimensionet dhe shënimet").Children.Add(Parts(false));
        if (pg.Bars) Card("Hekuri në prerje", _poParts is { Runs.Count: > 0 } rn ? $"{rn.Runs.Count} pozicione" : "").Children.Add(Parts(true));

        if (pg.Bars || pg.Details is { Count: > 0 })
        {
            var dt = Card("Detajet", pg.Details is null ? "vetë" : "me dorë"); var l = _poParts is not null && _poId == c.Id ? _poParts.Shown ?? _poParts.Details : pg.Details ?? new();
            void D(int i, Action<CutDetail>? f) => _ed.EditPage(x => { x.Details ??= l.Select(q => q.Copy()).ToList(); if (i >= x.Details.Count) return; if (f is null) x.Details.RemoveAt(i); else f(x.Details[i]); }, $"detaji {(char)('A' + i)}");
            for (int i = 0; i < l.Count; i++)
            {
                int k = i; var q = l[i]; var chips = new List<(string, string, bool, Action)>(); foreach (int s in new[] { 10, 20, 25, 50 }.Append(q.Scale).Distinct().OrderBy(s => s)) chips.Add(($"1:{s}", $"poDetaj{(char)('A' + i)}{s}", s == q.Scale, () => D(k, x => x.Scale = s))); chips.Add(("✕", $"poDetaj{(char)('A' + i)}Hiq", false, () => D(k, null)));
                dt.Children.Add(Ui.Row($"Detaji {(char)('A' + i)}", Chips(chips.ToArray()), null, 66));
            }
            if (pg.Details is null) dt.Children.Add(Hint("Programi zmadhon nyjat kryesore sa ka vend në fletë. Ikona \"Detaj\": vizato vetë kutinë.")); else dt.Children.Add(Link("Zgjidhi vetë programi", "poDetajetVete", () => _ed.EditPage(x => x.Details = null, "detajet vetë")));
        }

        var f = Card("Fleta", _poSheet is { } sh && _ed.GhostCut is null ? $"{code} · {sh.Scales} · {sh.Format.Name}" : code);
        if (_s.Notes.FitOf("K-PO") is { } fit) f.Children.Add(Wrap($"Fletët K-PO janë optimizuar në {fit}: shkalla, formati dhe vendosja dalin vetë.", Ui.Ink, 12)); 
        var sc = new List<(string, string, bool, Action)> { ("Auto", "poShkallaAuto", pg.Scale == 0, () => _ed.EditPage(x => x.Scale = 0, "shkalla automatike")) }; foreach (int k in new[] { 50, 75, 100, 150, 200 }.Append(pg.Scale).Where(k => k > 0).Distinct().OrderBy(k => k)) sc.Add(($"1:{k}", $"poShkalla{k}", pg.Scale == k, () => _ed.EditPage(x => x.Scale = k, $"1:{k}")));
        var fm = new List<(string, string, bool, Action)> { ("Auto", "poFormatiAuto", pg.Format is null, () => _ed.EditPage(x => x.Format = null, "formati automatik")) }; foreach (var (k, name) in new[] { ("A3", "A3"), ("A2H", "A2 horiz."), ("A2", "A2 vert."), ("A1", "A1 horiz."), ("A1V", "A1 vert."), ("A0", "A0") }) fm.Add((name, "poFormati" + k, string.Equals(pg.Format, k, StringComparison.OrdinalIgnoreCase), () => _ed.EditPage(x => x.Format = k, k)));
        f.Children.Add(Under("Shkalla e prerjes", Chips(sc.ToArray()))); f.Children.Add(Under("Formati", Chips(fm.ToArray()))); if (_poSheet is { } so) foreach (var w in so.Warnings) f.Children.Add(Wrap("⚠ " + w, Ui.Orange, 11.5));
        if (pg.Moves is { Count: > 0 }) f.Children.Add(Link("Ktheji pjesët e fletës në vend", "poVendet", () => _ed.EditPage(x => { x.Moves = null; x.MovedOn = null; }, "pjesët në vend"))); f.Children.Add(Hint("Prerja, detajet dhe tabela zvarriten mbi fletë; Del heq një detaj, tabelën ose vendndodhjen."));

        bool other = !pg.Bars; var add = Ui.Flat($"+ {c.Title} {(other ? "me armim" : "pa armim")}"); AutomationProperties.SetAutomationId(add, "poTjeter"); add.ToolTip = "Fletë tjetër nga e njëjta vijë; kjo mbetet si është"; add.Click += (_, _) => Guard("PRERJET", () => { _ed.AddPage(other, _ed.OnePage?.Levels); AfterPage(); });
        var o = Ui.Flat("Nxirr fletën…", primary: true); AutomationProperties.SetAutomationId(o, "poNxirr"); o.ToolTip = "DWG, DXF ose PDF; te AutoCAD vizatohet drejt"; o.Click += (_, _) => Guard("PRERJET", () => PoOut(new[] { $"PRERJA {c.Title}" })); foreach (var b in new[] { add, o }) { b.Padding = new Thickness(12, 6, 12, 7); b.Margin = new Thickness(4, 0, 4, 0); b.Focusable = false; _rightFoot.Children.Add(b); }
    }

    bool PoRename(string s)
    {
        s = s.Trim().Trim('-'); if (s.Length is 0 or > 3) { Say("Emri i prerjes: 1 deri 3 shenja (1, 2, A …)."); return false; } if (_ed.AllCuts.Any(x => x.Id != _ed.OneCut?.Id && string.Equals(x.Name, s, StringComparison.OrdinalIgnoreCase))) { Say($"Prerja {s}-{s} ekziston."); return false; } return _ed.EditCut(x => x.Name = s, "emri");
    }

    void PoOut(string[] marks)
    {
        if (Host.ExportSheets is { } ex && Host.Standalone) SaveFirst(async () => Say(await ex(this, Components.Plan, marks))); else if (Host.Design is { } d) SaveFirst(async () => Say(await d(Components.Plan, marks, false)));
    }
}
