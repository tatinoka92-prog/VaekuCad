using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>Një lloj shufre në prerje: ku është, sa dhe çfarë shufrash, dhe si duket (vija dhe pika në koordinatat e prerjes, mm).</summary>
public sealed class CutRun
{
    /// <summary>Çelësi i pjesës që e fik (<see cref="CutPage.BarsSlab"/> …).</summary>
    public required string Part { get; init; }
    /// <summary>"T2 · poshtë", "soleta S20 · rrjeta sipër".</summary>
    public required string Where { get; init; }
    public required string Spec { get; set; }
    /// <summary>Gjatësia e shufrave (cm), "" kur ndryshojnë ose nuk dihet.</summary>
    public string Len { get; set; } = "";
    internal SortedSet<double> Lens { get; } = new();
    public bool Stirrup { get; init; }
    public int Nr { get; set; }
    public List<(P2 A, P2 B, double Dia)> Lines { get; } = new();
    public List<(P2 C, double Dia)> Dots { get; } = new();
    internal string Key => $"{Part}|{Where}|{Spec}|{Len}";
    /// <summary>I njëjti hekur me numër të vetin: vijat dhe pikat janë të përbashkëta.</summary>
    internal CutRun Copy() => (CutRun)MemberwiseClone();
}

/// <summary>
/// Hekuri i elementeve që pret vija, nga i njëjti armim si fletët K-B, K-K, K-M, K-S: shufra që e kalon rrafshin është pikë, ajo që shkon
/// përgjatë tij është vijë (vetëm më e afërta), stafa duket e plotë kur është paralel me rrafshin dhe si vijë kur është pingul.
/// </summary>
public static class CutBars
{
    /// <summary>Sinusi i këndit ku shufra quhet "përgjatë" rrafshit (10°).</summary>
    const double Along = 0.17;

    /// <param name="ds">Projektimet e objektit: të njëjtat për çdo prerje dhe fletë, derisa modeli të ndryshojë.</param>
    public static List<CutRun> Of(VkProject p, Urim r, CutModel m, Box? window = null, Edit.BarDesigns? ds = null) => (ds is { } d && ReferenceEquals(d.P, p) ? d : new(p, r)).Runs(m, window ?? new Box(-1e9, -1e9, 1e9, 1e9));

    internal static List<CutRun> Make(Edit.BarDesigns ds, CutModel m, Box win)
    {
        var (p, r) = (ds.P, ds.R); var runs = new Dictionary<string, CutRun>();
        var cut = m.Pieces.Where(x => x.Box.Overlaps(win, 0)).ToList(); if (cut.Count == 0) return new();
        CutRun Run(string part, string where, string spec, bool stirrup = false, string len = "")
        {
            var x = new CutRun { Part = part, Where = where, Spec = spec, Stirrup = stirrup, Len = len };
            if (!runs.TryGetValue(x.Key, out var y)) runs[x.Key] = y = x; return y;
        }
        Slabs(ds, m, cut, win, Run);
        Beams0(p, r, cut, Run);
        Columns0(p, r, cut, Run);
        Walls0(p, r, cut, Run);
        Others(ds, cut, Run);
        var con = Region2.Of(m.Concrete);
        foreach (var x in runs.Values)
        {
            var l = x.Lines.Select(s => Trim(s, m, win)).Where(s => s is not null).SelectMany(s => Inside(s!.Value, con)).ToList(); x.Lines.Clear();
            foreach (var g in l.GroupBy(s => s.Dia)) x.Lines.AddRange(Join(g.Select(s => (s.A, s.B)).ToList()).Select(s => (s.A, s.B, g.Key)));
            var d = x.Dots.Where(q => win.Contains(q.C) && con.Has(q.C)).GroupBy(q => (Math.Round(q.C.X / 4), Math.Round(q.C.Y / 4))).Select(g => g.First()).ToList(); x.Dots.Clear(); x.Dots.AddRange(d);
        }
        var res = runs.Values.Where(x => x.Lines.Count + x.Dots.Count > 0).ToList(); for (int i = 0; i < res.Count; i++) { res[i].Nr = i + 1; if (res[i].Lens.Count > 0) res[i].Len = res[i].Lens.Count > 3 ? $"{Cm(res[i].Lens.Min)} ÷ {Cm(res[i].Lens.Max)}" : string.Join(" / ", res[i].Lens.Select(Cm).Distinct()); }
        return res;
    }

