using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

public sealed partial class SlabBench
{
    // ================================================================== mjeti dhe vlerat e vizatimit

    SlabTool _tool = SlabTool.Select; int _dia = 12, _count = 5; double _step = 200; readonly List<P2> _pts = new(); P2? _at; string _snap = "", _base = ""; string? _over;
    /// <summary>Kapësja që po tërhiqet: "a"/"b" skajet, "0"/"1" anët e zonës, "a0"… qoshet, "rot" këndi, "body" i gjithë grupi, "dritare" zgjedhja me dritare.</summary>
    string? _drag; P2 _from; bool _moved; List<(string Id, HandSlabSet Q)> _ghost = new();

    public SlabTool Tool { get => _tool; set { if (Locked.Length > 0 && value != SlabTool.Select) { Say(Locked); return; } Cancel(); _tool = value; Message = ""; if (Draws(value)) { _sel.Clear(); Version++; } Changed?.Invoke(); } }
    public int Dia { get => _dia; set { _dia = value; Changed?.Invoke(); } }
    public int Count { get => _count; set { _count = Math.Clamp(value, 1, 500); Changed?.Invoke(); } }
    public double Step { get => _step; set { _step = Math.Clamp(value, 30, 1000); Changed?.Invoke(); } }
    /// <summary>Polilinja u mbyll me Enter dhe pritet deri ku shpërndahet.</summary>
    bool _bent;
    /// <summary>Mjeti vizaton hekur të ri (përdor Ø, hapin dhe shtresën e rreshtit poshtë).</summary>
    public static bool Draws(SlabTool t) => t is SlabTool.Straight or SlabTool.Hook or SlabTool.U or SlabTool.Poly or SlabTool.Grid or SlabTool.Extra or SlabTool.Hole;
    static bool Single(SlabTool t) => t is SlabTool.Straight or SlabTool.Hook or SlabTool.U;

    public void Cancel() { _pts.Clear(); _at = null; _snap = ""; _base = ""; _over = null; _drag = null; _moved = false; _ghost = new(); _line = null; _bent = false; _new = null; _of = ""; _pa = _pb = null; }
    public bool Drawing => _pts.Count > 0 || _of.Length > 0 || _drag is not null;
    public bool Dragging => _drag is not null;

    /// <summary>Çfarë pritet nga përdoruesi (rreshti poshtë pamjes).</summary>
    public string Prompt => Locked.Length > 0 ? Locked : _tool switch
    {
        SlabTool.Straight or SlabTool.Hook or SlabTool.U => _pts.Count switch
        {
            0 => $"{(_tool == SlabTool.Straight ? "Shufër e drejtë" : _tool == SlabTool.Hook ? "Shufër me grep në fund" : "Shufër U")} Ø{_dia}, {(Top ? "sipër" : "poshtë")}: kliko fillimin{Snapped}",
            1 => $"Kliko fundin ose shkruaj gjatësinë · Shift = kënd i lirë{Snapped}", _ => $"Kliko deri ku shpërndahen (çdo {Num.Cm5(_step)} cm), ose Enter për {_count} copa{Snapped}",
        },
        SlabTool.Poly => _bent ? $"Kliko deri ku shpërndahen (çdo {Num.Cm5(_step)} cm), ose Enter për {_count} copa{Snapped}" : _pts.Count switch
        {
            0 => $"Polilinjë Ø{_dia}, {(Top ? "sipër" : "poshtë")}, e përkulur në plan: kliko fillimin{Snapped}", 1 => $"Kliko kulmin tjetër ose shkruaj gjatësinë · Shift = kënd i lirë{Snapped}",
            _ => $"Kliko kulmin tjetër · Enter ose klik te kulmi i fundit e mbaron ({Num.Cm(SlabBar.Len(_pts))} cm){Snapped}",
        },
        SlabTool.Grid => _pts.Count == 0 ? $"Rrjetë Ø{_dia}/{Num.Cm5(_step)}, {(Top ? "sipër" : "poshtë")}: kliko qoshen e parë{Snapped}" : $"Kliko qoshen tjetër të rrjetës{Snapped}",
        SlabTool.Extra => $"Shtesë {(Fd.Raft ? "poshtë" : "sipër")} Ø{_dia}/{Num.Cm5(_step)}: kliko traun, murin ose kolonën",
        SlabTool.Hole => $"Rreth hapjes: kliko hapjen (të gjitha qoshet) ose pranë një qosheje · 2Ø{_dia} poshtë dhe sipër",
        SlabTool.Move or SlabTool.Copy => _sel.Count == 0 ? "Kliko grupin e shufrave" : _pts.Count == 0 ? $"Kliko pikën e nisjes{Snapped}" : $"Kliko ku {(_tool == SlabTool.Move ? "zhvendoset" : "kopjohet")}, ose shkruaj largësinë{Snapped}",
        SlabTool.Rotate => _sel.Count == 0 ? "Kliko grupin e shufrave" : $"Kliko drejtimin e ri, ose shkruaj gradët{Snapped}",
        SlabTool.Mirror => _sel.Count == 0 ? "Kliko grupin e shufrave" : _pts.Count == 0 ? $"Kliko pikën e parë të boshtit të pasqyrimit{Snapped}" : $"Kliko pikën e dytë; origjinali mbetet{Snapped}",
        SlabTool.Stretch => _base.Length == 0 ? "Kliko shufrat pranë skajit që do zgjatet ose shkurtohet" : $"Kliko deri ku shkon skaji{Snapped}",
        SlabTool.Cut => $"Kliko shufrat ku priten; mbivendosja l0 del vetë · Shift = pa mbivendosje{Snapped}",
        SlabTool.Zone => _pts.Count == 0 ? $"Kufi zonash: kliko fillimin te skaji i pllakës{Snapped}" : $"Kliko fundin te skaji tjetër, ose një kthesë; Enter e mbaron{Snapped}",
        SlabTool.Label or SlabTool.Dim => NotePrompt,
        _ when Note is { } nt => nt.Label ? $"Etiketa e grupit {NoteSet?.Nr}: tërhiqe ku të duash; Delete e kthen te vendi i programit" : $"Kuota {Num.Cm5(NoteLength)} cm: tërhiqe vijën; Delete e fshin{Snapped}",
        _ when Cut >= 0 => $"Kufiri i zonave: tërhiqe paralel ose nga kulmet; Shift te mesi e thyen; Delete i bashkon zonat{Snapped}",
        _ => One is { } s ? $"Grupi {s.Nr} · {s.Label()}: tërhiqe, ose kap katrorët blu dhe rrethin e këndit" : _sel.Count > 1 ? $"{_sel.Count} grupe: ndryshoji djathtas, tërhiqi ose Delete" : Panel >= 0 ? CanZone ? "Rrjeta dhe këndi i zonës ndryshojnë djathtas" : "Rrjeta e panelit ndryshon djathtas" : "Kliko shufrat, një panel, ose tërhiq dritare zgjedhjeje",
    };
    string Snapped => _snap.Length > 0 ? " · " + _snap : "";

    // ------------------------------------------------------------------ kapja

