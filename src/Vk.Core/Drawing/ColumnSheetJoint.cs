using Vk.Core.Analysis;

namespace Vk.Core.Drawing;

public static partial class ColumnSheet
{
    // ================================================================== detajet e nyjeve kolonë–soletë

    /// <summary>Shkalla e detajeve të nyjeve; 50 kur 1:25 nuk nxë në vendin e lirë të fletës.</summary>
    public const int JointScale = 25;

    internal enum JointKind { Base, Mid, Top }

    /// <summary>Një shufër e vizatuar në detaj: pikat (h përgjatë pamjes, z − kuota e nyjës), Ø, pozicioni, sasia në faqe.</summary>
    internal sealed record JBar(List<P2> Pts, double Dia, int Nr, int N, int Side, bool Upper);

    /// <summary>
    /// Gjeometria e një nyjeje: kati poshtë (null te këmba në themel) dhe sipër (null te maja), dritarja e detajit
    /// [ZA, ZB], brezi i soletës/themelit [B0, B1], shufrat më të jashtme në secilën anë, stafat dhe zonat e tyre.
    /// </summary>
    internal sealed record JGeom(JointKind Kind, Storey? Lo, Storey? Up, bool V, double Z, double ZA, double ZB, double B0, double B1,
                                 double Ext, List<JBar> Bars, List<(double Z, double H0, double H1, double Dia)> Hoops,
                                 List<(double Z0, double Z1, double S, double Dia)> Zones, double LapEnd, string Place)
    {
        /// <summary>Tipi: gjeometria e betonit dhe e shufrave, Ø dhe hapat e stafave (jo gjatësitë e zonave).</summary>
        public string Sig { get; init; } = "";
        /// <summary>Gjatësitë e zonave të stafave: kuotohen në detaj vetëm kur janë të njëjta në të gjitha nyjet e tipit.</summary>
        public string ZoneSig { get; init; } = "";
        /// <summary>Kolona niset mbi tra transferues, jo mbi themel.</summary>
        public bool OnBeam { get; init; }
    }

    static double Ax(P3 l, bool v) => v ? l.Y : l.X;
    static double Ax(P2 l, bool v) => v ? l.Y : l.X;
    static (double Lo, double Hi) SecExt(Storey t, bool v) => (t.Sec.Outline.Min(q => Ax(q, v)), t.Sec.Outline.Max(q => Ax(q, v)));

    /// <summary>Çdo shufër gjatësore e katit në koordinatat lokale të kolonës.</summary>
    static IEnumerable<(RebarSet B, List<P3> L)> BarsOf(ColumnStack s, Storey t) =>
        t.Long.SelectMany(b => Enumerable.Range(0, b.Count).Select(j => (b, b.Curve.Select(q => s.Local(q + b.Offset(j))).ToList())));

    /// <summary>Pozicioni i shufrës përgjatë pamjes në kuotën z (segmenti vertikal që e përmban).</summary>
    static double AtZ(List<P3> l, double z, bool v)
    {
        for (int i = 0; i + 1 < l.Count; i++)
        {
            var a = l[i]; var b = l[i + 1];
            if (Math.Abs(b.Z - a.Z) < 1) continue;
            if (z >= Math.Min(a.Z, b.Z) - 1 && z <= Math.Max(a.Z, b.Z) + 1)
                return Ax(a, v) + (Ax(b, v) - Ax(a, v)) * Math.Clamp((z - a.Z) / (b.Z - a.Z), 0, 1);
        }
        return Ax(l.MinBy(q => Math.Abs(q.Z - z))!, v);
    }

    /// <summary>Pjesa e polilinjës brenda z0 ≤ z ≤ z1.</summary>
    static List<P3> ClipZ(List<P3> l, double z0, double z1)
    {
        var res = new List<P3>();
        void Put(P3 p) { if (res.Count == 0 || (res[^1] - p).Len > 0.5) res.Add(p); }
        for (int i = 0; i + 1 < l.Count; i++)
        {
            var a = l[i]; var b = l[i + 1];
            if (Math.Abs(b.Z - a.Z) < 1e-6)
            {
                if (a.Z >= z0 - 1e-6 && a.Z <= z1 + 1e-6) { Put(a); Put(b); }
                continue;
            }
            double t0 = (z0 - a.Z) / (b.Z - a.Z), t1 = (z1 - a.Z) / (b.Z - a.Z);
            double lo = Math.Max(0, Math.Min(t0, t1)), hi = Math.Min(1, Math.Max(t0, t1));
            if (lo <= hi) { Put(a + (b - a) * lo); Put(a + (b - a) * hi); }
        }
        return res;
    }

