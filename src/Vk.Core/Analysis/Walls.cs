using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>Lloji i murit për armimin dhe fletët.</summary>
public enum WallKind
{
    /// <summary>Mur sizmik (diafragmë) i lirë, drejt ose në formë L/T.</summary>
    Seismic,
    /// <summary>Muret e kafazit të ashensorit (bërthama).</summary>
    Core,
    /// <summary>Mur perimetral i bazamentit (podrumit) që mban dheun.</summary>
    Basement,
}

/// <summary>Hapja në një kat të murit, në koordinatat e murit: u përgjatë aksit, z absolute (mm).</summary>
public sealed record WallOpening(double U0, double U1, double Z0, double Z1, string Kind)
{
    public double Width => U1 - U0;
    public double Height => Z1 - Z0;
    public bool IsDoor => Kind == "derë";
}

/// <summary>
/// Kolona që zë trashësinë e murit në një kat: faqet e saj përgjatë murit (U0, U1) dhe pingul me të (V0, V1, në koordinatat e murit).
/// Aty skajin e mban kolona: muri nuk bën koloncinë.
/// </summary>
/// <param name="Square">Faqet e kolonës janë paralele me murin (V0 dhe V1 vlejnë si faqe).</param>
public sealed record WallColumn(Element El, double U0, double U1, double V0, double V1, bool Square)
{
    public double Length => U1 - U0;
    public string Label => $"{(El.Mark.Length > 0 ? El.Mark : "kolonë")} {(Section.Of(El) is { Kind: ShapeKind.Circle } c ? $"Ø{Num.F(c.D / 10)}" : $"{Num.F(El.B / 10)}x{Num.F(El.H / 10)}")}";
}

/// <summary>Një kat i murit: shtrirja përgjatë aksit, trashësia, hapjet dhe armimi.</summary>
public sealed class WallStorey
{
    /// <summary>Elementet e modelit që e formojnë (Revit: një mur; MIDAS: disa pllaka).</summary>
    public List<Element> Els { get; } = new();
    public Element El => Els[0];
    public double Z0 { get; init; }
    public double Z1 { get; init; }
    public string BaseName { get; set; } = "";
    public string TopName { get; set; } = "";
    /// <summary>Shtrirja përgjatë aksit të murit (mm, nga origjina e vijës).</summary>
    public double U0 { get; set; }
    public double U1 { get; set; }
    public double T { get; set; }
    /// <summary>Zhvendosja e aksit të katit pingul me aksin e murit (+ sipas N), kur trashësia ndryshon me një faqe në vijë.</summary>
    public double Off { get; set; }
    /// <summary>Trashësia e soletës lart (mm).</summary>
    public double SlabDepth { get; set; }
    /// <summary>Ku është soleta lart: +1 vetëm nga +N, −1 vetëm nga −N, 0 nga të dyja anët (ose e panjohur).</summary>
    public int SlabSide { get; set; }
    /// <summary>Muri kundër dheut: lart e prek të paktën një soletë (false: maja e lirë ose pus); te muret e tjera nuk matet.</summary>
    public bool Held { get; set; } = true;
    public List<WallOpening> Openings { get; } = new();
    /// <summary>Kolonat që muri takon në këtë kat, sipas u (bosh kur rregulli është i fikur).</summary>
    public List<WallColumn> Columns { get; } = new();
    /// <summary>
    /// Kolona ku mbaron skaji e (0 fillimi, 1 fundi) i murit; null kur skaji është i lirë ose i lidhur me një mur tjetër pa kolonë.
    /// Copa e murit përtej kolonës që mbetet nën 10 cm nuk numërohet; te qoshja matet nga faqja e murit tjetër.
    /// </summary>
    public WallColumn? ColumnEnd(int e)
    {
        if (Columns.Count == 0) return null;
        // vija e murit te modeli mund ta kalojë qoshen: skaji i vërtetë është te takimi i akseve
        double u = e == 0 ? U0 : U1, lim = 100 + (Ends[e] is { } j ? j.Other.Base.T / 2 : 0);
        if (Ends[e] is { Kind: "L" } n && !double.IsNaN(n.Node)) u = e == 0 ? Math.Max(u, n.Node) : Math.Min(u, n.Node);
        var c = e == 0 ? Columns[0] : Columns[^1];
        return (e == 0 ? c.U0 - u : u - c.U1) < lim ? c : null;
    }
    /// <summary>
    /// Muri me të cilin lidhet skaji 0 (U0) dhe 1 (U1) në këtë kat; null = skaj i lirë. Lidhja ndryshon nga kati në kat: muri që në bodrum
    /// vazhdon deri te një tjetër, sipër mund të mbarojë te një qoshe tjetër.
    /// </summary>
    public WallJoint?[] Ends { get; } = new WallJoint?[2];
    /// <summary>Armimi i katit (Revit, rregullat VK ose me dorë).</summary>
    public List<RebarSet> Bars { get; } = new();
    public double Height => Z1 - Z0;
    public double Length => U1 - U0;
}

/// <summary>
/// Lidhja e murit me një mur tjetër në plan: qoshe (L), T, kryq (+) ose vazhdim në të njëjtën vijë me trashësi tjetër (I). OtherU: te End 0/1 vendi përgjatë murit tjetër;
/// te End = −1 vendi përgjatë këtij muri ku e takon ose e kalon tjetri.
/// </summary>
public sealed record WallJoint(int End, WallStack Other, double OtherU, string Kind)
{
    /// <summary>0 = fillimi (U0), 1 = fundi (U1), −1 = në trup (muri tjetër takon këtë në mes).</summary>
    public bool AtStart => End == 0;
    /// <summary>u përgjatë këtij muri ku akset e të dy mureve priten (NaN te harqet dhe te "+").</summary>
    public double Node { get; init; } = double.NaN;
}

/// <summary>Muri i plotë në një vijë plani: katet njëri mbi tjetrin, nga themeli deri lart.</summary>
public sealed class WallStack
{
    public string Id { get; set; } = "";
    /// <summary>Origjina e vijës (u = 0) dhe drejtimi i aksit.</summary>
    public P2 O { get; init; }
    public P2 U { get; init; }
    public P2 N => U.Perp;
    /// <summary>Muri me hark: boshti i lakuar; u matet përgjatë tij (O dhe U: skaji i parë dhe korda).</summary>
    public CurveAxis? Axis { get; init; }
    /// <summary>Drejtimi i murit te u (te muri i drejtë gjithnjë U).</summary>
    public P2 Dir(double u) => Axis?.Dir(u) ?? U;
    public List<WallStorey> Storeys { get; } = new();
    /// <summary>Elementet e modelit nga të cilat përbëhet muri, në të gjitha katet: betoni i llogaritjes është klasa më e ulët e tyre.</summary>
    public IEnumerable<Element> Els => Storeys.SelectMany(t => t.Els);
    /// <summary>Klasat e betonit të ndryshme nga ajo e projektit (përndryshe bosh).</summary>
    public string Concrete { get; set; } = "";
    public WallKind Kind { get; set; } = WallKind.Seismic;
    public string Mark { get; set; } = "";
    /// <summary>Vendndodhja sipas akseve: "A/1–4".</summary>
    public string Where { get; set; } = "";
    public int Assembly { get; set; } = -1;
    public List<WallJoint> Joints { get; } = new();
    /// <summary>Themeli/radieri poshtë (ose soleta, kur muri fillon mbi soletë).</summary>
    public Element? Foundation { get; set; }
    public bool OnSlab => Foundation is { Cat: Cat.Slab };
    /// <summary>Muri fillon mbi tra (tra transferues): Foundation është trau.</summary>
    public bool OnBeam => Foundation is { Cat: Cat.Beam };
    /// <summary>
    /// Muri fillon mbi një mur më të gjatë të bazamentit (diafragma mbi murin perimetral): Foundation është muri poshtë,
    /// FoundTop maja e tij, FoundBot fundi i themelit nën të. Skajet e murit zbresin brenda tij deri te themeli.
    /// </summary>
    public bool OnWall => Foundation is { Cat: Cat.Wall };
    /// <summary>OnWall: këmba e murit poshtë (kuota e sipërme e themelit) dhe trashësia e tij.</summary>
    public double WallBase { get; set; }
    public double WallBaseT { get; set; }
    public string WallBaseMark { get; set; } = "";
    public double FoundTop { get; set; }
    public double FoundBot { get; set; }
    /// <summary>Muri i bazamentit: +1 dheu në anën +N, −1 në anën −N, 0 = s'ka dhe.</summary>
    public int EarthSide { get; set; }
    /// <summary>
    /// Ana ku dheu shtyn vërtet murin nën tokë (+1/−1), 0 kur ka ndërtesë në të dyja anët. Vlen edhe për diafragmën dhe kafazin që
    /// vazhdojnë mbi tokë: ato mbeten mure sizmike, por katet e tyre nën tokë mbajnë edhe shtytjen e dheut.
    /// </summary>
    public int Soil { get; set; }
    /// <summary>
    /// Muri kundër dheut: ku mbështetet nga themeli lart (kuotat e soletave dhe rampave që e prekin), sipas vendit përgjatë tij; Free = maja
    /// (kuota e fundit) nuk ka mbështetje dhe muri punon konsol mbi të fundit. Bosh te muret pa dhe.
    /// </summary>
    public List<(List<double> Z, bool Free)> Props { get; } = new();
    /// <summary>Pjesët pa soletë që i mban muri horizontalisht, ndërmjet dy mureve tërthorë ose dy soletave: gjatësia dhe kuota e poshtme (mm).</summary>
    public List<(double L, double Z)> Across { get; } = new();
    /// <summary>Firma e armimit (muret identike grupohen).</summary>
    public string Signature { get; set; } = "";

