using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët e mureve K-M (vertikale, si RUBINI K-K-02/03 dhe Union Bank K-K-02/08):
///  • kafazi i ashensorit dhe çdo grup muresh sizmikë: PRERJET në plan për çdo tip kati (1:20; 1:25 kur nuk nxë) me
///    skicat e stafave, dhe PAMJET e çdo muri nga jashtë (1:50; 1:75) me korsitë e vertikaleve për kat, tabelën e
///    hekurit, përmbledhjen dhe shënimet;
///  • muret e bazamentit: GJITHMONË NJË FLETË TIP (shih <see cref="Basement"/>).
/// </summary>
public static partial class WallSheet
{
    const double Gap = 8;

    // ================================================================== ndihmës të përbashkët

    /// <summary>Intervalet e plota të murit në kuotën z (dyert dhe dritaret e ndajnë).</summary>
    public static List<(double A, double B)> SolidAt(WallLevel L, double z)
    {
        var res = new List<(double, double)>();
        double a = L.Ue0;
        foreach (var o in L.Doors.Concat(L.Windows).Where(o => z >= o.Z0 - 1 && z <= o.Z1 + 1).OrderBy(o => o.U0))
        {
            if (o.U0 - a > 1) res.Add((a, o.U0));
            a = Math.Max(a, o.U1);
        }
        if (L.Ue1 - a > 1) res.Add((a, L.Ue1));
        return res;
    }

    /// <summary>Pikat ku shufrat e bashkësisë presin kuotën z (globale).</summary>
    /// <summary>
    /// Vertikalet e murit që presin kuotën z, nga të gjitha katet (copat e grupeve kalojnë katet). Te mbivendosja dy copat
    /// janë në të njëjtën vijë: merret një herë (copa poshtë).
    /// </summary>
    static List<(RebarSet B, P3 Q)> VertsAt(WallPlan pl, double z)
    {
        var res = new List<(RebarSet, P3)>();
        var seen = new HashSet<(long, long)>();
        foreach (var b in pl.Levels.SelectMany(x => x.St.Bars).Where(b => WallPart.IsVertical(b.Part)).OrderBy(b => b.Curve.Min(q => q.Z)))
            foreach (var q in BarsAtZ(b, z))
                if (seen.Add(((long)Math.Round(q.X / 5), (long)Math.Round(q.Y / 5)))) res.Add((b, q));
        return res;
    }

    public static List<P3> BarsAtZ(RebarSet set, double z)
    {
        var res = new List<P3>();
        var c = set.Curve;
        for (int i = 1; i < c.Count; i++)
        {
            double za = c[i - 1].Z, zb = c[i].Z;
            if ((z - za) * (z - zb) > 0 || Math.Abs(zb - za) < 1e-6) continue;
            double t = (z - za) / (zb - za);
            var p = c[i - 1] + (c[i] - c[i - 1]) * t;
            for (int k = 0; k < set.Count; k++) res.Add(p + set.Offset(k));
            break;
        }
        return res;
    }

    /// <summary>Drejtkëndëshi i murit në plan (global) për u ∈ [a, b] në katin st.</summary>
    public static List<P2> PlanRect(WallStack s, WallStorey st, double a, double b) => new()
    {
        s.At(a, st.Off - st.T / 2), s.At(b, st.Off - st.T / 2), s.At(b, st.Off + st.T / 2), s.At(a, st.Off + st.T / 2),
    };

    /// <summary>
    /// Brinjët e jashtme të bashkimit të drejtkëndëshave (pa vijat ndarëse te qoshet, si te RUBINI: beton gri pa ndarje).
    /// Çdo brinjë ndahet te kulmet e të tjerëve; copa vizatohet kur pika pak jashtë saj nuk bie në një drejtkëndësh tjetër.
    /// </summary>
    public static List<(P2 A, P2 B)> UnionEdges(List<List<P2>> polys)
    {
        var res = new List<(P2, P2)>();
        for (int i = 0; i < polys.Count; i++)
        {
            var P = polys[i];
            double sg = Geo.Area(P) >= 0 ? 1 : -1;
            for (int e = 0; e < P.Count; e++)
            {
                var a = P[e]; var b = P[(e + 1) % P.Count];
                var dv = b - a; double len = dv.Len;
                if (len < 1e-6) continue;
                var u = dv / len;
                var outward = new P2(u.Y, -u.X) * sg;   // CCW → e jashtme në të djathtë
                var ts = new List<double> { 0, 1 };
                for (int j = 0; j < polys.Count; j++)
                {
                    if (j == i) continue;
                    var Q = polys[j];
                    foreach (var q in Q)
                    {
                        double t = (q - a).Dot(u) / len;
                        if (t > 0 && t < 1 && Math.Abs((q - a).Cross(u)) < 1) ts.Add(t);
                    }
                    for (int f = 0; f < Q.Count; f++)
                        if (Geo.Intersect(a, b, Q[f], Q[(f + 1) % Q.Count], out var x))
                        {
                            double t = (x - a).Dot(u) / len;
                            if (t > 0 && t < 1) ts.Add(t);
                        }
                }
                ts = ts.Distinct().OrderBy(t => t).ToList();
                for (int k = 0; k + 1 < ts.Count; k++)
                {
                    if ((ts[k + 1] - ts[k]) * len < 0.5) continue;
                    var m = a + dv * ((ts[k] + ts[k + 1]) / 2);
                    var probe = m + outward * 2;
                    // edhe copa e shkurtër krejt brenda një tjetri (pika 2 mm larg mund të dalë matanë tij)
                    bool inner = polys.Where((_, j) => j != i).Any(Q => Geo.Inside(Q, probe) || Geo.Inside(Q, m + outward * 0.3) && Geo.Inside(Q, m - outward * 0.3));
                    if (!inner) res.Add((a + dv * ts[k], a + dv * ts[k + 1]));
                }
            }
        }
        return res;
    }

    static void Break(Drawing d, P2 a, P2 b)
    {
        var m = (a + b) / 2; var v = b - a; double h = v.Len;
        if (h < 2) { d.L(a, b, Layers.Thin); return; }
        var u = v / h; var n = u.Perp;
        d.Add(new PLine(new[] { a, m - u * 0.8, m - u * 0.3 - n * 0.8, m + u * 0.3 + n * 0.8, m + u * 0.8, b }, false, Layers.Thin));
    }

    /// <summary>Emri i grupit të kateve: "PODRUMI -1 ÷ PERDHE", "THEMELI, KATI 1 ÷ KATI 5".</summary>
    static string Range(List<WallStorey> sts, List<WallStorey> all)
    {
        var idx = sts.Select(s => all.IndexOf(s)).OrderBy(i => i).ToList();
        var parts = new List<string>();
        int i0 = 0;
        while (i0 < idx.Count)
        {
            int i1 = i0;
            while (i1 + 1 < idx.Count && idx[i1 + 1] == idx[i1] + 1) i1++;
            parts.Add(i1 == i0 ? all[idx[i0]].BaseName : $"{all[idx[i0]].BaseName} ÷ {all[idx[i1]].BaseName}");
            i0 = i1 + 1;
        }
        return string.Join(", ", parts);
    }

    static double Wx(double w, double k) => Math.Abs(w) < 1 ? 0 : Math.Sign(w) * Math.Max(1.2, Math.Abs(w) * k);

    // ================================================================== kafazi dhe muret sizmike

    /// <summary>Ajo që nuk varet nga fleta: planet e armimit, numrat dhe vizatimet e bëra (një herë edhe kur fleta provohet në disa formate).</summary>
    sealed class Ready
    {
        public readonly Dictionary<WallStack, WallPlan> Plans = new(ReferenceEqualityComparer.Instance); public readonly WallBook Book; public readonly List<SecType> Types; public readonly List<string> Notes;
        public readonly Dictionary<(int, double, int, int), (Drawing D, string Sig)> Secs = new(); public readonly Dictionary<(WallStack, int), Drawing> Elevs = new();
        public readonly Dictionary<(WallStack?, double, double), Drawing> Keys = new(); public readonly Dictionary<(WallStack, int), List<Drawing>> Lints = new();
        public readonly Dictionary<(WallStack, double), (Drawing C, List<int> Scales)?> Strips = new();
        public Ready(VkProject p, Walls.Result res, WallAssembly a, Urim r)
        {
            r = r.Of(a.Stacks.SelectMany(s => s.Els)); foreach (var s in a.Stacks) Plans[s] = WallDetailer.Plan(p, res, s, r);
            Book = WallBook.Number(a.Stacks); Types = SectionTypes(a, Plans, Book, r.WallSectionEveryStorey); Notes = WallSheet.Notes(p, a, Plans, r).ToList();
        }
    }
    static T Once<TK, T>(Dictionary<TK, T> made, TK key, Func<T> make) where TK : notnull => made.TryGetValue(key, out var v) ? v : made[key] = make();

    /// <summary>Fletët e një grupi muresh (kafazi ose muri sizmik): prerjet + pamjet (ose të dyja në një fletë kur nxënë).</summary>
    public static List<Sheet> Assembly(VkProject p, Walls.Result res, WallAssembly a, Urim r, Func<string> nextCode, SheetOptions? opt = null)
    {
        r = r.For(p.Info).Of(a.Stacks.SelectMany(s => s.Els));
        opt ??= SheetOptions.Auto;
        Ready ready;
        if (opt.Memo is { } memo) { if (!memo.TryGetValue(a, out var had)) memo[a] = had = new Ready(p, res, a, r); ready = (Ready)had; } else ready = new Ready(p, res, a, r);
        var (plans, book, types, notes) = (ready.Plans, ready.Book, ready.Types, ready.Notes);
        bool core = a.Together;
        bool many = !core && a.Stacks.Count > 4;
        string name = core ? a.Mark : many ? $"MURET {GroupName(a)}" : $"MURI {a.Mark}";
        var sheets = new List<Sheet>();

        // prerjet në plan: 1:25 (ose shkalla e zgjedhur me dorë për grupin), me skicat në shkallë
        int secSc = opt.SectionFor("K-M", a.Mark) ?? SecScale;
        // skicat e stafave një herë për fletë: prerja me të njëjtat pozicione tregon "si te prerja n-n"
        var secMade = ready.Secs;
        // shumë mure të lidhura bashkë: prerja që vetëm nuk nxë as në A0 vizatohet në 1:50; të tjerat mbeten në 1:25
        var secScs = new Dictionary<int, int>();
        int ScOf(int i)
        {
            if (secScs.TryGetValue(i, out var sc)) return sc;
            if (secSc >= 50 || opt.SectionFor("K-M", a.Mark) is not null) return secScs[i] = secSc;
            if (!secMade.TryGetValue((i, 0, i + 1, secSc), out var bare)) secMade[(i, 0, i + 1, secSc)] = bare = (SectionBlock(p, a, plans, book, types[i], i + 1, secSc, r, out var sg, 0, i + 1), sg);
            var e = bare.D.Extents;
            bool fits = new[] { Formats.A0, Formats.A0V }.Any(f => e.W <= f.Area.W && e.H <= f.Area.H);
            return secScs[i] = fits ? secSc : 50;
        }
        (Drawing D, string Sig) Sec(int i, bool wideSk, int like)
        {
            int sc = ScOf(i); double fitW = !wideSk ? 0 : sc > secSc ? Formats.A0V.Area.W : Formats.A2H.Area.W;
            if (!secMade.TryGetValue((i, fitW, like, sc), out var v))
            {
                var bd = SectionBlock(p, a, plans, book, types[i], i + 1, sc, r, out var sig, fitW, like);
                secMade[(i, fitW, like, sc)] = v = (bd, sig);
            }
            return v;
        }
        // prerjet i … i+n−1 ashtu si dalin bashkë në një fletë
        List<Drawing> Secs(int i, int n, bool wideSk = false)
        {
            var l = new List<Drawing>(); var first = new Dictionary<string, int>();
            for (int j = i; j < i + n; j++)
            {
                var full = Sec(j, wideSk, -1);
                if (full.Sig.Length > 0 && first.TryGetValue(full.Sig, out var f0)) l.Add(Sec(j, wideSk, f0 + 1).D);
                else { l.Add(full.D); first[full.Sig] = j; }
            }
            return l;
        }
        int nSec = types.Count;
        Drawing SecKey(double maxH) => Once(ready.Keys, (null, 0, maxH), () => core ? WallKeyPlan(p, res, a.Stacks, 130, maxH, "VENDNDODHJA " + name, out _, false, name)
                                            : WallKeyPlan(p, res, a.Stacks, 150, maxH, "VENDNDODHJA " + name, out _, !many, many ? GroupName(a) : null));
        var secMemo = new Dictionary<int, List<Sheet>>();
        List<Sheet> SecSheets(int first)
        {
            if (first >= nSec) return new();
            if (secMemo.TryGetValue(first, out var known)) return known;
            // dy vendosje të skicave (në krah / poshtë prerjes): merret ajo me më pak fletë, pastaj me fletë më të vogla
            // (prerjet në 1:50 dhe ato në 1:25 në fletë më vete)
            var made = new List<Sheet>();
            for (int i0 = first, i1; i0 < nSec; i0 = i1)
            {
                for (i1 = i0 + 1; i1 < nSec && ScOf(i1) == ScOf(i0); i1++) { }
                var big = new HashSet<int>(); var bigN = new HashSet<int>();
                var byWide = SectionSheets((i, n) => Secs(i, n, true), i0, i1, SecKey, name, ScOf, big);
                var byNarrow = SectionSheets((i, n) => Secs(i, n), i0, i1, SecKey, name, ScOf, bigN);
                // prerja vetëm nxë në A0, por jo bashkë me skicat e stafave dhe vendndodhjen: del në 1:50, jo jashtë kornizës
                big.IntersectWith(bigN);
                if (big.Count > 0 && ScOf(i0) < 50 && opt.SectionFor("K-M", a.Mark) is null) { foreach (int i in big) secScs[i] = 50; i1 = i0; continue; }
                made.AddRange(Cost(byNarrow).CompareTo(Cost(byWide)) < 0 ? byNarrow : byWide);
            }
            return secMemo[first] = made;
        }
        void AddSecSheets(int first)
        {
            foreach (var sh in SecSheets(first))
            {
                sh.Code = nextCode();
                sh.Notes.AddRange(notes);
                sheets.Add(sh);
            }
        }
        // kafazi: prerjet para mureve, fleta mbushet sa nxë, pastaj fleta tjetër
        if (core) AddSecSheets(0);

        // çdo mur në fletën e vet: pamja (1:50; 1:75 kur nuk nxë), tabela e hekurit të murit, përmbledhja, vendndodhja
        var order = ElevationOrder(a);
        // arkitrat mbi dyer: tipet A1, A2 … për gjithë grupin; detaji në fletën e murit ku ndodhet
        var lint = order.ToDictionary(s => s, s => Lintels(s, plans[s], book), ReferenceEqualityComparer.Instance);
        var lintNames = LintelNames(order.SelectMany(s => lint[s]));
        var elevs = ready.Elevs;
        Drawing ElevOf(WallStack s, int es)
        {
            if (!elevs.TryGetValue((s, es), out var e)) elevs[(s, es)] = e = Elevation(p, s, plans[s], book, es, ViewSide(a, s), core, r, lint[s], lintNames);
            return e;
        }
        BarSchedule SchedOf(WallStack s) => book.Schedule(s.Storeys.SelectMany(q => q.Bars).ToList());
        Drawing KeyOf(WallStack s, double kw, double kh) => Once(ready.Keys, (s, kw, kh), () => WallKeyPlan(p, res, new[] { s }, kw, kh, "VENDNDODHJA " + s.Mark, out _, !core, core ? s.Mark : null));
        // detajet e arkitravës së murit në shkallën e dhënë, një për çdo tip
        List<Drawing> LintOf(WallStack s, int ls) => ls == 0 ? new() : Once(ready.Lints, (s, ls), () => lint[s].GroupBy(x => x.Sig)
            .Select(g => LintelDetail(g.First(), lintNames[g.Key], g.Count(), book, ViewSide(a, s), ls, LintelSecScale(ls))).ToList());

        // ndërtesa e ulët: dy (ose më shumë) mure të grupit në një A2 vertikale, njëri nën tjetrin, secili me tabelën dhe vendndodhjen e vet
        var strips = ready.Strips;
        (Drawing C, List<int> Scales)? Strip(WallStack s, double sw, double sh)
        {
            if (strips.TryGetValue((s, sh), out var known)) return known;
            (Drawing, List<int>)? found = null;
            var elev = ElevOf(s, 50); var ee = elev.Extents;
            if (ee.H <= sh + 0.5 && ee.W <= sw)
                foreach (var ls in lint[s].Count == 0 ? new[] { 0 } : new[] { LintelScale, 50 })
                {
                    var right = Tables(SchedOf(s), $"ELEMENTI – {s.Mark}", sh); right.AddRange(LintOf(s, ls));
                    var c = Compose(new Box(0, 0, sw, sh), elev, right, KeyOf(s, 95, 75), out var why);
                    if (why is not null) continue;
                    var scs = new List<int> { 50 };
                    foreach (var x in ls > 0 ? new[] { ls, LintelSecScale(ls) } : Array.Empty<int>()) if (!scs.Contains(x)) scs.Add(x);
                    found = (c, scs); break;
                }
            return strips[(s, sh)] = found;
        }
        static string Short(string m) => m.LastIndexOf("– ", StringComparison.Ordinal) is var c && c >= 0 ? m[(c + 2)..] : m;
        static string KeysOf(IEnumerable<WallStack> l) => string.Join(", ", l.Select(x => x.Mark));
        static string TitleOf(IEnumerable<WallStack> l) => $"{l.First().Mark}, {string.Join(", ", l.Skip(1).Select(x => Short(x.Mark)))} – PAMJET DHE ARMIMI";
        // muri pa zgjedhje me dorë: vetëm këta bashkohen në një fletë
        bool Free(WallStack s) => opt.FormatFor("K-M", s.Mark, a.Mark) is null && opt.ViewFor("K-M", s.Mark, a.Mark) is null && opt.DetailFor("K-M", s.Mark, a.Mark) is null;

        // disa mure krah për krah: pamjet majtas, djathtas për secilin tabela dhe vendndodhja (e fundit në cepin poshtë djathtas)
        Sheet? Beside(List<WallStack> l, SheetFormat f, int es, int ls)
        {
            const double air = 14;
            var views = new Drawing("pamjet") { Blocks = true }; double x = 0;
            foreach (var s in l) { var d = ElevOf(s, es); var e = d.Extents; views.AddNested(d, new P2(x - e.MinX, -e.MaxY)); x += e.W + air; }
            if (views.Extents.W > f.Area.W || views.Extents.H > f.Area.H) return null;
            var scales = new List<int>();
            foreach (var d in l.Any(s => lint[s].Count > 0) ? new[] { ls > 0 ? ls : LintelScale, 50 }.Distinct() : new[] { 0 })
            {
                var right = new List<Drawing>();
                foreach (var s in l)
                {
                    right.AddRange(Tables(SchedOf(s), $"ELEMENTI – {s.Mark}", f.Area.H)); right.AddRange(LintOf(s, d));
                    if (!ReferenceEquals(s, l[^1])) right.Add(KeyOf(s, 95, 75));
                }
                var c = TwoColumns(f.Area, new List<Drawing> { views }, right, out var why, KeyOf(l[^1], 95, 75));
                if (why is not null) continue;
                foreach (var q in d > 0 ? new[] { es, d, LintelSecScale(d) } : new[] { es }) if (!scales.Contains(q)) scales.Add(q);
                return new Sheet { Format = f, Content = c, Key = KeysOf(l), Title = TitleOf(l), Scales = string.Join(", ", scales.Select(q => $"1:{q}")) };
            }
            return null;
        }
        var a2 = Formats.A2.Area;
        const double sep = 10;
        double MinH(WallStack s)
        {
            if (!Free(s)) return double.PositiveInfinity;
            for (double h = Math.Ceiling(ElevOf(s, 50).Extents.H / 8) * 8; h <= a2.H * 0.66; h += 8) if (Strip(s, a2.W, h) is not null) return h;
            return double.PositiveInfinity;
        }
        var packs = new List<List<(WallStack S, double H)>>();
        foreach (var s in order)
        {
            double h = order.Count < 2 || !r.ColumnsTogether ? double.PositiveInfinity : MinH(s);
            if (packs.Count > 0 && !double.IsInfinity(h) && packs[^1].All(x => !double.IsInfinity(x.H)) && packs[^1].Sum(x => x.H + sep) + h <= a2.H + 0.1) packs[^1].Add((s, h));
            else packs.Add(new() { (s, h) });
        }

        // disa vendosje, merret ajo me më pak letër: muret krah për krah vetëm pasi kanë zënë vend prerjet, ose edhe para tyre kur prerjet dalin në fletë
        // më vete (early); muri tjetër në radhë, ose cilido i grupit që hyn (ahead)
        var ways = new List<(bool Early, bool Ahead)> { (false, false) }; int single = r.ColumnsTogether ? packs.Count(x => x.Count == 1) : 0;
        if (single > 1 && !core && nSec > 0) ways.Add((true, false)); if (single > 2) ways.AddRange(ways.Select(x => (x.Early, true)).ToList());
        foreach (var sh in ways.Select(x => Layout(packs.ToList(), x.Early, x.Ahead)).ToList().MinBy(Cost)!) { sh.Code = nextCode(); sh.Notes.AddRange(notes); sheets.Add(sh); }
        return sheets;

        List<Sheet> Layout(List<List<(WallStack S, double H)>> packs, bool early, bool ahead)
        {
            var sheets = new List<Sheet>();
            // muret jo-kafaz: fleta e murit të fundit merr sa më shumë prerje (pa e zmadhuar formatin), të tjerat fletë më vete
            int placed = core ? nSec : 0; var loose = new List<(WallStack S, LintelItem It, int N)>();
            for (int w = 0; w < packs.Count; w++)
            {
                if (packs[w].Count > 1)
                {
                    var pack = packs[w]; double extra = Math.Floor((a2.H - pack.Sum(x => x.H) - sep * (pack.Count - 1)) / pack.Count), top = a2.MaxY;
                    var all = new Drawing { Blocks = true }; var scales = new List<int>();
                    for (int i = 0; i < pack.Count; i++)
                    {
                        double h = pack[i].H + extra; var q = Strip(pack[i].S, a2.W, h);
                        if (q is null) { h = pack[i].H; q = Strip(pack[i].S, a2.W, h); }
                        double y = i == pack.Count - 1 ? a2.MinY : top - h;
                        all.AddNested(q!.Value.C, new P2(a2.MinX, y)); top = y - sep;
                        foreach (var x in q.Value.Scales) if (!scales.Contains(x)) scales.Add(x);
                    }
                    // "KAFAZI – MURI 1, MURI 2": emri i grupit një herë
                    var both = new Sheet { Format = Formats.A2, Content = all, Key = KeysOf(pack.Select(x => x.S)), Title = TitleOf(pack.Select(x => x.S)), Scales = string.Join(", ", scales.Select(x => $"1:{x}")) };
                    sheets.Add(both);
                    continue;
                }
                var s = packs[w][0].S;
                var sched = SchedOf(s);
                var key = KeyOf(s, 150, 110);
                Sheet? sh = null;
                // detajet e arkitravës së murit: një për çdo tip (1:25; 1:50 kur nuk nxë; pa detaj vetëm kur s'ka vend fare)
                var myLint = lint[(WallStack)s].GroupBy(x => x.Sig).ToList();
                var lintBlocks = new Dictionary<int, List<Drawing>>();
                List<Drawing> LintAt(int ls)
                {
                    if (ls == 0 || myLint.Count == 0) return new();
                    if (!lintBlocks.TryGetValue(ls, out var l))
                        lintBlocks[ls] = l = LintOf(s, ls);
                    return l;
                }
                // formati vendoset nga pamja (fleta më e vogël që e nxë); detaji 1:25 → 1:50 hyn në atë format, përndryshe mbetet
                // jashtë me paralajmërim (detaji nuk e zmadhon fletën)
                int? dForced = opt.DetailFor("K-M", s.Mark, a.Mark);
                int[] lintScales = dForced is int dfz ? new[] { dfz } : new[] { LintelScale, 50 };
                int from = placed;
                Sheet Make(SheetFormat f, int es, int nSecs, int ls = 0)
                {
                    var right = Tables(sched, $"ELEMENTI – {s.Mark}", f.Area.H);
                    right.AddRange(Secs(from, nSecs));
                    right.AddRange(LintAt(ls));
                    var content = Compose(f.Area, ElevOf(s, es), right, key, out var why);
                    var scs = new List<int> { es };
                    if (nSecs > 0) scs.AddRange(Enumerable.Range(from, nSecs).Select(ScOf).Distinct());
                    if (ls > 0 && !scs.Contains(ls)) scs.Add(ls);
                    if (ls > 0 && !scs.Contains(LintelSecScale(ls))) scs.Add(LintelSecScale(ls));   // prerja a-a e arkitrës
                    var res0 = new Sheet { Format = f, Content = content, Title = $"{s.Mark} – PAMJA DHE ARMIMI", Key = s.Mark, Scales = string.Join(", ", scs.Select(x => $"1:{x}")) };
                    if (why is not null) res0.Warnings.Add($"{f.Name} 1:{es}: {why}");
                    return res0;
                }
                // zgjedhja me dorë (muri, grupi, pastaj të gjitha K-M): formati dhe shkalla e pamjes
                var fForced = opt.FormatFor("K-M", s.Mark, a.Mark);
                int? vForced = opt.ViewFor("K-M", s.Mark, a.Mark);
                int lsUsed = 0;
                // muri i ulët dhe i gjatë (bodrumi): pamja është e shtrirë, fleta horizontale e mbush më mirë se vertikalja e madhe
                bool low = ElevOf(s, 50).Extents is var le && le.W > le.H;
                foreach (var es in vForced is int ve ? new[] { ve } : new[] { 50, 75 })
                {
                    foreach (var f in fForced is not null ? new[] { fForced } : low ? new[] { Formats.A3V, Formats.A3, Formats.A2, Formats.A2H, Formats.A1V, Formats.A1, Formats.A0V, Formats.A0 }
                                                                             : new[] { Formats.A3V, Formats.A2, Formats.A1V, Formats.A0V })
                    {
                        sh = Make(f, es, 0, 0);
                        lsUsed = 0;
                        if (sh.Warnings.Count > 0) continue;
                        if (myLint.Count > 0)
                            foreach (var ls in lintScales)
                            {
                                var wl = Make(f, es, 0, ls);
                                if (wl.Warnings.Count == 0) { sh = wl; lsUsed = ls; break; }
                            }
                        break;
                    }
                    if (sh!.Warnings.Count == 0) break;
                }
                // "Optimizo fletët": detaji vjen me fletën edhe kur nuk nxë, që të kalojë në fletën tjetër kur kjo ndahet
                if (opt.MustFit && myLint.Count > 0 && lsUsed == 0) { sh = Make(sh!.Format, int.Parse(sh.Scales.Split(',')[0].Trim()[2..]), 0, lintScales[0]); lsUsed = lintScales[0]; }
                // detajet që nuk nxënë te fleta e murit dalin bashkë në fletën e tyre, pas pamjeve
                if (myLint.Count > 0 && lsUsed == 0 && dForced is null) loose.AddRange(myLint.Where(g => loose.All(x => x.It.Sig != g.Key)).Select(g => (s, g.First(), g.Count())));
                else if (myLint.Count > 0 && lsUsed == 0)
                    sh!.Warnings.Add($"Detaji i arkitravës nuk nxë në fletën e murit{(dForced is int d0 ? $" në 1:{d0}" : "")} – me VKFLETA zgjidh një format më të madh.");
                if ((fForced is not null || vForced is not null) && sh!.Warnings.Count > 0)
                    sh.Warnings.Insert(0, $"Zgjedhja me dorë ({fForced?.Name}{(vForced is int v0 ? $" 1:{v0}" : "")}) nuk e nxë pamjen e {s.Mark} – zgjidh një format më të madh ose shkallë tjetër.");
                // muret jo-kafaz: prerjet mbushin vendin e lirë në fletën e murit; fleta zmadhohet vetëm kur gjithsej del më pak
                // letër (ose po aq letër me më pak fletë) sesa me fletë më vete për prerjet
                if (placed < nSec && sh!.Warnings.Count == 0)
                {
                    int es = int.Parse(sh.Scales.Split(',')[0].Trim()[2..]);
                    (Sheet Sh, int N, (int, double, int) Cost)? best = null;
                    foreach (var f in fForced is not null ? new[] { fForced } : (low ? new[] { sh.Format, Formats.A2H, Formats.A2, Formats.A1, Formats.A1V } : new[] { sh.Format, Formats.A2, Formats.A1V }).Distinct().Where(f => f.W * f.H >= sh.Format.W * sh.Format.H))
                        for (int n = nSec - from; n >= 0; n--)
                        {
                            var with = Make(f, es, n, lsUsed);
                            if (with.Warnings.Count > 0) continue;
                            var cost = Cost(SecSheets(from + n).Prepend(with).ToList());
                            if (best is null || cost.CompareTo(best.Value.Cost) < 0) best = (with, n, cost);
                            break;
                        }
                    if (best is { } bs) { sh = bs.Sh; placed = from + bs.N; }
                }
                // muret e gjata: muri tjetër i grupit vjen krah për krah sa mbushet fleta, pa e zmadhuar formatin
                if (r.ColumnsTogether && (placed >= nSec || early && placed == from) && sh!.Warnings.Count == 0 && Free(s))
                {
                    int es = int.Parse(sh.Scales.Split(',')[0].Trim()[2..]);
                    var side = new List<WallStack> { s };
                    for (int j = w + 1; j < packs.Count;)
                    {
                        if (packs[j].Count == 1 && Free(packs[j][0].S) && Beside(side.Append(packs[j][0].S).ToList(), sh.Format, es, lsUsed) is { } more) { side.Add(packs[j][0].S); sh = more; packs.RemoveAt(j); }
                        else if (ahead) j++; else break;
                    }
                }
                sheets.Add(sh!);
            }
            if (loose.Count > 0)
            {
                var of = loose.Select(x => x.S).Distinct().ToList(); string who = of.Count == 1 ? of[0].Mark : name;
                foreach (var sh in LintelSheets(loose.Select(x => LintelDetail(x.It, lintNames[x.It.Sig], x.N, book, ViewSide(a, x.S))).ToList(), who, h => of.Count == 1 ? KeyOf(of[0], 130, h) : SecKey(h))) sheets.Add(sh);
            }
            if (placed < nSec) sheets.AddRange(SecSheets(placed));
            return sheets;
        }
    }

