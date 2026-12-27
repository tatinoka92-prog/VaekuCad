using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Grid = Vk.Core.Grid;

namespace Vk.Ui;

/// <summary>Kush e përdor shiritin e rreshtimit: fleta (blloqet) ose plani (etiketat dhe kuotat).</summary>
public sealed class AlignHost
{
    /// <summary>Zgjedhja sipas radhës; i pari është baza.</summary>
    public required Func<IReadOnlyList<string>> Keys { get; init; }
    public required Func<IReadOnlyList<IReadOnlyList<string>>> Groups { get; init; }
    /// <summary>Njësitë e zgjedhjes: brenda grupit (çdo bllok më vete) ose grupet si një copë, te boshtet e kthyera (radian).</summary>
    public required Func<bool, double, List<AlignUnit>> Units { get; init; }
    /// <summary>Zhvendosjet si një veprim i vetëm, me emrin e tij.</summary>
    public required Action<Dictionary<string, P2>, string> Apply { get; init; }
    public required Action<List<List<string>>, string> Regroup { get; init; }
    public required Action<string> Say { get; init; }
    public required Action<string, Action> Guard { get; init; }
    public Func<Box?> Area { get; init; } = () => null;
    /// <summary>Fokusi kthehet te fleta pas çdo butoni, që Ctrl+G, Ctrl+Z dhe shigjetat të vazhdojnë pa klikuar sërish.</summary>
    public Action? Back { get; init; }
    public Func<IEnumerable<Grid>> Grids { get; init; } = () => Session.Project?.Grids ?? Enumerable.Empty<Grid>();
    /// <summary>Blloqet që do të binin njëri mbi tjetrin hapen; etiketat jo.</summary>
    public bool Apart { get; init; } = true;
    public int Digits { get; init; } = 1;
    /// <summary>"blloqe", "etiketa".</summary>
    public string Many { get; init; } = "blloqe";
}

/// <summary>
/// "Rreshto": skajet dhe mesi, shpërndarja e barabartë ose me hap në mm, rrjeta, grupet (Ctrl+G) dhe drejtimi i një aksi të pjerrët. I njëjti
/// shirit te fletët, te detajet dhe te etiketat e planit; baza dhe drejtimi mbahen mend nga dritarja në dritare.
/// </summary>
public sealed class AlignBar : WrapPanel
{
    static bool _edge; static double _deg; static string _dirName = ""; static double? _gap;
    readonly AlignHost _h; readonly List<(Button B, int Min)> _icons = new(); readonly Button _bind, _loose, _more; readonly StackPanel _modes; readonly Button _between, _within; readonly TextBox _step; bool? _inside; string _was = "";

