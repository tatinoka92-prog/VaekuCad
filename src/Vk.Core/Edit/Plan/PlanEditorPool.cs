using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Pishina që po vizatohet: elementet, dhe ajo që do të nxirrte fleta K-PI po të vendosej tani.</summary>
public sealed class PoolDraft
{
    public PoolPlan Plan { get; init; } = null!;
    public List<Element> Els { get; init; } = new();
    /// <summary>Vaska e projektuar; null kur forma nuk është drejtkëndëshe (<see cref="Why"/>).</summary>
    public PoolCase? Case { get; init; }
    public string Why { get; init; } = "";
    /// <summary>Hapja në soletën e katit; bosh kur aty nuk ka soletë.</summary>
    public List<List<P2>> Holes { get; init; } = new();
    /// <summary>Kolonat dhe muret që bien brenda vaskës.</summary>
    public List<Element> Clash { get; init; } = new();
    /// <summary>Nën fundin ka kat (jo tokë), dhe a e mban diçka fundin.</summary>
    public bool Over { get; init; }
    public bool Hung { get; init; }
    public PlanResult Result { get; init; } = new();
}

/// <summary>
/// Pishina te redaktori: dy cepa, qendra dhe rrezja, ose polilinjë me harqe. Fundi, muret dhe hapja në soletën e katit vihen me një veprim;
/// kontrollet janë po ato të fletës K-PI. Klikimi mbi fundin e zgjedh të gjithë pishinën dhe përmasat ndryshohen me numra.
/// </summary>
public sealed partial class PlanEditor
{
    public PoolForm PoolForm { get => _poolForm; set { if (_poolForm == value) return; _poolForm = value; Cancel(); Track(); Update(); } }
    PoolForm _poolForm;
    public PoolSpec PoolNew { get; set; } = new();
    public PoolFace PoolFace { get; set; }
    /// <summary>Pishina nën maus; null kur ende s'del.</summary>
    public PoolDraft? PoolDraft { get; private set; }
    /// <summary>Pse nuk del pishinë me këto pika.</summary>
    public string PoolNote { get; private set; } = "";
    (string Key, PoolDraft D) _poolSeen = ("", null!);

    // ================================================================= nga pikat te pishina

    /// <summary>Kontura e klikuar me kursorin te <paramref name="q"/>; null kur ende s'mbyllet.</summary>
    PlanLine? PoolLine(P2? q)
    {
        if (Points.Count == 0) return null; static P2 Rn(P2 v) => new(Math.Round(v.X, 1), Math.Round(v.Y, 1)); var l = new PlanLine { Level = Level.Id, Form = LineForm.Poly, Closed = true };
        switch (PoolForm)
        {
            case PoolForm.Rect: if (q is not { } c || Math.Min(Math.Abs((c - Points[0]).Rot(-RectRot).X), Math.Abs((c - Points[0]).Rot(-RectRot).Y)) < 10) return null; l.P = RectPts(Points[0], c); return l;
            case PoolForm.Circle: double r = TypedR() is { } t ? Math.Abs(t) : q is { } e ? Math.Round((e - Points[0]).Len / 10) * 10 : 0; if (r < 100) return null; l.Form = LineForm.Circle; l.P = new() { Rn(Points[0]) }; l.R = r; return l;
        }
        l.P = Points.Select(Rn).ToList(); var b = Enumerable.Range(0, l.P.Count).Select(i => i < _bulge.Count ? _bulge[i] : 0).ToList();
        if (_arcOpen && q is { } m) b[^2] = ArcBulge(m); else if (!_arcOpen && q is { } p && l.P.All(x => (x - p).Len > 50)) { l.P.Add(Rn(p)); b.Add(0); }
        if (b.Any(x => x != 0)) l.Bulge = b.Select(x => Math.Round(x, 6)).ToList(); return l.P.Count > 2 ? l : null;
    }

