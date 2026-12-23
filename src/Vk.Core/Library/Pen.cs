using Vk.Core.Drawing;

namespace Vk.Core.Library;

using Dwg = Vk.Core.Drawing.Drawing;

/// <summary>Vizatim me koordinata reale (mm) mbi fletë: origjina <see cref="O"/> (mm letre) dhe shkalla <see cref="K"/>.</summary>
sealed class Pen
{
    readonly Dwg d;
    public readonly P2 O; public readonly double K;
    public Pen(Dwg d, P2 o, double k) { this.d = d; O = o; K = k; }

    public P2 P(double x, double y) => O + new P2(x, y) * K;
    static List<P2> L((double X, double Y)[] p) => p.Select(q => new P2(q.X, q.Y)).ToList();
    List<P2> M(IEnumerable<P2> p) => p.Select(q => O + q * K).ToList();

    public void Fill(params (double X, double Y)[] p) => d.Add(new Hatch(M(L(p)), Layers.ConcreteFill));
    /// <summary>Beton: mbushje dhe konturë.</summary>
    public void Conc(params (double X, double Y)[] p) { Fill(p); d.Add(new PLine(M(L(p)), true, Layers.Concrete)); }
    public void Rect(double x0, double y0, double x1, double y1, bool edge = true)
    {
        var p = new[] { (x0, y0), (x1, y0), (x1, y1), (x0, y1) };
        if (edge) Conc(p); else Fill(p);
    }
    public void Edge(params (double X, double Y)[] p) => d.Add(new PLine(M(L(p)), false, Layers.Concrete));
    public void Thin(params (double X, double Y)[] p) => d.Add(new PLine(M(L(p)), false, Layers.Thin));

    double W(double dia) => Math.Max(0.3, dia * K);
    public void Path(IReadOnlyList<P2> p, double dia, bool link = false) => d.Add(new PLine(M(p), false, link ? Layers.Stirrup : Layers.Bar, W(dia)));
    /// <summary>Shufër me kthesa të lakuara (mandrina EC2 tab. 8.1N).</summary>
    public void Bar(double dia, params (double X, double Y)[] p) => Path(Bent(dia, p), dia);
    public void Link(double dia, params (double X, double Y)[] p) => Path(Bent(dia, p), dia, true);
    public static List<P2> Bent(double dia, params (double X, double Y)[] p) => Fig.Fillet(L(p), (Rules.Eurocode.Mandrel(dia) + dia) / 2);

    public void Dot(double x, double y, double dia) => d.Add(new Circle(P(x, y), Math.Max(0.28, dia / 2 * K), Layers.BarDot, true));
    public void Dots(double x0, double x1, double step, double y, double dia)
    {
        int n = Math.Max(1, (int)Math.Round((x1 - x0) / step));
        for (int i = 0; i <= n; i++) Dot(x0 + (x1 - x0) * i / n, y, dia);
    }
    public void Dim(double x0, double y0, double x1, double y1, double off, string? text = null) => d.Add(new Dim(P(x0, y0), P(x1, y1), off, 1 / K, Layers.Dim, text));
    public void Txt(double x, double y, string s, double dx = 0, double dy = 0, HA ha = HA.Left, VA va = VA.Middle, double h = 1.9, bool bold = false, double rot = 0) =>
        d.T(P(x, y) + new P2(dx, dy), h, s, Layers.Text, ha, va, rot, bold);
    /// <summary>Etiketë me vijë: nga pika reale deri te zhvendosja (mm letre), teksti në fund.</summary>
    public void Lead(double x, double y, double dx, double dy, string s, bool bold = true)
    {
        var a = P(x, y); var b = a + new P2(dx, dy);
        d.L(a, b, Layers.Thin);
        d.T(b + new P2(dx >= 0 ? 0.8 : -0.8, 0), 1.9, s, Layers.Text, dx >= 0 ? HA.Left : HA.Right, VA.Middle, 0, bold);
    }
    /// <summary>Vija e këputjes së betonit nga (x0, y0) te (x1, y1).</summary>
    public void Break(double x0, double y0, double x1, double y1)
    {
        var a = P(x0, y0); var b = P(x1, y1); var u = (b - a).Unit; var n = u.Perp; var m = (a + b) / 2;
        d.Add(new PLine(new[] { a - u * 1.2, m - u * 1.2, m - u * 0.5 + n * 1.2, m + u * 0.5 - n * 1.2, m + u * 1.2, b + u * 1.2 }, false, Layers.Thin));
    }
}
