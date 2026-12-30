using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Paneli djathtas i skedës "Armimi" të soletave: verdikti i soletës, grupi i zgjedhur i shufrave me As që mban, rrjetat e panelit ose të
/// gjithë soletës, këndi i tyre, kontrolli live dhe kthimi te armimi i programit.
/// </summary>
sealed class SlabBenchPanel : BenchPanel
{
    SlabBench? _b; static readonly Color Blue = Color.FromRgb(21, 101, 192);

    public SlabBenchPanel(EditorView fields, UIElement reset) : base("Vlerat e programit", fields, reset) { }

    public void Show(SlabBench? b)
    {
        if (_b is not null) _b.Changed -= Queue; _b = b; if (b is not null) b.Changed += Queue; Fill();
    }
    /// <summary>Emri i soletës si te lista (S20-1…).</summary>
    public Func<SlabBench, string> Title { get; init; } = b => SlabBench.Name(b.S);
    protected override string? Lock => _b?.Locked;
    protected override void Build()
    {
        if (_b is not { } b) return; var (kg, m2) = b.Steel(); Head($"{Title(b)} · {b.FloorName}", $"h={Num.Cm(b.S.H)} · {Num.F(kg, "0")} kg", b.Check(), $"hekuri {Num.F(m2, "0.0")} kg/m²", "");
        if (b.One is { } s) { GroupCard(b, s); if (b.NeedOf(s) is { } n) NeedCard(b, n); } else if (b.Picked.Count > 1) ManyCard(b); else if (b.Note is { } nt) NoteCard(b, nt); bool any = b.Picked.Count > 0; if (!any && b.CanZone) ZoneCard(b); if (!any) MeshCard(b); Checks(b.Check().Lines, "Soleta nuk ka armim."); if (any) MeshCard(b); if (any && b.CanZone) ZoneCard(b); Own(b);
    }

    UIElement Dias(string id, int now, IEnumerable<int> l, Action<int> set) => Chips(l.Append(now).Where(d => d > 0).Distinct().OrderBy(d => d).Select(d => ($"Ø{d}", $"{id}{d}", d == now, (Action)(() => set(d)))).ToArray());
    static StackPanel Foot(params UIElement[] e) { var p = Line(e); p.Margin = new Thickness(0, 6, 0, 0); return p; }

    // ================================================================= grupi i zgjedhur

    void GroupCard(SlabBench b, SlabSet s)
    {
        bool hand = b.HandPicked; var c = Card($"Grupi {s.Nr}", s.Label() + (s.Bent ? " · polilinjë" : "") + (hand ? " · me dorë" : ""), Blue); int same = b.Fd.Sets.Count(x => x.Key == s.Key);
        c.Children.Add(Wrap($"{Role(s)} · {s.Count} copa · {Num.F(s.Weight, "0")} kg{(same > 1 ? $" · {same} grupe me këtë pozicion" : "")}", Ui.Sub, 11.5));
        c.Children.Add(Ui.Row("Diametri", Dias("solGrO", (int)s.Dia, b.Dias, d => b.SetDia(d)), null, LabelW));
        c.Children.Add(Ui.Row("Hapi", Line(Chips(new[] { 100.0, 150, 200 }.Select(v => (Num.Cm5(v), $"solGrH{v / 10:0}", Math.Abs(v - s.S) < 0.5, (Action)(() => b.SetStep(v)))).ToArray()), Num0("solGrHapi", s.S, v => b.SetStep(v), 48), Unit("cm")), null, LabelW));
        var f = b.Form(b.Picked[0])!; c.Children.Add(Ui.Row("Gjatësia", Line(Num0("solGrL", HandShape.Len(f), v => b.SetLength(v)), Unit(s.Var ? "cm në plan, mesatarja" : "cm në plan")), null, LabelW));
        if (s.Bent) c.Children.Add(Wrap("E përkulur në plan: tërhiq kulmet (katrorët) në plan për ta ndryshuar.", Ui.Sub, 11.5));
        double leg = b.LegFor(b.S); if (!s.Bent) foreach (var (name, id, v, set) in new (string, string, double, Action<double>)[] { ("Këmba 1", "solKemba0", f.Leg0, x => b.SetLegs(x, null)), ("Këmba 2", "solKemba1", f.Leg1, x => b.SetLegs(null, x)) })
            c.Children.Add(Ui.Row(name, Line(Chips(("pa", id + "pa", v < 1, () => set(0)), ($"{Num.Cm(leg)} cm", id + "po", v >= 1, () => set(leg))), Num0(id, Math.Max(v, 0), set, 48, v >= 1), Unit("cm")), null, LabelW));
        c.Children.Add(Ui.Row("Këndi", Line(Angle("solKendi", HandShape.Deg(f), a => b.SetBarAngle(a)), Unit("°"), Gap(Btn("sipas aksit", "solKendiAksi", false, () => b.SetBarAngle(null)))), null, LabelW));
        c.Children.Add(Ui.Row("Shtresa", Chips(("poshtë", "solPoshte", s.Layer == SlabLayer.Bottom, () => b.SetTop(false)), ("sipër", "solSiper", s.Layer == SlabLayer.Top, () => b.SetTop(true))), null, LabelW));
        c.Children.Add(Ui.Row("Zona", Line(Num0("solGrZona", HandShape.T1(f) - HandShape.T0(f), v => b.SetZone(v)), Unit("cm"), Gap(Spin("solGr", s.Count, n => b.SetCount(n))), Unit("copa")), null, LabelW));
        var foot = Foot(Btn("Fshije", "solGrFshi", false, () => b.DeletePicked(), "Del")); if (same > 1) foot.Children.Add(Btn($"Zgjidh të {same}", "solGrNjesoj", false, () => b.PickSame(), "Dyklik mbi shufrat")); foot.Children.Add(Btn("Zgjidh tjetër", "solGrLer", false, () => b.Unpick(), "Esc")); c.Children.Add(foot);
        if (hand) c.Children.Add(Link(b.Form(b.Picked[0])?.From is null ? "Hiqe: këtë grup e ke vizatuar ti" : "Kthe grupin te ai i programit", "ktheGrupin", () => b.ResetPicked()));
    }
    static string Role(SlabSet s) => (s.Role == SlabSet.Mesh ? "rrjeta" : s.Role == SlabSet.Extra ? "shtesë" : s.Role == SlabSet.Trim ? "rreth hapjes" : s.Role == SlabSet.Integrity ? "integriteti mbi kolonë" : s.Role == SlabSet.Band ? "brezi transferues" : s.Role) + (s.Layer == SlabLayer.Top ? " sipër" : " poshtë");
    static FrameworkElement Gap(FrameworkElement e) { e.Margin = new Thickness(8, 0, 0, 0); return e; }

