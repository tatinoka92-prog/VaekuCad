using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët e detajeve të soletave me traveta K-ST (docs/TRAVETAT_MODELET.md §9, me ngjyrat VAEKU), një për çdo plan (ose plan TIP):
/// - brinjë të derdhura në vend, si Objekti D K.29 (shembulli i Urimit; <c>JoistDetails.cs</c>): fragmenti i soletës në një dhe në dy
///   drejtime 1:20, prerja në hapësirë dhe në mbështetje 1:10, brinja shpërndarëse, brezi i konsolës dhe specifikimi i stafave 1:10;
/// - traveta me tralicë: PRERJA TIP 1-1 me travetën dhe tralicën (Poz. 1), DETAJI 2 i brinjës shpërndarëse, DETAJI 3 i kryqëzimit;
/// - PRERJA GJATË BRINJËS për çdo tip dhe drejtim 1:20 me trarët e mbështetjes dhe stafat e tyre, brezat e plotë, ndërprerje në mes
///   kur drita është e gjatë;
/// - TABELA E BRINJËVE, TABELA E HEKURIT, përmbledhja dhe PLANI I TIPEVE TË BRINJËVE (poshtë djathtas, me akset).
/// Prerjet e njëjta të disa tipeve dalin një herë, me të gjitha markat te titulli. Kati që nuk nxë në një A1 ndahet në disa fletë
/// të mbushura (<c>JoistPages.cs</c>).
/// </summary>
public static partial class JoistSheet
{
    const double Gap = PileSheet.Gap;

    public static List<Sheet> All(VkProject p, Urim r, List<JoistFloor> floors, Func<string> next, List<string> log, SheetOptions? opt = null)
    {
        r = r.For(p.Info);
        var res = floors.SelectMany(jf => Pages(p.Scope(jf.Fl.Tower), r, jf, (opt ?? SheetOptions.Auto).For("K-ST", Owner(jf)), next)).ToList();
        foreach (var sh in res)
        {
            opt?.Apply(sh, p, r);
            foreach (var w in sh.Warnings) log.Add($"{sh.Code}: {w}");
        }
        return res;
    }

    /// <summary>I njëjti paralajmërim te shumë tipe del një herë: "TR1–TR7, TR9: …".</summary>
    internal static List<string> Together(IEnumerable<(string Type, string Text)> all)
    {
        return all.Distinct().GroupBy(x => x.Text).Select(g => $"{Marks(g.Select(x => x.Type))}: {g.Key}").ToList();
    }

    /// <summary>Markat me radhë, tri e më shumë njëra pas tjetrës si varg: "TR1–TR7, TR9".</summary>
    static string Marks(IEnumerable<string> marks)
    {
        static int No(string t) => int.TryParse(new string(t.Where(char.IsDigit).ToArray()), out int n) ? n : 0;
        var t = marks.Distinct().OrderBy(No).ThenBy(x => x).ToList(); var parts = new List<string>();
        for (int i = 0; i < t.Count;)
        {
            int j = i; while (j + 1 < t.Count && No(t[j + 1]) == No(t[j]) + 1) j++;
            parts.Add(j - i >= 2 ? $"{t[i]}–{t[j]}" : string.Join(", ", t.Skip(i).Take(j - i + 1))); i = j + 1;
        }
        return string.Join(", ", parts);
    }

    /// <summary>Çelësi i fletës K-ST: "TRAVETAT KATI 1 ÷ KATI 5".</summary>
    public static string Owner(JoistFloor jf) => "TRAVETAT " + jf.Name;

    static PileSheet.Content Content(VkProject p, Urim r, JoistFloor jf, SheetPick pk)
    {
        int sr = pk.View ?? 20, sd = pk.Section ?? 10;
        var head = Head(p, r, jf, sr, sd); var ribs = Ribs(p, r, jf, sr); var sch = PileSheet.Schedule(jf.Bars.Select(b => (b, jf.Same)));
        string tt = $"TABELA E HEKURIT – {jf.Name}";
        var tables = new List<Drawing> { PileSheet.Stack(Gap, TypeTable(jf), Blocks.SummaryTable(sch)) };
        if (sch.Rows.Count > 9) { int half = (sch.Rows.Count + 1) / 2; tables.Add(Blocks.BarTable(sch, tt, "kat", 0, half)); tables.Add(Blocks.BarTable(sch, tt + " (vazhdim)", "kat", half)); }
        else tables.Add(Blocks.BarTable(sch, tt, "kat"));
        // brinjët një nga një, ose në kolona me nga dy / tre: merret rregullimi i parë që nxë në fletën më të vogël
        // traveta me tralicë: rreshti i detajeve tip ndahet kur nuk nxë në një rresht
        var loose = jf.Panels.Any(x => x.R.JoistPrecast) ? Head(p, r, jf, sr, sd, loose: true) : null;
        List<Drawing> Order(int per, bool byLen = false, List<Drawing>? first = null) =>
            (first ?? head).Concat(per == 1 ? ribs : ribs.OrderBy(x => byLen ? Math.Round(x.Extents.W / 25) : 0).Chunk(per).Select(g => PileSheet.Stack(Gap, g)))
                .Append(PileSheet.Beside(Gap * 1.5, tables.ToArray())).Append(KeyPlan(p, r, jf)).ToList();
        return new PileSheet.Content(Order(1), Notes(p, r, jf), Title(jf), Scales(jf, sr, sd), Warnings(jf))
        {
            Key = Owner(jf), Owners = { Owner(jf) }, Alt = { Order(2), Order(2, true), Order(3), Order(3, true) },
        }.With(loose is null ? null : new() { Order(1, false, loose), Order(2, false, loose), Order(2, true, loose) });
    }

    static string Title(JoistFloor jf) => $"SOLETA ME TRAVETA – {jf.Name} – DETAJET E ARMIMIT";
    static string Scales(JoistFloor jf, int sr, int sd, bool big = false) => $"1:{Math.Min(sr, sd)}, 1:{Math.Max(sr, sd)}, 1:{KeyScale(jf, big)}";

    static List<string> Warnings(JoistFloor jf)
    {
        var warn = Together(jf.Panels.SelectMany(x => x.Warnings.Select(w => (x.Type, w))));
        foreach (var pn in jf.Panels.Where(x => x.Fail))
            warn.Add($"{pn.Type}: nuk kalon – {string.Join("; ", pn.Checks.Where(c => !c.Ok).Select(c => $"{c.Name} {c.Value} ({c.Limit}) → {c.Fix}"))}");
        return warn;
    }

    /// <summary>Detajet tip të katit: fragmenti, prerja në hapësirë dhe në mbështetje, stafat, traveta me tralicë.</summary>
    static List<Drawing> Head(VkProject p, Urim r, JoistFloor jf, int sr, int sd, bool loose = false)
    {
        var items = new List<Drawing>();
        // një prerje tip për çdo lloj travetash (brinja, blloku, shtresa, mbushja)
        var specs = Specs(jf);
        foreach (var rep in specs.Where(x => !x.R.JoistPrecast)) items.AddRange(Cast(p, jf, rep, specs.Count(x => !x.R.JoistPrecast) > 1, sr, sd));
        items.AddRange(CastStirrups(jf, sd));
        var pre = jf.Panels.Where(x => x.R.JoistPrecast).ToList();
        if (pre.Count > 0)
        {
            var row1 = specs.Where(x => x.R.JoistPrecast).Select((rep, q) => TipSection(p, rep, pre.Where(x => x.Spec == rep.Spec).ToList(), 5, q + 1)).ToList();
            if (pre.Any(x => x.Dirs.Any(d => d.DistRibs > 0))) row1.Add(DistDetail(p, r, jf, sd));
            if (pre.Any(x => x.Cross)) row1.Add(CrossDetail(p, r, jf, sd));
            if (pre.FirstOrDefault(x => x.Heads.Any()) is { } hp) row1.Add(HeadDetail(jf, hp, sd));
            if (loose) items.AddRange(row1); else items.Add(PileSheet.Beside(Gap * 1.5, row1.ToArray()));
        }
        return items;
    }

