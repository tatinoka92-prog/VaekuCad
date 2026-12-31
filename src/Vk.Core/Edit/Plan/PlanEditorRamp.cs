using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Rampa që po vizatohet: vija e mesit, elementet, dhe ajo që do të nxirrte fleta K-RA po të vendosej tani.</summary>
public sealed class RampDraft
{
    public RampPlan Plan { get; init; } = null!;
    public List<Element> Els { get; init; } = new();
    /// <summary>Rampat sikur të ishin vendosur: kalimet, makina, lartësia e lirë, hekuri.</summary>
    public List<RampCase> Cases { get; init; } = new();
    /// <summary>Hapjet në soletën sipër.</summary>
    public List<List<P2>> Holes { get; init; } = new();
    /// <summary>Kolonat dhe muret që bien brenda rampës.</summary>
    public List<Element> Clash { get; init; } = new();
    public PlanResult Result { get; init; } = new();
    public int Walls => Els.Count(e => e.Cat == Cat.Wall);
    /// <summary>Pjesët me një pjerrësi në plan, nga poshtë lart; kalimet (më të buta) dalin me ngjyrë tjetër.</summary>
    public IEnumerable<(List<P2> Poly, double I, bool Soft)> Zones()
    {
        double top = Cases.Count > 0 ? Cases.Max(c => c.IMax) : 0;
        foreach (var c in Cases) foreach (var (s0, s1, i) in c.Prof.Segs)
        {
            int n = c.Arc is null ? 1 : Math.Max(2, (int)Math.Ceiling(Math.Abs(c.Arc.Sweep) * (s1 - s0) / c.Lh / 0.09)); P2 At(int k, double w) { double s = s0 + (s1 - s0) * k / n; return c.Arc is { } a ? a.At(s / c.Lh, w > 0 ? a.R1 : a.R0) : c.Base + c.Up * s + c.Perp * (w * c.B / 2); }
            yield return (Enumerable.Range(0, n + 1).Select(k => At(k, 1)).Concat(Enumerable.Range(0, n + 1).Reverse().Select(k => At(k, -1))).ToList(), i, i < 0.8 * top);
        }
    }
    /// <summary>Prerja gjatësore e gjithë rampës (s, z), nga poshtë lart, dhe pjerrësia e çdo pjese.</summary>
    public (List<P2> Line, List<double> I) Profile()
    {
        var l = new List<P2>(); var sl = new List<double>(); double at = 0;
        foreach (var c in Cases.OrderBy(c => c.ZBot)) { foreach (var q in c.Prof.Top) if (l.Count == 0 || at + q.X > l[^1].X + 1) l.Add(new P2(at + q.X, c.ZBot + q.Y)); sl.AddRange(c.Prof.Segs.Select(x => x.I)); at += c.Lh; }
        return (l, sl);
    }
    /// <summary>Vendi dhe drejtimi te largësia s nga fillimi i vijës së vizatuar.</summary>
    public (P2 At, P2 Dir) Along(double s) { foreach (var x in Plan.Pieces) { if (s <= x.Len) return (x.At(s / x.Len), x.Dir(s / x.Len)); s -= x.Len; } var e = Plan.Pieces[^1]; return (e.B, e.Dir(1)); }
    public double Volume => Els.Sum(e => e.Cat == Cat.Wall ? e.PlanLength * e.B * e.H : Math.Abs(Geo.Area(e.Outline.Select(q => q.XY).ToList())) * e.B * Math.Sqrt(1 + Plan.Slope * Plan.Slope));
}

/// <summary>
/// Rampa te redaktori (Urimi, PDF "Rampë e re"): kliko ku nis, ku kthen dhe ku mbaron. Copat e pjerrëta, muret anash dhe hapja në soletën
/// sipër vihen me një veprim; kontrollet janë po ato të fletës K-RA, mbi një pjesë të modelit rreth saj.
/// </summary>
public sealed partial class PlanEditor
{
    public RampForm RampForm { get => _rampForm; set { if (_rampForm == value) return; _rampForm = value; Cancel(); Track(); Update(); } }
    RampForm _rampForm = RampForm.Corner;
    public RampSpec RampNew { get; set; } = new();
    public RampLine RampLine { get; set; }
    /// <summary>Këndi i spirales në gradë, + majtas.</summary>
    public double RampSweep { get; set; } = 360;
    /// <summary>Rampa nën maus; null kur ende s'del.</summary>
    public RampDraft? RampDraft { get; private set; }
    /// <summary>Pse nuk del rampë me këto pika.</summary>
    public string RampNote { get; private set; } = "";
    (string At, string A, string B)? _rampLv; bool _rampFlip; (string Key, RampDraft? D, string Why) _rampSeen = ("", null, "");

