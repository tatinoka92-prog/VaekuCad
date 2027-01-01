using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Drawing;

/// <summary>
/// Fleta K-B e trarëve, e organizuar si Objekti D (K.30/K.31) me shabllonin VAEKU. Majtas pamjet 1:50 njëra nën tjetrën:
/// çdo rresht ≤ 2 hapësira (Urimi: "maksimumi 2 akse, pjesa tjetër poshtë"), me akset sipër e poshtë, kolonat e prera,
/// stafat si viza, nën tra zinxhiri i zonave dhe krehri me një dhëmb për çdo stafë "(nr) StØ8/10"; copat e sipërme dhe
/// të poshtme të nxjerra jashtë trarit shkallë-shkallë (çdo copë mbulon dy akse) me mbivendosjet e kuotuara. Në mes
/// prerjet 1:20 dhe SPECIFIKIMI I STAFAVE (skicat në shkallën e prerjeve), vendndodhja në fund. Djathtas tabela e hekurit
/// dhe përmbledhja për çdo tra. Disa trarë në një fletë kur nxënë pa e zmadhuar atë; trau që nuk nxë as në formatin më
/// të madh vazhdon në fletën tjetër.
/// </summary>
public static class BeamSheet
{
    public const int SecScale = 20;
    const double Gap = 8, RowP = 7.5, TH = 2.0, Leg = 3.0, RowGap = 3, BeamGap = 9, ColGap = 12;
    static readonly double StubUp = 400, StubDown = 500;
    /// <summary>Copa që kalon ndarjen e rreshtave me më pak se kaq (mm) në njërën anë vizatohet e tëra në rreshtin tjetër.</summary>
    const double Snap = 1000;

    sealed record Piece(int Nr, int N, double Dia, double A, double B, List<(double S, double Z)> Curve, string Part, double Len)
    {
        /// <summary>Forma e vërtetë për rreshtin e copave (trau i pjerrët / me thyerje): segmenti kryesor horizontal, s i shtrirë.</summary>
        public List<(double S, double Z)>? Row { get; init; }
    }
    internal sealed record CutAt(double S, BeamSpan Span, int No);

    /// <summary>
    /// Pjesë e linjës: rreshti i pamjes (n/m), ose pjesa e trarit në një fletë (e gjithë 1/1, ose n/m kur vazhdon në fletën tjetër).
    /// </summary>
    internal sealed record Seg(double S0, double S1, int No, int Of)
    {
        /// <summary>Rreshti i parë në fletën pasuese / i fundit para fletës tjetër (trau vazhdon në fletë tjetër).</summary>
        public bool SheetStart { get; init; }
        public bool SheetEnd { get; init; }
        public static Seg Whole(BeamLine ln) => new(ln.S0, ln.S1, 1, 1);
        public bool First => No == 1;
        public bool Last => No == Of;
        /// <summary>Kufijtë e prerjes së vizatimit (pjesa e parë/e fundit pa kufi në skajin e jashtëm).</summary>
        public double Lo => First ? double.NegativeInfinity : S0;
        public double Hi => Last ? double.PositiveInfinity : S1;
        public bool Has(double s) => s >= S0 - 0.5 && s <= S1 + 0.5;
        /// <summary>
        /// Pjesa e një kuote a–b që del në këtë rresht: e plotë kur përtej ndarjes mbetet pak (te rreshti ku ka mesin), përndryshe deri te aksi i
        /// ndarjes, dhe vazhdimi me shifrën e vet te rreshti tjetër.
        /// </summary>
        public (double A, double B)? Share(double a, double b)
        {
            const double small = 600; double c = (a + b) / 2; if (b <= Lo + 1 || a >= Hi - 1) return null; double In(double lo, double hi) => Math.Min(b, hi) - Math.Max(a, lo);
            foreach (var (cut, left) in new[] { (Lo, false), (Hi, true) })
            {
                if (double.IsInfinity(cut) || a >= cut - 1 || b <= cut + 1) continue; double here = left ? In(a, cut) : In(cut, b), there = b - a - here;
                if (here < small && (there >= small || (left ? c >= cut : c < cut))) return null; if (there >= small) { if (left) b = cut; else a = cut; }
            }
            return (a, b);
        }
        public bool HasSpan(BeamSpan sp) => sp.Mid > S0 && sp.Mid < S1;
        /// <summary>Copa ose stafa i përket pjesës ku bie mesi i saj.</summary>
        public bool Owns(double s) => (First || s >= S0) && (Last || s < S1);
    }

    // ================================================================== fletët

    /// <summary>Një tra (grup linjash) në fletë: rreshtat e pamjes dhe pjesa e linjës (e gjithë, ose pjesa n/m kur vazhdon në fletën tjetër).</summary>
    sealed record Item(BeamGroup G, List<Seg> Rows, Seg Part);

    /// <summary>
    /// Vizatimet e çdo trari, të mbajtura gjatë ndërtimit të fletëve: fleta mbushet duke provuar trarët një nga një, dhe pa këtë çdo provë
    /// i vizatonte nga e para edhe trarët që janë tashmë në fletë. Vizatimi varet nga trau, numri i prerjes së parë dhe shkallët.
    /// </summary>
    sealed class Memo
    {
        readonly Dictionary<BeamGroup, List<CutAt>> _cuts = new(ReferenceEqualityComparer.Instance);
        readonly Dictionary<(object It, int Off, int Es, int Ss), (List<Drawing> Rows, List<Drawing> Secs, int N)> _of = new();
        readonly Dictionary<(object It, int Ss), List<Sk>> _sk = new();
        readonly Dictionary<(object It, SheetFormat F), List<Drawing>> _tabs = new();

        public (List<Drawing> Rows, List<Drawing> Secs, int N) Of(VkProject p, Item it, int off, int es, int ss, Urim r)
        {
            if (_of.TryGetValue((it, off, es, ss), out var v)) return v;
            if (!_cuts.TryGetValue(it.G, out var cuts)) _cuts[it.G] = cuts = Cuts(p, it.G, r);
            // prerjet e kësaj pjese, numëruar në vazhdim të trarëve të mëparshëm të fletës
            var nos = cuts.Where(c => it.Part.HasSpan(c.Span)).Select(c => c.No).Distinct().OrderBy(x => x).ToList();
            int CutNo(int no) => off + nos.IndexOf(no) + 1;
            string title = $"ARMIMI I TRAUT {it.G.Mark}{Place(p, it.G)}" + (it.Part.Of > 1 ? $" – PJESA {it.Part.No}/{it.Part.Of}" : "");
            var rows = it.Rows.Select((s, k) => Elevation(p, it.G, s, es, r, CutNo, k == 0 ? title : null, cuts)).ToList();
            return _of[(it, off, es, ss)] = (rows, Sections(p, it.G, it.Part, r, CutNo, ss, cuts), nos.Count);
        }

        public List<Sk> Sketches(Item it, int ss, Urim r) => _sk.TryGetValue((it, ss), out var v) ? v : _sk[(it, ss)] = StirrupSketches(it.G, it.Part, r, ss);

        public List<Drawing> Tables(Item it, SheetFormat f) => _tabs.TryGetValue((it, f), out var v) ? v : _tabs[(it, f)] = BeamSheet.Tables(it.G, it.Part, f);
    }

    /// <summary>
    /// Fletët e të gjitha grupeve të trarëve (Urimi, si Objekti D K.30/K.31): pamjet majtas, rresht pas rreshti
    /// (≤ <see cref="Urim.BeamRowSpans"/> hapësira për rresht, pjesa tjetër poshtë); prerjet dhe specifikimi i stafave në mes;
    /// tabelat djathtas; vendndodhja në fund. Trau i parë i fletës zgjedh formatin më të vogël horizontal ku nxë; trarët pasues
    /// shtohen në të njëjtën fletë sa kohë nxënë pa e zmadhuar atë. Trau që nuk nxë as në formatin më të madh
    /// (<see cref="Urim.BeamSheetMax"/>) vazhdon në fletën tjetër, i ndarë te një aks.
    /// </summary>
    public static List<Sheet> All(VkProject p, Urim r, Func<string> nextCode, List<string> log, SheetOptions? opt = null, ICollection<string>? only = null)
    {
        r = r.For(p.Info);
        var lines = Beams.Lines(p);
        var groups = Beams.Group(lines).Where(g => g.Rep.Rebar.Any(x => !BeamPart.IsStirrup(x.Part)) && (only is null || only.Contains(g.Mark))).ToList();
        opt ??= SheetOptions.Auto;
        const string plantedNote = "Kolonat / muret mbi tra: ankerat zbresin deri te hekuri poshtë i traut, me këmbë brenda stafave (lbd); nën to stafa të dendura " +
                                   "në gjatësinë e tyre + 2h nga secila anë dhe pa mbivendosje të shufrave kryesore (EC2 8.4; EC8 5.4.3.1.2(2); EC8 4.2.3.3 parregullsi në lartësi).";
        var fmts = Formats.HOR.Where(f => f.W <= MaxFormat(r).W + 1 && f.W >= Math.Min(MinFormat(r).W, MaxFormat(r).W) - 1).ToArray();
        var sheets = new List<Sheet>(); var memo = new Memo();
        void Add(Sheet sh, IEnumerable<Item> its, bool split = false)
        {
            sh.Code = nextCode();
            sh.Notes.AddRange(Notes(p, r, its.Select(it => it.G)));
            // vetëm në fletët ku ka tra që mban kolonë / mur
            if (its.Any(it => it.G.Lines.Any(l => l.Planted.Count > 0))) sh.Notes.Add(plantedNote);
            if (Camber(p, its, r) is { } up) sh.Notes.Add(up);
            if (split) sh.Notes.Add("Trau vazhdon në fletën tjetër; copat që kalojnë ndarjen numërohen në tabelën e pjesës ku bie mesi i tyre.");
            sh.Owners.AddRange(its.Select(it => it.G.Mark).Distinct());
            sh.Key = string.Join(", ", sh.Owners) + (its.First().Part.Of > 1 ? $" – {its.First().Part.No}" : "");
            opt.Apply(sh, p, r);
            sheets.Add(sh);
            foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
        }
        var items = groups.Select(g => new Item(g, Rows(g.Rep, r.BeamRowSpans, opt.CutsFor(g.Mark)), Seg.Whole(g.Rep))).ToList();
        // "Nga fletë tjetër": trarët që Urimi i do bashkë dalin te fleta e të parit; kur nuk nxënë ashtu (trau i gjatë me disa fletë), secili
        // ndërtohet vetë dhe fletët bashkohen pastaj (SheetFit)
        var bound = new Dictionary<Item, (List<Item> On, Sheet S)>(ReferenceEqualityComparer.Instance);
        var away = new HashSet<Item>(ReferenceEqualityComparer.Instance); var solo = new HashSet<Item>(ReferenceEqualityComparer.Instance);
        foreach (var g in opt.GroupsOf("K-B"))
        {
            var set = new List<Item>(); var own = new List<Item>();
            foreach (var k in g.Keys)
            {
                bool copy = g.IsCopy(k); if (items.Find(x => x.G.Mark.Equals(k, StringComparison.OrdinalIgnoreCase)) is not { } it || set.Count == 0 && copy || !copy && (away.Contains(it) || solo.Contains(it) || bound.ContainsKey(it))) continue;
                set.Add(it); if (!copy) own.Add(it);
            }
            if (set.Count < 2) continue;
            var hp = opt.For("K-B", set[0].G.Mark); var gs = Make(p, lines, set, r, hp.Format is { } hf ? new[] { hf } : fmts, memo, hp.Any ? hp : null);
            // fleta mbetet sa ishte kur tjetri zë vendin bosh të saj; përndryshe vendosja e programit në formatin më të madh
            if (!hp.Any)
            {
                var alone = set.Select(it => Make(p, lines, new List<Item> { it }, r, fmts, memo)).ToList();
                if (alone.All(x => x.Warnings.Count == 0) && (gs.Warnings.Count > 0 || SheetFit.Class(gs.Format) < SheetFit.Class(alone[0].Format)))
                {
                    for (int k = 0; k < set.Count; k++) alone[k].Key = set[k].G.Mark;
                    if (SheetFit.Into(alone[0], alone.Skip(1).ToList()) is { } into) gs = into;
                }
            }
            if (gs.Warnings.Count > 0) { solo.UnionWith(own); continue; }
            bound[set[0]] = (set, gs); away.UnionWith(own.Skip(1));
        }
        // formati që i duhet traut vetëm: ai që do fletë më të madhe se kjo as nuk provohet
        var need = new Dictionary<Item, double>(ReferenceEqualityComparer.Instance);
        double Wide(Item it) => need.TryGetValue(it, out var w) ? w : need[it] = Make(p, lines, new() { it }, r, fmts, memo).Format.W;
        // fleta mbushet: trarët pasues sa kohë nxënë; pastaj të tjerët e të njëjtit kat, në fund të kateve të tjera
        Sheet Fill(Sheet sh, List<Item> on, int i)
        {
            string lv = LevelKey(items[i].G);
            var tried = new HashSet<Item>(ReferenceEqualityComparer.Instance);
            foreach (int pass in new[] { 0, 1, 2 })
            {
                int miss = 0;
                for (int j = i + 1; j < items.Count && miss < (pass == 0 ? 1 : pass == 1 ? 6 : 16); j++)
                {
                    var it = items[j];
                    if (on.Contains(it) || tried.Contains(it) || away.Contains(it) || solo.Contains(it) || bound.ContainsKey(it) || opt.For("K-B", it.G.Mark).Any || pass == 1 && LevelKey(it.G) != lv) continue;
                    if (pass > 0 && Wide(it) > sh.Format.W + 1) { tried.Add(it); continue; }
                    var sh2 = Make(p, lines, on.Append(it).ToList(), r, new[] { sh.Format }, memo);
                    if (sh2.Warnings.Count > 0) { miss++; tried.Add(it); continue; }
                    sh = sh2; on.Add(it);
                }
            }
            // vendi bosh që mbetet: një tra tjetër i plotë (pamja, prerjet, tabela), jashtë kolonave; i njëjti kat i pari
            tried.Clear(); int tail = 0;
            foreach (bool same in new[] { true, false })
                for (int j = i + 1, miss = 0; j < items.Count && miss < 8; j++)
                {
                    var it = items[j];
                    if (on.Contains(it) || tried.Contains(it) || away.Contains(it) || solo.Contains(it) || bound.ContainsKey(it) || opt.For("K-B", it.G.Mark).Any || LevelKey(it.G) == lv != same) continue;
                    tried.Add(it); if (Wide(it) > sh.Format.W + 1) continue;
                    var sh2 = Make(p, lines, on.Append(it).ToList(), r, new[] { sh.Format }, memo, null, tail + 1);
                    if (sh2.Warnings.Count > 0) { miss++; continue; }
                    sh = sh2; on.Add(it); tail++;
                }
            return sh;
        }
        int i = 0;
        while (i < items.Count)
        {
            if (away.Contains(items[i])) { i++; continue; }
            if (bound.TryGetValue(items[i], out var with))
            {
                int n = with.On.Count; var gs = opt.For("K-B", items[i].G.Mark).Any ? with.S : Fill(with.S, with.On, i);
                Add(gs, with.On); var more = with.On.Skip(n).ToList(); items.RemoveAll(more.Contains); i++;
                continue;
            }
            var pk = opt.For("K-B", items[i].G.Mark);
            if (pk.Any)
            {
                // zgjedhja me dorë: trau në fletën e vet, me formatin dhe shkallët e dhëna
                var own = Make(p, lines, new() { items[i] }, r, pk.Format is { } ff ? new[] { ff } : fmts, memo, pk);
                if (own.Warnings.Count > 0) own.Warnings.Insert(0, $"Zgjedhja me dorë ({pk.Text}) nuk e nxë përmbajtjen – zgjidh një format më të madh, shkallë më të vogël ose Auto.");
                Add(own, new[] { items[i] });
                i++;
                continue;
            }
            var sh = Make(p, lines, new() { items[i] }, r, fmts, memo);
            if (sh.Warnings.Count > 0)
            {
                // shumë i gjatë: rreshtat ndahen në fletë pasuese
                foreach (var part in SplitSheets(p, lines, items[i], r, fmts, memo)) Add(Make(p, lines, new() { part }, r, fmts, memo), new[] { part }, true);
                i++;
                continue;
            }
            var on = new List<Item> { items[i] };
            if (!solo.Contains(items[i]))
            {
                // fleta më e vogël që rri gjysmë bosh: provohet edhe formati tjetër me trarët pasues, dhe mbahet kur del dukshëm më i mbushur
                sh = Fill(sh, on, i);
                if (sh.Used < HalfFull && fmts.FirstOrDefault(f => f.W > sh.Format.W + 1 && f.H > sh.Format.H + 1) is { } big)
                {
                    var on2 = new List<Item> { items[i] }; var sh2 = Fill(Make(p, lines, new() { items[i] }, r, new[] { big }, memo), on2, i);
                    if (sh2.Warnings.Count == 0 && on2.Count > on.Count && sh2.Used > sh.Used + 0.05) { sh = sh2; on = on2; }
                }
            }
            Add(sh, on);
            items.RemoveAll(it => it != on[0] && on.Contains(it));
            i++;
        }
        return sheets;
    }

    /// <summary>Nën këtë mbushje fleta quhet gjysmë bosh.</summary>
    const double HalfFull = 0.60;