    static string Zm(double mm) => Num.F(mm / 10, "0.#");
    static List<JoistPanel> Specs(JoistFloor jf) => jf.Panels.GroupBy(x => x.Spec).OrderByDescending(g => g.Count()).Select(g => g.First()).ToList();
    static string Block(JoistPanel x) => x.R.JoistBrick ? $"bllok tulle {Zm(x.R.JoistBlock)}×{Zm(x.Hb)}" : x.Cross ? $"bllok EPS {Zm(x.R.JoistBlock)}×{Zm(x.R.JoistBlock)}×{Zm(x.Hb)}" : $"bllok EPS {Zm(x.R.JoistBlock)}×{Zm(x.Hb)}";

    /// <summary>Blloku në prerje: polisterol (mbushje) ose tullë me dhoma (muret e brendshme si te tulla e vërtetë).</summary>
    static void Fill(Drawing d, Func<double, double, P2> M, double a, double b, double hb, bool brick, double full)
    {
        var bl = new List<P2> { M(a, 0), M(b, 0), M(b, hb), M(a, hb) };
        d.Add(new Hatch(bl, brick ? Layers.LeanFill : Layers.InsulationFill));
        d.Add(new PLine(bl, true, Layers.Thin));
        if (!brick) return;
        double w = Math.Abs(b - a); int nx = Math.Max(1, (int)Math.Round(4 * w / Math.Max(full, 1))), nz = Math.Max(1, (int)Math.Round(hb / 90));
        double lo = Math.Min(a, b), t = 10, cw = (w - t) / nx - t, ch = (hb - t) / nz - t;
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                double x = lo + t + i * (cw + t), z = t + j * (ch + t);
                d.Add(new PLine(new List<P2> { M(x, z), M(x + cw, z), M(x + cw, z + ch), M(x, z + ch) }, true, Layers.Thin));
            }
    }

    // ==================================================================================================================
    // prerja tip tërthor brinjëve
    // ==================================================================================================================

    static Drawing TipSection(VkProject p, JoistPanel rep, List<JoistPanel> panels, int scale, int nr)
    {
        var r = rep.R;
        double k = 1.0 / scale, i = rep.I, bw = rep.Bw, h = rep.H, hb = rep.Hb, s = rep.Top, c = p.Info.CoverSlab;
        var d = new Drawing(nr == 1 ? "prerja tip" : $"prerja tip {nr}") { Tag = $"{JoistDesign.Kind}:{rep.Key}@{scale}" };
        P2 M(double x, double z) => new(x * k, z * k);
        double x0 = -bw / 2 - 250, x1 = i + bw / 2 + 250;
        var ribs = new[] { 0.0, i };
        // betoni: shtresa + brinjët (krehër)
        var poly = new List<P2> { M(x0, hb), M(x0, h), M(x1, h), M(x1, hb) };
        foreach (var xc in ribs.Reverse()) { poly.Add(M(xc + bw / 2, hb)); poly.Add(M(xc + bw / 2, 0)); poly.Add(M(xc - bw / 2, 0)); poly.Add(M(xc - bw / 2, hb)); }
        d.Add(new Hatch(poly, Layers.ConcreteFill));
        for (int q = 1; q < poly.Count; q++) d.L(poly[q - 1], poly[q], Layers.Concrete);
        // blloqet (gjysma në skaje)
        foreach (var (a, b) in new[] { (x0, -bw / 2), (bw / 2, i - bw / 2), (i + bw / 2, x1) })
            Fill(d, M, a, b, hb, r.JoistBrick, i - bw);
        PileSheet.Zig(d, M(x0, -30), M(x0, h + 30));
        PileSheet.Zig(d, M(x1, -30), M(x1, h + 30));
        // traveta (baza 12×4 me 2Ø në bazë dhe tralica)
        bool pre = r.JoistPrecast;
        var dirMax = panels.SelectMany(x => x.Dirs).ToList();
        int nAdd = dirMax.Max(x => x.NBot), dAdd = dirMax.Where(x => x.NBot > 0).Select(x => x.DiaBot).DefaultIfEmpty(12).Max();
        var top = dirMax.SelectMany(x => x.Top).Where(t => t.N > 0).OrderByDescending(t => t.N * Urim.Area(t.D)).FirstOrDefault();
        double zBase = c, zLat = Math.Min(hb - 10, c + r.JoistLattice);
        foreach (var xc in ribs)
        {
            if (pre)
            {
                var bs = new List<P2> { M(xc - 60, 0), M(xc + 60, 0), M(xc + 60, 40), M(xc - 60, 40) };
                d.Add(new Hatch(bs, Layers.LeanFill));
                d.Add(new PLine(bs, true, Layers.Thin));
                foreach (var sg in new[] { -1, 1 }) { d.Add(new Circle(M(xc + sg * 30, zBase), Math.Max(0.35, r.JoistBaseDia / 2.0 * k), Layers.Bar, true)); d.L(M(xc + sg * 30, zBase), M(xc, zLat), Layers.BarThin); }
                d.Add(new Circle(M(xc, zLat), Math.Max(0.3, 3.5 * k), Layers.Bar, true));
            }
            if (nAdd > 0)
                foreach (var dx in nAdd == 1 ? new[] { 0.0 } : new[] { -bw / 2 + c + dAdd / 2.0, bw / 2 - c - dAdd / 2.0 }) d.Of("poshtë", () =>
                    d.Add(new Circle(M(xc + dx * (pre ? 0.6 : 1), pre ? 40 + dAdd / 2.0 + 3 : c + dAdd / 2.0), Math.Max(0.35, dAdd / 2.0 * k), Layers.Bar, true)));
            if (top.N > 0)
                foreach (var dx in top.N == 1 ? new[] { 0.0 } : new[] { -22.0, 22.0 }) d.Of("sipër", () => d.Add(new Circle(M(xc + dx, h - c - top.D / 2.0), Math.Max(0.35, top.D / 2.0 * k), Layers.Bar, true)));
        }
        // rrjeta e shtresës: vija tërthor dhe pikat gjatë brinjëve
        double zm = hb + 6; d.Part = "rrjeta";
        d.Add(new PLine(new List<P2> { M(x0 + 20, zm), M(x1 - 20, zm) }, false, Layers.Bar));
        for (double x = x0 + 60; x < x1 - 30; x += rep.MeshS) d.Add(new Circle(M(x, zm + rep.MeshDia), Math.Max(0.3, rep.MeshDia / 2.0 * k), Layers.Bar, true));
        d.Part = null;
        // etiketat djathtas (kolonë)
        double tx = M(x1, 0).X + 6;
        void Lab(P2 at, double y, string text)
        {
            d.L(at, new P2(tx - 0.6, y), Layers.Thin);
            d.Add(new Circle(at, 0.25, Layers.Thin, true));
            d.T(new P2(tx, y), scale <= 5 ? 2.2 : 1.8, text, Layers.Text, HA.Left, VA.Middle);
        }
        double yT = M(0, h).Y + 3, dy = Math.Max(3.6, Math.Min(6, (h * k + 2) / 6));
        var lines = new List<(P2 At, string S)>
        {
            (M(i + bw / 2 + 120, h - 10), $"shtresa e betonit s = {Zm(s)} cm, {ConcreteClass.Join(p.Info, new[] { rep.S.Concrete })}"),
            (M(i * 0.75, zm), $"Poz. 5 rrjeta Ø{rep.MeshDia}/{Num.Cm5(rep.MeshS)}×{Num.Cm5(rep.MeshS)} (mbivendosje 30 cm)"),
        };
        if (top.N > 0) lines.Add((M(i + (top.N == 1 ? 0 : 22), h - c - top.D / 2.0), "Poz. 4 sipër te mbështetjet (tabela e brinjëve)"));
        lines.Add((M(i / 2, hb * 0.55), $"{Block(rep)} (pa rezistencë)"));
        if (pre) lines.Add((M(i, zLat), $"Poz. 1 traveta me tralicë h = {Zm(r.JoistLattice)}, {r.JoistBaseN}Ø{r.JoistBaseDia} në bazë"));
        if (nAdd > 0) lines.Add((M(i + (nAdd == 1 ? 0 : -bw / 2 + c + dAdd / 2.0) * (pre ? 0.6 : 1), pre ? 40 + dAdd / 2.0 + 3 : c + dAdd / 2.0), "Poz. 2 shtesë poshtë (tabela e brinjëve)"));
        if (pre) lines.Add((M(i + 50, 10), "baza e travetës 12×4 cm"));
        lines = lines.OrderByDescending(x => x.At.Y).ToList();
        for (int q = 0; q < lines.Count; q++) Lab(lines[q].At, yT - q * dy, lines[q].S);
        // kuotat
        double yd = M(0, 0).Y - 5;
        var xs = new[] { x0, -bw / 2, bw / 2, i - bw / 2, i + bw / 2, x1 };
        for (int q = 1; q < xs.Length; q++) d.Add(new Dim(new P2(xs[q - 1] * k, yd), new P2(xs[q] * k, yd), 0, scale, Layers.Dim, Zm(xs[q] - xs[q - 1])));
        d.Add(new Dim(new P2(0, yd - 5), new P2(i * k, yd - 5), 0, scale, Layers.Dim, $"i = {Zm(i)}"));
        double xd = M(x0, 0).X - 4;
        d.Add(new Dim(new P2(xd, hb * k), new P2(xd, 0), 0, scale, Layers.Dim));
        d.Add(new Dim(new P2(xd, h * k), new P2(xd, hb * k), 0, scale, Layers.Dim));
        d.Add(new Dim(new P2(xd - 5, h * k), new P2(xd - 5, 0), 0, scale, Layers.Dim));
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), $"PRERJA TIP {nr}-{nr} – SOLETË ME TRAVETA {(rep.Cross ? "TË KRYQËZUARA " : "")}h = {Zm(h)} ({Zm(hb)}+{Zm(s)})", $"SH. 1:{scale}");
        return d;
    }

    // ==================================================================================================================
    // brinja shpërndarëse dhe kryqëzimi
    // ==================================================================================================================

    static Drawing DistDetail(VkProject p, Urim r, JoistFloor jf, int scale)
    {
        var rep = jf.Panels.First(x => x.R.JoistPrecast && x.Dirs.Any(d => d.DistRibs > 0));
        double k = 1.0 / scale, bw = rep.Bw, h = rep.H, hb = rep.Hb, c = p.Info.CoverSlab, side = 380;
        var d = new Drawing("brinja shperndarese");
        P2 M(double x, double z) => new(x * k, z * k);
        double x0 = -bw / 2 - side, x1 = bw / 2 + side;
        var poly = new List<P2> { M(x0, hb), M(x0, h), M(x1, h), M(x1, hb), M(bw / 2, hb), M(bw / 2, 0), M(-bw / 2, 0), M(-bw / 2, hb) };
        d.Add(new Hatch(poly, Layers.ConcreteFill));
        for (int q = 1; q < poly.Count; q++) d.L(poly[q - 1], poly[q], Layers.Concrete);
        foreach (var (a, b) in new[] { (x0, -bw / 2), (bw / 2, x1) }) Fill(d, M, a, b, hb, rep.R.JoistBrick, rep.I - bw);
        PileSheet.Zig(d, M(x0, -30), M(x0, h + 30));
        PileSheet.Zig(d, M(x1, -30), M(x1, h + 30));
        // brinja kryesore prapa (vija e ndërprerë në fund të bllokut)
        d.Add(new PLine(new List<P2> { M(x0, 0), M(x1, 0) }, false, Layers.Hidden));
        double zb = c + 6, zt = h - c - 6, zm = hb + 6;
        var b6 = jf.Bars.FirstOrDefault(b => b.Name.StartsWith("Poz. 6 shpërndarëse poshtë"));
        var t6 = jf.Bars.FirstOrDefault(b => b.Name.StartsWith("Poz. 6 shpërndarëse sipër"));
        foreach (var dx in new[] { -bw / 2 + c + 6, bw / 2 - c - 6 }) d.Add(new Circle(M(dx, zb), Math.Max(0.4, 6 * k), Layers.Bar, true));
        d.Add(new Circle(M(0, zt), Math.Max(0.4, 6 * k), Layers.Bar, true));
        d.Add(new PLine(new List<P2> { M(x0 + 20, zm), M(x1 - 20, zm) }, false, Layers.Bar));
        for (double x = x0 + 60; x < x1 - 30; x += rep.MeshS) d.Add(new Circle(M(x, zm + rep.MeshDia), Math.Max(0.3, rep.MeshDia / 2.0 * k), Layers.Bar, true));
        double tx = M(x1, 0).X + 6;
        void Lab(P2 at, double y, int nr, string text)
        {
            d.L(at, new P2(tx - 0.6, y), Layers.Thin);
            if (nr > 0) PileSheet.Tag(d, new P2(tx - 2.2 + 2.2, y), nr, text, true, 1.8);
            else d.T(new P2(tx, y), 1.8, text, Layers.Text, HA.Left, VA.Middle);
        }
        double yT = M(0, h).Y + 2;
        if (t6 is not null) Lab(M(0, zt), yT, t6.Nr, "1Ø12 sipër");
        Lab(M(side * 0.6, zm), yT - 4.2, 0, $"Poz. 5 rrjeta Ø{rep.MeshDia}/{Num.Cm5(rep.MeshS)}");
        Lab(M(bw / 2 + side * 0.5, hb * 0.5), yT - 8.4, 0, rep.R.JoistBrick ? "bllok tulle" : "bllok i prerë (EPS)");
        if (b6 is not null) Lab(M(bw / 2 - c - 6, zb), yT - 12.6, b6.Nr, "2Ø12 poshtë");
        double yd = M(0, 0).Y - 5;
        d.Add(new Dim(new P2(-bw / 2 * k, yd), new P2(bw / 2 * k, yd), 0, scale, Layers.Dim, Zm(bw)));
        var e = d.Extents;
        d.T(new P2(e.MinX, e.MinY - 2), 1.6, "1 brinjë për l = 4.5–6.5 m, 2 për l > 6.5 m; ankorohet lbd në trarët anësorë", Layers.Text, HA.Left, VA.Top);
        e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), "DETAJI 2 – BRINJA SHPËRNDARËSE (Poz. 6)", $"SH. 1:{scale}");
        return d;
    }

    static Drawing CrossDetail(VkProject p, Urim r, JoistFloor jf, int scale)
    {
        var rep = jf.Panels.First(x => x.R.JoistPrecast && x.Cross);
        double k = 1.0 / scale, bw = rep.Bw, a = bw / 2 + 300, c = p.Info.CoverSlab;
        var d = new Drawing("kryqezimi");
        P2 M(double x, double y) => new(x * k, y * k);
        // blloqet në 4 qoshet
        foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
        {
            double xa = sx * bw / 2, xb = sx * a, ya = sy * bw / 2, yb = sy * a;
            var bl = new List<P2> { M(xa, ya), M(xb, ya), M(xb, yb), M(xa, yb) };
            d.Add(new Hatch(bl, rep.R.JoistBrick ? Layers.LeanFill : Layers.InsulationFill));
            d.Add(new PLine(bl, true, Layers.Thin));
        }
        // brinjët
        foreach (var (u, v) in new[] { (new P2(1, 0), new P2(0, 1)), (new P2(0, 1), new P2(1, 0)) })
        {
            d.L(M(-a * u.X + bw / 2 * v.X, -a * u.Y + bw / 2 * v.Y), M(a * u.X + bw / 2 * v.X, a * u.Y + bw / 2 * v.Y), Layers.Concrete);
            d.L(M(-a * u.X - bw / 2 * v.X, -a * u.Y - bw / 2 * v.Y), M(a * u.X - bw / 2 * v.X, a * u.Y - bw / 2 * v.Y), Layers.Concrete);
        }
        var dx = rep.Dirs[0]; var dy = rep.Dirs[1];
        double ox = bw / 2 - c - dx.DiaMax / 2.0;
        foreach (var sg in new[] { -1, 1 })
        {
            d.L(M(-a + 20, sg * ox), M(a - 20, sg * ox), Layers.Bar);
            d.L(M(sg * (ox - 8), -a + 20), M(sg * (ox - 8), a - 20), Layers.Stirrup);
        }
        double tx = M(a, 0).X + 5;
        d.L(M(a - 80, ox), new P2(tx - 0.6, M(0, a).Y - 1), Layers.Thin);
        d.T(new P2(tx, M(0, a).Y - 1), 1.8, $"brinja X: {dx.BotText} – shtresa e poshtme", Layers.Text, HA.Left, VA.Middle);
        d.L(M(ox - 8, a - 120), new P2(tx - 0.6, M(0, a).Y - 5), Layers.Thin);
        d.T(new P2(tx, M(0, a).Y - 5), 1.8, $"brinja Y: {dy.BotText} – sipër X-it", Layers.Text, HA.Left, VA.Middle);
        d.T(new P2(tx, M(0, a).Y - 9), 1.8, "drejtimi i shkurtër merr shtresën e poshtme", Layers.Text, HA.Left, VA.Middle);
        d.T(new P2(tx, M(0, a).Y - 13), 1.8, $"blloqe {Zm(rep.R.JoistBlock)}×{Zm(rep.R.JoistBlock)}, i = {Zm(rep.I)} në X dhe Y", Layers.Text, HA.Left, VA.Middle);
        double yd = M(0, -a).Y - 4;
        d.Add(new Dim(new P2(-bw / 2 * k, yd), new P2(bw / 2 * k, yd), 0, scale, Layers.Dim, Zm(bw)));
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), "DETAJI 3 – KRYQËZIMI I BRINJËVE (PLAN)", $"SH. 1:{scale}");
        return d;
    }

    // ==================================================================================================================
    // prerja gjatë brinjës
    // ==================================================================================================================

    /// <summary>
    /// PRERJA GJATË BRINJËS për çdo tip dhe drejtim. Prerjet që dalin të njëjta (të njëjtat pozicione, kuota dhe mbështetje, vetëm forcat
    /// ndryshojnë) vizatohen një herë me të gjitha markat; <paramref name="wide"/> = gjerësia më e madhe në letër (ndërprerja afrohet).
    /// </summary>
    static List<Drawing> Ribs(VkProject p, Urim r, JoistFloor jf, int scale, double wide = 0)
    {
        double keep = 1400, stub = 500;
        if (wide > 0)
        {
            double tb = jf.Types.SelectMany(t => t.Rep.Dirs.Concat(t.Rep.Zones)).Max(x => x.T.Sum());
            stub = 300; keep = Math.Clamp(Math.Floor((wide * scale - tb - 2 * stub - 120 - 11 * scale) / 2 / 50) * 50, 900, 1400);
        }
        var all = jf.Types.SelectMany(t => t.Rep.Dirs.Concat(t.Rep.Zones).Select(dr => (T: t, Dir: dr, D: RibSection(p, jf, t, dr, scale, keep, stub)))).ToList();
        return all.GroupBy(x => Look(x.D)).Select(g => { var d = g.First().D; RibHead(d, g.Select(x => (x.T, x.Dir)).ToList(), scale); return d; }).ToList();
    }

    /// <summary>Si duket prerja: shkrimet, kuotat dhe përmasat, pa titullin dhe pa forcat.</summary>
    static string Look(Drawing d)
    {
        var e = d.Extents;
        return $"{e.W:0.0}×{e.H:0.0}|{d.Items.Count}|" + string.Join("|", d.Items.Select(i => i switch
        {
            Text t => $"{t.S}@{Math.Round(t.At.X - e.MinX)}", Dim m => m.Override ?? Num.Cm((m.B - m.A).Len * m.Scale), _ => "",
        }).Where(x => x.Length > 0));
    }

    static string Where(JoistType t, JoistDir dr) =>
        dr.Zone ? " – CEPI I LIRË" + (t.Rep.Zones.Count > 1 ? $" {t.Rep.Zones.IndexOf(dr) + 1}" : "") : t.Rep.Cross ? (dr.First ? " – X" : " – Y") : "";

    /// <summary>Fusha e panelit për shufrat e brinjës: Poz. 2 poshtë, Poz. 4 sipër (te cepi i lirë "konsola"); lidhëset (Poz. 3) i vë programi.</summary>
    static string? PartOf(int poz, JoistDir dr) => poz == 2 ? "poshtë" : poz == 4 ? dr.Zone ? "konsola" : "sipër" : null;

    static Drawing RibSection(VkProject p, JoistFloor jf, JoistType t, JoistDir dr, int scale, double keep = 1400, double stub = 500)
    {
        var pn = t.Rep; var r = pn.R;
        double k = 1.0 / scale, h = pn.H, hb = pn.Hb, ln = dr.Ln, c = p.Info.CoverSlab;
        var d = new Drawing("brinja " + t.Mark + Where(t, dr)) { Tag = $"{JoistDesign.Kind}:{pn.Key}@{scale}" };
        double xL = -dr.T[0] - (dr.Ends[0] == JoistEnd.Cont ? stub : 0), xR = ln + dr.T[1] + (dr.Ends[1] == JoistEnd.Cont ? stub : 0);
        bool brk = ln > 2 * keep + 700;
        double cutA = keep, cutB = ln - keep, shift = brk ? cutB - cutA - 120 : 0;
        double X(double x) => !brk || x <= cutA ? x : x >= cutB ? x - shift : cutA + (x - cutA) / (cutB - cutA) * 120;
        P2 M(double x, double z) => new(X(x) * k, z * k);
        double hs0 = dr.T[0] > 0 ? Math.Max(dr.Hs[0], h + 150) : 0, hs1 = dr.T[1] > 0 ? Math.Max(dr.Hs[1], h + 150) : 0;
        // betoni: konturi me trarët (pjesët e prera me ndërprerje)
        var pts = new List<(double X, double Z)> { (xL, h), (xR, h) };
        if (dr.Ends[1] == JoistEnd.Cont) pts.Add((xR, 0));
        if (dr.T[1] > 0) { pts.Add((ln + dr.T[1], 0)); pts.Add((ln + dr.T[1], h - hs1)); pts.Add((ln, h - hs1)); }
        pts.Add((ln, 0));
        if (brk) { pts.Add((cutB, 0)); pts.Add((cutA, 0)); }
        pts.Add((0, 0));
        if (dr.T[0] > 0) { pts.Add((0, h - hs0)); pts.Add((-dr.T[0], h - hs0)); pts.Add((-dr.T[0], 0)); }
        if (dr.Ends[0] == JoistEnd.Cont) pts.Add((xL, 0));
        var poly = pts.Select(q => M(q.X, q.Z)).ToList();
        if (brk)
        {
            // dy dritare: pa betonin e ndërprerjes
            foreach (var pl in new[] { Window(pts, double.MinValue, cutA), Window(pts, cutB, double.MaxValue) })
            {
                var pp = pl.Select(q => M(q.X, q.Z)).ToList();
                d.Add(new Hatch(pp, Layers.ConcreteFill));
            }
        }
        else d.Add(new Hatch(poly, Layers.ConcreteFill));
        for (int q = 0; q < pts.Count; q++)
        {
            var a = pts[q]; var b = pts[(q + 1) % pts.Count];
            bool vertBreak = Math.Abs(a.X - b.X) < 1 && (Math.Abs(a.X - xL) < 1 && dr.Ends[0] == JoistEnd.Cont || Math.Abs(a.X - xR) < 1 && dr.Ends[1] == JoistEnd.Cont);
            bool gap = brk && Math.Abs(a.Z - b.Z) < 1 && Math.Min(a.X, b.X) >= cutA - 1 && Math.Max(a.X, b.X) <= cutB + 1;
            if (vertBreak) { PileSheet.Zig(d, M(a.X, h + 40), M(a.X, -40)); continue; }
            if (gap) continue;
            if (brk && Math.Abs(a.Z - b.Z) < 1 && a.Z > h - 1 && Math.Min(a.X, b.X) < cutA && Math.Max(a.X, b.X) > cutB)
            {
                d.L(M(Math.Min(a.X, b.X), h), M(cutA, h), Layers.Concrete); d.L(M(cutB, h), M(Math.Max(a.X, b.X), h), Layers.Concrete);
                continue;
            }
            d.L(M(a.X, a.Z), M(b.X, b.Z), Layers.Concrete);
        }
        if (brk) { PileSheet.Zig(d, M(cutA, h + 40), M(cutA, -40)); PileSheet.Zig(d, M(cutB, h + 40), M(cutB, -40)); }
        // blloqet prapa (vija e ndërprerë në hb) jashtë brezave të plotë dhe fundi i brezave
        double b0 = dr.Ends[0] == JoistEnd.Free ? 0 : dr.Band[0], b1 = dr.Band[1];
        Seg(d, M, b0, ln - b1, hb, brk, cutA, cutB, Layers.Hidden);
        foreach (var bx in new[] { b0, ln - b1 }) if (bx > 1 && bx < ln - 1) d.L(M(bx, 0), M(bx, hb), Layers.Hidden);
        // trarët: stafa dhe 4 shufra
        for (int e = 0; e < 2; e++)
        {
            if (dr.T[e] <= 0) continue;
            double xa = e == 0 ? -dr.T[0] : ln, xb = e == 0 ? 0 : ln + dr.T[1], hs = e == 0 ? hs0 : hs1;
            var st = new List<P2> { M(xa + 30, h - 30), M(xb - 30, h - 30), M(xb - 30, h - hs + 30), M(xa + 30, h - hs + 30) };
            d.Add(new PLine(st, true, Layers.Stirrup));
            foreach (var q in st) d.Add(new Circle(q, 0.45, Layers.Bar, true));
        }
        // traveta: baza, tralica, hekuri i bazës (Poz. 1)
        if (r.JoistPrecast)
        {
            double xa = dr.T[0] > 0 ? -Math.Min(80, dr.T[0] / 2) : 0, xb = ln + (dr.T[1] > 0 ? Math.Min(80, dr.T[1] / 2) : 0);
            Seg(d, M, xa, xb, 40, brk, cutA, cutB, Layers.Thin);
            Seg(d, M, xa, xb, c, brk, cutA, cutB, Layers.Bar);
            double zl = Math.Min(hb - 10, c + r.JoistLattice);
            Seg(d, M, xa + 40, xb - 40, zl, brk, cutA, cutB, Layers.BarThin);
            for (double x = xa + 40; x < xb - 140; x += 200)
            {
                if (brk && x > cutA - 200 && x < cutB) continue;
                d.L(M(x, c), M(x + 100, zl), Layers.BarThin); d.L(M(x + 100, zl), M(x + 200, c), Layers.BarThin);
            }
        }
        // brinja e derdhur: stafat e mbyllura dhe brezi në majën e konsolës
        foreach (var x in dr.StX) if (!(brk && x > cutA - 10 && x < cutB + 10)) d.Of("stafat", () => d.L(M(x, c), M(x, h - c), Layers.Stirrup));
        if (dr.Tip >= 0 && !r.JoistPrecast && r.JoistTipBand > 0)
        {
            double tb = Math.Min(r.JoistTipBand, ln / 2), x0 = dr.Tip == 0 ? 0 : ln - tb, x1 = x0 + tb, xi = dr.Tip == 0 ? x1 : x0;
            d.L(M(xi, 0), M(xi, hb), Layers.Hidden);
            var st = new List<P2> { M(x0 + c, h - c), M(x1 - c, h - c), M(x1 - c, c), M(x0 + c, c) };
            d.Add(new PLine(st, true, Layers.Stirrup));
            foreach (var z in new[] { c + 14, h - c - 14 })
                foreach (var x in new[] { x0 + c + 14, (x0 + x1) / 2, x1 - c - 14 }) d.Add(new Circle(M(x, z), 0.45, Layers.Bar, true));
        }
        // shufrat e brinjës
        var bars = JoistDesign.RibBarsNumbered(r, jf, pn, dr);
        // shufrat që kalojnë te fqinji priten në skajin e copës së vizatuar
        double cl0 = xL + (dr.Ends[0] == JoistEnd.Cont ? 40 : -1e6), cl1 = xR - (dr.Ends[1] == JoistEnd.Cont ? 40 : -1e6);
        P2 Cl(P2 q) => new(Math.Clamp(q.X, cl0, cl1), q.Y);
        foreach (var b in bars)
            for (int q = 1; q < b.Path.Count; q++)
            {
                if (b.Path[q - 1].X < cl0 && b.Path[q].X < cl0 || b.Path[q - 1].X > cl1 && b.Path[q].X > cl1) continue;   // këmba te fqinji nuk duket
                var a0 = Cl(b.Path[q - 1]); var a1 = Cl(b.Path[q]);
                if ((a1 - a0).Len > 1) d.Of(PartOf(b.Poz, dr), () => Seg2(d, M, a0, a1, brk, cutA, cutB, Layers.Bar));
            }
        // brinjët shpërndarëse (pikat në prerje)
        if (dr.DistRibs > 0)
            for (int j = 1; j <= dr.DistRibs; j++)
            {
                double x = ln * j / (dr.DistRibs + 1);
                if (brk && x > cutA && x < cutB) continue;
                d.Add(new Circle(M(x, c + 6), 0.5, Layers.Bar, true)); d.Add(new Circle(M(x, h - c - 16), 0.5, Layers.Bar, true));
            }
        // ---- etiketat: sipër mbi soletë, poshtë nën trarë
        double yTop = M(0, h).Y + 5, yBot = Math.Min(M(0, h - Math.Max(hs0, hs1)).Y, M(0, 0).Y) - 4;
        string Bt(int n, int dia, double len) => $"{n}Ø{dia} L={Num.Cm(len)}";
        var placedTop = new List<double>(); var placedBot = new List<(double X, double Y)>();
        double Len(List<P2> pth) { double s = 0; for (int q = 1; q < pth.Count; q++) s += (pth[q] - pth[q - 1]).Len; return Num.Up(s, 50); }
        var tops = new List<(P2 At, int Nr, string S, bool Right, double X0, double X1)>();
        foreach (var b in bars.Where(b => b.Poz == 4))
        {
            int ml = Enumerable.Range(1, b.Path.Count - 1).OrderByDescending(q => (b.Path[q] - b.Path[q - 1]).Len).First();   // pjesa e gjatë, jo këmba
            var mid = (b.Path[ml - 1] + b.Path[ml]) / 2;
            if (b.End == 0) mid = new P2(Math.Max(Math.Min(mid.X, 600), b.Path.Min(q => q.X) + 200), mid.Y);
            if (b.End == 1) mid = new P2(Math.Min(Math.Max(mid.X, ln - 600), b.Path.Max(q => q.X) - 200), mid.Y);
            tops.Add((M(mid.X, mid.Y), b.Nr, Bt(b.N, b.Dia, Len(b.Path)) + " sipër", b.End == 0, M(Math.Max(b.Path.Min(q => q.X), cl0) + 60, 0).X, M(Math.Min(b.Path.Max(q => q.X), cl1) - 60, 0).X));
        }
        // dy etiketat që shikojnë nga njëra-tjetra nuk takohen: treguesit afrohen te mbështetjet, gjithmonë mbi shufrën e vet
        double Wt(string s) => 5.1 + TextMetrics.Width(s, 1.8);
        if (tops.Count == 2 && tops[0] is { Right: true } l0 && tops[1] is { Right: false } l1 && l0.At.X + Wt(l0.S) + Wt(l1.S) - l1.At.X is > 0 and var over)
        {
            tops[0] = l0 with { At = new P2(Math.Max(l0.At.X - over / 2, Math.Min(l0.X0, l0.At.X)), l0.At.Y) };
            tops[1] = l1 with { At = new P2(Math.Min(l1.At.X + over / 2, Math.Max(l1.X1, l1.At.X)), l1.At.Y) };
        }
        // hapësira shumë e ngushtë: treguesit s'kanë ku afrohen më, etiketa e dytë del një rresht më lart
        double up = tops.Count == 2 && tops[0].Right && !tops[1].Right && tops[0].At.X + Wt(tops[0].S) + Wt(tops[1].S) > tops[1].At.X + 0.3 ? 4.4 : 0;
        for (int i = 0; i < tops.Count; i++) { var q = tops[i]; var lt = new P2(q.At.X, yTop + (i == 1 ? up : 0)); d.L(q.At, lt, Layers.Thin); d.Of(PartOf(4, dr), () => PileSheet.Tag(d, lt, q.Nr, q.S, q.Right, 1.8)); }
        int nb = 0;
        foreach (var b in bars.Where(b => b.Poz is 2 or 3).OrderBy(b => b.Poz))
        {
            double xm = b.Poz == 2 ? ln * 0.5 : b.End == 0 ? Math.Min(b.Path.Max(q => q.X) - 150, 450) : Math.Max(b.Path.Min(q => q.X) + 150, ln - 450);
            if (brk && xm > cutA && xm < cutB) xm = cutA - 200;
            var at = M(xm, b.Path.Count > 2 ? b.Path[^1].Y : b.Path[0].Y);
            double yy = yBot - (b.Poz == 2 ? 0 : 5.5);
            bool right = b.End != 1;
            var lt = new P2(at.X, yy);
            d.L(at, lt, Layers.Thin);
            d.Of(PartOf(b.Poz, dr), () => PileSheet.Tag(d, lt, b.Nr, Bt(b.N, b.Dia, Len(b.Path)) + (b.Poz != 2 ? " lidhëse" : r.JoistPrecast ? " shtesë" : " poshtë"), right, 1.8));
            nb++;
        }
        if (dr.StDia > 0)
        {
            // stafa: treguesi nga stafa më e afërt me anën ku ka vend
            double want = dr.Tip == 0 ? ln * 0.6 : Math.Min(ln * 0.4, brk ? cutA * 0.45 : ln);
            var free = dr.StX.Where(x => !(brk && x > cutA - 10 && x < cutB + 10)).ToList();
            if (free.Count > 0)
            {
                double xs0 = free.OrderBy(x => Math.Abs(x - want)).First();
                var at = M(xs0, hb * 0.45);
                var lt = new P2(at.X, yBot - 5.5);
                d.L(at, lt, Layers.Thin);
                d.Add(new Circle(at, 0.3, Layers.Stirrup, true)); d.Part = "stafat";
                PileSheet.Tag(d, lt, JoistDesign.NrOf(jf, JoistDesign.Rib, pn.Bw, pn, dr.StDia), $"{dr.StX.Count}St{dr.StText} L={Num.Cm(JoistDesign.StirrupLen(r, JoistDesign.StirrupBox(pn.Bw, pn).B, JoistDesign.StirrupBox(pn.Bw, pn).H, dr.StDia))}", true, 1.8); d.Part = null;
            }
        }
        if (r.JoistPrecast)
        {
            double xm = Math.Min(ln * 0.3, cutA - 300);
            var at = M(xm, c);
            var lt = new P2(at.X, yBot - (bars.Any(b => b.Poz == 2) ? 11 : 0) - (nb > 0 && !bars.Any(b => b.Poz == 2) ? 11 : 0));
            d.L(at, lt, Layers.Thin);
            d.T(lt + new P2(1, 0), 1.8, $"Poz. 1 traveta, {dr.NBase}Ø{dr.DiaBase} në bazë (prodhuesi)", Layers.Text, HA.Left, VA.Middle);
        }
        if (dr.DistRibs > 0 && r.JoistPrecast)
        {
            double x = ln / (dr.DistRibs + 1);
            if (!(brk && x > cutA && x < cutB))
            {
                var at = M(x, h - c - 16);
                d.L(at, new P2(at.X + 6, yTop), Layers.Thin);
                d.T(new P2(at.X + 7, yTop), 1.8, $"Poz. 6 brinjë shpërndarëse ({dr.DistRibs})", Layers.Text, HA.Left, VA.Middle);
            }
            else d.T(M((cutA + cutB) / 2, h) + new P2(0, 1.2), 1.6, $"brinjë shpërndarëse ({dr.DistRibs}) – det. 2", Layers.Text, HA.Center, VA.Bottom);
        }
        // kuotat
        var ex = d.Extents;
        double yd = ex.MinY - 4;
        var xs = new List<double>();
        if (dr.T[0] > 0) xs.Add(-dr.T[0]);
        xs.Add(0);
        if (dr.Band[0] > 0 && dr.Ends[0] != JoistEnd.Free) xs.Add(dr.Band[0]);
        if (dr.Band[1] > 0) xs.Add(ln - dr.Band[1]);
        if (dr.StLen[0] > 0 && dr.Band[0] <= 0) xs.Add(dr.StLen[0]);
        if (dr.StLen[1] > 0 && dr.Band[1] <= 0) xs.Add(ln - dr.StLen[1]);
        if (dr.Tip >= 0 && !r.JoistPrecast && r.JoistTipBand > 0) xs.Add(dr.Tip == 0 ? r.JoistTipBand : ln - r.JoistTipBand);
        xs.Add(ln);
        if (dr.T[1] > 0) xs.Add(ln + dr.T[1]);
        xs = xs.Distinct().OrderBy(x => x).ToList();
        for (int q = 1; q < xs.Count; q++)
        {
            bool span = xs[q - 1] >= 0 && xs[q] <= ln && xs[q] - xs[q - 1] > ln * 0.5;
            d.Add(new Dim(new P2(X(xs[q - 1]) * k, yd), new P2(X(xs[q]) * k, yd), 0, scale, Layers.Dim, span || brk && xs[q - 1] < cutA && xs[q] > cutB ? Num.Cm(xs[q] - xs[q - 1]) : null));
        }
        d.Add(new Dim(new P2(X(0) * k, yd - 5), new P2(X(ln) * k, yd - 5), 0, scale, Layers.Dim, $"ln = {Num.Cm(ln)}"));
        double xr = M(xR, 0).X + 3;
        d.Add(new Dim(new P2(xr, h * k), new P2(xr, 0), 0, scale, Layers.Dim));
        if (dr.Band.Any(b => b > 0))
        {
            var bb = Array.FindIndex(dr.Band, b => b > 0);
            double xm = bb == 0 ? dr.Band[0] / 2 : ln - dr.Band[1] / 2;
            d.T(M(xm, hb * 0.82), 1.5, "brez", Layers.Text, HA.Center, VA.Middle);
        }
        return d;
    }

    /// <summary>Titulli i prerjes dhe rreshti me panelet, brinjët dhe forcat (më e madhja e tipeve me të njëjtën prerje).</summary>
    static void RibHead(Drawing d, List<(JoistType T, JoistDir Dir)> of, int scale)
    {
        var (_, dr) = of[0]; var r = of[0].T.Rep.R; double ln = dr.Ln; var ex = d.Extents; bool many = of.Count > 1;
        int np = of.Select(x => x.T).Distinct().Sum(x => x.Panels.Count), n0 = of.Min(x => x.Dir.Ribs), n1 = of.Max(x => x.Dir.Ribs); string eq = many ? "≤" : "=";
        string dist = dr.DistRibs == 0 || r.JoistPrecast ? "" : dr.DistRibs == 1 ? $"; brinja shpërndarëse në mes ({Num.Cm(ln / 2)} cm nga faqja)" : $"; {dr.DistRibs} brinjë shpërndarëse çdo {Num.Cm(ln / (dr.DistRibs + 1))} cm";
        string ends = dr.Tip >= 0 ? "konsol" : $"{dr.EndName(0)} / {dr.EndName(1)}";
        d.T(new P2(ex.MinX, ex.MaxY + 2.5), 1.8, $"{np} panel{(np == 1 ? "" : "e")}, {(n0 == n1 ? $"{n0}" : $"{n0}–{n1}")} brinjë/panel, {(dr.Tip >= 0 ? "" : "skajet ")}{ends}; {(dr.Tip >= 0 ? $"M− {eq} {of.Max(x => x.Dir.MSup.Max()):0.0}" : $"M+ {eq} {of.Max(x => x.Dir.MSpan):0.0}")} kNm, VEd {eq} {of.Max(x => x.Dir.V.Max()):0.0} kN për brinjë{dist}",
            Layers.Text, HA.Left, VA.Bottom);
        ex = d.Extents;
        string name = string.Join("; ", of.GroupBy(x => Where(x.T, x.Dir)).Select(g => Marks(g.Select(x => x.T.Mark)) + g.Key));
        d.ViewTitle(new P2(ex.MinX, ex.MaxY + 4), $"PRERJA GJATË BRINJËS – {name}", $"SH. 1:{scale}");
    }

    /// <summary>Prerja gjatë brinjës (drejtimi kryesor) 1:20 për redaktorin live.</summary>
    /// <summary>Skeda "Armimi": prerja gjatë brinjës për çdo drejtim dhe për çdo zonë konsoli (aty janë shufrat e "konsola").</summary>
    public static List<(string Title, Drawing D)> BenchViews(VkProject p, JoistFloor jf, JoistType t, int sc) =>
        t.Rep.Dirs.Concat(t.Rep.Zones).Select(dr => { var d = RibSection(p, jf, t, dr, sc); RibHead(d, new() { (t, dr) }, sc); return ("", d); }).Append(("", TipSection(p, t.Rep, t.Panels, 10, 1))).ToList();

    public static Drawing RibView(VkProject p, Urim r, JoistFloor jf, JoistType t)
    {
        var d = RibSection(p, jf, t, t.Rep.Dirs[0], 20); RibHead(d, new() { (t, t.Rep.Dirs[0]) }, 20); return d;
    }

    /// <summary>Poligoni i prerë në dritaren [a, b] sipas x (prerje e thjeshtë me vija vertikale).</summary>
    static List<(double X, double Z)> Window(List<(double X, double Z)> pts, double a, double b)
    {
        var poly = pts.Select(q => new P2(q.X, q.Z)).ToList();
        var clip = new List<P2> { new(Math.Max(a, -1e6), -1e6), new(Math.Min(b, 1e6), -1e6), new(Math.Min(b, 1e6), 1e6), new(Math.Max(a, -1e6), 1e6) };
        return PlanSheet.ClipConvex(poly, clip).Select(q => (q.X, q.Y)).ToList();
    }

    static void Seg(Drawing d, Func<double, double, P2> M, double xa, double xb, double z, bool brk, double cutA, double cutB, string layer) =>
        Seg2(d, M, new P2(xa, z), new P2(xb, z), brk, cutA, cutB, layer);

    static void Seg2(Drawing d, Func<double, double, P2> M, P2 a, P2 b, bool brk, double cutA, double cutB, string layer)
    {
        if (!brk || Math.Abs(a.X - b.X) < 1 || Math.Max(a.X, b.X) <= cutA || Math.Min(a.X, b.X) >= cutB) { d.L(M(a.X, a.Y), M(b.X, b.Y), layer); return; }
        var (l, r) = a.X < b.X ? (a, b) : (b, a);
        double z(double x) => l.Y + (r.Y - l.Y) * (x - l.X) / (r.X - l.X);
        if (l.X < cutA) d.L(M(l.X, l.Y), M(cutA, z(cutA)), layer);
        if (r.X > cutB) d.L(M(cutB, z(cutB)), M(r.X, r.Y), layer);
    }

    // ==================================================================================================================
    // tabela e brinjëve, plani i tipeve, shënimet
    // ==================================================================================================================

    static Drawing TypeTable(JoistFloor jf, int skip = 0, int take = int.MaxValue)
    {
        var rows = new List<string[]>();
        var specs = Specs(jf); bool many = specs.Count > 1;
        foreach (var t in jf.Types)
            foreach (var dr in t.Rep.Dirs.Concat(t.Rep.Zones))
            {
                string w = (dr.First ? "X" : "Y") + (dr.Zone ? " cepi" : "");
                string band = dr.Band.Any(b => b > 0) ? string.Join(" / ", dr.Band.Select(b => b > 0 ? Num.Cm(b) : "–")) : "–";
                rows.Add(new[]
                {
                    many ? $"{t.Mark} ({specs.FindIndex(x => x.Spec == t.Rep.Spec) + 1})" : t.Mark, $"{t.Panels.Count}", w, Num.Cm(dr.Ln), $"{dr.EndName(0)} / {dr.EndName(1)}", dr.BotText, dr.TopText(0), dr.TopText(1), t.Rep.R.JoistPrecast ? $"1Ø{dr.TieDia}" : "St" + dr.StText, band,
                    dr.DistRibs > 0 ? $"{dr.DistRibs}" : "–", $"{dr.MSpan:0.0} / {dr.MSup.Max():0.0}", $"{dr.V.Max():0.0} / {dr.VRd(Array.IndexOf(dr.V, dr.V.Max())):0.0}", $"{dr.LdAct:0} ≤ {dr.LdLim:0}",
                    t.Panels.Any(x => x.Fail) ? "✗" : "✓",
                });
            }
        return Blocks.Table((skip > 0 ? "TABELA E BRINJËVE (vazhdim) (për brinjë, " : "TABELA E BRINJËVE (për brinjë, ") + (many ? string.Join("; ", specs.Select((x, q) => $"({q + 1}) i = {Zm(x.I)}")) : "i = " + Zm(jf.Panels[0].I)) + " cm)",
            new[] { "Tipi", "Pan.", "Dr.", "ln", "Skajet", "Poshtë", "Sipër 1", "Sipër 2", jf.Panels.All(x => x.R.JoistPrecast) ? "Lidh." : jf.Panels.Any(x => x.R.JoistPrecast) ? "Lidh. / stafat" : "Stafat", "Brez", "Shp.", "M+ / M−", "VEd / VRd", "l/d", "" },
            new double[] { many ? 15 : 11, 9, 7, 10, 24, jf.Panels.Any(x => x.R.JoistPrecast) ? 18 : 13, 13, 13, jf.Panels.All(x => x.R.JoistPrecast) ? 11 : 20, 13, 8, 19, 20, 14, 6 }, rows.Skip(skip).Take(take).ToList());
    }

    static Box KeyBox(JoistFloor jf)
    {
        var box = Box.Empty;
        foreach (var s in jf.Fl.Slabs) foreach (var q in s.Outer) box.Add(q);
        foreach (var b in jf.Fl.Beams) foreach (var q in b.Poly) box.Add(q);
        return box;
    }

    /// <summary>Plani i vendndodhjes: shkalla më e madhe që e mban brenda ~150 × 140 mm me akset dhe kuotat.</summary>
    static int KeyScale(JoistFloor jf, bool big = false)
    {
        var box = KeyBox(jf); double w = big ? 290 : 110, h = big ? 210 : 100;
        return new[] { 100, 150, 200, 250, 300, 400, 500, 750 }.FirstOrDefault(sc => box.W / sc <= w && box.H / sc <= h, 1000);
    }

    static Drawing KeyPlan(VkProject p, Urim r, JoistFloor jf, bool big = false)
    {
        var fl = jf.Fl;
        var box = KeyBox(jf);
        int scale = KeyScale(jf, big);
        double k = 1.0 / scale;
        var d = new Drawing("plani i tipeve");
        P2 M(P2 q) => new(q.X * k, q.Y * k);
        var mono = new PlanSheet.Mono(fl);
        foreach (var s in fl.Slabs)
        {
            var o = s.Outer.Select(M).ToList();
            d.Add(new Hatch(o, Layers.PlanSlab) { Holes = s.Holes.Select(hh => (IReadOnlyList<P2>)hh.Select(M).ToList()).ToList() });
            foreach (var (q, closed) in mono.Edge(s, s.Outer)) d.Add(new PLine(q.Select(M).ToList(), closed, Layers.PlanEdge));
        }
        foreach (var b in fl.Beams) { var o = b.Poly.Select(M).ToList(); d.Add(new Hatch(o, Layers.PlanBeam)); d.Add(new PLine(o, true, Layers.PlanBeamEdge)); }
        foreach (var cu in fl.Cuts) { var o = cu.Poly.Select(M).ToList(); d.Add(new Hatch(o, Layers.PlanCut)); d.Add(new PLine(o, true, Layers.PlanEdge)); }
        var obs = fl.Supports;
        // gjysma e gjerësisë në një vijë tërthor brinjëve: paneli drejtkëndësh nga kutia, tjetri nga faqja në faqe në atë vend
        (P2 A, P2 B) Side(JoistPanel pn, JoistDir dr, P2 at) =>
            pn.Area is not null && PlanSheet.ClearAlong(at, dr.W.Perp, fl, obs) is { } sg ? sg : (at - dr.W.Perp * (dr.Across / 2), at + dr.W.Perp * (dr.Across / 2));
        foreach (var pn in jf.Panels)
        {
            // brezat e plotë
            foreach (var dr in pn.Dirs)
                for (int e = 0; e < 2; e++)
                {
                    if (dr.Band[e] <= 0) continue;
                    var f = dr.Face[e]; var g = f - dr.W * ((e == 0 ? -1 : 1) * dr.Band[e]);
                    var (fa, fb) = Side(pn, dr, f - dr.W * ((e == 0 ? -1 : 1) * 60)); var (ga, gb) = Side(pn, dr, g);
                    d.Add(new Hatch(new List<P2> { M(fa), M(fb), M(gb), M(ga) }, Layers.PlanSlabOther));
                    d.Add(new PLine(new List<P2> { M(ga), M(gb) }, false, Layers.Hidden));
                }
            // brinjët shpërndarëse
            foreach (var dr in pn.Dirs)
                for (int j = 1; j <= dr.DistRibs; j++)
                {
                    var (qa, qb) = Side(pn, dr, dr.Face[0] + dr.W * (dr.Ln * j / (dr.DistRibs + 1)));
                    d.L(M(qa), M(qb), Layers.Bar);
                }
            // kanalet: hapja, brinjët tërthore në buzë të saj dhe brinjët e dyfishta anash
            foreach (var h in pn.Trims.Select(t => t.Hole).Distinct()) d.Add(new PLine(h.Select(M).ToList(), true, Layers.PlanEdge));
            foreach (var h in pn.Trims.SelectMany(t => t.Heads)) d.L(M(h.At(h.A)), M(h.At(h.B)), Layers.Bar);
            foreach (var l in pn.Lines.SelectMany(x => x).Where(l => l.Twin)) d.L(M(l.A), M(l.B), Layers.Bar);
            // drejtimi i brinjëve: shigjeta e dyfishtë
            var cc = M(pn.C);
            foreach (var dr in pn.Dirs.Concat(pn.Zones))
            {
                double L = Math.Min(dr.Ln * 0.6 * k, 22);
                var u = dr.W; var mid = pn.Area is null ? cc : M((dr.Face[0] + dr.Face[1]) / 2); var a = mid - u * (L / 2); var b = mid + u * (L / 2);
                d.L(a, b, Layers.Title);
                foreach (var (tip, dd) in new[] { (a, u), (b, u * -1) })
                    d.Add(new Hatch(new List<P2> { tip, tip + dd * 1.8 + u.Perp * 0.7, tip + dd * 1.8 - u.Perp * 0.7 }, Layers.Title));
            }
            var lab = cc + new P2(0, pn.Cross ? 0 : 2.8) + (pn.Cross ? new P2(5, 4) : new P2(0, 0));
            var tw = TextMetrics.Width(pn.Type, 2.5, true);
            d.Add(new Hatch(new List<P2> { lab + new P2(-tw / 2 - 0.8, -0.6), lab + new P2(tw / 2 + 0.8, -0.6), lab + new P2(tw / 2 + 0.8, 3.3), lab + new P2(-tw / 2 - 0.8, 3.3) }, Layers.PlanMask));
            d.T(lab, 2.5, pn.Type, Layers.Title, HA.Center, VA.Bottom, 0, true);
        }
        // akset me rrathë në të dy skajet dhe kuotat
        var (gx, gy) = PlanSheet.OrthoGrids(p);
        gx = gx.Where(g => g.X >= box.MinX - 1500 && g.X <= box.MaxX + 1500).ToList();
        gy = gy.Where(g => g.Y >= box.MinY - 1500 && g.Y <= box.MaxY + 1500).ToList();
        double ext = 9, bh = Stadium.Height(2.6);
        foreach (var g in gx)
        {
            double bw = Math.Max(Stadium.Width(g.N, 2.6, true), bh * 1.6);
            var a = M(new P2(g.X, box.MinY)) - new P2(0, ext); var b = M(new P2(g.X, box.MaxY)) + new P2(0, ext);
            d.L(a, b, Layers.PlanGrid);
            Stadium.Draw(d, a - new P2(0, bh / 2), g.N, 2.6, Layers.Text, 0, true, bw); Stadium.Draw(d, b + new P2(0, bh / 2), g.N, 2.6, Layers.Text, 0, true, bw);
        }
        foreach (var g in gy)
        {
            double bw = Math.Max(Stadium.Width(g.N, 2.6, true), bh * 1.6);
            var a = M(new P2(box.MinX, g.Y)) - new P2(ext, 0); var b = M(new P2(box.MaxX, g.Y)) + new P2(ext, 0);
            d.L(a, b, Layers.PlanGrid);
            Stadium.Draw(d, a - new P2(bw / 2, 0), g.N, 2.6, Layers.Text, 0, true, bw); Stadium.Draw(d, b + new P2(bw / 2, 0), g.N, 2.6, Layers.Text, 0, true, bw);
        }
        double yd = M(new P2(0, box.MinY)).Y - ext - bh - 4;
        for (int q = 1; q < gx.Count; q++) d.Add(new Dim(new P2(gx[q - 1].X * k, yd), new P2(gx[q].X * k, yd), 0, scale, Layers.Dim));
        double xd = M(new P2(box.MaxX, 0)).X + ext + 12;
        for (int q = 1; q < gy.Count; q++) d.Add(new Dim(new P2(xd, gy[q].Y * k), new P2(xd, gy[q - 1].Y * k), 0, scale, Layers.Dim));
        var e2 = d.Extents;
        d.T(new P2(e2.MinX, e2.MinY - 2), 1.6, $"↔ drejtimi i brinjëve; vija e kuqe: brinjë shpërndarëse{(jf.Panels.Any(x => x.Heads.Any()) ? " ose brinjë te hapja" : "")}; blu-gri: brez i plotë", Layers.Text, HA.Left, VA.Top);
        e2 = d.Extents;
        d.ViewTitle(new P2(e2.MinX, e2.MaxY + 4), $"PLANI I TIPEVE TË BRINJËVE – {jf.Name}", $"SH. 1:{scale}", 3.0);
        return d;
    }

    static List<string> Notes(VkProject p, Urim r, JoistFloor jf)
    {
        var rep = jf.Panels[0]; r = rep.R;
        bool brick = jf.Panels.Any(x => x.R.JoistBrick), eps = jf.Panels.Any(x => !x.R.JoistBrick);
        if (jf.Panels.All(x => !x.R.JoistPrecast)) return CastNotes(p, r, jf, rep, brick, eps);
        var n = new List<string>
        {
            $"Betoni {ConcreteClass.Join(p.Info, jf.Panels.Select(x => x.S.Concrete))}, çeliku B500C; mbulesa {Num.Cm5(p.Info.CoverSlab)} cm poshtë (XC1) dhe 2–2.5 cm sipër.",
            r.JoistPrecast
                ? $"Poz. 1: traveta me tralicë h = {Zm(r.JoistLattice)} cm dhe {r.JoistBaseN}Ø{r.JoistBaseDia} në bazë nga prodhuesi; futet 5–8 cm në tra."
                : "Brinjët derdhen në vend mbi kallëp të plotë; gjithë hekuri i poshtëm është Poz. 2.",
            "Rendi: traveta → blloqet → Poz. 2 dhe 3 → brinjët shpërndarëse → rrjeta → monkonat (Poz. 4) mbi brinjë.",
            "Poz. 3: 1 shufër për brinjë nëpër çdo mbështetje (≥ 25 % e As të hapësirës, EC2 9.2.1.4); te skaji me këmbë lart në tra.",
            "Poz. 4: sipër mbi brinjë, nga faqja max(0.25·l, brezi + lbd); te skaji me këmbë poshtë brenda stafave të traut.",
            $"Poz. 5: rrjeta Ø{rep.MeshDia}/{Num.Cm5(rep.MeshS)} në të dy drejtimet, mbivendosje 30 cm, hyn 20 cm në trarë.",
            $"Brezat e plotë te mbështetjet sipas tabelës: blloqet hiqen{(eps ? " (EPS i prerë)" : "")}, betoni derdhet në gjithë gjerësinë.",
            "Brinjët shpërndarëse: 1 për l = 4.5–6.5 m, 2 për l > 6.5 m (2Ø12 poshtë + 1Ø12 sipër), nën muret ndarëse pingul me brinjët.",
            "Nën muret ndarëse paralel me brinjët: brinjë e dyfishtë (2 traveta) + 2Ø12 poshtë.",
            "Mbështetjet e përkohshme çdo ≤ 1.5–1.8 m, me ngritje l/500; hiqen pas 28 ditëve (ose kur betoni arrin 70 % fck).",
            "Blloqet nuk llogariten në rezistencë; para betonimit lagen dhe pastrohen." + (brick ? $" Tulla: ≤ {Num.F(r.JoistBrickG, "0.#")} kN/m³ (e futur në ngarkesë)." : ""),
        };
        if (HeadNote(jf) is { } hn) n.Add(hn);
        return n;
    }
}
