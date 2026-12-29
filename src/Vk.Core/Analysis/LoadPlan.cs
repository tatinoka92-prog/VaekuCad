using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>Një fushë e planit të ngarkesave: paneli mes trarëve, mureve dhe skajeve të soletës.</summary>
public sealed class LoadField
{
    public PlanSheet.SlabEl Slab { get; init; } = null!;
    public PlanSheet.PanelArea Area { get; init; } = null!;
    /// <summary>Pika më larg skajeve: aty shkruhet vlera dhe me të njihet fusha.</summary>
    public P2 At { get; init; }
    /// <summary>Sa larg skajit është <see cref="At"/> (mm): sa vend ka për shkrimin.</summary>
    public double R { get; init; }
    /// <summary>Kontura (e para) dhe hapjet brenda saj.</summary>
    public List<List<P2>> Rings { get; init; } = new();
    /// <summary>Sipërfaqja mes faqeve dhe ajo me gjysmat e trarëve përreth (m²): me të dytën mblidhen ngarkesat e katit.</summary>
    public double Clear { get; init; }
    public double Gross { get; init; }
    /// <summary>"2–3 / A–B".</summary>
    public string Where { get; init; } = "";
    public bool Tip { get; init; }
    public LoadUse Use { get; init; } = Loads.Uses[0];
    /// <summary>Drejtimi i travetave te soleta në një drejtim: atje shkon ngarkesa e saj.</summary>
    public P2 Rib { get; init; }
    /// <summary>Ngarkesa e vendosur me dorë; null = nga rregullat.</summary>
    public LoadItem? Item { get; init; }
    /// <summary>Pesha vetjake e soletës, shtresat (pa muret e vizatuara) dhe e përkohshmja, kN/m².</summary>
    public double G1 { get; init; }
    public double G2 { get; init; }
    public double Q { get; init; }
    /// <summary>Me muret, vijat dhe pikat e vizatuara brenda saj, si ngarkesë e barazvlershme: kështu armohet.</summary>
    public AreaLoad Design { get; init; }
    public string Name => Item?.Name is { Length: > 0 } n ? n : Short;
    /// <summary>Përdorimi me një fjalë; pjesa jashtë që mbahet nga të dy anët është tarracë, jo ballkon.</summary>
    public string Short => Use.Key == "ballkon" && !Tip ? "Tarracë" : Use.Short;
}

/// <summary>Vija, muri ose pika te një kat: vlera e saj aty dhe çfarë e mban.</summary>
/// <param name="Beam">Metra mbi trarë; <paramref name="Wall"/> mbi mure ose kolona; <paramref name="Slab"/> mbi soletë; <paramref name="Air"/> pa asgjë poshtë.</param>
public sealed record LoadOn(LoadItem Item, double G, double Q, double Beam, double Wall, double Slab, double Air)
{
    public double Total => Item.Kind == LoadKinds.Point ? G : G * Item.Len / 1000;
}

/// <summary>Planet e ngarkesave të një kati: fushat, muret ndarëse, shumat në kN dhe çfarë mungon.</summary>
public sealed class LoadPlan
{
    public Level Level { get; init; } = new();
    public List<LoadField> Fields { get; } = new();
    public List<LoadOn> Items { get; } = new();
    /// <summary>Shumat e katit në kN: betoni (soletat, trarët dhe kolonat e muret mbi to), shtresat, muret, e përkohshmja.</summary>
    public double Self { get; private set; }
    public double Finish { get; private set; }
    public double Partition { get; private set; }
    public double Live { get; private set; }
    public double Area => Fields.Sum(f => f.Gross);
    /// <summary>Masa sizmike e katit: G + ψ2·Q (kN).</summary>
    public double Seismic { get; private set; }
    public List<(string Text, bool Ok, P2? At)> Checks { get; } = new();

