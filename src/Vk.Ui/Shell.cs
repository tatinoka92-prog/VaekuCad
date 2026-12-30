using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>Pjesa e përbashkët e dritareve të armimit: koka me skedat (një dritare për çdo element) dhe kalimi mes tyre.</summary>
static class Shell
{
    /// <summary>
    /// Skedat në radhë: plani, pastaj një dritare për çdo komponent (Urimi: "dritare për secilën nga këto"). Kryesoret mbeten gri
    /// kur projekti nuk i ka; të tjerat (kafazi, bazamenti, rampa, pishina) dalin vetëm kur ka.
    /// </summary>
    public static readonly (string Kind, string Label, string Title, bool Main)[] Tabs =
        new[] { (Components.Plan, "Plani", "Plani i strukturave", true) }
            .Concat(ComponentKinds.All.Select(k => (k.Key, k.Tab, k.Title, k.Key is Components.Columns or Components.Beams or Components.Walls or Components.Slabs or Components.Foundations)))
            .Append((Components.Details, "Detajet", "Biblioteka e detajeve dhe fletët K-D", true))
            .ToArray();

    static Window? _last;
    /// <summary>
    /// Dritaret e skedave sillen si një e vetme: ajo që hapet ose del përpara merr vendin, madhësinë dhe zmadhimin e asaj ku ishte përdoruesi
    /// (më parë çdo skedë hapej në mes me madhësinë e vet).
    /// </summary>
    public static void Track(Window w)
    {
        w.Activated += (_, _) => _last = w;
        w.Closed += (_, _) => { if (ReferenceEquals(_last, w)) _last = null; };
    }
    public static void Place(Window w)
    {
        if (_last is not { IsVisible: true } b || ReferenceEquals(b, w) || b.WindowState == WindowState.Minimized) return;
        var r = b.WindowState == WindowState.Maximized ? b.RestoreBounds : new Rect(b.Left, b.Top, b.ActualWidth, b.ActualHeight);
        if (r.IsEmpty || double.IsNaN(r.X) || r.Width < 300 || r.Height < 200) return;
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        if (w.WindowState == WindowState.Maximized && b.WindowState != WindowState.Maximized) w.WindowState = WindowState.Normal;
        if (w.WindowState != WindowState.Maximized) { w.Left = r.X; w.Top = r.Y; w.Width = r.Width; w.Height = r.Height; }
        w.WindowState = b.WindowState;
    }

    public static bool Has(string kind) => Has(kind, Session.Project);

    /// <summary>Projekti ka elemente të këtij lloji; <paramref name="of"/> = modeli i gjallë i planit, edhe i paruajtur.</summary>
    public static bool Has(string kind, VkProject? of) => of is { } p && (kind == Components.Details || (kind == Components.Plan ? p.Levels.Count > 0 : ComponentKinds.Find(kind)?.Has(p) == true));

    /// <summary>Hap dritaren e llojit; <paramref name="mark"/> = marka ose aksi, <paramref name="id"/> = elementi.</summary>
    public static void Open(string kind, string? mark = null, string? id = null)
    {
        if (kind == Components.Plan) PlanWindow.Show(id); else if (kind == Components.Details) DetailsWindow.Show(mark); else ComponentWindow.Show(kind, mark, id);
    }

    /// <summary>Mbyll dritaret e armimit (secila pyet për ndryshimet e veta) dhe vazhdon; "Anulo" e ndal.</summary>
    public static void CloseThen(Action then) => PlanWindow.CloseThen(() => ComponentWindow.CloseThen(() => DetailsWindow.CloseThen(then)));
    public static bool AnyOpen => PlanWindow.Current is not null || ComponentWindow.Current is not null || DetailsWindow.Current is not null;

