using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Sheet = Vk.Core.Drawing.Drawing;

namespace Vk.Core.Edit;

/// <summary>Si kthehen koordinatat e katit (v përgjatë pamjes, kuota z) në njësitë e pamjes në lartësi.</summary>
public sealed record ColMap(double X0, double Zb, double K) { public double X(double v) => X0 + v * K; public double Y(double z) => (z - Zb) * K; public double Z(double y) => Zb + y / K; }
/// <summary>Si kthehen koordinatat e prerjes (mm) në njësitë e pamjes së madhe.</summary>
public sealed record SecMap(P2 Org, P2 C, double K) { public P2 At(P2 p) => Org + (p - C) * K; public P2 From(P2 u) => C + (u - Org) / K; }

public sealed partial class ColumnBench
{
    // njësitë si te tavolina e trarëve: shkrimi ka madhësi të njëjtë, betoni shkallëzohet sipas dritares; origjina poshtë majtas
    const double Ts = 2.5, Th = 3.0, LapDx = 5;

    internal static void Bubble(Sheet d, P2 c, string t, double r, string ink, string? note = null)
    {
        d.Add(new Circle(c, r, Layers.White, true) { Note = note }); d.Add(new Circle(c, r, ink) { Note = note }); d.Add(new Text(c, Math.Min(r * 0.95, r * 1.55 / Math.Max(1, TextMetrics.Width(t, 1, true))), t, ink, HA.Center, VA.Middle, 0, true) { Note = note });
    }
    internal static Text Txt(P2 at, string s, string layer = Layers.Text, HA ha = HA.Left, bool bold = false, double rot = 0, VA va = VA.Middle, double h = Ts, string? note = null) => new(at, h, s, layer, ha, va, rot, bold) { Note = note };
    /// <summary>Kuotë vertikale mes y0 dhe y1 te x, me tekstin përbri (dy rreshta kur jepet edhe poshtë).</summary>
    internal static void VDim(Sheet d, double x, double y0, double y1, string text, bool right, string? sub = null, string ink = Layers.Text, string? note = null)
    {
        d.Add(new Line(new P2(x, y0), new P2(x, y1), Layers.Dim)); foreach (double y in new[] { y0, y1 }) { d.Add(new Line(new P2(x - 1.6, y), new P2(x + 1.6, y), Layers.Dim)); d.Add(new Line(new P2(x - 0.7, y - 0.7), new P2(x + 0.7, y + 0.7), Layers.Text)); }
        double c = (y0 + y1) / 2, tx = right ? x + 2 : x - 1.2; if (!right) { d.Add(Txt(new P2(tx, c), text, ink, HA.Center, false, Math.PI / 2, VA.Bottom, note: note)); return; }
        c = Math.Clamp(c, y0 + 7.8, Math.Max(y0 + 7.8, y1 - 6.5));      // shkrimi nuk bie mbi kuotën e nivelit
        if (sub is null) d.Add(Txt(new P2(tx, c), text, ink, note: note)); else if (y1 - y0 > 7.4) { d.Add(Txt(new P2(tx, c + 1.8), text, ink, note: note)); d.Add(Txt(new P2(tx, c - 1.8), sub, ink, bold: ink == Layers.Live, note: note)); } else d.Add(Txt(new P2(tx, c), $"{text} · {sub}", ink, bold: ink == Layers.Live, note: note));
    }

    // ================================================================== shiriti: gjithë kolona

