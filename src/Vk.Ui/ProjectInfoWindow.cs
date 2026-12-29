using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Vk.Core.Rules;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Të dhënat e projektit për tabelën e fletës: objekti, investitori, vendndodhja, faza, projektuesi, kontrolloi, data. Vendosen
/// një herë (vk_projekti.json) dhe dalin në të gjitha fletët; fusha e zbrazur kthehet te vlera e modelit.
/// </summary>
public sealed class ProjectInfoWindow : Window
{
    readonly Dictionary<string, Func<string>> _read = new();
    readonly TextBlock _note = new() { FontSize = 11, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };

    /// <summary>Hap dialogun; true = u ruajtën të dhëna të reja.</summary>
    public static bool Ask(Window? owner)
    {
        if (Session.Project is null) return false;
        var w = new ProjectInfoWindow();
        if (owner is not null) w.Owner = owner; else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return w.ShowDialog() == true;
    }

    ProjectInfoWindow()
    {
        Title = "Të dhënat e projektit";
        Width = 520; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Ui.B(Ui.Paper); ShowInTaskbar = false;
        FontFamily = new FontFamily("Segoe UI");
        Ui.Theme(this);

        var root = new StackPanel { Margin = new Thickness(18, 14, 18, 16) };
        root.Children.Add(Ui.T("Tabela e fletës", 16, true));
        root.Children.Add(new TextBlock
        {
            Text = "Vendosen një herë dhe dalin në të gjitha fletët. Fusha e zbrazur merr sërish vlerën e modelit.",
            FontSize = 12, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 12),
        });
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var model = Session.Source!.Info;
        foreach (var (name, label, get, _, of) in ProjectFile.Fields)
        {
            int row = g.RowDefinitions.Count;
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var lb = Ui.T(label, 12, false, Ui.Ink, new Thickness(0, 5, 0, 0));
            lb.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetRow(lb, row); g.Children.Add(lb);
            string v = get(Session.Info) ?? of(model);
            Control box;
            if (name == "phase")
            {
                var cb = new ComboBox { IsEditable = true, ItemsSource = ProjectFile.Phases, Text = v, FontSize = 12.5 };
                _read[name] = () => cb.Text;
                box = cb;
            }
            else
            {
                var tb = new TextBox { Text = v, FontSize = 12.5, Padding = new Thickness(4, 3, 4, 3), BorderBrush = Ui.B(Ui.Line) };
                if (name == "object") { tb.AcceptsReturn = true; tb.TextWrapping = TextWrapping.Wrap; tb.MinHeight = 48; }
                _read[name] = () => tb.Text.Replace("\r\n", "\n");
                box = tb;
            }
            box.Margin = new Thickness(0, 0, 0, 8);
            System.Windows.Automation.AutomationProperties.SetAutomationId(box, "projekti_" + name);
            System.Windows.Automation.AutomationProperties.SetName(box, label);
            Grid.SetRow(box, row); Grid.SetColumn(box, 1); g.Children.Add(box);
        }
        root.Children.Add(g);
        root.Children.Add(new TextBlock
        {
            Text = $"Betoni {ConcreteClass.All(Session.Project!)} dhe çeliku {Session.Project.Info.Steel} vijnë nga {(Session.Rules.Concrete is null ? "modeli" : "rregullat")}; ndryshohen te \"Rregullat konstruktive\".",
            FontSize = 11, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0),
        });
        _note.Text = Session.InfoPath is null ? "Projekti demo: të dhënat vlejnë vetëm derisa programi të mbyllet." : Session.Working ? "Ruhen me projektin." : $"Ruhen te {Session.InfoPath}.";
        root.Children.Add(_note);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var cancel = Ui.Flat("Anulo"); cancel.IsCancel = true;
        var ok = Ui.Flat("Ruaj", primary: true); ok.IsDefault = true;
        System.Windows.Automation.AutomationProperties.SetAutomationId(ok, "projekti_ruaj");
        ok.Click += (_, _) => Save();
        btns.Children.Add(cancel); btns.Children.Add(ok);
        root.Children.Add(btns);
        Content = root;
    }

    void Save()
    {
        var f = new ProjectFile();
        var model = Session.Source!.Info;
        foreach (var (name, _, _, set, of) in ProjectFile.Fields)
        {
            string v = _read[name]().Trim();
            // e njëjta me modelin ose bosh: nuk ruhet, që ndryshimi në Revit të kalojë te fletët
            set(f, v.Length == 0 || v == of(model).Replace("\r\n", "\n") ? null : v);
        }
        try { Session.SaveInfo(f); DialogResult = true; }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            VkLog.Write("vk_projekti.json", ex);
            _note.Text = $"Nuk u ruajt: {ex.Message}"; _note.Foreground = Ui.B(Ui.Red);
        }
    }
}
