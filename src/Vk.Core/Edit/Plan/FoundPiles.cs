using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Pilotat që vizatohen: diametri, gjatësia, aftësia në shfrytëzim (kN, nga raporti); numri dhe lartësia e kokës 0 = i gjen programi.</summary>
public sealed record PileSpec(double D = 600, double Length = 18000, double Capacity = 1100, int Count = 0, double H = 0, double Spacing = 0, int Turn = 0);

/// <summary>Koka e gjetur për një kolonë ose mur, me pilotat e saj dhe kontrollin.</summary>
public sealed class CapPlan
{
    public List<Element> On { get; init; } = new();
    public List<P2> Poly { get; init; } = new();
    public List<P2> Piles { get; init; } = new();
    public double D { get; init; }
    public double Length { get; init; }
    public double H { get; init; }
    public double Spacing { get; init; }
    /// <summary>Forca e kolonës dhe pesha e kokës në shfrytëzim (kN), dhe aftësia e të gjitha pilotave.</summary>
    public double N { get; init; }
    public double G { get; init; }
    public double Capacity { get; init; }
    public bool Midas { get; init; }
    public double Theta { get; init; }
    public bool Ok { get; init; }
    public string Why { get; init; } = "";
    /// <summary>Koka është tashmë aty (radieri): vendosen vetëm pilotat, me kokën në këtë kuotë.</summary>
    public double? Head { get; init; }
}

public static partial class FoundDraw
{
    /// <summary>Numrat e pilotave që kanë një paraqitje: 7, 10, 11 … shkojnë te numri tjetër.</summary>
    public static readonly int[] CapCounts = { 1, 2, 3, 4, 5, 6, 8, 9, 12, 16 };