    static string LevelKey(BeamGroup g) => string.Join("|", g.Lines.Select(l => l.Level).Distinct().OrderBy(x => x, StringComparer.Ordinal));

    /// <summary>Formati më i vogël i fletëve të trarëve (Urimi: A2, kurrë A3).</summary>
    static SheetFormat MinFormat(Urim r) => ByName(r.BeamSheetMin, Formats.A2H);

    static SheetFormat ByName(string? name, SheetFormat other)
    {
        string n = (name ?? "").Trim().ToUpperInvariant().Replace(" HORIZONTAL", "H");
        if (n == "A2") n = "A2H";
        return Formats.HOR.FirstOrDefault(f => f.Name.ToUpperInvariant().Replace(" HORIZONTAL", "H") == n) ?? other;
    }

    /// <summary>Formati më i madh i fletëve të trarëve nga rregullat ("A1", "A2H", "A2 horizontal" …).</summary>
    static SheetFormat MaxFormat(Urim r) => ByName(r.BeamSheetMax ?? "A1", Formats.A0);

    /// <summary>
    /// Rreshtat e pamjes: ≤ <paramref name="n"/> hapësira për rresht (Urimi: "maksimumi 2 akse, pjesa tjetër poshtë"), të ndarë te
    /// akset; konsolat nuk numërohen, rrinë në rreshtin e hapësirës fqinje.
    /// </summary>
    internal static List<Seg> Rows(BeamLine ln, int n, IReadOnlyList<double>? cuts = null)
    {
        n = Math.Max(1, n);
        if (cuts is not null)
        {
            // prerjet me dorë: secila te aksi më i afërt (modeli mund të ketë ndryshuar pak); ajo që nuk ka më aks pranë lihet
            var at = Joints(ln); var use = new SortedSet<double>();
            foreach (var c in cuts) if (at.Count > 0 && at.MinBy(s => Math.Abs(s - c)) is var j && Math.Abs(j - c) <= CutTol) use.Add(j);
            var e = use.Prepend(ln.S0).Append(ln.S1).ToList();
            return Enumerable.Range(0, e.Count - 1).Select(k => new Seg(e[k], e[k + 1], k + 1, e.Count - 1)).ToList();
        }
        var groups = new List<List<BeamSpan>> { new() };
        int full = 0;
        // thyerja pa mbështetje nuk është aks: hapësira aks–aks numërohet një herë dhe rreshti nuk ndahet te thyerja
        foreach (var sp in ln.Spans)
        {
            if (!sp.Cantilever && full == n && sp.Left is not { Kind: SupportKind.Knee }) { groups.Add(new()); full = 0; }
            groups[^1].Add(sp);
            if (!sp.Cantilever && sp.Right is not { Kind: SupportKind.Knee }) full++;
        }
        groups = groups.Where(q => q.Count > 0).ToList();
        var res = new List<Seg>();
        for (int k = 0; k < groups.Count; k++)
        {
            double s0 = k == 0 ? ln.S0 : groups[k][0].S0, s1 = k == groups.Count - 1 ? ln.S1 : groups[k][^1].S1;
            res.Add(new Seg(s0, s1, k + 1, groups.Count));
        }
        return res;
    }

    const double CutTol = 500;

    /// <summary>Akset ku pamja e traut mund të pritet: mbështetjet e brendshme (thyerja pa mbështetje nuk është aks).</summary>
    internal static List<double> Joints(BeamLine ln) => ln.Spans.Skip(1).Where(sp => sp.Left is not { Kind: SupportKind.Knee }).Select(sp => sp.S0).ToList();

    /// <summary>
    /// Trau që nuk nxë as në formatin më të madh: rreshtat ndahen në fletë pasuese. Numri i fletëve nga mbushja sa më e madhe;
    /// pastaj rreshtat ndahen sa më njëlloj (p.sh. 3 + 3, jo 4 + 2), që çdo fletë të dalë e mbushur.
    /// </summary>
    static List<Item> SplitSheets(VkProject p, List<BeamLine> all, Item it, Urim r, SheetFormat[] fmts, Memo memo)
    {
        var big = new[] { fmts[^1] };
        int n = it.Rows.Count;
        bool Fits(int a, int b) => Make(p, all, new() { Part(it, a, b, a == 0 ? 1 : 2, 3) }, r, big, memo).Warnings.Count == 0;
        var greedy = new List<(int A, int B)>();
        int a0 = 0;
        while (a0 < n)
        {
            int b = a0;
            while (b + 1 < n && Fits(a0, b + 1)) b++;
            greedy.Add((a0, b));
            a0 = b + 1;
        }
        int m = greedy.Count;
        var even = new List<(int A, int B)>();
        for (int k = 0, a = 0; k < m; k++)
        {
            int size = n / m + (k < n % m ? 1 : 0);
            even.Add((a, a + size - 1));
            a += size;
        }
        var parts = even.All(q => Fits(q.A, q.B)) ? even : greedy;
        return parts.Select((q, k) => Part(it, q.A, q.B, k + 1, parts.Count)).ToList();
    }

    static Item Part(Item it, int a, int b, int no, int of)
    {
        var rows = it.Rows.Skip(a).Take(b - a + 1)
                     .Select((s, k) => s with { SheetStart = k == 0 && a > 0, SheetEnd = k == b - a && b < it.Rows.Count - 1 }).ToList();
        return new Item(it.G, rows, new Seg(rows[0].S0, rows[^1].S1, no, of));
    }

    /// <summary>
    /// Fleta për një ose disa trarë, si Objekti D (K.30/K.31): majtas pamjet 1:50 njëra nën tjetrën (trarët e shkurtër në disa kolona); në mes prerjet 1:20
    /// (numëruar në vazhdim për gjithë fletën) dhe specifikimi i stafave; djathtas tabelat, vendndodhja në cepin poshtë djathtas.
    /// Formati më i vogël nga <paramref name="fmts"/> ku nxë gjithçka.
    /// </summary>
    static Sheet Make(VkProject p, List<BeamLine> all, List<Item> items, Urim r, SheetFormat[] fmts, Memo memo, SheetPick? pk = null, int tail = 0)
    {
        // trarët e fundit (tail) vendosen të plotë në vendin bosh; të tjerët në kolona
        var main = items.Take(items.Count - tail).ToList(); var late = new List<(Item It, List<Drawing> Rows, List<Drawing> Secs)>();
        int es = pk?.View ?? 50, ss = pk?.Section ?? SecScale;
        var left = new List<(Drawing D, bool NewBeam)>();
        var secs = new List<Drawing>();
        var sk = new List<Drawing>();
        int off = 0;
        var rowOf = new Dictionary<Drawing, (Item It, Seg Row)>(ReferenceEqualityComparer.Instance);
        foreach (var it in items)
        {
            var one = memo.Of(p, it, off, es, ss, r);
            for (int q = 0; q < one.Rows.Count; q++) rowOf[one.Rows[q]] = (it, it.Rows[q]);
            if (items.IndexOf(it) >= main.Count) { late.Add((it, one.Rows, one.Secs)); off += one.N; continue; }
            left.AddRange(one.Rows.Select((d, k) => (d, k == 0)));
            secs.AddRange(one.Secs);
            off += one.N;
        }
        sk.AddRange(items.Count == 1 ? memo.Sketches(items[0], ss, r).Select(s => s.Draw(true)) : Shared(items.SelectMany(it => memo.Sketches(it, ss, r).Select(s => (it.G.Mark, S: s))).ToList()));
        double secW = secs.Count > 0 ? secs.Max(s => s.Extents.W) : 0;
        double skW = sk.Count > 0 ? sk.Max(s => s.Extents.W) : 0;
        // pamjet: rreshtat e një trari rrinë bashkë; trarët njëri nën tjetrin, dhe kur mbaron lartësia në kolonën tjetër (trarët e shkurtër)
        var beams = new List<List<Drawing>>();
        foreach (var (d, nb) in left) { if (nb) beams.Add(new()); beams[^1].Add(d); }
        static double HOf(List<Drawing> rows) => rows.Sum(d => d.Extents.H) + (rows.Count - 1) * RowGap;
        static double ColH(List<List<Drawing>> c) => c.Sum(HOf) + (c.Count - 1) * BeamGap;
        // rreshtat me aksin e parë në një vertikale (shënimet e vazhdimit dalin majtas tij)
        static (double X0, double W) ColW(List<List<Drawing>> c)
        {
            double x0 = c.SelectMany(b => b).Max(d => -d.Extents.MinX);
            return (x0, c.SelectMany(b => b).Max(d => x0 + d.Extents.MaxX));
        }
        string marks = string.Join(", ", items.Select(t => t.G.Mark).Distinct());
        var p0 = items[0].Part;
        Sheet? best = null;
        // kur tabelat nuk nxënë, trarët e fletës marrin një tabelë përmbledhëse të përbashkët (kështu hyn edhe një tra tjetër në vendin bosh)
        foreach (var (f, joint) in fmts.SelectMany(f => main.Count > 1 ? new[] { (f, false), (f, true) } : new[] { (f, false) }))
        {
            var a = f.Area;
            string? why = null;
            // ---- djathtas: tabelat në kolona nga e djathta, njëra nën tjetrën; vendndodhja gjithmonë në cepin poshtë djathtas
            List<Drawing> Joint()
            {
                var all1 = new BarSchedule(); foreach (var t in items) all1.Rows.AddRange(Schedule(t.G, t.Part).Rows); all1.Summarize();
                return main.Select(t => memo.Tables(t, f)[0]).Append(Blocks.SummaryTable(all1, $"TABELA PËRMBLEDHËSE – {marks}")).ToList();
            }
            var tabs = joint ? Joint() : main.SelectMany(t => memo.Tables(t, f)).ToList();
            var key = KeyPlan(p, all, items.Select(t => (t.G, t.Part.S0, t.Part.S1)).ToList(), Math.Max(tabs.Max(b => b.Extents.W), 100), 90);
            var ke = key.Extents;
            double colH = a.H - ke.H - Gap;
            var cols = Columns(tabs, colH);
            // përmbledhësja e një trau që mbetet vetëm në një kolonë tjetër, larg elementit të vet: më mirë një e përbashkët, kur kështu kursehet kolona
            if (!joint && main.Count > 1 && cols.Skip(1).Any(c => tabs.IndexOf(c[0]) % 2 == 1) && Columns(Joint(), colH).Count < cols.Count) continue;
            if (tabs.Any(b => b.Extents.H > colH + 0.5)) why = "tabela nuk nxë në lartësi";
            double rightW = Math.Max(cols.Sum(c => c.Max(b => b.Extents.W)) + Gap * (cols.Count - 1), ke.W);
            // ---- majtas: kolonat e pamjeve
            var vc = new List<List<List<Drawing>>> { new() };
            foreach (var b in beams)
            {
                if (vc[^1].Count > 0 && ColH(vc[^1]) + BeamGap + HOf(b) > a.H + 0.5) vc.Add(new());
                vc[^1].Add(b);
            }
            double leftH = vc.Max(ColH), leftW = vc.Sum(c => ColW(c).W) + ColGap * (vc.Count - 1);
            // ---- në mes: prerjet dhe stafat
            double midW = a.W - leftW - rightW - 2 * Gap;
            double midMin = Math.Max(Math.Max(secW, skW), 60);
            if (midW < midMin - 0.5) why ??= "pamja e trarit nuk nxë në gjerësi";
            midW = Math.Max(midW, midMin);
            var grid = Grid(secs, midW);
            var stir = StirrupBlock(sk, midW, ss);
            double midH = (grid?.Extents.H ?? 0) + (stir is null ? 0 : stir.Extents.H + Gap);
            if (midH > a.H + 0.5) why ??= "prerjet nuk nxënë në lartësi";
            if (leftH > a.H + 0.5) why ??= "pamja e trarit nuk nxë në lartësi";

            var content = new Drawing { Blocks = true }; var rowsAt = new List<BeamRow>(); var taken = new List<Box>();
            void Row(Drawing d, double x, double y)
            {
                var e = d.Extents; content.Add(d, new P2(x, y - e.MaxY)); taken.Add(new Box(x + e.MinX, y - e.H, x + e.MaxX, y)); var (it, row) = rowOf[d];
                rowsAt.Add(new BeamRow(d.Name, it.G.Mark, row.No, row.Of, x, y - e.H, y, Joints(it.G.Rep).Where(s => s > row.S0 + 1 && s < row.S1 - 1).ToList(), row.S0, es));
            }
            void Put(Drawing d, double x, double y, bool nested = false) { var e = d.Extents; var at = new P2(x - e.MinX, y - e.MaxY); if (nested) content.AddNested(d, at); else content.Add(d, at); taken.Add(new Box(x, y - e.H, x + e.W, y)); }
            // majtas: rreshtat nga lart
            double xc = a.MinX;
            foreach (var c in vc)
            {
                var (x0, w) = ColW(c);
                double y = a.MaxY;
                foreach (var b in c)
                {
                    foreach (var d in b)
                    {
                        Row(d, xc + x0, y);
                        y -= d.Extents.H + RowGap;
                    }
                    y -= BeamGap - RowGap;
                }
                xc += w + ColGap;
            }
            // djathtas: kolonat e tabelave
            double xr = a.MaxX;
            foreach (var c in cols)
            {
                double cw = c.Max(b => b.Extents.W);
                double yy = a.MaxY;
                foreach (var b in c)
                {
                    Put(b, xr - cw, yy);
                    yy -= b.Extents.H + Gap;
                }
                xr -= cw + Gap;
            }
            // në mes: e qendërzuar në brezin e lirë ndërmjet pamjeve dhe tabelave
            double band0 = a.MinX + leftW + Gap, band1 = Math.Min(xr, a.MaxX - rightW - Gap);
            double cwMid = Math.Max(grid?.Extents.W ?? 0, stir?.Extents.W ?? 0);
            double xm = band0 + Math.Max(0, (band1 - band0 - cwMid) / 2);
            double ym = a.MaxY;
            if (grid is not null) { Put(grid, xm, ym, true); ym -= grid.Extents.H + Gap; }
            if (stir is not null) Put(stir, xm, ym, true);
            double keyArea = ke.W * ke.H; Put(key, a.MaxX - ke.W, a.MinY + ke.H);
            if (why is null && late.Count > 0 && !late.All(t => Tuck(a, taken, t.Rows, t.Secs, joint ? memo.Tables(t.It, f).Take(1).ToList() : memo.Tables(t.It, f), Row, Put))) why = "nuk ka vend bosh për një tra tjetër";

            var sh = new Sheet
            {
                Format = f, Content = content,
                Title = items.Count == 1 ? $"ARMIMI I TRAUT {marks}" + (p0.Of > 1 ? $" – PJESA {p0.No}/{p0.Of}" : "") : $"ARMIMI I TRARËVE {marks}",
                Scales = $"1:{es}, 1:{ss}",
            };
            sh.Used = (taken.Sum(b => b.W * b.H) - keyArea) / (a.W * a.H);
            sh.Rows.AddRange(rowsAt); foreach (var t in late) sh.Tucked.UnionWith(t.Rows.Concat(t.Secs).Select(d => d.Name));
            if (why is not null) sh.Warnings.Add($"{f.Name} 1:{es}: {why}");
            best = sh;
            if (why is null) return sh;
        }
        return best!;
    }

    /// <summary>
    /// Trau i plotë në vendin bosh të fletës: pamja me prerjet në krah ose nën të si një bllok, sa më majtas; tabela sa më djathtas,
    /// me përmbledhjen e vet nën të (kur fleta ka një të përbashkët, ajo e mban edhe këtë tra). Provohen format e bllokut nga më e ngjeshura.
    /// </summary>
    static bool Tuck(Box a, List<Box> taken, List<Drawing> rows, List<Drawing> secs, List<Drawing> tabs, Action<Drawing, double, double> row, Action<Drawing, double, double, bool> put)
    {
        double free = a.W * a.H - taken.Sum(b => b.W * b.H), x0 = rows.Max(d => -d.Extents.MinX), vw = rows.Max(d => x0 + d.Extents.MaxX), vh = rows.Sum(d => d.Extents.H) + (rows.Count - 1) * RowGap;
        if (vw * vh + secs.Concat(tabs).Sum(d => d.Extents.W * d.Extents.H) > free) return false;
        FreeMap Map(params Box[] more) { var m = new FreeMap(new Drawing(), a, Gap); foreach (var b in taken.Concat(more)) m.Occupy(b); return m; }
        // Find kërkon nga e djathta: pamja vihet e para nga e majta
        P2? Left(FreeMap m, double w, double h) { for (double x = a.MinX; x + w <= a.MaxX + 0.5; x += 12) if (m.Find(w, h, new Box(x, a.MinY, Math.Min(a.MaxX, x + w + 1), a.MaxY), out var at)) return at; return null; }
        var ways = new List<(double W, double H, Drawing? Grid, bool Side)>(); double cw = secs.Count > 0 ? secs.Max(s => s.Extents.W) : 0;
        if (secs.Count == 0) ways.Add((vw, vh, null, true));
        for (int n = secs.Count; n >= 1; n--)
        {
            var g = Grid(secs, n * (cw + Gap) - Gap + 0.1)!; var e = g.Extents;
            ways.Add((vw + Gap + e.W, Math.Max(vh, e.H), g, true)); ways.Add((Math.Max(vw, e.W), vh + Gap + e.H, g, false));
        }
        double tw = tabs.Max(t => t.Extents.W), th = tabs.Sum(t => t.Extents.H) + (tabs.Count - 1) * Gap; var host = Map();
        foreach (var (w, h, g, side) in ways.Where(q => q.W <= a.W && q.H <= a.H).OrderBy(q => q.W * q.H))
        {
            if (Left(host, w, h) is not { } at) continue;
            var body = new Box(at.X, at.Y, at.X + w, at.Y + h); var m = Map(body); var pos = new List<(Drawing D, double X, double Y)>();
            if (!m.Find(tw, th, a, out var ta)) continue;
            double y = ta.Y + th; foreach (var t in tabs) { pos.Add((t, ta.X, y)); y -= t.Extents.H + Gap; }
            double top = at.Y + h; foreach (var d in rows) { row(d, at.X + x0, top); top -= d.Extents.H + RowGap; }
            if (g is not null) { if (side) put(g, at.X + vw + Gap, at.Y + h, true); else put(g, at.X, at.Y + h - vh - Gap, true); }
            foreach (var (d, tx, ty) in pos) put(d, tx, ty, false);
            return true;
        }
        return false;
    }