    PoolDraft? PoolOf(PlanLine? line, out string why)
    {
        why = ""; if (line is null) return null; var (plan, no) = PoolPlan.Of(line, PoolNew, PoolFace, Level.Elev); if (plan is null) { why = no; return null; }
        string key = $"{S.Version}|{Level.Id}|{PoolNew}|{string.Join(";", plan.Water.Select(q => $"{q.X:0},{q.Y:0}"))}"; if (_poolSeen.Key == key) return _poolSeen.D;
        var d = PoolTry(plan, PoolNew.Cut); _poolSeen = (key, d); return d;
    }

    /// <summary>Vendos pishinën mbi një kopje të vogël të modelit (ç'është rreth saj) dhe e projekton si te fleta K-PI.</summary>
    /// <param name="own">Elementet e pishinës që po zëvendësohet.</param>
    PoolDraft PoolTry(PoolPlan plan, bool cut, ISet<string>? own = null)
    {
        var p = S.Live; double lo = plan.Bottom - plan.Spec.T, hi = plan.Top; var els = plan.Elements(p); for (int i = 0; i < els.Count; i++) els[i].Id = $"~pool{i}"; var box = Geo.BoundsOf(plan.Slab).Inflate(1500);
        (double Lo, double Hi) Span(Element e) { var z = e.Outline.Count > 0 ? e.Outline.Select(q => q.Z).ToList() : new List<double> { e.P1.Z, e.P2.Z }; return (z.Min() - (e.Cat is Cat.Slab or Cat.Foundation ? e.B : e.Cat == Cat.Beam ? e.H : 0), z.Max() + (e.Cat == Cat.Wall ? e.H : 0)); }
        List<P2> Body(Element e) => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count > 2 ? e.Outline.Select(q => q.XY).ToList() : PlanEl.Outline(e);
        var near = p.Elements.Where(e => e.Cat is Cat.Column or Cat.Wall or Cat.Beam or Cat.Slab or Cat.Foundation && own?.Contains(e.Id) != true && !PoolDesign.IsPoolSlab(e) && Body(e) is { Count: > 0 } o && Geo.BoundsOf(o).Overlaps(box)).ToList();
        var small = PlanEdit.GeoClone(new VkProject { Source = p.Source, Info = p.Info, Levels = p.Levels, Grids = p.Grids, Towers = p.Towers, Manual = new(), Elements = near.Where(e => Span(e) is var (a, b) && b > lo - 1500 && a < hi + 600).ToList() });
        var res = PlanEdit.Apply(small, new PlanOp { Kind = PlanKinds.AddEls, Els = els, New = els.Select(e => e.Id).ToList(), Cut = cut }, S.Name); var slab = small.Elements.First(e => e.Id == "~pool0"); var walls = PoolDesign.WallsOf(small, slab);
        PoolCase? pc = null; string why = PoolDesign.Why(small, slab); if (why.Length == 0) try { pc = PoolDesign.Run(small, S.Rules).FirstOrDefault(c => c.Id == slab.Id); } catch (Exception e) when (e is InvalidOperationException or ArgumentException or NullReferenceException) { why = e.Message; }
        // ç'bie brenda vaskës; ajo që mbaron te fundi e mban atë
        var clash = near.Where(e => e.Cat is Cat.Column or Cat.Wall && Span(e) is var (a, b) && a < hi - 100 && b > plan.Bottom + 300 && In(e)).ToList();
        bool In(Element e)
        {
            bool Deep(P2 x, double by) => Geo.Inside(plan.Outer, x) && Geo.DistToPoly(plan.Outer, x) > by; if (e.Cat == Cat.Column) return Body(e).Any(x => Deep(x, 60)) || Deep((e.P1.XY + e.P2.XY) / 2, 60);
            var ax = e.Path is { Count: > 1 } l ? l.Select(x => x.XY).ToList() : new List<P2> { e.P1.XY, e.P2.XY }; double t = (e.B > 0 ? e.B : 250) / 2 + 60, len = 0; for (int i = 1; i < ax.Count; i++) { double d = (ax[i] - ax[i - 1]).Len; int m = Math.Max(1, (int)(d / 100)); for (int j = 0; j < m; j++) if (Deep(ax[i - 1] + (ax[i] - ax[i - 1]) * ((j + 0.5) / m), t)) len += d / m; } return len > 300;
        }
        return new PoolDraft { Plan = plan, Els = els, Case = pc, Why = why, Holes = cut ? PoolHoles(small, slab, plan) : new(), Clash = clash, Over = PoolDesign.Over(p, els[0]), Hung = PoolDesign.Hung(small, slab, walls), Result = res };
    }

