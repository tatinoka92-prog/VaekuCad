using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>Elementet e një marke që ka zgjedhje me dorë te fletët: me to gjendet marka e tanishme e tyre.</summary>
public sealed class SheetMark
{
    /// <summary>Marka siç është te çelësat e <see cref="SheetOptions"/> ("T4", "MURI 1").</summary>
    public string Key { get; set; } = "";
    /// <summary>Lista e elementeve ku u gjet (<see cref="ComponentKinds"/>).</summary>
    public string Kind { get; set; } = "";
    public List<string> Ids { get; set; } = new();
}

/// <summary>
/// Zgjedhjet e fletëve (formati, shkallët, prerjet e trarëve, blloqet e lëvizura e të fshira, fletët e bashkuara) ruhen me markën, por markat numërohen
/// përsëri sa herë shtohet ose hiqet një element: T4 i djeshëm është T5 i sotëm. Pranë çelësave ruhen elementet e markës (<see cref="Marks"/>), dhe
/// këtu – në një vend të vetëm – çelësat marrin markën që kanë ato elemente tani. Skedarët e vjetër lexohen si më parë: marka vlen siç është shkruar.
/// </summary>
public sealed partial class SheetOptions
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<SheetMark>? Marks { get; set; }
    /// <summary>Disa elemente të modelit nga i cili u shënuan markat: kur shumica mungojnë, modeli i ri i ka numrat ndryshe dhe markat vlejnë siç janë shkruar.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? MarksOf { get; set; }

    const string Gone = " (pa element)";
    const int FewIds = 40, FewModel = 24;
    static List<string> Some(IReadOnlyList<string> l, int n) => l.Count <= n ? l.ToList() : Enumerable.Range(0, n).Select(i => l[i * l.Count / n]).ToList();
    /// <summary>Kati te titujt e soletave dhe të planeve: "TIP NË KUOTAT +3.20 ÷ +6.40 m (KATI 1 ÷ KATI 2)"; ndryshon kur kati merr emër ose kuotë tjetër.</summary>
    static readonly Regex Storey = new(@"(TIP )?NË KUOT(ËN|AT) .+? m \(.+?\)(?=:|, |$)", RegexOptions.Compiled);

    /// <summary>"T3, T4 · A2" → ("T3, T4", " · A2"); "M1 (2)" → ("M1", " (2)").</summary>
    static (string Body, string Tail) Cut(string key)
    {
        string tail = ""; int i = key.LastIndexOf(" · ", StringComparison.Ordinal); if (i > 0 && SheetFit.Targets.Contains(key[(i + 3)..].ToUpperInvariant())) { tail = key[i..]; key = key[..i]; }
        if (Regex.Match(key, @" \(\d+\)$") is { Success: true } m) { tail = m.Value + tail; key = key[..m.Index]; }
        return (key, tail);
    }

    /// <summary>"MURI M1 – PRERJET 3-3 ÷ 5-5" → "M1"; "T4 – 2" → "T4"; null = pa pjesë të dytë.</summary>
    static string? Head(string x) => x.IndexOf(" – ", StringComparison.Ordinal) is > 0 and var i ? x[..i] is var h && h.StartsWith("MURI ", StringComparison.Ordinal) ? h[5..] : h : null;

    /// <summary>Markat e një çelësi: kati te titujt, ose çdo element i fletës (një fletë e bashkuar ka disa), i tëri dhe pa pjesën e dytë.</summary>
    static IEnumerable<string> Parts(string key)
    {
        var body = Cut(key).Body; if (body.Length == 0 || Regex.IsMatch(body, @"^K-[A-Z]{1,3}$")) return Array.Empty<string>();
        if (Storey.IsMatch(body)) return Storey.Matches(body).Select(m => m.Value);
        return body.Split(", ", StringSplitOptions.RemoveEmptyEntries).SelectMany(x => Head(x) is { } h ? new[] { x, h } : new[] { x });
    }

    IEnumerable<string> Keys() => PerMark.Keys.Concat(ViewPerMark.Keys).Concat(SectionPerMark.Keys).Concat(DetailPerMark.Keys).Concat(Moves.Keys).Concat(Hidden.Keys).Concat(BeamCuts.Keys).Concat(Bound?.Keys ?? Enumerable.Empty<string>())
        .Concat(Groups.SelectMany(g => g.Keys)).Concat(Details.Where(d => d.Kind != Vk.Core.Details.DetailSheet.Kind).SelectMany(d => (d.Atoms ?? new()).Prepend(d.Sheet)));

    /// <summary>Çelësat e fletëve të një liste elementesh, me elementet e secilit (i pari përfaqëson markën). <paramref name="kind"/> = "traret|K-B": lista dhe lloji i fletës.</summary>
    static List<(string Kind, string Key, List<string> Ids)> Index(VkProject p, Urim r, string kind)
    {
        var res = new List<(string Kind, string Key, List<string> Ids)>(); var at = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); kind = kind.Split('|')[0];
        void Put(string key, IEnumerable<string> ids, string type = "")
        {
            if (key.Length == 0) return; string k = type.Length > 0 ? $"{kind}|{type}" : kind; if (!at.TryGetValue(k + "|" + key, out int i)) { at[k + "|" + key] = i = res.Count; res.Add((k, key, new())); }
            foreach (var id in ids) if (id.Length > 0 && !res[i].Ids.Contains(id)) res[i].Ids.Add(id);
        }
        void Floor(string title, PlanSheet.Floor fl) { if (Storey.Match(title) is { Success: true } m) Put(m.Value, fl.Levels.Select(l => LevelId + l.Id)); }
        switch (kind)
        {
            case Assemblies: foreach (var a in Walls.Build(p, r, pools: false).Assemblies) Put(a.Mark, a.Stacks.SelectMany(s => s.Storeys).SelectMany(s => s.Els).Select(e => e.Id)); break;
            case Flights: foreach (var c in StairDesign.Run(p, r)) Put($"{c.Mark} {c.Level}", c.Flights.Select(f => f.F.Id));
                foreach (var c in StairCurve.Run(p, r)) Put($"{c.Mark} {c.Level}", c.Flights);
                foreach (var c in StairOther.Run(p, r)) Put($"{c.Mark} {c.Level}", c.Flights);
                foreach (var g in p.Of(Cat.Stair).GroupBy(e => e.Mark)) Put(g.Key, g.Select(e => e.Id)); break;      // edhe ajo që nuk armohet (p.sh. çelik)
            case Storeys: foreach (var fl in PlanSheet.Floors(p, r).Where(f => f.Levels.Count > 0)) Floor(SlabSheet.Where(fl), fl); break;
            case Plans: foreach (var fl in PlanSheet.Floors(p, r).Where(f => f.Levels.Count > 0)) Floor(PlanSheet.ViewTitle(fl), fl); break;
            // soleta dhe travetat e saj kanë të njëjtat elemente, por fletë të tjera
            default: foreach (var it in Components.List(p, r, kind)) Put(it.SheetKey, it.Ids.OrderBy(i => i, NaturalComparer.Instance).Prepend(it.ElementId), it.SheetType); break;
        }
        return res;
    }

    /// <summary>Çelësa që nuk janë te listat e elementeve: fletët e mureve kanë grupin (KAFAZI 1, M1+M2), të shkallëve katin ("SHK1 KATI 1"), të soletave kuotën.</summary>
    const string Assemblies = "grupet e mureve", Flights = "krahët e shkallëve", Storeys = "katet", Plans = "planet", LevelId = "kati:";
    static IEnumerable<string> KindsFor(VkProject p, IReadOnlyCollection<string> keys)
    {
        // lista e parë është ajo që tregon forma e çelësit: të tjerat (soletat, themelet) llogariten vetëm kur duhen
        string first = keys.Any(k => Regex.IsMatch(k, @"^T\d")) ? Components.Beams : keys.Any(k => Regex.IsMatch(k, @"^K\d")) ? Components.Columns : keys.Any(k => Storey.IsMatch(k)) ? Storeys : "";
        return ComponentKinds.All.Where(k => k.Has(p)).Select(k => k.Key).Concat(new[] { Assemblies, Flights, Storeys, Plans }).OrderBy(k => k == first ? 0 : k == Assemblies ? 1 : k == Components.Columns || k == Components.Beams ? 2 : k is Storeys or Plans ? 3 : 4);
    }

    /// <summary>
    /// Shënon elementet e markave që nuk i kanë ende dhe harron ato që nuk përdoren më. Thirret para çdo ruajtjeje dhe pas hapjes, me projektin e armuar
    /// nga i cili dolën fletët.
    /// </summary>
    public void StampMarks(VkProject p, Urim r)
    {
        var used = Keys().SelectMany(Parts).ToHashSet(StringComparer.OrdinalIgnoreCase); Marks?.RemoveAll(m => !used.Contains(m.Key)); if (Marks is { Count: 0 }) Marks = null;
        MarksOf = used.Count == 0 ? null : Some(p.Elements.Select(e => e.Id).ToList(), FewModel);
        var loose = used.Where(k => Marks?.Any(m => m.Key.Equals(k, StringComparison.OrdinalIgnoreCase)) != true).ToHashSet(StringComparer.OrdinalIgnoreCase); if (loose.Count == 0) return;
        r = r.For(p.Info);
        foreach (var kind in KindsFor(p, loose))
        {
            foreach (var (of, k, ids) in Index(p, r, kind))
                if (ids.Count > 0 && loose.Remove(k)) (Marks ??= new()).Add(new SheetMark { Key = k, Kind = of, Ids = Some(ids, FewIds) });
            if (loose.Count == 0) return;
        }
        // emër fletë që nuk është i një elementi ("PIKETIMI 1"): vlen siç është, dhe nuk kërkohet përsëri
        foreach (var k in loose) (Marks ??= new()).Add(new SheetMark { Key = k });
    }

    /// <summary>
    /// Çelësat marrin markat e tanishme të elementeve të tyre. Marka e një elementi që nuk ekziston më ("T4 (pa element)") ruhet, por nuk i jepet T4-s së
    /// re; kur elementi kthehet (Ctrl+Z), kthehen edhe zgjedhjet e tij. True = diçka ndryshoi.
    /// </summary>
    public bool FollowMarks(VkProject p, Urim r)
    {
        r = r.For(p.Info); var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var also = new List<(string Key, string To)>();
        if (Marks is { Count: > 0 })
        {
            var live = p.Elements.Select(e => e.Id).Concat(p.Levels.Select(l => LevelId + l.Id)).ToHashSet();
            if (MarksOf is { Count: > 0 } was && was.Count(live.Contains) * 2 < was.Count) { Marks = null; StampMarks(p, r); return false; }
            var lists = Marks.Where(m => m.Ids.Count > 0).Select(m => m.Kind.Split('|')[0]).Distinct().SelectMany(k => Index(p, r, k)).ToLookup(x => x.Kind);
            foreach (var g in Marks.Where(m => m.Ids.Count > 0).GroupBy(m => m.Kind))
            {
                var of = new Dictionary<string, string>(); foreach (var (_, k, ids) in lists[g.Key]) foreach (var i in ids) of.TryAdd(i, k);
                foreach (var m in g)
                {
                    // tipi që u nda (T4 ×6 → T7 ×5 dhe T4 ×1): vendi i fletës shkon me shumicën, formati, shkallët dhe prerjet u mbeten të gjithëve
                    var now = m.Ids.Where(of.ContainsKey).GroupBy(i => of[i], StringComparer.OrdinalIgnoreCase).OrderByDescending(x => x.Count()).ToList(); var at = now.FirstOrDefault()?.Key;
                    // një element që kaloi te një tip tjetër nuk ia ndryshon atij fletën: vetëm tipi i ri, me shumicën e elementeve nga ky
                    foreach (var x in now.Skip(1)) if (lists[g.Key].First(l => l.Key.Equals(x.Key, StringComparison.OrdinalIgnoreCase)).Ids.Count is var all && x.Count() * 2 > all) also.Add((m.Key, x.Key));
                    if (now.Count > 1) m.Ids = m.Ids.Where(i => !of.TryGetValue(i, out var k) || k.Equals(at, StringComparison.OrdinalIgnoreCase)).ToList();
                    map[m.Key] = at ?? (m.Ids.Any(live.Contains) || m.Key.EndsWith(Gone, StringComparison.Ordinal) ? m.Key : m.Key + Gone);
                }
            }
            foreach (var k in map.Where(x => x.Key.Equals(x.Value, StringComparison.Ordinal)).Select(x => x.Key).ToList()) map.Remove(k);
        }
        bool any = map.Count + also.Count > 0; if (any) Rename(map, also);
        StampMarks(p, r); return any;
    }

    void Rename(Dictionary<string, string> map, List<(string Key, string To)> also)
    {
        var known = Marks!.Where(m => m.Ids.Count > 0).Select(m => m.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string One(string x)
        {
            if (map.TryGetValue(x, out var n)) return n; if (known.Contains(x) || Head(x) is not { } h || !map.TryGetValue(h, out n)) return x;
            int at = x.IndexOf(h, StringComparison.Ordinal); return x[..at] + n + x[(at + h.Length)..];
        }
        string Now(string key)
        {
            var (body, tail) = Cut(key); if (Storey.IsMatch(body)) return Storey.Replace(body, m => map.GetValueOrDefault(m.Value, m.Value)) + tail;
            if (!body.Contains(", ")) return One(body) + tail;
            var was = body.Split(", ", StringSplitOptions.RemoveEmptyEntries); var now = was.Select(One).ToList(); if (now.SequenceEqual(was)) return key;
            now = now.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            bool sorted = was.SequenceEqual(was.OrderBy(x => x, NaturalComparer.Instance)); return string.Join(", ", sorted ? now.OrderBy(x => x, NaturalComparer.Instance) : now) + tail;      // fleta e bashkuar i ka markat me radhë
        }
        // blloku ka markën brenda emrit: "tra-T3-1", dhe te fleta e bashkuar "T3 · pamja"
        string Block(string b)
        {
            int i0 = b.IndexOf(" · ", StringComparison.Ordinal); if (i0 > 0 && Now(b[..i0]) is var pre && pre != b[..i0]) return pre + Token(b[i0..]);
            return Token(b);
        }
        string Token(string b) { var q = Regex.Split(b, @"([- ])"); bool any = false; for (int i = 0; i < q.Length; i++) if (map.TryGetValue(q[i], out var n)) { q[i] = n; any = true; } return any ? string.Concat(q) : b; }
        Dictionary<string, T> D<T>(Dictionary<string, T> d, Func<T, T>? value = null)
        {
            var res = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
            foreach (var (k, v) in d) res.TryAdd(Now(k), value is null ? v : value(v)); return res;
        }
        Dictionary<string, T> Type<T>(Dictionary<string, T> d, Func<T, T>? copy = null)
        {
            var res = D(d); foreach (var (k, to) in also) if (d.TryGetValue(k, out var v)) res.TryAdd(to, copy is null ? v : copy(v)); return res;
        }
        PerMark = Type(PerMark); ViewPerMark = Type(ViewPerMark); SectionPerMark = Type(SectionPerMark); DetailPerMark = Type(DetailPerMark); BeamCuts = Type(BeamCuts, l => l.ToList());
        Moves = D(Moves, m => { var q = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase); foreach (var (k, v) in m) q.TryAdd(Block(k), v); return q; });
        Hidden = D(Hidden, l => l.Select(Block).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
        if (Bound is not null) Bound = D(Bound, l => l.Select(g => g.Select(Block).ToList()).ToList());
        Groups = Groups.Select(g => new SheetGroup { Kind = g.Kind, Keys = g.Keys.Select(Now).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), Copies = g.Copies.Select(Now).Distinct(StringComparer.OrdinalIgnoreCase).ToList() }).ToList(); Tidy();
        foreach (var d in Details)
        {
            if (d.Kind != Vk.Core.Details.DetailSheet.Kind) { d.Sheet = Now(d.Sheet); if (d.Atoms is { } a) d.Atoms = a.Select(Now).ToList(); }
            if (d.From is { } f) foreach (var k in f.Keys.ToList()) f[k] = map.GetValueOrDefault(f[k], f[k]);
        }
        foreach (var m in Marks!) if (map.TryGetValue(m.Key, out var n)) m.Key = n;
        Marks = Marks.GroupBy(m => m.Key, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
    }
}
