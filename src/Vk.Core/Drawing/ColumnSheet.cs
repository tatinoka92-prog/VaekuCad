using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Drawing;

/// <summary>
/// Fleta e kolonës K-K si te Union Bank (zgjedhur nga Urimi), fletë vertikale:
///  majtas, në gjithë lartësinë: pamja 1:50 (1:75 vetëm kur nuk nxë as në A0V; 1:100 vetëm në A0V) (nivelet, aksi, aks–faqe, shufrat për kat në korsi, zonat e stafave,
///  kapiteli/pllaka kur ka);
///  djathtas: prerjet nga lart poshtë, secila në lartësinë e katit ku pritet, me skicat e stafave pranë saj
///  NË TË NJËJTËN SHKALLË (krahët e kuotuar në cm, grepi, "(n) StØ8 L=…");
///  poshtë djathtas: ELEMENTI (tabela e hekurit) + përmbledhja + VENDNDODHJA;
///  shënimet teknike në shiritin e titullit.
/// Vendet janë fikse për çdo format. Pamja mbetet 1:50 dhe përcakton formatin (Urimi): A3 vertikal → A2 → A1 vertikal →
/// A0 vertikal sipas lartësisë së kolonës; 1:75 vetëm kur 1:50 nuk nxë as në A0 vertikal.
/// Harmonia (Urimi): pamja dhe prerjet në raport 1:2.5–1:3 (pamja 1:50 ↔ prerjet 1:20, 1:75 ↔ 1:25), që as kolona të mos
/// dalë e vogël, as prerjet të mëdha.
/// </summary>
public static partial class ColumnSheet
{
    const double Gap = 8;
    /// <summary>Hapi i rreshtave të legjendës pranë prerjes (flluska Ø4 mm).</summary>
    const double LegendPitch = 5.5;
    /// <summary>Lartësia e slotit të tabelës përmbledhëse (deri 5 diametra).</summary>
    const double SummarySlot = 48;

    internal sealed record Cut(int No, Storey First, Storey Last, double Z, List<Storey> Storeys);

    /// <summary>
    /// Gjerësitë fikse të slotit të pamjes sipas formatit (mm): merret e para që e nxë pamjen, që prerjet të fillojnë
    /// gjithmonë në një nga këto x (vende fikse, jo sipas çdo kolone).
    /// </summary>
    public static double[] ElevSlots(SheetFormat f) => f.W switch
    {
        <= 300 => new double[] { 120, 140 },
        <= 420 => new double[] { 140, 160, 180 },
        <= 594 => new double[] { 175, 200, 225 },
        _ => new double[] { 220, 250, 280 },
    };

    public static double ElevSlotW(SheetFormat f, double elevW) =>
        SlotW(ElevSlots(f), elevW);

    public static Sheet Make(VkProject p, ColumnGroup g, IReadOnlyList<ColumnStack> all, Urim r, string code,
                             SheetOptions? opt = null) => new Parts(p, g, all, r, opt ?? SheetOptions.Auto).Alone(code);

    /// <summary>Pjesët e fletës së një tipi kolone: ndërtohen një herë dhe vendosen në fletën e vet ose në një pjesë të fletës së përbashkët.</summary>
    sealed class Parts
    {
        readonly VkProject p; readonly ColumnGroup g; readonly IReadOnlyList<ColumnStack> all; readonly Urim r; readonly SheetOptions opt;
        readonly List<Cut> cuts, rowCuts;
        readonly List<(Storey St, Corbel C, int No)> corb;
        readonly bool alongV;
        readonly Drawing[] tables;
        readonly Drawing sum;
        readonly List<List<JGeom>> jtypes;
        readonly List<string> jnames;
        readonly List<int> jprio;
        readonly int? jForced;
        readonly Dictionary<int, (Drawing D, Dictionary<int, double> CutY)> elevs = new();
        readonly Dictionary<(int, int), Drawing> jcache = new();
        public ColumnGroup G => g;
        public List<string> Notes { get; }
        public string Where { get; }

        public Parts(VkProject p, ColumnGroup g, IReadOnlyList<ColumnStack> all, Urim r, SheetOptions opt)
        {
            (this.p, this.g, this.all, this.r, this.opt) = (p, g, all, r, opt);
            cuts = Cuts(g.Rep, r);
            // konsolat: plani 1:20 si rresht më vete në shtyllën e prerjeve, në kuotën e konsolës
            corb = CorbelList(g.Rep);
            rowCuts = cuts.Concat(corb.Select(cb => new Cut(cb.No, cb.St, cb.St, cb.C.Top, new List<Storey> { cb.St }))).ToList();
            var sched = BarSchedule.For(g);
            alongV = ViewAlongV(g.Rep);
            string title = $"ELEMENTI – KOLONA {g.Mark}";
            // tabela me rreshta 9.5 mm; kur fleta nuk nxë, provohet me rreshta 8 mm para fletës më të madhe
            tables = new[] { Blocks.BarTable(sched, title, codes: r.ShapeCodes), Blocks.BarTable(sched, title, codes: r.ShapeCodes, rowH: 8) };
            sum = Blocks.SummaryTable(sched);
            Notes = ColumnSheet.Notes(p, g, r);
            Where = GridRef.List(g.Members.Select(m => m.Where));
            // detajet e nyjeve (këmba, nyjet e kateve, maja): një për çdo tip, në shtyllën e lirë ngjitur me shiritin e titullit,
            // nga lart poshtë (nuk e zmadhojnë fletën; kur nuk nxënë, paralajmërim dhe VKFLETA për format më të madh)
            jtypes = Joints(g, alongV).GroupBy(j => j.Sig).Select(x => x.ToList()).OrderByDescending(l => l.Max(j => j.Z)).ToList();
            jnames = jtypes.Select((_, i) => $"N{i + 1}").ToList();
            // përparësia kur nuk nxënë të gjitha: nyjet e kateve (më të shpeshtat), maja, këmba
            jprio = Enumerable.Range(0, jtypes.Count)
                .OrderBy(i => jtypes[i][0].Kind switch { JointKind.Mid => 0, JointKind.Top => 1, _ => 2 })
                .ThenByDescending(i => jtypes[i].Count).ThenBy(i => i).ToList();
            jForced = opt.DetailFor("K-K", g.Mark);
        }

        (Drawing D, Dictionary<int, double> CutY) ElevAt(int es)
        {
            if (!elevs.TryGetValue(es, out var v)) { v.D = Elevation(p, g, r, cuts, alongV, es, out v.CutY); elevs[es] = v; }
            return v;
        }

        Drawing Det(int i, int ds)
        {
            if (!jcache.TryGetValue((i, ds), out var d))
            {
                jcache[(i, ds)] = d = JointDetail(jtypes[i][0], jnames[i], jtypes[i], ds);
                d.Name = "nyja " + jnames[i];
            }
            return d;
        }

        // kthen shkallën e detajeve (0 = asnjë) dhe paralajmërimin kur disa nuk nxënë
        int PlaceJoints(Drawing content, Box a, double ew, int es, Drawing elev, out string? warn)
        {
            warn = null;
            if (jtypes.Count == 0) return 0;
            var within = new Box(a.MinX + ew + Gap, a.MinY, a.MaxX, a.MaxY);
            // nën pamjen kur kolona është e shkurtër: detajet që nuk nxënë në shtyllën djathtas, në rreshta nga e majta
            var under = new Box(a.MinX, a.MinY, a.MinX + ew, a.MaxY - elev.Extents.H - Gap);
            var scales = jForced is int jf ? new[] { jf } : new[] { JointScale, 50 };
            // radha: të gjitha në 1:25; pa këmbën (e dukshme edhe në pamje) në 1:25; të gjitha / pa këmbën në 1:50; pastaj
            // më pak nyje sipas përparësisë
            var req = jprio.Where(i => jtypes[i][0].Kind != JointKind.Base).ToList();
            var order = new List<(List<int> Set, int Ds)>();
            foreach (var ds in scales) { order.Add((jprio, ds)); if (req.Count < jprio.Count && req.Count > 0) order.Add((req, ds)); }
            for (int keep = req.Count - 1; keep >= 1; keep--)
                foreach (var ds in scales) order.Add((req.Take(keep).ToList(), ds));
            foreach (var (set, ds) in order)
            {
                var subset = set.OrderBy(i => i).ToList();
                var map = new FreeMap(content, a, 2.5);
                var placed = new List<(Drawing D, P2 At)>();
                foreach (var i in subset)
                {
                    var d = Det(i, ds); var e = d.Extents;
                    if (!map.Find(e.W, e.H, within, out var at, rightAligned: true) && !map.FindRow(e.W, e.H, under, out at)) break;
                    placed.Add((d, new P2(at.X - e.MinX, at.Y - e.MinY)));
                    map.Occupy(new Box(at.X, at.Y, at.X + e.W, at.Y + e.H));
                }
                if (placed.Count < subset.Count) continue;
                foreach (var (d, at) in placed) content.Add(d, at);
                int n0 = content.Items.Count;
                JointTags(content, g, subset.Select(i => (jnames[i], jtypes[i])).ToList(), elev, a, es, alongV);
                // emrat N1… janë pjesë e pamjes: lëvizin bashkë me të
                for (int k = n0; k < content.Items.Count; k++) content.Items[k] = content.Items[k] with { Blk = "pamja" };
                var miss = req.Except(subset).Select(i => jnames[i]).ToList();
                if (miss.Count > 0) warn = $"Detajet e nyjeve {string.Join(", ", miss)} nuk nxënë në fletë – me VKFLETA zgjidh një format më të madh.";
                return ds;
            }
            warn = $"Detajet e nyjeve nuk nxënë në fletë{(jForced is int f0 ? $" në 1:{f0}" : "")} – me VKFLETA zgjidh një format më të madh.";
            return 0;
        }

        /// <summary>Një provë vendosjeje në kutinë <paramref name="a"/>; Why = arsyeja kur nuk nxë.</summary>
        (Drawing Content, string? Why, string? Joints, List<int> Scales, int Ds) Try(Box a, double[] slots, int mode, int es, int sc, int ti, Func<string?>? extra = null)
        {
            var res = TryIn(a, slots, mode, es, sc, ti, 0, extra);
            int first = jForced ?? JointScale;
            if (res.Why is not null || (res.Joints is null && (jtypes.Count == 0 || res.Ds == first))) return res;
            // detajet e nyjeve pa vend (ose vetëm në 1:50): skicat e stafave mblidhen më ngushtë dhe lënë një shtyllë të lirë ngjitur me shiritin e titullit
            // shtylla më e gjerë e detajeve; pastaj pa këmbën, që është më e gjerë dhe gjen vend diku tjetër
            var mid = jprio.Where(i => jtypes[i][0].Kind != JointKind.Base).ToList();
            foreach (var ds in jForced is int jf ? new[] { jf } : new[] { JointScale, 50 })
            {
                foreach (var set in mid.Count > 0 && mid.Count < jtypes.Count ? new[] { jprio, mid } : new[] { jprio })
                {
                    var alt = TryIn(a, slots, mode, es, sc, ti, set.Max(i => Det(i, ds).Extents.W) + 4, extra);
                    if (alt.Why is null && alt.Joints is null && (res.Joints is not null || alt.Ds == first)) return alt;
                }
                if (res.Joints is null) break;          // nxënë në 1:50: shtylla e lirë vlen vetëm kur i kthen në 1:25
            }
            return res;
        }

        (Drawing Content, string? Why, string? Joints, List<int> Scales, int Ds) TryIn(Box a, double[] slots, int mode, int es, int sc, int ti, double reserve, Func<string?>? extra)
        {
            var table = tables[ti];
            var (elev, cutY) = ElevAt(es);
            double ew = SlotW(slots, elev.Extents.W);
            double rightW = a.W - ew - Gap;
            // gjerësia e VENDNDODHJES: fikse për formatin (rreshti i fundit djathtas: përmbledhja | VENDNDODHJA);
            // në mënyrën 2 sa mbetet në krah të tabelës ELEMENTI
            double keyW = mode == 3 ? TightKey : mode == 2 ? Math.Clamp(a.W - slots[0] - Gap - table.Extents.W - Gap - Gap, 60, 110)
                                    : Math.Clamp(a.W - slots[^1] - Gap - sum.Extents.W - Gap, 60, 110);
            var key = Blocks.KeyPlan(p, all, g.Members, keyW, keyW * 0.85, "VENDNDODHJA " + g.Mark, out _);
            var drawn = new HashSet<int>();
            var rows = cuts.Select(c => SectionRow(g, c, r, sc, rightW - reserve, p.Info.CoverColumn, drawn))
                           .Concat(corb.Select(cb => CorbelPlan(g, cb.St, cb.C, cb.No, corb.Count, r, sc, p.Info.CoverColumn))).ToList();
            var content = Layout(a, mode, ew, elev, cutY, rowCuts, rows, table, sum, key, out var why);
            why ??= extra?.Invoke();
            int jds = 0; string? jwarn = null;
            if (why is null) jds = PlaceJoints(content, a, ew, es, elev, out jwarn);
            var scs = new List<int> { es, sc };
            if (jds > 0 && !scs.Contains(jds)) scs.Add(jds);
            return (content, why, jwarn, scs, jds);
        }

