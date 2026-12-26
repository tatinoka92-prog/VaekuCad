using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using static Vk.Core.Edit.ColumnBench;
using Sheet = Vk.Core.Drawing.Drawing;

namespace Vk.Core.Edit;

/// <summary>Si kthehen koordinatat e murit (u përgjatë tij, kuota z) në njësitë e pamjes; prerja në plan ka të njëjtin X, me boshtin te PlanY.</summary>
public sealed record WallMap(double X0, double U0, double U1, double Zb, double K, double Kv, double PlanY, double Y0 = 0)
{
    public double X(double u) => X0 + (u - U0) * K;
    public double U(double x) => U0 + (x - X0) / K;
    public double Y(double z) => Y0 + (z - Zb) * K;
    public double Z(double y) => Zb + (y - Y0) / K;
    public P2 At(double u, double z) => new(X(u), Y(z));
    /// <summary>x e kuotave të stafave, ku tërhiqen kufijtë e zonave.</summary>
    public double Right => X(U1) + 14;
}

public sealed partial class WallBench
{
    const double Ts = 2.5, Th = 3.0, Left = 16, Edge = 42;

    // ------------------------------------------------------------------ dritarja përgjatë murit

    double _u0, _u1; bool _whole = true;
    /// <summary>Duket gjithë muri (te muret shumë të gjata pjesa rreth zgjedhjes).</summary>
    public void FitAll() { _whole = true; Version++; Changed?.Invoke(); }
    public bool Whole => _whole;
    public void ZoomAt(double u, double f)
    {
        double len = L.Lw + 600, w = Math.Clamp((_u1 - _u0) / f, 1200, len); if (w >= len - 1) { FitAll(); return; } double t = (u - _u0) / Math.Max(1, _u1 - _u0); _u0 = u - t * w; _u1 = _u0 + w; _whole = false; Hold(); Version++; Changed?.Invoke();
    }
    public void Pan(double du) { if (_whole) return; _u0 += du; _u1 += du; Hold(); Version++; Changed?.Invoke(); }
    void Hold() { double lo = L.Ue0 - 300, hi = L.Ue1 + 300, w = _u1 - _u0; if (w > hi - lo) (_u0, _u1) = (lo, hi); else if (_u0 < lo) (_u0, _u1) = (lo, lo + w); else if (_u1 > hi) (_u0, _u1) = (hi - w, hi); }
    void Window(double room)
    {
        if (!_whole) { Hold(); return; } (_u0, _u1) = (L.Ue0 - 300, L.Ue1 + 300); double most = room / 0.011; if (_u1 - _u0 <= most) return;
        double c = Zone is { } z ? (z.Min + z.Max) / 2 : (_u0 + _u1) / 2; (_u0, _u1) = (c - most / 2, c + most / 2); Hold();
    }
    /// <summary>Kuotat që duken: kati me pak nga kati poshtë (ose themeli) dhe sipër.</summary>
    (double Bot, double Top) Range => (St.Z0 - (_i == 0 ? Math.Clamp(S.FoundTop - S.FoundBot + 150, 450, 1100) : Math.Clamp(Pl.Levels[_i - 1].St.SlabDepth + 250, 400, 900)), St.Z1 + (_i == Pl.Levels.Count - 1 ? 200 : 500));
    double CutZ => St.Z0 + Math.Min(1000, St.Height / 2);

