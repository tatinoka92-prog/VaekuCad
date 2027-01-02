using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// Hekurat në 3D për elementet që armohen nga projektimi, jo nga shufra të vendosura në model: themelet, shiritat, kokat, pilotat,
/// gropa, shkallët, rampa, pishina dhe travetat. Çdo shufër vendoset në kuotën dhe shtresën e saj, me të njëjtin numër si tabela e
/// fletës; vetëm mbivendosjet (copat ≤ 12 m) vizatohen si një shufër e vazhduar.
/// </summary>
public static class Bars3D
{
    /// <summary>Shufrat e elementit dhe elementet që u përkasin (betoni që tregohet bashkë me to); null kur lloji s'është këtu.</summary>
    public static (List<Components.Bar3D> Bars, HashSet<string> Ids, List<Solid> Around)? Of(VkProject p, Urim r, string kind, string id, string part = "") => Of(new BarDesigns(p, r), kind, id, part);

    /// <summary>E njëjta, me projektimet që mund të jenë gati: për shumë elemente të të njëjtit objekt.</summary>
    public static (List<Components.Bar3D> Bars, HashSet<string> Ids, List<Solid> Around)? Of(BarDesigns ds, string kind, string id, string part = "")
    {
        var (p, r) = (ds.P, ds.R);
        var o = new Set(); var around = new List<Solid>();
        switch (kind)
        {
            case Footings.Kind:
            {
                var (pads, strips) = ds.Footings;
                if (pads.Concat(strips).FirstOrDefault(x => x.Ids.Contains(id)) is not { } fd) return null;
                if (fd.IsStrip) Strip(o, fd); else Pad(o, fd);
                return (o.Bars, Near(p, fd.Ids, fd.O), around);
            }
            case CapDesign.Kind:
            {
                if (ds.Piles.Caps.FirstOrDefault(x => x.Ids.Contains(id)) is not { } cd) return null;
                Cap(o, cd, r);
                var ids = Near(p, cd.Ids, cd.O);
                foreach (var q in cd.PileIds) ids.Add(q);
                return (o.Bars, ids, around);
            }
            case PileDesign.Kind:
            {
                if (ds.Piles.Piles.FirstOrDefault(x => x.Ids.Contains(id)) is not { } pd) return null;
                int i = pd.Ids.IndexOf(id);
                Pile(o, pd, r, i >= 0 && i < pd.At.Count ? pd.At[i] : pd.At[0]);
                return (o.Bars, new HashSet<string> { id }, around);
            }
            case PitDesign.Kind:
            {
                if (ds.Pits.FirstOrDefault(x => x.Id == id || x.Ids.Contains(id)) is not { } pd) return null;
                Pit(o, pd, r);
                if (pd.Ang != 0) o.Turn(pd.World);
                // muret e gropës vazhdojnë nëpër trashësinë e radierit, deri te faqja e sipërme e tij
                P2[] Ring(double t) => new P2[] { new(pd.X0 - t, pd.Y0 - t), new(pd.X1 + t, pd.Y0 - t), new(pd.X1 + t, pd.Y1 + t), new(pd.X0 - t, pd.Y1 + t) }.Select(pd.World).ToArray();
                if (pd.HasRaft && pd.Hr > 0) around.Add(Solid.Up(Ring(pd.Tw).ToList(), pd.Z0 - pd.Hr, pd.Z0, new[] { (IReadOnlyList<P2>)Ring(0) }));
                return (o.Bars, new HashSet<string> { pd.Id }, around);
            }
            case StairDesign.Kind:
            {
                if (ds.Stairs.FirstOrDefault(x => x.Ids.Contains(id)) is not { } sc)
                {
                    if (StairCurve.Find(ds.Curves, id) is not { } cd)
                    {
                        if (StairOther.Find(ds.Forms, id) is not { } fm) return null;
                        // tipi i përsëritur: shufrat te vendi i elementit të kërkuar; pushimi i sharrës është pjesë e krahut të vet
                        var to = fm.Places.Where(x => x.Id == id || x.F.Lower.Id == id || x.F.Upper.Id == id).OrderBy(x => x.Id == id ? 0 : 1).Select(x => x.F).FirstOrDefault() ?? fm.F; foreach (var s in fm.Sets) foreach (var l in s.Lines) o.Add(s.Bar.Dia, s.Cross, l.Select(q => fm.Move(q, to)).ToList(), s.Closed);
                        var own = new HashSet<string> { id };
                        if (fm.Form == Analysis.StairForm.Sharre && !fm.IsLanding)
                        {
                            own.Add(to.Id);
                            foreach (var ld in new[] { to.Lower, to.Upper }.Where(x => x.Landing)) if (fm.Ids.Contains(ld.Id)) own.Add(ld.Id); else around.Add(Solid.Up(ld.Outline, ld.Z - ld.T, ld.Z));
                        }
                        return (o.Bars, own, around);
                    }
                    foreach (var s in cd.Sets) foreach (var l in s.Lines) o.Add(s.Bar.Dia, s.Cross, l, s.Closed);
                    return (o.Bars, cd.Landings.Select(l => l.Id).Append(cd.F.Id).ToHashSet(), around);
                }
                Stair(o, sc);
                return (o.Bars, sc.Flights.Select(f => f.F.Id).Concat(sc.Landings.Select(l => l.Id)).ToHashSet(), around);
            }
            case RampDesign.Kind:
            {
                if (ds.Ramps.FirstOrDefault(x => x.Ids.Contains(id)) is not { } rc) return null;
                Ramp(o, rc);
                return (o.Bars, rc.Ids.ToHashSet(), around);
            }
            case PoolDesign.Kind:
            {
                if (ds.Pools.FirstOrDefault(x => x.Ids.Contains(id) || x.WallIds.Contains(id)) is not { } pc) return null;
                Pool(o, pc, r);
                return (o.Bars, pc.Ids.Concat(pc.WallIds).Append(pc.Id).ToHashSet(), around);
            }
            case JoistDesign.Kind:
            {
                var pn = ds.Joists.SelectMany(f => f.Panels).Where(x => x.S.Id == id || x.Twins.Contains(id)).OrderBy(x => x.Part == part ? 0 : 1).FirstOrDefault();
                if (pn is null) return null;
                Joist(o, pn, p);
                return (o.Bars, new HashSet<string> { pn.S.Id }, around);
            }
        }
        return null;
    }

