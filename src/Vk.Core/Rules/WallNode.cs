using Vk.Core.Drawing;

namespace Vk.Core.Rules;

/// <summary>
/// Fundi i lirë dhe qoshja e murit mbi pllakë (radieri: nën mur): aty mblidhet ngarkesa dhe pllaka shpohet si te kolona. EC2 nuk jep perimetër për to;
/// merret ai i DIN EN 1992-1-1/NA (NCI te 6.4.1(2) dhe 6.4.3(6)): punon vetëm copa 1.5d e murit nga nyja, perimetri shkon në U rreth fundit dhe nga
/// jashtë te qoshja, me β = 1.35 dhe 1.20.
/// </summary>
public sealed class WallNode
{
    public const double Reach = 1.5, BetaEnd = 1.35, BetaCorner = 1.20;
    /// <summary>Copa e një muri: nga nyja <see cref="Tip"/> në drejtimin U (brenda murit), gjatësia Len.</summary>
    public sealed record Arm(PlanSheet.CutEl Wall, P2 U, double Len, double T);

    /// <summary>Copa e ngarkuar si element prerjeje: drejtkëndëshi i fundit, ose katërkëndëshi i qoshes.</summary>
    public PlanSheet.CutEl At { get; init; } = null!;
    /// <summary>Mesi i faqes së fundit; te qoshja, kulmi i jashtëm.</summary>
    public P2 Tip { get; init; }
    public IReadOnlyList<Arm> Arms { get; init; } = Array.Empty<Arm>();
    public bool Corner => Arms.Count > 1;
    public string Type => Corner ? "qoshe muri" : "fund muri";
    public double Beta => Corner ? BetaCorner : BetaEnd;

    /// <summary>Pjesa e pllakës mbrapa prerjes së copës: perimetri nuk kalon atje.</summary>
    public bool Blind(P2 q) { var v = q - Tip; if (!Corner) return v.Dot(Arms[0].U) > Arms[0].Len; var (s, t) = Skew(v); return s > Arms[0].Len || t > Arms[1].Len; }
    /// <summary>true kur drejtimi shkon brenda murit: aty copa sillet sikur pllaka mbaron.</summary>
    public bool Into(P2 dir) => Arms.Any(a => a.U.Dot(dir) > 0.7);
    (double S, double T) Skew(P2 v) { P2 a = Arms[0].U, b = Arms[1].U; double den = a.Cross(b); return (v.Cross(b) / den, a.Cross(v) / den); }

    static (P2 A, P2 U, double Len, double T) Axis(PlanSheet.CutEl w)
    {
        var q = w.Poly; double l0 = (q[1] - q[0]).Len, l1 = (q[2] - q[1]).Len; var (a, b) = l0 >= l1 ? ((q[0] + q[3]) / 2, (q[1] + q[2]) / 2) : ((q[0] + q[1]) / 2, (q[2] + q[3]) / 2); return (a, (b - a).Unit, (b - a).Len, Math.Min(l0, l1));
    }

    /// <summary>
    /// Nyjet e mureve të drejta (4 pika). Fundi që takon kolonë ose vazhdon te një mur tjetër nuk është i lirë; T dhe kryqi kanë mur në çdo anë. Muri i
    /// vetëm deri 3d kontrollohet i gjithi, si kolonë.
    /// </summary>
    public static List<WallNode> Of(IReadOnlyList<PlanSheet.CutEl> walls, IReadOnlyList<PlanSheet.CutEl> posts, double d)
    {
        var res = new List<WallNode>(); var ax = walls.Select(Axis).ToList(); double full = Reach * d; var seen = new HashSet<(int, int, long, long)>();
        for (int i = 0; i < walls.Count; i++)
        {
            var w = ax[i]; if (w.Len < 300) continue;
            foreach (int end in new[] { 0, 1 })
            {
                var e = end == 0 ? w.A : w.A + w.U * w.Len; var u = end == 0 ? w.U : w.U * -1; if (posts.Any(x => Geo.Inside(x.Poly, e) || Geo.DistToPoly(x.Poly, e) < 60)) continue;
                // muret që prekin fundin: boshti deri te boshti, ose muri tjetër që mbaron te faqja e këtij
                var side = u.Perp * (w.T / 2); var last = Piece(new() { e - side, e + side, e + side + u * w.T, e - side + u * w.T }, "", ""); var met = Enumerable.Range(0, walls.Count).Where(k => k != i && Meet(last, walls[k])).ToList();
                if (met.Count == 0)
                {
                    bool alone = !walls.Where((_, k) => k != i).Any(x => Meet(x, walls[i])); if (alone && w.Len <= 2 * full) continue; double l = Math.Min(full, w.Len / 2); var n = u.Perp * (w.T / 2);
                    res.Add(new() { Tip = e, Arms = new[] { new Arm(walls[i], u, l, w.T) }, At = Piece(new() { e - n, e + n, e + n + u * l, e - n + u * l }, Marks(new[] { walls[i].Mark }), walls[i].Id) }); continue;
                }
                // qoshja: edhe muri tjetër mbaron aty; numërohet një herë
                // pjesa e shkurtër pranë derës: skaji te dera nuk e prek vetë murin tjetër, qoshja është te skaji i kundërt
                if (met.Count > 1) continue; int o = met[0]; if (!Geo.Inside(walls[o].Poly, e) && Geo.DistToPoly(walls[o].Poly, e) > 60) continue; var v = ax[o]; double x = (e - v.A).Dot(v.U), near = Math.Max(w.T, v.T) + 60; bool at0 = x < near, at1 = x > v.Len - near; if (at0 == at1) continue;
                var u2 = at0 ? v.U : v.U * -1; double sin = u.Cross(u2); if (Math.Abs(sin) < 0.8) continue; var e2 = at0 ? v.A : v.A + v.U * v.Len; if ((e - e2).Len > near + v.T || posts.Any(p => Geo.Inside(p.Poly, e2) || Geo.DistToPoly(p.Poly, e2) < 60)) continue;
                // faqet e jashtme priten te kulmi: muri 1 nga ana e kundërt me u2, muri 2 nga ana e kundërt me u
                P2 n1 = u.Perp * (u.Perp.Dot(u2) > 0 ? -1 : 1), n2 = u2.Perp * (u2.Perp.Dot(u) > 0 ? -1 : 1), p1 = e + n1 * (w.T / 2), p2 = e2 + n2 * (v.T / 2); var tip = p1 + u * ((p2 - p1).Cross(u2) / sin);
                if (!seen.Add((Math.Min(i, o), Math.Max(i, o), (long)Math.Round(tip.X / 50), (long)Math.Round(tip.Y / 50)))) continue; double la = Math.Min(full, w.Len / 2), lb = Math.Min(full, v.Len / 2);
                res.Add(new() { Tip = tip, Arms = new[] { new Arm(walls[i], u, la, w.T), new Arm(walls[o], u2, lb, v.T) }, At = Piece(new() { tip, tip + u * la, tip + u * la + u2 * lb, tip + u2 * lb }, Marks(new[] { walls[i].Mark, walls[o].Mark }), walls[i].Id) });
            }
        }
        return res;
    }