    static bool Bends(List<P3> l, bool v) => l.Count > 1 && l.Max(q => Ax(q, v)) - l.Min(q => Ax(q, v)) >= 5;

    /// <summary>Shufrat më të jashtme të katit në secilën anë të pamjes, në kuotën zr.</summary>
    static List<(RebarSet B, List<P3> L, int Side)> Outer(ColumnStack s, Storey t, bool v, double zr)
    {
        var all = BarsOf(s, t).Select(x => (x.B, x.L, H: AtZ(x.L, zr, v))).ToList();
        if (all.Count == 0) return new();
        double mn = all.Min(x => x.H), mx = all.Max(x => x.H);
        var res = all.Where(x => x.H <= mn + 5).Select(x => (x.B, x.L, -1)).ToList();
        if (mx - mn > 10) res.AddRange(all.Where(x => x.H >= mx - 5).Select(x => (x.B, x.L, 1)));
        return res;
    }

    /// <summary>
    /// Nyjet e kolonës që marrin detaj: këmba në themel, çdo nyje kati (soleta ndërmjet dy kateve) dhe maja. Vetëm për
    /// kolonat vertikale me shufra kat për kat, pa kapitel dhe pa profil çeliku.
    /// </summary>
    internal static List<JGeom> Joints(ColumnGroup g, bool alongV)
    {
        var s = g.Rep;
        var res = new List<JGeom>();
        if (s.Inclined || s.Storeys.Any(t => t.Capital is not null || t.Sec.Steel is not null || t.Sec.Holes.Count > 0
                                             || t.Long.Count == 0 || t.Long.Any(x => x.Group > 0 || x.Curve.Count < 2)
                                             || t.Stirrups.Any(x => x.IsSpiral)))
            return res;
        var sts = s.Storeys;
        if (s.FoundTop - s.FoundBot >= 100 && Math.Abs(sts[0].Z0 - s.FoundTop) < 5)
            Add(Prepare(g, JointKind.Base, null, sts[0], alongV));
        for (int i = 0; i + 1 < sts.Count; i++)
            if (sts[i].SlabDepth >= 100) Add(Prepare(g, JointKind.Mid, sts[i], sts[i + 1], alongV));
        if (sts[^1].SlabDepth >= 100) Add(Prepare(g, JointKind.Top, sts[^1], null, alongV));
        return res;
        void Add(JGeom? j) { if (j is not null) res.Add(j); }
    }

