using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Mjetet e tavolinës "Armimi" të soletave.</summary>
public enum SlabTool { Select, Straight, Hook, U, Poly, Grid, Extra, Hole, Move, Copy, Rotate, Mirror, Stretch, Cut, Zone, Label, Dim }

/// <summary>Shtresat e armimit të soletës, si rreshta të listës majtas.</summary>
public enum SlabRow { BotX, BotY, TopX, TopY, ExtraTopX, ExtraTopY, ExtraBotX, ExtraBotY, Holes }

/// <summary>
/// Tavolina e punës "Armimi" e soletave, në plan: gjithë kati me rrjetat, shtesat dhe hekurin rreth hapjeve. Çdo grup shufrash zgjidhet,
/// zhvendoset, rrotullohet, zgjatet, pritet ose fshihet; të rejat vizatohen me maus. Punon mbi kopjen e vet të projektit; ndryshimet
/// kthehen si <see cref="HandSlab"/>.
/// </summary>
public sealed partial class SlabBench
{
    readonly Urim _r; readonly List<List<HandSlab>> _undo = new(), _redo = new(); List<HandSlab> _hands; readonly HashSet<string> _old; SlabFloorDesign _auto = null!; string _meshes = "?"; SlabFloorDesign? _prog;
    readonly Dictionary<SlabSet, string> _ids = new(); readonly Dictionary<string, SlabSet> _sets = new(); readonly Dictionary<string, ElementCheck> _checks = new();
    readonly IReadOnlyList<IReadOnlyList<P2>> _sup;

    public VkProject P { get; }
    public PlanSheet.Floor Fl { get; }
    /// <summary>Kati siç është tani, me ndryshimet me dorë.</summary>
    public SlabFloorDesign Fd { get; private set; } = null!;
    /// <summary>Soleta e zgjedhur te lista ose te plani: kontrollet dhe rrjetat djathtas janë të sajat.</summary>
    public PlanSheet.SlabEl S { get; private set; }
    /// <summary>Paneli i klikuar; −1 = asnjë.</summary>
    public int Panel { get; private set; } = -1;
    public SlabPanelDesign? Pd => Panel >= 0 && Panel < Fd.Panels.Count ? Fd.Panels[Panel] : null;
    public string Locked { get; private set; } = "";
    public string Message { get; private set; } = "";
    /// <summary>Rritet me çdo ndryshim të armimit ose të pamjes.</summary>
    public int Version { get; private set; }
    public event Action? Changed;
    public bool Dirty { get; private set; }

    SlabBench(VkProject p, PlanSheet.Floor fl, PlanSheet.SlabEl s, Urim r)
    {
        P = p; Fl = fl; S = s; _r = r.Of(SlabDesign.Els(p, fl)); _sup = fl.Supports; var mine = SlabHand.Of(p, fl, notes: true); _old = mine.Select(h => h.Hand.Key).ToHashSet(); int n = 0;
        var ids = new Dictionary<string, string>(); _hands = mine.Select(h => { var c = h.Hand.Copy(); c.Key = h.Slab.Id; foreach (var q in c.Sets) { string id = $"m{++n}"; ids.TryAdd(q.Id, id); q.Id = id; } return c; }).ToList();
        int k = 0; foreach (var t in _hands.SelectMany(h => h.Notes)) { t.Id = $"s{++k}"; SlabNotes.Rename(t, id => ids.GetValueOrDefault(id)); }
        // rrjetat e vëna dikur nga paneli i fletës hyjnë këtu si rrjeta të gjithë soletës
        foreach (var e in fl.Slabs.Where(e => e.Id.Length > 0))
        {
            var was = p.Manual.Get(SlabDesign.Kind, e.Id); if (was.Count == 0) continue; var h = For(_hands, e); var q = h.Panels.FirstOrDefault(x => x.At is null); if (q is null) h.Panels.Insert(0, q = new HandSlabPanel());
            foreach (bool top in new[] { false, true }) foreach (bool x in new[] { true, false }) if (q.Get(top, x) is null && ManualValues.Mesh(was, $"{(top ? "sipër" : "poshtë")} {(x ? "X" : "Y")}") is { } m) q.Set(top, x, Text(m.D, m.S));
            _old.Add(e.Id); p.Manual.Set(SlabDesign.Kind, e.Id, new Dictionary<string, string>(), "");
        }
        Lock(); Put(); _shown.Add(Rows().Where(x => x.Count > 0).Select(x => x.Row).OrderBy(x => x == (Fd.Raft ? SlabRow.ExtraBotX : SlabRow.ExtraTopX) ? 0 : x == (Fd.Raft ? SlabRow.ExtraBotY : SlabRow.ExtraTopY) ? 1 : 2 + (int)x).FirstOrDefault());
    }

    /// <summary>A hapet soleta te tavolina "Armimi": e armon programi si pllakë (jo traveta, rampë ose pishinë).</summary>
    public static bool Can(VkProject p, string id) => p.Elements.FirstOrDefault(e => e.Id == id) is { } e && e.Outline.Count >= 3 && e.Role.Length == 0 && SlabDesign.Designable(PlanSheet.KindOf(e)) && !RampDesign.IsRamp(e) && !PoolDesign.IsPoolSlab(e) && !JoistDesign.IsJoistSlab(e);

    /// <summary>Hap katin e soletës <paramref name="id"/>. Projekti nuk preket: punohet mbi kopjen e tij.</summary>
    public static SlabBench? Open(VkProject src, Urim rules, string id)
    {
        var r = rules.For(src.Info); var p = RebarEditor.Clone(src, chosen: true); PileDesign.Normalize(p); if (SlabChecks.Find(p, PlanSheet.Floors(p, r), id) is not { } hit || !SlabDesign.Designable(hit.Slab.Kind)) return null; return new SlabBench(p, hit.Floor, hit.Slab, r);
    }

    static string Text(double d, double s) => $"Ø{d:0}/{Num.Cm5(s)}";
    void Lock() => Locked = P.Elements.Any(e => e.Id == S.Id && e.Rebar.Count > 0) ? "Armimi i kësaj solete vjen nga Revit: ndryshohet në Revit." : "";
    HandSlab For(List<HandSlab> all, PlanSheet.SlabEl s) { var h = all.FirstOrDefault(x => x.Key == s.Id); if (h is null) all.Add(h = new HandSlab { Key = s.Id }); return h; }

    // ================================================================== shtresat

