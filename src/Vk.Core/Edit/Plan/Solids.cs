using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// Një trup betoni: profili (me vrima) në rrafshin O, U, V dhe shtytja D × Depth (mund të jetë e pjerrët ndaj rrafshit, si te rampa).
/// E njëjta trajtë përdoret te pamja 3D dhe te IFC4 (IfcExtrudedAreaSolid), prandaj të dyja janë gjithmonë të njëjta.
/// </summary>
public sealed class Solid
{
    public P3 O { get; init; }
    public P3 U { get; init; } = new(1, 0, 0);
    public P3 V { get; init; } = new(0, 1, 0);
    public List<P2> Outer { get; init; } = new();
    public List<List<P2>> Holes { get; init; } = new();
    public P3 D { get; init; } = new(0, 0, 1);
    public double Depth { get; init; }
    /// <summary>Profili rrethor (qendra, rrezja): Outer është poligoni i tij për 3D, IFC-ja shkruan rrethin e vërtetë.</summary>
    public (P2 C, double R)? Round { get; init; }

    public P3 At(P2 q) => O + U * q.X + V * q.Y;
    public P3 N => Cross(U, V);
    public double Volume => (Math.Abs(Geo.Area(Outer)) - Holes.Sum(h => Math.Abs(Geo.Area(h)))) * Depth * Math.Abs(Dot(N, D));
    public (double Z0, double Z1) ZRange
    {
        get { var z = Outer.Select(q => At(q).Z).ToList(); double e = D.Z * Depth; return (Math.Min(z.Min(), z.Min() + e), Math.Max(z.Max(), z.Max() + e)); }
    }

