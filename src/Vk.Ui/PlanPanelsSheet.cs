using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Puna mbi fletën K-SP: shkalla, formati, pjesa e planit që duket (prerja e pamjes), vendi i planit, i legjendës dhe i çelësit, dhe kuotat
/// e përdoruesit. Fleta është e gjallë: çdo ndryshim i strukturës, i etiketave ose i kuotave duket menjëherë, dhe eksporti merr po atë.
/// </summary>
public sealed partial class PlanWindow
{
    /// <summary>Shihet fleta K-SP (jo fleta e një grope), ku punohet drejtpërdrejt.</summary>
    bool OnSheet => _seg == "Fleta" && _ed.OneDig is null;
    /// <summary>Po zgjidhet pjesa e planit që duket.</summary>
    bool _cropping;
    bool _onSheet; string _pageSeen = ""; (double Zoom, Point Pan, bool Whole)? _eye;
    /// <summary>Kodi i fletës së çdo kati, siç doli herën e fundit.</summary>
    readonly Dictionary<string, string> _codes = new();
    IReadOnlyList<string> _sheetWarn = Array.Empty<string>(); int _sheetCount;
    /// <summary>Fleta e plotë pret pak kur ndryshimet vijnë njëri pas tjetrit; plani vetë rifreskohet menjëherë.</summary>
    readonly DispatcherTimer _sheetWait = new() { Interval = TimeSpan.FromMilliseconds(350) };

    // ================================================================= hyrja dhe dalja

    void SyncSheet()
    {
        bool on = OnSheet; _cv.Visibility = _seg == "Plani" || on || OnPo ? Visibility.Visible : Visibility.Collapsed; _sv.Visibility = _seg == "Fleta" && !on ? Visibility.Visible : Visibility.Collapsed;
        if (on == _onSheet) return; _onSheet = on; CloseText(true);
        if (on)
        {
            _eye = _cv.Eye; _pageSeen = ""; if (_ed.Tool is not (PlanTool.Select or PlanTool.Dim or PlanTool.Text) || _ed.Busy) _ed.SetTool(PlanTool.Select);
            _cv.PickAxes(Array.Empty<string>()); _cv.SetNotes(true); return;
        }
        _sheetWait.Stop(); _sheetJob++; _cropping = false; _cv.SetCrop(null); _cv.SetNotes(false); Redraw(true);
    }

    /// <summary>Plani 1:100 pas fletës: aty ku ishte para se të hapej ajo.</summary>
    bool BackToPlan(IReadOnlyList<Prim> items, PlanNotePick pick, DrawingGroup? g, double w, AxisPick axes)
    {
        if (_cv.Paper is null && _cv.Scale == PlanEditor.TextScale) return false;
        _cv.ShowPaper(null, items, pick, (int)PlanEditor.TextScale, g, null, w, true, axes); if (_eye is { } e) _cv.Eye = e; _eye = null; return true;
    }

    // ================================================================= vizatimi

    /// <summary>Çfarë e ndryshon rregullimin e fletës (jo vetëm planin): zgjedhjet e fletës dhe kati.</summary>
    string PageState() => _ed.Floor is { } f ? $"{_level.Id}|{System.Text.Json.JsonSerializer.Serialize(_s.Notes.PageOf(f), VkJson.Options)}" : "";

    /// <summary>Fleta e katit të hapur: plani i tij menjëherë (kur fleta mbetet e njëjtë), pastaj gjithë fleta.</summary>
    void DrawSheet()
    {
        if (_cropping) { DrawCropPlan(false); return; }
        string now = PageState(); bool same = now == _pageSeen && _cv.Paper is not null; _pageSeen = now; _sheetWait.Stop();
        if (same) { DrawSheetPlan(); _sheetWait.Start(); } else DrawWholeSheet();
    }

