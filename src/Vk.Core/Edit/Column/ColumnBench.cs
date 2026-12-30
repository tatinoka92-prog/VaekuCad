using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Mjetet e tavolinës "Armimi" të kolonave.</summary>
public enum ColTool { Select, Bar, Loop, Poly, Tie, Zone }

/// <summary>Një gjendje për zbrapsjen: kati, vlerat e tij, katet e tjera të paruajtura dhe prerja.</summary>
public sealed record ColState(string Ref, Dictionary<string, string> Values, ColumnCarry? Carry, SectionBars? Sb);

/// <summary>Propozimi i programit kur një shufër nuk mbahet ose dy të mbajtura janë larg: shufrat e reja (kur duhen) dhe stafat.</summary>
public sealed record ColProposal(string Text, List<HandDot>? Dots, List<HandTie> Ties, List<Hoop> Hoops, List<P2> Bars);

/// <summary>
/// Tavolina e punës "Armimi" e një kolone (Urimi: "te zgjedh nje seksion … i ndryshoj armimin , mund te vizatoj hekura mund te shtoj
/// stafa … ne vertikalet"): kati i zgjedhur në lartësi dhe prerja e tij e madhe, ku shufrat vihen mbi vijën e stafës dhe stafat
/// vizatohen duke klikuar shufrat. Ndryshimet janë vlera të panelit (<see cref="EditSession"/>): prerja rivizatohet menjëherë, kolona
/// riarmohet dhe kontrollohet pas <see cref="Edited"/>.
/// </summary>
public sealed partial class ColumnBench
{
    readonly Urim _r;
    readonly ColumnGroup? _g;
    readonly List<ColState> _undo = new(), _redo = new();
    readonly Status[] _states; readonly bool[] _own;

    public VkProject P { get; }
    public ColumnStack S { get; }
    public int I { get; }
    public Storey St => S.Storeys[I];
    public Section Sec => St.Sec;
    /// <summary>Shenja e katit te paneli ("kolonë:id").</summary>
    public string Ref { get; }
    public string Mark { get; }
    /// <summary>Sa kolona ka tipi para ndryshimit.</summary>
    public int Copies { get; }
    public ColumnPanelData? D { get; }
    public double Cover { get; }
    /// <summary>Ø i stafave të katit.</summary>
    public int Dst { get; }
    /// <summary>Horizontalja e pamjes në lartësi është v-ja e prerjes (faqja e gjerë).</summary>
    public bool AlongV { get; }
    /// <summary>Pse nuk ndryshohet armimi (p.sh. vjen nga Revit); bosh = ndryshohet.</summary>
    public string Locked { get; } = "";
    public Dictionary<string, string> Values { get; private set; }
    public IReadOnlyDictionary<string, string> Auto { get; }
    /// <summary>Katet e tjera të së njëjtës kolonë me ndryshime të paruajtura.</summary>
    public ColumnCarry? Carry { get; }
    /// <summary>Prerja e tanishme: shufrat me Ø-në e tyre dhe stafat.</summary>
    public SectionBars Sb { get; private set; }
    public string Message { get; private set; } = "";
    /// <summary>Rritet me çdo ndryshim të prerjes.</summary>
    public int Version { get; private set; }
    /// <summary>Kolona ende nuk është riarmuar me ndryshimin e fundit: pamja në lartësi dhe kontrolli janë të mëparshmet.</summary>
    public bool Waiting { get; private set; }
    public event Action? Changed;
    /// <summary>Vlerat ndryshuan: kolona duhet riarmuar me <see cref="Values"/>.</summary>
    public event Action? Edited;
    /// <summary>Zbrapsja e çon punën te një kat tjetër i kolonës.</summary>
    public event Action<ColState>? Jump;

    ColumnBench(VkProject p, ColumnStack s, int i, ColumnGroup? g, EditSession es, Urim r, IReadOnlyList<ElementCheck> checks)
    {
        P = p; _live = es.Live; _typeAxes = es.TypeAxes; S = s; I = i; _g = g; Ref = es.Ref; Mark = es.TypeMark.Length > 0 ? es.TypeMark : g?.Mark ?? s.Mark; Copies = Math.Max(1, es.TypeAxes.Count); D = es.View.Column; Values = new(es.Values); Auto = new Dictionary<string, string>(es.Auto); Carry = es.Pending;
        Cover = p.Info.CoverColumn; Dst = D is { StirrupDia: > 0 } d ? d.StirrupDia : r.StirrupDia; _r = r.WithStirrup(Dst); AlongV = ColumnSheet.ViewAlongV(s);
        if (St.Long.Concat(St.Stirrups).Any(x => x.Origin is not ("auto" or "dore"))) Locked = "Armimi i kësaj kolone vjen nga Revit: ndryshohet në Revit.";
        else if (Sec.Steel is not null) Locked = "Kolonë çelik–beton: shufrat dhe stafat i vendos programi rreth profilit.";
        Sb = D?.Design ?? Read();
        // kufiri i vendosur me dorë: tabela tregon të njëjtin numër si vizatimi
        if (D is { } pd && Middle is { } mid) for (int j = 0; j + 1 < pd.Zones.Count; j++) if ((pd.Zones[j].Field == "stafat:mesi") != (pd.Zones[j + 1].Field == "stafat:mesi"))
        { double at = pd.Zones[j].Field == "stafat:mesi" ? mid.Top : mid.Bot; pd.Zones[j] = pd.Zones[j] with { B = at }; pd.Zones[j + 1] = pd.Zones[j + 1] with { A = at }; }
        _states = s.Storeys.Select(t => checks.Where(c => c.Ids.Contains(t.Col.Id)).Select(c => c.Status).DefaultIfEmpty(Status.NoRebar).Max(Rank)).Select(k => k == 2 ? Status.Fail : k == 1 ? Status.NoRebar : Status.Ok).ToArray();
        _own = s.Storeys.Select(t => p.Manual.For(Columns.BaseMark(t.Col.Mark), s.Where, t.BaseName) is not null).ToArray();
        Twice = Symmetric = Mirrors(); _dia = Sb.Count > 0 ? Sb.Dia : r.ColumnDia[0];
    }
    static int Rank(Status s) => s == Status.Fail ? 2 : s == Status.NoRebar ? 1 : 0;