    /// <summary>Qendrat e pilotave ndaj qendrës së kokës dhe kontura e saj, me largësi <paramref name="s"/> dhe dalje <paramref name="e"/> nga boshti i pilotës.</summary>
    public static (List<P2> Piles, List<P2> Poly) Layout(int n, double s, double e, double min = 0)
    {
        static List<P2> Rect(double b, double h) => new() { new(-b / 2, -h / 2), new(b / 2, -h / 2), new(b / 2, h / 2), new(-b / 2, h / 2) };
        if (n <= 1) { double q = Math.Max(2 * e, min); return (new() { new P2(0, 0) }, Rect(q, q)); }
        if (n == 3)
        {
            var c = new List<P2> { new(-s / 2, -s * Math.Sqrt(3) / 6), new(s / 2, -s * Math.Sqrt(3) / 6), new(0, s * Math.Sqrt(3) / 3) }; var o = new List<P2>(); double w = e * 0.5 / (Math.Sqrt(3) / 2);
            foreach (var q in c) { var d = q.Unit; o.Add(q + d * e - d.Perp * w); o.Add(q + d * e + d.Perp * w); }
            return (c, o);
        }
        if (n == 5) { double q = Up(s * Math.Sqrt(2), 50) / 2; return (new() { new(-q, -q), new(q, -q), new(0, 0), new(-q, q), new(q, q) }, Rect(2 * (q + e), 2 * (q + e))); }
        var (nx, ny) = n switch { 2 => (2, 1), 4 => (2, 2), 6 => (3, 2), 8 => (4, 2), 9 => (3, 3), 12 => (4, 3), _ => (4, 4) };
        var l = new List<P2>(); for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) l.Add(new P2((i - (nx - 1) / 2.0) * s, (j - (ny - 1) / 2.0) * s));
        return (l, Rect((nx - 1) * s + 2 * e, Math.Max((ny - 1) * s + 2 * e, ny == 1 ? min : 0)));
    }

    /// <summary>Koka e një kolone: numri i pilotave nga forca me peshën e kokës, lartësia derisa shtyllat, nyjet dhe tërheqëset kalojnë.</summary>
    public static CapPlan Cap(VkProject p, Urim r, FootLoads loads, Element col, PileSpec s, double z)
    {
        r = r.For(p.Info); double d = s.D, n0 = loads[col].N, sp = s.Spacing > 0 ? s.Spacing : Up(r.PileSpacing * d, 50), e = d / 2 + r.CapEdgeMin, min = Up(Math.Max(col.B, col.H) + 200, 100);
        // boshti i gjatë i kokës shkon pas anës së gjatë të kolonës
        double a = AngleOf(p, new[] { col }) + (col.H > col.B + 1 ? Math.PI / 2 : 0) + s.Turn * Math.PI / 2; var c0 = Base(col).XY; double h = s.H > 0 ? s.H : Up(d + 200, 100); int at = 0; CapDesign? cd = null; bool pileBad = false; string pileWhy = ""; List<P2> piles = new(), poly = new(); double g = 0; int n = 1;
        double Weight(double t) => 25 * Math.Abs(Geo.Area(poly)) / 1e6 * t / 1000;
        for (int i = 0; i < 60; i++)
        {
            n = s.Count > 0 ? s.Count : CapCounts[at]; (piles, poly) = Layout(n, sp, e, min); g = Weight(h);
            if (s.Count <= 0 && at < CapCounts.Length - 1 && n0 + g > n * s.Capacity) { at++; continue; }
            piles = piles.Select(q => c0 + q.Rot(a)).ToList(); poly = poly.Select(q => c0 + q.Rot(a)).ToList();
            var trial = Trial(p, r, loads, new[] { col }, Elements(new CapPlan { Poly = poly, Piles = piles, D = d, Length = s.Length, H = h }, r, z, Enumerable.Range(0, 40).Select(k => $"p{k}").ToList()));
            var (pd, caps) = PileDesign.Run(trial, r); cd = caps.FirstOrDefault(); pileBad = pd.Any(x => x.Fail); pileWhy = pd.Where(x => x.Fail).SelectMany(x => x.Warnings).FirstOrDefault() ?? "";
            // pilota që e kalon aftësinë do pilota të tjera, jo kokë më të lartë
            if (cd is not null && Over(cd) && s.Count <= 0 && at < CapCounts.Length - 1) { at++; continue; }
            if (cd is null || !cd.Fail || Over(cd) || s.H > 0 || h >= 2500) break; h += 100;
        }
        bool load = n0 + g <= n * s.Capacity + 0.5; string why = !load ? $"{n0 + g:0} kN me peshën e kokës > {n} × {s.Capacity:0} kN" : cd is null ? "koka nuk u llogarit" : cd.Fail ? cd.Warnings.LastOrDefault() ?? "koka nuk kalon" : pileBad ? pileWhy : "";
        return new CapPlan { On = new() { col }, Poly = poly, Piles = piles, D = d, Length = s.Length, H = h, Spacing = sp, N = n0, G = g, Capacity = n * s.Capacity, Midas = loads[col].Midas, Theta = cd?.ThetaMin ?? 0, Ok = load && cd is { Fail: false } && !pileBad, Why = why };
    }

    /// <summary>Kokat e disa kolonave; ato që preken shënohen, sepse aty duhet kokë e përbashkët ose radier mbi pilota.</summary>
    public static List<CapPlan> Caps(VkProject p, Urim r, FootLoads n, IReadOnlyList<Element> cols, PileSpec s, double z, out List<string> replaced)
    {
        replaced = Own(p, cols, z).Select(e => e.Id).ToList(); var gone = replaced.ToHashSet(); var res = cols.Select(c => Cap(p, r, n, c, s, z)).ToList(); var there = Plates(p).Where(f => !gone.Contains(f.Id)).Select(f => f.Outline.Select(q => q.XY).ToList()).ToList();
        for (int i = 0; i < res.Count; i++) if (res.Where((o, j) => j != i && Touch(res[i].Poly, o.Poly)).Any() || there.Any(o => Touch(res[i].Poly, o))) res[i] = Bad(res[i], "kokat mbivendosen: këtu duhet radier mbi pilota");
        return res;
    }

    static bool Over(CapDesign c) => c.PileCapacity > 0 && c.PileN > c.PileCapacity + 0.5;

    static CapPlan Bad(CapPlan c, string why) => new()
    { On = c.On, Poly = c.Poly, Piles = c.Piles, D = c.D, Length = c.Length, H = c.H, Spacing = c.Spacing, N = c.N, G = c.G, Capacity = c.Capacity, Midas = c.Midas, Theta = c.Theta, Why = why, Head = c.Head };

    /// <summary>
    /// Pilota nën një mur: një rresht me largësi të barabartë përgjatë murit, dy rreshta kur një nuk e mban forcën; koka është një tra i trashë
    /// sa gjerësia e tyre.
    /// </summary>
    public static CapPlan WallPiles(VkProject p, Urim r, FootLoads loads, Element w, PileSpec s, double z)
    {
        r = r.For(p.Info); double d = s.D, sp = s.Spacing > 0 ? s.Spacing : Up(r.PileSpacing * d, 50), e = d / 2 + r.CapEdgeMin, len = (w.P2.XY - w.P1.XY).Len, h = s.H > 0 ? s.H : Up(Math.Max(d, 600), 100); var u = (w.P2.XY - w.P1.XY).Unit; var mid = (w.P1.XY + w.P2.XY) / 2;
        var cs = WallCols(p, w, z); var part = cs.ToDictionary(x => x.C, x => x.Share); double n0 = loads[w].N + cs.Sum(x => loads[x.C].N * x.Share);
        // pilotat e skajit nën skajet e murit
        double run = Math.Max(0, len - d); int most = Math.Max(1, (int)Math.Floor(run / sp) + 1), fewest = Math.Max(len > 2 * sp ? 2 : 1, (int)Math.Ceiling(run / (6 * d)) + 1); double Own(int rows) => 25 * (len + 2 * r.CapEdgeMin) * ((rows - 1) * sp + 2 * e) / 1e6 * h / 1000;
        int rows = 1, n = s.Count > 0 ? Math.Min(s.Count, most) : Math.Clamp((int)Math.Ceiling((n0 + Own(1)) / s.Capacity), Math.Min(fewest, most), most); if (s.Count <= 0 && n0 + Own(1) > n * s.Capacity) { rows = 2; n = Math.Clamp((int)Math.Ceiling((n0 + Own(2)) / s.Capacity / 2), Math.Min(fewest, most), most); }
        double step = 0, g = 0; var piles = new List<P2>(); var poly = new List<P2>(); CapDesign? cd = null;
        void Lay()
        {
            step = n > 1 ? run / (n - 1) : 0; double half = Math.Max(run / 2 + e, len / 2 + 100), wide = Math.Max((rows - 1) * sp / 2 + e, w.B / 2 + 100); piles.Clear();
            for (int j = 0; j < rows; j++) for (int i = 0; i < n; i++) piles.Add(mid + u * (n > 1 ? i * step - run / 2 : 0) + u.Perp * ((j - (rows - 1) / 2.0) * sp));
            poly = new[] { new P2(-half, -wide), new P2(half, -wide), new P2(half, wide), new P2(-half, wide) }.Select(q => mid + u * q.X + u.Perp * q.Y).ToList();
        }
        Lay();
        for (int i = 0; i < 60; i++)
        {
            var (_, caps) = PileDesign.Run(Trial(p, r, loads, cs.Select(x => x.C).Prepend(w), Elements(new CapPlan { Poly = poly, Piles = piles, D = d, Length = s.Length, H = h }, r, z, Enumerable.Range(0, piles.Count + 1).Select(k => $"p{k}").ToList()), e => part.GetValueOrDefault(e, 1)), r);
            cd = caps.FirstOrDefault();
            // kolona e qoshes ngarkon më shumë skajin: shtohen pilota (pastaj një rresht i dytë), jo lartësi
            if (cd is not null && Over(cd) && s.Count <= 0 && (n < most || rows == 1)) { if (n < most) n++; else { rows = 2; n = Math.Max(Math.Min(fewest, most), n / 2 + 1); } Lay(); continue; }
            if (cd is null || !cd.Fail || Over(cd) || s.H > 0 || h >= 2500) break; h += 100;
        }
        g = Own(rows); bool load = n0 + g <= piles.Count * s.Capacity + 0.5;
        return new CapPlan { On = cs.Select(x => x.C).Prepend(w).ToList(), Poly = poly, Piles = piles, D = d, Length = s.Length, H = h, Spacing = n > 1 ? step : sp, N = n0, G = g, Capacity = piles.Count * s.Capacity, Midas = loads[w].Midas, Theta = cd?.ThetaMin ?? 90, Ok = load && cd is not { Fail: true }, Why = !load ? $"{n0 + g:0} kN > {piles.Count} × {s.Capacity:0} kN" : cd is { Fail: true } ? cd.Warnings.LastOrDefault() ?? "koka nuk kalon" : "" };
    }

    /// <summary>
    /// Rrjetë pilotash nën një radier: në mes të konturës, me skajet të paktën 15 cm brenda. Pilotat që janë tashmë aty nuk përsëriten.
    /// </summary>
    public static CapPlan PileGrid(VkProject p, Urim r, FootLoads loads, Element raft, PileSpec s, double angle)
    {
        r = r.For(p.Info); double d = s.D, sp = s.Spacing > 0 ? s.Spacing : Up(r.PileSpacing * d, 50), top = raft.Outline.Max(q => q.Z), in0 = d / 2 + r.CapEdgeMin; var poly = raft.Outline.Select(q => q.XY).ToList(); var holes = raft.Holes.Where(h => h.Count > 2).Select(h => h.Select(q => q.XY).ToList()).ToList();
        var loc = poly.Select(q => q.Rot(-angle)).ToList(); var bb = Geo.BoundsOf(loc); int nx = Math.Max(1, (int)Math.Floor((bb.W - 2 * in0) / sp) + 1), ny = Math.Max(1, (int)Math.Floor((bb.H - 2 * in0) / sp) + 1);
        var there = p.Of(Cat.Foundation).Where(PileDesign.IsPile).Select(e => e.P2.XY).ToList(); var piles = new List<P2>();
        for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
            {
                var q = (bb.Center + new P2((i - (nx - 1) / 2.0) * sp, (j - (ny - 1) / 2.0) * sp)).Rot(angle); if (!Geo.Inside(poly, q) || Geo.DistToPoly(poly, q) < in0 - 1 || holes.Any(h => Geo.Inside(h, q) || Geo.DistToPoly(h, q) < in0 - 1) || there.Any(t => (t - q).Len < 2 * d)) continue; piles.Add(q);
            }
        double area = Math.Abs(Geo.Area(poly)) / 1e6, g = 25 * area * raft.B / 1000; var on = Feet(p, top).Where(c => Geo.Inside(poly, Base(c).XY)).Concat(WallFeet(p, top).Where(w => Geo.Inside(poly, (w.P1.XY + w.P2.XY) / 2))).ToList(); double n = loads.Sum(on), cap = (piles.Count + there.Count(t => Geo.Inside(poly, t))) * s.Capacity;
        return new CapPlan { On = on, Piles = piles, D = d, Length = s.Length, H = raft.B, Spacing = sp, N = n, G = g, Capacity = cap, Midas = loads.Midas(on), Ok = piles.Count > 0 && n + g <= cap, Why = piles.Count == 0 ? "asnjë pilotë nuk nxë këtu" : n + g <= cap ? "" : $"{n + g:0} kN > {cap:0} kN: afro pilotat ose rrit diametrin", Head = top - raft.B + r.PileEmbed };
    }

    /// <summary>Koka (kur ka konturë) dhe pilotat, me tipet që njohin fletët K-TH; id-të merren me radhë.</summary>
    public static List<Element> Elements(CapPlan c, Urim r, double z, IReadOnlyList<string> ids)
    {
        var res = new List<Element>(); int k = 0; double head = c.Head ?? z - c.H + r.PileEmbed;
        if (c.Head is null && c.Poly.Count >= 3) res.Add(Plate(ids[k++], $"KOKË {c.Piles.Count}P h{Num.Cm(c.H)}", c.Poly, c.H, z));
        foreach (var q in c.Piles) res.Add(new Element { Id = ids[k++], Cat = Cat.Foundation, Role = "pilotë", Type = $"PILOTA D{Num.Cm(c.D)}", B = c.D, H = c.D, P1 = At(q, head - c.Length), P2 = At(q, head), Profile = new Profile { Kind = ShapeKind.Circle, D = c.D } });
        return res;
    }
}
