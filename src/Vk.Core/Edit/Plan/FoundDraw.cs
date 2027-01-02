using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Forca në këmbën e kolonave dhe të mureve në shfrytëzim (G + Q, kN): nga MIDAS kur ka ardhur, përndryshe nga soletat e vizatuara.</summary>
public sealed class FootLoads
{
    readonly Dictionary<string, (double N, double Uls, bool Midas)> _n = new(); readonly Dictionary<string, Element> _bars = new(); readonly Dictionary<string, List<FootAct>> _feet = new(); readonly Dictionary<string, (double N, double Uls, bool Midas)?> _walls = new(); VkProject? _p;
    /// <summary>Ka soleta mbi themele: pa to forca është vetëm pesha e kolonave.</summary>
    public bool Slabs { get; private init; }

    /// <param name="detailed">Projekti i armuar, kur është gati: fitilat kanë Ø e kolonës dhe duan lartësinë e tyre në themel.</param>
    public static FootLoads Of(VkProject p, Urim r, VkProject? detailed = null)
    {
        var res = new FootLoads { Slabs = p.Of(Cat.Slab).Any(s => s.Outline.Count >= 3), _p = p };
        foreach (var (id, n) in Takedown.Of(p, r, 1)) res._n[id] = (Math.Max(0, n), Math.Max(0, n) * r.SlsFactor, false);
        foreach (var e in p.Elements.Where(e => e.Cat is Cat.Column or Cat.Wall && e.Req is { Foot: > 0 })) { res._n[e.Id] = (e.Req!.Serve(r.SlsFactor), e.Req.Foot, true); if (e.Req.Feet is { Count: > 0 } a) res._feet[e.Id] = a; }
        foreach (var (e, q) in ForceDesign.Columns(p)) if (q.Foot > 0) { res._n[e.Id] = (q.Serve(r.SlsFactor), q.Foot, true); if (q.Feet is { Count: > 0 } a) res._feet[e.Id] = a; }
        foreach (var e in (detailed ?? p).Of(Cat.Column)) if (e.Rebar.Count > 0) res._bars[e.Id] = e;
        return res;
    }

    /// <summary>N: në shfrytëzim (G + Q); Uls: shtypja më e madhe e projektimit.</summary>
    public (double N, double Uls, bool Midas) this[Element e] => e.Cat == Cat.Wall && Wall(e) is { } w ? w : _n.GetValueOrDefault(e.Id);

    /// <summary>Muri me forcat e veta nga MIDAS, kur janë: N më e madhe e këmbës; momentet i merr vetë llogaritja e themelit.</summary>
    (double N, double Uls, bool Midas)? Wall(Element w)
    {
        if (_p?.Results is not { Walls.Count: > 0 } f || !f.Walls.ContainsKey(w.Id)) return null;
        lock (_walls)
        {
            if (_walls.TryGetValue(w.Id, out var was)) return was; var b = WallDemand.Feet(_p, new[] { w }, 1e9); WallDemand.Feet(_p, new[] { w }, Footings.StripUnit); if (b is not { Count: > 0 }) return _walls[w.Id] = null;
            double Most(bool sls) => Math.Max(0, Enumerable.Range(0, b[0].Acts.Count).Where(k => b[0].Acts[k].Service == sls).Select(k => b.Sum(x => x.Acts[k].N)).DefaultIfEmpty(0).Max()); return _walls[w.Id] = (Most(true), Most(false), true);
        }
    }
    /// <summary>Kolona me hekurat e saj, kur është armuar.</summary>
    public Element? Bars(Element e) => _bars.GetValueOrDefault(e.Id);
    public double Sum(IEnumerable<Element> l) => l.Sum(e => this[e].N);
    /// <summary>Momentet dhe prerja e këmbës nga MIDAS, ose null.</summary>
    public List<FootAct>? Feet(Element e) => _feet.GetValueOrDefault(e.Id);
    public bool Midas(IEnumerable<Element> l) => l.Any() && l.All(e => this[e].Midas);
}

/// <summary>Kontura e radierit "Nga muret": nga çfarë doli dhe sa del jashtë.</summary>
public sealed record RaftOutline(List<P2> Poly, string From);

/// <summary>Kontrolli paraprak i radierit gjatë vizatimit: presioni mesatar, qendra e forcave dhe shpimi te kolona më e ngarkuar.</summary>
public sealed record RaftCheck(double N, bool Midas, double Area, double Sigma, double Allow, double E, double Kern, Element? Worst, double Punch, double NeedH)
{
    public bool Ok => Sigma <= Allow + 0.5 && Punch <= 1 && E <= Kern;
}

