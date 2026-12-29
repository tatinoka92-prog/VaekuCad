using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>Ngarkesa e një pilote nën radier (kN, shtypja pozitive).</summary>
/// <param name="N">Më e madhja e gjendjes së fundit; te tërmeti pjesa e tij është shumëzuar me γRd·Ω të themelit të përbashkët (EC8 4.4.2.6(8)).</param>
/// <param name="Min">Më e vogla: negative = pilota tërhiqet.</param>
/// <param name="Low">Pjesa që është gjithmonë aty (ngarkesat pa tërmetin): kaq i heq pilota shpimit të kolonës që ka sipër.</param>
/// <param name="Serve">Në shfrytëzim: krahasohet me aftësinë e raportit gjeologjik.</param>
/// <param name="Midas">Reaksioni i vërtetë i analizës; përndryshe ngarkesat e planeve të shpërndara mbi pilota.</param>
public sealed record PileAct(double N, double Min, double Low, double Serve, string Combo, bool Midas);

/// <summary>Një pikë e ngarkesës mbi radier: gjendja e fundit, shfrytëzimi dhe pjesa e përhershme (kN).</summary>
public readonly record struct RaftLoad(P2 At, double Uls, double Serve, double Low);

/// <summary>
/// Sa mban çdo pilotë nën radier (dhe nën gropat e tij). Me analizë: reaksioni i nyjës së saj te MIDAS për çdo rast, i kombinuar si forcat e tjera.
/// Pa analizë: çdo kolonë, copë muri dhe metër katror radieri u jepet pilotave përreth sipas uljes së një pllake mbi susta (Westergaard:
/// w ~ −kei(r/l), l = (D/k)^¼), që shuma dhe rezultantja e reaksioneve të jenë saktësisht ngarkesa dhe pilota nën kolonën e rëndë të marrë më shumë.
/// </summary>
public static class PileDemand
{
    /// <summary>Susta e një pilote (kN/m): aftësia e saj me uljen e zakonshme, si te modeli i analizës.</summary>
    public static double Spring(Element pile, Urim r) => r.PileCap(pile.B, pile.P2.Z - pile.P1.Z) / Math.Max(1, r.PileSettle) * 1000;

    /// <summary>Radierët që qëndrojnë mbi pilota, me pilotat e tyre (edhe ato nën gropat).</summary>
    public static List<(Element Raft, List<Element> Piles)> Rafts(VkProject p)
    {
        if (!p.Elements.Any(PileDesign.IsPile)) return new();
        return p.Elements.Where(e => e.Cat == Cat.Foundation && e.Outline.Count >= 3 && e.Role.Length == 0 && PlanSheet.KindOf(e) == SlabKind.Raft)
                .Select(e => (Raft: e, Piles: PlanEdit.PilesOf(p, e))).Where(x => x.Piles.Count > 0).ToList();
    }

    public static Dictionary<string, PileAct> Of(VkProject p, Urim r)
    {
        var res = new Dictionary<string, PileAct>(); var rafts = Rafts(p); if (rafts.Count == 0) return res; r = r.For(p.Info); double over = r.SpectrumQ > 1.5 ? Math.Max(1, r.RaftOver) : 1;
        foreach (var (raft, piles) in rafts)
        {
            if (p.Results is { } f && piles.All(q => f.Piles.ContainsKey(q.Id))) foreach (var q in piles) res[q.Id] = Solved(f, f.Piles[q.Id], over);
            else foreach (var (id, a) in Spread(raft, piles, Loads(p, raft, r), r, ConcreteClass.Of(p.Info, raft))) res[id] = a;
        }
        return res;
    }

