using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>Një element i prerë nga vija: konturet e betonit në prerje (X = vendi përgjatë vijës, Y = kuota, mm).</summary>
public sealed class CutBody
{
    public required Element E { get; init; }
    public List<List<P2>> Loops { get; } = new();
    public required CutLeg Leg { get; init; }
    public Box Box { get; set; } = Box.Empty;
    /// <summary>Vija e kalon elementin tërthor (trau, muri): duket seksioni i tij; përndryshe duket gjatësia.</summary>
    public bool Across { get; init; }
    /// <summary>Themel: pllaka, themeli i veçuar, shiriti, koka, gropa ose trau i themelit.</summary>
    public bool Found { get; init; }
}

/// <summary>Një kat i prerjes: kuota, emrat (kullat mund ta quajnë ndryshe) dhe çelësat e tij.</summary>
public sealed record CutLevel(double Z, string Name, IReadOnlyList<string> Ids);

/// <summary>
/// Prerja e objektit nga modeli: betoni që pret vija (i bashkuar, pa vija ndarëse), çfarë duket pas saj me vijat e fshehura të hequra,
/// akset, katet dhe toka. Pamja, përmasat dhe hekuri vizatohen nga <see cref="CutView"/>.
/// </summary>
public sealed class CutModel
{
    /// <summary>Rrafshi zhvendoset kaq (mm), që të mos bjerë pikërisht mbi faqen e një elementi.</summary>
    const double Eps = 0.37;
    /// <summary>Dy faqe më afër se kaq janë një faqe: mes tyre nuk ka vijë.</summary>
    const double Flush = 30;

    public required ObjectCut Cut { get; init; }
    public List<CutLeg> Legs { get; private set; } = new();
    public double Length => Legs.Sum(l => l.L);
    public List<CutBody> Pieces { get; } = new();
    /// <summary>Betoni i prerë, i bashkuar: konturet kundër akrepave, vrimat me akrepat.</summary>
    public List<List<P2>> Concrete { get; private set; } = new();
    /// <summary>Vijat që duken pas prerjes.</summary>
    public List<(P2 A, P2 B)> Back { get; private set; } = new();
    /// <summary>Elementet pas vijës dhe kutia e tyre në prerje.</summary>
    public List<(Element E, Box Box, double Dist)> Behind { get; } = new();
    public List<(double S, string Name)> Axes { get; private set; } = new();
    public List<CutLevel> Levels { get; private set; } = new();
    public double Ground { get; private set; }
    /// <summary>Dheu rreth dhe nën objekt; betoni i varfër nën themele.</summary>
    public List<List<P2>> Soil { get; private set; } = new();
    public List<List<P2>> Lean { get; } = new();
    public Box Box { get; private set; } = Box.Empty;

    Region2.Set? _in;
    /// <summary>A bie pika në betonin e prerë.</summary>
    public bool Solid(P2 q) => (_in ??= Region2.Of(Concrete)).Has(q);

    public static CutModel Of(VkProject p, Urim r, ObjectCut cut, List<ElSolid>? solids = null)
    {
        r = r.For(p.Info); var m = new CutModel { Cut = cut, Legs = cut.Legs(), Ground = r.GroundLevel };
        if (cut.Error.Length > 0) { m.Legs.Clear(); return m; }
        solids ??= Solids.Of(p, r); var back = new Hidden();
        double far = cut.Depth > 0 ? cut.Depth : 1e7;
        foreach (var leg in m.Legs)
            foreach (var s in solids)
            {
                var b = Bounds(s, leg); if (b.S1 < leg.S0 || b.S0 > leg.S0 + leg.L || b.D1 < 0 || b.D0 > far) continue;
                CutBody? pc = null;
                if (b.D0 < 0)
                {
                    pc = new CutBody { E = s.E, Leg = leg, Across = IsAcross(s.E, leg), Found = IsFound(s.E) };
                    foreach (var x in s.Solid3D) pc.Loops.AddRange(Slice(x, leg));
                    foreach (var q in pc.Loops.SelectMany(l => l)) { var bx = pc.Box; bx.Add(q); pc.Box = bx; }
                    if (pc.Loops.Count > 0) m.Pieces.Add(pc);
                }
                var bb = Box.Empty; double near = double.MaxValue;
                foreach (var x in s.Solid3D) back.Add(x, leg, Eps, far, ref bb, ref near);
                if (!bb.IsEmpty && (pc is null || pc.Loops.Count == 0)) m.Behind.Add((s.E, bb, near));
            }
        m.Snap();
        m.Concrete = Region2.Union(m.Pieces.Select(x => Region2.Of(x.Loops)));
        foreach (var x in m.Pieces) { var bx = m.Box; bx.Add(x.Box); m.Box = bx; }
        foreach (var x in m.Behind) { var bx = m.Box; bx.Add(x.Box); m.Box = bx; }
        if (m.Box.IsEmpty) return m;
        m.Grids(p); m.Storeys(p, solids); m.Earth(r);
        back.Cover(m.Concrete); back.Cover(m.Soil);
        m.Back = back.Lines();
        return m;
    }

