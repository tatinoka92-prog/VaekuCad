using Vk.Core.Analysis;
using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>
/// Vijat te redaktori (moduli "Vija"): vizatimi (vijë, polilinjë, spline, drejtkëndësh, rreth), zgjedhja, kapjet, lëvizja dhe kthimi në
/// kolonë, tra, mur, mur bazamenti, soletë ose çarje me përmasat e panelit të atij mjeti.
/// </summary>
public sealed partial class PlanEditor
{
    // ---------------- vija e re
    public LineForm LineForm { get => _lineForm; set { if (_lineForm == value) return; _lineForm = value; Cancel(); Track(); Update(); } }
    LineForm _lineForm;
    /// <summary>Ku kthehet vija sapo mbaron (kolona me polilinjë); None = mbetet vijë.</summary>
    public LineTo Into { get; set; }
    /// <summary>Këndi i drejtkëndëshit të ri (gradë), p.sh. ai i akseve të kthyera.</summary>
    public double RectAngle { get; set; }
    public bool LineDash { get; set; }
    public bool LinePrint { get; set; }
    public bool LineAll { get; set; }

    /// <summary>Vijat e planit të hapur.</summary>
    public IEnumerable<PlanLine> Lines => S.Notes.Lines.Where(l => l.On(Level));
    /// <summary>Id-të e vijave të zgjedhura.</summary>
    public List<string> SelLines { get; } = new();
    public IEnumerable<PlanLine> LinesOf() => SelLines.Select(i => S.Notes.Lines.FirstOrDefault(l => l.Id == i)).OfType<PlanLine>();
    /// <summary>E vetmja vijë e zgjedhur (pa elemente).</summary>
    public PlanLine? OneLine => SelLines.Count == 1 && Sel.Count == 0 ? LinesOf().FirstOrDefault() : null;
    /// <summary>Vijat si do dalin pas veprimit, për pamjen blu.</summary>
    public List<PlanLine> GhostLines { get; } = new();
    /// <summary>Një vijë u shtua, ndryshoi ose u hoq: gjeometria e modelit është e njëjtë.</summary>
    public event Action? LinesChanged;

    static string LineCount(int n) => n == 1 ? "1 vijë" : $"{n} vija";

    bool PolyNow => Tool == PlanTool.Slab && SlabForm == SlabForm.Poly || Tool == PlanTool.Line && LineForm == LineForm.Poly || Tool == PlanTool.Pool && PoolForm == PoolForm.Poly;
    bool RectNow => Tool == PlanTool.Hole || Tool == PlanTool.Slab && SlabForm == SlabForm.Rect || Tool == PlanTool.Line && LineForm == LineForm.Rect || Tool == PlanTool.Dig && DigForm == DigForm.Rect || Tool == PlanTool.Pool && PoolForm == PoolForm.Rect || Tool == PlanTool.Found && FoundMode == FoundMode.Pit || StairBoxNow;
    bool CircleNow => Tool == PlanTool.Slab && SlabForm == SlabForm.Circle || Tool == PlanTool.Line && LineForm == LineForm.Circle || Tool == PlanTool.Pool && PoolForm == PoolForm.Circle;
    double RectRot => Tool is PlanTool.Line or PlanTool.Dig or PlanTool.Pool || Tool == PlanTool.Found && FoundMode == FoundMode.Pit ? RectAngle * Math.PI / 180 : Tool == PlanTool.Stair ? StairRot * Math.PI / 180 : 0;
    /// <summary>Përmasat e shkruara (gjerësi; lartësi) nga ana e kursorit, në drejtimin e drejtkëndëshit.</summary>
    P2 BoxBy(P2 v, P2 to) { var d = to.Rot(-RectRot); return new P2(Math.Abs(v.X) * (d.X < 0 ? -1 : 1), Math.Abs(v.Y) * (d.Y < 0 ? -1 : 1)).Rot(RectRot); }

    void LinesRead() { _snap = new PlanSnap(S.Live, Lv, Lines); SelLines.RemoveAll(i => !Lines.Any(l => l.Id == i)); }
    void LinesBack() { Refresh(); LinesRead(); LinesChanged?.Invoke(); }

