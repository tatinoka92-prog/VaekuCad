using System.Text.RegularExpressions;

namespace Vk.Core.Drawing;

/// <summary>Një fletë në përmbledhjen e "Optimizo fletët": kodi, çelësi, formati, shkallët, sa e mbushur është dhe çfarë u bë me të.</summary>
/// <param name="How">Bosh = e paprekur; "bashkuar", "ndarë", "shkalla 1:50 → 1:75", "nuk nxë", "me dorë".</param>
public sealed record SheetBrief(string Code, string Key, string Format, string Scales, double Fill, string How);

/// <summary>Përmbledhja e "Optimizo fletët" për një lloj fletësh: si ishin dhe si dalin.</summary>
public sealed record FitReport(string Prefix, string Target, IReadOnlyList<SheetBrief> Before, IReadOnlyList<SheetBrief> After)
{
    /// <summary>Fletët e bashkuara: çelësi i secilës pjesë → çelësi i fletës ku ra.</summary>
    public IReadOnlyDictionary<string, string> With { get; init; } = new Dictionary<string, string>();
    static double Mean(IReadOnlyList<SheetBrief> l) => l.Count == 0 ? 0 : l.Average(x => x.Fill);
    public double FillBefore => Mean(Before);
    public double FillAfter => Mean(After);
    /// <summary>Fletët që nuk nxënë në formatin e zgjedhur dhe mbetën më të mëdha.</summary>
    public IReadOnlyList<SheetBrief> Misfit => After.Where(x => x.How == SheetFit.TooBig).ToList();
    public static string Formats_(IEnumerable<SheetBrief> l) => string.Join(", ", l.GroupBy(x => x.Format.Split(' ')[0]).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Count()}×{g.Key}"));
    /// <summary>"K-K: 21 fletë (11×A2, 10×A1) → 18 fletë (18×A2), mbushja 61% → 78%".</summary>
    public string Text => $"{Prefix}: {Before.Count} fletë ({Formats_(Before)}) → {After.Count} fletë ({Formats_(After)}), mbushja {FillBefore * 100:0}% → {FillAfter * 100:0}%";
}

/// <summary>
/// "Optimizo fletët në A3 / A2 / A1 / A0" për çdo lloj flete: fletët më të vogla se formati i zgjedhur bashkohen sa nxënë, më të mëdhatë
/// ndërtohen prapë në atë format (shkalla tjetër e lejuar), ose ndahen në disa fletë sipas blloqeve; ajo që nuk nxë as ashtu mbetet si
/// është dhe thuhet. Fletët e rregulluara me dorë (format, shkallë, blloqe të lëvizura) nuk preken. Hekuri nuk ndryshon.
/// </summary>
public static class SheetFit
{
    public static readonly string[] Targets = { "A3", "A2", "A1", "A0" };
    public const string TooBig = "nuk nxë", Joined = "bashkuar", Parted = "ndarë", ByHand = "me dorë";
    const double Gap = 10;

    /// <summary>A0 = 0 … A3 = 3 (sipas brinjës së gjatë).</summary>
    public static int Class(SheetFormat f) => Math.Max(f.W, f.H) switch { <= 421 => 3, <= 595 => 2, <= 842 => 1, _ => 0 };
    /// <summary>Formati i zgjedhur, vertikal ose horizontal.</summary>
    public static SheetFormat Of(string target, bool vertical) => target switch
    {
        "A3" => vertical ? Formats.A3V : Formats.A3, "A2" => vertical ? Formats.A2 : Formats.A2H, "A1" => vertical ? Formats.A1V : Formats.A1, _ => vertical ? Formats.A0V : Formats.A0,
    };
    /// <summary>Fletët që rrinë gjithmonë horizontale (Urimi: planet, soletat dhe trarët); kolonat dhe muret dalin në të dy drejtimet.</summary>
    static bool OnlyWide(string prefix) => prefix is "K-B" or "K-SP" or "K-S" or "K-KP" or "K-GR" or "K-PR" or "K-ST";

    /// <summary>Sa e mbushur është zona e vizatimit: pjesa e saj nën blloqet, planet dhe (kur nuk ka blloqe) vijat e shkrimet, në katrorë 1 × 1 cm.</summary>
    public static double Fill(Sheet s)
    {
        var a = s.Format.Area; int nx = (int)Math.Ceiling(a.W / 10), ny = (int)Math.Ceiling(a.H / 10); var on = new bool[nx, ny];
        void Mark(Box b)
        {
            if (b.IsEmpty) return;
            for (int i = Math.Max(0, (int)((b.MinX - a.MinX) / 10)); i < nx && a.MinX + i * 10 < b.MaxX; i++) for (int j = Math.Max(0, (int)((b.MinY - a.MinY) / 10)); j < ny && a.MinY + j * 10 < b.MaxY; j++) on[i, j] = true;
        }
        foreach (var b in s.Content.BlockBoxes().Values) Mark(b);
        foreach (var v in s.Plans) { var b = Box.Empty; for (int i = v.From; i < v.To && i < s.Content.Items.Count; i++) s.Content.Items[i].Extend(ref b); Mark(b); }
        if (s.Plans.Count == 0) foreach (var it in s.Content.Items) if (it.Blk is null) { var b = Box.Empty; it.Extend(ref b); Mark(b); }
        int n = 0; foreach (bool x in on) if (x) n++; return n / (double)(nx * ny);
    }

    /// <summary>Një pjesë e fletës së re: fleta burim me përmbajtjen e saj, nga cili ndërtim vjen dhe çfarë u bë.</summary>
    sealed record Part(Sheet S, List<Sheet> Src, string Unit, string How, bool Locked)
    {
        /// <summary>Kodi te ndërtimi i vet, para numrave të rinj.</summary>
        public string From { get; init; } = S.Code;
    }

    /// <summary>
    /// Fletët e llojit <paramref name="prefix"/> në formatin <paramref name="target"/>. <paramref name="build"/> i ndërton me zgjedhjet e
    /// dhëna, pa zhvendosjet; ato vihen në fund, sipas çelësave të fletëve të reja. <paramref name="kinds"/> = llojet ku vihet formati
    /// ("K-TH" dhe "K-S" te soletat). Pa format (null) fletët mbeten si i vendos programi, vetëm ato që Urimi i do bashkë
    /// (<see cref="SheetOptions.Groups"/>) bashkohen.
    /// </summary>
    public static List<Sheet> Run(string prefix, string? target, SheetOptions opt, List<string> log, Func<SheetOptions, List<Sheet>> build,
                                  Func<SheetOptions, List<Sheet>>? direct = null, params string[] kinds)
    {
        if (kinds.Length == 0) kinds = new[] { prefix };
        int cls = target is null ? 0 : target[1] - '0'; var memo = new Dictionary<object, object>(ReferenceEqualityComparer.Instance); SheetOptions Fresh() { var o = opt.Bare(); o.Memo = memo; o.Raw = true; return o; }
        var before = build(Fresh());
        // rregulli i fletës me formatin e zgjedhur, dhe fletët e zakonshme të ndara e të bashkuara: merren ato që dalin me më pak fletë
        var home = Bind(prefix, null, opt, before.Select(s => (s, new List<Part> { new(s, before, s.Key, "", true) }, "")).ToList(), target is null ? log : new());
        var was = (target is null ? before.Select(x => (Sheet: x, From: new List<Part>(), How: "")) : home).Select(x => Brief(x.Sheet, "")).ToList(); var made = home;
        if (target is not null)
        {
            var ways = (direct is null ? new[] { (before, build) } : new[] { (direct(Fresh()), direct), (before, build) }).Select(w => Arrange(prefix, target, cls, opt, Fresh, kinds, w.Item1, w.Item2)).ToList();
            made = Bind(prefix, target, opt, ways.OrderBy(w => Cost(w.SelectMany(x => x.From))).ThenBy(w => w.Count).First(), log);
        }
        Renumber(prefix, kinds, before, made);
        var res = made.Select(m => m.Sheet).ToList();
        if (target is not null) foreach (var s in res) if (!before.Contains(s)) s.EditKey = $"{s.Key} · {target}";   // vendosje tjetër: zhvendosjet e saj më vete
        foreach (var s in res) { opt.Apply(s); foreach (var w in s.Warnings) log.Add($"{s.Code}: {w}"); }
        if (before.Count > 0) opt.OnFit?.Invoke(new FitReport(prefix, target ?? "Auto", was, made.Select(m => Brief(m.Sheet, m.How)).ToList())
        {
            With = made.Where(m => m.From.Count > 1).SelectMany(m => m.From.Select(x => (Part: x.S.Key, m.Sheet.Key))).GroupBy(x => x.Part).ToDictionary(g => g.Key, g => g.First().Key),
        });
        log.Add($"{prefix}: fletët{(target is null ? "" : $" në {target}")}: {res.Count} ({string.Join(", ", res.GroupBy(s => s.Format.Name).Select(x => $"{x.Count()}×{x.Key}"))}).");
        return res;

        static SheetBrief Brief(Sheet s, string how) => BriefOf(s) with { How = how };
    }
    internal static SheetBrief BriefOf(Sheet s) => new(s.Code, s.Key, s.Format.Name, s.Scales, Fill(s), "");

