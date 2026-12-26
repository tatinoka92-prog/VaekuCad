using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Vk.Ui;

/// <summary>"Optimizo fletët…" te faqja e projektit: i njëjti panel si te dritaret, për të gjitha llojet njëherësh.</summary>
public sealed class SheetFitWindow : Window
{
    static SheetFitWindow? _one;
    readonly SheetFitPanel _panel;

    /// <summary>E hap (ose e sjell përpara); <paramref name="done"/> merr një fjali kur formati u vendos.</summary>
    public static void Open(Window owner, Action<string> done)
    {
        if (_one is { } w) { w.Activate(); return; }
        _one = new SheetFitWindow(owner, done); _one.Closed += (_, _) => _one = null; _one.Show();
    }

    SheetFitWindow(Window owner, Action<string> done)
    {
        Title = $"{Host.Name} – Optimizo fletët"; Owner = owner; Icon = owner.Icon; Ui.Theme(this); Width = 470; Height = Math.Min(660, SystemParameters.WorkArea.Height * 0.9); MinWidth = 400; MinHeight = 340;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.B(Ui.Paper); FontFamily = new FontFamily("Segoe UI"); ShowInTaskbar = false;
        _panel = new SheetFitPanel(new SheetFitPanel.Source
        {
            Apply = (x, t) => { Session.SetFit(x, t); done($"Të gjitha fletët: {t ?? "Auto"}. Kështu dalin te eksporti dhe te dritaret."); },
            Guard = (what, a) => { try { a(); } catch (Exception ex) { VkLog.Write(what, ex); MessageBox.Show(this, ex.GetBaseException().Message, Title); } },
        }) { Margin = new Thickness(0, 12, 0, 0) };
        Content = new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        Session.RulesChanged += Changed; Closed += (_, _) => { Session.RulesChanged -= Changed; _panel.Stop(); };
    }
    /// <summary>Tjetër projekt ose tjetër armim: provat e vjetra nuk vlejnë.</summary>
    void Changed() => Dispatcher.BeginInvoke(() => { if (Session.Project is null) Close(); else _panel.Reset(); });
}