        /// <summary>Fleta më vete e tipit.</summary>
        public Sheet Alone(string code)
        {
            var forced = opt.FormatFor("K-K", g.Mark);
            int? viewForced = opt.ViewFor("K-K", g.Mark), secForced = opt.SectionFor("K-K", g.Mark);
            // Urimi: pamja mbetet në shkallën e vet (1:50) dhe përcakton madhësinë e fletës – më shumë kate, fletë më e madhe;
            // më pak kate, fletë më e vogël (A3V → A2 → A1V → A0V). 1:75 vetëm kur 1:50 nuk nxë as në A0V, 1:100 vetëm në A0V.
            var fmts = forced is not null ? new[] { forced } : Formats.VER;
            int[] SecFor(int es) => secForced is int fs ? new[] { fs } : es == 100 ? new[] { 25 } : new[] { 20, 25 };
            // pamja në gjithë lartësinë (ELEMENTI djathtas) para ELEMENTI poshtë pamjes
            // mënyrat: 2 = ELEMENTI poshtë djathtas me përmbledhjen mbi VENDNDODHJEN në krah të saj (lë më shumë vend për
            // prerjet, një për çdo kat); 0 = ELEMENTI djathtas mbi rreshtin përmbledhja | VENDNDODHJA; 1 = ELEMENTI poshtë pamjes.
            // Gjerësia e VENDNDODHJES është fikse për formatin, që blloqet të rrinë në të njëjtin vend në çdo fletë.
            var tries = (viewForced is int vf ? new[] { vf } : new[] { 50, 75, 100 })
                .SelectMany(es => fmts.Where(f => es < 100 || f.Name == Formats.A0V.Name || forced is not null || viewForced is not null)
                    .SelectMany(f => SecFor(es).SelectMany(sc => new[] { 0, 1 }.SelectMany(ti => new[] { 2, 0, 1 }.Select(mode => (f, mode, es, sc, ti))))))
                .ToArray();
            Sheet? sheet = null, small = null;
            foreach (var (fmt, mode, es, sc, ti) in tries)
            {
                // A3 pa vend për të gjitha detajet e nyjeve: A2 (formati i kolonave të Urimit) kur aty nxënë të gjitha
                if (small is not null && (fmt.Name != Formats.A2.Name || es != 50)) continue;
                var (content, why, jwarn, scs, _) = Try(fmt.Area, ElevSlots(fmt), mode, es, sc, ti,
                    () => TitleBlock.NotesFit(fmt, Notes) ? null : "shënimet nuk nxënë në shiritin e titullit");
                sheet = new Sheet
                {
                    Code = code, Format = fmt, Content = content,
                    Title = $"ARMIMI I KOLONËS {g.Mark} ({Where})", Key = g.Mark, Owners = { g.Mark },
                    Scales = string.Join(", ", scs.Select(x => $"1:{x}")),
                };
                sheet.Notes.AddRange(Notes);
                if (why is null)
                {
                    if (jwarn is null) return sheet;
                    if (small is null) sheet.Warnings.Add(jwarn);
                    if (forced is null && fmt.Name == Formats.A3V.Name && es == 50) { small ??= sheet; continue; }
                    if (small is not null) continue;
                    return sheet;
                }
                sheet.Warnings.Clear();
                sheet.Warnings.Add($"{fmt.Name} 1:{es}/1:{sc}: {why}");
            }
            if (small is not null) return small;
            if (forced is not null || viewForced is not null)
                sheet!.Warnings.Insert(0, $"Zgjedhja me dorë ({(forced is not null ? forced.Name : "")}{(viewForced is int v0 ? $" 1:{v0}" : "")}) nuk e nxë përmbajtjen – zgjidh një format më të madh ose shkallë tjetër.");
            else sheet!.Warnings.Insert(0, "Përmbajtja nuk nxë as në A0 vertikal – kontrollo fletën.");
            return sheet;
        }

        /// <summary>Mund të rrijë me kolona të tjera: pa zgjedhje me dorë të fletës, dhe pamja 1:50 nën lartësinë e dhënë.</summary>
        public bool CanShare(double maxH) =>
            opt.FormatFor("K-K", g.Mark) is null && opt.ViewFor("K-K", g.Mark) is null && opt.SectionFor("K-K", g.Mark) is null && jForced is null
            && ElevAt(50).D.Extents is var e && e.H <= maxH && e.W <= ShareSlots[^1];

        /// <summary>Tipi në një rrip të fletës së përbashkët (W × H, nga (0,0)); null kur nuk nxë me të gjitha detajet e nyjeve.</summary>
        public (Drawing Content, List<int> Scales)? Strip(double w, double h)
        {
            foreach (var mode in new[] { 2, 0, 3 })
                foreach (var ti in new[] { 0, 1 })
                {
                    var (content, why, joints, scs, _) = Try(new Box(0, 0, w, h), ShareSlots, mode, 50, 20, ti);
                    if (why is null && joints is null) return (content, scs);
                }
            return null;
        }

        double? _min;
        /// <summary>Lartësia më e vogël e rripit (hapi 4 mm); +∞ kur nuk nxë as në <paramref name="maxH"/>.</summary>
        public double MinH(double w, double maxH)
        {
            if (_min is { } m) return m;
            if (!CanShare(maxH)) return (_min = double.PositiveInfinity).Value;
            double lo = Math.Ceiling(ElevAt(50).D.Extents.H / 10) * 10;
            for (double h = lo; h <= maxH; h += 4) if (Strip(w, h) is not null) return (_min = h).Value;
            return (_min = double.PositiveInfinity).Value;
        }
    }

    /// <summary>Vendet e pamjes në rripin e fletës së përbashkët (si në A3 vertikal, por me vend për kolonat e gjera).</summary>
    static readonly double[] ShareSlots = { 120, 140, 160 };
    /// <summary>Gjerësia e VENDNDODHJES në rripin e ngjeshur (mënyra 3): ELEMENTI | përmbledhja | vendndodhja në një rresht nën pamjen dhe prerjet.</summary>
    const double TightKey = 78;
    static double SlotW(double[] slots, double elevW) => slots.Where(w => w >= elevW - 0.5).DefaultIfEmpty(slots[^1]).First();

    /// <summary>
    /// Fletët K-K të të gjitha tipeve: tipi i lartë ka fletën e vet; kolonat e vogla (pak kate) rrinë bashkë në një A2 vertikale, njëra
    /// nën tjetrën (Urimi: "kolonat: A2 vertikal; kolonat e vogla bashkë në një fletë"). <paramref name="only"/>: vetëm fleta që mban këtë markë.
    /// </summary>
    public static List<Sheet> All(VkProject p, IReadOnlyList<ColumnGroup> groups, IReadOnlyList<ColumnStack> all, Urim r, int firstNo = 1, SheetOptions? opt = null, string? only = null)
    {
        opt ??= SheetOptions.Auto;
        var parts = groups.Select(g => new Parts(p, g, all, r, opt)).ToList();
        var area = Formats.A2.Area;
        const double sep = 8;                                                  // drita ndërmjet dy kolonave
        var packs = new List<List<int>>();
        var used = new bool[parts.Count];
        double H(int i) => parts[i].MinH(area.W, area.H * 0.7);
        // "Nga fletë tjetër": kolonat që Urimi i do bashkë ndajnë një A2 si kolonat e vogla; kur nuk nxënë ashtu, secila ndërtohet vetë dhe
        // fletët bashkohen pastaj (SheetFit)
        var bound = new Dictionary<int, List<int>>(); var solo = new HashSet<int>();
        foreach (var g in opt.GroupsOf("K-K"))
        {
            var set = new List<int>(); var own = new List<int>();
            foreach (var k in g.Keys)
            {
                int i = parts.FindIndex(x => x.G.Mark.Equals(k, StringComparison.OrdinalIgnoreCase)); bool copy = g.IsCopy(k);
                if (i < 0 || set.Count == 0 && copy || !copy && (used[i] || solo.Contains(i) || bound.ContainsKey(i))) continue;
                set.Add(i); if (!copy) own.Add(i);
            }
            if (set.Count < 2) continue;
            if (set.All(i => !double.IsInfinity(H(i))) && set.Sum(H) + sep * (set.Count - 1) <= area.H + 0.1 && TitleBlock.NotesFit(Formats.A2, SharedNotes(set.Select(k => parts[k]).ToList())))
            {
                bound[set[0]] = set; foreach (int i in own.Skip(1)) used[i] = true;
            }
            else solo.UnionWith(own);
        }
        for (int i = 0; i < parts.Count; i++)
        {
            if (used[i]) continue;
            used[i] = true;
            var pack = bound.GetValueOrDefault(i) ?? new List<int> { i };
            if (r.ColumnsTogether && !bound.ContainsKey(i) && !solo.Contains(i) && !double.IsInfinity(H(i)))
            {
                double left = area.H - H(i);
                for (int j = i + 1; j < parts.Count; j++)
                {
                    if (used[j] || bound.ContainsKey(j) || solo.Contains(j) || double.IsInfinity(H(j)) || H(j) + sep > left + 0.1) continue;
                    if (!TitleBlock.NotesFit(Formats.A2, SharedNotes(pack.Append(j).Select(k => parts[k]).ToList()))) continue;
                    pack.Add(j); used[j] = true; left -= H(j) + sep;
                }
            }
            packs.Add(pack);
        }
        var res = new List<Sheet>();
        for (int k = 0; k < packs.Count; k++)
        {
            var pack = packs[k];
            if (only is not null && !pack.Any(i => parts[i].G.Mark == only)) continue;
            string code = $"K-K-{firstNo + k:00}";
            res.Add(pack.Count == 1 ? parts[pack[0]].Alone(code) : Shared(pack.Select(i => parts[i]).ToList(), pack.Select(H).ToList(), code, sep));
        }
        return res;
    }

    /// <summary>Disa kolona të vogla në një A2 vertikale: secila në rripin e vet në gjithë gjerësinë, me tabelën dhe vendndodhjen e vet.</summary>
    static Sheet Shared(List<Parts> l, List<double> min, string code, double sep)
    {
        var a = Formats.A2.Area;
        double extra = Math.Floor((a.H - min.Sum() - sep * (l.Count - 1)) / l.Count);   // vendi i lirë ndahet njëlloj
        var content = new Drawing { Blocks = true };
        var scales = new List<int>();
        double top = a.MaxY;
        for (int i = 0; i < l.Count; i++)
        {
            double h = min[i] + extra;
            var s = l[i].Strip(a.W, h);
            if (s is null) { h = min[i]; s = l[i].Strip(a.W, h); }
            // rripi i fundit rri poshtë: vendndodhja e tij në cepin e fletës
            double y = i == l.Count - 1 ? a.MinY : top - h;
            content.AddNested(s!.Value.Content, new P2(a.MinX, y));
            foreach (var x in s.Value.Scales) if (!scales.Contains(x)) scales.Add(x);
            top = y - sep;
        }
        var marks = l.Select(x => x.G.Mark).ToList();
        var sheet = new Sheet
        {
            Code = code, Format = Formats.A2, Content = content, Key = string.Join(", ", marks),
            Title = $"ARMIMI I KOLONAVE {string.Join(", ", marks)}", Scales = string.Join(", ", scales.Select(x => $"1:{x}")),
        };
        sheet.Owners.AddRange(marks);
        sheet.Notes.AddRange(SharedNotes(l));
        return sheet;
    }

    /// <summary>Shënimet e përbashkëta një herë; ato që ndryshojnë me markën përpara; MIDAS në një rresht kur mjafton në çdo kat.</summary>
    static List<string> SharedNotes(List<Parts> l)
    {
        var res = new List<string>();
        foreach (var n in l.SelectMany(x => x.Notes.Where(n => !n.StartsWith("MIDAS "))).Distinct())
        {
            var who = l.Where(x => x.Notes.Contains(n)).Select(x => x.G.Mark).ToList();
            res.Add(who.Count == l.Count ? n : $"{string.Join(", ", who)}: {n}");
        }
        var ok = new List<string>();
        foreach (var x in l)
        {
            var m = x.Notes.Where(n => n.StartsWith("MIDAS ")).ToList();
            if (m.Count == 0) continue;
            if (m.All(n => n.EndsWith("– OK."))) ok.Add(x.G.Mark);
            else res.AddRange(m.Where(n => !n.EndsWith("– OK.")).Select(n => $"{x.G.Mark}: {n}"));
        }
        if (ok.Count > 0) res.Add($"MIDAS, {string.Join(", ", ok)}: As,vend ≥ As,nev në çdo kat.");
        return res;
    }

    // ------------------------------------------------------------------ faqosja (vende fikse)

    /// <summary>
    /// Fleta si rrjet i balancuar, me vende fikse:
    ///  shtylla majtas: pamja në gjithë lartësinë, ELEMENTI djathtas mbi rreshtin e fundit (mode 0); ose ELEMENTI poshtë
    ///  djathtas me përmbledhjen mbi VENDNDODHJEN në krah të saj (mode 2, kur prerjet janë shumë); ose pamja lart dhe
    ///  ELEMENTI poshtë saj (mode 1; mode 3 = po ashtu, me VENDNDODHJE të ngushtë, vetëm te rripat e kolonave një-katëshe);
    ///  shtylla djathtas: prerjet nga lart poshtë; rreshti i fundit: TABELA PËRMBLEDHËSE | VENDNDODHJA (gjithmonë aty).
    /// Prerjet shpërndahen në gjithë lartësinë e shtyllës (sipas radhës së kuotave), që hapësira e lirë të ndahet
    /// njëtrajtësisht (balanca e fletës).
    /// </summary>
    static Drawing Layout(Box a, int mode, double ew, Drawing elev, Dictionary<int, double> cutY, List<Cut> cuts,
                          List<(Drawing D, double Cy)> rows, Drawing table, Drawing sum, Drawing key, out string? why)
    {
        var res = new Drawing { Blocks = true };
        why = null;
        bool band = mode is 1 or 3;

        var te = table.Extents; var se = sum.Extents; var ke = key.Extents;
        var right = new Box(a.MinX + Math.Max(ew, band ? te.W : 0) + Gap, a.MinY, a.MaxX, a.MaxY);
        // rreshti i fundit djathtas: përmbledhja | VENDNDODHJA (maja e përmbledhjes në kuotë fikse);
        // te fletët e ngushta (A3 vertikal) dhe në mënyrën 2 përmbledhja shkon mbi VENDNDODHJEN
        double rowTop, sx;
        res.Add(key, new P2(a.MaxX - ke.MaxX, a.MinY - ke.MinY));
        if (mode != 2 && a.MaxX - ke.W - Gap - se.W >= right.MinX - 0.5)
        {
            rowTop = a.MinY + Math.Max(Math.Max(se.H, SummarySlot), ke.H);
            sx = a.MaxX - ke.W - Gap - se.W;
        }
        else
        {
            rowTop = a.MinY + ke.H + Gap + Math.Max(se.H, SummarySlot);   // maja e përmbledhjes në kuotë fikse
            sx = a.MaxX - se.W;
        }
        res.Add(sum, new P2(sx - se.MinX, rowTop - se.MaxY));

        // pamja: majtas-lart
        var ee = elev.Extents;
        var eo = new P2(a.MinX - ee.MinX, a.MaxY - ee.MaxY);
        res.Add(elev, eo);
        if (ee.W > ew + 0.5) why = "pamja është më e gjerë se vendi i saj";
        if (ee.H > a.H + 0.5) why ??= "pamja nuk nxë në lartësi";
        if (sx < right.MinX - 0.5 || a.MaxX - ke.W < right.MinX - 0.5) why ??= "përmbledhja dhe VENDNDODHJA nuk nxënë djathtas";

        double floorY;
        if (mode == 2)
        {
            // ELEMENTI poshtë majtas në zonën djathtas, përmbledhja + VENDNDODHJA në krah të saj
            res.Add(table, new P2(right.MinX - te.MinX, a.MinY - te.MinY));
            if (right.MinX + te.W + Gap > a.MaxX - Math.Max(se.W, ke.W) + 0.5) why ??= "ELEMENTI dhe VENDNDODHJA nuk nxënë krah për krah";
            floorY = a.MinY + Math.Max(te.H, rowTop - a.MinY) + Gap;
        }
        else if (band)
        {
            res.Add(table, new P2(a.MinX - te.MinX, a.MinY - te.MinY));
            if (ee.H + Gap + te.H > a.H + 0.5) why ??= "pamja dhe tabela ELEMENTI nuk nxënë njëra mbi tjetrën";
            floorY = rowTop + Gap;
        }
        else
        {
            res.Add(table, new P2(right.MinX - te.MinX, rowTop + Gap - te.MinY));
            if (te.W > right.W + 0.5) why ??= "tabela është më e gjerë se zona djathtas";
            floorY = rowTop + Gap + te.H + Gap;
        }
        var region = new Box(right.MinX, floorY, right.MaxX, a.MaxY);
        // drita ndërmjet prerjeve: më e ngushtë vetëm kur përndryshe nuk nxënë (rripi i fletës së përbashkët, shtylla e lirë e detajeve)
        double rg = Math.Clamp((region.H - rows.Sum(x => x.D.Extents.H)) / Math.Max(1, rows.Count - 1) - 0.01, 4, Gap);

        // prerjet: radha nga lart poshtë sipas kuotës së prerjes
        var order = Enumerable.Range(0, rows.Count).OrderByDescending(i => cutY[cuts[i].No]).ToList();
        var want = new double[rows.Count];   // maja e dëshiruar
        foreach (var i in order)
        {
            var e = rows[i].D.Extents;
            want[i] = eo.Y + cutY[cuts[i].No] + (e.MaxY - rows[i].Cy);   // qendra e prerjes te kuota e shenjës
            if (e.W > region.W + 0.5) why ??= $"prerja {cuts[i].No}-{cuts[i].No} është më e gjerë se zona djathtas";
        }
        if (order.Count > 0)
        {
            // shpërndarje njëtrajtëse në gjithë shtyllën: hapësira e lirë ndahet në n+1 pjesë të barabarta
            double total = order.Sum(i => rows[i].D.Extents.H);
            double g = Math.Max(rg, (region.H - total) / (order.Count + 1));
            double y = region.MaxY - g;
            foreach (var i in order) { want[i] = y; y -= rows[i].D.Extents.H + g; }
        }
        var top = new double[rows.Count];
        double limit = region.MaxY;
        foreach (var i in order)
        {
            var e = rows[i].D.Extents;
            top[i] = Math.Min(want[i], limit);
            limit = top[i] - e.H - rg;
        }
        // nga poshtë lart: asnjë prerje nën kufirin e tabelave
        double floor = region.MinY;
        foreach (var i in Enumerable.Reverse(order))
        {
            var e = rows[i].D.Extents;
            if (top[i] - e.H < floor) top[i] = floor + e.H;
            floor = top[i] + rg;
        }
        foreach (var i in order)
        {
            var e = rows[i].D.Extents;
            res.Add(rows[i].D, new P2(region.MinX - e.MinX, top[i] - e.MaxY));
        }
        if (order.Count > 0 && top[order[0]] > region.MaxY + 0.5) why ??= "prerjet nuk nxënë mbi tabelat";
        return res;
    }

