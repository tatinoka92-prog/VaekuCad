using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// Pilotat nën radier kur largësia lihet "vetë": sa do forca, jo sa nxë radieri. Pilotat vihen aty ku zbret ngarkesa – nën çdo kolonë, nën muret dhe nën
/// kafazin – dhe numri rritet vetëm te ai grup ku pilota më e ngarkuar e kalon aftësinë (reaksionet dalin nga pllaka mbi susta, <see cref="PileDemand"/>).
/// Mes tyre shtohet një pilotë vetëm kur hapësira e radierit do të ishte shumë e madhe për trashësinë e tij.
/// </summary>
public static partial class FoundDraw
{
    sealed class PileGroup
    {
        public string Kind = ""; public P2 At; public double Angle; public int N = 1; public double W, H; public List<P2> Piles = new(); public int Nx = 2, Ny = 2; public bool Full;
    }

    /// <summary>Pjesa e aftësisë që shfrytëzohet para analizës: shpërndarja mes pilotave te MIDAS del pak ndryshe.</summary>
    internal const double PileReserve = 0.9;

    /// <summary>Reaksioni në shfrytëzim (kN) i çdo pilote nën radier për këto pozicione.</summary>
    internal static double[] RaftReactions(Element raft, IReadOnlyList<P2> at, PileSpec s, List<RaftLoad> loads, Urim r, string cls)
    {
        double head = raft.Outline.Max(q => q.Z) - raft.B; var piles = at.Select((q, i) => new Element { Id = $"p{i}", Cat = Cat.Foundation, Role = "pilotë", B = s.D, H = s.D, P1 = new P3(q.X, q.Y, head - s.Length), P2 = new P3(q.X, q.Y, head) }).ToList();
        var n = PileDemand.Spread(raft, piles, loads, r, cls); return piles.Select(q => n[q.Id].Serve).ToArray();
    }

    /// <summary>
    /// Grupet nën kolona kur dalin të rregullta (dy pilota nën çdo kolonë, kafazi në qendër); te objekti i rëndë ku grupet do të përziheshin,
    /// rrjeta e barabartë më e rrallë që mban. Forma e zgjedhur me dorë respektohet.
    /// </summary>
    internal static List<P2>? RaftLayout(VkProject p, Urim r, Element raft, PileSpec s, double angle, IReadOnlyList<P2> there, Func<P2, bool> free)
    {
        if (there.Count > 0) return RaftPiles(p, r, raft, s, angle, there, free, out _); if (s.Form == PileLayout.Grid) return RaftGrid(p, r, raft, s, angle, free);
        var g = RaftPiles(p, r, raft, s, angle, there, free, out bool neat); if (g is not null && (neat || s.Form == PileLayout.Groups)) return g; var grid = RaftGrid(p, r, raft, s, angle, free); return g is null || grid is not null && grid.Count <= 1.2 * g.Count ? grid ?? g : g;
    }