    /// <summary>Qelizat e çdo solete me fushën që i merr (1 …; 0 = pa soletë), edhe nën trarë.</summary>
    readonly List<(P2 O, double G, int[,] Own, int First)> _own = new();
    /// <summary>Fusha ku bie pika; nën tra ajo që e merr atë copë të tij.</summary>
    public LoadField? FieldAt(P2 q)
    {
        foreach (var (o, g, own, first) in _own)
        {
            int i = (int)Math.Floor((q.X - o.X) / g), j = (int)Math.Floor((q.Y - o.Y) / g);
            if (i >= 0 && j >= 0 && i < own.GetLength(0) && j < own.GetLength(1) && own[i, j] > 0) return Fields[first + own[i, j] - 1];
        }
        return null;
    }

    /// <summary>Pesha sizmike e një solete, G1 + G2 + ψ2·Q: shuma (kN), momenti i parë (kN·m) dhe i dyti rreth zeros (kN·m²).</summary>
    public readonly record struct Mass(double W, P2 S, double I)
    {
        public Mass Add(double w, P2 at) { var q = at / 1000; return new(W + w, S + q * w, I + w * q.Dot(q)); }
        public static Mass operator +(Mass a, Mass b) => new(a.W + b.W, a.S + b.S, a.I + b.I);
        public P2 At => W > 0 ? S * (1000 / W) : default;
        /// <summary>Rrezja e inercisë rreth qendrës (mm).</summary>
        public double Radius => W > 0 ? Math.Sqrt(Math.Max(0, I / W - (S / W).Dot(S / W))) * 1000 : 0;
    }

    /// <summary>Pesha sizmike sipas soletave, e mbledhur qelizë pas qelize: edhe pjesa nën trarë dhe zonat me ngarkesë tjetër.</summary>
    public Dictionary<PlanSheet.SlabEl, Mass> Masses(VkProject p, Urim r)
    {
        var res = new Dictionary<PlanSheet.SlabEl, Mass>(); var zones = Loads.On(p, Level.Id).Where(l => l.Kind == LoadKinds.Zone && l.Pts.Count >= 3).Select(z => (Z: z, B: Geo.BoundsOf(z.Pts))).ToList();
        foreach (var (o, g, own, first) in _own)
        {
            Mass m = default; double a = g * g / 1e6;
            for (int i = 0; i < own.GetLength(0); i++)
            {
                // rreshti i qelizave: shumat mblidhen sipas fushës, që të mos shumëzohet për çdo qelizë
                double x = (o.X + (i + 0.5) * g) / 1000; int run = 0; double n = 0, sy = 0, syy = 0; void Flush() { if (n == 0) return; var f = Fields[first + run - 1]; double w = (f.G1 + f.G2 + f.Use.Psi2 * f.Q) * a; m = new(m.W + w * n, m.S + new P2(x * n, sy) * w, m.I + w * (x * x * n + syy)); n = sy = syy = 0; }
                for (int j = 0; j < own.GetLength(1); j++)
                {
                    int k = own[i, j]; if (k != run) { Flush(); run = k; } if (k == 0) continue; double y = (o.Y + (j + 0.5) * g) / 1000;
                    if (zones.Count > 0 && zones.LastOrDefault(z => x * 1000 > z.B.MinX && x * 1000 < z.B.MaxX && y * 1000 > z.B.MinY && y * 1000 < z.B.MaxY && Geo.Inside(z.Z.Pts, new P2(x, y) * 1000)).Z is { } zn)
                    {
                        var f = Fields[first + k - 1]; var use = zn.Use.Length > 0 ? Loads.Use(zn.Use) : f.Use; m = m.Add((f.G1 + (zn.G ?? f.G2) + use.Psi2 * (zn.Q ?? (zn.Use.Length > 0 ? use.Of(r) : f.Q))) * a, new P2(x, y) * 1000); continue;
                    }
                    n++; sy += y; syy += y * y;
                }
                Flush();
            }
            res[Fields[first].Slab] = m;
        }
        return res;
    }