    /// <summary>Tavolina e katit që ka hapur paneli; null kur elementi nuk është kolonë.</summary>
    public static ColumnBench? Of(EditSession es, Urim rules)
    {
        if (es.Kind != ColumnDetailer.Kind) return null; var p = es.Current; var r = rules.For(p.Info); var stacks = Columns.Stacks(p, r); var groups = Columns.Group(stacks);
        var s = stacks.FirstOrDefault(x => x.Storeys.Any(t => t.Col.Id == es.Id)); if (s is null) return null;
        var checks = Checker.Run(p, rules, Cat.Column, s.Storeys.Select(t => t.Col.Id).ToHashSet());
        return new ColumnBench(p, s, s.Storeys.FindIndex(t => t.Col.Id == es.Id), groups.FirstOrDefault(g => g.Members.Contains(s)), es, r, checks);
    }

    /// <summary>Prerja e lexuar nga hekurat e modelit (armimi i Revit-it).</summary>
    SectionBars Read()
    {
        var bars = Columns.BarsAt(S, St, Columns.CutZ(St, _r)).ToList(); if (bars.Count == 0) return new SectionBars(_r.ColumnDia[0], new List<P2>(), new List<Hoop>());
        var dia = bars.Select(b => (int)Math.Round(b.Dia)).ToList(); int main = dia.GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key; var hoops = new List<Hoop>(); var seen = new HashSet<string>();
        foreach (var x in St.Stirrups)
        {
            var q = Loc(x); if (q.Count < 2 || !seen.Add(string.Join(";", q.Select(c => $"{c.X:0},{c.Y:0}")))) continue; hoops.Add(q.Count == 2 ? Rules.Hoop.Tie(q[0], q[1], (main + Dst) / 2.0) : Restraint.FromPolyline(q));
        }
        return new SectionBars(main, bars.Select(b => b.At).ToList(), hoops) { Each = dia.All(d => d == main) ? null : dia };
    }
    List<P2> Loc(RebarSet x) { var q = x.Curve.Select(c => { var l = S.Local(c); return new P2(l.X, l.Y); }).ToList(); if (q.Count > 2 && (q[0] - q[^1]).Len < 1) q.RemoveAt(q.Count - 1); return q; }

    // ================================================================== gjendja

    public bool HandBars => Values.ContainsKey(ColumnHand.KeyBars);
    public bool HandTies => Values.ContainsKey(ColumnHand.KeyTies);
    public Status State(int i) => _states[i];
    /// <summary>Kati ka armim me dorë (edhe i paruajtur).</summary>
    public bool HandAt(int i) => i == I ? Values.Any(v => !EditSession.Meta(v.Key)) : _own[i];
    /// <summary>"PERDHE · 60×60 · 12Ø20" për rreshtin e katit te lista.</summary>
    public string StoreyText(int i) { var t = S.Storeys[i]; string bars = i == I ? Sb.Text : string.Join(" + ", t.Main.GroupBy(x => x.Dia).OrderByDescending(g => g.Key).Select(g => $"{g.Sum(x => x.Count)}Ø{Num.F(g.Key)}")); return $"{ColumnPanel.Sec(t.Sec)}{(bars.Length > 0 && bars[0] != '0' ? " · " + bars : "")}"; }

    /// <summary>Shufrat e zgjedhura (numrat te <see cref="SectionBars.Pos"/>), stafa dhe zona e zgjedhur.</summary>
    public IReadOnlyCollection<int> Picked => _sel;
    public int? Loop { get; private set; }
    public int? Zone { get; private set; }
    readonly SortedSet<int> _sel = new();
    public void Clear() { _sel.Clear(); Loop = null; Zone = null; Touch(); }
    void Touch() => Changed?.Invoke();
    bool Say(string s) { Message = s; Touch(); return false; }

    /// <summary>Prerja është simetrike ndaj dy akseve të saj.</summary>
    public bool Symmetric { get; }
    /// <summary>Ndryshimi bëhet njësoj në të dy anët e prerjes.</summary>
    public bool Twice { get; set; }
    bool Mirrors()
    {
        if (Sec.Kind == ShapeKind.Circle) return true; if (Sec.Hollow) return false; var c = Sec.Bounds.Center;
        return Sec.Outline.All(q => Folds.All(f => Sec.Outline.Any(o => (o - (c + f(q - c))).Len < 3)));
    }
    static readonly Func<P2, P2>[] Folds = { q => new P2(-q.X, q.Y), q => new P2(q.X, -q.Y), q => new P2(-q.X, -q.Y) };
    P2 Fold(int f, P2 q) { var c = Sec.Bounds.Center; return c + Folds[f](q - c); }

