namespace Vk.Core.Drawing;

/// <summary>Rreshtimi i blloqeve të zgjedhura në fletë.</summary>
public enum AlignMode
{
    /// <summary>Vertikalisht: njëri mbi tjetrin, në të njëjtën vijë vertikale.</summary>
    Column,
    /// <summary>Horizontalisht: njëri pranë tjetrit, në të njëjtën vijë horizontale.</summary>
    Row,
    /// <summary>Të dyja bashkë: rreshta dhe kolona (rrjetë).</summary>
    Both,
}

/// <summary>
/// Align për blloqet e fletës (prerjet, detajet, skicat, tabelat). Blloku i zgjedhur i pari mbetet në vend dhe të tjerët rreshtohen
/// me të: prerjet sipas mesit të betonit, blloqet pa beton (tabelat, skicat, shënimet) sipas skajit të majtë dhe të sipërm.
/// Kur pas rreshtimit dy blloqe do të binin njëri mbi tjetrin, hapen me një largësi të vogël, në radhën që kishin.
/// </summary>
public static class SheetAlign
{
    /// <summary>Largësia (mm letre) ndërmjet blloqeve që do të mbivendoseshin.</summary>
    public const double Gap = 4;

    /// <summary>Një bllok: kutia e gjithë vizatimit dhe kutia e betonit (null kur blloku nuk ka beton).</summary>
    public sealed record Item(string Key, Box Box, Box? Core = null);

    /// <summary>Blloku nga elementet e tij: betoni lexohet nga shtresat e betonit të prerë.</summary>
    public static Item Of(string key, IEnumerable<Prim> items)
    {
        var all = Box.Empty; var core = Box.Empty;
        foreach (var p in items)
        {
            p.Extend(ref all);
            if (p.Layer is Layers.Concrete or Layers.ConcreteFill && p is not Text) p.Extend(ref core);
        }
        return new Item(key, all, core.IsEmpty ? null : core);
    }

    sealed class Cell
    {
        public required Item It; public int Row, Col, Order; public P2 D; public P2 At;
        public Box Now => new(It.Box.MinX + D.X, It.Box.MinY + D.Y, It.Box.MaxX + D.X, It.Box.MaxY + D.Y);
    }