    public WallStorey Base => Storeys[0];
    public double U0 => Base.U0;
    public double U1 => Base.U1;
    public double Lw => Base.Length;
    public double Bottom => Math.Min(FoundBot, Base.Z0);
    public double Top => Storeys[^1].Z1;
    /// <summary>Lartësia e murit mbi themel (EC8 hw).</summary>
    public double Hw => Top - Base.Z0;
    public P2 At(double u, double v = 0) => Axis?.At(u, v) ?? O + U * u + N * v;
    public P3 G(double u, double v, double z) { var q = At(u, v); return new P3(q.X, q.Y, z); }
    /// <summary>Koordinatat lokale (u, v) të një pike plani.</summary>
    public P2 Local(P2 q) => Axis?.Local(q) ?? new((q - O).Dot(U), (q - O).Dot(N));
    public bool FreeStart => !Joints.Any(j => j.End == 0);
    public bool FreeEnd => !Joints.Any(j => j.End == 1);
    public P2 Mid => At((U0 + U1) / 2);
    /// <summary>Konturi i katit në plan (drejtkëndëshi u0..u1 × trashësia; te muri me hark shiriti i lakuar).</summary>
    public List<P2> Outline(WallStorey st) => Outline(st, st.U0, st.U1);
    public List<P2> Outline(WallStorey st, double u0, double u1) => Axis?.Band(u0, u1, st.Off - st.T / 2, st.Off + st.T / 2) ??
        new() { At(u0, st.Off - st.T / 2), At(u1, st.Off - st.T / 2), At(u1, st.Off + st.T / 2), At(u0, st.Off + st.T / 2) };
}

/// <summary>Muret e lidhura në plan (L, T, U, kafaz).</summary>
public sealed class WallAssembly
{
    public int Id { get; set; }
    public List<WallStack> Stacks { get; } = new();
    public WallKind Kind { get; set; }
    public string Mark { get; set; } = "";
    /// <summary>Grupi që zgjodhi përdoruesi; null = muret u bashkuan vetë sepse takohen.</summary>
    public WallGroup? Group { get; set; }
    /// <summary>Kafazi ose grupi i zgjedhur: një prerje e përbashkët për çdo kat, pastaj pamja e çdo muri nga jashtë.</summary>
    public bool Together => Kind == WallKind.Core || Group is not null;
    public double Bottom => Stacks.Min(s => s.Bottom);
    public double Top => Stacks.Max(s => s.Top);
}

/// <summary>
/// Ndërtimi i mureve nga elementet e modelit: copat (Revit: mur për kat ose disa kate; MIDAS: pllaka të rrjetës)
/// bashkohen sipas vijës së aksit dhe ndahen në kate te nivelet; hapjet gjenden nga Revit-i ose nga boshllëqet
/// e pllakave; muret e lidhura formojnë grupe (L, T, kafaz); secili mur klasifikohet: kafaz, bazament, sizmik.
/// </summary>
public static class Walls
{
    sealed record Panel(Element E, P2 A, P2 B, double Z0, double Z1, double T, P2 D, double C, double Ua, double Ub, CurveAxis? Axis = null);

    sealed class Line
    {
        public P2 D;
        public double C;
        public double Tmin = double.MaxValue;
        public CurveAxis? Axis;
        public List<Panel> Panels { get; } = new();
        /// <summary>E njëjta vijë vetëm me disa nga copat.</summary>
        public Line With(IEnumerable<Panel> some) { var l = new Line { D = D, C = C, Tmin = Tmin, Axis = Axis, Cols = Cols }; l.Panels.AddRange(some); return l; }
        /// <summary>Konturet e kolonave të projektit me lartësinë e tyre.</summary>
        public Lazy<List<(List<P2> F, double Z0, double Z1)>>? Cols;
        /// <summary>Sa nga gjatësia <paramref name="a"/>…<paramref name="b"/> e murit me bosht <paramref name="c"/> del jashtë kolonave të këtij kati.</summary>
        public double Free(double a, double b, double c, double z0, double z1)
        {
            if (Axis is not null || Cols?.Value is not { Count: > 0 } all) return b - a; P2 At(double u) => D * u + D.Perp * c; var (p, q) = (At(a), At(b));
            var near = all.Where(x => Math.Min(x.Z1, z1) - Math.Max(x.Z0, z0) >= 0.5 * (z1 - z0) && x.F.Any(v => Geo.DistToSeg(v, p, q) < 1500)).ToList(); if (near.Count == 0) return b - a;
            int n = Math.Clamp((int)Math.Ceiling((b - a) / 10), 1, 1000), on = Enumerable.Range(0, n).Count(i => At(a + (b - a) * (i + 0.5) / n) is var w && near.Any(x => Geo.Inside(x.F, w))); return (b - a) * (n - on) / n;
        }
        public double Uof(P2 q) => Axis?.Local(q).X ?? D.Dot(q);
        /// <summary>Muret me hark bashkohen kat mbi kat vetëm kur kanë të njëjtin bosht.</summary>
        public bool Same(CurveAxis? a) => Axis is null || a is null ? ReferenceEquals(Axis, a)
            : Math.Abs(Axis.Len - a.Len) < 50 && new[] { 0, 0.5, 1 }.All(t => (Axis.At(Axis.Len * t) - a.At(a.Len * t)).Len < 50);
    }

    sealed record Piece(double B0, double B1, double U0, double U1, double T, double C, List<WallOpening> Ops, List<Element> Els);

    public sealed record Result(List<WallStack> Stacks, List<WallAssembly> Assemblies)
    {
        public IEnumerable<WallStack> Of(WallKind k) => Stacks.Where(s => s.Kind == k);
        /// <summary>Te cilat fletë del muri: sipas llojit të tij; muret që përdoruesi i ka grupuar dalin të gjitha te fleta e grupit.</summary>
        public WallKind SheetOf(WallStack s) => Assemblies.FirstOrDefault(a => a.Id == s.Assembly) is { Group: not null } g ? g.Kind : s.Kind;
        /// <summary>Muret e fletës tip të bazamentit.</summary>
        public IEnumerable<WallStack> Typical => Stacks.Where(s => SheetOf(s) == WallKind.Basement);
        public IEnumerable<WallAssembly> Cores => Assemblies.Where(a => a.Kind == WallKind.Core);
        /// <summary>N (kN) në këmbën e çdo elementi vertikal (Takedown); mbushet kur e kërkon armimi i mureve.</summary>
        public Dictionary<string, double>? Loads { get; set; }
        /// <summary>E njëjta me gjithë ngarkesën e përkohshme (G + Q): për arkitrat pa forca nga analiza.</summary>
        public Dictionary<string, double>? FullLoads { get; set; }
    }

    /// <summary>Muret e projektit, me armimin e elementeve të shpërndarë te katet.</summary>
    /// <param name="pools">false = pa muret e pishinave (i armon PoolDesign në K-PI); planet i duan të gjitha.</param>
    public static Result Build(VkProject p, Urim r, bool pools = true)
    {
        var panels = Panels(p, pools);
        var lines = new List<Line>(); var cols = new Lazy<List<(List<P2> F, double Z0, double Z1)>>(() => p.Of(Cat.Column).Where(c => (c.P2.XY - c.P1.XY).Len < 100)
            .Select(c => (Beams.ColumnFootprint(c).ToList(), Math.Min(c.P1.Z, c.P2.Z), Math.Max(c.P1.Z, c.P2.Z))).ToList());
        foreach (var pn in panels.OrderByDescending(x => x.T))
        {
            var ln = lines.FirstOrDefault(l => l.Same(pn.Axis) && Math.Abs(l.D.Cross(pn.D)) < 0.02 && l.D.Dot(pn.D) > 0
                                               && Math.Abs(l.C - pn.C) <= Math.Min(l.Tmin, pn.T) / 2 + 5);
            if (ln is null) { ln = new Line { D = pn.D, C = pn.C, Axis = pn.Axis, Cols = cols }; lines.Add(ln); }
            ln.Panels.Add(pn);
            ln.Tmin = Math.Min(ln.Tmin, pn.T);
        }
        var book = new LevelBook(p); var split = Edit.PlanTowers.Splitter(p);
        double zg = Ground(p);
        var stacks = new List<WallStack>();
        foreach (var ln in lines)
        {
            // u e matur nga origjina e vijës (pika e vijës më afër 0,0)
            var o = ln.Axis?.Pts[0] ?? ln.D.Perp * ln.C;
            // vija që kalon nga dy kulla: çdo kullë me katet e veta
            var pieces = book.All.Count == 0 || p.Towers is not { Count: > 0 } ? Pieces(ln, book.All.Select(l => l.Elev).ToList())
                : ln.Panels.GroupBy(x => split(x.E)).SelectMany(g => Pieces(ln.With(g), book.Of(g.Key).Select(l => l.Elev).ToList())).ToList();
            var chains = new List<List<Piece>>();
            foreach (var band in pieces.GroupBy(x => x.B0).OrderBy(g => g.Key))
            {
                var used = new HashSet<List<Piece>>();
                foreach (var pc in band.OrderByDescending(x => x.U1 - x.U0))
                {
                    // muri i katit poshtë në të njëjtën vijë, që mbivendoset të paktën gjysmën
                    var prev = chains.Where(c => !used.Contains(c) && Math.Abs(c[^1].B1 - pc.B0) < 5 && !Carries(c[^1], pc, zg))
                                     .Select(c => (c, ov: Math.Min(c[^1].U1, pc.U1) - Math.Max(c[^1].U0, pc.U0)))
                                     .Where(x => x.ov >= 0.5 * Math.Min(x.c[^1].U1 - x.c[^1].U0, pc.U1 - pc.U0))
                                     .OrderByDescending(x => x.ov).Select(x => x.c).FirstOrDefault();
                    if (prev is null) { prev = new List<Piece>(); chains.Add(prev); }
                    prev.Add(pc);
                    used.Add(prev);
                }
            }
            foreach (var ch in chains)
            {
                var s = new WallStack { O = o, U = ln.D, Axis = ln.Axis };
                foreach (var pc in ch)
                {
                    var st = new WallStorey { Z0 = pc.B0, Z1 = pc.B1, U0 = pc.U0, U1 = pc.U1, T = pc.T, Off = pc.C - ln.C };
                    st.Els.AddRange(pc.Els);
                    st.Openings.AddRange(pc.Ops);
                    st.BaseName = p.LevelAt(st.Z0, s.At((pc.U0 + pc.U1) / 2, st.Off))?.Name ?? Num.Level(st.Z0);
                    st.TopName = p.LevelAt(st.Z1, s.At((pc.U0 + pc.U1) / 2, st.Off))?.Name ?? Num.Level(st.Z1);
                    s.Storeys.Add(st);
                }
                s.Concrete = Rules.ConcreteClass.Own(p.Info, s.Els);
                stacks.Add(s);
            }
        }
        stacks = stacks.OrderBy(s => s.Bottom).ThenBy(s => s.Mid.Y).ThenBy(s => s.Mid.X).ToList();
        for (int i = 0; i < stacks.Count; i++) stacks[i].Id = $"W{i + 1}";
        foreach (var s in stacks) Finish(p, s, r, stacks);
        Join(stacks);
        if (r.WallColumnEnds) AtColumns(p, stacks);
        (Dictionary<WallStack, string>, List<WallAssembly>)? alone = p.WallGroups is { Count: > 0 } ? Alone(p, stacks) : null;
        var asm = Assemble(p, stacks);
        asm = Classify(p, stacks, asm);
        Name(p, stacks, asm);
        if (alone is { } names) KeepNames(names, stacks, asm);
        foreach (var s in stacks.Where(s => s.OnWall))
            s.WallBaseMark = stacks.FirstOrDefault(o => o.Storeys.Any(x => x.Els.Contains(s.Foundation!)))?.Mark ?? "";
        Distribute(stacks);
        return new Result(stacks, asm);
    }