    /// <summary>Ndryshon vijat si një veprim që zbrapset.</summary>
    public void EditLines(Action<List<PlanLine>> f, string message = "", string? merge = null)
    {
        S.EditNotes(n => f(n.Lines), merge);
        if (message.Length > 0) Message = message;
        if (_all is not null) return;
        LinesRead(); LinesChanged?.Invoke(); Changed?.Invoke();
    }
    /// <summary>Ndryshon vijat e zgjedhura (vijë e ndërprerë, te fleta, në çdo kat).</summary>
    public void SetLines(Action<PlanLine> f) { var ids = SelLines.ToHashSet(); if (ids.Count > 0) EditLines(l => { foreach (var x in l.Where(x => ids.Contains(x.Id))) f(x); }); }

    // ================================================================= zgjedhja

    /// <summary>Vija nën pikë; klikimi i dytë në të njëjtin vend merr elementin poshtë saj.</summary>
    bool PickLine(P2 q, double tol, bool add)
    {
        var at = Lines.Select(l => (l, D: l.Dist(q))).Where(x => x.D <= tol).OrderBy(x => x.D).Select(x => x.l).ToList(); if (at.Count == 0) return false;
        if (add) { if (!SelLines.Remove(at[0].Id)) SelLines.Add(at[0].Id); return true; }
        int i = SelLines.Count == 1 && Sel.Count == 0 ? at.FindIndex(l => l.Id == SelLines[0]) : -1;
        if (i == at.Count - 1 && Lv.At(q, tol).Count > 0) return false;
        Sel.Clear(); SelLines.Clear(); SelHole = null; NoDig(); SelLines.Add(at[(i + 1) % at.Count].Id); return true;
    }

    void WindowLines(Box w, bool cross)
    {
        foreach (var l in Lines)
        {
            var p = l.Pts(); if (p.Count == 0) continue; bool In(P2 q) => q.X >= w.MinX && q.X <= w.MaxX && q.Y >= w.MinY && q.Y <= w.MaxY;
            bool on = p.All(In) || cross && (p.Any(In) || Cuts(p, l.Ring));
            if (on && !SelLines.Contains(l.Id)) SelLines.Add(l.Id);
        }
        bool Cuts(List<P2> p, bool ring)
        {
            var c = new[] { w.Min, new P2(w.MaxX, w.MinY), w.Max, new P2(w.MinX, w.MaxY) };
            for (int i = ring ? 0 : 1; i < p.Count; i++) for (int k = 0; k < 4; k++) if (Geo.Intersect(p[(i + p.Count - 1) % p.Count], p[i], c[k], c[(k + 1) % 4], out _)) return true;
            return false;
        }
    }

    public void SelectLines(IEnumerable<string> ids) { Sel.Clear(); SelHole = null; SelLines.Clear(); SelLines.AddRange(ids.Where(i => Lines.Any(l => l.Id == i))); Changed?.Invoke(); }

    // ================================================================= vizatimi

    /// <summary>Kulmet e drejtkëndëshit me diagonale a–q, të kthyer me këndin e panelit.</summary>
    List<P2> RectPts(P2 a, P2 q) { var d = (q - a).Rot(-RectRot); return new[] { new P2(0, 0), new P2(d.X, 0), d, new P2(0, d.Y) }.Select(v => R(a + v.Rot(RectRot))).ToList(); }

    /// <summary>Vija që del nëse mbaron te q; null kur nuk ka ende gjatësi.</summary>
    PlanLine? NewLine(P2 q, bool closed)
    {
        if (Points.Count == 0) return null; var l = new PlanLine { Level = Level.Id, All = LineAll, Form = LineForm, Dash = LineDash, Print = LinePrint };
        switch (LineForm)
        {
            case LineForm.Line: l.P = new() { R(Points[^1]), R(q) }; break;
            case LineForm.Rect: l.P = RectPts(Points[0], q); l.Closed = true; var d = (q - Points[0]).Rot(-RectRot); if (Math.Min(Math.Abs(d.X), Math.Abs(d.Y)) < 10) return null; break;
            case LineForm.Circle: l.P = new() { R(Points[0]) }; l.R = TypedR() is { } t ? Math.Abs(t) : Math.Round((q - Points[0]).Len / 10) * 10; break;
            default:
                l.P = Points.Select(R).ToList(); l.Closed = closed && Points.Count > 2;
                if (LineForm == LineForm.Poly && _bulge.Any(b => b != 0)) l.Bulge = _bulge.Select(b => Math.Round(b, 6)).ToList(); break;
        }
        return l.Error.Length > 0 ? null : l;
    }