    /// <summary>Etiketa ose kuota e zgjedhur.</summary>
    void NoteCard(SlabBench b, SlabNote n)
    {
        if (n.Label) { var c = Card($"Etiketa e grupit {b.NoteSet?.Nr}", b.NoteSet?.Label() ?? "", Blue); c.Children.Add(Wrap("Tërhiqe në plan ku të duash: del aty edhe te fleta dhe ndjek grupin kur ai lëviz.", Ui.Sub, 11.5)); c.Children.Add(Foot(Btn("Kthe te vendi i programit", "solShenimFshi", false, () => b.DeleteNote(), "Del"), Btn("Zgjidh tjetër", "solShenimLer", false, () => b.Unpick(), "Esc"))); }
        else { var c = Card("Kuotë", $"{Num.Cm5(b.NoteLength)} cm", Blue); c.Children.Add(Wrap("Matet vetë: kur elementet ose shufrat lëvizin, shifra ndryshon me to. Vijën e tërheq në plan.", Ui.Sub, 11.5)); c.Children.Add(Foot(Btn("Fshije", "solShenimFshi", false, () => b.DeleteNote(), "Del"), Btn("Zgjidh tjetër", "solShenimLer", false, () => b.Unpick(), "Esc"))); }
    }
    void ManyCard(SlabBench b)
    {
        var l = b.Selected; var c = Card($"{l.Count} grupe", $"{l.Sum(s => s.Count)} shufra · {Num.F(l.Sum(s => s.Weight), "0")} kg", Blue); int Same(Func<SlabSet, double> f) => l.Select(f).Distinct().Count() == 1 ? (int)Math.Round(f(l[0])) : 0;
        c.Children.Add(Ui.Row("Diametri", Dias("solGrO", Same(s => s.Dia), b.Dias, d => b.SetDia(d)), null, LabelW));
        int st = Same(s => s.S); c.Children.Add(Ui.Row("Hapi", Chips(new[] { 100, 125, 150, 200, 250 }.Select(v => (Num.Cm5(v), $"solGrH{v / 10:0}", v == st, (Action)(() => b.SetStep(v)))).ToArray()), null, LabelW));
        c.Children.Add(Ui.Row("Shtresa", Chips(("poshtë", "solPoshte", l.All(s => s.Layer == SlabLayer.Bottom), () => b.SetTop(false)), ("sipër", "solSiper", l.All(s => s.Layer == SlabLayer.Top), () => b.SetTop(true))), null, LabelW));
        c.Children.Add(Foot(Btn("Fshiji", "solGrFshi", false, () => b.DeletePicked(), "Del"), Btn("Zgjidh tjetër", "solGrLer", false, () => b.Unpick(), "Esc"))); if (b.HandPicked) c.Children.Add(Link(b.Picked.All(i => b.Form(i) is { From: null }) ? "Hiqi: këto grupe i ke vizatuar ti" : "Kthe grupet te ato të programit", "ktheGrupin", () => b.ResetPicked()));
    }