    /// <summary>
    /// Muri i katit poshtë është një tjetër mur (muri i bazamentit), jo vazhdimi i murit lart: krejt nën tokë, të paktën dy
    /// herë më i gjatë, dhe e mban murin lart në gjithë gjatësinë pa hapje poshtë tij. Atëherë muri lart armohet më vete.
    /// </summary>
    static bool Carries(Piece lo, Piece up, double zg)
    {
        double ll = lo.U1 - lo.U0, lu = up.U1 - up.U0;
        return lo.B1 <= zg + 300 && ll >= 2 * lu && ll - lu >= 2000
               && lo.U0 <= up.U0 + up.T && lo.U1 >= up.U1 - up.T
               && lo.Ops.All(o => o.U1 <= up.U0 + 50 || o.U0 >= up.U1 - 50);
    }

    // ------------------------------------------------------------------ copat

    static List<Panel> Panels(VkProject p, bool pools)
    {
        var book = new LevelBook(p);
        var res = new List<Panel>();
        // muret e pishinës (pa armim nga Revit) i armon PoolDesign në fletët K-PI
        var pool = !pools && p.Elements.Any(e => Rules.PoolDesign.IsPoolSlab(e) && e.Rebar.Count == 0) ? Rules.PoolDesign.PoolWallIds(p) : new HashSet<string>();
        foreach (var e in p.Of(Cat.Wall))
        {
            if (pool.Contains(e.Id) && e.Rebar.Count == 0) continue;
            var a = e.P1.XY; var b = e.P2.XY;
            if ((b - a).Len < 50) continue;
            double z0 = e.P1.Z;
            double z1 = e.H > 0 ? z0 + e.H
                : p.Levels.FirstOrDefault(l => l.Name == e.TopLevel)?.Elev ?? book.For(e).Select(l => l.Elev).FirstOrDefault(z => z > z0 + 100, z0 + 3000);
            if (z1 <= z0 + 50) continue;
            var d = (b - a).Unit;
            d = d.Canon;
            if (CurveAxis.Of(e) is { } ax)
            {
                // u e matur nga skaji i parë sipas drejtimit kanonik të kordës
                if (d.Dot(b - a) < 0) ax = CurveAxis.Through(ax.Pts.Reverse().ToList())!;
                res.Add(new Panel(e, a, b, z0, z1, e.B > 0 ? e.B : 250, d, d.Perp.Dot(a), 0, ax.Len, ax));
                continue;
            }
            double c = d.Perp.Dot(a);
            double ua = d.Dot(a), ub = d.Dot(b);
            res.Add(new Panel(e, a, b, z0, z1, e.B > 0 ? e.B : 250, d, c, Math.Min(ua, ub), Math.Max(ua, ub)));
        }
        return res;
    }

    /// <summary>
    /// Copat e një vije sipas kateve: në çdo kat, intervalet u të mbuluara plotësisht janë mur, ato bosh e ndajnë murin,
    /// ato të mbuluara pjesërisht janë hapje (dera: boshllëku fillon te dyshemeja).
    /// </summary>
    static List<Piece> Pieces(Line ln, List<double> levels)
    {
        // muri i ulët në një vijë me një mur të plotë (parapeti, muri i pishinës pranë kafazit) nuk mbush katin dhe pritet si hapje në skaj:
        // kur nuk hyn në asnjë copë, është mur më vete me lartësinë e tij
        var res = Bands(ln, levels); var has = res.SelectMany(x => x.Els).Select(e => e.Id).ToHashSet(); var rest = ln.Panels.Where(x => !has.Contains(x.E.Id) && x.Ub - x.Ua >= 500).ToList();
        if (res.Count > 0 && rest.Count > 0) res.AddRange(Pieces(ln.With(rest), levels));
        return res;
    }

    static List<Piece> Bands(Line ln, List<double> levels)
    {
        double zmin = ln.Panels.Min(x => x.Z0), zmax = ln.Panels.Max(x => x.Z1);
        var cuts = new List<double> { zmin };
        cuts.AddRange(levels.Where(z => z > zmin + 300 && z < zmax - 300));
        cuts.Add(zmax);
        var res = new List<Piece>();
        for (int k = 0; k + 1 < cuts.Count; k++)
        {
            double b0 = cuts[k], b1 = cuts[k + 1], bh = b1 - b0;
            if (bh < 300) continue;
            var ps = ln.Panels.Where(x => Math.Min(x.Z1, b1) - Math.Max(x.Z0, b0) >= 0.3 * bh).ToList();
            if (ps.Count == 0) continue;
            // hapjet e Revit-it në koordinatat e vijës
            var ops = new List<(double U0, double U1, double Z0, double Z1, string Kind)>();
            foreach (var x in ps)
                foreach (var op in x.E.Openings)
                {
                    // Offset matet nga P1 i elementit drejt P2
                    double ua = ln.Uof(x.E.P1.XY), sgn = ln.D.Dot(x.E.P2.XY - x.E.P1.XY) >= 0 ? 1 : -1;
                    double u0 = ua + sgn * op.Offset, u1 = ua + sgn * (op.Offset + op.Width);
                    ops.Add((Math.Min(u0, u1), Math.Max(u0, u1), x.Z0 + op.Sill, x.Z0 + op.Head, op.Kind));
                }
            var br = ps.SelectMany(x => new[] { x.Ua, x.Ub }).Concat(ops.SelectMany(o => new[] { o.U0, o.U1 })).OrderBy(v => v).ToList();
            var u = new List<double>();
            foreach (var v in br) if (u.Count == 0 || v - u[^1] > 5) u.Add(v);
            // gjendja e çdo intervali: 0 bosh, 1 plot, 2 hapje (me z-në e boshllëkut)
            var cells = new List<(double U0, double U1, int State, double Z0, double Z1, string Kind, double T, double C, List<Element> Els)>();
            var fills = new List<(List<(double A, double B)> Filled, double Fl, double Lo, double Hi, string? Hole)>();
            for (int i = 0; i + 1 < u.Count; i++)
            {
                double um = (u[i] + u[i + 1]) / 2;
                var cov = ps.Where(x => x.Ua - 1 <= um && um <= x.Ub + 1).ToList();
                var iv = cov.Select(x => (A: Math.Max(x.Z0, b0), B: Math.Min(x.Z1, b1))).Where(q => q.B > q.A).OrderBy(q => q.A).ToList();
                // hapjet e Revit-it zbriten nga mbulimi
                var holes = ops.Where(o => o.U0 - 1 <= um && um <= o.U1 + 1).ToList();
                var filled = Subtract(Union(iv), holes.Select(h => (Math.Max(h.Z0, b0), Math.Min(h.Z1, b1))).Where(q => q.Item2 > q.Item1).ToList());
                double fl = filled.Sum(q => q.B - q.A);
                double t = cov.Count > 0 ? cov.Max(x => x.T) : 0, c = cov.Count > 0 ? cov.Where(x => x.T > t - 10).Average(x => x.C) : ln.C;
                cells.Add((u[i], u[i + 1], fl <= 0.1 * bh ? 0 : 1, b0, b1, "derë", t, c, cov.Select(x => x.E).ToList()));
                fills.Add((filled, fl, iv.Count > 0 ? iv[0].A : b0, iv.Count > 0 ? iv.Max(q => q.B) : b1, holes.FirstOrDefault().Kind));
            }
            // muri që në gjithë gjatësinë mbaron nën kat ose nis mbi të (maja −30 cm, fundi i katit sipër −30 cm) është mur i plotë, jo hapje
            var reach = new List<(double Z0, double Z1)>();
            for (int i = 0; i < cells.Count;)
            {
                int e = i + 1; if (cells[i].State == 0) { reach.Add((b0, b1)); i++; continue; }
                while (e < cells.Count && cells[e].State != 0) e++;
                double lo = fills.Skip(i).Take(e - i).Min(x => x.Lo), hi = fills.Skip(i).Take(e - i).Max(x => x.Hi); bool less = hi - lo < 0.9 * bh;
                double z0 = less ? lo : b0, z1 = less ? hi : b1;
                for (; i < e; i++)
                {
                    reach.Add((z0, z1)); if (fills[i].Fl >= 0.9 * (z1 - z0)) continue;
                    var big = Subtract(new List<(double A, double B)> { (z0, z1) }, fills[i].Filled.Select(q => (q.A, q.B)).ToList()).OrderByDescending(q => q.B - q.A).First();
                    cells[i] = cells[i] with { State = 2, Z0 = big.A, Z1 = big.B, Kind = fills[i].Hole ?? (big.A - z0 < 50 ? "derë" : "dritare") };
                }
            }
            // ku muri vazhdon te kati tjetër (mes tyre vetëm trau ose soleta, deri 90 cm), copa shkon deri te kati; përndryshe mbaron ku mbaron betoni
            bool Over(Panel x, double ua, double ub) => Math.Min(x.Ub, ub) - Math.Max(x.Ua, ua) > 100;
            double Top(double z, double ua, double ub) => b1 - z <= 900 && ln.Panels.Any(x => x.Z1 > b1 + 300 && x.Z0 <= b1 + 300 && Over(x, ua, ub)) ? b1 : z;
            double Foot(double z, double ua, double ub) => z - b0 <= 900 && ln.Panels.Any(x => x.Z0 < b0 - 300 && x.Z1 >= b0 - 300 && Over(x, ua, ub)) ? b0 : z;
            // muri që vazhdon me trashësi ose aks tjetër (30 cm i bazamentit, pastaj 20 cm i kafazit) është mur më vete, me faqet e veta;
            // copa që jashtë kolonave del nën 30 cm mbetet me fqinjin: vetëm aty nuk ka vend për hekur
            bool Alike(int x, int y) => cells[y].State != 0 && Math.Abs(cells[x].T - cells[y].T) <= 10 && Math.Abs(cells[x].C - cells[y].C) <= 10;
            double Same(int k, int w) { double l = 0; for (int i = k; i >= 0 && i < cells.Count && Alike(k, i) && l < 300; i += w) l += ln.Free(cells[i].U0, cells[i].U1, cells[i].C, b0, b1); return l; }
            bool Step(int k)
            {
                if (cells[k - 1].State != 1 || cells[k].State != 1 || Alike(k - 1, k)) return false;
                bool left = Same(k - 1, -1) >= 300, right = Same(k, +1) >= 300; if (left == right) return left;
                // copa e shkurtër mes dy mureve të ndryshëm shkon me më të hollin: hekuri i tij mbetet brenda të dyve
                int w = left ? +1 : -1, a = left ? k - 1 : k, n = left ? k : k - 1, i = n; while (n >= 0 && n < cells.Count && cells[n].State == 1 && Alike(i, n)) n += w;
                if (n < 0 || n >= cells.Count || cells[n].State != 1 || Same(n, w) < 300 || Alike(a, n)) return false;
                return cells[a].T > cells[n].T + 1 || left && cells[a].T >= cells[n].T - 1;
            }
            // bashko intervalet në copa (boshllëqet e ndajnë murin)
            int j = 0;
            while (j < cells.Count)
            {
                while (j < cells.Count && cells[j].State == 0) j++;
                if (j >= cells.Count) break;
                int s0 = j++;
                while (j < cells.Count && cells[j].State != 0 && !Step(j)) j++;
                var run = cells.GetRange(s0, j - s0);
                // hapja në skaj të copës nuk është hapje: muri thjesht mbaron aty (p.sh. dera pranë qoshes)
                while (run.Count > 0 && run[0].State == 2) run.RemoveAt(0);
                while (run.Count > 0 && run[^1].State == 2) run.RemoveAt(run.Count - 1);
                if (run.Count == 0 || run[^1].U1 - run[0].U0 < 100) continue;
                var opl = new List<WallOpening>();
                foreach (var c in run.Where(x => x.State == 2))
                {
                    if (opl.Count > 0 && Math.Abs(opl[^1].U1 - c.U0) < 6 && Math.Abs(opl[^1].Z0 - c.Z0) < 50 && Math.Abs(opl[^1].Z1 - c.Z1) < 50)
                        opl[^1] = opl[^1] with { U1 = c.U1 };
                    else opl.Add(new WallOpening(c.U0, c.U1, c.Z0, c.Z1, c.Kind));
                }
                // hekuri i katit i takon murit që e mbush katin, jo atij të katit fqinj që hyn vetëm pak në të
                var els = run.SelectMany(x => x.Els).Distinct().OrderBy(q => ps.Where(x => ReferenceEquals(x.E, q)).Max(x => Math.Min(x.Z1, b1) - Math.Max(x.Z0, b0)) >= 0.6 * bh ? 0 : 1).ToList();
                var solid = run.Where(x => x.State == 1).ToList();
                // copa e shkurtër që mbeti me fqinjin merr trashësinë dhe aksin e tij, jo anasjelltas
                var main = solid.Count > 0 ? solid : run;
                if (main.Max(x => x.T) - main.Min(x => x.T) > 10)
                {
                    double most = main.GroupBy(x => Math.Round(x.T / 10)).OrderByDescending(g => Math.Round(g.Sum(x => ln.Free(x.U0, x.U1, x.C, b0, b1)) / 50)).ThenByDescending(g => g.Key).First().Max(x => x.T);
                    main = main.Where(x => Math.Abs(x.T - most) <= 10).ToList();
                }
                double tt = main.Max(x => x.T), cc = main.Average(x => x.C);
                var (r0, r1) = reach[s0]; double ua0 = run[0].U0, ub0 = run[^1].U1;
                res.Add(new Piece(Foot(r0, ua0, ub0), Top(r1, ua0, ub0), ua0, ub0, tt, cc, opl, els));
            }
        }
        return res;
    }

