using Vk.Core.Analysis;
using Vk.Core.Drawing;

namespace Vk.Core.Edit;

public sealed partial class PlanEditor
{
    /// <summary>
    /// Trarët e vizatuar para murit a–b: ku muri shkon përgjatë tyre ai i zëvendëson (si te trari i ri që bie mbi një mur, <see cref="LineDraw.Parts"/>),
    /// dhe brenda pusit të kafazit (<paramref name="pit"/>, mur me mur nën 4 m, si te <see cref="FreeSpans"/>) nuk kalon tra. Trau shkurtohet, ndahet në dy ose hiqet; <paramref name="skip"/> = sa numra
    /// të rinj ka marrë vetë muri.
    /// </summary>
    List<PlanOp> BeamsAway(P2 a, P2 b, double t, List<double[]> zs, List<P2>? pit, int skip, out string note)
    {
        const double Least = 300; note = ""; var gone = new List<Element>(); var ends = new List<(Element E, int End, P2 V)>(); var two = new List<(Element E, double Lo, double Hi, P2 U)>(); var strips = new List<(double Z, double Off, double B)>();
        double wl = (b - a).Len; if (wl < 1) return new(); var d = (b - a) / wl;
        foreach (var e in S.Live.Of(Cat.Beam).Where(e => e.Role.Length == 0 && CurveAxis.Of(e) is null))
        {
            double z = Math.Max(e.P1.Z, e.P2.Z), len = e.PlanLength; if (len < 1 || !zs.Any(q => q[1] >= z - 150 && q[0] <= z - 150)) continue;
            P2 p = e.P1.XY, u = (e.P2.XY - p) / len; double lo = double.MaxValue, hi = double.MinValue; bool along = false; void Take(double s0, double s1) { lo = Math.Min(lo, s0); hi = Math.Max(hi, s1); }
            if (Math.Abs(u.Cross(d)) <= 0.17 && Math.Abs((a - p).Dot(u.Perp) + (b - p).Dot(u.Perp)) / 2 < (t + e.B) / 2 - Math.Min(t, e.B) / 2 + 1)
            { along = true; Take(Math.Min((a - p).Dot(u), (b - p).Dot(u)), Math.Max((a - p).Dot(u), (b - p).Dot(u))); }
            else if (pit is not null) foreach (var (s0, s1) in Inside(pit, p, u, len).Where(x => x.S1 - x.S0 < 4000)) Take(s0 > 1 ? s0 - t / 2 : s0, s1 < len - 1 ? s1 + t / 2 : s1);
            lo = Math.Max(lo, 0); hi = Math.Min(hi, len); if (hi - lo < Least) continue;
            // copa mes faqes së kolonës (a të një muri) dhe murit të ri nën 30 cm nuk është tra: aty kolona dhe muri janë një mbështetje
            double half = along ? 0 : t / 2; bool left = lo - half - Reach(p, u, z) >= Least, right = len - hi - half - Reach(e.P2.XY, u * -1, z) >= Least;
            if (along) strips.Add((z, ((p + e.P2.XY) / 2 - a).Dot(d.Perp), e.B));
            if (!left && !right) gone.Add(e); else if (left && right) two.Add((e, lo, hi, u)); else ends.Add(left ? (e, 2, u * (lo - len)) : (e, 1, u * hi));
        }
        var ops = new List<PlanOp>(); int n = gone.Count + ends.Count + two.Count; if (n == 0) return ops;
        string What(IEnumerable<Element> l) => string.Join(", ", l.Select(S.Name).Distinct().Take(3)) + (l.Select(S.Name).Distinct().Count() > 3 ? " …" : "");
        if (gone.Count > 0) ops.Add(new PlanOp { Kind = PlanKinds.Delete, Ids = gone.Select(e => e.Id).ToList(), Level = Level.Name, Text = $"– {What(gone)}: muri zë vendin e {(gone.Count == 1 ? "tij" : "tyre")}" });
        var ids = S.NewIds(skip + two.Count).Skip(skip).ToList();
        for (int i = 0; i < two.Count; i++)
        {
            var (e, lo, hi, u) = two[i]; ops.Add(new PlanOp { Kind = PlanKinds.Split, Ids = new() { e.Id }, New = new() { ids[i] }, Poly = new() { e.P1.XY + u * hi }, Level = Level.Name, Text = $"{S.Name(e)} ndahet te muri" });
            ends.Add((e, 2, u * (lo - hi)));
        }
        foreach (var g in ends.GroupBy(x => (x.End, X: Math.Round(x.V.X), Y: Math.Round(x.V.Y))))
            ops.Add(new PlanOp { Kind = PlanKinds.Stretch, Ids = g.Select(x => x.E.Id).ToList(), End = g.Key.End, Dx = g.First().V.X, Dy = g.First().V.Y, Alone = true, Level = Level.Name, Text = $"{What(g.Select(x => x.E))}: skaji → muri" });
        ops.AddRange(SlabsTo(a, b, t, strips));
        int cut = ends.Count; note = string.Join(", ", new[] { cut > 0 ? $"{cut} {(cut == 1 ? "tra shkurtohet" : "trarë shkurtohen")} deri te muri" : "", gone.Count > 0 ? $"{gone.Count} {(gone.Count == 1 ? "tra hiqet: muri zë vendin e tij" : "trarë hiqen: muri zë vendin e tyre")}" : "" }.Where(x => x.Length > 0));
        return ops;
    }