    /// <summary>
    /// Zhvendosja (mm letre) e çdo blloku; blloqet që nuk lëvizin nuk janë në listë. <paramref name="area"/> = fusha e vizatimit:
    /// kur grupi del jashtë dhe do të hynte i tëri, zhvendoset bashkë brenda saj.
    /// </summary>
    public static Dictionary<string, P2> Moves(IReadOnlyList<Item> sel, AlignMode mode, Box? area = null)
    {
        var res = new Dictionary<string, P2>(StringComparer.OrdinalIgnoreCase);
        var cells = sel.Where(s => !s.Box.IsEmpty).Select((s, i) => new Cell { It = s, Order = i }).ToList();
        if (cells.Count < 2) return res;
        bool core = cells.All(c => c.It.Core is not null);
        foreach (var c in cells) c.At = core ? c.It.Core!.Value.Center : new P2(c.It.Box.MinX, c.It.Box.MaxY);
        var first = cells[0];

        // rreshtat nga lart poshtë, kolonat nga e majta në të djathtë: dy blloqe janë bashkë kur mbulojnë njëri-tjetrin mbi gjysmën
        void Bands(Func<Cell, (double Lo, double Hi)> span, bool down, Action<Cell, int> put)
        {
            var bands = new List<List<Cell>>();
            foreach (var c in cells.OrderBy(c => { var (a, b) = span(c); return (down ? -1 : 1) * (a + b) / 2; }))
            {
                var (a0, a1) = span(c);
                var hit = bands.FirstOrDefault(l => { var (b0, b1) = span(l[0]); return Math.Min(a1, b1) - Math.Max(a0, b0) > 0.5 * Math.Min(a1 - a0, b1 - b0); });
                if (hit is null) bands.Add(new() { c }); else hit.Add(c);
            }
            for (int i = 0; i < bands.Count; i++) foreach (var c in bands[i]) put(c, i);
        }
        Bands(c => (c.It.Box.MinY, c.It.Box.MaxY), true, (c, i) => c.Row = i);
        Bands(c => (c.It.Box.MinX, c.It.Box.MaxX), false, (c, i) => c.Col = i);
        var inOrder = cells.OrderBy(c => c.Row).ThenBy(c => c.It.Box.MinX).ToList();
        if (mode == AlignMode.Column) for (int i = 0; i < inOrder.Count; i++) { inOrder[i].Row = i; inOrder[i].Col = 0; }
        if (mode == AlignMode.Row) { int k = 0; foreach (var c in cells.OrderBy(c => c.Col).ThenByDescending(c => c.It.Box.MaxY).ToList()) { c.Col = k++; c.Row = 0; } }
        if (mode == AlignMode.Both && cells.GroupBy(c => (c.Row, c.Col)).Any(g => g.Count() > 1))
            foreach (var g in inOrder.GroupBy(c => c.Row)) { int k = 0; foreach (var c in g) c.Col = k++; }   // dy në të njëjtën kuti: kolona sipas radhës në rresht

        // vija e çdo kolone dhe e çdo rreshti: e bllokut të parë, përndryshe e bllokut më të afërt me të
        double X(int col) => col == first.Col ? first.At.X : cells.Where(c => c.Col == col).MinBy(c => (Math.Abs(c.Row - first.Row), c.Order))!.At.X;
        double Y(int row) => row == first.Row ? first.At.Y : cells.Where(c => c.Row == row).MinBy(c => (Math.Abs(c.Col - first.Col), c.Order))!.At.Y;
        var xs = cells.Select(c => c.Col).Distinct().ToDictionary(k => k, X); var ys = cells.Select(c => c.Row).Distinct().ToDictionary(k => k, Y);
        foreach (var c in cells) c.D = new P2(mode == AlignMode.Row ? 0 : xs[c.Col] - c.At.X, mode == AlignMode.Column ? 0 : ys[c.Row] - c.At.Y);

        // hapja nga blloku i parë drejt skajeve: kolonat (blloqet e të njëjtit rresht), pastaj rreshtat
        void Spread(Func<Cell, int> idx, int from, bool rows)
        {
            foreach (int dir in new[] { 1, -1 })
                for (int k = from + dir; cells.Any(c => dir * (idx(c) - k) >= 0); k += dir)
                {
                    double push = 0;
                    foreach (var c in cells.Where(c => idx(c) == k))
                        foreach (var o in cells.Where(o => dir * (k - idx(o)) > 0 && dir * (idx(o) - from) >= 0 && (rows || o.Row == c.Row)))
                        {
                            var (a, b) = (c.Now, o.Now);
                            if (!a.Overlaps(b)) continue;
                            push = Math.Max(push, rows ? (dir > 0 ? a.MaxY - b.MinY : b.MaxY - a.MinY) + Gap : (dir > 0 ? b.MaxX - a.MinX : a.MaxX - b.MinX) + Gap);
                        }
                    if (push > 0) foreach (var c in cells.Where(c => dir * (idx(c) - k) >= 0)) c.D += rows ? new P2(0, -dir * push) : new P2(dir * push, 0);
                }
        }
        if (mode != AlignMode.Column) Spread(c => c.Col, first.Col, false);
        if (mode != AlignMode.Row) Spread(c => c.Row, first.Row, true);

        if (area is { } f)
        {
            var u = Box.Empty; foreach (var c in cells) u.Add(c.Now);
            double Back(double lo, double hi, double a0, double a1) => hi - lo > a1 - a0 ? 0 : lo < a0 ? a0 - lo : hi > a1 ? a1 - hi : 0;
            var s = new P2(Back(u.MinX, u.MaxX, f.MinX, f.MaxX), Back(u.MinY, u.MaxY, f.MinY, f.MaxY));
            if (s.Len > 0.05) foreach (var c in cells) c.D += s;
        }
        foreach (var c in cells) { var d = new P2(Math.Round(c.D.X, 1), Math.Round(c.D.Y, 1)); if (d.Len > 0.05) res[c.It.Key] = d; }
        return res;
    }
}