    static List<(double A, double B)> Union(List<(double A, double B)> iv)
    {
        var res = new List<(double A, double B)>();
        foreach (var q in iv.OrderBy(x => x.A))
        {
            if (res.Count > 0 && q.A <= res[^1].B + 1) res[^1] = (res[^1].A, Math.Max(res[^1].B, q.B));
            else res.Add(q);
        }
        return res;
    }

    static List<(double A, double B)> Subtract(List<(double A, double B)> a, List<(double, double)> holes)
    {
        var cur = a.ToList();
        foreach (var (h0, h1) in holes)
        {
            var nxt = new List<(double A, double B)>();
            foreach (var q in cur)
            {
                if (h1 <= q.A || h0 >= q.B) { nxt.Add(q); continue; }
                if (h0 > q.A) nxt.Add((q.A, h0));
                if (h1 < q.B) nxt.Add((h1, q.B));
            }
            cur = nxt;
        }
        return cur.Where(q => q.B - q.A > 1).ToList();
    }

    // ------------------------------------------------------------------ themeli, soletat

    /// <summary>Muri poshtë (paralel, me majën te këmba e këtij muri) që e mban gjithë gjatësinë dhe trashësinë, pa hapje.</summary>
    static (WallStack S, WallStorey St)? WallBelow(WallStack s, List<WallStack> stacks)
    {
        foreach (var o in stacks)
        {
            if (ReferenceEquals(o, s) || Math.Abs(o.U.Cross(s.U)) > 0.02) continue;
            var st = o.Storeys[^1];
            if (Math.Abs(st.Z1 - s.Base.Z0) > 100) continue;
            var a = o.Local(s.At(s.U0, s.Base.Off)); var b = o.Local(s.At(s.U1, s.Base.Off));
            double u0 = Math.Min(a.X, b.X), u1 = Math.Max(a.X, b.X);
            if (u0 < st.U0 - s.Base.T || u1 > st.U1 + s.Base.T) continue;
            if (Math.Abs((a.Y + b.Y) / 2 - st.Off) + s.Base.T / 2 > st.T / 2 + 30) continue;
            if ((o.Axis ?? s.Axis) is not null && Math.Abs(o.Local(s.Mid).Y - st.Off) + s.Base.T / 2 > st.T / 2 + 30) continue;
            if (st.Openings.Any(x => x.U1 > u0 + 50 && x.U0 < u1 - 50)) continue;
            return (o, st);
        }
        return null;
    }

    static void Finish(VkProject p, WallStack s, Urim r, List<WallStack> stacks)
    {
        var mid = s.At((s.U0 + s.U1) / 2, s.Base.Off);
        var z0 = s.Base.Z0;
        // themeli që mban pjesën më të madhe të murit (te qoshja muri prek edhe themelin e murit tjetër, që mund të jetë shumë më i thellë)
        double Held(Element e) => Enumerable.Range(0, 21).Count(i => Columns.Inside(e.Outline, s.At(s.U0 + (s.U1 - s.U0) * i / 20, s.Base.Off)));
        var f = p.Around.Where(e => e.Cat == Cat.Foundation && e.Outline.Count >= 3 && Math.Abs(e.Outline.Max(q => q.Z) - z0) <= 200
                                      && (Columns.Inside(e.Outline, mid) || s.Outline(s.Base).Any(q => Columns.Inside(e.Outline, q))))
                          .OrderByDescending(e => Columns.Inside(e.Outline, mid)).ThenByDescending(Held).FirstOrDefault();
        s.Foundation = f;
        s.FoundTop = f?.Outline.Max(q => q.Z) ?? z0;
        if (Rules.GroundBeams.At(p, mid, z0) is { Ground: { } gb } rib)
        {
            // muri mbi trau e themelit (T i përmbysur)
            s.Foundation = p.Elements.FirstOrDefault(e => e.Id == gb.Flange) ?? rib;
            s.FoundTop = Math.Max(rib.P1.Z, rib.P2.Z);
            s.FoundBot = s.FoundTop - gb.H;
        }
        // themele me trashësi të ndryshme njëri pas tjetrit nën të njëjtin mur: ankerat mbi rrjetën e më të cekëtit
        else if (f is not null) s.FoundBot = s.FoundTop - (Rules.Footings.Shallowest(p, Enumerable.Range(1, 19).Select(i => s.At(s.U0 + (s.U1 - s.U0) * i / 20, s.Base.Off)), s.FoundTop) is > 0 and var thin ? thin : f.B > 0 ? f.B : r.DefaultFoundation);
        else if (WallBelow(s, stacks) is { } lw)
        {
            var um = lw.S.Local(mid).X;
            s.Foundation = lw.St.Els.FirstOrDefault(e =>
            {
                double ea = lw.S.Local(e.P1.XY).X, eb = lw.S.Local(e.P2.XY).X;
                return um >= Math.Min(ea, eb) - 1 && um <= Math.Max(ea, eb) + 1;
            }) ?? lw.St.El;
            s.FoundTop = lw.St.Z1;
            s.FoundBot = lw.S.FoundBot;
            s.WallBase = lw.S.OnWall ? lw.S.WallBase : lw.S.Base.Z0;
            s.WallBaseT = lw.St.T;
        }
        else if (Beams.CarrierBeam(p, s.At(s.U0, s.Base.Off), s.At(s.U1, s.Base.Off), z0) is { } bm)
        {
            // muri mbi tra (tra transferues): vertikalet zbresin deri te hekuri poshtë i traut me këmbë
            s.Foundation = bm;
            s.FoundTop = Math.Max(bm.P1.Z, bm.P2.Z);
            s.FoundBot = s.FoundTop - bm.H;
        }
        else
        {
            // muri mbi soletë (pa themel poshtë): ankerat futen në soletë
            var sl = p.Around.Where(e => e.Cat == Cat.Slab && e.Outline.Count >= 3 && Math.Abs(e.Outline[0].Z - z0) <= 150
                                               && (Columns.Inside(e.Outline, mid) || Near(e.Outline, mid, s.Base.T / 2 + 400)))
                       .OrderByDescending(e => e.B).FirstOrDefault();
            s.Foundation = sl;
            s.FoundBot = s.FoundTop - (sl?.B > 0 ? sl.B : r.DefaultSlab);
        }
        foreach (var st in s.Storeys)
        {
            var c = s.At((st.U0 + st.U1) / 2, st.Off);
            var slab = p.Around.Where(e => e.Cat == Cat.Slab && e.Outline.Count >= 3 && Math.Abs(e.Outline[0].Z - st.Z1) <= 150
                                                 && (Columns.Inside(e.Outline, c) || Near(e.Outline, c, st.T / 2 + 400)))
                        .OrderByDescending(e => e.B).FirstOrDefault();
            st.SlabDepth = slab?.B > 0 ? slab.B : r.DefaultSlab;
            var slabs = p.Around.Where(e => e.Cat == Cat.Slab && e.Outline.Count >= 3 && Math.Abs(e.Outline[0].Z - st.Z1) <= 150).ToList();
            bool Has(int f) { var q = s.At((st.U0 + st.U1) / 2, st.Off + f * (st.T / 2 + 300)); return slabs.Any(e => Columns.Inside(e.Outline, q) && !e.Holes.Any(h => Columns.Inside(h, q))); }
            bool hp = Has(+1), hm = Has(-1);
            st.SlabSide = hp && !hm ? +1 : hm && !hp ? -1 : 0;
        }
    }

