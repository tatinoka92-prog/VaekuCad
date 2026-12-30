namespace Vk.Core.Drawing;

/// <summary>Vendet e shkrimeve të shkallës në plan: ngjitjet e krahut të shkurtër dhe kuota ku nis krahu.</summary>
public static partial class PlanSheet
{
    /// <summary>
    /// Krahu më i shkurtër se teksti i ngjitjeve (p.sh. 3×17/28 ndërmjet dy pushimeve): teksti del në krah të tij, te vrima mes krahëve ose
    /// në anën tjetër, që të mos bjerë mbi kuotat e pushimeve. Kur s'ka vend, false dhe teksti mbetet brenda krahut.
    /// </summary>
    static bool ShortFlight(Drawing d, StairEl t, List<P2> poly, double k, P2 a, P2 b, string mark, string dim, List<Box> occupied, Floor fl)
    {
        var mid = (a + b) / 2; var u = (b - a).Unit; var n = u.Perp;
        if (Chord(poly, mid, n) is not { } ch) return false;
        double rot = Math.Atan2(n.Y, n.X); if (rot > Math.PI / 2 + 1e-6) rot -= Math.PI; else if (rot <= -Math.PI / 2 + 1e-6) rot += Math.PI;
        var stairs = fl.Stairs.Select(x => x.Poly.Select(q => q * k).ToList()).ToList(); var cuts = fl.Cuts.Select(x => x.Poly.Select(q => q * k).ToList()).ToList();
        // marka shkruhet vetëm te krahu i shkurtër që s'ka krah tjetër pranë me të njëjtën markë
        bool named = fl.Stairs.Any(x => !ReferenceEquals(x, t) && x.Steps > 1 && x.Mark == t.Mark && (Geo.BoundsOf(x.Poly).Center - Geo.BoundsOf(t.Poly).Center).Len < 6000);
        foreach (var (s, h) in new[] { MinText, 2.1, TightText }.SelectMany(z => (named ? new[] { dim } : new[] { $"{mark}  {dim}", dim }).Select(q => (q, z))))
        {
            double w = TextMetrics.Width(s, h, true); (P2 At, double Cost)? best = null;
            foreach (var (face, dir) in new[] { (ch.Item2, n), (ch.Item1, n * -1) })
                foreach (double off in new[] { 0, 0.5, -0.5, 1, -1, 1.5, -1.5, 2, -2, 3, -3, 4, -4 })
                {
                    var at = face + dir * (0.8 + w / 2) + u * off;
                    var c = new[] { -1.0, 0, 1 }.SelectMany(i => new[] { -1.0, 1 }.Select(j => at + n * (i * (w / 2 + 0.2)) + u * (j * (h / 2 + 0.2)))).ToList(); var bx = Geo.BoundsOf(c);
                    if (occupied.Any(o => o.Overlaps(bx, 0.1)) || c.Any(q => stairs.Any(x => Geo.Inside(x, q)) || cuts.Any(x => Geo.Inside(x, q)))) continue;
                    // te vrima e shkallës më mirë se mbi soletë; pastaj sa më pranë mesit të krahut
                    double cost = Math.Abs(off) + (fl.Slabs.Any(x => Geo.Inside(x.Outer, at / k) && !x.Holes.Any(o => Geo.Inside(o, at / k))) ? 20 : 0) + (Lines(fl, k).Any(l => Crosses(bx, l.A, l.B)) ? 10 : 0);
                    if (best is null || cost < best.Value.Cost - 1e-9) best = (at, cost);
                }
            if (best is not { } ok) continue;
            var tb = Box.Empty; d.T(ok.At, h, s, Layers.Text, HA.Center, VA.Middle, rot, true).Extend(ref tb); occupied.Add(tb); return true;
        }
        return false;
    }

    /// <summary>Vijat që një kuotë nuk duhet t'i presë: faqet e trarëve dhe konturet e soletave me hapjet, në mm letre.</summary>
    static IEnumerable<(P2 A, P2 B)> Lines(Floor fl, double k) =>
        fl.Beams.Select(b => b.Poly).Concat(fl.Slabs.SelectMany(s => s.Holes.Prepend(s.Outer))).SelectMany(p => p.Select((q, i) => (q * k, p[(i + 1) % p.Count] * k)));

