using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Checks;

namespace Vk.Ui;

/// <summary>
/// Paneli djathtas i skedave "Armimi" (trarët, muret): koka me verdiktin, kartelat e asaj që është zgjedhur, kontrolli live dhe poshtë
/// vlerat që merr vetë programi. Rindërtohet pas çdo ndryshimi, por jo më shpesh se sa vizaton ekrani.
/// </summary>
abstract class BenchPanel : StackPanel
{
    protected readonly StackPanel Live = new(); protected readonly EditorView Fields; readonly StackPanel _program = new(); bool _queued, _allChecks; protected const double LabelW = 84;
    protected readonly TextBlock Note = new() { TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Foreground = Ui.B(Ui.Sub), Margin = new Thickness(0, 0, 0, 6) };

    public Action<string, Action> Guard { get; set; } = (_, a) => a();
    /// <summary>Pas një vlere të shkruar, tastiera kthehet te vizatimi.</summary>
    public Action? Done { get; set; }

    /// <summary>Pse nuk ndryshohet armimi; bosh = ndryshohet, null = asgjë e hapur.</summary>
    protected abstract string? Lock { get; }
    bool Free => Lock is { Length: 0 };
    /// <summary>Kartelat e gjendjes së tanishme.</summary>
    protected abstract void Build();

    protected BenchPanel(string title, EditorView fields, UIElement reset)
    {
        Fields = fields; Children.Add(Live); var (card, body, _) = Ui.Card(title); body.Children.Add(Note); body.Children.Add(fields); body.Children.Add(reset); _program.Children.Add(card); Children.Add(_program); fields.Built += Program;
    }