    /// <summary>Copat e Revit-it që takohen me 1–15 mm diferencë marrin të njëjtin vend: betoni monolit nuk ka vijë ndarëse aty.</summary>
    void Snap()
    {
        const double tol = 15; var xs = Pieces.SelectMany(p => p.Loops).SelectMany(l => l).Select(q => q.X).Distinct().OrderBy(x => x).ToList(); if (xs.Count < 2) return;
        var to = new Dictionary<double, double>(); double first = xs[0]; foreach (double x in xs) { if (x - first > tol) first = x; to[x] = first; }
        foreach (var p in Pieces)
        {
            var bx = Box.Empty; foreach (var l in p.Loops) for (int i = 0; i < l.Count; i++) { l[i] = new P2(to[l[i].X], l[i].Y); bx.Add(l[i]); }
            p.Box = bx;
        }
    }

    // ================================================================= gjeometria

    static (double S0, double S1, double D0, double D1) Bounds(ElSolid s, CutLeg leg)
    {
        double s0 = double.MaxValue, s1 = double.MinValue, d0 = double.MaxValue, d1 = double.MinValue;
        foreach (var x in s.Parts)
            foreach (var q in x.Outer)
            {
                var a = x.At(q);
                foreach (var z in new[] { a, a + x.D * x.Depth }) { var l = leg.Local(z.XY); s0 = Math.Min(s0, l.X); s1 = Math.Max(s1, l.X); d0 = Math.Min(d0, l.Y); d1 = Math.Max(d1, l.Y); }
            }
        return (s0, s1, d0, d1);
    }

    static bool IsAcross(Element e, CutLeg leg)
    {
        if (e.Cat is not (Cat.Beam or Cat.Wall)) return false;
        var h = (e.P2 - e.P1).XY; return h.Len < 1 || Math.Abs(h.Unit.Dot(leg.U)) < 0.7;
    }

    static bool Upright(Solid x) => Math.Abs(x.U.Z) < 1e-9 && Math.Abs(x.V.Z) < 1e-9 && Math.Abs(x.D.X) < 1e-9 && Math.Abs(x.D.Y) < 1e-9;

    /// <summary>Trupi si prizëm vertikal: konturet në plan dhe kuotat; edhe trau horizontal me seksion drejtkëndësh. Null = formë tjetër.</summary>
    static (List<List<P2>> Rings, double Z0, double Z1)? Prism(Solid x)
    {
        if (Upright(x))
        {
            var (z0, z1) = x.ZRange; return (x.Holes.Prepend(x.Outer).Select(l => l.Select(q => x.At(q).XY).ToList()).ToList(), z0, z1);
        }
        if (Math.Abs(x.D.Z) > 1e-9 || Math.Abs(x.U.Z) > 1e-9 || Math.Abs(x.V.X) > 1e-9 || Math.Abs(x.V.Y) > 1e-9 || x.Outer.Count != 4 || x.Holes.Count > 0) return null;
        var b = Geo.BoundsOf(x.Outer); if (Math.Abs(Math.Abs(Geo.Area(x.Outer)) - b.W * b.H) > 1) return null;
        var a0 = x.At(new P2(b.MinX, b.MinY)); var a1 = x.At(new P2(b.MaxX, b.MaxY)); var t = (x.D * x.Depth).XY;
        return (new() { new() { a0.XY, a1.XY, a1.XY + t, a0.XY + t } }, Math.Min(a0.Z, a1.Z), Math.Max(a0.Z, a1.Z));
    }

