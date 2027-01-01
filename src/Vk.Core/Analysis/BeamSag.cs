using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>
/// Ulja e një hapësire kundrejt mbështetjeve: vlera dhe kufiri (mm), drita e llogaritjes (te konsoli dalja), ku është më e madhja (0–1 e dritës), sa ngrihet
/// kallëpi (mm; 0 = nuk duhet) dhe gjerësia e soletës që punon me traun (mm). After = pjesa që vjen pas ndërtimit të mureve ndarëse dhe kufiri i saj
/// (0 = nuk kontrollohet).
/// </summary>
public sealed record BeamSagResult(double Mm, double L, bool Tip, double At, double Uncracked, double Limit, double Camber, double Flange, double After = 0, double AfterLimit = 0)
{
    /// <summary>Ajo që mbetet mbi kallëpin e ngritur.</summary>
    public double Net => Mm - Camber;
    public bool Ok => Net <= Limit + 0.05;
    /// <summary>Muret ndarëse: ngritja e kallëpit nuk i ndihmon, sepse ulja pas ndërtimit të tyre mbetet e njëjtë.</summary>
    public bool WallsOk => AfterLimit <= 0 || After <= AfterLimit + 0.05;
}

/// <summary>
/// Ulja e traut nën G + ψ2·Q (EC2 7.4.3): kurbatura e çdo vendi nga seksioni i paplasaritur dhe ai i plasaritur, ζ = 1 − 0.5·(Mcr/M)², moduli i
/// betonit me zvarritjen Ecm/(1 + φ), tkurrja, dhe hekuri që është vërtet aty. Kurbatura integrohet dy herë mes mbështetjeve. Ku tërhiqet poshtë,
/// soleta e trupëzuar punon bashkë me traun (beff, 5.3.2.1; te travetat vetëm shtresa). Mbështetjet merren pa ulje: trau mbi tra matet kundrejt traut që e mban.
/// Mbi kufirin kallëpi ngrihet në mes, të paktën 1 cm dhe jo më shumë se vetë kufiri (7.4.1(4)); kur nuk mjafton, trau nuk kalon.
/// Muret ndarëse ndërtohen kur trau ka marrë vetëm peshën vetjake dhe një pjesë të zvarritjes: ajo që ulet më pas krahasohet me L/500 (7.4.1(5)).
/// </summary>
public static class BeamSag
{
    /// <summary>Ulja e hapësirës; null kur s'ka moment nga G + ψ2·Q, ose kur trau thyhet pa mbështetje.</summary>
    /// <param name="own">Shufrat gjatësore të hapësirës (pa ato të pjesës fqinje).</param>
    public static BeamSagResult? Of(VkProject p, BeamLine ln, BeamSpan sp, IEnumerable<RebarSet> own, double cover, Urim r)
    {
        r = r.Of(ln.Elements);
        if (sp.Left is { Kind: SupportKind.Knee } || sp.Right is { Kind: SupportKind.Knee } || sp.Left is null && sp.Right is null || sp.El.Ground is not null || sp.Ln < 300 || r.BeamSagLimit <= 0) return null;
        if (Integrate(p, ln, sp, own, cover, r) is not { } g) return null; int n = g.S.Length; double l = g.S[^1] - g.S[0], lim = (sp.Cantilever ? 2 : 1) * l / r.BeamSagLimit, late = r.BeamSagWalls > 0 && Storey(p, ln, sp) ? (sp.Cantilever ? 2 : 1) * l / r.BeamSagWalls : 0, wide = g.Fl.Sum(x => x.W);
        double Up(double mm) => mm <= lim + 0.05 || !r.BeamCamber ? 0 : Math.Min(Math.Max(10, Num.Up(mm - lim, 5)), Math.Floor(lim / 5) * 5);
        // gjendja kur ndërtohen muret: vetëm pesha vetjake, me pjesën e zvarritjes që ka ndodhur dhe pa tkurrjen
        var was = late > 0 ? Integrate(p, ln, sp, own, cover, r, true, g.Fl) : null; if (was is null) late = 0;
        if (!sp.Cantilever)
        {
            double after = 0; if (was is not null) for (int i = 0; i < n; i++) { double t = (g.S[i] - g.S[0]) / l; after = Math.Max(after, g.Y[^1] * t - g.Y[i] - (was.Y[^1] * t - was.Y[i])); }
            // drejtëza mes dy mbështetjeve
            double best = 0, bare = 0; int at = 0; for (int i = 0; i < n; i++) { double t = (g.S[i] - g.S[0]) / l, y = g.Y[^1] * t - g.Y[i], z = g.Z[^1] * t - g.Z[i]; if (y > best) { best = y; at = i; } bare = Math.Max(bare, z); }
            return new(best, l, false, (g.S[at] - g.S[0]) / l, bare, lim, Up(best), wide, after, late);
        }
        // konsoli: rrënja rrotullohet bashkë me hapësirën fqinje; kur ajo e ngre majën, ndihma nuk merret
        bool left = sp.Left is null; var root = (left ? sp.Right : sp.Left)!; double turn = 0, more = 0; var by = ln.Spans.FirstOrDefault(o => o != sp && (left ? o.Left : o.Right) == root);
        if (by is { Cantilever: false } && by.Left!.Kind != SupportKind.Knee && by.Right!.Kind != SupportKind.Knee && Integrate(p, ln, by, ln.Rebar, cover, r) is { } o1)
        {
            double lb = o1.S[^1] - o1.S[0], chord = o1.Y[^1] / lb, now = left ? o1.Dy[0] - chord : chord - o1.Dy[^1]; turn = Math.Max(0, now);
            if (was is not null && Integrate(p, ln, by, ln.Rebar, cover, r, true, o1.Fl) is { } o0) more = Math.Max(0, now - (left ? o0.Dy[0] - o0.Y[^1] / lb : o0.Y[^1] / lb - o0.Dy[^1]));
        }
        double End(Curve c) => left ? Back(c) : -c.Y[^1]; double tip = Math.Max(0, End(g) + turn * l); return new(tip, l, true, left ? 0 : 1, 0, lim, Up(tip), wide, was is null ? 0 : Math.Max(0, End(g) - End(was) + more * l), late);
    }