    static List<List<P2>> PoolHoles(VkProject p, Element pool, PoolPlan plan) =>
        p.Of(Cat.Slab).Where(s => s.Id != pool.Id && s.Holes.Count > 0 && Math.Abs(s.Outline.Max(q => q.Z) - plan.Top) <= 200).SelectMany(s => s.Holes).Where(h => h.Count > 2).Select(h => h.Select(q => q.XY).ToList()).Where(h => Geo.BoundsOf(h).Overlaps(Geo.BoundsOf(plan.Water))).ToList();

    // ================================================================= mausi dhe tastiera

    void PoolGhost(P2 q)
    {
        PoolDraft = PoolOf(PoolLine(q), out var why); PoolNote = PoolDraft is null ? why : "";
        if (PoolDraft is not null || Points.Count == 0) return; GhostOpen = true; GhostPoly.AddRange(PoolForm == PoolForm.Poly ? Draft(q, true) : Points); if (PoolForm != PoolForm.Poly) GhostPoly.Add(q);
    }

    void PoolClick(double tol)
    {
        if (PoolForm != PoolForm.Poly) { if (Points.Count == 0) Points.Add(Cursor); else PoolPut(PoolLine(Cursor)); return; }
        if (_arcOpen) { CloseArc(Cursor); return; }
        if (Points.Count > 2 && (Cursor - Points[0]).Len < tol) { if (ArcNext) AddPoint(Points[0]); else PoolPut(PoolLine(null)); return; }
        AddPoint(Cursor);
    }

    /// <summary>Enter dhe butoni: polilinja mbyllet te pikat e klikuara, format e tjera te vendi i mausit.</summary>
    void PoolEnd()
    {
        if (PoolForm != PoolForm.Poly) { if (Points.Count > 0) PoolPut(PoolLine(Cursor)); return; }
        if (_arcOpen) { CloseArc(Cursor); if (_arcOpen || Points.Count == 0) return; }
        if (Points.Count < 3) { Message = "Pishina: duhen të paktën tri kulme"; return; } PoolPut(PoolLine(null));
    }

    bool PoolPut(PlanLine? line)
    {
        if (PoolOf(line, out var why) is not { } d) { Message = "Pishina: " + (why.Length > 0 ? why : "largoje pikën tjetër"); return false; }
        string inside = string.Join(", ", d.Clash.Take(4).Select(S.Name)) + (d.Clash.Count > 4 ? " …" : ""); var ids = S.NewIds(d.Els.Count); var els = d.Els.Select((e, i) => { var n = PlanEdit.Fresh(e, ids[i]); n.TopLevel = e.TopLevel; return n; }).ToList();
        if (!Do(new[] { new PlanOp { Kind = PlanKinds.AddEls, Els = els, New = ids, Cut = PoolNew.Cut, Level = Level.Name, Text = "+ " + PoolText(d.Plan) } })) return false;
        Points.Clear(); _bulge.Clear(); _arcOpen = false; Typed = ""; PoolDraft = null; _poolSeen = ("", null!); if (inside.Length > 0) Message += $" ⚠ brenda saj: {inside}"; return true;
    }

