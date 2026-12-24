using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Library;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Rregullat konstruktive: majtas elementet dhe kërkimi, në mes rregullat me vlerën e tanishme, nenin dhe si dalin në projektin e
/// hapur, djathtas rregulli i zgjedhur me vlerat që ndryshohen, elementet që nuk e plotësojnë dhe figurën nga biblioteka.
/// Ndryshimet zbatohen te projekti (riarmohet) ose ruhen si rregulla të studios për çdo projekt.
/// </summary>
public sealed class RulesWindow : Window
{
    static RulesWindow? _one;
    bool _closed, _closeOk;

    readonly TextBox _search = new() { Margin = new Thickness(12, 12, 12, 6), Padding = new Thickness(6, 5, 6, 5), BorderBrush = Ui.B(Ui.Line) };
    readonly TextBlock _hint = Ui.T("Kërko: mbivendosja, 5.4.3, hapi…", 12, false, Ui.Grey, new Thickness(20, 6, 0, 0));
    readonly StackPanel _groups = new(), _rows = new(), _fields = new(), _fails = new();
    readonly ScrollViewer _mid = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    readonly TextBlock _title = new() { FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Ui.B(Ui.Ink), Margin = new Thickness(20, 14, 16, 2) };
    readonly TextBlock _sub = Ui.T("", 12, false, Ui.Sub, new Thickness(20, 0, 16, 10));
    readonly TextBlock _name = Wrap("", 17, true, Ui.Ink), _text = Wrap("", 12.5, false, Ui.Ink, new Thickness(0, 6, 0, 0)), _clause = Wrap("", 12, false, Ui.Sub, new Thickness(0, 6, 0, 0));
    readonly TextBlock _value = Wrap("", 15, true, Ui.DarkRed, new Thickness(0, 8, 0, 0)), _bad = Wrap("", 12, true, Ui.Red, new Thickness(0, 6, 0, 0));
    readonly Border _cFields, _cFails, _cPic;
    readonly TextBlock _failsRight, _picName = Ui.T("", 12, false, Ui.Sub);
    readonly SheetView _pic = new() { AllowMove = false, Placeholder = "", Height = 250 };
    readonly StackPanel _picTabs = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(-4, 6, 0, 0) };
    readonly TextBlock _status = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(Ui.Sub), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 7, 16, 7) };
    readonly Button _out = Ui.Flat("Eksporto  ▾"), _back = Ui.Flat("Kthe vlerat  ▾"), _studio = Ui.Flat("Ruaj si rregulla të studios"), _apply = Ui.Flat("Zbato te projekti", primary: true);
    readonly DispatcherTimer _delay = new() { Interval = TimeSpan.FromMilliseconds(180) };

    sealed record Line(RuleItem Rule, Border Box, TextBlock Value, StackPanel State);
    readonly List<Line> _lines = new();
    readonly Dictionary<string, (Border Box, TextBlock Right)> _groupBox = new();

    /// <summary>Kopja që ndryshohet; <see cref="_was"/> = ajo që vlen tani (projekti ose studio).</summary>
    Urim _r = new(), _was = new();
    static readonly Urim Std = new();
    string _group = RuleBook.Columns;
    RuleItem? _sel;
    Dictionary<string, RuleResult> _res = new();
    int _ask, _shown, _picAsk, _picShown;
    bool _busy;

    public static RulesWindow Show(string? id = null)
    {
        if (_one is null || _one._closed)
        {
            _one = new RulesWindow();
            Host.ShowModeless(_one);
        }
        else { if (_one.WindowState == WindowState.Minimized) _one.WindowState = WindowState.Normal; _one.Activate(); }
        if (id is not null && RuleBook.Find(id) is { } x) _one.Open(x);
        return _one;
    }

    static TextBlock Wrap(string s, double h, bool bold, Color c, Thickness? m = null) => new()
    { Text = s, FontSize = h, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Ui.B(c), TextWrapping = TextWrapping.Wrap, Margin = m ?? new Thickness(0) };

    RulesWindow()
    {
        Title = Host.Name == "AutoCAD" ? "VAEKU – Rregullat konstruktive" : $"{Host.Name} – Rregullat konstruktive";
        Icon = Icons.Get(Icons.Rules, 32);
        Ui.Theme(this);
        System.Windows.Automation.AutomationProperties.SetAutomationId(_status, "gjendja");
        Width = Math.Min(1480, SystemParameters.WorkArea.Width * 0.94);
        Height = Math.Min(900, SystemParameters.WorkArea.Height * 0.92);
        MinWidth = 1000; MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Ui.B(Ui.Paper);
        FontFamily = new FontFamily("Segoe UI");

        (_cFields, var fb, _) = Ui.Card("Vlerat e studios");
        fb.Children.Add(_fields);
        (_cFails, var rb, _failsRight) = Ui.Card("Në projektin e hapur");
        rb.Children.Add(_fails);
        (_cPic, var pb, _) = Ui.Card("Figura");
        pb.Children.Add(_picName);
        pb.Children.Add(new Border { Child = _pic, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), Margin = new Thickness(0, 6, 0, 0) });
        pb.Children.Add(_picTabs);

        var root = new DockPanel();
        void Put(UIElement el, Dock side) { DockPanel.SetDock(el, side); root.Children.Add(el); }
        Put(Header(), Dock.Top);
        Put(Bottom(), Dock.Bottom);
        Put(Left(), Dock.Left);
        Put(Right(), Dock.Right);
        root.Children.Add(Middle());
        Content = root;

        _delay.Tick += (_, _) => { _delay.Stop(); Values(); };
        Session.RulesChanged += Outside;
        Closed += (_, _) => { _closed = true; _delay.Stop(); Session.RulesChanged -= Outside; };
        Closing += (_, e) =>
        {
            if (_closeOk || Changed == 0) return;
            e.Cancel = MessageBox.Show(this, $"{Many(Changed)}, ende pa u zbatuar ose ruajtur. Të mbyllet dritarja pa to?", Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes;
        };
        PreviewKeyDown += (_, k) => { if (k.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { _search.Focus(); _search.SelectAll(); k.Handled = true; } };
        Load();
        Open(RuleBook.All.First(x => x.Group == _group));
    }

    // ================================================================= pamja

    UIElement Header()
    {
        var g = new DockPanel { Background = Brushes.White, Height = 50 };
        _out.Click += (_, _) => OutMenu();
        _out.Margin = new Thickness(0, 0, 16, 0);
        DockPanel.SetDock(_out, Dock.Right);
        g.Children.Add(_out);
        var t = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
        t.Children.Add(Ui.T(Host.Name == "AutoCAD" ? "VAEKU" : Host.Name.ToUpperInvariant(), 18, true, Ui.DarkRed));
        t.Children.Add(Ui.T("Rregullat konstruktive", 14, false, Ui.Sub, new Thickness(12, 2, 0, 0)));
        g.Children.Add(t);
        return new Border { Child = g, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    UIElement Bottom()
    {
        var d = new DockPanel { Background = Brushes.White };
        var b = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 12, 8) };
        _back.ToolTip = "Vlerat e paracaktuara VAEKU, rregullat e studios, ose ato që vlejnë tani";
        _studio.ToolTip = $"Vlejnë për çdo projekt që nuk ka vlerë të vetën ({Session.StudioRulesPath})";
        _apply.ToolTip = "Ruhen pranë projektit dhe projekti riarmohet";
        _back.Click += (_, _) => BackMenu();
        _studio.Click += async (_, _) => await Run("duke ruajtur…", SaveStudio);
        _apply.Click += (_, _) => Apply();
        b.Children.Add(_back); b.Children.Add(_studio); b.Children.Add(_apply);
        DockPanel.SetDock(b, Dock.Right);
        d.Children.Add(b);
        d.Children.Add(_status);
        return new Border { Child = d, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0) };
    }

    UIElement Left()
    {
        var d = new DockPanel { Width = 250 };
        var s = new Grid();
        _hint.IsHitTestVisible = false;
        s.Children.Add(_search); s.Children.Add(_hint);
        _search.TextChanged += (_, _) =>
        {
            _hint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Rows();
            if (_search.Text.Trim().Length > 0 && _lines.Count > 0 && _lines.All(l => l.Rule != _sel)) Select(_lines[0].Rule);
        };
        DockPanel.SetDock(s, Dock.Top);
        d.Children.Add(s);
        foreach (var g in RuleBook.Groups)
        {
            var right = Ui.T("", 11, false, Ui.Sub);
            var row = new DockPanel();
            DockPanel.SetDock(right, Dock.Right);
            row.Children.Add(right);
            row.Children.Add(Ui.T(g, 13));
            var box = new Border { Child = row, Padding = new Thickness(13, 8, 14, 8), BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            var me = g;
            box.MouseLeftButtonDown += (_, _) => { _group = me; _search.Text = ""; Rows(); if (_sel?.Group != me) Select(RuleBook.All.First(x => x.Group == me)); _mid.ScrollToTop(); };
            _groups.Children.Add(box);
            _groupBox[g] = (box, right);
        }
        d.Children.Add(new ScrollViewer { Content = _groups, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        return new Border { Child = d, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 1, 0) };
    }

    UIElement Middle()
    {
        var d = new DockPanel();
        var h = new StackPanel(); h.Children.Add(_title); h.Children.Add(_sub);
        DockPanel.SetDock(h, Dock.Top);
        d.Children.Add(h);
        _mid.Content = _rows;
        d.Children.Add(_mid);
        return d;
    }

    UIElement Right()
    {
        var d = new DockPanel { Width = 400 };
        var head = new StackPanel { Margin = new Thickness(16, 14, 14, 12) };
        foreach (var t in new[] { _name, _value, _text, _clause, _bad }) head.Children.Add(t);
        var body = new StackPanel();
        body.Children.Add(head); body.Children.Add(_cFields); body.Children.Add(_cFails); body.Children.Add(_cPic);
        d.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        return new Border { Child = d, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1, 0, 0, 0) };
    }

    // ================================================================= gjendja

    static string Many(int n) => n == 1 ? "1 vlerë e ndryshuar" : $"{n} vlera të ndryshuara";
    int Changed => RuleBook.Fields.Count(f => !f.Same(_r, _was));

    /// <summary>Rregullat që vlejnë tani: ato të projektit të hapur, ose të studios.</summary>
    void Load()
    {
        try { _was = (Session.Project is null ? RuleStore.Load(Session.StudioRulesPath) : Session.Rules).Copy(); }
        catch (Exception ex) { VkLog.Write("RREGULLAT", ex); _was = new Urim(); _status.Text = ex.Message; }
        _r = _was.Copy();
        Results();
        Rows();
        if (_sel is not null) { Fields(); Detail(); }
    }

    /// <summary>Rregullat ose projekti ndryshuan nga jashtë: merren vlerat e reja, dhe ndryshimet e pazbatuara të kësaj dritareje mbeten mbi to.</summary>
    void Outside() => Dispatcher.BeginInvoke(() =>
    {
        if (_closed || _busy) return;
        var mine = _r; var edits = RuleBook.Fields.Where(f => !f.Same(_r, _was)).ToList();
        Load();
        if (edits.Count == 0) return;
        foreach (var f in edits) f.Copy(mine, _r);
        Fields(); Rows();
    });

    /// <summary>Betoni dhe çeliku i projektit plotësojnë ata që rregullat i lënë bosh.</summary>
    Urim Eff(Urim r) => Session.Project is { } p ? r.For(p.Info) : r;

    /// <summary>Si dalin rregullat te projekti: në sfond, nga kontrolli i fundit.</summary>
    async void Results()
    {
        int me = ++_ask;
        try
        {
            var (p, rules, checks) = (Session.Project, Session.Rules, Session.Checks);
            var res = p is null ? new Dictionary<string, RuleResult>() : await Task.Run(() =>
            {
                lock (Session.Gate) return RuleBook.All.ToDictionary(x => x.Id, x => x.ResultOf(p, rules, checks));
            });
            if (me != _ask || _closed) return;
            _res = res;
            foreach (var l in _lines) State(l);
            foreach (var g in RuleBook.Groups) GroupRight(g);
            if (_sel is not null) Fails();
        }
        catch (Exception ex) { VkLog.Write("RREGULLAT", ex); if (me == _ask) _status.Text = "Kontrolli i rregullave dështoi: " + ex.GetBaseException().Message; }
        finally { _shown = Math.Max(_shown, me); }
    }

    static string Plain(string s) => s.ToLowerInvariant().Replace('ë', 'e').Replace('ç', 'c');

    /// <summary>Rreshtat e grupit të zgjedhur, ose të gjithë ata që i gjen kërkimi.</summary>
    void Rows()
    {
        var words = Plain(_search.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool all = words.Length > 0;
        bool Hit(RuleItem x, bool full)
        {
            string t = Plain($"{x.Id} {x.Title} {x.Clause} {x.Group}" + (full ? $" {x.Text} {string.Join(' ', x.Fields.Select(f => f.Label))}" : ""));
            return words.All(t.Contains);
        }
        var list = !all ? RuleBook.All.Where(x => x.Group == _group).ToList() : RuleBook.All.Where(x => Hit(x, false)).ToList();
        if (all && list.Count == 0) list = RuleBook.All.Where(x => Hit(x, true)).ToList();
        _title.Text = all ? $"Kërkimi: \"{_search.Text.Trim()}\"" : _group;
        _rows.Children.Clear(); _lines.Clear();
        string g = "";
        foreach (var x in list)
        {
            if (all && x.Group != g) { g = x.Group; _rows.Children.Add(Ui.T(g, 12, true, Ui.Sub, new Thickness(20, 12, 10, 4))); }
            _lines.Add(Row(x));
        }
        _sub.Text = list.Count == 0 ? "Asnjë rregull." : $"{(list.Count == 1 ? "1 rregull" : $"{list.Count} rregulla")}, {(Eff(_r).Class == Ductility.DCH ? "DCH" : "DCM")}. Kliko një rregull për vlerat dhe elementet.";
        foreach (var (k, v) in _groupBox)
        {
            bool on = !all && k == _group;
            v.Box.Background = on ? Ui.B(Ui.RedSoft) : Brushes.Transparent; v.Box.BorderBrush = on ? Ui.B(Ui.Red) : Brushes.Transparent;
        }
        Values();
        Mark();
    }

    Line Row(RuleItem x)
    {
        var g = new Grid();
        foreach (var w in new[] { new GridLength(54), new GridLength(1, GridUnitType.Star), new GridLength(0.62, GridUnitType.Star), new GridLength(128) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        void Put(UIElement e, int c) { Grid.SetColumn(e, c); g.Children.Add(e); }
        var id = Ui.T(x.Id, 11, false, Ui.Sub); id.VerticalAlignment = VerticalAlignment.Top; id.Margin = new Thickness(0, 2, 0, 0); Put(id, 0);
        var t = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        t.Children.Add(Wrap(x.Title, 13, true, Ui.Ink));
        t.Children.Add(Wrap(x.Clause.Length > 0 ? x.Clause : "praktikë e studios", 11, false, Ui.Sub));
        Put(t, 1);
        var v = Wrap("", 13, true, Ui.Ink, new Thickness(0, 0, 10, 0)); Put(v, 2);
        var st = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) }; Put(st, 3);
        var box = new Border
        {
            Child = g, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5),
            Padding = new Thickness(12, 8, 8, 8), Margin = new Thickness(14, 0, 12, 6), Cursor = Cursors.Hand,
        };
        box.MouseLeftButtonDown += (_, _) => Select(x);
        _rows.Children.Add(box);
        var l = new Line(x, box, v, st);
        State(l);
        return l;
    }

    /// <summary>"● 42 kalojnë" / "● 3 nga 42 nuk kalojnë" nga projekti; pa të dhëna: a e zbaton apo e kontrollon programi.</summary>
    void State(Line l)
    {
        l.State.Children.Clear();
        var r = _res.GetValueOrDefault(l.Rule.Id) ?? RuleResult.None;
        void Add(Color c, string s)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            p.Children.Add(Ui.Dot(c, 8)); p.Children.Add(Ui.T(s, 12, false, Ui.Ink, new Thickness(6, 0, 0, 0)));
            l.State.Children.Add(p);
        }
        if (r.Fails.Count > 0) Add(Ui.Red, r.Count == 1 ? "nuk kalon" : $"{r.Fails.Count} nga {r.Count} jo");
        else if (r.Count > 0) Add(Ui.Green, r.Count == 1 ? "kalon" : $"{r.Count} kalojnë");
        else l.State.Children.Add(Ui.T(l.Rule.How switch { RuleHow.Checked => "kontrollohet", RuleHow.Applied => "zbatohet", _ => "kontrolloje vetë" }, 11.5, false, l.Rule.How == RuleHow.Manual ? Ui.Orange : Ui.Sub));
    }

    void GroupRight(string g)
    {
        var of = RuleBook.All.Where(x => x.Group == g).ToList();
        int bad = of.Count(x => _res.GetValueOrDefault(x.Id) is { Fails.Count: > 0 }) + of.Count(x => x.Bad?.Invoke(Eff(_r)) is not null);
        var t = _groupBox[g].Right;
        t.Inlines.Clear();
        if (bad > 0) t.Inlines.Add(new System.Windows.Documents.Run($"{bad}  ") { Foreground = Ui.B(Ui.Red), FontWeight = FontWeights.SemiBold });
        t.Inlines.Add(new System.Windows.Documents.Run(of.Count.ToString()));
    }

    /// <summary>Vlerat e shfaqura pas çdo ndryshimi: një klasë tjetër ose beton tjetër ndryshon shumë rregulla njëherësh.</summary>
    void Values()
    {
        var e = Eff(_r); var was = Eff(_was);
        foreach (var l in _lines)
        {
            bool bad = l.Rule.Bad?.Invoke(e) is not null; string v = l.Rule.Value(e);
            l.Value.Text = v; l.Value.Foreground = Ui.B(bad ? Ui.Red : v != l.Rule.Value(was) ? Ui.Orange : Ui.Ink);
        }
        foreach (var g in RuleBook.Groups) GroupRight(g);
        if (_sel is { } x)
        {
            _value.Text = x.Value(e);
            string? why = x.Bad?.Invoke(e);
            _bad.Text = why is null ? "" : "Jashtë normës: " + why; _bad.Visibility = why is null ? Visibility.Collapsed : Visibility.Visible;
        }
        int n = Changed, std = RuleBook.Fields.Count(f => !f.Same(_r, Std));
        _apply.IsEnabled = !_busy && Session.Project is not null && n > 0;
        _studio.IsEnabled = !_busy && (n > 0 || std > 0);
        if (_busy) return;
        string own = std == 0 ? "Vlerat e paracaktuara VAEKU." : (std == 1 ? "1 vlerë ndryshe nga ajo VAEKU." : $"{std} vlera ndryshe nga ato VAEKU.");
        _status.Text = n > 0 ? $"{Many(n)}, ende pa u zbatuar." : _note.Length > 0 ? _note : own + (Session.Project is null ? " Pa projekt të hapur: ndryshimet ruhen si rregulla të studios." : "");
    }
    string _note = "";

    void Mark()
    {
        foreach (var l in _lines)
        {
            bool on = l.Rule == _sel;
            l.Box.BorderBrush = Ui.B(on ? Ui.Red : Ui.Line); l.Box.Background = on ? Ui.B(Ui.RedSoft) : Brushes.White;
        }
    }

    /// <summary>Hap grupin e rregullit dhe e zgjedh.</summary>
    internal void Open(RuleItem x)
    {
        _group = x.Group;
        if (_search.Text.Length > 0) _search.Text = ""; else Rows();
        Select(x);
        _lines.FirstOrDefault(l => l.Rule == x)?.Box.BringIntoView();
    }

    void Select(RuleItem x)
    {
        _sel = x;
        Mark();
        Fields();
        Detail();
        Values();
    }

    void Detail()
    {
        if (_sel is not { } x) return;
        _name.Text = $"{x.Id}  {x.Title}"; _text.Text = x.Text;
        _clause.Text = (x.Clause.Length > 0 ? x.Clause : "Praktikë e studios") + " · " + RuleBook.HowText(x.How);
        Fails();
        _picTabs.Children.Clear();
        _cPic.Visibility = x.Models.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (x.Models.Length == 0) return;
        foreach (var m in x.Models)
        {
            var b = Ui.Flat(x.Models.Length > 1 ? $"{m} te biblioteka" : "Hap modelin te biblioteka");
            b.Click += (_, _) => LibraryWindow.Show(m);
            _picTabs.Children.Add(b);
        }
        Picture(x.Models[0]);
    }

    async void Picture(string id)
    {
        if (LibCatalog.Find(id) is not { } e) return;
        int me = ++_picAsk;
        _picName.Text = $"{e.Id}  {e.Name}";
        if (_pic.Scene?.Sheet.Key == e.Id) { _picShown = me; return; }
        try
        {
            var scene = await Task.Run(() => new SheetScene(LibSheet.Of(e), new ProjectInfo()));
            if (me != _picAsk || _closed) return;
            _pic.Show(scene, false);
            // përmasat e kutisë dihen pas rradhitjes
            await Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => { if (_pic.Scene == scene && scene.Boxes.TryGetValue("figura", out var b)) _pic.FitBox(b); });
        }
        catch (Exception ex) { VkLog.Write("rregullat: figura " + id, ex); if (me == _picAsk) _pic.Show(null, false); }
        finally { _picShown = Math.Max(_picShown, me); }
    }

    /// <summary>Dritarja ku armohet elementi me këtë markë (muret, kafazi dhe bazamenti janë dritare të ndara).</summary>
    static string? KindOf(Cat cat, string mark)
    {
        if (Session.Project is not { } p) return null;
        var c = Session.Checks.FirstOrDefault(x => x.Cat == cat && x.Mark == mark);
        var e = c is { Ids.Count: > 0 } ? p.Elements.FirstOrDefault(x => x.Id == c.Ids[0]) : p.Elements.FirstOrDefault(x => x.Cat == cat && x.Mark == mark);
        return e is null ? null : ComponentKinds.For(p, Session.Rules, e)?.Key;
    }

    // ================================================================= elementet

    void Fails()
    {
        _fails.Children.Clear();
        if (_sel is not { } x) return;
        var r = _res.GetValueOrDefault(x.Id) ?? RuleResult.None;
        bool can = x.Checks.Length > 0 || x.Model is not null;
        _cFails.Visibility = can && Session.Project is not null ? Visibility.Visible : Visibility.Collapsed;
        _failsRight.Text = r.Count > 1 ? $"{r.Count} elemente" : "";
        if (r.Count == 0) { _fails.Children.Add(Wrap("Asnjë element i projektit nuk e ka këtë kontroll.", 12, false, Ui.Sub)); return; }
        if (r.Fails.Count == 0) { _fails.Children.Add(Wrap(r.Count == 1 ? "E plotëson." : "Të gjitha e plotësojnë.", 12, true, Ui.Green)); return; }
        const int max = 14;
        var by = r.Fails.GroupBy(f => (f.Cat, f.Mark)).ToList();
        foreach (var g in by.Take(max))
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            string? kind = KindOf(g.Key.Cat, g.Key.Mark);
            var m = Ui.T(g.Key.Mark, 12, true, kind is null ? Ui.Ink : Ui.Red);
            m.VerticalAlignment = VerticalAlignment.Top;
            if (kind is not null)
            {
                m.Cursor = Cursors.Hand; m.TextDecorations = TextDecorations.Underline; m.ToolTip = "Hap armimin e këtij elementi";
                m.MouseLeftButtonDown += (_, _) => Shell.Open(kind, g.Key.Mark, Session.Checks.FirstOrDefault(x => x.Cat == g.Key.Cat && x.Mark == g.Key.Mark)?.Ids.FirstOrDefault());
            }
            row.Children.Add(m);
            var lv = g.Select(f => f.Level).Where(l => l.Length > 0).Distinct().ToList();
            string where = lv.Count == 0 ? "" : lv.Count <= 2 ? string.Join(", ", lv) + ": " : $"{lv.Count} kate: ";
            var t = Wrap(where + g.First().Why, 12, false, Ui.Ink); t.ToolTip = string.Join("\n", g.Select(f => $"{f.Level} {f.Why}".Trim()).Take(20));
            Grid.SetColumn(t, 1); row.Children.Add(t);
            _fails.Children.Add(row);
        }
        if (by.Count > max) _fails.Children.Add(Ui.T($"dhe {by.Count - max} të tjera", 12, false, Ui.Sub, new Thickness(0, 4, 0, 0)));
        if (Changed > 0) _fails.Children.Add(Wrap("Me rregullat e zbatuara; ndryshimet e reja kontrollohen pas \"Zbato te projekti\".", 11, false, Ui.Sub, new Thickness(0, 6, 0, 0)));
    }

    // ================================================================= vlerat

    void Fields()
    {
        _fields.Children.Clear();
        if (_sel is not { } x) return;
        _cFields.Visibility = x.Fields.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var f in x.Fields)
        {
            var note = new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
            // njësia, dhe vlera VAEKU kur kjo ndryshon prej saj
            void Note(string? err)
            {
                note.Text = err ?? string.Join("  ", new[] { f.Unit == "mm" && f.IsDia ? "" : f.Unit, f.Same(_r, Std) ? "" : $"VAEKU: {f.Text(Std)}" }.Where(s => s.Length > 0));
                note.Foreground = Ui.B(err is null ? Ui.Sub : Ui.Red);
            }
            void Take(string text, Action<bool>? ok = null)
            {
                string? err = f.Read(text, _r);
                ok?.Invoke(err is null); Note(err);
                if (err is null) { _note = ""; _delay.Stop(); _delay.Start(); }
            }
            FrameworkElement ctl;
            if (f.Kind == RuleKind.Flag)
            {
                var c = new CheckBox { IsChecked = f.Text(_r) == "po", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 4, 6, 4) };
                c.Click += (_, _) => Take(c.IsChecked == true ? "po" : "jo");
                ctl = c;
            }
            else if (f.Kind == RuleKind.Choice)
            {
                var cb = Ui.Combo(118);
                foreach (var o in f.Options) cb.Items.Add(o);
                // vlera nga skedari që lista nuk e ka (p.sh. beton C55/67) shfaqet dhe mbahet
                if (!f.Options.Contains(f.Text(_r))) cb.Items.Add(f.Text(_r));
                cb.SelectedItem = f.Text(_r);
                cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is string s) Take(s); };
                ctl = cb;
            }
            else
            {
                var tb = new TextBox
                {
                    Width = f.Kind == RuleKind.List ? 118 : 70, Height = 25, Margin = new Thickness(4, 0, 6, 0), VerticalContentAlignment = VerticalAlignment.Center, Text = f.Text(_r),
                    TextAlignment = f.Kind == RuleKind.List ? TextAlignment.Left : TextAlignment.Right,
                    ToolTip = f.IsDia ? "Diametra të tregut, të ndarë me presje" : $"{f.Min:0.##} – {f.Max:0.##} {f.Unit}",
                };
                void Frame(bool ok) => tb.BorderBrush = Ui.B(ok ? Color.FromRgb(171, 173, 179) : Ui.Red);
                tb.TextChanged += (_, _) => { if (tb.IsKeyboardFocusWithin) Take(tb.Text, Frame); };
                // teksti i pavlefshëm kthehet te vlera e fundit e mirë
                void Done() { tb.Text = f.Text(_r); Frame(true); Note(null); }
                tb.LostKeyboardFocus += (_, _) => Done();
                tb.KeyDown += (_, a) => { if (a.Key == Key.Enter) { Done(); tb.SelectAll(); } };
                tb.GotKeyboardFocus += (_, _) => tb.SelectAll();
                ctl = tb;
            }
            Note(null);
            var row = Ui.Row(f.Label, ctl, note, 142);
            if (row.Children[0] is TextBlock lb) { lb.TextWrapping = TextWrapping.Wrap; lb.TextTrimming = TextTrimming.None; }
            _fields.Children.Add(row);
        }
    }

    void BackMenu()
    {
        if (_busy) return;
        var m = new ContextMenu { PlacementTarget = _back, Placement = PlacementMode.Top };
        void I(string h, Func<Urim> from, bool on)
        {
            var i = new MenuItem { Header = h, IsEnabled = on };
            i.Click += (_, _) =>
            {
                try { var src = from(); foreach (var f in RuleBook.Fields) f.Copy(src, _r); }
                catch (Exception ex) { VkLog.Write("RREGULLAT", ex); _note = ex.Message; }
                Fields(); Fails(); Rows();
            };
            m.Items.Add(i);
        }
        I("Vlerat e paracaktuara VAEKU", () => new Urim(), true);
        I("Rregullat e studios", () => RuleStore.Load(Session.StudioRulesPath), System.IO.File.Exists(Session.StudioRulesPath));
        I("Hiq ndryshimet e pazbatuara", () => _was, Changed > 0);
        m.IsOpen = true;
    }

    // ================================================================= ruajtja dhe daljet

    async Task Run(string busy, Func<Task<string>> work)
    {
        if (_busy) return;
        _delay.Stop();
        _busy = true; _out.IsEnabled = _back.IsEnabled = _studio.IsEnabled = _apply.IsEnabled = _cFields.IsEnabled = false; _status.Text = busy;
        try { _note = await work(); }
        catch (Exception ex) { VkLog.Write("RREGULLAT", ex); _note = $"GABIM: {ex.GetBaseException().Message} (detajet te {VkLog.PathText})"; }
        finally { _busy = false; _out.IsEnabled = _back.IsEnabled = _cFields.IsEnabled = true; if (!_closed) { Values(); _status.Text = _note; } }
    }

    async Task<string> SaveStudio()
    {
        var r = _r.Copy();
        await Task.Run(() => RuleStore.Save(Session.StudioRulesPath, r));
        // pa projekt këto janë rregullat që vlejnë; me projekt të hapur ai ndryshon vetëm me "Zbato"
        if (Session.Project is null) _was = r;
        return Session.Project is null ? "Rregullat e studios u ruajtën. Vlejnë për çdo projekt që nuk ka vlerë të vetën."
            : "Rregullat e studios u ruajtën. Ky projekt ndryshon me \"Zbato te projekti\".";
    }

    /// <summary>Ndryshimet e paruajtura te dritarja e armimit pyeten më parë: riarmimi i mbulon.</summary>
    void Apply()
    {
        if (_busy || Session.Project is null || Changed == 0) return;
        if (ComponentWindow.Current is { Unsaved: true }) ComponentWindow.CloseThen(async () => await ApplyCore());
        else _ = ApplyCore();
    }

    internal Task ApplyCore() => Run("duke riarmuar projektin me rregullat e reja…", async () =>
    {
        var r = _r.Copy(); int before = Session.Checks.Count(c => c.Status == Status.Fail), n = Changed;
        var failed = await Task.Run(() => { Session.ApplyRules(r); return Host.SaveDoc?.Invoke(); });
        _was = r;
        ComponentWindow.RefreshAll();
        Results(); Fails();
        int now = Session.Checks.Count(c => c.Status == Status.Fail);
        return (n == 1 ? "Vlera e re u zbatua" : $"{n} vlera u zbatuan") + (Session.Folder is null ? " (demo: vetëm në këtë sesion)" : Session.Working ? " te projekti" : " te projekti dhe u ruajtën pranë tij") + $". Elemente që nuk kalojnë: {before} → {now}." + (failed is null ? "" : $" KUJDES, skedari nuk u ruajt: {failed}");
    });

    void OutMenu()
    {
        if (_busy) return;
        var m = new ContextMenu { PlacementTarget = _out, Placement = PlacementMode.Bottom };
        m.Items.Add(new MenuItem { Header = "Fleta K-RR me të gjitha rregullat", IsEnabled = false, FontWeight = FontWeights.SemiBold });
        void I(string h, Func<Task<string>> go) { var i = new MenuItem { Header = h }; i.Click += async (_, _) => await Run("duke ndërtuar fletën…", go); m.Items.Add(i); }
        var r = _r.Copy(); var info = Session.Project?.Info;
        SheetPack Make() => RuleSheet.Pack(r, info);
        if (Host.SavePack is { } save)
            foreach (var ext in new[] { "dwg", "dxf", "pdf" }) I(ext.ToUpperInvariant() + "…", () => save(this, "RREGULLAT", ext, Make));
        if (Host.DrawPack is { } draw)
        {
            I("Vizato në AutoCAD-in e hapur", async () => await draw(await Task.Run(Make), false));
            I("Vizato në AutoCAD-in e hapur, me layout", async () => await draw(await Task.Run(Make), true));
        }
        m.IsOpen = true;
    }

    // ================================================================= për provën pa njeri (Vaeku Studio --prova)

    internal bool Idle => !_busy && _shown == _ask && _picShown == _picAsk && !_delay.IsEnabled;
    internal string StatusText => _status.Text;
    internal string ValueText => _value.Text;
    internal string BadText => _bad.Visibility == Visibility.Visible ? _bad.Text : "";
    internal string Id => _sel?.Id ?? "";
    internal int ChangedCount => Changed;
    internal void Find(string s) => _search.Text = s;
    internal string? Set(string key, string text)
    {
        var err = RuleBook.Fields.First(f => f.Key == key).Read(text, _r);
        Fields(); Values(); Fails();
        return err;
    }
    internal void CloseNow() { _closeOk = true; Close(); }
}
