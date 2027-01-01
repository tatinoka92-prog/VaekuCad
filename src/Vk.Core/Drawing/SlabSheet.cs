using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët e armimit të soletave (K-S) dhe të radierit (K-TH), si Urimi:
/// - baza është plani i strukturave K-SP (mbushjet, konturet, trarët e fshehur, akset me kutitë dhe kuotat e jashtme), me
///   të njëjtën kornizë akse–kuota si planet K-SP, që fletët bien saktë njëra mbi tjetrën;
/// - një pamje për çdo shtresë (rrjeta e poshtme / e sipërme) dhe drejtim (X / Y), në 1:100; dy pamje (X sipër, Y poshtë)
///   në një fletë kur nxënë, me të njëjtin X;
/// - për çdo pozicion: shufra përfaqësuese e kuqe e trashë (me këmbët e palosura), vija e shpërndarjes nga shufra e parë
///   te e fundit dhe etiketa "③ 23Ø8/20 L=560"; pozicionet fqinje në të njëjtin rresht zhvendosen një hap, që të duket
///   mbivendosja;
/// - kolona djathtas, nga poshtë lart: ÇELËSI I KUOTAVE, LEGJENDA, TABELA PËRMBLEDHËSE dhe TABELA E HEKURIT (Urimi:
///   tabelat sipër legjendës, se poshtë zmadhojnë fletën); tabela ndahet në kolona kur është e lartë.
/// </summary>
public static class SlabSheet
{
    const double Gap = 8, TH = 1.8, BR = 1.5;

    /// <param name="Add">Plani i shtesave të poshtme të radierit: të dy drejtimet bashkë, pa rrjetën.</param>
    /// <param name="Split">Shtesat e këtij kati janë në fletën e tyre: rrjeta vetëm e përmend.</param>
    sealed record ViewSpec(SlabFloorDesign D, SlabLayer Layer, bool DirX, List<SlabSet> Sets, bool Add = false, bool Split = false, bool Both = false);

    /// <summary>Shtesat e radierit dalin në fletë më vete (Urimi: "K-TH me shtesat në fletë të veçantë") kur janë mjaft.</summary>
    public static bool OwnExtras(SlabFloorDesign fd, Urim r) => fd.Raft && r.RaftExtraSheetMin > 0 && fd.Sets.Count(IsRaftExtra) >= r.RaftExtraSheetMin;
    static bool IsRaftExtra(SlabSet s) => s.Role == SlabSet.Extra && s.Layer == SlabLayer.Bottom;

    /// <summary>
    /// Vendosja e përbashkët e kateve: formati, shkalla, sa pamje për fletë, gjerësia e kolonës djathtas dhe zona e planit.
    /// Dritarja e soletave e ruan nga ndërtimi i plotë, që fleta e një kati (kur ndryshohet live) të dalë njësoj pa i
    /// ndërtuar të gjitha.
    /// </summary>
    public sealed record Common(SheetFormat F, int Scale, Arr N, double SideW, Box U, double Down, PlanSheet.Frame Frame, bool Below = false, bool Under = false)
    {
        /// <summary>Vendosja e fletës së shtesave të radierit; null kur shtesat janë te rrjeta.</summary>
        public Common? Extras { get; init; }
    }

    /// <summary>Pamjet në një fletë: <paramref name="Cols"/> krah njëra-tjetrës, <paramref name="Rows"/> njëra nën tjetrën.</summary>
    public sealed record Arr(int Cols, int Rows) { public int N => Cols * Rows; }

    public static List<Sheet> All(VkProject p, Urim r, Func<bool, string> nextCode, List<string> log, List<SlabFloorDesign>? designs = null, SheetOptions? opt = null,
                                  IDictionary<string, Common>? commons = null)
    {
        r = r.For(p.Info);
        designs ??= SlabDesign.Run(p, r, log);
        var res = new List<Sheet>();
        if (designs.Count == 0) return res;
        foreach (var fd in designs) Number(fd, OwnExtras(fd, r));
        designs = designs.Select(fd => fd.Cropped()).ToList();
        opt ??= SheetOptions.Auto;
        // katet me të njëjtën zgjedhje me dorë vendosen bashkë (planet në të njëjtin vend, i njëjti format); zakonisht të gjitha
        // kati shumë më i vogël se të tjerët (kulla e shkallës, tarraca mbi ashensor) del më vete, me akset e tij: fletë e vogël, jo bosh
        double Size(SlabFloorDesign fd) { var b = PlanSheet.FloorBox(fd.Fl); return b.W * b.H; }
        // çdo kullë me kornizën, akset dhe katet e veta
        var big = designs.GroupBy(fd => fd.Fl.Tower).ToDictionary(g => g.Key, g => g.Max(Size));
        bool Small(SlabFloorDesign fd) => fd.Patch || Size(fd) < 0.45 * big[fd.Fl.Tower];
        foreach (var g in designs.GroupBy(fd => (Pick: opt.For(fd.Raft ? "K-TH" : "K-S", Owner(fd)), Own: Small(fd) ? Owner(fd) : "", fd.Fl.Tower)).OrderBy(g => designs.IndexOf(g.First())))
        {
            var fds = g.ToList(); bool crop = g.Key.Own.Length > 0; var ps = p.Scope(g.Key.Tower);
            var made = Layout(ps, r, fds, g.Key.Pick, out var cm, crop: crop);
            var split = fds.Where(fd => OwnExtras(fd, r)).ToList();
            if (split.Count > 0)
            {
                // plani i shtesave në të njëjtin vend dhe format si rrjetat; kur tabelat nuk nxënë ashtu, vendosja e vet
                Common? ec = null; List<(Sheet S, bool Raft)>? ex = null;
                if (cm is { N.N: 1 }) { ex = Layout(ps, r, split, g.Key.Pick, out ec, cm, crop, add: true); if (ec is null) ex = null; }
                if (ex is null)
                {
                    ex = Layout(ps, r, split, g.Key.Pick, out ec, crop: crop, add: true);
                    // gjithë fletët e grupit lënë poshtë planit dhe djathtas vendin që u duhet shtesave: planet mbeten ekzakt njëri mbi tjetrin
                    if (cm is { N.N: 1, Below: false } && ec is { N.N: 1, Below: false } && ec.F == cm.F && ec.Scale == cm.Scale)
                    {
                        var again = Layout(ps, r, fds, g.Key.Pick with { Format = cm.F }, out var c2, crop: crop, least: ec);
                        if (c2 is { N.N: 1 } && again.Count == made.Count && Layout(ps, r, split, g.Key.Pick, out var e2, c2, crop, add: true) is var ex2 && e2 is not null) (made, cm, ex, ec) = (again, c2, ex2, e2);
                    }
                }
                made.InsertRange(made.FindLastIndex(x => x.Raft) + 1, ex);      // pas rrjetave të radierit
                if (cm is not null) cm = cm with { Extras = ec };
            }
            if (cm is not null && commons is not null) foreach (var fd in fds) commons[Owner(fd)] = cm;
            Tuck(made);
            foreach (var (s, raft) in made) s.Code = nextCode(raft);
            See(made.Select(x => x.S).ToList());
            foreach (var (s, _) in made)
            {
                opt.Apply(s, p, r);
                foreach (var w in s.Warnings) log.Add($"{s.Code}: {w}");
                res.Add(s);
            }
        }
        return res;
    }

    /// <summary>
    /// Detaji që doli vetëm në një fletë (s'nxuri te planet e veta) kalon te vendi bosh i një flete tjetër të po atij kati: më parë te shtresa e vet
    /// (shtesat nën kolonat: rrjeta e poshtme; kokat: rrjeta e sipërme). Fleta nuk zmadhohet dhe asgjë nuk lëviz; te shtesat shkruhet ku është detaji.
    /// </summary>
    static void Tuck(List<(Sheet S, bool Raft)> made)
    {
        foreach (var (lone, raft) in made.Where(x => x.S.Lone is not null).ToList())
        {
            var det = lone.Lone!; var e = det.Extents; bool low = lone.Title.Contains(ExtraDetailName);
            foreach (var h in made.Select(x => x.S).Where(s => s.Lone is null && s.Owners.Intersect(lone.Owners).Any()).OrderBy(s => s.Title.Contains(low ? "E POSHTME" : "E SIPËRME") ? 0 : 1).ToList())
            {
                var a = h.Format.Area; var map = new FreeMap(h.Content, a, Gap); foreach (var b in h.Content.BlockBoxes().Values) map.Occupy(b);
                if (!map.Find(e.W, e.H, a, out var at)) continue;
                h.Content.Add(det, new P2(at.X - e.MinX, at.Y - e.MinY)); made.RemoveAll(x => x.S == lone);
                if (low) foreach (var (x, _) in made) if (x != h && x.Title.Contains(ExtrasName) && x.Owners.Intersect(lone.Owners).Any() && x.Notes.Append(DetailNote).ToList() is var n && TitleBlock.NotesFit(x.Format, n)) x.Notes.Add(DetailNote);
                break;
            }
        }
    }
    const string ExtraDetailName = "DETAJI I SHTESAVE", DetailMark = "«detaji»", DetailNote = $"Detaji i shtesave nën kolonat: fleta {DetailMark}.";

    /// <summary>Te shënimet e rrjetës vihet numri i fletës ku janë shtesat e të njëjtit radier.</summary>
    const string SeeMark = "«shtesat»";
    static void See(List<Sheet> sheets)
    {
        foreach (var s in sheets)
            for (int i = 0; i < s.Notes.Count; i++)
                if (s.Notes[i].Contains(SeeMark))
                    s.Notes[i] = s.Notes[i].Replace(SeeMark, string.Join(", ", sheets.Where(x => x.Title.Contains(ExtrasName) && x.Owners.Intersect(s.Owners).Any()).Select(x => x.Code)));
                else if (s.Notes[i].Contains(DetailMark))
                    s.Notes[i] = s.Notes[i].Replace(DetailMark, string.Join(", ", sheets.Where(x => x.Owners.Intersect(s.Owners).Any() && x.Content.Items.OfType<Text>().Any(t => t.S.StartsWith("DETAJ – SHTESAT"))).Select(x => x.Code)));
    }

    /// <summary>
    /// Fletët e një kati me vendosjen e përbashkët të ruajtur (dritarja live); null kur tabela e re nuk nxë më aty dhe duhet
    /// ndërtimi i plotë.
    /// </summary>
    public static List<Sheet>? One(VkProject p, Urim r, SlabFloorDesign fd, Common cm, SheetOptions opt, Func<bool, string> nextCode)
    {
        r = r.For(p.Info); p = p.Scope(fd.Fl.Tower); fd = fd.Cropped();
        bool split = OwnExtras(fd, r);
        if (split != cm.Extras is not null) return null;      // shtesat hynë ose dolën nga fleta e tyre: ndërtimi i plotë
        Number(fd, split);
        var pk = opt.For(fd.Raft ? "K-TH" : "K-S", Owner(fd));
        var made = Layout(p, r, new List<SlabFloorDesign> { fd }, pk, out var got, cm);
        if (got is null) return null;
        if (split)
        {
            made.AddRange(Layout(p, r, new List<SlabFloorDesign> { fd }, pk, out got, cm.Extras, add: true));
            if (got is null) return null;
        }
        Tuck(made);
        foreach (var (s, raft) in made) s.Code = nextCode(raft);
        See(made.Select(x => x.S).ToList());
        foreach (var (s, _) in made) opt.Apply(s, p, r);
        return made.Select(x => x.S).ToList();
    }

    // ======================================================================================================
    // numrat e pozicioneve
    // ======================================================================================================

    /// <summary>Emri i katit në listat dhe zgjedhjet me dorë: "RADIERI", "KATI 1" ose "KATI 1 ÷ KATI 5" (kat tip).</summary>
    public static string Owner(SlabFloorDesign fd) => Owner(fd.Fl);
    public static string Owner(PlanSheet.Floor fl) => fl.Lowest && fl.Slabs.Any(s => s.Kind == SlabKind.Raft) ? Edit.Components.RaftOwner : FloorName(fl);
    public static string FloorName(PlanSheet.Floor fl) =>
        fl.Levels.Count == 0 ? Num.Level(fl.Z) : fl.Typical ? $"{fl.Levels[0].Name} ÷ {fl.Levels[^1].Name}" : fl.Levels[0].Name;

    static int RoleOrder(SlabSet s) => s.Role switch { SlabSet.Mesh => 0, SlabSet.Extra => 1, SlabSet.Band => 2, SlabSet.Integrity => 3, SlabSet.Drop => 4, _ => 5 };

    static P2 Mid(SlabSet s) { var b = s.Bars[s.Count / 2]; return (b.S + b.E) / 2; }

    /// <summary>
    /// Numrat për çdo kat dhe shtresë: X para Y, rrjeta para shtesave dhe hapjeve, nga lart-majtas; shufrat e njëjta (Ø,
    /// forma, L) marrin të njëjtin numër. Kur shtesat e radierit kanë fletën e tyre, numrat e tyre vijnë pas të dyja rrjetave.
    /// </summary>
    public static void Number(SlabFloorDesign fd, bool split = false)
    {
        foreach (var layer in new[] { SlabLayer.Bottom, SlabLayer.Top })
        {
            var sets = fd.Sets.Where(s => s.Layer == layer).OrderBy(s => split && IsRaftExtra(s) ? 1 : 0).ThenBy(s => s.DirX ? 0 : 1).ThenBy(RoleOrder)
                              .ThenByDescending(s => Math.Round(Mid(s).Y / 500)).ThenBy(s => Mid(s).X).ToList();
            var byKey = new Dictionary<string, int>();
            int nr = 0;
            foreach (var s in sets)
            {
                if (byKey.TryGetValue(s.Key, out int n)) { s.Nr = n; continue; }
                byKey[s.Key] = s.Nr = ++nr;
            }
        }
        // kalorësit e radierit: numri pas pozicioneve të shtresës së sipërme (i mbajnë ato)
        if (fd.Chair is { } ch) ch.Nr = fd.Sets.Where(s => s.Layer == SlabLayer.Top).Select(s => s.Nr).DefaultIfEmpty(0).Max() + 1;
        // kunjat kundër shpimit: SH1, SH2… për çdo lloj (shina, kunja, Ø, h)
        var zk = new Dictionary<string, int>();
        foreach (var z in fd.Punch.Where(z => z.Need && z.Studs > 0).OrderByDescending(z => z.Col.C.Y).ThenBy(z => z.Col.C.X))
            z.Nr = zk.TryGetValue(z.Key, out int k) ? k : zk[z.Key] = zk.Count + 1;
    }

    static bool Studs(ViewSpec v) => v.Layer == SlabLayer.Top && v.DirX && v.D.Punch.Any(z => z.Need && z.Studs > 0);

    /// <summary>Shtresa ku hekuri tërheq te shpimi: e sipërmja te soletat, e poshtmja te radieri (soletë e përmbysur).</summary>
    static SlabLayer PunchLayer(SlabFloorDesign fd) => fd.Raft ? SlabLayer.Bottom : SlabLayer.Top;

    /// <summary>Shinat me kunja në plan: vija nga faqja e kolonës, kunjat (rrathë të mbushur) dhe etiketa SHn.</summary>
    static void PunchPlan(Drawing d, ViewSpec v, int sc)
    {
        double k = 1.0 / sc;
        foreach (var z in v.D.Punch.Where(z => z.Need && z.Studs > 0))
        {
            double far = 0;
            foreach (var (a, dir) in z.Rails)
            {
                double end = z.S0 + (z.N - 1) * z.Sr;
                far = Math.Max(far, end);
                d.L(a * k, (a + dir * (end + 40)) * k, Layers.BarThin);
                for (int i = 0; i < z.N; i++) d.Add(new Circle((a + dir * (z.S0 + i * z.Sr)) * k, 0.45, Layers.Bar, true));
            }
            // etiketa në një nga qoshet jashtë kunjave, jo në hapje ose mbi kolonë tjetër
            var cb = Geo.BoundsOf(z.Area.Count > 0 ? z.Area : z.Col.Poly);
            double o = far + 150;
            var holes = v.D.Fl.Slabs.SelectMany(sl => sl.Holes).ToList();
            var tag = new[] { (new P2(cb.MaxX + o, cb.MaxY + o), HA.Left, VA.Bottom), (new P2(cb.MinX - o, cb.MaxY + o), HA.Right, VA.Bottom),
                              (new P2(cb.MaxX + o, cb.MinY - o), HA.Left, VA.Top), (new P2(cb.MinX - o, cb.MinY - o), HA.Right, VA.Top) }
                .FirstOrDefault(c => !holes.Any(h => Geo.Inside(h, c.Item1) || Geo.DistToPoly(h, c.Item1) < 500)
                                     && !v.D.Fl.Cuts.Any(q => Geo.DistToPoly(q.Poly, c.Item1) < 400),
                                (new P2(cb.MaxX + o, cb.MaxY + o), HA.Left, VA.Bottom));
            d.Add(new Text(tag.Item1 * k, 1.8, $"SH{z.Nr}", Layers.Bar, tag.Item2, tag.Item3, 0, true));
        }
    }

