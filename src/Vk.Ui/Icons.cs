using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Vk.Ui;

/// <summary>
/// Ikonat e ribbon-it VAEKU, të vizatuara me WPF (pa skedarë imazhi): betoni gri, hekuri i kuq i errët
/// (133,0,0) si në fletë. Vizatohen në kanavacë 32×32 dhe shkallëzohen në 16 ose 32 px.
/// </summary>
public static class Icons
{
    public const string Import = "import", Midas = "midas", Info = "info", Style = "style",
        Column = "column", Beam = "beam", Wall = "wall", Slab = "slab", Foundation = "foundation", Stair = "stair", Ramp = "ramp", Pool = "pool", Joist = "joist", Plan = "plan", Survey = "survey",
        Check = "check", Manual = "manual", Edit = "edit", DrawBar = "drawbar", Cut = "cut", Sheet = "sheet", Format = "format",
        Library = "library", Rules = "rules", Table = "table", Links = "links", Detail = "detail",
        ClaudeOn = "claude_on", ClaudeOff = "claude_off";

    static readonly Dictionary<(string, int), ImageSource> Cache = new();

    static readonly Brush Concrete = Frozen(new SolidColorBrush(Color.FromRgb(214, 210, 204)));
    static readonly Brush ConcreteDark = Frozen(new SolidColorBrush(Color.FromRgb(120, 116, 110)));
    static readonly Brush Steel = Frozen(new SolidColorBrush(Color.FromRgb(133, 0, 0)));
    static readonly Brush Ok = Frozen(new SolidColorBrush(Color.FromRgb(30, 140, 60)));
    static readonly Brush Blue = Frozen(new SolidColorBrush(Color.FromRgb(30, 90, 170)));
    static readonly Brush Water = Frozen(new SolidColorBrush(Color.FromRgb(160, 205, 235)));
    static readonly Brush Ink = Frozen(new SolidColorBrush(Color.FromRgb(40, 40, 40)));

    static Brush Frozen(SolidColorBrush b) { b.Freeze(); return b; }
    static Pen P(Brush b, double w) { var p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }

    public static ImageSource Get(string kind, int px)
    {
        if (Cache.TryGetValue((kind, px), out var img)) return img;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(px / 32.0, px / 32.0));
            Draw(dc, kind);
            dc.Pop();
        }
        var bmp = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dv);
        bmp.Freeze();
        Cache[(kind, px)] = bmp;
        return bmp;
    }

    static void Draw(DrawingContext dc, string k)
    {
        var bar = P(Steel, 2.0);
        var thin = P(Steel, 1.2);
        var edge = P(ConcreteDark, 1.0);
        switch (k)
        {
            case Column:
                dc.DrawRectangle(Concrete, edge, new Rect(10, 2, 12, 28));
                dc.DrawLine(bar, new Point(13, 3), new Point(13, 29));
                dc.DrawLine(bar, new Point(19, 3), new Point(19, 29));
                for (double y = 6; y < 29; y += 4) dc.DrawLine(thin, new Point(11.5, y), new Point(20.5, y));
                break;
            case Beam:
                dc.DrawRectangle(Concrete, edge, new Rect(2, 10, 28, 12));
                dc.DrawLine(bar, new Point(3, 13), new Point(29, 13));
                dc.DrawLine(bar, new Point(3, 19), new Point(29, 19));
                for (double x = 5; x < 29; x += 4) dc.DrawLine(thin, new Point(x, 11.5), new Point(x, 20.5));
                break;
            case Wall:
                dc.DrawRectangle(Concrete, edge, new Rect(5, 2, 22, 28));
                for (double x = 9; x < 26; x += 5) dc.DrawLine(thin, new Point(x, 3.5), new Point(x, 28.5));
                for (double y = 7; y < 29; y += 5) dc.DrawLine(thin, new Point(6.5, y), new Point(25.5, y));
                break;
            case Slab:
            {
                var g = Geo((2, 22), (10, 12), (30, 12), (22, 22));
                dc.DrawGeometry(Concrete, edge, g);
                dc.DrawRectangle(ConcreteDark, null, new Rect(2, 22, 20, 3));
                for (double t = 0.2; t < 1; t += 0.2)
                {
                    dc.DrawLine(thin, Lerp((2, 22), (10, 12), t, 0), Lerp((22, 22), (30, 12), t, 0));
                    dc.DrawLine(thin, Lerp((2, 22), (22, 22), t, 0), Lerp((10, 12), (30, 12), t, 0));
                }
                break;
            }
            case Foundation:
                dc.DrawRectangle(Concrete, edge, new Rect(12, 2, 8, 16));
                dc.DrawRectangle(Concrete, edge, new Rect(2, 18, 28, 11));
                dc.DrawLine(bar, new Point(14.5, 3), new Point(14.5, 26));
                dc.DrawLine(bar, new Point(17.5, 3), new Point(17.5, 26));
                dc.DrawLine(bar, new Point(14.5, 26), new Point(9, 26));
                dc.DrawLine(bar, new Point(17.5, 26), new Point(23, 26));
                dc.DrawLine(thin, new Point(4, 27.5), new Point(28, 27.5));
                break;
            case Plan:
            {
                // plani: soleta krem, trarët gri, kolonat portokalli, akset me pikë-vizë
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(243, 237, 226)), edge, new Rect(4, 4, 24, 24));
                var beam = new SolidColorBrush(Color.FromRgb(200, 196, 186));
                foreach (var v in new[] { 6.0, 16, 26 }) { dc.DrawRectangle(beam, null, new Rect(v - 1, 5, 2, 22)); dc.DrawRectangle(beam, null, new Rect(5, v - 1, 22, 2)); }
                var col = new SolidColorBrush(Color.FromRgb(226, 154, 105));
                foreach (var x in new[] { 6.0, 16, 26 })
                    foreach (var y in new[] { 6.0, 16, 26 }) dc.DrawRectangle(col, P(Ink, 0.8), new Rect(x - 2, y - 2, 4, 4));
                var axis = new Pen(Ink, 0.6) { DashStyle = new DashStyle(new[] { 6.0, 2, 1, 2 }, 0) }; axis.Freeze();
                foreach (var v in new[] { 6.0, 16, 26 }) { dc.DrawLine(axis, new Point(v, 0.5), new Point(v, 31.5)); dc.DrawLine(axis, new Point(0.5, v), new Point(31.5, v)); }
                break;
            }
            case Detail:
            {
                // nyja nën lente: betoni, shufrat dhe rrethi i detajit
                dc.DrawGeometry(Concrete, edge, Geo((3, 2), (13, 2), (13, 10), (22, 10), (22, 20), (13, 20), (13, 28), (3, 28)));
                dc.DrawLine(bar, new Point(6, 3), new Point(6, 27)); dc.DrawLine(bar, new Point(10, 3), new Point(10, 27)); dc.DrawLine(thin, new Point(6, 13), new Point(21, 13)); dc.DrawLine(thin, new Point(6, 17), new Point(21, 17));
                dc.DrawEllipse(null, P(Blue, 2), new Point(16, 15), 10.5, 10.5); dc.DrawLine(P(Blue, 3.2), new Point(24, 23), new Point(30, 29));
                break;
            }
            case Survey:
            {
                // piketimi: kolona te kryqi i akseve, pika e topografit
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(226, 154, 105)), edge, new Rect(5, 13, 14, 14));
                var axis = new Pen(Ink, 0.8) { DashStyle = new DashStyle(new[] { 6.0, 2, 1, 2 }, 0) }; axis.Freeze();
                dc.DrawLine(axis, new Point(11, 1), new Point(11, 31)); dc.DrawLine(axis, new Point(1, 21), new Point(31, 21));
                dc.DrawEllipse(Brushes.White, P(Ink, 1.4), new Point(24, 8), 5, 5);
                dc.DrawLine(P(Ink, 1), new Point(17, 8), new Point(31, 8)); dc.DrawLine(P(Ink, 1), new Point(24, 1), new Point(24, 15));
                break;
            }
            case Stair:
            {
                var g = Geo((2, 30), (2, 24), (8, 24), (8, 18), (14, 18), (14, 12), (20, 12), (20, 6), (26, 6), (26, 2), (30, 2), (30, 10), (6, 30));
                dc.DrawGeometry(Concrete, edge, g);
                dc.DrawLine(bar, new Point(5, 28), new Point(29, 6));
                break;
            }
            case Ramp:
            {
                // pllaka e pjerrët mbi dy mure, me shufrën poshtë dhe shigjetën e pjerrësisë
                var g = Geo((2, 28), (30, 12), (30, 17), (2, 31));
                dc.DrawGeometry(Concrete, edge, g);
                dc.DrawRectangle(ConcreteDark, null, new Rect(2, 28, 4, 3));
                dc.DrawLine(bar, new Point(4, 29.4), new Point(29, 15.2));
                dc.DrawGeometry(null, P(Ink, 1.6), Geo(false, (8, 18), (22, 10)));
                dc.DrawGeometry(Ink, null, Geo((22.8, 9.5), (18.6, 9.6), (20.2, 12.4)));
                break;
            }
            case Pool:
            {
                // vaska në prerje: muret + fundi, uji blu, fitilat L
                var g = Geo((2, 6), (7, 6), (7, 23), (25, 23), (25, 6), (30, 6), (30, 29), (2, 29));
                dc.DrawGeometry(Concrete, edge, g);
                dc.DrawRectangle(Water, null, new Rect(7.5, 11, 17, 11.5));
                dc.DrawGeometry(null, bar, Geo(false, (4.5, 8), (4.5, 26.5), (14, 26.5)));
                dc.DrawGeometry(null, bar, Geo(false, (27.5, 8), (27.5, 26.5), (18, 26.5)));
                break;
            }
            case Joist:
            {
                // prerje tërthore: shtresa sipër, dy brinjë me blloqe ndërmjet, hekuri poshtë në brinjë
                var g = Geo((2, 8), (30, 8), (30, 13), (26, 13), (26, 27), (19, 27), (19, 13), (13, 13), (13, 27), (6, 27), (6, 13), (2, 13));
                dc.DrawGeometry(Concrete, edge, g);
                dc.DrawRectangle(Water, null, new Rect(13.6, 13.6, 4.8, 12.8));
                dc.DrawRectangle(Water, null, new Rect(2.2, 13.6, 3.2, 12.8));
                dc.DrawRectangle(Water, null, new Rect(26.6, 13.6, 3.2, 12.8));
                dc.DrawEllipse(Steel, null, new Point(9.5, 24.5), 1.4, 1.4);
                dc.DrawEllipse(Steel, null, new Point(22.5, 24.5), 1.4, 1.4);
                dc.DrawLine(bar, new Point(3, 10.2), new Point(29, 10.2));
                break;
            }
            case Check:
                dc.DrawEllipse(Ok, null, new Point(16, 16), 14, 14);
                dc.DrawGeometry(null, P(Brushes.White, 3.2), Geo(false, (9, 16.5), (14, 21.5), (23.5, 10.5)));
                break;
            case Manual:
                dc.DrawRectangle(Concrete, edge, new Rect(3, 3, 14, 26));
                dc.DrawLine(bar, new Point(7, 4), new Point(7, 28));
                dc.DrawLine(bar, new Point(13, 4), new Point(13, 28));
                // lapsi
                dc.DrawGeometry(Blue, P(Ink, 0.8), Geo((18, 27), (28, 9), (31, 11), (21, 29), (17.5, 30.5)));
                break;
            case Edit:
                // paleta: prerja me shufrat + rreshtat e tabelës
                dc.DrawRectangle(Concrete, edge, new Rect(2, 4, 13, 18));
                foreach (var (x, y) in new[] { (5.0, 7.0), (12.0, 7.0), (5.0, 19.0), (12.0, 19.0), (8.5, 7.0), (8.5, 19.0) })
                    dc.DrawEllipse(Steel, null, new Point(x, y), 1.4, 1.4);
                dc.DrawRectangle(null, P(Steel, 0.9), new Rect(3.5, 5.5, 10, 15));
                dc.DrawRectangle(Brushes.White, P(Ink, 0.8), new Rect(17, 4, 13, 18));
                for (double y = 8; y < 21; y += 4) dc.DrawLine(P(Ink, 0.8), new Point(19, y), new Point(28, y));
                dc.DrawEllipse(Ok, null, new Point(24, 26), 4, 4);
                dc.DrawGeometry(null, P(Brushes.White, 1.2), Geo(false, (22, 26), (23.6, 27.6), (26.4, 24.4)));
                break;
            case DrawBar:
                // shufra e vizatuar me dorë (polilinjë me kthesa) + lapsi
                dc.DrawGeometry(null, P(Steel, 2.6), Geo(false, (3, 10), (3, 24), (24, 24), (24, 16)));
                dc.DrawGeometry(Blue, P(Ink, 0.8), Geo((14, 18), (26, 3), (29, 5), (17, 20), (13.5, 21.5)));
                Txt(dc, "Ø", 9, 14, 9, Ink);
                break;
            case Cut:
                dc.DrawLine(P(Steel, 3), new Point(2, 12), new Point(30, 12));
                foreach (var x in new[] { 11.0, 20.0 }) dc.DrawLine(P(Ink, 1.2), new Point(x, 8), new Point(x, 16));
                dc.DrawLine(P(ConcreteDark, 3), new Point(26, 12), new Point(30, 12));
                Txt(dc, "12 m", 16, 26, 9.5, Ink);
                break;
            case Sheet:
                dc.DrawGeometry(Brushes.White, P(Ink, 1.2), Geo((6, 2), (21, 2), (27, 8), (27, 30), (6, 30)));
                dc.DrawGeometry(null, P(Ink, 1.0), Geo(false, (21, 2), (21, 8), (27, 8)));
                dc.DrawRectangle(Concrete, null, new Rect(9, 11, 5, 15));
                dc.DrawLine(thin, new Point(10.5, 11), new Point(10.5, 26));
                dc.DrawLine(thin, new Point(12.5, 11), new Point(12.5, 26));
                for (double y = 12; y <= 24; y += 4) dc.DrawLine(P(ConcreteDark, 1), new Point(16, y), new Point(24, y));
                break;
            case Library:
                // libri me stafën në kapak
                dc.DrawGeometry(Brushes.White, P(Ink, 1.2), Geo((5, 3), (27, 3), (27, 29), (5, 29)));
                dc.DrawRectangle(Steel, null, new Rect(5, 3, 4, 26));
                dc.DrawRectangle(null, P(Steel, 1.8), new Rect(12.5, 8, 11, 15));
                dc.DrawLine(thin, new Point(13, 8.5), new Point(17, 12.5));
                dc.DrawLine(thin, new Point(15, 7.8), new Point(18.5, 11.3));
                break;
            case Rules:
                // lista e rregullave me shenjën e kontrollit
                dc.DrawRectangle(Brushes.White, P(Ink, 1.2), new Rect(5, 2, 22, 28));
                for (int i = 0; i < 3; i++)
                {
                    double y = 8 + i * 8;
                    dc.DrawGeometry(null, P(i == 2 ? Steel : Ok, 1.8), i == 2 ? Geo(false, (9, y - 2), (13, y + 2)) : Geo(false, (8.5, y), (10.3, y + 2), (13.5, y - 2.5)));
                    if (i == 2) dc.DrawGeometry(null, P(Steel, 1.8), Geo(false, (13, y - 2), (9, y + 2)));
                    dc.DrawLine(P(ConcreteDark, 1.4), new Point(16.5, y), new Point(24, y));
                }
                break;
            case Format:
                dc.DrawRectangle(Brushes.White, P(Ink, 1.0), new Rect(3, 9, 15, 21));
                dc.DrawRectangle(Brushes.White, P(Ink, 1.2), new Rect(11, 2, 18, 26));
                Txt(dc, "A2", 20, 16, 10, Steel);
                break;
            case Table:
                dc.DrawRectangle(Brushes.White, P(Ink, 1.2), new Rect(3, 4, 26, 24));
                dc.DrawRectangle(Steel, null, new Rect(3, 4, 26, 6));
                foreach (double y in new[] { 16.0, 22 }) dc.DrawLine(P(ConcreteDark, 1), new Point(3, y), new Point(29, y));
                foreach (double x in new[] { 11.0, 20 }) dc.DrawLine(P(ConcreteDark, 1), new Point(x, 10), new Point(x, 28));
                break;
            case Links:
                // dy hallka të lidhura
                dc.DrawRoundedRectangle(null, P(Steel, 3), new Rect(3, 11, 15, 10), 5, 5);
                dc.DrawRoundedRectangle(null, P(Ok, 3), new Rect(14, 11, 15, 10), 5, 5);
                break;
            case Import:
                dc.DrawRectangle(Concrete, edge, new Rect(3, 16, 26, 13));
                dc.DrawLine(P(Blue, 3), new Point(16, 2), new Point(16, 19));
                dc.DrawGeometry(Blue, null, Geo((9, 14), (23, 14), (16, 22)));
                break;
            case Midas:
                dc.DrawRectangle(Blue, null, new Rect(2, 4, 28, 24));
                Txt(dc, "M", 16, 16, 18, Brushes.White);
                break;
            case Info:
                dc.DrawEllipse(Blue, null, new Point(16, 16), 14, 14);
                Txt(dc, "i", 16, 16.5, 19, Brushes.White);
                break;
            case Style:
                for (int i = 0; i < 3; i++)
                {
                    double y = 22 - 6 * i;
                    dc.DrawGeometry(i == 2 ? Steel : i == 1 ? ConcreteDark : Concrete, P(Ink, 0.8), Geo((4, y), (16, y - 6), (28, y), (16, y + 6)));
                }
                break;
            case ClaudeOn:
            case ClaudeOff:
            {
                // drita: jeshile e ndezur / e kuqe, me shkëlqim dhe hale të lehtë
                var c = k == ClaudeOn ? Color.FromRgb(46, 184, 76) : Color.FromRgb(214, 40, 40);
                var lite = k == ClaudeOn ? Color.FromRgb(150, 240, 160) : Color.FromRgb(255, 150, 140);
                var halo = new RadialGradientBrush(Color.FromArgb(120, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B));
                dc.DrawEllipse(halo, null, new Point(16, 16), 16, 16);
                var bulb = new RadialGradientBrush(lite, c) { GradientOrigin = new Point(0.35, 0.3), Center = new Point(0.4, 0.35), RadiusX = 0.7, RadiusY = 0.7 };
                dc.DrawEllipse(bulb, P(Ink, 1.2), new Point(16, 16), 10.5, 10.5);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)), null, new Point(12.5, 11.5), 3.6, 2.6);
                break;
            }
            default:
                dc.DrawRectangle(Concrete, edge, new Rect(4, 4, 24, 24));
                break;
        }
    }

    static Point Lerp((double X, double Y) a, (double X, double Y) b, double t, double _) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    static Geometry Geo(params (double X, double Y)[] pts) => Geo(true, pts);

    static Geometry Geo(bool closed, params (double X, double Y)[] pts)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(pts[0].X, pts[0].Y), closed, closed);
            for (int i = 1; i < pts.Length; i++) c.LineTo(new Point(pts[i].X, pts[i].Y), true, true);
        }
        g.Freeze();
        return g;
    }

    static void Txt(DrawingContext dc, string s, double cx, double cy, double size, Brush b)
    {
        var ft = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), size, b, 1.0);
        dc.DrawText(ft, new Point(cx - ft.Width / 2, cy - ft.Height / 2));
    }
}
