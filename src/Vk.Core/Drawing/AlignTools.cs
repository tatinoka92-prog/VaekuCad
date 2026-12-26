using Vk.Core.Analysis;

namespace Vk.Core.Drawing;

/// <summary>Çfarë rreshtohet: një bllok (ose shënim) i vetëm, ose një grup i tërë (Ctrl+G), që lëviz si një copë.</summary>
/// <param name="Box">Kutia te boshtet e rreshtimit (mm letre).</param>
/// <param name="Core">Kutia e betonit te të njëjtat boshte; null = nuk ka.</param>
public sealed record AlignUnit(IReadOnlyList<string> Keys, Box Box, Box? Core = null);

/// <summary>
/// Rreshtimi sipas skajeve dhe mesit, shpërndarja dhe grupet – i njëjti për blloqet e fletës dhe për etiketat e planit. Puna bëhet te boshtet e
/// kthyera me <c>rad</c>, që të rreshtohet edhe paralel me një aks të pjerrët. E para e listës mbetet në vend.
/// </summary>
public static class AlignTools
{
    /// <summary>Këndi i boshteve për një aks me këndin <paramref name="deg"/> (gradë): −45 … 45, që majtas/djathtas dhe sipër/poshtë ta mbajnë kuptimin.</summary>
    public static double Frame(double deg) { deg %= 90; if (deg > 45 + 1e-6) deg -= 90; if (deg <= -45 + 1e-6) deg += 90; return Math.Abs(deg) < 0.05 ? 0 : Math.Round(deg, 2); }

