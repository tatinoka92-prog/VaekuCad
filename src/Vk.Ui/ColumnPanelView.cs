using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>Ngjyrat dhe pjesët e vogla të dritares së komponentëve (si mockup-i i Urimit).</summary>
static class Ui
{
    public static readonly Color Red = Color.FromRgb(178, 34, 34), DarkRed = Color.FromRgb(133, 0, 0), Green = Color.FromRgb(46, 140, 74),
                                 Orange = Color.FromRgb(222, 132, 26), Grey = Color.FromRgb(150, 150, 150), Ink = Color.FromRgb(34, 34, 34),
                                 Sub = Color.FromRgb(110, 110, 110), Line = Color.FromRgb(224, 224, 224), Paper = Color.FromRgb(247, 247, 245),
                                 RedSoft = Color.FromRgb(253, 240, 240), GreenSoft = Color.FromRgb(232, 245, 236), RedLine = Color.FromRgb(240, 200, 200);

    static readonly Dictionary<Color, SolidColorBrush> Cache = new();
    public static SolidColorBrush B(Color c)
    {
        lock (Cache)
        {
            if (!Cache.TryGetValue(c, out var b)) { b = new SolidColorBrush(c); b.Freeze(); Cache[c] = b; }
            return b;
        }
    }

    public static Color Of(Status? s, bool manual = false) => s switch
    {
        Status.Fail => Red, Status.NoRebar => Grey, Status.Ok => manual ? Orange : Green, _ => Line,
    };

    public static TextBlock T(string s, double size = 12, bool bold = false, Color? c = null, Thickness? m = null) => new()
    {
        Text = s, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = B(c ?? Ink),
        VerticalAlignment = VerticalAlignment.Center, Margin = m ?? new Thickness(0), TextTrimming = TextTrimming.CharacterEllipsis,
    };

    public static System.Windows.Shapes.Ellipse Dot(Color c, double d = 9) => new() { Width = d, Height = d, Fill = B(c), VerticalAlignment = VerticalAlignment.Center };

    static Style? _btn;

    /// <summary>
    /// Pamja e butonave të një dritareje: kalimi i mausit dhe shtypja vetëm e errësojnë pak ngjyrën e butonit. Stili i Windows-it e
    /// bënte blu të hapur, dhe teksti i bardhë i butonave të kuq nuk lexohej.
    /// </summary>
    public static void Theme(Window w) => w.Resources[typeof(Button)] = _btn ??= (Style)System.Windows.Markup.XamlReader.Parse("""
        <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
          <Setter Property="Template"><Setter.Value>
            <ControlTemplate TargetType="Button">
              <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="2" SnapsToDevicePixels="True">
                <Grid>
                  <Border x:Name="h" Background="Black" Opacity="0" IsHitTestVisible="False"/>
                  <ContentPresenter x:Name="c" Margin="{TemplateBinding Padding}" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}" SnapsToDevicePixels="{TemplateBinding SnapsToDevicePixels}"/>
                </Grid>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="h" Property="Opacity" Value="0.07"/></Trigger>
                <Trigger Property="IsPressed" Value="True"><Setter TargetName="h" Property="Opacity" Value="0.16"/></Trigger>
                <Trigger Property="IsEnabled" Value="False"><Setter TargetName="b" Property="Opacity" Value="0.45"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>
          </Setter.Value></Setter>
        </Style>
        """);

    /// <summary>Buton i sheshtë me kornizë të hollë (mockup: "Kthe automatikun", "Ruaj ndryshimet").</summary>
    public static Button Flat(string s, bool primary = false, bool outlineRed = false)
    {
        return new Button
        {
            Content = s, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(4, 0, 4, 0), Cursor = Cursors.Hand,
            Background = primary ? B(Red) : Brushes.White, Foreground = primary ? Brushes.White : B(outlineRed ? Red : Ink),
            BorderBrush = B(primary || outlineRed ? Red : Color.FromRgb(200, 200, 200)), BorderThickness = new Thickness(1),
            FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center,
        };
    }

