using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Forma e pishinës së re: drejtkëndësh (edhe i kthyer), rreth, ose polilinjë me vija dhe harqe.</summary>
public enum PoolForm { Rect, Circle, Poly }

/// <summary>Çfarë klikohet: faqja e ujit ose faqja e jashtme e murit.</summary>
public enum PoolFace { Water, Outer }

/// <summary>
/// Parametrat e pishinës së re (mm): lartësia e murit mbi fund, trashësia e murit dhe e fundit, dalja e fundit jashtë murit, sa bie maja nën
/// kuotën e katit (− = mbi të), dhe a hapet soleta e katit.
/// </summary>
public sealed record PoolSpec(double Deep = 1500, double WallT = 250, double T = 300, double Out = 0, double Drop = 0, bool Cut = true)
{
    /// <summary>Thellësi tjetër: muri që ishte sa kërkon rregulli e ndjek atë, dhe fundi nuk mbetet më i hollë se muri.</summary>
    public PoolSpec To(double deep) { double t = Math.Abs(WallT - PoolDesign.MinWall(Deep)) < 1 ? PoolDesign.MinWall(deep) : WallT; return this with { Deep = deep, WallT = t, T = Math.Max(T, t) }; }
}

/// <summary>
/// Pishina e vizatuar: nga kontura e ujit dalin fundi, muret dhe hapja në soletën e katit. Emrat e tipeve janë ata që njeh
/// <see cref="PoolDesign"/>, ndaj vaska drejtkëndëshe armohet vetë te fletët K-PI.
/// </summary>
public sealed class PoolPlan
{
    /// <summary>Faqja e ujit, kundër orës; <see cref="Starts"/> = ku nis çdo mur (indeksi i pikës).</summary>
    public List<P2> Water { get; private init; } = new();
    public List<int> Starts { get; private init; } = new();
    public PoolSpec Spec { get; private init; } = new();
    /// <summary>Kuota e majës së murit dhe e faqes së sipërme të fundit.</summary>
    public double Top { get; private init; }
    public double Bottom => Top - Spec.Deep;
    public List<P2> Outer { get; private init; } = new();
    public List<P2> Slab { get; private init; } = new();
    List<P2> Axis { get; init; } = new();

    public int Walls => Starts.Count;
    public double Area => Math.Abs(Geo.Area(Water));
    public double Volume(PoolSpec s) => Math.Abs(Geo.Area(Slab)) * s.T + (Math.Abs(Geo.Area(Outer)) - Area) * s.Deep;
    /// <summary>Uji kur pishina është plot deri te buza e lirë.</summary>
    public double Litres(double freeboard) => Area * Math.Max(0, Spec.Deep - freeboard);

    /// <summary>Pikat e murit i mbi unazën <paramref name="ring"/>.</summary>
    List<P2> Side(List<P2> ring, int i) { int n = ring.Count, a = Starts[i], b = i + 1 < Starts.Count ? Starts[i + 1] : Starts[0] + n; return Enumerable.Range(a, b - a + 1).Select(k => ring[k % n]).ToList(); }
    public List<P2> WaterSide(int i) => Side(Water, i);
    public bool Straight(int i) => Side(Water, i).Count == 2;

    // ================================================================= nga kontura

    /// <summary>Pishina nga vija e klikuar; me arsyen kur nuk del.</summary>
    public static (PoolPlan? Plan, string Why) Of(PlanLine line, PoolSpec s, PoolFace face, double level)
    {
        var ring = new List<P2>(); var st = new List<int>(); var e = line.Edges().Where(x => (x.B - x.A).Len > 1).ToList(); if (e.Count < 2) return (null, "kontura nuk mbyllet");
        List<List<P2>> l = e.Select(x => x.Path ?? new List<P2> { x.A, x.B }).ToList();
        if (Geo.Area(l.SelectMany(x => x.Take(x.Count - 1)).ToList()) < 0) l = l.AsEnumerable().Reverse().Select(x => x.AsEnumerable().Reverse().ToList()).ToList();
        foreach (var x in l) { st.Add(ring.Count); ring.AddRange(x.Take(x.Count - 1)); }
        if (ring.Count < 3) return (null, "kontura nuk mbyllet"); if (PlanEdit.SelfCuts(ring)) return (null, "kontura pret veten"); if (Math.Abs(Geo.Area(ring)) < 1e5) return (null, "vaska është shumë e vogël");
        return Make(ring, st, s, level - s.Drop, face == PoolFace.Outer ? s.WallT : 0);
    }

