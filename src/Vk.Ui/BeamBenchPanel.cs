using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Paneli djathtas i skedës "Armimi" të traut: segmenti me verdiktin, shufra e zgjedhur, stafat sipas zonave, shufrat e segmentit
/// dhe kontrolli live. Rindërtohet pas çdo ndryshimi, por jo më shpesh se sa vizaton ekrani.
/// </summary>
sealed class BeamBenchPanel : BenchPanel
{
    BeamBench? _b;

    /// <param name="fields">Vlerat kryesore të programit për gjithë traun (sipër, shtesë, poshtë, stafat).</param>
    public BeamBenchPanel(EditorView fields, UIElement reset) : base("Vlerat e programit për gjithë traun", fields, reset) { }

    public void Show(BeamBench? b)
    {
        if (_b is not null) _b.Changed -= Queue; if (_b?.Key != b?.Key) _copy.Reset(); _b = b; if (b is not null) b.Changed += Queue; Fill();
    }
    protected override string? Lock => _b?.Locked;
    protected override void Build()
    {
        if (_b is not { } b) return; Head(b); _copy.Guard = Guard; _copy.Done = Done; _copy.List = () => ReferenceEquals(_b, b) && (_copy.Open || b.Also.Count > 0) ? Copies(b) : null; Live.Children.Add(_copy); if (b.Selected is { } bar) BarCard(b, bar); if (b.Note is { } dim) NoteCard(b, dim); Stirrups(b); if (b.Selected is null) Bars(b); Checks(b.Check(b.Span).Lines, "Segmenti nuk ka armim."); Own(b);
        Fields.IsEnabled = !b.HandBars; Note.Text = b.HandBars ? "Shufrat e këtij trau i ke ndryshuar me dorë: vlerat e programit nuk i prekin më. \"Kthe shufrat\" i kthen te ato të programit." : "Këto vlera ndryshojnë armimin që bën programi vetë, në të gjitha segmentet.";
    }

    // ================================================================= kopjimi te trarët e tjerë

    readonly CopyCard _copy = new();
    /// <summary>Lista "Kopjo armimin te…" është e hapur.</summary>
    public bool Copying { get => _copy.Open; set { _copy.Guard = Guard; _copy.Done = Done; _copy.Open = value; Queue(); } }

    /// <summary>Trarët me po aq hapësira.</summary>
    static CopyList Copies(BeamBench b)
    {
        var (fit, others) = b.Targets(); int n = b.Ln.Spans.Count; var by = fit.ToDictionary(t => t.Keys[0]);
        return new CopyList(fit.Select(t => new CopyRow(t.Keys[0], $"{t.Mark}{(t.Keys.Count > 1 ? $" ×{t.Keys.Count}" : "")} · {t.Section} · L={Cm(t.Length)}", $"{t.Where}\n{t.Levels}", t.Levels + (t.SameSection ? "" : " · seksion tjetër") + (t.Hand ? " · ka armim me dorë" : ""), t.Keys.Count, () => b.TryOn(t))).ToList(), "",
            others > 0 ? $"{others} {(others == 1 ? "tra tjetër nuk e merr" : "trarë të tjerë nuk e marrin")} dot: kanë hapësira ose konsola të tjera, ose hekur nga Revit." : "", $"Asnjë tra tjetër nuk ka {n} {(n == 1 ? "hapësirë" : "hapësira")} si {b.Mark}.", "tra", "trarë",
            b.Also.Count, fit.Where(t => t.Keys.All(b.Also.Contains)).Select(t => t.Keys[0]).ToList(), keys => b.CopyTo(keys.Select(k => by[k])));
    }

    // ================================================================= koka

