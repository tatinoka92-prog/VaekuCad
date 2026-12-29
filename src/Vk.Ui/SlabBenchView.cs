using System.Globalization;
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
/// Skeda "Armimi" e soletave dhe e radierit: sipër kati, rrjeta e zbehtë dhe zmadhimi, pastaj shiriti me ikona, në mes plani
/// (<see cref="SlabBenchCanvas"/>), poshtë rreshti i udhëzimit me vlerat e hekurit që vizatohet.
/// </summary>
sealed class SlabBenchView : Grid
{
    readonly SlabBenchCanvas _cv = new(); readonly BenchRibbon _rib = new(); readonly Button _fit, _slab; readonly CheckBox _under = new() { Content = "Trego edhe rrjetën", VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Focusable = false, ToolTip = "Rrjeta e së njëjtës shtresë duket e zbehtë nën shtesat." };
    readonly TextBlock _title = Ui.T("", 13, true, null, new Thickness(12, 0, 14, 0)), _prompt = Ui.T("", 12.5, false, null, new Thickness(12, 0, 10, 0)), _valueName = Ui.T("", 12, false, Ui.Sub, new Thickness(8, 0, 4, 0)), _valueUnit = Ui.T("", 12, false, Ui.Sub, new Thickness(4, 0, 0, 0));
    readonly ComboBox _dia = BenchRibbon.Pick("solDia", 62), _layer = BenchRibbon.Pick("solShtresa", 84); readonly TextBox _value = BenchRibbon.Box("solVlera", 56), _count = BenchRibbon.Box("solCopa", 36), _step = BenchRibbon.Box("solHapi", 50);
    readonly StackPanel _values = Line(), _valueBox = Line(), _diaBox = Line(), _countBox = Line(), _stepBox = Line(), _layerBox = Line(); SlabBench? _b; bool _fill;

    /// <summary>Një gabim i papritur gjatë një veprimi shkon te shiriti i dritares.</summary>
    public Action<string, Action> Guard { get; set; } = (_, a) => a();
    public event Action? SaveAsked { add => _cv.SaveAsked += value; remove => _cv.SaveAsked -= value; }
    static StackPanel Line() => new() { Orientation = Orientation.Horizontal };

