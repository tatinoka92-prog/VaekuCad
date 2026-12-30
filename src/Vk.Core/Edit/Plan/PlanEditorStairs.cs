using System.Globalization;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// Shkalla te plani: e reja (kuti ose pikë dhe drejtim), dhe ajo që është – këndi i krahut dhe thellësia e sheshpushimit me maus, format e
/// sheshpushimit, krahët. Klikimi i parë zgjedh gjithë shkallën e katit; i dyti vetëm sheshpushimin, me kulmet dhe harqet e konturës së tij.
/// </summary>
public sealed partial class PlanEditor
{
    // ---------------- shkalla e re
    public StairShape StairShape { get => _stairShape; set { if (_stairShape == value) return; _stairShape = value; Cancel(); Track(); Update(); } }
    StairShape _stairShape = StairShape.U;
    /// <summary>Një krah, në vijë dhe U: vizatohet kutia (dy cepa) ku duhet të hyjë; përndryshe pika e nisjes dhe drejtimi.</summary>
    public bool StairBox { get => _stairBox; set { if (_stairBox == value) return; _stairBox = value; Cancel(); Track(); Update(); } }
    bool _stairBox = true;
    public double StairW { get; set; } = 1200;
    public double StairG { get; set; } = 300;
    /// <summary>Trashësia e pllakës; pa u shkruar me dorë rritet vetë kur krahu nuk kalon me 18 cm.</summary>
    public double StairT { get => _stairT ?? 180; set => _stairT = value > 0 ? value : null; }
    double? _stairT;
    public double StairGap { get; set; } = 100;
    /// <summary>Numri i ngritjeve; 0 = sipas lartësisë së katit.</summary>
    public int StairN { get; set; }
    /// <summary>Kthesa e krahut të dytë te "me kënd" (gradë).</summary>
    public double StairTurn { get; set; } = 60;
    public bool StairRight { get; set; }
    /// <summary>Pika që klikohet te ngritja e parë: −1 = cepi i majtë, 0 = mesi, 1 = cepi i djathtë (Tab).</summary>
    public int StairSide { get; set; }
    /// <summary>Këndi i kutisë (gradë), sipas akseve.</summary>
    public double StairRot { get; set; }
    public StairLand StairLand { get; } = new();
    /// <summary>Hapja në soletën sipër krijohet bashkë me shkallën.</summary>
    public bool StairHole { get; set; } = true;
    public bool StairBoxNow => Tool == PlanTool.Stair && StairBox && (StairShape is StairShape.One or StairShape.Line or StairShape.U);

    /// <summary>Shkalla që po vizatohet ose po ndryshohet, me kuotat e saj: për pamjen dhe kontrollin live.</summary>
    public (StairSpec Spec, double Z0, double Z1)? StairDraft { get; private set; }
    public string StairNote { get; private set; } = "";

    double StairRise() { var lv = S.Live.LevelsOf(Level.Tower); int k = lv.IndexOf(Level); return k >= 0 && k + 1 < lv.Count ? lv[k + 1].Elev - Level.Elev : 0; }
    public int StairAuto => StairPlan.Risers(StairRise() is > 0 and var h ? h : 3000);

    StairSpec? StairTo(P2 q)
    {
        StairNote = ""; if (Points.Count == 0) return null; double h = StairRise(); if (h < 300) { StairNote = "nuk ka kat sipër: shtoje te \"Katet…\""; return null; }
        int n = StairN > 1 ? StairN : StairPlan.Risers(h); StairSpec? s; string why = "";
        if (StairBoxNow) (s, why) = StairPlan.InBox(StairShape, Points[0], q, StairRot, n, StairG, StairT, StairLand, StairGap);
        else
        {
            var d = q - Points[0]; if (d.Len < 100) return null; double a = Math.Atan2(d.Y, d.X) * 180 / Math.PI;
            s = StairPlan.New(StairShape, Points[0] + d.Unit.Perp * (StairSide * StairW / 2), a, n, StairW, StairG, StairT, StairLand, StairTurn, StairGap, StairRight);
        }
        if (s is null) { StairNote = why; return null; }
        s.Hole = StairHole; var b = StairPlan.Of(s).Foot; StairNote = $"{Cap(s.Shape)}: {string.Join(" + ", s.Legs.Select(l => l.N))} ngritje {Num.F(h / n / 10, "0.0")}/{Cm(s.G)}, krahu {Cm(s.W)} cm"; return s;
        static string Cap(string x) => x.Length == 0 ? x : char.ToUpper(x[0]) + x[1..];
    }