    /// <summary>Tabela e kontrollit të shpimit: kolonat e njëjta (marka, lloji) në një rresht me vlerën më të madhe.</summary>
    /// <param name="maxH">Lartësia e lirë: tabela ndahet në deri 3 pjesë krah për krah; null kur nuk nxë as ashtu.</param>
    static Drawing? PunchTable(IReadOnlyList<ViewSpec> g, double maxH = double.MaxValue)
    {
        if (!g.Any(Studs) && !g.Any(v => v.Layer == PunchLayer(v.D) && v.DirX && !v.Split && v.D.Punch.Count > 0)) return null;
        var fd = g[0].D;
        if (fd.Punch.Count == 0) return null;
        var rows = new List<string[]>();
        // me kokë (kapitel/pllakë): kolona "Kontrolli" tregon seksionin (jashtë kapitelit/pllakës, brenda pllakës)
        bool sect = fd.Punch.Any(z => z.Sect.Length > 0);
        string Head(PunchZone z) => z.Col.Head is { Tag.Length: > 0 } h ? $" {h.Tag}" : "";
        // fundet dhe qoshet e mureve që kalojnë: një rresht për tipin, me më të ngarkuarën
        const string Rest = "\uffff";
        foreach (var gr in fd.Punch.GroupBy(z => (Mark: z.Wall && !z.Need && !z.Fail ? Rest : z.Col.Mark, Hd: Head(z), z.Type, z.Under, Sect: z.Raft ? "" : z.Sect, z.Nr))
                                   .OrderBy(x => x.Key.Under).ThenBy(x => x.Key.Mark, Analysis.NaturalComparer.Instance).ThenBy(x => x.Key.Hd).ThenBy(x => x.Key.Type).ThenBy(x => x.Key.Sect))
        {
            var z = gr.MaxBy(x => x.VEd1 / Math.Max(1e-6, x.VRdc))!;
            string res = z.Over || z.Raft && z.Need ? "✗ rrit h" : !z.Need ? (z.Raft ? "kalon" : "pa kunja") : $"SH{z.Nr}: {z.Rails.Count}×{z.N} Ø{z.Dia:0}";
            var row = new List<string> { (z.Under ? "↓" : "") + z.Col.Mark + Head(z) + (gr.Count() > 1 ? gr.Key.Mark == Rest ? $" (nga {gr.Count()})" : $" ×{gr.Count()}" : ""), z.Type };
            if (sect) row.Add(z.Sect.Length > 0 ? z.Sect : z.Wall ? "te muri" : "te kolona");
            string name = row[0]; row.AddRange(new[] { $"{z.VEd:0}", $"{z.Beta:0.00}", Num.Cm(z.D), Num.Cm(z.U1), $"{z.VEd1:0.00}", $"{z.VRdc:0.00}", res });
            rows.Add(row.ToArray());
            // te faqja e kolonës (u0) tregohet vetëm kur ajo nuk kalon: atëherë nuk ndihmon as hekuri as kunjat
            if (gr.Where(x => x.VEd0 > x.VRdMax).MaxBy(x => x.VEd0 / x.VRdMax) is { } f)
            {
                var face = new List<string> { name, f.Type }; if (sect) face.Add("te faqja, u0");
                face.AddRange(new[] { $"{(f.VFull > 0 ? f.VFull : f.VEd):0}", $"{f.Beta:0.00}", Num.Cm(f.D0 > 0 ? f.D0 : f.D), Num.Cm(f.U0), $"{f.VEd0:0.00}", $"{f.VRdMax:0.00}", "✗ rrit h" }); rows.Add(face.ToArray());
            }
        }
        var st = fd.Punch.Where(z => z.Need && z.Studs > 0).ToList();
        var heads = new List<string> { fd.Punch.Any(x => x.Wall || x.Pile) ? "Elementi" : "Kolona", "Tipi" }; var widths = new List<double> { sect ? 20 : 15, 17 };
        if (sect) { heads.Add("Kontrolli"); widths.Add(20); }
        bool raft = fd.Raft;
        heads.AddRange(raft ? new[] { "VEd,red kN", "β", "d cm", "u(a) cm", "vEd MPa", "vRd MPa", "Rezultati" } : new[] { "VEd kN", "β", "d cm", "u1 cm", "vEd MPa", "vRd,c MPa", "Kunjat" });
        widths.AddRange(raft ? new double[] { 15, 8, 8, 11, 12, 12, 17 } : new double[] { 11, 8, 8, 10, 13, 15, 30 });
        string[]? total = null;
        if (st.Count > 0)
        {
            var t = Enumerable.Repeat("", heads.Count).ToArray();
            t[^2] = "Gjithsej"; t[^1] = $"{st.Sum(z => z.Studs)} kunja, {st.Sum(z => z.Weight):0} kg";
            total = t;
        }
        string title = raft ? fd.Punch.Any(x => x.Pile) ? "SHPIMI I RADIERIT NGA KOLONAT DHE PILOTAT (EC2 6.4.4)" : fd.Punch.Any(x => x.Wall) ? "SHPIMI NËN KOLONAT DHE MURET (EC2 6.4.4)" : "SHPIMI NËN KOLONAT (EC2 6.4.4)" : "KONTROLLI I SHPIMIT (EC2 6.4)";
        for (int n = 1; n <= 3; n++)
        {
            int per = (rows.Count + n - 1) / n; var all = new Drawing("tabele"); double x = 0, h = 0;
            for (int i = 0; i * per < rows.Count; i++)
            {
                bool end = (i + 1) * per >= rows.Count;
                var t = Blocks.Table(i == 0 ? title : title + " (vazhdim)", heads.ToArray(), widths.ToArray(), rows.Skip(i * per).Take(per), end ? total : null);
                if (n == 1) { if (t.Extents.H > maxH + 0.01) break; return t; }
                all.Add(t, new P2(x - t.Extents.MinX, 0)); x += t.Extents.W + Gap; h = Math.Max(h, t.Extents.H);
            }
            if (n > 1 && h <= maxH + 0.01) return all;
        }
        return null;
    }

    /// <summary>
    /// Detaji i kokave të kolonave (1:25), prerje përgjatë X nëpër kolonë: pllaka e trashësimit (me kapitelin kur e ka) dhe
    /// kapiteli pa pllakë. Soleta, pllaka, kapiteli dhe kolona me hekurat: rrjeta e sipërme dhe shtesat mbi kolonë, rrjeta e
    /// poshtme e soletës, rrjeta e pllakës me këmbë lart (U), shufrat e pjerrëta dhe stafat e kapitelit, hekuri i kolonës.
    /// </summary>
    static Drawing? HeadDetail(VkProject p, SlabFloorDesign fd, Urim r)
    {
        r = r.With(fd.Concrete);
        var cols = fd.Fl.Cuts.Where(c => c.Head is not null && !c.OnSlab).ToList();
        var pd = fd.Panels.FirstOrDefault(x => x.Flat);
        if (cols.Count == 0 || pd is null) return null;
        const double sc = 25, k = 1 / sc;
        var picks = new List<(PlanSheet.CutEl Col, string Tags, bool Drop)>();
        var drops = cols.Where(c => c.Head!.DropPoly is not null).ToList();
        if (drops.Count > 0)
        {
            var rep = drops.OrderByDescending(c => c.Head!.CapPoly is not null).ThenBy(c => c.Head!.Tag).First();
            picks.Add((rep, string.Join(", ", drops.Select(c => c.Head!.Tag).Distinct().OrderBy(t => t.Length).ThenBy(t => t)), true));
        }
        var caps = cols.Where(c => c.Head!.DropPoly is null && c.Head.CapPoly is not null).ToList();
        if (caps.Count > 0)
        {
            var rep = caps.OrderBy(c => c.Head!.Cap.Round).ThenBy(c => c.Head!.Tag).First();
            picks.Add((rep, string.Join(", ", caps.Select(c => c.Head!.Tag).Distinct().OrderBy(t => t.Length).ThenBy(t => t)), false));
        }
        var all = new Drawing("detaji i kokave");
        double ox = 0;
        var w = pd.W[0];
        double cov = p.Info.CoverSlab;
        foreach (var (col, tags, isDrop) in picks)
        {
            var d = new Drawing();
            var h = col.Head!;
            string capNote = "";
            double H = pd.H, hD = h.DropPoly is null ? 0 : h.Cap.DropT, hC = h.CapPoly is null ? 0 : h.Cap.Depth;
            double U(P2 q) => (q - h.C).Dot(w);
            double colR = h.Col.Max(U), colL = h.Col.Min(U);
            double capR = h.CapPoly?.Max(U) ?? colR, capL = h.CapPoly?.Min(U) ?? colL;
            double dropR = h.DropPoly?.Max(U) ?? capR, dropL = h.DropPoly?.Min(U) ?? capL;
            double X = Math.Max(dropR, -dropL) + 450;
            double yS = -H, yD = -H - hD, yC = yD - hC, yB = yC - 450;
            bool above = !col.Below;
            P2 M(double u, double y) => new P2(u * k, y * k);
            // betoni: soleta (me prerje te skajet), pllaka, kapiteli, kolona poshtë (dhe sipër kur vazhdon)
            var outline = new List<P2> { M(-X, 0) };
            if (above) outline.AddRange(new[] { M(colL, 0), M(colL, 350), M(colR, 350), M(colR, 0) });
            outline.AddRange(new[] { M(X, 0), M(X, yS), M(dropR, yS), M(dropR, yD), M(capR, yD), M(colR, yC), M(colR, yB), M(colL, yB), M(colL, yC), M(capL, yD), M(dropL, yD), M(dropL, yS), M(-X, yS) });
            outline = Geo.Clean(outline);
            d.Add(new Hatch(outline, Layers.ConcreteFill));
            for (int i = 0; i < outline.Count; i++)
            {
                var p0 = outline[i]; var p1 = outline[(i + 1) % outline.Count];
                bool cut = Math.Abs(p0.X - p1.X) < 1e-6 && Math.Abs(Math.Abs(p0.X) - X * k) < 1e-6 || Math.Abs(p0.Y - p1.Y) < 1e-6 && (Math.Abs(p0.Y - yB * k) < 1e-6 || above && Math.Abs(p0.Y - 350 * k) < 1e-6);
                if (!cut) { d.L(p0, p1, Layers.Concrete); continue; }
                // vijë prerjeje me zigzag
                var m = (p0 + p1) / 2; var u = (p1 - p0).Unit; var n = u.Perp;
                d.Add(new PLine(new List<P2> { p0, m - u * 0.8, m - u * 0.3 + n * 0.9, m + u * 0.3 - n * 0.9, m + u * 0.8, p1 }, false, Layers.Thin));
            }
            // hekurat
            var (td, ts) = pd.Top[0]; var (bd, bs) = pd.Bot[0];
            double yT = -cov - td / 2, yBm = yS + cov + bd / 2;
            d.L(M(-X, yT), M(X, yT), Layers.Bar);
            d.L(M(-X, yBm), M(X, yBm), Layers.Bar);
            var cT = h.C.Dot(w.Perp); var cU = h.C.Dot(w);
            var ext = fd.Sets.Where(x => x.Role == SlabSet.Extra && x.Layer == SlabLayer.Top && x.DirX)
                        .SelectMany(x => x.Bars.Select(b => (S: x, B: b))).Where(x => Math.Abs(x.B.T - cT) < pd.ColStrip / 2
                        && Math.Min(x.B.S.Dot(w), x.B.E.Dot(w)) < cU && Math.Max(x.B.S.Dot(w), x.B.E.Dot(w)) > cU).ToList();
            var dropSet = fd.Sets.FirstOrDefault(x => x.Role == SlabSet.Drop && x.DirX && x.Bars.Any(b => Math.Abs(b.T - cT) < (dropR - dropL) / 2
                        && Math.Min(b.S.Dot(w), b.E.Dot(w)) < cU && Math.Max(b.S.Dot(w), b.E.Dot(w)) > cU));
            var labels = new List<(P2 At, int Nr, string Txt, bool Right, double Dy)>();
            var meshTop = fd.Sets.FirstOrDefault(x => x.Role == SlabSet.Mesh && x.Layer == SlabLayer.Top && x.DirX);
            var meshBot = fd.Sets.FirstOrDefault(x => x.Role == SlabSet.Mesh && x.Layer == SlabLayer.Bottom && x.DirX);
            labels.Add((M(-X * 0.85, yT), meshTop?.Nr ?? 0, $"rrjeta e sipërme Ø{td:0}/{Num.Cm5(ts)}", false, 6));
            if (ext.Count > 0)
            {
                var e0 = ext[0];
                double a = Math.Max(-X, e0.B.S.Dot(w) - cU), b2 = Math.Min(X, e0.B.E.Dot(w) - cU);
                if (a > b2) (a, b2) = (b2, a);
                double ye = yT - td / 2 - e0.S.Dia / 2 - 6;
                d.L(M(a, ye), M(b2, ye), Layers.Bar);
                labels.Add((M(b2 * 0.7, ye), e0.S.Nr, $"shtesë Ø{e0.S.Dia:0}/{Num.Cm5(e0.S.S)} L={Num.Cm(e0.S.Length)}", true, 6));
            }
            labels.Add((M(-X * 0.85, yBm), meshBot?.Nr ?? 0, $"rrjeta e poshtme Ø{bd:0}/{Num.Cm5(bs)}", false, -5));
            if (dropSet is not null)
            {
                double dd = dropSet.Dia, yU = yD + cov + dd / 2;
                double leg = dropSet.Bars[0].LegS, a = dropL + cov, b2 = dropR - cov;
                d.Add(new PLine(new List<P2> { M(a, yU + leg), M(a, yU), M(b2, yU), M(b2, yU + leg) }, false, Layers.Bar));
                labels.Add((M((dropR + capR) / 2, yU), dropSet.Nr, $"pllaka Ø{dd:0}/{Num.Cm5(dropSet.S)} L={Num.Cm(dropSet.Length)} (U)", true, -5));
            }
            // kapiteli: shufra të pjerrëta Ø12 dhe stafat
            if (hC > 0)
            {
                // shufra e pjerrët ndjek konturin e betonit të zhvendosur nga mbulesa: paralel me faqen e pjerrët, kthesa poshtë
                // te bashkimi kolonë–kapitel (vazhdon lbd në kolonë, brenda shufrave të saj) dhe sipër te taveni i soletës/pllakës,
                // ku kthehet jashtë horizontalisht 15Ø mbi shtresën e poshtme; stafat në mbulesë pingul me faqen
                double cd = r.CapitalDia, dst = r.StirrupDia, lb = Num.Up(Eurocode.Anchorage(cd, r.Fck, r.Fyk, bent: false), 50);
                double layer = dropSet?.Dia ?? bd;
                double yLeg = yD + cov + layer + cd / 2;
                foreach (int sgn in new[] { -1, 1 })
                {
                    double cF = sgn > 0 ? colR : colL, kF = sgn > 0 ? capR : capL;
                    double lH = Math.Abs(kF - cF), sinA = hC / Math.Sqrt(lH * lH + hC * hC), cotA = lH / hC;
                    // faqja: u(y) = cF + sgn·(y − yC)·cotα; shufra: e zhvendosur brenda me (c + Øst + Ø/2)/sinα
                    double sh = (cov + dst + cd / 2) / sinA;
                    double Ub(double y) => cF + sgn * ((y - yC) * cotA - sh);
                    double uLeg = cF - sgn * (cov + 30 + cd);                 // brenda shufrave të kolonës
                    double yBend = yC + (sgn * (uLeg - cF) + sh) / cotA;      // ku vija e shufrës takon këmbën vertikale
                    double uTop = Ub(yLeg);
                    d.Add(new PLine(new List<P2> { M(uLeg, yBend - lb), M(uLeg, yBend), M(uTop, yLeg), M(uTop + sgn * r.Foot(cd), yLeg) }, false, Layers.Bar));
                }
                for (double z = yC + 100; z <= yD - 50; z += r.CapitalHoopSpacing)
                {
                    double t = (z - yC) / hC;
                    double sinL = hC / Math.Sqrt(Math.Pow(colL - capL, 2) + hC * hC), sinR = hC / Math.Sqrt(Math.Pow(capR - colR, 2) + hC * hC);
                    double l = colL + (capL - colL) * t + (cov + dst / 2) / sinL, rr = colR + (capR - colR) * t - (cov + dst / 2) / sinR;
                    d.L(M(l, z), M(rr, z), Layers.Stirrup);
                }
                // shufrat e pjerrëta paralel me faqen: 4 qoshe + 4 mes (katror) ose çdo ~20 cm në perimetër (konik), lbd në kolonë,
                // 15Ø horizontalisht në pllakë/soletë; stafat e mbyllura rriten me kapitelin (praktika: 16G101-1 ZMa, SMDSC)
                // numri si te fleta e kolonës: çdo ≤ CapitalBarSpacing në perimetrin e sipërm, shumëfish i 4, ≥ 8
                double perC = h.CapPoly is { } cpq ? Geo.Perimeter(cpq) : 4 * (capR - capL);
                int nCap = Math.Max(8, (int)Math.Ceiling(perC / r.CapitalBarSpacing - 1e-9)); nCap = (nCap + 3) / 4 * 4;
                labels.Add((M((colR + capR) / 2 - cov, (yC + yD) / 2), 0, $"kapiteli {nCap}Ø{r.CapitalDia} + stafa Ø{r.StirrupDia}/{Num.Cm5(r.CapitalHoopSpacing)}", true, -9));
                capNote = $"Kapiteli: {nCap}Ø{r.CapitalDia} paralel me faqen e pjerrët, çdo ≤ {Num.Cm5(r.CapitalBarSpacing)} cm në perimetër; stafa të mbyllura që rriten.\n" +
                          "Kthesat e shufrave te qoshet e betonit: lbd në kolonë, 15Ø horizontalisht në soletë/pllakë.";
            }
            // hekuri i kolonës (skematik): vazhdon drejt nëpër kokë dhe soletë; stafat e kolonës vazhdojnë nëpër nyje
            // me hapin × 0.6 (EC2 9.5.3(4)), edhe brenda pllakës dhe soletës
            foreach (double uc in new[] { colL + cov + 30, colR - cov - 30 })
                d.L(M(uc, yB), M(uc, above ? 350 : yT - 30), Layers.BarThin);
            double sj = Num.Down(0.6 * Math.Min(r.CapitalHoopSpacing, 150), 10);
            for (double z = yB + 60; z <= yC - 30; z += sj) d.L(M(colL + cov, z), M(colR - cov, z), Layers.Stirrup);
            for (double z = yD + 60; z <= yT - 40; z += sj) d.L(M(colL + cov, z), M(colR - cov, z), Layers.Stirrup);
            labels.Add((M(colR - cov, yB + 60), 0, $"stafat e kolonës Ø{r.StirrupDia}/{Num.Cm5(sj)}", true, -6));
            // integriteti (EC2 9.4.1(3)): ≥ 2 shufra poshtë në çdo drejtim kalojnë nëpër kolonë, në nivelin e poshtëm të soletës
            var integ = fd.Sets.FirstOrDefault(x => x.Role == SlabSet.Integrity && x.DirX && x.Bars.Any(b => Math.Abs(b.T - cT) < 600
                        && Math.Min(b.S.Dot(w), b.E.Dot(w)) < cU && Math.Max(b.S.Dot(w), b.E.Dot(w)) > cU));
            if (integ is not null)
            {
                double yI = yBm + bd / 2 + integ.Dia / 2 + 4;
                d.L(M(colL - 600, yI), M(colR + 600, yI), Layers.Bar);
                labels.Add((M(colL - 300, yI), 0, $"integriteti {integ.Count}Ø{integ.Dia:0}", false, (yT - yI) * k + 9));
            }
            // kuotat
            d.Add(new Dim(M(X, 0), M(X, yS), -4, sc, Layers.Dim));
            if (hD > 0)
            {
                d.Add(new Dim(M(dropR, yS), M(dropR, yD), -4, sc, Layers.Dim));
                d.Add(new Dim(M(dropL, yD), M(dropR, yD), hC > 0 ? -(hC * k + 14) : -10, sc, Layers.Dim));
            }
            if (hC > 0)
            {
                d.Add(new Dim(M(capL, yC), M(capL, yD), 4, sc, Layers.Dim));
                d.Add(new Dim(M(capL, yD), M(capR, yD), -(hC * k + 6), sc, Layers.Dim));
            }
            // etiketat me numrin e pozicionit
            foreach (var (at, nr, txt, right, dy) in labels)
            {
                var to = at + new P2(right ? 6 : -6, dy);
                d.Add(new Circle(at, 0.3, Layers.Thin, true));
                d.L(at, to, Layers.Thin);
                // pa numra pozicioni: detaji është i njëjtë në fletët e të dyja shtresave
                d.T(new P2(to.X + (right ? 1 : -1), to.Y), 1.8, txt, Layers.Text, right ? HA.Left : HA.Right, VA.Middle);
            }
            var e = d.Extents;
            string name = isDrop ? (h.CapPoly is not null ? "PLLAKA E TRASHËSIMIT ME KAPITEL" : "PLLAKA E TRASHËSIMIT") : (h.Cap.Round ? "KAPITELI KONIK" : "KAPITELI");
            var same = cols.Where(c => (c.Head!.DropPoly is not null) == isDrop).Select(c => c.Head!).GroupBy(x => x.Tag)
                           .OrderBy(g => g.Key.Length).ThenBy(g => g.Key).Select(g => $"{g.Key}: {g.First().Text}");
            // shënimi poshtë detajit: rregullat e praktikës (SMDSC, EC2 9.4.1(3), 9.5.3(4))
            var rules = new List<string>
            {
                "Shufrat e poshtme të soletës kalojnë drejt brenda pllakës; integriteti ≥ 2 shufra në çdo drejtim nëpër kolonë.",
                "Shtesat sipër kalojnë skajin e pllakës me lbd; stafat e kolonës vazhdojnë nëpër nyje me hapin × 0.6.",
            };
            if (isDrop) rules.Add("Pllaka: rrjeta e saj poshtë me U (këmbët lart deri te rrjeta e sipërme).");
            if (capNote.Length > 0) rules.AddRange(capNote.Split('\n'));
            double ny = e.MinY - 4;
            foreach (var ln in rules) { d.T(new P2(e.MinX, ny), 1.8, ln, Layers.Text); ny -= 3; }
            d.T(new P2(e.MinX, e.MaxY + 3), 2.0, $"({string.Join("; ", same)}; prerja te kolona {col.Mark} {col.Head!.Tag})", Layers.Text);
            d.ViewTitle(new P2(e.MinX, e.MaxY + 8), $"DETAJ – {name}, PRERJE NËPËR KOLONË", $"SH. 1:{sc:0}", 3.5);
            var de = d.Extents;
            all.Add(d, new P2(ox - de.MinX, -de.MaxY));
            ox += de.W + Gap;
        }
        return all;
    }

