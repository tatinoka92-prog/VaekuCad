using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Pak pozicione: te kolona e pjerrët, e rrumbullakët ose te qoshja e mureve çdo shufër mbaron ku mbaron betoni i saj, dhe shufrat e së njëjtës pjesë dalin me
/// gjatësi që ndryshojnë 5–20 cm. Këtu marrin të njëjtën gjatësi dhe të njëjtat këmbë, kur mbeten në beton dhe asnjë kontroll i traut nuk prishet; kur jo të
/// gjitha munden, më të shkurtrat mbeten më vete.
/// </summary>
static class BeamTidy
{
    /// <summary>Sa ndryshojnë skajet e shufrave që konsiderohen të njëjta (mm).</summary>
    const double Near = 200;

    /// <summary>Shufra e drejtë A..B me këmbët L0, L1 (0 = pa). F0/F1: skaji te mbështetja, që mund vetëm të tërhiqet brenda.</summary>
    sealed class Bar
    {
        public required RebarSet Set; public double A, B, L0, L1, Z; public int Dir; public bool F0, F1; public required List<double> Lanes; public required List<P3> Keep; public double Len;
        public bool Same(Bar o) => Math.Abs(A - o.A) < 1 && Math.Abs(B - o.B) < 1 && Math.Abs(L0 - o.L0) < 1 && Math.Abs(L1 - o.L1) < 1;
        public void Back() { Set.Curve = Keep; Set.Length = Len; }
    }

    /// <param name="bad">Sa kontrolle nuk kalojnë me hekurin e tanishëm.</param>
    /// <param name="was">Sa nuk kalonin para se të bashkohen.</param>
    public static void Run(VkProject p, BeamLine ln, Urim r, Func<int> bad, int was)
    {
        if (!ln.Flat || ln.Model is null) return; double edge = Beams.Cover(p, ln) + r.StirrupDia - 3;
        var bars = ln.Rebar.Where(x => x.Origin == "auto" && !BeamPart.IsStirrup(x.Part)).Select(x => Of(ln, x)).OfType<Bar>().ToList(); var groups = new List<List<Bar>>();
        foreach (var kind in bars.GroupBy(b => (b.Set.Part, b.Set.Dia, b.Dir, H0: b.L0 > 0, H1: b.L1 > 0, b.F0, b.F1)))
            foreach (var b in kind.OrderBy(b => b.A).ThenBy(b => b.B))
            {
                if (groups.FirstOrDefault(g => g[0].Set.Part == b.Set.Part && g[0].Set.Dia == b.Set.Dia && g[0].Dir == b.Dir && g[0].L0 > 0 == b.L0 > 0 && g[0].L1 > 0 == b.L1 > 0 && g[0].F0 == b.F0 && g[0].F1 == b.F1
                        && g.All(o => Math.Abs(o.A - b.A) <= Near && Math.Abs(o.B - b.B) <= Near)) is { } have) have.Add(b); else groups.Add(new() { b });
            }
        groups.RemoveAll(g => g.All(b => b.Same(g[0]))); if (groups.Count == 0) return;
        // së pari të gjitha njëherësh; kur diçka prishet, çdo bashkësi më vete
        if (groups.All(g => One(ln, r, g, edge)) && bad() <= was) return;
        foreach (var b in bars) b.Back();
        foreach (var g in groups) Split(ln, r, g, edge, () => bad() <= was);
    }

    /// <summary>E gjithë bashkësia; përndryshe këmbët e gjata dhe të shkurtra veç, dhe në çdo pjesë më të shkurtrat (deri tri herë) mbeten më vete.</summary>
    static void Split(BeamLine ln, Urim r, List<Bar> g, double edge, Func<bool> ok)
    {
        bool Try(List<Bar> q) { if (q.All(b => b.Same(q[0]))) return true; foreach (bool lng in new[] { true, false }) { if (!lng && q.All(b => Math.Abs(b.L0 - q[0].L0) < 1 && Math.Abs(b.L1 - q[0].L1) < 1)) break; if (One(ln, r, q, edge, lng) && ok()) return true; } foreach (var b in q) b.Back(); return false; }
        if (Try(g)) return;
        double s0 = g.Min(b => b.L0), s1 = g.Min(b => b.L1);
        foreach (var part in g.GroupBy(b => (b.L0 > s0 + 100, b.L1 > s1 + 100)).Select(q => q.ToList()))
        {
            var left = part;
            for (int n = 0; n < 4 && left.Count > 1; n++)
            {
                if ((n > 0 || left.Count < g.Count) && Try(left)) break;
                double a = left.Max(b => b.A), e = left.Min(b => b.B); bool byA = left[0].F0 && left.Min(b => b.A) < a - 1; if (!byA && !(left[0].F1 && left.Max(b => b.B) > e + 1)) break;
                left = left.Where(b => byA ? b.A < a - 1 : b.B > e + 1).ToList();
            }
        }
    }

