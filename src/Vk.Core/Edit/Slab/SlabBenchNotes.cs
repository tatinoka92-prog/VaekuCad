using Vk.Core.Drawing;
using Vk.Core.Rules;
using static Vk.Core.Edit.ColumnBench;
using Sheet = Vk.Core.Drawing.Drawing;

namespace Vk.Core.Edit;

/// <summary>
/// Shënimet e inxhinierit te plani i armimit: etiketa e një grupi në vendin që zgjedh ai dhe kuotat. Ruhen me soletën, ndjekin elementet me
/// të cilat lidhen dhe dalin njësoj te fleta K-S.
/// </summary>
public sealed partial class SlabBench
{
    string _note = "", _of = ""; SlabNote? _new; SlabPin? _pa, _pb; readonly List<(string Id, P2 C, P2 U, double W, double H)> _tags = new();
    SlabNotes.On On => new(P, Fl, Fd.Sets);
    public IEnumerable<SlabNote> Notes => _hands.SelectMany(h => h.Notes);
    /// <summary>Shënimi i zgjedhur: etiketë ose kuotë.</summary>
    public SlabNote? Note => _note.Length == 0 ? null : Notes.FirstOrDefault(n => n.Id == _note);
    /// <summary>Grupi i etiketës së zgjedhur.</summary>
    public SlabSet? NoteSet => Note is { Label: true } n ? SlabNotes.LabelOf(On, n)?.Set : null;
    /// <summary>Kuota e zgjedhur, e matur tani (mm).</summary>
    public double NoteLength => Note is { Label: false } n ? SlabNotes.Measure(On, n)?.Len ?? 0 : 0;
    public void PickNote(string id) { _sel.Clear(); Panel = _cut = -1; _note = id; Message = ""; Version++; Changed?.Invoke(); }
    /// <summary>Etiketa që ka vendosur inxhinieri për grupin <paramref name="s"/>; null = vendin e zgjedh programi.</summary>
    (SlabNote N, P2 At)? LabelFor(SlabSet s) { foreach (var n in Notes) if (n.Label && SlabNotes.LabelOf(On, n) is { } l && ReferenceEquals(l.Set, s)) return (n, l.At); return null; }

    static string NewNote(List<HandSlab> all) => $"s{all.SelectMany(h => h.Notes).Select(q => q.Id.Length > 1 && int.TryParse(q.Id.AsSpan(1), out int k) ? k : 0).DefaultIfEmpty(0).Max() + 1}";
    bool Put(string what, SlabNote n, P2 at, Func<SlabNote, bool>? instead = null) => Do(what, next =>
    {
        if (OwnerOf(at) is not { } e) return "Kliko brenda soletës."; if (instead is not null) foreach (var h in next) h.Notes.RemoveAll(q => instead(q)); n.Id = NewNote(next); For(next, e).Notes.Add(n); return null;
    });
    bool ChangeNote(string what, Action<SlabNote> f) => Note is null ? Say("Zgjidh një etiketë ose një kuotë.") : Do(what, next => { f(next.SelectMany(h => h.Notes).First(n => n.Id == _note)); return null; });
    public bool DeleteNote()
    {
        if (Note is not { } n) return Say("Zgjidh një etiketë ose një kuotë."); string id = _note; _note = ""; return Do(n.Label ? "Etiketa u kthye te vendi i programit" : "Kuota u fshi", next => { foreach (var h in next) h.Notes.RemoveAll(q => q.Id == id); return null; });
    }

    /// <summary>Etiketa ose kuota nën miun.</summary>
    public string NoteAt(P2 q, double tol)
    {
        foreach (var l in _tags) { var v = q - l.C; if (Math.Abs(v.Dot(l.U)) <= l.W / 2 && Math.Abs(v.Dot(l.U.Perp)) <= l.H / 2) return l.Id; }
        var on = On; return Notes.Where(n => !n.Label && _shown.Contains(n.Row)).Select(n => (n.Id, L: SlabNotes.Measure(on, n))).Where(x => x.L is not null).Select(x => (x.Id, D: Geo.DistToSeg(q, x.L!.Da, x.L.Db))).Where(x => x.D <= tol * 0.8).OrderBy(x => x.D).Select(x => x.Id).FirstOrDefault() ?? "";
    }