    /// <summary>
    /// Detaji tip i skajit të radierit (1:20), prerje pingul me skajin: betoni i varfër, hidroizolimi me llaçin mbrojtës,
    /// radieri me rrjetën e poshtme (këmbë lart) dhe të sipërme (këmbë poshtë) që mbivendosen dhe mbyllin skajin (EC2 9.3.1.4),
    /// shufrat tërthore si pika, kalorësi, muri perimetral me fitilat (kur ka mur në skaj) dhe kuotat.
    /// </summary>
    static Drawing? RaftDetail(VkProject p, SlabFloorDesign fd, Urim r)
    {
        var pd = fd.Panels.FirstOrDefault(x => x.P.S.Kind == SlabKind.Raft);
        if (pd is null) return null;
        const double sc = 20, k = 1 / sc;
        var s = pd.P.S;
        double H = s.H, c = p.Info.CoverFoundation;
        var (ba, bas) = pd.Bot[0]; var (bb, bbs) = pd.Bot[1]; var (ta, tas) = pd.Top[0]; var (tb, tbs) = pd.Top[1];
        double leg = fd.Sets.Where(x => x.Role == SlabSet.Mesh && x.Layer == SlabLayer.Bottom).SelectMany(x => x.Bars)
                       .Select(b => Math.Max(Math.Abs(b.LegS), Math.Abs(b.LegE))).DefaultIfEmpty(0).Max();
        if (leg <= 0) leg = Math.Max(100, Num.Down(H - 2 * c, 50));
        // muri në skaj: paralel me një brinjë të radierit, faqja e jashtme ≤ 1.5 m nga skaji
        double e = -1, t = 0;
        foreach (var wq in fd.Fl.Cuts.Where(x => !x.Column && !x.OnSlab && x.Poly.Count == 4))
        {
            double near = wq.Poly.Min(v => Geo.DistToPoly(s.Outer, v));
            double tw = (wq.Poly[3] - wq.Poly[0]).Len;
            if (near <= 1500 && Geo.Inside(s.Outer, wq.C) && (e < 0 || near < e - 1)) { e = near; t = tw; }
        }
        bool wall = e >= 0;
        if (!wall) e = 0;
        double X = e + t + 1500;                                     // gjatësia e prerjes nga skaji brenda
        const double Screed = 50, LeanT = 100, Up = 700;
        var d = new Drawing("detaji i skajit");
        P2 M(double x, double y) => new P2(x * k, y * k);
        void Box(double x0, double y0, double x1, double y1, string fill)
            => d.Add(new Hatch(new List<P2> { M(x0, y0), M(x1, y0), M(x1, y1), M(x0, y1) }, fill));
        void Zig(P2 a, P2 b)
        {
            var m = (a + b) / 2; var u = (b - a).Unit; var n = u.Perp;
            d.Add(new PLine(new List<P2> { a, m - u * 0.8, m - u * 0.3 + n * 0.9, m + u * 0.3 - n * 0.9, m + u * 0.8, b }, false, Layers.Thin));
        }
        // dheu, betoni i varfër, llaçi mbrojtës, hidroizolimi
        double yS = -H - Screed, yL = yS - LeanT;
        Box(-LeanT, yL, X, yS, Layers.LeanFill);
        Box(0, yS, X, -H, Layers.LeanFill);
        d.Add(new PLine(new List<P2> { M(X, yL), M(-LeanT, yL), M(-LeanT, yS), M(0, yS) }, false, Layers.Concrete));
        d.L(M(0, yS), M(X, yS), Layers.Thin);
        d.Add(new PLine(new List<P2> { M(X, yS - 6), M(-12, yS - 6), M(-12, wall ? 0 : 0), M(wall ? e - 12 : -12, 0), M(wall ? e - 12 : -12, wall ? Up : 0) }, false, Layers.Membrane));
        for (double x = -LeanT - 150; x < X; x += 140) d.L(M(x, yL - 60), M(x + 100, yL), Layers.Soil);
        d.L(M(-LeanT - 200, yL - 60), M(X, yL - 60), Layers.Soil);
        // betoni: radieri (+ muri), prerja me zigzag brenda dhe sipër murit
        var outline = new List<P2> { M(0, -H), M(0, 0) };
        if (wall) outline.AddRange(new[] { M(e, 0), M(e, Up), M(e + t, Up), M(e + t, 0) });
        outline.AddRange(new[] { M(X, 0), M(X, -H) });
        d.Add(new Hatch(outline, Layers.ConcreteFill));
        for (int i = 0; i < outline.Count; i++)
        {
            var p0 = outline[i]; var p1 = outline[(i + 1) % outline.Count];
            bool cut = Math.Abs(p0.X - X * k) < 1e-6 && Math.Abs(p1.X - X * k) < 1e-6 || wall && Math.Abs(p0.Y - Up * k) < 1e-6 && Math.Abs(p1.Y - Up * k) < 1e-6;
            if (cut) Zig(p0, p1); else d.L(p0, p1, Layers.Concrete);
        }
        // rrjetat: shufra përgjatë prerjes (drejtimi pingul me skajin) me këmbë, shufrat tërthore si pika
        double yb = -H + c + ba / 2, yb2 = yb + ba / 2 + bb / 2, yt = -c - ta / 2, yt2 = yt - ta / 2 - tb / 2;
        double xb = c + ba / 2, xt = c + ba + ta / 2;
        d.Add(new PLine(new List<P2> { M(xb, yb + leg - ba / 2), M(xb, yb), M(X, yb) }, false, Layers.Bar));
        d.Add(new PLine(new List<P2> { M(xt, yt - leg + ta / 2), M(xt, yt), M(X, yt) }, false, Layers.Bar));
        double r0 = Math.Max(bb, tb) / 2 * k;
        for (double x = xt + ta / 2 + bb / 2 + 2; x < X - 60; x += bbs) d.Add(new Circle(M(x, yb2), Math.Max(0.35, bb / 2 * k), Layers.Bar, true));
        for (double x = xt + ta / 2 + tb / 2 + 2; x < X - 60; x += tbs) d.Add(new Circle(M(x, yt2), Math.Max(0.35, tb / 2 * k), Layers.Bar, true));
        // shufra tërthore në qoshet e U-së (brenda këmbëve): mbyllin skajin
        d.Add(new Circle(M(xt + ta / 2 + bb / 2 + 2, yb2), Math.Max(0.35, bb / 2 * k), Layers.Bar, true));
        // kalorësi: këmbët mbi rrjetën e poshtme, sipër nën rrjetën e sipërme
        var ch = fd.Chair;
        double chX0 = wall ? e + t + 450 : 600;
        if (ch is not null)
        {
            double yF = yb2 + bb / 2 + ch.Dia / 2, yT = yt2 - tb / 2 - ch.Dia / 2;
            double f = Math.Min(ch.Foot, 250), x0 = chX0;
            d.Add(new PLine(new List<P2> { M(x0, yF), M(x0 + f, yF), M(x0 + f, yT), M(x0 + f + ch.Top, yT), M(x0 + f + ch.Top, yF), M(x0 + 2 * f + ch.Top, yF) }, false, Layers.Bar));
        }
        // muri: fitilat me këmbë mbi rrjetën e poshtme, stafat e mbyllura
        if (wall)
        {
            double cw = p.Info.CoverWall, fd0 = 16, foot = 300;
            foreach (int sgn in new[] { -1, 1 })
            {
                double x = sgn < 0 ? e + cw + fd0 / 2 + 10 : e + t - cw - fd0 / 2 - 10;
                double yfoot = yb2 + bb / 2 + fd0 / 2;
                d.Add(new PLine(new List<P2> { M(x, Up - 40), M(x, yfoot), M(x + sgn * foot, yfoot) }, false, Layers.Bar));
            }
            for (double y = 100; y < Up - 60; y += 150) d.L(M(e + cw, y), M(e + t - cw, y), Layers.Stirrup);
        }
        // kuotat
        d.Add(new Dim(M(X, 0), M(X, -H), -5, sc, Layers.Dim));
        d.Add(new Dim(M(X, -H), M(X, yS), -5, sc, Layers.Dim));
        d.Add(new Dim(M(X, yS), M(X, yL), -5, sc, Layers.Dim));
        d.Add(new Dim(M(0, yb - ba / 2), M(0, yb - ba / 2 + leg), 9, sc, Layers.Dim));
        d.Add(new Dim(M(0, -H), M(0, -H + c), 3.5, sc, Layers.Dim) { Shift = 2.5 });
        if (wall)
        {
            if (e > 1) d.Add(new Dim(M(0, 0), M(e, 0), Up * k + 4, sc, Layers.Dim));   // muri në buzë të pllakës: pa kuotën "0"
            d.Add(new Dim(M(e, 0), M(e + t, 0), Up * k + 4, sc, Layers.Dim));
        }
        // etiketat: djathtas, të radhitura nga lart poshtë me largësi ≥ 4 mm; majtas vetëm U te skaji
        // secili drejtim me emrin e vet, si te fletët e rrjetave (X / Y); të njëjtat një herë
        string dir0 = Math.Abs(pd.W[0].X) >= Math.Abs(pd.W[0].Y) ? "X" : "Y", dir1 = dir0 == "X" ? "Y" : "X";
        string Mesh(double da, double sa, double db, double sb) => da == db && sa == sb ? $"Ø{da:0}/{Num.Cm5(sa)} në X dhe Y" : $"Ø{da:0}/{Num.Cm5(sa)} ({dir0}) + Ø{db:0}/{Num.Cm5(sb)} ({dir1})";
        var right = new List<(P2 At, string Txt)>();
        if (wall) right.Add((M(e + t - p.Info.CoverWall - 18, Up * 0.6), "fitilat e murit (fleta e murit)"));
        right.Add((M(X - 250, yt), $"rrjeta e sipërme {Mesh(ta, tas, tb, tbs)}, këmbë poshtë {Num.Cm(leg)}"));
        if (ch is not null)
            right.Add((M(chX0 + Math.Min(ch.Foot, 250) + ch.Top, yt2 - 120), $"kalorës Ø{ch.Dia:0} L={Num.Cm(ch.Length)} ({ch.Text}), 1 copë/{ch.Area.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} m²"));
        right.Add((M(X - 250, yb), $"rrjeta e poshtme {Mesh(ba, bas, bb, bbs)}, këmbë lart {Num.Cm(leg)}"));
        right.Add((M(X - 150, yS - 6), "hidroizolim + llaç mbrojtës 5 cm"));
        right.Add((M(X - 350, (yS + yL) / 2), "beton i varfër C12/15, 10 cm"));
        double tx = X * k + 12, last = double.MaxValue;
        foreach (var (at, txt) in right)
        {
            double ty = Math.Min(at.Y, last - 4);
            last = ty;
            var to = new P2(tx, ty);
            d.Add(new Circle(at, 0.3, Layers.Thin, true));
            d.Add(new PLine(new List<P2> { at, new P2(tx - 3, ty), to }, false, Layers.Thin));
            d.T(new P2(tx + 1, ty), 1.8, txt, Layers.Text, HA.Left, VA.Middle);
        }
        {
            var at = M(xt, -H / 2); var to = at + new P2(-(xt * k) - 14, 3);
            d.Add(new Circle(at, 0.3, Layers.Thin, true));
            d.L(at, to, Layers.Thin);
            d.T(new P2(to.X - 1, to.Y), 1.8, "U te skaji (EC2 9.3.1.4)", Layers.Text, HA.Right, VA.Middle);
        }
        var ext = d.Extents;
        var rules = new List<string>
        {
            "Skaji i lirë (EC2 9.3.1.4): rrjeta e poshtme kthehet lart dhe e sipërmja poshtë, këmbët mbivendosen; shufrat tërthore në qoshet e U-së.",
            "Shtesat poshtë nën kolona dhe mure vendosen ndërmjet shufrave të rrjetës së poshtme; mbulesa " + Num.Cm5(c) + " cm në të gjitha faqet.",
        };
        double ny = ext.MinY - 4;
        foreach (var ln in rules) { d.T(new P2(ext.MinX, ny), 1.8, ln, Layers.Text); ny -= 3; }
        d.ViewTitle(new P2(ext.MinX, ext.MaxY + 6), "DETAJ – SKAJI I RADIERIT", $"SH. 1:{sc:0}", 3.5);
        return d;
    }

