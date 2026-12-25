using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Vk.Core;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Paneli i konturës së soletës: soleta e re (polilinjë, drejtkëndësh, rreth, konsol) dhe pika e kapur (lëviz, shto pikë, hark).</summary>
public sealed partial class PlanWindow
{
    static T Id<T>(T r, string id) where T : DependencyObject { AutomationProperties.SetAutomationId(r, id); return r; }

    void NewSlabForm(Action<Action> set)
    {
        void Form(SlabForm f) => Guard("SOLETA", () => { _ed.SlabForm = f; RefreshRight(); });
        var c = Card("Si vizatohet");
        c.Children.Add(Line(Id(Radio("polilinjë", _ed.SlabForm == SlabForm.Poly, () => Form(SlabForm.Poly), "forma"), "formaPoli"), Id(Radio("drejtkëndësh", _ed.SlabForm == SlabForm.Rect, () => Form(SlabForm.Rect), "forma"), "formaDrejt")));
        c.Children.Add(Line(Id(Radio("rreth", _ed.SlabForm == SlabForm.Circle, () => Form(SlabForm.Circle), "forma"), "formaRreth"), Id(Radio("konsol nga një skaj", _ed.SlabForm == SlabForm.Cantilever, () => Form(SlabForm.Cantilever), "forma"), "formaKonsol")));
        switch (_ed.SlabForm)
        {
            case SlabForm.Poly:
                c.Children.Add(Ui.Row("Brinja tjetër", Line(Id(Radio("vijë", !_ed.ArcNext, () => set(() => _ed.ArcNext = false), "brinjaRe"), "brinjaVije"), Id(Radio("hark", _ed.ArcNext, () => set(() => _ed.ArcNext = true), "brinjaRe"), "brinjaHark"), Unit("Tab i ndërron")), null, 84));
                c.Children.Add(Wrap("Harku: kliko fundin, pastaj një pikë të tij, ose shkruaj rrezen në cm. Enter e mbyll konturën, Backspace heq pikën e fundit.", Ui.Sub, 11)); break;
            case SlabForm.Rect: c.Children.Add(Wrap("Dy cepa me maus, ose përmasat: 500 Tab 300 Enter = 5.00×3.00 m.", Ui.Sub, 11)); break;
            case SlabForm.Circle: c.Children.Add(Wrap("Kliko qendrën, pastaj rrezen me maus ose në cm.", Ui.Sub, 11)); break;
            case SlabForm.Cantilever:
                c.Children.Add(Ui.Row("Dalja", Line(Num0("konsolDalja", _ed.CantOut, v => set(() => _ed.CantOut = v), 200, 6000), Unit("cm nga faqja e traut")), null, 84));
                c.Children.Add(Ui.Row("Gjatësia", Line(Id(Radio("gjithë skaji", _ed.CantWhole, () => set(() => _ed.CantWhole = true), "konsolGj"), "konsolGjithe"), Id(Radio("mes dy mbështetjeve", !_ed.CantWhole, () => set(() => _ed.CantWhole = false), "konsolGj"), "konsolMes")), null, 84));
                c.Children.Add(Wrap("Afro mausin te skaji i soletës (edhe me hark) dhe kliko. Hekuri kryesor i konsolit del sipër dhe hyn në fushën fqinje.", Ui.Sub, 11)); break;
        }
        if (_ed.SlabForm is SlabForm.Poly or SlabForm.Rect) c.Children.Add(Ui.Row("Hark në kënde", Line(Num0("soletaR", _ed.SlabRound, v => set(() => _ed.SlabRound = v), 0, 20000), Unit("cm rreze (0 = të mprehta)")), null, 84));
        c.Children.Add(Ui.Row("Kuota", Line(Num0("soletaZbr", _ed.SlabDrop, v => set(() => _ed.SlabDrop = v), -600, 600), Unit("cm nga kati (−15 = më poshtë)")), null, 84));
    }

    /// <summary>Pika e kapur e konturës: çfarë bëhet me të.</summary>
    void EdgePanel()
    {
        string k = _ed.EdgeKind; var e = _ed.One; if (e is null) return;
        _rightHead.Children.Add(Line(Ui.T(k switch { "kulmi" => "Kulmi", "harku" => "Harku", _ => "Brinja" }, 16, true), Ui.T(_s.Name(e.E) + (e.Cat == Cat.Stair ? " · kontura e sheshpushimit" : " · kontura e soletës"), 12, false, Ui.Sub, new Thickness(10, 3, 0, 0))));
        var c = Card("Çfarë bëhet", "Tab e ndërron");
        void Mode(string text, string id, ContourMode m) => c.Children.Add(Id(Radio(text, _ed.EdgeMode == m, () => Guard("KONTURA", () => { _ed.SetEdgeMode(m); RefreshRight(); _cv.Focus(); }), "kontura"), id));
        Mode(k == "kulmi" ? "lëviz kulmin" : "lëviz brinjën", "konturaLeviz", ContourMode.Move);
        if (k != "kulmi") Mode("shto një pikë këtu", "konturaPike", ContourMode.Point);
        Mode(k switch { "kulmi" => "hark në kulm", "harku" => "ndrysho rrezen", _ => "bëje hark" }, "konturaHark", ContourMode.Arc);
        c.Children.Add(Wrap(_ed.EdgeMode switch
        {
            ContourMode.Point => "Kliko vendin e kulmit të ri.",
            ContourMode.Arc => k == "kulmi" ? "Largoje mausin nga kulmi, ose shkruaj rrezen në cm dhe Enter." : "Tërhiqe mausin nga ana ku del harku dhe kliko, ose shkruaj rrezen në cm dhe Enter.",
            _ => "Kliko vendin e ri, ose shkruaj distancën në cm dhe Enter.",
        }, Ui.Sub, 11));
        if (k is "kulmi" or "harku")
        {
            var b = Ui.Flat(k == "kulmi" ? "Hiq kulmin" : "Drejtoje brinjën"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 6, 0, 0); AutomationProperties.SetAutomationId(b, "konturaHiq");
            b.Click += (_, _) => Guard("KONTURA", () => { if (!_ed.EdgeOnce(k == "kulmi" ? ContourOps.Remove : ContourOps.Line)) Say(_ed.Message); ToolsRow(); RefreshRight(); _cv.Focus(); }); c.Children.Add(b);
        }
        SnapCard();
    }
}