    /// <summary>Mbledh segmentet; çdo shufër numërohet një herë (për krahasimin me tabelën).</summary>
    sealed class Set
    {
        public readonly List<Components.Bar3D> Bars = new();
        public void Add(double dia, bool stirrup, params P3[] pts) => Add(dia, stirrup, (IReadOnlyList<P3>)pts);
        public void Add(double dia, bool stirrup, IReadOnlyList<P3> pts, bool closed = false)
        {
            if (dia <= 0) return;
            for (int i = 1; i < pts.Count; i++) Bars.Add(new(pts[i - 1], pts[i], dia, stirrup));
            if (closed && pts.Count > 2) Bars.Add(new(pts[^1], pts[0], dia, stirrup));
        }
        /// <summary>Shufrat e ndërtuara te boshtet e elementit kalojnë te koordinatat e modelit.</summary>
        public void Turn(Func<P2, P2> world)
        {
            P3 W(P3 q) { var w = world(q.XY); return new P3(w.X, w.Y, q.Z); }
            for (int i = 0; i < Bars.Count; i++) Bars[i] = Bars[i] with { A = W(Bars[i].A), B = W(Bars[i].B) };
        }
        /// <summary>U me krahët në z: krahu &gt; 0 lart, &lt; 0 poshtë.</summary>
        public void U(double dia, P3 a, P3 b, double leg) => Add(dia, false, a + new P3(0, 0, leg), a, b, b + new P3(0, 0, leg));
    }

    static P3 At(P2 q, double z) => new(q.X, q.Y, z);

    /// <summary>Elementi i tipit që ka vërtet këtë vend (tipi përfaqësohet nga njëri prej elementeve të njëjta).</summary>
    static HashSet<string> Near(VkProject p, IEnumerable<string> ids, P2 at)
    {
        var set = ids.ToHashSet();
        var e = p.Elements.Where(x => set.Contains(x.Id) && x.Outline.Count >= 3).OrderBy(x => (Geo.BoundsOf(x.Outline.Select(q => q.XY).ToList()).Center - at).Len).FirstOrDefault();
        return e is null ? set : new HashSet<string> { e.Id };
    }

    /// <summary>n vende me hapin s, të qendërzuara te mesi.</summary>
    static IEnumerable<double> Centred(int n, double s, double mid = 0) => Enumerable.Range(0, Math.Max(0, n)).Select(i => mid + (i - (n - 1) / 2.0) * s);
    /// <summary>Vende çdo s ndërmjet a dhe b (skajet përfshirë, hapi i barazuar).</summary>
    static IEnumerable<double> Every(double a, double b, int n) => n <= 1 ? new[] { (a + b) / 2 } : Enumerable.Range(0, n).Select(i => a + (b - a) * i / (n - 1));

    // ================================================================= themelet

    static void Pad(Set o, FootingDesign f)
    {
        double zb = f.ZTop - f.H + f.Cover, zt = f.ZTop - f.Cover;
        foreach (bool u in new[] { true, false })
        {
            double dia = u ? f.DiaU : f.DiaV, z = zb + (u == f.ULow ? dia / 2 : (u ? f.DiaV : f.DiaU) + dia / 2);
            P2 Q(double t, double off) => f.Global(u ? new P2(t, off) : new P2(off, t));
            foreach (var (off, t0, t1) in Footings.Rows(f, u, u ? f.SU : f.SV, f.Cover)) o.U(dia, At(Q(t0 + dia / 2, off), z), At(Q(t1 - dia / 2, off), z), f.Leg);
            if (f.TopDia <= 0) continue;
            double td = f.TopDia, z2 = zt - (u == f.ULow ? td / 2 : 1.5 * td);
            foreach (var (off, t0, t1) in Footings.Rows(f, u, u ? f.TopSU : f.TopSV, f.Cover)) o.U(td, At(Q(t0 + 1.5 * td, off), z2), At(Q(t1 - 1.5 * td, off), z2), -f.Leg);
        }
    }

    static void Strip(Set o, FootingDesign f)
    {
        var b = f.Bounds; double c = f.Cover, z = f.ZTop - f.H + c + f.DiaV / 2, len = b.W - 2 * c;
        int n = (int)Math.Floor(len / f.SV + 1e-9) + 1;
        foreach (var u in Centred(n, f.SV, b.Center.X))
            o.U(f.DiaV, At(f.Global(new P2(u, b.MinY + c)), z), At(f.Global(new P2(u, b.MaxY - c)), z), f.Leg);
        double e = c + f.DiaV + f.LongDia / 2, zl = z + f.DiaV / 2 + f.LongDia / 2;
        foreach (var v in Every(b.MinY + e, b.MaxY - e, f.LongN))
            o.Add(f.LongDia, false, At(f.Global(new P2(b.MinX + c, v)), zl), At(f.Global(new P2(b.MaxX - c, v)), zl));
    }

    // ================================================================= koka dhe pilota

    static void Cap(Set o, CapDesign d, Urim r)
    {
        double c = d.Cover, cb = d.CoverBot, dm = d.MeshDia, leg = Num.Down(d.H - cb - c - 2 * dm, 10), z0 = d.ZTop - d.H + cb, z1 = d.ZTop - c;
        foreach (var (dir, k) in new[] { (new P2(1, 0), 0.5), (new P2(0, 1), 1.5) })
            foreach (var m in CapDesign.MeshRows(d, dir, r))
            {
                P3 Q(double t, double z) => At(d.Global(dir.Perp * m.Offset + dir * t), z);
                o.U(dm, Q(m.T0 + dm, z1 - k * dm), Q(m.T1 - dm, z1 - k * dm), -leg);
                if (m.Bottom) o.U(dm, Q(m.T0 + dm, z0 + k * dm), Q(m.T1 - dm, z0 + k * dm), leg);
            }
        var inner = CapDesign.Inset(d.Outline, c + d.SideDia);
        foreach (var b in d.Bands)
        {
            double z = z0 + b.Dia / 2 + (Math.Abs(b.Dir.X) > 0.7 ? 0 : Math.Max(dm, b.Dia));
            foreach (var off in Centred(b.N, b.S))
            {
                var at = b.Through + b.Dir.Perp * off; var (t0, t1) = CapDesign.Clip(inner, at, b.Dir);
                if (t1 - t0 < 200) continue;
                o.U(b.Dia, At(d.Global(at + b.Dir * (t0 + b.Dia / 2)), z), At(d.Global(at + b.Dir * (t1 - b.Dia / 2)), z), leg);
            }
        }
        // kurorat: nga shtresa e poshtme te e sipërmja
        var ring = CapDesign.Inset(d.Outline, c + d.SideDia / 2).Select(d.Global).ToList();
        foreach (var z in Every(z0 + 3 * dm + d.SideDia, z1 - 3 * dm - d.SideDia, d.SideN)) o.Add(d.SideDia, true, ring.Select(q => At(q, z)).ToList(), true);
    }

