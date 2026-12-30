using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>
/// Ngarkesat vertikale kat për kat (vlerësim nga sipërfaqja e ndikimit), kur nga MIDAS nuk ka N: G + ψ2·Q e situatës sizmike
/// (EN 1990 6.4.3.4, ψ2 = 0.3 për banim/zyra), në këmbën e çdo kolone dhe muri. Çdo pikë e soletës dhe e traut i shkon mbështetjes
/// vertikale më të afërt poshtë saj; elementi që mbillet mbi soletë ose tra ia jep ngarkesën po asaj. Pa N nga përmbysja sizmike.
/// </summary>
public static class Takedown
{
    /// <summary>ψ2 për banim dhe zyra (EN 1990 tab. A1.1, kategoritë A dhe B).</summary>
    public const double Psi2 = 0.3;
    const double Grid = 400;
    /// <summary>Më larg se kaq asnjë mbështetje nuk e merr ngarkesën (mm).</summary>
    const double Reach = 12000;

    sealed class Post
    {
        public Element E = null!;
        public double Z0, Z1, N;
        public P2 A, B;
        public CurveAxis? Axis;
        public double Len => Axis?.Len ?? (B - A).Len;
        /// <summary>Largësia në plan nga faqja (afërsisht) e elementit.</summary>
        public double Dist(P2 q) => E.Cat == Cat.Wall
            ? (Axis is null ? Columns.DistToSeg(q, A, B) : (Axis.At(Math.Clamp(Axis.Local(q).X, 0, Axis.Len)) - q).Len) - E.B / 2 : (q - A).Len - Math.Min(E.B, E.H > 0 ? E.H : E.B) / 2;
    }

    /// <summary>
    /// N (kN, shtypja pozitive) në këmbën e çdo kolone dhe muri, sipas id-së së elementit. <paramref name="live"/>: pjesa e ngarkesës së
    /// përkohshme; null = ψ2 e përdorimit (situata sizmike), 1 = e plotë (G + Q, për përmasimin e themeleve).
    /// </summary>
    public static Dictionary<string, double> Of(VkProject p, Urim r, double? live = null)
    {
        double psi = live ?? Psi2;
        // një pjesë e ndërtesës (prova e seksioneve) nuk i ka të gjitha soletat: forca vjen nga ndërtesa e tërë
        if (p.Building is { } all) return (p.BuildingLoads ?? new()).GetOrAdd(psi, x => Of(all, r, x));
        r = r.For(p.Info);
        var posts = new List<Post>();
        foreach (var e in p.Elements)
        {
            if (e.Cat == Cat.Column && !PileDesign.IsPile(e))
                posts.Add(new Post { E = e, Z0 = Math.Min(e.P1.Z, e.P2.Z), Z1 = Math.Max(e.P1.Z, e.P2.Z), A = e.P1.XY, B = e.P1.XY });
            else if (e.Cat == Cat.Wall)
            {
                double z = Math.Min(e.P1.Z, e.P2.Z);
                posts.Add(new Post { E = e, Z0 = z, Z1 = z + e.H, A = e.P1.XY, B = e.P2.XY, Axis = CurveAxis.Of(e) });
            }
        }
        var res = new Dictionary<string, double>();
        if (posts.Count == 0) return res;

        // ngarkesat sipas kuotës: (kuota, pika, kN)
        var loads = new List<(double Z, P2 At, double N)>();
        var slabs = p.Of(Cat.Slab).Where(e => e.Outline.Count >= 3 && PlanSheet.KindOf(e) is not SlabKind.Pit).ToList();
        var drawn = p.Loads is null ? null : new Drawn(p, r, live);
        LevelBook? book = null; foreach (var e in slabs.Where(e => !Rules.PoolDesign.IsPoolSlab(e) || !Rules.PoolDesign.OnSoil(p, e))) Area(e.Outline, e.Holes, SlabLoad(e, r, psi, PlanSheet.KindOf(e) == SlabKind.Pool ? PlanSheet.Owner(e, book ??= new LevelBook(p))?.Elev : null), drawn?.On(e));
        if (drawn is not null) loads.AddRange(drawn.Lines());
        foreach (var e in p.Of(Cat.Stair).Where(e => e.Outline.Count >= 3))
            // pllaka e pjerrët me shkallaret: ≈ 25·(h/cosθ + ngjitja/2)
            Area(e.Outline, e.Holes, 25 * ((e.B > 0 ? e.B : 180) * (e.Steps > 0 ? 1.18 : 1) + (e.Steps > 0 ? 85 : 0)) / 1000 + r.StairFinish + psi * r.StairLive);
        foreach (var b in p.Of(Cat.Beam))
        {
            double L = (b.P2 - b.P1).Len; if (L < 100 || b.B <= 0) continue;
            double z = Math.Max(b.P1.Z, b.P2.Z);
            // vetëm pjesa nën soletë (soleta është numëruar)
            var under = slabs.Where(s => Math.Abs(s.Outline[0].Z - z) < 400).Select(s => s.B).DefaultIfEmpty(0).Min();
            int n = Math.Max(1, (int)Math.Ceiling(L / Grid));
            double w = 25 * b.B / 1000 * Math.Max(0, b.H - under) / 1000 * L / 1000 / n;
            for (int i = 0; i < n; i++) loads.Add((z, (b.P1 + (b.P2 - b.P1) * ((i + 0.5) / n)).XY, w));
        }

        void Area(List<P3> outline, List<List<P3>> holes, double q, Func<P2, double>? extra = null)
        {
            var poly = outline.Select(x => x.XY).ToList(); var hs = holes.Where(h => h.Count >= 3).Select(h => h.Select(x => x.XY).ToList()).ToList();
            var bb = Geo.BoundsOf(poly); double z = outline.Max(x => x.Z);
            int nx = Math.Max(1, (int)Math.Ceiling(bb.W / Grid)), ny = Math.Max(1, (int)Math.Ceiling(bb.H / Grid));
            double dx = bb.W / nx, dy = bb.H / ny, net = Math.Abs(Geo.Area(poly)) - hs.Sum(h => Math.Abs(Geo.Area(h)));
            var pts = new List<P2>();
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    var c = new P2(bb.MinX + (i + 0.5) * dx, bb.MinY + (j + 0.5) * dy);
                    if (Geo.Inside(poly, c) && !hs.Any(h => Geo.Inside(h, c))) pts.Add(c);
                }
            if (net <= 0) return;
            if (pts.Count == 0) pts.Add(Geo.Centroid(poly));
            foreach (var c in pts) loads.Add((z, c, (q + (extra?.Invoke(c) ?? 0)) * net / 1e6 / pts.Count));   // sipërfaqja e saktë, e ndarë te pikat
        }

