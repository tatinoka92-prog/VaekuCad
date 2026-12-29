using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Mjetet e tavolinës "Armimi" të trarëve.</summary>
public enum BenchTool { Select, Straight, Hook, Crank, U, Poly, Extra, Loop, Tie, Rhomb, Zone, Move, Copy, Mirror, Stretch, Cut, Dim }

/// <summary>Faqja ku rri shufra.</summary>
public enum BarFace { Bottom, Top, Side }

/// <summary>Shufra siç e sheh paneli: numri, vendi, shtresa, skajet dhe gjatësia.</summary>
public sealed record BenchBar(HandBar Data, string Nr, double S0, double S1, BarFace Face, int Layer, double Dz, string End0, string End1, double Length)
{
    public string Id => Data.Id;
    public string Text => $"{Data.Count}Ø{Data.Dia}";
}

/// <summary>
/// Tavolina e punës "Armimi" e një trau (linje): segmenti i zgjedhur, shufrat dhe stafat që vizaton inxhinieri, kontrolli i menjëhershëm.
/// Punon mbi kopjen e vet të projektit; ndryshimet kthehen si <see cref="HandBeam"/> dhe ruhen nga dritarja.
/// </summary>
public sealed partial class BeamBench
{
    readonly Urim _r;
    readonly Dictionary<Element, List<RebarSet>> _auto = new(ReferenceEqualityComparer.Instance);
    readonly List<HandBeam> _undo = new(), _redo = new();
    List<HandBar> _bars = new();
    Dictionary<int, ElementCheck> _checks = new();
    Dictionary<int, List<BeamCurvePoint>> _curves = new();
    HandBeam _hand;

    public VkProject P { get; }
    public BeamLine Ln { get; }
    public string Key { get; }
    public double Cover { get; }
    /// <summary>Pse nuk ndryshohet armimi (p.sh. vjen nga Revit); bosh = ndryshohet.</summary>
    public string Locked { get; } = "";
    /// <summary>Çelësat e kopjeve të njëjta të traut (me vetë atë).</summary>
    public List<string> Copies { get; } = new();
    public string Message { get; private set; } = "";
    /// <summary>Rritet me çdo ndryshim të armimit.</summary>
    public int Version { get; private set; }
    public event Action? Changed;

    /// <summary>Ndryshimet e stafave dhe shtesat vlejnë për të gjitha segmentet e traut, jo vetëm për të zgjedhurin.</summary>
    public bool WholeBeam { get; set; }
    /// <summary>Ruajtja vlen për të gjitha kopjet e njëjta të traut.</summary>
    public bool AllCopies { get; set; } = true;

    BeamBench(VkProject p, BeamLine ln, HandBeam hand, Urim r, List<string> copies)
    {
        P = p; Ln = ln; _r = r.Of(ln.Elements); _hand = hand; Key = BeamDetailer.Key(ln); Cover = Beams.Cover(p, ln); Copies = copies;
        if (ln.Rebar.Any(x => x.Origin != "auto")) Locked = "Armimi i këtij trau vjen nga Revit: ndryshohet në Revit.";
        else if (hand is { Blank: false } && !BeamHand.Fits(ln, hand)) { _hand = Blank(); Message = $"Hapësirat e traut ndryshuan ({hand.Spans} → {ln.Spans.Count}): {(hand.Empty ? "kuotat e vendosura nuk vlejnë" : "armimi me dorë nuk vlen")} më."; }
        foreach (var e in ln.Elements) _auto[e] = e.Rebar.Select(x => x.Copy()).ToList();
        _dia = MainDia(); _base.AddRange(BeamHand.Snapshot(ln).Select(Print)); Put();
    }

    /// <summary>
    /// Hap traun që përmban elementin <paramref name="id"/>. Projekti nuk preket: punohet mbi kopjen e tij.
    /// </summary>
    public static BeamBench? Open(VkProject src, Urim rules, string id, int? span = null)
    {
        var r = rules.For(src.Info); var p = RebarEditor.Clone(src, chosen: true);
        var lines = Beams.Lines(p); var ln = lines.FirstOrDefault(l => l.Spans.Any(s => s.El.Id == id) || l.Elements.Any(e => e.Id == id)); if (ln is null || ln.Spans.Count == 0) return null;
        var groups = Beams.Group(lines); string key = BeamDetailer.Key(ln);
        var copies = groups.FirstOrDefault(g => g.Lines.Contains(ln))?.Lines.Select(BeamDetailer.Key).ToList() ?? new List<string> { key };
        var hand = p.Manual.Beams.LastOrDefault(b => b.Key == key)?.Copy() ?? new HandBeam { Key = key, Spans = ln.Spans.Count };
        // armimi i programit, pa ndryshimet me dorë të këtij trau
        if (ln.Rebar.Any(BeamHand.Own) || !ln.Rebar.Any())
        {
            p.Manual.Beams.RemoveAll(b => b.Key == key); var keep = ln.Mark; BeamDetailer.Run(p, rules, new List<string>(), new HashSet<string> { key });
            ln = Beams.Lines(p).First(l => BeamDetailer.Key(l) == key); ln.Mark = keep;
        }
        var b = new BeamBench(p, ln, hand, r, copies); b.Span = Math.Clamp(span ?? ln.Spans.FindIndex(s => s.El.Id == id), 0, ln.Spans.Count - 1); return b;
    }

    HandBeam Blank() => new() { Key = Key, Spans = Ln.Spans.Count };

    // ================================================================== gjendja

    int _span;
    /// <summary>Segmenti (hapësira) që po punohet.</summary>
    public int Span { get => _span; set { value = Math.Clamp(value, 0, Ln.Spans.Count - 1); if (value == _span && _cuts.Length > 0) return; _span = value; ResetCuts(); Bar = null; Zone = null; Loop = null; _dim = null; FitSpan(); Cancel(); Changed?.Invoke(); } }
    /// <summary>Segmenti i klikuar te shiriti, te lista ose me PageUp/PageDown; mjeti i vizatimit mbetet, i njëjti segment kthen gjithë pamjen e tij.</summary>
    public void GoTo(int i) { if (i < 0 || i >= Ln.Spans.Count) return; var t = _tool; if (i == _span) { Cancel(); FitSpan(); Changed?.Invoke(); } else Span = i; _tool = t; }
    public BeamSpan Sp => Ln.Spans[_span];
    public string Mark => Ln.Mark.Length > 0 ? Ln.Mark : "T";
    public string SpanMark => Sp.Label(Mark);

    /// <summary>Shufra e zgjedhur, zona e stafave dhe stafa e saj.</summary>
    public string? Bar { get; private set; }
    public int? Zone { get; private set; }
    public int? Loop { get; private set; }

    public void Pick(string? bar, int? zone = null, int? loop = null) { Bar = bar; Zone = zone; Loop = loop; _dim = null; Changed?.Invoke(); }

