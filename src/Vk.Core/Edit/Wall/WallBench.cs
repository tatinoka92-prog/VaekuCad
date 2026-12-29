using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Mjetet e tavolinës "Armimi" të mureve.</summary>
public enum WallTool { Select, Vert, Hor, Poly, Diag, Opening, Bound, Loop, Tie, Zone }

/// <summary>Hapja e katit me hekurin rreth saj: te dritarja shufrat anash dhe diagonalet, te dera arkitra.</summary>
public sealed record WallHole(int I, WallOpening O, bool Door, int N, int Dia, int Diag, int Bars, int BarDia, int Hoop, double Step, bool Hand)
{
    /// <summary>Mbi derë ka vend për arkitër.</summary>
    public bool Lintel { get; init; }
    /// <summary>Arkitra armohet si tra: dera gjithmonë, dritarja kur forcat ose inxhinieri e kërkojnë.</summary>
    public bool Beam { get; init; }
    public string Size => $"{Num.Cm(O.U1 - O.U0)}×{Num.Cm(O.Z1 - O.Z0)}";
    public string Text => Door ? Lintel ? $"arkitra {Bars}+{Bars}Ø{BarDia} · StØ{Hoop}/{Num.Cm5(Step)}" : "pa arkitër" : (N > 0 ? $"{N}Ø{Dia} në çdo anë" : "pa shufra anash") + (Diag > 0 ? $" · diag. Ø{Diag}" : "") + (Beam ? $" · arkitra {Bars}+{Bars}Ø{BarDia} · StØ{Hoop}/{Num.Cm5(Step)}" : "");
}

/// <summary>
/// Tavolina e punës "Armimi" e një muri (edhe të kafazit ose të bazamentit), kat për kat: rrjeta, koloncinat me rreshtat dhe stafat e tyre,
/// hekuri rreth hapjeve dhe shufrat e vizatuara. Punon mbi kopjen e vet të projektit; ndryshimet kthehen si <see cref="HandWall"/>.
/// </summary>
public sealed partial class WallBench
{
    readonly Urim _r; readonly Walls.Result _res;
    /// <summary>Muri dhe ata që takon: kthesat i armojnë bashkë, ndaj riarmohen bashkë.</summary>
    readonly List<WallStack> _near;
    readonly List<HandWall> _undo = new(), _redo = new(); HandWall _hand; Dictionary<WallStack, WallPlan> _plans; WallPlan? _prog; readonly Dictionary<int, ElementCheck> _checks = new();

    public VkProject P { get; }
    public WallStack S { get; }
    public WallPlan Pl { get; private set; }
    public string Key { get; }
    /// <summary>Pse nuk ndryshohet armimi (vjen nga Revit); bosh = ndryshohet.</summary>
    public string Locked { get; } = "";
    public string Message { get; private set; } = "";
    /// <summary>Rritet me çdo ndryshim të armimit ose të katit.</summary>
    public int Version { get; private set; }
    public event Action? Changed;
    /// <summary>Ndryshimet hyjnë në të gjitha katet ku muri është njësoj, jo vetëm te kati i hapur.</summary>
    public bool WholeWall { get => _all; set { if (_all == value) return; _all = value; Version++; Changed?.Invoke(); } }
    bool _all;

    WallBench(VkProject p, Walls.Result res, WallStack s, HandWall hand, Urim r)
    {
        P = p; _res = res; S = s; _hand = hand; _r = r.Of(s.Els); Key = WallDetailer.Key(s); if (s.Storeys.SelectMany(t => t.Els).Any(e => e.Rebar.Any(x => x.Origin != "auto"))) Locked = "Armimi i këtij muri vjen nga Revit: ndryshohet në Revit.";
        _near = res.Stacks.Where(o => ReferenceEquals(o, s) || s.Joints.Any(j => ReferenceEquals(j.Other, o)) || o.Joints.Any(j => ReferenceEquals(j.Other, s))).ToList();
        _plans = _near.ToDictionary(o => o, o => WallDetailer.Plan(p, res, o, r), (IEqualityComparer<WallStack>)ReferenceEqualityComparer.Instance); Pl = _plans[s]; if (Locked.Length == 0 && s.Storeys.All(t => t.Bars.Count == 0)) Put();
    }

    /// <summary>Hap murin që përmban elementin <paramref name="id"/>. Projekti nuk preket: punohet mbi kopjen e tij.</summary>
    public static WallBench? Open(VkProject src, Urim rules, string id, int? storey = null)
    {
        var r = rules.For(src.Info); var p = RebarEditor.Clone(src, chosen: true); var res = Walls.Build(p, r, pools: false); var s = res.Stacks.FirstOrDefault(x => x.Storeys.Any(t => t.Els.Any(e => e.Id == id))); if (s is null) return null;
        string key = WallDetailer.Key(s); var b = new WallBench(p, res, s, p.Manual.Walls.LastOrDefault(w => w.Key == key)?.Copy() ?? new HandWall { Key = key }, r); b._i = Math.Clamp(storey ?? s.Storeys.FindIndex(t => t.Els.Any(e => e.Id == id)), 0, s.Storeys.Count - 1); b.First(); return b;
    }

    // ================================================================== gjendja

    int _i;
    /// <summary>Kati që po punohet (0 = më i ulëti).</summary>
    public int I => _i;
    public WallLevel L => Pl.Levels[_i];
    public WallStorey St => L.St;
    public string Mark => S.Mark.Length > 0 ? S.Mark : "M";
    public bool Basement => S.Kind == WallKind.Basement;
    /// <summary>Muri nuk ka forca nga analiza: hekuri është minimali i Eurokodit.</summary>
    public bool NoForces => St.Els.All(e => !WallStrength.Known(P, e));
    /// <summary>Armimi me dorë i katit; null = i programit.</summary>
    public HandWallLevel? Hand => HandOf(_i);
    HandWallLevel? HandOf(int i) => _hand.Of(WallDetailer.LevelKey(Pl.Levels[i].St));
    public bool HandAt(int i) => HandOf(i) is { Empty: false };
    public bool Dirty { get; private set; }

    /// <summary>Kati i klikuar te shiriti, te lista ose me PageUp/PageDown.</summary>
    public void GoTo(int i) { if (i < 0 || i >= Pl.Levels.Count) return; var z = Zone; Cancel(); if (i != _i) { _i = i; Unpick(); Z = -1; Same(z); if (Z < 0) First(); Version++; } Message = ""; Changed?.Invoke(); }
    void First() { Z = L.Zones.Count > 0 ? 0 : -1; }
    void Same(WallZone? z) { if (z is not null) Z = L.Zones.FindIndex(o => Alike(o, z)); }
    static bool Alike(WallZone a, WallZone b) => WallDetailer.In(a) == WallDetailer.In(b) && Math.Abs(a.End.Face - b.End.Face) < 120;