    /// <summary>Tabelat njëra nën tjetrën; kur mbaron lartësia, kolona tjetër.</summary>
    static List<List<Drawing>> Columns(List<Drawing> tabs, double colH)
    {
        var cols = new List<List<Drawing>> { new() }; double h = 0;
        foreach (var b in tabs)
        {
            double bh = b.Extents.H;
            if (cols[^1].Count > 0 && h + Gap + bh > colH + 0.5) { cols.Add(new()); h = 0; }
            h += (cols[^1].Count > 0 ? Gap : 0) + bh;
            cols[^1].Add(b);
        }
        return cols;
    }

    /// <summary>Prerjet në rrjetë: sa më shumë në rresht brenda gjerësisë, qelizat me gjerësinë e prerjes më të gjerë.</summary>
    static Drawing? Grid(List<Drawing> secs, double maxW)
    {
        if (secs.Count == 0) return null;
        double cw = secs.Max(s => s.Extents.W);
        int nc = Math.Max(1, Math.Min(secs.Count, (int)Math.Floor((maxW + Gap) / (cw + Gap))));
        var d = new Drawing("prerjet") { Blocks = true };
        double y = 0;
        for (int i = 0; i < secs.Count; i += nc)
        {
            var row = secs.Skip(i).Take(nc).ToList();
            for (int j = 0; j < row.Count; j++)
            {
                var e = row[j].Extents;
                d.Add(row[j], new P2(j * (cw + Gap) - e.MinX, y - e.MaxY));
            }
            y -= row.Max(s => s.Extents.H) + Gap * 0.75;
        }
        return d;
    }

    /// <summary>SPECIFIKIMI I STAFAVE (si Objekti D): skicat e stafave në shkallën e prerjeve, në rreshta brenda gjerësisë.</summary>
    static Drawing? StirrupBlock(List<Drawing> sk, double maxW, int ss)
    {
        if (sk.Count == 0) return null;
        var d = new Drawing("stafat");
        double x = 0, y = 0, rowH = 0;
        foreach (var s in sk)
        {
            var e = s.Extents;
            if (x > 0 && x + e.W > maxW + 0.5) { x = 0; y -= rowH + 5; rowH = 0; }
            d.Add(s, new P2(x - e.MinX, y - e.MaxY));
            x += e.W + 7;
            rowH = Math.Max(rowH, e.H);
        }
        var de = d.Extents;
        d.ViewTitle(new P2(de.MinX, de.MaxY + 5.0), "SPECIFIKIMI I STAFAVE", $"1:{ss}", 3.0);
        return d;
    }

    /// <summary>Një skicë stafe (ose vendosje stafash): <c>Key</c> është e njëjtë kur stafa është e njëjta, pavarësisht numrave që ka te secili tra; Make(false) = pa numrat.</summary>
    sealed record Sk(string Key, int[] Nrs, Func<bool, Drawing> Make)
    {
        Drawing? _with, _bare;
        public Drawing Draw(bool numbers) => numbers ? _with ??= Make(true) : _bare ??= Make(false);
    }

    /// <summary>Kontura e stafës në prerjen e traut, pa pikën e fundit kur është e mbyllur.</summary>
    static List<P2> LoopOf(BeamLine ln, RebarSet x)
    {
        var loop = x.Curve.Select(q => new P2(ln.VOf(q), ln.ZRel(q))).ToList(); if (loop.Count > 1 && (loop[0] - loop[^1]).Len < 1e-6) loop.RemoveAt(loop.Count - 1); return loop;
    }

    /// <summary>Forma siç e lexon hekurkthyesi: përmasat në 5 mm, si shkrimet e skicës (drejtkëndëshi: vetëm b × h).</summary>
    static string FormKey(IReadOnlyList<P2> loop, P2 from)
    {
        static double R5(double v) => Num.K(v, 5) * 5; var bb = Geo.BoundsOf(loop); string at = $"{R5(bb.MinX - from.X)},{R5(bb.MinY - from.Y)}";
        return loop.Count == 4 && Geo.IsOrtho(loop.ToList(), 0.05) ? $"{at} {R5(bb.W)}x{R5(bb.H)}" : at + " " + string.Join(" ", loop.Select(q => $"{R5(q.X - bb.MinX)},{R5(q.Y - bb.MinY)}"));
    }

    /// <summary>
    /// Disa trarë në një fletë: e njëjta stafë vizatohet një herë, me emrat e trarëve sipër. Kur ka numër tjetër te secili tra, numrat
    /// dalin pranë emrave ("⑦ T13", "⑧ T14, T17") në vend që të përsëritet skica.
    /// </summary>
    static IEnumerable<Drawing> Shared(List<(string Mark, Sk S)> all)
    {
        foreach (var g in all.GroupBy(x => x.S.Key))
        {
            var by = g.GroupBy(x => string.Join("+", x.S.Nrs)).Select(n => (n.First().S.Nrs, Marks: string.Join(", ", n.Select(x => x.Mark).Distinct()))).ToList();
            var d = new Drawing("stafa"); d.Add(g.First().S.Draw(by.Count == 1), new P2(0, 0)); var e = d.Extents;
            if (by.Count == 1) d.T(new P2(e.MinX, e.MaxY + 1.2), 2.0, by[0].Marks, Layers.Text, HA.Left, VA.Bottom, 0, true);
            else for (int i = 0; i < by.Count; i++)
            {
                double y = e.MaxY + 2.8 + (by.Count - 1 - i) * 4.0, x = e.MinX + 1.8; foreach (int nr in by[i].Nrs) { d.Bubble(new P2(x, y), nr, 1.8); x += 3.9; }
                d.T(new P2(x - 1.3, y), 2.0, by[i].Marks, Layers.Text, HA.Left, VA.Middle, 0, true);
            }
            yield return d;
        }
    }

    /// <summary>
    /// Skica e çdo stafe të trarit (pozicionet e pjesës): forma me brinjët jashtë–jashtë në cm, grepat 135° me gjatësinë,
    /// "(nr) StØ8 L=…".
    /// </summary>
    static List<Sk> StirrupSketches(BeamGroup g, Seg part, Urim r, int ss = SecScale)
    {
        var ln = g.Rep;
        var res = new List<Sk>();
        foreach (var ps in g.Positions.Where(q => q.Role == BarRole.Stirrup).OrderBy(q => q.Nr))
        {
            var sets = ln.Rebar.Where(x => BeamPart.IsStirrup(x.Part) && x.Mark == ps.Nr.ToString()).ToList();
            if (part.Of > 1 && !sets.Any(x => part.Owns(MidS(ln, x)))) continue;
            var x = sets.FirstOrDefault() ?? ps.Sample;
            if (x is null) continue;
            var loop = LoopOf(ln, x); if (loop.Count < 2) continue;
            res.Add(new Sk($"{x.Dia:0}|{x.Shape}|{x.Part == BeamPart.Hanger}|{x.BarLength:0}|" + FormKey(loop, Geo.BoundsOf(loop).Min), new[] { ps.Nr }, numbers =>
            {
                var d = ColumnSheet.Sketch(numbers ? ps.Nr : 0, x, loop, r, 1.0 / ss); if (x.Part != BeamPart.Hanger) return d;
                var e0 = d.Extents; d.T(new P2(e0.MinX, e0.MinY - 1.0), 1.8, "varëse", Layers.Text, HA.Left, VA.Top); return d;
            }));
        }
        // vendosja e stafave të shumëfishta (si Objekti D): stafat e një zone bashkë, secila në vendin e saj
        double k = 1.0 / ss;
        var seen = new HashSet<string>();
        foreach (var sp in ln.Spans.Where(part.HasSpan))
            foreach (double at in new[] { sp.Face0 + 150, sp.Mid })
            {
                var sts = Placed(ln, StirrupsAt(ln, sp, at)).OrderBy(x => int.TryParse(x.Mark, out var v) ? v : 0).ToList();
                if (sts.Count < 2 || !seen.Add($"{sp.B}x{sp.H}|" + string.Join("+", sts.Select(x => x.Mark)))) continue;
                Drawing Placing(bool numbers)
                {
                    var d = new Drawing("vendosja");
                    double hb = sp.B / 2 * k, H = sp.H * k;
                    // prerja e betonit si te prerjet (jo kornizë)
                    var rc = new List<P2> { new(-hb, -H), new(hb, -H), new(hb, 0), new(-hb, 0) };
                    d.Add(new Hatch(rc, Layers.ConcreteFill));
                    d.Add(new PLine(rc, true, Layers.Concrete));
                    foreach (var x in sts) StirrupLine(d, ln, x, r, k);
                    var e = d.Extents;
                    double y = e.MinY - 2.8, bx = e.MinX + 1.8;
                    if (!numbers) bx = e.MinX + 1.4;
                    else foreach (var nr in sts.Select(x => x.Mark).Distinct()) { if (int.TryParse(nr, out var v)) d.Bubble(new P2(bx, y), v, 1.8); bx += 3.9; }
                    d.T(new P2(bx - 1.4, y), 1.9, $"vendosja {sp.B / 10:0}x{sp.H / 10:0}", Layers.Text, HA.Left, VA.Middle);
                    return d;
                }
                res.Add(new Sk($"vendosja|{sp.B:0}x{sp.H:0}|" + string.Join("+", sts.Select(x => $"{x.Dia:0}:" + FormKey(LoopOf(ln, x), new P2(0, 0)))),
                    sts.Select(x => x.Mark).Distinct().Select(m => int.TryParse(m, out var v) ? v : 0).Where(v => v > 0).ToArray(), Placing));
            }
        return res;
    }

    // ================================================================== pamja