    static void Pile(Set o, PileDesign d, Urim r, P2 at)
    {
        P3 C(double rad, double ang, double z) => new(at.X + rad * Math.Cos(ang), at.Y + rad * Math.Sin(ang), z);
        double rb = d.DBars / 2, rs = d.DSpiral / 2;
        foreach (var q in d.Pieces)
            for (int i = 0; i < q.N; i++)
            {
                double a = 2 * Math.PI * i / Math.Max(1, q.N);
                if (q.Foot > 0) o.Add(d.Dia, false, C(rb, a, q.Bot), C(rb, a, q.Top), C(rb + q.Foot, a, q.Top)); else o.Add(d.Dia, false, C(rb, a, q.Bot), C(rb, a, q.Top));
            }
        // spiralja: e dendur në zonën kritike nën kokë, pastaj e zakonshme deri në fund të kafazit
        double z = d.CapH > 0 ? Math.Min(d.ZHead, d.CapBottom) : d.ZHead, zc = z - d.LCr, ze = d.Pieces.Count > 0 ? d.Pieces.Min(x => x.Bot) : d.ZTip + d.Cover;
        var sp = new List<P3>(); double ang = 0; const int m = 16;
        while (z > ze)
        {
            sp.Add(C(rs, ang, z));
            ang += 2 * Math.PI / m; z -= (z > zc ? d.SCr : d.S) / m;
        }
        o.Add(d.DSp, true, sp);
        double rr = rb - d.Dia / 2 - d.DRing / 2, top = d.Pieces.Count > 0 ? Math.Min(d.ZHead, d.Pieces.Max(x => x.Top)) : d.ZHead;
        for (int i = 0; i < d.Rings; i++)
        {
            double zr = top - 500 - i * r.PileRingSpacing; if (zr < ze) break;
            o.Add(d.DRing, true, Enumerable.Range(0, m).Select(k => C(rr, 2 * Math.PI * k / m, zr)).ToList(), true);
        }
    }

    // ================================================================= gropa

    static void Pit(Set o, PitDesign d, Urim r)
    {
        double c = d.Cover, dl = d.DL, du = d.DU, dh = d.DH, xa = d.X0 - d.Tw, xb = d.X1 + d.Tw, ya = d.Y0 - d.Tw, yb = d.Y1 + d.Tw, ins = c + dl + du / 2, leg = d.ZUTop - d.ZUBot;
        int N(double len, double s) => (int)Math.Floor(len / s + 1e-9) + 1;
        // fundi: U të poshtme dhe të sipërme në X, brenda tyre ato në Y
        foreach (var y in Every(ya + ins, yb - ins, N(yb - ya - 2 * ins, d.SU)))
        {
            o.U(du, new(xa + ins, y, d.ZUBot), new(xb - ins, y, d.ZUBot), leg);
            o.U(du, new(xa + ins + du, y + du, d.ZUTop), new(xb - ins - du, y + du, d.ZUTop), -leg);
        }
        foreach (var x in Every(xa + ins, xb - ins, N(xb - xa - 2 * ins, d.SU)))
        {
            o.U(du, new(x, ya + ins, d.ZUBot + du), new(x, yb - ins, d.ZUBot + du), leg - 2 * du);
            o.U(du, new(x + du, ya + ins + du, d.ZUTop - du), new(x + du, yb - ins - du, d.ZUTop - du), -(leg - 2 * du));
        }
        // sythet e mureve dhe të mureve ndarëse
        double z0 = d.Zb + c + dl / 2, z1 = d.Z0 - c - dl / 2, e = c + dl / 2;
        void LoopX(double x0, double x1, double y) => o.Add(dl, true, new P3[] { new(x0 + e, y, z0), new(x1 - e, y, z0), new(x1 - e, y, z1), new(x0 + e, y, z1) }, true);
        void LoopY(double y0, double y1, double x) => o.Add(dl, true, new P3[] { new(x, y0 + e, z0), new(x, y1 - e, z0), new(x, y1 - e, z1), new(x, y0 + e, z1) }, true);
        foreach (var y in Every(ya + e, yb - e, N(yb - ya - 2 * e, d.SL))) { LoopX(xa, d.X0, y); LoopX(d.X1, xb, y); }
        foreach (var x in Every(d.X0 + c, d.X1 - c, N(d.Bx - 2 * c, d.SL))) { LoopY(ya, d.Y0, x); LoopY(d.Y1, yb, x); }
        foreach (var v in d.Dividers)
            foreach (var s in Every(v.S0 + c, v.S1 - c, N(v.Len, d.SL))) if (v.AlongY) LoopX(v.Lo, v.Hi, s); else LoopY(v.Lo, v.Hi, s);
        // gjatësoret: faqja e jashtme (nën radier) dhe e brendshme
        double k = c + dl + dh / 2;
        foreach (var (zs, outer) in new[] { (d.ZOut, true), (d.ZIn, false) })
            foreach (var z in zs)
            {
                foreach (var y in new[] { outer ? ya + k : d.Y0 - k, outer ? yb - k : d.Y1 + k }) o.Add(dh, false, new P3(xa + c, y, z), new P3(xb - c, y, z));
                foreach (var x in new[] { outer ? xa + k : d.X0 - k, outer ? xb - k : d.X1 + k }) o.Add(dh, false, new P3(x, ya + c, z), new P3(x, yb - c, z));
            }
        foreach (var v in d.Dividers)
            foreach (var z in d.ZIn)
                foreach (var q in new[] { v.Lo + k, v.Hi - k })
                    if (v.AlongY) o.Add(dh, false, new P3(q, v.S0 - d.Tw + c, z), new P3(q, v.S1 + d.Tw - c, z)); else o.Add(dh, false, new P3(v.S0 - d.Tw + c, q, z), new P3(v.S1 + d.Tw - c, q, z));
        // kalorësit e fundit
        if (d.Bars.FirstOrDefault(b => b.Name == "kalorës") is { } ch && ch.Sketch.Count == 6)
        {
            double zb = d.ZUBot + 1.5 * du + ch.Dia / 2; double w = ch.Sketch[^1].Y;
            foreach (var q in Grid(new Box(xa + 400, ya + 200, xb - 400, yb - 200), ch.Count))
                o.Add(ch.Dia, false, ch.Sketch.Select(s => new P3(q.X + s.Y - w / 2, q.Y, zb + s.X)).ToList());
        }
    }