    /// <summary>Pika tjetër e vijës që vizatohet; te vija, drejtkëndëshi dhe rrethi e dyta e mbaron.</summary>
    void LinePoint(P2 q)
    {
        if (LineForm is LineForm.Poly or LineForm.Spline || Points.Count == 0) { AddPoint(q); return; }
        Cursor = q; LineFinish(false);
    }

    /// <summary>Enter pa numër: polilinja dhe spline mbarojnë të hapura, vija e shumëfishtë ndalon.</summary>
    void LineEnd()
    {
        if (LineForm == LineForm.Line) { Points.Clear(); return; }
        if (LineForm is LineForm.Poly or LineForm.Spline)
        {
            if (_arcOpen) { CloseArc(Cursor); if (_arcOpen || Points.Count == 0) return; }
            if (Points.Count < 2) { Message = "Vija: duhen të paktën dy pika"; return; }
            // konturë për kolonë, soletë ose çarje: Enter e mbyll
            LineFinish(Into is LineTo.Column or LineTo.Slab or LineTo.Hole); return;
        }
        LineFinish(false);
    }

    void LineFinish(bool closed)
    {
        var l = NewLine(Cursor, closed); var end = Cursor;
        if (l is null) { Message = LineForm == LineForm.Circle ? "Rrethi: largoje mausin nga qendra, ose shkruaj rrezen në cm" : "Vija është shumë e shkurtër"; return; }
        Points.Clear(); _bulge.Clear(); _arcOpen = false; GhostPoly.Clear(); GhostLines.Clear(); Typed = "";
        if (Into == LineTo.None) AddLine(l); else ConvertLines(new[] { l }, Into, false, false);
        // vija vazhdon nga skaji i fundit (si LINE), deri te Esc ose Enter
        if (LineForm == LineForm.Line) Points.Add(end);
    }

    /// <summary>Shton një vijë të gatshme (Claude, provat).</summary>
    public bool AddLine(PlanLine l)
    {
        if (l.Error is { Length: > 0 } why) { Message = Cap1(why); return false; }
        l.Id = S.Notes.NextLine(); if (l.Level.Length == 0) l.Level = Level.Id;
        EditLines(x => x.Add(l), "+ " + l.Text()); return true;
    }

    /// <summary>Pamja e vijës që po vizatohet; kur do bëhet element, edhe gjurma e tij.</summary>
    void LineShape(P2 q)
    {
        if (LineForm is LineForm.Poly)
        {
            GhostOpen = true; GhostPoly.AddRange(Draft(q, true));
            if (Into is LineTo.Column or LineTo.Slab or LineTo.Hole && GhostPoly.Count > 2 && !_arcOpen) GhostOpen = false; return;
        }
        if (LineForm == LineForm.Spline) { GhostOpen = true; GhostPoly.AddRange(PlanLine.Spline((q - Points[^1]).Len > 1 ? Points.Append(q).ToList() : Points, false)); return; }
        if (NewLine(q, false) is not { } l) return;
        GhostOpen = !l.Ring; GhostPoly.AddRange(l.Pts());
        // vija që bëhet tra ose mur: pjesët e saj, si te mjetet + Tra dhe + Mur
        if (l.Form == LineForm.Line && Into is LineTo.Beam or LineTo.Wall or LineTo.Basement) As(Into, () => { LineGhost(l.P[0], l.P[1]); return true; });
    }

    // ================================================================= kapjet, lëvizja, fshirja

    (string Kind, int Index)? _lineGrip;
    bool LineGrip => _lineGrip is not null && Base is not null;
    /// <summary>Kapja e një vije që pret rreze: rrethi ose harku.</summary>
    bool LineArc => LineGrip && _lineGrip!.Value.Kind is "~rrezja" or "~harku" && LineGrip;
    /// <summary>Ka një pikë kapjeje të zgjedhjes nën maus.</summary>
    public bool OnGrip(P2 q, double tol) => GripAt(q, tol) is not null;