    async void DrawSheetPlan()
    {
        if (_cv.Paper?.Plan is not { } on || _ed.Floor is not { } fl || !on.Floor.Has(_level)) return; int job = ++_drawJob; _jobs++; Busy();
        try
        {
            var (live, notes, r) = (_s.Live, _s.Notes.Clone(), _s.Rules.For(_s.Live.Info)); double w = _cv.MinW; bool edge = !notes.PageOf(fl).NoFrame;
            var res = await Task.Run(() => { var d = PlanSheet.View(live.Scope(fl.Tower), fl, on.Sc, r, on.Frame, out _, notes: notes, window: on.Window, edge: edge); return (d.Items, Pick: new PlanNotePick(d.Items, d.Notes, notes), G: SheetPainter.Build(d.Items, w)); });
            if (job != _drawJob || _closed || !OnSheet || _cropping || _cv.Paper is null) return;
            _cv.Show(res.Items, res.Pick, res.G, w, false); AfterSheet();
        }
        catch (Exception ex) { VkLog.Write("PLANI-FLETA", ex); Say("GABIM te fleta: " + ex.GetBaseException().Message); }
        finally { _jobs--; Busy(); }
    }

    async void DrawWholeSheet()
    {
        _sheetWait.Stop(); int job = ++_sheetJob; _jobs++; Busy();
        try
        {
            var p = PlanEdit.GeoClone(_s.Live); var r = _s.Rules; var notes = _s.Notes.Clone(); var lv = _level; double w = _cv.MinW;
            var res = await Task.Run(() =>
            {
                var l = Pipeline.PlanSheets(p, r, new List<string>(), 1, new SheetOptions { Plan = notes }); var pp = PlanPaper.Of(l, lv, p.Info);
                var codes = l.SelectMany(s => s.Plans.SelectMany(x => x.Floor.Levels.Concat(x.Floor.Twins)).Select(x => (x.Id, s.Code))).ToList();
                return (Paper: pp, Codes: codes, l.Count, Pick: new PlanNotePick(pp?.Plan.View.Items ?? (IReadOnlyList<Prim>)Array.Empty<Prim>(), pp?.Plan.View.Notes ?? new(), notes), G: pp is null ? null : SheetPainter.Build(pp.Plan.View.Items, w), Under: pp is null ? null : SheetPainter.Build(pp.Ground, w));
            });
            if (job != _sheetJob || _closed || !OnSheet || _cropping || lv != _level) return;
            _drawJob++; _codes.Clear(); foreach (var (id, code) in res.Codes) _codes.TryAdd(id, code);
            var was = _cv.Paper?.Page; _sheetCount = res.Count; _sheetWarn = res.Paper?.Sheet.Warnings.ToList() ?? new List<string>();
            bool fit = was is not { } a || res.Paper?.Page is not { } b || Math.Abs(a.MinX - b.MinX) + Math.Abs(a.MinY - b.MinY) + Math.Abs(a.MaxX - b.MaxX) + Math.Abs(a.MaxY - b.MaxY) > 1;
            _cv.ShowPaper(res.Paper, res.Paper?.Plan.View.Items ?? (IReadOnlyList<Prim>)Array.Empty<Prim>(), res.Pick, res.Paper?.Plan.Sc ?? (int)PlanEditor.TextScale, res.G, res.Under, w, fit);
            if (res.Paper is null) Say("Ky kat nuk ka ende fletë: del sapo të vizatohet elementi i parë."); AfterSheet();
        }
        catch (Exception ex) { VkLog.Write("PLANI-FLETA", ex); Say("GABIM te fleta: " + ex.GetBaseException().Message); }
        finally { _jobs--; Busy(); }
    }

    void AfterSheet() { if (_pickAfter is { } pa) { _pickAfter = null; _cv.PickNotes(pa); } Prompt(); Coords(); RefreshRight(); }

    /// <summary>"K-SP-03": fleta ku del kati; para se të hapet fleta, sipas radhës së kateve.</summary>
    string SheetCode(int floor) => _codes.TryGetValue(_level.Id, out var c) ? c : $"K-SP-{floor + 1:00}";