    /// <summary>Drejtimet e pjerrëta të rrjetës, me emrin e aksit të parë: "aksi 1 · 69.1°".</summary>
    public static List<(string Name, double Deg)> Directions(IEnumerable<Grid> grids)
    {
        var l = new List<(string, double)>();
        foreach (var g in grids.Where(g => (g.B - g.A).Len > 100).OrderBy(g => g.Name, NaturalComparer.Instance))
        {
            double real = Math.Atan2(g.B.Y - g.A.Y, g.B.X - g.A.X) * 180 / Math.PI; if (real < -1e-6) real += 180; if (real >= 180 - 1e-6) real -= 180;
            double f = Frame(real); if (f == 0 || l.Any(x => Math.Abs(x.Item2 - f) < 0.3)) continue; l.Add(($"aksi {g.Name} · {Num.F(real, "0.#")}°", f));
        }
        return l;
    }

    /// <summary>Një bllok i vetëm nga elementet e tij; betoni lexohet nga shtresat e betonit të prerë.</summary>
    public static AlignUnit Unit(IReadOnlyList<string> keys, IReadOnlyList<Prim> all, double rad = 0)
    {
        var core = BoxAt(all.Where(p => p.Layer is Layers.Concrete or Layers.ConcreteFill && p is not Text), rad); return new(keys, BoxAt(all, rad), core.IsEmpty ? null : core);
    }

    /// <summary>Kutia e vizatimit te boshtet e kthyera me <paramref name="rad"/>.</summary>
    public static Box BoxAt(IEnumerable<Prim> items, double rad = 0)
    {
        var b = Box.Empty; foreach (var p in items) Turned(p, rad).Extend(ref b); return b;
    }
    static Prim Turned(Prim p, double rad) => Math.Abs(rad) < 1e-9 ? p : p switch
    {
        Line l => l with { A = l.A.Rot(-rad), B = l.B.Rot(-rad) },
        PLine l => l with { Pts = l.Pts.Select(q => q.Rot(-rad)).ToList() },
        Circle c => c with { C = c.C.Rot(-rad) },
        Text t => t with { At = t.At.Rot(-rad), Rot = t.Rot - rad },
        Dim d => d with { A = d.A.Rot(-rad), B = d.B.Rot(-rad) },
        Hatch h => h with { Boundary = h.Boundary.Select(q => q.Rot(-rad)).ToList() },
        _ => p,
    };

    /// <summary>
    /// Njësitë e zgjedhjes, sipas radhës. Kur <paramref name="inside"/> është false, blloqet e një grupi bëjnë një njësi; përndryshe çdo bllok është më vete.
    /// </summary>
    public static List<AlignUnit> Units(IReadOnlyList<string> sel, IReadOnlyList<IReadOnlyList<string>>? groups, bool inside, Func<string, IEnumerable<Prim>> items, double rad = 0)
    {
        var l = new List<AlignUnit>(); var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var k in sel)
        {
            if (!done.Add(k)) continue; var keys = new List<string> { k };
            if (!inside && groups is not null && Bundles.Of(groups, k) is { } g) foreach (var o in sel) if (g.Contains(o, StringComparer.OrdinalIgnoreCase) && done.Add(o)) keys.Add(o);
            if (Unit(keys, keys.SelectMany(items).ToList(), rad) is { Box.IsEmpty: false } u) l.Add(u);
        }
        return l;
    }

    /// <summary>Largësia (mm letre) ndërmjet blloqeve që do të mbivendoseshin.</summary>
    public const double Gap = 4;

    /// <summary>
    /// Rreshtimi sipas një skaji ose sipas mesit. <paramref name="edge"/> = sipas skajit të gjithë zgjedhjes (më i majti, më i larti …), përndryshe sipas të parit.
    /// Mesi është ai i betonit kur e kanë të gjitha. Me <paramref name="apart"/> blloqet që do të binin njëri mbi tjetrin hapen me <see cref="Gap"/>, në radhën ku ishin.
    /// </summary>
    /// <param name="digits">Saktësia e zhvendosjes (shifra pas presjes, mm): blloqet e fletës 0.1, etiketat 0.01.</param>
    /// <param name="area">Fusha e vizatimit: zgjedhja që del jashtë dhe do të hynte e tëra, zhvendoset bashkë brenda saj (vetëm te boshtet X/Y).</param>
    public static Dictionary<string, P2> Side(IReadOnlyList<AlignUnit> units, NoteAlign how, double rad = 0, bool edge = false, bool apart = false, Box? area = null, int digits = 1)
    {
        bool x = how is NoteAlign.Left or NoteAlign.CenterX or NoteAlign.Right, core = how is NoteAlign.CenterX or NoteAlign.CenterY && units.All(u => u.Core is not null);
        P2 At(AlignUnit u) { var b = core ? u.Core!.Value : u.Box; return how switch { NoteAlign.Left => new(b.MinX, 0), NoteAlign.Right => new(b.MaxX, 0), NoteAlign.CenterX => new(b.Center.X, 0), NoteAlign.Top => new(0, b.MaxY), NoteAlign.Bottom => new(0, b.MinY), _ => new(0, b.Center.Y) }; }
        P2? to = null; if (edge && units.Count > 0) { var all = Box.Empty; foreach (var u in units) all.Add(core ? u.Core!.Value : u.Box); to = At(new AlignUnit(Array.Empty<string>(), all, all)); }
        return Arrange(units, x, !x, At, to, rad, apart, area, digits);
    }

    /// <summary>Rrjetë: çdo rresht në një vijë horizontale dhe çdo kolonë në një vijë vertikale – prerjet sipas mesit të betonit, tabelat dhe skicat sipas skajit majtas-sipër.</summary>
    public static Dictionary<string, P2> Rows(IReadOnlyList<AlignUnit> units, double rad = 0, Box? area = null)
    {
        bool core = units.All(u => u.Core is not null); return Arrange(units, true, true, u => core ? u.Core!.Value.Center : new P2(u.Box.MinX, u.Box.MaxY), null, rad, true, area, 1);
    }

    sealed class Cell
    {
        public required AlignUnit It; public int Row, Col, Order; public P2 D, At;
        public Box Now => new(It.Box.MinX + D.X, It.Box.MinY + D.Y, It.Box.MaxX + D.X, It.Box.MaxY + D.Y);
    }

    static Dictionary<string, P2> Arrange(IReadOnlyList<AlignUnit> units, bool cols, bool rows, Func<AlignUnit, P2> at, P2? to, double rad, bool apart, Box? area, int digits)
    {
        var res = Empty(); if (units.Count < 2) return res; var cells = units.Select((u, i) => new Cell { It = u, Order = i, At = at(u) }).ToList(); var first = cells[0];

        // rreshtat nga lart poshtë, kolonat nga e majta në të djathtë: dy blloqe janë bashkë kur mbulojnë njëri-tjetrin mbi gjysmën
        void Bands(Func<Cell, (double Lo, double Hi)> span, bool down, Action<Cell, int> put)
        {
            var bands = new List<List<Cell>>();
            foreach (var c in cells.OrderBy(c => { var (a, b) = span(c); return (down ? -1 : 1) * (a + b) / 2; }))
            {
                var (a0, a1) = span(c); var hit = bands.FirstOrDefault(l => { var (b0, b1) = span(l[0]); return Math.Min(a1, b1) - Math.Max(a0, b0) > 0.5 * Math.Min(a1 - a0, b1 - b0); });
                if (hit is null) bands.Add(new() { c }); else hit.Add(c);
            }
            for (int i = 0; i < bands.Count; i++) foreach (var c in bands[i]) put(c, i);
        }
        Bands(c => (c.It.Box.MinY, c.It.Box.MaxY), true, (c, i) => c.Row = i); Bands(c => (c.It.Box.MinX, c.It.Box.MaxX), false, (c, i) => c.Col = i);
        var inOrder = cells.OrderBy(c => c.Row).ThenBy(c => c.It.Box.MinX).ToList();
        if (!rows) for (int i = 0; i < inOrder.Count; i++) { inOrder[i].Row = i; inOrder[i].Col = 0; }
        if (!cols) { int k = 0; foreach (var c in cells.OrderBy(c => c.Col).ThenByDescending(c => c.It.Box.MaxY).ToList()) { c.Col = k++; c.Row = 0; } }
        if (cols && rows && cells.GroupBy(c => (c.Row, c.Col)).Any(g => g.Count() > 1)) foreach (var g in inOrder.GroupBy(c => c.Row)) { int k = 0; foreach (var c in g) c.Col = k++; }   // dy në të njëjtën kuti: kolona sipas radhës në rresht

        // vija e çdo kolone dhe e çdo rreshti: e bllokut të parë, përndryshe e bllokut më të afërt me të
        double X(int col) => col == first.Col ? to?.X ?? first.At.X : cells.Where(c => c.Col == col).MinBy(c => (Math.Abs(c.Row - first.Row), c.Order))!.At.X;
        double Y(int row) => row == first.Row ? to?.Y ?? first.At.Y : cells.Where(c => c.Row == row).MinBy(c => (Math.Abs(c.Col - first.Col), c.Order))!.At.Y;
        var xs = cells.Select(c => c.Col).Distinct().ToDictionary(k => k, X); var ys = cells.Select(c => c.Row).Distinct().ToDictionary(k => k, Y);
        foreach (var c in cells) c.D = new P2(cols ? xs[c.Col] - c.At.X : 0, rows ? ys[c.Row] - c.At.Y : 0);

        // hapja nga blloku i parë drejt skajeve: kolonat (blloqet e të njëjtit rresht), pastaj rreshtat
        void Open(Func<Cell, int> idx, int from, bool down)
        {
            foreach (int dir in new[] { 1, -1 })
                for (int k = from + dir; cells.Any(c => dir * (idx(c) - k) >= 0); k += dir)
                {
                    double push = 0;
                    foreach (var c in cells.Where(c => idx(c) == k))
                        foreach (var o in cells.Where(o => dir * (k - idx(o)) > 0 && dir * (idx(o) - from) >= 0 && (down || o.Row == c.Row)))
                        {
                            var (a, b) = (c.Now, o.Now); if (!a.Overlaps(b)) continue;
                            push = Math.Max(push, down ? (dir > 0 ? a.MaxY - b.MinY : b.MaxY - a.MinY) + Gap : (dir > 0 ? b.MaxX - a.MinX : a.MaxX - b.MinX) + Gap);
                        }
                    if (push > 0) foreach (var c in cells.Where(c => dir * (idx(c) - k) >= 0)) c.D += down ? new P2(0, -dir * push) : new P2(dir * push, 0);
                }
        }
        if (apart && rows) Open(c => c.Col, first.Col, false);
        if (apart && cols) Open(c => c.Row, first.Row, true);

        if (area is { } f && rad == 0)
        {
            var u = Box.Empty; foreach (var c in cells) u.Add(c.Now);
            double Back(double lo, double hi, double a0, double a1) => hi - lo > a1 - a0 ? 0 : lo < a0 ? a0 - lo : hi > a1 ? a1 - hi : 0;
            var s = new P2(Back(u.MinX, u.MaxX, f.MinX, f.MaxX), Back(u.MinY, u.MaxY, f.MinY, f.MaxY)); if (s.Len > 0.05) foreach (var c in cells) c.D += s;
        }
        foreach (var c in cells) Put(res, c.It, c.D, rad, digits); return res;
    }

    /// <summary>
    /// Shpërndarja horizontale ose vertikale (<paramref name="down"/>): pa <paramref name="gap"/> dy skajet mbeten dhe hapësirat mes tyre bëhen të barabarta;
    /// me <paramref name="gap"/> (mm) i pari i zgjedhur mbetet dhe të tjerët vihen me atë largësi, në radhën ku janë.
    /// </summary>
    public static Dictionary<string, P2> Spread(IReadOnlyList<AlignUnit> units, bool down, double rad = 0, double? gap = null, int digits = 1)
    {
        var res = Empty(); if (units.Count < (gap is null ? 3 : 2)) return res;
        double Lo(AlignUnit u) => down ? -u.Box.MaxY : u.Box.MinX; double Hi(AlignUnit u) => down ? -u.Box.MinY : u.Box.MaxX;      // nga e majta në të djathtë, ose nga lart poshtë
        var l = units.OrderBy(u => Lo(u) + Hi(u)).ToList(); var to = new double[l.Count];
        if (gap is { } g)
        {
            int at = l.IndexOf(units[0]); to[at] = Lo(l[at]); for (int i = at + 1; i < l.Count; i++) to[i] = to[i - 1] + Hi(l[i - 1]) - Lo(l[i - 1]) + g; for (int i = at - 1; i >= 0; i--) to[i] = to[i + 1] - g - (Hi(l[i]) - Lo(l[i]));
        }
        else
        {
            double a = Lo(l[0]), b = l.Max(Hi), free = (b - a - l.Sum(u => Hi(u) - Lo(u))) / (l.Count - 1); to[0] = a; for (int i = 1; i < l.Count; i++) to[i] = to[i - 1] + Hi(l[i - 1]) - Lo(l[i - 1]) + free;
        }
        for (int i = 0; i < l.Count; i++) { double v = to[i] - Lo(l[i]); Put(res, l[i], down ? new P2(0, -v) : new P2(v, 0), rad, digits); }
        return res;
    }

    static Dictionary<string, P2> Empty() => new(StringComparer.OrdinalIgnoreCase);
    static void Put(Dictionary<string, P2> res, AlignUnit u, P2 d, double rad, int digits) { d = d.Rot(rad); d = new P2(Math.Round(d.X, digits), Math.Round(d.Y, digits)); if (d.Len > 0.05) foreach (var k in u.Keys) res[k] = d; }
}

/// <summary>Grupet e blloqeve (Ctrl+G): lista emrash; një bllok është më së shumti në një grup.</summary>
public static class Bundles
{
    public static IReadOnlyList<string>? Of(IReadOnlyList<IReadOnlyList<string>> groups, string key) => groups.FirstOrDefault(g => g.Contains(key, StringComparer.OrdinalIgnoreCase));

