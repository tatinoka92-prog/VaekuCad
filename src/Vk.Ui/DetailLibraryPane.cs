using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Details;
using Vk.Core.Drawing;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// "Biblioteka e detajeve" (Urimi: "nje biblotek shum te detajuar me detaje konstruktive qe me drag and drop mund ti fus ne flet"): kërkimi, llojet
/// dhe figurat. Një detaj tërhiqet mbi fletë, ose shtohet me klik të dyfishtë. E njëjta listë te dritarja "Detajet" dhe te çdo fletë tjetër.
/// </summary>
sealed class DetailLibraryPane : Grid
{
    /// <summary>Detaji që po tërhiqet dhe pika e ekranit; null = tërheqja mbaroi.</summary>
    public Action<DetailEntry?, Point> Dragging = (_, _) => { };
    /// <summary>U lëshua te kjo pikë e ekranit.</summary>
    public Action<DetailEntry, Point> Dropped = (_, _) => { };
    /// <summary>Klik i dyfishtë (ose Enter): programi i gjen vend vetë.</summary>
    public Action<DetailEntry> Add = _ => { };
    /// <summary>"+ Ruaj një detaj timin nga fleta".</summary>
    public Action SaveOwn = () => { };
    /// <summary>Një detaj i ruajtur u fshi nga biblioteka.</summary>
    public Action<DetailEntry> Deleted = _ => { };

    readonly TextBox _search = new() { Height = 28, Margin = new Thickness(12, 6, 12, 6), Padding = new Thickness(6, 0, 6, 0), VerticalContentAlignment = VerticalAlignment.Center, BorderBrush = Ui.B(Ui.Line) }; readonly TextBlock _hint = Ui.T("Kërko: nyje, waterstop, kokë…", 12, false, Ui.Grey, new Thickness(21, 0, 0, 0));
    readonly WrapPanel _chips = new() { Margin = new Thickness(10, 0, 8, 4) }, _tiles = new() { Margin = new Thickness(8, 2, 4, 8) }; readonly ScrollViewer _scroll; readonly TextBlock _none = Ui.T("", 12, false, Ui.Sub, new Thickness(12, 8, 12, 8));
    string _cat = ""; int _job; bool _asked, _away; List<OwnDetail> _own = new();

    /// <summary>Ku rrinë detajet e ruajtura nga përdoruesi te ky kompjuter.</summary>
    public static string OwnDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VAEKU", "detajet");
    public IReadOnlyList<OwnDetail> Own => _own;
    /// <summary>Një detaj u ruajt ose u fshi: listat e dritareve të tjera lexohen prapë.</summary>
    static event Action<DetailLibraryPane>? OwnChanged;
    void OwnFrom(DetailLibraryPane by) { if (by != this && _asked) Reload(); }
    /// <summary>U ruajt një detaj i ri: del te "Të miat".</summary>
    public void Saved() { Reload(OwnDetail.Cat); OwnChanged?.Invoke(this); }

