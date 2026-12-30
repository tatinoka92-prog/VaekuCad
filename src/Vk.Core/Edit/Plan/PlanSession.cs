using System.Text.Json;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// Puna e dritares "Plani i strukturave", pa ekran: modeli i burimit (Revit/MIDAS, nuk preket), ndryshimet me radhë, zbrapsja dhe
/// përsëritja, emrat e elementeve si në plan dhe kontrolli i modelit të ndryshuar. Shënimet (etiketat, kuotat) janë pjesë e së njëjtës
/// histori: Ctrl+Z kthen veprimin e fundit, cilido qoftë.
/// </summary>
public sealed class PlanSession
{
    readonly record struct State(PlanFile File, PlanNotes Notes);
    readonly Stack<State> _undo = new(), _redo = new();
    ManualFile _manual;
    string _saved = "";
    /// <summary>Emrat e kateve (çelësi → emri) me të cilët është shkruar hekuri me dorë, dhe ata të ndryshimeve të ruajtura.</summary>
    Dictionary<string, string> _manNames = new(), _savedNames = new();
    (string Key, DateTime At)? _merge;

    public VkProject Source { get; }
    public Urim Rules { get; private set; }
    public PlanFile File { get; private set; }
    public PlanNotes Notes { get; private set; }
    /// <summary>Vizatimet e arkitektit të lexuara (sfondi); ruhen më vete, jo me çdo hap të zbrapsjes.</summary>
    public UnderFile Under { get; set; } = new();
    /// <summary>Gjeometria e tanishme: burimi me të gjitha ndryshimet (pa hekurin).</summary>
    public VkProject Live { get; private set; } = new();
    public List<string> Log { get; } = new();
    /// <summary>Rritet me çdo ndryshim të gjeometrisë: puna në sfond e hedh rezultatin e vjetër.</summary>
    public int Version { get; private set; }
    public bool CanUndo => _undo.Count > 0;
    /// <summary>Sa hapa kthehen me Ctrl+Z.</summary>
    public int Depth => _undo.Count;
    public bool CanRedo => _redo.Count > 0;
    public bool Dirty => Stamp() != _saved;

    List<PlanSheet.Floor>? _floors;
    readonly Dictionary<string, string> _names = new();

    /// <param name="source">Projekti i ngarkuar, para ndryshimeve të planit.</param>
    public PlanSession(VkProject source, PlanFile file, PlanNotes? notes, Urim rules, ManualFile? manual = null)
    {
        Source = source; File = file.Clone(); Notes = notes?.Clone() ?? new PlanNotes(); Rules = rules; _manual = manual ?? source.Manual;
        _manNames = PlanLevels.Names(Source, File); if (_manual.Loose) _manual.Stamp(Geometry(File), Rules.For(Source.Info)); Notes.RenameLevels(Sources.LevelNames.Cleaned(source));
        Rebuild();
        Saved();
    }

    string Stamp() => JsonSerializer.Serialize(File, VkJson.Options) + JsonSerializer.Serialize(Notes, VkJson.Options);
    public void Saved() { _saved = Stamp(); _savedNames = PlanLevels.Names(Source, File); _savedFile = File.Clone(); }
    PlanFile _savedFile = new();

    /// <summary>Kthen ndryshime të paruajtura (rikuperimi): mbeten të paruajtura dhe zbrapsen me një hap.</summary>
    public void Restore(PlanFile file, PlanNotes notes) { Push(); _redo.Clear(); _merge = null; File = file.Clone(); Notes = notes.Clone(); Rebuild(); }

    /// <summary>Rregulla ose hekur me dorë të ri nga dritaret e tjera: plani rillogaritet, ndryshimet dhe zbrapsja mbeten.</summary>
    public void Use(Urim rules, ManualFile manual) { Rules = rules; _manual = manual; if (manual.Loose) manual.Stamp(Geometry(_savedFile), rules.For(Source.Info)); _manNames = _savedNames; Rebuild(); }

    void Rebuild()
    {
        Log.Clear();
        var p = PlanEdit.GeoClone(Source);
        PlanEdit.ApplyAll(p, File, Log);
        ColumnAnalysis.ApplySections(p, ManualFor(File, p), Rules);
        Set(p);
    }
    VkProject Geometry(PlanFile file) { var p = PlanEdit.GeoClone(Source); PlanEdit.ApplyAll(p, file); return p; }

    void Set(VkProject p) { Live = p; Version++; _floors = null; _names.Clear(); }

    /// <summary>
    /// Hekuri me dorë pa seksionet e kolonave që ndryshohen te plani: një seksion ruhet vetëm në një vend, dhe vlen ndryshimi i fundit. Emrat e
    /// boshteve dhe të kateve janë ata të modelit me këto ndryshime.
    /// </summary>
    public ManualFile ManualFor(PlanFile file)
    {
        if (_manual.Columns.Count == 0 || ReferenceEquals(file, File) || JsonSerializer.Serialize(file, VkJson.Options) == JsonSerializer.Serialize(File, VkJson.Options)) return ManualFor(file, Live);
        return ManualFor(file, Geometry(file));
    }

