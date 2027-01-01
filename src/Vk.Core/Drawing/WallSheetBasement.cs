using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Drawing;

/// <summary>
/// Fleta TIP e mureve të bazamentit (gjithmonë NJË fletë, si Union Bank K-K-02): nuk vizatohet çdo mur më vete.
///  • DETAJI TIP – prerje vertikale 1:20 për çdo tip muri, me të gjitha shtresat: betoni i varfër, hidroizolimi nën
///    themel dhe i ngritur anash, fileto, kicker me shirit ujëndalës, abetare + 2×4 mm SBS, XPS, membrana drenazhuese
///    me gjeotekstil, zhavorri 16/32, tubi i drenazhit, mbushja e ngjeshur, mbyllja +30 cm mbi terren; armimi (ankerat,
///    vertikalet në të dy faqet, horizontalet, lidhëset), lidhja me soletat, mbulesat 5/2.5 cm dhe kuotat;
///  • PAMJA TIP 1:50 e një muri (nga brenda), me fugat e betonimit dhe korsitë e vertikaleve;
///  • DETAJI I QOSHES (plan 1:20) me shufrat L;
///  • TABELA E MUREVE (të gjitha muret e bazamentit), TABELA E HEKURIT (gjithsej) + PËRMBLEDHJA, VENDNDODHJA, SHËNIMET.
/// </summary>
public static partial class WallSheet
{
    sealed record BType(string Name, List<WallStack> Stacks, WallStack Rep, WallPlan Plan);

    static string TypeKey(WallStack s, WallPlan pl) =>
        $"{Math.Round(s.Base.T)}|{s.Storeys.Count}|{Math.Round(s.Hw / 50)}|{pl.DvIn}|{pl.DvOut}|{pl.Sv}|{pl.Dh}|{pl.Sh}" + (pl.S.Concrete.Length > 0 ? $"|{pl.S.Concrete}" : "") + (pl.HasHand ? $"|{s.Id}" : "");     // armimi me dorë: muri ka vizatimin e vet

    public static Sheet? Basement(VkProject p, Walls.Result res, Urim r, string code, SheetOptions? opt = null)
    {
        r = r.For(p.Info);
        var stacks = res.Typical.OrderBy(s => s.Mark, NaturalComparer.Instance).ToList();
        if (stacks.Count == 0) return null;
        r = r.Of(stacks.SelectMany(s => s.Els)); var plans = new Dictionary<WallStack, WallPlan>(ReferenceEqualityComparer.Instance);
        foreach (var s in stacks) plans[s] = WallDetailer.Plan(p, res, s, r);
        var types = stacks.GroupBy(s => TypeKey(s, plans[s]))
                          .OrderByDescending(g => g.Count()).ThenByDescending(g => g.Max(s => s.Hw))
                          .Select((g, i) =>
                          {
                              var rep = g.OrderByDescending(s => s.Hw).ThenByDescending(s => s.Lw).First();
                              return new BType(((char)('A' + i)).ToString(), g.ToList(), rep, plans[rep]);
                          }).ToList();
        var book = WallBook.Number(stacks);
        var sched = book.Schedule();
        var notes = BasementNotes(p, types, r);
        var key = WallKeyPlan(p, res, stacks, 150, 120, "VENDNDODHJA E MUREVE TË BAZAMENTIT", out _);
        var table = WallsTable(stacks, plans, types);

        Sheet? sheet = null;
        // me dorë: fleta, shkalla e pamjes tip dhe e detajeve (dritarja Bazamenti)
        var pk = (opt ?? SheetOptions.Auto).For("K-M", Edit.Components.BasementKey);
        int es = pk.View ?? 50, ds = pk.Section ?? 20;
        var elev = BasementElevation(p, types[0], book, r, es);
        var corners = BasementCorners(stacks, plans, book, r, ds); corners.AddRange(BasementColumns(stacks, plans, book, ds));
        // detaji: muri i plotë (pa ndërprerje) kur nxë, përndryshe me ndërprerje te zonat pa interes
        var tries = new List<(SheetFormat F, bool Full)>();
        foreach (var f in pk.Format is { } mf ? new[] { mf } : new[] { Formats.A2, Formats.A1V, Formats.A0V }) { tries.Add((f, true)); tries.Add((f, false)); }
        foreach (var (f, full) in tries)
        {
            var sections = types.Take(3).Select(t => BasementSection(p, res, t, book, r, ds, full)).ToList();
            // majtas: detajet dhe pamja tip (+ qoshja); djathtas: tabelat dhe vendndodhja
            // qoshja shkon djathtas (nën tabelat) kur nxë, përndryshe majtas nën pamjen
            var left = new List<Drawing>(sections) { elev };
            var right = Tables(sched, "ELEMENTI – MURET E BAZAMENTIT (gjithsej)", f.Area.H);
            right.Add(table);
            right.AddRange(corners);
            var content = TwoColumns(f, left, right, out var why, key);
            if (why is not null && corners.Count > 0)
            {
                right.RemoveAll(corners.Contains); left.AddRange(corners);
                content = TwoColumns(f, left, right, out why, key);
            }
            if (why is not null)
            {
                var main = new List<Drawing>(sections) { elev };
                main.AddRange(corners);
                main.Add(table);
                var side = Tables(sched, "ELEMENTI – MURET E BAZAMENTIT (gjithsej)", f.Area.H);
                content = Pack(f, main, side, out why, key);
            }
            if (why is null && !TitleBlock.NotesFit(f, notes)) why = "shënimet nuk nxënë";
            sheet = new Sheet { Code = code, Format = f, Content = content, Title = "MURET E BAZAMENTIT – DETAJI TIP DHE TABELAT", Scales = $"1:{ds}, 1:{es}" };
            sheet.Notes.AddRange(notes);
            if (why is null) break;
            sheet.Warnings.Clear();
            sheet.Warnings.Add($"{f.Name}: {why}");
        }
        if (types.Count > 3) sheet!.Warnings.Add($"{types.Count} tipe muresh: në fletë dalin detajet e 3 tipeve të para, të tjerat vetëm në tabelë.");
        return sheet;
    }

    /// <summary>
    /// Dy kolona: majtas blloqet kryesore (lart poshtë), djathtas tabelat; hapësira e lirë ndahet njëtrajtësisht
    /// ndërmjet blloqeve të çdo kolone (balanca e fletës).
    /// </summary>
    /// <summary>
    /// Dy kolona: majtas pamjet/detajet, djathtas tabelat. "foot" (vendndodhja) rri gjithmonë në cepin poshtë djathtas.
    /// </summary>
    static Drawing TwoColumns(SheetFormat f, List<Drawing> left, List<Drawing> right, out string? why, Drawing? foot = null) => TwoColumns(f.Area, left, right, out why, foot);

    static Drawing TwoColumns(Box a, List<Drawing> left, List<Drawing> right, out string? why, Drawing? foot = null)
    {
        why = null;
        var res = new Drawing { Blocks = true };
        double lw = left.Max(b => b.Extents.W), rw = Math.Max(right.Count > 0 ? right.Max(b => b.Extents.W) : 0, foot?.Extents.W ?? 0);
        if (lw + Gap + rw > a.W + 0.5) { why = "dy kolonat nuk nxënë në gjerësi"; return res; }
        string? err = null;
        double footTop = a.MinY;
        if (foot is not null)
        {
            var fe = foot.Extents;
            res.Add(foot, new P2(a.MaxX - fe.MaxX, a.MinY - fe.MinY));   // cepi poshtë djathtas (Urimi)
            footTop = a.MinY + fe.H + Gap;
        }
        void Column(List<Drawing> blocks, double x0, bool alignRight, double minY)
        {
            if (blocks.Count == 0) return;
            double h = blocks.Sum(b => b.Extents.H);
            double free = a.MaxY - minY - h - Gap * (blocks.Count - 1);
            if (free < -0.5) err ??= "kolona nuk nxë në lartësi";
            double g = Gap + Math.Max(0, free) / Math.Max(1, blocks.Count);
            double y = a.MaxY;
            foreach (var b in blocks)
            {
                var e = b.Extents;
                double x = alignRight ? a.MaxX - e.MaxX : x0 - e.MinX;
                res.Add(b, new P2(x, y - e.MaxY));
                y -= e.H + g;
            }
        }
        Column(left, a.MinX, false, a.MinY);
        Column(right, a.MaxX - rw, false, footTop);
        why = err;
        return res;
    }

    // ================================================================== harta e kuotave me ndërprerje

    /// <summary>
    /// Boshti vertikal i ndërprerë: vetëm dritaret e kuotave me interes (baza, soletat, maja) vizatohen në shkallë;
    /// ndërmjet tyre një ndërprerje prej <see cref="Gap"/> mm letre.
    /// </summary>
    sealed class ZMap
    {
        public const double GapPaper = 9;
        readonly List<(double Z0, double Z1, double Y0)> w = new();
        readonly double k;
        public ZMap(IEnumerable<(double A, double B)> wins, double k, double merge)
        {
            this.k = k;
            var merged = new List<(double A, double B)>();
            foreach (var x in wins.OrderBy(x => x.A))
                if (merged.Count > 0 && x.A <= merged[^1].B + merge) merged[^1] = (merged[^1].A, Math.Max(merged[^1].B, x.B));
                else merged.Add(x);
            double y = 0;
            foreach (var (a, b) in merged) { w.Add((a, b, y)); y += (b - a) * k + GapPaper; }
        }
        public IReadOnlyList<(double Z0, double Z1, double Y0)> Windows => w;
        public double Y(double z)
        {
            foreach (var x in w) if (z <= x.Z1 + 1e-6) return x.Y0 + (Math.Max(z, x.Z0) - x.Z0) * k;
            var l = w[^1]; return l.Y0 + (z - l.Z0) * k;
        }
        public bool In(double z) => w.Any(x => z >= x.Z0 - 1e-6 && z <= x.Z1 + 1e-6);
        /// <summary>Copat e segmentit (x në mm letre, z real) brenda dritareve, në mm letre.</summary>
        public IEnumerable<(P2 A, P2 B)> Seg(double xa, double za, double xb, double zb)
        {
            foreach (var x in w)
            {
                if (Math.Abs(zb - za) < 1e-6)
                {
                    if (za >= x.Z0 - 1e-6 && za <= x.Z1 + 1e-6) yield return (new P2(xa, Y(za)), new P2(xb, Y(za)));
                    continue;
                }
                double lo = Math.Max(Math.Min(za, zb), x.Z0), hi = Math.Min(Math.Max(za, zb), x.Z1);
                if (hi - lo < 1e-6) continue;
                double t0 = (lo - za) / (zb - za), t1 = (hi - za) / (zb - za);
                P2 At(double t) { double z = za + (zb - za) * t; return new P2(xa + (xb - xa) * t, x.Y0 + (z - x.Z0) * k); }
                yield return (At(t0), At(t1));
            }
        }
        public IEnumerable<(double Z0, double Z1)> Clip(double za, double zb)
        {
            foreach (var x in w)
            {
                double lo = Math.Max(za, x.Z0), hi = Math.Min(zb, x.Z1);
                if (hi - lo > 1e-6) yield return (lo, hi);
            }
        }
    }

