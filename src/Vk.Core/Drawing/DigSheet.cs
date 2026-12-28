using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Vizatimet e gërmimit (moduli "Gërmimi"): plani i gropës me mbrojtjen e çdo ane, prerja me dheun, ujin, ankerat dhe fqinjin, diagramet
/// e murit, detaji i mbrojtjes dhe fletët K-GR. I njëjti plan del në ekran dhe në fletë.
/// </summary>
public static class DigSheet
{
    static P2 V(double x, double y) => new(x, y);
    static string M(double m) => Num.F(m, "0.0#");
    static string Neg(double m) => m < 0.005 ? "±0.00" : "−" + Num.F(m, "0.00");

    /// <summary>Anët me të njëjtën mbrojtje, dhe ana më e gjatë e tyre (ajo që llogaritet te prerja).</summary>
    public sealed record Group(string Letter, List<DigPart> Parts) { public DigPart Main => Parts.OrderBy(p => p.Ok).ThenByDescending(p => p.Length).First(); public string Sides => Num.Runs(Parts.Select(p => p.I + 1)); }

    public static List<Group> Groups(DigDesign d) =>
        d.Parts.GroupBy(p => (p.Label, p.Steel, p.Side.HasNear ? (p.Side.Near, p.Side.NearFloors) : (-1.0, 0), p.Side.Load, p.Ok)).Select((g, i) => new Group(i < 26 ? ((char)('a' + i)).ToString() : $"a{i - 25}", g.ToList())).ToList();

    static List<P2> Round(P2 c, double r, int n = 28) => Enumerable.Range(0, n).Select(i => c + V(r * Math.Cos(2 * Math.PI * i / n), r * Math.Sin(2 * Math.PI * i / n))).ToList();
    static void Fill(Drawing d, IReadOnlyList<P2> p, string fill, string? edge = Layers.PlanEdge) { d.Add(new Hatch(p, fill)); if (edge is not null) d.Add(new PLine(p, true, edge)); }
    static List<P2> Quad(P2 a, P2 b, P2 n, double t0, double t1) => new() { a + n * t0, b + n * t0, b + n * t1, a + n * t1 };

    // ================================================================= plani

    /// <summary>Plani i gropës në mm letre (plani / sc). <paramref name="labels"/> = emrat e anëve, kuotat dhe shenjat e prerjeve.</summary>
    public static Drawing Plan(DigDesign dd, double sc, bool labels = true)
    {
        var d = new Drawing(dd.Dig.Name) { Name = dd.Dig.Name }; var g = dd.Dig; if (g.Error.Length > 0) { if (g.P.Count > 1) d.Add(new PLine(g.P.Select(q => q / sc).ToList(), true, Layers.Highlight)); return d; }
        double k = 1 / sc;
        // fqinjët poshtë të gjithave
        foreach (var q in dd.Parts.Where(q => q.Side.HasNear))
        {
            var (a, b) = (q.A * k, q.B * k); var o = g.Out(q.I); var r = Quad(a, b, o, q.Side.Near * k, (q.Side.Near + 4000) * k); d.Add(new Hatch(r, Layers.PlanSlabOther)); d.Add(new PLine(r, true, Layers.Hidden));
        }
        foreach (var q in dd.Parts) Side(d, dd, q, k);
        // kontura e gropës: faqja ku mbaron gërmimi
        d.Add(new PLine(g.P.Select(q => q * k).ToList(), true, Layers.PlanLine));
        // pilotat pa armim poshtë, me armim sipër: kështu priten edhe në vend
        foreach (var steel in new[] { false, true })
            foreach (var q in dd.Parts)
                foreach (var p in q.Piles.Where(p => p.Steel == steel))
                {
                    if (q.Side.Kind == DigKind.Berlin) { var pr = SteelProfile.Parse(q.Profile)!; d.Add(new Hatch(pr.Outline(p.C, Ang(g.Out(q.I))).Select(x => x * k).ToList(), Layers.Steel)); continue; }
                    d.Add(new Circle(p.C * k, p.D / 2 * k, steel ? Layers.PlanCut : Layers.PlanMask, true)); d.Add(new Circle(p.C * k, p.D / 2 * k, Layers.PlanEdge));
                }
        if (labels) Labels(d, dd, sc);
        return d;
    }

    static double Ang(P2 v) => Math.Atan2(v.Y, v.X) * 180 / Math.PI;

