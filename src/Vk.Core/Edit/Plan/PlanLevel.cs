using Vk.Core.Analysis;
using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>
/// Një element i planit për redaktorin: gjeometria e vetë elementit (jo e fletës), në mm plani. Kolonat dhe muret: prerja e katit
/// sipër kuotës (Below = kati poshtë, te taraca); trarët: drejtkëndëshi i plotë aks–aks; soletat: konturi dhe hapjet.
/// </summary>
public sealed class PlanEl
{
    public Element E { get; init; } = new();
    public string Id => E.Id;
    public Cat Cat => E.Cat;
    /// <summary>Konturi në plan (CCW), mm.</summary>
    public List<P2> Poly { get; init; } = new();
    public List<List<P2>> Holes { get; init; } = new();
    /// <summary>Aksi (trarët, muret): fillimi dhe fundi; te kolonat dhe soletat A = B = qendra.</summary>
    public P2 A { get; init; }
    public P2 B { get; init; }
    public bool Below { get; init; }
    public bool Line => Cat is Cat.Beam or Cat.Wall;
    public bool Plate => Cat == Cat.Slab || Cat == Cat.Foundation && !Pile;
    /// <summary>Pilotë: rreth nën themel; zgjidhet para pllakës, por pas kolonës dhe murit.</summary>
    public bool Pile => E.Role == "pilotë";
    public P2 C => (A + B) / 2;

    /// <summary>
    /// Nëntë pikat e kapjes (Urimi): 4 cepat, 4 mesat e faqeve dhe qendra, në rendin e rrjetës 3×3 nga poshtë majtas (0…8, 4 = qendra),
    /// në boshtet e elementit. Soletat: sipas kutisë së tyre.
    /// </summary>
    public P2[] Grips()
    {
        var u = Line ? (B - A).Unit.Canon : Cat == Cat.Column ? new P2(Math.Cos(E.Angle), Math.Sin(E.Angle)) : new P2(1, 0);
        var v = u.Perp;
        var a = Poly.Select(q => q.Dot(u)).ToList(); var b = Poly.Select(q => q.Dot(v)).ToList();
        double u0 = a.Min(), u1 = a.Max(), v0 = b.Min(), v1 = b.Max();
        var c = Cat == Cat.Column ? new P2(A.Dot(u), A.Dot(v)) : new P2((u0 + u1) / 2, (v0 + v1) / 2);
        var res = new P2[9];
        double[] us = { u0, c.X, u1 }, vs = { v0, c.Y, v1 };
        for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) res[j * 3 + i] = u * us[i] + v * vs[j];
        return res;
    }

    public static readonly string[] GripNames =
    {
        "cepi poshtë majtas", "mesi poshtë", "cepi poshtë djathtas", "mesi majtas", "qendra", "mesi djathtas",
        "cepi lart majtas", "mesi lart", "cepi lart djathtas",
    };

    /// <summary>Konturi i një elementi në plan (mm), nga gjeometria e tij.</summary>
    public static List<P2> Outline(Element e, bool top = false)
    {
        switch (e.Cat)
        {
            case Cat.Column:
            {
                var sec = Section.Of(e);
                var loc = sec.Kind == ShapeKind.Circle ? Geo.CirclePts(sec.Center, sec.D / 2, 40) : sec.Outline.ToList();
                var o = (top ? e.P2 : e.P1).XY;
                return loc.Select(q => o + q.Rot(e.Angle)).ToList();
            }
            case Cat.Wall when Analysis.CurveAxis.Of(e) is { } ax:
                return ax.Band(0, ax.Len, -e.B / 2, e.B / 2);
            case Cat.Beam or Cat.Wall:
            {
                var a = e.P1.XY; var b = e.P2.XY; var n = (b - a).Unit.Perp * (e.B / 2);
                return new() { a - n, b - n, b + n, a + n };
            }
            case Cat.Foundation when e.Role == "pilotë":
                return Geo.CirclePts(e.P2.XY, Math.Max(e.B, e.H) / 2, 32);
            default:
                return e.Outline.Select(q => q.XY).ToList();
        }
    }
}

/// <summary>Përmbajtja e planit të një niveli për redaktorin: elementet që zgjidhen, kapen dhe lëvizen.</summary>
public sealed class PlanLevel
{
    const double Tol = 60;
    public Level Level { get; init; } = new();
    public double Z => Level.Elev;
    public List<PlanEl> Els { get; } = new();
    public PlanEl? Get(string id) => Els.FirstOrDefault(e => e.Id == id);

