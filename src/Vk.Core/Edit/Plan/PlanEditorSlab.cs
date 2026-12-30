using System.Globalization;
using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>Si vizatohet soleta e re: polilinjë (vija dhe harqe), drejtkëndësh, rreth, konsol nga një skaj, ose me një klikim: fusha mes trarëve (Bay), gjithë kati (Floor).</summary>
public enum SlabForm { Poly, Rect, Circle, Cantilever, Bay, Floor }

/// <summary>Çfarë bën pika e kapur e konturës: lëviz, shton një kulm te vendi i saj, ose e bën brinjën (kulmin) hark.</summary>
public enum ContourMode { Move, Point, Arc }

/// <summary>Kontura e soletës te redaktori: vizatimi me vija dhe harqe, konsoli, dhe ndryshimi i brinjëve dhe kulmeve.</summary>
public sealed partial class PlanEditor
{
    // ---------------- soleta e re
    public SlabForm SlabForm { get => _form; set { if (_form == value) return; _form = value; Cancel(); Track(); Update(); } }
    SlabForm _form;
    /// <summary>Brinja tjetër e konturës është hark: klikohet fundi, pastaj një pikë e harkut (ose shkruhet rrezja).</summary>
    public bool ArcNext { get; set; }
    /// <summary>Rrezja e harkut te çdo kënd i konturës së re (mm, 0 = kënde të mprehta).</summary>
    public double SlabRound { get; set; }
    /// <summary>Soleta mbi (+) ose nën (−) katin, p.sh. −15 cm (mm).</summary>
    public double SlabDrop { get; set; }
    /// <summary>Konsoli: sa del jashtë faqes së traut ose murit (mm).</summary>
    public double CantOut { get; set; } = 1500;
    /// <summary>Konsoli në gjithë skajin e soletës, jo vetëm mes dy mbështetjeve ku klikohet.</summary>
    public bool CantWhole { get; set; } = true;

    /// <summary>Kufizat e harqeve të konturës që po vizatohet: nga pika i te pika tjetër.</summary>
    readonly List<double> _bulge = new();
    /// <summary>Fundi i harkut u klikua; tani pritet një pikë e tij ose rrezja.</summary>
    bool _arcOpen;
    public bool ArcOpen => _arcOpen;

    /// <summary>Kutia pranë mausit pret një rreze (jo një distancë).</summary>
    public bool RadiusField => _arcOpen || CircleNow && Points.Count == 1 || ContourArc || LineArc;
    bool ContourArc => Tool == PlanTool.Stretch && _edgeKind.Length > 0 && EdgeMode == ContourMode.Arc && Base is not null;

