using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Forma e rampës së re: e drejtë, me një kthesë, kthesë 180°, spirale, ose polilinjë me kthesë në çdo kulm.</summary>
public enum RampForm { Line, Corner, Turn, Spiral, Poly }

/// <summary>Muret anash: në dy anët, vetëm jashtë kthesës, ose pa mure (mbi tokë, mes mureve që janë).</summary>
public enum RampSides { Both, Outer, None }

/// <summary>Çfarë klikohet: vija e mesit, skaji i majtë ose skaji i djathtë (në drejtimin e vizatimit).</summary>
public enum RampLine { Mid, Left, Right }

/// <summary>Parametrat e rampës së re; gjatësitë në mm, rrezja është ajo e skajit të jashtëm.</summary>
public sealed record RampSpec(double W = 3500, double T = 200, double R = 8000, RampSides Sides = RampSides.Both, double WallT = 250, bool Cut = true);

/// <summary>Një copë e vijës së mesit: e drejtë (C = null) ose hark me qendrën C dhe këndin Sweep (radianë, + majtas).</summary>
public readonly record struct RampPiece(P2 A, P2 B, P2? C = null, double Sweep = 0)
{
    public double Rm => C is { } c ? (A - c).Len : 0;
    public double Len => C is null ? (B - A).Len : Rm * Math.Abs(Sweep);
    /// <summary>Pika te pjesa t (0–1) dhe largësia w majtas vijës së mesit.</summary>
    public P2 At(double t, double w = 0)
    {
        if (C is not { } c) return A + (B - A) * t + (B - A).Unit.Perp * w;
        var u = (A - c).Rot(Sweep * t); return c + u.Unit * (Rm - Math.Sign(Sweep) * w);
    }
    public P2 Dir(double t) => C is not { } c ? (B - A).Unit : (A - c).Rot(Sweep * t).Unit.Perp * Math.Sign(Sweep);
}

/// <summary>
/// Rampa e vizatuar (Urimi, PDF "Rampë e re"): nga vija e mesit dalin copat e pjerrëta, si dyshemetë e pjerrëta të Revit-it, muret anash
/// dhe hapja në soletën sipër. Kalimet e pjerrësisë, makinën dhe hekurin i nxjerr <see cref="RampDesign"/>, njësoj si te fleta K-RA.
/// </summary>
public sealed class RampPlan
{
    public List<RampPiece> Pieces { get; } = new();
    public RampSpec Spec { get; init; } = new();
    /// <summary>Kuota ku nis dhe ku mbaron vija e vizatuar.</summary>
    public double Z0 { get; init; }
    public double Z1 { get; init; }
    /// <summary>Kthesa nuk e mori rrezen e kërkuar: rrezja më e vogël e jashtme që doli.</summary>
    public double? Tight { get; internal set; }
    /// <summary>Muret që ishin aty dhe e mbajnë rampën (<see cref="Elements"/>).</summary>
    public int Held { get; private set; }
    public double Length => Pieces.Sum(p => p.Len);
    public double Slope => Length > 1 ? Math.Abs(Z1 - Z0) / Length : 0;
    /// <summary>Kthesa në tërësi: + majtas; ana e jashtme është e kundërta.</summary>
    public double Turning => Pieces.Sum(p => p.Sweep);

    /// <summary>Harku në korda me shigjetë rreth 1 cm, që skaji i rampës dhe faqja e murit të bien mbi njëra-tjetrën.</summary>
    int Steps(RampPiece p) => p.C is null ? 1 : Math.Max(6, (int)Math.Ceiling(Math.Abs(p.Sweep) / Math.Clamp(2 * Math.Acos(Math.Clamp(1 - 10 / (p.Rm + Spec.W / 2), -1, 1)), 0.05, Math.PI / 18)));

    IEnumerable<(RampPiece P, double S0)> Along() { double s = 0; foreach (var p in Pieces) { yield return (p, s); s += p.Len; } }
    double Z(double s) => Z0 + (Z1 - Z0) * Math.Clamp(s / Math.Max(1, Length), 0, 1);

