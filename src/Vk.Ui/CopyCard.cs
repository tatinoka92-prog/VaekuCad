using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Një rresht i listës: tipi, ku ndodhet, sa elemente ka dhe prova e armimit te ai.</summary>
sealed record CopyRow(string Key, string Text, string Tip, string Note, int Count, Func<BeamTry> Try);
/// <summary>Lista "Kopjo armimin te…" e elementit të hapur. <c>Also</c> = sa elemente janë zgjedhur tashmë, <c>Chosen</c> = rreshtat e tyre.</summary>
sealed record CopyList(IReadOnlyList<CopyRow> Rows, string What, string Rest, string None, string One, string Many, int Also, IReadOnlyCollection<string> Chosen, Action<IReadOnlyList<string>> Set);

/// <summary>
/// Kartela "Kopjo armimin te…" e trarëve dhe e kolonave: shenja e provon menjëherë armimin te elementi tjetër, "Vendose te …" e vë
/// kur ruhen ndryshimet. Pas vendosjes mbetet vetëm rreshti me numrin dhe butonat për ta ndryshuar ose hequr.
/// </summary>
sealed class CopyCard : StackPanel
{
    readonly HashSet<string> _pick = new(); bool _open; Func<CopyList?> _list = () => null;

    public Action<string, Action> Guard { get; set; } = (_, a) => a();
    /// <summary>Pas një butoni, tastiera kthehet te vizatimi.</summary>
    public Action? Done { get; set; }
    /// <summary>Lista e elementit të hapur; null = nuk kopjohet.</summary>
    public Func<CopyList?> List { set { _list = value; Look(); } }
    /// <summary>Lista është e hapur.</summary>
    public bool Open { get => _open; set { if (_open == value) return; _open = value; _pick.Clear(); if (_open && _list() is { } l) _pick.UnionWith(l.Chosen); Look(); } }
    /// <summary>U hap element tjetër: lista mbyllet.</summary>
    public void Reset() { _open = false; _pick.Clear(); }

    public void Look()
    {
        // vendi i listës mbetet edhe pas rindërtimit
        double at = Children.Count > 0 && Find(this) is { } old ? old.VerticalOffset : 0; Children.Clear(); if (_list() is not { } l || !_open && l.Also == 0) return;
        var (card, c, _) = Ui.Card("Kopjo armimin te…"); card.BorderBrush = Ui.B(Color.FromRgb(21, 101, 192)); Children.Add(card); string N(int n) => $"{n} {(n == 1 ? l.One : l.Many)}";
        if (!_open)
        {
            c.Children.Add(Wrap($"Ky armim vihet edhe te {l.Also} {(l.Also == 1 ? l.One + " tjetër" : l.Many + " të tjer" + (l.One == "tra" ? "ë" : "a"))} me \"Ruaj ndryshimet\".", 11.5)); c.Children.Add(Line(Btn("Ndrysho listën", "kopjoLista", false, () => Open = true), Btn("Hiqe kopjimin", "kopjoHiq", false, () => l.Set(Array.Empty<string>())))); return;
        }
        if (l.What.Length > 0) c.Children.Add(Wrap(l.What, 11.5)); var close = Btn("Mbyll", "kopjoMbyll", false, () => Open = false);
        if (l.Rows.Count == 0) { c.Children.Add(Wrap($"{l.None} {l.Rest}".Trim(), 11.5)); c.Children.Add(Line(close)); return; }
        var list = new StackPanel(); int i = 0;
        foreach (var t in l.Rows)
        {
            i++; bool on = _pick.Contains(t.Key); var tr = on ? t.Try() : null; var x = new CheckBox { IsChecked = on, Content = t.Text, FontSize = 12.5, FontWeight = FontWeights.SemiBold, ToolTip = t.Tip }; AutomationProperties.SetAutomationId(x, $"kopjoTe{i}"); AutomationProperties.SetName(x, $"kopjo te {t.Text}");
            x.Click += (_, _) => Guard("KOPJO ARMIMIN", () => { if (x.IsChecked == true) _pick.Add(t.Key); else _pick.Remove(t.Key); Look(); }); list.Children.Add(x);
            var s = Ui.T(tr is null ? t.Note : tr.Status == Status.Ok ? "✓ kalon me këtë armim" : tr.Status == Status.NoRebar ? "pa armim" : $"✗ {tr.Why}", 11, tr is not null, tr is null ? Ui.Sub : Ui.Of(tr.Status), new Thickness(20, 0, 0, 5)); s.TextWrapping = TextWrapping.Wrap; list.Children.Add(s);
        }
        var sc = new ScrollViewer { Content = list, MaxHeight = 280, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; c.Children.Add(sc); if (at > 0) sc.ScrollToVerticalOffset(at); if (l.Rest.Length > 0) c.Children.Add(Wrap(l.Rest, 11));
        var chosen = l.Rows.Where(t => _pick.Contains(t.Key)).ToList(); int k = chosen.Sum(t => t.Count); var ok = Btn(k == 0 ? "Vendose" : $"Vendose te {N(k)}", "kopjoVendos", k > 0, () => { _open = false; l.Set(chosen.Select(t => t.Key).ToList()); Look(); }); ok.IsEnabled = k > 0 || l.Also > 0;
        var foot = Line(ok, close); foot.Margin = new Thickness(0, 6, 0, 0); c.Children.Add(foot);
    }

    static ScrollViewer? Find(DependencyObject d) { foreach (var c in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>()) if (c is ScrollViewer s) return s; else if (Find(c) is { } r) return r; return null; }
    static TextBlock Wrap(string s, double size) => new() { Text = s, TextWrapping = TextWrapping.Wrap, FontSize = size, Foreground = Ui.B(Ui.Sub), Margin = new Thickness(0, 0, 0, 4) };
    static StackPanel Line(params UIElement[] e) { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var x in e) p.Children.Add(x); return p; }
    Button Btn(string text, string id, bool on, Action go)
    {
        var x = new Button { Content = text, MinWidth = 30, Height = 24, Padding = new Thickness(7, 0, 7, 0), Margin = new Thickness(0, 0, 3, 3), FontSize = 12, Cursor = Cursors.Hand, Background = on ? Ui.B(Ui.Red) : Brushes.White, Foreground = on ? Brushes.White : Ui.B(Ui.Ink), BorderBrush = Ui.B(on ? Ui.Red : Color.FromRgb(200, 200, 200)) };
        AutomationProperties.SetAutomationId(x, id); x.Click += (_, _) => { Guard("KOPJO ARMIMIN", go); Done?.Invoke(); }; return x;
    }
}