    // ================================================================= prerja e pamjes

    void StartCrop()
    {
        if (_ed.Floor is not { } fl || _cv.Paper is null) return; _ed.SetTool(PlanTool.Select); _cv.PickNote(null); _cropping = true; DrawCropPlan(true); ToolsRow(); RefreshRight(); Prompt(); _cv.Focus();
    }

    /// <summary>Kufiri i planit (mm reale) pa akset dhe kuotat: pjesa më e madhe që ka kuptim të duket.</summary>
    static Box CropAll(PlanSheet.Floor fl) { var b = PlanSheet.FloorBox(fl).Inflate(1000); return new Box(Math.Floor(b.MinX / 100) * 100, Math.Floor(b.MinY / 100) * 100, Math.Ceiling(b.MaxX / 100) * 100, Math.Ceiling(b.MaxY / 100) * 100); }

    async void DrawCropPlan(bool start)
    {
        if (_ed.Floor is not { } fl) return; int sc = _cv.Scale; int job = ++_drawJob; _sheetWait.Stop(); _sheetJob++; _jobs++; Busy();
        try
        {
            var (live, notes, r) = (_s.Live, _s.Notes.Clone(), _s.Rules.For(_s.Live.Info)); double w = _cv.MinW;
            var res = await Task.Run(() => { var d = PlanSheet.View(live.Scope(fl.Tower), fl, sc, r, null, out _, notes: notes); return (d.Items, Pick: new PlanNotePick(d.Items, d.Notes, notes), G: SheetPainter.Build(d.Items, w)); });
            if (job != _drawJob || _closed || !OnSheet || !_cropping) return; var now = _cv.Crop;
            _cv.ShowPaper(null, res.Items, res.Pick, sc, res.G, null, w, start); _cv.SetCrop(now ?? _s.Notes.PageOf(fl).Window ?? CropAll(fl)); RefreshRight(); Coords();
        }
        catch (Exception ex) { VkLog.Write("PLANI-PRERJA", ex); Say("GABIM te prerja e pamjes: " + ex.GetBaseException().Message); }
        finally { _jobs--; Busy(); }
    }

    /// <summary>Mbaron prerjen: me kutinë e zgjedhur, me gjithë planin, ose pa ndryshuar gjë.</summary>
    void EndCrop(bool apply, bool all = false)
    {
        if (!_cropping) return; var b = _cv.Crop; _cropping = false; _cv.SetCrop(null); _pageSeen = "";
        if (apply && _ed.Floor is { } fl && (all || b is not null))
        {
            var full = CropAll(fl); if (b is { } x && x.MinX <= full.MinX && x.MinY <= full.MinY && x.MaxX >= full.MaxX && x.MaxY >= full.MaxY) all = true;
            Page(g => g.Window = all ? null : b, all ? "Duket gjithë plani" : $"Pamja u pre: {Num.F(b!.Value.W / 1000, "0.00")} × {Num.F(b.Value.H / 1000, "0.00")} m");
        }
        else DrawWholeSheet();
        ToolsRow(); RefreshRight(); Prompt(); _cv.Focus();
    }