    /// <summary>Fletët që nuk nxënë: ajo që del edhe jashtë kornizës së vet rëndon më shumë.</summary>
    static int Cost(IEnumerable<Part> l) => l.Sum(x => x.How != TooBig ? 0 : Clean(x.S) ? 1 : 3);

    static List<(Sheet Sheet, List<Part> From, string How)> Arrange(string prefix, string target, int cls, SheetOptions opt, Func<SheetOptions> fresh, string[] kinds, List<Sheet> nat, Func<SheetOptions, List<Sheet>> build)
    {
        bool wide = OnlyWide(prefix);
        // fletët e ndërtuara prapë me formatin e zgjedhur (dhe pamjen ose prerjet më të vogla): vetëm kur duhen, një herë secila
        var forced = new Dictionary<(bool? V, int View, int Sec, int Det, string Only), List<Sheet>>();
        bool alone = prefix is "K-M" or "K-ST";   // ndërtohet vetëm grupi që e kërkon
        List<Sheet> Forced(string owner, bool? v, int view = 0, int sec = 0, int det = 0)
        {
            if (!alone) owner = ""; if (forced.TryGetValue((v, view, sec, det, owner), out var l)) return l;
            var o = fresh(); o.MustFit = true; if (owner.Length > 0) o.Only = new HashSet<string> { owner };
            foreach (var k in kinds) { if (v is { } x) o.PerMark[k] = Of(target, x).Name; if (view > 0) o.ViewPerMark[k] = view; if (sec > 0) o.SectionPerMark[k] = sec; if (det > 0) o.DetailPerMark[k] = det; }
            return forced[(v, view, sec, det, owner)] = build(o);
        }
        bool Locked(Sheet s) => opt.HasEdits(s.Key) || s.Owners.Append(s.Key).Append(s.OptKey ?? "").Any(opt.Picked);
        // te muret njësia është grupi (prerjet dhe pamjet e tij ndajnë fletët); te të tjerat vetë fleta
        string Unit(Sheet s) => prefix == "K-M" && s.Owners.Count > 0 ? s.Owners[0] : s.Key;
        var parts = new List<Part>();
        for (int i = 0; i < nat.Count;)
        {
            string u = Unit(nat[i]); int j = i + 1; if (prefix == "K-M") while (j < nat.Count && Unit(nat[j]) == u) j++;
            var mine = nat.GetRange(i, j - i); i = j;
            if (mine.Any(Locked)) { parts.AddRange(mine.Select(s => new Part(s, nat, u, ByHand, true))); continue; }
            if (mine.All(s => Class(s.Format) >= cls && Clean(s))) { parts.AddRange(mine.Select(s => new Part(s, nat, u, "", false))); continue; }
            var tries = new List<List<Part>> { Fitted(mine, nat, u, target, cls, mine) };
            void Try(bool? v, int view = 0, int sec = 0, int det = 0)
            {
                var all = Forced(mine[0].Owners.FirstOrDefault() ?? "", v, view, sec, det); var f = all.Where(s => Unit(s) == u).ToList(); if (f.Count == 0) f = all.Where(s => s.Owners.Count > 0 && mine.Any(m => m.Owners.Contains(s.Owners[0]))).ToList();
                if (f.Count > 0 && f.All(Readable) && Whole(f, mine)) tries.Add(Fitted(f, all, u, target, cls, mine));
            }
            bool Left() => tries.All(l => Cost(l) > 0);
            if (prefix != "K-B") foreach (bool v in wide ? new[] { false } : new[] { mine[0].Format.Vertical, !mine[0].Format.Vertical }) Try(v);
            // kur pamja, prerja ose plani nuk nxë: një shkallë më e vogël (pamja, prerjet, plani i shkallës)
            var less = prefix switch
            {
                "K-K" or "K-B" => new[] { (75, 0, 0), (75, 25, 0) }, "K-M" => new[] { (75, 0, 0), (0, 50, 0), (75, 50, 0) },
                "K-SH" => new[] { (0, 0, 75), (0, 0, 100), (50, 25, 100) }, "K-ST" => new[] { (25, 0, 0), (50, 0, 0) }, "K-RA" or "K-PI" => new[] { (75, 0, 0), (100, 0, 0) }, _ => Array.Empty<(int, int, int)>(),
            };
            foreach (var (view, sec, det) in less) if (Left()) Try(null, view, sec, det);
            // sa më pak fletë që nuk nxënë, pastaj sa më pak fletë; shkalla e vet ka përparësi kur dalin po aq
            parts.AddRange(tries.OrderBy(Cost).ThenBy(l => l.Count).ThenBy(l => l.Count(x => x.How.StartsWith("shkalla", StringComparison.Ordinal))).First());
        }
        return Merge(parts, target, cls, (o, v) => Forced(o, v), wide, opt.With, Waiting(prefix, opt, parts.Select(x => x.S)));
    }

    /// <summary>Kolonat dhe muret nuk lexohen në 1:100: më mirë fleta ndahet.</summary>
    static bool Readable(Sheet s) => !(s.Code.StartsWith("K-K", StringComparison.Ordinal) || s.Code.StartsWith("K-M", StringComparison.Ordinal)) || !s.Scales.Contains("1:100");

    static readonly string[] Main = { "pamja", "prerja", "detaji", "nyja", "kryqezimi", "plani", "brinja", "tra-", "pilota", "arkitra", "armimi" };
    /// <summary>
    /// Sa pamje, prerje, detaje … ka në këto fletë. Disa fletë e lënë jashtë një detaj kur nuk nxë (me paralajmërim): vendosja me më pak
    /// se fletët e zakonshme nuk merret.
    /// </summary>
    internal static Dictionary<string, int> Count(IEnumerable<Sheet> l)
    {
        // te fletët e bashkuara emri i bllokut ka përpara elementin: "K9 prerja1", "TH4, TH5 plani TH4"
        static bool Is(string b, string m) => b.StartsWith(m, StringComparison.Ordinal) || b.Contains(" " + m, StringComparison.Ordinal);
        var res = new Dictionary<string, int>(); foreach (var b in l.SelectMany(s => s.Content.BlockBoxes().Keys)) if (Main.FirstOrDefault(m => Is(b, m)) is { } k) res[k] = res.GetValueOrDefault(k) + 1; return res;
    }
    static bool Whole(List<Sheet> now, List<Sheet> was) { var n = Count(now); return Count(was).All(kv => n.GetValueOrDefault(kv.Key) >= kv.Value); }

    /// <summary>Fleta nxë gjithë përmbajtjen e saj, pa paralajmërime.</summary>
    static bool Clean(Sheet s)
    {
        var a = s.Format.Area; var e = s.Content.Extents;
        return e.MinX >= a.MinX - 1 && e.MinY >= a.MinY - 1 && e.MaxX <= a.MaxX + 1 && e.MaxY <= a.MaxY + 1 && !s.Warnings.Any(Bad);
    }
    /// <summary>Paralajmërimi se diçka nuk nxë (jo ai që tregon shkallën e zgjedhur vetë).</summary>
    static bool Bad(string w) => w.Contains("nxë", StringComparison.Ordinal) && !w.Contains("u vizatua", StringComparison.Ordinal);

    /// <summary>Fletët e një njësie: ato që janë brenda formatit mbeten, më të mëdhatë ndahen sipas blloqeve.</summary>
    static List<Part> Fitted(List<Sheet> l, List<Sheet> src, string unit, string target, int cls, List<Sheet> before)
    {
        var res = new List<Part>();
        foreach (var s in l)
        {
            if (Class(s.Format) >= cls && Clean(s))
            {
                var was = before.FirstOrDefault(x => x.Key == s.Key); bool other = was is not null && !ReferenceEquals(was, s) && was.Scales != s.Scales;
                res.Add(new Part(s, src, unit, other ? $"shkalla {was!.Scales} → {s.Scales}" : "", false)); continue;
            }
            if (Split(s, target) is { } pages) res.AddRange(pages.Select(x => new Part(x, src, unit, pages.Count > 1 ? Parted : "", false) { From = s.Code })); else res.Add(new Part(s, src, unit, TooBig, false));
        }
        return res;
    }