    /// <summary>Koloncina e zmadhuar poshtë; −1 kur kati nuk ka.</summary>
    public int Z { get; private set; } = -1;
    public WallZone? Zone => Z >= 0 && Z < L.Zones.Count ? L.Zones[Z] : null;
    /// <summary>Rreshti, stafa e brendshme, hapja, zona e stafave (0 poshtë, 1 mes, 2 lart) dhe rrjeta e zgjedhur; −1 = asnjë.</summary>
    public int Row { get; private set; } = -1;
    public int Link { get; private set; } = -1;
    public int Hole { get; private set; } = -1;
    public int Comb { get; private set; } = -1;
    /// <summary>'v' vertikalet e trupit, 'h' horizontalet, ' ' asnjë.</summary>
    public char Mesh { get; private set; } = ' ';
    public string? Bar { get; private set; }
    void Unpick() { Row = Link = Hole = Comb = -1; Mesh = ' '; Bar = null; }
    /// <summary>Zgjedh një pjesë: "koloncina", "rresht", "stafa", "hapja", "zona", "rrjeta" (0 vertikale, 1 horizontale) ose "shufra"; çdo gjë tjetër e lë zgjedhjen.</summary>
    public void Pick(string kind, int i = -1, string id = "")
    {
        Unpick(); switch (kind)
        {
            case "koloncina": if (i >= 0 && i < L.Zones.Count) Z = i; break;
            case "rresht": Row = i; break; case "stafa": Link = i; break; case "hapja": Hole = i; break; case "zona": Comb = i; break; case "rrjeta": Mesh = i == 0 ? 'v' : 'h'; break; case "shufra": Bar = id; break;
        }
        Changed?.Invoke();
    }
    public bool Picked => Row >= 0 || Link >= 0 || Hole >= 0 || Comb >= 0 || Mesh != ' ' || Bar is not null;

    /// <summary>Të dhënat për ruajtje; një hyrje bosh heq armimin me dorë të murit.</summary>
    public List<HandWall> Result() { var c = _hand.Copy(); c.Key = Key; c.Label = $"{Mark} · {S.Where}"; return new() { c }; }
    public void Saved() => Dirty = false;
    /// <summary>Armimi i hapur vjen nga ruajtja automatike: nuk është ende te projekti.</summary>
    public void Unsaved() => Dirty = true;
    /// <summary>I njëjti mur i hapur përsëri (pas ruajtjes): zbrapsja, kati, zgjedhja dhe vlerat e vizatimit mbeten.</summary>
    public void Adopt(WallBench was)
    {
        if (was.Key != Key || was.Pl.Levels.Count != Pl.Levels.Count) return; _undo.AddRange(was._undo); _redo.AddRange(was._redo); _i = was._i; Same(was.Zone); if (Z < 0) First(); WholeWall = was.WholeWall; _tool = was._tool; _dia = was._dia; _count = was._count; _step = was._step; _face = was._face;
        Row = was.Row; Link = was.Link; Hole = was.Hole; Comb = was.Comb; Mesh = was.Mesh; Bar = was.Bar; Check(); Version++;
    }

    // ------------------------------------------------------------------ rillogaritja

    void Put()
    {
        var z = Zone; P.Manual.Walls.RemoveAll(w => w.Key == Key); if (!_hand.Empty) P.Manual.Walls.Add(_hand.Copy()); _plans = WallDetailer.Again(P, _res, _r, _near); Pl = _plans[S]; _checks.Clear(); _prog = null; Version++; Z = -1; Same(z); if (Z < 0) First(); Check();
    }
    /// <summary>Zgjedhja që nuk ekziston më bie.</summary>
    void Check() { if (Row >= (Zone?.Bars.Count ?? 0)) Row = -1; if (Link >= Links().Count) Link = -1; if (Hole >= Holes.Count) Hole = -1; if (Bar is { } id && Hand?.Bars.Any(b => b.Id == id) != true) Bar = null; }

    /// <summary>Katet ku hyn ndryshimi: i hapuri dhe, për gjithë murin, të tjerët.</summary>
    IEnumerable<int> Targets => WholeWall ? Enumerable.Range(0, Pl.Levels.Count).OrderBy(i => i == _i ? 0 : 1) : new[] { _i };
    public bool InScope(int i) => i == _i || WholeWall;

    /// <summary>
    /// Një ndryshim: provohet mbi kopjen e të dhënave dhe hyn te zbrapsja. Kthen false (me arsyen te <see cref="Message"/>) kur te kati i
    /// hapur nuk bëhet dot; katet e tjera ku muri është ndryshe kapërcehen.
    /// </summary>
    bool Do(string what, Func<HandWallLevel, WallLevel, string?> change)
    {
        if (Locked.Length > 0) return Say(Locked); var next = _hand.Copy(); int n = 0;
        foreach (int i in Targets)
        {
            var lv = Pl.Levels[i]; string key = WallDetailer.LevelKey(lv.St); var h = next.Of(key)?.Copy() ?? new HandWallLevel { Level = key }; if (change(h, lv) is { } err) { if (i == _i) return Say(err); continue; }
            h.Bounds.RemoveAll(b => b.Empty); h.Openings.RemoveAll(o => o.Empty); next.Levels.RemoveAll(x => x.Level == key); if (!h.Empty) next.Levels.Add(h); n++;
        }
        _undo.Add(_hand); if (_undo.Count > 200) _undo.RemoveAt(0); _redo.Clear(); _hand = next; Dirty = true; Put(); Message = $"{what}{(n > 1 ? $" (në {n} kate)" : "")} · {Verdict(_i)}"; Changed?.Invoke(); return true;
    }
    bool Say(string t) { Message = t; Changed?.Invoke(); return false; }

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public void Undo() => Back(_undo, _redo, "U kthye mbrapsht");
    public void Redo() => Back(_redo, _undo, "U ribë");
    void Back(List<HandWall> from, List<HandWall> to, string t) { if (from.Count == 0) return; Cancel(); to.Add(_hand); _hand = from[^1]; from.RemoveAt(from.Count - 1); Dirty = true; Put(); Message = t; Changed?.Invoke(); }

    // ------------------------------------------------------------------ kontrolli dhe sasitë

