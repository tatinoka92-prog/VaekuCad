using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Si vizatohet gropa: vetë rreth radierit, dy cepa ose kulm pas kulmi.</summary>
public enum DigForm { Raft, Rect, Poly }

/// <summary>
/// Gropa te redaktori (moduli "Gërmimi"): krijimi nga radieri ose me maus, zgjedhja e një ane, kapjet (kulmi, brinja, qendra) dhe ndryshimi i
/// mbrojtjes. Ruhet te shënimet e planit, zbrapset me Ctrl+Z; modeli i strukturës nuk ndryshon.
/// </summary>
public sealed partial class PlanEditor
{
    // ---------------- gropa e re
    public DigForm DigForm { get => _digForm; set { if (_digForm == value) return; _digForm = value; Cancel(); Track(); Update(); } }
    DigForm _digForm;
    /// <summary>Mbrojtja e anëve të gropës së re; null = programi e zgjedh për çdo anë sipas ujit, fqinjit dhe thellësisë.</summary>
    public DigKind? DigNew { get; set; }
    /// <summary>Vendi i punës mes themelit dhe mbrojtjes (mm); 0 = rregulli.</summary>
    public double DigSpace { get; set; }
    /// <summary>Vija që vizatohet është kontura e themelit: gropa del jashtë saj me vendin e punës.</summary>
    public bool DigByBase { get; set; }

    /// <summary>Shtresa e gropave është e ndezur (vetëm në ekran).</summary>
    public bool DigsOn { get; set; } = true;
    /// <summary>Gropat që duken te kati i hapur: nëntokat, kati i tokës dhe, pa nëntokë, kati më i ulët.</summary>
    public IEnumerable<Dig> Digs => S.Notes.Digs.Where(d => Level.Elev <= d.Ground + 300 || S.Live.Levels.Count > 0 && Level.Elev <= S.Live.Levels.Min(l => l.Elev) + 1);
    public bool DigsShown => DigsOn && Digs.Any();

    string _dig = "";
    /// <summary>Anët e zgjedhura të gropës (0 = ana 1); bosh = gjithë gropa.</summary>
    public List<int> SelSides { get; } = new();
    /// <summary>Gropa e zgjedhur (pa elemente dhe pa vija).</summary>
    public Dig? OneDig => _dig.Length > 0 && Sel.Count == 0 && SelLines.Count == 0 && SelHole is null && SelOpening is null ? Digs.FirstOrDefault(d => d.Id == _dig) : null;

    /// <summary>Një gropë u shtua, ndryshoi ose u hoq.</summary>
    public event Action? DigsChanged;

    // ================================================================= zgjedhja

    public void SelectDig(string id, params int[] sides) { Cancel(); Tool = PlanTool.Select; Sel.Clear(); SelLines.Clear(); SelHole = null; SelOpening = null; _dig = id; SelSides.Clear(); if (OneDig is { } d) SelSides.AddRange(sides.Where(i => i >= 0 && i < d.P.Count)); Changed?.Invoke(); }

    void NoDig() { _dig = ""; SelSides.Clear(); }

    /// <summary>Ana nën pikë: vija e saj, trupi i murit jashtë saj ose shpati.</summary>
    public (string Id, int Side)? DigAt(P2 q, double tol)
    {
        if (!DigsOn) return null; (string, int)? res = null; double best = double.MaxValue;
        foreach (var d in Digs)
            for (int i = 0; i < d.P.Count; i++)
            {
                var (a, b) = d.Edge(i); double o = (q - a).Dot(d.Out(i)), s = (q - a).Dot((b - a).Unit), body = d.Sides[i].Open ? d.H * (d.Sides[i].Ratio > 0 ? d.Sides[i].Ratio : 1) : 900;
                double dist = o >= 0 && o <= body && s >= 0 && s <= (b - a).Len ? Math.Min(tol * 0.9, o * 0.05) : Geo.DistToSeg(q, a, b);
                if (dist <= tol && dist < best) { best = dist; res = (d.Id, i); }
            }
        return res;
    }

