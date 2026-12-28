using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Paneli djathtas i skedës "Armimi" për elementet me pak fusha (shkallët …): verdikti, një kartelë për çdo grup hekurash me Ø, hapin dhe As që
/// duhet e As që ka, kontrolli live dhe shënimet.
/// </summary>
sealed class FieldBenchPanel : BenchPanel
{
    FieldBench? _b; static readonly Color Blue = Color.FromRgb(21, 101, 192), Pale = Color.FromRgb(232, 240, 251);

    public FieldBenchPanel() : base("Vlerat e programit", new EditorView { ButtonsVisible = false, Compact = true }, new StackPanel()) { }

    public void Show(FieldBench? b)
    {
        if (_b is not null) _b.Changed -= Look; _b = b; _sig = ""; if (b is not null) b.Changed += Look; Look();
    }
    string _sig = "";
    /// <summary>Lëvizja e miut mbi vizatim nuk e rindërton panelin.</summary>
    void Look() { string s = _b is { } b ? $"{b.Version}|{b.Sel}|{b.Waiting}|{b.Message}" : "-"; if (s == _sig) return; _sig = s; Queue(); }
    protected override string? Lock => _b is null ? null : "";

    protected override void Build()
    {
        if (_b is not { } b) return; var c = new ElementCheck { HasRebar = b.View.Checks.Count > 0 }; c.Lines.AddRange(b.View.Checks);
        Head(b.View.Title, b.View.Section, c, b.View.Kg > 0 ? $"hekuri {Num.F(b.View.Kg, "0")} kg" : "", ""); foreach (var g in b.Fields.GroupBy(f => f.Group)) Group(b, g.Key, g.ToList());
        Checks(b.View.Checks, "Nuk ka kontrolle për këtë element."); if (b.View.Notes.Count > 0) { var n = Card("Shënime"); foreach (var s in b.View.Notes.Distinct()) n.Children.Add(new Border { Child = Wrap(s, Ui.Sub, 11.5), Margin = new Thickness(0, 0, 0, 5) }); }
        if (b.View.Drawn.Count > 0) { var n = Card("Hekura të vizatuar me dorë"); foreach (var s in b.View.Drawn) n.Children.Add(Wrap(s, Ui.Ink, 11.5)); }
        if (b.AnyHand) Live.Children.Add(new Border { Margin = new Thickness(16, 4, 14, 12), Child = Link("Kthe të gjitha te armimi i programit", "fushaKtheGjitha", b.ResetAll) });
    }

