using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Drawing;

/// <summary>
/// Fletët K-PR: hekuri i gjithë projektit. Së pari tabela e sasive (kg për çdo Ø dhe grup elementesh, shufrat 12 m që blihen,
/// firo), pastaj skemat e prerjes për çdo Ø. Rreshtat mbushin kolonat e një flete A2 horizontale (A3 kur nxënë aty) dhe
/// vazhdojnë në fletën tjetër; e fundit merr formatin më të vogël që i nxë. Teksti i pozicioneve nuk del kurrë nga kolona e
/// vet: lista e plotë është te prerja.txt.
/// </summary>
public static class CuttingSheet
{
    const double Gap = 9, Hh = 7, TitleH = 8, TH = 1.9;
    // Herë | Skema e prerjes (m) | Mbetja | Shufra 12 m | Pozicionet
    // (Pozicionet marrin gjerësinë që mbetet nga kolona e fletës, ≥ 60 mm)
    static readonly double[] W0 = { 13, 58, 15, 48 };
    const double MinMarks = 60;

    /// <summary>Një rresht: koka e Ø-së (Head), një skemë, ose një copë jashtë shufrës 12 m.</summary>
    sealed record Row(string Times, string Text, string Rest, string Marks, CutPattern? P, double Stock, bool Head = false, bool Bad = false);

    public static List<Sheet> All(IReadOnlyList<CutPlan> plans, IReadOnlyList<QuantityPart> parts, Urim r, Func<string> nextCode, double reusableMin = 1000, string? fit = null)
    {
        var res = new List<Sheet>();
        var rows = Rows(plans, reusableMin);
        var sum = Totals(plans, parts, reusableMin);
        var notes = new List<string>
        {
            $"Shufrat e tregut {Num.F(r.StockLength / 1000)} m; gjatësitë e copave në m, të rrumbullakosura lart.",
            $"Firo: vetëm mbetjet më të shkurtra se {Num.F(reusableMin / 1000)} m; më të gjatat ripërdoren.",
            "Skemat dalin nga të gjitha elementet bashkë: copat e një shufre mund të shkojnë në elemente të ndryshme.",
            "Pozicioni \"K1-3\" = marka e elementit dhe numri në tabelën e tij të hekurit.",
        };
        if (parts.Any(q => q.Group is Quantities.Slabs or Quantities.Raft && q.Mark.EndsWith(" P")))
            notes.Add("Soletat: S +3.40 P = rrjeta e poshtme në kuotën +3.40, S = e sipërme; RAD = radieri.");
        if (parts.Any(q => q.Mark == "MB")) notes.Add("MB = muret e bazamentit (tabela e përbashkët).");
        notes.Add("Kunjat kundër shpimit (SH) porositen veçmas dhe nuk janë në këtë plan.");
        // rreshti 5.5 mm; pak më i ngushtë vetëm kur ashtu kursehet letër (jo një fletë e fundit me dy-tri skema)
        var pages = new[] { 5.5, 5.2, 4.9 }.Select(rh => Pages(rows, sum, rh, fit)).ToList();
        res.AddRange(pages.OrderBy(x => x.Sum(q => q.Format.W * q.Format.H)).First());
        for (int i = 0; i < res.Count; i++)
        {
            res[i].Code = nextCode();
            res[i].Notes.AddRange(notes);
            res[i].Title = "HEKURI I PROJEKTIT DHE PLANI I PRERJES" + (res.Count > 1 ? $" ({i + 1}/{res.Count})" : "");
            res[i].Key = $"PRERJA {i + 1}";
        }
        var bad = plans.SelectMany(p => p.TooLong).ToList();
        if (bad.Count > 0) res[0].Warnings.Add($"{bad.Sum(b => b.Qty)} copa më të gjata se shufra 12 m ({string.Join("; ", bad.Take(3).Select(b => $"{Marks(b.Label, 60)} L={b.Length / 1000:0.00}"))}): ndaji me mbivendosje.");
        return res;
    }