    /// <summary>Segmenti hyn në kuti.</summary>
    static bool Crosses(Box b, P2 a, P2 c)
    {
        if (b.Contains(a) || b.Contains(c)) return true;
        if (Math.Max(a.X, c.X) < b.MinX || Math.Min(a.X, c.X) > b.MaxX || Math.Max(a.Y, c.Y) < b.MinY || Math.Min(a.Y, c.Y) > b.MaxY) return false;
        var v = c - a; double Side(double x, double y) => v.Cross(new P2(x, y) - a);
        var s = new[] { Side(b.MinX, b.MinY), Side(b.MaxX, b.MinY), Side(b.MaxX, b.MaxY), Side(b.MinX, b.MaxY) };
        return s.Min() < 0 && s.Max() > 0;
    }

    /// <summary>
    /// Kuota ku nis krahu, e gjitha jashtë tij para ngjitjes së parë. Kur krahu nis nga një pushim, kuota është te pushimi dhe nuk
    /// përsëritet. Kur aty kalon faqja e një trau ose një shkrim tjetër, kuota shkon te vendi i lirë më i afërt.
    /// </summary>
    static void StartLevel(Drawing d, StairEl t, P2 a, P2 u, double k, List<Box> occupied, Floor fl)
    {
        if (FromLanding(t, a, u, k, fl)) return;
        string s = Num.Level(t.Z0); double h = MinText, w = 0; var n = u.Perp;
        P2 At(double off, double side) => a - u * (1.2 + off + Math.Abs(u.X) * w / 2 + Math.Abs(u.Y) * h / 2) + n * side;
        Box B(P2 q) => new(q.X - w / 2, q.Y - h / 2, q.X + w / 2, q.Y + h / 2);
        var near = Lines(fl, k).Where(l => Crosses(new Box(a.X - 16, a.Y - 16, a.X + 16, a.Y + 16), l.A, l.B)).ToList();
        bool Free(P2 q) { var b = B(q).Inflate(0.2); return !occupied.Any(o => o.Overlaps(b, 0)) && !near.Any(l => Crosses(b, l.A, l.B)) && !fl.Cuts.Any(c => Geo.Inside(c.Poly, q / k)) && !fl.Stairs.Any(x => Geo.Inside(x.Poly, q / k)); }
        P2? at = null;
        foreach (double z in new[] { MinText, 2.1, TightText })
        {
            h = z; w = TextMetrics.Width(s, h);
            var spots = Enumerable.Range(0, 13).SelectMany(i => new[] { 0, 1.0, -1, 2, -2, 3, -3, 4, -4 }.Select(j => (Q: At(i * 0.5, j), Cost: i * 0.5 + Math.Abs(j)))).OrderBy(x => x.Cost).Select(x => (P2?)x.Q);
            if ((at = spots.FirstOrDefault(q => Free(q!.Value))) is not null) break;
        }
        // asnjë vend krejt i lirë (shkalla nis mbi kokën ose murin): mbi beton po, mbi një shkrim tjetër jo; kuota e vetë katit është te titulli
        if (at is null) at = Enumerable.Range(0, 17).SelectMany(i => Enumerable.Range(-12, 25).Select(j => (Q: At(i * 0.5, j * 0.5), Cost: i * 0.5 + Math.Abs(j) * 0.5))).OrderBy(x => x.Cost).Select(x => (P2?)x.Q).FirstOrDefault(q => { var z = B(q!.Value).Inflate(0.2); return !occupied.Any(o => o.Overlaps(z, 0)) && !fl.Stairs.Any(x => Geo.Inside(x.Poly, q.Value / k)); });
        if (at is null && Math.Abs(t.Z0 - fl.Z) < 5) return;
        var c0 = at ?? At(0, 0); double w0 = w, h0 = h;
        var b = Box.Empty; d.T(c0, h, s, Layers.Text, HA.Center, VA.Middle).Extend(ref b); occupied.Add(b);
        if (!FromFloor(t, fl)) return;
        // "LART" pranë kuotës ku nis shkalla: nga këtu shigjeta e krahut ngjitet
        const string up = "LART";
        // jashtë krahut: as mbi ngjitjet, as mbi pikën e nisjes; kur s'ka vend tjetër, mjafton të mos bjerë mbi një shkrim
        bool Off(P2 q) { var z = B(q).Inflate(0.3); return !fl.Stairs.Any(x => { var o = x.Poly.Select(v => v * k).ToList(); return Geo.Inside(o, q) || o.Select((v, i) => Crosses(z, v, o[(i + 1) % o.Count])).Any(v => v); }); }
        foreach (double z in new[] { MinText, 2.1, TightText })
        {
            h = z; w = TextMetrics.Width(up, h, true);
            var by = new[] { new P2(0, -(h0 + h) / 2 - 0.7), new P2(0, (h0 + h) / 2 + 0.7), new P2(-(w0 + w) / 2 - 1, 0), new P2((w0 + w) / 2 + 1, 0) }.SelectMany(q => new[] { 0, 1.5, -1.5, 3, -3 }.Select(j => c0 + q + (q.X == 0 ? new P2(j, 0) : new P2(0, j))))
                .Concat(Enumerable.Range(0, 9).SelectMany(i => new[] { 0, 2.0, -2, 4, -4 }.Select(j => At(i * 0.5, j)))).Where(Free).OrderBy(q => Off(q) ? 0 : 1).ThenBy(q => (q - a).Len).ToList();
            if (by.Count == 0) continue;
            var ub = Box.Empty; d.T(by[0], h, up, Layers.Text, HA.Center, VA.Middle, 0, true).Extend(ref ub); occupied.Add(ub); break;
        }
    }

