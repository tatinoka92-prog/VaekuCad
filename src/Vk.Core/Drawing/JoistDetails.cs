using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Detajet e soletës me traveta të derdhura në vend, si Objekti D K.29 "Hollësi të armimit të travetave me polisterol" (shembulli i
/// Urimit) me ngjyrat VAEKU: fragmenti në plan (një drejtim me brinjën shpërndarëse; dy drejtime), prerja në hapësirë dhe në mbështetje,
/// brinja shpërndarëse, brezi i konsolës dhe specifikimi i stafave. Çdo shufër ka numrin e tabelës së hekurit.
/// </summary>
public static partial class JoistSheet
{
    const double TH = 1.8;

    /// <summary>Kryqi i bllokut me emrin e mbushjes në mes (polisterol / tullë); diagonalet ndërpriten te fjala.</summary>
    static void BlockMark(Drawing d, P2 a, P2 b, bool brick, bool name = true)
    {
        string s = brick ? "tullë" : "polisterol";
        double hx = Math.Abs(b.X - a.X) / 2, hy = Math.Abs(b.Y - a.Y) / 2, w = TextMetrics.Width(s, TH) / 2 + 0.6;
        var c = (a + b) / 2;
        name &= hx > w + 1;
        double cut = name ? Math.Min(w / hx, 1.5 / hy) : 0;
        foreach (var (sx, sy) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) }) d.L(c + new P2(sx * hx * cut, sy * hy * cut), c + new P2(sx * hx, sy * hy), Layers.Thin);
        if (name) d.T(c, TH, s, Layers.Text, HA.Center, VA.Middle);
    }

    static void Tick(Drawing d, P2 q) => d.L(q + new P2(-0.7, -0.7), q + new P2(0.7, 0.7), Layers.Title);

    /// <summary>Etiketa: numri në rreth dhe teksti; kthen gjerësinë.</summary>
    static void Lab(Drawing d, P2 at, int nr, string s, bool right)
    {
        if (nr > 0) PileSheet.Tag(d, at, nr, s, right, TH);
        else d.T(at + new P2(right ? 0.8 : -0.8, 0), TH, s, Layers.Bar, right ? HA.Left : HA.Right, VA.Middle);
    }

    static string TypesOf(JoistFloor jf, JoistPanel rep) => string.Join(", ", jf.Types.Where(t => t.Rep.Spec == rep.Spec).Select(t => t.Mark));

    /// <summary>Drejtimi përfaqësues i llojit: ai me hekurin më të madh sipër (jo konsoli, kur ka tjetër).</summary>
    static JoistDir MainDir(JoistFloor jf, JoistPanel rep, out JoistPanel pn, out int k)
    {
        var all = jf.Panels.Where(x => x.Spec == rep.Spec).SelectMany(x => x.Dirs.Select(q => (P: x, D: q))).ToList();
        var pool = all.Any(x => x.D.Tip < 0) ? all.Where(x => x.D.Tip < 0).ToList() : all;
        var best = pool.OrderByDescending(x => Math.Max(x.D.AsTopProv(0), x.D.AsTopProv(1))).ThenByDescending(x => x.D.AsBotProv).ThenByDescending(x => x.D.MSup.Max()).First();
        pn = best.P; k = best.D.AsTopProv(1) > best.D.AsTopProv(0) || best.D.MSup[1] > best.D.MSup[0] ? 1 : 0;
        return best.D;
    }

    static int NrTop(Urim r, JoistFloor jf, JoistPanel pn, JoistDir dr, int k) =>
        JoistDesign.RibBarsNumbered(r, jf, pn, dr).Where(b => b.Poz == 4).OrderBy(b => b.End == k ? 0 : 1).Select(b => b.Nr).FirstOrDefault();
    static int NrBot(Urim r, JoistFloor jf, JoistPanel pn, JoistDir dr) =>
        JoistDesign.RibBarsNumbered(r, jf, pn, dr).Where(b => b.Poz == 2).Select(b => b.Nr).FirstOrDefault();
    static int NrMesh(JoistFloor jf, JoistPanel pn, bool x)
    {
        double len = Num.Up((x ? pn.Box.W : pn.Box.H) + 400, 50);
        return jf.Bars.FirstOrDefault(b => b.Name == (x ? "Poz. 5 rrjeta X" : "Poz. 5 rrjeta Y") && Math.Abs(b.Length - len) < 1)?.Nr ?? 0;
    }

    /// <summary>Blloqet e një lloji travetash të derdhura: fragmenti, prerja në hapësirë, prerja në mbështetje.</summary>
    static List<Drawing> Cast(VkProject p, JoistFloor jf, JoistPanel rep, bool many, int sr, int sd)
    {
        var dr = MainDir(jf, rep, out var pn, out int k);
        string sub = many ? " – " + TypesOf(jf, rep) : "";
        // kur te mbështetja nuk ndryshon asgjë (as brezi, as stafat, as shufrat sipër), një prerje e vetme vlen për të dyja
        bool same = dr.Band[k] <= 0 && dr.StLen[k] <= 0 && dr.Top[k].N * Urim.Area(dr.Top[k].D) >= dr.Top.Max(t => t.N * Urim.Area(t.D)) - 1;
        return new List<Drawing>
        {
            rep.Cross ? FragmentCross(p, jf, pn, sr, sub) : FragmentOne(p, jf, pn, dr, k, sr, sub),
            same ? Across(p, jf, pn, dr, k, true, sd, sub, true) : PileSheet.Stack(Gap, Across(p, jf, pn, dr, k, false, sd, sub), Across(p, jf, pn, dr, k, true, sd, sub)),
        };
    }

    // ==================================================================================================================
    // prerjet tërthor brinjëve: në hapësirë dhe në mbështetje
    // ==================================================================================================================

    static Drawing Across(VkProject p, JoistFloor jf, JoistPanel pn, JoistDir dr, int k, bool support, int scale, string sub, bool both = false)
    {
        var r = pn.R;
        double s = 1.0 / scale, i = pn.I, bw = pn.Bw, h = pn.H, hb = pn.Hb, c = p.Info.CoverSlab, half = Math.Min(250, (i - bw) / 2);
        bool solid = support && dr.Band[k] > 0;
        var d = new Drawing(support ? "prerja ne mbeshtetje" : "prerja ne hapesire") { Tag = $"{JoistDesign.Kind}:{pn.Key}@{scale}" };
        P2 M(double x, double z) => new(x * s, z * s);
        var ribs = new[] { 0.0, i, 2 * i };
        double x0 = -bw / 2 - half, x1 = 2 * i + bw / 2 + half;
        var poly = new List<P2> { M(x0, hb), M(x0, h), M(x1, h), M(x1, hb) };
        if (solid) poly = new List<P2> { M(x0, 0), M(x0, h), M(x1, h), M(x1, 0) };
        else foreach (var xc in ribs.Reverse()) { poly.Add(M(xc + bw / 2, hb)); poly.Add(M(xc + bw / 2, 0)); poly.Add(M(xc - bw / 2, 0)); poly.Add(M(xc - bw / 2, hb)); }
        d.Add(new Hatch(poly, Layers.ConcreteFill));
        d.L(M(x0, h), M(x1, h), Layers.Concrete); d.L(M(x0, 0), M(x1, 0), Layers.Concrete);
        if (!solid)
        {
            var bl = new List<(double A, double B)> { (x0, -bw / 2) };
            for (int q = 1; q < ribs.Length; q++) bl.Add((ribs[q - 1] + bw / 2, ribs[q] - bw / 2));
            bl.Add((2 * i + bw / 2, x1));
            foreach (var (a, b) in bl)
            {
                Fill(d, M, a, b, hb, r.JoistBrick, i - bw);
                bool cut = b - a < i - bw - 1;
                if (!r.JoistBrick || !cut) BlockMark(d, M(a, 0), M(b, hb), r.JoistBrick, !cut);
            }
        }
        PileSheet.Zig(d, M(x0, -30), M(x0, h + 30)); PileSheet.Zig(d, M(x1, -30), M(x1, h + 30));

        // stafat dhe shufrat e brinjëve
        double dst = dr.StDia, dBot = dr.DiaBot, dTop = support ? dr.Top[k].D : dr.Top.Max(t => t.D);
        int nTop = support ? dr.Top[k].N : dr.Top.Max(t => t.N);
        double xi = bw / 2 - c - dst - dBot / 2, xt = bw / 2 - c - dst - dTop / 2, zb = c + dst + dBot / 2, zt = h - c - dst - dTop / 2;
        foreach (var xc in ribs)
        {
            double a = bw / 2 - c - dst / 2, lo = c + dst / 2, hi = h - c - dst / 2, cr = Math.Min(14, a * 0.4);
            d.Add(new PLine(new List<P2>
            {
                M(xc - a + cr, lo), M(xc + a - cr, lo), M(xc + a, lo + cr), M(xc + a, hi - cr), M(xc + a - cr, hi), M(xc - a + cr, hi), M(xc - a, hi - cr), M(xc - a, lo + cr),
            }, true, Layers.Stirrup));
            // grepat 135° në qoshen e sipërme
            d.L(M(xc - a, hi - cr), M(xc - a + 45, hi - cr - 45), Layers.Stirrup); d.L(M(xc - a + cr, hi), M(xc - a + cr + 45, hi - 45), Layers.Stirrup);
            foreach (var sg in new[] { -1, 1 })
            {
                d.Add(new Circle(M(xc + sg * xi, zb), Math.Max(0.55, dBot / 2 * s), Layers.Bar, true));
                if (nTop > 0) d.Add(new Circle(M(xc + sg * xt, zt), Math.Max(0.55, dTop / 2 * s), Layers.Bar, true));
            }
        }
        // rrjeta e shtresës: shufrat tërthor (vijë) dhe ato gjatë brinjëve (pika)
        double zm = hb + 10, md = pn.MeshDia;
        d.L(M(x0 + 15, zm), M(x1 - 15, zm), Layers.BarThin);
        var dots = new List<double>();
        for (double x = x0 + 65; x < x1 - 30; x += pn.MeshS)
        {
            // shufra e rrjetës mënjanohet nga stafa e brinjës
            double xx = x; foreach (var xc in ribs) if (Math.Abs(xx - xc) < bw / 2 - c + 10) xx = xc + Math.Sign(xx - xc + 0.1) * (bw / 2 - c + 14);
            dots.Add(xx); d.Add(new Circle(M(xx, zm + md), Math.Max(0.4, md / 2 * s), Layers.Bar, true));
        }

        // ---- etiketat: krehër sipër (shufrat e brinjëve majtas, rrjeta djathtas), krehër poshtë, stafa majtas
        double yT = M(0, h).Y, yB = M(0, 0).Y, xl = M(x0, 0).X, xr = M(x1, 0).X;
        bool X = dr.First;
        if (nTop > 0)
        {
            double y = yT + 5;
            foreach (var xc in ribs) foreach (var sg in new[] { -1, 1 }) d.L(M(xc + sg * xt, zt), new P2((xc + sg * xt) * s, y), Layers.Thin);
            d.L(new P2(xl - 3, y), new P2((2 * i + xt) * s, y), Layers.Thin);
            Lab(d, new P2(xl - 3, y), NrTop(r, jf, pn, dr, k), $"{nTop}Ø{dTop:0}/Tv sipër", false);
        }
        {
            double y = yT + 11;
            foreach (var x in dots) d.L(M(x, zm + md), new P2(x * s, y), Layers.Thin);
            d.L(new P2(dots[0] * s, y), new P2(xr + 3, y), Layers.Thin);
            Lab(d, new P2(xr + 3, y), NrMesh(jf, pn, X), $"Ø{pn.MeshDia}/{Num.Cm5(pn.MeshS)} gjatë brinjëve", true);
            double xa = (dots[0] + dots[1]) / 2 * s, yy = yT + 11;
            d.L(new P2(xa, zm * s), new P2(xa, yy + 5), Layers.Thin); d.L(new P2(xa, yy + 5), new P2(xl - 3, yy + 5), Layers.Thin); Tick(d, new P2(xa, zm * s));
            Lab(d, new P2(xl - 3, yy + 5), NrMesh(jf, pn, !X), $"Ø{pn.MeshDia}/{Num.Cm5(pn.MeshS)} tërthor", false);
        }
        {
            double y = yB - 5;
            foreach (var xc in ribs) foreach (var sg in new[] { -1, 1 }) d.L(M(xc + sg * xi, zb), new P2((xc + sg * xi) * s, y), Layers.Thin);
            d.L(new P2((-xi) * s, y), new P2(xr + 3, y), Layers.Thin);
            Lab(d, new P2(xr + 3, y), NrBot(r, jf, pn, dr), $"{dr.NBot}Ø{dr.DiaBot}/Tv poshtë", true);
        }
        if (dr.StDia > 0)
        {
            double y = hb * (solid ? 0.5 : 0.3) * s, a = bw / 2 - c - dst / 2;
            bool dense = support && dr.StLen[k] > 0;
            d.L(new P2(xl - 3, y), new P2((2 * i + a) * s, y), Layers.Thin);
            foreach (var xc in ribs) foreach (var sg in new[] { -1, 1 }) Tick(d, new P2((xc + sg * a) * s, y));
            Lab(d, new P2(xl - 3, y), JoistDesign.NrOf(jf, JoistDesign.Rib, bw, pn, dr.StDia), $"StØ{dr.StDia}/{Num.Cm5(dense ? dr.StEnd[k] : dr.StS)}", false);
        }
        // kuotat: brinjët dhe blloqet poshtë, shtresa dhe blloku djathtas
        double yd = yB - 11;
        for (int q = 0; q < ribs.Length; q++)
        {
            d.Add(new Dim(new P2((ribs[q] - bw / 2) * s, yd), new P2((ribs[q] + bw / 2) * s, yd), 0, scale, Layers.Dim, Zm(bw)));
            if (q > 0) d.Add(new Dim(new P2((ribs[q - 1] + bw / 2) * s, yd), new P2((ribs[q] - bw / 2) * s, yd), 0, scale, Layers.Dim, Zm(i - bw)));
        }
        double xd = xr + 5;
        d.Add(new Dim(new P2(xd, h * s), new P2(xd, hb * s), 0, scale, Layers.Dim, Zm(h - hb)));
        d.Add(new Dim(new P2(xd, hb * s), new P2(xd, 0), 0, scale, Layers.Dim, Zm(hb)));
        d.Add(new Dim(new P2(xd + 5, h * s), new P2(xd + 5, 0), 0, scale, Layers.Dim, Zm(h)));
        var e = d.Extents;
        string what = both ? "PRERJE E SOLETËS NË HAPËSIRË DHE NË MBËSHTETJE" : support ? (solid ? $"PRERJE E SOLETËS NË MBËSHTETJE (brez i plotë {Num.Cm(dr.Band[k])} cm)" : "PRERJE E SOLETËS NË MBËSHTETJE") : "PRERJE E SOLETËS NË HAPËSIRË";
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), what + sub, $"SH. 1:{scale}");
        return d;
    }

    // ==================================================================================================================
    // fragmentet në plan
    // ==================================================================================================================

    /// <summary>Fragment solete me traveta në një drejtim: tre brinjë, blloqet, brinja shpërndarëse në mes, rrjeta.</summary>
    static Drawing FragmentOne(VkProject p, JoistFloor jf, JoistPanel pn, JoistDir dr, int k, int scale, string sub)
    {
        var r = pn.R;
        var with = jf.Panels.Where(x => x.Spec == pn.Spec && x.Dirs[0].DistRibs > 0).OrderBy(x => x == pn ? 0 : 1).FirstOrDefault();
        double s = 1.0 / scale, i = pn.I, bw = pn.Bw, c = p.Info.CoverSlab, bd = with is null ? 0 : r.JoistDistWidth, side = 1000, edge = 200;
        double W = 2 * side + bd, y0 = -bw / 2 - edge, y1 = 2 * i + bw / 2 + edge, xd0 = side, xd1 = side + bd;
        var d = new Drawing("fragment nje drejtim") { Tag = $"{JoistDesign.Kind}:{pn.Key}@{scale}" };
        P2 M(double x, double y) => new(x * s, y * s);
        var ribs = new[] { 0.0, i, 2 * i };
        d.Add(new Hatch(new List<P2> { M(0, y0), M(W, y0), M(W, y1), M(0, y1) }, Layers.ConcreteFill));
        var cols = bd > 0 ? new[] { (0.0, xd0), (xd1, W) } : new[] { (0.0, W) };
        var rows = new List<(double A, double B, bool Full)> { (y0, -bw / 2, false), (bw / 2, i - bw / 2, true), (i + bw / 2, 2 * i - bw / 2, true), (2 * i + bw / 2, y1, false) };
        foreach (var (xa, xb) in cols)
            foreach (var (ya, yb, full) in rows)
            {
                var bl = new List<P2> { M(xa, ya), M(xb, ya), M(xb, yb), M(xa, yb) };
                d.Add(new Hatch(bl, r.JoistBrick ? Layers.LeanFill : Layers.InsulationFill));
                d.L(bl[full || ya > y0 ? 0 : 3], bl[full || ya > y0 ? 1 : 2], Layers.Thin); if (full) d.L(bl[3], bl[2], Layers.Thin);
                if (bd > 0) { double xs = xa < 1 ? xb : xa; d.L(M(xs, ya), M(xs, yb), Layers.Thin); }
                if (full) BlockMark(d, bl[0], bl[2], r.JoistBrick);
            }
        // rrjeta
        double ms = pn.MeshS;
        var my = new List<double>(); var mx = new List<double>();
        for (double y = y0 + 60; y < y1 - 20; y += ms) if (!ribs.Any(q => Math.Abs(Math.Abs(y - q) - (bw / 2 - c)) < 14)) my.Add(y); else my.Add(y + 28);
        for (double x = 100; x < W - 20; x += ms) mx.Add(x);
        foreach (var y in my) d.L(M(15, y), M(W - 15, y), Layers.BarThin);
        foreach (var x in mx) d.L(M(x, y0 + 15), M(x, y1 - 15), Layers.BarThin);
        // brinjët: 2 shufra (poshtë e sipër mbi njëra-tjetrën) dhe stafat
        double o = bw / 2 - c - dr.StDia - dr.DiaBot / 2.0, hs = bw / 2 - c;
        var stx = new List<double>();
        double st = dr.StDia > 0 ? dr.StS : 0;
        if (st > 0)
        {
            for (double x = (bd > 0 ? xd0 : W / 2) - 50; x > 20; x -= st) stx.Add(x);
            for (double x = (bd > 0 ? xd1 : W / 2) + (bd > 0 ? 50 : st - 50); x < W - 20; x += st) stx.Add(x);
        }
        foreach (var yc in ribs)
        {
            foreach (var sg in new[] { -1, 1 }) d.L(M(0, yc + sg * o), M(W, yc + sg * o), Layers.Bar);
            foreach (var x in stx) d.L(M(x, yc - hs), M(x, yc + hs), Layers.Stirrup);
        }
        double od = bd / 2 - c - 14, hd = bd / 2 - c, xm = (xd0 + xd1) / 2;
        var sty = new List<double>();
        if (bd > 0)
        {
            foreach (var sg in new[] { -1, 1 }) d.L(M(xm + sg * od, y0), M(xm + sg * od, y1), Layers.Bar);
            for (double y = y0 + 90; y < y1 - 20; y += r.JoistStirrupSpacing) { double yy = ribs.Any(q => Math.Abs(y - q) < bw / 2 + 10) ? y + bw / 2 + 25 : y; sty.Add(yy); d.L(M(xm - hd, yy), M(xm + hd, yy), Layers.Stirrup); }
        }
        d.L(M(0, y0), M(W, y0), Layers.Thin); d.L(M(0, y1), M(W, y1), Layers.Thin);
        PileSheet.Zig(d, M(0, y0 - 40), M(0, y1 + 40)); PileSheet.Zig(d, M(W, y0 - 40), M(W, y1 + 40));

        // ---- etiketat
        bool X = dr.First;
        double top = M(0, y1).Y + 4, bot = M(0, y0).Y - 4;
        // shufrat e brinjëve: treguesi vertikal nëpër tre brinjët, dy etiketa (sipër / poshtë)
        double xv = (mx[1] + mx[2]) / 2;
        d.L(M(xv, -o), new P2(xv * s, top + 5), Layers.Thin);
        foreach (var yc in ribs) foreach (var sg in new[] { -1, 1 }) Tick(d, M(xv, yc + sg * o));
        d.L(new P2(xv * s, top + 5), new P2(xv * s - 4, top + 5), Layers.Thin); d.L(new P2(xv * s, top), new P2(xv * s - 4, top), Layers.Thin);
        Lab(d, new P2(xv * s - 4, top + 5), NrTop(r, jf, pn, dr, k), $"{dr.Top.Max(t => t.N)}Ø{dr.Top.Max(t => t.D)}/Tv sipër", false);
        Lab(d, new P2(xv * s - 4, top), NrBot(r, jf, pn, dr), $"{dr.NBot}Ø{dr.DiaBot}/Tv poshtë", false);
        // stafat e brinjës së mesit
        if (stx.Count > 1)
        {
            var two = stx.OrderBy(x => x).Take(2).ToList();
            d.L(new P2(-4, i * s), M(two[^1], i), Layers.Thin); foreach (var x in two) Tick(d, M(x, i));
            Lab(d, new P2(-4, i * s), JoistDesign.NrOf(jf, JoistDesign.Rib, bw, pn, dr.StDia), $"StØ{dr.StDia}/{Num.Cm5(dr.StS)}", false);
        }
        // rrjeta tërthor (shufrat vertikale në fragment) dhe gjatë brinjëve
        double yh = bw / 2 + (i - bw) * 0.2;
        d.L(new P2(-4, yh * s), M(mx[2], yh), Layers.Thin); foreach (var x in mx.Take(3)) Tick(d, M(x, yh));
        Lab(d, new P2(-4, yh * s), NrMesh(jf, pn, !X), $"Ø{pn.MeshDia}/{Num.Cm5(ms)}", false);
        double xb2 = (mx[0] + mx[1]) / 2;
        d.L(M(xb2, my[2]), new P2(xb2 * s, bot), Layers.Thin); foreach (var y in my.Take(3)) Tick(d, M(xb2, y));
        d.L(new P2(xb2 * s, bot), new P2(xb2 * s - 3, bot), Layers.Thin);
        Lab(d, new P2(xb2 * s - 3, bot), NrMesh(jf, pn, X), $"Ø{pn.MeshDia}/{Num.Cm5(ms)}", false);
        if (bd > 0 && with is not null)
        {
            int n6 = jf.Bars.FirstOrDefault(b => b.Name == "Poz. 6 shpërndarëse" && Math.Abs(b.Length - Num.Up(with.Dirs[0].Across + 2 * Math.Min(250, Math.Max(with.Dirs[0].T[0], 250)), 50)) < 1)?.Nr ?? 0;
            // 4Ø12 e brinjës shpërndarëse dhe stafat e saj: treguesit sipër, djathtas
            double yb = y1 - 45;
            d.L(M(xm - od, yb), M(xm + od, yb), Layers.Thin); foreach (var sg in new[] { -1, 1 }) Tick(d, M(xm + sg * od, yb));
            d.L(M(xm + od, yb), new P2((xm + od) * s, top + 5), Layers.Thin); d.L(new P2((xm + od) * s, top + 5), new P2((xm + od) * s + 5, top + 5), Layers.Thin);
            Lab(d, new P2((xm + od) * s + 5, top + 5), n6, "2Ø12 poshtë + 2Ø12 sipër", true);
            double ys = sty[^1];
            Tick(d, M(xm + hd * 0.5, ys)); d.L(M(xm + hd * 0.5, ys), new P2((xm + hd * 0.5) * s, top), Layers.Thin); d.L(new P2((xm + hd * 0.5) * s, top), new P2((xm + od) * s + 5, top), Layers.Thin);
            Lab(d, new P2((xm + od) * s + 5, top), JoistDesign.NrOf(jf, JoistDesign.Dist, bd, pn, dr.StDia), $"StØ{dr.StDia}/{Num.Cm5(r.JoistStirrupSpacing)}", true);
            d.L(M(xm, y0), new P2(xm * s + 3, bot), Layers.Thin);
            d.T(new P2(xm * s + 3.6, bot), TH, $"brinja shpërndarëse Tvl {Zm(bd)}×{Zm(pn.H)}", Layers.Text, HA.Left, VA.Middle);
        }
        // kuotat
        double xr = M(W, 0).X + 5;
        for (int q = 0; q < 3; q++)
        {
            d.Add(new Dim(new P2(xr, (ribs[q] + bw / 2) * s), new P2(xr, (ribs[q] - bw / 2) * s), 0, scale, Layers.Dim, Zm(bw)));
            if (q > 0) d.Add(new Dim(new P2(xr, (ribs[q] - bw / 2) * s), new P2(xr, (ribs[q - 1] + bw / 2) * s), 0, scale, Layers.Dim, Zm(i - bw)));
        }
        double yd = bot - 5;
        if (bd > 0)
        {
            d.Add(new Dim(new P2(0, yd), M(xd0, 0) with { Y = yd }, 0, scale, Layers.Dim, "L")); d.Add(new Dim(M(xd0, 0) with { Y = yd }, M(xd1, 0) with { Y = yd }, 0, scale, Layers.Dim, Zm(bd)));
            d.Add(new Dim(M(xd1, 0) with { Y = yd }, M(W, 0) with { Y = yd }, 0, scale, Layers.Dim, "L"));
        }
        var e = d.Extents;
        d.T(new P2(e.MinX, e.MaxY + 2.5), TH, r.JoistBrick ? "(mbushja me tullë)" : "(mbushja me polisterol)", Layers.Text, HA.Left, VA.Bottom);
        e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), "FRAGMENT SOLETE ME TRAVETA NË NJË DREJTIM" + sub, $"SH. 1:{scale}");
        return d;
    }

    /// <summary>Fragment solete me traveta në dy drejtime, në mes të hapësirës: 3 × 2 brinjë, një stafë për bllok.</summary>
    static Drawing FragmentCross(VkProject p, JoistFloor jf, JoistPanel pn, int scale, string sub)
    {
        var r = pn.R; var dx = pn.Dirs[0]; var dy = pn.Dirs[1];
        double s = 1.0 / scale, i = pn.I, bw = pn.Bw, c = p.Info.CoverSlab, half = Math.Min(250, (i - bw) / 2);
        double x0 = -bw / 2 - half, x1 = 2 * i + bw / 2 + half, y0 = -bw / 2 - half, y1 = i + bw / 2 + half;
        var d = new Drawing("fragment dy drejtime") { Tag = $"{JoistDesign.Kind}:{pn.Key}@{scale}" };
        P2 M(double x, double y) => new(x * s, y * s);
        var rx = new[] { 0.0, i, 2 * i }; var ry = new[] { 0.0, i };   // rx: brinjët Y (vertikale), ry: brinjët X
        d.Add(new Hatch(new List<P2> { M(x0, y0), M(x1, y0), M(x1, y1), M(x0, y1) }, Layers.ConcreteFill));
        var cx = new List<(double A, double B, bool F)> { (x0, -bw / 2, false), (bw / 2, i - bw / 2, true), (i + bw / 2, 2 * i - bw / 2, true), (2 * i + bw / 2, x1, false) };
        var cy = new List<(double A, double B, bool F)> { (y0, -bw / 2, false), (bw / 2, i - bw / 2, true), (i + bw / 2, y1, false) };
        foreach (var (xa, xb, fx) in cx)
            foreach (var (ya, yb, fy) in cy)
            {
                var bl = new List<P2> { M(xa, ya), M(xb, ya), M(xb, yb), M(xa, yb) };
                d.Add(new Hatch(bl, r.JoistBrick ? Layers.LeanFill : Layers.InsulationFill));
                if (ya > y0 + 1) d.L(bl[0], bl[1], Layers.Thin); if (yb < y1 - 1) d.L(bl[3], bl[2], Layers.Thin);
                if (xa > x0 + 1) d.L(bl[0], bl[3], Layers.Thin); if (xb < x1 - 1) d.L(bl[1], bl[2], Layers.Thin);
                if (fx && fy) BlockMark(d, bl[0], bl[2], r.JoistBrick);
            }
        double ms = pn.MeshS;
        double Off(double v, double[] rr) { foreach (var q in rr) if (Math.Abs(Math.Abs(v - q) - (bw / 2 - c)) < 14) return v + 28; return v; }
        var mx = new List<double>(); var my = new List<double>();
        for (double x = x0 + 60; x < x1 - 20; x += ms) mx.Add(Off(x, rx));
        for (double y = y0 + 60; y < y1 - 20; y += ms) my.Add(Off(y, ry));
        foreach (var y in my) d.L(M(x0 + 15, y), M(x1 - 15, y), Layers.BarThin);
        foreach (var x in mx) d.L(M(x, y0 + 15), M(x, y1 - 15), Layers.BarThin);
        double ox = bw / 2 - c - dx.StDia - dx.DiaBot / 2.0, oy = bw / 2 - c - dy.StDia - dy.DiaBot / 2.0, hs = bw / 2 - c;
        foreach (var yc in ry) foreach (var sg in new[] { -1, 1 }) d.L(M(x0, yc + sg * ox), M(x1, yc + sg * ox), Layers.Bar);
        foreach (var xc in rx) foreach (var sg in new[] { -1, 1 }) d.L(M(xc + sg * oy, y0), M(xc + sg * oy, y1), Layers.Bar);
        // stafat: një (ose më shumë) në çdo bllok
        List<double> St(JoistDir q, double a, double b, double[] rr)
        {
            var res = new List<double>(); if (q.StDia == 0) return res;
            int per = Math.Max(1, (int)Math.Round(i / q.StS));
            for (int u = -1; u < rr.Length; u++) for (int j = 0; j < per; j++) { double v = u * i + bw / 2 + (i - bw) * (j + 0.5) / per; if (v > a + 25 && v < b - 25) res.Add(v); }
            return res;
        }
        var sx = St(dx, x0, x1, rx); var sy = St(dy, y0, y1, ry);
        foreach (var yc in ry) foreach (var x in sx) d.L(M(x, yc - hs), M(x, yc + hs), Layers.Stirrup);
        foreach (var xc in rx) foreach (var y in sy) d.L(M(xc - hs, y), M(xc + hs, y), Layers.Stirrup);
        PileSheet.Zig(d, M(x0, y0), M(x0, y1)); PileSheet.Zig(d, M(x1, y0), M(x1, y1)); PileSheet.Zig(d, M(x0, y0), M(x1, y0)); PileSheet.Zig(d, M(x0, y1), M(x1, y1));

        // ---- etiketat
        double top = M(0, y1).Y + 4, bot = M(0, y0).Y - 4, xl = M(x0, 0).X - 4, xr = M(x1, 0).X + 4;
        int stN = JoistDesign.NrOf(jf, JoistDesign.Rib, bw, pn, dx.StDia);
        // majtas: stafat e brinjëve X, rrjeta Y
        if (sx.Count > 1)
        {
            d.L(new P2(xl, i * s), M(sx[1], i), Layers.Thin); foreach (var x in sx.Take(2)) Tick(d, M(x, i));
            Lab(d, new P2(xl, i * s), stN, $"StØ{dx.StDia}/{Num.Cm5(dx.StS)}", false);
        }
        double yh = bw / 2 + (i - bw) * 0.2;
        d.L(new P2(xl, yh * s), M(mx[2], yh), Layers.Thin); foreach (var x in mx.Take(3)) Tick(d, M(x, yh));
        Lab(d, new P2(xl, yh * s), NrMesh(jf, pn, false), $"Ø{pn.MeshDia}/{Num.Cm5(ms)}", false);
        // djathtas: shufrat e brinjëve Y (vertikale)
        double yv = bw / 2 + (i - bw) * 0.78;
        d.L(M(-oy, yv), new P2(xr, yv * s), Layers.Thin); foreach (var xc in rx) foreach (var sg in new[] { -1, 1 }) Tick(d, M(xc + sg * oy, yv));
        d.L(new P2(xr, yv * s + 2.4), new P2(xr, yv * s - 2.4), Layers.Thin);
        Lab(d, new P2(xr, yv * s + 2.4), NrTop(r, jf, pn, dy, 0), $"{dy.Top.Max(t => t.N)}Ø{dy.Top.Max(t => t.D)}/Tv sipër", true);
        Lab(d, new P2(xr, yv * s - 2.4), NrBot(r, jf, pn, dy), $"{dy.NBot}Ø{dy.DiaBot}/Tv poshtë", true);
        // poshtë: shufrat e brinjëve X
        double xv = i + bw / 2 + (i - bw) * 0.2;
        d.L(M(xv, i + ox), new P2(xv * s, bot - 5), Layers.Thin); foreach (var yc in ry) foreach (var sg in new[] { -1, 1 }) Tick(d, M(xv, yc + sg * ox));
        d.L(new P2(xv * s, bot), new P2(xv * s + 3, bot), Layers.Thin); d.L(new P2(xv * s, bot - 5), new P2(xv * s + 3, bot - 5), Layers.Thin);
        Lab(d, new P2(xv * s + 3, bot), NrTop(r, jf, pn, dx, 0), $"{dx.Top.Max(t => t.N)}Ø{dx.Top.Max(t => t.D)}/Tv sipër", true);
        Lab(d, new P2(xv * s + 3, bot - 5), NrBot(r, jf, pn, dx), $"{dx.NBot}Ø{dx.DiaBot}/Tv poshtë", true);
        // sipër: rrjeta X dhe stafat e brinjëve Y
        double xw = bw / 2 + (i - bw) * 0.12;
        d.L(M(xw, my[^3]), new P2(xw * s, top), Layers.Thin); foreach (var y in my.TakeLast(3)) Tick(d, M(xw, y));
        d.L(new P2(xw * s, top), new P2(xw * s - 3, top), Layers.Thin);
        Lab(d, new P2(xw * s - 3, top), NrMesh(jf, pn, true), $"Ø{pn.MeshDia}/{Num.Cm5(ms)}", false);
        if (sy.Count > 0)
        {
            double xs = 2 * i + hs * 0.3;
            d.L(M(xs, sy[0]), new P2(xs * s, top), Layers.Thin); foreach (var y in sy) Tick(d, M(xs, y));
            d.L(new P2(xs * s, top), new P2(xs * s - 3, top), Layers.Thin);
            Lab(d, new P2(xs * s - 3, top), stN, $"StØ{dy.StDia}/{Num.Cm5(dy.StS)}", false);
        }
        // kuotat: poshtë dhe djathtas (jashtë etiketave)
        double yd = bot - 11, xq = d.Extents.MaxX + 3;
        for (int q = 0; q < 3; q++)
        {
            d.Add(new Dim(new P2((rx[q] - bw / 2) * s, yd), new P2((rx[q] + bw / 2) * s, yd), 0, scale, Layers.Dim, Zm(bw)));
            if (q > 0) d.Add(new Dim(new P2((rx[q - 1] + bw / 2) * s, yd), new P2((rx[q] - bw / 2) * s, yd), 0, scale, Layers.Dim, Zm(i - bw)));
        }
        for (int q = 0; q < 2; q++)
        {
            d.Add(new Dim(new P2(xq, (ry[q] + bw / 2) * s), new P2(xq, (ry[q] - bw / 2) * s), 0, scale, Layers.Dim, Zm(bw)));
            if (q > 0) d.Add(new Dim(new P2(xq, (ry[q] - bw / 2) * s), new P2(xq, (ry[q - 1] + bw / 2) * s), 0, scale, Layers.Dim, Zm(i - bw)));
        }
        var e = d.Extents;
        d.T(new P2(e.MinX, e.MaxY + 2.5), TH, (r.JoistBrick ? "(mbushja me tullë; " : "(mbushja me polisterol; ") + "në mes të hapësirës)", Layers.Text, HA.Left, VA.Bottom);
        e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), "FRAGMENT SOLETE ME TRAVETA NË DY DREJTIME" + sub, $"SH. 1:{scale}");
        return d;
    }

    // ==================================================================================================================
    // brinja shpërndarëse, brezi i konsolës dhe specifikimi i stafave
    // ==================================================================================================================

    /// <summary>Prerja e brinjës shpërndarëse / e brezit me 2 ose 3 shufra poshtë e sipër dhe stafën e mbyllur.</summary>
    static Drawing BandSection(JoistFloor jf, JoistPanel pn, double width, int n, int bar, int stir, string stText, string title, int scale, int dia = 12, int top = 0)
    {
        double s = 1.0 / scale, h = pn.H, c = 25;
        var d = new Drawing(title.ToLowerInvariant());
        P2 M(double x, double z) => new(x * s, z * s);
        var o = new List<P2> { M(0, 0), M(width, 0), M(width, h), M(0, h) };
        d.Add(new Hatch(o, Layers.ConcreteFill)); d.Add(new PLine(o, true, Layers.Concrete));
        ClosedStirrup(d, M(c + 4, c + 4), M(width - c - 4, h - c - 4), 1.6, 6);
        var xs = Enumerable.Range(0, n).Select(q => c + 14 + (width - 2 * c - 28) * q / (n - 1)).ToList();
        foreach (var x in xs) foreach (var z in new[] { c + 14, h - c - 14 }) d.Add(new Circle(M(x, z), 0.6, Layers.Bar, true));
        double tx = M(width, 0).X + 5;
        foreach (var (z, y) in new[] { (h - c - 14, M(0, h).Y + 3), (c + 14, M(0, 0).Y - 3) })
        {
            foreach (var x in xs) d.L(M(x, z), new P2(x * s, y), Layers.Thin);
            d.L(new P2(xs[0] * s, y), new P2(tx, y), Layers.Thin);
            bool up = z > h / 2; Lab(d, new P2(tx, y), up && top > 0 ? top : bar, $"{n}Ø{(up ? 12 : dia)}", true);
        }
        d.L(M(width - c - 4, h / 2), new P2(tx, h / 2 * s), Layers.Thin);
        Lab(d, new P2(tx, h / 2 * s), stir, stText, true);
        double xd = -5, yd = M(0, 0).Y - 8;
        d.Add(new Dim(new P2(xd, h * s), new P2(xd, 0), 0, scale, Layers.Dim, Zm(h)));
        d.Add(new Dim(new P2(0, yd), new P2(width * s, yd), 0, scale, Layers.Dim, Zm(width)));
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), title, $"SH. 1:{scale}");
        return d;
    }

    static void ClosedStirrup(Drawing d, P2 a, P2 b, double cr, double hook)
    {
        d.Add(new PLine(new List<P2>
        {
            new(a.X + cr, a.Y), new(b.X - cr, a.Y), new(b.X, a.Y + cr), new(b.X, b.Y - cr), new(b.X - cr, b.Y), new(a.X + cr, b.Y), new(a.X, b.Y - cr), new(a.X, a.Y + cr),
        }, true, Layers.Bar));
        double hk = Math.Min(hook, Math.Min(b.X - a.X, b.Y - a.Y) * 0.45) * 0.707;
        d.L(new P2(a.X, b.Y - cr), new P2(a.X + hk, b.Y - cr - hk), Layers.Bar);
        d.L(new P2(a.X + cr, b.Y), new P2(a.X + cr + hk, b.Y - hk), Layers.Bar);
    }

    /// <summary>Brinja shpërndarëse, brezi i majës dhe skicat e stafave me përmasa jashtë–jashtë (një për çdo lloj).</summary>
    static List<Drawing> CastStirrups(JoistFloor jf, int scale)
    {
        var res = new List<Drawing>();
        var cast = jf.Panels.Where(x => !x.R.JoistPrecast).ToList();
        if (cast.Count == 0) return res;
        var parts = new List<Drawing>();
        if (cast.FirstOrDefault(x => x.Dirs.Any(q => q.DistRibs > 0)) is { } ds)
        {
            var dr = ds.Dirs.First(q => q.DistRibs > 0);
            int nr = jf.Bars.FirstOrDefault(b => b.Name == "Poz. 6 shpërndarëse")?.Nr ?? 0;
            parts.Add(BandSection(jf, ds, ds.R.JoistDistWidth, 2, nr, JoistDesign.NrOf(jf, JoistDesign.Dist, ds.R.JoistDistWidth, ds, dr.StDia), $"StØ{dr.StDia}/{Num.Cm5(ds.R.JoistStirrupSpacing)}",
                                  $"BRINJA SHPËRNDARËSE {Zm(ds.R.JoistDistWidth)}×{Zm(ds.H)}", scale));
        }
        if (cast.FirstOrDefault(x => x.R.JoistTipBand > 0 && x.Dirs.Any(q => q.Tip >= 0)) is { } tp)
        {
            int nr = jf.Bars.FirstOrDefault(b => b.Name == "Poz. 8 brezi i majës")?.Nr ?? 0;
            parts.Add(BandSection(jf, tp, tp.R.JoistTipBand, 3, nr, JoistDesign.NrOf(jf, JoistDesign.TipBand, tp.R.JoistTipBand, tp, 8), "StØ8/20", $"BREZI I KONSOLËS {Zm(tp.R.JoistTipBand)}×{Zm(tp.H)}", scale));
        }
        if (cast.FirstOrDefault(x => x.Heads.Any()) is { } hp) parts.Add(HeadDetail(jf, hp, scale));
        // specifikimi i stafave
        var st = jf.Bars.Where(b => b.Role == BarRole.Stirrup).OrderBy(b => b.Nr).ToList();
        if (st.Count > 0)
        {
            var d = new Drawing("specifikimi i stafave"); double x = 0, s = 1.0 / scale;
            foreach (var b in st)
            {
                double w = b.Path.Max(q => q.X) * s, h = b.Path.Max(q => q.Y) * s;
                ClosedStirrup(d, new P2(x, 0), new P2(x + w, h), Math.Min(1.6, w * 0.2), 8);
                d.T(new P2(x + w / 2, h + 1), TH, Num.Cm5(w / s), Layers.Text, HA.Center, VA.Bottom); d.T(new P2(x + w / 2, -1), TH, Num.Cm5(w / s), Layers.Text, HA.Center, VA.Top);
                d.T(new P2(x - 1, h / 2), TH, Num.Cm5(h / s), Layers.Text, HA.Center, VA.Bottom, Math.PI / 2); d.T(new P2(x + w + 1, h / 2), TH, Num.Cm5(h / s), Layers.Text, HA.Center, VA.Top, Math.PI / 2);
                var at = new P2(x - 2, -6.5);
                Lab(d, at, b.Nr, $"StØ{b.Dia} L={Num.Cm(b.Length)}", true);
                d.T(at + new P2(0, -3.4), 1.6, b.Name.Replace("Poz. 7 stafë ", "") + ", grepa 135°", Layers.Text, HA.Left, VA.Middle);
                x += Math.Max(w + 12, TextMetrics.Width(b.Name.Replace("Poz. 7 stafë ", "") + ", grepa 135°", 1.6) + 5);
            }
            var e = d.Extents;
            d.ViewTitle(new P2(e.MinX, e.MaxY + 4), "SPECIFIKIMI I STAFAVE", $"SH. 1:{scale}");
            parts.Add(d);
        }
        // rreshta me nga dy: prerjet, pastaj stafat
        res.Add(parts.Count >= 3 ? PileSheet.Stack(Gap, PileSheet.Beside(Gap * 1.5, parts.Take(parts.Count - 1).ToArray()), parts[^1]) : PileSheet.Stack(Gap, parts.ToArray()));
        return res;
    }

    /// <summary>Prerja e brinjës tërthore në buzë të një hapjeje (kanali).</summary>
    static Drawing HeadDetail(JoistFloor jf, JoistPanel pn, int scale)
    {
        var h = pn.Heads.MaxBy(x => x.Ln)!; var (bot, top) = JoistDesign.HeadNr(jf, pn, h);
        return BandSection(jf, pn, h.Wd, 2, bot, JoistDesign.NrOf(jf, JoistDesign.HeadStirrup(jf, h), h.Wd, pn, h.StDia), $"StØ{h.StDia}/{Num.Cm5(h.StS)}", $"BRINJA TËRTHORE TE HAPJA {Zm(h.Wd)}×{Zm(pn.H)}", scale, h.Dia, top);
    }

    /// <summary>Shënimi për hapjet e vogla; null kur kati nuk ka.</summary>
    static string? HeadNote(JoistFloor jf) => jf.Panels.FirstOrDefault(x => x.Heads.Any()) is not { } pn ? null
        : $"Hapjet e vogla (kanale deri {Num.Cm(PlanSheet.TrimMost)} cm): brinjët e prera mbështeten te brinja tërthore {Zm(pn.Heads.First().Wd)}×{Zm(pn.H)} në buzë të hapjes (Poz. 9); brinja anash hapjes është e dyfishtë nga trau në tra, me të njëjtin hekur te secila.";

    static List<string> CastNotes(VkProject p, Urim r, JoistFloor jf, JoistPanel rep, bool brick, bool eps)
    {
        double lap = Num.Up(r.Lowest(jf.Panels.Select(x => x.S.Concrete)).Lap(r.JoistRibDia), 50);
        var n = new List<string>
        {
            $"Betoni {ConcreteClass.Join(p.Info, jf.Panels.Select(x => x.S.Concrete))}, çeliku B500C; shtresa mbrojtëse {Num.Cm5(p.Info.CoverSlab)} cm. Tv = për travetë.",
            "Brinjët derdhen në vend mbi kallëp të plotë, bashkë me shtresën dhe trarët.",
            $"Shufrat poshtë: nga trau në tra, mbivendosen {Num.Cm(lap)} cm mbi tra; te skaji me këmbë lart.",
            $"Shufrat sipër: nga mesi i një hapësire në mes të tjetrës, mbivendosen {Num.Cm(lap)} cm në mes të hapësirës; te skaji me këmbë poshtë.",
            "Stafat e brinjëve të mbyllura, me grepa 135°: në një drejtim me hapin e shënuar, në dy drejtime një për çdo bllok.",
            $"Rrjeta e shtresës Ø{rep.MeshDia}/{Num.Cm5(rep.MeshS)} në të dy drejtimet, mbivendosje 30 cm, hyn 20 cm në trarë.",
        };
        if (jf.Panels.Any(x => x.Dirs.Any(q => q.DistRibs > 0))) n.Add($"Brinja shpërndarëse {Zm(r.JoistDistWidth)}×{Zm(rep.H)}: 1 për l = 4.5–6.5 m, 2 për l > 6.5 m.");
        if (HeadNote(jf) is { } hn) n.Add(hn);
        if (jf.Panels.Any(x => x.Dirs.Any(q => q.Band.Any(b => b > 0)))) n.Add($"Brezat e plotë te mbështetjet sipas tabelës: blloqet hiqen{(eps ? " (EPS i prerë)" : "")}.");
        if (jf.Panels.Any(x => x.Dirs.Any(q => q.Tip >= 0))) n.Add("Konsola: shufrat sipër shkojnë deri në majë me këmbë poshtë; brezi i majës lidh brinjët. Mbështetjet hiqen të fundit, nga maja te trau.");
        n.Add("Nën muret ndarëse paralel me brinjët: brinjë e dyfishtë.");
        n.Add(eps ? "Në faqen e poshtme (ana e polisterolit) vihet rrjetë suvatimi në kallëp para hekurit, jo te trarët." : "Blloqet lagen dhe pastrohen para betonimit.");
        n.Add("Blloqet nuk llogariten në rezistencë." + (brick ? $" Tulla: ≤ {Num.F(r.JoistBrickG, "0.#")} kN/m³ (e futur në ngarkesë)." : ""));
        n.Add("Mbështetjet e përkohshme hiqen kur betoni arrin 70 % fck ose pas 28 ditëve.");
        return n;
    }
}