    /// <summary>Ndarja e rreshtave në fletë me lartësi rreshti <paramref name="rh"/>.</summary>
    static List<Sheet> Pages(List<Row> rows, Drawing sum, double rh, string? fit)
    {
        var res = new List<Sheet>();
        int at = 0, page = 0;
        // sa rreshta nxë një kolonë me lartësi h (titulli dhe koka e tabelës jashtë)
        int Cap(double h) => (int)Math.Floor((h - TitleH - Hh) / rh + 1e-6);
        while (at < rows.Count || page == 0)
        {
            Sheet? sh = null;
            int took = 0;
            // formati i zgjedhur te "Optimizo fletët"; fleta e parë në A2 vetëm kur tabela e sasive nuk nxë në A3
            var fs = fit is null || page == 0 && fit == "A3" && (sum.Extents.W > Formats.A3.Area.W || sum.Extents.H > Formats.A3.Area.H - 60) ? new[] { Formats.A3, Formats.A2H } : new[] { SheetFit.Of(fit, false) };
            foreach (var f in fs)
            {
                var a = f.Area;
                var c = new Drawing();
                double top = a.MaxY;
                if (page == 0)
                {
                    var e = sum.Extents;
                    if (e.W > a.W || e.H > a.H * 0.6) { if (f != fs[^1]) continue; }
                    c.Add(sum, new P2(a.MinX - e.MinX, a.MaxY - e.MaxY));
                    top -= e.H + Gap;
                }
                int cols = Math.Max(1, (int)Math.Floor((a.W + Gap) / (W0.Sum() + MinMarks + Gap)));
                double cw = (a.W - (cols - 1) * Gap) / cols;
                int cap = Math.Max(1, Cap(top - a.MinY));
                int k = at, left = rows.Count - at;
                // e gjitha nxë: kolonat e barabarta; përndryshe të mbushura
                int per = left <= cap * cols ? Math.Max(1, (left + cols - 1) / cols) : cap;
                for (int i = 0; i < cols && k < rows.Count; i++)
                {
                    int n = Math.Min(per, rows.Count - k);
                    // koka e Ø-së nuk mbetet e vetme në fund të kolonës
                    if (n > 1 && k + n < rows.Count && rows[k + n - 1].Head) n--;
                    var t = Table(rows, k, n, at == 0 && i == 0 && page == 0, cw, rh);
                    c.Add(t, new P2(a.MinX + i * (cw + Gap) - t.Extents.MinX, top - t.Extents.MaxY));
                    k += n;
                }
                bool all = k >= rows.Count;
                if (!all && f != fs[^1]) continue;
                took = k - at;
                sh = new Sheet { Format = f, Content = c, Scales = "—" };
                break;
            }
            at += Math.Max(1, took);
            page++;
            res.Add(sh!);
        }
        return res;
    }

    static List<Row> Rows(IReadOnlyList<CutPlan> plans, double min)
    {
        var rows = new List<Row>();
        foreach (var p in plans)
        {
            string head = p.Bars > 0 ? $"{p.Bars} shufra {Num.F(p.Stock / 1000)} m · {p.BoughtKg:0} kg · firo {p.ScrapPct(min):0.0}% · mbetje ≥ {Num.F(min / 1000)} m: {p.ReusableM(min):0} m" : "";
            if (p.Coil.Count > 0) head += (head.Length > 0 ? " · " : "") + $"spirale nga rrotulla {p.CoilM:0.0} m, {p.CoilKg:0} kg ({Marks(string.Join(", ", p.Coil.Select(c => c.Label)), 60)})";
            rows.Add(new Row("Ø" + Num.F(p.Dia), head, "", "", null, p.Stock, true));
            foreach (var t in p.Patterns.OrderByDescending(x => x.Reps).ThenBy(x => p.Stock - x.Used))
                rows.Add(new Row($"{t.Reps}×", t.Text, $"{(p.Stock - t.Used) / 1000:0.00}", string.Join(", ", t.Parts.Select(x => x.Piece.Label)), t, p.Stock));
            foreach (var b in p.TooLong)
                rows.Add(new Row($"{b.Qty}×", $"L = {b.Length / 1000:0.00} m > {Num.F(p.Stock / 1000)} m: ndaje me mbivendosje", "", b.Label, null, p.Stock, false, true));
        }
        return rows;
    }

