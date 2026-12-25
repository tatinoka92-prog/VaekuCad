using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Lidhjet analitike (rreshti 16): shtresa në ekran me nyjet, aksin analitik dhe lidhjet e ngurta; te paneli tabela e lidhjeve të elementit
/// të zgjedhur, me zhvendosjet ex, ey dhe kufirin bc/4. Modeli fizik nuk ndryshon.
/// </summary>
public sealed partial class PlanWindow
{
    void LinksRow()
    {
        var c = new CheckBox { Content = "Lidhjet analitike", IsChecked = _ed.LinksOn, Margin = new Thickness(0, 2, 12, 2), ToolTip = "Aksi analitik (blu), lidhjet e ngurta (jeshile) dhe nyjet (të kuqe) si shkojnë në analizë; vetëm në ekran" };
        AutomationProperties.SetAutomationId(c, "lidhjet"); c.Click += (_, _) => Guard("LIDHJET", () => ShowLinks(c.IsChecked == true)); _layersBox.Children.Add(c);
    }

    void ShowLinks(bool on) { _ed.LinksOn = on; if (!on) _ed.NodesOn = false; LayersRow(); RefreshRight(); _cv.InvalidateVisual(); }

    static Color LinkColor(ALink l) => !l.Ok ? Ui.Red : l.Kind switch { LinkKind.Rigid => Ui.Green, LinkKind.Free => Ui.Sub, _ => Blue };
    static string LinkText(ALink l) => l.Kind == LinkKind.Open ? "nuk lidhet" : !l.Ok ? $"{(l.Kind == LinkKind.Rigid ? "e ngurtë" : $"e {Cm(l.Real ?? l.E.Len)}")} ✗ > {Cm(l.Limit)}" : Analytic.Name(l.Kind);

    /// <summary>Tabela: elementi, ex, ey, lidhja. Te kolona ex ndjek anën b dhe ey anën h; te muri dhe trau janë X, Y të planit.</summary>
    void LinksCard(PlanEl e)
    {
        if (e.Cat is not (Cat.Column or Cat.Beam or Cat.Wall)) return;
        var f = _ed.Links(); var l = f.Of(e.Id); var ids = l.Select(x => x.Elem == e.Id ? x.Host : x.Elem).Where(x => x.Length > 0).Distinct().Count();
        var c = Card("Lidhja analitike", ids == 0 ? "" : ids == 1 ? "1 element" : $"{ids} elemente");
        if (l.Count == 0) c.Children.Add(Wrap(e.Cat == Cat.Column ? "Nyja është në mes të kolonës; asnjë element nuk lidhet te ky plan." : "Ky element nuk takon asnjë tjetër te ky plan.", Ui.Sub, 11.5));
        else
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 4) }; AutomationProperties.SetAutomationId(g, "lidhjetTabela");
            foreach (var w in new[] { new GridLength(1, GridUnitType.Star), new GridLength(54), new GridLength(54), new GridLength(116) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            void Cell(string s, int r, int k, bool bold, Color col) { var t = Ui.T(s, 12, bold, col, new Thickness(0, 2, 4, 2)); t.TextTrimming = TextTrimming.CharacterEllipsis; t.HorizontalAlignment = k is 1 or 2 ? HorizontalAlignment.Right : HorizontalAlignment.Left; if (k == 3) t.Margin = new Thickness(10, 2, 0, 2); Grid.SetRow(t, r); Grid.SetColumn(t, k); g.Children.Add(t); }
            g.RowDefinitions.Add(new RowDefinition()); foreach (var (s, k) in new[] { ("Elementi", 0), ("ex cm", 1), ("ey cm", 2), ("Lidhja", 3) }) Cell(s, 0, k, false, Ui.Sub);
            foreach (var x in l.OrderBy(x => x.Ok).ThenBy(x => x.End).Take(12))
            {
                int r = g.RowDefinitions.Count; g.RowDefinitions.Add(new RowDefinition()); bool mine = x.Elem == e.Id; string other = mine ? x.Host : x.Elem; var host = _s.Live.Elements.FirstOrDefault(q => q.Id == x.Host); var v = Analytic.Local(x, host);
                string end = mine && x.Cat != Cat.Column ? x.End switch { 0 => "nisja", 1 => "fundi", _ => "mes" } : "";
                Cell(((other.Length > 0 ? (_ed.Lv.Get(other)?.E ?? _s.Live.Elements.FirstOrDefault(q => q.Id == other)) is { } o ? _s.Name(o) : other : "—") + (end.Length > 0 ? $" · {end}" : "")).Trim(), r, 0, true, Ui.Ink);
                bool none = x.Kind is LinkKind.Free or LinkKind.Open; Cell(none ? "—" : Num.F(v.X / 10, "0.#"), r, 1, false, Ui.Ink); Cell(none ? "—" : Num.F(v.Y / 10, "0.#"), r, 2, false, Ui.Ink); Cell(LinkText(x), r, 3, true, LinkColor(x));
            }
            c.Children.Add(g); if (l.Count > 12) c.Children.Add(Ui.T($"… edhe {l.Count - 12}", 11, false, Ui.Sub));
            if (l.Any(x => !x.Ok && x.Kind != LinkKind.Open)) c.Children.Add(Wrap("Aksi i traut del mbi bc/4 nga aksi i kolonës (EC8 5.4.1.2.1): afroje traun ose zgjero kolonën.", Ui.Red, 11.5));
        }
        c.Children.Add(Wrap($"Deri {Cm(_s.Rules.AnalyticMerge)} cm aksi çohet te nyja; mbi këtë lidhje e ngurtë.", Ui.Sub, 11));
        c.Children.Add(Check("Trego lidhjet në plan", "lidhjetPlan", _ed.LinksOn, on => Guard("LIDHJET", () => ShowLinks(on))));
    }

    /// <summary>Asgjë e zgjedhur, shtresa e ndezur: përmbledhja e katit dhe lidhjet që duhen parë.</summary>
    void LinksFloor()
    {
        if (!_ed.LinksOn) return; var f = _ed.Links(); var bad = f.Links.Where(l => !l.Ok).ToList(); var c = Card("Lidhjet analitike", bad.Count == 0 ? "në rregull" : $"{bad.Count} për të parë"); c.Children.Add(Wrap(Analytic.Sum(f)));
        foreach (var l in bad.Take(20))
        {
            string N(string id) => _s.Live.Elements.FirstOrDefault(q => q.Id == id) is { } e ? _s.Name(e) : id;
            c.Children.Add(RowOf(Row2(Ui.Red, N(l.Elem) + (l.Host.Length > 0 ? $" te {N(l.Host)}" : ""), l.Host.Length > 0 ? $"{Cm(l.Real ?? l.E.Len)} > {Cm(l.Limit)} cm" : "", l.Kind == LinkKind.Open ? "nuk lidhet me asgjë" : "aksi mbi bc/4 nga aksi i kolonës", null, null, Ui.Red), false, () => GoTo(l.Elem), N(l.Elem)));
        }
        if (bad.Count > 20) c.Children.Add(Ui.T($"… edhe {bad.Count - 20}", 11, false, Ui.Sub));
        c.Children.Add(Wrap("Blu: aksi analitik · jeshile: lidhje e ngurtë · pika e kuqe: nyja · rreth bosh: skaj i lirë.", Ui.Sub, 11));
    }
}
