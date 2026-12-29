namespace Vk.Core.Rules;

/// <summary>
/// Ajo që soleta pa trarë i jep kolonës në një kombinim: forca V (kN) dhe momenti M (kNm; M.X e zhvendos forcën drejt +u, M.Y drejt +v).
/// Pjesa e tërmetit VE, ME është pa shenjë.
/// </summary>
public sealed record SlabAct(string Combo, bool Seismic, double V, P2 M, double VE, P2 ME)
{
    /// <summary>Gjendjet me shenjë. Tërmeti × <paramref name="q"/> (zhvendosjet e plota, EC8 5.7), por momenti nuk kalon atë që mban soleta (<paramref name="cap"/>).</summary>
    public IEnumerable<(double V, P2 M)> States(double q, P2 cap)
    {
        if (!Seismic) { yield return (V, M); yield break; }
        static double Up(double e, double g, double q, double cap) => Math.Max(e, Math.Min(q * e, cap - Math.Abs(g))); double x = Up(ME.X, M.X, q, cap.X), y = Up(ME.Y, M.Y, q, cap.Y);
        foreach (int s in new[] { 1, -1 }) foreach (int a in new[] { 1, -1 }) foreach (int b in new[] { 1, -1 }) yield return (V + s * VE, new P2(M.X + a * x, M.Y + b * y));
    }
}

/// <summary>Veprimet nga analiza: ndryshimi mes majës së kolonës poshtë dhe këmbës së asaj sipër katit.</summary>
public static class SlabActs
{
    /// <summary>Bosh kur kolona nuk ka forca nga analiza, ose kur elementi kalon katin pa u ndarë.</summary>
    public static List<SlabAct> Of(VkProject p, P2 at, double z, P2 u)
    {
        var res = new List<SlabAct>(); Element? Near(Func<Element, P3> end) => p.Of(Cat.Column).Where(e => Math.Abs(end(e).Z - z) <= 700 && (end(e).XY - at).Len <= 500).MinBy(e => (end(e).XY - at).Len + Math.Abs(end(e).Z - z));
        static P3 Top(Element e) => e.P1.Z >= e.P2.Z ? e.P1 : e.P2; static P3 Foot(Element e) => e.P1.Z >= e.P2.Z ? e.P2 : e.P1;
        var low = Near(Top); var up = Near(Foot); if (low?.Req?.Heads is not { Count: > 0 } heads || low == up) return res; var feet = up?.Req?.Feet; if (up is not null && feet is not { Count: > 0 }) return res; var v = u.Perp;
        for (int k = 0; k < heads.Count && (feet is null || k < feet.Count); k++)
        {
            var a = heads[k]; var b = feet?[k]; if (a.Service) continue;
            // shenja e momentit sipas h: kur era nuk e tregon, provohen të dyja
            foreach (int t in !(a.Sure && b?.Sure != false) && Math.Abs(a.Mh) + Math.Abs(b?.Mh ?? 0) > 0.5 ? new[] { 1, -1 } : new[] { 1 })
            {
                P2 M(Element e, FootAct f) { var (l, h) = Axes(e); return new(f.Mb * l.Dot(u) + t * f.Mh * h.Dot(u), f.Mb * l.Dot(v) + t * f.Mh * h.Dot(v)); }
                P2 E(Element e, FootAct f) { var (l, h) = Axes(e); return new(f.MbE * Math.Abs(l.Dot(u)) + f.MhE * Math.Abs(h.Dot(u)), f.MbE * Math.Abs(l.Dot(v)) + f.MhE * Math.Abs(h.Dot(v))); }
                var g = M(low, a); var e = E(low, a); double n = a.N, ne = a.NE; if (b is not null) { g -= M(up!, b); e += E(up!, b); n -= b.N; ne = Math.Abs(ne - b.NE); }
                res.Add(new(a.Combo, a.Seismic, n, g, ne, e));
            }
        }
        return res;
    }
    static (P2 B, P2 H) Axes(Element e) { var b = new P2(Math.Cos(e.Angle), Math.Sin(e.Angle)); return (b, b.Perp); }
}