    /// <summary>
    /// Detaji i shtesave nën kolonën me më shumë hekur poshtë: prerje përgjatë X nëpër boshtin e kolonës. Shtesa X me gjatësinë dhe
    /// sa del nga faqja, shufrat Y si pika (rrjeta dhe ndërmjet tyre shtesat në shiritin e kolonës), rrjeta e sipërme dhe fitilat.
    /// </summary>
    static Drawing? ExtraDetail(VkProject p, SlabFloorDesign fd, Urim r)
    {
        var pd = fd.Panels.FirstOrDefault(x => x.P.S.Kind == SlabKind.Raft);
        var ex = fd.Sets.Where(s => IsRaftExtra(s) && !s.Bent).ToList();
        if (pd is null || ex.Count == 0) return null;
        bool Crosses(SlabSet s, PlanSheet.CutEl c) => s.Bars.Any(b => Geo.Inside(c.Poly, b.S + s.W * Math.Clamp((c.C - b.S).Dot(s.W), 0, (b.E - b.S).Len)));
        // kolona me shtesë X; kur ka mundësi edhe Y; përndryshe muri ose drejtimi tjetër nuk vizatohet
        var at = fd.Fl.Cuts.Where(c => c.Column && !c.OnSlab)
            .Select(c => (C: c, X: ex.Where(s => s.DirX && Crosses(s, c)).MaxBy(s => Urim.Area(s.Dia) / s.S), Y: ex.Where(s => !s.DirX && Crosses(s, c)).MaxBy(s => Urim.Area(s.Dia) / s.S)))
            .Where(x => x.X is not null).OrderByDescending(x => x.Y is not null).ThenByDescending(x => Urim.Area(x.X!.Dia) / x.X.S).ThenByDescending(x => x.X!.Length).ToList();
        if (at.Count == 0) return null;
        var (col, sx, sy) = at[0];
        double H = pd.P.S.H, c = p.Info.CoverFoundation;
        int jx = Math.Abs(pd.W[0].X) >= Math.Abs(pd.W[0].Y) ? 0 : 1;
        var (bx, bxs) = pd.Bot[jx]; var (by, bys) = pd.Bot[1 - jx]; var (tx, _) = pd.Top[jx]; var (ty, tys) = pd.Top[1 - jx];
        var bar = sx!.Bars.MinBy(b => Math.Abs((col.C - b.S).Dot(sx.N)))!;
        double cw = Geo.BoundsOf(col.Poly).W, a = (col.C - bar.S).Dot(sx.W), e = (bar.E - col.C).Dot(sx.W);
        double x0 = -a - 350, x1 = e + 350, sc = (x1 - x0) / 25 <= 130 ? 25 : 50, k = 1 / sc, Up = 24 * sc;
        // skaji i radierit brenda prerjes: prerja ndalet aty
        double Edge(P2 dir) { double t = 0; while (t < 20000 && Geo.Inside(pd.P.S.Outer, col.C + dir * (t + 25))) t += 25; return t; }
        double el = Edge(sx.W * -1), er = Edge(sx.W); bool cutL = el > -x0, cutR = er > x1;
        if (!cutL) x0 = -el; if (!cutR) x1 = er;
        var d = new Drawing("detaji i shtesave");
        P2 M(double x, double y) => new(x * k, y * k);
        void Zig(P2 q0, P2 q1)
        {
            var m = (q0 + q1) / 2; var u = (q1 - q0).Unit; var n = u.Perp;
            d.Add(new PLine(new List<P2> { q0, m - u * 0.8, m - u * 0.3 + n * 0.9, m + u * 0.3 - n * 0.9, m + u * 0.8, q1 }, false, Layers.Thin));
        }
        var o = new List<P2> { M(x0, -H), M(x0, 0), M(-cw / 2, 0), M(-cw / 2, Up), M(cw / 2, Up), M(cw / 2, 0), M(x1, 0), M(x1, -H) };
        d.Add(new Hatch(o, Layers.ConcreteFill));
        for (int i = 0; i < o.Count; i++)
        {
            var (q0, q1) = (o[i], o[(i + 1) % o.Count]);
            if (i == 0 && cutL || i == 3 || i == 6 && cutR) Zig(q0, q1); else d.L(q0, q1, Layers.Concrete);
        }
        double yb = -H + c + bx / 2, yb2 = yb + bx / 2 + by / 2, yt = -c - tx / 2, yt2 = yt - tx / 2 - ty / 2;
        double l0 = x0 + (cutL ? 0 : c), l1 = x1 - (cutR ? 0 : c);
        // rrjetat: vija e hollë = shufra e rrjetës; shtesa e trashë mbi të, pak më lart që të dallohet
        d.L(M(l0, yb), M(l1, yb), Layers.BarThin);
        d.L(M(l0, yt), M(l1, yt), Layers.BarThin);
        double lift = Math.Max(yb2 - yb, 1.3 * sc), yx = yb + lift;
        d.Add(new PLine(new List<P2> { M(-a, yx), M(e, yx) }, false, Layers.Bar));
        foreach (double q in new[] { -a, e }) d.L(M(q, yx) + new P2(0, -0.7), M(q, yx) + new P2(0, 0.7), Layers.Bar);
        // shufrat Y si pika: rrjeta (bosh) në gjithë gjatësinë, shtesat (të mbushura) ndërmjet tyre në shirit
        double yd = yx + 1.4 * sc;
        double off = sy is null ? 0 : (sy.Bars.Min(b => b.S.Dot(sx.W)) - col.C.Dot(sx.W)), off1 = sy is null ? 0 : (sy.Bars.Max(b => b.S.Dot(sx.W)) - col.C.Dot(sx.W));
        double phase = sy is null ? 0 : off + (sy.S < bys - 1 ? bys * 0.75 : bys / 2);
        int n0 = (int)Math.Ceiling((l0 + 40 - phase) / bys), n1 = (int)Math.Floor((l1 - 40 - phase) / bys);
        for (int i = n0; i <= n1; i++) d.Add(new Circle(M(phase + i * bys, yd), 0.4, Layers.BarThin));
        if (sy is not null)
            foreach (var b in sy.Bars.GroupBy(b => Math.Round(b.S.Dot(sx.W))).Select(g => g.First()))
                d.Add(new Circle(M(b.S.Dot(sx.W) - col.C.Dot(sx.W), yd), 0.5, Layers.Bar, true));
        for (double x = l0 + 100; x < l1 - 40; x += tys) d.Add(new Circle(M(x, yt2 - 0.3 * sc), 0.4, Layers.BarThin));
        // fitilat e kolonës me këmbë mbi rrjetë
        foreach (int s in new[] { -1, 1 })
        {
            double x = s * (cw / 2 - p.Info.CoverColumn - 18);
            d.Add(new PLine(new List<P2> { M(x, Up - 1.5 * sc), M(x, yd + 1.2 * sc), M(x + s * 300, yd + 1.2 * sc) }, false, Layers.Bar));
        }
        // kuotat: sa del shtesa nga faqja e kolonës, kolona, shiriti i shtesave Y, lartësia
        double dy = -H * k - 5;
        d.Add(new Dim(M(-a, -H), M(-cw / 2, -H), -5, sc, Layers.Dim));
        d.Add(new Dim(M(-cw / 2, -H), M(cw / 2, -H), -5, sc, Layers.Dim));
        d.Add(new Dim(M(cw / 2, -H), M(e, -H), -5, sc, Layers.Dim));
        if (sy is not null && off1 > off) d.Add(new Dim(M(off, -H), M(off1, -H), -10, sc, Layers.Dim));
        d.Add(new Dim(M(x0, -H), M(x0, 0), 5, sc, Layers.Dim));
        // etiketat djathtas, nga lart poshtë
        var right = new List<(P2 At, string Txt)>
        {
            (M(cw / 2 - p.Info.CoverColumn - 18, Up * 0.6), $"fitilat e kolonës {col.Mark} (fleta e kolonës)"),
            (M(x1 - 200, yt), $"rrjeta e sipërme Ø{tx:0} + Ø{ty:0}"),
        };
        if (sy is not null) right.Add((M(Math.Min(off1, x1 - 100), yd), $"{sy.Nr}: shtesa Y Ø{sy.Dia:0}/{Num.Cm5(sy.S)} L={Num.Cm(sy.Length)}, ndërmjet shufrave të rrjetës"));
        right.Add((M(e - 60, yx), $"{sx.Nr}: shtesa X Ø{sx.Dia:0}/{Num.Cm5(sx.S)} L={Num.Cm(sx.Length)}"));
        right.Add((M(x1 - 60, yb), $"rrjeta e poshtme Ø{bx:0}/{Num.Cm5(bxs)} (X) + Ø{by:0}/{Num.Cm5(bys)} (Y)"));
        double txx = x1 * k + 9, last = double.MaxValue;
        foreach (var (q, txt) in right)
        {
            double yy = Math.Min(q.Y, last - 4); last = yy;
            d.Add(new Circle(q, 0.3, Layers.Thin, true));
            d.Add(new PLine(new List<P2> { q, new P2(txx - 3, yy), new P2(txx, yy) }, false, Layers.Thin));
            d.T(new P2(txx + 1, yy), 1.8, txt, Layers.Text, HA.Left, VA.Middle);
        }
        var ext = d.Extents;
        d.T(new P2(ext.MinX, ext.MinY - 4), 1.8, "Shtesat dhe rrjeta e të njëjtit drejtim janë në një shtresë; në prerje shtesa tregohet pak më lart.", Layers.Text);
        d.ViewTitle(new P2(ext.MinX, ext.MaxY + 6), $"DETAJ – SHTESAT NËN KOLONËN {col.Mark}", $"SH. 1:{sc:0}", 3.5);
        return d;
    }

    // ======================================================================================================
    // pamja
    // ======================================================================================================

    internal static string Where(PlanSheet.Floor fl) => !fl.Typical
        ? $"NË KUOTËN {Num.Level(fl.Z)} m ({fl.Levels[0].Name})"
        : $"TIP NË KUOTAT {Num.Level(fl.Levels[0].Elev)} ÷ {Num.Level(fl.Levels[^1].Elev)} m ({fl.Levels[0].Name} ÷ {fl.Levels[^1].Name})";

    static string What(SlabFloorDesign fd) => fd.Patch ? fd.Fl.SmallName.EndsWith("kafazit") ? "ARMIMI I PLLAKËS SË KAFAZIT" : "ARMIMI I PLLAKËS SË THEMELIT" : fd.Raft ? "ARMIMI I RADIERIT" : "ARMIMI I SOLETËS";

    static string LayerName(SlabLayer l) => l == SlabLayer.Bottom ? "RRJETA E POSHTME" : "RRJETA E SIPËRME";

    const string ExtrasName = "SHTESAT E POSHTME";

    /// <summary>Kati me traveta ku soleta e plotë është vetëm një rrip i vogël: X dhe Y të një shtrese në të njëjtin plan (jo një fletë për tri pozicione).</summary>
    static bool OnePlan(SlabFloorDesign fd, SlabLayer layer, Urim r) => fd.Patch ||
        !fd.Raft && r.SlabOnePlan > 0 && fd.Fl.Slabs.Any(s => PlanSheet.IsJoist(s.Kind)) && fd.Sets.Any(s => s.Layer == layer && s.DirX) && fd.Sets.Any(s => s.Layer == layer && !s.DirX)
        && fd.Sets.Count(s => s.Layer == layer) <= r.SlabOnePlan;

    static string ViewTitle(ViewSpec v) => $"{What(v.D)} {Where(v.D.Fl)}: " + (v.Add ? $"{ExtrasName}, DREJTIMET X DHE Y" : $"{LayerName(v.Layer)}, {(v.Both ? "DREJTIMET X DHE Y" : v.DirX ? "DREJTIMI X" : "DREJTIMI Y")}");

    static Drawing View(VkProject p, ViewSpec v, int sc, Urim r, PlanSheet.Frame fr)
    {
        var d = PlanSheet.View(p, v.D.Fl, sc, r, fr, out _, bare: true, title: ViewTitle(v));
        if (Studs(v)) PunchPlan(d, v, sc);
        JoistMarks(d, v, sc);
        ZoneLines(d, v, sc);
        // shënimet e inxhinierit nga dritarja "Armimi": kuotat para etiketave, që këto të mos bien mbi to
        var on = new SlabNotes.On(p, v.D.Fl, v.D.Sets); var notes = SlabNotes.Of(p, v.D.Fl); var rows = v.Sets.Select(Edit.SlabBench.RowOf).ToHashSet();
        var dims = notes.Where(n => !n.Label && rows.Contains(n.Row)).Select(n => (n, L: SlabNotes.Measure(on, n)!)).Where(x => x.L is not null).ToList();
        if (dims.Count > 0) SlabNotes.Draw(d, dims, q => q * (1.0 / sc), 1.0 / sc, TH, _ => Layers.Dim);
        var own = new Dictionary<SlabSet, P2>(); foreach (var n in notes) if (SlabNotes.LabelOf(on, n) is { } l && v.Sets.Contains(l.Set)) own[l.Set] = l.At;
        Rebar(d, v, sc, own);
        ZoneNames(d, v, sc);
        d.LineGaps(new[] { Layers.PlanGrid, Layers.BarThin });     // aksi dhe vija e shpërndarjes ndalen te shkrimi i shufrave dhe vazhdojnë pas tij
        d.Name = v.Add ? "plani i shtesave" : v.Both ? "plani X dhe Y" : v.DirX ? "plani X" : "plani Y";
        return d;
    }

    /// <summary>Panelet me traveta nuk armohen këtu: shenja "ST h=30 – shih K-ST" në mes të secilit, që plani të mos duket sikur mungon hekuri.</summary>
    static void JoistMarks(Drawing d, ViewSpec v, int sc)
    {
        var fl = v.D.Fl;
        if (fl.Lowest || !fl.Slabs.Any(s => PlanSheet.IsJoist(s.Kind))) return;
        double k = 1.0 / sc;
        var obs = fl.Supports;
        foreach (var pn in PlanSheet.Panels(fl, obs).Where(x => PlanSheet.IsJoist(x.S.Kind)))
        {
            var c = pn.Pole * k; string a = $"ST h={Num.Cm(pn.S.H)}", b = "shih K-ST";
            double w = Math.Max(TextMetrics.Width(a, 2.2, true), TextMetrics.Width(b, 1.8));
            double across = pn.Rect is { } bx ? bx.W * k : 2 * pn.R * k; double rot = across < w + 2 ? Along(pn) : 0;
            // panel L ose U rreth një shkalle a kafazi: shkrimi drejt (ose përgjatë krahut) aty ku e zë i tëri, jo me kënd në qoshe
            if (rot != 0 && pn.Rect is null && !Straight(obs, rot) && Fits(pn, w / k, 5.5 / k) is { } fit) (c, rot) = (fit.At * k, fit.Rot);
            var up = new P2(-Math.Sin(rot), Math.Cos(rot));
            d.T(c + up * 0.5, 2.2, a, Layers.PlanBlock, HA.Center, VA.Bottom, rot, true);
            d.T(c - up * 0.5, 1.8, b, Layers.PlanBlock, HA.Center, VA.Top, rot);
        }
    }

    /// <summary>Ka tra ose mur përgjatë këtij këndi (±5°): shkrimi e ndjek; te qoshja e një paneli L boshti del 45° dhe nuk e ndjek asgjë.</summary>
    static bool Straight(IEnumerable<IReadOnlyList<P2>> obs, double rot)
    {
        var u = new P2(Math.Cos(rot), Math.Sin(rot));
        return obs.Any(p => Enumerable.Range(0, p.Count).Any(i => p[(i + 1) % p.Count] - p[i] is var e && e.Len > 1000 && Math.Abs(e.Unit.Cross(u)) < 0.09));
    }

    /// <summary>Vendi më pranë mesit të panelit ku një shkrim w×h (mm reale) hyn i tëri, horizontal ose vertikal; null kur nuk ka.</summary>
    static (P2 At, double Rot)? Fits(PlanSheet.Panel pn, double w, double h)
    {
        var a = pn.Area; double g = Math.Max(a.G, 50);
        bool In(P2 q, double x, double y)
        {
            int nx = Math.Max(2, (int)Math.Ceiling(x / g)), ny = Math.Max(2, (int)Math.Ceiling(y / g));
            for (int i = 0; i <= nx; i++) for (int j = 0; j <= ny; j++)
                if (!a.Contains(new P2(q.X + x * ((double)i / nx - 0.5), q.Y + y * ((double)j / ny - 0.5)))) return false;
            return true;
        }
        foreach (var q in a.Cells.OrderBy(c => (c - pn.Pole).Len))
        {
            if (In(q, w, h)) return (q, 0);
            if (In(q, h, w)) return (q, Math.PI / 2);
        }
        return null;
    }

    /// <summary>Këndi i shkrimit te paneli i ngushtë: përgjatë brinjës së gjatë, i lexueshëm nga poshtë ose nga e djathta; te paneli i pjerrët sipas boshtit të tij.</summary>
    static double Along(PlanSheet.Panel pn)
    {
        if (pn.Rect is { } b) return b.W < b.H ? Math.PI / 2 : 0;
        var q = pn.Area.Cells; if (q.Count < 3) return Math.PI / 2;
        double mx = q.Average(c => c.X), my = q.Average(c => c.Y), xx = q.Sum(c => (c.X - mx) * (c.X - mx)), yy = q.Sum(c => (c.Y - my) * (c.Y - my)), xy = q.Sum(c => (c.X - mx) * (c.Y - my));
        double a = Math.Atan2(2 * xy, xx - yy) / 2; return a <= -Math.PI / 2 + 0.02 ? a + Math.PI : a;
    }