    /// <summary>
    /// Kolonat që muri takon në çdo kat: kolona zë së paku gjysmën e trashësisë së murit (ose muri gjysmën e saj) dhe gjysmën e lartësisë së katit.
    /// Kolona L, T ose + që ka përballë murit pjesën e saj bosh, pa beton ndërmjet, nuk e takon atë.
    /// </summary>
    static void AtColumns(VkProject p, List<WallStack> stacks)
    {
        var cols = p.Of(Cat.Column).Where(c => (c.P2.XY - c.P1.XY).Len < 100)
            .Select(c => { var f = Beams.ColumnFootprint(c); return (E: c, F: f, B: Geo.BoundsOf(f), Z0: Math.Min(c.P1.Z, c.P2.Z), Z1: Math.Max(c.P1.Z, c.P2.Z)); }).ToList();
        if (cols.Count == 0) return;
        // betoni i mureve të tjera, për hapësirën ndërmjet murit dhe krahut të kolonës
        var body = new Lazy<List<(List<P2> O, Box B, double Z0, double Z1)>>(() => stacks.SelectMany(s => s.Storeys.Select(st => (O: s.Outline(st).ToList(), st.Z0, st.Z1))).Select(x => (x.O, Geo.BoundsOf(x.O), x.Z0, x.Z1)).ToList());
        bool Apart(WallStack s, WallStorey st, List<P2> f, double u0, double u1, double v0, double v1)
        {
            const double g = 10; double lo = double.NaN, hi = double.NaN, best = double.MaxValue;
            // krahu i kolonës që mbush trashësinë e murit, më i afërti me të
            for (double u = u0 + g / 2; u < u1; u += g)
            {
                int n = 0; for (int i = 0; i < 7; i++) if (Geo.Inside(f, new P2(u, v0 + (v1 - v0) * (i + 0.5) / 7))) n++;
                if (n < 5) continue; double d = Math.Max(0, Math.Max(st.U0 - u, u - st.U1)); if (d < best) { best = d; lo = Math.Min(u, st.U0); hi = Math.Max(u, st.U1); }
            }
            if (best is 0 or double.MaxValue) return false;
            double a = lo < st.U0 ? lo : st.U1, b = lo < st.U0 ? st.U0 : hi, z = (st.Z0 + st.Z1) / 2, air = 0;
            for (double u = a + g; u < b; u += g) { var q = s.At(u, st.Off); if (!body.Value.Any(w => w.Z0 < z && w.Z1 > z && w.B.Inflate(15).Contains(q) && (Geo.Inside(w.O, q) || Geo.DistToPoly(w.O, q) < 15))) air += g; }
            return air > 50;
        }
        foreach (var s in stacks)
            foreach (var st in s.Storeys)
            {
                var bb = Geo.BoundsOf(s.Outline(st)).Inflate(80); double v0 = st.Off - st.T / 2, v1 = st.Off + st.T / 2;
                foreach (var c in cols)
                {
                    if (c.B.MinX > bb.MaxX || c.B.MaxX < bb.MinX || c.B.MinY > bb.MaxY || c.B.MaxY < bb.MinY) continue;
                    if (Math.Min(c.Z1, st.Z1) - Math.Max(c.Z0, st.Z0) < 0.5 * st.Height) continue;
                    var f = c.F.Select(s.Local).ToList(); double f0 = f.Min(q => q.Y), f1 = f.Max(q => q.Y);
                    // pjesa e kolonës brenda trashësisë së murit
                    var cut = Rules.Footings.ClipPoly(f, new[] { new P2(-1e6, v0), new P2(1e6, v0), new P2(1e6, v1), new P2(-1e6, v1) });
                    if (cut.Count < 3 || cut.Max(q => q.Y) - cut.Min(q => q.Y) < 0.5 * Math.Min(st.T, f1 - f0)) continue;
                    double u0 = cut.Min(q => q.X), u1 = cut.Max(q => q.X);
                    if (u1 < st.U0 - 60 || u0 > st.U1 + 60) continue;
                    if (f.Count > 4 && !Geo.IsConvex(f) && Apart(s, st, f, u0, u1, v0, v1)) continue;
                    // këndi i kolonës me murin (0 ose 90° brenda 2°), vetëm te seksionet me faqe të drejta
                    double a = s.Dir((u0 + u1) / 2).Dot(new P2(1, 0).Rot(c.E.Angle)); bool sq = f.Count == 4 && Math.Min(Math.Abs(a), Math.Sqrt(Math.Max(0, 1 - a * a))) < 0.035;
                    st.Columns.Add(new WallColumn(c.E, u0, u1, f0, f1, sq));
                }
                if (st.Columns.Count == 0) continue;
                st.Columns.Sort((x, y) => x.U0.CompareTo(y.U0));
                // muri që bie i tëri brenda kolonave nuk ka skaj tjetër: mbetet si më parë
                double free = st.U1 - st.U0, at = st.U0;
                foreach (var c in st.Columns) { double x0 = Math.Max(at, c.U0), x1 = Math.Min(st.U1, c.U1); if (x1 > x0) { free -= x1 - x0; at = x1; } }
                if (free < 200) st.Columns.Clear();
            }
    }

    static bool Near(List<P3> poly, P2 c, double d)
    {
        for (int i = 0; i < poly.Count; i++)
            if (Columns.DistToSeg(c, poly[i].XY, poly[(i + 1) % poly.Count].XY) <= d) return true;
        return false;
    }

    // ------------------------------------------------------------------ lidhjet në plan