    /// <summary>Kontrollet e katit; kur kati ka disa elemente në të njëjtën vijë, për çdo kontroll mbetet ai që nuk kalon.</summary>
    public ElementCheck Check(int i)
    {
        if (_checks.TryGetValue(i, out var c)) return c; var st = Pl.Levels[i].St; var all = Checker.WallStorey(P, st, _r, _res);
        c = new ElementCheck { Cat = Cat.Wall, Mark = Mark, Level = st.BaseName, HasRebar = all.Count > 0 && all.All(x => x.HasRebar) }; c.Lines.AddRange(all.SelectMany(x => x.Lines).GroupBy(l => l.Name).Select(g => g.OrderBy(l => l.Ok).First())); return _checks[i] = c;
    }
    public Status State(int i) => Check(i).Status;
    public string Verdict(int i) { var c = Check(i); int bad = c.Lines.Count(l => !l.Ok); return $"{Pl.Levels[i].St.BaseName} {(c.HasRebar ? bad == 0 ? $"kalon {c.Lines.Count}/{c.Lines.Count}" : $"nuk kalon: {bad} nga {c.Lines.Count}" : "pa armim")}"; }

    /// <summary>Hekuri i katit: kg dhe kg/m³ beton.</summary>
    public (double Kg, double PerM3) Steel(int i)
    {
        var st = Pl.Levels[i].St; double kg = st.Bars.Sum(b => Urim.KgPerM(b.Dia) * b.BarLength / 1000 * b.Pieces), m3 = (st.Length * st.Height - st.Openings.Sum(o => (o.U1 - o.U0) * (Math.Min(o.Z1, st.Z1) - Math.Max(o.Z0, st.Z0)))) * st.T / 1e9; return (kg, kg / Math.Max(m3, 0.01));
    }
    /// <summary>"t=25 · Ø12/20 · Ø10/20" për listën e kateve.</summary>
    public string StoreyText(int i) { var st = Pl.Levels[i].St; string v = Pl.BodyDia(st, 1) != Pl.BodyDia(st, -1) ? $"Ø{Pl.BodyDia(st, -Pl.Earth)}|{Pl.BodyDia(st, Pl.Earth)}" : $"Ø{Pl.BodyDia(st, 1)}"; return $"t={Num.Cm(st.T)} · {v}/{Num.Cm5(Pl.VStep(st))}"; }

    // ================================================================== rrjeta

    WallPlan Prog => _prog ??= WallDetailer.Plan(P, _res, S, _r, hand: false);
    /// <summary>Ø e vertikaleve të trupit; te bazamenti <paramref name="earth"/> = ato nga dheu.</summary>
    public int DiaV(bool earth = false) => Pl.BodyDia(St, Pl.Earth == 0 ? 1 : earth ? Pl.Earth : -Pl.Earth);
    public double StepV => Pl.VStep(St);
    public int DiaH => Pl.HorDia(St);
    public double StepH => Pl.HStep(St);
    public bool SetMesh(int? dia = null, double? step = null, bool earth = false)
    {
        if (step is { } s0 && (s0 < 50 || s0 > 400)) return Say("Hapi i rrjetës: nga 5 deri 40 cm."); return Do(dia is { } d0 ? $"vertikalet{(earth ? " nga dheu" : "")} Ø{d0}" : $"vertikalet çdo {Num.Cm5(step ?? 0)} cm", (h, lv) =>
        {
            if (dia is { } d) { if (Pl.Earth != 0 && earth) h.DvOut = d == Prog.DvOut ? 0 : d; else h.Dv = d == Prog.BodyDia(St, Pl.Earth == 0 ? 1 : -Pl.Earth) ? 0 : d; } if (step is { } s) h.Sv = Math.Abs(s - Prog.VStep(St)) < 0.5 ? 0 : s; return null;
        });
    }
    public bool SetHor(int? dia = null, double? step = null)
    {
        if (step is { } s0 && (s0 < 50 || s0 > 400)) return Say("Hapi i rrjetës: nga 5 deri 40 cm."); return Do(dia is { } d0 ? $"horizontalet Ø{d0}" : $"horizontalet çdo {Num.Cm5(step ?? 0)} cm", (h, lv) => { if (dia is { } d) h.Dh = d == Prog.HorDia(St) ? 0 : d; if (step is { } s) h.Sh = Math.Abs(s - Prog.HStep(St)) < 0.5 ? 0 : s; return null; });
    }
    public bool HandMesh => Hand is { } h && (h.Dv > 0 || h.DvOut > 0 || h.Sv > 0 || h.Dh > 0 || h.Sh > 0);
    public bool ResetMesh() => !HandMesh ? Say("Rrjeta është ajo e programit.") : Do("Rrjeta u kthye te ajo e programit", (h, _) => { h.Dv = h.DvOut = h.Dh = 0; h.Sv = h.Sh = 0; return null; });

    // ================================================================== koloncinat

    public int DiaE => Pl.EndDia(St);
    public int DiaS => Pl.DstOf(L);
    /// <summary>Hapi i stafave te skajet e katit dhe në mes, me gjatësitë e zonës së dendur poshtë dhe lart (mm).</summary>
    public (double S1, double S2, double Bot, double Top) Steps => WallDetailer.Zones(St, Hand, WallDetailer.AutoRuns(Pl, St, _r).ToList());
    /// <summary>Lartësia e lirë e katit, deri te soleta.</summary>
    public double Free => St.Height - St.SlabDepth;
    public bool SetEnd(int dia) => Do($"koloncinat Ø{dia}", (h, _) => { h.De = dia == Prog.De ? 0 : dia; return null; });
    public bool SetHoop(int dia) => Do($"stafat Ø{dia}", (h, lv) => { h.Dst = dia == Prog.DstOf(Prog.Levels[lv.K]) ? 0 : dia; return null; });
    /// <summary>Hapi i stafave: te skajet (<paramref name="dense"/>) ose në mes të katit.</summary>
    public bool SetStep(bool dense, double s) => s < 40 || s > 400 ? Say("Hapi i stafave: nga 4 deri 40 cm.") : Do($"stafat {(dense ? "te skajet e katit" : "në mes")} çdo {Num.Cm5(s)} cm", (h, _) => { if (dense) h.S1 = s; else h.S2 = s; return null; });
    /// <summary>Gjatësia e zonës së dendur poshtë ose lart (mm).</summary>
    public bool SetLength(bool bottom, double len)
    {
        var now = Steps; len = Num.Round(len, 50); if (len < 0 || len + 50 > Free) return Say($"Kati ka {Num.Cm(Free)} cm të lira."); bool one = Math.Abs(now.S1 - now.S2) < 1;
        return Do($"zona {(bottom ? "poshtë" : "lart")} {Num.Cm(len)} cm", (h, lv) => { double f = lv.St.Height - lv.St.SlabDepth, o = Math.Max(0, Math.Min(bottom ? now.Top : now.Bot, f - len)); if (one && now.Bot >= Free - 60) o = len; (h.Bot, h.Top) = bottom ? (Math.Max(len, 1), Math.Max(o, 1)) : (Math.Max(o, 1), Math.Max(len, 1)); return null; });
    }
    public bool HandHoops => Hand is { } h && (h.Runs || h.Dst > 0 || h.De > 0);
    public bool ResetHoops() => !HandHoops ? Say("Stafat janë ato të programit.") : Do("Stafat u kthyen te ato të programit", (h, _) => { h.S1 = h.S2 = h.Bot = h.Top = 0; h.Dst = h.De = 0; return null; });

