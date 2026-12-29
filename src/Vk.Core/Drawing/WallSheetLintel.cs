using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

public static partial class WallSheet
{
    // ================================================================== detaji i arkitravës mbi derë

    /// <summary>Një arkitër mbi derë: muri, kati, dera dhe shufrat e saj (shufrat AR dhe stafat SA brenda derës).</summary>
    internal sealed record LintelItem(WallStack S, WallLevel L, WallOpening D, List<RebarSet> Bars, List<(RebarSet B, int J)> Hoops, string Sig);

    /// <summary>Shkalla e detajit të arkitravës (pamja dhe prerja a-a); 50 kur 1:25 nuk nxë në fletë.</summary>
    public const int LintelScale = 25;

    /// <summary>Shkalla e prerjes a-a të arkitrës: si pamja e detajit, por jo më e vogël se 1:25.</summary>
    internal static int LintelSecScale(int ls) => ls > LintelScale ? LintelScale : ls;

    /// <summary>Arkitrat e një muri, kat për kat nga poshtë lart (dyert dhe dritaret që kanë shufra arkitre).</summary>
    internal static List<LintelItem> Lintels(WallStack s, WallPlan pl, WallBook book)
    {
        var res = new List<LintelItem>();
        foreach (var L in pl.Levels)
        {
            var st = L.St;
            foreach (var d in L.Doors.Concat(L.Windows))
            {
                double U(P3 q) => s.Local(q.XY).X;
                var bars = st.Bars.Where(b => b.Part == WallPart.Lintel && b.Curve.Count > 1)
                                  .Where(b => b.Curve.Min(U) <= d.U0 + 1 && b.Curve.Max(U) >= d.U1 - 1).ToList();
                if (bars.Count == 0) continue;
                var hoops = new List<(RebarSet, int)>();
                foreach (var b in st.Bars.Where(b => b.Part == WallPart.LintelHoop && b.Curve.Count > 0))
                    for (int j = 0; j < b.Count; j++)
                    {
                        double u = U(b.Curve[0] + b.Offset(j));
                        if (u > d.U0 - 1 && u < d.U1 + 1) hoops.Add((b, j));
                    }
                // tipi: gjerësia e derës, trashësia, pozicionet me sasitë (pozicionet e njëjta = armim i njëjtë, edhe kur soleta
                // sipër ka trashësi tjetër)
                var pos = bars.Select(b => (Nr: book.PosOf.GetValueOrDefault(b), N: b.Count))
                              .Concat(hoops.GroupBy(h => h.Item1).Select(g => (Nr: book.PosOf.GetValueOrDefault(g.Key), N: g.Count())))
                              .GroupBy(x => x.Nr).Select(g => $"{g.Key}x{g.Sum(x => x.N)}").OrderBy(x => x, StringComparer.Ordinal);
                string sig = $"{Math.Round(d.Width)}|{Math.Round(st.T)}|{string.Join(",", pos)}";
                res.Add(new LintelItem(s, L, d, bars, hoops, sig));
            }
        }
        return res;
    }

    /// <summary>Emrat e tipeve të arkitravës (A1, A2 …) për një grup muresh, sipas radhës së pamjeve dhe kateve.</summary>
    internal static Dictionary<string, string> LintelNames(IEnumerable<LintelItem> all)
    {
        var names = new Dictionary<string, string>();
        foreach (var it in all)
            if (!names.ContainsKey(it.Sig)) names[it.Sig] = $"A{names.Count + 1}";
        return names;
    }

