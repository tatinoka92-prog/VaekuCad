using System.Text.RegularExpressions;

namespace Vk.Core.Edit;

/// <summary>
/// Akset e planit të arkitektit: vija që mbaron te një rreth me emër brenda (1, 2 … A, B …). Kur vizatimi s'ka rrathë, merren vijat e gjata të
/// shtresës së akseve (<see cref="Named"/> u vë emrat me radhë). Prej tyre bëhet rrjeta e projektit, ose vendoset vetë sfondi te rrjeta që ekziston.
/// </summary>
public static class UnderAxes
{
    static readonly Regex LayerName = new(@"aks|axi|axe|grid|assi|achs|eje", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    public static bool IsAxisLayer(string name) => LayerName.IsMatch(name);
    const double Par = 0.0035;   // sinusi i këndit mes dy vijave që quhen paralele (0.2°)

    /// <summary>Akset në koordinatat e vizatimit (mm të tij).</summary>
    public static List<Grid> Read(UnderDrawing d, ICollection<string>? off = null)
    {
        bool On(int l) => off is null || !off.Contains(d.Layers[l]); var b = d.Bounds; if (b.IsEmpty) return new();
        // njësia mund të jetë e gabuar, prandaj çdo kufi ulet me madhësinë e vizatimit
        double size = Math.Max(b.W, b.H), min = size * 0.12, tol = Math.Min(3, size * 2e-4), gap = Math.Min(1500, size * 0.08), one = Math.Min(50, size * 0.0025);
        // vijat e drejta; copat e së njëjtës vijë (aks i ndërprerë te dyert ose te teksti) bashkohen
        var seg = new List<(P2 A, P2 B, int L)>();
        foreach (var p in d.Paths.Where(p => On(p.L) && !p.C && p.Count >= 2)) { P2 a = p.At(0), c = p.At(p.Count - 1); double len = (c - a).Len; if (len < Math.Min(300, size * 0.015)) continue; var n = (c - a).Unit.Perp; if (Enumerable.Range(1, p.Count - 2).All(i => Math.Abs((p.At(i) - a).Dot(n)) < tol)) seg.Add((a, c, p.L)); }
        var names = Bubbles(d, On, size); var res = new List<Grid>(); var used = new HashSet<string>();
        foreach (var by in names.GroupBy(x => x.Name))
        {
            (P2 A, P2 B)? best = null;
            foreach (var (_, c, r) in by) foreach (var (a, e, _) in seg)
            {
                var u = (e - a).Unit; if (Math.Abs((c - a).Dot(u.Perp)) > 0.12 * r + tol) continue; double ta = (a - c).Dot(u), te = (e - c).Dot(u);
                // vija nis te rrethi (ose në qendër të tij) dhe ikën prej tij
                if (Math.Min(Math.Abs(ta), Math.Abs(te)) > 1.8 * r) continue; P2 near = Math.Abs(ta) < Math.Abs(te) ? a : e, far = near == a ? e : a; var v = (far - near).Unit; double end = (far - near).Len;
                // vazhdimi i së njëjtës vijë me copa, dhe rrethi i anës tjetër
                for (bool more = true; more;) { more = false; foreach (var (x, y, _) in seg) { if (Math.Abs((x - near).Dot(v.Perp)) > tol || Math.Abs((y - near).Dot(v.Perp)) > tol) continue; double t0 = Math.Min((x - near).Dot(v), (y - near).Dot(v)), t1 = Math.Max((x - near).Dot(v), (y - near).Dot(v)); if (t0 < end + gap && t1 > end + tol) { end = t1; more = true; } } }
                foreach (var (_, c2, r2) in by) if ((c2 - c).Len > 1 && Math.Abs((c2 - near).Dot(v.Perp)) < 0.12 * r2 + tol) end = Math.Max(end, (c2 - near).Dot(v) - r2);
                if (end < min) continue; if (best is null || end > (best.Value.B - best.Value.A).Len) best = (near, near + v * end);
            }
            if (best is { } g && !res.Any(x => Same(x, g.A, g.B, one))) { res.Add(new Grid { Name = by.Key, A = g.A, B = g.B }); used.Add(by.Key); }
        }
        if (res.Count >= 2) return Straight(res, false);
        // pa rrathë: vijat e gjata të shtresës së akseve, ende pa emër
        res.Clear(); foreach (var (a, c, _) in seg.Where(s => LayerName.IsMatch(d.Layers[s.L]) && (s.B - s.A).Len > Math.Max(min, size * 0.3)).OrderByDescending(s => (s.B - s.A).Len)) if (!res.Any(x => Same(x, a, c, one))) res.Add(new Grid { A = a, B = c });
        return res.Count < 2 ? new() : Straight(res, false);
    }

    /// <summary>Akset pa emër (vizatim pa rrathë) i marrin me radhë: 1, 2, 3 … vertikalet, A, B, C … të tjerat.</summary>
    public static List<Grid> Named(IReadOnlyList<Grid> l)
    {
        var res = l.Select(g => new Grid { Name = g.Name, A = g.A, B = g.B }).ToList(); if (res.All(g => g.Name.Length > 0)) return res; string nx = "1", ny = "A";
        foreach (var f in PlanGrids.Families(new VkProject { Grids = res })) foreach (var g in f.Axes) if (Math.Abs(f.U.Y) >= Math.Abs(f.U.X)) { g.Name = nx; nx = PlanGrids.Next(nx); } else { g.Name = ny; ny = PlanGrids.Next(ny); }
        return res;
    }
    static bool Same(Grid g, P2 a, P2 b, double near) { var u = (g.B - g.A).Unit; return Math.Abs((b - a).Unit.Cross(u)) < Par && Math.Abs(((a + b) / 2 - g.A).Dot(u.Perp)) < near && Math.Min(Math.Max((a - g.A).Dot(u), (b - g.A).Dot(u)), (g.B - g.A).Len) > Math.Max(Math.Min((a - g.A).Dot(u), (b - g.A).Dot(u)), 0); }

    /// <summary>Rrathët (ose gjashtëkëndëshat) me një shkrim të shkurtër brenda.</summary>
    static List<(string Name, P2 C, double R)> Bubbles(UnderDrawing d, Func<int, bool> on, double size)
    {
        var res = new List<(string, P2, double)>(); var txt = d.Texts.Where(t => on(t.L) && t.S.Trim() is { Length: > 0 and <= 4 } s && Regex.IsMatch(s, @"^[\p{L}\d'’.\-/]+$")).Select(t => (S: t.S.Trim(), C: new P2(t.X, t.Y) + new P2(0.36 * t.H * t.S.Trim().Length, 0.5 * t.H).Rot(t.A * Math.PI / 180), t.H)).ToList();
        if (txt.Count == 0) return res;
        foreach (var p in d.Paths.Where(p => p.C && on(p.L) && p.Count >= 6))
        {
            var k = Box.Empty; foreach (var q in p.Pts) k.Add(q); double r = Math.Max(k.W, k.H) / 2; if (r < Math.Min(60, size * 0.003) || r > size * 0.06 || Math.Abs(k.W - k.H) > 0.2 * r || p.Pts.Any(q => (q - k.Center).Len is var l && (l > 1.02 * r || l < 0.8 * r))) continue;
            var t = txt.Where(t => (t.C - k.Center).Len < 0.75 * r && t.H is var h && h > 0.25 * r && h < 1.8 * r).OrderBy(t => (t.C - k.Center).Len).FirstOrDefault(); if (t.S is { Length: > 0 }) res.Add((t.S, k.Center, r));
        }
        return res;
    }

    /// <summary>Akset e një grupi dalin saktësisht paralele; <paramref name="round"/> = edhe hapësirat e pastruara (5199.98 bëhet 5200).</summary>
    static List<Grid> Straight(List<Grid> l, bool round)
    {
        foreach (var f in PlanGrids.Families(new VkProject { Grids = l }))
        {
            // drejtimi i aksit më të gjatë; brenda 0.02° nga boshtet e vizatimit, boshti
            var g0 = f.Axes.MaxBy(g => (g.B - g.A).Len)!; var u = (g0.B - g0.A).Unit; if (u.Dot(f.U) < 0) u = u * -1; if (Math.Abs(u.X) < 0.00035) u = new P2(0, 1); else if (Math.Abs(u.Y) < 0.00035) u = new P2(1, 0);
            var n = u.Perp.Dot(f.N) < 0 ? u.Perp * -1 : u.Perp; double at0 = ((f.Axes[0].A + f.Axes[0].B) / 2).Dot(n);
            foreach (var g in f.Axes) { var m = (g.A + g.B) / 2; double at = m.Dot(n), by = at - at0, r = Math.Round(by / 10) * 10; if (!round) r = by; else if (Math.Abs(by - r) > 0.6) r = Math.Round(by); double ta = g.A.Dot(u), tb = g.B.Dot(u); g.A = u * Math.Min(ta, tb) + n * (at0 + r); g.B = u * Math.Max(ta, tb) + n * (at0 + r); }
        }
        return l;
    }

    /// <summary>
    /// Vendosja e sfondit që akset e tij të bien mbi akset e strukturës: provohen kthesat dhe zhvendosjet, fiton ajo me më shumë akse që përputhen
    /// (emrat e njëjtë numërojnë). Null kur nuk ka të paktën dy akse në çdo drejtim, ose një aks me të njëjtin emër në secilin.
    /// </summary>
    public static (P2 At, double Rot, double Scale, int Hits)? Fit(IReadOnlyList<Grid> under, IReadOnlyList<Grid> plan, IEnumerable<double>? scales = null)
    {
        var fam = PlanGrids.Families(new VkProject { Grids = plan.Where(g => g.C is null).ToList() }); if (under.Count < 2 || fam.Count < 2) return null; (P2, double, double, int)? best = null; double top = 0;
        foreach (double s in scales ?? new[] { 1.0 })
            foreach (double rot in Turns(under, fam))
            {
                double a = rot * Math.PI / 180; var l = under.Select(g => (g.Name, A: (g.A * s).Rot(a), U: (g.B - g.A).Unit.Rot(a))).ToList(); var got = new List<(GridFamily F, double T, int N, int Named)>();
                foreach (var f in fam)
                {
                    var mine = l.Where(x => Math.Abs(x.U.Cross(f.U)) < Par).Select(x => (x.Name, At: x.A.Dot(f.N))).ToList(); if (mine.Count == 0) continue; (double T, int N, int Named, double V) v = default;
                    foreach (var m in mine) foreach (var g in f.Axes)
                    {
                        double t = f.At(g) - m.At; int n = 0, nm = 0; foreach (var x in mine) if (f.Axes.FirstOrDefault(y => Math.Abs(f.At(y) - x.At - t) < 25) is { } hit) { n++; if (x.Name.Length > 0 && hit.Name == x.Name) nm++; }
                        double val = n + 0.6 * nm; if (val > v.V + 1e-9) v = (t, n, nm, val);
                    }
                    if (v.N >= 2 || v.Named >= 1) got.Add((f, v.T, v.N, v.Named));
                }
                // dy drejtime që priten japin zhvendosjen
                foreach (var x in got) foreach (var y in got)
                {
                    double det = x.F.N.Cross(y.F.N); if (det < 0.2) continue; int n = x.N + y.N; double val = n + 0.6 * (x.Named + y.Named) - (Math.Abs(rot) > 0.01 ? 0.3 : 0) - (Math.Abs(s - 1) > 1e-6 ? 0.5 : 0); if (val <= top + 1e-9) continue;
                    top = val; best = (new P2((x.T * y.F.N.Y - y.T * x.F.N.Y) / det, (y.T * x.F.N.X - x.T * y.F.N.X) / det), PlanUnder.Norm(rot), s, n);
                }
            }
        return best;
    }
    static IEnumerable<double> Turns(IReadOnlyList<Grid> under, List<GridFamily> fam)
    {
        double D(P2 u) => Math.Atan2(u.Y, u.X) * 180 / Math.PI; var g = under.MaxBy(x => (x.B - x.A).Len)!; double a = D(g.B - g.A);
        return new[] { 0.0 }.Concat(fam.SelectMany(f => new[] { D(f.U) - a, D(f.U) - a + 180 })).Select(x => { double r = PlanUnder.Norm(x); return Math.Abs(r) < 0.02 ? 0 : Math.Round(r, 3); }).Distinct().OrderBy(Math.Abs).ToList();
    }

    /// <summary>
    /// Rrjeta e projektit nga akset e arkitektit: akset me të njëjtin emër zhvendosen, të tjerët shtohen ose hiqen. Aksi i parë vertikal dhe ai
    /// horizontal bien te (0, 0). Kthen ndryshimin dhe vendin e ri të sfondit.
    /// </summary>
    public static (PlanOp Op, P2 At, double Rot)? Take(VkProject p, IReadOnlyList<Grid> under, PlanUnder u, string tower = "")
    {
        if (under.Count < 2) return null; var l = under.Select(g => new Grid { Name = g.Name, A = g.A * u.Scale, B = g.B * u.Scale }).ToList(); var fam = PlanGrids.Families(new VkProject { Grids = l });
        // vizatimi i kthyer (p.sh. me veriun lart): rrjeta kryesore vihet drejt
        var main = fam.MaxBy(f => f.Axes.Count)!; double turn = Math.Atan2(main.U.Y, main.U.X) * 180 / Math.PI; turn = PlanUnder.Norm(-(turn - 90 * Math.Round(turn / 90))); double a = turn * Math.PI / 180; if (turn != 0) { foreach (var g in l) { g.A = g.A.Rot(a); g.B = g.B.Rot(a); } }
        l = Named(Straight(l, true)); fam = PlanGrids.Families(new VkProject { Grids = l });
        var v = fam.FirstOrDefault(f => f.Dir == "vertikale"); var h = fam.FirstOrDefault(f => f.Dir == "horizontale"); var o = new P2(v is null ? l.Min(g => Math.Min(g.A.X, g.B.X)) : v.Axes[0].A.X, h is null ? l.Min(g => Math.Min(g.A.Y, g.B.Y)) : h.Axes[0].A.Y);
        string? t = tower.Length > 0 ? tower : null; var had = p.Grids.Where(g => g.Tower == tower).Select(g => g.Name).ToHashSet(); P2 R(P2 q) => new(Math.Round(q.X, 1), Math.Round(q.Y, 1));
        // skajet: 2 m jashtë akseve pingul, si te çdo rrjetë tjetër
        foreach (var f in fam) if (fam.FirstOrDefault(x => Math.Abs(x.U.Dot(f.U)) < Par && x.Axes.Count > 1) is { } c) foreach (var g in f.Axes) { var ts = c.Axes.Select(x => x.A.Dot(f.U)).ToList(); double n = g.A.Dot(f.N); g.A = f.U * (ts.Min() - PlanGrids.Out) + f.N * n; g.B = f.U * (ts.Max() + PlanGrids.Out) + f.N * n; }
        var e = had.Where(n => l.All(g => g.Name != n)).Select(n => new GridEdit { Name = n, Gone = true, Tower = t }).ToList(); e.AddRange(fam.SelectMany(f => f.Axes).Select(g => new GridEdit { Name = g.Name, New = !had.Contains(g.Name), A = R(g.A - o), B = R(g.B - o), Tower = t }));
        return (new PlanOp { Kind = PlanKinds.Grids, Grids = e, Text = $"Akset nga plani i arkitektit: {string.Join(", ", fam.Select(f => f.Names))}" }, new P2(0, 0) - o, turn);
    }
}