    /// <summary>Rreshtat e koloncinës sipas u (secili ka një shufër në çdo faqe).</summary>
    public List<double> Rows(WallZone? z = null) => (z ?? Zone)?.Bars.OrderBy(u => u).ToList() ?? new();
    /// <summary>Stafat e brendshme: u e dy rreshtave; të barabarta = stafë C.</summary>
    public List<(double A, double B)> Links(WallZone? z = null) => (z ?? Zone) is { } o ? o.Ties ?? WallDetailer.AutoLinks(Pl, o) : new();
    /// <summary>"8Ø16 · lc=45" e koloncinës; te kthesa numërohen të dy krahët.</summary>
    public string ZoneText(WallZone z) => $"{(z.Bend is { } b ? b.Bars : 2 * z.Bars.Count)}Ø{DiaE}{(z.Lc > 0 ? $" · lc={Num.Cm(z.Lc)}" : "")}";
    public string ZoneName(WallZone z) => WallDetailer.In(z) == 0 ? z.End.Other is { } o ? $"te muri {o.Mark}" : "në trup" : z.End.Kind switch { EndKind.Jamb => "te hapja", EndKind.CornerOwn or EndKind.CornerOther => z.Bend is not null ? $"te kthesa me {z.End.Other?.Mark}" : $"te qoshja me {z.End.Other?.Mark}", EndKind.Tee => $"te muri {z.End.Other?.Mark}", _ => "te skaji" };
    /// <summary>Koloncinat e katit duhen ngujuar (zona kritike, νd > 0.15): vetëm atëherë vlen kufiri i shufrave të mbajtura.</summary>
    public bool Strict => WallDetailer.Strict(L);
    /// <summary>Largësia më e madhe mes dy rreshtave të mbajtur nga stafat (mm) dhe kufiri i EC8.</summary>
    public (double Gap, double Max) Held()
    {
        if (Zone is not { } z || z.Bars.Count < 2) return (0, 0); var on = HeldRows(); return (on.Zip(on.Skip(1), (a, b) => b - a).DefaultIfEmpty(0).Max(), Eurocode.MaxRestrainedDistance(_r.Class));
    }

    List<double> HeldRows() => WallDetailer.Held(Pl, L, Zone!, Links()).On.OrderBy(u => u).ToList();

    /// <summary>E njëjta koloncinë te një kat tjetër.</summary>
    static WallZone? Same(WallLevel lv, WallZone z) => lv.Zones.Where(o => Alike(o, z)).OrderBy(o => Math.Abs(o.End.Face - z.End.Face)).FirstOrDefault();
    HandBound Bound(HandWallLevel h, WallLevel lv, WallZone z)
    {
        int d = WallDetailer.In(z); if (h.Bounds.FirstOrDefault(b => b.In == d && Math.Abs(HandWall.U(lv.St, b.U, b.End) - z.End.Face) <= 120) is { } own) return own; var (u, end) = HandWall.From(lv.St, z.End.Face); var n = new HandBound { In = d, U = u, End = end }; h.Bounds.Add(n); return n;
    }
    /// <summary>Ndryshon rreshtat e koloncinës së zgjedhur; stafat me dorë ndjekin rreshtin e tyre (<paramref name="move"/>: u e re e një rreshti). Kur rreshtat
    /// shpërndahen (<paramref name="spread"/>), stafa mbetet te rreshti me të njëjtin numër; me numër tjetër rreshtash i vë përsëri programi.</summary>
    bool EditRows(string what, Func<List<double>, WallLevel, string?> change, (double From, double To)? move = null, bool spread = false)
    {
        if (Zone is not { } z) return Say("Zgjidh më parë një koloncinë."); return Do(what, (h, lv) =>
        {
            if (Same(lv, z) is not { } o) return "Koloncina nuk gjendet."; var rows = Rows(o); var was = rows.OrderBy(u => u).ToList(); if (change(rows, lv) is { } err) return err; if (rows.Count < 2) return "Koloncina ka të paktën dy rreshta (4 shufra)."; rows.Sort(); int d = Pl.EndDia(lv.St);
            for (int i = 1; i < rows.Count; i++) if (rows[i] - rows[i - 1] < Math.Max(_r.MinClearSpacing, d) + d) return $"Rreshtat afrohen më shumë se {Num.Cm5(Math.Max(_r.MinClearSpacing, d) + d)} cm.";
            var b = Bound(h, lv, o); b.Rows = rows.Select(u => WallDetailer.Rel(o, u)).ToList(); if (b.Ties is { } t && move is { } m) { double f = WallDetailer.Rel(o, m.From), to = WallDetailer.Rel(o, m.To); foreach (var x in t) { if (Math.Abs(x.A - f) < 3) x.A = to; if (Math.Abs(x.B - f) < 3) x.B = to; } }
            if (spread && b.Ties is { } s) { if (was.Count != rows.Count) b.Ties = null; else foreach (var x in s) { x.A = Again(x.A); x.B = Again(x.B); } }
            double Again(double rel) { int k = Enumerable.Range(0, was.Count).OrderBy(i => Math.Abs(WallDetailer.Rel(o, was[i]) - rel)).First(); return WallDetailer.Rel(o, rows[k]); }
            return null;
        });
    }
    /// <summary>Rreshti i faqes së skajit: stafa e jashtme kthehet rreth tij, ndaj nuk hiqet; te shtyllëza që është e tëra koloncinë, të dy skajet.</summary>
    public bool Fixed(int row) { if (Zone is not { } z) return true; int d = WallDetailer.In(z), n = z.Bars.Count; if (z.Bend is not null && z.Knee is { } k && Math.Abs(Rows()[row] - k.U) < 1) return true; bool whole = L.PierOf(z) <= z.Lc + 1; return d > 0 && row == 0 || d < 0 && row == n - 1 || d != 0 && whole && (row == 0 || row == n - 1); }

