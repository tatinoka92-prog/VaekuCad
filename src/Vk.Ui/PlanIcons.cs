using System.Windows;
using System.Windows.Media;

namespace Vk.Ui;

/// <summary>Ikonat e vogla (18×14) të mjeteve të vizatimit te Plani i strukturave: e bardhë kur mjeti është i zgjedhur.</summary>
static class PlanIcons
{
    static readonly Color Soil = Color.FromRgb(214, 200, 168), Pile = Color.FromRgb(226, 154, 104), Steel = Color.FromRgb(70, 72, 84);

    /// <summary>Ikona e madhe (54×28) e një mënyre mbrojtjeje: plani i pilotave ose prerja, si në galerinë e modelit.</summary>
    public static FrameworkElement Dig(string kind)
    {
        var g = new DrawingGroup();
        using (var dc = g.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 54, 28)); var ink = new Pen(Ui.B(Ui.Ink), 0.8);
            void Poly(Color c, Pen? p, params double[] v) { var s = new StreamGeometry(); using (var k = s.Open()) { k.BeginFigure(new Point(v[0], v[1]), true, true); for (int i = 2; i < v.Length; i += 2) k.LineTo(new Point(v[i], v[i + 1]), true, true); } dc.DrawGeometry(Ui.B(c), p, s); }
            void Path(Color c, double w, params double[] v) { var pen = new Pen(Ui.B(c), w); for (int i = 2; i < v.Length; i += 2) dc.DrawLine(pen, new Point(v[i - 2], v[i - 1]), new Point(v[i], v[i + 1])); }
            void O(double x, double y, double r, Color c) => dc.DrawEllipse(Ui.B(c), ink, new Point(x, y), r, r);
            void B(double x, double y, double w, double h, Color c) => dc.DrawRectangle(Ui.B(c), ink, new Rect(x, y, w, h));
            switch (kind)
            {
                case "Slope": Poly(Soil, null, 4, 5, 20, 5, 34, 21, 50, 21, 50, 27, 4, 27); Path(Ui.Ink, 1.2, 4, 5, 20, 5, 34, 21, 50, 21); break;
                case "Berms": Poly(Soil, null, 4, 4, 14, 4, 21, 12, 28, 12, 35, 21, 50, 21, 50, 27, 4, 27); Path(Ui.Ink, 1.2, 4, 4, 14, 4, 21, 12, 28, 12, 35, 21, 50, 21); break;
                case "Berlin": B(9, 12, 36, 3, Color.FromRgb(196, 160, 110)); foreach (double x in new[] { 9.0, 27, 45 }) { Path(Steel, 1.8, x - 4, 7, x + 4, 7); Path(Steel, 1.8, x, 7, x, 20); Path(Steel, 1.8, x - 4, 20, x + 4, 20); } break;
                case "Secant": foreach (double x in new[] { 9.0, 27, 45 }) O(x, 14, 7, Colors.White); foreach (double x in new[] { 18.0, 36 }) O(x, 14, 7, Pile); break;
                case "Tangent": for (int i = 0; i < 4; i++) O(9 + i * 12, 14, 6, Pile); break;
                case "Spaced": for (int i = 0; i < 3; i++) O(9 + i * 18, 14, 6, Pile); break;
                case "TwoRows": for (int i = 0; i < 4; i++) O(7 + i * 12, 8, 5, Pile); for (int i = 0; i < 4; i++) O(13 + i * 12 - (i == 3 ? 1 : 0), 20, 5, Pile); break;
                case "Diaphragm": for (int i = 0; i < 3; i++) B(4 + i * 15.5, 9, 15.5, 10, Pile); break;
                case "SheetPile": Path(Steel, 2.2, 3, 8, 10, 8, 15, 20, 24, 20, 29, 8, 38, 8, 43, 20, 51, 20); break;
                case "Micropiles": for (int i = 0; i < 7; i++) O(6 + i * 7, 14, 2.6, Pile); break;
                case "Jet": for (int i = 0; i < 5; i++) O(9 + i * 9, 14, 7, Color.FromRgb(206, 204, 194)); foreach (double x in new[] { 9.0, 27, 45 }) dc.DrawEllipse(Ui.B(Steel), null, new Point(x, 14), 1.8, 1.8); break;
                case "Nails": Poly(Soil, null, 4, 4, 30, 4, 33, 23, 50, 23, 50, 27, 4, 27); Path(Ui.Ink, 1.6, 30, 4, 33, 23); foreach (double y in new[] { 8.0, 14, 20 }) Path(Ui.Red, 1.3, 31 + (y - 8) * 0.16, y, 11, y + 4); break;
                default: B(5, 3, 44, 6, Color.FromRgb(214, 214, 214)); for (int i = 0; i < 4; i++) { B(7 + i * 10, 9, 10, 15, i % 2 == 0 ? Pile : Soil); dc.DrawText(new FormattedText("1324"[i].ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 8, Ui.B(Ui.Ink), 1), new Point(10 + i * 10, 11)); } break;
            }
        }
        g.Freeze();
        return new System.Windows.Controls.Image { Source = new DrawingImage(g), Width = 54, Height = 28, Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Center };
    }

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
                case "germimi": L(0, 2.5, 5, 2.5, ink); L(13, 2.5, 18, 2.5, ink); L(5, 11, 13, 11, ink); foreach (var x in new[] { 3.5, 12.5 }) { R(x, 1, 2, 12); } L(3.5, 5, 0, 8.5, red, 1.2); L(14.5, 5, 18, 8.5, red, 1.2); break;
                case "carja": R(1.5, 1.5, 15, 11); dc.DrawRectangle(on ? Ui.B(Ui.Red) : Brushes.White, P(red, 1), new Rect(5.5, 4.5, 7, 5)); L(5.5, 4.5, 12.5, 9.5, red); L(12.5, 4.5, 5.5, 9.5, red); break;
            }
        }
        g.Freeze();
        return new System.Windows.Controls.Image { Source = new DrawingImage(g), Width = 18, Height = 14, Stretch = Stretch.None, SnapsToDevicePixels = true, VerticalAlignment = VerticalAlignment.Center };
    }
}
