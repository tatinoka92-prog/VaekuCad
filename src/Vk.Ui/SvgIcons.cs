using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml.Linq;

namespace Vk.Ui;

/// <summary>
/// Ikonat e shiritit dhe figurat e modeleve nga <c>Ikonat.svg</c> (një &lt;symbol&gt; për secilën): vektoriale, pra të qarta në çdo
/// zmadhim të Windows-it. Lexon vetëm pjesën e SVG-së që përdorin ato: path, rect, circle, ellipse, polygon, text dhe g.
/// </summary>
static class SvgIcons
{
    static readonly Lazy<Dictionary<string, XElement>> Symbols = new(() =>
    {
        using var s = typeof(SvgIcons).Assembly.GetManifestResourceStream("Vk.Ui.Ikonat.svg")!;
        return XDocument.Load(s).Root!.Elements().Where(e => e.Name.LocalName == "symbol").ToDictionary(e => (string)e.Attribute("id")!);
    });
    static readonly Dictionary<string, DrawingImage> Cache = new();

    public static bool Has(string id) => Symbols.Value.ContainsKey(id);

    /// <summary>Figura e një ikone me madhësinë e dhënë; e zbehtë kur mjeti është i fikur.</summary>
    public static Image Of(string id, double w, double h)
    {
        // figura mund të dalë pak jashtë kutisë së vet (si te mockup-et): buza shtesë kthehet mbrapsht me margin negativ
        var vb = Nums((string)Symbols.Value[id].Attribute("viewBox")!); double x = Edge * w / vb[2], y = Edge * h / vb[3];
        return new() { Source = Get(id), Width = w + 2 * x, Height = h + 2 * y, Margin = new Thickness(-x, -y, -x, -y), Stretch = Stretch.Uniform, IsHitTestVisible = false };
    }

    const double Edge = 4;

    static DrawingImage Get(string id)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(id, out var d)) return d;
            var e = Symbols.Value[id]; var vb = Nums((string)e.Attribute("viewBox")!); var g = new DrawingGroup();
            using (var dc = g.Open())
            {
                var box = new Rect(vb[0] - Edge, vb[1] - Edge, vb[2] + 2 * Edge, vb[3] + 2 * Edge);
                dc.PushClip(new RectangleGeometry(box)); dc.DrawRectangle(Brushes.Transparent, null, box);
                Draw(dc, e, new Dictionary<string, string>()); dc.Pop();
            }
            g.Freeze(); d = new DrawingImage(g); d.Freeze(); return Cache[id] = d;
        }
    }

    static double[] Nums(string s) => s.Split(new[] { ' ', ',', '(', ')' }, StringSplitOptions.RemoveEmptyEntries).Select(N).ToArray();
    static double N(string s) => double.Parse(s, CultureInfo.InvariantCulture);

    static void Draw(DrawingContext dc, XElement parent, IReadOnlyDictionary<string, string> up)
    {
        foreach (var e in parent.Elements())
        {
            var a = new Dictionary<string, string>(up.Where(x => x.Key != "transform").ToDictionary(x => x.Key, x => x.Value)); foreach (var x in e.Attributes()) a[x.Name.LocalName] = x.Value;
            double V(string k, double d = 0) => a.TryGetValue(k, out var v) ? N(v) : d;
            int pushed = 0;
            if (a.TryGetValue("transform", out var tr))
                foreach (var t in tr.Split(')', StringSplitOptions.RemoveEmptyEntries))
                {
                    var p = t.Trim().Split('('); var n = Nums(p[1]);
                    dc.PushTransform(p[0] == "translate" ? new TranslateTransform(n[0], n[1]) : new RotateTransform(n[0], n.Length > 2 ? n[1] : 0, n.Length > 2 ? n[2] : 0)); pushed++;
                }
            Brush? fill = Paint(a.GetValueOrDefault("fill", "#000"), V("fill-opacity", 1)); var pen = PenOf(a, V("stroke-width", 1));
            switch (e.Name.LocalName)
            {
                case "g": Draw(dc, e, a); break;
                case "path": dc.DrawGeometry(fill, pen, Geometry.Parse((a.GetValueOrDefault("fill-rule") == "evenodd" ? "F0 " : "F1 ") + a["d"])); break;
                case "polygon": dc.DrawGeometry(fill, pen, Geometry.Parse("M" + a["points"] + "Z")); break;
                case "rect": dc.DrawRoundedRectangle(fill, pen, new Rect(V("x"), V("y"), V("width"), V("height")), V("rx"), V("rx")); break;
                case "circle": dc.DrawEllipse(fill, pen, new Point(V("cx"), V("cy")), V("r"), V("r")); break;
                case "ellipse": dc.DrawEllipse(fill, pen, new Point(V("cx"), V("cy")), V("rx"), V("ry")); break;
                case "text":
                {
                    var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, V("font-weight", 400) >= 600 ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);
                    var f = new FormattedText(e.Value, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, V("font-size", 11), fill, 1.0);
                    dc.DrawText(f, new Point(V("x") - (a.GetValueOrDefault("text-anchor") == "middle" ? f.Width / 2 : 0), V("y") - f.Baseline)); break;
                }
            }
            while (pushed-- > 0) dc.Pop();
        }
    }

    static Brush? Paint(string s, double opacity)
    {
        if (s == "none") return null;
        var h = s.TrimStart('#'); if (h.Length == 3) h = string.Concat(h.Select(c => $"{c}{c}"));
        byte B(int i) => Convert.ToByte(h.Substring(i, 2), 16);
        var b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * opacity), B(0), B(2), B(4))); b.Freeze(); return b;
    }

    static Pen? PenOf(IReadOnlyDictionary<string, string> a, double w)
    {
        if (Paint(a.GetValueOrDefault("stroke", "none"), 1) is not { } b) return null;
        var cap = a.GetValueOrDefault("stroke-linecap") == "round" ? PenLineCap.Round : PenLineCap.Flat;
        var p = new Pen(b, w) { StartLineCap = cap, EndLineCap = cap, DashCap = cap, LineJoin = a.GetValueOrDefault("stroke-linejoin") == "round" ? PenLineJoin.Round : PenLineJoin.Miter };
        if (a.TryGetValue("stroke-dasharray", out var d)) p.DashStyle = new DashStyle(Nums(d).Select(x => x / w), 0);   // te WPF ndërprerja matet me trashësinë
        p.Freeze(); return p;
    }
}
