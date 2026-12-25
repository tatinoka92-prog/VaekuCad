using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Paneli i vijave (moduli "Vija"): si vizatohet, ku kthehet, dhe vija e zgjedhur. Edhe forma e kolonës së re.</summary>
public sealed partial class PlanWindow
{
    static readonly (LineForm Form, string Name, string Id)[] LineForms =
    { (LineForm.Line, "vijë", "vijaVije"), (LineForm.Poly, "polilinjë", "vijaPoli"), (LineForm.Spline, "spline", "vijaSpline"), (LineForm.Rect, "katror / drejtkëndësh", "vijaDrejt"), (LineForm.Circle, "rreth", "vijaRreth") };
    static readonly (LineTo To, string Name, string Id)[] LineTargets =
    { (LineTo.Column, "Kolonë", "vijaKolone"), (LineTo.Beam, "Tra", "vijaTra"), (LineTo.Wall, "Mur", "vijaMur"), (LineTo.Basement, "Mur bazamenti", "vijaBaz"), (LineTo.Slab, "Soletë", "vijaSolete"), (LineTo.Hole, "Çarje", "vijaCarje") };
    /// <summary>Vija mbetet edhe pasi kthehet në element.</summary>
    bool _keepLine;

    void NewLinePanel(Action<Action> set)
    {
        var c = Card("Si vizatohet");
        foreach (var row in new[] { LineForms.Take(3), LineForms.Skip(3) })
            c.Children.Add(Line(row.Select(f => (UIElement)Id(Radio(f.Name, _ed.LineForm == f.Form, () => Guard("VIJA", () => { _ed.LineForm = f.Form; RefreshRight(); _cv.Focus(); }), "vijaForma"), f.Id)).ToArray()));
        switch (_ed.LineForm)
        {
            case LineForm.Line: c.Children.Add(Wrap("Pikë pas pike; distanca edhe shkruhet (300 Enter, ose 300 Tab 45 Enter me kënd). Esc e mbaron.", Ui.Sub, 11)); break;
            case LineForm.Poly:
                c.Children.Add(Ui.Row("Pjesa tjetër", Line(Id(Radio("vijë", !_ed.ArcNext, () => set(() => _ed.ArcNext = false), "brinjaRe"), "brinjaVije"), Id(Radio("hark", _ed.ArcNext, () => set(() => _ed.ArcNext = true), "brinjaRe"), "brinjaHark"), Unit("Tab")), null, 84));
                c.Children.Add(Wrap("Kliko pikën e parë për ta mbyllur; Enter e lë të hapur (te kolona, soleta dhe çarja e mbyll). Backspace heq pikën e fundit.", Ui.Sub, 11)); break;
            case LineForm.Spline: c.Children.Add(Wrap("Lakore e lëmuar nëpër pikat që klikon. Enter e mbaron, klik mbi të parën e mbyll.", Ui.Sub, 11)); break;
            case LineForm.Rect:
                c.Children.Add(Ui.Row("Këndi", Line(Deg("vijaKendi", _ed.RectAngle, v => set(() => _ed.RectAngle = v)), Unit("°"), GridAngles(a => set(() => _ed.RectAngle = a))), null, 62));
                c.Children.Add(Wrap("Dy cepa me maus, ose përmasat: 60 Tab 40 Enter = 60×40 cm.", Ui.Sub, 11)); break;
            case LineForm.Circle: c.Children.Add(Wrap("Kliko qendrën, pastaj rrezen me maus ose në cm.", Ui.Sub, 11)); break;
        }
        var t = Card("Bëhet", "sapo mbaron");
        t.Children.Add(Id(Radio("mbetet vijë ndihmëse", _ed.Into == LineTo.None, () => set(() => _ed.Into = LineTo.None), "vijaBehet"), "vijaMbetet"));
        foreach (var row in new[] { LineTargets.Take(4), LineTargets.Skip(4) })
            t.Children.Add(Line(row.Select(x => (UIElement)Id(Radio(x.Name.ToLowerInvariant(), _ed.Into == x.To, () => set(() => _ed.Into = x.To), "vijaBehet"), x.Id + "Re")).ToArray()));
        if (_ed.Into != LineTo.None) { t.Children.Add(Wrap(Sizes(_ed.Into) + "\n" + (_ed.Into is LineTo.Column ? "Përmasat i jep vija; lartësia si kolona më e afërt." : "Përmasat ndryshohen te mjeti i vet."), Ui.Sub, 11)); return; }
        var s = Card("Pamja");
        s.Children.Add(Check("vijë e ndërprerë", "vijaNder", _ed.LineDash, v => _ed.LineDash = v)); s.Children.Add(Check("del edhe te fleta, DWG dhe PDF", "vijaFleta", _ed.LinePrint, v => _ed.LinePrint = v)); s.Children.Add(Check("duket në çdo kat", "vijaKatet", _ed.LineAll, v => _ed.LineAll = v));
    }