    public bool AddRow(double u) => EditRows($"+ rresht 2Ø{DiaE}", (rows, _) => { rows.Add(u); return null; }) && PickRow(u);
    bool PickRow(double u) { var r = Rows(); Unpick(); if (r.Count > 0) Row = r.FindIndex(x => Math.Abs(x - r.OrderBy(o => Math.Abs(o - u)).First()) < 0.5); Changed?.Invoke(); return true; }
    public bool MoveRow(int i, double u)
    {
        var r = Rows(); if (i < 0 || i >= r.Count) return false; if (Fixed(i)) return Say("Rreshti i skajit mbetet: stafa e jashtme kthehet rreth tij."); double was = r[i]; return EditRows($"rreshti te {Num.Cm5(Math.Abs(u - Zone!.End.Face))} cm", (rows, _) => { int k = Nearest(rows, was); if (k < 0) return "Rreshti nuk gjendet."; rows[k] = u; return null; }, (was, u)) && PickRow(u);
    }
    static int Nearest(List<double> rows, double u) { int k = Enumerable.Range(0, rows.Count).OrderBy(i => Math.Abs(rows[i] - u)).FirstOrDefault(-1); return k >= 0 && Math.Abs(rows[k] - u) < 45 ? k : -1; }
    public bool DeleteRow(int i) { var r = Rows(); if (i < 0 || i >= r.Count) return false; if (Fixed(i)) return Say("Rreshti i skajit mbetet: stafa e jashtme kthehet rreth tij."); double u = r[i]; Row = -1; return EditRows("U hoq rreshti", (rows, _) => { int k = Nearest(rows, u); if (k < 0) return "Rreshti nuk gjendet."; rows.RemoveAt(k); return null; }); }
    /// <summary>Sa rreshta, të barabartë mes të parit dhe të fundit.</summary>
    public bool SetRows(int n) => n is < 2 or > 20 ? Say("Nga 2 deri 20 rreshta.") : EditRows($"{2 * n}Ø{DiaE}", (rows, _) => { double a = rows[0], b = rows[^1]; rows.Clear(); rows.AddRange(Enumerable.Range(0, n).Select(i => a + (b - a) * i / (n - 1))); return null; }, spread: true);
    /// <summary>Gjatësia lc e koloncinës (mm): rreshtat shpërndahen njësoj deri te fundi i ri.</summary>
    public bool SetZoneLength(double lc)
    {
        if (Zone is not { } z || z.Bars.Count < 2) return Say("Zgjidh më parë një koloncinë."); double pier = L.PierOf(z), d = lc - z.Lc; if (lc < 150 || lc > pier + 1) return Say($"Gjatësia e koloncinës: nga 15 deri {Num.Cm(pier)} cm."); int into = WallDetailer.In(z);
        return EditRows($"koloncina lc={Num.Cm(lc)}", (rows, _) => { double a = rows[0], b = rows[^1]; int n = rows.Count; if (into > 0) b += d; else if (into < 0) a -= d; else { a -= d / 2; b += d / 2; } if (b - a < 80) return "Koloncina del shumë e shkurtër."; rows.Clear(); rows.AddRange(Enumerable.Range(0, n).Select(i => a + (b - a) * i / (n - 1))); return null; }, spread: true);
    }

    // ---- stafat e brendshme
    bool EditLinks(string what, Func<List<(double A, double B)>, WallLevel, WallZone, string?> change)
    {
        if (Zone is not { } z) return Say("Zgjidh më parë një koloncinë."); return Do(what, (h, lv) => { if (Same(lv, z) is not { } o) return "Koloncina nuk gjendet."; var l = Links(o).ToList(); if (change(l, lv, o) is { } err) return err; var b = Bound(h, lv, o); b.Ties = l.Select(t => new HandLink { A = WallDetailer.Rel(o, t.A), B = WallDetailer.Rel(o, t.B) }).ToList(); return null; });
    }
    /// <summary>Stafë e brendshme mbi rreshtat a dhe b; i njëjti rresht = stafë C përmes trashësisë.</summary>
    public bool AddLink(int a, int b)
    {
        var r = Rows(); if (a < 0 || b < 0 || a >= r.Count || b >= r.Count) return false; if (a > b) (a, b) = (b, a); if (a == 0 && b == r.Count - 1) return Say("Kjo është stafa e jashtme: ajo është gjithmonë."); double ua = r[a], ub = r[b]; bool tie = a == b; if (tie && (a == 0 || a == r.Count - 1)) return Say("Ky rresht mbahet nga stafa e jashtme.");
        if (Links().Any(t => Math.Abs(t.A - ua) < 1 && Math.Abs(t.B - ub) < 1)) return Say("Kjo stafë është tashmë."); return EditLinks(tie ? "+ stafë C" : "+ stafë e mbyllur", (l, _, o) => { var rows = Rows(o); int i = Nearest(rows, ua), k = Nearest(rows, ub); if (i < 0 || k < 0) return "Rreshti nuk gjendet."; l.Add((rows[i], rows[k])); return null; });
    }
    public bool DeleteLink(int i) { var l = Links(); if (i < 0 || i >= l.Count) return Say("Stafa e jashtme mbetet gjithmonë."); var t = l[i]; Link = -1; return EditLinks("U hoq stafa", (x, _, _) => x.RemoveAll(q => Math.Abs(q.A - t.A) < 45 && Math.Abs(q.B - t.B) < 45) == 0 ? "Stafa nuk gjendet." : null); }