    public bool HandBars => _hand.Bars is not null;
    /// <summary>Segmenti ka stafa ose shufra që i ndryshoi inxhinieri.</summary>
    public bool HandSpan(int i) => _hand.Of(i) is not null || HandBars && _touched.Any(m => m.S1 > Ln.Spans[i].Face0 + 1 && m.S0 < Ln.Spans[i].Face1 - 1);
    /// <summary>Shtrirjet ku shufrat nuk janë më ato të programit (të reja, të ndryshuara, të fshira).</summary>
    List<(double S0, double S1)> _touched = new();
    readonly List<(string Key, double S0, double S1)> _base = new();
    (string Key, double S0, double S1) Print(HandBar b) { var m = BeamHand.Main(Ln, b); return ($"{b.Dia}|{b.Count}|" + string.Join(";", b.Pts.Select(q => { var (s, zr, _) = BeamHand.Place(Ln, q); return $"{s:0}/{zr:0}"; })), m.S0, m.S1); }
    public bool Dirty { get; private set; }
    /// <summary>Armimi me dorë si është tani (bosh = ai i programit).</summary>
    public HandBeam Hand => _hand;

    /// <summary>Të dhënat për ruajtje: për këtë tra ose për të gjitha kopjet e tij. Një hyrje bosh heq armimin me dorë.</summary>
    public List<HandBeam> Result() => Mine.Select(k => { var c = _hand.Copy(); c.Notes.RemoveAll(n => NotesAt.Measure(n) is null); c.Key = k; c.Label = $"{Mark} · {Ln.Where} · {Ln.Level}"; return c; }).Concat(Also.Where(k => !Mine.Contains(k)).Select(k => For(k, _labels.GetValueOrDefault(k, "")))).ToList();
    List<string> Mine => AllCopies ? Copies : new List<string> { Key };
    public void Saved() { Dirty = false; Also = Array.Empty<string>(); _others = null; }
    /// <summary>Armimi i hapur vjen nga ruajtja automatike: nuk është ende te projekti.</summary>
    public void Unsaved(IEnumerable<HandBeam>? all = null) { Dirty = true; if (all is not null) { var l = all.Where(h => !Mine.Contains(h.Key)).ToList(); Also = l.Select(h => h.Key).ToList(); foreach (var h in l) _labels[h.Key] = h.Label; } }
    /// <summary>I njëjti tra i hapur përsëri (pas ruajtjes): zbrapsja, segmenti, pamja dhe vlerat e vizatimit mbeten.</summary>
    public void Adopt(BeamBench was)
    {
        if (was.Key != Key || was.Ln.Spans.Count != Ln.Spans.Count) return; _undo.AddRange(was._undo); _redo.AddRange(was._redo); Span = was.Span; (_s0, _s1) = (was._s0, was._s1);
        if (was._cuts.Length == _cuts.Length) _cuts = was._cuts.ToArray(); _dia = was._dia; _count = was._count; _layer = was._layer; _face = was._face; _loopAll = was._loopAll; _tool = was._tool;
        WholeBeam = was.WholeBeam; AllCopies = was.AllCopies; ShowDiagram = was.ShowDiagram;
    }
    /// <summary>"akset 3–4 · 40×50 · L=620" për një segment.</summary>
    public string SpanText(int i)
    {
        var sp = Ln.Spans[i]; string a = sp.Left?.Grid ?? "", b = sp.Right?.Grid ?? "";
        string at = sp.Cantilever ? "konsol" + (a.Length + b.Length > 0 ? $" te aksi {a}{b}" : "") : a.Length > 0 && b.Length > 0 ? $"akset {a}–{b}" : a.Length + b.Length > 0 ? $"te aksi {a}{b}" : $"hapësira {i + 1}";
        return $"{at} · {Num.Cm(sp.B)}×{Num.Cm(sp.H)} · L={Num.Cm(sp.L)}";
    }

    // ------------------------------------------------------------------ rillogaritja

    void Put()
    {
        foreach (var (e, was) in _auto) { e.Rebar.Clear(); e.Rebar.AddRange(was.Select(x => x.Copy())); }
        if (Locked.Length == 0 && !_hand.Empty) BeamHand.Put(P, Ln, _hand, _r);
        Beams.Number(Ln);
        if (_hand.Bars is { } own)
        {
            var nr = Ln.Rebar.Where(x => x.Bar.Length > 0).GroupBy(x => x.Bar).ToDictionary(g => g.Key, g => g.First().Mark);
            foreach (var b in own) b.Mark = nr.GetValueOrDefault(b.Id, ""); _bars = own;
        }
        else _bars = BeamHand.Snapshot(Ln);
        _touched = new();
        if (_hand.Bars is not null)
        {
            var now = _bars.Where(b => b.Pts.Count > 1).Select(b => (P: Print(b), b.Pin)).ToList(); var keys = now.Select(x => x.P.Key).ToHashSet(); var was = _base.Select(x => x.Key).ToHashSet();
            _touched.AddRange(now.Where(x => x.Pin || !was.Contains(x.P.Key)).Select(x => (x.P.S0, x.P.S1))); _touched.AddRange(_base.Where(x => !keys.Contains(x.Key)).Select(x => (x.S0, x.S1)));
        }
        _checks = new(); _curves = new(); _info = null; Version++;
        if (Bar is not null && _bars.All(b => b.Id != Bar)) Bar = null;
        int z = Stirrups().Zones.Count; if (Zone >= z) { Zone = null; Loop = null; }
    }

    /// <summary>Një ndryshim: provohet mbi kopjen e të dhënave dhe hyn te zbrapsja. Kthen false (me arsyen te <see cref="Message"/>) kur nuk bëhet dot.</summary>
    bool Do(string what, Func<HandBeam, string?> change, bool live = false)
    {
        if (Locked.Length > 0) { Message = Locked; Changed?.Invoke(); return false; }
        var was = _hand; var next = _hand.Copy(); if (change(next) is { } err) { Message = err; Changed?.Invoke(); return false; }
        _hand = next; if (!live) { _undo.Add(was); if (_undo.Count > 200) _undo.RemoveAt(0); _redo.Clear(); }
        Dirty = true; Put(); Message = what.Length > 0 ? $"{what} · {Verdict(_span)}" : ""; Changed?.Invoke(); return true;
    }
    List<HandBar> Own(HandBeam h) => h.Bars ??= _bars.Select(b => b.Copy()).ToList();

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public void Undo() { if (_undo.Count == 0) return; Cancel(); _redo.Add(_hand); _hand = _undo[^1]; _undo.RemoveAt(_undo.Count - 1); Dirty = true; Put(); Message = "U kthye mbrapsht"; Changed?.Invoke(); }
    public void Redo() { if (_redo.Count == 0) return; Cancel(); _undo.Add(_hand); _hand = _redo[^1]; _redo.RemoveAt(_redo.Count - 1); Dirty = true; Put(); Message = "U ribë"; Changed?.Invoke(); }

    // ------------------------------------------------------------------ kontrolli

    public ElementCheck Check(int span) => _checks.TryGetValue(span, out var c) ? c : _checks[span] = Checker.BeamSpan(P, Ln, Ln.Spans[span], _r);
    public string Verdict(int span) { var c = Check(span); int bad = c.Lines.Count(l => !l.Ok); return $"{Ln.Spans[span].Label(Mark)} {(c.HasRebar ? bad == 0 ? $"kalon {c.Lines.Count}/{c.Lines.Count}" : $"nuk kalon: {bad} nga {c.Lines.Count}" : "pa armim")}"; }