    /// <summary>Koka: emri, skedat, dritat. <paramref name="go"/> thirret kur zgjidhet një skedë tjetër.</summary>
    public static Border Header(StackPanel tabs, StackPanel lights)
    {
        var g = new Grid { Background = Brushes.White, Height = 50 };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var logo = Ui.Logo(new Thickness(16, 0, 14, 0));
        var left = new StackPanel { Orientation = Orientation.Horizontal };
        left.Children.Add(logo);
        if (FileButton() is { } file) left.Children.Add(file);
        g.Children.Add(left);
        Grid.SetColumn(tabs, 1); g.Children.Add(tabs);
        Grid.SetColumn(lights, 2); g.Children.Add(lights);
        return new Border { Child = g, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    /// <summary>Butoni "Skedari" (Hap, Ruaj, Ruaj si …), kur programi i ka.</summary>
    public static Button? FileButton()
    {
        if (Host.FileMenu is not { } menu) return null;
        var b = new Button
        {
            Content = "Skedari  ▾", Padding = new Thickness(11, 0, 11, 0), Height = 50, Background = Brushes.Transparent, Cursor = Cursors.Hand, FontSize = 13,
            BorderThickness = new Thickness(0), Foreground = Ui.B(Ui.Ink), Margin = new Thickness(0, 0, 6, 0), ToolTip = "Hap, ruaj, ruaj si, projektet e fundit",
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(b, "skedari");
        b.Click += (_, _) => menu(b);
        return b;
    }

    /// <summary>Ctrl+N, Ctrl+O, Ctrl+Shift+S, dhe Ctrl+S kur dritarja vetë s'ka çfarë të ruajë (<paramref name="own"/> = ka).</summary>
    public static bool FileKey(Window w, KeyEventArgs e, bool own)
    {
        if (Host.FileKey is not { } go) return false;
        string? what = (e.Key, Keyboard.Modifiers) switch
        {
            (Key.N, ModifierKeys.Control) => "i ri",
            (Key.O, ModifierKeys.Control) => "hap",
            (Key.S, ModifierKeys.Control) => own ? null : "ruaj",
            (Key.S, ModifierKeys.Control | ModifierKeys.Shift) => "ruaj si",
            _ => null,
        };
        if (what is null) return false;
        e.Handled = true; go(what, w);
        return true;
    }

    /// <summary>I njëjti mesazh te shiriti poshtë i çdo dritareje të hapur.</summary>
    public static void Say(string s) { PlanWindow.Current?.Note(s); ComponentWindow.Current?.Note(s); DetailsWindow.Current?.Note(s); }

    /// <summary>Ruan ndryshimet e papërfunduara të dritareve të hapura (pa pyetur) dhe vazhdon; kur një ruajtje dështon, ndalet.</summary>
    public static void SaveThen(Action then) => PlanWindow.SaveAll(() => ComponentWindow.SaveAll(then));

    public static void FillTabs(StackPanel tabs, string current, Action<string> go, VkProject? live = null)
    {
        bool Has(string kind) => Shell.Has(kind) || live is not null && Shell.Has(kind, live);
        tabs.Children.Clear(); bool many = Tabs.Count(t => t.Main || Has(t.Kind)) > 9;   // te projektet me gjithçka skedat rrinë më ngushtë
        foreach (var (kind, label, title, main) in Tabs)
        {
            bool on = kind == current, can = on || Has(kind);
            if (!can && !main) continue;
            var b = new Button
            {
                Content = label, Tag = "skeda", Padding = new Thickness(many ? 8 : 11, 0, many ? 8 : 11, 0), Height = 50, Background = Brushes.Transparent, Cursor = can ? Cursors.Hand : Cursors.Arrow,
                BorderBrush = Ui.B(on ? Ui.Red : Colors.Transparent), BorderThickness = new Thickness(0, 0, 0, 3),
                Foreground = Ui.B(on ? Ui.Red : can ? Ui.Ink : Ui.Grey), FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, FontSize = 13,
                IsEnabled = can, ToolTip = can ? title : $"{title}: ky projekt nuk ka elemente të këtij lloji.",
            };
            ToolTipService.SetShowOnDisabled(b, true);
            System.Windows.Automation.AutomationProperties.SetAutomationId(b, "skeda_" + kind);
            b.Click += (_, _) => { if (kind != current) go(kind); };
            tabs.Children.Add(b);
        }
    }

    /// <summary>Drita e klikueshme: hap "Lidhjet" kur programi e ka atë dritare.</summary>
    public static void Clickable(StackPanel light)
    {
        if (Host.OpenLinks is not { } open) return;
        light.Cursor = Cursors.Hand; light.Background = Brushes.Transparent;
        light.MouseLeftButtonUp += (_, e) => { e.Handled = true; open(); };
    }

    public static void FillLights(StackPanel lights)
    {
        var l = new List<Light>();
        if (Host.Claude?.Invoke() is { } cl) l.Add(new(cl.On, cl.Text, cl.Tip, true));
        var link = Host.Link();
        if (link.Text.Length > 0) l.Add(new(link.On, link.Text, link.Tip, Host.Standalone));
        l.Add(new(Session.MidasRaw is not null, "MIDAS", Session.MidasTip));
        l.Add(new(Session.FromRevit, "Revit", Session.RevitTip));
        SetLights(lights, l);
    }

    /// <summary>Një dritë e lidhjes: ndezur ose jo, teksti, shpjegimi dhe a është me dëshirë (gri, jo e kuqe, kur nuk është lidhur).</summary>
    public readonly record struct Light(bool On, string Text, string Tip, bool Optional = false);

    /// <summary>Vizaton dritat vetëm kur diçka ndryshoi: thirret çdo 2 s, dhe rindërtimi do të mbyllte shpjegimin nën maus ose do ta humbte klikimin.</summary>
    public static void SetLights(StackPanel lights, IReadOnlyList<Light> now)
    {
        if (lights.Tag is IReadOnlyList<Light> was && was.SequenceEqual(now)) return;
        lights.Tag = now;
        lights.Children.Clear();
        foreach (var l in now)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0), ToolTip = l.Tip };
            p.Children.Add(Ui.Dot(l.On ? Ui.Green : l.Optional ? Ui.Grey : Ui.Red, 8));
            p.Children.Add(Ui.T(l.Text, 12, false, l.On ? Ui.Ink : Ui.Sub, new Thickness(5, 0, 0, 0)));
            Clickable(p);
            lights.Children.Add(p);
        }
    }
}
