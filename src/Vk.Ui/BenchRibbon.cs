using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Vk.Ui;

/// <summary>
/// Shiriti me ikona i skedave "Armimi" (trarët, kolonat): grupe me ikona të mëdha për vizatimin dhe të vogla për ndryshimin. Kur
/// dritarja është e ngushtë, shiriti zvogëlohet në vend që të pritet.
/// </summary>
sealed class BenchRibbon : Border
{
    readonly List<(Button B, Func<bool> On, Func<bool>? Can)> _all = new();
    readonly StackPanel _row = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 0) }; readonly ScaleTransform _k = new(1, 1);
    /// <summary>Veprimi i një butoni (emri i tij dhe puna): dritarja i kap gabimet.</summary>
    public Action<string, Action> Run { get; set; } = (_, a) => a();

    public BenchRibbon()
    {
        _row.LayoutTransform = _k; Child = _row; Background = Ui.B(Color.FromRgb(252, 252, 251)); BorderBrush = Ui.B(Color.FromRgb(217, 217, 217)); BorderThickness = new Thickness(0, 0, 0, 1); ClipToBounds = true;
        SizeChanged += (_, _) =>
        {
            var all = new Size(double.PositiveInfinity, double.PositiveInfinity); _row.Measure(all); double w = _row.DesiredSize.Width / _k.ScaleX, room = ActualWidth; if (w < 1 || room < 1) return;
            // shkrimet nuk zvogëlohen saktësisht njësoj: matet sërish derisa hyn
            for (double q = Math.Clamp(Math.Floor(room / w * 50) / 50, 0.6, 1); ; q -= 0.02) { if (Math.Abs(q - _k.ScaleX) > 0.001) _k.ScaleX = _k.ScaleY = q; _row.Measure(all); if (_row.DesiredSize.Width <= room + 0.5 || q <= 0.56) break; }
        };
    }

    public Panel Group(string caption, bool small = false)
    {
        Panel p = small ? new WrapPanel { Orientation = Orientation.Vertical, Height = 68, VerticalAlignment = VerticalAlignment.Center } : new StackPanel { Orientation = Orientation.Horizontal, Height = 72 };
        var g = new DockPanel(); var t = Ui.T(caption, 10.5, false, Color.FromRgb(138, 138, 138), new Thickness(0, 0, 0, 2)); t.HorizontalAlignment = HorizontalAlignment.Center; DockPanel.SetDock(t, Dock.Bottom); g.Children.Add(t); g.Children.Add(new Border { Child = p, Height = 72 });
        _row.Children.Add(new Border { Child = g, BorderBrush = Ui.B(Color.FromRgb(226, 226, 226)), BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(5, 0, 5, 0) }); return p;
    }

    /// <summary>Ikona e madhe (r-…, me emrin poshtë) ose e vogël; <paramref name="on"/> = e ndezur, <paramref name="can"/> = e lejuar tani.</summary>
    public void Add(Panel to, string icon, string id, string name, string tip, Func<bool> on, Action go, Func<bool>? can = null)
    {
        bool small = icon[0] != 'r'; UIElement body = small ? SvgIcons.Of(icon, 23, 23) : new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { SvgIcons.Of(icon, 48, 40), new TextBlock { Text = name, FontSize = 11, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 2, 0, 0) } } };
        var b = new Button { Content = body, Cursor = Cursors.Hand, ToolTip = $"{name}\n{tip}", Focusable = false, Padding = new Thickness(0), BorderThickness = new Thickness(1) }; ToolTipService.SetShowOnDisabled(b, true);
        if (small) { b.Width = 32; b.Height = 30; b.Margin = new Thickness(2); } else { b.MinWidth = 55; b.Height = 69; b.Margin = new Thickness(0, 1, 1, 0); }
        AutomationProperties.SetName(b, name); AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Run(name.ToUpperInvariant(), go); to.Children.Add(b); _all.Add((b, on, can));
    }

    /// <summary>Butonat e ndezur dhe të lejuar sipas gjendjes së tanishme.</summary>
    public void Look()
    {
        foreach (var (c, on, can) in _all) { bool lit = on(); c.IsEnabled = can?.Invoke() != false; c.Background = lit ? Ui.B(Ui.RedSoft) : Brushes.Transparent; c.BorderBrush = lit ? Ui.B(Ui.Red) : Brushes.Transparent; c.Opacity = c.IsEnabled ? 1 : 0.4; }
    }

    // ---- pjesë të përbashkëta të rreshtave sipër dhe poshtë pamjes
    public static Border Band(UIElement c, double bottom, double top = 0) => new() { Child = c, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, top, 0, bottom) };
    public static TextBox Box(string id, double w) { var t = new TextBox { Width = w, Height = 24, TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(2, 0, 4, 0) }; AutomationProperties.SetAutomationId(t, id); return t; }
    public static ComboBox Pick(string id, double w) { var c = Ui.Combo(w); c.Margin = new Thickness(0); c.Height = 24; AutomationProperties.SetAutomationId(c, id); return c; }
    public static Button Chip(string id) { var b = new Button { Padding = new Thickness(10, 2, 10, 2), BorderThickness = new Thickness(0), Cursor = Cursors.Hand, Focusable = false, FontSize = 12 }; AutomationProperties.SetAutomationId(b, id); return b; }
    public static void Light(Button c, bool on) { c.Background = on ? Ui.B(Ui.Red) : Brushes.White; c.Foreground = on ? Brushes.White : Ui.B(Ui.Ink); }
}