    /// <summary>Kliko një anë: zgjidhet; përsëri: gjithë gropa; Shift ose Ctrl: disa anë bashkë.</summary>
    bool PickDig(P2 q, double tol, bool add)
    {
        if (DigAt(q, tol) is not { } x) return false; bool same = OneDig?.Id == x.Id;
        if (add && same) { if (!SelSides.Remove(x.Side)) SelSides.Add(x.Side); return true; }
        bool again = same && SelSides.Count == 1 && SelSides[0] == x.Side;
        Sel.Clear(); SelLines.Clear(); SelHole = null; SelOpening = null; _dig = x.Id; SelSides.Clear(); if (!again) SelSides.Add(x.Side); return true;
    }

    // ================================================================= vizatimi

    /// <summary>Gropa që del nga radieri ose nga pikat e vizatuara; null me arsyen te mesazhi.</summary>
    Dig? DraftDig(IReadOnlyList<P2>? pts)
    {
        double sp = DigSpace > 0 ? DigSpace : S.Rules.DigSpace; var raft = Dig.AroundRaft(S.Live, S.Rules, sp);
        if (pts is null) { if (raft is null) Message = "Modeli nuk ka radier ose themele: vizato gropën me drejtkëndësh ose polilinjë"; return raft; }
        var d = new Dig { P = pts.Select(R).ToList(), Ground = raft?.Ground ?? 0, Bottom = raft?.Bottom ?? -4000, Space = sp };
        d.P = Geo.Clean(d.P, 1); if (Geo.Area(d.P) < 0) d.P.Reverse();
        if (DigByBase && d.P.Count >= 3) d.P = Geo.Offset(d.P, -sp).Select(R).ToList();
        return d;
    }

