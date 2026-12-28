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
/// Skeda "Armimi" e kolonës: sipër për çfarë vlen ndryshimi (kati, katet me të njëjtin seksion, gjithë kolona, gjithë tipi) dhe
/// shiriti me ikona, në mes vizatimi (<see cref="ColumnBenchCanvas"/>), poshtë rreshti i udhëzimit me vlerat e asaj që është
/// zgjedhur. Fleta nuk preket këtu.
/// </summary>
sealed class ColumnBenchView : Grid
{
    readonly ColumnBenchCanvas _cv = new(); readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Background = Brushes.White, Focusable = false };
    readonly BenchRibbon _rib = new(); readonly Button _one = BenchRibbon.Chip("vlenKati"), _same = BenchRibbon.Chip("vlenSeksioni"), _all = BenchRibbon.Chip("vlenKolona");
    readonly CheckBox _type = Tick("vlenTipi"), _twice = Tick("simetrike"); readonly Button _back = Ui.Flat("Kthe prerjen te programi");
    readonly TextBlock _title = Ui.T("", 13, true, null, new Thickness(12, 0, 14, 0)), _prompt = Ui.T("", 12.5, false, null, new Thickness(12, 0, 10, 0));
    readonly ComboBox _dia = BenchRibbon.Pick("kolDia", 62); readonly TextBox _from = BenchRibbon.Box("kolLargesia", 56), _step = BenchRibbon.Box("kolHapi", 56);
    readonly StackPanel _values = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 5, 12, 5) }, _diaBox = Line(), _fromBox = Line(), _stepBox = Line();
    ColumnBench? _b; bool _fill;

    /// <summary>Një gabim i papritur gjatë një veprimi shkon te shiriti i dritares.</summary>
    public Action<string, Action> Guard { get; set; } = (_, a) => a();
    public event Action? SaveAsked { add => _cv.SaveAsked += value; remove => _cv.SaveAsked -= value; }
    public event Action<int>? StoreyAsked { add => _cv.StoreyAsked += value; remove => _cv.StoreyAsked -= value; }
    public event Action? CopyAsked; public Func<bool> CopyOn { get; set; } = () => false;
    public bool Dragging => _cv.Dragging;
    /// <summary>Miu u lëshua pas një tërheqjeje.</summary>
    public event Action? Released { add => _cv.Released += value; remove => _cv.Released -= value; }
    /// <summary>Po hapet një element ose kat tjetër: klikimet dhe tastet presin.</summary>
    public bool Held { set { IsHitTestVisible = !value; _cv.Held = value; } }

    static StackPanel Line() => new() { Orientation = Orientation.Horizontal };
    static CheckBox Tick(string id) { var c = new CheckBox { VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), FontSize = 12, Focusable = false }; AutomationProperties.SetAutomationId(c, id); return c; }

    public ColumnBenchView()
    {
        Background = Brushes.White; AutomationProperties.SetAutomationId(_prompt, "kolUdhezimi"); AutomationProperties.SetAutomationId(_back, "prerjaKthe");
        for (int i = 0; i < 4; i++) RowDefinitions.Add(new RowDefinition { Height = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        void Put(UIElement e, int r) { SetRow(e, r); Children.Add(e); }

        var sub = new DockPanel { Height = 36 }; var right = Line(); right.VerticalAlignment = VerticalAlignment.Center; right.Margin = new Thickness(0, 0, 10, 0); DockPanel.SetDock(right, Dock.Right); right.Children.Add(_back); right.Children.Add(_twice); sub.Children.Add(right);
        _back.Padding = new Thickness(8, 2, 8, 2); _back.FontSize = 11.5; _back.Focusable = false; _back.ToolTip = "Heq shufrat dhe stafat e vendosura me dorë te kjo prerje; hapat e stafave mbeten."; _back.Click += (_, _) => Go("KTHE PRERJEN", () => _b?.ResetSection());
        _twice.Content = "simetrike"; _twice.ToolTip = "Shufra ose stafa që vë, lëviz a fshin në njërën anë bëhet njësoj edhe në anën tjetër të prerjes."; _twice.Click += (_, _) => { if (_b is { } b && !_fill) b.Twice = _twice.IsChecked == true; };
        var left = Line(); left.VerticalAlignment = VerticalAlignment.Center; left.Children.Add(_title); left.Children.Add(Ui.T("Vlen për", 12, false, Ui.Sub, new Thickness(0, 0, 6, 0)));
        left.Children.Add(new Border { BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _one, _same, _all } } }); left.Children.Add(_type); sub.Children.Add(left); Put(BenchRibbon.Band(sub, 1), 0);
        _one.Content = "vetëm ky kat"; _same.Content = "i njëjti seksion"; _all.Content = "gjithë kolona"; _one.ToolTip = "Armimi ndryshon vetëm te kati i zgjedhur."; _all.ToolTip = "Armimi ndryshon te të gjitha katet e kolonës.";
        foreach (var (c, s) in new[] { (_one, EditSession.ColOne), (_same, EditSession.ColSame), (_all, EditSession.ColAll) }) c.Click += (_, _) => Go("VLEN PËR", () => { if (_b is { } b) b.Scope = s; });
        _type.ToolTip = "Kolonat e njëjta (i njëjti tip) marrin të njëjtin armim kur e ruan.\nPa shenjë: vetëm kjo kolonë, që merr shenjën e vet."; _type.Click += (_, _) => { if (_b is { } b && !_fill) Go("TIPI", () => b.WholeType = _type.IsChecked == true); };

        Ribbon(); Put(_rib, 1);
        _scroll.Content = _cv; _scroll.SizeChanged += (_, _) => _cv.Room = _scroll.ActualHeight; Put(_scroll, 2);

        // rreshti i komandës: udhëzimi dhe vlerat e shufrës ose të zonës së zgjedhur
        var cmd = new DockPanel { MinHeight = 38 }; DockPanel.SetDock(_values, Dock.Right); cmd.Children.Add(_values); cmd.Children.Add(_prompt);
        void V(Panel to, string s) => to.Children.Add(Ui.T(s, 12, false, Ui.Sub, new Thickness(8, 0, 4, 0))); void Cm(Panel to) => to.Children.Add(Ui.T("cm", 12, false, Ui.Sub, new Thickness(4, 0, 0, 0)));
        V(_fromBox, "nga qoshja"); _fromBox.Children.Add(_from); Cm(_fromBox); V(_diaBox, "Ø"); _diaBox.Children.Add(_dia); V(_stepBox, "hapi"); _stepBox.Children.Add(_step); Cm(_stepBox);
        _from.ToolTip = "Largësia qendër–qendër nga shufra e qoshes, përgjatë faqes"; foreach (var x in new[] { _fromBox, _diaBox, _stepBox }) _values.Children.Add(x);
        _dia.SelectionChanged += (_, _) => { if (!_fill && _b is { } b && _dia.SelectedItem is int d) Go("DIAMETRI", () => { b.DrawDia = d; _cv.Focus(); }); };
        Field(_from, (b, mm) => b.SetFromCorner(mm)); Field(_step, (b, mm) => { if (b.Zone is { } z) b.SetSpacing(z, mm / 10); });
        Put(BenchRibbon.Band(cmd, 0, 1), 3);
        _cv.Hinted += Hint; _cv.Digit += s => { var f = _fromBox.IsVisible ? _from : _stepBox.IsVisible ? _step : null; if (f is null) return; f.Text = s; f.Focus(); f.CaretIndex = 1; };
    }

    /// <summary>Fusha në cm: Enter e vendos, Esc e lë siç ishte.</summary>
    void Field(TextBox f, Action<ColumnBench, double> go) => f.PreviewKeyDown += (_, e) =>
    {
        if (e.Key == Key.Escape) { e.Handled = true; _cv.Focus(); Look(); }
        if (e.Key == Key.Enter) { e.Handled = true; Go("VLERA", () => { if (_b is { } b && BeamBenchView.Mm(f.Text, out double mm) && mm > 0) go(b, mm); _cv.Focus(); Look(); }); }
    };
    void Go(string what, Action a) => Guard(what, a);

    public void Show(ColumnBench? b)
    {
        if (_b is not null) _b.Changed -= Look; _b = b; if (b is not null) b.Changed += Look; _cv.Show(b); Look();
    }
    public void Grab() { if (IsVisible) _cv.Focus(); }

    void Ribbon()
    {
        _rib.Run = Go; Func<bool> never = () => false; bool Free() => _b is { Locked.Length: 0 };
        void Add(Panel to, string icon, string id, string name, string tip, Func<bool> on, Action<ColumnBench> go, Func<bool>? can = null) => _rib.Add(to, icon, id, name, tip, on, () => { if (_b is { } x) { go(x); _cv.Focus(); } }, can);
        void T(Panel to, string icon, string id, string name, string tip, ColTool t) => Add(to, icon, id, name, tip, () => _b?.Tool == t, b => b.Tool = b.Tool == t ? ColTool.Select : t, Free);
        var sh = _rib.Group("Shufra");
        T(sh, "r-k-shufer", "kolShufer", "Shufër", "Kliko mbi vijën e stafës te prerja: kapet te mesi mes dy shufrave, përballë një tjetre ose në cm të plotë", ColTool.Bar);
        Add(sh, "r-k-shperndaj", "kolShperndaj", "Shpërnda", "Shufrat e çdo faqeje në largësi të barabarta", never, b => b.Spread(), Free);
        var st = _rib.Group("Stafa");
        T(st, "r-s-mbyllur", "kolMbyllur", "E mbyllur", "Kliko dy shufra përballë (qoshet e stafës)", ColTool.Loop);
        Add(st, "r-s-kembe", "kol4", "4 këmbë", "Një stafë e brendshme rreth dy shufrave të mesit, në çdo drejtim që ka shufra", never, b => b.Pairs(), Free);
        T(st, "r-s-c", "kolC", "C", "Lidhëse e hapur C mes dy shufrave (grepa 135° në të dy skajet)", ColTool.Tie);
        Add(st, "r-s-kende", "kolRomb", "Romb", "Stafë rreth shufrave në mes të katër faqeve", never, b => b.AddRhomb(), Free);
        T(st, "r-k-kende", "kolKende", "Me kënde", "Stafë e mbyllur nëpër 3 a më shumë shufra; Enter e mbyll", ColTool.Poly);
        T(st, "r-s-zone", "kolZone", "Zonë", "Kliko te lartësia ku mbaron zona e dendur, poshtë ose lart", ColTool.Zone);
        var ed = _rib.Group("Ndrysho", true);
        T(ed, "n-zgjidh", "kolZgjidh", "Zgjidh", "Kliko një shufër (Shift shton), një stafë ose një zonë; shufra tërhiqet me maus (Esc)", ColTool.Select);
        Add(ed, "n-fshi", "kolFshi", "Fshi", "Del: shufrat ose stafa e zgjedhur", never, b => b.DeletePicked(), () => Free() && (_b!.Picked.Count > 0 || _b.Loop is not null));
        Add(ed, "n-kopjo-te", "kolKopjoTe", "Kopjo armimin te…", "Armimi i këtij kati (ose i gjithë kolonës, sipas \"Vlen për\") vihet te kolona të tjera me të njëjtin seksion; lista hapet djathtas", () => CopyOn(), _ => { CopyAsked?.Invoke(); _rib.Look(); }, Free);
        Add(ed, "n-zbraps", "kolZbraps", "Zbraps", "Ctrl+Z", never, b => b.Undo(), () => _b?.CanUndo == true);
        Add(ed, "n-perserit", "kolPerserit", "Përsërit", "Ctrl+Y", never, b => b.Redo(), () => _b?.CanRedo == true);
    }

    /// <summary>Butonat dhe fushat sipas gjendjes së tanishme.</summary>
    void Look()
    {
        if (_b is not { } b) { IsEnabled = false; _title.Text = ""; _prompt.Text = ""; return; }
        IsEnabled = true; _fill = true;
        try
        {
            _title.Text = $"{b.Mark} · {b.St.BaseName}"; BenchRibbon.Light(_one, b.Scope == EditSession.ColOne); BenchRibbon.Light(_same, b.Scope == EditSession.ColSame); BenchRibbon.Light(_all, b.Scope == EditSession.ColAll);
            bool free = b.Locked.Length == 0; foreach (var c in new Control[] { _one, _same, _all, _type, _twice }) c.IsEnabled = free; _same.Visibility = b.D is { SameLevels.Count: > 1 } d && d.SameLevels.Count < b.S.Storeys.Count ? Visibility.Visible : Visibility.Collapsed; _same.ToolTip = b.D is { } x ? $"Katet me të njëjtin seksion ({x.SameRange})." : null; _all.Visibility = b.S.Storeys.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            _type.Visibility = b.Copies > 1 ? Visibility.Visible : Visibility.Collapsed; _type.Content = $"gjithë tipi {b.Mark} ({b.Copies})"; _type.IsChecked = b.WholeType; _twice.Visibility = b.Symmetric ? Visibility.Visible : Visibility.Collapsed; _twice.IsChecked = b.Twice; _back.Visibility = free && (b.HandBars || b.HandTies) ? Visibility.Visible : Visibility.Collapsed;
            _rib.Look(); bool dia = free && (b.Tool == ColTool.Bar || b.Tool == ColTool.Select && b.Picked.Count > 0); _diaBox.Visibility = dia ? Visibility.Visible : Visibility.Collapsed;
            var list = b.Dias.Append(b.DrawDia).Distinct().OrderBy(q => q).ToList(); if (!_dia.Items.OfType<int>().SequenceEqual(list)) { _dia.Items.Clear(); foreach (int q in list) _dia.Items.Add(q); } _dia.SelectedItem = b.DrawDia;
            _fromBox.Visibility = b.FromCorner is { } at ? Visibility.Visible : Visibility.Collapsed; if (!_from.IsKeyboardFocusWithin) _from.Text = b.FromCorner is { } mm ? Num.F(mm / 10, "0.#") : "";
            double? s = free && b.Zone is { } z && b.D is { } p && z < p.Zones.Count ? p.Zones[z].S : null; _stepBox.Visibility = s is null ? Visibility.Collapsed : Visibility.Visible; if (!_step.IsKeyboardFocusWithin) _step.Text = s is { } v ? Num.F(v / 10, "0.#") : "";
        }
        finally { _fill = false; }
        Hint();
    }
    void Hint() { if (_b is not { } b) return; string s = b.Prompt; if (_prompt.Text != s) { _prompt.Text = s; _prompt.ToolTip = s; } }
}