    /// <summary>"pishinë 8.00×4.00 m · thellësia 150 cm · muret 25 cm · 44 m³ ujë".</summary>
    string PoolText(PoolPlan q)
    {
        string dim = q.Size is { } s ? $"{Mt(s.Lx)}×{Mt(s.Ly)} m" : q.Radius is { } r ? $"R {Mt(r)} m" : $"{Num.F(q.Area / 1e6, "0.0")} m²";
        return $"pishinë {dim} · thellësia {Cm(q.Spec.Deep)} cm · muret {Cm(q.Spec.WallT)} cm · {Num.F(q.Litres(S.Rules.PoolFreeboard) / 1e9, "0")} m³ ujë";
    }

    /// <summary>Pishinë e re me numra (Claude, provat); te rrethi pika e dytë jep rrezen.</summary>
    public bool AddPool(PoolForm form, IReadOnlyList<P2> pts, PoolSpec spec, PoolFace face = PoolFace.Water, double angle = 0, IReadOnlyList<double>? bulge = null)
    {
        var was = (_poolForm, PoolNew, PoolFace, RectAngle); Cancel(); Tool = PlanTool.Pool;
        try
        {
            (_poolForm, PoolNew, PoolFace, RectAngle) = (form, spec, face, angle); if (pts.Count < (form == PoolForm.Poly ? 3 : 2)) { Message = "Pishina: mungojnë pikat"; return false; }
            if (form != PoolForm.Poly) { Points.Add(pts[0]); return PoolPut(PoolLine(pts[1])); }
            Points.AddRange(pts); _bulge.AddRange(Enumerable.Range(0, pts.Count).Select(i => bulge is not null && i < bulge.Count ? bulge[i] : 0)); return PoolPut(PoolLine(null));
        }
        finally { (_poolForm, PoolNew, PoolFace, RectAngle) = was; Points.Clear(); _bulge.Clear(); Tool = PlanTool.Select; }
    }

    string PoolPrompt()
    {
        string face = $" · Tab: {(PoolFace == PoolFace.Water ? "faqja e ujit" : "faqja e jashtme e murit")}", arc = $" · Tab: {(ArcNext ? "hark" : "vijë")}"; if (PoolNote.Length > 0) return "Pishina: " + PoolNote;
        if (Points.Count == 0) return "Pishina: " + PoolForm switch { PoolForm.Rect => "cepi i parë", PoolForm.Circle => "qendra", _ => "kulmi i parë" } + face;
        string at = PoolDraft is { } d ? PoolText(d.Plan) + " · " : "Pishina: ";
        return PoolForm switch
        {
            PoolForm.Rect => at + "cepi tjetër, ose shkruaj 800 Tab 400 → Enter", PoolForm.Circle => at + "rrezja me maus, ose në cm → Enter",
            _ => _arcOpen ? "Harku: kliko një pikë të tij, ose shkruaj rrezen në cm → Enter" : at + (Points.Count > 2 ? "kulmi tjetër · Enter e mbyll" : "kulmi tjetër, ose distanca në cm → Enter") + arc,
        };
    }

    // ================================================================= pishina e zgjedhur

    (string Key, PoolSel? P) _pool = ("", null);
    /// <summary>Gjithë pishina, kur janë zgjedhur fundi dhe të gjitha muret e saj.</summary>
    public PoolSel? Pool
    {
        get
        {
            if (Sel.Count < 3) return null; string key = $"{S.Version}|{Level.Id}|{string.Join("|", Sel)}"; if (_pool.Key == key) return _pool.P;
            PoolSel? r = null; if (Sel.Select(i => S.Live.Elements.FirstOrDefault(e => e.Id == i)).OfType<Element>().ToList() is var l && l.Count == Sel.Count && l.Where(PoolDesign.IsPoolSlab).ToList() is { Count: 1 } b && PoolParts(b[0]) is { } all && all.Count == l.Count && all.All(e => Sel.Contains(e.Id)))
                r = PoolPlan.Read(S.Live, b[0], Level.Elev) is { } x ? new PoolSel(b[0], x.Walls, x.Plan, x.Same) : new PoolSel(b[0], all.Skip(1).ToList(), null, false);
            _pool = (key, r); return r;
        }
    }