    /// <summary>Nga unaza <paramref name="ring"/>, që është <paramref name="to"/> mm jashtë faqes së ujit.</summary>
    static (PoolPlan? Plan, string Why) Make(List<P2> ring, List<int> starts, PoolSpec s, double top, double to)
    {
        List<P2> At(double d) => Math.Abs(d) < 0.01 ? ring.ToList() : Geo.Offset(ring, d); bool Ok(List<P2> q) { for (int i = 0; i < q.Count; i++) if ((q[(i + 1) % q.Count] - q[i]).Dot(ring[(i + 1) % q.Count] - ring[i]) <= 0) return false; return !PlanEdit.SelfCuts(q); }
        var water = At(to); var axis = At(to - s.WallT / 2); var outer = At(to - s.WallT); var slab = At(to - s.WallT - s.Out);
        if (!new[] { water, axis, outer, slab }.All(Ok)) return (null, "muri nuk hyn te një brinjë: bëje brinjën më të gjatë ose murin më të hollë");
        if (Math.Abs(Geo.Area(water)) < 5e5) return (null, "vaska është shumë e vogël");
        return (new PoolPlan { Water = water, Starts = starts, Spec = s, Top = top, Outer = outer, Slab = slab, Axis = axis }, "");
    }

    static double R(double v) => Math.Round(v, 1) + 0.0;
    static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");

    /// <summary>Fundi, pastaj muret me radhë; pa id.</summary>
    public List<Element> Elements(VkProject p)
    {
        double z = Bottom, t = Spec.WallT; string up = p.LevelAt(Top, Water[0])?.Name ?? "";
        var res = new List<Element> { new() { Id = "", Cat = Cat.Slab, Type = $"Soletë pishine {Cm(Spec.T)}", B = Spec.T, BaseLevel = up, Outline = Slab.Select(q => new P3(R(q.X), R(q.Y), z)).ToList() } };
        for (int i = 0; i < Walls; i++)
        {
            var l = Side(Axis, i).Select(q => new P3(R(q.X), R(q.Y), z)).ToList();
            res.Add(new Element { Id = "", Cat = Cat.Wall, Type = $"MUR PISHINE {Cm(t)}", B = t, H = Spec.Deep, P1 = l[0], P2 = l[^1], TopLevel = up, Path = l.Count > 2 ? l : null });
        }
        return res;
    }

    // ================================================================= nga modeli

    /// <summary>Drejtkëndësh: katër mure të drejta pingul me njëri-tjetrin.</summary>
    public bool IsRect => Water.Count == 4 && Walls == 4 && Enumerable.Range(0, 4).All(i => Math.Abs((Water[(i + 1) % 4] - Water[i]).Unit.Dot((Water[(i + 2) % 4] - Water[(i + 1) % 4]).Unit)) < 0.01);
    /// <summary>Rreth: gjithë pikat e ujit në të njëjtën largësi nga qendra.</summary>
    public double? Radius { get { if (Water.Count < 8) return null; var c = Geo.Centroid(Water); double a = Water.Min(q => (q - c).Len), b = Water.Max(q => (q - c).Len); return b - a < 0.01 * b + 3 ? Math.Round((a + b) / 2) : null; } }
    /// <summary>Drejtkëndëshi: cepi poshtë majtas, dhe përmasat e ujit sipas X-it dhe Y-së së tij.</summary>
    (int K, double Lx, double Ly) Rect()
    {
        int k = Enumerable.Range(0, 4).MinBy(i => Water[i].X + Water[i].Y); var u = Water[(k + 1) % 4] - Water[k]; var v = Water[(k + 3) % 4] - Water[k]; return (k, u.Len, v.Len);
    }
    public (double Lx, double Ly)? Size => IsRect ? (Rect().Lx, Rect().Ly) : null;

    /// <summary>E njëjta pishinë me parametra të tjerë; te drejtkëndëshi cepi poshtë majtas mbetet, te rrethi qendra.</summary>
    public (PoolPlan? Plan, string Why) With(PoolSpec s, double level, (double Lx, double Ly)? size = null, double? radius = null)
    {
        var w = Water.ToList();
        if (size is { } z && IsRect) { var (k, _, _) = Rect(); P2 o = w[k], u = (w[(k + 1) % 4] - o).Unit * z.Lx, v = (w[(k + 3) % 4] - o).Unit * z.Ly; w[(k + 1) % 4] = o + u; w[(k + 2) % 4] = o + u + v; w[(k + 3) % 4] = o + v; }
        else if (radius is { } r && Radius is not null) { var c = Geo.Centroid(w); w = w.Select(q => c + (q - c).Unit * r).ToList(); }
        return Make(w, Starts, s, level - s.Drop, 0);
    }