    /// <summary>Pamja majtas dhe tabelat djathtas; kur nuk nxënë krah për krah, tabelat dhe detajet mbushin vendin e lirë nën pamjen.</summary>
    static Drawing Compose(Box a, Drawing elev, List<Drawing> right, Drawing key, out string? why)
    {
        var c = TwoColumns(a, new List<Drawing> { elev }, right, out why, key);
        if (why is null) return c;
        var ee = elev.Extents; var ke = key.Extents;
        if (ee.W > a.W + 0.5 || ee.H > a.H + 0.5) return c;
        var kat = new P2(a.MaxX - ke.MaxX, a.MinY - ke.MinY); var eat = new P2(a.MinX - ee.MinX, a.MaxY - ee.MaxY);
        var kb = new Box(a.MaxX - ke.W, a.MinY, a.MaxX, a.MinY + ke.H); var eb = new Box(a.MinX, a.MaxY - ee.H, a.MinX + ee.W, a.MaxY);
        if (kb.Overlaps(eb, Gap / 2)) return c;
        if (right.Sum(b => b.Extents.W * b.Extents.H) + ee.W * ee.H + ke.W * ke.H > a.W * a.H) return c;
        if (InColumns(a, elev, right, key) is { } cols) { why = null; return cols; }
        // tabela gjithmonë lart djathtas, pastaj prerjet me radhë; kur nuk nxënë, blloqet e mëdha të parat (prerjet prapë me radhë)
        double secW = right.Where(b => b.Name == "prerja").Select(b => b.Extents.W).DefaultIfEmpty(0).Max();   // prerjet në një vijë majtas
        double secA = right.Where(b => b.Name == "prerja").Select(b => b.Extents.W * b.Extents.H).DefaultIfEmpty(0).Max();
        var big = right.OrderByDescending(b => b.Name == "prerja" ? secA : b.Extents.W * b.Extents.H).ToList();
        foreach (var (order, line) in new[] { (right, true), (big, true), (right, false), (big, false) })
        {
            var res = new Drawing { Blocks = true };
            var map = new FreeMap(res, a, Gap / 2);
            res.Add(elev, eat); res.Add(key, kat); map.Occupy(kb); map.Occupy(eb);
            bool ok = true;
            var put = new List<(Drawing D, P2 At)>();
            foreach (var b in order)
            {
                var e = b.Extents; double bw = line && b.Name == "prerja" ? secW : e.W;
                if (!map.Find(bw, e.H, a, out var at)) { ok = false; break; }
                put.Add((b, at));
                map.Occupy(new Box(at.X, at.Y, at.X + bw, at.Y + e.H));
            }
            if (!ok) continue;
            InOrder(put, right);
            foreach (var (b, at) in put) res.Add(b, new P2(at.X - b.Extents.MinX, at.Y - b.Extents.MinY));
            why = null;
            return res;
        }
        return c;
    }

    /// <summary>
    /// Emri i një grupi me shumë mure në tituj dhe te vendndodhja: numrat në radhë bashkohen ("M3÷M7"), emrat me të njëjtin fillim shkruhen një herë
    /// ("ASH-A3" për ASH-A3-S-1, ASH-A3-N-1 …). Deri në 4 mure, ose kur grupi ka emrin e vet, mbetet siç është.
    /// </summary>
    internal static string GroupName(WallAssembly a)
    {
        if (a.Stacks.Count <= 4 || a.Group is not null || a.Kind == WallKind.Core) return a.Mark;
        var res = new List<string>(); var runs = new List<(string Pre, int A, int B)>();
        foreach (var m in a.Stacks.Select(s => s.Mark).OrderBy(x => x, NaturalComparer.Instance))
        {
            var part = m.Split('-'); var num = System.Text.RegularExpressions.Regex.Match(m, @"^(\D*)(\d{1,6})$");
            if (part.Length > 2) { var t = part[0] + "-" + part[1]; if (!res.Contains(t)) res.Add(t); }
            else if (!num.Success) res.Add(m);
            else if (runs.Count > 0 && runs[^1].Pre == num.Groups[1].Value && runs[^1].B + 1 == int.Parse(num.Groups[2].Value)) runs[^1] = runs[^1] with { B = runs[^1].B + 1 };
            else { int v = int.Parse(num.Groups[2].Value); runs.Add((num.Groups[1].Value, v, v)); }
        }
        return string.Join(" + ", runs.Select(r => r.A == r.B ? $"{r.Pre}{r.A}" : r.B == r.A + 1 ? $"{r.Pre}{r.A} + {r.Pre}{r.B}" : $"{r.Pre}{r.A}÷{r.Pre}{r.B}").Concat(res));
    }

    /// <summary>
    /// Prerjet në kolona të plota ndërmjet pamjes dhe skajit të djathtë: 1-1, 2-2 … lexohen nga lart poshtë, kolona pas kolone, të rreshtuara majtas;
    /// tabelat mbi kolonën e fundit, vendndodhja poshtë saj. Null kur nuk nxënë kështu.
    /// </summary>
    internal static Drawing? InColumns(Box a, Drawing elev, List<Drawing> right, Drawing key)
    {
        static bool Table(Drawing b) => b.Name is "tabela" or "tabele" or "permbledhje";
        var tabs = right.Where(Table).ToList(); var secs = right.Where(b => !Table(b)).ToList(); if (tabs.Count == 0 || secs.Count == 0) return null;
        var ee = elev.Extents; var ke = key.Extents; double cw = secs.Max(b => b.Extents.W), rw = Math.Max(Math.Max(tabs.Max(b => b.Extents.W), cw), ke.W), x0 = a.MinX + ee.W + Gap, xr = a.MaxX - rw, y = a.MaxY;
        if (xr < x0) return null;
        var put = new List<(Drawing D, double X, double Y)>(); foreach (var t in tabs) { put.Add((t, xr, y)); y -= t.Extents.H + Gap; }
        double foot = a.MinY + ke.H + Gap; if (y + Gap < foot) return null;
        for (int more = 0; more * (cw + Gap) <= xr - x0 + 0.5; more++)
            // kolonat mbushen njësoj: pjesa më e vogël e lartësisë që i nxë të gjitha
            for (int part = 5; part <= 10; part++)
        {
            double air = (xr - x0 - more * (cw + Gap)) / (more + 1); int q = 0; var all = new List<(Drawing D, double X, double Y)>(put);
            for (int i = 0; i <= more; i++)
            {
                double x = i == more ? xr : x0 + air + i * (cw + Gap + air), top = i == more ? y : a.MaxY, low = i == more ? foot : a.MinY, h = 0, cap = (top - low) * part / 10; int from = q;
                for (; q < secs.Count && h + (q > from ? Gap : 0) + secs[q].Extents.H <= cap + 0.1; q++) h += (q > from ? Gap : 0) + secs[q].Extents.H;
                double gap = Gap + Math.Clamp((top - low - h) / Math.Max(1, q - from), 0, 14);
                foreach (var b in secs.Skip(from).Take(q - from)) { all.Add((b, x, top)); top -= b.Extents.H + gap; }
            }
            if (q < secs.Count) continue;
            var res = new Drawing { Blocks = true }; res.Add(elev, new P2(a.MinX - ee.MinX, a.MaxY - ee.MaxY)); res.Add(key, new P2(a.MaxX - ke.MaxX, a.MinY - ke.MinY));
            foreach (var (b, x, t) in all) res.Add(b, new P2(x - b.Extents.MinX, t - b.Extents.MaxY));
            return res;
        }
        return null;
    }

    /// <summary>Prerjet me të njëjtën madhësi ndërrojnë vendet që numrat të lexohen me radhë: nga lart poshtë, nga e majta në të djathtë.</summary>
    static void InOrder(List<(Drawing D, P2 At)> put, List<Drawing> order)
    {
        var left = put.Select((x, i) => i).Where(i => put[i].D.Name == "prerja").ToList();
        while (left.Count > 0)
        {
            var e = put[left[0]].D.Extents; var same = left.Where(i => Math.Abs(put[i].D.Extents.W - e.W) < 4 && Math.Abs(put[i].D.Extents.H - e.H) < 4).ToList(); left.RemoveAll(same.Contains);
            if (same.Count < 2) continue; double top = same.Max(i => put[i].D.Extents.H), wide = same.Max(i => put[i].D.Extents.W);
            var spots = same.Select(i => (At: new P2(put[i].At.X, put[i].At.Y + put[i].D.Extents.H), Row: 0)).OrderByDescending(s => s.At.Y).ToList();
            for (int i = 1, row = 0; i < spots.Count; i++) { if (spots[i - 1].At.Y - spots[i].At.Y > top / 2) row++; spots[i] = (spots[i].At, row); }
            var at = spots.OrderBy(s => s.Row).ThenBy(s => s.At.X).Select(s => s.At).ToList(); var who = same.Select(i => put[i].D).OrderBy(order.IndexOf).ToList();
            for (int i = 0; i < same.Count; i++) put[same[i]] = (who[i], new P2(at[i].X, at[i].Y - who[i].Extents.H));
        }
    }

    /// <summary>Shkalla e prerjeve në plan të mureve dhe kafazit.</summary>
    public const int SecScale = 25;

    /// <summary>
    /// Fletët e prerjeve në plan, horizontale (Urimi): të gjitha në një fletë kur nxënë (A3 → A2 horizontal), prerjet
    /// krah për krah; përndryshe fleta (A2 horizontal ose A1, ajo me më pak letër dhe më pak fletë) mbushet sa nxë me
    /// prerje me radhë, pastaj fleta tjetër (A1 → A1 vertikal → A0 për një prerje që nuk nxë). Çdo fletë ka vendndodhjen në fund.
    /// </summary>
    static List<Sheet> SectionSheets(Func<int, int, List<Drawing>> blocks, int first, int total, Func<double, Drawing> key, string name, Func<int, int> scOf, HashSet<int>? big = null)
    {
        string Title(int i0, int i1) => i0 == i1 ? $"{name} – PRERJA {i0 + 1}-{i0 + 1}" : $"{name} – PRERJET {i0 + 1}-{i0 + 1} ÷ {i1 + 1}-{i1 + 1}";
        Sheet New(SheetFormat f, Drawing c, int i0, int i1) => new() { Format = f, Content = c, Title = Title(i0, i1), Scales = string.Join(", ", Enumerable.Range(i0, i1 - i0 + 1).Select(scOf).Distinct().Select(s => $"1:{s}")) };
        // vendndodhja në fund të fletës; zvogëlohet (deri 65 mm) që fleta të marrë sa më shumë prerje
        Drawing? Fit(SheetFormat f, IEnumerable<Drawing> bl, out string? why)
        {
            why = null;
            foreach (var kh in new[] { 100.0, 80, 65 })
            {
                var c = Pack(f, bl.ToList(), new List<Drawing>(), out why, key(kh), even: true);
                if (why is null) return c;
                // vendndodhja te cepi i lirë: prerjet zënë gjithë lartësinë kur asnjë vijë e tyre nuk hyn te këndi i saj
                var bl2 = bl.ToList();
                var free = Pack(f, bl2, new List<Drawing>(), out var w2, null, even: true);
                if (w2 is not null) continue;
                var kd = key(kh); var ke = kd.Extents;
                var at = new P2(f.Area.MaxX - ke.MaxX, f.Area.MinY - ke.MinY);
                var corner = new Box(f.Area.MaxX - ke.W, f.Area.MinY, f.Area.MaxX, f.Area.MinY + ke.H).Inflate(Gap / 2);
                if (free.Items.Any(it => { var ib = Box.Empty; it.Extend(ref ib); return ib.Overlaps(corner); })) continue;
                free.Add(kd, at);
                why = null;
                return free;
            }
            return null;
        }
        foreach (var f in new[] { Formats.A3, Formats.A2H })
        {
            var c = Fit(f, blocks(first, total - first), out _);
            if (c is not null) return new List<Sheet> { New(f, c, first, total - 1) };
        }
        // fleta mbushet sa nxë, pastaj fleta tjetër; formati (A2 horizontal ose A1) me më pak letër, pastaj me më pak fletë
        List<Sheet> FillWith(SheetFormat fmt)
        {
            var l = new List<Sheet>();
            int i = first;
            while (i < total)
            {
                Sheet? best = null; int next = i + 1;
                for (int j = i; j < total; j++)
                {
                    var c = Fit(fmt, blocks(i, j - i + 1), out _);
                    if (c is null) break;
                    best = New(fmt, c, i, j); next = j + 1;
                }
                // fleta e fundit (pak prerje) në formatin më të vogël që i nxë
                if (best is not null)
                    foreach (var f in new[] { Formats.A3, Formats.A2H }.Where(f => f.W * f.H < fmt.W * fmt.H))
                        if (Fit(f, blocks(i, next - i), out _) is { } small) { best = New(f, small, i, next - 1); break; }
                if (best is null)
                    foreach (var f in new[] { Formats.A1, Formats.A1V, Formats.A0, Formats.A0V }.Where(f => f.W * f.H > fmt.W * fmt.H || fmt == Formats.A1 && f == Formats.A1V))
                    {
                        var c = Fit(f, blocks(i, 1), out var why);
                        best = New(f, c ?? Pack(f, blocks(i, 1), new List<Drawing>(), out _, key(65)), i, i);
                        if (c is not null) break;
                        best.Warnings.Add($"{f.Name} 1:{scOf(i)}: {why}");
                    }
                if (best!.Warnings.Count > 0) big?.Add(i);
                l.Add(best!);
                i = next;
            }
            return l;
        }
        return new[] { Formats.A2H, Formats.A1 }.Select(FillWith).OrderBy(l => (Cost(l).Warn, Cost(l).Paper)).First();   // po aq letër → fletët më të vogla
    }

    /// <summary>Kostoja e fletëve: paralajmërimet, letra (në A4, që 2×A2 = 1×A1), numri i fletëve.</summary>
    static (int Warn, double Paper, int Count) Cost(IReadOnlyCollection<Sheet> l) => (l.Sum(x => x.Warnings.Count), l.Sum(x => Math.Round(x.Format.W * x.Format.H / 62370)), l.Count);

    /// <summary>ELEMENTI (i ndarë në dy kolona kur është i gjatë) + TABELA PËRMBLEDHËSE.</summary>
    static List<Drawing> Tables(BarSchedule sched, string title, double sheetH)
    {
        var res = new List<Drawing>();
        int max = (int)Math.Max(8, (sheetH * 0.8 - 20) / 9.5);
        if (sched.Rows.Count <= max) res.Add(Blocks.BarTable(sched, title, "grup"));
        else
        {
            int half = (sched.Rows.Count + 1) / 2;
            var t1 = Blocks.BarTable(sched, title, "grup", 0, half);
            var t2 = Blocks.BarTable(sched, "(vazhdim)", "grup", half);
            var both = new Drawing("tabela");
            both.Add(t1, new P2(0, 0));
            both.Add(t2, new P2(t1.Extents.MaxX + Gap - t2.Extents.MinX, 0));
            res.Add(both);
        }
        res.Add(Blocks.SummaryTable(sched, "TABELA PËRMBLEDHËSE" + title[title.IndexOf(" – ", StringComparison.Ordinal)..]));
        return res;
    }