    /// <summary>Marka e disa mureve bashkë: kafazi me emrin e vet, pastaj "M1+M2" ose "M1…M6".</summary>
    public static string Marks(IEnumerable<string> marks)
    {
        var l = marks.Where(m => m.Length > 0).Distinct().OrderBy(m => m, Analysis.NaturalComparer.Instance).Select(m => m.IndexOf(" – ", StringComparison.Ordinal) is > 0 and var i ? m[..i] : m).Distinct().ToList(); return l.Count > 2 ? $"{l[0]}…{l[^1]}" : string.Join("+", l);
    }
    static PlanSheet.CutEl Piece(List<P2> q, string mark, string id) { if (Geo.Area(q) < 0) q.Reverse(); return new(q, false, mark, "", Geo.Centroid(q), false, "", false) { Id = id }; }
    static bool Meet(PlanSheet.CutEl a, PlanSheet.CutEl b) => a.Poly.Any(v => Geo.Inside(b.Poly, v) || Geo.DistToPoly(b.Poly, v) <= 60) || b.Poly.Any(v => Geo.Inside(a.Poly, v) || Geo.DistToPoly(a.Poly, v) <= 60);

    /// <summary>
    /// Sipërfaqja e pllakës (m²) që e ka copën mbështetjen më të afërt: ngarkesa e saj hyn aty. Te qoshja numërohet jashtë këndit; brenda tij vetëm vetë
    /// katërkëndëshi, sepse pjesa tjetër shkon te faqet e brendshme.
    /// </summary>
    /// <param name="others">Mbështetjet e tjera; ato që mbulojnë copat hiqen vetë.</param>
    public double Tributary(Func<P2, bool> solid, IEnumerable<IReadOnlyList<P2>> others, double far = 6000, double g = 150)
    {
        List<P2> Rect(Arm a, double s0, double s1) { var (o, u, len, t) = Axis(a.Wall); bool from = u.Dot(a.U) > 0; var e = from ? o : o + u * len; double k = (e - Tip).Dot(a.U); var n = a.U.Perp * (t / 2); return new() { e + a.U * (s0 - k) - n, e + a.U * (s0 - k) + n, e + a.U * (s1 - k) + n, e + a.U * (s1 - k) - n }; }
        double Whole(Arm a) { var (_, _, len, _) = Axis(a.Wall); return len; } var mine = Arms.Select(a => (P: Rect(a, 0, a.Len), Tail: Whole(a) > a.Len + 50 ? Rect(a, a.Len, Whole(a)) : null)).ToList();
        var box = new Box(Tip.X - far, Tip.Y - far, Tip.X + far, Tip.Y + far); var rest = others.Where(o => o.Count > 2 && !mine.Any(m => Geo.Inside(o, Geo.Centroid(m.P)))).Where(o => Geo.BoundsOf(o).Inflate(far).Overlaps(box)).Concat(mine.Where(m => m.Tail is not null).Select(m => (IReadOnlyList<P2>)m.Tail!)).ToList();
        int k = (int)Math.Ceiling(far / g), n = 0;
        for (int i = -k; i < k; i++)
            for (int j = -k; j < k; j++)
            {
                var q = Tip + new P2((i + 0.5) * g, (j + 0.5) * g); if (!solid(q)) continue; if (Corner) { var (s, t) = Skew(q - Tip); if (s > 0 && t > 0) { if (s <= Arms[0].Len && t <= Arms[1].Len) n++; continue; } }
                double d0 = mine.Min(m => Geo.Inside(m.P, q) ? 0 : Geo.DistToPoly(m.P, q)); if (d0 <= 0) { n++; continue; } if (rest.Any(o => Geo.Inside(o, q) || Geo.DistToPoly(o, q) < d0 - 1e-6)) continue; n++;
            }
        return n * g * g / 1e6;
    }
}