    // ------------------------------------------------------------------ prerjet

    /// <summary>
    /// Një prerje për çdo kat (Urimi, <see cref="Urim.ColumnSectionEveryStorey"/>); përndryshe grupon katet e njëpasnjëshëm
    /// me prerje identike: PRERJA 1-1 (KATI 1 ÷ KATI 3).
    /// </summary>
    internal static List<Cut> Cuts(ColumnStack s, Urim r)
    {
        var res = new List<Cut>();
        string? prev = null;
        foreach (var st in s.Storeys)
        {
            double z = Columns.CutZ(st, r);
            var sig = r.ColumnSectionEveryStorey ? $"{res.Count}" : SectionSig(s, st, z);
            if (sig == prev && res.Count > 0)
            {
                var c = res[^1];
                c.Storeys.Add(st);
                res[^1] = c with { Last = st };
            }
            else res.Add(new Cut(res.Count + 1, st, st, z, new List<Storey> { st }));
            prev = sig;
        }
        return res;
    }

    static string SectionSig(ColumnStack s, Storey st, double z)
    {
        var bars = Columns.BarsAt(s, st, z).Select(b => $"{Num.K(b.At.X, 5)},{Num.K(b.At.Y, 5)},{b.Dia}")
                          .OrderBy(x => x, StringComparer.Ordinal);
        var stir = Columns.StirrupZones(st).Select(q => $"{q.Dia}/{Math.Round(q.S)}").Distinct().OrderBy(x => x);
        var shapes = st.Stirrups.Select(x => string.Join(";", x.Curve.Select(c => { var l = s.Local(c); return $"{Num.K(l.X, 5)},{Num.K(l.Y, 5)}"; })))
                                .Distinct().OrderBy(x => x, StringComparer.Ordinal);
        return $"{st.Sec.Key}|{string.Join(" ", bars)}|{string.Join(" ", stir)}|{string.Join(" ", shapes)}";
    }

    /// <summary>Stafat e ndryshme të katit (koordinata lokale, pa pikën mbyllëse).</summary>
    static List<(RebarSet Set, List<P2> Loc)> HoopShapes(ColumnStack s, Storey st)
    {
        var res = new List<(RebarSet, List<P2>)>();
        var seen = new HashSet<string>();
        foreach (var x in st.Stirrups)
        {
            var loc = x.Curve.Select(q => { var l = s.Local(q); return new P2(l.X, l.Y); }).ToList();
            if (loc.Count > 2 && (loc[0] - loc[^1]).Len < 1) loc.RemoveAt(loc.Count - 1);
            var key = string.Join(";", loc.Select(q => $"{Num.K(q.X, 1)},{Num.K(q.Y, 1)}"));
            if (seen.Add(key)) res.Add((x, loc));
        }
        return res;
    }

    /// <summary>
    /// Rreshti i një prerjeje: prerja (beton, stafat e kuqe, shufrat pika të zeza, kuotat), legjenda e pozicioneve
    /// dhe skicat e stafave në TË NJËJTËN shkallë, me krahët e kuotuar. Kthen edhe y-në e qendrës së prerjes.
    /// </summary>
    /// <param name="drawn">
    /// Pozicionet e stafave që kanë skicë tashmë në fletë: çdo lloj stafe skicohet vetëm një herë (te prerja e parë ku del),
    /// si bllok më vete "stafaN" që lëvizet veçmas. Null = të gjitha (pamja e panelit).
    /// </param>
    internal static (Drawing D, double Cy) SectionRow(ColumnGroup g, Cut c, Urim r, int scale, double maxW, double cover, ISet<int>? drawn = null)
    {
        var s = g.Rep; var st = c.First; var sec = st.Sec;
        double k = 1.0 / scale;
        var d = new Drawing($"prerja{c.No}") { Tag = $"kolonë:{st.Col.Id}@{scale}" };
        var outline = sec.Outline.Select(q => q * k).ToList();
        var holes = sec.Holes.Select(h => h.Select(q => q * k).ToList()).ToList();
        d.Add(new Hatch(outline, Layers.ConcreteFill) { Holes = holes });
        d.Add(new PLine(outline, true, Layers.Concrete));
        foreach (var h in holes) d.Add(new PLine(h, true, Layers.Concrete));
        // çelik–beton: profili I gri me konturë të errët
        if (sec.Steel is { } stl)
        {
            var io = stl.Outline.Select(q => q * k).ToList();
            d.Add(new Hatch(io, Layers.SteelFill));
            d.Add(new PLine(io, true, Layers.Steel));
        }
        var sb = Geo.BoundsOf(outline);
        // aksi i kolonës (pika e vendosjes): kryq pikë-vijë
        d.L(new P2(sb.MinX - 2, 0), new P2(sb.MaxX + 2, 0), Layers.Grid);
        d.L(new P2(0, sb.MinY - 2), new P2(0, sb.MaxY + 2), Layers.Grid);

        // stafat
        var hoops = HoopShapes(s, st);
        foreach (var (hs, loc) in hoops)
        {
            var pts = loc.Select(q => q * k).ToList();
            if (IsTie(hs, loc))
            {
                d.Add(new PLine(Hoop.TiePath(pts[0], pts[1], TieBend(st, hs) * k, Math.Clamp(r.StirrupHook((int)hs.Dia) * k, 1.2, 3.0)), false, Layers.Stirrup));
                continue;
            }
            d.Add(new PLine(pts, true, Layers.Stirrup));
            if (!hs.IsSpiral)   // spiralja s'ka grepa në prerje: vazhdon në spirën tjetër
                Hooks(d, pts, hs.Shape == "rreth", Math.Clamp(r.StirrupHook((int)hs.Dia) * k, 1.2, 3.0), AroundHole(sec, loc));
        }
        // shufrat: pika të zeza
        var bars = Columns.BarsAt(s, st, c.Z);
        // Objekti D: shufrat e grupeve ○ ◐ (copat e zhvendosura) me simbolin e grupit
        foreach (var b in bars)
            if (b.Set.Group > 0) WallSheet.GroupMark(d, new P2(b.At.X * k, b.At.Y * k), Math.Max(0.8, b.Dia / 2 * k), b.Set.Group);
            else d.Add(new Circle(new P2(b.At.X * k, b.At.Y * k), Math.Max(0.5, b.Dia / 2 * k), Layers.BarDot, true));

        // kuotat: zinxhiri i pjesëve poshtë + gjithsej, majtas lartësia
        if (sec.Kind == ShapeKind.Circle)
            d.Add(new Dim(new P2(sb.MinX, sb.MinY), new P2(sb.MaxX, sb.MinY), -5, scale, Layers.Dim, "Ø" + Num.Cm(sec.D)));
        else if (sec.Arms is { } arms)
        {
            // L e pjerrët: faqet e jashtme të krahëve, trashësitë në skaje dhe këndi ndërmjet krahëve
            var (a1, a2) = (arms[0], arms[1]);
            d.Add(new Dim(a1.O * k, a1.At(a1.Len, 0) * k, -5, scale, Layers.Dim));
            d.Add(new Dim(a2.O * k, a2.At(a2.Len, 0) * k, 5, scale, Layers.Dim));
            d.Add(new Dim(a1.At(a1.Len, 0) * k, a1.At(a1.Len, a1.T) * k, -5, scale, Layers.Dim));
            d.Add(new Dim(a2.At(a2.Len, 0) * k, a2.At(a2.Len, a2.T) * k, 5, scale, Layers.Dim));
            // në qoshen e brendshme: hapja ndërmjet faqeve të brendshme = këndi i krahëve
            AngleMark(d, a1.Cross(a1.T, a2, a2.T) * k, a1.U, sec.Angle, 6, 2.2);
        }
        else
        {
            bool chain = sec.Kind is ShapeKind.Rect or ShapeKind.Ortho || sec.Hollow;
            // kolona e zbrazët: zinxhiri jep murin – vrima – murin, gjithsej përmasën e jashtme
            var xs = chain ? Distinct(outline.Concat(holes.SelectMany(h => h)).Select(q => q.X)) : new List<double> { sb.MinX, sb.MaxX };
            var ys = chain ? Distinct(outline.Concat(holes.SelectMany(h => h)).Select(q => q.Y)) : new List<double> { sb.MinY, sb.MaxY };
            for (int i = 0; i + 1 < xs.Count; i++) d.Add(new Dim(new P2(xs[i], sb.MinY), new P2(xs[i + 1], sb.MinY), -5, scale, Layers.Dim));
            if (xs.Count > 2) d.Add(new Dim(new P2(sb.MinX, sb.MinY), new P2(sb.MaxX, sb.MinY), -10, scale, Layers.Dim));
            for (int i = ys.Count - 1; i > 0; i--) d.Add(new Dim(new P2(sb.MinX, ys[i]), new P2(sb.MinX, ys[i - 1]), -5, scale, Layers.Dim));
            if (ys.Count > 2) d.Add(new Dim(new P2(sb.MinX, sb.MaxY), new P2(sb.MinX, sb.MinY), -10, scale, Layers.Dim));
        }

        // legjenda: shufrat sipas pozicionit + stafat
        double lx = sb.MaxX + (sec.Arms is null ? 5 : 10), ly = sb.MaxY;   // te L e pjerrët kuota e trashësisë rri djathtas
        double legendW = 0;
        bool grouped = bars.Any(b => b.Set.Group > 0);
        // "○ ⑩ 5Ø18": grupi, pozicioni, sasia; copat standarde të të dy grupeve kanë të njëjtin pozicion: "○◐ ⑩ 10Ø18"
        var byPos = bars.GroupBy(b => g.PosOf.TryGetValue(b.Set, out var pn) ? pn : 0)
                        .Select(q => (Key: q.Key, Bars: q.ToList(), Gs: q.Select(b => b.Set.Group).Where(x => x > 0).Distinct().OrderBy(x => x).ToList()))
                        .OrderBy(q => q.Gs.Count == 0 ? 9 : q.Gs[0]).ThenBy(q => q.Key).ToList();
        double gx = !grouped ? 0 : byPos.Any(q => q.Gs.Count > 1) ? 5.6 : 3.2;
        foreach (var (key, grpBars, gsr) in byPos)
        {
            var grp = grpBars;
            for (int m = 0; m < gsr.Count; m++) WallSheet.GroupMark(d, new P2(lx + 1.2 + m * 2.4, ly - 2), 1.0, gsr[m]);
            d.Bubble(new P2(lx + 2 + gx, ly - 2), key);
            var t = d.T(new P2(lx + 5.5 + gx, ly - 2), 2.2, $"{grp.Count()}Ø{Num.F(grp.First().Dia)}", Layers.Text, HA.Left, VA.Middle);
            legendW = Math.Max(legendW, 5.5 + gx + t.Width);
            ly -= LegendPitch;
        }
        var zs = Columns.StirrupZones(st);
        string spac = string.Join("-", zs.Select(z => z.S).Distinct().OrderBy(v => v).Select(v => Num.F(v / 10, "0.#")));
        var stirPos = hoops.Select(h => (Pos: g.PosOf.TryGetValue(h.Set, out var pn) ? pn : 0, h.Set, h.Loc))
                           .GroupBy(h => h.Pos).Select(q => q.First()).OrderBy(q => q.Pos).ToList();
        foreach (var (pos, set, _) in stirPos)
        {
            d.Bubble(new P2(lx + 2, ly - 2), pos);
            var t = d.T(new P2(lx + 5.5, ly - 2), 2.2, $"{(set.IsSpiral ? "Sp" : "St")}Ø{Num.F(set.Dia)}/{spac}", Layers.Text, HA.Left, VA.Middle);
            legendW = Math.Max(legendW, 5.5 + t.Width);
            ly -= LegendPitch;
        }
        // grepat e stafës së parë janë në qoshen e vizatuar; stafat e tjera i kanë në qoshen tjetër (alternim)
        if (stirPos.Any(h => h.Set.HooksAlternate))
        {
            bool round = stirPos.All(h => h.Set.Shape == "rreth");
            var t = d.T(new P2(lx, ly - 1.5), 1.6, round ? "mbivendosjet alternohen" : "grepat alternohen në qoshe", Layers.Text, HA.Left, VA.Middle);
            var t2 = d.T(new P2(lx, ly - 3.8), 1.6, "nga stafa në stafë", Layers.Text, HA.Left, VA.Middle);
            legendW = Math.Max(legendW, Math.Max(t.Width, t2.Width));
            ly -= LegendPitch;
        }
        if (sec.Steel is { } sl)
        {
            // shenja I e vogël + emri dhe klasa e profilit
            var ic = new SteelProfile("", 3.2, 3.0, 0.7, 0.7).Outline(new P2(lx + 2, ly - 2), 0);
            d.Add(new Hatch(ic, Layers.SteelFill));
            d.Add(new PLine(ic, true, Layers.Steel));
            var t = d.T(new P2(lx + 5.5, ly - 2), 2.2, $"{sl.Prof.Name} {sl.GradeFor(r.ProfileSteel)}", Layers.Text, HA.Left, VA.Middle);
            legendW = Math.Max(legendW, 5.5 + t.Width);
            ly -= LegendPitch;
        }

        // skicat e stafave në të njëjtën shkallë, nga e majta në të djathtë, rreshta poshtë kur nuk nxënë;
        // kur as e para nuk nxë pranë prerjes, skicat shkojnë poshtë prerjes
        // skica me përmasat e stafës përfaqësuese të pozicionit (si në tabelë), që çdo prerje të tregojë të njëjtat numra
        (RebarSet Set, List<P2> Loc) RepOf((int Pos, RebarSet Set, List<P2> Loc) h)
        {
            var smp = g.Positions.FirstOrDefault(q => q.Nr == h.Pos)?.Sample;
            if (smp is null || ReferenceEquals(smp, h.Set)) return (h.Set, h.Loc);
            var ts = g.Rep.Storeys.FirstOrDefault(t => t.Stirrups.Contains(smp));
            if (ts is null) return (h.Set, h.Loc);
            var e = HoopShapes(g.Rep, ts).FirstOrDefault(x => ReferenceEquals(x.Set, smp));
            return e.Loc is null ? (h.Set, h.Loc) : (smp, e.Loc);
        }
        var sketches = stirPos.Where(h => drawn is null || drawn.Add(h.Pos))
                              .Select(h => { var (rs, rl) = RepOf(h); return Sketch(h.Pos, rs, rl, r, k, AroundHole(sec, h.Loc), TieBend(st, rs)); }).ToList();
        double left = d.Extents.MinX;
        double x0 = lx + legendW + 6, top = sb.MaxY + 2;
        if (sketches.Count > 0 && x0 - left + sketches.Max(q => q.Extents.W) > maxW - 1)
        {
            x0 = left; top = d.Extents.MinY - 4;
        }
        double x = x0, rowH = 0;
        foreach (var sk in sketches)
        {
            var e = sk.Extents;
            if (x > x0 && x - left + e.W > maxW - 1) { x = x0; top -= rowH + 4; rowH = 0; }
            int n0 = d.Items.Count;
            d.Add(sk, new P2(x - e.MinX, top - e.MaxY));
            if (drawn is not null) for (int q = n0; q < d.Items.Count; q++) d.Items[q] = d.Items[q] with { Blk = sk.Name };
            x += e.W + 5; rowH = Math.Max(rowH, e.H);
        }

        // titulli mbi prerje
        string range = c.First == c.Last ? c.First.BaseName : $"{c.First.BaseName} ÷ {c.Last.BaseName}";
        var ext = d.Extents;
        double ty = Math.Max(ext.MaxY, sb.MaxY + 4);
        d.T(new P2(sb.MinX, ty + 1.5), 2.0, $"{range}  ·  {sec.Label}", Layers.Text);
        d.ViewTitle(new P2(sb.MinX, ty + 6.5), $"PRERJA {c.No}-{c.No}", $"SH. 1:{scale}", 3.0);
        d.Declutter();
        // zhvendos që e majta e rreshtit të jetë 0 (kuotat majtas përfshihen)
        var fe = d.Extents;
        return (d.Moved(new P2(-fe.MinX, 0)), sb.Center.Y);
    }

