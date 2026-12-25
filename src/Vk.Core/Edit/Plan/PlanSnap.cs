using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>Ngjitjet si në AutoCAD (F3), secila me shenjën e vet.</summary>
[Flags]
public enum SnapMode
{
    None = 0, End = 1, Mid = 2, Center = 4, Cross = 8, Perp = 16, Face = 32, Axis = 64,
    All = End | Mid | Center | Cross | Perp | Face | Axis,
}

/// <summary>Pika e ngjitur: vendi, lloji, vija ku mbështetet (për faqet dhe akset).</summary>
public sealed record SnapHit(P2 At, SnapMode Mode, string Label, P2? A = null, P2? B = null);

/// <summary>
/// Ngjitjet e planit: cepat, meset dhe qendrat e elementeve, kryqëzimet e akseve dhe të trarëve, pingulja nga pika bazë, faqet dhe
/// akset. Ndërtohet një herë për çdo gjendje të planit; kërkimi gjatë lëvizjes së mausit është i menjëhershëm.
/// </summary>
public sealed class PlanSnap
{
    readonly List<(P2 P, SnapMode M, string Id)> _pts = new();
    readonly List<(P2 A, P2 B, SnapMode M, string Id)> _segs = new();

    public static string Name(SnapMode m) => m switch
    {
        SnapMode.End => "fundi / cepi", SnapMode.Mid => "mesi", SnapMode.Center => "qendra", SnapMode.Cross => "kryqëzimi", SnapMode.Perp => "pingul",
        SnapMode.Face => "faqja e elementit", SnapMode.Axis => "aksi", _ => "",
    };

    /// <param name="lines">Vijat ndihmëse të këtij plani; te ngjitja njihen me id "~v1".</param>
    public PlanSnap(VkProject p, PlanLevel level, IEnumerable<PlanLine>? lines = null)
    {
        foreach (var e in level.Els)
        {
            void Ring(IReadOnlyList<P2> r, bool mids)
            {
                for (int i = 0; i < r.Count; i++)
                {
                    var a = r[i]; var b = r[(i + 1) % r.Count];
                    _pts.Add((a, SnapMode.End, e.Id));
                    if (mids && (b - a).Len > 60) _pts.Add(((a + b) / 2, SnapMode.Mid, e.Id));
                    _segs.Add((a, b, SnapMode.Face, e.Id));
                }
            }
            bool round = e.Cat == Cat.Column && e.Poly.Count > 12;
            if (round)
            {
                // rrethi: katër kuadrantët, jo çdo pikë e poligonit
                for (int k = 0; k < 4; k++) _pts.Add((e.Poly[k * e.Poly.Count / 4], SnapMode.End, e.Id));
            }
            else Ring(e.Poly, true);
            foreach (var h in e.Holes) Ring(h, true);
            if (e.Cat == Cat.Column) _pts.Add((e.A, SnapMode.Center, e.Id));
            else if (e.Line)
            {
                _pts.Add((e.A, SnapMode.End, e.Id)); _pts.Add((e.B, SnapMode.End, e.Id)); _pts.Add((e.C, SnapMode.Mid, e.Id));
                _segs.Add((e.A, e.B, SnapMode.Axis, e.Id));
            }
            else if (e.Plate && e.Poly.Count <= 8) _pts.Add((Geo.Centroid(e.Poly), SnapMode.Center, e.Id));
        }
        var axes = AxisLines(p.Grids);
        foreach (var (a, b) in axes) _segs.Add((a, b, SnapMode.Axis, ""));
        foreach (var x in Crossings(axes)) _pts.Add((x, SnapMode.Cross, ""));
        // akset e trarëve me akset e godinës dhe me njëri-tjetrin
        var beams = level.Els.Where(e => e.Line).ToList();
        for (int i = 0; i < beams.Count; i++)
        {
            foreach (var (a, b) in axes) if (Geo.Intersect(beams[i].A, beams[i].B, a, b, out var x)) _pts.Add((x, SnapMode.Cross, beams[i].Id));
            for (int j = i + 1; j < beams.Count; j++)
                if (Geo.Intersect(beams[i].A, beams[i].B, beams[j].A, beams[j].B, out var x)) _pts.Add((x, SnapMode.Cross, beams[i].Id));
        }
        // vijat: skajet, meset, qendrat dhe kryqëzimet me akset, trarët dhe njëra-tjetrën
        var drawn = new List<(P2 A, P2 B, string Id)>();
        foreach (var l in lines ?? Array.Empty<PlanLine>())
        {
            string id = "~" + l.Id; var own = new List<(P2 A, P2 B)>();
            if (l.Round) { _pts.Add((l.C, SnapMode.Center, id)); for (int k = 0; k < 4; k++) _pts.Add((l.C + new P2(l.R, 0).Rot(k * Math.PI / 2), SnapMode.End, id)); }
            else
            {
                foreach (var v in l.P) _pts.Add((v, SnapMode.End, id));
                if (l.Form != LineForm.Spline) foreach (var (a, b, path) in l.Edges()) _pts.Add((path is null ? (a + b) / 2 : path[path.Count / 2], SnapMode.Mid, id));
                if (l.Ring) _pts.Add((Geo.Centroid(l.Pts()), SnapMode.Center, id));
            }
            var q = l.Pts(); for (int i = 1; i < q.Count; i++) own.Add((q[i - 1], q[i])); if (l.Ring && q.Count > 2) own.Add((q[^1], q[0]));
            foreach (var (a, b) in own)
            {
                _segs.Add((a, b, SnapMode.Face, id)); var box = Geo.BoundsOf(new[] { a, b });
                foreach (var (c, d, oid) in axes.Select(x => (x.A, x.B, "")).Concat(beams.Select(x => (x.A, x.B, x.Id))).Concat(drawn))
                    if (Math.Max(c.X, d.X) >= box.MinX - 1 && Math.Min(c.X, d.X) <= box.MaxX + 1 && Math.Max(c.Y, d.Y) >= box.MinY - 1 && Math.Min(c.Y, d.Y) <= box.MaxY + 1 && Geo.Intersect(a, b, c, d, out var x)) _pts.Add((x, SnapMode.Cross, oid.StartsWith('~') || oid.Length == 0 ? id : oid));
            }
            drawn.AddRange(own.Select(s => (s.A, s.B, id)));
        }
    }

