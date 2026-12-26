using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Paneli djathtas i skedës "Armimi" të traut: segmenti me verdiktin, shufra e zgjedhur, stafat sipas zonave, shufrat e segmentit
/// dhe kontrolli live. Rindërtohet pas çdo ndryshimi, por jo më shpesh se sa vizaton ekrani.
/// </summary>
sealed class BeamBenchPanel : StackPanel
{
    readonly StackPanel _live = new(), _program = new(); readonly TextBlock _programNote = new() { TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Foreground = Ui.B(Ui.Sub), Margin = new Thickness(0, 0, 0, 6) }; readonly EditorView _fields;
    BeamBench? _b; bool _queued, _allChecks; const double LabelW = 84;

    public Action<string, Action> Guard { get; set; } = (_, a) => a();
    /// <summary>Pas një vlere të shkruar, tastiera kthehet te vizatimi.</summary>
    public Action? Done { get; set; }

    /// <param name="fields">Vlerat kryesore të programit për gjithë traun (sipër, shtesë, poshtë, stafat).</param>
    public BeamBenchPanel(EditorView fields, UIElement reset)
    {
        _fields = fields; Children.Add(_live); var (card, body, _) = Ui.Card("Vlerat e programit për gjithë traun"); body.Children.Add(_programNote); body.Children.Add(fields); body.Children.Add(reset); _program.Children.Add(card); Children.Add(_program);
    }

    public void Show(BeamBench? b)
    {
        if (_b is not null) _b.Changed -= Queue; _b = b; if (b is not null) b.Changed += Queue; Fill();
    }

