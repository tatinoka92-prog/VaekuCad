using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Kolonat që muri takon, në fletët e mureve: në prerje dhe në pamje dalin të bashkuara me murin (një beton), me emrin e tyre;
/// armimi i kolonës është në fletën e saj. Te muret e bazamentit edhe një detaj 1:20 "muri te kolona".
/// </summary>
public static partial class WallSheet
{
    const string ColumnNote = "Ku muri takon kolonë nuk ka koloncinë: skajin e mban kolona. Horizontalet hyjnë deri te faqja e përtejme e kolonës, brenda shufrave të saj, dhe mbyllen me U; kur kolona është në mes të murit vazhdojnë nëpër të. Vertikalet e murit nisin te faqja e kolonës. Kolona dhe muri betonohen bashkë.";

    /// <summary>Konturi i kolonës në plan (mm, koordinata globale).</summary>
    static List<P2> ColumnRect(WallColumn c) => Beams.ColumnFootprint(c.El);

    /// <summary>Emri i kolonës në mes të saj, në dy rreshta të ngushtë, i lexueshëm sipas anës më të gjatë.</summary>
    /// <remarks>Kur muri zë një pjesë të kolonës, emri shkon te pjesa e lirë (jo mbi shufrat e murit), po të nxërë aty.</remarks>
    static void ColumnName(Drawing d, WallColumn c, List<P2> poly, double h = 1.8, bool mask = false, IReadOnlyList<Box>? walls = null, IReadOnlyList<List<P2>>? strips = null)
    {
        // kolona me kënd në fletë: emri vihet në drejtimin e saj
        double tilt = 0;
        if (poly.Count == 4)
        {
            var u = Enumerable.Range(0, 4).Select(i => poly[(i + 1) % 4] - poly[i]).MaxBy(q => q.Len).Unit.Canon; double a = Angle(u);
            if (Math.Abs(Math.Sin(2 * a)) > 0.05) { tilt = a; poly = poly.Select(q => q.Rot(-a)).ToList(); walls = strips?.Select(s => Geo.BoundsOf(s.Select(q => q.Rot(-a)).ToList())).ToList(); }
        }
        var bb = Geo.BoundsOf(poly); var parts = c.Label.Split(' ', 2);
        if (!mask && FreePart(bb, walls ?? Array.Empty<Box>()) is { } free)
        {
            bool Room(string[] rows) => Math.Max(free.W, free.H) >= rows.Max(t => TextMetrics.Width(t, h)) + 1.2 && Math.Min(free.W, free.H) >= rows.Length * h * 1.5 + 0.4;
            if (Room(parts)) bb = free;
            else if (Room(new[] { c.Label })) { bb = free; parts = new[] { c.Label }; }   // brezi i ngushtë: emri në një rresht
        }
        var at = bb.Center;
        double w = parts.Max(t => TextMetrics.Width(t, h)); bool turn = w > bb.W - 1 && bb.H > bb.W;
        double side = turn && tilt > 0.01 ? -1 : 1; var up = turn ? new P2(-side, 0) : new P2(0, 1);      // shkrimi lexohet gjithmonë nga poshtë ose nga e djathta
        if (mask) { double a = w / 2 + 0.6, b = parts.Length * h * 0.75 + 0.3; if (turn) (a, b) = (b, a); d.Add(new Hatch(new List<P2> { at + new P2(-a, -b), at + new P2(a, -b), at + new P2(a, b), at + new P2(-a, b) }.Select(q => q.Rot(tilt)).ToList(), Layers.PlanMask)); }
        for (int i = 0; i < parts.Length; i++)
            d.T((at + up * ((0.5 * (parts.Length - 1) - i) * h * 1.5)).Rot(tilt), h, parts[i], Layers.Text, HA.Center, VA.Middle, tilt + (turn ? side * Math.PI / 2 : 0));
    }

    /// <summary>Brezi më i madh i kolonës që nuk e zë asnjë mur (sipër, poshtë, majtas ose djathtas mureve); null kur muri e zë të gjithën ose aspak.</summary>
    static Box? FreePart(Box b, IReadOnlyList<Box> walls)
    {
        var hit = walls.Where(w => w.Overlaps(b, -0.3)).ToList(); if (hit.Count == 0) return null;
        double x0 = Math.Max(b.MinX, hit.Min(w => w.MinX)), x1 = Math.Min(b.MaxX, hit.Max(w => w.MaxX)), y0 = Math.Max(b.MinY, hit.Min(w => w.MinY)), y1 = Math.Min(b.MaxY, hit.Max(w => w.MaxY));
        return new[] { new Box(b.MinX, y1, b.MaxX, b.MaxY), new Box(b.MinX, b.MinY, b.MaxX, y0), new Box(b.MinX, b.MinY, x0, b.MaxY), new Box(x1, b.MinY, b.MaxX, b.MaxY) }
            .Where(q => q.W > 1 && q.H > 1).OrderByDescending(q => q.W * q.H).Select(q => (Box?)q).FirstOrDefault();
    }