    /// <summary>Prerja e një trupi me rrafshin vertikal të pjesës, brenda gjatësisë së saj.</summary>
    static List<List<P2>> Slice(Solid x, CutLeg leg)
    {
        var res = new List<List<P2>>(); double a = leg.S0, b = leg.S0 + leg.L;
        if (Prism(x) is { } pr)
        {
            var at = new List<double>();
            foreach (var ring in pr.Rings)
                for (int i = 0; i < ring.Count; i++)
                {
                    var p = leg.Local(ring[i]); var q = leg.Local(ring[(i + 1) % ring.Count]);
                    if (p.Y > Eps != q.Y > Eps) at.Add(p.X + (q.X - p.X) * (Eps - p.Y) / (q.Y - p.Y));
                }
            at.Sort();
            for (int i = 0; i + 1 < at.Count; i += 2)
            {
                double s0 = Math.Max(a, at[i]), s1 = Math.Min(b, at[i + 1]);
                if (s1 - s0 > 1) res.Add(new() { new(s0, pr.Z0), new(s1, pr.Z0), new(s1, pr.Z1), new(s0, pr.Z1) });
            }
            return res;
        }
        var seg = new List<(P2, P2)>();
        foreach (var t in x.Mesh().Tris)
        {
            var v = new[] { t.A, t.B, t.C }.Select(q => (L: leg.Local(q.XY), q.Z)).ToArray(); var hit = new List<P2>(2);
            for (int i = 0; i < 3; i++)
            {
                var p = v[i]; var q = v[(i + 1) % 3]; if (p.L.Y > Eps == q.L.Y > Eps) continue;
                double k = (Eps - p.L.Y) / (q.L.Y - p.L.Y); hit.Add(new P2(p.L.X + (q.L.X - p.L.X) * k, p.Z + (q.Z - p.Z) * k));
            }
            if (hit.Count == 2) seg.Add((hit[0], hit[1]));
        }
        if (seg.Count < 3) return res;
        var set = new Region2.Set(seg); var bx = set.Box;
        if (bx.MinX > b || bx.MaxX < a) return res;
        return bx.MinX >= a - 0.1 && bx.MaxX <= b + 0.1 ? Region2.Union(new[] { set })
             : Region2.And(new[] { set }, new[] { Region2.Of(new List<P2> { new(a, bx.MinY - 10), new(b, bx.MinY - 10), new(b, bx.MaxY + 10), new(a, bx.MaxY + 10) }) });
    }

    // ================================================================= akset, katet, toka

    void Grids(VkProject p)
    {
        var res = new List<(double S, string Name)>();
        foreach (var leg in Legs)
            foreach (var g in p.Grids.Where(g => g.Name.Length > 0 && g.C is null && (g.B - g.A).Len > 100))
            {
                var a = leg.Local(g.A); var b = leg.Local(g.B); var d = b - a; if (Math.Abs(d.Y) < 0.5 * d.Len) continue;
                double t = -a.Y / d.Y, s = a.X + d.X * t, over = 5000 / d.Len; if (t < -over || t > 1 + over || s < leg.S0 - 1 || s > leg.S0 + leg.L + 1) continue;
                if (s < Box.MinX - 3000 || s > Box.MaxX + 3000 || res.Any(x => x.Name == g.Name || Math.Abs(x.S - s) < 1)) continue;
                res.Add((s, g.Name));
            }
        Axes = res.OrderBy(x => x.S).ToList();
    }

