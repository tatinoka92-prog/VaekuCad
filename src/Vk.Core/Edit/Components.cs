using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Një rresht i listës majtas në dritaren e komponentëve: kolona (tipi K1) ose muri.</summary>
/// <param name="Group">Grupi ku bën pjesë (KAFAZI 1); bosh për kolonat dhe muret e lirë.</param>
/// <param name="Ref">Shenja për redaktorin (<see cref="RebarEditor.Open"/>); bosh kur elementi nuk redaktohet.</param>
/// <param name="ElementId">Elementi përfaqësues: me të gjenden fletët edhe pasi ndryshon grupimi.</param>
/// <param name="SheetKey">Çelësi i zgjedhjeve me dorë (<see cref="SheetOptions"/>): marka e elementit.</param>
public sealed record ComponentItem(string Kind, string Mark, string Group, string Sub, string Ref, string ElementId, string SheetKey,
                                   Status? Status)
{
    public string Verdict => Status switch { Checks.Status.Ok => "KALON", Checks.Status.Fail => "NUK KALON", Checks.Status.NoRebar => "PA ARMIM", _ => "—" };
    /// <summary>Sa elemente ka tipi (K1 ×6).</summary>
    public int Copies { get; init; } = 1;
    /// <summary>Akset e kolonave të tipit (A/1, A/4 …).</summary>
    public IReadOnlyList<string> Axes { get; init; } = Array.Empty<string>();
    /// <summary>Seksionet nga poshtë lart: "40×60 → 40×50".</summary>
    public string Section { get; init; } = "";
    /// <summary>Armimi: "10Ø18 · Ø8/10/12.5/20".</summary>
    public string Bars { get; init; } = "";
    /// <summary>Katet: "THEMELI – KATI 6".</summary>
    public string Levels { get; init; } = "";
    public IReadOnlyList<string> Floors { get; init; } = Array.Empty<string>();
    /// <summary>Ka ndryshime me dorë (vk_manual.json).</summary>
    public bool Manual { get; init; }
    /// <summary>Kontrolli i parë që nuk kalon: "Hapi kritik 150 mm > 144 mm (KATI 2)".</summary>
    public string Reason { get; init; } = "";
    /// <summary>Të gjitha elementet që përfaqëson rreshti (kolonat e tipit në të gjitha katet, soleta e njëjtë në katet tip …).</summary>
    public IReadOnlySet<string> Ids { get; init; } = new HashSet<string>();
    /// <summary>Pronari i fletës për Design dhe eksportin (<see cref="Sheet.Owners"/>): marka, ose kati te soletat.</summary>
    public string Owner { get => owner ?? Mark; init => owner = value; }
    readonly string? owner;
    /// <summary>Lloji i fletës: "K-K", "K-S" …</summary>
    public string SheetType { get; init; } = "K-K";
    /// <summary>Dallon rreshtat e listës: paneli i armimit (dy tipe travetash mund të jenë në të njëjtën soletë), përndryshe elementi.</summary>
    public string RowKey => Ref.Length > 0 ? Ref : ElementId;
}

/// <summary>
/// Të dhënat e dritares së komponentëve (Urimi: "majtas lista, në mes fleta me pamjen dhe prerjet, djathtas paneli i
/// kontrollit; asgjë nuk shkon në CAD pa DESIGN"): lista e elementeve me gjendjen e kontrollit dhe fletët e një elementi,
/// të ndërtuara pikërisht si te VKKOLONA / VKMUR (me zgjedhjet e fletës dhe zhvendosjet me dorë).
/// </summary>
public static partial class Components
{
    public const string Columns = "kolonat", Walls = "muret";
    /// <summary>Skeda e planit të strukturave (dritare më vete).</summary>
    public const string Plan = "plani";
    /// <summary>Dritarja "Detajet": biblioteka dhe fletët K-D.</summary>
    public const string Details = "detajet";
    public static IEnumerable<string> Kinds => ComponentKinds.All.Select(k => k.Key);
    public const string Basement = "BAZAMENTI";

    public static string Title(string kind) => ComponentKinds.Get(kind).Title;
    /// <summary>Lloji i fletës për <see cref="SheetOptions"/> (i pari i skedës).</summary>
    public static string SheetType(string kind) => ComponentKinds.Get(kind).Types[0];