    /// <summary>
    /// Vendos shufrat e bashkësisë me të njëjtën gjatësi (numër fiks) dhe me këmbën më të gjatë (<paramref name="lng"/>) a më të shkurtër të tyre; jo kur
    /// ndonjëra do dilte nga betoni ose mbi 12 m.
    /// </summary>
    static bool One(BeamLine ln, Urim r, List<Bar> g, double edge, bool lng = true)
    {
        bool f0 = g[0].F0, f1 = g[0].F1; double a = f0 ? g.Max(b => b.A) : g.Min(b => b.A), e = f1 ? g.Min(b => b.B) : g.Max(b => b.B), l0 = lng ? g.Max(b => b.L0) : g.Min(b => b.L0), l1 = lng ? g.Max(b => b.L1) : g.Min(b => b.L1), len = e - a + l0 + l1;
        double to = f0 && f1 ? Num.Down(len, r.LengthStep) : Num.Up(len, r.LengthStep), more = to - len; if (to > r.MaxBarLength + 1) return false;
        if (f0 && f1) { a -= more / 2; e += more / 2; } else if (f0) e += more; else a -= more;
        foreach (var b in g)
        {
            if (!Inside(ln, b, a, l0, -1, edge) || !Inside(ln, b, e, l1, 1, edge)) return false;
            var c = new List<P3>(); var v = b.Lanes[0]; if (l0 > 0) c.Add(ln.FromPlane(new P2(a, b.Z + b.Dir * l0), v)); c.Add(ln.FromPlane(new P2(a, b.Z), v)); c.Add(ln.FromPlane(new P2(e, b.Z), v)); if (l1 > 0) c.Add(ln.FromPlane(new P2(e, b.Z + b.Dir * l1), v));
            b.Set.Curve = c; b.Set.Length = to;
        }
        return true;
    }

    /// <summary>Skaji i ri (me këmbën) mbetet në beton me mbulesën e vet; kur as skaji i vjetër nuk ishte, nuk kërkohet më shumë se ai.</summary>
    static bool Inside(BeamLine ln, Bar b, double s, double leg, int side, double edge)
    {
        if (ln.Supports.FirstOrDefault(q => q.W > 0 && s >= q.Lo - 1 && s <= q.Hi + 1) is not { Kind: SupportKind.Column or SupportKind.Wall } x) return true;
        bool At(double at, double v, double z) => ln.Solid(x, at + side * edge, v, z) && ln.Solid(x, at + side * 0.7 * edge, v + 0.7 * edge, z) && ln.Solid(x, at + side * 0.7 * edge, v - 0.7 * edge, z);
        bool Leg(double at, double v, double z) => At(at, v, z) && ln.Solid(x, at - side * edge, v, z);      // këmba nën tra: edhe faqja nga ana e hapësirës
        double own = side < 0 ? b.A : b.B, foot = side < 0 ? b.L0 : b.L1;
        return b.Lanes.All(v => At(s, v, b.Z) || !At(own, v, b.Z)) && (leg <= 0 || b.Lanes.All(v => Leg(s, v, b.Z + b.Dir * (leg + 20)) || leg <= foot + 1 && !Leg(own, v, b.Z + b.Dir * (foot + 20))));
    }

    /// <summary>Shufra e drejtë në nivel, me ose pa këmbë vertikale; null për format e tjera (e thyer, me bisht, e pjerrët).</summary>
    static Bar? Of(BeamLine ln, RebarSet x)
    {
        var c = x.Curve; if (c.Count is < 2 or > 4) return null; bool Up(P3 a, P3 b) => (a.XY - b.XY).Len < 1 && Math.Abs(a.Z - b.Z) > 1; bool h0 = Up(c[0], c[1]), h1 = c.Count > 2 && Up(c[^1], c[^2]); int i = h0 ? 1 : 0, j = c.Count - (h1 ? 2 : 1);
        if (j != i + 1 || Math.Abs(c[i].Z - c[j].Z) > 1) return null; double a = ln.PlanOf(c[i]), b = ln.PlanOf(c[j]), l0 = h0 ? Math.Abs(c[0].Z - c[i].Z) : 0, l1 = h1 ? Math.Abs(c[^1].Z - c[j].Z) : 0; if (b - a < 1) return null;
        int d0 = h0 ? Math.Sign(c[0].Z - c[i].Z) : 0, d1 = h1 ? Math.Sign(c[^1].Z - c[j].Z) : 0; if (d0 * d1 < 0) return null; double v = ln.VOf(c[i]), w = x.Dist.X * ln.V.X + x.Dist.Y * ln.V.Y;
        var s = ln.Supports; return new Bar
        {
            Set = x, A = a, B = b, L0 = l0, L1 = l1, Z = c[i].Z, Dir = d0 != 0 ? d0 : d1, F0 = h0 || s.Count > 0 && s[0].W > 0 && a <= s[0].Hi + 1, F1 = h1 || s.Count > 0 && s[^1].W > 0 && b >= s[^1].Lo - 1,
            Lanes = Enumerable.Range(0, Math.Max(1, x.Count)).Select(k => v + (x.Count > 1 ? w * k / (x.Count - 1) : 0)).ToList(), Keep = c, Len = x.Length,
        };
    }
}