    /// <summary>Pozicionet e reja; bosh kur ato që janë mjaftojnë, null kur nuk gjendet zgjidhje (atëherë rrjeta 3Ø).</summary>
    /// <param name="neat">Asnjë pilotë jashtë grupeve dhe asnjë kolonë me më shumë se 5 pilota.</param>
    internal static List<P2>? RaftPiles(VkProject p, Urim r, Element raft, PileSpec s, double angle, IReadOnlyList<P2> there, Func<P2, bool> free, out bool neat)
    {
        neat = true; bool tidy = true;
        double min = Up(r.PileSpacing * s.D, 50), limit = (there.Count > 0 ? 1 : PileReserve) * s.Capacity, top = raft.Outline.Max(q => q.Z), span = Math.Clamp(8 * raft.B, min, 6500); var poly = raft.Outline.Select(q => q.XY).ToList();
        var loads = PileDemand.Loads(p, raft, r); string cls = ConcreteClass.Of(p.Info, raft); if (loads.Sum(q => q.Serve) <= 0) return null; var made = new List<P2>(); var even = Evener(p, angle); var groups = new List<PileGroup>(); int most = (int)(Math.Abs(Geo.Area(poly)) / min / min) + 4;
        List<P2> All() => there.Concat(groups.SelectMany(g => g.Piles)).Concat(made).ToList();
        bool Fits(IReadOnlyList<P2> l, PileGroup? of) { var o = there.Concat(groups.Where(g => g != of).SelectMany(g => g.Piles)).Concat(made).ToList(); return l.All(q => free(q) && o.All(x => (x - q).Len >= min - 1)); }
        if (there.Count == 0)
        {
            var feet = Feet(p, top).Where(c => Geo.Inside(poly, Base(c).XY)).ToList(); var walls = WallFeet(p, top).Where(w => Geo.Inside(poly, (w.P1.XY + w.P2.XY) / 2)).ToList(); var done = new HashSet<Element>();
            foreach (var g in Shafts(walls))
            {
                done.UnionWith(g); var on = g.Concat(g.SelectMany(w => WallCols(p, w, top)).Select(x => x.C)).Distinct().ToList(); done.UnionWith(on); var u = g.OrderByDescending(w => w.PlanLength).Select(w => (w.P2.XY - w.P1.XY).Unit).First(); double a = Math.Atan2(u.Y, u.X);
                var bb = Geo.BoundsOf(g.SelectMany(w => Long(w, w.B / 2)).Select(q => q.Rot(-a))); Place(new PileGroup { Kind = "kafaz", At = bb.Center.Rot(a), Angle = a, W = bb.W, H = bb.H }, true);
            }
            foreach (var c in feet.Where(c => !done.Contains(c) && !walls.Any(w => WallCols(p, w, top).Any(x => x.C == c)))) Place(new PileGroup { Kind = "kolonë", At = Base(c).XY, Angle = AngleOf(p, new[] { c }) + (c.H > c.B + 1 ? Math.PI / 2 : 0) + s.Turn * Math.PI / 2 }, true);
            foreach (var w in walls.Where(w => !done.Contains(w)).OrderByDescending(w => w.PlanLength)) { double l = (w.P2.XY - w.P1.XY).Len; Place(new PileGroup { Kind = "mur", At = (w.P1.XY + w.P2.XY) / 2, Angle = Math.Atan2(w.P2.Y - w.P1.Y, w.P2.X - w.P1.X), W = l, N = Math.Max(1, (int)Math.Ceiling(l / span)) }, true); }
            Infill();
        }
        for (int pass = 0; pass < 60; pass++)
        {
            var at = All(); if (at.Count == 0 || at.Count > most) return null; var n = RaftReactions(raft, at, s, loads, r, cls); var bad = Enumerable.Range(0, at.Count).Where(i => n[i] > limit).OrderByDescending(i => n[i]).ToList(); if (bad.Count == 0) { neat = tidy && groups.All(g => g.Kind != "kolonë" || g.N <= 5); return at.Skip(there.Count).ToList(); }
            var grow = new HashSet<PileGroup>(); bool any = false; foreach (var i in bad) if (groups.FirstOrDefault(g => g.Piles.Contains(at[i])) is { Full: false } g) grow.Add(g);
            foreach (var g in grow.OrderBy(g => g.Kind == "kafaz" ? 0 : g.Kind == "mur" ? 1 : 2)) { var was = g.Piles; if (Grow(g)) any = true; else { g.Full = true; g.Piles = was; } }
            if (!any) foreach (var i in bad.Take(4)) if (Near(at[i]) is { } q) { made.Add(q); any = true; tidy = false; }
            if (!any) return null;
        }
        return null;

        bool Place(PileGroup g, bool add) { var l = Shape(g); if (l is null) return false; g.Piles = l; if (add) groups.Add(g); return true; }
        bool Grow(PileGroup g)
        {
            var (n, nx, ny) = (g.N, g.Nx, g.Ny);
            for (int k = 0; k < 4; k++)
            {
                if (g.Kind == "kolonë") { int i = Array.IndexOf(CapCounts, g.N); if (i < 0 || i + 1 >= CapCounts.Length || CapCounts[i + 1] > 9) break; g.N = CapCounts[i + 1]; }
                else if (g.Kind == "mur") g.N++;
                // kafazi: shtohet një rresht aty ku pilotat janë më larg
                else if ((g.W - s.D) / g.Nx >= (g.H - s.D) / g.Ny) g.Nx++; else g.Ny++;
                if (g.Kind == "kafaz" ? Centred(g) : Place(g, false)) return true;
            }
            (g.N, g.Nx, g.Ny) = (n, nx, ny); return false;
        }
        // kafazi mbetet në qendër të mureve të veta: pilotat e kolonave ngjitur rrotullohen ose zhvendosen ato
        bool Centred(PileGroup g)
        {
            var near = groups.Where(o => o != g && o.Kind == "kolonë").Select(o => (O: o, Was: o.Piles)).ToList(); foreach (var (o, _) in near) o.Piles = new(); var l = Shape(g, true);
            if (l is not null) { foreach (var (o, was) in near) o.Piles = was.All(q => l.All(x => (x - q).Len >= min - 1)) ? was : new(); g.Piles = l; if (near.Where(x => x.O.Piles.Count == 0).All(x => Place(x.O, false))) return true; }
            foreach (var (o, was) in near) o.Piles = was; return Place(g, false);
        }
        List<P2>? Shape(PileGroup g, bool still = false)
        {
            var l = new List<P2>(); int turns = 1;
            if (g.Kind == "kolonë") { if (g.N == 3) { double h = Up(min * Math.Sqrt(3) / 2, 50), low = Math.Round(h / 150) * 50; l = new() { new(-min / 2, -low), new(min / 2, -low), new(0, h - low) }; } else l = Layout(g.N, min, 0).Piles; turns = g.N is 2 or 3 or 6 or 8 ? 4 : 1; }
            else if (g.Kind == "mur") { double run = Math.Max(0, g.W - s.D), step = g.N > 1 ? run / (g.N - 1) : 0; if (g.N > 1 && step < min - 1) return null; step = Math.Max(g.N > 1 ? min : 0, Math.Floor(step / 50) * 50); for (int i = 0; i < g.N; i++) l.Add(new P2((i - (g.N - 1) / 2.0) * step, 0)); }
            else
            {
                double sx = Math.Max(min, Math.Floor((g.W - s.D) / (g.Nx - 1) / 50) * 50), sy = Math.Max(min, Math.Floor((g.H - s.D) / (g.Ny - 1) / 50) * 50); if (g.Nx * g.Ny > 36) return null;
                for (int j = 0; j < g.Ny; j++) for (int i = 0; i < g.Nx; i++) l.Add(new P2((i - (g.Nx - 1) / 2.0) * sx, (j - (g.Ny - 1) / 2.0) * sy));
            }
            // te skaji i radierit dhe pranë fqinjit grupi rrotullohet ose zhvendoset sa duhet, më e pakta
            foreach (var d in still ? Shifts.Take(1) : Shifts) for (int t = 0; t < turns; t++) { var q = l.Select(x => g.At + (x.Rot(t * Math.PI / 2) + d).Rot(g.Angle)).ToList(); var e = even(q[0]); foreach (var a in new[] { e, new P2(0, 0) }) { var v = q.Select(x => Whole(x + a)).ToList(); if (Fits(v, g)) return v; } }
            return null;
        }
        void Infill()
        {
            var o = All().Select(q => q.Rot(-angle)).ToList(); var loc = poly.Select(q => q.Rot(-angle)).ToList(); var bb = Geo.BoundsOf(loc); double step = Math.Max(100, min / 6);
            // pika më e largët nga çdo pilotë: aty ku hapësira e radierit është më e madhe se 0.71 e hapit të lejuar
            for (int k = 0; k < 200; k++)
            {
                P2? best = null; double far = span * 0.75; var all = All(); for (double x = bb.MinX + step / 2; x < bb.MaxX; x += step) for (double y = bb.MinY + step / 2; y < bb.MaxY; y += step) { var q = new P2(x, y).Rot(angle); double d = all.Count == 0 ? span : all.Min(t => (t - q).Len); if (d > far + 1 && free(q)) (best, far) = (q, d); }
                if (best is not { } b) return; var v = Whole(b + even(b)); made.Add(free(v) && all.All(x => (x - v).Len >= min - 1) ? v : Whole(b));
            }
        }
        P2? Near(P2 c)
        {
            P2? best = null; double low = double.MaxValue; var all = All();
            for (int k = 0; k < 24; k++) for (double d = min; d <= 2.2 * min; d += 100) { var q = c + new P2(d, 0).Rot(angle + k * Math.PI / 12); q = Whole(q + even(q)); if (d < low && free(q) && all.All(x => (x - q).Len >= min - 1)) { low = d; best = q; break; } }
            return best;
        }
    }