    /// <summary>Këndi në gradë: edhe zero dhe negativ.</summary>
    TextBox Angle(string id, double deg, Action<double> set)
    {
        var t = new TextBox { Text = Num.F(deg, "0.#"), Width = 52, Height = 24, TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(2, 0, 4, 0), IsEnabled = Lock is { Length: 0 } }; string was = t.Text; AutomationProperties.SetAutomationId(t, id);
        void Go() { if (t.Text == was) return; if (!double.TryParse(t.Text.Trim().Replace(',', '.').Replace("°", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) { t.Text = was; return; } was = t.Text; Guard("VLERA", () => set(v)); }
        t.GotKeyboardFocus += (_, _) => t.SelectAll(); t.LostKeyboardFocus += (_, _) => Go(); t.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Go(); } if (e.Key == Key.Escape) { t.Text = was; Done?.Invoke(); e.Handled = true; } }; return t;
    }

    // ================================================================= As që mban grupi

    void NeedCard(SlabBench b, SlabNeed n)
    {
        double use = n.Now > 0 ? n.Need / n.Now : 9.99; var col = n.Ok ? Ui.Green : Ui.Red; var c = Card($"As {(n.Layer == SlabLayer.Top ? "sipër" : "poshtë")} · {b.Where(n)}", $"shfrytëzimi {Num.F(use, "0.00")}"); double max = Math.Max(n.Need, n.Now);
        void Bar(string name, double v, Color k, string id)
        {
            var g = new DockPanel { Margin = new Thickness(0, 3, 0, 3) }; var t = Ui.T(name, 12, false, Ui.Sub); t.Width = LabelW; g.Children.Add(t); var x = Ui.T($"{v:0} mm²/m", 12, true); x.Width = 88; x.TextAlignment = TextAlignment.Right; AutomationProperties.SetAutomationId(x, id); DockPanel.SetDock(x, Dock.Right); g.Children.Add(x);
            var track = new Grid(); double q = max > 0 ? Math.Clamp(v / max, 0, 1) : 0; track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(q, 0.001), GridUnitType.Star) }); track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - q, GridUnitType.Star) }); track.Children.Add(new Border { Background = Ui.B(k), Height = 12, CornerRadius = new CornerRadius(0, 3, 3, 0) }); g.Children.Add(track); c.Children.Add(g);
        }
        Bar("duhet", n.Need, Color.FromRgb(140, 140, 140), "solDuhet"); Bar("vendosur", n.Now, col, "solVendosur");
    }

    // ================================================================= rrjetat

    void MeshCard(SlabBench b)
    {
        bool part = b.Pd is not null && b.PanelsHere > 1; string one = b.CanZone ? "zonë" : "panel"; var c = Card(b.Whole ? b.Fd.Raft ? "Rrjetat e radierit" : "Rrjetat e soletës" : b.CanZone ? "Rrjetat e zonës" : "Rrjetat e panelit", b.HandMesh ? "me dorë" : "", b.Panel >= 0 ? Blue : null);
        if (part) c.Children.Add(Ui.Row("Vlen për", Chips((b.CanZone ? "vetëm kjo zonë" : "vetëm ky panel", "solPaneli", !b.Whole, () => b.Whole = false), (b.Fd.Raft ? "gjithë radieri" : "gjithë soleta", "solGjitheSoleta", b.Whole, () => b.Whole = true)), null, LabelW)); else if (b.PanelsHere > 1) c.Children.Add(Wrap($"Kliko një {one} në plan për ta ndryshuar më vete.", Ui.Sub, 11.5));
        foreach (var (top, x, name, id) in new[] { (false, true, "Poshtë X", "solPX"), (false, false, "Poshtë Y", "solPY"), (true, true, "Sipër X", "solSX"), (true, false, "Sipër Y", "solSY") })
        {
            var (d, s, mixed) = b.MeshOf(top, x); var (prov, need) = b.MeshAs(top, x); c.Children.Add(Ui.Row(name, Line(Dias(id, (int)d, b.MeshDias, k => b.SetMesh(top, x, dia: k)), Num0(id + "Hapi", s, v => b.SetMesh(top, x, step: v), 46, d > 0), Unit("cm")), null, LabelW));
            string t = d <= 0 ? "pa rrjetë: vetëm shtesat" : (mixed ? b.CanZone ? "jo e njëjtë te të gjitha zonat · " : "jo e njëjtë te të gjithë panelet · " : "") + (need > 0 ? $"duhet {need:0} · ka {prov:0} mm²/m" : $"ka {prov:0} mm²/m"); var q = Ui.T(t, 11, false, d > 0 && need > prov * 1.001 && !top ? Ui.Red : Ui.Sub, new Thickness(LabelW, -3, 0, 5)); q.TextWrapping = TextWrapping.Wrap; c.Children.Add(q);
        }
        if (b.Whole && b.Zones.Count > 1) c.Children.Add(Wrap("Këndi: secila zonë ka të vetin; kliko zonën në plan për ta ndryshuar.", Ui.Sub, 11.5));
        else c.Children.Add(Ui.Row("Këndi i X", Line(Angle("solRrjetaKendi", b.Angle, a => b.SetAngle(a)), Unit("°"), Gap(Btn("sipas aksit", "solRrjetaAksi", false, () => b.SetAngle(null)))), null, LabelW));
        if (b.HandMesh) c.Children.Add(Link("Kthe rrjetën te ajo e programit", "ktheRrjeten", () => b.ResetMesh()));
    }

    /// <summary>Zonat e pllakës me këndin e vet, kufiri i zgjedhur dhe "një rrjetë për gjithë pllakën".</summary>
    void ZoneCard(SlabBench b)
    {
        var l = b.Zones; bool cut = b.Cut >= 0; if (l.Count < 2 && !b.HandZones) return;
        var c = Card(cut ? "Kufiri i zonave" : "Zonat e rrjetës", b.HandZones ? "me dorë" : "", cut ? Blue : null);
        if (l.Count > 1) foreach (var (i, m2, a) in l)
        {
            int k = i; var t = Btn($"{Num.F(m2, "0")} m² · {Num.F(a, "0.#")}°", $"solZona{l.FindIndex(x => x.Panel == i) + 1}", b.Panel == i, () => b.PickPanel(k), "Zgjidh zonën: rrjeta dhe këndi i saj ndryshojnë më vete"); c.Children.Add(Ui.Row($"Zona {l.FindIndex(x => x.Panel == i) + 1}", t, null, LabelW));
        }
        if (cut)
        {
            if (b.CutOff is { } o) c.Children.Add(Ui.Row($"Nga aksi {o.Axis}", Line(Num0("solKufiri", Math.Abs(o.D), v => b.SetCutOff(o.D < 0 ? -v : v)), Unit(Math.Abs(o.D) < 1 ? "cm" : b.CutSide)), null, LabelW));
            c.Children.Add(Foot(Btn("Bashko zonat", "solKufiriFshi", false, () => b.DeleteCut(), "Del"), Btn("Zgjidh tjetër", "solKufiriLer", false, () => b.Unpick(), "Esc")));
        }
        else if (l.Count > 1) c.Children.Add(Wrap("Kufiri (vija blu) tërhiqet me maus; te kufiri shufrat mbivendosen me l0.", Ui.Sub, 11.5));
        var one = new CheckBox { Content = "Një kënd i vetëm për gjithë pllakën", IsChecked = b.OneAngle, FontSize = 12, Margin = new Thickness(0, 6, 0, 2), IsEnabled = b.Locked.Length == 0 }; AutomationProperties.SetAutomationId(one, "solNjeKend"); one.Click += (_, _) => { bool v = one.IsChecked == true; Guard("ZONAT", () => b.SetOneAngle(v)); Done?.Invoke(); }; c.Children.Add(one);
        if (b.HandZones && !b.OneAngle) c.Children.Add(Link("Kthe zonat te ato të programit", "ktheZonat", () => b.ResetZones()));
    }

    // ================================================================= me dorë

    /// <summary>Çfarë është ndryshuar me dorë dhe kthimi te armimi i programit.</summary>
    void Own(SlabBench b)
    {
        if (!b.HandSlabNow) return; var c = Card("Me dorë", "", Color.FromRgb(240, 210, 170)); c.Children.Add(Wrap($"Te kjo soletë i ke caktuar ti: {b.HandText}.", Ui.Sub, 11.5)); c.Children.Add(Link("Kthe gjithë soletën te armimi i programit", "ktheSoleten", () => b.ResetSlab()));
    }
}
