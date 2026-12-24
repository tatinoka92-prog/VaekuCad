using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// "Design → AutoCAD": zgjedhja e elementeve që vizatohen (Urimi: "të zgjedh unë cila duhet ose të gjitha"). Shenja te
/// "Të gjitha" = vizatohen të gjitha fletët (si më parë); përndryshe vetëm fletët e elementeve të shënuar, në vendin e tyre
/// në model space, pa prekur të tjerat.
/// </summary>
public sealed class DesignPickWindow : Window
{
    /// <summary>Një rresht për çdo pronar fletësh: tipi (K1), ose kati te soletat, ku disa elemente ndajnë të njëjtat fletë.</summary>
    readonly List<(ComponentItem Item, CheckBox Box)> _rows = new();
    readonly CheckBox _all = new() { Content = "Të gjitha", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6), IsThreeState = true };
    readonly CheckBox _layouts = new() { Content = "Krijo layout për çdo fletë", Margin = new Thickness(0, 8, 0, 0) };
    readonly TextBlock _count = Ui.T("", 11, false, Ui.Sub, new Thickness(0, 6, 0, 0));
    bool _sync;

    /// <summary>Markat e zgjedhura; null = të gjitha.</summary>
    public List<string>? Marks { get; private set; }
    public bool Layouts => _layouts.IsChecked == true;

    /// <param name="export">Eksporti në skedar (DWG / DXF / PDF): pa layout-et, me tekstin e eksportit.</param>
    public DesignPickWindow(IReadOnlyList<ComponentItem> items, string kind, ComponentItem? current, bool layouts, bool export = false)
    {
        var kd = ComponentKinds.Get(kind);
        bool col = kind == Components.Columns;
        // soletat e një kati (dhe muret e bazamentit) dalin në të njëjtat fletë: një rresht për të gjitha
        var byOwner = items.Where(i => i.Status != Status.NoRebar).GroupBy(i => i.Owner, StringComparer.OrdinalIgnoreCase).ToList();
        Title = export ? "Cilat fletë eksportohen?" : "Design → AutoCAD";
        Width = 420; Height = 560; MinWidth = 340; MinHeight = 320;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Ui.B(Ui.Paper);
        ShowInTaskbar = false;
        Ui.Theme(this);
        _layouts.IsChecked = layouts;

        var root = new DockPanel { Margin = new Thickness(14) };
        var head = new StackPanel();
        head.Children.Add(Ui.T($"{kd.Title}: cilat fletë {(export ? "eksportohen" : "vizatohen në AutoCAD")}?", 15, true));
        if (export) _layouts.Visibility = Visibility.Collapsed;
        head.Children.Add(new TextBlock
        {
            Text = kind switch
            {
                Components.Columns => "Kolonat e vogla (pak kate) ndajnë një fletë K-K: del fleta e plotë.",
                Components.Walls or Components.Cores => "Një mur i kafazit ose i një grupi vizaton të gjitha fletët e grupit të tij.",
                Components.Slabs => "Çdo kat ka fletët e veta: rrjeta e poshtme dhe e sipërme, X dhe Y.",
                Components.Beams => "Dy trarë të shkurtër mund të jenë në një fletë: del fleta e plotë.",
                _ => $"Fletët {kd.Codes}.",
            } + (export ? "" : " Fletët që nuk zgjidhen mbeten siç janë në vizatim."),
            TextWrapping = TextWrapping.Wrap, FontSize = 11, Foreground = Ui.B(Ui.Sub), Margin = new Thickness(0, 4, 0, 10),
        });
        var quick = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        Button Q(string s, Func<ComponentItem, bool> f)
        {
            var b = Ui.Flat(s);
            b.Padding = new Thickness(8, 2, 8, 2); b.FontSize = 11;
            b.Click += (_, _) => { foreach (var (it, bx) in _rows) bx.IsChecked = f(it); Sync(); };
            return b;
        }
        quick.Children.Add(Q("Asnjë", _ => false));
        quick.Children.Add(Q("Ato që kalojnë", i => i.Status == Status.Ok));
        // oponenca: një përfaqësues për çdo prerje (Urimi: "kolonat dhe trarët vetëm tipikë")
        if (kd.Sheets.FirstOrDefault(k => k == SheetKinds.Columns || k == SheetKinds.Beams) is { } sk && Session.Project is { } prj)
        {
            HashSet<string>? typ = null;
            var tb = Q("Vetëm tipikët", i => (typ ??= Typical.Marks(sk, prj, Session.Rules)) is not { } t || t.Contains(i.Owner));
            tb.ToolTip = "Për oponencë: nga çdo prerje vetëm elementi me më shumë hekur për metër.";
            quick.Children.Add(tb);
        }
        if (current is not null) quick.Children.Add(Q($"Vetëm {(byOwner.Any(g => g.Count() > 1 && g.Key == current.Owner) ? current.Owner : current.Mark)}", i => i.Owner == current.Owner));
        head.Children.Add(quick);
        head.Children.Add(_all);
        DockPanel.SetDock(head, Dock.Top);
        root.Children.Add(head);

        var foot = new StackPanel();
        foot.Children.Add(_count);
        foot.Children.Add(_layouts);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        var cancel = Ui.Flat("Anulo");
        var ok = Ui.Flat(export ? "Eksporto…" : "Vizato në AutoCAD", primary: true);
        cancel.Click += (_, _) => { DialogResult = false; };
        ok.Click += (_, _) =>
        {
            var sel = _rows.Where(r => r.Box.IsChecked == true).Select(r => r.Item.Owner).Distinct().ToList();
            if (sel.Count == 0) { _count.Text = "Zgjidh të paktën një element."; _count.Foreground = Ui.B(Ui.Red); return; }
            // kur fletët ndahen me skeda të tjera (muret, kafazi, bazamenti te K-M), "të gjitha" = të gjitha të kësaj skede
            Marks = sel.Count == _rows.Count && !kd.Shared ? null : sel;
            DialogResult = true;
        };
        btns.Children.Add(cancel); btns.Children.Add(ok);
        foot.Children.Add(btns);
        DockPanel.SetDock(foot, Dock.Bottom);
        root.Children.Add(foot);

        var list = new StackPanel();
        string? group = null;
        foreach (var own in byOwner)
        {
            var it = own.First(); bool many = own.Count() > 1;
            var worst = own.Any(i => i.Status == Status.Fail) ? Status.Fail : it.Status;
            if (!col && !many && it.Group.Length > 0 && it.Group != own.Key && it.Group != group)
            {
                group = it.Group;
                list.Children.Add(Ui.T(group, 11, true, Ui.Sub, new Thickness(0, 6, 0, 2)));
            }
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(Ui.Dot(Ui.Of(worst), 8));
            row.Children.Add(Ui.T(" " + (many ? own.Key : it.Mark), 12, true));
            string marks = string.Join(", ", own.Select(i => i.Mark).Take(6)) + (own.Count() > 6 ? " …" : "");
            string sub = many ? $"  {marks}" : $"  {it.Section}{(it.Copies > 1 ? $" · ×{it.Copies}" : "")}";
            row.Children.Add(Ui.T(sub, 11, false, Ui.Sub));
            row.Children.Add(Ui.T("  " + (worst == Status.Fail ? "NUK KALON" : it.Verdict), 10, false, Ui.Of(worst)));
            var cb = new CheckBox { Content = row, IsChecked = true, Margin = new Thickness(group is null ? 0 : 10, 2, 0, 2), VerticalContentAlignment = VerticalAlignment.Center };
            cb.Checked += (_, _) => Sync();
            cb.Unchecked += (_, _) => Sync();
            _rows.Add((it, cb));
            list.Children.Add(cb);
        }
        var border = new Border
        {
            Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8), Child = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
        };
        root.Children.Add(border);
        Content = root;

        _all.Click += (_, _) =>
        {
            bool on = _all.IsChecked != false;
            _sync = true;
            foreach (var (_, bx) in _rows) bx.IsChecked = on;
            _sync = false;
            Sync();
        };
        Sync();
    }

    void Sync()
    {
        if (_sync) return;
        int n = _rows.Count(r => r.Box.IsChecked == true);
        _all.IsChecked = n == _rows.Count ? true : n == 0 ? false : null;
        _count.Foreground = Ui.B(Ui.Sub);
        _count.Text = n == _rows.Count ? $"Të gjitha ({n}) – fletët rivizatohen të gjitha." : $"{n} nga {_rows.Count} të zgjedhura.";
    }
}