    /// <summary>Shton gropën rreth radierit (pika = null) ose me konturën e dhënë.</summary>
    public bool AddDig(IReadOnlyList<P2>? pts = null, Action<Dig>? set = null)
    {
        if (DraftDig(pts) is not { } d) { Changed?.Invoke(); return false; }
        d.Tidy(new DigSide { Kind = DigNew ?? DigKind.Secant }); set?.Invoke(d); d.Tidy();
        if (d.Error is { Length: > 0 } why) { Message = Cap1(why); Changed?.Invoke(); return false; }
        if (DigNew is null && set is null) foreach (var i in Enumerable.Range(0, d.P.Count)) d.Sides[i].Kind = DigDesign.Suggest(d, i)[0].Kind;
        d.Id = S.Notes.NextDig(); Refit(d); EditDigs(l => l.Add(d), $"+ {d.Name}: {Num.F(d.Area / 1e6, "0")} m², {Num.F(d.H / 1000, "0.00")} m e thellë");
        SelectDig(d.Id); Message = $"+ {d.Name}: {Num.F(d.Area / 1e6, "0")} m², {Num.F(d.H / 1000, "0.00")} m e thellë"; Changed?.Invoke(); return true;
    }
    static string Cap1(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    void DigClick()
    {
        if (DigForm == DigForm.Raft) { AddDig(); return; }
        DigPoint(Cursor);
    }

    void DigPoint(P2 q)
    {
        if (DigForm == DigForm.Rect && Points.Count > 0) { var l = RectPts(Points[0], q); Points.Clear(); GhostPoly.Clear(); AddDig(l); return; }
        if (DigForm == DigForm.Poly && Points.Count > 2 && (q - Points[0]).Len < Math.Max(5, _tol)) { DigEnd(); return; }
        if (Points.Count == 0 || (q - Points[^1]).Len > 5) Points.Add(q);
    }

    /// <summary>Enter: rreth radierit krijohet menjëherë, polilinja mbyllet.</summary>
    void DigEnd()
    {
        if (DigForm == DigForm.Raft) { AddDig(); return; }
        if (DigForm == DigForm.Rect || Points.Count < 3) { Message = DigForm == DigForm.Rect ? "Gropa: kliko cepin e dytë" : "Gropa: duhen të paktën tre kulme"; return; }
        var l = Points.ToList(); Points.Clear(); GhostPoly.Clear(); AddDig(l);
    }

    // ================================================================= ndryshimet

    public void EditDigs(Action<List<Dig>> f, string message = "", string? merge = null)
    {
        S.EditNotes(n => f(n.Digs), merge); if (message.Length > 0) Message = message; DigsRead(); DigsChanged?.Invoke(); Changed?.Invoke();
    }
    void DigsRead() { if (_dig.Length == 0) return; if (S.Notes.Digs.FirstOrDefault(d => d.Id == _dig) is not { } d) NoDig(); else SelSides.RemoveAll(i => i >= d.P.Count); }

    /// <summary>
    /// Ndryshon gropën e zgjedhur si një veprim. Anët që i zgjedh programi (<see cref="DigSide.Auto"/>) marrin përmasa të reja; ato me dorë mbeten
    /// dhe kontrolli tregon nëse kalojnë.
    /// </summary>
    public bool EditDig(Action<Dig> f, string text, string? merge = null)
    {
        if (OneDig is not { } d) return false; var c = d.Copy(); f(c); if (Geo.Area(c.P) <= 0) { Message = "Gropa u kthye mbrapsht"; Changed?.Invoke(); return false; }
        c.Tidy(); if (c.Error is { Length: > 0 } why) { Message = Cap1(why); Changed?.Invoke(); return false; }
        Refit(c); EditDigs(l => l[l.FindIndex(x => x.Id == c.Id)] = c, $"{c.Name}: {text}", merge); return true;
    }

    /// <summary>Ndryshon anët e zgjedhura (ose të gjitha). <paramref name="own"/>: përmasa me dorë, programi nuk i prek më.</summary>
    public bool EditSides(Action<DigSide> f, string text, bool own = false)
    {
        if (OneDig is not { } d) return false; var ids = SidesNow(d);
        return EditDig(c => { foreach (int i in ids) { f(c.Sides[i]); if (own) c.Sides[i].Auto = false; } }, (ids.Count == d.P.Count ? "" : ids.Count == 1 ? $"ana {ids[0] + 1} " : $"anët {Num.Runs(ids.Select(i => i + 1))} ") + text);
    }
    List<int> SidesNow(Dig d) => SelSides.Count > 0 ? SelSides.OrderBy(i => i).ToList() : Enumerable.Range(0, d.P.Count).ToList();

    /// <summary>Mënyra e re për anët e zgjedhura; përmasat i zgjedh programi.</summary>
    public bool SetSide(DigKind kind, DigHold? held = null) => EditSides(s => { s.Kind = kind; s.Held = held; s.Hold = held ?? DigHold.None; s.Profile = null; s.Plain = 0; s.Auto = true; }, "→ " + DigSide.NameOf(kind) + (held is { } h ? " " + DigSide.NameOf(h) : ""));
    /// <summary>"Zgjidhi vetë": mënyra dhe përmasat që shkojnë me vendin, për anët e zgjedhura.</summary>
    public bool SolveSides(bool kinds) => EditDig(c => { foreach (int i in SidesNow(c)) { if (kinds) { c.Sides[i].Kind = DigDesign.Suggest(c, i)[0].Kind; c.Sides[i].Held = null; } c.Sides[i].Auto = true; } }, kinds ? "mbrojtja u zgjodh vetë" : "përmasat u zgjodhën vetë");

    /// <summary>Përmasat e anëve automatike; anët me të njëjtin dhe, fqinj dhe mënyrë marrin të njëjtat përmasa.</summary>
    void Refit(Dig d)
    {
        var ids = Enumerable.Range(0, d.P.Count).Where(i => d.Sides[i].Auto).GroupBy(i => { var s = d.Sides[i]; return (s.Kind, s.Held, s.Load, s.Near, s.NearFloors, s.NearDepth, s.Plain, s.Profile, Across: s.Held == DigHold.Struts ? i : -1); }).Select(g => g.OrderByDescending(i => (d.Edge(i).B - d.Edge(i).A).Len).ToList()).ToList();
        var fit = new DigSide[ids.Count]; Parallel.For(0, ids.Count, k => fit[k] = DigDesign.Fit(S.Live, d, ids[k][0], d.Sides[ids[k][0]], S.Rules));
        for (int k = 0; k < ids.Count; k++) foreach (int i in ids[k]) { var s = fit[k].Copy(); s.Auto = true; d.Sides[i] = s; }
    }

    /// <summary>Kontura del përsëri nga radieri (pas një ndryshimi të tij); mbrojtja e çdo ane mbetet.</summary>
    public bool DigToRaft()
    {
        if (OneDig is not { } d) return false; if (Dig.AroundRaft(S.Live, S.Rules, d.Space) is not { } n) { Message = "Modeli nuk ka radier ose themele"; Changed?.Invoke(); return false; }
        return EditDig(c => { c.Reshape(n.P); c.Bottom = n.Bottom; c.FromRaft = true; }, "sipas radierit");
    }

    public bool DeleteDig()
    {
        if (OneDig is not { } d) return false; string name = d.Name, id = d.Id; Cancel(); Tool = PlanTool.Select; NoDig(); EditDigs(l => l.RemoveAll(x => x.Id == id), "− " + name); return true;
    }

    // ================================================================= kapjet

    (string Kind, int Index)? _digGrip;
    bool DigGrip => _digGrip is not null && Base is not null;
    /// <summary>Brinja e gropës që lëviz: numri i shkruar është largësia pingul.</summary>
    public bool DigEdge => DigGrip && _digGrip!.Value.Kind == "^brinja";

    public static List<(P2 At, string Kind, int Index)> GripsOf(Dig d)
    {
        var res = new List<(P2, string, int)>();
        for (int i = 0; i < d.P.Count; i++) { var (a, b) = d.Edge(i); res.Add((a, "^kulmi", i)); if ((b - a).Len > 600) res.Add(((a + b) / 2, "^brinja", i)); }
        res.Add((Geo.Centroid(d.P), "^lëviz", 0)); return res;
    }

    double DigPull(P2 q) { if (OneDig is not { } d || _digGrip is not { } g || Base is not { } b) return 0; double s = (q - b).Dot(d.Out(g.Index)); return TypedR() is { } t ? t * (s < 0 ? -1 : 1) : Math.Round(s / 10) * 10; }

    /// <summary>Kontura e gropës me pikën e kapur te q; null kur nuk vlen.</summary>
    List<P2>? DigShape(P2 q)
    {
        if (OneDig is not { } d || _digGrip is not { } g || Base is not { } b) return null; var c = d.Copy();
        if (g.Kind == "^kulmi") c.P[g.Index] = R(q); else if (g.Kind == "^brinja") c.MoveEdge(g.Index, DigPull(q)); else c.P = c.P.Select(p => R(p + (q - b))).ToList();
        return Geo.Area(c.P) > 0 && !PlanEdit.SelfCuts(c.P) ? c.P : null;
    }

    void DigGripTo(P2 q)
    {
        if (DigShape(q) is not { } p) { Message = "Kontura e gropës pret vetveten"; return; } var g = _digGrip!.Value; double s = DigPull(q);
        string t = g.Kind == "^kulmi" ? $"kulmi {g.Index + 1}" : g.Kind == "^brinja" ? $"ana {g.Index + 1} {(s < 0 ? "−" : "+")}{Cm(Math.Abs(s))} cm" : VText(q - Base!.Value);
        if (EditDig(c => { c.P = p; c.FromRaft = false; }, t)) Drop();
    }

    void DigGhost(P2 q)
    {
        if (DigShape(q) is not { } p) return; GhostPoly.AddRange(p); if (OneDig is not { } d || p.Count != d.P.Count) return;
        for (int i = 0; i < p.Count; i++) { double len = (p[(i + 1) % p.Count] - p[i]).Len; if (Math.Abs(len - (d.Edge(i).B - d.Edge(i).A).Len) > 1) GhostDims.Add((p[i], p[(i + 1) % p.Count], Cm(len))); }
    }

    string DigPrompt() => DigForm switch
    {
        DigForm.Raft => "Gropa: kliko në plan ose Enter; del vetë rreth radierit me vendin e punës",
        DigForm.Rect => Points.Count == 0 ? "Gropa: cepi i parë" : "Gropa: cepi i dytë, ose shkruaj 1800 Tab 1200 → Enter",
        _ => Points.Count == 0 ? "Gropa: kulmi i parë" : Points.Count < 3 ? "Gropa: kulmi tjetër, ose distanca në cm → Enter" : "Gropa: kulmi tjetër · Enter ose klik te kulmi i parë e mbyll",
    };
    string DigGripPrompt() => _digGrip!.Value.Kind switch { "^brinja" => "Ana e gropës: kliko vendin ose shkruaj sa cm → Enter (jashtë gropës zgjerohet)", "^kulmi" => "Kulmi i gropës: kliko vendin ose shkruaj distancën → Enter", _ => "Gropa: pika e dytë, ose distanca në cm → Enter" };
}