    /// <summary>
    /// Vlerat që shkruan paneli djathtas: shufrat me numër tjetër i heqin ato të vendosura një nga një, forma e stafave heq stafat e
    /// vizatuara. Kur ndryshon vetëm diametri, vizatimi mbetet: të gjitha shufrat marrin Ø-në e re.
    /// </summary>
    public void FromPanel(IReadOnlyDictionary<string, string> vals)
    {
        Message = ""; var v = new Dictionary<string, string>(vals); bool Diff(string k) => v.GetValueOrDefault(k) != Values.GetValueOrDefault(k) && v.ContainsKey(k);
        foreach (var k in new[] { EditSession.Scope, EditSession.TypeKey, EditSession.CopyKey }) if (!v.ContainsKey(k) && Values.TryGetValue(k, out var x)) v[k] = x;
        if (Diff("gjatësor") && (HandBars || HandTies) && SameCount(v["gjatësor"], out int dia))
        {
            if (HandBars) { v[ColumnHand.KeyBars] = ColumnHand.Write(Dots().Select(d => d with { Dia = dia })); if (Values.TryGetValue("gjatësor", out var old)) v["gjatësor"] = old; else v.Remove("gjatësor"); }
            Message = $"Të gjitha shufrat → Ø{dia}";
        }
        else if (Diff("gjatësor") || Diff("seksioni")) { if (Diff("gjatësor")) v.Remove(ColumnHand.KeyBars); v.Remove(ColumnHand.KeyTies); }
        if (Diff("forma") || Diff("këmbë b") || Diff("këmbë h")) v.Remove(ColumnHand.KeyTies);
        Commit(v, null);
    }

    /// <summary>"3x4Ø20" ose "10Ø20" ka po aq shufra sa prerja tani.</summary>
    bool SameCount(string text, out int dia)
    {
        var q = text.Split('Ø'); dia = 0; if (q.Length != 2 || !int.TryParse(q[1], out dia)) return false;
        var n = q[0].Split('x'); if (n.Any(x => !int.TryParse(x, out _))) return false; var k = n.Select(int.Parse).ToArray(); return (k.Length == 2 ? 2 * (k[0] + k[1]) - 4 : k[0]) == Sb.Count;
    }

    ColState Now() => new(Ref, new(Values), Carry, Sb);
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public void Undo() => Step(_undo, _redo);
    public void Redo() => Step(_redo, _undo);
    void Step(List<ColState> from, List<ColState> to)
    {
        if (from.Count == 0) return; Cancel(); var s = from[^1]; from.RemoveAt(from.Count - 1); to.Add(Now()); if (s.Ref != Ref) { Jump?.Invoke(s); return; }
        Values = new(s.Values); if (s.Sb is not null) Sb = s.Sb; _sel.Clear(); Loop = null; Message = ReferenceEquals(from, _undo) ? "U kthye ndryshimi i fundit." : "U bë sërish."; Fresh(); Edited?.Invoke();
    }
    void Fresh() { Version++; Waiting = true; _prop = null; _propFor = -1; Touch(); }

    void Commit(Dictionary<string, string> v, SectionBars? sb)
    {
        if (v.Count == Values.Count && v.All(kv => Values.TryGetValue(kv.Key, out var x) && x == kv.Value)) { Touch(); return; }
        _undo.Add(Now()); if (_undo.Count > 200) _undo.RemoveAt(0); _redo.Clear(); Values = v; if (sb is not null) Sb = sb; Fresh(); Edited?.Invoke();
    }

    /// <summary>Shenja e panelit për katin i të kësaj kolone.</summary>
    public string RefOf(int i) => $"{ColumnDetailer.Kind}:{S.Storeys[i].Col.Id}";
    /// <summary>
    /// E njëjta kolonë pas rillogaritjes ose te një kat tjetër: zbrapsja, mjeti dhe zgjedhja mbeten. Pas ruajtjes (<paramref name="saved"/>)
    /// zbrapsja mbetet vetëm brenda katit të hapur: katet e tjera janë tashmë pjesë e projektit.
    /// </summary>
    public void Adopt(ColumnBench was, bool saved = false)
    {
        if ((was.S.At - S.At).Len > 1) return; _undo.AddRange(saved ? was._undo.AsEnumerable().Reverse().TakeWhile(x => x.Ref == Ref).Reverse() : was._undo); _redo.AddRange(saved ? was._redo.AsEnumerable().Reverse().TakeWhile(x => x.Ref == Ref).Reverse() : was._redo); _tool = was._tool; _dia = was._dia; if (Symmetric && was.Symmetric) Twice = was.Twice;
        if (was.Ref != Ref) return; Zone = was.Zone is { } z && D is { } d && z < d.Zones.Count ? z : null; 
        foreach (int k in was._sel) if (Near(was.Sb.Pos[k], 6) is >= 0 and var j) _sel.Add(j);
        foreach (int k in was._picks) if (Near(was.Sb.Pos[k], 6) is >= 0 and var j) _picks.Add(j); if (_picks.Count != was._picks.Count) _picks.Clear();
        if (was.Loop is { } h && h < was.Sb.Hoops.Count) { var c = was.Sb.Hoops[h]; int f = Sb.Hoops.ToList().FindIndex(x => SameHoop(c, x)); if (f >= 0) Loop = f; }
    }

    // ================================================================== për çfarë vlen

