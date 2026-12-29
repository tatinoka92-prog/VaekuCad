using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Hapi 1 i modulit "Modeli" (faqja e parë e PDF-së): hapësirat e akseve, rrjeta e kthyer ose me hark, katet me katin tip dhe materialet;
/// pranë planit katet në lartësi. Çdo vlerë zbatohet me Enter dhe zbrapset me Ctrl+Z.
/// </summary>
public sealed partial class PlanWindow
{
    /// <summary>Rrjeta që po plotësohet te karta "Rrjetë tjetër"; null = asnjë e zgjedhur.</summary>
    GridSet? _newGrid; string _gridKind = "", _gridX = "3×6.00", _gridY = "2×5.50";
    readonly LevelStrip _strip = new();
    Border? _stripBox;

    /// <summary>Hyn te hapi 1 nga jashtë: projekti i ri bosh hapet këtu.</summary>
    public static void ShowAxes() { if (Show() is { } w) w.Guard("AKSET", () => w.Tool(PlanTool.Axis)); }

    void AxisPanel()
    {
        Head("Akset dhe katet", _s.Live.Levels.Count > 0 ? _level.Name : "");
        if (_ed.SelGrid is { } g) GridCard(g);
        string tw = _level.Tower; var fam = PlanGrids.Families(_s.Live).Where(f => f.Tower.Length == 0 || f.Tower == tw).ToList(); int n = 0;
        foreach (var f in fam) SpansCard(f, n++);
        if (_s.Live.Elements.Count > 0) _right.Children.Add(new Border { Margin = new Thickness(18, -2, 12, 8), Child = Check("elementet ndjekin aksin që lëviz", "aksiNdjek", _ed.AxisFollow, v => _ed.AxisFollow = v) });
        OtherGrid(); LevelsCard(); MaterialsCard();
    }