/// <summary>
/// Themelet që vizatohen nga zero: radieri nga muret, themelet e veçuara dhe kokat me pilota nga forca e kolonës. Madhësinë e gjejnë po ato
/// llogaritje që armojnë themelin te fletët K-TH (<see cref="Footings"/>, <see cref="PileDesign"/>), mbi një projekt të vogël me vetëm
/// kolonat dhe themelin e provuar. Gjatësitë në mm, forcat në kN.
/// </summary>
public static partial class FoundDraw
{
    internal static P3 Base(Element c) => c.P1.Z <= c.P2.Z ? c.P1 : c.P2;
    /// <summary>Këmba e kolonës në plan.</summary>
    public static P2 Foot(Element c) => Base(c).XY;
    internal static double Up(double v, double step) => Math.Ceiling(v / step - 1e-6) * step;
    internal static P3 At(P2 q, double z) => new(Math.Round(q.X, 1), Math.Round(q.Y, 1), z);

    /// <summary>Kolonat që nisin në këtë kuotë.</summary>
    public static List<Element> Feet(VkProject p, double z) => p.Of(Cat.Column).Where(c => c.Role.Length == 0 && Math.Abs(Base(c).Z - z) <= 200).ToList();

    /// <summary>Muret që nisin në këtë kuotë.</summary>
    public static List<Element> WallFeet(VkProject p, double z) => p.Of(Cat.Wall).Where(w => w.Role.Length == 0 && Math.Abs(Math.Min(w.P1.Z, w.P2.Z) - z) <= 200).ToList();

    /// <summary>Themelet me konturë (radier, themel, shirit, kokë), pa gropat e ashensorit.</summary>
    public static IEnumerable<Element> Plates(VkProject p) => p.Of(Cat.Foundation).Where(f => f.Outline.Count >= 3 && PlanSheet.KindOf(f) != SlabKind.Pit);

    /// <summary>Themeli që është tashmë nën këtë pikë, ose null.</summary>
    public static Element? Under(VkProject p, P2 q, double z) => Plates(p).Where(f => Math.Abs(f.Outline.Max(o => o.Z) - z) <= 300 && Geo.Inside(f.Outline.Select(o => o.XY).ToList(), q))
        .OrderBy(f => Math.Abs(Geo.Area(f.Outline.Select(o => o.XY).ToList()))).FirstOrDefault();

    /// <summary>Projekti i vogël ku provohet një themel: kopje pa armim e kolonave me forcën e tyre, dhe elementet e reja.</summary>
    /// <summary>Kolonat që bien mbi vijën e një muri (muri i bazamentit): muri ua shpërndan forcën; ajo e qoshes ndahet mes mureve të saj.</summary>
    public static List<(Element C, double Share)> WallCols(VkProject p, Element w, double z)
    {
        bool On(Element k, Element c) => k.PlanLength > 200 && Geo.DistToSeg(Base(c).XY, k.P1.XY, k.P2.XY) < k.B / 2 + Math.Min(c.B, c.H > 0 ? c.H : c.B) / 2 - 10; var walls = WallFeet(p, z);
        return Feet(p, z).Where(c => On(w, c)).Select(c => (c, 1.0 / Math.Max(1, walls.Count(k => On(k, c))))).ToList();
    }

    /// <summary>
    /// Sa del themeli i një muri përtej skajit të tij: te qoshja deri te faqja e jashtme e themelit të murit tjetër (<paramref name="half"/>), te kolona e
    /// skajit 10 cm pas saj. Përndryshe katrori i qoshes dhe gjysma e kolonës mbeten pa themel.
    /// </summary>
    internal static double Past(VkProject p, Element w, P2 end, P2 way, double z, double half)
    {
        double t = 0; var u = (w.P2.XY - w.P1.XY).Unit;
        if (WallFeet(p, z).Any(o => o != w && Math.Abs((o.P2.XY - o.P1.XY).Unit.Cross(u)) > 0.3 && ((o.P1.XY - end).Len < 200 || (o.P2.XY - end).Len < 200))) t = half;
        foreach (var c in Feet(p, z).Where(c => (Base(c).XY - end).Len < 1500)) { var o = PlanEl.Outline(c).Select(q => q - end).ToList(); if (o.Min(q => q.Dot(way)) < 50 && o.Min(q => q.Dot(way.Perp)) < 0 && o.Max(q => q.Dot(way.Perp)) > 0) t = Math.Max(t, o.Max(q => q.Dot(way)) + 100); }
        return t;
    }