    /// <summary>Gjithë kolona me katet e saj, që zgjidhen me klik (Note "kati|i"); katet që marrin ndryshimin kanë shiritin blu.</summary>
    public Sheet Strip(double w, double h)
    {
        var d = new Sheet("kolona"); double z0 = S.Storeys[0].Z0, z1 = S.Top, found = 7, k = (h - found - 9) / Math.Max(1, z1 - z0), col = 7, x = 5; double Y(double z) => found + (z - z0) * k; d.Add(Txt(new P2(0, h), Mark, bold: true, va: VA.Top, h: Th)); d.Add(Txt(new P2(TextMetrics.Width(Mark, Th, true) + 2, h - 0.3), S.Where, Layers.SoftText, va: VA.Top));
        d.Add(new Hatch(new[] { new P2(x - 3, found - 4), new P2(x + col + 3, found - 4), new P2(x + col + 3, found), new P2(x - 3, found) }, Layers.Cut)); double bmax = S.Storeys.Max(t => AlongV ? t.H : t.B), last = -99;
        for (int i = 0; i < S.Storeys.Count; i++)
        {
            var t = S.Storeys[i]; bool on = i == I; double a = Y(t.Z0), b = Y(t.Z1), hw = col / 2 * Math.Max(0.45, (AlongV ? t.H : t.B) / bmax), c = x + col / 2; string note = $"kati|{i}"; var box = new[] { new P2(c - hw, a), new P2(c + hw, a), new P2(c + hw, b), new P2(c - hw, b) };
            d.Add(new Hatch(new[] { new P2(0, a), new P2(w, a), new P2(w, b), new P2(0, b) }, Layers.White) { Note = note }); d.Add(new Hatch(box, on ? Layers.Spot : Layers.Conc) { Note = note }); d.Add(new PLine(box, true, on ? Layers.Rebar : Layers.Soft) { Note = note });
            foreach (double v in new[] { c - hw + 1.2, c + hw - 1.2 }) d.Add(new Line(new P2(v, a), new P2(v, b), on ? Layers.Rebar : Layers.Hoops)); d.Add(new Line(new P2(x - 3, b), new P2(x + col + 3, b), Layers.ConcEdge)); if (InScope(i)) d.Add(new PLine(new[] { new P2(x - 4, a + 0.6), new P2(x - 4, b - 0.6) }, false, Layers.Live, 0.9) { Note = note });
            double y = (a + b) / 2; if (y - last < 3.4 && !on) continue; last = y; string nm = Cut(t.BaseName, w - x - col - 6.6, on); d.Add(new Circle(new P2(x + col + 4.4, y), 1.0, State(i) == Status.Fail ? Layers.Bad : HandAt(i) ? Layers.Live : State(i) == Status.Ok ? Layers.Good : Layers.Soft, true) { Note = note }); d.Add(Txt(new P2(x + col + 6.6, y), nm, on ? Layers.Rebar : Layers.Text, bold: on, note: note));
        }
        d.Add(Txt(new P2(0, 1.2), $"{Num.F((z1 - z0) / 1000, "0.0")} m · {S.Storeys.Count} kate", Layers.SoftText)); return d;
    }
    internal static string Cut(string s, double w, bool bold) { if (TextMetrics.Width(s, Ts, bold) <= w) return s; while (s.Length > 2 && TextMetrics.Width(s + "…", Ts, bold) > w) s = s[..^1]; return s.TrimEnd() + "…"; }

    // ================================================================== kati në lartësi