    // ------------------------------------------------------------------ etiketa

    SlabNote LabelNote(SlabSet s, P2 at) { string id = IdOf(s); return new SlabNote { Row = RowOf(s), Set = s.Hand.Length > 0 ? s.Hand : null, Of = s.Hand.Length > 0 ? Form(id)?.From?.Copy() : SlabHand.Mark(s), Away = at - SlabHand.Mid(s) }; }
    static P2 Whole10(P2 q, bool free) { double r = free ? 1 : 50; return new P2(Num.Round(q.X, r), Num.Round(q.Y, r)); }
    bool ClickLabel(P2 q, double tol, bool free)
    {
        if (_of.Length == 0) { var (id, _) = HitAt(q, tol); if (id.Length == 0) return Say("Kliko shufrat që do etiketosh."); _of = id; _new = LabelNote(Get(id)!, q); Changed?.Invoke(); return true; }
        if (Get(_of) is not { } s) { Cancel(); return false; } var n = LabelNote(s, Whole10(q, free)); var have = LabelFor(s)?.N.Id; Cancel(); return Put($"Etiketa e grupit {s.Nr}", n, SlabHand.Mid(s), x => x.Id == have);
    }

    // ------------------------------------------------------------------ kuota

    /// <summary>Konturat e kolonave, mureve dhe trarëve me id-në e elementit.</summary>
    IEnumerable<(string? Id, IReadOnlyList<P2> Poly)> Shapes() => Fl.Cuts.Select(c => (c.Id.Length > 0 ? c.Id : null, (IReadOnlyList<P2>)c.Poly)).Concat(Fl.Beams.Select(b => (b.Id.Length > 0 ? b.Id : null, (IReadOnlyList<P2>)b.Poly)))!;
    SlabPin OnSet(SlabSet s, P2 p) => s.Hand.Length > 0 ? new SlabPin { At = p, Ref = SlabPin.Bars + s.Hand, Of = Form(IdOf(s))?.From?.Copy() } : new SlabPin { At = p, Of = SlabHand.Mark(s) };
    /// <summary>
    /// Skaji i kuotës: qoshet, skajet e shufrave dhe qendrat e kolonave; pastaj akset, faqet, skajet e soletës dhe vetë shufrat; përndryshe një
    /// pikë e lirë me 5 cm të plota (Shift = 1 cm).
    /// </summary>
    SlabPin Pin(P2 q, double tol, bool free)
    {
        _snap = ""; SlabPin? best = null; double at = tol; void Try(P2 p, string name, Func<SlabPin> make, double plus = 0) { double d = (p - q).Len + plus; if (d < at) { at = d; best = make(); _snap = name; } } bool Near(IReadOnlyList<P2> o) => Geo.BoundsOf(o).Inflate(tol).Contains(q);
        foreach (var (id, o) in Shapes()) if (Near(o)) foreach (var v in o) Try(v, "qoshja", () => new SlabPin { At = v, Ref = id });
        foreach (var c in Fl.Cuts.Where(c => c.Column)) Try(c.C, "qendra e kolonës", () => new SlabPin { At = c.C, Ref = c.Id.Length > 0 ? c.Id : null });
        foreach (var s in Fl.Slabs) foreach (var o in s.Holes.Prepend(s.Outer)) if (Near(o)) foreach (var v in o) Try(v, "qoshja e soletës", () => new SlabPin { At = v, Ref = s.Id.Length > 0 ? s.Id : null, V = true }, tol * 0.05);
        var seen = Fd.Sets.Where(Visible).ToList(); IEnumerable<SlabBar> Bars(SlabSet s) { yield return s.Bars[0]; if (s.Count > 1) yield return s.Bars[^1]; if (_reps.TryGetValue(IdOf(s), out int k) && k > 0 && k < s.Count - 1) yield return s.Bars[k]; }
        foreach (var s in seen) foreach (var b in Bars(s)) foreach (var v in b.Pts) Try(v, "skaji i shufrës", () => OnSet(s, v), tol * 0.05); if (best is not null) return best;
        foreach (var g in P.Grids.Where(g => g.C is null && (g.Tower.Length == 0 || Fl.Tower.Length == 0 || g.Tower == Fl.Tower))) { var d = (g.B - g.A).Unit; var p = g.A + d * (q - g.A).Dot(d); Try(p, $"aksi {g.Name}", () => new SlabPin { At = p, Ref = PlanDim.AxisPrefix + PlanNotes.AxisKey(g) }); }
        foreach (var (id, o) in Shapes()) if (Near(o)) for (int i = 0; i < o.Count; i++) { var p = Foot(q, o[i], o[(i + 1) % o.Count]); Try(p, "faqja", () => new SlabPin { At = p, Ref = id }); }
        foreach (var s in Fl.Slabs) foreach (var o in s.Holes.Prepend(s.Outer)) if (Near(o)) for (int i = 0; i < o.Count; i++) { var p = Foot(q, o[i], o[(i + 1) % o.Count]); Try(p, "skaji i soletës", () => new SlabPin { At = p, Ref = s.Id.Length > 0 ? s.Id : null }, tol * 0.05); }
        foreach (var s in seen) foreach (var b in Bars(s)) for (int i = 1; i < b.Pts.Count; i++) { var p = Foot(q, b.Pts[i - 1], b.Pts[i]); Try(p, "shufra", () => OnSet(s, p), tol * 0.1); }
        return best ?? new SlabPin { At = Whole10(q, false) is var r && !free ? r : new P2(Num.Round(q.X, 10), Num.Round(q.Y, 10)) };
    }
    /// <summary>Drejtimi natyror i dy skajeve: shufrat, akset, trau ose muri; përndryshe rrjeta e panelit.</summary>
    P2 Way(SlabPin a, SlabPin b)
    {
        foreach (var q in new[] { a, b }) if (q.OnBars && SlabNotes.SetOf(On, q.Ref?.StartsWith(SlabPin.Bars, StringComparison.Ordinal) == true ? q.Ref[SlabPin.Bars.Length..] : null, q.Of) is { } s) return s.W;
        foreach (var q in new[] { a, b }) if (q.Ref is { Length: > 0 } id && PlanSheet.AxisOf(P, id) is { } w) return w; return Dirs((a.At + b.At) / 2)[0];
    }
    /// <summary>
    /// Kuota mes dy skajeve me vijën te miu: sipër ose poshtë tyre matet përgjatë rrjetës, anash tërthor saj; Shift = drejt nga njëri te tjetri.
    /// Vija kapet te rreshti i kuotave të tjera, që të bëhen zinxhir.
    /// </summary>
    SlabNote DimNote(SlabPin a, SlabPin b, P2 q, double tol, bool free, SlabNote? of = null)
    {
        var v = b.At - a.At; P2 u; if (of is not null) u = of.U; else if (free) u = v.Unit;
        else
        {
            var w = Way(a, b); var n = w.Perp; double dw = Math.Abs(v.Dot(w)), dn = Math.Abs(v.Dot(n)); static double Out(double x, double p, double r) => Math.Max(0, Math.Max(Math.Min(p, r) - x, x - Math.Max(p, r)));
            double ow = Out(q.Dot(w), a.At.Dot(w), b.At.Dot(w)), on = Out(q.Dot(n), a.At.Dot(n), b.At.Dot(n)); u = dn < 10 ? w : dw < 10 ? n : on > ow ? w : ow > on ? n : dw >= dn ? w : n;
        }
        u = u.Canon; var m = u.Perp; var res = of?.Copy() ?? new SlabNote { A = a.Copy(), B = b.Copy(), Ang = Math.Round(Math.Atan2(u.Y, u.X) * 180 / Math.PI, 4), Row = RowNow(a, b) }; if (of is null) { SlabNotes.Fix(On, res.A!, res.U); SlabNotes.Fix(On, res.B!, res.U); }
        var o = On; double from = (SlabNotes.Point(o, res.A!, res.U) ?? a.At).Dot(m), at = q.Dot(m), near = tol; double? row = null; _snap = ""; foreach (var x in Notes.Where(x => !x.Label && x.Id != res.Id && _shown.Contains(x.Row))) if (SlabNotes.Measure(o, x) is { } l && Math.Abs(l.U.Dot(u)) > 0.9999) { double r = l.Da.Dot(m), d = Math.Abs(r - at); if (d < near) { near = d; row = r; } }
        if (row is { } r0) { _snap = "në rresht me kuotën tjetër"; res.Off = Math.Round(r0 - from, 1); } else res.Off = Num.Round(at - from, free ? 10 : 50); return res;
    }
    /// <summary>Shtresa e kuotës: ajo e shufrave me të cilat lidhet, përndryshe e para e ndezur.</summary>
    SlabRow RowNow(SlabPin a, SlabPin b)
    {
        foreach (var q in new[] { a, b }) if (q.OnBars && SlabNotes.SetOf(On, q.Ref?.StartsWith(SlabPin.Bars, StringComparison.Ordinal) == true ? q.Ref[SlabPin.Bars.Length..] : null, q.Of) is { } s) return RowOf(s); return _shown.OrderBy(x => x).FirstOrDefault();
    }
    bool ClickDim(P2 q, double tol, bool free)
    {
        if (_pa is null) { _pa = Pin(q, tol, free); _pts.Add(_pa.At); Changed?.Invoke(); return true; }
        if (_pb is null) { var p = Pin(q, tol, free); if ((p.At - _pa.At).Len < 10) return Say("Kliko një pikë tjetër."); _pb = p; _pts.Add(p.At); Changed?.Invoke(); return true; }
        var n = DimNote(_pa, _pb, q, tol, free); if (SlabNotes.Measure(On, n) is not { } l) return Say("Në këtë drejtim dy pikat bien në një vijë: zhvendose miun nga ana tjetër."); var at = (_pa.At + _pb.At) / 2; Cancel(); return Put($"Kuota {Num.Cm5(l.Len)} cm", n, at);
    }