    /// <summary>Copat e linjës: bashkësitë me të njëjtin pozicion dhe shtrirje bashkohen (n = shuma e shufrave).</summary>
    static List<Piece> PiecesOf(BeamLine ln)
    {
        var res = new List<Piece>();
        foreach (var grp in ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part))
                                     .GroupBy(x => (x.Mark, x.Part, A: Math.Round(x.Curve.Min(q => ln.SOf(q)) / 10), B: Math.Round(x.Curve.Max(q => ln.SOf(q)) / 10))))
        {
            var x = grp.First();
            var cur = x.Curve.Select(q => (ln.SOf(q), ln.YOf(q))).ToList();
            int nr = int.TryParse(x.Mark, out var v) ? v : 0;
            res.Add(new Piece(nr, grp.Sum(q => q.Count), x.Dia, cur.Min(q => q.Item1), cur.Max(q => q.Item1), cur, x.Part, x.BarLength)
            {
                Row = ln.Flat ? null : TrueRow(ln, x, cur),
            });
        }
        return res;
    }

    /// <summary>
    /// Forma e vërtetë e shufrës në rrafshin vertikal të trarit, e rrotulluar që segmenti më i gjatë të jetë horizontal dhe e vendosur
    /// në s të shtrirë: shufra e drejtë që kryqëzohet te thyerja del e drejtë në rresht, përkulja e vërtetë duket.
    /// </summary>
    static List<(double S, double Z)> TrueRow(BeamLine ln, RebarSet x, List<(double S, double Z)> dev)
    {
        var raw = x.Curve.Select(q => new P2(ln.PlanOf(q), q.Z)).ToList();
        if (raw.Count < 2) return dev;
        int li = 1;
        for (int i = 2; i < raw.Count; i++) if ((raw[i] - raw[i - 1]).Len > (raw[li] - raw[li - 1]).Len) li = i;
        var dv = raw[li] - raw[li - 1];
        bool rev = dev[li].S < dev[li - 1].S;
        if (rev) dv = dv * -1;
        double th = Math.Atan2(dv.Y, dv.X), cs = Math.Cos(-th), sn = Math.Sin(-th);
        var rot = raw.Select(q => (S: q.X * cs - q.Y * sn, Z: q.X * sn + q.Y * cs)).ToList();
        double shift = dev[li - 1].S - rot[li - 1].S;
        return rot.Select(q => (q.S + shift, q.Z)).ToList();
    }

    /// <summary>Vendi te titulli: " (Aksi 3, A–D)"; trau mes trarëve, pa asnjë aks, merr aksin më të afërt me largësinë (disa copë: asgjë).</summary>
    static string Place(VkProject p, BeamGroup g)
    {
        string w = g.Where; if (w.Length == 0 && g.Count == 1 && g.Rep.Spans.Count > 0) { var ln = g.Rep; w = GridRef.Label(p, (ln.A + ln.U * ((ln.Spans[0].S0 + ln.Spans[^1].S1) / 2))); }
        return w.Length > 0 ? $" ({w})" : "";
    }

    /// <summary>
    /// Pamja e trarit: akset, kolonat e prera, trau me stafat si viza dhe shufrat në vendin e tyre, emërtimet e hapësirave,
    /// shenjat e prerjeve, zinxhiri i zonave të stafave me krehrin, copat sipër dhe poshtë shkallë-shkallë, zinxhiri i akseve.
    /// </summary>
    static Drawing Elevation(VkProject p, BeamGroup g, Seg seg, int es, Urim r, Func<int, int> cutNo, string? title, List<CutAt> cuts)
    {
        var ln = g.Rep;
        double k = 1.0 / es;
        double X(double s) => (s - seg.S0) * k;
        // shufrat brenda trarit: deri te faqja e largët e kolonës ku ndahet rreshti
        double Face(double s, bool lo) => ln.Supports.FirstOrDefault(q => Math.Abs(q.S - s) < 1) is { } q ? (lo ? q.Lo : q.Hi) : s;
        double bLo = seg.First ? double.NegativeInfinity : Face(seg.S0, true);
        double bHi = seg.Last ? double.PositiveInfinity : Face(seg.S1, false);
        double Y(double z) => z * k;              // z relativ ndaj majës së trarit
        var d = new Drawing($"tra-{g.Mark}-{seg.No}") { Tag = $"tra:{Rules.BeamDetailer.Key(ln)}@{es}" };
        // pamja e shtrirë përgjatë aksit: maja e çdo hapësire në Off (shkallëzimet duken, pjerrësia drejtohet)
        double hMax = ln.Hmax, yBot = Math.Min(-hMax, ln.Spans.Min(sp => sp.Off - sp.H)) * k;
        double xEnd = X(seg.S1);
        double TopOf(BeamSupport s) => ln.Spans.Where(sp => sp.Left == s || sp.Right == s).Select(sp => sp.Off).DefaultIfEmpty(0).Max();

        // ---- kolonat / muret / trarët mbështetës
        // cungu i kolonës mbi tra: 30 cm (40 cm kur ka kolonë/mur mbi tra, për emërtimin e tij)
        // trarët në tokë: kolona nis nga maja e tyre, poshtë është betoni i varfër
        bool ground = Beams.IsGround(ln);
        double yUp = (ln.Planted.Count > 0 ? StubUp : StubUp - 100) * k, yDn = ground ? yBot : yBot - StubDown * k;
        foreach (var s in ln.Supports.Where(s => seg.Has(s.S)))
        {
            double x0 = X(s.Lo), x1 = X(s.Hi);
            if (s.Kind is SupportKind.Column or SupportKind.Wall)
            {
                var rc = new List<P2> { new(x0, yDn), new(x1, yDn), new(x1, yUp), new(x0, yUp) };
                d.Add(new Hatch(rc, Layers.ConcreteFill));
                d.L(new P2(x0, yDn), new P2(x0, yUp), Layers.Concrete);
                d.L(new P2(x1, yDn), new P2(x1, yUp), Layers.Concrete);
                HBreak(d, new P2(x0, yUp), new P2(x1, yUp));
                if (ground) d.L(new P2(x0, yDn), new P2(x1, yDn), Layers.Concrete); else HBreak(d, new P2(x0, yDn), new P2(x1, yDn));
            }
            else if (s.Kind == SupportKind.Beam)
            {
                double hb = (s.Hi - s.Lo) > 0 ? hMax : 0, tb = TopOf(s);
                var rc = new List<P2> { new(x0, Y(tb - hb)), new(x1, Y(tb - hb)), new(x1, Y(tb)), new(x0, Y(tb)) };
                d.Add(new Hatch(rc, Layers.ConcreteFill));
                d.Add(new PLine(rc, true, Layers.Concrete));
                d.L(rc[0], rc[2], Layers.Thin); d.L(rc[1], rc[3], Layers.Thin);
            }
        }
        // ---- kolonat / muret që mbillen mbi tra: cungu sipër dhe ankerat që zbresin deri te hekuri poshtë
        var plantedLab = new List<(double X0, double X1, double Y0, double Y1)>();
        foreach (var pz in ln.Planted.Where(z => z.S1 > seg.S0 && z.S0 < seg.S1))
        {
            double x0 = X(Math.Max(pz.S0, seg.S0)), x1 = X(Math.Min(pz.S1, seg.S1)), yt = Y(ln.SpanAt(pz.S).Off);
            var rc = new List<P2> { new(x0, yt), new(x1, yt), new(x1, yUp), new(x0, yUp) };
            d.Add(new Hatch(rc, Layers.ConcreteFill));
            if (pz.S0 >= seg.S0) d.L(new P2(x0, yt), new P2(x0, yUp), Layers.Concrete);
            if (pz.S1 <= seg.S1) d.L(new P2(x1, yt), new P2(x1, yUp), Layers.Concrete);
            HBreak(d, new P2(x0, yUp), new P2(x1, yUp));
            foreach (var cur in PlantedBars(ln, pz))
                foreach (var cl in ClipY(cur.Select(q => (q.S, q.Z)).ToList(), (yUp / k) - 30))
                    foreach (var c2 in Clip(cl, Math.Max(seg.Lo, bLo), Math.Min(seg.Hi, bHi)))
                        d.Add(new PLine(c2.Select(c => new P2(X(c.S), Y(c.Z))).ToList(), false, Layers.Bar));
            string lab = $"{pz.Label} MBI TRA";
            double tw = TextMetrics.Width(lab, 1.8);
            plantedLab.Add((x0 - 0.8, x1 + 0.8, yt, yUp));
            if (x1 - x0 >= tw + 2)
            {
                // muri (i gjerë): emërtimi brenda cungut, në krye, mbi një sfond të bardhë (ankerat poshtë tij)
                Mask(d, (x0 + x1) / 2 - tw / 2, (x0 + x1) / 2 + tw / 2, yUp - 0.6 - 1.8, yUp - 0.6);
                d.T(new P2((x0 + x1) / 2, yUp - 0.6), 1.8, lab, Layers.Text, HA.Center, VA.Top);
                continue;
            }
            // anash cungut, nga ana ku nuk prek kolonat mbështetëse
            bool Clear(double a, double b) => ln.Supports.Where(z => z.Kind is SupportKind.Column or SupportKind.Wall)
                                                .All(z => X(z.Hi) < a - 0.5 || X(z.Lo) > b + 0.5) && a >= X(seg.S0) && b <= X(seg.S1);
            bool right = Clear(x1 + 1.0, x1 + 1.0 + tw) || !Clear(x0 - 1.0 - tw, x0 - 1.0);
            double lx = right ? x1 + 1.0 : x0 - 1.0;
            d.T(new P2(lx, yUp - 0.4), 1.8, lab, Layers.Text, right ? HA.Left : HA.Right, VA.Top);
            plantedLab.Add(right ? (x1, x1 + 1.0 + tw, yUp - 2.6, yUp) : (x0 - 1.0 - tw, x0, yUp - 2.6, yUp));
        }
        // ---- trau: maja dhe fundi për çdo hapësirë (ndërpritet te kolonat), skajet e lira të mbyllura
        foreach (var sp in ln.Spans.Where(seg.HasSpan))
        {
            double a = sp.Left is { Kind: SupportKind.Column or SupportKind.Wall } ? X(sp.Face0) : X(sp.S0);
            double b = sp.Right is { Kind: SupportKind.Column or SupportKind.Wall } ? X(sp.Face1) : X(sp.S1);
            double yt = Y(sp.Off), yb = Y(sp.Off - sp.H);
            d.L(new P2(a, yt), new P2(b, yt), Layers.Concrete);
            d.L(new P2(a, yb), new P2(b, yb), Layers.Concrete);
            if (sp.Left is null) d.L(new P2(a, yt), new P2(a, yb), Layers.Concrete);
            if (sp.Right is null) d.L(new P2(b, yt), new P2(b, yb), Layers.Concrete);
            // krahu i T-së së përmbysur: buza e sipërme e tij duket anash
            if (sp.El.Ground is { Bf: > 0 } gb) d.L(new P2(a, yb + gb.Hf * k), new P2(b, yb + gb.Hf * k), Layers.Concrete);
        }
        // betoni i varfër 10 cm nën trarët në tokë
        if (ground)
        {
            double xa = X(Math.Max(ln.S0, seg.S0)) - (seg.First ? 100 * k : 0), xb = X(Math.Min(ln.S1, seg.S1)) + (seg.Last ? 100 * k : 0);
            d.Add(new PLine(new[] { new P2(xa, yBot), new P2(xa, yBot - 100 * k), new P2(xb, yBot - 100 * k), new P2(xb, yBot) }, false, Layers.Thin));
        }
        // ndryshimi i lartësisë / kuotës jashtë kolonës (te trau mbështetës ose te thyerja): faqja vertikale e hapit
        for (int i = 1; i < ln.Spans.Count; i++)
        {
            var a = ln.Spans[i - 1]; var b = ln.Spans[i];
            if (a.Right is { Kind: SupportKind.Column or SupportKind.Wall } || !seg.HasSpan(a) || !seg.HasSpan(b)) continue;
            if (Math.Abs(a.Off - b.Off) > 1) d.L(new P2(X(a.S1), Y(a.Off)), new P2(X(a.S1), Y(b.Off)), Layers.Concrete);
            if (Math.Abs((a.Off - a.H) - (b.Off - b.H)) > 1) d.L(new P2(X(a.S1), Y(a.Off - a.H)), new P2(X(a.S1), Y(b.Off - b.H)), Layers.Concrete);
        }

        // ---- stafat si viza (vetëm stafa e jashtme), varëset më të trasha
        var stirr = ln.Rebar.Where(x => BeamPart.IsStirrup(x.Part)).ToList();
        var ticks = new HashSet<long>();
        var stS = new List<double>();
        foreach (var x in stirr)
            for (int i = 0; i < Math.Max(1, x.Count); i++)
            {
                var q = x.Curve.Select(c => c + x.Offset(i)).ToList();
                double s = q.Average(c => ln.SOf(c));
                if (!seg.Has(s) || !ticks.Add((long)Math.Round(s / 5))) continue;
                if (x.Part == BeamPart.Stirrup) stS.Add(s);
                double z0 = q.Max(c => ln.YOf(c)), z1 = q.Min(c => ln.YOf(c));
                d.L(new P2(X(s), Y(z0)), new P2(X(s), Y(z1)), x.Part == BeamPart.Hanger ? Layers.Bar : Layers.Stirrup);
            }
        // ---- shufrat gjatësore në vendin e tyre (copat mbivendosen dhe duken)
        var pcs = PiecesOf(ln);
        foreach (var pc in pcs)
            foreach (var cl in Clip(pc.Curve, bLo, bHi))
                d.Add(new PLine(cl.Select(c => new P2(X(c.S), Y(c.Z))).ToList(), false, pc.Part == BeamPart.Side ? Layers.BarThin : Layers.Bar));

        // ---- emërtimet e hapësirave "T1-1 30x50" mbi tra, larg shenjave të prerjeve
        var cutsHere = cuts.Where(c => seg.HasSpan(c.Span)).ToList();
        // numri i prerjes djathtas vijës; majtas kur djathtas e zë kolona ose muri mbi tra
        bool NoLeft(CutAt c)
        {
            double w = TextMetrics.Width(cutNo(c.No).ToString(), 2.2, true) + 0.9;
            return c.Span.Right is { W: > 0 } && X(c.S) + w > X(c.Span.Face1) && X(c.S) - w > X(c.Span.S0);
        }
        double past = double.MinValue; (double X, string Size)? high = null;
        foreach (var sp in ln.Spans.Where(seg.HasSpan))
        {
            string lab = $"{sp.Label(g.Mark)}  {sp.B / 10:0}x{sp.H / 10:0}" + (sp.Sloped ? $"  i={Num.F(Math.Round(sp.Grade, 1), "0.#")}%" : "");
            double tw = TextMetrics.Width(lab, TH), xm = X(sp.Mid), yl = Y(sp.Off) + 1.2;
            var obst = plantedLab.Where(o => o.Y0 < yl + TH && o.Y1 > yl).ToList();
            {
                // emërtimi te vendi më i afërt me mesin, pa prekur cungun e kolonës / murit mbi tra dhe shenjat e prerjeve me numrin e tyre
                var cx = cutsHere.Where(c => c.Span == sp).Select(c => X(c.S) - (NoLeft(c) ? 3.7 : 0)).ToList();
                bool Free(double x) => obst.All(o => x + tw / 2 < o.X0 - 0.5 || x - tw / 2 > o.X1 + 0.5) && cx.All(c => x + tw / 2 < c - 0.8 || x - tw / 2 > c + 4.4);
                double lo = X(sp.Face0) + tw / 2 + 0.5, hi = X(sp.Face1) - tw / 2 - 0.5;
                var cand = new List<double> { xm };
                foreach (var o in obst) { cand.Add(o.X0 - 0.6 - tw / 2); cand.Add(o.X1 + 0.6 + tw / 2); }
                foreach (var c in cx) { cand.Add(c - 0.9 - tw / 2); cand.Add(c + 4.5 + tw / 2); }
                var ok = cand.Where(x => x >= lo && x <= hi && Free(x)).OrderBy(x => Math.Abs(x - xm)).ToList();
                if (ok.Count > 0) { d.T(new P2(ok[0], yl), TH, lab, Layers.Text, HA.Center, VA.Bottom); continue; }
                // hapësira e shkurtër plot me shenja prerjesh: emërtimi mbi to
                if (sp.Sloped && lab.IndexOf("  i=", StringComparison.Ordinal) is > 0 and var cut)
                {
                    // e pjerrëta: emri dhe pjerrësia veç e veç, kur bashkë nuk zënë vend midis shenjave të prerjeve
                    string brief = lab[..cut], slope = lab[(cut + 2)..]; double bw = TextMetrics.Width(brief, TH), sw = TextMetrics.Width(slope, TH);
                    List<double> Room(double w, double? not = null) => cx.SelectMany(c => new[] { c - 0.9 - w / 2, c + 4.5 + w / 2 })
                        .Concat(not is { } o0 ? new[] { o0 - bw / 2 - 1.5 - w / 2, o0 + bw / 2 + 1.5 + w / 2 } : new[] { xm })
                        .Where(x => x >= X(sp.Face0) + w / 2 && x <= X(sp.Face1) - w / 2 && cx.All(c => x + w / 2 < c - 0.8 || x - w / 2 > c + 4.4)
                            && obst.All(o => x + w / 2 < o.X0 - 0.5 || x - w / 2 > o.X1 + 0.5) && (not is not { } n || Math.Abs(x - n) >= (w + bw) / 2 + 1.4))
                        .OrderBy(x => Math.Abs(x - (not ?? xm))).ToList();
                    if (Room(bw) is { Count: > 0 } bx)
                    {
                        d.T(new P2(bx[0], yl), TH, brief, Layers.Text, HA.Center, VA.Bottom);
                        if (Room(sw, bx[0]) is { Count: > 0 } sx) d.T(new P2(sx[0], yl), TH, slope, Layers.Text, HA.Center, VA.Bottom);
                        else d.T(new P2(bx[0], yl + TH + 0.8), TH, slope, Layers.Text, HA.Center, VA.Bottom);
                        continue;
                    }
                }
                // konsoli i shkurtër në skaj: emërtimi del nga ana e lirë, mbi shenjën e prerjes, pa prekur cungun e kolonës
                if (obst.Count == 0 && ln.Flat && hi < lo && (sp.Left is null || sp.Right is null))
                {
                    if (sp.Left is null) d.T(new P2(X(sp.Face1) - 0.6, yl + 2.6), TH, lab, Layers.Text, HA.Right, VA.Bottom);
                    else { d.T(new P2(X(sp.Face0) + 0.6, yl + 2.6), TH, lab, Layers.Text, HA.Left, VA.Bottom); past = X(sp.Face0) + 0.6 + tw; }
                    continue;
                }
                if (obst.Count == 0 && ln.Flat)
                {
                    // dy hapësira gjysmë metri ngjitur (mes mureve): e dyta pa përmasën kur është e njëjta, përndryshe pak më djathtas
                    string size = $"{sp.B / 10:0}x{sp.H / 10:0}", s0 = lab; double w0 = tw;
                    if (high is { } p0 && xm - w0 / 2 < p0.X + 0.8 && p0.Size == size && !sp.Sloped) { s0 = sp.Label(g.Mark); w0 = TextMetrics.Width(s0, TH); }
                    double x0 = high is { } p1 ? Math.Max(xm, p1.X + 0.8 + w0 / 2) : xm; d.T(new P2(x0, yl + 2.6), TH, s0, Layers.Text, HA.Center, VA.Bottom); high = (x0 + w0 / 2, size); continue;
                }
            }
            var hit = cutsHere.Where(c => c.Span == sp && X(c.S) > xm - tw / 2 - 1.5 && X(c.S) < xm + tw / 2 + 4).Select(c => X(c.S)).ToList();
            double lx0 = hit.Count > 0 ? hit.Min() - 1.5 - tw : xm - tw / 2;
            // muri mbi tra zë gjithë hapësirën: emri rri mbi të me sfond të bardhë, por jo mbi numrin e një prerjeje tjetër
            var nums = cutsHere.Where(c => c.Span == sp).Select(c => X(c.S) - (NoLeft(c) ? 3.7 : 0)).ToList();
            bool Off(double x0) => nums.All(c => x0 + tw < c - 0.8 || x0 > c + 4.4);
            if (!Off(lx0) && nums.SelectMany(c => new[] { c - 0.9 - tw, c + 4.5 }).Where(x0 => x0 >= X(sp.Face0) + 0.5 && x0 + tw <= X(sp.Face1) - 0.5 && Off(x0)).OrderBy(x0 => Math.Abs(x0 + tw / 2 - xm)).Select(x0 => (double?)x0).FirstOrDefault() is { } x1)
            {
                if (obst.Any(o => x1 < o.X1 && x1 + tw > o.X0)) Mask(d, x1, x1 + tw, yl, yl + TH);
                d.T(new P2(x1, yl), TH, lab, Layers.Text, HA.Left, VA.Bottom); continue;
            }
            // numrat e prerjeve zënë gjithë hapësirën: emri një rresht mbi ta
            if (obst.Count > 0 && !Off(lx0)) { double yu = Math.Max(yl, Y(sp.Off) + 3.6), xu = xm - tw / 2; Mask(d, xu, xu + tw, yu, yu + TH); d.T(new P2(xu, yu), TH, lab, Layers.Text, HA.Left, VA.Bottom); continue; }
            // brenda cungut të murit / kolonës mbi tra: sfond i bardhë nën tekst
            if (obst.Any(o => lx0 < o.X1 && lx0 + tw > o.X0)) Mask(d, lx0, lx0 + tw, yl, yl + TH);
            if (hit.Count > 0) d.T(new P2(hit.Min() - 1.5, yl), TH, lab, Layers.Text, HA.Right, VA.Bottom);
            else d.T(new P2(xm, yl), TH, lab, Layers.Text, HA.Center, VA.Bottom);
        }
        // ---- kuotat e majës te nyjet kur trau ka pjerrësi ose kuota të ndryshme
        if (!ln.Flat)
            foreach (var sp in ln.Spans.Where(seg.HasSpan))
            {
                double f0 = sp.Left is { W: > 0 } ? sp.Face0 : sp.S0, f1 = sp.Right is { W: > 0 } ? sp.Face1 : sp.S1;
                double yt = Y(sp.Off) + 4.6;
                LevelTag(d, new P2(X(f0) + 1.2, yt), sp.TopAt(f0), HA.Left);
                if (sp.Sloped || sp.Right is null) LevelTag(d, new P2(X(f1) - 1.2, yt), sp.TopAt(f1), HA.Right);
            }
        // ---- prerjet: shenjat mbi tra, si Objekti D (numri pranë vijës së kuqe)
        // hapësira shumë e shkurtër: e njëjta prerje del një herë; dy prerje të ndryshme e marrin numrin nga jashtë
        var near = cutsHere.OrderBy(c => c.S).ToList(); double Wide(CutAt c) => TextMetrics.Width(cutNo(c.No).ToString(), 2.2, true) + 1.6;
        var once = new List<CutAt>(); foreach (var c in near) if (!once.Any(o => o.Span == c.Span && cutNo(o.No) == cutNo(c.No) && X(c.S) - X(o.S) < 2 * Wide(c))) once.Add(c);
        var lefts = new Dictionary<CutAt, bool>();
        for (int i = 0; i < once.Count; i++) lefts[once[i]] = !(i > 0 && X(once[i].S) - X(once[i - 1].S) < Wide(once[i])) && (NoLeft(once[i]) || i + 1 < once.Count && X(once[i + 1].S) - X(once[i].S) < Wide(once[i]));
        // numri djathtas i njërës dhe ai majtas i tjetrës nuk zënë dot të njëjtën hapësirë
        for (int i = once.Count - 2; i >= 0; i--)
            if (!lefts[once[i]] && lefts[once[i + 1]] && X(once[i + 1].S) - X(once[i].S) < Wide(once[i]) + Wide(once[i + 1]) - 0.8 && (i == 0 || X(once[i].S) - X(once[i - 1].S) >= Wide(once[i]))) lefts[once[i]] = true;
        foreach (var c in once)
        {
            double yc = Y(c.Span.Off);
            d.L(new P2(X(c.S), yc - 0.6), new P2(X(c.S), yc + 3.0), Layers.Bar);
            string no = cutNo(c.No).ToString(); bool left = lefts[c];
            d.T(new P2(X(c.S) + (left ? -0.7 : 0.7), yc + 0.6), 2.2, no, Layers.Bar, left ? HA.Right : HA.Left, VA.Bottom, 0, true);
        }

        // ---- poshtë trarit (si Objekti D): zinxhiri i zonave të stafave, krehri me një dhëmb për çdo stafë, "(nr) StØ8/10"
        var zones = new List<(double A, double B, double S0, double S1, string Nr, string T)>();
        var marks = new List<double> { seg.S0 };
        double prev = seg.S0;
        foreach (var sp in ln.Spans.Where(seg.HasSpan))
        {
            var runs = stirr.Where(x => x.Part == BeamPart.Stirrup && x.Comment.StartsWith($"z{sp.I}:"))
                            .Select(x => (Set: x, S0: Enumerable.Range(0, Math.Max(1, x.Count)).Min(i => x.Curve.Select(c => c + x.Offset(i)).Average(c => ln.SOf(c))),
                                                  S1: Enumerable.Range(0, Math.Max(1, x.Count)).Max(i => x.Curve.Select(c => c + x.Offset(i)).Average(c => ln.SOf(c)))))
                            .GroupBy(x => Math.Round(x.S0 / 5)).Select(q => (q.First().S0, q.Max(z => z.S1), Sets: q.Select(z => z.Set).ToList()))
                            .OrderBy(x => x.Item1).ToList();
            double f0 = sp.Left is null ? sp.S0 : sp.Face0, f1 = sp.Right is null ? sp.S1 : sp.Face1;
            if (f0 > prev + 1) marks.Add(f0);
            double Step(RebarSet x) => double.TryParse(x.Comment.Split(':') is { Length: 3 } cc ? cc[2] : Num.F(x.Spacing), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var vv) ? vv : x.Spacing;
            // kufiri i dy zonave: stafa e fundit e zonës më të dendur, e shkruar si te dritarja "Armimi" (BeamHand.Mark), që shifrat të jenë të njëjta
            // (dy zona me të njëjtat stafa dhe të njëjtin hap janë një zonë te dritarja: këtu ndahen në mes, që trau simetrik të dalë simetrik)
            double Border(int i)
            {
                var (u, v) = (runs[i - 1], runs[i]); double su = Step(u.Sets[0]), sv = Step(v.Sets[0]);
                return su == sv && BeamHand.LoopKey(u.Sets) == BeamHand.LoopKey(v.Sets) ? Num.Round((u.Item2 + v.S0) / 2, 10) : su <= sv ? BeamHand.Mark(u.Item2, v.S0, f0) : BeamHand.Mark(v.S0, u.Item2, f1);
            }
            for (int i = 0; i < runs.Count; i++)
            {
                double a = i == 0 ? f0 : Border(i);
                double b = i == runs.Count - 1 ? f1 : Border(i + 1);
                if (i > 0) marks.Add(a);
                var set = runs[i].Sets[0];
                double sv = Step(set);
                string nrs = string.Join("+", runs[i].Sets.Select(z => z.Mark).Distinct());
                zones.Add((a, b, runs[i].S0, runs[i].Item2, nrs, $"StØ{Num.F(set.Dia)}/{Num.F(sv / 10, "0.#")}"));
            }
            marks.Add(f1);
            prev = f1;
        }
        if (marks[^1] < seg.S1 - 1) marks.Add(seg.S1);
        marks = marks.Distinct().OrderBy(v => v).ToList();
        double yZ = yBot - 0.6;
        for (int i = 0; i + 1 < marks.Count; i++)
            if (marks[i + 1] - marks[i] > 5) d.Add(new Dim(new P2(X(marks[i]), yZ), new P2(X(marks[i + 1]), yZ), -3.6, es, Layers.Dim));
        // krehri: shpina në çdo zonë dhe një dhëmb për çdo stafë
        double yComb = yBot - 8.6;
        foreach (var z in zones)
        {
            var inZone = stS.Where(s => s >= z.S0 - 1 && s <= z.S1 + 1).ToList();
            if (inZone.Count == 0) continue;
            d.L(new P2(X(inZone.Min()) - 0.3, yComb), new P2(X(inZone.Max()) + 0.3, yComb), Layers.Thin);
            foreach (var s in inZone) d.L(new P2(X(s), yComb), new P2(X(s), yComb + 1.6), Layers.Thin);
        }
        // etiketat "(nr) StØ8/10" nën krehër, në rreshta pa mbivendosje; e zhvendosura merr vijë udhëzuese
        var labels = zones.Select(z => ((X(z.A) + X(z.B)) / 2, z.Nr, z.T)).ToList();
        var hang = stirr.Where(x => x.Part == BeamPart.Hanger && seg.Has(ln.SOf(x.Curve[0]))).OrderBy(x => ln.SOf(x.Curve[0])).ToList();
        var clusters = new List<List<RebarSet>>();
        foreach (var x in hang)
            if (clusters.Count > 0 && ln.SOf(x.Curve[0]) - ln.SOf(clusters[^1][^1].Curve[0]) < 800) clusters[^1].Add(x); else clusters.Add(new() { x });
        foreach (var grp in clusters)
        {
            int n = grp.Sum(x => x.Count);
            double xs = X(grp.Average(x => ln.SOf(x.Curve[0]) + ln.Run(x) / 2));
            labels.Add((xs, grp.First().Mark, $"{n}StØ{Num.F(grp.First().Dia)} varëse"));
        }
        double yL0 = yComb - 1.2;
        var rowEnds = new List<double>();
        foreach (var (x, nr, t) in labels.OrderBy(z => z.Item1))
        {
            var nrv = nr.Split('+').Select(q => int.TryParse(q, out int v) ? v : 0).Where(v => v > 0).ToList();
            double bw = Math.Max(1, nrv.Count) * 3.9;
            double w = bw + 0.4 + TextMetrics.Width(t, 1.8) + 1.5;
            int row = 0;
            while (row < rowEnds.Count && rowEnds[row] > x - w / 2) row++;
            if (row == rowEnds.Count) rowEnds.Add(double.MinValue);
            rowEnds[row] = x + w / 2;
            double y = yL0 - row * 3.4 - 1.7;
            double x0 = x - w / 2 + 0.75;
            for (int b = 0; b < nrv.Count; b++) d.Bubble(new P2(x0 + 1.8 + b * 3.9, y), nrv[b], 1.8);
            d.T(new P2(x0 + bw + 0.4, y), 1.8, t, Layers.Text, HA.Left, VA.Middle);
            if (row > 0) d.L(new P2(x, y + 1.9), new P2(x, yComb - 0.2), Layers.Thin);
        }
        double yBelow = yL0 - Math.Max(1, rowEnds.Count) * 3.4 - 1.0;

        // ---- copat: çfarë vizatohet në këtë rresht (copat e shkurtra përtej ndarjes shkojnë të plota në rreshtin fqinj)
        var win = new Dictionary<Piece, (double Lo, double Hi)>(ReferenceEqualityComparer.Instance);
        foreach (var pc in pcs) if (Win(pc, seg) is { } w) win[pc] = w;
        (double Lo, double Hi) W(Piece q) => win[q];

        // ---- copat poshtë: shkallë-shkallë (copa e parë më afër trarit), pastaj shtesat dhe anësoret
        var bot = pcs.Where(x => x.Part == BeamPart.BotCont && win.ContainsKey(x)).OrderBy(x => x.A).ToList();
        var bot2 = pcs.Where(x => x.Part == BeamPart.BotLayer2 && win.ContainsKey(x)).OrderBy(x => x.A).ToList();
        var botX = pcs.Where(x => x.Part == BeamPart.BotExtra && win.ContainsKey(x)).OrderBy(x => x.A).ToList();
        var side = pcs.Where(x => x.Part == BeamPart.Side && win.ContainsKey(x)).OrderBy(x => x.A).ToList();
        List<Piece> Fits(string part) => pcs.Where(x => x.Part == part && win.ContainsKey(x)).OrderBy(x => x.A).ToList();
        // vijat vertikale që kalojnë nëpër rreshta: akset dhe skajet e copave që mbivendosen
        // kuotat e inxhinierit nga dritarja "Armimi": rreshta të vet jashtë shufrave
        var (note, notes) = BeamNotes.Of(p, g, r); var dimT = note.Rows(notes, true, seg.Share); var dimB = note.Rows(notes, false, seg.Share);
        List<double> Verts(IEnumerable<Piece> q) => ln.Supports.Select(x => X(x.S)).Concat(q.SelectMany(x => new[] { X(x.A), X(x.B) }))
            .Concat((q.Any(x => x.Part is BeamPart.TopCont or BeamPart.TopLayer2) ? dimT : dimB).SelectMany(o => o).SelectMany(o => new[] { X(o.A), X(o.B) })).ToList();
        // kuota e mbivendosjes me copën para saj, në rreshtin e copës
        (double, double)? LapOf(Piece pc, params List<Piece>[] seqs)
        {
            foreach (var q in seqs) if (q.IndexOf(pc) is var i && i > 0 && LapWith(q, i) is var j && j >= 0 && pc.A >= W(pc).Lo - 0.5 && q[j].B <= W(q[j]).Hi + 0.5) return (X(pc.A), X(q[j].B));
            return null;
        }
        double yb0 = yBelow - 3.6;
        var botRows = new List<List<Piece>>();
        foreach (var pc in bot.Concat(bot2)) botRows.Add(new() { pc });
        Pack(botRows, botX, X, W, false); Pack(botRows, Fits(BeamPart.BotFit), X, W, true); Pack(botRows, side, X, W, true);
        for (int i = 0; i < botRows.Count; i++)
            foreach (var pc in botRows[i]) PieceRow(d, pc, yb0 - i * RowP, X, k, +1, seg, W(pc), Verts(bot.Concat(bot2)), LapOf(pc, bot, bot2));
        LapDims(d, bot, i => yb0 - i * RowP, X, es, W); LapDims(d, bot2, i => yb0 - (bot.Count + i) * RowP, X, es, W);
        double yAx = yb0 - Math.Max(1, botRows.Count) * RowP + 1.0, yDimB = yAx - 2.0; yAx -= dimB.Count * RowDim;

        // ---- copat sipër: shkallë-shkallë (copa e fundit më afër trarit), shtesat sipër tyre
        var top = pcs.Where(x => x.Part == BeamPart.TopCont && win.ContainsKey(x)).OrderBy(x => x.A).ToList();
        var top2 = pcs.Where(x => x.Part == BeamPart.TopLayer2 && win.ContainsKey(x)).OrderBy(x => x.A).ToList();
        var topX = pcs.Where(x => x.Part == BeamPart.TopExtra && win.ContainsKey(x)).OrderBy(x => x.A).ToList();
        double yt0 = yUp + Leg + 2.0;
        var topRows = new List<List<Piece>>();
        for (int i = top.Count - 1; i >= 0; i--) topRows.Add(new() { top[i] });
        for (int i = top2.Count - 1; i >= 0; i--) topRows.Add(new() { top2[i] });
        Pack(topRows, topX, X, W, true); Pack(topRows, Fits(BeamPart.TopFit), X, W, true);
        // rreshti i parë mbi tra: vend edhe për gjatësinë që del nën kuotën e mbivendosjes
        if (topRows.Count > 0 && topRows[0].Any(pc => pc.Part != BeamPart.TopExtra && LapOf(pc, top, top2) is { } lp && UnderLap(lp, X(Math.Max(pc.A, W(pc).Lo)), X(Math.Min(pc.B, W(pc).Hi)), TextMetrics.Width(Num.Cm(pc.B - pc.A), 1.8)))) yt0 += 3;
        for (int i = 0; i < topRows.Count; i++)
            foreach (var pc in topRows[i]) PieceRow(d, pc, yt0 + i * RowP, X, k, -1, seg, W(pc), Verts(top.Concat(top2)), LapOf(pc, top, top2));
        LapDims(d, top, i => yt0 + (top.Count - 1 - i) * RowP, X, es, W); LapDims(d, top2, i => yt0 + (top.Count + top2.Count - 1 - i) * RowP, X, es, W);
        // shtesat: kuota nga aksi deri te skajet e shufrës
        for (int i = 0; i < topRows.Count; i++)
            foreach (var pc in topRows[i].Where(q => q.Part == BeamPart.TopExtra))
                ExtraDims(d, pc, yt0 + i * RowP, ln, X, es, W(pc));
        for (int i = 0; i < botRows.Count; i++)
            foreach (var pc in botRows[i].Where(q => q.Part == BeamPart.BotExtra))
                ExtraDims(d, pc, yb0 - i * RowP, ln, X, es, W(pc));
        double yTop = yt0 + Math.Max(1, topRows.Count) * RowP;

        // ---- akset: rrathët sipër dhe poshtë, vija pikë-vijë nëpër gjithë pamjen, zinxhiri i akseve
        double yBubT = yTop + 3.5 + dimT.Count * RowDim, yBubB = yAx - 9.0;
        NoteDims(d, dimT, i => yTop + 1.0 + i * RowDim, X, es, ln, s => RowOf(topRows, s, i => yt0 + i * RowP) ?? yUp + 0.6);
        NoteDims(d, dimB, i => yDimB - i * RowDim, X, es, ln, s => RowOf(botRows, s, i => yb0 - i * RowP) ?? yBelow);
        var axes = ln.Supports.Where(s => (s.Grid.Length > 0 || s.Kind != SupportKind.None) && seg.Has(s.S)).ToList();
        foreach (var s in axes)
        {
            double x = X(s.S);
            d.L(new P2(x, yBubB + 3.0), new P2(x, yBubT - 3.0), Layers.Grid);
            string name = s.Grid.Length > 0 ? s.Grid : "";
            if (name.Length > 0)
            {
                d.GridBubble(new P2(x, yBubT), name, 3.0);
                d.GridBubble(new P2(x, yBubB), name, 3.0);
            }
        }
        var ax = new List<double> { seg.S0 };
        ax.AddRange(axes.Select(s => s.S));
        ax.Add(seg.S1);
        ax = ax.Distinct().OrderBy(v => v).ToList();
        for (int i = 0; i + 1 < ax.Count; i++)
            if (ax[i + 1] - ax[i] > 5) d.Add(new Dim(new P2(X(ax[i]), yAx), new P2(X(ax[i + 1]), yAx), -2.0, es, Layers.Dim));

        if (title is null) return d;
        // ---- kuotat e niveleve në skajin djathtas (të gjitha katet e grupit), vetëm te rreshti i parë
        double xl = Math.Max(xEnd + 7, past + 2.6);   // emri i konsolit të shkurtër mund të dalë përtej skajit
        var lvs = g.Lines.OrderBy(l => l.Z).DistinctBy(l => (Math.Round(l.Z), l.Level)).ToList();
        // shumë kate: lista ngjitet deri te copat sipër; aty del djathtas shënimit "vazhdon poshtë"
        if (!seg.Last && 3.0 + lvs.Count * 2.9 > yt0 - 2.0) xl += 1.5 + TextMetrics.Width("→ vazhdon poshtë", 1.8);
        d.Add(new PLine(new[] { new P2(xl, 0), new P2(xl - 1.1, 2.2), new P2(xl + 1.1, 2.2) }, true, Layers.Text));
        d.Add(new Hatch(new[] { new P2(xl, 0), new P2(xl - 1.1, 2.2), new P2(xl, 2.2) }, Layers.Text));
        double yy = 3.0;
        foreach (var l in lvs)
        {
            d.T(new P2(xl + 1.8, yy), 2.0, $"{Num.Level(l.Z)}  {l.Level}", Layers.Text, HA.Left, VA.Bottom);
            yy += 2.9;
        }
        // ---- titulli
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 9.5), title, ln.Flat ? $"SH. 1:{es}" : $"SH. 1:{es}  (pamje e shtrirë përgjatë aksit)", 3.5);
        string levels = string.Join(", ", g.Lines.OrderBy(l => l.Z).Select(l => l.Level).Distinct());
        d.T(new P2(e.MinX, e.MaxY + 2.5), 2.2, g.Count > 1 ? $"{levels} – {g.Count} copë" : levels, Layers.Text, HA.Left, VA.Bottom);
        return d;
    }

    /// <summary>
    /// Pjesa e copës që vizatohet jashtë trarit në rreshtin <paramref name="seg"/> (kufijtë e prerjes; ∞ = pa prerje), ose null kur
    /// copa vizatohet në rreshtin fqinj. Te ndarja: copa që del përtej me më pak se <see cref="Snap"/> vizatohet e tëra në rreshtin
    /// ku ka pjesën më të madhe; copa e gjatë në të dyja anët pritet te aksi, me shënimin e vazhdimit.
    /// </summary>
    static (double Lo, double Hi)? Win(Piece pc, Seg seg)
    {
        double lo = double.NegativeInfinity, hi = double.PositiveInfinity;
        if (!seg.First)
        {
            double c = seg.S0;
            if (pc.B <= c + 0.5) return null;
            if (pc.A < c - 0.5)
            {
                double L = c - pc.A, R = pc.B - c;
                if (L < Snap && R < Snap) { if ((pc.A + pc.B) / 2 < c) return null; }
                else if (R < Snap) return null;
                else if (L >= Snap) lo = c;
            }
        }
        if (!seg.Last)
        {
            double c = seg.S1;
            if (pc.A >= c - 0.5) return null;
            if (pc.B > c + 0.5)
            {
                double L = c - pc.A, R = pc.B - c;
                if (L < Snap && R < Snap) { if ((pc.A + pc.B) / 2 >= c) return null; }
                else if (L < Snap) return null;
                else if (R >= Snap) hi = c;
            }
        }
        return (lo, hi);
    }

    /// <summary>Copat shtesë në rreshtat ekzistues ku ka vend (me hapësirë për etiketën), përndryshe rresht i ri.</summary>
    static void Pack(List<List<Piece>> rows, List<Piece> pcs, Func<double, double> X, Func<Piece, (double Lo, double Hi)> win, bool after = false)
    {
        int start = after ? rows.Count : 0;
        // shtrirja e copës bashkë me etiketën dhe shënimet e vazhdimit (si te PieceRow), me 3 mm hapësirë
        (double L, double R) Ext(Piece q)
        {
            var w = win(q);
            double x0 = X(Math.Max(q.A, w.Lo)), x1 = X(Math.Min(q.B, w.Hi));
            bool c0 = q.A < w.Lo - 0.5, c1 = q.B > w.Hi + 0.5;
            double lx = LabelLeft(q, x0, x1, c0, c1);
            return (Math.Min(x0 - (c0 ? 18 : 0), lx - 5) - 3, Math.Max(x1 + (c1 ? 18 : 0), lx + TextMetrics.Width(LabelOf(q), TH)) + 3);
        }
        foreach (var pc in pcs)
        {
            var me = Ext(pc);
            bool Free(List<Piece> rw) => rw.All(o => { var oe = Ext(o); return me.R < oe.L || me.L > oe.R; });
            int i = start;
            while (i < rows.Count && !Free(rows[i])) i++;
            if (i == rows.Count) rows.Add(new());
            rows[i].Add(pc);
        }
    }

    /// <summary>
    /// Skaji i majtë i tekstit të etiketës: në mes të pjesës së dukshme; te copa e prerë nga ndarja, brenda pjesës
    /// (pranë aksit të ndarjes), që të mos bjerë mbi shënimin e vazhdimit. Te shufra e shkurtër me këmbë që ngrihet, numri i saj nis pas këmbës.
    /// </summary>
    static double LabelLeft(Piece pc, double x0, double x1, bool cut0, bool cut1)
    {
        double tw = TextMetrics.Width(LabelOf(pc), TH), lx = (x0 + x1) / 2 - tw / 2;
        if (cut0) lx = Math.Max(lx, x0 + 4.5);
        if (cut1) lx = Math.Min(lx, x1 - tw - 1.0);
        var c = pc.Row ?? pc.Curve; if (c.Count < 2) return lx; bool up0 = !cut0 && c[0].Z > c[1].Z + 1, up1 = !cut1 && c[^1].Z > c[^2].Z + 1;
        if (up1) lx = Math.Min(lx, x1 - tw - 0.8); if (up0) lx = Math.Max(lx, x0 + 0.8 + 4.5);
        return lx;
    }

    static string LabelOf(Piece pc) => $"{pc.N}Ø{Num.F(pc.Dia)} L={Num.Cm(pc.Len)}" + (pc.Part == BeamPart.Side ? " anësore" : BeamPart.IsFit(pc.Part) ? " montimi" : "");

    /// <summary>
    /// Një copë në rreshtin e saj: vija e kuqe me kthimet (skematike, me gjatësinë e shkruar), sipër "(nr) nØd L=…",
    /// poshtë gjatësia e pjesës së drejtë. dir = −1 kthimet poshtë (sipër trarit), +1 lart (poshtë trarit).
    /// </summary>
    static void PieceRow(Drawing d, Piece pc, double y, Func<double, double> X, double k, int dir, Seg seg, (double Lo, double Hi) w, IReadOnlyList<double> verts, (double X0, double X1)? lap = null)
    {
        // pjesa horizontale: kuota më e shpeshtë e kurbës (te trau i pjerrët forma e vërtetë)
        var cur = pc.Row ?? pc.Curve;
        double zh = cur.Zip(cur.Skip(1)).Where(q => Math.Abs(q.First.Z - q.Second.Z) < 1).Select(q => q.First.Z).DefaultIfEmpty(cur[0].Z).First();
        P2 Pt((double S, double Z) c)
        {
            double dz = c.Z - zh;
            double yy = Math.Abs(dz) < 1 ? y : y + Math.Sign(dz) * Math.Clamp(Math.Abs(dz) * k, 1.5, Leg);
            return new P2(X(c.S), yy);
        }
        foreach (var cl in Clip(cur, w.Lo, w.Hi))
            d.Add(new PLine(cl.Select(Pt).ToList(), false, pc.Part == BeamPart.Side ? Layers.BarThin : Layers.Bar));
        // kthimet: gjatësia në cm pranë këmbës (vetëm ato brenda pjesës; jo te thyerjet 1:6 dhe përkuljet në mes)
        for (int i = 0; i + 1 < cur.Count; i++)
        {
            double dz = cur[i + 1].Z - cur[i].Z, ds = cur[i + 1].S - cur[i].S;
            if (Math.Abs(dz) < 1 || cur[i].S < w.Lo - 0.5 || cur[i].S > w.Hi + 0.5) continue;
            if ((i > 0 && i + 2 < cur.Count) || Math.Abs(ds) > Math.Abs(dz)) continue;
            dz = Math.Sqrt(dz * dz + ds * ds);
            var a = Pt(cur[i]); var b = Pt(cur[i + 1]);
            bool atStart = i == 0;
            var m = (a + b) / 2;
            d.T(new P2(m.X + (atStart ? -0.6 : 0.6), m.Y), 1.6, Num.Cm(Math.Abs(dz)), Layers.Text, HA.Center, atStart ? VA.Bottom : VA.Top, Math.PI / 2);
        }
        // copa që kalon ndarjen: e prerë te aksi, me shënimin ku vazhdon
        bool cut0 = pc.A < w.Lo - 0.5, cut1 = pc.B > w.Hi + 0.5;
        double x0 = X(Math.Max(pc.A, w.Lo)), x1 = X(Math.Min(pc.B, w.Hi)), xm = (x0 + x1) / 2;
        if (cut0) ContMark(d, new P2(x0, y), -1, seg.SheetStart ? "fleta e mëparshme" : "nga rreshti sipër");
        if (cut1) ContMark(d, new P2(x1, y), +1, seg.SheetEnd ? "fleta tjetër" : "vazhdon poshtë");
        // etiketa sipër vijës
        var lab = LabelOf(pc);
        double lx = LabelLeft(pc, x0, x1, cut0, cut1), lw = TextMetrics.Width(lab, TH);
        lx = Clear(lx, 4.6, lw, x0, x1, verts);
        // trau fare i shkurtër: teksti më i gjatë se shufra do të binte mbi këmbët që ngrihen – del djathtas shufrës, ku rreshti është bosh
        // (bashkë me rrethin e numrit, që të mos bjerë mbi masën e këmbës së majtë)
        if (dir > 0 && !cut0 && !cut1 && lw + 2 + 2 * 3.6 > x1 - x0 && x0 <= X(seg.S0) + 3 && x1 >= X(seg.S1) - 3) lx = x1 + 2.6 + 4.6;
        d.Bubble(new P2(lx - 2.6, y + 1.0 + TH / 2), pc.Nr, 1.9);
        d.T(new P2(lx, y + 1.0), TH, lab, Layers.Text, HA.Left, VA.Bottom);
        // gjatësia e pjesës së drejtë poshtë vijës (shtesat kanë kuotat nga aksi)
        if (pc.Part is not (BeamPart.TopExtra or BeamPart.BotExtra))
        {
            string len = Num.Cm(pc.B - pc.A); double tw = TextMetrics.Width(len, 1.8);
            double tx = Clear(xm - tw / 2, 0, tw, x0, x1, verts), ty = y - 0.8;
            // copa e shkurtër nën kuotën e mbivendosjes: gjatësia del te pjesa e lirë pas saj; kur s'ka vend, nën vijën e kuotës
            if (lap is { } q && Math.Abs((q.X0 + q.X1) / 2 - tx - tw / 2) < tw / 2 + 3.2)
            {
                if (x1 - q.X1 >= tw + 0.5) tx = (q.X1 + x1 - tw) / 2; else ty = y - 3.4 - 0.7;
            }
            d.T(new P2(tx, ty), 1.8, len, Layers.Text, HA.Left, VA.Top);
        }
    }

    /// <summary>Gjatësia e copës nuk ka vend pas kuotës së mbivendosjes: del nën vijën e asaj kuote.</summary>
    static bool UnderLap((double X0, double X1) q, double x0, double x1, double tw) => Math.Abs((q.X0 + q.X1 - x0 - x1) / 2) < tw / 2 + 3.2 && x1 - q.X1 < tw + 0.5;

    /// <summary>
    /// Skaji i majtë i një teksti mbi shufrën x0..x1 (me vend para tij për numrin), i zhvendosur sa pak të duhet që vijat
    /// vertikale (akset, skajet e mbivendosjeve) të mos e presin.
    /// </summary>
    static double Clear(double lx, double before, double w, double x0, double x1, IReadOnlyList<double> verts)
    {
        int Hit(double q) => verts.Count(v => v > q - before - 1 && v < q + w + 1);
        double best = lx; int cost = Hit(lx);
        for (double s = 1; cost > 0 && (lx - s - before >= x0 || lx + s + w <= x1); s += 1)
            foreach (var q in new[] { lx - s, lx + s })
                if (q - before >= x0 && q + w <= x1 && Hit(q) is var c && c < cost) { best = q; cost = c; }
        return best;
    }

    /// <summary>Kuota e majës së trarit: trekëndësh i vogël mbi vijë dhe "+3.20".</summary>
    static void LevelTag(Drawing d, P2 at, double z, HA ha)
    {
        double x = at.X, y = at.Y;
        double tx = ha == HA.Left ? x + 1.6 : x - 1.6;
        d.Add(new PLine(new[] { new P2(tx, y - 1.4), new P2(tx - 0.8, y), new P2(tx + 0.8, y) }, true, Layers.Text));
        d.T(new P2(ha == HA.Left ? tx + 1.2 : tx - 1.2, y - 0.2), 1.8, Num.Level(z), Layers.Text, ha, VA.Bottom);
    }

    /// <summary>
    /// Copa para kësaj me të cilën mbivendoset (−1: asnjë). Shufrat paralele të së njëjtës pjesë, me gjatësi pak të ndryshme (kolona e pjerrët), nuk janë
    /// mbivendosje.
    /// </summary>
    static int LapWith(List<Piece> seq, int i)
    {
        for (int j = i - 1; j >= 0; j--)
            if (Math.Min(seq[j].B, seq[i].B) - seq[i].A is var o && o >= 5 && o < 0.6 * Math.Min(seq[j].B - seq[j].A, seq[i].B - seq[i].A)) return j;
        return -1;
    }

    /// <summary>Mbivendosjet e copave njëpasnjëshme (rreshti i copës së dytë), me vijë të hollë nga skaji i copës së parë.</summary>
    static void LapDims(Drawing d, List<Piece> seq, Func<int, double> yOf, Func<double, double> X, int es, Func<Piece, (double Lo, double Hi)> win)
    {
        for (int i = 1; i < seq.Count; i++)
        {
            int j = LapWith(seq, i); if (j < 0) continue; double a = seq[i].A, b = seq[j].B;
            if (a < win(seq[i]).Lo - 0.5 || b > win(seq[j]).Hi + 0.5) continue;
            // copat në kuota të ndryshme (ndryshimi i lartësisë së trarit) ankorohen në mbështetje: nuk është mbivendosje
            if (Math.Abs(Flat(seq[i]) - Flat(seq[j])) > 2 * seq[i].Dia + 10) continue;
            double y1 = yOf(i), y0 = yOf(j);
            // vija e skajit të copës së parë deri te rreshti i copës së dytë
            d.L(new P2(X(b), y0), new P2(X(b), y1), Layers.Thin);
            d.L(new P2(X(a), y0), new P2(X(a), y1), Layers.Thin);
            d.Add(new Dim(new P2(X(a), y1), new P2(X(b), y1), -3.4, es, Layers.Dim));
        }
    }

    /// <summary>Hapi i rreshtave të kuotave të inxhinierit (mm në fletë).</summary>
    const double RowDim = 5.0;
    /// <summary>Rreshti (y) i copës që fillon ose mbaron te s; null kur aty nuk ka skaj shufre.</summary>
    static double? RowOf(List<List<Piece>> rows, double s, Func<int, double> y) { for (int i = 0; i < rows.Count; i++) if (rows[i].Any(q => Math.Abs(q.A - s) < 15 || Math.Abs(q.B - s) < 15)) return y(i); return null; }
    /// <summary>Kuotat e inxhinierit: vija zgjatëse nga skaji i shufrës (përndryshe nga trau), e ndërprerë te shkrimet, dhe rreshti i kuotave.</summary>
    static void NoteDims(Drawing d, List<List<(BeamDim N, double A, double B)>> rows, Func<int, double> yOf, Func<double, double> X, int es, BeamLine ln, Func<double, double> from)
    {
        if (rows.Count == 0) return; var axes = ln.Supports.Select(z => X(z.S)).ToList(); var texts = new List<Box>(); foreach (var t in d.Items) if (t is Text x) { var b = Box.Empty; x.Extend(ref b); texts.Add(b.Inflate(0.4)); } else if (t is Dim q) texts.Add(q.TextBox.Inflate(0.3)); else if (t is Circle c) texts.Add(new Box(c.C.X - c.R, c.C.Y - c.R, c.C.X + c.R, c.C.Y + c.R));
        // një vijë zgjatëse për çdo vend, deri te rreshti më i largët ku duhet
        foreach (var g in rows.SelectMany((q, i) => q.SelectMany(o => new[] { (S: o.A, I: i), (S: o.B, I: i) })).GroupBy(o => Math.Round(X(o.S), 2))) { double s = g.First().S; foreach (var (a, b) in Edit.BeamBench.Gaps(X(s), from(s), yOf(g.Max(o => o.I)), texts)) d.L(new P2(X(s), a), new P2(X(s), b), Layers.Thin); }
        for (int i = 0; i < rows.Count; i++)
        {
            double y = yOf(i); var l = rows[i].OrderBy(q => q.A).Select(q => new Dim(new P2(X(q.A), y - 1.2), new P2(X(q.B), y - 1.2), 1.2, es, Layers.Dim)).Select(q => q with { Shift = Edit.BeamBench.Aside(q.A.X, q.B.X, TextMetrics.Width(q.Value, q.TextH), axes) }).ToList(); int n0 = d.Items.Count; d.DimRow(l); l = d.Items.Skip(n0).OfType<Dim>().ToList(); texts.AddRange(l.Select(q => q.TextBox));
        }
    }

    /// <summary>Kuota (z) e pjesës horizontale të copës.</summary>
    static double Flat(Piece pc) =>
        pc.Curve.Zip(pc.Curve.Skip(1)).Where(q => Math.Abs(q.First.Z - q.Second.Z) < 1).Select(q => q.First.Z).DefaultIfEmpty(pc.Curve[0].Z).First();

    /// <summary>Shtesat: kuota nga skaji i shufrës te aksi më i afërt brenda saj (si Objekti D "140 | 140").</summary>
    static void ExtraDims(Drawing d, Piece pc, double y, BeamLine ln, Func<double, double> X, int es, (double Lo, double Hi) w)
    {
        var inside = ln.Supports.Where(s => s.S > pc.A + 50 && s.S < pc.B - 50 && s.S >= w.Lo - 0.5 && s.S <= w.Hi + 0.5).Select(s => s.S).ToList();
        var pts = new List<double>();
        if (pc.A >= w.Lo - 0.5) pts.Add(pc.A);
        pts.AddRange(inside);
        if (pc.B <= w.Hi + 0.5) pts.Add(pc.B);
        for (int i = 0; i + 1 < pts.Count; i++)
            d.Add(new Dim(new P2(X(pts[i]), y), new P2(X(pts[i + 1]), y), -3.4, es, Layers.Dim));
    }

    /// <summary>
    /// Kurba (s, z) e prerë te [lo, hi]: segmentet horizontale shkurtohen, kthimet jashtë pjesës hiqen.
    /// Pa kufij (pjesa e vetme) kthehet e plotë.
    /// </summary>
    /// <summary>Sfond i bardhë nën tekstin që bie mbi hekura (x0..x1, y0..y1 me 0.4 mm hapësirë).</summary>
    static void Mask(Drawing d, double x0, double x1, double y0, double y1) =>
        d.Add(new Hatch(new List<P2> { new(x0 - 0.4, y0 - 0.3), new(x1 + 0.4, y0 - 0.3), new(x1 + 0.4, y1 + 0.3), new(x0 - 0.4, y1 + 0.3) }, Layers.PlanMask));

    /// <summary>Lartësia e cungut të kolonës / murit mbi tra në prerje (mm).</summary>
    const double PlantedSec = 300;

    /// <summary>Kolona / muri mbi tra që zë pikën s (±1 mm).</summary>
    internal static Planted? PlantedAt(BeamLine ln, double s) => ln.Planted.FirstOrDefault(z => s >= z.S0 - 1 && s <= z.S1 + 1);

    static bool IsTie(RebarSet x) => x.Shape is "stafe" or "C" or "kapak" or "rreth" or "spirale" || x.Part is "LD" or "SS" or "HS" or "H" or "HU";

    static P3 Centre(Element e) => e.Cat == Cat.Wall ? (e.P1 + e.P2) * 0.5 : (e.P1.Z <= e.P2.Z ? e.P1 : e.P2);

    /// <summary>
    /// Ankerat e kolonës / murit mbi tra (shufrat që fillojnë brenda traut) në pamjen e shtrirë (s, y): çdo shufër e bashkësisë.
    /// </summary>
    internal static List<List<(double S, double Z)>> PlantedBars(BeamLine ln, Planted pz)
    {
        var res = new List<List<(double S, double Z)>>();
        double top = ln.TopAt(pz.S);
        var seen = new HashSet<long>();
        foreach (var x in pz.E.Rebar.Where(x => !IsTie(x)))
            for (int i = 0; i < Math.Max(1, x.Count); i++)
            {
                var cur = x.Curve.Select(q => q + x.Offset(i)).ToList();
                if (cur.Min(q => q.Z) > top - 1) continue;
                var pts = cur.Select(q => (S: ln.SOf(q), Z: ln.YOf(q))).ToList();
                if (!seen.Add((long)Math.Round(pts.Average(q => q.S) / 5) * 100000 + (long)Math.Round(pts.Min(q => q.Z) / 5))) continue;
                res.Add(pts);
            }
        return res;
    }

    /// <summary>Polivija e prerë sipër kuotës y (pjesa poshtë saj).</summary>
    static List<List<(double S, double Z)>> ClipY(List<(double S, double Z)> cur, double yMax)
    {
        var res = new List<List<(double S, double Z)>>();
        List<(double S, double Z)>? run = null;
        for (int i = 0; i < cur.Count; i++)
        {
            bool inside = cur[i].Z <= yMax + 1e-6;
            if (i > 0)
            {
                var a = cur[i - 1]; var b = cur[i];
                bool ain = a.Z <= yMax + 1e-6;
                if (ain != inside && Math.Abs(b.Z - a.Z) > 1e-9)
                {
                    double t = (yMax - a.Z) / (b.Z - a.Z);
                    var m = (a.S + (b.S - a.S) * t, yMax);
                    if (ain) { run!.Add(m); res.Add(run); run = null; }
                    else run = new() { m };
                }
            }
            if (inside) (run ??= new()).Add(cur[i]);
        }
        if (run is { Count: > 1 }) res.Add(run);
        return res.Where(q => q.Count > 1).ToList();
    }

    static List<List<(double S, double Z)>> Clip(List<(double S, double Z)> cur, double lo, double hi)
    {
        var res = new List<List<(double S, double Z)>>();
        if (double.IsNegativeInfinity(lo) && double.IsPositiveInfinity(hi)) { res.Add(cur); return res; }
        List<(double S, double Z)>? run = null;
        for (int i = 0; i + 1 < cur.Count; i++)
        {
            var a = cur[i]; var b = cur[i + 1];
            if (Math.Max(a.S, b.S) < lo - 0.5 || Math.Min(a.S, b.S) > hi + 0.5) { run = null; continue; }
            (double S, double Z) A = a, B = b;
            if (Math.Abs(b.S - a.S) > 0.5)
            {
                double sa = Math.Clamp(a.S, lo, hi), sb = Math.Clamp(b.S, lo, hi);
                A = (sa, a.Z + (b.Z - a.Z) * (sa - a.S) / (b.S - a.S));
                B = (sb, a.Z + (b.Z - a.Z) * (sb - a.S) / (b.S - a.S));
                if (Math.Abs(sb - sa) < 0.5) { run = null; continue; }
            }
            if (run is null || Math.Abs(run[^1].S - A.S) > 0.5 || Math.Abs(run[^1].Z - A.Z) > 0.5) { run = new() { A }; res.Add(run); }
            run.Add(B);
        }
        return res.Where(q => q.Count > 1).ToList();
    }

    /// <summary>Skaji i copës te ndarja e rreshtave ose e fletëve: vija e ndërprerjes dhe ku vazhdon.</summary>
    static void ContMark(Drawing d, P2 at, int side, string text)
    {
        d.L(new P2(at.X - 0.6, at.Y - 1.0), new P2(at.X + 0.6, at.Y + 1.0), Layers.Thin);
        d.T(new P2(at.X + side * 1.4, at.Y), 1.6, side > 0 ? $"→ {text}" : $"{text} ←", Layers.Text, side > 0 ? HA.Left : HA.Right, VA.Middle);
    }

    /// <summary>Vija e ndërprerjes horizontale (zigzag) në skajin e kolonës së prerë.</summary>
    static void HBreak(Drawing d, P2 a, P2 b)
    {
        var m = (a + b) / 2;
        d.Add(new PLine(new[] { new P2(a.X - 0.8, a.Y), new P2(m.X - 0.6, a.Y), new P2(m.X - 0.2, a.Y + 0.8), new P2(m.X + 0.2, a.Y - 0.8), new P2(m.X + 0.6, a.Y), new P2(b.X + 0.8, b.Y) }, false, Layers.Thin));
    }

    // ================================================================== prerjet

    /// <summary>Prerjet e linjës: te zona e mbështetjes majtas (0.15·ln nga faqja, ≤ 60 cm), në mes dhe te e djathta; të njëjtat marrin një numër.</summary>
    static List<CutAt> Cuts(VkProject p, BeamGroup g, Urim r)
    {
        var ln = g.Rep;
        var res = new List<CutAt>();
        var sig = new List<string>();
        foreach (var sp in ln.Spans)
        {
            // një prerje te çdo mbështetje (ana majtas e saj, përveç së parës) dhe një në mes të çdo hapësire
            double off = Math.Min(0.15 * sp.Ln, 600);
            var at = new List<double>();
            if (sp.Left is not null && sp == ln.Spans[0]) at.Add(sp.Face0 + off);
            var pl = ln.Planted.Where(z => z.S > sp.Face0 + 1 && z.S < sp.Face1 - 1).Select(z => z.S).ToList();
            if (pl.Count > 0) at.AddRange(pl); else at.Add(sp.Mid);
            if (sp.Right is not null) at.Add(sp.Face1 - off);
            if (sp.Cantilever) at = new() { sp.Left is not null ? sp.Face0 + off : sp.Face1 - off };
            foreach (var s in at)
            {
                string key = Signature(ln, sp, s);
                int no = sig.IndexOf(key);
                if (no < 0) { sig.Add(key); no = sig.Count - 1; }
                res.Add(new CutAt(s, sp, no + 1));
            }
        }
        return res;
    }

    /// <summary>Shufrat në prerjen s: (pozicioni, Ø, v, z) për çdo shufër që e kalon.</summary>
    internal static List<(int Nr, string Part, double Dia, double V, double Z)> BarsAt(BeamLine ln, double s)
    {
        var res = new List<(int, string, double, double, double)>();
        foreach (var x in ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part)))
        {
            int nr = int.TryParse(x.Mark, out var v) ? v : 0;
            for (int i = 0; i < Math.Max(1, x.Count); i++)
            {
                var c = x.Curve.Select(q => q + x.Offset(i)).ToList();
                for (int j = 0; j + 1 < c.Count; j++)
                {
                    double sa = ln.SOf(c[j]), sb = ln.SOf(c[j + 1]);
                    if (Math.Abs(sb - sa) < 1 || s < Math.Min(sa, sb) - 0.5 || s > Math.Max(sa, sb) + 0.5) continue;
                    double t = (s - sa) / (sb - sa);
                    var q = c[j] + (c[j + 1] - c[j]) * t;
                    res.Add((nr, x.Part, x.Dia, ln.VOf(q), ln.ZRel(q)));
                    break;
                }
            }
        }
        return res;
    }

    /// <summary>Stafat që veprojnë në prerjen s: bashkësitë e vargut më të afërt në hapësirë (një për lak).</summary>
    static List<RebarSet> StirrupsAt(BeamLine ln, BeamSpan sp, double s)
    {
        var sets = ln.Rebar.Where(x => x.Part == BeamPart.Stirrup && x.Comment.StartsWith($"z{sp.I}:")).ToList();
        if (sets.Count == 0) return sets;
        double Dist(RebarSet x)
        {
            double a = ln.SOf(x.Curve[0]), b = a + ln.Run(x);
            double lo = Math.Min(a, b), hi = Math.Max(a, b);
            return s < lo ? lo - s : s > hi ? s - hi : 0;
        }
        double best = sets.Min(Dist);
        return sets.Where(x => Math.Abs(Dist(x) - best) < 1).ToList();
    }

    /// <summary>Një stafë për çdo vend në prerje: stafat e brendshme të njëjta kanë një numër, por vizatohen secila në vendin e saj.</summary>
    static IEnumerable<RebarSet> Placed(BeamLine ln, IEnumerable<RebarSet> sets) =>
        sets.GroupBy(x => (x.Mark, A: Num.K(x.Curve.Min(q => ln.VOf(q)), 5), B: Num.K(x.Curve.Max(q => ln.VOf(q)), 5))).Select(q => q.First());

    static string Signature(BeamLine ln, BeamSpan sp, double s)
    {
        // pa numrat e pozicioneve: prerjet me të njëjtën vendosje bashkohen (etiketat marrin të gjithë numrat)
        var bars = BarsAt(ln, s).OrderBy(b => Num.K(b.Z, 5)).ThenBy(b => Num.K(b.V, 5))
                                .Select(b => $"{b.Dia}:{Num.K(b.V, 5)}:{Num.K(b.Z, 5)}");
        var st = StirrupsAt(ln, sp, s).Select(x => $"{x.Dia}:{Num.K(x.Curve.Max(q => ln.VOf(q)), 5)}");
        string pl = PlantedAt(ln, s) is { } pz ? $"|{pz.Label}:{pz.T}" : "";
        return $"{sp.B}x{sp.H}|{string.Join(";", bars)}|{string.Join(";", st.Distinct().OrderBy(z => z))}|{StirrupText(ln, sp)}{pl}";
    }

    /// <summary>Prerjet e grupit (1:20), secila me titullin "PRERJA n-n" (pa kornizë).</summary>
    static List<Drawing> Sections(VkProject p, BeamGroup g, Seg seg, Urim r, Func<int, int> cutNo, int ss, List<CutAt> cuts)
    {
        var ln = g.Rep;
        var res = new List<Drawing>();
        foreach (var q in cuts.Where(c => seg.HasSpan(c.Span)).GroupBy(c => c.No).OrderBy(q => q.Key))
            res.Add(Section(ln, q.First(), q.ToList(), r, cutNo(q.Key)));
        return res;
    }

    /// <summary>Teksti i stafave të hapësirës: "StØ8/10-20" (të gjithë hapat nominalë).</summary>
    static string StirrupText(BeamLine ln, BeamSpan sp)
    {
        var sets = ln.Rebar.Where(x => x.Part == BeamPart.Stirrup && x.Comment.StartsWith($"z{sp.I}:")).ToList();
        if (sets.Count == 0) return "";
        var all = sets.Select(x => double.TryParse(x.Comment.Split(':').Last(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : x.Spacing)
                      .Distinct().OrderBy(v => v).Select(v => Num.F(v / 10, "0.#"));
        return $"StØ{Num.F(sets[0].Dia)}/{string.Join("-", all)}";
    }

    /// <summary>Stafa në prerje: e mbyllur me grepat te cepi, ose C (dy pika) e hapur me grepa 135° në të dy skajet.</summary>
    static void StirrupLine(Drawing d, BeamLine ln, RebarSet x, Urim r, double k)
    {
        var loop = x.Curve.Select(q => new P2(ln.VOf(q) * k, ln.ZRel(q) * k)).ToList(); double hook = Math.Clamp(r.StirrupHook((int)x.Dia) * k, 1.2, 3.0);
        if (loop.Count > 1 && (loop[0] - loop[^1]).Len < 1e-6) loop.RemoveAt(loop.Count - 1);
        if (loop.Count == 2) { d.Add(new PLine(Hoop.TiePath(loop[0], loop[1], (10 + x.Dia / 2) * k, hook), false, Layers.Stirrup)); return; }
        d.Add(new PLine(loop, true, Layers.Stirrup));
        ColumnSheet.Hooks(d, loop, false, hook);
    }

    internal static Drawing Section(BeamLine ln, CutAt c, List<CutAt> same, Urim r, int no, int ss = SecScale)
    {
        double k = 1.0 / ss;
        var sp = c.Span;
        var d = new Drawing($"prerja{no}") { Tag = $"tra:{sp.El.Id}@{ss}" };
        double hb = sp.B / 2 * k, H = sp.H * k;
        double hw = hb, wl = hb, yf = 0;   // faqja e jashtme djathtas / majtas dhe maja e krahut
        if (sp.El.Ground is { Bf: > 0 } gb)
        {
            // T e përmbysur: krahu deri 25 cm nga brinja (i plotë te fleta K-TH), me vijë ndërprerjeje
            double hf = gb.Hf * k, reach = 250;
            double L = Math.Min(gb.Bf / 2 + gb.Off - sp.B / 2, reach) * k, R = Math.Min(gb.Bf / 2 - gb.Off - sp.B / 2, reach) * k;
            bool cutL = gb.Bf / 2 + gb.Off - sp.B / 2 > reach + 1, cutR = gb.Bf / 2 - gb.Off - sp.B / 2 > reach + 1;
            var t = new List<P2> { new(-hb - L, -H), new(hb + R, -H), new(hb + R, -H + hf), new(hb, -H + hf), new(hb, 0), new(-hb, 0), new(-hb, -H + hf), new(-hb - L, -H + hf) };
            d.Add(new Hatch(t, Layers.ConcreteFill));
            d.Add(new PLine(t.Skip(2).Append(t[7]).ToList(), false, Layers.Concrete));
            d.L(t[0], t[1], Layers.Concrete);
            void End(P2 a, P2 b, bool cut)
            {
                if (!cut) { d.L(a, b, Layers.Concrete); return; }
                var m = (a + b) / 2;
                d.Add(new PLine(new[] { new P2(a.X, a.Y - 0.8), new P2(a.X, m.Y - 0.6), new P2(a.X + 0.8, m.Y - 0.2), new P2(a.X - 0.8, m.Y + 0.2), new P2(a.X, m.Y + 0.6), new P2(b.X, b.Y + 0.8) }, false, Layers.Thin));
            }
            End(t[0], t[7], cutL); End(t[1], t[2], cutR);
            hw = hb + R; wl = hb + L; yf = -H + hf;
        }
        else
        {
            var rc = new List<P2> { new(-hb, -H), new(hb, -H), new(hb, 0), new(-hb, 0) };
            d.Add(new Hatch(rc, Layers.ConcreteFill));
            d.Add(new PLine(rc, true, Layers.Concrete));
        }
        // kolona / muri mbi tra: cungu sipër dhe ankerat deri te hekuri poshtë (pamje e projektuar në prerje)
        if (PlantedAt(ln, c.S) is { } pz)
        {
            double vc = ln.VOf(Centre(pz.E)), ht = PlantedSec * k;
            double xa = (vc - pz.T / 2) * k, xb = (vc + pz.T / 2) * k;
            var pr = new List<P2> { new(xa, 0), new(xb, 0), new(xb, ht), new(xa, ht) };
            d.Add(new Hatch(pr, Layers.ConcreteFill));
            d.L(pr[0], pr[3], Layers.Concrete); d.L(pr[1], pr[2], Layers.Concrete);
            HBreak(d, pr[3], pr[2]);
            foreach (var x in pz.E.Rebar.Where(x => !IsTie(x)))
                for (int i = 0; i < Math.Max(1, x.Count); i++)
                {
                    var cur = x.Curve.Select(q => q + x.Offset(i)).ToList();
                    if (cur.Min(q => q.Z) > ln.TopAt(c.S) - 1) continue;
                    if (Math.Abs(cur.Average(q => ln.SOf(q)) - c.S) > Math.Max(pz.W, 600) / 2 + 50) continue;
                    var pts = cur.Select(q => (S: ln.VOf(q), Z: ln.ZRel(q))).ToList();
                    foreach (var cl in ClipY(pts, PlantedSec - 30))
                        d.Add(new PLine(cl.Select(q => new P2(q.S * k, q.Z * k)).ToList(), false, Layers.Bar));
                }
            string dia = pz.E.Rebar.Where(x => !IsTie(x)).Select(x => x.Dia).DefaultIfEmpty(0).Max() is var dm && dm > 0 ? $"Ø{Num.F(dm)}" : "";
            d.T(new P2((xa + xb) / 2, ht + 1.2), 1.8, $"{pz.Label} – ankerat {dia} deri te hekuri poshtë", Layers.Text, HA.Center, VA.Bottom);
        }
        // stafat
        var sts = StirrupsAt(ln, sp, c.S);
        foreach (var x in Placed(ln, sts)) StirrupLine(d, ln, x, r, k);
        // shufrat
        var bars = BarsAt(ln, c.S);
        foreach (var b in bars)
            d.Add(new Circle(new P2(b.V * k, b.Z * k), Math.Max(0.5, b.Dia / 2 * k), Layers.BarDot, true));
        // etiketat djathtas, në lartësinë e shufrave: sipër nga maja poshtë, poshtë nga fundi lart, anësoret në mes
        double lx = hw + 3.5;
        // grupet sipas shtresës (z) dhe pjesës; numrat e pozicioneve nga të gjitha prerjet me këtë numër
        string LayerKey(string part, double z, double dia) => $"{dia:0}|" + (BeamPart.IsTop(part) ? "S" : BeamPart.IsBottom(part) ? "P" : part) + Math.Round(z / 15) + "|" + (BeamPart.IsFit(part) ? "m" : part is BeamPart.TopExtra or BeamPart.BotExtra ? "x" : "c");
        var nrsOf = new Dictionary<string, SortedSet<int>>();
        foreach (var cc in same)
            foreach (var b in BarsAt(ln, cc.S))
            {
                var key = LayerKey(b.Part, b.Z, b.Dia);
                if (!nrsOf.TryGetValue(key, out var set)) nrsOf[key] = set = new SortedSet<int>();
                set.Add(b.Nr);
            }
        var groups = bars.GroupBy(b => LayerKey(b.Part, b.Z, b.Dia))
                         .Select(q => (Nrs: nrsOf.TryGetValue(q.Key, out var ns) ? ns.ToList() : new List<int> { q.First().Nr }, Part: q.First().Part, N: q.Count(), Dia: q.First().Dia, Z: q.Average(b => b.Z))).ToList();
        var topL = groups.Where(q => q.Z > -sp.H / 2 && q.Part != BeamPart.Side).OrderByDescending(q => q.Z).ToList();
        var botL = groups.Where(q => q.Z <= -sp.H / 2 && q.Part != BeamPart.Side).OrderBy(q => q.Z).ToList();
        var sideL = groups.Where(q => q.Part == BeamPart.Side).OrderByDescending(q => q.Z).ToList();
        double pitch = 3.4;
        void Label(double y, double yBar, List<int> nrs, string text)
        {
            d.L(new P2(hb + 0.4, yBar), new P2(lx - 0.6, y), Layers.Thin);
            double x = lx + 1.9;
            foreach (var nr in nrs.Take(4)) { d.Bubble(new P2(x, y), nr, 1.9); x += 4.0; }
            d.T(new P2(x + 0.5 - 1.9, y), TH, text, Layers.Text, HA.Left, VA.Middle);
        }
        // trau i ulët me shumë rreshta (kryesore, montim, shtesa, stafa): etiketat hapen njësoj sipër dhe poshtë prerjes
        double over = Math.Max(0, (groups.Count + (sts.Count > 0 ? 1 : 0) - 1) * pitch - H) / 2, yt = over;
        string Fit(string part) => BeamPart.IsFit(part) ? " montimi" : "";
        foreach (var q in topL) { Label(yt, q.Z * k, q.Nrs, $"{q.N}Ø{Num.F(q.Dia)}{Fit(q.Part)}"); yt -= pitch; }
        double yb = -H - over;
        foreach (var q in botL) { Label(yb, q.Z * k, q.Nrs, $"{q.N}Ø{Num.F(q.Dia)}{Fit(q.Part)}"); yb += pitch; }
        double ym = (yt + yb) / 2 + (sideL.Count + 1) * pitch / 2;
        foreach (var q in sideL) { Label(ym, q.Z * k, q.Nrs, $"{q.N}Ø{Num.F(q.Dia)} anësore"); ym -= pitch; }
        if (sts.Count > 0)
        {
            var nrs = same.SelectMany(cc => StirrupsAt(ln, cc.Span, cc.S)).Select(x => int.TryParse(x.Mark, out var v) ? v : 0).Distinct().OrderBy(v => v).ToList();
            double y = Math.Min(ym, (yt + yb) / 2);
            d.L(new P2(hb - 0.3, y), new P2(lx - 0.6, y), Layers.Thin);
            double x = lx + 1.9;
            foreach (var nr in nrs.Take(4)) { d.Bubble(new P2(x, y), nr, 1.9); x += 4.0; }
            d.T(new P2(x - 1.4, y), TH, StirrupText(ln, sp), Layers.Text, HA.Left, VA.Middle);
        }
        // kuotat
        d.Add(new Dim(new P2(-hb, -H), new P2(hb, -H), -4, ss, Layers.Dim));
        if (yf < 0)
        {
            d.DimRow(new List<Dim> { new(new P2(-wl, 0), new P2(-wl, yf), -4, ss, Layers.Dim), new(new P2(-wl, yf), new P2(-wl, -H), -4, ss, Layers.Dim) });
            d.Add(new Dim(new P2(-wl, 0), new P2(-wl, -H), -8.5, ss, Layers.Dim));
        }
        else d.Add(new Dim(new P2(-hb, 0), new P2(-hb, -H), -4, ss, Layers.Dim));
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4.5), $"PRERJA {no}-{no}", $"1:{ss}", 3.0);
        return d;
    }

    // ================================================================== tabelat, vendndodhja, shënimet

    static BarSchedule Schedule(BeamGroup g, Seg seg)
    {
        var sch = new BarSchedule();
        var ln = g.Rep;
        foreach (var ps in g.Positions)
        {
            // trau i ndarë: çdo bashkësi numërohet te pjesa ku bie mesi i saj
            int per = seg.Of == 1 ? ps.PerElement
                : ln.Rebar.Where(x => x.Mark == ps.Nr.ToString() && seg.Owns(MidS(ln, x))).Sum(x => x.Count);
            if (per <= 0) continue;
            sch.Rows.Add(new BarRow(ps.Nr, ps.Dia, ps.Shape, ps.Role, ps.Length, per, g.Count, ps.Sketch) { Code = ps.Code });
        }
        sch.Summarize();
        return sch;
    }

    static List<Drawing> Tables(BeamGroup g, Seg seg, SheetFormat f)
    {
        var sch = Schedule(g, seg);
        string title = $"ELEMENTI – {g.Mark}" + (seg.Of > 1 ? $", pjesa {seg.No}/{seg.Of}" : "") + (g.Count > 1 ? $" ({g.Count} copë)" : "");
        var res = new List<Drawing>();
        int max = (int)Math.Max(8, (f.Area.H * 0.8 - 20) / 9.5);
        if (sch.Rows.Count <= max) res.Add(Blocks.BarTable(sch, title, "tra"));
        else
        {
            int half = (sch.Rows.Count + 1) / 2;
            var t1 = Blocks.BarTable(sch, title, "tra", 0, half);
            var t2 = Blocks.BarTable(sch, "(vazhdim)", "tra", half);
            var both = new Drawing("tabela");
            both.Add(t1, new P2(0, 0));
            both.Add(t2, new P2(t1.Extents.MaxX + Gap - t2.Extents.MinX, 0));
            res.Add(both);
        }
        // me emrin e traut: kur fleta mban disa trarë, tabela mund të kalojë te kolona tjetër, larg elementit të vet
        res.Add(Blocks.SummaryTable(sch, $"TABELA PËRMBLEDHËSE – {g.Mark}"));
        return res;
    }

    /// <summary>Mesi i bashkësisë përgjatë linjës (copat: mesi i shtrirjes; stafat: mesi i vargut).</summary>
    static double MidS(BeamLine ln, RebarSet x)
    {
        double a = x.Curve.Min(c => ln.SOf(c)), b = x.Curve.Max(c => ln.SOf(c));
        return (a + b) / 2 + ln.Run(x) / 2;
    }

    /// <summary>Plani i vendndodhjes: akset, kolonat dhe trarët e katit; linjat (ose pjesët) e fletës të theksuara.</summary>
    static Drawing KeyPlan(VkProject p, List<BeamLine> all, List<(BeamGroup G, double S0, double S1)> gs, double maxW, double maxH)
    {
        var rep = gs[0].G.Rep;
        var ext = Box.Empty;
        foreach (var g in p.Grids) { ext.Add(g.A); ext.Add(g.B); }
        var lvl = all.Where(l => Math.Abs(l.Z - rep.Z) < 100).ToList();
        foreach (var l in lvl) { ext.Add(l.A + l.U * l.S0); ext.Add(l.A + l.U * l.S1); }
        if (ext.IsEmpty) ext = new Box(0, 0, 1000, 1000);
        double bub = 8;
        int scale = Blocks.KeyScales.FirstOrDefault(sc => ext.W / sc + 2 * bub <= maxW && ext.H / sc + 2 * bub + 10 <= maxH);
        if (scale == 0) scale = Blocks.KeyScales[^1];
        double k = 1.0 / scale;
        var o = ext.Min;
        P2 M(P2 q) => (q - o) * k;
        var d = new Drawing("vendndodhja");
        d.GridAxes(p.Grids, M);
        foreach (var c in p.Of(Cat.Column).Where(c => c.P1.Z < rep.Z - 100 && c.P2.Z > rep.Z - 300))
        {
            double hw = Math.Max(c.B * k / 2, 0.6), hh = Math.Max(c.H * k / 2, 0.6);
            var cc = M(c.P2.XY);
            var pts = new List<P2> { cc + new P2(-hw, -hh), cc + new P2(hw, -hh), cc + new P2(hw, hh), cc + new P2(-hw, hh) };
            d.Add(new Hatch(pts, Layers.Concrete));
        }
        foreach (var l in lvl)
        {
            var a = M(l.A + l.U * l.S0); var b = M(l.A + l.U * l.S1);
            var n = (b - a).Unit.Perp * Math.Max(l.Spans.Max(s => s.B) * k / 2, 0.3);
            d.Add(new PLine(new List<P2> { a + n, b + n, b - n, a - n }, true, Layers.Thin));   // vetëm konturi i hollë: trarët e fletës dallohen
        }
        // trarët e fletës (në planin e katit të parë të fletës; ato në të njëjtin vend bashkojnë emrat "T7 / T8")
        var marks = new List<(P2 A, P2 B, List<string> Marks)>();
        foreach (var (g, l, s0, s1) in gs.SelectMany(q => q.G.Lines.Where(l => l == q.G.Rep || Math.Abs(l.Z - q.G.Rep.Z) < 100).Select(l => (q.G, l, q.S0, q.S1))))
        {
            var a = M(l.A + l.U * s0); var b = M(l.A + l.U * s1);
            var same = marks.FindIndex(m => (m.A - a).Len < 1 && (m.B - b).Len < 1);
            if (same >= 0) { if (!marks[same].Marks.Contains(g.Mark)) marks[same].Marks.Add(g.Mark); continue; }
            marks.Add((a, b, new List<string> { g.Mark }));
            var n = (b - a).Unit.Perp * Math.Max(l.Spans.Max(s => s.B) * k / 2, 0.6);
            var pts = new List<P2> { a + n, b + n, b - n, a - n };
            d.Add(new PLine(pts, true, Layers.Highlight));
            d.Add(new Hatch(pts, Layers.Highlight));
        }
        // emri pranë mesit të linjës, jashtë akseve (djathtas për vertikalet, sipër për horizontalet); kur aty ka emër tjetër a rreth
        // aksi: në anën tjetër, përgjatë traut, ose i shkruar përgjatë traut vertikal
        var busy = d.Items.OfType<Text>().Select(t => { var q = Box.Empty; t.Extend(ref q); return q.Inflate(0.8); }).ToList();
        foreach (var (a, b, mk) in marks)
        {
            var u = (b - a).Unit; string nm = string.Join(" / ", mk);
            bool vertical = Math.Abs(u.Y) > Math.Abs(u.X);
            var cands = new List<Text>();
            foreach (double more in new[] { 0, 2.5, 5 })       // kur pranë traut s'ka vend, pak më larg tij
            foreach (var turned in vertical ? new[] { false, true } : new[] { false })
                foreach (var q in new[] { 0.5, 0.3, 0.7, 0.15, 0.85, 0.4, 0.6, 0.22, 0.78, 0.05, 0.95 })
                    foreach (var side in new[] { 1, -1 })
                    {
                        var c = a + (b - a) * q + (vertical ? new P2(more * side, 0) : new P2(0, more * side));
                        cands.Add(turned ? new Text(c + new P2(side > 0 ? 3.6 : -1.4, 0), 2.2, nm, Layers.Text, HA.Center, VA.Bottom, Math.PI / 2, true)
                            : vertical ? new Text(c + new P2(2.2 * side, 0), 2.2, nm, Layers.Text, side > 0 ? HA.Left : HA.Right, VA.Middle, 0, true)
                            : new Text(c + new P2(0, 2.4 * side), 2.2, nm, Layers.Text, HA.Center, side > 0 ? VA.Bottom : VA.Top, 0, true));
                    }
            Box B(Text t) { var q = Box.Empty; t.Extend(ref q); return q; }
            // emri nuk bie as mbi një tra tjetër të fletës; mbi një emër tjetër edhe më pak
            double Over(Box x) => marks.Where(m => m.A != a || m.B != b).Sum(m => Enumerable.Range(0, 41).Count(i => x.Contains(m.A + (m.B - m.A) * (i / 40.0)))) * 0.1;
            double Hidden(Box x) => Math.Round(Over(x) + (busy.Any(o => o.Overlaps(x)) ? 5 : 0) + busy.Sum(o => Math.Max(0, Math.Min(o.MaxX, x.MaxX) - Math.Max(o.MinX, x.MinX)) * Math.Max(0, Math.Min(o.MaxY, x.MaxY) - Math.Max(o.MinY, x.MinY))), 1);
            var pick = cands.MinBy(t => Hidden(B(t)))!;
            // sfondi: vijat e trarëve të tjerë nuk kalojnë nëpër emër
            var pb = B(pick).Inflate(0.3); d.Add(new Hatch(new List<P2> { new(pb.MinX, pb.MinY), new(pb.MaxX, pb.MinY), new(pb.MaxX, pb.MaxY), new(pb.MinX, pb.MaxY) }, Layers.PlanMask));
            d.Add(pick); busy.Add(pb);
        }
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), "VENDNDODHJA" + (gs.All(q => Math.Abs(q.G.Rep.Z - rep.Z) < 100) ? $" – {rep.Level}" : ""), $"SH. 1:{scale}", 3.0);
        return d;
    }

    /// <summary>Hapësirat ku kallëpi ngrihet në mes (te konsoli: te maja), që ulja të mbetet brenda kufirit: një shënim për fletën.</summary>
    static string? Camber(VkProject p, IEnumerable<Item> its, Urim r)
    {
        var l = new List<(string Mark, double Up)>();
        foreach (var g in its.Select(x => x.G).Distinct())
            foreach (var sp in g.Rep.Spans)
            {
                // trarët e njëjtë kanë një kallëp: vlera më e madhe
                double up = g.Lines.Where(x => x.Spans.Count == g.Rep.Spans.Count).Select(x => BeamSag.Of(p, x, x.Spans[sp.I], x.Rebar.Where(b => !BeamPart.IsStirrup(b.Part) && !Checks.Checker.Foreign(x, x.Spans[sp.I], b, Beams.Cover(p, x))), Beams.Cover(p, x), r)?.Camber ?? 0).DefaultIfEmpty(0).Max(); if (up > 0) l.Add((sp.Label(g.Mark), up));
            }
        return l.Count == 0 ? null : "Kallëpi ngrihet në mes të dritës (te konsoli te maja), për uljen (EC2 7.4.1): " + string.Join("; ", l.GroupBy(x => x.Up).OrderByDescending(x => x.Key).Select(x => $"{string.Join(", ", x.Select(q => q.Mark))} – {Num.F(x.Key / 10, "0.#")} cm")) + ".";
    }

    static List<string> Notes(VkProject p, Urim r, IEnumerable<BeamGroup> on)
    {
        var i = p.Info;
        int d0 = r.BeamDia.Min();
        return new List<string>
        {
            $"Betoni {ConcreteClass.Text(i, on.SelectMany(g => g.Rep.Elements.Select(e => (g.Mark, e))))}, çeliku {i.Steel}; shtresa mbrojtëse e trarëve {Num.Cm5(i.CoverBeam)} cm.",
            $"Copat vazhduese mbulojnë dy akse; poshtë mbivendosen mbi mbështetje, sipër në mes të hapësirës (EC2 8.7.3, α6 = 1.5; sipër lidhje e dobët).",
            "Shtesat sipër shtrihen 0.3·L nga aksi (≥ ankorimi); në skajet kthehen poshtë në kolonë.",
            $"Stafa e parë 5 cm nga faqja e kolonës; zona e dendur ≥ hw (DCM) / 1.5hw (DCH) dhe ≥ ln/4; te mbivendosjet hapi ≤ min(b/4; 10 cm) (EC8 5.6.3).",
            "Stafat të mbyllura me grepa 135° (10Ø), grepat alternojnë.",
            "Në çdo kënd të stafës një shufër gjatësore (EC2 8.5(1)); shufrat e montimit janë pjesë e hekurit të llogaritur, nuk hiqen.",
            "Hekuri anësor Ø12 kur h ≥ 60 cm; stafat varëse te trarët sekondarë (EC2 9.2.5).",
            $"Gjatësitë në cm; shufrat nga 12 m, Ø{d0}–Ø{r.BeamDia.Max()} për trarët.",
        };
    }
}
