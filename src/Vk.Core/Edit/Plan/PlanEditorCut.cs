using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>
/// Mënyra "Prerjet" e planit: vija 1-1 vihet me dy pika (ose me thyerje), kapet te skajet, te mesi dhe te thellësia, dhe nga ajo dalin fletët
/// K-PO. Elementet e strukturës këtu nuk preken; gjithçka ruhet te shënimet e planit dhe zbrapset me Ctrl+Z.
/// </summary>
public sealed partial class PlanEditor
{
    bool _cutsMode;
    /// <summary>Klikimet merren me vijat e prerjes, jo me elementet.</summary>
    public bool CutsMode
    {
        get => _cutsMode;
        set { if (_cutsMode == value) return; Cancel(); Sel.Clear(); SelLines.Clear(); SelHole = null; SelOpening = null; NoDig(); Tool = PlanTool.Select; _cutsMode = value; Message = ""; if (value && OneCut is null && AllCuts.Count > 0) (_cut, _page) = (AllCuts[0].Id, AllCuts[0].Pages.FirstOrDefault()?.Id ?? ""); Update(); }
    }
    /// <summary>Del nga mënyra pa e humbur mesazhin e fundit (hapat e Claude-it).</summary>
    internal void LeaveCuts() { string m = Message; CutsMode = false; Message = m; }
    /// <summary>Vijat e prerjes duken edhe te plani i zakonshëm (vetëm në ekran).</summary>
    public bool CutsOn { get; set; } = true;
    public IReadOnlyList<ObjectCut> AllCuts => S.Notes.Cuts;

    string _cut = "", _page = "";
    public ObjectCut? OneCut => AllCuts.FirstOrDefault(c => c.Id == _cut);
    /// <summary>Fleta e hapur e prerjes së zgjedhur.</summary>
    public CutPage? OnePage => OneCut is { } c ? c.Page(_page) ?? c.Pages.FirstOrDefault() : null;
    /// <summary>Kodi i fletës: K-PO-01 … me radhën e vijave dhe të fletëve të tyre.</summary>
    public string CutCode(ObjectCut c, CutPage pg) { int n = 1; foreach (var x in AllCuts) foreach (var y in x.Pages) { if (x.Id == c.Id && y.Id == pg.Id) return $"K-PO-{n:00}"; n++; } return "K-PO"; }

    /// <summary>Vija e re pranon disa pika (prerja me thyerje); përndryshe mbaron me të dytën.</summary>
    public bool CutBreaks { get; set; }
    bool _cutTurn;
    /// <summary>Vija që po vizatohet ose po lëviz, si del kur klikohet tani.</summary>
    public ObjectCut? GhostCut { get; private set; }
    /// <summary>Një prerje ose një fletë e saj u shtua, ndryshoi ose u hoq.</summary>
    public event Action? CutsChanged;

    // ================================================================= zgjedhja

    public void SelectCut(string id, string page = "") { Cancel(); if (Tool != PlanTool.Select) Tool = PlanTool.Select; _cut = id; _page = page.Length > 0 ? page : OneCut?.Pages.FirstOrDefault()?.Id ?? ""; Update(); }

    public string? CutAt(P2 q, double tol)
    {
        string? res = null; double best = tol; foreach (var c in AllCuts) for (int i = 1; i < c.P.Count; i++) { double d = Geo.DistToSeg(q, c.P[i - 1], c.P[i]); if (d <= best) { best = d; res = c.Id; } }
        return res;
    }

    /// <summary>Pikat e kapjes: kulmet e vijës, mesi i çdo pjese (lëviz pingul) dhe thellësia që shihet.</summary>
    public static List<(P2 At, string Kind, int Index)> GripsOf(ObjectCut c)
    {
        var res = new List<(P2, string, int)>(); for (int i = 0; i < c.P.Count; i++) res.Add((c.P[i], "¤kulmi", i));
        for (int i = 1; i < c.P.Count; i++) if ((c.P[i] - c.P[i - 1]).Len > 800) res.Add(((c.P[i] + c.P[i - 1]) / 2, "¤brinja", i - 1));
        if (c.Depth > 0 && c.Legs() is { Count: > 0 } l) { var g = l.MaxBy(x => x.L)!; res.Add((g.Global(g.S0 + g.L / 2, c.Depth), "¤thellesia", 0)); }
        return res;
    }
    (P2 At, string Kind, int Index)? CutGripAt(P2 q, double tol) { if (OneCut is not { } c) return null; var l = GripsOf(c).Where(x => (x.At - q).Len <= tol).OrderBy(x => (x.At - q).Len).ToList(); return l.Count > 0 ? l[0] : null; }
    /// <summary>A ka mausi një pikë kapjeje ose një vijë prerjeje poshtë.</summary>
    public bool CutGrabs(P2 q, double tol) => !Busy && Tool == PlanTool.Select && (CutGripAt(q, tol) is not null || CutAt(q, tol * 0.6) is not null);

