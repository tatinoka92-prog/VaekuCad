using System.Globalization;
using System.Text;
using Vk.Core;
using Vk.Core.Drawing;

namespace Vk.Preview;

/// <summary>Renderues SVG i vizatimit abstrakt (mm letre → px me 1 mm = 1 njësi SVG).</summary>
public static class Svg
{
    static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    static string Color(string layer)
    {
        var d = Layers.Get(layer);
        return $"#{d.R:X2}{d.G:X2}{d.B:X2}";
    }

    static double Lw(string layer) => Math.Max(0.1, Layers.Get(layer).Lw);

    public static string Render(Drawing d, double w, double h)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"<svg xmlns='http://www.w3.org/2000/svg' width='{F(w)}mm' height='{F(h)}mm' viewBox='0 0 {F(w)} {F(h)}'>");
        sb.AppendLine($"<rect x='0' y='0' width='{F(w)}' height='{F(h)}' fill='white'/>");
        string P(P2 p) => $"{F(p.X)},{F(h - p.Y)}";
        // mbushjet së pari, pastaj vijat, pastaj teksti
        string Ring(IEnumerable<P2> pts) => "M" + string.Join(" L", pts.Select(P)) + " Z";
        // sfondet e bardha të etiketave (VK-PLAN-MASKE) vizatohen në radhë me vijat, që t'i mbulojnë
        foreach (var it in d.Items.OfType<Hatch>().Where(x => x.Layer != Layers.PlanMask))
            sb.AppendLine(it.Holes.Count == 0
                ? $"<polygon points='{string.Join(" ", it.Boundary.Select(P))}' fill='{Color(it.Layer)}' stroke='none'/>"
                : $"<path d='{Ring(it.Boundary)} {string.Join(" ", it.Holes.Select(Ring))}' fill='{Color(it.Layer)}' fill-rule='evenodd' stroke='none'/>");
        foreach (var it in d.Items)
        {
            switch (it)
            {
                case Line l:
                    sb.AppendLine($"<line x1='{F(l.A.X)}' y1='{F(h - l.A.Y)}' x2='{F(l.B.X)}' y2='{F(h - l.B.Y)}' {Stroke(l.Layer)}/>");
                    break;
                case PLine pl:
                    var tag = pl.Closed ? "polygon" : "polyline";
                    var lw = pl.Width > 0 ? pl.Width : Lw(pl.Layer);
                    sb.AppendLine($"<{tag} points='{string.Join(" ", pl.Pts.Select(P))}' fill='none' stroke='{Color(pl.Layer)}' stroke-width='{F(lw)}' stroke-linejoin='round' {Dash(pl.Layer)}/>");
                    break;
                case Circle c:
                    sb.AppendLine(c.Fill
                        ? $"<circle cx='{F(c.C.X)}' cy='{F(h - c.C.Y)}' r='{F(c.R)}' fill='{Color(c.Layer)}'/>"
                        : $"<circle cx='{F(c.C.X)}' cy='{F(h - c.C.Y)}' r='{F(c.R)}' fill='none' {Stroke(c.Layer)}/>");
                    break;
                case Dim dm:
                    DimSvg(sb, dm, h);
                    break;
                case Hatch hm when hm.Layer == Layers.PlanMask:
                    sb.AppendLine($"<polygon points='{string.Join(" ", hm.Boundary.Select(P))}' fill='white' stroke='none'/>");
                    break;
            }
        }
        foreach (var t in d.Items.OfType<Text>()) TextSvg(sb, t, h);
        sb.AppendLine("</svg>");
        return sb.ToString();
    }

    static string Stroke(string layer) => $"stroke='{Color(layer)}' stroke-width='{F(Lw(layer))}' {Dash(layer)}";
    static string Dash(string layer) => Layers.Get(layer).Ltype switch
    {
        "CENTER" => "stroke-dasharray='8,1.5,1.5,1.5'",
        "HIDDEN" => "stroke-dasharray='2,1'",
        "DASHED" => "stroke-dasharray='3,1.5'",
        _ => "",
    };

    static void TextSvg(StringBuilder sb, Text t, double h)
    {
        double fs = t.H / 0.716;   // lartësia e shkronjës së madhe → font-size
        string anchor = t.Ha switch { HA.Left => "start", HA.Center => "middle", _ => "end" };
        // zhvendosja vertikale në koordinatat e tekstit (para rrotullimit)
        double dy = t.Va switch { VA.Bottom => 0, VA.Middle => t.H / 2, _ => t.H };
        double rot = -t.Rot * 180 / Math.PI;
        var x = t.At.X; var y = h - t.At.Y;
        var s = System.Security.SecurityElement.Escape(t.S);
        sb.AppendLine($"<text x='{F(x)}' y='{F(y)}' font-family='Arial, Helvetica, sans-serif' font-size='{F(fs)}' " +
                      $"{(t.Bold ? "font-weight='bold' " : "")}fill='{Color(t.Layer)}' text-anchor='{anchor}' " +
                      $"transform='rotate({F(rot)} {F(x)} {F(y)}) translate(0 {F(dy)})'>{s}</text>");
    }

    static void DimSvg(StringBuilder sb, Dim d, double h)
    {
        var n = d.N; var u = (d.B - d.A).Unit;
        double ext = d.Off >= 0 ? 1.5 : -1.5;
        string L(P2 a, P2 b, string extra = "") =>
            $"<line x1='{F(a.X)}' y1='{F(h - a.Y)}' x2='{F(b.X)}' y2='{F(h - b.Y)}' stroke='black' stroke-width='0.13' {extra}/>";
        sb.AppendLine(L(d.A + n * Math.Sign(d.Off) * 0.8, d.DA + n * ext));
        sb.AppendLine(L(d.B + n * Math.Sign(d.Off) * 0.8, d.DB + n * ext));
        sb.AppendLine(L(d.DA - u * 1.2, d.DB + u * 1.2));
        var tick = (u + n).Unit * 1.0;
        sb.AppendLine(L(d.DA - tick, d.DA + tick).Replace("0.13", "0.35"));
        sb.AppendLine(L(d.DB - tick, d.DB + tick).Replace("0.13", "0.35"));
        var m = (d.DA + d.DB) / 2;
        if (d.Shift != 0)
        {
            // teksti jashtë shenjave: vija e kuotës zgjatet deri te teksti
            m += u * d.Shift;
            var end = d.Shift > 0 ? d.DB : d.DA;
            sb.AppendLine(L(end, m + u * Math.Sign(d.Shift) * TextMetrics.Width(d.Value, d.TextH) / 2));
        }
        double ang = Math.Atan2(u.Y, u.X);
        // teksti mbi vijën, i lexueshëm (nga poshtë ose nga e djathta)
        if (ang > Math.PI / 2 + 1e-6 || ang <= -Math.PI / 2 + 1e-6) ang += Math.PI;
        var up = new P2(-Math.Sin(ang), Math.Cos(ang));
        TextSvg(sb, new Text(m + up * 0.6, d.TextH, d.Value, Layers.Dim, HA.Center, VA.Bottom, ang), h);
    }
}
