using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Skeda "Armimi" e shkallëve dhe e elementeve të tjera me pak fusha: sipër emri dhe për çfarë vlen ndryshimi, shiriti me një ikonë për çdo hekur,
/// në mes prerja e madhe (<see cref="FieldBenchCanvas"/>), poshtë udhëzimi me Ø, hapin ose gjatësinë e shufrës së zgjedhur.
/// </summary>
sealed class FieldBenchView : Grid
{
    readonly FieldBenchCanvas _cv = new(); readonly Border _ribHost = new(); BenchRibbon? _rib; string _ribFor = "";
    readonly TextBlock _title = Ui.T("", 13, true, null, new Thickness(12, 0, 14, 0)), _prompt = Ui.T("", 12.5, false, null, new Thickness(12, 0, 10, 0)), _stepName = Ui.T("", 12, false, Ui.Sub, new Thickness(8, 0, 4, 0)), _stepUnit = Ui.T("cm", 12, false, Ui.Sub, new Thickness(4, 0, 0, 0));
    readonly StackPanel _scopeBox = Line(), _diaBox = Line(), _stepBox = Line(); readonly Button _all = BenchRibbon.Chip("fushaVlenGjitha"), _only = BenchRibbon.Chip("fushaVlenNje"); readonly ComboBox _which = BenchRibbon.Pick("fushaVlenKati", 150), _dia = BenchRibbon.Pick("fushaDia", 62);
    readonly TextBox _step = BenchRibbon.Box("fushaVlera", 56); FieldBench? _b; bool _fill;

    /// <summary>Një gabim i papritur gjatë një veprimi shkon te shiriti i dritares.</summary>
    public Action<string, Action> Guard { get; set; } = (_, a) => a();
    public event Action? SaveAsked { add => _cv.SaveAsked += value; remove => _cv.SaveAsked -= value; }
    static StackPanel Line() => new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