    /// <summary>Karta e bardhë me titull majtas dhe shënim djathtas.</summary>
    public static (Border Card, StackPanel Body, TextBlock Right) Card(string title)
    {
        var body = new StackPanel();
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var right = T("", 11, false, Sub);
        DockPanel.SetDock(right, Dock.Right);
        head.Children.Add(right);
        head.Children.Add(T(title, 13, true));
        var outer = new StackPanel();
        outer.Children.Add(head);
        outer.Children.Add(body);
        var card = new Border
        {
            Background = Brushes.White, BorderBrush = B(Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(10, 0, 10, 10), Child = outer,
        };
        return (card, body, right);
    }

    public static ComboBox Combo(double w = 90)
    {
        var cb = new ComboBox { Width = w, Margin = new Thickness(4, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        return cb;
    }

    /// <summary>Rresht etiketë | kontroll | tekst djathtas.</summary>
    public static Grid Row(string label, UIElement ctl, UIElement? after = null, double labelW = 120)
    {
        var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelW) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var l = T(label, 12, false, Sub);
        Grid.SetColumn(l, 0); g.Children.Add(l);
        Grid.SetColumn(ctl, 1); g.Children.Add(ctl);
        if (after is not null) { Grid.SetColumn(after, 2); g.Children.Add(after); }
        return g;
    }

    /// <summary>Kutia me shigjeta − / + (numri i shufrave).</summary>
    public static (StackPanel Panel, TextBox Box) Spinner(Action<int> changed, int min = 2)
    {
        var tb = new TextBox { Width = 40, TextAlignment = TextAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Height = 24 };
        Button S(string s, int d) => new()
        {
            Content = s, Width = 24, Height = 24, Padding = new Thickness(0), Background = Brushes.White, BorderBrush = B(Color.FromRgb(200, 200, 200)),
            Cursor = Cursors.Hand,
        };
        var minus = S("−", -1); var plus = S("+", 1);
        int Val() => int.TryParse(tb.Text, out var v) ? v : min;
        minus.Click += (_, _) => { int v = Math.Max(min, Val() - 1); tb.Text = (string)(tb.Tag = v.ToString()); changed(v); };
        plus.Click += (_, _) => { int v = Val() + 1; tb.Text = (string)(tb.Tag = v.ToString()); changed(v); };
        tb.KeyDown += (_, e) => { if (e.Key == Key.Enter) { tb.Tag = tb.Text; changed(Math.Max(min, Val())); } };
        tb.LostKeyboardFocus += (_, _) => { if (tb.Tag is string old && old != tb.Text) { tb.Tag = tb.Text; changed(Math.Max(min, Val())); } };
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        p.Children.Add(minus); p.Children.Add(tb); p.Children.Add(plus);
        return (p, tb);
    }

    public static void SetText(TextBox tb, string s)
    {
        if (tb.IsKeyboardFocusWithin) return;
        tb.Text = s; tb.Tag = s;
    }

    /// <summary>Figura e vogël e seksionit: kontura, stafat dhe shufrat (mm → px).</summary>
    public static Canvas Section(IReadOnlyList<P2> outline, IEnumerable<IReadOnlyList<P2>> hoops, IEnumerable<(P2 At, double Dia)> bars,
                                 double w, double h, bool small = false)
    {
        var cv = new Canvas { Width = w, Height = h };
        var pts = outline.Concat(hoops.SelectMany(x => x)).ToList();
        if (pts.Count == 0) return cv;
        double x0 = pts.Min(p => p.X), x1 = pts.Max(p => p.X), y0 = pts.Min(p => p.Y), y1 = pts.Max(p => p.Y);
        double pad = small ? 3 : 6;
        double k = Math.Min((w - 2 * pad) / Math.Max(x1 - x0, 1), (h - 2 * pad) / Math.Max(y1 - y0, 1));
        double ox = (w - (x1 - x0) * k) / 2, oy = (h - (y1 - y0) * k) / 2;
        Point P(P2 p) => new(ox + (p.X - x0) * k, h - oy - (p.Y - y0) * k);
        System.Windows.Shapes.Polygon Poly(IReadOnlyList<P2> l, Brush? fill, Brush stroke, double th) => new()
        {
            Points = new PointCollection(l.Select(P)), Fill = fill, Stroke = stroke, StrokeThickness = th, StrokeLineJoin = PenLineJoin.Round,
        };
        if (outline.Count > 2) cv.Children.Add(Poly(outline, B(Color.FromRgb(225, 225, 225)), B(Color.FromRgb(120, 120, 120)), 1));
        double tie = bars.Select(b => b.Dia).DefaultIfEmpty(20).Max() / 2 + 4;
        foreach (var hp in hoops)
            if (hp.Count > 2) cv.Children.Add(Poly(hp, null, B(Red), small ? 1.1 : 1.4));
            else if (hp.Count == 2)      // stafa e hapur C: krahu me grepat
                cv.Children.Add(new System.Windows.Shapes.Polyline
                {
                    Points = new PointCollection(Vk.Core.Rules.Hoop.TiePath(hp[0], hp[1], tie, 80).Select(P)), Stroke = B(Red), StrokeThickness = small ? 1.1 : 1.4, StrokeLineJoin = PenLineJoin.Round,
                });
        foreach (var (at, d) in bars)
        {
            double r = Math.Max(small ? 1.5 : 2.2, d / 2 * k);
            var e = new System.Windows.Shapes.Ellipse { Width = 2 * r, Height = 2 * r, Fill = B(Red) };
            var c = P(at);
            Canvas.SetLeft(e, c.X - r); Canvas.SetTop(e, c.Y - r);
            cv.Children.Add(e);
        }
        return cv;
    }
}

/// <summary>
/// Paneli djathtas për kolonat (mockup-i i Urimit): katet, shufrat kryesore me seksionin, stafat me formën, krehri, mbivendosja
/// dhe ankerat, kontrolli live. Çdo ndryshim nis rillogaritjen në sfond (<see cref="Changed"/>); fushat nuk rindërtohen
/// ndërkohë që shkruan.
/// </summary>
sealed class ColumnPanelView : StackPanel
{
    /// <summary>Vlerat e reja të panelit (të gjitha, jo vetëm ajo që ndryshoi).</summary>
    public event Action<Dictionary<string, string>>? Changed;
    /// <summary>Kati tjetër i kolonës (skedat sipër): shenja e redaktorit "kolonë:id".</summary>
    public event Action<string>? OpenRef;
    public event Action? ResetClicked;
    public event Action? ApplyTypeClicked;

    readonly TextBlock _title = Ui.T("", 20, true, null, new Thickness(0, 0, 10, 0));
    readonly TextBlock _sub = Ui.T("", 12, false, Ui.Sub);
    readonly WrapPanel _floors = new() { Margin = new Thickness(10, 8, 10, 4) };
    readonly CheckBox _same = new() { Margin = new Thickness(12, 4, 10, 10), FontSize = 12 };
    // seksioni dhe analiza
    readonly Border _secCard;
    readonly TextBlock _secRight;
    readonly TextBox _secBox = new() { Width = 70, Height = 24, TextAlignment = TextAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
    readonly TextBlock _secSrc = Ui.T("", 11, false, Ui.Sub, new Thickness(6, 0, 0, 0));
    readonly Grid _secRow;
    readonly StackPanel _anLines = new();
    readonly Button _suggest = Ui.Flat("");
    readonly Button _secBack = Ui.Flat("Kthe seksionin e modelit");
    // shufrat kryesore
    readonly TextBlock _asText;
    readonly ComboBox _dia = Ui.Combo(70);
    readonly TextBlock _steel = Ui.T("B500C", 12, false, Ui.Sub);
    readonly (StackPanel Panel, TextBox Box) _nb, _nh, _n;
    readonly TextBlock _lb = Ui.T("Shufra sipas b", 12, false, Ui.Sub), _lh = Ui.T("Shufra sipas h", 12, false, Ui.Sub);
    readonly Grid _rowNb, _rowNh, _rowN;
    readonly TextBlock _total = Ui.T("", 12, false, Ui.Sub, new Thickness(0, 6, 0, 0));
    readonly Border _thumb = new() { Width = 120, Height = 150, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Margin = new Thickness(8, 0, 0, 0) };
    // stafat
    readonly TextBlock _heldText;
    readonly ComboBox _sDia = Ui.Combo(70);
    readonly TextBlock _hook = Ui.T("", 12, false, Ui.Sub);
    readonly WrapPanel _forms = new();
    readonly ComboBox _legB = Ui.Combo(60), _legH = Ui.Combo(60);
    readonly TextBlock _legText = Ui.T("", 11, false, Ui.Sub);
    readonly Grid _legRow;
    // krehri
    readonly TextBlock _combRight;
    readonly Grid _zones = new();
    // mbivendosja
    readonly ComboBox _lap = Ui.Combo(110), _foot = Ui.Combo(140), _top = Ui.Combo(140);
    readonly TextBlock _lapText = Ui.T("", 12, false, Ui.Sub), _footText = Ui.T("", 12, false, Ui.Sub), _topText = Ui.T("", 12, false, Ui.Sub);
    readonly Grid _lapRow;
    // kontrolli
    readonly TextBlock _ctlRight;
    readonly Border _banner = new() { CornerRadius = new CornerRadius(4), Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 6) };
    readonly TextBlock _bannerText = Ui.T("", 12, true);
    readonly StackPanel _checks = new();
    readonly TextBlock _notes = new() { Foreground = Ui.B(Ui.Orange), TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(12, 0, 12, 8) };
    readonly Button _reset = Ui.Flat("Kthe automatikun");
    readonly Button _type = Ui.Flat("Zbato te të gjitha", outlineRed: true);

    Dictionary<string, string> _vals = new();
    IReadOnlyDictionary<string, string> _auto = new Dictionary<string, string>();
    ColumnPanelData? _d;
    bool _filling;
    string _zoneSig = "", _formSig = "";

    public ColumnPanelView()
    {
        Background = Ui.B(Ui.Paper);
        var head = new StackPanel { Margin = new Thickness(12, 12, 12, 0) };
        var t1 = new WrapPanel();
        t1.Children.Add(_title); t1.Children.Add(_sub);
        head.Children.Add(t1);
        Children.Add(head);
        Children.Add(_floors);
        _same.Checked += (_, _) => Fire(EditSession.Scope, EditSession.ColSame);
        _same.Unchecked += (_, _) => Fire(EditSession.Scope, EditSession.ColOne);
        Children.Add(_same);

        // ---- Seksioni dhe analiza (forcat e MIDAS-it, projektimi në plugin)
        var (c0, b0, r0) = Ui.Card("Seksioni dhe analiza");
        _secCard = c0; _secRight = r0;
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(_secBox); sp.Children.Add(Ui.T(" cm", 11, false, Ui.Sub)); sp.Children.Add(_secSrc);
        void CommitSec()
        {
            string t = _secBox.Text.Trim().Replace(" ", "").Replace("×", "x").Replace('X', 'x').Replace(',', '.');
            if (t == (string?)_secBox.Tag) return;
            if (ManualSpec.ParseSection(t) is null) { _secBox.Text = (string?)_secBox.Tag ?? ""; return; }
            _secBox.Tag = t;
            Fire("seksioni", t);
        }
        _secBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) CommitSec(); };
        _secBox.LostKeyboardFocus += (_, _) => CommitSec();
        _secRow = Ui.Row("Seksioni b × h", sp);
        b0.Children.Add(_secRow);
        b0.Children.Add(_anLines);
        var sb2 = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        sb2.Children.Add(_suggest); sb2.Children.Add(_secBack);
        _suggest.Click += (_, _) => { if (_suggest.Tag is string s) Fire("seksioni", s); };
        _secBack.Click += (_, _) => { if (_d is not null) Fire("seksioni", $"{Num.Cm(_d.SrcB)}x{Num.Cm(_d.SrcH)}"); };
        b0.Children.Add(sb2);
        Children.Add(c0);

        // ---- Shufrat kryesore
        var (c1, b1, r1) = Ui.Card("Shufrat kryesore");
        _asText = r1;
        _nb = Ui.Spinner(_ => LongChanged());
        _nh = Ui.Spinner(_ => LongChanged());
        _n = Ui.Spinner(_ => LongChanged(), 3);
        var diaRow = new StackPanel { Orientation = Orientation.Horizontal };
        diaRow.Children.Add(_dia); diaRow.Children.Add(_steel);
        _dia.SelectionChanged += (_, _) => LongChanged();
        var left = new StackPanel();
        left.Children.Add(Ui.Row("Ø", diaRow, null, 120));
        _rowNb = Row2(_lb, _nb.Panel); _rowNh = Row2(_lh, _nh.Panel); _rowN = Row2(Ui.T("Numri i shufrave", 12, false, Ui.Sub), _n.Panel);
        left.Children.Add(_rowNb); left.Children.Add(_rowNh); left.Children.Add(_rowN);
        _total.TextWrapping = TextWrapping.Wrap;
        left.Children.Add(_total);
        var g1 = new Grid();
        g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(left, 0); Grid.SetColumn(_thumb, 1);
        g1.Children.Add(left); g1.Children.Add(_thumb);
        b1.Children.Add(g1);
        Children.Add(c1);

        // ---- Stafat
        var (c2, b2, r2) = Ui.Card("Stafat");
        _heldText = r2;
        var sd = new StackPanel { Orientation = Orientation.Horizontal };
        sd.Children.Add(_sDia); sd.Children.Add(_hook);
        foreach (var d in new[] { 8, 10, 12 }) _sDia.Items.Add($"Ø{d}");
        _sDia.SelectionChanged += (_, _) => { if (!_filling && _sDia.SelectedItem is string s) SetStirrup(dia: s); };
        b2.Children.Add(Ui.Row("Ø stafës", sd));
        b2.Children.Add(Ui.Row("Forma", _forms));
        var lg = new StackPanel { Orientation = Orientation.Horizontal };
        lg.Children.Add(Ui.T("b", 11, false, Ui.Sub)); lg.Children.Add(_legB);
        lg.Children.Add(Ui.T("h", 11, false, Ui.Sub)); lg.Children.Add(_legH);
        lg.Children.Add(_legText);
        _legRow = Ui.Row("Këmbët", lg);
        _legB.SelectionChanged += (_, _) => { if (!_filling && _legB.SelectedItem is string s) Fire("këmbë b", s); };
        _legH.SelectionChanged += (_, _) => { if (!_filling && _legH.SelectedItem is string s) Fire("këmbë h", s); };
        b2.Children.Add(_legRow);
        Children.Add(c2);

        // ---- Krehri
        var (c3, b3, r3) = Ui.Card("Shpërndarja e stafave (krehri)");
        _combRight = r3;
        b3.Children.Add(_zones);
        b3.Children.Add(new TextBlock
        {
            Text = "Gjatësitë dalin vetë nga lcr = max(hc; lcl/6; 45 cm) dhe mbivendosja; hapat mund t'i ndryshosh (Enter).",
            TextWrapping = TextWrapping.Wrap, FontSize = 11, Foreground = Ui.B(Ui.Sub), FontStyle = FontStyles.Italic, Margin = new Thickness(0, 6, 0, 0),
        });
        Children.Add(c3);

        // ---- Mbivendosja dhe ankerat
        var (c4, b4, r4) = Ui.Card("Mbivendosja dhe ankerat");
        r4.Text = "shufrat kat për kat";
        _lapRow = Ui.Row("Mbi soletë", _lap, _lapText, 90);
        b4.Children.Add(_lapRow);
        b4.Children.Add(Ui.Row("Te themeli", _foot, _footText, 90));
        b4.Children.Add(Ui.Row("Te maja", _top, _topText, 90));
        foreach (var x in new[] { 40, 45, 50, 56, 60, 65, 70 }) _lap.Items.Add(new ComboBoxItem { Content = $"l0 = {x}Ø", Tag = $"{x}Ø" });
        foreach (var kv in ColumnPanel.FootLabels) _foot.Items.Add(new ComboBoxItem { Content = kv.Value, Tag = kv.Key });
        foreach (var kv in ColumnPanel.TopLabels) _top.Items.Add(new ComboBoxItem { Content = kv.Value, Tag = kv.Key });
        _lap.SelectionChanged += (_, _) => { if (!_filling && _lap.SelectedItem is ComboBoxItem { Tag: string v }) Fire("mbivendosja", v); };
        _foot.SelectionChanged += (_, _) => { if (!_filling && _foot.SelectedItem is ComboBoxItem { Tag: string v }) Fire("te themeli", v); };
        _top.SelectionChanged += (_, _) => { if (!_filling && _top.SelectedItem is ComboBoxItem { Tag: string v }) Fire("te maja", v); };
        Children.Add(c4);

        // ---- Kontrolli
        var (c5, b5, r5) = Ui.Card("Kontrolli (live)");
        _ctlRight = r5;
        _banner.Child = _bannerText;
        b5.Children.Add(_banner);
        b5.Children.Add(_checks);
        Children.Add(c5);
        Children.Add(_notes);

        var btns = new WrapPanel { Margin = new Thickness(6, 0, 10, 14), HorizontalAlignment = HorizontalAlignment.Left };
        btns.Children.Add(_reset); btns.Children.Add(_type);
        _reset.Click += (_, _) => ResetClicked?.Invoke();
        _type.Click += (_, _) => ApplyTypeClicked?.Invoke();
        Children.Add(btns);
    }