    /// <summary>Kufiri i zonave të rrjetës: vijë e ndërprerë dhe, në secilën anë, këndi i shufrave X.</summary>
    static void ZoneLines(Drawing d, ViewSpec v, int sc)
    {
        foreach (var c in v.D.Cuts) d.Add(new PLine(c.Pts.Select(q => q * (1.0 / sc)).ToList(), false, Layers.PlanLineDash, 0.35));
    }

    /// <summary>Këndi i rrjetës në të dy anët e kufirit, i shkruar pas shufrave: aty ku nuk prek etiketat dhe, kur gjendet vend, as shufrat.</summary>
    static void ZoneNames(Drawing d, ViewSpec v, int sc)
    {
        if (v.D.Cuts.Count == 0) return; double k = 1.0 / sc; const double H = 2.0;
        var busy = v.D.Fl.Cuts.Select(c => Geo.BoundsOf(c.Poly.Select(q => q * k).ToList())).Concat(d.Items.OfType<Circle>().Select(c => Geo.BoundsOf(new[] { c.C }).Inflate(c.R))).ToList();
        foreach (var t in d.Items.OfType<Text>())
        {
            var u = new P2(1, 0).Rot(t.Rot); double w = t.Width, x0 = t.Ha switch { HA.Left => 0, HA.Center => -w / 2, _ => -w }, y0 = t.Va switch { VA.Bottom => t.H / 2, VA.Middle => 0, _ => -t.H / 2 };
            var a = t.At + u * x0 + u.Perp * y0; busy.AddRange(PlanSheet.SegBoxes(a, a + u * w, t.H / 2));
        }
        var bars = d.Items.OfType<PLine>().Where(l => l.Layer is Layers.Bar or Layers.BarThin).SelectMany(l => l.Pts.Zip(l.Pts.Skip(1))).Concat(d.Items.OfType<Line>().Where(l => l.Layer is Layers.Bar or Layers.BarThin).Select(l => (l.A, l.B))).ToList();
        foreach (var c in v.D.Cuts)
        {
            var seg = Enumerable.Range(1, c.Pts.Count - 1).Select(i => (A: c.Pts[i - 1] * k, B: c.Pts[i] * k)).MaxBy(s => (s.B - s.A).Len); var u = (seg.B - seg.A).Unit; if (u.X < -1e-9 || Math.Abs(u.X) < 1e-9 && u.Y < 0) { u *= -1; seg = (seg.B, seg.A); } double len = (seg.B - seg.A).Len, rot = Math.Atan2(u.Y, u.X);
            foreach (int side in new[] { 1, -1 })
            {
                var n = u.Perp * side; var near = (seg.A + seg.B) / 2 + n * 8; if (v.D.Panels.Where(p => p.P.S == c.Slab).OrderBy(p => p.A.Contains(near * sc) ? 0 : 1).ThenBy(p => (p.P.Pole * k - near).Len).FirstOrDefault() is not { } pd) continue;
                double a = SlabZones.Quarter(SlabHand.Deg(pd.W[0])); string txt = $"zona e rrjetës {Num.F(Math.Abs(a) < 0.05 ? 0 : a, "0.0")}°"; double w = TextMetrics.Width(txt, H); if (len < w + 6) continue;
                var spots = new[] { 1.0, 3.6, 6.2 }.SelectMany(y => Enumerable.Range(0, (int)((len - w - 6) / 4) + 1).Select(i => seg.A + u * (3 + 4 * i) + n * y)).Where(q => !PlanSheet.SegBoxes(q + n * H / 2, q + n * H / 2 + u * w, H / 2 + 0.2).Any(b => busy.Any(o => o.Overlaps(b, 0.1)))).ToList();
                bool Free(P2 q) { var m = q + n * H / 2; return !bars.Any(b => Geo.Intersect(b.Item1, b.Item2, m - u, m + u * (w + 1), out _) || Geo.DistToSeg(b.Item1, m, m + u * w) < H / 2 + 0.3 || Geo.DistToSeg(b.Item2, m, m + u * w) < H / 2 + 0.3); }
                var at = spots.Where(Free).Concat(spots).Select(q => (P2?)q).FirstOrDefault() ?? seg.A + u * 3 + n; d.Add(new Text(at, H, txt, Layers.Text, HA.Left, side > 0 ? VA.Bottom : VA.Top, rot)); busy.AddRange(PlanSheet.SegBoxes(at + n * H / 2, at + n * H / 2 + u * w, H / 2));
            }
        }
    }

