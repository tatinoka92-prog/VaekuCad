using Vk.Core.Drawing;

namespace Vk.Core.Details;

/// <summary>
/// Ku bie një detaj që po tërhiqet me maus: cepi lart-majtas (mm letre), vijat e rreshtimit me të tjerët dhe çfarë thuhet pranë miut.
/// <see cref="Clear"/> = vendi është bosh; përndryshe detaji do të binte mbi diçka tjetër dhe, kur vjen nga biblioteka, programi i gjen vend bosh.
/// </summary>
public sealed record DetailDrop(P2 Top, IReadOnlyList<(P2 A, P2 B)> Lines, string Text, bool Clear)
{
    const double Gap = 10;

    /// <summary>Çfarë zë fletën, me emrin që i thotë përdoruesit: numri i detajit ("4", "D2") ose blloku ("tabela"); bosh = pjesë pa bllok.</summary>
    public static List<(string Key, string Name, Box Box)> Taken(SheetOptions opt, Sheet s)
    {
        var b = s.Content.BlockBoxes(); var res = new List<(string, string, Box)>(); string pre = SheetPlace.KindOf(s.Code) == DetailSheet.Kind ? "" : "D"; int n = 1; var nr = opt.DetailsIn(s).ToDictionary(d => d.Name, _ => $"{pre}{n++}", StringComparer.OrdinalIgnoreCase);
        foreach (var (k, x) in b) res.Add((k, nr.GetValueOrDefault(k) ?? SheetOptions.BlockName(k), x));
        foreach (var x in SheetOptions.Clusters(s.Content.Items.Where(i => i.Blk is null), s.Format.Area)) res.Add(("", "", x)); return res;
    }

    /// <summary>
    /// Detaji me përmasat <paramref name="w"/> × <paramref name="h"/> me cepin lart-majtas te <paramref name="top"/>: ngjitet te skajet e atyre që janë
    /// në fletë, te hapësira mes tyre ose te kufiri i fushës, kur është më afër se <paramref name="tol"/>.
    /// </summary>
    /// <param name="skip">Blloku që po lëviz vetë, kur detaji është tashmë në fletë; null = vjen nga biblioteka.</param>
    /// <param name="exact">Përdoruesi e do pikërisht aty (Shift), edhe kur vendi është i zënë.</param>
    public static DetailDrop At(Sheet s, IReadOnlyList<(string Key, string Name, Box Box)> taken, P2 top, double w, double h, double tol, string? skip = null, bool exact = false)
    {
        var a = s.Format.Area; bool page = SheetPlace.KindOf(s.Code) == DetailSheet.Kind;
        var o = taken.Where(t => t.Key.Length > 0 && t.Key != skip).ToList(); double x0 = top.X, y0 = top.Y;
        // cepat që rreshtohen kanë përparësi ndaj hapësirës mes tyre dhe skajeve të kundërta
        var xs = new List<(double At, double Off, double? Line)> { (a.MinX, 0, null), (a.MaxX - w, 0.5, null) }; var ys = new List<(double At, double Off, double? Line)> { (a.MaxY, 0, null), (a.MinY + h, 0.5, null) };
        foreach (var (_, _, b) in o)
        {
            xs.Add((b.MinX, 0, b.MinX)); xs.Add((b.MaxX - w, 1, b.MaxX)); ys.Add((b.MaxY, 0, b.MaxY)); ys.Add((b.MinY + h, 1, b.MinY));
            if (Meet(b.MinY, b.MaxY, y0 - h, y0)) { xs.Add((b.MaxX + Gap, 0.5, null)); xs.Add((b.MinX - Gap - w, 0.5, null)); } if (Meet(b.MinX, b.MaxX, x0, x0 + w)) { ys.Add((b.MinY - Gap, 0.5, null)); ys.Add((b.MaxY + Gap + h, 0.5, null)); }
        }
        var sx = Best(xs, x0); var sy = Best(ys, y0); double x1 = Math.Clamp(sx?.At ?? x0, a.MinX, Math.Max(a.MinX, a.MaxX - w)), y1 = Math.Clamp(sy?.At ?? y0, Math.Min(a.MaxY, a.MinY + h), a.MaxY); var me = new Box(x1, y1 - h, x1 + w, y1);
        var lines = new List<(P2, P2)>(); var names = new List<(string Name, double D)>();
        if (sx?.Line is { } lx && sx.Value.At == x1) { var hit = o.Where(t => Near(t.Box.MinX, lx) || Near(t.Box.MaxX, lx)).ToList(); lines.Add((new(lx, Math.Min(me.MinY, hit.Min(t => t.Box.MinY)) - 3), new(lx, Math.Max(me.MaxY, hit.Max(t => t.Box.MaxY)) + 3))); foreach (var t in hit) names.Add((t.Name, (t.Box.Center - me.Center).Len)); }
        if (sy?.Line is { } ly && sy.Value.At == y1) { var hit = o.Where(t => Near(t.Box.MaxY, ly) || Near(t.Box.MinY, ly)).ToList(); lines.Add((new(Math.Min(me.MinX, hit.Min(t => t.Box.MinX)) - 3, ly), new(Math.Max(me.MaxX, hit.Max(t => t.Box.MaxX)) + 3, ly))); foreach (var t in hit) names.Add((t.Name, (t.Box.Center - me.Center).Len)); }
        var on = taken.Where(t => (t.Key.Length == 0 || t.Key != skip) && t.Box.Overlaps(me, -1)).ToList();
        if (on.Count > 0)
        {
            string at = on.Select(t => t.Key.StartsWith(PlacedDetail.Block, StringComparison.Ordinal) ? "detajin " + t.Name : t.Name).FirstOrDefault(n => n.Length > 0) ?? "vizatimin"; bool stay = skip is not null || exact;
            return new(new(x1, y1), lines, !stay ? $"bie mbi {at}: programi i gjen vend bosh" : page ? $"bie mbi {at}: ai zhvendoset vetë" : $"bie mbi {at}", stay && page);
        }
        var say = names.OrderBy(n => n.D).Select(n => n.Name).Distinct().Take(2).ToList(); return new(new(x1, y1), lines, say.Count == 0 ? skip is null ? "Lëshoje këtu" : "" : "rreshtuar me " + string.Join(" dhe ", say), true);

        (double At, double Off, double? Line)? Best(List<(double At, double Off, double? Line)> l, double v) { var q = l.Where(c => Math.Abs(c.At - v) <= tol).OrderBy(c => Math.Abs(c.At - v) + c.Off).ThenBy(c => c.Line is null).ToList(); return q.Count == 0 ? null : q[0]; }
        static bool Near(double p, double q) => Math.Abs(p - q) < 0.3;
        static bool Meet(double a0, double a1, double b0, double b1) => Math.Min(a1, b1) - Math.Max(a0, b0) > 5;
    }
}