    static Drawing Table(List<Row> rows, int skip, int take, bool first, double wAll, double Rh)
    {
        var d = new Drawing("prerja");
        var W = W0.Append(wAll - W0.Sum()).ToArray();
        double h = Hh + Rh * take;
        d.T(new P2(0, 3), 3.0, first ? "PLANI I PRERJES (SHUFRA 12 m)" : "PLANI I PRERJES (vazhdim)", Layers.Title, HA.Left, VA.Bottom, 0, true);
        d.Rect(new P2(0, -h), new P2(wAll, 0), Layers.Table);
        var x = new double[W.Length + 1];
        for (int i = 0; i < W.Length; i++) x[i + 1] = x[i] + W[i];
        var heads = new[] { "Herë", "Skema e prerjes (m)", "Mbetja (m)", "Shufra 12 m", "Pozicionet" };
        for (int i = 0; i < W.Length; i++) d.T(new P2((x[i] + x[i + 1]) / 2, -Hh / 2), 1.8, heads[i], Layers.Text, HA.Center, VA.Middle, 0, true);
        d.L(new P2(0, -Hh), new P2(wAll, -Hh), Layers.Table);
        // vijat e kolonave ndërpriten te kokat e Ø-ve
        double y = -Hh;
        for (int i = 1; i < W.Length; i++) d.L(new P2(x[i], 0), new P2(x[i], -Hh), Layers.Table);
        foreach (var r in rows.Skip(skip).Take(take))
        {
            double m = y - Rh / 2;
            if (r.Head)
            {
                d.Add(new Hatch(new List<P2> { new(0, y - Rh), new(wAll, y - Rh), new(wAll, y), new(0, y) }, Layers.ConcreteFill));
                d.T(new P2(W[0] / 2, m), 2.4, r.Times, Layers.Title, HA.Center, VA.Middle, 0, true);
                d.T(new P2(x[1] + 1.2, m), Fit(r.Text, wAll - x[1] - 2.4, true), r.Text, Layers.Text, HA.Left, VA.Middle, 0, true);
            }
            else
            {
                for (int i = 1; i < W.Length; i++) if (!r.Bad || i is 1 or 4) d.L(new P2(x[i], y), new P2(x[i], y - Rh), Layers.Table);
                d.T(new P2(W[0] / 2, m), TH, r.Times, Layers.Text, HA.Center, VA.Middle);
                string layer = r.Bad ? Layers.Title : Layers.Text;
                double tw = (r.Bad ? x[4] : x[2]) - x[1] - 2.4;
                string tx = r.Text; double th = Fit(tx, tw, false);
                d.T(new P2(x[1] + 1.2, m), th, Cut(tx, tw, th), layer, HA.Left, VA.Middle);
                if (!r.Bad) d.T(new P2((x[2] + x[3]) / 2, m), TH, r.Rest, Layers.Text, HA.Center, VA.Middle);
                d.T(new P2(x[4] + 1.2, m), TH, Marks(r.Marks, W[4] - 2.4), Layers.Text, HA.Left, VA.Middle);
                // skica e shufrës 12 m: copat me hekur të kuq, mbetja gri, vija ndarëse te çdo prerje
                if (r.P is { } t)
                {
                    double x0 = x[3] + 2, bw = W[3] - 4, k = bw / r.Stock, q = x0;
                    foreach (var (piece, n) in t.Parts)
                        for (int i = 0; i < n; i++)
                        {
                            double l = piece.Length * k;
                            d.L(new P2(q, m), new P2(q + l, m), Layers.Bar);
                            d.L(new P2(q + l, m - 1.2), new P2(q + l, m + 1.2), Layers.Text);
                            q += l;
                        }
                    if (q < x0 + bw - 0.2) d.L(new P2(q, m), new P2(x0 + bw, m), Layers.Hidden);
                }
            }
            y -= Rh;
            d.L(new P2(0, y), new P2(wAll, y), Layers.Thin);
        }
        return d;
    }

