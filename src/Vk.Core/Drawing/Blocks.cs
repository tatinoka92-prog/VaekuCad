using Vk.Core.Analysis;
using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Drawing;

/// <summary>Blloqe të përbashkëta: tabelat e hekurit, shënimet, plani i vendndodhjes.</summary>
public static class Blocks
{
    const double TH = 2.0;   // lartësia e tekstit në tabela

    /// <summary>Lartësia e rreshtit: shufra e përkulur në plan kërkon vend për formën e saj.</summary>
    public static double RowH(BarRow r, double rowH = 9.5) => r.Shape == Rules.SlabSet.Flat ? 2 * rowH : rowH;

    /// <summary>TABELA E HEKURIT: Nr | Skica | Ø | L | n/el | El. | Gjithsej | L tot.</summary>
    /// <summary>Tabela e hekurit; me skip/take vizatohet vetëm një pjesë e rreshtave (tabela e ndarë në dy kolona).</summary>
    /// <summary>Me <paramref name="codes"/> shtohet kolona "Kodi" (kodi i formës BS 8666) pas skicës.</summary>
    public static Drawing BarTable(BarSchedule s, string title, string elementWord = "kol.", int skip = 0, int take = int.MaxValue, bool codes = false, double rowH = 9.5)
    {
        var d = new Drawing("tabela");
        var rows = s.Rows.Skip(skip).Take(take).ToList();
        double[] w = codes ? new double[] { 7, 36, 8, 8, 11, 10, 9, 11, 13 } : new double[] { 7, 36, 8, 11, 10, 9, 11, 13 };
        string[] head = codes
            ? new[] { "Nr", "Skica (cm)", "Kodi", "Ø", "L (cm)", "n/" + elementWord, "Elem.", "Gjithsej", "L tot (m)" }
            : new[] { "Nr", "Skica (cm)", "Ø", "L (cm)", "n/" + elementWord, "Elem.", "Gjithsej", "L tot (m)" };
        double W = w.Sum(), hh = 8, tall = rows.Sum(r => RowH(r, rowH));
        double y = 0;
        d.T(new P2(0, y + 3), 3.0, title, Layers.Title, HA.Left, VA.Bottom, 0, true);
        // koka
        d.Rect(new P2(0, y - hh), new P2(W, y), Layers.Table);
        double x = 0;
        for (int i = 0; i < w.Length; i++)
        {
            // titulli i kolonës zvogëlohet kur nuk nxë (p.sh. "n/rampë")
            d.T(new P2(x + w[i] / 2, y - hh / 2), Math.Min(1.8, 1.8 * (w[i] - 1) / Math.Max(1, TextMetrics.Width(head[i], 1.8, true))), head[i], Layers.Text, HA.Center, VA.Middle, 0, true);
            x += w[i];
            if (i < w.Length - 1) d.L(new P2(x, y), new P2(x, y - hh - tall), Layers.Table);
        }
        y -= hh;
        foreach (var r in rows)
        {
            double rh = RowH(r, rowH), ym = y - rh / 2;
            d.L(new P2(0, y - rh), new P2(W, y - rh), Layers.Thin);
            x = 0;
            d.Bubble(new P2(x + w[0] / 2, ym), r.Nr, 2.0, Layers.Bar);
            x += w[0];
            DrawSketch(d, r, new Box(x + 2, y - rh + 1.6, x + w[1] - 2, y - 2.6));
            x += w[1];
            var cl = new List<string>();
            if (codes) cl.Add(r.Code.Length > 0 ? r.Code : "99");
            cl.AddRange(new[]
            {
                "Ø" + Num.F(r.Dia), r.Range.Length > 0 ? r.Range : Num.Cm(r.LengthMm), r.PerElement.ToString(), r.Elements.ToString(),
                r.Total.ToString(), Num.F(r.TotalM, "0.00"),
            });
            var cells = cl.ToArray();
            for (int i = 0; i < cells.Length; i++)
            {
                d.T(new P2(x + w[i + 2] / 2, ym), Math.Min(TH, TH * (w[i + 2] - 0.8) / Math.Max(1, TextMetrics.Width(cells[i], TH))), cells[i], Layers.Text, HA.Center, VA.Middle);
                x += w[i + 2];
            }
            y -= rh;
        }
        d.Rect(new P2(0, y), new P2(W, -hh), Layers.Table);
        return d;
    }

    /// <summary>
    /// Stafa në tabelë drejtohet me brinjën më të gjatë horizontale poshtë (stafat e krahut të pjerrët
    /// dhe lidhëset e rrotulluara dalin si në skicat e zakonshme).
    /// </summary>
    static List<P2> Upright(IReadOnlyList<P2> sk)
    {
        var pts = sk.ToList();
        if (pts.Count > 2 && (pts[0] - pts[^1]).Len < 1) pts.RemoveAt(pts.Count - 1);
        if (pts.Count < 3 || pts.Count > 8) return pts;
        int n = pts.Count, li = Enumerable.Range(0, n).OrderByDescending(i => (pts[(i + 1) % n] - pts[i]).Len).First();
        var e = pts[(li + 1) % n] - pts[li];
        double ang = Math.Atan2(e.Y, e.X);
        // brinjët horizontale/vertikale mbeten si janë (drejtkëndëshat e zakonshëm nuk rrotullohen)
        double rem = Math.Abs(Math.IEEERemainder(ang, Math.PI / 2));
        if (rem < 0.01) return pts;
        var rot = pts.Select(p => p.Rot(-ang)).ToList();
        if (Geo.Centroid(rot).Y < rot[li].Y) rot = rot.Select(p => p * -1).ToList();
        return rot;
    }