    /// <summary>Katet ku ngrihet shkalla e re: ky, dhe me "në të gjitha katet" edhe ata lart e poshtë ku ka soletë mbi të.</summary>
    List<(double Z0, double Z1)> StairStoreys(List<P2> foot)
    {
        var lv = S.Live.LevelsOf(Level.Tower); int k = lv.IndexOf(Level); var res = new List<(double, double)>(); if (k < 0 || k + 1 >= lv.Count) return res;
        bool Roof(int i) => StairPlan.Covered(S.Live, lv[i].Elev, foot) > 0.5; int a = k, b = k;
        if (All) { while (b + 2 < lv.Count && Roof(b + 1) && Roof(b + 2)) b++; while (a > 0 && Roof(a)) a--; }
        for (int i = a; i <= b; i++) if (!StairPlan.Taken(S.Live, lv[i].Elev, lv[i + 1].Elev, foot)) res.Add((lv[i].Elev, lv[i + 1].Elev));
        return res;
    }

    List<PlanOp> StairOps(P2 q)
    {
        var ops = new List<PlanOp>(); if (StairTo(q) is not { } s) return ops; var foot = StairPlan.Of(s).Foot; var zs = StairStoreys(foot); if (zs.Count == 0) { StairNote = "këtu ka tashmë shkallë"; return ops; }
        s.Mark = StairPlan.NextMark(S.Live, foot); double h = StairRise(); int m = 2 * s.Legs.Count - 1; var ids = S.NewIds(zs.Count * m); var lv = S.Live.LevelsOf(Level.Tower); string N(double z) => PlanSheet.LevelOf(z, lv)?.Name ?? Num.Level(z);
        for (int i = 0; i < zs.Count; i++)
        {
            var (z0, z1) = zs[i]; var c = StairPlan.Fit(s, h, z1 - z0);
            ops.Add(new PlanOp { Kind = PlanKinds.AddStair, New = ids.Skip(i * m).Take(m).ToList(), Stair = c, Z = new() { new[] { z0, z1 } }, Level = Level.Name, Text = $"+ shkallë {s.Mark} {c.Shape}, {c.N} ngritje · {N(z0)}" });
        }
        if (_stairT is null && StairNeed(ops) is > 180 and var t) foreach (var o in ops) { o.Stair!.T = o.Stair.TLand = t; o.Text += $" · pllaka {Cm(t)} cm (18 nuk mjafton)"; }
        return ops;
    }

    /// <summary>Trashësia më e vogël me të cilën kalojnë të gjithë krahët e shkallës së re, me llogaritjen e fletës K-SH; 0 = kalon si është ose nuk mjafton trashësia.</summary>
    double StairNeed(List<PlanOp> ops)
    {
        var (p, res) = S.Try(ops); if (!res.Ok) return 0; var mine = ops.SelectMany(o => o.New ?? new()).ToHashSet(); p.Elements.RemoveAll(e => e.Cat == Cat.Stair && !mine.Contains(e.Id));
        var weak = StairDesign.Run(p, S.Rules).SelectMany(c => c.Flights).Where(f => f.Thin).ToList(); return weak.Count > 0 && weak.All(f => f.TNeed > 0) ? weak.Max(f => f.TNeed) : 0;
    }

    /// <summary>Shkallë e re me numra (Claude, provat): nisja dhe drejtimi i dhënë, ose kutia a–b.</summary>
    public bool AddStair(StairShape shape, P2 a, P2 b, bool box)
    {
        var (sh, bx) = (_stairShape, _stairBox); Cancel(); Tool = PlanTool.Stair;
        try { _stairShape = shape; _stairBox = box; Points.Add(a); if (StairOps(b) is { Count: > 0 } ops) return Do(ops); Message = StairNote.Length > 0 ? "Shkalla: " + StairNote : "Shkalla nuk u shtua"; return false; }
        finally { (_stairShape, _stairBox) = (sh, bx); Points.Clear(); Tool = PlanTool.Select; }
    }

    // ================================================================= shkalla e zgjedhur

    /// <summary>Shkalla e një kati: elementet, parametrat (null te krahët me hark) dhe kuotat.</summary>
    public sealed record StairSel(List<Element> Els, StairSpec? Spec, double Z0, double Z1);
    int _stairsAt = -1; List<List<Element>> _groups = new(); (string Key, StairSel? S) _stair = ("", null); readonly Dictionary<string, List<List<Element>>> _stacks = new();