    /// <summary>Disa ndryshime radhazi (tërheqja me maus) japin një rindërtim të vetëm.</summary>
    void Queue()
    {
        if (_queued) return; _queued = true; Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { _queued = false; Guard("PANELI", Fill); }));
    }

    void Fill()
    {
        // fusha ku po shkruhet mbetet e zgjedhur edhe pas rindërtimit
        string focus = Keyboard.FocusedElement is DependencyObject f && _live.IsAncestorOf(f) ? AutomationProperties.GetAutomationId(f) : "";
        _live.Children.Clear(); _program.Visibility = _b is null ? Visibility.Collapsed : Visibility.Visible; if (_b is not { } b) return;
        Head(b); if (b.Selected is { } bar) BarCard(b, bar); Stirrups(b); if (b.Selected is null) Bars(b); Checks(b); Own(b);
        _fields.IsEnabled = !b.HandBars; _programNote.Text = b.HandBars ? "Shufrat e këtij trau i ke ndryshuar me dorë: vlerat e programit nuk i prekin më. \"Kthe shufrat\" i kthen te ato të programit." : "Këto vlera ndryshojnë armimin që bën programi vetë, në të gjitha segmentet.";
        if (focus.Length > 0 && Find(_live, focus) is { } again) again.Focus();
    }
    static UIElement? Find(DependencyObject d, string id)
    {
        foreach (var c in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>()) { if (c is UIElement u && AutomationProperties.GetAutomationId(c) == id) return u; if (Find(c, id) is { } r) return r; } return null;
    }

    // ================================================================= koka

    void Head(BeamBench b)
    {
        var c = b.Check(b.Span); int bad = c.Lines.Count(l => !l.Ok); var (_, m3) = b.Steel(b.Span); var col = !c.HasRebar ? Ui.Grey : bad == 0 ? Ui.Green : Ui.Red;
        var g = new DockPanel { Margin = new Thickness(16, 12, 14, 2) }; var badge = new Border { Background = Ui.B(col), CornerRadius = new CornerRadius(3), Padding = new Thickness(9, 3, 9, 3), VerticalAlignment = VerticalAlignment.Center, Child = Ui.T(!c.HasRebar ? "PA ARMIM" : bad == 0 ? $"KALON {c.Lines.Count}/{c.Lines.Count}" : $"NUK KALON · {bad} nga {c.Lines.Count}", 12, true, Colors.White) };
        DockPanel.SetDock(badge, Dock.Right); g.Children.Add(badge); g.Children.Add(Ui.T(b.SpanMark, 18, true)); _live.Children.Add(g);
        var s = new DockPanel { Margin = new Thickness(16, 0, 14, 10) }; var w = Ui.T($"hekuri {m3:0} kg/m³", 11.5, false, Ui.Sub); DockPanel.SetDock(w, Dock.Right); s.Children.Add(w); s.Children.Add(Ui.T(b.SpanText(b.Span), 12, false, Ui.Sub)); _live.Children.Add(s);
        if (!b.Sp.Req.Known) { s.Margin = new Thickness(16, 0, 14, 2); _live.Children.Add(Ui.T(EditView.NoForcesText, 12, true, Ui.Orange, new Thickness(16, 0, 14, 10))); }
        if (b.Locked.Length > 0) _live.Children.Add(new Border { Background = Ui.B(Ui.RedSoft), BorderBrush = Ui.B(Ui.RedLine), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Margin = new Thickness(12, 0, 12, 10), Padding = new Thickness(10, 6, 10, 6), Child = Wrap(b.Locked, Ui.Ink) });
    }
    static TextBlock Wrap(string s, Color c, double size = 12) => new() { Text = s, TextWrapping = TextWrapping.Wrap, FontSize = size, Foreground = Ui.B(c) };
    StackPanel Card(string title, string right = "", Color? edge = null)
    {
        var (card, body, r) = Ui.Card(title); r.Text = right; if (edge is { } e) card.BorderBrush = Ui.B(e); _live.Children.Add(card); return body;
    }
    static StackPanel Line(params UIElement[] e) { var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (var x in e) p.Children.Add(x); return p; }
    static TextBlock Unit(string s) => Ui.T(s, 11.5, false, Ui.Sub, new Thickness(6, 0, 0, 0));
    static string Cm(double mm) => Num.Cm(mm);

    Button Btn(string text, string id, bool on, Action go, string? tip = null, double min = 30)
    {
        var x = new Button { Content = text, MinWidth = min, Height = 24, Padding = new Thickness(7, 0, 7, 0), Margin = new Thickness(0, 0, 3, 3), FontSize = 12, Cursor = Cursors.Hand, ToolTip = tip, Background = on ? Ui.B(Ui.Red) : Brushes.White, Foreground = on ? Brushes.White : Ui.B(Ui.Ink), BorderBrush = Ui.B(on ? Ui.Red : Color.FromRgb(200, 200, 200)), IsEnabled = _b?.Locked.Length == 0 };
        AutomationProperties.SetAutomationId(x, id); x.Click += (_, _) => { Guard("VLERA", go); Done?.Invoke(); }; return x;
    }
    WrapPanel Chips(params (string Text, string Id, bool On, Action Go)[] l) { var p = new WrapPanel { MaxWidth = 300 }; foreach (var (t, id, on, go) in l) p.Children.Add(Btn(t, id, on, go)); return p; }
    TextBox Num0(string id, double mm, Action<double> set, double w = 58, bool on = true)
    {
        var t = new TextBox { Text = Cm(mm), Width = w, Height = 24, TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(2, 0, 4, 0), IsEnabled = on && _b?.Locked.Length == 0 }; string was = t.Text; AutomationProperties.SetAutomationId(t, id);
        void Go() { if (t.Text == was) return; if (!BeamBenchView.Mm(t.Text, out double v) || v <= 0) { t.Text = was; return; } was = t.Text; Guard("VLERA", () => set(v)); }
        t.GotKeyboardFocus += (_, _) => t.SelectAll(); t.LostKeyboardFocus += (_, _) => Go(); t.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Go(); } if (e.Key == Key.Escape) { t.Text = was; Done?.Invoke(); e.Handled = true; } }; return t;
    }
    /// <summary>Lidhje si tekst (nën vija), për veprimet e rralla.</summary>
    Button Link(string text, string id, Action go) { var x = new Button { Content = text, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.B(Ui.Red), Padding = new Thickness(0), FontSize = 12, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 3, 0, 1) }; AutomationProperties.SetAutomationId(x, id); x.Click += (_, _) => { Guard("VEPRIMI", go); Done?.Invoke(); }; return x; }

    // ================================================================= shufra e zgjedhur

    static string Where(BenchBar x) => x.Face switch { BarFace.Top => "sipër", BarFace.Bottom => "poshtë", _ => "anash" } + (x.Layer > 1 ? $", shtresa {x.Layer}" : "");
    void BarCard(BeamBench b, BenchBar x)
    {
        var c = Card("Shufra e zgjedhur", x.Nr.Length > 0 ? $"Nr. {x.Nr}" : "", Color.FromRgb(21, 101, 192)); int d = x.Data.Dia; var dias = BeamBenchView.Dias.Where(q => q is >= 10 and <= 25).Append(d).Distinct().OrderBy(q => q);
        c.Children.Add(Ui.Row("Diametri", Chips(dias.Select(q => ($"Ø{q}", $"shufraO{q}", q == d, (Action)(() => b.SetDia(q)))).ToArray()), null, LabelW));
        var n = Ui.T(x.Data.Count.ToString(), 13, true, null, new Thickness(8, 0, 10, 3)); n.MinWidth = 18; n.TextAlignment = TextAlignment.Center; AutomationProperties.SetAutomationId(n, "shufraCopa");
        c.Children.Add(Ui.Row("Copa", Line(Btn("−", "shufraMinus", false, () => b.SetCount(x.Data.Count - 1)), n, Btn("+", "shufraPlus", false, () => b.SetCount(x.Data.Count + 1))), null, LabelW));
        c.Children.Add(Ui.Row("Gjatësia", Line(Num0("shufraL", x.Length, v => b.SetLength(v)), Unit("cm, bashkë me kthimet")), null, LabelW));
        foreach (var (name, right, now) in new[] { ("Skaji majtas", false, x.End0), ("Skaji djathtas", true, x.End1) })
            c.Children.Add(Ui.Row(name, Chips(new[] { "drejt", "90°", "135°" }.Select(k => (k, $"skaji{(right ? "D" : "M")}{k.TrimEnd('°')}", now == k, (Action)(() => b.SetEnd(right, k)))).ToArray()), null, LabelW));
        c.Children.Add(Ui.Row("Vendi", Chips(new[] { ("poshtë", BarFace.Bottom), ("sipër", BarFace.Top), ("anash", BarFace.Side) }.Select(k => (k.Item1, "vendi" + k.Item2, x.Face == k.Item2, (Action)(() => b.SetFace(k.Item2, k.Item2 == x.Face ? x.Layer : 1)))).ToArray()), null, LabelW));
        if (x.Face != BarFace.Side)
        {
            var gap = b.FreeGap(x); UIElement? free = gap is { } g ? Ui.T(g.Gap < g.Min - 0.5 ? $"e lirë {g.Gap:0} mm < {g.Min:0} mm" : $"e lirë {Cm(g.Gap)} cm", 11.5, false, g.Gap < g.Min - 0.5 ? Ui.Red : Ui.Sub, new Thickness(6, 0, 0, 3)) : null;
            c.Children.Add(Ui.Row("Shtresa", Chips(new[] { 1, 2 }.Select(k => ($"{k}", $"shtresa{k}", x.Layer == k, (Action)(() => b.SetFace(x.Face, k)))).ToArray()), free, LabelW));
        }
        var foot = Line(Btn("Fshije", "shufraFshi", false, () => b.Delete(), "Del"), Btn("Zgjidh tjetër", "shufraLer", false, () => b.Pick(null), "Esc")); foot.Margin = new Thickness(0, 6, 0, 0); c.Children.Add(foot);
    }

    /// <summary>Lista e shufrave që kalojnë nëpër segment: një klik e zgjedh edhe në vizatim.</summary>
    void Bars(BeamBench b)
    {
        var l = b.InSpan(b.Span).OrderBy(x => x.Face switch { BarFace.Top => 0, BarFace.Side => 1, _ => 2 }).ThenBy(x => x.Layer).ThenBy(x => x.S0).ToList(); if (l.Count == 0) return; var c = Card("Shufrat e segmentit", $"{l.Count} lloje");
        foreach (var x in l)
        {
            var g = new DockPanel(); var len = Ui.T($"L={Cm(x.Length)}", 11.5, false, Ui.Sub); DockPanel.SetDock(len, Dock.Right); g.Children.Add(len); var nr = Ui.T(x.Nr, 11, true, Ui.DarkRed); nr.Width = 24; g.Children.Add(nr); var t = Ui.T(x.Text, 12.5, true); t.MinWidth = 52; g.Children.Add(t); g.Children.Add(Ui.T(Where(x), 12, false, Ui.Sub, new Thickness(6, 0, 0, 0)));
            var r = new Button { Content = g, Background = Brushes.White, BorderThickness = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(4, 3, 4, 3), Cursor = Cursors.Hand }; AutomationProperties.SetName(r, $"shufra {x.Nr} {x.Text}"); string id = x.Id; r.Click += (_, _) => { Guard("SHUFRA", () => b.Pick(id)); Done?.Invoke(); }; c.Children.Add(r);
        }
    }

    // ================================================================= stafat

    void Stirrups(BeamBench b)
    {
        var st = b.Stirrups(); var bd = b.Borders(); int n = st.Zones.Count; var c = Card("Stafat e segmentit", b.WholeBeam ? $"gjithë {b.Mark}" : b.SpanMark);
        var g = new Grid(); foreach (double w in new[] { 26.0, 72, 70, 74, 62, 26 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) }); int row = 0;
        void At(UIElement e, int col) { Grid.SetRow(e, row); Grid.SetColumn(e, col); g.Children.Add(e); }
        void Next() { g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); }
        Next(); foreach (var (t, i) in new[] { ("gjatësia", 1), ("Ø", 2), ("hapi", 3), ("këmbë", 4) }) At(Ui.T(t, 11, false, Ui.Sub, new Thickness(2, 0, 0, 3)), i);
        for (int i = 0; i < n; i++)
        {
            Next(); row++; int k = i; var z = st.Zones[i]; double len = b.ZoneLen(i); bool on = b.Zone == i; var name = Btn($"{i + 1}", $"zona{i + 1}", on, () => b.Pick(null, k), "Zgjidhe zonën", 22); name.Padding = new Thickness(0); At(name, 0);
            var l = Num0($"zona{i + 1}L", len, v => b.SetZone(k, len: v), 60, i != st.Flex || n == 1 ? n > 1 : false); l.Margin = new Thickness(2, 0, 0, 4); l.ToolTip = i == st.Flex ? "Kjo zonë merr gjatësinë që mbetet." : "Gjatësia e zonës në cm"; ToolTipService.SetShowOnDisabled(l, true); At(l, 1);
            var d = new ComboBox { Width = 60, Height = 24, Margin = new Thickness(2, 0, 0, 4), HorizontalAlignment = HorizontalAlignment.Left, IsEnabled = b.Locked.Length == 0 }; foreach (int q in new[] { 6, 8, 10, 12, 14 }) d.Items.Add($"Ø{q}"); d.SelectedItem = $"Ø{z.Dia}"; AutomationProperties.SetAutomationId(d, $"zona{i + 1}O"); d.SelectionChanged += (_, _) => { if (d.SelectedItem is string s) Guard("STAFA", () => b.SetZone(k, dia: int.Parse(s[1..]))); }; At(d, 2);
            var s0 = Line(Num0($"zona{i + 1}S", z.S, v => b.SetZone(k, step: v), 44), Unit("cm")); s0.Margin = new Thickness(2, 0, 0, 4); At(s0, 3);
            var legs = new ComboBox { Width = 52, Height = 24, Margin = new Thickness(2, 0, 0, 4), HorizontalAlignment = HorizontalAlignment.Left, IsEnabled = b.Locked.Length == 0 }; int now = b.Legs(z); foreach (int q in new[] { 2, 3, 4, 5, 6 }.Append(now).Distinct().OrderBy(q => q)) legs.Items.Add(q); legs.SelectedItem = now; AutomationProperties.SetAutomationId(legs, $"zona{i + 1}K"); legs.SelectionChanged += (_, _) => { if (legs.SelectedItem is int q) Guard("STAFA", () => b.SetLegs(k, q)); }; At(legs, 4);
            if (n > 1) { var x = Btn("✕", $"zona{i + 1}X", false, () => b.RemoveZone(k), "Bashkoje me zonën ngjitur", 22); x.Padding = new Thickness(0); x.BorderThickness = new Thickness(0); At(x, 5); }
        }
        c.Children.Add(g); var foot = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        foot.Children.Add(Btn("+ zonë", "zonaShto", b.Tool == BenchTool.Zone, () => b.Tool = b.Tool == BenchTool.Zone ? BenchTool.Select : BenchTool.Zone, "Kliko në pamje ku ndahet zona"));
        if (b is { Zone: { } zi, Loop: { } li } && zi < n && li < st.Zones[zi].Loops.Count) { var lp = st.Zones[zi].Loops[li]; string kind = lp.Kind == HandLoop.Tie ? "lidhësen C" : li == 0 ? "stafën e jashtme" : "stafën e brendshme"; foot.Children.Add(Btn($"Hiq {kind}", "stafaHiq", false, () => b.RemoveLoop(zi, li), "Del")); }
        c.Children.Add(foot);
        var all = new CheckBox { Content = "stafa e re hyn në të gjitha zonat", IsChecked = b.LoopAllZones, FontSize = 12, Margin = new Thickness(0, 4, 0, 0) }; AutomationProperties.SetAutomationId(all, "stafaGjitha"); all.Click += (_, _) => b.LoopAllZones = all.IsChecked == true; c.Children.Add(all);
    }

    // ================================================================= kontrolli

    void Checks(BeamBench b)
    {
        var l = b.Check(b.Span).Lines; var bad = l.Where(x => !x.Ok).ToList(); var c = Card("Kontrolli live", "EC2 · EC8"); if (l.Count == 0) { c.Children.Add(Wrap("Segmenti nuk ka armim.", Ui.Sub)); return; }
        void Row(CheckLine x)
        {
            var g = new DockPanel { Margin = new Thickness(0, 2, 0, 2), ToolTip = x.Ref.Length > 0 ? x.Ref : null }; var m = new TextBlock { Text = x.Ok ? "✓" : "✗", Width = 16, FontWeight = FontWeights.Bold, Foreground = Ui.B(x.Ok ? Ui.Green : Ui.Red) }; g.Children.Add(m); var t = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = Ui.B(Ui.Ink) };
            t.Inlines.Add(new System.Windows.Documents.Run(x.Name) { FontWeight = x.Ok ? FontWeights.Normal : FontWeights.SemiBold }); if (x.Text.Length > 0) t.Inlines.Add(new System.Windows.Documents.Run("  " + x.Text) { Foreground = Ui.B(x.Ok ? Ui.Sub : Ui.Red) }); if (!x.Ok && x.Fix.Length > 0) t.Inlines.Add(new System.Windows.Documents.Run("  → " + x.Fix) { Foreground = Ui.B(Ui.Red) }); g.Children.Add(t); c.Children.Add(g);
        }
        foreach (var x in bad) Row(x); var ok = l.Where(x => x.Ok).ToList(); foreach (var x in _allChecks ? ok : ok.Take(Math.Max(0, 5 - bad.Count))) Row(x);
        if (ok.Count + bad.Count > 5) c.Children.Add(Link(_allChecks ? "Vetëm kryesoret" : $"Të gjitha {l.Count} kontrollet", "kontrolletGjitha", () => { _allChecks = !_allChecks; Queue(); }));
    }

    /// <summary>Çfarë është ndryshuar me dorë dhe kthimi te armimi i programit.</summary>
    void Own(BeamBench b)
    {
        bool st = b.WholeBeam ? b.Ln.Spans.Any(s => b.Hand.Of(s.I) is not null) : b.Hand.Of(b.Span) is not null; if (!b.HandBars && !st) return; var c = Card("Me dorë", "", Color.FromRgb(240, 210, 170));
        c.Children.Add(Wrap(b.HandBars && st ? "Shufrat e traut dhe stafat e këtij segmenti i ke caktuar ti." : b.HandBars ? "Shufrat e këtij trau i ke caktuar ti." : "Stafat e këtij segmenti i ke caktuar ti.", Ui.Sub, 11.5));
        if (b.HandBars) c.Children.Add(Link("Kthe shufrat te ato të programit", "ktheShufrat", () => b.ResetBars())); if (st) c.Children.Add(Link("Kthe stafat te ato të programit", "ktheStafat", () => b.ResetStirrups())); if (b.HandBars && st) c.Children.Add(Link("Kthe gjithë traun", "ktheTraun", () => b.ResetAll()));
    }
}