    /// <summary>Skicë e shufrës brenda qelizës (pa shkallë), me gjatësitë e segmenteve në cm.</summary>
    public static void DrawSketch(Drawing d, BarRow r, Box cell)
    {
        var sk = r.Sketch;
        if (sk.Count < 2) return;
        int n0 = d.Items.Count;
        bool stirrup = r.Role == BarRole.Stirrup;
        List<P2> pts;
        if (r.Shape == "lak") { DrawLoop(d, r, cell); return; }
        if (r.Shape == Rules.SlabSet.Flat) { DrawFlat(d, r, cell); return; }
        if (r.Shape == "C" && sk.Count == 2)
        {
            // stafa e hapur C: krahu horizontal me grepat 135° në të dy skajet, përmasa jashtë–jashtë sipër
            double L = (sk[1] - sk[0]).Len, w = Math.Min(cell.W * 0.45, 20), y0 = cell.MaxY - 2.4;
            var a0 = new P2(cell.MinX + 1 + w, y0); var b0 = new P2(cell.MinX + 1, y0);
            d.Add(new PLine(Rules.Hoop.TiePath(a0, b0, 0.6, 2.0), false, Layers.Bar));
            d.T(new P2((a0.X + b0.X) / 2, y0 + 0.5), 1.5, Num.Cm5(L + r.Dia), Layers.Text, HA.Center, VA.Bottom);
            d.T(new P2(cell.MaxX, cell.MinY), 1.5, "stafë C", Layers.Text, HA.Right, VA.Bottom);
            return;
        }
        if (stirrup)
        {
            var src = Upright(sk);
            var b = Box.Empty; foreach (var p in src) b.Add(p);
            // poligoni (trapezi) ka kuota në të katër anët dhe "kënde …" djathtas: pak më i ngushtë
            double share = src.Count is > 4 and <= 8 || (src.Count == 4 && !Geo.IsOrtho(src, 1)) ? 0.38 : 0.45;
            double k = Math.Min(cell.W * share / Math.Max(b.W, 1), cell.H / Math.Max(b.H, 1));
            var c0 = new P2(cell.MinX + 1, cell.MinY);
            pts = src.Select(p => c0 + (p - b.Min) * k).ToList();
            d.Add(new PLine(pts, true, Layers.Bar));
            var bb = Box.Empty; foreach (var p in pts) bb.Add(p);
            var cen = Geo.Centroid(pts);
            int n = pts.Count;
            if (r.Shape == "rreth")
            {
                d.T(new P2(bb.Center.X, bb.MaxY + 0.4), 1.5, "Ø" + Num.Cm5(b.W + r.Dia), Layers.Text, HA.Center, VA.Bottom);
                d.T(new P2(cell.MaxX, cell.MinY), 1.5, "unazë e salduar", Layers.Text, HA.Right, VA.Bottom);
                return;
            }
            if (r.Shape == "spirale")
            {
                // spiralja: pa grepa; Ø e jashtme dhe emri
                d.T(new P2(bb.Center.X, bb.MaxY + 0.4), 1.5, "Ø" + Num.Cm5(b.W + r.Dia), Layers.Text, HA.Center, VA.Bottom);
                d.T(new P2(cell.MaxX, cell.MinY), 1.5, "spirale (rrotull)", Layers.Text, HA.Right, VA.Bottom);
                return;
            }
            double Corner(int i)
            {
                var u = (pts[(i - 1 + n) % n] - pts[i]).Unit; var v = (pts[(i + 1) % n] - pts[i]).Unit;
                return Math.Acos(Math.Clamp(u.Dot(v), -1, 1)) * 180 / Math.PI;
            }
            bool rect = n == 4 && Enumerable.Range(0, 4).All(i => Math.Abs(Corner(i) - 90) < 1);
            // grepat 135° në qoshen e sipërme-majtas (te një qoshe 90° kur ka)
            var right = Enumerable.Range(0, n).Where(i => Math.Abs(Corner(i) - 90) < 3).ToList();
            var cand = right.Count > 0 && n <= 8 ? right : Enumerable.Range(0, n).ToList();
            var q = pts[cand.OrderBy(i => (pts[i] - new P2(bb.MinX, bb.MaxY)).Len).First()];
            var into = (cen - q).Unit;
            d.L(q, q + into * 2.0, Layers.Bar);
            d.L(q + new P2(0.5, 0), q + new P2(0.5, 0) + into * 2.0, Layers.Bar);
            if (rect || n > 8)
            {
                double ow = b.W + r.Dia, oh = b.H + r.Dia;
                d.T(new P2(bb.Center.X, bb.MaxY + 0.4), 1.5, Num.Cm5(ow), Layers.Text, HA.Center, VA.Bottom);
                d.T(new P2(bb.MaxX + 0.6, bb.Center.Y), 1.5, Num.Cm5(oh), Layers.Text, HA.Left, VA.Middle);
            }
            else
            {
                // poligon (trapezi i L-së së pjerrët): çdo brinjë jashtë–jashtë
                double sg = Geo.Area(src) > 0 ? 1 : -1;
                var outer = Geo.Offset(src, -sg * r.Dia / 2.0);
                var pc = Geo.Centroid(pts);
                for (int i = 0; i < n; i++)
                {
                    var a = pts[i]; var e = pts[(i + 1) % n];
                    if ((e - a).Len < 1.0) continue;
                    var m = (a + e) / 2; var nn = (e - a).Unit.Perp; if (nn.Dot(m - pc) < 0) nn = nn * -1;
                    double lo = (outer[(i + 1) % n] - outer[i]).Len;
                    bool horiz = Math.Abs(nn.Y) > 0.7;
                    // këndi i ngushtë: masat e dy brinjëve përballë nuk bien mbi njëra-tjetrën – numri rrëshqet gjatë brinjës ose largohet pak
                    Text At(double al, double off) => new(m + (e - a) * al + nn * off, 1.3, Num.Cm5(lo), Layers.Text, horiz ? HA.Center : nn.X > 0 ? HA.Left : HA.Right, horiz ? (nn.Y > 0 ? VA.Bottom : VA.Top) : VA.Middle);
                    bool Clear(Text t) { var tb = Box.Empty; t.Extend(ref tb); return !d.Items.Skip(n0).OfType<Text>().Any(o => { var ob = Box.Empty; o.Extend(ref ob); return ob.Overlaps(tb, 0.1); }); }
                    var cands = new[] { 0.5, 1.5, 2.5 }.SelectMany(off => new[] { 0, 0.2, -0.2, 0.4, -0.4 }.Select(al => At(al, off))).ToList();
                    d.Add(cands.FirstOrDefault(Clear) ?? cands[0]);
                }
            }
            // këndet që s'janë 90° (L e pjerrët) shkruhen pranë emrit, se qeliza është e vogël për harqe
            var odd = n <= 8 ? Enumerable.Range(0, n).Select(Corner).Where(a => Math.Abs(a - 90) >= 2).Select(a => Math.Round(a)).Distinct().OrderBy(a => a).ToList() : new();
            CellNote(d, cell, "stafë e mbyllur", 1.5, n0, up: odd.Count == 0);
            if (odd.Count > 0)
            {
                string list = string.Join("/", odd.Select(a => $"{a:0}°")); var texts = d.Items.Skip(n0).OfType<Text>().Select(x => { var b = Box.Empty; x.Extend(ref b); return b; }).ToList();
                // shumë kënde që nuk nxënë pranë skicës lexohen në prerje
                var notes = new[] { "kënde " + list, list, "kënde: prerja" }.SelectMany(q => new[] { new Text(new P2(cell.MaxX, cell.MinY + 2.3), 1.5, q, Layers.Text, HA.Right, VA.Bottom), new Text(new P2(cell.MaxX, cell.MaxY), 1.5, q, Layers.Text, HA.Right, VA.Top) }).ToList();
                d.Add(notes.FirstOrDefault(x => { var b = Box.Empty; x.Extend(ref b); return !texts.Any(o => o.Overlaps(b, 0.1)); }) ?? notes[0]);
            }
            return;
        }
        // profili (w, z): z → x (horizontal), w → y skematik
        double zmin = sk.Min(p => p.Y), zmax = sk.Max(p => p.Y);
        double wmax = Math.Max(1, sk.Max(p => Math.Abs(p.X)));
        // 1 mm hapësirë në të dy anët, që etiketat e këmbëve të mos dalin nga qeliza
        double kx = (cell.W - 2.0) / Math.Max(zmax - zmin, 1);
        // pjesa kryesore më poshtë kur këmbët shkojnë lart, më lart kur shkojnë poshtë (trarët: poshtë ⌴, sipër ⌐¬)
        bool legUp = sk.Any(p => p.X > 1), legDn = sk.Any(p => p.X < -1);
        // (me shënim poshtë djathtas, p.sh. "ankera", vija mbetet sipër shënimit)
        double ymid = cell.MinY + cell.H * (legUp && !legDn ? (r.Note.Length > 0 ? 0.45 : 0.3) : legDn && !legUp ? 0.62 : 0.45);
        P2 Map(P2 p)
        {
            double a = Math.Abs(p.X);
            double yy = a < 1 ? 0 : Math.Sign(p.X) * Math.Max(1.0, a / wmax * cell.H * 0.5);
            return new P2(cell.MinX + 1.0 + (p.Y - zmin) * kx, ymid + yy);
        }
        // këmbët/kthimet horizontale (z e njëjtë) vizatohen vertikalisht në skicë
        pts = sk.Select(Map).ToList();
        // horizontalja me shumë thyerje (dyer, kolona): brinjët e shkurtra zgjerohen aq sa të lexohet masa e secilës (skica është pa shkallë)
        int bends = Enumerable.Range(2, Math.Max(0, sk.Count - 3)).Count(i => Math.Abs((sk[i] - sk[i - 1]).X) > 1 && Math.Abs((sk[i] - sk[i - 1]).Y) > 1);
        double dir = Math.Sign(sk[^1].Y - sk[0].Y);
        if (bends >= 3 && Enumerable.Range(1, sk.Count - 1).All(i => (sk[i].Y - sk[i - 1].Y) * dir > 0))
        {
            double W = cell.W - 2; int n = sk.Count - 1;
            var min = Enumerable.Range(1, n).Select(i => Math.Abs((sk[i] - sk[i - 1]).X) > 1 ? 1.2 : (sk[i] - sk[i - 1]).Len < 100 ? 1.6 : TextMetrics.Width(Num.Cm5((sk[i] - sk[i - 1]).Len), 1.5) + 0.3).ToList();
            // brinja mes dy thyerjeve: aq e gjatë sa masat e tyre poshtë të mos ngjiten
            bool Bend(int i) => i >= 1 && i <= n && Math.Abs((sk[i] - sk[i - 1]).X) > 1;
            for (int i = 2; i < n; i++) if (!Bend(i) && Bend(i - 1) && Bend(i + 1)) min[i - 1] = Math.Max(min[i - 1], new[] { i - 1, i + 1 }.Average(j => TextMetrics.Width(Num.Cm5((sk[j] - sk[j - 1]).Len), 1.5)) + 0.5 - 1.2);
            if (min.Sum() > W) { double q = W / min.Sum(); min = min.Select(m => m * q).ToList(); }
            var w = Enumerable.Range(1, n).Select(i => Math.Abs(sk[i].Y - sk[i - 1].Y) * kx).ToList();
            for (int k = 0; k < n; k++)
            {
                // ajo që mungon merret nga brinjët e gjata, në përpjesëtim
                double free = Enumerable.Range(0, n).Where(i => w[i] > min[i]).Sum(i => w[i] - min[i]), miss = Enumerable.Range(0, n).Where(i => w[i] < min[i]).Sum(i => min[i] - w[i]);
                if (miss < 1e-6 || free < 1e-6) break;
                double f = Math.Min(1, miss / free); for (int i = 0; i < n; i++) w[i] = w[i] > min[i] ? w[i] - (w[i] - min[i]) * f : min[i];
            }
            double x = pts[0].X; for (int i = 1; i <= n; i++) { x += dir * w[i - 1]; pts[i] = new P2(x, pts[i].Y); }
        }
        // dy a më shumë thyerje: masat e tyre dalin poshtë vijës dhe të brinjëve sipër saj, të gjitha brenda qelizës
        if (Enumerable.Range(2, Math.Max(0, sk.Count - 3)).Count(i => Math.Abs((sk[i] - sk[i - 1]).X) > 1 && Math.Abs((sk[i] - sk[i - 1]).Y) > 1) >= 2 && r.Shape != "hark")
        {
            double lo = pts.Min(q => q.Y), hi = pts.Max(q => q.Y), lo1 = Math.Max(lo, cell.MinY + 2.0), hi1 = Math.Min(hi, cell.MaxY - 2.0);
            if (hi1 - lo1 < 1.2) { lo1 = cell.Center.Y - 0.6; hi1 = lo1 + 1.2; }
            if (hi - lo > 1e-6) pts = pts.Select(q => new P2(q.X, lo1 + (q.Y - lo) * (hi1 - lo1) / (hi - lo))).ToList();
        }
        d.Add(new PLine(pts, false, Layers.Bar));
        if (r.Shape == "hark" && sk.Count > 8)
        {
            // harku i vërtetë: pa brinjë; rrezet dhe gjatësitë te shënimi
            d.Items.RemoveAt(d.Items.Count - 1);
            d.Add(new PLine(sk.Select(p => new P2(cell.MinX + 3 + (p.Y - zmin) * (cell.W - 6) / Math.Max(zmax - zmin, 1), cell.MinY + cell.H * (0.5 + 0.5 * p.X / wmax))).ToList(), false, Layers.Bar));
            d.T(new P2(cell.Center.X, cell.MinY + cell.H * 0.82), 1.4, r.Lengths is { Count: > 1 } ls ? $"{Num.Cm(ls.Min())}…{Num.Cm(ls.Max())}" : Num.Cm(r.LengthMm), Layers.Text, HA.Center, VA.Top);
            if (r.Note.Length > 0) CellNote(d, cell, r.Note, 1.3, n0);
            return;
        }
        // brinjët në 5 mm; diferenca nga L (shumëfish i 5 cm) shkon te brinja më e gjatë, që shuma të jetë L
        var seg = Enumerable.Range(1, sk.Count - 1).Select(i => Num.Round((sk[i] - sk[i - 1]).Len, 5)).ToList();
        if (seg.Count > 0)
        {
            int li = seg.IndexOf(seg.Max());
            double diff = r.LengthMm - seg.Sum();
            if (Math.Abs(diff) <= 75) seg[li] += diff;              // L lart në 5 cm (≤ 50) + rrumbullakimi i brinjëve
            // copat e shkurtra pa etiketë (p.sh. kolona e pjerrët: deri te kthimi në soletë) shtohen te brinja fqinje
            // me pothuajse të njëjtin drejtim, që shuma e etiketave të mbetet L
            for (int j = 0; j < seg.Count; j++)
            {
                if (seg[j] >= 100 || seg[j] <= 0) continue;
                var vj = sk[j + 1] - sk[j];
                if (vj.Len < 1e-6) continue;
                int best = -1; double bc = Math.Cos(20 * Math.PI / 180);
                foreach (var nb in new[] { j - 1, j + 1 })
                {
                    if (nb < 0 || nb >= seg.Count || seg[nb] < 100) continue;
                    var vn = sk[nb + 1] - sk[nb];
                    double c = vj.Dot(vn) / (vj.Len * vn.Len);
                    if (c > bc) { bc = c; best = nb; }
                }
                if (best >= 0) { seg[best] += seg[j]; seg[j] = 0; }
            }
        }
        // horizontalet e mureve (Objekti D) thyhen në të dy skajet: etiketat e thyerjeve poshtë, të skajeve sipër
        int longest = r.Range.Length > 0 && seg.Count > 0 ? seg.IndexOf(seg.Max()) : -1;   // brinja që ndryshon nga shufra në shufër: "var"
        string Side(int i) => i - 1 == longest ? "var" : Num.Cm5(seg[i - 1]);
        int nCrank = Enumerable.Range(2, Math.Max(0, sk.Count - 3)).Count(i => Math.Abs((sk[i] - sk[i - 1]).X) > 1 && Math.Abs((sk[i] - sk[i - 1]).Y) > 1);
        // etiketa e kthesës mbi brinjën fqinje më të gjatë do binte mbi masën e asaj brinje
        bool Tight(int i)
        {
            bool right = (sk[i + 1] - sk[i]).Len > (sk[i - 1] - sk[i - 2]).Len; int j = right ? i + 1 : i - 1; double mid = (pts[j].X + pts[j - 1].X) / 2, half = TextMetrics.Width(Side(j), 1.5) / 2 + 0.3, w = TextMetrics.Width(Num.Cm5(seg[i - 1]), 1.5);
            return right ? Math.Max(pts[i].X, pts[i - 1].X) + 0.4 + w > mid - half : Math.Min(pts[i].X, pts[i - 1].X) - 0.4 - w < mid + half;
        }
        for (int i = 1; i < sk.Count; i++)
        {
            double l = seg[i - 1];
            if (l < 100) continue;                                   // kthesa: pa etiketë
            var m = (pts[i] + pts[i - 1]) / 2;
            bool horiz = Math.Abs(pts[i].Y - pts[i - 1].Y) < 0.3;
            // kthesa e brendshme (e pjerrët në realitet, jo këmbë/kthim): etiketa majtas saj, mbi brinjën kryesore
            var rv = sk[i] - sk[i - 1];
            bool crank = i > 1 && i < sk.Count - 1 && Math.Abs(rv.X) > 1 && Math.Abs(rv.Y) > 1;
            if (horiz && !crank) d.T(m + new P2(0, 0.5), 1.5, Side(i), Layers.Text, HA.Center, VA.Bottom);
            else if (crank && nCrank >= 2)
                d.T(new P2(m.X, Math.Min(pts[i].Y, pts[i - 1].Y) - 0.4), 1.5, Num.Cm5(l), Layers.Text, HA.Center, VA.Top);
            else if (crank && Tight(i) && Math.Abs(pts[i].X - pts[i - 1].X) > TextMetrics.Width(Num.Cm5(l), 1.5) + 1 && Math.Abs(pts[i].X - pts[i - 1].X) > 1.2 * Math.Abs(pts[i].Y - pts[i - 1].Y))
            {
                // kthesa e gjatë pranë një brinje të shkurtër (hekuri i shkallës që ngjitet nga pllaka te krahu): mbi brinjën fqinje s'ka vend për dy masa, prandaj rri mbi vetë kthesën
                double sl = Math.Abs((pts[i].Y - pts[i - 1].Y) / (pts[i].X - pts[i - 1].X)); string t = Num.Cm5(l);
                d.T(m + new P2(0, 0.5 + sl * t.Length * 0.55), 1.5, t, Layers.Text, HA.Center, VA.Bottom);
            }
            else if (crank && (sk[i + 1] - sk[i]).Len > (sk[i - 1] - sk[i - 2]).Len)
            {
                // thyerja pranë skajit të majtë: etiketa djathtas saj, mbi pjesën kryesore
                double hi = Math.Max(pts[i].Y, pts[i + 1].Y);
                d.T(new P2(Math.Max(pts[i].X, pts[i - 1].X) + 0.4, hi + 0.5), 1.5, Num.Cm5(l), Layers.Text, HA.Left, VA.Bottom);
            }
            else if (crank)
            {
                var lw = pts[i].Y < pts[i - 1].Y ? pts[i] : pts[i - 1];
                d.T(new P2(Math.Min(pts[i].X, pts[i - 1].X) - 0.4, lw.Y + 0.5), 1.5, Num.Cm5(l), Layers.Text, HA.Right, VA.Bottom);
            }
            else if (Math.Abs(pts[i].X - pts[i - 1].X) > 1.2 * Math.Abs(pts[i].Y - pts[i - 1].Y))
            {
                // brinja skajore pak e pjerrët (p.sh. kalimi i rampës): etiketa mbi vijë, aq lart sa të mos e presë
                double sl = Math.Abs((pts[i].Y - pts[i - 1].Y) / (pts[i].X - pts[i - 1].X)); string t = Num.Cm5(l);
                d.T(m + new P2(0, 0.5 + sl * t.Length * 0.55), 1.5, t, Layers.Text, HA.Center, VA.Bottom);
            }
            else
            {
                // këmba/kthimi: etiketa nga brenda qelizës (këmba djathtas → majtas saj), që të mos dalë te kolona Ø
                bool inner = m.X > cell.Center.X;
                d.T(m + new P2(inner ? -0.6 : 0.6, 0), 1.5, Num.Cm5(l), Layers.Text, inner ? HA.Right : HA.Left, VA.Middle);
            }
        }
        // dy thyerje fare pranë (brinja e shkurtër mes tyre): masat e tyre poshtë vijës largohen nga njëra-tjetra, sa të mos ngjiten
        if (nCrank >= 2)
        {
            var low = Enumerable.Range(n0, d.Items.Count - n0).Where(i => d.Items[i] is Text { Va: VA.Top, Ha: HA.Center, Layer: Layers.Text }).OrderBy(i => ((Text)d.Items[i]).At.X).ToList();
            for (int k = 0; k + 1 < low.Count; k++)
            {
                var a = (Text)d.Items[low[k]]; var b = (Text)d.Items[low[k + 1]]; double over = (a.Width + b.Width) / 2 + 0.5 - (b.At.X - a.At.X); if (over <= 0 || Math.Abs(a.At.Y - b.At.Y) > 1.5) continue;
                double room = k == 0 ? a.At.X - a.Width / 2 - cell.MinX : a.At.X - a.Width / 2 - ((Text)d.Items[low[k - 1]]).At.X - ((Text)d.Items[low[k - 1]]).Width / 2 - 0.5, left = Math.Clamp(over / 2, 0, Math.Max(0, room));
                d.Items[low[k]] = a with { At = a.At + new P2(-left, 0) }; d.Items[low[k + 1]] = b with { At = b.At + new P2(over - left, 0) };
            }
        }
        // thyerja pranë një skaji të shkurtër: masa e saj largohet nga ajo e skajit
        else if (nCrank == 1)
        {
            var ts = Enumerable.Range(n0, d.Items.Count - n0).Where(i => d.Items[i] is Text { Layer: Layers.Text }).ToList();
            foreach (int i in ts.Where(i => ((Text)d.Items[i]).Ha is HA.Left or HA.Right && ((Text)d.Items[i]).Va == VA.Bottom))
            {
                var t = (Text)d.Items[i]; var a = Box.Empty; t.Extend(ref a); double by = 0;
                foreach (int j in ts.Where(j => j != i)) { var b = Box.Empty; ((Text)d.Items[j]).Extend(ref b); if (!a.Overlaps(b, 0.1)) continue; by = t.Ha == HA.Right ? Math.Min(by, b.MinX - 0.4 - a.MaxX) : Math.Max(by, b.MaxX + 0.4 - a.MinX); }
                if (by != 0 && a.MinX + by >= cell.MinX && a.MaxX + by <= cell.MaxX) d.Items[i] = t with { At = t.At + new P2(by, 0) };
            }
        }
        if (r.NoteOnly.Length > 0) CellNote(d, cell, r.NoteOnly, 1.3, n0);
    }