    List<List<Element>> StairGroups() { if (_stairsAt != S.Version) { _groups = StairPlan.Groups(S.Live); _stairsAt = S.Version; _stair = ("", null); _stacks.Clear(); } return _groups; }
    List<Element>? StairOf(string id) => StairGroups().FirstOrDefault(g => g.Any(e => e.Id == id));
    List<List<Element>> StairStack(Element e) { StairGroups(); if (!_stacks.TryGetValue(e.Id, out var l)) _stacks[e.Id] = l = StairPlan.Stack(S.Live, e); return l; }

    /// <summary>Parametrat e shkallës: ata që dha përdoruesi kur japin të njëjtën gjeometri, përndryshe të lexuar nga modeli.</summary>
    StairSpec? ReadStair(List<Element> g)
    {
        var c = StairPlan.Read(g); if (c is null || c.Legs.Count < 2) return c; var ids = g.Select(e => e.Id).ToHashSet();
        foreach (var o in S.File.Ops.AsEnumerable().Reverse()) if (o.Stair is { } s && (o.Ids.Any(ids.Contains) || o.New?.Any(ids.Contains) == true)) { var t = s.Copy(); t.At = c.At; t.Angle = c.Angle; t.T = c.T; t.TLand = c.TLand; if (StairPlan.Alike(t, c)) return t; }
        return c;
    }

    /// <summary>Gjithë shkalla e katit, kur janë zgjedhur të gjitha pjesët e saj.</summary>
    public StairSel? Stair
    {
        get
        {
            if (Sel.Count == 0 || Lv.Get(Sel[0]) is not { Cat: Cat.Stair }) return null; StairGroups(); string key = string.Join("|", Sel); if (_stair.Key == key) return _stair.S;
            var g = StairOf(Sel[0]); bool all = g is not null && g.All(e => Sel.Contains(e.Id) || Lv.Get(e.Id) is null) && Sel.All(i => g.Any(e => e.Id == i));
            _stair = (key, all ? new StairSel(g!, ReadStair(g!), StairPlan.Span(g!).Z0, StairPlan.Span(g!).Z1) : null); return _stair.S;
        }
    }
    /// <summary>Vetëm sheshpushimi i zgjedhur (klikimi i dytë): kontura e tij ndryshohet si e soletës.</summary>
    public bool OneLanding => One is { Cat: Cat.Stair } e && !StairForms.IsFlight(e.E) && Stair is null;

    /// <summary>Shkalla: gjithë grupi në të gjitha katet, ose vetëm sheshpushimi (krahu) i njëjtë i tyre.</summary>
    List<Element> StairIds(PlanEl e)
    {
        if (StairOf(e.Id) is not { } g) return new() { e.E }; var by = All ? StairStack(e.E) : new() { g }; if (Stair is { } s && s.Els.Any(x => x.Id == e.Id)) return by.SelectMany(x => x).ToList();
        int i = g.FindIndex(x => x.Id == e.Id); return by.Where(x => x.Count > i && StairForms.IsFlight(x[i]) == StairForms.IsFlight(e.E)).Select(x => x[i]).ToList();
    }

    void PickStair(PlanEl pick, bool whole)
    {
        if (whole && PoolParts(pick.E) is { } pool) { foreach (var e in pool) if (!Sel.Contains(e.Id)) Sel.Add(e.Id); return; }
        if (!whole || StairOf(pick.Id) is not { Count: > 1 } g) { Sel.Add(pick.Id); return; }
        foreach (var e in g) if (Lv.Get(e.Id) is not null && !Sel.Contains(e.Id)) Sel.Add(e.Id);
    }

