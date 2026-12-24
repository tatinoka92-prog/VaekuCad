using Vk.Core.Analysis;

namespace Vk.Core.Sources;

/// <summary>Trupi i elementeve të IFC-së dhe prerja e tij horizontale: konturi që del në plan, siç e ka Revit-i.</summary>
public static partial class RevitIfc
{
    /// <summary>
    /// Trupi: faqe (secila me konturin dhe vrimat e veta, në koordinatat e modelit, mm), gjysmëhapësirë (pika dhe drejtimi i anës me beton)
    /// ose veprim mes dy trupave. Null te leximi = lloj gjeometrie që nuk njihet.
    /// </summary>
    sealed class Body
    {
        public List<List<List<P3>>> Faces { get; } = new();
        public (P3 O, P3 N)? Half { get; init; }
        /// <summary>'-' ndryshimi, '+' bashkimi, '*' prerja e përbashkët.</summary>
        public char Op { get; init; }
        public Body? A { get; init; }
        public Body? B { get; init; }

        public IEnumerable<P3> Points => (Op == 0 ? Faces.SelectMany(f => f).SelectMany(l => l) : Op == '-' ? A!.Points : A!.Points.Concat(B!.Points));

        /// <summary>Kuota pranë z që nuk bie mbi asnjë kulm.</summary>
        double Clear(double z)
        {
            var zs = Zs().Where(v => Math.Abs(v - z) < 5).ToList();
            for (int i = 0; i < 40 && zs.Any(v => Math.Abs(v - z) < 0.04); i++) z += 0.11;
            return z;
        }
        IEnumerable<double> Zs() => Op == 0 ? Faces.SelectMany(f => f).SelectMany(l => l).Select(q => q.Z) : A!.Zs().Concat(B!.Zs());

        public Region2.Set Slice(double z) => Cut(Clear(z));

        Region2.Set Cut(double z)
        {
            if (Op != 0)
            {
                var a = new[] { A!.Cut(z) }; if (a[0].Segs.Count == 0 && Op != '+') return a[0];
                var b = new[] { B!.Cut(z) };
                return Region2.Of(Op switch { '-' => Region2.Minus(a, b), '*' => Region2.And(a, b), _ => Region2.Union(a.Concat(b)) });
            }
            if (Half is { } h) return Region2.Of(HalfPlane(h.O, h.N, z));
            var segs = new List<(P2, P2)>();
            foreach (var f in Faces)
            {
                // vija ku faqja e pret planin: takimet e brinjëve, dy nga dy
                var hit = new List<P2>();
                foreach (var l in f)
                    for (int i = 0; i < l.Count; i++)
                    {
                        var p = l[i]; var q = l[(i + 1) % l.Count]; if (p.Z > z == q.Z > z) continue;
                        double t = (z - p.Z) / (q.Z - p.Z); hit.Add((p + (q - p) * t).XY);
                    }
                if (hit.Count < 2) continue;
                if (hit.Count > 2) { var d = hit.Select(q => q - hit[0]).MaxBy(v => v.Len).Unit; hit.Sort((x, y) => x.Dot(d).CompareTo(y.Dot(d))); }
                for (int i = 0; i + 1 < hit.Count; i += 2) segs.Add((hit[i], hit[i + 1]));
            }
            return new Region2.Set(segs);
        }

        static IEnumerable<IReadOnlyList<P2>> HalfPlane(P3 o, P3 n, double z)
        {
            const double big = 1e6; var c = o.XY; double k = n.Z * (z - o.Z); var d = n.XY;
            var sq = new List<P2> { c + new P2(-big, -big), c + new P2(big, -big), c + new P2(big, big), c + new P2(-big, big) };
            if (d.Len < 1e-6) { if (k > 0) yield return sq; yield break; }
            double F(P2 q) => (q - c).Dot(d) + k; var res = new List<P2>();
            for (int i = 0; i < 4; i++)
            {
                var a = sq[i]; var b = sq[(i + 1) % 4]; double fa = F(a), fb = F(b);
                if (fa >= 0) res.Add(a);
                if (fa >= 0 != fb >= 0) res.Add(a + (b - a) * (fa / (fa - fb)));
            }
            if (res.Count >= 3) yield return res;
        }
    }