    /// <summary>Mbi traun ka kat (kolonë ose mur që ngrihet mbi të njëjtën kuotë, deri 12 m larg): aty mund të ketë mure ndarëse. Tarraca nuk ka.</summary>
    static bool Storey(VkProject p, BeamLine ln, BeamSpan sp)
    {
        var c = ln.A + ln.U * sp.Plane(sp.Mid, 0).X; double z = sp.TopAt(sp.Mid);
        return p.Elements.Any(e => e.Cat is Cat.Column or Cat.Wall && Math.Max(e.P1.Z, e.P2.Z) + (e.Cat == Cat.Wall ? e.H : 0) > z + 1500 && Math.Min(e.P1.Z, e.P2.Z) < z + 600 && ((e.P1.XY + e.P2.XY) / 2 - c).Len < 12000);
    }

    /// <summary>Ulja e majës kur rrënja është te fundi (djathtas): integrimi nis nga ana tjetër.</summary>
    static double Back(Curve g) { int n = g.S.Length; double dy = 0, y = 0; for (int i = n - 1; i > 0; i--) { double h = g.S[i] - g.S[i - 1]; y += dy * h + (2 * g.K[i] + g.K[i - 1]) / 6 * h * h; dy += (g.K[i] + g.K[i - 1]) / 2 * h; } return -y; }

    /// <summary>Kurbatura K (1/mm, pozitive kur tërhiqet poshtë), pjerrësia dhe zhvendosja nga fillimi me pjerrësi zero; Z = zhvendosja e seksionit pa plasaritje.</summary>
    sealed record Curve(double[] S, double[] K, double[] Dy, double[] Y, double[] Z, List<(double W, double H)> Fl);

    static Curve? Integrate(VkProject p, BeamLine ln, BeamSpan sp, IEnumerable<RebarSet> own, double cover, Urim r, bool built = false, List<(double W, double H)>? flange = null)
    {
        double a = sp.Face0 - (sp.Left is { } l ? Math.Min(sp.H, l.W) / 2 : 0), b = sp.Face1 + (sp.Right is { } q ? Math.Min(sp.H, q.W) / 2 : 0); if (Moment(ln, sp, a, b, built) is not { } m) return null; double? phi = built ? r.BeamCreep * r.BeamSagDone / 100 : null, cs = built ? 0 : null;
        var bars = BeamCurve.Of(ln, sp, own, cover, r, 100); if (bars.Count < 2) return null; var fl = flange ?? Flange(p, ln, sp, r); int n = Math.Max(20, (int)Math.Ceiling((b - a) / 100)); var s = new double[n + 1]; var k = new double[n + 1]; var k1 = new double[n + 1]; int j = 0;
        for (int i = 0; i <= n; i++) { s[i] = a + (b - a) * i / n; while (j + 1 < bars.Count && bars[j + 1].S <= s[i]) j++; var x = bars[j]; (k[i], k1[i]) = Bend(m(s[i]), sp.B, sp.H, x.Bot, x.Top, cover, r, fl, phi, cs); }
        var dy = new double[n + 1]; var y = new double[n + 1]; var z = new double[n + 1]; double dz = 0;
        for (int i = 1; i <= n; i++)
        {
            double h = s[i] - s[i - 1]; y[i] = y[i - 1] + dy[i - 1] * h + (2 * k[i - 1] + k[i]) / 6 * h * h; dy[i] = dy[i - 1] + (k[i - 1] + k[i]) / 2 * h;
            z[i] = z[i - 1] + dz * h + (2 * k1[i - 1] + k1[i]) / 6 * h * h; dz += (k1[i - 1] + k1[i]) / 2 * h;
        }
        return new(s, k, dy, y, z, fl);
    }