    /// <summary>Muret ndarëse, vijat dhe pikat e katit: G + ψ2·Q te vendi i vet.</summary>
    public Mass Lines()
    {
        Mass m = default;
        foreach (var it in Items)
        {
            double w = it.G + 0.3 * it.Q; var q = it.Item.Pts; if (it.Item.Kind == LoadKinds.Point) { if (q.Count > 0) m = m.Add(w, q[0]); continue; }
            for (int i = 1; i < q.Count; i++) { var v = q[i] - q[i - 1]; int n = Math.Max(1, (int)Math.Ceiling(v.Len / 500)); for (int k = 0; k < n; k++) m = m.Add(w * v.Len / n / 1000, q[i - 1] + v * ((k + 0.5) / n)); }
        }
        return m;
    }

    /// <summary>Betoni i katit × 25 (kN): soletat, trarët, shkallët dhe themelet në këtë kuotë, dhe kolonat e muret që ngrihen mbi të deri te kati tjetër.</summary>
    public static double Concrete(VkProject p, Level lv, Urim r)
    {
        var on = Edit.PlanLevel.Of(p, lv); var part = new VkProject { Source = p.Source, Info = p.Info, Levels = p.Levels, Grids = p.Grids, Towers = p.Towers }; 
        // kopje: njohja e themeleve te modeli i pjesshëm nuk prek elementet e projektit
        foreach (var e in on.Els.Select(e => e.E).Distinct()) { var c = e.Shell(); c.Ground = null; if (c.Role == GroundBeams.Role) c.Role = ""; part.Elements.Add(c); }
        var share = new Dictionary<string, double>();
        foreach (var e in on.Els.Where(e => !e.Below))
        {
            // kolona ose muri që kalon disa kate: vetëm pjesa e këtij kati
            double z0 = Math.Min(e.E.P1.Z, e.E.P2.Z), z1 = e.E.Cat == Cat.Wall ? z0 + e.E.H : Math.Max(e.E.P1.Z, e.E.P2.Z);
            share[e.Id] = e.E.Cat is Cat.Column or Cat.Wall && z1 - z0 > 100 ? Math.Clamp((Math.Min(z1, on.Above) - Math.Max(z0, z1 - z0 > 1.5 * (on.Above - lv.Elev) ? lv.Elev : z0)) / (z1 - z0), 0, 1) : 1;
        }
        return 25 * Schedule.ConcreteTakeoff.Of(part, r).Where(i => i.What != Schedule.ConcreteTakeoff.Lean).Sum(i => i.Volume * share.GetValueOrDefault(i.Id));
    }