    static List<double> Distinct(IEnumerable<double> v)
    {
        var res = new List<double>();
        foreach (var x in v.OrderBy(q => q)) if (res.Count == 0 || x - res[^1] > 0.05) res.Add(x);
        return res;
    }

    /// <summary>Grepat 135°: dy vija paralele nga qoshja brenda stafës (rrethi: në skajet e mbivendosjes, lart).</summary>
    /// <summary>Këndi i brendshëm (gradë) i poligonit në kulmin i, pavarësisht drejtimit të qarkullimit.</summary>
    static double Corner(IReadOnlyList<P2> pts, int i)
    {
        int n = pts.Count;
        var a = pts[(i - 1 + n) % n] - pts[i]; var b = pts[(i + 1) % n] - pts[i];
        double ang = Math.Acos(Math.Clamp(a.Unit.Dot(b.Unit), -1, 1)) * 180 / Math.PI;
        bool ccw = Geo.Area(pts) > 0;
        // kulm rihyrës: kthesa në drejtim të kundërt me qarkullimin
        double turn = (pts[i] - pts[(i - 1 + n) % n]).Cross(pts[(i + 1) % n] - pts[i]);
        return (turn < 0) == ccw ? 360 - ang : ang;
    }

    /// <summary>
    /// Shenja e këndit: hark me qendër c nga drejtimi u (kundër akrepave) me hapje deg, dhe teksti "120°" në përgjysmore.
    /// </summary>
    static void AngleMark(Drawing d, P2 c, P2 u, double deg, double rad, double th, double hook = 0)
    {
        double a0 = Math.Atan2(u.Y, u.X), sw = deg * Math.PI / 180;
        int n = Math.Max(6, (int)(deg / 6));
        var arc = Enumerable.Range(0, n + 1).Select(j => c + new P2(Math.Cos(a0 + sw * j / n), Math.Sin(a0 + sw * j / n)) * rad).ToList();
        d.Add(new PLine(arc, false, Layers.Dim));
        var bis = new P2(Math.Cos(a0 + sw / 2), Math.Sin(a0 + sw / 2));
        string txt = $"{deg:0}°";
        double tw = TextMetrics.Width(txt, th);
        // teksti jashtë harkut, aq larg sa të mos prekë krahët e këndit
        double dist = Math.Max(rad + th * 0.9, (tw / 2 + 0.5) / Math.Max(0.2, Math.Sin(sw / 2)));
        if (hook > 0) dist = Math.Max(dist, hook + 0.5 + Math.Abs(bis.X) * tw / 2 + Math.Abs(bis.Y) * th / 2);   // pas grepave të stafës
        d.T(c + bis * dist, th, txt, Layers.Text, HA.Center, VA.Middle);
    }

    /// <summary>Stafa e hapur C: një krah me grep në të dy skajet (kurba ka vetëm dy pika).</summary>
    internal static bool IsTie(RebarSet x, IReadOnlyList<P2> loc) => loc.Count == 2 && !x.IsSpiral && x.Shape != "rreth";

    /// <summary>Rrezja e grepit të stafës C: nga qendra e shufrës më të trashë të katit te vija e stafës.</summary>
    static double TieBend(Storey st, RebarSet x) => (st.Long.Select(b => b.Dia).DefaultIfEmpty(20).Max() + x.Dia) / 2;

    /// <summary>Stafa që rrethon një vrimë të kolonës së zbrazët.</summary>
    internal static bool AroundHole(Section sec, List<P2> loc) => loc.Count > 2 && sec.Holes.Any(h => Geo.Inside(h, Geo.Centroid(loc))
        && Geo.DistToPoly(h, loc[0]) < Geo.DistToPoly(sec.Outline, loc[0]));       // stafa e jashtme i ka grepat brenda

    /// <summary>Vizaton dy grepat 135°; kthen qoshen ku janë dhe drejtimin nga brenda (për etiketën e grepit).</summary>
    internal static (P2 At, P2 Into) Hooks(Drawing d, List<P2> pts, bool round, double len, bool outward = false)
    {
        if (pts.Count < 3) return (pts.Count > 0 ? pts[0] : default, new P2(0, -1));
        var cen = Geo.Centroid(pts);
        if (round)
        {
            var t = pts.OrderByDescending(q => q.Y).First();
            var dir = (cen - t).Unit;
            foreach (var sx in new[] { -0.9, 0.9 })
            {
                var a = t + new P2(sx, 0);
                d.L(a, a + (dir + new P2(-sx, 0) * 0.6).Unit * len, Layers.Stirrup);
            }
            return (t, dir);
        }
        var bb = Geo.BoundsOf(pts);
        // grepat në një qoshe 90° (te L-ja e pjerrët jo në qoshet 60°/120°), sa më lart-majtas
        bool right90(int i) => Math.Abs(Corner(pts, i) - 90) < 3;
        bool any90 = Enumerable.Range(0, pts.Count).Any(right90);
        int ci = 0; double best = double.MaxValue;
        for (int i = 0; i < pts.Count; i++)
        {
            if (any90 && !right90(i)) continue;
            double dd = (pts[i] - new P2(bb.MinX, bb.MaxY)).Len;
            if (dd < best) { best = dd; ci = i; }
        }
        var cnr = pts[ci];
        // stafa rreth vrimës (kolona e zbrazët): grepat futen në mur, jo në vrimë
        var into = (cen - cnr).Unit * (outward ? -1 : 1);
        var along = (pts[(ci + 1) % pts.Count] - cnr).Unit;
        d.L(cnr, cnr + into * len, Layers.Stirrup);
        d.L(cnr + along * 0.5, cnr + along * 0.5 + into * len, Layers.Stirrup);
        return (cnr, into);
    }