    /// <summary>Shufra e përkulur në plan: forma e saj nga sipër, me masën e çdo brinje (cm) dhe këndet që nuk janë 90°.</summary>
    static void DrawFlat(Drawing d, BarRow r, Box cell)
    {
        int n0 = d.Items.Count; var src = r.Sketch.Select(p => new P2(p.Y, p.X)).ToList(); var b = Box.Empty; foreach (var p in src) b.Add(p); double k = Math.Min((cell.W - 9) / Math.Max(b.W, 1), (cell.H - 4.2) / Math.Max(b.H, 1)); var o = new P2(cell.Center.X - b.W * k / 2, cell.MinY + 2 + (cell.H - 4.2 - b.H * k) / 2);
        var pts = src.Select(p => o + (p - b.Min) * k).ToList(); d.Add(new PLine(pts, false, Layers.Bar)); var c = new P2(pts.Average(p => p.X), pts.Average(p => p.Y)); var seg = Enumerable.Range(1, src.Count - 1).Select(i => Num.Round((src[i] - src[i - 1]).Len, 5)).ToList(); int li = seg.IndexOf(seg.Max()); double diff = r.LengthMm - seg.Sum(); if (Math.Abs(diff) <= 75) seg[li] += diff;
        for (int i = 1; i < pts.Count; i++)
        {
            var m = (pts[i] + pts[i - 1]) / 2; var n = (pts[i] - pts[i - 1]).Len < 0.05 ? new P2(0, 1) : (pts[i] - pts[i - 1]).Unit.Perp; if (n.Dot(m - c) < -1e-6 || Math.Abs(n.Dot(m - c)) <= 1e-6 && n.Y < 0) n = n * -1; bool flat = Math.Abs(n.Y) > 0.7;
            d.T(m + n * 0.5, 1.4, Num.Cm5(seg[i - 1]), Layers.Text, flat ? HA.Center : n.X > 0 ? HA.Left : HA.Right, flat ? n.Y > 0 ? VA.Bottom : VA.Top : VA.Middle);
        }
        var odd = Enumerable.Range(1, Math.Max(0, src.Count - 2)).Select(i => { var u = (src[i - 1] - src[i]).Unit; var v = (src[i + 1] - src[i]).Unit; return Math.Round(Math.Acos(Math.Clamp(u.Dot(v), -1, 1)) * 180 / Math.PI); }).Where(a => Math.Abs(a - 90) >= 2).Distinct().OrderBy(a => a).ToList();
        CellNote(d, cell, odd.Count is 0 or > 3 ? "në plan" : "në plan, " + string.Join("/", odd.Select(a => $"{a:0}°")), 1.3, n0);
    }