    /// <summary>Tabela e sasive: Ø × grupet e elementeve (kg), gjatësia, shufrat 12 m që blihen, firo.</summary>
    static Drawing Totals(IReadOnlyList<CutPlan> plans, IReadOnlyList<QuantityPart> parts, double min)
    {
        var groups = Quantities.Order.Where(g => parts.Any(q => q.Group == g)).ToList();
        double Kg(string? g, double? dia) => parts.Where(q => g is null || q.Group == g).SelectMany(q => q.Sched.Rows).Where(x => dia is null || Math.Abs(x.Dia - dia.Value) < 0.01).Sum(x => x.Weight);
        static string N(double v) => v < 0.5 ? "–" : v.ToString("#,0", Sep);
        var head = new List<string> { "Ø (mm)" };
        head.AddRange(groups.Select(g => $"{g} (kg)"));
        head.AddRange(new[] { "Gjithsej (kg)", "Gjatësia (m)", "Shufra 12 m", "Blerja (kg)", "Mbetje ≥ 1 m (kg)", "Firo (%)" });
        var w = new List<double> { 16 };
        w.AddRange(groups.Select(g => Math.Max(21, TextMetrics.Width($"{g} (kg)", 1.8, true) + 3)));
        w.AddRange(new[] { 25.0, 23, 21, 23, 29, 17 });
        var rows = new List<string[]>();
        foreach (var p in plans.OrderBy(p => p.Dia))
        {
            var c = new List<string> { "Ø" + Num.F(p.Dia) };
            c.AddRange(groups.Select(g => N(Kg(g, p.Dia))));
            double kg = Kg(null, p.Dia);
            c.AddRange(new[] { N(kg), N(kg / Urim.KgPerM(p.Dia)), p.Bars > 0 ? p.Bars.ToString("#,0", Sep) : "–", N(p.BoughtKg + p.CoilKg), N(p.ReusableM(min) * Urim.KgPerM(p.Dia)), p.Bars > 0 ? p.ScrapPct(min).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "–" });
            rows.Add(c.ToArray());
        }
        double buy = plans.Sum(p => p.BoughtKg), scrap = plans.Sum(p => p.ScrapM(min) * Urim.KgPerM(p.Dia));
        var tot = new List<string> { "TOTALI" };
        tot.AddRange(groups.Select(g => N(Kg(g, null))));
        tot.AddRange(new[] { N(Kg(null, null)), "", plans.Sum(p => p.Bars).ToString("#,0", Sep), N(buy + plans.Sum(p => p.CoilKg)), N(plans.Sum(p => p.ReusableM(min) * Urim.KgPerM(p.Dia))), (buy > 0 ? 100 * scrap / buy : 0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) });
        var d = Blocks.Table("HEKURI I PROJEKTIT", head.ToArray(), w.ToArray(), rows, tot.ToArray(), 6);
        d.Name = "sasite";
        return d;
    }

    /// <summary>Mijëshet me hapësirë: 12 450.</summary>
    static readonly System.Globalization.NumberFormatInfo Sep = new() { NumberGroupSeparator = " ", NumberDecimalSeparator = "." };

    static double Fit(string s, double w, bool bold)
    {
        double h = TH;
        while (h > 1.5 && TextMetrics.Width(s, h, bold) > w) h -= 0.1;
        return h;
    }

    static string Cut(string s, double w, double h)
    {
        if (TextMetrics.Width(s, h) <= w) return s;
        int n = s.Length;
        while (n > 1 && TextMetrics.Width(s[..n] + "…", h) > w) n--;
        return s[..n].TrimEnd(' ', '+', ',') + "…";
    }

    /// <summary>
    /// "K1-1, K1-4, K2-3" → "K1-1,4; K2-3": numrat sipas markës; kur nuk nxë në <paramref name="w"/> mm, "… +n" për markat që
    /// mbeten jashtë.
    /// </summary>
    internal static string Marks(string labels, double w)
    {
        var by = labels.Split(", ", StringSplitOptions.RemoveEmptyEntries).Distinct()
            .Select(l => { int i = l.LastIndexOf('-'); return i > 0 ? (M: l[..i], Nr: l[(i + 1)..]) : (M: l, Nr: ""); })
            .GroupBy(x => x.M).OrderBy(g => g.Key, NaturalComparer.Instance)
            .Select(g => g.Key + (g.Any(x => x.Nr.Length > 0) ? "-" + string.Join(",", g.Select(x => x.Nr).Where(n => n.Length > 0).OrderBy(n => n, NaturalComparer.Instance)) : "")).ToList();
        string all = string.Join("; ", by);
        if (TextMetrics.Width(all, TH) <= w) return all;
        string s = "";
        for (int i = 0; i < by.Count; i++)
        {
            string next = s.Length == 0 ? by[i] : s + "; " + by[i];
            if (TextMetrics.Width($"{next}; … +{by.Count - i - 1}", TH) > w) return s.Length == 0 ? Cut(by[i], w, TH) : $"{s}; … +{by.Count - i}";
            s = next;
        }
        return s;
    }
}
