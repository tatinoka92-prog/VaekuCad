using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Sources;

/// <summary>Planet K-SP përballë IFC-së: çdo kontur i vizatuar krahasohet me prerjen e trupave të Revit-it në të njëjtën kuotë.</summary>
public static partial class RevitIfc
{
    /// <summary>
    /// Ndryshim në plan: tepër te programi (Extra) ose mungon; sipërfaqja në m², vendi në koordinatat e modelit. End = te skaji i trarit ose
    /// murit, ku plani e çon elementin deri te mbështetja dhe nuk e nxjerr përtej saj (Revit-i e pret më herët ose e lë të dalë).
    /// </summary>
    public sealed record PlanDiff(string Level, double Z, Cat Cat, bool Extra, double Area, P2 At, string Id, string Mark, bool End);

    public sealed class PlanCheck
    {
        public int Floors, Shapes;
        /// <summary>Elemente të IFC-së me gjeometri që programi nuk e lexon.</summary>
        public int Unread;
        /// <summary>Elementet e modelit (në IFC) që nuk dalin në asnjë plan: larg kuotave të kateve, p.sh. pushimet e shkallëve.</summary>
        public List<string> Undrawn { get; } = new();
        public List<PlanDiff> Diffs { get; } = new();

        public string Text
        {
            get
            {
                string t = $"Kontrolli i planeve me IFC-në: {Shapes} konture në {Floors} kate"; var bad = Diffs.Where(d => !d.End).ToList(); int n = bad.Count, k = Diffs.Count - n;
                t += n == 0 ? ", të gjitha njësoj." : $", {n} vende me ndryshim: " + string.Join("; ", bad.Take(6).Select(d =>
                    $"{d.Level} {(d.Mark.Length > 0 ? d.Mark : d.Id)} {(d.Extra ? "+" : "−")}{d.Area.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} m²")) + (n > 6 ? "…" : "") + ".";
                if (k > 0) t += $" Te {k} skaje trari ose muri shkon deri te mbështetja dhe nuk del përtej saj, ndryshe nga Revit-i.";
                if (Undrawn.Count > 0) t += $" Larg kuotave të kateve, në asnjë plan: {string.Join(", ", Undrawn.Take(8))}{(Undrawn.Count > 8 ? "…" : "")}.";
                if (Unread > 0) t += $" {Unread} elemente me gjeometri që nuk lexohet.";
                return t;
            }
        }
    }

    /// <summary>
    /// Kolonat dhe muret priten 1 m mbi kat (ata poshtë pak nën majë), trarët dhe soletat pak nën majën e tyre, si në plan. Prej trarëve
    /// zbriten kolonat dhe muret, prej soletave edhe trarët: Revit-i i pret, plani i mbulon.
    /// </summary>
    public static PlanCheck Compare(VkProject p, string path, Urim r, double min = 0.02)
    {
        var f = Step.Read(path); double mm = f.LengthUnit() * 1000;
        var byId = p.Elements.Where(e => e.Id.Length > 0).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        var items = Items(f); var fit = Fit(f, items, byId, mm);
        return Compare(p, Bodies(f, items, byId, fit, mm), r, min);
    }