    readonly HashSet<SlabRow> _shown = new();
    public IReadOnlyCollection<SlabRow> Shown => _shown;
    /// <summary>Rrjeta e së njëjtës shtresë duket e zbehtë nën shtesat.</summary>
    public bool Under { get => _under; set { if (_under == value) return; _under = value; Version++; Changed?.Invoke(); } }
    bool _under = true;
    public static SlabRow RowOf(SlabSet s) => RowOf(s.Role, s.Layer == SlabLayer.Top, s.DirX);
    static SlabRow RowOf(string role, bool top, bool x) => role == SlabSet.Trim ? SlabRow.Holes : (SlabRow)((role == SlabSet.Mesh ? top ? 2 : 0 : top ? 4 : 6) + (x ? 0 : 1));
    public static string RowName(SlabRow r) => r switch
    {
        SlabRow.BotX => "Rrjeta poshtë X", SlabRow.BotY => "Rrjeta poshtë Y", SlabRow.TopX => "Rrjeta sipër X", SlabRow.TopY => "Rrjeta sipër Y", SlabRow.ExtraTopX => "Shtesat sipër X", SlabRow.ExtraTopY => "Shtesat sipër Y",
        SlabRow.ExtraBotX => "Shtesat poshtë X", SlabRow.ExtraBotY => "Shtesat poshtë Y", _ => "Rreth hapjeve",
    };
    /// <summary>Shtresat që ka kati, me numrin e pozicioneve dhe të grupeve me dorë.</summary>
    public List<(SlabRow Row, int Count, int Hand, string Text)> Rows() => Enum.GetValues<SlabRow>().Select(x =>
    {
        var of = Fd.Sets.Where(s => RowOf(s) == x).ToList(); int pos = of.Select(s => s.Key).Distinct().Count(); var main = of.GroupBy(s => Text(s.Dia, s.S)).OrderByDescending(g => g.Sum(s => s.Weight)).FirstOrDefault()?.Key ?? "";
        // rrjeta mund të shtrohet me dy grupe të ndërthurura (hapi i dyfishtë): te lista shkruhet hapi i vërtetë, ai i soletës së hapur
        if (x < SlabRow.ExtraTopX) { bool ax = x is SlabRow.BotX or SlabRow.TopX; var q = Fd.Panels.OrderByDescending(q => q.P.S == S).Where((q, i) => i == 0 || q.P.S == S).GroupBy(q => x is SlabRow.BotX or SlabRow.BotY ? q.Bot[Dir(q, ax)] : q.Top[Dir(q, ax)]).Where(g => g.Key.D > 0).OrderByDescending(g => g.Sum(q => Math.Abs(q.P.L1 * q.P.L2))).Select(g => Text(g.Key.D, g.Key.S)).Distinct().ToList(); if (q.Count > 0) main = string.Join(", ", q.Take(3)) + (q.Count > 3 ? " …" : ""); }
        return (x, of.Count, of.Count(s => s.Hand.Length > 0), of.Count == 0 ? "" : x < SlabRow.ExtraTopX ? main : $"{pos} pozicion{(pos == 1 ? "" : "e")}");
    }).ToList();
    /// <summary>Klik te lista: vetëm kjo shtresë; me Ctrl shtohet ose hiqet.</summary>
    public void Show(SlabRow r, bool add = false)
    {
        if (!add) _shown.Clear(); if (!_shown.Add(r) && add && _shown.Count > 1) _shown.Remove(r); _sel.RemoveAll(id => _sets.TryGetValue(id, out var s) && !_shown.Contains(RowOf(s))); Version++; Changed?.Invoke();
    }
    public bool Visible(SlabSet s) => _shown.Contains(RowOf(s));
    /// <summary>Shtresa ku hyn hekuri i ri.</summary>
    public bool Top { get => _top ?? _shown.All(r => r is SlabRow.TopX or SlabRow.TopY or SlabRow.ExtraTopX or SlabRow.ExtraTopY or SlabRow.Holes) && !Fd.Raft; set { _top = value; Changed?.Invoke(); } }
    bool? _top;

    // ================================================================== zgjedhja

    readonly List<string> _sel = new(); List<string>? _after;
    public IReadOnlyList<string> Picked => _sel;
    public SlabSet? Get(string id) => _sets.GetValueOrDefault(id);
    public string IdOf(SlabSet s) => _ids.GetValueOrDefault(s, "");
    public List<SlabSet> Selected => _sel.Select(Get).Where(s => s is not null).Select(s => s!).ToList();
    /// <summary>Grupi i vetëm i zgjedhur.</summary>
    public SlabSet? One => _sel.Count == 1 ? Get(_sel[0]) : null;
    /// <summary>Forma me dorë e grupit (edhe e atij të programit, si do bëhej po të ndryshohej).</summary>
    public HandSlabSet? Form(string id) => _hands.SelectMany(h => h.Sets).FirstOrDefault(q => q.Id == id) ?? (Get(id) is { } s ? SlabHand.Take(s, id) : null);

    public void Pick(string id, bool add = false)
    {
        if (Get(id) is not { } s) { Unpick(); return; } if (!add) { _sel.Clear(); _sel.Add(id); } else if (!_sel.Remove(id)) _sel.Add(id); if (!Visible(s)) { if (!add) _shown.Clear(); _shown.Add(RowOf(s)); } Panel = _cut = -1; _note = ""; Focus(s); Message = ""; Version++; Changed?.Invoke();
    }
    public void PickAll(IEnumerable<string> ids, bool add) { if (!add) _sel.Clear(); foreach (var id in ids) if (Get(id) is not null && !_sel.Contains(id)) _sel.Add(id); Panel = _cut = -1; _note = ""; if (_sel.Count > 0) Focus(Get(_sel[0])!); Message = _sel.Count > 1 ? $"{_sel.Count} grupe të zgjedhura" : ""; Version++; Changed?.Invoke(); }
    /// <summary>Të gjitha grupet me të njëjtin pozicion (Ø, gjatësi, formë) si ato të zgjedhura.</summary>
    public void PickSame() { var keys = Selected.Select(s => s.Key).ToHashSet(); PickAll(Fd.Sets.Where(s => keys.Contains(s.Key)).Select(IdOf).ToList(), true); }
    public void PickShown() => PickAll(Fd.Sets.Where(Visible).Select(IdOf).ToList(), false);
    public void Unpick() { if (_sel.Count == 0 && Panel < 0 && Cut < 0 && _note.Length == 0) return; _sel.Clear(); Panel = _cut = -1; _note = ""; Message = ""; Version++; Changed?.Invoke(); }
    public void PickPanel(int i) { _sel.Clear(); _cut = -1; _note = ""; Panel = i; if (Pd is { } pd) { S = pd.P.S; Lock(); } Message = ""; Version++; Changed?.Invoke(); }
    /// <summary>Soleta e klikuar te lista: duket e plotë te pamja.</summary>
    public void GoTo(string id) { if (Fl.Slabs.FirstOrDefault(s => s.Id == id || SlabChecks.Same(P, Fl, s).Contains(id)) is not { } s) return; Cancel(); _sel.Clear(); Panel = _cut = -1; _note = ""; S = s; Lock(); FitSlab(); }
    void Focus(SlabSet s) { if (OwnerOf(SlabHand.Mid(s)) is { } e) { S = e; Lock(); } }
    PlanSheet.SlabEl? OwnerOf(P2 q) => Fl.Slabs.Where(e => e.Id.Length > 0 && SlabDesign.Designable(e.Kind)).OrderBy(e => Geo.Inside(e.Outer, q) ? 0 : Geo.DistToPoly(e.Outer, q)).ThenBy(e => Math.Abs(Geo.Area(e.Outer))).FirstOrDefault();