    /// <summary>Zgjedh gjithë pishinën nga fundi i saj.</summary>
    public bool SelectPool(string id)
    {
        if (S.Live.Elements.FirstOrDefault(e => e.Id == id) is not { } b || PoolParts(b) is not { } all) return false;
        Sel.Clear(); Sel.AddRange(all.Select(e => e.Id)); SelLines.Clear(); SelHole = null; Changed?.Invoke(); return true;
    }

    /// <summary>Fundi dhe muret e tij që duken në këtë plan; null kur elementi nuk është pjesë e një pishine.</summary>
    List<Element>? PoolParts(Element e) => PoolDesign.IsPoolSlab(e) ? new[] { e }.Concat(PoolDesign.WallsOf(S.Live, e).Where(w => Lv.Get(w.Id) is not null)).ToList() is { Count: > 2 } l ? l : null : null;

    /// <summary>Ndryshon pishinën e zgjedhur: përmasat e ujit, thellësinë, trashësitë, daljen, kuotën; hapja në soletë e ndjek.</summary>
    public bool EditPool(Func<PoolSpec, PoolSpec> f, (double Lx, double Ly)? size = null, double? radius = null)
    {
        if (Pool is not { Plan: { } now, Same: true } s) { Message = "Pishina: muret nuk janë të gjitha njësoj; ndrysho secilin veçmas"; return false; }
        var spec = f(now.Spec); var (plan, why) = now.With(spec, Level.Elev, size, radius); if (plan is null) { Message = "Pishina: " + why; return false; } if (spec == now.Spec && size is null && radius is null) return true;
        var old = new[] { s.Slab }.Concat(s.Walls).ToList(); var els = plan.Elements(S.Live).Select((e, i) => { var n = PlanEdit.Fresh(e, old[i].Id); n.Mark = old[i].Mark; n.TopLevel = e.TopLevel; return n; }).ToList(); bool open = PoolPlan.Shafts(S.Live, new[] { s.Slab.Id }, true).Count > 0;
        if (!Do(new[] { new PlanOp { Kind = PlanKinds.AddEls, Ids = old.Select(e => e.Id).ToList(), Els = els, New = els.Select(e => e.Id).ToList(), Cut = open, Level = Level.Name, Text = PoolText(plan) } })) return false;
        Select(els.Select(e => e.Id)); return true;
    }

    // ================================================================= kontrolli gjatë vizatimit

    void PoolNow(List<DrawCheck> c, List<DrawLink> k)
    {
        if (PoolDraft is not { } d) { if (Points.Count > 0 && PoolNote.Length > 0) c.Add(new(char.ToUpper(PoolNote[0]) + PoolNote[1..], "", "", false)); return; }
        _sum = PoolText(d.Plan) + " · " + M3(d.Plan.Volume(d.Plan.Spec)); PoolRows(d, c, k);
    }

    /// <summary>Kontrollet dhe lidhjet e pishinës së zgjedhur, si te vizatimi i saj.</summary>
    public (List<DrawCheck> Checks, List<DrawLink> Links) PoolState()
    {
        var c = new List<DrawCheck>(); var k = new List<DrawLink>(); if (Pool is { Plan: { } q } s) PoolRows(PoolTry(q, PoolPlan.Shafts(S.Live, new[] { s.Slab.Id }, true).Count > 0, new[] { s.Slab }.Concat(s.Walls).Select(e => e.Id).ToHashSet()), c, k); return (c, k);
    }

