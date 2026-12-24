using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Schedule;

/// <summary>Betoni i një elementi: vëllimi pa pjesët që i numërojnë fqinjët dhe sipërfaqja e kallëpit.</summary>
/// <param name="Group">Grupi i <see cref="Quantities"/> (Kolonat, Muret …), i njëjti si te hekuri.</param>
/// <param name="What">Çfarë është: "Kolonë", "Radier", "Pilotë" …</param>
/// <param name="Size">Gjatësia (m) ose sipërfaqja (m²), sipas <paramref name="Unit"/>.</param>
/// <param name="Volume">m³.</param>
/// <param name="Formwork">m².</param>
public sealed record ConcreteItem(string Id, string Group, string What, string Mark, string Level, double LevelZ, string Section, string Class,
                                  double Size, string Unit, double Volume, double Formwork);

/// <summary>
/// Betoni dhe kallëpi i strukturës nga trupat 3D (<see cref="Solids"/>). Aty ku dy elemente zënë të njëjtin vend, betonin e merr
/// vetëm njëri, si bashkimi në Revit: themeli, kolona, muri, trau, soleta. Kallëpi është sipërfaqja e betonit që nuk prek beton
/// tjetër: anët kudo dhe fundi te trarët, soletat, kapitelet e shkallët; jo mbi tokë dhe jo te pilotat.
/// </summary>
public static class ConcreteTakeoff
{
    /// <summary>Betoni i varfër nën themele: trashësia dhe sa del në çdo anë (mm), si te detajet K-TH.</summary>
    public const double LeanT = 100, LeanOut = 100;
    public const string Lean = "Beton i varfër", LeanClass = "C12/15";

    /// <summary>Prizmi: gjurma në plan (kontura dhe vrimat) dhe kuotat poshtë–sipër në çdo pikë të saj.</summary>
    sealed class Prism
    {
        public int El, Part;
        public (int A, double B, double C, int D) Rank;
        public List<List<P2>> Rings = new();
        public Box Box;
        public double Z0, Z1;
        public Func<P2, (double A, double B)?> Z = _ => null;
        public List<Prism> Voids = new();
        /// <summary>Krah shkalle: skajet lidhen me pushimin ose me ngritjen, nuk janë kallëp anësor.</summary>
        public bool Flight;
        public Solid S = new();
        public bool Has(P2 q) { bool c = false; foreach (var r in Rings) if (Geo.Inside(r, q)) c = !c; return c; }
    }