    // ================================================================== të dhënat

    /// <summary>Të dhënat për ruajtje; hyrja bosh heq armimin me dorë të asaj solete.</summary>
    public List<HandSlab> Result()
    {
        var on = On; var res = _hands.Select(h => { var c = h.Copy(); c.Notes.RemoveAll(q => !SlabNotes.Alive(on, q)); return c; }).Where(h => !h.Blank).Select(c => { c.Label = $"{Name(Fl.Slabs.First(s => s.Id == c.Key))} · {SlabSheet.FloorName(Fl)}"; return c; }).ToList(); var have = res.Select(h => h.Key).ToHashSet();
        res.AddRange(_old.Concat(_hands.Select(h => h.Key)).Distinct().Where(k => !have.Contains(k)).Select(k => new HandSlab { Key = k })); return res;
    }
    public static string Name(PlanSheet.SlabEl s) => s.Mark.Length > 0 ? s.Mark : s.Kind == SlabKind.Raft ? "Radieri" : $"S{Num.Cm(s.H)}";
    public string FloorText => Fl.Copies > 1 ? $"{SlabSheet.FloorName(Fl)} · {Fl.Copies} kate të njëjta" : SlabSheet.FloorName(Fl);
    public string FloorName => SlabSheet.FloorName(Fl);
    /// <summary>Sa panele ka soleta e hapur.</summary>
    public int PanelsHere => Fd.Panels.Count(q => q.P.S == S);
    /// <summary>Diametrat që ofrohen për shufrat dhe për rrjetën.</summary>
    public IReadOnlyList<int> Dias => MeshDias.Concat(_r.ExtraDia.Where(d => Fd.Raft || d <= 20)).Append(Fd.Raft ? 25 : 20).Distinct().OrderBy(d => d).ToArray();
    public IReadOnlyList<int> MeshDias => Fd.Raft ? _r.RaftDia : _r.SlabDia;
    /// <summary>Çfarë është me dorë te soleta e hapur.</summary>
    public string HandText
    {
        get
        {
            if (_hands.FirstOrDefault(h => h.Key == S.Id) is not { } h) return ""; var l = new List<string>(); int own = h.Sets.Count(q => q.From is null), ch = h.Sets.Count - own; if (h.Panels.Any(q => !q.Empty)) l.Add(h.Panels.Any(q => q.At is null && !q.Empty) ? "rrjeta" : $"rrjeta te {h.Panels.Count(q => !q.Empty)} {(CanZone ? h.Panels.Count(q => !q.Empty) == 1 ? "zonë" : "zona" : h.Panels.Count(q => !q.Empty) == 1 ? "panel" : "panele")}");
            if (own > 0) l.Add($"{own} {(own == 1 ? "grup i vizatuar" : "grupe të vizatuara")}"); if (ch > 0) l.Add($"{ch} {(ch == 1 ? "grup i ndryshuar" : "grupe të ndryshuara")}"); if (h.Gone.Count > 0) l.Add($"{h.Gone.Count} {(h.Gone.Count == 1 ? "grup i hequr" : "grupe të hequra")}"); if (h.Cuts is { } cz) l.Add(cz.Count == 0 ? "një rrjetë për gjithë pllakën" : cz.Count == 1 ? "kufiri i zonave" : "kufijtë e zonave"); return string.Join(", ", l);
        }
    }
    /// <summary>A i përket elementi këtij kati (edhe kur është te një kat tjetër i grupit tip).</summary>
    public bool Holds(string id) => Fl.Slabs.Any(s => s.Id == id) || Fl.Copies > 1 && Fl.Slabs.Any(s => s.Id.Length > 0 && SlabChecks.Same(P, Fl, s).Contains(id));
    public void Saved() => Dirty = false;
    public void Unsaved() => Dirty = true;
    /// <summary>I njëjti kat i hapur përsëri (pas ruajtjes): zbrapsja, zgjedhja, shtresat dhe pamja mbeten.</summary>
    public void Adopt(SlabBench was)
    {
        if (was.Fl.Slabs.Count != Fl.Slabs.Count || was.Fl.Slabs.Zip(Fl.Slabs).Any(q => q.First.Id != q.Second.Id)) return; _undo.AddRange(was._undo); _redo.AddRange(was._redo); _shown.Clear(); _shown.UnionWith(was._shown); _under = was._under; _tool = was._tool; _dia = was._dia; _step = was._step; _count = was._count; _top = was._top;
        _fit = was._fit; _c = was._c; _k = was._k; Whole = was.Whole; Panel = was.Panel < Fd.Panels.Count ? was.Panel : -1; _cut = was._cut; foreach (var s in was.Selected) if (SlabHand.Find(Fd.Sets, SlabHand.Mark(s)) is { } m) _sel.Add(IdOf(m)); if (Fl.Slabs.FirstOrDefault(s => s.Id == was.S.Id) is { } e) { S = e; Lock(); } Version++;
    }

    // ------------------------------------------------------------------ rillogaritja

