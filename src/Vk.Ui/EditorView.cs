using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Drawing;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Redaktori i armimit të një elementi: fushat (Ø, numri, hapi i stafave…), prerja me armimin aktual dhe kontrollet.
/// Në AutoCAD është brenda paletës "VAEKU – Armimi live"; te dritarja e komponentëve është paneli i mureve.
/// </summary>
public sealed class EditorView : UserControl
{
    /// <summary>"Zbato" / "Kthe automatikun" kur pamja nuk ka veprimet e veta (paleta live e AutoCAD-it).</summary>
    public static Action<EditSession>? DefaultCommit, DefaultReset;

    EditSession? _s;
    readonly TextBlock _title = new() { FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(8, 6, 8, 0), TextWrapping = TextWrapping.Wrap };
    readonly TextBlock _sub = new() { FontSize = 12, Foreground = Brushes.DimGray, Margin = new Thickness(8, 0, 8, 4) };
    readonly Border _verdict = new() { CornerRadius = new CornerRadius(3), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(8, 2, 8, 6), HorizontalAlignment = HorizontalAlignment.Left };
    readonly TextBlock _verdictText = new() { FontWeight = FontWeights.Bold, Foreground = Brushes.White };
    readonly StackPanel _fields = new() { Margin = new Thickness(8, 0, 8, 0) };
    readonly PreviewCanvas _preview = new() { Height = 300, Margin = new Thickness(8, 6, 8, 6) };
    readonly StackPanel _checks = new() { Margin = new Thickness(8, 0, 8, 6) };
    readonly TextBlock _drawnHead = Header("HEKURAT E VIZATUAR ME DORË (VKHEKURVIZ)");
    readonly TextBlock _drawn = new() { Margin = new Thickness(8, 0, 8, 6), TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily("Consolas") };
    readonly TextBlock _notes = new() { Margin = new Thickness(8, 0, 8, 6), Foreground = Brushes.DarkOrange, TextWrapping = TextWrapping.Wrap };
    readonly Button _apply = new() { Content = "Zbato dhe rivizato", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0), FontWeight = FontWeights.Bold };
    readonly Button _reset = new() { Content = "Rikthe automatikun", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };
    readonly TextBlock _state = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.DimGray };
    readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(350) };
    readonly Dictionary<string, Func<string>> _readers = new();
    bool _binding;

    /// <summary>
    /// Dritarja e komponentëve: "Ruaj" në vend të "Zbato dhe rivizato" (asgjë nuk vizatohet në CAD pa DESIGN).
    /// Null = paleta live (DefaultCommit / DefaultReset).
    /// </summary>
    public Action<EditSession>? CommitAction { get; set; }
    public Action<EditSession>? ResetAction { get; set; }
    /// <summary>Pas çdo rillogaritjeje të panelit (dritarja rindërton fletën live).</summary>
    public event Action<EditSession>? Recomputed;
    public string ApplyText { set => _apply.Content = value; }
    public string StateText { set => _state.Text = value; }
    /// <summary>
    /// Dritarja e komponentëve: rillogaritja bëhet në sfond (null = menjëherë me sesionin). Kthen pamjen e re ose null kur
    /// një ndryshim më i ri e ka zëvendësuar.
    /// </summary>
    public Func<Dictionary<string, string>, Task<EditView?>>? UpdateAsync { get; set; }
    /// <summary>Butonat poshtë panelit (dritarja i ka te shiriti i saj).</summary>
    public bool ButtonsVisible { set => _buttons.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
    readonly StackPanel _buttons = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 4, 8, 8) };
    readonly Dictionary<string, TextBlock> _tags = new();
    string _sig = "";

    /// <summary>Vlerat e tanishme të fushave (për "Ruaj").</summary>
    public Dictionary<string, string> Read() => _readers.ToDictionary(x => x.Key, x => x.Value());

    /// <summary>Cilat fusha duken; ato që nuk duken mbeten siç i ka programi. null = të gjitha.</summary>
    public Func<EditField, bool>? Only { get; set; }
    /// <summary>Ka të paktën një fushë që duket; <see cref="Built"/> njofton kur fushat rindërtohen.</summary>
    public bool Any => _readers.Count > 0;
    public event Action? Built;

    /// <summary>Lidh sesionin me pamjen e tij të llogaritur në sfond (pa e lexuar sesionin këtu).</summary>
    public void Attach(EditSession? s, EditView? v)
    {
        _s = s;
        if (s is null || v is null) { Bind(null); return; }
        ShowView(v, keepEditors: false);
    }

    /// <summary>Tregon një pamje të llogaritur në sfond (fushat rindërtohen vetëm kur ndryshon struktura e tyre).</summary>
    public void ShowView(EditView v, bool keepEditors)
    {
        Render(v, keepEditors);
        _state.Text = v.HasManual ? "ndryshime me dorë (pa u ruajtur)" : "";
    }

    public EditorView()
    {
        _verdict.Child = _verdictText;
        _debounce.Tick += (_, _) => { _debounce.Stop(); Recompute(); };
        _apply.Click += (_, _) => Guard("ZBATO", () =>
        {
            if (_s is null) return;
            Recompute();
            (CommitAction ?? DefaultCommit)?.Invoke(_s);
            _state.Text = CommitAction is null ? "u zbatua ✓" : "u ruajt ✓ (në CAD me DESIGN)";
        });
        _reset.Click += (_, _) => Guard("RIKTHE", () =>
        {
            if (_s is null) return;
            _s.Reset(); Render(_s.View);
            Recomputed?.Invoke(_s);
            (ResetAction ?? DefaultReset)?.Invoke(_s);
            _state.Text = "u kthye te pluginu";
        });

        var buttons = _buttons;
        buttons.Children.Add(_apply);
        buttons.Children.Add(_reset);
        buttons.Children.Add(_state);

        var body = new StackPanel();
        body.Children.Add(_title);
        body.Children.Add(_sub);
        body.Children.Add(_verdict);
        body.Children.Add(_head = Header("ARMIMI"));
        body.Children.Add(_fields);
        body.Children.Add(Header("PRERJA (live)"));
        body.Children.Add(new Border { BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(1), Margin = new Thickness(8, 0, 8, 0), Child = _preview, Background = Brushes.White });
        body.Children.Add(Header("KONTROLLET (EC2 / EC8 / MIDAS)"));
        body.Children.Add(_checks);
        body.Children.Add(_drawnHead);
        body.Children.Add(_drawn);
        body.Children.Add(_notes);

        foreach (UIElement e in body.Children) if (!ReferenceEquals(e, _fields) && !ReferenceEquals(e, _notes)) _rest.Add((e, e.Visibility));
        var root = _root = new DockPanel { Background = new SolidColorBrush(Color.FromRgb(250, 250, 248)) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(_scroll = new ScrollViewer { Content = _body = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
    }

    readonly List<(UIElement E, Visibility Was)> _rest = new(); readonly TextBlock _head; readonly DockPanel _root; readonly ScrollViewer _scroll; readonly StackPanel _body; bool _compact;
    /// <summary>Vetëm fushat: titullin, prerjen dhe kontrollet i tregon skeda "Armimi" rreth tyre.</summary>
    public bool Compact
    {
        get => _compact;
        set
        {
            if (_compact == value) return; _compact = value; _scroll.Content = null; _root.Children.Remove(_scroll); _root.Children.Remove(_body);   // rrota e mausit lëviz panelin rreth fushave
            if (value) _root.Children.Add(_body); else { _scroll.Content = _body; _root.Children.Add(_scroll); }
            _root.Background = value ? Brushes.Transparent : new SolidColorBrush(Color.FromRgb(250, 250, 248)); _fields.Margin = new Thickness(value ? 0 : 8, 0, value ? 0 : 8, 0); foreach (var (e, was) in _rest) e.Visibility = value ? Visibility.Collapsed : was; if (!value) _drawnHead.Visibility = _drawn.Visibility = _drawn.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    static TextBlock Header(string s) => new()
    {
        Text = s, FontWeight = FontWeights.Bold, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(133, 0, 0)),
        Margin = new Thickness(8, 10, 8, 4),
    };

    static void Guard(string what, Action a)
    {
        try { a(); }
        catch (System.Exception ex) { VkLog.Write("REDAKTORI-" + what, ex); MessageBox.Show(ex.GetBaseException().Message, "VAEKU – Armimi live"); }
    }

    public void Bind(EditSession? s)
    {
        _s = s;
        if (s is null)
        {
            _title.Text = "—"; _sub.Text = "Ky element nuk ka panel armimi."; _fields.Children.Clear(); _checks.Children.Clear();
            _preview.Set(new Vk.Core.Drawing.Drawing(), 20); _notes.Text = ""; _drawn.Text = ""; _state.Text = "";
            return;
        }
        _state.Text = "";
        Render(s.View);
    }

    /// <summary>Vlerat e llogaritura së fundi: fusha e një liste të shkrueshme njofton "ndryshim" edhe kur vetëm vizatohet.</summary>
    Dictionary<string, string> _seen = new();

    bool Same()
    {
        var now = Read();
        return now.Count == _seen.Count && now.All(kv => _seen.TryGetValue(kv.Key, out var v) && v == kv.Value);
    }

    void Changed()
    {
        if (_binding) return;
        if (Same()) { _debounce.Stop(); return; }
        _state.Text = "duke llogaritur…";
        _debounce.Stop();
        _debounce.Start();
    }

    async void Recompute()
    {
        if (_s is null) return;
        _seen = Read();
        if (UpdateAsync is { } up)
        {
            try
            {
                var res = await up(_readers.ToDictionary(x => x.Key, x => x.Value()));
                if (res is not null) ShowView(res, keepEditors: true);
            }
            catch (System.Exception ex) { VkLog.Write("REDAKTORI-LLOGARIT", ex); _state.Text = "gabim: " + ex.GetBaseException().Message; }
            return;
        }
        Guard("LLOGARIT", () =>
        {
            var v = _readers.ToDictionary(x => x.Key, x => x.Value());
            Render(_s.Update(v));
            _state.Text = _s.View.HasManual ? "ndryshime me dorë (pa u zbatuar)" : "";
            Recomputed?.Invoke(_s);
        });
    }

    void Render(EditView v, bool keepEditors = false)
    {
        _binding = true;
        try
        {
            _title.Text = v.Title;
            _sub.Text = string.Join("  ·  ", new[] { v.Where, v.Section }.Where(x => x.Length > 0));
            _verdictText.Text = v.Verdict + (v.Checks.Count > 0 ? $"   {v.Checks.Count(c => c.Ok)}/{v.Checks.Count}" + (v.NoForces ? "  ·  " + EditView.NoForcesText : "") : "");
            _verdict.Background = new SolidColorBrush(v.Checks.Count == 0 ? Colors.Gray : v.Pass ? v.NoForces ? Ui.Orange : Color.FromRgb(30, 140, 60) : Color.FromRgb(190, 30, 30));
            string sig = string.Join("|", v.Fields.Select(f => $"{f.Key}:{f.Kind}:{string.Join(",", f.Options)}:{Only?.Invoke(f)}"));
            if (keepEditors && sig == _sig && _readers.Count > 0)
            {
                // vetëm etiketat auto / me dorë: fushat mbeten ashtu siç po i shkruan përdoruesi
                foreach (var f in v.Fields)
                    if (_tags.TryGetValue(f.Key, out var tg)) { tg.Text = f.Manual ? "me dorë" : f.Kind == FieldKind.Choice ? "" : "auto"; tg.Foreground = f.Manual ? new SolidColorBrush(Color.FromRgb(30, 90, 170)) : Brushes.Gray; }
            }
            else { Fields(v); _sig = sig; _seen = Read(); }
            _preview.Set(v.Preview, v.PreviewScale);
            Checks(v);
            _notes.Text = string.Join("\n", v.Notes.Select(n => "! " + n));
            _drawn.Text = string.Join("\n", v.Drawn);
            _drawnHead.Visibility = _drawn.Visibility = v.Drawn.Count > 0 && !_compact ? Visibility.Visible : Visibility.Collapsed;
        }
        finally { _binding = false; }
    }

    // ------------------------------------------------------------ fushat

    void Fields(EditView v)
    {
        _fields.Children.Clear();
        _readers.Clear();
        _tags.Clear();
        foreach (var g in v.Fields.Where(f => Only?.Invoke(f) != false).GroupBy(f => f.Group))
        {
            _fields.Children.Add(new TextBlock { Text = g.Key, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 2) });
            foreach (var f in g) _fields.Children.Add(Row(f));
        }
        Built?.Invoke();
    }

    UIElement Row(EditField f)
    {
        var grid = new Grid { Margin = new Thickness(0, 1, 0, 1) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
        var lbl = new TextBlock { Text = f.Label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, ToolTip = f.Hint.Length > 0 ? f.Hint : null };
        if (f.Manual) lbl.FontWeight = FontWeights.Bold;
        Grid.SetColumn(lbl, 0);
        grid.Children.Add(lbl);
        var editor = Editor(f);
        Grid.SetColumn(editor, 1);
        grid.Children.Add(editor);
        var tag = new TextBlock
        {
            Text = f.Manual ? "me dorë" : f.Kind == FieldKind.Choice ? "" : "auto",
            Foreground = f.Manual ? new SolidColorBrush(Color.FromRgb(30, 90, 170)) : Brushes.Gray,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), FontSize = 11,
            ToolTip = f.Auto.Length > 0 ? "pluginu: " + f.Auto : null,
        };
        Grid.SetColumn(tag, 2);
        grid.Children.Add(tag);
        _tags[f.Key] = tag;
        return grid;
    }

    FrameworkElement Editor(EditField f)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        switch (f.Kind)
        {
            case FieldKind.Choice:
            {
                var cb = Combo(f.Options, f.Value, 180, false);
                cb.SelectionChanged += (_, _) => Changed();
                _readers[f.Key] = () => cb.SelectedItem as string ?? cb.Text;
                return cb;
            }
            case FieldKind.Dia:
            {
                var cb = Combo(f.Options, f.Value, 80, true);
                Hook(cb);
                _readers[f.Key] = () => cb.Text;
                return cb;
            }
            case FieldKind.Count:
            {
                var tb = Box(f.Value, 50);
                var minus = Step("−", () => tb.Text = $"{Math.Max(0, Int(tb.Text) - 1)}");
                var plus = Step("+", () => tb.Text = $"{Int(tb.Text) + 1}");
                tb.TextChanged += (_, _) => Changed();
                panel.Children.Add(minus); panel.Children.Add(tb); panel.Children.Add(plus);
                _readers[f.Key] = () => tb.Text;
                return panel;
            }
            case FieldKind.Bars:
            {
                // "4x3Ø20" / "12Ø20": numri (ose nx×ny) + Ø
                var (num, dia) = SplitBars(f.Value);
                var tb = Box(num, 60);
                var cb = Combo(f.Options, dia, 70, true);
                // kush shkruan numrin te një fushë bosh merr Ø-në e parë të listës
                tb.TextChanged += (_, _) => { if (tb.Text.Trim().Length > 0 && cb.Text.Trim().Length == 0) cb.SelectedItem = f.Options.FirstOrDefault(); Changed(); };
                Hook(cb);
                panel.Children.Add(tb); panel.Children.Add(cb);
                _readers[f.Key] = () => tb.Text.Trim().Length == 0 ? "" : $"{tb.Text.Trim()}{Dia(cb.Text)}";
                return panel;
            }
            case FieldKind.Mesh:
            {
                // "Ø10/20": Ø + hapi (cm)
                var (dia, s) = SplitSlash(f.Value);
                var cb = Combo(f.Options, dia, 70, true);
                var tb = Box(s, 50);
                Hook(cb); tb.TextChanged += (_, _) => Changed();
                panel.Children.Add(cb); panel.Children.Add(new TextBlock { Text = " / ", VerticalAlignment = VerticalAlignment.Center }); panel.Children.Add(tb);
                panel.Children.Add(new TextBlock { Text = " cm", VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.Gray });
                // pa Ø ose pa hap ende nuk është zgjedhje: vlen automatiku
                _readers[f.Key] = () => cb.Text.Trim().Length == 0 || tb.Text.Trim().Length == 0 ? "" : $"{Dia(cb.Text)}/{tb.Text.Trim()}";
                return panel;
            }
            case FieldKind.Stirrups:
            {
                // "Ø8/10/15": Ø + hapi në zonën kritike + hapi në mes
                var parts = f.Value.Replace("Ø", "").Split('/');
                var cb = Combo(f.Options, parts.Length > 0 && parts[0].Length > 0 ? "Ø" + parts[0] : "", 60, true);
                var a = Box(parts.Length > 1 ? parts[1] : "", 42);
                var b = Box(parts.Length > 2 ? parts[2] : "", 42);
                Hook(cb); a.TextChanged += (_, _) => Changed(); b.TextChanged += (_, _) => Changed();
                panel.Children.Add(cb);
                panel.Children.Add(new TextBlock { Text = " kr ", VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.Gray }); panel.Children.Add(a);
                panel.Children.Add(new TextBlock { Text = " mes ", VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.Gray }); panel.Children.Add(b);
                _readers[f.Key] = () => cb.Text.Trim().Length == 0 || a.Text.Trim().Length == 0 ? "" : $"{Dia(cb.Text)}/{a.Text.Trim()}" + (b.Text.Trim().Length > 0 ? "/" + b.Text.Trim() : "");
                return panel;
            }
            default:
            {
                var tb = Box(f.Value, 180);
                tb.TextChanged += (_, _) => Changed();
                _readers[f.Key] = () => tb.Text;
                return tb;
            }
        }
    }

    void Hook(ComboBox cb)
    {
        cb.SelectionChanged += (_, _) => Changed();
        cb.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => Changed()));
    }

    static ComboBox Combo(IEnumerable<string> options, string value, double w, bool editable)
    {
        var cb = new ComboBox { Width = w, IsEditable = editable, Margin = new Thickness(0, 0, 2, 0) };
        foreach (var o in options) cb.Items.Add(o);
        if (value.Length > 0 && !options.Contains(value) && editable) cb.Text = value;
        else if (value.Length > 0) cb.SelectedItem = value;
        else if (!editable) cb.SelectedItem = options.FirstOrDefault();   // fusha e lirë pa vlerë rri bosh: automatiku nuk ka hekur aty
        if (editable && value.Length > 0) cb.Text = value;
        return cb;
    }

    static TextBox Box(string v, double w) => new() { Text = v, Width = w, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0) };

    static Button Step(string s, Action a)
    {
        var b = new Button { Content = s, Width = 22, Margin = new Thickness(0, 0, 2, 0) };
        b.Click += (_, _) => a();
        return b;
    }

    static int Int(string s) => int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
    static string Dia(string s) { s = s.Trim().Replace("ø", "Ø").Replace("Ø", ""); return s.Length == 0 ? "" : "Ø" + s; }

    static (string Num, string Dia) SplitBars(string v)
    {
        int i = v.IndexOf('Ø');
        return i < 0 ? (v, "") : (v[..i], "Ø" + v[(i + 1)..]);
    }

    static (string Dia, string S) SplitSlash(string v)
    {
        int i = v.IndexOf('/');
        return i < 0 ? (v, "") : (v[..i], v[(i + 1)..]);
    }

    // ------------------------------------------------------------ kontrollet

    void Checks(EditView v)
    {
        _checks.Children.Clear();
        foreach (var c in v.Checks.OrderBy(c => c.Ok))
        {
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            var mark = new TextBlock
            {
                Text = c.Ok ? "✓" : "✗", Width = 16, FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(c.Ok ? Color.FromRgb(30, 140, 60) : Color.FromRgb(190, 30, 30)),
            };
            DockPanel.SetDock(mark, Dock.Left);
            row.Children.Add(mark);
            var txt = new TextBlock { TextWrapping = TextWrapping.Wrap, ToolTip = c.Ref };
            txt.Inlines.Add(new System.Windows.Documents.Run(c.Text.Length > 0 ? c.Name + ": " : c.Name) { FontWeight = c.Ok ? FontWeights.Normal : FontWeights.SemiBold });
            if (c.Text.Length > 0) txt.Inlines.Add(new System.Windows.Documents.Run(c.Text));
            if (!c.Ok && c.Fix.Length > 0) txt.Inlines.Add(new System.Windows.Documents.Run("  →  " + c.Fix) { Foreground = new SolidColorBrush(Color.FromRgb(190, 30, 30)) });
            row.Children.Add(txt);
            _checks.Children.Add(row);
        }
    }
}