    /// <summary>Trupi i elementit me hapjet e tij (IfcRelVoidsElement); null kur mungon ose ka gjeometri që nuk njihet.</summary>
    static Body? BodyOf(Step f, Step.Ent e, Func<P3, P3> world, IReadOnlyList<Step.Ent>? voids = null)
    {
        if (e.A[6] is not Step.Ref sh || f.Get(sh) is not { } ps || ps.A.LastOrDefault() is not List<object?> reps) return null;
        var pl = f.Placement(e.A[5] as Step.Ref); Body? res = null; bool ok = true;
        foreach (var rr in reps.OfType<Step.Ref>())
            if (f.Get(rr) is { } rep && rep.A.Count > 3 && rep.A[1] as string is "Body" or null && f.Get(rr)!.A[3] is List<object?> its)
                foreach (var it in its.OfType<Step.Ref>())
                    if (Solid(it, Trans.One, 0) is { } b) res = res is null ? b : new Body { Op = '+', A = res, B = b }; else ok = false;
        if (!ok || res is null) return null;
        foreach (var o in voids ?? Array.Empty<Step.Ent>())
            if (BodyOf(f, o, world) is { } b) res = new Body { Op = '-', A = res, B = b }; else return null;
        return res;

        P3 W(Trans t, P3 q) => world(pl.Of(t.Of(q)));

        Body? Solid(Step.Ref at, Trans tr, int depth)
        {
            if (depth > 60 || f.Get(at) is not { } b) return null;
            switch (b.Type)
            {
                case "IFCEXTRUDEDAREASOLID":
                    return Loops(b.A[0] as Step.Ref) is { } pr ? Extrude(pr, tr.Then(f.Axis2(b.A[1] as Step.Ref)), f.Dir(b.A[2] as Step.Ref) ?? new P3(0, 0, 1), 0, Step.D(b.A[3])) : null;
                case "IFCMAPPEDITEM":
                {
                    if (b.A[0] is not Step.Ref m || f.Get(m) is not { } map || map.A[1] is not Step.Ref mr || f.Get(mr) is not { } rep || rep.A[3] is not List<object?> its) return null;
                    var t = tr.Then(f.Operator(b.A[1] as Step.Ref)).Then(f.Axis2(map.A[0] as Step.Ref).Back); Body? r = null;
                    foreach (var it in its.OfType<Step.Ref>())
                    {
                        if (Solid(it, t, depth + 1) is not { } x) return null;
                        r = r is null ? x : new Body { Op = '+', A = r, B = x };
                    }
                    return r;
                }
                case "IFCBOOLEANCLIPPINGRESULT" or "IFCBOOLEANRESULT":
                    return b.A[1] is Step.Ref a1 && b.A[2] is Step.Ref a2 && Solid(a1, tr, depth + 1) is { } sa && Solid(a2, tr, depth + 1) is { } sb
                        ? new Body { Op = (b.A[0] as Step.Enum)?.V switch { "UNION" => '+', "INTERSECTION" => '*', _ => '-' }, A = sa, B = sb } : null;
                case "IFCHALFSPACESOLID" or "IFCPOLYGONALBOUNDEDHALFSPACE" or "IFCBOXEDHALFSPACE":
                {
                    if (f.Get(b.A[0] as Step.Ref) is not { Type: "IFCPLANE" } pn) return null;
                    var ax = tr.Then(f.Axis2(pn.A[0] as Step.Ref)); var o = W(ax, new P3(0, 0, 0)); var n = W(ax, new P3(0, 0, 1)) - o;
                    // .T. = normalja del nga materiali
                    var half = new Body { Half = (o, n * ((b.A[1] is Step.Enum { V: "F" } ? 1 : -1) / Math.Max(1e-9, n.Len))) };
                    if (b.Type != "IFCPOLYGONALBOUNDEDHALFSPACE") return half;
                    var edge = Curve(f, (Step.Ref)b.A[3]!, f.AngleUnit()); if (edge.Count < 3) return null;
                    double far = 1e5 / Math.Max(1e-9, (W(tr, new P3(0, 0, 1)) - W(tr, new P3(0, 0, 0))).Len);
                    return new Body { Op = '*', A = Extrude(new() { edge }, tr.Then(f.Axis2(b.A[2] as Step.Ref)), new P3(0, 0, 1), -far, far), B = half };
                }
                case "IFCFACETEDBREP" or "IFCFACETEDBREPWITHVOIDS" or "IFCSHELLBASEDSURFACEMODEL" or "IFCFACEBASEDSURFACEMODEL" or "IFCCLOSEDSHELL" or "IFCOPENSHELL" or "IFCCONNECTEDFACESET":
                {
                    var r = new Body();
                    foreach (var x in Flat(b.A).OfType<Step.Ref>())
                    {
                        if (f.Get(x) is not { } fe) return null;
                        if (fe.Type is not ("IFCFACE" or "IFCFACESURFACE")) { if (Solid(x, tr, depth + 1) is not { Op: '\0' } sub) return null; r.Faces.AddRange(sub.Faces); continue; }
                        var face = new List<List<P3>>();
                        foreach (var bd in Flat(new[] { fe.A[0] }).OfType<Step.Ref>())
                        {
                            if (f.Get(bd)?.A[0] is not Step.Ref lr || f.Get(lr) is not { Type: "IFCPOLYLOOP" } lp) return null;
                            face.Add(Flat(lp.A).OfType<Step.Ref>().Select(q => W(tr, f.Pt(q))).ToList());
                        }
                        r.Faces.Add(face);
                    }
                    return r;
                }
                case "IFCTRIANGULATEDFACESET" or "IFCPOLYGONALFACESET":
                {
                    if (f.Get(b.A[0] as Step.Ref)?.A[0] is not List<object?> co) return null;
                    var v = co.OfType<List<object?>>().Select(q => W(tr, new P3(Step.D(q[0]), Step.D(q[1]), Step.D(q[2])))).ToList(); var r = new Body();
                    List<P3> Of(object? l) => ((List<object?>)l!).Select(q => v[(int)Step.D(q) - 1]).ToList();
                    if (b.Type == "IFCTRIANGULATEDFACESET") { foreach (var t in ((List<object?>)b.A[3]!).OfType<List<object?>>()) r.Faces.Add(new() { Of(t) }); return r; }
                    foreach (var x in ((List<object?>)b.A[2]!).OfType<Step.Ref>())
                    {
                        if (f.Get(x) is not { } fe) return null;
                        var face = new List<List<P3>> { Of(fe.A[0]) };
                        if (fe.A.Count > 1 && fe.A[1] is List<object?> inner) face.AddRange(inner.Select(Of));
                        r.Faces.Add(face);
                    }
                    return r;
                }
            }
            return null;
        }

        Body Extrude(List<List<P3>> loops, Trans t, P3 dir, double h0, double h1)
        {
            var r = new Body();
            var lo = loops.Select(l => l.Select(q => W(t, q + dir * h0)).ToList()).ToList(); var hi = loops.Select(l => l.Select(q => W(t, q + dir * h1)).ToList()).ToList();
            r.Faces.Add(lo); r.Faces.Add(hi);
            for (int k = 0; k < lo.Count; k++)
                for (int i = 0; i < lo[k].Count; i++) { int j = (i + 1) % lo[k].Count; r.Faces.Add(new() { new() { lo[k][i], lo[k][j], hi[k][j], hi[k][i] } }); }
            return r;
        }

        // konturi i profilit dhe vrimat e tij
        List<List<P3>>? Loops(Step.Ref? at)
        {
            if (at is null || f.Get(at) is not { } q) return null;
            List<P3> Curv(object? c)
            {
                if (c is Step.Ref cr && f.Get(cr) is { Type: "IFCCIRCLE" } ci) { var pos = f.Axis2(ci.A[0] as Step.Ref); return Geo.CirclePts(new(0, 0), Step.D(ci.A[1]), 72).Select(x => pos.Of(new P3(x.X, x.Y, 0))).ToList(); }
                var l = c is Step.Ref r ? Curve(f, r, f.AngleUnit()) : new(); if (l.Count > 1 && (l[0] - l[^1]).Len < 1e-6) l.RemoveAt(l.Count - 1); return l;
            }
            switch (q.Type)
            {
                case "IFCRECTANGLEPROFILEDEF":
                {
                    var pos = f.Axis2(q.A[2] as Step.Ref); double x = Step.D(q.A[3]) / 2, y = Step.D(q.A[4]) / 2;
                    return new() { new[] { (-x, -y), (x, -y), (x, y), (-x, y) }.Select(v => pos.Of(new P3(v.Item1, v.Item2, 0))).ToList() };
                }
                case "IFCCIRCLEPROFILEDEF":
                {
                    var pos = f.Axis2(q.A[2] as Step.Ref); return new() { Geo.CirclePts(new(0, 0), Step.D(q.A[3]), 72).Select(x => pos.Of(new P3(x.X, x.Y, 0))).ToList() };
                }
                case "IFCARBITRARYCLOSEDPROFILEDEF" or "IFCARBITRARYPROFILEDEFWITHVOIDS":
                {
                    var res = new List<List<P3>> { Curv(q.A[2]) };
                    if (q.A.Count > 3 && q.A[3] is List<object?> inner) res.AddRange(inner.Select(Curv));
                    return res.Any(l => l.Count < 3) ? null : res;
                }
            }
            return null;
        }
    }
}