    static string Sig(List<HandSlab> all) => string.Join(";", all.OrderBy(h => h.Key, StringComparer.Ordinal).Select(h => h.Key + ":" + string.Join(",", h.Panels.Where(q => !q.Empty).Select(q => $"{q.At}|{q.BotX}|{q.BotY}|{q.TopX}|{q.TopY}|{q.Ang}")) + (h.Cuts is { } z ? "#" + string.Join("/", z.Select(l => string.Join(" ", l))) : "")));
    List<(HandSlab, PlanSheet.SlabEl)> Pairs(List<HandSlab> all) => all.Where(h => !h.Empty).Select(h => (h, Fl.Slabs.First(s => s.Id == h.Key))).ToList();
    void Put()
    {
        var keep = _sel.Select(id => _sets.TryGetValue(id, out var s) && s.Hand.Length == 0 ? (Id: "", Mark: SlabHand.Mark(s)) : (Id: id, Mark: (SlabMark?)null)).ToList(); string sig = Sig(_hands); bool again = sig != _meshes;
        if (again) { _auto = SlabDesign.Auto(P, Fl, _r, Pairs(_hands)); _meshes = sig; } Fd = SlabHand.Apply(_auto, _hands, _r); SlabSheet.Number(Fd, SlabSheet.OwnExtras(Fd, _r));
        _ids.Clear(); _sets.Clear(); int i = 0; foreach (var s in _auto.Sets) _ids[s] = $"p{i++}"; foreach (var s in Fd.Sets) { if (s.Hand.Length > 0) _ids[s] = s.Hand; _sets[_ids[s]] = s; }
        _checks.Clear(); _sel.Clear(); if (_after is { } a) _sel.AddRange(a.Where(_sets.ContainsKey)); else foreach (var (id, m) in keep) { string? now = m is null ? id : SlabHand.Find(Fd.Sets, m) is { } s ? IdOf(s) : null; if (now is not null && _sets.ContainsKey(now) && !_sel.Contains(now)) _sel.Add(now); }
        _after = null; Version++;
    }

    /// <summary>Një ndryshim: provohet mbi kopjen e të dhënave dhe hyn te zbrapsja; kthen false me arsyen te <see cref="Message"/>.</summary>
    bool Do(string what, Func<List<HandSlab>, string?> change)
    {
        if (Locked.Length > 0) return Say(Locked); var next = _hands.Select(h => h.Copy()).ToList(); _after = null; if (change(next) is { } err) { _after = null; return Say(err); }
        foreach (var h in next) h.Panels.RemoveAll(q => q.Empty); _undo.Add(_hands); if (_undo.Count > 200) _undo.RemoveAt(0); _redo.Clear(); _hands = next; Dirty = true; Put(); if (Panel >= Fd.Panels.Count) Panel = -1; Message = $"{what} · {Verdict()}"; Changed?.Invoke(); return true;
    }
    bool Say(string t) { Message = t; Changed?.Invoke(); return false; }
    public bool CanUndo => _undo.Count > 0 || _tool == SlabTool.Poly && _pts.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public void Undo() { if (!DropPoint()) Back(_undo, _redo, "U kthye mbrapsht"); }
    public void Redo() => Back(_redo, _undo, "U ribë");
    void Back(List<List<HandSlab>> from, List<List<HandSlab>> to, string t)
    {
        if (from.Count == 0) return; Cancel(); var was = _hands.SelectMany(h => h.Sets).Where(q => _sel.Contains(q.Id) && q.From is not null).ToList(); var next = from[^1];
        // grupi i programit që kthehet siç ishte mbetet i zgjedhur; ai që ribëhet me dorë, po ashtu
        var again = _sel.Select(id => Get(id) is { Hand.Length: 0 } s ? next.SelectMany(h => h.Sets).FirstOrDefault(q => q.From is { } m && Same(m, SlabHand.Mark(s)))?.Id : null).Where(id => id is not null).ToList();
        to.Add(_hands); _hands = next; from.RemoveAt(from.Count - 1); Dirty = true; Put(); if (Panel >= Fd.Panels.Count) Panel = -1; foreach (var q in was) if (!_sets.ContainsKey(q.Id) && SlabHand.Find(Fd.Sets, q.From!) is { } s && !_sel.Contains(IdOf(s))) _sel.Add(IdOf(s)); foreach (var id in again) if (_sets.ContainsKey(id!) && !_sel.Contains(id!)) _sel.Add(id!); Message = t; Changed?.Invoke();
    }
    static bool Same(SlabMark a, SlabMark b) => a.Top == b.Top && a.Role == b.Role && Math.Abs(a.Ang - b.Ang) < 0.5 && Math.Abs(a.X - b.X) < 5 && Math.Abs(a.Y - b.Y) < 5;

    // ------------------------------------------------------------------ kontrolli dhe sasitë

    public ElementCheck Check(string? id = null)
    {
        id ??= S.Id; if (_checks.TryGetValue(id, out var c)) return c; var s = Fl.Slabs.First(x => x.Id == id); c = new ElementCheck { Cat = Cat.Slab, Mark = Name(s), Level = SlabSheet.FloorName(Fl), Section = $"h={Num.Cm(s.H)}", HasRebar = true, Origin = "auto" };
        c.Lines.AddRange(SlabChecks.Lines(Fd, id, s.H)); return _checks[id] = c;
    }
    public Status State(string id) => Check(id).Status;
    public string Verdict() { var c = Check(); int bad = c.Lines.Count(l => !l.Ok); return $"{Name(S)} {(bad == 0 ? $"kalon {c.Lines.Count}/{c.Lines.Count}" : $"nuk kalon: {bad} nga {c.Lines.Count}")}"; }
    /// <summary>Hekuri i soletës ose i gjithë katit: kg dhe kg/m².</summary>
    public (double Kg, double PerM2) Steel(bool floor = false)
    {
        var of = Fd.Sets.Where(s => floor || ReferenceEquals(s.Panel >= 0 && s.Panel < Fd.Panels.Count ? Fd.Panels[s.Panel].P.S : OwnerOf(SlabHand.Mid(s)), S)); double kg = of.Sum(s => s.Weight), m2 = (floor ? Fd.Panels.Select(p => p.P.S).Distinct() : new[] { S }).Sum(s => Math.Abs(Geo.Area(s.Outer)) - s.Holes.Sum(h => Math.Abs(Geo.Area(h)))) / 1e6;
        return (kg, m2 > 0 ? kg / m2 : 0);
    }
    /// <summary>Kërkesa më e ngushtë që mban grupi (tek mbështetja, kolona ose fusha ku kalon); null kur nuk mban asnjë.</summary>
    public SlabNeed? NeedOf(SlabSet s) => Worst(s);
    /// <summary>Ku është kërkesa, me fjalë: "aksi 3", "kolona K8", "mesi i panelit".</summary>
    public string Where(SlabNeed n)
    {
        if (n.Kind == "kolona") return "kolona " + n.Name; if (n.Kind == "hapësira") return "mesi i panelit"; if (n.Pts.Count == 0) return n.Kind; var q = n.Pts[n.Pts.Count / 2];
        var g = P.Grids.Where(g => g.C is null && (g.Tower.Length == 0 || Fl.Tower.Length == 0 || g.Tower == Fl.Tower) && Math.Abs((g.B - g.A).Unit.Dot(n.W)) < 0.35).Select(g => (g.Name, D: Math.Abs((g.B - g.A).Unit.Cross(q - g.A)))).Where(x => x.D < 600).OrderBy(x => x.D).FirstOrDefault();
        return g.Name is { Length: > 0 } a ? $"{n.Kind} te aksi {a}" : n.Kind;
    }
    SlabNeed? Worst(SlabSet s)
    {
        if (s.Bent) return s.Pieces().Select(Worst).Where(n => n is not null).OrderBy(n => n!.Need > 0 ? n.Now / n.Need : double.MaxValue).FirstOrDefault();
        var box = Box.Empty; foreach (var b in s.Bars) { box.Add(b.S); box.Add(b.E); } box = box.Inflate(Math.Max(300, s.S)); SlabNeed? best = null; double at = double.MaxValue;
        foreach (var n in Fd.Needs)
        {
            if (n.Layer != s.Layer || Math.Abs(n.W.Dot(s.W)) < 0.9 || s.Role == SlabSet.Mesh != (n.Kind == "hapësira") || !n.Pts.Any(q => box.Contains(q) && Touches(s, q))) continue; double u = n.Need > 0 ? n.Now / n.Need : double.MaxValue; if (u < at) { at = u; best = n; }
        }
        return best;
    }
    static bool Touches(SlabSet s, P2 q)
    {
        double t = q.Dot(s.N), a = q.Dot(s.W); return s.Bars.Any(b => Math.Abs(b.S.Dot(s.N) - t) <= Math.Max(300, s.S) && a >= Math.Min(b.S.Dot(s.W), b.E.Dot(s.W)) - 50 && a <= Math.Max(b.S.Dot(s.W), b.E.Dot(s.W)) + 50);
    }