    /// <summary>Kontura e çdo cope me kuotat e saj.</summary>
    public List<List<P3>> Outlines() => Along().Select(x =>
    {
        int n = Steps(x.P); double w = Spec.W / 2; var res = new List<P3>();
        P3 At(int i, double side) { double t = (double)i / n; var q = x.P.At(t, side); return new P3(Math.Round(q.X, 1), Math.Round(q.Y, 1), Math.Round(Z(x.S0 + x.P.Len * t), 1)); }
        for (int i = 0; i <= n; i++) res.Add(At(i, -w)); for (int i = n; i >= 0; i--) res.Add(At(i, w)); return res;
    }).ToList();

    /// <summary>Boshti i murit anash një cope: majtas (+1) ose djathtas (−1), me korda si skaji i rampës.</summary>
    List<P2> Side(RampPiece p, int side, double t0, double t1)
    {
        double w = side * (Spec.W / 2 + Spec.WallT / 2); int n = Steps(p); if (p.C is null) return new() { p.At(t0, w), p.At(t1, w) };
        var ts = Enumerable.Range(0, n + 1).Select(i => (double)i / n).Where(t => t > t0 + 1e-6 && t < t1 - 1e-6).Prepend(t0).Append(t1); return ts.Select(t => p.At(t, w)).ToList();
    }

    // ================================================================= vija e mesit