    void CropPanel()
    {
        Head("Prit pamjen", "çfarë duket në fletë"); if (_ed.Floor is not { } fl || _cv.Crop is not { } b) { _right.Children.Add(Hint("duke vizatuar…")); return; }
        var c = Card("Pjesa që duket"); void Set(Box n) { _cv.SetCrop(n); RefreshRight(); }
        c.Children.Add(Ui.Row("Gjerësia", Line(Num0("prerjaB", b.W, v => Set(new Box(b.Center.X - v / 2, b.MinY, b.Center.X + v / 2, b.MaxY)), 1000, 500000), Unit("cm")), null, LabelW));
        c.Children.Add(Ui.Row("Lartësia", Line(Num0("prerjaH", b.H, v => Set(new Box(b.MinX, b.Center.Y - v / 2, b.MaxX, b.Center.Y + v / 2)), 1000, 500000), Unit("cm")), null, LabelW));
        c.Children.Add(Ui.Row("Në letër", Ui.T($"{Num.F(b.W / _cv.Scale / 10, "0.0")} × {Num.F(b.H / _cv.Scale / 10, "0.0")} cm në 1:{_cv.Scale}", 12.5, true), null, LabelW));
        ScopeRow(c, fl); c.Children.Add(Hint("Zvarrit anët ose cepat; brenda kutisë e lëviz të gjithën; jashtë saj vizaton një kuti të re. Akset dhe kuotat e pjesës së prerë dalin vetë rreth saj."));
        var ok = Ui.Flat("Vendos prerjen (Enter)", primary: true); AutomationProperties.SetAutomationId(ok, "prerjaVendos"); ok.Click += (_, _) => Guard("PRERJA", () => EndCrop(true));
        var full = Ui.Flat("Gjithë plani"); AutomationProperties.SetAutomationId(full, "prerjaGjithe"); full.Click += (_, _) => Guard("PRERJA", () => EndCrop(true, true)); var no = Ui.Flat("Anulo (Esc)"); no.Click += (_, _) => Guard("PRERJA", () => EndCrop(false));
        full.Margin = no.Margin = new Thickness(8, 0, 0, 0); _rightFoot.Children.Add(Line(ok, full, no));
    }

    // ================================================================= paneli i fletës

    /// <summary>Ndryshon fletën e katit (ose të gjitha, kur nuk ka të vetën) si një veprim që zbrapset.</summary>
    void Page(Action<PlanPage> f, string say = "") { if (_ed.Floor is not { } fl) return; _s.EditNotes(x => x.EditPage(fl, f)); NotesChanged(); if (say.Length > 0) Say(say + (_s.Notes.OwnPage(fl) || SheetFloors(fl) < 2 ? "" : " · te të gjitha planet") + " (Ctrl+Z e kthen)."); }
    int SheetFloors(PlanSheet.Floor fl) => _s.Floors().Count(f => f.Tower == fl.Tower);

    // ---------------------------------------------------------------- "Optimizo fletët"