    // ================================================================== rrjetat dhe këndi

    /// <summary>Rrjeta dhe këndi ndryshojnë te gjithë soleta, jo vetëm te paneli i klikuar.</summary>
    public bool Whole { get => _all || Pd is null || Fd.Panels.Count(q => q.P.S == S) == 1; set { _all = value; Changed?.Invoke(); } }
    bool _all;
    public IEnumerable<SlabPanelDesign> Scope => Whole ? Fd.Panels.Where(q => q.P.S == S) : new[] { Pd! };
    static int Dir(SlabPanelDesign pd, bool x) => Math.Abs(pd.W[0].X) >= Math.Abs(pd.W[0].Y) == x ? 0 : 1;
    /// <summary>Rrjeta e shtresës: Ø dhe hapi (mm); të përziera → më e shpeshta, me shenjën Mixed.</summary>
    public (double D, double S, bool Mixed) MeshOf(bool top, bool x)
    {
        var all = Scope.Select(pd => top ? pd.Top[Dir(pd, x)] : pd.Bot[Dir(pd, x)]).Where(m => m.D > 0).ToList(); if (all.Count == 0) return default; var g = all.GroupBy(m => m).OrderByDescending(q => q.Count()).ToList(); return (g[0].Key.D, g[0].Key.S, g.Count > 1);
    }
    /// <summary>As e rrjetës dhe As që duhet te paneli më i ngarkuar (mm²/m).</summary>
    public (double Prov, double Need) MeshAs(bool top, bool x) => Scope.Select(pd => { int j = Dir(pd, x); return top ? (pd.ProvTop(j), pd.AsTop[j]) : (pd.ProvBot(j), pd.AsBot[j]); }).OrderBy(q => q.Item2 > 0 ? q.Item1 / q.Item2 : 1e9).FirstOrDefault();
    HandSlabPanel PanelIn(List<HandSlab> next)
    {
        var h = For(next, S); if (Whole) { var w = h.Panels.FirstOrDefault(q => q.At is null); if (w is null) h.Panels.Insert(0, w = new HandSlabPanel()); return w; }
        var pd = Pd!; var own = h.Panels.FirstOrDefault(q => q.At is { } a && pd.A.Contains(a)); if (own is null) { var c = pd.A.Contains(pd.P.Pole) ? pd.P.Pole : pd.A.Cells.MinBy(q => (q - pd.P.Pole).Len); h.Panels.Add(own = new HandSlabPanel { At = new P2(Math.Round(c.X), Math.Round(c.Y)) }); } return own;
    }
    public bool SetMesh(bool top, bool x, int? dia = null, double? step = null)
    {
        var (d0, s0, _) = MeshOf(top, x); if (d0 <= 0 && dia is null) dia = (int)_r.SlabMinDia; double d = dia ?? d0, s = step ?? (s0 > 0 ? s0 : 200); if (s < 50 || s > 400) return Say("Hapi i rrjetës: nga 5 deri 40 cm.");
        return Do($"Rrjeta {(top ? "sipër" : "poshtë")} {(x ? "X" : "Y")} {Text(d, s)}{(Whole ? "" : CanZone ? " te zona" : " te paneli")}", next =>
        {
            var q = PanelIn(next); if (Whole) foreach (var o in For(next, S).Panels) o.Set(top, x, null); _prog ??= SlabDesign.Auto(P, Fl, _r); bool same = Whole && Fd.Panels.Select((pd, i) => (pd, i)).Where(o => o.pd.P.S == S).All(o => { var a = _prog.Panels[o.i]; int j = Dir(a, x); var m = top ? a.Top[j] : a.Bot[j]; return Math.Abs(m.D - d) < 0.1 && Math.Abs(m.S - s) < 0.5; });
            q.Set(top, x, same ? null : Text(d, s)); return null;
        });
    }
    /// <summary>Këndi i shufrave X (gradë nga horizontalja).</summary>
    public double Angle => Scope.FirstOrDefault() is { } pd ? SlabHand.Deg(pd.W[Dir(pd, true)]) : 0;
    public bool SetAngle(double? deg) => deg is { } a && Math.Abs(a) > 90 ? Say("Këndi: nga −90 deri 90 gradë.") : Do(deg is null ? "Rrjeta u kthye sipas aksit" : $"Rrjeta në {Num.F(deg.Value, "0.#")}°", next => { var q = PanelIn(next); if (Whole) foreach (var o in For(next, S).Panels) o.Ang = null; q.Ang = deg; return null; });
    public bool HandMesh => _hands.FirstOrDefault(h => h.Key == S.Id) is { } h && h.Panels.Any(q => !q.Empty && (Whole || q.At is { } a && Pd!.A.Contains(a)));
    public bool ResetMesh() => !HandMesh ? Say("Rrjeta është ajo e programit.") : Do("Rrjeta u kthye te ajo e programit", next => { var h = For(next, S); h.Panels.RemoveAll(q => Whole || q.At is { } a && Pd!.A.Contains(a)); return null; });
    public bool HandSlabNow => _hands.FirstOrDefault(h => h.Key == S.Id) is { Empty: false };
    public bool ResetSlab() => !HandSlabNow ? Say("Soleta është si e armon programi.") : Do("Soleta u kthye te armimi i programit", next => { var h = For(next, S); h.Panels.Clear(); h.Sets.Clear(); h.Gone.Clear(); h.Cuts = null; return null; });

    // ================================================================== grupet e shufrave

    string NewId(List<HandSlab> all) => $"m{all.SelectMany(h => h.Sets).Select(q => q.Id.Length > 1 && int.TryParse(q.Id.AsSpan(1), out int k) ? k : 0).DefaultIfEmpty(0).Max() + 1}";
    /// <summary>Grupi si formë me dorë brenda <paramref name="next"/>; ai i programit merret herën e parë që ndryshon.</summary>
    HandSlabSet? Hold(List<HandSlab> next, string id)
    {
        if (next.SelectMany(h => h.Sets).FirstOrDefault(q => q.Id == id) is { } own) return own; if (Get(id) is not { } s) return null; var t = SlabHand.Take(s, NewId(next)); if (OwnerOf(SlabHand.Mid(s)) is not { } e) return null; For(next, e).Sets.Add(t); SlabNotes.Link(next, t.From!, t.Id); return t;
    }
    /// <summary>Grupi kalon te soleta ku ndodhet tani.</summary>
    void Own(List<HandSlab> next, HandSlabSet q)
    {
        var e = OwnerOf(HandShape.Mid(q)); if (e is null) return; var at = next.First(h => h.Sets.Contains(q)); if (at.Key == e.Id) return; at.Sets.Remove(q); For(next, e).Sets.Add(q);
    }
    string? Bad(HandSlabSet q)
    {
        double max = q.Lines().Max(l => l.B - l.A) + q.Leg0 + q.Leg1, min = q.Lines().Min(l => l.B - l.A); if (min < 150) return "Shufra del më e shkurtër se 15 cm."; if (max > _r.MaxBarLength + 1) return $"Shufra del {Num.Cm(max)} cm, më e gjatë se {Num.Cm(_r.MaxBarLength)} cm: prite me mbivendosje.";
        if (q.S is < 30 or > 1000) return "Hapi: nga 3 deri 100 cm."; return q.N > 1000 ? "Shumë shufra në një grup." : null;
    }
    bool Change(string what, Func<HandSlabSet, string?> f) => _sel.Count == 0 ? Say("Zgjidh një grup shufrash.") : Do(what, next =>
    {
        var ids = new List<string>(); foreach (var id in _sel) { if (Hold(next, id) is not { } q) continue; if ((f(q) ?? Bad(q)) is { } err) return err; Own(next, q); ids.Add(q.Id); } _after = ids; return null;
    });
    bool Add(string what, IReadOnlyList<HandSlabSet> sets) => sets.Count == 0 ? Say("Këtu nuk ka vend për shufra.") : Do(what, next =>
    {
        var ids = new List<string>(); foreach (var q in sets) { if (Bad(q) is { } err) return err; if (OwnerOf(HandShape.Mid(q)) is not { } e) return "Kliko brenda soletës."; q.Id = NewId(next); For(next, e).Sets.Add(q); ids.Add(q.Id); }
        _after = ids; static SlabRow Row(HandSlabSet q) { var w = HandShape.Dir(q); return RowOf(q.Role, q.Top, Math.Abs(w.X) >= Math.Abs(w.Y) - 1e-9); } if (!sets.Any(q => _shown.Contains(Row(q)))) _shown.Clear(); foreach (var q in sets) _shown.Add(Row(q)); return null;
    });
    string Many => _sel.Count > 1 ? $"{_sel.Count} grupe: " : "";

    public bool SetDia(int d) => Change($"{Many}Ø{d}", q => { q.Dia = d; return null; });
    public bool SetStep(double s) => s is < 30 or > 1000 ? Say("Hapi: nga 3 deri 100 cm.") : Change($"{Many}çdo {Num.Cm5(s)} cm", q => { HandShape.Step(q, s); return null; });
    public bool SetCount(int n) => n is < 1 or > 1000 ? Say("Të paktën një shufër.") : Change($"{Many}{n} copa", q => { HandShape.Zone(q, HandShape.T0(q), n); return null; });
    /// <summary>Zona e shpërndarjes (mm), nga shufra e parë te e fundit.</summary>
    public bool SetZone(double w) => Change($"{Many}zona {Num.Cm(w)} cm", q => { HandShape.Zone(q, HandShape.T0(q), (int)Math.Floor(w / q.Pitch + 0.02) + 1); return null; });
    /// <summary>Gjatësia në plan pa këmbët; zgjatet njësoj në të dy anët.</summary>
    public bool SetLength(double len) => Change($"{Many}gjatësia {Num.Cm(len)} cm", q => { double add = len - HandShape.Len(q); HandShape.End(q, false, -add / 2); HandShape.End(q, true, add / 2); return null; });
    /// <summary>Këmbët e fillimit dhe të fundit (mm); null = si janë.</summary>
    public bool SetLegs(double? a, double? b) => a is < 0 or > 1000 || b is < 0 or > 1000 ? Say("Këmba: nga 0 deri 100 cm.") : Change($"{Many}këmbët", q => { if (q.Bent) return "Shufra e përkulur në plan nuk ka këmbë: shto një kulm te fundi i saj."; if (a is { } x) q.Leg0 = x; if (b is { } y) q.Leg1 = y; HandShape.Free(q); return null; });
    /// <summary>Këndi i grupit rreth qendrës së tij; null = sipas aksit të panelit.</summary>
    public bool SetBarAngle(double? deg) => Change($"{Many}{(deg is { } a ? $"këndi {Num.F(a, "0.#")}°" : "sipas aksit")}", q => { double to = deg ?? Near(HandShape.Mid(q), HandShape.Deg(q)); HandShape.Turn(q, HandShape.Mid(q), to - HandShape.Deg(q)); return null; });
    public bool SetTop(bool top) => Change(top ? "sipër" : "poshtë", q => { q.Top = top; return null; }) && Reveal();
    bool Reveal() { foreach (var s in Selected) _shown.Add(RowOf(s)); Version++; Changed?.Invoke(); return true; }
    public bool Shift(P2 v) => Change("U zhvendos", q => { q.At += v; return null; });
    public bool DeletePicked()
    {
        if (Note is not null) return DeleteNote(); if (_sel.Count == 0 && Cut >= 0) return DeleteCut(); if (_sel.Count == 0) return Say("Zgjidh një grup shufrash."); int n = Selected.Sum(s => s.Count); return Do($"U hoqën {n} shufra", next =>
        {
            foreach (var id in _sel)
            {
                if (next.FirstOrDefault(h => h.Sets.Any(q => q.Id == id)) is { } h) { var q = h.Sets.First(x => x.Id == id); h.Sets.Remove(q); if (q.From is { } m) h.Gone.Add(m); }
                else if (Get(id) is { } s && OwnerOf(SlabHand.Mid(s)) is { } e) For(next, e).Gone.Add(SlabHand.Mark(s));
            }
            _after = new(); return null;
        });
    }
    /// <summary>Grupi ka ndryshime me dorë (ose është i ri).</summary>
    public bool HandPicked => _sel.Any(id => id.StartsWith('m'));
    /// <summary>Grupet e zgjedhura kthehen si i vë programi; të rejat hiqen.</summary>
    public bool ResetPicked() => !HandPicked ? Say("Ky grup është ai i programit.") : Do("U kthye te ajo e programit", next => { var back = next.SelectMany(h => h.Sets).Where(q => _sel.Contains(q.Id)).ToList(); foreach (var h in next) h.Sets.RemoveAll(back.Contains); return null; });

    /// <summary>Drejtimi i panelit më afër këndit të dhënë (gradë).</summary>
    double Near(P2 at, double deg) => Dirs(at).Select(SlabHand.Deg).OrderBy(a => { double d = Math.Abs(a - deg) % 180; return Math.Min(d, 180 - d); }).First();
    P2[] Dirs(P2 q) => (Fd.Panels.FirstOrDefault(p => p.A.Contains(q)) ?? Fd.Panels.Where(p => p.P.S == S).DefaultIfEmpty(Fd.Panels.FirstOrDefault()).MinBy(p => p is null ? 0 : (p.P.Pole - q).Len)) is { } pd ? new[] { pd.W[0], pd.W[1] } : new[] { new P2(1, 0), new P2(0, 1) };
    double Cover(PlanSheet.SlabEl s) => s.Kind == SlabKind.Raft ? P.Info.CoverFoundation : P.Info.CoverSlab;
    /// <summary>Këmba e zakonshme: lartësia e soletës pa shtresat mbrojtëse.</summary>
    public double LegFor(PlanSheet.SlabEl s) => Math.Max(100, Num.Down(s.H - 2 * Cover(s), 50));
}

/// <summary>Gjeometria e një grupi me dorë: zgjatja e skajeve, zona e shpërndarjes, rrotullimi dhe pasqyrimi.</summary>
public static class HandShape
{
    public static double T0(HandSlabSet q) => q.Rows is { Count: > 0 } r ? r[0][0] : 0;
    public static double T1(HandSlabSet q) => q.Rows is { Count: > 0 } r ? r[^1][0] : (q.N - 1) * q.Pitch;
    public static double A(HandSlabSet q) => q.Rows is { Count: > 0 } r ? r.Min(x => x[1]) : q.Bent ? Math.Min(0, q.Path!.Min(x => x[0])) : 0;
    public static double B(HandSlabSet q) => q.Rows is { Count: > 0 } r ? r.Max(x => x[2]) : q.Bent ? Math.Max(0, q.Path!.Max(x => x[0])) : q.L;
    /// <summary>Gjatësia në plan (mesatarja kur shufrat ndryshojnë).</summary>
    public static double Len(HandSlabSet q) => q.Lines().Average(l => l.B - l.A);
    public static P2 Point(HandSlabSet q, double t, double a) => q.At + q.W.Perp * t + q.W * a;
    /// <summary>Mesi i grupit; te polilinja mesi përgjatë shufrës së mesit.</summary>
    public static P2 Mid(HandSlabSet q) => q.Bent ? SlabBar.Along(q.Verts((T0(q) + T1(q)) / 2), q.L / 2) : Point(q, (T0(q) + T1(q)) / 2, (A(q) + B(q)) / 2);
    /// <summary>Këndi i shufrave në plan (gradë); te polilinja ai i brinjës më të gjatë.</summary>
    public static double Deg(HandSlabSet q) { if (!q.Bent) return q.Ang; var v = q.Verts(0); var (a, b) = new SlabBar(0, v[0], v[^1], 0, 0, 0) { Via = v.GetRange(1, v.Count - 2) }.Long; return SlabHand.Deg(b - a); }
    public static P2 Dir(HandSlabSet q) => q.Bent ? new P2(1, 0).Rot(Deg(q) * Math.PI / 180) : q.W;
    /// <summary>Drejtimi ku shufrat e përkulura përsëriten pa u kryqëzuar: ai që i lë brinjët sa më larg njëra-tjetrës.</summary>
    public static P2 Across(IReadOnlyList<P2> p)
    {
        var chord = p[^1] - p[0]; var c = chord.Len > 1 ? chord.Unit.Perp : (p[1] - p[0]).Unit.Perp; var best = c; double at = double.MinValue;
        for (int k = 0; k < 360; k++) { var d = c.Rot(k * Math.PI / 360 * (k % 2 == 0 ? 1 : -1)); double s = HandSlabSet.Slant(p, d) + 0.05 * Math.Abs(d.Dot(c)); if (s > at + 1e-6) { at = s; best = d; } } return best;
    }
    /// <summary>Grupi merr vijën <paramref name="p"/> si shufër të parë; të tjerat shkojnë drejt <paramref name="side"/>.</summary>
    public static void Bend(HandSlabSet q, IReadOnlyList<P2> p, P2 side)
    {
        q.Rows = null; q.Cut = 0; q.Leg0 = q.Leg1 = 0; q.At = p[0]; q.L = Math.Round(SlabBar.Len(p), 1); if (p.Count < 3) { var v = p[^1] - p[0]; q.Path = null; q.Ang = Math.Atan2(v.Y, v.X) * 180 / Math.PI; if (v.Perp.Dot(side) < 0) q.At += v.Unit.Perp * (-(q.N - 1) * q.S); Canon(q); return; }
        var n = Across(p); if (n.Dot(side) < 0) n = n * -1; var w = n.Perp * -1; q.Ang = Math.Atan2(w.Y, w.X) * 180 / Math.PI; q.Path = p.Skip(1).Select(x => new[] { Math.Round((x - p[0]).Dot(w), 1), Math.Round((x - p[0]).Dot(n), 1) }).ToList(); Canon(q);
    }
    /// <summary>Shufra <paramref name="t"/> e grupit merr një vijë tjetër; numri, hapi dhe ana mbeten.</summary>
    public static void Reshape(HandSlabSet q, double t, IReadOnlyList<P2> p) { var side = q.W.Perp; int k = (int)Math.Round(t / q.Pitch); Bend(q, p, side); var n = q.W.Perp; if (n.Dot(side) < 0) n = n * -1; q.At += n * (-k * q.Pitch); }
    /// <summary>Pjesa e vijës nga largësia <paramref name="a"/> te <paramref name="b"/>.</summary>
    public static List<P2> Part(IReadOnlyList<P2> p, double a, double b)
    {
        var l = new List<P2> { SlabBar.Along(p, a) }; double at = 0; for (int i = 1; i < p.Count - 1; i++) { at += (p[i] - p[i - 1]).Len; if (at > a + 1 && at < b - 1) l.Add(p[i]); } l.Add(SlabBar.Along(p, b)); return l;
    }
    public static P2[] Frame(HandSlabSet q) { if (q.Bent) return q.Verts(T0(q)).Concat(Enumerable.Reverse(q.Verts(T1(q)))).ToArray(); double t0 = T0(q), t1 = T1(q), a = A(q), b = B(q); return new[] { Point(q, t0, a), Point(q, t0, b), Point(q, t1, b), Point(q, t1, a) }; }