    static void Join(List<WallStack> stacks)
    {
        // kati i murit o në lartësinë e katit a (dysheme e njëjtë, përndryshe ai që e mbulon të paktën përgjysmë)
        static WallStorey? At(WallStack o, WallStorey a) => o.Storeys.FirstOrDefault(b => Math.Abs(b.Z0 - a.Z0) < 100)
            ?? o.Storeys.Select(b => (b, h: Math.Min(a.Z1, b.Z1) - Math.Max(a.Z0, b.Z0))).Where(x => x.h >= 0.5 * a.Height).OrderByDescending(x => x.h).Select(x => x.b).FirstOrDefault();
        // skaji i murit s (kati so) te muri o (kati oo): qoshe L ose T; null kur nuk takohen
        static WallJoint? Meets(WallStack s, WallStorey so, int end, WallStack o, WallStorey oo, double tol)
        {
            var e = s.At(end == 0 ? so.U0 : so.U1, so.Off);
            double uo = o.Local(e).X;
            if ((s.Axis ?? o.Axis) is not null)
            {
                // harku që vazhdon tangjent me murin tjetër nuk është qoshe
                if (Math.Abs(o.Local(e).Y - oo.Off) > tol || uo < oo.U0 - tol || uo > oo.U1 + tol) return null;
                if (Math.Abs(s.Dir(end == 0 ? so.U0 : so.U1).Dot(o.Dir(uo))) > 0.95) return null;
            }
            else if (Columns.DistToSeg(e, o.At(oo.U0, oo.Off), o.At(oo.U1, oo.Off)) > tol) return null;
            double cr = s.U.Cross(o.U), node = (s.Axis ?? o.Axis) is null && Math.Abs(cr) > 0.1 ? (o.At(0, oo.Off) - s.At(0, so.Off)).Cross(o.U) / cr : double.NaN;
            // edhe kur vija e këtij muri e kalon qoshen: takimi i akseve te fundi i murit tjetër
            double no = double.IsNaN(node) ? double.NaN : o.Local(s.At(node, so.Off)).X;
            return new WallJoint(end, o, uo, uo - oo.U0 <= tol || oo.U1 - uo <= tol || Math.Abs(no - oo.U0) <= tol || Math.Abs(oo.U1 - no) <= tol ? "L" : "T") { Node = node };
        }
        foreach (var s in stacks)
            foreach (var o in stacks)
            {
                bool curved = (s.Axis ?? o.Axis) is not null;
                if (ReferenceEquals(s, o) || !curved && Math.Abs(s.U.Dot(o.U)) > 0.95) continue;
                // skajet e çdo kati, sipas mureve që janë vërtet në atë kat
                foreach (var a in s.Storeys)
                    if (At(o, a) is { } b)
                        for (int end = 0; end < 2; end++)
                            if (a.Ends[end] is null && Meets(s, a, end, o, b, Math.Max(a.T, s.Base.T) / 2 + Math.Max(b.T, o.Base.T) / 2 + 30) is { } sj) a.Ends[end] = sj;
                // kati i përbashkët më i ulët
                var so = s.Storeys.FirstOrDefault(a => o.Storeys.Any(b => Math.Abs(b.Z0 - a.Z0) < 100));
                var oo = so is null ? null : o.Storeys.First(b => Math.Abs(b.Z0 - so.Z0) < 100);
                if (so is null || oo is null) continue;
                for (int end = 0; end < 2; end++)
                    if (Meets(s, so, end, o, oo, oo.T / 2 + so.T / 2 + 30) is { } j) s.Joints.Add(j);
            }
        // qoshe me kënd të vogël ku vija e njërit mur e kalon tjetrin: edhe muri që mbaron te ai është në qoshe (L), jo T
        foreach (var s in stacks)
        {
            foreach (var a in s.Storeys)
                for (int end = 0; end < 2; end++)
                    if (a.Ends[end] is { Kind: "T" } j && At(j.Other, a)?.Ends.FirstOrDefault(x => x is { Kind: "L" } && ReferenceEquals(x.Other, s)) is not null) a.Ends[end] = j with { Kind = "L" };
            for (int i = 0; i < s.Joints.Count; i++)
                if (s.Joints[i] is { Kind: "T", End: >= 0 } j && j.Other.Joints.Any(x => x is { Kind: "L", End: >= 0 } && ReferenceEquals(x.Other, s))) s.Joints[i] = j with { Kind = "L" };
        }
        // dy mure në një vijë me trashësi të ndryshme: vazhdojnë te njëri-tjetri (I). Kur aty nis edhe një mur tërthor, qoshen e bën ai që
        // ngjitet më lart (ose ka trashësinë e tij); tjetri takohet si T
        foreach (var s in stacks)
            foreach (var a in s.Storeys)
                for (int end = 0; end < 2; end++)
                {
                    if (On(s, a, end) is not { } q) continue;
                    if (a.Ends[end] is not { } j) { a.Ends[end] = new WallJoint(end, q.O, q.U, "I"); if (!s.Joints.Any(x => x.End == end)) s.Joints.Add(new WallJoint(end, q.O, q.U, "I")); continue; }
                    if (j.Kind != "L" || At(j.Other, a) is not { } x0 || q.B.Ends[q.End] is not { Kind: "L" } k || !ReferenceEquals(k.Other, j.Other)) continue;
                    if (First(s, q.O, j.Other)) continue;
                    int f = Math.Abs(j.OtherU - x0.U0) < Math.Abs(x0.U1 - j.OtherU) ? 0 : 1; if (Meets(j.Other, x0, f, q.O, q.B, (q.B.T + x0.T) / 2 + 30) is { } m) x0.Ends[f] = m with { Kind = "L" };
                    a.Ends[end] = j with { Kind = "T" };
                    int n = s.Joints.FindIndex(x => x.End == end && ReferenceEquals(x.Other, j.Other)); if (n >= 0) s.Joints[n] = s.Joints[n] with { Kind = "T" };
                }
        static bool First(WallStack s, WallStack o, WallStack x) => s.Storeys.Count != o.Storeys.Count ? s.Storeys.Count > o.Storeys.Count
            : Math.Abs(s.Base.T - x.Base.T) != Math.Abs(o.Base.T - x.Base.T) ? Math.Abs(s.Base.T - x.Base.T) < Math.Abs(o.Base.T - x.Base.T) : NaturalComparer.Instance.Compare(s.Id, o.Id) < 0;
        // muri që nis në të njëjtën vijë aty ku mbaron skaji i këtij
        (WallStack O, WallStorey B, int End, double U)? On(WallStack s, WallStorey a, int end)
        {
            var e = s.At(end == 0 ? a.U0 : a.U1, a.Off); var d = s.Dir(end == 0 ? a.U0 : a.U1) * (end == 0 ? -1 : 1);
            foreach (var o in stacks)
            {
                if (ReferenceEquals(o, s) || At(o, a) is not { } b) continue;
                for (int f = 0; f < 2; f++)
                {
                    double uo = f == 0 ? b.U0 : b.U1; var w = o.At(uo, b.Off) - e;
                    if (Math.Abs(w.Dot(d)) < 30 && Math.Abs(w.Cross(d)) <= Math.Min(a.T, b.T) / 2 + 5 && (o.Dir(uo) * (f == 0 ? 1 : -1)).Dot(d) > 0.98) return (o, b, f, uo);
                }
            }
            return null;
        }
        // kryqi (+): të dy muret vazhdojnë përtej takimit, asnjëri nuk mbaron aty
        for (int i = 0; i < stacks.Count; i++)
            for (int j = i + 1; j < stacks.Count; j++)
            {
                var s = stacks[i]; var o = stacks[j];
                if ((s.Axis ?? o.Axis) is not null) continue;
                double cr = s.U.Cross(o.U);
                if (Math.Abs(cr) < 0.3 || !s.Storeys.Any(a => o.Storeys.Any(b => Math.Abs(b.Z0 - a.Z0) < 100))) continue;
                if (s.Joints.Any(x => ReferenceEquals(x.Other, o)) || o.Joints.Any(x => ReferenceEquals(x.Other, s))) continue;
                var w = o.At(0, o.Base.Off) - s.At(0, s.Base.Off);
                double us = w.Cross(o.U) / cr, uo = w.Cross(s.U) / cr;
                double ts = o.Base.T / 2 + 30, to = s.Base.T / 2 + 30;
                if (us < s.U0 + ts || us > s.U1 - ts || uo < o.U0 + to || uo > o.U1 - to) continue;
                s.Joints.Add(new WallJoint(-1, o, us, "+"));
                o.Joints.Add(new WallJoint(-1, s, uo, "+"));
            }
        // muri që takohet në trup nga një tjetër (T): shënohet edhe te ai (End = −1)
        foreach (var s in stacks)
            foreach (var j in s.Joints.Where(j => j.Kind == "T" && !(j.End >= 0 && On(s, s.Base, j.End) is not null)).ToList())
                if (!j.Other.Joints.Any(x => x.End == -1 && ReferenceEquals(x.Other, s)))
                    j.Other.Joints.Add(new WallJoint(-1, s, j.Other.Local(s.At(j.AtStart ? s.U0 : s.U1)).X, "T"));
    }

    static List<WallAssembly> Assemble(VkProject p, List<WallStack> stacks, bool groups = true)
    {
        // grupi i përdoruesit: muret e tij bashkë, pa fqinjët që nuk u zgjodhën
        var mine = groups ? WallGroups.Map(p, stacks) : new(ReferenceEqualityComparer.Instance);
        var parent = stacks.ToDictionary(s => s, s => s, ReferenceEqualityComparer.Instance as IEqualityComparer<WallStack>);
        WallStack Find(WallStack x) { while (!ReferenceEquals(parent[x], x)) x = parent[x] = parent[parent[x]]; return x; }
        foreach (var s in stacks) foreach (var j in s.Joints) if (ReferenceEquals(mine.GetValueOrDefault(s), mine.GetValueOrDefault(j.Other))) parent[Find(s)] = Find(j.Other);
        foreach (var g in mine.GroupBy(x => x.Value)) { var f = g.First().Key; foreach (var x in g) parent[Find(x.Key)] = Find(f); }
        var res = new List<WallAssembly>();
        foreach (var g in stacks.GroupBy(Find, ReferenceEqualityComparer.Instance as IEqualityComparer<WallStack>))
        {
            var a = new WallAssembly();
            a.Stacks.AddRange(g); if (a.Stacks.Count > 1) a.Group = mine.GetValueOrDefault(a.Stacks[0]);
            res.Add(a);
        }
        return res;
    }

    // ------------------------------------------------------------------ klasifikimi

    static readonly string[] CoreWords = { "ASHENS", "KAFAZ", "LIFT", "CORE", "ELEV", "BERTHAM", "BËRTHAM" };
    static readonly string[] BasementWords = { "PODRUM", "BAZAM", "PERIMETR", "RETAIN", "MBAJT", "MP-", "MP ", "MUR PISHIN" }, HoldWords = { "RETAIN", "MBAJT" };

    static string Words(WallStack s) =>
        string.Join(" ", s.Storeys.SelectMany(st => st.Els).Select(e => (e.Type + " " + e.Mark).ToUpperInvariant())) + " ";

    /// <summary>Kuota e tokës (±0.00): niveli më afër zeros brenda 1.5 m, përndryshe 0.</summary>
    public static double Ground(VkProject p) =>
        p.Levels.Where(l => Math.Abs(l.Elev) <= 1500).OrderBy(l => Math.Abs(l.Elev)).Select(l => l.Elev).DefaultIfEmpty(0).First();

    static bool CoreWord(WallStack s) => CoreWords.Any(w => Words(s).Contains(w));

    /// <summary>
    /// Kafazi: sipas emrit, ose të paktën 3 mure të lidhura (U ose kuti) me përmasa ashensori në plan (<paramref name="shape"/>). Muret që vetëm vazhdojnë
    /// njëri-tjetrin (I: harku i rampës me copat e drejta) nuk bëjnë kafaz.
    /// </summary>
    static bool IsCore(List<WallStack> l, out bool shape)
    {
        var u = l[0].U;
        var bb = Box.Empty;
        foreach (var s in l) foreach (var q in s.Outline(s.Base)) bb.Add(new P2(q.Dot(u), q.Dot(u.Perp)));
        shape = l.Count >= 3 && bb.W is >= 1200 and <= 5500 && bb.H is >= 1200 and <= 5500 && l.Count(s => s.Joints.Any(j => j.Kind != "I")) >= 3;
        return shape || l.Any(CoreWord);
    }