    static Grid Row2(TextBlock label, UIElement ctl)
    {
        var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(label, 0); Grid.SetColumn(ctl, 1);
        g.Children.Add(label); g.Children.Add(ctl);
        return g;
    }

    /// <summary>Vlerat që po shfaqen (për "Ruaj").</summary>
    public Dictionary<string, string> Values => new(_vals);

    /// <summary>Shfaq panelin për pamjen e llogaritur (<paramref name="fresh"/> = kolonë/kat tjetër: gjithçka rindërtohet).</summary>
    public void Show(EditView v, IReadOnlyDictionary<string, string> values, IReadOnlyDictionary<string, string> auto, string typeLabel, bool fresh)
    {
        var d = v.Column;
        if (d is null) return;
        _filling = true;
        try
        {
            _d = d;
            _vals = new Dictionary<string, string>(values);
            _auto = auto;
            _title.Text = $"{d.Mark} – {d.Axis}";
            _sub.Text = $"{d.Section} · " + (d.Copies > 1 ? $"tip për {d.Copies} kolona ({string.Join(", ", d.Axes)})" : "kolonë e vetme");

            // katet
            _floors.Children.Clear();
            foreach (var st in d.Storeys)
            {
                var b = new Button
                {
                    Content = st.Name, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 2, 2), Cursor = Cursors.Hand,
                    Background = st.Selected ? Ui.B(Ui.Red) : Brushes.White, Foreground = st.Selected ? Brushes.White : Ui.B(Ui.Ink),
                    BorderBrush = Ui.B(st.Selected ? Ui.Red : Ui.Line), FontWeight = st.Selected ? FontWeights.SemiBold : FontWeights.Normal,
                    ToolTip = st.Section, FontSize = 11,
                };
                string id = st.ElementId;
                if (!st.Selected) b.Click += (_, _) => OpenRef?.Invoke($"{ColumnDetailer.Kind}:{id}");
                _floors.Children.Add(b);
            }
            _same.Content = $"Ndryshimi vlen për katet me të njëjtin seksion ({d.SameRange})";
            _same.Visibility = d.SameLevels.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            _same.IsChecked = values.GetValueOrDefault(EditSession.Scope) == EditSession.ColSame;

            // seksioni dhe analiza
            Analysis(d, v);

            // shufrat kryesore
            _asText.Text = $"As = {d.As:0} mm² · ρ = {100 * d.Rho:0.00}%";
            if (fresh || _dia.Items.Count != d.Dias.Count)
            {
                _dia.Items.Clear();
                foreach (var x in d.Dias) _dia.Items.Add($"Ø{x}");
            }
            _dia.SelectedItem = $"Ø{d.Dia}";
            _steel.Text = d.Steel;
            _lb.Text = $"Shufra sipas b ({Num.Cm(d.B)})"; _lh.Text = $"Shufra sipas h ({Num.Cm(d.H)})";
            _rowNb.Visibility = _rowNh.Visibility = d.IsRect ? Visibility.Visible : Visibility.Collapsed;
            _rowN.Visibility = d.IsRect ? Visibility.Collapsed : Visibility.Visible;
            Ui.SetText(_nb.Box, d.Nb.ToString()); Ui.SetText(_nh.Box, d.Nh.ToString()); Ui.SetText(_n.Box, d.Count.ToString());
            bool asOk = d.AsReq <= 0 || d.As >= d.AsReq - 1e-6;
            _total.Text = $"Gjithsej {d.Count}Ø{d.Dia}" + (d.AsReq > 0 ? $" · nevojitet ≥ {d.AsReq:0} mm² ({(d.Analysis is null ? "MIDAS" : "analiza")})" : " · pa kërkesë nga MIDAS (minimumi EC8)");
            _total.Foreground = Ui.B(asOk ? Ui.Sub : Ui.Red);
            _thumb.Child = Ui.Section(d.Outline, d.Hoops, d.Bars, 118, 148);

            // stafat
            _sDia.SelectedItem = $"Ø{d.StirrupDia}";
            _hook.Text = d.HookText;
            _heldText.Text = d.AllHeld ? "të gjitha shufrat të mbajtura ✓" : "× disa shufra pa stafë në qoshe";
            _heldText.Foreground = Ui.B(d.AllHeld ? Ui.Green : Ui.Red);
            string fs = string.Join("|", d.Ties.Select(t => $"{t.Key}:{t.Selected}:{t.Hoops.Count}")) + d.Nb + "x" + d.Nh;
            if (fresh || fs != _formSig) { Forms(d); _formSig = fs; }
            _legRow.Visibility = d.IsRect && d.LegsB > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (d.IsRect)
            {
                Fill(_legB, 2, Math.Max(2, d.Nb), d.LegsB);
                Fill(_legH, 2, Math.Max(2, d.Nh), d.LegsH);
                bool manualLegs = values.ContainsKey("këmbë b") || values.ContainsKey("këmbë h");
                _legText.Text = manualLegs ? "  zgjedhur nga ti" : "  sipas formës";
            }

            // krehri
            _combRight.Text = $"{d.Storey} · h = {Num.F(d.StoreyH / 1000, "0.00")} m";
            string zs = string.Join("|", d.Zones.Select(z => $"{z.Name}:{z.Z0:0}:{z.Z1:0}:{z.S:0.#}"));
            if ((fresh || zs != _zoneSig) && !_zones.IsKeyboardFocusWithin) { Zones(d); _zoneSig = zs; }

            // mbivendosja
            _lapRow.Visibility = d.HasLap ? Visibility.Visible : Visibility.Collapsed;
            string lapTag = $"{d.LapDia}Ø";
            if (d.HasLap && !_lap.Items.OfType<ComboBoxItem>().Any(i => (string)i.Tag == lapTag))
                _lap.Items.Add(new ComboBoxItem { Content = $"l0 = {lapTag}", Tag = lapTag });
            Pick(_lap, lapTag);
            _lapText.Text = " " + d.LapText;
            Pick(_foot, d.Foot); _footText.Text = " " + d.FootText;
            Pick(_top, d.Top); _topText.Text = " " + d.TopText;

            // kontrolli
            int n = d.Checks.Count, ok = d.Checks.Count(c => c.Ok);
            _ctlRight.Text = $"EC2 / EC8 {(Session.Rules.Class == Ductility.DCH ? "DCH" : "DCM")}";
            bool pass = n > 0 && ok == n;
            _banner.Background = Ui.B(n == 0 ? Color.FromRgb(238, 238, 238) : pass ? Ui.GreenSoft : Ui.RedSoft);
            _bannerText.Foreground = Ui.B(n == 0 ? Ui.Sub : pass ? Ui.Green : Ui.Red);
            _bannerText.Text = n == 0 ? "— pa kontroll (pa armim)"
                : pass ? $"✓ KALON  {n} kontrolle" + (d.Reserve.Length > 0 ? $" · rezerva më e vogël {d.Reserve}" : "")
                : $"× NUK KALON  {n - ok} nga {n} kontrolle";
            _checks.Children.Clear();
            foreach (var c in d.Checks.OrderBy(c => c.Ok))
            {
                var g = new Grid { Margin = new Thickness(0, 1, 0, 1), ToolTip = (c.Ref + (c.Fix.Length > 0 ? "\n→ " + c.Fix : "")).Trim() };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var ic = Ui.T(c.Ok ? "✓" : "×", 12, true, c.Ok ? Ui.Green : Ui.Red);
                var nm = Ui.T(c.Name, 12, !c.Ok, c.Ok ? Ui.Ink : Ui.Red);
                var vl = Ui.T(c.Value, 11, false, Ui.Sub, new Thickness(8, 0, 0, 0));
                Grid.SetColumn(ic, 0); Grid.SetColumn(nm, 1); Grid.SetColumn(vl, 2);
                g.Children.Add(ic); g.Children.Add(nm); g.Children.Add(vl);
                _checks.Children.Add(g);
            }
            _notes.Text = string.Join("\n", v.Notes.Select(x => "! " + x));
            _notes.Visibility = v.Notes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _type.Content = typeLabel;
            _type.Visibility = d.Copies > 1 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally { _filling = false; }
    }