    /// <summary>Elementet e llojit, me radhën e fletëve.</summary>
    public static List<ComponentItem> List(VkProject p, Urim r, string kind, IReadOnlyList<ElementCheck>? checks = null)
    {
        PileDesign.Normalize(p);
        r = r.For(p.Info);
        var res = new List<ComponentItem>();
        if (kind == Columns)
        {
            var stacks = Analysis.Columns.Stacks(p, r);
            foreach (var g in Analysis.Columns.Group(stacks))
            {
                var ids = g.Members.SelectMany(m => m.Storeys).Select(s => s.Col.Id).ToHashSet();
                bool bars = g.Rep.Storeys.Any(s => s.Long.Count > 0);
                string secs = string.Join(", ", g.Rep.Storeys.Select(s => s.Sec.Label).Distinct());
                string where = GridRef.List(g.Members.Select(m => m.Where));
                string id = g.Rep.Storeys[0].Col.Id;
                var axes = g.Members.Select(m => m.Where).ToList();
                var st0 = g.Rep.Storeys[0];
                string lng = st0.Long.Count > 0 ? $"{st0.Main.Sum(x => x.Count)}Ø{st0.Long.Max(x => x.Dia):0}" : "";
                var sps = g.Rep.Storeys.SelectMany(t => t.Stirrups).Where(x => x.Spacing > 0).ToList();
                string stf = sps.Count > 0 ? $"Ø{sps.Max(x => x.Dia):0}/" + string.Join("/", sps.Select(x => Math.Round(x.Spacing / 5) * 0.5).Distinct().OrderBy(x => x).Select(x => Num.F(x, "0.#"))) : "";
                bool man = p.Manual.Columns.Any(c => axes.Contains(c.Target) || c.Locations.Any(axes.Contains));
                res.Add(new ComponentItem(kind, g.Mark, "", $"{secs} · {g.Count} copë · {where}", $"{ColumnDetailer.Kind}:{id}", id, g.Mark,
                                          bars ? Worst(checks, Cat.Column, ids) : Status.NoRebar)
                {
                    Copies = g.Count, Axes = axes,
                    Section = string.Join(" → ", g.Rep.Storeys.Select(t => ColumnPanel.Sec(t.Sec)).Distinct()),
                    Bars = string.Join(" · ", new[] { lng, stf }.Where(x => x.Length > 0)),
                    Levels = g.Rep.Storeys.Count == 1 ? st0.BaseName : $"{st0.BaseName} – {g.Rep.Storeys[^1].BaseName}",
                    Floors = g.Rep.Storeys.Select(t => t.BaseName).ToList(),
                    Manual = man, Reason = Reason(checks, Cat.Column, ids), Ids = ids,
                });
            }
            return res;
        }
        switch (kind)
        {
            case Beams: return BeamItems(p, checks);
            case Slabs: return SlabItems(p, r, checks);
            case Foundations: return FoundationItems(p, r, checks);
            case Stairs: return StairItems(p, r, checks);
            case Ramps: return RampItems(p, r, checks);
            case Pools: return PoolItems(p, r, checks);
        }
        var wr = Analysis.Walls.Build(p, r, pools: false);
        if (kind == BasementWalls) return BasementItems(p, wr, checks);
        foreach (var a in Order(wr).Where(a => (a.Kind == WallKind.Core) == (kind == Cores)))
            foreach (var s in a.Stacks.OrderBy(x => x.Mark, NaturalComparer.Instance))
            {
                var ids = s.Storeys.SelectMany(t => t.Els).Select(e => e.Id).ToHashSet();
                bool bars = s.Storeys.Any(t => t.Bars.Count > 0);
                string group = a.Together ? a.Mark : a.Stacks.Count > 1 ? a.Mark : "";
                string id = s.Storeys[0].El.Id;
                string sub = $"t={Num.Cm(s.Base.T)} · L={Num.F(s.Lw / 1000, "0.00")} m · {s.Storeys.Count} kate{(s.Where.Length > 0 ? " · " + s.Where : "")}";
                var vb = s.Storeys[0].Bars.Where(x => x.Role == BarRole.Long).ToList();
                res.Add(new ComponentItem(kind, s.Mark, group, sub, $"{WallDetailer.Kind}:{id}", id, s.Mark,
                                          bars ? Worst(checks, Cat.Wall, ids) : Status.NoRebar)
                {
                    Axes = s.Where.Length > 0 ? new[] { s.Where } : Array.Empty<string>(),
                    Section = $"t={Num.Cm(s.Base.T)} · L={Num.F(s.Lw / 1000, "0.00")} m",
                    Bars = vb.Count > 0 ? $"vertikale Ø{vb.Max(x => x.Dia):0}" : "",
                    Levels = s.Storeys.Count == 1 ? s.Storeys[0].BaseName : $"{s.Storeys[0].BaseName} – {s.Storeys[^1].BaseName}",
                    Floors = s.Storeys.Select(t => t.BaseName).ToList(),
                    Manual = WallHand(p, s), Reason = Reason(checks, Cat.Wall, ids),
                    Ids = ids, SheetType = "K-M",
                });
            }
        return res;
    }