    /// <summary>Këndet e akseve të projektit (0° dhe rrjeta e kthyer) si butona.</summary>
    UIElement GridAngles(Action<double> go)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
        var a = _s.Live.Grids.Where(g => g.C is null && (g.B - g.A).Len > 1).Select(g => { var u = g.B - g.A; double d = Math.Atan2(u.Y, u.X) * 180 / Math.PI; d -= 90 * Math.Round(d / 90); return Math.Round(d, 1); }).Append(0).GroupBy(d => d).OrderByDescending(g => g.Count()).Select(g => g.Key).Take(3).ToList();
        if (a.Count < 2) return row;
        foreach (var d in a) { var b = Ui.Flat($"{Num.F(d, "0.#")}°"); b.Padding = new Thickness(6, 2, 6, 2); b.Margin = new Thickness(0, 0, 4, 0); b.ToolTip = "Sipas akseve"; b.Click += (_, _) => Guard("VIJA", () => go(d)); row.Children.Add(b); }
        return row;
    }

    TextBox Deg(string id, double v, Action<double> set)
    {
        var a = new TextBox { Text = Num.F(v, "0.##"), Width = 58, Height = 24, TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center }; AutomationProperties.SetAutomationId(a, id);
        void Take() { if (Read(a.Text, out var x) && Math.Abs(x) <= 360) { if (Math.Abs(x - v) > 0.001) { v = x; set(x); } } else a.Text = Num.F(v, "0.##"); }
        a.LostKeyboardFocus += (_, _) => Guard("KËNDI", Take); a.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; Guard("KËNDI", Take); _cv.Focus(); } };
        return a;
    }

    string Sizes(LineTo t) => t switch
    {
        LineTo.Beam => $"Tra {Cm(_ed.BeamB)}×{Cm(_ed.BeamH)} cm", LineTo.Wall => $"Mur t = {Cm(Thick(false))} cm", LineTo.Basement => $"Mur bazamenti t = {Cm(Thick(true))} cm",
        LineTo.Slab => $"Soletë h = {Cm(_ed.SlabH)} cm{(_ed.SlabDrop == 0 ? "" : $", {Cm(_ed.SlabDrop)} cm nga kati")}", LineTo.Hole => "Pret soletën nën vijë.", _ => "Kolonë me formën e vijës.",
    };
    double Thick(bool basement) { bool was = _ed.Basement; _ed.Basement = basement; double t = _ed.WallT; _ed.Basement = was; return t; }

    /// <summary>Vijat e zgjedhura: çfarë janë, ku kthehen, si duken.</summary>
    void LinesPanel()
    {
        var l = _ed.LinesOf().ToList(); var one = l.Count == 1 ? l[0] : null; bool ring = l.All(x => x.Ring);
        _rightHead.Children.Add(Line(Ui.T(one?.Name ?? $"{l.Count} vija", 16, true), Ui.T(one is null ? _level.Name : (one.Closed && one.Form is LineForm.Poly or LineForm.Spline ? "e mbyllur · " : "") + (one.All ? "në çdo kat" : _level.Name), 12, false, Ui.Sub, new Thickness(10, 3, 0, 0))));
        if (one is not null)
        {
            var m = Card("Përmasat"); void Edit(Action<PlanLine> f) => Guard("VIJA", () => { _ed.SetLines(f); RefreshRight(); });
            if (one.Round) m.Children.Add(Ui.Row("Rrezja", Line(Num0("vijaR", one.R, v => Edit(x => x.R = v), 10, 100000), Unit("cm"), Unit($"Ø {Cm(2 * one.R)}")), null, 84));
            else if (one.Form == LineForm.Rect && one.P.Count == 4)
            {
                double w = (one.P[1] - one.P[0]).Len, h = (one.P[2] - one.P[1]).Len;
                void Box(double b, double d) => Edit(x => { P2 a = x.P[0], u = (x.P[1] - a).Unit, n = (x.P[3] - a).Unit; x.P = new() { a, a + u * b, a + u * b + n * d, a + n * d }; });
                m.Children.Add(Ui.Row("b × h", Line(Num0("vijaB", w, v => Box(v, h), 10, 100000), Unit("×"), Num0("vijaH", h, v => Box(w, v), 10, 100000), Unit("cm")), null, 84));
            }
            m.Children.Add(Ui.Row("Gjatësia", Ui.T($"{Num.F(one.Len / 1000, "0.00")} m", 12, true), null, 84)); if (one.Ring) m.Children.Add(Ui.Row("Sipërfaqja", Ui.T($"{Num.F(one.Area / 1e6, one.Area < 1e6 ? "0.000" : "0.00")} m²", 12, true), null, 84));
        }
        var c = Card("Ktheje në", one is not null && one.Ring ? "kontura bëhet element" : ring ? "" : "përgjatë vijës");
        var g = new WrapPanel();
        foreach (var (to, name, id) in LineTargets)
        {
            bool face = to is LineTo.Column or LineTo.Slab or LineTo.Hole; string tip = Sizes(to), err = "";
            if (face && !ring) err = "duhet konturë e mbyllur"; else if (to == LineTo.Column && one is not null) { var (t, e) = _ed.AsColumn(one); err = e; tip = e.Length > 0 ? e : "Kolonë " + t; }
            var b = Ui.Flat(name); b.Margin = new Thickness(0, 0, 6, 6); b.IsEnabled = err.Length == 0; b.ToolTip = err.Length > 0 ? $"{name}: {err}" : tip; ToolTipService.SetShowOnDisabled(b, true); AutomationProperties.SetAutomationId(b, id);
            b.Click += (_, _) => Guard("KTHE", () => { if (!_ed.ConvertSelected(to, _keepLine)) Say(_ed.Message); ToolsRow(); RefreshRight(); _cv.Focus(); }); g.Children.Add(b);
        }
        c.Children.Add(g);
        if (one is not null && one.Ring) { var (t, e) = _ed.AsColumn(one); c.Children.Add(Wrap(e.Length > 0 ? "Kolonë: " + e : "Kolonë " + t, Ui.Sub, 11)); }
        c.Children.Add(Wrap($"{Sizes(LineTo.Beam)} · {Sizes(LineTo.Wall)} · soletë h = {Cm(_ed.SlabH)} cm: ndryshohen te mjetet + Tra, + Mur, + Soletë.", Ui.Sub, 11));
        c.Children.Add(Check("mbaj edhe vijën", "vijaMbaj", _keepLine, v => _keepLine = v));
        var s = Card("Pamja");
        s.Children.Add(Check("vijë e ndërprerë", "vijaNder", l.All(x => x.Dash), v => _ed.SetLines(x => x.Dash = v))); s.Children.Add(Check("del edhe te fleta, DWG dhe PDF", "vijaFleta", l.All(x => x.Print), v => _ed.SetLines(x => x.Print = v)));
        s.Children.Add(Check("duket në çdo kat", "vijaKatet", l.All(x => x.All), v => _ed.SetLines(x => { x.All = v; if (!v) x.Level = _level.Id; })));
        var del = Ui.Flat(l.Count == 1 ? "Fshi vijën" : "Fshi vijat", outlineRed: true); del.HorizontalAlignment = HorizontalAlignment.Left; del.Margin = new Thickness(0, 6, 0, 0); del.Click += (_, _) => Guard("FSHI", () => { _ed.Delete(); RefreshRight(); _cv.Focus(); }); s.Children.Add(del);
        SnapCard();
    }

    // ================================================================= forma e kolonës

    /// <summary>Karta "Seksioni" e kolonës së re: forma, përmasat, krahu, këndi; "me polilinjë" kalon te vija që bëhet kolonë.</summary>
    void ColumnForm(Action<Action> set)
    {
        var c = Card("Seksioni"); var g = new WrapPanel();
        foreach (var (f, name) in ColShapes.All) { var r = Id(Radio(name, _ed.ColForm == f, () => set(() => _ed.ColForm = f), "forma"), "kolona" + f); r.Margin = new Thickness(0, 2, 12, 2); g.Children.Add(r); }
        c.Children.Add(g);
        if (_ed.ColRound || ColShapes.Regular(_ed.ColForm)) c.Children.Add(Ui.Row(_ed.ColRound ? "Ø" : "Mes faqeve", Line(Num0("reB", _ed.ColB, v => set(() => _ed.ColB = v), 200, 3000), Unit("cm")), null, 74));
        else c.Children.Add(Ui.Row("b × h", Line(Num0("reB", _ed.ColB, v => set(() => _ed.ColB = v), 200, 3000), Unit("×"), Num0("reH", _ed.ColH, v => set(() => _ed.ColH = v), 200, 3000), Unit("cm")), null, 74));
        if (ColShapes.Arms(_ed.ColForm))
        {
            var t = (StackPanel)Line(Num0("reT", _ed.ColT, v => set(() => _ed.ColT = v), 150, 1500), Unit("cm")); if (_ed.ColForm == ColForm.L) t.Children.Add(Check("e pasqyruar", "kolonaPasqyre", _ed.ColMirror, v => set(() => _ed.ColMirror = v)));
            c.Children.Add(Ui.Row("Krahu t", t, null, 74));
        }
        if (_ed.ColForm is not (ColForm.Rect or ColForm.Round) && _ed.ColOutline is null) c.Children.Add(Wrap(_ed.ColForm == ColForm.Oval ? "Ovalja do njërën përmasë më të madhe se tjetrën: tani vihet drejtkëndëshe." : "Krahu duhet më i vogël se b dhe h: tani vihet drejtkëndëshe.", Ui.Red, 11));
        if (!_ed.ColRound) c.Children.Add(Ui.Row("Këndi", Line(Deg("reKendi", _ed.ColAngle, v => set(() => _ed.ColAngle = v)), Unit("°"), GridAngles(a => set(() => _ed.ColAngle = a))), null, 74));
        var b = Ui.Flat("Vizatoje me polilinjë…"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 6, 0, 0); b.ToolTip = "Kulmet e kolonës me radhë, edhe me harqe; Enter e mbyll dhe bëhet kolonë"; AutomationProperties.SetAutomationId(b, "kolonaPoli");
        b.Click += (_, _) => Guard("KOLONA", () => { _ed.LineForm = LineForm.Poly; _ed.Into = LineTo.Column; Tool(PlanTool.Line); }); c.Children.Add(b);
    }
}
