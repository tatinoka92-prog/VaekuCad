using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Preview;

/// <summary>
/// Pamja e paletës "Armimi live" si vizatim (për provë pa AutoCAD): titulli, fushat me vlerën dhe "auto / me dorë",
/// prerja live dhe kontrollet ✓/✗ – e njëjta përmbajtje që tregon paleta WPF në AutoCAD.
/// </summary>
public static class PanelMock
{
    public const double W = 150;

    public static (Drawing D, double H) Build(EditView v)
    {
        var d = new Drawing("paleta");
        double y = -8;
        d.Add(new Text(new P2(4, y), 4.2, v.Title, Layers.Title, Bold: true));
        y -= 6;
        string sub = string.Join("  ·  ", new[] { v.Where, v.Section }.Where(x => x.Length > 0));
        if (sub.Length > 0) { d.Add(new Text(new P2(4, y), 2.6, sub, Layers.Text)); y -= 6; }
        bool pass = v.Pass && v.Checks.Count > 0;
        d.Add(new Text(new P2(4, y), 3.4, $"{v.Verdict}   {v.Checks.Count(c => c.Ok)}/{v.Checks.Count} kontrolle", pass ? Layers.Text : Layers.Bar, Bold: true));
        y -= 8;

        Header(d, ref y, "ARMIMI");
        foreach (var g in v.Fields.GroupBy(f => f.Group))
        {
            d.Add(new Text(new P2(4, y), 2.5, g.Key, Layers.Text, Bold: true));
            y -= 4.6;
            foreach (var f in g)
            {
                d.Add(new Text(new P2(7, y + 0.9), 2.2, Cut(f.Label, 52), Layers.Text, Bold: f.Manual));
                var box = new List<P2> { new(92, y - 0.4), new(126, y - 0.4), new(126, y + 3.6), new(92, y + 3.6) };
                d.Add(new PLine(box, true, Layers.Thin));
                d.Add(new Text(new P2(93.5, y + 0.9), 2.3, f.Value.Length > 0 ? Cut(f.Value, 24) : "—", f.Manual ? Layers.Bar : Layers.Text, Bold: f.Manual));
                if (f.Kind != FieldKind.Choice) d.Add(new Text(new P2(128, y + 0.9), 2.0, f.Manual ? "me dorë" : "auto", f.Manual ? Layers.Bar : Layers.Thin));
                y -= 4.8;
            }
            y -= 1;
        }

        Header(d, ref y, "PRERJA (live)");
        var pv = v.Preview;
        if (pv.Items.Count > 0)
        {
            var bb = pv.Extents;
            double f = Math.Min(1.0, Math.Min((W - 12) / bb.W, 95 / bb.H));
            var sc = Scale(pv, f);
            var b2 = sc.Extents;
            d.Add(sc, new P2(6 + (W - 12 - b2.W) / 2 - b2.MinX, y - 2 - b2.MaxY));
            y -= b2.H + 8;
        }

        Header(d, ref y, "KONTROLLET (EC2 / EC8 / MIDAS)");
        foreach (var c in v.Checks.OrderBy(c => c.Ok).Take(26))
        {
            string s = $"{(c.Ok ? "✓" : "✗")} {c.Name}: {c.Value}  ({c.Limit})" + (!c.Ok && c.Fix.Length > 0 ? "  → " + c.Fix : "");
            d.Add(new Text(new P2(5, y), 2.1, Cut(s, 120), c.Ok ? Layers.Text : Layers.Bar, Bold: !c.Ok));
            y -= 3.6;
        }
        if (v.Checks.Count > 26) { d.Add(new Text(new P2(5, y), 2.1, $"… edhe {v.Checks.Count - 26} kontrolle", Layers.Thin)); y -= 3.6; }
        if (v.Drawn.Count > 0)
        {
            y -= 2;
            Header(d, ref y, "HEKURAT E VIZATUAR ME DORË (VKHEKURVIZ)");
            foreach (var l in v.Drawn.Take(8)) { d.Add(new Text(new P2(5, y), 2.1, Cut(l, 120), Layers.Text)); y -= 3.6; }
        }
        foreach (var n in v.Notes.Take(4)) { d.Add(new Text(new P2(5, y), 2.1, Cut("! " + n, 120), Layers.Highlight)); y -= 3.6; }
        y -= 9;
        // butonat
        Button(d, 4, y, 46, "Zbato dhe rivizato", true);
        Button(d, 54, y, 46, "Rikthe automatikun", false);
        y -= 10;
        double H = -y;
        var frame = new List<P2> { new(0, 0), new(W, 0), new(W, y), new(0, y) };
        d.Add(new PLine(frame, true, Layers.FrameThin));
        // zhvendos në kuadrantin pozitiv (SVG)
        var res = new Drawing("paleta");
        res.Add(d, new P2(0, H));
        return (res, H);
    }

    static void Header(Drawing d, ref double y, string s)
    {
        y -= 2;
        d.Add(new Text(new P2(4, y), 2.6, s, Layers.Bar, Bold: true));
        d.Add(new Line(new P2(4, y - 1.2), new P2(W - 4, y - 1.2), Layers.Thin));
        y -= 6;
    }

    static void Button(Drawing d, double x, double y, double w, string s, bool main)
    {
        var r = new List<P2> { new(x, y), new(x + w, y), new(x + w, y + 7), new(x, y + 7) };
        d.Add(new PLine(r, true, main ? Layers.Concrete : Layers.Thin));
        d.Add(new Text(new P2(x + w / 2, y + 3.5), 2.4, s, Layers.Text, HA.Center, VA.Middle, Bold: main));
    }

    static string Cut(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";

    /// <summary>Shkallëzon vizatimin (kuotat mbajnë vlerën e vërtetë).</summary>
    static Drawing Scale(Drawing src, double f)
    {
        if (Math.Abs(f - 1) < 1e-9) return src;
        var d = new Drawing(src.Name);
        P2 S(P2 p) => p * f;
        foreach (var it in src.Items)
            d.Add(it switch
            {
                Line l => l with { A = S(l.A), B = S(l.B) },
                PLine pl => pl with { Pts = pl.Pts.Select(S).ToList(), Width = pl.Width * f },
                Circle c => c with { C = S(c.C), R = c.R * f },
                Text t => t with { At = S(t.At), H = Math.Max(1.6, t.H * f) },
                Dim dm => dm with { A = S(dm.A), B = S(dm.B), Off = dm.Off * f, Scale = dm.Scale / f },
                Hatch h => h with { Boundary = h.Boundary.Select(S).ToList(), Holes = h.Holes.Select(x => (IReadOnlyList<P2>)x.Select(S).ToList()).ToList() },
                _ => it,
            });
        return d;
    }
}
