using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vk.Core.Drawing;
using Grid = System.Windows.Controls.Grid;
using Size = System.Windows.Size;

namespace Vk.Ui;

/// <summary>
/// Lista "Fletët" (Urimi: "del nje flet me nje tra te vogel dhe rrin bosh … nje tra tjeter ta kopjoj nga fleta tjeter dhe e fus aty"): çdo fletë e
/// llojit me figurën e saj, elementet që mban dhe sa është e mbushur. Klik = hapet; një element (ose gjithë fleta) tërhiqet mbi fletën e hapur.
/// </summary>
sealed class SheetListPane : Grid
{
    /// <summary>Elementet që po tërhiqen: nga cila fletë dhe cilët.</summary>
    public sealed record Load(string Kind, string Code, IReadOnlyList<string> What) { public string Text => string.Join(", ", What); }

    public Action<SheetCard> Open = _ => { };
    /// <summary>Miu lëshoi elementet te kjo pikë e ekranit; true = ishte mbi fletë.</summary>
    public Func<Load, Point, bool> Drop = (_, _) => false;
    /// <summary>Butoni "Sille": si tërheqja, pa maus.</summary>
    public Action<Load> Bring = _ => { };
    /// <summary>Hija që ndjek miun (null = hiqet) dhe a është mbi fletë.</summary>
    public Action<Load?, Point> Ghost = (_, _) => { };

    readonly StackPanel _rows = new(); readonly TextBlock _hint = Ui.T("", 11.5, false, Ui.Sub, new Thickness(12, 6, 12, 8)), _wait = Ui.T("", 12, false, Ui.Orange, new Thickness(12, 8, 12, 4)); readonly ScrollViewer _scroll;
    List<SheetCard> _cards = new(); string _open = "", _marked = ""; readonly Dictionary<Vk.Core.Drawing.Drawing, BitmapSource> _pics = new(ReferenceEqualityComparer.Instance); int _job;
    public IReadOnlyList<SheetCard> Cards => _cards;

    public SheetListPane()
    {
        Background = Brushes.White; RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _scroll = new ScrollViewer { Content = _rows, Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }; _hint.TextWrapping = _wait.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetAutomationId(_wait, "fletetPritja"); SetRow(_wait, 0); SetRow(_scroll, 1); SetRow(_hint, 2); Children.Add(_wait); Children.Add(_scroll); Children.Add(_hint); Wait("");
        _hint.Text = "Tërhiqe një element nga lista mbi fletën e hapur, ose Ctrl+C te njëra fletë dhe Ctrl+V te tjetra.";
    }

    public void Wait(string s) { _wait.Text = s; _wait.Visibility = s.Length > 0 ? Visibility.Visible : Visibility.Collapsed; }

    /// <summary>Fletët e reja; ajo e hapur njihet nga kodi, burimi i provës nga <paramref name="marked"/>.</summary>
    public void Show(List<SheetCard> cards, string open, string marked = "") { _cards = cards; _open = open; _marked = marked; var keep = _pics.Where(kv => cards.Any(c => ReferenceEquals(c.Content, kv.Key))).ToList(); _pics.Clear(); foreach (var kv in keep) _pics[kv.Key] = kv.Value; Fill(); }
    public void Mark(string open, string marked = "") { if (_open == open && _marked == marked) return; _open = open; _marked = marked; Fill(); }