    /// <summary>
    /// Soletat që mbaronin te faqja e traut më të gjerë se muri që zuri vendin e tij: skaji vjen te faqja e murit, që soleta të mos mbetet
    /// disa centimetra larg mbështetjes (ose të dalë jashtë saj).
    /// </summary>
    IEnumerable<PlanOp> SlabsTo(P2 a, P2 b, double t, List<(double Z, double Off, double B)> strips)
    {
        double wl = (b - a).Len; var d = (b - a) / wl; var n = d.Perp; if (strips.Count == 0) yield break;
        foreach (var s in S.Live.Of(Cat.Slab).Where(s => s.Outline.Count >= 3 && PlanSheet.KindOf(s) is SlabKind.Solid or SlabKind.Other or SlabKind.JoistOne or SlabKind.JoistCross))
        {
            double z = s.Outline.Max(q => q.Z); var at = strips.Where(x => Math.Abs(x.Z - z) <= 150).ToList(); if (at.Count == 0) continue;
            List<P2> o = s.Outline.Select(q => q.XY).ToList(), res = new(); bool moved = false; var line = new double?[o.Count];
            for (int i = 0; i < o.Count; i++)
            {
                P2 p = o[i], q = o[(i + 1) % o.Count]; if ((q - p).Len < 1 || Math.Abs((q - p).Unit.Cross(d)) > 0.01) continue; double off = ((p + q) / 2 - a).Dot(n), s0 = (p - a).Dot(d), s1 = (q - a).Dot(d);
                if (Math.Abs(off) <= t / 2 + 1 || !at.Any(x => Math.Abs(off - x.Off) <= x.B / 2 + 5) || Math.Min(Math.Max(s0, s1), wl) - Math.Max(Math.Min(s0, s1), 0) < 300) continue;
                line[i] = Math.Sign(off) * t / 2;
            }
            for (int i = 0; i < o.Count; i++)
            {
                P2 p = o[i], q = o[(i + 1) % o.Count]; int prev = (i - 1 + o.Count) % o.Count;
                if (line[i] is not { } to) { if (line[prev] is null) res.Add(p); continue; }
                moved = true; double s0 = (p - a).Dot(d), s1 = (q - a).Dot(d), way = Math.Sign(s1 - s0), off0 = (p - a).Dot(n), off1 = (q - a).Dot(n); P2 On(double x, double y) => a + d * x + n * y;
                // muri më i shkurtër se skaji i soletës: shkallë te fundi i murit; deri 70 cm (kolona, qoshja) skaji lëviz i gjithi
                double w0 = way > 0 ? 0 : wl, w1 = way > 0 ? wl : 0; if ((w0 - s0) * way > 700) { res.Add(p); res.Add(On(w0, off0)); res.Add(On(w0, to)); } else res.Add(Slide(o[prev], p, On(0, to), d));
                if ((s1 - w1) * way > 700) { res.Add(On(w1, to)); res.Add(On(w1, off1)); res.Add(q); } else res.Add(Slide(o[(i + 2) % o.Count], q, On(0, to), d));
            }
            if (!moved) continue; var ring = new List<P2>(); foreach (var q in res) if (ring.Count == 0 || (q - ring[^1]).Len > 1) ring.Add(q); while (ring.Count > 1 && (ring[0] - ring[^1]).Len <= 1) ring.RemoveAt(ring.Count - 1);
            if (ring.Count < 3 || PlanEdit.SelfCuts(ring) || Math.Abs(Geo.Area(ring)) < 0.5 * Math.Abs(Geo.Area(o))) continue;
            yield return new PlanOp { Kind = PlanKinds.Outline, Type = ContourOps.Whole, Ids = new() { s.Id }, Poly = ring.Select(R).ToList(), Level = Level.Name, Text = $"{S.Name(s)}: skaji → faqja e murit" };
        }
        // kulmi rrëshqet mbi brinjën fqinje deri te vija e re; brinja fqinje pothuajse paralele: shkallë
        static P2 Slide(P2 from, P2 v, P2 on, P2 d) { var e = v - from; double c = e.Cross(d); return Math.Abs(c) < 0.17 * e.Len ? v + d.Perp * (on - v).Dot(d.Perp) : from + e * ((on - from).Cross(d) / c); }
    }