    /// <summary>Sa del kolona më e madhe jashtë faqes së murit nga ana e dhënë, në mm letre: kuotat rrinë përtej saj.</summary>
    static double ColumnOut(WallStorey st, int side, double k)
    {
        double face = st.Off + side * st.T / 2;
        return st.Columns.Select(c => side > 0 ? c.V1 - face : face - c.V0).Append(0).Max() * k;
    }

    /// <summary>
    /// Detajet "muri te kolona" të bazamentit: qoshja ku dy mure takohen në një kolonë dhe kolona në trupin e murit; një për çdo lloj,
    /// ai që përsëritet më shumë.
    /// </summary>
    static List<Drawing> BasementColumns(List<WallStack> stacks, Dictionary<WallStack, WallPlan> plans, WallBook book, int sc)
    {
        var corner = new List<(string Key, WallStack S, WallStack O, WallColumn C, WallLevel L)>(); var mid = new List<(string Key, WallStack S, WallStack? O, WallColumn C, WallLevel L)>();
        foreach (var s in stacks)
        {
            var L = plans[s].Levels[0]; var st = L.St;
            foreach (var c in st.Columns)
            {
                string size = $"{st.T:0}|{c.Length:0}|{c.V1 - c.V0:0}";
                int e = ReferenceEquals(L.E0.Column, c) ? 0 : ReferenceEquals(L.E1.Column, c) ? 1 : -1;
                if (e >= 0 && st.Ends[e]?.Other is { } o && plans.ContainsKey(o) && o.Storeys.Any(x => x.Columns.Any(y => y.El == c.El)) && NaturalComparer.Instance.Compare(s.Id, o.Id) < 0) corner.Add((size, s, o, c, L));
                else if (e < 0 && c.U0 > L.Ue0 && c.U1 < L.Ue1) mid.Add((size, s, null, c, L));
            }
        }
        var res = new List<Drawing>();
        if (corner.Count > 0) { var x = corner.GroupBy(q => q.Key).OrderByDescending(g => g.Count()).First().First(); res.Add(BasementColumn(x.S, x.O, x.C, x.L, plans, book, sc)); }
        if (mid.Count > 0) { var x = mid.GroupBy(q => q.Key).OrderByDescending(g => g.Count()).First().First(); res.Add(BasementColumn(x.S, null, x.C, x.L, plans, book, sc)); }
        return res;
    }