    /// <summary>
    /// Shënimi i qelizës së skicës poshtë djathtas; kur aty është një masë e shufrës: poshtë në mes, poshtë majtas, sipër djathtas
    /// ose sipër majtas – vendi i parë ku nuk prek masat dhe vijën (elementet e vizatuara nga <paramref name="n0"/>).
    /// </summary>
    static void CellNote(Drawing d, Box cell, string s, double h, int n0, bool up = true)
    {
        var items = d.Items.Skip(n0).ToList();
        var texts = items.OfType<Text>().Select(t => { var b = Box.Empty; t.Extend(ref b); return b; }).ToList();
        var segs = items.OfType<PLine>().SelectMany(p => p.Pts.Zip(p.Pts.Skip(1).Concat(p.Closed ? p.Pts.Take(1) : Array.Empty<P2>()))).ToList();
        double Cost(HA ha, bool top)
        {
            double w = TextMetrics.Width(s, h);
            double x = ha switch { HA.Right => cell.MaxX - w, HA.Center => cell.Center.X - w / 2, _ => cell.MinX }, y = top ? cell.MaxY - h : cell.MinY;
            var b = new Box(x, y, x + w, y + h);
            double c = texts.Sum(t => Math.Max(0, Math.Min(t.MaxX, b.MaxX) - Math.Max(t.MinX, b.MinX) + 0.2) * Math.Max(0, Math.Min(t.MaxY, b.MaxY) - Math.Max(t.MinY, b.MinY) + 0.1));
            foreach (var (p, q) in segs) for (int i = 0; i <= 20; i++) { var z = p + (q - p) * (i / 20.0); if (z.X > b.MinX && z.X < b.MaxX && z.Y > b.MinY && z.Y < b.MaxY) { c += 0.5; break; } }
            return Math.Round(c, 2);
        }
        var places = new[] { (HA.Right, false), (HA.Center, false), (HA.Left, false), (HA.Right, true), (HA.Left, true) };
        var (a, t0) = places.Where(q => up || !q.Item2).MinBy(q => Cost(q.Item1, q.Item2));
        // shufra me shumë thyerje nuk lë vend për fjalën e plotë: shkurtimi "hor." te vendi i parë i lirë
        if (s.StartsWith("horizontale") && Cost(a, t0) > 0.05) { s = "hor." + s["horizontale".Length..]; (a, t0) = places.MinBy(q => Cost(q.Item1, q.Item2)); }
        // ende e ngushtë: te shufra me hark mjafton rrezja
        if (s.StartsWith("hor., hark R=") && Cost(a, t0) > 0.05) { s = s["hor., ".Length..]; (a, t0) = places.MinBy(q => Cost(q.Item1, q.Item2)); }
        d.T(new P2(a switch { HA.Right => cell.MaxX, HA.Center => cell.Center.X, _ => cell.MinX }, t0 ? cell.MaxY : cell.MinY), h, s, Layers.Text, a, t0 ? VA.Top : VA.Bottom);
    }

