using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>"Optimizo fletët" te dritarja e armimit: butoni te shiriti i fletës hap panelin djathtas (<see cref="SheetFitPanel"/>).</summary>
public sealed partial class ComponentWindow
{
    SheetFitPanel _fit = null!; ScrollViewer _fitPane = null!, _panelPane = null!; Button _fitBtn = null!; bool _fitOn;

    UIElement FitButton()
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal }; var i = SvgIcons.Of("r-optimizo", 19, 16); i.Margin = new Thickness(0, 0, 6, 0); i.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(i); p.Children.Add(new TextBlock { Text = "Optimizo fletët", VerticalAlignment = VerticalAlignment.Center });
        _fitBtn = new Button { Content = p, Height = 24, Margin = new Thickness(16, 1, 0, 1), Padding = new Thickness(8, 0, 8, 0), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Cursor = Cursors.Hand, ToolTip = "Të gjitha fletët në A3, A2 ose A1: të voglat bashkohen, të mëdhatë ndahen ose zvogëlohen." };
        AutomationProperties.SetAutomationId(_fitBtn, "optimizo"); AutomationProperties.SetName(_fitBtn, "Optimizo fletët"); _fitBtn.Click += (_, _) => Guard("OPTIMIZO", () => { _fitOn = !_fitOn; if (_fitOn) _fit.Sync(); Layout(); Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => { if (!_closed) _sheetView.Fit(); })); }); return _fitBtn;
    }
    void FitLook() { _fitBtn.BorderBrush = Ui.B(_fitOn ? Ui.Red : Ui.Line); _fitBtn.Background = _fitOn ? Ui.B(Ui.RedSoft) : Brushes.White; }

    UIElement FitPane()
    {
        _fit = new SheetFitPanel(new SheetFitPanel.Source { Own = Own, Apply = Session.SetFit, Guard = Guard }) { Margin = new Thickness(0, 12, 0, 0) };
        return _fitPane = new ScrollViewer { Content = _fit, Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Visibility = Visibility.Collapsed };
        (string, string[]) Own() { var l = SheetKinds.Of(_kind).SelectMany(k => k.Prefixes).Select(x => x.TrimEnd('-')).Where(Mine).ToArray(); return (SheetKinds.NameOf(l[0]), l); }
        // soletat dhe themeli ndajnë të njëjtin lloj fletësh: secila skedë me prefiksin e vet
        bool Mine(string x) => _kind == Components.Slabs ? x != "K-TH" : _kind != Components.Foundations || x == "K-TH";
    }

    /// <summary>Formati i ri vlen për gjithë llojin: fleta e hapur ndërtohet prapë, pastaj vijnë numrat e saj të vërtetë.</summary>
    void FitChanged(IReadOnlyList<string> prefixes, string? target) => Dispatcher.BeginInvoke(() => Guard("OPTIMIZO", () =>
    {
        if (_closed) return; string to = target ?? "Auto", what = prefixes.Count > 3 ? "Të gjitha llojet e fletëve" : "Fletët " + string.Join(", ", prefixes); _status.Text = $"{what}: {to}. Eksporti dhe Design i marrin kështu.";
        if (_item is null || !prefixes.Contains(_item.SheetType)) return; var opt = CloneOpt(); var hand = Pending(); int ver = BenchVersion; if (_seg == Bench) { _noSheets = true; Post(Lvl.Hint, "", () => { _wCodes = null; return null; }); return; }
        Post(Lvl.Sheets, $"duke i vendosur fletët në {to}…", () => { _wCodes = null; var snap = new Snap { For = ver, Refit = true }; WHand(hand); WSheets(snap, opt); return snap; });
    }));
}