    /// <summary>Prerja horizontale te kolona: muri s shtrihet horizontalisht në fletë, muri o (te qoshja) ngrihet ose zbret prej saj.</summary>
    static Drawing BasementColumn(WallStack s, WallStack? o, WallColumn c, WallLevel L, Dictionary<WallStack, WallPlan> plans, WallBook book, int sc)
    {
        const double reach = 750;
        double k = 1.0 / sc; var pl = plans[s]; var st = L.St;
        double zc = CutRow(st, pl.HStep(st), o) ?? CutRow(st, pl.HStep(st), null)!.Value;
        var poly = ColumnRect(c); var center = new P2(poly.Average(q => q.X), poly.Average(q => q.Y));
        // ana e brendshme (kundër dheut) poshtë në fletë kur muri është i vetëm; te qoshja muri tjetër shkon poshtë, etiketat lart
        double uc = (c.U0 + c.U1) / 2; var ux = s.Dir(uc); double vs = s.EarthSide == 0 ? 1 : s.EarthSide;
        if (o is not null) vs = -Math.Sign((o.Mid - center).Dot(ux.Perp));
        if (vs < 0) ux = ux * -1;
        P2 M(P2 q) { var v = q - center; return new P2(v.Dot(ux), v.Dot(ux.Perp)) * k; }
        var d = new Drawing("kolona") { Tag = $"mur-kolona:{c.El.Id}" };
        var wins = new List<(WallStack W, WallStorey St, double A, double B)>();
        foreach (var w in o is null ? new[] { s } : new[] { s, o })
        {
            var ws = w.Storeys.FirstOrDefault(q => q.Z0 <= zc && q.Z1 >= zc); if (ws?.Columns.FirstOrDefault(q => q.El == c.El) is not { } wc) continue;
            // pjesa e murit që del nga kolona: në të dy anët, ose vetëm në njërën kur muri mbaron aty
            double a = Math.Max(ws.U0, wc.U0 - reach), b = Math.Min(ws.U1, wc.U1 + reach);
            if (ws.ColumnEnd(0) == wc) a = wc.U0; if (ws.ColumnEnd(1) == wc) b = wc.U1;
            wins.Add((w, ws, a, b));
        }
        // betoni: muret dhe kolona si një trup
        var rects = wins.Select(x => x.W.Outline(x.St, x.A, x.B).Select(M).ToList()).ToList(); var cp = poly.Select(M).ToList(); rects.Add(cp);
        foreach (var rc in rects) d.Add(new Hatch(rc, Layers.ConcreteFill));
        foreach (var (ea, eb) in UnionEdges(rects))
        {
            var m = (ea + eb) * 0.5;
            bool cut = wins.Any(x => new[] { (x.A, x.A > x.St.U0 + 1), (x.B, x.B < x.St.U1 - 1) }.Any(q => q.Item2 && (M(x.W.At(q.Item1, x.St.Off)) - m).Len < 1 && Math.Abs((eb - ea).Unit.Dot(M(x.W.At(q.Item1 + 100, x.St.Off)) - M(x.W.At(q.Item1, x.St.Off)))) < 0.2));
            if (cut) Break(d, ea, eb); else d.L(ea, eb, Layers.Concrete);
        }
        // shufrat: horizontalet dhe kapëset U të rreshtit zc, vertikalet si pika
        var at = new Dictionary<int, (P2 A, P2 B, RebarSet Set, WallStack W)>();
        foreach (var (w, ws, a, b) in wins)
            foreach (var x in ws.Bars)
            {
                if (WallPart.IsHor(x.Part) || x.Part == WallPart.EndCap)
                    for (int j = 0; j < x.Count; j++)
                    {
                        var off = x.Offset(j); if (Math.Abs(x.Curve[0].Z + off.Z - zc) > pl.HStep(st) * 0.45) continue;
                        var pts = x.Curve.Select(q => w.Local((q + off).XY)).ToList();
                        for (int m = 1; m < pts.Count; m++)
                        {
                            var qa = pts[m - 1]; var qb = pts[m]; if (!ClipRect(ref qa, ref qb, a, ws.Off - 5000, b, ws.Off + 5000)) continue;
                            P2 pa = M(w.At(qa.X, qa.Y)), pb = M(w.At(qb.X, qb.Y)); d.L(pa, pb, Layers.Bar);
                            int pos = book.PosOf.GetValueOrDefault(x); if (pos > 0 && (!at.TryGetValue(pos, out var cur) || (pb - pa).Len > (cur.B - cur.A).Len + 1)) at[pos] = (pa, pb, x, w);
                        }
                    }
                else if (WallPart.IsVertical(x.Part) && x.Part != WallPart.Starter)
                    foreach (var q in BarsAtZ(x, zc))
                        if (w.Local(q.XY) is var l && l.X >= a && l.X <= b) d.Add(new Circle(M(q.XY), Math.Max(x.Dia / 2 * k, 0.35), Layers.BarDot, true));
            }
        if (o is null) ColumnName(d, c, cp);      // te qoshja emri është në nëntitull: në mes priten shufrat e dy mureve
        // etiketat lart, me vija ndihmëse vertikale; ato të murit tjetër anash tij
        var box = Box.Empty; foreach (var rc in rects) foreach (var q in rc) box.Add(q);
        var vert = pl.VText(st, -pl.Earth) + (pl.Earth != 0 && pl.VText(st, 1) != pl.VText(st, -1) ? $" + {pl.VText(st, pl.Earth)} nga dheu" : "");
        var rows = new List<(P2 At, int Pos, string Text)>();
        string Txt(RebarSet x) => x.Part == WallPart.EndCap ? $"U Ø{x.Dia}/{Num.Cm5(x.Spacing)} te faqja e përtejme e kolonës" : $"Ø{x.Dia}/{Num.Cm5(x.Spacing)} horizontale, {(o is null ? "vazhdojnë nëpër kolonë" : "hyjnë deri te faqja e përtejme")}";
        double right = wins.Where(x => ReferenceEquals(x.W, s)).SelectMany(x => new[] { M(s.At(x.A, x.St.Off)).X, M(s.At(x.B, x.St.Off)).X }).Max();
        bool toRight = right > cp.Max(q => q.X) + 5; double dir = toRight ? 1 : -1;
        foreach (var x in at.Where(q => ReferenceEquals(q.Value.W, s) && Math.Abs((q.Value.B - q.Value.A).X) > Math.Abs((q.Value.B - q.Value.A).Y)).OrderBy(q => q.Value.Set.Part == WallPart.EndCap ? 0 : 1).ThenBy(q => q.Key))
        {
            // në murin e lirë pranë kolonës; U-ja te krahu i saj
            var (pa, pb, set, _) = x.Value; double edge = dir > 0 ? cp.Max(q => q.X) : cp.Min(q => q.X), want = edge + dir * (6 + 7 * rows.Count);
            double lo = Math.Min(pa.X, pb.X) + 0.5, hi = Math.Max(pa.X, pb.X) - 0.5; double px = Math.Clamp(want, lo, hi), t = Math.Abs(pb.X - pa.X) < 1e-6 ? 0.5 : (px - pa.X) / (pb.X - pa.X);
            rows.Add((pa + (pb - pa) * t, x.Key, Txt(set)));
        }
        var firstU = L.Us.Select(x => x.U).Where(u => u > c.U1 || u < c.U0).OrderBy(u => u > c.U1 ? u - c.U1 : c.U0 - u).Where(u => (M(s.At(u, st.Off)).X - M(s.At(uc, st.Off)).X) * dir > 0).FirstOrDefault(double.NaN);
        if (!double.IsNaN(firstU)) rows.Insert(0, (M(s.At(firstU, st.Off + (ux.Dot(s.Dir(uc)) > 0 ? 1 : -1) * Math.Abs(pl.VVert(st, 1, false) - st.Off))), 0, $"{vert}, nga faqja e kolonës"));
        double y0 = box.MaxY + 5;
        for (int i = 0; i < rows.Count; i++)
        {
            var (p, pos, text) = rows[i]; double y = y0 + (rows.Count - 1 - i) * 4.6;
            d.L(p, new P2(p.X, y), Layers.Thin); d.L(new P2(p.X, y), new P2(p.X + dir * 2, y), Layers.Thin); d.Add(new Circle(p, 0.3, Layers.Thin, true));
            double x = p.X + dir * (pos > 0 ? 4.2 : 2.6); if (pos > 0) { d.Bubble(new P2(x, y), pos); x += dir * 2.8; }
            d.T(new P2(x, y), 1.8, text, Layers.Text, dir > 0 ? HA.Left : HA.Right, VA.Middle);
        }
        // kuotat: kolona përgjatë murit dhe trashësia e murit
        double yb = o is null ? box.MinY : M(s.At(uc, st.Off)).Y; var u0 = M(s.At(c.U0, st.Off)); var u1 = M(s.At(c.U1, st.Off));
        double top = cp.Max(q => q.Y);
        if (o is null) d.Add(new Dim(new P2(Math.Min(u0.X, u1.X), cp.Min(q => q.Y)), new P2(Math.Max(u0.X, u1.X), cp.Min(q => q.Y)), -6, sc, Layers.Dim));
        double xe = dir > 0 ? right : wins.Where(x => ReferenceEquals(x.W, s)).SelectMany(x => new[] { M(s.At(x.A, x.St.Off)).X, M(s.At(x.B, x.St.Off)).X }).Min(), ym = M(s.At(uc, st.Off)).Y;
        d.Add(new Dim(new P2(xe, ym - st.T / 2 * k), new P2(xe, ym + st.T / 2 * k), -6 * dir, sc, Layers.Dim));
        d.Declutter();
        var e = d.Extents;
        var sub = o is null ? $"({s.Mark}, {c.Label}: armimi i kolonës në fletën e saj)" : $"({s.Mark} / {o.Mark}, {c.Label}: armimi i kolonës në fletën e saj)";
        d.T(new P2(e.MinX, e.MaxY + 4), 2.5, sub, Layers.Text);
        d.ViewTitle(new P2(e.MinX, e.MaxY + 9), o is null ? "MURI TE KOLONA – PRERJE HORIZONTALE" : "QOSHJA ME KOLONË – PRERJE HORIZONTALE", $"SH. 1:{sc}", 4.0);
        return d;
    }
}