    public static LoadPlan Of(VkProject p, PlanSheet.Floor fl, Level lv, Urim r, double? self = null)
    {
        r = r.For(p.Info); var res = new LoadPlan { Level = lv }; var sup = fl.Supports; var cuts = sup.Select(x => Region2.Of(x)).ToList(); var posts = Posts(fl);
        foreach (var g in PlanSheet.PanelAreas(fl, sup, ramps: true).GroupBy(x => x.P.S))
        {
            var s = g.Key; var l = g.ToList(); var (near, own) = Spread(s, l.Select(x => x.A).ToList(), fl); res._own.Add((l[0].A.Origin, l[0].A.G, own, res.Fields.Count)); var box = Geo.BoundsOf(s.Outer);
            // kontura e saktë e çdo fushe: soleta pa hapjet, trarët, muret dhe soletat më të vogla mbi të
            double area = Math.Abs(Geo.Area(s.Outer)); var minus = s.Holes.Select(h => Region2.Of(h)).Concat(sup.Zip(cuts).Where(x => Geo.BoundsOf(x.First).Overlaps(box)).Select(x => x.Second))
                .Concat(fl.Slabs.Where(o => o != s && Math.Abs(Geo.Area(o.Outer)) < area && Geo.BoundsOf(o.Outer).Overlaps(box)).Select(o => Region2.Of(o.Outer))).ToList();
            List<List<P2>> loops; try { loops = Region2.Minus(new[] { Region2.Of(s.Outer) }, minus); } catch (Exception) { loops = new() { s.Outer.ToList() }; }
            var outer = loops.Where(x => Geo.Area(x) > 0).ToList(); var holes = loops.Where(x => Geo.Area(x) < 0).ToList();
            for (int i = 0; i < l.Count; i++)
            {
                var (pn, pa) = l[i]; bool tip = Tip(pn, fl, sup, posts, out bool inner); var def = Loads.DefaultUse(s.Kind, tip, inner); bool ramp = s.Kind == SlabKind.Ramp;
                double g0 = ramp ? r.RampFinish : r.SlabG2, q0 = s.Kind == SlabKind.Other || tip && !ramp && s.Kind != SlabKind.Pool ? Math.Max(r.SlabQ, r.SlabQOther) : s.Kind == SlabKind.Pool ? Rules.PoolDesign.Water(fl.Z, s.Z, r) : def.Of(r);
                var item = Loads.FieldItem(p, lv.Id, pa); var use = item is null ? def : Loads.Use(item.Use); var d = Loads.Of(p, r, lv, pa, g0, q0);
                bool walls = d.Walls > 0 && Loads.On(p, lv.Id).Any(x => x.Kind == LoadKinds.Wall && Loads.Inside(x, pa) > 0.05);
                var o = outer.Where(x => Geo.Inside(x, pn.Pole)).MinBy(x => Geo.Area(x)); var rings = new List<List<P2>>(); if (o is not null) { rings.Add(o); rings.AddRange(holes.Where(h => Geo.Inside(o, h[0]))); }
                double g2 = item?.G ?? (walls ? Math.Max(0, g0 - r.SlabPartition) : g0), q = item is null ? q0 : item.Q ?? use.Of(r);
                res.Fields.Add(new LoadField
                {
                    Slab = s, Area = pa, At = pn.Pole, R = pn.R, Rings = rings, Clear = pa.Cells.Count * pa.G * pa.G / 1e6, Gross = near[i], Where = GridRef.Label(p, pn.Pole).Replace("/", " / "),
                    Tip = tip, Use = use, Item = item, Rib = s.Kind == SlabKind.JoistOne ? PlanSheet.JoistDirs(pn)[0] : default, G1 = Takedown.SlabOwn(s.Kind, s.H > 0 ? s.H : r.DefaultSlab, s.Joist, r), G2 = g2, Q = q, Design = d,
                });
            }
        }
        foreach (var it in Loads.On(p, lv.Id).Where(l => !l.Area)) res.Items.Add(res.Rest(p, fl, lv, it, r));
        res.Sum(p, lv, r, self); res.Check(p, fl, lv, r); return res;
    }