    /// <summary>
    /// Pishina që është në model: muret lidhen skaj me skaj. <c>Same</c> = të gjitha muret me një trashësi, një bazë dhe një majë, pra mund të
    /// rindërtohet nga numrat; null kur muret nuk mbyllin një vaskë.
    /// </summary>
    public static (PoolPlan Plan, List<Element> Walls, bool Same)? Read(VkProject p, Element slab, double level)
    {
        var walls = PoolDesign.WallsOf(p, slab); if (walls.Count < 2 || walls.Count > 60) return null; double T(Element w) => w.B > 0 ? w.B : 250; double z = slab.Outline.Max(q => q.Z), H = walls.Max(w => Math.Min(w.P1.Z, w.P2.Z) + w.H) - z, t = walls.Max(T);
        List<P2> Pts(Element w) => w.Path is { Count: > 1 } l ? l.Select(q => q.XY).ToList() : new List<P2> { w.P1.XY, w.P2.XY };
        var ring = new List<P2>(); var st = new List<int>(); var order = new List<Element>(); var rest = walls.Skip(1).ToList(); var at = Pts(walls[0]); var first = at[0]; Take(walls[0], at);
        while (rest.Count > 0)
        {
            var end = at[^1]; var nx = rest.Select(w => { var l = Pts(w); double a = (l[0] - end).Len, b = (l[^1] - end).Len; return (W: w, L: a <= b ? l : l.AsEnumerable().Reverse().ToList(), D: Math.Min(a, b)); }).MinBy(x => x.D);
            if (nx.D > 60) return null; rest.Remove(nx.W); at = nx.L; Take(nx.W, at);
        }
        if ((at[^1] - first).Len > 60 || ring.Count < 3) return null;
        if (Geo.Area(ring) < 0)
        {
            var l = order.Select((w, i) => { int a = st[i], b = i + 1 < st.Count ? st[i + 1] : ring.Count; return (W: w, P: Enumerable.Range(a, b - a + 1).Select(k => ring[k % ring.Count]).Reverse().ToList()); }).Reverse().ToList();
            ring = new(); st = new(); order = new(); foreach (var (w, q) in l) Take(w, q);
        }
        double off = Math.Max(0, Enumerable.Range(0, slab.Outline.Count).Select(i => (slab.Outline[i].XY + slab.Outline[(i + 1) % slab.Outline.Count].XY) / 2).Select(q => Geo.DistToPoly(ring, q) - t / 2).OrderBy(d => d).ElementAt(slab.Outline.Count / 2)); if (off < 5) off = 0;
        var (plan, _) = Make(ring, st, new PoolSpec(Math.Round(H, 1), t, slab.B > 0 ? slab.B : 300, Math.Round(off), Math.Round(level - z - H, 1)), z + H, t / 2); if (plan is null) return null;
        bool same = walls.All(w => Math.Abs(T(w) - t) < 1 && Math.Abs(Math.Min(w.P1.Z, w.P2.Z) - z) < 5 && Math.Abs(Math.Min(w.P1.Z, w.P2.Z) + w.H - z - H) < 5 && w.Openings.Count == 0) && Math.Abs(Math.Abs(Geo.Area(plan.Slab)) - Math.Abs(Geo.Area(slab.Outline.Select(q => q.XY).ToList()))) < 0.02 * Math.Abs(Geo.Area(plan.Slab));
        return (plan, order, same);
        void Take(Element w, List<P2> l) { order.Add(w); st.Add(ring.Count); ring.AddRange(l.Take(l.Count - 1)); }
    }

    /// <summary>Soleta e katit mbulon pishinën (depozitë, pishinë e mbyllur): hapja nuk i përket asaj.</summary>
    static bool Covered(VkProject p, PoolPlan q)
    {
        double all = q.Area, sum = 0; var body = Region2.Of(q.Water);
        foreach (var s in p.Of(Cat.Slab).Where(s => s.Outline.Count > 2 && !PoolDesign.IsPoolSlab(s) && Math.Abs(s.Outline.Max(x => x.Z) - q.Top) <= 200))
            sum += Region2.Area(Region2.And(new[] { Region2.Of(new[] { s.Outline }.Concat(s.Holes.Where(h => h.Count > 2)).Select(h => (IReadOnlyList<P2>)h.Select(x => x.XY).ToList())) }, new[] { body }));
        return sum > 0.5 * all;
    }

    /// <summary>Hapja e secilës pishinë në soletën e katit: faqja e ujit, që soleta të mbështetet te muri.</summary>
    /// <param name="open">Vetëm ato që kanë sot hapjen e tyre (lëvizja nuk hap soletën mbi një depozitë të mbyllur).</param>
    internal static List<StairPlan.Shaft> Shafts(VkProject p, IEnumerable<string> ids, bool open = false)
    {
        var res = new List<StairPlan.Shaft>(); var want = ids.ToHashSet();
        foreach (var s in p.Of(Cat.Slab).Where(e => want.Contains(e.Id) && PoolDesign.IsPoolSlab(e)).ToList())
            if (Read(p, s, 0) is { } r && !(open && Covered(p, r.Plan))) res.Add(new StairPlan.Shaft(s.Id, r.Plan.Top, Geo.Clean(r.Plan.Water), s.Mark, s.Id) { For = "pishinën" });
        return res;
    }
}