    /// <summary>Lëvizja e miut me mjetet e shënimeve.</summary>
    void MoveNote(P2 q, double tol, bool free)
    {
        if (_tool == SlabTool.Label) { if (_of.Length == 0) { var (id, _) = HitAt(q, tol); _over = id.Length > 0 ? id : null; } else if (Get(_of) is { } s) _new = LabelNote(s, Whole10(q, free)); return; }
        if (_pa is null || _pb is null) { var p = Pin(q, tol, free); _at = p.At; return; } _new = DimNote(_pa, _pb, q, tol, free); if (SlabNotes.Measure(On, _new) is { } l) _snap = $"{Num.Cm5(l.Len)} cm{(_snap.Length > 0 ? ", " + _snap : "")}";
    }

    void StartNote(P2 q) { _drag = "shenim"; _from = q; _moved = false; _new = Note?.Copy(); }
    void DragNote(P2 q, double tol, bool free)
    {
        if (Note is not { } n) return; if (n.Label) { if (SlabNotes.LabelOf(On, n) is { } l) { _new = n.Copy(); _new.Away = Whole10(l.At + (q - _from), free) - SlabHand.Mid(l.Set); } return; }
        if (SlabNotes.Measure(On, n) is { } m) { _new = DimNote(n.A!, n.B!, m.Da + (q - _from), tol, free, n); if (_snap.Length == 0) _snap = $"{Num.Cm5(m.Len)} cm"; }
    }
    bool EndNote(SlabNote to) => ChangeNote(to.Label ? "Etiketa u zhvendos" : "Kuota u zhvendos", n => { n.X = to.X; n.Y = to.Y; n.Off = to.Off; });

