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
    }
}