/// <summary>Vizaton një <see cref="Drawing"/> të Vk.Core (mm letre) në panel, i shkallëzuar që të hyjë, me ngjyrat e shtresave VK.</summary>
public sealed class PreviewCanvas : FrameworkElement
{
    Vk.Core.Drawing.Drawing? _d;

    public void Set(Vk.Core.Drawing.Drawing d, int scale)
    {
        _d = d;
        InvalidateVisual();
    }

    static readonly Dictionary<string, Brush> Brushes0 = new();

    static Brush BrushOf(string layer)
    {
        if (Brushes0.TryGetValue(layer, out var b)) return b;
        var def = Layers.All.FirstOrDefault(x => x.Name == layer);
        var c = def is null ? Colors.Black : Color.FromRgb(def.R, def.G, def.B);
        if (layer == Layers.ConcreteFill) c = Color.FromRgb(232, 229, 224);
        b = new SolidColorBrush(c);
        b.Freeze();
        Brushes0[layer] = b;
        return b;
    }

    static double Lw(string layer) => Layers.All.FirstOrDefault(x => x.Name == layer)?.Lw ?? 0.18;

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(System.Windows.Media.Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (_d is null || _d.Items.Count == 0) return;
        var bb = _d.Extents;
        if (bb.W <= 0 || bb.H <= 0) return;
        double pad = 10;
        double k = Math.Min((ActualWidth - 2 * pad) / bb.W, (ActualHeight - 2 * pad) / bb.H);
        if (k <= 0) return;
        double ox = pad + (ActualWidth - 2 * pad - bb.W * k) / 2, oy = pad + (ActualHeight - 2 * pad - bb.H * k) / 2;
        Point M(P2 p) => new(ox + (p.X - bb.MinX) * k, oy + (bb.MaxY - p.Y) * k);
        // mbushjet së pari, pastaj vijat dhe teksti
        foreach (var h in _d.Items.OfType<Vk.Core.Drawing.Hatch>())
            dc.DrawGeometry(BrushOf(h.Layer), null, Poly(h.Boundary.Select(M).ToList(), true));
        foreach (var it in _d.Items)
        {
            var br = BrushOf(it.Layer);
            var pen = new Pen(br, Math.Max(0.6, Lw(it.Layer) * k * 0.9));
            switch (it)
            {
                case Vk.Core.Drawing.Line l: dc.DrawLine(pen, M(l.A), M(l.B)); break;
                case PLine pl when pl.Pts.Count >= 2:
                    dc.DrawGeometry(null, pl.Width > 0 ? new Pen(br, Math.Max(1.0, pl.Width * k)) : pen, Poly(pl.Pts.Select(M).ToList(), pl.Closed));
                    break;
                case Vk.Core.Drawing.Circle c:
                    dc.DrawEllipse(c.Fill ? br : null, c.Fill ? null : pen, M(c.C), Math.Max(1.2, c.R * k), Math.Max(1.2, c.R * k));
                    break;
                case Text t:
                {
                    double size = t.H * k / 0.716;
                    if (size < 5) break;
                    var ft = new FormattedText(t.S, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                        new Typeface(new FontFamily("Arial"), FontStyles.Normal, t.Bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal),
                        size, br, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                    var at = M(t.At);
                    double dx = t.Ha switch { HA.Left => 0, HA.Center => -ft.Width / 2, _ => -ft.Width };
                    double dy = t.Va switch { VA.Bottom => -ft.Baseline, VA.Middle => -ft.Baseline / 2 - ft.Height * 0.1, _ => 0 };
                    if (t.Rot != 0) dc.PushTransform(new RotateTransform(-t.Rot * 180 / Math.PI, at.X, at.Y));
                    dc.DrawText(ft, new Point(at.X + dx, at.Y + dy));
                    if (t.Rot != 0) dc.Pop();
                    break;
                }
                case Dim dm:
                {
                    var thin = new Pen(System.Windows.Media.Brushes.DimGray, 0.6);
                    dc.DrawLine(thin, M(dm.A), M(dm.DA)); dc.DrawLine(thin, M(dm.B), M(dm.DB)); dc.DrawLine(thin, M(dm.DA), M(dm.DB));
                    double size = dm.TextH / 0.9 * k / 0.716;
                    if (size >= 5)
                    {
                        var ft = new FormattedText(dm.Value, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Arial"), size,
                            System.Windows.Media.Brushes.DimGray, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                        var mid = M((dm.DA + dm.DB) / 2 + dm.N * 1.2);
                        var u = dm.B - dm.A;
                        double ang = -Math.Atan2(u.Y, u.X) * 180 / Math.PI;
                        if (ang > 90) ang -= 180; else if (ang < -90) ang += 180;
                        dc.PushTransform(new RotateTransform(ang, mid.X, mid.Y));
                        dc.DrawText(ft, new Point(mid.X - ft.Width / 2, mid.Y - ft.Height / 2));
                        dc.Pop();
                    }
                    break;
                }
            }
        }
    }

    static Geometry Poly(List<Point> pts, bool closed)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(pts[0], closed, closed);
            c.PolyLineTo(pts.Skip(1).ToList(), true, true);
        }
        g.Freeze();
        return g;
    }
}