    IEnumerable<(IReadOnlyList<P2> Poly, bool Slab)> Edges() => _sup.Select(s => (s, false)).Concat(Fl.Slabs.SelectMany(s => s.Holes.Select(h => ((IReadOnlyList<P2>)h, true)).Prepend((s.Outer, true))));
    /// <summary>Pika e lirë: qoshet dhe faqet e trarëve, mureve e soletës; përndryshe 5 cm të plota (Shift = 1 cm).</summary>
    P2 Snap(P2 q, double tol, bool free)
    {
        _snap = ""; P2 best = q; double at = tol;
        foreach (var (poly, slab) in Edges()) { if (!Geo.BoundsOf(poly).Inflate(tol).Contains(q)) continue; foreach (var v in poly) { double d = (v - q).Len; if (d < at) { at = d; best = v; _snap = slab ? "qoshja e soletës" : "qoshja"; } } }
        if (_snap.Length > 0) return best; foreach (var s in Fd.Sets) if (Visible(s)) foreach (var v in new[] { s.Bars[0].S, s.Bars[0].E, s.Bars[^1].S, s.Bars[^1].E }) { double d = (v - q).Len; if (d < at) { at = d; best = v; _snap = "skaji i shufrës"; } }
        if (_snap.Length > 0) return best; foreach (var (poly, slab) in Edges()) { if (!Geo.BoundsOf(poly).Inflate(tol).Contains(q)) continue; for (int i = 0; i < poly.Count; i++) { var c = Foot(q, poly[i], poly[(i + 1) % poly.Count]); double d = (c - q).Len; if (d < at) { at = d; best = c; _snap = slab ? "skaji i soletës" : "faqja"; } } }
        double r = free ? 10 : 50; return _snap.Length > 0 ? best : new P2(Num.Round(q.X, r), Num.Round(q.Y, r));
    }
    static P2 Foot(P2 q, P2 a, P2 b) { var d = b - a; double l = d.Dot(d); return l < 1e-9 ? a : a + d * Math.Clamp((q - a).Dot(d) / l, 0, 1); }
    /// <summary>Gjatësia e kapur nga <paramref name="o"/> drejt <paramref name="u"/>: faqet, meset e trarëve, skaji i soletës pa shtresën mbrojtëse; përndryshe shumëfish i 5 cm.</summary>
    double Along(P2 o, P2 u, double len, double tol, bool free)
    {
        _snap = ""; double best = free ? 0 : tol, at = double.NaN; void Try(double x, string t) { double d = Math.Abs(x - len); if (d < best) { best = d; at = x; _snap = t; } }
        foreach (var poly in _sup) { var h = Hits(poly, o, u); foreach (double t in h) Try(t, "faqja"); for (int i = 1; i < h.Count; i++) if (h[i] - h[i - 1] < 1200) Try((h[i] + h[i - 1]) / 2, "aksi i mbështetjes"); }
        foreach (var s in Fl.Slabs) foreach (var poly in s.Holes.Prepend(s.Outer)) foreach (double t in Hits(poly, o, u)) { double c = Cover(s); bool inside = Within(o + u * (t - 40)); Try(inside ? t - c : t + c, "skaji me shtresën mbrojtëse"); }
        return !double.IsNaN(at) ? at : Num.Round(len, free ? 10 : 50);
    }
    bool Within(P2 q) => Fl.Slabs.Any(s => Geo.Inside(s.Outer, q) && !s.Holes.Any(h => Geo.Inside(h, q)));
    /// <summary>Ku e pret vija o + u·t konturin, sipas t-së (edhe pas o-së).</summary>
    static List<double> Hits(IReadOnlyList<P2> poly, P2 o, P2 u)
    {
        var res = new List<double>(); var n = u.Perp; for (int i = 0; i < poly.Count; i++) { var a = poly[i] - o; var b = poly[(i + 1) % poly.Count] - o; double da = a.Dot(n), db = b.Dot(n); if (da > 0 == db > 0) continue; double f = da / (da - db); res.Add(a.Dot(u) + f * (b - a).Dot(u)); } res.Sort(); return res;
    }
    /// <summary>Drejtimi i mausit nga pika e parë: sipas akseve të panelit kur është deri 7° afër (Shift = i lirë, 1°).</summary>
    P2 Aim(P2 from, P2 to, bool free, double near = 7)
    {
        var v = to - from; if (v.Len < 1) return Dirs(from)[0]; double a = Math.Atan2(v.Y, v.X) * 180 / Math.PI; if (free) return new P2(1, 0).Rot(Math.Round(a) * Math.PI / 180);
        foreach (var w in Dirs(from)) foreach (var u in new[] { w, w * -1 }) if (Math.Acos(Math.Clamp(v.Unit.Dot(u), -1, 1)) * 180 / Math.PI <= near) return u; return new P2(1, 0).Rot(Num.Round(a, 5) * Math.PI / 180);
    }

    // ------------------------------------------------------------------ klikimet

    /// <summary>Çfarë është nën miun: grupi (id) ose paneli.</summary>
    public (string Id, int Panel) HitAt(P2 q, double tol)
    {
        // etiketat dhe shufra përfaqësuese para shufrave të tjera; e zgjedhura fiton kur mbivendosen
        string id = ""; double at = double.MaxValue; void Try(string i, double d, double rank) { if (d > tol) return; double s = rank * tol * 4 + d - (_sel.Contains(i) ? tol * 2 : 0); if (s < at) { at = s; id = i; } }
        foreach (var l in _labels) if (_sets.ContainsKey(l.Id)) { var v = q - l.C; if (Math.Abs(v.Dot(l.U)) <= l.W / 2 && Math.Abs(v.Dot(l.U.Perp)) <= l.H / 2) Try(l.Id, 0, 0); }
        foreach (var (sid, s) in _sets)
        {
            if (!Visible(s)) continue; if (s.Bent) { for (int i = 0; i < s.Count; i++) { var p = s.Bars[i].Pts; double d = Enumerable.Range(1, p.Count - 1).Min(j => Geo.DistToSeg(q, p[j - 1], p[j])); if (d <= tol) Try(sid, d, _reps.TryGetValue(sid, out int kb) && kb == i ? 0 : 1); } continue; } double t = q.Dot(s.N), a = q.Dot(s.W); if (_reps.TryGetValue(sid, out int k) && k < s.Count) Try(sid, Off(s.Bars[k]), 0); if (t < s.Bars[0].S.Dot(s.N) - tol || t > s.Bars[^1].S.Dot(s.N) + tol) continue; foreach (var b in s.Bars) if (Math.Abs(b.S.Dot(s.N) - t) <= tol) Try(sid, Off(b), 1);
            double Off(SlabBar b) { double x0 = Math.Min(b.S.Dot(s.W), b.E.Dot(s.W)), x1 = Math.Max(b.S.Dot(s.W), b.E.Dot(s.W)), da = Math.Max(0, Math.Max(x0 - a, a - x1)), dt = t - b.S.Dot(s.N); return Math.Sqrt(da * da + dt * dt); }
        }
        return (id, id.Length > 0 ? -1 : Fd.Panels.FindIndex(p => p.A.Contains(q)));
    }