    void Head(BeamBench b)
    {
        Head(b.SpanMark, b.SpanText(b.Span), b.Check(b.Span), b.Steel(b.Span).PerM3, b.Sp.Req.Est ? "pa forca nga analiza: vlerësim nga ngarkesat vertikale, pa tërmet" : b.Sp.Req.Known ? "" : EditView.NoForcesText);
    }
    /// <summary>Kuota e zgjedhur: ana dhe fshirja.</summary>
    void NoteCard(BeamBench b, BeamDim n)
    {
        var c = Card("Kuotë", $"{Num.Cm5(b.LengthOf(n))} cm", Color.FromRgb(21, 101, 192)); c.Children.Add(Ui.Row("Del", Chips(("sipër", "kuotaSiper", n.Up, () => b.SetNoteSide(true)), ("poshtë", "kuotaPoshte", !n.Up, () => b.SetNoteSide(false))), null, LabelW));
        c.Children.Add(Wrap("Matet vetë: kur shufra, zona ose kolona ndryshon, shifra ndryshon me të.", Ui.Sub, 11.5)); var f = Line(Btn("Fshije", "kuotaFshi", false, () => b.DeleteNote(), "Del"), Btn("Zgjidh tjetër", "kuotaLer", false, () => b.Pick(null), "Esc")); f.Margin = new Thickness(0, 6, 0, 0); c.Children.Add(f);
    }
    // ================================================================= shufra e zgjedhur

    static string Where(BenchBar x) => x.Face switch { BarFace.Top => "sipër", BarFace.Bottom => "poshtë", _ => "anash" } + (x.Layer > 1 ? $", shtresa {x.Layer}" : "");
    void BarCard(BeamBench b, BenchBar x)
    {
        var c = Card("Shufra e zgjedhur", x.Nr.Length > 0 ? $"Nr. {x.Nr}" : "", Color.FromRgb(21, 101, 192)); int d = x.Data.Dia; var dias = BeamBenchView.Dias.Where(q => q is >= 10 and <= 25).Append(d).Distinct().OrderBy(q => q);
        c.Children.Add(Ui.Row("Diametri", Chips(dias.Select(q => ($"Ø{q}", $"shufraO{q}", q == d, (Action)(() => b.SetDia(q)))).ToArray()), null, LabelW));
        var n = Ui.T(x.Data.Count.ToString(), 13, true, null, new Thickness(8, 0, 10, 3)); n.MinWidth = 18; n.TextAlignment = TextAlignment.Center; AutomationProperties.SetAutomationId(n, "shufraCopa");
        c.Children.Add(Ui.Row("Copa", Line(Btn("−", "shufraMinus", false, () => b.SetCount(x.Data.Count - 1)), n, Btn("+", "shufraPlus", false, () => b.SetCount(x.Data.Count + 1))), null, LabelW));
        c.Children.Add(Ui.Row("Gjatësia", Line(Num0("shufraL", x.Length, v => b.SetLength(v)), Unit("cm, bashkë me kthimet")), null, LabelW));
        foreach (var (name, right, now) in new[] { ("Skaji majtas", false, x.End0), ("Skaji djathtas", true, x.End1) })
            c.Children.Add(Ui.Row(name, Chips(new[] { "drejt", "90°", "135°" }.Select(k => (k, $"skaji{(right ? "D" : "M")}{k.TrimEnd('°')}", now == k, (Action)(() => b.SetEnd(right, k)))).ToArray()), null, LabelW));
        c.Children.Add(Ui.Row("Vendi", Chips(new[] { ("poshtë", BarFace.Bottom), ("sipër", BarFace.Top), ("anash", BarFace.Side) }.Select(k => (k.Item1, "vendi" + k.Item2, x.Face == k.Item2, (Action)(() => b.SetFace(k.Item2, k.Item2 == x.Face ? x.Layer : 1)))).ToArray()), null, LabelW));
        if (x.Face != BarFace.Side)
        {
            var gap = b.FreeGap(x); UIElement? free = gap is { } g ? Ui.T(g.Gap < g.Min - 0.5 ? $"e lirë {g.Gap:0} mm < {g.Min:0} mm" : $"e lirë {Cm(g.Gap)} cm", 11.5, false, g.Gap < g.Min - 0.5 ? Ui.Red : Ui.Sub, new Thickness(6, 0, 0, 3)) : null;
            c.Children.Add(Ui.Row("Shtresa", Chips(new[] { 1, 2 }.Select(k => ($"{k}", $"shtresa{k}", x.Layer == k, (Action)(() => b.SetFace(x.Face, k)))).ToArray()), free, LabelW));
        }
        var foot = Line(Btn("Fshije", "shufraFshi", false, () => b.Delete(), "Del"), Btn("Zgjidh tjetër", "shufraLer", false, () => b.Pick(null), "Esc")); foot.Margin = new Thickness(0, 6, 0, 0); c.Children.Add(foot);
    }