    /// <summary>Kuti teksti që zbatohet me Enter ose kur largohesh prej saj; kur nuk pranohet, mbetet si ishte.</summary>
    TextBox Txt(string id, string text, double w, Func<string, bool> set, string? tip = null)
    {
        var t = new TextBox { Text = text, Height = 26, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 0, 4, 0), FontWeight = FontWeights.SemiBold, ToolTip = tip }; if (w > 0) t.Width = w; AutomationProperties.SetAutomationId(t, id);
        string was = text; bool busy = false;
        void Go() { if (busy || t.Text.Trim() == was) return; busy = true; string now = t.Text.Trim(); Guard("VLERA", () => { if (set(now)) was = now; else { string why = _ed.Message; t.Text = was; if (why.Length > 0) Say(why); } }); busy = false; }
        t.LostKeyboardFocus += (_, _) => Go(); t.GotKeyboardFocus += (_, _) => t.SelectAll();
        t.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Go(); _cv.Focus(); } if (e.Key == Key.Escape) { t.Text = was; _cv.Focus(); e.Handled = true; } };
        return t;
    }

    /// <summary>Etiketa, fusha që merr gjithë gjerësinë dhe njësia.</summary>
    static UIElement Wide(string label, UIElement box, string unit, double labelW = 78)
    {
        var d = new DockPanel { Margin = new Thickness(0, 3, 0, 3) }; var l = Ui.T(label, 12, false, Ui.Sub); l.Width = labelW; DockPanel.SetDock(l, Dock.Left); d.Children.Add(l);
        var u = Unit(unit); u.Margin = new Thickness(6, 0, 0, 0); DockPanel.SetDock(u, Dock.Right); d.Children.Add(u); d.Children.Add(box); return d;
    }

    // ================================================================= akset

    void SpansCard(GridFamily f, int i)
    {
        var c = Card($"{(f.Axes.Count == 1 ? "Aksi" : "Akset")} {f.Names}", f.Dir);
        if (f.Axes.Count > 1) c.Children.Add(Wide("Hapësirat", Txt("hapesirat" + i, Spans.Text(f.Mm), 0, s => _ed.SetSpans(f, s), "Hapësirat me radhë në metra: 6.00 6.00 5.00, ose 3×5.50. Më shumë numra = akse të reja."), "m"));
        else { c.Children.Add(Wide("Hapësirat", Txt("hapesirat" + i, "", 0, s => s.Length > 0 && _ed.SetSpans(f, s), "P.sh. 6.00 6.00 5.00 ose 3×5.50"), "m")); c.Children.Add(Hint("Shkruaj hapësirat: akset e tjera dalin vetë.")); }
        if (f.Axes.Count > 1) { double all = f.Mm.Sum(); if (c.Parent is FrameworkElement) c.Children.Add(Hint($"{f.Axes.Count} akse · gjithsej {Num.F(all / 1000, "0.00")} m")); }
    }

    /// <summary>Aksi i zgjedhur: emri, hapësirat nga të dy anët, aks tjetër pranë tij, fshirja.</summary>
    void GridCard(Vk.Core.Grid g)
    {
        var c = Card($"Aksi {g.Name}", g.C is null ? "i zgjedhur" : "me hark"); var (p, b, n, a) = _ed.Gaps(g);
        c.Children.Add(Ui.Row("Emri", Txt("aksiEmri", g.Name, 58, _ed.RenameGrid), null, LabelW));
        if (g.C is { } o) c.Children.Add(Ui.Row("Rrezja", Line(Num0("aksiR", (g.A - o).Len, v => { if (!_ed.MoveGrid(v - (g.A - o).Len)) Say(_ed.Message); }, 500, 500000), Unit("cm")), null, LabelW));
        if (p is not null) c.Children.Add(Ui.Row($"Nga aksi {p.Name}", Line(Num0("aksiPara", b, v => { if (!_ed.SetGap(v)) Say(_ed.Message); }, 100, 100000), Unit("cm")), null, LabelW));
        if (n is not null) c.Children.Add(Ui.Row($"Te aksi {n.Name}", Line(Num0("aksiPas", a, v => { if (!_ed.SetGap(v, true)) Say(_ed.Message); }, 100, 100000), Unit("cm")), null, LabelW));
        if (p is not null && n is not null) c.Children.Add(Ui.Row("Lëviz", Chips(("vetëm ky aks", "aksiVetem", !_ed.AxisRest, () => { _ed.AxisRest = false; RefreshRight(); }), ("edhe ata pas tij", "aksiRreshti", _ed.AxisRest, () => { _ed.AxisRest = true; RefreshRight(); })), null, LabelW));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) }; double step = n is not null ? Math.Round(a / 2 / 50) * 50 : p is not null ? b : 5000;
        if (g.C is null) { var add = Ui.Flat("+ Aks pas tij"); add.Margin = new Thickness(0, 0, 8, 0); add.ToolTip = n is null ? $"Me të njëjtën hapësirë, {Cm(step)} cm" : $"Në mes, {Cm(step)} cm nga ky"; AutomationProperties.SetAutomationId(add, "aksiShto"); add.Click += (_, _) => Guard("AKSI", () => { if (!_ed.AddBeside(step)) Say(_ed.Message); _cv.Focus(); }); row.Children.Add(add); }
        var del = Ui.Flat("Fshi aksin", outlineRed: true); del.Margin = new Thickness(0); AutomationProperties.SetAutomationId(del, "aksiFshi"); del.Click += (_, _) => Guard("AKSI", () => { _ed.DeleteGrid(); _cv.Focus(); }); row.Children.Add(del); c.Children.Add(row);
        if (_cv.AxesNow.Get(PlanNotes.AxisKey(g)) is { } mk) AxisEndsCard(new() { mk });
    }

    // ================================================================= skajet dhe treguesit e aksit

    List<AxisMark> AxesPicked() => _cv.AxisSel.Select(_cv.AxesNow.Get).OfType<AxisMark>().ToList();
    void EditAxes(IEnumerable<string> keys, Action<AxisEdit> f) { var l = keys.ToList(); _s.EditNotes(n => { foreach (var k in l) n.EditAxis(k, f); }); NotesChanged(); }
    void PullAxes(IReadOnlyList<(AxisMark M, bool B)> ends, double by)
    {
        _s.EditNotes(n => n.PullAxes(ends, by)); NotesChanged(); double cm = by * 10;
        Say($"{(ends.Count > 1 ? $"{ends.Count} akse" : $"Aksi {ends[0].M.Name}")}: {(cm >= 0 ? "zgjatje +" : "shkurtim −")}{Num.F(Math.Abs(cm), "0")} cm {ends[0].M.EndName(ends[0].B).ToLowerInvariant()}. Vlen për çdo kat dhe për fletën.");
    }

    void AxisEndsPanel(List<AxisMark> l)
    {
        _rightHead.Children.Add(Line(Ui.T(l.Count == 1 ? $"Aksi {l[0].Name}" : $"{l.Count} akse", 16, true), Ui.T(l.Count == 1 ? l[0].C is null ? "skajet dhe treguesit" : "me hark" : string.Join(", ", l.Take(8).Select(m => m.Name)) + (l.Count > 8 ? " …" : ""), 12, false, Ui.Sub, new Thickness(10, 3, 0, 0))));
        AxisEndsCard(l);
        var h = Card("Si punohet"); h.Children.Add(Wrap("Rrethi i bardhë te skaji zvarritet vetëm përgjatë aksit dhe ngjitet te akset fqinje. Katrori pranë emrit ndez ose fik treguesin. Hapësirat, emrat dhe aksi i ri janë te hapi 1.", Ui.Sub, 11));
    }

    /// <summary>Treguesit (dy, një, asnjë) dhe zgjatja e çdo skaji; me disa akse vlen për të gjithë.</summary>
    void AxisEndsCard(List<AxisMark> l)
    {
        var c = Card("Skajet e aksit", "për çdo kat dhe fletë"); var m = l[0]; var keys = l.Select(x => x.Key).ToList(); string N(bool b) => l.All(x => x.EndName(b) == m.EndName(b)) ? m.EndName(b) : b ? "Lart / djathtas" : "Poshtë / majtas";
        bool Is(bool a, bool b) => l.All(x => x.HeadA == a && x.HeadB == b); void Heads(bool a, bool b) => EditAxes(keys, e => { e.HeadA = a; e.HeadB = b; });
        c.Children.Add(Ui.Row("Treguesit", Chips(("Dy", "treguesDy", Is(true, true), () => Heads(true, true)), (N(true), "treguesB", Is(false, true), () => Heads(false, true)), (N(false), "treguesA", Is(true, false), () => Heads(true, false)), ("Asnjë", "treguesAsnje", Is(false, false), () => Heads(false, false))), null, LabelW));
        foreach (bool b in new[] { true, false }) c.Children.Add(Ui.Row(N(b), Line(Num0(b ? "aksiZgjatB" : "aksiZgjatA", m.Ext(b), v => EditAxes(keys, e => e.Set(b, v)), -200000, 200000), Unit("cm  (+ zgjat, − shkurton)")), null, LabelW));
        var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) }; Button B(string t, string id, string tip, Action go) { var x = Ui.Flat(t); x.Margin = new Thickness(0, 0, 8, 6); x.ToolTip = tip; AutomationProperties.SetAutomationId(x, id); x.Click += (_, _) => Guard("AKSI", () => { go(); _cv.Focus(); }); row.Children.Add(x); return x; }
        var par = _cv.AxesNow.All.Where(o => o.Key != m.Key && o.Parallel(m)).ToList();
        if (par.Count > 0) B("Të gjithë paralelët njësoj", "aksiBarazo", $"Skajet dhe treguesit e {par.Count} akseve paralele dalin në një vijë me aksin {m.Name}", () => { _s.EditNotes(n => n.LevelAxes(m, par)); NotesChanged(); Say($"{par.Count} akse paralele: skajet në një vijë me aksin {m.Name}."); });
        if (par.Count > 0 && _ed.Tool == PlanTool.Select && l.Count == 1) B("Zgjidh paralelët", "aksiParalele", "Zvarriten bashkë", () => _cv.PickAxes(par.Select(o => o.Key).Prepend(m.Key)));
        var back = B("Kthe si ishte", "aksiKthe", "Skajet dhe treguesit e programit", () => { _s.EditNotes(n => { foreach (var k in keys) n.Axes.Remove(k); }); NotesChanged(); }); back.IsEnabled = keys.Any(_s.Notes.Axes.ContainsKey);
        c.Children.Add(row);
    }

    /// <summary>Rrjetë e dytë: e drejtë, e kthyer me kënd ose me hark, me origjinën te një pikë e planit.</summary>
    void OtherGrid()
    {
        var c = Card("Rrjetë tjetër", ""); c.Children.Add(Hint("Për krah të kthyer ose hark: rrjeta ka këndin e vet dhe trarët e soletat e atij krahu e ndjekin."));
        void Pick(string k)
        {
            if (_gridKind == k) { _gridKind = ""; _newGrid = null; RefreshRight(); return; }
            _gridKind = k; var fam = PlanGrids.Families(_s.Live).Where(f => f.Tower.Length == 0 || f.Tower == _level.Tower).ToList(); var v = fam.FirstOrDefault(f => f.Dir == "vertikale"); var h = fam.FirstOrDefault(f => f.Dir == "horizontale");
            // fillon pranë aksit të fundit vertikal, te aksi i parë horizontal
            var o = new P2(v is null ? 0 : v.At(v.Axes[^1]) + (k == "drejt" ? 5000 : 0), h is null ? 0 : h.At(h.Axes[0]));
            _newGrid = new GridSet { Arc = k == "hark", O = o, Angle = k == "kend" ? 20 : 0, R = 12000 }; _gridX = k == "hark" ? "3×20" : "3×6.00"; _gridY = k == "hark" ? "2×5.00" : "2×5.50"; RefreshRight();
        }
        c.Children.Add(Chips(("E drejtë", "rrjetaDrejt", _gridKind == "drejt", () => Pick("drejt")), ("E kthyer me kënd", "rrjetaKend", _gridKind == "kend", () => Pick("kend")), ("Me hark", "rrjetaHark", _gridKind == "hark", () => Pick("hark"))));
        if (_newGrid is not { } g) return;
        void Redo() { _ed.GridPreview = Build(); if (_cv.Whole) _cv.Fit(); _cv.InvalidateVisual(); }
        GridSet? Build()
        {
            var (x, ex) = g.Arc ? Spans.Degrees(_gridX) : Spans.Parse(_gridX); var (y, ey) = Spans.Parse(_gridY); if ((ex ?? ey) is { } why) { Say(why); return null; }
            // te harku fusha e parë janë këndet mes rrezeve, e dyta largësitë mes harqeve
            if (g.Arc) { g.Y = x; g.X = y; } else { g.X = x; g.Y = y; } return g;
        }
        c.Children.Add(new Border { Height = 8 });
        if (g.Arc)
        {
            c.Children.Add(Wide("Rrezet çdo", Txt("rrjetaX", _gridX, 0, s => { if (Spans.Degrees(s).Error is { } bad) { Say(bad); return false; } _gridX = s; Redo(); return true; }, "Këndet mes akseve rrezore, p.sh. 3×20 ose 15 20 15"), "°"));
            c.Children.Add(Wide("Unazat çdo", Txt("rrjetaY", _gridY, 0, s => { if (Spans.Parse(s).Error is not null) return false; _gridY = s; Redo(); return true; }, "Largësitë mes harqeve, p.sh. 2×5.00"), "m"));
            c.Children.Add(Ui.Row("Rrezja e parë", Line(Num0("rrjetaR", g.R, v => { g.R = v; Redo(); }, 1000, 500000), Unit("cm")), null, LabelW)); c.Children.Add(Ui.Row("Këndi i parë", Line(Deg("rrjetaKendi", g.Angle, v => { g.Angle = v; Redo(); }), Unit("°")), null, LabelW));
        }
        else
        {
            c.Children.Add(Wide("Majtas-djathtas", Txt("rrjetaX", _gridX, 0, s => { if (Spans.Parse(s).Error is not null) return false; _gridX = s; Redo(); return true; }), "m", 104));
            c.Children.Add(Wide("Poshtë-lart", Txt("rrjetaY", _gridY, 0, s => { if (Spans.Parse(s).Error is not null) return false; _gridY = s; Redo(); return true; }), "m", 104));
            if (_gridKind == "kend") c.Children.Add(Ui.Row("Këndi", Line(Deg("rrjetaKendi", g.Angle, v => { g.Angle = v; Redo(); }), Unit("°")), null, 104));
        }
        c.Children.Add(Ui.Row(g.Arc ? "Qendra x / y" : "Nis te x / y", Line(Num0("rrjetaOx", g.O.X, v => { g.O = new P2(v, g.O.Y); Redo(); }, -1e7, 1e7), Unit("/"), Num0("rrjetaOy", g.O.Y, v => { g.O = new P2(g.O.X, v); Redo(); }, -1e7, 1e7), Unit("cm")), null, 104));
        var add = Ui.Flat("+ Shto rrjetën", primary: true); add.HorizontalAlignment = HorizontalAlignment.Left; add.Margin = new Thickness(0, 8, 0, 0); AutomationProperties.SetAutomationId(add, "rrjetaShto");
        add.Click += (_, _) => Guard("RRJETA", () => { if (Build() is not { } s) return; if (_ed.AddGrids(s)) { _gridKind = ""; _newGrid = null; _ed.GridPreview = null; _cv.Fit(); } else Say(_ed.Message); RefreshRight(); _cv.Focus(); }); c.Children.Add(add);
        Redo();
    }

    // ================================================================= katet

    void LevelsCard()
    {
        var t = _s.Levels(); if (_level.Tower.Length > 0) t.Tower = _level.Tower; var rows = t.Shown.OrderByDescending(r => r.Elev).ToList(); var c = Card("Katet", $"{rows.Count} kuota");
        bool Apply() { if (_ed.SetLevels(t)) return true; Say(t.Error ?? _ed.Message); return false; }
        Grid Row() { var g = new Grid { Margin = new Thickness(-4, 0, -4, 0), MinHeight = 27 }; foreach (var w in new[] { new GridLength(1, GridUnitType.Star), new GridLength(62), new GridLength(66), new GridLength(78) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w }); return g; }
        void Put(Grid g, FrameworkElement e, int i, bool num = false) { if (num) e.HorizontalAlignment = HorizontalAlignment.Right; e.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(e, i); g.Children.Add(e); }
        var hd = Row(); foreach (var (s, i) in new[] { ("Emri", 0), ("Lartësia", 1), ("Kuota", 2) }) Put(hd, Ui.T(s, 11, false, Ui.Sub, new Thickness(i == 0 ? 6 : 0, 0, 4, 0)), i, i > 0); c.Children.Add(hd);
        // fusha pa kornizë, si te tabela e PDF-së: duket si shkrim, merr kornizë kur hyn te ajo
        TextBox Cell(string id, string s, bool bold, Func<string, bool> set, string tip, bool right) { var x = Txt(id, s, 0, set, tip); x.Height = 23; x.Background = Brushes.Transparent; x.BorderBrush = Brushes.Transparent; x.FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal; x.TextAlignment = right ? TextAlignment.Right : TextAlignment.Left; x.Padding = new Thickness(2, 0, 2, 0); x.HorizontalAlignment = HorizontalAlignment.Stretch; x.FontSize = 12.5;
            x.GotKeyboardFocus += (_, _) => { x.Background = Brushes.White; x.BorderBrush = Ui.B(Blue); }; x.LostKeyboardFocus += (_, _) => { x.Background = Brushes.Transparent; x.BorderBrush = Brushes.Transparent; }; return x; }
        foreach (var r in rows)
        {
            bool here = r.Key == _level.Id; var g = Row(); int k = rows.Count - 1 - rows.IndexOf(r); var b = new Border { Child = g, BorderBrush = Ui.B(Color.FromRgb(238, 238, 238)), BorderThickness = new Thickness(0, 1, 0, 0), Background = here ? Ui.B(Ui.RedSoft) : Brushes.Transparent, Cursor = Cursors.Hand };
            var name = Cell($"kati{k}Emri", r.Name, true, s => { if (s.Length == 0) return false; r.Name = s; return Apply(); }, "Emri i katit; klik te rreshti hap planin e tij", false); if (here) name.Foreground = Ui.B(Ui.Red); Put(g, name, 0); name.HorizontalAlignment = HorizontalAlignment.Stretch;
            // lartësia e shkruar te kati = deri te kati poshtë, si te vizatimi i lartësisë
            var low = t.Prev(r); if (low is null) Put(g, Ui.T("–", 12.5, false, Ui.Sub, new Thickness(0, 0, 5, 0)), 1, true);
            else { var h = Cell($"kati{k}Lartesia", Num.F((r.Elev - low.Elev) / 1000, "0.00"), false, s => { if (!Read(s, out var m) || m is < 0.3 or > 30) { Say("Lartësia: metra, nga 0.30 deri 30"); return false; } t.SetHeight(low, Math.Round(m * 1000)); return Apply(); }, $"Nga {low.Name} te {r.Name}, m: katet sipër lëvizin bashkë (nën ±0.00 ato poshtë)", true); Put(g, h, 1); h.HorizontalAlignment = HorizontalAlignment.Stretch; }
            Put(g, Ui.T(Num.Level(r.Elev), 12.5, false, Ui.Ink, new Thickness(0, 0, 4, 0)), 2, true);
            string tip = r.Tip.Length > 0 && t.Rows.FirstOrDefault(x => x.Key == r.Tip) is { } to ? "= " + to.Name : t.IsTip(r) ? "kat tip" : "";
            var tb = new Button { Content = Ui.T(tip.Length > 0 ? tip : "· · ·", 11.5, false, tip.Length > 0 ? Ui.Sub : Color.FromRgb(190, 190, 190)), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Cursor = Cursors.Hand, Focusable = false, Padding = new Thickness(4, 2, 4, 2), ToolTip = "Kati tip: ç'vizatohet te ai del edhe te katet e lidhura" };
            AutomationProperties.SetAutomationId(tb, $"kati{k}Tip"); AutomationProperties.SetName(tb, tip.Length > 0 ? tip : "më vete"); tb.Click += (_, _) => TipMenu(tb, t, r); Put(g, tb, 3, true);
            b.MouseLeftButtonUp += (_, e) => { if (e.OriginalSource is DependencyObject d && Up<TextBox>(d) is not null) return; if (!here && _s.Live.Levels.FirstOrDefault(l => l.Id == r.Key) is { } l0) Guard("KATI", () => OpenLevel(l0, false)); };
            c.Children.Add(b);
        }
        c.Children.Add(Hint("Çka vizaton te kati tip del vetë te katet e lidhura me të."));
        var foot = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        void B(string s, string id, string tip, Action go) { var x = Ui.Flat(s); x.Margin = new Thickness(0, 0, 8, 0); x.ToolTip = tip; AutomationProperties.SetAutomationId(x, id); x.Click += (_, _) => Guard("KATET", go); foot.Children.Add(x); }
        B("+ Kat sipër", "katiSiper", "Mbi katin e fundit, poshtë tarracës, me të njëjtën lartësi dhe strukturë. Për një kat në mes: \"Të gjitha…\"", () => { t.SetCount(t.Above + 1, t.Below); Apply(); });
        B("+ Nëntokë", "katiPoshte", "Një kat më poshtë, nën më të ulëtin", () => { t.SetCount(t.Above, t.Below + 1); Apply(); });
        B("Të gjitha…", "katetGjitha", "Numri i kateve, emërtimi me radhë, kate bosh, fshirja", () => { if (LevelsWindow.Ask(this, _ed)) { RefreshRight(); } _cv.Focus(); }); c.Children.Add(foot);
    }

    static T? Up<T>(DependencyObject? d) where T : class { while (d is not null) { if (d is T t) return t; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d); } return null; }

    void TipMenu(Button at, LevelTable t, LevelRow r)
    {
        var m = new ContextMenu { PlacementTarget = at, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        void I(string s, bool on, string tip, string? to) { var i = new MenuItem { Header = s, IsChecked = on, ToolTip = tip }; i.Click += (_, _) => Guard("KATI TIP", () => { if (!on && !_ed.SetTip(r.Key, to)) Say(_ed.Message); RefreshRight(); _cv.Focus(); }); m.Items.Add(i); }
        I("Më vete", r.Tip.Length == 0, "Vizatohet vetëm për këtë kat", null);
        foreach (var x in t.Shown.Where(x => x != r && x.Tip.Length == 0).OrderByDescending(x => x.Elev)) I($"= {x.Name}", r.Tip == x.Key, $"Ç'vizatohet te {x.Name} del edhe këtu", x.Key);
        m.IsOpen = true;
    }

    // ================================================================= materialet

    static readonly string[] Concretes = { "C20/25", "C25/30", "C28/35", "C30/37", "C32/40", "C35/45", "C40/50", "C45/55", "C50/60" }, Steels = { "B500C", "B500B", "B450C", "B400C" };

    void MaterialsCard()
    {
        var i = _s.Live.Info; var ru = _s.Rules; bool mixed = ConcreteClass.Mixed(_s.Live); var c = Card("Materialet e para", mixed ? "" : "vlejnë për çdo element");
        ComboBox Box(string id, IEnumerable<string> all, string now, Action<string> set) { var l = all.ToList(); if (!l.Contains(now)) l.Insert(0, now); var cb = Ui.Combo(110); cb.Height = 25; cb.Margin = new Thickness(0); cb.ItemsSource = l; cb.SelectedItem = now; AutomationProperties.SetAutomationId(cb, id); cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is string s && s != now) { now = s; Guard("MATERIALET", () => set(s)); } }; return cb; }
        // kur rregullat e studios e kanë të shkruar klasën, ajo vlen: ndryshon atje, që të dyja të mos thonë gjëra të ndryshme
        c.Children.Add(Ui.Row("Betoni", Box("betoni", Concretes, ru.Concrete ?? i.Concrete, s => { if (ru.Concrete is null) _ed.SetMaterials(s, null); else Rule(x => x.Concrete = s); }), null, LabelW));
        if (mixed) c.Children.Add(Wrap(ConcreteClass.KindText(i, _s.Live.Elements) + ". Klasa e një elementi ndryshohet duke e zgjedhur në plan.", Ui.Sub, 11));
        c.Children.Add(Ui.Row("Hekuri", Box("hekuri", Steels, ru.Steel ?? i.Steel, s => { if (ru.Steel is null) _ed.SetMaterials(null, s); else Rule(x => x.Steel = s); }), null, LabelW));
        c.Children.Add(Ui.Row("Duktiliteti", Box("duktiliteti", new[] { "DCM", "DCH" }, ru.Class.ToString(), s => Rule(x => x.Class = s == "DCH" ? Ductility.DCH : Ductility.DCM)), null, LabelW));
    }

    /// <summary>Betoni i elementeve të zgjedhura; kur rregullat (RG-02) e kanë caktuar klasën për gjithë projektin, vetëm tregohet.</summary>
    void ConcreteCard(List<PlanEl> sel)
    {
        var i = _s.Live.Info; var cls = sel.Select(x => ConcreteClass.Of(i, x.E)).Distinct().ToList(); bool one = cls.Count == 1; var c = Card("Betoni", one ? "" : "të ndryshme");
        if (i.OneConcrete) { c.Children.Add(Wrap($"{i.Concrete}, nga rregullat e studios (RG-02) për çdo element.", Ui.Sub, 11)); return; }
        const string many = "të ndryshme"; var l = Concretes.ToList(); foreach (var q in cls.Append(i.Concrete)) if (!l.Contains(q)) l.Insert(0, q); if (!one) l.Insert(0, many); string now = one ? cls[0] : many;
        var cb = Ui.Combo(110); cb.Height = 25; cb.Margin = new Thickness(0); cb.ItemsSource = l; cb.SelectedItem = now; AutomationProperties.SetAutomationId(cb, "betoniElementit");
        cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is string s && s != now && s != many) { now = s; Guard("BETONI", () => { if (!_ed.SetConcrete(s)) Say(_ed.Message); }); } };
        c.Children.Add(Ui.Row("Klasa", cb, null, 62)); if (one && cls[0] != i.Concrete) c.Children.Add(Wrap($"Projekti ka {i.Concrete}.", Ui.Sub, 11));
    }

    /// <summary>Një vlerë e rregullave konstruktive: ruhet te projekti dhe hekuri rillogaritet në sfond.</summary>
    async void Rule(Action<Urim> set)
    {
        var r = _s.Rules.Copy(); set(r); _jobs++; Busy(); Say("Po rillogaritet armimi me vlerën e re…");
        try { await System.Threading.Tasks.Task.Run(() => Session.ApplyRules(r)); Say("Rregullat u ruajtën te projekti."); }
        catch (Exception ex) { VkLog.Write("PLANI-RREGULLAT", ex); Say("GABIM: " + ex.GetBaseException().Message); }
        finally { _jobs--; Busy(); }
    }

    // ================================================================= katet në lartësi (djathtas planit)

    /// <summary>Shfaqet vetëm te hapi 1, kur plani ka vend për të.</summary>
    void StripRow()
    {
        if (_stripBox is null) return; bool on = _seg == "Plani" && !_cv.NotesMode && _ed.Tool == PlanTool.Axis; _stripBox.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (!on) return;
        var t = _s.Levels(); if (_level.Tower.Length > 0) t.Tower = _level.Tower; _strip.Show(t, _level.Id);
    }

    UIElement Strip()
    {
        _strip.Picked += k => Guard("KATI", () => { if (k != _level.Id && _s.Live.Levels.FirstOrDefault(l => l.Id == k) is { } l) OpenLevel(l, false); });
        _strip.Dragged += (k, z) => Guard("KATI", () => { var t = _s.Levels(); if (_level.Tower.Length > 0) t.Tower = _level.Tower; if (t.Rows.FirstOrDefault(r => r.Key == k) is not { } r || t.Prev(r) is not { } low) return; t.SetHeight(low, z - low.Elev); if (!_ed.SetLevels(t)) Say(t.Error ?? _ed.Message); });
        return _stripBox = new Border { Child = _strip, Width = 262, BorderBrush = Ui.B(Color.FromRgb(221, 221, 221)), BorderThickness = new Thickness(1, 0, 0, 0), Visibility = Visibility.Collapsed };
    }

    /// <summary>Vijat e kateve me emrin, kuotën dhe lartësinë; klik hap katin, tërheqja ndryshon lartësinë (çdo 5 cm).</summary>
    sealed class LevelStrip : FrameworkElement
    {
        public event Action<string>? Picked; public event Action<string, double>? Dragged;
        LevelTable? _t; string _on = ""; LevelRow? _drag, _hover; double _dz, _downY; bool _moved;

        public LevelStrip() { ClipToBounds = true; Cursor = Cursors.Hand; AutomationProperties.SetAutomationId(this, "katetLartesi"); AutomationProperties.SetName(this, "Katet në lartësi"); }
        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this);
        public void Show(LevelTable t, string on) { _t = t; _on = on; _drag = null; InvalidateVisual(); }

        (double K, double Y0) Fit()
        {
            double lo = _t!.Shown.Min(r => r.Elev), hi = _t.Shown.Max(r => r.Elev), k = Math.Min((ActualHeight - 130) / Math.Max(3000, hi - lo), 0.034); double mid = (ActualHeight + 40) / 2;
            return (k, mid + (lo + hi) / 2 * k);
        }
        LevelRow? At(double y) { if (_t is null || _t.Rows.Count == 0) return null; var (k, y0) = Fit(); return _t.Shown.OrderBy(r => Math.Abs(y0 - r.Elev * k - y)).FirstOrDefault(r => Math.Abs(y0 - r.Elev * k - y) < 16); }
        bool Free(LevelRow r) => _t!.Prev(r) is not null && Math.Abs(r.Elev) > 1;

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { _drag = At(e.GetPosition(this).Y); _downY = e.GetPosition(this).Y; _moved = false; _dz = 0; if (_drag is not null) CaptureMouse(); e.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            double y = e.GetPosition(this).Y; if (_drag is null) { var h = At(y); if (h != _hover) { _hover = h; Cursor = h is not null && Free(h) ? Cursors.SizeNS : Cursors.Hand; InvalidateVisual(); } return; }
            if (Math.Abs(y - _downY) > 4) _moved = true; if (!_moved || !Free(_drag)) return;
            double low = _t!.Prev(_drag)!.Elev, z = Math.Round((_drag.Elev - (y - _downY) / Fit().K - low) / 50) * 50; _dz = Math.Clamp(z, 300, 30000) + low - _drag.Elev; InvalidateVisual();
        }
        protected override void OnMouseLeave(MouseEventArgs e) { if (_hover is not null) { _hover = null; InvalidateVisual(); } }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            var d = _drag; double z = _dz; bool m = _moved; _drag = null; _dz = 0; ReleaseMouseCapture(); if (d is null) return; e.Handled = true;
            if (!m) Picked?.Invoke(d.Key); else if (Math.Abs(z) > 0.5) Dragged?.Invoke(d.Key, d.Elev + z); InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight)); double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            FormattedText F(string s, double size, Color c, bool bold = false) => new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, Ui.B(c), dpi);
            static Pen P(Color c, double w) { var p = new Pen(Ui.B(c), w); p.Freeze(); return p; }
            dc.DrawText(F("Katet në lartësi", 13, Ui.Ink, true), new Point(20, 18)); if (_t is null || _t.Rows.Count == 0 || ActualHeight < 160) return;
            var (k, y0) = Fit(); double x0 = 20, x1 = ActualWidth - 84, xd = x1 - 14, last = double.MaxValue; LevelRow? under = null;
            // kati që tërhiqet i merr me vete ata sipër tij
            double Z(LevelRow r) => _drag is not null && _moved && r.Elev >= _drag.Elev - 0.5 ? r.Elev + _dz : r.Elev;
            foreach (var r in _t.Shown.OrderBy(r => r.Elev))
            {
                double y = y0 - Z(r) * k; bool on = r.Key == _on, dg = r == _drag && _moved; var col = dg ? Blue : on ? Ui.Red : Color.FromRgb(68, 68, 68); dc.DrawLine(P(col, on || dg || r == _hover ? 2 : 1.2), new Point(x0, y), new Point(x1, y));
                var tri = new StreamGeometry(); using (var g = tri.Open()) { g.BeginFigure(new Point(x1 + 9, y), true, true); g.LineTo(new Point(x1 + 15, y - 9), true, false); g.LineTo(new Point(x1 + 3, y - 9), true, false); } tri.Freeze(); dc.DrawGeometry(Ui.B(Ui.Red), null, tri);
                if (last - y >= 13)
                {
                    var nm = F(r.Name, 12, col, true); nm.MaxTextWidth = Math.Max(30, xd - x0 - 44); nm.MaxLineCount = 1; nm.Trimming = TextTrimming.CharacterEllipsis; dc.DrawText(nm, new Point(x0 + 3, y - nm.Height - 1)); var kt = F(Num.Level(Z(r)), 12.5, dg ? Blue : Ui.Ink, true); dc.DrawText(kt, new Point(x1 + 20, y - kt.Height / 2 - 4)); last = y;
                }
                if (under is not null)
                {
                    double ya = y0 - Z(under) * k; dc.DrawLine(P(Blue, 1), new Point(xd, y), new Point(xd, ya)); foreach (var q in new[] { y, ya }) dc.DrawLine(P(Blue, 1), new Point(xd - 4, q + 4), new Point(xd + 4, q - 4));
                    if (ya - y > 26) { var h = F(Num.F((Z(r) - Z(under)) / 1000, "0.00"), 12.5, Color.FromRgb(13, 71, 161), true); dc.DrawText(h, new Point(xd - 8 - h.Width, (y + ya) / 2 - h.Height / 2 + 4)); }
                }
                under = r;
            }
        }
    }
}