    /// <summary>
    /// Laku i konsolës në plan: U me krahët majtas dhe kthesën djathtas (skaji i konsolës); krahët dhe kthesa të
    /// kuotuar në 5 mm, krahët poshtë në shënim, që shuma të jetë L.
    /// </summary>
    static void DrawLoop(Drawing d, BarRow r, Box cell)
    {
        var sk = r.Sketch;
        if (sk.Count < 4) return;
        // drejtimi i krahëve: nga skaji i krahut te kthesa
        var leg = sk[1] - sk[0]; var cross = sk[2] - sk[1];
        double lleg = leg.Len, lcr = cross.Len;
        double down = 0;
        var m = System.Text.RegularExpressions.Regex.Match(r.Note, @"↓ ([0-9.]+)");
        if (m.Success) down = double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) * 10;
        // U sipër, shënimi i krahëve poshtë djathtas (si "stafë e mbyllur" te stafat)
        double w = cell.W * 0.62, y0 = cell.MinY + (r.Note.Length > 0 ? 2.0 : 0.3);
        double h = Math.Clamp(Math.Min(cell.MaxY - y0 - 0.2, w * lcr / Math.Max(lleg, 1)), 0.8, 1.6);
        var o = new P2(cell.MinX + 1.5, y0);
        var pts = new List<P2> { o + new P2(0, h), o + new P2(w, h), o + new P2(w, 0), o };
        d.Add(new PLine(pts, false, Layers.Bar));
        if (down > 0)
        {
            // krahët poshtë: shenja e shkurtër në skajet e krahëve (pamje nga lart)
            d.Add(new Circle(pts[0], 0.35, Layers.Bar, true));
            d.Add(new Circle(pts[3], 0.35, Layers.Bar, true));
        }
        // etiketat në 5 mm; diferenca nga L shkon te krahët
        double a = Num.Round(lleg, 5), c = Num.Round(lcr, 5), dn = Num.Round(down, 5);
        double diff = r.LengthMm - (2 * a + c + 2 * dn);
        if (Math.Abs(diff) <= 100) a += diff / 2;
        d.T(new P2(o.X + w / 2, o.Y + h + 0.4), 1.5, Num.Cm5(a), Layers.Text, HA.Center, VA.Bottom);
        d.T(new P2(o.X + w + 0.6, o.Y + h / 2), 1.5, Num.Cm5(c), Layers.Text, HA.Left, VA.Middle);
        if (r.Note.Length > 0) d.T(new P2(cell.MaxX, cell.MinY - 0.6), 1.3, r.Note, Layers.Text, HA.Right, VA.Bottom);
    }

    /// <summary>TABELA PËRMBLEDHËSE: Ø | L (m) | kg/m | Pesha (kg) + TOTALI.</summary>
    public static Drawing SummaryTable(BarSchedule s, string title = "TABELA PËRMBLEDHËSE")
    {
        var d = new Drawing("permbledhje");
        double[] w = { 12, 18, 14, 18 };
        string[] head = { "Ø (mm)", "L (m)", "kg/m", "Pesha (kg)" };
        double W = w.Sum(), rh = 6, y = 0;
        d.T(new P2(0, 3), 3.0, title, Layers.Title, HA.Left, VA.Bottom, 0, true);
        int rows = s.Summary.Count + 1;
        d.Rect(new P2(0, -rh * (rows + 1)), new P2(W, 0), Layers.Table);
        double x = 0;
        for (int i = 0; i < w.Length; i++)
        {
            d.T(new P2(x + w[i] / 2, y - rh / 2), 1.8, head[i], Layers.Text, HA.Center, VA.Middle, 0, true);
            x += w[i];
            if (i < w.Length - 1) d.L(new P2(x, 0), new P2(x, -rh * rows), Layers.Table);
        }
        y -= rh;
        foreach (var r in s.Summary)
        {
            d.L(new P2(0, y), new P2(W, y), Layers.Thin);
            string[] c = { "Ø" + Num.F(r.Dia), Num.F(r.TotalM, "0.00"), Num.F(r.KgPerM, "0.000"), Num.F(r.Weight, "0.0") };
            x = 0;
            for (int i = 0; i < c.Length; i++) { d.T(new P2(x + w[i] / 2, y - rh / 2), TH, c[i], Layers.Text, HA.Center, VA.Middle); x += w[i]; }
            y -= rh;
        }
        d.L(new P2(0, y), new P2(W, y), Layers.Table);
        d.T(new P2(2, y - rh / 2), TH, "TOTALI", Layers.Text, HA.Left, VA.Middle, 0, true);
        d.T(new P2(W - w[3] / 2, y - rh / 2), TH, Num.F(s.TotalWeight, "0.0") + " kg", Layers.Text, HA.Center, VA.Middle, 0, true);
        return d;
    }

    /// <summary>Tabelë e thjeshtë: titulli, koka, rreshtat (tekst) dhe rreshti i totalit (i trashë).</summary>
    public static Drawing Table(string title, string[] head, double[] w, IEnumerable<string[]> rows, string[]? total = null,
                                double rh = 6, HA[]? align = null)
    {
        var d = new Drawing("tabele");
        var list = rows.ToList();
        double W = w.Sum(), hh = 7, y = 0;
        d.T(new P2(0, 3), 3.0, title, Layers.Title, HA.Left, VA.Bottom, 0, true);
        int n = list.Count + (total is null ? 0 : 1);
        double H = hh + rh * n;
        d.Rect(new P2(0, -H), new P2(W, 0), Layers.Table);
        double x = 0;
        for (int i = 0; i < w.Length; i++)
        {
            d.T(new P2(x + w[i] / 2, -hh / 2), 1.8, head[i], Layers.Text, HA.Center, VA.Middle, 0, true);
            x += w[i];
            if (i < w.Length - 1) d.L(new P2(x, 0), new P2(x, -H), Layers.Table);
        }
        y = -hh;
        d.L(new P2(0, y), new P2(W, y), Layers.Table);
        void Row(string[] c, bool bold)
        {
            double xx = 0;
            for (int i = 0; i < w.Length && i < c.Length; i++)
            {
                var a = align?[i] ?? HA.Center;
                double px = a == HA.Left ? xx + 1.2 : a == HA.Right ? xx + w[i] - 1.2 : xx + w[i] / 2;
                // teksti që nuk hyn në qelizë zvogëlohet
                double th = TH;
                while (th > 1.3 && TextMetrics.Width(c[i], th, bold) > w[i] - 2) th -= 0.1;
                d.T(new P2(px, y - rh / 2), th, c[i], Layers.Text, a, VA.Middle, 0, bold);
                xx += w[i];
            }
            y -= rh;
            d.L(new P2(0, y), new P2(W, y), bold ? Layers.Table : Layers.Thin);
        }
        foreach (var r in list) Row(r, false);
        if (total is not null) Row(total, true);
        return d;
    }

    /// <summary>SHËNIME: rreshta të numëruar me dhëmbëzim të varur.</summary>
    public static Drawing Notes(IReadOnlyList<string> notes, double width, string title = "SHËNIME")
    {
        var d = new Drawing("shenime");
        d.T(new P2(0, 3), 3.0, title, Layers.Title, HA.Left, VA.Bottom, 0, true);
        double y = -1, h = 2.0, ind = 5;
        for (int i = 0; i < notes.Count; i++)
        {
            var lines = TitleBlock.Wrap(notes[i], width - ind, h);
            d.T(new P2(0, y), h, $"{i + 1}.", Layers.Text, HA.Left, VA.Top);
            foreach (var ln in lines) { d.T(new P2(ind, y), h, ln, Layers.Text, HA.Left, VA.Top); y -= h * 1.5; }
            y -= 0.6;
        }
        return d;
    }

    /// <summary>Shkallët standarde të planit të vendndodhjes (deri 1:750, pastaj 1:1000).</summary>
    public static readonly int[] KeyScales = { 200, 250, 500, 750, 1000, 1500, 2000 };

    /// <summary>
    /// VENDNDODHJA: akset me rrathë, të gjitha kolonat; kolonat e kësaj marke të mbushura me të kuqe.
    /// </summary>
    public static Drawing KeyPlan(VkProject p, IReadOnlyList<ColumnStack> all, ICollection<ColumnStack> mark,
                                  double maxW, double maxH, string title, out int scale)
    {
        var ext = Box.Empty;
        foreach (var g in p.Grids) { ext.Add(g.A); ext.Add(g.B); }
        foreach (var s in all) ext.Add(s.At);
        if (ext.IsEmpty) ext = new Box(0, 0, 1000, 1000);
        double bub = 8;   // mm letre për rrathët e akseve
        scale = KeyScales.FirstOrDefault(sc => ext.W / sc + 2 * bub <= maxW && ext.H / sc + 2 * bub + 10 <= maxH);
        if (scale == 0) scale = KeyScales[^1];
        double k = 1.0 / scale;
        var o = ext.Min;
        P2 M(P2 q) => (q - o) * k;
        var d = new Drawing("vendndodhja");
        d.GridAxes(p.Grids, M);
        foreach (var w in p.Of(Cat.Wall))
        {
            var a = M(w.P1.XY); var b = M(w.P2.XY); var n = (b - a).Unit.Perp * Math.Max(w.B * k / 2, 0.25);
            if ((b - a).Len > 0.1) d.Add(new Hatch(new[] { a + n, b + n, b - n, a - n }, Layers.Concrete));
        }
        var marked = new List<List<P2>>();
        foreach (var s in all)
        {
            var st = s.Storeys[0];
            // forma e vërtetë (rreth, L, T…) e mbushur, e zmadhuar rreth qendrës kur del më e vogël se 0.8 mm (kjo marke 1.4 mm):
            // në 1:1000 e më vogël kontura e trashë i bën kolonat dhe muret një njollë të vetme
            var pts = st.Sec.Outline.Select(q => M(s.Global(q.X, q.Y, st.Z0).XY)).ToList();   // kolona e pjerrët: te baza
            var bb = Geo.BoundsOf(pts);
            bool hi = mark.Contains(s); double least = hi ? 1.4 : 0.8;
            double grow = least / Math.Max(Math.Min(bb.W, bb.H), 1e-6);
            if (grow > 1) { var cc = bb.Center; pts = pts.Select(q => cc + (q - cc) * grow).ToList(); }
            if (hi) marked.Add(pts); else d.Add(new Hatch(pts, Layers.Concrete));
        }
        foreach (var pts in marked) { d.Add(new Hatch(pts, Layers.Highlight)); d.Add(new PLine(pts, true, Layers.Highlight)); }   // mbi të tjerat
        var e = d.Extents;
        d.ViewTitle(new P2(e.MinX, e.MaxY + 4), title, $"SH. 1:{scale}", 3.0);
        return d;
    }
}