    static (P2 A, P2 B, double Dia)? Trim((P2 A, P2 B, double Dia) s, CutModel m, Box w)
    {
        double t0 = 0, t1 = 1; var d = s.B - s.A;
        foreach (var (v, k) in new[] { (s.A.X - w.MinX, d.X), (w.MaxX - s.A.X, -d.X), (s.A.Y - w.MinY, d.Y), (w.MaxY - s.A.Y, -d.Y) })
        {
            if (Math.Abs(k) < 1e-9) { if (v < 0) return null; continue; }
            double t = -v / k; if (k > 0) t0 = Math.Max(t0, t); else t1 = Math.Min(t1, t);
        }
        return t1 - t0 < 1e-9 || (t1 - t0) * d.Len < 1 ? null : (s.A + d * t0, s.A + d * t1, s.Dia);
    }

    /// <summary>Vetëm pjesa e shufrës brenda betonit që pret vija: shufra e një muri pjerrtas del nga rrafshi bashkë me të.</summary>
    static IEnumerable<(P2 A, P2 B, double Dia)> Inside((P2 A, P2 B, double Dia) s, Region2.Set con)
    {
        var d = s.B - s.A; var ts = new List<double> { 0, 1 }; var b = Geo.BoundsOf(new[] { s.A, s.B }).Inflate(1);
        foreach (var (p, q) in con.Segs)
        {
            if (Math.Min(p.X, q.X) > b.MaxX || Math.Max(p.X, q.X) < b.MinX || Math.Min(p.Y, q.Y) > b.MaxY || Math.Max(p.Y, q.Y) < b.MinY) continue;
            double den = d.Cross(q - p); if (Math.Abs(den) < 1e-9) continue; double t = (p - s.A).Cross(q - p) / den, w = (p - s.A).Cross(d) / den; if (t > 0 && t < 1 && w > -1e-6 && w < 1 + 1e-6) ts.Add(t);
        }
        ts.Sort(); for (int i = 1; i < ts.Count; i++) if ((ts[i] - ts[i - 1]) * d.Len > 5 && con.Has(s.A + d * ((ts[i] + ts[i - 1]) / 2))) yield return (s.A + d * ts[i - 1], s.A + d * ts[i], s.Dia);
    }

    /// <summary>Copat e së njëjtës vijë (mbivendosjet, faqja para dhe ajo pas) bëhen një.</summary>
    static List<(P2 A, P2 B)> Join(List<(P2 A, P2 B)> l)
    {
        var res = new List<(P2 A, P2 B)>();
        foreach (var g in l.Select(s => { var u = (s.B - s.A).Unit; if (u.X < -1e-6 || Math.Abs(u.X) <= 1e-6 && u.Y < 0) u = u * -1; return (s, u); }).GroupBy(x => (Math.Round(x.u.X, 2), Math.Round(x.u.Y, 2), Math.Round(x.u.Cross(x.s.A) / 3))))
        {
            var u = g.First().u; var at = u.Perp * u.Cross(g.First().s.A); var iv = g.Select(x => (A: Math.Min(x.s.A.Dot(u), x.s.B.Dot(u)), B: Math.Max(x.s.A.Dot(u), x.s.B.Dot(u)))).OrderBy(x => x.A).ToList(); var cur = iv[0];
            foreach (var x in iv.Skip(1)) if (x.A <= cur.B + 1) cur.B = Math.Max(cur.B, x.B); else { res.Add((at + u * cur.A, at + u * cur.B)); cur = x; }
            res.Add((at + u * cur.A, at + u * cur.B));
        }
        return res;
    }