    public SlabBenchView()
    {
        Background = Brushes.White; AutomationProperties.SetAutomationId(_prompt, "solUdhezimi"); AutomationProperties.SetAutomationId(_under, "solRrjeta");
        for (int i = 0; i < 4; i++) RowDefinitions.Add(new RowDefinition { Height = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        void Put(UIElement e, int r) { SetRow(e, r); Children.Add(e); }

        var sub = new DockPanel { Height = 36 }; var zoom = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        Button Z(string s, string id, string tip, Action go) { var b = new Button { Content = s, MinWidth = 28, Height = 25, Margin = new Thickness(2, 0, 2, 0), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Cursor = Cursors.Hand, Padding = new Thickness(8, 0, 8, 0), ToolTip = tip, Focusable = false }; AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Go("ZMADHIMI", go); return b; }
        zoom.Children.Add(Z("−", "solZvogelo", "Zvogëlo (rrota mbi plan)", () => _cv.Zoom(1 / 1.3))); zoom.Children.Add(_fit = Z("Gjithë kati", "solGjithe", "I gjithë kati (dyklik me rrotën); mbaje rrotën shtypur për ta lëvizur", () => _b?.FitFloor())); zoom.Children.Add(_slab = Z("Soleta", "solSoleta", "Soleta e zgjedhur sa pamja", () => _b?.FitSlab())); zoom.Children.Add(Z("+", "solZmadho", "Zmadho (rrota mbi plan)", () => _cv.Zoom(1.3)));
        DockPanel.SetDock(zoom, Dock.Right); sub.Children.Add(zoom); var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; left.Children.Add(_title); left.Children.Add(_under); sub.Children.Add(left); Put(BenchRibbon.Band(sub, 1), 0);
        _under.Click += (_, _) => Go("RRJETA", () => { if (_b is { } b) b.Under = _under.IsChecked == true; });

        Ribbon(); Put(_rib, 1); Put(_cv, 2);

        // rreshti i komandës: udhëzimi dhe vlerat e hekurit që vizatohet
        var cmd = new DockPanel { MinHeight = 38 }; DockPanel.SetDock(_values, Dock.Right); cmd.Children.Add(_values); cmd.Children.Add(_prompt); _values.VerticalAlignment = VerticalAlignment.Center; _values.Margin = new Thickness(0, 5, 12, 5);
        void V(Panel to, string s, UIElement c, bool cm = false) { if (s.Length > 0) to.Children.Add(Ui.T(s, 12, false, Ui.Sub, new Thickness(8, 0, 4, 0))); to.Children.Add(c); if (cm) to.Children.Add(Ui.T("cm", 12, false, Ui.Sub, new Thickness(4, 0, 0, 0))); _values.Children.Add(to); }
        _valueBox.Children.Add(_valueName); _valueBox.Children.Add(_value); _valueBox.Children.Add(_valueUnit); _values.Children.Add(_valueBox); V(_diaBox, "Ø", _dia); V(_countBox, "copa", _count); V(_stepBox, "çdo", _step, true); V(_layerBox, "", _layer); _layerBox.Margin = new Thickness(8, 0, 0, 0); _layer.Items.Add("poshtë"); _layer.Items.Add("sipër"); _layer.ToolTip = "Shtresa ku hyn hekuri i ri";
        _dia.SelectionChanged += (_, _) => Set(b => { if (_dia.SelectedItem is int d) b.Dia = d; _cv.Focus(); }); _layer.SelectionChanged += (_, _) => Set(b => { b.Top = _layer.SelectedIndex == 1; _cv.Focus(); });
        Field(_count, b => { if (int.TryParse(_count.Text, out int n) && n > 0) b.Count = n; }); Field(_step, b => { if (BeamBenchView.Mm(_step.Text, out double mm) && mm > 0) b.Step = mm; });
        Field(_value, b => { string s = _value.Text; _value.Text = ""; if (b.Degrees) { if (double.TryParse(s.Trim().Replace(',', '.').Replace("°", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out double a)) b.TypeValue(a); } else if (BeamBenchView.Mm(s, out double mm)) b.TypeValue(mm); });
        Put(BenchRibbon.Band(cmd, 0, 1), 3);
        _cv.Hinted += Hint; _cv.Digit += s => { if (!_valueBox.IsVisible || !_value.IsEnabled) return; _value.Text = s; _value.Focus(); _value.CaretIndex = 1; };
    }
    void Go(string what, Action a) => Guard(what, a);
    void Set(Action<SlabBench> a) { if (!_fill && _b is { } b) Go("VLERA", () => a(b)); }
    /// <summary>Fusha: Enter ose dalja prej saj e vendos (gjatësia vetëm me Enter), Esc e lë siç ishte.</summary>
    void Field(TextBox f, Action<SlabBench> go)
    {
        string was = ""; void Take() { if (f.Text == was) return; Set(go); was = f.Text; }
        f.GotKeyboardFocus += (_, _) => was = ReferenceEquals(f, _value) ? "" : f.Text; f.LostKeyboardFocus += (_, _) => { if (!ReferenceEquals(f, _value)) Take(); Look(); };
        f.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; f.Text = was; _cv.Focus(); } if (e.Key == Key.Enter) { e.Handled = true; Take(); _cv.Focus(); Look(); } };
    }

    public void Show(SlabBench? b)
    {
        if (_b is not null) _b.Changed -= Look; _b = b; if (b is not null) b.Changed += Look; _cv.Show(b); Look();
    }
    public void Grab() { if (IsVisible) _cv.Focus(); }

    // ================================================================= shiriti

    void Ribbon()
    {
        _rib.Run = Go; Func<bool> never = () => false; bool Free() => _b is { Locked.Length: 0 };
        void Add(Panel to, string icon, string id, string name, string tip, Func<bool> on, Action<SlabBench> go, Func<bool>? can = null) => _rib.Add(to, icon, id, name, tip, on, () => { if (_b is { } x) { go(x); _cv.Focus(); } }, can);
        void T(Panel to, string icon, string id, string name, string tip, SlabTool t, Func<bool>? can = null) => Add(to, icon, id, name, tip, () => _b?.Tool == t, b => b.Tool = b.Tool == t ? SlabTool.Select : t, () => Free() && can?.Invoke() != false);
        var sh = _rib.Group("Shufra");
        T(sh, "r-h-drejt", "solDrejt", "Drejt", "Kliko fillimin, fundin (ose shkruaj gjatësinë) dhe pastaj deri ku shpërndahet; Enter = me numrin e copave poshtë", SlabTool.Straight);
        T(sh, "r-h-grep", "solGrep", "Me grep", "Si shufra e drejtë, me këmbë te fundi (skaji i soletës)", SlabTool.Hook);
        T(sh, "r-h-u", "solU", "U", "Shufër me këmbë në të dy anët, me lartësinë e soletës", SlabTool.U);
        T(sh, "r-h-poli", "solPoli", "Polilinjë", "Shufër e përkulur në plan: kliko kulmet, Enter e mbaron, pastaj deri ku shpërndahet. Te qoshet ndjek skajin e soletës me shtresën mbrojtëse; Ctrl+Z heq kulmin e fundit", SlabTool.Poly);
        T(sh, "r-p-rrjete", "solRrjete", "Rrjetë", "Dy qoshe: rrjetë shtesë në të dy drejtimet, sipas akseve të panelit, e prerë te skajet dhe hapjet", SlabTool.Grid);
        T(sh, "r-p-shtese", "solShtese", "Shtesë", "Një klik mbi traun, murin ose kolonën: shufrat dalin vetë 0.25·ln në çdo anë", SlabTool.Extra);
        T(sh, "r-p-hapje", "solHapje", "Rreth hapjes", "Një klik brenda hapjes: shufra diagonale te qoshet, poshtë dhe sipër; pranë një qosheje: vetëm aty", SlabTool.Hole, () => _b!.Fl.Slabs.Any(s => s.Holes.Count > 0));
        var zn = _rib.Group("Rrjeta");
        T(zn, "r-p-zone", "solZona", "Kufi zonash", "Radieri dhe soleta pa trarë mbi dy rrjeta aksesh: vizato kufirin ku shufrat ndryshojnë drejtim; aty mbivendosen me l0", SlabTool.Zone, () => _b!.Fl.Slabs.Any(_b.Zonable));
        var sn = _rib.Group("Shënime");
        T(sn, "r-n-etikete", "solEtikete", "Etiketë", "Kliko shufrat, pastaj ku del etiketa e tyre; del aty edhe te fleta. Etiketën e vendosur e tërheq me maus, Delete e kthen te vendi i programit", SlabTool.Label);
        T(sn, "r-n-kuote", "solKuote", "Kuotë", "Dy pika (qoshe, faqe, akse, skaje shufrash), pastaj ku del vija. Ndjek elementet dhe shufrat kur lëvizin; Shift = drejt nga pika te pika", SlabTool.Dim);
        var ed = _rib.Group("Ndrysho", true);
        T(ed, "n-zgjidh", "solZgjidh", "Zgjidh", "Kliko shufrat, ose tërhiq dritare zgjedhjeje; Ctrl shton, dyklik = të gjitha me të njëjtin pozicion (Esc)", SlabTool.Select);
        T(ed, "n-leviz", "solLeviz", "Zhvendos", "Pika e nisjes, pastaj ku shkon, ose shkruaj largësinë", SlabTool.Move);
        T(ed, "n-kopjo", "solKopjo", "Kopjo", "Si zhvendosja, por origjinali mbetet; vazhdon me kopje të tjera (Esc)", SlabTool.Copy);
        T(ed, "n-rrotullo", "solRrotullo", "Rrotullo", "Kliko drejtimin e ri, ose shkruaj gradët", SlabTool.Rotate);
        T(ed, "n-pasqyro", "solPasqyro", "Pasqyro", "Dy pika të boshtit; origjinali mbetet", SlabTool.Mirror);
        T(ed, "n-shtrij", "solZgjat", "Zgjat", "Kliko shufrat pranë skajit, pastaj deri ku shkon", SlabTool.Stretch);
        T(ed, "n-prit", "solPrit", "Prit", "Kliko shufrat ku priten; dy pjesët mbivendosen me l0 (Shift = pa mbivendosje)", SlabTool.Cut);
        Add(ed, "n-fshi", "solFshi", "Fshi", "Del", never, b => b.DeletePicked(), () => Free() && (_b!.Picked.Count > 0 || _b.Cut >= 0 || _b.Note is not null));
        Add(ed, "n-zbraps", "solZbraps", "Zbraps", "Ctrl+Z", never, b => b.Undo(), () => _b?.CanUndo == true);
        Add(ed, "n-perserit", "solPerserit", "Përsërit", "Ctrl+Y", never, b => b.Redo(), () => _b?.CanRedo == true);
    }

    // ================================================================= gjendja

    /// <summary>Butonat dhe fushat sipas gjendjes së tanishme.</summary>
    void Look()
    {
        if (_b is not { } b) { IsEnabled = false; _title.Text = ""; _prompt.Text = ""; return; }
        IsEnabled = true; bool before = _fill; _fill = true; static Visibility V(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
        try
        {
            _title.Text = b.FloorText; _under.IsChecked = b.Under; _rib.Look(); bool draw = b.Locked.Length == 0 && SlabBench.Draws(b.Tool), bar = b.Tool is SlabTool.Straight or SlabTool.Hook or SlabTool.U or SlabTool.Poly, type = bar || b.Tool is SlabTool.Move or SlabTool.Copy or SlabTool.Rotate;
            _valueBox.Visibility = V(type); _diaBox.Visibility = V(draw); _countBox.Visibility = V(bar); _stepBox.Visibility = V(draw && b.Tool != SlabTool.Hole); _layerBox.Visibility = V(bar || b.Tool == SlabTool.Grid);
            var list = b.Dias.Append(b.Dia).Distinct().OrderBy(q => q).ToList(); if (!_dia.Items.OfType<int>().SequenceEqual(list)) { _dia.Items.Clear(); foreach (int q in list) _dia.Items.Add(q); } _dia.SelectedItem = b.Dia; _layer.SelectedIndex = b.Top ? 1 : 0;
            if (!_count.IsKeyboardFocusWithin) _count.Text = b.Count.ToString(); if (!_step.IsKeyboardFocusWithin) _step.Text = Num.Cm5(b.Step);
        }
        finally { _fill = before; }
        Hint();
    }
    void Hint()
    {
        if (_b is not { } b) return; string s = b.Prompt; if (_prompt.Text != s) { _prompt.Text = s; _prompt.ToolTip = s; } _value.IsEnabled = b.Reaching is not null || b.Degrees && b.Picked.Count > 0;
        _valueName.Text = b.Degrees ? "këndi" : b.Tool is SlabTool.Move or SlabTool.Copy ? "largësia" : b.Spreading ? "zona" : "gjatësia"; _valueUnit.Text = b.Degrees ? "°" : "cm";
    }
}