    /// <summary>Vlerat e programit duken vetëm kur ka të tilla.</summary>
    void Program() => _program.Visibility = Lock is not null && Fields.Any ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Disa ndryshime radhazi (tërheqja me maus) japin një rindërtim të vetëm.</summary>
    protected void Queue()
    {
        if (_queued) return; _queued = true; Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { _queued = false; Guard("PANELI", Fill); }));
    }

    protected void Fill()
    {
        // fusha ku po shkruhet mbetet e zgjedhur edhe pas rindërtimit
        string focus = Keyboard.FocusedElement is DependencyObject f && Live.IsAncestorOf(f) ? AutomationProperties.GetAutomationId(f) : "";
        Live.Children.Clear(); Program(); if (Lock is null) return; Build();
        if (focus.Length > 0 && Find(Live, focus) is { } again) again.Focus();
    }
    static UIElement? Find(DependencyObject d, string id)
    {
        foreach (var c in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>()) { if (c is UIElement u && AutomationProperties.GetAutomationId(c) == id) return u; if (Find(c, id) is { } r) return r; } return null;
    }

    // ================================================================= koka

    protected void Head(string title, string sub, ElementCheck c, double perM3, string warn) => Head(title, sub, c, $"hekuri {perM3:0} kg/m³", warn);
    protected void Head(string title, string sub, ElementCheck c, string steel, string warn)
    {
        int bad = c.Lines.Count(l => !l.Ok); var col = !c.HasRebar ? Ui.Grey : bad == 0 ? Ui.Green : Ui.Red;
        var g = new DockPanel { Margin = new Thickness(16, 12, 14, 2) }; var badge = new Border { Background = Ui.B(col), CornerRadius = new CornerRadius(3), Padding = new Thickness(9, 3, 9, 3), VerticalAlignment = VerticalAlignment.Center, Child = Ui.T(!c.HasRebar ? "PA ARMIM" : bad == 0 ? $"KALON {c.Lines.Count}/{c.Lines.Count}" : $"NUK KALON · {bad} nga {c.Lines.Count}", 12, true, Colors.White) };
        DockPanel.SetDock(badge, Dock.Right); g.Children.Add(badge); var t = Ui.T(title, 18, true); t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = title; g.Children.Add(t); Live.Children.Add(g);
        var s = new DockPanel { Margin = new Thickness(16, 0, 14, warn.Length > 0 ? 2 : 10) }; var w = Ui.T(steel, 11.5, false, Ui.Sub); DockPanel.SetDock(w, Dock.Right); s.Children.Add(w); s.Children.Add(Ui.T(sub, 12, false, Ui.Sub)); Live.Children.Add(s);
        if (warn.Length > 0) Live.Children.Add(Ui.T(warn, 12, true, Ui.Orange, new Thickness(16, 0, 14, 10)));
        if (Lock is { Length: > 0 } why) Live.Children.Add(new Border { Background = Ui.B(Ui.RedSoft), BorderBrush = Ui.B(Ui.RedLine), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Margin = new Thickness(12, 0, 12, 10), Padding = new Thickness(10, 6, 10, 6), Child = Wrap(why, Ui.Ink) });
    }

    // ================================================================= pjesët e kartelave

    protected static TextBlock Wrap(string s, Color c, double size = 12) => new() { Text = s, TextWrapping = TextWrapping.Wrap, FontSize = size, Foreground = Ui.B(c) };
    protected StackPanel Card(string title, string right = "", Color? edge = null)
    {
        var (card, body, r) = Ui.Card(title); r.Text = right; if (edge is { } e) card.BorderBrush = Ui.B(e); Live.Children.Add(card); return body;
    }
    protected static StackPanel Line(params UIElement[] e) { var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (var x in e) p.Children.Add(x); return p; }
    protected static TextBlock Unit(string s) => Ui.T(s, 11.5, false, Ui.Sub, new Thickness(6, 0, 0, 0));
    protected static string Cm(double mm) => Num.Cm5(mm);

    protected Button Btn(string text, string id, bool on, Action go, string? tip = null, double min = 30)
    {
        var x = new Button { Content = text, MinWidth = min, Height = 24, Padding = new Thickness(7, 0, 7, 0), Margin = new Thickness(0, 0, 3, 3), FontSize = 12, Cursor = Cursors.Hand, ToolTip = tip, Background = on ? Ui.B(Ui.Red) : Brushes.White, Foreground = on ? Brushes.White : Ui.B(Ui.Ink), BorderBrush = Ui.B(on ? Ui.Red : Color.FromRgb(200, 200, 200)), IsEnabled = Free };
        AutomationProperties.SetAutomationId(x, id); x.Click += (_, _) => { Guard("VLERA", go); Done?.Invoke(); }; return x;
    }
    protected WrapPanel Chips(params (string Text, string Id, bool On, Action Go)[] l) { var p = new WrapPanel { MaxWidth = 300 }; foreach (var (t, id, on, go) in l) p.Children.Add(Btn(t, id, on, go)); return p; }
    protected TextBox Num0(string id, double mm, Action<double> set, double w = 58, bool on = true)
    {
        var t = new TextBox { Text = Cm(mm), Width = w, Height = 24, TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(2, 0, 4, 0), IsEnabled = on && Free }; string was = t.Text; AutomationProperties.SetAutomationId(t, id);
        void Go() { if (t.Text == was) return; if (!BeamBenchView.Mm(t.Text, out double v) || v <= 0) { t.Text = was; return; } was = t.Text; Guard("VLERA", () => set(v)); }
        t.GotKeyboardFocus += (_, _) => t.SelectAll(); t.LostKeyboardFocus += (_, _) => Go(); t.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Go(); } if (e.Key == Key.Escape) { t.Text = was; Done?.Invoke(); e.Handled = true; } }; return t;
    }
    /// <summary>Lidhje si tekst (nën vija), për veprimet e rralla.</summary>
    protected Button Link(string text, string id, Action go) { var x = new Button { Content = text, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.B(Ui.Red), Padding = new Thickness(0), FontSize = 12, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 3, 0, 1) }; AutomationProperties.SetAutomationId(x, id); x.Click += (_, _) => { Guard("VEPRIMI", go); Done?.Invoke(); }; return x; }

    /// <summary>−, numri, +.</summary>
    protected StackPanel Spin(string id, int n, Action<int> set, string show = "")
    {
        var t = Ui.T(show.Length > 0 ? show : n.ToString(), 13, true, null, new Thickness(8, 0, 10, 3)); t.MinWidth = 18; t.TextAlignment = TextAlignment.Center; AutomationProperties.SetAutomationId(t, id + "Copa"); return Line(Btn("−", id + "Minus", false, () => set(n - 1)), t, Btn("+", id + "Plus", false, () => set(n + 1)));
    }

    // ================================================================= kontrolli

    protected void Checks(IReadOnlyList<CheckLine> l, string none)
    {
        var bad = l.Where(x => !x.Ok).ToList(); var c = Card("Kontrolli live", "EC2 · EC8"); if (l.Count == 0) { c.Children.Add(Wrap(none, Ui.Sub)); return; }
        void Row(CheckLine x)
        {
            var col = !x.Ok ? Ui.Red : x.Warn ? Ui.Orange : Ui.Green;
            var g = new DockPanel { Margin = new Thickness(0, 2, 0, 2), ToolTip = x.Ref.Length > 0 ? x.Ref : null }; var m = new TextBlock { Text = x.Sign, Width = 16, FontWeight = FontWeights.Bold, Foreground = Ui.B(col) }; g.Children.Add(m); var t = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = Ui.B(Ui.Ink) };
            t.Inlines.Add(new System.Windows.Documents.Run(x.Name) { FontWeight = x.Ok ? FontWeights.Normal : FontWeights.SemiBold }); if (x.Text.Length > 0) t.Inlines.Add(new System.Windows.Documents.Run("  " + x.Text) { Foreground = Ui.B(x.Ok && !x.Warn ? Ui.Sub : col) }); if (x.Hint.Length > 0) t.Inlines.Add(new System.Windows.Documents.Run("  " + x.Hint) { Foreground = Ui.B(col) }); g.Children.Add(t); c.Children.Add(g);
        }
        foreach (var x in bad) Row(x); var ok = l.Where(x => x.Ok).OrderBy(x => !x.Warn).ToList(); foreach (var x in _allChecks ? ok : ok.Take(Math.Max(0, 5 - bad.Count))) Row(x);
        if (ok.Count + bad.Count > 5) c.Children.Add(Link(_allChecks ? "Vetëm kryesoret" : $"Të gjitha {l.Count} kontrollet", "kontrolletGjitha", () => { _allChecks = !_allChecks; Queue(); }));
    }
}