    /// <summary>Zgjedhja me grupet e plota: kush ka një bllok të grupit i merr të gjithë; radha e zgjedhjes ruhet, blloku i klikuar mbetet i pari.</summary>
    public static List<string> Whole(IReadOnlyList<IReadOnlyList<string>>? groups, IEnumerable<string> keys)
    {
        var l = new List<string>(); var had = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var k in keys) { if (had.Add(k)) l.Add(k); if (groups is not null && Of(groups, k) is { } g) foreach (var o in g) if (had.Add(o)) l.Add(o); }
        return l;
    }

    /// <summary>Një grup i ri; blloqet dalin nga grupet ku ishin dhe grupi që mbetet me një bllok zbërthehet.</summary>
    public static List<List<string>> Bind(IReadOnlyList<IReadOnlyList<string>>? groups, IEnumerable<string> keys)
    {
        var mine = keys.Distinct(StringComparer.OrdinalIgnoreCase).ToList(); var l = Drop(groups, mine); if (mine.Count > 1) l.Add(mine); return l;
    }

    /// <summary>Zbërthen grupet ku ka të paktën një nga blloqet.</summary>
    public static List<List<string>> Loose(IReadOnlyList<IReadOnlyList<string>>? groups, IEnumerable<string> keys)
    {
        var had = keys.ToHashSet(StringComparer.OrdinalIgnoreCase); return (groups ?? Array.Empty<IReadOnlyList<string>>()).Where(g => !g.Any(had.Contains)).Select(g => g.ToList()).ToList();
    }

    static List<List<string>> Drop(IReadOnlyList<IReadOnlyList<string>>? groups, List<string> keys) =>
        (groups ?? Array.Empty<IReadOnlyList<string>>()).Select(g => g.Where(k => !keys.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList()).Where(g => g.Count > 1).ToList();
}