    // ================================================================= një bashkësi shufrash

    /// <summary>Çfarë jep një bashkësi: vijat, pikat dhe a është stafë e parë përballë.</summary>
    sealed class Seen { public readonly List<(P2 A, P2 B)> Lines = new(); public readonly List<P2> Dots = new(); public bool Any => Lines.Count + Dots.Count > 0; }

    static List<P3> Curve(RebarSet x, int k, Urim r)
    {
        var cv = x.CurveAt(k); if (x.Shape != "C" || cv.Count != 2) return cv;
        double z = cv[0].Z; return Math.Abs(cv[1].Z - z) > 1 ? cv : Hoop.TiePath(cv[0].XY, cv[1].XY, 14, r.StirrupHook((int)x.Dia)).Select(q => new P3(q.X, q.Y, z)).ToList();
    }

    /// <param name="deep">Sa larg rrafshit (mm) mund të jetë shufra që shkon përgjatë tij: gjerësia e elementit.</param>
    static Seen See(RebarSet x, CutLeg leg, double deep, Urim r)
    {
        var res = new Seen(); if (x.Curve.Count < 2) return res; double lim = Math.Max(deep, x.Spacing * 0.55) + 5, near = Math.Max(30, x.Spacing * 0.55 + 5);
        bool hoop = x.Role == BarRole.Stirrup; double best = double.MaxValue; List<P2>? face = null; var one = new Dictionary<(double, double, double, double), (double D, P2 A, P2 B)>();
        bool Within(double s) => s > leg.S0 - 1 && s < leg.S0 + leg.L + 1;
        for (int k = 0; k < Math.Max(1, x.Count); k++)
        {
            var v = Curve(x, k, r).Select(q => { var l = leg.Local(q.XY); return (P: new P2(l.X, q.Z), D: l.Y); }).ToList();
            double d0 = v.Min(q => q.D), d1 = v.Max(q => q.D); if (d0 > lim || d1 < -lim) continue;
            if (hoop)
            {
                var b = Geo.BoundsOf(v.Select(q => q.P)); if (!Within(b.Center.X)) continue;
                if (d1 - d0 <= 60)
                {
                    // përballë: vetëm stafa më e afërt
                    double dm = Math.Abs((d0 + d1) / 2); if (dm > near || dm >= best - 1) continue; best = dm; face = v.Select(q => q.P).ToList();
                    if (x.Shape != "C" && (face[0] - face[^1]).Len > 1) face.Add(face[0]);
                    continue;
                }
                if (d0 > 20 || d1 < -20) continue;
                if (b.H <= 60 && b.W > 20) res.Lines.Add((new P2(b.MinX, b.Center.Y), new P2(b.MaxX, b.Center.Y)));
                else if (b.W <= 60 && b.H > 20) res.Lines.Add((new P2(b.Center.X, b.MinY), new P2(b.Center.X, b.MaxY)));
                else if (b.W > 20 && b.H > 20 && Math.Abs((d0 + d1) / 2) < Math.Min(best, near)) { best = Math.Abs((d0 + d1) / 2); face = new() { b.Min, new(b.MaxX, b.MinY), b.Max, new(b.MinX, b.MaxY), b.Min }; }
                continue;
            }
            for (int i = 1; i < v.Count; i++)
            {
                var a = v[i - 1]; var c = v[i]; double dd = c.D - a.D, len = Math.Sqrt((c.P - a.P).Dot(c.P - a.P) + dd * dd); if (len < 1) continue;
                if (Math.Abs(dd) >= Along * len)
                {
                    if (a.D > 0 == c.D > 0) continue; var q = a.P + (c.P - a.P) * (-a.D / dd); if (Within(q.X)) res.Dots.Add(q); continue;
                }
                double dm = Math.Abs((a.D + c.D) / 2); if (dm > lim) continue; var (p, w) = a.P.X < c.P.X || a.P.X == c.P.X && a.P.Y < c.P.Y ? (a.P, c.P) : (c.P, a.P);
                if (!Within((p.X + w.X) / 2) && !(p.X < leg.S0 && w.X > leg.S0 + leg.L)) { if (w.X < leg.S0 || p.X > leg.S0 + leg.L) continue; }
                var key = (Math.Round(p.X / 5), Math.Round(p.Y / 5), Math.Round(w.X / 5), Math.Round(w.Y / 5)); if (!one.TryGetValue(key, out var old) || dm < old.D) one[key] = (dm, p, w);
            }
        }
        if (face is not null) for (int i = 1; i < face.Count; i++) res.Lines.Add((face[i - 1], face[i]));
        foreach (var o in one.Values)
        {
            var (a, b) = (o.A, o.B); if (Math.Abs(b.X - a.X) > 1) { P2 At(double s) => a + (b - a) * ((s - a.X) / (b.X - a.X)); double s0 = Math.Max(a.X, leg.S0), s1 = Math.Min(b.X, leg.S0 + leg.L); if (s1 - s0 < 1) continue; (a, b) = (At(s0), At(s1)); }
            res.Lines.Add((a, b));
        }
        return res;
    }

