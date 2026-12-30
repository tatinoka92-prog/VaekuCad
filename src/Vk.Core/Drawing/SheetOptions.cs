namespace Vk.Core.Drawing;

/// <summary>
/// Zgjedhja me dorë e fletës (VKKOLONA → Formati): një format për të gjitha fletët
/// ose për një markë të caktuar ("K1" → "A1V"). Null = automatik (A2 → A1V → A0V).
/// </summary>
public sealed partial class SheetOptions
{
    public string? Format { get; set; }
    /// <summary>Shkalla e prerjeve (10, 20, 25); null = automatike.</summary>
    public int? SectionScale { get; set; }
    /// <summary>Shkalla e pamjes (kolonat/muret 50, 75, 100); null = automatike (fleta më e vogël që e nxë).</summary>
    public int? ViewScale { get; set; }
    /// <summary>Shkalla e detajeve (nyjet e kolonës, arkitrat: 20, 25, 50); null = automatike (1:25, 1:50 kur nuk nxë).</summary>
    public int? DetailScale { get; set; }
    /// <summary>
    /// Formati për një element ("K1" → "A1V", "KAFAZI 1" → "A1V") ose për një lloj flete ("K-M" → "A1V"). Formati, shkallët
    /// <see cref="Format"/>, <see cref="ViewScale"/>, <see cref="SectionScale"/> pa markë vlejnë vetëm për kolonat (K-K).
    /// </summary>
    public Dictionary<string, string> PerMark { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Shkalla e pamjes për një element ose lloj flete (si <see cref="PerMark"/>).</summary>
    public Dictionary<string, int> ViewPerMark { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Shkalla e prerjeve për një element ose lloj flete (si <see cref="PerMark"/>).</summary>
    public Dictionary<string, int> SectionPerMark { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Shkalla e detajeve për një element ose lloj flete (si <see cref="PerMark"/>).</summary>
    public Dictionary<string, int> DetailPerMark { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Zhvendosjet me dorë të blloqeve në fletë (dritarja e komponentëve, ose Claude me move_block): çelësi i fletës
    /// (<see cref="Sheet.Key"/>: K1, MURI 1 …) → blloku (pamja, prerja1, tabela, nyja N1 …) → [dx, dy] në mm letre.
    /// </summary>
    public Dictionary<string, Dictionary<string, double[]>> Moves { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Blloqet e fshira me dorë nga fleta (dritarja: Delete): çelësi i fletës → emrat e blloqeve. Zbatohen edhe te Design;
    /// "↺ vendet e pluginit" i kthen.
    /// </summary>
    public Dictionary<string, List<string>> Hidden { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Ndarja me dorë e pamjes së traut në rreshta ("Prit" dhe "Bashko" te fleta): marka → vendet e prerjes (mm nga fillimi i traut, te
    /// akset). Listë bosh = i gjithë trau në një rresht; pa zë = sipas rregullit (<see cref="Rules.Urim.BeamRowSpans"/>).
    /// </summary>
    public Dictionary<string, List<double>> BeamCuts { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Prerjet me dorë të traut (pa dallim shkronjash të mëdha/të vogla); null = sipas rregullit.</summary>
    public List<double>? CutsFor(string mark) => BeamCuts.FirstOrDefault(kv => kv.Key.Equals(mark, StringComparison.OrdinalIgnoreCase)).Value;

    /// <summary>Vendos prerjet e traut; null e kthen te rregulli.</summary>
    public void SetCuts(string mark, IEnumerable<double>? cuts)
    {
        var k = BeamCuts.Keys.FirstOrDefault(x => x.Equals(mark, StringComparison.OrdinalIgnoreCase));
        if (k is not null) BeamCuts.Remove(k);
        if (cuts is not null) BeamCuts[mark] = cuts.ToList();
    }

    /// <summary>
    /// "Optimizo fletët": lloji i fletës ("K-K", "K-SP" …) → formati ku duhen futur të gjitha ("A3", "A2", "A1", "A0"); pa zë = si zgjedh
    /// programi. Fletët me zgjedhje të vetën (format, shkallë, blloqe të lëvizura) mbeten si janë (<see cref="SheetFit"/>).
    /// </summary>
    public Dictionary<string, string> Fit { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Përmbledhja e çdo lloji të optimizuar, kur kërkohet ("Shiko si dalin").</summary>
    [System.Text.Json.Serialization.JsonIgnore] public Action<FitReport>? OnFit { get; set; }

    /// <summary>Formati i kërkuar nuk ndërrohet kur nuk nxë: zvogëlohet shkalla (vetëm gjatë "Optimizo fletët").</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool MustFit { get; set; }
    /// <summary>Ndërtohen vetëm fletët e këtyre pronarëve (grupi i murit, kati i travetave); null = të gjitha. E respekton lloji që i ka fletët më vete.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public ISet<string>? Only { get; set; }
    /// <summary>Cilat fletë janë bashkuar në ndërtimin e plotë (çelësi i pjesës → i fletës së bashkuar): me <see cref="Only"/> bashkohen vetëm ato.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public IReadOnlyDictionary<string, string>? With { get; set; }
    /// <summary>Të njëjtat zgjedhje, vetëm për disa pronarë (dritarja e elementit).</summary>
    public SheetOptions Few(ISet<string>? only, IReadOnlyDictionary<string, string>? with) { var o = (SheetOptions)MemberwiseClone(); o.Only = only; o.With = with; o.OnFit = null; return o; }
    /// <summary>Vizatimet që nuk varen nga fleta (prerjet, pamjet), të njëjta te çdo provë e formatit.</summary>
    [System.Text.Json.Serialization.JsonIgnore] internal Dictionary<object, object>? Memo { get; set; }

    /// <summary>Formati i zgjedhur te "Optimizo fletët" për llojin; null = automatik.</summary>
    public string? FitFor(string kind) => kind.Equals("K-SP", StringComparison.OrdinalIgnoreCase) ? Plan?.Fit : PlanNotes.Holds(kind) ? (Raw ? null : Plan?.FitOf(kind)) : Fit.FirstOrDefault(kv => kv.Key.Equals(kind, StringComparison.OrdinalIgnoreCase)).Value is { } t && SheetFit.Targets.Contains(t.ToUpperInvariant()) ? t.ToUpperInvariant() : null;
    /// <summary>Vendos ose heq (null, "Auto") formatin e llojit.</summary>
    public void SetFit(string kind, string? target)
    {
        foreach (var k in Fit.Keys.Where(k => k.Equals(kind, StringComparison.OrdinalIgnoreCase)).ToList()) Fit.Remove(k);
        // fletët e dritares Plani i mbajnë zgjedhjet te shënimet e planit: dritarja tregon të njëjtin format dhe Ctrl+Z i kthen bashkë
        if (PlanNotes.Holds(kind))
        {
            var n = Plan?.Clone() ?? new PlanNotes(); n.SetFit(kind, target); if (Plan is not null || !n.Empty) Plan = n.Empty ? null : n; return;
        }
        if (target is not null && SheetFit.Targets.Contains(target.ToUpperInvariant())) Fit[kind] = target.ToUpperInvariant();
    }
    /// <summary>Zgjedhjet e ruajtura nga versionet e para, kur "Optimizo" i piketimit dhe gërmimit nuk ishte te shënimet e planit.</summary>
    public SheetOptions Moved() { foreach (var (k, v) in Fit.Where(x => PlanNotes.Holds(x.Key)).ToList()) SetFit(k, v); return this; }
    /// <summary>Zgjedhjet e skedarit (vk_fletet.json); pa skedar = bosh. Skedari i prishur jep gabim: aty janë edhe kuotat dhe shënimet e planit.</summary>
    public static SheetOptions Load(string? path)
    {
        if (path is null || !File.Exists(path)) return new(); var o = System.Text.Json.JsonSerializer.Deserialize<SheetOptions>(File.ReadAllText(path), VkJson.Options) ?? new();
        static Dictionary<string, T> D<T>(Dictionary<string, T>? d) => d is null ? new(StringComparer.OrdinalIgnoreCase) : d;
        o.PerMark = D(o.PerMark); o.ViewPerMark = D(o.ViewPerMark); o.SectionPerMark = D(o.SectionPerMark); o.DetailPerMark = D(o.DetailPerMark); o.Moves = D(o.Moves); o.Hidden = D(o.Hidden); o.BeamCuts = D(o.BeamCuts); o.Fit = D(o.Fit);
        o.Groups ??= new(); o.Details ??= new(); o.Pages ??= new(); return o.Moved();
    }
    /// <summary>Elementi ka format ose shkallë të zgjedhur me dorë.</summary>
    public bool Picked(string mark) => mark.Length > 0 && (PerMark.ContainsKey(mark) || ViewPerMark.ContainsKey(mark) || SectionPerMark.ContainsKey(mark) || DetailPerMark.ContainsKey(mark));
    /// <summary>Të njëjtat zgjedhje pa "Optimizo", pa zhvendosje dhe pa blloqe të fshira: fletët siç i vendos programi.</summary>
    public SheetOptions Bare() => new()
    {
        Format = Format, SectionScale = SectionScale, ViewScale = ViewScale, DetailScale = DetailScale, Plan = Plan, PerMark = new(PerMark, StringComparer.OrdinalIgnoreCase),
        ViewPerMark = new(ViewPerMark, StringComparer.OrdinalIgnoreCase), SectionPerMark = new(SectionPerMark, StringComparer.OrdinalIgnoreCase), DetailPerMark = new(DetailPerMark, StringComparer.OrdinalIgnoreCase),
        BeamCuts = BeamCuts.ToDictionary(kv => kv.Key, kv => kv.Value.ToList(), StringComparer.OrdinalIgnoreCase), Only = Only, With = With, Groups = Groups,
    };

    /// <summary>Të njëjtat zgjedhje (me zhvendosjet) pa "Optimizo".</summary>
    public SheetOptions NoFit()
    {
        var o = Bare(); if (o.Plan is { } n && (n.Fit is not null || n.Fits is not null)) { n = n.Clone(); n.Fit = null; n.Fits = null; o.Plan = n.Empty ? null : n; } foreach (var kv in Moves) o.Moves[kv.Key] = kv.Value; foreach (var kv in Hidden) o.Hidden[kv.Key] = kv.Value; o.Details = Details; o.Pages = Pages; o.Own = Own; return o;
    }

    /// <summary>Shënimet e planit të strukturave të ndryshuara me dorë: etiketat dhe kuotat e lëvizura, të zvogëluara ose të fikura.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public PlanNotes? Plan { get; set; }

    public static SheetOptions Auto { get; } = new();

    /// <summary>Blloqet e fshira të fletës (pa dallim shkronjash të mëdha/të vogla).</summary>
    public List<string>? HiddenFor(string sheetKey) =>
        Hidden.FirstOrDefault(kv => kv.Key.Equals(sheetKey, StringComparison.OrdinalIgnoreCase)).Value;

    /// <summary>Ka diçka të ndryshuar me dorë te fleta (zhvendosje, blloqe të fshira ose rreshta trarësh të prerë/bashkuar).</summary>
    public bool HasEdits(string sheetKey) => MovesFor(sheetKey) is { Count: > 0 } || HiddenFor(sheetKey) is { Count: > 0 };
    public bool HasEdits(Sheet s) => HasEdits(s.EditKey) || s.Rows.Any(r => CutsFor(r.Mark) is not null) || DetailsIn(s).Any(d => d.X is not null);

    /// <summary>Fsheh një bllok të fletës (ruhet te zgjedhjet).</summary>
    public void HideBlock(string sheetKey, string block)
    {
        var l = HiddenFor(sheetKey);
        if (l is null) Hidden[sheetKey] = l = new List<string>();
        if (!l.Contains(block, StringComparer.OrdinalIgnoreCase)) l.Add(block);
    }

    /// <summary>Fsheh bllokun te fleta e ndërtuar tashmë (dritarja, pa rindërtuar) dhe e ruan te zgjedhjet.</summary>
    public void HideBuilt(Sheet s, string block)
    {
        if (DetailAt(block) is { } own) RemoveDetail(own); else HideBlock(s.EditKey, block);
        s.Content.Items.RemoveAll(x => x.Blk is { } b && b.Equals(block, StringComparison.OrdinalIgnoreCase));
        s.Warnings.RemoveAll(w => w.StartsWith($"{MovedPrefix}{BlockName(block)}'", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Grupet e blloqeve (Ctrl+G) për çdo fletë: lëvizin dhe rreshtohen si një copë; vizatimin nuk e ndryshojnë.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, List<List<string>>>? Bound { get; set; }
    public IReadOnlyList<List<string>> BoundFor(string sheetKey) => Bound?.FirstOrDefault(kv => kv.Key.Equals(sheetKey, StringComparison.OrdinalIgnoreCase)).Value ?? new();
    public void SetBound(string sheetKey, IReadOnlyList<List<string>>? groups)
    {
        if (Bound?.Keys.FirstOrDefault(k => k.Equals(sheetKey, StringComparison.OrdinalIgnoreCase)) is { } old) Bound.Remove(old);
        if (groups is { Count: > 0 }) (Bound ??= new())[sheetKey] = groups.Select(g => g.ToList()).ToList(); else if (Bound is { Count: 0 }) Bound = null;
    }

    /// <summary>Zhvendosjet e fletës (pa dallim shkronjash të mëdha/të vogla).</summary>
    public Dictionary<string, double[]>? MovesFor(string sheetKey) =>
        Moves.FirstOrDefault(kv => kv.Key.Equals(sheetKey, StringComparison.OrdinalIgnoreCase)).Value;

    /// <summary>Shton zhvendosjen e një blloku (mbledhet me të mëparshmen); zhvendosja zero fshihet.</summary>
    public void MoveBlock(string sheetKey, string block, double dx, double dy)
    {
        var m = MovesFor(sheetKey);
        if (m is null) Moves[sheetKey] = m = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);
        var k = m.Keys.FirstOrDefault(x => x.Equals(block, StringComparison.OrdinalIgnoreCase)) ?? block;
        var old = m.TryGetValue(k, out var v) && v.Length == 2 ? v : new double[2];
        double x = Math.Round(old[0] + dx, 1), y = Math.Round(old[1] + dy, 1);
        if (Math.Abs(x) < 0.05 && Math.Abs(y) < 0.05) m.Remove(k); else m[k] = new[] { x, y };
        if (m.Count == 0) Moves.Remove(Moves.Keys.First(x0 => x0.Equals(sheetKey, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Gjendja e blloqeve të një flete (zhvendosjet dhe të fshirat), për "kthe mbrapsht" (Ctrl+Z).</summary>
    public sealed record Edits(string SheetKey, Dictionary<string, double[]>? Moves, List<string>? Hidden)
    {
        /// <summary>Prerjet e trarëve të fletës (null = sipas rregullit): prerja mund ta ndryshojë çelësin e fletës, prandaj ruhen me markë.</summary>
        public Dictionary<string, List<double>?> Cuts { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Grupet e blloqeve të fletës (Ctrl+G).</summary>
        public List<List<string>> Bound { get; init; } = new();
        /// <summary>Elementet e vendosura bashkë me dorë te lloji <see cref="Kind"/>; null = gjendja është e blloqeve të një flete.</summary>
        public List<SheetGroup>? Groups { get; init; }
        /// <summary>Detajet e bibliotekës te fletët e llojit <see cref="Kind"/>, dhe faqet K-D.</summary>
        public List<Vk.Core.Details.PlacedDetail>? Placed { get; init; }
        public List<Vk.Core.Details.DetailPage>? PagesWere { get; init; }
        public string Kind { get; init; } = "";
        /// <summary>Çelësi dhe elementet e fletës së cilës i përkasin detajet; null = të gjitha të llojit.</summary>
        public IReadOnlyList<string>? Mine { get; init; }
        /// <summary>Gjendja i përket fletës: i njëjti çelës, ose një tra i përbashkët.</summary>
        public bool Of(Sheet s) => Groups is not null || SheetKey.Length == 0 ? DetailKindOf(s).Equals(Kind, StringComparison.OrdinalIgnoreCase) : SheetKey.Equals(s.EditKey, StringComparison.OrdinalIgnoreCase) || s.Rows.Any(r => Cuts.ContainsKey(r.Mark));
    }

    /// <summary>Gjendja e plotë e fletës, me prerjet e trarëve të saj.</summary>
    public Edits Snapshot(Sheet s) => Snapshot(s.EditKey) with
    {
        Kind = DetailKindOf(s), Mine = DetailScope(s), Placed = SnapshotDetails(DetailKindOf(s), DetailScope(s)).Placed, PagesWere = SnapshotDetails(DetailKindOf(s)).PagesWere,
        Cuts = s.Rows.Select(r => r.Mark).Distinct().ToDictionary(m => m, m => CutsFor(m)?.ToList(), StringComparer.OrdinalIgnoreCase),
    };

    /// <summary>Kopja e gjendjes së tanishme të fletës.</summary>
    public Edits Snapshot(string sheetKey) => new(sheetKey,
        MovesFor(sheetKey) is { } m ? m.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray(), StringComparer.OrdinalIgnoreCase) : null,
        HiddenFor(sheetKey) is { } h ? new List<string>(h) : null) { Bound = BoundFor(sheetKey).Select(g => g.ToList()).ToList() };

    /// <summary>Kthen gjendjen e ruajtur me <see cref="Snapshot"/>.</summary>
    public void Restore(Edits e)
    {
        if (e.Placed is not null) RestoreDetails(e);
        if (e.Groups is not null) { RestoreGroups(e); return; }
        if (e.SheetKey.Length == 0) return;
        ClearMoves(e.SheetKey); SetBound(e.SheetKey, e.Bound);
        if (e.Moves is { Count: > 0 }) Moves[e.SheetKey] = e.Moves.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
        if (e.Hidden is { Count: > 0 }) Hidden[e.SheetKey] = new List<string>(e.Hidden);
        foreach (var kv in e.Cuts) SetCuts(kv.Key, kv.Value);
    }

    /// <summary>
    /// Pas prerjes ose bashkimit fleta mund të ketë çelës tjetër (një tra kaloi në fletën pasuese): zhvendosjet dhe blloqet e fshira të
    /// trarëve të tjerë barten te fleta e re. Kthen true kur u bart diçka (fleta duhet rindërtuar).
    /// </summary>
    public bool Carry(string oldKey, Sheet now, string cutMark)
    {
        if (oldKey.Equals(now.EditKey, StringComparison.OrdinalIgnoreCase) || HasEdits(now.EditKey)) return false;
        var own = now.Rows.Where(r => r.Mark.Equals(cutMark, StringComparison.OrdinalIgnoreCase)).Select(r => r.Block).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var has = now.Content.BlockBoxes().Keys.Where(k => !own.Contains(k)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool any = false;
        foreach (var kv in MovesFor(oldKey)?.ToList() ?? new()) if (has.Contains(kv.Key) && kv.Value is { Length: 2 } v) { MoveBlock(now.EditKey, kv.Key, v[0], v[1]); any = true; }
        foreach (var b in HiddenFor(oldKey)?.ToList() ?? new()) if (has.Contains(b)) { HideBlock(now.EditKey, b); any = true; }
        if (BoundFor(now.EditKey).Count == 0) SetBound(now.EditKey, BoundFor(oldKey).Select(g => g.Where(has.Contains).ToList()).Where(g => g.Count > 1).ToList());
        return any;
    }

    /// <summary>Kthen fletën si e rreshton programi: blloqet, dhe detajet e bibliotekës te vendi që gjen ai.</summary>
    public bool ClearMoves(Sheet s)
    {
        bool any = ClearMoves(s.EditKey); if (s.Page is not null) return Unfreeze(PageOf(s)) || any;
        foreach (var d in DetailsIn(s).Where(d => d.X is not null)) { d.X = d.Y = null; d.On = null; any = true; } return any;
    }
    /// <summary>Kthen blloqet e fletës në vendet e pluginit (edhe ato të fshira); false kur nuk kishte ndryshime.</summary>
    public bool ClearMoves(string sheetKey)
    {
        var k = Moves.Keys.FirstOrDefault(x => x.Equals(sheetKey, StringComparison.OrdinalIgnoreCase));
        var h = Hidden.Keys.FirstOrDefault(x => x.Equals(sheetKey, StringComparison.OrdinalIgnoreCase));
        bool a = k is not null && Moves.Remove(k), b = h is not null && Hidden.Remove(h);
        return a || b;
    }

    /// <summary>
    /// Zbaton zhvendosjet me dorë te fleta. Paralajmëron kur një bllok i zhvendosur del jashtë fushës së vizatimit ose
    /// mbivendoset me një bllok tjetër.
    /// </summary>
    public void Apply(Sheet s)
    {
        if (HiddenFor(s.EditKey) is { Count: > 0 } hid)
            s.Content.Items.RemoveAll(x => x.Blk is { } b && hid.Contains(b, StringComparer.OrdinalIgnoreCase));
        var m = MovesFor(s.EditKey);
        if (m is null || m.Count == 0) return;
        var d = new Dictionary<string, P2>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in m) if (kv.Value is { Length: 2 }) d[kv.Key] = new P2(kv.Value[0], kv.Value[1]);
        var items = s.Content.Items;
        for (int i = 0; i < items.Count; i++)
            if (items[i].Blk is { } b && d.TryGetValue(b, out var v)) items[i] = items[i].Move(v);
        Warn(s, d.Keys);
    }

    public const string MovedPrefix = "Blloku '";

    /// <summary>Emri i bllokut për përdoruesin, si në titullin e tij: prerja7 → "prerja 7-7", detaji2 → "detaji 2".</summary>
    public static string BlockName(string key)
    {
        // pamja e një rreshti trarësh: "tra-T3-1" → "trau T3", rreshti i dytë "trau T3 (2)"
        if (key.StartsWith("tra-", StringComparison.OrdinalIgnoreCase) && key.LastIndexOf('-') is > 4 and var last && int.TryParse(key[(last + 1)..], out int row)) return $"trau {key[4..last]}" + (row > 1 ? $" ({row})" : "");
        int i = key.Length;
        while (i > 0 && char.IsDigit(key[i - 1])) i--;
        if (i == 0 || i == key.Length || !char.IsLetter(key[i - 1]) || key.Contains(' ')) return key;
        string no = key[i..];
        return key[..i].Equals("prerja", StringComparison.OrdinalIgnoreCase) ? $"{key[..i]} {no}-{no}" : $"{key[..i]} {no}";
    }

    /// <summary>Paralajmërimet e blloqeve të zhvendosura: jashtë fushës së vizatimit ose mbi një bllok tjetër.</summary>
    void Warn(Sheet s, IEnumerable<string> moved)
    {
        string BlockName(string k) => DetailAt(k) is { } d ? string.IsNullOrWhiteSpace(d.Title) ? EntryOf(d.Detail)?.Name ?? d.Detail : d.Title : SheetOptions.BlockName(k);
        s.Warnings.RemoveAll(w => w.StartsWith(MovedPrefix, StringComparison.Ordinal));
        var boxes = s.Content.BlockBoxes();
        var a = s.Format.Area;
        foreach (var k in moved)
        {
            if (!boxes.TryGetValue(k, out var bb)) continue;
            if (bb.MinX < a.MinX - 0.5 || bb.MinY < a.MinY - 0.5 || bb.MaxX > a.MaxX + 0.5 || bb.MaxY > a.MaxY + 0.5)
                s.Warnings.Add($"{MovedPrefix}{BlockName(k)}' i zhvendosur me dorë del jashtë fushës së vizatimit.");
            var hit = boxes.Where(o => !o.Key.Equals(k, StringComparison.OrdinalIgnoreCase) && o.Value.Overlaps(bb, -0.5)).Select(o => o.Key).ToList();
            if (hit.Count > 0) s.Warnings.Add($"{MovedPrefix}{BlockName(k)}' i zhvendosur me dorë mbivendoset me: {string.Join(", ", hit.Select(BlockName))}.");
        }
    }

    /// <summary>
    /// Zhvendos një bllok të një flete të ndërtuar tashmë (dritarja, pa rindërtuar fletën) dhe e ruan te zgjedhjet;
    /// paralajmërimet rillogariten për të gjitha blloqet e zhvendosura të fletës.
    /// </summary>
    public void MoveBuilt(Sheet s, string block, double dx, double dy)
    {
        if (DetailAt(block) is { } own) MoveDetail(own, s, dx, dy); else MoveBlock(s.EditKey, block, dx, dy);
        var v = new P2(dx, dy);
        var items = s.Content.Items;
        for (int i = 0; i < items.Count; i++)
            if (items[i].Blk is { } b && b.Equals(block, StringComparison.OrdinalIgnoreCase)) items[i] = items[i].Move(v);
        WarnDetails(s, DetailsIn(s));
    }

    public SheetFormat? FormatFor(string mark) =>
        Parse(PerMark.TryGetValue(mark, out var f) ? f : Format);

    /// <summary>
    /// Zgjedhja me dorë për elementin: markat me radhë (p.sh. muri, pastaj kafazi), pastaj lloji i fletës ("K-M").
    /// Për kolonat (K-K) vlejnë edhe zgjedhjet pa markë.
    /// </summary>
    public SheetFormat? FormatFor(string sheet, params string[] marks)
    {
        foreach (var m in marks.Append(sheet)) if (m.Length > 0 && PerMark.TryGetValue(m, out var f)) return Parse(f);
        return sheet == "K-K" ? Parse(Format) : null;
    }
    public int? ViewFor(string sheet, params string[] marks) => Pick(ViewPerMark, sheet, marks) ?? (sheet == "K-K" ? ViewScale : null);
    public int? SectionFor(string sheet, params string[] marks) => Pick(SectionPerMark, sheet, marks) ?? (sheet == "K-K" ? SectionScale : null);
    public int? DetailFor(string sheet, params string[] marks) => Pick(DetailPerMark, sheet, marks) ?? (sheet == "K-K" ? DetailScale : null);

    /// <summary>
    /// Zgjedhja me dorë për një fletë të llojit <paramref name="sheet"/> (K-SH, K-TH …): markat me radhë, pastaj gjithë lloji.
    /// </summary>
    public SheetPick For(string sheet, params string[] marks) =>
        new(FormatFor(sheet, marks), ViewFor(sheet, marks), SectionFor(sheet, marks), DetailFor(sheet, marks));

    static int? Pick(Dictionary<string, int> d, string sheet, string[] marks)
    {
        foreach (var m in marks.Append(sheet)) if (m.Length > 0 && d.TryGetValue(m, out var v) && v > 0) return v;
        return null;
    }

    /// <summary>
    /// Vendos zgjedhjen për një markë ose lloj flete (bosh = të gjitha kolonat). "Auto" / 0 / null fshin zgjedhjen.
    /// Kthen gabimin kur formati ose shkalla nuk njihen.
    /// </summary>
    public string? Set(string? key, string? format, int? view, int? section, int? detail = null)
    {
        key = (key ?? "").Trim();
        if (format is not null)
        {
            var name = Names.FirstOrDefault(n => n.Equals(format.Trim(), StringComparison.OrdinalIgnoreCase));
            if (name is null && Parse(format) is null) return $"Format i panjohur: {format}. Të mundshmit: {string.Join(", ", Names)}.";
            name ??= Parse(format)!.Name;
            bool auto = name == "Auto";
            if (key.Length == 0) Format = auto ? null : name;
            else if (auto) PerMark.Remove(key); else PerMark[key] = name;
        }
        if (view is int v)
        {
            if (v != 0 && !AllViewScales.Contains(v)) return $"Shkalla e pamjes 1:{v} nuk lejohet (1:{string.Join(", 1:", AllViewScales)}).";
            if (key.Length == 0) ViewScale = v == 0 ? null : v;
            else if (v == 0) ViewPerMark.Remove(key); else ViewPerMark[key] = v;
        }
        if (section is int c)
        {
            if (c != 0 && !AllSectionScales.Contains(c)) return $"Shkalla e prerjeve 1:{c} nuk lejohet (1:{string.Join(", 1:", AllSectionScales)}).";
            if (key.Length == 0) SectionScale = c == 0 ? null : c;
            else if (c == 0) SectionPerMark.Remove(key); else SectionPerMark[key] = c;
        }
        if (detail is int dt)
        {
            if (dt != 0 && !DetailScales.Contains(dt)) return $"Shkalla e detajeve 1:{dt} nuk lejohet (1:{string.Join(", 1:", DetailScales)}).";
            if (key.Length == 0) DetailScale = dt == 0 ? null : dt;
            else if (dt == 0) DetailPerMark.Remove(key); else DetailPerMark[key] = dt;
        }
        return null;
    }

    /// <summary>A ka çelësi (marka, kafazi, lloji i fletës) format ose shkallë të zgjedhur me dorë; bosh = zgjedhjet e përgjithshme të kolonave.</summary>
    public bool Holds(string key) => key.Length == 0 ? (Format ?? "").Length > 0 || ViewScale is not null || SectionScale is not null || DetailScale is not null
        : PerMark.ContainsKey(key) || ViewPerMark.ContainsKey(key) || SectionPerMark.ContainsKey(key) || DetailPerMark.ContainsKey(key);

    /// <summary>Heq formatin dhe shkallët me dorë të çelësit: fleta zgjidhet vetë, më e vogla që e nxë. Lëvizjet e blloqeve mbeten.</summary>
    public void Free(string key) => Set(key, "Auto", 0, 0, 0);

    /// <summary>Shkallët e pranuara për të gjitha llojet e fletëve (dritarja tregon vetëm ato që i duhen llojit).</summary>
    public static readonly int[] AllViewScales = { 20, 25, 50, 75, 100, 150, 200 };
    public static readonly int[] AllSectionScales = { 10, 20, 25, 50 };
    /// <summary>Kolonat dhe muret.</summary>
    public static readonly int[] ViewScales = { 50, 75, 100 };
    public static readonly int[] SectionScales = { 10, 20, 25 };
    public static readonly int[] DetailScales = { 20, 25, 50 };

    public static SheetFormat? Parse(string? name) =>
        (name ?? "").Trim().ToUpperInvariant().Replace(" ", "").Replace("VERTIKAL", "V").Replace("HORIZONTAL", "H") switch
        {
            "A3" => Formats.A3,
            "A3V" => Formats.A3V,
            "A2" or "A2V" => Formats.A2,
            "A2H" => Formats.A2H,
            "A1" or "A1H" => Formats.A1,
            "A1V" => Formats.A1V,
            "A0" or "A0H" => Formats.A0,
            "A0V" => Formats.A0V,
            _ => null,
        };

    public static readonly string[] Names = { "Auto", "A3V", "A2", "A1V", "A0V", "A3", "A2H", "A1", "A0" };
}

/// <summary>
/// Formati dhe shkallët e zgjedhura me dorë për një fletë; null = si zgjedh programi. Pamja = vizatimi kryesor (prerja gjatësore
/// e shkallës, plani), Prerja = prerjet dhe detajet.
/// </summary>
public sealed record SheetPick(SheetFormat? Format = null, int? View = null, int? Section = null, int? Detail = null)
{
    public static readonly SheetPick Auto = new();
    public bool Any => Format is not null || View is not null || Section is not null || Detail is not null;
    public string Text => string.Join(", ", new[] { Format?.Name ?? "", View is int v ? $"1:{v}" : "", Section is int s ? $"1:{s}" : "" }.Where(x => x.Length > 0));
}