    public bool Click(P2 q, double tol, bool shift = false, bool ctrl = false)
    {
        Message = ""; if (_tool == SlabTool.Select && !ctrl && NoteAt(q, tol) is { Length: > 0 } nid) { PickNote(nid); return true; } if (_tool == SlabTool.Select && !ctrl && CutNear(q, tol * 0.6) is >= 0 and var ck) { PickCut(ck); return true; } if (_tool == SlabTool.Select || Locked.Length > 0) { var (id, pi) = HitAt(q, tol); if (id.Length > 0) { Pick(id, ctrl); return true; } if (ctrl) return false; if (pi >= 0) { PickPanel(pi); return true; } Unpick(); return false; }
        if (_tool is SlabTool.Move or SlabTool.Copy or SlabTool.Rotate or SlabTool.Mirror && _sel.Count == 0) { var (id, _) = HitAt(q, tol); if (id.Length == 0) return Say("Kliko mbi shufrat."); Pick(id); return true; }
        switch (_tool)
        {
            case SlabTool.Straight or SlabTool.Hook or SlabTool.U:
                if (_pts.Count == 0) { var p = Snap(q, tol, shift); if (!Within(p) && !_sup.Any(s => Geo.Inside(s, p) || Geo.DistToPoly(s, p) < 5) && !Fl.Slabs.Any(s => Geo.DistToPoly(s.Outer, p) < 5)) return Say("Kliko brenda soletës."); _pts.Add(p); Changed?.Invoke(); return true; }
                if (_pts.Count == 1) { var e = End(q, tol, shift); if ((e - _pts[0]).Len < 150) return Say("Shufra është shumë e shkurtër."); _pts.Add(e); Changed?.Invoke(); return true; }
                return Finish(Spread(q, tol, shift));
            case SlabTool.Poly:
                if (_bent) return FinishBent(Reach(q)); { var p = Knee(q, tol, shift); if (_pts.Count > 1 && (p - _pts[^1]).Len < Math.Max(60, tol / 2)) return CloseBent(); if (_pts.Count > 0 && (p - _pts[^1]).Len < 60) return Say("Brinja është shumë e shkurtër."); if (_pts.Count >= 40) return CloseBent(); _pts.Add(p); Changed?.Invoke(); return true; }
            case SlabTool.Zone: return ClickCut(q, tol, shift);
            case SlabTool.Label: return ClickLabel(q, tol, shift);
            case SlabTool.Dim: return ClickDim(q, tol, shift);
            case SlabTool.Grid: if (_pts.Count == 0) { _pts.Add(Snap(q, tol, shift)); Changed?.Invoke(); return true; } { var a = _pts[0]; var b = Snap(q, tol, shift); Cancel(); return AddGrid(a, b); }
            case SlabTool.Extra: return AddExtra(q, Math.Max(tol, 150));
            case SlabTool.Hole: return AddCorners(q, Math.Max(tol, 300));
            case SlabTool.Move or SlabTool.Copy: if (_pts.Count == 0) { _pts.Add(Snap(q, tol, shift)); Changed?.Invoke(); return true; } { var v = Vector(q, tol, shift); return Place(v); }
            case SlabTool.Rotate: { double a = TurnTo(q, shift); return Rotate(a); }
            case SlabTool.Mirror: if (_pts.Count == 0) { _pts.Add(Snap(q, tol, shift)); Changed?.Invoke(); return true; } { var o = _pts[0]; if ((q - o).Len < 50) return false; var u = Aim(o, q, shift); Cancel(); return MirrorCopy(o, u); }
            case SlabTool.Stretch:
                if (_base.Length == 0) { var (id, _) = HitAt(q, tol); if (id.Length == 0) return Say("Kliko mbi shufrat, pranë skajit që ndryshon."); Pick(id); var f = Form(id)!; double x = (q - f.At).Dot(f.W); StartGhost(x > (HandShape.A(f) + HandShape.B(f)) / 2 ? "b" : "a", q); _base = _drag!; _drag = null; Changed?.Invoke(); return true; }
                { _drag = _base; Drag(q, tol, shift); _moved = true; return EndDrag(); }
            case SlabTool.Cut: { var (id, _) = HitAt(q, tol); return id.Length == 0 ? Say("Kliko mbi shufrat ku priten.") : CutAt(id, q, shift); }
        }
        return false;
    }
    P2 End(P2 q, double tol, bool free) { var o = _pts[^1]; var u = Aim(o, q, free); return o + u * Along(o, u, Math.Max(0, (q - o).Dot(u)), tol, free); }
    /// <summary>Sa larg shpërndahet grupi nga shufra e parë (me shenjë), i kapur te faqet.</summary>
    double Spread(P2 q, double tol, bool free) { var u = (_pts[1] - _pts[0]).Unit.Perp; var m = (_pts[0] + _pts[1]) / 2; double d = (q - m).Dot(u); return d < 0 ? -Along(m, u * -1, -d, tol, free) : Along(m, u, d, tol, free); }
    HandSlabSet Bar(double spread, int? count = null)
    {
        var v = _pts[1] - _pts[0]; double len = v.Len; var s = OwnerOf((_pts[0] + _pts[1]) / 2) ?? S; double leg = LegFor(s); int n = count ?? (int)Math.Floor(Math.Abs(spread) / _step + 0.02) + 1; var at = _pts[0]; if (spread < 0) at += v.Unit.Perp * (-(n - 1) * _step);
        var q = new HandSlabSet { Top = Top, Role = SlabSet.Extra, Dia = _dia, S = _step, At = at, Ang = Math.Atan2(v.Y, v.X) * 180 / Math.PI, L = Math.Round(len, 1), Count = n, Leg0 = _tool == SlabTool.U ? leg : 0, Leg1 = _tool != SlabTool.Straight ? leg : 0 }; HandShape.Canon(q); return q;
    }
    bool Finish(double spread, int? count = null) { if (_pts.Count < 2) return false; var q = Bar(spread, count); var was = _pts.ToList(); Cancel(); if (Add($"{q.N}Ø{q.Dia}/{Num.Cm5(q.S)}", new[] { q })) return true; _pts.AddRange(was); return false; }

    // ------------------------------------------------------------------ polilinja

    /// <summary>
    /// Kulmi i polilinjës: qoshja ose skaji i soletës e i hapjes, i futur brenda sa shtresa mbrojtëse (shufra ndjek skajin); përndryshe drejtimi dhe
    /// gjatësia nga kulmi i mëparshëm <paramref name="from"/>.
    /// </summary>
    P2 Knee(P2 q, double tol, bool free, P2? from = null)
    {
        from ??= _pts.Count > 0 ? _pts[^1] : (P2?)null; _snap = ""; P2 best = q; double at = tol; if (free) { if (from is null) return Snap(q, tol, free); return Free(from.Value); }
        var rims = Fl.Slabs.SelectMany(s => s.Holes.Select(h => (P: (IReadOnlyList<P2>)h, S: s, Out: true)).Prepend((s.Outer, s, false))).Select(x => { var p = Geo.Clean(x.P); if (Geo.Area(p) < 0) p.Reverse(); var o = Geo.Offset(p, x.Out ? Cover(x.S) + _dia / 2.0 : -Cover(x.S) - _dia / 2.0); return (P: o, x.Out); }).Where(x => x.P.Count > 2 && Geo.BoundsOf(x.P).Inflate(tol).Contains(q)).ToList();
        foreach (var (p, hole) in rims) foreach (var v in p) { double d = (v - q).Len; if (d < at) { at = d; best = v; _snap = hole ? "qoshja e hapjes, me shtresën mbrojtëse" : "qoshja, me shtresën mbrojtëse"; } } if (_snap.Length > 0) return best;
        if (from is { } o) { var e = Free(o); string said = _snap; foreach (var (p, _) in rims) for (int i = 0; i < p.Count; i++) if (said.Length == 0 && Geo.DistToSeg(e, p[i], p[(i + 1) % p.Count]) < tol) { var u = (e - o).Unit; var h = Hits(p, o, u).Where(x => x > 60).OrderBy(x => Math.Abs(x - (e - o).Len)).ToList(); if (h.Count > 0 && Math.Abs(h[0] - (e - o).Len) < tol) { _snap = "skaji me shtresën mbrojtëse"; return o + u * h[0]; } } _snap = said; return e; }
        foreach (var (p, _) in rims) for (int i = 0; i < p.Count; i++) { var c = Foot(q, p[i], p[(i + 1) % p.Count]); double d = (c - q).Len; if (d < at) { at = d; best = c; _snap = "skaji me shtresën mbrojtëse"; } } return _snap.Length > 0 ? best : Snap(q, tol, free);
        P2 Free(P2 o) { var u = Aim(o, q, free); return o + u * Along(o, u, Math.Max(0, (q - o).Dot(u)), tol, free); }
    }
    /// <summary>Kulmet mbaruan: ato në një vijë bien, pastaj pritet shpërndarja.</summary>
    bool CloseBent()
    {
        if (_pts.Count < 2) return false; for (int i = _pts.Count - 2; i > 0; i--) if (Geo.DistToSeg(_pts[i], _pts[i - 1], _pts[i + 1]) < 2) _pts.RemoveAt(i);
        double len = SlabBar.Len(_pts); if (len < 300) { Cancel(); return Say("Shufra është shumë e shkurtër."); } if (len > _r.MaxBarLength + 1) return Say($"Shufra del {Num.Cm(len)} cm, më e gjatë se {Num.Cm(_r.MaxBarLength)} cm: Ctrl+Z heq kulmin e fundit; vizatoje me dy polilinja që mbivendosen."); _bent = true; _at = null; Message = ""; Changed?.Invoke(); return true;
    }
    /// <summary>Heq kulmin e fundit gjatë vizatimit (Ctrl+Z).</summary>
    public bool DropPoint() { if (_tool != SlabTool.Poly || _pts.Count == 0) return false; if (_bent) _bent = false; else _pts.RemoveAt(_pts.Count - 1); _ghost = new(); Message = ""; Changed?.Invoke(); return true; }
    /// <summary>Sa larg nga shufra e parë është miu (me shenjë: ana ku shkojnë të tjerat), matur pingul me brinjën më të afërt.</summary>
    double Reach(P2 q) { var n = _pts.Count > 2 ? HandShape.Across(_pts) : (_pts[1] - _pts[0]).Unit.Perp; var c = Enumerable.Range(1, _pts.Count - 1).Select(i => Foot(q, _pts[i - 1], _pts[i])).MinBy(x => (x - q).Len); double d = (q - c).Len; return (q - c).Dot(n) < 0 ? -d : d; }
    HandSlabSet Bent(double reach, int? count = null)
    {
        var n = _pts.Count > 2 ? HandShape.Across(_pts) : (_pts[1] - _pts[0]).Unit.Perp; var q = new HandSlabSet { Top = Top, Role = SlabSet.Extra, Dia = _dia, S = _step, Count = count ?? (int)Math.Floor(Math.Abs(reach) / _step + 0.02) + 1 }; HandShape.Bend(q, _pts, reach < 0 ? n * -1 : n); return q;
    }
    bool FinishBent(double reach, int? count = null) { if (_pts.Count < 2 || !_bent) return false; var q = Bent(reach, count); var was = _pts.ToList(); Cancel(); if (Add($"Polilinjë {q.N}Ø{q.Dia}{(q.N > 1 ? "/" + Num.Cm5(q.S) : "")}", new[] { q })) return true; _pts.AddRange(was); _bent = true; return false; }