    // ---------------------------------------------------------------------------------------------------------------- ndarja

    /// <summary>
    /// Fleta e madhe në disa fletë të formatit: blloqet me radhën e tyre, secili në fletën e parë ku ka vend; vendndodhja në cepin poshtë
    /// djathtas të së parës. Null kur një bllok (pamja, plani) nuk nxë vetëm në format.
    /// </summary>
    static List<Sheet>? Split(Sheet s, string target)
    {
        if (s.Plans.Count > 0) return null;
        var all = Named(Blocks(s.Content)); if (all.Count == 0) return null;
        (SheetFormat F, List<Free> Pages, List<(int Page, P2 At, Block B)> At)? best = null;
        var fmts = OnlyWide(s.Code[..s.Code.LastIndexOf('-')]) ? new[] { Of(target, false) } : new[] { Of(target, s.Format.Vertical), Of(target, !s.Format.Vertical) };
        foreach (var f in fmts)
        {
            if (!TitleBlock.NotesFit(f, s.Notes) && TitleBlock.NotesFit(s.Format, s.Notes)) continue;
            if (Pack(all, f) is { } pk && (best is null || pk.Pages.Count < best.Value.Pages.Count)) best = (f, pk.Pages, pk.At);
        }
        if (best is not { } bs) return null;
        int n = bs.Pages.Count; return Enumerable.Range(0, n).Select(k => Page(s, bs.F, bs.At.Where(x => x.Page == k).Select(x => (x.At, x.B)).ToList(), k, n)).ToList();
    }

    /// <summary>
    /// Blloqet në fletë të formatit, me radhën e tyre. Pamja (blloku i parë) hap fletën e parë; vendndodhja rri poshtë djathtas te fleta e parë ku
    /// ka vend. Null kur një bllok nuk nxë vetëm në format.
    /// </summary>
    static (List<Free> Pages, List<(int Page, P2 At, Block B)> At)? Pack(List<Block> all, SheetFormat f)
    {
        var a = f.Area; (List<Free> Pages, List<(int Page, P2 At, Block B)> At)? best = null; var l = all.OrderBy(x => Is(x.Name, "vendndodhja") ? 0 : 1).SelectMany(x => x.Box.H <= a.H + 0.5 ? new List<Block> { x } : CutTable(x, a.H) ?? new List<Block> { x }).ToList();
        foreach (bool after in new[] { false, true })
        {
            if (after && (l.Count < 3 || !Is(l[0].Name, "vendndodhja") || Is(l[1].Name, "vendndodhja") || best is { } b0 && b0.At.Any(x => x.Page == 0 && ReferenceEquals(x.B, l[1])))) break;
            var order = after ? l.Skip(1).Take(1).Concat(l.Take(1)).Concat(l.Skip(2)).ToList() : l;
            var pages = new List<Free> { new(a) }; var at = new List<(int Page, P2 At, Block B)>(); bool ok = true;
            foreach (var b in order)
            {
                double w = b.Box.W, h = b.Box.H; if (w > a.W + 0.5 || h > a.H + 0.5) { ok = false; break; }
                // vendndodhja: në cepin poshtë djathtas
                if (at.Count == 0 && Is(b.Name, "vendndodhja") || after && at.Count == 1) { var c = new P2(a.MaxX - w, a.MinY); if (at.Count > 0) pages.Add(new Free(a)); pages[^1].Take(c, w, h); at.Add((pages.Count - 1, c, b)); continue; }
                int k = 0; P2? q = null; for (; k < pages.Count && (q = pages[k].Find(w, h)) is null; k++) { }
                if (q is null) { pages.Add(new Free(a)); k = pages.Count - 1; q = pages[k].Find(w, h); }
                if (q is null) { ok = false; break; }
                pages[k].Take(q.Value, w, h); at.Add((k, q.Value, b));
            }
            if (ok && (best is null || pages.Count <= best.Value.Pages.Count)) best = (pages, at);
        }
        return best;
    }

    /// <summary>Fleta k nga n me këto blloqe, me titullin, shënimet dhe çelësin e fletës nga vijnë.</summary>
    static Sheet Page(Sheet s, SheetFormat f, List<(P2 At, Block B)> on, int k, int n)
    {
        var c = new Drawing(s.Content.Name) { Blocks = true };
        foreach (var (q, b) in on) foreach (var it in b.Items) { var m = it.Move(q - b.Box.Min); c.Items.Add(m.Blk is null || m.Blk == b.Name ? m : m with { Blk = b.Name }); }
        var sh = new Sheet { Code = s.Code, Format = f, Content = c, Scales = s.Scales, Title = s.Title + (n > 1 ? $" ({k + 1}/{n})" : ""), Key = k == 0 ? s.Key : $"{s.Key} ({k + 1})", OptKey = s.OptKey };
        sh.Owners.AddRange(s.Owners); sh.Notes.AddRange(s.Notes); if (k == 0) sh.Warnings.AddRange(s.Warnings.Where(w => !Bad(w)));
        foreach (var rw in s.Rows) if (on.FirstOrDefault(x => x.B.Name == rw.Block) is { B: not null } x) { var d = x.At - x.B.Box.Min; sh.Rows.Add(rw with { X0 = rw.X0 + d.X, Y0 = rw.Y0 + d.Y, Y1 = rw.Y1 + d.Y }); }
        return sh;
    }

    const string More = "(vazhdim)";
    static string Next(string title) => title.EndsWith(More, StringComparison.Ordinal) ? title : title + " " + More;
    const string Sum = "TABELA PËRMBLEDHËSE";
    /// <summary>
    /// Tabelat që mund të dalin larg fqinjes marrin titullin e plotë: "TABELA E HEKURIT – … (vazhdim)", dhe kur fleta mban disa elemente,
    /// "TABELA PËRMBLEDHËSE – T2" pas "ELEMENTI – T2 (3 copë)".
    /// </summary>
    static List<Block> Named(List<Block> l)
    {
        static Text? Top(Block b) => b.Items.OfType<Text>().MaxBy(x => x.At.Y);
        string? last = null; bool many = l.Count(b => Top(b)?.S == Sum) > 1;
        for (int i = 0; i < l.Count; i++)
        {
            if (Top(l[i]) is not { } t) continue; string? to = null;
            if (t.S == Sum) { if (many && last is not null && last.IndexOf(" – ", StringComparison.Ordinal) is > 0 and var d) to = Sum + last[d..].Split(" (")[0]; }
            else if (!Is(l[i].Name, "tabel")) continue;
            else if (t.S != More) last = t.S; else if (last is not null) to = Next(last);
            if (to is null) continue; int k = l[i].Items.IndexOf(t); l[i].Items[k] = t with { S = to }; var e = l[i].Box; l[i].Items[k].Extend(ref e); l[i] = l[i] with { Box = e };
        }
        return l;
    }

    sealed record Block(string Name, List<Prim> Items, Box Box);
    static bool Is(string name, string kind) => name.StartsWith(kind, StringComparison.OrdinalIgnoreCase);