    // ================================================================= vizatimi

    void CutClick(double tol)
    {
        if (Tool == PlanTool.Cut) { CutPoint(Cursor); return; }
        if (CutGrip) { CutCommit(Cursor); return; }
        if (CutGripAt(_raw, tol) is { } g) { _cutGrip = (g.Kind, g.Index); Base = g.At; Tool = PlanTool.Stretch; Message = ""; return; }
        if (CutAt(_raw, tol * 0.6) is { } id && id != _cut) { _cut = id; _page = OneCut?.Pages.FirstOrDefault()?.Id ?? ""; Message = ""; }
    }

    /// <summary>Zvarritja nis nga vetë vija: kap pikën nën maus, përndryshe pjesën e vijës (lëviz pingul).</summary>
    public void GrabCut(P2 q, double tol)
    {
        if (OneCut is not { } c) return; if (CutGripAt(q, tol) is { } g) { _cutGrip = (g.Kind, g.Index); Base = g.At; }
        else { int k = 0; double best = double.MaxValue; for (int i = 1; i < c.P.Count; i++) { double d = Geo.DistToSeg(q, c.P[i - 1], c.P[i]); if (d < best) { best = d; k = i - 1; } } _cutGrip = ("¤brinja", k); Base = q; }
        Tool = PlanTool.Stretch; Track(); Update();
    }

    void CutPoint(P2 q)
    {
        if (Points.Count > 0 && (q - Points[^1]).Len < 5) return; Points.Add(R(q)); if (Points.Count > 1 && !CutBreaks) CutEnd();
    }

    /// <summary>Drejtimi i zakonshëm i shikimit: lart kur vija ecën horizontalisht, majtas kur ecën vertikalisht.</summary>
    static bool LooksBack(IReadOnlyList<P2> p) { if (p.Count < 2 || (p[1] - p[0]).Len < 1) return false; var n = (p[1] - p[0]).Unit.Perp; return Math.Abs(n.Y) >= Math.Abs(n.X) - 1e-9 ? n.Y < 0 : n.X > 0; }

    ObjectCut CutDraft(IEnumerable<P2> pts) { var p = pts.ToList(); return new ObjectCut { Name = S.Notes.NextCutName(), P = p, Flip = LooksBack(p) != _cutTurn, Depth = AllCuts.LastOrDefault()?.Depth ?? ObjectCut.DepthDefault }; }

    /// <summary>Vija e vizatuar bëhet prerje me fletën e parë: të gjitha katet, pa armim.</summary>
    void CutEnd()
    {
        if (Points.Count < 2) { Message = "Prerja: duhen dy pika"; return; } var c = CutDraft(Points);
        if (c.Error is { Length: > 0 } why) { Message = "Prerja: " + why; Points.RemoveAt(Points.Count - 1); return; }
        Points.Clear(); AddCut(c);
    }

    public bool AddCut(ObjectCut c)
    {
        if (c.Error is { Length: > 0 } why) { Message = "Prerja: " + why; Changed?.Invoke(); return false; }
        c.Id = S.Notes.NextCut(); if (c.Name.Length == 0 || AllCuts.Any(x => x.Name == c.Name)) c.Name = S.Notes.NextCutName(); if (c.Pages.Count == 0) c.Pages.Add(new CutPage());
        _cutTurn = false; Cancel(); Tool = PlanTool.Select; _cut = c.Id; _page = c.Pages[0].Id; EditCuts(l => l.Add(c), $"+ prerja {c.Title}: {CutText(c)}"); return true;
    }

