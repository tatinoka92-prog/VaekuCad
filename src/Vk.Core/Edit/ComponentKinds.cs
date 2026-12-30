using System.Text.Json;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Cila shkallë e zgjedhjeve me dorë (<see cref="SheetOptions"/>): pamja, prerjet ose detaji/plani.</summary>
public enum ScaleSlot { View, Section, Detail }

/// <summary>Një kuti shkalle te "FLETA DHE SHKALLA": emri, zgjedhjet dhe shkalla e pluginit.</summary>
/// <param name="Index">Vendi i shkallës te <see cref="Sheet.Scales"/> (kur e zgjedh vetë fleta); −1 = gjithmonë <paramref name="Default"/>.</param>
public sealed record ScaleChoice(ScaleSlot Slot, string Label, int[] Options, int Default, int Index = -1);

/// <summary>
/// Një skedë e dritares së armimit (Urimi: "dritare për secilën nga këto"): çelësi, emri, ikona, fletët që prodhon dhe
/// kategoritë e kontrollit.
/// </summary>
public sealed record ComponentKind(string Key, string Tab, string Title, string Icon, SheetKind[] Sheets, string[] Types, Cat[] Cats,
                                   string One, string Many, string AllText, Func<VkProject, bool> Has)
{
    /// <summary>Disa skeda ndajnë të njëjtat fletë (muret, kafazi, bazamenti te K-M): eksporti "të gjitha" merr vetëm markat e kësaj skede.</summary>
    public bool Shared => ComponentKinds.All.Count(k => k.Sheets.Any(Sheets.Contains)) > 1;
    /// <summary>"K-K" ose "K-S, K-ST".</summary>
    public string Codes => string.Join(", ", Types);
}

/// <summary>Skedat e armimit, në radhën që dalin në dritare (plani i strukturave është dritare më vete).</summary>
public static class ComponentKinds
{
    static bool Of(VkProject p, Cat c) => p.Elements.Any(e => e.Cat == c);

    /// <summary>
    /// A ka projekti mure të këtij lloji. Lloji (kafaz, bazament, sizmik) del nga ndërtimi i mureve; mbahet mend për të njëjtin
    /// projekt sa kohë nuk ndryshojnë muret, që skedat të mos e rillogarisin.
    /// </summary>
    static bool HasWall(VkProject p, WallKind k)
    {
        if (!Of(p, Cat.Wall)) return false;
        long sig = 17;
        foreach (var e in p.Elements)
            if (e.Cat is Cat.Wall or Cat.Slab) unchecked { sig = sig * 31 + HashCode.Combine(e.Cat, e.P1.X, e.P1.Y, e.P1.Z, e.P2.X, e.P2.Y, e.H, e.Type.GetHashCode()); }
        foreach (var g in p.WallGroups ?? new()) foreach (var id in g.Walls) unchecked { sig = sig * 31 + HashCode.Combine(g.Name, id); }
        lock (WallKinds)
        {
            if (!WallKinds.TryGetValue(p, out var c) || c.Sig != sig)
            {
                HashSet<WallKind> set;
                try { var w = Walls.Build(p, Urim.Default.For(p.Info), pools: false); set = w.Stacks.Select(w.SheetOf).ToHashSet(); }
                catch { set = new() { WallKind.Seismic }; }
                WallKinds.AddOrUpdate(p, c = new WallSet(sig, set));
            }
            return c.Kinds.Contains(k);
        }
    }

    sealed record WallSet(long Sig, HashSet<WallKind> Kinds);
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VkProject, WallSet> WallKinds = new();

    static bool SlabOf(VkProject p, Func<SlabKind, bool> f) => p.Elements.Any(e => e.Cat == Cat.Slab && e.Outline.Count >= 3 && f(PlanSheet.KindOf(e)));

    public static readonly ComponentKind Columns = new(Components.Columns, "Kolonat", "Kolonat", "column", new[] { SheetKinds.Columns }, new[] { "K-K" },
        new[] { Cat.Column }, "kolonë", "kolona", "të gjitha kolonat (K-K)", p => Of(p, Cat.Column));
    public static readonly ComponentKind Beams = new(Components.Beams, "Trarët", "Trarët", "beam", new[] { SheetKinds.Beams }, new[] { "K-B" },
        new[] { Cat.Beam }, "tra", "trarë", "të gjithë trarët (K-B)", p => Of(p, Cat.Beam));
    public static readonly ComponentKind Walls0 = new(Components.Walls, "Muret", "Muret", "wall", new[] { SheetKinds.Walls }, new[] { "K-M" },
        new[] { Cat.Wall }, "mur", "mure", "të gjitha muret (K-M)", p => HasWall(p, WallKind.Seismic));
    public static readonly ComponentKind Cores = new(Components.Cores, "Kafazi", "Kafazi i ashensorit", "wall", new[] { SheetKinds.Walls }, new[] { "K-M" },
        new[] { Cat.Wall }, "mur i kafazit", "mure kafazi", "të gjitha muret (K-M)", p => HasWall(p, WallKind.Core));
    public static readonly ComponentKind Basement = new(Components.BasementWalls, "Bazamenti", "Muret e bazamentit", "wall", new[] { SheetKinds.Walls }, new[] { "K-M" },
        new[] { Cat.Wall }, "mur bazamenti", "mure bazamenti", "të gjitha muret (K-M)", p => HasWall(p, WallKind.Basement));
    public static readonly ComponentKind Slabs = new(Components.Slabs, "Soletat", "Soletat", "slab", new[] { SheetKinds.Slabs, SheetKinds.Joists }, new[] { "K-S", "K-ST" },
        new[] { Cat.Slab }, "soletë", "soleta", "të gjitha soletat (K-S)",
        p => SlabOf(p, k => k is not (SlabKind.Raft or SlabKind.Pit or SlabKind.Ramp or SlabKind.Pool or SlabKind.Footing)));
    public static readonly ComponentKind Foundations = new(Components.Foundations, "Themeli", "Themeli", "raft", new[] { SheetKinds.Slabs }, new[] { "K-TH" },
        new[] { Cat.Foundation, Cat.Slab, Cat.Column }, "themel", "themele", "gjithë themeli (K-TH)",
        p => Of(p, Cat.Foundation) || SlabOf(p, k => k is SlabKind.Raft or SlabKind.Pit or SlabKind.Footing) || p.Elements.Any(PileDesign.IsPile));
    public static readonly ComponentKind Stairs = new(Components.Stairs, "Shkallët", "Shkallët", "stair", new[] { SheetKinds.Stairs }, new[] { "K-SH" },
        new[] { Cat.Stair }, "shkallë", "shkallë", "të gjitha shkallët (K-SH)", p => Of(p, Cat.Stair));
    public static readonly ComponentKind Ramps = new(Components.Ramps, "Rampa", "Rampa e makinave", "ramp", new[] { SheetKinds.Ramps }, new[] { "K-RA" },
        new[] { Cat.Slab }, "rampë", "rampa", "të gjitha rampat (K-RA)", p => p.Elements.Any(RampDesign.IsRamp));
    public static readonly ComponentKind Pools = new(Components.Pools, "Pishina", "Pishina", "pool", new[] { SheetKinds.Pools }, new[] { "K-PI" },
        new[] { Cat.Slab }, "pishinë", "pishina", "të gjitha pishinat (K-PI)", p => p.Elements.Any(PoolDesign.IsPoolSlab));