        // nga lart poshtë: çdo ngarkesë i shkon mbështetjes më të afërt që kalon ose mbaron te ajo kuotë
        var at0 = new Dictionary<double, List<Post>>();
        // disa mbështetje në të njëjtën largësi e ndajnë ngarkesën barabar
        List<Post> Under(double z, P2 at, Post? not)
        {
            var best = new List<Post>(); double bd = Reach;
            if (!at0.TryGetValue(z, out var near)) at0[z] = near = posts.Where(x => x.Z1 >= z - 900 && x.Z0 <= z - 1000).ToList();
            foreach (var x in near)
            {
                if (x == not) continue;
                double d = x.Dist(at);
                if (d < bd - 1) { bd = d; best.Clear(); best.Add(x); } else if (d < bd + 1 && best.Count > 0) best.Add(x);
            }
            return best;
        }
        void Give(List<Post> to, double n) { foreach (var u in to) u.N += n / to.Count; }
        foreach (var (z, at, n) in loads) Give(Under(z, at, null), n);
        foreach (var x in posts.OrderByDescending(x => x.Z0).ThenByDescending(x => x.Z1))
        {
            double own = x.E.Cat == Cat.Wall
                ? 25 * x.E.B / 1000 * Math.Max(0, x.Len * x.E.H - x.E.Openings.Sum(o => o.Width * Math.Max(0, o.Head - o.Sill))) / 1e6
                : 25 * Section.Of(x.E).Area / 1e6 * (x.Z1 - x.Z0) / 1000;
            x.N += own; res[x.E.Id] = x.N;
            // këmba: në pikat përgjatë murit, që muri i gjatë t'i ndajë te mbështetjet poshtë
            double len = x.Len; int k = Math.Max(1, (int)Math.Round(len / Grid));
            for (int i = 0; i < k; i++)
            {
                var q = x.Axis?.At(len * (i + 0.5) / k) ?? x.A + (x.B - x.A) * ((i + 0.5) / k);
                // mbi një kolonë ose mur; përndryshe mbi tra ose soletë (jo mbi themel): te mbështetja më e afërt
                var u = Under(x.Z0, q, x);
                if (u.Count > 0 && (u[0].Dist(q) < 300 || !Rests(q, x.Z0) && Carried(q, x.Z0))) Give(u, x.N / k);
            }
        }
        bool Rests(P2 q, double z) => p.Of(Cat.Foundation).Any(f => f.Outline.Count >= 3 && Math.Abs(f.Outline.Max(o => o.Z) - z) < 1100 && Geo.Inside(f.Outline.Select(o => o.XY).ToList(), q));
        bool Carried(P2 q, double z) => slabs.Any(s => Math.Abs(s.Outline.Max(o => o.Z) - z) < 700 && Geo.Inside(s.Outline.Select(o => o.XY).ToList(), q))
            || p.Of(Cat.Beam).Any(b => Math.Abs(Math.Max(b.P1.Z, b.P2.Z) - z) < 700 && Columns.DistToSeg(q, b.P1.XY, b.P2.XY) < b.B / 2 + 200);
        return res;
    }

    /// <summary>Ngarkesat e vizatuara te plani: sa ndryshon G + ψ2·Q e çdo pike nga ajo e rregullave, dhe vijat e pikat më vete.</summary>
    sealed class Drawn
    {
        readonly VkProject _p; readonly Urim _r; readonly Dictionary<string, Func<P2, double>> _on = new(); readonly List<(double, P2, double)> _l = new();
        public Drawn(VkProject p, Urim r, double? share)
        {
            _p = p; _r = r; double psi = share ?? Psi2;
            foreach (var fl in PlanSheet.Floors(p, r)) foreach (var lv in fl.Levels.Where(l => Loads.On(p, l.Id).Any()))
            {
                var plan = LoadPlan.Of(p, fl, lv, r);
                foreach (var g in plan.Fields.GroupBy(f => f.Slab.Id))
                {
                    var l = g.ToList(); var id = lv == fl.Levels[0] ? g.Key : p.Of(Cat.Slab).FirstOrDefault(s => s.Id == g.Key) is { } e ? Edit.PlanLevel.Twin(p, e, fl.Levels[0], lv)?.Id : null; if (id is null) continue;
                    var zones = Loads.On(p, lv.Id).Where(x => x.Kind == LoadKinds.Zone && x.Pts.Count >= 3).ToList();
                    _on[id] = q =>
                    {
                        var f = plan.FieldAt(q) is { } own && l.Contains(own) ? own : l.MinBy(x => (x.At - q).Len - x.R)!; double g2 = f.G2, live = f.Item is null ? psi * r.SlabQ : f.Q * (share ?? f.Use.Psi2);
                        if (zones.LastOrDefault(z => Geo.Inside(z.Pts, q)) is { } zn) { var u = Loads.Use(zn.Use); g2 = zn.G ?? g2; live = (zn.Q ?? u.Of(r)) * (share ?? u.Psi2); }
                        return g2 + live - r.SlabG2 - psi * r.SlabQ;
                    };
                }
                foreach (var i in plan.Items)
                {
                    var it = i.Item; double n = i.G + psi * i.Q; if (it.Kind == LoadKinds.Point) { _l.Add((lv.Elev, it.Pts[0], n)); continue; }
                    for (int k = 1; k < it.Pts.Count; k++) { var v = it.Pts[k] - it.Pts[k - 1]; int m = Math.Max(1, (int)Math.Ceiling(v.Len / Grid)); for (int j = 0; j < m; j++) _l.Add((lv.Elev, it.Pts[k - 1] + v * ((j + 0.5) / m), n * v.Len / 1000 / m)); }
                }
            }
        }
        public Func<P2, double>? On(Element e) => PlanSheet.KindOf(e) is SlabKind.Pool or SlabKind.Ramp ? null : _on.GetValueOrDefault(e.Id);
        public IEnumerable<(double, P2, double)> Lines() => _l;
    }

    /// <summary>G + ψ·Q e soletës (kN/m²).</summary>
    static double SlabLoad(Element e, Urim r, double psi, double? floor)
    {
        double h = e.B > 0 ? e.B : r.DefaultSlab; var k = PlanSheet.KindOf(e);
        switch (k)
        {
            case SlabKind.Pool: double z = e.Outline.Max(q => q.Z); return 25 * h / 1000 + Rules.PoolDesign.Water(floor ?? z, z, r);      // uji është i përhershëm në situatën sizmike
            case SlabKind.Ramp: return 25 * h / 1000 + r.RampFinish + psi * r.RampLive;
            default: return SlabOwn(k, h, e.Joist, r) + r.SlabG2 + psi * r.SlabQ;
        }
    }

    /// <summary>Pesha vetjake e soletës (kN/m²): e plotë 25·h; me traveta betoni i brinjëve dhe i pllakës sipër, dhe tulla e blloqeve kur mbushja është tullë (RV-06).</summary>
    public static double SlabOwn(SlabKind k, double h, JoistSpec? joist, Urim r)
    {
        if (k is not (SlabKind.JoistCross or SlabKind.JoistOne)) return 25 * h / 1000;
        var j = r.WithJoist(joist); double i = j.JoistRib + j.JoistBlock, a = j.JoistRib / i, hb = Math.Max(0, h - j.JoistTopping), rib = k == SlabKind.JoistCross ? 2 * a - a * a : a;
        return (25 * (j.JoistTopping + hb * rib) + (j.JoistBrick ? j.JoistBrickG * hb * (1 - rib) : 0)) / 1000;
    }
}