    /// <summary>Kati ku nis dhe kati ku mbaron vija: nga i hapuri te ai poshtë; pa kat poshtë, te ai sipër.</summary>
    public (Level A, Level B)? RampLevels
    {
        get
        {
            var lv = S.Live.LevelsOf(Level.Tower); if (_rampLv is { } x && x.At == Level.Id && lv.FirstOrDefault(l => l.Id == x.A) is { } a && lv.FirstOrDefault(l => l.Id == x.B) is { } b && a != b) return (a, b);
            int k = lv.FindIndex(l => l.Id == Level.Id); if (k < 0 || lv.Count < 2) return null; var o = k > 0 ? lv[k - 1] : lv[1]; return _rampFlip ? (o, lv[k]) : (lv[k], o);
        }
    }
    public void SetRampLevels(string a, string b) { if (a != b) _rampLv = (Level.Id, a, b); Update(); }
    public void FlipRamp() { if (RampLevels is not { } l) return; if (_rampLv is not null) _rampLv = (Level.Id, l.B.Id, l.A.Id); else _rampFlip = !_rampFlip; Update(); }

    /// <summary>Rampa del në planin e katit ku mbaron lart; kur i hapuri është më i ulëti, hapet ai sipër. True kur u ndryshua.</summary>
    public bool OpenRamp() { var lv = S.Live.LevelsOf(Level.Tower); if (lv.Count < 2 || lv[0].Id != Level.Id) return false; Open(lv[1]); Applied?.Invoke(); return true; }

    int RampNeed => RampForm switch { RampForm.Line or RampForm.Spiral => 2, RampForm.Poly => int.MaxValue, _ => 3 };

    // ================================================================= nga pikat te rampa

    RampDraft? RampOf(IReadOnlyList<P2> pts, out string why)
    {
        why = ""; if (RampLevels is not { } l) { why = "duhen dy kate: shtoji te \"Katet…\""; return null; }
        var (plan, no) = RampPlan.Of(RampForm, pts, RampNew, RampLine, l.A.Elev, l.B.Elev, RampSweep); if (plan is null) { why = no; return null; }
        string key = $"{S.Version}|{RampForm}|{RampNew}|{RampLine}|{RampSweep}|{l.A.Id}|{l.B.Id}|{string.Join(";", pts.Select(q => $"{q.X:0},{q.Y:0}"))}"; if (_rampSeen.Key == key && _rampSeen.D is not null) { why = _rampSeen.Why; return _rampSeen.D; }
        var d = RampTry(plan); _rampSeen = (key, d, why); return d;
    }