    /// <summary>
    /// Faqosja: pamjet/prerjet në rresht nga majtas (lart), pastaj blloqet anësore (tabelat, plani) në kolonë djathtas;
    /// kur nuk nxënë, rreshti i ri. Kthen arsyen kur nuk nxë në format.
    /// </summary>
    internal static Drawing Pack(SheetFormat f, List<Drawing> main, List<Drawing> side, out string? why, Drawing? foot = null, bool even = false,
                                 double maxGap = double.PositiveInfinity)
    {
        why = null;
        var a = f.Area;
        var res = new Drawing { Blocks = true };
        // vendndodhja ("foot") rri gjithmonë në cepin poshtë djathtas (Urimi); blloqet e tjera mbushin sipër saj
        if (foot is not null)
        {
            var fe = foot.Extents;
            res.Add(foot, new P2(a.MaxX - fe.MaxX, a.MinY - fe.MinY));
            a = new Box(a.MinX, a.MinY + fe.H + Gap, a.MaxX, a.MaxY);
        }
        // kolona djathtas: blloqet anësore njëri nën tjetrin
        double sideW = side.Count > 0 ? side.Max(b => b.Extents.W) : 0;
        double sideH = side.Sum(b => b.Extents.H) + Gap * Math.Max(0, side.Count - 1);
        double right = a.MaxX;
        bool sideColumn = sideH <= a.H + 0.5;
        if (sideColumn && side.Count > 0)
        {
            double y = a.MaxY;
            foreach (var b in side)
            {
                var e = b.Extents;
                res.Add(b, new P2(a.MaxX - e.MaxX, y - e.MaxY));
                y -= e.H + Gap;
            }
            right = a.MaxX - sideW - Gap;
        }
        // blloqet kryesore: rreshta nga lart
        double x = a.MinX, yTop = a.MaxY, rowH = 0;
        var rows = new List<List<(Drawing D, double X)>> { new() };
        foreach (var b in main)
        {
            var e = b.Extents;
            if (x + e.W > right + 0.5 && rows[^1].Count > 0) { rows.Add(new()); x = a.MinX; }
            rows[^1].Add((b, x));
            x += e.W + Gap;
        }
        double totalH = rows.Sum(rw => rw.Max(q => q.D.Extents.H)) + Gap * (rows.Count - 1);
        if (!sideColumn)
        {
            // blloqet anësore në rresht poshtë
            rows.Add(new());
            x = a.MinX;
            foreach (var b in side)
            {
                var e = b.Extents;
                if (x + e.W > a.MaxX + 0.5 && rows[^1].Count > 0) { rows.Add(new()); x = a.MinX; }
                rows[^1].Add((b, x));
                x += e.W + Gap;
            }
            totalH = rows.Where(rw => rw.Count > 0).Sum(rw => rw.Max(q => q.D.Extents.H)) + Gap * (rows.Count - 1);
        }
        // hapësira e lirë ndahet ndërmjet rreshtave (balanca)
        rows = rows.Where(rw => rw.Count > 0).ToList();
        double free = a.H - totalH;
        if (free < -0.5) why = "përmbajtja nuk nxë në lartësi";
        double g = rows.Count > 1 ? Math.Min(Math.Max(Gap, Gap + free / (rows.Count + 1)), Math.Max(Gap, maxGap)) : Gap;
        if (free < 0) g = Gap;
        yTop = a.MaxY;
        foreach (var rw in rows)
        {
            rowH = rw.Max(q => q.D.Extents.H);
            // shpërndarje horizontale e barabartë në rresht
            double used = rw.Sum(q => q.D.Extents.W);
            double lim = (sideColumn && rw != rows.Last() || sideColumn ? right : a.MaxX) - a.MinX;
            double gx = rw.Count > 1 ? Math.Max(Gap, (lim - used) / (rw.Count - 1)) : 0;
            if (used + gx * (rw.Count - 1) > lim + 0.5) gx = Gap;
            double xx = a.MinX;
            // "even": hapësira e lirë ndahet edhe majtas e djathtas (prerjet krah për krah në fletët horizontale)
            if (even && rw.Count > 1 && (lim - used) / (rw.Count + 1) >= Gap) { gx = (lim - used) / (rw.Count + 1); xx = a.MinX + gx; }
            foreach (var (b, _) in rw)
            {
                var e = b.Extents;
                res.Add(b, new P2(xx - e.MinX, yTop - e.MaxY));
                if (xx + e.W > (sideColumn ? right : a.MaxX) + 0.5) why ??= "blloqet nuk nxënë në gjerësi";
                xx += e.W + gx;
            }
            yTop -= rowH + g;
        }
        return res;
    }

    // ------------------------------------------------------------------ tipet e prerjeve

    sealed record SecType(List<int> Ks, double ZCut);

    /// <summary>
    /// Katet me të njëjtën gjeometri, hapje dhe armim në prerje (Ø, numri, hapi i stafave) → një prerje;
    /// me <paramref name="every"/> (Urimi) një prerje për çdo kat.
    /// </summary>
    static List<SecType> SectionTypes(WallAssembly a, Dictionary<WallStack, WallPlan> plans, WallBook book, bool every = false)
    {
        var refS = a.Stacks.OrderByDescending(s => s.Storeys.Count).First();
        var sig = new Dictionary<string, List<int>>();
        var order = new List<string>();
        for (int k = 0; k < refS.Storeys.Count; k++)
        {
            var rst = refS.Storeys[k];
            double zc = CutZ(rst);
            var sb = new System.Text.StringBuilder();
            foreach (var s in a.Stacks)
            {
                var pl = plans[s];
                var L = pl.Levels.FirstOrDefault(x => x.St.Z0 <= zc && x.St.Z1 >= zc);
                if (L is null) { sb.Append("-|"); continue; }
                sb.Append($"{Math.Round(L.Ue0)}:{Math.Round(L.Ue1)}:{L.St.T}:");
                foreach (var (x0, x1) in SolidAt(L, zc)) sb.Append($"[{Math.Round(x0)},{Math.Round(x1)}]");
                foreach (var c in L.St.Columns) sb.Append($"k{Math.Round(c.U0)},{Math.Round(c.U1)},{Math.Round(c.V0)},{Math.Round(c.V1)}");
                // vertikalet që presin kuotën (copat kalojnë katet): numri sipas diametrit dhe grupit
                foreach (var g in VertsAt(pl, zc).Select(x => $"{x.B.Dia}g{x.B.Group}").GroupBy(x => x).OrderBy(g => g.Key))
                    sb.Append(g.Key).Append('x').Append(g.Count()).Append(';');
                foreach (var b in L.St.Bars.Where(b => b.Part == WallPart.Hoop).Select(b => Math.Round(b.Spacing)).Distinct().OrderBy(x => x)) sb.Append("s").Append(b);
                sb.Append('|');
            }
            var key = every ? $"{k}#{sb}" : sb.ToString();
            if (!sig.TryGetValue(key, out var l)) { sig[key] = l = new(); order.Add(key); }
            l.Add(k);
        }
        return order.Select(k => new SecType(sig[k], CutZ(refS.Storeys[sig[k][0]]))).ToList();
    }

    /// <summary>Kuota e prerjes në kat: 1.0 m mbi dysheme (kalon nëpër dyer), jo mbi mesin e katit.</summary>
    static double CutZ(WallStorey st) => st.Z0 + Math.Min(1000, st.Height / 2);

    // ------------------------------------------------------------------ prerja horizontale

    /// <summary>Muret që takojnë këtë bashkim por armohen gjetkë: 80 cm e para prej tyre në lartësinë e prerjes dhe skajet ku këputen.</summary>
    static List<(WallStack S, List<P2> Poly, List<(P2 A, P2 B, P2 Out)> Cuts)> Neighbours(WallAssembly a, List<(WallStack S, WallLevel L)> items, double zc)
    {
        const double reach = 800;
        var res = new List<(WallStack, List<P2>, List<(P2, P2, P2)>)>();
        var at = items.SelectMany(i => i.S.Joints.Where(j => !a.Stacks.Contains(j.Other)).Select(j => (j.Other, U: j.OtherU, Half: i.L.St.T / 2))).ToList();
        var own = items.SelectMany(i => SolidAt(i.L, zc).Select(x => PlanRect(i.S, i.L.St, x.Item1, x.Item2)).Concat(i.L.St.Columns.Select(ColumnRect).Select(c => c.ToList()))).ToList();
        foreach (var g in at.GroupBy(x => x.Other, ReferenceEqualityComparer.Instance as IEqualityComparer<WallStack>))
        {
            var o = g.Key; if (o.Storeys.FirstOrDefault(x => x.Z0 <= zc + 1 && x.Z1 >= zc - 1) is not { } st) continue;
            // takimet pranë njëri-tjetrit bëhen një copë
            var spans = new List<(double A, double B)>();
            foreach (var x in g.OrderBy(x => x.U))
            {
                // në këtë kat njëri prej dy mureve mund të mos arrijë deri te takimi
                var hit = o.At(Math.Clamp(x.U, st.U0, st.U1), st.Off); double near = st.T / 2 + x.Half + 60; if (!own.Any(w => Geo.Inside(w, hit) || Geo.DistToPoly(w, hit) < near)) continue;
                double u0 = x.U - x.Half - reach, u1 = x.U + x.Half + reach; foreach (var c in st.Columns.Where(c => c.U0 <= x.U + x.Half && c.U1 >= x.U - x.Half)) { u0 = Math.Min(u0, c.U0 - reach / 2); u1 = Math.Max(u1, c.U1 + reach / 2); }
                if (spans.Count > 0 && u0 < spans[^1].B + reach) spans[^1] = (spans[^1].A, Math.Max(u1, spans[^1].B)); else spans.Add((u0, u1));
            }
            foreach (var (s0, s1) in spans)
            {
                // deri te skaji i murit kur është afër; hapja e murit fqinj e mbaron copën
                double u0 = s0 < st.U0 + 200 ? st.U0 : s0, u1 = s1 > st.U1 - 200 ? st.U1 : s1, um = Math.Clamp((s0 + s1) / 2, st.U0, st.U1); if (u1 - u0 < 50) continue; bool end0 = u0 <= st.U0 + 1, end1 = u1 >= st.U1 - 1;
                foreach (var w in st.Openings.Where(w => zc >= w.Z0 && zc <= w.Z1)) { if (w.U1 <= um && w.U1 > u0) { u0 = w.U1; end0 = true; } else if (w.U0 >= um && w.U0 < u1) { u1 = w.U0; end1 = true; } }
                if (u1 - u0 < 50) continue; var q = WallCorners.Outline(o, st, u0, u1, u0 <= st.U0 + 1, u1 >= st.U1 - 1); var cuts = new List<(P2, P2, P2)>();
                if (!end0) cuts.Add((o.At(u0, st.Off - st.T / 2), o.At(u0, st.Off + st.T / 2), o.Dir(u0) * -1)); if (!end1) cuts.Add((o.At(u1, st.Off - st.T / 2), o.At(u1, st.Off + st.T / 2), o.Dir(u1)));
                res.Add((o, q, cuts));
            }
        }
        return res;
    }

    /// <summary>
    /// Muret e grupit që në këtë kat nuk takohen më (grupi lidhet te bazamenti): hapësira bosh mes tyre ngushtohet deri 9 cm letre, si me vijë
    /// thyerjeje, që prerja të mos kërkojë një fletë të madhe pothuaj bosh. Renditja majtas–djathtas dhe lart–poshtë mbetet ajo e planit.
    /// </summary>
    static List<(List<List<P2>> Polys, P2 Off)> Apart(List<(WallStack S, WallLevel L)> items, double zc, Func<P2, P2> onPaper)
    {
        const double keep = 90; var parts = new List<List<List<P2>>>();
        foreach (var (s, L) in items)
        {
            var mine = SolidAt(L, zc).Select(x => PlanRect(s, L.St, x.A, x.B)).Concat(L.St.Columns.Select(ColumnRect)).Select(q => q.ToList()).ToList(); if (mine.Count == 0) continue;
            var near = parts.Where(g => g.Any(a => mine.Any(b => Touch(a, b)))).ToList(); foreach (var g in near) { parts.Remove(g); mine.AddRange(g); }
            parts.Add(mine);
        }
        if (parts.Count < 2) return new();
        var box = parts.Select(g => Geo.BoundsOf(g.SelectMany(q => q).Select(onPaper))).ToList();
        double[] Squeeze(Func<Box, double> lo, Func<Box, double> hi)
        {
            var res = new double[box.Count]; double end = double.NegativeInfinity, cut = 0;
            foreach (int i in Enumerable.Range(0, box.Count).OrderBy(i => lo(box[i]))) { if (!double.IsNegativeInfinity(end) && lo(box[i]) - end > keep) cut += lo(box[i]) - end - keep; res[i] = -cut; end = Math.Max(end, hi(box[i])); }
            return res;
        }
        var dx = Squeeze(b => b.MinX, b => b.MaxX); var dy = Squeeze(b => b.MinY, b => b.MaxY);
        return dx.Concat(dy).All(v => v > -30) ? new() : parts.Select((g, i) => (g, new P2(dx[i], dy[i]))).ToList();

        static bool Touch(List<P2> a, List<P2> b) => a.Any(q => Geo.Inside(b, q) || Geo.DistToPoly(b, q) < 300) || b.Any(q => Geo.Inside(a, q) || Geo.DistToPoly(a, q) < 300);
    }