    public static readonly string[] Scopes = { EditSession.ColOne, EditSession.ColSame, EditSession.ColAll };
    public string Scope { get => Values.GetValueOrDefault(EditSession.Scope, EditSession.ColOne); set { var v = new Dictionary<string, string>(Values) { [EditSession.Scope] = value }; Commit(v, null); } }
    /// <summary>Ndryshimi vlen për të gjitha kolonat e tipit.</summary>
    public bool WholeType { get => Values.GetValueOrDefault(EditSession.TypeKey, "").StartsWith(EditSession.TypeAll); set { var v = new Dictionary<string, string>(Values); if (value) v[EditSession.TypeKey] = $"{EditSession.TypeAll} {Mark} ({Copies} kolona)"; else v.Remove(EditSession.TypeKey); Commit(v, null); } }
    /// <summary>A e merr kati i ndryshimin sipas shtrirjes së zgjedhur.</summary>
    public bool InScope(int i) => i == I || Scope == EditSession.ColAll || Scope == EditSession.ColSame && D is { } d && d.SameLevels.Contains(S.Storeys[i].BaseName);

    // ================================================================== shufrat

    /// <summary>Ø i shufrës që vihet; kur janë zgjedhur shufra, Ø e tyre.</summary>
    public int DrawDia { get => _tool == ColTool.Select && _sel.Count > 0 ? Sb.DiaOf(_sel.Min) : _dia; set { if (_tool == ColTool.Select && _sel.Count > 0) SetDia(value); else { _dia = value; Touch(); } } }
    int _dia;
    public IEnumerable<int> Dias => _r.ColumnDia.Concat(_r.ColumnDiaExtra).Concat(new[] { 14, 16 }).Append(_dia).Append(Sb.Dia).Distinct().Where(d => d >= 12).OrderBy(d => d);

    List<HandDot> Dots() => ColumnHand.DotsOf(Sec, Sb, Cover, Dst);
    List<List<P2>> Lines(double dia) => Sec.BarLines(Cover + Dst + dia / 2);
    int Near(P2 q, double tol) { int b = -1; double at = tol; for (int k = 0; k < Sb.Count; k++) { double d = (Sb.Pos[k] - q).Len; if (d <= at) { at = d; b = k; } } return b; }
    /// <summary>Shufrat e tjera që ndryshojnë bashkë me k (ana tjetër e prerjes).</summary>
    List<int> Twins(int k) => !Twice ? new() : Enumerable.Range(0, 3).Select(f => Near(Fold(f, Sb.Pos[k]), 8)).Where(j => j >= 0 && j != k).Distinct().ToList();
    /// <summary>Shufra e qoshes: aty kthehet stafa e jashtme (EC2 9.5.2(4)), prandaj nuk lëviz dhe nuk fshihet.</summary>
    public bool IsCorner(int k)
    {
        var l = Lines(Sb.DiaOf(k))[0]; int n = l.Count;
        for (int i = 0; i < n; i++) { var u = (l[i] - l[(i + n - 1) % n]).Unit; var v = (l[(i + 1) % n] - l[i]).Unit; if (Math.Asin(Math.Clamp(u.Cross(v), -1, 1)) * 180 / Math.PI > 30 && (l[i] - Sb.Pos[k]).Len < 8) return true; }
        return false;
    }

    /// <summary>Shkruan shufrat e reja; stafat e vizatuara ndjekin shufrat e tyre (<paramref name="map"/>: numri i vjetër → i ri, −1 = u hoq).</summary>
    bool PutBars(List<HandDot> dots, Func<int, int>? map)
    {
        if (Locked.Length > 0) return Say(Locked); if (dots.Count < 4) return Say("Kolona ka të paktën 4 shufra.");
        var v = new Dictionary<string, string>(Values) { [ColumnHand.KeyBars] = ColumnHand.Write(dots) }; foreach (var k in new[] { "gjatësor", "forma", "këmbë b", "këmbë h" }) v.Remove(k);
        if (HandTies)
        {
            var ties = new List<HandTie>(); int lost = 0;
            foreach (var h in Sb.Hoops)
            {
                var at = ColumnHand.Held(Sb, h, Dst); if (at.Count == 0) continue; var to = at.Select(k => map?.Invoke(k) ?? k).ToList();
                if (to.All(k => k >= 0)) ties.Add(new HandTie(h.Open ? 'C' : 'M', to.Select(k => dots[k].F).ToList())); else lost++;
            }
            v[ColumnHand.KeyTies] = ColumnHand.Write(ties); if (lost > 0) Message = lost == 1 ? "U hoq edhe stafa që mbante shufrën." : $"U hoqën edhe {lost} stafa që mbanin shufrat.";
        }
        return PutAll(v);
    }
    bool PutTies(List<HandTie> ties)
    {
        if (Locked.Length > 0) return Say(Locked); var v = new Dictionary<string, string>(Values) { [ColumnHand.KeyTies] = ColumnHand.Write(ties) }; foreach (var k in new[] { "forma", "këmbë b", "këmbë h" }) v.Remove(k); return PutAll(v);
    }
    bool PutAll(Dictionary<string, string> v)
    {
        var plain = Sb with { Hoops = Sb.Hoops.Where(ColumnHand.IsOuter).ToList() };
        Commit(v, ColumnHand.Apply(Sec, plain, v.GetValueOrDefault(ColumnHand.KeyBars, ""), v.GetValueOrDefault(ColumnHand.KeyTies, ""), Cover, _r, m => Message = m)); return true;
    }
    HandDot Dot(P2 at, int dia) { var p = Section.Nearest(Lines(dia), at); var f = ColumnHand.Rel(Sec, p, dia, Cover, Dst); return new HandDot(Math.Round(f.X, 4), Math.Round(f.Y, 4), dia); }
    bool Free(P2 p, double dia, IEnumerable<int>? but = null) { var no = but?.ToHashSet() ?? new(); return Enumerable.Range(0, Sb.Count).All(k => no.Contains(k) || (Sb.Pos[k] - p).Len >= (Sb.DiaOf(k) + dia) / 2 + 5); }