    /// <summary>Kolonat që kanë nevojë për themelin e tyre: jo ato brenda një muri, që i merr shiriti nën të.</summary>
    public static List<Element> Alone(VkProject p, double z) { var on = WallFeet(p, z).SelectMany(w => WallCols(p, w, z)).Select(x => x.C).ToHashSet(); return Feet(p, z).Where(c => !on.Contains(c)).ToList(); }

    static VkProject Trial(VkProject p, Urim r, FootLoads n, IEnumerable<Element> held, IEnumerable<Element> made, Func<Element, double>? share = null)
    {
        // muret me forcat e tyre nga MIDAS: edhe momenti në planin e tyre hyn te përmasat, si te kontrolli
        var q = new VkProject { Info = p.Info, Levels = p.Levels, Results = held.Any(e => e.Cat == Cat.Wall) && held.Where(e => e.Cat == Cat.Wall).All(e => n[e].Midas) ? p.Results : null };
        foreach (var e in held)
        {
            var c = e.Shell(); c.Mark = e.Mark; double k = share?.Invoke(e) ?? 1; var b = n.Bars(e); if (b is not null) c.Rebar = b.Rebar;
            c.Req = new Requirement { NEd = Math.Max(1, n[e].Uls * k), NSls = Math.Max(0.7, n[e].N * k), AsLong = b?.Req?.AsLong ?? e.Req?.AsLong ?? 0, Source = "plani", Feet = share is null || q.Results is not null ? n.Feet(e)?.Select(a => a.Part(k)).ToList() : null }; q.Elements.Add(c);
        }
        foreach (var e in made) q.Elements.Add(e.Shell());
        return q;
    }

    // ================================================================================================ drejtimet dhe fqinjët

    /// <summary>Drejtimet e akseve të drejta të projektit (secili edhe pingul me të), në radianë 0…π.</summary>
    public static List<double> Directions(VkProject p)
    {
        var res = new List<double>();
        void Put(double a) { a = ((a % Math.PI) + Math.PI) % Math.PI; if (Math.PI - a < 0.005) a = 0; if (!res.Any(x => Math.Abs(x - a) < 0.02 || Math.PI - Math.Abs(x - a) < 0.02)) res.Add(a); }
        foreach (var g in p.Grids.Where(g => g.C is null && (g.B - g.A).Len > 1)) { var u = (g.B - g.A).Unit; double a = Math.Atan2(u.Y, u.X); Put(a); Put(a + Math.PI / 2); }
        if (res.Count == 0) { Put(0); Put(Math.PI / 2); }
        return res;
    }