    /// <summary>Lista e shufrave që kalojnë nëpër segment: një klik e zgjedh edhe në vizatim.</summary>
    void Bars(BeamBench b)
    {
        var l = b.InSpan(b.Span).OrderBy(x => x.Face switch { BarFace.Top => 0, BarFace.Side => 1, _ => 2 }).ThenBy(x => x.Layer).ThenBy(x => x.S0).ToList(); if (l.Count == 0) return; var c = Card("Shufrat e segmentit", $"{l.Count} lloje");
        foreach (var x in l)
        {
            var g = new DockPanel(); var len = Ui.T($"L={Cm(x.Length)}", 11.5, false, Ui.Sub); DockPanel.SetDock(len, Dock.Right); g.Children.Add(len); var nr = Ui.T(x.Nr, 11, true, Ui.DarkRed); nr.Width = 24; g.Children.Add(nr); var t = Ui.T(x.Text, 12.5, true); t.MinWidth = 52; g.Children.Add(t); g.Children.Add(Ui.T(Where(x), 12, false, Ui.Sub, new Thickness(6, 0, 0, 0)));
            var r = new Button { Content = g, Background = Brushes.White, BorderThickness = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(4, 3, 4, 3), Cursor = Cursors.Hand }; AutomationProperties.SetName(r, $"shufra {x.Nr} {x.Text}"); string id = x.Id; r.Click += (_, _) => { Guard("SHUFRA", () => b.Pick(id)); Done?.Invoke(); }; c.Children.Add(r);
        }
    }

    // ================================================================= stafat