    /// <summary>Vendet ku hyn shufra e re: ajo e klikuar dhe pasqyrat e saj.</summary>
    List<P2> Seats(P2 q)
    {
        var p = Snap(q, _dia, null); var res = new List<P2> { p }; if (Twice) for (int f = 0; f < 3; f++) { var m = Section.Nearest(Lines(_dia), Fold(f, p)); if (res.All(x => (x - m).Len > 12)) res.Add(m); } return res;
    }
    public bool AddBar(P2 q)
    {
        var at = Seats(q); if (!Free(at[0], _dia)) return Say("Aty ka tashmë një shufër."); at = at.Where((p, i) => i == 0 || Free(p, _dia)).ToList();
        Message = at.Count > 1 ? $"+ {at.Count} shufra Ø{_dia} (simetrike)" : $"+ shufër Ø{_dia}"; return PutBars(Dots().Concat(at.Select(p => Dot(p, _dia))).ToList(), null);
    }
    /// <summary>Zhvendos shufrën k te q (dhe pasqyrat e saj); shufra mbetet mbi vijën e stafës.</summary>
    public bool MoveBar(int k, P2 q) => MoveTo(k, Snap(q, Sb.DiaOf(k), k));
    bool MoveTo(int k, P2 to)
    {
        if (IsCorner(k)) return Say("Shufra e qoshes mbetet: stafa e jashtme kthehet rreth saj."); if ((to - Sb.Pos[k]).Len < 2) { Touch(); return true; }
        var put = new Dictionary<int, P2> { [k] = to }; if (Twice) for (int f = 0; f < 3; f++) { int j = Near(Fold(f, Sb.Pos[k]), 8); if (j >= 0 && !put.ContainsKey(j) && !IsCorner(j)) put[j] = Section.Nearest(Lines(Sb.DiaOf(j)), Fold(f, to)); }
        foreach (var (j, p) in put) if (!Free(p, Sb.DiaOf(j), put.Keys) || put.Any(o => o.Key != j && (o.Value - p).Len < Sb.DiaOf(j) + 5)) return Say("Aty ka tashmë një shufër.");
        var dots = Dots(); foreach (var (j, p) in put) dots[j] = Dot(p, Sb.DiaOf(j)); Message = put.Count > 1 ? $"U zhvendosën {put.Count} shufra (simetrike)" : "Shufra u zhvendos"; return PutBars(dots, null);
    }
    void SetDia(int d)
    {
        var all = _sel.Concat(_sel.SelectMany(Twins)).ToHashSet(); var dots = Dots(); foreach (int k in all) dots[k] = Dot(Sb.Pos[k], d); _dia = d; Message = $"{all.Count} shufra → Ø{d}"; PutBars(dots, null);
    }
    /// <summary>Shufrat mes qosheve në largësi të barabarta; prerja rrethore: të gjitha njësoj.</summary>
    public bool Spread()
    {
        if (Locked.Length > 0) return Say(Locked); var dots = Dots(); var l0 = Lines(Sb.Dia)[0]; double tot = Geo.Perimeter(l0);
        var ring = Enumerable.Range(0, Sb.Count).Where(k => !Sec.Hollow || !SectionDesign.InnerRing(Sec, Sb.Pos[k])).Select(k => (K: k, T: Geo.PerimeterParam(l0, Sb.Pos[k]))).OrderBy(x => x.T).ToList();
        // te L, T dhe + mbeten në vend edhe shufrat te qoshet e stafave të krahëve: përballë tyre kthehen stafat
        var outer = Sb.Hoops.Where(h => ColumnHand.IsOuter(h) && !h.Round).ToList(); bool Arm(int k) => outer.Count > 1 && outer.Any(h => Restraint.IsHeld(Sb.Pos[k], Sb.DiaOf(k), new[] { h }, Dst));
        var fix = ring.Where(x => IsCorner(x.K) || Arm(x.K)).ToList(); if (fix.Count == 0) fix = ring.Take(1).ToList();
        for (int i = 0; i < fix.Count; i++)
        {
            var a = fix[i]; var b = fix[(i + 1) % fix.Count]; double len = b.T - a.T; if (len <= 1e-6) len += tot; int from = ring.FindIndex(x => x.K == a.K), n = 0; for (int j = from + 1; ring[j % ring.Count].K != b.K; j++) n++;
            for (int j = 1; j <= n; j++) { int k = ring[(from + j) % ring.Count].K; dots[k] = Dot(Along(l0, a.T + len * j / (n + 1)), Sb.DiaOf(k)); }
        }
        Message = "Shufrat u vunë në largësi të barabarta."; return PutBars(dots, null);
    }
    static P2 Along(IReadOnlyList<P2> poly, double t)
    {
        double tot = Geo.Perimeter(poly); t = (t % tot + tot) % tot; for (int i = 0; i < poly.Count; i++) { var a = poly[i]; var v = poly[(i + 1) % poly.Count] - a; if (t <= v.Len) return a + v.Unit * t; t -= v.Len; } return poly[0];
    }

    // ================================================================== stafat

