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
    /// <summary>Gjeometria e tanishme: burimi me të gjitha ndryshimet (pa hekurin).</summary>
    public VkProject Live { get; private set; } = new();
    public List<string> Log { get; } = new();
    /// <summary>Rritet me çdo ndryshim të gjeometrisë: puna në sfond e hedh rezultatin e vjetër.</summary>
    public int Version { get; private set; }
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public bool Dirty => Stamp() != _saved;

    List<PlanSheet.Floor>? _floors;
    readonly Dictionary<string, string> _names = new();

    /// <param name="source">Projekti i ngarkuar, para ndryshimeve të planit.</param>
    public PlanSession(VkProject source, PlanFile file, PlanNotes? notes, Urim rules, ManualFile? manual = null)
    {
        Source = source; File = file.Clone(); Notes = notes?.Clone() ?? new PlanNotes(); Rules = rules; _manual = manual ?? source.Manual;
        _manNames = PlanLevels.Names(Source, File);
        Rebuild();
        Saved();
    }

    string Stamp() => JsonSerializer.Serialize(File, VkJson.Options) + JsonSerializer.Serialize(Notes, VkJson.Options);
    public void Saved() { _saved = Stamp(); _savedNames = PlanLevels.Names(Source, File); }

    /// <summary>Kthen ndryshime të paruajtura (rikuperimi): mbeten të paruajtura dhe zbrapsen me një hap.</summary>
    public void Restore(PlanFile file, PlanNotes notes) { Push(); _redo.Clear(); _merge = null; File = file.Clone(); Notes = notes.Clone(); Rebuild(); }

    /// <summary>Rregulla ose hekur me dorë të ri nga dritaret e tjera: plani rillogaritet, ndryshimet dhe zbrapsja mbeten.</summary>
    public void Use(Urim rules, ManualFile manual) { Rules = rules; _manual = manual; _manNames = _savedNames; Rebuild(); }

    void Rebuild()
    {
        Log.Clear();
        var p = PlanEdit.GeoClone(Source);
        PlanEdit.ApplyAll(p, File, Log);
        Sections(p);
        Set(p);
    }

    void Set(VkProject p) { Live = p; Version++; _floors = null; _names.Clear(); }

    /// <summary>Seksionet e ndryshuara te dritarja e kolonave (vk_manual.json), përveç atyre që plani i ka ndryshuar më vonë.</summary>
    void Sections(VkProject p) => ColumnAnalysis.ApplySections(p, ManualFor(File), Rules);

    /// <summary>
    /// Hekuri me dorë pa seksionet e kolonave që ndryshohen te plani: një seksion ruhet vetëm në një vend, dhe vlen ndryshimi i fundit.
    /// </summary>
    public ManualFile ManualFor(PlanFile file)
    {
        var names = PlanLevels.Names(Source, file);
        var ids = file.Ops.Where(o => o.Kind == PlanKinds.Section).SelectMany(o => o.Ids).ToHashSet();
        if (ids.Count == 0 || !_manual.Columns.Any(c => c.Section.Length > 0)) return Renamed(_manual, _manNames, names);
        var src = Source.Levels.GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First().Name);
        var m = Renamed(_manual, _manNames, src).Clone();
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
        if (map.Count == 0 || !m.Columns.Any(c => map.ContainsKey(c.Level.Trim()))) return m;
        m = m.Clone();
        foreach (var c in m.Columns) if (map.TryGetValue(c.Level.Trim(), out var n)) c.Level = n;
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
        foreach (var op in ops)
        {
            var r = PlanEdit.Apply(p, op, NameOf(p));
            foreach (var e in r.Effects) if (!all.Effects.Any(f => f.Name == e.Name && f.What == e.What && f.Value == e.Value)) all.Effects.Add(e);
            all.Changed.UnionWith(r.Changed);
            if (!r.Ok) { all.Error = r.Error; break; }
        }
        return (p, all);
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
            var names = ops.Any(o => o.Kind == PlanKinds.Levels) ? PlanLevels.Names(Source, File) : null;
            File.Ops.AddRange(ops.Select(o => o.Copy()));
            if (names is not null) NotesFollow(names);
        }
        Set(p);
        _merge = merge is null ? null : (merge, Clock());
        return res;
    }

    void Push() => _undo.Push(new State(File.Clone(), Notes.Clone()));

    /// <summary>Ndryshon shënimet (etiketat, kuotat) si një veprim që zbrapset.</summary>
    public void EditNotes(Action<PlanNotes> f) { Push(); _redo.Clear(); _merge = null; f(Notes); }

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

    /// <summary>
    /// Heq një ndryshim nga mesi i listës (↶). Ndryshimet e mëvonshme rizbatohen mbi modelin; ato që mbështeteshin tek ai (p.sh. lëvizja e
    /// një kolone të shtuar) hiqen bashkë me të. Kthen sa ndryshime u hoqën.
    /// </summary>
    public int Remove(int index)
    {
        if (index < 0 || index >= File.Ops.Count) return 0;
        Push(); _redo.Clear(); _merge = null;
        var names = PlanLevels.Names(Source, File);
        var gone = new HashSet<string>(File.Ops[index].New ?? new());
        // kati i ri që hiqet merr me vete elementet e tij ("C12@k3", "C12@k3p") dhe ndryshimet mbi to
        var levels = (File.Ops[index].Levels ?? new()).Where(l => l.New).Select(l => l.Key).ToHashSet();
        bool Gone(string id) => gone.Contains(id) || levels.Count > 0 && id.Split('@').Skip(1).Any(t => levels.Contains(t) || t.EndsWith('p') && levels.Contains(t[..^1]));
        File.Ops.RemoveAt(index); int n = 1;
        for (int i = index; i < File.Ops.Count; i++)
        {
            var o = File.Ops[i];
            if (o.Levels is { } le && levels.Count > 0)
            {
                foreach (var l in le.Where(l => l.New && l.Like is { } k && levels.Contains(k))) l.Like = null;
                le.RemoveAll(l => levels.Contains(l.Key));
                if (le.Count == 0) { File.Ops.RemoveAt(i--); n++; }
                continue;
            }
            if (gone.Count == 0 && levels.Count == 0 || !o.Ids.Any(Gone)) continue;
            var keep = Enumerable.Range(0, o.Ids.Count).Where(k => !Gone(o.Ids[k])).ToList();
            if (o.New is { } nw && o.Kind == PlanKinds.Copy)
            {
                foreach (var k in Enumerable.Range(0, Math.Min(nw.Count, o.Ids.Count)).Except(keep)) gone.Add(nw[k]);
                o.New = keep.Where(k => k < nw.Count).Select(k => nw[k]).ToList();
            }
            o.Ids = keep.Select(k => o.Ids[k]).ToList();
            if (o.Ids.Count == 0) { File.Ops.RemoveAt(i--); n++; }
        }
        NotesFollow(names);
        Rebuild();
        return n;
    }

    /// <summary>Id-të e lira për <paramref name="n"/> elemente të reja.</summary>
    public List<string> NewIds(int n)
    {
        var also = new HashSet<string>(); var res = new List<string>();
        for (int i = 0; i < n; i++) res.Add(File.NextId(Live, also));
        return res;
    }

    // ------------------------------------------------------------------------------------------------ planet dhe emrat

    /// <summary>Planet K-SP të modelit të tanishëm, nga poshtë lart (katet identikë: një plan TIP).</summary>
    public List<PlanSheet.Floor> Floors()
    {
        if (_floors is { } f) return f;
        var fls = PlanSheet.Floors(Live, Rules.For(Live.Info)).Where(x => !x.Empty).ToList();
        _names.Clear();
        foreach (var fl in fls)
        {
            foreach (var c in fl.Cuts) Name(c.Id, c.Mark);
            foreach (var b in fl.Beams) Name(b.Id, b.Label);
            foreach (var s in fl.Slabs) Name(s.Id, s.Mark);
            foreach (var t in fl.Stairs) Name(t.Id, t.Mark);
        }
        void Name(string id, string n) { if (id.Length > 0 && n.Length > 0) _names.TryAdd(id, Regex(n)); }
        return _floors = fls;
        // "T11-3 40x50" → "T11-3"
        static string Regex(string s) { int i = s.IndexOf(' '); return i > 0 && s.Length > i + 1 && char.IsDigit(s[i + 1]) ? s[..i] : s; }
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
    public PlanSheet.Floor? FloorOf(Level l) => Floors().FirstOrDefault(f => f.Levels.Contains(l)) ?? (Live.Levels.Contains(l) ? Blank(l) : null);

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