    /// <summary>Gjatësia e prerjes del përsëri nga ajo në plan.</summary>
    public static void Free(HandSlabSet q) { q.Cut = 0; if (q.Rows is { } r) for (int i = 0; i < r.Count; i++) if (r[i].Length > 3) r[i] = r[i][..3]; }
    /// <summary>Zhvendos fillimin ose fundin e të gjitha shufrave me <paramref name="d"/> përgjatë tyre.</summary>
    public static void End(HandSlabSet q, bool end, double d)
    {
        Free(q); if (q.Bent) { var v = q.Verts(0); int i = end ? v.Count - 1 : 0, j = end ? i - 1 : 1; v[i] += (v[i] - v[j]).Unit * (end ? d : -d); Reshape(q, 0, v); return; } if (q.Rows is { } r) { foreach (var x in r) x[end ? 2 : 1] += d; q.L = Math.Round(Len(q), 1); return; } if (!end) q.At += q.W * d; q.L = Math.Round(q.L + (end ? d : -d), 1);
    }
    /// <summary>n shufra me hapin e grupit, e para te <paramref name="t0"/>; te shufrat e ndryshme gjatësitë ndërfuten.</summary>
    public static void Zone(HandSlabSet q, double t0, int n)
    {
        n = Math.Max(1, n); if (q.Rows is not { Count: > 0 } r) { q.At += q.W.Perp * t0; q.Count = n; return; } q.Rows = Enumerable.Range(0, n).Select(i => At(r, t0 + i * q.S)).ToList(); q.Count = n;
        static double[] At(List<double[]> r, double t)
        {
            int k = r.FindIndex(x => x[0] >= t - 1e-6); if (k < 0) return new[] { t, r[^1][1], r[^1][2] }; if (k == 0 || Math.Abs(r[k][0] - t) < 1) return new[] { t, r[k][1], r[k][2] }; double f = (t - r[k - 1][0]) / (r[k][0] - r[k - 1][0]); return new[] { t, Math.Round(r[k - 1][1] + f * (r[k][1] - r[k - 1][1]), 1), Math.Round(r[k - 1][2] + f * (r[k][2] - r[k - 1][2]), 1) };
        }
    }
    /// <summary>Hapi i ri në të njëjtën zonë; teprica ndahet në dy anët.</summary>
    public static void Step(HandSlabSet q, double s) { double t0 = T0(q), w = T1(q) - t0; q.S = s; double p = q.Pitch; int n = q.N == 1 ? 1 : (int)Math.Floor(w / p + 0.02) + 1; Zone(q, t0 + (w - (n - 1) * p) / 2, n); }
    public static void Turn(HandSlabSet q, P2 c, double deg) { q.At = c + (q.At - c).Rot(deg * Math.PI / 180); q.Ang += deg; Canon(q); }
    /// <summary>Pasqyron grupin përkundrejt vijës që kalon nga <paramref name="o"/> në drejtimin <paramref name="u"/>.</summary>
    public static void Mirror(HandSlabSet q, P2 o, P2 u)
    {
        P2 Of(P2 v) => u * (2 * v.Dot(u)) - v; double t1 = T1(q) + T0(q); var n = Of(q.W.Perp); var w = Of(q.W); q.At = o + Of(q.At - o) + n * t1; if (q.Rows is { } r) { foreach (var x in r) x[0] = Math.Round(t1 - x[0], 1); r.Reverse(); } if (q.Bent) foreach (var x in q.Path!) x[1] = -x[1]; q.Ang = Math.Atan2(w.Y, w.X) * 180 / Math.PI; Canon(q);
    }
    /// <summary>Këndi mbahet nga −90 në 90 gradë: përndryshe shufrat lexohen nga ana tjetër, pa lëvizur.</summary>
    public static void Canon(HandSlabSet q)
    {
        double a = q.Ang % 360; if (a > 180) a -= 360; if (a <= -180) a += 360; q.Ang = Math.Round(a, 4); if (a > -90 + 1e-6 && a <= 90 + 1e-6) return;
        if (q.Bent) { var v = q.Verts(T1(q)); v.Reverse(); double g = Math.Round(a > 0 ? a - 180 : a + 180, 4); q.At = v[0]; q.Ang = g; q.Path = v.Skip(1).Select(x => new[] { Math.Round((x - v[0]).Dot(q.W), 1), Math.Round((x - v[0]).Dot(q.W.Perp), 1) }).ToList(); return; } double t1 = T1(q) + T0(q), b = B(q); q.At += q.W.Perp * t1 + q.W * b; (q.Leg0, q.Leg1) = (q.Leg1, q.Leg0);
        if (q.Rows is { } r) { foreach (var x in r) { x[0] = Math.Round(t1 - x[0], 1); (x[1], x[2]) = (Math.Round(b - x[2], 1), Math.Round(b - x[1], 1)); } r.Reverse(); } q.Ang = Math.Round(a > 0 ? a - 180 : a + 180, 4);
    }
}