    /// <summary>Emri i stafës: forma dhe përmasat nga jashtë ("E mbyllur 54×20").</summary>
    public string HoopName(Hoop h)
    {
        var b = Geo.BoundsOf(h.Corners); string a = Num.Cm(b.W + Dst), c = Num.Cm(b.H + Dst); if (h.Round) return $"Rrethore Ø{Num.Cm(2 * h.Radius + Dst)}"; if (h.Open) return $"C {Num.Cm((h.Corners[1] - h.Corners[0]).Len + Dst)}";
        bool box = h.Corners.Count == 4 && Geo.IsOrtho(h.Corners.ToList(), 2); return h.Kind == "ovale" ? $"Ovale {a}×{c}" : box ? $"{(ColumnHand.IsOuter(h) ? "E jashtme" : "E mbyllur")} {a}×{c}" : $"{(ColumnHand.IsOuter(h) ? "E jashtme" : h.Corners.Count == 4 ? "Romb" : $"Me {h.Corners.Count} kënde")} {a}×{c}";
    }
    RebarSet? SetOf(Hoop h) => St.Stirrups.FirstOrDefault(x => { var q = Loc(x); return h.Round ? x.Shape is "rreth" or "spirale" : h.Corners.All(c => q.Any(y => (y - c).Len < 5)) && q.Count <= h.Corners.Count + 1; });
    /// <summary>Gjatësia e prerë e stafës (mm); 0 = ende pa u llogaritur.</summary>
    public double HoopLen(Hoop h) => SetOf(h) is { } x ? (x.BarLength > 0 ? x.BarLength : x.Length) : 0;
    int Nr(RebarSet x)
    {
        if (_g is null) return 0; var rep = _g.Rep.Storeys.Count > I ? _g.Rep.Storeys[I] : St; int k = St.Stirrups.IndexOf(x); var same = k >= 0 ? (k < rep.Stirrups.Count ? rep.Stirrups[k] : null) : (k = St.Long.IndexOf(x)) >= 0 && k < rep.Long.Count ? rep.Long[k] : null;
        return same is not null && _g.PosOf.TryGetValue(same, out int n) ? n : 0;
    }

    static bool SameHoop(Hoop a, Hoop b) => a.Corners.Count == b.Corners.Count && a.Corners.All(q => b.Corners.Any(y => (y - q).Len < 6));
    List<HandTie> Ties() => ColumnHand.TiesOf(Sec, Sb, Cover, Dst);
    static bool SameTie(HandTie a, HandTie b) => a.Kind == b.Kind && a.At.Count == b.At.Count && a.At.All(p => b.At.Any(q => (p - q).Len < 0.02));
    bool AddTie(char kind, IReadOnlyList<int> bars)
    {
        var dots = Dots(); HandTie T(IEnumerable<int> b) => new(kind, b.Select(k => dots[k].F).ToList()); var all = Ties(); var t = T(bars); if (all.Any(x => SameTie(x, t))) return Say("Kjo stafë është tashmë.");
        // stafa kalon vetëm nëpër beton: jo jashtë prerjes (L, T, +) dhe jo nëpër boshllëk
        bool InConcrete(IReadOnlyList<int> b) => ColumnHand.InConcrete(Sec, ColumnHand.Build(t, b.Select(k => (Sb.Pos[k], (double)Sb.DiaOf(k))).ToList(), Dst, Sec, Cover));
        if (!InConcrete(bars)) return Say("Stafa del jashtë betonit: lidh shufra që kanë beton mes tyre."); all.Add(t); int n = 1;
        if (Twice) for (int f = 0; f < 3; f++) { var m = bars.Select(k => Near(Fold(f, Sb.Pos[k]), 8)).ToList(); if (m.Any(k => k < 0) || !InConcrete(m)) continue; var u = T(m); if (all.Any(x => SameTie(x, u))) continue; all.Add(u); n++; }
        Message = n > 1 ? $"+ {n} stafa (simetrike)" : kind == 'C' ? "+ stafë C" : "+ stafë e mbyllur"; bool ok = PutTies(all); return ok;
    }
    /// <summary>
    /// Katër shufrat e një stafe drejtkëndëshe nga dy të klikuara: qoshet përballë, ose dy shufra të së njëjtës faqe (stafa shkon deri te
    /// faqja tjetër). null = te një qoshe nuk ka shufër.
    /// </summary>
    List<int>? Box4(int a, int b)
    {
        var p = Sb.Pos[a]; var q = Sb.Pos[b]; double tol = 14; if (a == b) return null; bool row = Math.Abs(p.Y - q.Y) < tol, col = Math.Abs(p.X - q.X) < tol; int c, d;
        int Far(P2 s, bool alongY) { int best = -1; double at = 60; for (int k = 0; k < Sb.Count; k++) { double off = alongY ? Math.Abs(Sb.Pos[k].X - s.X) : Math.Abs(Sb.Pos[k].Y - s.Y), len = alongY ? Math.Abs(Sb.Pos[k].Y - s.Y) : Math.Abs(Sb.Pos[k].X - s.X); if (off < tol && len > at) { at = len; best = k; } } return best; }
        if (row || col) { c = Far(q, row); d = Far(p, row); return c < 0 || d < 0 || c == d ? null : new() { a, b, c, d }; }
        c = Near(new P2(q.X, p.Y), tol); d = Near(new P2(p.X, q.Y), tol); return c < 0 || d < 0 ? null : new() { a, c, b, d };
    }
    /// <summary>Shufrat e rombit: në mes të çdo faqeje; kur në mes janë dy shufra, tetëkëndësh. null = faqet nuk kanë shufra në mes.</summary>
    List<int>? Diamond()
    {
        var b = Geo.BoundsOf(Lines(Sb.Dia)[0]); var c = b.Center; var res = new List<int>();
        foreach (var (n, t) in new[] { (new P2(0, -1), new P2(1, 0)), (new P2(1, 0), new P2(0, 1)), (new P2(0, 1), new P2(-1, 0)), (new P2(-1, 0), new P2(0, -1)) })
        {
            double reach = Math.Abs(n.X) * b.W / 2 + Math.Abs(n.Y) * b.H / 2, half = Math.Abs(t.X) * b.W / 2 + Math.Abs(t.Y) * b.H / 2;
            var face = Enumerable.Range(0, Sb.Count).Where(k => (Sb.Pos[k] - c).Dot(n) > reach - 15).Select(k => (K: k, T: (Sb.Pos[k] - c).Dot(t) / half)).Where(x => Math.Abs(x.T) < 0.75).OrderBy(x => x.T).ToList(); if (face.Count == 0) return null;
            var mid = face.OrderBy(x => Math.Abs(x.T)).First(); if (Math.Abs(mid.T) < 0.12) { res.Add(mid.K); continue; }
            var lo = face.Where(x => x.T < 0).ToList(); var hi = face.Where(x => x.T > 0).ToList(); if (lo.Count == 0 || hi.Count == 0) { res.Add(mid.K); continue; } res.Add(lo[^1].K); res.Add(hi[0].K);
        }
        return res;
    }
    /// <summary>"4 këmbë": stafa të brendshme rreth çifteve të shufrave në të dy drejtimet.</summary>
    public bool Pairs()
    {
        if (Locked.Length > 0) return Say(Locked); Message = "Stafa të brendshme rreth çifteve të shufrave.";
        var auto = ColumnHand.Auto(Sec, Sb with { Hoops = Sb.Hoops.Where(ColumnHand.IsOuter).ToList() }, Cover, _r); return PutTies(ColumnHand.TiesOf(Sec, Sb with { Hoops = auto }, Cover, Dst));
    }