    double? TypedR() => Typed.Length > 0 && double.TryParse(Typed.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && Math.Abs(v) >= 1 ? v * 10 : null;

    double ArcBulge(P2 q)
    {
        P2 a = Points[^2], b = Points[^1];
        if (TypedR() is { } r) return Contour.BulgeOf((b - a).Len, Math.Abs(r) * ((b - a).Cross(q - a) > 0 ? -1 : 1) * Math.Sign(r));
        double k = Contour.BulgeOf(a, b, q); return Math.Abs(k) < 0.01 || Math.Abs(k) > 20 ? 0 : k;
    }

    /// <summary>Kontura e vizatuar deri tani, me kursorin q kur pritet një pikë tjetër.</summary>
    List<P2> Draft(P2? q, bool open = false)
    {
        var c = new Contour(); for (int i = 0; i < Points.Count; i++) c.N.Add(new Contour.Node { P = Points[i], Bulge = i < _bulge.Count ? _bulge[i] : 0 });
        if (_arcOpen && q is { } m && c.Count > 1) c.N[^2].Bulge = ArcBulge(m);
        else if (q is { } p && (c.Count == 0 || (p - c[^1]).Len > 1)) c.N.Add(new Contour.Node { P = p });
        if (SlabRound > 0 && !open && c.Count > 2) c.FilletAll(SlabRound);
        return c.Points();
    }

    /// <summary>Kontura e plotë e soletës së re për pikën q; null kur nuk ka ende sipërfaqe.</summary>
    List<P2>? SlabPoly(P2 q)
    {
        switch (SlabForm)
        {
            case SlabForm.Rect when Points.Count > 0:
            {
                var b = Geo.BoundsOf(new[] { Points[0], q }); if (b.W < 100 || b.H < 100) return null;
                var c = new Contour(); foreach (var v in new[] { b.Min, new P2(b.MaxX, b.MinY), b.Max, new P2(b.MinX, b.MaxY) }) c.N.Add(new Contour.Node { P = v });
                return (SlabRound > 0 ? c.FilletAll(SlabRound) : c).Points();
            }
            case SlabForm.Circle when Points.Count > 0:
            {
                double r = TypedR() is { } t ? Math.Abs(t) : Math.Round((q - Points[0]).Len / 10) * 10; if (r < 100) return null;
                var c = new Contour(); foreach (int s in new[] { -1, 1 }) c.N.Add(new Contour.Node { P = Points[0] + new P2(s * r, 0), Bulge = 1 }); return c.Points();
            }
            case SlabForm.Cantilever: return CantAt?.Poly;
            case SlabForm.Bay or SlabForm.Floor: return BayAt.Count > 0 ? BayAt[0].Poly : null;
            default: return Points.Count < 3 ? null : Draft(null);
        }
    }

    /// <summary>"+ konsol 150 cm, h=20 · 30.4 m²", "+ soletë h=20 në −15 cm · 24.0 m²".</summary>
    string NewSlabText(List<P2> poly) => (SlabForm switch { SlabForm.Cantilever => $"+ konsol {Cm(CantOut)} cm", SlabForm.Circle => "+ soletë rrethore", _ => "+ soletë" }).Replace("soletë", NewSlab == SlabKind.Raft ? "radier" : "soletë") + (NewSlab is SlabKind.Solid or SlabKind.Raft ? "" : " me traveta") + $" h={Cm(NewSlab == SlabKind.Raft ? RaftH : SlabH)}"
        + (SlabDrop == 0 ? "" : $" në {(SlabDrop < 0 ? "−" : "+")}{Cm(Math.Abs(SlabDrop))} cm") + $" · {Num.F(Math.Abs(Geo.Area(poly)) / 1e6, "0.0")} m²";

    /// <summary>Klikimi kur vizatohet soleta; true kur u mor.</summary>
    bool SlabClick(double tol)
    {
        if (Tool == PlanTool.Line) { if (PolyNow && _arcOpen) CloseArc(Cursor); else if (LineForm is LineForm.Poly or LineForm.Spline && Points.Count > 2 && (Cursor - Points[0]).Len < tol) { if (ArcNext && PolyNow) AddPoint(Points[0]); else LineFinish(true); } else LinePoint(Cursor); return true; }
        if (Tool != PlanTool.Slab) return false;
        switch (SlabForm)
        {
            case SlabForm.Cantilever: if (CantAt is null) Message = "Konsoli: afro mausin te skaji i një solete"; else Finish(); return true;
            case SlabForm.Bay or SlabForm.Floor: if (BayAt.Count == 0) Message = BayWhy(); else Finish(); return true;
            case SlabForm.Rect or SlabForm.Circle: if (Points.Count == 0) Points.Add(Cursor); else Finish(); return true;
        }
        if (_arcOpen) { CloseArc(Cursor); return true; }
        if (Points.Count > 2 && (Cursor - Points[0]).Len < tol)
        {
            // mbyllja me hark: fundi është pika e parë
            if (ArcNext) { AddPoint(Points[0]); return true; }
            Finish(); return true;
        }
        AddPoint(Cursor); return true;
    }

    void AddPoint(P2 q)
    {
        if (Points.Count > 0 && (q - Points[^1]).Len < 5) return;
        Points.Add(q); _bulge.Add(0); _arcOpen = ArcNext && PolyNow && Points.Count > 1;
    }

    void CloseArc(P2 q)
    {
        double k = ArcBulge(q);
        if (k == 0) { double c = (Points[^1] - Points[^2]).Len; Message = TypedR() is null ? "Harku: kliko një pikë jashtë vijës, ose shkruaj rrezen" : $"Rrezja duhet të paktën {Cm(Math.Ceiling(c / 20) * 10)} cm (gjysma e brinjës)"; Typed = ""; return; }
        _bulge[^2] = k; _arcOpen = false; Typed = "";
        // harku që mbyll te pika e parë: ajo nuk përsëritet
        if (Points.Count > 3 && (Points[^1] - Points[0]).Len < 5) { Points.RemoveAt(Points.Count - 1); _bulge.RemoveAt(_bulge.Count - 1); Finish(); }
    }

    /// <summary>Heq pikën e fundit të vizatuar (Backspace), si "U" te polilinja.</summary>
    bool DropPoint()
    {
        if (Points.Count == 0 || Tool is not (PlanTool.Slab or PlanTool.Measure or PlanTool.Area or PlanTool.Line or PlanTool.Dig or PlanTool.Ramp or PlanTool.Pool)) return false;
        Points.RemoveAt(Points.Count - 1); if (_bulge.Count > Points.Count) _bulge.RemoveAt(_bulge.Count - 1); if (_bulge.Count > 0) _bulge[^1] = 0; _arcOpen = false; return true;
    }

    /// <summary>Numri i shkruar te soleta e re: distanca te polilinja, përmasat te drejtkëndëshi, rrezja te harku dhe te rrethi, dalja te konsoli.</summary>
    bool SlabEnter()
    {
        if (Tool is not (PlanTool.Slab or PlanTool.Line or PlanTool.Pool)) return false;
        if (Tool == PlanTool.Slab && SlabForm == SlabForm.Cantilever) { if (TypedR() is not { } d || d < 200) { Message = $"'{Typed}' nuk lexohet: shkruaj daljen në cm (të paktën 20)"; return true; } CantOut = d; Typed = ""; Hover(); if (CantAt is not null) Finish(); return true; }
        if (_arcOpen) { if (TypedR() is null) { Message = $"'{Typed}' nuk lexohet: shkruaj rrezen në cm"; return true; } CloseArc(Cursor); return true; }
        if (CircleNow && Points.Count == 1) { if (TypedR() is null) { Message = $"'{Typed}' nuk lexohet: shkruaj rrezen në cm"; return true; } Finish(); return true; }
        return false;
    }

    // ================================================================= konsoli

    /// <summary>Konsoli i mundshëm nën kursor: soleta, brinja dhe kontura e tij.</summary>
    public (string Slab, List<P2> Poly, double Len)? CantAt { get; private set; }

    void Hover()
    {
        CantAt = null; BayHover(); if (Tool != PlanTool.Slab || SlabForm != SlabForm.Cantilever) return;
        Hit = null; TrackLine = null; Cursor = _raw; double best = Math.Max(3 * _tol, 400); PlanEl? on = null; Contour? con = null; int at = -1;
        foreach (var e in Lv.Els.Where(e => e.Cat == Cat.Slab && !e.Below && e.Poly.Count >= 3 && PlanSheet.KindOf(e.E) is not (SlabKind.Ramp or SlabKind.Pit or SlabKind.Pool)))
        {
            var d = Geo.DistToPoly(e.Poly, _raw); if (d >= best) continue; var c = Contour.Of(e.Poly); int i = c.EdgeAt(_raw, best); if (i < 0 || !Free(c, i, e)) continue;
            best = d; on = e; con = c; at = i;
        }
        if (on is null || con is null) return;
        // aty ku ka tashmë konsol (ose soletë tjetër) nuk vihet i dyti mbi të
        if (Cantilever(on, con, at) is { } r && !Lv.Els.Any(e => e.Cat == Cat.Slab && !e.Below && e.Id != on.Id && e.Poly.Count >= 3 && StairPlan.Common(e.Poly, r.Poly) > 0.02 * Math.Abs(Geo.Area(r.Poly)))) CantAt = (on.Id, r.Poly, r.Len);
    }

    /// <summary>Skaji i lirë: përtej tij, në mes të hapësirës ku vihet konsoli, nuk ka soletë tjetër të këtij plani.</summary>
    bool Free(Contour c, int i, PlanEl own)
    {
        double side = Geo.Area(own.Poly) > 0 ? -1 : 1; var mid = !CantWhole && c.N[i].Bulge == 0 && Bay(c[i], c[i + 1]) is { } bay ? (bay.A + bay.B) / 2 : c.Mid(i); var m = mid + (c[i + 1] - c[i]).Unit.Perp * side * (Support(c[i], c[i + 1], side) + 100);
        return !Lv.Els.Any(e => e.Cat == Cat.Slab && !e.Below && e.Id != own.Id && e.Poly.Count >= 3 && Geo.Inside(e.Poly, m));
    }

    /// <summary>Sa del trau ose muri paralel me brinjën a→b përtej saj (mm): prej andej matet dalja e konsolit.</summary>
    double Support(P2 a, P2 b, double side)
    {
        P2 u = (b - a).Unit, n = u.Perp * side, m = (a + b) / 2; double far = 0;
        foreach (var e in Lv.Els.Where(e => e.Line && !e.Below || e.Cat == Cat.Wall))
        {
            var d = (e.B - e.A).Unit; if (Math.Abs(d.Cross(u)) > 0.05) continue; double off = ((e.A + e.B) / 2 - m).Dot(n); if (Math.Abs(off) > e.E.B / 2 + 50) continue;
            double t0 = Math.Min((e.A - a).Dot(u), (e.B - a).Dot(u)), t1 = Math.Max((e.A - a).Dot(u), (e.B - a).Dot(u)); if (Math.Min(t1, (b - a).Len) - Math.Max(t0, 0) < 300) continue;
            far = Math.Max(far, off + e.E.B / 2);
        }
        return far;
    }

    (List<P2> Poly, double Len)? Cantilever(PlanEl s, Contour c, int i)
    {
        double side = Geo.Area(s.Poly) > 0 ? -1 : 1, k = c.N[i].Bulge; P2 a = c[i], b = c[i + 1]; var r = new Contour();
        if (k != 0)
        {
            // skaj me hark: konsoli është unazë me të njëjtën qendër
            var o = Contour.CenterOf(a, b, k); double r0 = (a - o).Len, sg = Math.Sign(k) * -side, r1 = r0 + sg * CantOut; if (r1 < 100) return null;
            r.N.Add(new Contour.Node { P = o + (a - o) * (r1 / r0), Bulge = k }); r.N.Add(new Contour.Node { P = o + (b - o) * (r1 / r0) }); r.N.Add(new Contour.Node { P = b, Bulge = -k }); r.N.Add(new Contour.Node { P = a });
        }
        else
        {
            P2 u = (b - a).Unit, n = u.Perp * side; if (!CantWhole && Bay(a, b) is { } bay) (a, b) = bay;
            double up = Support(a, b, side) + CantOut;
            foreach (var v in new[] { a + n * up, b + n * up, b, a }) r.N.Add(new Contour.Node { P = v });
        }
        var p = r.Points(); if (Geo.Area(p) < 0) p.Reverse(); return p.Count < 4 || Contour.Of(p).Count < 3 || PlanEdit.SelfCuts(p) ? null : (p, (b - a).Len);
    }

    /// <summary>Hapësira e skajit mes dy mbështetjeve ku ndodhet kursori: kolonat, muret dhe trarët që e takojnë; qendër më qendër.</summary>
    (P2 A, P2 B)? Bay(P2 a, P2 b)
    {
        P2 u = (b - a).Unit; double len = (b - a).Len, t = Math.Clamp((_raw - a).Dot(u), 0, len); var at = new List<double> { 0, len };
        foreach (var e in Lv.Els.Where(e => e.Cat is Cat.Column or Cat.Wall or Cat.Beam && (!e.Below || e.Cat != Cat.Beam)))
        {
            if (e.Cat == Cat.Column) { if (Geo.DistToSeg(e.A, a, b) < 600) at.Add((e.A - a).Dot(u)); continue; }
            var d = (e.B - e.A).Unit; if (Math.Abs(d.Cross(u)) < 0.3) continue;
            foreach (var q in new[] { e.A, e.B }) if (Geo.DistToSeg(q, a, b) < 600) { at.Add((q - a).Dot(u)); break; }
        }
        double t0 = at.Where(x => x <= t + 1 && x >= 0).DefaultIfEmpty(0).Max(), t1 = at.Where(x => x > t + 1 && x <= len).DefaultIfEmpty(len).Min();
        return t1 - t0 < 500 ? null : (a + u * t0, a + u * t1);
    }

    // ================================================================= kontura e soletës që ka

    /// <summary>Mënyra e pikës së kapur; harku i kapur ndryshon rrezen, përderisa nuk zgjidhet tjetër.</summary>
    public ContourMode EdgeMode { get; private set; }
    /// <summary>Pika e konturës që është kapur: "kulmi", "brinja", "harku"; bosh kur asnjë.</summary>
    public string EdgeKind => Tool == PlanTool.Stretch && Base is not null ? _edgeKind : "";
    public void SetEdgeMode(ContourMode m) { if (EdgeKind.Length == 0) return; EdgeMode = m == ContourMode.Point && _edgeKind == "kulmi" ? ContourMode.Move : m; Typed = ""; Track(); Update(); }

    /// <summary>Kulmi i kapur hiqet, ose brinja me hark drejtohet.</summary>
    public bool EdgeOnce(string what)
    {
        if (EdgeKind.Length == 0 || One is not { } e || Base is not { } b) return false;
        bool ok = Do(new[] { ShapeOp(e, what, b, default, 0, false, what == ContourOps.Remove ? "kulmi hiqet" : "harku drejtohet") });
        Drop(); Update(); return ok;
    }
    void Drop() { Base = null; _edgeKind = ""; _lineGrip = null; _stairGrip = null; StairDraft = null; GhostStairs.Clear(); _end = 0; EdgeMode = ContourMode.Move; Tool = PlanTool.Select; Typed = ""; Ghost.Clear(); Preview = null; }

    PlanOp ShapeOp(PlanEl e, string type, P2 at, P2 v, double r, bool big, string text) =>
        new() { Kind = PlanKinds.Outline, Type = type, Ids = Ids(new[] { e }), Base = at, Dx = R(v).X, Dy = R(v).Y, R = Math.Round(r, 1), End = big ? 1 : 0, Level = Level.Name, Text = $"{S.Name(e.E)} {text}" };

    /// <summary>Ndryshimi i konturës për pikën e kapur dhe kursorin q; null kur nuk ka ende çfarë të bëhet.</summary>
    PlanOp? EdgeOp(P2 q)
    {
        if (One is not { } e || Base is not { } at) return null;
        if (EdgeMode == ContourMode.Point) return (q - at).Len < 0.5 ? null : ShapeOp(e, ContourOps.Insert, at, q - at, 0, false, "+ kulm");
        var c = Contour.Of(e.Poly); double side = Geo.Area(e.Poly) > 0 ? 1 : -1;
        if (_edgeKind == "kulmi")
        {
            int i = c.NodeAt(at); if (i < 0) return null; double r = CornerR(c, i, q); return r < 10 ? null : ShapeOp(e, ContourOps.Corner, at, default, r, false, $"hark në kulm R {Cm(r)} cm");
        }
        int k = c.EdgeAt(at); if (k < 0) return null; P2 a = c[k], b = c[k + 1]; double chord = (b - a).Len;
        if (TypedR() is { } t)
        {
            // rrezja e shkruar: harku nga ana e kursorit (jashtë kur kursori është mbi vijë), minus e kthen në anën tjetër
            double s = (q - at).Len < 1 ? (c.N[k].Bulge != 0 ? Math.Sign(c.N[k].Bulge) * side : 1) : ((b - a).Cross(q - a) > 0 ? -1 : 1) * side;
            return ShapeOp(e, ContourOps.Arc, at, default, t * s, false, $"brinja hark R {Cm(Math.Abs(t))} cm");
        }
        double g = Contour.BulgeOf(a, b, q); if (Math.Abs(g) > 20) return null;
        if (Math.Abs(g) < 0.01) return c.N[k].Bulge == 0 ? null : ShapeOp(e, ContourOps.Line, at, default, 0, false, "harku drejtohet");
        double rr = Contour.RadiusOf(chord, g); rr = Math.Max(Math.Ceiling(chord / 20) * 10, Math.Round(rr / 10) * 10);     // rreze me numra të plotë (cm)
        return ShapeOp(e, ContourOps.Arc, at, default, rr * Math.Sign(g) * side, Math.Abs(g) > 1, $"brinja hark R {Cm(rr)} cm");
    }

    /// <summary>Rrezja te kulmi i: e shkruar, ose ajo e harkut që nis te largësia e kursorit nga kulmi (me hap 5 cm).</summary>
    double CornerR(Contour c, int i, P2 q)
    {
        if (TypedR() is { } t) return Math.Abs(t);
        double max = c.MaxFillet(i); if (max <= 0) return 0; P2 a = c[i - 1] - c[i], b = c[i + 1] - c[i]; double turn = Math.PI - Math.Abs(Math.Atan2(a.Cross(b), a.Dot(b)));
        return Math.Min(Math.Floor(max / 10) * 10, Math.Round((q - c[i]).Len / Math.Tan(turn / 2) / 50) * 50);
    }

    /// <summary>Rrezja që tregohet pranë mausit (mm), 0 kur nuk ka.</summary>
    double RadiusNow(P2 q)
    {
        if (_arcOpen) { double k = ArcBulge(q); return k == 0 ? 0 : Contour.RadiusOf((Points[^1] - Points[^2]).Len, k); }
        if (LineArc) return LineRadius(q);
        if (CircleNow && Points.Count == 1) return Math.Round((q - Points[0]).Len / 10) * 10;
        return EdgeOp(q) is { } o ? Math.Abs(o.R) : 0;
    }

    // ================================================================= hapat e shkruar (Claude, provat)

    /// <summary>Konsol nga skaji më afër pikës q.</summary>
    public bool AddCantilever(P2 q, double depth, bool whole, double drop)
    {
        var (f, o, w, d, tol) = (_form, CantOut, CantWhole, SlabDrop, _tol); Cancel(); Tool = PlanTool.Slab;
        try
        {
            _form = SlabForm.Cantilever; CantOut = depth; CantWhole = whole; SlabDrop = drop; _tol = 200; _raw = q; Hover();
            if (CantAt is null || AddOp(q) is not { } op) { Message = "Konsoli: te kjo pikë nuk ka skaj të lirë solete, ose aty ka tashmë konsol"; return false; }
            return Do(new[] { op });
        }
        finally { (_form, CantOut, CantWhole, SlabDrop, _tol) = (f, o, w, d, tol); Cancel(); Tool = PlanTool.Select; }
    }

    /// <summary>Ndryshon konturën e një solete (<see cref="ContourOps"/>) te brinja ose kulmi më afër pikës.</summary>
    public bool Reshape(PlanEl e, string type, P2 at, P2 v, double r, bool big)
    {
        Cancel(); Tool = PlanTool.Select;
        string text = type switch { ContourOps.Arc => $"brinja hark R {Cm(Math.Abs(r))} cm", ContourOps.Corner => $"hark në kulm R {Cm(r)} cm", ContourOps.Line => "harku drejtohet", ContourOps.Insert => "+ kulm", _ => "kulmi hiqet" };
        return Do(new[] { ShapeOp(e, type, at, v, r, big, text) });
    }

    string SlabPrompt() => SlabForm switch
    {
        SlabForm.Cantilever => CantAt is { } c ? $"Konsoli: {Cm(CantOut)} × {Cm(c.Len)} cm · kliko, ose shkruaj daljen në cm → Enter" : "Konsoli: afro mausin te skaji i një solete",
        SlabForm.Rect => Points.Count == 0 ? "Soleta: cepi i parë" : "Soleta: cepi i dytë, ose shkruaj 500 Tab 300 → Enter",
        SlabForm.Circle => Points.Count == 0 ? "Soleta rrethore: qendra" : "Soleta rrethore: rrezja me maus, ose në cm → Enter",
        _ => _arcOpen ? "Harku: kliko një pikë të tij, ose shkruaj rrezen në cm → Enter"
           : (Points.Count < 3 ? "Soleta: kliko kulmet me radhë" : "Soleta: kulmi tjetër, Enter e mbyll") + (Points.Count > 0 ? $" · Tab: {(ArcNext ? "hark" : "vijë")} · Backspace heq pikën" : ""),
    };

    string EdgePrompt() => (_edgeKind, EdgeMode) switch
    {
        ("kulmi", ContourMode.Arc) => "Hark në kulm: largoje mausin ose shkruaj rrezen në cm → Enter",
        ("kulmi", _) => "Kulmi: kliko vendin e ri, ose distanca në cm → Enter",
        (_, ContourMode.Point) => "Kulm i ri: kliko vendin e tij",
        (_, ContourMode.Arc) => "Harku: kliko ku kalon, ose shkruaj rrezen në cm → Enter (minus = nga ana tjetër)",
        _ => "Brinja: kliko vendin e ri, ose distanca në cm → Enter",
    } + " · Tab: mënyra tjetër";
}