    /// <summary>
    /// Kuota e nisjes dhe "LART" vizatohen para rombeve: kur rombi i soletës, i kokës ose i themelit nuk gjeti vend tjetër dhe ra mbi to,
    /// shkrimi kalon te vendi i lirë më i afërt (deri 14 mm); kur nuk ka, mbetet ku ishte.
    /// </summary>
    static void ClearStarts(Drawing d, Floor fl, double k, List<Box> occupied)
    {
        if (fl.Stairs.Count == 0) return;
        var levels = fl.Stairs.Select(x => Num.Level(x.Z0)).ToHashSet(); var polys = fl.Stairs.Select(x => x.Poly.Select(v => v * k).ToList()).ToList();
        for (int i = 0; i < d.Items.Count; i++)
        {
            if (d.Items[i] is not Text t) continue;
            // trau i supozuar i pushimit: shkrimi rrëshqet përgjatë traut, brenda pushimit, derisa rombi të mos ia zërë shkronjat
            if (t.S.Contains("supozuar"))
            {
                var tb = Box.Empty; t.Extend(ref tb); var u = new P2(Math.Cos(t.Rot), Math.Sin(t.Rot)); var masks = d.Items.Skip(i + 1).OfType<Hatch>().Where(m => m.Layer == Layers.PlanMask && Geo.BoundsOf(m.Boundary).Overlaps(tb.Inflate(5), 0)).ToList();
                bool Hit(P2 v) { var z = new Box(tb.MinX + v.X, tb.MinY + v.Y, tb.MaxX + v.X, tb.MaxY + v.Y); return masks.Any(m => m.Boundary.Any(z.Contains) || m.Boundary.Select((q, j) => Crosses(z, q, m.Boundary[(j + 1) % m.Boundary.Count])).Any(x => x)); }
                bool On(P2 v) { var z = new Box(tb.MinX + v.X, tb.MinY + v.Y, tb.MaxX + v.X, tb.MaxY + v.Y).Inflate(-0.3); return polys.Any(p => Geo.Inside(p, z.Min) && Geo.Inside(p, z.Max)); }
                if (masks.Count == 0 || !Hit(default)) continue;
                // kur shkrimi e zë gjithë traun, shkruhet shkurt ("supozuar 25x40") që të ketë ku të rrëshqasë
                foreach (var small in new[] { t, t.S.Split(' ') is ["tra", var size, ..] ? t with { S = $"supozuar {size}" } : t })
                {
                    tb = Box.Empty; small.Extend(ref tb);
                    if (Enumerable.Range(1, 20).SelectMany(j => new[] { u * (j * 0.3), u * (-j * 0.3) }).Prepend(default).Where(v => !Hit(v) && On(v)).Select(v => (P2?)v).FirstOrDefault() is { } slide) { d.Items[i] = small.Move(slide); break; }
                }
                continue;
            }
            if (t.Layer != Layers.Text || t.Rot != 0 || t.S != "LART" && !levels.Contains(t.S)) continue;
            var b = Box.Empty; t.Extend(ref b); var c = b.Center;
            if (!polys.Any(p => Geo.DistToPoly(p, c) < 16)) continue;
            bool Under(Hatch m) => m.Layer == Layers.PlanMask && Geo.BoundsOf(m.Boundary).Overlaps(b, 0)
                                   && (m.Boundary.Any(b.Contains) || m.Boundary.Select((q, j) => Crosses(b, q, m.Boundary[(j + 1) % m.Boundary.Count])).Any(x => x) || Geo.Inside(m.Boundary, c));
            if (!d.Items.Skip(i + 1).OfType<Hatch>().Any(Under)) continue;
            var others = occupied.Where(o => (o.Center - c).Len > 0.05 || Math.Abs(o.W - b.W) > 0.05).ToList();
            bool Free(P2 v)
            {
                var z = new Box(b.MinX + v.X, b.MinY + v.Y, b.MaxX + v.X, b.MaxY + v.Y).Inflate(0.2);
                return !others.Any(o => o.Overlaps(z, 0)) && !polys.Any(p => Geo.Inside(p, z.Center) || p.Select((q, j) => Crosses(z, q, p[(j + 1) % p.Count])).Any(x => x));
            }
            var to = Enumerable.Range(1, 28).SelectMany(r => Enumerable.Range(0, 24).Select(a => new P2(Math.Cos(a * Math.PI / 12), Math.Sin(a * Math.PI / 12)) * (r * 0.5))).Where(Free).Select(v => (P2?)v).FirstOrDefault();
            if (to is not { } mv) continue;
            d.Items[i] = t.Move(mv); occupied.Clear(); occupied.AddRange(others); occupied.Add(new Box(b.MinX + mv.X, b.MinY + mv.Y, b.MaxX + mv.X, b.MaxY + mv.Y));
        }
    }