    /// <summary>
    /// Vendi i trupit: trari dhe muri i drejtë me gjerësinë e tipit, por anash ose në kuotë tjetër nga vija e modelit, shkon te trupi;
    /// soleta e sheshtë merr konturin e IFC-së kur i modelit ndryshon (pa pjesët që Revit-i ua lë kolonave, mureve dhe trarëve).
    /// </summary>
    static void Place(VkProject p, Dictionary<string, Body?> bodies, Dictionary<string, Element> byId, Result r)
    {
        foreach (var (id, b) in bodies)
        {
            var e = byId[id]; if (b is null || e.Path is not null || e.Cat is not (Cat.Beam or Cat.Wall) || (e.P2.XY - e.P1.XY).Len < 100) continue;
            var d = (e.P2.XY - e.P1.XY).Unit; double t0 = double.MaxValue, t1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
            foreach (var q in b.Points) { double t = d.Cross(q.XY - e.P1.XY); t0 = Math.Min(t0, t); t1 = Math.Max(t1, t); z0 = Math.Min(z0, q.Z); z1 = Math.Max(z1, q.Z); }
            double mid = (t0 + t1) / 2, dz = 0; if (Math.Abs(t1 - t0 - e.B) > 5 || Math.Abs(mid) <= 5) mid = 0;
            if (e.Cat == Cat.Beam && Math.Abs(e.P1.Z - e.P2.Z) < 1 && Math.Abs(z1 - z0 - e.H) < 5 && Math.Abs(z1 - e.P1.Z) > 5) dz = z1 - e.P1.Z;
            if (mid == 0 && dz == 0) continue;
            var v = d.Perp * mid; P3 To(P3 q) => new(Math.Round(q.X + v.X, 1), Math.Round(q.Y + v.Y, 1), Math.Round(q.Z + dz, 1));
            e.P1 = To(e.P1); e.P2 = To(e.P2); r.Moved++;
        }
        var other = bodies.Where(x => x.Value is not null && byId[x.Key].Cat is Cat.Column or Cat.Wall or Cat.Beam).Select(x =>
        {
            var q = x.Value!.Points.ToList(); return (B: x.Value!, Box: Geo.BoundsOf(q.Select(y => y.XY)), Lo: q.Min(y => y.Z), Hi: q.Max(y => y.Z));
        }).ToList();
        foreach (var (id, b) in bodies)
        {
            var e = byId[id]; if (b is null || e.Cat is not (Cat.Slab or Cat.Foundation) || e.Outline.Count < 3) continue;
            double top = e.Outline.Max(q => q.Z); if (top - e.Outline.Min(q => q.Z) > 5 || Math.Abs(b.Points.Max(q => q.Z) - top) > 5) continue;
            double z = top - Math.Min(20, e.B / 2); var mine = new[] { Region2.Of(new[] { e.Outline }.Concat(e.Holes).Select(l => (IReadOnlyList<P2>)l.Select(q => q.XY).ToList())) };
            var ifc = new[] { b.Slice(z) }; if (ifc[0].Segs.Count == 0) continue;
            var bb = mine[0].Box; bb.Add(ifc[0].Box); var near = other.Where(x => x.Lo < z && x.Hi > z && x.Box.Overlaps(bb)).Select(x => x.B.Slice(z)).ToList();
            bool Real(List<List<P2>> l) => Region2.Area(l) is var a && a > 0.02e6 && a / l.Sum(x => Geo.Perimeter(x)) > 8;
            if (!Real(Region2.Minus(mine, ifc.Concat(near))) && !Real(Region2.Minus(ifc, mine))) continue;
            // trupi i IFC-së dhe pjesët e modelit që te Revit-i i mbulojnë kolonat, muret dhe trarët
            var all = Region2.Union(ifc.Append(Region2.Of(Region2.And(mine, near)))); var o = all.MaxBy(l => Geo.Area(l)); if (o is null || Geo.Area(o) < 1e4) continue;
            List<P3> Up(List<P2> l) => l.Select(q => new P3(Math.Round(q.X, 1), Math.Round(q.Y, 1), top)).ToList();
            e.Outline = Up(o); e.Holes = all.Where(h => Geo.Area(h) < -1e4 && Geo.Inside(o, h[0])).Select(Up).ToList(); r.Outlines++;
        }
    }

    static Dictionary<string, (long Ref, Step.Ent E)> Items(Step f)
    {
        var items = new Dictionary<string, (long Ref, Step.Ent E)>();
        foreach (var (id, e) in f.All)
            if (e.A.Count > 7 && e.A[7] is string tag && tag.Length > 0 && e.A[5] is Step.Ref && e.Type != "IFCOPENINGELEMENT") items.TryAdd(tag, (id, e));
        return items;
    }

