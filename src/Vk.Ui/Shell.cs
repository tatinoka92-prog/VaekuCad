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
    /// <summary>Skedat në radhë; ato që projekti nuk i ka mbeten gri.</summary>
    public static readonly (string Kind, string Label)[] Tabs =
    {
        (Components.Plan, "Plani i strukturave"), (Components.Columns, "Kolonat"), (Components.Walls, "Muret"),
    };

    public static bool Has(string kind) => Session.Project is { } p && kind switch
    {
        Components.Columns => p.Of(Cat.Column).Any(), Components.Walls => p.Of(Cat.Wall).Any(), Components.Plan => p.Levels.Count > 0, _ => false,
    };

    /// <summary>Hap dritaren e llojit; <paramref name="mark"/> = marka ose aksi, <paramref name="id"/> = elementi.</summary>
    public static void Open(string kind, string? mark = null, string? id = null)
    {
        if (kind == Components.Plan) PlanWindow.Show(id); else ComponentWindow.Show(kind, mark);
    }

    /// <summary>Mbyll dritaret e armimit (secila pyet për ndryshimet e veta) dhe vazhdon; "Anulo" e ndal.</summary>
    public static void CloseThen(Action then) => PlanWindow.CloseThen(() => ComponentWindow.CloseThen(then));
    public static bool AnyOpen => PlanWindow.Current is not null || ComponentWindow.Current is not null;

    /// <summary>Koka: emri, skedat, dritat. <paramref name="go"/> thirret kur zgjidhet një skedë tjetër.</summary>
    public static Border Header(StackPanel tabs, StackPanel lights)
    {
        var g = new Grid { Background = Brushes.White, Height = 50 };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var logo = Ui.T(Host.Name == "AutoCAD" ? "VAEKU" : Host.Name.ToUpperInvariant(), 18, true, Ui.DarkRed, new Thickness(16, 0, 14, 0));
        g.Children.Add(logo);
        Grid.SetColumn(tabs, 1); g.Children.Add(tabs);
        Grid.SetColumn(lights, 2); g.Children.Add(lights);
        return new Border { Child = g, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    public static void FillTabs(StackPanel tabs, string current, Action<string> go)
    {
        tabs.Children.Clear();
        foreach (var (kind, label) in Tabs)
        {
            bool on = kind == current, can = on || Has(kind);
            var b = new Button
            {
                Content = label, Padding = new Thickness(13, 0, 13, 0), Height = 50, Background = Brushes.Transparent, Cursor = can ? Cursors.Hand : Cursors.Arrow,
                BorderBrush = Ui.B(on ? Ui.Red : Colors.Transparent), BorderThickness = new Thickness(0, 0, 0, 3),
                Foreground = Ui.B(on ? Ui.Red : can ? Ui.Ink : Ui.Grey), FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, FontSize = 13,
                IsEnabled = can, ToolTip = can ? null : "Ky projekt nuk ka elemente të këtij lloji.",
            };
            ToolTipService.SetShowOnDisabled(b, true);
            b.Click += (_, _) => { if (kind != current) go(kind); };
            tabs.Children.Add(b);
        }
    }

    public static void FillLights(StackPanel lights)
    {
        lights.Children.Clear();
        void L(string s, bool on, string tip, bool optional = false)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0), ToolTip = tip };
            p.Children.Add(Ui.Dot(on ? Ui.Green : optional ? Ui.Grey : Ui.Red, 8));
            p.Children.Add(Ui.T(s, 12, false, on ? Ui.Ink : Ui.Sub, new Thickness(5, 0, 0, 0)));
            lights.Children.Add(p);
        }
        var link = Host.Link();
        if (link.Text.Length > 0) L(link.Text, link.On, link.Tip, Host.Standalone);
        L("MIDAS", Session.MidasRaw is not null, Session.MidasRaw ?? "Pa të dhëna nga MIDAS");
        L("Revit", Session.RevitJson is not null, Session.RevitJson ?? "Pa vk_cad.json nga Revit");
    }
}