    /// <summary>Sa hyn drejt u-së, nga pika q, kolona a muri që mban aty në kuotën z (0: skaji i lirë).</summary>
    double Reach(P2 q, P2 u, double z)
    {
        double most = 0;
        foreach (var c in S.Live.Of(Cat.Column).Where(c => c.Role.Length == 0 && Math.Max(c.P1.Z, c.P2.Z) >= z - 150 && Math.Min(c.P1.Z, c.P2.Z) <= z - 150 && (c.P2.XY - q).Len < 3000))
            if (Beams.ColumnFootprint(c) is var f && Geo.Inside(f, q)) most = Math.Max(most, f.Max(v => (v - q).Dot(u)));
        foreach (var m in S.Live.Of(Cat.Wall).Where(m => m.Role.Length == 0 && Beams.WallTop(S.Live, m) >= z - 150 && m.P1.Z <= z - 150 && m.PlanLength > 1 && Geo.DistToSeg(q, m.P1.XY, m.P2.XY) < m.B / 2))
            most = Math.Max(most, m.B / 2 / Math.Max(0.5, Math.Abs(u.Cross((m.P2.XY - m.P1.XY).Unit))));
        return most;
    }

    /// <summary>Copat e vijës p + u·s (0 ≤ s ≤ len) brenda një konture.</summary>
    static IEnumerable<(double S0, double S1)> Inside(List<P2> poly, P2 p, P2 u, double len)
    {
        var at = new List<double> { 0, len };
        for (int i = 0; i < poly.Count; i++)
        {
            P2 q = poly[i], v = poly[(i + 1) % poly.Count] - q; double cr = u.Cross(v); if (Math.Abs(cr) < 1e-9) continue;
            double s = (q - p).Cross(v) / cr, w = (q - p).Cross(u) / cr; if (w >= 0 && w <= 1 && s > 0 && s < len) at.Add(s);
        }
        at.Sort(); for (int i = 1; i < at.Count; i++) if (at[i] - at[i - 1] > 1 && Geo.Inside(poly, p + u * ((at[i] + at[i - 1]) / 2))) yield return (at[i - 1], at[i]);
    }
}