    void StartLineGrip((P2 At, string Kind, int Index) g, PlanTool tool)
    {
        Base = g.At; if (g.Kind == "~lëviz" || tool is not (PlanTool.Select or PlanTool.Stretch)) { if (tool is PlanTool.Select or PlanTool.Stretch) Tool = PlanTool.Move; return; }
        _lineGrip = (g.Kind, g.Index); Tool = PlanTool.Stretch;
    }

    /// <summary>Vija e zgjedhur me pikën e kapur te q (ose me rrezen e shkruar).</summary>
    PlanLine? Gripped(P2 q)
    {
        if (OneLine is not { } l || _lineGrip is not { } g) return null; var c = l.Copy();
        if (g.Kind == "~rrezja") { c.R = TypedR() is { } t ? Math.Abs(t) : Math.Round((q - c.C).Len / 10) * 10; return c.R < 10 ? null : c; }
        if (g.Kind == "~harku" && TypedR() is { } r)
        {
            P2 a = c.P[g.Index], b = c.P[(g.Index + 1) % c.P.Count]; double k = Contour.BulgeOf((b - a).Len, Math.Abs(r) * Math.Sign(l.Bulge![g.Index])); if (k == 0) return null;
            c.Bulge![g.Index] = k; return c;
        }
        c.SetGrip(g.Kind, g.Index, q); return c;
    }
    double LineRadius(P2 q) => Gripped(q) is not { } l ? 0 : l.Round ? l.R : _lineGrip is { } g && l.Bulge is { } b && b[g.Index] != 0 ? Contour.RadiusOf((l.P[(g.Index + 1) % l.P.Count] - l.P[g.Index]).Len, b[g.Index]) : 0;

    void LineGripTo(P2 q)
    {
        if (Gripped(q) is not { } l || l.Error.Length > 0) { Message = "Rrezja ose vendi nuk vlen"; return; }
        EditLines(x => x[x.FindIndex(y => y.Id == l.Id)] = l, l.Text()); Drop();
    }

    void LinesGhost(P2 q)
    {
        if (Tool is PlanTool.Mirror or PlanTool.Array)
        {
            var op = Sel.Count > 0 ? CopiesOp(q) : Tool == PlanTool.Array ? ArrayOp(q) : Base is { } o && (Typed.Length > 0 || (q - o).Len > 0.5) ? new PlanOp { Base = o, Angle = AxisDeg(q) } : null; if (op is null) return;
            var maps = Tool == PlanTool.Mirror ? new() { p => PlanEdit.Across(p, op.Base!.Value, op.Angle) } : Maps(op); foreach (var l in LinesOf()) foreach (var m in maps) { var c = l.Copy(); c.Map(m, Tool == PlanTool.Mirror); GhostLines.Add(c); }
            if (Sel.Count == 0) return; var (mp, mr) = S.Try(new[] { op }); Preview = mr; foreach (var e in PlanLevel.Of(mp, Level).Els) if (mr.Changed.Contains(e.Id)) Ghost.Add(e);
            return;
        }
        if (Base is not { } b) return;
        if (LineGrip) { if (Gripped(q) is { } l) GhostLines.Add(l); return; }
        Func<P2, P2>? f = null; double a = 0;
        if (Tool == PlanTool.Rotate) { a = Typed.Length > 0 && double.TryParse(Typed.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t) ? t : AngleTo(q); if (Math.Abs(a) > 0.01) f = p => b + (p - b).Rot(a * Math.PI / 180); }
        else if ((q - b).Len > 0.5) f = p => p + (q - b);
        if (f is null) return;
        foreach (var l in LinesOf()) { var c = l.Copy(); c.Map(f); GhostLines.Add(c); }
        if (Sel.Count == 0) return;
        var (pr, res) = S.Try(new[] { Tool == PlanTool.Rotate ? RotateOp(a) : MoveOp(q - b, Tool) }); Preview = res;
        foreach (var e in PlanLevel.Of(pr, Level).Els) if (res.Changed.Contains(e.Id)) Ghost.Add(e);
    }