    public DetailLibraryPane()
    {
        Background = Brushes.White; for (int i = 0; i < 5; i++) RowDefinitions.Add(new RowDefinition { Height = i == 3 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        void Put(UIElement e, int row) { SetRow(e, row); Children.Add(e); } Put(Ui.T("BIBLIOTEKA E DETAJEVE", 11.5, true, Ui.Sub, new Thickness(12, 12, 12, 0)), 0);
        var box = new Grid(); box.Children.Add(_search); box.Children.Add(_hint); _hint.IsHitTestVisible = false; _hint.VerticalAlignment = VerticalAlignment.Center; Put(box, 1); Put(_chips, 2); var mid = new Grid(); _scroll = new ScrollViewer { Content = _tiles, Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }; mid.Children.Add(_scroll); mid.Children.Add(_none); _none.TextWrapping = TextWrapping.Wrap; Put(mid, 3);
        var own = new Button { BorderThickness = new Thickness(1), Content = "+ Ruaj një detaj timin nga fleta", Height = 30, Margin = new Thickness(12, 6, 12, 10), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Cursor = Cursors.Hand, ToolTip = "Zgjidh te fleta blloqet e vizatimit tënd (Ctrl+klik) dhe shtyp këtu: mbeten te biblioteka për çdo projekt." }; AutomationProperties.SetAutomationId(own, "detRuaj"); own.Click += (_, _) => SaveOwn(); Put(new Border { Child = own, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0) }, 4);
        AutomationProperties.SetAutomationId(_search, "detKerko"); _search.TextChanged += (_, _) => { _hint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Fill(); }; _search.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && _search.Text.Length > 0) { _search.Text = ""; e.Handled = true; } };
        Loaded += (_, _) => { OwnChanged -= OwnFrom; OwnChanged += OwnFrom; if (_away && _asked) Reload(); _away = false; }; Unloaded += (_, _) => { OwnChanged -= OwnFrom; _away = true; };
        IsVisibleChanged += (_, _) => { if (IsVisible && !_asked) { _asked = true; Reload(); } }; SizeChanged += (_, e) => { if (e.WidthChanged) Widths(); };
    }
    public void FocusSearch() { _search.Focus(); _search.SelectAll(); }

    /// <summary>Detajet e ruajtura lexohen prapë dhe lista mbushet nga e para.</summary>
    public void Reload(string? show = null)
    {
        _asked = true; try { _own = OwnDetail.Load(OwnDir); } catch (Exception ex) { VkLog.Write("DETAJET E MIA", ex); _own = new(); }
        // detajet e veta që erdhën me projektin nga një kompjuter tjetër
        lock (Session.Gate) foreach (var o in Session.SheetOpt.Own.Values) if (_own.All(x => x.Id != o.Id)) _own.Add(o); if (show is not null) { _cat = show; _search.Text = ""; } Chips(); Fill();
    }

    void Chips()
    {
        _chips.Children.Clear(); foreach (var c in new[] { "" }.Concat(DetailCatalog.Cats).Append(OwnDetail.Cat))
        {
            bool on = c == _cat; var b = new Button { BorderThickness = new Thickness(1), Content = c.Length == 0 ? "Të gjitha" : c == DetailCatalog.Water ? "Hidroizolim" : c == DetailCatalog.Pool ? "Pishinë, rampë" : c, Padding = new Thickness(8, 1, 8, 1), Margin = new Thickness(2), FontSize = 11, Cursor = Cursors.Hand, Background = on ? Ui.B(Ui.Red) : Brushes.White, Foreground = on ? Brushes.White : Ui.B(Ui.Ink), BorderBrush = Ui.B(on ? Ui.Red : Ui.Line) };
            AutomationProperties.SetAutomationId(b, "detLloji" + (c.Length == 0 ? "Gjitha" : c == OwnDetail.Cat ? "Miat" : DetailCatalog.Plain(c).Replace(" ", ""))); b.Click += (_, _) => { _cat = _cat == c ? "" : c; Chips(); Fill(); _scroll.ScrollToTop(); }; _chips.Children.Add(b);
        }
    }

    IEnumerable<DetailEntry> Found()
    {
        var w = DetailCatalog.Plain(_search.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries); var mine = _own.Where(o => w.All(DetailCatalog.Plain($"{o.Id} {o.Name}").Contains)).Select(o => o.Entry);
        return _cat == OwnDetail.Cat ? mine : _cat.Length > 0 ? DetailCatalog.Search(_search.Text, _cat) : DetailCatalog.Search(_search.Text).Concat(mine);
    }

    // ================================================================= figurat

    static readonly Dictionary<string, BitmapSource> pics = new(); const double PW = 128, PH = 88;
    void Fill()
    {
        int job = ++_job; _tiles.Children.Clear(); var late = new List<(DetailEntry E, Image Img)>(); foreach (var e in Found()) { var (tile, img) = Tile(e); _tiles.Children.Add(tile); if (pics.TryGetValue(Pic(e), out var b)) img.Source = b; else late.Add((e, img)); } Widths();
        _none.Text = _tiles.Children.Count > 0 ? "" : _cat == OwnDetail.Cat && _search.Text.Length == 0 ? "Ende asnjë detaj i ruajtur nga ti. Zgjidh te fleta blloqet e një vizatimi tëndin dhe shtyp butonin poshtë." : $"Asnjë detaj për \"{_search.Text}\"."; if (late.Count == 0) return;
        Task.Run(() =>
        {
            foreach (var (e, img) in late)
            {
                if (job != _job) return;
                try
                {
                    var d = e.Build(new DetailValues(e), null, e.Own, e.Own); var x = d.Extents; double k = Math.Min(PW / Math.Max(1, x.W), PH / Math.Max(1, x.H)) * 2; var g = SheetPainter.Build(d.Items, 0.9 / k); g.Freeze();
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { if (!pics.TryGetValue(Pic(e), out var b)) pics[Pic(e)] = b = Shot(g, x, k); img.Source = b; }));
                }
                catch (Exception ex) { VkLog.Write("detaji: figura " + e.Id, ex); }
            }
        });
        static string Pic(DetailEntry e) => e.Own ? e.Id + e.Name : e.Id;
    }
    static BitmapSource Shot(DrawingGroup g, Box x, double k)
    {
        var dv = new DrawingVisual(); using (var dc = dv.RenderOpen()) { dc.PushTransform(new MatrixTransform(k, 0, 0, k, PW - (x.MinX + x.MaxX) / 2 * k, PH + (x.MinY + x.MaxY) / 2 * k)); dc.DrawDrawing(g); dc.Pop(); }
        var b = new RenderTargetBitmap((int)(PW * 2), (int)(PH * 2), 96, 96, PixelFormats.Pbgra32); b.Render(dv); b.Freeze(); return b;
    }

    void Widths() { double w = Math.Max(100, (ActualWidth - 12 - SystemParameters.VerticalScrollBarWidth) / Math.Max(1, Math.Floor((ActualWidth - 12) / 140)) - 6); foreach (FrameworkElement t in _tiles.Children) t.Width = w; }

    (FrameworkElement, Image) Tile(DetailEntry e)
    {
        var img = new Image { Height = PH, Stretch = Stretch.Uniform, Margin = new Thickness(3, 5, 3, 3) }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality); var p = new StackPanel(); p.Children.Add(img);
        var name = new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(5, 0, 5, 6), Foreground = Ui.B(Ui.Ink), MaxHeight = 45, TextTrimming = TextTrimming.CharacterEllipsis }; name.Inlines.Add(new System.Windows.Documents.Run(e.Id + "  ") { Foreground = Ui.B(Ui.Red), FontWeight = FontWeights.SemiBold }); name.Inlines.Add(e.Name); p.Children.Add(name);
        var t = new Item { Child = p, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Margin = new Thickness(3), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Top, ToolTip = new TextBlock { Text = (e.About.Length > 0 ? e.About + "\n\n" : "") + "Tërhiqe mbi fletë, ose klik i dyfishtë.", MaxWidth = 340, TextWrapping = TextWrapping.Wrap } }; ToolTipService.SetInitialShowDelay(t, 900);
        AutomationProperties.SetAutomationId(t, "det_" + e.Id); AutomationProperties.SetName(t, $"{e.Id} {e.Name}"); t.MouseEnter += (_, _) => t.BorderBrush = Ui.B(Ui.Red); t.MouseLeave += (_, _) => t.BorderBrush = Ui.B(Ui.Line); Drags(t, e);
        if (e.Own) { t.ContextMenu = new ContextMenu(); var del = new MenuItem { Header = "Fshije nga biblioteka" }; del.Click += (_, _) => { OwnDetail.Delete(OwnDir, e.Id); Deleted(e); Reload(); OwnChanged?.Invoke(this); }; t.ContextMenu.Items.Add(del); } return (t, img);
    }

    /// <summary>E majta e shtypur dhe e lëvizur e merr detajin me vete derisa të lëshohet; Esc e lë. Pa lëvizje, klikimi i dytë e shton.</summary>
    void Drags(FrameworkElement x, DetailEntry e)
    {
        Point? down = null; bool on = false; Window? w = null;
        void End() { if (on) Dragging(null, default); on = false; down = null; if (w is not null) { w.PreviewKeyDown -= Keys; w = null; } if (x.IsMouseCaptured) x.ReleaseMouseCapture(); }
        void Keys(object s, KeyEventArgs k) { if (k.Key == Key.Escape) { End(); k.Handled = true; } }
        x.MouseLeftButtonDown += (_, m) => { m.Handled = true; if (m.ClickCount == 2) { End(); Add(e); return; } down = m.GetPosition(this); x.CaptureMouse(); w = Window.GetWindow(this); if (w is not null) w.PreviewKeyDown += Keys; };
        x.MouseMove += (_, m) => { if (down is not { } d) return; var q = m.GetPosition(this); if (!on && (q - d).Length < 5) return; on = true; Dragging(e, PointToScreen(q)); };
        x.MouseLeftButtonUp += (_, m) => { if (down is null) return; bool was = on; var q = PointToScreen(m.GetPosition(this)); End(); m.Handled = true; if (was) Dropped(e, q); };
        x.LostMouseCapture += (_, _) => { if (down is not null) End(); };
    }

    /// <summary>I dukshëm për lexuesit e ekranit dhe për provën automatike.</summary>
    sealed class Item : Border { protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this); }
}