    ManualFile ManualFor(PlanFile file, VkProject live) => ManualIn(file).Follow(live, Rules.For(Source.Info));

    ManualFile ManualIn(PlanFile file)
    {
        var names = PlanLevels.Names(Source, file);
        var ids = file.Ops.Where(o => o.Kind == PlanKinds.Section).SelectMany(o => o.Ids).ToHashSet();
        if (ids.Count == 0 || !_manual.Columns.Any(c => c.Section.Length > 0)) return Renamed(_manual, _manNames, names);
        var src = Source.Levels.GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First().Name);
        var m = Renamed(_manual, _manNames, src).Follow(Source, Rules.For(Source.Info)).Clone();
        foreach (var s in Columns.Stacks(Source, Rules.For(Source.Info)))
        {
            string grid = s.Where;
            foreach (var st in s.Storeys.Where(t => ids.Contains(t.Col.Id)))
                foreach (var sp in m.Columns.Where(c => c.Section.Length > 0 && m.For(Columns.BaseMark(st.Col.Mark), grid, st.BaseName) == c)) sp.Section = "";
        }
        return Renamed(m, src, names);
    }

    /// <summary>Hekuri me dorë me emrat e rinj të kateve ("KATI 1" i futur para riemërtimit vlen për të njëjtin kat).</summary>
    static ManualFile Renamed(ManualFile m, Dictionary<string, string> from, Dictionary<string, string> to)
    {
        var map = PlanLevels.Renames(from, to);
        // kati që u nda në kulla: hekuri me dorë vlen te secila ("KATI 1" → "KULLA A · KATI 1" dhe "KULLA B · KATI 1")
        var split = from.Select(f => (f.Value, To: to.Where(t => !from.ContainsKey(t.Key) && t.Key.StartsWith(f.Key + "@@", StringComparison.Ordinal) && t.Key.IndexOf('@', f.Key.Length + 2) < 0).Select(t => t.Value).ToList())).Where(x => x.To.Count > 0).ToList();
        bool Is(string was, string l) => string.Equals(was.Trim(), l.Trim(), StringComparison.OrdinalIgnoreCase);
        // kolonat kanë një specifikim për çdo kat, muret një rresht për çdo kat brenda hekurit të murit
        if (split.Count > 0 && m.Columns.Select(c => c.Level).Concat(m.Walls.SelectMany(w => w.Levels).Select(l => l.Level)).Any(l => split.Any(x => Is(x.Value, l))))
        {
            m = m.Clone();
            foreach (var (was, l) in split)
            {
                foreach (var c in m.Columns.Where(c => Is(was, c.Level)).ToList())
                    foreach (var nm in l) { var q = JsonSerializer.Deserialize<ManualSpec>(JsonSerializer.Serialize(c, VkJson.Options), VkJson.Options)!; q.Level = nm; m.Columns.Add(q); }
                foreach (var w in m.Walls) foreach (var h in w.Levels.Where(h => Is(was, h.Level)).ToList()) foreach (var nm in l) { var q = h.Copy(); q.Level = nm; w.Levels.Add(q); }
            }
        }
        if (map.Count == 0 || !m.Columns.Any(c => map.ContainsKey(c.Level.Trim())) && !m.Walls.Any(w => w.Levels.Any(l => map.ContainsKey(l.Level.Trim())))) return m;
        m = m.Clone();
        foreach (var c in m.Columns) if (map.TryGetValue(c.Level.Trim(), out var n)) c.Level = n;
        foreach (var l in m.Walls.SelectMany(w => w.Levels)) if (map.TryGetValue(l.Level.Trim(), out var n)) l.Level = n;
        return m;
    }

    /// <summary>Shënimet e planit (etiketat e lëvizura) ndjekin katin kur ai merr emër tjetër.</summary>
    void NotesFollow(Dictionary<string, string> before) => Notes.RenameLevels(PlanLevels.Renames(before, PlanLevels.Names(Source, File)));

    /// <summary>Tabela e kateve e modelit të tanishëm.</summary>
    public LevelTable Levels() => LevelTable.Of(this);

    // ------------------------------------------------------------------------------------------------ ndryshimet

    /// <summary>Provon ndryshimet mbi një kopje: gjeometria dhe pasojat (asgjë nuk ruhet).</summary>
    public (VkProject P, PlanResult Res) Try(IReadOnlyList<PlanOp> ops)
    {
        var p = PlanEdit.GeoClone(Live); var all = new PlanResult();
        // kullat tip hiqen para ndryshimit dhe dalin përsëri nga origjinali i ndryshuar
        var typed = Typed(File); if (typed.Count > 0) PlanTowers.Strip(p, typed);
        foreach (var op in ops.Where(o => o.Tower is not { Link: true }).Concat(typed).Concat(ops.Where(o => o.Tower is { Link: true })))
        {
            bool old = typed.Contains(op);
            if (!old && PlanTowers.Locked(op, typed) is { } why) { all.Error = why; break; }
            var r = PlanEdit.Apply(p, op, NameOf(p));
            if (!old) foreach (var e in r.Effects) if (!all.Effects.Any(f => f.Name == e.Name && f.What == e.What && f.Value == e.Value)) all.Effects.Add(e);
            all.Changed.UnionWith(r.Changed);
            if (!r.Ok) { all.Error = r.Error; break; }
        }
        return (p, all);
    }

    static List<PlanOp> Typed(PlanFile f) => f.Ops.Where(o => o.Tower is { Link: true }).ToList();

    // ------------------------------------------------------------------------------------------------ kullat

    /// <summary>Kati që hapet për këtë kat: te kulla tip ai përkatës i origjinalit (kulla tip nuk ndryshohet dhe nuk vizatohet më vete).</summary>
    public Level Home(Level l)
    {
        if (l.Tower.Length == 0 || Live.Towers?.FirstOrDefault(t => t.Name == l.Tower) is not { Like.Length: > 0 } tip) return l;
        return Live.Levels.Where(x => x.Tower == tip.Like).OrderBy(x => Math.Abs(x.Elev - l.Elev)).FirstOrDefault() ?? l;
    }

    /// <summary>Elementi origjinal i një elementi të kullës tip ("C12@t1" → "C12"); të tjerët mbeten vetë.</summary>
    public string Home(string id)
    {
        foreach (var t in Live.Towers ?? new()) if (t.Like.Length > 0 && t.Key.Length > 0 && id.EndsWith("@" + t.Key, StringComparison.Ordinal) && Live.Elements.Any(e => e.Id == id[..^(t.Key.Length + 1)])) return id[..^(t.Key.Length + 1)];
        return id;
    }

    /// <summary>Ndryshimi që e ka krijuar kullën si kopje; null = kullë nga ndarja e modelit.</summary>
    public PlanOp? TowerOp(string name) => Live.Towers?.FirstOrDefault(t => t.Name == name) is { Key.Length: > 0 } t ? File.Ops.LastOrDefault(o => o.Kind == PlanKinds.TowerCopy && o.Tower?.Key == t.Key) : null;

    /// <summary>
    /// Kulla e kopjuar si tip (ndjek origjinalin) ose si variant (mbetet si është tani dhe ndryshohet më vete). Varianti që bëhet tip i
    /// humb ndryshimet e veta.
    /// </summary>
    public PlanResult Link(string name, bool on)
    {
        var res = new PlanResult();
        if (TowerOp(name) is not { } op) { res.Error = $"{name} nuk është kopje e një kulle tjetër"; return res; }
        if (op.Tower!.Link == on) { res.Error = on ? $"{name} është tashmë tip" : $"{name} është tashmë variant"; return res; }
        var f = File.Clone(); int i = File.Ops.IndexOf(op); var o = f.Ops[i]; f.Ops.RemoveAt(i); o.Tower!.Link = on; o.Tower.Name = name;
        if (on)
        {
            // ndryshimet e variantit bien: elementet, katet dhe emrat e tij vijnë nga origjinali
            bool Own(string id) => PlanTowers.Tagged(id, o.Tower.Key);
            int n = f.Ops.RemoveAll(x => x.Ids.Count > 0 && x.Ids.All(Own) || x.Levels is { Count: > 0 } l && l.All(e => Own(e.Key) || e.Tower == name) || x.Tower is { } t && x.Kind == PlanKinds.TowerEdit && t.Name == name);
            foreach (var x in f.Ops) { x.Ids.RemoveAll(Own); x.Levels?.RemoveAll(e => Own(e.Key) || e.Tower == name); }
            if (n > 0) res.Effects.Add(new PlanEffect("", name, n == 1 ? "një ndryshim i variantit hiqet" : $"{n} ndryshime të variantit hiqen", "", Impact.Warn));
            f.Ops.Insert(Math.Min(i, f.Ops.Count), o);
        }
        else f.Ops.Add(o);
        o.Text = $"+{name} si {o.Tower.From}{(on ? " (tip)" : " (variant)")}";
        return Replace(f, res);
    }

    /// <summary>Zhvendos ose rrotullon një kullë. Te kulla tip ndryshon vendi i kopjes, te të tjerat lëvizin elementet e saj.</summary>
    public PlanResult MoveTower(string name, P2 v, double angle = 0)
    {
        if (TowerOp(name) is not { Tower.Link: true, Base: { } c } op) return Do(PlanTowers.Move(Live, name, v, angle));
        var f = File.Clone(); var o = f.Ops[File.Ops.IndexOf(op)]; var at = Geo.BoundsOf(Live.Towers!.First(t => t.Name == name).Zone).Center;
        var to = at + (c + op.V - at).Rot(angle * Math.PI / 180) + v;
        o.Dx = Math.Round(to.X - c.X, 1); o.Dy = Math.Round(to.Y - c.Y, 1); o.Angle = Math.Round(Math.IEEERemainder(op.Angle + angle, 360), 4);
        return Replace(f, new PlanResult());
    }

    public PlanResult RenameTower(string name, string to)
    {
        if (TowerOp(name) is not { Tower.Link: true } op) return Do(PlanTowers.Rename(name, to));
        var f = File.Clone(); var o = f.Ops[File.Ops.IndexOf(op)]; o.Tower!.Name = to.Trim(); o.Text = $"+{to.Trim()} si {o.Tower.From} (tip)";
        return Replace(f, new PlanResult());
    }

    /// <summary>Kulla fshihet; kopja hiqet bashkë me ndryshimin që e krijoi.</summary>
    public PlanResult DeleteTower(string name)
    {
        if (Live.Towers?.FirstOrDefault(t => t.Like == name) is { } tip) return new PlanResult { Error = $"{tip.Name} është tip i {name}: bëje variant ose fshije atë më parë" };
        if (TowerOp(name) is not { } op) return Do(PlanTowers.Delete(name));
        Remove(File.Ops.IndexOf(op)); var res = new PlanResult(); res.Effects.Add(new PlanEffect("", name, "fshihet", "")); return res;
    }

    /// <summary>Vë listën e re të ndryshimeve si një veprim, kur kullat e saj zbatohen të gjitha.</summary>
    PlanResult Replace(PlanFile f, PlanResult res)
    {
        var p = PlanEdit.GeoClone(Source);
        foreach (var op in f.Ops.OrderBy(o => o.Tower is { Link: true } ? 1 : 0))
        {
            var r = PlanEdit.Apply(p, op); res.Changed.UnionWith(r.Changed);
            if (!r.Ok && op.Tower is not null) { res.Error = r.Error; return res; }
        }
        Push(); _redo.Clear(); _merge = null; var names = PlanLevels.Names(Source, File); File = f; NotesFollow(names); Rebuild();
        return res;
    }

    /// <summary>Ora për bashkimin e shigjetave (provat vënë të vetën).</summary>
    internal Func<DateTime> Clock { get; set; } = () => DateTime.UtcNow;

    public PlanResult Do(PlanOp op, string? merge = null) => Do(new[] { op }, merge);

    /// <summary>
    /// Zbaton ndryshimet si një veprim i vetëm (një Ctrl+Z). Kur njëri nuk zbatohet, nuk mbetet asnjë. <paramref name="merge"/>: veprimet e
    /// njëpasnjëshme me të njëjtin çelës brenda 2 s (shigjetat) bëhen një rresht i listës dhe një hap zbrapsjeje.
    /// </summary>
    public PlanResult Do(IReadOnlyList<PlanOp> ops, string? merge = null)
    {
        if (ops.Count == 1 && ops[0] is { Kind: PlanKinds.TowerEdit, Tower: { } nm } && nm.Name != nm.From && Typed(File).Any(o => o.Tower!.From == nm.From))
        {
            // kullat tip zbatohen në fund: ato e kërkojnë origjinalin me emrin e ri
            var f = File.Clone(); f.Ops.Add(ops[0].Copy());
            foreach (var o in Typed(f).Where(o => o.Tower!.From == nm.From)) { o.Tower!.From = nm.Name; o.Text = $"+{o.Tower.Name} si {nm.Name} (tip)"; }
            var ren = new PlanResult(); ren.Effects.Add(new PlanEffect("", nm.From, "quhet", nm.Name)); return Replace(f, ren);
        }
        var t0 = Clock();      // koha matet nga fundi i ndryshimit të fundit te fillimi i këtij: llogaritja e një projekti të madh nuk është pushim
        var (p, res) = Try(ops);
        if (!res.Ok || ops.Count == 0) return res;
        bool join = merge is not null && _merge is { } m && m.Key == merge && (t0 - m.At).TotalSeconds < 2 && ops.Count == 1 && File.Ops.Count > 0
                    && File.Ops[^1] is var last && last.Kind == ops[0].Kind && last.Ids.SequenceEqual(ops[0].Ids);
        if (!join) Push();
        _redo.Clear();
        if (join)
        {
            var o = File.Ops[^1]; o.Dx += ops[0].Dx; o.Dy += ops[0].Dy; o.Text = ops[0].Text;
            if (o.V.Len < 0.01) File.Ops.RemoveAt(File.Ops.Count - 1);
        }
        else
        {
            var names = ops.Any(o => o.Kind == PlanKinds.Levels || o.Tower is not null) ? PlanLevels.Names(Source, File) : null;
            File.Ops.AddRange(ops.Select((o, i) => { var c = o.Copy(); c.With = i > 0; return c; }));
            if (names is not null) NotesFollow(names);
            // skajet e akseve ndjekin emrin e ri të aksit
            Notes.RenameAxes(ops.Where(o => o.Grids is not null).SelectMany(o => o.Grids!).Where(g => !g.New && !string.IsNullOrEmpty(g.To)).GroupBy(g => PlanNotes.AxisKey(g.Name, g.Tower ?? "")).ToDictionary(g => g.Key, g => PlanNotes.AxisKey(g.First().To!, g.First().Tower ?? "")));
        }
        Set(p);
        _merge = merge is null ? null : (merge, Clock());
        return res;
    }

    void Push() => _undo.Push(new State(File.Clone(), Notes.Clone()));

    /// <summary>Ndryshon shënimet (etiketat, kuotat) si një veprim që zbrapset.</summary>
    public void EditNotes(Action<PlanNotes> f, string? merge = null)
    {
        // shigjetat e njëpasnjëshme mbi të njëjtat vija: një hap zbrapsjeje
        bool join = merge is not null && _merge is { } m && m.Key == merge && (Clock() - m.At).TotalSeconds < 2 && _undo.Count > 0;
        if (!join) Push();
        _redo.Clear(); f(Notes); _merge = merge is null ? null : (merge, Clock());
    }

    /// <summary>Disa ndryshime njëri pas tjetrit (secili sheh rezultatin e atij para) si një veprim i vetëm; kur njëri dështon nuk mbetet asnjë.</summary>
    public bool Group(Func<bool> f)
    {
        int depth = _undo.Count; var redo = _redo.Reverse().ToList();
        int from = File.Ops.Count; bool ok = f();
        if (ok) { while (_undo.Count > depth + 1) _undo.Pop(); for (int i = from + 1; i < File.Ops.Count; i++) File.Ops[i].With = true; return true; }
        if (_undo.Count > depth)
        {
            while (_undo.Count > depth + 1) _undo.Pop();
            Step(_undo, _redo); _redo.Clear(); foreach (var s in redo) _redo.Push(s);
        }
        return false;
    }

    public bool Undo() => Step(_undo, _redo);
    public bool Redo() => Step(_redo, _undo);
    bool Step(Stack<State> from, Stack<State> to)
    {
        if (from.Count == 0) return false;
        to.Push(new State(File.Clone(), Notes.Clone()));
        var s = from.Pop(); bool geo = JsonSerializer.Serialize(s.File, VkJson.Options) != JsonSerializer.Serialize(File, VkJson.Options);
        File = s.File; Notes = s.Notes; _merge = null;
        if (geo) Rebuild();
        return true;
    }

    /// <summary>Ndryshimet e tjera që nuk zbatohen dot më pas <see cref="Remove"/> të fundit, për t'ia thënë përdoruesit; "" = asnjë.</summary>
    public string RemovedNote { get; private set; } = "";

    /// <summary>
    /// Heq një ndryshim nga mesi i listës (↶). Ndryshimet e mëvonshme rizbatohen mbi modelin; ato që mbështeteshin tek ai (p.sh. lëvizja e
    /// një kolone të shtuar) hiqen bashkë me të. Kthen sa ndryshime u hoqën.
    /// </summary>
    public int Remove(int index)
    {
        RemovedNote = ""; if (index < 0 || index >= File.Ops.Count) return 0; var before = Live.Skipped;
        Push(); _redo.Clear(); _merge = null;
        var names = PlanLevels.Names(Source, File);
        // veprimi me disa ndryshime (shkalla në çdo kat) kthehet i gjithi, nga i fundit te i pari
        var head = new Dictionary<PlanOp, PlanOp>(); foreach (var o in File.Ops) head[o] = o.With && head.Count > 0 ? head.Values.Last() : o;
        int k = 1, n = 0; while (index + k < File.Ops.Count && File.Ops[index + k].With) k++;
        while (k-- > 0) n += Take(index + k);
        for (int i = 0; i < File.Ops.Count; i++) File.Ops[i].With = i > 0 && head[File.Ops[i]] == head[File.Ops[i - 1]];
        NotesFollow(names);
        Rebuild();
        // një ndryshim i mëvonshëm mund të mbështetej te gjendja që la ky (kati, vendi, elementi i prerë): nuk ndalet kthimi, por thuhet
        if (Live.Skipped.Except(before).ToList() is { Count: > 0 } now) RemovedNote = $"Pa të, {PlanEdit.SkippedText(now)}. Mbeten te lista; Ctrl+Z e kthen si ishte.";
        return n;
    }

    /// <summary>Heq ndryshimin <paramref name="index"/> dhe ato që varen prej tij, pa rillogaritur modelin.</summary>
    int Take(int index)
    {
        var gone = new HashSet<string>(File.Ops[index].New ?? new());
        // kati i ri që hiqet merr me vete elementet e tij ("C12@k3", "C12@k3p") dhe ndryshimet mbi to
        var levels = (File.Ops[index].Levels ?? new()).Where(l => l.New).Select(l => l.Key).ToHashSet();
        // kulla që hiqet merr me vete ndryshimet mbi të (elementet dhe katet e saj, emrin, kopjet e saj)
        var towers = new HashSet<string>(); if (File.Ops[index].Tower is { } tw) { if (tw.Key.Length > 0) levels.Add(tw.Key); foreach (var z in File.Ops[index].Kind == PlanKinds.Towers ? tw.Zones?.Select(q => q.Name) ?? Array.Empty<string>() : File.Ops[index].Kind == PlanKinds.TowerCopy ? new[] { tw.Name } : Array.Empty<string>()) towers.Add(z); }
        var back = File.Ops[index] is { Kind: PlanKinds.TowerEdit, Tower: { } te } && te.Name != te.From ? te : null;
        bool Gone(string id) => gone.Contains(id) || levels.Count > 0 && id.Split('@').Skip(1).Any(t => levels.Contains(t) || t.EndsWith('p') && levels.Contains(t[..^1]));
        File.Ops.RemoveAt(index); int n = 1;
        if (back is not null) foreach (var o in Typed(File).Where(o => o.Tower!.From == back.Name)) { o.Tower!.From = back.From; o.Text = $"+{o.Tower.Name} si {back.From} (tip)"; }
        for (int i = index; i < File.Ops.Count; i++)
        {
            var o = File.Ops[i];
            if (o.Tower is { } ot)
            {
                if (back is not null && ot.From == back.Name) { ot.From = back.From; if (ot.Name == back.Name) ot.Name = back.From; }
                if (towers.Contains(ot.From)) { if (ot.Key.Length > 0) levels.Add(ot.Key); if (ot.Name.Length > 0) towers.Add(ot.Name); File.Ops.RemoveAt(i--); n++; }
                continue;
            }
            if (o.Loads is { } ld)
            {
                // ngarkesa që iku bashkë me krijimin e saj nuk kthehet nga ndryshimet e mëvonshme
                ld.RemoveAll(l => Gone(l.Id) && o.New?.Contains(l.Id) != true); foreach (var l in ld) l.Levels.RemoveAll(x => levels.Contains(x) || Gone(x)); ld.RemoveAll(l => l.Levels.Count == 0); o.Ids.RemoveAll(Gone);
                if (ld.Count == 0 && o.Ids.Count == 0) { File.Ops.RemoveAt(i--); n++; }
                continue;
            }
            if (back is not null) foreach (var l in o.Levels ?? new()) if (l.Tower == back.Name) l.Tower = back.From;
            if (o.Levels is { } le && (levels.Count > 0 || towers.Count > 0))
            {
                foreach (var l in le.Where(l => l.New && l.Like is { } k && (levels.Contains(k) || Gone(k)))) l.Like = null;
                le.RemoveAll(l => levels.Contains(l.Key) || Gone(l.Key) || l.Tower is { } lt && towers.Contains(lt));
                if (le.Count == 0) { File.Ops.RemoveAt(i--); n++; }
                continue;
            }
            if (gone.Count == 0 && levels.Count == 0 || !o.Ids.Any(Gone)) continue;
            var keep = Enumerable.Range(0, o.Ids.Count).Where(k => !Gone(o.Ids[k])).ToList();
            if (o.New is { } nw && o.Kind is PlanKinds.Copy or PlanKinds.Mirror)
            {
                // te vargu çdo kopje ka të gjitha elementet, njëra pas tjetrës
                int c = o.Ids.Count; var left = new List<string>(); for (int k = 0; k < nw.Count; k++) if (keep.Contains(k % c)) left.Add(nw[k]); else gone.Add(nw[k]);
                o.New = left;
            }
            o.Ids = keep.Select(k => o.Ids[k]).ToList();
            if (o.Ids.Count == 0) { File.Ops.RemoveAt(i--); n++; }
        }
        return n;
    }

    /// <summary>Id-të e lira për <paramref name="n"/> elemente të reja.</summary>
    public List<string> NewIds(int n)
    {
        var used = Live.Elements.Select(e => e.Id).Concat(File.Ops.SelectMany(o => o.New ?? new())).ToHashSet(); var res = new List<string>();
        for (int i = 1; res.Count < n; i++) if (!used.Contains($"vk{i}")) res.Add($"vk{i}");
        return res;
    }

    // ------------------------------------------------------------------------------------------------ planet dhe emrat

    /// <summary>Planet K-SP të modelit të tanishëm, nga poshtë lart (katet identikë: një plan TIP).</summary>
    public List<PlanSheet.Floor> Floors()
    {
        if (_floors is { } f) return f;
        var fls = PlanSheet.Floors(Live, Rules.For(Live.Info)).Where(x => !x.Empty).ToList();
        foreach (var fl in fls)
        {
            for (int i = 0; i < fl.Cuts.Count; i++) if (fl.Cuts[i] is { Mark.Length: > 0 } c && _armed.TryGetValue(c.Id, out var m) && m != c.Mark) fl.Cuts[i] = c with { Mark = m };
            // kokat, themelet dhe shiritat: numri i tyre varet nga forcat, si te fletët K-TH
            for (int i = 0; i < fl.Slabs.Count; i++) if (fl.Slabs[i] is { Mark.Length: > 0 } b && _armed.TryGetValue(b.Id, out var m) && m != b.Mark) fl.Slabs[i] = b with { Mark = m };
            // pa armim emrat janë të përkohshëm: katet e grupit TIP mbajnë ata të katit të vizatuar, jo të tjerë vetëm nga renditja
            if (_armed.Count == 0) foreach (var (_, up) in fl.Upper) for (int i = 0; i < up.Count; i++) if (up[i].Label.Length > 0 && PlanSheet.Twin(up[i], fl.Beams) is { Label.Length: > 0 } low) up[i] = up[i] with { Label = low.Label };
            foreach (var l in fl.Upper.Select(u => u.Beams).Prepend(fl.Beams))
            {
                var many = Many(l);
                for (int i = 0; i < l.Count; i++)
                    if (l[i] is { Label.Length: > 0 } b && Bare(b.Label) is var was && Armed(b, was, many.Contains(b.Id)) is { } m && m != was) l[i] = b with { Label = m + b.Label[was.Length..] };
            }
        }
        _names.Clear(); foreach (var (id, n) in NamesOf(Live, fls)) _names[id] = n;
        foreach (var (id, n) in _armed) if (_names.ContainsKey(id)) _names[id] = n;
        return _floors = fls;
    }

    /// <summary>Markat e armimit sipas elementit; bosh derisa modeli armohet herën e parë.</summary>
    Dictionary<string, string> _armed = new();

    // Trau që është një copë mbi disa hapësira ka një markë për çdo hapësirë: T1-1, T1-2, T1-3
    static HashSet<string> Many(IEnumerable<PlanSheet.BeamEl> l) => l.Where(b => b.Id.Length > 0).GroupBy(b => b.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
    static string SpanKey(PlanSheet.BeamEl b) => $"{b.Id}|{Num.K(b.Mid.X, 10)},{Num.K(b.Mid.Y, 10)}";
    string? Armed(PlanSheet.BeamEl b, string was, bool many)
    {
        if (!_armed.TryGetValue(b.Id, out var m)) return null; if (!many) return m; if (_armed.TryGetValue(SpanKey(b), out var own)) return own;
        // hapësira ndryshoi pas armimit: linja e re, numri i vet
        var span = PlanSheet.Split(was).Span; return span.Length > 0 ? $"{PlanSheet.Split(m).Line}-{span}" : m;
    }

    /// <summary>
    /// Markat që kanë elementet te fletët e armimit (K-K, K-B, K-M, K-TH, K-SP): atje hyn edhe hekuri, prandaj dy kolona 50x50 mund të jenë K1 dhe K3.
    /// Kolonat, trarët, muret dhe themelet (te to numrin e ndajnë forcat); punë sfondi.
    /// </summary>
    public static Dictionary<string, string> MarksOf(VkProject armed, Urim rules)
    {
        var fls = PlanSheet.Floors(armed, rules.For(armed.Info)).Where(x => !x.Empty).ToList(); var of = armed.Elements.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First().Cat);
        var res = NamesOf(armed, fls).Where(x => of.GetValueOrDefault(x.Key, Cat.Other) is Cat.Column or Cat.Beam or Cat.Wall or Cat.Foundation).ToDictionary(x => x.Key, x => x.Value);
        foreach (var l in fls.SelectMany(f => f.Upper.Select(u => u.Beams).Prepend(f.Beams))) { var many = Many(l); foreach (var b in l) if (many.Contains(b.Id) && b.Label.Length > 0) res[SpanKey(b)] = Bare(b.Label); }
        return res;
    }

    /// <summary>Plani merr markat e armimit (<see cref="MarksOf"/>); false kur asnjë emër nuk ndryshon.</summary>
    public bool UseMarks(Dictionary<string, string> marks)
    {
        var was = new Dictionary<string, string>(NamesNow()); var spans = Labels(); _armed = marks; _floors = null;
        return !NamesNow().All(x => was.GetValueOrDefault(x.Key) == x.Value) || !Labels().SequenceEqual(spans);
        List<string> Labels() => Floors().SelectMany(f => f.Upper.Select(u => u.Beams).Prepend(f.Beams)).SelectMany(l => l.Select(b => b.Label)).ToList();
    }
    Dictionary<string, string> NamesNow() { Floors(); return _names; }

    // "T11-3 40x50" → "T11-3"
    static string Bare(string s) { int i = s.IndexOf(' '); return i > 0 && s.Length > i + 1 && char.IsDigit(s[i + 1]) ? s[..i] : s; }

    static Dictionary<string, string> NamesOf(VkProject p, List<PlanSheet.Floor> fls)
    {
        var names = new Dictionary<string, string>();
        foreach (var fl in fls)
        {
            foreach (var c in fl.Cuts) { Name(c.Id, c.Mark); foreach (var id in c.Also) Name(id, c.Mark); }
            foreach (var b in fl.Beams) foreach (var id in b.Also.Prepend(b.Id)) Name(id, b.Label);
            foreach (var (_, up) in fl.Upper) foreach (var b in up) foreach (var id in b.Also.Prepend(b.Id)) Name(id, b.Label);
            foreach (var s in fl.Slabs) Name(s.Id, s.Mark);
            foreach (var t in fl.Stairs) Name(t.Id, t.Mark);
            if (fl.Levels.Count > 1) Typical(fl);
        }
        return names;
        void Name(string id, string n) { if (id.Length > 0 && n.Length > 0) names.TryAdd(id, Bare(n)); }
        // plani TIP vizaton vetëm katin e parë: elementi i njëjtë mbi të, në çdo kat të grupit, ka të njëjtin emër
        void Typical(PlanSheet.Floor fl)
        {
            double z0 = fl.Levels[0].Elev; var ids = fl.Cuts.Select(c => c.Id).Concat(fl.Beams.SelectMany(b => b.Also.Prepend(b.Id))).Concat(fl.Slabs.Select(s => s.Id)).ToHashSet();
            foreach (var g in p.Elements.GroupBy(e => (e.Cat, Math.Round(e.B), Math.Round(e.H))))
            {
                var first = g.Where(e => ids.Contains(e.Id) && names.ContainsKey(e.Id)).Select(e => (E: e, A: At(e))).ToList(); if (first.Count == 0) continue;
                foreach (var o in g.Where(e => !names.ContainsKey(e.Id)))
                {
                    var q = At(o);
                    foreach (var l in fl.Levels.Skip(1)) if (first.FirstOrDefault(x => Same(x.A, q, l.Elev - z0)) is { E: { } s }) { names[o.Id] = names[s.Id]; break; }
                }
            }
            static (P2 A, P2 B, double Z) At(Element e) { if (e.Outline.Count < 3) return (e.P1.XY, e.P2.XY, e.P1.Z); var b = Geo.BoundsOf(e.Outline.Select(p => p.XY)); return (new(b.MinX, b.MinY), new(b.MaxX, b.MaxY), e.Outline[0].Z); }
            static bool Same((P2 A, P2 B, double Z) a, (P2 A, P2 B, double Z) b, double dz) => Math.Abs(a.Z + dz - b.Z) < 60 && ((a.A - b.A).Len < 30 && (a.B - b.B).Len < 30 || (a.A - b.B).Len < 30 && (a.B - b.A).Len < 30);
        }
    }

    /// <summary>Emri i elementit si në plan, me vendin te kolonat: "K3 C/4", "T11-3", "S20".</summary>
    public string Name(Element e)
    {
        Floors();
        string n = _names.TryGetValue(e.Id, out var s) ? s : PlanEdit.DefaultName(e);
        if (e.Cat == Cat.Column && GridRef.Label(Live, e.P1.XY) is { Length: > 0 } g) n += " " + g;
        return n;
    }
    Func<Element, string> NameOf(VkProject p) { Floors(); return e => Name(e); }

    /// <summary>Niveli i zakonshëm i një plani: i pari i grupit TIP.</summary>
    public PlanSheet.Floor? FloorOf(Level l)
    {
        var f = Floors().FirstOrDefault(f => f.Has(l))?.At(l) ?? (Live.Levels.Contains(l) ? Blank(l) : null);
        if (f is not null && (NewProject.Is(Source) || f.Slabs.Count + f.Cuts.Count + f.Beams.Count == 0)) f.Site = PlanAxes.Site(Live.Scope(f.Tower).Grids);
        return f;
    }

    /// <summary>Kati pa asnjë element (sapo u shtua): vetëm akset, që të vizatohet mbi të.</summary>
    PlanSheet.Floor Blank(Level l) { var f = new PlanSheet.Floor { Z = l.Elev, Lowest = Live.Levels.All(x => x.Elev >= l.Elev) }; f.Levels.Add(l); return f; }

    // ------------------------------------------------------------------------------------------------ armimi dhe kontrolli

    /// <summary>
    /// Projekti i plotë me ndryshimet, i armuar dhe i kontrolluar (punë sfondi, disa sekonda te projektet e mëdha). Burimi nuk preket.
    /// </summary>
    public static (VkProject P, List<ElementCheck> Checks, List<string> Log) Build(VkProject source, PlanFile file, Urim rules, ManualFile manual)
    {
        var log = new List<string>();
        var p = Geometry(source, file, log);
        Pipeline.Detail(p, rules, log, manual);
        return (p, Pipeline.Check(p, rules, log), log);
    }

    /// <summary>Kopje e burimit me ndryshimet e planit, ende pa u armuar. Hekuri 3D i Revit-it mbetet vetëm te elementet e paprekura.</summary>
    public static VkProject Geometry(VkProject source, PlanFile file, List<string> log)
    {
        var p = RebarEditor.Clone(source);
        PlanEdit.ApplyAll(p, file, log);
        foreach (var id in Touched(source, p)) if (p.Elements.FirstOrDefault(e => e.Id == id) is { } e) e.Rebar.Clear();
        return p;
    }

    /// <summary>Elementet me gjeometri tjetër nga burimi (përfshirë ato që ndoqën).</summary>
    static IEnumerable<string> Touched(VkProject a, VkProject b)
    {
        var old = a.Elements.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        static bool Same(P3 p, P3 q) => (p - q).Len < 0.5;
        foreach (var e in b.Elements)
        {
            if (e.Rebar.Count == 0) continue;
            if (!old.TryGetValue(e.Id, out var o) || Math.Abs(o.B - e.B) > 0.5 || Math.Abs(o.H - e.H) > 0.5 || !Same(o.P1, e.P1) || !Same(o.P2, e.P2) || Math.Abs(o.Angle - e.Angle) > 1e-4
                || o.Outline.Count != e.Outline.Count || o.Outline.Zip(e.Outline).Any(z => !Same(z.First, z.Second)) || o.Holes.Count != e.Holes.Count
                || o.Holes.Zip(e.Holes).Any(h => h.First.Count != h.Second.Count || h.First.Zip(h.Second).Any(z => !Same(z.First, z.Second)))) yield return e.Id;
        }
    }
}