    void Storeys(VkProject p, List<ElSolid> solids)
    {
        var book = new LevelBook(p); var hit = Pieces.Select(x => x.E).Concat(Behind.Select(x => x.E)).ToHashSet(); var lv = new List<Level>();
        foreach (var tower in p.Towers is { Count: > 0 } ? hit.Select(e => p.TowerOf(e)?.Name ?? "").Distinct() : new[] { "" }) lv.AddRange(book.Of(tower));
        Levels = lv.Distinct().OrderBy(l => l.Elev).GroupBy(l => Math.Round(l.Elev / 10)).Select(g => new CutLevel(g.First().Elev, string.Join(" / ", g.Select(l => l.Name).Distinct()), g.Select(l => l.Id).Distinct().ToList()))
                   .Where(l => l.Z > Box.MinY - 200 && l.Z < Box.MaxY + 200).ToList();
    }

    static bool IsFound(Element e) => e.Cat == Cat.Foundation || IsBase(e) || e.Cat == Cat.Slab && PlanSheet.KindOf(e) is SlabKind.Raft or SlabKind.Footing or SlabKind.Cap or SlabKind.Pit;
    static bool IsBase(Element e) => Footings.IsTie(e) || Footings.IsRib(e) || Footings.IsPad(e) || Footings.IsStrip(e) || PileDesign.IsCap(e);