    /// <summary>n pika të shpërndara njësoj brenda kutisë.</summary>
    static IEnumerable<P2> Grid(Box b, int n)
    {
        if (n <= 0) yield break;
        double w = Math.Max(1, b.W), h = Math.Max(1, b.H); int nx = Math.Clamp((int)Math.Round(Math.Sqrt(n * w / h)), 1, n), ny = (int)Math.Ceiling(n / (double)nx), i = 0;
        for (int y = 0; y < ny; y++) for (int x = 0; x < nx && i < n; x++, i++) yield return new P2(b.MinX + w * (x + 0.5) / nx, b.MinY + h * (y + 0.5) / ny);
    }

    // ================================================================= shkallët

    static void Stair(Set o, StairCaseDesign sc)
    {
        foreach (var fd in sc.Flights)
        {
            var f = fd.F; double c = fd.Cover, mid = (f.W0 + f.W1) / 2;
            P3 G(P2 q, double w) => At(f.From + f.Dir * q.X + f.Dir.Perp * w, f.Z0 + q.Y);
            bool Cross(PitBar b) => b.Name.StartsWith("shpërndarëse") || b.Name.StartsWith("shtesë");
            foreach (var b in fd.Bars.Where(b => !Cross(b)))
                foreach (var w in Centred(b.Count, b.Spacing, mid)) o.Add(b.Dia, false, b.Path.Select(q => G(q, w)).ToList());
            // shpërndarëset: mbi kryesoret poshtë, nën ato sipër; 2Ø8 te gjunjtë (si pikat e prerjes në fletë)
            var u = new P2(f.G, f.R).Unit; var nrm = u.Perp;
            void Tr(P2 q, double dia) => o.Add(dia, true, G(q, f.W0 + c), G(q, f.W1 - c));
            var (bA, bB) = fd.Slope(); double len = (bB - bA).Len;
            var distB = fd.Bars.First(b => b.Name == "shpërndarëse poshtë"); var distT = fd.Bars.First(b => b.Name == "shpërndarëse sipër");
            for (int i = 0; i < distB.Count && i * fd.SD <= len; i++) Tr(bA + (bB - bA).Unit * (i * fd.SD) + nrm * ((fd.DiaB + fd.DiaD) / 2), fd.DiaD);
            foreach (var path in new[] { fd.Bars.First(b => b.Name.StartsWith("sipër te gjuri i poshtëm")).Path, fd.Bars.First(b => b.Name.StartsWith("sipër te gjuri i sipërm")).Path })
            {
                double l = (path[1] - path[0]).Len;
                for (double s = 0; s <= l + 1e-6; s += distT.Spacing) Tr(path[0] + (path[1] - path[0]).Unit * s - nrm * ((fd.DiaT + fd.DiaD) / 2), fd.DiaD);
            }
            foreach (var q in new[] { new P2(0, -c - fd.DiaT - fd.DiaD / 2), StairDesignAccess.KneeHi(f, c) + new P2(0, c + fd.DiaB + fd.DiaD / 2) })
                foreach (double dx in new[] { 0.0, 40 }) Tr(q + new P2(dx, 0), fd.DiaD);
        }
        // pushimi tërthor, në të dy faqet
        for (int k = 0; k < sc.Landings.Count && k < sc.LandingBars.Count; k++)
        {
            var ld = sc.Landings[k]; var b = sc.LandingBars[k];
            var fd = sc.Flights.First(f => f.F.Lower.Id == ld.Id || f.F.Upper.Id == ld.Id); var f = fd.F;
            bool low = f.Lower.Id == ld.Id; double c = fd.Cover, s0 = low ? -ld.Depth : f.Lh, dir = 1;
            var perp = f.Dir.Perp; double w0 = ld.Outline.Min(q => (q - f.From).Dot(perp)) + c, w1 = ld.Outline.Max(q => (q - f.From).Dot(perp)) - c;
            for (int i = 0; i < b.Count / 2; i++)
                foreach (double z in new[] { ld.Z - ld.T + c + fd.DiaB + b.Dia / 2, ld.Z - c - fd.DiaT - b.Dia / 2 })
                {
                    var q = f.From + f.Dir * (s0 + c + dir * i * b.Spacing); double a = w0, e = w1;
                    if (ld.Skew)
                    {
                        // kontura e pjerrët ose me hark: shufra nis dhe mbaron te brinja, me mbulesë
                        var cut = new List<double>(); for (int j = 0; j < ld.Outline.Count; j++) if (Geo.Intersect(q + perp * (w0 - 1000), q + perp * (w1 + 1000), ld.Outline[j], ld.Outline[(j + 1) % ld.Outline.Count], out var x)) cut.Add((x - q).Dot(perp));
                        if (cut.Count < 2) continue; a = cut.Min() + c; e = cut.Max() - c; if (e - a < 200) continue;
                    }
                    o.Add(b.Dia, true, At(q + perp * a, z), At(q + perp * e, z));
                }
        }
    }

    // ================================================================= rampa