    public FieldBenchView()
    {
        Background = Brushes.White; AutomationProperties.SetAutomationId(_prompt, "fushaUdhezimi"); AutomationProperties.SetAutomationId(_title, "fushaTitulli");
        for (int i = 0; i < 4; i++) RowDefinitions.Add(new RowDefinition { Height = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        void Put(UIElement e, int r) { SetRow(e, r); Children.Add(e); }

        var sub = new DockPanel { Height = 36 }; var zoom = Line(); zoom.Margin = new Thickness(0, 0, 10, 0);
        Button Z(string s, string id, string tip, Action go) { var x = new Button { Content = s, MinWidth = 28, Height = 25, Margin = new Thickness(2, 0, 2, 0), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Cursor = Cursors.Hand, Padding = new Thickness(8, 0, 8, 0), ToolTip = tip, Focusable = false }; AutomationProperties.SetAutomationId(x, id); x.Click += (_, _) => Go("ZMADHIMI", go); return x; }
        zoom.Children.Add(Z("−", "fushaZvogelo", "Zvogëlo (rrota mbi vizatim)", () => _cv.Zoom(1 / 1.3))); zoom.Children.Add(Z("Gjithë prerja", "fushaGjithe", "Gjithë vizatimi (dyklik me rrotën); tërhiq vendin bosh për ta lëvizur", _cv.Fit)); zoom.Children.Add(Z("+", "fushaZmadho", "Zmadho (rrota mbi vizatim)", () => _cv.Zoom(1.3)));
        DockPanel.SetDock(zoom, Dock.Right); sub.Children.Add(zoom); var left = Line(); left.Children.Add(_title); left.Children.Add(_scopeBox); sub.Children.Add(left); Put(BenchRibbon.Band(sub, 1), 0);
        _scopeBox.Children.Add(Ui.T("Vlen për", 12, false, Ui.Sub, new Thickness(0, 0, 6, 0))); _scopeBox.Children.Add(new Border { BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _all, _only } } }); _which.Margin = new Thickness(6, 0, 0, 0); _scopeBox.Children.Add(_which);
        _all.Click += (_, _) => Go("VLEN PËR", () => { if (_b?.ScopeField is { } f) _b.Scope = f.Options[0]; }); _only.Click += (_, _) => Go("VLEN PËR", () => { if (_b?.ScopeField is { } f && _b.Scope == f.Options[0]) _b.Scope = f.Options[1]; });
        _which.SelectionChanged += (_, _) => Set(b => { if (b.ScopeField is { } f && _which.SelectedIndex >= 0) b.Scope = f.Options[_which.SelectedIndex + 1]; _cv.Focus(); });

        Put(_ribHost, 1); Put(_cv, 2);

        // rreshti i komandës: udhëzimi dhe vlerat e shufrës së zgjedhur
        var cmd = new DockPanel { MinHeight = 38 }; var values = Line(); values.Margin = new Thickness(0, 5, 12, 5); DockPanel.SetDock(values, Dock.Right); cmd.Children.Add(values); cmd.Children.Add(_prompt); _prompt.TextTrimming = TextTrimming.CharacterEllipsis;
        _diaBox.Children.Add(Ui.T("Ø", 12, false, Ui.Sub, new Thickness(8, 0, 4, 0))); _diaBox.Children.Add(_dia); _stepBox.Children.Add(_stepName); _stepBox.Children.Add(_step); _stepBox.Children.Add(_stepUnit); values.Children.Add(_diaBox); values.Children.Add(_stepBox); Put(BenchRibbon.Band(cmd, 0, 1), 3);
        _dia.SelectionChanged += (_, _) => Set(b => { if (b.One is { } f && _dia.SelectedItem is int d) b.SetDia(f, d); _cv.Focus(); });
        string was = ""; void Take() { if (_step.Text == was) return; was = _step.Text; Set(b => Typed(b, _step.Text)); }
        _step.GotKeyboardFocus += (_, _) => { was = _step.Text; _step.SelectAll(); }; _step.LostKeyboardFocus += (_, _) => { Take(); Look(); };
        _step.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; _step.Text = was; _cv.Focus(); } if (e.Key == Key.Enter) { e.Handled = true; Take(); _cv.Focus(); Look(); } };
        _cv.Digit += s => { if (!_stepBox.IsVisible) return; _step.Focus(); _step.Text = s; _step.CaretIndex = 1; };
    }

    void Go(string what, Action a) => Guard(what, a);
    void Set(Action<FieldBench> a) { if (!_fill && _b is { } b) Go("VLERA", () => a(b)); }
    static void Typed(FieldBench b, string s)
    {
        if (b.One is not { } f) return; if (FieldBench.HasCount(f)) { if (int.TryParse(s.Trim(), out int n)) b.SetCount(f, n); return; } if (!BeamBenchView.Mm(s, out double mm) || mm <= 0) return; if (FieldBench.HasStep(f)) b.SetStep(f, mm); else b.SetCm(f, mm / 10);
    }

    public void Show(FieldBench? b)
    {
        if (_b is not null) _b.Changed -= Look; _b = b; if (b is not null) { b.Changed += Look; Ribbon(b); } _cv.Show(b); Look();
    }
    public void Grab() { if (IsVisible) _cv.Focus(); }

    // ================================================================= shiriti

    /// <summary>Emri i fushës te ikona dhe te paneli.</summary>
    public static string Title(EditField f) => f.Name.Length > 0 ? f.Name : Cap(f.Key);
    public static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0], CultureInfo.InvariantCulture) + s[1..];
    /// <summary>Ikona e fushës: shufra e saj me të kuqe te prerja e elementit.</summary>
    static string Icon(string kind, EditField f) => kind == StairDesign.Kind ? f.Key switch { "kryesoret" => "r-sh-poshte", "sipër" => "r-sh-siper", "shpërndarëse" => "r-sh-shpernda", StairDesign.KeyReachLo => "r-sh-gjuri1", StairDesign.KeyReachHi => "r-sh-gjuri2", _ => "r-h-drejt" }
        : (kind, f.Key) switch
        {
            (RampDesign.Kind, "kryesoret") => "r-rp-poshte", (RampDesign.Kind, "sipër") => "r-rp-siper", (RampDesign.Kind, "shpërndarëse") => "r-rp-shpernda", (RampDesign.Kind, "kalimi poshtë") => "r-rp-kalim1", (RampDesign.Kind, "kalimi sipër") => "r-rp-kalim2", (RampDesign.Kind, _) => "r-rp-pjerresi",
            (PoolDesign.Kind, "vertikale ujë") => "r-pi-uje", (PoolDesign.Kind, "vertikale dhé") => "r-pi-dhe", (PoolDesign.Kind, "horizontale") => "r-pi-horiz", (PoolDesign.Kind, "fundi poshtë") => "r-pi-fundi1", (PoolDesign.Kind, _) => "r-pi-fundi2",
            (PitDesign.Kind, "fundi") => "r-gr-fundi", (PitDesign.Kind, "muret") => "r-gr-muret", (PitDesign.Kind, _) => "r-gr-gjat",
            (PileDesign.Kind, "gjatësoret") => "r-pl-gjat", (PileDesign.Kind, "poshtë") => "r-pl-poshte", (PileDesign.Kind, _) => "r-pl-spirale",
            (CapDesign.Kind, "rrjeta") => "r-p-rrjete", (CapDesign.Kind, "kurora") => "r-kk-kurora", (CapDesign.Kind, "brezi v") => "r-kk-brez2", (CapDesign.Kind, _) => "r-kk-brez1",
            (JoistDesign.Kind, "poshtë") => "r-tv-poshte", (JoistDesign.Kind, "sipër") => "r-tv-siper", (JoistDesign.Kind, "konsola") => "r-tv-konsol", (JoistDesign.Kind, "stafat") => "r-tv-stafat", (JoistDesign.Kind, _) => "r-tv-rrjeta",
            (Footings.Kind, "poshtë u" or "tërthore") => "r-tm-u", (Footings.Kind, "poshtë v" or "gjatësore") => "r-tm-v", (Footings.Kind, _) => "r-tm-siper",
            _ => null
        } ?? f.Kind switch { FieldKind.Mesh => "r-p-rrjete", FieldKind.Stirrups => "r-s-mbyllur", FieldKind.Count => "r-k-shperndaj", _ => "r-h-drejt" };

    /// <summary>Një ikonë për çdo hekur të elementit: e njëjta gjë si klikimi mbi shufrën.</summary>
    void Ribbon(FieldBench b)
    {
        string sig = b.Kind + ":" + string.Join("|", b.Fields.Select(f => f.Key)); if (sig == _ribFor) return; _ribFor = sig; var rib = _rib = new BenchRibbon { Run = Go }; Func<bool> never = () => false;
        void Add(Panel to, string icon, string id, string name, string tip, Func<bool> on, Action<FieldBench> go, Func<bool>? can = null) => rib.Add(to, icon, id, name, tip, on, () => { if (_b is { } x) { go(x); _cv.Focus(); } }, can);
        foreach (var g in b.Fields.GroupBy(f => FieldBench.HasDia(f) || FieldBench.HasCount(f) ? "Hekurat" : f.Kind == FieldKind.Spacing ? b.Kind == RampDesign.Kind ? "Kalimet" : "Gjatësia" : "Të tjera"))
        {
            var p = rib.Group(g.Key); foreach (var f in g) { string key = f.Key; Add(p, Icon(b.Kind, f), "fusha_" + key.Replace(' ', '_'), key switch { StairDesign.KeyReachLo => "Gjuri poshtë", StairDesign.KeyReachHi => "Gjuri lart", _ => Title(f) }, f.Label, () => _b?.Sel == key, x => x.Pick(x.Sel == key ? null : key)); }
        }
        var ed = rib.Group("Ndrysho", true);
        Add(ed, "n-zbraps", "fushaZbraps", "Zbraps", "Ctrl+Z", never, x => x.Undo(), () => _b?.CanUndo == true); Add(ed, "n-perserit", "fushaPerserit", "Përsërit", "Ctrl+Y", never, x => x.Redo(), () => _b?.CanRedo == true);
        Add(ed, "n-fshi", "fushaFshi", "Si programi", "Heq vlerën me dorë të hekurit të zgjedhur (Delete)", never, x => { if (x.One is { } f) x.Reset(f); }, () => _b?.One is { } f && _b.Hand(f)); _ribHost.Child = rib;
    }

    // ================================================================= gjendja

    void Look()
    {
        if (_b is not { } b) { IsEnabled = false; _title.Text = ""; _prompt.Text = ""; return; }
        IsEnabled = true; bool before = _fill; _fill = true; static Visibility V(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
        try
        {
            _title.Text = b.View.Where.Length > 0 ? $"{b.View.Title} · {b.View.Where}" : b.View.Title; _rib?.Look(); var sf = b.ScopeField; _scopeBox.Visibility = V(sf is not null);
            if (sf is not null)
            {
                bool all = b.Scope == sf.Options[0], floors = sf.Options.Any(o => o.StartsWith(EditSession.StoreyOne) && o != EditSession.GroupOne); _all.Content = sf.Options[0]; BenchRibbon.Light(_all, all); BenchRibbon.Light(_only, !all); _which.Visibility = V(!all && floors);
                _only.Content = floors ? "vetëm një kat" : EditSession.GroupOne; _only.ToolTip = floors ? "Ky kat merr armimin e vet; katet e tjera mbeten si janë." : "Vetëm ky element merr vlerat; të tjerët e tipit mbeten si janë."; var names = sf.Options.Skip(1).Select(o => o.StartsWith(EditSession.StoreyOne) ? o[EditSession.StoreyOne.Length..] : o).ToList();
                if (!_which.Items.OfType<string>().SequenceEqual(names)) { _which.Items.Clear(); foreach (var n in names) _which.Items.Add(n); } _which.SelectedIndex = sf.Options.IndexOf(b.Scope) - 1;
            }
            var f = b.One; bool dia = f is not null && FieldBench.HasDia(f), step = f is not null && (FieldBench.HasStep(f) || FieldBench.HasCount(f) || b.Cm(f) is not null); _diaBox.Visibility = V(dia); _stepBox.Visibility = V(step);
            if (dia) { var l = b.Dias(f!); if (!_dia.Items.OfType<int>().SequenceEqual(l)) { _dia.Items.Clear(); foreach (int q in l) _dia.Items.Add(q); } _dia.SelectedItem = b.Read(f!).D; }
            if (step) { bool n = FieldBench.HasCount(f!); _stepName.Text = FieldBench.HasStep(f!) ? "çdo" : n ? "copa" : FieldBench.Size(f!).Name.ToLowerInvariant(); _stepUnit.Text = FieldBench.HasStep(f!) ? "cm" : FieldBench.Size(f!).Unit; _stepUnit.Visibility = V(!n); if (!_step.IsKeyboardFocusWithin) _step.Text = n ? b.Read(f!).N.ToString() : b.Cm(f!) is { } cm ? Num.F(cm, "0.#") : Num.Cm5(b.Read(f!).S); }
            string s = b.Prompt(); if (_prompt.Text != s) { _prompt.Text = s; _prompt.ToolTip = s; }
        }
        finally { _fill = before; }
    }
}