    static JGeom? Prepare(ColumnGroup g, JointKind kind, Storey? lo, Storey? up, bool def)
    {
        var s = g.Rep;
        double Z = kind == JointKind.Base ? s.FoundTop : lo!.Z1;
        double b0 = kind == JointKind.Base ? s.FoundBot : Z - lo!.SlabDepth, b1 = Z;
        var main = kind == JointKind.Base ? up! : lo!;

        // dritarja: nën soletë (me fillimin e kthesës), mbi soletë deri pak mbi fundin e mbivendosjes
        double zA, zB;
        if (kind == JointKind.Base) { zA = b0; zB = Z + 600; }
        else
        {
            zA = b0 - (kind == JointKind.Top ? 400 : 100);
            foreach (var x in BarsOf(s, lo!))
                for (int i = 1; i + 1 < x.L.Count; i++)
                    if (x.L[i].Z > Z - 2500 && x.L[i].Z < zA + 100) zA = Math.Min(zA, x.L[i].Z - 150);
            zA = Math.Max(zA, lo!.Z0 + 50);
            zB = kind == JointKind.Top ? Z
                : Math.Min(up!.Z1 - 100, BarsOf(s, lo).Max(x => x.L.Max(q => q.Z)) + 60);
        }
        if (zB - zA < 200) return null;
        double zRef(Storey t) => t == lo ? zA + 1 : Math.Min(t.Z0 + 100, zB - 1);

        // drejtimi i pamjes: ai ku duket ndryshimi i prerjes, ose ku kthesat/këmbët e shufrave më të jashtme duken të gjitha
        int Score(bool v)
        {
            int sc = 0;
            if (lo is not null && up is not null)
            {
                var a = SecExt(lo, v); var b = SecExt(up, v);
                if (Math.Abs(a.Lo - b.Lo) > 5 || Math.Abs(a.Hi - b.Hi) > 5) sc += 1000;
            }
            var outer = Outer(s, main, v, zRef(main));
            int ok = outer.Count(o => Bends(ClipZ(o.L, zA, zB), v));
            return sc + (outer.Count > 0 && ok == outer.Count ? 100 : 0) + ok - (outer.Count - ok);
        }
        int s0 = Score(def), s1 = Score(!def);
        bool V = s1 > s0 ? !def : def;

        var bars = new List<JBar>();
        foreach (var t in new[] { lo, up })
        {
            if (t is null || (kind == JointKind.Base && t == lo)) continue;
            var outer = Outer(s, t, V, zRef(t));
            foreach (var side in new[] { -1, 1 })
            {
                var cand = outer.Where(o => o.Side == side).ToList();
                if (cand.Count == 0) continue;
                var pick = cand.OrderByDescending(o => Bends(ClipZ(o.L, zA, zB), V)).First();
                var cl = ClipZ(pick.L, zA, zB);
                if (cl.Count < 2) continue;
                int nr = g.PosOf.GetValueOrDefault(pick.B);
                // sasia: shufrat e kësaj faqeje (ato që bien njëra pas tjetrës në pamje)
                int n = cand.Count;
                bars.Add(new JBar(cl.Select(q => new P2(Ax(q, V), q.Z - Z)).ToList(), pick.B.Dia, nr, n, side, t == up && kind != JointKind.Base));
            }
        }
        if (bars.Count == 0) return null;

        // shtrirja e soletës / themelit përtej faqeve: 100 mm, ose këmbët + 100 mm
        var faces = new List<double>();
        foreach (var t in new[] { lo, up }) if (t is not null) { var e = SecExt(t, V); faces.Add(e.Lo); faces.Add(e.Hi); }
        double ext = 100;
        foreach (var b in bars)
        {
            ext = Math.Max(ext, faces.Min() - b.Pts.Min(q => q.X) + 100);
            ext = Math.Max(ext, b.Pts.Max(q => q.X) - faces.Max() + 100);
        }

        // stafat në dritare
        var hoops = new List<(double, double, double, double)>();
        var seen = new HashSet<long>();
        foreach (var t in new[] { lo, up })
        {
            if (t is null) continue;
            foreach (var set in t.Stirrups)
            {
                if (set.Curve.Count == 0) continue;
                var loc = set.Curve.Select(q => s.Local(q)).ToList();
                double h0 = loc.Min(q => Ax(q, V)), h1 = loc.Max(q => Ax(q, V)), zb = set.Curve.Min(q => q.Z);
                for (int j = 0; j < set.Count; j++)
                {
                    double z = zb + set.Offset(j).Z;
                    if (z <= zA + 5 || z >= zB - 5 || !seen.Add((long)Math.Round(z / 5))) continue;
                    hoops.Add((z, h0, h1, set.Dia));
                }
            }
        }
        hoops.Sort((a, b) => a.Item1.CompareTo(b.Item1));

        // zonat e stafave (kufijtë si në pamje: në 10 mm të plota)
        var zones = new List<(double, double, double, double)>();
        foreach (var t in new[] { lo, up })
        {
            if (t is null) continue;
            var zz = Columns.StirrupZones(t);
            var bnd = new List<double> { t.Z0 };
            for (int j = 1; j < zz.Count; j++) bnd.Add(t.Z0 + Num.Round((zz[j - 1].Z1 + zz[j].Z0) / 2 - t.Z0, 10));
            bnd.Add(t.Z1);
            for (int j = 0; j < zz.Count && j + 1 < bnd.Count; j++)
                if (bnd[j + 1] > zA && bnd[j] < zB) zones.Add((bnd[j], bnd[j + 1], zz[j].S, zz[j].Dia));
        }

        double lapEnd = kind == JointKind.Mid ? BarsOf(s, lo!).Max(x => x.L.Max(q => q.Z)) : Z;
        string place = kind == JointKind.Base ? up!.BaseName : lo!.TopName;
        var gm = new JGeom(kind, lo, up, V, Z, zA, zB, b0, b1, ext, bars, hoops, zones, lapEnd, place);
        string R(double x) => Math.Round(x / 5).ToString();
        var sig = $"{kind}|{V}|{lo?.Sec.Key}|{up?.Sec.Key}|{R(zA - Z)}|{R(zB - Z)}|{R(b0 - Z)}|{R(ext)}|" +
                  string.Join(";", bars.Select(b => $"{b.Dia}x{b.N}{(b.Upper ? "u" : "")}:" + string.Join(",", b.Pts.Select(q => $"{R(q.X)}/{R(q.Y)}")))) + "|" +
                  string.Join(",", zones.Select(q => $"{q.Item3}/{q.Item4}")) + "|" + R(lapEnd - Z);
        var zsig = string.Join(",", zones.Select(q => $"{R(q.Item1 - Z)}-{R(q.Item2 - Z)}"));
        return gm with { Sig = sig, ZoneSig = zsig, OnBeam = kind == JointKind.Base && s.OnTransferBeam };
    }