    List<PlanOp> StairEdit(Action<StairSpec> f, string what)
    {
        var ops = new List<PlanOp>(); if (Stair is not { Spec: { } now } s) return ops; var by = All ? StairStack(s.Els[0]) : new() { s.Els }; int need = 0; var specs = new List<(List<Element> G, StairSpec C, int Extra)>();
        // sheshpushimet mbeten njëri mbi tjetrin edhe kur katet kanë lartësi (dhe ngritje) të ndryshme
        P2 a0 = StairPlan.Anchor(now); var next = now.Copy(); f(next); P2 a1 = StairPlan.Anchor(next); double turn = (next.Angle - now.Angle) * Math.PI / 180;
        foreach (var g in by)
        {
            bool me = g.Any(e => e.Id == s.Els[0].Id); if ((me ? s.Spec!.Copy() : ReadStair(g)) is not { } c) continue; int n = c.N; var off = StairPlan.Anchor(c) - a0; f(c); var (z0, z1) = StairPlan.Span(g);
            if (!me) { if (c.N != n) c = StairPlan.Fit(c, s.Z1 - s.Z0, z1 - z0); StairPlan.SetAnchor(c, a1 + off.Rot(turn)); }
            int fl = g.Count(StairForms.IsFlight), extra = Math.Max(0, c.Legs.Count - fl) + Math.Max(0, c.Legs.Count - 1 - (g.Count - fl)); specs.Add((g, c, extra)); need += extra;
        }
        var ids = S.NewIds(need); int at = 0;
        foreach (var (g, c, extra) in specs)
        {
            var (z0, z1) = StairPlan.Span(g); ops.Add(new PlanOp { Kind = PlanKinds.Stair, Ids = g.Select(e => e.Id).ToList(), New = extra > 0 ? ids.Skip(at).Take(extra).ToList() : null, Stair = c, Z = new() { new[] { z0, z1 } }, Level = Level.Name, Text = $"{(c.Mark.Length > 0 ? c.Mark : "Shkalla")} {what}" });
            at += extra;
        }
        return ops;
    }

    /// <summary>Ndryshon parametrat e shkallës së zgjedhur, në të gjitha katet e saj ose vetëm te ky ("Vlen për").</summary>
    public bool SetStair(Action<StairSpec> f, string what)
    {
        if (Stair is not { } s) { Message = "Zgjidh një shkallë"; return false; }
        if (s.Spec is null) { Message = "Shkalla me krahë të lakuar ndryshohet te modeli i Revit-it"; return false; }
        string id = s.Els[0].Id; Cancel(); Tool = PlanTool.Select; var ops = StairEdit(f, what); if (ops.Count == 0 || !Do(ops)) return false;
        Whole(id); Changed?.Invoke(); return true;
    }
    void Whole(string id) { if (StairOf(id) is { } g) { Sel.Clear(); Sel.AddRange(g.Select(e => e.Id).Where(i => Lv.Get(i) is not null)); } }
    /// <summary>Zgjedh gjithë shkallën nga një pjesë e saj; kthen false kur elementi nuk është shkallë.</summary>
    public bool SelectStair(string id) { if (Lv.Get(id) is not { Cat: Cat.Stair }) return false; Whole(id); SelLines.Clear(); SelHole = null; Changed?.Invoke(); return Sel.Count > 0; }

    public List<StairCheck> StairChecks() => (StairDraft ?? (Stair is { Spec: { } c } s ? (c, s.Z0, s.Z1) : ((StairSpec, double, double)?)null)) is { } d ? StairPlan.Checks(S.Live, d.Item1, d.Item2, d.Item3, S.Name) : new();

    // ================================================================= kapjet e shkallës

    /// <summary>
    /// "§krahu" i = skaji i krahut (kthehet rreth sheshpushimit), "§pushimi" i = skaji i largët i sheshpushimit para krahut i, "lëviz" = cepat e
    /// nisjes dhe mesi.
    /// </summary>
    public List<(P2 At, string Kind, int Index)> StairGrips(StairSpec s)
    {
        var l = StairPlan.Of(s); var res = new List<(P2, string, int)>(); if (l.Legs.Count == 0) return res; var f = l.Legs[0]; var n = f.Dir.Perp * (f.W / 2);
        res.Add((f.From - n, "lëviz", 4)); res.Add((f.From + n, "lëviz", 4)); if (l.Legs.Count > 1) res.Add((f.From, "§krahu", 0)); else res.Add((f.To, "§krahu", 0));
        res.Add((Geo.BoundsOf(l.Foot).Center, "lëviz", 4)); for (int i = 1; i < l.Legs.Count; i++) { res.Add((l.Legs[i].To, "§krahu", i)); res.Add((LandGrip(l, i), "§pushimi", i)); }
        return res;
    }
    static P2 LandGrip(StairPlan.Layout l, int i)
    {
        var ld = l.Lands[i - 1]; var d = l.Legs[i - 1].Dir; double turn = Math.Abs(Math.Atan2(d.Cross(l.Legs[i].Dir), d.Dot(l.Legs[i].Dir))); if (turn < 0.05) return ld.B;
        return PlanSheet.RayAll(ld.Poly, ld.A + d, d).Where(q => (q - ld.A).Dot(d) > 5).OrderBy(q => (q - ld.A).Dot(d)).Append(ld.A + d * l.Legs[i - 1].W).First();
    }

