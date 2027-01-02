using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>Brinja tërthore te buza e një hapjeje: mban brinjët e prera dhe mbështetet te brinjët e dyfishta (ose trarët) anash hapjes.</summary>
internal sealed class JoistHead
{
    /// <summary>Drejtimi i brinjëve; <see cref="Side"/> = ana e hapjes (−1 para saj, +1 pas saj) dhe <see cref="Face"/> = buza e hapjes, sipas U-së.</summary>
    public P2 U { get; init; }
    public int Side { get; init; }
    public double Face { get; init; }
    /// <summary>Gjerësia e brinjës tërthore.</summary>
    public double Wd { get; init; }
    /// <summary>Faqet e dy mbështetjeve (sipas U.Perp), sa hyn shufra në secilën dhe boshti i brinjës anësore (null = tra, mur ose kolonë).</summary>
    public double A { get; internal set; }
    public double B { get; internal set; }
    public double[] T { get; } = new double[2];
    public double?[] Side2 { get; } = new double?[2];
    /// <summary>Brinjët e prera: boshti dhe gjatësia nga faqja e mbështetjes deri te brinja tërthore.</summary>
    public List<(double V, double Ln)> Cut { get; } = new();
    public double Mid => Face + Side * Wd / 2;
    public double Ln => B - A;
    public P2 At(double v) => U * Mid + U.Perp * v;
    /// <summary>Momenti (kNm), prerja (kN), shufrat poshtë dhe sipër, stafat.</summary>
    public double M { get; internal set; }
    public double V { get; internal set; }
    public double As { get; internal set; }
    public double VRd { get; internal set; }
    public int Dia { get; internal set; } = 12;
    public int StDia { get; internal set; } = 8;
    public double StS { get; internal set; } = 150;
}

/// <summary>Hapja e vogël (kanal) te travetat në një drejtim: brinjët tërthore te buzat dhe brinjët e shtuara anash.</summary>
internal sealed class JoistTrim
{
    public IReadOnlyList<P2> Hole { get; init; } = null!;
    /// <summary>Drejtimi i brinjëve të cilave u përket (te të kryqëzuarat janë dy).</summary>
    public P2 U { get; init; }
    public double U0 { get; init; }
    public double U1 { get; init; }
    public double V0 { get; init; }
    public double V1 { get; init; }
    public List<JoistHead> Heads { get; } = new();
    /// <summary>Brinjët e shtuara ngjitur me ato anësore: boshti i brinjës dhe i shoqes së saj.</summary>
    public List<(double Rib, double Twin)> Twins { get; } = new();
    /// <summary>Brinja anësore që zhvendoset deri te buza e hapjes, që të mos hyjë në të: boshti sipas blloqeve dhe ai i vërteti.</summary>
    public List<(double Nom, double To)> Moves { get; } = new();
}

public static partial class PlanSheet
{
    /// <summary>Hapja më e gjerë se kaq, ose që pret më shumë brinjë, kërkon tra rreth saj (mm).</summary>
    internal const double TrimMost = 2000; internal const int TrimRibs = 4;

    /// <summary>Hapja që hyn brenda një blloku (tub, kasetë) nuk pret asnjë brinjë.</summary>
    internal static bool InBlock(double w, double h, double block) => Math.Min(w, h) <= 300 && Math.Max(w, h) <= block;