    void Fill()
    {
        int job = ++_job; double at = _scroll.VerticalOffset; _rows.Children.Clear(); var late = new List<(SheetCard C, Image Img)>();
        foreach (var c in _cards) { var (row, img) = Row(c); _rows.Children.Add(row); if (_pics.TryGetValue(c.Content, out var b)) img.Source = b; else late.Add((c, img)); }
        _scroll.ScrollToVerticalOffset(at); int i = 0; Next();
        // figurat vijnë një nga një, kur dritarja nuk ka punë tjetër
        void Next() => Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { if (job != _job || i >= late.Count) return; var (c, img) = late[i++]; try { img.Source = _pics[c.Content] = Thumb(c); } catch (Exception ex) { VkLog.Write("FLETËT-FIGURA", ex); } Next(); }));
    }

    const double TW = 92, TH = 66;
    static BitmapSource Thumb(SheetCard c)
    {
        double k = Math.Min(TW / c.Format.W, TH / c.Format.H) * 2, minW = 0.55 / k; var dv = new DrawingVisual(); var show = c.Content.Items.Where(x => x is not Vk.Core.Drawing.Text { H: < 5 } && x is not Dim).ToList();
        using (var dc = dv.RenderOpen()) { dc.PushTransform(new MatrixTransform(k, 0, 0, k, 0, c.Format.H * k)); dc.DrawRectangle(Brushes.White, null, new Rect(0, -c.Format.H, c.Format.W, c.Format.H)); dc.DrawDrawing(SheetPainter.Build(show, minW)); dc.DrawRectangle(Ui.B(Color.FromRgb(226, 226, 226)), null, new Rect(c.Format.W - 61, -c.Format.H, 61, c.Format.H)); dc.Pop(); }
        var b = new RenderTargetBitmap(Math.Max(1, (int)(c.Format.W * k)), Math.Max(1, (int)(c.Format.H * k)), 96, 96, PixelFormats.Pbgra32); b.Render(dv); b.Freeze(); return b;
    }

    (UIElement Row, Image Img) Row(SheetCard c)
    {
        bool open = c.Code == _open, from = c.Code == _marked; var g = new Grid { Margin = new Thickness(10, 8, 10, 8) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(TW + 12) }); g.ColumnDefinitions.Add(new ColumnDefinition());
        double k = Math.Min(TW / c.Format.W, TH / c.Format.H); var img = new Image { Width = c.Format.W * k, Height = c.Format.H * k, Stretch = Stretch.Fill };
        g.Children.Add(new Border { Child = img, BorderBrush = Ui.B(open ? Ui.Red : Color.FromRgb(190, 190, 190)), BorderThickness = new Thickness(1), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top });
        var p = new StackPanel(); SetColumn(p, 1); g.Children.Add(p);
        var head = new DockPanel(); var fm = Ui.T(c.Format.Name.Replace(" horizontal", " hor.").Replace(" vertikal", " vert."), 11, false, Ui.Sub); DockPanel.SetDock(fm, Dock.Right); fm.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(fm); head.Children.Add(Ui.T(c.Code, 13, true, open ? Ui.DarkRed : Ui.Ink)); p.Children.Add(head);
        var chips = new WrapPanel { Margin = new Thickness(0, 3, 0, 3) }; p.Children.Add(chips);
        foreach (var a in c.Atoms)
        {
            var t = new TextBlock { Text = a, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 172, Foreground = Ui.B(Ui.Ink) };
            var chip = new Border { Child = t, Background = Ui.B(Color.FromRgb(244, 244, 243)), BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(0, 0, 4, 3), Cursor = open ? null : Cursors.SizeAll, ToolTip = open ? a : $"{a}: tërhiqe mbi fletën e hapur" };
            if (!open) Drags(chip, new Load(c.Kind, c.Code, new[] { a }), c); chips.Children.Add(chip);
        }
        var bar = new Grid { Height = 5, Margin = new Thickness(0, 2, 0, 0) }; double f = Math.Clamp(c.Fill, 0.02, 1); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(f, GridUnitType.Star) }); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - f, GridUnitType.Star) });
        var back = new Border { Background = Ui.B(Color.FromRgb(232, 232, 232)), CornerRadius = new CornerRadius(2) }; SetColumnSpan(back, 2); bar.Children.Add(back); bar.Children.Add(new Border { Background = Ui.B(c.Low ? Ui.Orange : Ui.Green), CornerRadius = new CornerRadius(2) }); p.Children.Add(bar);
        var foot = new DockPanel { Margin = new Thickness(0, 2, 0, 0), LastChildFill = false };
        foot.Children.Add(Ui.T(from ? "po sillet te fleta e hapur" : $"e mbushur {c.Fill * 100:0}%", 11, from, from ? Blue : c.Low ? Ui.Orange : Ui.Sub));
        if (!open && !from) { var b = new Button { Content = "Sille këtu", FontSize = 11, Padding = new Thickness(6, 0, 6, 0), Height = 20, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Cursor = Cursors.Hand, ToolTip = $"{string.Join(", ", c.Atoms)}: te fleta e hapur (del prova, pastaj zgjedh zhvendosje ose kopje)" }; AutomationProperties.SetAutomationId(b, "sille_" + c.Code); AutomationProperties.SetName(b, "Sille " + c.Code); DockPanel.SetDock(b, Dock.Right); b.Click += (_, e) => { e.Handled = true; Bring(new Load(c.Kind, c.Code, c.Atoms)); }; foot.Children.Add(b); }
        p.Children.Add(foot);
        var row = new RowBox { Child = g, Background = open ? Ui.B(Ui.RedSoft) : Brushes.White, BorderBrush = Ui.B(open ? Ui.Red : Color.FromRgb(238, 238, 238)), BorderThickness = open ? new Thickness(3, 0, 0, 1) : new Thickness(0, 0, 0, 1), Cursor = Cursors.Hand };
        AutomationProperties.SetAutomationId(row, "fleta_" + c.Code); AutomationProperties.SetName(row, $"{c.Code} {string.Join(", ", c.Atoms)} {c.Fill * 100:0}%{(open ? " hapur" : "")}"); Drags(row, open ? null : new Load(c.Kind, c.Code, c.Atoms), c); return (row, img);
    }
    static readonly Color Blue = Color.FromRgb(21, 101, 192);

    /// <summary>Një klik e hap fletën; e majta e shtypur dhe e lëvizur i merr elementet me vete derisa të lëshohet mbi fletë (Esc e lë).</summary>
    void Drags(FrameworkElement x, Load? load, SheetCard c)
    {
        Point? down = null; bool on = false; Window? w = null;
        void End() { if (on) Ghost(null, default); on = false; down = null; if (w is not null) { w.PreviewKeyDown -= Keys; w = null; } if (x.IsMouseCaptured) x.ReleaseMouseCapture(); }
        void Keys(object s, KeyEventArgs e) { if (e.Key == Key.Escape) { End(); e.Handled = true; } }
        x.MouseLeftButtonDown += (_, e) => { down = e.GetPosition(this); x.CaptureMouse(); w = Window.GetWindow(this); if (w is not null) w.PreviewKeyDown += Keys; e.Handled = true; };
        x.MouseMove += (_, e) => { if (down is not { } d || load is null) return; var q = e.GetPosition(this); if (!on && (q - d).Length < 5) return; on = true; Ghost(load, PointToScreen(q)); };
        x.MouseLeftButtonUp += (_, e) => { if (down is null) return; bool was = on; var q = PointToScreen(e.GetPosition(this)); End(); e.Handled = true; if (!was) Open(c); else Drop(load!, q); };
        x.LostMouseCapture += (_, _) => { if (down is not null) End(); };
    }

    /// <summary>Rreshti i listës: i dukshëm për lexuesit e ekranit dhe për provën automatike.</summary>
    sealed class RowBox : Border { protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this); }
}