    /// <summary>
    /// Vija e propozuar përgjatë ose tërthor objektit: në mes të një hapësire mes dy akseve, aty ku kalon nëpër shkallë, kafaz ose më shumë
    /// hapësira; nuk bie përgjatë një trau ose muri.
    /// </summary>
    public ObjectCut? CutProposal(bool along)
    {
        var els = S.Live.Elements.Where(e => e.Cat is Cat.Slab or Cat.Column or Cat.Wall or Cat.Beam or Cat.Foundation && !Rules.RampDesign.IsRamp(e)).ToList(); var b = Box.Empty; foreach (var e in els) { b.Add(e.P1.XY); b.Add(e.P2.XY); foreach (var q in e.Outline) b.Add(q.XY); } if (b.IsEmpty) return null;
        bool wide = b.W >= b.H, hor = along == wide; var u = hor ? new P2(1, 0) : new P2(0, 1);
        var fam = PlanGrids.Families(S.Live).Where(f => f.Axes.Count > 1).OrderBy(f => Math.Acos(Math.Clamp(Math.Abs(f.U.Dot(u)), 0, 1))).ThenByDescending(f => f.Axes.Count).FirstOrDefault(f => Math.Abs(f.U.Dot(u)) > 0.8);
        var at = new List<double>(); P2 dir = u, n = u.Perp; if (fam is not null) { dir = fam.U.Dot(u) < 0 ? fam.U * -1 : fam.U; n = fam.N; for (int i = 1; i < fam.Axes.Count; i++) { double s0 = fam.At(fam.Axes[i - 1]), s1 = fam.At(fam.Axes[i]); if (s1 - s0 > 900) at.AddRange(new[] { 0.5, 0.38, 0.62 }.Select(t => s0 + (s1 - s0) * t)); } }
        if (at.Count == 0) at.AddRange(new[] { 0.5, 0.42, 0.58 }.Select(t => b.Center.Dot(n) + (t - 0.5) * (hor ? b.H : b.W)));
        double lo = double.MaxValue, hi = double.MinValue; foreach (var q in new[] { b.Min, b.Max, new P2(b.MinX, b.MaxY), new P2(b.MaxX, b.MinY) }) { lo = Math.Min(lo, q.Dot(dir)); hi = Math.Max(hi, q.Dot(dir)); }
        double mid = b.Center.Dot(n), half = Math.Max(1, (hor ? b.H : b.W) / 2);
        double Score(double d)
        {
            double sc = -0.6 * Math.Abs(d - mid) / half; bool stair = false, core = false; int cross = 0;
            foreach (var e in els.Concat(S.Live.Of(Cat.Stair)))
            {
                double a0 = e.P1.XY.Dot(n) - d, a1 = e.P2.XY.Dot(n) - d, t = e.Cat == Cat.Stair && e.B < 400 ? 600 : e.B / 2;
                if (e.Cat is Cat.Beam or Cat.Wall) { if (Math.Abs(a0) < t + 60 && Math.Abs(a1) < t + 60) sc -= 3; else if (a0 * a1 < 0) { cross++; core |= e.Cat == Cat.Wall && e.Mark.StartsWith("ASH", StringComparison.OrdinalIgnoreCase); } }
                else if (e.Cat == Cat.Column) { if (Math.Abs(a0) < Math.Max(e.B, e.H) / 2 + 40) sc -= 0.4; } else if (e.Cat == Cat.Stair && Math.Min(a0, a1) - t < 0 && Math.Max(a0, a1) + t > 0) stair = true;
            }
            return sc + (stair ? 2 : 0) + (core ? 1 : 0) + Math.Min(1, cross / 40.0);
        }
        double best = at.MaxBy(Score); double by = 1200; var p0 = dir * (lo - by) + n * best; var p1 = dir * (hi + by) + n * best; var pts = new List<P2> { R(p0), R(p1) };
        return new ObjectCut { Name = S.Notes.NextCutName(), P = pts, Flip = LooksBack(pts) };
    }

    // ================================================================= ndryshimet

    public void EditCuts(Action<List<ObjectCut>> f, string message = "", string? merge = null)
    {
        S.EditNotes(n => f(n.Cuts), merge); if (message.Length > 0) Message = message; CutsRead(); CutsChanged?.Invoke(); Changed?.Invoke();
    }
    void CutsRead()
    {
        if (OneCut is null) (_cut, _page) = AllCuts.Count > 0 ? (AllCuts[^1].Id, AllCuts[^1].Pages.FirstOrDefault()?.Id ?? "") : ("", ""); else if (OneCut!.Page(_page) is null) _page = OneCut.Pages.FirstOrDefault()?.Id ?? "";
    }