    /// <summary>Vija e drejtë e prerë nga drejtkëndëshi [x0,x1]×[y0,y1] (Liang–Barsky).</summary>
    static bool ClipRect(ref P2 a, ref P2 b, double x0, double y0, double x1, double y1)
    {
        double t0 = 0, t1 = 1, dx = b.X - a.X, dy = b.Y - a.Y;
        bool Test(double p, double q)
        {
            if (Math.Abs(p) < 1e-12) return q >= 0;
            double r = q / p;
            if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; }
            else { if (r < t0) return false; if (r < t1) t1 = r; }
            return true;
        }
        if (!Test(-dx, a.X - x0) || !Test(dx, x1 - a.X) || !Test(-dy, a.Y - y0) || !Test(dy, y1 - a.Y)) return false;
        var na = new P2(a.X + dx * t0, a.Y + dy * t0); var nb = new P2(a.X + dx * t1, a.Y + dy * t1);
        a = na; b = nb;
        return (b - a).Len > 1e-6;
    }

    /// <summary>Vija të pjerrëta 45° (dheu) brenda drejtkëndëshit në letër.</summary>
    static void Diagonals(Drawing d, double x0, double y0, double x1, double y1, double sp, string layer, double ang = 45)
    {
        if (x1 - x0 < 0.2 || y1 - y0 < 0.2) return;
        double tg = Math.Tan(ang * Math.PI / 180);
        for (double c = x0 - (y1 - y0) / tg; c <= x1; c += sp)
        {
            var a = new P2(c, y0); var b = new P2(c + (y1 - y0) / tg, y1);
            if (ClipRect(ref a, ref b, x0, y0, x1, y1)) d.L(a, b, layer);
        }
    }

    /// <summary>Zhavorri: rrathë të vegjël të shpërndarë rregullisht (me zhvendosje) në drejtkëndësh.</summary>
    static void Pebbles(Drawing d, double x0, double y0, double x1, double y1, double sp = 1.6)
    {
        int row = 0;
        for (double y = y0 + sp / 2; y < y1 - 0.3; y += sp * 0.85, row++)
            for (double x = x0 + sp / 2 + (row % 2) * sp / 2; x < x1 - 0.3; x += sp)
            {
                double rr = 0.28 + 0.12 * (((int)(x * 7 + y * 13)) % 3);
                d.Add(new Circle(new P2(x, y), rr, Layers.Gravel));
            }
    }

    /// <summary>Etiketa me vijë drejtuese: pikat e ankorimit dhe tekstet në kolonë (të ndara ≥ 1 rresht).</summary>
    sealed class Callouts
    {
        readonly List<(P2 At, double Want, string[] Lines, int Pos)> items = new();
        public void Add(P2 at, string text, double width, double h, int pos = 0, double? want = null) =>
            items.Add((at, want ?? at.Y, TitleBlock.Wrap(text, width, h).ToArray(), pos));
        public void Draw(Drawing d, double x, bool right, double h, double minY = double.MinValue, double maxY = double.MaxValue)
        {
            var list = items.OrderByDescending(i => i.Want).ToList();
            var ys = new double[list.Count];
            double lim = maxY;
            double High(int i) => Math.Max(list[i].Lines.Length * h * 1.45, list[i].Pos > 0 ? 3.4 : 0);   // flluskat (Ø4) nuk preken
            for (int i = 0; i < list.Count; i++)
            {
                double hh = High(i);
                ys[i] = Math.Min(list[i].Want + hh / 2 - h * 0.5, lim);
                lim = ys[i] - hh - 1.2;
            }
            // nga poshtë lart: mos dil nën kufi
            double floor = minY;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                double hh = High(i);
                if (ys[i] - hh < floor) ys[i] = floor + hh;
                floor = ys[i] + 1.2;
            }
            for (int i = 0; i < list.Count; i++)
            {
                var (at, _, lines, pos) = list[i];
                double y = ys[i];
                double ty = y - h * 0.5;                    // mesi i rreshtit të parë
                double tx = x;
                if (pos > 0) { d.Bubble(new P2(x + (right ? 2.2 : -2.2), ty), pos); tx += right ? 5 : -5; }
                var knee = new P2(x + (right ? -1.5 : 1.5), ty);
                d.Add(new Circle(at, 0.3, Layers.Thin, true));
                d.Add(new PLine(new[] { at, knee, new P2(x + (right ? -0.3 : 0.3), ty) }, false, Layers.Thin));
                for (int j = 0; j < lines.Length; j++)
                    d.T(new P2(tx, ty - j * h * 1.45), h, lines[j], Layers.Text, right ? HA.Left : HA.Right, VA.Middle);
            }
        }
    }

    // ================================================================== detaji tip: prerja vertikale

    /// <summary>Del themeli jashtë faqes nga dheu: nga kontura e themelit, përndryshe sipas rregullit.</summary>
    static double Toe(WallStack s, Urim r)
    {
        var f = s.Foundation;
        if (f is null || f.Outline.Count < 3 || s.OnSlab) return r.FootToe;
        var poly = f.Outline.Select(q => q.XY).ToList();
        var st = s.Base;
        double vE = st.Off + s.EarthSide * st.T / 2;
        double um = (s.U0 + s.U1) / 2;
        for (double t = 0; t <= 3000; t += 25)
            if (!Geo.Inside(poly, s.At(um, vE + s.EarthSide * (t + 1)))) return Math.Clamp(Num.Round(t, 50), 0, 1500);
        return r.FootToe;
    }

    static Drawing BasementSection(VkProject p, Walls.Result res, BType bt, WallBook book, Urim r, int sc, bool full = false)
    {
        var s = bt.Rep; var pl = bt.Plan; var st0 = s.Base;
        double k = 1.0 / sc;
        int E = s.EarthSide == 0 ? 1 : s.EarthSide;
        double t = st0.T;
        double vE = st0.Off + E * t / 2;
        double Xr(double v) => (vE - v) * E;                    // mm reale: 0 = faqja nga dheu, t = faqja e brendshme
        double fb = s.FoundBot, ft = s.FoundTop, z0 = st0.Z0, ztop = s.Top;
        double zt = ztop - r.TerrainDrop;                        // terreni jashtë
        double zEnd = zt + 300;                                  // fundi i hidroizolimit
        double toe = Toe(s, r);
        double xIn = t + 900, xOut = -toe - 550;                 // kufijtë e detajit (mm reale)
        double lean = 100, screed = 50;
        // tipi konsol vizatohet në pjesën pa soletë lart: ajo e përcakton hekurin; atje mbështesin soletat e saj dhe pllaka e rampës
        var gov = pl.Basement is { Free: > 0 } ? s.Props.Where(x => x.Free).MaxBy(x => x.Z[^1] - x.Z[^2]).Z : null; var held = gov?.Skip(1).SkipLast(1).ToList();
        bool Slab(WallStorey x) => x.Held && (held is null || held.Any(z => Math.Abs(z - x.Z1) <= 400));
        var ramps = (held ?? new()).Where(z => !s.Storeys.Any(x => Slab(x) && Math.Abs(z - x.Z1) <= 400)).ToList();
        var plates = s.Storeys.Where(Slab).Select(x => (Z: x.Z1, H: x.SlabDepth)).Concat(ramps.Select(z => (Z: z, H: 200.0))).OrderBy(x => x.Z).ToList();
        // dritaret: baza, çdo soletë e ndërmjetme, maja
        var wins = new List<(double, double)> { (fb - screed - lean - 220, z0 + Math.Max(1400, pl.Kicker + 1200)) };
        foreach (var st in s.Storeys.Take(s.Storeys.Count - 1)) wins.Add((st.Z1 - st.SlabDepth - 650, st.Z1 + 1000));
        foreach (double z in ramps) wins.Add((z - 850, z + 700));
        var top = s.Storeys[^1];
        wins.Add((Math.Min(top.Z1 - top.SlabDepth - 700, zt - 650), Math.Max(ztop, zEnd) + 350));
        var map = new ZMap(wins, k, full ? 1e9 : 450);   // full: muri i plotë pa ndërprerje
        var d = new Drawing("detaji-bazament");
        double X(double x) => x * k;
        P2 M(double x, double z) => new(X(x), map.Y(z));
        void Ln(double xa, double za, double xb, double zb, string layer)
        {
            foreach (var (a, b) in map.Seg(X(xa), za, X(xb), zb)) d.L(a, b, layer);
        }
        void Poly(IReadOnlyList<(double X, double Z)> pts, string layer)
        {
            for (int i = 1; i < pts.Count; i++) Ln(pts[i - 1].X, pts[i - 1].Z, pts[i].X, pts[i].Z, layer);
        }
        void Fill(double xa, double xb, double za, double zb, string layer)
        {
            foreach (var (a, b) in map.Clip(Math.Min(za, zb), Math.Max(za, zb)))
            {
                var pa = M(Math.Min(xa, xb), a); var pb = M(Math.Max(xa, xb), b);
                d.Add(new Hatch(new[] { pa, new P2(pb.X, pa.Y), pb, new P2(pa.X, pb.Y) }, layer));
            }
        }
        void SoilHatch(double xa, double xb, double za, double zb, double sp = 2.2, double ang = 45)
        {
            foreach (var (a, b) in map.Clip(Math.Min(za, zb), Math.Max(za, zb)))
                Diagonals(d, X(Math.Min(xa, xb)), map.Y(a), X(Math.Max(xa, xb)), map.Y(b), sp, Layers.Soil, ang);
        }

        // ---------------------------------------------------------- betoni
        double zl0 = fb - screed - lean, zl1 = fb - screed;
        Fill(-toe - 100, xIn, zl0, zl1, Layers.LeanFill);                 // betoni i varfër
        Fill(-toe, xIn, fb - screed, fb, Layers.LeanFill);                // shtresa mbrojtëse
        Fill(-toe, xIn, fb, ft, Layers.ConcreteFill);                     // themeli
        Fill(0, t, ft, ztop, Layers.ConcreteFill);                        // muri
        foreach (var (z, h) in plates) Fill(t, xIn, z - h, z, Layers.ConcreteFill);
        // konturat
        Poly(new[] { (-toe - 100, zl0), (xIn, zl0) }, Layers.Thin);
        Poly(new[] { (-toe - 100, zl0), (-toe - 100, zl1), (-toe, zl1) }, Layers.Thin);
        Poly(new[] { (-toe, fb - screed), (xIn, fb - screed) }, Layers.Thin);
        Poly(new[] { (-toe, fb), (xIn, fb) }, Layers.Concrete);
        Poly(new[] { (-toe, fb - screed), (-toe, ft), (0, ft), (0, ztop) }, Layers.Concrete);
        double zPrev = ft;
        foreach (var (z, h) in plates)
        {
            Poly(new[] { (t, zPrev), (t, z - h), (xIn, z - h) }, Layers.Concrete);
            Poly(new[] { (xIn, z), (z > ztop - 1 ? 0 : t, z) }, Layers.Concrete);
            zPrev = z;
        }
        if (zPrev < ztop - 1) Poly(new[] { (t, zPrev), (t, ztop), (0, ztop) }, Layers.Concrete);      // pa soletë: faqja e murit vazhdon deri lart
        // kicker: fuga e betonimit
        double zk = ft + pl.Kicker;
        Ln(0, zk, t, zk, Layers.Thin);
        // shiriti ujëndalës në mes të fugës
        Fill(t / 2 - 4, t / 2 + 4, zk - 100, zk + 100, Layers.Membrane);
        Ln(t / 2, zk - 100, t / 2, zk + 100, Layers.Membrane);
        // ndërprerjet djathtas (themeli, soletat) dhe nëpër dritare
        Break(d, M(xIn, fb - screed - lean), M(xIn, ft));
        foreach (var (z, h) in plates) Break(d, M(xIn, z - h), M(xIn, z));
        for (int i = 0; i + 1 < map.Windows.Count; i++)
        {
            var w0 = map.Windows[i]; var w1 = map.Windows[i + 1];
            double ya = w0.Y0 + (w0.Z1 - w0.Z0) * k, yb = w1.Y0;
            foreach (var yy in new[] { ya, yb })
            {
                Break(d, new P2(X(-75), yy), new P2(X(t), yy));
                d.L(new P2(X(xOut), yy), new P2(X(-75), yy), Layers.Thin);
            }
        }

        // ---------------------------------------------------------- shtresat nga dheu
        // fileto 5×5 cm
        Fill(-50, 0, ft, ft + 25, Layers.LeanFill);
        foreach (var (a, b) in map.Seg(X(-50), ft, X(0), ft + 50)) d.Add(new Hatch(new[] { a, new P2(b.X, a.Y), b }, Layers.LeanFill));
        Ln(-50, ft, 0, ft + 50, Layers.Thin);
        // hidroizolimi: nën themel → anash → mbi thembër → fileto → muri deri +30 cm mbi terren
        var mem = new List<(double, double)>
        {
            (xIn, fb - screed), (-toe - 4, fb - screed), (-toe - 4, ft + 4), (-54, ft + 4), (-4, ft + 54), (-4, zEnd),
        };
        foreach (var i in Enumerable.Range(1, mem.Count - 1))
            foreach (var (a, b) in map.Seg(X(mem[i - 1].Item1), mem[i - 1].Item2, X(mem[i].Item1), mem[i].Item2))
                d.Add(new PLine(new[] { a, b }, false, Layers.Membrane, 0.35));
        // XPS 5 cm
        double zx0 = ft + 60, zx1 = zt;
        Fill(-58, -8, zx0, zx1, Layers.InsulationFill);
        Poly(new[] { (-8.0, zx0), (-58.0, zx0), (-58.0, zx1), (-8.0, zx1) }, Layers.Insulation);
        // membrana drenazhuese me kupa (dhëmbëzim) + gjeotekstil
        foreach (var (a, b) in map.Clip(ft + 60, zt - 100))
        {
            var pts = new List<P2>();
            int n = 0;
            for (double y = map.Y(a); y <= map.Y(b); y += 0.6, n++) pts.Add(new P2(X(n % 2 == 0 ? -58 : -66), y));
            if (pts.Count > 1) d.Add(new PLine(pts, false, Layers.Insulation));
        }
        Ln(-70, ft + 300, -70, zt - 100, Layers.Hidden);
        // zhavorri 16/32 rreth tubit, i mbështjellë me gjeotekstil
        double zg0 = fb - screed - lean - 150, zg1 = ft + 300;
        foreach (var (a, b) in map.Clip(zg0, zg1))
        {
            // poshtë thembrës: nga xOut deri te buza e themelit; mbi të: deri te membrana drenazhuese
            double ya = map.Y(a), yb = map.Y(b);
            double yToe = map.Y(ft + 8);
            if (ya < yToe) Pebbles(d, X(xOut), ya, X(-toe - 8), Math.Min(yb, yToe));
            if (yb > yToe) Pebbles(d, X(xOut), Math.Max(ya, yToe), X(-70), yb);
        }
        Poly(new[] { (xOut, zg0), (-toe - 100, zg0), (-toe - 100, zl0) }, Layers.Hidden);
        Poly(new[] { (xOut, zg1), (-70, zg1) }, Layers.Hidden);
        // tubi i drenazhit DN150
        double xp = -toe - 300, zp = zg0 + 110;
        var pc = M(xp, zp);
        d.Add(new Circle(pc, 75 * k, Layers.Concrete));
        d.Add(new Circle(pc, 65 * k, Layers.Thin));
        // mbushja e ngjeshur + shtresa argjile + terreni (pjerrësi 2% larg murit)
        SoilHatch(xOut, -70, zg1, zt - 300, 2.6);
        SoilHatch(xOut, -70, zt - 300, zt, 1.2, 45);
        Ln(xOut, zt - 300, -70, zt - 300, Layers.Hidden);
        Ln(xOut, zt - 0.02 * (-xOut), -4, zt, Layers.Concrete);
        // truall natyror nën betonin e varfër
        SoilHatch(xOut, xIn, zg0 - 200, zg0, 1.6, 135);
        Ln(xOut, zg0, -toe - 100, zg0, Layers.Thin);
        Ln(-toe - 100, zl0, xIn, zl0, Layers.Thin);
        // profili metalik në fund të hidroizolimit
        Poly(new[] { (-4.0, zEnd + 20), (-30.0, zEnd + 20), (-30.0, zEnd - 30) }, Layers.Concrete);
        foreach (var (a, b) in map.Seg(X(-4), zEnd + 20, X(-4), zEnd + 50))
            d.Add(new Hatch(new[] { a, b, a + new P2(-0.7, 0) }, Layers.Membrane));

        // ---------------------------------------------------------- armimi (shufrat e vërteta të murit përfaqësues)
        var L0 = pl.Levels[0];
        var web = L0.Us.Select(x => x.U).ToList();
        int ku = Math.Max(2, (int)Math.Round(r.WallLinkGrid / Math.Max(pl.VStep(L0.St), 1)));
        double uRep = web.Count > 0 ? web[Math.Min(web.Count - 1, (web.Count / 2) / ku * ku)] : (s.U0 + s.U1) / 2;
        var shown = new Dictionary<int, (P2 At, RebarSet Set)>();
        double xLab0 = X(xIn) + 26;
        foreach (var (st, si) in s.Storeys.Select((x, i) => (x, i)))
        {
            foreach (var b in st.Bars)
            {
                int pos = book.PosOf.TryGetValue(b, out var pp) ? pp : 0;
                if (WallPart.IsVertical(b.Part))
                {
                    // shufra më afër uRep
                    int best = -1; double bd = double.MaxValue;
                    for (int j = 0; j < b.Count; j++)
                    {
                        double u = s.Local((b.Curve[0] + b.Offset(j)).XY).X;
                        if (Math.Abs(u - uRep) < bd) { bd = Math.Abs(u - uRep); best = j; }
                    }
                    if (best < 0 || bd > pl.VStep(st) * 0.75) continue;
                    var off = b.Offset(best);
                    double shift = b.Part == WallPart.Starter ? 9 : (si % 2 == 1 ? 6 : 0);   // mbivendosjet duken
                    var pts = b.Curve.Select(q => { var l = s.Local((q + off).XY); double x = Xr(l.Y); return (X: x + (x < t / 2 ? shift : -shift), Z: q.Z); }).ToList();
                    Poly(pts, Layers.Bar);
                    if (pos > 0 && !shown.ContainsKey(pos))
                    {
                        // ankorimi i etiketës: në mesin e pjesës më të gjatë vertikale brenda dritareve
                        var lng = Enumerable.Range(1, pts.Count - 1).OrderByDescending(i => Math.Abs(pts[i].Z - pts[i - 1].Z)).First();
                        double za = Math.Min(pts[lng].Z, pts[lng - 1].Z), zb = Math.Max(pts[lng].Z, pts[lng - 1].Z);
                        var clips = map.Clip(za, zb).ToList();
                        if (clips.Count > 0)
                        {
                            var (ca, cb) = b.Part == WallPart.Starter ? clips[0] : clips[^1];
                            double zm = b.Part == WallPart.Starter ? Math.Min(cb, ft + 400) : (ca + cb) / 2;
                            shown[pos] = (M(pts[lng].X, zm), b);
                        }
                    }
                }
                else if (b.Part == WallPart.Hor)
                {
                    double ua = b.Curve.Min(q => s.Local(q.XY).X), ub = b.Curve.Max(q => s.Local(q.XY).X);
                    if (uRep < ua - 1 || uRep > ub + 1) continue;
                    double v = s.Local(b.Curve[0].XY).Y;
                    double x = Xr(v);
                    for (int j = 0; j < b.Count; j++)
                    {
                        double z = b.Curve[0].Z + b.Offset(j).Z;
                        if (!map.In(z)) continue;
                        d.Add(new Circle(M(x, z), Math.Max(b.Dia / 2 * k, 0.32), Layers.BarDot, true));
                        if (pos > 0 && !shown.ContainsKey(pos) && z > z0 + 500) shown[pos] = (M(x, z), b);
                    }
                }
                else if (b.Part == WallPart.Link)
                {
                    double ua = b.Curve.Min(q => s.Local(q.XY).X), ub = b.Curve.Max(q => s.Local(q.XY).X);
                    if (uRep < ua - 1 || uRep > ub + 1) continue;
                    double va = b.Curve.Min(q => s.Local(q.XY).Y), vb = b.Curve.Max(q => s.Local(q.XY).Y);
                    for (int j = 0; j < b.Count; j++)
                    {
                        double z = b.Curve[0].Z + b.Offset(j).Z;
                        if (!map.In(z)) continue;
                        var a = M(Xr(va), z); var c = M(Xr(vb), z);
                        d.L(a, c, Layers.Stirrup);
                        // grepat 135° te dy skajet
                        d.L(a, a + new P2((c.X > a.X ? 1 : -1) * 1.0, -1.0), Layers.Stirrup);
                        d.L(c, c + new P2((a.X > c.X ? 1 : -1) * 1.0, -1.0), Layers.Stirrup);
                        if (pos > 0 && !shown.ContainsKey(pos)) shown[pos] = ((a + c) / 2, b);
                    }
                }
            }
        }
        // armimi i themelit dhe i soletave (skematik, sipas fletëve të tyre)
        Ln(-toe + 50, fb + 60, xIn, fb + 60, Layers.BarThin);
        Ln(-toe + 50, ft - 60, xIn, ft - 60, Layers.BarThin);
        Ln(-toe + 50, fb + 60, -toe + 50, ft - 60, Layers.BarThin);
        foreach (var st in s.Storeys.Where(Slab))
        {
            double zs = st.Z1;
            Poly(new[] { (xIn, zs - 35), (pl.CoverOut + 40, zs - 35), (pl.CoverOut + 40, zs - 35 - Math.Min(450, st.SlabDepth + 200)) }, Layers.BarThin);
            Poly(new[] { (xIn, zs - st.SlabDepth + 35), (pl.CoverOut + 60, zs - st.SlabDepth + 35) }, Layers.BarThin);
        }

        // ---------------------------------------------------------- kuotat
        double yT = map.Y(top.Z1 - top.SlabDepth - 350);
        d.Add(new Dim(new P2(X(0), yT), new P2(X(t), yT), 0, sc, Layers.Dim));
        double yC = map.Y(z0 + 900);
        d.Add(new Dim(new P2(X(0), yC), new P2(X(pl.CoverOut), yC), 3.5, sc, Layers.Dim, Num.Cm5(pl.CoverOut)));
        double ciw = TextMetrics.Width(Num.Cm5(pl.CoverIn), 1.8), cil = X(t) - X(t - pl.CoverIn);   // mbulesa e hollë: vlera jashtë murit
        d.Add(new Dim(new P2(X(t - pl.CoverIn), yC), new P2(X(t), yC), 3.5, sc, Layers.Dim, Num.Cm5(pl.CoverIn)) { Shift = cil < ciw + 1 ? cil / 2 + ciw / 2 + 0.8 : 0 });
        d.Add(new Dim(new P2(X(t + 120), map.Y(ft)), new P2(X(t + 120), map.Y(zk)), 0, sc, Layers.Dim));
        d.Add(new Dim(new P2(X(xIn - 120), map.Y(fb)), new P2(X(xIn - 120), map.Y(ft)), 0, sc, Layers.Dim));
        d.Add(new Dim(new P2(X(-toe), map.Y(fb - screed - lean) - 3), new P2(X(0), map.Y(fb - screed - lean) - 3), 0, sc, Layers.Dim));
        // nivelet
        double xL = X(xIn) + 4;
        d.LevelMark(new P2(xL, map.Y(fb)), Num.Level(fb), "fundi i themelit", false);
        d.LevelMark(new P2(xL, map.Y(ft)), Num.Level(ft), st0.BaseName, false);
        foreach (var st in s.Storeys) d.LevelMark(new P2(xL, map.Y(st.Z1)), Num.Level(st.Z1), st.TopName, false);
        d.LevelMark(new P2(X(xOut) + 6, map.Y(zt - 0.02 * 500)), $"{Num.Level(zt)}  TERRENI", "", false);   // një rresht: poshtë kalon vija e tokës

        // ---------------------------------------------------------- etiketat
        var right = new Callouts();
        foreach (var (pos, (at, set)) in shown.OrderBy(x => x.Key))
        {
            var lvl = s.Storeys.First(q => q.Bars.Contains(set));
            // ankera nis nga këmba, që mund të jetë përtej aksit: faqja lexohet te maja e saj
            int f = Math.Sign(s.Local((set.Part == WallPart.Starter ? set.Curve.MaxBy(q => q.Z) : set.Curve[0]).XY).Y - st0.Off) == E ? E : -E;
            string face = set.Part is WallPart.Hor or WallPart.Link ? "" : (f == E ? " – faqja nga dheu" : " – faqja e brendshme");
            string txt = set.Part switch
            {
                WallPart.Starter => $"ankera Ø{set.Dia}/{Num.Cm5(pl.VStep(lvl))}{face}, këmbë mbi rrjetën e poshtme të themelit",
                WallPart.Vert => $"Ø{set.Dia}/{Num.Cm5(pl.VStep(lvl))} vertikale{face} ({lvl.BaseName})",
                WallPart.Hor => $"Ø{set.Dia}/{Num.Cm5(pl.HStep(lvl))} horizontale në të dy faqet (brenda vertikaleve)",
                WallPart.Link => $"lidhëse e mbyllur Ø{set.Dia}, rrjetë {Num.Cm(r.WallLinkGrid)}×{Num.Cm(r.WallLinkGrid)} cm",
                _ => $"Ø{set.Dia} {WallPart.Name(set.Part)}",
            };
            right.Add(at, txt, 62, 1.8, pos);
        }
        right.Add(M(t * 0.5, zk + 60), "shirit ujëndalës PVC/bentonit në fugën e kicker-it", 62, 1.8);
        right.Add(M(t * 0.8, ft + pl.Kicker / 2), pl.Kicker > 0 ? $"kicker {Num.Cm(pl.Kicker)} cm, betonohet bashkë me themelin" : "muri betonohet mbi pllakë, fuga e pastruar dhe e ashpër", 62, 1.8);
        right.Add(M(xIn - 300, ft - 60), "armimi i themelit sipas fletës K-TH", 62, 1.8);
        if (Slab(top)) right.Add(M(xIn - 250, top.Z1 - 35), "armimi i soletës sipas fletës K-S; lart kthehet në mur", 62, 1.8);
        foreach (double z in ramps) right.Add(M(xIn - 250, z - 100), $"pllaka e rampës e mban murin (te {Num.Level(z)}; kuota ndryshon gjatë murit)", 62, 1.8);
        right.Draw(d, xLab0, true, 1.8);

        var left = new Callouts();
        double wL = 58;
        left.Add(M(-30, zEnd + 20), "profil metalik mbyllës + mastik poliuretanik: hidroizolimi mbaron 30 cm mbi terren", wL, 1.8);
        left.Add(M(-200, zt - 4), "terreni / trotuari me pjerrësi ≥ 2% larg murit", wL, 1.8);
        left.Add(M(-300, zt - 150), "shtresë argjile e ngjeshur 30 cm (ndal ujin sipërfaqësor)", wL, 1.8);
        double zMid = map.Clip(zg1, zt - 300).Select(c => (c.Z0 + c.Z1) / 2).DefaultIfEmpty((zg1 + zt) / 2).First();
        left.Add(M(-400, zMid), $"mbushje e ngjeshur me shtresa ≤ 30 cm – VETËM pasi {(held is not null ? "muri të ketë fortësinë e plotë" : "të jetë betonuar soleta e perdhes")}", wL, 1.8);
        double zMid2 = map.Clip(ft + 300, zt - 300).Select(c => c.Z0 + 0.7 * (c.Z1 - c.Z0)).DefaultIfEmpty(zMid).Last();
        left.Add(M(-62, zMid2), "membranë drenazhuese HDPE me kupa + gjeotekstil", wL, 1.8);
        left.Add(M(-33, zMid2 - 250), "XPS 5 cm – mbrojtje e hidroizolimit", wL, 1.8);
        left.Add(M(-4, zMid2 - 500), "hidroizolim 2×4 mm SBS (bitum-polimer) mbi abetare bitumi, mbivendosje ≥ 10 cm", wL, 1.8);
        left.Add(M(-30, ft + 30), "fileto llaçi 5×5 cm në qoshe", wL, 1.8);
        left.Add(M(-toe - 250, ft + 150), "zhavorr drenazhues 16/32 i mbështjellë me gjeotekstil", wL, 1.8);
        left.Add(pc + new P2(-75 * k, 0), "tub drenazhi DN150 i shpuar, pjerrësi ≥ 0.5% drejt pusetës", wL, 1.8);
        left.Add(M(-toe - 4, (fb + ft) / 2), "hidroizolimi ngrihet anash themelit dhe mbivendoset ≥ 15 cm me atë të murit", wL, 1.8);
        left.Add(M(-toe / 2, fb - screed / 2), "shtresë mbrojtëse llaçi 5 cm mbi hidroizolimin", wL, 1.8);
        left.Add(M(-toe / 2 - 50, fb - screed - lean / 2), "beton i varfër C12/15, 10 cm", wL, 1.8);
        left.Add(M(-toe - 300, zg0 - 100), "truall natyror i ngjeshur", wL, 1.8);
        left.Draw(d, X(xOut) - 4, false, 1.8);

        d.Declutter();
        d.LineGaps(Drawing.GapLayers);
        var e = d.Extents;
        var who = string.Join(", ", bt.Stacks.Select(x => x.Mark));
        var lines = TitleBlock.Wrap($"Tipi {bt.Name} · t = {Num.Cm(t)} cm · H = {Num.F(s.Hw / 1000, "0.00")} m · vlen për: {who}", Math.Max(e.W, 120), 2.5);
        double ty = e.MaxY + 4;
        foreach (var ln in Enumerable.Reverse(lines)) { d.T(new P2(e.MinX, ty), 2.5, ln, Layers.Text); ty += 2.5 * 1.5; }
        d.ViewTitle(new P2(e.MinX, ty + 4), $"DETAJI TIP {bt.Name} I MURIT TË BAZAMENTIT – PRERJE VERTIKALE", $"SH. 1:{sc}", 4.0);
        return d;
    }

    // ================================================================== pamja tip 1:50

    static Drawing BasementElevation(VkProject p, BType bt, WallBook book, Urim r, int es)
    {
        var s = bt.Rep; var pl = bt.Plan;
        double k = 1.0 / es;
        var d = new Drawing("pamja-bazament");
        int E = s.EarthSide == 0 ? 1 : s.EarthSide;
        var L0 = pl.Levels[0];
        // copa tip: nga qoshja (kur ka) deri pak pas fugës së parë
        bool fromStart = L0.E0.Kind is EndKind.CornerOwn or EndKind.CornerOther or EndKind.Tee || L0.E1.Kind is not (EndKind.CornerOwn or EndKind.CornerOther or EndKind.Tee);
        double segL = Math.Min(L0.Lw, r.WallJointSpacing + 1800);
        // me kolonën e skajit: horizontalet hyjnë në të
        var cap = (fromStart ? L0.E0 : L0.E1).Column; double more = cap is null ? 0 : cap.Length;
        double ua = fromStart ? L0.Ue0 - more : L0.Ue1 - segL, ub = fromStart ? L0.Ue0 + segL : L0.Ue1 + more;
        bool cut = segL < L0.Lw - 1;
        // parë nga brenda (ana kundër dheut): u rritet djathtas kur shihet nga −E·N
        double sx = -E > 0 ? -1 : 1;
        double X(double u) => sx * (u - (fromStart ? ua : ub)) * k;
        double zb = s.Bottom;
        double Y(double z) => (z - zb) * k;
        double xa = Math.Min(X(ua), X(ub)), xb = Math.Max(X(ua), X(ub));
        bool cutRight = cut && (fromStart ? X(ub) > X(ua) : X(ua) > X(ub));
        // tekstet brenda murit: ndërmjet qoshes dhe fugës së parë (larg tekstit të fugës)
        double xCorner = X(fromStart ? ua : ub);
        double uJoint = fromStart ? ua + r.WallJointSpacing : ub - r.WallJointSpacing;
        // fuga nuk bie te kolona: afrohet te qoshja, 60 cm nga faqja e saj (hapi mbetet nën kufirin)
        if (L0.St.Columns.FirstOrDefault(c => uJoint > c.U0 - 600 && uJoint < c.U1 + 600) is { } jc && (fromStart ? jc.U0 - 600 > ua + 1500 : jc.U1 + 600 < ub - 1500)) uJoint = fromStart ? jc.U0 - 600 : jc.U1 + 600;
        double xJoint = L0.Lw > r.WallJointSpacing ? X(uJoint) : X(fromStart ? ub : ua);
        // qoshja majtas: teksti nis pas vertikaleve të koloncinës
        double wz = pl.Levels.SelectMany(l => l.Zones).Where(z => Math.Min(Math.Abs(z.Min - (fromStart ? ua : ub)), Math.Abs(z.Max - (fromStart ? ua : ub))) < 200).Select(z => (z.Max - z.Min) * k + 4).DefaultIfEmpty(0).Max();
        if (cap is not null) wz = Math.Max(wz, more * k + 8);
        double xText = Math.Min(xCorner + (xCorner <= xJoint ? Math.Max(0, wz - 8) : 0), xJoint) + 8;
        double xNote = xText;
        // etiketat (rrathët dhe teksti) në pjesën e lirë të murit: jo mbi brezin e një kolone dhe jo mbi fugën
        double wText = 10 + TextMetrics.Width($"Ø{pl.DvIn}/{Num.Cm5(pl.Sv)} brenda + Ø{pl.DvOut}/{Num.Cm5(pl.Sv)} nga dheu", 1.8);
        var bands = s.Storeys.SelectMany(st => st.Columns).Select(c => (A: Math.Min(X(c.U0), X(c.U1)), B: Math.Max(X(c.U0), X(c.U1)))).ToList();
        if (bands.Count > 0)
        {
            if (xJoint > xa + 1 && xJoint < xb - 1) bands.Add((xJoint - 2.5, xJoint + 1));
            bool Free(double x) => x >= xa && x + wText <= xb && bands.All(b => b.B < x - 0.5 || b.A > x + wText + 0.5);
            if (!Free(xText)) xText = bands.Select(b => b.B + 2).Where(Free).OrderBy(x => Math.Abs(x - xText)).FirstOrDefault(xText);
        }
        // themeli
        var fr = new[] { new P2(xa - 6, Y(s.FoundBot)), new P2(xb + 6, Y(s.FoundBot)), new P2(xb + 6, Y(s.FoundTop)), new P2(xa - 6, Y(s.FoundTop)) };
        d.Add(new Hatch(fr, Layers.ConcreteFill));
        d.L(fr[0], fr[1], Layers.Concrete); d.L(fr[3], fr[2], Layers.Concrete);
        Break(d, fr[0], fr[3]); Break(d, fr[1], fr[2]);
        double xDim = xa - 12, xLev = xDim - 26;
        // muri i shkurtër: etiketat dalin jashtë tij, prandaj shufrat e shpalosura nisin pas tyre
        double laneX0 = Math.Max(xb + 14, xText + wText + 6), laneW = 11.4, laneMax = laneX0;
        var levels = new List<(double Y, string El, string Nm)> { (Y(s.Base.Z0), Num.Level(s.Base.Z0), s.Base.BaseName) };
        for (int i = 0; i < s.Storeys.Count; i++)
        {
            var st = s.Storeys[i];
            double y0 = Y(st.Z0), y1 = Y(st.Z1), ys = Y(st.Z1 - st.SlabDepth);
            // muri dhe soleta (e prerë, para murit)
            d.L(new P2(cutRight ? xa : xb, y0), new P2(cutRight ? xa : xb, ys), Layers.Concrete);
            var sl = new[] { new P2(xa, ys), new P2(xb, ys), new P2(xb, y1), new P2(xa, y1) };
            d.Add(new Hatch(sl, Layers.ConcreteFill));
            d.L(sl[0], sl[1], Layers.Concrete); d.L(sl[3], sl[2], Layers.Concrete);
            levels.Add((y1, Num.Level(st.Z1), st.TopName));
            // kolonat që muri takon: brezi dhe emri; horizontalet kalojnë ose hyjnë në to
            foreach (var c in st.Columns.Where(c => c.U0 < ub - 1 && c.U1 > ua + 1))
            {
                double x0 = X(Math.Max(ua, c.U0)), x1 = X(Math.Min(ub, c.U1));
                d.Add(new Hatch(new[] { new P2(x0, y0), new P2(x1, y0), new P2(x1, ys), new P2(x0, ys) }, Layers.ConcreteFill));
                foreach (var x in new[] { x0, x1 }) d.L(new P2(x, y0), new P2(x, ys), Layers.Concrete);
                // emri i kolonës: në mes, ose sipër rreshtave të shkrimeve të murit kur ata kalojnë mbi të
                double yc = (y0 + ys) / 2, lb = TextMetrics.Width(c.Label, 1.8), cx = (x0 + x1) / 2, yr0 = Y(st.Z0 + 0.62 * st.Height) + 1.5;
                if (cx > xText - 2 && cx < xText + wText + 2 && ys - yr0 >= lb + 0.6) yc = (yr0 + ys) / 2;
                d.T(new P2(cx, yc), 1.8, c.Label, Layers.Text, HA.Center, VA.Middle, Math.PI / 2);
            }
            // horizontalet e faqes së brendshme: të gjitha rreshtat (vija të holla)
            foreach (var b in st.Bars.Where(b => b.Part == WallPart.Hor && Math.Sign(s.Local(b.Curve[0].XY).Y - st.Off) == -E))
            {
                double u0 = b.Curve.Min(q => s.Local(q.XY).X), u1 = b.Curve.Max(q => s.Local(q.XY).X);
                double a = Math.Max(u0, ua), c = Math.Min(u1, ub);
                if (c - a < 1) continue;
                for (int j = 0; j < b.Count; j++)
                {
                    double z = b.Curve[0].Z + b.Offset(j).Z;
                    d.L(new P2(X(a), Y(z)), new P2(X(c), Y(z)), Layers.BarThin);
                }
            }
            // vertikalet: tri të parat nga qoshja + vija e shpërndarjes me tekstin
            var vin = st.Bars.Where(b => b.Part == WallPart.Vert).ToList();
            var us = pl.Levels[i].Us.Select(x => x.U).Where(u => u >= ua - 1 && u <= ub + 1).OrderBy(u => fromStart ? u : -u).ToList();
            // koloncina e qoshes: të gjitha vertikalet e saj dhe stafat e mbyllura
            var zn = us.Count > 0 ? pl.Levels[i].Zones.FirstOrDefault(z => z.Bars.Contains(us[0])) : null;
            foreach (var u in us.Take(zn?.Bars.Count ?? 3))
                d.L(new P2(X(u), Y(st.Z0 + 40)), new P2(X(u), Y(st.Z1 - pl.CoverTop)), Layers.Bar);
            // tre rreshtat e shkrimeve (vertikalet, koloncina, horizontalet) brenda katit: te muri i ulët të baraslarguar, jo mbi njëri-tjetrin
            double yd = Y(st.Z0 + 0.3 * st.Height), yk0 = Y(st.Z0 + 0.46 * st.Height), yr = Y(st.Z0 + 0.62 * st.Height);
            {
                const double row = 4.4; bool corner = zn is not null; double yv = yd + 3, need = corner ? 2 * row : row;
                if (yr - yv < need || corner && yk0 - yv < row)
                {
                    yv = Math.Max(y0 + 2.2, Math.Min(yv, ys - 2.4 - need)); yd = yv - 3 > y0 + 0.8 ? yv - 3 : yv - 2.2;
                    yk0 = yv + row; yr = yv + need;
                }
            }
            if (us.Count > 3)
            {
                double wa = X(us[0]), wb = X(us[^1]);
                d.L(new P2(wa, yd), new P2(wb, yd), Layers.Thin);
                foreach (var xx in new[] { wa, wb }) d.L(new P2(xx - 0.6, yd - 0.6), new P2(xx + 0.6, yd + 0.6), Layers.Thin);
                var vi = vin.FirstOrDefault(b => Math.Sign(s.Local(b.Curve[0].XY).Y - st.Off) == -E);
                var vo = vin.FirstOrDefault(b => Math.Sign(s.Local(b.Curve[0].XY).Y - st.Off) == E);
                string txt = $"Ø{pl.BodyDia(st, -pl.Earth)}/{Num.Cm5(pl.VStep(st))} brenda + Ø{pl.BodyDia(st, pl.Earth)}/{Num.Cm5(pl.VStep(st))} nga dheu";
                double xt = xText;
                foreach (var b in new[] { vi, vo })
                    if (b is not null && book.PosOf.TryGetValue(b, out var pp)) { d.Bubble(new P2(xt + 2, yd + 3), pp); xt += 5; }
                d.T(new P2(xt, yd + 3), 1.8, txt, Layers.Text, HA.Left, VA.Middle);
            }
            if (zn is not null)
            {
                var hb = WallBend.Outer(pl, pl.Levels[i], zn);
                foreach (var b in hb)
                    for (int j = 0; j < b.Count; j++)
                    { double z = Y(b.Curve[0].Z + b.Offset(j).Z); d.L(new P2(X(Math.Max(zn.Min, ua)), z), new P2(X(Math.Min(zn.Max, ub)), z), Layers.Stirrup); }
                if (hb.Count > 0)
                {
                    double xt = xText;
                    if (book.PosOf.GetValueOrDefault(hb[0]) is > 0 and var hp) { d.Bubble(new P2(xt + 2, yk0), hp); xt += 5; }
                    d.T(new P2(xt, yk0), 1.8, $"koloncina e qoshes {zn.Bend?.Bars ?? 2 * zn.Bars.Count}Ø{pl.EndDia(st)} + StØ{hb[0].Dia}/{Num.Cm5(hb[0].Spacing)}", Layers.Text, HA.Left, VA.Middle);
                }
            }
            var hor = st.Bars.Where(b => b.Part == WallPart.Hor).ToList();
            if (hor.Count > 0)
            {
                int rowsN = hor.Where(b => Math.Sign(s.Local(b.Curve[0].XY).Y - st.Off) == -E)
                               .SelectMany(b => Enumerable.Range(0, b.Count).Select(j => Math.Round((b.Curve[0].Z + b.Offset(j).Z) / 10))).Distinct().Count();
                double xt = xText;
                foreach (var nr in hor.Select(b => book.PosOf.GetValueOrDefault(b)).Where(x => x > 0).Distinct().OrderBy(x => x).Take(3))
                { d.Bubble(new P2(xt + 2, yr), nr); xt += 5; }
                d.T(new P2(xt, yr), 1.8, $"{rowsN}+{rowsN}Ø{pl.HorDia(st)}/{Num.Cm5(pl.HStep(st))} horizontale", Layers.Text, HA.Left, VA.Middle);
            }
            d.Add(new Dim(new P2(xDim, y1), new P2(xDim, y0), -4, es, Layers.Dim));
            // shufrat e vizatuara me dorë te dritarja "Armimi"
            foreach (var g in st.Bars.Where(b => b.Part == WallPart.Own).GroupBy(b => book.PosOf.GetValueOrDefault(b)))
            {
                P2? tag = null;
                foreach (var b in g)
                    for (int j = 0; j < b.Count; j++)
                    {
                        var off = b.Offset(j); var q = b.Curve.Select(c => s.Local((c + off).XY) is var l ? new P2(X(Math.Clamp(l.X, ua, ub)), Y(c.Z + off.Z)) : default).ToList(); var ln = q.Where((c, m) => m == 0 || (c - q[m - 1]).Len > 0.05).ToList();
                        if (ln.Count < 2) continue; d.Add(new PLine(ln, false, Layers.Bar)); tag ??= (ln[^1] + ln[^2]) / 2;
                    }
                if (tag is { } at && g.Key > 0) { d.Bubble(at + new P2(2.4, 1.8), g.Key); d.T(at + new P2(5, 1.8), 1.7, $"{g.Sum(b => b.Count)}Ø{Num.F(g.First().Dia)} shtesë", Layers.Text, HA.Left, VA.Middle); }
            }
            // korsitë e vertikaleve
            var vsets = st.Bars.Where(b => WallPart.IsVertical(b.Part) && book.PosOf.ContainsKey(b)).GroupBy(b => book.PosOf[b]).OrderBy(g => g.Key).ToList();
            for (int j = 0; j < vsets.Count; j++)
            {
                var set = vsets[j].First();
                double lx = laneX0 + j * laneW + (i % 2) * laneW / 2;
                laneMax = Math.Max(laneMax, lx + laneW);
                var sk = WallBook.Sketch(s, set);
                double zf = set.Curve[0].Z;
                var pts = sk.Select(q => new P2(lx + Wx(q.X, k), Y(zf + q.Y))).ToList();
                int best = 1; double bl = 0;
                for (int m = 1; m < pts.Count; m++) { double l = (pts[m] - pts[m - 1]).Len; if (l > bl) { bl = l; best = m; } }
                double back = lx - pts[best].X; pts = pts.Select(q => q + new P2(back, 0)).ToList();   // pjesa vertikale në korsinë e vet
                d.Add(new PLine(pts, false, Layers.Bar));
                double yl = Math.Min(pts[best - 1].Y, pts[best].Y) + Math.Min(r.WallLap(set.Dia) * k + 3, bl * 0.4);
                double xl = lx + 3.2;   // këmba del djathtas, poshtë etiketës
                d.Bubble(new P2(xl, yl), vsets[j].Key, 1.8);
                // fleta tip: hapi në vend të numrit (numri i shufrave të çdo muri del në tabelë)
                var inZone = pl.Levels[i].Zones.FirstOrDefault(z => z.Bars.Any(u => Math.Abs(u - s.Local(set.Curve[0].XY).X) < 2));
                d.T(new P2(xl, yl + 2.6), 1.7, $"{(inZone is null ? $"Ø{Num.F(set.Dia)}/{Num.Cm5(pl.VStep(st))}" : $"{2 * inZone.Bars.Count}Ø{Num.F(set.Dia)}")} L={Num.Cm(set.BarLength)}", Layers.Text, HA.Left, VA.Middle, Math.PI / 2);
            }
        }
        // anët: qoshja (vija e plotë) dhe prerja (ndërprerje)
        double yTop = Y(s.Top), yBot = Y(s.Base.Z0);
        if (cutRight) Break(d, new P2(xb, yBot), new P2(xb, yTop)); else d.L(new P2(xb, yBot), new P2(xb, yTop), Layers.Concrete);
        if (cut && !cutRight) Break(d, new P2(xa, yBot), new P2(xa, yTop)); else d.L(new P2(xa, yBot), new P2(xa, yTop), Layers.Concrete);
        // kicker dhe fugat
        double yk = Y(s.Base.Z0 + pl.Kicker);
        d.L(new P2(xa, yk), new P2(xb, yk), Layers.Thin);
        d.T(new P2(xCorner <= xJoint ? Math.Max(xa + 1, xNote - 7) : xa + 1, yk + 0.8), 1.6, pl.Kicker > 0 ? $"fugë betonimi mbi kicker {Num.Cm(pl.Kicker)} cm + shirit ujëndalës" : "fugë betonimi + shirit ujëndalës", Layers.Text);
        if (L0.Lw > r.WallJointSpacing)
        {
            double xj = xJoint;
            d.L(new P2(xj, yBot), new P2(xj, yTop), Layers.Grid);
            string js = $"fugë vertikale + shirit ujëndalës, çdo ≤ {Num.F(r.WallJointSpacing / 1000, "0.0")} m";
            double jw = TextMetrics.Width(js, 1.6);
            d.T(new P2(xj - 1, Math.Max((yBot + Y(s.Base.Z1 - s.Base.SlabDepth)) / 2, yk + 3.4 + jw / 2)), 1.6, js, Layers.Text, HA.Center, VA.Bottom, Math.PI / 2);
            d.Add(new Dim(new P2(X(fromStart ? ua : ub), yTop + 3), new P2(xj, yTop + 3), 0, es, Layers.Dim));
        }
        foreach (var (yv, el, nm) in levels)
        {
            d.LevelMark(new P2(xLev + 4, yv), el, nm);
            d.L(new P2(xLev, yv), new P2(laneMax + 2, yv), Layers.Level);
        }
        d.Declutter();
        d.LineGaps(Drawing.GapLayers);
        var e = d.Extents;
        var lines = TitleBlock.Wrap($"Tipi {bt.Name} · {s.Mark} si shembull (copë tip) · t = {Num.Cm(s.Base.T)} cm · parë nga brenda", Math.Max(e.W, 100), 2.5);
        double ty = e.MaxY + 4;
        foreach (var ln in Enumerable.Reverse(lines)) { d.T(new P2(e.MinX, ty), 2.5, ln, Layers.Text); ty += 2.5 * 1.5; }
        d.ViewTitle(new P2(e.MinX, ty + 4), "PAMJA TIP E MURIT TË BAZAMENTIT", $"SH. 1:{es}", 4.0);
        return d;
    }

    // ================================================================== detaji i qoshes

    /// <summary>Një detaj për çdo lloj qosheje ndërmjet dy mureve të bazamentit: këndi (në 5°) dhe trashësitë.</summary>
    static List<Drawing> BasementCorners(List<WallStack> stacks, Dictionary<WallStack, WallPlan> plans, WallBook book, Urim r, int sc)
    {
        var kinds = new List<(int Deg, WallStack S, WallStack O, WallLevel L)>(); var seen = new HashSet<string>();
        foreach (var x in stacks)
        {
            var lv = plans[x].Levels[0];
            foreach (var en in new[] { lv.E0, lv.E1 })
            {
                if (en.Kind != EndKind.CornerOwn || en.Other is not { Kind: WallKind.Basement } oth || !plans.ContainsKey(oth) || CutRow(lv.St, plans[x].HStep(lv.St), oth) is null) continue;
                double cos = Math.Clamp((x.Dir(en.Face) * en.In).Dot(en.OtherDir), -1, 1); int deg = (int)Math.Round(Math.Acos(cos) * 180 / Math.PI);
                if (seen.Add($"{Math.Round(deg / 5.0)}|{x.Base.T:0}|{en.OtherT:0}")) kinds.Add((deg, x, oth, lv));
            }
        }
        // këndi i drejtë i pari, pastaj sipas madhësisë
        return kinds.OrderBy(q => Math.Abs(q.Deg - 90) > 2).ThenBy(q => q.Deg)
                    .Select(q => BasementCorner(q.S, q.O, q.L, kinds.Count > 1 || Math.Abs(q.Deg - 90) > 2 ? q.Deg : 0, plans, book, r, sc)).ToList();
    }

    /// <summary>
    /// Kuota e prerjes horizontale: rreshti i horizontaleve më afër 1.2 m mbi dysheme. Te muri më i ulët se kaq (ose kur muri tjetër nuk është aty)
    /// merret rreshti në mes të lartësisë së përbashkët; null kur dy muret nuk kanë lartësi të përbashkët.
    /// </summary>
    static double? CutRow(WallStorey st, double step, WallStack? o)
    {
        bool In(double z) => z > st.Z0 && z < st.Z1 && (o is null || o.Storeys.Any(q => q.Z0 <= z && q.Z1 >= z));
        double zc = st.Z0 + 50 + Math.Round((1200 - 50) / step) * step; if (In(zc)) return zc;
        var rows = Enumerable.Range(0, (int)((st.Z1 - st.Z0) / step) + 1).Select(i => st.Z0 + 50 + i * step).Where(In).ToList(); if (rows.Count > 0) return rows[rows.Count / 2];
        foreach (var q in o?.Storeys ?? new()) if ((Math.Max(st.Z0, q.Z0) + Math.Min(st.Z1, q.Z1)) / 2 is var m && In(m)) return m;
        return o is null ? (st.Z0 + st.Z1) / 2 : null;
    }

    static Drawing BasementCorner(WallStack s, WallStack o, WallLevel L, int deg, Dictionary<WallStack, WallPlan> plans, WallBook book, Urim r, int sc)
    {
        var pl = plans[s];
        double k = 1.0 / sc;
        var st = L.St;
        double zc = CutRow(st, pl.HStep(st), o)!.Value;
        // pika e qoshes: prerja e akseve
        P2 C = AxisCross(s, o);
        // vija paralele me faqen nga dheu, δ mm jashtë saj, nga qoshja deri te prerja (te harku ndjek harkun)
        List<P2> Along(WallStack w, (double U0, double U1, double V0, double V1) win, double delta)
        {
            var wst = w.Storeys.First(q => q.Z0 <= zc && q.Z1 >= zc); double v = wst.Off + (w.EarthSide == 0 ? 1 : w.EarthSide) * (wst.T / 2 + delta);
            double uc = Math.Clamp(w.Local(C).X, wst.U0, wst.U1), ue = Math.Abs(win.U1 - uc) > Math.Abs(win.U0 - uc) ? win.U1 : win.U0;
            var us = new List<double> { uc }; if (w.Axis is { } ax) us.AddRange(ax.Between(uc, ue)); us.Add(ue);
            return us.Select(u => w.At(u, v)).ToList();
        }
        (List<P2> S, List<P2> O) Skin(double delta, (double, double, double, double) wa, (double, double, double, double) wb)
        {
            var a = Along(s, wa, delta); var b = Along(o, wb, delta); a[0] = b[0] = LineX(a[0], a[1] - a[0], b[0], b[1] - b[0]); return (a, b);
        }
        var d = new Drawing("qoshja");
        var o0 = C;
        P2 M(P2 q) => (q - o0) * k;
        double reach = 1200;
        // dritarja e secilit mur në koordinatat e veta lokale
        (double U0, double U1, double V0, double V1) Win(WallStack w)
        {
            var wst = w.Storeys.First(q => q.Z0 <= zc && q.Z1 >= zc);
            double uc = w.Local(C).X;
            int dir = Math.Abs(uc - w.U0) < Math.Abs(uc - w.U1) ? 1 : -1;
            double a = uc - dir * (wst.T / 2 + 500), b = uc + dir * reach;
            return (Math.Min(a, b), Math.Max(a, b), wst.Off - wst.T / 2 - 400, wst.Off + wst.T / 2 + 400);
        }
        var ws = Win(s); var wo = Win(o);
        bool InWin(WallStack w, (double U0, double U1, double V0, double V1) win, P2 q)
        {
            var l = w.Local(q); return l.X >= win.U0 - 1 && l.X <= win.U1 + 1 && l.Y >= win.V0 - 1 && l.Y <= win.V1 + 1;
        }
        // copat e segmentit brenda bashkimit të dy dritareve
        IEnumerable<(P2 A, P2 B)> Clip(P2 a, P2 b)
        {
            var ts = new List<(double, double)>();
            foreach (var (w, win) in new[] { (s, ws), (o, wo) })
            {
                var la = w.Local(a); var lb = w.Local(b);
                var pa = new P2(la.X, la.Y); var pb = new P2(lb.X, lb.Y);
                var qa = pa; var qb = pb;
                if (!ClipRect(ref qa, ref qb, win.U0, win.V0, win.U1, win.V1)) continue;
                double len = (pb - pa).Len;
                if (len < 1e-6) continue;
                ts.Add(((qa - pa).Len / len, (qb - pa).Len / len));
            }
            foreach (var (t0, t1) in Merge(ts)) yield return (a + (b - a) * t0, a + (b - a) * t1);
        }
        // betoni: drejtkëndëshat e dy mureve brenda dritareve
        var rects = new List<List<P2>>();
        foreach (var (w, win) in new[] { (s, ws), (o, wo) })
        {
            var wst = w.Storeys.First(q => q.Z0 <= zc && q.Z1 >= zc);
            double a = Math.Max(win.U0, wst.U0), b = Math.Min(win.U1, wst.U1);
            rects.Add(WallCorners.Outline(w, wst, a, b, a == wst.U0, b == wst.U1).Select(M).ToList());
        }
        foreach (var rc in rects) d.Add(new Hatch(rc, Layers.ConcreteFill));
        foreach (var (ea, eb) in UnionEdges(rects))
        {
            // brinjët e prerjes (në skajin e dritares) dalin si ndërprerje
            bool cutEdge = false;
            foreach (var (w, win) in new[] { (s, ws), (o, wo) })
            {
                var la = w.Local(ea / k + o0); var lb = w.Local(eb / k + o0);
                foreach (var ue in new[] { win.U0, win.U1 })
                    if (Math.Abs(la.X - ue) < 2 && Math.Abs(lb.X - ue) < 2) cutEdge = true;
            }
            if (cutEdge) Break(d, ea, eb); else d.L(ea, eb, Layers.Concrete);
        }
        // hidroizolimi, XPS dhe membrana drenazhuese rreth qoshes (nga dheu)
        foreach (var (dl0, dl1, kind) in new[] { (4.0, 4.0, 0), (8.0, 58.0, 1), (62.0, 62.0, 2) })
        {
            var near = Skin(dl0, ws, wo); var far = Skin(dl1, ws, wo);
            foreach (var (A, B) in new[] { (near.S, far.S), (near.O, far.O) })
            {
                var line = A.Select(M).ToList();
                if (kind == 1)
                {
                    var poly = line.Concat(Enumerable.Reverse(B).Select(M)).ToList();
                    d.Add(new Hatch(poly, Layers.InsulationFill));
                    d.Add(new PLine(poly, true, Layers.Insulation));
                }
                else if (kind == 0) d.Add(new PLine(line, false, Layers.Membrane, 0.35));
                else d.Add(new PLine(line, false, Layers.Hidden));
            }
        }
        // shufrat: horizontalet dhe L-të në rreshtin zc, vertikalet si pika
        var labels = new Dictionary<int, (P2 A, P2 B, RebarSet Set, double Len)>(); var hoops = new Dictionary<int, (P2 A, P2 B, RebarSet Set, int N)>();
        foreach (var w in new[] { s, o })
        {
            var wst = w.Storeys.First(q => q.Z0 <= zc && q.Z1 >= zc);
            foreach (var b in wst.Bars)
            {
                if (b.Part is WallPart.Hor or WallPart.Corner or WallPart.EndCap)
                {
                    for (int j = 0; j < b.Count; j++)
                    {
                        double z = b.Curve[0].Z + b.Offset(j).Z;
                        if (Math.Abs(z - zc) > pl.HStep(st) * 0.45) continue;
                        var off = b.Offset(j);
                        var pts = b.Curve.Select(q => (q + off).XY).ToList();
                        for (int m = 1; m < pts.Count; m++)
                            foreach (var (ca, cb) in Clip(pts[m - 1], pts[m]))
                            {
                                d.L(M(ca), M(cb), Layers.Bar);
                                int pos = book.PosOf.GetValueOrDefault(b);
                                double len = (cb - ca).Len;
                                if (pos > 0 && (!labels.TryGetValue(pos, out var cur) || len > cur.Len)) labels[pos] = (M(ca), M(cb), b, len);
                            }
                    }
                }
                else if (WallPart.IsVertical(b.Part) && b.Part != WallPart.Starter)
                    foreach (var q in BarsAtZ(b, zc))
                        if (InWin(s, ws, q.XY) || InWin(o, wo, q.XY))
                            d.Add(new Circle(M(q.XY), Math.Max(b.Dia / 2 * k, 0.35), Layers.BarDot, true));
            }
            // koloncina: stafat e mbyllura të këtij krahu (forma e parë e çdo madhësie), me grepin 135° te qoshja e parë
            var wpl = plans[w]; double uc = w.Local(C).X; var win = w == s ? ws : wo;
            var zone = wpl.Levels.FirstOrDefault(x => x.St == wst)?.Zones.Where(z => z.Min < Math.Max(uc, win.U1) && z.Max > Math.Min(uc, win.U0)).MinBy(z => Math.Abs((z.Min + z.Max) / 2 - uc));
            var shapes = new HashSet<string>();
            // brinja nga ana e brendshme e qoshes, ku dalin etiketat
            (P2, P2) Inner((P2 A, P2 B) x, (P2 A, P2 B) y) { P2 at = ((s.Mid - C).Unit + (o.Mid - C).Unit) * 50; return ((x.A + x.B) * 0.5 - at).Len <= ((y.A + y.B) * 0.5 - at).Len ? x : y; }
            if (zone is not null)
                foreach (var b in wst.Bars.Where(b => b.Part == WallPart.Hoop))
                {
                    if (zone.Bend is { } bd && ((b.Curve[0].XY - bd.Ring[0]).Len < 5 || b.Shape == "C"))
                    {
                        // stafa e thyer që ndjek murin dhe stafa C e dy shufrave të kthesës
                        if (b.Shape == "C" && (b.Curve[0].XY - bd.Pair.A).Len > 60 || !shapes.Add(b.Shape + "|kthesa")) continue;
                        var rp = b.Curve.Select(q => M(q.XY)).ToList(); StirrupInPlan(d, b, rp, k);
                        if (book.PosOf.GetValueOrDefault(b) is > 0 and var bp)
                        {
                            // etiketa e unazës del te krahu i saj, larg kthesës; e stafës C te kthesa
                            var (qa, qb) = b.Shape == "C" ? (rp[0], rp[1]) : Inner((rp[0], rp[1]), (rp[4], rp[5]));
                            hoops[bp] = (qa, qb, b, b.Shape == "C" ? 0 : bd.Bars);
                        }
                        continue;
                    }
                    var us = b.Curve.Select(q => w.Local(q.XY).X).ToList();
                    if (us.Min() < zone.Min - 2 || us.Max() > zone.Max + 2 || !shapes.Add($"{us.Min():0}|{us.Max():0}")) continue;
                    var pts = b.Curve.Select(q => M(q.XY)).ToList(); StirrupInPlan(d, b, pts, k);
                    // etiketa del nga brinja e gjatë e stafës, te faqja e brendshme
                    int pos = book.PosOf.GetValueOrDefault(b); bool outer = us.Max() - us.Min() > zone.Max - zone.Min - 2;
                    var (ea, eb) = Inner((pts[0], pts[1]), (pts[2], pts[3]));
                    if (pos > 0 && outer) hoops[pos] = (ea, eb, b, hoops.TryGetValue(pos, out var h) ? h.N : 2 * zone.Bars.Count);
                }
        }
        // trashësitë
        foreach (var (w, win) in new[] { (s, ws), (o, wo) })
        {
            var wst = w.Storeys.First(q => q.Z0 <= zc && q.Z1 >= zc);
            double uc = w.Local(C).X;
            // jashtë skajit të prerë, që të mos presë etiketat e shufrave
            double sg = Math.Sign((win.U0 + win.U1) / 2 - uc), um = uc + sg * reach;
            var da = M(w.At(um, wst.Off - wst.T / 2)); var db = M(w.At(um, wst.Off + wst.T / 2));
            var outw = M(w.At(um + sg * 100, wst.Off)) - M(w.At(um, wst.Off));
            d.Add(new Dim(da, db, 6 * Math.Sign((db - da).Unit.Perp.Dot(outw)), sc, Layers.Dim));
        }
        // etiketat: në hapësirën e lirë brenda qoshes, në shtyllë; shufrat e murit që shkon horizontalisht në fletë më sipër (vija ndihmëse vertikale),
        // të tjerat më poshtë (vija ndihmëse horizontale), që vijat të mos kryqëzohen
        var inner = (s.Mid - C).Unit + (o.Mid - C).Unit;
        double qx = inner.X >= 0 ? 1 : -1, qy = inner.Y > 0 ? 1 : -1, half = Math.Max(st.T, o.Storeys.First(q => q.Z0 <= zc && q.Z1 >= zc).T) / 2 * k + 200 * k;
        foreach (var (pos, h) in hoops) labels[pos] = (h.A, h.B, h.Set, 0);
        // brenda çdo grupi: shufra që shkon më larg nga qoshja lidhet me flluskën më të largët, që vijat të mos priten
        static double Reach((P2 A, P2 B, RebarSet Set, double Len) q) => Math.Round(Math.Max(q.A.Len, q.B.Len));
        var flat = labels.Where(x => Math.Abs((x.Value.B - x.Value.A).X) >= Math.Abs((x.Value.B - x.Value.A).Y)).OrderByDescending(x => Reach(x.Value)).ThenBy(x => x.Key).ToList();
        var steep = labels.Except(flat).OrderBy(x => Reach(x.Value)).ThenBy(x => x.Key).ToList();
        bool rt = qx > 0;
        string Txt(int pos, RebarSet set) => set.Shape == "C" ? $"StØ{set.Dia}/{Num.Cm5(set.Spacing)} C te kthesa" : set.Part == WallPart.Hoop ? $"koloncina: {hoops[pos].N}Ø{pl.EndDia(st)} + StØ{set.Dia}/{Num.Cm5(set.Spacing)} e mbyllur" : set.Part == WallPart.Corner ? $"L Ø{set.Dia}/{Num.Cm5(pl.HStep(st))} (krahët ≥ l0 = {Num.Cm(r.WallLap(set.Dia))})" : $"Ø{set.Dia}/{Num.Cm5(pl.HStep(st))} {WallPart.Name(set.Part)}";
        var texts = labels.ToDictionary(x => x.Key, x => Txt(x.Key, x.Value.Set));
        // flluska e rreshtit dhe pika në shufër përballë saj, jo më afër se 2 mm nga fundi
        (P2 To, P2 At) Place(int row, (P2 A, P2 B, RebarSet Set, double Len) q)
        {
            bool f = row < flat.Count; var to = new P2(qx * (half + (f ? (flat.Count - 1 - row) * 5 : 0)), qy * (half + row * 5));
            // stafa C: pika te skaji më i afërt, që vija ndihmëse të mos kalojë mbi shufrat e tjera të kthesës
            if (q.Set.Shape == "C") { var (n0, n1) = (q.A - to).Len <= (q.B - to).Len ? (q.A, q.B) : (q.B, q.A); return (to + new P2(rt ? 2.2 : -2.2, 0), n0 + (n1 - n0).Unit * Math.Min(1, (n1 - n0).Len / 2)); }
            var e1 = (q.B - q.A).Unit; double ln = (q.B - q.A).Len, tq = Math.Abs(f ? e1.X : e1.Y) < 0.05 ? ln / 2 : (f ? (to.X - q.A.X) / e1.X : (to.Y - q.A.Y) / e1.Y);
            return (to + new P2(rt ? 2.2 : -2.2, 0), q.A + e1 * Math.Clamp(tq, Math.Min(2, ln / 2), Math.Max(ln - 2, ln / 2)));
        }
        // sa herë vijat ndihmëse priten me njëra-tjetrën ose kalojnë mbi flluskën a shkrimin e një rreshti tjetër
        int Clashes(IReadOnlyList<KeyValuePair<int, (P2 A, P2 B, RebarSet Set, double Len)>> order)
        {
            var ps = order.Select((x, i) => Place(i, x.Value)).ToList(); int n = 0;
            for (int i = 0; i < ps.Count; i++)
                for (int j = 0; j < ps.Count; j++)
                {
                    if (i == j) continue; var ((ti, ai), (tj, aj)) = (ps[i], ps[j]); P2 di = ai - ti, dj = aj - tj;
                    if (i < j && di.Cross(aj - ti) * di.Cross(tj - ti) < 0 && dj.Cross(ai - tj) * dj.Cross(ti - tj) < 0) n++;
                    double w = 3 + TextMetrics.Width(texts[order[j].Key], 1.8);
                    foreach (double h in new[] { -2.2, 0, 2.2 })
                    {
                        double q = Math.Abs(di.Y) < 1e-6 ? -1 : (tj.Y + h - ti.Y) / di.Y; if (q is <= 0 or >= 1) continue;
                        double x = (ti.X + di.X * q - tj.X) * qx; if (x > (h == 0 ? -2.4 : -1) && x < (h == 0 ? w : 1)) { n++; break; }
                    }
                }
            return n;
        }
        var rows = flat.Concat(steep).ToList(); int worst = Clashes(rows);
        if (worst > 0 && flat.Count <= 6 && steep.Count <= 6)
        {
            // renditja me më pak prerje; grupet mbeten (së pari ato me vijë ndihmëse vertikale)
            foreach (var x in Orders(flat)) if (Clashes(x.Concat(steep).ToList()) is var c && c < worst) (worst, rows) = (c, x.Concat(steep).ToList());
            var top = rows.Take(flat.Count).ToList();
            if (worst > 0) foreach (var x in Orders(steep)) if (Clashes(top.Concat(x).ToList()) is var c && c < worst) (worst, rows) = (c, top.Concat(x).ToList());
        }
        for (int row = 0; row < rows.Count; row++)
        {
            var (pos, q) = rows[row]; var (to, at) = Place(row, q); var ld = to - at;
            if (ld.Len > 2) d.L(at, at + ld.Unit * (ld.Len - 2), Layers.Thin);
            d.Add(new Circle(at, 0.3, Layers.Thin, true));
            d.Bubble(to, pos);
            d.T(to + new P2(rt ? 2.8 : -2.8, 0), 1.8, texts[pos], Layers.Text, rt ? HA.Left : HA.Right, VA.Middle);
        }
        d.Declutter();
        var e = d.Extents;
        d.T(new P2(e.MinX, e.MaxY + 4), 2.5, $"({s.Mark} / {o.Mark}, kuota {Num.Level(zc)} – rreshti i horizontaleve)", Layers.Text);
        d.ViewTitle(new P2(e.MinX, e.MaxY + 9), deg > 0 ? $"DETAJI I QOSHES {deg}° – PRERJE HORIZONTALE" : "DETAJI I QOSHES – PRERJE HORIZONTALE", $"SH. 1:{sc}", 4.0);
        return d;
    }

    /// <summary>Të gjitha renditjet e listës (deri në 6 rreshta).</summary>
    static IEnumerable<List<T>> Orders<T>(List<T> v)
    {
        if (v.Count <= 1) { yield return v.ToList(); yield break; }
        for (int i = 0; i < v.Count; i++)
            foreach (var x in Orders(v.Where((_, j) => j != i).ToList())) { x.Insert(0, v[i]); yield return x; }
    }

    static IEnumerable<(double, double)> Merge(List<(double A, double B)> v)
    {
        var res = new List<(double A, double B)>();
        foreach (var x in v.OrderBy(q => q.A))
            if (res.Count > 0 && x.A <= res[^1].B + 1e-6) res[^1] = (res[^1].A, Math.Max(res[^1].B, x.B));
            else res.Add(x);
        return res.Where(x => x.B - x.A > 1e-6);
    }

    /// <summary>Prerja e akseve të dy mureve te skajet më të afërta (te harku: tangjentet).</summary>
    static P2 AxisCross(WallStack a, WallStack b)
    {
        var (ua, ub) = new[] { (a.Base.U0, b.Base.U0), (a.Base.U0, b.Base.U1), (a.Base.U1, b.Base.U0), (a.Base.U1, b.Base.U1) }
            .MinBy(q => (a.At(q.Item1, a.Base.Off) - b.At(q.Item2, b.Base.Off)).Len);
        return LineX(a.At(ua, a.Base.Off), a.Dir(ua), b.At(ub, b.Base.Off), b.Dir(ub));
    }

    static P2 LineX(P2 p1, P2 d1, P2 p2, P2 d2)
    {
        double den = d1.Cross(d2);
        if (Math.Abs(den) < 1e-9) return p1;
        double t = (p2 - p1).Cross(d2) / den;
        return p1 + d1 * t;
    }

    // ================================================================== tabela e mureve

    /// <summary>Vlera e çdo kati; një herë kur të gjitha katet e kanë njësoj.</summary>
    static string Each(WallPlan pl, Func<WallStorey, string> t) => string.Join("; ", pl.Levels.Select(l => t(l.St)).Distinct());

    static Drawing WallsTable(List<WallStack> stacks, Dictionary<WallStack, WallPlan> plans, List<BType> types)
    {
        string[] head = { "Muri", "Tipi", "Vendi", "L (m)", "t (cm)", "H (m)", "Katet", "Vert. brenda", "Vert. nga dheu", "Horizontale", "Pesha (kg)" };
        double[] w = { 13, 9, 30, 11, 10, 11, 36, 19, 19, 19, 15 };
        var rows = new List<string[]>();
        double tot = 0;
        foreach (var s in stacks)
        {
            var pl = plans[s];
            var t = types.First(x => x.Stacks.Contains(s));
            double kg = s.Storeys.SelectMany(q => q.Bars).Sum(b => Urim.KgPerM(b.Dia) * b.BarLength / 1000 * b.Pieces);
            tot += kg;
            rows.Add(new[]
            {
                s.Mark, t.Name, s.Where, Num.F(s.Lw / 1000, "0.00"), Num.Cm(s.Base.T), Num.F(s.Hw / 1000, "0.00"),
                Range(s.Storeys, s.Storeys), Each(pl, x => pl.VText(x, -pl.Earth)), Each(pl, x => pl.VText(x, pl.Earth)), Each(pl, x => $"2×{pl.HTextOf(x)}"),
                Num.F(kg, "0"),
            });
        }
        var total = new[] { "GJITHSEJ", "", $"{stacks.Count} mure", Num.F(stacks.Sum(s => s.Lw) / 1000, "0.00"), "", "", "", "", "", "", Num.F(tot, "0") };
        return Blocks.Table("TABELA E MUREVE TË BAZAMENTIT", head, w, rows, total, 6.5,
            new[] { HA.Center, HA.Center, HA.Left, HA.Center, HA.Center, HA.Center, HA.Left, HA.Center, HA.Center, HA.Center, HA.Right });
    }

    // ================================================================== shënimet

    static List<string> BasementNotes(VkProject p, List<BType> types, Urim r)
    {
        var t = types[0]; var b = t.Plan.Basement; double quake = types.Max(x => x.Plan.Basement?.PQuake ?? 0);
        var n = new List<string>
        {
            $"Betoni {ConcreteClass.Text(p.Info, types.SelectMany(x => x.Stacks).SelectMany(s => s.Els.Select(e => (s.Mark, e))))} (për papërshkueshmëri a/c ≤ 0.55, vibrim i kujdesshëm), çeliku {p.Info.Steel}. Mbulesa: {Num.Cm5(r.CoverEarth)} cm nga dheu, {Num.Cm5(p.Info.CoverWall)} cm brenda.",
            "Kjo fletë vlen për TË GJITHA muret e bazamentit (tabela e mureve); armimi i çdo muri del në tabelën e hekurit sipas pozicioneve.",
            $"Llogaritja: presion dheu në qetësi K0 = {Num.F(r.SoilK0, "0.00")}, γ = {Num.F(r.SoilGamma, "0")} kN/m³, mbingarkesë q = {Num.F(r.Surcharge, "0")} kPa{(quake > 0 ? $", me tërmet edhe ΔP = α·S·γ·H = {Num.F(quake, "0")} kPa (EC8-5 E.9)" : "")}; ULS 1.35·G + 1.5·Q, çarjet me kombinimin pothuajse të përhershëm; muri si tra i vazhduar, i ngulitur në themel, soletat mbështetje.",
        };
        if (b is not null)
            n.Add($"Tipi {t.Name}: MEd = {Num.F(b.MSupport, "0.0")} kNm/m (baza, nga dheu), {Num.F(b.MSpan, "0.0")} kNm/m (hapësira, brenda); VEd = {Num.F(b.VEd, "0")} {(b.VEd <= b.VRdc * 1.005 ? "≤" : ">")} VRd,c = {Num.F(b.VRdc, "0")} kN/m{(b.VEd <= b.VRdc * 1.005 ? "" : " (NUK KALON: muri duhet më i trashë)")}; σs ≤ {Num.F(Math.Min(b.SigmaMaxIn, b.SigmaMaxOut), "0")} MPa për wk ≤ {Num.F(r.CrackWidth, "0.0#")} mm (EC2 7.3.3).");
        foreach (var x in types.Where(x => x.Plan.Basement is { Free: > 0 }))
            n.Add($"Tipi {x.Name} nuk ka soletë lart në një pjesë të tij: punon konsol {Num.F(x.Plan.Basement!.Free / 1000, "0.0#")} m{(x.Rep.Props.Any(q => q.Free && q.Z.Count == 2) ? ", i ngulitur poshtë" : " mbi mbështetjen e fundit")}, me MEd = {Num.F(x.Plan.Basement!.MSupport, "0")} kNm/m nga dheu. Mbushja bëhet pasi betoni i tij të ketë marrë fortësinë e plotë.");
        if (types.Select(x => x.Plan).FirstOrDefault(x => x.Levels.Any(l => l.Zones.Count > 0)) is { } cp)
            n.Add($"Ku muri ndryshon kënd ose takon një mur tjetër: koloncinë në gjithë lartësinë, me stafa të mbyllura Ø{cp.Dst}/{Num.Cm5(cp.SCrit)} cm dhe vertikale Ø{cp.De} në të dy krahët. Te këndet mbi 100° stafa është një e vetme dhe thyhet bashkë me murin; te këndet më të vogla stafat e dy krahëve kapërthehen.");
        if (types.Any(x => x.Stacks.Any(s => s.Storeys.Any(st => st.Columns.Count > 0)))) n.Add(ColumnNote);
        n.AddRange(new[]
        {
            r.WaterDepth >= 0 ? $"Ujë nëntokësor në {Num.F(r.WaterDepth, "0.0#")} m nën terren: llogaritur edhe presioni hidrostatik." : "Pa ujë nëntokësor në llogaritje – kontrollo me raportin gjeoteknik; me ujë duhet sistem 'kuti e bardhë/e zezë' i plotë.",
            $"Fugat e betonimit: horizontale mbi kicker {Num.Cm(r.Kicker)} cm (betonohet me themelin), vertikale çdo ≤ {Num.F(r.WallJointSpacing / 1000, "0.0")} m; në çdo fugë shirit ujëndalës PVC ose bentonit, sipërfaqja e ashpërsuar dhe e lagur.",
            $"Mbivendosjet: vertikalet mbi soletë l0 (Ø12 {Num.Cm(r.WallLap(12))}, Ø14 {Num.Cm(r.WallLap(14))}, Ø16 {Num.Cm(r.WallLap(16))} cm), horizontalet të zhvendosura 50%; te qoshet shufra L me krahë ≥ l0 në të dy muret.",
            "Ankerat mbështeten me këmbë mbi rrjetën e poshtme të themelit; vertikalet në majë kthehen në soletë. Lidhëse të mbyllura, asnjë shufër nuk mbaron në ajër.",
            "Hidroizolimi duhet të jetë i vazhduar nga themeli deri 30 cm mbi terren dhe të mbrohet para mbushjes. Mbushja bëhet VETËM pasi soleta e perdhes të ketë marrë fortësi (muri mbështetet te soletat).",
            "Tubi i drenazhit lidhet me pusetë kontrolli; pastrohet në çdo qoshe.",
        });
        return n;
    }
}
