using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Skeda "Armimi" e murit, e kafazit dhe e bazamentit: sipër "Vlen për" (ky kat ose gjithë muri) dhe zmadhimi, pastaj shiriti me
/// ikona, në mes vizatimi (<see cref="WallBenchCanvas"/>), poshtë rreshti i udhëzimit me vlerat e asaj që vizatohet ose është zgjedhur.
/// </summary>
sealed class WallBenchView : Grid
{
    readonly WallBenchCanvas _cv = new(); readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Background = Brushes.White, Focusable = false };
    readonly BenchRibbon _rib = new(); readonly Button _one = BenchRibbon.Chip("vlenKatiMurit"), _whole = BenchRibbon.Chip("vlenMuri"), _fit; readonly StackPanel _scope = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _title = Ui.T("", 13, true, null, new Thickness(12, 0, 14, 0)), _prompt = Ui.T("", 12.5, false, null, new Thickness(12, 0, 10, 0));
    readonly ComboBox _dia = BenchRibbon.Pick("murDia", 62), _face = BenchRibbon.Pick("murFaqja", 118); readonly TextBox _len = BenchRibbon.Box("murGjatesia", 56), _count = BenchRibbon.Box("murCopa", 36), _step = BenchRibbon.Box("murHapi", 50), _from = BenchRibbon.Box("murLargesia", 56);
    readonly StackPanel _values = Line(), _lenBox = Line(), _diaBox = Line(), _countBox = Line(), _stepBox = Line(), _faceBox = Line(), _fromBox = Line(); WallBench? _b; bool _fill;

    /// <summary>Një gabim i papritur gjatë një veprimi shkon te shiriti i dritares.</summary>
    public Action<string, Action> Guard { get; set; } = (_, a) => a();
    public event Action? SaveAsked { add => _cv.SaveAsked += value; remove => _cv.SaveAsked -= value; }
    static StackPanel Line() => new() { Orientation = Orientation.Horizontal };

    public WallBenchView()
    {
        Background = Brushes.White; AutomationProperties.SetAutomationId(_prompt, "murUdhezimi");
        for (int i = 0; i < 4; i++) RowDefinitions.Add(new RowDefinition { Height = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        void Put(UIElement e, int r) { SetRow(e, r); Children.Add(e); }

        var sub = new DockPanel { Height = 36 }; var zoom = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        Button Z(string s, string id, string tip, Action go) { var b = new Button { Content = s, MinWidth = 28, Height = 25, Margin = new Thickness(2, 0, 2, 0), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Cursor = Cursors.Hand, Padding = new Thickness(8, 0, 8, 0), ToolTip = tip, Focusable = false }; AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Go("ZMADHIMI", go); return b; }
        zoom.Children.Add(Z("−", "murZvogelo", "Zvogëlo (rrota mbi pamje)", () => _cv.Zoom(1 / 1.3))); zoom.Children.Add(_fit = Z("Gjithë gjatësia", "murGjithe", "Muri nga skaji në skaj (dyklik me rrotën)", () => _b?.FitAll())); zoom.Children.Add(Z("+", "murZmadho", "Zmadho (rrota mbi pamje)", () => _cv.Zoom(1.3)));
        DockPanel.SetDock(zoom, Dock.Right); sub.Children.Add(zoom); var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; left.Children.Add(_title);
        _scope.Children.Add(Ui.T("Vlen për", 12, false, Ui.Sub, new Thickness(0, 0, 6, 0))); _scope.Children.Add(new Border { BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _one, _whole } } }); left.Children.Add(_scope); sub.Children.Add(left); Put(BenchRibbon.Band(sub, 1), 0);
        _one.Content = "vetëm ky kat"; _whole.Content = "gjithë muri"; _one.ToolTip = "Armimi ndryshon vetëm te kati i zgjedhur."; _whole.ToolTip = "Armimi ndryshon në të gjitha katet ku muri është njësoj; katet e tjera kapërcehen."; foreach (var (c, all) in new[] { (_one, false), (_whole, true) }) c.Click += (_, _) => Go("VLEN PËR", () => { if (_b is { } b) { b.WholeWall = all; Look(); } });

        Ribbon(); Put(_rib, 1);
        _scroll.Content = _cv; _scroll.SizeChanged += (_, _) => _cv.Room = _scroll.ActualHeight; Put(_scroll, 2);

        // rreshti i komandës: udhëzimi dhe vlerat e shufrës që vizatohet, ose të rrjetës, zonës a rreshtit të zgjedhur
        var cmd = new DockPanel { MinHeight = 38 }; DockPanel.SetDock(_values, Dock.Right); cmd.Children.Add(_values); cmd.Children.Add(_prompt); _values.VerticalAlignment = VerticalAlignment.Center; _values.Margin = new Thickness(0, 5, 12, 5);
        void V(Panel to, string s, UIElement c, bool cm = false) { to.Children.Add(Ui.T(s, 12, false, Ui.Sub, new Thickness(8, 0, 4, 0))); to.Children.Add(c); if (cm) to.Children.Add(Ui.T("cm", 12, false, Ui.Sub, new Thickness(4, 0, 0, 0))); _values.Children.Add(to); }
        V(_fromBox, "nga faqja", _from, true); V(_lenBox, "gjatësia", _len, true); V(_diaBox, "Ø", _dia); V(_countBox, "copa", _count); V(_stepBox, "çdo", _step, true); V(_faceBox, "faqja", _face); _from.ToolTip = "Largësia e rreshtit nga faqja ku nis koloncina";
        _dia.SelectionChanged += (_, _) => Set(b => { if (_dia.SelectedItem is not int d) return; if (WallBench.Draws(b.Tool)) b.Dia = d; else if (b.Mesh == 'v') b.SetMesh(dia: d); else if (b.Mesh == 'h') b.SetHor(dia: d); _cv.Focus(); });
        _face.SelectionChanged += (_, _) => Set(b => { b.Face = _face.SelectedIndex switch { 1 => -1, 2 => 1, _ => 0 }; _cv.Focus(); });
        Field(_count, (b, _) => { if (int.TryParse(_count.Text, out int n) && n > 0) b.Count = n; }); Field(_len, (b, mm) => { b.TypeLength(mm); _len.Text = ""; }); Field(_from, (b, mm) => b.SetRowAt(mm));
        Field(_step, (b, mm) => { if (WallBench.Draws(b.Tool)) b.Step = mm; else if (b.Mesh == 'v') b.SetMesh(step: mm); else if (b.Mesh == 'h') b.SetHor(step: mm); else if (b.Comb >= 0) b.SetStep(b.Comb != 1, mm); });
        Put(BenchRibbon.Band(cmd, 0, 1), 3);
        _cv.Hinted += Hint; _cv.Digit += s => { var f = _lenBox.IsVisible ? _len.IsEnabled ? _len : null : _fromBox.IsVisible ? _from : _stepBox.IsVisible ? _step : null; if (f is null) return; f.Text = s; f.Focus(); f.CaretIndex = 1; };
    }
    void Go(string what, Action a) => Guard(what, a);
    void Set(Action<WallBench> a) { if (!_fill && _b is { } b) Go("VLERA", () => a(b)); }
    /// <summary>Fusha në cm: Enter ose dalja prej saj e vendos, Esc e lë siç ishte.</summary>
    void Field(TextBox f, Action<WallBench, double> go)
    {
        string was = ""; void Take() { if (f.Text == was) return; Set(b => { if (BeamBenchView.Mm(f.Text, out double mm) && mm > 0) go(b, mm); }); was = f.Text; }
        f.GotKeyboardFocus += (_, _) => was = f.Text.Length == 1 && f.CaretIndex <= 1 ? "" : f.Text; f.LostKeyboardFocus += (_, _) => { if (!ReferenceEquals(f, _len)) Take(); Look(); };
        f.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; f.Text = was; if (ReferenceEquals(f, _len)) f.Text = ""; _cv.Focus(); } if (e.Key == Key.Enter) { e.Handled = true; Take(); _cv.Focus(); Look(); } };
    }

    public void Show(WallBench? b)
    {
        if (_b is not null) _b.Changed -= Look; _b = b; if (b is not null) b.Changed += Look; _cv.Show(b); Look();
    }
    public void Grab() { if (IsVisible) _cv.Focus(); }

    // ================================================================= shiriti

    void Ribbon()
    {
        _rib.Run = Go; Func<bool> never = () => false; bool Free() => _b is { Locked.Length: 0 };
        void Add(Panel to, string icon, string id, string name, string tip, Func<bool> on, Action<WallBench> go, Func<bool>? can = null) => _rib.Add(to, icon, id, name, tip, on, () => { if (_b is { } x) { go(x); _cv.Focus(); } }, can);
        void T(Panel to, string icon, string id, string name, string tip, WallTool t, Func<bool>? can = null) => Add(to, icon, id, name, tip, () => _b?.Tool == t, b => b.Tool = b.Tool == t ? WallTool.Select : t, () => Free() && can?.Invoke() != false);
        bool Hole() => _b!.Holes.Count > 0; bool Zone() => _b!.Zone is not null;
        var sh = _rib.Group("Shufra");
        T(sh, "r-m-vert", "murVertikale", "Vertikale", "Te pamja: kliko fillimin dhe fundin (ose shkruaj gjatësinë). Te prerja: një klik e vë në gjithë katin.\nTe koloncina e zmadhuar: një klik shton një rresht", WallTool.Vert);
        T(sh, "r-m-hor", "murHorizontale", "Horizontale", "Kliko fillimin te pamja, pastaj fundin ose shkruaj gjatësinë", WallTool.Hor);
        T(sh, "r-m-poli", "murPoli", "Polilinjë", "Çfarëdo forme me kulme te pamja; Enter e mbaron", WallTool.Poly);
        T(sh, "r-m-diag", "murDiagonale", "Diagonale", "Kliko pranë qoshes së një hapjeje: shufra 45° vihet vetë, 2·lbd e gjatë", WallTool.Diag, Hole);
        T(sh, "r-m-hapje", "murHapja", "Rreth hapjes", "Çdo klik mbi një dritare shton një shufër në çdo anë të saj; mbi një derë, një shufër te arkitra", WallTool.Opening, Hole);
        var st = _rib.Group("Stafa");
        T(st, "r-m-koloncine", "murKoloncine", "Koloncinë", "Kliko te pamja ose te prerja: brez me shufra dhe stafa të mbyllura në trup ose te skaji i lirë", WallTool.Bound);
        T(st, "r-s-mbyllur", "murMbyllur", "E mbyllur", "Te koloncina e zmadhuar kliko rreshtin e parë dhe të fundit që rrethon stafa", WallTool.Loop, Zone);
        T(st, "r-s-c", "murC", "C", "Te koloncina e zmadhuar kliko rreshtin që mban lidhësja C (grepa 135° në të dy skajet)", WallTool.Tie, Zone);
        T(st, "r-m-zone", "murZone", "Zonë", "Kliko te lartësia ku mbaron zona e dendur e stafave, poshtë ose lart", WallTool.Zone, Zone);
        var ed = _rib.Group("Ndrysho", true);
        T(ed, "n-zgjidh", "murZgjidh", "Zgjidh", "Kliko një shufër, rrjetën, një koloncinë, një rresht, një stafë ose një hapje (Esc)", WallTool.Select);
        Add(ed, "n-kopjo", "murKopjo", "Kopjo", "Shufra e zgjedhur edhe 20 cm më tutje; pastaj tërhiqet ku duhet", never, b => b.CopyBar(), () => Free() && _b!.Selected is not null);
        Add(ed, "n-pasqyro", "murPasqyro", "Pasqyro", "Shufra e zgjedhur te ana tjetër e mesit të murit", never, b => b.MirrorBar(), () => Free() && _b!.Selected is not null);
        Add(ed, "n-fshi", "murFshi", "Fshi", "Del: shufra, rreshti, stafa ose koloncina e zgjedhur", never, b => b.DeletePicked(), () => Free() && _b!.Picked);
        Add(ed, "n-zbraps", "murZbraps", "Zbraps", "Ctrl+Z", never, b => b.Undo(), () => _b?.CanUndo == true);
        Add(ed, "n-perserit", "murPerserit", "Përsërit", "Ctrl+Y", never, b => b.Redo(), () => _b?.CanRedo == true);
    }

    // ================================================================= gjendja

    /// <summary>Butonat dhe fushat sipas gjendjes së tanishme.</summary>
    void Look()
    {
        if (_b is not { } b) { IsEnabled = false; _title.Text = ""; _prompt.Text = ""; return; }
        IsEnabled = true; bool before = _fill; _fill = true; static Visibility V(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
        try
        {
            _title.Text = $"{b.Mark} · {b.St.BaseName}"; BenchRibbon.Light(_one, !b.WholeWall); BenchRibbon.Light(_whole, b.WholeWall); _scope.Visibility = V(b.Pl.Levels.Count > 1); _scope.IsEnabled = b.Locked.Length == 0; _fit.IsEnabled = !b.Whole; _rib.Look();
            bool free = b.Locked.Length == 0, draw = free && WallBench.Draws(b.Tool), pick = free && b.Tool == WallTool.Select, mesh = pick && b.Mesh != ' ', comb = pick && b.Comb >= 0;
            _lenBox.Visibility = V(draw && b.Tool != WallTool.Diag); _diaBox.Visibility = V(draw || mesh); _countBox.Visibility = V(draw); _stepBox.Visibility = V(draw && b.Count > 1 || mesh || comb); _faceBox.Visibility = V(draw); _fromBox.Visibility = V(pick && b.RowAt is not null);
            int dia = draw ? b.Dia : b.Mesh == 'h' ? b.DiaH : b.DiaV(); var list = (draw ? new[] { 8, 10, 12, 14, 16, 18, 20, 22, 25 } : new[] { 8, 10, 12, 14, 16, 18, 20 }).Append(dia).Distinct().OrderBy(q => q).ToList(); if (!_dia.Items.OfType<int>().SequenceEqual(list)) { _dia.Items.Clear(); foreach (int q in list) _dia.Items.Add(q); } _dia.SelectedItem = dia;
            var faces = new[] { b.FaceName(0), b.FaceName(-1), b.FaceName(1) }.Select(s => s.Replace("faqja ", "").Replace("në të dy faqet", "të dyja")).ToList(); if (!_face.Items.OfType<string>().SequenceEqual(faces)) { _face.Items.Clear(); foreach (string s in faces) _face.Items.Add(s); } _face.SelectedIndex = b.Face switch { < 0 => 1, > 0 => 2, _ => 0 };
            if (!_count.IsKeyboardFocusWithin) _count.Text = b.Count.ToString(); if (!_from.IsKeyboardFocusWithin) _from.Text = b.RowAt is { } at ? Num.Cm5(at) : ""; if (!_step.IsKeyboardFocusWithin) _step.Text = Num.Cm5(draw ? b.Step : b.Mesh == 'v' ? b.StepV : b.Mesh == 'h' ? b.StepH : b.Comb == 1 ? b.Steps.S2 : b.Steps.S1);
        }
        finally { _fill = before; }
        Hint();
    }
    void Hint() { if (_b is not { } b) return; string s = b.Prompt; if (_prompt.Text != s) { _prompt.Text = s; _prompt.ToolTip = s; } _len.IsEnabled = b.Reaching is not null; }
}