    /// <summary>
    /// Ngjitja më e afërt brenda <paramref name="tol"/> (mm plani, sipas zmadhimit). Pikat kanë përparësi ndaj faqeve dhe akseve.
    /// <paramref name="from"/> = pika bazë (për pingulen); <paramref name="skip"/> = elementet që po lëvizin.
    /// </summary>
    public SnapHit? Find(P2 q, double tol, SnapMode modes, P2? from = null, ISet<string>? skip = null)
    {
        bool Ok(string id) => skip is null || id.Length == 0 || !skip.Contains(id);
        SnapHit? best = null; double bd = tol;
        foreach (var (pt, m, id) in _pts)
        {
            if ((modes & m) == 0) continue;
            // kryqëzimi i akseve dhe qendra tërheqin më fort se mesi i një faqeje pranë tyre: me planin e zvogëluar të gjitha bien te i njëjti piksel
            double d = (pt - q).Len; if (d > tol) continue;
            d *= m switch { SnapMode.Cross or SnapMode.Center => 0.6, SnapMode.Mid => 1.2, _ => 1 };
            if (best is not null && d > bd || !Ok(id)) continue;
            // në të njëjtën largësi fiton kryqëzimi, pastaj qendra, cepi, mesi
            if (best is not null && d > bd - 0.5 && Rank(m) >= Rank(best.Mode)) continue;
            best = new SnapHit(pt, m, Name(m)); bd = d;
        }
        if (best is not null) return best;
        bd = tol;
        if (from is { } f && (modes & SnapMode.Perp) != 0)
            foreach (var (a, b, _, id) in _segs)
            {
                if (!Ok(id)) continue;
                var u = b - a; double L = u.Len; if (L < 1) continue;
                double t = (f - a).Dot(u) / (L * L);
                if (t < 0 || t > 1) continue;
                var x = a + u * t; double d = (x - q).Len;
                if (d > bd || (x - f).Len < 1) continue;
                best = new SnapHit(x, SnapMode.Perp, Name(SnapMode.Perp), a, b); bd = d;
            }
        if (best is not null) return best;
        foreach (var (a, b, m, id) in _segs)
        {
            if ((modes & m) == 0 || !Ok(id)) continue;
            var u = b - a; double L = u.Len; if (L < 1) continue;
            double t = Math.Clamp((q - a).Dot(u) / (L * L), 0, 1);
            var x = a + u * t; double d = (x - q).Len;
            if (d > bd - (m == SnapMode.Axis ? 0 : 0.01)) continue;
            best = new SnapHit(x, m, id.StartsWith('~') ? "vija" : Name(m), a, b); bd = d;
        }
        return best;
    }