    /// <summary>Krahu nis nga një pushim i vizatuar (jo nga kati).</summary>
    static bool FromLanding(StairEl t, P2 a, P2 u, double k, Floor fl) => fl.Stairs.Any(o => o.Steps <= 1 && Math.Abs(o.Z0 - t.Z0) < 60 && Geo.Inside(o.Poly, a * (1 / k) - u * 150));

    /// <summary>Krahu i parë i shkallës: asnjë krah tjetër i saj në këtë plan nuk nis më poshtë (pushimi që mungon në model nuk e bën krahun e dytë të parin).</summary>
    static bool FromFloor(StairEl t, Floor fl) => !fl.Stairs.Any(o => o.Steps > 1 && o.Mark == t.Mark && o.Z0 < t.Z0 - 60 && (Geo.Centroid(o.Poly) - Geo.Centroid(t.Poly)).Len < 8000);

    /// <summary>
    /// Vija e prerjes së shkallës: dy vija të thyera tërthor krahut të parë, rreth 1 m mbi kat; përpara saj krahu shihet nga lart, pas saj
    /// është mbi prerje. Zhvendoset përgjatë krahut që të mos bjerë mbi shkrimet e tij; kur s'ka vend, nuk vizatohet.
    /// </summary>
    static void CutMark(Drawing d, StairEl t, List<P2> poly, P2 a, P2 u, double len, IReadOnlyList<Box> texts) => CutMark(d, t, poly, f => (a + u * (len * f), u), len, texts);

    /// <summary>E njëjta vijë te krahu i lakuar ose i kthyer: pingul me vijën e ecjes në pjesën f të gjatësisë.</summary>
    static void CutMark(Drawing d, StairEl t, List<P2> poly, Func<double, (P2 P, P2 U)> at, double len, IReadOnlyList<Box> texts)
    {
        double rise = t.Z1 - t.Z0; if (rise < 900 || len < 8) return;
        double f0 = Math.Clamp(1000 / rise, 0.3, 0.85);
        foreach (double f in Enumerable.Range(0, 25).Select(i => f0 + i * 0.03).Where(f => f <= 0.93).Concat(Enumerable.Range(1, 20).Select(i => f0 - i * 0.03).Where(f => f >= 0.25)))
        {
            var (c, u) = at(f); if (Chord(poly, c, u.Perp) is not { } ch) continue;
            double s = Math.Min(1.6, (ch.Item2 - ch.Item1).Len * 0.13); P2 p = ch.Item1 - u * s, q = ch.Item2 + u * s;
            if (len * f + s + 1 > len || len * f - s < 1 || texts.Any(b => Crosses(b.Inflate(0.3), p, q) || Crosses(b.Inflate(0.3), p + u * 0.8, q + u * 0.8))) continue;
            var v = (q - p).Unit; var m = (p + q) / 2; var z = v.Perp;
            foreach (double o in new[] { 0, 0.8 })
                d.Add(new PLine(new List<P2> { p, m - v * 0.8, m - v * 0.3 + z * 0.9, m + v * 0.3 - z * 0.9, m + v * 0.8, q }.Select(x => x + u * o).ToList(), false, Layers.Thin));
            return;
        }
    }
}
