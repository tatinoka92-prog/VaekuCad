using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Vk.Core.Report;

namespace Vk.Ui;

/// <summary>
/// Raporti teknik në Word: majtas kapitujt (cilët dalin, çfarë u mungon), djathtas ato pak të dhëna që i di vetëm projektuesi. Gjithçka tjetër vjen
/// nga modeli, kontrolli dhe analiza. Të dhënat ruhen me projektin (vk_raporti.json).
/// </summary>
public sealed class ReportWindow : Window
{
    readonly ReportInput _in = Session.Report; readonly Dictionary<string, TextBox> _box = new(); readonly StackPanel _list = new(); readonly TextBlock _say = Ui.T("", 12, false, Ui.Sub); readonly Button _go = Ui.Flat("Ruaj në Word…", primary: true); bool _busy;

    public static void Ask(Window? owner)
    {
        if (Session.Project is null) return; var w = new ReportWindow(); if (owner is not null) w.Owner = owner; else w.WindowStartupLocation = WindowStartupLocation.CenterScreen; w.ShowDialog();
    }

    ReportWindow()
    {
        Title = "Raporti teknik"; Width = 860; Height = 640; MinWidth = 700; MinHeight = 480; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.B(Ui.Paper); ShowInTaskbar = false; FontFamily = new FontFamily("Segoe UI"); Ui.Theme(this);
        var root = new DockPanel { Margin = new Thickness(18, 14, 18, 14) }; var head = Ui.T("Numrat vijnë nga modeli, kontrolli dhe analiza. Këtu plotëson vetëm ato që i di projektuesi; çfarë lihet bosh del me shenjë te raporti.", 12, false, Ui.Sub, new Thickness(0, 0, 0, 12)); head.TextWrapping = TextWrapping.Wrap; DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);