    /// <summary>
    /// Vija e mesit për pikat e klikuara; null me arsyen kur nuk del rampë. Te spiralja pika e parë është qendra, e dyta fillimi, dhe këndi
    /// (gradë, + majtas) vjen nga paneli.
    /// </summary>
    public static (RampPlan? Plan, string Why) Of(RampForm form, IReadOnlyList<P2> pts, RampSpec s, RampLine line, double z0, double z1, double sweep = 360)
    {
        var r = new RampPlan { Spec = s, Z0 = z0, Z1 = z1 }; double rm = s.R - s.W / 2, off = line switch { RampLine.Left => -s.W / 2, RampLine.Right => s.W / 2, _ => 0 };
        if (Math.Abs(z1 - z0) < 200) return (null, "zgjidh dy kate me kuota të ndryshme"); if (form is not (RampForm.Line or RampForm.Spiral) && rm < s.W / 2 + 200) return (null, $"rrezja e jashtme duhet të paktën {Cm(s.W + 200)} cm për këtë gjerësi");
        if (form == RampForm.Spiral)
        {
            if (pts.Count < 2) return (null, ""); double a = sweep * Math.PI / 180, r0 = (pts[1] - pts[0]).Len - Math.Sign(a) * off; if (Math.Abs(sweep) < 30) return (null, "këndi i spirales duhet të paktën 30°");
            if (r0 < s.W / 2 + 200) return (null, $"fillimi duhet të paktën {Cm(s.W / 2 + 200)} cm larg qendrës"); int n = (int)Math.Ceiling(Math.Abs(sweep) / 180 - 1e-6); var u = (pts[1] - pts[0]).Unit * r0;
            for (int i = 0; i < n; i++) r.Pieces.Add(new RampPiece(pts[0] + u.Rot(a * i / n), pts[0] + u.Rot(a * (i + 1) / n), pts[0], a / n)); return (r, "");
        }
        if (form == RampForm.Turn)
        {
            if (pts.Count < 2 || (pts[1] - pts[0]).Len < 500) return (null, ""); var d = (pts[1] - pts[0]).Unit; P2 a = pts[0] + d.Perp * off, b = pts[1] + d.Perp * off; int side = pts.Count > 2 && d.Cross(pts[2] - pts[1]) < 0 ? -1 : 1;
            var c = b + d.Perp * (side * rm); var e = c + d.Perp * (side * rm); double back = pts.Count > 2 ? (pts[2] - e).Dot(d * -1) : (b - a).Len;
            r.Pieces.Add(new RampPiece(a, b)); r.Pieces.Add(new RampPiece(b, e, c, side * Math.PI)); if (back > 300) r.Pieces.Add(new RampPiece(e, e - d * back)); return (r, "");
        }
        var p = new List<P2>(); foreach (var q in form == RampForm.Line ? pts.Take(2) : pts) if (p.Count == 0 || (q - p[^1]).Len > 50) p.Add(q); if (p.Count < 2) return (null, "");
        if (off != 0) p = Shift(p, off); var ends = new double[p.Count];                    // sa e shkurton kthesa çdo brinjë
        double Tan(int i) { var (u, v) = ((p[i] - p[i - 1]).Unit, (p[i + 1] - p[i]).Unit); return Math.Tan(Math.Acos(Math.Clamp(u.Dot(v), -1, 1)) / 2); }
        for (int i = 1; i + 1 < p.Count; i++) { double t = Tan(i); if (t > 20) return (null, "kthesa 180° ka formën e vet: zgjidhe te galeria"); ends[i] = t < 0.02 ? 0 : t * rm; }
        // dy kthesa afër njëra-tjetrës e ndajnë brinjën sipas nevojës së tyre
        for (int i = 1; i < p.Count; i++) { double l = (p[i] - p[i - 1]).Len, sum = ends[i - 1] + ends[i]; if (sum > l) { double k = l / sum; ends[i - 1] *= k; ends[i] *= k; } }
        // copa e drejtë më e shkurtër se 50 cm para ose pas një kthese nuk armohet dot më vete: kthesa zgjatet pak dhe e merr ajo
        double Rest(int i) => (p[i] - p[i - 1]).Len - ends[i - 1] - ends[i];
        for (int i = 1; i < p.Count; i++)
        {
            if (Rest(i) is not (> 1 and < 500)) continue;
            foreach (int c in new[] { i - 1, i }.Where(c => c > 0 && c + 1 < p.Count && ends[c] > 0))
            {
                int other = c == i ? i + 1 : i - 1; double free = Rest(other), add = Rest(i) / (c == i - 1 && i + 1 < p.Count && ends[i] > 0 ? 2 : 1);
                if (free - add is <= 1 or >= 500) ends[c] += Math.Min(add, Math.Max(0, free));
            }
        }
        P2 at = p[0];
        for (int i = 1; i < p.Count; i++)
        {
            var u = (p[i] - p[i - 1]).Unit; var stop = p[i] - u * ends[i]; if ((stop - at).Dot(u) > 1) r.Pieces.Add(new RampPiece(at, stop)); at = stop; if (i + 1 == p.Count || ends[i] <= 0) continue;
            var v = (p[i + 1] - p[i]).Unit; double ang = Math.Atan2(u.Cross(v), u.Dot(v)), rr = ends[i] / Math.Tan(Math.Abs(ang) / 2); if (rr < s.W / 2 + 150) return (null, "brinja është e shkurtër për kthesën: largoje kulmin");
            if (rr < rm - 20) r.Tight = Math.Min(r.Tight ?? 1e9, rr + s.W / 2); var c = at + u.Perp * (Math.Sign(ang) * rr); var end = p[i] + v * ends[i]; r.Pieces.Add(new RampPiece(at, end, c, ang)); at = end;
        }
        return r.Length < 1000 ? (null, "") : (r, "");
    }

    /// <summary>Polilinja e zhvendosur majtas me w (+), me kulmet te kryqëzimi i brinjëve.</summary>
    static List<P2> Shift(List<P2> p, double w) => p.Select((q, i) =>
    {
        P2? a = i > 0 ? (q - p[i - 1]).Unit : null, b = i + 1 < p.Count ? (p[i + 1] - q).Unit : null; if (a is null || b is null) return q + (a ?? b)!.Value.Perp * w;
        var m = a.Value.Perp + b.Value.Perp; return m.Len < 0.05 ? q + a.Value.Perp * w : q + m.Unit * (w / Math.Max(0.2, m.Unit.Dot(a.Value.Perp)));
    }).ToList();

    static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");

    // ================================================================= elementet