    // ---- koloncina e re dhe heqja
    /// <summary>Koloncinë e re te u: te skaji i lirë i murit ose në trup, me 3 rreshta çdo 15 cm.</summary>
    public bool AddBound(double u)
    {
        if (Locked.Length > 0) return Say(Locked); if (L.Zones.FindIndex(z => u > z.Min - 30 && u < z.Max + 30) is >= 0 and var at) { Pick("koloncina", at); return Say("Këtu ka tashmë koloncinë."); }
        if (Hand?.Bounds.FirstOrDefault(b => b.Gone && Math.Abs(HandWall.U(St, b.U, b.End) - u) < 300) is { } gone) { double g = HandWall.U(St, gone.U, gone.End); int d = gone.In; return Do("Koloncina u rikthye", (h, lv) => h.Bounds.RemoveAll(b => b.Gone && b.In == d && Math.Abs(HandWall.U(lv.St, b.U, b.End) - g) < 120) == 0 ? "" : null) && PickZone(g); }
        var p = L.Piers.FirstOrDefault(q => u > q.A - 1 && u < q.B + 1); if (p.EA is null) return Say("Kliko brenda murit."); int into = u - p.A < 350 && p.EA.Kind != EndKind.Column && !L.Zones.Any(z => WallDetailer.In(z) > 0 && Math.Abs(z.End.Face - p.A) < 2) ? 1 : p.B - u < 350 && p.EB.Kind != EndKind.Column && !L.Zones.Any(z => WallDetailer.In(z) < 0 && Math.Abs(z.End.Face - p.B) < 2) ? -1 : 0; double face = into > 0 ? p.A : into < 0 ? p.B : Num.Round(u - St.U0, 10) + St.U0;
        bool ok = Do(into == 0 ? "+ koloncinë në trup" : "+ koloncinë te skaji", (h, lv) =>
        {
            var q = lv.Piers.FirstOrDefault(q => face > q.A - 120 && face < q.B + 120); if (q.EA is null || into > 0 && Math.Abs(q.A - face) > 120 || into < 0 && Math.Abs(q.B - face) > 120) return "Kati ka hapje këtu."; double f = into > 0 ? q.A : into < 0 ? q.B : face, e = Pl.CoverIn + Pl.HoopDia(lv.St) + (Pl.Crank ? Pl.HorDia(lv.St) : 0) + Pl.EndDia(lv.St) / 2.0;
            var rows = into == 0 ? new List<double> { -150, 0, 150 } : new() { e, e + 150, e + 300 }; double lo = f + (into < 0 ? -rows[^1] : rows[0]) - (into == 0 ? e : 0), hi = f + (into < 0 ? -rows[0] : rows[^1]) + (into == 0 ? e : 0); if (lo < q.A - 1 || hi > q.B + 1) return "Nuk ka vend: koloncina do 40 cm mur pa hapje."; if (lv.Zones.Any(z => z.Min < hi + 40 && z.Max > lo - 40)) return "Shumë afër koloncinës tjetër.";
            var (at, end) = HandWall.From(lv.St, f); h.Bounds.RemoveAll(b => b.In == into && Math.Abs(HandWall.U(lv.St, b.U, b.End) - f) < 120); h.Bounds.Add(new HandBound { In = into, U = at, End = end, Rows = rows }); return null;
        });
        return ok && PickZone(face);
    }
    bool PickZone(double u) { int i = L.Zones.FindIndex(z => Math.Abs(z.End.Face - u) < 120); if (i >= 0) { Unpick(); Z = i; Changed?.Invoke(); } return true; }
    /// <summary>Koloncina që e vuri inxhinieri, ajo në trup dhe ato të bazamentit hiqen; skaji i murit sizmik e ka gjithmonë.</summary>
    public bool CanDelete(WallZone z) => WallDetailer.In(z) == 0 || !Pl.Seismic;
    public bool DeleteZone()
    {
        if (Zone is not { } z) return Say("Zgjidh më parë një koloncinë."); if (!CanDelete(z)) return Say("Koloncina e skajit mbetet te muri sizmik (EC8 5.4.3.4.2)."); if (z.Bend is not null) return Say("Koloncina e kthesës mban stafën e përbashkët me murin tjetër: mbetet."); Unpick();
        return Do("U hoq koloncina", (h, lv) => { if (Same(lv, z) is not { } o) return "Koloncina nuk gjendet."; var b = Bound(h, lv, o); bool prog = Prog.Levels[lv.K].Zones.Any(q => Alike(q, o)); if (prog) { b.Gone = true; b.Rows = null; b.Ties = null; } else h.Bounds.Remove(b); return null; });
    }
    public bool HandZone => Zone is { } z && Hand is { } h && h.Bounds.Any(b => b.In == WallDetailer.In(z) && Math.Abs(HandWall.U(St, b.U, b.End) - z.End.Face) <= 120);
    public bool ResetZone() => Zone is not { } z || !HandZone ? Say("Koloncina është ajo e programit.") : Do("Koloncina u kthye te ajo e programit", (h, lv) => { h.Bounds.RemoveAll(b => b.In == WallDetailer.In(z) && Math.Abs(HandWall.U(lv.St, b.U, b.End) - z.End.Face) <= 120); return null; });

    // ================================================================== hapjet