    // ------------------------------------------------------------------ rrjeta, shtesat, hapjet

    /// <summary>Rrjetë në një drejtkëndësh sipas akseve të panelit, e prerë te skajet dhe hapjet me shtresën mbrojtëse.</summary>
    bool AddGrid(P2 p, P2 q)
    {
        var w = Dirs((p + q) / 2); var res = new List<HandSlabSet>(); foreach (var u in w) { var n = u.Perp; double a0 = Math.Min(p.Dot(u), q.Dot(u)), a1 = Math.Max(p.Dot(u), q.Dot(u)), t0 = Math.Min(p.Dot(n), q.Dot(n)), t1 = Math.Max(p.Dot(n), q.Dot(n)); if (a1 - a0 < 300 || t1 - t0 < 300) return Say("Drejtkëndëshi është shumë i vogël."); res.AddRange(Fill(u, a0, a1, t0, t1, _step, _dia, Top, SlabSet.Extra)); }
        return Add($"Rrjetë Ø{_dia}/{Num.Cm5(_step)}", res);
    }
    /// <summary>Shufra drejt <paramref name="u"/> në kutinë [a0, a1] × [t0, t1], vetëm brenda soletës; copat me të njëjtin vazhdim bëhen një grup.</summary>
    List<HandSlabSet> Fill(P2 u, double a0, double a1, double t0, double t1, double step, int dia, bool top, string role)
    {
        var n = u.Perp; int c = (int)Math.Floor((t1 - t0) / step + 0.02) + 1; double off = (t1 - t0 - (c - 1) * step) / 2; var open = new List<(int Last, List<double[]> Rows)>(); var done = new List<List<double[]>>();
        for (int i = 0; i < c; i++)
        {
            double t = t0 + off + i * step; foreach (var (x0, x1) in Runs(n * t, u, a0, a1)) { if (x1 - x0 < 300) continue; int k = open.FindIndex(g => g.Last == i - 1 && Math.Min(g.Rows[^1][2], x1) - Math.Max(g.Rows[^1][1], x0) > 0.5 * Math.Min(g.Rows[^1][2] - g.Rows[^1][1], x1 - x0)); if (k < 0) { open.Add((i, new() { new[] { t, x0, x1 } })); continue; } open[k].Rows.Add(new[] { t, x0, x1 }); open[k] = (i, open[k].Rows); }
        }
        var res = new List<HandSlabSet>(); foreach (var (_, rows) in open)
        {
            double b0 = rows[0][1], s0 = rows[0][0]; bool same = rows.All(x => Math.Abs(x[1] - b0) < 1 && Math.Abs(x[2] - rows[0][2]) < 1);
            var q = new HandSlabSet { Top = top, Role = role, Dia = dia, S = step, At = n * s0 + u * b0, Ang = Math.Atan2(u.Y, u.X) * 180 / Math.PI, L = Math.Round(rows[0][2] - b0, 1), Count = rows.Count, Rows = same ? null : rows.Select(x => new[] { Math.Round(x[0] - s0, 1), Math.Round(x[1] - b0, 1), Math.Round(x[2] - b0, 1) }).ToList() }; HandShape.Canon(q); res.Add(q);
        }
        return res;
    }
    /// <summary>Pjesët e vijës o + u·x që bien brenda soletave, pa shtresën mbrojtëse te skajet dhe hapjet.</summary>
    List<(double A, double B)> Runs(P2 o, P2 u, double a0, double a1)
    {
        var cut = new List<(double X, double C)> { (a0, 0), (a1, 0) }; foreach (var s in Fl.Slabs) foreach (var poly in s.Holes.Prepend(s.Outer)) foreach (double x in Hits(poly, o, u)) if (x > a0 && x < a1) cut.Add((x, Cover(s))); foreach (var poly in _sup) foreach (double x in Hits(poly, o, u)) if (x > a0 && x < a1) cut.Add((x, Cover(S))); cut.Sort((p, q) => p.X.CompareTo(q.X));
        var res = new List<(double, double)>(); double? from = null; double to = 0; for (int i = 1; i < cut.Count; i++) { if (cut[i].X - cut[i - 1].X < 1) continue; bool inside = Within(o + u * ((cut[i].X + cut[i - 1].X) / 2)) || _sup.Any(q => Geo.Inside(q, o + u * ((cut[i].X + cut[i - 1].X) / 2))); if (inside) { from ??= cut[i - 1].X + cut[i - 1].C; to = cut[i].X - cut[i].C; } else if (from is { } f) { res.Add((f, to)); from = null; } }
        if (from is { } l) res.Add((l, to)); return res;
    }