    static PileAct Solved(Sources.MidasForces f, double[] v, double over)
    {
        double n = double.MinValue, min = double.MaxValue, low = double.MaxValue, serve = 0; string by = "";
        foreach (var m in f.Mixes)
        {
            double g = 0, e = 0; for (int i = 0; i < v.Length; i++) { g += m.Static[i] * v[i]; e += Math.Abs(m.Quake[i] * v[i]); } if (m.Seismic) e *= over;
            if (g + e > n) (n, by) = (g + e, m.Name); min = Math.Min(min, g - e); low = Math.Min(low, g);
        }
        foreach (var m in f.Mixed("SGJP")) { double g = 0; for (int i = 0; i < v.Length; i++) g += m.Static[i] * v[i] + Math.Abs(m.Quake[i] * v[i]); serve = Math.Max(serve, g); }
        return n == double.MinValue ? new(0, 0, 0, serve, "", true) : new(n, min, Math.Max(0, low), serve, by, true);
    }

    /// <summary>Ngarkesat mbi radier nga elementet sipër tij dhe nga vetë pllaka, si pika: kolona 9, muri çdo 25 cm, radieri çdo ≤ 1 m.</summary>
    public static List<RaftLoad> Loads(VkProject p, Element raft, Urim r, bool own = true)
    {
        var res = new List<RaftLoad>(); var poly = raft.Outline.Select(q => q.XY).ToList(); double top = raft.Outline.Max(q => q.Z), h = raft.B > 0 ? raft.B : r.DefaultFoundation; var holes = raft.Holes.Where(x => x.Count >= 3).Select(x => x.Select(q => q.XY).ToList()).ToList();
        var full = Takedown.Of(p, r, 1); var dead = Takedown.Of(p, r); bool On(P2 q) => Geo.Inside(poly, q) || Geo.DistToPoly(poly, q) < 300;
        void Put(IReadOnlyList<P2> at, double uls, double serve, double low) { foreach (var q in at) res.Add(new(q, uls / at.Count, serve / at.Count, low / at.Count)); }
        foreach (var e in p.Elements)
        {
            double z = Math.Min(e.P1.Z, e.P2.Z); if (Math.Abs(z - top) > 500) continue; double td = Math.Max(0, full.GetValueOrDefault(e.Id)), g = Math.Max(0, dead.GetValueOrDefault(e.Id));
            if (e.Cat == Cat.Column && On(e.P1.XY))
            {
                double b = e.B, c = e.H > 0 ? e.H : e.B; var u = new P2(Math.Cos(e.Angle), Math.Sin(e.Angle)); var at = new List<P2>(); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) at.Add(e.P1.XY + u * (i * b / 3) + u.Perp * (j * c / 3));
                bool have = e.Req is { Foot: > 0 }; Put(at, have ? e.Req!.Foot : td * r.SlsFactor, have ? e.Req!.Serve(r.SlsFactor) : td, have && g <= 0 ? e.Req!.Serve(r.SlsFactor) * 0.7 : g);
            }
            else if (e.Cat == Cat.Wall && td > 0)
            {
                var line = e.Path is { Count: >= 2 } path ? path.Select(q => q.XY).ToList() : new List<P2> { e.P1.XY, e.P2.XY }; var at = new List<P2>();
                for (int i = 0; i + 1 < line.Count; i++) { double l = (line[i + 1] - line[i]).Len; int n = Math.Max(1, (int)Math.Ceiling(l / 250)); for (int k = 0; k < n; k++) at.Add(line[i] + (line[i + 1] - line[i]) * ((k + 0.5) / n)); }
                at = at.Where(On).ToList(); if (at.Count > 0) Put(at, td * r.SlsFactor, td, g);
            }
        }
        if (!own) return res; var bb = Geo.BoundsOf(poly); int nx = Math.Max(1, (int)Math.Ceiling(bb.W / 1000)), ny = Math.Max(1, (int)Math.Ceiling(bb.H / 1000)); var cells = new List<P2>();
        for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) { var q = new P2(bb.MinX + (i + 0.5) * bb.W / nx, bb.MinY + (j + 0.5) * bb.H / ny); if (Geo.Inside(poly, q) && !holes.Any(o => Geo.Inside(o, q))) cells.Add(q); }
        double area = (Math.Abs(Geo.Area(poly)) - holes.Sum(o => Math.Abs(Geo.Area(o)))) / 1e6, w = 25 * h / 1000 + r.SlabG2; if (cells.Count > 0) Put(cells, area * (1.35 * w + 1.5 * r.SlabQ), area * (w + r.SlabQ), area * 25 * h / 1000); return res;
    }

    internal static Dictionary<string, PileAct> Spread(Element raft, List<Element> piles, List<RaftLoad> loads, Urim r, string cls)
    {
        double h = (raft.B > 0 ? raft.B : r.DefaultFoundation) / 1000, area = Math.Abs(Geo.Area(raft.Outline.Select(q => q.XY).ToList())) / 1e6; var k = piles.Select(q => Spring(q, r)).ToArray();
        double d = StructModel.Ecm(cls) * 1000 * 0.5 * h * h * h / 12 / (1 - 0.2 * 0.2), l = Math.Pow(d / Math.Max(1, k.Sum() / Math.Max(1, area)), 0.25) * 1000; var sum = new double[piles.Count, 3]; var w = new double[piles.Count];
        foreach (var q in loads)
        {
            double all = 0; int near = 0; for (int i = 0; i < w.Length; i++) { double x = (piles[i].P2.XY - q.At).Len; if (x < (piles[near].P2.XY - q.At).Len) near = i; all += w[i] = k[i] * Sag(x / l); }
            if (all <= 0) { w[near] = all = 1; } else all = Through(w, piles, q.At);
            for (int i = 0; i < w.Length; i++) { double s = w[i] / all; if (s <= 0) continue; sum[i, 0] += q.Uls * s; sum[i, 1] += q.Serve * s; sum[i, 2] += q.Low * s; }
        }
        var res = new Dictionary<string, PileAct>(); for (int i = 0; i < w.Length; i++) res[piles[i].Id] = new(sum[i, 0], sum[i, 2], sum[i, 2], sum[i, 1], "", false); return res;
    }

    /// <summary>Reaksionet e një ngarkese duhet të kalojnë te vetë ajo: peshat merren w·(1 + a·dx + b·dy) që rezultantja të bjerë te pika e saj, pa bërë asnjë pilotë negative.</summary>
    static double Through(double[] w, List<Element> piles, P2 at)
    {
        double s0 = 0, sx = 0, sy = 0, xx = 0, yy = 0, xy = 0; for (int i = 0; i < w.Length; i++) { if (w[i] <= 0) continue; var d = (piles[i].P2.XY - at) * 0.001; s0 += w[i]; sx += w[i] * d.X; sy += w[i] * d.Y; xx += w[i] * d.X * d.X; yy += w[i] * d.Y * d.Y; xy += w[i] * d.X * d.Y; }
        double det = xx * yy - xy * xy; if (det < 1e-6 * s0 * s0) return s0; double a = -(sx * yy - sy * xy) / det, b = -(sy * xx - sx * xy) / det, t = 1;
        for (int i = 0; i < w.Length; i++) if (w[i] > 0) { var d = (piles[i].P2.XY - at) * 0.001; double f = a * d.X + b * d.Y; if (f < -1) t = Math.Min(t, -1 / f); }
        double all = 0; for (int i = 0; i < w.Length; i++) if (w[i] > 0) { var d = (piles[i].P2.XY - at) * 0.001; all += w[i] *= Math.Max(0, 1 + t * (a * d.X + b * d.Y)); } return all;
    }

    /// <summary>−kei(x)·4/π: ulja e pllakës së pafund mbi susta nga një forcë, 1 nën forcë dhe 0 nga x ≈ 3.9 (Westergaard).</summary>
    internal static double Sag(double x)
    {
        if (x >= 3.9) return 0; x = Math.Max(x, 1e-6); double t = x * x / 4, ber = 0, bei = 0, psi = 0, term = 1, h = 0;
        // term = t^n / (n!)²; h = 1 + 1/2 + … + 1/n
        for (int n = 0; n < 24; n++)
        {
            if (n > 0) { term *= t / n / n; h += 1.0 / n; }
            int s = n / 2 % 2 == 0 ? 1 : -1; if (n % 2 == 0) ber += s * term; else { bei += s * term; psi += s * term * (h - 0.5772156649015329); }
        }
        return Math.Max(0, (Math.Log(x / 2) * bei + Math.PI / 4 * ber - psi) * 4 / Math.PI);
    }
}