    static Drawing SectionBlock(VkProject p, WallAssembly a, Dictionary<WallStack, WallPlan> plans, WallBook book, SecType t, int no, int sc, Urim r, out string sig, double fitW = 0, int like = -1, bool list = false)
    {
        sig = "";
        var refS = a.Stacks.OrderByDescending(s => s.Storeys.Count).First();
        int k0 = t.Ks[0];
        double zc = CutZ(refS.Storeys[k0]);
        var d = new Drawing("prerja") { Tag = $"mur:{Rules.WallDetailer.Key(refS)}@{sc}" };
        double k = 1.0 / sc;
        var bb = Box.Empty;
        foreach (var s in a.Stacks) foreach (var q in s.Outline(s.Base)) bb.Add(q);
        var o = bb.Center;
        // muri i vetëm: prerja shtrihet horizontale, e lexuar si pamja (vertikali rrotullohet 90°); grupi mban drejtimin e planit
        var ux = a.Stacks.Count == 1 ? refS.U * -ViewSide(a, refS) : new P2(1, 0);
        P2 D(P2 v) => new(v.Dot(ux), v.Dot(ux.Perp));
        var apart = new List<(List<List<P2>> Polys, P2 Off)>();
        P2 M(P2 q) { var m = D(q - o) * k; return apart.Count == 0 ? m : m + apart.MinBy(g => g.Polys.Min(y => Geo.DistToPoly(y, q))).Off; }
        // "jashtë" matet nga qendra e kafazit të mbyllur: krahët e lidhur me të nuk e zhvendosin
        var center = o;
        var ring = a.Stacks.Where(s => s.Joints.Any(j => j.End == 0) && s.Joints.Any(j => j.End == 1)).ToList();
        if (ring.Count >= 3 && ring.Count < a.Stacks.Count)
        {
            var rb = Box.Empty;
            foreach (var s in ring) foreach (var q in s.Outline(s.Base)) rb.Add(q);
            center = rb.Center;
        }

        var rects = new List<List<P2>>(); var solids = new List<(WallStack S, List<P2> Poly)>();
        var items = new List<(WallStack S, WallPlan Pl, WallLevel L)>();
        foreach (var s in a.Stacks)
        {
            var pl = plans[s];
            var L = pl.Levels.FirstOrDefault(x => x.St.Z0 <= zc + 1 && x.St.Z1 >= zc - 1);
            if (L is null) continue;
            items.Add((s, pl, L));
        }
        apart.AddRange(Apart(items.Select(i => (i.S, i.L)).ToList(), zc, q => D(q - o) * k));
        foreach (var (s, pl, L) in items)
        {
            foreach (var (x0, x1) in SolidAt(L, zc))
                rects.Add(WallCorners.Outline(s, L.St, x0, x1, Math.Abs(x0 - L.Ue0) < 1, Math.Abs(x1 - L.Ue1) < 1).Select(M).ToList());
            for (int i = solids.Count; i < rects.Count; i++) solids.Add((s, rects[i]));
        }
        // kolonat që muret takojnë: një beton me murin, me emrin e tyre
        var cols = items.SelectMany(it => it.L.St.Columns.Select(c => (it.S, C: c))).GroupBy(x => x.C.El.Id).Select(g => (g.First().S, g.First().C, Poly: ColumnRect(g.First().C).Select(M).ToList())).ToList();
        foreach (var c in cols) rects.Add(c.Poly);
        // muri fqinj që armohet te një fletë tjetër (jashtë grupit, ose mur bazamenti): fillimi i tij, me vijë këputjeje dhe emrin
        var next = Neighbours(a, items.Select(i => (i.S, i.L)).ToList(), zc).Select(n => (n.S, Poly: n.Poly.Select(M).ToList(), Cuts: n.Cuts.Select(c => (A: M(c.A), B: M(c.B), Out: D(c.Out))).ToList())).ToList();
        foreach (var n in next) rects.Add(n.Poly);
        // kafazi si K-15 (Objekti D): horizontalet dhe skicat e stafave rreth prerjes, pranë vendit ku vihen
        bool around = !list && a.Together && r.WallCoreAround && items.Count > 1;
        foreach (var rc in rects) d.Add(new Hatch(rc, Layers.ConcreteFill));
        var ends = next.SelectMany(n => n.Cuts).ToList();
        foreach (var (ea, eb) in UnionEdges(rects)) if (!ends.Any(c => Geo.DistToSeg((ea + eb) * 0.5, c.A, c.B) < 0.05 && Math.Abs((eb - ea).Unit.Cross((c.B - c.A).Unit)) < 0.05)) d.L(ea, eb, Layers.Concrete);
        foreach (var n in next)
            foreach (var c in n.Cuts)
            {
                PileSheet.Zig(d, c.A - (c.B - c.A).Unit * 1.5, c.B + (c.B - c.A).Unit * 1.5); var at = (c.A + c.B) * 0.5 + c.Out * 2;
                d.T(at, 1.8, n.S.Mark, Layers.Text, Math.Abs(c.Out.X) < 0.5 ? HA.Center : c.Out.X > 0 ? HA.Left : HA.Right, Math.Abs(c.Out.X) >= 0.5 ? VA.Middle : c.Out.Y > 0 ? VA.Bottom : VA.Top);
            }
        // te qoshja shufrat e dy mureve priten në mes të kolonës: emri vihet mbi to, me sfond
        void Names() { foreach (var c in cols) ColumnName(d, c.C, c.Poly, mask: items.Count(it => it.L.St.Columns.Any(x => x.El == c.C.El)) > 1, 
            walls: items.SelectMany(it => it.L.St.Columns.Where(x => x.El == c.C.El).Select(x => Geo.BoundsOf(PlanRect(it.S, it.L.St, x.U0, x.U1).Select(M).ToList()))).ToList(),
            strips: items.SelectMany(it => it.L.St.Columns.Where(x => x.El == c.C.El).Select(x => PlanRect(it.S, it.L.St, x.U0, x.U1).Select(M).ToList())).ToList()); }

        double barR(double dia) => Math.Max(dia / 2 * k, 0.35);
        foreach (var (s, pl, L) in items)
        {
            var st = L.St;
            int outSide = OutSide(a, s, center);
            // parapeti poshtë dritares dhe brezi mbi të kanë shufrat e veta: ato që kalojnë nëpër hapjen e prerë nuk janë në këtë kuotë
            bool Over(RebarSet b)
            {
                double u0 = b.Curve.Min(q => s.Local(q.XY).X), u1 = b.Curve.Max(q => s.Local(q.XY).X);
                return L.OpeningsAt(zc).Any(w => Math.Min(u1, w.U1) - Math.Max(u0, w.U0) > Math.Min(0.5 * (w.U1 - w.U0), 0.8 * (u1 - u0)));
            }
            // shufrat vertikale në prerje
            // (copat e vertikaleve kalojnë katet: merren nga i gjithë muri; grupet me simbolet ○ ◐ ●)
            foreach (var (b, q) in VertsAt(pl, zc))
            {
                if (b.Group > 0) GroupMark(d, M(q.XY), Math.Max(barR(b.Dia), 0.5), b.Group);
                else d.Add(new Circle(M(q.XY), barR(b.Dia), Layers.BarDot, true));
            }
            foreach (var b in st.Bars.Where(b => (b.Part == WallPart.Trim || b.Part == WallPart.Own && b.Curve.Max(q => q.Z) - b.Curve.Min(q => q.Z) > 200) && b.Role == BarRole.Long))
                foreach (var q in BarsAtZ(b, zc)) d.Add(new Circle(M(q.XY), barR(b.Dia), Layers.BarDot, true));
            // stafat e skajeve (forma e parë e çdo madhësie), lidhëset
            var seen = new HashSet<string>();
            foreach (var b in st.Bars.Where(b => b.Part is WallPart.Hoop or WallPart.Link && !Over(b)))
            {
                var pts = b.Curve.Select(q => M(q.XY)).ToList();
                var key = string.Join(";", pts.Select(q => $"{Num.Round(q.X, 0.1):0.0},{Num.Round(q.Y, 0.1):0.0}"));
                if (!seen.Add(key)) continue;
                StirrupInPlan(d, b, pts, k);
            }
            // horizontalet, kapëset U dhe L-të në rreshtin e prerjes
            var hs = new HashSet<string>();
            foreach (var b in st.Bars.Where(b => WallPart.IsHor(b.Part) || b.Part is WallPart.EndCap or WallPart.Corner))
            {
                double z0 = b.Curve[0].Z, z1 = z0 + b.Dist.Z;
                if (zc < z0 - pl.HStep(st) - 1 || zc > z1 + pl.HStep(st) + 1 || Over(b)) continue;
                var pts = b.Curve.Select(q => M(q.XY)).ToList();
                var key = string.Join(";", pts.Select(q => $"{Num.Round(q.X, 0.1):0.0},{Num.Round(q.Y, 0.1):0.0}"));
                if (!hs.Add(key)) continue;
                d.Add(new PLine(pts, false, Layers.Bar));
            }
        }
        // kuotat: gjatësia e çdo muri nga jashtë, dyert, trashësia
        void Chain(Drawing to, WallStack s, WallLevel L, int outSide, double off)
        {
            var st = L.St;
            double vOut = st.Off + outSide * st.T / 2;
            var cuts = new List<double> { L.Ue0, L.Ue1 };
            foreach (var dr in L.Doors.Concat(L.Windows).Where(w => zc >= w.Z0 && zc <= w.Z1)) { cuts.Add(dr.U0); cuts.Add(dr.U1); }
            foreach (var c in st.Columns) { cuts.Add(c.U0); cuts.Add(c.U1); }
            // K-15: zinxhiri me elementet skajore (lc nga faqja e skajit)
            if (around)
                foreach (var z in L.Zones.Where(z => z.Lc > 0))
                {
                    if (z.End.Kind == EndKind.Mid)
                    {
                        cuts.Add(L.Ue0 + Math.Round((z.Bars[0] - pl0(s).EndDia(st) / 2.0 - L.Ue0) / 10) * 10);
                        cuts.Add(L.Ue0 + Math.Round((z.Bars[^1] + pl0(s).EndDia(st) / 2.0 - L.Ue0) / 10) * 10);
                        continue;
                    }
                    // lc matet nga faqja e skajit të vet (skaji i murit ose ana e derës), drejt brenda
                    double ed = z.End.Face + z.End.In * z.Lc;
                    if (ed > L.Ue0 + 30 && ed < L.Ue1 - 30) cuts.Add(ed);
                }
            cuts = cuts.Select(x => Math.Round(x)).Distinct().OrderBy(x => x).ToList();
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                var pa = M(s.At(cuts[i], vOut)); var pb = M(s.At(cuts[i + 1], vOut));
                var dim = new Dim(pa, pb, 0, sc, Layers.Dim);
                // kuota nga ana e jashtme
                var n = dim.N; var outN = D(s.N * outSide);
                double sg = n.Dot(outN) >= 0 ? 1 : -1;
                to.Add(dim with { Off = sg * off });
            }
            if (cuts.Count > 2)
            {
                var pa = M(s.At(cuts[0], vOut)); var pb = M(s.At(cuts[^1], vOut));
                var dim = new Dim(pa, pb, 0, sc, Layers.Dim);
                double sg = dim.N.Dot(D(s.N * outSide)) >= 0 ? 1 : -1;
                to.Add(dim with { Off = sg * (off + 6) });
            }
        }
        WallPlan pl0(WallStack s) => plans[s];
        if (!around)
        {
            foreach (var (s, pl, L) in items) Chain(d, s, L, OutSide(a, s, center), 9 + ColumnOut(L.St, OutSide(a, s, center), k));
            var leaders = new List<(P2 A, P2 B)>();
            foreach (var (s, pl, L) in items)   // pas kuotave, që t'u shmangen
                SectionLabels(d, s, pl, L, book, zc, OutSide(a, s, center), M, D, k, sc, solids.Where(q => !ReferenceEquals(q.S, s)).Select(q => q.Poly).Concat(next.Select(n => n.Poly)).ToList(), cols.Select(c => c.Poly).ToList(), leaders);
        }
        else
        {
            // kafazi me mure të lidhura: kuotat dhe skicat e çdo muri vihen te ana e lirë; kur një mur tjetër del aty,
            // zhvendosen jashtë tij, që të mos bien mbi beton ose mbi skicat e murit fqinj
            const double tol = 1.5;
            var walls = items.SelectMany(it => SolidAt(it.L, zc).Select(x => (it.S, B: Geo.BoundsOf(PlanRect(it.S, it.L.St, x.Item1, x.Item2).Select(M).ToList())))).ToList();
            var busy = new List<Box>();
            var posts = cols.Select(c => Geo.BoundsOf(c.Poly)).Concat(next.Select(n => Geo.BoundsOf(n.Poly.Concat(n.Cuts.Select(c => (c.A + c.B) * 0.5 + c.Out * 5))))).ToList();
            bool Hits(Box b, WallStack own) => busy.Concat(posts.Where(_ => a.Group is not null)).Concat(walls.Where(q => !Between(own, q.S)).Select(q => q.B)).Any(q => b.MinX < q.MaxX - tol && b.MaxX > q.MinX + tol && b.MinY < q.MaxY - tol && b.MaxY > q.MinY + tol);
            // fillimi i murit fqinj (me emrin e tij): kuotat e kalojnë, por asnjë skicë nuk bie mbi betonin e tij
            bool OnNext(Drawing band, P2 by) => a.Group is null && band.Items.Any(t => { var b = Box.Empty; t.Extend(ref b); return posts.Skip(cols.Count).Any(q => b.MinX + by.X < q.MaxX + 1 && b.MaxX + by.X > q.MinX - 1 && b.MinY + by.Y < q.MaxY + 1 && b.MaxY + by.Y > q.MinY - 1); });
            // muri ndarës brenda kafazit: skicat e tij rrinë në hapësirën mes dy mureve ku takohet (mund të dalin mbi to)
            static bool Between(WallStack own, WallStack q) => own.Joints.Count(j => j.End >= 0 && j.Kind == "T") == 2
                                                               && own.Joints.Any(j => j.End >= 0 && ReferenceEquals(j.Other, q));
            // kur skicat e murit ndarës nuk nxënë në atë hapësirë, ai pret radhën i fundit: kuotat e murit anësor të mos kalojnë mbi to
            bool Inside(WallStack s, (WallStack S, WallPlan Pl, WallLevel L) it) => new[] { 1, -1 }.Any(side =>
            {
                var b = new Drawing(); AroundBands(b, it, side, 24, book, zc, M);
                return b.Items.Count == 0 || !Hits(b.Extents, s);
            });
            foreach (var it in items.OrderBy(x => x.S.Joints.Count(j => j.End >= 0 && j.Kind == "T") != 2 ? 1 : Inside(x.S, x) ? 0 : 2))
            {
                var (s, _, L) = it;
                int nat = OutSide(a, s, center);
                (double Cost, int Side, double Dc, double Db, double Slide, Drawing Band)? best = null; var along = D(s.U);
                foreach (int side in new[] { nat, -nat })
                {
                    var outN = s.N * side;
                    double vOut = L.St.Off + side * L.St.T / 2;
                    var p0 = M(s.At(L.Ue0, vOut)); var p1 = M(s.At(L.Ue1, vOut));
                    Box Strip(double y0, double y1) { var b = Box.Empty; foreach (var q in new[] { p0, p1 }) { b.Add(q + outN * y0); b.Add(q + outN * y1); } return b; }
                    double dc = 0;
                    while (dc < 400 && Hits(Strip(5 + dc, 20 + dc), s)) dc += 2;
                    var band = new Drawing();
                    AroundBands(band, it, side, 24, book, zc, M);
                    double db = dc, slide = 0;
                    if (band.Items.Count > 0)
                    {
                        var e0b = band.Extents;
                        Box At(P2 by, double air = 0) => new(e0b.MinX + by.X - air, e0b.MinY + by.Y - air, e0b.MaxX + by.X + air, e0b.MaxY + by.Y + air);
                        bool Free(P2 by, double air = 0) => !Hits(At(by, air), s) && !OnNext(band, by);
                        while (db < 400 && !Free(outN * db)) db += 2;
                        if (db > dc && Free(outN * (db + 2))) db += 2;   // të mos rrinë ngjitur me faqen e murit tjetër
                        // e pret vetëm muri fqinj te cepi: skicat rrëshqasin pak përgjatë murit, në vend që të kalojnë larg, mbi të tjerat
                        if (db - dc > 12)
                            for (int i = 2; i <= 32 && slide == 0; i++)
                            {
                                double sl = (i % 2 == 0 ? 1 : -1) * 2.0 * (i / 2);
                                if (Free(outN * dc + along * sl, 2.5)) (slide, db) = (sl, dc);
                            }
                    }
                    double cost = Math.Max(dc, db) + Math.Abs(slide) * 0.25 + (side == nat ? 0 : 12);
                    if (best is null || cost < best.Value.Cost) best = (cost, side, dc, db, slide, band);
                    if (cost == 0) break;
                }
                var w = best!.Value;
                // grupi me mure të gjata: kur skicat do binin larg murit të tyre, dalin në listë nën prerje, me numrat te muri
                if (a.Group is not null && Math.Max(w.Dc, w.Db) > 60) return SectionBlock(p, a, plans, book, t, no, sc, r, out sig, fitW, like, true);
                var n = s.N * w.Side;
                Chain(d, s, L, w.Side, 11 + w.Dc);
                double vb = L.St.Off + w.Side * L.St.T / 2;
                var sb = Box.Empty;
                foreach (var u in new[] { L.Ue0, L.Ue1 }) foreach (var y in new[] { 8 + w.Dc, 19 + w.Dc }) sb.Add(M(s.At(u, vb)) + n * y);
                busy.Add(sb);
                if (w.Band.Items.Count > 0)
                {
                    var mv = n * w.Db + along * w.Slide; d.Add(w.Band, mv);
                    var bx = w.Band.Extents;
                    busy.Add(new Box(bx.MinX + mv.X, bx.MinY + mv.Y, bx.MaxX + mv.X, bx.MaxY + mv.Y));
                }
            }
            foreach (var (s, pl, L) in items)
                SectionLabelsAround(d, s, pl, L, zc, OutSide(a, s, center), M, walls.Select(q => q.B).Concat(busy).Concat(cols.Select(c => Geo.BoundsOf(c.Poly))).ToList());
        }
        // trashësia e murit të parë
        if (items.Count > 0)
        {
            var (s, pl, L) = items[0];
            // vendi i numrit: në hapësirën ndërmjet dy vertikaleve, më afër mesit të murit
            var st = L.St; double um = (L.Ue0 + L.Ue1) / 2 + 300;
            var us = L.Us.Select(x => x.U).OrderBy(x => x).ToList();
            // larg murit që e takon: aty kalon zinxhiri i kuotave i atij muri
            var meet = around ? new() : items.Where(i => !ReferenceEquals(i.S, s)).SelectMany(i => new[] { i.S.At(i.L.Ue0), i.S.At(i.L.Ue1) }).Select(q => s.Local(q)).Where(q => Math.Abs(q.Y) < 800).Select(q => q.X).ToList();
            var gap = Enumerable.Range(1, Math.Max(0, us.Count - 1)).Where(i => us[i] - us[i - 1] >= 4.4 * sc && L.ColumnAt((us[i] + us[i - 1]) / 2) is null && L.OpeningsAt(zc).All(w => (us[i] + us[i - 1]) / 2 < w.U0 || (us[i] + us[i - 1]) / 2 > w.U1))
                                .OrderBy(i => meet.Any(x => Math.Abs((us[i] + us[i - 1]) / 2 - x) < 22 * sc) ? 1 : 0).ThenBy(i => Math.Abs((us[i] + us[i - 1]) / 2 - um)).Select(i => (us[i] + us[i - 1]) / 2 + 1.2 * sc).ToList();
            if (gap.Count > 0) um = gap[0];
            var pa = M(s.At(um, st.Off - st.T / 2)); var pb = M(s.At(um, st.Off + st.T / 2));
            d.Add(new Dim(pa, pb, 0, sc, Layers.Dim) with { Off = 0 });
        }
        if (!around && a.Kind != WallKind.Core) WallNames(d, items.Select(i => (i.S, A: M(i.S.At(i.L.Ue0, i.L.St.Off)), B: M(i.S.At(i.L.Ue1, i.L.St.Off)), H: i.L.St.T * k / 2)).ToList(), rects);
        Names();
        d.Declutter();
        // legjenda e grupeve të vertikaleve (○ ◐ ●) mbi prerjen
        var e0 = d.Extents;
        var legend = items.SelectMany(x => VertsAt(x.Pl, zc)).Where(x => x.B.Group > 0)
                          .GroupBy(x => (x.B.Group, x.B.Dia)).OrderBy(g => g.Key.Group).ThenByDescending(g => g.Key.Dia).ToList();
        if (legend.Count > 0)
        {
            double lx = e0.MinX, ly = e0.MaxY + 3;
            string gn = GroupName(a); d.T(new P2(lx, ly), 1.8, $"{gn}:", Layers.Text, HA.Left, VA.Middle);
            lx += gn.Length * 1.8 * 0.62 + 3;
            foreach (var g in legend)
            {
                GroupMark(d, new P2(lx + 1, ly), 0.9, g.Key.Group);
                d.T(new P2(lx + 2.8, ly), 1.8, $"{g.Count()}Ø{Num.F(g.Key.Dia)}", Layers.Text, HA.Left, VA.Middle);
                lx += 16;
            }
        }
        var e = d.Extents;
        string title = $"PRERJA {no}-{no}";
        var all = refS.Storeys;
        d.T(new P2(e.MinX, e.MaxY + 4), 2.5, $"({Range(t.Ks.Select(i => all[i]).ToList(), all)})" + (apart.Count > 0 ? " – muret e palidhura janë afruar, vendi i tyre te VENDNDODHJA" : ""), Layers.Text);
        d.ViewTitle(new P2(e.MinX, e.MaxY + 9), title, $"SH. 1:{sc}", 4.0);
        // skicat e stafave dhe të kapëseve nën prerje (pa shkallë, si në tabelë)
        var skSets = items.SelectMany(x => x.L.St.Bars).Where(b => b.Part is WallPart.HorHoop or WallPart.HorU or WallPart.Hoop or WallPart.Link or WallPart.EndCap or WallPart.Corner).ToList();
        // horizontalet e thyera të kuotës së prerjes (Objekti D: nën prerje, një për faqe, me brinjët)
        var horFaces = new Dictionary<int, int>();
        foreach (var (s, pl, L) in items)
            foreach (var g in L.St.Bars.Where(b => b.Part == WallPart.Hor && b.Shape == "kthese" && book.PosOf.ContainsKey(b)
                                                  && b.Curve[0].Z <= zc + pl.HStep(L.St) && b.Curve[0].Z + b.Dist.Z >= zc - pl.HStep(L.St))
                                       .GroupBy(b => book.PosOf[b]))
            {
                int faces = g.Select(b => Math.Sign(s.Local(b.Curve[0].XY).Y - L.St.Off)).Distinct().Count();
                horFaces[g.Key] = Math.Max(horFaces.GetValueOrDefault(g.Key), faces);
                skSets.Add(g.First());
            }
        // fleta e prerjeve: skicat në krah të prerjes kur ka vend (blloku mbush gjerësinë e fletës)
        if (around) return d;
        var pos = skSets.Where(book.PosOf.ContainsKey).Select(b => book.PosOf[b]).Distinct().OrderBy(x => x).ToList();
        sig = string.Join(",", pos) + "|" + string.Join(",", horFaces.OrderBy(x => x.Key).Select(x => $"{x.Key}×{x.Value}"));
        if (like > 0 && pos.Count > 0)
        {
            d.T(new P2(e.MinX, e.MinY - 5), 1.8, $"Skicat {string.Join(", ", pos)}: si te prerja {like}-{like}", Layers.Text);
            return d;
        }
        double sideW = fitW - e.W - 10;
        if (sideW >= 100)
        {
            var sk2 = Sketches(book, skSets, sideW, k, horFaces);
            var se = sk2.Extents;
            if (sk2.Items.Count == 0) return d;
            if (se.W <= sideW && se.H <= e.H + 40)
            {
                d.Add(sk2, new P2(e.MaxX + 10 - se.MinX, e.MaxY - se.MaxY));
                return d;
            }
        }
        var sk = Sketches(book, skSets, Math.Max(e.W, 120), k, horFaces);
        if (sk.Items.Count > 0)
        {
            var se = sk.Extents;
            d.Add(sk, new P2(e.MinX - se.MinX, e.MinY - 6 - se.MaxY));
        }
        return d;
    }

    /// <summary>
    /// Ana e jashtme e murit: larg qendrës së grupit (kafazi). Muri i vetëm: ana e sipërme e planit (e majta te muri vertikal),
    /// që plani të lexohet nga poshtë ose nga e djathta, si çdo vizatim.
    /// </summary>
    static int OutSide(WallAssembly a, WallStack s, P2 center)
    {
        if (a.Stacks.Count == 1) return s.U.X > 0.01 || Math.Abs(s.U.X) <= 0.01 && s.U.Y > 0 ? 1 : -1;
        var mid = s.At((s.U0 + s.U1) / 2, s.Base.Off);
        return (mid - center).Dot(s.N) >= 0 ? 1 : -1;
    }

    /// <summary>A e pret segmenti kutinë.</summary>
    static bool Cuts(P2 a, P2 b, Box q)
    {
        double t0 = 0, t1 = 1; var v = b - a;
        foreach (var (p, w, lo, hi) in new[] { (a.X, v.X, q.MinX, q.MaxX), (a.Y, v.Y, q.MinY, q.MaxY) })
        {
            if (Math.Abs(w) < 1e-9) { if (p <= lo || p >= hi) return false; continue; }
            double x = (lo - p) / w, y = (hi - p) / w; if (x > y) (x, y) = (y, x); t0 = Math.Max(t0, x); t1 = Math.Min(t1, y); if (t0 >= t1) return false;
        }
        return true;
    }

    static void SectionLabels(Drawing d, WallStack s, WallPlan pl, WallLevel L, WallBook book, double zc, int outSide, Func<P2, P2> M, Func<P2, P2> D, double k, int sc, List<List<P2>> others, List<List<P2>> columns, List<(P2 A, P2 B)> leaders)
    {
        var st = L.St;
        var outN = D(s.N * outSide);
        double vOut = st.Off + outSide * st.T / 2, vIn = st.Off - outSide * st.T / 2;
        double lab = 14 + ColumnOut(st, outSide, k);     // mm letre jashtë faqes (pas kuotave dhe kolonës)
        // betoni i një muri tjetër të grupit nën shkrimin
        bool OnWall(Box b)
        {
            int n = Math.Max(2, (int)Math.Ceiling(b.W / 1.5));
            return others.Concat(columns).Any(q => Enumerable.Range(0, n + 1).Any(i => new[] { b.MinY, b.MaxY }.Any(y => Geo.Inside(q, new P2(b.MinX + b.W * i / n, y)))));
        }
        bool Busy(Box b) => OnWall(b) || d.Items.Any(it =>
        {
            if (it is not (Text or Dim or Circle { Fill: false })) return false;
            var q = Box.Empty; if (it is Dim m)
            {
                // vija e kuotës (edhe e pjerrët) nëpër shkrim
                int n = Math.Max(1, (int)Math.Ceiling((m.DB - m.DA).Len)); var g = b.Inflate(0.4);
                return m.TextBox.Overlaps(b, 0.4) || Enumerable.Range(0, n + 1).Select(i => m.DA + (m.DB - m.DA) * ((double)i / n)).Any(z => z.X > g.MinX && z.X < g.MaxX && z.Y > g.MinY && z.Y < g.MaxY);
            }
            it.Extend(ref q); return q.Overlaps(b, 0.4);
        });
        // vijat e etiketave të vendosura: vija nuk pret shkrim, shkrimi nuk bie mbi vijë
        bool Crossed(Box b) { var g = b.Inflate(0.3); return leaders.Any(l => Cuts(l.A, l.B, g)); }
        bool Struck(P2 a, P2 b) => d.Items.Any(it =>
        {
            // vija e etiketës e shtrirë mbi një vijë kuote nuk dallohet prej saj
            if (it is Dim m) return Cuts(a, b, m.TextBox) || (b - a).Len > 1 && Math.Abs((m.DB - m.DA).Unit.Cross((b - a).Unit)) < 0.02 && Math.Abs((a - m.DA).Cross((m.DB - m.DA).Unit)) < 1.2 && Math.Min(Math.Max((a - m.DA).Dot((m.DB - m.DA).Unit), (b - m.DA).Dot((m.DB - m.DA).Unit)), (m.DB - m.DA).Len) - Math.Max(Math.Min((a - m.DA).Dot((m.DB - m.DA).Unit), (b - m.DA).Dot((m.DB - m.DA).Unit)), 0) > 2;
            if (it is not (Text or Circle { Fill: false })) return false; var q = Box.Empty; it.Extend(ref q); return Cuts(a, b, q.Inflate(0.2));
        });
        // vija nëpër një mur tjetër ose ngjitur me faqen e tij
        bool Along(P2 a, P2 v, double q) => q > 3 && Enumerable.Range(0, (int)(q - 3) + 1).Select(i => a + v * (3 + i)).Any(z => others.Any(o => Geo.Inside(o, z) || Geo.DistToPoly(o, z) < 1));
        void Label(P2 at, P2 dir, double dist, string text, int pos = 0)
        {
            // në një rresht, ose në dy kur mes dy mureve nuk nxë: numri i shufrave, pastaj stafat
            string[] one = { text }, two = text.IndexOf(" + ", StringComparison.Ordinal) is > 0 and var cut ? new[] { text[..cut], text[(cut + 3)..] } : one;
            Box At(P2 p, P2 v, double q, string[] ls)
            {
                double tw = ls.Max(l => TextMetrics.Width(l, 1.8)) + (pos > 0 ? 6 : 1), h = Math.Max(pos > 0 ? 2.1 : 1.1, ls.Length * 1.3 - 0.2); var c = M(p) + v * q;
                return v.X >= -0.3 ? new Box(c.X + 0.3, c.Y - h, c.X + tw, c.Y + h) : new Box(c.X - tw, c.Y - h, c.X - 0.3, c.Y + h);
            }
            double Row(P2 p, P2 v, double from, int n, string[] ls, bool strict) => Enumerable.Range(0, n).Select(i => from + 1.5 * i).FirstOrDefault(q => At(p, v, q, ls) is var b && !Busy(b) && (!strict || !Crossed(b) && !Struck(M(p), M(p) + v * q) && !Along(M(p), v, q)), -1);
            // mes dy mureve s'ka vend (këndi i ngushtë): etiketa kalon te faqja tjetër e murit
            var lc = s.Local(at); var at2 = s.At(lc.X, 2 * st.Off - lc.Y); var dir2 = dir * -1; var row = one; double free = -1;
            foreach (var (p, v, from, n, ls, strict) in new[] { (at, dir, dist, 18, one, true), (s.At(lc.X + 2.5 * sc, lc.Y), dir, dist, 18, one, true), (s.At(lc.X - 2.5 * sc, lc.Y), dir, dist, 18, one, true), (at2, dir2, dist, 14, one, true), (at, dir, 4.0, 12, two, true), (at2, dir2, 4.0, 12, two, true), (at, dir, dist, 9, one, false), (at2, dir2, dist, 14, one, false) })
                if ((ls.Length > 1 || ReferenceEquals(ls, one)) && (free = Row(p, v, from, n, ls, strict)) >= 0) { (at, dir, row) = (p, v, ls); break; }
            // asnjë vend krejt i lirë (mure që takohen me kënd të ngushtë): të paktën jo mbi një shkrim a flluskë tjetër
            bool Words(Box b) => d.Items.Any(it => { if (it is not (Text or Circle { Fill: false })) return false; var q = Box.Empty; it.Extend(ref q); return q.Overlaps(b, 0.4); });
            if (free < 0) foreach (var (p, v) in new[] { (at, dir), (at2, dir2) }) if (Enumerable.Range(0, 40).Select(i => 4 + 1.5 * i).FirstOrDefault(q => !Words(At(p, v, q, one)), -1) is var q0 && q0 > 0) { (at, dir, free) = (p, v, q0); break; }
            dist = free < 0 ? dist : free; bool right = dir.X >= -0.3;
            var a0 = M(at); var a1 = a0 + dir * dist;
            d.L(a0, a1, Layers.Thin); leaders.Add((a0, a1));
            double x = a1.X + (right ? 1 : -1);
            if (pos > 0)
            {
                d.Bubble(new P2(x + (right ? 2 : -2), a1.Y), pos);
                x += right ? 5 : -5;
            }
            for (int i = 0; i < row.Length; i++) d.T(new P2(x, a1.Y + (row.Length - 1) * 1.3 - 2.6 * i), 1.8, row[i], Layers.Text, right ? HA.Left : HA.Right, VA.Middle);
        }
        var bars = st.Bars;
        // vija e etiketës nuk kalon mbi numrat e kuotave (në mes të murit, të shtyllave dhe të dyerve)
        var nums = L.Piers.Select(q => (q.A + q.B) / 2).Concat(L.Doors.Select(o => (o.U0 + o.U1) / 2)).Append((st.U0 + st.U1) / 2).ToList();
        double Free(double u) => new[] { 0.0, 1, -1, 2, -2, 3, -3 }.Select(i => u + i * 1.5 * sc).FirstOrDefault(x => nums.All(m => Math.Abs(m - x) >= 3 * sc), u);
        // elementet skajore: numri i shufrave dhe stafat
        foreach (var z in L.Zones)
        {
            double um = z.Bars.Average();
            int n = 2 * z.Bars.Count;
            var vs = bars.FirstOrDefault(b => b.Part == WallPart.EndVert && BarsAtZ(b, zc).Any(q => Math.Abs(s.Local(q.XY).X - um) < Math.Abs(z.Bars[^1] - z.Bars[0]) / 2 + 1));
            // te kthesa: një etiketë për të dy krahët, te muri që e mban stafën
            if (z.Bend is { } bend) { if (!bend.Owner(pl) && others.Count > 1) continue; n = bend.Bars; }
            var outer = WallBend.Outer(pl, L, z); var hs = outer.FirstOrDefault();
            string hoop = string.Join(" / ", outer.Select(b => Num.Cm5(b.Spacing)).Distinct());
            Label(s.At(Free(um), vOut), outN, lab + 6, $"{n}Ø{pl.EndDia(st)}" + (hs is not null ? $" + StØ{hs.Dia}/{hoop}" : ""), hs is not null && book.PosOf.TryGetValue(hs, out var hp) ? hp : 0);
        }
        // trupi: vertikalet dhe horizontalet në çdo faqe
        var web = L.Us.Where(x => x.Zone is null && L.OpeningsAt(zc).All(w => x.U < w.U0 || x.U > w.U1)).Select(x => x.U).ToList();
        if (web.Count > 0)
        {
            // në copën e plotë me më shumë vertikale (jo nëpër hapje): vertikalja e mesit; horizontalet pak më tej, brenda së njëjtës copë
            var (pa, pb) = SolidAt(L, zc).MaxBy(q => web.Count(u => u > q.A && u < q.B)); var mine = web.Where(u => u > pa && u < pb).ToList();
            double um = mine.Count > 0 ? mine[mine.Count / 2] : web[web.Count / 2], uh = Math.Min(um + Math.Min(400, (pb - pa) / 4), Math.Max(um, pb - 3 * sc));
            string vt = pl.BodyDia(st, 1) == pl.BodyDia(st, -1) ? $"2×Ø{pl.BodyDia(st, -pl.Earth)}/{Num.Cm5(pl.VStep(st))}" : $"Ø{pl.BodyDia(st, outSide)}/{Num.Cm5(pl.VStep(st))} + Ø{pl.BodyDia(st, -outSide)}/{Num.Cm5(pl.VStep(st))}";
            Label(s.At(Free(um), vOut), outN, lab, vt + " vertikale");
            var hh = bars.Where(b => b.Part == WallPart.HorHoop).OrderBy(b => Math.Abs(b.Curve[0].Z - zc)).FirstOrDefault();
            var hu = bars.Where(b => b.Part == WallPart.HorU).OrderBy(b => Math.Abs(b.Curve[0].Z - zc)).FirstOrDefault();
            if (hh is not null && book.PosOf.TryGetValue(hh, out var hp))
                Label(s.At(uh, vIn), outN * -1, 12, $"stafë horizontale e mbyllur Ø{pl.HorDia(st)}/{Num.Cm5(pl.HStep(st))}", hp);
            else if (hu is not null && book.PosOf.TryGetValue(hu, out var up))
                Label(s.At(uh, vIn), outN * -1, 12, $"2 U horizontale Ø{pl.HorDia(st)}/{Num.Cm5(pl.HStep(st))} (një për faqe)", up);
            else
                Label(s.At(uh, vIn), outN * -1, 12, $"2×Ø{pl.HorDia(st)}/{Num.Cm5(pl.HStep(st))} horizontale");
            var ld = bars.FirstOrDefault(b => b.Part == WallPart.Link);
            if (ld is not null && book.PosOf.TryGetValue(ld, out var lp))
                Label(s.At(s.Local(ld.Curve[0].XY).X, st.Off), outN * -1, 20, $"lidhëse Ø{ld.Dia}", lp);
        }
        // kapëset U te skajet dhe L te qoshet
        foreach (var b in bars.Where(b => b.Part is WallPart.EndCap or WallPart.Corner).GroupBy(b => book.PosOf.GetValueOrDefault(b)).Select(g => g.First()))
        {
            if (!book.PosOf.TryGetValue(b, out var bp)) continue;
            var c0 = b.Curve[1].XY;
            // U-ja brenda kolonës: etiketa del nga krahu i saj, pas faqes së kolonës
            if (b.Part == WallPart.EndCap)
                foreach (var e in new[] { L.E0, L.E1 })
                    if (e.Column is { } ec && s.Local(c0) is var lc && lc.X > ec.U0 - 20 && lc.X < ec.U1 + 20) c0 = s.At(e.Face + Math.Sign(e.Face - e.Far) * 350, lc.Y);
            Label(c0, b.Part == WallPart.Corner ? outN : outN * -1, b.Part == WallPart.Corner ? 14 : 10,
                  $"{(b.Part == WallPart.Corner ? "L" : "U")} Ø{b.Dia}/{Num.Cm5(pl.HStep(st))}", bp);
        }
    }

    /// <summary>
    /// Skicat e stafave dhe kapëseve nën prerje, NË SHKALLËN E PRERJES (si te kolonat: stafat sa prerja), me numrin,
    /// brinjët në cm dhe "Ø8 L=…".
    /// </summary>
    static Drawing Sketches(WallBook book, List<RebarSet> sets, double maxW, double k, Dictionary<int, int>? horFaces = null)
    {
        var d = new Drawing("skicat");
        var pos = sets.Where(b => book.PosOf.ContainsKey(b)).Select(b => book.PosOf[b]).Distinct().OrderBy(x => x).ToList();
        if (pos.Count == 0) return d;
        horFaces ??= new();
        var hpos = pos.Where(horFaces.ContainsKey).ToList();
        pos = pos.Except(hpos).ToList();
        double x = 0, y = -4, rowH = 0;
        if (maxW >= 130)
            d.T(new P2(0, 3), 2.2, hpos.Count > 0 ? "SKICAT E HORIZONTALEVE, STAFAVE DHE KAPËSEVE (në shkallën e prerjes, brinjët në cm)" : "SKICAT E STAFAVE DHE KAPËSEVE (në shkallën e prerjes, brinjët në cm)", Layers.Text, HA.Left, VA.Bottom, 0, true);
        else
        {
            // kolonë e ngushtë (në krah të prerjes): titulli në dy rreshta
            d.T(new P2(0, 3), 2.2, hpos.Count > 0 ? "SKICAT E HORIZONTALEVE DHE STAFAVE" : "SKICAT E STAFAVE DHE KAPËSEVE", Layers.Text, HA.Left, VA.Bottom, 0, true);
            d.T(new P2(0, 0), 1.8, "(në shkallën e prerjes, brinjët në cm)", Layers.Text, HA.Left, VA.Bottom);
            y = -6;
        }
        // horizontalet e thyera: rresht më vete, në shkallën e prerjes (ose më e vogël kur s'nxë)
        foreach (var nr in hpos)
        {
            var ps = book.Positions.First(q => q.Nr == nr);
            var hs = HorSketch(ps, k, horFaces[nr], maxW, sets.First(b => book.PosOf.TryGetValue(b, out int q) && q == nr).Spacing);
            if (hs.Items.Count == 0) continue;
            var he = hs.Extents;
            d.Add(hs, new P2(2 - he.MinX, y - 2 - he.MaxY));
            y -= he.H + 6;
        }
        foreach (var nr in pos)
        {
            var ps = book.Positions.First(q => q.Nr == nr);
            var shape = TrueSketch(ps, k);
            if (shape.Items.Count == 0) continue;
            var se = shape.Extents;
            // stafat e gjata të krahëve: zvogëlohen sa të nxënë në rresht (pa shkallë)
            if (se.W > maxW - 14)
            {
                shape = TrueSketch(ps, k * (maxW - 14) / se.W);
                se = shape.Extents;
            }
            double w = 6 + se.W + 6, h = se.H + 5;
            if (x > 0 && x + w > maxW) { x = 0; y -= rowH + 4; rowH = 0; }
            d.Add(shape, new P2(x + 6 - se.MinX, y - se.MaxY));
            d.Bubble(new P2(x + 2.2, y - se.H / 2), ps.Nr, 2.0);
            d.T(new P2(x + 6, y - se.H - 1.4), 1.6, $"Ø{ps.Dia:0} L={Num.Cm(ps.Length)}", Layers.Text, HA.Left, VA.Top);
            x += w + 3;
            rowH = Math.Max(rowH, h);
        }
        return d;
    }

    /// <summary>
    /// Horizontalja e thyer si te Objekti D: një shufër për faqe, thyerjet drejt njëra-tjetrës (brenda elementit skajor),
    /// brinjët në cm (skajet dhe mesi jashtë, thyerjet midis shufrave) dhe "(nr) ShØ12/15 L=285" djathtas.
    /// </summary>
    static Drawing HorSketch(Position ps, double k, int faces, double maxW, double step)
    {
        var d = new Drawing();
        var sk = ps.Sketch;
        if (sk.Count < 2) return d;
        double a0 = sk.Min(q => q.Y), a1 = sk.Max(q => q.Y);
        double kk = Math.Min(k, Math.Max(20, maxW - 48) / Math.Max(a1 - a0, 1));
        int lm = Enumerable.Range(1, sk.Count - 1).OrderByDescending(j => (sk[j] - sk[j - 1]).Len).First();
        double latMain = (sk[lm].X + sk[lm - 1].X) / 2;
        const double c = 1.5, gap = 8.5;
        string tx = $"ShØ{ps.Dia:0}/{Num.Cm5(step)}  L={Num.Cm(ps.Length)}";
        for (int f = 0; f < Math.Max(1, faces); f++)
        {
            double yb = -f * gap, sg = f == 0 ? -1 : 1;
            var pts = sk.Select(q => new P2((q.Y - a0) * kk, yb + (Math.Abs(q.X - latMain) > 1 ? sg * c : 0))).ToList();
            d.Add(new PLine(pts, false, Layers.Bar));
            for (int j = 1; j < sk.Count; j++)
            {
                double l = (sk[j] - sk[j - 1]).Len;
                if (l < 60) continue;
                var m = (pts[j] + pts[j - 1]) / 2;
                bool flat = Math.Abs(pts[j].Y - pts[j - 1].Y) < 0.1;
                if (flat) d.T(new P2(m.X, pts[j].Y - sg * 0.7), 1.5, Num.Cm5(l), Layers.Text, HA.Center, sg < 0 ? VA.Bottom : VA.Top);
                else d.T(new P2(m.X, Math.Min(pts[j].Y, pts[j - 1].Y) * (sg < 0 ? 1 : 0) + Math.Max(pts[j].Y, pts[j - 1].Y) * (sg < 0 ? 0 : 1) + sg * 0.5), 1.3,
                         Num.Cm5(l), Layers.Text, HA.Center, sg < 0 ? VA.Top : VA.Bottom);
            }
            double xe = (a1 - a0) * kk + 3;
            d.Bubble(new P2(xe + 1.8, yb), ps.Nr, 1.8);
            d.T(new P2(xe + 4.4, yb), 1.7, tx, Layers.Text, HA.Left, VA.Middle);
        }
        return d;
    }

    /// <summary>
    /// Skica e një pozicioni në shkallën k: stafa e mbyllur me grepat 135° dhe përmasat jashtë–jashtë; shufra e hapur
    /// (U, L, kapëse) me gjatësinë e çdo brinje. Brinjët në 5 mm.
    /// </summary>
    /// <summary>Stafa në prerje: e mbyllur me grepin 135° te qoshja e parë, ose stafa C me grepat rreth dy shufrave.</summary>
    static void StirrupInPlan(Drawing d, RebarSet b, List<P2> pts, double k)
    {
        if (b.Shape == "C" && pts.Count == 2) { d.Add(new PLine(Hoop.TiePath(pts[0], pts[1], Math.Max(0.5, 12 * k), Math.Min(2.0, 80 * k)), false, Layers.Stirrup)); return; }
        d.Add(new PLine(pts, true, Layers.Stirrup));
        var c0 = pts[0]; var into = pts.Count > 6 ? ((pts[1] - c0).Unit + (pts[^2] - c0).Unit).Unit : (Geo.Centroid(pts.Take(pts.Count - 1).ToList()) - c0).Unit;
        d.L(c0, c0 + into * Math.Min(2.0, 70 * k * 2), Layers.Stirrup);
    }

    /// <summary>Skica e stafës C ose e stafës me shumë brinjë: çdo brinjë jashtë–jashtë dhe këndi i thyerjes.</summary>
    static void BentSketch(Drawing d, List<P2> pts, List<P2> real, double k, double dia, string layer = Layers.Bar)
    {
        int n = pts.Count;
        if (n == 2)
        {
            var path = Hoop.TiePath(pts[0], pts[1], Math.Max(0.5, 12 * k), 1.6); d.Add(new PLine(path, false, layer));
            var nn = (pts[1] - pts[0]).Unit.Perp * -1;
            d.T((pts[0] + pts[1]) / 2 + nn * 1.4, 1.4, Num.Cm5((real[1] - real[0]).Len + dia), Layers.Text, HA.Center, VA.Middle, Upright((pts[1] - pts[0]).Unit));
            return;
        }
        d.Add(new PLine(pts, true, layer));
        var i0 = ((pts[1] - pts[0]).Unit + (pts[^1] - pts[0]).Unit).Unit; d.L(pts[0], pts[0] + i0 * 1.8, layer);
        double sg = Geo.Area(real) > 0 ? 1 : -1; var outer = Geo.Offset(real, -sg * dia / 2.0);
        for (int i = 0; i < n; i++)
        {
            P2 a = pts[i], e = pts[(i + 1) % n]; var u = (e - a).Unit; var nn = new P2(u.Y, -u.X) * sg;
            if ((e - a).Len >= 1) d.T((a + e) / 2 + nn * 1.3, 1.4, Num.Cm5((outer[(i + 1) % n] - outer[i]).Len), Layers.Text, HA.Center, VA.Middle, Upright(u));
            // këndi i thyerjes, brenda stafës te kulmi i dalë
            var w = (pts[(i - 1 + n) % n] - a).Unit; double ang = Math.Acos(Math.Clamp(u.Dot(w), -1, 1)) * 180 / Math.PI;
            if (Math.Abs(ang - 90) > 2 && (pts[(i - 1 + n) % n] - a).Cross(e - a) * sg < 0) d.T(a + (u + w).Unit * 2.6, 1.3, $"{ang:0}°", Layers.Text, HA.Center, VA.Middle);
        }
    }

    /// <summary>Këndi i shkrimit përgjatë u, gjithmonë i lexueshëm.</summary>
    static double Upright(P2 u) { double a = Math.Atan2(u.Y, u.X); return a > Math.PI / 2 + 0.01 ? a - Math.PI : a <= -Math.PI / 2 + 0.01 ? a + Math.PI : a; }

    static Drawing TrueSketch(Position ps, double k)
    {
        var d = new Drawing();
        var sk = ps.Sketch;
        if (sk.Count < 2) return d;
        if (ps.Role == BarRole.Stirrup && (sk.Count == 2 || sk.Count > 5))
        {
            // stafa C dhe stafa e thyer te kthesa e murit
            var bs = Box.Empty; foreach (var q in sk) bs.Add(q); var ln = sk.Select(q => (q - bs.Min) * k).ToList();
            BentSketch(d, ln, sk, k, ps.Dia); return d;
        }
        if (ps.Role == BarRole.Stirrup)
        {
            var pts = sk.Select(q => q * k).ToList();
            var b = Box.Empty; foreach (var q in pts) b.Add(q);
            pts = pts.Select(q => q - b.Min).ToList();
            d.Add(new PLine(pts, true, Layers.Bar));
            // grepat te qoshja lart-majtas
            var c = pts.OrderBy(q => (q - new P2(0, b.H)).Len).First();
            var into = (new P2(b.W / 2, b.H / 2) - c).Unit;
            d.L(c, c + into * 2.2, Layers.Bar);
            d.L(c + new P2(0.6, 0), c + new P2(0.6, 0) + into * 2.2, Layers.Bar);
            var raw = Box.Empty; foreach (var q in sk) raw.Add(q);
            d.T(new P2(b.W / 2, b.H + 0.5), 1.5, Num.Cm5(raw.W + ps.Dia), Layers.Text, HA.Center, VA.Bottom);
            d.T(new P2(b.W + 0.6, b.H / 2), 1.5, Num.Cm5(raw.H + ps.Dia), Layers.Text, HA.Left, VA.Middle);
            return d;
        }
        // e hapur: drejtimi gjatësor horizontal
        var op = sk.Select(q => new P2(q.Y, q.X) * k).ToList();
        var bb = Box.Empty; foreach (var q in op) bb.Add(q);
        op = op.Select(q => q - bb.Min).ToList();
        d.Add(new PLine(op, false, Layers.Bar));
        var cen = new P2(bb.W / 2, bb.H / 2);
        for (int i = 1; i < sk.Count; i++)
        {
            double len = (sk[i] - sk[i - 1]).Len;
            if (len < 60) continue;
            var m = (op[i] + op[i - 1]) / 2; var v = (op[i] - op[i - 1]).Unit; var n = v.Perp;
            if (n.Dot(m - cen) < 0 && bb.H > 0.5) n = n * -1;
            if (bb.H <= 0.5) n = new P2(0, 1);
            bool horiz = Math.Abs(v.X) > 0.7;
            d.T(m + n * 0.6, 1.5, Num.Cm5(len), Layers.Text, horiz ? HA.Center : (n.X > 0 ? HA.Left : HA.Right), horiz ? (n.Y > 0 ? VA.Bottom : VA.Top) : VA.Middle);
        }
        return d;
    }

    // ------------------------------------------------------------------ pamjet

    /// <summary>Radha e pamjeve: muret e kafazit kundër orës nga jugu (si emrat MURI 1…4).</summary>
    static List<WallStack> ElevationOrder(WallAssembly a) => a.Stacks.OrderBy(s => s.Mark, NaturalComparer.Instance).ToList();

    /// <summary>Nga cila anë shihet muri: kafazi nga jashtë; muri i vetëm nga poshtë planit (vertikali nga e djathta), në të njëjtin drejtim si prerja.</summary>
    static int ViewSide(WallAssembly a, WallStack s)
    {
        if (a.Stacks.Count == 1) return -OutSide(a, s, default);
        var bb = Box.Empty;
        foreach (var x in a.Stacks) foreach (var q in x.Outline(x.Base)) bb.Add(q);
        return OutSide(a, s, bb.Center);
    }

    static Drawing Elevation(VkProject p, WallStack s, WallPlan pl, WallBook book, int es, int view, bool core, Urim r,
                             IReadOnlyList<LintelItem>? lint = null, Dictionary<string, string>? lintNames = null)
    {
        double k = 1.0 / es;
        var d = new Drawing("pamja") { Tag = $"mur:{Rules.WallDetailer.Key(s)}@{es}" };
        var b0 = pl.Levels[0];
        // me kolonat në skaje: pamja i përfshin, sepse horizontalet hyjnë në to
        static double Lo(WallLevel L) => Math.Min(L.Ue0, L.E0.Kind == EndKind.Column ? L.E0.Far : L.Ue0);
        static double Hi(WallLevel L) => Math.Max(L.Ue1, L.E1.Kind == EndKind.Column ? L.E1.Far : L.Ue1);
        double uMin = pl.Levels.Min(Lo), uMax = pl.Levels.Max(Hi), uMid = (uMin + uMax) / 2;
        // parë nga +N: u rritet majtas
        double sx = view > 0 ? -1 : 1;
        double X(double u) => sx * (u - uMid) * k;
        double zb = s.Bottom;
        double Y(double z) => (z - zb) * k;
        double halfW = (uMax - uMin) / 2 * k;
        // themeli / soleta poshtë
        double fw = halfW + 8;
        var fr = new[] { new P2(-fw, Y(s.FoundBot)), new P2(fw, Y(s.FoundBot)), new P2(fw, Y(s.FoundTop)), new P2(-fw, Y(s.FoundTop)) };
        d.Add(new Hatch(fr, Layers.ConcreteFill));
        d.L(fr[0], fr[1], Layers.Concrete); d.L(fr[3], fr[2], Layers.Concrete);
        Break(d, fr[0], fr[3]); Break(d, fr[1], fr[2]);
        if (s.OnWall)
        {
            // muri i bazamentit vazhdon në të dyja anët; themeli nën të
            d.L(new P2(-fw, Y(s.WallBase)), new P2(fw, Y(s.WallBase)), Layers.Concrete);
            d.T(new P2(0, Y(s.FoundBot) - 1.2), 2.0, $"MURI MBI MURIN E BAZAMENTIT {s.WallBaseMark} t={Num.F(s.WallBaseT / 10)}", Layers.Text, HA.Center, VA.Top);
        }
        if (s.OnSlab) d.T(new P2(0, Y(s.FoundBot) - 1.2), 2.0, "SOLETË", Layers.Text, HA.Center, VA.Top);
        if (s.OnBeam && s.Foundation is { } fb)
            d.T(new P2(0, Y(s.FoundBot) - 1.2), 2.0, $"MURI MBI TRA {(fb.Mark.Length > 0 ? fb.Mark + " " : "")}{Num.F(fb.B / 10)}x{Num.F(fb.H / 10)}", Layers.Text, HA.Center, VA.Top);

        // muret që e takojnë (T) ose e kalojnë (+) këtë mur: vija të ndërprera në lartësinë e tyre, emri nën themel
        foreach (var j in s.Joints.Where(j => j.End == -1).GroupBy(j => Math.Round(j.OtherU / 50)).Select(g => g.First()))
        {
            double z0 = Math.Max(s.Bottom, j.Other.Bottom), z1 = Math.Min(s.Top, j.Other.Top), ht = j.Other.Base.T / 2;
            if (z1 <= z0) continue;
            foreach (var u in new[] { j.OtherU - ht, j.OtherU + ht }) d.L(new P2(X(u), Y(z0)), new P2(X(u), Y(z1)), Layers.Hidden);
            int cut = j.Other.Mark.LastIndexOf("– ", StringComparison.Ordinal);
            if (!s.OnWall && !s.OnSlab && !s.OnBeam)
                d.T(new P2(X(j.OtherU), Y(s.FoundBot) - 1.2), 1.7, cut >= 0 ? j.Other.Mark[(cut + 2)..] : j.Other.Mark, Layers.Text, HA.Center, VA.Top);
        }

        double xDim = -fw - 3, xLev = xDim - 17;
        // kolona e etiketave të katit (djathtas murit), pastaj korsitë e vertikaleve
        // vizoret djathtas murit (si Objekti D): zonat e stafave, krehri i stafave, krehri i horizontaleve; pastaj korsitë
        bool zones = pl.Levels.Any(L => L.Zones.Count > 0);
        double xR = halfW + 7, xHc = zones ? xR + 6 : xR, xSh = xHc + (zones ? 7 : 2), xLab = xSh + 8;
        // etiketat e hapjeve të katit (arkitra, rreth hapjes): edhe për gjerësinë e kolonës së tyre
        var beams = lint ?? Lintels(s, pl, book);
        List<(List<int> Pos, string Text)> Labs(WallStorey st)
        {
                var lab = new List<(List<int> Pos, string Text)>();
                List<int> P(IEnumerable<RebarSet> sets) => sets.Select(b => book.PosOf.GetValueOrDefault(b)).Where(x => x > 0).Distinct().OrderBy(x => x).Take(3).ToList();
                // një etiketë për çdo tip arkitre të katit: shufrat dhe stafat e një arkitre, jo shuma e të gjitha dyerve
                foreach (var g in beams.Where(x => ReferenceEquals(x.L.St, st)).GroupBy(x => x.Sig))
                {
                    var it = g.First(); var ar = it.Bars;
                    // kuota e shufrës = segmenti horizontal (kthimet 90° janë këmbë vertikale)
                    double BarZ(RebarSet b) => b.Curve.Count >= 3 ? b.Curve[1].Z : b.Curve[0].Z;
                    var zs = ar.SelectMany(b => Enumerable.Range(0, b.Count).Select(j => (Z: BarZ(b) + b.Offset(j).Z, D: b.Dia))).ToList();
                    double zMax = zs.Max(x => x.Z), zMin = zs.Min(x => x.Z);
                    double near = 2 * ar.Max(b => b.Dia) + 32; int nt = zs.Count(x => x.Z > zMax - near), nb = zs.Count(x => x.Z < zMin + near), nsk = zs.Count - nt - nb;
                    var sa = it.Hoops.Count > 0 ? it.Hoops[0].B : null; string det = lintNames?.GetValueOrDefault(it.Sig) ?? "";
                    lab.Add((P(ar.Concat(sa is null ? Array.Empty<RebarSet>() : new[] { sa })),
                             (g.Count() > 1 ? $"{g.Count()} arkitra " : "arkitra ") + $"{nt}+{nb}Ø{ar.OrderByDescending(b => b.Dia).First().Dia}" + (nsk > 0 ? $" + {nsk}Ø{zs.Where(x => x.Z <= zMax - near && x.Z >= zMin + near).Select(x => x.D).First()} anësore" : "") +
                             (sa is not null ? $", StØ{sa.Dia}/{Num.Cm5(sa.Spacing)}" : "") +
                             (det.Length > 0 ? $"\ndetaji {det}" : "")));
                }
                var tr = st.Bars.Where(b => b.Part is WallPart.Trim or WallPart.Diag).ToList();
                if (tr.Count > 0)
                    lab.Add((P(tr), "rreth hapjes" + (tr.Any(b => b.Part == WallPart.Trim) ? $" Ø{tr.Where(b => b.Part == WallPart.Trim).Max(b => b.Dia)}" : "") +
                                   (tr.Any(b => b.Part == WallPart.Diag) ? $" + diag. Ø{tr.First(b => b.Part == WallPart.Diag).Dia}" : "")));
                foreach (var g in st.Bars.Where(b => b.Part == WallPart.Own).GroupBy(b => book.PosOf.GetValueOrDefault(b))) lab.Add((P(g), $"shtesë {g.Sum(b => b.Count)}Ø{Num.F(g.First().Dia)}"));
            return lab;
        }
        // kolona e etiketave: flluskat, dhe nën to teksti i thyer në rreshta të shkurtër – kolona e ngushtë e mban murin në A2
        static List<string> LabLines(string s) => s.Split('\n').SelectMany(x => TitleBlock.Wrap(x, 30, 1.7)).ToList();
        double labW = pl.Levels.SelectMany(L => Labs(L.St)).Select(x => Math.Max(x.Pos.Count * 4.2, LabLines(x.Text).Max(t => TextMetrics.Width(t, 1.7))) + 4)
                        .DefaultIfEmpty(0).Max();
        bool grouped = pl.Levels.Any(L => L.St.Bars.Any(b => WallPart.IsVertical(b.Part) && b.Group > 0));
        double laneX0 = xLab + labW, laneW = 9, laneGW = 17, laneMax = laneX0;
        var tags = new List<Action>();
        var drawn = new List<(double X, double Lo, double Hi)>();   // korsitë kat për kat: për zinxhirin djathtas
        double lapLab = pl.Levels.SelectMany(L => L.St.Bars).Where(b => WallPart.IsVertical(b.Part)).Select(b => r.WallLap((int)Math.Round(b.Dia))).DefaultIfEmpty(0).Max();
        // kati i ulët (parapeti): shufra e poshtme del përbri gjithë lartësisë së tij, etiketa do vendin e vet mes dy korsive
        if (s.Storeys.Skip(1).Any(st => (st.Z1 - st.Z0 - lapLab) * k < 19)) laneW = 12;
        var levels = new List<(double Y, string Elev, string Name)> { (Y(b0.St.Z0), Num.Level(b0.St.Z0), b0.St.BaseName) };
        if (s.OnWall)
        {
            levels.Insert(0, (Y(s.WallBase), Num.Level(s.WallBase), p.LevelAt(s.WallBase, s.Mid)?.Name ?? ""));
            d.Add(new Dim(new P2(xDim, Y(b0.St.Z0)), new P2(xDim, Y(s.WallBase)), -4, es, Layers.Dim));
        }
        int vf = view;    // faqja e dukshme (+1/−1 sipas N)

        for (int i = 0; i < pl.Levels.Count; i++)
        {
            var L = pl.Levels[i]; var st = L.St;
            double y0 = Y(st.Z0), y1 = Y(st.Z1), ys = Y(st.Z1 - st.SlabDepth);
            double xa = X(Lo(L)), xb = X(Hi(L));
            // kolonat që muri takon: brezi i tyre dhe emri; armimi i tyre është në fletën e kolonës
            foreach (var c in st.Columns)
            {
                var q0 = new P2(X(c.U0), y0); var q1 = new P2(X(c.U1), y1);
                d.Add(new Hatch(new[] { q0, new P2(q1.X, y0), q1, new P2(q0.X, y1) }, Layers.ConcreteFill));
                foreach (var x in new[] { q0.X, q1.X }) d.L(new P2(x, y0), new P2(x, y1), Layers.Concrete);
                d.T(new P2((q0.X + q1.X) / 2, y0 + 0.62 * (y1 - y0)), 1.8, c.Label, Layers.Text, HA.Center, VA.Middle, Math.PI / 2);
            }
            // faqet e murit
            d.L(new P2(xa, y0), new P2(xa, y1), Layers.Concrete);
            d.L(new P2(xb, y0), new P2(xb, y1), Layers.Concrete);
            // soleta (e fshehur pas murit)
            d.L(new P2(Math.Min(xa, xb), ys), new P2(Math.Max(xa, xb), ys), Layers.Hidden);
            levels.Add((y1, Num.Level(st.Z1), st.TopName));
            // hapjet: drejtkëndësh me kryq, emri vertikal brenda
            foreach (var o in L.Doors.Concat(L.Windows))
            {
                var pa = new P2(X(o.U0), Y(o.Z0)); var pb = new P2(X(o.U1), Y(o.Z1));
                d.Rect(pa, pb, Layers.Concrete);
                d.L(pa, pb, Layers.Thin); d.L(new P2(pa.X, pb.Y), new P2(pb.X, pa.Y), Layers.Thin);
                var c = (pa + pb) / 2;
                d.T(c + new P2(-0.9, 0), 1.5, $"{(o.IsDoor ? "DERË" : "DRITARE")} {Num.Cm(o.Width)}/{Num.Cm(o.Height)}", Layers.Text, HA.Center, VA.Middle, Math.PI / 2);
            }
            // faqja e një shufre: mesi i segmentit më të gjatë (0 = të dy faqet, p.sh. stafat horizontale)
            int Side(RebarSet b)
            {
                if (b.Part == WallPart.HorHoop) return 0;
                int m = Enumerable.Range(1, b.Curve.Count - 1).OrderByDescending(q => (b.Curve[q] - b.Curve[q - 1]).Len).First();
                double v = s.Local(((b.Curve[m] + b.Curve[m - 1]) * 0.5).XY).Y - st.Off;
                return Math.Abs(v) < 1 ? 0 : Math.Sign(v);
            }
            // ---- rrjeta (si Objekti D): të gjitha vertikalet dhe horizontalet e faqes së dukshme, vija të holla
            var hor = st.Bars.Where(b => WallPart.IsHor(b.Part)).ToList();
            foreach (var b in st.Bars.Where(b => WallPart.IsVertical(b.Part)).Concat(hor))
            {
                int sd = Side(b);
                if (pl.Seismic && sd != 0 && sd != vf) continue;
                for (int j = 0; j < b.Count; j++)
                {
                    var off = b.Offset(j);
                    var pts = b.Curve.Select(q => { var l = s.Local((q + off).XY); return new P2(X(l.X), Y(q.Z + off.Z)); }).ToList();
                    d.Add(new PLine(pts, false, Layers.BarThin));
                }
            }
            // arkitrat dhe shufrat e hapjeve
            foreach (var b in st.Bars.Where(b => b.Part is WallPart.Lintel or WallPart.Trim or WallPart.Diag or WallPart.Own))
                for (int j = 0; j < b.Count; j++)
                {
                    var off = b.Offset(j);
                    d.Add(new PLine(b.Curve.Select(q => { var l = s.Local((q + off).XY); return new P2(X(l.X), Y(q.Z + off.Z)); }).ToList(), false, Layers.Bar));
                }
            foreach (var b in st.Bars.Where(b => b.Part == WallPart.LintelHoop))
                for (int j = 0; j < b.Count; j++)
                {
                    var q0 = b.Curve[0] + b.Offset(j);
                    double u = s.Local(q0.XY).X;
                    d.L(new P2(X(u), Y(b.Curve.Min(q => q.Z))), new P2(X(u), Y(b.Curve.Max(q => q.Z))), Layers.BarThin);
                }
            // copat e soletave në të dy anët
            if (i < pl.Levels.Count - 1 || st.SlabDepth > 0)
                foreach (var (xf, sg) in new[] { (Math.Min(xa, xb), -1.0), (Math.Max(xa, xb), 1.0) })
                {
                    double xo = xf + sg * 4;
                    d.L(new P2(xf, y1), new P2(xo, y1), Layers.Concrete);
                    d.L(new P2(xf, ys), new P2(xo, ys), Layers.Concrete);
                    Break(d, new P2(xo, ys), new P2(xo, y1));
                }
            // kuotat e katit
            d.Add(new Dim(new P2(xDim, y1), new P2(xDim, y0), -4, es, Layers.Dim));

            // ---- vizorja e stafave të skajit: zinxhiri i zonave (soleta | skaji | mesi | skaji) + krehri "StØ8/10"
            var zn0 = L.Zones.OrderBy(z => z.Min).FirstOrDefault();
            var hoops = st.Bars.Where(b => b.Part == WallPart.Hoop).ToList();
            if (zn0 is not null && hoops.Count > 0)
            {
                var hz = WallBend.Outer(pl, L, zn0)
                              .SelectMany(b => Enumerable.Range(0, b.Count).Select(j => Math.Round(b.Curve[0].Z + b.Offset(j).Z)))
                              .Distinct().OrderBy(q => q).ToList();
                // brenda murit të bazamentit (OnWall): krehri i vet me një hap
                var hb = i == 0 && s.OnWall ? hz.Where(z => z < st.Z0 - 1).ToList() : new List<double>();
                if (hb.Count > 1)
                {
                    hz = hz.Where(z => z >= st.Z0 - 1).ToList();
                    d.L(new P2(xHc, Y(s.WallBase)), new P2(xHc, y0), Layers.Thin);
                    foreach (var zz in hb) d.L(new P2(xHc, Y(zz)), new P2(xHc + 1.4, Y(zz)), Layers.Thin);
                    d.T(new P2(xHc + 3.6, (Y(hb[0]) + Y(hb[^1])) / 2), 1.6, $"StØ{pl.DstOf(pl.Levels.First(x => x.St == st))}/{Num.Cm5(hb[1] - hb[0])}", Layers.Text, HA.Center, VA.Middle, Math.PI / 2);
                }
                var runs = new List<(double A, double B, double S)>();
                for (int m = 0; m < hz.Count; m++)
                {
                    if (runs.Count > 0 && (runs[^1].S == 0 || Math.Abs(hz[m] - runs[^1].B - runs[^1].S) < 3))
                        runs[^1] = (runs[^1].A, hz[m], hz[m] - runs[^1].B);
                    else runs.Add((hz[m], hz[m], 0));
                }
                for (int m = 0; m < runs.Count; m++) if (runs[m].S == 0) runs[m] = runs[m] with { S = m > 0 ? runs[m - 1].S : m + 1 < runs.Count ? runs[m + 1].S : pl.SNorm };
                var chain = new List<double> { st.Z0 };
                for (int m = 0; m + 1 < runs.Count; m++)
                {
                    // kufiri: stafa e skajshme e zonës më të dendur, në 5 cm të plotë nga soleta (si te dritarja e armimit)
                    double under = st.Z1 - st.SlabDepth, zc = runs[m].S <= runs[m + 1].S ? st.Z0 + Num.Round(runs[m].B - st.Z0, 50) : under - Num.Round(under - runs[m + 1].A, 50);
                    if (zc > chain[^1] + 1 && zc < st.Z1 - st.SlabDepth - 1) chain.Add(zc);
                }
                if (st.SlabDepth > 0) chain.Add(st.Z1 - st.SlabDepth);
                chain.Add(st.Z1);
                d.DimRow(Enumerable.Range(0, chain.Count - 1).Select(m => new Dim(new P2(xR, Y(chain[m + 1])), new P2(xR, Y(chain[m])), 0, es, Layers.Dim)).ToList());
                d.L(new P2(xHc, y0), new P2(xHc, y1), Layers.Thin);
                foreach (var zz in hz) d.L(new P2(xHc, Y(zz)), new P2(xHc + 1.4, Y(zz)), Layers.Thin);
                foreach (var (ra, rb, rs) in runs)
                {
                    string tx = $"StØ{pl.DstOf(pl.Levels.First(x => x.St == st))}/{Num.Cm5(rs)}";
                    if ((rb - ra) * k < tx.Length * 1.05 + 1) continue;
                    d.T(new P2(xHc + 3.6, (Y(ra) + Y(rb)) / 2), 1.6, tx, Layers.Text, HA.Center, VA.Middle, Math.PI / 2);
                }
            }
            // ---- vizorja e horizontaleve: krehri i rreshtave dhe "(nr) ShØ12/15" për kat
            if (hor.Count > 0)
            {
                var rows = hor.Where(b => !pl.Seismic || Side(b) == 0 || Side(b) == vf)
                              .SelectMany(b => Enumerable.Range(0, b.Count).Select(j => Math.Round(b.Curve[0].Z + b.Offset(j).Z)))
                              .Distinct().OrderBy(q => q).ToList();
                if (rows.Count > 0)
                {
                    d.L(new P2(xSh, Y(rows[0])), new P2(xSh, Y(rows[^1])), Layers.Thin);
                    foreach (var zz in rows) d.L(new P2(xSh, Y(zz)), new P2(xSh + 1.4, Y(zz)), Layers.Thin);
                    var main = hor.OrderByDescending(b => b.Count * b.BarLength).First();
                    string tx = $"ShØ{pl.HorDia(st)}/{Num.Cm5(pl.HStep(st))}";
                    double ym = (Y(rows[0]) + Y(rows[^1])) / 2;
                    d.T(new P2(xSh + 3.6, ym + 1.6), 1.6, tx, Layers.Text, HA.Left, VA.Middle, Math.PI / 2);
                    if (book.PosOf.TryGetValue(main, out var hp)) d.Bubble(new P2(xSh + 3.6, ym - 0.6), hp, 1.6);
                }
            }

            // ---- etiketat e hapjeve (arkitra, rreth hapjes)
            var lab = Labs(st);
            double ly = Y(st.Z1 - st.SlabDepth) - 3.2;
            foreach (var (pos, text) in lab)
            {
                double xx = xLab;
                foreach (var nr in pos) { d.Bubble(new P2(xx + 2, ly), nr, 1.8); xx += 4.2; }
                ly -= 3.6;
                foreach (var t in LabLines(text)) { d.T(new P2(xLab, ly), 1.7, t, Layers.Text, HA.Left, VA.Middle); ly -= 2.6; }
                ly -= 1.8;
            }

            // ---- korsitë pa grupe (muret jo-sizmike): forma e çdo pozicioni vertikal të katit
            if (grouped) continue;
            var vsets = st.Bars.Where(b => WallPart.IsVertical(b.Part) && book.PosOf.ContainsKey(b)).GroupBy(b => book.PosOf[b]).OrderBy(g => g.Key).ToList();
            for (int j = 0; j < vsets.Count; j++)
            {
                var set = vsets[j].First();
                int n = vsets[j].Sum(x => x.Count);
                double lx = laneX0 + j * laneW + (i % 2) * laneW / 2;
                laneMax = Math.Max(laneMax, lx + laneW);
                LaneBar(set, n, lx, vsets[j].Key);
                drawn.Add((lx, set.Curve.Min(q => q.Z), set.Curve.Max(q => q.Z)));
            }
        }
        // zinxhiri djathtas korsive, si te kolonat (Urimi): ku fillon dhe ku mbaron çdo shufër kat për kat
        // (ankeri në themel, soleta, l0 mbi soletë, maja)
        if (!grouped && drawn.Count > 0)
        {
            double xc = laneMax + 2;
            var zs = new List<double>();
            foreach (var z in drawn.SelectMany(q => new[] { q.Lo, q.Hi }).OrderBy(z => z))
                if (zs.Count == 0 || z - zs[^1] > 25) zs.Add(z);
            d.DimRow(Enumerable.Range(0, zs.Count - 1).Select(j => new Dim(new P2(xc, Y(zs[j + 1])), new P2(xc, Y(zs[j])), 0, es, Layers.Dim)).ToList());
            foreach (var z in zs)
            {
                var near = drawn.Where(q => Math.Abs(q.Lo - z) <= 25 || Math.Abs(q.Hi - z) <= 25).ToList();
                if (near.Count == 0) continue;
                d.L(new P2(near.Max(q => q.X) + 0.8, Y(z)), new P2(xc + 1, Y(z)), Layers.Dim);
            }
            laneMax = xc + 4;
        }
        // ---- korsitë sipas grupeve (Objekti D): ○ ◐ ●, copat e çdo grupi njëra mbi tjetrën me mbivendosjen
        if (grouped)
        {
            var all = pl.Levels.SelectMany(L => L.St.Bars).Where(b => WallPart.IsVertical(b.Part) && b.Group > 0 && book.PosOf.ContainsKey(b)).ToList();
            var gs = all.Select(b => b.Group).Distinct().OrderBy(g => g).ToList();
            // copat e një grupi njëra mbi tjetrën ndajnë një korsi; ato që ecin përbri (pozicione të ndryshme në të njëjtin kat) marrin korsi më vete
            var chains = new List<(int Group, List<IGrouping<(double Z, int P), RebarSet>> Pieces)>(); double Foot(RebarSet b) => b.Curve.Min(q => q.Z); double Head(RebarSet b) => b.Curve.Max(q => q.Z);
            foreach (int g in gs)
            {
                int first = chains.Count;
                foreach (var q in all.Where(b => b.Group == g).GroupBy(b => (Z: Math.Round(Foot(b) / 10), P: book.PosOf[b])).OrderBy(x => x.Key.Z))
                {
                    var b = q.First(); int i = first; while (i < chains.Count && chains[i].Pieces[^1].First() is var o && Head(o) - Foot(b) > 0.5 * Math.Min(Head(o) - Foot(o), Head(b) - Foot(b))) i++;
                    if (i == chains.Count) chains.Add((g, new())); chains[i].Pieces.Add(q);
                }
            }
            for (int gi = 0; gi < chains.Count; gi++)
            {
                double lx0 = laneX0 + gi * laneGW; var pieces = chains[gi].Pieces;
                double prevTop = double.NaN;
                for (int pi = 0; pi < pieces.Count; pi++)
                {
                    var set = pieces[pi].First();
                    int n = pieces[pi].Sum(x => x.Count);
                    LaneBar(set, n, lx0 + (pi % 2) * 3.0, pieces[pi].Key.P);
                    // mbivendosja me copën poshtë
                    double zlo = set.Curve.Min(q => q.Z);
                    if (!double.IsNaN(prevTop) && prevTop > zlo + 1)
                        d.Add(new Dim(new P2(lx0 + 8.6, Y(prevTop)), new P2(lx0 + 8.6, Y(zlo)), 0, es, Layers.Dim));
                    prevTop = set.Curve.Max(q => q.Z);
                }
                laneMax = Math.Max(laneMax, lx0 + laneGW);
                // simboli i grupit mbi korsi
                double yt = Y(s.Top) + 4;
                GroupMark(d, new P2(lx0 + 1.5, yt), 0.9, chains[gi].Group);
            }
            // legjenda: "MURI M1: ○ 12Ø16  ◐ 14Ø16  ● 22Ø12" (shufrat në prerjen e katit të parë)
            double zl = (pl.Levels[0].St.Z0 + pl.Levels[0].St.Z1) / 2;
            double ly = Y(s.Top) + 9.5;
            d.T(new P2(laneX0, ly + 4), 1.8, $"{s.Mark.ToUpperInvariant()} – grupet e vertikaleve", Layers.Text, HA.Left, VA.Middle);
            double gx = laneX0;
            foreach (var g in gs)
            {
                var at = VertsAt(pl, zl).Where(x => x.B.Group == g).ToList();
                if (at.Count == 0) continue;
                GroupMark(d, new P2(gx + 1, ly), 0.9, g);
                d.T(new P2(gx + 2.8, ly), 1.8, $"{at.Count}Ø{Num.F(at[0].B.Dia)}", Layers.Text, HA.Left, VA.Middle);
                gx += 16;
            }
        }
        // zona kritike (muret sizmike)
        if (pl.Seismic && pl.CritTop > pl.CritBot)
        {
            double xc = xDim - 9;
            // hcr matet nga baza (themeli ose ±0.00); pjesa brenda bazamentit armohet njësoj dhe shënohet më vete
            double zh = Math.Max(pl.CritBot, pl.CritTop - pl.Hcr);
            // muri që mbaron te baza e hcr (vetëm në bazament) nuk ka pjesë për të kuotuar mbi të
            double zc = Math.Min(pl.CritTop, s.Top); if (zc > zh + 1) d.Add(Crit(zc, zh, $"hcr={Num.F(pl.Hcr / 1000, "0.00")}"));
            if (zh > pl.CritBot + 300) d.Add(Crit(zh, pl.CritBot, "hcr – bazamenti"));
            // shkrimi rrëshqet përgjatë kuotës kur në mes të saj bie emri dhe kuota e një kati
            Dim Crit(double za, double zb, string t)
            {
                double ya = Y(za), yb = Y(zb), m = (ya + yb) / 2, w = TextMetrics.Width(t, 1.8) / 2, need = w + 5;
                double Clear(double v) => levels.Select(l => Math.Abs(l.Y - v)).DefaultIfEmpty(99).Min();
                double at = Clear(m) >= need ? m
                    : Enumerable.Range(1, 60).SelectMany(i => new[] { m + i, m - i }).Where(v => v + w < ya - 1 && v - w > yb + 1 && Clear(v) >= need).DefaultIfEmpty(m).First();
                return new Dim(new P2(xc, ya), new P2(xc, yb), -3, es, Layers.Dim, t) { Shift = m - at };
            }
            if (pl.CritTop < s.Top - 1) d.L(new P2(xc + 1, Y(pl.CritTop)), new P2(fw, Y(pl.CritTop)), Layers.Hidden);   // mbi murin s'ka çfarë të kufizojë
        }
        // kapëset U lart
        var top = pl.Levels[^1].St;
        var ku = top.Bars.FirstOrDefault(b => b.Part == WallPart.TopCap && b.Curve.Count >= 2 && b.Curve[1].Z > top.Z1 - top.SlabDepth - 150);
        if (ku is not null && book.PosOf.TryGetValue(ku, out var kp))
        {
            double yt = Y(top.Z1) + 3;
            d.Bubble(new P2(-halfW + 2, yt), kp, 1.8);
            d.T(new P2(-halfW + 4.6, yt), 1.7, $"kapëse U Ø{ku.Dia}/{Num.Cm5(pl.VStep(top))} në majë (mbyll vertikalet)", Layers.Text, HA.Left, VA.Middle);
        }
        else if (top.Bars.Any(b => WallPart.IsVertical(b.Part) && b.Curve.Count >= 2 && Math.Abs(b.Curve[^1].Z - b.Curve[^2].Z) < 1 && b.Curve[^1].Z > top.Z1 - top.SlabDepth))
        {
            double yt = Y(top.Z1) + 3;
            d.T(new P2(-halfW, yt), 1.7, $"vertikalet në majë kthehen 90° në soletë ({Num.Cm(r.WallHook(pl.EndDia(top)))} cm)", Layers.Text, HA.Left, VA.Middle);
        }
        foreach (var (yv, el, nm) in levels)
        {
            d.LevelMark(new P2(xLev + 4, yv), el, nm);
            d.L(new P2(xLev, yv), new P2(laneMax + 2, yv), Layers.Level);
        }
        foreach (var t in tags) t();   // etiketat e shufrave pas të gjitha vijave
        d.Declutter();
        d.LineGaps(Drawing.GapLayers);
        var e = d.Extents;
        var lines = TitleBlock.Wrap($"{s.Where}  ·  t = {Num.Cm(s.Base.T)} cm  ·  L = {Num.F((uMax - uMin) / 1000, "0.00")} m  ·  {(core ? "parë nga jashtë" : "pamje")}", Math.Max(e.W, 80), 2.2);
        double ty = e.MaxY + 4;
        foreach (var ln in Enumerable.Reverse(lines)) { d.T(new P2(e.MinX, ty), 2.2, ln, Layers.Text); ty += 2.2 * 1.5; }
        d.ViewTitle(new P2(e.MinX, ty + 4), s.Mark, $"PAMJA SH. 1:{es}", 4.5);
        return d;

        double r0(double dia) => r.WallLap((int)Math.Round(dia));

        // forma e shufrës në korsi + flluska dhe "nØd L=" të rrotulluar
        void LaneBar(RebarSet set, int n, double lx, int nr)
        {
            var sk = WallBook.Sketch(s, set);
            double z0 = set.Curve[0].Z;
            var pts = sk.Select(q => new P2(lx + Wx(q.X, k), Y(z0 + q.Y))).ToList();
            int best = 1; double bl = 0;
            for (int m = 1; m < pts.Count; m++) { double l = (pts[m] - pts[m - 1]).Len; if (l > bl) { bl = l; best = m; } }
            // pjesa kryesore (vertikalja) te korsia e vet; këmba e ankerit del anash saj, jo vertikalja te korsia fqinje
            double sx = lx - pts[best].X;
            if (Math.Abs(pts[best].X - pts[best - 1].X) < 0.1 && Math.Abs(sx) > 0.01) pts = pts.Select(q => new P2(q.X + sx, q.Y)).ToList();
            d.Add(new PLine(pts, false, Layers.Bar));
            // numri mbi zonën e mbivendosjes më të gjatë të murit (l0 i Ø më të madh), që të mos prekë shufrën fqinje
            // dhe vijat e zinxhirit djathtas (fundet e shufrave të të gjitha Ø-ve)
            double yl = Math.Min(pts[best - 1].Y, pts[best].Y) + Math.Min(Math.Max(lapLab * k, 0) + 3.5, bl * 0.45);
            double xl = lx + 3.2;
            double ya = Math.Min(pts[best - 1].Y, pts[best].Y), yb = Math.Max(pts[best - 1].Y, pts[best].Y);
            tags.Add(() => d.LaneTag(xl, yl, ya, yb, nr, 1.8, 2.6, 1.7, $"{n}Ø{Num.F(set.Dia)} L={Num.Cm(set.BarLength)}"));
        }
    }

    /// <summary>Këndi i tekstit përgjatë murit, i lexueshëm (nga e majta në të djathtë ose nga poshtë lart).</summary>
    static double Angle(P2 u)
    {
        double t = Math.Atan2(u.Y, u.X);
        if (t > Math.PI / 2 + 1e-6) t -= Math.PI;
        if (t <= -Math.PI / 2 + 1e-6) t += Math.PI;
        return t;
    }

    /// <summary>
    /// Prerja e një grupi muresh: emri i çdo muri ("M5") pranë tij, përgjatë murit, në vendin e parë pa beton, kuota, etiketa dhe vija treguese,
    /// që muri në prerje të lidhet me pamjen dhe tabelën e vet.
    /// </summary>
    static void WallNames(Drawing d, List<(WallStack S, P2 A, P2 B, double H)> walls, List<List<P2>> solid)
    {
        if (walls.Count < 2) return; const double h = 2.2;
        var boxes = d.Items.Where(q => q is Text or Circle { Fill: false }).Select(q => { var b = Box.Empty; q.Extend(ref b); return b; }).Concat(d.Items.OfType<Dim>().Select(m => m.TextBox)).ToList();
        var lines = d.Items.OfType<Line>().Where(l => l.Layer != Layers.Concrete).Select(l => (A: l.A, B: l.B)).Concat(d.Items.OfType<Dim>().SelectMany(m => new[] { (A: m.A, B: m.DA), (A: m.B, B: m.DB), (A: m.DA, B: m.DB) })).ToList();
        foreach (var (s, a, b, half) in walls)
        {
            var u = (b - a).Unit.Canon; double w = TextMetrics.Width(s.Mark, h, true), len = (b - a).Len, rot = Angle(u); var mid = (a + b) * 0.5; var n = u.Perp;
            double Cost(P2 q)
            {
                var pts = new List<P2>(); for (double x = -w / 2; x <= w / 2 + 1e-6; x += Math.Max(0.5, w / 8)) foreach (var y in new[] { -h / 2, 0, h / 2 }) pts.Add(q + u * x + n * y);
                double c = 3 * pts.Count(z => boxes.Any(bx => bx.Inflate(0.4).Contains(z))) + 5 * pts.Count(z => solid.Any(g => Geo.Inside(g, z)));
                return c + lines.Count(l => { for (int i = 0; i <= 40; i++) { var z = l.A + (l.B - l.A) * (i / 40.0) - q; if (Math.Abs(z.Dot(u)) < w / 2 + 0.3 && Math.Abs(z.Dot(n)) < h / 2 + 0.3) return true; } return false; });
            }
            double free = Math.Max(0, len / 2 - w / 2); var spots = new List<P2>();
            foreach (var off in new[] { 2.4, 4.4, 7.0, 10.0 }) for (double t = 0; t <= free + 0.01; t += 2) foreach (var sd in new[] { 1, -1 }) foreach (var dir in t < 0.01 ? new[] { 1 } : new[] { 1, -1 }) spots.Add(mid + u * (t * dir) + n * (sd * (half + off)));
            var at = spots.Select((q, i) => (q, i, C: Cost(q))).OrderBy(x => x.C).ThenBy(x => x.i).First().q;
            var tx = new Text(at, h, s.Mark, Layers.Text, HA.Center, VA.Middle, rot, true); d.Add(tx); var bt = Box.Empty; tx.Extend(ref bt); boxes.Add(bt);
        }
    }

    /// <summary>Etiketat e prerjes së kafazit si K-15: "nØd" pingul te çdo element skajor (midis murit dhe kuotave), "Ø12/20" brenda.</summary>
    static void SectionLabelsAround(Drawing d, WallStack s, WallPlan pl, WallLevel L, double zc, int outSide, Func<P2, P2> M, List<Box> busy)
    {
        var st = L.St;
        var outN = s.N * outSide;
        double vOut = st.Off + outSide * st.T / 2, vIn = st.Off - outSide * st.T / 2;
        // aty ku del një mur tjetër (T, +): nga ana e brendshme, ose anash tij
        bool Free(P2 q) => !busy.Any(w => w.Inflate(1.2).Contains(q));
        var dims = d.Items.OfType<Dim>().ToList();
        foreach (var z in L.Zones)
        {
            var spots = new List<P2>(); string txt = $"{2 * z.Bars.Count}Ø{pl.EndDia(st)}";
            // afër faqes: ndërmjet shkrimit dhe numrit të kuotës mbetet hapësirë
            double w = TextMetrics.Width(txt, 1.7), off = Math.Min(4.8, 1.1 + w / 2), ang = Angle(outN);
            foreach (var du in new[] { 0.0, 100, -100, 200, -200, 300, -300 })
                foreach (var (v, dir) in new[] { (vOut, outN), (vIn, outN * -1) })
                    spots.Add(M(s.At(z.Bars.Average() + du, v)) + dir * off);
            double hx = Math.Abs(Math.Cos(ang)) * w / 2 + Math.Abs(Math.Sin(ang)) * 0.85, hy = Math.Abs(Math.Sin(ang)) * w / 2 + Math.Abs(Math.Cos(ang)) * 0.85;
            bool Clear(P2 q) => !dims.Any(m => m.TextBox.Overlaps(new Box(q.X - hx, q.Y - hy, q.X + hx, q.Y + hy), 0.7));
            // vijat ndihmëse të kuotave shkojnë njësoj si shkrimi, pingul me murin: numri rri në krah të tyre, jo mbi to
            P2 rd = new P2(1, 0).Rot(ang), up = new P2(0, 1).Rot(ang);
            bool Hit(P2 q, P2 a, P2 b) { double len = (b - a).Len; int n = Math.Max(1, (int)(len / 0.5)); return Enumerable.Range(0, n + 1).Select(i => a + (b - a) * ((double)i / n) - q).Any(p => Math.Abs(p.Dot(rd)) < w / 2 + 0.3 && Math.Abs(p.Dot(up)) < 0.85 + 0.35); }
            bool Off(P2 q) => !dims.Any(m => Hit(q, m.A, m.DA) || Hit(q, m.B, m.DB) || Hit(q, m.DA, m.DB));
            d.T(spots.Where(q => Free(q) && Clear(q) && Off(q)).Concat(spots.Where(q => Free(q) && Clear(q))).Concat(spots.Where(Free)).DefaultIfEmpty(spots[0]).First(), 1.7, txt, Layers.Text, HA.Center, VA.Middle, ang);
        }
        // vendet ku një mur tjetër takon këtë në trup (T): trupi ndahet aty
        var tees = s.Joints.Where(j => j.End == -1).Select(j => (U: j.OtherU, H: j.Other.Base.T / 2 + 150)).ToList();
        var web = L.Us.Where(x => x.Zone is null).Select(x => x.U).Where(u => tees.All(t => Math.Abs(u - t.U) > t.H)).OrderBy(x => x).ToList();
        if (web.Count == 0) return;
        // etiketa te mesi i pjesës më të gjatë të trupit (larg T-ve dhe dyerve në mes të murit)
        var runs = new List<List<double>> { new() { web[0] } };
        for (int i = 1; i < web.Count; i++)
            if (web[i] - web[i - 1] > 1.6 * pl.VStep(st) || tees.Any(t => web[i - 1] < t.U && web[i] > t.U)) runs.Add(new() { web[i] }); else runs[^1].Add(web[i]);
        var run = runs.OrderByDescending(r0 => r0[^1] - r0[0]).ThenByDescending(r0 => r0.Count).First();
        double uc = (run[0] + run[^1]) / 2;
        double um = run.OrderBy(x => Math.Abs(x - uc)).First();
        string vt = pl.BodyDia(st, 1) == pl.BodyDia(st, -1) ? $"Ø{pl.BodyDia(st, -pl.Earth)}/{Num.Cm5(pl.VStep(st))}" : $"Ø{pl.BodyDia(st, outSide)}/{Num.Cm5(pl.VStep(st))} + Ø{pl.BodyDia(st, -outSide)}/{Num.Cm5(pl.VStep(st))}";
        bool Side(P2 at) => Free(at) && Free(at + s.U * 4.5) && Free(at - s.U * 4.5);
        if (!Side(M(s.At(um, vIn)) - outN * 6.6) && Side(M(s.At(um, vOut)) + outN * 6.6)) { outN = outN * -1; vIn = vOut; }
        var a0 = M(s.At(um, vIn)); var a1 = a0 - outN * 5;
        d.L(a0, a1, Layers.Thin);
        d.T(a1 - outN * 1.6, 1.7, vt, Layers.Text, HA.Center, VA.Middle, Angle(s.U));
    }

    /// <summary>
    /// K-15 te Objekti D: për çdo mur të kafazit, jashtë kuotave, horizontalet e kuotës së prerjes (një për faqe, thyerjet
    /// drejt njëra-tjetrës, brinjët dhe "(nr) ShØ12/20 L=") dhe më tej skicat e stafave dhe lidhëseve në shkallën e prerjes,
    /// secila pranë vendit ku vihet, me "(nr) StØ8/10(20)" dhe "L=".
    /// </summary>
    static void AroundBands(Drawing d, (WallStack S, WallPlan Pl, WallLevel L) item, int outSide, double y0, WallBook book, double zc, Func<P2, P2> M)
    {
        const double gap = 9, c = 1.5;
        var (s, pl, L) = item;
        {
            var st = L.St;
            var outN = s.N * outSide;
            double vOut = st.Off + outSide * st.T / 2;
            double rot = Angle(s.U);
            var ux = new P2(Math.Cos(rot), Math.Sin(rot));
            var down = new P2(ux.Y, -ux.X);
            P2 At(double u, double y) => M(s.At(u, vOut)) + outN * y;
            double Cw(string t, double h) => t.Length * h * 0.68;

            // ---- horizontalet (faqja e jashtme më afër murit)
            var hsets = st.Bars.Where(b => b.Part == WallPart.Hor && book.PosOf.ContainsKey(b) && b.Curve[0].Z <= zc + pl.HStep(st) && b.Curve[0].Z + b.Dist.Z >= zc - pl.HStep(st)).ToList();
            int Face(RebarSet b)
            {
                int m = Enumerable.Range(1, b.Curve.Count - 1).OrderByDescending(j => (b.Curve[j] - b.Curve[j - 1]).Len).First();
                return Math.Sign(s.Local(((b.Curve[m] + b.Curve[m - 1]) * 0.5).XY).Y - st.Off) * outSide;
            }
            var faces = hsets.GroupBy(Face).OrderByDescending(g => g.Key).ToList();
            for (int fi = 0; fi < faces.Count; fi++)
            {
                double yb = y0 + fi * gap, sg = fi == 0 ? 1 : -1;
                var pieces = faces[fi].GroupBy(b => (book.PosOf[b], Math.Round(b.Curve.Min(q => s.Local(q.XY).X) / 10)))
                                      .Select(g => g.OrderBy(b => Math.Abs(b.Curve[0].Z - zc)).First()).ToList();
                foreach (var b in pieces)
                {
                    var loc = b.Curve.Select(q => s.Local(q.XY)).ToList();
                    int lm = Enumerable.Range(1, loc.Count - 1).OrderByDescending(j => (loc[j] - loc[j - 1]).Len).First();
                    double vMain = (loc[lm].Y + loc[lm - 1].Y) / 2;
                    var sh = loc.Select(q => Math.Abs(q.Y - vMain) > 1 ? sg * c : 0).ToList();
                    var pts = loc.Select((q, j) => At(q.X, yb + sh[j])).ToList();
                    d.Add(new PLine(pts, false, Layers.Bar));
                    for (int j = 1; j < loc.Count; j++)
                    {
                        double l = (loc[j] - loc[j - 1]).Len;
                        if (l < 60) continue;
                        var mid = (pts[j] + pts[j - 1]) / 2;
                        bool flat = Math.Abs(sh[j] - sh[j - 1]) < 0.01;
                        P2 at = flat ? (Math.Abs(sh[j]) > 0 ? mid - outN * (sg * 1.3) : mid + outN * (sg * 1.3)) : mid + outN * (sg * (c / 2 + 1.1));
                        d.T(at, flat ? 1.5 : 1.3, Num.Cm5(l), Layers.Text, HA.Center, VA.Middle, rot);
                    }
                    string tx = $"ShØ{b.Dia:0}/{Num.Cm5(pl.HStep(st))}  L={Num.Cm(b.BarLength)}";
                    var tm = TagSpot(loc, sh, pts, lm, tx) - outN * (sg * 1.9);
                    var tc = tm + ux * 2.3;
                    d.T(tc, 1.6, tx, Layers.Text, HA.Center, VA.Middle, rot);
                    d.Bubble(tc - ux * (Cw(tx, 1.6) / 2 + 2.4), book.PosOf[b], 1.6);
                }
            }

            // mesi i copës më të gjatë; kur numri aty bie mbi një mur që del nga kjo anë, copa tjetër (ose anash) ku nxë pa e prekur
            P2 TagSpot(List<P2> loc, List<double> sh, List<P2> pts, int lm, string tx)
            {
                var mid = (pts[lm] + pts[lm - 1]) / 2; double k = (M(s.At(1000, 0)) - M(s.At(0, 0))).Len / 1000, half = Cw(tx, 1.6) / 2;
                var shut = s.Joints.Where(j => Reach(j.Other, outSide)).Select(j => (U: Cross(j.Other), T: j.Other.Base.T / 2 + 0.4 / k)).Select(q => (A: q.U - q.T, B: q.U + q.T)).ToList();
                if (shut.Count == 0) return mid;
                double dir = ux.Dot(s.U) >= 0 ? 1 : -1;   // rrethi rri para shkrimit, në drejtimin e leximit
                double lo = (dir > 0 ? half + 1.9 : half + 2.3) / k, hi = (dir > 0 ? half + 2.3 : half + 1.9) / k;
                bool Open(double u) => shut.All(q => u + hi <= q.A || u - lo >= q.B);
                double um = (loc[lm].X + loc[lm - 1].X) / 2; if (Open(um)) return mid;
                foreach (int j in Enumerable.Range(1, loc.Count - 1).Where(j => Math.Abs(sh[j] - sh[j - 1]) < 0.01).OrderByDescending(j => (loc[j] - loc[j - 1]).Len))
                {
                    double a = Math.Min(loc[j].X, loc[j - 1].X), z = Math.Max(loc[j].X, loc[j - 1].X), c0 = (a + z) / 2;
                    for (double t = 0; t <= (z - a) / 2; t += 1 / k)
                        foreach (var u in new[] { c0 + t, c0 - t })
                            if (u - lo >= a - 1.5 / k && u + hi <= z + 1.5 / k && Open(u)) return pts[j - 1] + (pts[j] - pts[j - 1]) * ((u - loc[j - 1].X) / (loc[j].X - loc[j - 1].X));
                }
                return mid;
            }
            // ku e pret aksi i murit tjetër aksin e këtij muri (u e këtij muri)
            double Cross(WallStack o)
            {
                var a = s.Local(o.At(o.U0, 0)); var b = s.Local(o.At(o.U1, 0));
                return Math.Abs(b.Y - a.Y) < 1 ? a.X : a.X + (b.X - a.X) * (st.Off - a.Y) / (b.Y - a.Y);
            }
            // muri tjetër del përtej faqes së këtij muri nga ana e skicave
            bool Reach(WallStack o, int side) => new[] { o.U0, o.U1 }.Select(u => s.Local(o.At(u, 0)).Y).Any(y => (y - st.Off) * side > st.T / 2 + 100);

            // ---- skicat e stafave dhe lidhëseve: kopje e formës së vërtetë, jashtë horizontaleve, pranë vendit
            double sb = faces.Count == 2 ? y0 + gap + 5.5 : faces.Count == 1 ? y0 + 5.5 : y0;
            var sk = st.Bars.Where(b => b.Part is WallPart.Hoop or WallPart.Link or WallPart.EndCap or WallPart.Corner && book.PosOf.ContainsKey(b))
                            .GroupBy(b => book.PosOf[b])
                            .Select(g => (Nr: g.Key, B: g.OrderBy(b => Math.Abs(b.Curve[0].Z - zc)).First(),
                                          Sp: g.Select(b => b.Spacing).Where(x => x > 0).Distinct().OrderBy(x => x).ToList()))
                            .Select(x => (x.Nr, x.B, x.Sp, Uc: x.B.Curve.Average(q => s.Local(q.XY).X)))
                            .OrderBy(x => x.Uc).ToList();
            if (sk.Count == 0) return;
            var o = M(s.At(0, vOut));
            double T(P2 q) => (q - o).Dot(s.U);
            double W(P2 q) => (q - o).Dot(outN);
            double tA = Math.Min(T(M(s.At(L.Ue0, vOut))), T(M(s.At(L.Ue1, vOut)))), tB = Math.Max(T(M(s.At(L.Ue0, vOut))), T(M(s.At(L.Ue1, vOut))));
            double rowW = sb, cursor = double.NegativeInfinity, rowH = 0;
            foreach (var (nr, b, sp, uc) in sk)
            {
                var pp = b.Curve.Select(q => M(q.XY)).ToList();
                bool closed = b.Role == BarRole.Stirrup;
                if (closed && pp.Count > 2 && (pp[0] - pp[^1]).Len < 0.05) pp.RemoveAt(pp.Count - 1);
                double t0 = pp.Min(T), t1 = pp.Max(T), w0 = pp.Min(W), w1 = pp.Max(W);
                double sw = t1 - t0, shh = w1 - w0;
                string l1 = $"StØ{b.Dia:0}/{(sp.Count > 0 ? Num.Cm5(sp[0]) : "")}" + (sp.Count > 1 ? $"({string.Join("/", sp.Skip(1).Select(Num.Cm5))})" : "");
                string l2 = $"L={Num.Cm(book.Positions.First(q => q.Nr == nr).Length)}";
                double lw = Math.Max(Cw(l1, 1.6), Cw(l2, 1.6)) + 4.6;
                double slot = Math.Max(sw + 4, lw) + 3;
                double tc = T(M(s.At(uc, vOut)));
                double start = Math.Max(tc - slot / 2, Math.Max(cursor, tA));
                if (start + slot > tB && start > tA + 1 && cursor > double.NegativeInfinity)
                {
                    rowW += rowH + 3; rowH = 0; cursor = double.NegativeInfinity;
                    start = Math.Max(tc - slot / 2, tA);
                    if (start + slot > tB) start = Math.Max(tA, tB - slot);
                }
                cursor = start + slot;
                rowH = Math.Max(rowH, shh + 7.5);
                var shift = s.U * (start + (slot - sw) / 2 - t0) + outN * (rowW - w0);
                var q2 = pp.Select(q => q + shift).ToList();
                bool bent = closed && (q2.Count == 2 || q2.Count > 5);
                if (!bent) d.Add(new PLine(q2, closed, Layers.Bar));
                var bx = Box.Empty; foreach (var q in q2) bx.Add(q);
                var cen = bx.Center;
                if (bent) BentSketch(d, q2, b.Curve.Take(pp.Count).Select(q => q.XY).ToList(), pp.Count > 1 ? (pp[1] - pp[0]).Len / Math.Max(1, (b.Curve[1] - b.Curve[0]).Len) : 1.0 / 25, b.Dia);
                else if (closed)
                {
                    // grepat 135° te qoshja e parë, brinjët jashtë–jashtë (përgjatë murit nga ana e murit, tërthor anash)
                    var h0 = q2[0]; var into = (cen - h0).Unit;
                    d.L(h0, h0 + into * 1.8, Layers.Bar);
                    d.L(h0 + ux * 0.5, h0 + ux * 0.5 + into * 1.8, Layers.Bar);
                    double wAl = sw / Math.Max(1e-9, (M(s.At(1000, vOut)) - M(s.At(0, vOut))).Len / 1000) + b.Dia;
                    double wAc = shh / Math.Max(1e-9, (M(s.At(1000, vOut)) - M(s.At(0, vOut))).Len / 1000) + b.Dia;
                    var midIn = cen - outN * (shh / 2 + 1.0);
                    d.T(midIn, 1.4, Num.Cm5(wAl), Layers.Text, HA.Center, VA.Middle, rot);
                    var side = cen + s.U * (sw / 2 + 1.3);
                    d.T(side, 1.4, Num.Cm5(wAc), Layers.Text, HA.Center, VA.Middle, Angle(outN));
                }
                else
                {
                    for (int j = 1; j < b.Curve.Count; j++)
                    {
                        double l = (b.Curve[j] - b.Curve[j - 1]).Len;
                        if (l < 40) continue;
                        var m = (q2[j] + q2[j - 1]) / 2; var nn = (q2[j] - q2[j - 1]).Unit.Perp;
                        if (nn.Dot(m - cen) < 0) nn = nn * -1;
                        d.T(m + nn * 1.2, 1.4, Num.Cm5(l), Layers.Text, HA.Center, VA.Middle, Angle((q2[j] - q2[j - 1]).Unit));
                    }
                }
                // emri: flluska + "StØ8/10(20)" dhe "L=" jashtë skicës
                bool outDown = outN.Dot(down) > 0;
                double wl = rowW + shh + 2.4;
                var c1 = o + s.U * (start + slot / 2) + outN * (outDown ? wl : wl + 2.5);
                var c2 = o + s.U * (start + slot / 2) + outN * (outDown ? wl + 2.5 : wl);
                d.T(c1 + ux * 2.3, 1.6, l1, Layers.Text, HA.Center, VA.Middle, rot);
                d.T(c2 + ux * 2.3, 1.6, l2, Layers.Text, HA.Center, VA.Middle, rot);
                d.Bubble(c1 + ux * (2.3 - Cw(l1, 1.6) / 2 - 2.4), nr, 1.6);
            }
        }
    }

    /// <summary>Simboli i grupit të vertikaleve: 1 ○, 2 ◐, 3 ● (si Objekti D).</summary>
    internal static void GroupMark(Drawing d, P2 c, double r, int g)
    {
        if (g == 1) { d.Add(new Circle(c, r, Layers.Bar)); return; }
        if (g == 2)
        {
            d.Add(new Circle(c, r, Layers.Bar));
            var half = Enumerable.Range(0, 13).Select(q => c + new P2(Math.Cos(Math.PI / 2 + q * Math.PI / 12), Math.Sin(Math.PI / 2 + q * Math.PI / 12)) * r).ToList();
            d.Add(new Hatch(half, Layers.BarDot));
            return;
        }
        d.Add(new Circle(c, r, Layers.BarDot, true));
    }

    // ------------------------------------------------------------------ plani i vendndodhjes

    /// <summary>Plani i vendndodhjes me akset, të gjitha muret (konturë) dhe muret e grupit të theksuar me emrin.</summary>
    public static Drawing WallKeyPlan(VkProject p, Walls.Result res, IReadOnlyCollection<WallStack> mark, double maxW, double maxH, string title, out int scale, bool labels = true, string? group = null)
    {
        var ext = Box.Empty;
        foreach (var g in p.Grids) { ext.Add(g.A); ext.Add(g.B); }
        foreach (var s in res.Stacks) foreach (var q in s.Outline(s.Base)) ext.Add(q);
        if (ext.IsEmpty) ext = new Box(0, 0, 1000, 1000);
        double bub = 8;
        scale = Blocks.KeyScales.FirstOrDefault(sc => ext.W / sc + 2 * bub <= maxW && ext.H / sc + 2 * bub + 10 <= maxH);
        if (scale == 0) scale = Blocks.KeyScales[^1];
        double k = 1.0 / scale;
        var o = ext.Min;
        P2 M(P2 q) => (q - o) * k;
        var d = new Drawing("vendndodhja");
        d.GridAxes(p.Grids, M);
        foreach (var c in p.Of(Cat.Column).Where(c => c.P1.Z <= res.Stacks.Select(s => s.Base.Z0).DefaultIfEmpty(0).Min() + 200))
        {
            var q = M(c.P1.XY); double h = Math.Max(c.B * k / 2, 0.5), w = Math.Max(c.H * k / 2, 0.5);
            d.Rect(q - new P2(h, w), q + new P2(h, w), Layers.Concrete);
        }
        var names = new List<Prim>();
        foreach (var s in res.Stacks)
        {
            var pts = s.Outline(s.Base).Select(M).ToList();
            bool hi = mark.Contains(s);
            d.Add(new PLine(pts, true, hi ? Layers.Highlight : Layers.Concrete));
            if (hi) d.Add(new Hatch(pts, Layers.Highlight));
            if (hi && labels)
            {
                var mid = M(s.Mid);
                var n = s.N * (s.EarthSide != 0 ? s.EarthSide : 1); double rot = Math.Abs(s.U.X) > 0.7 ? 0 : Math.PI / 2;
                // ana nga dheu, pastaj ana tjetër, pastaj përgjatë murit: vendi i parë pa mure, kolona, rrathë, emra të tjerë dhe pa aks nën shkrim
                var hits = d.Items.Concat(names).Where(q => q is Text or Circle || q.Layer is Layers.Concrete or Layers.Highlight || q is Line { Layer: Layers.Grid }).Select(q => { var b = Box.Empty; q.Extend(ref b); return (B: b, Axis: q is Line); })
                            .Concat(res.Stacks.Select(q => (B: Geo.BoundsOf(q.Outline(q.Base).Select(M).ToList()), Axis: false))).ToList();
                double half = Math.Max(0, (s.U1 - s.U0) * k / 2 - TextMetrics.Width(s.Mark, 1.8) / 2);
                var spots = new[] { 0, 0.4, -0.4, 0.8, -0.8 }.SelectMany(t => new[] { 1.0, -1.0 }.SelectMany(sd => new[] { 3.0, 4.2 }.Select(o => mid + n * (sd * o) + s.U * (t * half)))).ToList();
                double Cost(P2 q) { var b = Box.Empty; new Text(q, 1.8, s.Mark, Layers.Text, HA.Center, VA.Middle, rot).Extend(ref b); return hits.Sum(h => h.B.Overlaps(b, 0.2) ? h.Axis ? 1 : 3 : 0); }
                var at = spots.MinBy(Cost); double cost = Cost(at);
                if (cost >= 3)   // mure të shkurtra ngjitur: emri del një rresht më larg, me vijë te muri i vet
                {
                    var far = new[] { 6.6, 9.0 }.SelectMany(o => new[] { 1.0, -1.0 }.SelectMany(sd => new[] { 0.0, 2, -2, 4, -4 }.Select(t => (At: mid + n * (sd * o) + s.U * t, Sd: sd)))).MinBy(q => Cost(q.At));
                    if (Cost(far.At) < cost) { at = far.At; names.Add(new Line(mid + n * (far.Sd * 0.6), at - n * (far.Sd * 1.3), Layers.Thin)); }
                }
                names.Add(new Text(at, 1.8, s.Mark, Layers.Text, HA.Center, VA.Middle, rot));
            }
        }
        foreach (var t in names) d.Add(t);
        if (group is not null)
        {
            // një etiketë e vetme për grupin (kafazi), jashtë konturit, me vijë treguese
            var hb = Box.Empty;
            foreach (var s in res.Stacks.Where(mark.Contains)) foreach (var q in s.Outline(s.Base)) hb.Add(M(q));
            if (!hb.IsEmpty)
            {
                // vendi i parë rreth grupit ku emri nuk bie mbi një mur, kolonë ose aks tjetër
                var solid = d.Items.Where(q => q.Layer == Layers.Concrete || q.Layer == Layers.Highlight || q is Text)
                                   .Select(q => { var b = Box.Empty; q.Extend(ref b); return b; }).ToList();
                double tw = TextMetrics.Width(group, 2.0, true) + 1.6;
                var corners = res.Stacks.Where(mark.Contains).SelectMany(s => s.Outline(s.Base)).Select(M).ToList();
                (P2 At, P2 Tx, bool Right)? pick = null; int least = int.MaxValue;
                foreach (var off in new[] { new P2(6, 5), new P2(6, 9), new P2(10, 7), new P2(4, 13), new P2(14, 4), new P2(16, 11), new P2(6, 18) }
                                    .Concat(Enumerable.Range(1, 9).SelectMany(i => Enumerable.Range(1, 8).Select(j => new P2(3.0 * i, 3.0 * j))).OrderBy(q => q.Len)))
                    foreach (var (sx, sy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
                    {
                        var at = new P2(sx > 0 ? hb.MaxX : hb.MinX, sy > 0 ? hb.MaxY : hb.MinY);
                        var tx = at + new P2(off.X * sx, off.Y * sy);
                        // vija treguese shkon te cepi më i afërt i mureve të grupit (kutia e grupit mund ta ketë cepin bosh)
                        at = corners.OrderBy(q => (q - tx).Len).First();
                        var tb = sx > 0 ? new Box(tx.X, tx.Y - 1.4, tx.X + tw, tx.Y + 1.4) : new Box(tx.X - tw, tx.Y - 1.4, tx.X, tx.Y + 1.4);
                        int n = solid.Count(q => q.Overlaps(tb, 1.0));
                        if (n < least) { least = n; pick = (at, tx, sx > 0); }
                    }
                var (pa, pt, right) = pick!.Value;
                d.L(pa, pt, Layers.Thin);
                d.T(pt + new P2(right ? 0.8 : -0.8, 0), 2.0, group, Layers.Text, right ? HA.Left : HA.Right, VA.Middle, 0, true);
            }
        }
        d.LineGaps(new[] { Layers.Grid });
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), title, $"SH. 1:{scale}", 3.0);
        return d;
    }

    // ------------------------------------------------------------------ shënimet

    /// <summary>νd më e madhe te baza dhe nga vjen; ngujimi kur νd &gt; 0.15.</summary>
    static string Axial(WallAssembly a, Dictionary<WallStack, WallPlan> plans)
    {
        var top = a.Stacks.Where(s => plans.ContainsKey(s)).SelectMany(s => plans[s].Levels.Where(L => L.Critical).Select(L => (P: plans[s], L))).OrderByDescending(x => x.L.Nu).FirstOrDefault();
        if (top.P is null || top.L.Nu <= 0) return "";
        return $" νd = {Num.F(top.L.Nu, "0.00")} ({(top.P.NFrom == "me dorë" ? "NEd e dhënë" : top.P.NFrom == WallStrength.From ? "NEd nga MIDAS" : "NEd e vlerësuar, G + 0.3Q")})" +
               (top.L.Nu > WallConfinement.NuFree ? ": ngujimi α·ωwd sipas (4)." : " ≤ 0.15.");
    }

    static List<string> Notes(VkProject p, WallAssembly a, Dictionary<WallStack, WallPlan> plans, Urim r)
    {
        // muret e bazamentit të kafazit nuk kanë skaje sizmike: vlerat i jep muri i parë sizmik
        var sm = a.Stacks.Select(x => plans[x]).Where(x => x.Seismic).ToList(); var pl = sm.FirstOrDefault() ?? plans[a.Stacks[0]];
        string Every(Func<WallPlan, double> f) { var v = sm.Select(f).DefaultIfEmpty(f(pl)).ToList(); return v.Max() - v.Min() < 2.6 ? Num.Cm5(v.Max()) : $"{Num.Cm5(v.Min())}–{Num.Cm5(v.Max())}"; }
        // muret e një kafazi me gjatësi të ndryshme kanë hcr të vetën: shënimi thotë kufijtë, pamja vlerën e murit
        string Critical() { var v = sm.Select(x => x.Hcr).DefaultIfEmpty(pl.Hcr).ToList(); return v.Max() - v.Min() < 5 ? Num.F(v.Max() / 1000, "0.00") : $"{Num.F(v.Min() / 1000, "0.00")}–{Num.F(v.Max() / 1000, "0.00")}"; }
        // copat e shkurtra pranë dyerve ku prerjen e tërmetit e mbajnë stafat
        string Piers() { var v = sm.SelectMany(x => x.Levels.Where(L => x.HoopNorm(L.St) < x.SNorm - 1 || x.DstOf(L) > x.Dst).Select(L => $"Ø{x.DstOf(L)}/{Num.F(x.HoopNorm(L.St) / 10, "0.#")}")).Distinct().OrderBy(q => q, StringComparer.Ordinal).ToList(); return v.Count == 0 ? "" : $" Ku prerja e tërmetit e do, sipas pamjes: {string.Join(", ", v)}."; }
        var n = new List<string>
        {
            $"Betoni {ConcreteClass.Text(p.Info, a.Stacks.SelectMany(s => s.Els.Select(e => (s.Mark, e))))}, çeliku {p.Info.Steel}. Shtresa mbrojtëse {Num.F(p.Info.CoverWall / 10)} cm.",
            $"Mbivendosja e vertikaleve mbi çdo soletë: Ø12 {Num.Cm(r.WallLap(12))} cm, Ø16 {Num.Cm(r.WallLap(16))} cm, Ø20 {Num.Cm(r.WallLap(20))} cm (EC2 8.7.3, α6 = 1.5).",
            "Vetëm stafa dhe lidhëse të mbyllura me grepa 135° (10Ø); asnjë lidhëse me një degë.",
            $"Elementet skajore (EC8 5.4.3.4.2): lc ≥ max(0.15·lw; 1.5·bw), ρ ≥ 0.5%, stafat në zonën kritike hcr = {Critical()} m çdo {Every(x => x.SCrit)} cm (min(b0/2; 17.5; 8dbL)), mbi të çdo {Every(x => x.SNorm)} cm.{Piers()}{Axial(a, plans)}",
            r.WallHorHoops
                ? "Horizontalet: stafa të mbyllura për çdo krah muri, deri te faqja e jashtme; te qoshet dhe T-të stafat e të dy krahëve mbivendosen. Kur stafa del > 12 m: dy U (një për faqe), përndryshe shufra me mbivendosje dhe kapëse U te skajet."
                : "Horizontalet në trup janë shufra shpërndarëse të drejta në të dy faqet. Stafat e mbyllura vihen vetëm te takimet e mureve (L, T, +) dhe te skajet e murit. Te skajet e lira dhe anët e dyerve horizontalet mbyllen me kapëse U; te qoshet me shufra L (jashtë dhe brenda) të mbivendosura l0 në të dy krahët.",
            r.WallTopHook
                ? $"Ankerat nga themeli mbështeten mbi rrjetën e poshtme dhe dalin l0 mbi të. Në majë vertikalet kthehen 90° në soletë ({Num.Cm(r.WallHook(12))}–{Num.Cm(r.WallHook(20))} cm): asnjë shufër nuk mbaron në ajër."
                : "Ankerat nga themeli mbështeten mbi rrjetën e poshtme dhe dalin l0 mbi të. Në majë vertikalet mbyllen me kapëse U: asnjë shufër nuk mbaron në ajër.",
            r.LintelHooks
                ? $"Arkitrat mbi hapje: shufrat lart e poshtë zgjaten l0 përtej anëve dhe kthehen 90° ({Num.Cm(r.WallHook(r.LintelDia))} cm); shufra anësore Ø{r.LintelSkinDia} çdo ≤ {Num.Cm(r.LintelSkinSpacing)} cm kur arkitra > 50 cm; stafa të mbyllura në gjithë hapjen."
                : "Arkitrat mbi hapje: shufrat lart e poshtë zgjaten l0 përtej anëve; stafa të mbyllura në gjithë hapjen.",
        };
        if (a.Stacks.FirstOrDefault(s => s.OnWall) is { } ow)
            n.Add($"Muri fillon mbi murin e bazamentit{(ow.WallBaseMark.Length > 0 ? " " + ow.WallBaseMark : "")}: elementet skajore me stafat e tyre zbresin brenda tij deri te rrjeta e poshtme e themelit; vertikalet e trupit ankorohen l0. Betonohen bashkë me murin e bazamentit.");
        if (sm.FirstOrDefault(x => x.Soil.Count > 0) is { Basement: { } sb } sp)
            n.Add($"Katet nën tokë mbajnë edhe shtytjen e dheut{(a.Stacks.Count > 1 ? $" ({string.Join(", ", sm.Where(x => x.Soil.Count > 0).Select(x => x.S.Mark))})" : "")}: MEd = {Num.F(Math.Max(sb.MSupport, sb.MSpan), "0")} kNm/m, VEd = {Num.F(sb.VEd, "0")} kN/m; trupi {sp.VText(sp.Soil.Keys.First(), 1)} në të dy faqet, mbulesa nga dheu {Num.Cm5(sp.CoverOut)} cm. Hidroizolimi dhe drenazhi si te fleta tip e mureve të bazamentit.");
        if (sm.Any(x => x.Levels.Any(L => L.Piers.Any(q => L.Stub(q.A, q.B)))))
            n.Add("Shtyllëzat pranë dyerve me gjatësi ≤ 4t armohen si kolonë (EC2 9.6.1): vertikale dhe stafa të mbyllura në gjithë lartësinë, pa horizontale trupi.");
        if (a.Stacks.Any(s => s.Storeys.Any(st => st.Columns.Count > 0))) n.Add(ColumnNote);
        if (a.Stacks.Any(s => s.Storeys.Any(st => st.Openings.Any(o => !o.IsDoor))))
            n.Add($"Rreth dritareve: 2Ø{r.OpeningBarDia} në çdo anë dhe faqe, diagonale Ø{r.OpeningDiagDia} në qoshet, zgjatur ≥ {Num.Cm(Math.Max(r.WallLap(r.OpeningBarDia), 600))} cm.");
        return n;
    }
}