    List<WallHole>? _holes; int _holesAt = -1;
    public IReadOnlyList<WallHole> Holes { get { if (_holes is null || _holesAt != Version) { _holes = HolesOf(L); _holesAt = Version; } return _holes; } }
    List<WallHole> HolesOf(WallLevel lv) => lv.Doors.Select(o => (o, Door: true)).Concat(lv.Windows.Select(o => (o, Door: false))).OrderBy(x => x.o.U0).ThenBy(x => x.o.Z0).Select((x, i) =>
    {
        var h = WallDetailer.Own(lv.Hand, lv.St, x.o); int d = h?.Dia ?? _r.OpeningBarDia; var q = Pl.Lintel(lv, x.o) is { Beam: true } k ? k : null; return new WallHole(i, x.o, x.Door, x.Door ? 0 : h?.N ?? WallDetailer.Trims(Pl, lv, x.o, d), d, h?.Diag ?? _r.OpeningDiagDia, q?.Bars ?? h?.Bars ?? WallDetailer.LintelCount(lv.St.T, lv.St.Z1 - x.o.Z1, x.o.U1 - x.o.U0, h?.BarDia ?? _r.LintelDia, _r), q?.Dia ?? h?.BarDia ?? _r.LintelDia, q?.Hoop ?? h?.Hoop ?? _r.StirrupDia, q?.Step ?? h?.Step ?? _r.LintelStirrupSpacing, h is { Empty: false }) { Lintel = lv.St.Z1 - x.o.Z1 >= LintelDesign.Least, Beam = q is not null };
    }).ToList();
    bool EditHole(string what, Action<HandOpening> change)
    {
        if (Hole < 0 || Hole >= Holes.Count) return Say("Zgjidh më parë një hapje."); var o = Holes[Hole].O; double uc = (o.U0 + o.U1) / 2, zs = o.Z0 - St.Z0; return Do(what, (h, lv) =>
        {
            var q = lv.Doors.Concat(lv.Windows).FirstOrDefault(x => Math.Abs((x.U0 + x.U1) / 2 - uc) < 200 && Math.Abs(x.Z0 - lv.St.Z0 - zs) < 300); if (q is null) return "Hapja nuk gjendet."; var own = WallDetailer.Own(h, lv.St, q); if (own is null) { var (u, end) = HandWall.From(lv.St, (q.U0 + q.U1) / 2); h.Openings.Add(own = new HandOpening { U = u, End = end, Z = q.Z0 - lv.St.Z0 }); } change(own); return null;
        });
    }
    public bool SetHole(int? n = null, int? dia = null, int? diag = null) => n is < 0 or > 6 ? Say("Nga 0 deri 6 shufra në çdo anë.") : EditHole(n is { } k ? $"{k} shufra në çdo anë të hapjes" : dia is { } d ? $"rreth hapjes Ø{d}" : diag > 0 ? $"diagonalet Ø{diag}" : "pa diagonale", o => { if (n is { } a) o.N = a; if (dia is { } b) o.Dia = b; if (diag is { } c) o.Diag = c; });
    public bool SetLintel(int? bars = null, int? dia = null, int? hoop = null, double? step = null) => bars is < 2 or > 8 ? Say("Arkitra: nga 2 deri 8 shufra poshtë dhe po aq sipër.") : step is < 50 or > 300 ? Say("Hapi i stafave të arkitrës: nga 5 deri 30 cm.") : EditHole(bars is { } k ? $"arkitra {k}+{k} shufra" : dia is { } d ? $"arkitra Ø{d}" : hoop is { } q ? $"stafat e arkitrës Ø{q}" : $"stafat e arkitrës çdo {Num.Cm5(step ?? 0)} cm", o => { if (bars is { } a) o.Bars = a; if (dia is { } b) o.BarDia = b; if (hoop is { } c) o.Hoop = c; if (step is { } s) o.Step = s; });
    public bool ResetHole() => Hole < 0 || !Holes[Hole].Hand ? Say("Hekuri i hapjes është ai i programit.") : EditHole("Hapja u kthye te hekuri i programit", o => { o.N = o.Dia = o.Diag = o.Bars = o.BarDia = o.Hoop = null; o.Step = null; });

    // ================================================================== shufrat e vizatuara

    public IReadOnlyList<HandWallBar> Bars => Hand?.Bars ?? (IReadOnlyList<HandWallBar>)Array.Empty<HandWallBar>();
    public HandWallBar? Selected => Bar is null ? null : Bars.FirstOrDefault(b => b.Id == Bar);
    /// <summary>Kulmet e shufrës (u, z absolute).</summary>
    public List<(double U, double Z)> Line(HandWallBar b) => WallDetailer.Line(St, b).Pts;
    public double LengthOf(HandWallBar b) { var q = Line(b); double l = q.Zip(q.Skip(1), (x, y) => Math.Sqrt(Math.Pow(y.U - x.U, 2) + Math.Pow(y.Z - x.Z, 2))).Sum(), leg = WallDetailer.HookLeg(Pl, St, b.Dia, _r); return Num.Down(l + (b.Hook0 ? leg : 0) + (b.Hook1 ? leg : 0) + 0.5, _r.LengthStep); }
    public string BarText(HandWallBar b) => $"{b.Count * (b.Face == 0 ? 2 : 1)}Ø{b.Dia} L={Num.Cm(LengthOf(b))}";
    /// <summary>Emri i faqes: te bazamenti nga dheu dhe brenda; përndryshe ajo që shihet te pamja dhe ajo mbrapa.</summary>
    public string FaceName(int f) => f == 0 ? "në të dy faqet" : Pl.Earth != 0 ? f == Pl.Earth ? "faqja nga dheu" : "faqja brenda" : f < 0 ? "faqja përpara" : "faqja mbrapa";

    string? Fit(WallStorey st, List<(double U, double Z)> pts, int dia, bool hook0, bool hook1)
    {
        double e = Pl.CoverIn + dia / 2.0; for (int i = 0; i < pts.Count; i++) pts[i] = (Math.Clamp(pts[i].U, st.U0 + e, st.U1 - e), Math.Clamp(pts[i].Z, st.Z0 - 1000, st.Z1 + 1000)); double l = pts.Zip(pts.Skip(1), (x, y) => Math.Sqrt(Math.Pow(y.U - x.U, 2) + Math.Pow(y.Z - x.Z, 2))).Sum();
        return pts.Count < 2 || l < 150 ? "Shufra është më e shkurtër se 15 cm." : l > _r.MaxBarLength + 1 ? $"Shufra del {Num.Cm(l)} cm: më e gjatë se shufra e tregut ({Num.Cm(_r.MaxBarLength)} cm)." : null;
    }
    static void Store(WallStorey st, HandWallBar b, IEnumerable<(double U, double Z)> pts) => b.Pts = pts.Select(q => { var (u, end) = HandWall.From(st, q.U); return new HandWallPt { U = u, End = end, Z = Math.Round(q.Z - st.Z0, 1) }; }).ToList();
    static string NextId(HandWallLevel h) { int n = 1; while (h.Bars.Any(b => b.Id == $"m{n}")) n++; return $"m{n}"; }