    public static PlanLevel Of(VkProject p, Level level)
    {
        var book = new LevelBook(p); bool one = p.Towers is not { Count: > 0 };
        double z = level.Elev;
        var res = new PlanLevel { Level = level };
        res.Above = p.LevelsOf(level.Tower).Where(l => l.Elev > z + 100).Select(l => l.Elev).DefaultIfEmpty(double.MaxValue).Min();
        // kolonat dhe muret: kati sipër kuotës; ato që mbarojnë këtu vetëm kur sipër tyre nuk vazhdon asnjë
        foreach (var cat in new[] { Cat.Column, Cat.Wall })
        {
            var all = p.Of(cat).Where(e => e.Role.Length == 0 && (one || book.For(e).Contains(level))).ToList();
            // si te plani K-SP (PlanSheet.LevelOf): edhe ato në kuotë tjetër deri 60 cm (pjesa e ulur −0.15)
            bool At(Element e, double q) => PlanSheet.LevelOf(q, book.For(e)) == level;
            var above = all.Where(e => Math.Abs(Base(e) - z) <= Tol || At(e, Base(e)) && !At(e, Top(e))
                                       || Base(e) < z && Top(e) > z + 1000 && !At(e, Base(e)) && !At(e, Top(e))).ToList();      // kalon nga ky kat (Through)
            foreach (var e in above) res.Els.Add(Make(e, false));
            foreach (var e in all.Where(e => At(e, Top(e)) && !above.Contains(e)))
            {
                var c = Mid(e, true);
                if (above.Any(o => cat == Cat.Column ? Geo.Inside(PlanEl.Outline(o), c) || (o.P1.XY - c).Len < 50
                                                     : Geo.DistToSeg(c, o.P1.XY, o.P2.XY) < o.B / 2 + 50)) continue;
                res.Els.Add(Make(e, true));
            }
        }
        foreach (var e in p.Of(Cat.Beam).Where(e => PlanSheet.LevelOf(Math.Max(e.P1.Z, e.P2.Z), book.For(e)) == level)) res.Els.Add(Make(e, false));
        foreach (var e in p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count >= 3))
            if (PlanSheet.Owner(e, book) == level) res.Els.Add(Make(e, false));
        // pilotat: te kati i themelit që mbajnë (koka e pilotës është nën kuotën e tij)
        foreach (var e in p.Of(Cat.Foundation).Where(e => e.Role == "pilotë"))
            if (book.For(e).OrderBy(l => l.Elev).FirstOrDefault(l => l.Elev >= e.P2.Z - 1) == level) res.Els.Add(Make(e, false));
        foreach (var e in p.Of(Cat.Stair).Where(e => e.Outline.Count >= 3))
            if (book.For(e).LastOrDefault(l => l.Elev <= Math.Min(e.P1.Z, e.P2.Z) + Tol) == level) res.Els.Add(Make(e, false));
        return res;
    }

    internal static double Base(Element e) => e.Cat == Cat.Wall ? Math.Min(e.P1.Z, e.P2.Z) : e.P1.Z;
    /// <summary>Kuota e sipërme e kolonës ose murit.</summary>
    public static double Top(Element e) => e.Cat == Cat.Wall ? Math.Max(e.P1.Z, e.P2.Z) + e.H : e.P2.Z;
    static P2 Mid(Element e, bool top) => e.Cat == Cat.Wall ? (e.P1.XY + e.P2.XY) / 2 : top ? e.P2.XY : e.P1.XY;

    static PlanEl Make(Element e, bool below)
    {
        var poly = PlanEl.Outline(e, below && e.Cat == Cat.Column);
        if (Geo.Area(poly) < 0) poly.Reverse();
        P2 a, b;
        if (e.Cat is Cat.Beam or Cat.Wall) { a = e.P1.XY; b = e.P2.XY; }
        else if (e.Cat == Cat.Column) a = b = (below ? e.P2 : e.P1).XY;
        else a = b = Geo.BoundsOf(poly).Center;
        return new PlanEl { E = e, Poly = poly, A = a, B = b, Below = below, Holes = e.Holes.Where(h => h.Count >= 3).Select(h => h.Select(q => q.XY).ToList()).ToList() };
    }

    /// <summary>
    /// Elementet nën pikë, nga ai që kapet i pari: kolona, muri, trau, shkalla, soleta (më e vogla e para). Klikimi i dytë në të
    /// njëjtin vend merr tjetrin. Hapja e soletës nuk e zgjedh soletën.
    /// </summary>
    public List<PlanEl> At(P2 q, double tol = 0)
    {
        bool Hit(PlanEl e) => e.Poly.Count >= 3 && (Geo.Inside(e.Poly, q) && !e.Holes.Any(h => Geo.Inside(h, q)) || tol > 0 && !e.Plate && Geo.DistToPoly(e.Poly, q) <= tol);
        int Rank(PlanEl e) => e.Cat switch { Cat.Column => 0, Cat.Wall => 1, Cat.Beam => 2, Cat.Stair => 3, _ => e.Pile ? 3 : 4 };
        return Els.Where(Hit).OrderBy(Rank).ThenBy(e => e.Plate ? Math.Abs(Geo.Area(e.Poly)) : 0).ToList();
    }

    /// <summary>Hapja e soletës nën pikë: soleta dhe numri i hapjes.</summary>
    public (PlanEl El, int Hole)? HoleAt(P2 q)
    {
        foreach (var e in Els.Where(e => e.Plate).OrderBy(e => Math.Abs(Geo.Area(e.Poly))))
            for (int i = 0; i < e.Holes.Count; i++)
                if (Geo.Inside(e.Holes[i], q)) return (e, i);
        return null;
    }

    /// <summary>Hapja e murit (derë, dritare) nën pikë te ky kat: muri, numri i saj, qendra në plan dhe sa nga dyshemeja nis.</summary>
    public (PlanEl El, int Index, P2 At, double Sill)? OpeningAt(P2 q)
    {
        foreach (var e in Els.Where(e => e.Cat == Cat.Wall && !e.Below && e.E.Openings.Count > 0 && Geo.Inside(e.Poly, q)))
        {
            double u = PlanOpenings.Local(e.E, q).X, z0 = PlanOpenings.BaseOf(e.E);
            for (int i = 0; i < e.E.Openings.Count; i++)
            {
                var o = e.E.Openings[i]; if (u < o.Offset || u > o.Offset + o.Width || !OnFloor(e, o)) continue;
                return (e, i, PlanOpenings.At(e.E, o.Offset + o.Width / 2), Math.Max(0, Math.Round(z0 + o.Sill - Z, 1)));
            }
        }
        return null;
    }
    /// <summary>Hapja bie te ky kat (muri mund të vazhdojë në disa kate).</summary>
    public bool OnFloor(PlanEl e, Opening o) { double z0 = PlanOpenings.BaseOf(e.E), m = z0 + (o.Sill + o.Head) / 2; return m > Z && m < Above; }
    /// <summary>Kati i parë sipër këtij.</summary>
    public double Above { get; private set; } = double.MaxValue;

    /// <summary>Elementet brenda dritares së zgjedhjes: e plotë (majtas → djathtas) ose edhe të prekurat (crossing).</summary>
    public List<PlanEl> InWindow(Box w, bool crossing)
    {
        var r = new List<P2> { w.Min, new(w.MaxX, w.MinY), w.Max, new(w.MinX, w.MaxY) };
        return Els.Where(e =>
        {
            var b = Geo.BoundsOf(e.Poly);
            if (w.Contains(b.Min) && w.Contains(b.Max)) return true;
            if (!crossing || !b.Overlaps(w)) return false;
            for (int i = 0; i < e.Poly.Count; i++)
                for (int j = 0; j < 4; j++)
                    if (Geo.Intersect(e.Poly[i], e.Poly[(i + 1) % e.Poly.Count], r[j], r[(j + 1) % 4], out _)) return true;
            return !e.Plate && Geo.Inside(e.Poly, w.Center);
        }).ToList();
    }

    // ------------------------------------------------------------------------------------------------ e njëjta në katet e tjera

    /// <summary>
    /// Elementet e tjera të të njëjtit tip: në katin e <paramref name="e"/> kanë të njëjtin emër dhe të njëjtin seksion. Për çdo njërin kthehen
    /// pjesët e tij te katet e <paramref name="chosen"/> (pjesë të <paramref name="e"/>-së), kur kanë atje të njëjtin seksion me të.
    /// </summary>
    public static (int Others, List<Element> Parts) Alike(VkProject p, Element e, IReadOnlyCollection<Element> chosen, Func<Element, string> name)
    {
        static bool Near(Element a, Element b) => Math.Abs(Base(a) - Base(b)) < 300 && Math.Abs(Top(a) - Top(b)) < 300; static bool Size(Element a, Element b) => Math.Abs(a.B - b.B) < 1 && Math.Abs(a.H - b.H) < 1;
        string mark = name(e); if (mark.Length == 0) return (0, new()); var mine = Stack(p, e).Select(x => x.Id).ToHashSet(); int n = 0; var res = new List<Element>();
        foreach (var o in p.Of(e.Cat).Where(o => !mine.Contains(o.Id) && o.Role == e.Role && Near(o, e) && Size(o, e) && name(o) == mark).ToList()) { var part = Stack(p, o).Where(x => chosen.Any(c => Near(x, c) && Size(x, c))).ToList(); if (part.Count > 0) { n++; res.AddRange(part); } }
        return (n, res.DistinctBy(x => x.Id).ToList());
    }

    /// <summary>Të gjitha katet e së njëjtës kolonë ose të njëjtit mur (nga poshtë lart), edhe kur ndryshon seksioni.</summary>
    public static List<Element> Stack(VkProject p, Element e)
    {
        if (e.Cat is not (Cat.Column or Cat.Wall)) return new() { e };
        var all = p.Of(e.Cat).Where(o => o.Role == e.Role).ToList(); double zg = Analysis.Walls.Ground(p);
        bool Same(Element a, Element b)
        {
            // b vazhdon mbi a
            if (Math.Abs(Top(a) - Base(b)) > 300) return false;
            if (e.Cat == Cat.Column) return (a.P2.XY - b.P1.XY).Len < Math.Max(150, Math.Min(Math.Min(a.B, a.H), Math.Min(b.B, b.H)) / 2);
            // muret: i njëjti aks dhe mbivendosje përgjatë tij
            var u = (a.P2.XY - a.P1.XY).Unit;
            if (Math.Abs(u.Cross((b.P2.XY - b.P1.XY).Unit)) > 0.02) return false;
            if (Math.Abs((b.P1.XY - a.P1.XY).Dot(u.Perp)) > Math.Max(a.B, b.B) / 2 + 20) return false;
            double b0 = (b.P1.XY - a.P1.XY).Dot(u), b1 = (b.P2.XY - a.P1.XY).Dot(u);
            // muri i bazamentit që e mban këtë është mur tjetër (si te Walls.Carries): dera a zhvendosja lart nuk e prek
            if (Top(a) <= zg + 300 && a.Length >= 2 * b.Length && a.Length - b.Length >= 2000) return false;
            return Math.Min(a.Length, Math.Max(b0, b1)) - Math.Max(0, Math.Min(b0, b1)) > 0.5 * Math.Min(a.Length, b.Length);
        }
        var res = new List<Element> { e };
        for (var cur = e; all.FirstOrDefault(o => !res.Contains(o) && Same(cur, o)) is { } up; cur = up) res.Add(up);
        for (var cur = e; all.FirstOrDefault(o => !res.Contains(o) && Same(o, cur)) is { } dn; cur = dn) res.Insert(0, dn);
        return res;
    }

    /// <summary>I njëjti element në një kat tjetër (e njëjta kategori dhe i njëjti vend në plan, zhvendosur me ndryshimin e kuotave).</summary>
    public static Element? Twin(VkProject p, Element e, Level from, Level to, double tol = 60)
    {
        double dz = to.Elev - from.Elev;
        if (Math.Abs(dz) < 1) return e;
        bool Near(P3 a, P3 b) => (a.XY - b.XY).Len <= tol && Math.Abs(a.Z + dz - b.Z) <= Tol + 5;
        foreach (var o in p.Of(e.Cat))
        {
            if (o == e) continue;
            if (e.Cat is Cat.Slab or Cat.Foundation or Cat.Stair)
            {
                if (o.Outline.Count == e.Outline.Count && e.Outline.All(a => o.Outline.Any(b => Near(a, b)))) return o;
            }
            else if (e.Cat == Cat.Column ? Near(e.P1, o.P1)
                     : Near(e.P1, o.P1) && Near(e.P2, o.P2) || Near(e.P1, o.P2) && Near(e.P2, o.P1)) return o;
        }
        return null;
    }
}