    string NotePrompt => _tool == SlabTool.Label ? _of.Length == 0 ? "Etiketë: kliko shufrat që do etiketosh" : $"Kliko ku del etiketa e grupit {Get(_of)?.Nr}"
        : _pa is null ? $"Kuotë: kliko pikën e parë{Snapped}" : _pb is null ? $"Kliko pikën e dytë{Snapped}" : $"Kliko ku del vija e kuotës · Shift = drejt nga pika te pika{Snapped}";

    // ------------------------------------------------------------------ vizatimi

    /// <summary>Kuotat e shtresave të ndezura; kutitë e shifrave zënë vend përpara etiketave.</summary>
    void DrawDims(Sheet d, SlabMap m, List<Box> busy)
    {
        var on = On; var all = Notes.Where(n => !n.Label && _shown.Contains(n.Row) && !(n.Id == _note && _drag == "shenim" && _moved)).Select(n => (n, L: SlabNotes.Measure(on, n)!)).Where(x => x.L is not null).ToList(); if (all.Count == 0) return; int from = d.Items.Count;
        SlabNotes.Draw(d, all, m.At, m.K, Ts, n => n.Id == _note ? Layers.Live : Layers.Dim); Clear(d, from); foreach (var q in d.Items.Skip(from).OfType<Dim>()) { var b = q.TextBox; busy.Add(b); if (q.Note is { } key) _tags.Add((key[SlabNotes.Tag.Length..], m.From(b.Center), new P2(1, 0), b.W / m.K, b.H / m.K)); }
    }