    /// <summary>Shtesa mbi traun, murin ose kolonën e klikuar: e qendërzuar, 0.25·ln nga secila faqe, në gjithë gjatësinë e lirë të mbështetjes.</summary>
    bool AddExtra(P2 q, double tol)
    {
        bool top = !Fd.Raft; if (Fl.Cuts.Where(c => c.Column && c.Holds).OrderBy(c => (c.C - q).Len).FirstOrDefault(c => Geo.Inside(c.Poly, q) || Geo.DistToPoly(c.Poly, q) < tol) is { } col && Fd.Panels.FirstOrDefault(p => Geo.Inside(p.P.S.Outer, col.C) && (p.Flat || p.Way == "radier")) is { } flat) return OverColumn(col, flat, top);
        var sup = _sup.Where(s => Geo.Inside(s, q) || Geo.DistToPoly(s, q) < tol).OrderBy(s => Geo.Inside(s, q) ? 0 : Geo.DistToPoly(s, q)).ThenByDescending(s => Long(s).Len).FirstOrDefault(); if (sup is null) return Say("Kliko mbi një tra, mur ose kolonë.");
        var u = Near(sup, q); var w = u.Perp; foreach (var d in Dirs(q)) if (Math.Abs(w.Dot(d)) > Math.Cos(5 * Math.PI / 180)) w = d; var faces = Hits(sup, q, w); if (faces.Count < 2) { var c = Geo.Closest(sup, q); faces = Hits(sup, c + (Geo.Centroid(sup) - c).Unit * 20, w).Select(x => x + (c - q).Dot(w)).ToList(); } if (faces.Count < 2) return Say("Kliko mbi mes të traut ose murit.");
        double f0 = faces.Where(x => x <= 1).DefaultIfEmpty(faces[0]).Max(), f1 = faces.Where(x => x > f0 + 1).DefaultIfEmpty(faces[^1]).Min(), wide = f1 - f0; var m = q + w * ((f0 + f1) / 2); u = w.Perp; double lo = -1e9, hi = 1e9, ln = 0; bool s0 = false, s1 = false;
        foreach (int sg in new[] { -1, 1 })
        {
            var at = m + w * (sg * (wide / 2 + 120)); int i = Fd.Panels.FindIndex(p => p.A.Contains(at)); if (i < 0) continue; if (sg < 0) s0 = true; else s1 = true; var pd = Fd.Panels[i]; int j = Math.Abs(pd.W[0].Dot(w)) > 0.7 ? 0 : 1; ln = Math.Max(ln, pd.Ln[j]);
            foreach (var poly in _sup.Where(p => !ReferenceEquals(p, sup)).Concat(Fl.Slabs.SelectMany(s => s.Holes.Prepend(s.Outer)))) foreach (double x in Hits(poly, at, u)) if (x > 0) hi = Math.Min(hi, x); else lo = Math.Max(lo, x);
        }
        if (!s0 && !s1 || hi - lo < 300 || hi - lo > 60000) return Say("Pranë kësaj mbështetjeje nuk ka soletë.");
        if (Fd.Sets.FirstOrDefault(s => s.Role != SlabSet.Mesh && s.Layer == (top ? SlabLayer.Top : SlabLayer.Bottom) && Math.Abs(s.W.Dot(w)) > 0.95 && Math.Abs(SlabHand.Mid(s).Dot(w) - m.Dot(w)) < wide / 2 + 100 && Touches(s, m)) is { } have) { _tool = SlabTool.Select; Pick(IdOf(have)); return Say($"Këtu është grupi {have.Nr} ({have.Label()}): ndryshoje djathtas."); }
        double reach = Math.Max(Num.Up(_r.SlabExtraReach * ln, 50), _r.Anchorage(_dia)), c0 = Cover(S), a = -(wide / 2 + (s0 ? reach : -c0)), b = wide / 2 + (s1 ? reach : -c0), leg = LegFor(S); if (s0 && s1) { double add = (Num.Up(b - a, 50) - (b - a)) / 2; a -= add; b += add; } int n = Math.Max(1, (int)Math.Floor((hi - lo - 100) / _step + 0.02) + 1); double t0 = (lo + hi) / 2 - (n - 1) * _step / 2;
        var h = new HandSlabSet { Top = top, Role = SlabSet.Extra, Dia = _dia, S = _step, At = m + u * t0 + w * a, Ang = Math.Atan2(w.Y, w.X) * 180 / Math.PI, L = Math.Round(b - a, 1), Count = n, Leg0 = s0 ? 0 : leg, Leg1 = s1 ? 0 : leg }; HandShape.Canon(h); return Add($"Shtesë {n}Ø{_dia}/{Num.Cm5(_step)}", new[] { h });
    }
    bool OverColumn(PlanSheet.CutEl col, SlabPanelDesign pd, bool top)
    {
        var res = new List<HandSlabSet>(); var bb = 0.0; for (int j = 0; j < 2; j++)
        {
            var w = pd.W[j]; var n = w.Perp; double cw = col.Poly.Max(x => x.Dot(w)) - col.Poly.Min(x => x.Dot(w)), l = pd.Ln[j] > 0 ? pd.Ln[j] : 6000, half = Num.Up(cw / 2 + Math.Max(_r.FlatReach * l, _r.Anchorage(_dia)), 25), strip = Math.Max(1000, pd.ColStrip / 2); bb = Math.Max(bb, strip);
            res.AddRange(Fill(w, col.C.Dot(w) - half, col.C.Dot(w) + half, col.C.Dot(n) - strip / 2, col.C.Dot(n) + strip / 2, _step, _dia, top, SlabSet.Extra));
        }
        return Add($"Shtesa te {col.Mark} Ø{_dia}/{Num.Cm5(_step)}", res);
    }
    static P2 Long(IReadOnlyList<P2> s) => Enumerable.Range(0, s.Count).Select(i => s[(i + 1) % s.Count] - s[i]).MaxBy(v => v.Len);
    /// <summary>Drejtimi i faqes së gjatë më afër pikës (trarët dhe muret me hark kanë shumë faqe).</summary>
    static P2 Near(IReadOnlyList<P2> s, P2 q)
    {
        double most = Long(s).Len; return Enumerable.Range(0, s.Count).Select(i => (A: s[i], B: s[(i + 1) % s.Count])).Where(e => (e.B - e.A).Len >= 0.5 * most).MinBy(e => (Foot(q, e.A, e.B) - q).Len) is var e0 ? (e0.B - e0.A).Unit : new P2(1, 0);
    }

    /// <summary>Dy shufra diagonale te qoshet e hapjes, poshtë dhe sipër: 2·lbd, të paktën 120 cm, 5 cm jashtë qoshes.</summary>
    bool AddCorners(P2 q, double tol)
    {
        var all = Fl.Slabs.SelectMany(s => s.Holes.Select(h => (S: s, H: Geo.Clean(h)))).ToList(); var hit = all.FirstOrDefault(x => Geo.Inside(x.H, q)); P2? one = null;
        if (hit.H is null || hit.H.Any(v => (v - q).Len < tol)) { var near = all.SelectMany(x => x.H.Select(v => (x.S, x.H, V: v))).Where(x => (x.V - q).Len < tol).OrderBy(x => (x.V - q).Len).FirstOrDefault(); if (near.H is not null) { hit = (near.S, near.H); one = near.V; } } if (hit.H is null) return Say("Kliko brenda një hapjeje ose pranë qoshes së saj.");
        var poly = hit.H; double sg = Math.Sign(Geo.Area(poly)), len = Num.Up(Math.Max(1200, 2 * _r.Anchorage(_dia)), 50); var res = new List<HandSlabSet>();
        for (int i = 0; i < poly.Count; i++)
        {
            var v = poly[i]; if (one is { } o && (v - o).Len > 1) continue; var a = (v - poly[(i + poly.Count - 1) % poly.Count]).Unit; var b = (poly[(i + 1) % poly.Count] - v).Unit; if (a.Cross(b) * sg < 0.3) continue; var outw = (a - b).Unit; var w = outw.Perp;
            foreach (bool top in new[] { false, true })
            {
                var rows = new List<HandSlabSet>(); var o0 = v + outw * 60; double x0 = -len / 2, x1 = len / 2; bool ok = true;
                // të dyja shufrat brenda betonit: gjatësia e përbashkët, me shtresë mbrojtëse te skaji i hapjes tjetër
                foreach (double off in new[] { 0.0, 60 }) { var run = Runs(o0 + outw * off, w, -len / 2, len / 2).Where(r => r.Item1 < 0 && r.Item2 > 0).ToList(); if (run.Count == 0) { ok = false; break; } if (run[0].Item1 > -len / 2 + 1) x0 = Math.Max(x0, run[0].Item1 + 30); if (run[0].Item2 < len / 2 - 1) x1 = Math.Min(x1, run[0].Item2 - 30); }
                if (ok && x0 < 0 && x1 > 0 && x1 - x0 > 500) { var h = new HandSlabSet { Top = top, Role = SlabSet.Trim, Dia = _dia, S = 60, At = o0 + w * x0, Ang = Math.Atan2(w.Y, w.X) * 180 / Math.PI, L = Math.Round(x1 - x0, 1), Count = 2 }; if (w.Perp.Dot(outw) < 0) h.At += w.Perp * -60; HandShape.Canon(h); rows.Add(h); }
                res.AddRange(rows);
            }
        }
        return res.Count == 0 ? Say("Te kjo qoshe nuk ka vend për shufra diagonale.") : Add($"Diagonale 2Ø{_dia} te {(one is null ? "qoshet e hapjes" : "qoshja")}", res);
    }

    // ------------------------------------------------------------------ zhvendosja, kopjimi, rrotullimi, pasqyrimi, prerja