    /// <summary>Lëviz ose kopjon vijat e zgjedhura, bashkë me elementet e zgjedhura (një Ctrl+Z).</summary>
    bool Shift(P2 v, PlanTool t, string? merge = null)
    {
        v = R(v); string text = $"{(Sel.Count > 0 ? $"{Sel.Count} elemente dhe " : "")}{(OneLine is { } o ? o.Name : LineCount(SelLines.Count))} {(t == PlanTool.Copy ? "kopje " : "→ ")}{VText(v)}";
        return MapLines(p => p + v, t == PlanTool.Copy, Sel.Count > 0 ? MoveOp(v, t) : null, text, merge);
    }

    bool TurnLines(double a)
    {
        if (Base is not { } b) return false;
        return MapLines(p => b + (p - b).Rot(a * Math.PI / 180), false, Sel.Count > 0 ? RotateOp(a) : null, $"{(OneLine is { } o ? o.Name : LineCount(SelLines.Count))} ↻ {Num.F(a, "0.#")}°");
    }

    bool MapLines(Func<P2, P2> f, bool copy, PlanOp? op, string text, string? merge = null) => MapLines(new[] { f }, copy, op, text, merge);

    /// <summary>Çdo vijë e zgjedhur sipas <paramref name="maps"/>: një vend i ri, ose një kopje për çdonjërin.</summary>
    bool MapLines(IReadOnlyList<Func<P2, P2>> maps, bool copy, PlanOp? op, string text, string? merge = null, bool mirror = false)
    {
        var ids = SelLines.ToList(); var made = new List<string>();
        void Edit(List<PlanLine> all)
        {
            foreach (var id in ids)
            {
                if (all.FirstOrDefault(l => l.Id == id) is not { } l) continue;
                if (!copy) { l.Map(maps[0], mirror); continue; }
                foreach (var f in maps) { var c = l.Copy(); c.Id = S.Notes.NextLine(); c.Level = Level.Id; c.Map(f, mirror); all.Add(c); made.Add(c.Id); }
            }
        }
        if (op is null) { EditLines(Edit, text, merge); if (copy) { SelLines.Clear(); SelLines.AddRange(made); } return true; }
        bool ok = Together(() => { if (!Do(new[] { op })) return false; EditLines(Edit); return true; }); if (!ok) return false;
        if (copy) { SelLines.Clear(); SelLines.AddRange(made); Sel.Clear(); Sel.AddRange(Lv.Els.Where(e => _added.Contains(e.Id)).Select(e => e.Id)); }
        Message = text; Applied?.Invoke(); return true;
    }

    void DeleteLines()
    {
        Cancel(); Tool = PlanTool.Select; var ids = SelLines.ToHashSet(); string text = "− " + (OneLine is { } o ? o.Text() : LineCount(ids.Count));
        if (Sel.Count == 0) { EditLines(l => l.RemoveAll(x => ids.Contains(x.Id)), text); return; }
        var op = new PlanOp { Kind = PlanKinds.Delete, Ids = WithPits(Ids(Selected)), Level = Level.Name, Text = $"− {NameOf(Selected)}" };
        if (Together(() => { if (!Do(new[] { op })) return false; EditLines(l => l.RemoveAll(x => ids.Contains(x.Id))); return true; })) { Message = $"{op.Text}, {LineCount(ids.Count)}"; Applied?.Invoke(); }
    }

    // ---------------- disa ndryshime si një

    /// <summary>Mbledh pasojat gjatë një grupi ndryshimesh; null = çdo ndryshim njofton vetë dritaren.</summary>
    PlanResult? _all;
    readonly HashSet<string> _added = new();

    bool Together(Func<bool> f)
    {
        _all = new PlanResult(); _added.Clear(); bool ok; string why = "";
        try { ok = S.Group(() => { bool r = f(); if (!r) why = Message; return r; }); } finally { if (_all is { } a) Last = a; _all = null; }
        Refresh(); LinesRead();
        if (!ok) { Last = null; Message = why; Changed?.Invoke(); }
        return ok;
    }

    // ================================================================= vija bëhet element

    /// <summary>Ana e brendshme e vijës së mbyllur për brinjën a–b; null = sipas mesit të objektit.</summary>
    Func<P2, P2, P2>? _inside;

    public static string NameOf(LineTo t) => t switch { LineTo.Column => "kolonë", LineTo.Beam => "tra", LineTo.Wall => "mur", LineTo.Basement => "mur bazamenti", LineTo.Slab => "soletë", LineTo.Hole => "çarje", _ => "vijë" };

    /// <summary>Kthen vijat e zgjedhura në element, me përmasat e panelit të atij mjeti. <paramref name="keep"/>: vija mbetet nën element.</summary>
    public bool ConvertSelected(LineTo to, bool keep)
    {
        var l = LinesOf().Select(x => x.Copy()).ToList(); if (l.Count == 0) { Message = "Zgjidh vijën"; return false; }
        return ConvertLines(l, to, true, keep);
    }

    /// <summary>Kthen vijat në element si një veprim i vetëm; <paramref name="stored"/> = vijat janë te plani dhe hiqen (kur nuk mbahen).</summary>
    public bool ConvertLines(IReadOnlyList<PlanLine> lines, LineTo to, bool stored, bool keep)
    {
        if (stored) { Cancel(); Tool = PlanTool.Select; } var chosen = lines.Select(l => l.Id).ToHashSet();
        bool ok = Together(() =>
        {
            foreach (var l in lines) { string why = As(to, () => ConvertOne(l, to)); if (why.Length > 0) { Message = why; return false; } }
            if (stored && !keep) EditLines(x => x.RemoveAll(l => chosen.Contains(l.Id)));
            return true;
        });
        if (!ok) return false;
        var els = Lv.Els.Where(e => _added.Contains(e.Id)).ToList();
        string text = (lines.Count == 1 ? lines[0].Name : LineCount(lines.Count)) + " → " + (to == LineTo.Hole ? "çarje në soletë" : els.Count == 1 ? $"{S.Name(els[0].E)} {els[0].E.Type}" : $"{els.Count} {(to == LineTo.Beam ? "trarë" : to == LineTo.Slab ? "soleta" : to == LineTo.Column ? "kolona" : "mure")}");
        if (stored) { Sel.Clear(); SelLines.Clear(); Sel.AddRange(els.Select(e => e.Id)); }
        Message = text; Applied?.Invoke(); return true;
    }

    /// <summary>Kryen <paramref name="f"/> si mjeti i elementit <paramref name="to"/>; mjeti i tanishëm kthehet pastaj.</summary>
    T As<T>(LineTo to, Func<T> f)
    {
        var (tool, bas, form, round, pts, bul, arc, ls) = (Tool, Basement, _form, SlabRound, Points.ToList(), _bulge.ToList(), _arcOpen, Base);
        Tool = to switch { LineTo.Column => PlanTool.Column, LineTo.Beam => PlanTool.Beam, LineTo.Slab => PlanTool.Slab, LineTo.Hole => PlanTool.Hole, _ => PlanTool.Wall };
        Basement = to == LineTo.Basement; _form = SlabForm.Poly; SlabRound = 0; Points.Clear(); _bulge.Clear(); _arcOpen = false; Base = null;
        try { return f(); }
        finally { (Tool, Basement, _form, SlabRound, _arcOpen, Base) = (tool, bas, form, round, arc, ls); Points.Clear(); Points.AddRange(pts); _bulge.Clear(); _bulge.AddRange(bul); }
    }

    /// <summary>"" kur u bë; përndryshe arsyeja.</summary>
    string ConvertOne(PlanLine l, LineTo to)
    {
        if (to is LineTo.Column or LineTo.Slab or LineTo.Hole)
        {
            if (!l.Ring) return $"{l.Name} është e hapur: për {NameOf(to)} duhet konturë e mbyllur";
            var poly = l.Pts(); if (PlanEdit.SelfCuts(Geo.Clean(poly))) return "Kontura pret vetveten";
            string why = ""; var op = to == LineTo.Column ? ColumnOp(poly, out why) : to == LineTo.Slab ? SlabOp(poly) : HoleOp(poly);
            if (op is null) return why.Length > 0 ? char.ToUpper(why[0]) + why[1..] : "Çarja bie jashtë soletave";
            return Do(new[] { op }) ? "" : Message;
        }
        // tra ose mur përgjatë çdo brinje, njëra pas tjetrës që qoshet të lidhen
        var ring = l.Ring ? l.Pts() : null; int made = 0; string note = "";
        _inside = ring is null ? null : (a, b) => { var m = (a + b) / 2; var n = (b - a).Unit.Perp * 200; return Geo.Inside(ring, m + n) ? m + n : m - n; };
        try
        {
            foreach (var (a, b, path) in l.Edges())
            {
                var pieces = path is null || to == LineTo.Beam ? Chords(path ?? new() { a, b }).Select(c => (Func<List<PlanOp>>)(() => LineOps(c.A, c.B))) : new Func<List<PlanOp>>[] { () => ArcWall(path) };
                foreach (var f in pieces)
                {
                    var ops = f(); if (ops.Count == 0) { note = LineNote; continue; }
                    if (!Do(ops)) return Message; made++;
                }
            }
        }
        finally { _inside = null; }
        return made > 0 ? "" : note.Length > 0 ? char.ToUpper(note[0]) + note[1..] : "Vija është shumë e shkurtër";
    }

    PlanOp? ColumnOp(IReadOnlyList<P2> poly, out string why)
    {
        var c = ColShapes.FromPlan(poly); why = c.Error; if (why.Length > 0) return null;
        var zs = Storeys(c.C).Select(z => new[] { z.Z0, z.Z1 }).ToList(); if (zs.Count == 0) { why = "nuk ka kat sipër: shtoje te \"Katet…\""; return null; }
        if ((zs = NoColumn(zs, c.C, c.B, c.H)).Count == 0) { why = HasColumn; return null; }
        return new PlanOp { Kind = PlanKinds.AddColumn, New = S.NewIds(zs.Count), Z = zs, Poly = new() { R(c.C) }, B = c.B, H = c.H, Angle = Math.Round(c.Angle, 4), Shape = c.Shape, Level = Level.Name,
                            Text = $"+ kolonë {ColShapes.TypeOf(c.B, c.H, c.Shape)[2..].Replace('x', '×')} {GridRef.Label(S.Live, c.C)}".TrimEnd() + SpanText(zs) };
    }

    PlanOp SlabOp(List<P2> poly)
    {
        var zs = SlabZ(poly);
        return new PlanOp { Kind = PlanKinds.AddSlab, New = S.NewIds(zs.Count), Z = zs, Poly = poly.Select(R).ToList(), B = SlabH, Type = SlabTypes.TypeOf(NewSlab, SlabH), Joist = NewJoist?.Copy(), Level = Level.Name, Text = NewSlabText(poly) + InFloors(zs.Count) };
    }

    PlanOp? HoleOp(List<P2> poly)
    {
        var b = Geo.BoundsOf(poly); var c = Geo.Centroid(poly);
        var on = Lv.Els.Where(e => e.Cat == Cat.Slab && e.Poly.Count >= 3 && poly.Append(c).Any(v => Geo.Inside(e.Poly, v))).ToList(); if (on.Count == 0) return null;
        return new PlanOp { Kind = PlanKinds.Hole, Ids = Ids(on), Poly = poly.Select(R).ToList(), Level = Level.Name, Text = $"+ çarje {Cm(b.W)}×{Cm(b.H)} në {NameOf(on)}" };
    }

    /// <summary>Lakorja si pjesë të drejta për trarët: shigjeta deri 5 cm, pjesët të paktën 1 m.</summary>
    static List<(P2 A, P2 B)> Chords(List<P2> path)
    {
        var res = new List<(P2, P2)>(); int i = 0;
        while (i < path.Count - 1)
        {
            int j = i + 1;
            while (j + 1 < path.Count && ((path[j] - path[i]).Len < 1000 || Enumerable.Range(i + 1, j - i).All(k => Geo.DistToSeg(path[k], path[i], path[j + 1]) <= 50))) j++;
            if (j < path.Count - 1 && (path[^1] - path[j]).Len < 700) j = path.Count - 1;      // pa bisht të shkurtër
            res.Add((path[i], path[j])); i = j;
        }
        return res;
    }

    /// <summary>Muri me hark mbi një lakore: boshti sipas vijës së zgjedhur (mesi ose një faqe), në katet e tij.</summary>
    List<PlanOp> ArcWall(List<P2> path)
    {
        LineNote = ""; if (CurveAxis.Through(path) is not { } ax) return LineOps(path[0], path[^1]);
        P2 a = ax.At(ax.Len / 2 - 50), b = ax.At(ax.Len / 2 + 50), n = (b - a).Unit.Perp;
        double v = LineDraw.Shift(a, b, WallT, Loc, LocOff, _inside is { } side ? side(a, b) : Mid()).Dot(n);
        if (ax.R is { } r && r - Math.Abs(v) < WallT / 2 + 100) { LineNote = "harku është shumë i ngushtë për këtë mur"; return new(); }
        var us = new List<double> { 0 }; us.AddRange(ax.Between(0, ax.Len)); us.Add(ax.Len); var p = us.Select(u => R(ax.At(u, v))).ToList();
        var zs = WallZ(p[0], p[^1]); if (zs.Count == 0) return new();
        // i njëjti mur me hark është tashmë aty
        zs.RemoveAll(z => S.Live.Of(Cat.Wall).Any(e => CurveAxis.Of(e) is { } o && Math.Abs(e.P1.Z - z[0]) < 300 && (o.At(o.Len / 2) - p[p.Count / 2]).Len < 100 && Math.Min((o.At(0) - p[0]).Len, (o.At(0) - p[^1]).Len) < 100));
        if (zs.Count == 0) { LineNote = "këtu ka tashmë mur"; return new(); }
        return new() { new PlanOp { Kind = PlanKinds.AddWall, New = S.NewIds(zs.Count), Z = zs, Poly = new() { p[0], p[^1] }, Shape = p, B = WallT, Type = Basement ? $"MUR BAZAMENTI {Cm(WallT)}" : null, Level = Level.Name,
                                    Text = $"+ mur{(Basement ? " bazamenti" : "")} me hark t={Cm(WallT)}, {Num.F(ax.Len / 1000, "0.00")} m{(ax.R is { } rr ? $", R {Cm(rr)} cm" : "")}" + SpanText(zs) } };
    }

    // ================================================================= teksti

    /// <summary>"kolonë L 60x60x30, sipërfaqja 0.27 m²" për panelin; Error = pse vija e zgjedhur nuk kthehet.</summary>
    public (string Text, string Error) AsColumn(PlanLine l)
    {
        if (!l.Ring) return ("", "duhet konturë e mbyllur"); var c = ColShapes.FromPlan(l.Pts()); if (c.Error.Length > 0) return ("", c.Error);
        return ($"{ColShapes.TypeOf(c.B, c.H, c.Shape)[2..].Replace('x', '×')}{(c.H > 0 && Math.Abs(c.Angle) > 0.05 ? $", {Num.F(c.Angle, "0.#")}°" : "")} · {Num.F(l.Area / 1e6, "0.000")} m²", "");
    }

    string LinePrompt()
    {
        string what = Into == LineTo.None ? LineForm switch { LineForm.Line => "Vija", LineForm.Spline => "Spline", LineForm.Rect => "Drejtkëndëshi", LineForm.Circle => "Rrethi", _ => "Polilinja" } : $"{char.ToUpper(NameOf(Into)[0])}{NameOf(Into)[1..]} me {LineForm switch { LineForm.Line => "vijë", LineForm.Spline => "spline", LineForm.Rect => "drejtkëndësh", LineForm.Circle => "rreth", _ => "polilinjë" }}";
        if (_arcOpen) return "Harku: kliko një pikë të tij, ose shkruaj rrezen në cm → Enter";
        return what + LineForm switch
        {
            LineForm.Line => Points.Count == 0 ? ": pika e parë" : ": pika tjetër, ose distanca në cm → Enter · Esc e mbaron",
            LineForm.Rect => Points.Count == 0 ? ": cepi i parë" : ": cepi i dytë, ose shkruaj 60 Tab 40 → Enter",
            LineForm.Circle => Points.Count == 0 ? ": qendra" : ": rrezja me maus, ose në cm → Enter",
            _ => (Points.Count == 0 ? ": pika e parë" : Points.Count < 3 ? ": pika tjetër" : ": pika tjetër · kliko të parën për ta mbyllur") + (Points.Count > 1 ? Into is LineTo.Column or LineTo.Slab or LineTo.Hole ? " · Enter e mbyll" : " · Enter e mbaron" : "") + (Points.Count > 0 ? (LineForm == LineForm.Poly ? $" · Tab: {(ArcNext ? "hark" : "vijë")}" : "") + " · Backspace heq pikën" : ""),
        };
    }
}