    /// <summary>Vendos rampën mbi një kopje të vogël të modelit (ç'është rreth saj) dhe nxjerr rampat si te fleta K-RA.</summary>
    RampDraft RampTry(RampPlan plan)
    {
        var p = S.Live; double lo = Math.Min(plan.Z0, plan.Z1), hi = Math.Max(plan.Z0, plan.Z1); var els = plan.Elements(p, Level.Tower); for (int i = 0; i < els.Count; i++) els[i].Id = $"~ramp{i}";
        var polys = els.Where(e => e.Cat == Cat.Slab).Select(e => (P: e.Outline.Select(q => q.XY).ToList(), Z0: e.Outline.Min(q => q.Z), Z1: e.Outline.Max(q => q.Z))).ToList(); var box = Geo.BoundsOf(polys.SelectMany(x => x.P).ToList()).Inflate(1500);
        double up = p.LevelsOf(Level.Tower).Select(l => l.Elev).Where(z => z > hi + 100).DefaultIfEmpty(hi + 3500).Min(); (double Lo, double Hi) Span(Element e) { var z = e.Outline.Count > 0 ? e.Outline.Select(q => q.Z).ToList() : new List<double> { e.P1.Z, e.P2.Z }; return (z.Min() - (e.Cat is Cat.Slab or Cat.Foundation ? e.B : e.Cat == Cat.Beam ? e.H : 0), z.Max() + (e.Cat == Cat.Wall ? e.H : 0)); }
        var near = p.Elements.Where(e => { if (e.Cat is not (Cat.Column or Cat.Wall or Cat.Beam or Cat.Slab or Cat.Foundation)) return false; var (a, b) = Span(e); if (b < lo - 1500 || a > up + 100) return false; var o = e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count > 2 ? e.Outline.Select(q => q.XY).ToList() : PlanEl.Outline(e); return o.Count > 0 && Geo.BoundsOf(o).Overlaps(box); }).ToList();
        var small = PlanEdit.GeoClone(new VkProject { Source = p.Source, Info = p.Info, Levels = p.Levels, Grids = p.Grids, Towers = p.Towers, Manual = new(), Elements = near });
        // rampat që janë aty nuk rillogariten këtu, por lidhja me to po: mbeten vetëm ato që puthiten me skajet
        var res = PlanEdit.Apply(small, new PlanOp { Kind = PlanKinds.AddEls, Els = els, New = els.Select(e => e.Id).ToList(), Cut = RampNew.Cut }, S.Name);
        List<RampCase> cases; try { cases = RampDesign.Run(small, S.Rules).Where(c => c.Ids.Any(id => id.StartsWith("~ramp"))).ToList(); } catch (Exception e) when (e is InvalidOperationException or ArgumentException or NullReferenceException) { cases = new(); }
        // ç'bie brenda rampës, te lartësia ku kalon ajo
        var clash = new List<Element>();
        foreach (var e in near.Where(e => e.Cat is Cat.Column or Cat.Wall))
        {
            var (a, b) = Span(e); foreach (var (q, z0, z1) in polys)
            {
                if (a > z1 - 100 || b < z0 + 300) continue; bool Deep(P2 x) => Geo.Inside(q, x) && Geo.DistToPoly(q, x) > 60; bool hit;
                if (e.Cat == Cat.Column) { var o = PlanEl.Outline(e); hit = o.Any(Deep) || Deep((e.P1.XY + e.P2.XY) / 2); }
                else { var ax = e.Path is { Count: > 1 } l ? l.Select(x => x.XY).ToList() : new List<P2> { e.P1.XY, e.P2.XY }; int n = 0; for (int i = 1; i < ax.Count; i++) { double len = (ax[i] - ax[i - 1]).Len; int m = Math.Max(1, (int)(len / 100)); for (int j = 0; j <= m; j++) { var x = ax[i - 1] + (ax[i] - ax[i - 1]) * ((double)j / m); if (Geo.Inside(q, x) && Geo.DistToPoly(q, x) > e.B / 2 + 60) n++; } } hit = n > 2; }
                if (hit) { clash.Add(e); break; }
            }
        }
        var holes = new List<List<P2>>(); if (RampNew.Cut) holes.AddRange(RampPlan.Shafts(small, els.Where(e => e.Cat == Cat.Slab).Select(e => e.Id), S.Rules.RampHeadroom + 100).Select(x => x.Foot));
        return new RampDraft { Plan = plan, Els = els, Cases = cases, Holes = holes, Clash = clash, Result = res };
    }

    // ================================================================= mausi dhe tastiera

    void RampGhost(P2 q) { RampDraft = Points.Count == 0 ? null : RampOf(Points.Append(q).ToList(), out var why) is { } d ? d : Nothing(why); RampDraft? Nothing(string s) { RampNote = s; return null; } if (RampDraft is not null) RampNote = ""; }

    void RampPoint(P2 q)
    {
        if (Points.Count > 0 && (q - Points[^1]).Len < 100) { Message = Refused(q, "Rampa", "", "shumë e shkurtër, largoje pikën tjetër"); return; }
        if (Points.Count + 1 < RampNeed) { Points.Add(q); return; }
        RampPut(Points.Append(q).ToList());
    }

    /// <summary>Enter dhe butoni: polilinja mbaron te pika e fundit e klikuar, format e tjera te vendi i mausit.</summary>
    void RampEnd() { if (RampForm == RampForm.Poly && Points.Count > 1) RampPut(Points.ToList()); else if (Points.Count > 0) RampPoint(Cursor); }

    bool RampPut(IReadOnlyList<P2> pts)
    {
        if (RampOf(pts, out var why) is not { } d) { Message = why.Length > 0 ? "Rampa: " + why : "Rampa: largoje pikën tjetër"; return false; }
        var ids = S.NewIds(d.Els.Count); var els = d.Els.Select((e, i) => PlanEdit.Fresh(e, ids[i])).ToList(); var l = RampLevels!.Value; var top = l.A.Elev > l.B.Elev ? l.A : l.B;
        if (!Do(new[] { new PlanOp { Kind = PlanKinds.AddEls, Els = els, New = ids, Cut = RampNew.Cut, Level = top.Name, Text = "+ " + RampText(d) } })) return false;
        Points.Clear(); RampDraft = null; _rampSeen = ("", null, ""); return true;
    }