    SheetFitPanel? _fitCard; bool _fitOpen;
    /// <summary>"Optimizo fletët" nën kartelën e fletës, e palosur; planet e mbajnë zgjedhjen te shënimet e veta, me Ctrl+Z.</summary>
    void FitCard()
    {
        var b = Ui.Flat("Optimizo fletët " + (_fitOpen ? "▴" : "▾")); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.Margin = new Thickness(12, 0, 12, 10); b.ToolTip = "Të gjitha fletët në A3, A2 ose A1, ky lloj ose të gjitha."; AutomationProperties.SetAutomationId(b, "optimizo"); b.Click += (_, _) => Guard("OPTIMIZO", () => { _fitOpen = !_fitOpen; RefreshRight(); if (_fitOpen) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => _fitCard?.BringIntoView())); }); _right.Children.Add(b);
        if (!_fitOpen) return;
        _fitCard ??= new SheetFitPanel(new SheetFitPanel.Source { Own = () => ("planet", new[] { "K-SP", "K-KP", "K-GR", "K-PO" }), Model = FitModel, Options = () => { var o = Session.CopySheetOpt(); o.Plan = _s.Notes.Clone(); return o; }, Apply = FitApply, Guard = Guard });
        (_fitCard.Parent as Panel)?.Children.Remove(_fitCard); _right.Children.Add(_fitCard); string now = FitNow(); if (_fitFor != now) { _fitFor = now; _fitCard.Reset(); }
    }
    string _fitFor = "";
    string FitNow() => $"{_s.Version}|{_s.Notes.Fit}|{string.Join(",", _s.Notes.Fits?.Select(x => x.Key + x.Value) ?? Array.Empty<string>())}";
    /// <summary>Plani siç është tani, edhe i paruajtur, i armuar (llojet e tjera kanë nevojë për hekurin).</summary>
    VkProject FitModel() { var p = Vk.Core.Edit.RebarEditor.Clone(_s.Live, chosen: true); Pipeline.Detail(p, _s.Rules, new List<string>(), Session.Manual); return p; }
    void FitApply(IReadOnlyList<string> prefixes, string? target)
    {
        var mine = prefixes.Where(PlanNotes.Holds).ToList(); if (mine.Any(k => _s.Notes.FitOf(k) != target)) { _s.EditNotes(x => { foreach (var k in mine) x.SetFit(k, target); }); _fitFor = FitNow(); NotesChanged(); }
        var other = prefixes.Where(x => !PlanNotes.Holds(x)).ToList(); if (other.Count > 0) Session.SetFit(other, target); Say($"Fletët: {target ?? "Auto"} · {(other.Count > 0 ? "të gjitha llojet (Ctrl+Z e kthen te fletët e planit)" : "planet, piketimi, gërmimi, prerjet (Ctrl+Z e kthen)")}.");
    }
    void FitOutside(IReadOnlyList<string> prefixes, string? target) => Dispatcher.BeginInvoke(() => Guard("OPTIMIZO", () =>
    {
        if (_closed || !prefixes.Any(k => PlanNotes.Holds(k) && _s.Notes.FitOf(k) != target)) return; _s.EditNotes(x => { foreach (var k in prefixes.Where(PlanNotes.Holds)) x.SetFit(k, target); }); NotesChanged();
    }));

    void ScopeRow(StackPanel c, PlanSheet.Floor fl)
    {
        if (SheetFloors(fl) < 2) return; bool own = _s.Notes.OwnPage(fl);
        void Go(bool one) { if (one == own) return; _s.EditNotes(x => x.SplitPage(fl, one)); if (_cropping) { FillChanges(); SaveState(); RefreshRight(); } else NotesChanged(); }
        c.Children.Add(Ui.Row("Vlen për", Chips(("të gjitha planet", "fletaGjitha", !own, () => Go(false)), ("vetëm këtë", "fletaKjo", own, () => Go(true))), null, LabelW));
    }

    void SheetCards()
    {
        if (_cv.Paper is not { } pp || _ed.Floor is not { } fl) return; var g = _s.Notes.PageOf(fl); var on = pp.Plan;
        var c = Card("Fleta", $"{pp.Sheet.Code} · {_sheetCount} {(_sheetCount == 1 ? "fletë" : "fletë gjithsej")}"); ScopeRow(c, fl);
        var sc = new List<(string, string, bool, Action)> { (g.Sc == 0 ? $"Auto (1:{on.Sc})" : "Auto", "shkallaAuto", g.Sc == 0, () => Page(x => x.Scale = 0, "Shkalla automatike")) };
        foreach (int k in PlanPage.Scales.Where(k => k != 125 || g.Sc == k)) sc.Add(($"1:{k}", $"shkalla{k}", g.Sc == k, () => Page(x => x.Scale = k, $"Shkalla 1:{k}")));
        c.Children.Add(Under("Shkalla", Chips(sc.ToArray())));
        c.Children.Add(Ui.Row("Tjetër", Line(Unit("1 :"), Dbl("shkallaTjeter", on.Sc, v => Page(x => x.Scale = (int)Math.Round(v), $"Shkalla 1:{Math.Round(v)}"), 20, 500)), null, LabelW));
        var fm = new List<(string, string, bool, Action)> { (g.Sheet is null ? $"Auto ({pp.Sheet.Format.Name.Split(' ')[0]})" : "Auto", "formatiAuto", g.Sheet is null, () => Page(x => x.Format = null, "Fleta më e vogël që e nxë")) };
        foreach (var (k, _) in PlanPage.Formats_) fm.Add((k, "formati" + k, g.Sheet is not null && string.Equals(g.Format, k, StringComparison.OrdinalIgnoreCase), () => Page(x => x.Format = k, $"Fleta {k}")));
        c.Children.Add(Under("Formati", Chips(fm.ToArray())));
        foreach (var w in _sheetWarn) c.Children.Add(Wrap("⚠ " + w, Ui.Orange, 11.5));

        var v = Card("Pamja", g.Window is null ? "gjithë plani" : "e prerë");
        var crop = Ui.Flat(g.Window is null ? "Prit pamjen…" : "Ndrysho prerjen…"); AutomationProperties.SetAutomationId(crop, "fletaPrit"); crop.ToolTip = "Zgjidh me maus pjesën e planit që del në fletë"; crop.Click += (_, _) => Guard("PRERJA", StartCrop); var row = Line(crop);
        if (g.Window is { } win)
        {
            v.Children.Add(Ui.T($"{Num.F(win.W / 1000, "0.00")} × {Num.F(win.H / 1000, "0.00")} m", 12.5, true, null, new Thickness(0, 0, 0, 6)));
            var full = Ui.Flat("Gjithë plani"); AutomationProperties.SetAutomationId(full, "fletaGjithePlani"); full.Margin = new Thickness(8, 0, 0, 0); full.Click += (_, _) => Guard("PRERJA", () => Page(x => x.Window = null, "Duket gjithë plani")); ((StackPanel)row).Children.Add(full);
        }
        v.Children.Add(row); if (g.Window is not null) v.Children.Add(Check("vija e hollë rreth prerjes", "fletaKornize", !g.NoFrame, x => Page(q => q.NoFrame = !x)));
        if (Math.Abs(g.Dx) + Math.Abs(g.Dy) > 0.05) v.Children.Add(Line(Ui.T($"Plani i lëvizur {Num.F(g.Dx, "0")}; {Num.F(g.Dy, "0")} mm", 12), Pad(Link("ktheje në vend", "fletaMes", () => Page(x => x.Dx = x.Dy = 0, "Plani te vendi i programit")))));
        v.Children.Add(Hint("Doreza ✥ te cepi i planit e lëviz atë në letër; edhe legjenda dhe çelësi zvarriten vetë."));

        var d = Card("Çfarë del në fletë");
        d.Children.Add(Check("legjenda", "fletaLegjenda", !g.NoLegend, x => Page(q => q.NoLegend = !x))); d.Children.Add(Check("çelësi i kuotave", "fletaCelesi", !g.NoKey, x => Page(q => q.NoKey = !x)));
        if (SheetFloors(fl) > 1 && !_s.Notes.OwnPage(fl)) d.Children.Add(Check("një plan për fletë", "fletaNje", g.One, x => Page(q => q.One = x)));
        if (PlanPage.Shift(g.Legend).Len + PlanPage.Shift(g.Key).Len > 0.05) d.Children.Add(Link("Legjenda dhe çelësi te vendi i programit", "fletaPjeset", () => Page(x => x.Legend = x.Key = null)));
        if (_s.Notes.OwnPage(fl)) d.Children.Add(Link("Jepua këto zgjedhje të gjitha planeve", "fletaNdaj", () => { _s.EditNotes(x => x.SharePage(_s.Floors(), fl)); NotesChanged(); Say("Të gjitha planet kanë tani të njëjtën shkallë, format dhe prerje (Ctrl+Z e kthen)."); }));
        if (!g.Auto) d.Children.Add(Link("Fleta si e bën programi", "fletaAuto", () => { _s.EditNotes(x => x.AutoPage(fl)); NotesChanged(); }));

        FitCard();
        var k0 = Card("Kuotat", "të miat"); var dm = Ui.Flat("+ Kuotë"); AutomationProperties.SetAutomationId(dm, "fletaKuote"); dm.HorizontalAlignment = HorizontalAlignment.Left; dm.Click += (_, _) => Guard("KUOTA", StartDims); k0.Children.Add(dm);
        k0.Children.Add(Hint("Kliko elementin dhe vendin: kuota del paralele me të. Klik mbi një kuotë të planit dhe Del e fshin vetëm atë; Shift+Del gjithë rreshtin."));
    }

    /// <summary>Emri sipër dhe zgjedhjet poshtë tij, kur ato nuk nxënë në një rresht me emrin.</summary>
    static UIElement Under(string name, UIElement e) => Col(Ui.T(name, 12.5, false, Ui.Sub, new Thickness(0, 7, 0, 3)), e);
    static UIElement Pad(FrameworkElement e) { e.Margin = new Thickness(8, 0, 0, 0); return e; }

    /// <summary>Plani, legjenda ose çelësi u zvarrit në letër.</summary>
    void PartMoved(string k, P2 v) => Page(g =>
    {
        if (k == PlanCanvas.PlanPart) { g.Dx = Math.Round(g.Dx + v.X, 1); g.Dy = Math.Round(g.Dy + v.Y, 1); }
        else if (k == SheetPart.Legend) g.Legend = PlanPage.Pack(PlanPage.Shift(g.Legend) + v); else if (k == SheetPart.Key) g.Key = PlanPage.Pack(PlanPage.Shift(g.Key) + v);
    }, $"{(k == PlanCanvas.PlanPart ? "Plani" : k == SheetPart.Legend ? "Legjenda" : "Çelësi i kuotave")}: {Num.F(v.X, "0")}; {Num.F(v.Y, "0")} mm në letër");

    void OtherPlan(PlanSheet.Floor f) { if (_s.Live.Levels.FirstOrDefault(l => l.Id == f.Levels[0].Id) is { } l) OpenLevel(l, false); }

    // ================================================================= kuotat e përdoruesit

    /// <summary>Mjeti "Kuotë", te plani ose te fleta; elementet e zgjedhura maten menjëherë.</summary>
    void StartDims()
    {
        CloseText(true); EndCrop(false); if (!OnSheet) { if (_seg != "Plani") Segment("Plani"); if (_cv.NotesOn) NotesMode(false); }
        _ed.StartDim(); ToolsRow(); RefreshRight(); Prompt(); _cv.Focus();
    }

    void DimsChanged() { NotesChanged(); if (_ed.Message.Length > 0) Say(_ed.Message); }

    static readonly double[] DimHeights = { 1.8, 2, 2.5, 3.5 };
    UIElement DimSizes(double now, Action<double> set) => Chips(DimHeights.Select(h => (Num.F(h, "0.#") + " mm", "kuotaH" + Num.F(h, "0.#").Replace(".", "_"), Math.Abs(h - now) < 0.01, (Action)(() => set(h)))).ToArray());
    UIElement DimWhat(DimPoints now, Action<DimPoints> set) => Chips(("Faqet", "kuotaFaqet", now == DimPoints.Faces, () => set(DimPoints.Faces)), ("Qendrat", "kuotaQendrat", now == DimPoints.Centres, () => set(DimPoints.Centres)), ("Gjithsej", "kuotaGjithsej", now == DimPoints.Total, () => set(DimPoints.Total)));

    void NewDimPanel(Action<Action> set)
    {
        var c = Card("Kuota"); c.Children.Add(Ui.Row("Mat", DimWhat(_ed.DimPoints, v => set(() => _ed.DimPoints = v)), null, LabelW));
        bool across = _ed.DimDraft?.Across ?? _ed.DimAcross ?? false; if (_ed.DimEls.Count > 0) c.Children.Add(Ui.Row("Drejtimi", Chips(("Përgjatë", "kuotaPergjate", !across, () => { if (across) set(_ed.DimTurn); }), ("Tërthor", "kuotaTerthor", across, () => { if (!across) set(_ed.DimTurn); })), null, LabelW));
        if (_ed.DimEls.Count > 0) c.Children.Add(Ui.Row("Elementet", Wrap(string.Join(" · ", _ed.DimEls.Take(8).Select(DimName)) + (_ed.DimEls.Count > 8 ? " …" : ""), null, 12), null, LabelW));
        c.Children.Add(Hint("1. Kliko elementin: tra, mur, kolonë, soletë ose aks. 2. Kliko edhe të tjerë, kur do t'i masësh bashkë. 3. Kliko vendin e kuotës. Është gjithmonë paralele me të parin; Tab e kthen tërthor, Esc nis nga fillimi."));
        c.Children.Add(Hint("Kur elementi lëviz ose ndryshon përmasa, kuota matet vetë përsëri. Del njësoj në fletë, DWG dhe PDF."));
    }

    string DimName(string id) => id.StartsWith(PlanDim.AxisPrefix, StringComparison.Ordinal) ? "aksi " + (_s.Live.Grids.FirstOrDefault(g => PlanNotes.AxisKey(g) == id[PlanDim.AxisPrefix.Length..])?.Name ?? "?") : _s.Live.Elements.FirstOrDefault(e => e.Id == id) is { } e ? _s.Name(e) : "?";

    /// <summary>Kuota (ose kuotat) e përdoruesit që është zgjedhur.</summary>
    void DimCards(IReadOnlyList<PlanDim> l)
    {
        var t = l[0]; void Each(Action<PlanDim> f) => _ed.EditDims(n => { foreach (var x in l) if (n.DimOf(x.Key) is { } y) f(y); });
        var c = Card(l.Count > 1 ? $"{l.Count} kuota të miat" : "Kuota ime"); c.Children.Add(Ui.Row("Mat", DimWhat(t.Points, v => Each(x => x.Points = v)), null, LabelW));
        if (l.Count == 1) { c.Children.Add(Ui.Row("Drejtimi", Chips(("Përgjatë", "kuotaPergjate", !t.Across, () => Each(x => x.Across = false)), ("Tërthor", "kuotaTerthor", t.Across, () => Each(x => x.Across = true))), null, LabelW)); c.Children.Add(Ui.Row("Elementet", Wrap(string.Join(" · ", t.Els.Take(8).Select(DimName)) + (t.Els.Count > 8 ? " …" : ""), null, 12), null, LabelW)); }
        c.Children.Add(Ui.Row("Shkrimi", DimSizes(t.TextH, h => Each(x => x.H = Math.Abs(h - PlanDim.H0) < 0.01 ? 0 : h)), null, LabelW)); c.Children.Add(Hint("Zvarrite: lëviz paralel me elementin. Del fshin vetëm kuotën e klikuar, Shift+Del të gjithën.")); if (l.Any(x => x.Gone is { Count: > 0 })) c.Children.Add(Link("Ktheji kuotat e fshira të rreshtit", "kuotaKthe", () => Each(x => x.Gone = null)));
    }

    void DimsPanel(IReadOnlyList<PlanDim> l)
    {
        Head(l.Count > 1 ? $"{l.Count} kuota" : "Kuotë", _level.Name); DimCards(l);
        var del = Ui.Flat(l.Count > 1 || _cv.DimRow < 2 ? "Fshi (Del)" : "Fshi rreshtin (Shift+Del)", outlineRed: true); del.Click += (_, _) => Guard("KUOTA", () => NoteKey(Key.Delete, true)); AutomationProperties.SetAutomationId(del, "kuotaFshi"); _rightFoot.Children.Add(del);
    }

    /// <summary>Del mbi një rresht kuotash: vetëm kuota e klikuar; false = fiket i gjithë rreshti.</summary>
    bool DropOneDim()
    {
        if (_cv.Notes.Count != 1 || _cv.Note is not { } n || _cv.DimHit is not { } q || _cv.DimRow < 2) return false;
        int left = _cv.DimRow - 1, sc = _cv.Scale; _s.EditNotes(x => x.DropDim(n, q, sc, left)); NotesChanged(); Say($"Kuota {q.Value} u fshi; të tjerat e rreshtit mbeten (Ctrl+Z e kthen, Shift+Del fik gjithë rreshtin)."); return true;
    }
}