    static void Ramp(Set o, RampCase rc)
    {
        // te harku shufra ndjek kthesën: pika çdo ≈ 30 cm
        static List<P2> Fine(List<P2> path)
        {
            var res = new List<P2> { path[0] };
            for (int j = 1; j < path.Count; j++) { int n = Math.Max(1, (int)Math.Ceiling((path[j] - path[j - 1]).Len / 300)); for (int a = 1; a <= n; a++) res.Add(path[j - 1] + (path[j] - path[j - 1]) * ((double)a / n)); }
            return res;
        }
        double cEnd = 50, half = rc.B / 2;
        P3 G(double s, double w, double z) => At(rc.PlanAt(s, w), rc.ZBot + z);
        for (int i = 0; i < rc.Bars.Count; i++)
        {
            var b = rc.Bars[i];
            if (rc.CrossBars.Contains(i))
            {
                // t nga faqja e murit të majtë → w; lartësia pingul me pllakën
                P3 T(P2 q, P2 on, P2 u, double lay) { var x = on + u.Perp * (q.Y - lay); return G(x.X, half - q.X, x.Y); }
                if (rc.CrossRange.ContainsKey(i))
                {
                    double lay = b.Path.Max(q => q.Y); var ln = RampDesign.Layer(rc, rc.H - lay);
                    foreach (double t in rc.CrossPlaces(i, RampProfile.Length(ln))) { var (q, u) = RampProfile.Along(ln, t); o.Add(b.Dia, false, b.Path.Select(v => T(v, q, u, lay)).ToList()); }
                }
                else
                {
                    bool hi = b.Name.Contains("sipër");
                    foreach (double dz in new[] { rc.CoverTop + 40, rc.H - rc.CoverBot - 40 })
                    {
                        var ln = RampDesign.Layer(rc, dz); var (q, u) = RampProfile.Along(ln, hi ? RampProfile.Length(ln) - cEnd - 20 : cEnd + 20);
                        o.Add(b.Dia, false, b.Path.Select(v => G(q.X, half - v.X, q.Y)).ToList());
                    }
                }
            }
            else if (rc.ClipAt.TryGetValue(i, out double at))
            {
                foreach (double s0 in new[] { at - 175, at + 25 })
                    foreach (var w in Centred(b.Count / 2, 2 * half / Math.Max(1, b.Count / 2)))
                        o.Add(b.Dia, true, b.Path.Select(q => G(s0 + q.X, w, rc.Prof.Z(Math.Clamp(s0 + q.X, 0, rc.Lh)) - rc.H + q.Y)).ToList());
            }
            else if (b.Runs is { } runs) foreach (var x in runs) o.Add(b.Dia, false, Fine(x.Path).Select(q => G(q.X, x.W, q.Y)).ToList());
            else foreach (var w in Centred(b.Count, b.Spacing)) foreach (var run in new[] { rc.Arc is null ? b.Path : Fine(b.Path) }) o.Add(b.Dia, false, run.Select(q => G(q.X, w, q.Y)).ToList());
        }
    }

    // ================================================================= pishina

    static void Pool(Set o, PoolCase d, Urim r)
    {
        double z0 = d.ZBot - d.Hb, hx = d.Lx / 2, hy = d.Ly / 2;
        // ana k: x i prerjes matet nga faqja e ujit (brenda pozitive), a përgjatë murit
        P3 S(int k, double x, double a, double z) => At(k switch { 0 => d.PlanAt(-hx + x, a), 1 => d.PlanAt(hx - x, a), 2 => d.PlanAt(a, -hy + x), _ => d.PlanAt(a, hy - x) }, z0 + z);
        double HalfOf(int k) => k < 2 ? hy : hx;
        // vertikalet, U-të dhe diagonalet: rruga në prerje, e përsëritur përgjatë çdo muri
        void Along(PitBar b, double f, double cut)
        {
            var on = Enumerable.Range(0, 4).Where(k => d.On(b, d.T[k])).ToList(); double Ext(int k) => HalfOf(k) + f * (k < 2 ? d.T[2] + d.T[3] : d.T[0] + d.T[1]) / 2 - cut;
            foreach (int k in on)
            {
                double h = Ext(k); int n = Math.Max(1, (int)Math.Round(b.Count * h / on.Sum(Ext)));
                foreach (var a in Every(-h + 60, h - 60, n)) o.Add(b.Dia, false, b.Path.Select(q => S(k, q.X, a, q.Y)).ToList());
            }
        }
        int rows = (int)Math.Floor((d.H - 50 - 75) / d.SH + 1e-9) + 1;
        foreach (var b in d.Bars)
        {
            string n = b.Name; bool lng = n.EndsWith("të gjata");
            if (n.StartsWith("vertikale faqja e ujit") || n == "diagonale mur–fund") Along(b, 0, 0);
            else if (n.StartsWith("vertikale faqja e dheut")) Along(b, 1, d.CE);
            else if (n.StartsWith("U në majë të murit")) Along(b, 0.5, 0);
            else if (n == "U në skajin e fundit") Along(b, 1, -d.Proj);
            else if (n.StartsWith("horizontale"))
            {
                bool wat = n.StartsWith("horizontale uji");
                for (int i = 0; i < rows; i++)
                    foreach (int k in lng ? new[] { 2, 3 } : new[] { 0, 1 })
                    {
                        double x = wat ? d.XHW : d.XHE(d.T[k]), h = HalfOf(k), z = d.Hb + 75 + i * d.SH; var (e0, e1) = wat ? (-d.CW, -d.CW) : k < 2 ? (d.T[2] - d.CE, d.T[3] - d.CE) : (d.T[0] - d.CE, d.T[1] - d.CE);
                        o.Add(b.Dia, true, S(k, x, -h - e0, z), S(k, x, h + e1, z));
                    }
            }
            else if (n.StartsWith("U horizontale te qoshet"))
            {
                double leg = (b.Path[0] - b.Path[1]).Len;
                for (int i = 0; i < rows; i++)
                    for (int k = 0; k < 4; k++)
                        foreach (int sg in d.On(b, d.T[k]) ? new[] { -1, 1 } : Array.Empty<int>())
                        {
                            double e = sg * (HalfOf(k) + d.T[(k < 2 ? 2 : 0) + (sg > 0 ? 1 : 0)] - d.CE - d.DiaH), xe = d.XHE(d.T[k]), z = d.Hb + 75 + i * d.SH + d.DiaH;
                            o.Add(b.Dia, true, S(k, xe, e - sg * leg, z), S(k, xe, e, z), S(k, d.XHW, e, z), S(k, d.XHW, e - sg * leg, z));
                        }
            }
            else if (n == "diagonale te qoshet vertikale")
            {
                for (int i = 0; i < rows; i++)
                    foreach (int sx in new[] { -1, 1 })
                        foreach (int sy in new[] { -1, 1 })
                            o.Add(b.Dia, false, b.Path.Select(q => At(d.PlanAt(sx * (hx - q.X), sy * (hy - q.Y)), z0 + d.Hb + 75 + i * d.SH - d.DiaH)).ToList());
            }
            else if (n.StartsWith("2Ø12 në majë"))
            {
                foreach (int k in lng ? new[] { 2, 3 } : new[] { 0, 1 })
                    foreach (double x in new[] { d.XVW - 30, d.XVE(d.T[k]) + 30 })
                    {
                        double h = HalfOf(k) + Math.Min(d.T[k < 2 ? 2 : 0], d.T[k < 2 ? 3 : 1]) - d.CE, z = d.ZWallTop - 60 - 12;
                        o.Add(b.Dia, false, S(k, x, -h, z), S(k, x, h, z));
                    }
            }
            else if (n.EndsWith("copa e mesit")) continue;      // copat e skajeve vizatohen të vazhdueshme deri në anën tjetër
            else if (n.StartsWith("fundi"))
            {
                bool alongX = n.EndsWith("X"); double span = alongX ? hx : hy, sum = alongX ? d.T[2] + d.T[3] : d.T[0] + d.T[1], across = 2 * (alongX ? hy : hx) + sum + 2 * d.Proj, mid = (alongX ? d.T[3] - d.T[2] : d.T[1] - d.T[0]) / 2;
                P2 Mr(P2 q) => new(2 * span + (alongX ? d.T[1] - d.T[0] : d.T[3] - d.T[2]) - q.X, q.Y);
                // shufra e ndarë në copa vizatohet e vazhduar deri te skaji tjetër
                var path = !b.Note.Contains("copa") ? b.Path : b.Path.Count == 2 ? new List<P2> { b.Path[0], Mr(b.Path[0]) } : new List<P2> { b.Path[0], b.Path[1], Mr(b.Path[1]), Mr(b.Path[0]) };
                foreach (var w in Centred((int)Math.Floor((across - 100) / b.Spacing + 1e-9) + 1, b.Spacing))
                    o.Add(b.Dia, false, path.Select(q => At(alongX ? d.PlanAt(-hx + q.X, w + mid) : d.PlanAt(w + mid, -hy + q.X), z0 + q.Y)).ToList());
            }
            else if (n.StartsWith("kalorës"))
                foreach (var q in Grid(new Box(-hx + 200, -hy + 100, hx - 200, hy - 100), b.Count))
                    o.Add(b.Dia, true, b.Path.Select(v => At(d.PlanAt(q.X + v.X - 125, q.Y), z0 + d.ZBY + d.DiaBB / 2 + 6 + v.Y)).ToList());
        }
    }