    /// <summary>
    /// Dheu: me nëntokë, jashtë mureve deri te toka natyrale; pa nëntokë, nën soletën e përdheses rreth themeleve. Nën çdo themel betoni i
    /// varfër 10 cm.
    /// </summary>
    void Earth(Urim r)
    {
        var low = Pieces.Where(x => x.Found && !PileDesign.IsPile(x.E)).ToList(); if (low.Count == 0) return;
        const double out0 = 1500, lean = 100; double zb = low.Min(x => x.Box.MinY) - lean - 250, g = Ground; if (g < low.Max(x => x.Box.MinY) + 100) return;
        foreach (var x in low)
            foreach (var l in x.Loops)
            {
                var b = Geo.BoundsOf(l); var q = new List<P2> { new(b.MinX - lean, b.MinY - lean), new(b.MaxX + lean, b.MinY - lean), new(b.MaxX + lean, b.MinY), new(b.MinX - lean, b.MinY) };
                if (Math.Abs(Geo.Area(l)) > 0.98 * b.W * b.H) Lean.Add(q);
            }
        if (Lean.Count > 0) { var all = Region2.Minus(Lean.Select(l => Region2.Of(l)), new[] { Region2.Of(Concrete) }).Where(l => Geo.Area(l) > 0 && Geo.BoundsOf(l).W > 300).ToList(); Lean.Clear(); Lean.AddRange(all); }
        var under = Concrete.Where(l => Geo.Area(l) > 0).Select(Geo.BoundsOf).Where(b => b.MinY < g - 200).ToList(); if (under.Count == 0) return;
        double s0 = under.Min(b => b.MinX), s1 = under.Max(b => b.MaxX);
        // nëntoka: një pllakë ose soletë poshtë tokës me hapësirë mbi të
        var floor = Pieces.Where(x => x.E.Cat == Cat.Wall && x.Box.MinY < g - 1500).ToList(); bool cellar = floor.Count > 0 && Pieces.Concat(low).Any(x => x.E.Cat is Cat.Slab or Cat.Foundation && x.Box.MaxY < g - 1500 && x.Box.W > 1500);
        var body = new List<Region2.Set>(); void Rect(double a, double b, double z0, double z1) { if (b - a > 5 && z1 - z0 > 5) body.Add(Region2.Of(new List<P2> { new(a, z0), new(b, z0), new(b, z1), new(a, z1) })); }
        if (!cellar)
        {
            // toka mbush gjithçka nën soletën e përdheses
            var slabs = Pieces.Where(x => x.E.Cat == Cat.Slab && !IsFound(x.E) && x.Box.MinY < g + 600 && x.Box.MaxY > g - 600 && !RampDesign.IsRamp(x.E)).ToList();
            var holes = new List<(double A, double B)>(); var iv = slabs.OrderBy(x => x.Box.MinX).ToList(); double end = iv.Count > 0 ? iv[0].Box.MaxX : 0;
            // pusi i ashensorit: mes dy mureve që zbresin nën tokë, pa soletë sipër
            var walls = Pieces.Where(x => x.E.Cat == Cat.Wall && x.Box.MinY < g - 300 && x.Box.MaxY > g).ToList();
            foreach (var x in iv.Skip(1))
            {
                if (x.Box.MinX > end + 300 && walls.Any(w => w.Box.MinX < end + 400 && w.Box.MaxX > end - 400) && walls.Any(w => w.Box.MinX < x.Box.MinX + 400 && w.Box.MaxX > x.Box.MinX - 400)) holes.Add((end - 1, x.Box.MinX + 1));
                end = Math.Max(end, x.Box.MaxX);
            }
            double at = s0 - out0; foreach (var (a, b) in holes) { Rect(at, a, zb, g); Rect(a, b, zb, low.Where(x => x.Box.MinX < b && x.Box.MaxX > a).Select(x => x.Box.MinY).DefaultIfEmpty(zb).Max()); at = b; }
            Rect(at, s1 + out0, zb, g); foreach (var x in slabs) Rect(x.Box.MinX, x.Box.MaxX, Math.Min(g, x.Box.MinY) - 1, x.Box.MinY);
        }
        else
        {
            var zs = Concrete.SelectMany(l => l).Select(q => q.Y).Where(z => z > zb && z < g).Append(zb).Append(g).Select(z => Math.Round(z, 1)).Distinct().OrderBy(z => z).ToList();
            var set = Region2.Of(Concrete); double top = low.Max(x => x.Box.MaxY) + 1;
            for (int i = 1; i < zs.Count; i++)
            {
                double z = (zs[i - 1] + zs[i]) / 2; var hit = new List<double>(); foreach (var (a, b) in set.Segs) if (a.Y > z != b.Y > z) hit.Add(a.X + (b.X - a.X) * (z - a.Y) / (b.Y - a.Y));
                if (hit.Count < 2) { if (zs[i] <= low.Min(x => x.Box.MinY) + 1) Rect(s0 - out0, s1 + out0, zs[i - 1], zs[i]); continue; }
                Rect(s0 - out0, hit.Min(), zs[i - 1], zs[i]); Rect(hit.Max(), s1 + out0, zs[i - 1], zs[i]);
                // ndërmjet dy gropave (ose dy themeleve të lidhur me pllakë): toka ngjitet deri te fundi i pllakës – aty ku poshtë
                // nuk ka beton (brenda gropës ka) dhe sipër është themeli
                hit.Sort();
                for (int j = 1; j + 1 < hit.Count; j += 2)
                {
                    double xm = (hit[j] + hit[j + 1]) / 2; var ys = set.Segs.Where(q => q.A.X > xm != q.B.X > xm).Select(q => q.A.Y + (q.B.Y - q.A.Y) * (xm - q.A.X) / (q.B.X - q.A.X)).ToList();
                    if (!ys.Any(y => y < z) && ys.Any(y => y > z && y <= top)) Rect(hit[j], hit[j + 1], zs[i - 1], zs[i]);
                }
            }
        }
        if (body.Count == 0) return;
        var no = new List<Region2.Set> { Region2.Of(Concrete) }; if (Lean.Count > 0) no.Add(Region2.Of(Lean));
        Soil = Region2.Minus(body, no);
    }

    // ================================================================= vijat pas prerjes