    static void Side(Drawing d, DigDesign dd, DigPart q, double k)
    {
        var g = dd.Dig; var s = q.Side; var o = g.Out(q.I); var (a, b) = (q.A, q.B); var u = (b - a).Unit; double len = (b - a).Len; int n = dd.Parts.Count;
        void L(P2 x, P2 y, string layer) => d.L(x * k, y * k, layer);
        if (s.Open)
        {
            // shpati: kontura sipër me qoshet e përbashkëta dhe vizat e pjerrësisë, një e gjatë një e shkurtër
            P2 Corner(DigPart other, P2 at, bool start)
            {
                double w = q.Reach * 1000; if (!other.Side.Open) return at + o * w;
                var (c, e) = (other.A, other.B); var v = g.Out(other.I) * (other.Reach * 1000); var x = Meet(a + o * w, b + o * w, c + v, e + v); return x is { } y && (y - at).Len < 5 * w + 100 ? y : at + o * w;
            }
            var t0 = Corner(dd.Parts[(q.I + n - 1) % n], a, true); var t1 = Corner(dd.Parts[(q.I + 1) % n], b, false);
            d.Add(new Hatch(new[] { a * k, b * k, t1 * k, t0 * k }, Layers.DigFill)); L(t0, t1, Layers.PlanLine); L(a, t0, Layers.Thin); L(b, t1, Layers.Thin);
            foreach (var f in q.Face.Skip(1).Take(q.Face.Count - 2)) { double w = f.X / q.Reach; L(a + (t0 - a) * w, b + (t1 - b) * w, Layers.Thin); }
            double step = Math.Max(600, 2.2 / k); int m = Math.Max(1, (int)(len / step));
            for (int i = 0; i <= m; i++) { var top = t0 + (t1 - t0) * ((double)i / m); var foot = a + (b - a) * ((double)i / m); L(top, top + (foot - top) * (i % 2 == 0 ? 0.9 : 0.45), Layers.Soil); }
            return;
        }
        var (x0, x1) = dd.Axis(q.I); var tu = (x1 - x0).Unit; double al = (x1 - x0).Len;
        // ankerat, gozhdët dhe puntelat: nën mur
        foreach (var t in q.Ties.Take(s.Hold == DigHold.Slabs && s.Embedded ? 0 : 1))
        {
            int m = Math.Max(1, (int)Math.Round(al / 1000 / t.Along)); double cos = Math.Cos(t.Tilt * Math.PI / 180);
            for (int i = 0; i < m; i++)
            {
                var c = x0 + tu * (al * (i + 0.5) / m);
                if (s.Embedded && s.Hold == DigHold.Struts) { var w = c - o * (q.Off + q.D / 2); var e = Geo.Ray(g.P, c - o * (q.Off + 20), o * -1); if (e is { } y) { double hw = 200; d.Add(new PLine(Quad(w * k, y * k, tu, -hw * k, hw * k), true, Layers.Steel)); } continue; }
                double free = s.Kind == DigKind.Nails ? 0 : t.Free * 1000 * cos, all = t.Len * 1000 * cos; if (free > 0) L(c, c + o * free, Layers.BarThin); d.Add(new PLine(new[] { (c + o * free) * k, (c + o * all) * k }, false, Layers.Bar, s.Kind == DigKind.Nails ? 0 : 0.7));
            }
        }
        // trau i kokës i ndërprerë, që të duken pilotat
        if (s.Embedded && s.Kind is not (DigKind.SheetPile or DigKind.Berlin or DigKind.Diaphragm)) { double w = (q.D + 300) / 2; if (s.Kind == DigKind.TwoRows) { d.Add(new PLine(Quad(x0 * k, x1 * k, o, -w * k, (w + Num.Up(1.2 * q.D, 50)) * k), true, Layers.PlanBeamEdge)); } else { L(x0 - o * w, x1 - o * w, Layers.PlanBeamEdge); L(x0 + o * w, x1 + o * w, Layers.PlanBeamEdge); } }
        switch (s.Kind)
        {
            case DigKind.Diaphragm:
            {
                Fill(d, Quad(x0 * k, x1 * k, o, -q.D / 2 * k, q.D / 2 * k), Layers.PlanCut); int m = Math.Max(1, (int)Math.Round(al / Math.Max(2000, q.Step)));
                for (int i = 1; i < m; i++) { var c = x0 + tu * (al * i / m); L(c - o * (q.D / 2), c + o * (q.D / 2), Layers.PlanLine); }
                break;
            }
            case DigKind.SheetPile:
            {
                double h = 200, w = 300; int m = Math.Max(2, (int)Math.Round(al / w)); w = al / m; var z = new List<P2>();
                for (int i = 0; i < m; i++) { double sg = i % 2 == 0 ? h : -h; var c = x0 + tu * (i * w); z.Add((c + tu * (w * 0.2) + o * sg) * k); z.Add((c + tu * (w * 0.8) + o * sg) * k); }
                d.Add(new PLine(z, false, Layers.Steel, 0.45)); break;
            }
            case DigKind.Berlin: { var f0 = x0 - o * 60; var f1 = x1 - o * 60; d.Add(new PLine(Quad(f0 * k, f1 * k, o, 0, Math.Max(60, q.Lag) * k), true, Layers.Thin)); break; }
            case DigKind.Nails: Fill(d, Quad(a * k, b * k, o, 0, q.D * k), Layers.PlanCut); break;
            case DigKind.Panels:
            {
                int m = Math.Max(1, (int)Math.Ceiling(len / q.Step - 0.05)); double w = len / m; int[] ord = { 1, 3, 2, 4 };
                for (int i = 0; i < m; i++) { var c = a + u * (i * w); Fill(d, Quad(c * k, (c + u * w) * k, o, 0, q.D * k), ord[i % 4] <= 2 ? Layers.PlanCut : Layers.PlanSlab); d.T((c + u * (w / 2) + o * (q.D / 2)) * k, 1.8, ord[i % 4].ToString(), Layers.Text, HA.Center, VA.Middle, 0, true); }
                break;
            }
        }
    }

    static P2? Meet(P2 a, P2 b, P2 c, P2 d) { var u = b - a; var v = d - c; double k = u.Cross(v); return Math.Abs(k) < 0.02 * u.Len * v.Len ? null : a + u * ((c - a).Cross(v) / k); }