    (string Kind, int Index)? _stairGrip;
    bool StairGrip => _stairGrip is not null && Base is not null;
    /// <summary>Vlera që shkruhet tani është kënd (gradë), jo distancë.</summary>
    public bool TypesDegrees => Tool is PlanTool.Rotate or PlanTool.Mirror || StairGrip && _stairGrip!.Value.Kind == "§krahu";
    /// <summary>Pika e shkallës që është kapur (për ngjyrën e saj).</summary>
    public P2? StairHot => StairGrip ? Base : null;
    void StartStairGrip((P2 At, string Kind, int Index) g) { Base = g.At; _stairGrip = (g.Kind, g.Index); Tool = PlanTool.Stretch; }

    double? TypedDeg() => Typed.Length > 0 && double.TryParse(Typed.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && Math.Abs(v) <= 360 ? v : null;

    /// <summary>Drejtimi i zgjedhur me maus: ngjitet çdo 15° nga krahu para tij dhe te akset (Shift = i lirë, 0.5°).</summary>
    double NiceDir(double a, double from)
    {
        if (_shift) return Math.Round(a * 2) / 2; if (Ortho) return Math.Round((a - StairRot0(from)) / 90) * 90 + StairRot0(from);
        var at = new List<double> { from + Math.Round((a - from) / 15) * 15 };
        foreach (var g in S.Live.Grids.Where(g => g.C is null && (g.B - g.A).Len > 1)) { double t = Math.Atan2(g.B.Y - g.A.Y, g.B.X - g.A.X) * 180 / Math.PI; at.Add(t + Math.Round((a - t) / 90) * 90); }
        double n = at.MinBy(x => Math.Abs(StairPlan.Norm(x - a))); return Math.Abs(StairPlan.Norm(n - a)) <= 3 ? n : Math.Round(a);
    }
    double StairRot0(double from) => GridDirs().Append(0).MinBy(g => Math.Abs(Math.IEEERemainder(from - g, 90)));
    IEnumerable<double> GridDirs() => S.Live.Grids.Where(g => g.C is null && (g.B - g.A).Len > 1).Select(g => Math.Atan2(g.B.Y - g.A.Y, g.B.X - g.A.X) * 180 / Math.PI);

    /// <summary>Ndryshimi që bën pika e kapur me kursorin q (ose vlerën e shkruar); null kur nuk ka ende.</summary>
    (Action<StairSpec> F, string What, string A, string B)? StairPull(P2 q)
    {
        if (Stair is not { Spec: { } s } || _stairGrip is not { } g) return null; var l = StairPlan.Of(s); int i = g.Index;
        if (g.Kind == "§pushimi")
        {
            double turn = Math.Abs(s.Legs[i].Turn), d = TypedR() is { } t ? Math.Abs(t) : 0; if (d == 0) { var ld = l.Lands[i - 1]; var dir = l.Legs[i - 1].Dir; double now = (LandGrip(l, i) - ld.A).Dot(dir), k = s.Legs[i].Land?.D is > 0 and var x ? x : Math.Max(s.Legs[i - 1].W, s.Legs[i].W); d = Math.Round((k + (q - ld.A).Dot(dir) - now) / 50) * 50; }
            if (d < 300 || d > 20000) return null; return (c => StairPlan.SetDepth(c, i, d), $"sheshpushimi {Cm(d)} cm", Cm(d), "thellësia");
        }
        double Dir(P2 a, P2 b) => Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
        if (i == 0 && s.Legs.Count == 1) { double a = TypedDeg() ?? ((q - s.At).Len < 50 ? s.Angle : NiceDir(Dir(s.At, q), 0)); return (c => c.Angle = StairPlan.Norm(a), $"drejtimi {Num.F(StairPlan.Norm(a), "0.#")}°", Num.F(StairPlan.Norm(a), "0.#") + "°", ""); }
        if (i == 0)
        {
            // krahu i parë kthehet rreth sheshpushimit; këndi mes krahëve shkruhet si te të tjerët
            double t0 = s.Legs[1].Turn, a = TypedDeg() is { } v ? s.Angle + t0 - v * (t0 < 0 ? -1 : 1) : (q - l.Legs[0].To).Len < 50 ? s.Angle : NiceDir(Dir(q, l.Legs[0].To), s.Angle + t0), nt = StairPlan.Norm(s.Angle + t0 - a);
            return (c => StairPlan.SetFirst(c, a), $"këndi mes krahëve {Num.F(Math.Abs(nt), "0.#")}°", Num.F(Math.Abs(nt), "0.#") + "°", "");
        }
        double was = s.Legs[i].Turn, from = Dir(default, l.Legs[i - 1].Dir), turnTo = was, sign = was < 0 ? -1 : 1;
        if (TypedDeg() is { } td) turnTo = Math.Abs(td) > 180 ? was : td * sign;
        else
            for (int k = 0; k < 8; k++)
            {
                var c = s.Copy(); StairPlan.SetTurn(c, i, turnTo); var f = StairPlan.Of(c).Legs[i].From; if ((q - f).Len < 50) break;
                double nt = StairPlan.Norm(Dir(f, q) - from); if (Math.Abs(was) > 90 && nt * sign < 0) nt = Math.Abs(nt) > 90 ? 180 * sign : 0; if (Math.Abs(nt - turnTo) < 0.2) break; turnTo = nt;
            }
        if (TypedDeg() is null) { turnTo = StairPlan.Norm(NiceDir(from + turnTo, from) - from); if (turnTo * sign < 0 && Math.Abs(turnTo) > 175) turnTo = 180 * sign; }
        return (c => StairPlan.SetTurn(c, i, turnTo), $"këndi mes krahëve {Num.F(Math.Abs(turnTo), "0.#")}°", Num.F(Math.Abs(turnTo), "0.#") + "°", "");
    }

    void StairGripTo(P2 q)
    {
        if (StairPull(q) is not { } p || Stair is not { } s) { Message = "Ky vend nuk vlen për shkallën"; return; }
        string id = s.Els[0].Id; if (!Do(StairEdit(p.F, p.What))) return; Drop(); Whole(id);
    }

    /// <summary>Pamja e shkallës që po ndryshohet ose vizatohet: krahët, ngritjet, sheshpushimet.</summary>
    public List<StairPlan.Layout> GhostStairs { get; } = new();

    void StairGhost(P2 q)
    {
        if (Tool == PlanTool.Stair) { if (StairTo(q) is { } n) { GhostStairs.Add(StairPlan.Of(n)); StairDraft = (n, Level.Elev, Level.Elev + StairRise()); } else if (StairBoxNow && Points.Count > 0) { GhostPoly.AddRange(RectPts(Points[0], q)); } return; }
        if (StairPull(q) is not { } p || Stair is not { Spec: { } s } sel) return; var c = s.Copy(); p.F(c); GhostStairs.Add(StairPlan.Of(c)); StairDraft = (c, sel.Z0, sel.Z1);
        // pamja live: vetëm ky kat (katet e tjera ndryshojnë njësoj kur klikohet)
        bool all = All; All = false; List<PlanOp> ops; try { ops = StairEdit(p.F, p.What); } finally { All = all; } if (ops.Count > 0) { var (_, res) = S.Try(ops); Preview = res; }
    }

    string StairPrompt() => Points.Count == 0
        ? StairBoxNow ? "Shkalla: cepi i parë i kutisë (aty nis ngjitja)" : $"Shkalla: vendi i ngritjes së parë · Tab: {(StairSide < 0 ? "cepi i majtë" : StairSide > 0 ? "cepi i djathtë" : "mesi")}"
        : (StairNote.Length > 0 ? StairNote : StairBoxNow ? "Shkalla: cepi i dytë, ose shkruaj 250 Tab 500 → Enter" : "Shkalla: drejtimi i ngjitjes (kliko, ose p.sh. 300<21.3 → Enter)") + (StairBoxNow || StairShape is StairShape.One or StairShape.Line ? "" : " · Tab: majtas / djathtas");

    string StairGripPrompt() => _stairGrip?.Kind == "§pushimi" ? "Sheshpushimi: kliko thellësinë, ose shkruaje në cm → Enter" : (Stair?.Spec?.Legs.Count == 1 ? "Drejtimi i krahut" : "Këndi mes krahëve") + ": kliko, ose shkruaj gradët → Enter · Shift = i lirë";
}