    /// <summary>
    /// Kati në lartësi nga faqja e gjerë: betoni me soletat, shufrat e katit dhe fqinjëve, krehri i stafave me zonat, mbivendosja dhe
    /// vendi i prerjes A-A. Pjesët mbajnë <see cref="Prim.Note"/>: "shufra|k", "zona|i", "kati|i".
    /// </summary>
    public Sheet Elevation(double w, double h, out ColMap map)
    {
        var d = new Sheet("lartesia"); bool first = I == 0, last = I == S.Storeys.Count - 1; var (zb, zt) = Range;
        double k = Math.Min((h - 7) / (zt - zb), 0.32 * w / (SideMax - SideMin + Math.Abs(Lean(zt) - Lean(zb)))); var m = map = new ColMap(w * 0.45 - (SideMin + SideMax) / 2 * k, zb, k); double X(double v, double z) => m.X(v) + Off(m, z); double Y(double z) => m.Y(z); double xl = m.X(SideMin), xr = m.X(SideMax), top = Y(zt), xL = xl + Leftmost(m), xR = xr + Math.Max(Off(m, zb), Off(m, zt));
        d.Add(Txt(new P2(0, h), "NË LARTËSI", bold: true, va: VA.Top, h: Th)); d.Add(Txt(new P2(TextMetrics.Width("NË LARTËSI", Th, true) + 2, h - 0.3), $"{St.BaseName} ÷ {St.TopName}", Layers.SoftText, va: VA.Top));
        // ---- betoni
        void Shaft(Section s, double z0, double z1, string fill, string? note)
        {
            double a = AlongV ? s.Bounds.MinY : s.Bounds.MinX, b = AlongV ? s.Bounds.MaxY : s.Bounds.MaxX; z0 = Math.Max(z0, zb); z1 = Math.Min(z1, zt); var q = new[] { new P2(X(a, z0), Y(z0)), new P2(X(b, z0), Y(z0)), new P2(X(b, z1), Y(z1)), new P2(X(a, z1), Y(z1)) };
            d.Add(new Hatch(q, fill) { Note = note }); d.Add(new Line(q[0], q[3], Layers.ConcEdge)); d.Add(new Line(q[1], q[2], Layers.ConcEdge));
        }
        void Slab(double z1, double depth, bool found)
        {
            double o0 = Off(m, z1), a = xl + o0 - (found ? 9 : 14), b = xr + o0 + (found ? 9 : 10), y1 = Y(z1), y0 = Math.Max(0, Y(z1 - depth)); var q = new[] { new P2(a, y0), new P2(b, y0), new P2(b, y1), new P2(a, y1) }; d.Add(new Hatch(q, Layers.Cut)); d.Add(new Line(q[0], q[1], Layers.ConcEdge)); d.Add(new Line(q[3], q[2], Layers.ConcEdge));
            foreach (double x in new[] { a, b }) { double c = (y0 + y1) / 2; if (found) d.Add(new Line(new P2(x, y0), new P2(x, y1), Layers.ConcEdge)); else d.Add(new PLine(new[] { new P2(x, y0 - 1.5), new P2(x, c - 1.4), new P2(x - 1.2, c - 0.6), new P2(x + 1.2, c + 0.6), new P2(x, c + 1.4), new P2(x, y1 + 1.5) }, false, Layers.ConcEdge)); }
        }
        if (!last) Shaft(S.Storeys[I + 1].Sec, St.Z1, zt, Layers.ConcreteFill, $"kati|{I + 1}"); if (!first) Shaft(S.Storeys[I - 1].Sec, zb, St.Z0, Layers.ConcreteFill, $"kati|{I - 1}"); Shaft(Sec, St.Z0, St.Z1, Layers.Conc, "betoni");
        if (first) Slab(S.FoundTop, S.FoundTop - S.FoundBot, true); else Slab(St.Z0, S.Storeys[I - 1].SlabDepth, false); Slab(St.Z1, St.SlabDepth, false); if (!last) { double y = top, a = X(SideMin, zt), b = X(SideMax, zt), c = (a + b) / 2; d.Add(new PLine(new[] { new P2(a - 1.5, y), new P2(c - 1.4, y), new P2(c - 0.6, y + 1.2), new P2(c + 0.6, y - 1.2), new P2(c + 1.4, y), new P2(b + 1.5, y) }, false, Layers.ConcEdge)); }
        // ---- stafat: një vijë për çdo stafë, zona e zgjedhur blu
        double c0 = Cover; var zs = D?.Zones ?? new(); var pcs = Pieces();
        void Comb(double z0, double z1, double s, bool mine, int zone) { for (double z = z0; z <= z1 + 1; z += Math.Max(s, 20)) if (z > zb && z < zt) d.Add(new Line(new P2(X(SideMin + c0, z), Y(z)), new P2(X(SideMax - c0, z), Y(z)), !mine ? Layers.Soft : Zone == zone ? Layers.Live : Layers.Hoops) { Note = mine ? $"zona|{zone}" : null }); }
        for (int j = I - 1; j <= I + 1; j++) if (j >= 0 && j < S.Storeys.Count && j != I) foreach (var z in Columns.StirrupZones(S.Storeys[j])) Comb(z.Z0, z.Z1, z.S, false, -1);
        for (int i = 0; i < zs.Count; i++) Comb(zs[i].Z0, zs[i].Z1, zs[i].S, true, i);
        // ---- shufrat e katit dhe ato të fqinjëve, një vijë për çdo vend në pamje
        double mid = Columns.CutZ(St, _r); var seen = new HashSet<string>(); var picked = _sel.Select(b => Side(Sb.Pos[b])).ToList();
        foreach (var j in new[] { I - 1, I + 1, I })
        {
            if (j < 0 || j >= S.Storeys.Count) continue;
            foreach (var x in S.Storeys[j].Long)
                for (int n = 0; n < Math.Max(1, x.Count); n++)
                {
                    var q = x.CurveAt(n).Select(p => { var l = S.Local(p); return (V: AlongV ? l.Y : l.X, l.Z); }).ToList(); var c = ClipZ(q, zb, zt); if (c.Count < 2) continue; if (!seen.Add(string.Join(";", c.Select(p => $"{Math.Round(p.V / 3)},{Math.Round(p.Z / 10)}")))) continue;
                    int bar = j == I ? Enumerable.Range(0, Sb.Count).OrderBy(b => Math.Abs(Side(Sb.Pos[b]) - VAt(q, mid))).FirstOrDefault(-1) : -1; bool on = bar >= 0 && picked.Any(v => Math.Abs(v - VAt(q, mid)) < 6); d.Add(new PLine(c.Select(p => new P2(X(p.V, p.Z), Y(p.Z))).ToList(), false, on ? Layers.Live : j == I ? Layers.Rebar : Layers.Hoops, on ? 0.9 : j == I ? 0.55 : 0) { Note = bar >= 0 ? $"shufra|{bar}" : null });
                }
        }
        // ---- kuotat djathtas: zonat e stafave; hapi i zonës së zgjedhur blu
        double xd = xR + 14; foreach (var (a, b, zi) in pcs) if (b - a > 20) { bool on = Zone is { } sel && sel < zs.Count && Math.Abs(zs[sel].S - zs[zi].S) < 1 && zs[sel].Z0 >= a - 60 && zs[sel].Z1 <= b + 60; VDim(d, xd, Y(a), Y(b), Num.Cm(b - a), true, $"Ø{Dst}/{Num.F(zs[zi].S / 10, "0.#")}", on ? Layers.Live : Layers.Text, $"zona|{zi}"); }
        // kufijtë e zonës së rrallë: vijat blu që tërhiqen
        if (Middle is { } mm && Locked.Length == 0) foreach (double z in new[] { mm.Bot, mm.Top }) d.Add(new Line(new P2(X(SideMin, z) - 3, Y(z)), new P2(xd, Y(z)), Layers.LiveDash));
        // ---- majtas: mbivendosja, lartësia dhe etiketat e shufrave
        double xe = xL - LapDx; if (D is { HasLap: true, LapLen: > 0 } dd) { VDim(d, xe, Y(St.Z0), Y(St.Z0 + dd.LapLen), $"{Num.Cm(dd.LapLen)} · mbivendosja", false); }
        var labels = St.Long.GroupBy(x => (Nr: Nr(x), Dia: x.Dia, L: Math.Round((x.BarLength > 0 ? x.BarLength : x.Length) / 10))).Select(g => (g.Key.Nr, T: $"{g.Sum(x => x.Count)}Ø{Num.F(g.Key.Dia)} · L={g.Key.L:0}")).ToList(); double free = xL - 25 + 8, xt = xL - LapDx - 7; int show = Math.Min(labels.Count, Math.Max(1, (int)(free / 5) + 1));
        for (int i = 0; i < show; i++)
        {
            var (nr, t) = labels[i]; if (i == show - 1 && show < labels.Count) t += $"  + {labels.Count - show} të tjera"; double tw = TextMetrics.Width(t, Ts), y = Y((St.Z0 + Soffit) / 2 + 150) - tw / 2; if (nr > 0) Bubble(d, new P2(xt, y - 3.4), $"{nr}", 2.1, Layers.Rebar); d.Add(Txt(new P2(xt, y), t, rot: Math.PI / 2)); xt -= 5.2;
        }
        VDim(d, Math.Max(3.6, Math.Min(xL - 25, xt)), Y(St.Z0), Y(St.Z1), Num.Cm(St.Height), false);
        // ---- kuotat e niveleve dhe prerja A-A
        foreach (var (z, nm) in new[] { (St.Z0, St.BaseName), (St.Z1, St.TopName) }) { double x = xR + 19, y = Y(z); d.Add(new PLine(new[] { new P2(x, y), new P2(x + 1.5, y + 2.2), new P2(x - 1.5, y + 2.2) }, true, Layers.Text)); d.Add(new Line(new P2(x - 1.5, y), new P2(Math.Min(w, x + 22), y), Layers.Dim)); d.Add(Txt(new P2(x + 2.6, y + 2.2), Num.Level(z), bold: true)); d.Add(Txt(new P2(x + 2.6, y - 2.2), Cut(nm, w - x - 3, false), Layers.SoftText)); }
        double ya = Y(mid); foreach (var (x, s) in new[] { (X(SideMin, mid), -1), (X(SideMax, mid), 1) }) { d.Add(new PLine(new[] { new P2(x + s * 0.8, ya), new P2(x + s * 3.6, ya) }, false, Layers.Rebar, 0.7)); d.Add(Txt(new P2(x + s * 2.4, ya + 2.3), "A", Layers.Rebar, HA.Center, true)); }
        return d;
    }
    static double VAt(List<(double V, double Z)> q, double z) { for (int i = 1; i < q.Count; i++) if ((q[i - 1].Z - z) * (q[i].Z - z) <= 0 && Math.Abs(q[i].Z - q[i - 1].Z) > 1e-6) return q[i - 1].V + (q[i].V - q[i - 1].V) * (z - q[i - 1].Z) / (q[i].Z - q[i - 1].Z); return q.OrderBy(p => Math.Abs(p.Z - z)).First().V; }
    static List<(double V, double Z)> ClipZ(List<(double V, double Z)> q, double lo, double hi)
    {
        var res = new List<(double V, double Z)>();
        for (int i = 1; i < q.Count; i++)
        {
            var a = q[i - 1]; var b = q[i]; if (Math.Max(a.Z, b.Z) < lo || Math.Min(a.Z, b.Z) > hi) continue; (double V, double Z) At(double z) => (a.V + (b.V - a.V) * (z - a.Z) / (b.Z - a.Z), z); if (a.Z < lo) a = At(lo); else if (a.Z > hi) a = At(hi); if (b.Z < lo) b = At(lo); else if (b.Z > hi) b = At(hi);
            if (res.Count == 0 || Math.Abs(res[^1].V - a.V) + Math.Abs(res[^1].Z - a.Z) > 0.5) res.Add(a); res.Add(b);
        }
        return res;
    }

    // ================================================================== prerja A-A

    /// <summary>
    /// Prerja e madhe, vendi ku vihen shufrat dhe stafat: Note "pika|k" (shufra), "stafa|i", "propozim". Shufra që nuk mbahet ka rreth të
    /// kuq; largësia e tepërt mes shufrave të mbajtura shkruhet me të kuqe jashtë betonit.
    /// </summary>
    public Sheet SectionView(double w, double h, out SecMap map)
    {
        var d = new Sheet("prerja"); var s = Sec; var b = s.Bounds; double k = Math.Min(Math.Min((w - 26) / b.W, (h - 26) / b.H), 0.34); var m = map = new SecMap(new P2(w / 2 + 4, (h - 11) / 2 + 5), b.Center, k); List<P2> Go(IEnumerable<P2> q) => q.Select(m.At).ToList();
        d.Add(Txt(new P2(0, h), "PRERJA A-A", bold: true, va: VA.Top, h: Th)); d.Add(Txt(new P2(TextMetrics.Width("PRERJA A-A", Th, true) + 2, h - 0.3), $"{ColumnPanel.Sec(s)} · {Sb.Text}", va: VA.Top)); var o = Go(s.Outline); var holes = s.Holes.Select(x => (IReadOnlyList<P2>)Go(x)).ToList();
        d.Add(new Hatch(o, Layers.Conc) { Holes = holes }); d.Add(new PLine(o, true, Layers.ConcEdge, 0.5)); foreach (var q in holes) d.Add(new PLine(q, true, Layers.ConcEdge, 0.5)); if (s.Steel is { } sl) { var io = Go(sl.Outline); d.Add(new Hatch(io, Layers.SteelFill)); d.Add(new PLine(io, true, Layers.Steel)); }
        double hook = Math.Clamp(_r.StirrupHook(Dst) * k, 2, 14);
        for (int i = 0; i < Sb.Hoops.Count; i++) { bool on = Loop == i; bool outer = ColumnHand.IsOuter(Sb.Hoops[i]); DrawHoop(d, Sb.Hoops[i], m, hook, on ? Layers.Live : Layers.Rebar, on ? 1.0 : outer ? 0.7 : 0.5, $"stafa|{i}"); }
        if (Proposal is { } pr && _picks.Count == 0 && _tool == ColTool.Select) { foreach (var x in pr.Hoops) DrawHoop(d, x, m, 0, Layers.LiveDash, 0, "propozim|"); foreach (var q in pr.Bars) d.Add(new Circle(m.At(q), Math.Max(1.2, Sb.MinDia / 2.0 * k), Layers.Live) { Note = "propozim|" }); }
        var loose = Sec.Steel is null ? Loose().ToHashSet() : new HashSet<int>();      // me profil çeliku shufrat e lira nuk kërkojnë kënd stafe
        for (int i = 0; i < Sb.Count; i++)
        {
            double r = Math.Max(1.1, Sb.DiaOf(i) / 2.0 * k); var c = m.At(Sb.Pos[i]); bool on = _sel.Contains(i); d.Add(new Circle(c, r, on ? Layers.Live : Layers.Rebar, true) { Note = $"pika|{i}" }); if (on) d.Add(new Circle(c, r + 1, Layers.Live) { Note = $"pika|{i}" }); else if (loose.Contains(i)) d.Add(new Circle(c, r + 1.1, Layers.Bad) { Note = $"pika|{i}" });
        }
        // ---- largësitë mbi kufirin, jashtë faqes
        if (Sec.Steel is null) foreach (var (a, c, len) in Wide())
        {
            var n = Out((a + c) / 2); var p = m.At(a) + n * (Away(a, n) * k + 2.8); var q = m.At(c) + n * (Away(c, n) * k + 2.8); if (Math.Abs((q - p).Unit.Dot(n)) > 0.3) continue; double far = Math.Max(p.Dot(n), q.Dot(n)); p += n * (far - p.Dot(n)); q += n * (far - q.Dot(n)); d.Add(new Line(p, q, Layers.Bad)); foreach (var e in new[] { p, q }) d.Add(new Line(e - n * 1.4, e + n * 1.4, Layers.Bad));
            bool flat = Math.Abs(n.X) < 0.7; string t = $"{Num.Cm(len)} > {Num.Cm(MaxGap)} cm"; d.Add(Txt((p + q) / 2 + n * 2.4, t, Layers.Bad, HA.Center, true, flat ? 0 : Math.PI / 2));
        }
        // ---- kuotat e betonit: poshtë dhe majtas
        double x0 = m.At(b.Min).X, x1 = m.At(b.Max).X, y0 = m.At(b.Min).Y, y1 = m.At(b.Max).Y, yd = y0 - 9; d.Add(new Line(new P2(x0, yd), new P2(x1, yd), Layers.Dim)); foreach (double x in new[] { x0, x1 }) { d.Add(new Line(new P2(x, yd - 1.6), new P2(x, y0 - 1.2), Layers.Dim)); d.Add(new Line(new P2(x - 0.7, yd - 0.7), new P2(x + 0.7, yd + 0.7), Layers.Text)); }
        d.Add(Txt(new P2((x0 + x1) / 2, yd - 0.8), (s.Kind == ShapeKind.Circle ? "Ø" : "") + Num.Cm(s.Kind == ShapeKind.Circle ? s.D : b.W), ha: HA.Center, va: VA.Top)); if (s.Kind != ShapeKind.Circle) { double xd = x0 - 9; VDim(d, xd, y0, y1, Num.Cm(b.H), false); foreach (double y in new[] { y0, y1 }) d.Add(new Line(new P2(xd, y), new P2(x0 - 1.2, y), Layers.Dim)); }
        return d;
    }
    void DrawHoop(Sheet d, Hoop h, SecMap m, double hook, string lay, double wd, string note)
    {
        var one = new Sheet("s"); var q = h.Corners.Select(m.At).ToList();
        if (h.Open) one.Add(new PLine(Rules.Hoop.TiePath(q[0], q[1], h.Bend * m.K, Math.Max(hook, 2.5)), false, lay, wd)); else if (h.Round) { one.Add(new Circle(m.At(Geo.Centroid(h.Corners)), h.Radius * m.K, lay)); if (hook > 0) ColumnSheet.Hooks(one, q, true, hook); } else { one.Add(new PLine(q, true, lay, wd)); if (hook > 0) ColumnSheet.Hooks(one, q, false, hook, ColumnSheet.AroundHole(Sec, h.Corners.ToList())); }
        foreach (var p in one.Items) d.Add(p switch { PLine l => l with { Layer = lay, Note = note }, Line l => l with { Layer = lay, Note = note }, Circle c => c with { Layer = lay, Note = note }, _ => p });
    }
    /// <summary>Drejtimi jashtë betonit nga pika p (pingul me faqen më të afërt).</summary>
    P2 Out(P2 p) { var rings = new List<IReadOnlyList<P2>> { Sec.Outline }; if (Sec.Hollow && SectionDesign.InnerRing(Sec, p)) rings = Sec.Holes.Select(x => (IReadOnlyList<P2>)x).ToList(); var c = rings.Select(r => Geo.Closest(r, p)).OrderBy(q => (q - p).Len).First(); return (c - p).Len < 1 ? new P2(0, -1) : (c - p).Unit; }
    double Away(P2 p, P2 n) { double t = 0; while (t < 400 && Geo.Inside(Sec.Outline, p + n * t)) t += 5; return t; }

    // ================================================================== kartelat e stafave

    /// <summary>
    /// Stafat e katit, një kartelë për çdo formë (Note "stafa|i"), propozimi i programit (Note "propozim") dhe përmbledhja e këmbëve;
    /// <paramref name="high"/> = lartësia që zënë.
    /// </summary>
    public Sheet Cards(double w, out double high)
    {
        var d = new Sheet("stafat"); const double H = 20, pic = 14; double x = 0, y = 0; d.Add(Txt(new P2(0, 0), "STAFAT E KËTIJ KATI", bold: true, va: VA.Top, h: Th)); y = -5.5;
        void Card(double cw, string note, bool on, bool dash, Action<double, double> fill)
        {
            if (x > 0 && x + cw > w) { x = 0; y -= H + 2; } var q = new[] { new P2(x, y - H), new P2(x + cw, y - H), new P2(x + cw, y), new P2(x, y) }; d.Add(new Hatch(q, Layers.White) { Note = note }); d.Add(new PLine(q, true, dash ? Layers.LiveDash : on ? Layers.Live : Layers.Soft, on ? 0.7 : 0) { Note = note }); fill(x, y); x += cw + 2;
        }
        void Pic(Hoop h, double cx, double cy, string lay, string note) { var b = Geo.BoundsOf(h.Corners); double k = Math.Min(Math.Min(pic / Math.Max(b.W, 1), pic / Math.Max(b.H, 1)), pic / Math.Max(Sec.B, Sec.H) * 1.25); DrawHoop(d, h, new SecMap(new P2(cx, cy), b.Center, k), Math.Clamp(_r.StirrupHook(Dst) * k, 1.8, 4), lay, 0.5, note); }
        foreach (var g in Sb.Hoops.Select((h, i) => (H: h, I: i)).GroupBy(t => HoopName(t.H)).ToList())
        {
            var (h, i) = g.First(); double len = HoopLen(h); int nr = SetOf(h) is { } rs ? Nr(rs) : 0; bool on = g.Any(t => t.I == Loop); int cut = g.Key.LastIndexOf(' '); string a = g.Key[..cut], a2 = g.Key[(cut + 1)..] + (g.Count() > 1 ? $"  ×{g.Count()}" : ""), c = $"Ø{Dst}" + (len > 0 ? $" · L={Num.Cm(len)}" : ""); string note = $"stafa|{i}"; double cw = pic + 8 + Math.Max(Math.Max(TextMetrics.Width(a, Ts, true) + (nr > 0 ? 5.4 : 0), TextMetrics.Width(a2, Ts, true)), 18);
            Card(cw, note, on, false, (px, py) => { Pic(h, px + 3 + pic / 2, py - H / 2, on ? Layers.Live : Layers.Rebar, note); double tx = px + pic + 6; if (nr > 0) Bubble(d, new P2(tx + 2, py - 4.6), $"{nr}", 2.0, Layers.Rebar, note); d.Add(Txt(new P2(tx + (nr > 0 ? 5.2 : 0), py - 4.6), a, on ? Layers.Live : Layers.Text, bold: true, note: note)); d.Add(Txt(new P2(tx, py - 10), a2, on ? Layers.Live : Layers.Text, note: note)); d.Add(Txt(new P2(tx, py - 14.8), c, Layers.SoftText, note: note)); });
        }
        if (Proposal is { } pr)
        {
            string t = pr.Text; double cw = Math.Max(pic + 9 + 24, TextMetrics.Width(t, Ts, true) + 6 + (pr.Hoops.Count > 0 ? pic + 3 : 0)); const string note = "propozim|"; Card(cw, note, false, true, (px, py) => { double tx = px + 3; if (pr.Hoops.Count > 0) { Pic(pr.Hoops[0], px + 3 + pic / 2, py - H / 2, Layers.Live, note); tx += pic + 3; } d.Add(Txt(new P2(tx, py - 4.6), "Propozim", Layers.Live, note: note)); d.Add(Txt(new P2(tx, py - 10), t, Layers.Live, bold: true, note: note)); d.Add(Txt(new P2(tx, py - 14.8), "kliko që të zbatohet", Layers.SoftText, note: note)); });
        }
        y -= H + 4; double lx = 0; void Say(string t, string lay, bool bold = false) { double tw = TextMetrics.Width(t, Ts, bold); if (lx > 0 && lx + tw > w) { lx = 0; y -= 4.6; } d.Add(Txt(new P2(lx, y), t, lay, bold: bold)); lx += tw + 6; }
        if (D is { LegsB: > 0 } dd) Say($"Këmbë: {dd.LegsB} përgjatë b · {dd.LegsH} përgjatë h", Layers.Text); if (D is { } p) foreach (var c in p.Checks.Where(c => c.Name.StartsWith("ωwd") || c.Name.StartsWith("α·ωwd"))) Say($"{(c.Name.StartsWith("α") ? "α·ωwd" : "ωwd")} {c.Value}", c.Ok ? Layers.Good : Layers.Bad, true); int nl = Sec.Steel is null ? Loose().Count : 0; if (nl > 0) Say(nl == 1 ? "1 shufër nuk mbahet nga stafat" : $"{nl} shufra nuk mbahen nga stafat", Layers.Bad, true); high = -y + 3; return d;
    }

    // ================================================================== mbi pamje, gjatë punës

    /// <summary>Çfarë po vizatohet te prerja: shufra që vihet me largësitë e saj, shufrat e klikuara të stafës dhe krahu i radhës.</summary>
    public Sheet SectionOverlay(SecMap m)
    {
        var d = new Sheet("mbi"); if (Locked.Length > 0) return d;
        if (_at is { } p && (_tool == ColTool.Bar || _drag is { Kind: "shufra" }))
        {
            int? mv = _drag?.I; int dia = mv is { } k0 ? Sb.DiaOf(k0) : _dia; double r = Math.Max(1.1, dia / 2.0 * m.K); foreach (var q in mv is null ? Seats(p) : new List<P2> { p }) d.Add(new Circle(m.At(q), r + 0.4, Free(q, dia, mv is { } own ? new[] { own } : null) ? Layers.Live : Layers.Bad, true));
            var (a, b) = Around(p, mv); foreach (int o in new[] { a, b }.Where(o => o >= 0).Distinct())
            {
                double len = (Sb.Pos[o] - p).Len; if (len < 15) continue; bool ok = len <= MaxGap + 5; var n = Out((Sb.Pos[o] + p) / 2); var e = m.At(Sb.Pos[o]) + n * (Away(Sb.Pos[o], n) * m.K + 3); var f = m.At(p) + n * (Away(p, n) * m.K + 3); d.Add(new Line(e, f, ok ? Layers.Good : Layers.Bad)); d.Add(Txt((e + f) / 2 + n * 2.6, ok ? Num.Cm(len) : $"{Num.Cm(len)} > {Num.Cm(MaxGap)}", ok ? Layers.Good : Layers.Bad, HA.Center, true, Math.Abs(n.X) < 0.7 ? 0 : Math.PI / 2));
            }
            return d;
        }
        if (_over >= 0 && (_tool is ColTool.Loop or ColTool.Poly or ColTool.Tie)) d.Add(new Circle(m.At(Sb.Pos[_over]), Math.Max(1.1, Sb.DiaOf(_over) / 2.0 * m.K) + 1.2, Layers.Live));
        if (_picks.Count == 0) return d; var pts = _picks.Select(k => Sb.Pos[k]).ToList(); var to = _over >= 0 ? Sb.Pos[_over] : _at;
        if (_tool == ColTool.Loop && _over >= 0 && Box4(_picks[0], _over) is { } bx) { var h = ColumnHand.Closed(bx.Select(k => (Sb.Pos[k], (double)Sb.DiaOf(k))).ToList(), Dst, Sec, Cover); DrawHoop(d, h, m, 0, Layers.Live, 0.9, ""); }
        else { var line = pts.Select(m.At).ToList(); if (to is { } t) line.Add(m.At(t)); if (line.Count > 1) d.Add(new PLine(line, false, Layers.Live, 0.6)); if (_tool == ColTool.Poly && pts.Count > 1 && to is { }) d.Add(new Line(line[^1], line[0], Layers.LiveDash)); }
        for (int i = 0; i < pts.Count; i++) Bubble(d, m.At(pts[i]) + (Sec.Bounds.Center - pts[i]).Unit * 5, $"{i + 1}", 2.0, Layers.Live); return d;
    }
    /// <summary>Kufiri që tërhiqet ose vendi ku do ndahet zona, me largësinë nga faqja.</summary>
    public Sheet ElevationOverlay(ColMap m)
    {
        var d = new Sheet("mbi"); foreach (var g in Grips(m)) if (_drag?.Kind != g.Kind) d.Add(new Hatch(new[] { g.At + new P2(-1.1, -1.1), g.At + new P2(1.1, -1.1), g.At + new P2(1.1, 1.1), g.At + new P2(-1.1, 1.1) }, Layers.Live)); if (_at is null || _drag is { Kind: "shufra" } || _drag is null && _tool != ColTool.Zone) return d;
        bool lap = _drag?.Kind == "mbivendosja", bot = lap || (_drag?.Kind ?? (_z < (St.Z0 + Soffit) / 2 ? "poshte" : "lart")) == "poshte"; double y = m.Y(_z), x0 = m.X(SideMin) - 4, x1 = m.X(SideMax) + 4, len = bot ? _z - St.Z0 : Soffit - _z; d.Add(new PLine(new[] { new P2(x0, y), new P2(x1, y) }, false, Layers.Live, 0.7)); string t = $"{(lap ? "mbivendosja " : "")}{Num.Cm(Math.Max(0, len))} cm"; double tw = TextMetrics.Width(t, Ts, true);
        d.Add(new Hatch(new[] { new P2(x0 - tw - 3, y - 2), new P2(x0 - 1, y - 2), new P2(x0 - 1, y + 2), new P2(x0 - tw - 3, y + 2) }, Layers.White)); d.Add(Txt(new P2(x0 - 2, y), t, Layers.Live, HA.Right, true)); return d;
    }
}