    P2 Vector(P2 q, double tol, bool free) { var o = _pts[0]; var p = Snap(q, tol, free); if (_snap.Length > 0) return p - o; var u = Aim(o, q, free, 5); double d = (q - o).Dot(u); return u * Num.Round(d, free ? 10 : 50); }
    bool Place(P2 v)
    {
        if (v.Len < 1) return false; bool copy = _tool == SlabTool.Copy; if (!copy) { Cancel(); bool ok = Shift(v); if (ok) _tool = SlabTool.Select; return ok; }
        var add = _sel.Select(Form).Where(f => f is not null).Select(f => { var c = f!.Copy(); c.From = null; c.At += v; return c; }).ToList(); var keep = _sel.ToList(); var o = _pts[0]; if (!Add("U kopjua", add)) return false; _pts.Clear(); _pts.Add(o); _ghost = new(); _at = null; _sel.Clear(); _sel.AddRange(keep.Where(_sets.ContainsKey)); Version++; Changed?.Invoke(); return true;
    }
    /// <summary>Këndi ku shkon grupi kur miu është te q: 5° të plota ose aksi i panelit (Shift = 1°).</summary>
    double TurnTo(P2 q, bool free) { var f = Form(_sel[0])!; var c = HandShape.Mid(f); if ((q - c).Len < 1) return HandShape.Deg(f); var u = Aim(c, q, free, 4); double a = Math.Atan2(u.Y, u.X) * 180 / Math.PI; _snap = Dirs(c).Any(d => Math.Abs(d.Cross(u)) < 0.002) ? "sipas aksit" : $"{Num.F(a, "0")}°"; return a; }
    bool Rotate(double to) { var f = Form(_sel[0])!; var c = HandShape.Mid(f); double d = to - HandShape.Deg(f); Cancel(); bool ok = Change($"{Many}këndi {Num.F(SlabHand.Deg(new P2(1, 0).Rot(to * Math.PI / 180)), "0.#")}°", q => { HandShape.Turn(q, _sel.Count > 1 ? c : HandShape.Mid(q), d); return null; }); if (ok) _tool = SlabTool.Select; return ok; }
    bool MirrorCopy(P2 o, P2 u) { var add = _sel.Select(Form).Where(f => f is not null).Select(f => { var c = f!.Copy(); c.From = null; HandShape.Mirror(c, o, u); return c; }).ToList(); bool ok = Add("U pasqyrua", add); if (ok) _tool = SlabTool.Select; return ok; }
    /// <summary>Pret grupin te pika; dy pjesët mbivendosen me l0 (mes rreth pikës).</summary>
    bool CutAt(string id, P2 q, bool plain)
    {
        var f = Form(id)!; if (f.Bent) return CutBent(id, f, q, plain); double x = Num.Round((q - f.At).Dot(f.W), 10), lap = plain ? 0 : Num.Up(_r.Lap(f.Dia), 50); if (f.Lines().Any(l => x - lap / 2 - l.A < 300 || l.B - x - lap / 2 < 300)) return Say($"Pranë skajit nuk pritet: secila pjesë duhet të ketë vend për mbivendosjen {Num.Cm(lap)} cm.");
        return Do(plain ? "Shufrat u prenë" : $"Shufrat u prenë me mbivendosje {Num.Cm(lap)} cm", next =>
        {
            if (Hold(next, id) is not { } a) return "Grupi nuk gjendet."; var b = a.Copy(); b.From = null; b.Id = NewId(next); HandShape.Free(a); HandShape.Free(b);
            if (a.Rows is { } ra && b.Rows is { } rb) { foreach (var l in ra) l[2] = x + lap / 2; foreach (var l in rb) l[1] = x - lap / 2; a.L = Math.Round(HandShape.Len(a), 1); b.L = Math.Round(HandShape.Len(b), 1); } else { b.At = a.At + a.W * (x - lap / 2); b.L = Math.Round(a.L - x + lap / 2, 1); a.L = Math.Round(x + lap / 2, 1); }
            a.Leg1 = 0; b.Leg0 = 0; next.First(h => h.Sets.Contains(a)).Sets.Add(b); foreach (var s in new[] { a, b }) { if (Bad(s) is { } e) return e; Own(next, s); } _after = new() { a.Id, b.Id }; return null;
        });
    }

    /// <summary>Pret polilinjën te vendi i klikuar, matur përgjatë saj.</summary>
    bool CutBent(string id, HandSlabSet f, P2 q, bool plain)
    {
        var all = Enumerable.Range(0, f.N).Select(i => f.Verts(i * f.Pitch)).MinBy(p => Enumerable.Range(1, p.Count - 1).Min(i => Geo.DistToSeg(q, p[i - 1], p[i])))!; double at = 0, x = 0, near = double.MaxValue; for (int i = 1; i < all.Count; i++) { var c = Foot(q, all[i - 1], all[i]); if ((c - q).Len < near) { near = (c - q).Len; x = at + (c - all[i - 1]).Len; } at += (all[i] - all[i - 1]).Len; }
        double len = at, lap = plain ? 0 : Num.Up(_r.Lap(f.Dia), 50); x = Num.Round(x, 10); if (x - lap / 2 < 300 || len - x - lap / 2 < 300) return Say($"Pranë skajit nuk pritet: secila pjesë duhet të ketë vend për mbivendosjen {Num.Cm(lap)} cm.");
        return Do(plain ? "Shufrat u prenë" : $"Shufrat u prenë me mbivendosje {Num.Cm(lap)} cm", next =>
        {
            if (Hold(next, id) is not { } a) return "Grupi nuk gjendet."; var b = a.Copy(); b.From = null; b.Id = NewId(next); var v = a.Verts(0); double p = a.Pitch; var n = a.W.Perp; var a0 = a.W; double ang = a.Ang; int c = a.N; var h = next.First(o => o.Sets.Contains(a));
            // të dyja pjesët mbajnë drejtimin e shpërndarjes të grupit: ndryshe do të largoheshin njëra nga tjetra
            Take(a, HandShape.Part(v, 0, x + lap / 2)); Take(b, HandShape.Part(v, x - lap / 2, len)); h.Sets.Add(b); foreach (var s in new[] { a, b }) { if (Bad(s) is { } e) return e; Own(next, s); } _after = new() { a.Id, b.Id }; return null;
            void Take(HandSlabSet s, List<P2> l)
            {
                s.Cut = 0; s.Rows = null; s.At = l[0]; s.L = Math.Round(SlabBar.Len(l), 1); if (l.Count > 2) { s.Path = l.Skip(1).Select(o => new[] { Math.Round((o - l[0]).Dot(a0), 1), Math.Round((o - l[0]).Dot(n), 1) }).ToList(); s.Ang = ang; s.S = Math.Round(p * HandSlabSet.Slant(l, n), 1); HandShape.Canon(s); return; }
                var w = (l[1] - l[0]).Unit; s.Path = null; s.Ang = Math.Atan2(w.Y, w.X) * 180 / Math.PI; s.L = Math.Round((l[1] - l[0]).Len, 1); double t = p * n.Dot(w.Perp), sh = p * n.Dot(w); if (c > 1) s.S = Math.Round(Math.Abs(t), 1); s.Count = c; if (Math.Abs(sh) > 1 || t < 0) s.Rows = Enumerable.Range(0, c).Select(i => new[] { Math.Round(i * t, 1), Math.Round(i * sh, 1), Math.Round(i * sh + s.L, 1) }).OrderBy(o => o[0]).ToList(); HandShape.Canon(s);
            }
        });
    }

    // ------------------------------------------------------------------ tërheqja

    /// <summary>Kapëset e grupit të vetëm: tetë katrorë (skajet, anët, qoshet) dhe rrethi i këndit, larg skajit sa <paramref name="arm"/> mm.</summary>
    public List<(string Kind, P2 At)> Grips(double arm)
    {
        if (_tool == SlabTool.Select && Locked.Length == 0 && Cut >= 0) return CutGrips(); var res = new List<(string, P2)>(); if (_tool != SlabTool.Select || Locked.Length > 0 || One is null || Form(_sel[0]) is not { } f) return res; double a = HandShape.A(f), b = HandShape.B(f), t0 = HandShape.T0(f), t1 = HandShape.T1(f), am = (a + b) / 2, tm = (t0 + t1) / 2; P2 At(double t, double x) => HandShape.Point(f, t, x);
        if (f.Bent)
        {
            var mid = f.Verts(f.N / 2 * f.Pitch); if (t1 - t0 > 1) foreach (var (k, t) in new[] { ("0", t0), ("1", t1) }) res.Add((k, SlabBar.Along(f.Verts(t), f.L / 2))); for (int i = 0; i < mid.Count; i++) res.Add(($"v{i}", mid[i])); res.Add(("rot", At(tm, b + arm))); return res;
        }
        res.Add(("a", At(tm, a))); res.Add(("b", At(tm, b))); res.Add(("0", At(t0, am))); res.Add(("1", At(t1, am))); foreach (var (k, t, x) in new[] { ("a0", t0, a), ("a1", t1, a), ("b0", t0, b), ("b1", t1, b) }) if (t1 - t0 > 1) res.Add((k, At(t, x))); res.Add(("rot", At(tm, b + arm))); return res;
    }
    public string? GripAt(P2 q, double tol, double arm) => Grips(arm).Where(g => (g.At - q).Len <= tol).OrderBy(g => g.Kind.Length == 1 || g.Kind[^2] == 'v' ? 0 : 1).ThenBy(g => (g.At - q).Len).Select(g => g.Kind).FirstOrDefault();
    void StartGhost(string kind, P2 q) { _drag = kind; _from = q; _moved = false; _ghost = _sel.Select(id => (id, Form(id)!)).Where(x => x.Item2 is not null).Select(x => (x.id, x.Item2.Copy())).ToList(); }
    /// <summary>Nis tërheqjen e një kapëseje, të grupit nën miun, ose të dritares së zgjedhjes kur nuk ka gjë poshtë.</summary>
    public bool StartDrag(P2 q, double tol, double arm)
    {
        if (_tool != SlabTool.Select) return false; if (GripAt(q, tol, arm) is { } g) { StartGhost(g, q); return true; } if (Locked.Length == 0 && NoteAt(q, tol) is { Length: > 0 } nid) { if (nid != _note) PickNote(nid); StartNote(q); return true; } if (CutNear(q, tol * 0.6) is >= 0 and var ck) { if (ck != Cut || Locked.Length > 0) return false; var l = Fd.Cuts[ck].Pts; StartGhost($"kufi:s{Enumerable.Range(1, l.Count - 1).MinBy(i => Geo.DistToSeg(q, l[i - 1], l[i]))}", q); return true; } var (id, _) = HitAt(q, tol); if (id.Length > 0 && _sel.Contains(id) && Locked.Length == 0) { StartGhost("body", q); return true; } if (id.Length > 0) return false; _drag = "dritare"; _from = q; _moved = false; _at = q; return true;
    }
    public void Drag(P2 q, double tol, bool free)
    {
        if (_drag is not { } g) return; if (!_moved && (q - _from).Len < tol / 2) return; _moved = true; _at = q; if (g == "dritare") { Changed?.Invoke(); return; } if (g == "shenim") { DragNote(q, tol, free); Changed?.Invoke(); return; } if (g.StartsWith("kufi")) { DragCut(g, q, tol, free); Changed?.Invoke(); return; }
        _ghost = _sel.Select(id => (Id: id, Q: Form(id)!)).Where(x => x.Q is not null).Select(x => (x.Id, x.Q.Copy())).ToList(); if (_ghost.Count == 0) return; var f = _ghost[0].Q;
        if (g == "body") { var o = HandShape.Point(f, HandShape.T0(f), HandShape.A(f)); var p = Snap(o + (q - _from), tol, free); var v = _snap.Length > 0 ? p - o : Round(q - _from, f, free); foreach (var (_, x) in _ghost) x.At += v; Changed?.Invoke(); return; }
        if (g == "rot") { double a = TurnTo(q, free); HandShape.Turn(f, HandShape.Mid(f), a - HandShape.Deg(f)); Changed?.Invoke(); return; }
        if (g[0] == 'v' && f.Bent)
        {
            double t = f.N / 2 * f.Pitch; var v = f.Verts(t); int i = int.Parse(g.AsSpan(1)); if (i >= v.Count) return; var o = v[i == 0 ? 1 : i - 1]; var p = Knee(q, tol, free, o); if ((p - o).Len >= 60 && (i == 0 || i == v.Count - 1 || (p - v[i + 1]).Len >= 60)) v[i] = p; string s = _snap; HandShape.Reshape(f, t, v); _snap = $"{Num.Cm((v[i] - o).Len)} cm{(s.Length > 0 ? ", " + s : "")}"; Changed?.Invoke(); return;
        }
        if (f.Bent && g is "a" or "b" && f.Bent) { bool end = g == "b"; var v = f.Verts(f.N / 2 * f.Pitch); var o = end ? v[^2] : v[1]; var e = end ? v[^1] : v[0]; var u = (e - o).Unit; double len = Math.Max(100, Along(o, u, Math.Max(100, (q - o).Dot(u)), tol, free)), d = len - (e - o).Len; string s = _snap; HandShape.End(f, end, end ? d : -d); _snap = $"{Num.Cm(HandShape.Len(f))} cm{(s.Length > 0 ? ", " + s : "")}"; Changed?.Invoke(); return; }
        double tm = (HandShape.T0(f) + HandShape.T1(f)) / 2, x0 = HandShape.A(f), x1 = HandShape.B(f); string snap = "";
        if (g.Contains('b')) { var o = HandShape.Point(f, tm, x0); double len = Along(o, f.W, Math.Max(150, (q - o).Dot(f.W)), tol, free); snap = _snap; HandShape.End(f, true, Math.Max(150, len) - (x1 - x0)); }
        if (g.Contains('a')) { var o = HandShape.Point(f, tm, x1); double len = Along(o, f.W * -1, Math.Max(150, (o - q).Dot(f.W)), tol, free); snap = _snap; HandShape.End(f, false, x1 - x0 - Math.Max(150, len)); }
        if (g.Contains('a') || g.Contains('b')) _snap = snap = $"{Num.Cm(HandShape.Len(f))} cm{(snap.Length > 0 ? ", " + snap : "")}";
        if (g.Contains('0') || g.Contains('1'))
        {
            double t0 = HandShape.T0(f), t1 = HandShape.T1(f), t = (q - (f.Bent ? SlabBar.Along(f.Verts(0), f.L / 2) : f.At)).Dot(f.W.Perp); int n = Math.Max(1, (int)Math.Round((g.Contains('1') ? t - t0 : t1 - t) / f.Pitch) + 1); HandShape.Zone(f, g.Contains('1') ? t0 : t1 - (n - 1) * f.Pitch, n); _snap = snap.Length > 0 ? snap : $"{n} copa";
        }
        Changed?.Invoke();
    }
    P2 Round(P2 v, HandSlabSet f, bool free) { double r = free ? 10 : 50; return f.W * Num.Round(v.Dot(f.W), r) + f.W.Perp * Num.Round(v.Dot(f.W.Perp), r); }
    /// <summary>Lëshimi i miut: ndryshimi hyn si një hap i zbrapsjes. Dritarja majtas→djathtas merr grupet e plota, djathtas→majtas edhe ato që i prek.</summary>
    public bool EndDrag(bool ctrl = false)
    {
        if (_drag is not { } g) return false; bool moved = _moved; var ghost = _ghost; var line = _line; var note = _new; string said = _snap; var from = _from; var to = _at ?? _from; Cancel();
        if (g == "dritare") { if (!moved) return Click(from, _lastTol, false, ctrl); PickAll(InWindow(from, to), ctrl); return true; } if (!moved) { Changed?.Invoke(); return false; }
        if (g == "shenim") return note is not null && EndNote(note); if (g.StartsWith("kufi")) return EndCut(line, said.Length > 0 && g[5] == 's' ? $"Kufiri {said}" : "Kufiri u ndryshua");
        int i = 0; return Change(g == "body" ? "U zhvendos" : g == "rot" ? $"Këndi {Num.F(ghost[0].Q.Ang, "0.#")}°" : g.Length == 1 && g is "0" or "1" ? $"{ghost[0].Q.N} copa" : $"Gjatësia {Num.Cm(HandShape.Len(ghost[0].Q))} cm", q => { var s = ghost[i++].Q; q.At = s.At; q.Ang = s.Ang; q.L = s.L; q.Count = s.Count; q.S = s.S; q.Rows = s.Rows; q.Path = s.Path; q.Cut = s.Cut; q.Leg0 = s.Leg0; q.Leg1 = s.Leg1; return null; });
    }
    double _lastTol = 50;
    List<string> InWindow(P2 a, P2 b)
    {
        var w = new Box(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)); bool full = b.X >= a.X; var res = new List<string>(); foreach (var (id, s) in _sets)
        {
            if (!Visible(s)) continue; if (s.Bars.All(x => x.Pts.All(w.Contains)) || !full && s.Bars.Any(x => x.Pts.Zip(x.Pts.Skip(1)).Any(e => Crosses(e.First, e.Second)))) res.Add(id);
        }
        return res; bool Crosses(P2 p, P2 q) { for (int i = 0; i <= 40; i++) if (w.Contains(p + (q - p) * (i / 40.0))) return true; return false; }
    }

    // ------------------------------------------------------------------ miu dhe tastet

    public void Move(P2 q, double tol, bool free = false)
    {
        _lastTol = tol; if (_drag is not null) { Drag(q, tol, free); return; } if (_tool == SlabTool.Select) { var (id, _) = HitAt(q, tol); string? o = id.Length > 0 ? id : null; if (o != _over) { _over = o; Changed?.Invoke(); } return; }
        _at = q; _snap = ""; switch (_tool)
        {
            case SlabTool.Straight or SlabTool.Hook or SlabTool.U: _at = _pts.Count == 0 ? Snap(q, tol, free) : _pts.Count == 1 ? End(q, tol, free) : q; if (_pts.Count == 2) { double d = Spread(q, tol, free); _ghost = new() { ("", Bar(d)) }; _snap = $"{_ghost[0].Q.N} copa{(_snap.Length > 0 ? ", " + _snap : "")}"; } else if (_pts.Count == 1 && (_at.Value - _pts[0]).Len > 100) _snap = $"{Num.Cm((_at.Value - _pts[0]).Len)} cm{(_snap.Length > 0 ? ", " + _snap : "")}"; break;
            case SlabTool.Poly: if (_bent) { _at = q; double d = Reach(q); _ghost = new() { ("", Bent(d)) }; _snap = $"{_ghost[0].Q.N} copa"; } else { _at = Knee(q, tol, free); if (_pts.Count > 0 && (_at.Value - _pts[^1]).Len > 50) _snap = $"{Num.Cm((_at.Value - _pts[^1]).Len)} cm{(_snap.Length > 0 ? ", " + _snap : "")}"; } break;
            case SlabTool.Grid: _at = Snap(q, tol, free); break;
            case SlabTool.Zone: _at = CutPoint(q, tol, free); break;
            case SlabTool.Label or SlabTool.Dim: MoveNote(q, tol, free); break;
            case SlabTool.Move or SlabTool.Copy when _sel.Count > 0: if (_pts.Count == 0) { _at = Snap(q, tol, free); break; } { var v = Vector(q, tol, free); _at = _pts[0] + v; _ghost = _sel.Select(id => { var c = Form(id)!.Copy(); c.At += v; return (id, c); }).ToList(); _snap = $"{Num.Cm(v.Len)} cm{(_snap.Length > 0 ? ", " + _snap : "")}"; break; }
            case SlabTool.Rotate when _sel.Count > 0: { var c0 = HandShape.Mid(Form(_sel[0])!); double a = TurnTo(q, free), d = a - HandShape.Deg(Form(_sel[0])!); _ghost = _sel.Select(id => { var c = Form(id)!.Copy(); HandShape.Turn(c, _sel.Count > 1 ? c0 : HandShape.Mid(c), d); return (id, c); }).ToList(); break; }
            case SlabTool.Mirror when _sel.Count > 0: if (_pts.Count == 0) { _at = Snap(q, tol, free); break; } { var u = Aim(_pts[0], q, free); _at = _pts[0] + u * (q - _pts[0]).Dot(u); if ((q - _pts[0]).Len > 50) _ghost = _sel.Select(id => { var c = Form(id)!.Copy(); HandShape.Mirror(c, _pts[0], u); return (id, c); }).ToList(); break; }
            case SlabTool.Stretch when _base.Length > 0: _drag = _base; _moved = true; Drag(q, tol, free); _drag = null; break;
            default: { var (id, _) = HitAt(q, tol); _over = id.Length > 0 ? id : null; break; }
        }
        Changed?.Invoke();
    }
    public void Leave() { if (_drag is not null || _at is null && _over is null) return; _at = null; _over = null; _snap = ""; if (_pts.Count == 0) _ghost = new(); _new = null; Changed?.Invoke(); }

    /// <summary>Vlera e shkruar poshtë: gjatësia (mm) e shufrës ose e zhvendosjes, zona e shpërndarjes; te rrotullimi gradët.</summary>
    public bool TypeValue(double v)
    {
        if (_tool == SlabTool.Rotate && _sel.Count > 0) return Rotate(HandShape.Deg(Form(_sel[0])!) + v); if (v <= 0) return false;
        if (_tool == SlabTool.Poly && _pts.Count > 0) { if (_bent) return FinishBent(_ghost.Count > 0 && _at is { } g && Reach(g) < 0 ? -v : v); if (v < 60) return Say("Brinja është shumë e shkurtër."); var u = _at is { } m && (m - _pts[^1]).Len > 1 ? (m - _pts[^1]).Unit : Dirs(_pts[^1])[0]; _pts.Add(_pts[^1] + u * v); Changed?.Invoke(); return true; }
        if (Single(_tool) && _pts.Count == 1) { var u = _at is { } m && (m - _pts[0]).Len > 1 ? (m - _pts[0]).Unit : Dirs(_pts[0])[0]; if (v < 150) return Say("Shufra është shumë e shkurtër."); _pts.Add(_pts[0] + u * v); Changed?.Invoke(); return true; }
        if (Single(_tool) && _pts.Count == 2) { double sg = _ghost.Count > 0 && _at is { } m && (m - _pts[0]).Dot((_pts[1] - _pts[0]).Perp) < 0 ? -1 : 1; return Finish(sg * v); }
        if (_tool is SlabTool.Move or SlabTool.Copy && _pts.Count == 1 && _at is { } a && (a - _pts[0]).Len > 1) return Place((a - _pts[0]).Unit * v); return false;
    }
    /// <summary>Vlera e shkruar është në gradë (rrotullimi), jo në cm.</summary>
    public bool Degrees => _tool == SlabTool.Rotate;
    /// <summary>Shufra është vizatuar dhe pritet deri ku shpërndahet.</summary>
    public bool Spreading => _bent || Single(_tool) && _pts.Count == 2;
    public double? Reaching => _tool is SlabTool.Rotate ? _ghost.Count > 0 ? HandShape.Deg(_ghost[0].Q) : null : _tool is SlabTool.Poly && !_bent ? _pts.Count > 0 && _at is { } z ? (z - _pts[^1]).Len : null : _pts.Count == 2 || _bent ? _ghost.Count > 0 ? HandShape.T1(_ghost[0].Q) - HandShape.T0(_ghost[0].Q) : null : _pts.Count == 1 && _at is { } p ? (p - _pts[0]).Len : null;
    /// <summary>Enter: shpërndan shufrën me numrin e copave të rreshtit poshtë.</summary>
    public bool Enter() => _tool == SlabTool.Zone && _pts.Count >= 2 ? FinishCut() : _tool == SlabTool.Poly ? _bent ? FinishBent(_ghost.Count > 0 && _at is { } g && Reach(g) < 0 ? -1 : 1, _count) || true : _pts.Count >= 2 && (CloseBent() || true) : Single(_tool) && _pts.Count == 2 && Finish(_ghost.Count > 0 && _at is { } m && (m - _pts[0]).Dot((_pts[1] - _pts[0]).Perp) < 0 ? -1 : 1, _count);
    /// <summary>Esc: lë vizatimin, pastaj mjetin, pastaj zgjedhjen; false kur nuk mbeti gjë për të lënë.</summary>
    public bool Escape()
    {
        if (_pts.Count > 0 || _drag is not null || _base.Length > 0 || _of.Length > 0) { Cancel(); Message = ""; Changed?.Invoke(); return true; } if (_tool != SlabTool.Select) { Tool = SlabTool.Select; return true; } if (_sel.Count > 0 || Panel >= 0 || Cut >= 0 || Note is not null) { Unpick(); return true; } return false;
    }
}