    /// <summary>
    /// Lloji i çdo muri dhe i çdo bashkimi. Muret e bazamentit dalin te fleta e tyre tip: bashkimi me mure sizmike ose me kafazin ndahet aty,
    /// që i njëjti mur të mos vizatohet dhe të mos numërohet dy herë. Grupi i përdoruesit nuk ndahet.
    /// </summary>
    static List<WallAssembly> Classify(VkProject p, List<WallStack> stacks, List<WallAssembly> asm)
    {
        double zg = Ground(p);
        // kafazi që takon muret e bazamentit ose është grupuar me to: muri kundër dheut mbetet mur bazamenti
        var loose = new HashSet<WallStack>(ReferenceEqualityComparer.Instance as IEqualityComparer<WallStack>);
        foreach (var a in asm)
        {
            if (!IsCore(a.Stacks, out bool shape)) continue;
            a.Kind = WallKind.Core;
            foreach (var s in a.Stacks) { s.Kind = WallKind.Core; if ((a.Group is not null || !shape) && !CoreWord(s)) loose.Add(s); }
        }
        // bazamenti: muri krejt nën tokë, në perimetër (dheu në njërën anë) ose me emër "PODRUM/MP"
        var others = new List<(P2 A, P2 B, double Z0, double Z1, WallStack? S)>();
        foreach (var s in stacks) others.Add((s.At(s.U0, s.Base.Off), s.At(s.U1, s.Base.Off), s.Base.Z0, s.Top, s));
        foreach (var c in p.Around.Where(e => e.Cat == Cat.Column)) others.Add((c.P1.XY, c.P1.XY, c.P1.Z, c.P2.Z, null));
        if (p.Building is { } all) { var here = p.Of(Cat.Wall).Select(e => e.Id).ToHashSet(); foreach (var w in all.Of(Cat.Wall).Where(e => !here.Contains(e.Id))) others.Add((w.P1.XY, w.P2.XY, Edit.PlanLevel.Base(w), Edit.PlanLevel.Top(w), null)); }
        List<(List<P2> O, double Z0, double Z1, bool Found)>? plates = null;
        foreach (var s in stacks)
        {
            bool below = s.Storeys.All(st => st.Z1 <= zg + 300);
            // muri që ngjitet mbi tokë është diafragmë, edhe kur tipi i tij quhet "bazament"; mbetet mur kundër dheut vetëm kur atje lart
            // tipi thotë "mbajtës" ose marka është MP
            var up = s.Storeys.Where(st => st.Z0 >= zg - 300 && st.Height > 1500).SelectMany(st => st.Els).ToList();
            bool hint = up.Count == 0 ? BasementWords.Any(w => Words(s).Contains(w))
                : up.Any(e => HoldWords.Any(w => e.Type.Contains(w, StringComparison.OrdinalIgnoreCase)) || e.Mark.StartsWith("MP", StringComparison.OrdinalIgnoreCase));
            int side = below || hint || s.Base.Z0 <= zg - 2000 ? EarthSide(s, others, plates ??= Plates(p, zg), zg) : 0;
            s.Soil = side; s.Props.Clear(); s.Across.Clear();
            if (!(s.Kind == WallKind.Core && !loose.Contains(s) || !below && !hint || side == 0 && !hint))
            {
                s.Kind = WallKind.Basement;
                s.EarthSide = side != 0 ? side : -1;
            }
            if (s.Soil != 0 || s.Kind == WallKind.Basement) Hold(p, s, stacks, zg);
        }
        var res = new List<WallAssembly>();
        foreach (var a in asm)
        {
            int n = a.Stacks.Count(s => s.Kind == WallKind.Basement);
            if (a.Group is not null || n == 0 || n == a.Stacks.Count) { if (a.Kind != WallKind.Core) a.Kind = n > 0 && a.Group is null ? WallKind.Basement : WallKind.Seismic; res.Add(a); continue; }
            foreach (var part in Joined(a.Stacks.Where(s => s.Kind != WallKind.Basement).ToList()).Concat(Joined(a.Stacks.Where(s => s.Kind == WallKind.Basement).ToList())))
            {
                var b = new WallAssembly { Kind = part[0].Kind == WallKind.Basement ? WallKind.Basement : IsCore(part, out _) ? WallKind.Core : WallKind.Seismic };
                b.Stacks.AddRange(part); foreach (var s in part) s.Kind = b.Kind; res.Add(b);
            }
        }
        for (int i = 0; i < res.Count; i++) { res[i].Id = i + 1; foreach (var s in res[i].Stacks) s.Assembly = i + 1; }
        return res;
    }

    /// <summary>Pjesët që takohen me njëra-tjetrën vetëm nëpërmjet mureve të listës, me radhën e saj.</summary>
    static List<List<WallStack>> Joined(List<WallStack> l)
    {
        var res = new List<List<WallStack>>(); var left = new List<WallStack>(l);
        while (left.Count > 0)
        {
            var part = new List<WallStack> { left[0] }; left.RemoveAt(0);
            for (int i = 0; i < part.Count; i++)
                foreach (var s in left.Where(s => s.Joints.Any(j => ReferenceEquals(j.Other, part[i])) || part[i].Joints.Any(j => ReferenceEquals(j.Other, s))).ToList()) { part.Add(s); left.Remove(s); }
            res.Add(part.OrderBy(l.IndexOf).ToList());
        }
        return res;
    }

    /// <summary>Pllakat që tregojnë ku ka bodrum: soletat, rampat dhe shkallët nën tokë ose te ajo, dhe radierët nën tokë (jo plintat).</summary>
    static List<(List<P2> O, double Z0, double Z1, bool Found)> Plates(VkProject p, double zg) => p.Around
        .Where(e => e.Outline.Count >= 3 && (e.Cat is Cat.Slab or Cat.Stair && e.Outline.Min(q => q.Z) <= zg + 300
                                             || e.Cat == Cat.Foundation && !Rules.Footings.IsPad(e) && !Rules.Footings.IsStrip(e) && e.Outline.Max(q => q.Z) <= zg - 1500))
        .Select(e => (e.Outline.Select(q => q.XY).ToList(), e.Outline.Min(q => q.Z), e.Outline.Max(q => q.Z), e.Cat == Cat.Foundation)).ToList();

    /// <summary>
    /// Ana e dheut: ana ku përpara murit (në shiritin e tij) nuk ka bodrum. Një kolonë ose mur jashtë kutisë (strehë, mur rrethues, mur
    /// i lirë te rampa) nuk e bën murin perimetral të brendshëm: numërohen vetëm elementet mbi pllakat e bodrumit, dhe ana ku pllakat
    /// mbarojnë te muri është dhe. Kur modeli nuk ka pllaka, vendosin elementet si janë.
    /// </summary>
    static int EarthSide(WallStack s, List<(P2 A, P2 B, double Z0, double Z1, WallStack? S)> others, List<(List<P2> O, double Z0, double Z1, bool Found)> plates, double zg)
    {
        double half = s.Base.T / 2 + 100, top = Math.Min(s.Top, zg);
        var near = plates.Select(e => e.O).ToList();
        bool In(P2 q, double grow) => near.Any(o => Geo.Inside(o, q) || grow > 0 && Geo.DistToPoly(o, q) < grow);
        // muri mbi radier: 1.5 m përtej faqes nuk ka më as radier, as soletë; muri mbi shirit mund të ketë pranë vrimën e shkallës, prandaj shihet deri 6 m
        bool raft = plates.Any(e => e.Found && Math.Abs(e.Z1 - s.Base.Z0) <= 200 && (Geo.Inside(e.O, s.Mid) || Geo.DistToPoly(e.O, s.Mid) < 300));
        var far = raft ? new[] { 1500.0 } : new[] { 1500.0, 3000, 4500, 6000 };
        // sa nga pesë pika përgjatë murit kanë tokë përpara: edhe muri që del jashtë vetëm në një pjesë (oborri mes dy krahëve) mban dhe
        int Out(int f) => near.Count == 0 ? 0 : new[] { 0.1, 0.3, 0.5, 0.7, 0.9 }.Count(k => far.All(d => !In(s.At(s.U0 + k * (s.U1 - s.U0), s.Base.Off + f * (s.Base.T / 2 + d)), 0)));
        int op = Out(+1), om = Out(-1);
        if (op != om && Math.Max(op, om) >= 2) return op > om ? +1 : -1;
        int Side(bool strict)
        {
            int[] cnt = new int[2];
            foreach (var o in others)
            {
                if (ReferenceEquals(o.S, s) || o.Z0 > (strict ? top - 500 : zg + 300) || o.Z1 < s.Base.Z0 + 100) continue;
                int n = (int)Math.Min(40, (o.B - o.A).Len / 1000) + 1;
                foreach (var q in Enumerable.Range(0, n + 1).Select(i => o.A + (o.B - o.A) * (i / (double)n)))
                {
                    var l = s.Local(q);
                    if (l.X < s.U0 - 1000 || l.X > s.U1 + 1000 || strict && near.Count > 0 && !In(q, 300)) continue;
                    double v = l.Y - s.Base.Off;
                    if (v > half) cnt[0]++;
                    else if (v < -half) cnt[1]++;
                }
            }
            return cnt[0] == 0 && cnt[1] > 0 ? +1 : cnt[1] == 0 && cnt[0] > 0 ? -1 : cnt[0] > 0 ? 0 : 2;
        }
        int side = Side(true); if (side == 2) side = Side(false); return side == 2 ? 0 : side;
    }