    /// <summary>Shufrat e një pamjeje: përfaqësuesja, shpërndarja dhe etiketa për çdo pozicion.</summary>
    static void Rebar(Drawing d, ViewSpec v, int sc, IReadOnlyDictionary<SlabSet, P2> hand)
    {
        double k = 1.0 / sc;
        P2 M(P2 q) => q * k;
        var occupied = new List<Box>();
        // etiketa nuk e zmadhon planin: mbetet brenda akseve dhe kuotave të tij
        var frame = d.Extents; bool Outside(Box b) => b.MinX < frame.MinX || b.MaxX > frame.MaxX || b.MinY < frame.MinY || b.MaxY > frame.MaxY;
        // tekstet e bazës (shkallët, kuotat, kutitë e akseve) nuk mbulohen nga etiketat
        foreach (var t in d.Items.OfType<Text>()) { var bx = Box.Empty; t.Extend(ref bx); occupied.Add(bx); }
        occupied.AddRange(d.Items.OfType<Dim>().Select(q => q.TextBox));
        // kolonat dhe muret e prera, kunjat kundër shpimit: etiketat nuk i mbulojnë
        // muri me hark ose i pjerrët zë vetëm brezin e vet: kutia e plotë e tij do të mbyllte gjithë zonën brenda harkut dhe etiketat do të binin mbi njëra-tjetrën
        foreach (var c in v.D.Fl.Cuts) occupied.AddRange(PlanSheet.CutBoxes(c.Poly.Select(M).ToList()).Select(bx => bx.Inflate(0.2)));
        if (Studs(v))
            foreach (var z in v.D.Punch.Where(z => z.Need && z.Studs > 0))
            {
                var bx = Geo.BoundsOf((z.Area.Count > 0 ? z.Area : z.Col.Poly).Select(M).ToList());
                foreach (var (a, dir) in z.Rails) bx.Add(M(a + dir * (z.S0 + (z.N - 1) * z.Sr + 40)));
                occupied.Add(bx.Inflate(0.3));
            }
        // tekstet (bazë + etiketat e vendosura) dhe kolonat: kalimi i dytë lejon që etiketa të kalojë mbi shufra, por jo mbi to
        var texts = new List<Box>(occupied);
        // buza e soletës, vijat e kuotave dhe akset: etiketa që do t'i priste del jashtë soletës (ballkonet)
        var outers = v.D.Fl.Slabs.Select(s => s.Outer.Select(M).ToList()).ToList(); bool OnSlab(P2 q) => outers.Any(o => Geo.Inside(o, q));
        var dimLines = d.Items.OfType<Dim>().SelectMany(q => PlanSheet.SegBoxes(q.DA, q.DB, 0.3)).ToList(); var axes = d.Items.OfType<Line>().Where(l => l.Layer == Layers.Grid).SelectMany(l => PlanSheet.SegBoxes(l.A, l.B, 0.1)).ToList();
        static IEnumerable<P2> Spots(Box b) => from i in Enumerable.Range(0, 9) from j in new[] { 0.0, 0.5, 1 } select new P2(b.MinX + (b.MaxX - b.MinX) * i / 8, b.MinY + (b.MaxY - b.MinY) * j);
        bool Straddles(IEnumerable<Box> bs) { var on = bs.SelectMany(Spots).Select(OnSlab).ToList(); return on.Contains(true) && on.Contains(false); }
        var own = new Dictionary<SlabSet, List<Box>>();
        // pozicionet e mëdha së pari: etiketat e tyre zënë vendet më të mira
        var ordered = v.Sets.OrderBy(s => hand.ContainsKey(s) ? 0 : 1).ThenBy(RoleOrder).ThenByDescending(s => s.Count).ThenBy(s => s.Bars[0].T).ToList();

        // shufra përfaqësuese: afër mesit, por jo në vijë me fqinjin e të njëjtit rresht (mbivendosja duket)
        var reps = new List<(SlabSet S, SlabBar B)>();
        bool Clash(SlabSet a, SlabBar ba, SlabSet b, SlabBar bb)
        {
            if (Math.Abs(a.W.Dot(b.W)) < 0.99) return false;
            if (Math.Abs((bb.S - ba.S).Dot(a.N)) > 0.6 * Math.Min(a.S, b.S)) return false;
            double a0 = Math.Min(ba.S.Dot(a.W), ba.E.Dot(a.W)), a1 = Math.Max(ba.S.Dot(a.W), ba.E.Dot(a.W));
            double b0 = Math.Min(bb.S.Dot(a.W), bb.E.Dot(a.W)), b1 = Math.Max(bb.S.Dot(a.W), bb.E.Dot(a.W));
            return b0 < a1 + 1500 && a0 < b1 + 1500;
        }
        foreach (var s in v.Sets.OrderBy(s => s.Bars.Average(b => b.T)).ThenBy(s => s.Bars[0].S.Dot(s.W)))
        {
            int mid = s.Count / 2;
            var pick = s.Bars[mid];
            foreach (int c in new[] { mid, mid + 1, mid - 1, mid + 2, mid - 2, mid + 3, mid - 3 })
            {
                if (c < 0 || c >= s.Count) continue;
                if (!reps.Any(x => Clash(x.S, x.B, s, s.Bars[c]))) { pick = s.Bars[c]; break; }
            }
            reps.Add((s, pick));
        }
        var repOf = reps.ToDictionary(x => x.S, x => x.B);

        // 1. shufrat përfaqësuese dhe këmbët e palosura (lart → +N, poshtë → −N)
        foreach (var s in v.Sets)
        {
            var b = repOf[s];
            var pts = new List<P2>();
            if (b.LegS != 0) pts.Add(M(b.S) + s.N * (b.LegS * k));
            pts.AddRange(b.Pts.Select(M));
            if (b.LegE != 0) pts.Add(M(b.E) + s.N * (b.LegE * k));
            d.Add(new PLine(pts, false, Layers.Bar));
            own[s] = Enumerable.Range(1, b.Pts.Count - 1).SelectMany(i => PlanSheet.SegBoxes(M(b.Pts[i - 1]), M(b.Pts[i]), 0.3)).ToList();
            occupied.AddRange(own[s]);
        }

        // etiketa me kënd: kuti të vogla njëra pas tjetrës, sa lartësia e saj; kutitë e gjera zinin vendin e fqinjëve dhe etiketa binte mbi një tjetër
        static List<Box> Skewed(P2 a, P2 b) { int m = Math.Max(1, (int)Math.Ceiling((b - a).Len / 2)); return Enumerable.Range(0, m).Select(i => Geo.BoundsOf(new[] { a + (b - a) * ((double)i / m), a + (b - a) * ((i + 1.0) / m) }).Inflate(BR + 0.2)).ToList(); }

        // 2. etiketat dhe vijat e shpërndarjes
        var thick = own.SelectMany(x => x.Value.Select(b => (S: x.Key, B: b))).ToList();
        foreach (var s in ordered)
        {
            var b = repOf[s];
            var w = s.W; var n = s.N;
            double rot = Math.Atan2(w.Y, w.X);
            string txt = s.Label();
            double tw = TextMetrics.Width(txt, TH), len = 2 * BR + 0.8 + tw;
            var (la, lb) = b.Long; if ((lb - la).Dot(w) < 0) (la, lb) = (lb, la); var pa = M(la); var pb = M(lb);
            double bl = (pb - pa).Len;
            // vija e shpërndarjes: nga shufra e parë te e fundit, aty ku nis etiketa
            void Spread(double along)
            {
                if (s.Count <= 1) return;
                // polilinja: nga brinja e gjatë e shufrës së parë te ajo e së fundit
                if (s.Bent) { var (a0, e0) = s.Bars[0].Long; var (a1, e1) = s.Bars[^1].Long; var q0 = M(a0 + (e0 - a0) * 0.12); var q1 = M(a1 + (e1 - a1) * 0.12); d.L(q0, q1, Layers.BarThin); var tk = (q1 - q0).Unit.Rot(Math.PI / 4) * 0.7; foreach (var q in new[] { q0, q1 }) d.L(q - tk, q + tk, Layers.BarThin); occupied.AddRange(PlanSheet.SegBoxes(q0, q1, 0.3)); return; }
                double lo = s.Bars.Max(x => Math.Min(x.S.Dot(w), x.E.Dot(w))), hi = s.Bars.Min(x => Math.Max(x.S.Dot(w), x.E.Dot(w)));
                if (hi - lo > 100) along = Math.Clamp(along, lo + 50, hi - 50);
                else if (lo < hi) along = (lo + hi) / 2;
                var d0 = M(n * s.Bars[0].T + w * along); var d1 = M(n * s.Bars[^1].T + w * along);
                d.L(d0, d1, Layers.BarThin);
                var tick = (w + n).Unit * 0.7;
                d.L(d0 - tick, d0 + tick, Layers.BarThin);
                d.L(d1 - tick, d1 + tick, Layers.BarThin);
                occupied.AddRange(PlanSheet.SegBoxes(d0, d1, 0.3));
            }
            // shufra e shkurtër që mbaron te buza e lirë: rrethi në vazhdim të saj jashtë soletës, shkrimi tërthor (lexohet drejt)
            (List<Box> Boxes, Action Draw)? Beyond()
            {
                var t = Math.Abs(w.Y) > Math.Abs(w.X) ? n * (n.X < 0 ? -1 : 1) : n * (n.Y < 0 ? -1 : 1); double rt = Math.Atan2(t.Y, t.X); ((List<Box>, Action) C, double Cost)? best = null;
                foreach (var (tip, o) in new[] { (pb, w), (pa, w * -1) })
                {
                    if (OnSlab(tip + o * 1.5) || OnSlab(tip + o * 4)) continue;
                    for (int j = 0; j < 9; j++)
                        foreach (int dir in new[] { 1, -1 })
                        {
                            var c = tip + o * (2.5 + BR + j * (2 * BR + 0.6)); P2 a0 = c - t * (dir * BR), a1 = c + t * (dir * (len - BR));
                            // te buza e pjerrët kutia e drejtë do të ishte shumë e madhe, prandaj etiketa ndahet në kuti të vogla përgjatë saj
                            var box = Math.Abs(t.X) > 0.97 || Math.Abs(t.Y) > 0.97 ? new List<Box> { Geo.BoundsOf(new[] { a0 - o * BR, a1 + o * BR, a0 + o * BR, a1 - o * BR }).Inflate(0.2) } : Skewed(a0, a1); var lead = PlanSheet.SegBoxes(tip, c - o * BR, 0.1).ToList();
                            if (box.Any(q => Outside(q) || Spots(q).Any(OnSlab) || texts.Any(x => x.Overlaps(q, 0.2)) || dimLines.Any(x => x.Overlaps(q))) || lead.Any(l => texts.Any(x => x.Overlaps(l)))) continue;
                            double cost = j + (dir < 0 ? 0.3 : 0) + (box.Any(q => axes.Any(x => x.Overlaps(q))) ? 1.5 : 0); if (best is { } b0 && b0.Cost <= cost) continue;
                            best = ((lead.Concat(box).ToList(), () =>
                            {
                                d.L(tip, c - o * BR, Layers.BarThin); d.Add(new Circle(c, BR, Layers.Bar)); d.Add(new Text(c, BR * 1.05, s.Nr.ToString(), Layers.Bar, HA.Center, VA.Middle, rt));
                                d.Add(new Text(c + t * (dir * (BR + 0.8)), TH, txt, Layers.Text, dir > 0 ? HA.Left : HA.Right, VA.Middle, rt)); Spread((pa + pb).Dot(w) / 2 / k);
                            }), cost);
                        }
                }
                return best?.C;
            }
            (List<Box> Boxes, Action Draw) Make(double f, int side, double off)
            {
                var q = pa + (pb - pa) * f;
                double y = side * (off + BR);
                P2 L(double x, double yy) => q + w * (x - len / 2) + n * yy;
                var bc = L(BR, y);
                var tp = L(2 * BR + 0.8, y);
                var corners = new[] { L(0, y - BR), L(len, y - BR), L(len, y + BR), L(0, y + BR) };
                var box = Geo.BoundsOf(corners).Inflate(0.2);
                var boxes = Math.Abs(w.X) > 0.97 || Math.Abs(w.Y) > 0.97 ? new List<Box> { box }
                          : Skewed(L(BR, y), L(len - BR / 2, y));
                return (boxes, () =>
                {
                    d.Add(new Circle(bc, BR, Layers.Bar));
                    d.Add(new Text(bc, BR * 1.05, s.Nr.ToString(), Layers.Bar, HA.Center, VA.Middle, rot));
                    d.Add(new Text(tp, TH, txt, Layers.Text, HA.Left, VA.Middle, rot));
                    // etiketa anash shufrës: vija nis nga skaji i saj më i afërt
                    if (off > 1) d.L(pa + (pb - pa) * Math.Clamp(f, 0.02, 0.98), q + n * (side * off), Layers.BarThin);
                    Spread((q - w * (len / 2 + 0.6)).Dot(w) / k);
                });
            }
            // etiketa e vendosur nga inxhinieri: vendi i saj, ose pak më tej kur aty bie mbi një shkrim tjetër (në letër shkrimi është më i madh se te dritarja)
            (List<Box> Boxes, Action Draw) Fixed(P2 c)
            {
                var g = SlabNotes.LabelShape(s, b.Pts.Select(M).ToList(), c, BR); var a = c - w * (g.Flip ? len - BR : BR); var e = a + w * len;
                var boxes = Math.Abs(w.X) > 0.97 || Math.Abs(w.Y) > 0.97 ? new List<Box> { Geo.BoundsOf(new[] { a - n * BR, a + n * BR, e - n * BR, e + n * BR }).Inflate(0.2) } : Skewed(a + w * BR, e - w * (BR / 2));
                return (boxes, () =>
                {
                    if (g.From is { } f) d.L(f, c + (f - c).Unit * BR, Layers.BarThin); d.Add(new Circle(c, BR, Layers.Bar)); d.Add(new Text(c, BR * 1.05, s.Nr.ToString(), Layers.Bar, HA.Center, VA.Middle, rot));
                    d.Add(new Text(c + w * ((g.Flip ? -1 : 1) * (BR + 0.8)), TH, txt, Layers.Text, g.Flip ? HA.Right : HA.Left, VA.Middle, rot)); Spread((g.Flip ? e : a - w * 0.6).Dot(w) / k);
                });
            }
            var fr = new[] { 0.5, 0.35, 0.65, 0.25, 0.75, 0.15, 0.85 };
            (List<Box> Boxes, Action Draw)? chosen = null;
            if (hand.TryGetValue(s, out var at))
            {
                var near = (from i in Enumerable.Range(-8, 17) from j in Enumerable.Range(-8, 17) select new P2(i, j)).OrderBy(q => q.Len).Select(q => Fixed(M(at) + q));
                chosen = near.Where(c => !c.Boxes.Any(x => texts.Any(o => o.Overlaps(x, 0.1)))).Select(c => ((List<Box>, Action)?)c).FirstOrDefault() ?? Fixed(M(at)); chosen.Value.Draw(); occupied.AddRange(chosen.Value.Boxes); texts.AddRange(chosen.Value.Boxes); continue;
            }
            foreach (double off in new[] { 0.5, 3.5, 6.5, 10, 14, 19, 25 })
            {
                // vendi i parë i lirë: nga mesi i shufrës drejt skajeve
                foreach (var (f, side) in fr.SelectMany(f => new[] { (f, 1), (f, -1) }))
                {
                    var c = Make(f, side, off);
                    var mine = own[s];
                    if (c.Boxes.Any(x => Outside(x) || occupied.Any(o => o.Overlaps(x, 0.2) && !mine.Contains(o)))) continue;
                    chosen = c; break;
                }
                if (chosen is not null) break;
            }
            // vend i ngushtë: vijat e holla të shpërndarjes mund ta presin etiketën, shufrat jo
            if (chosen is null)
                foreach (double off in new[] { 0.5, 2, 3.5, 5, 6.5, 8, 10, 12, 14, 16.5, 19 })
                {
                    foreach (var (f, side) in new[] { 0.5, 0.42, 0.58, 0.35, 0.65, 0.25, 0.75, 0.15, 0.85, 0.05, 0.95 }.SelectMany(f => new[] { (f, 1), (f, -1) }))
                    {
                        var c = Make(f, side, off); if (c.Boxes.Any(x => Outside(x) || texts.Any(o => o.Overlaps(x, 0.2)) || thick.Any(o => o.S != s && o.B.Overlaps(x)))) continue;
                        chosen = c; break;
                    }
                    if (chosen is not null) break;
                }
            // vendet e ngushta: mbi shufra, por kurrë mbi një tekst tjetër; kur s'ka vend afër, etiketa largohet me vijën e saj
            if (chosen is null)
                foreach (double off in new[] { 0.5, 3.5, 6.5, 10, 14, 19, 25, 31, 37, 43, 49, 55, 61 })
                {
                    foreach (var (f, side) in fr.SelectMany(f => new[] { (f, 1), (f, -1) }))
                    {
                        var c = Make(f, side, off);
                        if (c.Boxes.Any(x => Outside(x) || texts.Any(o => o.Overlaps(x, 0.2)))) continue;
                        chosen = c; break;
                    }
                    if (chosen is not null) break;
                }
            // shufrat e shkurtra ngjitur: edhe anash tyre, vendi më i afërt; po të mundet, vija treguese jo mbi shkrime
            foreach (bool clear in new[] { true, false })
                foreach (var (dx, off) in (from x in new[] { 0.6, 0.85, 1.1, 1.35, 1.6 } from o in new[] { 3.5, 6.5, 10, 14, 19, 25, 31 } select (x * (len + 2), o)).OrderBy(x => Math.Sqrt(x.Item1 * x.Item1 + x.o * x.o)))
                {
                    if (chosen is not null) break;
                    foreach (var (dir, side) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) })
                    {
                        var c = Make(0.5 + dir * dx / Math.Max(1, bl), side, off);
                        if (c.Boxes.Any(x => Outside(x) || texts.Any(o => o.Overlaps(x, 0.2)))) continue;
                        if (clear && PlanSheet.SegBoxes(dir > 0 ? pb : pa, (pa + pb) / 2 + w * (dir * dx) + n * (side * off), 0.1).Any(x => texts.Any(o => o.Overlaps(x)))) continue;
                        chosen = c; break;
                    }
                }
            // ende asgjë: rrjetë e dendur vendesh përreth, më i afërti që nuk prek asnjë shkrim
            if (chosen is null)
                foreach (var (dx, off) in (from x in Enumerable.Range(-16, 33) from o in Enumerable.Range(-22, 45) where Math.Abs(o) >= 2 select (x * (len + 2) / 4, o * 2.5)).OrderBy(x => x.Item1 * x.Item1 + x.Item2 * x.Item2))
                {
                    var c = Make(0.5 + dx / Math.Max(1, bl), Math.Sign(off), Math.Abs(off)); if (c.Boxes.Any(x => Outside(x) || texts.Any(o => o.Overlaps(x, 0.2)))) continue;
                    chosen = c; break;
                }
            // askund i lirë: vendi me mbivendosjen më të vogël
            chosen ??= new[] { 0.5, 3.5, 6.5, 10, 14, 19, 25 }.SelectMany(off => fr.SelectMany(f => new[] { Make(f, 1, off), Make(f, -1, off) }))
                .MinBy(c => c.Boxes.Sum(x => (Outside(x) ? 50 : 0) + texts.Sum(o => Math.Max(0, Math.Min(o.MaxX, x.MaxX) - Math.Max(o.MinX, x.MinX)) * Math.Max(0, Math.Min(o.MaxY, x.MaxY) - Math.Max(o.MinY, x.MinY)))));
            if (Straddles(chosen.Value.Boxes)) chosen = Beyond() ?? chosen;
            chosen.Value.Draw();
            occupied.AddRange(chosen.Value.Boxes);
            texts.AddRange(chosen.Value.Boxes);
        }
    }

    // ======================================================================================================
    // legjenda dhe shënimet
    // ======================================================================================================

    static Drawing Legend(IReadOnlyList<ViewSpec> views)
    {
        var d = new Drawing("legjenda");
        d.T(new P2(0, 3), 3.0, "LEGJENDA", Layers.Title, HA.Left, VA.Bottom, 0, true);
        double y = -2;
        void Row(string text, Action<Box> sw)
        {
            var b = new Box(0, y - 5, 10, y);
            sw(b);
            PlanSheet.LegendText(d, new P2(13, y - 2.5), text);
            y -= 7.5;
        }
        List<P2> R(Box b) => new() { b.Min, new P2(b.MaxX, b.MinY), b.Max, new P2(b.MinX, b.MaxY) };
        bool raft = views.Any(v => v.D.Raft);
        Row(raft ? "Radieri (pllaka e themelit)" : "Soletë", b => { d.Add(new Hatch(R(b), Layers.PlanSlab)); d.Add(new PLine(R(b), true, Layers.PlanEdge)); });
        Row("Kolona dhe mure të prera", b => { d.Add(new Hatch(R(b), Layers.PlanCut)); d.Add(new PLine(R(b), true, Layers.Concrete)); });
        if (views.Any(v => v.D.Fl.Cuts.Any(c => c.OnSlab)))
            Row("Kolonë mbi soletë (e transferuar, pa kolonë poshtë)", b =>
            {
                var q = new Box(b.Center.X - 2, b.MinY, b.Center.X + 2, b.MaxY);
                d.Add(new Hatch(R(q), Layers.PlanCut)); d.Add(new PLine(R(q), true, Layers.Concrete));
                d.L(q.Min, q.Max, Layers.Concrete); d.L(new P2(q.MinX, q.MaxY), new P2(q.MaxX, q.MinY), Layers.Concrete);
            });
        bool below = views.Any(v => v.D.Fl.Cuts.Any(c => c.Below));
        if (views.Any(v => v.D.Fl.Beams.Count > 0) || below)
            Row(below ? "Trarë, kolona dhe mure nën soletë (të fshehur)" : "Tra nën soletë (i fshehur)", b =>
            {
                var bb = new Box(b.MinX, b.MinY + 1.2, b.MaxX, b.MaxY - 1.2);
                d.Add(new Hatch(R(bb), Layers.PlanBeam));
                d.L(new P2(bb.MinX, bb.MinY), new P2(bb.MaxX, bb.MinY), Layers.PlanBeamEdge);
                d.L(new P2(bb.MinX, bb.MaxY), new P2(bb.MaxX, bb.MaxY), Layers.PlanBeamEdge);
            });
        if (views.Any(v => v.D.Cuts.Count > 0)) Row("Kufiri i zonave të rrjetës (këndi i shufrave ndryshon)", b => d.Add(new PLine(new List<P2> { new(b.MinX, b.Center.Y), new(b.MaxX, b.Center.Y) }, false, Layers.PlanLineDash, 0.35)));
        Row("Shufra përfaqësuese e pozicionit; këmba e palosur në plan", b =>
            d.Add(new PLine(new List<P2> { new(b.MinX, b.Center.Y + 1.8), new(b.MinX, b.Center.Y), new(b.MaxX, b.Center.Y) }, false, Layers.Bar)));
        Row("Shpërndarja: nga shufra e parë te e fundit", b =>
        {
            d.L(new P2(b.Center.X, b.MinY), new P2(b.Center.X, b.MaxY), Layers.BarThin);
            var t = new P2(0.5, 0.5);
            d.L(new P2(b.Center.X, b.MinY) - t, new P2(b.Center.X, b.MinY) + t, Layers.BarThin);
            d.L(new P2(b.Center.X, b.MaxY) - t, new P2(b.Center.X, b.MaxY) + t, Layers.BarThin);
            d.L(new P2(b.MinX, b.Center.Y), new P2(b.MaxX, b.Center.Y), Layers.Bar);
        });
        Row("Nr, sasia, Ø/hapi (cm), gjatësia (cm)", b =>
        {
            d.Add(new Circle(new P2(b.Center.X, b.Center.Y), BR, Layers.Bar));
            d.Add(new Text(new P2(b.Center.X, b.Center.Y), BR * 1.05, "3", Layers.Bar, HA.Center, VA.Middle));
        });
        if (views.Any(v => v.Sets.Any(s => s.Role == SlabSet.Extra)))
            Row(raft ? "Shtesë poshtë nën kolonë/mur, ndërmjet shufrave të rrjetës" : views.Any(v => v.D.Flat) ? "Shtesë sipër mbi kolonë/mur/tra, ndërmjet shufrave të rrjetës" : "Shtesë sipër mbi tra, ndërmjet shufrave të rrjetës", b =>
            {
                d.L(new P2(b.MinX, b.Center.Y), new P2(b.MaxX, b.Center.Y), Layers.Bar);
                d.Add(new Hatch(R(new Box(b.Center.X - 1, b.MinY, b.Center.X + 1, b.MaxY)), Layers.PlanBeam));
            });
        if (views.Any(v => v.Sets.Any(s => s.Role == SlabSet.Band)))
            Row("Brez poshtë nën kolonën e transferuar (gjerësia c + 2d)", b =>
            {
                d.Add(new Hatch(R(new Box(b.Center.X - 1.5, b.MinY, b.Center.X + 1.5, b.MaxY)), Layers.PlanCut));
                d.L(new P2(b.MinX, b.Center.Y - 0.6), new P2(b.MaxX, b.Center.Y - 0.6), Layers.Bar);
                d.L(new P2(b.MinX, b.Center.Y + 0.6), new P2(b.MaxX, b.Center.Y + 0.6), Layers.Bar);
            });
        if (views.Any(v => v.Sets.Any(s => s.Role == SlabSet.Integrity)))
            Row("Shufra integriteti poshtë, nëpër kolonë (EC2 9.4.1(3))", b =>
            {
                d.Add(new Hatch(R(new Box(b.Center.X - 1.5, b.MinY + 1, b.Center.X + 1.5, b.MaxY - 1)), Layers.PlanCut));
                d.L(new P2(b.MinX, b.Center.Y), new P2(b.MaxX, b.Center.Y), Layers.Bar);
            });
        if (views.Any(v => v.D.Fl.Cuts.Any(c => c.Head is not null)))
            Row("Kapitel / pllakë trashësimi nën soletë (KPn, e fshehur)", b =>
            {
                var q = new Box(b.Center.X - 1, b.Center.Y - 1, b.Center.X + 1, b.Center.Y + 1);
                d.Add(new Hatch(R(q), Layers.PlanCut)); d.Add(new PLine(R(q), true, Layers.Concrete));
                var o = new Box(b.MinX + 1.5, b.MinY, b.MaxX - 1.5, b.MaxY);
                foreach (var (u, w) in new[] { (o.Min, new P2(o.MaxX, o.MinY)), (new P2(o.MaxX, o.MinY), o.Max), (o.Max, new P2(o.MinX, o.MaxY)), (new P2(o.MinX, o.MaxY), o.Min) })
                    d.L(u, w, Layers.PlanBeamEdge);
            });
        if (views.Any(v => v.Sets.Any(s => s.Role == SlabSet.Drop)))
            Row("Rrjeta e poshtme e pllakës së trashësimit, këmbë lart (U)", b =>
            {
                d.Add(new PLine(R(new Box(b.MinX + 1, b.MinY, b.MaxX - 1, b.MaxY)), true, Layers.PlanBeamEdge));
                d.Add(new PLine(new List<P2> { new(b.MinX + 1.6, b.Center.Y + 1.8), new(b.MinX + 1.6, b.Center.Y), new(b.MaxX - 1.6, b.Center.Y), new(b.MaxX - 1.6, b.Center.Y + 1.8) }, false, Layers.Bar));
            });
        if (views.Any(Studs))
            Row("Kunjat kundër shpimit: shina me kunja me kokë (SHn)", b =>
            {
                d.Add(new Hatch(R(new Box(b.MinX, b.MinY + 1, b.MinX + 3, b.MaxY - 1)), Layers.PlanCut));
                d.L(new P2(b.MinX + 3, b.Center.Y), new P2(b.MaxX, b.Center.Y), Layers.BarThin);
                for (int i = 0; i < 3; i++) d.Add(new Circle(new P2(b.MinX + 4.5 + i * 2.2, b.Center.Y), 0.45, Layers.Bar, true));
            });
        if (views.Any(v => v.Sets.Any(s => s.Role == SlabSet.Trim)))
            Row("Shufra rreth hapjes", b =>
            {
                d.Add(new PLine(R(new Box(b.MinX + 2.5, b.MinY + 1, b.MaxX - 2.5, b.MaxY - 1)), true, Layers.PlanEdge));
                d.L(new P2(b.MinX, b.MinY + 0.4), new P2(b.MaxX, b.MinY + 0.4), Layers.Bar);
            });
        Row("Aksi i strukturës", b => d.L(new P2(b.MinX - 1, b.Center.Y), new P2(b.MaxX + 1, b.Center.Y), Layers.PlanGrid));
        return d;
    }

    static List<string> Notes(VkProject p, IReadOnlyList<ViewSpec> views, Urim r)
    {
        var i = p.Info; var cls = views.Select(v => v.D.Concrete).Where(c => c.Length > 0).DefaultIfEmpty(i.Concrete).Distinct().OrderBy(Eurocode.Fck).ToList(); r = r.With(cls[0]);
        bool raft = views.Any(v => v.D.Raft);
        var dias = views.SelectMany(v => v.Sets).Select(s => s.Dia).Distinct().OrderBy(x => x).ToList();
        var n = new List<string>
        {
            "Gjatësitë e shufrave dhe përmasat në cm, kuotat në m.",
            $"Betoni {string.Join(" / ", cls)}; çeliku {i.Steel}.",
            raft ? $"Shtresa mbrojtëse e radierit {Num.Cm5(i.CoverFoundation)} cm (poshtë dhe sipër)."
                 : $"Shtresa mbrojtëse e soletës {Num.Cm5(i.CoverSlab)} cm.",
            raft ? "Te skajet dhe te hapjet rrjeta e poshtme kthehet lart dhe e sipërmja poshtë: këmbët mbivendosen dhe mbyllin skajin (U, EC2 9.3.1.4)."
                 : "Rrjeta e poshtme dhe e sipërme shtrihen nga tra në tra; te skajet e lira dhe te hapjet shufrat mbyllen me këmbë (formë U). " +
                   "Rrjeta e sipërme kthehet poshtë te trarët anësorë dhe kalon mbi trarët e brendshëm me mbivendosje.",
            "Mbivendosja e shufrave (EC2 8.7): " + string.Join(", ", dias.Select(dd => $"Ø{dd:0} = {Num.Cm(Num.Up(r.Lap(dd), 50))} cm")) +
            ". Rreshtat mbi 12 m kanë shufra të plota 12 m; pritet vetëm shufra e parë ose e fundit dhe bashkimet e rreshtave fqinjë zhvendosen ≥ 1.3·l0.",
        };
        if (!raft)
        {
            n.Add("Shtesat e sipërme vendosen ndërmjet shufrave të rrjetës, të përqendruara mbi tra, 0.25·ln nga faqja në secilën anë.");
            var own = p.Loads is null ? new() : views.SelectMany(v => v.D.Panels).Distinct().ToList();
            if (own.Any(x => x.Load.Set || x.Load.Walls > 0)) n.Add("Ngarkesat sipas planit të ngarkesave (karakteristike, mbi peshën e soletës): " + string.Join("; ", own.GroupBy(x => (G: Math.Round(x.Load.G, 1), Q: Math.Round(x.Load.Q, 1))).OrderByDescending(g => g.Count()).Take(5).Select(g => $"G2 {Num.F(g.Key.G)} + Q {Num.F(g.Key.Q)} kN/m² ({string.Join(", ", g.Select(x => GridRef.Label(p, x.P.Pole)).Distinct().Take(4))}{(g.Count() > 4 ? " …" : "")})")) + ". pEd = 1.35G + 1.5Q.");
            else n.Add($"Ngarkesat: pesha e soletës + G2 = {Num.F(r.SlabG2)} kN/m², Q = {Num.F(r.SlabQ)} kN/m² (ballkone/tarraca {Num.F(r.SlabQOther)}); " +
                  "pEd = 1.35G + 1.5Q. Rrjeta minimale Ø8/20.");
            n.Add("Kalorësit Ø8–Ø10, 4 copë/m², mbajnë rrjetën e sipërme në vend gjatë betonimit.");
        }
        if (!raft)
        {
            // soleta pa trarë / transferuese: shënimet e katit (brezat te shtresa e poshtme, shpimi te e sipërmja)
            bool bot = views.Any(v => v.Layer == SlabLayer.Bottom), top = views.Any(v => v.Layer == SlabLayer.Top);
            foreach (var x in views.SelectMany(v => v.D.Notes).Distinct())
            {
                if (x.StartsWith("Brezi nën") && !bot) continue;
                if (x.StartsWith("Shpimi") && !top) continue;
                n.Add(x);
            }
        }
        else
        {
            // radieri: shtesat dhe shpimi te shtresa e poshtme, kalorësit te fleta që i ka në tabelë (e sipërmja X)
            bool bot = views.Any(v => v.Layer == SlabLayer.Bottom && !v.Split), top = views.Any(v => v.Layer == SlabLayer.Top && v.DirX), add = views.All(v => v.Add);
            if (add) n.RemoveAll(x => x.StartsWith("Te skajet"));
            foreach (var x in views.SelectMany(v => v.D.Notes).Distinct())
            {
                bool ex = x.StartsWith("Shtesat poshtë") || x.StartsWith("Shpimi");
                if (ex ? !bot : add) continue;
                if (x.StartsWith("Kalorësit") && !top) continue;
                n.Add(x);
            }
            if (add) n.Add("Rrjeta e poshtme (Ø dhe hapi te detaji) vendoset e para; shtesat në të njëjtën shtresë me shufrat e drejtimit të tyre.");
            else if (views.Any(v => v.Split && v.Layer == SlabLayer.Bottom)) n.Add($"Shtesat poshtë nën kolonat dhe muret dhe kontrolli i shpimit: fleta {SeeMark}.");
            if (!add) n.Add("Betoni i varfër C12/15 10 cm nën radier; hidroizolimi mbi të, i mbrojtur me llaç 5 cm (shih detajin e skajit).");
        }
        if (views.SelectMany(v => v.D.Cuts).Any()) n.Add("Shufrat ndjekin kolonat dhe akset e zonës së vet; te kufiri i zonave (vija e ndërprerë) shufrat që e presin më drejt kalojnë matanë me mbivendosjen l0 të plotë, shufrat e zonës tjetër nisin te kufiri.");
        return n;
    }

    // ======================================================================================================
    // fletët
    // ======================================================================================================

    static BarSchedule Schedule(IEnumerable<ViewSpec> views)
    {
        var vs = views.ToList();
        // të dy shtresat: numrat përsëriten, prandaj secila me tabelën e vet; përmbledhja nga të gjitha rreshtat
        if (vs.Select(v => v.Layer).Distinct().Count() > 1)
        {
            var all = new BarSchedule();
            foreach (var g in vs.GroupBy(v => v.Layer)) all.Rows.AddRange(Schedule(g).Rows);
            all.Summarize();
            return all;
        }
        int el = vs[0].D.Fl.Copies;
        var sch = SlabDesign.Schedule(vs.SelectMany(v => v.Sets), el);
        // kalorësit e radierit: te fleta e rrjetës së sipërme X
        if (vs.FirstOrDefault(v => v.Layer == SlabLayer.Top && v.DirX && v.D.Chair is not null) is { } cv)
        {
            var ch = cv.D.Chair!;
            sch.Rows.Add(new BarRow(ch.Nr, ch.Dia, "kalorës", BarRole.Long, ch.Length, ch.Count, el, ch.Sketch) { Note = "kalorës" });
            sch.Summarize();
        }
        return sch;
    }

    /// <summary>Fleta e detajit (skaji i radierit, shtesat, kapiteli) kur nuk ka vend pranë planeve: formati më i vogël horizontal që e mban.</summary>
    static Sheet? DetailSheet(VkProject p, Urim r, SlabFloorDesign fd, Drawing det, bool add)
    {
        var e = det.Extents;
        if (new[] { Formats.A3, Formats.A2H, Formats.A1 }.FirstOrDefault(f => e.W <= f.Area.W && e.H <= f.Area.H) is not { } fm) return null;
        var c = new Drawing { Blocks = true }; var a = fm.Area;
        c.Add(det, new P2(a.MinX + (a.W - e.W) / 2 - e.MinX, a.MinY + (a.H - e.H) / 2 - e.MinY));
        var sh = new Sheet
        {
            Format = fm, Content = c, Scales = string.Join(", ", det.Items.OfType<Text>().Where(t => t.S.StartsWith("SH. 1:")).Select(t => t.S[4..]).Distinct()),
            Title = (fd.Raft ? add ? "RADIERI: DETAJI I SHTESAVE NËN KOLONAT" : "RADIERI: DETAJI I SKAJIT DHE KALORËSIT" : "SOLETA: DETAJET E KOKAVE TË KOLONAVE") + $" {Where(fd.Fl)}",
        };
        sh.Owners.Add(Owner(fd)); sh.Lone = det;
        sh.Notes.Add($"Betoni {(fd.Concrete.Length > 0 ? fd.Concrete : p.Info.Concrete)}, çeliku {p.Info.Steel}; shtresa mbrojtëse {Num.Cm5(fd.Raft ? p.Info.CoverFoundation : p.Info.CoverSlab)} cm.");
        sh.Notes.Add("Hekurat me numrat e tyre janë te fletët e rrjetave të këtij kati.");
        return sh;
    }

    /// <summary>Një fletë: pamjet, tabelat e hekurit në kolona, legjenda, çelësi, përmbledhja, tabela e shpimit dhe detaji.</summary>
    sealed record Page(List<ViewSpec> G, List<List<(BarSchedule S, string T, int From, int N)>> Cols, Drawing Leg, Drawing Key, Drawing Sum, Drawing? Pt, bool PtDown, Drawing? Det)
    {
        /// <summary>Vazhdimi i tabelës në kolona të shkurtra nën plan, kur kolona djathtas mbushet (fleta mbetet më e vogël).</summary>
        public List<Drawing> Under { get; init; } = new();
    }
    /// <param name="Below">Tabelat, përmbledhja, legjenda dhe çelësi në një brez nën planin (ndërtesa e gjatë dhe e ngushtë), jo djathtas tij.</param>
    /// <param name="Under">Tabela nis djathtas planit dhe vazhdon nën të.</param>
    sealed record Try(SheetFormat F, Arr N, List<Page> Plans, double SideW, bool Below, bool Under = false);

    /// <summary>
    /// Vendosja e fletëve K-S / K-TH: planet 1:100 me tabelën, përmbledhjen, legjendën dhe çelësin e kuotave djathtas. Sa pamje bien
    /// në një fletë (X e Y të së njëjtës shtresë, ose të katërta të katit) dhe formati zgjidhen që letra gjithsej të jetë më e
    /// vogla: A2 ose A1 (si K-SP); A0 vetëm kur plani nuk nxë në A1.
    /// </summary>
    static List<(Sheet S, bool Raft)> Layout(VkProject p, Urim r, List<SlabFloorDesign> designs, SheetPick pk, out Common? common,
                                              Common? fix = null, bool crop = false, bool add = false, Common? least = null)
    {
        common = null;
        var res = new List<(Sheet, bool)>();
        // pamjet: për çdo kat, shtresë dhe drejtim
        var specs = new List<ViewSpec>();
        foreach (var fd in designs)
        {
            bool split = OwnExtras(fd, r);
            if (add) { specs.Add(new ViewSpec(fd, SlabLayer.Bottom, true, fd.Sets.Where(IsRaftExtra).ToList(), Add: true)); continue; }
            foreach (var layer in new[] { SlabLayer.Bottom, SlabLayer.Top })
            {
                if (OnePlan(fd, layer, r)) { specs.Add(new ViewSpec(fd, layer, true, fd.Sets.Where(s => s.Layer == layer).ToList(), Both: true)); continue; }
                foreach (bool x in new[] { true, false })
                {
                    var sets = fd.Sets.Where(s => s.Layer == layer && s.DirX == x && !(split && IsRaftExtra(s))).ToList();
                    if (sets.Count > 0) specs.Add(new ViewSpec(fd, layer, x, sets, Split: split));
                }
            }
        }
        if (specs.Count == 0) return res;
        var fls = designs.Select(d => d.Fl).ToList();
        var scales = PlanSheet.Scales.Where(s => s >= r.PlanScale).ToList();
        if (scales.Count == 0) scales.Add(r.PlanScale);
        if (pk.View is int vs) scales = new List<int> { vs };
        // pllaka e vogël: katër pamjet bashkë në një A2, sa më të mëdha
        bool patch = designs.All(d => d.Patch); if (patch && pk.View is null) scales = new List<int> { 25, 50 }.Concat(scales).ToList();
        if (fix is not null) scales = new List<int> { fix.Scale };
        // grupet e fletës: dy pamje (X, Y) të së njëjtës shtresë, ose një
        List<List<ViewSpec>> Groups(int n) => n == 1 ? specs.Select(s => new List<ViewSpec> { s }).ToList()
            : n > 2 ? specs.GroupBy(s => s.D).SelectMany(g => g.Chunk(n).Select(c => c.ToList())).ToList()
            : specs.GroupBy(s => (s.D, Layer: s.Both ? SlabLayer.Bottom : s.Layer, s.Both)).SelectMany(g => g.Chunk(2).Select(c => c.ToList())).ToList();
        int perFloor = specs.GroupBy(s => s.D).Max(g => g.Count());
        // radieri: deri dy pamje për fletë (shtesat dhe tabela e shpimit kërkojnë vend); kati i soletës edhe të katërta
        var arrs = new List<Arr> { new(1, 1) };
        if (specs.Count > 1) arrs.AddRange(new Arr[] { new(1, 2), new(2, 1) });
        if (perFloor > 2 && !designs.Any(d => d.Raft)) arrs.AddRange(new Arr[] { new(2, 2), new(1, 4), new(4, 1) });
        if (fix is not null) arrs = new List<Arr> { fix.N }; var all = arrs;
        var empty = Blocks.BarTable(new BarSchedule(), "TABELA E HEKURIT", "kat").Extents;
        var one = new BarSchedule(); one.Rows.Add(new BarRow(1, 8, "drejt", BarRole.Long, 1000, 1, 1, new List<P2> { new(0, 0), new(0, 1000) }));
        double tableW = Blocks.BarTable(one, "TABELA E HEKURIT", "kat").Extents.W;
        double head = empty.H, rowH = 9.5;

        var details = designs.Select(fd => (fd, Det: add ? ExtraDetail(p, fd, r) : fd.Raft ? RaftDetail(p, fd, r) : HeadDetail(p, fd, r))).Where(x => x.Det is not null).ToDictionary(x => x.fd, x => x.Det);
        foreach (int sc in scales)
        {
            var fr = fix?.Frame ?? PlanSheet.CommonFrame(p, fls, sc, r, compact: true, crop: crop);
            // pamjet janë të pavarura: vizatohen paralelisht
            var made = new Drawing[specs.Count];
            Parallel.For(0, specs.Count, i => made[i] = View(p, specs[i], sc, r, fr));
            var views = new Dictionary<ViewSpec, Drawing>(ReferenceEqualityComparer.Instance);
            for (int i = 0; i < specs.Count; i++) views[specs[i]] = made[i];
            var u = fix?.U ?? Box.Empty;
            if (fix is null) foreach (var v in made) u.Add(v.Extents);
            // provat: A2 dhe A1 krahasohen sipas letrës gjithsej (në barazim formati më i vogël); A0 vetëm kur s'nxë në to
            var tries = new List<Try>(); bool whole = patch && sc < 100 && fix is null && pk.View is null;
            var stages = fix is not null ? new[] { new[] { fix.F } } : pk.Format is { } ff ? new[] { new[] { ff } } : whole ? new[] { new[] { Formats.A3, Formats.A2H } } : new[] { new[] { Formats.A2H, Formats.A1 }, new[] { Formats.A0 } }; if (whole) arrs = specs.Count > 2 ? new() { new(2, 2), new(4, 1), new(3, 1) } : specs.Count == 2 ? new() { new(1, 2), new(2, 1) } : new() { new(1, 1) }; else if (patch && fix is null) arrs = all;
            foreach (var stage in stages)
            {
                foreach (var f in stage) foreach (var n in arrs) foreach (bool bl in fix is not null ? new[] { fix.Below } : new[] { false, true }) if (fix is not { Under: true } && (bl ? PlanBelow(f, n) : Plan(f, n)) is { } t) tries.Add(t);
                foreach (var f in stage) foreach (var n in arrs) if (fix is null or { Under: true } && Plan(f, n, true) is { } t) tries.Add(t);
                if (tries.Count > 0) break;
            }
            if (tries.Count == 0) continue;
            var best = tries.OrderBy(t => Math.Round(t.Plans.Count * t.F.W * t.F.H / 1e6, 2)).ThenBy(t => t.F.W).ThenBy(t => t.Under).ThenBy(t => t.Below).ThenBy(t => t.N.Cols).First();
            if (fix is { Below: false } && best.SideW > fix.SideW + 0.01) return res;      // tabela u zgjerua: planet do zhvendoseshin
            if (best.Below) DrawBelow(best, ref common); else Draw(best, ref common);
            // detaji që nuk nxuri pranë asnjë plani del në fletën e vet (më e vogla që e mban), jo të humbasë
            foreach (var fd in designs)
                if (details.GetValueOrDefault(fd) is { } dt && best.Plans.Where(x => x.G[0].D == fd).All(x => x.Det is null) && DetailSheet(p, r, fd, dt, add) is { } ds)
                    res.Insert(res.FindLastIndex(x => x.Item1.Owners.Contains(Owner(fd))) + 1, (ds, fd.Raft));
            return res;

            // Vendosja e provuar: kolona djathtas për çdo fletë (tabelat në kolona sa duhet) dhe gjerësia e përbashkët, null kur nuk nxë.
            // under: një kolonë tabele djathtas; rreshtat që s'nxënë vazhdojnë në kolona të shkurtra nën plan (bashkë me shpimin).
            Try? Plan(SheetFormat f, Arr n, bool under = false)
            {
                var a = f.Area;
                double ph = n.Rows * u.H + Gap * (n.Rows - 1), pw = n.Cols * u.W + Gap * (n.Cols - 1), hu = a.H - ph - Gap;
                if (ph + (least?.Down ?? 0) > a.H || pw > a.W || under && hu < head + 5 * rowH) return null;
                var plans = new List<Page>();
                double sideW = fix?.SideW ?? least?.SideW ?? 0;
                foreach (var g in Groups(n.N))
                {
                    if (!TitleBlock.NotesFit(f, Notes(p, g, r)) && f != Formats.A0 && pk.Format is null) return null;
                    var sch = Schedule(g); var tabs = Tabs(g, sch);
                    var leg = Legend(g); var key = PlanSheet.LevelKey(p, new[] { g[0].D.Fl }); var sum = Blocks.SummaryTable(sch);
                    var pt = PunchTable(g, under ? hu : double.MaxValue);
                    if (under && pt is null && PunchTable(g) is not null) return null;
                    // tabela e shpimit nën plan kur ka vend (fleta nuk zmadhohet); përndryshe në kolonën djathtas
                    bool ptDown = pt is not null && ph + Gap + pt.Extents.H <= a.H && pt.Extents.W <= pw;
                    // detaji i kapitelit/pllakës nën plan, pranë tabelës së shpimit, kur nxë
                    var det = details.GetValueOrDefault(g[0].D);
                    if (det is not null && ph + Gap + det.Extents.H > a.H) det = null;
                    double below = key.Extents.H + Gap + leg.Extents.H + Gap + sum.Extents.H + Gap + (pt is null || ptDown ? 0 : pt.Extents.H + Gap);
                    if ((under ? Side(tabs, a.H - below, hu) : Columns(tabs, a.H - below, a.H)) is not { } cols) return null;
                    // tabela e shpimit më e gjerë se kolona e fundit: kolonat majtas saj mbarojnë mbi të, ose kolona e fundit zgjerohet
                    double wide = 0;
                    if (pt is not null && !ptDown && cols.Count > 1 && pt.Extents.W > tableW)
                    {
                        double High(List<(BarSchedule S, string T, int From, int N)> c) => c.Sum(q => Blocks.BarTable(q.S, q.T, "kat", q.From, q.N).Extents.H) + (c.Count - 1) * Gap;
                        bool Free(List<List<(BarSchedule S, string T, int From, int N)>> l) => l.SkipLast(1).Select((c, i) => (c, Off: (l.Count - 1 - i) * (tableW + Gap))).All(z => z.Off >= pt.Extents.W + Gap || High(z.c) <= a.H - below + 0.01);
                        if (!Free(cols)) { if (Columns(tabs, a.H - below, a.H - below) is { } even && even.Count == cols.Count && Free(even)) cols = even; else wide = pt.Extents.W - tableW; }
                    }
                    var down = under ? cols.Skip(1).Select(c => PileSheet.Stack(Gap, c.Select(q => Blocks.BarTable(q.S, q.T, "kat", q.From, q.N)).ToArray())).ToList() : new();
                    if (under) { cols = cols.Take(1).ToList(); if (down.Count > 0) det = null; }
                    double w = Math.Max(Math.Max(leg.Extents.W, key.Extents.W), Math.Max(sum.Extents.W, cols.Count * tableW + (cols.Count - 1) * Gap + wide));
                    if (pt is not null && !ptDown) w = Math.Max(w, pt.Extents.W);
                    sideW = Math.Max(sideW, w);
                    plans.Add(new Page(g, cols, leg, key, sum, pt, ptDown, det) { Under = down });
                }
                if (pw + Gap + sideW > a.W) return null;
                double availW = a.W - sideW - Gap;
                if (plans.Any(x => (x.PtDown ? x.Pt!.Extents.W + Gap : 0) + x.Under.Sum(b => b.Extents.W + Gap) - Gap > availW)) return null;
                // detaji nxë nën plan (pas tabelës së shpimit) brenda gjerësisë së lirë?
                for (int i = 0; i < plans.Count; i++)
                    if (plans[i].Det is { } dt && (plans[i].PtDown ? plans[i].Pt!.Extents.W + 2 * Gap : 0) + dt.Extents.W > availW)
                        plans[i] = plans[i] with { Det = null };
                return new Try(f, n, plans, sideW, false, under);
            }

            // Kolona djathtas plot, pastaj kolona të shkurtra (deri 6) nën plan.
            List<List<(BarSchedule S, string T, int From, int N)>>? Side(List<(BarSchedule S, string T)> tabs, double hSide, double hUnder)
            {
                for (int nc = 1; nc <= 7; nc++) if (Fill(tabs, Enumerable.Range(0, nc).Select(i => i == 0 ? hSide : hUnder).ToArray()) is { } cols) return cols;
                return null;
            }

            // të dy shtresat në një fletë: numrat fillojnë nga 1 në secilën, prandaj dy tabela
            List<(BarSchedule S, string T)> Tabs(List<ViewSpec> g, BarSchedule all)
            {
                var lay = g.Select(v => v.Layer).Distinct().ToList();
                return lay.Count == 1 ? new() { (all, "TABELA E HEKURIT") } : lay.Select(l => (Schedule(g.Where(v => v.Layer == l)), $"TABELA – {LayerName(l)}")).ToList();
            }

            // Brezi nën plan: tabelat nga e majta, detaji dhe shpimi, në fund përmbledhja, legjenda dhe çelësi në cepin poshtë djathtas.
            Try? PlanBelow(SheetFormat f, Arr n)
            {
                if (least is not null) return null;
                var a = f.Area;
                double ph = n.Rows * u.H + Gap * (n.Rows - 1), pw = n.Cols * u.W + Gap * (n.Cols - 1), hb = a.H - ph - 2 * Gap;
                if (pw > a.W || hb < 60) return null;
                var plans = new List<Page>();
                foreach (var g in Groups(n.N))
                {
                    if (!TitleBlock.NotesFit(f, Notes(p, g, r)) && f != Formats.A0 && pk.Format is null) return null;
                    var sch = Schedule(g);
                    if (Columns(Tabs(g, sch), hb, hb) is not { } cols) return null;
                    var pg = new Page(g, cols.Where(c => c.Count > 0).ToList(), Legend(g), PlanSheet.LevelKey(p, new[] { g[0].D.Fl }), Blocks.SummaryTable(sch), PunchTable(g), true, details.GetValueOrDefault(g[0].D));
                    if (pg.Det is { } dt && (dt.Extents.H > hb || Strip(pg, hb) is not { } w1 || w1 > a.W)) pg = pg with { Det = null };
                    if (pg.Pt is { } pt && pt.Extents.H > hb || Strip(pg, hb) is not { } w || w > a.W) return null;
                    plans.Add(pg);
                }
                return new Try(f, n, plans, 0, true);
            }

            // Blloqet fundore të brezit: përmbledhja + legjenda + çelësi në një kolonë, ose çelësi më vete.
            List<List<Drawing>>? Tail(Page g, double hb)
            {
                double hs = g.Sum.Extents.H, hl = g.Leg.Extents.H, hk = g.Key.Extents.H;
                if (hs + hl + hk + 2 * Gap <= hb) return new() { new() { g.Sum, g.Leg, g.Key } };
                if (hs + hl + Gap <= hb && hk <= hb) return new() { new() { g.Sum, g.Leg }, new() { g.Key } };
                if (hl <= hb && hs + hk + Gap <= hb) return new() { new() { g.Leg }, new() { g.Sum, g.Key } };
                return Math.Max(hs, Math.Max(hl, hk)) <= hb ? new() { new() { g.Sum }, new() { g.Leg }, new() { g.Key } } : null;
            }

            double? Strip(Page g, double hb)
            {
                if (Tail(g, hb) is not { } tail) return null;
                double w = g.Cols.Count * (tableW + Gap) + tail.Sum(c => c.Max(b => b.Extents.W)) + Gap * (tail.Count - 1);
                if (g.Pt is { } pt) w += pt.Extents.W + Gap;
                if (g.Det is { } dt) w += dt.Extents.W + Gap;
                return w;
            }

            void DrawBelow(Try t, ref Common? cm)
            {
                var a = t.F.Area; var n = t.N;
                double ph = n.Rows * u.H + Gap * (n.Rows - 1), pw = n.Cols * u.W + Gap * (n.Cols - 1), hb = a.H - ph - 2 * Gap;
                double x = a.MinX + Math.Max(0, (a.W - pw) / 2) - u.MinX;
                cm = new Common(t.F, sc, n, 0, u, 0, fr, true);
                foreach (var pl in t.Plans)
                {
                    var c = new Drawing { Blocks = true };
                    for (int j = 0; j < pl.G.Count; j++) c.Add(views[pl.G[j]], new P2(x + j % n.Cols * (u.W + Gap), a.MaxY - j / n.Cols * (u.H + Gap) - u.MaxY));
                    double yt = a.MaxY - ph - 2 * Gap, xl = a.MinX;
                    void Put(Drawing b, double x0, double y0) { var e = b.Extents; c.Add(b, new P2(x0 - e.MinX, y0 - e.MaxY)); }
                    foreach (var col in pl.Cols)
                    {
                        double yy = yt;
                        foreach (var q in col) { var tb = Blocks.BarTable(q.S, q.T, "kat", q.From, q.N); Put(tb, xl, yy); yy -= tb.Extents.H + Gap; }
                        xl += tableW + Gap;
                    }
                    foreach (var b in new[] { pl.Pt, pl.Det }) if (b is not null) { Put(b, xl, yt); xl += b.Extents.W + Gap; }
                    double xr = a.MaxX;
                    foreach (var col in Enumerable.Reverse(Tail(pl, hb)!))
                    {
                        double w = col.Max(b => b.Extents.W), yy = yt;
                        foreach (var b in col)
                        {
                            // çelësi i kuotave gjithmonë në cepin poshtë djathtas
                            if (b == pl.Key) { var e = b.Extents; c.Add(b, new P2(a.MaxX - e.MaxX, a.MinY - e.MinY)); continue; }
                            Put(b, xr - w, yy); yy -= b.Extents.H + Gap;
                        }
                        xr -= w + Gap;
                    }
                    Emit(t, pl, c);
                }
            }

            void Emit(Try t, Page pl, Drawing c)
            {
                var g0 = pl.G[0]; var ls = pl.G.Select(v => v.Layer).Distinct().ToList();
                var sh = new Sheet
                {
                    Format = t.F, Content = c, Scales = $"1:{sc}",
                    Title = g0.Add ? ViewTitle(g0) : $"{What(g0.D)} {Where(g0.D.Fl)}: {(ls.Count > 1 ? "RRJETA E POSHTME DHE E SIPËRME" : LayerName(g0.Layer))}" + (pl.G.Count == 1 ? g0.Both ? ", DREJTIMET X DHE Y" : $", DREJTIMI {(g0.DirX ? "X" : "Y")}" : ""),
                };
                sh.Owners.Add(Owner(g0.D));
                sh.Notes.AddRange(Notes(p, pl.G, r));
                foreach (var wn in pl.G.SelectMany(v => v.D.Warnings).Distinct()) sh.Warnings.Add(wn);
                if (sc != r.PlanScale && pk.View is null && !patch) sh.Warnings.Add($"Plani nuk nxë në {(pk.Format ?? Formats.A0).Name} në 1:{r.PlanScale}: u vizatua në 1:{sc}.");
                res.Add((sh, g0.D.Raft));
            }

            // Tabelat në kolona: kolona e fundit (djathtas) mbi përmbledhjen, të tjerat majtas saj në gjithë lartësinë; null kur s'ka vend.
            List<List<(BarSchedule S, string T, int From, int N)>>? Columns(List<(BarSchedule S, string T)> tabs, double hLast, double hFull)
            {
                for (int nc = 1; nc <= 4; nc++) if (Fill(tabs, Enumerable.Range(0, nc).Select(i => i == nc - 1 ? hLast : hFull).ToArray()) is { } cols) return cols;
                return null;
            }

            // Rreshtat mbushin kolonat me radhë sipas lartësive të dhëna; kolona e fundit mund të mbetet pa tabelë (aty rrinë përmbledhja dhe legjenda).
            List<List<(BarSchedule S, string T, int From, int N)>>? Fill(List<(BarSchedule S, string T)> tabs, double[] hs)
            {
                var cols = hs.Select(_ => new List<(BarSchedule S, string T, int From, int N)>()).ToList();
                int c = 0; double left = hs[0];
                foreach (var (sch, title) in tabs)
                {
                    int at = 0;
                    while (at < sch.Rows.Count)
                    {
                        double gap = cols[c].Count > 0 ? Gap : 0;
                        int can = 0, rest = sch.Rows.Count - at; double room = left - gap - head + 1e-6; while (can < rest && Blocks.RowH(sch.Rows[at + can], rowH) is var q && q <= room) { room -= q; can++; }
                        // jo bisht me 1–2 rreshta në fund të kolonës
                        if (can < Math.Min(3, rest))
                        {
                            if (++c >= hs.Length) return null;
                            left = hs[c];
                            continue;
                        }
                        int take = Math.Min(can, rest);
                        if (rest - take is > 0 and < 3 && take >= 6) take -= 3 - (rest - take);
                        cols[c].Add((sch, at == 0 ? title : title + " (vazhdim)", at, take));
                        left -= gap + head + sch.Rows.Skip(at).Take(take).Sum(q => Blocks.RowH(q, rowH)); at += take;
                    }
                }
                return cols;
            }

            void Draw(Try t, ref Common? cm)
            {
                var a = t.F.Area; var n = t.N;
                double ph = n.Rows * u.H + Gap * (n.Rows - 1), pw = n.Cols * u.W + Gap * (n.Cols - 1), sideW = t.SideW, availW = a.W - sideW - Gap;
                double x = a.MinX + Math.Max(0, (availW - pw) / 2) - u.MinX;
                // planet në të njëjtin vend në të gjitha fletët: blloku plan + tabela e shpimit poshtë tij (më e larta) në qendër
                double down = t.Plans.Select(x => Math.Max(Math.Max(x.PtDown ? x.Pt!.Extents.H + Gap : 0, x.Det is null ? 0 : x.Det.Extents.H + Gap), x.Under.Select(b => b.Extents.H + Gap).DefaultIfEmpty(0).Max())).DefaultIfEmpty(0).Max();
                if (fix is not null) { if (down > fix.Down + 0.01) return; down = fix.Down; } else if (least is not null) down = Math.Max(down, least.Down);
                cm = new Common(t.F, sc, n, sideW, u, down, fr, false, t.Under);
                double yTop = a.MaxY - Math.Max(0, (a.H - ph - down) / 2);
                foreach (var pl in t.Plans)
                {
                    var c = new Drawing { Blocks = true };
                    // X majtas ose sipër, Y pas saj; kur janë të katërta: sipër rrjeta e poshtme, poshtë e sipërmja
                    for (int j = 0; j < pl.G.Count; j++) c.Add(views[pl.G[j]], new P2(x + j % n.Cols * (u.W + Gap), yTop - j / n.Cols * (u.H + Gap) - u.MaxY));
                    // kolona djathtas, nga poshtë: çelësi, legjenda, përmbledhja, tabela
                    double sx = a.MaxX - sideW, sr = sx + (pl.Cols.Count - 1) * (tableW + Gap);
                    var ke = pl.Key.Extents; var le = pl.Leg.Extents; var se = pl.Sum.Extents;
                    if (sr + Math.Max(le.W, se.W) > a.MaxX + 0.5) sr = a.MaxX - Math.Max(le.W, se.W);
                    c.Add(pl.Key, new P2(a.MaxX - ke.MaxX, a.MinY - ke.MinY));
                    double y = a.MinY + ke.H + Gap;
                    c.Add(pl.Leg, new P2(sr - le.MinX, y - le.MinY)); y += le.H + Gap;
                    c.Add(pl.Sum, new P2(sr - se.MinX, y - se.MinY)); y += se.H + Gap;
                    double tw = pl.Under.Sum(b => b.Extents.W + Gap) - (pl.Under.Count > 0 ? Gap : 0), pg = pl.Under.Count > 0 ? Gap : 2 * Gap;
                    double rowW = (pl.Pt is not null && pl.PtDown ? pl.Pt.Extents.W + pg : 0) + (pl.Det?.Extents.W ?? 0) + tw;
                    double dx = Math.Min(x + u.MinX, a.MinX + availW - rowW);
                    if (pl.Pt is not null && pl.PtDown) { var pe = pl.Pt.Extents; c.Add(pl.Pt, new P2(dx - pe.MinX, yTop - ph - Gap - pe.MaxY)); dx += pe.W + pg; }
                    foreach (var b in pl.Under) { var be = b.Extents; c.AddNested(b, new P2(dx - be.MinX, yTop - ph - Gap - be.MaxY)); dx += be.W + Gap; }
                    if (pl.Det is not null) { var de = pl.Det.Extents; c.Add(pl.Det, new P2(dx - de.MinX, yTop - ph - Gap - de.MaxY)); }
                    if (pl.Pt is not null && !pl.PtDown) { var pe = pl.Pt.Extents; c.Add(pl.Pt, new P2(Math.Min(sr, a.MaxX - pe.W) - pe.MinX, y - pe.MinY)); y += pe.H + Gap; }
                    for (int col = 0; col < pl.Cols.Count; col++)
                    {
                        bool last = col == pl.Cols.Count - 1;
                        var ts = pl.Cols[col].Select(q => Blocks.BarTable(q.S, q.T, "kat", q.From, q.N)).ToList();
                        double hh = ts.Sum(q => q.Extents.H) + (ts.Count - 1) * Gap;
                        double yy = last ? y + hh : a.MaxY;
                        foreach (var tb in ts)
                        {
                            var te = tb.Extents;
                            c.Add(tb, new P2((last ? sr : sx + col * (tableW + Gap)) - te.MinX, yy - te.MaxY));
                            yy -= te.H + Gap;
                        }
                    }
                    Emit(t, pl, c);
                }
            }
        }
        if (fix is not null) return res;
        // asgjë nuk nxë: A0, një pamje për fletë, me paralajmërim
        int sb = scales[^1];
        var fb = pk.Format ?? Formats.A0;
        var frb = PlanSheet.CommonFrame(p, fls, sb, r, compact: true, crop: crop);
        var aa = fb.Area;
        foreach (var s in specs)
        {
            var v = View(p, s, sb, r, frb); var e = v.Extents;
            var c = new Drawing { Blocks = true }; c.Add(v, new P2(aa.MinX - e.MinX, aa.MaxY - e.MaxY));
            var sh = new Sheet { Format = fb, Content = c, Scales = $"1:{sb}", Title = ViewTitle(s) };
            sh.Notes.AddRange(Notes(p, new[] { s }, r));
            sh.Owners.Add(Owner(s.D));
            sh.Warnings.Add(pk.Any ? $"Zgjedhja me dorë ({pk.Text}) nuk e nxë planin me tabelën – zgjidh një format më të madh, shkallë më të vogël ose Auto."
                                   : $"Plani dhe tabela nuk nxënë as në A0 në 1:{sb}.");
            res.Add((sh, s.D.Raft));
        }
        return res;
    }
}