    /// <summary>
    /// Muret e bazamentit: çdo mur ka rreshtin dhe panelin e vet, fleta është gjithmonë një – detaji tip me tabelat për të gjitha
    /// (Urimi: "gjithmonë të më dalë një fletë … dhe tabelat të dalin për gjithë muret e bazamentit").
    /// </summary>
    static List<ComponentItem> BasementItems(VkProject p, Analysis.Walls.Result wr, IReadOnlyList<ElementCheck>? checks)
    {
        var res = new List<ComponentItem>();
        foreach (var s in wr.Typical.OrderBy(x => x.Mark, NaturalComparer.Instance))
        {
            var ids = s.Storeys.SelectMany(t => t.Els).Select(e => e.Id).ToHashSet();
            string id = s.Storeys[0].El.Id;
            var vb = s.Storeys[0].Bars.Where(x => x.Role == BarRole.Long).ToList();
            res.Add(new ComponentItem(BasementWalls, s.Mark, "FLETA TIP E BAZAMENTIT", s.Where, $"{WallDetailer.Kind}:{id}", id, BasementKey,
                                      s.Storeys.Any(t => t.Bars.Count > 0) ? Worst(checks, Cat.Wall, ids) : Status.NoRebar)
            {
                Ids = ids, Owner = Basement, SheetType = "K-M", Axes = s.Where.Length > 0 ? new[] { s.Where } : Array.Empty<string>(),
                Section = $"t={Num.Cm(s.Base.T)} · L={Num.F(s.Lw / 1000, "0.00")} m",
                Bars = vb.Count > 0 ? "vertikale Ø" + string.Join("/", vb.Select(x => x.Dia).Distinct().OrderBy(x => x).Select(x => Num.F(x))) : "",
                Levels = string.Join(", ", s.Storeys.Select(t => t.BaseName).Distinct()), Floors = s.Storeys.Select(t => t.BaseName).Distinct().ToList(),
                Manual = WallHand(p, s), Reason = Reason(checks, Cat.Wall, ids),
            });
        }
        return res;
    }
    /// <summary>Muri ka vlera të panelit ose armim të vizatuar te "Armimi".</summary>
    static bool WallHand(VkProject p, WallStack s) { string key = WallDetailer.Key(s); return p.Manual.Get(WallDetailer.Kind, key).Count > 0 || p.Manual.Walls.Any(w => w.Key == key && !w.Empty); }
    /// <summary>Çelësi i fletës tip të bazamentit (titulli i saj).</summary>
    public const string BasementKey = "MURET E BAZAMENTIT – DETAJI TIP DHE TABELAT";