    void Stirrups(BeamBench b)
    {
        var st = b.Stirrups(); var bd = b.Borders(); int n = st.Zones.Count; var c = Card("Stafat e segmentit", b.WholeBeam ? $"gjithë {b.Mark}" : b.SpanMark);
        var g = new Grid(); foreach (double w in new[] { 26.0, 72, 70, 74, 62, 26 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) }); int row = 0;
        void At(UIElement e, int col) { Grid.SetRow(e, row); Grid.SetColumn(e, col); g.Children.Add(e); }
        void Next() { g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); }
        Next(); foreach (var (t, i) in new[] { ("gjatësia", 1), ("Ø", 2), ("hapi", 3), ("këmbë", 4) }) At(Ui.T(t, 11, false, Ui.Sub, new Thickness(2, 0, 0, 3)), i);
        for (int i = 0; i < n; i++)
        {
            Next(); row++; int k = i; var z = st.Zones[i]; double len = b.ZoneLen(i); bool on = b.Zone == i; var name = Btn($"{i + 1}", $"zona{i + 1}", on, () => b.Pick(null, k), "Zgjidhe zonën", 22); name.Padding = new Thickness(0); At(name, 0);
            var l = Num0($"zona{i + 1}L", len, v => b.SetZone(k, len: v), 60, i != st.Flex || n == 1 ? n > 1 : false); l.Margin = new Thickness(2, 0, 0, 4); l.ToolTip = i == st.Flex ? "Kjo zonë merr gjatësinë që mbetet." : "Gjatësia e zonës në cm"; ToolTipService.SetShowOnDisabled(l, true); At(l, 1);
            var d = new ComboBox { Width = 60, Height = 24, Margin = new Thickness(2, 0, 0, 4), HorizontalAlignment = HorizontalAlignment.Left, IsEnabled = b.Locked.Length == 0 }; foreach (int q in new[] { 6, 8, 10, 12, 14 }) d.Items.Add($"Ø{q}"); d.SelectedItem = $"Ø{z.Dia}"; AutomationProperties.SetAutomationId(d, $"zona{i + 1}O"); d.SelectionChanged += (_, _) => { if (d.SelectedItem is string s) Guard("STAFA", () => b.SetZone(k, dia: int.Parse(s[1..]))); }; At(d, 2);
            var s0 = Line(Num0($"zona{i + 1}S", z.S, v => b.SetZone(k, step: v), 44), Unit("cm")); s0.Margin = new Thickness(2, 0, 0, 4); At(s0, 3);
            var legs = new ComboBox { Width = 52, Height = 24, Margin = new Thickness(2, 0, 0, 4), HorizontalAlignment = HorizontalAlignment.Left, IsEnabled = b.Locked.Length == 0 }; int now = b.Legs(z); foreach (int q in new[] { 2, 3, 4, 5, 6 }.Append(now).Distinct().OrderBy(q => q)) legs.Items.Add(q); legs.SelectedItem = now; AutomationProperties.SetAutomationId(legs, $"zona{i + 1}K"); legs.SelectionChanged += (_, _) => { if (legs.SelectedItem is int q) Guard("STAFA", () => b.SetLegs(k, q)); }; At(legs, 4);
            if (n > 1) { var x = Btn("✕", $"zona{i + 1}X", false, () => b.RemoveZone(k), "Bashkoje me zonën ngjitur", 22); x.Padding = new Thickness(0); x.BorderThickness = new Thickness(0); At(x, 5); }
        }
        c.Children.Add(g); var foot = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        foot.Children.Add(Btn("+ zonë", "zonaShto", b.Tool == BenchTool.Zone, () => b.Tool = b.Tool == BenchTool.Zone ? BenchTool.Select : BenchTool.Zone, "Kliko në pamje ku ndahet zona"));
        if (b is { Zone: { } zi, Loop: { } li } && zi < n && li < st.Zones[zi].Loops.Count) { var lp = st.Zones[zi].Loops[li]; string kind = lp.Kind == HandLoop.Tie ? "lidhësen C" : li == 0 ? "stafën e jashtme" : "stafën e brendshme"; foot.Children.Add(Btn($"Hiq {kind}", "stafaHiq", false, () => b.RemoveLoop(zi, li), "Del")); }
        c.Children.Add(foot);
        var all = new CheckBox { Content = "stafa e re hyn në të gjitha zonat", IsChecked = b.LoopAllZones, FontSize = 12, Margin = new Thickness(0, 4, 0, 0) }; AutomationProperties.SetAutomationId(all, "stafaGjitha"); all.Click += (_, _) => b.LoopAllZones = all.IsChecked == true; c.Children.Add(all);
    }

    /// <summary>Çfarë është ndryshuar me dorë dhe kthimi te armimi i programit.</summary>
    void Own(BeamBench b)
    {
        bool st = b.WholeBeam ? b.Ln.Spans.Any(s => b.Hand.Of(s.I) is not null) : b.Hand.Of(b.Span) is not null; if (!b.HandBars && !st) return; var c = Card("Me dorë", "", Color.FromRgb(240, 210, 170));
        c.Children.Add(Wrap(b.HandBars && st ? "Shufrat e traut dhe stafat e këtij segmenti i ke caktuar ti." : b.HandBars ? "Shufrat e këtij trau i ke caktuar ti." : "Stafat e këtij segmenti i ke caktuar ti.", Ui.Sub, 11.5));
        if (b.HandBars) c.Children.Add(Link("Kthe shufrat te ato të programit", "ktheShufrat", () => b.ResetBars())); if (st) c.Children.Add(Link("Kthe stafat te ato të programit", "ktheStafat", () => b.ResetStirrups())); if (b.HandBars && st) c.Children.Add(Link("Kthe gjithë traun", "ktheTraun", () => b.ResetAll()));
    }
}