    /// <summary>Blloqet e përmbajtjes me radhën e tyre; elementi pa bllok shkon me bllokun ku bie (ose më të afërtin).</summary>
    static List<Block> Blocks(Drawing d)
    {
        var bb = d.BlockBoxes(); var res = new List<Block>(); var no = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var it in d.Items)
        {
            var e = Box.Empty; it.Extend(ref e); string name = it.Blk ?? (bb.Count == 0 ? "" : bb.MinBy(b => Dist(b.Value, e.Center)).Key);
            if (!no.TryGetValue(name, out int i)) { no[name] = i = res.Count; res.Add(new Block(name, new(), Box.Empty)); }
            var x = res[i].Box; x.Add(e); res[i].Items.Add(it); res[i] = res[i] with { Box = x };
        }
        return res;
        static double Dist(Box b, P2 q) => new P2(Math.Max(0, Math.Max(b.MinX - q.X, q.X - b.MaxX)), Math.Max(0, Math.Max(b.MinY - q.Y, q.Y - b.MaxY))).Len;
    }

    /// <summary>
    /// Tabela më e lartë se fleta në disa copa me rreshta të plotë: secila me kokën e saj, titulli i të tjerave "(vazhdim)". Rreshtat gjenden nga
    /// vijat horizontale sa gjerësia e tabelës. Null kur blloku nuk është tabelë me rreshta.
    /// </summary>
    static List<Block>? CutTable(Block t, double maxH)
    {
        if (!t.Name.Contains("tabel", StringComparison.OrdinalIgnoreCase)) return null;
        const double e = 0.05; var hor = t.Items.OfType<Line>().Where(l => Math.Abs(l.A.Y - l.B.Y) < e).ToList(); if (hor.Count < 3) return null;
        double w = hor.Max(l => Math.Abs(l.A.X - l.B.X)); var ys = new List<double>();
        foreach (double y in hor.Where(l => Math.Abs(l.A.X - l.B.X) >= w - 0.5).Select(l => l.A.Y).Concat(t.Items.OfType<PLine>().Where(p => Wide(p)).SelectMany(p => new[] { p.Pts.Min(q => q.Y), p.Pts.Max(q => q.Y) })).OrderByDescending(y => y)) if (ys.Count == 0 || ys[^1] - y > 0.5) ys.Add(y);
        bool Wide(PLine p) => p.Closed && p.Pts.Count is 4 or 5 && p.Pts.Max(q => q.X) - p.Pts.Min(q => q.X) >= w - 0.5;
        int rows = ys.Count - 2; if (rows < 2 || (ys[0] - ys[^1]) < 0.6 * t.Box.H) return null;
        // koka: titulli mbi tabelë dhe rreshti i parë; pjesa poshtë vijës së fundit (shënime) shkon me copën e fundit
        double top = ys[0], head = ys[1], over = t.Box.MaxY - head, tail = ys[^1] - t.Box.MinY;
        var cuts = new List<int> { 1 }; double room = maxH - over - 0.5;
        int parts = Math.Max(2, (int)Math.Ceiling((head - ys[^1] + tail) / Math.Max(1, room)));
        for (; parts <= rows; parts++)
        {
            cuts = Enumerable.Range(0, parts + 1).Select(k => 1 + (int)Math.Round(k * (double)rows / parts)).ToList();
            if (Enumerable.Range(0, parts).All(k => ys[cuts[k]] - ys[cuts[k + 1]] + (k == parts - 1 ? tail : 0) <= room)) break;
        }
        if (parts > rows) return null;
        var res = new List<Block>();
        for (int k = 0; k < parts; k++)
        {
            double y1 = ys[cuts[k]], y0 = k == parts - 1 ? t.Box.MinY - 1 : ys[cuts[k + 1]], up = head - y1; bool named = false; string name = k == 0 ? t.Name : $"{t.Name} vazhdim" + (k > 1 ? $" {k}" : ""); var l = new List<Prim>();
            foreach (var it in t.Items)
            {
                var b = Box.Empty; it.Extend(ref b); double m = (b.MinY + b.MaxY) / 2;
                if (it is Line v && Math.Abs(v.A.X - v.B.X) < e && Crosses(b)) { if (Clip(b) is var (lo, hi) && hi - lo > e) l.Add(v with { A = new P2(v.A.X, hi), B = new P2(v.A.X, lo) }); continue; }
                if (it is PLine p && Wide(p) && Crosses(b)) { if (Clip(b) is var (lo, hi) && hi - lo > e) l.Add(p with { Pts = new List<P2> { new(b.MinX, lo), new(b.MaxX, lo), new(b.MaxX, hi), new(b.MinX, hi) } }); continue; }
                if (m >= head - e)
                {
                    if (k > 0 && m > top + e) { if (it is Text x && !named) { named = true; l.Add(x with { S = Next(x.S) }); } continue; }
                    l.Add(it);
                }
                else if (m <= y1 + e && m >= y0 - e && !(it is Line && m > y1 - e)) l.Add(it.Move(new P2(0, up)));
            }
            var nb = Box.Empty; for (int i = 0; i < l.Count; i++) { l[i] = l[i] with { Blk = name }; l[i].Extend(ref nb); }
            res.Add(new Block(name, l, nb));

            bool Crosses(Box b) => ys.Skip(1).Take(ys.Count - 2).Any(y => y < b.MaxY - 0.5 && y > b.MinY + 0.5) || b.MaxY >= top - e && b.MinY <= ys[^1] + e;
            // pjesa te koka dhe pjesa te rreshtat e kësaj cope, e ngritur nën kokë
            (double Lo, double Hi) Clip(Box b)
            {
                double lo = double.MaxValue, hi = double.MinValue; if (b.MaxY > head + e) { hi = b.MaxY; lo = Math.Max(b.MinY, head); }
                double q1 = Math.Min(b.MaxY, y1), q0 = Math.Max(b.MinY, y0); if (q1 - q0 > e) { hi = Math.Max(hi, q1 + up); lo = Math.Min(lo, q0 + up); }
                return (lo, hi);
            }
        }
        return res;
    }

    // ---------------------------------------------------------------------------------------------------------------- bashkimi

    sealed class Bin
    {
        public readonly List<Part> Parts = new();
        public readonly List<(SheetFormat F, Free Free, List<P2> At)> Open = new();
        public bool Shut;
    }

    /// <summary>Fletët e vogla (ose gjysmë bosh) në një fletë të formatit, me radhë: secila me vendosjen e vet, e pandarë.</summary>
    static List<(Sheet Sheet, List<Part> From, string How)> Merge(List<Part> parts, string target, int cls, Func<string, bool, List<Sheet>> forced, bool wide, IReadOnlyDictionary<string, string>? with, HashSet<Sheet> waiting)
    {
        var bins = new List<Bin>();
        foreach (var p in parts)
        {
            bool free = !p.Locked && p.How != TooBig && p.S.Plans.Count == 0 && !waiting.Contains(p.S); var e = p.S.Content.Extents;
            if (free && bins.FirstOrDefault(b => !b.Shut && Mates(b.Parts[0], p) && Clear(b.Parts, p) && Put(b, p, e)) is not null) continue;
            var n = new Bin { Shut = !free }; bins.Add(n);
            if (free) foreach (bool v in wide ? new[] { false } : new[] { p.S.Format.Vertical, !p.S.Format.Vertical }) n.Open.Add((Of(target, v), new Free(Of(target, v).Area), new List<P2>()));
            if (!free || !Put(n, p, e)) { n.Parts.Clear(); n.Parts.Add(p); n.Shut = true; }
        }
        return bins.Select(b => Close(b, cls, forced)).ToList();

        // copat e një flete të ndarë rrinë me njësinë e vet (jo një prerje e kafazit me gjysmën e një muri tjetër); muret e bazamentit
        // kanë gjithmonë fletën e tyre tip (Urimi)
        static string Unit(Part p) => p.S.Owners.FirstOrDefault() ?? p.S.Key; static bool Alone(Part p) => p.How == Parted || Unit(p) == Edit.Components.Basement;
        bool Mates(Part a, Part b) => (Unit(a) == Unit(b) || !Alone(a) && !Alone(b)) && Known(a, b);
        bool Known(Part a, Part b) => with is null || with.TryGetValue(a.S.Key, out var x) && with.TryGetValue(b.S.Key, out var y) && x == y;

        // dy "PRERJA 1-1" në një fletë: çdonjëra merr emrin e elementit të vet; kur emri nuk hyn, fletët nuk bashkohen (kolonat po: secila
        // ka titullin e madh dhe prerjet ngjitur me pamjen e vet, si te fleta e përbashkët e programit)
        static bool Clear(List<Part> on, Part p)
        {
            if (p.S.Code.StartsWith("K-K", StringComparison.Ordinal)) return true;
            var mine = Titles(p.S); foreach (var o in on) { var dup = Titles(o.S); dup.IntersectWith(mine); if (dup.Count > 0 && (!Label(p.S, dup, out _) || !Label(o.S, dup, out _))) return false; }
            return true;
        }
        static bool Put(Bin b, Part p, Box e)
        {
            var notes = b.Parts.Append(p).SelectMany(x => x.S.Notes).Distinct().ToList(); var ok = new List<(SheetFormat, Free, List<P2>)>();
            foreach (var (f, free, at) in b.Open)
                if (free.Find(e.W, e.H) is { } q && (TitleBlock.NotesFit(f, notes) || b.Parts.Count == 0)) { free.Take(q, e.W, e.H); at.Add(q); ok.Add((f, free, at)); }
            if (ok.Count == 0) return false;
            b.Open.Clear(); b.Open.AddRange(ok); b.Parts.Add(p); return true;
        }
    }

    static (Sheet, List<Part>, string) Close(Bin b, int cls, Func<string, bool, List<Sheet>> forced)
    {
        var p0 = b.Parts[0];
        if (b.Parts.Count == 1)
        {
            if (b.Shut || Class(p0.S.Format) == cls) return (p0.S, b.Parts, p0.How);
            // e vetmja në fletë: më mirë vendosja e programit për atë format sesa fleta e vogël në një cep
            if (p0.How.Length == 0 && forced(p0.S.Owners.FirstOrDefault() ?? "", p0.S.Format.Vertical).FirstOrDefault(s => s.Key == p0.S.Key) is { } own && Class(own.Format) == cls && Clean(own) && own.Scales == p0.S.Scales) return (own, b.Parts, "");
        }
        var (f, _, at) = b.Open[0]; var ex = b.Parts.Select(x => x.S.Content.Extents).ToList(); Tidy(ex, f.Area, at);
        var s = Compose(f, b.Parts.Select((x, i) => new Put(x, new P2(at[i].X - ex[i].MinX, at[i].Y - ex[i].MinY), null)).ToList()); if (ex.Count == 1) s.OptKey = p0.S.OptKey;
        return (s, b.Parts, ex.Count > 1 ? Joined : p0.How);
    }

    /// <summary>
    /// Rresht (ose kolonë) i rregullt kur nxë: e para majtas lart, e fundit deri te cepi, që vendndodhja e saj të rrijë në fund djathtas.
    /// </summary>
    static bool Tidy(List<Box> ex, Box a, List<P2> at)
    {
        int n = ex.Count; double sw = ex.Sum(x => x.W), sh = ex.Sum(x => x.H);
        if (sw + Gap * (n - 1) <= a.W && ex.Max(x => x.H) <= a.H)
        {
            double g = n > 1 ? (a.W - sw) / (n - 1) : 0, x = a.MinX;
            for (int i = 0; i < n; i++) { at[i] = new P2(x, i == n - 1 && n > 1 ? a.MinY : a.MaxY - ex[i].H); x += ex[i].W + g; }
            if (ex.Select(e => e.H).Max() - ex[^1].H > 30) at[^1] = new P2(at[^1].X, a.MaxY - ex[^1].H);
            return true;
        }
        if (sh + Gap * (n - 1) > a.H || ex.Max(x => x.W) > a.W) return false;
        double gy = n > 1 ? (a.H - sh) / (n - 1) : 0, y = a.MaxY; for (int i = 0; i < n; i++) { y -= ex[i].H; at[i] = new P2(a.MinX, y); y -= gy; }
        return true;
    }

    /// <summary>Një pjesë në vendin e saj: e gjitha me zhvendosjen <see cref="D"/>, ose çdo bllok me të vetën (<see cref="At"/>).</summary>
    sealed record Put(Part P, P2 D, Dictionary<string, P2>? At)
    {
        public P2 Of(string? blk) => At is not null && blk is not null && At.TryGetValue(blk, out var d) ? d : D;
    }

    /// <summary>Një fletë nga disa pjesë, secila në vendin e saj: emrat e blloqeve dhe titujt e përsëritur marrin emrin e elementit.</summary>
    static Sheet Compose(SheetFormat f, List<Put> put)
    {
        int n = put.Count; var c = new Drawing { Blocks = true }; var s = new Sheet { Format = f, Content = c };
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var twice = put.SelectMany(x => Titles(x.P.S)).GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        foreach (var x in put)
        {
            // dy fletë me të njëjtin emër (dy gropa "G1"): blloqet mbeten të ndara
            var q = x.P.S; string pre = q.Key; for (int m = 2; !names.Add(pre); m++) pre = $"{q.Key}#{m}"; string? Name(string? blk) => blk is null ? null : n == 1 ? blk : $"{pre} · {blk}";
            Label(q, twice, out var items); foreach (var it in items) c.Items.Add(it.Move(x.Of(it.Blk)) with { Blk = Name(it.Blk) });
            foreach (var rw in q.Rows) { var d = x.Of(rw.Block); s.Rows.Add(rw with { Block = Name(rw.Block)!, X0 = rw.X0 + d.X, Y0 = rw.Y0 + d.Y, Y1 = rw.Y1 + d.Y }); }
            foreach (var o in q.Owners) if (!s.Owners.Contains(o)) s.Owners.Add(o);
            foreach (var t in q.Notes) if (!s.Notes.Contains(t)) s.Notes.Add(t);
            foreach (var w in q.Warnings) if (!s.Warnings.Contains(w)) s.Warnings.Add(w);
        }
        if (n > 1) s.Atoms = put.SelectMany(x => SheetOptions.Atoms("", x.P.S)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        s.Key = string.Join(", ", put.Select(x => x.P.S.Key)); s.Title = Title(put.Select(x => x.P.S.Title).ToList());
        s.Scales = string.Join(", ", put.SelectMany(x => x.P.S.Scales.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)).Distinct().OrderByDescending(x => int.TryParse(x.Split(':')[^1], out int v) ? v : 0));
        return s;
    }

    // ---------------------------------------------------------------------------------------------------------------- "Nga fletë tjetër"

    /// <summary>I sjelluri pa vendndodhjen e vet kur fleta e ka tashmë atë të të njëjtit element ("VENDNDODHJA M1" dhe "VENDNDODHJA MURI M1").</summary>
    static Sheet Once(Sheet g, IEnumerable<Sheet> on)
    {
        static string Top(Block b) => (b.Items.OfType<Text>().Where(IsTitle).MaxBy(t => t.At.Y)?.S ?? "").Replace("MURI ", "", StringComparison.Ordinal);
        static List<Block> Keys(Sheet s) => Blocks(s.Content).Where(b => Is(b.Name, "vendndodhja")).ToList();
        if (g.Code.StartsWith("K-B", StringComparison.Ordinal)) return g;                      // te trarët çdo vendndodhje shënon trarët e vet
        var have = on.Where(s => s.Owners.Intersect(g.Owners, StringComparer.OrdinalIgnoreCase).Any()).SelectMany(Keys).Select(Top).Where(t => t.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var off = Keys(g).Where(b => have.Contains(Top(b))).Select(b => b.Name).ToHashSet(); if (off.Count > 0) g.Content.Items.RemoveAll(i => i.Blk is { } k && off.Contains(k)); return g;
    }

    static bool Has(string prefix, Sheet s, string key) => SheetOptions.Atoms(prefix, s).Contains(key, StringComparer.OrdinalIgnoreCase);

    /// <summary>Fleta me të tjerat në vendin e saj bosh, pa u rritur; null kur nuk nxënë.</summary>
    internal static Sheet? Into(Sheet host, IReadOnlyList<Sheet> guests)
    {
        var none = new List<Sheet>(); Part P(Sheet s) => new(s, none, s.Key, "", true); var on = new List<Put> { new(P(host), new P2(0, 0), null) };
        foreach (var g in guests) { if ((Whole(host.Format, on, P(g)) ?? Packed(host.Format, on, P(g), true) ?? Room(host.Format, on, P(g)) ?? Packed(host.Format, on, P(g))) is not { } n) return null; on = n; }
        return Compose(host.Format, on);
    }

    /// <summary>Fletët që do t'i bashkojë <see cref="Bind"/> (nuk janë ende në një fletë): "Optimizo" nuk i bashkon me të tjera.</summary>
    static HashSet<Sheet> Waiting(string prefix, SheetOptions opt, IEnumerable<Sheet> all)
    {
        var res = new HashSet<Sheet>(ReferenceEqualityComparer.Instance); var l = all.ToList();
        foreach (var g in opt.GroupsOf(prefix))
        {
            var mine = l.Where(s => g.Keys.Any(k => Has(prefix, s, k))).ToList();
            if (g.Keys.Any(k => !mine.Any(s => Has(prefix, s, k) && Has(prefix, s, g.Keys[0])))) res.UnionWith(mine);
        }
        return res;
    }

    /// <summary>
    /// Elementet që Urimi i do bashkë (<see cref="SheetOptions.Groups"/>) dhe që programi nuk i vuri vetë në një fletë: fleta e të parit mbetet si
    /// është, tjetri zë vendin bosh – i gjithë, ose bllok pas blloku; kur nuk ka vend, fleta rritet. Ndryshimet me dorë të secilës fletë vijnë me të.
    /// </summary>
    static List<(Sheet Sheet, List<Part> From, string How)> Bind(string prefix, string? target, SheetOptions opt, List<(Sheet Sheet, List<Part> From, string How)> made, List<string> log)
    {
        var orig = made.ToList(); var pages = new Dictionary<Sheet, (SheetFormat F, List<Put> On, List<Part> From)>(ReferenceEqualityComparer.Instance);
        foreach (var g in opt.GroupsOf(prefix))
        {
            string? first = g.Keys.FirstOrDefault(k => !g.IsCopy(k) && made.Any(m => Has(prefix, m.Sheet, k))); if (first is null) continue;
            var hosts = made.Where(m => Has(prefix, m.Sheet, first)).Select(m => m.Sheet).ToList();
            foreach (var k in g.Keys.Where(k => k != first))
            {
                if (hosts.Any(h => Has(prefix, h, k) || pages.TryGetValue(h, out var on0) && on0.On.Any(x => Has(prefix, x.P.S, k)))) continue;
                bool copy = g.IsCopy(k);
                foreach (var m in (copy ? orig : made).Where(m => Has(prefix, m.Sheet, k) && !hosts.Contains(m.Sheet)).ToList())
                {
                    if (m.Sheet.Plans.Count > 0) continue;
                    var guest = new Part(Own(m.Sheet), m.From[0].Src, m.From[0].Unit, ByHand, true) { From = m.From[0].From };
                    // fleta e parë e elementit ku ka vend; përndryshe ajo më bosh rritet
                    var on = hosts.Select(h => (H: h, P: pages.GetValueOrDefault(h))).Select(x => x.P.On is not null ? x : (x.H, P: (x.H.Format, new List<Put> { new(new Part(Own(x.H), made.First(q => ReferenceEquals(q.Sheet, x.H)).From[0].Src, x.H.Key, "", true), new P2(0, 0), null) }, made.First(q => ReferenceEquals(q.Sheet, x.H)).From))).ToList();
                    bool ok = false; Once(guest.S, on.SelectMany(x => x.P.Item2).Select(x => x.P.S));
                    foreach (var (h, p) in on) if (target is null || Class(p.Item1) <= target[1] - '0') if ((Whole(p.Item1, p.Item2, guest) ?? (Hand(p.Item2) ? null : Packed(p.Item1, p.Item2, guest, true)) ?? Room(p.Item1, p.Item2, guest)) is { } put) { Take(h, p.Item1, put, p.Item3); ok = true; break; }
                    // blloqet e të dyve, të vendosura nga e para (jo kur Urimi i ka lëvizur vetë)
                    if (!ok) foreach (var (h, p) in on) if ((target is null || Class(p.Item1) <= target[1] - '0') && !Hand(p.Item2) && Packed(p.Item1, p.Item2, guest) is { } put) { Take(h, p.Item1, put, p.Item3); ok = true; break; }
                    if (!ok)
                    {
                        var (h, p) = on.OrderBy(x => x.P.Item1.W * x.P.Item1.H * Fill(x.H)).First();
                        foreach (var f in Bigger(p.Item1)) if (Grown(f, p.Item2, guest, Hand(p.Item2)) is { } put) { Take(h, f, put, p.Item3); ok = true; break; }
                    }
                    if (!ok) log.Add($"{k} nuk nxë në fletën e {first}: mbeti te fleta e vet.");
                    void Take(Sheet h, SheetFormat f, List<Put> put, List<Part> from) { pages[h] = (f, put, copy ? from : from.Concat(m.From).ToList()); if (!copy) made.RemoveAll(q => ReferenceEquals(q.Sheet, m.Sheet)); }
                }
            }
        }
        for (int i = 0; i < made.Count; i++) if (pages.TryGetValue(made[i].Sheet, out var p)) made[i] = (Compose(p.F, p.On), p.From, ByHand);
        return made;

        bool Hand(List<Put> l) => l.Any(x => opt.HasEdits(x.P.S.EditKey));
        // kopje me zhvendosjet dhe fshirjet e veta: fleta e përbashkët mban pastaj ndryshimet e saj
        Sheet Own(Sheet s)
        {
            var c = new Sheet { Code = s.Code, Title = s.Title, Key = s.Key, OptKey = s.OptKey, Scales = s.Scales, Format = s.Format, Content = new Drawing(s.Content.Name) { Blocks = true } };
            c.EditKey = target is null || opt.HasEdits(s.Key) ? s.Key : $"{s.Key} · {target}";
            c.Content.Items.AddRange(s.Content.Items); c.Owners.AddRange(s.Owners); c.Rows.AddRange(s.Rows); c.Notes.AddRange(s.Notes); c.Warnings.AddRange(s.Warnings.Where(w => !Bad(w))); opt.Apply(c); c.Warnings.RemoveAll(Bad); return c;
        }
        IEnumerable<SheetFormat> Bigger(SheetFormat f)
        {
            int top = prefix == "K-B" ? 1 : 0, from = target is not null && Class(f) > target[1] - '0' ? target[1] - '0' : Class(f) - 1; bool v = f.Vertical;
            for (int c = from; c >= top; c--) { yield return Of(Targets[3 - c], v); if (!OnlyWide(prefix)) yield return Of(Targets[3 - c], !v); }
        }
    }

    static Free Rest(SheetFormat f, List<Put> on)
    {
        var fr = new Free(f.Area);
        foreach (var x in on) foreach (var b in Blocks(x.P.S.Content)) fr.Take(b.Box.Min + x.Of(b.Name), b.Box.W, b.Box.H);
        return fr;
    }
    static bool Notes(SheetFormat f, List<Put> on, Part q) => TitleBlock.NotesFit(f, on.Select(x => x.P).Append(q).SelectMany(x => x.S.Notes).Distinct().ToList());

    // vendi i lirë mes blloqeve: elementi i gjithë
    static List<Put>? Whole(SheetFormat f, List<Put> on, Part q)
    {
        var e = q.S.Content.Extents; return Notes(f, on, q) && Rest(f, on).Find(e.W, e.H) is { } at ? on.Append(new Put(q, at - e.Min, null)).ToList() : null;
    }
    // … ose bllok pas blloku kur prerjet e tij njihen nga titulli
    static List<Put>? Room(SheetFormat f, List<Put> on, Part q)
    {
        if (Whole(f, on, q) is { } one) return one; if (!Notes(f, on, q)) return null; var free = Rest(f, on);
        var bl = Blocks(q.S.Content); if (bl.Count < 2 || q.S.Content.Items.Any(i => i.Blk is null)) return null;
        foreach (var x in on) { var dup = Titles(x.P.S); dup.IntersectWith(Titles(q.S)); if (dup.Count > 0 && (!Label(q.S, dup, out _) || !Label(x.P.S, dup, out _))) return null; }
        var to = new Dictionary<string, P2>();
        foreach (var b in bl)
        {
            if (free.Find(b.Box.W, b.Box.H) is not { } p) return null;
            free.Take(p, b.Box.W, b.Box.H); to[b.Name] = p - b.Box.Min;
        }
        return on.Append(new Put(q, new P2(0, 0), to)).ToList();
    }
    // e njëjta fletë, por me blloqet e të gjithëve të radhitura prapë: pamjet, pastaj prerjet dhe tabelat; vendndodhja e së parës në cep.
    // neat: vetëm kur dalin në shtylla të rregullta (Columns)
    static List<Put>? Packed(SheetFormat f, List<Put> on, Part q, bool neat = false)
    {
        var all = on.Select(x => x.P).Append(q).ToList(); if (!Notes(f, on, q) || all.Any(x => x.S.Content.Items.Any(i => i.Blk is null))) return null;
        foreach (var x in on) { var dup = Titles(x.P.S); dup.IntersectWith(Titles(q.S)); if (dup.Count > 0 && (!Label(q.S, dup, out _) || !Label(x.P.S, dup, out _))) return null; }
        var of = new Dictionary<Block, (int I, string Name)>(ReferenceEqualityComparer.Instance); var l = new List<Block>();
        for (int i = 0; i < all.Count; i++) foreach (var b in Blocks(all[i].S.Content)) { var c = i == 0 ? b : b with { Name = "+" + b.Name }; of[c] = (i, b.Name); l.Add(c); }
        var to = all.Select(_ => new Dictionary<string, P2>()).ToList(); List<Put> Done() => all.Select((x, i) => new Put(x, new P2(0, 0), to[i])).ToList();
        if (neat) { if (Columns(l.Select(b => (of[b].I, b)).ToList(), f.Area) is not { } at) return null; foreach (var (p, b) in at) to[of[b].I][of[b].Name] = p - b.Box.Min; return Done(); }
        if (Pack(l.OrderBy(b => First(b.Name) ? 0 : 1).ToList(), f) is not { } pk || pk.Pages.Count != 1 || pk.At.Any(x => !of.ContainsKey(x.B))) return null;
        foreach (var (_, at, b) in pk.At) to[of[b].I][of[b].Name] = at - b.Box.Min;
        return Done();
    }
    static bool First(string n) => n.TrimStart('+') is var x && (Is(x, "tra-") || Is(x, "pamja") || Is(x, "plani"));

    /// <summary>
    /// Fleta me disa elemente në shtylla, si fletët e tjera të VAEKU-t: pamjet majtas njëra nën tjetrën, prerjet dhe detajet në mes (çdo element nis rresht
    /// të ri kur ka vend), tabelat djathtas, vendndodhja e të parit në cepin poshtë djathtas. Null kur nuk nxënë kështu.
    /// </summary>
    static List<(P2 At, Block B)>? Columns(List<(int I, Block B)> l, Box a)
    {
        static bool Table(string n) => n.TrimStart('+') is var x && (Is(x, "tabela") || Is(x, "tabele") || Is(x, "permbledhje"));
        static bool Key(string n) => Is(n.TrimStart('+'), "vendndodhja");
        var res = new List<(P2 At, Block B)>(); var key = l.FirstOrDefault(x => Key(x.B.Name)).B;
        // shtylla nga lart poshtë; e fundit i lë vend vendndodhjes
        List<(double W, List<Block> L)>? Stack(List<Block> b)
        {
            var r = new List<(double W, List<Block> L)>(); double h = 0;
            foreach (var x in b) { if (x.Box.H > a.H + 0.5) return null; if (r.Count == 0 || h + Gap + x.Box.H > a.H + 0.5) { r.Add((x.Box.W, new() { x })); h = x.Box.H; } else { r[^1].L.Add(x); r[^1] = (Math.Max(r[^1].W, x.Box.W), r[^1].L); h += Gap + x.Box.H; } }
            return r;
        }
        void Put(List<Block> b, double x) { double y = a.MaxY; foreach (var q in b) { y -= q.Box.H; res.Add((new P2(x, y), q)); y -= Gap; } }
        if (Stack(l.Where(x => First(x.B.Name)).Select(x => x.B).ToList()) is not { } views || Stack(l.Where(x => Table(x.B.Name)).Select(x => x.B).ToList()) is not { } tabs) return null;
        double x0 = a.MinX, x1 = a.MaxX; foreach (var (w, b) in views) { Put(b, x0); x0 += w + Gap; }
        // vendndodhja: nën shtyllën e fundit të tabelave, ose në cep para saj
        Box? corner = null; if (key is not null) { corner = new Box(a.MaxX - key.Box.W, a.MinY, a.MaxX, a.MinY + key.Box.H); res.Add((corner.Value.Min, key)); }
        for (int i = tabs.Count - 1; i >= 0; i--)
        {
            double h = tabs[i].L.Sum(x => x.Box.H + Gap); if (i == tabs.Count - 1 && corner is { } c && h + c.H > a.H + 0.5) x1 = c.MinX - Gap;
            Put(tabs[i].L, x1 - tabs[i].W); x1 -= tabs[i].W + Gap;
        }
        if (x1 < x0 - Gap - 0.5) return null;
        // mesi: rreshta nga e majta; një rresht që do binte mbi vendndodhjen ndalet para saj
        var mid = l.Where(x => !First(x.B.Name) && !Table(x.B.Name) && !ReferenceEquals(x.B, key)).OrderBy(x => Key(x.B.Name) ? 1 : 0).ToList();
        foreach (bool apart in new[] { true, false })
        {
            var at = new List<(P2 At, Block B)>(); double x = x0, y = a.MaxY, row = 0; int of = -1; bool ok = true;
            foreach (var (i, b) in mid)
            {
                double w = b.Box.W, h = b.Box.H; if (x > x0 && (apart && of != i && !Key(b.Name) || !Free(x, y))) { y -= row + Gap; x = x0; row = 0; }
                of = i; if (!Free(x, y) || y - h < a.MinY - 0.5) { ok = false; break; }
                at.Add((new P2(x, y - h), b)); x += w + Gap; row = Math.Max(row, h);
                bool Free(double px, double py) => px + w <= x1 + 0.5 && !(corner is { } c && px + w + Gap > c.MinX && py - h - Gap < c.MaxY);
            }
            if (ok) { res.AddRange(at); return res; }
        }
        return null;
    }

    // format më i madh: fletët në rresht ose në kolonë; përndryshe e para lart majtas dhe të tjerat në vendin bosh
    static List<Put>? Grown(SheetFormat f, List<Put> on, Part q, bool hand)
    {
        var all = on.Select(x => x.P).Append(q).ToList(); if (!TitleBlock.NotesFit(f, all.SelectMany(x => x.S.Notes).Distinct().ToList())) return null;
        var ex = all.Select(x => x.S.Content.Extents).ToList(); var at = ex.Select(x => x.Min).ToList();
        if (Tidy(ex, f.Area, at)) return all.Select((x, i) => new Put(x, at[i] - ex[i].Min, null)).ToList();
        if (!hand && Packed(f, on, q, true) is { } neat) return neat;
        if (ex[0].W > f.Area.W || ex[0].H > f.Area.H) return null;
        var res = new List<Put> { new(all[0], new P2(f.Area.MinX - ex[0].MinX, f.Area.MaxY - ex[0].MaxY), null) };
        foreach (var x in all.Skip(1)) { if (Room(f, res, x) is not { } n) return null; res = n; }
        return res;
    }

    /// <summary>Titujt e pamjeve në fletë ("PRERJA 1-1", "TABELA PËRMBLEDHËSE" …).</summary>
    static HashSet<string> Titles(Sheet s) => s.Content.Items.OfType<Text>().Where(IsTitle).Select(t => t.S).ToHashSet();
    static bool IsTitle(Text t) => t.Bold && t.Layer == Layers.Title && t.Rot == 0 && t.S.Length > 5;   // jo numrat e prerjeve ("1", "N1")

    /// <summary>
    /// Titujt e përsëritur marrin emrin e elementit: "PRERJA 5-5" → "PRERJA 5-5 – T65", me vijën dhe shkallën e tyre. False kur emri i një prerjeje
    /// a detaji nuk hyn pranë bllokut fqinj (të tjerët mbeten si janë).
    /// </summary>
    static bool Label(Sheet s, HashSet<string> twice, out List<Prim> items)
    {
    items = s.Content.Items.ToList(); if (twice.Count == 0) return true;
    string key = s.Code.StartsWith("K-B", StringComparison.Ordinal) && s.Owners.Count == 1 ? s.Owners[0] : s.Key; int cut = key.LastIndexOf(" (", StringComparison.Ordinal); if (cut > 0 && key.EndsWith(')') && int.TryParse(key[(cut + 2)..^1], out _)) key = key[..cut];
    if (key.IndexOf(" – prerj", StringComparison.OrdinalIgnoreCase) is > 0 and var pr) key = key[..pr];     // "PRERJA 7-7 – MURI M1", jo "… – MURI M1 – PRERJET 4-4 ÷ 8-8"
    var boxes = s.Content.BlockBoxes(); double end = s.Content.Extents.MaxX + 0.5; bool all = true;
    for (int i = 0; i < items.Count; i++)
    {
        if (items[i] is not Text t || !IsTitle(t) || !twice.Contains(t.S)) continue;
        var nt = t with { S = $"{t.S} – {key}" }; double x0 = t.At.X, w = t.Width, dw = nt.Width - w, right = x0 + nt.Width; var move = new List<(int, Prim)>();
        for (int j = 0; j < items.Count; j++)
        {
            if (items[j].Blk != t.Blk) continue;
            if (items[j] is Text x && j != i && Math.Abs(x.At.Y - t.At.Y) < 0.5 && x.At.X > x0 + w && x.At.X < x0 + w + 6) { move.Add((j, x with { At = x.At + new P2(dw, 0) })); right = Math.Max(right, x.At.X + dw + x.Width); }
            else if (items[j] is Line l && Math.Abs(l.A.X - x0) < 0.1 && Math.Abs(l.B.X - x0 - w) < 0.1 && l.A.Y < t.At.Y && l.A.Y > t.At.Y - 2 && Math.Abs(l.A.Y - l.B.Y) < 0.01) move.Add((j, l with { B = l.B + new P2(dw, 0) }));
        }
        double room = t.Blk is { } bk && boxes.TryGetValue(bk, out var bx) ? bx.MaxX + Gap - 2 : end;
        if (t.Ha != HA.Left || right > Math.Min(room, end)) { if (t.S.StartsWith("PRERJA", StringComparison.Ordinal) || t.S.StartsWith("DETAJI", StringComparison.Ordinal)) all = false; continue; }
        items[i] = nt; foreach (var (j, x) in move) items[j] = x;
    }
    return all;
    }

    /// <summary>"ARMIMI I KOLONËS K1 (…)" + "ARMIMI I KOLONËS K2 (…)" → "ARMIMI I KOLONËS K1 (…); K2 (…)": pjesa e parë e përbashkët një herë.</summary>
    static string Title(List<string> l)
    {
    l = l.Distinct().ToList(); if (l.Count == 1) return l[0];
    int n = 0; while (l.All(t => t.Length > n) && l.All(t => t[n] == l[0][n])) n++;
    int dash = l[0][..n].LastIndexOf(" – ", StringComparison.Ordinal); n = dash >= 4 ? dash + 3 : l[0][..n].LastIndexOf(' ') + 1; return n < 4 ? string.Join("; ", l) : l[0][..n] + string.Join("; ", l.Select(t => t[n..]));
    }

    // ---------------------------------------------------------------------------------------------------------------- numrat

    /// <summary>Numrat me radhë dhe referencat brenda fletëve ("shih K-TH-03", "K-TH-01÷02") te numrat e rinj.</summary>
    static void Renumber(string prefix, string[] kinds, List<Sheet> nat, List<(Sheet Sheet, List<Part> From, string How)> made)
    {
        static string Pre(string code) => code.LastIndexOf('-') is > 0 and var i ? code[..i] : code;
        static int No(string code) => int.TryParse(code[(code.LastIndexOf('-') + 1)..], out int v) ? v : 1;
        var next = nat.GroupBy(s => Pre(s.Code)).ToDictionary(g => g.Key, g => g.Min(s => No(s.Code)));
        // kodi i vjetër para se të vihen të rejat: (ndërtimi, kodi) → fleta e re
        var to = new Dictionary<(List<Sheet>, string), Sheet>(); var byKey = new Dictionary<string, Sheet>(StringComparer.OrdinalIgnoreCase); var byUnit = new Dictionary<string, Sheet>(StringComparer.OrdinalIgnoreCase);
        var srcs = made.SelectMany(m => m.From.Select(x => x.Src)).Distinct().ToList(); var codes = srcs.ToDictionary(l => l, l => l.Select(s => (s, s.Code)).ToList());
        foreach (var (sh, from, _) in made) foreach (var x in from) { to.TryAdd((x.Src, x.From), sh); byKey.TryAdd(x.S.Key, sh); byUnit.TryAdd(x.Unit, sh); }
        var fresh = new Dictionary<Sheet, string>();
        foreach (var (sh, from, _) in made) { string k = Pre(from[0].From); int v = next.GetValueOrDefault(k, 1); next[k] = v + 1; fresh[sh] = $"{k}-{v:00}"; }
        var maps = new Dictionary<List<Sheet>, Dictionary<string, string>>();
        foreach (var l in srcs)
        {
            var m = maps[l] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (s, code) in codes[l]) if ((to.GetValueOrDefault((l, code)) ?? byKey.GetValueOrDefault(s.Key) ?? (s.Owners.Count > 0 ? byUnit.GetValueOrDefault(s.Owners[0]) : null)) is { } t) m[code] = fresh[t];
        }
        foreach (var (sh, from, _) in made)
        {
            var m = maps[from[0].Src]; if (from.Skip(1).Any(x => x.Src != from[0].Src)) { m = new Dictionary<string, string>(m, StringComparer.OrdinalIgnoreCase); foreach (var x in from) if (maps[x.Src].TryGetValue(x.From, out var c)) m[x.From] = c; }
            sh.Code = fresh[sh]; if (m.All(kv => kv.Key == kv.Value)) continue;
            string Fix(string t) => t.Contains("K-", StringComparison.Ordinal) ? Refs.Replace(t, x => Ref(x, m)) : t;
            var it = sh.Content.Items; for (int i = 0; i < it.Count; i++) if (it[i] is Text t && Fix(t.S) is var n && n != t.S) it[i] = t with { S = n };
            for (int i = 0; i < sh.Notes.Count; i++) sh.Notes[i] = Fix(sh.Notes[i]); sh.Title = Fix(sh.Title);
        }
    }

    static readonly Regex Refs = new(@"\b(K-[A-Z]{1,2})-(\d{2,3})(?:÷(\d{2,3}))?", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    static string Ref(Match x, Dictionary<string, string> m)
    {
        string pre = x.Groups[1].Value, a = m.GetValueOrDefault($"{pre}-{x.Groups[2].Value}") ?? $"{pre}-{x.Groups[2].Value}"; if (!x.Groups[3].Success) return a;
        string b = m.GetValueOrDefault($"{pre}-{x.Groups[3].Value}") ?? $"{pre}-{x.Groups[3].Value}"; return a == b ? a : $"{a}÷{b[(b.LastIndexOf('-') + 1)..]}";
    }

    // ---------------------------------------------------------------------------------------------------------------- vendi i lirë

    /// <summary>Vendi i lirë i një flete si drejtkëndësha maksimalë; blloku vihet sa më lart, pastaj sa më majtas, me <see cref="Gap"/> nga të tjerët.</summary>
    internal sealed class Free
    {
        List<Box> _l;
        public Free(Box a) => _l = new List<Box> { new(a.MinX, a.MinY, a.MaxX + Gap, a.MaxY + Gap) };
        /// <summary>Cepi poshtë majtas i bllokut w × h; null kur nuk ka vend.</summary>
        public P2? Find(double w, double h)
        {
            Box? best = null;
            foreach (var b in _l) if (b.W >= w + Gap - 0.5 && b.H >= h + Gap - 0.5 && (best is not { } x || b.MaxY > x.MaxY + 0.5 || b.MaxY > x.MaxY - 0.5 && b.MinX < x.MinX)) best = b;
            return best is { } q ? new P2(q.MinX, q.MaxY - Gap - h) : null;
        }
        public Free Copy() { var f = new Free(new Box(0, 0, 1, 1)); f._l = _l.ToList(); return f; }
        /// <summary>A është i lirë pikërisht ky vend.</summary>
        public bool Has(P2 at, double w, double h) => _l.Any(b => b.MinX <= at.X + 0.01 && b.MinY <= at.Y + 0.01 && b.MaxX >= at.X + w + Gap - 0.5 && b.MaxY >= at.Y + h + Gap - 0.5);
        public void Take(P2 at, double w, double h)
        {
            var t = new Box(at.X, at.Y, at.X + w + Gap, at.Y + h + Gap); var l = new List<Box>();
            foreach (var b in _l)
            {
                if (t.MinX >= b.MaxX - 0.01 || t.MaxX <= b.MinX + 0.01 || t.MinY >= b.MaxY - 0.01 || t.MaxY <= b.MinY + 0.01) { l.Add(b); continue; }
                if (t.MinX - b.MinX > 20) l.Add(new Box(b.MinX, b.MinY, t.MinX, b.MaxY)); if (b.MaxX - t.MaxX > 20) l.Add(new Box(t.MaxX, b.MinY, b.MaxX, b.MaxY));
                if (t.MinY - b.MinY > 20) l.Add(new Box(b.MinX, b.MinY, b.MaxX, t.MinY)); if (b.MaxY - t.MaxY > 20) l.Add(new Box(b.MinX, t.MaxY, b.MaxX, b.MaxY));
            }
            // vetëm drejtkëndëshat që nuk janë brenda një tjetri (dy të njëjtë: mbetet i pari)
            bool In(int i, int j) => l[j].MinX <= l[i].MinX + 0.01 && l[j].MinY <= l[i].MinY + 0.01 && l[j].MaxX >= l[i].MaxX - 0.01 && l[j].MaxY >= l[i].MaxY - 0.01;
            _l = l.Where((_, i) => !Enumerable.Range(0, l.Count).Any(j => j != i && In(i, j) && (!In(j, i) || j < i))).ToList();
        }
    }
}