    static void Fill(ComboBox cb, int from, int to, int sel)
    {
        var want = Enumerable.Range(from, to - from + 1).Select(x => x.ToString()).ToList();
        if (!cb.Items.OfType<string>().SequenceEqual(want))
        {
            cb.Items.Clear();
            foreach (var w in want) cb.Items.Add(w);
        }
        cb.SelectedItem = sel.ToString();
    }

    /// <summary>Karta e seksionit: përmasat (të ndryshueshme), As,nev nga analiza, shfrytëzimi, hollësia dhe propozimi kur nuk mjafton.</summary>
    void Analysis(ColumnPanelData d, EditView v)
    {
        _secRow.Visibility = d.CanResize ? Visibility.Visible : Visibility.Collapsed;
        Ui.SetText(_secBox, $"{Num.Cm(d.B)}x{Num.Cm(d.H)}");
        bool changed = d.SrcB > 0 && (Math.Abs(d.SrcB - d.B) > 1 || Math.Abs(d.SrcH - d.H) > 1);
        _secSrc.Text = changed ? $"modeli: {Num.Cm(d.SrcB)}×{Num.Cm(d.SrcH)} (ndryshuar në plugin)" : "si në Revit/MIDAS";
        _secSrc.Foreground = Ui.B(changed ? Ui.Orange : Ui.Sub);
        _secBack.Visibility = changed ? Visibility.Visible : Visibility.Collapsed;
        _anLines.Children.Clear();
        var a = d.Analysis;
        void Line(string name, string value, Color? c = null, bool bold = false)
        {
            var g = new Grid { Margin = new Thickness(0, 1, 0, 1) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var l = Ui.T(name, 12, false, Ui.Sub);
            var t = Ui.T(value, 12, bold, c ?? Ui.Ink);
            t.TextWrapping = TextWrapping.Wrap;
            Grid.SetColumn(t, 1);
            g.Children.Add(l); g.Children.Add(t);
            _anLines.Children.Add(g);
        }
        if (a is null)
        {
            _secRight.Text = "pa forca nga MIDAS";
            Line("As,nev", d.AsReq > 0 ? $"{d.AsReq:0} mm² (nga MIDAS)" : "minimumi EC8 (pa kërkesë)");
            Line("", $"Merr forcat nga MIDAS-i i hapur ({(Host.Name == "AutoCAD" ? "VKMIDAS" : "Ballina")}) – kolona projektohet vetë.", Ui.Sub);
            _suggest.Visibility = Visibility.Collapsed;
            return;
        }
        _secRight.Text = $"{a.Combos} kombinime · {a.Points} pika";
        Line("As,nev", $"{a.AsStrength:0} mm² nga forcat · min {a.AsMin:0} · max {a.AsMax:0}", a.Fits ? Ui.Ink : Ui.Red, true);
        if (d.Util >= 0)
        {
            bool ok = d.Util <= 1.0 + 1e-6;
            string at = d.UtilAt is { } p ? $" · {p.Combo} {p.End}: N = {p.N:0} kN, M = {Math.Abs(p.Mb):0}/{Math.Abs(p.Mh):0} kNm" : "";
            Line("MEd / MRd", $"{100 * d.Util:0}%{at}", ok ? Ui.Green : Ui.Red, true);
        }
        Line("NEd · νd", $"{a.NEd:0} kN (min {a.NEdMin:0}) · νd = {a.Nu:0.00} ≤ {a.NuMax:0.00}", a.Nu <= a.NuMax + 1e-6 ? Ui.Ink : Ui.Red);
        string sl(double l, double lim) => $"{l:0}/{lim:0}" + (l > lim ? " e hollë" : "");
        Line("λ (b · h)", $"{sl(a.LambdaB, a.LimB)} · {sl(a.LambdaH, a.LimH)} · l0 = {Num.F(a.L0 / 1000, "0.00")} m",
            a.SlenderB || a.SlenderH ? Ui.Orange : Ui.Ink);
        if (a.VEdB > 0 || a.VEdH > 0) Line("VEd (b · h)", $"{a.VEdB:0} · {a.VEdH:0} kN");
        if (!a.Fits) Line("", "× " + a.Why, Ui.Red, true);
        _suggest.Visibility = !a.Fits && d.CanResize && a.SuggestB > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (a.SuggestB > 0)
        {
            string s = $"{Num.Cm(a.SuggestB)}x{Num.Cm(a.SuggestH)}";
            _suggest.Content = $"Zmadho në {Num.Cm(a.SuggestB)}×{Num.Cm(a.SuggestH)}";
            _suggest.Tag = s;
        }
    }

    static void Pick(ComboBox cb, string tag)
    {
        foreach (var o in cb.Items)
            if (o is ComboBoxItem { Tag: string t } it && t == tag) { cb.SelectedItem = it; return; }
        cb.SelectedIndex = -1;
    }

    void Forms(ColumnPanelData d)
    {
        _forms.Children.Clear();
        foreach (var t in d.Ties)
        {
            var b = new Button
            {
                Width = 44, Height = 44, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(2), Cursor = Cursors.Hand,
                Background = t.Selected ? Ui.B(Ui.RedSoft) : Brushes.White, BorderBrush = Ui.B(t.Selected ? Ui.Red : Ui.Line),
                BorderThickness = new Thickness(t.Selected ? 2 : 1),
                ToolTip = t.Label + (t.Auto ? " (pluginu)" : ""),
                Content = Ui.Section(d.Outline, t.Hoops, d.Bars, 36, 36, small: true),
            };
            string key = t.Key;
            b.Click += (_, _) => Fire("forma", key);
            _forms.Children.Add(b);
        }
        if (d.Ties.Count == 0) _forms.Children.Add(Ui.T("sipas formës së seksionit", 12, false, Ui.Sub));
    }

    void Zones(ColumnPanelData d)
    {
        _zones.Children.Clear();
        _zones.RowDefinitions.Clear();
        _zones.ColumnDefinitions.Clear();
        foreach (var w in new[] { 1.6, 1.3, 0.8, 0.8 }) _zones.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
        void Cell(UIElement e, int r, int c) { Grid.SetRow(e, r); Grid.SetColumn(e, c); _zones.Children.Add(e); }
        _zones.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        string[] hd = { "Zona", "Nga – deri", "Gjatësia", "Hapi" };
        for (int i = 0; i < 4; i++) Cell(Ui.T(hd[i], 11, true, Ui.Sub, new Thickness(0, 0, 0, 4)), 0, i);
        int row = 1;
        foreach (var z in d.Zones)
        {
            _zones.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Cell(Ui.T(z.Name, 12, false, null, new Thickness(0, 2, 4, 2)), row, 0);
            Cell(Ui.T($"{z.From} → {z.To}", 11, false, Ui.Sub), row, 1);
            Cell(Ui.T($"{Num.Cm(z.Length)} cm", 11, false, Ui.Sub), row, 2);
            var tb = new TextBox { Width = 52, Height = 22, HorizontalAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };
            string cur = Num.F(z.S / 10, "0.#");
            tb.Text = cur; tb.Tag = cur;
            string field = z.Field;
            void Commit()
            {
                string t = tb.Text.Trim().Replace(',', '.');
                if (t == (string)tb.Tag || !double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var cm) || cm <= 0) return;
                tb.Tag = t;
                SetZone(field, Num.F(cm, "0.#"));
            }
            tb.KeyDown += (_, e) => { if (e.Key == Key.Enter) Commit(); };
            tb.LostKeyboardFocus += (_, _) => Commit();
            var cell = new StackPanel { Orientation = Orientation.Horizontal };
            cell.Children.Add(tb);
            cell.Children.Add(Ui.T(" cm", 11, false, Ui.Sub));
            Cell(cell, row, 3);
            row++;
        }
    }