    /// <summary>Kur grupet nën kolona nuk nxënë (objekt i rëndë): rrjeta e barabartë më e rrallë që mban çdo pilotë, nga skaji në skaj të radierit.</summary>
    internal static List<P2>? RaftGrid(VkProject p, Urim r, Element raft, PileSpec s, double angle, Func<P2, bool> free)
    {
        double min = Up(r.PileSpacing * s.D, 50), in0 = s.D / 2 + r.CapEdgeMin; var bb = Geo.BoundsOf(raft.Outline.Select(q => q.XY.Rot(-angle)).ToList()); double w = Math.Max(0, bb.W - 2 * in0), h = Math.Max(0, bb.H - 2 * in0);
        var loads = PileDemand.Loads(p, raft, r); string cls = ConcreteClass.Of(p.Info, raft); double need = loads.Sum(q => q.Serve) / (PileReserve * s.Capacity); (int, int) seen = (0, 0); var even = Evener(p, angle);
        for (double sp = Math.Max(w, h); sp >= min - 1; sp -= 50)
        {
            int nx = (int)Math.Floor(w / sp + 1e-6) + 1, ny = (int)Math.Floor(h / sp + 1e-6) + 1; if ((nx, ny) == seen || nx * ny < need) continue; seen = (nx, ny); double sx = nx > 1 ? Math.Max(min, Math.Floor(w / (nx - 1) / 50) * 50) : 0, sy = ny > 1 ? Math.Max(min, Math.Floor(h / (ny - 1) / 50) * 50) : 0; var at = new List<P2>();
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) at.Add((bb.Center + new P2((i - (nx - 1) / 2.0) * sx, (j - (ny - 1) / 2.0) * sy)).Rot(angle));
            // e gjithë rrjeta me largësi të plota nga akset, kur skaji e lejon
            var e = even(at[0]); var round = at.Select(q => Whole(q + e)).Where(free).ToList(); at = at.Select(Whole).Where(free).ToList(); if (round.Count >= at.Count) at = round;
            if (at.Count >= need && RaftReactions(raft, at, s, loads, r, cls).Max() <= PileReserve * s.Capacity) return at;
        }
        return null;
    }

    static P2 Whole(P2 q) => new(Math.Round(q.X), Math.Round(q.Y));

    /// <summary>Zhvendosja më e vogël (≤ 2.5 cm për drejtim) që e bën largësinë e pilotës nga aksi më i afërt shumëfish të 5 cm: ashtu piketohet.</summary>
    static Func<P2, P2> Evener(VkProject p, double angle)
    {
        var gx = new List<double>(); var gy = new List<double>(); foreach (var g in p.Grids.Where(g => g.C is null)) { var (a, b) = (g.A.Rot(-angle), g.B.Rot(-angle)); if (Math.Abs(a.X - b.X) < 1) gx.Add(a.X); else if (Math.Abs(a.Y - b.Y) < 1) gy.Add(a.Y); }
        static double By(List<double> l, double v) { if (l.Count == 0) return 0; double d = v - l.OrderBy(x => Math.Abs(x - v)).First(); return Math.Round(d / 50) * 50 - d; }
        return q => { var u = q.Rot(-angle); return new P2(By(gx, u.X), By(gy, u.Y)).Rot(angle); };
    }

    static readonly P2[] Shifts = Enumerable.Range(-20, 41).SelectMany(i => Enumerable.Range(-20, 41).Select(j => new P2(i * 100, j * 100))).OrderBy(q => q.Len).ToArray();
}