    /// <summary>As e kërkuar dhe e vendosur përgjatë segmentit (lart = sipër, edhe te trau i themelit).</summary>
    public List<BeamCurvePoint> Curve(int span)
    {
        if (_curves.TryGetValue(span, out var c)) return c;
        bool flip = Beams.Flips(Ln); var ln = flip ? Beams.UpsideDown(Ln) : Ln; var sp = ln.Spans[span];
        var own = ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part) && !Checker.Foreign(ln, sp, x, Cover));
        c = BeamCurve.Of(ln, sp, own, Cover, _r); if (flip) c = c.Select(q => new BeamCurvePoint(q.S, q.ReqBot, q.ReqTop, q.Bot, q.Top, q.FullBot, q.FullTop, q.DiaBot, q.DiaTop)).ToList();
        return _curves[span] = c;
    }

    /// <summary>Hekuri i segmentit: kg dhe kg/m³ beton.</summary>
    public (double Kg, double PerM3) Steel(int span)
    {
        var sp = Ln.Spans[span]; double kg = 0;
        foreach (var x in Ln.Rebar)
        {
            double w = Math.Max(1, x.Count) * x.BarLength / 1000 * Urim.KgPerM(x.Dia);
            if (BeamPart.IsStirrup(x.Part)) { double s = Ln.SOf(x.Curve[0]) + Ln.Run(x) / 2; if (s >= sp.S0 && s < sp.S1) kg += w; continue; }
            double a = x.Curve.Min(q => Ln.SOf(q)), b = x.Curve.Max(q => Ln.SOf(q)); if (b - a > 1) kg += w * Math.Clamp((Math.Min(b, sp.S1) - Math.Max(a, sp.S0)) / (b - a), 0, 1);
        }
        return (kg, kg / (sp.B * sp.H * sp.L / 1e9));
    }

    // ================================================================== shufrat

    List<BenchBar>? _info;
    public IReadOnlyList<BenchBar> Bars => _info ??= _bars.Where(b => b.Pts.Count > 1 && b.Count > 0).Select(Info).ToList();
    public BenchBar? Selected => Bar is null ? null : Bars.FirstOrDefault(b => b.Id == Bar);
    /// <summary>Shufrat që kalojnë nëpër segmentin e zgjedhur.</summary>
    public IEnumerable<BenchBar> InSpan(int span) { var sp = Ln.Spans[span]; return Bars.Where(b => b.S1 > sp.Face0 + 1 && b.S0 < sp.Face1 - 1); }

    BenchBar Info(HandBar b)
    {
        var (s0, s1, bottom, dz) = BeamHand.Main(Ln, b); var face = b.Part == BeamPart.Side ? BarFace.Side : bottom ? BarFace.Bottom : BarFace.Top; var (e0, e1) = Ends(b);
        return new(b, b.Mark, s0, s1, face, face == BarFace.Side ? 1 : LayerOf(Ln.SpanAt((s0 + s1) / 2), b.Dia, dz), dz, e0, e1, Num.Up(BeamHand.Len(BeamHand.Line(Ln, b)) - 0.5, 50));
    }

    int MainDia() => (int)Math.Round(Ln.Rebar.Where(x => x.Part is BeamPart.TopCont or BeamPart.BotCont).Select(x => x.Dia).DefaultIfEmpty(_r.BeamDia.Min()).Max());
    /// <summary>Ø i stafave te hapësira (sa zë stafa nën mbulesë).</summary>
    double HoopDia(BeamSpan sp) => Ln.Rebar.Where(x => x.Part == BeamPart.Stirrup && BeamHand.Of(x) == sp.I).Select(x => x.Dia).DefaultIfEmpty(_r.StirrupDia).Max();
    /// <summary>Thellësia e shtresës (mm nga faqja te mesi i shufrës).</summary>
    double Depth(BeamSpan sp, int dia, int layer) { double d = Math.Max(dia, _dia); return Cover + HoopDia(sp) + dia / 2.0 + (layer - 1) * (d + Math.Max(_r.MinClearSpacing, d)); }
    int LayerOf(BeamSpan sp, int dia, double dz) { double step = Math.Max(dia, _dia) + Math.Max(_r.MinClearSpacing, Math.Max(dia, _dia)); return Math.Clamp(1 + (int)Math.Round((dz - Depth(sp, dia, 1)) / step), 1, 4); }

    /// <summary>Kthimet te skajet e shufrës: "drejt", "90°" ose "135°".</summary>
    (string, string) Ends(HandBar b)
    {
        var q = b.Pts.Select(x => BeamHand.Place(Ln, x)).ToList(); int li = MainAt(q);
        string Of(int i, int j) { double ds = q[i].S - q[j].S, dz = q[i].Zr - q[j].Zr, along = q[li].S - q[li - 1].S; if (Math.Abs(ds) > Math.Abs(dz) * 1.5) return "drejt"; double back = i < j ? ds : -ds; return back * Math.Sign(along) > Math.Abs(dz) * 0.4 ? "135°" : "90°"; }
        return (li > 1 ? Of(0, 1) : "drejt", li < q.Count - 1 ? Of(q.Count - 1, q.Count - 2) : "drejt");
    }
    static int MainAt(List<(double S, double Zr, BeamSpan Sp)> q)
    {
        int li = 1; double L(int i) => Math.Pow(q[i].S - q[i - 1].S, 2) + Math.Pow(q[i].Zr - q[i - 1].Zr, 2);
        for (int i = 2; i < q.Count; i++) if (L(i) > L(li)) li = i; return li;
    }
    /// <summary>Shufër me një pjesë të drejtë dhe kthime vetëm te skajet (jo e përthyer, U ose polilinjë).</summary>
    bool Plain(HandBar b)
    {
        var (e0, e1) = Ends(b); var mid = b.Pts.Skip(e0 == "drejt" ? 0 : 1).SkipLast(e1 == "drejt" ? 0 : 1).ToList();
        return mid.Count >= 2 && mid.All(q => q.Bottom == mid[0].Bottom && Math.Abs(q.Dz - mid[0].Dz) < 3) && !(e0 != "drejt" && b.Shape == "U" && b.Pts.Count == 4 && b.Pts[0].Bottom != b.Pts[1].Bottom && Math.Abs(BeamHand.Place(Ln, b.Pts[0]).S - BeamHand.Place(Ln, b.Pts[1]).S) > 60);
    }

    /// <summary>Kulmet e një shufre ndërmjet s0 dhe s1 në një thellësi; te thyerjet e traut ndjek faqen e tij.</summary>
    List<HandPt> Run(double s0, double s1, bool bottom, double dz, string end0, string end1, int dia)
    {
        if (s0 > s1) { (s0, s1) = (s1, s0); (end0, end1) = (end1, end0); }
        double mid = (s0 + s1) / 2; var a = BeamHand.SpanFor(Ln, s0, mid); var b = BeamHand.SpanFor(Ln, s1, mid); if (a.I > b.I) a = b = Ln.SpanAt(mid); double Zr(BeamSpan sp, double d) => bottom ? -sp.H + d : -d;
        var res = new List<HandPt> { BeamHand.Anchor(a, s0, Zr(a, dz)) };
        for (int i = a.I; i < b.I; i++)
        {
            var l = Ln.Spans[i]; var r = Ln.Spans[i + 1]; if (Math.Abs(l.Off - r.Off) < 1 && Math.Abs(l.Sin - r.Sin) < 1e-3 && (!bottom || Math.Abs(l.H - r.H) < 1)) continue;
            res.Add(BeamHand.Anchor(l, l.S1, Zr(l, dz))); if (Math.Abs(l.Sin - r.Sin) < 1e-3) res.Add(BeamHand.Anchor(r, r.S0, Zr(r, dz)));
        }
        res.Add(BeamHand.Anchor(b, s1, Zr(b, dz)));
        if (Leg(a, s0, +1, bottom, dz, end0, dia) is { } p0) res.Insert(0, p0);
        if (Leg(b, s1, -1, bottom, dz, end1, dia) is { } p1) res.Add(p1);
        return res;
    }
    /// <summary>Kthimi te skaji: 90° deri te faqja tjetër (h − 2c, si shufrat e programit), 135° me krah 10Ø.</summary>
    HandPt? Leg(BeamSpan sp, double s, int into, bool bottom, double dz, string end, int dia)
    {
        double z = bottom ? -sp.H + dz : -dz, dir = bottom ? 1 : -1; double hoop = HoopDia(sp);
        if (end == "90°") { double leg = Math.Min(BeamDetailer.Leg(sp.H, Cover, hoop), sp.H - dz - Cover - hoop - dia / 2.0); return leg < 40 ? null : BeamHand.Anchor(sp, s, z + dir * leg); }
        if (end == "135°") { double leg = Math.Max(10 * dia, 70) * Math.Sqrt(0.5); return BeamHand.Anchor(sp, s + into * leg, z + dir * leg); }
        return null;
    }

    /// <summary>Kufijtë ku lejohet shufra: brenda mbulesës te skajet e traut.</summary>
    (double Lo, double Hi) Limits(int dia) { double e = Cover + _r.StirrupDia + dia / 2.0; return (Ln.S0 + e, Ln.S1 - e); }
    double Inside(double s, int dia) { var (lo, hi) = Limits(dia); return Math.Clamp(s, lo, hi); }

    string NextId(HandBeam h) { int n = 1; while (h.Bars!.Any(b => b.Id == $"d{n}")) n++; return $"d{n}"; }
    /// <summary>Shtesat e pavendosura me dorë të së njëjtës shtresë rishpërndahen anash, që shufra e re të ketë vend.</summary>
    void Respread(HandBeam h, HandBar b)
    {
        var m = BeamHand.Main(Ln, b);
        foreach (var o in h.Bars!) { if (o == b || o.Pin || o.Part is not (BeamPart.TopExtra or BeamPart.BotExtra)) continue; var q = BeamHand.Main(Ln, o); if (q.Bottom == m.Bottom && Math.Abs(q.Dz - m.Dz) < 15 && Math.Min(q.S1, m.S1) - Math.Max(q.S0, m.S0) > 20) o.V = null; }
    }

    string AddBar(HandBeam h, List<HandPt> pts, int count, int dia, BarFace face, string shape = "")
    {
        var own = Own(h); var b = new HandBar { Id = NextId(h), Dia = dia, Count = count, Part = face == BarFace.Side ? BeamPart.Side : face == BarFace.Top ? BeamPart.TopExtra : BeamPart.BotExtra, Pts = pts, Shape = shape };
        if (face != BarFace.Side) b.Part = BeamHand.Main(Ln, b).Bottom ? BeamPart.BotExtra : BeamPart.TopExtra;
        own.Add(b); Respread(h, b); return b.Id;
    }

    HandBar? Find(HandBeam h, string? id) => id is null ? null : Own(h).FirstOrDefault(b => b.Id == id);
    bool Edit(string what, Action<HandBeam, HandBar> change, bool live = false)
    {
        string? id = Bar; if (id is null) { Message = "Zgjidh më parë një shufër."; Changed?.Invoke(); return false; }
        return Do(what, h => { if (Find(h, id) is not { } b) return "Shufra nuk gjendet."; change(h, b); return null; }, live);
    }
    /// <summary>Copat e tjera të së njëjtës shufër të vazhduar, kur ndryshimi vlen për gjithë traun.</summary>
    IEnumerable<HandBar> Row(HandBeam h, HandBar b) => WholeBeam && b.Part is BeamPart.TopCont or BeamPart.BotCont or BeamPart.TopLayer2 or BeamPart.BotLayer2 or BeamPart.TopFit or BeamPart.BotFit ? h.Bars!.Where(x => x.Part == b.Part && x.Dia == b.Dia) : new[] { b };

    public bool SetDia(int dia) => Edit($"Ø{dia}", (h, b) =>
    {
        foreach (var x in Row(h, b).ToList())
        {
            var i = Info(x); double dz = i.Face == BarFace.Side ? i.Dz : Depth(Ln.SpanAt((i.S0 + i.S1) / 2), dia, i.Layer), d = dz - i.Dz;
            foreach (var q in x.Pts.Where(q => Math.Abs(q.Dz - i.Dz) < 3)) q.Dz += d; x.Dia = dia; x.Shape = ""; if (!x.Pin) x.V = null; Respread(h, x);
        }
    });
    public bool SetCount(int n) => n < 1 ? Delete() : Edit($"{n} copë", (h, b) => { foreach (var x in Row(h, b).ToList()) { x.Count = n; x.V = null; x.Pin = false; Respread(h, x); } });

    /// <summary>Gjatësia e re (mm): lëviz skaji i lirë (ai pa kthim dhe jo te fundi i traut), përndryshe ai djathtas.</summary>
    public bool SetLength(double len) => Edit($"L={Num.Cm(len)}", (h, b) =>
    {
        var i = Info(b); double now = BeamHand.Len(BeamHand.Line(Ln, b)), d = len - now; var (lo, hi) = Limits(b.Dia);
        bool left = i.End1 != "drejt" && i.End0 == "drejt" || i.End1 == "drejt" && i.S1 > hi - 5 && i.S0 > lo + 5; Reshape(b, left ? i.S0 - d : i.S0, left ? i.S1 : i.S1 + d);
    });
    public bool SetRange(double s0, double s1) => Edit("", (_, b) => Reshape(b, s0, s1));

    /// <summary>Skajet e reja: kulmet pranë çdo skaji lëvizin bashkë me të.</summary>
    void Reshape(HandBar b, double s0, double s1)
    {
        var i = Info(b); s0 = Inside(s0, b.Dia); s1 = Inside(s1, b.Dia); if (s1 - s0 < 100) s1 = s0 + 100;
        if (Plain(b) && i.Face != BarFace.Side) { b.Pts = Run(s0, s1, i.Face == BarFace.Bottom, i.Dz, i.End0, i.End1, b.Dia); b.Shape = ""; }
        else
        {
            double m = (i.S0 + i.S1) / 2, d0 = s0 - i.S0, d1 = s1 - i.S1;
            b.Pts = b.Pts.Select(q => { var (s, zr, sp) = BeamHand.Place(Ln, q); double t = s + (s < m ? d0 : d1); var to = BeamHand.SpanFor(Ln, t, m); return BeamHand.Anchor(to, t, q.Bottom ? -to.H + q.Dz : -q.Dz); }).ToList(); b.Shape = "";
        }
    }
    public bool Shift(double ds) => Edit("", (_, b) => { var i = Info(b); var (lo, hi) = Limits(b.Dia); ds = Math.Clamp(ds, lo - i.S0, hi - i.S1); Slide(b, ds); });
    void Slide(HandBar b, double ds) { var i = BeamHand.Main(Ln, b); double mid = (i.S0 + i.S1) / 2 + ds; b.Pts = b.Pts.Select(q => { var (s, _, _) = BeamHand.Place(Ln, q); var sp = BeamHand.SpanFor(Ln, s + ds, mid); return BeamHand.Anchor(sp, s + ds, q.Bottom ? -sp.H + q.Dz : -q.Dz); }).ToList(); }

    public bool SetEnd(bool right, string kind) => Edit($"skaji {(right ? "djathtas" : "majtas")} {kind}", (_, b) =>
    {
        var i = Info(b); if (!Plain(b)) return; b.Pts = Run(i.S0, i.S1, i.Face == BarFace.Bottom, i.Dz, right ? i.End0 : kind, right ? kind : i.End1, b.Dia); b.Shape = "";
    });
    public bool SetFace(BarFace face, int layer) => Edit(face switch { BarFace.Top => $"sipër, shtresa {layer}", BarFace.Bottom => $"poshtë, shtresa {layer}", _ => "anash" }, (h, b) =>
    {
        var i = Info(b); var sp = Ln.SpanAt((i.S0 + i.S1) / 2); double dz = face == BarFace.Side ? sp.H / 2 : Depth(sp, b.Dia, layer); bool bottom = face == BarFace.Bottom;
        if (Plain(b) || face == BarFace.Side || i.Face == BarFace.Side) b.Pts = Run(i.S0, i.S1, bottom, dz, face == BarFace.Side ? "drejt" : i.End0, face == BarFace.Side ? "drejt" : i.End1, b.Dia);
        else { double d = dz - i.Dz; bool flip = bottom != (i.Face == BarFace.Bottom); foreach (var q in b.Pts) { if (Math.Abs(q.Dz - i.Dz) < 3) q.Dz += d; if (flip) q.Bottom = !q.Bottom; } }
        if (face != i.Face || layer != i.Layer) { b.Part = face == BarFace.Side ? BeamPart.Side : face == BarFace.Top ? BeamPart.TopExtra : BeamPart.BotExtra; b.V = null; b.Pin = false; b.Shape = ""; }
        Respread(h, b);
    });

    public bool Delete()
    {
        if (Bar is { } id) { var i = Selected; string t = i is null ? "" : $"{i.Text} L={Num.Cm(i.Length)}"; if (!Do($"Shufra {t} u fshi", h => { var b = Find(h, id); if (b is null) return "Shufra nuk gjendet."; h.Bars!.Remove(b); return null; })) return false; Pick(null); return true; }
        if (Zone is { } z && Loop is { } l) return RemoveLoop(z, l);
        Message = "Zgjidh një shufër ose një stafë, pastaj Delete."; Changed?.Invoke(); return false;
    }

    /// <summary>Copa e dytë në anën tjetër të segmentit (pasqyrë ndaj mesit).</summary>
    public bool Mirror()
    {
        if (Bar is not { } id) { Message = "Zgjidh shufrën që pasqyrohet."; Changed?.Invoke(); return false; }
        string made = ""; double c = 2 * Sp.Mid;
        bool ok = Do("Shufra u pasqyrua", h =>
        {
            var b = Find(h, id)!; var i = Info(b); double a0 = Inside(c - i.S1, b.Dia), a1 = Inside(c - i.S0, b.Dia); if (Math.Abs(a0 - i.S0) < 30 && Math.Abs(a1 - i.S1) < 30) return "Shufra është tashmë simetrike ndaj mesit të segmentit.";
            List<HandPt> pts = Plain(b) && i.Face != BarFace.Side ? Run(a0, a1, i.Face == BarFace.Bottom, i.Dz, i.End1, i.End0, b.Dia)
                : b.Pts.Select(q => { double s = Inside(c - BeamHand.Place(Ln, q).S, b.Dia); var sp = BeamHand.SpanFor(Ln, s, (a0 + a1) / 2); return BeamHand.Anchor(sp, s, q.Bottom ? -sp.H + q.Dz : -q.Dz); }).Reverse().ToList();
            made = AddBar(h, pts, b.Count, b.Dia, i.Face); return null;
        });
        if (ok) Pick(made); return ok;
    }
    /// <summary>Kopja e shufrës me mesin te s (mm), në faqen e dhënë.</summary>
    public bool CopyTo(double mid, BarFace? face = null) => Place(mid, face, true);
    public bool MoveTo(double mid, BarFace? face = null) => Place(mid, face, false);
    bool Place(double mid, BarFace? face, bool copy)
    {
        if (Bar is not { } id) { Message = "Zgjidh më parë një shufër."; Changed?.Invoke(); return false; }
        string made = id;
        bool ok = Do(copy ? "Shufra u kopjua" : "Shufra u zhvendos", h =>
        {
            var b = Find(h, id)!; var i = Info(b); var x = b; if (copy) { x = b.Copy(); x.Id = made = NextId(h); x.V = null; x.Pin = false; h.Bars!.Add(x); if (x.Part is not BeamPart.Side) x.Part = i.Face == BarFace.Top ? BeamPart.TopExtra : BeamPart.BotExtra; }
            var (lo, hi) = Limits(b.Dia); double w = (i.S1 - i.S0) / 2; mid = Math.Clamp(mid, Math.Min(lo + w, hi - w), Math.Max(lo + w, hi - w)); Slide(x, mid - (i.S0 + i.S1) / 2);
            if (face is { } f && f != i.Face && i.Face != BarFace.Side && f != BarFace.Side && Plain(x)) { x.Pts = Run(mid - w, mid + w, f == BarFace.Bottom, Depth(Ln.SpanAt(mid), x.Dia, i.Layer), i.End0, i.End1, x.Dia); x.Part = f == BarFace.Top ? BeamPart.TopExtra : BeamPart.BotExtra; x.V = null; }
            Respread(h, x); return null;
        });
        if (ok) Pick(made); return ok;
    }

    /// <summary>Prerja e shufrës te s në dy copa, me mbivendosjen l0 në mes (ose pa të).</summary>
    public bool CutAt(string id, double s, bool lap = true)
    {
        string right = "";
        bool ok = Do("Shufra u pre në dy copa", h =>
        {
            var b = Find(h, id); if (b is null) return "Shufra nuk gjendet."; var i = Info(b); if (!Plain(b)) return "Pritet vetëm shufra e drejtë ose me kthime te skajet.";
            double l0 = lap ? _r.BeamLap(b.Dia, i.Face == BarFace.Top, Ln.SpanAt(s).H) : 0, a = s + l0 / 2, c = s - l0 / 2; if (c < i.S0 + 200 || a > i.S1 - 200) return $"Shumë afër skajit: mbivendosja është {Num.Cm(l0)} cm.";
            var n = b.Copy(); n.Id = right = NextId(h); n.Pts = Run(c, i.S1, i.Face == BarFace.Bottom, i.Dz, "drejt", i.End1, b.Dia); b.Pts = Run(i.S0, a, i.Face == BarFace.Bottom, i.Dz, i.End0, "drejt", b.Dia);
            b.Shape = n.Shape = ""; if (!b.Pin) b.V = null; n.V = null; n.Pin = false; h.Bars!.Insert(h.Bars.IndexOf(b) + 1, n); return null;
        });
        if (ok) Pick(right); return ok;
    }

    /// <summary>
    /// Shtesa me një klikim: pranë një mbështetjeje sipër, 0.3·l në secilën anë (te skaji me kthim); në fushë poshtë, nga 0.15·l te 0.85·l.
    /// Për gjithë traun: te çdo mbështetje ose te çdo segment.
    /// </summary>
    public bool AddExtra(double s, int count, int dia)
    {
        // te trau i themelit punon toka: shtesat rrinë poshtë te mbështetjet dhe sipër në fushë
        bool flip = Beams.Flips(Ln); (BarFace sf, BarFace mf) = flip ? (BarFace.Bottom, BarFace.Top) : (BarFace.Top, BarFace.Bottom);
        // shtresa e parë kur ka vend mes shufrave që janë, përndryshe e dyta
        string Put(HandBeam h, double a, double b, BeamSpan q, BarFace f, string e0, string e1)
        {
            string id = AddBar(h, Run(a, b, f == BarFace.Bottom, Depth(q, dia, 1), e0, e1, dia), count, dia, f); var bar = Find(h, id)!;
            if (GapOf(h.Bars!, bar) is { } g && g < Math.Max(_r.MinClearSpacing, dia) - 0.5) { bar.Pts = Run(a, b, f == BarFace.Bottom, Depth(q, dia, 2), e0, e1, dia); bar.V = null; Respread(h, bar); } return id;
        }
        var sp = Ln.SpanAt(s); double x = (s - sp.Face0) / Math.Max(1, sp.Ln); string made = "";
        var sup = x < 0.3 && sp.Left is not null ? sp.Left : x > 0.7 && sp.Right is not null ? sp.Right : null;
        bool ok = Do($"+ {count}Ø{dia} shtesë {(sup is null ? $"{(flip ? "sipër" : "poshtë")} në fushë" : $"{(flip ? "poshtë" : "sipër")} te {SupName(sup)}")}", h =>
        {
            if (sup is not null)
                foreach (var z in WholeBeam ? Ln.Supports.Where(q => q.Kind != SupportKind.Knee) : new[] { sup })
                {
                    var l = Ln.Spans.FirstOrDefault(q => q.Right == z); var r = Ln.Spans.FirstOrDefault(q => q.Left == z); var (lo, hi) = Limits(dia);
                    double Reach(BeamSpan q) => q.Cantilever ? q.L : Num.Up(Math.Max(_r.BeamExtraFactor * q.L, z.W / 2 + _r.Anchorage(dia)), 50);
                    double a = l is null ? lo : Math.Max(lo, z.S - Reach(l)), b = r is null ? hi : Math.Min(hi, z.S + Reach(r)); var at = l ?? r!;
                    string id = Put(h, a, b, at, sf, a < lo + 1 ? "90°" : "drejt", b > hi - 1 ? "90°" : "drejt"); if (z == sup || made.Length == 0) made = id;
                }
            else
                foreach (var q in WholeBeam ? Ln.Spans.Where(q => !q.Cantilever) : new[] { sp })
                { double c = Num.Round(0.15 * q.Ln, 50); string id = Put(h, q.Face0 + c, q.Face1 - c, q, mf, "drejt", "drejt"); if (q == sp || made.Length == 0) made = id; }
            return null;
        });
        if (ok) Pick(made); return ok;
    }
    public string SupName(BeamSupport? z) => z is null ? "skaji i lirë" : z.Grid.Length > 0 ? "aksi " + z.Grid : z.Kind == SupportKind.Beam ? "trau mbështetës" : z.Kind == SupportKind.Knee ? "thyerja" : "mbështetja";

    /// <summary>Hapësira e lirë më e vogël mes shufrave të shtresës ku rri shufra (mm), dhe ajo që kërkohet.</summary>
    public (double Gap, double Min)? FreeGap(BenchBar b)
    {
        if (b.Face == BarFace.Side) return null; return GapOf(_bars, b.Data) is { } g ? (g, Math.Max(_r.MinClearSpacing, b.Data.Dia)) : null;
    }
    /// <summary>Hapësira më e vogël e shtresës, te skajet dhe te mesi i shufrës; copat që mbivendosen krah njëra-tjetrës nuk llogariten.</summary>
    double? GapOf(List<HandBar> bars, HandBar b)
    {
        var (s0, s1, bottom, dz) = BeamHand.Main(Ln, b); double gap = double.MaxValue;
        foreach (double s in new[] { s0 + Math.Min(60, (s1 - s0) / 4), Math.Clamp(Sp.Mid, s0, s1), (s0 + s1) / 2, s1 - Math.Min(60, (s1 - s0) / 4) })
        {
            var v = DotsAt(s, bars).Where(q => q.Top == !bottom && Math.Abs(q.Dz - dz) < 15).OrderBy(q => q.V).ToList();
            for (int i = 1; i < v.Count; i++) if (v[i].V - v[i - 1].V > (v[i].Dia + v[i - 1].Dia) / 2.0 + 3) gap = Math.Min(gap, v[i].V - v[i - 1].V - (v[i].Dia + v[i - 1].Dia) / 2.0);
        }
        return gap == double.MaxValue ? null : gap;
    }

    /// <summary>Kthen shufrat e gjithë traut te ato të programit.</summary>
    public bool ResetBars() => Do("Shufrat u kthyen te ato të programit", h => { if (h.Bars is null) return "Shufrat janë ato të programit."; h.Bars = null; return null; });
    public bool ResetAll() => Do("Trau u kthye te armimi i programit", h => { if (h.Empty) return "Trau ka armimin e programit."; h.Bars = null; h.Stirrups.Clear(); return null; });

    // ================================================================== stafat

    public HandStirrups Stirrups(int? span = null) { var sp = Ln.Spans[span ?? _span]; return _hand.Of(sp.I) ?? BeamHand.SnapStirrups(Ln, sp, Cover, _r); }
    public List<double> Borders(int? span = null) => BeamHand.Borders(Ln.Spans[span ?? _span], Stirrups(span), _r);
    /// <summary>Sa këmbë ka stafa e zonës (vertikale, në mes të lartësisë).</summary>
    public int Legs(HandZone z, BeamSpan? sp = null) => z.Loops.Sum(l => BeamHand.Legs(l.Pts, (sp ?? Sp).H).Count);

    HandStirrups OwnStirrups(HandBeam h, int span)
    {
        if (h.Of(span) is { } st) return st; st = BeamHand.SnapStirrups(Ln, Ln.Spans[span], Cover, _r); h.Stirrups.Add(st); h.Stirrups.Sort((a, b) => a.Span.CompareTo(b.Span)); return st;
    }
    bool EditZones(string what, Func<HandStirrups, string?> change, bool live = false) => Do(what, h =>
    {
        var st = OwnStirrups(h, _span); if (change(st) is { } err) return err;
        if (WholeBeam) foreach (var sp in Ln.Spans.Where(q => q.I != _span && q.Cantilever == Sp.Cantilever)) { var c = st.Copy(); c.Span = sp.I; h.Stirrups.RemoveAll(x => x.Span == sp.I); Refit(c, Sp, sp); h.Stirrups.Add(c); }
        h.Stirrups.Sort((a, b) => a.Span.CompareTo(b.Span)); return null;
    }, live);
    /// <summary>Stafat e një segmenti te një tjetër me seksion tjetër: format ndjekin mbulesën e tij.</summary>
    void Refit(HandStirrups c, BeamSpan from, BeamSpan to)
    {
        foreach (var z in c.Zones) foreach (var l in z.Loops) l.Pts = BeamHand.Fit(l, new HandStirrups { B = from.B, H = from.H }, to, Cover, z.Dia); c.B = to.B; c.H = to.H;
    }

    IEnumerable<HandZone> At(HandStirrups st, int? zone) => zone is { } z && z < st.Zones.Count ? new[] { st.Zones[z] } : st.Zones;
    /// <summary>Gjatësia e zonës si në vizatim: zonat e skajit maten nga faqja e mbështetjes, jo nga stafa e parë.</summary>
    public double ZoneLen(int i) { var b = Marks(); return i < 0 || i + 1 >= b.Count ? 0 : b[i + 1] - b[i]; }
    /// <summary>Kufijtë e zonave si i shkruajnë kuotat, nga faqja në faqe (<see cref="BeamHand.Marks"/>).</summary>
    public List<double> Marks(int? span = null) => BeamHand.Marks(Ln.Spans[span ?? _span], Stirrups(span), _r);
    public bool SetZone(int i, double? len = null, int? dia = null, double? step = null) => EditZones(dia is { } d0 ? $"stafa Ø{d0}" : step is { } s0 ? $"hapi {Num.Cm(s0)} cm" : $"zona {Num.Cm(len ?? 0)} cm", st =>
    {
        if (i < 0 || i >= st.Zones.Count) return "Zona nuk gjendet."; var z = st.Zones[i];
        if (len is { } l) { if (i == st.Flex) return "Kjo zonë merr gjatësinë që mbetet: ndrysho zonat anash saj."; if (i == 0) l -= _r.FirstStirrup; if (i == st.Zones.Count - 1) l -= _r.FirstStirrup; double all = BeamHand.Borders(Sp, st, _r) is var b ? b[^1] - b[0] : 0, rest = st.Zones.Where((_, k) => k != i && k != st.Flex).Sum(q => q.L); z.L = Math.Clamp(l, 0, Math.Max(0, all - rest)); }
        if (dia is { } d) { foreach (var lp in z.Loops) lp.Pts = lp.Pts.Select(q => Inset(q, Cover + z.Dia / 2.0, Cover + d / 2.0)).ToList(); z.Dia = d; }
        if (step is { } s) z.S = Math.Clamp(s, 30, 400); return null;
    });
    /// <summary>Vija qendrore e stafës kur ndryshon Ø: faqja e jashtme mbetet te mbulesa.</summary>
    P2 Inset(P2 q, double was, double now) => new(Math.Abs(q.X) > Sp.B / 2 - was - 1 ? Math.Sign(q.X) * (Sp.B / 2 - now) : q.X, q.Y > -was - 1 ? -now : q.Y < -Sp.H + was + 1 ? -Sp.H + now : q.Y);

    /// <summary>
    /// Numri i këmbëve: stafa e jashtme dhe të brendshmet, me këndet te shufrat vazhduese kur ka shufër afër (EC2 8.5(1)), përndryshe të
    /// baraslarguara; tek = një C në mes.
    /// </summary>
    public bool SetLegs(int? zone, int n) => EditZones($"{n} këmbë", st => { foreach (var z in At(st, zone)) z.Loops = Pattern(Sp, z.Dia, n); return null; });
    public List<HandLoop> Pattern(BeamSpan sp, int dia, int n)
    {
        var outer = BeamHand.Outer(sp, Cover, dia); var res = new List<HandLoop> { outer }; double w = outer.Pts[1].X, zb = outer.Pts[0].Y, zt = outer.Pts[2].Y; n = Math.Clamp(n, 2, 8);
        double e = (MainDia() + dia) / 2.0, step = 2 * (w - e) / (n - 1); var bars = Checks.Checker.BarsIn(Ln, Ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part) && x.Part != BeamPart.Side).ToList(), (sp.S0 + sp.S1) / 2);
        // shufra që gjendet sipër e poshtë pranë vendit të këmbës (deri 1/3 e hapit)
        double At1(int k)
        {
            double t = -w + e + step * k; bool Both(double v) => bars.Any(o => o.Z > -sp.H / 2 && Math.Abs(o.V - v) < 25) && bars.Any(o => o.Z <= -sp.H / 2 && Math.Abs(o.V - v) < 25);
            return bars.Select(o => o.V).Where(v => Math.Abs(v - t) < step / 3 && Both(v)).OrderBy(v => Math.Abs(v - t)).Cast<double?>().FirstOrDefault() ?? t;
        }
        // këmba kalon nga jashtë shufrës së vet: te numri çift stafat janë krah për krah, te teku njëra brenda tjetrës
        double X(int k) => At1(k) + ((n % 2 == 0 ? k % 2 == 1 : k < n / 2) ? -e : e);
        if (n % 2 == 0) for (int k = 1; k + 1 < n; k += 2) res.Add(BeamHand.Rect(X(k), X(k + 1), zb, zt));
        else
        {
            for (int k = 1; k < n / 2; k++) res.Add(BeamHand.Rect(X(k), X(n - 1 - k), zb, zt));
            res.Add(new HandLoop { Kind = HandLoop.Tie, Pts = { new P2(0, zb), new P2(0, zt) } });
        }
        return res;
    }
    public bool AddLoop(int? zone, HandLoop loop, string what) => EditZones(what, st =>
    {
        foreach (var z in At(st, zone)) { if (z.Loops.Any(l => Same(l, loop))) continue; z.Loops.Add(loop.Copy()); } return null;
    });
    static bool Same(HandLoop a, HandLoop b) => a.Pts.Count == b.Pts.Count && a.Pts.All(q => b.Pts.Any(o => (o - q).Len < 6));
    public bool RemoveLoop(int zone, int loop)
    {
        bool ok = EditZones("Stafa u hoq", st =>
        {
            if (zone >= st.Zones.Count || loop >= st.Zones[zone].Loops.Count) return "Stafa nuk gjendet."; var l = st.Zones[zone].Loops[loop];
            foreach (var z in _loopAll ? st.Zones : new List<HandZone> { st.Zones[zone] }) if (z.Loops.Count > 1) z.Loops.RemoveAll(x => Same(x, l)); else if (z == st.Zones[zone]) return "Zona do mbetej pa stafa: ndrysho stafën, ose bashkoje zonën."; return null;
        });
        if (ok) Pick(null); return ok;
    }
    bool _loopAll = true;
    /// <summary>Stafa e re (ose e hequr) vlen për të gjitha zonat e segmentit.</summary>
    public bool LoopAllZones { get => _loopAll; set { _loopAll = value; Changed?.Invoke(); } }

    /// <summary>Kufi i ri zone te s: zona ndahet në dy.</summary>
    public bool SplitZone(double s) => EditZones("Zonë e re stafash", st =>
    {
        var b = BeamHand.Borders(Sp, st, _r); int i = Enumerable.Range(0, st.Zones.Count).FirstOrDefault(k => s >= b[k] && s <= b[k + 1], -1); if (i < 0) return "Kliko brenda dritës së segmentit.";
        double l0 = s - b[i], l1 = b[i + 1] - s; if (l0 < 80 || l1 < 80) return "Shumë afër kufirit të zonës."; var z = st.Zones[i]; var n = z.Copy();
        // pjesa e re është ajo më e shkurtër; mesi mbetet zona që merr gjatësinë e lirë
        if (i == st.Flex) { bool right = l1 <= l0; if (right) { n.L = l1; st.Zones.Insert(i + 1, n); } else { n.L = l0; st.Zones.Insert(i, n); st.Flex++; } }
        else { z.L = l0; n.L = l1; st.Zones.Insert(i + 1, n); if (st.Flex > i) st.Flex++; }
        return null;
    });
    public bool RemoveZone(int i) => EditZones("Zona u bashkua me fqinjen", st =>
    {
        if (st.Zones.Count < 2 || i < 0 || i >= st.Zones.Count) return "Segmenti ka vetëm një zonë."; int to = i == st.Flex ? (i > 0 ? i - 1 : 1) : Math.Abs(st.Flex - i) == 1 ? st.Flex : i > 0 ? i - 1 : 1;
        if (i == st.Flex) { st.Flex = to; } else if (to != st.Flex) st.Zones[to].L += st.Zones[i].L; st.Zones.RemoveAt(i); if (st.Flex > i) st.Flex--; return null;
    });
    /// <summary>Zhvendos kufirin ndërmjet zonës i dhe i+1 te s.</summary>
    public bool MoveBorder(int i, double s, bool live = false) => EditZones($"kufiri i zonës te {Num.Cm(Math.Abs(s - (s < Sp.Mid ? Sp.Face0 : Sp.Face1)))} cm nga faqja", st => { Border(st, i, s); return null; }, live);
    void Border(HandStirrups st, int i, double s)
    {
        var b = BeamHand.Borders(Sp, st, _r); if (i < 0 || i + 1 >= st.Zones.Count) return; s = Math.Clamp(s, b[i] + 50, b[i + 2] - 50);
        for (int k = 0; k < st.Zones.Count; k++) st.Zones[k].L = b[k + 1] - b[k]; st.Zones[i].L = s - b[i]; st.Zones[i + 1].L = b[i + 2] - s;
    }
    public bool ResetStirrups() => Do("Stafat e segmentit u kthyen te ato të programit", h => { if (h.Stirrups.RemoveAll(x => WholeBeam || x.Span == _span) == 0) return "Stafat janë ato të programit."; return null; });

    // ================================================================== prerjet

    double[] _cuts = Array.Empty<double>();
    void ResetCuts() { var sp = Sp; double off = Math.Min(0.1 * sp.Ln, 500); _cuts = sp.Ln < 900 ? new[] { sp.Mid } : new[] { sp.Face0 + off, sp.Mid, sp.Face1 - off }; }
    /// <summary>Vendet e prerjeve 1, 2, 3 (s).</summary>
    public IReadOnlyList<double> Cuts => _cuts;
    public void MoveCut(int i, double s) { if (i < 0 || i >= _cuts.Length) return; _cuts[i] = Math.Clamp(s, Sp.Face0 + 10, Sp.Face1 - 10); Changed?.Invoke(); }
    public int ZoneAt(double s) { var b = Borders(); for (int i = 0; i + 1 < b.Count; i++) if (s <= b[i + 1]) return i; return Math.Max(0, b.Count - 2); }

    /// <summary>Një shufër në prerje: vendi anash, thellësia dhe cila shufër është.</summary>
    public readonly record struct Dot(string Id, int Index, double V, double Zr, double Dz, bool Top, int Dia, string Nr, string Part);
    public List<Dot> DotsAt(double s) => DotsAt(s, _bars);
    List<Dot> DotsAt(double s, List<HandBar> bars)
    {
        var res = new List<Dot>(); var sp = Ln.SpanAt(s); var lanes = BeamHand.Lanes(Ln, bars, Cover, _r);
        for (int k = 0; k < bars.Count; k++)
        {
            var b = bars[k]; var q = BeamHand.Path(Ln, b); var seen = new List<double>();
            for (int i = 1; i < q.Count; i++)
            {
                double a = Math.Min(q[i - 1].S, q[i].S), c = Math.Max(q[i - 1].S, q[i].S); if (c - a < 1 || s < a - 0.5 || s > c + 0.5) continue;
                double t = (s - q[i - 1].S) / (q[i].S - q[i - 1].S), zr = q[i - 1].Y + (q[i].Y - q[i - 1].Y) * t - sp.Off; if (seen.Any(z => Math.Abs(z - zr) < 5)) continue; seen.Add(zr);
                bool top = zr > -sp.H / 2; for (int j = 0; j < lanes[k].Count; j++) res.Add(new(b.Id, j, lanes[k][j], zr, top ? -zr : sp.H + zr, top, b.Dia, b.Mark, b.Part));
            }
        }
        return res;
    }
    /// <summary>Shufra e një prerjeje lëviz anash (mm nga aksi i traut).</summary>
    public bool MoveDot(string id, int index, double v, bool live = false)
    {
        Bar = id;
        return Edit($"shufra {Num.Cm(Math.Abs(v))} cm nga aksi", (h, b) =>
        {
            int k = h.Bars!.IndexOf(b); var lanes = BeamHand.Lanes(Ln, h.Bars, Cover, _r)[k]; if (index >= lanes.Count) return;
            double w = BeamHand.MinB(Ln, Info(b).S0, Info(b).S1) / 2 - Cover - HoopDia(Sp) - b.Dia / 2.0; lanes[index] = Math.Clamp(v, -w, w); b.V = lanes.OrderBy(x => x).ToList(); b.B = BeamHand.MinB(Ln, Info(b).S0, Info(b).S1); b.Pin = true;
        }, live);
    }
}
