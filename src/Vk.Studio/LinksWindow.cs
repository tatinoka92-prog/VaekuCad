using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core.Mcp;
using Vk.Core.Sources;

namespace Vk.Studio;

using Ui = Vk.Ui.Ui;

/// <summary>
/// "Lidhjet": MIDAS (çelësi i API-së, që ndryshohet këtu), Revit (serveri MCP), Claude, ChatGPT dhe AutoCAD, secila me dritën e vet,
/// provën dhe hapat që mungojnë. Çelësi i ngjitur ruhet i shifruar dhe nuk shfaqet asnjëherë.
/// </summary>
sealed class LinksWindow : Window
{
    static LinksWindow? _one;
    readonly MainWindow _main;
    readonly Card _midas, _revit, _claude, _gpt, _cad;
    readonly PasswordBox _key = new() { MinWidth = 300, Padding = new Thickness(6, 5, 6, 5), VerticalContentAlignment = VerticalAlignment.Center };
    readonly TextBox _url = new() { MinWidth = 300, Padding = new Thickness(6, 5, 6, 5) };
    readonly ComboBox _server = new() { MinWidth = 300, Padding = new Thickness(6, 4, 6, 4) };
    readonly CheckBox _forces = new() { Content = "Bashkë me forcat nga tabelat e MIDAS-it që janë marrë më parë", FontSize = 12, Margin = new Thickness(0, 8, 0, 0) };
    readonly Button _forget;
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    List<McpEntry> _servers = new();
    bool _busy, _filling;

    public static LinksWindow? Current => _one;

    public static LinksWindow Show(MainWindow main)
    {
        if (_one is null) { _one = new LinksWindow(main); ((Window)_one).Show(); }
        else { if (_one.WindowState == WindowState.Minimized) _one.WindowState = WindowState.Normal; _one.Activate(); _one.Fill(); }
        return _one;
    }