    /// <summary>
    /// Copat e rampës dhe muret anash, kat për kat. Aty ku ka tashmë një mur (bazamenti, kafazi) ai mban rampën dhe muri i ri nuk vihet.
    /// </summary>
    public List<Element> Elements(VkProject p, string tower = "")
    {
        var res = new List<Element>(); double t = Spec.T; var held0 = new HashSet<string>();
        foreach (var o in Outlines()) res.Add(new Element { Id = "", Cat = Cat.Slab, Type = $"Rampë {Cm(t)}", B = t, Outline = o });
        if (Spec.Sides == RampSides.None) return res; double lo = Math.Min(Z0, Z1), hi = Math.Max(Z0, Z1); var zs = p.LevelsOf(tower).Select(l => l.Elev).Where(z => z > lo + 100 && z < hi - 100).Append(lo).Append(hi).OrderBy(z => z).ToList();
        string Name(double z) => PlanSheet.LevelOf(z, p.LevelsOf(tower))?.Name ?? ""; int outer = Turning > 0.05 ? -1 : 1;
        for (int k = 1; k < zs.Count; k++)
        {
            double a = zs[k - 1], b = zs[k]; var there = p.Of(Cat.Wall).Where(w => { double z = Math.Min(w.P1.Z, w.P2.Z); return z < b - 300 && z + w.H > a + 300; }).Select(w => (Axis: w.Path is { Count: > 1 } l ? l.Select(q => q.XY).ToList() : new List<P2> { w.P1.XY, w.P2.XY }, T: w.B > 0 ? w.B : 250, w.Id)).ToList();
            foreach (int side in new[] { 1, -1 })
            {
                if (Spec.Sides == RampSides.Outer && side != outer && Math.Abs(Turning) > 0.05) continue; var run = new List<(RampPiece P, double T0, double T1)>();
                var own = new List<List<P2>>();     // spiralja me më shumë se një rrotullim: muri i rrotullimit të parë i mban edhe të tjerat, nuk vihet dy herë
                foreach (var x in Pieces)
                {
                    double w = Spec.W / 2 + Spec.WallT / 2; int n = Math.Max(1, (int)Math.Round(x.Len / 100)); int from = -1;
                    bool Held(double u) { var q = x.At(u, side * w); var d = x.Dir(u); bool at = own.Any(l => Enumerable.Range(1, l.Count - 1).Any(i => Analysis.Columns.DistToSeg(q, l[i - 1], l[i]) < 20)); foreach (var o in there) if (On(o.Axis, o.T)) { at = true; held0.Add(o.Id); } return at; bool On(List<P2> axis, double ot) { double best = 1e9; P2 dir = default; for (int i = 1; i < axis.Count; i++) { double z = Analysis.Columns.DistToSeg(q, axis[i - 1], axis[i]); if (z < best) { best = z; dir = (axis[i] - axis[i - 1]).Unit; } } return best < ot / 2 + Spec.WallT / 2 + 60 && Math.Abs(dir.Dot(d)) > 0.9; } }
                    for (int i = 0; i <= n; i++)
                    {
                        bool held = i == n || Held((i + 0.5) / n); if (!held && from < 0) from = i;
                        if (held && from >= 0) { if ((i - from) * x.Len / n > 400) run.Add((x, (double)from / n, (double)i / n)); from = -1; }
                    }
                    own.AddRange(run.Where(v => v.P == x).Select(v => Side(x, side, v.T0, v.T1)));
                }
                foreach (var (x, t0, t1) in run)
                {
                    var l = Side(x, side, t0, t1); res.Add(new Element
                    {
                        Id = "", Cat = Cat.Wall, Type = $"Mur rampe {Cm(Spec.WallT)}", B = Spec.WallT, H = b - a, P1 = new P3(R(l[0].X), R(l[0].Y), a), P2 = new P3(R(l[^1].X), R(l[^1].Y), a), BaseLevel = Name(a), TopLevel = Name(b),
                        Path = l.Count > 2 ? l.Select(q => new P3(R(q.X), R(q.Y), a)).ToList() : null,
                    });
                }
            }
        }
        Held = held0.Count; return res; static double R(double v) => Math.Round(v, 1);
    }

    // ================================================================= hapja në soletën sipër