    // ------------------------------------------------------------ ndryshimet

    void Fire(string key, string value)
    {
        if (_filling) return;
        _vals[key] = value;
        Changed?.Invoke(new Dictionary<string, string>(_vals));
    }

    void LongChanged()
    {
        if (_filling || _d is null) return;
        int Int(TextBox b, int def) => int.TryParse(b.Text, out var v) && v > 0 ? v : def;
        string dia = _dia.SelectedItem as string ?? $"Ø{_d.Dia}";
        string v = _d.IsRect ? $"{Int(_nb.Box, _d.Nb)}x{Int(_nh.Box, _d.Nh)}{dia}" : $"{Int(_n.Box, _d.Count)}{dia}";
        Fire("gjatësor", v);
    }

    /// <summary>"Ø8/10/15": Ø / hapi kritik / hapi i mesit (cm).</summary>
    (string Dia, string Crit, string Mid) Stirrup()
    {
        string s = _vals.TryGetValue("stafat", out var v) ? v : _auto.GetValueOrDefault("stafat", "");
        var p = s.Replace("Ø", "").Split('/');
        return (p.Length > 0 ? p[0] : "8", p.Length > 1 ? p[1] : "10", p.Length > 2 ? p[2] : p.Length > 1 ? p[1] : "15");
    }

    void SetStirrup(string? dia = null, string? crit = null, string? mid = null)
    {
        var (d0, c0, m0) = Stirrup();
        Fire("stafat", $"Ø{(dia ?? d0).Replace("Ø", "")}/{crit ?? c0}/{mid ?? m0}");
    }

    void SetZone(string field, string cm)
    {
        switch (field)
        {
            case "stafat:kritike": SetStirrup(crit: cm); break;
            case "stafat:mesi": SetStirrup(mid: cm); break;
            default: Fire(field, cm); break;
        }
    }
}