    /// <summary>
    /// Travetat në një drejtim rreth hapjeve deri 2 m (docs/TRAVETAT_MODELET.md): brinjët e prera mbështeten te një brinjë tërthore në buzë të hapjes,
    /// ajo te brinjët anash, që dyfishohen. Kur anash s'ka as brinjë të plotë as tra, ose kur brinja e prerë nuk mbështetet as në anën tjetër, hapja
    /// mbetet pa këtë zgjidhje dhe brinjët llogariten si konsola. Te travetat e kryqëzuara, për drejtimin <paramref name="dir"/>, vetëm zhvendosja e brinjës
    /// që do të hynte te hapja me një pjesë të gjerësisë: brinjët e prera i mbajnë ato të drejtimit tjetër.
    /// </summary>
    internal static List<JoistTrim> Trims(Panel pn, Urim r, IEnumerable<IReadOnlyList<P2>> obstacles, int dir = 0)
    {
        var res = new List<JoistTrim>();
        bool cross = pn.S.Kind == SlabKind.JoistCross; if (pn.S.Kind != SlabKind.JoistOne && !cross || pn.Rect is not null || pn.Area.Cells.Count == 0 || pn.S.Holes.Count == 0) return res;
        var ds = JoistDirs(pn); if (dir >= ds.Length) return res; var u = ds[dir]; var v = u.Perp; double rib = r.JoistRib, m = rib + r.JoistBlock, wd = r.JoistPrecast ? rib : r.JoistDistWidth, g = pn.Area.G;
        double ax = pn.Grid(v, r.JoistBlock, rib) + m / 2, umin = pn.Area.Cells.Min(q => q.Dot(u)) - g, umax = pn.Area.Cells.Max(q => q.Dot(u)) + g, vmin = pn.Area.Cells.Min(q => q.Dot(v)) - g, vmax = pn.Area.Cells.Max(q => q.Dot(v)) + g;
        var bb = Geo.BoundsOf(pn.Area.Cells).Inflate(1500); var near = obstacles.Where(o => o.Count >= 3).Select(o => (P: o, B: Geo.BoundsOf(o))).Where(o => o.B.Overlaps(bb)).ToList();
        var holes = pn.S.Holes.Where(h => h.Count >= 3).ToList(); const double st = 25;
        bool Sup(P2 q) => near.Any(o => o.B.Contains(q) && Geo.Inside(o.P, q));
        int In(P2 q) => holes.FindIndex(h => Geo.Inside(h, q));
        // nga pika sipas drejtimit: sa larg është mbështetja (Hole = −1) ose hapja tjetër; null kur soleta mbaron më parë
        (double Len, int Hole)? Reach(P2 q, P2 dir, double most)
        {
            double gone = 0;
            for (double t = 0; t <= most; t += st)
            {
                var x = q + dir * t; if (Sup(x)) return (t, -1);
                if (In(x) is >= 0 and var h) return (t, h);
                if (Geo.Inside(pn.S.Outer, x)) gone = 0; else if ((gone += st) > 80) return null;   // konturi mbaron pak para faqes së traut
            }
            return null;
        }
        var of = new Dictionary<JoistTrim, int>(); var far = new Dictionary<JoistHead, List<int>>();
        // dy kalime: më parë brinjët që zhvendosen anash hapjeve, pastaj brinjët tërthore, që mbështeten te vendi i vërtetë i tyre
        var moves = new List<(double Nom, double To)>();
        for (int pass = 0; pass < 2; pass++) foreach (var h in holes)
        {
            double u0 = h.Min(q => q.Dot(u)), u1 = h.Max(q => q.Dot(u)), v0 = h.Min(q => q.Dot(v)), v1 = h.Max(q => q.Dot(v));
            bool small = InBlock(u1 - u0, v1 - v0, r.JoistBlock); if (u1 < umin || u0 > umax || v1 < vmin || v0 > vmax) continue;
            var cut = new List<double>(); for (double a = ax + Math.Ceiling((v0 + 1 - ax) / m) * m; a < v1 - 1; a += m) if (a > vmin && a < vmax) cut.Add(a);
            bool big = v1 - v0 > TrimMost || cut.Count > TrimRibs;
            var tr = new JoistTrim { Hole = h, U = u, U0 = u0, U1 = u1, V0 = v0, V1 = v1 };
            // brinja e plotë nga mbështetja në mbështetje, me gjithë gjerësinë jashtë çdo hapjeje
            bool Full(double x) => new[] { -rib / 2 + 5, 0, rib / 2 - 5 }.All(o => { var z = u * ((u0 + u1) / 2) + v * (x + o); return Reach(z, u, umax - umin + 500) is { Hole: < 0 } && Reach(z, u * -1, umax - umin + 500) is { Hole: < 0 }; });
            // vendi i ri i brinjës e lë atë mes të njëjtave mbështetje (ose të njëjtës hapje tjetër) si i pari
            bool Same(double x, double nom)
            {
                int? End(double y, int s) => Reach(u * ((u0 + u1) / 2) + v * y, u * s, umax - umin + 500)?.Hole;
                return new[] { -1, 1 }.All(s => End(nom, s) is { } was && new[] { -rib / 2 + 5, 0, rib / 2 - 5 }.All(o => End(x + o, s) == was));
            }
            // brinja anash që do të hynte te hapja me një pjesë të gjerësisë derdhet ngjitur me buzën, edhe kur hapja nuk pret asnjë brinjë
            double Side(int k) => ax + (k == 0 ? Math.Floor((v0 + 1 - ax) / m) : Math.Ceiling((v1 - 1 - ax) / m)) * m;
            for (int k = 0; k < 2; k++) { double sg = k == 0 ? -1 : 1, e = k == 0 ? v0 : v1, side = Side(k); if ((side - e) * sg < rib / 2 && !Sup(u * ((u0 + u1) / 2) + v * (e + sg * rib / 2)) && (Full(e + sg * rib / 2) || Same(e + sg * rib / 2, side + 2 * sg))) tr.Moves.Add((side, e + sg * rib / 2)); }
            if (cross) { if (pass == 0 && tr.Moves.Count > 0) { res.Add(tr); of[tr] = holes.IndexOf(h); } continue; }
            if (pass == 0) { moves.AddRange(tr.Moves); if (!(small && cut.Count == 1)) continue; }
            // hapja e vogël mbi një brinjë: brinja ndahet në dy, ngjitur me hapjen nga të dyja anët
            if (small && cut.Count == 1)
            {
                var to = new[] { v0 - rib / 2, v1 + rib / 2 }.Where(x => !tr.Moves.Any(q => Math.Abs(q.To - x) < 1)).Where(Full).ToList();
                if (pass == 0) { if (to.Count > 0) moves.Add((cut[0], to[0])); continue; }
                if (to.Count > 0) { tr.Moves.Add((cut[0], to[0])); if (to.Count > 1) tr.Twins.Add((to[0], to[1])); res.Add(tr); of[tr] = holes.IndexOf(h); continue; }
            }
            if (cut.Count == 0 || big) { if (tr.Moves.Count > 0) { res.Add(tr); of[tr] = holes.IndexOf(h); } continue; }
            foreach (int s in new[] { -1, 1 })
            {
                var hd = new JoistHead { U = u, Side = s, Face = s < 0 ? u0 : u1, Wd = wd }; var to = new List<int>(); bool ok = true;
                foreach (var a in cut)
                {
                    if (Reach(u * (hd.Face + s) + v * a, u * s, umax - umin + 500) is not { } e) { ok = false; break; }
                    if (e.Len >= wd + 150) { hd.Cut.Add((a, e.Len - wd)); to.Add(e.Hole); }   // më pak: rripi te trau derdhet i plotë
                }
                if (!ok || hd.Cut.Count == 0) continue;
                // anash: trau (muri, kolona) përpara brinjës së parë të plotë, ose vetë ajo brinjë
                var twins = new List<(double, double)>();
                for (int k = 0; k < 2 && ok; k++)
                {
                    double sg = k == 0 ? -1 : 1, e = k == 0 ? v0 : v1, side = Side(k);
                    if (Reach(u * hd.Mid + v * (e + sg), v * sg, Math.Abs(side - e)) is { } b)
                    {
                        if (b.Hole >= 0) { ok = false; break; }
                        double t = 0; while (t < 400 && Sup(u * hd.Mid + v * (e + sg * (b.Len + t + st)))) t += st;
                        if (t < 100) { ok = false; break; }
                        Set(hd, k, e + sg * b.Len, Math.Min(t, 300), null); continue;
                    }
                    double nom = side; if (moves.Where(x => Math.Abs(x.Nom - nom) < 1 && (x.To - e) * sg > rib / 2 - 1).Select(x => (double?)x.To).FirstOrDefault() is { } away) side = away;
                    double at = (side - e) * sg; if (at < rib / 2) { side = e + sg * rib / 2; at = rib / 2; }
                    if (!Full(side)) { ok = false; break; }
                    // shoqja e brinjës anësore: nga ana e hapjes kur ka vend, përndryshe nga ana tjetër (pranë traut paralel nuk duhet)
                    bool inner = at - rib / 2 >= rib - 1 && Full(side - sg * rib); double twin = inner ? side - sg * rib : side + sg * rib;
                    bool beam = !inner && Sup(u * hd.Mid + v * (twin + sg * rib / 2));
                    // pa vend për shoqen (hapje tjetër ngjitur): brinja anësore mbetet një dhe llogaritet me ngarkesën e vet të plotë
                    bool pair = !beam && Full(twin); if (pair) twins.Add((side, twin));
                    Set(hd, k, inner ? side - sg * 1.5 * rib : e + sg * Math.Max(0, at - rib / 2), pair || beam ? 2 * rib : rib, side);
                }
                if (!ok) continue;
                tr.Heads.Add(hd); far[hd] = to; foreach (var t in twins) if (!tr.Twins.Any(x => Math.Abs(x.Rib - t.Item1) < 1)) tr.Twins.Add(t);
            }
            if (tr.Heads.Count > 0 || tr.Moves.Count > 0) { res.Add(tr); of[tr] = holes.IndexOf(h); }
        }
        // brinja mes dy hapjeve mbështetet vetëm kur edhe tjetra ka brinjën e vet tërthore
        for (bool again = true; again;)
        {
            again = false;
            foreach (var t in res) again |= t.Heads.RemoveAll(h => far[h].Any(i => i >= 0 && !res.Any(o => of[o] == i && o.Heads.Any(x => x.Side == -h.Side)))) > 0;
            foreach (var t in res) if (t.Heads.Count == 0 && !InBlock(t.U1 - t.U0, t.V1 - t.V0, r.JoistBlock)) t.Twins.Clear();
            res.RemoveAll(t => t.Heads.Count == 0 && t.Moves.Count == 0);
        }
        // brinja e zhvendosur anash një hapjeje që pritet nga një tjetër: ngarkon brinjën tërthore atje ku është
        foreach (var hd in res.SelectMany(t => t.Heads)) for (int i = 0; i < hd.Cut.Count; i++)
            if (res.SelectMany(t => t.Moves).Where(x => Math.Abs(x.Nom - hd.Cut[i].V) < 5).Select(x => (double?)x.To).FirstOrDefault() is { } to) hd.Cut[i] = (to, hd.Cut[i].Ln);
        return res;
        static void Set(JoistHead h, int k, double at, double t, double? rib) { if (k == 0) h.A = at; else h.B = at; h.T[k] = t; h.Side2[k] = rib; }
    }
}