    /// <summary>Shufër e re te pamja: kulmet (u, z absolute), Ø, copat me hapin e tyre dhe faqja (0 = të dyja).</summary>
    public bool AddBar(IEnumerable<(double U, double Z)> pts, int dia, int count, double step, int face, bool hook0 = false, bool hook1 = false)
    {
        var rel = pts.Select(q => (q.U, Z: q.Z - St.Z0)).ToList(); string made = ""; if (count > 1 && step < 30) return Say("Shkruaj hapin mes shufrave (të paktën 3 cm).");
        bool ok = Do($"+ {count * (face == 0 ? 2 : 1)}Ø{dia}", (h, lv) => { var q = rel.Select(x => (x.U, Z: x.Z + lv.St.Z0)).ToList(); if (Fit(lv.St, q, dia, hook0, hook1) is { } err) return err; var b = new HandWallBar { Id = NextId(h), Dia = dia, Count = count, Step = count > 1 ? step : 0, Face = face, Hook0 = hook0, Hook1 = hook1 }; Store(lv.St, b, q); h.Bars.Add(b); if (made.Length == 0) made = b.Id; return null; });
        if (ok) { Unpick(); Bar = made; Changed?.Invoke(); } return ok;
    }
    /// <summary>Ndryshon shufrën e zgjedhur; për gjithë murin edhe të njëjtën shufër në katet e tjera.</summary>
    bool EditBar(string what, Func<HandWallBar, WallStorey, string?> change)
    {
        if (Selected is not { } me) return Say("Zgjidh më parë një shufër të vizatuar."); string sig = Sig(me); return Do(what, (h, lv) => { var b = lv.K == _i ? h.Bars.FirstOrDefault(x => x.Id == me.Id) : h.Bars.FirstOrDefault(x => Sig(x) == sig); if (b is null) return "Shufra nuk gjendet."; return change(b, lv.St); });
    }
    static string Sig(HandWallBar b) => $"{b.Dia}|{b.Face}|{b.Count}|{b.Step:0}|{string.Join(";", b.Pts.Select(q => $"{q.U:0}{(q.End ? "f" : "")},{q.Z:0}"))}";
    public bool SetBarDia(int d) => EditBar($"Ø{d}", (b, _) => { b.Dia = d; return null; });
    public bool SetBarCount(int n) => n is < 1 or > 60 ? Say("Nga 1 deri 60 copë.") : EditBar($"{n} copë", (b, _) => { b.Count = n; if (n > 1 && b.Step < 30) b.Step = 150; return null; });
    public bool SetBarStep(double s) => s is < 30 or > 1000 ? Say("Hapi mes shufrave: nga 3 deri 100 cm.") : EditBar($"çdo {Num.Cm5(s)} cm", (b, _) => { b.Step = s; return null; });
    public bool SetBarFace(int f) => EditBar(FaceName(f), (b, _) => { b.Face = f; return null; });
    public bool SetBarHook(bool end, bool on) => EditBar($"{(end ? "fundi" : "fillimi")} {(on ? "me kthim 90°" : "i drejtë")}", (b, _) => { if (end) b.Hook1 = on; else b.Hook0 = on; return null; });
    /// <summary>Gjatësia e re: zgjatet (ose shkurtohet) skaji i fundit në drejtimin e vet.</summary>
    public bool SetBarLength(double len) => EditBar($"L={Num.Cm(len)}", (b, st) =>
    {
        var q = WallDetailer.Line(st, b).Pts; double leg = WallDetailer.HookLeg(Pl, st, b.Dia, _r), now = q.Zip(q.Skip(1), (x, y) => Math.Sqrt(Math.Pow(y.U - x.U, 2) + Math.Pow(y.Z - x.Z, 2))).Sum(), d = len - (b.Hook0 ? leg : 0) - (b.Hook1 ? leg : 0) - now; var a = q[^2]; var c = q[^1]; double l = Math.Sqrt(Math.Pow(c.U - a.U, 2) + Math.Pow(c.Z - a.Z, 2)); if (l + d < 100) return "Gjatësia është shumë e vogël.";
        q[^1] = (a.U + (c.U - a.U) * (l + d) / l, a.Z + (c.Z - a.Z) * (l + d) / l); if (Fit(st, q, b.Dia, b.Hook0, b.Hook1) is { } err) return err; Store(st, b, q); return null;
    });
    /// <summary>Kulmet e reja të shufrës së zgjedhur (u, z absolute te kati i hapur).</summary>
    public bool Reshape(List<(double U, double Z)> pts, string what = "Shufra u zhvendos") { double z0 = St.Z0; return EditBar(what, (b, st) => { var q = pts.Select(x => (x.U, Z: x.Z - z0 + st.Z0)).ToList(); if (Fit(st, q, b.Dia, b.Hook0, b.Hook1) is { } err) return err; Store(st, b, q); return null; }); }
    /// <summary>Kopja 20 cm djathtas (ose majtas te skaji), e zgjedhur për t'u tërhequr.</summary>
    public bool CopyBar() { if (Selected is not { } b) return Say("Zgjidh shufrën që kopjohet."); var q = Line(b); double d = q.Max(x => x.U) + 200 > St.U1 - 60 ? -200 : 200; bool flat = WallDetailer.Line(St, b).Axis == 2; return AddBar(q.Select(x => flat ? (x.U, x.Z + 200) : (x.U + d, x.Z)), b.Dia, b.Count, b.Step, b.Face, b.Hook0, b.Hook1); }
    /// <summary>E njëjta shufër në anën tjetër të murit (pasqyrë ndaj mesit).</summary>
    public bool MirrorBar() { if (Selected is not { } b) return Say("Zgjidh shufrën që pasqyrohet."); double c = L.Ue0 + L.Ue1; var q = Line(b).Select(x => (U: c - x.U, x.Z)).ToList(); double shift = WallDetailer.Line(St, b).Axis == 0 ? (b.Count - 1) * b.Step : 0; q = q.Select(x => (x.U - shift, x.Z)).ToList(); return AddBar(q, b.Dia, b.Count, b.Step, b.Face, b.Hook0, b.Hook1); }
    public bool DeleteBar() { if (Selected is not { } me) return Say("Zgjidh më parë një shufër."); string sig = Sig(me), t = BarText(me); Bar = null; return Do($"U fshi {t}", (h, lv) => { int n = lv.K == _i ? h.Bars.RemoveAll(b => b.Id == me.Id) : h.Bars.RemoveAll(b => Sig(b) == sig); return n == 0 ? "Shufra nuk gjendet." : null; }); }

    // ================================================================== kthimi te programi

    public bool ResetStorey() => !(WholeWall ? Enumerable.Range(0, Pl.Levels.Count).Any(HandAt) : HandAt(_i)) ? Say("Armimi është ai i programit.") : Do(WholeWall ? "Muri u kthye te armimi i programit" : "Kati u kthye te armimi i programit", (h, _) =>
    {
        h.Dv = h.DvOut = h.Dh = h.De = h.Dst = 0; h.Sv = h.Sh = h.S1 = h.S2 = h.Bot = h.Top = 0; h.Bounds.Clear(); h.Bars.Clear(); h.Openings.Clear(); return null;
    });
    /// <summary>Delete: ajo që është zgjedhur.</summary>
    public bool DeletePicked() => Locked.Length > 0 ? Say(Locked) : Bar is not null ? DeleteBar() : Row >= 0 ? DeleteRow(Row) : Link >= 0 ? DeleteLink(Link) : Hole >= 0 ? ResetHole() : Zone is not null && _zonePicked ? DeleteZone() : Say("Zgjidh një shufër, një rresht ose një stafë, pastaj Delete.");
    bool _zonePicked => !Picked;
}