    /// <summary>Numrat e anëve, mbrojtja te ana më e gjatë e grupit, gjatësitë dhe shenjat e prerjeve; asnjë shkrim mbi tjetrin.</summary>
    static void Labels(Drawing d, DigDesign dd, double sc)
    {
        var g = dd.Dig; double k = 1 / sc; var busy = new List<Box>(); var groups = Groups(dd); var c0 = Geo.Centroid(g.P);
        bool Free(Box b) => !busy.Any(x => x.Overlaps(b, 0.3));
        static Box Of(Text t) { var b = Box.Empty; t.Extend(ref b); return b; }
        bool Put(string s, double h, P2 at, double rot, IEnumerable<P2> offs, bool bold, bool must)
        {
            Text? first = null; foreach (var v in offs) { var t = new Text(at + v, h, s, Layers.Text, HA.Center, VA.Middle, rot, bold); first ??= t; if (!Free(Of(t))) continue; d.Add(new Hatch(BoxPts(t), Layers.PlanMask)); d.Add(t); busy.Add(Of(t)); return true; }
            if (must && first is not null) { d.Add(first); busy.Add(Of(first)); }
            return false;
        }
        foreach (var q in dd.Parts.OrderByDescending(q => q.Length))
        {
            var (a, b) = (q.A * k, q.B * k); double len = (b - a).Len; if (len < 6) continue; var u = (b - a).Unit; var o = g.Out(q.I); var m = (a + b) / 2; var t = u.X < -1e-6 || Math.Abs(u.X) < 1e-6 && u.Y < 0 ? u * -1 : u; double rot = Math.Atan2(t.Y, t.X);
            var gr = groups.First(x => x.Parts.Contains(q)); bool main = gr.Main == q; IEnumerable<P2> In(double w0) => from w in new[] { w0, w0 + 3, w0 + 6, w0 + 9 } from s in new[] { 0.0, -0.15, 0.15, -0.3, 0.3 } select o * -w + u * (s * len);
            P2? no = null;       // rrethi me numrin e anës brenda gropës; emri në vazhdim të tij, që të rrijë te vendi i punës
            foreach (var v in In(6)) { var c = m + v; var bx = new Box(c.X - 2.6, c.Y - 2.6, c.X + 2.6, c.Y + 2.6); if (!Free(bx)) continue; no = c; d.Add(new Circle(c, 2.4, Layers.PlanMask, true)); d.Add(new Circle(c, 2.4, Layers.Title)); d.T(c, 2.2, (q.I + 1).ToString(), Layers.Title, HA.Center, VA.Middle, 0, true); busy.Add(bx); break; }
            string name = $"{q.Kind} {q.Label}"; if (main && TextMetrics.Width(name, 2.2, true) < Math.Max(len, 60)) Put(name, 2.2, m, rot, (no is { } n0 ? new[] { 1, -1 }.Select(s => n0 - m + t * (s * (TextMetrics.Width(name, 2.2, true) / 2 + 4))) : Array.Empty<P2>()).Concat(In(11.5)), true, false);
            if (len > 12)
            {
                var dim = new Dim(a, b, 2.2, sc, Layers.Dim); if (Free(dim.TextBox)) { d.Add(dim); busy.Add(dim.TextBox); }
            }
            if (main)
            {
                // shenja e prerjes: dy viza dhe shkronja, 20 % larg mesit
                double outw = Math.Max(q.Reach * 1000, q.Side.Kind == DigKind.Panels ? q.D : 2 * q.Off) * k + 5; var at = m + u * (len * 0.32);
                foreach (var (w, sg) in new[] { (outw, 1.0), (-9.0, -1.0) }) { var e = at + o * w; d.Add(new PLine(new[] { e, e - o * (sg * 3) }, false, Layers.Title, 0.5)); d.L(e, e + u * 2.2, Layers.Title); var c = e + u * 3.6 + o * (sg * 0.2); d.T(c, 2.6, gr.Letter, Layers.Title, HA.Center, VA.Middle, 0, true); busy.Add(new Box(c.X - 1.5, c.Y - 1.8, c.X + 1.5, c.Y + 1.8)); }
            }
            if (q.Side.HasNear) Put($"FQINJI, {q.Side.NearFloors} kate, {Num.Cm(q.Side.Near)} cm larg", 1.9, m + o * ((q.Side.Near + 2000) * k), rot, new[] { V(0, 0), u * 6, u * -6, o * 4, o * -4 }, false, false);
            else if (q.Side.Load > 0 && main) { double far = q.Side.Open ? q.Reach * 1000 * k + 6 : (q.Ties.Count > 0 && q.Side.Hold != DigHold.Struts ? q.Ties.Max(x => x.Len) * 1000 * k : 2 * q.Off * k) + 6; Put($"q = {Num.F(q.Side.Load, "0.#")} kN/m²", 1.9, m + o * far, rot, new[] { V(0, 0), o * 3, o * 6 }, false, false); }
        }
        Put($"{g.Name}  {Num.Level(g.Bottom)}", 3.2, c0 * k, 0, from y in new[] { 0.0, 8, -8, 16, -16 } from x in new[] { 0.0, 15, -15 } select V(x, y), true, true);
    }

    static List<P2> BoxPts(Text t) { double w = TextMetrics.Width(t.S, t.H, t.Bold) / 2 + 0.6, h = t.H / 2 + 0.5; var u = V(Math.Cos(t.Rot), Math.Sin(t.Rot)); var n = u.Perp; return new() { t.At - u * w - n * h, t.At + u * w - n * h, t.At + u * w + n * h, t.At - u * w + n * h }; }

    // ================================================================= prerja

    /// <summary>Radieri i modelit te prerja: sa poshtë tokës është fundi i tij dhe sa i trashë (m).</summary>
    public static (double Bottom, double T)? Raft(VkProject? p, Dig g) { if (p is null) return null; var f = Dig.Base(p); if (f.Count == 0) return null; var e = f.MaxBy(x => Math.Abs(Geo.Area(x.Outline.Select(q => q.XY).ToList())))!; double b = (g.Ground - (e.Outline[0].Z - e.B)) / 1000; return b > g.H / 1000 - 0.35 && b <= g.H / 1000 + 0.01 ? (b, e.B / 1000) : null; }

    /// <summary>Prerja e një ane në mm letre: x djathtas = brenda gropës, y = 0 te toka.</summary>
    public static Drawing Section(DigDesign dd, DigPart q, double sc, Urim r, (double Bottom, double T)? raft = null, bool diagrams = true)
    {
        var g = dd.Dig; var s = q.Side; var d = new Drawing("prerja") { Name = "prerja" }; double k = 1000 / sc, h = q.H, deep = Math.Max(h + 2, (s.Embedded ? q.Wall : h) + 1.2); P2 P(double x, double z) => V(x * k, -z * k);
        double cos = q.Ties.Count > 0 ? Math.Cos(q.Ties[0].Tilt * Math.PI / 180) : 1, tieX = q.Ties.Count == 0 || s.Embedded && s.Hold is DigHold.Struts or DigHold.Slabs ? 0 : q.Ties.Max(t => t.Len) * cos;
        double lo = Math.Max(Math.Max(5, q.Reach + 3), Math.Max(tieX + 1.2, s.HasNear ? s.Near / 1000 + 4 : 0)), li = Math.Max(5.5, 46 / k);
        // ---- dheu
        var face = s.Open ? q.Face.Select(f => (X: -f.X, Z: h - f.Y)).ToList() : new() { (0, h), (0, 0) };
        var soil = new List<P2> { P(-lo, 0) }; soil.AddRange(face.AsEnumerable().Reverse().Select(f => P(f.X, f.Z))); soil.Add(P(li, h)); soil.Add(P(li, deep)); soil.Add(P(-lo, deep)); d.Add(new Hatch(Geo.Clean(soil, 0.01), Layers.DigFill));
        double ground = face[^1].X; d.L(P(-lo, 0), P(ground, 0), Layers.PlanLine); d.Add(new PLine(face.Select(f => P(f.X, f.Z)).ToList(), false, Layers.PlanLine)); d.L(P(0, h), P(li, h), Layers.PlanLine);
        for (double x = -lo * k + 1; x < ground * k; x += 2.4) d.L(V(x, 0), V(x - 1.1, -1.1), Layers.Soil); for (double x = 1.6; x < li * k; x += 2.4) d.L(V(x, -h * k), V(x - 1.1, -h * k - 1.1), Layers.Soil);
        // ---- fqinji
        double nx = -s.Near / 1000;
        if (s.HasNear)
        {
            double nw = lo + nx - 0.02, up = Math.Min(3.2, 26 / k); var b = new[] { P(nx - nw, s.NearDepth / 1000), P(nx, s.NearDepth / 1000), P(nx, -up), P(nx - nw, -up) }; d.Add(new Hatch(b, Layers.PlanSlabOther)); d.L(b[0], b[1], Layers.PlanLine); d.L(b[1], b[2], Layers.PlanLine); d.L(b[2], b[3], Layers.Hidden);
            d.T(P(nx - nw / 2, -up * 0.5), 2, "fqinji", Layers.Text, HA.Center, VA.Bottom, 0, true); d.T(P(nx - nw / 2, -up * 0.5) - V(0, 0.8), 1.8, $"{s.NearFloors} kate", Layers.Text, HA.Center, VA.Top);
        }
        // ---- ngarkesa mbi tokë
        double wallOut = s.Open ? ground : -(s.Kind is DigKind.Panels or DigKind.Nails ? q.D / 1000 : (q.Off + q.D / 2) / 1000 + (s.Kind == DigKind.TwoRows ? 1.2 * q.D / 1000 : 0)), qx0 = s.HasNear ? Math.Max(nx + 0.1, -lo) : -Math.Min(lo, -wallOut + 0.2 + Math.Max(3, 24 / k)), qx1 = wallOut - 0.2;
        if (s.Load > 0 && qx1 - qx0 > 0.4)
        {
            d.L(P(qx0, 0) + V(0, 5), P(qx1, 0) + V(0, 5), Layers.Thin); for (double x = qx0 * k; x <= qx1 * k + 0.01; x += Math.Max(2, (qx1 - qx0) * k / 8)) { d.L(V(x, 5), V(x, 0.4), Layers.Thin); d.L(V(x, 0.4), V(x - 0.5, 1.6), Layers.Thin); d.L(V(x, 0.4), V(x + 0.5, 1.6), Layers.Thin); }
            d.T(P((qx0 + qx1) / 2, 0) + V(0, 5.8), 1.9, $"{Num.F(s.Load, "0.#")} kN/m²", Layers.Text, HA.Center);
        }
        // ---- shtresat e dheut, majtas
        double tx = -lo * k + 1.2; var used = new List<(double A, double B)>(); if (s.HasNear) used.Add((-1, s.NearDepth / 1000 * k + 0.5)); if (g.Water is { } wz) used.Add(((g.Ground - wz) / 1000 * k - 2.8, (g.Ground - wz) / 1000 * k + 0.5));
        var over = new List<Text>(); void Soil(P2 at, double th, string t, string layer, VA va, bool bold = false) => over.Add(new Text(at, th, t, layer, HA.Left, va, 0, bold));      // mbi gozhdët dhe ankerat, me sfondin e dheut
        foreach (var (z0, z1, v) in g.Layers())
        {
            if (z0 >= deep) break; double top = z0 * k; if (z0 > 0) { double x = s.Open && z0 < h ? FaceX(z0) : z0 < h ? wallOut : li; d.L(P(-lo, z0), P(x, z0), Layers.Hidden); }
            double y = top + 1.4, need = 5.8; foreach (var (a, b) in used.OrderBy(t => t.A)) if (y < b && y + need > a) y = b + 0.3; if (y + need > Math.Min(z1, deep) * k + 2.5) continue; used.Add((y, y + need));
            Soil(V(tx, -y), 1.9, v.Name, Layers.Text, VA.Top, true); Soil(V(tx, -y - 2.8), 1.7, $"γ {Num.F(v.Gamma, "0.#")}  φ′ {Num.F(v.Phi, "0.#")}°  c′ {Num.F(v.C, "0.#")}", Layers.Text, VA.Top);
        }
        double FaceX(double z) { for (int i = 1; i < face.Count; i++) if (face[i].Z <= z + 1e-9) { var (a, b) = (face[i - 1], face[i]); return Math.Abs(a.Z - b.Z) < 1e-9 ? b.X : a.X + (b.X - a.X) * (a.Z - z) / (a.Z - b.Z); } return ground; }
        // ---- uji
        if (g.Water is { } w0 && (g.Ground - w0) / 1000 is var zw && zw < deep)
        {
            double x1 = s.Open && zw < h ? FaceX(zw) : zw < h ? wallOut : li; bool drawn = s.Open || !s.Tight; d.L(P(-lo, zw), P(x1, zw), Layers.Water); double wl = lo * k > 75 ? tx + 44 : x1 * k - 16; Soil(V(wl, -zw * k + 0.8), 1.8, $"uji {Neg(zw)}", Layers.Water, VA.Bottom);
            double zi = h + 0.5; if (zw < zi && zi < deep) { d.L(P(s.Embedded ? 0 : drawn ? -lo * 0.4 : 0, zi), P(li, zi), Layers.Water); d.T(P(li, zi) + V(-1, -0.6), 1.8, "uji i ulur me pompa", Layers.Water, HA.Right, VA.Top); }
        }
        // ---- radieri
        if (raft is { } rf)
        {
            double x0 = Math.Max(0.3, g.Space / 1000); if (x0 < li - 0.5) { d.Add(new Hatch(new[] { P(x0 - 0.1, h), P(li, h), P(li, rf.Bottom), P(x0 - 0.1, rf.Bottom) }, Layers.LeanFill)); Fill(d, new[] { P(x0, rf.Bottom), P(li, rf.Bottom), P(li, rf.Bottom - rf.T), P(x0, rf.Bottom - rf.T) }, Layers.ConcreteFill, null); d.Add(new PLine(new[] { P(li, rf.Bottom), P(x0, rf.Bottom), P(x0, rf.Bottom - rf.T), P(li, rf.Bottom - rf.T) }, false, Layers.PlanLine)); if (rf.T * k > 4) d.T(P((x0 + li) / 2, rf.Bottom - rf.T / 2), 1.9, $"radieri {Num.Cm(rf.T * 1000)}", Layers.Text, HA.Center, VA.Middle); }
        }
        Wall(d, q, P, k, r, li, tx);
        foreach (var t in over) { var b = Box.Empty; t.Extend(ref b); d.Add(new Hatch(new[] { V(b.MinX - 0.3, b.MinY), V(b.MaxX + 0.3, b.MinY), V(b.MaxX + 0.3, b.MaxY), V(b.MinX - 0.3, b.MaxY) }, Layers.DigFill)); d.Add(t); }
        // ---- kuotat djathtas: thellësia dhe ngulitja
        double dx = li * k; void Dm(double za, double zb, double off, string t) => d.Add(new Dim(V(dx, -zb * k), V(dx, -za * k), -off, 1, Layers.Dim, t));
        d.L(P(0, 0), P(li, 0) + V(8, 0), Layers.Hidden); Dm(0, h, 6, Num.F(h * 100, "0")); if (s.Embedded) { d.L(P(-q.Off / 1000 + q.D / 2000, q.Wall), P(li, q.Wall) + V(1, 0), Layers.Hidden); Dm(h, q.Wall, 6, Num.F(q.Embed * 100, "0")); Dm(0, q.Wall, 12, Num.F(q.Wall * 100, "0")); }
        double lx = dx + (s.Embedded ? 22 : 15); d.LevelMark(V(lx, 0), Num.Level(g.Ground), "toka", false); d.LevelMark(V(lx, -h * k), Num.Level(g.Bottom), "fundi i gërmimit", false);
        if (diagrams && q.Sls is { Stages.Count: > 0 } w) Diagrams(d, q, w, k, lx + 34, h);
        return d;
    }

    /// <summary>Muri, trau i kokës, ankerat, puntelat ose gozhdët te prerja.</summary>
    static void Wall(Drawing d, DigPart q, Func<double, double, P2> P, double k, Urim r, double li, double tx)
    {
        var s = q.Side; double off = q.Off / 1000, half = q.D / 2000, h = q.H; if (s.Open) return;
        void Rect(double x0, double z0, double x1, double z1, string fill, string edge) { var p = new[] { P(x0, z1), P(x1, z1), P(x1, z0), P(x0, z0) }; d.Add(new Hatch(p, fill)); d.Add(new PLine(p, true, edge)); }
        void Note(double z, string a, string b) { var at = P(0, z) + V(Math.Max(3.5, (half - off + 0.15) * k + 3), 0); d.T(at + V(0, 0.5), 1.9, a, Layers.Text, HA.Left, VA.Bottom, 0, true); if (b.Length > 0) d.T(at + V(0, -0.5), 1.8, b, Layers.Text, HA.Left, VA.Top); }
        if (s.Kind == DigKind.Nails)
        {
            Rect(-q.D / 1000, 0, 0, h, Layers.PlanCut, Layers.Concrete); int i = 0, at0 = q.Ties.Count > 1 && q.Ties[0].Z * k < 6 ? 1 : 0; foreach (var t in q.Ties) { double a = t.Tilt * Math.PI / 180; d.Add(new PLine(new[] { P(0, t.Z), P(-t.Len * Math.Cos(a), t.Z + t.Len * Math.Sin(a)) }, false, Layers.Bar, 0.5)); if (i++ == at0) Note(t.Z, $"gozhdë Ø25, L {M(q.Nail)} m", $"çdo {Num.Cm(q.Step)}×{Num.Cm(q.Step)} cm, {Num.F(t.Tilt, "0")}°"); }
            return;
        }
        if (s.Kind == DigKind.Panels) { Rect(-q.D / 1000, 0, 0, h, Layers.PlanCut, Layers.Concrete); Note(h * 0.4, $"parcela {Num.Cm(q.Step)}, t {Num.Cm(q.D)} cm", "hapen 1, 3, 2, 4"); return; }
        double front = half - off, back = -half - off;
        // ankerat para murit, që muri t'i mbulojë
        if (s.Hold == DigHold.Anchors) foreach (var t in q.Ties)
        {
            double a = t.Tilt * Math.PI / 180; P2 At(double l) => P(front - l * Math.Cos(a), t.Z + l * Math.Sin(a)); d.L(At(0), At(t.Free), Layers.Bar); d.Add(new PLine(new[] { At(t.Free), At(t.Len) }, false, Layers.Bar, 1.1));
        }
        if (s.Kind is DigKind.Berlin or DigKind.SheetPile)
        {
            double t = s.Kind == DigKind.Berlin ? SteelProfile.Parse(q.Profile)!.H / 1000.0 : 0.4, x0 = -off - t / 2; if (s.Kind == DigKind.Berlin) { Rect(-off - half, h, -off + half, q.Wall, Layers.LeanFill, Layers.Hidden); Rect(-off, 0, -off + Math.Max(0.06, q.Lag / 1000), h, Layers.PlanSlab, Layers.Thin); }
            Rect(x0, 0, x0 + t, q.Wall, Layers.SteelFill, Layers.Steel); front = x0 + t;
        }
        else
        {
            Rect(back, 0, front, q.Wall, Layers.PlanCut, Layers.Concrete); if (s.Kind == DigKind.TwoRows) { double sh = Num.Up(1.2 * q.D, 50) / 1000; Rect(back - sh, 0, front - sh, q.Wall, Layers.PlanCut, Layers.Concrete); }
            double cw = (q.D + 300) / 2000, ch = DigDesign.CapH(q) / 1000, bx = s.Kind == DigKind.TwoRows ? Num.Up(1.2 * q.D, 50) / 1000 : 0; Rect(-off - cw - bx, 0, -off + cw, ch, Layers.PlanCut, Layers.Concrete);
        }
        var name = q.Side.Kind switch { DigKind.Diaphragm => $"diafragmë t {Num.Cm(q.D)}", DigKind.SheetPile => $"palankola {q.Profile}", DigKind.Berlin => $"{q.Profile} çdo {Num.Cm(q.Step)}", _ => q.Label.Split(',')[0] }; d.T(P(0, q.Wall) + V(Math.Max(2, front * k + 2), 1.5), 1.9, $"{name}, L {M(q.Wall)} m", Layers.Text, HA.Left, VA.Bottom, 0, true);
        for (int i = 0; i < q.Ties.Count; i++)
        {
            var t = q.Ties[i];
            if (s.Hold == DigHold.Anchors) { double wd = 0.12; Rect(front, t.Z - 0.18, front + wd, t.Z + 0.18, Layers.SteelFill, Layers.Steel); Note(t.Z, $"ankeri {i + 1}: {t.Strands}×0.6″ çdo {Num.F(t.Along, "0.00")} m", $"L {M(t.Free)}+{M(t.Bond)} m, {Num.F(t.Tilt, "0")}°, tendosja {Num.F(Math.Round(t.Lock / 10) * 10, "0")} kN"); }
            else if (s.Hold == DigHold.Struts) { double hs = 0.2; Rect(front, t.Z - 0.2, front + 0.3, t.Z + 0.2, Layers.SteelFill, Layers.Steel); d.L(P(front + 0.3, t.Z - hs), P(li, t.Z - hs), Layers.Steel); d.L(P(front + 0.3, t.Z + hs), P(li, t.Z + hs), Layers.Steel); d.L(P(li, t.Z - hs) + V(0, 1), P(li, t.Z + hs) - V(0, 1), Layers.Thin); d.T(P(front + 0.3, t.Z - hs) + V(1.5, 0.6), 1.9, $"punteli {i + 1}: {(t.Section.Length > 0 ? t.Section : "—")} çdo {Num.F(t.Along, "0.00")} m, {Num.F(t.Fd, "0")} kN", Layers.Text, HA.Left, VA.Bottom, 0, true); }
            else { Rect(front, t.Z - 0.1, li, t.Z + 0.1, Layers.ConcreteFill, Layers.Concrete); d.T(P(front, t.Z + 0.1) + V(2, -0.6), 1.9, $"soleta {i + 1}: {Num.F(t.Fd, "0")} kN/m", Layers.Text, HA.Left, VA.Top, 0, true); }
        }
    }

    /// <summary>Presionet, momenti dhe zhvendosja me thellësinë, në të njëjtën shkallë vertikale; mbështjellësja e fazave.</summary>
    static void Diagrams(Drawing d, DigPart q, DigWall w, double k, double x, double h)
    {
        const double W = 30, Gp = 9; var last = w.Stages[^1]; int n = w.Z.Length; double Env(Func<DigWall.Stage, double[]> f, int i, bool max) => max ? w.Stages.Max(s => f(s)[i]) : w.Stages.Min(s => f(s)[i]);
        void One(int c, string title, string unit, IReadOnlyList<double[]> curves, string f)
        {
            double x0 = x + c * (W + Gp), hi = Math.Max(1e-6, curves.Max(a => a.Max())), lo = Math.Min(0, curves.Min(a => a.Min())), kx = W / (hi - lo), z = x0 - lo * kx; d.T(V(x0 + W / 2, 4), 2, title, Layers.Text, HA.Center, VA.Bottom, 0, true); d.T(V(x0 + W / 2, 3.2), 1.7, unit, Layers.Text, HA.Center, VA.Top);
            d.L(V(z, 0), V(z, -q.Wall * k), Layers.PlanLine); d.L(V(x0, -h * k), V(x0 + W, -h * k), Layers.Hidden);
            foreach (var a in curves)
            {
                var pts = Enumerable.Range(0, n).Select(i => V(z + a[i] * kx, -w.Z[i] * k)).ToList(); var poly = pts.Prepend(V(z, 0)).Append(V(z, -q.Wall * k)).ToList(); d.Add(new Hatch(poly, Layers.PlanSlabOther)); d.Add(new PLine(pts, false, Layers.Bar));
                foreach (double e in new[] { a.Max(), a.Min() }) if (Math.Abs(e) > 0.12 * (hi - lo)) { int i = Array.IndexOf(a, e); double y = Math.Clamp(-w.Z[i] * k, -q.Wall * k + 2, -1.5); bool right = e > 0; double tw = TextMetrics.Width(Num.F(Math.Abs(e), f), 1.8, true); double px = z + e * kx * 0.5; px = Math.Clamp(px, x0 + tw / 2, x0 + W - tw / 2); d.T(V(px, y), 1.8, Num.F(Math.Abs(e), f), Layers.Text, HA.Center, VA.Middle, 0, true); _ = right; }
            }
        }
        One(0, "Presioni", "kN/m² (faza e fundit)", new[] { last.Out, last.In.Select(v => -v).ToArray() }, "0");
        One(1, "Momenti", "kNm/m, karakteristik", new[] { Enumerable.Range(0, n).Select(i => Math.Max(0, Env(s => s.M, i, true))).ToArray(), Enumerable.Range(0, n).Select(i => Math.Min(0, Env(s => s.M, i, false))).ToArray() }, "0");
        One(2, "Zhvendosja", "mm", new[] { Enumerable.Range(0, n).Select(i => Math.Max(0, Env(s => s.U, i, true)) * 1000).ToArray() }, "0");
    }

    // ================================================================= detaji i mbrojtjes

    /// <summary>Detaji në plan i dy–tre hapave të murit me hekurin, në shkallën <paramref name="sc"/>.</summary>
    public static Drawing? Detail(DigPart q, double sc, Urim r)
    {
        var s = q.Side; if (s.Open) return null; var d = new Drawing("detaji") { Name = "detaji" }; double k = 1 / sc; P2 P(double x, double y) => V(x * k, y * k); double R = q.D / 2, st = q.Step, below = -R;
        void Dm(double x0, double x1, double y, double off, string? t = null) => d.Add(new Dim(P(x0, y), P(x1, y), off, sc, Layers.Dim, t));
        void Cage(P2 c) { double sp = q.DiaSp, rb = R - r.PileCover - sp - q.Dia / 2; d.Add(new Circle(c * k, (R - r.PileCover - sp / 2) * k, Layers.Stirrup)); for (int i = 0; i < q.Bars; i++) { double a = 2 * Math.PI * (i + 0.5) / q.Bars; d.Add(new Circle((c + V(rb * Math.Cos(a), rb * Math.Sin(a))) * k, Math.Max(0.35, q.Dia / 2 * k), Layers.BarDot, true)); } }
        void Pile(P2 c, bool steel) { d.Add(new Circle(c * k, R * k, steel ? Layers.PlanCut : Layers.PlanMask, true)); d.Add(new Circle(c * k, R * k, Layers.Concrete)); if (!steel) return; if (q.Profile.Length > 0 && SteelProfile.Parse(q.Profile) is { } pr) d.Add(new Hatch(pr.Outline(c, 90).Select(x => x * k).ToList(), Layers.Steel)); else if (q.Profile.Length > 0) { double od = double.Parse(q.Profile[1..].Split('x')[0], System.Globalization.CultureInfo.InvariantCulture); d.Add(new Circle(c * k, od / 2 * k, Layers.Steel)); d.Add(new Circle(c * k, od / 2 * k * 0.86, Layers.Steel)); } else Cage(c); }
        switch (s.Kind)
        {
            case DigKind.Secant: case DigKind.Jet:
            {
                int cyc = s.Kind == DigKind.Jet ? 2 : q.Plain + 1, m = cyc == 3 ? 6 : 5; bool St(int i) => cyc == 3 ? i % 3 == 1 : i % 2 == 1;
                foreach (bool steel in new[] { false, true }) for (int i = 0; i < m; i++) if (St(i) == steel) Pile(V(i * st, 0), steel);
                Dm(0, st, below, -5); Dm(st, 2 * st, below, -5); double ov = q.D - st; Dm(2 * st - R, 2 * st - R + ov, below, -10); Dm(st, (1 + cyc) * st, R, 5); break;
            }
            case DigKind.Tangent: case DigKind.Spaced: case DigKind.Micropiles: for (int i = 0; i < 4; i++) Pile(V(i * st, 0), true); Dm(0, st, below, -5); Dm(st, 2 * st, below, -5); if (st - q.D > 20) Dm(2 * st + R, 3 * st - R, below, -5); break;
            case DigKind.TwoRows: { double sh = Num.Up(1.2 * q.D, 50); for (int i = 0; i < 3; i++) Pile(V(i * st, 0), true); for (int i = 0; i < 2; i++) Pile(V((i + 0.5) * st, sh), true); Dm(0, st, below, -5); Dm(st, 2 * st, below, -5); d.Add(new Dim(P(2 * st + R, 0), P(2 * st + R, sh), -5, sc, Layers.Dim)); break; }
            case DigKind.Berlin:
            {
                var pr = SteelProfile.Parse(q.Profile)!; for (int i = 0; i < 2; i++) { d.Add(new Circle(P(i * st, 0), R * k, Layers.Hidden)); d.Add(new Hatch(pr.Outline(V(i * st, 0), 90).Select(x => x * k).ToList(), Layers.Steel)); }
                double y = -pr.H / 2 + pr.Tf + 5; Fill(d, new[] { P(pr.Tw, y), P(st - pr.Tw, y), P(st - pr.Tw, y + q.Lag), P(pr.Tw, y + q.Lag) }, Layers.PlanSlab, Layers.Thin); d.T(P(st / 2, y + q.Lag) + V(0, 1), 1.9, $"dërrasa C24, t {Num.Cm(q.Lag)} cm", Layers.Text, HA.Center); Dm(0, st, below, -5); break;
            }
            case DigKind.Diaphragm:
            {
                double L = 2500; Fill(d, new[] { P(0, 0), P(L, 0), P(L, q.D), P(0, q.D) }, Layers.PlanCut, Layers.Concrete); double c = r.PileCover + 12;
                foreach (double y in new[] { c, q.D - c }) { d.L(P(c, y), P(L - c, y), Layers.Stirrup); for (double x = c + 40; x < L - c; x += q.StepSp) d.Add(new Circle(P(x, y + (y < q.D / 2 ? 1 : -1) * (q.Dia / 2 + 6)), Math.Max(0.35, q.Dia / 2 * k), Layers.BarDot, true)); }
                Dm(0, L, 0, -5, "paneli 250"); d.Add(new Dim(P(L, 0), P(L, q.D), -5, sc, Layers.Dim)); break;
            }
            case DigKind.SheetPile: { var z = new List<P2>(); for (int i = 0; i < 6; i++) { double y = i % 2 == 0 ? 0 : 400; z.Add(P(i * 300 + 50, y)); z.Add(P(i * 300 + 250, y)); } d.Add(new PLine(z, false, Layers.Steel, 0.8)); Dm(150, 750, 0, -5, "60"); break; }
            case DigKind.Nails: { for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) { double x = i * st + (j % 2) * st / 2, y = j * st; d.Add(new Circle(P(x, y), 0.9, Layers.BarDot, true)); d.Rect(P(x - 100, y - 100), P(x + 100, y + 100), Layers.Steel); } Dm(0, st, -100, -5); d.Add(new Dim(P(2 * st + st / 2 + 200, 0), P(2 * st + st / 2 + 200, st), -5, sc, Layers.Dim)); break; }
            case DigKind.Panels: { int[] ord = { 1, 3, 2, 4 }; for (int i = 0; i < 4; i++) { Fill(d, new[] { P(i * st, 0), P((i + 1) * st, 0), P((i + 1) * st, q.D), P(i * st, q.D) }, ord[i] <= 2 ? Layers.PlanCut : Layers.PlanSlab, Layers.Concrete); d.T(P((i + 0.5) * st, q.D / 2), 2.6, ord[i].ToString(), Layers.Text, HA.Center, VA.Middle, 0, true); } Dm(0, st, 0, -5); d.Add(new Dim(P(4 * st, 0), P(4 * st, q.D), -5, sc, Layers.Dim)); break; }
        }
        if (q.Piles.Count > 0 && s.Kind != DigKind.Berlin || s.Piles) d.Add(new Dim(P(-R, 0), P(-R, 0) + V(0, 0.001), 0, sc, Layers.Dim, "")); d.Items.RemoveAll(i => i is Dim { Override: "" });
        var e = d.Extents; d.T(V(e.MinX, e.MinY - 3), 1.9, s.Kind == DigKind.Secant ? $"{q.Steel}; hapi {Num.Cm(st)}, kafshimi {Num.Cm(q.D - st)} cm" : q.Steel, Layers.Text, HA.Left, VA.Top, 0, true); d.ViewTitle(V(e.MinX, e.MaxY + 5), s.Kind == DigKind.Nails ? "PAMJA E GOZHDËVE" : "DETAJI NË PLAN", $"SH. 1:{Num.F(sc, "0")}", 2.8);
        return d;
    }

    // ================================================================= fletët K-GR

    /// <summary>Vija e akseve mbi planin e gropës: vetëm akset e drejta, me rrathët jashtë çdo gjëje.</summary>
    static void Axes(Drawing d, VkProject p, double sc)
    {
        var e = d.Extents; var b = new Box(e.MinX - 6, e.MinY - 6, e.MaxX + 6, e.MaxY + 6); var poly = new List<P2> { b.Min, V(b.MaxX, b.MinY), b.Max, V(b.MinX, b.MaxY) }; var heads = new List<P2>(); var lines = new List<Prim>();
        foreach (var g in p.Grids.Where(g => g.Name.Length > 0 && g.C is null && (g.B - g.A).Len > 100))
        {
            var u = (g.B - g.A).Unit; var c = Geo.Closest(poly, (g.A + g.B) / 2 / sc); var m = (g.A + g.B) / 2 / sc; if (!Geo.Inside(poly, m)) continue; _ = c; if (Geo.Ray(poly, m, u) is not { } x1 || Geo.Ray(poly, m, u * -1) is not { } x0) continue;
            lines.Add(new Line(x0, x1, Layers.PlanGrid)); foreach (var (at, dir) in new[] { (x0, u * -1), (x1, u) }) { var h = at + dir * 3.2; for (int i = 0; i < 6 && heads.Any(q => (q - h).Len < 6.8); i++) h += dir * 7; d.L(at, h - dir * 3.2, Layers.PlanGrid); heads.Add(h); d.GridBubble(h, g.Name); }
        }
        d.Items.InsertRange(0, lines);
    }

    public static List<Sheet> All(VkProject p, Urim r, Func<string> next, PlanNotes notes, SheetOptions? opt = null)
    {
        var res = new List<Sheet>();
        foreach (var g in notes.Digs)
        {
            var dd = DigDesign.Of(p, g, r); if (g.Error.Length > 0 || dd.Parts.Count == 0) continue; var gs = Groups(dd); var raft = Raft(p, g);
            var sheet = PlanSheetOf(p, dd, gs, r, opt); sheet.Code = next(); sheet.Key = g.Name; sheet.Owners.Add(g.Name); opt?.Apply(sheet, p, r); res.Add(sheet);
            foreach (var q in gs) { var s = SectionSheet(dd, q, raft, r, opt); s.Code = next(); s.Key = $"{g.Name} {q.Letter}"; s.Owners.Add(g.Name); opt?.Apply(s, p, r); res.Add(s); }
        }
        return res;
    }

    static readonly double TW = SettingOutSheet.TW;

    static Sheet PlanSheetOf(VkProject p, DigDesign dd, List<Group> gs, Urim r, SheetOptions? opt)
    {
        var g = dd.Dig;
        var sides = new SettingOutSheet.Table { Name = "tabela e anëve", Title = "MBROJTJA E ÇDO ANE", Head = new[] { "Prerja", "Anët", "Mbrojtja", "Gjatësia\n(m)", "Muri\n(m)", "Kalon" }, W = SettingOutSheet.Widths(12, 18, 50, 16, 14) };
        foreach (var q in gs) sides.Add($"{q.Letter}-{q.Letter}", q.Sides, $"{q.Main.Kind} {q.Main.Label}", Num.F(q.Parts.Sum(x => x.Length), "0.0"), q.Main.Side.Embedded ? M(q.Main.Wall) : "—", q.Main.Ok ? q.Main.Warn ? "kujdes" : "po" : "JO");
        var qty = new SettingOutSheet.Table { Name = "sasitë", Title = "SASITË", Head = new[] { "Puna", "Sasia", "Njësia" }, W = SettingOutSheet.Widths(74, 26) }; foreach (var x in dd.Qty) qty.Add(x.Name, Num.F(x.Value, x.Value < 10 ? "0.0" : "0"), x.Unit);
        var soil = new SettingOutSheet.Table { Name = "dheu", Title = "DHEU", Head = new[] { "Shtresa", "Nga (m)", "γ\nkN/m³", "φ′\n°", "c′\nkPa", "Eoed\nMPa" }, W = SettingOutSheet.Widths(44, 18, 16, 14, 14) }; foreach (var (z0, _, v) in g.Layers()) soil.Add(v.Name, Neg(z0), Num.F(v.Gamma, "0.#"), Num.F(v.Phi, "0.#"), Num.F(v.C, "0.#"), Num.F(v.E / 1000, "0.#"));
        var text = Notes(dd, r); string title = $"PLANI I GËRMIMIT: {g.Name}, FUNDI {Num.Level(g.Bottom)} m"; var own = opt?.For("K-GR").Format; Sheet? best = null;
        foreach (int sc in PlanSheet.Scales.Where(s => s >= r.PlanScale).Append(200).Append(250).Distinct())
        {
            var plan = Plan(dd, sc); foreach (var e in Dig.Base(p)) plan.Items.Insert(0, new PLine(e.Outline.Select(q => q.XY / sc).ToList(), true, Layers.PlanBeamEdge)); Axes(plan, p, sc); var pe = plan.Extents;
            foreach (var f in own is not null ? new[] { own } : Formats.HOR)
            {
                if (pe.W > f.Area.W || pe.H > f.Area.H || !TitleBlock.NotesFit(f, text)) continue; var l = SettingOutSheet.Layout(f, plan, sc, new() { sides, soil, qty }, null); if (l.Count > 1 && f != Formats.A0) continue; best = l[0]; break;
            }
            if (best is not null) break; own = null;
        }
        best ??= new Sheet { Format = Formats.A0, Content = Plan(dd, 250) }; best.Title = title; best.Notes.AddRange(text); return best;
    }

    static Sheet SectionSheet(DigDesign dd, Group q, (double, double)? raft, Urim r, SheetOptions? opt)
    {
        var m = q.Main;
        var ck = new SettingOutSheet.Table { Name = "kontrolli", Title = $"KONTROLLI, ANA {m.I + 1}", Head = new[] { "Kontrolli", "Vlera", "Kufiri", "" }, W = SettingOutSheet.Widths(48, 26, 35) }; foreach (var c in m.Checks) ck.Add(c.Name, c.Value.Length == 0 ? " " : c.Value, c.Limit.Length == 0 ? " " : c.Limit, c.Ok == true ? "po" : c.Ok == false ? "JO" : "kujdes");
        var ph = new SettingOutSheet.Table { Name = "fazat", Title = "FAZAT E PUNËS", Head = new[] { "Nr.", "Faza", "Puna" }, W = SettingOutSheet.Widths(9, 32), LeftLast = true }; int i = 0; foreach (var x in m.Phases) ph.Add((++i).ToString(), x.Title, x.Text);
        var qt = new SettingOutSheet.Table { Name = "sasitë", Title = $"SASITË, {(q.Parts.Count == 1 ? "ANA" : "ANËT")} {q.Sides}", Head = new[] { "Puna", "Sasia", "Njësia" }, W = SettingOutSheet.Widths(74, 26) }; foreach (var x in q.Parts.SelectMany(x => x.Qty).GroupBy(x => (x.Name, x.Unit))) qt.Add(x.Key.Name, Num.F(x.Sum(y => y.Value), x.Sum(y => y.Value) < 10 ? "0.0" : "0"), x.Key.Unit);
        var tables = new List<SettingOutSheet.Table> { ck, ph, qt }; if (Cage(m) is { } cg) tables.Insert(1, cg);
        var own = opt?.For("K-GR").Format; Sheet? best = null; string title = $"PRERJA {q.Letter}-{q.Letter}: {m.Kind.ToUpperInvariant()} {m.Label}";
        // fleta më e vogël para shkallës më të madhe: A2 në 1:75 shkon para A1 në 1:50
        foreach (var (sc, big) in new[] { (50, false), (75, false), (50, true), (75, true), (100, true), (150, true) })
        {
            var sec = Section(dd, m, sc, r, raft); var a = new Drawing(); a.Add(sec, V(0, 0)); var e = sec.Extents; a.ViewTitle(V(e.MinX, e.MaxY + 6), $"PRERJA {q.Letter}-{q.Letter}, {(q.Parts.Count == 1 ? "ANA" : "ANËT")} {q.Sides}", $"SH. 1:{sc}");
            double dsc = 20; Drawing? det = null; foreach (double z in new[] { 20.0, 25, 50 }) { det = Detail(m, z, r); dsc = z; if (det is null || det.Extents.W <= e.W * 0.9 + 20) break; }
            if (det is not null) { var x = det.Extents; a.Add(det, V(e.MinX - x.MinX, e.MinY - 10 - x.MaxY)); }
            var pe = a.Extents; foreach (var f in own is not null ? new[] { own } : big ? new[] { Formats.A2H, Formats.A1 } : new[] { Formats.A3, Formats.A2H })
            {
                if (pe.W > f.Area.W || pe.H > f.Area.H) continue; var l = SettingOutSheet.Layout(f, a, sc, tables, null); if (l.Count > 1 && f != Formats.A1) continue; best = l[0]; best.Scales = det is null || dsc == sc ? $"1:{sc}" : $"1:{sc}, 1:{Num.F(dsc, "0")}"; break;
            }
            if (best is not null) break; own = null;
        }
        best ??= new Sheet { Format = Formats.A0, Content = Section(dd, m, 150, r, raft) }; best.Title = title; if (m.Checks.Where(c => c.Ok == false).ToList() is { Count: > 0 } bad) best.Warnings.Add($"{title}: nuk kalon {string.Join(", ", bad.Select(b => b.Name.ToLowerInvariant()))}."); best.Notes.AddRange(Notes(dd, r)); return best;
    }

    /// <summary>Tabela e kafazit të pilotës: shufrat e gjata me mbivendosje kur kalojnë 12 m dhe spiralja.</summary>
    static SettingOutSheet.Table? Cage(DigPart q)
    {
        if (!q.Side.Piles || q.Profile.Length > 0 || q.Bars == 0) return null; var t = new SettingOutSheet.Table { Name = "kafazi", Title = "HEKURI I NJË PILOTE ME ARMIM", Head = new[] { "Poz.", "Shufra", "Gjatësia (cm)", "Copë", "kg" }, W = SettingOutSheet.Widths(11, 24, 48, 16) };
        double kg(double dia, double m) => Urim.Area(dia) * 7.85e-3 * m; double all = Math.Round((q.Wall - 0.1 + 0.5) * 20) / 20; string len = Num.F(all * 100, "0"); double tot = all;
        if (all > 12) { double lap = Num.Up(50 * q.Dia, 50) / 1000, rest = Math.Round((all - 12 + lap) * 20) / 20; len = $"1200 + {Num.F(rest * 100, "0")}, mbiv. {Num.F(lap * 100, "0")}"; tot = 12 + rest; }
        t.Add("1", $"Ø{Num.F(q.Dia, "0")}", len, q.Bars.ToString(), Num.F(q.Bars * kg(q.Dia, tot), "0")); double turn = Math.PI * (q.D - 2 * 75 - q.DiaSp) / 1000, sp = Math.Sqrt(turn * turn + Math.Pow(q.StepSp / 1000, 2)) * q.Wall / (q.StepSp / 1000);
        t.Add("2", $"spirale Ø{Num.F(q.DiaSp, "0")}/{Num.Cm(q.StepSp)}", $"{Num.F(Math.Ceiling(sp * 2) * 50, "0")}", "1", Num.F(kg(q.DiaSp, sp), "0")); return t;
    }

    static List<string> Notes(DigDesign dd, Urim r)
    {
        var g = dd.Dig; var l = new List<string> { "Llogaritja sipas EC7 (mënyra 1, kombinimet 1 dhe 2) me fazat e gërmimit; vlerat e dheut duhen konfirmuar me raportin gjeologjik.", $"Thellësia e llogaritjes ka {Num.F(r.DigOver)}% tepërgërmim (deri 50 cm): nuk lejohet gërmim më poshtë pa projektuesin.", "Nuk gërmohet nën një radhë ankerash ose puntelash para se ajo të jetë vënë në punë." };
        if (dd.Parts.Any(p => p.Side.Kind == DigKind.Secant)) l.Add($"Pilotat e kafshuara: fillimisht ato pa armim (beton C12/15 me ngurtësim të ngadaltë), pastaj ato me armim; vertikaliteti ≤ {Num.F(r.DigTol)}%.");
        if (dd.Parts.Any(p => p.Side.Piles || p.Side.Kind == DigKind.Diaphragm)) l.Add($"Betoni C30/37, mbulesa {Num.Cm5(r.PileCover)} cm; shufrat hyjnë ≥ 50 cm te trau i kokës (EN 1536, EN 1538).");
        if (dd.Parts.Any(p => p.Side.Hold == DigHold.Anchors && p.Ties.Count > 0)) l.Add("Çdo anker provohet para tendosjes (EN 1537); ankerat janë të përkohshëm dhe lirohen kur soletat e zëvendësojnë.");
        if (dd.Parts.Any(p => p.Side.HasNear)) l.Add("Para punës bëhet foto dhe proces-verbal i gjendjes së ndërtesës fqinje; maten zhvendosjet çdo javë.");
        if (g.Water is not null) l.Add("Uji pompohet derisa pesha e objektit e kalon shtytjen e ujit."); return l;
    }
}