    /// <summary>Sa m² i takojnë çdo fushe: qelizat e soletës nën trarë dhe mure i merr fusha më e afërt.</summary>
    static (double[] M2, int[,] Own) Spread(PlanSheet.SlabEl s, List<PlanSheet.PanelArea> l, PlanSheet.Floor fl)
    {
        var a = l[0]; int nx = a.Mask.GetLength(0), ny = a.Mask.GetLength(1); var cell = new bool[nx, ny]; var bb = Geo.BoundsOf(s.Outer); double area = Math.Abs(Geo.Area(s.Outer));
        Geo.Raster(cell, a.Origin, a.G, s.Outer, true); foreach (var h in s.Holes) Geo.Raster(cell, a.Origin, a.G, h, false);
        foreach (var o in fl.Slabs.Where(o => o != s && Math.Abs(Geo.Area(o.Outer)) < area && Geo.BoundsOf(o.Outer).Overlaps(bb))) Geo.Raster(cell, a.Origin, a.G, o.Outer, false);
        var own = new int[nx, ny]; var q = new Queue<(int I, int J)>(); var n = new double[l.Count];
        for (int k = 0; k < l.Count; k++) foreach (var c in l[k].Cells) { int i = (int)((c.X - a.Origin.X) / a.G), j = (int)((c.Y - a.Origin.Y) / a.G); own[i, j] = k + 1; q.Enqueue((i, j)); n[k]++; }
        while (q.Count > 0)
        {
            var (i, j) = q.Dequeue(); int k = own[i, j];
            foreach (var (x, y) in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) })
                if (x >= 0 && y >= 0 && x < nx && y < ny && cell[x, y] && own[x, y] == 0) { own[x, y] = k; n[k - 1]++; q.Enqueue((x, y)); }
        }
        return (n.Select(x => x * a.G * a.G / 1e6).ToArray(), own);
    }

    /// <summary>Kolonat ku nuk vjen asnjë tra: ato që e mbajnë soletën vetë.</summary>
    static List<P2> Posts(PlanSheet.Floor fl)
    {
        var beams = fl.Beams.Where(b => !b.Free).Select(b => b.Poly).ToList(); return fl.Cuts.Where(c => c.Column && c.Holds && !beams.Any(b => Geo.Inside(b, c.C) || Geo.DistToPoly(b, c.C) < c.Poly.Max(q => (q - c.C).Len) + 60)).Select(c => c.C).ToList();
    }

    /// <summary>Fusha që mbahet vetëm nga një anë (ballkoni): në asnjë drejtim nuk ka mbështetje te të dy skajet.</summary>
    /// <param name="inner">Skaji i lirë është te shkalla ose te një hapje: sheshpushim, jo ballkon.</param>
    /// <param name="posts">Kolonat pa trarë: soleta që ka të tilla rreth e rrotull mbahet prej tyre, edhe kur skajet e saj janë të lira.</param>
    static bool Tip(PlanSheet.Panel pn, PlanSheet.Floor fl, List<IReadOnlyList<P2>> sup, List<P2> posts, out bool inner)
    {
        inner = false; bool gap = false;
        if (fl.Lowest || pn.S.Kind == SlabKind.Raft) return false; var on = posts.Where(q => Geo.Inside(pn.S.Outer, q) || Geo.DistToPoly(pn.S.Outer, q) < 300).ToList(); if (on.Count >= 3 && Rules.Dig.Hull(on) is { Count: >= 3 } ring && Geo.Inside(ring, pn.Pole)) return false;
        bool Held(P2 q, P2 d) { var x = q + d * 60; return sup.Any(o => Geo.Inside(o, x) || Geo.DistToPoly(o, x) < 80) || fl.Slabs.Any(o => o != pn.S && !o.Off && Geo.Inside(o.Outer, x)); }
        bool Gap(P2 q, P2 d) { var x = q + d * 60; return pn.S.Holes.Any(h => Geo.Inside(h, x) || Geo.DistToPoly(h, x) < 80) || fl.Stairs.Any(t => Geo.Inside(t.Poly, x) || Geo.DistToPoly(t.Poly, x) < 80); }
        int two = 0, one = 0;
        foreach (var w in new[] { pn.Dir.Unit, pn.Dir.Unit.Perp })
        {
            if (PlanSheet.ClearAlong(pn.Pole, w, fl, sup) is not { } c) continue; bool a = Held(c.A, w * -1), b = Held(c.B, w); int n = (a ? 1 : 0) + (b ? 1 : 0); gap |= !a && Gap(c.A, w * -1) || !b && Gap(c.B, w);
            if (n == 2) two++; else if (n == 1) one++;
        }
        inner = two == 0 && one > 0 && gap; return two == 0 && one > 0;
    }

    /// <summary>Ku mbështetet ngarkesa: gjatësia mbi trarë, mure, soletë dhe në ajër (pika: 1 aty ku bie).</summary>
    LoadOn Rest(VkProject p, PlanSheet.Floor fl, Level lv, LoadItem l, Urim r)
    {
        double b = 0, w = 0, s = 0, air = 0;
        void At(P2 q, double len)
        {
            if (fl.Cuts.Any(c => c.Holds && Geo.Inside(c.Poly, q))) w += len; else if (fl.Beams.Any(x => !x.Free && Geo.Inside(x.Poly, q))) b += len;
            else if (fl.Slabs.Any(x => Geo.Inside(x.Outer, q) && !x.Holes.Any(h => Geo.Inside(h, q)))) s += len;
            // muri te buza e soletës ose e traut (deri 15 cm jashtë) mbahet prej tyre
            else if (fl.Beams.Any(x => !x.Free && Geo.DistToPoly(x.Poly, q) < 150)) b += len; else if (fl.Slabs.Any(x => Geo.DistToPoly(x.Outer, q) < 150 && !x.Holes.Any(h => Geo.Inside(h, q)))) s += len; else air += len;
        }
        if (l.Kind == LoadKinds.Point) { if (l.Pts.Count > 0) At(l.Pts[0], 1); }
        else for (int i = 1; i < l.Pts.Count; i++) { var v = l.Pts[i] - l.Pts[i - 1]; int k = Math.Max(1, (int)Math.Ceiling(v.Len / 100)); for (int j = 0; j < k; j++) At(l.Pts[i - 1] + v * ((j + 0.5) / k), v.Len / k / 1000); }
        return new LoadOn(l, Loads.G(p, lv, l, r), l.Q ?? 0, b, w, s, air);
    }

    void Sum(VkProject p, Level lv, Urim r, double? self)
    {
        Self = self ?? Fields.Sum(f => f.G1 * f.Gross); Partition = Items.Sum(i => i.Total);
        // zonat brenda fushës: mesatarja e tyre është te Design (pa pjesën e mureve) dhe vlen për dritën; nën trarë mbetet vlera e fushës
        foreach (var f in Fields)
        {
            bool zones = Loads.On(p, lv.Id).Any(l => l.Kind == LoadKinds.Zone); double beam = Math.Max(0, f.Gross - f.Clear), g = zones ? (f.Design.G - f.Design.Walls) * f.Clear + f.G2 * beam : f.G2 * f.Gross, q = zones ? f.Design.Q * f.Clear + f.Q * beam : f.Q * f.Gross;
            Finish += g; Live += q; Seismic += f.Use.Psi2 * q;
        }
        double lines = Items.Sum(i => i.Q * (i.Item.Kind == LoadKinds.Point ? 1 : i.Item.Len / 1000)); Live += lines; Seismic += 0.3 * lines + Self + Finish + Partition;
    }

    void Check(VkProject p, PlanSheet.Floor fl, Level lv, Urim r)
    {
        int n = Fields.Count; Checks.Add(n == 0 ? ("Kati nuk ka soletë: ngarkesat vihen mbi të", false, null) : ($"Asnjë fushë pa ngarkesë: {Fields.Count(f => f.G2 + f.Q > 0)} nga {n}", Fields.All(f => f.G2 + f.Q > 0), Fields.FirstOrDefault(f => f.G2 + f.Q <= 0)?.At));
        var air = Items.Where(i => i.Air > 0.05).ToList(); int lines = Items.Count(i => i.Item.Linear);
        if (air.Count > 0) Checks.Add(($"{(air.Count == 1 ? "Një ngarkesë bie" : $"{air.Count} ngarkesa bien")} jashtë soletës dhe trarëve", false, air[0].Item.Pts[0])); else if (lines > 0) Checks.Add(("Muret dhe vijat bien mbi tra ose soletë", true, null));
        // nëntoka me rampë është zakonisht garazh: rregulli i përgjithshëm e merr si banim, prandaj thuhet
        var low = lv.Elev < -1000 && Fields.Any(f => f.Slab.Kind == SlabKind.Ramp) ? Fields.Where(f => f.Item is null && f.Use.Key == "banim").ToList() : new(); if (low.Count > 0) Checks.Add(($"Nëntokë me rampë: {low.Count} {(low.Count == 1 ? "fushë është" : "fusha janë")} ende \"banim\". Nëse është garazh, zgjidhi dhe vëre garazh", false, low[0].At));
        double bal = Fields.Count(f => f.Tip); if (bal > 0) Checks.Add((r.SlabEdgeG > 0 ? $"Ballkoni ka parapet vetë, {Num.F(r.SlabEdgeG, "0.0")} kN/m" : "Ballkoni pa parapet: vlera te rregullat është 0", r.SlabEdgeG > 0, null));
        if (Items.Where(i => i.Item.Kind == LoadKinds.Wall && i.Item.H > 0 && Loads.WallHeight(p, lv, new LoadItem { Pts = i.Item.Pts }) is var h && i.Item.H > h + 60).ToList() is { Count: > 0 } tall) Checks.Add(($"{(tall.Count == 1 ? "Një mur është" : $"{tall.Count} mure janë")} më i lartë se kati", false, tall[0].Item.Pts[0]));
    }
}