    /// <summary>
    /// Fletët e elementit (kolona: fleta e tipit; muri: fletët e grupit të tij – prerjet e kafazit dhe pamjet e mureve; bazamenti:
    /// fleta tip), me zgjedhjet me dorë. Te muret dhe shkallët numrat janë të përkohshëm deri sa të vijnë <paramref name="codes"/>
    /// (<see cref="Codes"/>); DESIGN dhe eksporti i numërojnë të gjitha me radhë.
    /// </summary>
    public static List<Sheet> Sheets(VkProject p, Urim r, string kind, string elementId, SheetOptions? opt, List<string> log, IReadOnlyDictionary<string, string>? codes = null)
    {
        PileDesign.Normalize(p);
        r = r.For(p.Info);
        opt ??= SheetOptions.Auto;
        var res = new List<Sheet>();
        if (kind == Columns)
        {
            var stacks = Analysis.Columns.Stacks(p, r);
            var groups = Analysis.Columns.Group(stacks).Where(g => g.Rep.Storeys.Any(s => s.Long.Count > 0)).ToList();
            int i = groups.FindIndex(g => g.Members.Any(m => m.Storeys.Any(s => s.Col.Id == elementId)));
            if (i < 0) { log.Add("Kolona nuk ka armim gjatësor – fleta nuk ndërtohet."); return res; }
            // "Optimizo fletët": fleta mund të mbajë edhe kolona të tjera
            if (opt.Arranged("K-K")) return Pipeline.ColumnSheets(p, r, log, 1, opt).Where(s => s.OwnedBy(new[] { groups[i].Mark })).ToList();
            res.AddRange(ColumnSheet.All(p, groups, stacks, r, 1, opt, groups[i].Mark));
            foreach (var sh in res) opt.Apply(sh, p, r);
            return res;
        }
        if (kind is not (Walls or Cores or BasementWalls)) return OtherSheets(p, r, kind, elementId, opt, log, codes);
        var wr = Analysis.Walls.Build(p, r, pools: false);
        var st = wr.Stacks.FirstOrDefault(s => s.Storeys.Any(t => t.Els.Any(e => e.Id == elementId)));
        if (st is null) { log.Add("Muri nuk u gjet."); return res; }
        int no = 1;
        string Next() => $"K-M-{no++:00}";
        void Code(Sheet x) { if (codes?.GetValueOrDefault(x.Key) is { } c) x.Code = c; }
        if (opt.Arranged("K-M"))
        {
            string own = wr.SheetOf(st) == WallKind.Basement ? Basement : wr.Assemblies.FirstOrDefault(x => x.Stacks.Contains(st))?.Mark ?? st.Mark;
            // vetëm grupi i murit dhe ata që ndajnë fletë me të (nga numërimi i plotë); numrat dhe bashkimet si te eksporti
            var all = codes as SheetCodes; var few = all?.Mates.GetValueOrDefault(own) ?? (opt.GroupsOf("K-M").Any() ? null : new HashSet<string> { own });   // pa numërimin e plotë nuk dihet cilat grupe ndajnë fletë
            foreach (var sh in Pipeline.WallSheets(p, r, log, 1, opt.Few(few, all?.With)).Where(s => s.OwnedBy(new[] { own }))) { Code(sh); res.Add(sh); }
            return res;
        }
        if (wr.SheetOf(st) == WallKind.Basement)
        {
            if (WallSheet.Basement(p, wr, r, Next(), opt) is { } b) { b.Owners.Add(Basement); opt.Apply(b, p, r); Code(b); res.Add(b); }
            return res;
        }
        var a = wr.Assemblies.FirstOrDefault(x => x.Stacks.Contains(st));
        if (a is null) return res;
        if (a.Stacks.All(s => s.Storeys.All(t => t.Bars.Count == 0))) { log.Add($"Muri {a.Mark}: pa armim."); return res; }
        foreach (var sh in WallSheet.Assembly(p, wr, a, r, Next, opt))
        {
            sh.Owners.Add(a.Mark); sh.Owners.AddRange(a.Stacks.Select(s => s.Mark));
            opt.Apply(sh, p, r); Code(sh); res.Add(sh);
        }
        return res;
    }

    /// <summary>Grupet e mureve me radhën e fletëve K-M (kafazet, pastaj muret sipas markës).</summary>
    static IEnumerable<WallAssembly> Order(Analysis.Walls.Result wr) =>
        wr.Assemblies.Where(a => a.Kind != WallKind.Basement)
                     .OrderBy(a => a.Kind == WallKind.Core ? 0 : 1).ThenBy(a => a.Mark, NaturalComparer.Instance);

    /// <summary>Kontrolli i parë që nuk kalon, me katin: "Hapi kritik 150 mm &gt; 144 mm (KATI 2)".</summary>
    static string Reason(IReadOnlyList<ElementCheck>? checks, Cat cat, HashSet<string> ids)
    {
        if (checks is null) return "";
        foreach (var c in checks.Where(c => c.Cat == cat && c.Ids.Any(ids.Contains)))
            if (c.Lines.FirstOrDefault(l => !l.Ok) is { } l)
                return $"{l.Name} {l.Value} {Broken(l.Limit)}".Trim() + (c.Level.Length > 0 ? $" ({c.Level})" : "");
        return "";
    }

    /// <summary>Kufiri i shkelur, siç lexohet: "304 mm &gt; 200 mm", jo "304 mm ≤ 200 mm".</summary>
    static string Broken(string limit) => limit.StartsWith('≤') ? ">" + limit[1..] : limit.StartsWith('≥') ? "<" + limit[1..] : limit;