    /// <summary>
    /// Mbështetjet e murit kundër dheut, në çdo gjysmë metri: soletat e kateve (±40 cm) dhe rampat në anën e ndërtesës. Vrima e ngushtë ndërmjet
    /// dy pjesëve me soletë, ose ndërmjet dy mureve tërthorë (pusi i ashensorit), deri 2 herë lartësia e katit, mbahet horizontalisht. Ku soleta
    /// mungon vërtet, muri vazhdon deri te mbështetja tjetër ose mbetet konsol. Muri me hark me kurriz nga dheu e mban shtytjen në unazë kur
    /// unaza është të paktën 10 herë më e ngurtë se konsoli. Modeli pa asnjë soletë: çdo kat e mban, si më parë.
    /// </summary>
    static void Hold(VkProject p, WallStack s, List<WallStack> stacks, double zg)
    {
        double z0 = s.Base.Z0, top = s.Top, len = s.U1 - s.U0; var lv = s.Storeys.Select(x => x.Z1).ToList(); var slabs = p.Around.Where(e => e.Cat == Cat.Slab && e.Outline.Count >= 3).ToList();
        int n = (int)Math.Clamp(len / 500, 4, 80); double du = len / n; var flat = lv.Select(_ => new bool[n]).ToList(); var own = Enumerable.Range(0, n).Select(_ => new List<double>()).ToList();
        var sides = s.Soil != 0 ? new[] { -s.Soil } : new[] { 1, -1 }; var near = slabs.Select(e => (E: e, O: e.Outline.Select(q => q.XY).ToList(), B: Geo.BoundsOf(e.Outline.Select(q => q.XY)))).ToList();
        for (int i = 0; i < n; i++)
            foreach (int f in sides)
            {
                var q = s.At(s.U0 + (i + 0.5) * du, s.Base.Off + f * (s.Base.T / 2 + 300));
                foreach (var (e, o, b) in near)
                {
                    if (q.X < b.MinX || q.X > b.MaxX || q.Y < b.MinY || q.Y > b.MaxY || !Geo.Inside(o, q) || e.Holes.Any(h => Columns.Inside(h, q))) continue;
                    // kuota e pllakës aty: nga brinja më e afërt e konturit (vlen edhe për rampën me hark)
                    double z = Enumerable.Range(0, o.Count).Select(k => { P2 a = o[k], d = o[(k + 1) % o.Count] - a; double t = d.Len < 1 ? 0 : Math.Clamp((q - a).Dot(d) / d.Dot(d), 0, 1); return ((q - a - d * t).Len, Z: e.Outline[k].Z + (e.Outline[(k + 1) % o.Count].Z - e.Outline[k].Z) * t); }).MinBy(x => x.Item1).Z;
                    int l = lv.FindIndex(x => Math.Abs(x - z) <= 400); if (l >= 0) flat[l][i] = true; else if (z > z0 + 300 && z < top) own[i].Add(z);
                }
            }
        for (int k = 0; k < lv.Count; k++)
        {
            s.Storeys[k].Held = slabs.Count == 0 || flat[k].Any(x => x);
            double zb = k > 0 ? lv[k - 1] : z0; if (slabs.Count == 0 || Ring(lv[k] - zb)) { Array.Fill(flat[k], true); continue; }
            if (zb >= zg - 300) continue;
            for (int a = 0; a < n; a++)
            {
                if (flat[k][a]) continue; int b = a; while (b < n && !flat[k][b]) b++;
                bool lo = a > 0 || s.Storeys[k].Ends[0] is { Kind: not "I" }, hi = b < n || s.Storeys[k].Ends[1] is { Kind: not "I" }; double l = (b - a) * du;
                if ((lo || hi) && l <= 1000) Array.Fill(flat[k], true, a, b - a);      // gjerësia e një trau ose copa e fundit
                else if (lo && hi && l <= 2 * (lv[k] - zb)) { if (Enumerable.Range(a, b - a).Any(i => own[i].Count == 0)) s.Across.Add((l, zb)); Array.Fill(flat[k], true, a, b - a); }
                a = b;
            }
        }
        // unaza t/R² kundër konsolit 8·t³/12/H⁴ (për 1 m), harku ≥ 45° me skajet te muret tërthorë
        bool Ring(double h) => s.Axis is { R: { } R } ax && s.Soil != 0 && len >= R * Math.PI / 4 && new[] { s.At(s.U0), s.At(s.U1) }.All(q => stacks.Any(o => !ReferenceEquals(o, s) && o.Local(q) is var c && Math.Abs(c.Y - o.Base.Off) <= o.Base.T + 100 && c.X > o.U0 - 400 && c.X < o.U1 + 400))
                               && (s.At((s.U0 + s.U1) / 2, -s.Soil * 100) - ax.Center).Len < R && 1.5 * Math.Pow(h, 4) >= 10 * Math.Pow(s.Base.T * R, 2);
        var seen = new HashSet<string>(); double end = Math.Min(zg, top);
        for (int i = 0; i < n; i++)
        {
            var z = new List<double> { z0 };
            foreach (double x in lv.Where((_, k) => flat[k][i]).Concat(own[i]).OrderBy(x => x)) { if (x - z[^1] < 400) continue; z.Add(x); if (x >= end - 300) break; }
            bool free = z[^1] < end - 300; if (free) z.Add(end);
            if (seen.Add(string.Join(" ", z.Select(x => Math.Round(x / 200))) + free)) s.Props.Add((z, free));
        }
    }

    // ------------------------------------------------------------------ emrat

    static void Name(VkProject p, List<WallStack> stacks, List<WallAssembly> asm)
    {
        int core = 0;
        var cores = asm.Where(a => a.Kind == WallKind.Core).OrderBy(a => a.Stacks.Min(s => s.Mid.Y)).ToList();
        foreach (var a in cores)
        {
            core++; a.Mark = a.Group?.Name ?? (cores.Count == 1 ? "KAFAZI" : $"KAFAZI {core}");
            // muret e kafazit: radhë sipas këndit rreth qendrës, nga poshtë (jug) kundër orës
            var c = new P2(a.Stacks.Average(s => s.Mid.X), a.Stacks.Average(s => s.Mid.Y));
            int i = 0;
            foreach (var s in a.Stacks.OrderBy(s => (Math.Atan2(s.Mid.Y - c.Y, s.Mid.X - c.X) + 2.5 * Math.PI) % (2 * Math.PI)))
            {
                i++;
                s.Mark = s.Storeys.SelectMany(x => x.Els).Select(e => e.Mark).FirstOrDefault(m => m.Length > 0) ?? $"{a.Mark} – MURI {i}";
            }
        }
        int mp = 0, m = 0;
        foreach (var s in stacks.Where(s => s.Kind != WallKind.Core))
        {
            var given = s.Storeys.SelectMany(x => x.Els).Select(e => e.Mark).FirstOrDefault(x => x.Length > 0);
            var axis = AxisOf(p, s);
            if (s.Kind == WallKind.Basement) s.Mark = given ?? (axis is not null ? $"MP-{axis}" : $"MP{++mp}");
            else s.Mark = given ?? $"M{++m}";
        }
        // emrat e përsëritur (dy mure bazamenti në të njëjtin aks): numër rendor
        foreach (var g in stacks.GroupBy(s => s.Mark).Where(g => g.Count() > 1))
        {
            int k = 0;
            foreach (var s in g.OrderBy(s => s.Mid.X + s.Mid.Y)) s.Mark = $"{g.Key}.{++k}";
        }
        foreach (var s in stacks)
        {
            var a = GridRef.Label(p, s.At(s.U0, s.Base.Off)); var b = GridRef.Label(p, s.At(s.U1, s.Base.Off));
            s.Where = a == b ? a : $"{a} – {b}";
        }
        foreach (var a in asm.Where(a => a.Kind != WallKind.Core)) a.Mark = a.Group?.Name ?? string.Join("+", a.Stacks.Select(s => s.Mark));
    }

    /// <summary>Emrat që do të kishin muret dhe bashkësitë e tyre pa grupet e përdoruesit.</summary>
    static (Dictionary<WallStack, string> Marks, List<WallAssembly> Asm) Alone(VkProject p, List<WallStack> stacks)
    {
        var asm = Classify(p, stacks, Assemble(p, stacks, false)); Name(p, stacks, asm);
        var marks = new Dictionary<WallStack, string>(ReferenceEqualityComparer.Instance); foreach (var s in stacks) { marks[s] = s.Mark; s.Mark = ""; s.Kind = WallKind.Seismic; s.EarthSide = s.Soil = 0; }
        return (marks, asm);
    }

    /// <summary>Grupimi nuk ua ndërron emrin mureve: MP-1 mbetet MP-1, muri i kafazit mbetet muri i kafazit.</summary>
    static void KeepNames((Dictionary<WallStack, string> Marks, List<WallAssembly> Asm) alone, List<WallStack> stacks, List<WallAssembly> asm)
    {
        foreach (var s in stacks) s.Mark = alone.Marks[s];
        foreach (var a in asm)
        {
            if (a.Group is not null) continue;
            var was = alone.Asm.First(x => x.Stacks.Contains(a.Stacks[0])); a.Mark = was.Stacks.Count == a.Stacks.Count || a.Kind == WallKind.Core ? was.Mark : string.Join("+", a.Stacks.Select(s => s.Mark));
        }
    }

    /// <summary>Aksi mbi të cilin shtrihet muri (paralel, brenda 400 mm), nëse ka.</summary>
    public static string? AxisOf(VkProject p, WallStack s)
    {
        foreach (var g in p.Grids)
        {
            var d = g.B - g.A;
            if (d.Len < 1 || s.Axis is not null || Math.Abs(d.Unit.Cross(s.U)) > 0.02) continue;
            if (Math.Abs((s.Mid - g.A).Dot(d.Unit.Perp)) <= Math.Max(400, s.Base.T)) return g.Name;
        }
        return null;
    }

    /// <summary>Armimi i elementeve (Revit ose rregullat VK) i caktohet katit që e përmban (sipas z-së së mesit).</summary>
    internal static void Refresh(IEnumerable<WallStack> stacks) { var l = stacks.ToList(); foreach (var s in l) foreach (var st in s.Storeys) st.Bars.Clear(); Distribute(l); }
    static void Distribute(List<WallStack> stacks)
    {
        foreach (var s in stacks)
            foreach (var st in s.Storeys)
                foreach (var e in st.Els)
                    foreach (var rb in e.Rebar)
                    {
                        if (rb.Partition.StartsWith(Rules.WallDetailer.Tag) && rb.Partition != Rules.WallDetailer.Tag + s.Id) continue;
                        if (rb.Curve.Count == 0) continue;
                        double zm = rb.Curve.Average(q => q.Z) + rb.Dist.Z / 2;
                        // shufra jashtë çdo kati (ankerat nën bazë) shkon te kati më i afërt i elementit të vet: muri që në Revit
                        // është një element për shumë kate nuk e merr atë në çdo kat
                        var target = s.Storeys.FirstOrDefault(x => zm >= x.Z0 - 1 && zm < x.Z1)
                                     ?? s.Storeys.Where(x => x.Els.Contains(e)).MinBy(x => zm < x.Z0 ? x.Z0 - zm : zm - x.Z1) ?? st;
                        if (!target.Bars.Contains(rb)) target.Bars.Add(rb);
                    }
    }
}