    /// <summary>Ndryshon prerjen e zgjedhur si një veprim; vija që nuk lexohet nuk pranohet.</summary>
    public bool EditCut(Action<ObjectCut> f, string text, string? merge = null)
    {
        if (OneCut is not { } c) return false; var n = c.Copy(); f(n); n.P = n.P.Select(R).ToList(); if (n.Error is { Length: > 0 } why) { Message = Cap1(why); Changed?.Invoke(); return false; }
        EditCuts(l => l[l.FindIndex(x => x.Id == n.Id)] = n, $"Prerja {n.Title}: {text}", merge); return true;
    }

    public bool EditPage(Action<CutPage> f, string text, string? merge = null) { if (OnePage is not { } pg) return false; string id = pg.Id; return EditCut(c => f(c.Page(id)!), text, merge); }

    /// <summary>Fletë tjetër nga e njëjta vijë; kur ka tashmë një të tillë, hapet ajo.</summary>
    public bool AddPage(bool bars, IReadOnlyList<string>? levels)
    {
        if (OneCut is not { } c) return false; static string K(IEnumerable<string>? l) => l is null ? "*" : string.Join("|", l.OrderBy(x => x));
        if (c.Pages.FirstOrDefault(x => x.Bars == bars && K(x.Levels) == K(levels)) is { } had) { SelectCut(c.Id, had.Id); return true; }
        var pg = new CutPage { Id = c.NextPage(), Bars = bars, Levels = levels?.ToList() }; _page = pg.Id; return EditCut(x => x.Pages.Add(pg), "+ fletë: " + pg.Text(S.Live));
    }

    /// <summary>Heq një fletë; me të fundit hiqet edhe vija.</summary>
    public bool DeletePage(string cut, string page)
    {
        if (AllCuts.FirstOrDefault(c => c.Id == cut) is not { } c) return false; if (c.Pages.Count <= 1) { _cut = cut; return DeleteCut(); }
        Cancel(); Tool = PlanTool.Select; if (_cut == cut && _page == page) _page = c.Pages.First(x => x.Id != page).Id; EditCuts(l => l.First(x => x.Id == cut).Pages.RemoveAll(x => x.Id == page), $"Prerja {c.Title}: − një fletë"); return true;
    }

    public bool DeleteCut()
    {
        if (OneCut is not { } c) return false; string id = c.Id, t = c.Title; Cancel(); Tool = PlanTool.Select; EditCuts(l => l.RemoveAll(x => x.Id == id), $"− prerja {t}"); return true;
    }

    public bool FlipCut() => EditCut(c => c.Flip = !c.Flip, "shikon " + (OneCut is { } o ? LookName(o, true) : ""));

    /// <summary>Drejtimi ku shikohet, me shigjetë: "↑ veri".</summary>
    public static string LookName(ObjectCut c, bool other = false)
    {
        var l = c.Legs(); if (l.Count == 0) return ""; var n = l[0].N * (other ? -1 : 1); double a = Math.Atan2(n.Y, n.X) * 180 / Math.PI; int k = ((int)Math.Round(a / 45) % 8 + 8) % 8;
        return new[] { "→ lindje", "↗ verilindje", "↑ veri", "↖ veriperëndim", "← perëndim", "↙ jugperëndim", "↓ jug", "↘ juglindje" }[k];
    }

    // ================================================================= vendi sipas akseve

    /// <summary>Aksi paralel më i afërt me vijën (pjesa e parë) dhe largësia me shenjë sipas drejtimit të hapësirave; null kur vija është e pjerrët me akset.</summary>
    public (Grid G, double D)? CutAxis(ObjectCut c)
    {
        if (c.Legs() is not { Count: > 0 } l) return null; var g0 = l[0]; (Grid, double)? res = null; double best = double.MaxValue;
        foreach (var f in PlanGrids.Families(S.Live).Where(f => Math.Abs(f.U.Cross(g0.U)) < 0.0035)) foreach (var g in f.Axes) { double d = g0.A.Dot(f.N) - f.At(g); if (Math.Abs(d) < Math.Abs(best) - 0.5) { best = d; res = (g, d); } }
        return res;
    }

    /// <summary>Vija kalon në largësinë e dhënë nga aksi (mm), në anën ku është tani.</summary>
    public bool SetCutAxis(double mm)
    {
        if (OneCut is not { } c || CutAxis(c) is not { } a) return false; var f = PlanGrids.Families(S.Live).First(f => f.Axes.Contains(a.G)); double by = (a.D < 0 ? -mm : mm) - a.D; if (Math.Abs(by) < 0.05) return true;
        return EditCut(x => x.P = x.P.Select(q => q + f.N * by).ToList(), $"{Cm(mm)} cm nga aksi {a.G.Name}", "prerja-aksi");
    }

