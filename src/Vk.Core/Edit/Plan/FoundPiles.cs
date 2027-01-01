using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Pilotat që vizatohen: diametri, gjatësia, aftësia në shfrytëzim (kN, nga raporti); numri dhe lartësia e kokës 0 = i gjen programi.</summary>
public sealed record PileSpec(double D = 600, double Length = 18000, double Capacity = 1100, int Count = 0, double H = 0, double Spacing = 0, int Turn = 0, PileLayout Form = PileLayout.Auto);

/// <summary>Pilotat nën radier: të zgjedhura nga programi, në grupe nën kolonat dhe muret, ose rrjetë e barabartë.</summary>
public enum PileLayout { Auto, Groups, Grid }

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
    /// <summary>Momenti i kolonës (kNm) që mbetet te trarët lidhës: koka me një pilotë ose një rresht nuk e mban vetë.</summary>
    public double TieM { get; init; }
    /// <summary>Pilota më e ngarkuar nën radier në shfrytëzim (kN), me shpërndarjen e pllakës mbi susta; 0 = nuk është radier.</summary>
    public double Most { get; init; }
    public bool Ok { get; init; }
    public string Why { get; init; } = "";
    /// <summary>Pllaka e përbashkët nën muret e një kafazi: hyn te modeli si radier i vogël mbi pilota.</summary>
    public bool Core { get; init; }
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
    public static CapPlan Cap(VkProject p, Urim r, FootLoads loads, Element col, PileSpec s, double z, IReadOnlyList<Element>? ties = null)
    {
        r = r.For(p.Info); double d = s.D, n0 = loads[col].N, sp = s.Spacing > 0 ? s.Spacing : Up(r.PileSpacing * d, 50), e = d / 2 + r.CapEdgeMin, min = Up(Math.Max(col.B, col.H) + 200, 100);
        // boshti i gjatë i kokës shkon pas anës së gjatë të kolonës
        double a = AngleOf(p, new[] { col }) + (col.H > col.B + 1 ? Math.PI / 2 : 0) + s.Turn * Math.PI / 2; var c0 = Base(col).XY; double h = s.H > 0 ? s.H : Up(d + 200, 100); int at = 0; CapDesign? cd = null; bool pileBad = false; string pileWhy = ""; List<P2> piles = new(), poly = new(); double g = 0; int n = 1; (double H, CapDesign Cd, bool Bad, string Why, int N)? best = null;
        double Weight(double t) => 25 * Math.Abs(Geo.Area(poly)) / 1e6 * t / 1000;
        for (int i = 0; i < 60; i++)
        {
            n = s.Count > 0 ? s.Count : CapCounts[at]; (piles, poly) = Layout(n, sp, e, min); g = Weight(h);
            if (s.Count <= 0 && at < CapCounts.Length - 1 && n0 + g > n * s.Capacity) { at++; continue; }
            piles = piles.Select(q => c0 + q.Rot(a)).ToList(); poly = poly.Select(q => c0 + q.Rot(a)).ToList();
            var trial = Trial(p, r, loads, new[] { col }, Elements(new CapPlan { Poly = poly, Piles = piles, D = d, Length = s.Length, H = h }, r, z, Enumerable.Range(0, 40).Select(k => $"p{k}").ToList()).Concat(ties ?? Array.Empty<Element>()));
            var (pd, caps) = PileDesign.Run(trial, r); cd = caps.FirstOrDefault(); pileBad = pd.Any(x => x.Fail); pileWhy = pd.Where(x => x.Fail).SelectMany(x => x.Warnings).FirstOrDefault() ?? "";
            // pilota që e kalon aftësinë do pilota të tjera, jo kokë më të lartë
            if (cd is not null && Over(cd) && s.Count <= 0 && at < CapCounts.Length - 1) { at++; continue; }
            // momenti që mbetet pa mbajtës (një pilotë, një rresht) do pilota në të dy drejtimet
            if (cd is { Untied: true, Short: false } && s.Count <= 0 && at < CapCounts.Length - 1 && CapCounts[at] < 3) { at++; continue; }
            if (cd is null || !cd.Short || Over(cd) || s.H > 0) break;
            // lartësia që nuk ndihmon nuk rritet kot: mbetet më e vogla me më pak mangësi
            if (best is null || best.Value.N != n || cd.Warnings.Count < best.Value.Cd.Warnings.Count) best = (h, cd, pileBad, pileWhy, n);
            if (h >= 2500) { (h, cd, pileBad, pileWhy, _) = best.Value; g = Weight(h); break; }
            h += 100;
        }
        bool load = n0 + g <= n * s.Capacity + 0.5; string why = !load ? $"{n0 + g:0} kN me peshën e kokës > {n} × {s.Capacity:0} kN" : cd is null ? "koka nuk u llogarit" : cd.Fail ? cd.Warnings.LastOrDefault() ?? "koka nuk kalon" : pileBad ? pileWhy : "";
        return new CapPlan { On = new() { col }, Poly = poly, Piles = piles, D = d, Length = s.Length, H = h, Spacing = sp, N = n0, G = g, Capacity = n * s.Capacity, Midas = loads[col].Midas, Theta = cd?.ThetaMin ?? 0, TieM = cd?.TieM ?? 0, Ok = load && cd is { Fail: false } && !pileBad, Why = why };
    }

    /// <summary>Kokat e disa kolonave; ato që preken shënohen, sepse aty duhet kokë e përbashkët ose radier mbi pilota.</summary>
    public static List<CapPlan> Caps(VkProject p, Urim r, FootLoads n, IReadOnlyList<Element> cols, PileSpec s, double z, out List<string> replaced, (double B, double H)? tie = null)
    {
        // trarët lidhës që vihen bashkë me kokat dhe ata që janë: momentin që nuk e mban një rresht pilotash e mbajnë ata
        var ties = p.Of(Cat.Beam).Where(b => Footings.IsTie(b) && Math.Abs(Math.Max(b.P1.Z, b.P2.Z) - z) <= 200).ToList();
        if (tie is { } tb) ties.AddRange(Ties(p, z, tb.B, cols.Select(c => (IReadOnlyList<P2>)Box(Base(c).XY, 0, 400, 400))).Select((t, i) => { var e = Tie(t.A, t.B, tb.B, tb.H, z, $"lidhës{i}"); e.Role = "lidhës"; return e; }));
        List<Element> By(Element c) { var q = Base(c).XY; return ties.Where(t => (t.P1.XY - q).Len < 600 || (t.P2.XY - q).Len < 600).ToList(); }
        replaced = Own(p, cols, z).Select(e => e.Id).ToList(); var gone = replaced.ToHashSet(); var res = cols.Select(c => Cap(p, r, n, c, s, z, By(c))).ToList(); var there = Plates(p).Where(f => !gone.Contains(f.Id)).Select(f => f.Outline.Select(q => q.XY).ToList()).ToList();
        for (int i = 0; i < res.Count; i++) if (res.Where((o, j) => j != i && Touch(res[i].Poly, o.Poly)).Any() || there.Any(o => Touch(res[i].Poly, o))) res[i] = Bad(res[i], "kokat mbivendosen: këtu duhet radier mbi pilota");
        return res;
    }

    static bool Over(CapDesign c) => c.PileCapacity > 0 && c.PileN > c.PileCapacity + 0.5;

    static CapPlan Bad(CapPlan c, string why) => new()
    { On = c.On, Poly = c.Poly, Piles = c.Piles, D = c.D, Length = c.Length, H = c.H, Spacing = c.Spacing, N = c.N, G = c.G, Capacity = c.Capacity, Midas = c.Midas, Theta = c.Theta, TieM = c.TieM, Core = c.Core, Why = why, Head = c.Head };

    /// <summary>
    /// Pilotat nën muret e një projekti: muret që mbyllin një pus marrin një pllakë të përbashkët (katër shirita do të mbuloheshin njëri mbi tjetrin),
    /// muret e tjera nga një shirit.
    /// </summary>
    public static List<CapPlan> WallCaps(VkProject p, Urim r, FootLoads n, IReadOnlyList<Element> walls, PileSpec s, double z)
    {
        var res = new List<CapPlan>(); var inCore = new HashSet<Element>();
        foreach (var g in Shafts(WallFeet(p, z)).Where(g => g.Any(walls.Contains)))
        {
            inCore.UnionWith(g); if (g.Any(w => Under(p, (w.P1.XY + w.P2.XY) / 2, z) is not null)) continue; var c = CorePiles(p, r, n, g, s, z);
            if (Feet(p, z).Any(k => !c.On.Contains(k) && Geo.Inside(c.Poly, Base(k).XY)) || Plates(p).Any(f => Touch(c.Poly, f.Outline.Select(q => q.XY).ToList()))) c = Bad(c, "pllaka e kafazit arrin te një themel tjetër: rrotullo atë kokë (R) ose vendos radier mbi pilota"); res.Add(c);
        }
        // te qoshja shiriti i murit më të gjatë vazhdon deri në fund; tjetri nis te faqja e tij: kokat nuk mbulohen dhe pilotat mbeten larg njëra-tjetrës
        var taken = Plates(p).Where(f => PileDesign.IsCap(f) && Math.Abs(f.Outline.Max(o => o.Z) - z) <= 300).Select(f => f.Outline.Select(q => q.XY).ToList()).Concat(res.Select(c => c.Poly)).ToList();
        var there = p.Of(Cat.Foundation).Where(PileDesign.IsPile).Select(e => e.P2.XY).Concat(res.SelectMany(c => c.Piles)).ToList(); var by = new Dictionary<Element, CapPlan>();
        foreach (var w in walls.Where(w => !inCore.Contains(w)).OrderByDescending(w => Math.Round(w.PlanLength))) { var c = by[w] = WallPiles(p, r, n, w, s, z, taken, there); taken.Add(c.Poly); there.AddRange(c.Piles); }
        res.AddRange(walls.Where(by.ContainsKey).Select(w => by[w])); return res;
    }

    /// <summary>
    /// Pllaka e kafazit mbi pilota: pilotat e skajit nën muret e jashtme, sa duhen për forcën; trashësia derisa kalojnë shpimi te cepat e mureve,
    /// hekuri dhe pilotat, me të njëjtën llogaritje si radieri mbi pilota.
    /// </summary>
    public static CapPlan CorePiles(VkProject p, Urim r, FootLoads loads, IReadOnlyList<Element> walls, PileSpec s, double z)
    {
        r = r.For(p.Info); double d = s.D, sp = s.Spacing > 0 ? s.Spacing : Up(r.PileSpacing * d, 50), e = d / 2 + r.CapEdgeMin; var on = walls.Concat(walls.SelectMany(w => WallCols(p, w, z)).Select(x => x.C)).Distinct().ToList(); double n0 = loads.Sum(on);
        var u = walls.OrderByDescending(w => w.PlanLength).Select(w => (w.P2.XY - w.P1.XY).Unit).First(); double a = Math.Atan2(u.Y, u.X); var bb = Geo.BoundsOf(on.SelectMany(w => w.Cat == Cat.Wall ? Long(w, w.B / 2) : PlanEl.Outline(w)).Select(q => q.Rot(-a))); var mid = bb.Center;
        double Step(double w, int k) => Math.Max(sp, (w - d) / (k - 1)); double Half(double w, int k) => Math.Max(Step(w, k) * (k - 1) / 2 + e, w / 2 + 150); double Area(int i, int j) => 4 * Half(bb.W, i) * Half(bb.H, j) / 1e6;
        double h = s.H > 0 ? s.H : Up(d + 200, 100), g = 0; int least = 0, nx = 2, ny = 2; var piles = new List<P2>(); var poly = new List<P2>(); string why = ""; bool ok = false; var clock = System.Diagnostics.Stopwatch.StartNew(); VkProject? bare = null; (double H, int Bad, string Why, int N)? best = null;
        // numrat që mbajnë forcën, nga më i liri; pilota jo më larg se 6Ø nga njëra-tjetra
        var tries = Enumerable.Range(2, 9).SelectMany(i => Enumerable.Range(2, 9).Select(j => (I: i, J: j))).Where(q => Step(bb.W, q.I) <= Math.Max(sp, 6 * d) && Step(bb.H, q.J) <= Math.Max(sp, 6 * d)).OrderBy(q => q.I * q.J * Math.PI * d * d / 4e6 * s.Length / 1000 + Area(q.I, q.J) * h / 1000).ToList();
        bool Holds((int I, int J) q) => n0 + 25 * Area(q.I, q.J) * h / 1000 <= q.I * q.J * s.Capacity + 0.5;
        for (int it = 0; it < 12; it++)
        {
            var can = tries.Where(q => s.Count <= 0 || q.I * q.J == s.Count).Where(q => q.I * q.J >= least && Holds(q)).ToList(); if (can.Count == 0) can = tries.Where(q => q.I * q.J == s.Count).DefaultIfEmpty(tries.MaxBy(q => q.I * q.J)).ToList(); (nx, ny) = can[0]; double sx = Step(bb.W, nx), sy = Step(bb.H, ny), hx = Half(bb.W, nx), hy = Half(bb.H, ny); g = 25 * Area(nx, ny) * h / 1000;
            piles = Enumerable.Range(0, ny).SelectMany(j => Enumerable.Range(0, nx).Select(i => (mid + new P2((i - (nx - 1) / 2.0) * sx, (j - (ny - 1) / 2.0) * sy)).Rot(a))).ToList(); poly = new[] { new P2(-hx, -hy), new P2(hx, -hy), new P2(hx, hy), new P2(-hx, hy) }.Select(q => (mid + q).Rot(a)).Select(q => new P2(Math.Round(q.X), Math.Round(q.Y))).ToList();
            if (!Holds((nx, ny))) { why = $"{n0 + g:0} kN me peshën e pllakës > {nx * ny} × {s.Capacity:0} kN"; break; }
            // projekti pa themelet e tjera: ngarkesat e mureve janë të vërteta, llogaritet vetëm kjo pllakë
            if (bare is null) { bare = PlanEdit.GeoClone(p); bare.Elements.RemoveAll(x => x.Cat == Cat.Foundation || Footings.IsTie(x)); }
            var trial = PlanEdit.GeoClone(bare); trial.Elements.AddRange(Elements(new CapPlan { Poly = poly, Piles = piles, D = d, Length = s.Length, H = h, Core = true }, r, z, Enumerable.Range(0, piles.Count + 1).Select(k => $"kafazi{k}").ToList())); foreach (var x in trial.Elements.TakeLast(piles.Count + 1)) x.BaseLevel = p.Levels.MinBy(l => Math.Abs(l.Elev - z))?.Id ?? "";
            if (PileDemand.Of(trial, r).Values.Select(x => x.Serve).DefaultIfEmpty(0).Max() is var most && most > s.Capacity + 0.5 && s.Count <= 0 && tries.Any(q => q.I * q.J > nx * ny))
            {
                // muri i rëndë ngarkon më shumë pilotat e veta: sa herë e kalon, aq më shumë pilota
                least = Math.Max(nx * ny + 1, (int)Math.Ceiling(nx * ny * Math.Min(2, most / s.Capacity))); why = $"pilota mban {most:0} > {s.Capacity:0} kN: këtu duhet radier mbi pilota ose pilota më të gjata"; continue;
            }
            var fd = SlabDesign.Run(trial, r, null, f => f.Lowest).FirstOrDefault(f => f.Raft); if (fd is null) { why = "pllaka nuk u llogarit"; break; }
            var bads = Checks.SlabChecks.Lines(fd, "kafazi0", h).Where(l => !l.Ok).ToList(); var bad = bads.FirstOrDefault(); if (most > s.Capacity + 0.5) { why = $"pilota mban {most:0} > {s.Capacity:0} kN: shto pilota ose zgjati"; break; }
            if (bad is null) { ok = true; why = ""; break; } why = $"{char.ToLower(bad.Name[0])}{bad.Name[1..]}: {bad.Value} {bad.Limit}"; if (s.H > 0) break;
            if (best is null || best.Value.N != piles.Count || bads.Count < best.Value.Bad) best = (h, bads.Count, why, piles.Count);
            if (h >= 2500 || it == 11 || clock.ElapsedMilliseconds > 4000) { (h, _, why, _) = best.Value; g = 25 * Area(nx, ny) * h / 1000; break; }
            h += 100;
        }
        return new CapPlan { On = on, Poly = poly, Piles = piles, D = d, Length = s.Length, H = h, Spacing = Math.Min(Step(bb.W, nx), Step(bb.H, ny)), N = n0, G = g, Capacity = piles.Count * s.Capacity, Midas = loads.Midas(on), Theta = 90, Ok = ok, Why = why, Core = true };
    }

    /// <summary>
    /// Pilotat nën një mur: një rresht me largësi të barabartë përgjatë murit, dy rreshta kur një nuk e mban forcën; koka është një tra i trashë
    /// sa gjerësia e tyre.
    /// </summary>
    /// <param name="taken">Kokat që janë tashmë aty (ose që vendosen bashkë me këtë): shiriti nis te faqja e tyre.</param>
    /// <param name="there">Pilotat e tyre.</param>
    public static CapPlan WallPiles(VkProject p, Urim r, FootLoads loads, Element w, PileSpec s, double z, IReadOnlyList<List<P2>>? taken = null, IReadOnlyList<P2>? there = null)
    {
        taken ??= Array.Empty<List<P2>>(); there ??= Array.Empty<P2>(); bool Taken(P2 q) => taken.Any(t => Geo.Inside(t, q));
        r = r.For(p.Info); double d = s.D, sp = s.Spacing > 0 ? s.Spacing : Up(r.PileSpacing * d, 50), e = d / 2 + r.CapEdgeMin, len = (w.P2.XY - w.P1.XY).Len, h = s.H > 0 ? s.H : Up(Math.Max(d, 600), 100); var u = (w.P2.XY - w.P1.XY).Unit; var mid = (w.P1.XY + w.P2.XY) / 2;
        // kolona e qoshes bie e gjitha mbi kokën që e ka nën vete
        var cs = WallCols(p, w, z).Where(x => !Taken(Base(x.C).XY)).Select(x => (x.C, Share: 1.0)).ToList(); var part = cs.ToDictionary(x => x.C, x => x.Share); double n0 = loads[w].N + cs.Sum(x => loads[x.C].N * x.Share);
        // pilotat e skajit nën skajet e murit; ku skaji bie te një kokë tjetër, koka nis te faqja e saj dhe pilota e parë një hap larg pilotave të saj
        (double T0, double T1, double A, double B) Room(int rows)
        {
            double wide = Math.Max((rows - 1) * sp / 2 + e, w.B / 2 + 100); P2 o = w.P1.XY; double[] across = { -wide + 5, 0, wide - 5 }, lanes = Enumerable.Range(0, rows).Select(j => (j - (rows - 1) / 2.0) * sp).ToArray();
            (double Edge, double First)? From(P2 a, P2 way)
            {
                if (!Taken(a)) return null; double t = 0; while (t < len && across.Any(q => Taken(a + way * t + way.Perp * q))) t += 10;
                double f = t + e; while (f < len && lanes.Any(q => there.Any(k => (k - (a + way * f + way.Perp * q)).Len < sp - 1))) f += 10; return (t, f);
            }
            // pilota e qoshes nën vetë qoshen, me kokën deri te faqja e jashtme e kokës tjetër
            double p0 = Past(p, w, w.P1.XY, u * -1, z, wide), p1 = Past(p, w, w.P2.XY, u, z, wide);
            var i0 = From(o, u); var i1 = From(w.P2.XY, u * -1); double a0 = i0?.First ?? Math.Min(d / 2, e - p0), b0 = len - (i1?.First ?? Math.Min(d / 2, e - p1)); if (a0 > b0) a0 = b0 = i0 is null && i1 is null ? len / 2 : ((i0?.Edge ?? 0) + len - (i1?.Edge ?? 0)) / 2;
            return (i0?.Edge ?? Math.Min(-Math.Max(100, p0), a0 - e), i1 is { } x ? len - x.Edge : Math.Max(len + Math.Max(100, p1), b0 + e), a0, b0);
        }
        var room = new[] { Room(1), Room(2) }; double Run(int rows) => room[rows - 1].B - room[rows - 1].A; int Most(int rows) => Math.Max(1, (int)Math.Floor(Run(rows) / sp) + 1);
        int most = Most(1), fewest = Math.Max(Run(1) + d > 2 * sp ? 2 : 1, (int)Math.Ceiling(Run(1) / (6 * d)) + 1); double Own(int rows) => 25 * (room[rows - 1].T1 - room[rows - 1].T0) * ((rows - 1) * sp + 2 * e) / 1e6 * h / 1000;
        if (room[0].T1 - room[0].T0 < 2 * e - 1) return new CapPlan { On = new() { w }, Poly = taken.OrderBy(t => Geo.DistToPoly(t, mid)).First(), D = d, Length = s.Length, H = h, N = n0, Midas = loads[w].Midas, Why = "muri i shkurtër mbetet mes dy kokave: zgjati ato deri nën të" };
        int rows = 1, n = s.Count > 0 ? Math.Min(s.Count, most) : Math.Clamp((int)Math.Ceiling((n0 + Own(1)) / s.Capacity), Math.Min(fewest, most), most); if (s.Count <= 0 && n0 + Own(1) > n * s.Capacity) { rows = 2; most = Most(2); n = Math.Clamp((int)Math.Ceiling((n0 + Own(2)) / s.Capacity / 2), Math.Min(fewest, most), most); }
        double step = 0, g = 0; var piles = new List<P2>(); var poly = new List<P2>(); CapDesign? cd = null;
        void Lay()
        {
            var (t0, t1, a, b) = room[rows - 1]; step = n > 1 ? (b - a) / (n - 1) : 0; double wide = Math.Max((rows - 1) * sp / 2 + e, w.B / 2 + 100); piles.Clear();
            for (int j = 0; j < rows; j++) for (int i = 0; i < n; i++) piles.Add(w.P1.XY + u * (n > 1 ? a + i * step : (a + b) / 2) + u.Perp * ((j - (rows - 1) / 2.0) * sp));
            poly = new[] { new P2(t0, -wide), new P2(t1, -wide), new P2(t1, wide), new P2(t0, wide) }.Select(q => w.P1.XY + u * q.X + u.Perp * q.Y).ToList();
        }
        Lay(); (double H, CapDesign Cd, int N)? best = null;
        for (int i = 0; i < 60; i++)
        {
            var (_, caps) = PileDesign.Run(Trial(p, r, loads, cs.Select(x => x.C).Prepend(w), Elements(new CapPlan { Poly = poly, Piles = piles, D = d, Length = s.Length, H = h }, r, z, Enumerable.Range(0, piles.Count + 1).Select(k => $"p{k}").ToList()), e => part.GetValueOrDefault(e, 1)), r);
            cd = caps.FirstOrDefault();
            // kolona e qoshes ngarkon më shumë skajin: shtohen pilota (pastaj një rresht i dytë), jo lartësi
            if (cd is not null && Over(cd) && s.Count <= 0 && (n < most || rows == 1)) { if (n < most) n++; else { rows = 2; most = Most(2); n = Math.Max(Math.Min(fewest, most), n / 2 + 1); } Lay(); continue; }
            if (cd is null || !cd.Short || Over(cd) || s.H > 0) break;
            if (best is null || best.Value.N != piles.Count || cd.Warnings.Count < best.Value.Cd.Warnings.Count) best = (h, cd, piles.Count);
            if (h >= 2500) { (h, cd, _) = best.Value; break; }
            h += 100;
        }
        g = Own(rows); bool load = n0 + g <= piles.Count * s.Capacity + 0.5;
        // muri ngjitur me kafazin: shiriti bie mbi pllakën e tij edhe pasi skajet u shkurtuan
        bool over = piles.Any(Taken) || there.Any(q => Geo.Inside(poly, q));
        return new CapPlan { On = cs.Select(x => x.C).Prepend(w).ToList(), Poly = poly, Piles = piles, D = d, Length = s.Length, H = h, Spacing = n > 1 ? step : sp, N = n0, G = g, Capacity = piles.Count * s.Capacity, Midas = loads[w].Midas, Theta = cd?.ThetaMin ?? 90, Ok = load && !over && cd is not { Fail: true }, Why = over ? "shiriti bie mbi një themel tjetër: vendos radier mbi pilota nën të dy" : !load ? $"{n0 + g:0} kN > {piles.Count} × {s.Capacity:0} kN" : cd is { Fail: true } ? cd.Warnings.LastOrDefault() ?? "koka nuk kalon" : "" };
    }

    /// <summary>
    /// Pilotat nën një radier, me skajet të paktën 15 cm brenda. Pa largësi të shkruar dalin nga forca (<see cref="RaftPiles"/>); me largësi, rrjetë e barabartë
    /// në mes të konturës. Pilotat që janë tashmë aty nuk përsëriten.
    /// </summary>
    public static CapPlan PileGrid(VkProject p, Urim r, FootLoads loads, Element raft, PileSpec s, double angle)
    {
        r = r.For(p.Info); double d = s.D, sp = s.Spacing > 0 ? s.Spacing : Up(r.PileSpacing * d, 50), top = raft.Outline.Max(q => q.Z), in0 = d / 2 + r.CapEdgeMin; var poly = raft.Outline.Select(q => q.XY).ToList(); var holes = raft.Holes.Where(h => h.Count > 2).Select(h => h.Select(q => q.XY).ToList()).ToList();
        var loc = poly.Select(q => q.Rot(-angle)).ToList(); var bb = Geo.BoundsOf(loc); int nx = Math.Max(1, (int)Math.Floor((bb.W - 2 * in0) / sp) + 1), ny = Math.Max(1, (int)Math.Floor((bb.H - 2 * in0) / sp) + 1);
        var there = p.Of(Cat.Foundation).Where(PileDesign.IsPile).Select(e => e.P2.XY).ToList(); var piles = new List<P2>();
        bool Free(P2 q) => Geo.Inside(poly, q) && Geo.DistToPoly(poly, q) >= in0 - 1 && !holes.Any(h => Geo.Inside(h, q) || Geo.DistToPoly(h, q) < in0 - 1);
        var mine = there.Where(t => Geo.Inside(poly, t)).ToList(); var auto = s.Spacing > 0 ? null : RaftLayout(p, r, raft, s, angle, mine, Free); if (auto is not null) piles = auto; else
        for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
            {
                var q = (bb.Center + new P2((i - (nx - 1) / 2.0) * sp, (j - (ny - 1) / 2.0) * sp)).Rot(angle); if (!Free(q) || there.Any(t => (t - q).Len < 2 * d)) continue; piles.Add(q);
            }
        double area = Math.Abs(Geo.Area(poly)) / 1e6, g = 25 * area * raft.B / 1000; var on = Feet(p, top).Where(c => Geo.Inside(poly, Base(c).XY)).Concat(WallFeet(p, top).Where(w => Geo.Inside(poly, (w.P1.XY + w.P2.XY) / 2))).ToList(); double n = loads.Sum(on), cap = (piles.Count + there.Count(t => Geo.Inside(poly, t))) * s.Capacity;
        var every = mine.Concat(piles).ToList(); double most = piles.Count == 0 ? 0 : RaftReactions(raft, every, s, PileDemand.Loads(p, raft, r), r, ConcreteClass.Of(p.Info, raft)).Max(); bool each = most <= s.Capacity + 0.5;
        if (auto is not null && every.Count > 1) sp = every.SelectMany((a, i) => every.Skip(i + 1).Select(b => (a - b).Len)).Min();
        return new CapPlan { On = on, Piles = piles, D = d, Length = s.Length, H = raft.B, Spacing = sp, N = n, G = g, Capacity = cap, Most = most, Midas = loads.Midas(on), Ok = piles.Count > 0 && n + g <= cap && each, Why = piles.Count == 0 ? "asnjë pilotë nuk nxë këtu" : n + g <= cap ? each ? "" : $"pilota më e ngarkuar mban {most:0} > {s.Capacity:0} kN: afro pilotat ose rrit diametrin" : $"{n + g:0} kN > {cap:0} kN: afro pilotat ose rrit diametrin", Head = top - raft.B + r.PileEmbed };
    }

    /// <summary>Koka (kur ka konturë) dhe pilotat, me tipet që njohin fletët K-TH; id-të merren me radhë.</summary>
    public static List<Element> Elements(CapPlan c, Urim r, double z, IReadOnlyList<string> ids)
    {
        var res = new List<Element>(); int k = 0; if (c.Piles.Count == 0) return res; double head = c.Head ?? z - c.H + r.PileEmbed;
        if (c.Head is null && c.Poly.Count >= 3) res.Add(Plate(ids[k++], c.Core ? $"Radier {Num.Cm(c.H)}" : $"KOKË {c.Piles.Count}P h{Num.Cm(c.H)}", c.Poly, c.H, z));
        foreach (var q in c.Piles) res.Add(new Element { Id = ids[k++], Cat = Cat.Foundation, Role = "pilotë", Type = $"PILOTA D{Num.Cm(c.D)}", B = c.D, H = c.D, P1 = At(q, head - c.Length), P2 = At(q, head), Profile = new Profile { Kind = ShapeKind.Circle, D = c.D } });
        return res;
    }
}
