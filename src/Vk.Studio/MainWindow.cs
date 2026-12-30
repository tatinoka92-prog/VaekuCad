using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Mcp;
using Vk.Core.Sources;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Studio;

using Ui = Vk.Ui.Ui;   // klasa e ngjyrave dhe butonave (emri i hapësirës Vk.Ui e mbulon)

/// <summary>
/// Ballina e VAEKU struct: majtas burimet (MIDAS, Revit, demo) dhe projektet e fundit; në mes një kartë për çdo lloj fletësh me
/// kontrollin KALON / NUK KALON, hapjen e dritares së armimit dhe eksportin; lart eksporti i gjithë projektit; poshtë gjendja.
/// </summary>
sealed partial class MainWindow : Window
{
    readonly StackPanel _recents = new(), _recentsBox = new();
    readonly StackPanel _sources = new() { Margin = new Thickness(14, 14, 14, 0) };
    readonly StackPanel _tools = new() { Margin = new Thickness(14, 0, 14, 0) };   // punojnë edhe pa projekt
    readonly StackPanel _lights = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
    readonly TextBlock _title = new() { FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(Ui.Ink) };
    readonly TextBlock _sub = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(Ui.Sub), Margin = new Thickness(0, 4, 0, 0) };
    readonly WrapPanel _cards = new() { Margin = new Thickness(18, 0, 8, 18) };
    readonly Button _all = Ui.Flat("Eksporto projektin  ▾", primary: true);
    readonly Button _info = Ui.Flat("Të dhënat e projektit…"), _fit = Ui.Flat("Optimizo fletët…");
    readonly TextBlock _status = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.B(Ui.Sub), Margin = new Thickness(16, 8, 16, 8) };
    readonly ProgressBar _bar = new() { IsIndeterminate = true, Height = 3, Visibility = Visibility.Collapsed, Foreground = Ui.B(Ui.Red), Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly Grid _root = new();
    /// <summary>Vërejtjet për modelin (gropa e supozuar, paneli pa tra…): të palosura në tre rreshtat e parë.</summary>
    readonly StackPanel _notes = new();
    readonly Border _notesBox = new()
    {
        Background = new SolidColorBrush(Color.FromRgb(255, 248, 235)), BorderBrush = Ui.B(Ui.Orange), BorderThickness = new Thickness(3, 0, 0, 0),
        Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(28, 0, 24, 14), Visibility = Visibility.Collapsed,
    };
    bool _busy, _closing, _allNotes;

    public MainWindow()
    {
        Title = Program.Name;
        Host.SaveDoc = () => { var why = ProjectDoc.SaveQuiet(); Drafts(); return why; }; Host.Saved = Drafts; Host.FileMenu = FileMenu; Host.FileKey = FileKey;
        // ikona e dritares = ikona e programit (vaeku.ico)
        Ui.Theme(this);
        System.Windows.Automation.AutomationProperties.SetAutomationId(_status, "gjendja");
        Width = Math.Min(1280, SystemParameters.WorkArea.Width * 0.9);
        Height = Math.Min(820, SystemParameters.WorkArea.Height * 0.9);
        MinWidth = 900; MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Ui.B(Ui.Paper);
        FontFamily = new FontFamily("Segoe UI");

        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        void Put(UIElement e, int r) { Grid.SetRow(e, r); _root.Children.Add(e); }
        Put(Header(), 0);
        Put(_bar, 1);
        Put(Body(), 2);
        Put(new Border { Child = _status, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0) }, 3);
        Content = _root;

        Sources();
        FillRecents();
        ShowProject();
        Lights();
        _timer.Tick += (_, _) => { Lights(); ShowTitle(); };
        _timer.Start();
        _auto.Tick += (_, _) => OnAutosave();
        Autosave();
        PreviewKeyDown += (_, e) => Shell.FileKey(this, e, false);
        // rregullat e reja e riarmojnë projektin: kartat tregojnë kontrollin e ri
        Session.RulesChanged += () => Dispatcher.BeginInvoke(() => { if (!_busy && !_closing) ShowProject(); });
        Closing += (_, e) =>
        {
            // dritaret e armimit pyesin vetë për ndryshimet e paruajtura, pastaj ballina për skedarin
            bool wait = !_closing && _busy && !_closeWhenDone;
            bool ask = !_closing && !_busy && (Shell.AnyOpen || ProjectDoc.Dirty);
            VkLog.Write("MBYLLJA", null, wait ? "pas punës që po bëhet" : ask ? "pas dritareve të hapura dhe pyetjes për skedarin" : "programi mbyllet");
            if (!wait && !ask)
            {
                if (!_closing && _busy) SessionEnding();     // u klikua dy herë gjatë një pune: ajo që nuk është ruajtur ofrohet në nisjen tjetër
                _closing = true; return;
            }
            e.Cancel = true;
            if (wait) { _closeWhenDone = true; Say("Programi mbyllet sapo të mbarojë puna. Klikoje sërish mbylljen për ta mbyllur menjëherë."); return; }
            LeaveThen(() => { _closing = true; Close(); });
        };
        Closed += (_, _) => { _timer.Stop(); _auto.Stop(); if (!Host.Ending) ProjectDoc.Leave(); };
        AllowDrop = true;
        Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } f) OpenPath(f[0]);
        };
    }

    // ================================================================= pamja

    UIElement Header()
    {
        var g = new DockPanel { Background = Brushes.White, Height = 50 };
        DockPanel.SetDock(_lights, Dock.Right);
        g.Children.Add(_lights);
        var logo = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
        logo.Children.Add(Ui.Logo());
        logo.Children.Add(Ui.T("Armimi i strukturave", 13, false, Ui.Sub, new Thickness(12, 2, 0, 0)));
        g.Children.Add(logo);
        if (Shell.FileButton() is { } file) { file.HorizontalAlignment = HorizontalAlignment.Left; file.Margin = new Thickness(18, 0, 0, 0); g.Children.Add(file); }
        return new Border { Child = g, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    UIElement Body()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(290) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var left = new StackPanel();
        left.Children.Add(_sources);
        left.Children.Add(_tools);
        _recentsBox.Children.Add(Ui.T("PROJEKTET E FUNDIT", 11, true, Ui.Sub, new Thickness(18, 20, 14, 6)));
        _recentsBox.Children.Add(_recents);
        left.Children.Add(_recentsBox);
        var lb = new Border
        {
            Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 1, 0),
            Child = new ScrollViewer { Content = left, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FocusVisualStyle = null },
        };
        g.Children.Add(lb);

        var right = new DockPanel();
        var head = new DockPanel { Margin = new Thickness(28, 20, 24, 16) };
        _all.Padding = new Thickness(16, 7, 16, 7);
        _all.VerticalAlignment = VerticalAlignment.Top;
        _all.Click += (_, _) => OutMenu(_all, SheetKinds.All.Where(k => Session.Project is { } p && k.In(p, Session.SheetOpt)).ToArray());
        DockPanel.SetDock(_all, Dock.Right);
        head.Children.Add(_all);
        _info.Padding = new Thickness(14, 7, 14, 7);
        _info.VerticalAlignment = VerticalAlignment.Top;
        _info.ToolTip = "Objekti, investitori, faza, projektuesi dhe data në tabelën e çdo flete";
        System.Windows.Automation.AutomationProperties.SetAutomationId(_info, "te_dhenat");
        _info.Click += async (_, _) =>
        {
            if (_busy || !ProjectInfoWindow.Ask(this)) return;
            var failed = await Task.Run(ProjectDoc.SaveQuiet);
            Say(failed is null ? "Të dhënat e projektit u ruajtën: dalin në çdo fletë." : $"Të dhënat dalin në çdo fletë, por skedari nuk u ruajt: {failed}");
            ShowProject();
        };
        DockPanel.SetDock(_info, Dock.Right);
        head.Children.Add(_info);
        _fit.Padding = new Thickness(14, 7, 14, 7); _fit.Margin = new Thickness(0, 0, 8, 0); _fit.VerticalAlignment = VerticalAlignment.Top;
        _fit.ToolTip = "Të gjitha fletët e projektit në A3, A2 ose A1: të voglat bashkohen, të mëdhatë ndahen ose zvogëlohen";
        System.Windows.Automation.AutomationProperties.SetAutomationId(_fit, "optimizo");
        _fit.Click += (_, _) => { if (!_busy && Session.Project is not null) SheetFitWindow.Open(this, t => { Say(t); ShowProject(); }); };
        DockPanel.SetDock(_fit, Dock.Right); head.Children.Add(_fit);
        var ts = new StackPanel { Margin = new Thickness(0, 0, 20, 0) };
        ts.Children.Add(_title); ts.Children.Add(_sub);
        head.Children.Add(ts);
        DockPanel.SetDock(head, Dock.Top);
        right.Children.Add(head);
        _notesBox.Child = _notes;
        System.Windows.Automation.AutomationProperties.SetAutomationId(_notes, "verejtjet");
        var main = new StackPanel(); main.Children.Add(_notesBox); main.Children.Add(_cards);
        right.Children.Add(new ScrollViewer { Content = main, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FocusVisualStyle = null });
        Grid.SetColumn(right, 1);
        g.Children.Add(right);
        return g;
    }

    /// <summary>Butoni i gjerë i shtyllës majtas: ikona, teksti dhe shpjegimi i shkurtër.</summary>
    /// <param name="thin">Një rresht i vetëm; shpjegimi del kur mausi rri mbi të. Kështu të gjitha mjetet duken pa lëvizur shtyllën.</param>
    static Button Wide(string icon, string text, string note, Action go, bool thin = false)
    {
        var sp = new DockPanel();   // teksti merr gjerësinë që mbetet (edhe kur del shiriti i lëvizjes) dhe kalon në rresht tjetër
        var img = new Image { Source = Icons.Get(icon, 32), Width = thin ? 20 : 26, Height = thin ? 20 : 26, Margin = thin ? new Thickness(3, 0, 13, 0) : new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(img, Dock.Left); sp.Children.Add(img);
        var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        t.Children.Add(new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Ui.B(Ui.Ink), TextWrapping = TextWrapping.Wrap });
        if (!thin) t.Children.Add(new TextBlock { Text = note, FontSize = 11, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap });
        sp.Children.Add(t);
        var b = new Button
        {
            Content = sp, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = thin ? new Thickness(10, 5, 8, 6) : new Thickness(10, 8, 8, 8), Margin = new Thickness(0, 0, 0, thin ? 6 : 8), ToolTip = thin ? note : null,
            Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), Cursor = Cursors.Hand,
        };
        b.Click += (_, _) => go();
        return b;
    }

    void Sources()
    {
        _sources.Children.Add(Ui.T("NISJA E PROJEKTIT", 11, true, Ui.Sub, new Thickness(4, 0, 0, 8)));
        var fresh = Wide(Icons.Plan, "Projekt i ri bosh", "Akset dhe katet, pastaj vizato strukturën nga fillimi", () => FromNothing());
        System.Windows.Automation.AutomationProperties.SetAutomationId(fresh, "projektIRi"); _sources.Children.Add(fresh);
        _sources.Children.Add(Wide(Icons.Plan, "Si një objekt i mëparshëm…", "Akset, katet dhe rregullat nga një .vaeku", FromAnother));
        _sources.Children.Add(Ui.T("NGA NJË MODEL QË EKZISTON", 11, true, Ui.Sub, new Thickness(4, 8, 0, 8)));
        _sources.Children.Add(Wide(Icons.Midas, "Merr nga MIDAS-i i hapur", "Nyjet, elementet, seksionet dhe forcat me API", FromMidas));
        _sources.Children.Add(Wide(Icons.Import, "Merr nga Revit-i i hapur", "Modeli dhe armimi me MCP, si te Claude", FromRevitOrLinks));
        _sources.Children.Add(Wide(Icons.Import, "Revit…", "Skedari vk_cad.json", OpenRevit, thin: true));
        _sources.Children.Add(Wide(Icons.Import, "Revit + MIDAS…", "Gjeometria nga Revit, forcat nga MIDAS", OpenBoth, thin: true));
        _sources.Children.Add(Wide(Icons.Import, "Dosja raw e MIDAS-it…", "Të dhënat e marra më parë (NODE.json…)", OpenRaw, thin: true));
        var demo = Wide(Icons.Info, "Projekt demo  ▾", "Për ta provuar pa projekt", () => { }, thin: true);
        demo.Click += (_, _) =>
        {
            var m = new ContextMenu { PlacementTarget = demo, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            foreach (var (k, n) in Session.Demos)
            {
                var i = new MenuItem { Header = n };
                i.Click += (_, _) => OpenDemo(k);
                m.Items.Add(i);
            }
            m.IsOpen = true;
        };
        _sources.Children.Add(demo);
        _tools.Children.Add(Ui.T("MJETET", 11, true, Ui.Sub, new Thickness(4, 12, 0, 8)));
        var links = Wide(Icons.Links, "Lidhjet: MIDAS, Revit, Claude", "Çelësi i MIDAS-it, Revit me MCP, Claude ose ChatGPT direkt me programin", () => LinksWindow.Show(this), thin: true);
        System.Windows.Automation.AutomationProperties.SetAutomationId(links, "lidhjet"); _tools.Children.Add(links);
        _tools.Children.Add(Wide(Icons.Library, "Biblioteka e armimit", $"{Vk.Core.Library.LibCatalog.All.Count} modele stafash dhe hekurash: ku, si vendosen, si llogariten", () => LibraryWindow.Show(), thin: true));
        _tools.Children.Add(Wide(Icons.Rules, "Rregullat konstruktive", $"{Vk.Core.Rules.RuleBook.All.Count} rregulla EC2/EC8 dhe të studios; vlerat i ndryshon vetë", () => RulesWindow.Show(), thin: true));
    }

    void FillRecents()
    {
        _recents.Children.Clear();
        var list = Recents.Load();
        if (list.Count == 0) { _recents.Children.Add(Ui.T("Ende asnjë.", 12, false, Ui.Grey, new Thickness(18, 0, 0, 0))); return; }
        foreach (var r in list) _recents.Children.Add(RecentRow(r, 18, list));
    }

    Button RecentRow(RecentProject r, double left, List<RecentProject> list)
    {
        var sp = new StackPanel(); string name = r.Title;
        sp.Children.Add(Ui.T(name, 12, true, r.Exists ? Ui.Ink : Ui.Grey));
        // burimi vetëm kur nuk është vetë titulli; dosja kur dy projekte kanë të njëjtin emër
        var sub = new[] { r.Source == name ? "" : r.Source, list.Count(x => x.Title == name) > 1 ? r.Folder : "", r.Exists ? $"{r.At:dd.MM.yyyy HH:mm}" : "skedari nuk gjendet më" };
        sp.Children.Add(Ui.T(string.Join(" · ", sub.Where(x => x.Length > 0)), 11, false, Ui.Sub));
        var b = new Button
        {
            Content = sp, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(left, 5, 10, 5), Background = Brushes.Transparent,
            BorderThickness = new Thickness(0), Cursor = Cursors.Hand, IsEnabled = r.Exists, ToolTip = r.Where,
        };
        b.Click += (_, _) => OpenRecent(r);
        return b;
    }

    /// <summary>Pa projekt të hapur, projektet e fundit janë në mes: te kolona majtas dalin nën fund të dritares.</summary>
    void ShowRecents()
    {
        var list = Recents.Load();
        if (list.Count == 0) return;
        var s = new StackPanel { Width = 560, Margin = new Thickness(10, 0, 0, 0) };
        s.Children.Add(Ui.T("PROJEKTET E FUNDIT", 11, true, Ui.Sub, new Thickness(0, 6, 0, 4)));
        foreach (var r in list)
        {
            var row = RecentRow(r, 14, list); row.Padding = new Thickness(14, 9, 14, 9);
            s.Children.Add(new Border { Child = row, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 0, 6) });
        }
        _cards.Children.Add(s);
    }

    void Lights()
    {
        var (cl, cad) = (ClaudeBridge.Light(), Output.Link());
        Shell.SetLights(_lights, new Shell.Light[]
        {
            new(cl.On, cl.Text, cl.Tip, true), new(cad.On, cad.Text, cad.Tip, true),
            new(Session.FromMidas, "MIDAS", Session.MidasTip), new(Session.FromRevit, "Revit", Session.RevitTip),
        });
    }

    /// <summary>Titulli dhe kartat e projektit të ngarkuar (ose ftesa për të hapur një).</summary>
    void ShowProject()
    {
        _cards.Children.Clear();
        ShowTitle();
        var p = Session.Project;
        ShowNotes(p is null ? Array.Empty<string>() : Session.Warnings);
        _all.Visibility = _info.Visibility = _fit.Visibility = p is null ? Visibility.Collapsed : Visibility.Visible;
        _recentsBox.Visibility = _all.Visibility;   // pa projekt të hapur dalin vetëm në mes (ShowRecents)
        if (p is null)
        {
            _title.Text = "Hap një projekt për të filluar";
            _sub.Text = "Majtas: nis një projekt bosh dhe vizatoje vetë, merr modelin nga MIDAS-i ose Revit-i, ose provo një projekt demo. Projekti i ruajtur (.vaeku) hapet me Skedari → Hap, ose tërhiqe këtu.";
            ShowRecents();
            return;
        }
        _title.Text = ProjectDoc.Heading;
        _sub.Text = string.Join("  ·  ", new[]
        {
            p.Info.Location, $"{p.Levels.Count} nivele", $"{p.Elements.Count} elemente", $"{Vk.Core.Rules.ConcreteClass.All(p)}, {p.Info.Steel}",
            Session.Rules.Class == Vk.Core.Rules.Ductility.DCH ? "DCH" : "DCM", Session.DocFile ?? (Session.Working ? "ende pa skedar: Skedari → Ruaj" : Session.Folder),
        }.Where(x => !string.IsNullOrEmpty(x)));
        // një kartë për çdo dritare: plani, pastaj komponentët (kolonat, trarët, muret, kafazi, soletat, themeli, shkallët …)
        var counts = ComponentKinds.Counts(p, Session.Rules, Session.Checks);
        if (SheetKinds.Plans.Has(p)) _cards.Children.Add(Card(SheetKinds.Plans.Name, SheetKinds.Plans.Codes, SheetKinds.Plans.Icon, Components.Plan, new[] { SheetKinds.Plans }, false, null));
        foreach (var k in ComponentKinds.All)
            if (k.Has(p)) _cards.Children.Add(Card(k.Title, k.Codes, k.Icon, k.Key, k.Sheets, k.Shared, counts.GetValueOrDefault(k.Key), Unloaded(p, k)));
        _cards.Children.Add(Card("Detajet konstruktive", "K-D", Icons.Detail, Components.Details, new[] { SheetKinds.Details }, false, null));
    }

    void ShowNotes(IReadOnlyList<string> all)
    {
        const int few = 3;
        _notes.Children.Clear();
        _notesBox.Visibility = all.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (all.Count == 0) { _allNotes = false; return; }
        _notes.Children.Add(Ui.T($"⚠ {all.Count} vërejtje për modelin", 13, true, Ui.Ink, new Thickness(0, 0, 0, 4)));
        foreach (var w in all.Take(_allNotes ? all.Count : few))
        {
            var t = w.StartsWith(Vk.Core.Pipeline.Warn) ? w[Vk.Core.Pipeline.Warn.Length..] : w;
            _notes.Children.Add(new TextBlock { Text = char.ToUpper(t[0]) + t[1..], TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = Ui.B(Ui.Ink), Margin = new Thickness(0, 2, 0, 2) });
        }
        if (all.Count <= few) return;
        var more = Ui.Flat(_allNotes ? "Shfaq më pak" : $"Shfaqi të gjitha ({all.Count})");
        more.HorizontalAlignment = HorizontalAlignment.Left; more.Margin = new Thickness(0, 6, 0, 0);
        System.Windows.Automation.AutomationProperties.SetAutomationId(more, "verejtjet_te_gjitha");
        more.Click += (_, _) => { _allNotes = !_allNotes; ShowNotes(Session.Warnings); };
        _notes.Children.Add(more);
    }

    /// <param name="shared">Fletët ndahen me një dritare tjetër (K-M: muret, kafazi, bazamenti): eksporti merr vetëm të këtij lloji.</param>
    UIElement Card(string name, string codes, string icon, string comp, SheetKind[] kinds, bool shared, (int Ok, int Fail, int None)? n, bool unloaded = false)
    {
        var body = new DockPanel { Width = 268, Height = 132 };
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        head.Children.Add(new Image { Source = Icons.Get(icon, 32), Width = 30, Height = 30, Margin = new Thickness(0, 0, 10, 0) });
        var t = new StackPanel();
        t.Children.Add(Ui.T(name, 14, true));
        t.Children.Add(Ui.T("Fletët " + codes, 11, false, Ui.Sub));
        head.Children.Add(t);
        DockPanel.SetDock(head, Dock.Top);
        body.Children.Add(head);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-4, 0, 0, 0) };
        var open = Ui.Flat(comp == Components.Plan ? "Hap planin" : comp == Components.Details ? "Hap bibliotekën" : "Hap armimin", outlineRed: true);
        System.Windows.Automation.AutomationProperties.SetAutomationId(open, "hap_" + comp);
        open.Click += (_, _) => Shell.Open(comp);
        btns.Children.Add(open);
        var exp = Ui.Flat("Eksporto  ▾");
        exp.Click += (_, _) => OutMenu(exp, kinds, !shared || Session.Project is not { } live ? null
            : Components.List(live, Session.Rules, comp, Session.Checks).Select(i => i.Owner).Distinct().ToList(), comp);
        btns.Children.Add(exp);
        DockPanel.SetDock(btns, Dock.Bottom);
        body.Children.Add(btns);

        var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; st.Children.Add(comp == Components.Details ? Ui.T(DetailsLine(), 12, false, Ui.Sub) : CheckLine(n));
        if (unloaded) { var u = Ui.T("armim minimal, pa forca nga analiza", 11.5, false, Ui.Orange, new Thickness(0, 4, 0, 0)); u.ToolTip = "Modeli nuk ka ende rezultate nga MIDAS: hekuri është minimumi i EC2/EC8 dhe i rregullave të tua."; st.Children.Add(u); }
        body.Children.Add(st);
        return new Border
        {
            Child = body, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(10, 0, 4, 14),
        };
    }

    static string DetailsLine() { int n = Session.SheetOpt.Pages.Count(x => !x.IsDig), all = Vk.Core.Details.DetailCatalog.All.Count; return n == 0 ? $"{all} detaje me përmasat e projektit" : $"{all} detaje · {n} {(n == 1 ? "faqe e bërë" : "faqe të bëra")}"; }

    /// <summary>Kolonat, trarët ose muret pa asnjë forcë nga analiza: "kalojnë" do të thotë vetëm armimi minimal.</summary>
    static bool Unloaded(Vk.Core.VkProject p, ComponentKind k) => k.Cats.Length > 0 && k.Cats.All(c => c is Vk.Core.Cat.Column or Vk.Core.Cat.Beam or Vk.Core.Cat.Wall)
        && p.Elements.Where(e => k.Cats.Contains(e.Cat)).All(e => e.Req is null && !Vk.Core.Rules.WallStrength.Known(p, e));

    /// <summary>"● 96 kalojnë ● 3 nuk kalojnë ● 1 pa armim", nga kontrolli i projektit.</summary>
    static UIElement CheckLine((int Ok, int Fail, int None)? c0)
    {
        var w = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        var ch = c0.GetValueOrDefault();
        void D(Color c, int n, string s)
        {
            if (n == 0) return;
            w.Children.Add(Ui.Dot(c, 8));
            w.Children.Add(Ui.T($"{n} {s}", 12, false, Ui.Ink, new Thickness(5, 0, 12, 0)));
        }
        D(Ui.Green, ch.Ok, "kalojnë");
        D(Ui.Red, ch.Fail, "nuk kalojnë");
        D(Ui.Grey, ch.None, "pa armim");
        if (w.Children.Count == 0) w.Children.Add(Ui.T(c0 is null ? "Një plan për çdo kat, 1:100" : "Kontrollet janë në fletë", 12, false, Ui.Sub));
        return w;
    }

    // ================================================================= daljet

    /// <param name="comp">Dritarja e kartës; null = i gjithë projekti (për tabelat në Excel).</param>
    void OutMenu(Button at, SheetKind[] kinds, List<string>? marks = null, string? comp = null)
    {
        if (_busy || kinds.Length == 0) return; if (comp == Components.Details && Session.SheetOpt.Pages.All(x => x.IsDig)) { Say("Ende asnjë fletë K-D: hap bibliotekën dhe tërhiq detajet, ose shto një fletë gati."); return; }
        var m = new ContextMenu { PlacementTarget = at, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        void I(string h, string? tip, Func<Task<string>> go, ItemsControl? to = null)
        {
            var i = new MenuItem { Header = h, ToolTip = tip };
            i.Click += async (_, _) => await Run("EKSPORTI", "duke ndërtuar fletët…", go);
            (to ?? m).Items.Add(i);
        }
        I("DWG…", "Elementet në përmasa reale, prerjet në shkallë; një layout për çdo fletë.", () => Output.AskFile(this, kinds, marks, "dwg", Say));
        I("DXF…", "Si DWG, për programet që lexojnë DXF.", () => Output.AskFile(this, kinds, marks, "dxf", Say));
        I("PDF…", "Një faqe për çdo fletë, në madhësinë e letrës.", () => Output.AskFile(this, kinds, marks, "pdf", Say));
        if (comp != Components.Plan)
            I("Excel: tabelat e hekurit dhe të betonit…", "Pozicionet me skica, gjatësitë dhe peshat; betoni dhe kallëpi për çdo element e kat; përmbledhja, hekuri sipas diametrit, prerja 12 m dhe kontrolli.", () => ExcelOut.Ask(this, comp, Say));
        if (comp is null && marks is null)
        {
            var rep = new MenuItem { Header = "Raporti teknik (Word)…", ToolTip = "Të dhënat, ngarkesat, analiza modale, zhvendosjet, dimensionimi, sasitë dhe planet, nga i njëjti model si fletët." }; rep.Click += (_, _) => { if (!_busy) ReportWindow.Ask(this); }; m.Items.Add(rep);
        }
        if (marks is null && (kinds.Contains(SheetKinds.Columns) || kinds.Contains(SheetKinds.Beams)))
        {
            var op = new MenuItem { Header = "Për oponencë (vetëm tipikët)", ToolTip = "Kolonat dhe trarët: një përfaqësues për çdo prerje, ai me më shumë hekur; pjesa tjetër e projektit e plotë. Lista e fletëve tregon cilat marka mbulon secili." };
            foreach (var x in new[] { "dwg", "dxf", "pdf" }) I(x.ToUpperInvariant() + "…", null, () => Output.AskFile(this, kinds, marks, x, Say, true), op);
            I("Vizato në AutoCAD-in e hapur", null, () => Output.ToCad(kinds, marks, false, true), op);
            m.Items.Add(op);
        }
        m.Items.Add(new Separator());
        I("Vizato në AutoCAD-in e hapur", "Me dëshirë: fletët shkojnë direkt në vizatimin aktiv, kur AutoCAD-i ka pluginun VaekuCad.", () => Output.ToCad(kinds, marks, false));
        I("Vizato në AutoCAD-in e hapur, me layout për çdo fletë", null, () => Output.ToCad(kinds, marks, true));
        m.IsOpen = true;
    }

    void Say(string s) => _status.Text = s;

    /// <summary>Një punë e gjatë: shiriti lëviz, butonat pushojnë, rezultati (ose gabimi) del poshtë.</summary>
    async Task<bool> Run(string what, string busy, Func<Task<string>> work)
    {
        if (_busy) return false;
        _busy = true; _bar.Visibility = Visibility.Visible; _sources.IsEnabled = _recents.IsEnabled = _cards.IsEnabled = _all.IsEnabled = false;
        Say(busy);
        try { Say(await work()); return true; }
        catch (Exception ex)
        {
            VkLog.Write(what, ex);
            Say($"GABIM: {ex.GetBaseException().Message} (detajet te {VkLog.PathText})");
            return false;
        }
        finally
        {
            _busy = false; _bar.Visibility = Visibility.Collapsed;
            _sources.IsEnabled = _recents.IsEnabled = _cards.IsEnabled = _all.IsEnabled = true;
            if (_closeWhenDone) { _closeWhenDone = false; _ = Dispatcher.BeginInvoke(Close, DispatcherPriority.Background); }
        }
    }

    // ================================================================= hapja

    string? PickRevit()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = "Eksporti nga Revit", Filter = "VAEKU vk_cad (*.json)|*.json" };
        return d.ShowDialog(this) == true ? d.FileName : null;
    }

    string? PickMidas()
    {
        var set = VkSettings.Load();
        var d = new Microsoft.Win32.OpenFolderDialog { Title = "Dosja raw e MIDAS-it (me NODE.json dhe ELEM.json)" };
        if ((set.MidasRaw ?? VkSettings.DefaultRaw) is { } raw && Directory.Exists(raw)) d.InitialDirectory = raw;
        if (d.ShowDialog(this) != true) return null;
        if (File.Exists(Path.Combine(d.FolderName, "NODE.json"))) return d.FolderName;
        Say($"Te {d.FolderName} nuk ka NODE.json: zgjidh dosjen raw të MIDAS-it.");
        return null;
    }

    /// <summary>Projekt i ri nga fillimi: hapet menjëherë te hapi 1, ku shkruhen hapësirat e akseve dhe katet.</summary>
    public void FromNothing(string? like = null) => LeaveThen(async () => await NewCore(like));

    void FromAnother()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = "Si një objekt i mëparshëm: akset, katet dhe rregullat e tij", InitialDirectory = Folder(), Filter = "Projekt i VAEKU struct (*.vaeku)|*.vaeku" };
        if (d.ShowDialog(this) == true) FromNothing(d.FileName);
    }

    /// <summary>Kartat "Nisja e projektit" te hapi 1 i planit.</summary>
    public void StartFrom(string what) { if (_busy) Note("Programi është duke punuar: provo sërish pas pak."); else if (what == "revit") OpenRevit(); else if (what == "vaeku") FromAnother(); else FromNothing(); }

    internal async Task<bool> NewCore(string? like = null, bool open = true)
    {
        bool ok = await Run("PROJEKT I RI", "duke krijuar projektin…", () => Task.Run(() => { ProjectDoc.New(like); return like is null ? "Projekt i ri bosh: shkruaj hapësirat e akseve dhe katet." : $"Projekt i ri me akset, katet dhe rregullat nga {Path.GetFileName(like)}."; }));
        ShowProject(); Lights(); if (ok && open) PlanWindow.ShowAxes(); return ok;
    }

    void OpenRevit() { if (PickRevit() is { } r) Open(r, null); }
    void OpenBoth() { if (PickRevit() is { } r && PickMidas() is { } m) Open(r, m); }
    void OpenRaw() { if (PickMidas() is { } m) Open(null, m); }

    /// <summary>Hap projektin drejt nga burimi, në sfond (projekti i hapur mbyllet më parë, me pyetjen e ruajtjes).</summary>
    public void Open(string? revit, string? midas) => LeaveThen(async () => await OpenCore(revit, midas));

    async Task<bool> OpenCore(string? revit, string? midas)
    {
        if ((revit is not null && !File.Exists(revit)) || (midas is not null && !Directory.Exists(midas))) { Say($"Nuk gjendet: {revit ?? midas}"); return false; }
        bool ok = await Run("HAPJA", "duke ngarkuar dhe armuar projektin…", () => Task.Run(() =>
        {
            ProjectDoc.Link(revit, midas);
            return Summary();
        }));
        AfterOpen(ok);
        return ok;
    }

    /// <summary>Tabelat e sapomarra nga MIDAS-i si projekt i ri, ende pa skedar.</summary>
    async Task<bool> MidasCore(string raw, List<string> notes)
    {
        bool ok = await Run("HAPJA", "duke ngarkuar dhe armuar projektin…", () => Task.Run(() => { ProjectDoc.Midas(raw, notes); return Summary(); }));
        AfterOpen(ok);
        return ok;
    }

    public void OpenDemo(string kind) => LeaveThen(async () => await DemoCore(kind));

    internal async Task<bool> DemoCore(string kind)
    {
        bool ok = await Run("DEMO", "duke ndërtuar projektin demo…", () => Task.Run(() => { ProjectDoc.Demo(kind); return Summary(); }));
        ShowProject(); Lights();
        return ok;
    }

    static string Summary()
    {
        var c = Session.Checks;
        return $"Gati: {c.Count(x => x.Status == Status.Ok)} elemente kalojnë, {c.Count(x => x.Status == Status.Fail)} nuk kalojnë, {c.Count(x => x.Status == Status.NoRebar)} pa armim.";
    }

    /// <summary>
    /// Modeli nga MIDAS-i i hapur (API) → Dokumentet\VAEKU\MIDAS\raw, si VKMIDAS. Pa çelës, ose kur MIDAS-i nuk e pranon, hapet "Lidhjet".
    /// </summary>
    public void FromMidas()
    {
        if (!_busy && IntoOpen("MIDAS-i") is { } into) PullMidas(into);
    }

    /// <param name="into">Te projekti i hapur (ndryshimet mbeten); përndryshe projekt i ri.</param>
    void PullMidas(bool into) => (into ? Shell.CloseThen : (Action<Action>)LeaveThen)(async () =>
    {
        var raw = VkSettings.Load().MidasRaw ?? VkSettings.DefaultRaw;
        bool links = false; var notes = new List<string>();
        bool got = await Run("MIDAS", "duke marrë modelin nga MIDAS-i…", async () =>
        {
            if (await Task.Run(() => MidasLink.Find(out _)) is null) { links = true; return "Mungon çelësi i MIDAS-it: ngjite te \"Lidhjet\"."; }
            try { var t = await Links.PullMidas(raw); notes = t.Where(x => x.StartsWith(Pipeline.Warn)).ToList(); return $"U morën {string.Join(", ", t)}."; }
            catch (MidasSource.RefusedException ex) { VkLog.Write("MIDAS", ex); links = true; return ex.Message; }
        });
        if (links) { LinksWindow.Show(this); return; }
        if (got) await (into ? UpdateCore(null, raw, notes) : MidasCore(raw, notes));
    });

    /// <summary>Modeli dhe armimi nga Revit-i i hapur, me serverin MCP të zgjedhur te "Lidhjet".</summary>
    public void FromRevit(bool withForces)
    {
        if (!_busy && IntoOpen("Revit-i") is { } into) PullRevit(into, withForces);
    }

    void FromRevitOrLinks() { if (Links.RevitServer() is null) LinksWindow.Show(this); else FromRevit(false); }

    void PullRevit(bool into, bool withForces) => (into ? Shell.CloseThen : (Action<Action>)LeaveThen)(async () =>
    {
        string? path = null; var raw = Links.Raw;
        await Run("REVIT", "duke marrë modelin nga Revit-i (mund të zgjasë disa minuta)…", async () =>
        {
            var r = await Links.PullRevit(); path = r.Path; return r.Text;
        });
        var forces = withForces && File.Exists(Path.Combine(raw, "NODE.json")) ? raw : null;
        if (path is not null) await (into ? UpdateCore(path, forces) : OpenCore(path, forces));
    });

    // ================================================================= Claude

    /// <summary>Programi pret përgjigjen e përdoruesit te një dialog (ruaj si, po/jo): Claude nuk punon ndërkohë.</summary>
    internal bool Dialog => System.Windows.Interop.ComponentDispatcher.IsThreadModal;
    internal bool Busy => _busy;

    /// <summary>
    /// Një kërkesë e Claude-it që ndryshon projektin ose shkruan skedar: me shiritin e punës, si klikimi i përdoruesit. Refuzohet kur ka
    /// ndryshime të paruajtura, që puna e përdoruesit të mos humbasë. <paramref name="load"/> = hap projekt tjetër (dritaret mbyllen).
    /// </summary>
    internal async Task<JsonObject> FromClaude(string what, string busy, Func<JsonObject> work, bool load)
    {
        if (Dialog) return McpProtocol.Text("Te VAEKU struct është i hapur një dialog që pret përgjigjen e përdoruesit.", true);
        if (_busy) return McpProtocol.Text("VAEKU struct është duke punuar. Provo sërish pas pak.", true);
        if (ClaudeBridge.Unsaved() is { } u) return McpProtocol.Text($"Nuk u bë: {u}. Përdoruesi duhet t'i ruajë ose t'i hedhë poshtë më parë.", true);
        if (load) { var closed = new TaskCompletionSource(); Shell.CloseThen(closed.SetResult); await closed.Task; }
        JsonObject? res = null; var was = Session.Project;
        bool ok = await Run("CLAUDE " + what, "Claude " + busy, async () =>
        {
            res = await Task.Run(work);
            var t = res["content"]?[0]?["text"]?.GetValue<string>() ?? "";
            return $"Claude ({what}): {t.Split('\n')[0]}";
        });
        AfterOpen(load && !ReferenceEquals(was, Session.Project)); ComponentWindow.RefreshAll(); DetailsWindow.RefreshAll();
        return res ?? McpProtocol.Text($"GABIM në {what}: {_status.Text}", !ok);
    }
}