    /// <summary>"akset 1–4, midis C dhe B".</summary>
    public string CutText(ObjectCut c)
    {
        var legs = c.Legs(); if (legs.Count == 0) return ""; var at = new List<(double S, string Name)>(); var g0 = legs[0];
        foreach (var leg in legs) foreach (var g in S.Live.Grids.Where(g => g.C is null && g.Name.Length > 0))
            { var a = leg.Local(g.A); var b = leg.Local(g.B); var d = b - a; if (d.Len < 100 || Math.Abs(d.Y) < 0.5 * d.Len) continue; double t = -a.Y / d.Y, s = a.X + d.X * t, over = 5000 / d.Len; if (t < -over || t > 1 + over || s < leg.S0 - 1 || s > leg.S0 + leg.L + 1 || at.Any(x => x.Name == g.Name)) continue; at.Add((s, g.Name)); }
        at = at.OrderBy(x => x.S).ToList(); string cross = at.Count == 0 ? "" : at.Count == 1 ? $"aksi {at[0].Name}" : $"akset {at[0].Name}–{at[^1].Name}", mid = "";
        var par = PlanGrids.Families(S.Live).Where(f => Math.Abs(f.U.Cross(g0.U)) < 0.0035).SelectMany(f => f.Axes.Select(g => (g.Name, D: f.At(g) - g0.A.Dot(f.N)))).ToList();
        if (par.Count > 0 && par.MinBy(x => Math.Abs(x.D)) is var on && Math.Abs(on.D) < 60) mid = $"mbi aksin {on.Name}"; else if (par.Where(x => x.D < 0).ToList() is { Count: > 0 } lo && par.Where(x => x.D > 0).ToList() is { Count: > 0 } hi) mid = $"midis {lo.MaxBy(x => x.D).Name} dhe {hi.MinBy(x => x.D).Name}"; else if (par.Count > 0) mid = $"jashtë aksit {par.MinBy(x => Math.Abs(x.D)).Name}";
        return string.Join(", ", new[] { cross, mid }.Where(x => x.Length > 0));
    }

    // ================================================================= kapjet

    (string Kind, int Index)? _cutGrip;
    bool CutGrip => _cutGrip is not null && Base is not null;
    /// <summary>Numri i shkruar është zhvendosja pingul (vija ose thellësia).</summary>
    public bool CutSlides => CutGrip && _cutGrip!.Value.Kind != "¤kulmi";
    /// <summary>Kulmi që lëviz matet nga kulmi fqinj: numri i shkruar është gjatësia e asaj pjese.</summary>
    P2? CutFrom => CutGrip && _cutGrip!.Value is { Kind: "¤kulmi" } g && OneCut is { } c && c.P.Count > 1 ? c.P[g.Index == 0 ? 1 : g.Index - 1] : null;

    double CutPull(P2 q)
    {
        if (OneCut is not { } c || _cutGrip is not { } g || Base is not { } b || g.Kind == "¤kulmi") return 0;
        if (g.Kind == "¤thellesia") { if (TypedR() is { } td) return Math.Abs(td); var l = c.Legs().MaxBy(x => x.L)!; return Math.Max(500, Math.Round((q - l.A).Dot(l.N) / 100) * 100); }
        var n = (c.P[g.Index + 1] - c.P[g.Index]).Unit.Perp; double s = (q - b).Dot(n); return TypedR() is { } t ? t * (s < 0 ? -1 : 1) : Hit is not null ? Math.Round(s, 1) : Math.Round(s / 10) * 10;
    }

    ObjectCut? CutShape(P2 q)
    {
        if (OneCut is not { } c || _cutGrip is not { } g) return null; var x = c.Copy();
        if (g.Kind == "¤kulmi") x.P[g.Index] = R(q); else if (g.Kind == "¤thellesia") x.Depth = CutPull(q);
        else { var n = (c.P[g.Index + 1] - c.P[g.Index]).Unit.Perp * CutPull(q); if (c.P.Count == 2) x.P = x.P.Select(p => R(p + n)).ToList(); else { x.P[g.Index] = R(x.P[g.Index] + n); x.P[g.Index + 1] = R(x.P[g.Index + 1] + n); } }
        return x;
    }