    /// <summary>
    /// Hapjet që u duhen rampave: pjesa e tyre ku nën soletën e katit sipër mbeten më pak se lartësia e lirë. Copat që vazhdojnë njëra-tjetrën
    /// japin një hapje të vetme; soletat e tjera nuk preken.
    /// </summary>
    internal static List<StairPlan.Shaft> Shafts(VkProject p, IEnumerable<string> ids, double head)
    {
        var res = new List<StairPlan.Shaft>(); var want = ids.ToHashSet(); var all = p.Of(Cat.Slab).Where(RampDesign.IsRamp).ToList(); var seen = new HashSet<string>();
        foreach (var e0 in all.Where(e => want.Contains(e.Id)))
        {
            if (!seen.Add(e0.Id)) continue; var g = new List<Element> { e0 };
            for (int i = 0; i < g.Count; i++) foreach (var o in all) if (!seen.Contains(o.Id) && Joined(g[i], o)) { seen.Add(o.Id); g.Add(o); }
            string key = string.Join(",", g.Select(e => e.Id).OrderBy(x => x, StringComparer.Ordinal)); var cut = new List<(double Z, List<P2> P)>();
            foreach (var e in g)
            {
                double top = e.Outline.Max(q => q.Z); if (p.Levels.Where(l => l.Elev > top - 200).OrderBy(l => l.Elev).FirstOrDefault() is not { } lv) continue; var box = Geo.BoundsOf(e.Outline.Select(q => q.XY));
                var over = p.Of(Cat.Slab).Where(s => s.Outline.Count > 2 && Math.Abs(s.Outline.Max(q => q.Z) - lv.Elev) <= 200 && !RampDesign.IsRamp(s) && Geo.BoundsOf(s.Outline.Select(q => q.XY)).Overlaps(box)).ToList(); if (over.Count == 0) continue;
                if (Above(e, lv.Elev - over.Max(s => s.B > 0 ? s.B : 200) - head) is { Count: > 2 } o) cut.Add((lv.Elev, o));
            }
            foreach (var z in cut.GroupBy(c => c.Z)) foreach (var l in Region2.Union(z.Select(c => Region2.Of(c.P))).Where(l => Geo.Area(l) > 5e4)) res.Add(new StairPlan.Shaft(key, z.Key, Geo.Clean(l), "", g[0].Id) { For = "rampën" });
        }
        return res;
        static bool Joined(Element a, Element b) => a.Outline.Count(q => b.Outline.Any(o => (o.XY - q.XY).Len < 30 && Math.Abs(o.Z - q.Z) < 50)) >= 2;
    }

    /// <summary>Pjesa e rampës mbi kuotën z; null kur është e gjitha poshtë saj.</summary>
    static List<P2>? Above(Element e, double z)
    {
        var o = e.Outline; if (o.Max(q => q.Z) <= z + 1) return null; if (o.Min(q => q.Z) >= z) return Geo.Clean(o.Select(q => q.XY).ToList());
        if (RampArc.Of(o) is { } a)
        {
            double t0 = 0; for (int i = 0; i <= 200; i++) if (a.Z(i / 200.0) >= z) { t0 = Math.Max(0, (i - 1) / 200.0); break; }
            // kulmet e vetë konturës pas prerjes, që hapja të bjerë fiks te skaji i rampës
            var ring = o.Select(q => (Q: q.XY, T: a.T(q.XY), R: (q.XY - a.C).Len)).Where(q => q.T > t0 + 1e-4).ToList(); bool Out((P2 Q, double T, double R) q) => q.R > a.Rm;
            return Geo.Clean(ring.Where(Out).OrderBy(q => q.T).Select(q => q.Q).Prepend(a.At(t0, a.R1)).Concat(ring.Where(q => !Out(q)).OrderByDescending(q => q.T).Select(q => q.Q)).Append(a.At(t0, a.R0)).ToList());
        }
        var res = new List<P2>();
        for (int i = 0; i < o.Count; i++)
        {
            P3 p = o[i], q = o[(i + 1) % o.Count]; if (p.Z >= z) res.Add(p.XY); if ((p.Z - z) * (q.Z - z) < 0) res.Add(p.XY + (q.XY - p.XY) * ((z - p.Z) / (q.Z - p.Z)));
        }
        return Geo.Clean(res);
    }
}