    /// <summary>
    /// Pamja pas rrafshit pa vijat e fshehura: një vijë mbetet vetëm kur asgjë nuk është para saj dhe kur dy anët e saj janë në largësi të
    /// ndryshme (faqet e njëjta të betonit monolit nuk ndahen).
    /// </summary>
    sealed class Hidden
    {
        sealed class Body
        {
            public Box B; public List<(P2 A, P2 B)>? Ring; public double Z0, Z1; public List<(P2 A, P2 B, P2 C, double Da, double Db, double Dc)>? Tris;
            /// <summary>Largësia e faqes së parë te kjo pikë; +∞ jashtë trupit.</summary>
            public double At(P2 q)
            {
                if (q.X < B.MinX || q.X > B.MaxX || q.Y < B.MinY || q.Y > B.MaxY) return double.PositiveInfinity;
                double best = double.PositiveInfinity;
                if (Ring is not null) { foreach (var (a, b) in Ring) if (a.X > q.X != b.X > q.X) best = Math.Min(best, a.Y + (b.Y - a.Y) * (q.X - a.X) / (b.X - a.X)); return best; }
                foreach (var t in Tris!)
                {
                    double den = (t.B - t.A).Cross(t.C - t.A); if (Math.Abs(den) < 1e-6) continue;
                    double v = (q - t.A).Cross(t.C - t.A) / den, w = (t.B - t.A).Cross(q - t.A) / den; if (v < -1e-9 || w < -1e-9 || v + w > 1 + 1e-9) continue;
                    best = Math.Min(best, t.Da + (t.Db - t.Da) * v + (t.Dc - t.Da) * w);
                }
                return best;
            }
        }
        readonly List<Body> _b = new(); readonly List<(P2 A, P2 B, double Da, double Db, bool Crease)> _l = new(); readonly List<Region2.Set> _front = new();

        public void Cover(List<List<P2>> loops) { if (loops.Count > 0) _front.Add(Region2.Of(loops)); }