    void Group(FieldBench b, string title, List<EditField> l)
    {
        bool sel = l.Any(f => f.Key == b.Sel); var c = Card(title.Length > 0 ? title : "Armimi", l.Any(b.Hand) ? "me dorë" : "", sel ? Blue : null); bool first = true;
        foreach (var f in l)
        {
            var box = new StackPanel(); bool on = f.Key == b.Sel, hand = b.Hand(f); string id = "fushaP_" + f.Key.Replace(' ', '_');
            // rreshti i emrit: klikimi e ndez shufrën te prerja
            var name = new DockPanel { Background = Brushes.Transparent, Cursor = Cursors.Hand }; if (hand) { var back = Link("si programi", id + "_kthe", () => b.Reset(f)); back.ToolTip = f.Auto.Length > 0 && !(b.Kind == Vk.Core.Rules.StairDesign.Kind && Vk.Core.Rules.StairDesign.Follows.ContainsKey(f.Key)) ? $"Programi: {f.Auto}" : "Kthe atë që zgjedh programi"; DockPanel.SetDock(back, Dock.Right); name.Children.Add(back); }
            var t = Ui.T(FieldBenchView.Cap(f.Key) is var cap && cap == title ? "Shufrat" : cap, 12.5, true, on ? Blue : Ui.Ink); t.ToolTip = f.Label; name.Children.Add(t); AutomationProperties.SetAutomationId(name, id); string key = f.Key; name.MouseLeftButtonDown += (_, e) => { e.Handled = true; Guard("ZGJIDH", () => b.Pick(key)); Done?.Invoke(); }; box.Children.Add(name);
            if (FieldBench.HasDia(f))
            {
                var (d, s, s2, n) = b.Read(f); box.Children.Add(Ui.Row("Diametri", Chips(b.Dias(f).Select(k => ($"Ø{k}", $"{id}_O{k}", k == d, (Action)(() => b.SetDia(f, k)))).ToArray()), null, LabelW));
                if (FieldBench.HasStep(f))
                {
                    box.Children.Add(Ui.Row("Hapi", Line(Chips(new[] { 100.0, 125, 150, 200, 250 }.Select(v => (Num.Cm5(v), $"{id}_H{v:0}", Math.Abs(v - s) < 0.5, (Action)(() => b.SetStep(f, v)))).ToArray()), Num0(id + "_hapi", s, v => b.SetStep(f, v), 46, d > 0), Unit("cm")), null, LabelW));
                    if (f.Kind == FieldKind.Stirrups) box.Children.Add(Ui.Row("Hapi në mes", Line(Num0(id + "_hapi2", s2 > 0 ? s2 : s, v => b.SetStep(f, v, true), 46, d > 0), Unit("cm")), null, LabelW));
                }
                if (FieldBench.HasCount(f)) box.Children.Add(Ui.Row("Copat", Spin(id, n, k => b.SetCount(f, k)), null, LabelW));
            }
            else if (FieldBench.HasCount(f)) box.Children.Add(Ui.Row("Copat", Spin(id, b.Read(f).N, k => b.SetCount(f, k)), null, LabelW));
            else if (f.Kind == FieldKind.Choice) box.Children.Add(Chips(f.Options.Select((o, i) => (o, $"{id}_{i}", o == b.Now(f), (Action)(() => b.SetText(f, o)))).ToArray()));
            else if (b.Cm(f) is { } cm) box.Children.Add(Ui.Row(FieldBench.Size(f).Name, Line(Btn("−", id + "_minus", false, () => b.Nudge(f, -1)), Num0(id + "_cm", cm * 10, v => b.SetCm(f, v / 10), 52), Unit(FieldBench.Size(f).Unit), Gap(Btn("+", id + "_plus", false, () => b.Nudge(f, 1)))), null, LabelW));
            if (f.Hint.Length > 0 && on) box.Children.Add(Wrap(f.Hint, Ui.Sub, 11)); if (!b.Waiting) foreach (var a in f.As) Need(box, a, f.As.Count > 1);
            c.Children.Add(new Border { Child = box, Background = on ? Ui.B(Pale) : Brushes.Transparent, CornerRadius = new CornerRadius(3), Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(-6, first ? 0 : 5, -6, 0) }); first = false;
        }
    }
    static FrameworkElement Gap(FrameworkElement e) { e.Margin = new Thickness(8, 0, 0, 3); return e; }

    /// <summary>As që duhet dhe As që ka, me shiritin e shfrytëzimit; te shkallët një rresht për çdo krah, me hekurin e tij.</summary>
    void Need(Panel to, EditNeed a, bool many)
    {
        double use = a.Have > 0 ? a.Need / a.Have : 9.99; var col = use <= 1.001 ? Ui.Green : Ui.Red; var g = new DockPanel { Margin = new Thickness(0, 4, 0, 0) }; var x = Ui.T($"duhet {a.Need:0} · ka {a.Have:0} {a.Unit}", 11.5, false, use <= 1.001 ? Ui.Sub : Ui.Red); DockPanel.SetDock(x, Dock.Right); g.Children.Add(x);
        if (many) { var w = Ui.T($"{a.Where}  {a.Text}", 11.5, false, Ui.Ink, new Thickness(0, 0, 8, 0)); w.MinWidth = 112; g.Children.Add(w); }
        var track = new Grid { Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center }; double q = Math.Clamp(use, 0.001, 1); track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(q, GridUnitType.Star) }); track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - q, GridUnitType.Star) });
        var all = new Border { Height = 7, CornerRadius = new CornerRadius(3), Background = Ui.B(Color.FromRgb(232, 232, 232)) }; Grid.SetColumnSpan(all, 2); track.Children.Add(all); track.Children.Add(new Border { Height = 7, CornerRadius = new CornerRadius(3), Background = Ui.B(col) }); g.Children.Add(track); to.Children.Add(g);
    }
}