    /// <summary>"Eksporto tabelën": lista e elementeve si CSV (; për Excel-in shqip/evropian).</summary>
    public static string Csv(IEnumerable<ComponentItem> items)
    {
        static string Q(string s) => s.Contains(';') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Marka;Grupi;Copë;Akset;Seksioni;Armimi;Katet;Gjendja;Me dorë;Arsyeja");
        foreach (var i in items)
            sb.AppendLine(string.Join(";", new[] { i.Mark, i.Group, i.Copies.ToString(), string.Join(" ", i.Axes), i.Section, i.Bars, i.Levels, i.Verdict,
                                                   i.Manual ? "po" : "", i.Reason }.Select(Q)));
        return sb.ToString();
    }

    /// <summary>Një shufër në 3D (pjesë e drejtë) dhe betoni i elementit (kontura globale, nga Z0 deri Z1).</summary>
    public sealed record Bar3D(P3 A, P3 B, double Dia, bool Stirrup);
    /// <summary>Betoni i një kati; Here = kati i elementit të hapur në panel (pamja 3D hapet mbi të).</summary>
    public sealed record Concrete3D(IReadOnlyList<P2> Outline, double Z0, double Z1, bool Here = false);

    /// <summary>
    /// Pamja 3D e elementit (skeda "3D"): shufrat e kolonës (gjithë lartësia) ose të murit me betonin përreth,
    /// nga armimi i vendosur (RebarSet.Curve + Dist × Count).
    /// </summary>
    public static (List<Bar3D> Bars, List<Concrete3D> Concrete) Rebar3D(VkProject p, Urim r, string kind, string elementId, int maxBars = 6000)
    {
        r = r.For(p.Info);
        var bars = new List<Bar3D>();
        var conc = new List<Concrete3D>();
        IEnumerable<RebarSet> sets;
        if (kind == Columns)
        {
            var s = Analysis.Columns.Stacks(p, r).FirstOrDefault(x => x.Storeys.Any(t => t.Col.Id == elementId));
            if (s is null) return (bars, conc);
            foreach (var t in s.Storeys)
                conc.Add(new Concrete3D(t.Sec.Outline.Select(q => s.Global(q.X, q.Y, t.Z0).XY).ToList(), t.Z0, t.Z1, t.Col.Id == elementId));
            sets = s.Storeys.SelectMany(t => t.Col.Rebar).Distinct();
        }
        else
        {
            var wr = Analysis.Walls.Build(p, r, pools: false);
            var st = wr.Stacks.FirstOrDefault(s => s.Storeys.Any(t => t.Els.Any(e => e.Id == elementId)));
            if (st is null) return (bars, conc);
            foreach (var t in st.Storeys)
            {
                P2 a = st.O + st.U * t.U0, b = st.O + st.U * t.U1, n = st.N * (t.T / 2), o = st.N * t.Off;
                conc.Add(new Concrete3D(new[] { a - n + o, b - n + o, b + n + o, a + n + o }, t.Z0, t.Z1, t.Els.Any(e => e.Id == elementId)));
            }
            sets = st.Storeys.SelectMany(t => t.Els).SelectMany(e => e.Rebar).Distinct();
        }
        foreach (var x in sets)
        {
            if (x.Curve.Count < 2) continue;
            bool stir = x.Role != BarRole.Long;
            int n = Math.Max(1, x.Count);
            // stafa e hapur C: edhe grepat
            var cv = x.Shape == "C" && x.Curve.Count == 2
                ? Hoop.TiePath(x.Curve[0].XY, x.Curve[1].XY, 14, r.StirrupHook((int)x.Dia)).Select(q => new P3(q.X, q.Y, x.Curve[0].Z)).ToList() : x.Curve.ToList();
            for (int k = 0; k < n && bars.Count < maxBars * 8; k++)
            {
                var off = x.Offset(k);
                for (int i = 1; i < cv.Count; i++) bars.Add(new Bar3D(cv[i - 1] + off, cv[i] + off, x.Dia, stir));
            }
        }
        return (bars, conc);
    }

    static Status? Worst(IReadOnlyList<ElementCheck>? checks, Cat cat, HashSet<string> ids)
    {
        if (checks is null) return null;
        var mine = checks.Where(c => c.Cat == cat && c.Ids.Any(ids.Contains)).ToList();
        if (mine.Count == 0) return null;
        if (mine.Any(c => c.Status == Status.Fail)) return Status.Fail;
        if (mine.Any(c => c.Status == Status.NoRebar)) return Status.NoRebar;
        return Status.Ok;
    }
}