        public void Add(Solid x, CutLeg leg, double d0, double d1, ref Box box, ref double near)
        {
            double a = leg.S0, b = leg.S0 + leg.L;
            if (Prism(x) is { } pr)
            {
                var rings = pr.Rings.Select(l => l.Select(leg.Local).ToList()).ToList(); var all = Geo.BoundsOf(rings[0]); if (all.MinX > b || all.MaxX < a || all.MaxY < d0 || all.MinY > d1) return;
                if (all.MinX < a || all.MaxX > b || all.MinY < d0 || all.MaxY > d1)
                    rings = Region2.And(new[] { Region2.Of(rings) }, new[] { Region2.Of(new List<P2> { new(a, d0), new(b, d0), new(b, d1), new(a, d1) }) });
                if (rings.Count == 0) return;
                var bd = Geo.BoundsOf(rings.SelectMany(q => q)); if (bd.W < 1) return;
                var body = new Body { Ring = rings.SelectMany(l => l.Select((q, i) => (q, l[(i + 1) % l.Count]))).ToList(), Z0 = pr.Z0, Z1 = pr.Z1, B = new Box(bd.MinX, pr.Z0, bd.MaxX, pr.Z1) };
                _b.Add(body); near = Math.Min(near, bd.MinY); box.Add(body.B.Min); box.Add(body.B.Max);
                double zm = (pr.Z0 + pr.Z1) / 2;
                foreach (var l in rings)
                    for (int i = 0; i < l.Count; i++)
                    {
                        P2 q0 = l[(i + l.Count - 1) % l.Count], q = l[i], q1 = l[(i + 1) % l.Count];
                        // skaji i prerë nga fundi i thellësisë nuk është faqe
                        if (!(q.Y > d1 - 1 && q1.Y > d1 - 1)) foreach (double z in new[] { pr.Z0, pr.Z1 }) _l.Add((new P2(q.X, z), new P2(q1.X, z), q.Y, q1.Y, false));
                        double own = Math.Min(body.At(new P2(q.X - 1, zm)), body.At(new P2(q.X + 1, zm))); if (own < q.Y - Flush) continue;
                        bool crease = double.IsFinite(body.At(new P2(q.X - 1, zm))) && double.IsFinite(body.At(new P2(q.X + 1, zm))) && Math.Abs((q - q0).Unit.Cross((q1 - q).Unit)) > 0.35;
                        _l.Add((new P2(q.X, pr.Z0), new P2(q.X, pr.Z1), q.Y, q.Y, crease));
                    }
                return;
            }
            var (tris, edges) = x.Mesh(); var tb = new Body { Tris = new() }; var bx = Box.Empty;
            foreach (var t in tris)
            {
                var poly = new List<(double S, double D, double Z)> { V(t.A), V(t.B), V(t.C) };
                poly = Clip(Clip(Clip(Clip(poly, q => q.D - d0), q => d1 - q.D), q => q.S - a), q => b - q.S); if (poly.Count < 3) continue;
                for (int i = 1; i + 1 < poly.Count; i++) { var (p, q, w) = (poly[0], poly[i], poly[i + 1]); tb.Tris!.Add((new P2(p.S, p.Z), new P2(q.S, q.Z), new P2(w.S, w.Z), p.D, q.D, w.D)); }
                foreach (var q in poly) { bx.Add(new P2(q.S, q.Z)); near = Math.Min(near, q.D); }
            }
            if (bx.IsEmpty || bx.W < 1) return;
            tb.B = bx; _b.Add(tb); box.Add(bx.Min); box.Add(bx.Max);
            foreach (var (e0, e1) in edges)
            {
                var p = V(e0); var q = V(e1); double t0 = 0, t1 = 1; bool ok = true;
                foreach (var (fa, fb) in new[] { (p.D - d0, q.D - d0), (d1 - p.D, d1 - q.D), (p.S - a, q.S - a), (b - p.S, b - q.S) })
                { if (fa < 0 && fb < 0) { ok = false; break; } if (fa < 0) t0 = Math.Max(t0, fa / (fa - fb)); else if (fb < 0) t1 = Math.Min(t1, fa / (fa - fb)); }
                if (!ok || t1 - t0 < 1e-6) continue;
                (double S, double D, double Z) M(double t) => (p.S + (q.S - p.S) * t, p.D + (q.D - p.D) * t, p.Z + (q.Z - p.Z) * t); var (g, h) = (M(t0), M(t1));
                _l.Add((new P2(g.S, g.Z), new P2(h.S, h.Z), g.D, h.D, true));
            }
            (double S, double D, double Z) V(P3 q) { var l = leg.Local(q.XY); return (l.X, l.Y, q.Z); }
            static List<(double S, double D, double Z)> Clip(List<(double S, double D, double Z)> l, Func<(double S, double D, double Z), double> f)
            {
                var r = new List<(double S, double D, double Z)>();
                for (int i = 0; i < l.Count; i++)
                {
                    var p = l[i]; var q = l[(i + 1) % l.Count]; double fp = f(p), fq = f(q); if (fp >= 0) r.Add(p);
                    if (fp >= 0 != fq >= 0) { double t = fp / (fp - fq); r.Add((p.S + (q.S - p.S) * t, p.D + (q.D - p.D) * t, p.Z + (q.Z - p.Z) * t)); }
                }
                return r;
            }
        }