    /// <summary>Vija e ndërprerjes horizontale (zigzag) në prerjen e kolonës.</summary>
    static void HBreak(Drawing d, P2 a, P2 b)
    {
        var m = (a + b) / 2;
        if (Math.Abs(b.X - a.X) < 3) { d.L(a, b, Layers.Thin); return; }
        d.Add(new PLine(new[] { a, new P2(m.X - 0.8, a.Y), new P2(m.X - 0.3, a.Y + 0.8), new P2(m.X + 0.3, a.Y - 0.8), new P2(m.X + 0.8, a.Y), b }, false, Layers.Thin));
    }

    static string Places(IEnumerable<string> names)
    {
        var l = names.Where(n => n.Length > 0).Distinct().ToList();
        return l.Count <= 2 ? string.Join(", ", l) : $"{l[0]} ÷ {l[^1]}";
    }

    /// <summary>
    /// DETAJI I NYJËS (praktika shqiptare, Objekti D): kolona poshtë dhe sipër soletës, shufrat e katit poshtë me kthesën
    /// 1:6 dhe mbivendosjen l0 mbi soletë, shufrat e katit sipër që fillojnë mbi soletë, stafat në nyje dhe zonat e tyre.
    /// Maja: kthimi 90° në soletën e fundit. Këmba: shufrat me këmbë në themel. Etiketat "(nr) nØd" me pozicionet e tabelës.
    /// </summary>
    internal static Drawing JointDetail(JGeom G, string name, List<JGeom> same, int ds)
    {
        var main = (G.Kind == JointKind.Base ? G.Up : G.Lo)!;
        var dr = new Drawing("nyja") { Tag = $"kolonë:{main.Col.Id}@{ds}" };
        double k = 1.0 / ds;
        double X(double h) => h * k;
        double Y(double z) => (z - G.Z) * k;
        var eLo = G.Lo is not null && G.Kind != JointKind.Base ? SecExt(G.Lo, G.V) : ((double, double)?)null;
        var eUp = G.Up is not null ? SecExt(G.Up, G.V) : ((double, double)?)null;
        if (G.Kind == JointKind.Base) eLo = null;
        double fMin = new[] { eLo?.Item1, eUp?.Item1 }.Where(x => x is not null).Min()!.Value;
        double fMax = new[] { eLo?.Item2, eUp?.Item2 }.Where(x => x is not null).Max()!.Value;
        double xL = X(fMin - G.Ext), xR = X(fMax + G.Ext);
        double yA = Y(G.ZA), yB = Y(G.ZB), y0 = Y(G.B0), y1 = Y(G.B1);

        // ---- betoni: brezi i soletës/themelit (pa vija ndarëse brenda kolonës), faqet e kolonës, ndërprerjet
        var band = new[] { new P2(xL, y0), new P2(xR, y0), new P2(xR, y1), new P2(xL, y1) };
        dr.Add(new Hatch(band, Layers.ConcreteFill));
        if (eLo is { } a0) { dr.L(new P2(xL, y0), new P2(X(a0.Item1), y0), Layers.Concrete); dr.L(new P2(X(a0.Item2), y0), new P2(xR, y0), Layers.Concrete); }
        else dr.L(new P2(xL, y0), new P2(xR, y0), Layers.Concrete);
        if (eUp is { } b0 && G.Kind != JointKind.Top) { dr.L(new P2(xL, y1), new P2(X(b0.Item1), y1), Layers.Concrete); dr.L(new P2(X(b0.Item2), y1), new P2(xR, y1), Layers.Concrete); }
        else dr.L(new P2(xL, y1), new P2(xR, y1), Layers.Concrete);
        Break(dr, new P2(xL, y0), new P2(xL, y1));
        Break(dr, new P2(xR, y0), new P2(xR, y1));
        if (eLo is { } a1 && yA < y0 - 0.5)
        {
            dr.L(new P2(X(a1.Item1), yA), new P2(X(a1.Item1), y0), Layers.Concrete);
            dr.L(new P2(X(a1.Item2), yA), new P2(X(a1.Item2), y0), Layers.Concrete);
            HBreak(dr, new P2(X(a1.Item1) - 1, yA), new P2(X(a1.Item2) + 1, yA));
        }
        if (eUp is { } b1 && G.Kind != JointKind.Top && yB > y1 + 0.5)
        {
            dr.L(new P2(X(b1.Item1), y1), new P2(X(b1.Item1), yB), Layers.Concrete);
            dr.L(new P2(X(b1.Item2), y1), new P2(X(b1.Item2), yB), Layers.Concrete);
            HBreak(dr, new P2(X(b1.Item1) - 1, yB), new P2(X(b1.Item2) + 1, yB));
        }

        // ---- stafat
        foreach (var (z, h0, h1, _) in G.Hoops) dr.L(new P2(X(h0), Y(z)), new P2(X(h1), Y(z)), Layers.Stirrup);

        // ---- shufrat: kur shufra e katit poshtë (pas kthesës) dhe ajo e katit sipër bien njëra mbi tjetrën në letër,
        // kthesa zmadhohet sa të duken të dyja (≥ 0.9 mm)
        var draw = new Dictionary<JBar, List<P2>>(ReferenceEqualityComparer.Instance);
        foreach (var b in G.Bars) draw[b] = b.Pts.Select(q => new P2(X(q.X), q.Y * k)).ToList();
        if (G.Kind == JointKind.Mid)
            foreach (var side in new[] { -1, 1 })
            {
                var lb = G.Bars.FirstOrDefault(b => !b.Upper && b.Side == side);
                var ub = G.Bars.FirstOrDefault(b => b.Upper && b.Side == side);
                if (lb is null || ub is null) continue;
                var lp = draw[lb];
                double hBot = lp[0].X, hTop = lp[^1].X, hUp = draw[ub][0].X;
                double gap = side * (hUp - hTop);
                if (gap >= 0.9) continue;
                double want = hUp - side * 0.9;
                draw[lb] = lp.Select(q =>
                {
                    double t = Math.Abs(hTop - hBot) > 0.05 ? Math.Clamp((q.X - hBot) / (hTop - hBot), 0, 1) : (q.Y >= y0 ? 1 : 0);
                    return new P2(hBot + (want - hBot) * t, q.Y);
                }).ToList();
            }
        foreach (var b in G.Bars) dr.Add(new PLine(draw[b], false, Layers.Bar));

        // kthesa 1:6 (shufrat e katit poshtë në nyjen e katit)
        if (G.Kind == JointKind.Mid)
        {
            var lb = G.Bars.Where(b => !b.Upper).OrderByDescending(b => b.Side).FirstOrDefault();
            if (lb is not null)
            {
                var p = draw[lb];
                for (int i = 0; i + 1 < p.Count; i++)
                    if (Math.Abs(p[i + 1].X - p[i].X) > 0.3 && Math.Abs(p[i + 1].Y - p[i].Y) > 0.3)
                    {
                        var m = (p[i] + p[i + 1]) / 2;
                        // ndërmjet dy stafave, sa më afër mesit të kthesës
                        var ties = G.Hoops.Select(h => Y(h.Z)).ToList();
                        double ym = Enumerable.Range(0, 17).Select(j => m.Y + (j + 1) / 2 * (j % 2 == 0 ? -0.25 : 0.25)).OrderByDescending(q => Math.Min(1.2, ties.Select(t => Math.Abs(t - q)).DefaultIfEmpty(9).Min())).ThenBy(q => Math.Abs(q - m.Y)).First();
                        dr.T(new P2(m.X - lb.Side * 1.4, ym), 1.6, "1:6", Layers.Text, lb.Side > 0 ? HA.Right : HA.Left, VA.Middle);
                        break;
                    }
            }
        }

        // ---- kuotat majtas: brezi (soleta / themeli) dhe mbivendosja l0 mbi soletë
        double xD = xL - 2.6;
        dr.Add(new Dim(new P2(xD, y0), new P2(xD, y1), 0, ds, Layers.Dim));
        if (G.Kind == JointKind.Mid && G.LapEnd > G.Z + 50)
            dr.Add(new Dim(new P2(xD, y1), new P2(xD, Y(G.LapEnd)), 0, ds, Layers.Dim, $"l0={Num.Cm(G.LapEnd - G.Z)}"));
        // maja: kthimi 90° mbi soletë; këmba: gjatësia e këmbës nën themel
        if (G.Kind != JointKind.Mid)
        {
            var rb = G.Bars.Where(b => b.Side > 0).Concat(G.Bars).First();
            var p = draw[rb];
            var horiz = Enumerable.Range(0, p.Count - 1).Where(i => Math.Abs(p[i + 1].Y - p[i].Y) < 0.05 && Math.Abs(p[i + 1].X - p[i].X) > 1).ToList();
            if (horiz.Count > 0)
            {
                int i = horiz[0];
                double xa = Math.Min(p[i].X, p[i + 1].X), xb = Math.Max(p[i].X, p[i + 1].X);
                double len = rb.Pts[i + 1].X - rb.Pts[i].X;
                if (G.Kind == JointKind.Top)
                    dr.Add(new Dim(new P2(xa, y1), new P2(xb, y1), 2.2, ds, Layers.Dim, Num.Cm(Math.Abs(len))));
                else
                    dr.Add(new Dim(new P2(xb, y0), new P2(xa, y0), 2.2, ds, Layers.Dim, Num.Cm(Math.Abs(len))));
            }
        }

        // ---- djathtas: zinxhiri i zonave të stafave (vetëm zonat e plota në dritare) + "StØ8/10" i rrotulluar
        double xZ = xR + 2.4;
        bool sameZones = same.All(o => o.ZoneSig == G.ZoneSig);
        foreach (var (z0, z1, sp, dia) in G.Zones)
        {
            double za = Math.Max(z0, G.ZA), zb = Math.Min(z1, G.ZB);
            bool full = sameZones && z0 >= G.ZA - 1 && z1 <= G.ZB + 1;
            if (full && Y(z1) - Y(z0) > 1.5) dr.Add(new Dim(new P2(xZ, Y(z1)), new P2(xZ, Y(z0)), 0, ds, Layers.Dim));
            string tx = $"StØ{Num.F(dia)}/{Num.F(sp / 10, "0.#")}";
            if (Y(zb) - Y(za) >= TextMetrics.Width(tx, 1.6) + 1.5)
                dr.T(new P2(xZ + 5.2, (Y(za) + Y(zb)) / 2), 1.6, tx, Layers.Text, HA.Center, VA.Middle, Math.PI / 2);
        }

        // ---- etiketat e shufrave: kati sipër mbi ndërprerjen lart, kati poshtë nën ndërprerjen poshtë
        bool samePos = same.All(o => o.Bars.Select(b => b.Nr).SequenceEqual(G.Bars.Select(b => b.Nr)));
        double yTop = yB, yBot = yA;
        void Label(JBar b, bool up)
        {
            var p = draw[b];
            var end = up ? p.MaxBy(q => q.Y) : p.MinBy(q => q.Y);
            double yl = up ? yB + 3.0 : yA - 3.0;
            dr.L(end, new P2(end.X, up ? yl - 1.7 : yl + 1.7), Layers.Thin);
            double xt = end.X;
            if (samePos && b.Nr > 0) { dr.Bubble(new P2(end.X, yl), b.Nr, 1.7); xt = end.X + 2.3; }
            else xt = end.X + 0.6;
            dr.T(new P2(xt, yl), 1.8, $"{b.N}Ø{Num.F(b.Dia)}/faqe", Layers.Text, HA.Left, VA.Middle);
            if (up) yTop = Math.Max(yTop, yl + 1.8); else yBot = Math.Min(yBot, yl - 1.8);
        }
        var upB = G.Bars.Where(b => G.Kind == JointKind.Base || b.Upper).OrderByDescending(b => b.Side).FirstOrDefault();
        var loB = G.Kind == JointKind.Base ? null : G.Bars.Where(b => !b.Upper).OrderByDescending(b => b.Side).FirstOrDefault();
        if (upB is not null && G.Kind != JointKind.Top) Label(upB, true);
        if (loB is not null) Label(loB, false);

        // ---- titulli (dy rreshta nën të: prerjet dhe ku ndodhet)
        string title = G.Kind switch { JointKind.Base => $"DETAJI I KËMBËS {name}", JointKind.Top => $"DETAJI I MAJËS {name}", _ => $"DETAJI I NYJËS {name}" };
        string secs = G.Kind switch
        {
            JointKind.Mid => G.Lo!.Sec.Label == G.Up!.Sec.Label ? G.Lo.Sec.Label : $"{G.Lo.Sec.Label} → {G.Up.Sec.Label}",
            JointKind.Top => $"{G.Lo!.Sec.Label} · kthim 90° në soletë",
            _ => $"{G.Up!.Sec.Label} · këmbë në {(G.OnBeam ? "traun transferues" : "themel")}",
        };
        string where = Places(same.Select(o => o.Place)) + (same.Count > 1 ? $" ({same.Count} nyje)" : "");
        var ex = dr.Extents;
        double xT = ex.MinX;
        double yT = Math.Max(yTop, ex.MaxY) + 7.6;
        dr.ViewTitle(new P2(xT, yT), title, $"SH. 1:{ds}", 2.4);
        dr.T(new P2(xT, yT - 2.6), 1.8, secs, Layers.Text, HA.Left, VA.Top);
        dr.T(new P2(xT, yT - 5.0), 1.8, where, Layers.Text, HA.Left, VA.Top);
        return dr;
    }

    /// <summary>Emri i tipit të nyjes në pamje: brenda soletës/themelit, majtas kolonës.</summary>
    static void JointTags(Drawing content, ColumnGroup g, List<(string Name, List<JGeom> Same)> types, Drawing elev, Box area, int es, bool alongV)
    {
        var s = g.Rep;
        var ee = elev.Extents;
        var eo = new P2(area.MinX - ee.MinX, area.MaxY - ee.MaxY);
        double k = 1.0 / es;
        double bmax = s.Storeys.Max(t => Math.Max(Math.Abs(SecExt(t, alongV).Lo), Math.Abs(SecExt(t, alongV).Hi))) * k;
        foreach (var (name, same) in types)
            foreach (var j in same)
            {
                double end = j.Kind == JointKind.Base ? bmax + 12 : bmax + 10;
                var t = j.Kind == JointKind.Base ? j.Up! : j.Lo!;
                double face = Math.Abs(SecExt(t, alongV).Lo) * k;
                double x = -(face + end) / 2;
                double y = ((j.B0 + j.B1) / 2 - s.Bottom) * k;
                content.T(eo + new P2(x, y), 1.6, name, Layers.Title, HA.Center, VA.Middle, 0, true);
            }
    }
}