    static int Rank(SnapMode m) => m switch { SnapMode.Cross => 0, SnapMode.Center => 1, SnapMode.End => 2, SnapMode.Mid => 3, _ => 4 };

    /// <summary>Këndi i drejtimit, i palosur në −45…45° (rrjeta ka dy drejtime pingul).</summary>
    public static double Fold(P2 u) { double d = Math.Atan2(u.Y, u.X) * 180 / Math.PI; while (d > 45 + 1e-6) d -= 90; while (d <= -45 - 1e-6) d += 90; return Math.Round(d, 3); }

    /// <summary>Këndet e akseve që kalojnë pranë pikës dhe nuk janë sipas X ose Y (te aksi me hark, tangjentja aty).</summary>
    public static List<double> AxisAngles(IEnumerable<Grid> grids, P2 at, double near) => AxisLines(grids).Where(l => Analysis.Columns.DistToSeg(at, l.A, l.B) < near).Select(l => Fold(l.B - l.A)).Where(d => Math.Abs(d) > 0.05).Distinct().ToList();

    /// <summary>Akset si vija; aksi me hark si copa të shkurtra.</summary>
    static List<(P2 A, P2 B)> AxisLines(IEnumerable<Grid> grids)
    {
        var axes = new List<(P2 A, P2 B)>();
        foreach (var g in grids)
        {
            if (g.C is null) { if ((g.B - g.A).Len > 1) axes.Add((g.A, g.B)); }
            else { var arc = PlanSheet.ArcPts(g, 48); for (int i = 1; i < arc.Count; i++) axes.Add((arc[i - 1], arc[i])); }
        }
        return axes;
    }

    static IEnumerable<P2> Crossings(List<(P2 A, P2 B)> axes)
    {
        for (int i = 0; i < axes.Count; i++)
            for (int j = i + 1; j < axes.Count; j++)
                if (Geo.Intersect(axes[i].A, axes[i].B, axes[j].A, axes[j].B, out var x)) yield return x;
    }

    /// <summary>
    /// Kryqëzimet e akseve të së njëjtës rrjetë, secili një herë, me këndin e rrjetës aty (gradë, −45…45). Kur projekti ka dy rrjeta me
    /// kënd ndaj njëra-tjetrës, vendet ku një aks pret rrjetën tjetër nuk janë vende kolonash; aksi që s'ka asnjë pingul (diagonal)
    /// numërohet me të gjithë.
    /// </summary>
    public static List<(P2 At, double Deg)> Crossings(IEnumerable<Grid> grids)
    {
        var ax = grids.Select((g, i) => (Lines: AxisLines(new[] { g }), I: i)).SelectMany(x => x.Lines.Select(l => (l.A, l.B, x.I))).ToList();
        var all = new List<(P2 At, P2 U, P2 V, int I, int J, bool Square)>();
        for (int i = 0; i < ax.Count; i++)
            for (int j = i + 1; j < ax.Count; j++)
                if (ax[i].I != ax[j].I && Geo.Intersect(ax[i].A, ax[i].B, ax[j].A, ax[j].B, out var x))
                {
                    var u = (ax[i].B - ax[i].A).Unit; var v = (ax[j].B - ax[j].A).Unit;
                    all.Add((x, u, v, ax[i].I, ax[j].I, Math.Abs(u.Dot(v)) < 0.05));      // harku është me copa: deri 3°
                }
        var own = all.Where(c => c.Square).SelectMany(c => new[] { c.I, c.J }).ToHashSet(); var l = new List<(P2, double)>();
        foreach (var c in all.Where(c => c.Square || !own.Contains(c.I) || !own.Contains(c.J)).OrderByDescending(c => c.Square))
            if (l.All(q => (q.Item1 - c.At).Len > 5)) { double a = Fold(c.U), b = Fold(c.V); l.Add((c.At, Math.Abs(a) <= Math.Abs(b) ? a : b)); }
        return l;
    }