    /// <summary>
    /// Kolonat fqinje që lidhen me tra: atje ku i lidh trau i katit sipër; kolona që s'ka asnjë tra lidhet me më të afërtën në drejtimet e akseve
    /// (deri 12 m), pa kolonë ose mur në mes.
    /// </summary>
    public static List<(Element A, Element B)> Neighbours(VkProject p, double z)
    {
        var feet = Feet(p, z); var res = new List<(Element, Element)>(); var seen = new HashSet<(string, string)>(); if (feet.Count < 2) return res;
        var at = feet.Select(c => (E: c, P: Base(c).XY, R: Math.Max(c.B, c.H) / 2)).ToList(); var walls = WallFeet(p, z);
        void Put(Element a, Element b)
        {
            if (a == b) return; var k = string.CompareOrdinal(a.Id, b.Id) < 0 ? (a.Id, b.Id) : (b.Id, a.Id); if (!seen.Add(k)) return;
            // muri i bazamentit që shkon nga njëra te tjetra i lidh vetë
            P2 u = Base(a).XY, v = Base(b).XY - u; double len = v.Len; if (len < 500) return; var d = v / len;
            double on = walls.Where(w => Math.Abs((w.P2.XY - w.P1.XY).Unit.Cross(d)) < 0.05 && Math.Abs(((w.P1.XY + w.P2.XY) / 2 - u).Dot(d.Perp)) < Math.Max(a.B, b.B) / 2 + w.B)
                .Sum(w => { double t0 = (w.P1.XY - u).Dot(d), t1 = (w.P2.XY - u).Dot(d); return Math.Max(0, Math.Min(len, Math.Max(t0, t1)) - Math.Max(0, Math.Min(t0, t1))); });
            if (on < 0.6 * len) res.Add((a, b));
        }
        // trarët e katit sipër: kolonat përgjatë çdo vije, njëra pas tjetrës
        double up = feet.Select(c => Math.Max(c.P1.Z, c.P2.Z)).DefaultIfEmpty(z).Min(); var paired = new HashSet<string>();
        var beams = p.Of(Cat.Beam).Where(b => b.Role.Length == 0 && Math.Max(b.P1.Z, b.P2.Z) > z + 1000 && Math.Max(b.P1.Z, b.P2.Z) <= up + 700).ToList();
        foreach (var c in at)
            foreach (var b in beams)
            {
                P2 a0 = b.P1.XY, u = (b.P2.XY - a0).Unit; double len = (b.P2.XY - a0).Len; if (len < 300) continue; double t = (c.P - a0).Dot(u); if (Math.Abs((c.P - a0).Dot(u.Perp)) > c.R + b.B / 2 || t < -c.R - 100 || t > len + c.R + 100) continue;
                foreach (int s in new[] { 1, -1 }) if (Next(c.P, u * s, 14000, c.E, beams) is { } o) { Put(c.E, o); paired.Add(c.E.Id); paired.Add(o.Id); }
            }
        var dirs = Directions(p);
        foreach (var c in at.Where(c => !paired.Contains(c.E.Id))) foreach (double a in dirs) foreach (int s in new[] { 1, -1 }) if (Next(c.P, new P2(Math.Cos(a), Math.Sin(a)) * s, 12000, c.E, null) is { } o) Put(c.E, o);
        return res;

        // kolona e parë në këtë drejtim; me trarë: vetëm kur gjithë rruga deri te ajo ka tra
        Element? Next(P2 q, P2 d, double max, Element self, List<Element>? by)
        {
            var n = at.Where(o => o.E != self).Select(o => (o.E, o.R, T: (o.P - q).Dot(d), S: Math.Abs((o.P - q).Dot(d.Perp)))).Where(o => o.T > 300 && o.T < max && o.S <= (by is null ? 400 : o.R + 150)).OrderBy(o => o.T).FirstOrDefault();
            if (n.E is null || by is null) return n.E;
            double got = by.Where(b => Math.Abs((b.P2.XY - b.P1.XY).Unit.Cross(d)) < 0.03 && Math.Abs((b.P1.XY - q).Dot(d.Perp)) < 400).Sum(b => { double t0 = (b.P1.XY - q).Dot(d), t1 = (b.P2.XY - q).Dot(d); return Math.Max(0, Math.Min(n.T, Math.Max(t0, t1)) - Math.Max(0, Math.Min(t0, t1))); });
            return got > 0.7 * n.T ? n.E : null;
        }
    }

    // ================================================================================================ radieri