    public static readonly ComponentKind[] All = { Columns, Beams, Walls0, Cores, Basement, Slabs, Foundations, Stairs, Ramps, Pools };

    public static ComponentKind Get(string key) => All.FirstOrDefault(k => k.Key == key) ?? Columns;
    public static ComponentKind? Find(string? key) => All.FirstOrDefault(k => k.Key == key);

    /// <summary>Skeda e armimit të një elementi (menuja e planit, klikimi në 3D); null kur elementi nuk armohet më vete.</summary>
    public static ComponentKind? For(VkProject p, Urim r, Element e) => For(p, r)(e);

    /// <summary>Kontrollet e projektit sipas skedave: sa kalojnë, sa jo, sa janë pa armim (kartat e ballinës).</summary>
    public static Dictionary<string, (int Ok, int Fail, int None)> Counts(VkProject p, Urim r, IEnumerable<ElementCheck> checks)
    {
        var res = new Dictionary<string, (int Ok, int Fail, int None)>();
        var of = For(p, r);
        var els = new Dictionary<string, Element>();
        foreach (var e in p.Elements) els.TryAdd(e.Id, e);
        foreach (var c in checks)
        {
            if (c.Ids.Count == 0 || !els.TryGetValue(c.Ids[0], out var e) || of(e) is not { } k) continue;
            var n = res.GetValueOrDefault(k.Key);
            res[k.Key] = c.Status == Status.Ok ? (n.Ok + 1, n.Fail, n.None) : c.Status == Status.Fail ? (n.Ok, n.Fail + 1, n.None) : (n.Ok, n.Fail, n.None + 1);
        }
        return res;
    }

    /// <summary>Si më sipër për shumë elemente: muret grupohen vetëm një herë.</summary>
    static Func<Element, ComponentKind?> For(VkProject p, Urim r)
    {
        Dictionary<string, ComponentKind>? walls = null;
        Dictionary<string, ComponentKind> Walls1()
        {
            var d = new Dictionary<string, ComponentKind>();
            if (p.Elements.Any(PoolDesign.IsPoolSlab)) foreach (var id in PoolDesign.PoolWallIds(p)) d[id] = Pools;
            var w = Walls.Build(p, r.For(p.Info), pools: false);
            foreach (var s in w.Stacks)
                foreach (var x in s.Storeys.SelectMany(t => t.Els)) d.TryAdd(x.Id, w.SheetOf(s) switch { WallKind.Core => Cores, WallKind.Basement => Basement, _ => Walls0 });
            return d;
        }
        return e => For(p, e, () => walls ??= Walls1());
    }

    static ComponentKind? For(VkProject p, Element e, Func<Dictionary<string, ComponentKind>> walls)
    {
        switch (e.Cat)
        {
            case Cat.Column: return PileDesign.IsPile(e) ? Foundations : Columns;
            case Cat.Beam: return Beams;
            case Cat.Stair: return Stairs;
            case Cat.Foundation: return PoolDesign.IsPoolSlab(e) ? Pools : Foundations;
            case Cat.Wall: return walls().GetValueOrDefault(e.Id) ?? Walls0;
            default:
                if (e.Outline.Count < 3) return null;
                if (RampDesign.IsRamp(e)) return Ramps;
                return PlanSheet.KindOf(e) switch
                {
                    SlabKind.Pool => Pools, SlabKind.Raft or SlabKind.Pit or SlabKind.Footing => Foundations, SlabKind.Ramp => null, _ => Slabs,
                };
        }
    }

    /// <summary>
    /// Kutitë e shkallëve për fletën e hapur të elementit. Te fleta e prerjeve të shkallës në lartësi shkallët janë të sajat.
    /// </summary>
    public static IReadOnlyList<ScaleChoice> Scales(ComponentItem it, Sheet? s)
    {
        int[] v = SheetOptions.AllViewScales, c = SheetOptions.AllSectionScales, d = SheetOptions.DetailScales;
        if (s?.OptKey is not null) return new[] { new ScaleChoice(ScaleSlot.View, "Prerjet", new[] { 25, 50, 75, 100 }, 50, 0) };
        switch (it.SheetType)
        {
            case "K-K": return new[] { new ScaleChoice(ScaleSlot.View, "Pamja", SheetOptions.ViewScales, 50, 0), new ScaleChoice(ScaleSlot.Section, "Prerjet", SheetOptions.SectionScales, 20, 1) };
            case "K-M" when it.Kind == Components.BasementWalls:
                return new[] { new ScaleChoice(ScaleSlot.View, "Pamja", SheetOptions.ViewScales, 50, 1), new ScaleChoice(ScaleSlot.Section, "Detajet", new[] { 20, 25 }, 20, 0) };
            // prerjet në plan të kafazit ose të grupit: fletë pa pamje
            case "K-M" when s is not null && (s.Key == s.Title || s.Key.Contains(" – PRERJ", StringComparison.Ordinal)): return new[] { new ScaleChoice(ScaleSlot.Section, "Prerjet", SheetOptions.SectionScales, 25, 0) };
            case "K-M": return new[] { new ScaleChoice(ScaleSlot.View, "Pamja", SheetOptions.ViewScales, 50, 0), new ScaleChoice(ScaleSlot.Section, "Prerjet", SheetOptions.SectionScales, 25, 1) };
            case "K-B": return new[] { new ScaleChoice(ScaleSlot.View, "Pamja", new[] { 25, 50, 75, 100 }, 50, 0), new ScaleChoice(ScaleSlot.Section, "Prerjet", c, 20, 1) };
            case "K-S": return new[] { new ScaleChoice(ScaleSlot.View, "Plani", new[] { 50, 75, 100, 150, 200 }, 100, 0) };
            case "K-ST": return new[] { new ScaleChoice(ScaleSlot.View, "Brinja", new[] { 20, 25, 50 }, 20), new ScaleChoice(ScaleSlot.Section, "Detajet", c, 10) };
            case "K-SH": return new[]
            {
                new ScaleChoice(ScaleSlot.View, "Prerjet", new[] { 20, 25, 50 }, 25), new ScaleChoice(ScaleSlot.Section, "Tërthore", c, 20), new ScaleChoice(ScaleSlot.Detail, "Plani", d, 50),
            };
            case "K-RA": return new[]
            {
                new ScaleChoice(ScaleSlot.View, "Gjatësore", new[] { 25, 50, 75, 100 }, 50), new ScaleChoice(ScaleSlot.Section, "Prerjet", c, 20), new ScaleChoice(ScaleSlot.Detail, "Plani", new[] { 50, 100 }, 100),
            };
            case "K-PI": return new[]
            {
                new ScaleChoice(ScaleSlot.View, "Prerjet", new[] { 20, 25, 50 }, 25), new ScaleChoice(ScaleSlot.Section, "Detajet", c, 10), new ScaleChoice(ScaleSlot.Detail, "Plani", new[] { 20, 25, 50 }, 50),
            };
        }
        // themeli: sipas llojit të elementit
        return RebarEditor.Parse(it.Ref)?.Kind switch
        {
            PitDesign.Kind => new[] { new ScaleChoice(ScaleSlot.View, "Plani", new[] { 25, 50, 75, 100 }, 50, 0), new ScaleChoice(ScaleSlot.Section, "Armimi", c, 25, 1) },
            PileDesign.Kind => new[] { new ScaleChoice(ScaleSlot.View, "Pamja", new[] { 25, 50, 75, 100 }, 50), new ScaleChoice(ScaleSlot.Section, "Prerjet", c, 20) },
            CapDesign.Kind => new[] { new ScaleChoice(ScaleSlot.Section, "Prerjet", c, 25) },
            Footings.Kind => new[] { new ScaleChoice(ScaleSlot.Section, "Prerjet", c, it.Group == Components.StripGroup ? 20 : 25) },
            _ => new[] { new ScaleChoice(ScaleSlot.View, "Plani", new[] { 50, 75, 100, 150, 200 }, 100, 0) },
        };
    }
}