    /// <summary>Një lidhje: drita, emri, gjendja, fushat dhe butonat.</summary>
    sealed class Card
    {
        readonly System.Windows.Shapes.Ellipse _dot = Ui.Dot(Ui.Grey, 11);
        public readonly TextBlock State = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(Ui.Ink), Margin = new Thickness(0, 6, 0, 0) };
        public readonly TextBlock Result = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed };
        public readonly StackPanel Body = new();
        public readonly WrapPanel Buttons = new() { Margin = new Thickness(-4, 10, 0, 0) };
        public readonly Border Root;

        public Card(string id, string title, string what)
        {
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(_dot);
            head.Children.Add(Ui.T(title, 15, true, Ui.Ink, new Thickness(9, 0, 0, 0)));
            head.Children.Add(Ui.T(what, 12, false, Ui.Sub, new Thickness(10, 2, 0, 0)));
            var sp = new StackPanel();
            foreach (var e in new UIElement[] { head, State, Body, Buttons, Result }) sp.Children.Add(e);
            AutomationProperties.SetAutomationId(State, id + "_gjendja"); AutomationProperties.SetAutomationId(Result, id + "_rezultati");
            Root = new Border { Child = sp, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(18, 14, 18, 14), Margin = new Thickness(0, 0, 0, 12) };
        }

        public void Set(Color c, string state) { _dot.Fill = Ui.B(c); State.Text = state; }
        public void Say(bool? ok, string s)
        {
            Result.Visibility = s.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            Result.Text = (ok is true ? "✓ " : ok is false ? "✗ " : "") + s; Result.Foreground = Ui.B(ok is true ? Color.FromRgb(20, 110, 50) : ok is false ? Ui.Red : Ui.Sub);
        }
        public Button Add(string id, string text, Action go, bool primary = false)
        {
            var b = Ui.Flat(text, primary); b.Margin = new Thickness(4, 0, 4, 4); b.Click += (_, _) => go();
            AutomationProperties.SetAutomationId(b, id); Buttons.Children.Add(b); return b;
        }
        public void Field(string id, string label, Control box)
        {
            var g = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var l = Ui.T(label, 12, false, Ui.Sub); l.Width = 110; g.Children.Add(l); g.Children.Add(box);
            box.FontSize = 12.5; AutomationProperties.SetAutomationId(box, id); AutomationProperties.SetName(box, label); Body.Children.Add(g);
        }
    }

    LinksWindow(MainWindow main)
    {
        _main = main; Owner = main;
        Title = "Lidhjet";
        Width = 760; Height = Math.Min(900, SystemParameters.WorkArea.Height * 0.92); MinWidth = 620; MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = false;
        Background = Ui.B(Ui.Paper); FontFamily = new FontFamily("Segoe UI");
        Ui.Theme(this);

        _midas = new Card("midas", "MIDAS Gen NX", "modeli dhe forcat me API");
        _midas.Field("midas_celesi", "Çelësi i ri", _key);
        _midas.Field("midas_adresa", "Adresa", _url);
        _midas.Add("midas_ruaj", "Ruaj dhe provo", SaveMidas, true);
        _midas.Add("midas_provo", "Provo lidhjen", () => Work(_midas, "duke pyetur MIDAS-in…", TestMidas));
        _midas.Add("midas_merr", "Merr modelin", () => { Close(); _main.FromMidas(); });
        _forget = _midas.Add("midas_hiq", "Hiq çelësin e ruajtur", () => { MidasLink.Forget(); Fill(); _midas.Say(null, "Çelësi i ruajtur këtu u fshi."); });

        _revit = new Card("revit", "Revit", "modeli dhe armimi me MCP");
        _revit.Field("revit_serveri", "Serveri", _server);
        _revit.Body.Children.Add(_forces); AutomationProperties.SetAutomationId(_forces, "revit_forcat");
        _revit.Add("revit_merr", "Merr modelin nga Revit-i i hapur", FromRevit, true);
        _revit.Add("revit_provo", "Provo lidhjen", () => Work(_revit, "duke nisur serverin…", async () =>
            Links.RevitServer() is not { } e ? (false, Links.NoRevit) : await Task.Run(() => RevitMcp.TestAsync(e)) is var r ? (r.Ok, r.Text) : default));

        _claude = new Card("claude", "Claude", "punon direkt me programin e hapur");
        Client(_claude, "claude", Links.Client.Claude);
        _gpt = new Card("gpt", "ChatGPT", "nëpërmjet Codex-it në këtë kompjuter");
        Client(_gpt, "gpt", Links.Client.ChatGpt);
        _cad = new Card("autocad", "AutoCAD", "me dëshirë: fletët direkt në vizatim");

        _url.LostFocus += (_, _) => { if (!_filling) SaveUrl(); };
        _server.SelectionChanged += (_, _) =>
        {
            if (_filling || _server.SelectedIndex < 0 || _server.SelectedIndex >= _servers.Count) return;
            var set = VkSettings.Load(); set.RevitServer = _servers[_server.SelectedIndex].Name; set.Save(); _revit.Say(null, "");
        };

        var all = new StackPanel { Margin = new Thickness(18, 16, 18, 8) };
        all.Children.Add(Ui.T("Lidhjet", 20, true));
        all.Children.Add(new TextBlock { Text = "Jeshile = punon tani. Portokalli = mungon një hap. Gri = e palidhur.", FontSize = 12, Foreground = Ui.B(Ui.Sub), Margin = new Thickness(0, 2, 0, 12) });
        foreach (var c in new[] { _midas, _revit, _claude, _gpt, _cad }) all.Children.Add(c.Root);
        Content = new ScrollViewer { Content = all, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); };
        _timer.Tick += (_, _) => Lights();
        Loaded += (_, _) => { Fill(); _timer.Start(); };
        Closed += (_, _) => { _timer.Stop(); _one = null; };
    }

    void Client(Card card, string id, Links.Client c)
    {
        void Do(Func<Links.Client, (bool, string)> f) => Work(card, "", async () => await Task.Run(() => f(c)));
        card.Add(id + "_lidh", "Lidh", () => Do(Links.Connect), true);
        card.Add(id + "_shkeput", "Shkëput", () => Do(Links.Disconnect));
    }

    /// <summary>Një punë e kartës: butonat pushojnë, rezultati del poshtë tyre.</summary>
    async void Work(Card card, string busy, Func<Task<(bool Ok, string Text)>> go)
    {
        if (_busy) return;
        _busy = true; foreach (var c in new[] { _midas, _revit, _claude, _gpt }) c.Buttons.IsEnabled = false;
        card.Say(null, busy);
        try { var (ok, text) = await go(); card.Say(ok, text); }
        catch (Exception ex) { VkLog.Write("LIDHJET", ex); card.Say(false, ex.GetBaseException().Message); }
        finally { _busy = false; foreach (var c in new[] { _midas, _revit, _claude, _gpt }) c.Buttons.IsEnabled = true; Fill(); }
    }

    // ================================================================= gjendja

    void Fill()
    {
        _filling = true;
        try
        {
            var set = VkSettings.Load();
            _url.Text = set.MidasUrl ?? MidasSource.DefaultBase;
            _servers = Links.RevitServers();
            _server.ItemsSource = _servers.Select(e => e.ToString()).ToList();
            _server.SelectedIndex = Links.RevitServer() is { } cur ? _servers.FindIndex(e => e.Name == cur.Name && e.Command == cur.Command) : -1;
            _server.IsEnabled = _servers.Count > 0;
            var raw = Links.Raw;
            bool has = File.Exists(Path.Combine(raw, "NODE.json"));
            _forces.IsEnabled = has; if (!has) _forces.IsChecked = false;
            _forces.ToolTip = has ? raw : "Ende asnjë tabelë: merr më parë modelin nga MIDAS-i.";
            _forget.Visibility = MidasLink.HasOwn ? Visibility.Visible : Visibility.Collapsed;
        }
        finally { _filling = false; }
        Lights();
    }

    void Lights()
    {
        var key = MidasKey();
        _midas.Set(Session.MidasRaw is not null ? Ui.Green : key.Length > 0 ? Ui.Orange : Ui.Grey,
            (key.Length > 0 ? $"Çelësi: {key}." : "Pa çelës. Te MIDAS-i i hapur: Apps → API Settings → Connect, kopjo MAPI-Key dhe ngjite këtu.") +
            (Session.MidasRaw is { } r ? Session.Working ? "\nProjekti i hapur i ka brenda tabelat e MIDAS-it." : $"\nProjekti i hapur ka të dhënat nga {r}." : ""));
        _revit.Set(Session.RevitJson is not null ? Ui.Green : _servers.Count > 0 && _server.SelectedIndex >= 0 ? Ui.Orange : Ui.Grey,
            Session.RevitJson is { } j ? Session.Working ? "Projekti i hapur e ka brenda modelin e Revit-it." : $"Projekti i hapur erdhi nga {j}." : _servers.Count == 0 ? Links.NoRevit
            : _server.SelectedIndex < 0 ? "Zgjidh serverin e Revit-it." : "Përdor serverin që ke te Claude. Revit-i duhet i hapur me modelin, dhe moduli vk_cadexport te skriptet\\moduli.");
        var on = ClaudeBridge.Presence.Clients(DateTime.UtcNow);
        Ai(_claude, Links.Client.Claude, on.Where(c => !c.Contains("ChatGPT")).ToList(), "Claude Desktop");
        Ai(_gpt, Links.Client.ChatGpt, on.Where(c => c.Contains("ChatGPT")).ToList(), "ChatGPT / Codex");
        _cad.Set(Output.CadUp ? Ui.Green : Ui.Grey, Output.Link().Tip);
    }

    /// <summary>Nga vjen çelësi (pa vlerën). Kërkimi në disk bëhet vetëm te <see cref="Fill"/>, jo çdo 2 s.</summary>
    string MidasKey() { if (!_filling && _keyAt.AddSeconds(20) > DateTime.UtcNow) return _keyFrom; _keyAt = DateTime.UtcNow; return _keyFrom = MidasLink.Find(out var where) is null ? "" : where; }
    DateTime _keyAt; string _keyFrom = "";

    static void Ai(Card card, Links.Client c, List<string> on, string name)
    {
        bool reg = Links.Registered(c);
        card.Set(on.Count > 0 ? Ui.Green : reg ? Ui.Orange : Ui.Grey,
            on.Count > 0 ? $"I lidhur tani: {string.Join(", ", on)}.{(ClaudeBridge.Presence.LastCall is { } l ? $" Kërkesa e fundit: {l.Tool}, {l.At.ToLocalTime():HH:mm}." : "")}"
            : reg ? $"VAEKU struct është te {name}, por {name} nuk është i hapur ose nuk është rinisur pas lidhjes. Mbylle plotësisht (edhe nga ikona pranë orës) dhe hape sërish."
            : c == Links.Client.Claude ? "Pas lidhjes i thua Claude-it, p.sh.: \"Kontrollo kolonat dhe trego fletën e K1\". Ai sheh projektin e hapur, ndryshon hekurin ose planin dhe ti e shikon direkt këtu."
            : "ChatGPT lidhet me programet e kompjuterit vetëm nga Codex-i (aplikacioni ose komanda codex), jo nga faqja chatgpt.com. Kjo lidhje ende nuk është provuar me aplikacionin e vërtetë.");
        card.Buttons.Children[1].Visibility = reg ? Visibility.Visible : Visibility.Collapsed;
    }

    // ================================================================= MIDAS

    bool SaveUrl()
    {
        if (MidasSource.CleanUrl(_url.Text, out var bad) is not { } url) { _midas.Say(false, bad); return false; }
        var set = VkSettings.Load(); var keep = url == MidasSource.DefaultBase ? null : url;
        if (set.MidasUrl != keep) { set.MidasUrl = keep; set.Save(); }
        return true;
    }

    async Task<(bool, string)> TestMidas()
    {
        if (!SaveUrl()) return (false, _midas.Result.Text.TrimStart('✗', ' '));
        var key = await Task.Run(() => MidasLink.Find(out _));
        if (key is null) return (false, "Pa çelës: ngjite te \"Çelësi i ri\" dhe shtyp \"Ruaj dhe provo\".");
        var l = await MidasSource.PingAsync(key, VkSettings.Load().MidasUrl);
        return (l.State == MidasSource.LinkState.Ok, l.Text);
    }

    /// <summary>Çelësi i ri provohet para se të ruhet: një çelës që MIDAS-i nuk e pranon nuk e zëvendëson atë që punon.</summary>
    void SaveMidas() => Work(_midas, "duke provuar çelësin…", async () =>
    {
        if (_key.Password.Length == 0) return (false, "Ngjit më parë çelësin (MAPI-Key) te \"Çelësi i ri\".");
        if (MidasSource.CleanKey(_key.Password) is not { } key) return (false, "Kjo nuk duket si MAPI-Key: kopjoje përsëri nga MIDAS-i (Apps → API Settings).");
        if (!SaveUrl()) return (false, _midas.Result.Text.TrimStart('✗', ' '));
        var l = await MidasSource.PingAsync(key, VkSettings.Load().MidasUrl);
        if (l.State == MidasSource.LinkState.BadKey) return (false, l.Text + " Çelësi i ri nuk u ruajt.");
        MidasLink.SaveKey(key); _key.Clear(); _keyAt = default;
        return l.State == MidasSource.LinkState.Ok ? (true, "Çelësi u ruajt i shifruar. " + l.Text) : (false, "Çelësi u ruajt, por: " + l.Text);
    });

    // ================================================================= Revit

    void FromRevit() { bool forces = _forces.IsChecked == true; if (Links.RevitServer() is null) { _revit.Say(false, Links.NoRevit); return; } Close(); _main.FromRevit(forces); }

    // ================================================================= prova

    internal string Text(string card) => card switch { "midas" => _midas.State.Text, "revit" => _revit.State.Text, "claude" => _claude.State.Text, "gpt" => _gpt.State.Text, _ => _cad.State.Text };
}