    /// <summary>
    /// Detajet që nuk nxënë te fleta e murit: në rreshta me kolona të barabarta, fleta më e vogël horizontale që i nxë të gjitha (A3 → A2 → A1), vendndodhja në fund
    /// djathtas; kur as A1 nuk mjafton, fleta mbushet dhe vazhdon tjetra.
    /// </summary>
    static List<Sheet> LintelSheets(List<Drawing> all, string who, Func<double, Drawing> key)
    {
        const double gap = 12; var res = new List<Sheet>(); double w = all.Max(d => d.Extents.W), h = all.Max(d => d.Extents.H);
        // sa detaje nxë formati: qelitë që nuk prekin vendndodhjen
        (List<P2> At, Drawing Key, Box Kb) Cells(SheetFormat f, double kh)
        {
            var a = f.Area; var kd = key(kh); var ke = kd.Extents; var kb = new Box(a.MaxX - ke.W, a.MinY, a.MaxX, a.MinY + ke.H); int nx = Math.Max(1, (int)((a.W + gap) / (w + gap))), ny = Math.Max(1, (int)((a.H + gap) / (h + gap)));
            double sx = nx == 1 ? 0 : Math.Min(w + 3 * gap, (a.W - w) / (nx - 1)), sy = ny == 1 ? 0 : Math.Min(h + 2 * gap, (a.H - h) / (ny - 1)); var at = new List<P2>();
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) { var q = new P2(a.MinX + i * sx, a.MaxY - j * sy); if (!new Box(q.X, q.Y - h, q.X + w, q.Y).Overlaps(kb, gap / 2)) at.Add(q); }
            return (at, kd, kb);
        }
        for (int done = 0; done < all.Count;)
        {
            int left = all.Count - done; (SheetFormat F, List<P2> At, Drawing Key, Box Kb)? got = null;
            foreach (var f in new[] { Formats.A3, Formats.A2H, Formats.A1 }) { foreach (var kh in new[] { 100.0, 80, 65 }) { var (at, kd, kb) = Cells(f, kh); if (at.Count >= left || f == Formats.A1 && kh == 65) { got = (f, at, kd, kb); break; } } if (got is not null) break; }
            var (fm, cells, kd0, kb0) = got!.Value; int n = Math.Max(1, Math.Min(left, cells.Count)); var c = new Drawing { Blocks = true }; for (int i = 0; i < n; i++) { var d = all[done + i]; var e = d.Extents; var q = i < cells.Count ? cells[i] : new P2(fm.Area.MinX, fm.Area.MaxY); c.AddNested(d, new P2(q.X - e.MinX, q.Y - e.MaxY)); }
            c.AddNested(kd0, new P2(kb0.MinX - kd0.Extents.MinX, kb0.MinY - kd0.Extents.MinY)); var sh = new Sheet { Format = fm, Content = c, Title = $"{who} – DETAJET E ARKITRAVAVE", Scales = $"1:{LintelScale}" }; if (cells.Count == 0) sh.Warnings.Add($"{fm.Name} 1:{LintelScale}: detaji i arkitravës del jashtë fletës"); res.Add(sh); done += n;
        }
        return res;
    }

    /// <summary>
    /// DETAJI I ARKITRAVËS (si Objekti D / praktika shqiptare): pamja e arkitrës mbi derë me shufrat lart e poshtë
    /// (kthimet 90°), anësoret, stafat e mbyllura në gjithë hapjen dhe zgjatjet l0 përtej faqeve të derës; prerja a-a
    /// me stafën, shufrat dhe soletën. Etiketat "(nr) nØd L=…" me pozicionet e tabelës së murit.
    /// </summary>
    internal static Drawing LintelDetail(LintelItem it, string name, int same, WallBook book, int view, int es = LintelScale, int ss = LintelScale)
    {
        var (s, L, d, bars, hoops, _) = it;
        var st = L.St;
        var dr = new Drawing("arkitra") { Tag = $"mur:{WallDetailer.Key(s)}|{st.TopName}@{es}" };
        double k = 1.0 / es;
        double U(P3 q) => s.Local(q.XY).X;
        double V(P3 q) => s.Local(q.XY).Y - st.Off;
        // kuota e shufrës = segmenti horizontal (kthimet janë këmbë vertikale)
        double BarZ(RebarSet b) => b.Curve.Count >= 3 ? b.Curve[1].Z : b.Curve[0].Z;

        double ua = bars.Min(b => b.Curve.Min(U)), ub = bars.Max(b => b.Curve.Max(U));
        double uL = Math.Max(L.Ue0, ua - 150), uR = Math.Min(L.Ue1, ub + 150);
        bool endL = uL <= L.Ue0 + 1, endR = uR >= L.Ue1 - 1;
        double zLow = Math.Max(d.Z0, d.Z1 - Math.Max(200, 8.0 * es));   // ~8 mm letre nga dera
        bool above = it.L.K < s.Storeys.Count - 1;
        double zTop = above ? st.Z1 + 100 : st.Z1;
        double sx = view > 0 ? -1 : 1;
        double uc = (uL + uR) / 2;
        double X(double u) => sx * (u - uc) * k;
        double Y(double z) => (z - d.Z1) * k;
        double xMin = Math.Min(X(uL), X(uR)), xMax = Math.Max(X(uL), X(uR));

        // ---- titulli
        double yTitle = Y(zTop) + 13;
        dr.ViewTitle(new P2(xMin, yTitle), $"DETAJI I ARKITRAVËS {name}", $"SH. 1:{es}", 3.0);
        dr.T(new P2(xMin, yTitle - 4.2), 1.8,
             $"{(d.IsDoor ? "dera" : "hapja")} {Num.Cm(d.Width)}/{Num.Cm(d.Height)} · t = {Num.Cm(st.T)} cm · {same} copë", Layers.Text, HA.Left, VA.Top);

        // ---- betoni: faqet e murit, hapja, ndërprerjet
        void Edge(double u, bool end) { var a = new P2(X(u), Y(zLow)); var b = new P2(X(u), Y(zTop)); if (end) dr.L(a, b, Layers.Concrete); else Break(dr, a, b); }
        Edge(uL, endL); Edge(uR, endR);
        foreach (var uj in new[] { d.U0, d.U1 }) dr.L(new P2(X(uj), Y(zLow)), new P2(X(uj), Y(d.Z1)), Layers.Concrete);
        dr.L(new P2(X(d.U0), Y(d.Z1)), new P2(X(d.U1), Y(d.Z1)), Layers.Concrete);
        if (d.U0 > uL + 1) Break(dr, new P2(X(uL), Y(zLow)), new P2(X(d.U0), Y(zLow)));
        if (d.U1 < uR - 1) Break(dr, new P2(X(d.U1), Y(zLow)), new P2(X(uR), Y(zLow)));
        if (above) Break(dr, new P2(X(uL), Y(zTop)), new P2(X(uR), Y(zTop)));
        else dr.L(new P2(X(uL), Y(zTop)), new P2(X(uR), Y(zTop)), Layers.Concrete);
        if (st.SlabDepth > 0)
        {
            dr.L(new P2(xMin, Y(st.Z1 - st.SlabDepth)), new P2(xMax, Y(st.Z1 - st.SlabDepth)), Layers.Hidden);
            if (above) dr.L(new P2(xMin, Y(st.Z1)), new P2(xMax, Y(st.Z1)), Layers.Hidden);
        }
        dr.T(new P2((X(d.U0) + X(d.U1)) / 2, Y(zLow) + 1.2), 1.6, d.IsDoor ? "DERË" : "HAPJE", Layers.Text, HA.Center, VA.Bottom);

        // ---- shufrat (të dy faqet bien njëra mbi tjetrën) dhe stafat
        foreach (var b in bars)
            for (int j = 0; j < b.Count; j++)
            {
                var off = b.Offset(j);
                dr.Add(new PLine(b.Curve.Select(q => new P2(X(U(q + off)), Y(q.Z + off.Z))).ToList(), false, Layers.Bar));
            }
        foreach (var (b, j) in hoops)
        {
            var q0 = b.Curve[0] + b.Offset(j);
            double u = U(q0);
            dr.L(new P2(X(u), Y(b.Curve.Min(q => q.Z))), new P2(X(u), Y(b.Curve.Max(q => q.Z))), Layers.Stirrup);
        }

        // ---- kuotat lart: l0 | dera | l0 (dhe pjesët e murit jashtë shufrave)
        double yDim = Y(zTop) + 3.2;
        // (shtresa mbrojtëse te skaji i murit nuk kuotohet: vetëm l0 | dera | l0 dhe muri jashtë shufrave kur ka)
        var us = new List<double> { ua, d.U0, d.U1, ub };
        if (ua - uL >= 60) us.Insert(0, uL);
        if (uR - ub >= 60) us.Add(uR);
        var chain = us.Distinct().Select(X).OrderBy(x => x).ToList();
        for (int i = 0; i + 1 < chain.Count; i++)
            if (chain[i + 1] - chain[i] > 0.4)
                dr.Add(new Dim(new P2(chain[i], yDim), new P2(chain[i + 1], yDim), 0, es, Layers.Dim));
        // majtas: lartësia e arkitrës nën soletë dhe soleta
        double xDim = xMin - 3.5;
        var zs = new List<double> { d.Z1 };
        if (st.SlabDepth > 0) zs.Add(st.Z1 - st.SlabDepth);
        zs.Add(st.Z1);
        for (int i = 0; i + 1 < zs.Count; i++)
            dr.Add(new Dim(new P2(xDim, Y(zs[i])), new P2(xDim, Y(zs[i + 1])), 0, es, Layers.Dim));

        // ---- shenjat e prerjes a-a në mes të derës
        double um = X((d.U0 + d.U1) / 2);
        foreach (var (y0, y1) in new[] { (Y(zTop) + 0.6, Y(zTop) + 2.6), (Y(zLow) - 0.6, Y(zLow) - 2.6) })
        {
            dr.L(new P2(um, y0), new P2(um, y1), Layers.Bar);
            dr.T(new P2(um + 0.8, (y0 + y1) / 2), 1.8, "a", Layers.Bar, HA.Left, VA.Middle);
        }

        // ---- etiketat djathtas: një rresht për çdo kuotë shufre, nga lart poshtë; stafat në fund
        string LenCm(RebarSet b) => Num.Cm(book.Positions.FirstOrDefault(p => p.Nr == book.PosOf.GetValueOrDefault(b))?.Length ?? b.BarLength);
        // çdo shufër më vete (një bashkësi mund të ketë disa rreshta përgjatë z)
        var each = bars.SelectMany(b => Enumerable.Range(0, b.Count).Select(j => (B: b, Z: BarZ(b) + b.Offset(j).Z))).ToList();
        var rows = each.GroupBy(x => Math.Round(x.Z / 5) * 5)
                       .Select(g => (Z: g.Key, Nr: book.PosOf.GetValueOrDefault(g.First().B), N: g.Count(), Dia: g.First().B.Dia, Len: LenCm(g.First().B)))
                       .OrderByDescending(x => x.Z).ToList();
        double xEnd = xMax, xLab = xMax + 9;
        double yPrev = double.MaxValue;
        foreach (var rw in rows)
        {
            double y = Math.Min(Y(rw.Z), yPrev - 4.0);
            yPrev = y;
            dr.Add(new PLine(new[] { new P2(xEnd - 0.6, Y(rw.Z)), new P2(xLab - 4.4, Y(rw.Z)), new P2(xLab - 3.4, y) }, false, Layers.Thin));
            if (rw.Nr > 0) dr.Bubble(new P2(xLab - 1.4, y), rw.Nr, 1.7);
            dr.T(new P2(xLab + 0.8, y), 1.8, $"{rw.N}Ø{Num.F(rw.Dia)} L={rw.Len}", Layers.Text, HA.Left, VA.Middle);
        }
        if (hoops.Count > 0)
        {
            var hb = hoops[0].B;
            int nrH = book.PosOf.GetValueOrDefault(hb);
            double sp = hoops.Count > 1 ? Math.Abs(U(hoops[1].B.Curve[0] + hoops[1].B.Offset(hoops[1].J)) - U(hb.Curve[0] + hb.Offset(hoops[0].J))) : hb.Spacing;
            double y = Math.Min(Y(d.Z1) + 1.0, yPrev - 4.0);
            if (nrH > 0) dr.Bubble(new P2(xLab - 1.4, y), nrH, 1.7);
            dr.T(new P2(xLab + 0.8, y), 1.8, $"{hoops.Count} StØ{Num.F(hb.Dia)}/{Num.Cm5(sp)} L={LenCm(hb)}", Layers.Text, HA.Left, VA.Middle);
            // vija e krehrit poshtë arkitrës, brenda derës
            double yc = Y(d.Z1) - 2.4;
            double xa = Math.Min(X(d.U0), X(d.U1)) + 1.0, xb = Math.Max(X(d.U0), X(d.U1)) - 1.0;
            if (xb - xa > 4)
            {
                foreach (var (b, j) in hoops) { double xh = X(U(b.Curve[0] + b.Offset(j))); dr.L(new P2(xh, yc - 0.6), new P2(xh, yc + 0.6), Layers.Stirrup); }
                dr.L(new P2(xa, yc), new P2(xb, yc), Layers.Thin);
            }
        }

        // ---- PRERJA a-a (1:25), poshtë pamjes dhe etiketave të saj
        double ks = 1.0 / ss;
        double hl = st.Z1 - d.Z1;
        double yS0 = dr.Extents.MinY - 9 - hl * ks;       // fundi i arkitrës në prerje
        double t = st.T, hs = Math.Min(st.SlabDepth, hl), ext = 250;
        double cx = xMin + 4 + ext * ks;  // faqja majtas e murit
        double PX(double v) => cx + (v + t / 2) * ks;
        double PY(double z) => yS0 + (z - d.Z1) * ks;
        dr.ViewTitle(new P2(xMin, PY(st.Z1) + 4.5), "PRERJA a-a", $"SH. 1:{ss}", 2.6);
        bool slL = st.SlabDepth > 0 && st.SlabSide <= 0, slR = st.SlabDepth > 0 && st.SlabSide >= 0;
        double zs0 = st.Z1 - hs;
        // kontura e bashkuar mur + soletë (pa vija ndarëse në betonin monolit)
        var poly = new List<P2> { new(PX(-t / 2), PY(d.Z1)), new(PX(t / 2), PY(d.Z1)) };
        if (slR) { poly.Add(new P2(PX(t / 2), PY(zs0))); poly.Add(new P2(PX(t / 2) + ext * ks, PY(zs0))); poly.Add(new P2(PX(t / 2) + ext * ks, PY(st.Z1))); }
        else poly.Add(new P2(PX(t / 2), PY(st.Z1)));
        if (slL) { poly.Add(new P2(PX(-t / 2) - ext * ks, PY(st.Z1))); poly.Add(new P2(PX(-t / 2) - ext * ks, PY(zs0))); poly.Add(new P2(PX(-t / 2), PY(zs0))); }
        else poly.Add(new P2(PX(-t / 2), PY(st.Z1)));
        dr.Add(new Hatch(poly, Layers.ConcreteFill));
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % poly.Count];
            bool free = Math.Abs(a.X - b.X) < 1e-6 && (Math.Abs(a.X - (PX(t / 2) + ext * ks)) < 1e-6 || Math.Abs(a.X - (PX(-t / 2) - ext * ks)) < 1e-6);
            if (free) Break(dr, a, b); else dr.L(a, b, Layers.Concrete);
        }
        // stafa (forma e vërtetë) me grepat 135° në qoshen lart
        if (hoops.Count > 0)
        {
            var hb = hoops[0].B;
            var off = hb.Offset(hoops[0].J);
            var pts = hb.Curve.Select(q => new P2(PX(V(q + off)), PY(q.Z + off.Z))).ToList();
            dr.Add(new PLine(pts, true, Layers.Stirrup));
            var c0 = pts.OrderByDescending(p => p.Y).ThenBy(p => p.X).First();
            var cen = Geo.Centroid(pts.Take(pts.Count - 1).ToList());
            dr.L(c0, c0 + (cen - c0).Unit * 1.6, Layers.Stirrup);
        }
        // shufrat në prerje
        var dots = new List<(P2 P, RebarSet B, double Z)>();
        double um0 = (d.U0 + d.U1) / 2;
        foreach (var b in bars)
            for (int j = 0; j < b.Count; j++)
            {
                var off = b.Offset(j);
                var q = (b.Curve.Count >= 3 ? b.Curve[1] : b.Curve[0]) + off;
                var p = new P2(PX(V(q)), PY(q.Z));
                dots.Add((p, b, q.Z));
                dr.Add(new Circle(p, Math.Max(b.Dia / 2 * ks, 0.35), Layers.BarDot, true));
            }
        // kuotat: trashësia poshtë, lartësia djathtas
        dr.Add(new Dim(new P2(PX(t / 2), PY(d.Z1)), new P2(PX(-t / 2), PY(d.Z1)), 2.6, ss, Layers.Dim));
        double xr = PX(t / 2) + (slR ? ext * ks : 0) + 3.0;
        var zz = new List<double> { d.Z1 };
        if (hs > 0) zz.Add(zs0);
        zz.Add(st.Z1);
        for (int i = 0; i + 1 < zz.Count; i++)
            dr.Add(new Dim(new P2(xr, PY(zz[i + 1])), new P2(xr, PY(zz[i])), 0, ss, Layers.Dim));
        // etiketat e prerjes: një për çdo kuotë, me vijë te pika e faqes së dukshme
        double xl2 = xr + 9;
        yPrev = double.MaxValue;
        foreach (var rw in rows)
        {
            var dp = dots.Where(x => Math.Abs(x.Z - rw.Z) < 6).OrderByDescending(x => x.P.X).FirstOrDefault();
            if (dp.B is null) continue;
            double y = Math.Min(dp.P.Y, yPrev - 4.0);
            yPrev = y;
            dr.Add(new PLine(new[] { dp.P, new P2(xl2 - 4.4, dp.P.Y), new P2(xl2 - 3.4, y) }, false, Layers.Thin));
            if (rw.Nr > 0) dr.Bubble(new P2(xl2 - 1.4, y), rw.Nr, 1.7);
            dr.T(new P2(xl2 + 0.8, y), 1.8, $"{rw.N}Ø{Num.F(rw.Dia)}", Layers.Text, HA.Left, VA.Middle);
        }
        if (hoops.Count > 0)
        {
            var hb = hoops[0].B;
            int nrH = book.PosOf.GetValueOrDefault(hb);
            double y = Math.Min(PY(d.Z1) + 2.5, yPrev - 4.0);
            // vija te faqja e stafës (poshtë, te barku i arkitrës)
            var off = hb.Offset(hoops[0].J);
            var hp = hb.Curve.Select(q => new P2(PX(V(q + off)), PY(q.Z + off.Z))).ToList();
            var foot = new P2(hp.Max(q => q.X), hp.Min(q => q.Y) + 1.2);
            dr.Add(new PLine(new[] { foot, new P2(xl2 - 4.4, y), new P2(xl2 - 3.4, y) }, false, Layers.Thin));
            if (nrH > 0) dr.Bubble(new P2(xl2 - 1.4, y), nrH, 1.7);
            double sp = hoops.Count > 1 ? Math.Abs(U(hoops[1].B.Curve[0] + hoops[1].B.Offset(hoops[1].J)) - U(hb.Curve[0] + hb.Offset(hoops[0].J))) : hb.Spacing;
            dr.T(new P2(xl2 + 0.8, y), 1.8, $"StØ{Num.F(hb.Dia)}/{Num.Cm5(sp)}", Layers.Text, HA.Left, VA.Middle);
        }
        dr.LineGaps(Drawing.GapLayers);
        return dr;
    }
}