    static Prism? Of(Solid s)
    {
        var p = new Prism { S = s };
        if (Math.Abs(s.D.X) < 1e-9 && Math.Abs(s.D.Y) < 1e-9)
        {
            var n = s.N; if (Math.Abs(n.Z) < 1e-6 || s.Outer.Count < 3) return null;
            p.Rings.Add(s.Outer.Select(q => s.At(q).XY).ToList());
            p.Rings.AddRange(s.Holes.Where(h => h.Count >= 3).Select(h => h.Select(q => s.At(q).XY).ToList()));
            double e = s.D.Z * s.Depth;
            if (Math.Abs(n.X) < 1e-9 && Math.Abs(n.Y) < 1e-9) { double a = Math.Min(s.O.Z, s.O.Z + e), b = Math.Max(s.O.Z, s.O.Z + e); p.Z = _ => (a, b); }
            else p.Z = q => { double z = s.O.Z - (n.X * (q.X - s.O.X) + n.Y * (q.Y - s.O.Y)) / n.Z; return (Math.Min(z, z + e), Math.Max(z, z + e)); };
        }
        else if (Math.Abs(s.D.Z) < 1e-9 && Math.Abs(s.U.Z) < 1e-9 && Math.Abs(Math.Abs(s.V.Z) - 1) < 1e-9 && s.Outer.Count >= 3)
        {
            // profil vertikal i shtyrë horizontalisht: trau, krahu i shkallës
            double u0 = s.Outer.Min(q => q.X), u1 = s.Outer.Max(q => q.X);
            var u = s.U.XY; var d = s.D.XY * s.Depth; var o = s.O.XY;
            p.Rings.Add(new() { o + u * u0, o + u * u1, o + u * u1 + d, o + u * u0 + d });
            p.Z = q =>
            {
                double x = Math.Clamp((q - o).Dot(u), u0 + 1e-6, u1 - 1e-6), lo = double.MaxValue, hi = double.MinValue;
                for (int i = 0; i < s.Outer.Count; i++)
                {
                    P2 a = s.Outer[i], b = s.Outer[(i + 1) % s.Outer.Count];
                    if ((a.X > x) == (b.X > x)) continue;
                    double z = a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X); lo = Math.Min(lo, z); hi = Math.Max(hi, z);
                }
                return lo > hi ? null : s.V.Z > 0 ? (s.O.Z + lo, s.O.Z + hi) : (s.O.Z - hi, s.O.Z - lo);
            };
        }
        else return null;
        p.Box = Geo.BoundsOf(p.Rings[0]);
        (p.Z0, p.Z1) = s.ZRange;
        return p;
    }

    /// <summary>Gjatësia e [a, b] që mbetet pasi hiqen <paramref name="cuts"/>.</summary>
    static double Left(double a, double b, List<(double A, double B)> cuts)
    {
        if (b <= a) return 0;
        if (cuts.Count == 0) return b - a;
        cuts.Sort((x, y) => x.A.CompareTo(y.A));
        double z = a, left = 0;
        foreach (var (c, d) in cuts)
        {
            if (d <= z) continue;
            if (c >= b) break;
            if (c > z) left += c - z;
            z = Math.Max(z, d);
        }
        return left + Math.Max(0, b - z);
    }

    /// <summary>Kalon gjurmën e <paramref name="a"/> në qeliza ku asnjë skaj i <paramref name="near"/> nuk hyn: mesi, sipërfaqja, kush e mbulon.</summary>
    static void Scan(Prism a, List<Prism> near, Action<P2, double, List<Prism>> cell)
    {
        var all = near.Prepend(a).ToList();
        bool ortho = all.All(p => p.Rings.All(r => Enumerable.Range(0, r.Count).All(i => { var e = r[(i + 1) % r.Count] - r[i]; return Math.Abs(e.X) < 0.01 || Math.Abs(e.Y) < 0.01; })));
        var ys = all.SelectMany(p => p.Rings.SelectMany(r => r.Select(q => q.Y))).Where(y => y > a.Box.MinY && y < a.Box.MaxY).Append(a.Box.MinY).Append(a.Box.MaxY).Distinct().OrderBy(y => y).ToList();
        var hits = new List<(Prism P, List<double> X)>();
        for (int k = 1; k < ys.Count; k++)
        {
            double h = ys[k] - ys[k - 1]; if (h < 0.01) continue;
            int n = ortho ? 1 : Math.Max(1, (int)Math.Ceiling(h / 50));
            for (int j = 0; j < n; j++)
            {
                double y = ys[k - 1] + h * (j + 0.5) / n, dy = h / n;
                hits.Clear();
                foreach (var p in all)
                {
                    if (p.Box.MinY > y || p.Box.MaxY < y) continue;
                    var xs = new List<double>();
                    foreach (var r in p.Rings)
                        for (int i = 0; i < r.Count; i++)
                        {
                            P2 q = r[i], w = r[(i + 1) % r.Count];
                            if ((q.Y > y) != (w.Y > y)) xs.Add(q.X + (w.X - q.X) * (y - q.Y) / (w.Y - q.Y));
                        }
                    if (xs.Count > 1) { xs.Sort(); hits.Add((p, xs)); }
                }
                if (hits.Count == 0 || hits[0].P != a) continue;
                static bool In(List<double> xs, double x) { int c = 0; foreach (var v in xs) { if (v > x) break; c++; } return (c & 1) == 1; }
                var own = hits[0].X;
                var brk = hits.SelectMany(t => t.X).Where(x => x >= own[0] && x <= own[^1]).Distinct().OrderBy(x => x).ToList();
                for (int i = 1; i < brk.Count; i++)
                {
                    double dx = brk[i] - brk[i - 1]; if (dx < 0.01) continue;
                    double x = (brk[i] + brk[i - 1]) / 2;
                    if (!In(own, x)) continue;
                    cell(new P2(x, y), dx * dy, hits.Skip(1).Where(t => In(t.X, x)).Select(t => t.P).ToList());
                }
            }
        }
    }

    static void Cut(List<(double, double)> cuts, Prism p, P2 q)
    {
        if (p.Z(q) is not { } z) return;
        if (p.Voids.Count == 0) { cuts.Add(z); return; }
        // muri me dyer e dritare: betoni i tij është vetëm rreth hapjeve
        double a = z.A;
        foreach (var v in p.Voids.Where(v => v.Has(q)).Select(v => v.Z(q)!.Value).OrderBy(v => v.A)) { if (v.A > a) cuts.Add((a, v.A)); a = Math.Max(a, v.B); }
        if (z.B > a) cuts.Add((a, z.B));
    }

    public static List<ConcreteItem> Of(VkProject p, Urim r)
    {
        r = r.For(p.Info);
        var els = Solids.Of(p, r);
        var label = Labels(p, r);
        var prisms = new List<Prism>[els.Count];
        for (int i = 0; i < els.Count; i++)
        {
            var e = els[i].E;
            int kind = e.Cat switch { Cat.Foundation or Cat.Slab when PileDesign.IsPile(e) => 1, Cat.Foundation => 0, Cat.Column => 2, Cat.Wall => 3, Cat.Beam => 4, Cat.Slab => 5, _ => 6 };
            prisms[i] = new();
            for (int k = 0; k < els[i].Parts.Count; k++)
                if (Of(els[i].Parts[k]) is { } q)
                {
                    q.El = i; q.Part = k; q.Flight = e.Cat == Cat.Stair && e.Steps > 0;
                    q.Rank = (kind, e.Cat == Cat.Beam ? -e.H : 0, e.Cat == Cat.Beam ? -e.B : 0, i * 100 + k);
                    foreach (var (v, _) in els[i].Voids) if (Of(v) is { } vp) q.Voids.Add(vp);
                    prisms[i].Add(q);
                }
        }
        var flat = prisms.SelectMany(x => x).ToList();
        List<Prism> Near(Prism a) => flat.Where(b => b != a && b.Box.MinX < a.Box.MaxX + 5 && b.Box.MaxX > a.Box.MinX - 5 && b.Box.MinY < a.Box.MaxY + 5 && b.Box.MaxY > a.Box.MinY - 5 &&
                                                     b.Z0 < a.Z1 + 5 && b.Z1 > a.Z0 - 5).ToList();
        var res = new List<ConcreteItem>();
        for (int i = 0; i < els.Count; i++)
        {
            var s = els[i]; var e = s.E;
            bool joist = JoistDesign.IsJoistSlab(e) && s.Parts.Count == 2, pile = PileDesign.IsPile(e);
            bool ground = e.Cat == Cat.Foundation || e.Cat == Cat.Beam && (Footings.IsTie(e) || Footings.IsRib(e));
            bool strips = e.Cat == Cat.Stair || RampDesign.IsRamp(e);   // disa copa njëra pas tjetrës në plan
            double vol = s.Volume, area = 0, form = 0;
            foreach (var a in prisms[i])
            {
                var near = Near(a);
                var first = near.Where(b => b.Rank.CompareTo(a.Rank) < 0 && b.Z0 < a.Z1 - 0.5 && b.Z1 > a.Z0 + 0.5).ToList();
                if (first.Count > 0)
                    Scan(a, first, (q, da, on) =>
                    {
                        if (on.Count == 0 || a.Z(q) is not { } z) return;
                        var own = new List<(double, double)>(); foreach (var v in a.Voids) if (v.Has(q)) own.Add(v.Z(q)!.Value);
                        double full = Left(z.A, z.B, own); foreach (var b in on) Cut(own, b, q);
                        vol -= da * (full - Left(z.A, z.B, own));
                    });
                if (pile || joist && a.Part > 0) continue;
                var near2 = joist ? near.Where(b => b.El != a.El).ToList() : near;
                // soleta me traveta: dërrasa poshtë gjithë panelit, blloqet vendosen mbi të
                double drop = joist ? prisms[i].Skip(1).Sum(x => x.S.Depth) : 0;
                bool soffit = !ground && (e.Cat is Cat.Beam or Cat.Slab or Cat.Stair || e.Cat == Cat.Column && a.Part > 0);
                if (soffit || e.Cat is Cat.Slab or Cat.Foundation)
                    Scan(a, near2, (q, da, on) =>
                    {
                        if (a.Z(q) is not { } z) return;
                        double b0 = z.A - drop;
                        bool below = false;
                        foreach (var b in on)
                        {
                            if (b.Z(q) is not { } w) continue;
                            if (b.Rank.CompareTo(a.Rank) < 0 && w.A <= b0 + 1 && w.B > b0 + 1) return;   // aty betoni është i fqinjit
                            below |= w.A < b0 - 1 && w.B > b0 - 1;
                        }
                        if (a.Part == 0 || strips) area += da;
                        if (soffit && !below) form += da * Slope(a, q);
                    });
                form += Sides(a, near2, drop, joist);
            }
            foreach (var (v, _) in s.Voids)
            {
                // hapja e murit: dy anët, arkitra dhe parapeti
                double w = (v.Outer.Max(q => q.X) - v.Outer.Min(q => q.X)), t = v.Outer.Max(q => q.Y) - v.Outer.Min(q => q.Y);
                form += t * (2 * v.Depth + (v.O.Z - s.Parts[0].O.Z > 50 ? 2 : 1) * w);
            }
            if (e.Cat == Cat.Stair && e.Steps > 0)
            {
                double w = e.Path is null ? s.Parts.Max(x => x.Depth) : Geo.Area(e.Outline.Select(q => q.XY).ToList()) is var ar ? Math.Abs(ar) / Math.Max(1, Len(e.Path)) : 0;
                form += w * Math.Abs(e.P2.Z - e.P1.Z);   // ballet e shkelësve
            }
            var (group, mark, what) = label(e);
            double L = (e.P2 - e.P1).Len;
            var (size, unit) = e.Cat switch
            {
                Cat.Column => (L / 1000, "m"), Cat.Beam => (L / 1000, "m"), Cat.Wall => ((e.P2 - e.P1).XY.Len * e.H / 1e6, "m²"),
                _ when pile => (Math.Abs(e.P2.Z - e.P1.Z) / 1000, "m"), Cat.Stair when e.Steps > 0 => ((double)e.Steps, "ngritje"), _ => (area / 1e6, "m²"),
            };
            var mt = System.Text.RegularExpressions.Regex.Match(e.Material, @"C\d+/\d+");
            res.Add(new ConcreteItem(e.Id, group, what, mark, s.Level?.Name ?? "", s.Level?.Elev ?? 0, SectionText(e, s, r), mt.Success && p.Info.ModelConcrete is null ? mt.Value : p.Info.Concrete,
                                     size, unit, vol / 1e9, form / 1e6));
        }
        // betoni i varfër nën themele
        for (int i = 0; i < els.Count; i++)
        {
            var e = els[i].E;
            if (PileDesign.IsPile(e) || !(e.Cat == Cat.Foundation || e.Cat == Cat.Beam && (Footings.IsTie(e) || Footings.IsRib(e))) || prisms[i].Count == 0) continue;
            var a = prisms[i].OrderBy(x => x.Z0).First();
            // vetëm ku poshtë është toka: trau mbi shiritin e vet ose brenda një themeli nuk e numëron dy herë
            double whole = Math.Abs(Geo.Area(a.Rings[0])), foot = whole, per = e.Cat == Cat.Beam ? 2 * (e.P2 - e.P1).Len : Geo.Perimeter(a.Rings[0]);
            if (e.Cat != Cat.Beam) foot = whole = a.Rings.Skip(1).Aggregate(foot, (x, h) => x - Math.Abs(Geo.Area(h)));
            var under = Near(a).Where(b => b.El != i && b.Rank.A != 1 && b.Z0 < a.Z0 + 1 && (els[b.El].E.Cat == Cat.Foundation || els[b.El].E.Cat == Cat.Beam)).ToList();
            if (under.Count > 0) Scan(a, under, (_, da, on) => { if (on.Any(b => b.Z0 < a.Z0 - 1 || b.Rank.CompareTo(a.Rank) < 0)) foot -= da; });
            if (foot < 1000) continue;
            double m2 = (foot + (per * LeanOut + (e.Cat == Cat.Beam ? 0 : 4 * LeanOut * LeanOut)) * foot / whole) / 1e6;
            res.Add(new ConcreteItem(e.Id, Quantities.Raft, Lean, label(e).Mark, els[i].Level?.Name ?? "", els[i].Level?.Elev ?? 0, $"t={Num.Cm(LeanT)}", LeanClass, m2, "m²", m2 * LeanT / 1000, 0));
        }
        return res;
    }

    static double Len(List<P3> q) { double s = 0; for (int i = 1; i < q.Count; i++) s += (q[i] - q[i - 1]).XY.Len; return s; }

    /// <summary>Sa më e madhe është faqja e poshtme se projeksioni i saj (rampa, krahu i shkallës, trau i pjerrët).</summary>
    static double Slope(Prism a, P2 q)
    {
        double G(P2 d) => a.Z(q + d) is { } u && a.Z(q - d) is { } v ? (u.A - v.A) / 2 : 0;
        double x = G(new P2(1, 0)), y = G(new P2(0, 1)), g = x * x + y * y;
        return g > 9 ? 1 : Math.Sqrt(1 + g);   // hap (jo pjerrësi)
    }

    /// <summary>Anët vertikale që nuk prekin beton, gjatë konturit dhe vrimave.</summary>
    static double Sides(Prism a, List<Prism> near, double drop, bool joist)
    {
        double sum = 0;
        for (int k = 0; k < a.Rings.Count; k++)
        {
            var ring = a.Rings[k]; double sg = Math.Sign(Geo.Area(ring)) * (k == 0 ? 1 : -1);
            for (int i = 0; i < ring.Count; i++)
            {
                if (a.Flight && k == 0 && i % 2 == 1) continue;   // skajet e krahut
                P2 p0 = ring[i], v = ring[(i + 1) % ring.Count] - p0; double L = v.Len; if (L < 1) continue;
                var u = v / L; var o = u.Perp * -sg;              // jashtë
                int n = Math.Max(1, (int)Math.Ceiling(L / 50));
                for (int j = 0; j < n; j++)
                {
                    var m = p0 + u * (L * (j + 0.5) / n); P2 inn = m - o * 2, ext = m + o * 3;
                    if (a.Z(inn) is not { } z) continue;
                    var cuts = new List<(double, double)>();
                    foreach (var w in a.Voids) if (w.Has(inn)) cuts.Add(w.Z(inn)!.Value);
                    bool same = false;
                    foreach (var b in near)
                    {
                        if (b.Rank.CompareTo(a.Rank) < 0 && b.Has(inn)) Cut(cuts, b, inn);
                        if (!b.Has(ext)) continue;
                        if (a.Flight && b.El == a.El) { same = true; break; }
                        Cut(cuts, b, ext);
                    }
                    if (!same) sum += L / n * Left(z.A - drop, z.B, cuts);
                }
            }
        }
        return sum;
    }

    static string SectionText(Element e, ElSolid s, Urim r) => e.Cat switch
    {
        Cat.Column => Section.Of(e).Label,
        Cat.Beam => $"{Num.Cm(e.B)}x{Num.Cm(e.H)}",
        Cat.Wall => $"t={Num.Cm(e.B)}",
        Cat.Foundation or Cat.Slab when PileDesign.IsPile(e) => $"Ø{Num.Cm(e.B)}",
        Cat.Stair => $"t={Num.Cm(e.B > 0 ? e.B : 180)}",
        _ => "h=" + Num.Cm(JoistDesign.IsJoistSlab(e) ? s.Parts.Sum(x => x.Depth) : e.B > 0 ? e.B : s.Parts.Max(x => x.Depth)),
    };

    /// <summary>Grupi, marka dhe emri i çdo elementi, si te dritaret dhe tabelat e hekurit.</summary>
    static Func<Element, (string Group, string Mark, string What)> Labels(VkProject p, Urim r)
    {
        var by = new Dictionary<string, (string Kind, string Mark)>();
        foreach (var k in new[] { Components.Pools, Components.Ramps, Components.Stairs, Components.Foundations, Components.Slabs, Components.Columns, Components.Beams, Components.Walls, Components.Cores, Components.BasementWalls })
        {
            if (!ComponentKinds.Get(k).Has(p)) continue;
            List<ComponentItem> list;
            try { list = Components.List(p, r, k); } catch (Exception) { continue; }
            foreach (var it in list) foreach (var id in it.Ids) by.TryAdd(id, (k, it.Mark));
        }
        return e =>
        {
            by.TryGetValue(e.Id, out var t);
            var pk = e.Cat is Cat.Slab or Cat.Foundation ? PlanSheet.KindOf(e) : SlabKind.Solid;
            string what = e.Cat switch
            {
                Cat.Column => "Kolonë", Cat.Beam => Footings.IsRib(e) ? "Tra themeli" : Footings.IsTie(e) ? "Tra lidhës" : "Tra", Cat.Wall => "Mur", Cat.Stair => e.Steps > 0 ? "Krah shkalle" : "Pushim shkalle",
                _ when PileDesign.IsPile(e) => "Pilotë", _ when PileDesign.IsCap(e) => "Kokë pilotash", _ when Footings.IsPad(e) => "Themel", _ when Footings.IsStrip(e) => "Themel shirit",
                _ when pk == SlabKind.Pit => "Gropë ashensori", _ when pk == SlabKind.Raft => "Radier", _ when RampDesign.IsRamp(e) => "Rampë", _ when JoistDesign.IsJoistSlab(e) => "Soletë me traveta", _ => "Soletë",
            };
            string g = t.Kind == Components.Pools ? Quantities.Pools : e.Cat switch
            {
                Cat.Column => Quantities.Columns, Cat.Beam => Quantities.Beams, Cat.Wall => Quantities.Walls, Cat.Stair => Quantities.Stairs, Cat.Foundation => Quantities.Raft,
                _ when RampDesign.IsRamp(e) => Quantities.Ramps, _ when JoistDesign.IsJoistSlab(e) => Quantities.Joists, _ => Quantities.Slabs,
            };
            return (g, t.Mark is { Length: > 0 } m ? m : e.Mark.Length > 0 ? e.Mark : e.Type, what);
        };
    }
}