        public List<(P2 A, P2 B)> Lines()
        {
            // trupat sipas shiritave 1 m në X, që çdo pikë të krahasohet vetëm me ata pranë saj
            const double cell = 1000; var bins = new Dictionary<int, List<Body>>();
            foreach (var b in _b) for (int i = (int)Math.Floor((b.B.MinX - 2) / cell); i <= (int)Math.Floor((b.B.MaxX + 2) / cell); i++) { if (!bins.TryGetValue(i, out var l)) bins[i] = l = new(); l.Add(b); }
            double D(P2 q)
            {
                foreach (var f in _front) if (f.Has(q)) return -1e7;
                double best = double.PositiveInfinity; if (bins.TryGetValue((int)Math.Floor(q.X / cell), out var l)) foreach (var b in l) best = Math.Min(best, b.At(q));
                return best;
            }
            var res = new List<(P2 A, P2 B)>(); var fseg = _front.SelectMany(f => f.Segs).ToList();
            foreach (var (a, b, da, db, crease) in _l)
            {
                double len = (b - a).Len; if (len < 2) continue; var u = (b - a) / len; var n = u.Perp; var ts = new List<double> { 0, 1 }; var bx = Geo.BoundsOf(new[] { a, b }).Inflate(2);
                void Cross(P2 p, P2 q)
                {
                    double den = u.Cross(q - p); if (Math.Abs(den) < 1e-9 * (q - p).Len) return; double t = (p - a).Cross(q - p) / den, w = (p - a).Cross(u) / den;
                    if (t > 1 && t < len - 1 && w > -1e-6 && w < 1 + 1e-6) ts.Add(t / len);
                }
                foreach (var (p, q) in fseg) if (Math.Min(p.X, q.X) <= bx.MaxX && Math.Max(p.X, q.X) >= bx.MinX && Math.Min(p.Y, q.Y) <= bx.MaxY && Math.Max(p.Y, q.Y) >= bx.MinY) Cross(p, q);
                foreach (var o in Near(bx))
                {
                    if (!o.B.Overlaps(bx, 0)) continue;
                    if (o.Ring is not null)
                    {
                        foreach (double z in new[] { o.Z0, o.Z1 }) Cross(new P2(o.B.MinX, z), new P2(o.B.MaxX, z));
                        foreach (var (p, _) in o.Ring) Cross(new P2(p.X, o.Z0), new P2(p.X, o.Z1));
                    }
                    else foreach (var t in o.Tris!) { Cross(t.A, t.B); Cross(t.B, t.C); Cross(t.C, t.A); }
                }
                ts.Sort(); double from = -1, to = -1;
                for (int i = 1; i < ts.Count; i++)
                {
                    if ((ts[i] - ts[i - 1]) * len < 1) continue; double t = (ts[i] + ts[i - 1]) / 2, own = da + (db - da) * t; var m = a + (b - a) * t;
                    double x = D(m + n * 1.5), y = D(m - n * 1.5); bool see = Math.Min(x, y) > own - Flush && (crease || (double.IsInfinity(x) != double.IsInfinity(y)) || Math.Abs(x - y) > Flush);
                    if (see) { if (from < 0) from = ts[i - 1]; to = ts[i]; }
                    else if (from >= 0) { res.Add((a + (b - a) * from, a + (b - a) * to)); from = -1; }
                }
                if (from >= 0) res.Add((a + (b - a) * from, a + (b - a) * to));
            }
            return Merge(res);

            IEnumerable<Body> Near(Box b)
            {
                int i0 = (int)Math.Floor(b.MinX / cell), i1 = (int)Math.Floor(b.MaxX / cell); if (i0 == i1) return bins.GetValueOrDefault(i0) ?? new();
                return Enumerable.Range(i0, i1 - i0 + 1).SelectMany(i => bins.GetValueOrDefault(i) ?? new()).Distinct();
            }
        }

        /// <summary>Vijat që bien njëra mbi tjetrën ose vazhdojnë njëra-tjetrën bëhen një.</summary>
        internal static List<(P2 A, P2 B)> Merge(List<(P2 A, P2 B)> l)
        {
            var res = new List<(P2 A, P2 B)>();
            foreach (var g in l.Select(s => { var u = (s.B - s.A).Unit; if (u.X < -1e-6 || Math.Abs(u.X) <= 1e-6 && u.Y < 0) u = u * -1; return (s, u, K: (Math.Round(u.X, 3), Math.Round(u.Y, 3), Math.Round(u.Cross(s.A) / 2))); }).GroupBy(x => x.K))
            {
                var u = g.First().u; double off = g.First().u.Cross(g.First().s.A); var at = u.Perp * off;
                var iv = g.Select(x => (A: Math.Min(x.s.A.Dot(u), x.s.B.Dot(u)), B: Math.Max(x.s.A.Dot(u), x.s.B.Dot(u)))).OrderBy(x => x.A).ToList(); var cur = iv[0];
                foreach (var x in iv.Skip(1)) if (x.A <= cur.B + 1.5) cur.B = Math.Max(cur.B, x.B); else { res.Add((at + u * cur.A, at + u * cur.B)); cur = x; }
                res.Add((at + u * cur.A, at + u * cur.B));
            }
            return res.Where(x => (x.B - x.A).Len > 5).ToList();
        }
    }
}