    /// <summary>
    /// Kontura e radierit me dalje <paramref name="over"/>: faqja e jashtme e mureve të bazamentit kur rrethojnë kolonat; përndryshe trarët dhe
    /// kolonat e skajit, ose në fund mbështjellësja e kolonave. Null kur nuk ka asgjë mbi të.
    /// </summary>
    public static RaftOutline? Raft(VkProject p, double z, double over)
    {
        var feet = Feet(p, z); var walls = WallFeet(p, z); if (feet.Count + walls.Count == 0) return null;
        List<P2> Grow(List<P2> q)
        {
            if (Geo.Area(q) < 0) q.Reverse(); q = Geo.Clean(q, 5); if (over > 1) q = Geo.Clean(Outward(q, over), 5);
            return q.Select(v => new P2(Math.Round(v.X), Math.Round(v.Y))).ToList();
        }
        double Held(List<P2> q) { var at = feet.Select(c => Base(c).XY).Concat(walls.Select(w => (w.P1.XY + w.P2.XY) / 2)).ToList(); return at.Count == 0 ? 1 : at.Count(v => Geo.Inside(q, v) || Geo.DistToPoly(q, v) < 400) / (double)at.Count; }
        // muret me qoshet e mbyllura: kontura më e madhe e bashkimit është faqja e jashtme
        List<P2>? Ring(IEnumerable<List<P2>> parts, double close)
        {
            var l = parts.Where(q => q.Count >= 3).Select(q => { if (Geo.Area(q) < 0) q.Reverse(); return q; }).ToList(); if (l.Count == 0) return null;
            var u = Region2.Union(l.Select(q => Region2.Of(q))).Where(q => q.Count >= 3).ToList(); if (u.Count == 0) return null; var big = u.MaxBy(q => Math.Abs(Geo.Area(q)))!; if (Geo.Area(big) < 0) big.Reverse();
            return Math.Abs(Geo.Area(big)) < close ? null : big;
        }
        static List<P2> Band(P2 a, P2 b, double w, double ext) { var u = (b - a).Unit; a -= u * ext; b += u * ext; var n = u.Perp * (w / 2); return new() { a - n, b - n, b + n, a + n }; }
        // muri me një skaj të lirë (rampa, krahu jashtë) nuk e mbyll konturën: hiqet, derisa mbeten vetëm ata që mbyllen
        var shut = walls.ToList();
        for (bool any = true; any && shut.Count > 0;)
        {
            var body = shut.ToDictionary(w => w, w => PlanEl.Outline(w)); bool Meets(Element w, P2 q) => shut.Any(o => o != w && (Geo.Inside(body[o], q) || Geo.DistToPoly(body[o], q) < 250)) || feet.Any(c => shut.Any(o => o != w && Geo.DistToPoly(body[o], Base(c).XY) < c.B + c.H) && (Base(c).XY - q).Len < Math.Max(c.B, c.H));
            any = shut.RemoveAll(w => !Meets(w, w.P1.XY) || !Meets(w, w.P2.XY)) > 0;
        }
        if (shut.Count >= 3)
        {
            var ring = Ring(shut.Select(w => CurveAxis.Of(w) is { } ax ? ax.Band(0, ax.Len, -w.B / 2, w.B / 2) : Band(w.P1.XY, w.P2.XY, w.B, w.B / 2)), 4e6);
            if (ring is not null && Held(ring) >= 0.85) { var q = Tidy(ring, 300); if (!PlanEdit.SelfCuts(q) && Grow(q) is var g && !PlanEdit.SelfCuts(g)) return new(g, "muret e bazamentit"); }
        }
        if (feet.Count + walls.Count < 3) return null;
        // trarët e skajit të katit sipër me kolonat dhe muret
        double up = feet.Select(c => Math.Max(c.P1.Z, c.P2.Z)).Concat(walls.Select(w => Math.Min(w.P1.Z, w.P2.Z) + w.H)).Min();
        var net = p.Of(Cat.Beam).Where(b => b.Role.Length == 0 && Math.Abs(Math.Max(b.P1.Z, b.P2.Z) - up) < 700).Select(b => Band(b.P1.XY, b.P2.XY, b.B, b.B / 2)).Concat(walls.Select(w => PlanEl.Outline(w))).Concat(feet.Select(c => PlanEl.Outline(c))).ToList(); int whole = net.Count;
        // kafazi pak centimetra larg kolonës së skajit: hapësira mes tyre mbyllet, përndryshe kontura do të hynte prej saj brenda ndërtesës
        static P2 Near(P2 q, Element w) { P2 a = w.P1.XY, d = w.P2.XY - a; double l = d.Dot(d); return l < 1 ? a : a + d * Math.Clamp((q - a).Dot(d) / l, 0, 1); }
        foreach (var w in walls)
        {
            foreach (var c in feet) { P2 q = Base(c).XY, k = Near(q, w); double gap = (k - q).Len - w.B / 2 - Math.Max(c.B, c.H) / 2; if (gap > -200 && gap < 1000 && (k - q).Len > 50) net.Add(Band(q, k, Math.Max(w.B, Math.Min(c.B, c.H > 0 ? c.H : c.B)), 0)); }
            foreach (var o in walls.Where(o => o != w)) foreach (var q in new[] { w.P1.XY, w.P2.XY }) { var k = Near(q, o); if ((k - q).Len is > 50 and < 1000) net.Add(Band(q, k, Math.Max(w.B, o.B), 0)); }
        }
        if (whole > feet.Count + walls.Count + 2 && Ring(net, 4e6) is { } edge && Held(edge) >= 0.95) { var q = Tidy(edge, 700); if (!PlanEdit.SelfCuts(q) && Held(q) >= 0.95 && Grow(q) is var g && !PlanEdit.SelfCuts(g)) return new(g, "trarët dhe kolonat e skajit"); }
        var hull = Dig.Hull(feet.Select(c => PlanEl.Outline(c)).Concat(walls.Select(w => PlanEl.Outline(w))).SelectMany(q => q));
        return hull.Count >= 3 && Math.Abs(Geo.Area(hull)) > 1e6 ? new(Grow(hull), "kolonat e skajit") : null;
    }

