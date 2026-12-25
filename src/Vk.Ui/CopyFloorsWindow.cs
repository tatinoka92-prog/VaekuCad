using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// "Kopjo në kate…": elementet e zgjedhura shkojnë në katet e shënuara; kolona dhe muri marrin lartësinë e secilit kat (tregohet te rreshti).
/// </summary>
sealed class CopyFloorsWindow : Window
{
    /// <summary>Hap dritaren; true = u kopjua.</summary>
    public static bool Ask(Window owner, PlanEditor ed, string what) => new CopyFloorsWindow(ed, what) { Owner = owner }.ShowDialog() == true;

    CopyFloorsWindow(PlanEditor ed, string what)
    {
        Title = "VAEKU struct – Kopjo në kate"; Width = 460; MaxHeight = 760; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Ui.B(Ui.Paper); FontFamily = new FontFamily("Segoe UI"); ShowInTaskbar = false; Ui.Theme(this);
        var list = ed.CopyTargets(); bool up = list.Any(t => t.H > 0); double z = ed.Level.Elev;
        var boxes = new List<(CheckBox C, Level L)>(); var ok = Ui.Flat("Kopjo", primary: true); AutomationProperties.SetAutomationId(ok, "kopjo_ok");
        var note = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), Foreground = Ui.B(Ui.Sub) };

        var root = new DockPanel { Margin = new Thickness(16, 12, 16, 14) }; Content = root;
        var head = new StackPanel { Margin = new Thickness(0, 0, 0, 8) }; DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);
        head.Children.Add(Ui.T("Kopjo në kate", 18, true)); head.Children.Add(Ui.T(what, 12.5, false, Ui.Sub, new Thickness(0, 2, 0, 0)));

        var foot = new DockPanel { Margin = new Thickness(0, 10, 0, 0) }; DockPanel.SetDock(foot, Dock.Bottom); root.Children.Add(foot);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; foot.Children.Add(btns);
        var cancel = Ui.Flat("Anulo"); cancel.IsCancel = true; ok.IsDefault = true; btns.Children.Add(cancel); btns.Children.Add(ok);

        var low = new StackPanel(); DockPanel.SetDock(low, Dock.Bottom); root.Children.Add(low);
        var over = new CheckBox { Content = "zëvendëso atë që është tashmë në të njëjtin vend", Margin = new Thickness(0, 8, 0, 0), FontSize = 12 }; AutomationProperties.SetAutomationId(over, "kopjo_mbi");
        low.Children.Add(over); low.Children.Add(note);

        void Count() { int n = boxes.Count(b => b.C.IsChecked == true); ok.IsEnabled = n > 0; ok.Content = n > 0 ? $"Kopjo në {n} {(n == 1 ? "kat" : "kate")}" : "Kopjo"; }
        var quick = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) }; DockPanel.SetDock(quick, Dock.Top); root.Children.Add(quick);
        void Q(string text, string id, Func<Level, bool> pick)
        {
            var b = Ui.Flat(text); b.Padding = new Thickness(9, 2, 9, 2); b.Margin = new Thickness(0, 0, 6, 0); AutomationProperties.SetAutomationId(b, id);
            b.Click += (_, _) => { foreach (var (c, l) in boxes) if (c.IsEnabled) c.IsChecked = pick(l); Count(); }; quick.Children.Add(b);
        }
        Q("Të gjitha", "kopjo_gjitha", _ => true); Q("Ato sipër", "kopjo_siper", l => l.Elev > z); Q("Ato poshtë", "kopjo_poshte", l => l.Elev < z); Q("Asnjë", "kopjo_asnje", _ => false);

        var rows = new StackPanel();
        foreach (var (l, h, here) in list.OrderByDescending(t => t.L.Elev))
        {
            var row = new DockPanel { Margin = new Thickness(10, 4, 10, 4) };
            if (up) { var t = Ui.T(h > 0 ? $"h = {Num.F(h / 1000, "0.00")} m" : "", 12.5, true, here ? Ui.Sub : null); t.Width = 86; t.TextAlignment = TextAlignment.Right; DockPanel.SetDock(t, Dock.Right); row.Children.Add(t); }
            var e = Ui.T(Num.Level(l.Elev), 12, false, Ui.Sub); e.Width = 64; e.TextAlignment = TextAlignment.Right; DockPanel.SetDock(e, Dock.Right); row.Children.Add(e);
            var c = new CheckBox { Content = here ? l.Name + "  (këtu)" : l.Name, IsEnabled = !here, FontSize = 12.5, VerticalContentAlignment = VerticalAlignment.Center }; AutomationProperties.SetAutomationId(c, "kopjo_" + l.Name);
            c.Click += (_, _) => Count(); row.Children.Add(c); boxes.Add((c, l)); rows.Children.Add(row);
        }
        root.Children.Add(new Border { Child = new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 430 }, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4) });
        note.Text = up ? "Kolona dhe muri marrin lartësinë e katit ku shkojnë; zbritjet nga kati (p.sh. −15 cm) mbeten të njëjta." : "Trarët dhe soletat vihen në kuotën e katit, me të njëjtën zbritje.";
        ok.Click += (_, _) =>
        {
            if (ed.CopyTo(boxes.Where(b => b.C.IsChecked == true).Select(b => b.L).OrderBy(l => l.Elev).ToList(), over.IsChecked == true)) { DialogResult = true; return; }
            note.Text = ed.Message; note.Foreground = Ui.B(Ui.Red);
        };
        Count();
    }
}