    void PoolRows(PoolDraft d, List<DrawCheck> c, List<DrawLink> k)
    {
        var s = d.Plan.Spec;
        if (d.Case is { } pc)
        {
            void Row(string starts, string name) { if (pc.Checks.FirstOrDefault(x => x.Name.StartsWith(starts)) is { } x) c.Add(new(name, x.Value.Replace("wk = ", ""), x.Limit.Replace("wk1 = ", ""), x.Ok, false, x.Ok ? "" : x.Fix)); }
            Row("Trashësia e murit", "Muri"); Row("Trashësia e fundit", "Fundi"); Row("Plasaritja nga pengimi", "Plasaritja nga ngurtësimi"); Row("Plasaritja nga përkulja, faqja e ujit", "Plasaritja, faqja e ujit"); if (!d.Hung) Row("Plasaritja nga përkulja, faqja e dheut", "Plasaritja, faqja e dheut");
            Row("Prerja te baza", "Prerja te baza"); Row("Ngritja nga uji", "Ngritja nga uji nëntokësor");
            foreach (var x in pc.Checks.Where(x => !x.Ok && !x.Name.StartsWith("Fundi i varur") && !c.Any(y => !y.Ok && y.Value == x.Value))) c.Add(new(x.Name, x.Value, x.Limit, false, false, x.Fix));
        }
        else
        {
            double hw = PoolDesign.MinWall(s.Deep); c.Add(new("Muri", $"{Cm(s.WallT)} cm", $"≥ {Cm(hw)} cm", s.WallT >= hw - 0.5, false, s.WallT >= hw - 0.5 ? "" : $"hw = {Cm(hw)} cm")); double hb = Math.Max(250, s.WallT); c.Add(new("Fundi", $"{Cm(s.T)} cm", $"≥ {Cm(hb)} cm", s.T >= hb - 0.5, false, s.T >= hb - 0.5 ? "" : $"hb = {Cm(hb)} cm"));
            c.Add(new("Forma", d.Why, "vaskë drejtkëndëshe", false, true, "fundi armohet si soletë dhe muret si mure; plasaritja nga uji (EN 1992-3) nuk kontrollohet vetë"));
        }
        if (d.Clash.Count > 0) c.Add(new("Brenda pishinës", string.Join(", ", d.Clash.Take(4).Select(S.Name)) + (d.Clash.Count > 4 ? " …" : ""), "", false, false, "lëviz pishinën ose këto elemente"));
        if (d.Over && !d.Hung) c.Add(new("Nën pishinë ka kat", "fundi nuk mbahet", "", false, false, "vendos trarë, kolona ose mure që mbarojnë te fundi i saj"));
        else if (d.Hung) c.Add(new("Fundi i varur", "momenti nga MIDAS", "", false, true, "mes mbështetjeve fundi llogaritet te MIDAS; rrjetat e tij jepen me dorë te Pishina"));
        foreach (var e in d.Result.Effects.Where(e => e.Impact == Impact.Bad).Take(4)) c.Add(new($"{e.Name} {e.What}", "", "", false, true, e.Value));
        k.Add(new(d.Case is not null ? $"Vaskë drejtkëndëshe: armohet vetë te fleta K-PI ({Num.F(d.Case.Weight, "0")} kg)" : "Fundi te fletët e soletave, muret te fletët e mureve", true)); k.Add(new($"{d.Plan.Walls} mure konsolë nga fundi, të lidhura te qoshet", true));
        k.Add(new(d.Hung ? "Fundi mbahet nga trarët, kolonat ose muret poshtë" : d.Over ? "Fundi: pa mbështetje" : "Fundi mbi tokë", d.Hung || !d.Over));
        if (d.Holes.Count > 0) k.Add(new($"Hapja në soletën e katit krijohet vetë: {Num.F(d.Plan.Area / 1e6, "0.0")} m²; soleta mbështetet te muret", true));
    }
}

/// <summary>Pishina e zgjedhur në plan; <see cref="Plan"/> = null kur muret nuk mbyllin një vaskë, <see cref="Same"/> = mund të ndryshohet me numra.</summary>
public sealed record PoolSel(Element Slab, List<Element> Walls, PoolPlan? Plan, bool Same);