    public static P3 Cross(P3 a, P3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    public static double Dot(P3 a, P3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    /// <summary>Trup vertikal nga kontura në plan, ndërmjet dy kuotave.</summary>
    public static Solid Up(IEnumerable<P2> poly, double z0, double z1, IEnumerable<IReadOnlyList<P2>>? holes = null) => new()
    { O = new P3(0, 0, z0), Outer = poly.ToList(), Holes = holes?.Select(h => h.ToList()).ToList() ?? new(), Depth = z1 - z0 };

    /// <summary>Trekëndëshat e trupit (me vrimat), me drejtimin e jashtëm, dhe brinjët e dukshme.</summary>
    public (List<(P3 A, P3 B, P3 C)> Tris, List<(P3 A, P3 B)> Edges) Mesh()
    {
        var tris = new List<(P3, P3, P3)>(); var edges = new List<(P3, P3)>();
        var o = Geo.Area(Outer) < 0 ? Enumerable.Reverse(Outer).ToList() : Outer;
        var hs = Holes.Select(h => Geo.Area(h) > 0 ? Enumerable.Reverse(h).ToList() : h).ToList();
        var e = D * Depth;
        bool flip = Dot(N, D) < 0;   // baza sheh kundër shtytjes
        void T(P3 a, P3 b, P3 c, bool rev) { if (rev) tris.Add((a, c, b)); else tris.Add((a, b, c)); }
        foreach (var (a, b, c) in Triangulate(o, hs))
        {
            P3 pa = At(a), pb = At(b), pc = At(c);
            T(pa, pb, pc, !flip); T(pa + e, pb + e, pc + e, flip);
        }
        foreach (var ring in hs.Prepend(o))
            for (int i = 0; i < ring.Count; i++)
            {
                P2 q0 = ring[(i + ring.Count - 1) % ring.Count], q1 = ring[i], q2 = ring[(i + 1) % ring.Count];
                P3 a = At(q1), b = At(q2);
                T(a, b, b + e, flip); T(a, b + e, a + e, flip);
                edges.Add((a, b)); edges.Add((a + e, b + e));
                // brinja vertikale vetëm në qoshe të vërteta (jo te rrethi)
                if (Math.Abs((q1 - q0).Unit.Cross((q2 - q1).Unit)) > 0.35) edges.Add((a, a + e));
            }
        return (tris, edges);
    }

    /// <summary>Ndarja në trekëndësha e një poligoni CCW me vrima CW (prerja e veshëve; vrimat lidhen me urë te kulmi i dukshëm).</summary>
    public static List<(P2 A, P2 B, P2 C)> Triangulate(IReadOnlyList<P2> outer, IReadOnlyList<List<P2>> holes)
    {
        var poly = Dedup(outer);
        var left = holes.Where(h => h.Count >= 3).Select(h => Dedup(h)).Where(h => h.Count >= 3).OrderByDescending(h => h.Max(q => q.X)).ToList();
        while (left.Count > 0)
        {
            var h = left[0]; left.RemoveAt(0);
            int hi = 0; for (int i = 1; i < h.Count; i++) if (h[i].X > h[hi].X) hi = i;
            var m = h[hi];
            // ura: kulmi i konturit më afër që shihet nga vrima
            int best = -1; double bd = double.MaxValue;
            for (int i = 0; i < poly.Count; i++)
            {
                double dd = (poly[i] - m).Len;
                // kulmi që përsëritet nga një urë e mëparshme: vlen vetëm ai që e ka vrimën brenda këndit të tij
                if (dd >= bd || !InCone(poly[(i + poly.Count - 1) % poly.Count], poly[i], poly[(i + 1) % poly.Count], m)) continue;
                if (!Visible(m, poly[i], poly) || !Visible(m, poly[i], h) || left.Any(o => !Visible(m, poly[i], o))) continue;
                best = i; bd = dd;
            }
            if (best < 0) continue;
            var ins = new List<P2>();
            for (int i = 0; i <= h.Count; i++) ins.Add(h[(hi + i) % h.Count]);
            ins.Add(poly[best]);
            poly.InsertRange(best + 1, ins);
        }
        var res = new List<(P2, P2, P2)>();
        var ix = Enumerable.Range(0, poly.Count).ToList();
        // vetëm kulmet e futura (konkave) mund të bien brenda një veshi
        bool Reflex(int k) => (poly[ix[k]] - poly[ix[(k + ix.Count - 1) % ix.Count]]).Cross(poly[ix[(k + 1) % ix.Count]] - poly[ix[k]]) <= 1e-9;
        var reflex = Enumerable.Range(0, ix.Count).Where(Reflex).Select(k => ix[k]).ToHashSet();
        void Drop(int k)
        {
            reflex.Remove(ix[k]); ix.RemoveAt(k);
            foreach (int j in new[] { (k + ix.Count - 1) % ix.Count, k % ix.Count }) if (Reflex(j)) reflex.Add(ix[j]); else reflex.Remove(ix[j]);
        }
        int guard = poly.Count * poly.Count + 10, from = 0;
        while (ix.Count > 3 && guard-- > 0)
        {
            bool cut = false;
            for (int s = 0; s < ix.Count; s++)
            {
                int k = (from + s) % ix.Count;
                P2 a = poly[ix[(k + ix.Count - 1) % ix.Count]], b = poly[ix[k]], c = poly[ix[(k + 1) % ix.Count]];
                double cr = (b - a).Cross(c - b);
                if (cr <= 1e-9)
                {
                    if (Math.Abs(cr) <= 1e-6 * Math.Max(1, (b - a).Len * (c - b).Len) && (b - a).Dot(c - b) >= 0) { Drop(k); from = k; cut = true; break; }   // pikë në vijë
                    continue;
                }
                bool clear = true;
                foreach (var j in reflex)
                {
                    var q = poly[j];
                    if ((q - a).Len < 1e-6 || (q - b).Len < 1e-6 || (q - c).Len < 1e-6) continue;
                    if ((b - a).Cross(q - a) >= -1e-9 && (c - b).Cross(q - b) >= -1e-9 && (a - c).Cross(q - c) >= -1e-9) { clear = false; break; }
                }
                if (!clear) continue;
                res.Add((a, b, c)); Drop(k); from = k; cut = true; break;
            }
            if (!cut) break;
        }
        if (ix.Count == 3) res.Add((poly[ix[0]], poly[ix[1]], poly[ix[2]]));
        return res;
    }

    /// <summary>A shihet q nga kulmi b (ndërmjet a dhe c, poligon CCW) nga brenda poligonit.</summary>
    static bool InCone(P2 a, P2 b, P2 c, P2 q)
    {
        bool l1 = (b - a).Cross(q - b) > 0, l2 = (c - b).Cross(q - b) > 0;
        return (b - a).Cross(c - b) > 0 ? l1 && l2 : l1 || l2;
    }

    static List<P2> Dedup(IReadOnlyList<P2> p)
    {
        var r = new List<P2>();
        foreach (var q in p) if (r.Count == 0 || (r[^1] - q).Len > 0.01) r.Add(q);
        while (r.Count > 1 && (r[0] - r[^1]).Len <= 0.01) r.RemoveAt(r.Count - 1);
        return r;
    }

    static bool Visible(P2 a, P2 b, List<P2> ring)
    {
        for (int i = 0; i < ring.Count; i++)
        {
            P2 c = ring[i], d = ring[(i + 1) % ring.Count];
            if ((c - a).Len < 1e-6 || (d - a).Len < 1e-6 || (c - b).Len < 1e-6 || (d - b).Len < 1e-6) continue;
            double d1 = (b - a).Cross(c - a), d2 = (b - a).Cross(d - a), d3 = (d - c).Cross(a - c), d4 = (d - c).Cross(b - c);
            if (d1 * d2 <= 0 && d3 * d4 <= 0) return false;
        }
        return true;
    }
}

/// <summary>Trupi i një elementi: betoni (një ose disa pjesë) dhe hapjet e murit më vete (IFC i mban si hapje).</summary>
public sealed class ElSolid
{
    public Element E { get; init; } = new();
    public List<Solid> Parts { get; } = new();
    public List<(Solid S, Opening O)> Voids { get; } = new();
    /// <summary>Pjesët pa hapjet (3D): muri i ndarë rreth dyerve dhe dritareve.</summary>
    public List<Solid> Solid3D { get; set; } = new();
    /// <summary>Kati ku i takon: niveli më i lartë në ose nën fundin e elementit (soletat, trarët: niveli i tyre).</summary>
    public Level? Level { get; set; }
    public double Volume => Parts.Sum(s => s.Volume) - Voids.Sum(v => v.S.Volume);
}

/// <summary>Trupat e të gjithë godinës (të gjitha planet e strukturave së bashku).</summary>
public static class Solids
{
    public static List<ElSolid> Of(VkProject p, Urim r, List<PlanSheet.Floor>? floors = null)
    {
        r = r.For(p.Info);
        PileDesign.Normalize(p);
        var book = new LevelBook(p);
        var res = new List<ElSolid>();
        var plates = p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count >= 3).ToList();
        var ramps = plates.Any(RampDesign.IsRamp) ? RampDesign.Shapes(p, r) : new List<RampCase>();
        var flights = p.Elements.Any(e => e.Cat == Cat.Stair && e.Outline.Count >= 3) ? StairDesign.Flights(p, r).GroupBy(f => f.Id).ToDictionary(g => g.Key, g => g.First()) : new();
        var corners = WallCorners.Of(p.Elements);
        foreach (var e in p.Elements)
        {
            var s = new ElSolid { E = e };
            switch (e.Cat)
            {
                case Cat.Column: Column(s, e); break;
                case Cat.Beam: Beam(s, e, Analysis.Concrete.Past(p, e)); break;
                case Cat.Wall: Wall(s, e, corners); break;
                case Cat.Stair: if (e.Outline.Count >= 3) Stair(s, e, flights.GetValueOrDefault(e.Id)); break;
                case Cat.Slab or Cat.Foundation:
                    if (PileDesign.IsPile(e)) s.Parts.Add(new Solid
                    { O = new P3(e.P1.X, e.P1.Y, Math.Min(e.P1.Z, e.P2.Z)), Outer = Geo.CirclePts(new P2(0, 0), e.B / 2, 24), Round = (new P2(0, 0), e.B / 2), Depth = Math.Abs(e.P2.Z - e.P1.Z) });
                    else if (e.Outline.Count >= 3) Plate(s, e, r, plates, ramps);
                    break;
            }
            if (s.Parts.Count == 0) continue;
            if (s.Solid3D.Count == 0) s.Solid3D = s.Parts;
            double z = e.Cat is Cat.Slab or Cat.Foundation ? e.Outline.Count > 0 ? e.Outline.Max(q => q.Z) : e.P2.Z : e.Cat == Cat.Beam ? Math.Max(e.P1.Z, e.P2.Z) : s.Parts.Min(x => x.ZRange.Z0);
            var levels = book.For(e); s.Level = levels.LastOrDefault(l => l.Elev <= z + 300) ?? levels.FirstOrDefault();
            res.Add(s);
        }
        Ribs(p, r, res, floors);
        return res;
    }

    static void Column(ElSolid s, Element e)
    {
        if (e.P2.Z - e.P1.Z < 1) return;
        var sec = Section.Of(e);
        var loc = sec.Kind == ShapeKind.Circle ? Geo.CirclePts(sec.Center, sec.D / 2, 40) : sec.Outline.ToList();
        var u = new P3(Math.Cos(e.Angle), Math.Sin(e.Angle), 0);
        var axis = e.P2 - e.P1; double L = axis.Len;
        s.Parts.Add(new Solid
        {
            O = e.P1, U = u, V = new P3(-u.Y, u.X, 0), Outer = Ccw(loc), D = axis * (1 / L), Depth = L,   // kolona e pjerrët: prerja mbetet horizontale
            Round = sec.Kind == ShapeKind.Circle ? (sec.Center, sec.D / 2) : null,
            Holes = e.Profile?.Holes.Where(h => h.Count >= 3).Select(h => h.ToList()).ToList() ?? new(),
        });
        // kapiteli dhe pllaka e trashësimit, nën kuotën e majës (nën soletë)
        if (e.Capital is not { } cap) return;
        var o = e.P2.XY; double top = e.P2.Z;
        List<P2> Rect(double b, double h) => new[] { new P2(-b / 2, -h / 2), new P2(b / 2, -h / 2), new P2(b / 2, h / 2), new P2(-b / 2, h / 2) }.Select(q => o + q.Rot(e.Angle)).ToList();
        double z = top;
        if (cap.HasDrop) { s.Parts.Add(Solid.Up(Rect(cap.DropB, cap.DropH > 0 ? cap.DropH : cap.DropB), z - cap.DropT, z)); z -= cap.DropT; }
        if (cap.HasHead)
        {
            // trungu i piramidës me shkallë 5 cm (forma e pjerrët në 3D dhe IFC pa trup të veçantë)
            int n = Math.Max(3, (int)Math.Round(cap.Depth / 50)); double cb = sec.B, ch = sec.H, kb = cap.B, kh = cap.H > 0 ? cap.H : cap.B, dz = cap.Depth / n;
            for (int i = 0; i < n; i++)
            {
                double t = (i + 0.5) / n, b = kb + (cb - kb) * t, h = kh + (ch - kh) * t;
                s.Parts.Add(Solid.Up(cap.Round ? Geo.CirclePts(o, b / 2, 36) : Rect(b, h), z - (i + 1) * dz, z - i * dz));
            }
        }
    }

    static void Beam(ElSolid s, Element e, (double T1, double T2) past)
    {
        var a = e.P1; var b = e.P2; if ((past.T1 > 0 || past.T2 > 0) && Math.Abs(b.Z - a.Z) < 1) { var w = (b - a).XY.Unit; a -= new P3(w.X, w.Y, 0) * past.T1; b += new P3(w.X, w.Y, 0) * past.T2; }
        var h = (b - a).XY; double L = h.Len, B = e.B > 0 ? e.B : 300, H = e.H > 0 ? e.H : 500;
        if (L < 1) return;
        var u = h / L; var n = u.Perp;
        double dz = b.Z - a.Z;
        if (Math.Abs(dz) < 1)
        {
            // trau horizontal: seksioni b × h i shtyrë përgjatë aksit
            s.Parts.Add(new Solid { O = new P3(a.X, a.Y, a.Z - H / 2), U = new P3(n.X, n.Y, 0), V = new P3(0, 0, 1), Outer = new() { new(-B / 2, -H / 2), new(B / 2, -H / 2), new(B / 2, H / 2), new(-B / 2, H / 2) },
                                    D = new P3(u.X, u.Y, 0), Depth = L });
            return;
        }
        // trau i pjerrët: paralelogrami në rrafshin vertikal përgjatë aksit, i shtyrë sipas gjerësisë (skajet mbeten vertikale)
        s.Parts.Add(new Solid
        {
            O = new P3(a.X - n.X * B / 2, a.Y - n.Y * B / 2, a.Z), U = new P3(u.X, u.Y, 0), V = new P3(0, 0, 1),
            Outer = new() { new(0, -H), new(L, dz - H), new(L, dz), new(0, 0) }, D = new P3(n.X, n.Y, 0), Depth = B,
        });
    }

    static void Wall(ElSolid s, Element e, Dictionary<(string Id, int End), (P2 Left, P2 Right)> corners)
    {
        var ax = Analysis.CurveAxis.Of(e);
        var h = (e.P2 - e.P1).XY; double L = ax?.Len ?? h.Len, T = e.B > 0 ? e.B : 250, z0 = e.P1.Z, H = e.H > 0 ? e.H : 3000;
        if (L < 1) return;
        var u = h / h.Len; var n = u.Perp;
        Solid Part(double x0, double x1, double a, double b, double extra = 0) => ax is not null ? Solid.Up(ax.Band(x0, x1, -T / 2 - extra, T / 2 + extra), z0 + a, z0 + b) : new()
        {
            O = new P3(e.P1.X + u.X * x0 - n.X * (T / 2 + extra), e.P1.Y + u.Y * x0 - n.Y * (T / 2 + extra), z0 + a), U = new P3(u.X, u.Y, 0), V = new P3(n.X, n.Y, 0),
            Outer = new() { new(0, 0), new(x1 - x0, 0), new(x1 - x0, T + 2 * extra), new(0, T + 2 * extra) }, Depth = b - a,
        };
        // qoshet me murin tjetër: skaji i prerë sipas faqeve të tij (te këndi i ngushtë me majë)
        Solid Full(Solid part, bool first, bool last)
        {
            if (ax is not null) return part;
            P2 Loc(P2 q) => new((q - new P2(part.O.X, part.O.Y)).Dot(u), (q - new P2(part.O.X, part.O.Y)).Dot(n));
            var o = part.Outer;
            if (first && corners.TryGetValue((e.Id, 0), out var c0) && Loc(c0.Left).X < o[2].X && Loc(c0.Right).X < o[1].X) { o[3] = Loc(c0.Left); o[0] = Loc(c0.Right); }
            if (last && corners.TryGetValue((e.Id, 1), out var c1) && Loc(c1.Left).X > o[3].X && Loc(c1.Right).X > o[0].X) { o[2] = Loc(c1.Left); o[1] = Loc(c1.Right); }
            return part;
        }
        s.Parts.Add(Full(Part(0, L, 0, H), true, true));
        var ops = e.Openings.Select(o => (O: o, X0: Math.Max(0, o.Offset), X1: Math.Min(L, o.Offset + o.Width), Z0: Math.Max(0, o.Sill), Z1: Math.Min(H, o.Head)))
                            .Where(o => o.X1 - o.X0 > 50 && o.Z1 - o.Z0 > 50).OrderBy(o => o.X0).ToList();
        if (ops.Count == 0) return;
        foreach (var o in ops) s.Voids.Add((Part(o.X0, o.X1, o.Z0, o.Z1), o.O));
        // 3D: shirita sipas x; në çdo shirit pjesët e plota ndërmjet hapjeve
        var xs = ops.SelectMany(o => new[] { o.X0, o.X1 }).Append(0).Append(L).Distinct().OrderBy(x => x).ToList();
        for (int i = 1; i < xs.Count; i++)
        {
            double x0 = xs[i - 1], x1 = xs[i], m = (x0 + x1) / 2; if (x1 - x0 < 1) continue;
            double z = 0;
            foreach (var o in ops.Where(o => o.X0 < m && o.X1 > m).OrderBy(o => o.Z0))
            {
                if (o.Z0 > z + 1) s.Solid3D.Add(Full(Part(x0, x1, z, o.Z0), i == 1, i == xs.Count - 1));
                z = Math.Max(z, o.Z1);
            }
            if (H > z + 1) s.Solid3D.Add(Full(Part(x0, x1, z, H), i == 1, i == xs.Count - 1));
        }
    }

    static void Plate(ElSolid s, Element e, Urim r, List<Element> plates, List<RampCase> ramps)
    {
        var kind = PlanSheet.KindOf(e);
        double t = e.B > 0 ? e.B : kind is SlabKind.Raft or SlabKind.Footing ? r.DefaultFoundation : PlanSheet.IsJoist(kind) ? r.JoistDepth : r.DefaultSlab;
        var o = Ccw(e.Outline.Select(q => q.XY).ToList());
        var holes = e.Holes.Where(h => h.Count >= 3).Select(h => h.Select(q => q.XY).ToList()).ToList();
        double zs = e.Outline.Max(q => q.Z), zl = e.Outline.Min(q => q.Z);
        if (ramps.FirstOrDefault(c => c.Ids[0] == e.Id && c.Prof.HasTransitions && !c.Prof.FromModel) is { } rc && holes.Count == 0)
        {
            // rampa me kalime: një pllakë e pjerrët për çdo pjesë të profilit (si fleta K-RA)
            if (rc.Arc is { } arc)
            {
                foreach (var f in arc.With(rc.Prof.Top.Select(q => (q.X / rc.Lh, rc.ZBot + q.Y))).Facets(o)) if (Plane(f) is { } fp) Inclined(f, fp, new());
                return;
            }
            for (int k = 0; k < rc.Prof.Count; k++)
            {
                double a = rc.Prof.Top[k].X, b = rc.Prof.Top[k + 1].X;
                var cut = Strip(o, rc.Base, rc.Up, a, b);
                if (cut.Count < 3) continue;
                Inclined(cut.Select(q => new P3(q.X, q.Y, rc.ZBot + rc.Prof.Z((q - rc.Base).Dot(rc.Up)))).ToList(), new P3(-rc.Up.X * rc.Prof.Slope(k), -rc.Up.Y * rc.Prof.Slope(k), 1), new());
            }
            return;
        }
        if (zs - zl > 20 && Plane(e.Outline) is { } pl) { Inclined(e.Outline, pl, holes); return; }
        if (zs - zl > 20 && holes.Count == 0)
        {
            // pllaka e përthyer në model: harku sipas këndit, rampa e drejtë sipas pjerrësive të saj, çdo formë tjetër me trekëndësha
            var faces = RampArc.Of(e.Outline)?.Facets(o) ?? Folds(e.Outline, o)
                        ?? Solid.Triangulate(o, Array.Empty<List<P2>>()).Select(x => new List<P3> { At3(x.A), At3(x.B), At3(x.C) }).ToList();
            foreach (var f in faces) if (Plane(f) is { } fp) Inclined(f, fp, new());
            if (s.Parts.Count > 0) return;
            P3 At3(P2 q) => e.Outline.MinBy(x => (x.XY - q).Len);
        }
        void Inclined(List<P3> outline, P3 n, List<List<P2>> holes)
        {
            // rampa / soleta e pjerrët: profili në rrafshin e saj, shtytja vertikale poshtë
            double ln = n.Len; n = n * (1 / ln);
            var u = new P3(1, 0, -n.X / n.Z); double lu = u.Len; u = u * (1 / lu);
            var v = Solid.Cross(n, u); var p0 = outline[0];
            P2 Loc(P3 q) { var d = q - p0; return new P2(Solid.Dot(d, u), Solid.Dot(d, v)); }
            double Zat(P2 q) => p0.Z - (n.X * (q.X - p0.X) + n.Y * (q.Y - p0.Y)) / n.Z;
            s.Parts.Add(new Solid
            {
                O = p0, U = u, V = v, Outer = Ccw(outline.Select(Loc).ToList()), D = new P3(0, 0, -1), Depth = t,
                Holes = holes.Select(h => h.Select(q => Loc(new P3(q.X, q.Y, Zat(q)))).ToList()).ToList(),
            });
        }
        if (kind == SlabKind.Pit)
        {
            // gropa: fundi nën gropë dhe muret deri te fundi i radierit
            double w = e.H > 0 ? e.H : r.PitWall > 0 ? r.PitWall : t; var outer = Geo.Offset(o, -w);
            s.Parts.Add(Solid.Up(outer, zs - t, zs));
            var c = Geo.Centroid(o);
            var raft = plates.Where(x => x != e && PlanSheet.KindOf(x) == SlabKind.Raft && Geo.Inside(x.Outline.Select(q => q.XY).ToList(), c)).FirstOrDefault();
            double zt = raft is null ? zs + 1200 : raft.Outline.Max(q => q.Z) - (raft.B > 0 ? raft.B : r.DefaultFoundation);
            if (zt > zs + 1) s.Parts.Add(Solid.Up(outer, zs, zt, new[] { (IReadOnlyList<P2>)o }));
            return;
        }
        // radieri mbi gropë pa hapje të modeluar: hapja e gropës
        if (kind == SlabKind.Raft)
            foreach (var g in plates.Where(x => PlanSheet.KindOf(x) == SlabKind.Pit))
            {
                var gp = g.Outline.Select(q => q.XY).ToList(); var c = Geo.Centroid(gp);
                if (Geo.Inside(o, c) && !holes.Any(h => Geo.Inside(h, c) || Geo.Inside(gp, Geo.Centroid(h)))) holes.Add(gp);
            }
        s.Parts.Add(Solid.Up(o, zs - t, zs, holes));
    }

    /// <summary>Pjesa e konturit ndërmjet s = a dhe s = b gjatë drejtimit <paramref name="u"/> nga pika <paramref name="o"/>.</summary>
    static List<P2> Strip(List<P2> poly, P2 o, P2 u, double a, double b)
    {
        foreach (var (lim, sign) in new[] { (a, 1.0), (b, -1.0) })
        {
            var res = new List<P2>(); double S(P2 q) => ((q - o).Dot(u) - lim) * sign;
            for (int i = 0; i < poly.Count; i++)
            {
                var p = poly[i]; var q = poly[(i + 1) % poly.Count]; double sp = S(p), sq = S(q);
                if (sp >= 0) res.Add(p);
                if (sp > 0 != sq > 0 && Math.Abs(sp - sq) > 1e-9) res.Add(p + (q - p) * (sp / (sp - sq)));
            }
            poly = res;
            if (poly.Count == 0) break;
        }
        return Geo.Clean(poly, 1);
    }

    /// <summary>
    /// Rampa e drejtë me disa pjerrësi në një kontur: copat e rrafshëta ndërmjet thyerjeve; null kur kuotat nuk varen vetëm nga
    /// vendi gjatë një drejtimi.
    /// </summary>
    static List<List<P3>>? Folds(List<P3> q, List<P2> poly)
    {
        P3 lo = q.MinBy(x => x.Z), hi = q.MaxBy(x => x.Z);
        // drejtimi: pingul me brinjët e rrafshëta të konturit (fillimi, fundi)
        foreach (var u in Enumerable.Range(0, q.Count).Select(i => (A: q[i], B: q[(i + 1) % q.Count])).Where(x => Math.Abs(x.A.Z - x.B.Z) < 5 && (x.A.XY - x.B.XY).Len > 500)
                     .OrderByDescending(x => (x.A.XY - x.B.XY).Len).Select(x => (x.B.XY - x.A.XY).Unit.Perp))
        {
            var pr = q.Select(x => (S: (x.XY - lo.XY).Dot(u), x.Z)).OrderBy(x => x.S).ToList();
            var st = new List<(double S, double Z)>(); bool ok = true;
            foreach (var x in pr)
                if (st.Count > 0 && x.S - st[^1].S < 20) ok &= Math.Abs(x.Z - st[^1].Z) < 30; else st.Add(x);
            if (!ok || st.Count < 2) continue;
            var res = new List<List<P3>>();
            for (int i = 1; i < st.Count; i++)
            {
                var (a, b) = (st[i - 1], st[i]); var cut = Strip(poly, lo.XY, u, a.S, b.S);
                if (cut.Count >= 3) res.Add(cut.Select(x => new P3(x.X, x.Y, a.Z + (b.Z - a.Z) * ((x - lo.XY).Dot(u) - a.S) / (b.S - a.S))).ToList());
            }
            return res;
        }
        return null;
    }

    /// <summary>Normalja e rrafshit të konturit (e drejtuar lart); null kur pikat nuk janë në një rrafsh (±2 cm).</summary>
    static P3? Plane(List<P3> q)
    {
        double nx = 0, ny = 0, nz = 0;
        for (int i = 0; i < q.Count; i++) { var a = q[i]; var b = q[(i + 1) % q.Count]; nx += (a.Y - b.Y) * (a.Z + b.Z); ny += (a.Z - b.Z) * (a.X + b.X); nz += (a.X - b.X) * (a.Y + b.Y); }
        double l = Math.Sqrt(nx * nx + ny * ny + nz * nz); if (l < 1 || Math.Abs(nz) < 1e-6) return null;
        var n = new P3(nx / l, ny / l, nz / l); if (n.Z < 0) n = n * -1;
        return q.All(x => Math.Abs(Solid.Dot(x - q[0], n)) < 20) ? n : null;
    }

    /// <summary>
    /// Shkalla: n ngritës dhe n − 1 shkelës – shkelësi i fundit është pllaka ku arrin krahu. Profili është ai i prerjeve K-SH:
    /// faqja poshtë me t pingul me pjerrësinë, e prerë te fundi i pllakës së poshtme dhe me pykën nën pllakën e sipërme.
    /// </summary>
    static void Stair(ElSolid s, Element e, StairFlight? f)
    {
        double t = e.B > 0 ? e.B : 180;
        var a = e.P1.Z <= e.P2.Z ? e.P1 : e.P2; var b = e.P1.Z <= e.P2.Z ? e.P2 : e.P1;
        var o = Ccw(e.Outline.Select(q => q.XY).ToList());
        if (!StairForms.IsFlight(e)) { double z = Math.Max(a.Z, b.Z); s.Parts.Add(Solid.Up(o, z - t, z)); return; }
        if (StairForms.Curved(e))
        {
            // krahu i lakuar: çdo shkelje një copë, nga skaji i brendshëm te i jashtmi
            double rise = b.Z - a.Z; int n = Math.Max(2, e.Steps > 1 ? e.Steps : (int)Math.Round(rise / 175)), m = n - 1; double hr = rise / n;
            var path = e.Path!.ToList(); if (path[0].Z > path[^1].Z) path.Reverse();
            double l = Math.Max(1, PathLen(path)), w = Geo.Area(o) / l, tv = t * Math.Sqrt(1 + Math.Pow(hr * m / l, 2));
            P2 Pt(double q) { double x = Math.Clamp(q, 0, 1) * (path.Count - 1); int i = Math.Min(path.Count - 2, (int)x); return path[i].XY + (path[i + 1].XY - path[i].XY) * (x - i); }
            for (int i = 0; i < m; i++)
            {
                double q0 = (double)i / m, q1 = (double)(i + 1) / m; var c0 = Pt(q0); var c1 = Pt(q1);
                var t0 = (Pt(q0 + 0.5 / m) - Pt(q0 - 0.5 / m)).Unit.Perp * (w / 2); var t1 = (Pt(q1 + 0.5 / m) - Pt(q1 - 0.5 / m)).Unit.Perp * (w / 2);
                s.Parts.Add(Solid.Up(Ccw(new() { c0 - t0, c1 - t1, c1 + t1, c0 + t0 }), a.Z + Math.Max((i + 0.5) * hr - tv, -t), a.Z + (i + 1) * hr));
            }
            return;
        }
        if (StairForms.WinderWalk(e) is { } walk)
        {
            // shkelësit e kthyer: çdo shkelës rreth qoshes, deri te kontura; vija e drejtë e Revit-it do t'i vinte njëri mbi tjetrin
            double rise = b.Z - a.Z; int n = e.Steps, m = n - 1; double hr = rise / n, l = WinderPath.Length(walk), g = l / m, tv = t * Math.Sqrt(1 + hr / g * (hr / g));
            for (int i = 0; i < m; i++) { var foot = WinderPath.Foot(o, walk, i * g, (i + 1) * g); if (foot.Count >= 3) s.Parts.Add(Solid.Up(Ccw(foot), a.Z + Math.Max((i + 0.5) * hr - tv, -t), a.Z + (i + 1) * hr)); }
            return;
        }
        if (f is null || f.N < 2 || f.G < 1 || f.W1 - f.W0 < 1) return;
        var nn = f.Dir.Perp; var or = f.From + nn * f.W0;
        foreach (var pts in Profiles(f))
            s.Parts.Add(new Solid { O = new P3(or.X, or.Y, f.Z0), U = new P3(f.Dir.X, f.Dir.Y, 0), V = new P3(0, 0, 1), Outer = Ccw(Geo.Clean(pts)), D = new P3(nn.X, nn.Y, 0), Depth = f.W1 - f.W0 });
    }

    /// <summary>Profilet e krahut të drejtë në prerjen gjatësore: s nga ngritja e parë, z nga nisja (si te K-SH).</summary>
    static IEnumerable<List<P2>> Profiles(StairFlight f)
    {
        int n = f.N; double g = f.G, hr = f.R, t = f.T, lh = f.Lh, zu = f.Z1 - f.Z0, sl = f.Slope, tv = f.Tv, zl = zu - f.Upper.T;
        if (f.Form == StairForm.Konsol)
        {
            for (int i = 0; i < n - 1; i++) { double z = (i + 1) * hr; yield return new() { new(i * g, z - t), new((i + 1) * g, z - t), new((i + 1) * g, z), new(i * g, z) }; }
            yield break;
        }
        var top = new List<P2> { new(0, 0) };
        for (int i = 0; i < n - 1; i++) { top.Add(new P2(i * g, (i + 1) * hr)); top.Add(new P2((i + 1) * g, (i + 1) * hr)); }
        if (f.Form == StairForm.Sharre && t < g - 20)
        {
            // pllaka e palosur: faqja poshtë = profili i shkallëve i zhvendosur (+t, −t)
            top.Add(new P2(lh, zl)); top.Add(new P2(lh + t, zl)); top.Add(new P2(lh + t, (n - 1) * hr - t));
            for (int i = n - 2; i >= 0; i--) { top.Add(new P2(i * g + t, (i + 1) * hr - t)); top.Add(new P2(i * g + t, i * hr - t)); }
            top.Add(new P2(0, -t));
            yield return top; yield break;
        }
        double s1 = (zl + tv) / sl;
        if (s1 > lh + 1) { top.Add(new P2(lh, zl)); top.Add(new P2(s1, zl)); } else top.Add(new P2(lh, sl * lh - tv));
        double z0 = !f.Lower.Landing && (f.Lower.Ground || f.Lower.T > 1.5 * t) ? 0 : -f.Lower.T, s0 = (tv + z0) / sl;
        if (s0 > 1) { top.Add(new P2(s0, z0)); top.Add(new P2(0, z0)); } else top.Add(new P2(0, -tv));
        yield return top;
    }

    /// <summary>Soletat me traveta: pllaka e shtresës dhe brinjët në çdo panel, me brezin e plotë te trarët (jo pllakë e plotë h).</summary>
    static void Ribs(VkProject p, Urim r, List<ElSolid> all, List<PlanSheet.Floor>? floors)
    {
        if (!p.Elements.Any(JoistDesign.IsJoistSlab)) return;
        var byId = all.Where(s => JoistDesign.IsJoistSlab(s.E)).ToDictionary(s => s.E.Id);
        foreach (var fl in floors ?? PlanSheet.Floors(p, r))
        {
            var obs = fl.Obstacles;
            foreach (var g in PlanSheet.Panels(fl, obs).Where(q => PlanSheet.IsJoist(q.S.Kind) && byId.ContainsKey(q.S.Id)).GroupBy(q => q.S.Id))
            {
                // katet tip: të njëjtat brinjë te soletat e njëjta të kateve të tjera
                var src = byId[g.Key]; var el = src.E;
                var same = new List<ElSolid> { src };
                foreach (var l in fl.Levels.Skip(1)) if (PlanLevel.Twin(p, el, fl.Levels[0], l) is { } tw && byId.TryGetValue(tw.Id, out var ts)) same.Add(ts);
                var jr = r.WithJoist(g.First().S.Joist); double h = g.First().S.H, top = Math.Min(jr.JoistTopping, h - 50), rib = jr.JoistRib, m = rib + jr.JoistBlock;
                var blocks = new List<List<P2>>(); var loose = new List<List<P2>>(); var fields = new List<Box>(); var strips = new List<Box>();
                foreach (var pn in g)
                {
                    if (pn.Rect is null)
                    {
                        // panel i pjerrët, me hark ose me këndin e vënë me dorë: blloqet si në plan
                        var free = PlanSheet.Blocks(pn, jr, obs).List; blocks.AddRange(free); loose.AddRange(free);
                        continue;
                    }
                    var bx = pn.Rect!.Value; bool one = pn.S.Kind == SlabKind.JoistOne, ay = PlanSheet.JoistAlongY(pn.S, bx);
                    List<(double A, double B)> Lay(double x0, double len) { int n = (int)Math.Floor((len - rib) / m + 1e-9); var q = new List<(double, double)>(); if (n <= 0) return q; double band = (len - n * jr.JoistBlock - (n - 1) * rib) / 2; for (int i = 0; i < n; i++) q.Add((x0 + band + i * m, x0 + band + i * m + jr.JoistBlock)); return q; }
                    // përgjatë brinjëve: nga brezi në brez, e ndarë nga brinjët shpërndarëse (si në plan dhe te armimi)
                    List<(double A, double B)> Run(double a, double b) { int n = JoistDesign.DistRibs(b - a + 2 * rib); double wd = jr.JoistPrecast ? rib : jr.JoistDistWidth, piece = (b - a - n * wd) / (n + 1); return Enumerable.Range(0, n + 1).Select(i => (a + i * (piece + wd), a + i * (piece + wd) + piece)).ToList(); }
                    var xs = one && !ay ? Run(bx.MinX + rib, bx.MaxX - rib) : Lay(bx.MinX, bx.W);
                    var ys = one && ay ? Run(bx.MinY + rib, bx.MaxY - rib) : Lay(bx.MinY, bx.H);
                    if (xs.Count == 0 || ys.Count == 0) continue;
                    // 3D: fusha e blloqeve si një hapje e vetme dhe brinjët brenda saj (shirita Y të plotë, copa X ndërmjet tyre)
                    fields.Add(new Box(xs[0].A, ys[0].A, xs[^1].B, ys[^1].B));
                    for (int i = 1; i < xs.Count; i++) strips.Add(new Box(xs[i - 1].B, ys[0].A, xs[i].A, ys[^1].B));
                    foreach (var (x0, x1) in xs) for (int j = 1; j < ys.Count; j++) strips.Add(new Box(x0, ys[j - 1].B, x1, ys[j].A));
                    foreach (var (x0, x1) in xs) foreach (var (y0, y1) in ys) blocks.Add(new() { new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1) });
                }
                if (blocks.Count == 0) continue;
                // kullat tip: të njëjtat brinjë, të zhvendosura dhe të rrotulluara me kullën
                var every = same.Select(x => (S: x, T: (Func<P2, P2>?)null)).ToList();
                foreach (var t in PlanTowers.Tips(p, fl.Tower)) foreach (var x in same) if (byId.TryGetValue($"{x.E.Id}@{t.Key}", out var ts)) every.Add((ts, PlanTowers.Map(p, t)));
                foreach (var (s, T) in every)
                {
                    if (s.Parts.Count != 1) continue;
                    IReadOnlyList<P2> At(IReadOnlyList<P2> q) => T is null ? q : q.Select(T).ToList();
                    var b = s.Parts[0]; double zt = b.O.Z + b.Depth;
                    s.Parts.Clear();
                    s.Parts.Add(Solid.Up(b.Outer, zt - top, zt, b.Holes));                                              // shtresa
                    s.Parts.Add(Solid.Up(b.Outer, zt - h, zt - top, b.Holes.Select(x => (IReadOnlyList<P2>)x).Concat(blocks.Select(At))));   // brinjët dhe brezat: pllaka pa blloqet
                    static List<P2> Rc(Box q) => new() { new(q.MinX, q.MinY), new(q.MaxX, q.MinY), new(q.MaxX, q.MaxY), new(q.MinX, q.MaxY) };
                    s.Solid3D = strips.Select(q => Solid.Up(At(Rc(q)), zt - h, zt - top)).Append(s.Parts[0])
                        .Append(Solid.Up(b.Outer, zt - h, zt - top, b.Holes.Select(x => (IReadOnlyList<P2>)x).Concat(loose.Select(At)).Concat(fields.Select(q => At(Rc(q)))))).ToList();
                }
            }
        }
    }

    static double PathLen(List<P3> q) { double s = 0; for (int i = 1; i < q.Count; i++) s += (q[i] - q[i - 1]).XY.Len; return s; }
    static List<P2> Ccw(List<P2> q) => Geo.Area(q) < 0 ? Enumerable.Reverse(q).ToList() : q;
}