public static partial class Components
{
    public const string Beams = "traret", Cores = "kafazi", BasementWalls = "bazamenti", Slabs = "soletat", Foundations = "themeli",
                        Stairs = "shkallet", Ramps = "rampa", Pools = "pishina";
    public const string StripGroup = "THEMELET SHIRIT";

    /// <summary>Vlerat që zgjodhi programi për elementin ("poshtë X Ø10/20"), nga projektimi i fundit.</summary>
    static string ChosenText(VkProject p, string kind, string key, params string[] want)
    {
        if (!p.Chosen.TryGetValue(kind + ":" + key, out var ch)) return "";
        var full = ch.Where(x => x.Value.Length > 0).ToDictionary(x => x.Key, x => x.Value);
        var res = want.Where(full.ContainsKey).Select(w => $"{w} {full[w]}").ToList();
        return string.Join(" · ", res.Count > 0 ? res : full.Take(3).Select(x => $"{x.Key} {x.Value}").ToList());
    }

    static bool IsManual(VkProject p, string kind, params string[] keys) => keys.Any(k => p.Manual.Get(kind, k).Count > 0);
    static List<Cat> CatsOf(string kind) => ComponentKinds.Get(kind).Cats.ToList();

    /// <summary>Gjendja e një elementi pa kontroll nga Checker: nga kontrollet e projektimit.</summary>
    static Status? StatusOf(IReadOnlyList<ElementCheck>? checks, string kind, HashSet<string> ids, bool fail)
    {
        if (checks is null) return null;
        Status? st = null;
        foreach (var c in CatsOf(kind)) if (Worst(checks, c, ids) is { } w) st = st is null || Rank(w) > Rank(st.Value) ? w : st;
        return st ?? (fail ? Status.Fail : Status.Ok);
        static int Rank(Status s) => s == Status.Fail ? 2 : s == Status.NoRebar ? 1 : 0;
    }

    static string ReasonOf(IReadOnlyList<ElementCheck>? checks, string kind, HashSet<string> ids) =>
        CatsOf(kind).Select(c => Reason(checks, c, ids)).FirstOrDefault(x => x.Length > 0) ?? "";

    // ================================================================= trarët

    static List<ComponentItem> BeamItems(VkProject p, IReadOnlyList<ElementCheck>? checks)
    {
        var res = new List<ComponentItem>();
        foreach (var g in Analysis.Beams.Group(Analysis.Beams.Lines(p)))
        {
            var rep = g.Rep;
            var els = g.Lines.SelectMany(l => l.Elements).ToList();
            var ids = els.Select(e => e.Id).ToHashSet();
            string key = BeamDetailer.Key(rep);
            var levels = g.Lines.Select(l => l.Level).Where(l => l.Length > 0).Distinct().ToList();
            var ch = p.Chosen.GetValueOrDefault(BeamDetailer.Kind + ":" + key);
            string bars = ""; var keys = g.Lines.Select(BeamDetailer.Key).ToHashSet(); bool hand = p.Manual.Beams.Any(b => !b.Empty && keys.Contains(b.Key));
            if (ch is not null && !hand) bars = string.Join(" · ", new[] { ch.GetValueOrDefault("sipër") is { Length: > 0 } a ? "sipër " + a : "", ch.GetValueOrDefault("poshtë 0") is { } n && ch.GetValueOrDefault("poshtë Ø") is { } d ? $"poshtë {n}{d}" : "", ch.GetValueOrDefault("stafat") ?? "" }.Where(x => x.Length > 0));
            else
            {
                var lg = rep.Rebar.Where(x => !BeamPart.IsStirrup(x.Part)).ToList(); var st = rep.Rebar.Where(x => BeamPart.IsStirrup(x.Part)).ToList();
                bars = string.Join(" · ", new[] { lg.Count > 0 ? "Ø" + string.Join("/", lg.Select(x => x.Dia).Distinct().OrderBy(x => x).Select(x => Num.F(x))) : "", st.Count > 0 ? $"stafa Ø{Num.F(st.Max(x => x.Dia))}" : "" }.Where(x => x.Length > 0));
            }
            int full = rep.Spans.Count(s => !s.Cantilever), can = rep.Spans.Count - full;
            string where = g.Axes.Count > 1 ? "akset " + string.Join(", ", g.Axes) : rep.Axis.Length > 0 ? "aksi " + rep.Axis : rep.Where;
            res.Add(new ComponentItem(Beams, g.Mark, "", $"{where} · {full} hapësira{(can > 0 ? $" + {can} konsol" : "")}", $"{BeamDetailer.Kind}:{key}", key, g.Mark,
                                      rep.Rebar.Any() ? Worst(checks, Cat.Beam, ids) : Status.NoRebar)
            {
                Ids = ids, SheetType = "K-B", Copies = g.Count, Axes = g.Lines.Select(l => l.Axis).Where(a => a.Length > 0).Distinct().ToList(),
                Section = string.Join(" · ", rep.Spans.Select(s => $"{Num.Cm(s.B)}×{Num.Cm(s.H)}").Distinct()), Bars = bars,
                Levels = $"{where} · " + (levels.Count > 3 ? $"{levels[^1]} … {levels[0]}" : string.Join(", ", levels)), Floors = levels,
                Manual = hand || IsManual(p, BeamDetailer.Kind, keys.ToArray()), Reason = Reason(checks, Cat.Beam, ids),
            });
        }
        return res;
    }

    // ================================================================= soletat dhe themeli