    /// <summary>
    /// Skica e stafës në shkallën e prerjes: drejtkëndëshi me dy krahët e kuotuar (cm, jashtë–jashtë), poligoni me çdo brinjë,
    /// rrethi me Ø dhe mbivendosjen, harqet me R; grepi me gjatësinë e tij; poshtë "(n) StØ8 L=…".
    /// </summary>
    internal static Drawing Sketch(int pos, RebarSet set, List<P2> loc, Urim r, double k, bool outward = false, double bend = 14)
    {
        var d = new Drawing($"stafa{pos}");
        var bb0 = Geo.BoundsOf(loc);
        var pts = loc.Select(q => (q - bb0.Min) * k).ToList();
        var bb = Geo.BoundsOf(pts);
        bool round = set.Shape is "rreth" or "spirale";
        int dia = (int)set.Dia;
        double hookCm = r.StirrupHook(dia) / 10.0;
        if (IsTie(set, loc))
        {
            var tp = Hoop.TiePath(pts[0], pts[1], bend * k, Math.Clamp(r.StirrupHook(dia) * k, 1.2, 3.0));
            tp = tp.Select(q => q - Geo.BoundsOf(tp).Min).ToList();
            d.Add(new PLine(tp, false, Layers.Stirrup));
            // krahu jashtë–jashtë në anën pa grepa, grepat te skaji i parë
            var u = (pts[1] - pts[0]).Unit; var n = u.Perp * -1; var bt = Geo.BoundsOf(tp);
            double lo = tp.Max(q => q.Dot(n)), ha = (tp.Min(q => q.Dot(u)) + tp.Max(q => q.Dot(u))) / 2, ang = Math.Atan2(u.Y, u.X);
            if (ang > Math.PI / 2 + 1e-6) ang -= Math.PI; else if (ang <= -Math.PI / 2 + 1e-6) ang += Math.PI;
            bool up = n.Dot(new P2(-Math.Sin(ang), Math.Cos(ang))) > 0;
            d.T(u * ha + n * (lo + 0.9), 1.8, Num.Cm5((pts[1] - pts[0]).Len / k + dia), Layers.Text, HA.Center, up ? VA.Bottom : VA.Top, ang);
            double yt = d.Extents.MinY - 2.8;
            if (pos > 0) d.Bubble(new P2(1.8, yt), pos, 1.8); double xt = pos > 0 ? 4.4 : 0;
            d.T(new P2(xt, yt), 1.9, $"StØ{Num.F(set.Dia)} L={Num.Cm(set.BarLength)}", Layers.Text, HA.Left, VA.Middle);
            d.T(new P2(xt, yt - 2.6), 1.5, $"C, grepa 135° {Num.F(hookCm, "0.#")}", Layers.Text, HA.Left, VA.Middle);
            return d;
        }
        d.Add(new PLine(pts, true, Layers.Stirrup));
        if (set.IsSpiral)
        {
            // spiralja: Ø e jashtme, hapi dhe spirat e sheshta në skaje; gjatësia e plotë e copës nga rrotulla
            var c0 = Geo.Centroid(pts);
            double rr0 = pts.Average(q => (q - c0).Len);
            d.T(c0, 1.8, "Ø" + Num.Cm5(2 * rr0 / k + dia), Layers.Text, HA.Center, VA.Middle);
            d.T(new P2(c0.X, bb.MaxY + 0.8), 1.8, $"spirale h = {Num.Cm5(set.Spacing)}, {Num.F(r.SpiralEndTurns)} spira të sheshta në skaje", Layers.Text, HA.Center, VA.Bottom);
            var e0 = d.Extents;
            double y0 = e0.MinY - 2.8;
            d.Bubble(new P2(bb.MinX + 1.8, y0), pos, 1.8);
            d.T(new P2(bb.MinX + 4.4, y0), 1.9, $"SpØ{Num.F(set.Dia)} L={Num.Cm(set.BarLength)} (rrotull)", Layers.Text, HA.Left, VA.Middle);
            return d;
        }
        double hl = Math.Clamp(r.StirrupHook(dia) * k, 1.2, 3.0);
        var hook = Hooks(d, pts, round, hl, outward);
        const double th = 1.8;
        var cen = Geo.Centroid(pts);
        // teksti gjithmonë jashtë stafës: "lart" i tij është drejtimi (-sin, cos) i rrotullimit, jo gjithmonë lart në fletë
        static VA Out(P2 n, double ang) => n.Dot(new P2(-Math.Sin(ang), Math.Cos(ang))) > 0 ? VA.Bottom : VA.Top;
        if (round)
        {
            double rr = pts.Average(q => (q - cen).Len);
            d.T(cen, th, "Ø" + Num.Cm5(2 * rr / k + dia), Layers.Text, HA.Center, VA.Middle);
            double lap = SectionDesign.CircleLap(dia);
            d.T(new P2(cen.X, bb.MaxY + 0.8), th, $"mbiv. {Num.Cm(lap)}  grep {Num.F(hookCm, "0.#")}", Layers.Text, HA.Center, VA.Bottom);
        }
        else
        {
            var hp = Restraint.FromPolyline(pts);
            bool rect = pts.Count == 4 && Geo.IsOrtho(pts, 0.05);
            bool rotRect = !rect && pts.Count == 4 && Enumerable.Range(0, 4).All(i => Math.Abs(Corner(pts, i) - 90) < 1);
            if (rotRect)
            {
                // drejtkëndësh i rrotulluar (lidhëse pingul me krahun e pjerrët): dy brinjë fqinje, jashtë–jashtë
                int i0 = Enumerable.Range(0, 4).OrderByDescending(i => (pts[i] + pts[(i + 1) % 4]).Y).First();
                foreach (var i in new[] { i0, (i0 + 1) % 4 })
                {
                    var a = pts[i]; var b = pts[(i + 1) % 4];
                    var m = (a + b) / 2; var u = (b - a).Unit; var n = u.Perp;
                    if (n.Dot(m - cen) < 0) n = n * -1;
                    double ang = Math.Atan2(u.Y, u.X);
                    if (ang > Math.PI / 2 + 1e-6) ang -= Math.PI; else if (ang <= -Math.PI / 2 + 1e-6) ang += Math.PI;
                    d.T(m + n * 0.9, 1.6, Num.Cm5((b - a).Len / k + dia), Layers.Text, HA.Center, Out(n, ang), ang);
                }
            }
            else if (rect)
            {
                d.T(new P2(bb.Center.X, bb.MaxY + 0.8), th, Num.Cm5(bb.W / k + dia), Layers.Text, HA.Center, VA.Bottom);
                d.T(new P2(bb.MaxX + 0.8, bb.Center.Y), th, Num.Cm5(bb.H / k + dia), Layers.Text, HA.Center, VA.Top, Math.PI / 2);
            }
            else
            {
                bool OnArc(P2 q) => hp.Arcs.Any(ac => Math.Abs((q - ac.C).Len - ac.R) < 0.05 * ac.R + 0.2);
                // gjatësitë jashtë–jashtë: kontura e jashtme e shufrës (vija qendrore + Ø/2), si te drejtkëndëshi
                double sg = Geo.Area(pts) > 0 ? 1 : -1;
                var outer = Geo.Offset(pts, -sg * dia / 2.0 * k);
                for (int i = 0; i < pts.Count; i++)
                {
                    var a = pts[i]; var b = pts[(i + 1) % pts.Count];
                    double len = (b - a).Len;
                    if (len < 3 || (OnArc(a) && OnArc(b))) continue;   // kordat e harkut: kuotohet vetëm R
                    double lenOut = (outer[(i + 1) % pts.Count] - outer[i]).Len;
                    var m = (a + b) / 2; var u = (b - a).Unit; var n = u.Perp;
                    if (n.Dot(m - cen) < 0) n = n * -1;
                    double ang = Math.Atan2(u.Y, u.X);
                    if (ang > Math.PI / 2 + 1e-6) ang -= Math.PI; else if (ang <= -Math.PI / 2 + 1e-6) ang += Math.PI;
                    d.T(m + n * 0.9, 1.6, Num.Cm5(lenOut / k), Layers.Text, HA.Center, Out(n, ang), ang);
                }
                // këndet që s'janë 90° (L e pjerrët: 60°/120°, 45°/135°): hark + gradët brenda qoshes
                for (int i = 0; i < pts.Count; i++)
                {
                    var b = pts[i]; var pa = pts[(i - 1 + pts.Count) % pts.Count]; var pn = pts[(i + 1) % pts.Count];
                    if (OnArc(b) || (pa - b).Len < 3 || (pn - b).Len < 3) continue;
                    double deg = Corner(pts, i);
                    if (Math.Abs(deg - 90) < 2 || deg > 178) continue;
                    // nga brinja e njërës anë drejt tjetrës, kundër akrepave (brenda stafës)
                    var ua = (pa - b).Unit; var un = (pn - b).Unit;
                    var u0 = ua.Cross(un) > 0 ? ua : un;
                    AngleMark(d, b, u0, Math.Round(deg), 2.2, 1.5, (b - hook.At).Len < 0.05 ? hl : 0);
                }
                foreach (var (ac, ar) in hp.Arcs)
                    d.T(ac, 1.6, "R" + Num.Cm5(ar / k), Layers.Text, HA.Center, VA.Middle);
            }
            // gjatësia e grepit: jashtë qoshes ku janë grepat
            var ho = hook.At - hook.Into * 1.6;
            bool steep = Math.Abs(hook.Into.X) < 0.35;     // lidhëse e hollë vertikale: anash, jo mbi kuotën e gjerësisë
            if (steep) ho = new P2(hook.At.X - 0.6, ho.Y);
            d.T(ho, 1.5, Num.F(hookCm, "0.#"), Layers.Text, steep || ho.X < hook.At.X ? HA.Right : HA.Left, VA.Middle);
        }
        // etiketa poshtë: (n) StØ8 L=…
        var e = d.Extents;
        double y = e.MinY - 2.8;
        if (pos > 0) d.Bubble(new P2(bb.MinX + 1.8, y), pos, 1.8);
        d.T(new P2(bb.MinX + (pos > 0 ? 4.4 : 0), y), 1.9, $"StØ{Num.F(set.Dia)} L={Num.Cm(set.BarLength)}", Layers.Text, HA.Left, VA.Middle);
        return d;
    }

    // ------------------------------------------------------------------ pamja 1:50 / 1:75

    /// <summary>
    /// Drejtimi i pamjes (true = horizontalja e pamjes është v-ja e seksionit). Urimi: pamja tregon gjithmonë faqen e gjerë të
    /// kolonës (40×60 → faqja 60). Përjashtime: kolona e pjerrët (rrafshi i pjerrësisë) dhe konsola (profili anash). Kolona katrore:
    /// drejtimi ku ndryshon qendra e prerjes (reduktimi ekscentrik), përndryshe u.
    /// </summary>
    public static bool ViewAlongV(ColumnStack s)
    {
        // kolona e pjerrët: pamja në rrafshin e pjerrësisë
        if (s.Inclined) { var dl = s.DriftLocal(s.Top); return Math.Abs(dl.Y) > Math.Abs(dl.X) + 1; }
        // konsola: pamja anash saj (profili me daljen dhe fundin e pjerrët)
        var cbs = s.Storeys.SelectMany(t => t.Col.Corbels).ToList();
        if (cbs.Count > 0) return cbs.All(c => c.AlongY);
        // faqja e gjerë: përmasa më e madhe e seksionit, e mesatarizuar me lartësinë e kateve
        double hu = 0, hv = 0;
        foreach (var t in s.Storeys)
        {
            var b = t.Sec.Bounds;
            double h = Math.Max(t.Height, 1);
            hu += b.W * h; hv += b.H * h;
        }
        double tot = Math.Max(s.Storeys.Sum(t => Math.Max(t.Height, 1)), 1);
        if (Math.Abs(hv - hu) / tot > 1) return hv > hu;
        double du = s.Storeys.Max(t => Math.Abs(t.Sec.Bounds.Center.X)), dv = s.Storeys.Max(t => Math.Abs(t.Sec.Bounds.Center.Y));
        return dv > du + 1;
    }

    static Drawing Elevation(VkProject p, ColumnGroup g, Urim r, List<Cut> cuts, bool alongV, int es, out Dictionary<int, double> cutY)
    {
        var s = g.Rep;
        double k = 1.0 / es;
        double z0 = s.Bottom;
        double Y(double z) => (z - z0) * k;
        double Hz(P3 l) => alongV ? l.Y : l.X;
        double Hp(P2 l) => alongV ? l.Y : l.X;
        // kolona e pjerrët: boshti në kuotën z (mm letre); 0 për kolonat vertikale
        double D(double z) => s.Inclined ? Hp(s.DriftLocal(z)) * k : 0;
        var d = new Drawing("pamja") { Tag = $"kolonë:{s.Storeys[0].Col.Id}@{es}" };
        (double Lo, double Hi) Ext(Storey st) => (st.Sec.Outline.Min(Hp) * k, st.Sec.Outline.Max(Hp) * k);
        double CapHalf(Storey st) => st.Capital is { } cp
            ? Math.Max(cp.HasHead ? (alongV ? cp.H : cp.B) / 2 : 0, cp.HasDrop ? (alongV ? cp.DropH : cp.DropB) / 2 : 0) * k : 0;
        double bmax = s.Storeys.Max(t => Math.Max(Math.Abs(Ext(t).Lo), Math.Abs(Ext(t).Hi)));
        double wmax = Math.Max(bmax, s.Storeys.Max(CapHalf));
        // gjysmëgjerësitë majtas/djathtas të aksit të bazës (kolona e pjerrët: me zhvendosjen e boshtit)
        double sideL = wmax, sideR = wmax;
        if (s.Inclined)
            foreach (var t in s.Storeys)
                foreach (var zz in new[] { t.Z0, t.Z1 })
                {
                    sideL = Math.Max(sideL, -(D(zz) - wmax) + 0);
                    sideR = Math.Max(sideR, D(zz) + wmax);
                }

        // konsolat në profil: dalja + kuotat dhe teksti i forcës djathtas/majtas
        var corb = CorbelList(s);
        foreach (var (cst, c, _) in corb)
        {
            double sg = alongV ? c.Normal.Y : c.Normal.X;
            if (Math.Abs(sg) < 0.5) continue;
            double ext = (CorbelDesign.FrameOf(cst.Sec, c).Face + c.Length) * k + 26;
            if (sg > 0) sideR = Math.Max(sideR, ext + D(c.Top)); else sideL = Math.Max(sideL, ext - D(c.Top));
        }

        // themeli
        double fw = bmax + 12;
        var frect = new[] { new P2(-fw, Y(s.FoundBot)), new P2(fw, Y(s.FoundBot)), new P2(fw, Y(s.FoundTop)), new P2(-fw, Y(s.FoundTop)) };
        d.Add(new Hatch(frect, Layers.ConcreteFill));
        d.L(frect[0], frect[1], Layers.Concrete); d.L(frect[3], frect[2], Layers.Concrete);
        Break(d, frect[0], frect[3]); Break(d, frect[1], frect[2]);
        if (s.OnTransferBeam && s.Foundation is { } tbm)
            d.T(new P2(0, Y(s.FoundBot) - 1.2), 2.0, $"TRA TRANSFERUES {Num.F(tbm.B / 10)}x{Num.F(tbm.H / 10)}",
                Layers.Text, HA.Center, VA.Top);

        double xDim = -Math.Max(fw, sideL + 6);  // lartësia e kateve: majtas, jashtë soletës dhe themelit
        double xLev = xDim - 15;                 // shenjat e niveleve
        const double laneW = 10;                 // hapi i korsive: i njëjtë për të gjitha shufrat
        // djathtas (si Objekti D, K-08): zinxhiri i zonave të stafave, krehri "StØ8/10 – StØ8/20", pastaj korsitë
        double swMax = s.Storeys.Max(t => Math.Max(wmax + 10, CapHalf(t) + 6));
        double xZ = Math.Max(sideR + 3, swMax + 3), xHc = xZ + 6;
        // Objekti D: copat e zhvendosura në korsitë e grupeve ○ ◐ me zinxhirin ku fillon dhe mbaron çdo copë
        bool stag = s.Storeys.Any(t => t.Long.Any(x => x.Group > 0));

        List<P2> Shape(RebarSet set)
        {
            var sk = Columns.Sketch(s, set);
            double zf = set.Curve[0].Z;
            var pts = sk.Select(q => new P2(Wx(q.X, k), Y(zf + q.Y))).ToList();
            int best = 1; double bl = 0;
            for (int m = 1; m < pts.Count; m++) { double l = (pts[m] - pts[m - 1]).Len; if (l > bl) { bl = l; best = m; } }
            double x0 = Math.Min(pts[best - 1].X, pts[best].X);
            return pts.Select(q => new P2(q.X - x0, q.Y)).ToList();
        }
        double footLeft = s.Storeys.SelectMany(st => st.Long).Where(x => g.PosOf.ContainsKey(x))
                               .Select(x => -Shape(x).Min(q => q.X)).DefaultIfEmpty(0).Max();
        // korsitë e grupeve: këmbët dhe grepat kthehen djathtas, prandaj korsia e parë nuk lë vend majtas për to
        double laneX0 = stag ? Math.Max(xHc + 6, fw + 1.5) : Math.Max(xHc + 7, fw + 1.5) + footLeft;
        double laneMax = laneX0;
        var tags = new List<Action>();

        var drawn = new List<(double X, double Lo, double Hi)>();   // shufrat e vizatuara në korsi (kat për kat)
        var levels = new List<double>();
        void Lvl(double z, string name)
        {
            levels.Add(Y(z));
            d.LevelMark(new P2(xLev + 4, Y(z)), Num.Level(z), name);
        }
        Lvl(s.Storeys[0].Z0, s.Storeys[0].BaseName);

        for (int i = 0; i < s.Storeys.Count; i++)
        {
            var st = s.Storeys[i];
            var (lo, hi) = Ext(st);
            double yb = Y(st.Z0), yj = Y(st.CapitalBottom), ys = Y(st.Z1 - st.SlabDepth), yt = Y(st.Z1);
            // trupi i kolonës (me ekscentricitetin ndaj aksit; kolona e pjerrët: faqet ndjekin boshtin)
            double db = D(st.Z0), dj = D(st.CapitalBottom), dt = D(st.Z1);
            d.L(new P2(lo + db, yb), new P2(lo + dj, yj), Layers.Concrete);
            d.L(new P2(hi + db, yb), new P2(hi + dj, yj), Layers.Concrete);
            // kolona e zbrazët: faqet e vrimës me vijë të fshehur; çelik–beton: faqet e profilit me vijë të fshehur
            foreach (var hole in st.Sec.Holes)
            {
                d.L(new P2(hole.Min(Hp) * k + db, yb), new P2(hole.Min(Hp) * k + dj, yj), Layers.Hidden);
                d.L(new P2(hole.Max(Hp) * k + db, yb), new P2(hole.Max(Hp) * k + dj, yj), Layers.Hidden);
            }
            if (st.Sec.Steel is { } stl)
            {
                // profili vazhdon nëpër nyje; fillon mbi themel dhe mbaron nën faqen e sipërme të soletës së fundit
                double z0s = i == 0 ? s.FoundTop : st.Z0, z1s = i == s.Storeys.Count - 1 ? st.Z1 - 50 : st.Z1;
                foreach (var x in new[] { stl.Outline.Min(Hp), stl.Outline.Max(Hp) })
                    d.L(new P2(x * k + D(z0s), Y(z0s)), new P2(x * k + D(z1s), Y(z1s)), Layers.SteelHidden);
            }
            // soleta/trau lart (kolona e pjerrët: rreth boshtit në majë të katit)
            double sw = Math.Max(wmax + 10, CapHalf(st) + 6);
            var slab = new[] { new P2(-sw + dt, ys), new P2(sw + dt, ys), new P2(sw + dt, yt), new P2(-sw + dt, yt) };
            d.Add(new Hatch(slab, Layers.ConcreteFill));
            d.L(slab[0], slab[1], Layers.Concrete); d.L(slab[3], slab[2], Layers.Concrete);
            Break(d, slab[0], slab[3]); Break(d, slab[1], slab[2]);
            // kapiteli dhe pllaka e trashësimit nën soletë
            if (st.Capital is { } cap)
            {
                double yd = ys;
                if (cap.HasDrop)
                {
                    double hw = (alongV ? cap.DropH : cap.DropB) / 2 * k;
                    yd = Y(st.Z1 - st.SlabDepth - cap.DropT);
                    var dp = new[] { new P2(-hw + dt, yd), new P2(hw + dt, yd), new P2(hw + dt, ys), new P2(-hw + dt, ys) };
                    d.Add(new Hatch(dp, Layers.ConcreteFill));
                    d.Add(new PLine(dp, true, Layers.Concrete));
                }
                if (cap.HasHead)
                {
                    double hw = (alongV ? cap.H : cap.B) / 2 * k;
                    var hd = new[] { new P2(lo + dj, yj), new P2(hi + dj, yj), new P2(hw + dt, yd), new P2(-hw + dt, yd) };
                    d.Add(new Hatch(hd, Layers.ConcreteFill));
                    d.Add(new PLine(hd, false, Layers.Concrete));
                    d.L(new P2(-hw + dt, yd), new P2(lo + dj, yj), Layers.Concrete);
                }
            }
            Lvl(st.Z1, st.TopName);

            // aks–faqe kur prerja ndryshon (ekscentriciteti)
            if (i == 0 || s.Storeys[i - 1].Sec.Key != st.Sec.Key)
            {
                double yk = yb + 2.5;
                // numrat jashtë kolonës: brenda i presin shufrat
                Dim Out(Dim q, int side) => q with { Shift = side * ((q.B - q.A).Len / 2 + TextMetrics.Width(q.Value, q.TextH) / 2 + 1.2) };
                if (lo < -0.3) d.Add(Out(new Dim(new P2(lo + db, yk), new P2(db, yk), 0, es, Layers.Dim), -1));
                if (hi > 0.3) d.Add(Out(new Dim(new P2(db, yk), new P2(hi + db, yk), 0, es, Layers.Dim), 1));
            }

            // shufrat brenda konturit: të gjitha shufrat e faqes së pamjes, në vendet e tyre si në prerje (shufrat e faqes së
            // pasme që bien mbi to vizatohen një herë)
            var seenX = new HashSet<long>();
            foreach (var set in st.Long.OrderByDescending(x => x.Dia))
                for (int kk = 0; kk < set.Count; kk++)
                {
                    var pts = set.Curve.Select(q => { var l = s.Local(q + set.Offset(kk)); return new P2(Hz(l) * k + D(l.Z), Y(l.Z)); }).ToList();
                    if (pts.Count < 2) continue;
                    // vendi i shufrës: mesi i pjesës më të gjatë (trupi vertikal, jo këmba ose kthesa)
                    int lm = 1;
                    for (int m = 2; m < pts.Count; m++) if ((pts[m] - pts[m - 1]).Len > (pts[lm] - pts[lm - 1]).Len) lm = m;
                    if (!seenX.Add((long)Math.Round((pts[lm].X + pts[lm - 1].X) / 2 * 5))) continue;
                    d.Add(new PLine(pts, false, Layers.Bar));
                }
            // kapiteli: stafat me gjerësinë e tyre + në secilën anë shufra e pjerrët më afër rrafshit të pamjes, e vizatuar
            // në rrafshin radial (ndjek faqen e pjerrët dhe kthesat e konturit)
            var capBars = new List<(double Off, int Side, List<P3> Loc)>();
            foreach (var set in st.Other.Where(x => x.Partition == ColumnDetailer.CapitalPartition))
            {
                var loc = set.Curve.Select(q => s.Local(q)).ToList();
                if (set.Role == BarRole.Stirrup)
                {
                    double zz = Y(loc[0].Z);
                    d.L(new P2(loc.Min(q => Hz(q)) * k + D(loc[0].Z), zz), new P2(loc.Max(q => Hz(q)) * k + D(loc[0].Z), zz), Layers.BarThin);
                    continue;
                }
                var top = loc[2];
                double off = alongV ? top.X - st.Sec.Center.X : top.Y - st.Sec.Center.Y;
                double inPl = alongV ? top.Y - st.Sec.Center.Y : top.X - st.Sec.Center.X;
                if (Math.Abs(inPl) < Math.Abs(off)) continue;
                capBars.Add((Math.Abs(off), Math.Sign(inPl), loc));
            }
            foreach (var g2 in capBars.GroupBy(x => x.Side))
            {
                var loc = g2.MinBy(x => x.Off).Loc;
                var c0 = st.Sec.Center;
                // largësia radiale e çdo kulmi, e vendosur në anën e pamjes
                d.Add(new PLine(loc.Select(q =>
                {
                    double rr = new P2(q.X - c0.X, q.Y - c0.Y).Len;
                    double hz = (alongV ? c0.Y : c0.X) + g2.Key * rr;
                    return new P2(hz * k + D(q.Z), Y(q.Z));
                }).ToList(), false, Layers.Bar));
            }
            // stafat
            var zset = new HashSet<long>();
            var comb = new List<double>();
            double ex0 = lo * 0.8, ex1 = hi * 0.8;
            if (st.Stirrups.Count > 0)
            {
                ex0 = st.Stirrups.Min(x => x.Curve.Min(q => Hz(s.Local(q)))) * k;
                ex1 = st.Stirrups.Max(x => x.Curve.Max(q => Hz(s.Local(q)))) * k;
            }
            foreach (var set in st.Stirrups)
                for (int j = 0; j < set.Count; j++)
                {
                    double z = set.Curve[0].Z + set.Offset(j).Z;
                    if (!zset.Add((long)Math.Round(z / 5))) continue;
                    comb.Add(z);
                    // spiralja: gjysma e përparme e spirës duket si vijë e pjerrët me ngritje s/2
                    double z2 = set.IsSpiral && j < set.Count - 1 ? z + set.Spacing / 2 : z;
                    d.L(new P2(ex0 + D(z), Y(z)), new P2(ex1 + D(z2), Y(z2)), Layers.BarThin);
                }

            // zonat e stafave: zinxhir i vazhdueshëm Z0 → Z1 (të njëjtët kufij si te dritarja e armimit) + etiketa
            var zones = Columns.StirrupZones(st);
            var bnd = Columns.StirrupBorders(st, zones.Select(q => (q.Z0, q.Z1, q.S)).ToList());
            for (int j = 0; j + 1 < bnd.Count; j++)
            {
                d.Add(new Dim(new P2(xZ, Y(bnd[j + 1])), new P2(xZ, Y(bnd[j])), 0, es, Layers.Dim));
                if (j >= zones.Count) continue;
                string tx = $"StØ{Num.F(zones[j].Dia)}/{Num.F(zones[j].S / 10, "0.#")}";
                if (Y(bnd[j + 1]) - Y(bnd[j]) >= tx.Length * 1.05 + 1)
                    d.T(new P2(xHc + 3.6, (Y(bnd[j]) + Y(bnd[j + 1])) / 2), 1.6, tx, Layers.Text, HA.Center, VA.Middle, Math.PI / 2);
            }
            // krehri: një dhëmb për çdo stafë
            d.L(new P2(xHc, yb), new P2(xHc, yt), Layers.Thin);
            foreach (var zz in comb) d.L(new P2(xHc, Y(zz)), new P2(xHc + 1.4, Y(zz)), Layers.Thin);
            // lartësia e katit majtas
            d.Add(new Dim(new P2(xDim, Y(st.Z1)), new P2(xDim, Y(st.Z0)), -4, es, Layers.Dim));

            if (stag) continue;
            // korsitë: forma e shufrës për çdo pozicion të katit
            var posSets = st.Long.Where(x => g.PosOf.ContainsKey(x)).GroupBy(x => g.PosOf[x]).OrderBy(x => x.Key).ToList();
            for (int j = 0; j < posSets.Count; j++)
            {
                var set = posSets[j].First();
                double lx = laneX0 + (2 * j + (i % 2)) * laneW;
                laneMax = Math.Max(laneMax, lx + laneW);
                LaneBar(set, posSets[j].Sum(x => x.Count), lx, g.PosOf[set], 4);
                drawn.Add((lx, set.Curve.Min(q => q.Z), set.Curve.Max(q => q.Z)));
            }
        }

        // zinxhiri djathtas korsive: ku fillon dhe ku mbaron çdo shufër (këmba në themel, soleta, l0 mbi soletë, maja)
        if (!stag && drawn.Count > 0)
        {
            double xc = laneMax + 2;
            var zs = new List<double>();
            // kthesa 1:6 e ha 0.5–1 cm të shufrës: kuota shkruhet e plotë nga soleta (105, jo 104)
            double Fix(double z) { var st = s.Storeys.LastOrDefault(q => q.Z0 <= z + 1) ?? s.Storeys[0]; double t = st.Z0 + Num.Round(z - st.Z0, 50); return Math.Abs(t - z) <= 12 ? t : z; }
            foreach (var z in drawn.SelectMany(q => new[] { q.Lo, q.Hi }).Select(Fix).OrderBy(z => z))
                if (zs.Count == 0 || z - zs[^1] > 25) zs.Add(z);
            for (int j = 0; j + 1 < zs.Count; j++)
                d.Add(new Dim(new P2(xc, Y(zs[j + 1])), new P2(xc, Y(zs[j])), 0, es, Layers.Dim));
            // vija e hollë nga skaji i shufrës më të djathtë në atë kuotë te zinxhiri
            foreach (var z in zs)
            {
                var near = drawn.Where(q => Math.Abs(q.Lo - z) <= 25 || Math.Abs(q.Hi - z) <= 25).ToList();
                if (near.Count == 0) continue;
                d.L(new P2(near.Max(q => q.X) + 0.8, Y(z)), new P2(xc + 1, Y(z)), Layers.Dim);
            }
            laneMax = xc + 4;
        }

        // forma e shufrës në korsi + flluska dhe "nØd L=" të rrotulluar (lift = sa lart nga fundi i pjesës më të gjatë)
        void LaneBar(RebarSet set, int n, double lx, int nr, double lift, bool right = false)
        {
            var sh = Shape(set);
            if (right && sh.Min(q => q.X) < -0.1) sh = sh.Select(q => new P2(-q.X, q.Y)).ToList();
            var pts = sh.Select(q => new P2(lx + q.X, q.Y)).ToList();
            d.Add(new PLine(pts, false, Layers.Bar));
            int best = 1; double bl = 0;
            for (int m = 1; m < pts.Count; m++) { double l = (pts[m] - pts[m - 1]).Len; if (l > bl) { bl = l; best = m; } }
            var a = pts[best - 1]; var b = pts[best];
            double yl = Math.Min(a.Y, b.Y) + Math.Min(lift, bl * 0.45);
            double xl = lx + 3.6;
            tags.Add(() => d.LaneTag(xl, yl, Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y), nr, 2.0, 3, 2.0, $"{n}Ø{Num.F(set.Dia)} L={Num.Cm(set.BarLength)}"));
        }

        if (stag)
        {
            // korsitë e grupeve: copat e çdo grupi njëra mbi tjetrën; copat që mbivendosen në nën-korsi fqinje;
            // zinxhiri djathtas jep ku fillon dhe ku mbaron çdo copë (mbivendosjet l0 dhe pjesët ndërmjet)
            var all = s.Storeys.SelectMany(t => t.Long).Distinct().Where(x => g.PosOf.ContainsKey(x)).ToList();
            var pcs = all.GroupBy(x => (G: x.Group, P: g.PosOf[x], Z: Math.Round(x.Curve.Min(q => q.Z) / 10)))
                         .Select(q => (G: q.Key.G, Set: q.First(), N: q.Sum(x => x.Count), Pos: q.Key.P,
                                       Lo: q.First().Curve.Min(c => c.Z), Hi: q.First().Curve.Max(c => c.Z)))
                         .OrderBy(q => q.Lo).ThenBy(q => q.Pos).ToList();
            var low = r.Of(s.Storeys.Select(t => t.Col)); double lapMax = all.Max(x => low.Lap((int)x.Dia));
            bool Fits((double Lo, double Hi) a, (double Lo, double Hi) b) => Math.Min(a.Hi, b.Hi) - Math.Max(a.Lo, b.Lo) <= 1.6 * lapMax;
            // copat kat për kat (pa grup, p.sh. kati me ndryshim Ø ose reduktim nga të dy anët) futen në korsinë ○ ose ◐
            // ku takojnë copat e tjera vetëm te mbivendosjet; përndryshe marrin korsi më vete
            var laneOf = pcs.ToDictionary(q => q, q => q.G);
            var gpos = pcs.Where(q => q.G > 0).Select(q => q.G).Distinct().OrderBy(x => x).ToList();
            var used = gpos.ToDictionary(x => x, _ => 0);
            foreach (var q in pcs.Where(q => q.G == 0))
            {
                var ok = gpos.Where(gr => pcs.Where(o => laneOf[o] == gr && !o.Equals(q)).All(o => Fits((q.Lo, q.Hi), (o.Lo, o.Hi))))
                             .OrderBy(gr => used[gr]).ThenBy(gr => gr).ToList();
                if (ok.Count == 0) continue;
                laneOf[q] = ok[0]; used[ok[0]]++;
            }
            var gs = laneOf.Values.Distinct().OrderBy(x => x == 0 ? 9 : x).ToList();
            double lx0 = laneX0;
            foreach (var gr in gs)
            {
                var pieces = pcs.Where(q => laneOf[q] == gr).ToList();
                var subs = new List<List<(double Lo, double Hi)>>();
                var at = new int[pieces.Count];
                for (int pi = 0; pi < pieces.Count; pi++)
                {
                    var pc = pieces[pi];
                    int c = 0;
                    while (c < subs.Count && subs[c].Any(o => pc.Lo < o.Hi - 1 && pc.Hi > o.Lo + 1)) c++;
                    if (c == subs.Count) subs.Add(new());
                    subs[c].Add((pc.Lo, pc.Hi));
                    at[pi] = c;
                }
                // copat që ndodhen krah për krah (jo vetëm te mbivendosja) duan hap më të madh për etiketat
                bool parallel = Enumerable.Range(0, pieces.Count).Any(a => Enumerable.Range(0, pieces.Count)
                    .Any(b => at[a] != at[b] && !Fits((pieces[a].Lo, pieces[a].Hi), (pieces[b].Lo, pieces[b].Hi))));
                double step = parallel ? 6.5 : 3.0;
                for (int pi = 0; pi < pieces.Count; pi++)
                    LaneBar(pieces[pi].Set, pieces[pi].N, lx0 + at[pi] * step, pieces[pi].Pos, low.Lap((int)pieces[pi].Set.Dia) * k + 3, true);
                double xc = lx0 + (subs.Count - 1) * step + 9;
                var zs = new List<double>();
                foreach (var z in pieces.SelectMany(q => new[] { q.Lo, q.Hi }).OrderBy(z => z))
                    if (zs.Count == 0 || z - zs[^1] > 5) zs.Add(z);
                for (int j = 0; j + 1 < zs.Count; j++)
                    d.Add(new Dim(new P2(xc, Y(zs[j + 1])), new P2(xc, Y(zs[j])), 0, es, Layers.Dim));
                // vija e hollë nga skaji i copës te zinxhiri
                for (int pi = 0; pi < pieces.Count; pi++)
                    foreach (var z in new[] { pieces[pi].Lo, pieces[pi].Hi })
                        d.L(new P2(lx0 + at[pi] * step + 0.8, Y(z)), new P2(xc + 1, Y(z)), Layers.Dim);
                if (gr > 0) WallSheet.GroupMark(d, new P2(lx0 + 1.5, Y(s.Top) + 4), 0.9, gr);
                laneMax = Math.Max(laneMax, xc + 5);
                lx0 = xc + 6;
            }
            // legjenda: "KOLONA K1 – grupet e vertikaleve: ○ 5Ø18  ◐ 5Ø18" (shufrat te prerja e katit të parë)
            var st0 = s.Storeys[0];
            var bars0 = Columns.BarsAt(s, st0, Columns.CutZ(st0, r));
            double ly = Y(s.Top) + 9.5, gx = laneX0;
            d.T(new P2(laneX0, ly + 4), 1.8, $"{s.Mark.ToUpperInvariant()} – grupet e vertikaleve", Layers.Text, HA.Left, VA.Middle);
            foreach (var gb in bars0.Where(b => b.Set.Group > 0).GroupBy(b => b.Set.Group).OrderBy(q => q.Key))
            {
                WallSheet.GroupMark(d, new P2(gx + 1, ly), 0.9, gb.Key);
                d.T(new P2(gx + 2.8, ly), 1.8, $"{gb.Count()}Ø{Num.F(gb.First().Dia)}", Layers.Text, HA.Left, VA.Middle);
                gx += 16;
            }
        }

        foreach (var (cst, c, no) in corb) CorbelElev(d, s, g, cst, c, no, corb.Count, alongV, k, es, Y, D);

        // aksi i kolonës: vijë pikë-vijë në gjithë lartësinë (kolona e pjerrët: thyhet te soletat)
        if (!s.Inclined) d.L(new P2(0, Y(s.FoundBot) - 3), new P2(0, Y(s.Top) + 3), Layers.Grid);
        else
        {
            var zk = new List<double> { s.FoundBot - 3 / k };
            zk.AddRange(s.Storeys.Select(t => t.Z0));
            zk.Add(s.Top); zk.Add(s.Top + 3 / k);
            d.Add(new PLine(zk.Select(z => new P2(D(z), Y(z))).ToList(), false, Layers.Grid));
            InclineMarks(d, s, D, Y, Ext, es);
        }

        // shenjat e prerjeve: numri në të dy anët
        cutY = new Dictionary<int, double>();
        foreach (var c in cuts)
        {
            // shenja në katin e mesit të grupit (KATI 3 ÷ KATI 10 → KATI 6): prerjet shpërndahen në gjithë kolonën
            var mid = c.Storeys[(c.Storeys.Count - 1) / 2];
            double yc = Y(mid == c.First ? c.Z : Columns.CutZ(mid, r));
            var (lo0, hi0) = Ext(mid);
            double dc = D(mid == c.First ? c.Z : Columns.CutZ(mid, r));
            var (lo, hi) = (lo0 + dc, hi0 + dc);
            cutY[c.No] = yc;
            // numri djathtas nuk bie mbi një kuotë (kolona e pjerrët afrohet te zinxhiri): shenja shkurtohet
            var dimBoxes = d.Items.OfType<Dim>().Select(q => q.TextBox).ToList();
            double nw = TextMetrics.Width(c.No.ToString(), 2.5, true);
            double mr = new[] { 6.0, 4.5, 3.0, 2.0 }.FirstOrDefault(q => !dimBoxes.Any(b => b.Overlaps(new Box(hi + q + 0.5, yc - 1.25, hi + q + 0.5 + nw, yc + 1.25), 0.2)), 6.0);
            d.L(new P2(hi + 1, yc), new P2(hi + mr, yc), Layers.Title);
            d.L(new P2(lo - 6, yc), new P2(lo - 1, yc), Layers.Title);
            d.L(new P2(lo - 1, yc), new P2(hi + 1, yc), Layers.Thin);
            d.T(new P2(hi + mr + 0.5, yc), 2.5, c.No.ToString(), Layers.Title, HA.Left, VA.Middle, 0, true);
            d.T(new P2(lo - 6.5, yc), 2.5, c.No.ToString(), Layers.Title, HA.Right, VA.Middle, 0, true);
        }

        foreach (var (_, c, no) in corb) cutY[no] = Y(c.Top);

        foreach (var yv in levels) d.L(new P2(xLev, yv), new P2(laneMax + 2, yv), Layers.Level);
        foreach (var t in tags) t();   // etiketat e shufrave pas të gjitha vijave

        d.Declutter();
        var e = d.Extents;
        var where = GridRef.List(g.Members.Select(m => m.Where));
        var lines = TitleBlock.Wrap($"Akset: {where}  ·  {g.Count} copë  ·  {Sections(s)}", Math.Max(e.W, 90), 2.5);
        double ty = e.MaxY + 4;
        foreach (var ln in Enumerable.Reverse(lines)) { d.T(new P2(e.MinX, ty), 2.5, ln, Layers.Text); ty += 2.5 * 1.5; }
        d.ViewTitle(new P2(e.MinX, ty + 4), $"KOLONA {g.Mark}", $"PAMJA SH. 1:{es}", 5);
        return d;
    }

    static string Sections(ColumnStack s) => string.Join(", ", s.Storeys.Select(t => t.Sec.Label).Distinct());

    // ------------------------------------------------------------------ konsolat (EC2 J.3)

    /// <summary>Konsolat e kolonës sipas radhës së kateve; numri i rreshtit 101, 102… (pas prerjeve).</summary>
    static List<(Storey St, Corbel C, int No)> CorbelList(ColumnStack s)
    {
        var res = new List<(Storey, Corbel, int)>();
        int n = 100;
        foreach (var st in s.Storeys) foreach (var c in st.Col.Corbels) res.Add((st, c, ++n));
        return res;
    }

    static string CorbelName(ColumnGroup g, int no, int count) => count > 1 ? $"{g.Mark}-K{no - 100}" : $"{g.Mark}-K";

    static IEnumerable<RebarSet> CorbelSets(Storey st, Corbel c)
    {
        string tag = ColumnDetailer.CorbelTag(st, c);
        return st.Other.Where(x => x.Partition == ColumnDetailer.CorbelPartition && x.Comment.EndsWith(tag));
    }

    /// <summary>
    /// Konsola në pamje (profili): kontura me fundin e pjerrët, laqet (vija e kuqe me krahët poshtë në faqen e largët),
    /// lidhëset, shigjeta FEd me forcat, kuotat ac / lc poshtë dhe ho / hc te skaji, emri "KONSOLA K1-K".
    /// </summary>
    static void CorbelElev(Drawing d, ColumnStack s, ColumnGroup g, Storey st, Corbel c, int no, int count, bool alongV,
                           double k, int es, Func<double, double> Y, Func<double, double> D)
    {
        double sg = alongV ? c.Normal.Y : c.Normal.X;
        if (Math.Abs(sg) < 0.5) return;                  // konsola shihet ballore: vetëm te plani
        var fr = CorbelDesign.FrameOf(st.Sec, c);
        double Hz(P3 l) => alongV ? l.Y : l.X;
        double dd = D(c.Top);
        double xf = sg * fr.Face * k + dd, xt = sg * (fr.Face + c.Length) * k + dd, xa = sg * (fr.Face + c.LoadAt) * k + dd;
        double yT = Y(c.Top), yF = Y(c.Top - c.Depth), yO = Y(c.Top - c.Ho);
        var shape = new[] { new P2(xf, yT), new P2(xt, yT), new P2(xt, yO), new P2(xf, yF) };
        d.Add(new PLine(shape, false, Layers.Concrete));
        foreach (var set in CorbelSets(st, c))
            for (int j = 0; j < Math.Max(set.Count, 1); j++)
            {
                var pts = set.Curve.Select(q => { var l = s.Local(q + set.Offset(j)); return new P2(Hz(l) * k + D(l.Z), Y(l.Z)); }).ToList();
                d.Add(new PLine(pts, false, set.Shape == "lak" ? Layers.Bar : Layers.BarThin));
            }
        // FEd: shigjeta mbi pikën e ngarkesës, forcat djathtas
        d.L(new P2(xa, yT + 6.4), new P2(xa, yT + 1.4), Layers.Text);
        var head = new[] { new P2(xa, yT + 0.15), new P2(xa - 0.55, yT + 1.5), new P2(xa + 0.55, yT + 1.5) };
        d.Add(new Hatch(head, Layers.Text));
        d.Add(new PLine(head, true, Layers.Text));
        double xs = xa + sg * 0.9;
        var ha = sg > 0 ? HA.Left : HA.Right;
        d.T(new P2(xs, yT + 5.6), 1.6, $"FEd = {c.FEd:0} kN", Layers.Text, ha, VA.Middle);
        d.T(new P2(xs, yT + 3.4), 1.6, $"HEd = {c.HEdEff:0} kN{(c.HEdDefault ? " (0.2FEd)" : "")}", Layers.Text, ha, VA.Middle);
        // kuotat: ac dhe lc poshtë konsolës; ho dhe hc te skaji
        double x0 = Math.Min(xf, xt), x1 = Math.Max(xf, xt);
        d.Add(new Dim(new P2(Math.Min(xf, xa), yF), new P2(Math.Max(xf, xa), yF), -3, es, Layers.Dim));
        d.Add(new Dim(new P2(x0, yF), new P2(x1, yF), -7, es, Layers.Dim));
        d.Add(new Dim(new P2(xt, yT), new P2(xt, yO), sg * 2.5, es, Layers.Dim));
        d.Add(new Dim(new P2(xt, yT), new P2(xt, yF), sg * 6.5, es, Layers.Dim));
        // emri djathtas skajit (jashtë kuotave), në mes të lartësisë: larg shenjave të prerjeve
        d.T(new P2(xt + sg * 9, (yT + yF) / 2), 2.0, $"KONSOLA {CorbelName(g, no, count)}", Layers.Text, ha, VA.Middle, 0, true);
    }

    /// <summary>
    /// Plani i konsolës SH. 1:20 (rresht në shtyllën e prerjeve): kolona + konsola, shufrat e kolonës, laqet e kuqe
    /// (pikë te krahët që kthehen poshtë), lidhësja e sipërme, pllaka e mbështetjes dhe pika e FEd, kuotat dhe legjenda.
    /// </summary>
    static (Drawing D, double Cy) CorbelPlan(ColumnGroup g, Storey st, Corbel c, int no, int count, Urim r, int scale, double cover)
    {
        var s = g.Rep; var sec = st.Sec;
        double k = 1.0 / scale;
        var fr = CorbelDesign.FrameOf(sec, c);
        var d = new Drawing($"konsola{no}");
        double bc = c.Width > 0 ? c.Width : fr.ColWidth;
        double t0 = fr.Tc - bc / 2, t1 = fr.Tc + bc / 2;
        P2 A(double u, double t) => fr.At(u, t) * k;
        var corner = new[] { A(fr.Face, t0), A(fr.Face + c.Length, t0), A(fr.Face + c.Length, t1), A(fr.Face, t1) };
        // kontura e bashkuar: konsola futet në brinjën e faqes së kolonës (kur faqja është brinjë e drejtë)
        var outline = sec.Outline.Select(q => q * k).ToList();
        var union = new List<P2>();
        bool merged = false;
        for (int i = 0; i < outline.Count; i++)
        {
            var a = outline[i]; var b = outline[(i + 1) % outline.Count];
            union.Add(a);
            if (merged || Math.Abs(a.Dot(fr.N) / k - fr.Face) > 1 || Math.Abs(b.Dot(fr.N) / k - fr.Face) > 1) continue;
            double ta = a.Dot(fr.T) / k, tb = b.Dot(fr.T) / k;
            if (Math.Min(ta, tb) > t0 + 1 || Math.Max(ta, tb) < t1 - 1) continue;
            union.AddRange(tb > ta ? corner : Enumerable.Reverse(corner));
            merged = true;
        }
        d.Add(new Hatch(merged ? union : outline, Layers.ConcreteFill));
        if (!merged) d.Add(new Hatch(corner, Layers.ConcreteFill));
        d.Add(new PLine(merged ? union : outline, true, Layers.Concrete));
        if (!merged) d.Add(new PLine(corner, false, Layers.Concrete));
        var sb = Geo.BoundsOf(merged ? union : outline.Concat(corner).ToList());
        // aksi i kolonës
        d.L(new P2(-sec.MaxDim / 2 * k - 2, 0), new P2(sec.MaxDim / 2 * k + 2, 0), Layers.Grid);
        d.L(new P2(0, -sec.MaxDim / 2 * k - 2), new P2(0, sec.MaxDim / 2 * k + 2), Layers.Grid);
        // pllaka e mbështetjes (vijë e fshehur) dhe pika e ngarkesës
        double pa = c.PlateL, pb = c.PlateWidth > 0 ? c.PlateWidth : bc;
        var plate = new[] { A(fr.Face + c.LoadAt - pa / 2, fr.Tc - pb / 2 + 5), A(fr.Face + c.LoadAt + pa / 2, fr.Tc - pb / 2 + 5),
                            A(fr.Face + c.LoadAt + pa / 2, fr.Tc + pb / 2 - 5), A(fr.Face + c.LoadAt - pa / 2, fr.Tc + pb / 2 - 5) };
        d.Add(new PLine(plate, true, Layers.Hidden));
        // shufrat e kolonës
        double zt = c.Top - 100;
        foreach (var b in Columns.BarsAt(s, st, zt))
            d.Add(new Circle(new P2(b.At.X * k, b.At.Y * k), Math.Max(0.5, b.Dia / 2 * k), Layers.BarDot, true));
        // hekuri i konsolës: laqet (të gjithë), lidhësja horizontale më e lartë, lidhëset vertikale si vija
        var sets = CorbelSets(st, c).ToList();
        foreach (var set in sets.Where(x => x.Shape == "lak"))
        {
            var loc = set.Curve.Select(q => s.Local(q)).ToList();
            d.Add(new PLine(loc.Select(q => new P2(q.X * k, q.Y * k)).ToList(), false, Layers.Bar));
            if (loc.Count > 4)
                foreach (var q in new[] { loc[0], loc[^1] }) d.Add(new Circle(new P2(q.X * k, q.Y * k), Math.Max(0.45, set.Dia / 2 * k), Layers.Bar, true));
        }
        var links = sets.Where(x => x.Role == BarRole.Stirrup).ToList();
        var top = links.OrderByDescending(x => x.Curve.Max(q => q.Z) + x.Dist.Z).FirstOrDefault();
        foreach (var set in links)
        {
            var loc = set.Curve.Select(q => s.Local(q)).Select(q => new P2(q.X * k, q.Y * k)).ToList();
            var bx = Geo.BoundsOf(loc);
            if (Math.Min(bx.W, bx.H) < 0.05) d.L(new P2(bx.MinX, bx.MinY), new P2(bx.MaxX, bx.MaxY), Layers.Stirrup);
            else if (ReferenceEquals(set, top)) d.Add(new PLine(loc, true, Layers.Stirrup));
        }
        // kuotat: kolona + dalja (anash t0), ac (anash t1), bc te skaji
        double tl = Math.Min(t0, sec.Outline.Min(q => q.Dot(fr.T))), th = Math.Max(t1, sec.Outline.Max(q => q.Dot(fr.T)));
        d.Add(new Dim(A(fr.Back, tl), A(fr.Face, tl), -5, scale, Layers.Dim));
        d.Add(new Dim(A(fr.Face, tl), A(fr.Face + c.Length, tl), -5, scale, Layers.Dim));
        d.Add(new Dim(A(fr.Face, th), A(fr.Face + c.LoadAt, th), 5, scale, Layers.Dim));
        d.Add(new Dim(A(fr.Face + c.Length, t0), A(fr.Face + c.Length, t1), -5, scale, Layers.Dim));
        var pl = A(fr.Face + c.LoadAt, fr.Tc);
        d.L(pl + new P2(-0.8, -0.8), pl + new P2(0.8, 0.8), Layers.Text);
        d.L(pl + new P2(-0.8, 0.8), pl + new P2(0.8, -0.8), Layers.Text);

        // legjenda
        double lx = d.Extents.MaxX + 4, ly = sb.MaxY;
        foreach (var grp in sets.Where(x => g.PosOf.ContainsKey(x)).GroupBy(x => g.PosOf[x]).OrderBy(q => q.Key))
        {
            var f = grp.First();
            int n = grp.Sum(x => Math.Max(x.Count, 1));
            string txt = f.Shape == "lak" ? $"{n} lak Ø{Num.F(f.Dia)}"
                : $"{n} StØ{Num.F(f.Dia)}{(f.Spacing > 0 ? "/" + Num.F(f.Spacing / 10, "0.#") : "")} {(Math.Min(Geo.BoundsOf(f.Curve.Select(q => { var l = s.Local(q); return new P2(l.X, l.Y); }).ToList()).W, Geo.BoundsOf(f.Curve.Select(q => { var l = s.Local(q); return new P2(l.X, l.Y); }).ToList()).H) < 1 ? "vertikale" : "horizontale")}";
            d.Bubble(new P2(lx + 2, ly - 2), grp.Key);
            d.T(new P2(lx + 5.5, ly - 2), 2.2, txt, Layers.Text, HA.Left, VA.Middle);
            ly -= 6;
        }
        if (sets.Any(x => x.Shape == "lak" && x.Curve.Count > 4))
        {
            d.T(new P2(lx, ly - 1.5), 1.6, "• krahët e laqeve kthehen poshtë", Layers.Text, HA.Left, VA.Middle);
            d.T(new P2(lx, ly - 3.8), 1.6, "  në faqen e largët të kolonës", Layers.Text, HA.Left, VA.Middle);
            ly -= 6;
        }
        d.T(new P2(lx, ly - 1.5), 1.6, $"× FEd = {c.FEd:0} kN, HEd = {c.HEdEff:0} kN", Layers.Text, HA.Left, VA.Middle);
        d.T(new P2(lx, ly - 3.8), 1.6, $"pllaka {Num.Cm(pa)}x{Num.Cm(pb)} cm (vijë e fshehur)", Layers.Text, HA.Left, VA.Middle);

        var ext = d.Extents;
        double ty = Math.Max(ext.MaxY, sb.MaxY + 4);
        d.T(new P2(sb.MinX, ty + 1.5), 2.0,
            $"{st.BaseName}  ·  maja {Num.Level(c.Top)}  ·  {Num.Cm(bc)}x{Num.Cm(c.Depth)}/{Num.Cm(c.Ho)}, lc = {Num.Cm(c.Length)}", Layers.Text);
        d.ViewTitle(new P2(sb.MinX, ty + 6.5), $"KONSOLA {CorbelName(g, no, count)} – PLANI", $"SH. 1:{scale}", 3.0);
        d.Declutter();
        var fe = d.Extents;
        return (d.Moved(new P2(-fe.MinX, 0)), sb.Center.Y);
    }

    /// <summary>
    /// Kolona e pjerrët: për çdo pjesë me të njëjtën pjerrësi, harku "θ = 10.0°" ndaj vertikales te baza e pjesës
    /// dhe kuota horizontale e zhvendosjes së boshtit në majë të saj.
    /// </summary>
    static void InclineMarks(Drawing d, ColumnStack s, Func<double, double> D, Func<double, double> Y,
                             Func<Storey, (double Lo, double Hi)> Ext, int es)
    {
        int i = 0;
        while (i < s.Storeys.Count)
        {
            var st = s.Storeys[i];
            if (!st.Inclined) { i++; continue; }
            var rate = st.Lean / st.Height;
            int j = i;
            while (j + 1 < s.Storeys.Count && s.Storeys[j + 1].Inclined && (s.Storeys[j + 1].Lean / s.Storeys[j + 1].Height - rate).Len < 1e-6) j++;
            double za = st.Z0, zb = s.Storeys[j].Z1;
            var a = new P2(D(za), Y(za)); var b = new P2(D(zb), Y(zb));
            double hgt = b.Y - a.Y;
            bool right = b.X >= a.X;
            // vertikalja e referencës te faqja në anën larg pjerrësisë (jashtë betonit), harku nga faqja te vertikalja
            var (lo, hi) = Ext(st);
            double fx = right ? lo : hi;
            var f0 = new P2(fx + a.X, a.Y); var f1 = new P2(fx + b.X, b.Y);
            var up = new P2(0, 1); var ax = (f1 - f0).Unit;
            double rad = Math.Min(16, hgt * 0.35);
            d.L(f0, f0 + up * (rad + 3), Layers.Thin);
            double a0 = Math.Atan2(ax.Y, ax.X), a1 = Math.PI / 2;
            int n = 12;
            var arc = Enumerable.Range(0, n + 1).Select(q => { double t = a0 + (a1 - a0) * q / n; return f0 + new P2(Math.Cos(t), Math.Sin(t)) * rad; }).ToList();
            d.Add(new PLine(arc, false, Layers.Dim));
            d.T(f0 + new P2(right ? -0.8 : 0.8, rad), 1.8, $"θ = {Num.F(st.ThetaDeg, "0.0")}°", Layers.Text,
                right ? HA.Right : HA.Left, VA.Middle);
            // zhvendosja horizontale e boshtit në majë të pjesës së pjerrët
            if (Math.Abs(b.X - a.X) > 0.5)
            {
                double yd = b.Y + 3;
                d.L(new P2(a.X, b.Y - 2), new P2(a.X, yd + 1), Layers.Thin);
                d.Add(new Dim(new P2(Math.Min(a.X, b.X), yd), new P2(Math.Max(a.X, b.X), yd), 0, es, Layers.Dim));
            }
            i = j + 1;
        }
    }

    /// <summary>Zhvendosjet e vogla (kthesa) zmadhohen që të duken në 1:50 / 1:75.</summary>
    static double Wx(double w, double k) => Math.Abs(w) < 1 ? 0 : Math.Sign(w) * Math.Max(1.2, Math.Abs(w) * k);

    /// <summary>Vija e ndërprerjes (zigzag) në skajin e një shiriti betoni.</summary>
    internal static void Break(Drawing d, P2 a, P2 b)
    {
        var m = (a + b) / 2; double h = Math.Abs(b.Y - a.Y);
        if (h < 2) { d.L(a, b, Layers.Thin); return; }
        d.Add(new PLine(new[] { a, new P2(a.X, m.Y - 0.8), new P2(a.X - 0.8, m.Y - 0.3), new P2(a.X + 0.8, m.Y + 0.3), new P2(a.X, m.Y + 0.8), b }, false, Layers.Thin));
    }

    // ------------------------------------------------------------------ shënimet

    static List<string> Notes(VkProject p, ColumnGroup g, Urim r)
    {
        var i = p.Info;
        var st0 = g.Rep.Storeys;
        int dMain = (int)st0.SelectMany(t => t.Long).Select(x => x.Dia).DefaultIfEmpty(20).Max();
        int dst = (int)st0.SelectMany(t => t.Stirrups).Select(x => x.Dia).DefaultIfEmpty(r.StirrupDia).Max();
        var n = new List<string>
        {
            $"Betoni {ConcreteClass.Text(i, st0.Select(t => (t.BaseName, t.Col)))}; çeliku {i.Steel}. EN 1992-1-1 (EC2) dhe EN 1998-1 (EC8), klasa {r.Class}.",
            $"Shtresa mbrojtëse e kolonave c = {Num.F(i.CoverColumn / 10)} cm.",
            $"Mbivendosja mbi soletë l0 = {Num.F(r.Of(st0.Select(t => t.Col)).Lap(dMain) / 10)} cm për Ø{dMain} (EC2 8.7.3, α6 = {Num.F(r.LapAlpha6)}), kthesa 1:{Num.F(r.CrankSlope)} brenda nyjes.",
            "Stafat të mbyllura, grep 135° me krah 10Ø (EC8 5.6.1); lidhja e dy shufrave përballë me stafë C; grepat alternohen në qoshe nga stafa në stafë; çdo shufër gjatësore në qoshe stafe ose në hark.",
            "Zonat kritike lcr (EC8) sipas pamjes; stafat vazhdojnë edhe brenda nyjes.",
            g.Rep.OnTransferBeam
                ? "Kati i parë ankorohet me këmbë në traun transferues, mbi armaturën e poshtme të traut; në katin e fundit shufrat kthehen në soletë (EC2 8.4.4)."
                : "Kati i parë ankorohet në themel me këmbë; në katin e fundit shufrat kthehen në soletë (EC2 8.4.4).",
        };
        foreach (var t in g.Members.Where(m => m.Turn != 0).GroupBy(m => m.Turn).OrderBy(x => x.Key))
        {
            var at = t.Select(m => m.Where).Distinct().ToList();
            n.Add($"{g.Mark} te {string.Join(", ", at.Take(8))}{(at.Count > 8 ? $" (+{at.Count - 8})" : "")}: e njëjta kolonë, e kthyer {(t.Key == 2 ? "180°" : t.Key == 1 ? "90° sipas akrepave" : "90° kundër akrepave")} në plan; këmbët e shufrave kthehen bashkë me të.");
        }
        if (st0.Any(t => t.Stirrups.Any(x => x.IsSpiral)))
            n.Add($"Spiralja e vazhdueshme nga rrotulla me hapin e zonave; në fund dhe në krye të çdo kati {Num.F(r.SpiralEndTurns)} spira të sheshta; " +
                  "vazhdimi i spirales me mbivendosje 1 spirë dhe grepa 135° (EC8 5.4.3.2.2(8): αs = 1 − s/2D0).");
        if (st0.Any(t => t.Stirrups.Any(x => x.Shape == "rreth")))
            n.Add($"Stafat rrethore mbivendosen {Num.Cm(SectionDesign.CircleLap(dst))} cm (≥ 25Ø, ≥ 15 cm – praktikë) dhe mbyllen me grepa 135°; mbivendosjet alternohen.");
        if (st0.Any(t => t.Long.Any(x => x.Comment.Contains("ankera"))))
            n.Add("Te ndryshimi i prerjes > 7.5 cm shufrat poshtë mbyllen në nyje; kati sipër fillon me ankera l0 poshtë + l0 sipër soletës.");
        if (g.Rep.Inclined && st0.FirstOrDefault(t => t.Inclined) is { } ti)
            n.Add($"Kolona e pjerrët θ = {Num.F(ti.ThetaDeg, "0.0")}° ({string.Join(", ", st0.Where(t => t.Inclined).Select(t => t.BaseName))}): shufrat sipas boshtit, " +
                  "kthehen te soleta ku ndryshon pjerrësia; stafat horizontale me hap vertikal s·cosθ.");
        if (st0.Any(t => t.Col.Corbels.Count > 0))
            n.Add($"Konsola {g.Mark}-K (EC2 J.3): lidhja kryesore me laqe horizontale nën mbulesën e sipërme, të ankoruara në faqen e largët " +
                  "të kolonës; lidhëse të mbyllura; pllaka e mbështetjes mbi pjesën e drejtë të lakut.");
        if (st0.Any(t => t.Capital is not null))
            n.Add("Kapiteli/pllaka e trashësimit betonohen bashkë me soletën; stafat e kolonës vazhdojnë deri në soletë.");
        n.Add($"Shufrat priten nga shufra {Num.F(r.StockLength / 1000)} m sipas planit të prerjes (≤ {Num.F(r.MaxBarLength / 1000)} m).");
        n.Add("Përmasat në cm, kuotat në m.");
        foreach (var st in st0)
        {
            if (st.Col.Req is not { AsLong: > 0 } q) continue;
            double asv = st.Long.Where(x => !x.Comment.Contains("ankera")).Sum(x => x.Count * Urim.Area(x.Dia));
            n.Add($"MIDAS {st.BaseName}: As,nev = {q.AsLong:0} mm², As,vend = {asv:0} mm² – {(asv >= q.AsLong - 1 ? "OK" : "NUK MJAFTON")}.");
        }
        return n;
    }
}
