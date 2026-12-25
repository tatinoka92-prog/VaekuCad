using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Ui;

/// <summary>
/// Hapi 4, karta "Pikat analitike": te elementi i zgjedhur numrat e pikave të tij dhe kthimi te automatiku; pa zgjedhje, vendosja e propozuar
/// për gjithë ndërtesën (sa lidhje të ngurta zëvendësohen me një nyje). Struktura fizike nuk ndryshon.
/// </summary>
public sealed partial class PlanWindow
{
    NodeFit? _fit;

    static string NodeCaveat(double lever) => $"Kur pika largohet nga mesi i trupit, momenti nga jashtëqendërsia{(lever >= 1 ? $" (deri {Cm(lever)} cm)" : "")} nuk hyn më te kolona. Vendi automatik, në mes me lidhje të ngurtë, e merr atë moment.";

    void Points(Action go) => Guard("PIKAT", () => { go(); Say(_ed.Message); RefreshRight(); _cv.InvalidateVisual(); });

    void NodesCard(PlanEl e)
    {
        if (!_ed.NodesOn || e.Cat is not (Cat.Column or Cat.Beam or Cat.Wall)) return; var mine = _ed.Nodes().Where(n => n.Elem == e.Id).ToList(); bool set = mine.Any(n => n.Set);
        var c = Card("Pikat analitike", set ? "me dorë" : "automatike"); AutomationProperties.SetAutomationId(c, "pikatKarta");
        if (mine.Count == 0) { c.Children.Add(Wrap(CurveAxis.Of(e.E) is not null ? "Vija me hark ndjek harkun; pikat e saj nuk lëvizin me dorë." : new LevelBook(_s.Live).For(e.E).MinBy(l => Math.Abs(l.Elev - Math.Min(e.E.P1.Z, e.E.P2.Z))) is { } low && low != _level ? $"Pikat e këtij elementi janë te plani {low.Name}: hap atë kat për t'i lëvizur." : "Ky element nuk ka pikë te ky kat.", Ui.Sub, 11.5)); return; }
        void Two(string name, string id, ANode n, string first, string second)
        {
            var (x, y) = _ed.NodeXY(n); double lim = NodeMoves.MaxOut; double was = x, wasY = y;
            var a = Num0(id + "X", x, v => { if (Math.Abs(v - was) > 0.4) Points(() => _ed.NodeTo(n, v, null)); }, -lim, lim); var b = Num0(id + "Y", y, v => { if (Math.Abs(v - wasY) > 0.4) Points(() => _ed.NodeTo(n, null, v)); }, -lim, lim);
            c.Children.Add(Ui.Row(name, Line(Lbl(first), a, Lbl(second, 8), b, Unit("cm")), null, 52));
        }
        static TextBlock Lbl(string s, double left = 0) => Ui.T(s, 11.5, false, Ui.Sub, new Thickness(left, 0, 5, 0));
        if (e.Cat == Cat.Column)
        {
            Two("Nyja", "nyja", mine[0], "ex", "ey");
            c.Children.Add(Chips(("Në mes", "nyjaMes", !set, () => Points(() => _ed.NodesAuto(new[] { e.Id }))), ("Te akset e trarëve", "nyjaTrare", false, () => Points(() => _ed.Fit(NodeMoves.Best(_s.Live, _s.Rules, new[] { e.Id }), _s.Name(e.E))))));
            if (set) c.Children.Add(Wrap(NodeCaveat((mine[0].At - Geo.Centroid(e.Poly)).Len), Ui.Sub, 11));
        }
        else
        {
            foreach (var (end, name, id) in new[] { (0, "Nisja", "vijaNisja"), (1, "Fundi", "vijaFundi") }) if (mine.FirstOrDefault(n => n.End == end) is { } n) Two(name, id, n, "jashtë", "anash");
            c.Children.Add(Chips(("Automatike", "vijaAuto", !set, () => Points(() => _ed.NodesAuto(new[] { e.Id }))), ("Te nyjet e kolonave", "vijaNyjet", false, () => Points(() => _ed.NodesToHosts(e.Id)))));
        }
        c.Children.Add(Wrap(e.Cat == Cat.Column ? "E njëjta nyje në gjithë lartësinë e kolonës. Zvarrite rrethin e kuq në plan: ngjitet te akset dhe te kryqëzimet." : e.Cat == Cat.Wall ? "E njëjta vijë në gjithë lartësinë e murit. Zvarrit skajin (zgjatet ose shkurtohet) ose mesin (gjithë vija anash)." : "Zvarrit skajin (zgjatet ose shkurtohet) ose mesin e vijës (gjithë vija anash).", Ui.Sub, 11));
    }

    /// <summary>Asgjë e zgjedhur: sa pika janë me dorë dhe vendosja vetë për gjithë ndërtesën.</summary>
    void NodesFloor()
    {
        if (_stage != 4) return; int hand = _s.Live.Midas?.Nodes?.Count ?? 0; var c = Card("Pikat analitike", hand > 0 ? $"{hand} me dorë" : "automatike"); AutomationProperties.SetAutomationId(c, "pikatKarta");
        c.Children.Add(Wrap("Nyja e kolonës dhe vijat e trarëve e mureve lëvizin brenda trupit të tyre; struktura rri ku u vizatua."));
        if (_fit is { } f && ModelNow)
        {
            bool gain = f.After < f.Now; var go = Ui.Flat("Vendosi vetë", primary: gain); go.Padding = new Thickness(12, 4, 12, 5); go.Margin = new Thickness(0, 6, 8, 4); go.Focusable = false; go.IsEnabled = gain; AutomationProperties.SetAutomationId(go, "pikatVete"); go.Click += (_, _) => Points(() => _ed.Fit(f, "Projekti"));
            var w = new WrapPanel(); w.Children.Add(go); if (hand > 0) { var back = Ui.Flat("Kthe të gjitha te automatiku"); back.Padding = new Thickness(10, 4, 10, 5); back.Margin = new Thickness(0, 6, 0, 4); back.Focusable = false; AutomationProperties.SetAutomationId(back, "pikatKthe"); back.Click += (_, _) => Points(() => _ed.NodesAuto()); w.Children.Add(back); }
            c.Children.Add(w);
            c.Children.Add(Wrap(gain ? $"{f.Now} lidhje të ngurta te kolonat → {f.After}: elementet takohen drejt në një nyje. Pika nuk shkon më larg se çereku i seksionit (bc/4). {NodeCaveat(f.Lever)}" : f.Now == 0 ? "Çdo tra dhe mur takohet drejt te nyja e kolonës." : $"{f.Now} lidhje të ngurta te kolonat: akset e tyre nuk takohen brenda çerekut të seksionit (bc/4), prandaj lidhja e ngurtë mbetet.", Ui.Sub, 11.5));
        }
        if (_seg != "Plani") { var t = Ui.T("Hap planin për t'i lëvizur me maus", 11.5, false, Blue); t.Cursor = System.Windows.Input.Cursors.Hand; t.TextDecorations = TextDecorations.Underline; t.HorizontalAlignment = HorizontalAlignment.Left; t.MouseLeftButtonDown += (_, a) => { a.Handled = true; Guard("PIKAT", () => { Segment("Plani"); RefreshRight(); }); }; AutomationProperties.SetAutomationId(t, "pikatPlani"); c.Children.Add(t); }
        else c.Children.Add(Wrap("Kap një rreth të kuq ose skajin e një vije dhe zvarrite. Pika e bardhë në mes: e vendosur me dorë.", Ui.Sub, 11));
    }
}