    static ComponentItem SlabItem(VkProject p, string kind, PlanSheet.Floor fl, PlanSheet.SlabEl s, string group, string owner, IReadOnlyList<ElementCheck>? checks, string mark)
    {
        var ids = SlabChecks.Same(p, fl, s).ToHashSet();
        var bb = Geo.BoundsOf(s.Outer);
        double area = (Math.Abs(Geo.Area(s.Outer)) - s.Holes.Sum(h => Math.Abs(Geo.Area(h)))) / 1e6;
        var st = StatusOf(checks, kind, ids, false);
        return new ComponentItem(kind, mark, group, $"{Num.F(area, "0.#")} m²", $"{SlabDesign.Kind}:{s.Id}", s.Id, owner, st)
        {
            Ids = ids, Owner = owner, SheetType = fl.Lowest && s.Kind == SlabKind.Raft ? "K-TH" : "K-S", Copies = fl.Copies,
            Section = $"h={Num.Cm(s.H)} · {Num.F(area, "0.#")} m²", Bars = ChosenText(p, SlabDesign.Kind, s.Id, "poshtë X", "poshtë Y"),
            Levels = GridRef.Label(p, bb.Center, 1e9), Floors = fl.Levels.Select(l => l.Name).ToList(),
            Manual = IsManual(p, SlabDesign.Kind, s.Id) || p.Manual.Slabs.Any(h => !h.Empty && ids.Contains(h.Key)), Reason = ReasonOf(checks, kind, ids),
        };
    }

    /// <summary>Emrat e soletave të një kati: marka kur është e vetme, përndryshe S20-1, S20-2… nga lart-majtas.</summary>
    static IEnumerable<(PlanSheet.SlabEl S, string Mark)> Named(IEnumerable<PlanSheet.SlabEl> slabs)
    {
        static string Base(PlanSheet.SlabEl s) => s.Mark.Length > 0 ? s.Mark : s.Kind == SlabKind.Raft ? "Radieri" : $"S{Num.Cm(s.H)}";
        var all = slabs.OrderByDescending(s => Math.Round(Geo.BoundsOf(s.Outer).MaxY / 500)).ThenBy(s => Geo.BoundsOf(s.Outer).MinX).ToList();
        var n = new Dictionary<string, int>();
        foreach (var s in all)
        {
            string b = Base(s);
            if (all.Count(x => Base(x) == b) == 1) { yield return (s, b); continue; }
            n[b] = n.GetValueOrDefault(b) + 1;
            yield return (s, $"{b}-{n[b]}");
        }
    }

    static List<ComponentItem> SlabItems(VkProject p, Urim r, IReadOnlyList<ElementCheck>? checks)
    {
        var res = new List<ComponentItem>();
        foreach (var fl in PlanSheet.Floors(p, r))
        {
            var mine = fl.Slabs.Where(s => SlabDesign.Designable(s.Kind) && s.Kind is not (SlabKind.Pool or SlabKind.Ramp) && !(fl.Lowest && s.Kind == SlabKind.Raft)).ToList();
            if (mine.Count == 0) continue;
            string owner = SlabSheet.Owner(fl);
            if (owner == RaftOwner) owner = SlabSheet.FloorName(fl);
            foreach (var (s, mark) in Named(mine)) res.Add(SlabItem(p, Slabs, fl, s, owner, SlabSheet.Owner(fl), checks, mark));
        }
        foreach (var jf in JoistDesign.Run(p, r))
            foreach (var t in jf.Types)
            {
                var ids = t.Panels.SelectMany(x => SlabChecks.Same(p, jf.Fl, x.S)).ToHashSet();
                res.Add(new ComponentItem(Slabs, t.Mark, JoistSheet.Owner(jf), $"{t.Panels.Count} panele", $"{JoistDesign.Kind}:{t.Rep.Key}", t.Rep.S.Id, JoistSheet.Owner(jf),
                                          StatusOf(checks, Slabs, ids, t.Panels.Any(x => x.Fail)))
                {
                    Ids = ids, Owner = JoistSheet.Owner(jf), SheetType = "K-ST", Copies = t.Panels.Count * jf.Same,
                    Section = $"h={Num.Cm(t.Rep.H)} · brinja {Num.Cm(t.Rep.Bw)}/{Num.Cm(t.Rep.I)}{(t.Rep.Cross ? " · të kryqëzuara" : "")}",
                    Bars = ChosenText(p, JoistDesign.Kind, t.Rep.Key), Levels = jf.Name, Floors = jf.Fl.Levels.Select(l => l.Name).ToList(),
                    Manual = t.Panels.Any(x => x.Manual), Reason = ReasonOf(checks, Slabs, ids),
                });
            }
        return res;
    }

    public const string RaftOwner = "RADIERI";

    static List<ComponentItem> FoundationItems(VkProject p, Urim r, IReadOnlyList<ElementCheck>? checks)
    {
        var res = new List<ComponentItem>();
        const string k = Foundations;
        foreach (var fl in PlanSheet.Floors(p, r).Where(f => f.Lowest))
            foreach (var (s, mark) in Named(fl.Slabs.Where(s => s.Kind == SlabKind.Raft)))
                res.Add(SlabItem(p, k, fl, s, RaftOwner, SlabSheet.Owner(fl), checks, mark is "Themel" or "Radieri" && fl.SmallRaft ? fl.SmallName : mark));
        ComponentItem It(string group, string mark, string dk, string id, IEnumerable<string> ids, int copies, string sec, string sub, string bars, string level, bool manual, bool fail)
        {
            var set = ids.ToHashSet();
            return new ComponentItem(k, mark, group, sub, $"{dk}:{id}", id, mark, StatusOf(checks, k, set, fail))
            {
                Ids = set, SheetType = "K-TH", Copies = copies, Section = sec, Bars = bars, Levels = level, Floors = level.Length > 0 ? new[] { level } : Array.Empty<string>(),
                Manual = manual, Reason = ReasonOf(checks, k, set),
            };
        }
        if (p.Elements.Any(e => e.Outline.Count >= 3 && PlanSheet.KindOf(e) == SlabKind.Pit))
            foreach (var pd in PitDesign.Run(p, r))
                res.Add(It("GROPA E ASHENSORIT", pd.Mark, PitDesign.Kind, pd.Id, pd.Ids.Append(pd.Id), pd.Same, $"{Num.Cm(pd.Bx)}×{Num.Cm(pd.By)}, fundi {Num.Cm(pd.Tf)}", $"kuota {Num.Level(pd.Zf)}",
                           ChosenText(p, PitDesign.Kind, pd.Id), Num.Level(pd.Zf), pd.Manual, pd.Checks.Any(c => c.Contains('✗'))));
        var (pads, strips) = Footings.Run(p, r);
        foreach (var f in pads.Concat(strips))
            res.Add(It(f.IsStrip ? StripGroup : "THEMELET E VEÇUARA", f.Mark, Footings.Kind, f.Ids[0], f.Ids, Math.Max(1, f.Ids.Count),
                       f.IsStrip ? $"b={Num.Cm(Math.Min(f.Lu, f.Lv))}, h={Num.Cm(f.H)}" : $"{Num.Cm(f.Lu)}×{Num.Cm(f.Lv)}×{Num.Cm(f.H)}", f.Kind,
                       ChosenText(p, Footings.Kind, f.Ids[0]), Num.Level(f.ZTop), IsManual(p, Footings.Kind, f.Ids.ToArray()), false));
        if (p.Elements.Any(PileDesign.IsPile))
        {
            var (piles, caps) = PileDesign.Run(p, r);
            foreach (var c in caps)
                res.Add(It("KOKAT MBI PILOTA", c.Mark, CapDesign.Kind, c.Ids[0], c.Ids, c.Same, $"h={Num.Cm(c.H)}, {c.Piles.Count} pilota", "", ChosenText(p, CapDesign.Kind, c.Ids[0]), Num.Level(c.ZTop), c.Manual, false));
            foreach (var d in piles)
                res.Add(It("PILOTAT", d.Mark, PileDesign.Kind, d.Ids[0], d.Ids, d.Same, $"Ø{Num.Cm(d.D)}, L={Num.F(d.L / 1000, "0.00")} m", "", ChosenText(p, PileDesign.Kind, d.Ids[0]), Num.Level(d.ZHead), d.Manual, false));
        }
        return res;
    }

    // ================================================================= shkallët, rampa, pishina

    static List<ComponentItem> StairItems(VkProject p, Urim r, IReadOnlyList<ElementCheck>? checks)
    {
        var res = new List<ComponentItem>();
        var cases = StairDesign.Run(p, r);
        foreach (var c in cases)
        {
            var f = c.Flights[0].F;
            var ids = c.Ids.Concat(c.Flights.Select(x => x.F.Id)).ToHashSet();
            bool many = cases.Count(x => x.Mark == c.Mark) > 1;
            string where = $"{c.Level} → {c.LevelTo}" + (c.At.Length > 0 ? $" ({c.At})" : "");
            res.Add(new ComponentItem(Stairs, many ? $"{c.Mark} {c.Level}" + (c.At.Length > 0 ? $" ({c.At})" : "") : c.Mark, many ? "SHKALLA " + c.Mark : "", where, $"{StairDesign.Kind}:{f.Id}", f.Id, c.Mark,
                                      StatusOf(checks, Stairs, ids, c.Fail))
            {
                Ids = ids, Owner = c.Mark, SheetType = "K-SH", Copies = Math.Max(1, c.Same), Section = $"{c.Flights.Count} krahë · t={Num.Cm(f.T)} · b={Num.Cm(f.B)}",
                Bars = string.Join(" · ", StairDesign.Chosen(c.Flights[0]).Take(3).Select(x => $"{x.Key} {x.Value}")), Levels = where, Floors = c.Levels.Count > 0 ? c.Floors : new[] { c.Level },
                Manual = IsManual(p, StairDesign.Kind, StairDesign.Key(c.Mark)) || c.StoreyFlights.Any(f => StairDesign.OwnKey(p.Manual, c.Mark, f) is not null), Reason = ReasonOf(checks, Stairs, ids),
            });
        }
        var curves = StairCurve.Run(p, r);
        foreach (var c in curves)
        {
            var ids = c.Ids.ToHashSet(); bool many = cases.Any(x => x.Mark == c.Mark) || curves.Count(x => x.Mark == c.Mark) > 1; string at = c.At.Length > 0 ? $" ({c.At})" : "", where = $"{c.Level} → {c.LevelTo}{at}";
            res.Add(new ComponentItem(Stairs, many ? $"{c.Mark} {c.Level}{at}" : c.Mark, many ? "SHKALLA " + c.Mark : "", where, $"{StairDesign.Kind}:{c.F.Id}", c.F.Id, c.Mark, StatusOf(checks, Stairs, ids, c.Fail))
            {
                Ids = ids, Owner = c.Mark, SheetType = "K-SH", Copies = Math.Max(1, c.Same), Section = $"{(c.F.Helical ? "helikoidale" : "me shkelës të kthyer")} · t={Num.Cm(c.F.T)} · b={Num.Cm(c.F.B)}",
                Bars = string.Join(" · ", StairCurve.Chosen(c).Select(x => $"{x.Key} {x.Value}")), Levels = where, Floors = c.Floors,
                Manual = IsManual(p, StairDesign.Kind, StairDesign.Key(c.Mark)) || c.Flights.Any(f => StairDesign.OwnKey(p.Manual, c.Mark, new[] { f }) is not null), Reason = ReasonOf(checks, Stairs, ids),
            });
        }
        // konsol, sharrë, tërthore: krahët dhe pushimi veç
        var forms = StairOther.Run(p, r);
        foreach (var c in forms)
        {
            var ids = c.Ids.ToHashSet(); bool many = cases.Any(x => x.Mark == c.Mark) || curves.Any(x => x.Mark == c.Mark) || forms.Count(x => x.Mark == c.Mark) > 1; string at = c.At.Length > 0 ? $" ({c.At})" : "", where = c.IsLanding ? $"{Num.Level(c.Landing!.L.Z)}{at}" : $"{c.Level} → {c.LevelTo}{at}"; string id = c.Places[0].Id;
            res.Add(new ComponentItem(Stairs, many ? $"{c.Mark} {c.Part} {c.Level}{at}" : c.Mark, many ? "SHKALLA " + c.Mark : "", where, $"{StairDesign.Kind}:{id}", id, c.Mark, StatusOf(checks, Stairs, ids, c.Fail))
            {
                Ids = ids, Owner = c.Mark, SheetType = "K-SH", Copies = Math.Max(1, c.Same), Section = StairOther.Size(c), Bars = StairOther.Provided(c), Levels = where, Floors = c.Floors,
                Manual = !c.IsLanding && (IsManual(p, StairDesign.Kind, StairDesign.Key(c.Mark)) || c.Flights.Any(f => StairDesign.OwnKey(p.Manual, c.Mark, new[] { f }) is not null)), Reason = ReasonOf(checks, Stairs, ids),
            });
        }
        // ajo që programi nuk e projekton del e kuqe me arsyen, si te kontrolli i projektit
        foreach (var (mark, form, fl, why) in StairDesign.Undesigned(p, r))
        {
            var e = fl.MinBy(x => Math.Min(x.P1.Z, x.P2.Z))!; double z = Math.Min(e.P1.Z, e.P2.Z); string lv = p.Levels.OrderBy(l => Math.Abs(l.Elev - z)).FirstOrDefault()?.Name ?? Num.Level(z); var ids = fl.Select(x => x.Id).ToHashSet(); bool many = res.Any(x => x.Owner == mark);
            res.Add(new ComponentItem(Stairs, many ? $"{mark} {Analysis.StairForms.Short(form)}" : mark, many ? "SHKALLA " + mark : "", lv, $"{StairDesign.Kind}:{e.Id}", e.Id, mark, StatusOf(checks, Stairs, ids, true))
            { Ids = ids, Owner = mark, SheetType = "K-SH", Copies = Math.Max(1, fl.Count), Section = $"{Analysis.StairForms.Short(form)} · e pa projektuar", Bars = "", Levels = lv, Floors = new[] { lv }, Manual = false, Reason = why });
        }
        return res;
    }

    static List<ComponentItem> RampItems(VkProject p, Urim r, IReadOnlyList<ElementCheck>? checks) =>
        RampDesign.Run(p, r).Select(c =>
        {
            var ids = c.Ids.ToHashSet();
            return new ComponentItem(Ramps, c.Mark, "", c.SchemeName, $"{RampDesign.Kind}:{c.Id}", c.Id, c.Mark, StatusOf(checks, Ramps, ids, c.Fail))
            {
                Ids = ids, SheetType = "K-RA", Section = $"i={c.SlopeText}% · {Num.F(c.Lh / 1000, "0.00")}×{Num.F(c.B / 1000, "0.00")} m · h={Num.Cm(c.H)}",
                Bars = ChosenText(p, RampDesign.Kind, c.Id, "kryesoret", "sipër"), Levels = $"{Num.Level(c.ZBot)} → {Num.Level(c.ZTop)}", Floors = new[] { c.Level },
                Manual = c.Manual, Reason = ReasonOf(checks, Ramps, ids),
            };
        }).ToList();

    static List<ComponentItem> PoolItems(VkProject p, Urim r, IReadOnlyList<ElementCheck>? checks) =>
        PoolDesign.Run(p, r).Select(c =>
        {
            var ids = c.Ids.Concat(c.WallIds).Append(c.Id).ToHashSet();
            return new ComponentItem(Pools, c.Mark, "", $"muret {c.TText}, fundi {Num.Cm(c.Hb)}", $"{PoolDesign.Kind}:{c.Id}", c.Id, c.Mark, StatusOf(checks, Pools, new HashSet<string> { c.Id }, false))
            {
                Ids = ids, SheetType = "K-PI", Section = $"{Num.F(c.Lx / 1000, "0.00")}×{Num.F(c.Ly / 1000, "0.00")}×{Num.F(c.H / 1000, "0.00")} m",
                Bars = ChosenText(p, PoolDesign.Kind, c.Id), Levels = $"fundi {Num.Level(c.ZBot)}", Floors = new[] { c.Level },
                Manual = IsManual(p, PoolDesign.Kind, c.Id), Reason = ReasonOf(checks, Pools, new HashSet<string> { c.Id }),
            };
        }).ToList();

    // ================================================================= fletët

    /// <summary>
    /// Vendosja e përbashkët e planeve K-S / K-TH nga ndërtimi i fundit i plotë: fleta e një kati rindërtohet brenda pak
    /// qindësive kur ndryshon armimi, me të njëjtin format dhe numër si te eksporti.
    /// </summary>
    static readonly object SlabLock = new();
    static string _slabSig = "";
    static readonly Dictionary<string, SlabSheet.Common> SlabCommons = new();
    static readonly Dictionary<string, List<string>> SlabCodes = new();

    static string SlabSig(VkProject p, Urim r, SheetOptions opt, List<PlanSheet.Floor> floors)
    {
        // zhvendosjet e blloqeve nuk ndryshojnë vendosjen: jashtë çelësit, që tërheqja e një blloku të mos rindërtojë gjithçka
        var o = new { opt.Format, opt.PerMark, opt.ViewPerMark, opt.SectionPerMark, opt.DetailPerMark };
        return string.Join("\n", floors.Select(f => $"{SlabSheet.FloorName(f)}@{f.Z}|{f.Sig}")) + "\n" + JsonSerializer.Serialize(o, VkJson.Options) + "\n" + JsonSerializer.Serialize(r, VkJson.Options) + "\n" + JsonSerializer.Serialize(p.Info, VkJson.Options);
    }

    static List<Sheet> SlabFloorSheets(VkProject p, Urim r, string elementId, SheetOptions opt, List<string> log)
    {
        var floors = PlanSheet.Floors(p, r);
        if (SlabChecks.Find(p, floors, elementId) is not { } at) { log.Add("Soleta nuk gjendet në asnjë plan."); return new(); }
        string owner = SlabSheet.Owner(at.Floor), kind = at.Floor.Slabs.Any(s => s.Kind == SlabKind.Raft) ? "K-TH" : "K-S", sig = SlabSig(p, r, opt, floors);
        if (opt.Arranged(kind)) return Pipeline.SlabSheets(p, r, log, opt: opt, only: kind).Where(s => s.Owners.Contains(owner)).ToList();
        lock (SlabLock)
        {
            if (_slabSig == sig && SlabCommons.TryGetValue(owner, out var cm))
            {
                var fd = SlabDesign.Run(p, r, log, fl => fl.Slabs.Any(s => s.Id == at.Slab.Id)).FirstOrDefault();
                var codes = SlabCodes.GetValueOrDefault(owner) ?? new();
                int i = 0;
                if (fd is not null && SlabSheet.One(p, r, fd, cm, opt, raft => i < codes.Count ? codes[i++] : $"{(raft ? "K-TH" : "K-S")}-{++i:00}") is { } one) return one;
            }
            SlabCommons.Clear(); SlabCodes.Clear();
            int ns = 1, nt = 1;
            var all = SlabSheet.All(p, r, raft => raft ? $"K-TH-{nt++:00}" : $"K-S-{ns++:00}", log, null, opt, SlabCommons);
            foreach (var g in all.SelectMany(s => s.Owners.Select(o => (O: o, S: s))).GroupBy(x => x.O)) SlabCodes[g.Key] = g.Select(x => x.S.Code).ToList();
            _slabSig = sig;
            return all.Where(s => s.Owners.Contains(owner)).ToList();
        }
    }

    /// <summary>Fletët e elementit për skedat që nuk janë kolona ose mure; numrat dhe grupimi janë si te eksporti.</summary>
    static List<Sheet> OtherSheets(VkProject p, Urim r, string kind, string elementId, SheetOptions opt, List<string> log, IReadOnlyDictionary<string, string>? codes)
    {
        List<Sheet> Mine(IEnumerable<Sheet> all, params string[] marks) => all.Where(s => s.OwnedBy(marks)).ToList();
        switch (kind)
        {
            case Beams:
            {
                var g = Analysis.Beams.Group(Analysis.Beams.Lines(p)).FirstOrDefault(x => x.Lines.Any(l => l.Elements.Any(e => e.Id == elementId)));
                if (g is null) { log.Add("Trau nuk ka armim – fleta nuk ndërtohet."); return new(); }
                return Mine(Pipeline.BeamSheets(p, r, log, opt: opt), g.Mark);
            }
            case Stairs:
            {
                var c = StairDesign.Run(p, r).FirstOrDefault(x => x.Ids.Contains(elementId) || x.Flights.Any(f => f.F.Id == elementId));
                string? mk = c?.Mark ?? StairCurve.Find(StairCurve.Run(p, r), elementId)?.Mark ?? StairOther.Find(StairOther.Run(p, r), elementId)?.Mark ?? StairDesign.Undesigned(p, r).Where(x => x.Flights.Any(e => e.Id == elementId)).Select(x => x.Mark).FirstOrDefault();
                if (mk is null) { log.Add("Shkalla nuk u gjet."); return new(); }
                // numri i parë nga numërimi i plotë (referencat ndërmjet prerjeve dhe armimit janë brenda fletëve)
                string? first = codes?.GetValueOrDefault(StairHeight.HeightKey(mk)) ?? codes?.GetValueOrDefault(mk);
                int no = first is { Length: > 5 } && int.TryParse(first[5..], out int v) ? v : 1;
                return Pipeline.StairSheets(p, r, log, no, opt: opt, only: mk);
            }
            case Ramps:
                return RampDesign.Run(p, r).FirstOrDefault(x => x.Ids.Contains(elementId)) is { } rc ? Mine(Pipeline.RampSheets(p, r, log, opt: opt), rc.Mark) : new();
            case Pools:
                return PoolDesign.Run(p, r).FirstOrDefault(x => x.Id == elementId || x.Ids.Contains(elementId) || x.WallIds.Contains(elementId)) is { } pc
                    ? Mine(Pipeline.PoolSheets(p, r, log, opt: opt), pc.Mark) : new();
            case Slabs:
            {
                var el = p.Elements.FirstOrDefault(e => e.Id == elementId);
                if (el is null) { log.Add("Soleta nuk u gjet."); return new(); }
                if (!PlanSheet.IsJoist(PlanSheet.KindOf(el))) return SlabFloorSheets(p, r, elementId, opt, log);
                var floors = JoistDesign.Run(p, r);
                var jf = floors.FirstOrDefault(f => f.Panels.Any(x => SlabChecks.Same(p, f.Fl, x.S).Contains(elementId)));
                if (jf is null) { log.Add("Soleta me traveta nuk u projektua."); return new(); }
                int at = floors.IndexOf(jf), n = 1;
                if (opt.Arranged("K-ST"))
                {
                    var key = JoistSheet.All(p, r, new List<JoistFloor> { jf }, () => "K-ST-00", new List<string>())[0].Key;
                    return Pipeline.JoistSheets(p, r, log, opt: opt).Where(s => s.Key.Split(", ").Contains(key) || s.Key.StartsWith(key, StringComparison.Ordinal)).ToList();
                }
                // katet para tij mund të kenë disa fletë: numri vazhdon si te seti i plotë
                if (at > 0) n += JoistSheet.All(p, r, floors.Take(at).ToList(), () => "K-ST-00", new List<string>(), opt).Count;
                return JoistSheet.All(p, r, new List<JoistFloor> { jf }, () => $"K-ST-{n++:00}", log, opt);
            }
            default: return FoundationSheets(p, r, elementId, opt, log);
        }
    }

    /// <summary>
    /// Numrat e fletëve si te eksporti (çelësi i fletës → kodi) për skedat ku fleta e një elementi ndërtohet më vete: muret dhe
    /// shkallët. Ndërtohen të gjitha fletët, prandaj dritarja e bën në sfond pasi ka treguar fletën.
    /// </summary>
    public static Dictionary<string, string>? Codes(VkProject p, Urim r, string kind, SheetOptions opt)
    {
        if (kind is not (Walls or Cores or BasementWalls or Stairs)) return null;
        var res = new SheetCodes(); bool fit = kind != Stairs && opt.Arranged("K-M");
        if (fit) { opt = opt.Few(null, null); opt.OnFit = f => res.With = f.With; }
        var units = fit ? Analysis.Walls.Build(p, r.For(p.Info), pools: false).Assemblies.Select(a => a.Mark).Append(Basement).ToHashSet() : new HashSet<string>();
        foreach (var s in kind == Stairs ? Pipeline.StairSheets(p, r, new(), opt: opt) : Pipeline.WallSheets(p, r, new(), 1, opt))
        {
            res.TryAdd(s.Key, s.Code);
            var own = s.Owners.Where(units.Contains).ToList(); foreach (var u in own) { if (!res.Mates.TryGetValue(u, out var set)) res.Mates[u] = set = new HashSet<string>(); set.UnionWith(own); }
        }
        return res;
    }

    /// <summary>Çelësi i fletës → kodi, dhe me "Optimizo fletët" cilat fletë janë bashkuar e cilët grupe ndajnë fletë.</summary>
    public sealed class SheetCodes : Dictionary<string, string>
    {
        public SheetCodes() : base(StringComparer.OrdinalIgnoreCase) { }
        public IReadOnlyDictionary<string, string>? With { get; internal set; }
        public Dictionary<string, HashSet<string>> Mates { get; } = new();
    }

    static List<Sheet> FoundationSheets(VkProject p, Urim r, string elementId, SheetOptions opt, List<string> log)
    {
        var el = p.Elements.FirstOrDefault(e => e.Id == elementId);
        if (el is null) { log.Add("Themeli nuk u gjet."); return new(); }
        var floors = PlanSheet.Floors(p, r);
        bool raft = floors.Any(f => f.Lowest && f.Slabs.Any(s => s.Kind == SlabKind.Raft));
        if (raft && PlanSheet.IsRaft(el) && !Footings.IsPad(el) && !Footings.IsStrip(el)) return SlabFloorSheets(p, r, elementId, opt, log);
        if (opt.Arranged("K-TH"))
        {
            string? own = PitDesign.Run(p, r).FirstOrDefault(x => x.Id == elementId || x.Ids.Contains(elementId))?.Mark;
            if (own is null && p.Elements.Any(PileDesign.IsPile)) { var (pl, cp) = PileDesign.Run(p, r); own = pl.FirstOrDefault(x => x.Ids.Contains(elementId))?.Mark ?? cp.FirstOrDefault(x => x.Ids.Contains(elementId))?.Mark; }
            if (own is null) { var (pd0, st0) = Footings.Run(p, r); own = pd0.Concat(st0).FirstOrDefault(x => x.Ids.Contains(elementId))?.Mark; }
            if (own is not null) return Pipeline.SlabSheets(p, r, log, opt: opt, only: "K-TH").Where(s => s.OwnedBy(new[] { own })).ToList();
        }
        // numrat vazhdojnë pas fletëve të radierit, si te Pipeline.SlabSheets
        var th = new List<string>();
        if (raft && floors.FirstOrDefault(f => f.Lowest)?.Slabs.FirstOrDefault(s => s.Kind == SlabKind.Raft) is { } rs)
            th = SlabFloorSheets(p, r, rs.Id, opt, new List<string>()).Select(s => s.Code).ToList();
        int nt = th.Count + 1;
        string Next() => $"K-TH-{nt++:00}";
        var pits = PitDesign.Run(p, r);
        if (pits.Count > 0)
        {
            var sh = PitSheet.All(p, r, pits, Next, Pipeline.RaftRef(th), log, opt);
            if (pits.FirstOrDefault(x => x.Id == elementId || x.Ids.Contains(elementId)) is { } pd) return sh.Where(s => s.OwnedBy(new[] { pd.Mark })).ToList();
        }
        if (p.Elements.Any(PileDesign.IsPile))
        {
            var (piles, caps) = PileDesign.Run(p, r);
            var sh = PileSheet.All(p, r, piles, caps, Next, log, opt);
            string? mark = piles.FirstOrDefault(x => x.Ids.Contains(elementId))?.Mark ?? caps.FirstOrDefault(x => x.Ids.Contains(elementId))?.Mark;
            if (mark is not null) return sh.Where(s => s.OwnedBy(new[] { mark })).ToList();
        }
        var (pads, strips) = Footings.Run(p, r);
        if (pads.Concat(strips).FirstOrDefault(x => x.Ids.Contains(elementId)) is { } fd)
            return FootingSheet.All(p, r, pads, strips, Next, log, opt).Where(s => s.OwnedBy(new[] { fd.Mark })).ToList();
        log.Add("Ky themel nuk ka fletë armimi.");
        return new();
    }

    // ================================================================= 3D

    /// <summary>
    /// Pamja 3D e skedave të reja: betoni nga trupat e modelit (të njëjtët si te plani 3D dhe IFC) dhe hekurat: te trarët ato të
    /// vendosura në model, te soletat dhe radieri rrjetat e projektuara me këmbët.
    /// </summary>
    public static (List<Bar3D> Bars, List<(Solid S, bool Here)> Solids) Model3D(VkProject p, Urim r, ComponentItem it, string elementId, int maxBars = 40000)
    {
        r = r.For(p.Info);
        var bars = new List<Bar3D>(); var around = new List<Solid>();
        var ids = it.Ids.Count > 0 ? it.Ids : new HashSet<string> { it.ElementId };
        if (it.Kind is Columns or Walls or Cores or BasementWalls)
        {
            bars = Rebar3D(p, r, it.Kind, elementId, maxBars).Bars;
            ids = (it.Kind == Columns ? Analysis.Columns.Stacks(p, r).FirstOrDefault(x => x.Storeys.Any(t => t.Col.Id == elementId))?.Storeys.Select(t => t.Col.Id)
                                      : Analysis.Walls.Build(p, r, pools: false).Stacks.FirstOrDefault(x => x.Storeys.Any(t => t.Els.Any(e => e.Id == elementId)))?.Storeys.SelectMany(t => t.Els).Select(e => e.Id))
                  ?.ToHashSet() ?? ids;
        }
        else if (it.Kind == Beams)
        {
            var ln = Analysis.Beams.Lines(p).FirstOrDefault(l => l.Elements.Any(e => e.Id == elementId));
            if (ln is not null)
            {
                ids = ln.Elements.Select(e => e.Id).ToHashSet();
                AddSets(bars, ln.Elements.SelectMany(e => e.Rebar).Distinct(), r, maxBars);
            }
        }
        else if (RebarEditor.Parse(it.Ref)?.Kind == SlabDesign.Kind && SlabChecks.Find(p, PlanSheet.Floors(p, r), elementId) is { } at)
        {
            ids = at.Floor.Slabs.Where(s => s.Kind == at.Slab.Kind || SlabDesign.Designable(s.Kind)).Select(s => s.Id).ToHashSet();
            elementId = at.Slab.Id;
            var fd = SlabDesign.Run(p, r, null, fl => fl.Slabs.Any(s => s.Id == at.Slab.Id)).FirstOrDefault();
            if (fd is not null)
            {
                double cov = fd.Raft ? p.Info.CoverFoundation : p.Info.CoverSlab;
                foreach (var set in fd.Sets)
                    foreach (var b in set.Bars)
                    {
                        if (bars.Count >= maxBars) break;
                        // kuota e soletës nën mesin e shufrës
                        var mid = b.Mid;
                        var s = fd.Fl.Slabs.FirstOrDefault(x => Geo.Inside(x.Outer, mid)) ?? at.Slab;
                        double lay = (set.DirX ? 0.5 : 1.5) * set.Dia;
                        double z = set.Layer == SlabLayer.Bottom ? s.Z - s.H + cov + lay : s.Z - cov - lay;
                        P3 a = new(b.S.X, b.S.Y, z), e = new(b.E.X, b.E.Y, z);
                        var line = b.Pts; for (int i = 1; i < line.Count; i++) bars.Add(new Bar3D(new(line[i - 1].X, line[i - 1].Y, z), new(line[i].X, line[i].Y, z), set.Dia, set.Role != SlabSet.Mesh));
                        if (b.LegS != 0) bars.Add(new Bar3D(a, a + new P3(0, 0, b.LegS), set.Dia, set.Role != SlabSet.Mesh));
                        if (b.LegE != 0) bars.Add(new Bar3D(e, e + new P3(0, 0, b.LegE), set.Dia, set.Role != SlabSet.Mesh));
                    }
            }
        }
        else if (RebarEditor.Parse(it.Ref) is { } rf && Bars3D.Of(p, r, rf.Kind, elementId, rf.Level) is { } dz)
        {
            // themelet, pilotat, gropa, shkallët, rampa, pishina, travetat: shufrat nga projektimi i fletës
            bars = dz.Bars.Count > maxBars ? dz.Bars.Take(maxBars).ToList() : dz.Bars; ids = dz.Ids; around = dz.Around;
            if (!ids.Contains(elementId)) elementId = ids.First();
        }
        var solids = Solids.Of(p, r).Where(s => ids.Contains(s.E.Id)).SelectMany(s => s.Solid3D.Select(x => (x, s.E.Id == elementId))).ToList();
        solids.AddRange(around.Select(x => (x, false)));
        return (bars, solids);
    }

    static void AddSets(List<Bar3D> bars, IEnumerable<RebarSet> sets, Urim r, int max)
    {
        foreach (var x in sets)
        {
            if (x.Curve.Count < 2) continue;
            bool stir = x.Role != BarRole.Long;
            var cv = x.Shape == "C" && x.Curve.Count == 2
                ? Hoop.TiePath(x.Curve[0].XY, x.Curve[1].XY, 14, r.StirrupHook((int)x.Dia)).Select(q => new P3(q.X, q.Y, x.Curve[0].Z)).ToList() : x.Curve.ToList();
            for (int k = 0; k < Math.Max(1, x.Count) && bars.Count < max; k++)
            {
                var off = x.Offset(k);
                for (int i = 1; i < cv.Count; i++) bars.Add(new Bar3D(cv[i - 1] + off, cv[i] + off, x.Dia, stir));
            }
        }
    }
}