    public AlignBar(AlignHost host, bool title = true)
    {
        _h = host; VerticalAlignment = VerticalAlignment.Center;
        if (title) Children.Add(Ui.T("Rreshto", 12, false, Ui.Sub, new Thickness(6, 3, 4, 0)));
        Side("a-majtas", "majtas", "Majtas: skajet e majta në një vijë", NoteAlign.Left); Side("a-mesx", "qender", "Qendër: mesi në një vijë vertikale (prerjet sipas betonit)", NoteAlign.CenterX); Side("a-djathtas", "djathtas", "Djathtas: skajet e djathta në një vijë", NoteAlign.Right); Sep();
        Side("a-siper", "siper", "Sipër: skajet e sipërme në një vijë", NoteAlign.Top); Side("a-mesy", "mes", "Mes: mesi në një vijë horizontale (prerjet sipas betonit)", NoteAlign.CenterY); Side("a-poshte", "poshte", "Poshtë: skajet e poshtme në një vijë", NoteAlign.Bottom); Sep();
        Spread("a-shph", "shph", "Shpërndaj horizontalisht", false); Spread("a-shpv", "shpv", "Shpërndaj vertikalisht", true);
        _step = new TextBox { Width = 44, Height = 22, VerticalContentAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new Thickness(3, 1, 2, 1), ToolTip = "Hapësira ndërmjet, mm letre. \"auto\": skajet mbeten dhe hapësirat bëhen të barabarta." }; AutomationProperties.SetAutomationId(_step, "rreshto_hapi"); StepText();
        _step.LostKeyboardFocus += (_, _) => ReadStep(); _step.KeyDown += (_, e) => { if (e.Key == Key.Enter) { ReadStep(); e.Handled = true; } }; Children.Add(_step); Children.Add(Ui.T("mm", 11.5, false, Ui.Sub, new Thickness(0, 3, 2, 0))); Sep();
        if (_h.Apart) { Icon("a-rrjete", "rrjete", "Rrjetë: çdo rresht në një vijë dhe çdo kolonë në një vijë", 2, () => Move(AlignTools.Rows(Units(out double rad), rad, rad == 0 ? _h.Area() : null), "Rrjetë")); Sep(); }
        _bind = Icon("a-grupo", "grupo", "Grupo (Ctrl+G): zgjidhen, lëvizin dhe rreshtohen si një copë; Alt+klik zgjedh vetëm njërin", 2, Bind); _loose = Icon("a-zberthe", "zberthe", "Zbërthe grupin (Ctrl+Shift+G)", 1, Loose);
        _between = Mode("Grupet mes tyre", "mes_grupeve", "Çdo grup lëviz si një copë; largësitë brenda tij nuk ndryshojnë", false); _within = Mode("Brenda grupit", "brenda", "Rreshtohen pjesët e grupit mes tyre", true);
        _modes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 0, 0, 0) }; _modes.Children.Add(_between); _modes.Children.Add(_within); Children.Add(_modes);
        _more = new Button { Height = 24, Margin = new Thickness(5, 0, 2, 0), Padding = new Thickness(7, 0, 7, 0), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Cursor = Cursors.Hand, ToolTip = "Baza dhe drejtimi i rreshtimit" }; AutomationProperties.SetAutomationId(_more, "rreshto_sipas"); _more.Click += (_, _) => Menu(); Children.Add(_more);
        Look();
    }

    bool Inside => _inside ?? _h.Groups().Count > 0 && _h.Keys() is { Count: > 1 } k && _h.Units(false, 0).Count < 2;      // vetëm një grup i zgjedhur: rreshtohen pjesët e tij
    List<AlignUnit> Units(out double rad) { rad = _deg * Math.PI / 180; return _h.Units(Inside, rad); }

    /// <summary>Gjendja e butonave për zgjedhjen e tanishme.</summary>
    public void Look()
    {
        var k = _h.Keys(); string now = string.Join("|", k); if (now != _was) { _was = now; _inside = null; } var g = _h.Groups(); bool any = k.Any(x => Bundles.Of(g, x) is not null);
        foreach (var (b, min) in _icons) b.IsEnabled = k.Count >= min; _loose.IsEnabled = any; _bind.IsEnabled = k.Count > 1 && !(Bundles.Of(g, k[0]) is { } one && one.Count == k.Count && k.All(x => one.Contains(x, StringComparer.OrdinalIgnoreCase)));
        _modes.Visibility = any && k.Count > 1 ? Visibility.Visible : Visibility.Collapsed; bool i = Inside; Paint(_between, !i); Paint(_within, i);
        _more.Content = (_edge ? "Sipas skajit" : "Sipas të parit") + (_deg != 0 ? $" · {_dirName}" : "") + " ▾";
        static void Paint(Button b, bool on) { b.Background = on ? Ui.B(Ui.RedSoft) : Brushes.White; b.BorderBrush = Ui.B(on ? Ui.Red : Ui.Line); b.Foreground = Ui.B(on ? Ui.DarkRed : Ui.Sub); }
    }

    // ================================================================= butonat

    Button Icon(string icon, string id, string tip, int min, Action go)
    {
        var b = new Button { Content = SvgIcons.Of(icon, 18, 18), Width = 27, Height = 24, Padding = new Thickness(0), Margin = new Thickness(1, 0, 1, 0), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Cursor = Cursors.Hand, IsEnabled = false, ToolTip = tip + (min > 1 ? $"\nZgjidh {(min > 2 ? "tre" : "dy")} ose më shumë {_h.Many}: Ctrl+klik, ose dritare me maus. I pari i zgjedhur (portokalli) mbetet në vend." : "") };
        ToolTipService.SetShowOnDisabled(b, true); AutomationProperties.SetAutomationId(b, "rreshto_" + id); AutomationProperties.SetName(b, tip.Split(':')[0]); b.IsEnabledChanged += (_, _) => b.Opacity = b.IsEnabled ? 1 : 0.4; b.Opacity = 0.4; b.Click += (_, _) => { _h.Guard("RRESHTO", go); _h.Back?.Invoke(); }; _icons.Add((b, min)); Children.Add(b); return b;
    }
    void Side(string icon, string id, string tip, NoteAlign how) => Icon(icon, id, tip, 2, () => Move(AlignTools.Side(Units(out double rad), how, rad, _edge, _h.Apart, rad == 0 ? _h.Area() : null, _h.Digits), tip.Split(':')[0]));
    void Spread(string icon, string id, string tip, bool down) => Icon(icon, id, tip + ": hapësira të barabarta, ose hapi që shkruan pranë", 2, () =>
    {
        ReadStep(); var u = Units(out double rad); if (_gap is null && u.Count < 3) { _h.Say("Për hapësira të barabarta duhen tre; me dy shkruaj hapin në mm."); return; } Move(AlignTools.Spread(u, down, rad, _gap, _h.Digits), tip);
    });
    void Sep() => Children.Add(new Border { Width = 1, Height = 18, Background = Ui.B(Ui.Line), Margin = new Thickness(4, 3, 4, 3) });
    Button Mode(string text, string id, string tip, bool inside)
    {
        var b = new Button { Content = text, Height = 24, Padding = new Thickness(7, 0, 7, 0), Margin = new Thickness(0, 0, 2, 0), Cursor = Cursors.Hand, ToolTip = tip, FontSize = 11.5 }; AutomationProperties.SetAutomationId(b, "rreshto_" + id); b.Click += (_, _) => { _inside = inside; Look(); _h.Back?.Invoke(); }; return b;
    }

    void StepText() => _step.Text = _gap is { } g ? Num.F(g, "0.#") : "auto";
    void ReadStep()
    {
        var s = _step.Text.Trim().Replace(',', '.'); if (s.Length == 0 || s.StartsWith("a", StringComparison.OrdinalIgnoreCase)) _gap = null; else if (double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) && v is >= 0 and <= 500) _gap = v; else _h.Say("Hapi: nga 0 deri 500 mm, ose \"auto\""); StepText();
    }

    void Menu()
    {
        var m = new ContextMenu { PlacementTarget = _more, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        void I(string text, bool on, Action go) { var i = new MenuItem { Header = text, IsChecked = on }; i.Click += (_, _) => { go(); Look(); }; m.Items.Add(i); }
        I("Sipas të parit të zgjedhur (portokalli)", !_edge, () => _edge = false); I("Sipas skajit të zgjedhjes", _edge, () => _edge = true); m.Items.Add(new Separator()); I("Horizontal dhe vertikal", _deg == 0, () => { _deg = 0; _dirName = ""; });
        foreach (var (name, deg) in AlignTools.Directions(_h.Grids())) I("Paralel me " + name, Math.Abs(deg - _deg) < 0.05, () => { _deg = deg; _dirName = name; }); m.IsOpen = true;
    }

    // ================================================================= veprimet

    void Move(Dictionary<string, P2> by, string what) { if (by.Count == 0) _h.Say($"{_h.Keys().Count} {_h.Many}: janë tashmë të rreshtuara."); else _h.Apply(by, what); Look(); }

    public void Bind()
    {
        var k = _h.Keys(); if (k.Count < 2) { _h.Say($"Zgjidh dy ose më shumë {_h.Many} për t'i grupuar."); return; } _h.Regroup(Bundles.Bind(_h.Groups(), k), $"U grupuan {k.Count} {_h.Many}: lëvizin si një copë. Alt+klik zgjedh vetëm njërin, Ctrl+Shift+G i zbërthen."); _inside = null; Look();
    }
    public void Loose()
    {
        var k = _h.Keys(); var g = _h.Groups(); if (!k.Any(x => Bundles.Of(g, x) is not null)) { _h.Say("Zgjedhja nuk është grup."); return; } _h.Regroup(Bundles.Loose(g, k), "Grupi u zbërthye."); _inside = null; Look();
    }
}