    /// <summary>Pjesa e soletës në çdo anë që shtypet bashkë me traun: gjerësia beff,i = min(0.2·bi + 0.1·l0; 0.2·l0; bi) dhe trashësia (EC2 5.3.2.1).</summary>
    static List<(double W, double H)> Flange(VkProject p, BeamLine ln, BeamSpan sp, Urim r)
    {
        var res = new List<(double, double)>(); if (sp.Cantilever || sp.Sloped) return res; double l0 = ((sp.Left!.S > ln.S0 + 1 && sp.I > 0 ? 1 : 0) + (sp.I < ln.Spans.Count - 1 ? 1 : 0)) switch { 2 => 0.7, 1 => 0.85, _ => 1.0 } * sp.Ln, far = 6000, top = sp.TopAt(sp.Mid);
        var c = ln.A + ln.U * sp.Plane(sp.Mid, 0).X; var n = ln.U.Perp; P2 lo = new(Math.Min(c.X - Math.Abs(n.X) * far, c.X), Math.Min(c.Y - Math.Abs(n.Y) * far, c.Y)), hi = new(c.X + Math.Abs(n.X) * far, c.Y + Math.Abs(n.Y) * far);
        bool Near(IEnumerable<P2> o) { double x0 = o.Min(q => q.X), x1 = o.Max(q => q.X), y0 = o.Min(q => q.Y), y1 = o.Max(q => q.Y); return x0 <= hi.X && x1 >= lo.X && y0 <= hi.Y && y1 >= lo.Y; }
        var slabs = p.Of(Cat.Slab).Where(s => s.Outline.Count > 2 && Math.Abs(s.Outline.Max(q => q.Z) - top) <= 50).Select(s => (E: s, O: s.Outline.Select(q => q.XY).ToList())).Where(s => Near(s.O)).ToList(); if (slabs.Count == 0) return res;
        var beams = p.Of(Cat.Beam).Where(e => e != sp.El && !ln.Elements.Contains(e) && e.B > 0 && Math.Abs(Math.Max(e.P1.Z, e.P2.Z) - top) <= 600 && Near(new[] { e.P1.XY, e.P2.XY })).ToList();
        foreach (int side in new[] { 1, -1 })
        {
            (Element E, List<P2> O)? On(double v) { var q = c + n * (side * v); foreach (var s in slabs) if (Geo.Inside(s.O, q) && !s.E.Holes.Any(h => Geo.Inside(h.Select(z => z.XY).ToList(), q))) return s; return null; }
            double v0 = sp.B / 2; if (On(v0 + 50) is not { } sl) continue; double t = sl.E.B > 0 ? sl.E.B : r.DefaultSlab, hf = PlanSheet.KindOf(sl.E) == SlabKind.Solid ? t : Math.Min(t, r.WithJoist(sl.E.Joist).JoistTopping), v = v0, clear = 0;
            while (v < far && On(v + 50) is not null && !beams.Any(e => Geo.DistToSeg(c + n * (side * (v + 50)), e.P1.XY, e.P2.XY) < e.B / 2)) v += 100; clear = v - v0;
            // bi = gjysma e dritës deri te trau tjetër; te skaji i lirë gjithë dalja
            double bi = beams.Any(e => Geo.DistToSeg(c + n * (side * (v + 50)), e.P1.XY, e.P2.XY) < e.B / 2) ? clear / 2 : clear, w = Math.Min(Math.Min(0.2 * bi + 0.1 * l0, 0.2 * l0), bi); if (w > 25 && hf > 1) res.Add((w, Math.Min(hf, sp.H)));
        }
        return res;
    }