    /// <summary>
    /// Gjurmimi (F11): kur kursori është afër së njëjtës x ose y me një pikë të rëndësishme (qendër, kryqëzim, cep) afër tij, e drejton
    /// aty. Kthen pikën e drejtuar dhe pikën nga del vija e gjurmimit.
    /// </summary>
    public (P2 At, P2 From)? Track(P2 q, double tol, double reach, ISet<string>? skip = null)
    {
        (P2 At, P2 From)? best = null; double bd = tol;
        foreach (var (pt, m, id) in _pts)
        {
            if (m is not (SnapMode.Center or SnapMode.Cross or SnapMode.End) || (pt - q).Len > reach) continue;
            if (skip is not null && id.Length > 0 && skip.Contains(id)) continue;
            double dx = Math.Abs(pt.X - q.X), dy = Math.Abs(pt.Y - q.Y);
            if (dx < bd && dy > tol) { bd = dx; best = (new P2(pt.X, q.Y), pt); }
            else if (dy < bd && dx > tol) { bd = dy; best = (new P2(q.X, pt.Y), pt); }
        }
        return best;
    }

    /// <summary>Drejtimi i lejuar nga pika bazë: orto (F8) vetëm X ose Y; polar (F10) çdo <paramref name="step"/> gradë kur është afër.</summary>
    public static P2 Constrain(P2 from, P2 q, bool ortho, double step = 0, double polarTol = 3, IReadOnlyList<double>? along = null)
    {
        var v = q - from;
        if (v.Len < 1e-9) return q;
        if (ortho && along is { Count: > 0 })
        {
            // X, Y dhe drejtimet e akseve aty (gradë): ai që është më afër kursorit
            var dirs = new[] { new P2(1, 0), new P2(0, 1) }.Concat(along.SelectMany(d => { var w = new P2(1, 0).Rot(d * Math.PI / 180); return new[] { w, w.Perp }; }));
            var on = dirs.Aggregate((x, y) => Math.Abs(v.Dot(y)) > Math.Abs(v.Dot(x)) + 1e-6 ? y : x); return from + on * v.Dot(on);
        }
        if (ortho) return Math.Abs(v.X) >= Math.Abs(v.Y) ? new P2(q.X, from.Y) : new P2(from.X, q.Y);
        if (step <= 0) return q;
        double a = Math.Atan2(v.Y, v.X) * 180 / Math.PI, k = Math.Round(a / step) * step;
        if (Math.Abs(a - k) > polarTol) return q;
        var u = new P2(Math.Cos(k * Math.PI / 180), Math.Sin(k * Math.PI / 180));
        return from + u * v.Dot(u);
    }

    /// <summary>Hapi (F9): distanca nga pika bazë e rrumbullakuar, p.sh. çdo 5 cm.</summary>
    public static P2 Step(P2 from, P2 q, double step)
    {
        var v = q - from;
        if (step <= 0) return q;
        if (Math.Abs(v.X) < 1e-6 || Math.Abs(v.Y) < 1e-6) { double L = Math.Round(v.Len / step) * step; return v.Len < 1e-9 ? q : from + v.Unit * L; }
        return from + new P2(Math.Round(v.X / step) * step, Math.Round(v.Y / step) * step);
    }

    /// <summary>
    /// Kutia pranë mausit, në cm: "20" (sipas drejtimit të kursorit), "12,5" ose "12.5" (dhjetore), "20&lt;45" (distanca dhe këndi),
    /// "20;-15" ose "@20;-15" (dx dhe dy). Null kur teksti nuk lexohet.
    /// </summary>
    public static P2? Typed(string text, P2 dir)
    {
        text = text.Trim().TrimStart('@').Replace(" ", "");
        static double? N(string s) => double.TryParse(s.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : null;
        foreach (var sep in new[] { '<', ';' })
        {
            if (!text.Contains(sep)) continue;
            var k = text.Split(sep);
            if (k.Length != 2 || N(k[0]) is not { } a || N(k[1]) is not { } b) return null;
            return sep == ';' ? new P2(a * 10, b * 10) : new P2(Math.Cos(b * Math.PI / 180), Math.Sin(b * Math.PI / 180)) * (a * 10);
        }
        if (N(text) is not { } d) return null;
        return (dir.Len < 1e-9 ? new P2(1, 0) : dir.Unit) * (d * 10);
    }
}