    /// <summary>"rampë 24.00 m · 350 cm · PERDHE ±0.00 → THEMELI −3.20 · 16 % · 2 mure".</summary>
    string RampText(RampDraft d)
    {
        var l = RampLevels!.Value; int n = d.Walls; return $"rampë {Mt(d.Plan.Length)} m · {Cm(RampNew.W)} cm · {l.A.Name} {Num.Level(l.A.Elev)} → {l.B.Name} {Num.Level(l.B.Elev)} · {Num.F(RampSlope(d) * 100, "0.#")} %{(n > 0 ? $" · {n} {(n == 1 ? "mur" : "mure")}" : "")}";
    }

    static double RampSlope(RampDraft d) => d.Cases.Count > 0 ? d.Cases.Max(c => c.IMax) : d.Plan.Slope;

    /// <summary>Rampë e re me numra (Claude, provat).</summary>
    public bool AddRamp(RampForm form, IReadOnlyList<P2> pts, RampSpec spec, double sweep = 360, string from = "", string to = "", RampLine line = RampLine.Mid)
    {
        var was = (_rampForm, RampNew, RampLine, RampSweep, _rampLv, _rampFlip); Cancel(); Tool = PlanTool.Ramp;
        try
        {
            (_rampForm, RampNew, RampLine, RampSweep) = (form, spec, line, sweep);
            if (from.Length > 0 || to.Length > 0)
            {
                var lv = S.Live.LevelsOf(Level.Tower); Level? L(string n) => lv.FirstOrDefault(l => l.Name.Equals(n.Trim(), StringComparison.OrdinalIgnoreCase)); var a = from.Length > 0 ? L(from) : RampLevels?.A; var b = to.Length > 0 ? L(to) : RampLevels?.B;
                if (a is null || b is null || a == b) { Message = "Rampa: katet nuk u gjetën, ose janë i njëjti"; return false; } _rampLv = (Level.Id, a.Id, b.Id);
            }
            return RampPut(pts);
        }
        finally { (_rampForm, RampNew, RampLine, RampSweep, _rampLv, _rampFlip) = was; Points.Clear(); Tool = PlanTool.Select; }
    }