    /// <summary>Kurbatura nën momentin m (kNm): e plota (plasaritja, zvarritja, tkurrja) dhe ajo elastike e seksionit të paplasaritur pa zvarritje.</summary>
    internal static (double K, double Elastic) Bend(double m, double b, double h, double bot, double top, double cover, Urim r, IReadOnlyList<(double W, double H)>? flange = null, double? creep = null, double? shrink = null)
    {
        double ecm = StructModel.Ecm(r.Concrete ?? "C30/37"), i0 = b * h * h * h / 12, mm = Math.Abs(m) * 1e6, el = m * 1e6 / (ecm * i0); if (mm < 1) return (0, 0);
        double ec = ecm / (1 + (creep ?? r.BeamCreep)), ae = 200000 / ec, d2 = cover + r.StirrupDia + 10, d = h - d2, As = m > 0 ? bot : top, ac = m > 0 ? top : bot;
        // seksioni i paplasaritur me hekurin
        var fl = m > 0 && flange is not null ? flange : Array.Empty<(double W, double H)>(); double area = b * h + (ae - 1) * (As + ac) + fl.Sum(f => f.W * f.H), c = (b * h * h / 2 + (ae - 1) * (As * d + ac * d2) + fl.Sum(f => f.W * f.H * f.H / 2)) / area;
        double i1 = i0 + b * h * (c - h / 2) * (c - h / 2) + (ae - 1) * (As * (d - c) * (d - c) + ac * (c - d2) * (c - d2)) + fl.Sum(f => f.W * f.H * (f.H * f.H / 12 + (c - f.H / 2) * (c - f.H / 2)));
        double mcr = Eurocode.Fctm(r.Fck) * i1 / (h - c), cs = (shrink ?? r.BeamShrink) * 1e-3 * ae, s1 = As * (d - c) - ac * (c - d2), k1 = mm / (ec * i1) + Math.Max(0, cs * s1 / i1), k = k1;
        if (mm > mcr && As > 1)
        {
            // boshti asnjanës i seksionit të plasaritur: b·x²/2 + soleta + (αe − 1)·As2·(x − d2) = αe·As·(d − x)
            double Net(double q) => b * q * q / 2 + fl.Sum(f => f.W * (q < f.H ? q * q / 2 : f.H * (q - f.H / 2))) + (ae - 1) * ac * (q - d2) - ae * As * (d - q); double lo = 0, hi = d; for (int i = 0; i < 40; i++) { double q = (lo + hi) / 2; if (Net(q) > 0) hi = q; else lo = q; }
            double x = (lo + hi) / 2, i2 = b * x * x * x / 3 + fl.Sum(f => x < f.H ? f.W * x * x * x / 3 : f.W * f.H * (f.H * f.H / 12 + (x - f.H / 2) * (x - f.H / 2))) + ae * As * (d - x) * (d - x) + (ae - 1) * ac * (x - d2) * (x - d2), s2 = As * (d - x) - ac * (x - d2);
            double z = 1 - 0.5 * mcr / mm * (mcr / mm); k = z * (mm / (ec * i2) + Math.Max(0, cs * s2 / i2)) + (1 - z) * k1;
        }
        return (Math.Sign(m) * k, el);
    }

    /// <summary>Momenti nga G + ψ2·Q, ose vetëm nga pesha vetjake (kNm, pozitiv kur tërhiqet poshtë), te çdo vend i hapësirës; null kur nuk dihet kudo.</summary>
    internal static Func<double, double>? Moment(BeamLine ln, BeamSpan sp, double a, double b, bool built = false)
    {
        var l = new List<(double S, double M)>(); bool est = sp.Req.Est;
        foreach (var e in ln.Elements)
        {
            if ((est ? e.Gravity : e.Req?.Beam) is not { } d || (built ? d.Own : d.Mq) is not { Length: > 1 } mq) continue; double s0 = ln.SOf(e.P1), s1 = ln.SOf(e.P2), len = e.Path is { Count: > 2 } ? d.S.Max() : (e.P2 - e.P1).XY.Len; if (len < 1) continue;
            var s = d.S.Select(x => s0 + (s1 - s0) * x / len).ToArray(); if (s.Max() < a + 1 || s.Min() > b - 1) continue; for (int i = 0; i < s.Length; i++) l.Add((s[i], mq[i]));
        }
        l = l.OrderBy(x => x.S).ToList(); if (l.Count < 2 || l[0].S > a + 400 || l[^1].S < b - 400) return null;
        for (int i = 1; i < l.Count; i++) if (l[i].S - l[i - 1].S > 2500 && l[i].S > a && l[i - 1].S < b) return null; var o = l.ToArray();
        return x =>
        {
            if (x <= o[0].S) return o[0].M; if (x >= o[^1].S) return o[^1].M; int lo = 0, hi = o.Length - 1; while (hi - lo > 1) { int c = (lo + hi) / 2; if (o[c].S <= x) lo = c; else hi = c; }
            double w = o[hi].S - o[lo].S; return w < 1e-6 ? (o[lo].M + o[hi].M) / 2 : o[lo].M + (o[hi].M - o[lo].M) * (x - o[lo].S) / w;
        };
    }
}
