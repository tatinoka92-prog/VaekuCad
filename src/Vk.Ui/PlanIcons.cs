using System.Windows;
using System.Windows.Media;

namespace Vk.Ui;

/// <summary>Ikonat e vogla (18×14) të mjeteve të vizatimit te Plani i strukturave: e bardhë kur mjeti është i zgjedhur.</summary>
static class PlanIcons
{
    public static FrameworkElement Of(string name, bool on)
    {
        var ink = on ? Colors.White : Ui.Ink; var red = on ? Colors.White : Ui.DarkRed; var fill = on ? Color.FromArgb(90, 255, 255, 255) : Color.FromRgb(214, 210, 202); var g = new DrawingGroup();
        using (var dc = g.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 18, 14));
            Pen P(Color c, double w, bool dash = false) { var p = new Pen(Ui.B(c), w); if (dash) p.DashStyle = new DashStyle(new[] { 2.0, 1.5 }, 0); return p; }
            void R(double x, double y, double w, double h) => dc.DrawRectangle(Ui.B(fill), P(ink, 1), new Rect(x, y, w, h));
            void L(double x1, double y1, double x2, double y2, Color c, double w = 1, bool dash = false) => dc.DrawLine(P(c, w, dash), new Point(x1, y1), new Point(x2, y2));
            switch (name)
            {
                case "kolona": R(4.5, 2.5, 9, 9); foreach (var (x, y) in new[] { (6.5, 4.5), (11.5, 4.5), (6.5, 9.5), (11.5, 9.5) }) dc.DrawEllipse(Ui.B(red), null, new Point(x, y), 1, 1); break;
                case "trau": R(0.5, 4.5, 17, 5); L(2, 8, 16, 8, red, 1.2); R(0.5, 2.5, 3, 9); R(14.5, 2.5, 3, 9); break;
                case "muri": R(0.5, 5.5, 17, 3); L(1.5, 7, 16.5, 7, red, 1); break;
                case "bazamenti": R(7.5, 0.5, 3, 11); R(4.5, 11.5, 10, 2); for (int i = 0; i < 4; i++) L(1, 3 + i * 3, 5, 1 + i * 3, red); L(6, 0.5, 6, 11, red, 1); break;
                case "soleta": R(1.5, 1.5, 15, 11); L(4, 7, 14, 7, red); L(9, 3.5, 9, 10.5, red); break;
                case "hapja": R(0.5, 5.5, 5, 3); R(12.5, 5.5, 5, 3); L(5.5, 7, 12.5, 7, red, 1, true); L(12, 8, 7.5, 13, red); break;
                case "shkalla": { var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(new Point(1, 13), true, true); c.PolyLineTo(new[] { new Point(1, 10.5), new Point(5, 10.5), new Point(5, 7.5), new Point(9, 7.5), new Point(9, 4.5), new Point(13, 4.5), new Point(13, 1.5), new Point(17, 1.5), new Point(17, 4.5) }, true, true); } dc.DrawGeometry(Ui.B(fill), P(ink, 1), s); } L(3, 8, 10, 2.5, red, 1.2); L(10, 2.5, 7.2, 2.7, red, 1.2); L(10, 2.5, 9.4, 5, red, 1.2); break;
                case "vija": L(1, 12, 6, 5, ink, 1.4); { var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(new Point(6, 5), false, false); c.BezierTo(new Point(9, 0), new Point(11, 13), new Point(16.5, 3), true, true); } dc.DrawGeometry(null, P(red, 1.4), s); } foreach (var (x, y) in new[] { (1.0, 12.0), (6.0, 5.0), (16.5, 3.0) }) dc.DrawRectangle(Ui.B(ink), null, new Rect(x - 1.3, y - 1.3, 2.6, 2.6)); break;
                case "carja": R(1.5, 1.5, 15, 11); dc.DrawRectangle(on ? Ui.B(Ui.Red) : Brushes.White, P(red, 1), new Rect(5.5, 4.5, 7, 5)); L(5.5, 4.5, 12.5, 9.5, red); L(12.5, 4.5, 5.5, 9.5, red); break;
            }
        }
        g.Freeze();
        return new System.Windows.Controls.Image { Source = new DrawingImage(g), Width = 18, Height = 14, Stretch = Stretch.None, SnapsToDevicePixels = true, VerticalAlignment = VerticalAlignment.Center };
    }
}