    // ================================================================= travetat

    static void Joist(Set o, JoistPanel pn, VkProject p)
    {
        const double cov = 25, edge = 30; double z0 = pn.S.Z - pn.H, leg = pn.H - 2 * cov - 10; var r = pn.R; var bx = pn.Box;
        // betoni i katit rreth panelit: shufrat e brinjës që mbaron te një hapje ose te buza nuk vazhdojnë si ato të brinjës tip
        var solid = Vk.Core.Analysis.Concrete.Near(p, bx.Center, Math.Sqrt(bx.W * bx.W + bx.H * bx.H) / 2 + 6000, z0 + 1, z0 + pn.H - 1);
        double Out(P2 q, P2 u, double z, double most) { double k = 0; while (k < most && (solid.Has(q + u * (k + 25), z0 + z) || solid.Has(q + u * (k + 50), z0 + z))) k += 25; return Math.Min(k, most); }
        List<P2> Sides(P2 at, P2 w) => new[] { -pn.Bw / 2 + 25, 0, pn.Bw / 2 - 25 }.Select(s => at + w.Perp * s).ToList();
        // shufra brenda betonit: jashtë tij pritet dhe, sipër ose te trau i skajit, kthehet me këmbë
        List<P2>? Fit(List<P2> path, P2 at, P2 w, double len, bool hook0, bool hook1)
        {
            var l = path.ToList(); double z = l.GroupBy(q => Math.Round(q.Y)).Where(g => g.Count() > 1).Select(g => g.First().Y).DefaultIfEmpty(l[0].Y).First(); bool top = z > pn.H / 2;
            // brinja është në beton me gjithë gjerësinë: shufra e anës nuk hyn te hapja që e prek
            var sides = Sides(at, w); bool In(double x) => sides.All(q => solid.Has(q + w * x, z0 + z));
            // hapja që hyn te fusha e shkurton brinjën edhe para faqes
            double i0 = 0, i1 = len; while (i0 < len / 3 && !In(i0 + 10)) i0 += 25; while (i1 > len * 2 / 3 && !In(i1 - 10)) i1 -= 25; if (i0 >= len / 3) i0 = 0; if (i1 <= len * 2 / 3) i1 = len;
            double a = l.Min(q => q.X), b = l.Max(q => q.X), lo = i0 > 0 ? Math.Max(a, i0) : a < 0 ? -sides.Min(q => Out(q, w * -1, z, -a)) : a, hi = i1 < len ? Math.Min(b, i1) : b > len ? len + sides.Min(q => Out(q + w * len, w, z, b - len)) : b;
            if (a < 0 && lo > a + 1) lo = Math.Min(lo + edge, len); if (b > len && hi < b - 1) hi = Math.Max(hi - edge, 0); if (hi - lo < 100) return null;
            // këmba mbetet në beton edhe kur skaji bie te soleta fqinje më e hollë
            double Leg(double x) { double k = leg; int sg = top ? -1 : 1; while (k > 50 && !sides.All(q => solid.Has(q + w * x, z0 + z + sg * (k + 20)))) k -= 10; return sg * k; }
            bool cut0 = lo > a + 1, cut1 = hi < b - 1; l = l.Select(q => new P2(Math.Clamp(q.X, lo, hi), q.Y)).ToList(); bool back = l[0].X > l[^1].X;
            if (cut0 && (top || hook0) && l.Count(q => q.X < lo + 1) == 1) l.Insert(back ? l.Count : 0, new P2(lo, z + Leg(lo)));
            if (cut1 && (top || hook1) && l.Count(q => q.X > hi - 1) == 1) l.Insert(back ? 0 : l.Count, new P2(hi, z + Leg(hi)));
            return l;
        }
        foreach (var dr in pn.Dirs)
        {
            var w = dr.W; var n = w.Perp;
            double half = Math.Abs(w.X) * bx.W / 2 + Math.Abs(w.Y) * bx.H / 2, wide = Math.Abs(n.X) * bx.W / 2 + Math.Abs(n.Y) * bx.H / 2;
            // brinjët si në plan: blloqet të qendërzuara, brinja në mes të tyre
            int nb = Math.Max(0, (int)Math.Floor((2 * wide - pn.Bw) / pn.I + 1e-9));
            var bars = JoistDesign.RibBars(r, pn, dr, cov);
            var (sb, sh) = JoistDesign.StirrupBox(pn.Bw, pn, cov);
            // panel jo-drejtkëndësh: çdo brinjë nga faqja në faqe, në vendin e saj mes blloqeve
            var ribs = pn.Area is not null ? pn.Lines[pn.Dirs.IndexOf(dr)].Select(l => (O: l.A, L: l.Ln, F0: l.Ends[0] == JoistEnd.Free, F1: l.Ends[1] == JoistEnd.Free)) : Centred(nb + 1, pn.I).Select(off => (O: bx.Center + n * off - w * half, L: 2 * half, F0: dr.Ends[0] == JoistEnd.Free, F1: dr.Ends[1] == JoistEnd.Free));
            foreach (var (from, len, free0, free1) in ribs)
            {
                // brinja që bie mbi buzën e hapjes derdhet ngjitur me të, brenda soletës
                var at = from; var along = Enumerable.Range(1, Math.Max(1, (int)(len / 150) - 1)).Select(i => i * len / Math.Max(2, (int)(len / 150))).ToList(); bool Side(double t) => along.All(x => solid.Has(from + w * x + n * t, z0 + pn.H / 2));
                foreach (int sg in new[] { 1, -1 }) if (!Side(-sg * pn.Bw / 2)) for (double t = 5; t <= pn.Bw; t += 5) if (Side(sg * (t - pn.Bw / 2)) && Side(sg * (t + pn.Bw / 2)) && Side(sg * t)) { at = from + n * (sg * t); break; }
                double shift = len - dr.Ln;
                P3 Q(double x, double side, double z) => At(at + w * (x > dr.Ln / 2 ? x + shift : x) + n * side, z0 + z);
                foreach (var (_, _, cnt, dia, path, end) in bars)
                {
                    // shufra mbi një mbështetje matet nga ajo; ajo e poshtme shkon nga faqja në faqe
                    if (Fit(path.Select(q => new P2(end == 1 || end < 0 && q.X > dr.Ln / 2 ? q.X + shift : q.X, q.Y)).ToList(), at, w, len, !free0, !free1) is not { } own) continue;
                    foreach (var side in Every(-pn.Bw / 2 + cov + dr.StDia + dia / 2.0, pn.Bw / 2 - cov - dr.StDia - dia / 2.0, cnt)) o.Add(dia, false, own.Select(q => At(at + w * q.X + n * side, z0 + q.Y)).ToList());
                }
                if (r.JoistPrecast && dr.NBase > 0)
                    foreach (var side in Every(-pn.Bw / 2 + cov, pn.Bw / 2 - cov, dr.NBase)) o.Add(dr.DiaBase, false, Q(0, side, cov + dr.DiaBase / 2.0), Q(dr.Ln, side, cov + dr.DiaBase / 2.0));
                var mid = Sides(at, w);
                if (dr.StDia > 0)
                    foreach (var x in dr.StX.Where(x => len >= dr.Ln - 1 || (x <= dr.Ln / 2 ? x <= len / 2 : x + shift > len / 2)).Where(x => mid.All(q => solid.Has(q + w * (x > dr.Ln / 2 ? x + shift : x), z0 + pn.H / 2))))
                        o.Add(dr.StDia, true, new[] { Q(x, -sb / 2, cov), Q(x, sb / 2, cov), Q(x, sb / 2, cov + sh), Q(x, -sb / 2, cov + sh) }, true);
            }
            // brezi në majën e konsolës: 3Ø12 poshtë + 3Ø12 sipër, stafa Ø8/20
            if (dr.Tip >= 0 && !r.JoistPrecast && r.JoistTipBand > 0 && pn.Area is null)
            {
                double tb = r.JoistTipBand; var (tw, th) = JoistDesign.StirrupBox(tb, pn, cov);
                var c = bx.Center + w * ((dr.Tip == 0 ? -1 : 1) * (half - tb / 2));
                P3 T(double side, double t, double z) => At(c + w * side + n * t, z0 + z);
                foreach (var z in new[] { cov + 14.0, pn.H - cov - 14 })
                    foreach (var side in Every(-tw / 2 + 14, tw / 2 - 14, 3)) o.Add(12, false, T(side, -wide + cov, z), T(side, wide - cov, z));
                foreach (var t in Centred((int)Math.Floor((dr.Across - 100) / 200) + 1, 200))
                    o.Add(8, true, new[] { T(-tw / 2, t, cov), T(tw / 2, t, cov), T(tw / 2, t, cov + th), T(-tw / 2, t, cov + th) }, true);
            }
            // brinjët shpërndarëse
            if (dr.DistRibs > 0 && (pn.Area is null || pn.Whole))
            {
                double wd = r.JoistPrecast ? r.JoistRib : r.JoistDistWidth, piece = (2 * half - 2 * r.JoistRib - dr.DistRibs * wd) / (dr.DistRibs + 1);
                var (db, dh) = JoistDesign.StirrupBox(wd, pn, cov);
                for (int i = 1; i <= dr.DistRibs; i++)
                {
                    var c = bx.Center + w * (-half + r.JoistRib + i * piece + (i - 0.5) * wd);
                    P3 D(double side, double t, double z) => At(c + w * side + n * t, z0 + z);
                    double e0 = Out(c - n * wide, n * -1, cov + 14, 250), e1 = Out(c + n * wide, n, cov + 14, 250); e0 = wide + (e0 < 250 ? e0 - edge : e0); e1 = wide + (e1 < 250 ? e1 - edge : e1);
                    // kanali që bie mbi brinjën shpërndarëse e ndan atë në dy pjesë
                    bool Solid(double t) => !pn.Whole || new[] { -wd / 2 + 10, 0, wd / 2 - 10 }.All(s => solid.Has(c + w * s + n * t, z0 + pn.H / 2));
                    var parts = new List<(double A, double B)>(); double from = -e0;
                    for (double t = -wide + 25; t <= wide - 25 && pn.Whole; t += 25) if (!Solid(t)) { if (t - 25 - edge - from > 300) parts.Add((from, t - 25 - edge)); while (t <= wide - 25 && !Solid(t)) t += 25; from = t + edge; }
                    if (e1 - from > 300) parts.Add((from, e1));
                    foreach (var (z, cnt) in new[] { (cov + 14.0, 2), (pn.H - cov - 14, r.JoistPrecast ? 1 : 2) })
                        foreach (var side in Every(-db / 2 + 14, db / 2 - 14, cnt)) foreach (var (pa, pb) in parts) o.Add(12, false, D(side, pa, z), D(side, pb, z));
                    if (r.JoistPrecast || dr.StDia == 0) continue;
                    foreach (var t in Centred((int)Math.Floor((dr.Across - 100) / r.JoistStirrupSpacing) + 1, r.JoistStirrupSpacing).Where(Solid))
                        o.Add(dr.StDia, true, new[] { D(-db / 2, t, cov), D(db / 2, t, cov), D(db / 2, t, cov + dh), D(-db / 2, t, cov + dh) }, true);
                }
            }
        }
        // kanalet: brinja tërthore në buzë të hapjes
        foreach (var h in pn.Heads)
        {
            var n = h.U.Perp; var (hb, hh) = JoistDesign.StirrupBox(h.Wd, pn, cov); var bar = JoistDesign.HeadBar(pn, h, cov);
            P3 H(double side, double x, double z) => At(h.At(h.A + x) + h.U * side, z0 + z);
            foreach (bool up in new[] { false, true })
                foreach (var side in Every(-hb / 2 + 14, hb / 2 - 14, 2)) o.Add(up ? 12 : h.Dia, false, bar.Select(q => H(up ? side - Math.Sign(side) * (h.Dia + 2) : side, q.X, up ? pn.H - cov - 14 - q.Y : cov + 14 + q.Y)).ToList());
            foreach (var t in Centred(JoistDesign.HeadStirrups(h), h.StS))
                o.Add(h.StDia, true, new[] { H(-hb / 2, h.Ln / 2 + t, cov), H(hb / 2, h.Ln / 2 + t, cov), H(hb / 2, h.Ln / 2 + t, cov + hh), H(-hb / 2, h.Ln / 2 + t, cov + hh) }, true);
        }
        // konsolat e cepave: shufrat sipër te çdo brinjë e zonës
        foreach (var dr in pn.Zones)
        {
            var w = dr.W; var n = w.Perp;
            foreach (var (tip, root) in dr.ZoneRibs)
            {
                var o0 = dr.Tip == 0 ? tip : root; double shift = (root - tip).Len - dr.Ln;
                foreach (var (_, _, cnt, dia, path, _) in JoistDesign.RibBars(r, pn, dr, cov))
                {
                    if (Fit(path.Select(q => new P2(q.X > dr.Ln / 2 ? q.X + shift : q.X, q.Y)).ToList(), o0, w, (root - tip).Len, true, true) is not { } own) continue;
                    foreach (var side in Every(-pn.Bw / 2 + cov + dr.StDia + dia / 2.0, pn.Bw / 2 - cov - dr.StDia - dia / 2.0, cnt)) o.Add(dia, false, own.Select(q => At(o0 + w * q.X + n * side, z0 + q.Y)).ToList());
                }
            }
        }
        // rrjeta e shtresës: hyn 20 cm në trarë
        double zm = pn.H - cov - pn.MeshDia / 2.0;
        foreach (bool x in new[] { true, false })
        {
            double len = (x ? bx.W : bx.H) / 2 + 200, across = x ? bx.H : bx.W;
            foreach (var t in Centred((int)Math.Floor(across / pn.MeshS) + 1, pn.MeshS))
            {
                P2 At2(double s) => bx.Center + (x ? new P2(s, t) : new P2(t, s));
                // paneli me hapje ose me formë të lirë: çdo pjesë e vijës më vete
                var runs = new List<(double A, double B)>();
                if (pn.Area is null && Enumerable.Range(0, (int)((2 * len - 400) / 50) + 1).All(i => solid.Has(At2(-len + 200 + i * 50.0), z0 + zm))) runs.Add((-len + 200, len - 200));
                else
                {
                    double from = double.NaN; int cells = (int)(2 * len / 50);
                    for (int i = 0; i <= cells + 1; i++)
                    {
                        bool hit = i <= cells && At2(-len + i * 50.0) is var q0 && (pn.Area?.Contains(q0) ?? Math.Abs(-len + i * 50.0) <= len - 200) && solid.Has(q0, z0 + zm);
                        if (hit && double.IsNaN(from)) from = -len + i * 50.0; else if (!hit && !double.IsNaN(from)) { double last = -len + (i - 1) * 50.0; if (last - from >= 150) runs.Add((from, last)); from = double.NaN; }
                    }
                }
                var dir = x ? new P2(1, 0) : new P2(0, 1);
                foreach (var (sa, sb) in runs)
                {
                    double a = Out(At2(sa), dir * -1, zm, 200), b = Out(At2(sb), dir, zm, 200), z = z0 + zm - (x ? 0 : pn.MeshDia);
                    a = sa - a + (a < 199 ? edge : 0); b = sb + b - (b < 199 ? edge : 0); o.Add(pn.MeshDia, true, At(At2(a), z), At(At2(b), z));
                }
            }
        }
    }
}
