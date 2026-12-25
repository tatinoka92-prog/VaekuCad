using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Vk.Core.Edit;

namespace Vk.Studio;

using Ui = Vk.Ui.Ui;

/// <summary>Punët e paruajtura që mbetën nga një mbyllje e papritur: rikupero njërën, hidhe poshtë, ose lëri për më vonë.</summary>
sealed class RecoveryWindow : Window
{
    readonly StackPanel _list = new();
    WorkFolder? _picked;

    /// <summary>Puna e zgjedhur për rikuperim; null = më vonë.</summary>
    public static WorkFolder? Ask(Window owner, IReadOnlyList<WorkFolder> lost)
    {
        var w = new RecoveryWindow(lost) { Owner = owner };
        w.ShowDialog();
        return w._picked;
    }

    internal RecoveryWindow(IReadOnlyList<WorkFolder> lost)
    {
        Title = "Rikuperimi i punës";
        Width = 640; SizeToContent = SizeToContent.Height; MaxHeight = Math.Min(640, SystemParameters.WorkArea.Height * 0.9); ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = false;
        Background = Ui.B(Ui.Paper); FontFamily = new FontFamily("Segoe UI");
        Ui.Theme(this);

        var root = new DockPanel { Margin = new Thickness(18, 14, 18, 16) };
        var head = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        head.Children.Add(Ui.T("Ka punë të paruajtura", 16, true));
        head.Children.Add(new TextBlock
        {
            Text = "Programi u mbyll papritur para se këto ndryshime të ruheshin. Skedari yt është siç e ruajte herën e fundit; rikuperimi hap ndryshimet e mëvonshme dhe i ruan vetëm kur e thua ti.",
            FontSize = 12, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0),
        });
        DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);
        var later = Ui.Flat("Më vonë"); later.IsCancel = true; later.HorizontalAlignment = HorizontalAlignment.Right; later.Margin = new Thickness(0, 10, 0, 0);
        AutomationProperties.SetAutomationId(later, "rikupero_me_vone");
        DockPanel.SetDock(later, Dock.Bottom); root.Children.Add(later);
        root.Children.Add(new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        foreach (var w in lost) _list.Children.Add(Row(w));
        Content = root;
    }

    Border Row(WorkFolder w)
    {
        var s = w.State;
        var t = new StackPanel();
        t.Children.Add(new TextBlock { Text = s.File is { } f ? Path.GetFileName(f) : s.Name.Length > 0 ? s.Name : "Projekt pa emër", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Ui.B(Ui.Ink), TextWrapping = TextWrapping.Wrap });
        t.Children.Add(new TextBlock { Text = $"{s.At.ToLocalTime():dd.MM.yyyy HH:mm} · {What(w)}", FontSize = 12, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        t.Children.Add(new TextBlock { Text = s.File ?? s.LinkRevit ?? s.LinkMidas ?? (s.Demo is not null ? "projekt demo, ende pa skedar" : "ende pa skedar"), FontSize = 11, Foreground = Ui.B(Ui.Grey), TextWrapping = TextWrapping.Wrap });
        var ok = Ui.Flat("Rikupero", primary: true); var no = Ui.Flat("Hidh poshtë");
        ok.VerticalAlignment = no.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetAutomationId(ok, "rikupero"); AutomationProperties.SetAutomationId(no, "hidh_poshte");
        var g = new DockPanel();
        DockPanel.SetDock(no, Dock.Right); DockPanel.SetDock(ok, Dock.Right); g.Children.Add(no); g.Children.Add(ok); g.Children.Add(t);
        var b = new Border { Child = g, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 10, 10, 10), Margin = new Thickness(0, 0, 0, 8) };
        ok.Click += (_, _) => { _picked = w; Close(); };
        no.Click += (_, _) =>
        {
            if (MessageBox.Show(this, "Këto ndryshime fshihen përgjithmonë. Të hidhen poshtë?", "VAEKU", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            try { w.Delete(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { VkLog.Write("RIKUPERIMI", ex); MessageBox.Show(this, "Nuk u fshi: " + ex.Message, "VAEKU", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            _list.Children.Remove(b);
            if (_list.Children.Count == 0) Close();
        };
        return b;
    }

    static string What(WorkFolder w)
    {
        var l = new List<string>();
        if (!w.State.Linked && w.Dirty) l.Add("ndryshime që nuk janë te skedari");
        if (w.State.Plan is { } p) l.Add($"plani i strukturave ({p.File.Steps().Count} ndryshime)");
        if (w.State.Panel is { } r) l.Add($"hekuri i {r.Title}");
        return string.Join(", ", l);
    }
}