        var foot = new DockPanel { Margin = new Thickness(0, 12, 0, 0) }; var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; var close = Ui.Flat("Mbyll"); close.IsCancel = true; close.Click += (_, _) => Close();
        Id(_go, "raporti_ruaj"); _go.Click += async (_, _) => await Save(); btns.Children.Add(close); btns.Children.Add(_go); DockPanel.SetDock(btns, Dock.Right); foot.Children.Add(btns); _say.TextWrapping = TextWrapping.Wrap; _say.VerticalAlignment = VerticalAlignment.Center; _say.Margin = new Thickness(0, 0, 12, 0); foot.Children.Add(_say); DockPanel.SetDock(foot, Dock.Bottom); root.Children.Add(foot);

        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.Children.Add(new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 14, 0) });
        var fields = new StackPanel(); fields.Children.Add(Ui.T("Të dhënat e projektuesit", 13, true, null, new Thickness(0, 0, 0, 8)));
        foreach (var (key, name, hint) in ReportInput.Fields)
        {
            fields.Children.Add(Ui.T(Docx.Plain(name), 12, false, Ui.Ink, new Thickness(0, 0, 0, 2))); var tb = new TextBox { Text = _in[key], FontSize = 12.5, Padding = new Thickness(4, 3, 4, 3), BorderBrush = Ui.B(Ui.Line), ToolTip = hint, TextWrapping = TextWrapping.Wrap, MinHeight = 27 };
            if (key == "shtresat") { tb.AcceptsReturn = true; tb.MinHeight = 56; }
            Id(tb, "raporti_" + key, Docx.Plain(name)); tb.LostFocus += (_, _) => Fill(); fields.Children.Add(tb); fields.Children.Add(Ui.T(hint, 11, false, Ui.Sub, new Thickness(0, 1, 0, 9))); _box[key] = tb;
        }
        var right = new ScrollViewer { Content = fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 8, 0) }; Grid.SetColumn(right, 1); g.Children.Add(right); root.Children.Add(g); Content = root; Fill(); Closing += (_, e) => { if (_busy) e.Cancel = true; else Keep(); };
    }

    static void Id(DependencyObject o, string id, string? name = null) { AutomationProperties.SetAutomationId(o, id); if (name is not null) AutomationProperties.SetName(o, name); }

    /// <summary>Kapitujt me gjendjen e tyre: gati, ose çfarë mungon.</summary>
    void Fill()
    {
        foreach (var (k, b) in _box) _in[k] = b.Text; bool analysis = Session.Project?.Results is not null; _list.Children.Clear(); _list.Children.Add(Ui.T("Kapitujt", 13, true, null, new Thickness(0, 0, 0, 8)));
        foreach (var ch in ReportBuilder.Chapters)
        {
            var miss = ch.Fields.Where(f => _in[f].Length == 0).Select(f => Docx.Plain(ReportInput.Fields.First(x => x.Key == f).Name)).Select(n => char.ToLowerInvariant(n[0]) + n[1..]).ToList(); if (ch.Analysis && !analysis) miss.Insert(0, "analiza te MIDAS");
            bool off = _in.Skip.Contains(ch.No); var col = new StackPanel(); col.Children.Add(Ui.T(char.IsDigit(ch.No[0]) ? $"{ch.No}  {ch.Title}" : ch.Title, 12.5, false, off ? Ui.Sub : Ui.Ink)); if (!off && miss.Count > 0) { var t = Ui.T("mungon: " + string.Join(", ", miss), 11, false, Ui.Red); t.TextWrapping = TextWrapping.Wrap; col.Children.Add(t); }
            var cb = new CheckBox { IsChecked = !off, Content = col, Margin = new Thickness(0, 0, 0, 7), VerticalContentAlignment = VerticalAlignment.Top }; Id(cb, "raporti_kap_" + ch.No, ch.Title); string no = ch.No; cb.Click += (_, _) => { if (cb.IsChecked == true) _in.Skip.Remove(no); else if (!_in.Skip.Contains(no)) _in.Skip.Add(no); Fill(); }; _list.Children.Add(cb);
        }
    }

    /// <summary>Të dhënat shkojnë te projekti vetëm kur ndryshuan: hapja e dritares nuk e bën projektin "të paruajtur".</summary>
    void Keep() { foreach (var (k, b) in _box) _in[k] = b.Text; Session.SaveReport(); }

    async Task Save()
    {
        if (_busy) return; Keep(); var dlg = new Microsoft.Win32.SaveFileDialog { Title = "Ruaj raportin teknik", Filter = ReportOut.Filter, AddExtension = true, FileName = ReportOut.FileName(), InitialDirectory = Session.OutFolder is { } f && Directory.Exists(f) ? f : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
        if (dlg.ShowDialog(this) != true) return; _busy = true; _go.IsEnabled = false; try { _say.Text = await ReportOut.ToFile(dlg.FileName, s => Dispatcher.BeginInvoke(() => _say.Text = $"po shkruhet: {s}…")); } finally { _busy = false; _go.IsEnabled = true; }
    }
}

/// <summary>Raporti teknik si skedar Word, njësoj nga dritarja, nga Claude dhe nga prova.</summary>
public static class ReportOut
{
    public const string Filter = "Word: raporti teknik (*.docx)|*.docx";
    public static string FileName() => $"VAEKU_Raporti_teknik_{DateTime.Now:yyyyMMdd}";
    public static Task<string> ToFile(string path, Action<string>? step = null) => Task.Run(() => Write(path, step));

    public static string Write(string path, Action<string>? step = null)
    {
        if (Session.Project is not { } p) return "Ngarko më parë projektin.";
        try
        {
            var log = new List<string>(); ReportDoc d; lock (Session.Gate) d = ReportBuilder.Build(p, Session.Rules, Session.Checks, Session.Report, log, step); step?.Invoke("figurat"); Docx.Save(d, path, SheetImage.Png); foreach (var l in log) VkLog.Write("Raporti", null, l);
            int miss = d.Chapters.Sum(c => c.Missing.Count()); return $"U ruajt raporti teknik: {path} ({d.Chapters.Count} kapituj, {d.Chapters.Sum(c => c.Blocks.OfType<Figure>().Count())} figura).{(miss > 0 ? $" Mbeten {miss} pika për t'u plotësuar, të shënuara me të verdhë." : "")}{(log.Count > 0 ? " KUJDES: " + log[0] : "")}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return $"Skedari nuk u ruajt ({ex.Message}). Nëse është i hapur në Word, mbylle dhe provo sërish."; }
    }
}