    /// <summary>Etiketa në vendin e zgjedhur nga inxhinieri: rrethi te <paramref name="c"/> (njësi të pamjes), shkrimi larg shufrës dhe vija treguese.</summary>
    static (P2 C, P2 U, double W) DrawLabel(Sheet d, SlabSet s, SlabBar bar, P2 c, SlabMap m, string ink, bool mask)
    {
        var g = SlabNotes.LabelShape(s, bar.Pts.Select(m.At).ToList(), c, Br); string txt = s.Label(); double tw = TextMetrics.Width(txt, Ts, ink == Layers.Live), rot = Math.Atan2(g.U.Y, g.U.X), w = 2 * Br + 0.8 + tw; var n = g.U.Perp; P2 L(double x) => c + g.U * (g.Flip ? Br - w + x : x - Br);
        if (g.From is { } f) d.Add(new Line(f, c + (f - c).Unit * Br, ink == Layers.Live ? ink : Layers.BarThin)); if (mask) d.Add(new Hatch(new[] { L(-0.3) + n * Br * 0.95, L(w + 0.3) + n * Br * 0.95, L(w + 0.3) - n * Br * 0.95, L(-0.3) - n * Br * 0.95 }, Layers.PlanMask));
        d.Add(new Circle(c, Br, Layers.White, true)); d.Add(new Circle(c, Br, ink)); d.Add(Txt(c, s.Nr.ToString(), ink, HA.Center, true, rot, h: 2.1)); d.Add(Txt(c + g.U * ((g.Flip ? -1 : 1) * (Br + 0.8)), txt, ink == Layers.Live ? ink : Layers.Text, g.Flip ? HA.Right : HA.Left, ink == Layers.Live, rot)); return (L(w / 2), g.U, w);
    }

    /// <summary>Shënimi që po vendoset ose po zhvendoset.</summary>
    void DrawNew(Sheet d, SlabMap m)
    {
        if (_new is not { } n) return; if (n.Label) { if (SlabNotes.LabelOf(On, n) is { } l) DrawLabel(d, l.Set, l.Set.Bars[Math.Min(_reps.GetValueOrDefault(IdOf(l.Set), l.Set.Count / 2), l.Set.Count - 1)], m.At(l.At), m, Layers.Live, true); return; }
        if (SlabNotes.Measure(On, n) is { } q) { int from = d.Items.Count; SlabNotes.Draw(d, new[] { (n, q) }, m.At, m.K, Ts, _ => Layers.Live); Clear(d, from); }
    }

    /// <summary>Sfond i bardhë nën shifrat e kuotave (nga <paramref name="from"/> e tutje), si te etiketat: mbi rrjetë shifra duhet të lexohet.</summary>
    static void Clear(Sheet d, int from)
    {
        var masks = d.Items.Skip(from).OfType<Dim>().Select(q => { var u = (q.B - q.A).Unit * (TextMetrics.Width(q.Value, q.TextH) / 2 + 0.5); var t = q.TextBase - q.Up * 0.3; var h = q.Up * (q.TextH + 0.7); return (Prim)new Hatch(new[] { t - u, t + u, t + u + h, t - u + h }, Layers.PlanMask); }).ToList();
        d.Items.InsertRange(from, masks);
    }
}