    string RampPrompt()
    {
        string head = RampLevels is { } l ? $"{l.A.Name} → {l.B.Name}" : "Rampa"; string flip = " · Tab: ndërro drejtimin"; if (Points.Count == 0) return head + (RampForm == RampForm.Spiral ? ": kliko qendrën" : ": kliko ku nis") + flip;
        string next = RampForm switch
        {
            RampForm.Line => "kliko ku mbaron, ose shkruaj gjatësinë në cm → Enter", RampForm.Spiral => "kliko ku nis, ose shkruaj rrezen në cm → Enter", RampForm.Poly => "kliko kthesën tjetër · Enter: mbaron te pika e fundit",
            RampForm.Turn => Points.Count == 1 ? "kliko ku fillon kthesa" : "kliko anën ku kthehet dhe ku mbaron", _ => Points.Count == 1 ? "kliko ku kthen" : "kliko ku mbaron",
        };
        string line = RampLine switch { RampLine.Left => "skaji i majtë", RampLine.Right => "skaji i djathtë", _ => "vija e mesit" };
        return (RampNote.Length > 0 ? "Rampa: " + RampNote : RampDraft is { } d ? $"{Mt(d.Plan.Length)} m · {Num.F(RampSlope(d) * 100, "0.#")} % · {next}" : $"{head}: {next}") + $" · Tab: {line}";
    }

    // ================================================================= kontrolli gjatë vizatimit

    void RampNow(List<DrawCheck> c, List<DrawLink> k)
    {
        if (RampDraft is not { } d) { if (Points.Count > 0 && RampNote.Length > 0) c.Add(new(char.ToUpper(RampNote[0]) + RampNote[1..], "", "", false)); return; }
        var r = S.Rules; _sum = RampText(d) + " · " + M3(d.Volume);
        // rreshtat e fletës K-RA: nga disa copa del ajo që nuk kalon, ose e para
        void Row(string starts, string name, bool soft = false) { var l = d.Cases.SelectMany(x => x.Checks).Where(x => x.Name.StartsWith(starts)).ToList(); if ((l.FirstOrDefault(x => !x.Ok) ?? l.FirstOrDefault()) is { } x) c.Add(new(name, x.Value.Replace("thyerja ", ""), x.Limit, x.Ok, soft, x.Ok ? "" : x.Fix)); }
        double i = RampSlope(d) * 100; var steep = d.Cases.MaxBy(x => x.IMax); bool mild = i <= r.RampMaxSlope + 0.05;
        c.Add(new("Pjerrësia në mes", $"{Num.F(i, "0.#")} %", $"≤ {Num.F(r.RampMaxSlope)} %", mild, false, mild || steep is null ? "" : $"zgjate rampën: duhen rreth {Num.F(RampProfile.Needed(r, Math.Abs(d.Plan.Z1 - d.Plan.Z0)) / 1000, "0.0")} m me kalimet"));
        Row("Kalimet e pjerrësisë", "Thyerja te kalimet"); Row("Makina te kurrizi", "Makina te kurrizi"); Row("Makina te lugina", "Makina te lugina");
        if (d.Plan.Pieces.Any(x => x.C is not null))
        {
            double ro = d.Plan.Pieces.Where(x => x.C is not null).Min(x => x.Rm) + RampNew.W / 2, need = r.RampCarTurn + r.RampCarSide; bool fits = ro >= need - 5;
            c.Add(new("Rrezja jashtë", $"{Mt(ro)} m", $"≥ {Mt(fits ? 7000 : need)} m", ro >= 6995, fits, !fits ? "makina nuk e merr kthesën pa manovër" : ro < 6995 ? "nën 7.00 m të DM 1/2/1986, 3.7.2: makina kalon, por ngushtë" : "")); Row("Makina te kthesa: gjerësia", "Gjerësia te kthesa"); Row("Pjerrësia te rrota", "Pjerrësia te rrota e brendshme");
        }
        else c.Add(new("Gjerësia", $"{Cm(RampNew.W)} cm", "≥ 300 cm", RampNew.W >= 2999, true, RampNew.W >= 2999 ? "" : "praktikë për një korsi të drejtë"));
        Row("Lartësia e lirë", "Lartësia e lirë"); Row("Trashësia h", "Trashësia"); Row("Mbështetja", "Mbështetja");
        if (d.Clash.Count > 0) c.Add(new("Brenda rampës", string.Join(", ", d.Clash.Take(4).Select(S.Name)) + (d.Clash.Count > 4 ? " …" : ""), "", false, false, "lëviz rampën ose këto elemente"));
        foreach (var e in d.Result.Effects.Where(e => e.Impact == Impact.Bad).Take(4)) c.Add(new($"{e.Name} {e.What}", "", "", false, true, e.Value));
        if (d.Plan.Tight is { } t) c.Add(new("Rrezja e kërkuar", $"{Mt(t)} m", $"nga {Mt(RampNew.R)} m", false, true, "brinjët janë të shkurtra për të: largoje kulmin"));
        var hi = d.Cases.MaxBy(x => x.ZTop); var lo = d.Cases.MinBy(x => x.ZBot); int walls = d.Walls + d.Plan.Held;
        k.Add(new(d.Plan.Pieces.Any(x => x.C is not null) ? "Pllakë e pjerrët që ndjek harkun" : "Pllakë e pjerrët", true)); k.Add(new(walls > 0 ? $"Anash: {walls} {(walls == 1 ? "mur" : "mure")}{(d.Plan.Held > 0 ? $", {d.Plan.Held} prej tyre {(d.Plan.Held == 1 ? "ishte" : "ishin")} aty" : "")}" : "Anash: pa mure", walls > 0 || d.Cases.All(x => x.Scheme == RampScheme.Ground)));
        if (hi is not null) k.Add(new($"Lart: {(hi.HiName.Length > 0 ? hi.HiName : "skaj i lirë")}", hi.EndHi != Rules.RampEnd.Free)); if (lo is not null) k.Add(new($"Poshtë: {(lo.LoName.Length > 0 ? lo.LoName : "skaj i lirë")}", lo.EndLo != Rules.RampEnd.Free));
        if (d.Holes.Count > 0) k.Add(new($"Hapja në soletën sipër krijohet vetë: {Num.F(d.Holes.Sum(h => Math.Abs(Geo.Area(h))) / 1e6, "0.0")} m²", true)); k.Add(new("Te MIDAS shkon si ngarkesë mbi muret dhe trarët", true));
    }
}