    // ================================================================== mbajtja dhe propozimi

    public double MaxGap => Eurocode.MaxRestrainedDistance(_r.Class);
    bool HeldIn(SectionBars b, int k) => Restraint.IsHeld(b.Pos[k], b.DiaOf(k), b.Hoops, Dst);
    /// <summary>Shufrat që nuk i mban asnjë stafë.</summary>
    public List<int> Loose() => Enumerable.Range(0, Sb.Count).Where(k => !HeldIn(Sb, k)).ToList();
    /// <summary>Largësitë mes shufrave të mbajtura mbi kufirin (EC8 5.4.3.2.2(11) / 5.5.3.2.2(12)).</summary>
    public List<(P2 A, P2 B, double Len)> Wide() => WideIn(Sb);
    List<(P2 A, P2 B, double Len)> WideIn(SectionBars b) => Restraint.Gaps(Sec, Enumerable.Range(0, b.Count).Where(k => HeldIn(b, k)).Select(k => b.Pos[k])).Where(g => g.Len > MaxGap + 5).ToList();

    ColProposal? _prop; int _propFor = -1;
    /// <summary>Çfarë propozon programi për prerjen e tanishme; null kur shufrat mbahen siç duhet.</summary>
    public ColProposal? Proposal { get { if (_propFor != Version) { _propFor = Version; _prop = Locked.Length > 0 || Sb.Count < 4 ? null : Propose(); } return _prop; } }
    ColProposal? Propose()
    {
        var wide = Wide(); var held = Enumerable.Range(0, Sb.Count).Where(k => HeldIn(Sb, k)).Select(k => Sb.Pos[k]).ToList(); bool far = Loose().Any(k => held.Count == 0 || held.Min(q => (q - Sb.Pos[k]).Len) > 155); if (wide.Count == 0 && !far) return null;
        ColProposal? Make(SectionBars b, List<HandDot>? dots, List<P2> bars)
        {
            var auto = ColumnHand.Auto(Sec, b, Cover, _r); var add = auto.Where(h => !b.Hoops.Any(x => SameHoop(x, h))).ToList(); if (add.Count == 0 && bars.Count == 0) return null; var full = b with { Hoops = auto }; if (WideIn(full).Count >= wide.Count && wide.Count > 0) return null;
            string s = string.Join(" dhe ", new[] { bars.Count > 0 ? $"{bars.Count} shufra Ø{b.MinDia}" : "", add.Count == 0 ? "" : add.Count == 1 ? $"stafë {HoopName(add[0]).ToLowerInvariant()}" : $"{add.Count} stafa" }.Where(x => x.Length > 0));
            return new ColProposal("+ " + s, dots, ColumnHand.TiesOf(Sec, full, Cover, Dst), add, bars);
        }
        if (Make(Sb, null, new()) is { } p) return p;
        // të gjitha mbahen, por janë larg: duhen shufra ndërmjet tyre
        var dots1 = Dots(); var line = Lines(Sb.MinDia); var seats = new List<P2>(); foreach (var g in wide) { int n = (int)Math.Ceiling(g.Len / MaxGap - 0.03) - 1; for (int i = 1; i <= n; i++) seats.Add(Section.Nearest(line, g.A + (g.B - g.A) * ((double)i / (n + 1)))); }
        if (seats.Count == 0) return null; dots1.AddRange(seats.Select(q => Dot(q, Sb.MinDia))); return Make(ColumnHand.Apply(Sec, Sb, ColumnHand.Write(dots1), "", Cover, _r) with { Hoops = Sb.Hoops }, dots1, seats);
    }
    /// <summary>Zbaton propozimin me një klikim.</summary>
    public bool Accept()
    {
        if (Proposal is not { } p) return false; Cancel(); Message = "U zbatua propozimi: " + p.Text[2..]; var v = new Dictionary<string, string>(Values) { [ColumnHand.KeyTies] = ColumnHand.Write(p.Ties) }; foreach (var k in new[] { "forma", "këmbë b", "këmbë h" }) v.Remove(k);
        if (p.Dots is { } d) { v[ColumnHand.KeyBars] = ColumnHand.Write(d); v.Remove("gjatësor"); } return PutAll(v);
    }
    /// <summary>Kthen prerjen (shufrat dhe stafat) te programi; hapat, zonat dhe mbivendosja mbeten.</summary>
    public void ResetSection() { var v = new Dictionary<string, string>(Values); foreach (var k in new[] { ColumnHand.KeyBars, ColumnHand.KeyTies }) v.Remove(k); Message = "Shufrat dhe stafat u kthyen te programi."; Commit(v, null); }