    void CutCommit(P2 q)
    {
        if (CutShape(q) is not { } x) return; if (x.Error is { Length: > 0 } why) { Message = Cap1(why); return; } var kind = _cutGrip!.Value.Kind; double s = CutPull(q);
        Cancel(); Tool = PlanTool.Select; EditCut(c => { c.P = x.P; c.Depth = x.Depth; }, kind == "¤thellesia" ? $"thellësia {Cm(x.Depth)} cm" : kind == "¤brinja" ? $"{(s < 0 ? "−" : "+")}{Cm(Math.Abs(s))} cm" : $"gjatësia {Num.F(x.Length / 1000, "0.00")} m");
    }

    void CutGhost(P2 q)
    {
        GhostCut = Tool == PlanTool.Cut ? Points.Count > 0 && (q - Points[^1]).Len > 5 ? CutDraft(Points.Append(q)) : Points.Count > 1 ? CutDraft(Points) : null : CutGrip ? CutShape(q) : null;
    }

    /// <summary>Tab, Enter dhe Delete te mënyra "Prerjet"; false = si zakonisht.</summary>
    bool CutKey(string key)
    {
        switch (key)
        {
            case "Tab" when Typed.Length == 0 && !CutGrip: if (Tool == PlanTool.Cut) { _cutTurn = !_cutTurn; Update(); } else if (OneCut is not null) FlipCut(); return true;
            case "Enter":
                if (Typed.Length > 0)
                {
                    string t = Typed; if (CutSlides) { if (TypedR() is null) { Message = $"'{t}' nuk lexohet: shkruaj centimetrat"; Update(); return true; } CutCommit(Cursor); Track(); Update(); return true; }
                    if (From is not { } f || PlanSnap.Typed(t, Cursor - f) is not { } v) { Message = $"'{t}' nuk lexohet: 1200, 1200<90 (cm)"; Update(); return true; }
                    Typed = ""; Cursor = f + v; if (Tool == PlanTool.Cut) CutPoint(f + v); else CutCommit(f + v); Track(); Update(); return true;
                }
                if (Tool == PlanTool.Cut) { if (Points.Count > 1) CutEnd(); else if (Points.Count == 1) CutPoint(Cursor); else return true; Track(); Update(); return true; }
                if (CutGrip) { CutCommit(Cursor); Track(); Update(); return true; } return true;
            case "Delete": if (!Busy) DeleteCut(); return true;
        }
        return false;
    }

    void CutNudge(P2 v)
    {
        if (Busy || OneCut is not { } c || c.Legs() is not { Count: > 0 } l) return; var n = l[0].N; double s = v.Dot(n); if (Math.Abs(s) < 0.5) return;
        EditCut(x => x.P = x.P.Select(q => q + n * s).ToList(), $"{Cm(Math.Abs(s))} cm", "prerja-shigjetat");
    }

    string CutPrompt()
    {
        if (Tool == PlanTool.Cut) return Points.Count == 0 ? $"Prerja {S.Notes.NextCutName()}: kliko pikën e parë të vijës" : CutBreaks ? "Prerja: kliko thyerjet me radhë · Enter e mbaron · Tab kthen shikimin" : "Prerja: kliko pikën e dytë, ose gjatësia në cm → Enter · Tab kthen shikimin";
        if (CutGrip) return _cutGrip!.Value.Kind switch { "¤kulmi" => "Skaji i vijës: kliko vendin ose shkruaj gjatësinë në cm → Enter", "¤thellesia" => "Thellësia që duket pas vijës: kliko ose shkruaj cm → Enter", _ => "Vija: kliko vendin ose shkruaj sa cm → Enter" };
        return OneCut is null ? "Prerja: shtyp ikonën \"Prerja\" dhe kliko dy pika në plan" : "Zvarrit vijën, skajet ose thellësinë · Tab kthen shikimin · shigjetat 1 cm (Shift 10) · Del: fshi";
    }
    string CutGo() => Tool == PlanTool.Cut ? "Mbaro vijën" : "Zbato";
    bool CutCan => Typed.Length > 0 || (Tool == PlanTool.Cut ? Points.Count > (CutBreaks ? 1 : 0) : CutGrip);
    public string CutGoText => _cutsMode && (Tool == PlanTool.Cut && Points.Count > 0 || CutGrip) ? CutGo() : "";
}