    /// <summary>Trupat e elementeve që ka edhe modeli; null = gjeometri që nuk lexohet.</summary>
    static Dictionary<string, Body?> Bodies(Step f, Dictionary<string, (long Ref, Step.Ent E)> items, Dictionary<string, Element> byId, Frame fit, double mm)
    {
        var voids = new Dictionary<long, List<Step.Ent>>();
        foreach (var (_, rel) in f.Of("IFCRELVOIDSELEMENT"))
            if (rel.A.Count > 5 && rel.A[4] is Step.Ref w && rel.A[5] is Step.Ref o && f.Get(o) is { } oe) { if (!voids.TryGetValue(w.Id, out var l)) voids[w.Id] = l = new(); l.Add(oe); }
        return items.Where(x => byId.ContainsKey(x.Key)).ToDictionary(x => x.Key, x => BodyOf(f, x.Value.E, q => fit.Of(q * mm), voids.GetValueOrDefault(x.Value.Ref)));
    }

    static PlanCheck Compare(VkProject p, Dictionary<string, Body?> bodies, Urim r, double min)
    {
        var res = new PlanCheck { Unread = bodies.Count(x => x.Value is null) };
        var byId = p.Elements.Where(e => e.Id.Length > 0).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        var el = bodies.Where(x => x.Value is not null).Select(x =>
        {
            double lo = double.MaxValue, hi = double.MinValue; foreach (var q in x.Value!.Points) { lo = Math.Min(lo, q.Z); hi = Math.Max(hi, q.Z); }
            return (Id: x.Key, E: byId[x.Key], B: x.Value!, Lo: lo, Hi: hi);
        }).ToList();
        var posts = el.Where(x => x.E.Cat is Cat.Column or Cat.Wall).ToList();
        var drawn = new HashSet<string>(); var floors = PlanSheet.Floors(p, r);
        foreach (var fl in floors)
        {
            res.Floors++; string name = fl.Levels.FirstOrDefault()?.Name ?? Num.Level(fl.Z);
            var up = posts.Where(x => x.Lo < fl.Z + 700 && x.Hi > fl.Z + 1000).Select(x => (x.Id, S: x.B.Slice(fl.Z + 1000))).Where(x => x.S.Segs.Count > 0).ToList();
            var down = posts.Where(x => x.Hi > fl.Z - 700 && x.Lo < fl.Z - 700).Select(x => (x.Id, S: x.B.Slice(Math.Min(x.Hi, fl.Z) - 350))).Where(x => x.S.Segs.Count > 0).ToList();
            var cutUp = fl.Cuts.Where(c => !c.Below).Select(c => (c.Id, S: Region2.Of(c.Poly), Label: c.Mark)).ToList();
            var cutDown = fl.Cuts.Where(c => c.Below).Select(c => (c.Id, S: Region2.Of(c.Poly), Label: c.Mark)).ToList();
            foreach (var x in up.Concat(down)) drawn.Add(x.Id);
            Diff(Cat.Column, cutUp, up, Array.Empty<Region2.Set>());
            var post = up.Concat(down).Select(x => x.S).Concat(cutUp.Concat(cutDown).Select(x => x.S)).ToList();

            var ids = fl.Beams.Select(b => b.Id).ToHashSet(); foreach (var ln in ids) drawn.Add(ln);
            var beams = fl.Beams.Select(b => (b.Id, S: Region2.Of(b.Poly), Label: b.Label)).ToList();
            var ib = el.Where(x => x.E.Cat == Cat.Beam && Math.Abs(x.E.P1.Z - x.E.P2.Z) < 5 && (ids.Contains(x.Id) || Math.Abs(x.Hi - fl.Z) < 60)).Select(x => (x.Id, S: x.B.Slice(x.Hi - 50))).ToList();
            foreach (var x in ib) drawn.Add(x.Id);
            var ramps = el.Where(x => x.E.Cat == Cat.Slab && x.Hi - x.Lo > x.E.B + 300 && x.Lo < fl.Z - 50 && x.Hi > fl.Z - 50).Select(x => x.B.Slice(fl.Z - 50)).Where(x => x.Segs.Count > 0);
            Diff(Cat.Beam, beams, ib, post.Concat(ramps).ToList());      // rampa që e kalon trarin: Revit-i e pret trarin

            var flat = fl.Slabs.Where(s => s.Kind is not (SlabKind.Ramp or SlabKind.Pit or SlabKind.Pool) && (double.IsNaN(s.ZLow) || Math.Abs(s.Z - s.ZLow) < 5)).ToList();
            foreach (var s in fl.Slabs) drawn.Add(s.Id);
            var slabs = flat.Select(s => (s.Id, S: Region2.Of(new List<IReadOnlyList<P2>> { s.Outer }.Concat(s.Holes)), Label: s.Mark)).ToList(); var sid = flat.Select(s => s.Id).ToHashSet();
            var isl = el.Where(x => sid.Contains(x.Id)).Select(x => (x.Id, S: x.B.Slice(x.Hi - 20))).ToList();
            Diff(Cat.Slab, slabs, isl, post.Concat(beams.Select(x => x.S)).Concat(ib.Select(x => x.S)).ToList());

            bool AtEnd(string? id, P2 at)
            {
                if (id is null || !byId.TryGetValue(id, out var e) || e.Cat is not (Cat.Beam or Cat.Wall)) return false;
                var d = e.P2.XY - e.P1.XY; double t = (at - e.P1.XY).Dot(d.Unit), w = Math.Max(e.B, 300) + (e.Cat == Cat.Wall ? 2 * e.B : 0); return t < w || t > d.Len - w;
            }

            void Diff(Cat cat, List<(string Id, Region2.Set S, string Label)> mine, List<(string Id, Region2.Set S)> theirs, IReadOnlyList<Region2.Set> hide)
            {
                res.Shapes += mine.Count;
                foreach (bool extra in new[] { true, false })
                {
                    var a = extra ? mine.Select(x => x.S) : theirs.Select(x => x.S); var b = (extra ? theirs.Select(x => x.S) : mine.Select(x => x.S)).Concat(hide);
                    var loops = Region2.Minus(a, b);
                    foreach (var o in loops.Where(l => Geo.Area(l) > 0))
                    {
                        var holes = loops.Where(h => Geo.Area(h) < 0 && Geo.Inside(o, h[0])).ToList(); double area = Region2.Area(holes.Append(o)), per = holes.Append(o).Sum(l => Geo.Perimeter(l));
                        if (area < min * 1e6 || area / per < 8) continue;       // shirita nën 16 mm: rrumbullakimi i modelit
                        var at = Pole(o, holes);
                        var (id, label) = extra ? mine.Where(x => x.S.Has(at)).Select(x => (x.Id, x.Label)).FirstOrDefault() : theirs.Where(x => x.S.Has(at)).Select(x => (x.Id, byId[x.Id].Mark)).FirstOrDefault();
                        res.Diffs.Add(new(name, fl.Z, cat, extra, area / 1e6, at, id ?? "", label ?? "", AtEnd(id, at)));
                    }
                }
            }
        }
        res.Undrawn.AddRange(el.Where(x => x.E.Cat is Cat.Column or Cat.Wall or Cat.Beam or Cat.Slab && !drawn.Contains(x.Id)).Select(x => x.Id));
        res.Diffs.Sort((a, b) => b.Area.CompareTo(a.Area));
        return res;
    }

    /// <summary>Pikë brenda konturit, larg skajeve të tij.</summary>
    static P2 Pole(List<P2> o, List<List<P2>> holes)
    {
        var bb = Geo.BoundsOf(o); var best = Geo.Centroid(o); double d = -1;
        for (int i = 0; i <= 24; i++)
            for (int j = 0; j <= 24; j++)
            {
                var q = new P2(bb.MinX + bb.W * (i + 0.37) / 25, bb.MinY + bb.H * (j + 0.41) / 25);
                if (!Geo.Inside(o, q) || holes.Any(h => Geo.Inside(h, q))) continue;
                double x = holes.Append(o).Min(l => Geo.DistToPoly(l, q)); if (x > d) (d, best) = (x, q);
            }
        return best;
    }
}