    /// <summary>Kontura (kundër orës) e zgjeruar: qoshja e mprehtë pritet, që të mos dalë majë e gjatë.</summary>
    internal static List<P2> Outward(IReadOnlyList<P2> q, double d)
    {
        int n = q.Count; var res = new List<P2>();
        for (int i = 0; i < n; i++)
        {
            P2 p = q[i], u = (p - q[(i + n - 1) % n]).Unit, v = (q[(i + 1) % n] - p).Unit, a = u.Perp * -1, b = v.Perp * -1; double cr = u.Cross(v), dot = u.Dot(v);
            if (cr > 0 && dot < -0.2) { res.Add(p + (a + u) * d); res.Add(p + (b - v) * d); }
            else { var m = a + b; double l = m.Dot(m); res.Add(l < 1e-6 ? p + a * d : p + m * (2 * d / l)); }
        }
        return res;
    }

    /// <summary>Heq dhëmbët e kolonave që dalin nga vija e skajit (deri <paramref name="tooth"/> mm), gjithmonë duke e çuar konturën jashtë.</summary>
    static List<P2> Tidy(List<P2> ring, double tooth) => tooth <= 0 ? Geo.Clean(ring, 5) : Dig.Smooth(Geo.Clean(ring, 5), tooth);

    /// <summary>Kontrolli i radierit para se të vendoset: pesha e vet, kolonat dhe muret brenda konturës; shpimi si te themeli me po këtë presion.</summary>
    public static RaftCheck Check(VkProject p, Urim r, FootLoads n, IReadOnlyList<P2> poly, double h, double z)
    {
        r = r.For(p.Info); var q = poly.ToList(); double area = Math.Abs(Geo.Area(q)) / 1e6; var cols = Feet(p, z).Where(c => Geo.Inside(q, Base(c).XY)).ToList(); var walls = WallFeet(p, z).Where(w => Geo.Inside(q, (w.P1.XY + w.P2.XY) / 2)).ToList();
        var all = cols.Concat(walls).ToList(); double sum = n.Sum(all), sigma = area < 0.01 ? 0 : sum / area + 25 * h / 1000;
        // largësia e forcës nga qendra e pllakës, krahasuar me bërthamën (gjysma e gjashtës së përmasës)
        var c0 = Geo.Centroid(q); double e = 0, kern = 1; if (sum > 1) { var at = all.Aggregate(new P2(0, 0), (s, x) => s + (x.Cat == Cat.Wall ? (x.P1.XY + x.P2.XY) / 2 : Base(x).XY) * n[x].N) / sum; e = (at - c0).Len; var bb = Geo.BoundsOf(q); kern = Math.Min(bb.W, bb.H) / 6; }
        var worst = cols.OrderByDescending(c => n[c].N / Math.Max(1, c.B + c.H)).FirstOrDefault(); double punch = 0, need = h;
        if (worst is not null && n[worst].N > 1 && sum > 1)
        {
            punch = Ratio(h); if (punch > 1) for (need = Up(h + 1, 50); need < 2500 && Ratio(need) > 1; need += 50) { }
            double Ratio(double t)
            {
                // katrori rreth kolonës që mban vetë forcën e saj me presionin mesatar të kolonave dhe mureve
                double side = Math.Max(Math.Sqrt(n[worst].N / (sum / area)) * 1000, Math.Max(worst.B, worst.H) + 400); var c = Base(worst).XY; var f = Plate("prova", "THEMEL I VEÇUAR", Box(c, 0, side, side), t, z);
                try { return Footings.Run(Trial(p, r, n, new[] { worst }, new[] { f }), r).Pads.Select(x => x.PunchRatio).DefaultIfEmpty(0).Max(); } catch { return 0; }
            }
        }
        return new(sum, n.Midas(all), area, sigma, r.SoilAllow, e, kern, worst, punch, need);
    }

    internal static List<P2> Box(P2 c, double angle, double b, double h, double dx = 0, double dy = 0) =>
        new[] { new P2(-b / 2 + dx, -h / 2 + dy), new P2(b / 2 + dx, -h / 2 + dy), new P2(b / 2 + dx, h / 2 + dy), new P2(-b / 2 + dx, h / 2 + dy) }.Select(q => c + q.Rot(angle)).ToList();

    internal static Element Plate(string id, string type, IReadOnlyList<P2> poly, double h, double z) =>
        new() { Id = id, Cat = Cat.Foundation, Type = type, B = h, Outline = poly.Select(q => At(q, z)).ToList() };
}