    internal static (P2 A, P2 B)? Clip(P2 a, P2 b, double x0, double y0, double x1, double y1)
    {
        double t0 = 0, t1 = 1, dx = b.X - a.X, dy = b.Y - a.Y; foreach (var (p, q) in new[] { (-dx, a.X - x0), (dx, x1 - a.X), (-dy, a.Y - y0), (dy, y1 - a.Y) }) { if (Math.Abs(p) < 1e-9) { if (q < 0) return null; continue; } double r = q / p; if (p < 0) t0 = Math.Max(t0, r); else t1 = Math.Min(t1, r); if (t0 > t1) return null; } return (a + (b - a) * t0, a + (b - a) * t1);
    }
    /// <summary>Copat e një vije brenda kutisë (secila me kulmet e saj).</summary>
    static IEnumerable<List<P2>> Clip(IReadOnlyList<P2> q, double x0, double y0, double x1, double y1)
    {
        var cur = new List<P2>(); for (int i = 1; i < q.Count; i++) { if (Clip(q[i - 1], q[i], x0, y0, x1, y1) is not { } s || (s.B - s.A).Len < 0.5 && (q[i] - q[i - 1]).Len > 0.5) { if (cur.Count > 1) yield return cur; cur = new(); continue; } if (cur.Count == 0 || (cur[^1] - s.A).Len > 0.5) { if (cur.Count > 1) yield return cur; cur = new() { s.A }; } cur.Add(s.B); } if (cur.Count > 1) yield return cur;
    }
    internal static List<P2> ClipPoly(IReadOnlyList<P2> poly, double x0, double y0, double x1, double y1)
    {
        var p = poly.ToList(); foreach (var (ax, lim, up) in new[] { (0, x0, true), (0, x1, false), (1, y0, true), (1, y1, false) })
        {
            var r = new List<P2>(); double V(P2 q) => (ax == 0 ? q.X : q.Y) - lim; bool In(P2 q) => up ? V(q) >= 0 : V(q) <= 0; for (int i = 0; i < p.Count; i++) { var a = p[i]; var b = p[(i + 1) % p.Count]; if (In(a)) r.Add(a); if (In(a) != In(b)) r.Add(a + (b - a) * (V(a) / (V(a) - V(b)))); } p = r; if (p.Count == 0) break;
        }
        return p;
    }
    /// <summary>Ku e pret rrafshi z secilën shufër të bashkësisë (edhe te muri me hark).</summary>
    static List<P3> CutAt(RebarSet x, double z)
    {
        var res = new List<P3>(); for (int n = 0; n < Math.Max(1, x.Count); n++) { var c = x.CurveAt(n); for (int i = 1; i < c.Count; i++) { var a = c[i - 1]; var b = c[i]; if (Math.Abs(a.Z - b.Z) < 1 || (a.Z - z) * (b.Z - z) > 0 || b.Z == z) continue; double t = (z - a.Z) / (b.Z - a.Z); res.Add(new P3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, z)); } } return res;
    }
    internal static P2[] Rect(double x0, double y0, double x1, double y1) => new[] { new P2(x0, y0), new P2(x1, y0), new P2(x1, y1), new P2(x0, y1) };
    static void Plate(Sheet d, P2 c, string t, string ink, string? note, bool bold = false) { double w = TextMetrics.Width(t, Ts, bold) / 2 + 1.2; d.Add(new Hatch(Rect(c.X - w, c.Y - 2, c.X + w, c.Y + 2), Layers.White) { Note = note }); d.Add(Txt(c, t, ink, HA.Center, bold, note: note)); }
    /// <summary>Kuotë horizontale te y, me shkrimin sipër saj.</summary>
    internal static void HDim(Sheet d, double x0, double x1, double y, string t, string ink = Layers.Text) { d.Add(new Line(new P2(x0, y), new P2(x1, y), Layers.Dim)); foreach (double x in new[] { x0, x1 }) { d.Add(new Line(new P2(x, y - 1.4), new P2(x, y + 1.4), Layers.Dim)); d.Add(new Line(new P2(x - 0.7, y - 0.7), new P2(x + 0.7, y + 0.7), Layers.Text)); } if (TextMetrics.Width(t, Ts) < x1 - x0 + 1) d.Add(Txt(new P2((x0 + x1) / 2, y + 0.7), t, ink, HA.Center, ink == Layers.Bad, va: VA.Bottom)); }

    // ================================================================== shiriti: gjithë muri

    /// <summary>Gjithë muri me katet dhe hapjet, që zgjidhen me klik (Note "kati|i"); katet që marrin ndryshimin kanë shiritin blu.</summary>
    public Sheet Strip(double w, double h)
    {
        var d = new Sheet("muri"); double z0 = St0.Z0, z1 = S.Top, found = 7, k = (h - found - 9) / Math.Max(1, z1 - z0), a0 = S.Storeys.Min(t => t.U0), a1 = S.Storeys.Max(t => t.U1), names = Pl.Levels.Max(q => TextMetrics.Width(q.St.BaseName, Ts, true)), col = Math.Clamp((a1 - a0) * k, 7, Math.Clamp(w - 13.5 - names, 7, 0.36 * w)), x = 5, kx = col / Math.Max(1, a1 - a0); double Y(double z) => found + (z - z0) * k; double X(double u) => x + (u - a0) * kx;
        d.Add(Txt(new P2(0, h), Mark, bold: true, va: VA.Top, h: Th)); double mw = TextMetrics.Width(Mark, Th, true) + 2; if (w - mw > TextMetrics.Width(S.Where, Ts)) d.Add(Txt(new P2(mw, h - 0.3), S.Where, Layers.SoftText, va: VA.Top)); d.Add(new Hatch(Rect(x - 3, found - 4, x + col + 3, found), Layers.Cut)); double last = -99;
        for (int i = 0; i < Pl.Levels.Count; i++)
        {
            var t = Pl.Levels[i].St; bool on = i == _i; double b0 = Y(t.Z0), b1 = Y(t.Z1); string note = $"kati|{i}"; var box = Rect(X(t.U0), b0, X(t.U1), b1); d.Add(new Hatch(Rect(0, b0, w, b1), Layers.White) { Note = note }); d.Add(new Hatch(box, on ? Layers.Spot : Layers.Conc) { Note = note });
            foreach (var o in t.Openings) { var q = Rect(X(Math.Max(o.U0, t.U0)), Y(Math.Max(o.Z0, t.Z0)), X(Math.Min(o.U1, t.U1)), Y(Math.Min(o.Z1, t.Z1))); d.Add(new Hatch(q, Layers.White) { Note = note }); d.Add(new PLine(q, true, on ? Layers.Rebar : Layers.Soft) { Note = note }); } d.Add(new PLine(box, true, on ? Layers.Rebar : Layers.Soft) { Note = note });
            d.Add(new Line(new P2(x - 3, b1), new P2(x + col + 3, b1), Layers.ConcEdge)); if (InScope(i)) d.Add(new PLine(new[] { new P2(x - 4, b0 + 0.6), new P2(x - 4, b1 - 0.6) }, false, Layers.Live, 0.9) { Note = note });
            double y = (b0 + b1) / 2; if (y - last < 3.4 && !on) continue; last = y; d.Add(new Circle(new P2(x + col + 5.4, y), 1.0, State(i) == Status.Fail ? Layers.Bad : HandAt(i) ? Layers.Live : State(i) == Status.Ok ? Layers.Good : Layers.Soft, true) { Note = note }); d.Add(Txt(new P2(x + col + 7.6, y), Cut(t.BaseName, w - x - col - 7.6, on), on ? Layers.Rebar : Layers.Text, bold: on, note: note));
        }
        d.Add(Txt(new P2(0, 1.2), $"{Num.F((z1 - z0) / 1000, "0.0")} m · {Pl.Levels.Count} kate", Layers.SoftText)); return d;
    }
    WallStorey St0 => Pl.Levels[0].St;

    // ================================================================== kati në lartësi

    /// <summary>
    /// Kati në lartësi, parë nga faqja përpara: betoni me hapjet, rrjeta, koloncinat me stafat, hekuri i hapjeve dhe shufrat e vizatuara.
    /// Pjesët mbajnë Note: "rrjeta|0/1", "koloncina|i", "hapja|i", "shufra|id", "zona|i", "kati|i".
    /// </summary>
    public Sheet Elevation(double w, double h, out WallMap map)
    {
        var d = new Sheet("lartesia"); var (zb, zt) = Range; double room = w - Left - Math.Clamp(34 + Math.Max(TextMetrics.Width(St.BaseName, Ts), TextMetrics.Width(St.TopName, Ts)), Edge, 60); Window(room); double k = Math.Min(room / (_u1 - _u0), (h - 7) / (zt - zb)), kv = Math.Clamp(9 / St.T, k, 0.05); double x0 = Left + Math.Max(0, (room - (_u1 - _u0) * k) / 2); var m = map = new WallMap(x0, _u0, _u1, zb, k, kv, 13 + St.T / 2 * kv, Math.Max(0, (h - 7 - (zt - zb) * k) * 0.45)); double X(double u) => m.X(Math.Clamp(u, _u0, _u1)); double Y(double z) => m.Y(Math.Clamp(z, zb, zt));
        d.Add(Txt(new P2(0, h), "NË LARTËSI", bold: true, va: VA.Top, h: Th)); d.Add(Txt(new P2(TextMetrics.Width("NË LARTËSI", Th, true) + 2, h - 0.3), $"{St.BaseName} ÷ {St.TopName} · parë nga {(Pl.Earth < 0 ? "dheu" : Pl.Earth > 0 ? "brenda" : "përpara")}", Layers.SoftText, va: VA.Top)); bool first = _i == 0, last = _i == Pl.Levels.Count - 1;
        // ---- betoni i katit dhe i fqinjëve, me hapjet
        void Body(WallLevel lv, double a, double b, string fill, string? note)
        {
            double u0 = lv.Ue0, u1 = lv.Ue1; if (u1 < _u0 || u0 > _u1) return; d.Add(new Hatch(Rect(X(u0), Y(a), X(u1), Y(b)), fill) { Note = note }); foreach (double u in new[] { u0, u1 }) if (u >= _u0 && u <= _u1) d.Add(new Line(new P2(X(u), Y(a)), new P2(X(u), Y(b)), Layers.ConcEdge));
            if (lv.K != _i) foreach (var o in lv.St.Openings.Where(o => o.Z1 > a && o.Z0 < b && o.U1 > _u0 && o.U0 < _u1)) { var q = Rect(X(o.U0), Y(o.Z0), X(o.U1), Y(o.Z1)); d.Add(new Hatch(q, Layers.White) { Note = note }); d.Add(new PLine(q, true, Layers.Soft)); }
        }
        if (!last) Body(Pl.Levels[_i + 1], St.Z1, zt, Layers.ConcreteFill, $"kati|{_i + 1}"); if (!first) Body(Pl.Levels[_i - 1], zb, St.Z0, Layers.ConcreteFill, $"kati|{_i - 1}"); Body(L, St.Z0, St.Z1, Layers.Conc, null);
        for (int i = 0; i < L.Zones.Count; i++) { var z = L.Zones[i]; if (z.Max > _u0 && z.Min < _u1) d.Add(new Hatch(Rect(X(Math.Max(z.Min, L.Ue0)), Y(St.Z0), X(Math.Min(z.Max, L.Ue1)), Y(St.Z1)), i == Z ? Layers.Spot : Layers.Conc) { Note = $"koloncina|{i}" }); }
        // muret që takojnë këtë mur: trashësia e tyre me vija të buta
        foreach (var j in Crossings()) foreach (double u in new[] { j.A, j.B }) if (u > Math.Max(_u0, L.Ue0 + 5) && u < Math.Min(_u1, L.Ue1 - 5)) d.Add(new Line(new P2(X(u), Y(St.Z0)), new P2(X(u), Y(St.Z1)), Layers.Soft));
        foreach (var c in St.Columns) if (c.U1 > _u0 && c.U0 < _u1) { d.Add(new Hatch(Rect(X(c.U0), Y(St.Z0), X(c.U1), Y(St.Z1)), Layers.Cut)); foreach (double u in new[] { c.U0, c.U1 }) d.Add(new Line(new P2(X(u), Y(St.Z0)), new P2(X(u), Y(St.Z1)), Layers.ConcEdge)); }
        void Slab(double z1, double depth, bool found)
        {
            double a = X(L.Ue0) - (L.Ue0 > _u0 ? 6 : 0), b = X(L.Ue1) + (L.Ue1 < _u1 ? 6 : 0); d.Add(new Hatch(Rect(a, Y(z1 - depth), b, Y(z1)), Layers.Cut)); foreach (double z in new[] { z1 - depth, z1 }) if (z > zb) d.Add(new Line(new P2(a, Y(z)), new P2(b, Y(z)), Layers.ConcEdge)); if (found) foreach (double x in new[] { a, b }) d.Add(new Line(new P2(x, Y(z1 - depth)), new P2(x, Y(z1)), Layers.ConcEdge));
        }
        if (first) Slab(S.OnWall ? St.Z0 : S.FoundTop, S.OnWall ? 0 : S.FoundTop - S.FoundBot, true); else Slab(St.Z0, Pl.Levels[_i - 1].St.SlabDepth, false); Slab(St.Z1, St.SlabDepth, false);
        // ---- hapjet
        foreach (var o in Holes)
        {
            if (o.O.U1 < _u0 || o.O.U0 > _u1) continue; bool on = o.I == Hole; string note = $"hapja|{o.I}"; var q = Rect(X(o.O.U0), Y(Math.Max(o.O.Z0, St.Z0)), X(o.O.U1), Y(Math.Min(o.O.Z1, St.Z1))); d.Add(new Hatch(q, Layers.White) { Note = note }); d.Add(new PLine(q, true, on ? Layers.Live : Layers.ConcEdge, on ? 0.8 : 0.35) { Note = note }); double bw = q[1].X - q[0].X, bh = q[2].Y - q[1].Y; var c = new P2((q[0].X + q[1].X) / 2, (q[0].Y + q[2].Y) / 2);
            d.Add(new Line(q[0], q[2], Layers.Soft) { Note = note }); d.Add(new Line(q[1], q[3], Layers.Soft) { Note = note }); if (bw > TextMetrics.Width(o.Size, Ts, true) + 3 && bh > 6) Plate(d, c, o.Size, on ? Layers.Live : Layers.Text, note, true); else if (bw > 5 && bh > TextMetrics.Width(o.Size, Ts) + 3) d.Add(Txt(c, o.Size, on ? Layers.Live : Layers.Text, HA.Center, true, Math.PI / 2, note: note));
        }
        // ---- hekurat
        var seen = new HashSet<string>(); var late = new List<Prim>();
        foreach (var i in new[] { _i, _i - 1, _i + 1 })
        {
            if (i < 0 || i >= Pl.Levels.Count) continue; bool mine = i == _i;
            foreach (var x in Pl.Levels[i].St.Bars)
            {
                if (x.Part == WallPart.Link || !mine && !WallPart.IsVertical(x.Part)) continue;
                for (int n = 0; n < Math.Max(1, x.Count); n++)
                {
                    var q = x.CurveAt(n).Select(p => new P2(S.Local(new P2(p.X, p.Y)).X, p.Z)).ToList(); double lo = q.Min(p => p.X), hi = q.Max(p => p.X), zl = q.Min(p => p.Y), zh = q.Max(p => p.Y); if (hi < _u0 || lo > _u1 || zh < zb || zl > zt) continue;
                    bool hoop = x.Part is WallPart.Hoop or WallPart.LintelHoop or WallPart.HorHoop; if (hoop) q = zh - zl < 20 ? new() { new P2(lo, zl), new P2(hi, zl) } : new() { new P2((lo + hi) / 2, zl), new P2((lo + hi) / 2, zh) };
                    var (note, lay, wd) = Ink(x, (lo + hi) / 2, (zl + zh) / 2, mine);
                    foreach (var c in Clip(q, _u0, zb, _u1, zt)) if (seen.Add(string.Join(";", c.Select(p => $"{Math.Round(p.X / 4)},{Math.Round(p.Y / 6)}")))) { var pl = new PLine(c.Select(p => m.At(p.X, p.Y)).ToList(), false, lay, wd) { Note = note }; if (lay == Layers.Live) late.Add(pl); else d.Add(pl); }
                }
            }
        }
        foreach (var p in late) d.Add(p);
        // ---- rrjeta: djathtas te rreshti i titullit, që të mos bjerë mbi hekurat; klikohet si vetë shufrat
        {
            string v = Pl.Earth != 0 && DiaV() != DiaV(true) ? $"vertikale {Pl.VText(St, -Pl.Earth)} brenda, {Pl.VText(St, Pl.Earth)} nga dheu" : $"vertikale {Pl.VText(St, 1)}", o = $"horizontale {Pl.HTextOf(St)}"; double xt = w;
            foreach (var (s, i, on) in new[] { (o, 1, Mesh == 'h'), (v, 0, Mesh == 'v') }) { double tw = TextMetrics.Width(s, Ts, on) + 3; string note = $"rrjeta|{i}"; d.Add(new Hatch(Rect(xt - tw, h - 4, xt, h + 0.6), Layers.White) { Note = note }); d.Add(new PLine(Rect(xt - tw, h - 4, xt, h + 0.6), true, on ? Layers.Live : Layers.Soft, on ? 0.6 : 0) { Note = note }); d.Add(Txt(new P2(xt - tw / 2, h - 1.7), s, on ? Layers.Live : Layers.Text, HA.Center, on, note: note)); xt -= tw + 2; }
        }
        // ---- kuotat: lartësia majtas, zonat e stafave djathtas
        VDim(d, x0 - 6 + (L.Ue0 > _u0 ? (L.Ue0 - _u0) * k * 0.5 : 0) - 3, Y(St.Z0), Y(St.Z1), Num.Cm(St.Height), false); double xr = m.Right;
        if (L.Zones.Count > 0)
        {
            var s = Steps; double a = St.Z0, b = St.Z0 + Free; var parts = new List<(int I, double A, double B, double S)>(); if (s.Bot >= Free - 60 && s.Top < 1) parts.Add((0, a, b, s.S1)); else { if (s.Bot > 50) parts.Add((0, a, a + s.Bot, s.S1)); parts.Add((1, a + Math.Max(0, s.Bot), b - Math.Max(0, s.Top), s.S2)); if (s.Top > 50) parts.Add((2, b - s.Top, b, s.S1)); }
            foreach (var q in parts.Where(q => q.B - q.A > 40)) { bool on = Comb >= 0 && (Comb == 1) == (q.I == 1); d.Add(new Hatch(Rect(xr - 3, Y(q.A), xr + 13, Y(q.B)), Layers.White) { Note = $"zona|{q.I}" }); VDim(d, xr, Y(q.A), Y(q.B), Num.Cm(q.B - q.A), true, $"Ø{DiaS}/{Num.F(q.S / 10, "0.#")}", on ? Layers.Live : Layers.Text, $"zona|{q.I}"); }
            if (Comb >= 0 && Locked.Length == 0) { if (s.Bot > 50 && s.Bot < Free - 60) d.Add(new Line(new P2(X(L.Ue0), Y(a + s.Bot)), new P2(xr, Y(a + s.Bot)), Layers.LiveDash)); if (s.Top > 50) d.Add(new Line(new P2(X(L.Ue0), Y(b - s.Top)), new P2(xr, Y(b - s.Top)), Layers.LiveDash)); }
        }
        foreach (var (z, nm) in new[] { (St.Z0, St.BaseName), (St.Z1, St.TopName) }) { double x = xr + 16, y = Y(z); d.Add(new PLine(new[] { new P2(x, y), new P2(x + 1.5, y + 2.2), new P2(x - 1.5, y + 2.2) }, true, Layers.Text)); d.Add(new Line(new P2(x - 1.5, y), new P2(Math.Min(w, x + 14), y), Layers.Dim)); d.Add(Txt(new P2(x + 2.6, y + 2.2), Num.Level(z), bold: true)); d.Add(Txt(new P2(x + 2.6, y - 2.2), Cut(nm, w - x - 2.6, false), Layers.SoftText)); }
        double yc1 = Y(CutZ); foreach (var (x, s) in new[] { (X(St.Columns.Select(c => c.U0).Append(L.Ue0).Min()), -1), (X(St.Columns.Select(c => c.U1).Append(L.Ue1).Max()), 1) }) { d.Add(new PLine(new[] { new P2(x + s * 0.8, yc1), new P2(x + s * 3.4, yc1) }, false, Layers.Rebar, 0.7)); d.Add(Txt(new P2(x + s * 2.4, yc1 + 2.3), "1", Layers.Rebar, HA.Center, true)); }
        return d;
    }
    /// <summary>Muret që takojnë këtë mur në lartësinë e prerjes: ku e presin (u) dhe nga cila anë dalin.</summary>
    List<(string Mark, double A, double B, int[] Sides)> Crossings()
    {
        var res = new List<(string, double, double, int[])>(); double v0 = St.Off - St.T / 2, v1 = St.Off + St.T / 2; foreach (var o in _near.Where(o => !ReferenceEquals(o, S))) if (o.Storeys.FirstOrDefault(t => t.Z0 < CutZ && t.Z1 > CutZ) is { } t)
        {
            var q = o.Outline(t).Select(S.Local).ToList(); var c = ClipPoly(q, L.Ue0 - 2000, v0 - 30, L.Ue1 + 2000, v1 + 30); if (c.Count < 3) continue; var s = new List<int>(); if (q.Min(p => p.Y) < v0 - 100) s.Add(-1); if (q.Max(p => p.Y) > v1 + 100) s.Add(1); if (s.Count > 0) res.Add((o.Mark, c.Min(p => p.X), c.Max(p => p.X), s.ToArray()));
        }
        return res;
    }
    /// <summary>Ngjyra dhe emri i klikueshëm i një shufre sipas pjesës së murit ku bën punë.</summary>
    (string? Note, string Layer, double Width) Ink(RebarSet x, double u, double z, bool mine)
    {
        if (!mine) return (null, Layers.Soft, 0); if (x.Bar is { Length: > 0 } id) return ($"shufra|{id}", id == Bar ? Layers.Live : Layers.Rebar, id == Bar ? 1.0 : 0.75);
        int zi = L.Zones.FindIndex(o => u > o.Min - 25 && u < o.Max + 25); string? zn = zi >= 0 ? $"koloncina|{zi}" : null;
        switch (x.Part)
        {
            case WallPart.Trim or WallPart.Diag or WallPart.Lintel or WallPart.LintelHoop: { int i = Holes.OrderBy(o => Math.Max(0, Math.Max(o.O.U0 - u, u - o.O.U1)) + Math.Max(0, Math.Max(o.O.Z0 - z, z - o.O.Z1))).Select(o => o.I).FirstOrDefault(-1); bool on = i >= 0 && i == Hole; return (i >= 0 ? $"hapja|{i}" : null, on ? Layers.Live : Layers.Rebar, on ? 0.8 : x.Part == WallPart.LintelHoop ? 0 : 0.45); }
            case WallPart.Hoop: return (zn, zi == Z ? Layers.Rebar : Layers.Hoops, 0); case WallPart.Hor or WallPart.HorHoop or WallPart.HorU or WallPart.Corner: return ("rrjeta|1", Mesh == 'h' ? Layers.Live : Layers.Hoops, Mesh == 'h' ? 0.5 : 0);
            default: { bool end = zi >= 0 && (x.Part == WallPart.EndVert || x.Part == WallPart.Starter); return (end ? zn : "rrjeta|0", !end && Mesh == 'v' && x.Part != WallPart.TopCap ? Layers.Live : Layers.Rebar, end ? 0.5 : Mesh == 'v' ? 0.5 : 0.15); }
        }
    }

    // ================================================================== prerja 1-1 e gjithë murit

    /// <summary>
    /// Prerja në plan poshtë pamjes, me të njëjtin X; trashësia zmadhohet kur muri është i gjatë. Koloncinat (Note "koloncina|i") me
    /// emrat e tyre, vertikalet, muret që takohen dhe zinxhiri i kuotave.
    /// </summary>
    public Sheet Plan(double w, WallMap m, out double high)
    {
        var d = new Sheet("prerja 1-1"); double kv = m.Kv, yc = m.PlanY, half = St.T / 2 * kv, top = yc + half; double X(double u) => m.X(Math.Clamp(u, _u0, _u1)); double V(double v) => yc + (v - St.Off) * kv; high = top + 12.5; var front = new List<(double A, double B, string Mark)>(); var solid = new List<(double A, double B)>(); double x0 = L.Ue0; foreach (var o in L.OpeningsAt(CutZ).OrderBy(o => o.U0)) { if (o.U0 > x0 + 1) solid.Add((x0, o.U0)); x0 = Math.Max(x0, o.U1); } if (L.Ue1 > x0 + 1) solid.Add((x0, L.Ue1));
        d.Add(Txt(new P2(0, high), "PRERJA 1-1", bold: true, va: VA.Top, h: Th)); d.Add(Txt(new P2(TextMetrics.Width("PRERJA 1-1", Th, true) + 2, high - 0.3), $"t = {Num.Cm(St.T)} cm", Layers.SoftText, va: VA.Top));
        foreach (var j in Crossings()) { double a = X(j.A), b = X(j.B); if (b - a < 0.4) continue; foreach (int f in j.Sides) { var q = f > 0 ? Rect(a, top, b, top + 4.5) : Rect(a, yc - half - 4.5, b, yc - half); d.Add(new Hatch(q, Layers.ConcreteFill)); d.Add(new Line(new P2(a, q[0].Y), new P2(a, q[2].Y), Layers.Soft)); d.Add(new Line(new P2(b, q[0].Y), new P2(b, q[2].Y), Layers.Soft)); if (f == j.Sides[^1] && j.Mark.Length > 0) { if (f > 0) d.Add(Txt(new P2((a + b) / 2, top + 5.2), j.Mark, Layers.SoftText, HA.Center, va: VA.Bottom)); else front.Add((a, b, j.Mark)); } } }
        foreach (var (a, b) in solid.Where(q => q.B > _u0 && q.A < _u1)) { var q = Rect(X(a), yc - half, X(b), top); d.Add(new Hatch(q, Layers.Conc)); d.Add(new PLine(q, true, Layers.ConcEdge, 0.35)); }
        foreach (var c in St.Columns.Where(c => c.U1 > _u0 && c.U0 < _u1)) { var q = Rect(X(c.U0), Math.Max(V(c.V0), yc - half - 4), X(c.U1), Math.Min(V(c.V1), top + 4)); d.Add(new Hatch(q, Layers.Cut)); d.Add(new PLine(q, true, Layers.ConcEdge)); }
        for (int i = 0; i < L.Zones.Count; i++)
        {
            var z = L.Zones[i]; if (z.Max < _u0 || z.Min > _u1) continue; bool on = i == Z; string note = $"koloncina|{i}"; var q = Rect(X(z.Min), V(Pl.VHoop(St, -1, DiaS)), X(z.Max), V(Pl.VHoop(St, 1, DiaS))); d.Add(new Hatch(Rect(X(z.Min), yc - half + 0.2, X(z.Max), top - 0.2), on ? Layers.Spot : Layers.Conc) { Note = note }); d.Add(new PLine(q, true, on ? Layers.Live : Layers.Rebar, on ? 0.7 : 0.4) { Note = note });
        }
        foreach (int f in new[] { -1, 1 }) foreach (var (a, b) in solid.Where(q => q.B > _u0 && q.A < _u1)) { double y = V(Pl.VHor(St, f)); d.Add(new Line(new P2(X(a) + 0.4, y), new P2(X(b) - 0.4, y), Mesh == 'h' ? Layers.Live : Layers.Hoops) { Note = "rrjeta|1" }); }
        foreach (var x in St.Bars.Where(x => WallPart.IsVertical(x.Part) || x.Part == WallPart.Own))
            foreach (var p in CutAt(x, CutZ))
            {
                var q = S.Local(new P2(p.X, p.Y)); if (q.X < _u0 || q.X > _u1) continue; int zi = L.Zones.FindIndex(o => q.X > o.Min - 5 && q.X < o.Max + 5); bool own = x.Bar is { Length: > 0 }, on = own ? x.Bar == Bar : zi < 0 && Mesh == 'v';
                d.Add(new Circle(new P2(X(q.X), V(q.Y)), Math.Max(0.55, x.Dia / 2.0 * m.K), on ? Layers.Live : Layers.Rebar, true) { Note = own ? $"shufra|{x.Bar}" : zi >= 0 ? $"koloncina|{zi}" : "rrjeta|0" });
            }
        // emrat e koloncinave nën to, pa përplasje; i zgjedhuri gjithmonë
        var names = L.Zones.Select((z, i) => (I: i, C: (X(z.Min) + X(z.Max)) / 2, T: ZoneText(z), In: z.Max > _u0 && z.Min < _u1)).Where(t => t.In).ToList(); var spots = new List<(double A, double B, int Row)>();
        foreach (var t in names.OrderBy(t => t.I == Z ? 0 : 1).ThenBy(t => t.C)) { double tw = TextMetrics.Width(t.T, Ts, t.I == Z) / 2 + 1, c = Math.Clamp(t.C, tw, w - tw); foreach (int row in new[] { 0, 1 }) { if (spots.Any(s => s.Row == row && s.A < c + tw && s.B > c - tw)) continue; spots.Add((c - tw, c + tw, row)); d.Add(Txt(new P2(c, yc - half - (row == 0 ? 2.6 : 5.8)), t.T, t.I == Z ? Layers.Live : Layers.Text, HA.Center, t.I == Z, note: $"koloncina|{t.I}")); break; } }
        // emri i murit që vjen nga përpara: aty ku nuk bie mbi emrat e koloncinave
        foreach (var (a, b, mark) in front)
        {
            double tw = TextMetrics.Width(mark, Ts) / 2 + 1; foreach (var (row, c) in new[] { (1, (a + b) / 2), (1, b + tw), (1, a - tw), (0, b + tw), (0, a - tw) }) if (c - tw >= 0 && c + tw <= w && !spots.Any(s => s.Row == row && s.A < c + tw && s.B > c - tw)) { spots.Add((c - tw, c + tw, row)); d.Add(Txt(new P2(c, yc - half - (row == 0 ? 2.6 : 5.8)), mark, Layers.SoftText, HA.Center)); break; }
        }
        // kuotat e pjesëve: kur pamja është e zmadhuar, vija pritet te pamja, por numri është gjatësia e vërtetë
        var cuts = new List<double> { L.Ue0, L.Ue1 }; foreach (var o in Holes) foreach (double u in new[] { o.O.U0, o.O.U1 }) if (u > cuts[0] + 20 && u < cuts[1] - 20) cuts.Add(u); cuts = cuts.Distinct().OrderBy(u => u).ToList();
        for (int i = 1; i < cuts.Count; i++) { double a = Math.Max(cuts[i - 1], _u0), b = Math.Min(cuts[i], _u1); if (b - a > 20) HDim(d, X(a), X(b), 1.6, Num.Cm(cuts[i] - cuts[i - 1])); } return d;
    }

    // ================================================================== koloncina e zmadhuar

    /// <summary>
    /// Koloncina e zgjedhur në përmasa të vërteta me muret që takohen: këtu vihen rreshtat dhe stafat. Note "rresht|k", "stafa|i" (−1 e
    /// jashtmja), "propozim|". Poshtë hapat e rreshtave: me të kuq kur rreshtat e mbajtur janë më larg se kufiri i EC8 dhe koloncina duhet ngujuar (νd > 0.15).
    /// </summary>
    public Sheet ZoneView(double w, double h, out SecMap map)
    {
        var d = new Sheet("koloncina"); var z = Zone; d.Add(Txt(new P2(0, h), "KOLONCINA", bold: true, va: VA.Top, h: Th)); if (z is null || z.Bars.Count == 0) { map = new SecMap(new P2(w / 2, h / 2), new P2(0, 0), 0.1); d.Add(Txt(new P2(TextMetrics.Width("KOLONCINA", Th, true) + 2, h - 0.3), "Ky kat nuk ka koloncinë: shtoje me ikonën \"Koloncinë\".", Layers.SoftText, va: VA.Top)); return d; }
        d.Add(Txt(new P2(TextMetrics.Width("KOLONCINA", Th, true) + 2, h - 0.3), Cut($"{Z + 1} nga {L.Zones.Count} · {ZoneText(z)} · Ø{DiaS}/{Num.F(Steps.S1 / 10, "0.#")} · {ZoneName(z)}", w - TextMetrics.Width("KOLONCINA", Th, true) - 3, false), va: VA.Top)); double side = Math.Max(St.T * 0.75, 160), a = z.Min - side, b = z.Max + side, v0 = St.Off - St.T / 2 - side, v1 = St.Off + St.T / 2 + side; double k = Math.Min(Math.Min((w - 14) / (b - a), (h - 25) / (v1 - v0)), 0.3);
        var m = map = new SecMap(new P2(w / 2 + 3, (h - 7 - 14) / 2 + 13), new P2((a + b) / 2, (v0 + v1) / 2), k); List<P2> Go(IEnumerable<P2> q) => q.Select(m.At).ToList();
        // ---- betoni i mureve dhe kolonave që duken
        var polys = new List<List<P2>>(); foreach (var o in _near) foreach (var t in o.Storeys.Where(t => t.Z0 < CutZ && t.Z1 > CutZ)) { var lv = _plans[o].LevelOf(t); double x0 = lv.Ue0, x1 = lv.Ue1, x = x0; foreach (var (p, q) in t.Openings.Where(q => q.Z0 <= CutZ && q.Z1 >= CutZ).OrderBy(q => q.U0).Select(q => (q.U0, q.U1)).Append((x1, x1))) { if (p > x + 1) polys.Add(WallCorners.Outline(o, t, x, p, Math.Abs(x - x0) < 1, Math.Abs(p - x1) < 1).Select(S.Local).ToList()); x = Math.Max(x, q); } } foreach (var c in St.Columns) polys.Add(Rect(c.U0, c.V0, c.U1, c.V1).ToList());
        foreach (var q in polys) { var c = ClipPoly(q, a, v0, b, v1); if (c.Count > 2) d.Add(new Hatch(Go(c), Layers.Conc)); } foreach (var (p, q) in WallSheet.UnionEdges(polys)) if (Clip(p, q, a, v0, b, v1) is { } s) d.Add(new Line(m.At(s.A), m.At(s.B), Layers.ConcEdge));
        // ---- horizontalet, stafat dhe shufrat siç janë te modeli, në lartësinë e prerjes
        var links = Links(); double hook = Math.Clamp(_r.StirrupHook(DiaS) * k, 1.8, 9), e = (DiaE + DiaS) / 2.0 + 4; var seen = new HashSet<string>();
        foreach (var o in _near.OrderBy(o => ReferenceEquals(o, S) ? 1 : 0)) foreach (var t in o.Storeys.Where(t => t.Z0 < CutZ && t.Z1 > CutZ)) foreach (var x in t.Bars.Where(x => x.Part is WallPart.Hoop or WallPart.Hor or WallPart.HorHoop or WallPart.HorU or WallPart.Corner or WallPart.Own).OrderBy(x => x.Part == WallPart.Hoop ? 1 : 0))
        {
            if (CutAt(x, CutZ).Count > 0) continue; int n = Enumerable.Range(0, Math.Max(1, x.Count)).OrderBy(i => Math.Abs(x.CurveAt(i)[0].Z - CutZ)).First(); var c3 = x.CurveAt(n); if (Math.Abs(c3[0].Z - CutZ) > Math.Max(210, x.Spacing)) continue; var c = c3.Select(p => S.Local(new P2(p.X, p.Y))).ToList(); if (!seen.Add(x.Part + string.Join(";", c.Select(p => $"{Math.Round(p.X / 6)},{Math.Round(p.Y / 6)}")))) continue; var bx = Geo.BoundsOf(c); if (bx.MaxX < a || bx.MinX > b || bx.MaxY < v0 || bx.MinY > v1) continue;
            if (x.Part != WallPart.Hoop) { foreach (var q in Clip(c, a, v0, b, v1)) d.Add(new PLine(Go(q), false, Mesh == 'h' && ReferenceEquals(o, S) ? Layers.Live : Layers.Hoops, 0.25)); continue; }
            bool mine = ReferenceEquals(o, S) && bx.MaxX > z.Min - 30 && bx.MinX < z.Max + 30; int li = -2; if (mine) { li = links.FindIndex(q => q.B - q.A < 1 ? c.Count == 2 && Math.Abs((c[0].X + c[1].X) / 2 - q.A) < 40 : c.Count > 2 && Math.Abs(q.A - e + 4 - bx.MinX) < 14 && Math.Abs(q.B + e - 4 - bx.MaxX) < 14); if (li < 0) li = -1; }
            bool on = li >= 0 && li == Link; string lay = on ? Layers.Live : mine ? Layers.Rebar : Layers.Hoops; string? note = mine ? $"stafa|{li}" : null; double wd = on ? 1.0 : li == -1 ? 0.65 : 0.45; if (c.Count == 2) { d.Add(new PLine(Hoop.TiePath(m.At(c[0]), m.At(c[1]), (DiaE + DiaS) / 2.0 * k, Math.Max(hook, 2.2)), false, lay, wd) { Note = note }); continue; }
            var one = new Sheet("s"); var ring = Go(c); if ((ring[0] - ring[^1]).Len < 0.05) ring.RemoveAt(ring.Count - 1); bool cut = bx.MinX < a || bx.MaxX > b || bx.MinY < v0 || bx.MaxY > v1; if (cut) foreach (var q in Clip(c, a, v0, b, v1)) one.Add(new PLine(Go(q), false, lay, wd)); else { one.Add(new PLine(ring, true, lay, wd)); ColumnSheet.Hooks(one, ring, false, hook); }
            foreach (var p in one.Items) d.Add(p switch { PLine l => l with { Layer = lay, Note = note }, Line l => l with { Layer = lay, Note = note }, _ => p });
        }
        var rows = Rows(); foreach (var o in _near) foreach (var t in o.Storeys.Where(t => t.Z0 < CutZ && t.Z1 > CutZ)) foreach (var x in t.Bars.Where(x => WallPart.IsVertical(x.Part) || x.Part == WallPart.Own)) foreach (var p in CutAt(x, CutZ))
        {
            var q = S.Local(new P2(p.X, p.Y)); if (q.X < a || q.X > b || q.Y < v0 || q.Y > v1) continue; bool own = x.Bar is { Length: > 0 }; int row = ReferenceEquals(o, S) && !own ? rows.FindIndex(u => Math.Abs(u - q.X) < 14) : -1; bool on = row >= 0 && row == Row || own && x.Bar == Bar; double r = Math.Max(0.9, x.Dia / 2.0 * k); string? note = row >= 0 ? $"rresht|{row}" : own ? $"shufra|{x.Bar}" : null; d.Add(new Circle(m.At(q), r, on ? Layers.Live : Layers.Rebar, true) { Note = note }); if (on) d.Add(new Circle(m.At(q), r + 0.9, Layers.Live) { Note = note });
        }
        if (Proposal is { } pr && _first < 0 && _tool == WallTool.Select) foreach (double u in pr.Rows) foreach (int f in new[] { -1, 1 }) d.Add(new Circle(m.At(new P2(u, Pl.VVert(St, f, true))), Math.Max(0.9, DiaE / 2.0 * k), Layers.Live) { Note = "propozim|" });
        // ---- hapat e rreshtave poshtë, gjatësia lc sipër tyre
        var held = HeldRows(); double max = Eurocode.MaxRestrainedDistance(_r.Class), yd = m.At(new P2(0, v0)).Y - 5; for (int i = 1; i < rows.Count; i++) HDim(d, m.At(new P2(rows[i - 1], 0)).X, m.At(new P2(rows[i], 0)).X, yd, Num.Cm5(rows[i] - rows[i - 1]), Layers.Text);
        for (int i = 1; i < held.Count; i++) if (Strict && held[i] - held[i - 1] > max + 5) HDim(d, m.At(new P2(held[i - 1], 0)).X, m.At(new P2(held[i], 0)).X, yd - 5.6, $"{Num.Cm(held[i] - held[i - 1])} > {Num.Cm(max)}", Layers.Bad); if (z.Lc > 0) { int into = WallDetailer.In(z); double f = z.End.Face, g = into > 0 ? f + z.Lc : into < 0 ? f - z.Lc : f + z.Lc / 2; if (into == 0) f -= z.Lc / 2; if (z.End.Kind != EndKind.CornerOwn && z.Bend is null) HDim(d, m.At(new P2(Math.Min(f, g), 0)).X, m.At(new P2(Math.Max(f, g), 0)).X, m.At(new P2(0, v1)).Y + 1.2, $"lc = {Num.Cm(z.Lc)}"); }
        double fy = m.At(new P2(0, St.Off - St.T / 2)).Y, ty = m.At(new P2(0, St.Off + St.T / 2)).Y; d.Add(Txt(new P2(2.2, fy), Pl.Earth < 0 ? "dheu" : Pl.Earth > 0 ? "brenda" : "përpara", Layers.SoftText)); d.Add(Txt(new P2(2.2, ty), Pl.Earth > 0 ? "dheu" : Pl.Earth < 0 ? "brenda" : "mbrapa", Layers.SoftText)); return d;
    }

    /// <summary>Kur rreshtat e mbajtur nga stafat janë më larg se kufiri: stafat e programit mbi të njëjtët rreshta, ose më shumë rreshta.</summary>
    public (string Text, List<double> Rows, bool Add)? Proposal
    {
        get
        {
            if (Locked.Length > 0 || !Strict || Zone is not { } z || z.Bend is not null || z.Bars.Count < 2) return null; var (gap, max) = Held(); if (gap <= max + 5) return null; var r = Rows(); double step = r.Zip(r.Skip(1), (a, b) => b - a).Max(); if (step <= max + 5) return ("stafa mbi çdo rresht të lirë", new(), false); int n = (int)Math.Ceiling((r[^1] - r[0]) / max - 1e-9) + 1; if (n > 20) return null; return ($"{n} rreshta ({2 * n}Ø{DiaE}) çdo {Num.Cm5((r[^1] - r[0]) / (n - 1))} cm", Enumerable.Range(1, n - 2).Select(i => r[0] + (r[^1] - r[0]) * i / (n - 1)).ToList(), true);
        }
    }
    public bool Accept()
    {
        if (Proposal is not { } p) return false; if (!p.Add) return EditLinks("Stafat e programit", (l, lv, o) => { l.Clear(); l.AddRange(WallDetailer.FullLinks(Pl, lv, o, _r)); return null; }); int n = p.Rows.Count + 2; if (Zone is { } z && Hand?.Bounds.FirstOrDefault(b => b.Ties is not null && b.In == WallDetailer.In(z) && Math.Abs(HandWall.U(St, b.U, b.End) - z.End.Face) <= 120) is null) return SetRows(n);
        return SetRows(n) && (Proposal is not { Add: false } || Accept());
    }

    // ================================================================== kartelat e stafave

    /// <summary>Stafat e koloncinës, një kartelë për secilën (Note "stafa|i"), propozimi dhe largësia e mbajtur; <paramref name="high"/> = lartësia.</summary>
    public Sheet Cards(double w, out double high)
    {
        var d = new Sheet("stafat"); high = 6; if (Zone is not { } z || z.Bars.Count < 2) return d; const double H = 17, pic = 17; double x = 0, y = -5.5; d.Add(Txt(new P2(0, 0), "STAFAT E KOLONCINËS", bold: true, va: VA.Top, h: Th)); var rows = Rows(); var links = Links(); double e = (DiaE + DiaS) / 2.0, va = Pl.VHoop(St, -1, DiaS), vb = Pl.VHoop(St, 1, DiaS), k = Math.Min(pic / Math.Max(z.Max - z.Min, 1), (H - 5) / Math.Max(vb - va, 1)); int free = rows.Count;
        void Card(string t, string sub, string note, bool on, bool dash, double ua, double ub, bool tie, List<double>? more = null, List<(double A, double B)>? many = null)
        {
            double cw = pic + 8 + Math.Max(TextMetrics.Width(t, Ts, true), TextMetrics.Width(sub, Ts)); if (x > 0 && x + cw > w) { x = 0; y -= H + 2; } d.Add(new Hatch(Rect(x, y - H, x + cw, y), Layers.White) { Note = note }); d.Add(new PLine(Rect(x, y - H, x + cw, y), true, dash ? Layers.LiveDash : on ? Layers.Live : Layers.Soft, on ? 0.7 : 0) { Note = note });
            var c = new P2(x + 2.5 + pic / 2, y - H / 2); P2 At(double u, double v) => c + new P2((u - (z.Min + z.Max) / 2) * k, (v - (va + vb) / 2) * k); string lay = on || dash ? Layers.Live : Layers.Rebar; if (dash) { foreach (double u in rows.Where(u => more is not { Count: > 0 } || u == rows[0] || u == rows[^1]).Concat(more ?? new())) foreach (int f in new[] { -1, 1 }) d.Add(new Circle(At(u, Pl.VVert(St, f, true)), 0.5, lay, true) { Note = note }); foreach (var (a, b) in (many ?? new()).Append((z.Min + e, z.Max - e))) d.Add<Prim>(b - a < 1 ? new Line(At(a, va), At(a, vb), lay) { Note = note } : new PLine(new[] { At(a - e, va), At(b + e, va), At(b + e, vb), At(a - e, vb) }, true, lay, 0.35) { Note = note }); } else if (ub > ua + 1 || tie) { foreach (double u in rows) foreach (int f in new[] { -1, 1 }) d.Add(new Circle(At(u, Pl.VVert(St, f, true)), 0.5, Layers.Hoops, true) { Note = note }); d.Add(tie ? new PLine(Hoop.TiePath(At(ua, Pl.VVert(St, -1, true)), At(ua, Pl.VVert(St, 1, true)), Math.Max(0.7, e * k), 1.2), false, lay, 0.5) { Note = note } : new PLine(new[] { At(ua, va), At(ub, va), At(ub, vb), At(ua, vb) }, true, lay, 0.5) { Note = note }); }
            d.Add(Txt(new P2(x + pic + 5, y - H / 2 + 2.4), t, on || dash ? Layers.Live : Layers.Text, bold: true, note: note)); d.Add(Txt(new P2(x + pic + 5, y - H / 2 - 2.4), sub, on || dash ? Layers.Live : Layers.SoftText, note: note)); x += cw + 2;
        }
        Card("E jashtme", z.Bend is not null ? $"Ø{DiaS} · me kthesën" : $"Ø{DiaS} · {Num.Cm(z.Max - z.Min + DiaS)}×{Num.Cm(vb - va + DiaS)}", "stafa|-1", false, false, z.Min, z.Max, false);
        for (int i = 0; i < links.Count; i++) { var (a, b) = links[i]; int ra = rows.FindIndex(u => Math.Abs(u - a) < 2) + 1, rb = rows.FindIndex(u => Math.Abs(u - b) < 2) + 1; bool tie = b - a < 1; Card(tie ? "Stafë C" : "E mbyllur", tie ? $"Ø{DiaS} · rreshti {ra}" : $"Ø{DiaS} · rreshtat {ra}–{rb}", $"stafa|{i}", i == Link, false, tie ? a : a - e, tie ? a : b + e, tie); }
        if (Proposal is { } p) Card("Propozim", p.Text, "propozim|", false, true, 0, 0, false, p.Rows, p.Add ? null : WallDetailer.FullLinks(Pl, L, z, _r)); y -= H + 4; var (gap, max) = Held(); bool ok = gap <= max + 5, bad = !ok && Strict; string s = $"Rreshtat e mbajtur nga stafat: çdo {Num.Cm5(gap)} cm{(Strict ? $" {(ok ? "≤" : ">")} {Num.Cm(max)} cm" : "")}"; d.Add(Txt(new P2(0, y), s, bad ? Layers.Bad : Strict ? Layers.Good : Layers.Text, bold: bad)); double lx = TextMetrics.Width(s, Ts, bad) + 6;
        foreach (var c in Check(_i).Lines.Where(c => c.Name.Contains("ωwd") || c.Name.StartsWith("Gjatësia e skajit"))) { string t = c.Value.StartsWith("νd") ? c.Value : $"{(c.Name.StartsWith("Ngujimi") ? "α·ωwd" : c.Name.StartsWith("ωwd") ? "ωwd" : "lc")} {c.Value}"; double tw = TextMetrics.Width(t, Ts); if (lx + tw > w) { lx = 0; y -= 4.6; } d.Add(Txt(new P2(lx, y), t, c.Ok ? Layers.Good : Layers.Bad)); lx += tw + 6; }
        high = -y + 3; return d;
    }

    // ================================================================== mbi pamje, gjatë punës

    static void Tag(Sheet d, P2 c, string t) { double w = TextMetrics.Width(t, Ts, true) / 2 + 1.2; d.Add(new Hatch(Rect(c.X - w, c.Y - 2.1, c.X + w, c.Y + 2.1), Layers.Live)); d.Add(new Text(c, Ts, t, Layers.White, HA.Center, VA.Middle, 0, true)); }
    static void Handle(Sheet d, P2 c) => d.Add(new Hatch(Rect(c.X - 1.1, c.Y - 1.1, c.X + 1.1, c.Y + 1.1), Layers.Live));

    /// <summary>Çfarë po vizatohet ose tërhiqet te pamja: vija blu me gjatësinë, kapja, kufiri i zonës.</summary>
    public Sheet ElevationOverlay(WallMap m)
    {
        var d = new Sheet("mbi"); foreach (var g in Grips(m)) if (_drag is null) Handle(d, g.At); double lo = m.X(Math.Max(L.Ue0, _u0)), hi = m.X(Math.Min(L.Ue1, _u1));
        if (_drag is { Kind: "poshte" or "lart" } z && _moved) { double y = m.Y(z.Kind == "poshte" ? St.Z0 + _value : St.Z0 + Free - _value); d.Add(new PLine(new[] { new P2(lo, y), new P2(m.Right, y) }, false, Layers.Live, 0.7)); Tag(d, new P2(m.Right + 8, y), $"{Num.Cm(_value)} cm"); return d; }
        if (_drag is { Kind: "kulm" or "shufra" } && _shape is { } s) { Trace(s, Selected is { Hook0: true }, Selected is { Hook1: true }); return d; }
        if (_uAt is { } ua && _drag is null && _tool is WallTool.Vert or WallTool.Bound && _uAt is not null) { double x = m.X(_uAt.Value); d.Add(new Line(new P2(x, m.Y(St.Z0)), new P2(x, m.Y(St.Z1)), Layers.LiveDash)); return d; }
        if (_at is not { } at) return d;
        if (_tool == WallTool.Zone) { bool low = at.Z < St.Z0 + Free / 2; double y = m.Y(at.Z), len = Num.Round(low ? at.Z - St.Z0 : St.Z0 + Free - at.Z, 50); d.Add(new PLine(new[] { new P2(lo, y), new P2(m.Right, y) }, false, Layers.Live, 0.7)); Tag(d, new P2(m.Right + 8, y), $"{Num.Cm(Math.Max(0, len))} cm"); return d; }
        if (_tool == WallTool.Bound) { double x = m.X(at.U); d.Add(new Line(new P2(x, m.Y(St.Z0)), new P2(x, m.Y(St.Z1)), Layers.LiveDash)); return d; } if (_tool == WallTool.Diag) { if (CornerBar(at.U, at.Z, Math.Max(400, 6 / m.K)) is { } c) Trace(c, false, false); return d; } if (!Lines(_tool)) return d;
        foreach (var (on, a, b) in new[] { (_snap.Length > 0 && _pts.Count == 0, new P2(m.X(at.U), m.Y(St.Z0)), new P2(m.X(at.U), m.Y(St.Z1))) }) if (on && _tool != WallTool.Hor) d.Add(new Line(a, b, Layers.LiveDash)); if (_pts.Count == 0) { d.Add(new Circle(m.At(at.U, at.Z), 0.9, Layers.Live, true)); return d; }
        Trace(_pts.Append(at).ToList(), false, false); return d;
        void Trace(List<(double U, double Z)> q, bool h0, bool h1)
        {
            var line = q.Select(p => m.At(p.U, p.Z)).ToList(); d.Add(new PLine(line, false, Layers.Live, 0.9)); foreach (var p in line) d.Add(new Circle(p, 0.8, Layers.Live, true)); double len = q.Zip(q.Skip(1), Dist).Sum() + (h0 ? WallDetailer.HookLeg(Pl, St, _dia, _r) : 0) + (h1 ? WallDetailer.HookLeg(Pl, St, _dia, _r) : 0); int far = Enumerable.Range(1, line.Count - 1).OrderByDescending(i => (line[i] - line[i - 1]).Len).First(); Tag(d, (line[far] + line[far - 1]) / 2 + new P2(0, Math.Abs(line[far].Y - line[far - 1].Y) < 3 ? 3.4 : 0), $"L = {Num.Cm(len)}");
        }
    }
    public Sheet PlanOverlay(WallMap m)
    {
        var d = new Sheet("mbi"); double half = St.T / 2 * m.Kv; if (_drag is { Kind: "lc" } && Zone is { } z) { double f = z.End.Face, len = _value; int into = WallDetailer.In(z); double a = into < 0 ? f - len : into > 0 ? f : f - len / 2, b = a + len; d.Add(new PLine(Rect(m.X(a), m.PlanY - half, m.X(b), m.PlanY + half), true, Layers.Live, 0.8)); Tag(d, new P2((m.X(a) + m.X(b)) / 2, m.PlanY + half + 3), $"lc = {Num.Cm(len)}"); return d; }
        if (LengthGrip(m) is { } g && _drag is null && g.At.X > m.X(_u0) && g.At.X < m.X(_u1)) Handle(d, g.At); if (_uAt is not { } u || u < L.Ue0 || u > L.Ue1) return d;
        if (_tool == WallTool.Vert) { double e = Pl.CoverIn + _dia / 2.0, x = m.X(Math.Clamp(St.U0 + Num.Round(u - St.U0, 50), L.Ue0 + e, L.Ue1 - e)); foreach (int f in _drag is null ? new[] { _faceAt } : Array.Empty<int>()) d.Add(new Circle(new P2(x, m.PlanY + (Pl.VVert(St, f, false) - St.Off) * m.Kv), 1.3, Layers.Live, true)); } else if (_tool == WallTool.Bound) d.Add(new PLine(Rect(m.X(u) - 200 * m.K, m.PlanY - half, m.X(u) + 200 * m.K, m.PlanY + half), true, Layers.LiveDash)); return d;
    }
    public Sheet ZoneOverlay(SecMap m)
    {
        var d = new Sheet("mbi"); if (Zone is not { } z || z.Bars.Count == 0) return d; var r = Rows(); double e = (DiaE + DiaS) / 2.0, va = Pl.VHoop(St, -1, DiaS), vb = Pl.VHoop(St, 1, DiaS), rad = Math.Max(0.9, DiaE / 2.0 * m.K); void Pair(double u, string lay, double more) { foreach (int f in new[] { -1, 1 }) d.Add(new Circle(m.At(new P2(u, Pl.VVert(St, f, true))), rad + more, lay, more < 1)); }
        double? at = _drag is { Kind: "rresht" } && _moved ? _value : _tool == WallTool.Vert ? _uAt : null; if (at is { } u0)
        {
            Pair(u0, Layers.Live, 0.4); var o = r.Where((_, i) => _drag is null || i != _drag.Value.I).ToList(); double top = m.At(new P2(0, St.Off + St.T / 2)).Y + 3; foreach (var n in new[] { o.Where(x => x < u0).DefaultIfEmpty(double.NaN).Max(), o.Where(x => x > u0).DefaultIfEmpty(double.NaN).Min() }) if (!double.IsNaN(n) && Math.Abs(n - u0) > 15) HDim(d, m.At(new P2(Math.Min(n, u0), 0)).X, m.At(new P2(Math.Max(n, u0), 0)).X, top, Num.Cm5(Math.Abs(n - u0)), Layers.Good); return d;
        }
        if (!OnZone(_tool)) return d; if (_first >= 0 && _first < r.Count) Pair(r[_first], Layers.Live, 1.2); if (_over >= 0 && _over < r.Count) Pair(r[_over], Layers.Live, 1.2); if (_tool == WallTool.Tie && _over >= 0 && _over < r.Count) d.Add(new PLine(Hoop.TiePath(m.At(new P2(r[_over], Pl.VVert(St, -1, true))), m.At(new P2(r[_over], Pl.VVert(St, 1, true))), e * m.K, 3), false, Layers.LiveDash, 0.6));
        if (_tool == WallTool.Loop && _first >= 0 && _over >= 0 && _first != _over && Math.Max(_first, _over) < r.Count) { double a = Math.Min(r[_first], r[_over]) - e, b = Math.Max(r[_first], r[_over]) + e; d.Add(new PLine(new[] { m.At(new P2(a, va)), m.At(new P2(b, va)), m.At(new P2(b, vb)), m.At(new P2(a, vb)) }, true, Layers.LiveDash, 0.6)); } return d;
    }
}