    // ================================================================== zonat e stafave në lartësi

    /// <summary>Kufijtë e zonës së rrallë të katit (kuotat); null kur stafat janë të dendura në gjithë lartësinë.</summary>
    public (double Bot, double Top)? Middle
    {
        get
        {
            if (D is not { } d) return null; int a = d.Zones.FindIndex(z => z.Field == "stafat:mesi"), b = d.Zones.FindLastIndex(z => z.Field == "stafat:mesi"); if (a < 0) return null;
            double lo = a > 0 ? d.Zones[a - 1].Z1 : St.Z0, hi = b + 1 < d.Zones.Count ? d.Zones[b + 1].Z0 : Soffit; lo = Near5(lo); hi = Near5(hi);
            // kufiri i vendosur me dorë tregohet siç u vendos; stafa e fundit e dendur del deri një hap përtej tij
            if (Hand(ColumnHand.KeyBot) is { } x && Math.Abs(St.Z0 + x - lo) <= 210) lo = St.Z0 + x; if (Hand(ColumnHand.KeyTop) is { } y && Math.Abs(Soffit - y - hi) <= 210) hi = Soffit - y; return (lo, hi);
        }
    }
    double Near5(double z) => St.Z0 + Math.Round((z - St.Z0) / 50) * 50;
    double? Hand(string key) => Values.TryGetValue(key, out var t) && double.TryParse(t.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double cm) && cm > 0 ? cm * 10 : null;
    /// <summary>Pjesët e krehrit në lartësi: nga, deri dhe zona e panelit; zonat fqinje me të njëjtin hap bashkohen.</summary>
    public List<(double A, double B, int Zone)> Pieces()
    {
        var res = new List<(double A, double B, int Zone)>(); if (D is not { Zones.Count: > 0 } d) return res;
        for (int i = 0; i < d.Zones.Count; i++)
        {
            var z = d.Zones[i]; if (res.Count > 0 && Math.Abs(d.Zones[res[^1].Zone].S - z.S) < 1) res[^1] = (res[^1].A, z.B, res[^1].Zone); else res.Add((z.A, z.B, i));
        }
        return res;
    }
    double Soffit => St.Z1 - St.JointDepth;
    /// <summary>Vendos kufirin e zonës së dendur poshtë ose lart te kuota z (hapa 5 cm).</summary>
    public bool SetBorder(bool bottom, double z)
    {
        if (Locked.Length > 0) return Say(Locked); double h = Math.Round((bottom ? z - St.Z0 : Soffit - z) / 50) * 50; h = Math.Clamp(h, 100, Math.Max(100, Soffit - St.Z0 - 100)); Message = $"Zona e dendur {(bottom ? "poshtë" : "lart")}: {Num.Cm(h)} cm";
        Commit(new Dictionary<string, string>(Values) { [bottom ? ColumnHand.KeyBot : ColumnHand.KeyTop] = Num.F(h / 10, "0.#") }, null); return true;
    }
    /// <summary>Hapi i stafave të zonës i (cm).</summary>
    public bool SetSpacing(int i, double cm)
    {
        if (Locked.Length > 0) return Say(Locked); if (D is not { } d || i >= d.Zones.Count || cm is < 3 or > 40) return false; var v = new Dictionary<string, string>(Values); string f = d.Zones[i].Field, n = Num.F(cm, "0.#");
        if (!f.StartsWith("stafat:")) v[f] = n; else { var q = (v.GetValueOrDefault("stafat") ?? Shown("stafat")).Split('/'); if (q.Length < 3) return false; q[f.EndsWith("mesi") ? 2 : 1] = n; v["stafat"] = string.Join("/", q); }
        Message = $"{d.Zones[i].Name}: Ø{Dst}/{n}"; Commit(v, null); return true;
    }
    string Shown(string key) => key == "stafat" && D is { } d ? $"Ø{Dst}/{Num.F(d.Zones.Where(z => z.Field == "stafat:kritike").Select(z => z.S).DefaultIfEmpty(100).Min() / 10, "0.#")}/{Num.F(d.Zones.Where(z => z.Field == "stafat:mesi").Select(z => z.S).DefaultIfEmpty(150).Max() / 10, "0.#")}" : Auto.GetValueOrDefault(key, "");
    /// <summary>Mbivendosja mbi soletën poshtë (mm), në shumëfisha të Ø.</summary>
    public bool SetLap(double mm)
    {
        if (Locked.Length > 0) return Say(Locked); if (D is not { HasLap: true, LapLen: > 0, LapDia: > 0 } d) return false; double one = d.LapLen / d.LapDia; int n = (int)Math.Clamp(Math.Round(mm / one), 20, 120); Message = $"Mbivendosja: {n}Ø"; Commit(new Dictionary<string, string>(Values) { ["mbivendosja"] = $"{n}Ø" }, null); return true;
    }
}