    static string D(double dia) => $"Ø{Num.F(dia, "0")}";
    static string Bars(IEnumerable<(double Dia, int N)> l) => string.Join(" + ", l.GroupBy(x => x.Dia).OrderByDescending(g => g.Key).Select(g => $"{g.Sum(x => x.N)}{D(g.Key)}"));
    /// <summary>"Ø8/10-20": hapat e ndryshëm të së njëjtës stafë.</summary>
    static string Steps(IEnumerable<RebarSet> l)
    {
        var a = l.Where(x => x.Spacing > 0).ToList(); if (a.Count == 0) return l.Any() ? D(l.First().Dia) : "";
        double dia = a.GroupBy(x => x.Dia).OrderByDescending(g => g.Sum(x => x.Count)).First().Key; var st = a.Where(x => x.Dia == dia).Select(x => Num.Cm5(x.Spacing)).Distinct().OrderBy(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        return $"{D(dia)}/{(st.Count > 2 ? st[0] + "-" + st[^1] : string.Join("-", st))}";
    }
    static string Cm(double mm) => Num.F(Num.Round(mm / 10, 1), "0");

    static void Put(CutRun run, Seen s, double dia) { foreach (var (a, b) in s.Lines) run.Lines.Add((a, b, dia)); foreach (var q in s.Dots) run.Dots.Add((q, dia)); }

    delegate CutRun Runs(string part, string where, string spec, bool stirrup = false, string len = "");

    // ================================================================= trarët, kolonat, muret

    static void Beams0(VkProject p, Urim r, List<CutBody> cut, Runs run)
    {
        var ids = cut.Where(x => x.E.Cat == Cat.Beam).GroupBy(x => x.E.Id).ToDictionary(g => g.Key, g => g.ToList()); if (ids.Count == 0) return;
        var lines = Beams.Lines(p); Beams.Group(lines);
        foreach (var ln in lines.Where(l => l.Elements.Any(e => ids.ContainsKey(e.Id))))
        {
            string part = ln.Elements.Any(e => Footings.IsTie(e) || Footings.IsRib(e)) ? CutPage.BarsFound : CutPage.BarsBeam, mark = ln.Mark.Length > 0 ? ln.Mark : ln.Elements[0].Mark;
            var sets = ln.Elements.SelectMany(e => e.Rebar).Distinct().ToList(); var bodies = ln.Elements.SelectMany(e => ids.GetValueOrDefault(e.Id) ?? new()).ToList();
            foreach (var g in bodies.GroupBy(b => (b.Leg, b.Across)))
            {
                double wide = g.Max(b => b.E.B > 0 ? b.E.B : 300); var box = Box.Empty; foreach (var b in g) box.Add(b.Box); var hoops = new List<(RebarSet S, Seen V)>();
                var dots = new List<(string Zone, double Dia, P2 C, double L)>();
                foreach (var x in sets)
                {
                    var v = See(x, g.Key.Leg, wide, r); if (!v.Any) continue;
                    if (x.Role == BarRole.Stirrup) { hoops.Add((x, v)); continue; }
                    if (g.Key.Across)
                    {
                        foreach (var q in v.Dots)
                        {
                            var own = g.Select(b => b.Box).OrderBy(b => (b.Center - q).Len).First(); double t = (q.Y - own.MinY) / Math.Max(1, own.H);
                            dots.Add((t > 0.66 ? "sipër" : t < 0.34 ? "poshtë" : "anash", x.Dia, q, x.BarLength));
                        }
                        // këmbët e shufrave te skaji: vija
                        if (v.Lines.Count > 0 && v.Dots.Count > 0) { var rl = run(part, $"{mark} · skaji", $"{x.Count}{D(x.Dia)}"); foreach (var (a, b) in v.Lines) rl.Lines.Add((a, b, x.Dia)); }
                        continue;
                    }
                    var zb = v.Lines.Count > 0 ? v.Lines.OrderByDescending(s => (s.B - s.A).Len).First() : (A: v.Dots[0], B: v.Dots[0]); double tz = ((zb.A.Y + zb.B.Y) / 2 - box.MinY) / Math.Max(1, box.H);
                    Put(run(part, $"{mark} · {(tz > 0.66 ? "sipër" : tz < 0.34 ? "poshtë" : "anash")}", $"{x.Count}{D(x.Dia)}", false, Cm(x.BarLength)), v, x.Dia);
                }
                foreach (var z in dots.GroupBy(d => (d.Zone, Beam: g.Select((b, i) => (i, L: (b.Box.Center - d.C).Len)).OrderBy(b => b.L).First().i)))
                {
                    var rr = run(part, $"{mark} · {z.Key.Zone}", Bars(z.GroupBy(d => (d.Dia, Math.Round(d.C.X / 8), Math.Round(d.C.Y / 8))).Select(d => (d.Key.Dia, 1)))); foreach (var d in z) { rr.Dots.Add((d.C, d.Dia)); rr.Lens.Add(Num.Round(d.L, 10)); }
                }
                if (hoops.Count > 0)
                {
                    var rs = run(part, $"{mark} · stafa", Steps(hoops.Select(h => h.S)), true); foreach (var (s, v) in hoops) { Put(rs, v, s.Dia); if (s.Shape != "C") rs.Lens.Add(Num.Round(s.BarLength, 10)); }
                }
            }
        }
    }

    static void Columns0(VkProject p, Urim r, List<CutBody> cut, Runs run)
    {
        var ids = cut.Where(x => x.E.Cat == Cat.Column && !PileDesign.IsPile(x.E)).GroupBy(x => x.E.Id).ToDictionary(g => g.Key, g => g.ToList()); if (ids.Count == 0) return;
        var stacks = Columns.Stacks(p, r); Columns.Group(stacks);
        foreach (var st in stacks)
            foreach (var t in st.Storeys)
            {
                if (!ids.TryGetValue(t.Col.Id, out var bodies)) continue; var leg = bodies[0].Leg; double wide = Math.Max(t.B, t.H); string mark = st.Mark.Length > 0 ? st.Mark : t.Col.Mark;
                if (t.Long.Count > 0)
                {
                    var rl = run(CutPage.BarsColumn, $"{mark} · vertikale", Bars(t.Main.Select(x => (x.Dia, x.Count)))); foreach (var x in t.Long) Put(rl, See(x, leg, wide, r), x.Dia); foreach (var x in t.Main) rl.Lens.Add(Num.Round(x.BarLength, 10));
                }
                if (t.Stirrups.Count > 0)
                {
                    var rs = run(CutPage.BarsColumn, $"{mark} · stafa", Steps(t.Stirrups), true); foreach (var x in t.Stirrups) { Put(rs, See(x, leg, wide, r), x.Dia); if (x.Shape != "C") rs.Lens.Add(Num.Round(x.BarLength, 10)); }
                }
            }
    }

    static void Walls0(VkProject p, Urim r, List<CutBody> cut, Runs run)
    {
        var ids = cut.Where(x => x.E.Cat == Cat.Wall).GroupBy(x => x.E.Id).ToDictionary(g => g.Key, g => g.ToList()); if (ids.Count == 0) return;
        foreach (var st in Walls.Build(p, r, pools: false).Stacks)
            foreach (var t in st.Storeys)
            {
                var bodies = t.Els.SelectMany(e => ids.GetValueOrDefault(e.Id) ?? new()).ToList(); if (bodies.Count == 0) continue;
                foreach (var leg in bodies.Select(b => b.Leg).Distinct())
                    foreach (var g in t.Els.SelectMany(e => e.Rebar).Distinct().GroupBy(x => x.Part.Length > 0 ? x.Part : x.Role == BarRole.Long ? WallPart.Vert : x.Role == BarRole.Stirrup ? WallPart.Hoop : WallPart.Hor))
                    {
                        var seen = g.Select(x => (X: x, V: See(x, leg, t.T, r))).Where(x => x.V.Any).ToList(); if (seen.Count == 0) continue;
                        bool hoop = g.Key is WallPart.Hoop or WallPart.Link or WallPart.LintelHoop; string where = $"{st.Mark} · {WallPart.Name(g.Key)}";
                        string spec = g.Key is WallPart.EndVert or WallPart.Trim or WallPart.Diag or WallPart.Lintel ? string.Join(" + ", seen.Select(x => D(x.X.Dia)).Distinct()) : Steps(seen.Select(x => x.X));
                        var rr = run(CutPage.BarsWall, where, spec, hoop); foreach (var (x, v) in seen) { Put(rr, v, x.Dia); rr.Lens.Add(Num.Round(x.BarLength, 10)); }
                    }
            }
    }

    // ================================================================= soletat dhe radieri

    static void Slabs(Edit.BarDesigns ds, CutModel m, List<CutBody> cut, Box win, Runs run)
    {
        var p = ds.P; var slabs = cut.Where(x => x.E.Cat is Cat.Slab or Cat.Foundation && SlabDesign.Designable(PlanSheet.KindOf(x.E))).ToList(); if (slabs.Count == 0) return;
        double z0 = slabs.Min(x => x.Box.MinY) - 700, z1 = slabs.Max(x => x.Box.MaxY) + 700;
        foreach (var fd in ds.Slabs(fl => fl.Levels.Any(l => l.Elev > z0 && l.Elev < z1)))
        {
            if (fd.Fl.Levels.Count == 0) continue; double cov = fd.Raft ? p.Info.CoverFoundation : p.Info.CoverSlab; string part = fd.Raft ? CutPage.BarsFound : CutPage.BarsSlab;
            foreach (var lv in fd.Fl.Levels)
            {
                double dz = lv.Elev - fd.Fl.Levels[0].Elev; if (lv.Elev < z0 || lv.Elev > z1) continue;
                foreach (var set in fd.Sets.SelectMany(s => s.Pieces()))
                {
                    CutRun? rr = null; bool turn = set.Hand.Length > 0 && set.Bars.Any(b => b.LegS != 0 || b.LegE != 0) && fd.Sets.Any(s => s.Bent && s.Hand == set.Hand);
                    foreach (var b in set.Bars)
                        foreach (var leg in m.Legs)
                        {
                            var a = leg.Local(b.S); var e = leg.Local(b.E); double dd = e.Y - a.Y, len = (e - a).Len; if (len < 1) continue; P2 at; bool dot = Math.Abs(dd) >= Along * len;
                            if (dot) { if (a.Y > 0 == e.Y > 0) continue; at = a + (e - a) * (-a.Y / dd); }
                            else { if (Math.Abs((a.Y + e.Y) / 2) > set.S * 0.55 + 2) continue; at = (a + e) / 2; double lo = Math.Max(Math.Min(a.X, e.X), leg.S0), hi = Math.Min(Math.Max(a.X, e.X), leg.S0 + leg.L); if (hi - lo < 1) continue; at = new P2((lo + hi) / 2, at.Y); }
                            if (at.X < leg.S0 || at.X > leg.S0 + leg.L) continue;
                            var mid = leg.Global(at.X, 0); var s = fd.Fl.Slabs.FirstOrDefault(x => Geo.Inside(x.Outer, mid)) ?? fd.Fl.Slabs.FirstOrDefault(x => Geo.Inside(x.Outer, (b.S + b.E) / 2)); if (s is null) continue;
                            double lay = (set.DirX ? 0.5 : 1.5) * set.Dia, z = dz + (set.Layer == SlabLayer.Bottom ? s.Z - s.H + cov + lay : s.Z - cov - lay); if (z < win.MinY || z > win.MaxY) continue;
                            rr ??= Slab(fd, set, s, part, run); rr.Lens.Add(Num.Round(b.Length, 10));
                            if (dot) { rr.Dots.Add((new P2(at.X, z), set.Dia)); continue; }
                            var (q0, q1, l0, l1) = a.X < e.X ? (a, e, b.LegS, b.LegE) : (e, a, b.LegE, b.LegS); double s0 = Math.Max(q0.X, leg.S0), s1 = Math.Min(q1.X, leg.S0 + leg.L);
                            rr.Lines.Add((new P2(s0, z), new P2(s1, z), set.Dia)); if (l0 != 0 && !turn && q0.X >= leg.S0) rr.Lines.Add((new P2(s0, z), new P2(s0, z + l0), set.Dia)); if (l1 != 0 && !turn && q1.X <= leg.S0 + leg.L) rr.Lines.Add((new P2(s1, z), new P2(s1, z + l1), set.Dia));
                        }
                }
            }
        }
    }

    static CutRun Slab(SlabFloorDesign fd, SlabSet set, PlanSheet.SlabEl s, string part, Runs run)
    {
        string lay = set.Layer == SlabLayer.Bottom ? "poshtë" : "sipër", el = fd.Raft ? "pllaka" : $"soleta h={Num.Cm(s.H)}", spec = $"{D(set.Dia)}/{Num.Cm5(set.S)}";
        return set.Role switch
        {
            SlabSet.Mesh => run(part, $"{el} · rrjeta {lay}", spec),
            SlabSet.Trim => run(part, $"{el} · rreth hapjes", D(set.Dia)),
            SlabSet.Integrity => run(part, $"{el} · integriteti te kolona", D(set.Dia)),
            _ => run(part, $"{el} · shtesë {lay}", spec),
        };
    }

    // ================================================================= themelet, pilotat, shkallët, rampat, pishina, travetat

    static void Others(Edit.BarDesigns ds, List<CutBody> cut, Runs run)
    {
        var done = new HashSet<(string, CutLeg)>();
        foreach (var x in cut)
        {
            var e = x.E; var kind = PlanSheet.KindOf(e);
            var (k, part, name) = PileDesign.IsPile(e) ? (PileDesign.Kind, CutPage.BarsFound, "pilota") : PileDesign.IsCap(e) ? (CapDesign.Kind, CutPage.BarsFound, "koka")
                : Footings.IsPad(e) || Footings.IsStrip(e) ? (Footings.Kind, CutPage.BarsFound, "themeli") : e.Cat == Cat.Stair ? (StairDesign.Kind, CutPage.BarsSlab, "shkalla")
                : e.Cat is Cat.Slab or Cat.Foundation && kind == SlabKind.Pit ? (PitDesign.Kind, CutPage.BarsFound, "gropa") : RampDesign.IsRamp(e) ? (RampDesign.Kind, CutPage.BarsSlab, "rampa")
                : PoolDesign.IsPoolSlab(e) ? (PoolDesign.Kind, CutPage.BarsSlab, "pishina") : JoistDesign.IsJoistSlab(e) ? (JoistDesign.Kind, CutPage.BarsSlab, "traveta") : ("", "", "");
            if (k.Length == 0 || !done.Add((e.Id, x.Leg)) || Bars3D.Of(ds, k, e.Id) is not { } dz) continue;
            foreach (var id in dz.Ids) done.Add((id, x.Leg));
            string mark = e.Mark.Length > 0 && e.Mark.Length < 12 ? e.Mark : name;
            var dots = new List<(P2 C, double Dia)>(); var near = new Dictionary<(double, double, double, double, double), (double D, P2 A, P2 B, List<double> All)>();
            foreach (var b in dz.Bars)
            {
                var la = x.Leg.Local(b.A.XY); var lb = x.Leg.Local(b.B.XY); P2 pa = new(la.X, b.A.Z), pb = new(lb.X, b.B.Z); double dd = lb.Y - la.Y, len = (b.B - b.A).Len; if (len < 1) continue;
                if (Math.Abs(dd) >= Along * len) { if (la.Y > 0 != lb.Y > 0) { var q = pa + (pb - pa) * (-la.Y / dd); if (q.X > x.Leg.S0 && q.X < x.Leg.S0 + x.Leg.L) dots.Add((q, b.Dia)); } continue; }
                double dm = (la.Y + lb.Y) / 2; if (Math.Abs(dm) > 400) continue; if (pa.X > pb.X || pa.X == pb.X && pa.Y > pb.Y) (pa, pb) = (pb, pa);
                var key = (Math.Round(pa.X / 10), Math.Round(pa.Y / 10), Math.Round(pb.X / 10), Math.Round(pb.Y / 10), b.Dia);
                if (!near.TryGetValue(key, out var old)) near[key] = (Math.Abs(dm), pa, pb, new() { dm }); else { old.All.Add(dm); near[key] = Math.Abs(dm) < old.D ? (Math.Abs(dm), pa, pb, old.All) : old; }
            }
            // një rresht për çdo diametër: hapi që përsëritet më shumë; shufrat brenda një brinje ose të shpërndara çrregullt pa hap
            static IEnumerable<double> Gaps(IEnumerable<double> v) { var d = v.Distinct().OrderBy(q => q).ToList(); return d.Zip(d.Skip(1), (a, b) => Num.Round(b - a, 5)).Where(q => q is >= 75 and <= 400); }
            var seen = near.Where(n => n.Value.D < 155).ToList();
            foreach (double dia in seen.Select(n => n.Key.Item5).Concat(dots.Select(d => d.Dia)).Distinct().OrderByDescending(d => d).ToList())
            {
                var gaps = seen.Where(n => n.Key.Item5 == dia).SelectMany(n => Gaps(n.Value.All)).Concat(dots.Where(d => d.Dia == dia).GroupBy(d => Math.Round(d.C.Y / 25)).SelectMany(g => Gaps(g.Select(d => Math.Round(d.C.X))))).GroupBy(q => q).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).ToList();
                var rr = run(part, $"{mark} · hekuri", D(dia) + (gaps.Count > 0 && gaps[0].Count() > 1 ? "/" + Num.Cm5(gaps[0].Key) : "")); foreach (var n in seen.Where(n => n.Key.Item5 == dia)) rr.Lines.Add((n.Value.A, n.Value.B, dia)); foreach (var d in dots.Where(d => d.Dia == dia)) rr.Dots.Add(d);
            }
        }
    }
}
