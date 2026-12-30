namespace Vk.Core;

/// <summary>Lloji i prerjes tërthore të kolonës.</summary>
public enum ShapeKind { Rect, Circle, Oval, Polygon, Ortho }

/// <summary>
/// Profili i prerjes së kolonës siç vjen nga burimi (Revit, MIDAS, dorë), në koordinata lokale të elementit
/// (u sipas b, v sipas h; origjina = pika e vendosjes). Mungon → drejtkëndësh B × H.
/// </summary>
public sealed class Profile
{
    public ShapeKind Kind { get; set; } = ShapeKind.Rect;
    /// <summary>Kontura (mm). Për rrethin mund të jetë bosh (përdoret D).</summary>
    public List<P2> Outline { get; set; } = new();
    /// <summary>Diametri i rrethit (mm).</summary>
    public double D { get; set; }
    /// <summary>Kolona e zbrazët: konturat e vrimave (mm), në të njëjtat koordinata si Outline.</summary>
    public List<List<P2>> Holes { get; set; } = new();
    /// <summary>Kolona çelik–beton: profili i çelikut i futur në beton ("HEB300", "HEA260", "IPE400").</summary>
    public string? Steel { get; set; }
    /// <summary>Këndi i profilit (gradë): 0 = shpina sipas v (h), fllanxhat sipas u.</summary>
    public double SteelAngle { get; set; }
    /// <summary>Klasa e çelikut të profilit (S355 kur mungon).</summary>
    public string? SteelGrade { get; set; }
}

/// <summary>
/// Kapiteli në majë të kolonës, nën soletë: i zgjeruar (konik/piramidal) dhe/ose pllakë trashësimi.
/// </summary>
public sealed class Capital
{
    /// <summary>"kapitel" | "pllake" | "kapitel+pllake".</summary>
    public string Kind { get; set; } = "kapitel";
    /// <summary>Përmasat e kapitelit sipër (nën soletë/pllakë), mm. Rreth: B = H = D.</summary>
    public double B { get; set; }
    public double H { get; set; }
    /// <summary>Lartësia e pjesës së zgjeruar hH (mm).</summary>
    public double Depth { get; set; }
    public bool Round { get; set; }
    /// <summary>Pllaka e trashësimit: përmasat në plan dhe trashësia shtesë nën soletë (mm).</summary>
    public double DropB { get; set; }
    public double DropH { get; set; }
    public double DropT { get; set; }
    public string Source { get; set; } = "";

    public bool HasHead => Kind.Contains("kapitel") && Depth > 0 && B > 0;
    public bool HasDrop => Kind.Contains("pllake") && DropT > 0 && DropB > 0;
}

/// <summary>
/// Krahu i një L-je me kënd të çfarëdoshëm: nis te qoshja e jashtme O, U përgjatë faqes së jashtme,
/// N normalja nga brenda (drejt faqes së brendshme), T trashësia, Len gjatësia e faqes së jashtme.
/// Koordinatat e krahut: s përgjatë, q tërthor (0 = faqja e jashtme, T = faqja e brendshme).
/// </summary>
public sealed record Arm(P2 O, P2 U, P2 N, double T, double Len)
{
    public P2 At(double s, double q) => O + U * s + N * q;
    public double S(P2 p) => (p - O).Dot(U);
    public double Q(P2 p) => (p - O).Dot(N);

    /// <summary>Pika ku vija q = qa e këtij krahu pret vijën q = qb të krahut tjetër (me të njëjtën O).</summary>
    public P2 Cross(double qa, Arm b, double qb)
    {
        double den = U.Dot(b.N);
        return At((qb - qa * N.Dot(b.N)) / den, qa);
    }
}

/// <summary>
/// Prerja tërthore e kolonës në koordinata lokale (mm): kontura CCW, lloji dhe gjeometria ndihmëse
/// (krahët drejtkëndësh, kontura e zvogëluar, perimetri).
/// </summary>
public sealed class Section
{
    public ShapeKind Kind { get; }
    /// <summary>Emri i formës: "", "L", "T", "+", "U", "6-këndësh"…</summary>
    public string Name { get; }
    public IReadOnlyList<P2> Outline { get; }
    /// <summary>Rreth: diametri; ovale: gjerësia e shkurtër.</summary>
    public double D { get; }
    public P2 Center { get; }
    /// <summary>
    /// L me kënd jo 90° (60°, 120°, 135°…): dy krahë me faqe paralele që nisin te qoshja e jashtme.
    /// Null për format e tjera.
    /// </summary>
    public IReadOnlyList<Arm>? Arms { get; }
    /// <summary>Vrimat (kolona e zbrazët), CW; bosh për kolonat e plota.</summary>
    public IReadOnlyList<IReadOnlyList<P2>> Holes { get; private set; } = Array.Empty<IReadOnlyList<P2>>();
    /// <summary>Kopje me vrima (kolona e zbrazët).</summary>
    public Section WithHoles(IEnumerable<IReadOnlyList<P2>> holes) { var c = (Section)MemberwiseClone(); c.Holes = holes.ToList(); return c; }
    public bool Hollow => Holes.Count > 0;
    /// <summary>Kolona çelik–beton: profili i futur (null për kolonat b/a).</summary>
    public EncasedSteel? Steel { get; private set; }
    public Section WithSteel(EncasedSteel? st) { var c = (Section)MemberwiseClone(); c.Steel = st; return c; }
    /// <summary>Trashësia më e vogël e murit të kolonës së zbrazët.</summary>
    public double Wall => Holes.Count == 0 ? MinThickness : Holes.SelectMany(h => h).Min(v => Geo.DistToPoly(Outline, v));
    /// <summary>Përmasa më e vogël e prerjes së plotë (EC8 5.6.3: h te mbivendosja); te e zbrazëta = përmasa e jashtme.</summary>
    public double MinDim => Holes.Count > 0 ? Math.Min(B, H) : MinThickness;
    /// <summary>Vrimat e zgjeruara me d drejt betonit (vija e stafës / e shufrave rreth vrimës), CW.</summary>
    public List<List<P2>> HoleOffset(double d) => Holes.Select(h => Geo.Offset(h, d)).ToList();
    /// <summary>Vijat e qendrave të shufrave në d nga betoni: e jashtme (Inset) + rreth çdo vrime.</summary>
    public List<List<P2>> BarLines(double d) => new List<List<P2>> { Inset(d) }.Concat(HoleOffset(d)).ToList();
    /// <summary>Pika më e afërt mbi vijat e shufrave.</summary>
    public static P2 Nearest(List<List<P2>> lines, P2 p) => lines.Select(l => Geo.Closest(l, p)).OrderBy(q => (q - p).Len).First();
    /// <summary>Brenda vijës së jashtme dhe jashtë vijave rreth vrimave.</summary>
    public static bool Within(List<List<P2>> lines, P2 p) => Geo.Inside(lines[0], p) && lines.Skip(1).All(h => !Geo.Inside(h, p));
    /// <summary>Sipërfaqja e bërthamës deri në d nga faqet (pa vrimat).</summary>
    public double CoreArea(double d) => Kind == ShapeKind.Circle
        ? Math.PI * Math.Pow(D / 2 - d, 2)
        : Math.Abs(Geo.Area(Inset(d))) - HoleOffset(d).Sum(h => Math.Abs(Geo.Area(h)));
    /// <summary>Këndi i qoshes së jashtme të L-së së pjerrët (gradë).</summary>
    public double Angle => Arms is { } a ? Math.Acos(Math.Clamp(a[0].U.Dot(a[1].U), -1, 1)) * 180 / Math.PI : 90;

    Section(ShapeKind kind, string name, IReadOnlyList<P2> outline, double d, P2 center, IReadOnlyList<Arm>? arms = null)
    {
        Kind = kind; Name = name; Outline = outline; D = d; Center = center; Arms = arms;
    }

    public Box Bounds { get { var b = Box.Empty; foreach (var p in Outline) b.Add(p); return b; } }
    public double B => Bounds.W;
    public double H => Bounds.H;
    public double Area => (Kind == ShapeKind.Circle ? Math.PI * D * D / 4 : Math.Abs(Geo.Area(Outline))) - Holes.Sum(h => Math.Abs(Geo.Area(h)));
    public bool IsRect => Kind == ShapeKind.Rect;

    /// <summary>Përmasa më e madhe hc (EC8 lcr) dhe trashësia më e vogël (EC2 9.5.3 scl,tmax).</summary>
    public double MaxDim => Kind == ShapeKind.Circle ? D : Math.Max(B, H);
    public double MinThickness => Kind switch
    {
        _ when Holes.Count > 0 => Wall,
        ShapeKind.Circle => D,
        ShapeKind.Oval => Math.Min(B, H),
        ShapeKind.Ortho => Legs().Min(l => Math.Min(l.W, l.H)),
        _ when Arms is { } a => a.Min(x => x.T),
        _ => Math.Min(B, H),
    };

    /// <summary>Shumëkëndësh i rregullt (6-, 8-këndësh…): ka një përmasë të vetme, ndërmjet brinjëve paralele.</summary>
    public bool Regular => Kind == ShapeKind.Polygon && Outline.Count > 4 && Geo.IsConvex(Outline) && Arms is null
        && Enumerable.Range(0, Outline.Count).Select(i => (Outline[(i + 1) % Outline.Count] - Outline[i]).Len).ToList() is var s && s.Max() - s.Min() < 0.03 * s.Max()
        && Outline.Select(q => (q - Center).Len).ToList() is var r && r.Max() - r.Min() < 0.03 * r.Max();

    /// <summary>Teksti i prerjes për fletët: 40x60, Ø60, L 80x80/30, ovale 150x50, 6-këndësh 60.</summary>
    public string Label
    {
        get
        {
            string cm(double v) => Num.Cm(v);
            if (Holes.Count > 0) return $"e zbrazët {cm(B)}x{cm(H)}/{cm(Wall)}";
            if (Steel is { } stl) return $"{(Kind == ShapeKind.Circle ? $"Ø{cm(D)}" : $"{cm(B)}x{cm(H)}")}+{stl.Prof.Name}";
            return Kind switch
            {
                ShapeKind.Rect => $"{cm(B)}x{cm(H)}",
                ShapeKind.Circle => $"Ø{cm(D)}",
                ShapeKind.Oval => $"ovale {cm(B)}x{cm(H)}",
                // L e pjerrët: këndi, krahët (faqja e jashtme) dhe trashësia
                _ when Arms is { } a => $"L {Angle:0}° {cm(a[0].Len)}/{cm(a[1].Len)}/{(Math.Abs(a[0].T - a[1].T) < 1 ? cm(a[0].T) : cm(a[0].T) + "-" + cm(a[1].T))}",
                // poligon i rregullt: përmasa ndërmjet brinjëve paralele (2 × rrezja e brendshme)
                ShapeKind.Polygon => $"{Name} {cm(2 * Enumerable.Range(0, Outline.Count).Min(i => Geo.DistToSeg(Center, Outline[i], Outline[(i + 1) % Outline.Count])))}",
                _ => $"{Name} {cm(B)}x{cm(H)}/{cm(MinThickness)}",
            };
        }
    }

    /// <summary>Nënshkrimi i gjeometrisë (për grupimin e kolonave identike).</summary>
    public string Key => $"{Kind}:{string.Join(";", Outline.Select(p => $"{Num.K(p.X, 5)},{Num.K(p.Y, 5)}"))}"
        + string.Concat(Holes.Select(h => "|h:" + string.Join(";", h.Select(p => $"{Num.K(p.X, 5)},{Num.K(p.Y, 5)}"))))
        + (Steel is { } st ? $"|s:{st.Label}:" + string.Join(";", st.Outline.Select(p => $"{Num.K(p.X, 5)},{Num.K(p.Y, 5)}")) : "");

    // ------------------------------------------------------------------ krijimi

    public static Section Rect(double b, double h, P2 c = default) =>
        new(ShapeKind.Rect, "", new[] { c + new P2(-b / 2, -h / 2), c + new P2(b / 2, -h / 2), c + new P2(b / 2, h / 2), c + new P2(-b / 2, h / 2) }, 0, c);

    public static Section Circle(double d, P2 c = default) =>
        new(ShapeKind.Circle, "", Geo.CirclePts(c, d / 2, 72), d, c);

    /// <summary>Prerja nga elementi, në koordinatat lokale të tij.</summary>
    public static Section Of(Element e)
    {
        var pr = e.Profile;
        if (pr is null) return Rect(e.B, e.H);
        Section sec;
        if (pr.Kind == ShapeKind.Circle || (pr.D > 0 && pr.Outline.Count == 0)) sec = Circle(pr.D > 0 ? pr.D : Math.Max(e.B, e.H));
        else if (pr.Outline.Count < 3) sec = Rect(e.B, e.H);
        else sec = FromOutline(pr.Outline);
        // kolona e zbrazët: kontura e jashtme si poligon (shufra në dy unaza) + vrimat CW
        var holes = pr.Holes.Where(h => h.Count >= 3).Select(h =>
        {
            var q = Geo.Clean(h);
            if (Geo.Area(q) > 0) q.Reverse();
            return (IReadOnlyList<P2>)q;
        }).ToList();
        if (holes.Count > 0 && sec.Kind != ShapeKind.Circle)
            sec = new Section(ShapeKind.Polygon, "e zbrazët", sec.Outline, 0, sec.Center).WithHoles(holes);
        // kolona çelik–beton: profili në qendër të prerjes
        if (SteelProfile.Parse(pr.Steel) is { } sp)
        {
            string grade = string.IsNullOrWhiteSpace(pr.SteelGrade) ? "" : pr.SteelGrade!.Trim().ToUpperInvariant();
            sec = sec.WithSteel(new EncasedSteel(sp, grade, grade.Length > 0 ? SteelProfile.Fy(grade) : 0, sp.Outline(sec.Center, pr.SteelAngle),
                sp.Parts(sec.Center, pr.SteelAngle).Select(q => (IReadOnlyList<P2>)q).ToList()));
        }
        return sec;
    }

    /// <summary>Njeh llojin nga kontura: drejtkëndësh, rreth, ovale, poligon, ortogonale (L, T, +…).</summary>
    public static Section FromOutline(IReadOnlyList<P2> raw)
    {
        var pts = Geo.Clean(raw);
        if (Geo.Area(pts) < 0) pts.Reverse();
        var c = Geo.Centroid(pts);
        int n = pts.Count;
        bool ortho = Geo.IsOrtho(pts);
        if (n == 4 && ortho)
        {
            var b = Geo.BoundsOf(pts);
            return new(ShapeKind.Rect, "", Rect(b.W, b.H, b.Center).Outline, 0, b.Center);
        }
        if (n >= 12 && !ortho)
        {
            var radii = pts.Select(p => (p - c).Len).ToList();
            double rm = radii.Average();
            if (radii.All(r => Math.Abs(r - rm) <= 0.02 * rm + 2))
                return Circle(2 * rm, c);
            if (Geo.IsStadium(pts, out var st))
                return new(ShapeKind.Oval, "ovale", pts, st.Short, st.Center);
        }
        if (ortho)
        {
            var s = new Section(ShapeKind.Ortho, "", pts, 0, c);
            var legs = s.Legs();
            int reflex = Geo.Reflex(pts);
            string name = (n, reflex, legs.Count) switch
            {
                (6, 1, _) => "L",
                (8, 2, 2) => "T",
                (8, 2, 3) => "U",
                (12, 4, 2) => "+",
                _ => "formë",
            };
            return new(ShapeKind.Ortho, name, pts, 0, c);
        }
        if (SkewArms(pts) is { } arms) return new(ShapeKind.Polygon, "L", pts, 0, c, arms);
        return new(ShapeKind.Polygon, Geo.IsConvex(pts) ? $"{n}-këndësh" : "poligon", pts, 0, c);
    }

    /// <summary>
    /// L me kënd të çfarëdoshëm: 6 kulme, një qoshe rihyrëse, krahë me faqe paralele dhe skaje pingule.
    /// Kthen krahët (i pari pas qoshes së jashtme sipas CCW) ose null. Këndi lejohet 40°–150°.
    /// </summary>
    public static List<Arm>? SkewArms(IReadOnlyList<P2> pts)
    {
        if (pts.Count != 6 || Geo.Reflex(pts) != 1) return null;
        int r = Enumerable.Range(0, 6).First(i => (pts[i] - pts[(i + 5) % 6]).Cross(pts[(i + 1) % 6] - pts[i]) < -1e-6);
        P2 V(int k) => pts[(r + k) % 6];
        P2 o = V(3), p1 = V(4), q1 = V(5), i0 = V(0), q2 = V(1), p2 = V(2);
        var u1 = (p1 - o).Unit; var n1 = u1.Perp;
        var u2 = (p2 - o).Unit; var n2 = u2.Perp * -1;
        const double tol = 0.02;   // ~1°
        bool Par(P2 a, P2 b) => Math.Abs(a.Unit.Cross(b)) < tol && a.Unit.Dot(b) > 0;
        if (!Par(q1 - p1, n1) || !Par(i0 - q1, u1 * -1) || !Par(p2 - q2, n2 * -1) || !Par(q2 - i0, u2)) return null;
        double t1 = (q1 - p1).Dot(n1), t2 = (q2 - p2).Dot(n2);
        double alpha = Math.Acos(Math.Clamp(u1.Dot(u2), -1, 1)) * 180 / Math.PI;
        if (t1 < 50 || t2 < 50 || alpha < 40 || alpha > 150) return null;
        var a1 = new Arm(o, u1, n1, t1, (p1 - o).Len);
        var a2 = new Arm(o, u2, n2, t2, (p2 - o).Len);
        // kulmet e stafave të krahëve (faqja e brendshme e njërit pret faqen e jashtme të tjetrit) duhet të bien mbi konturë
        double s1 = a2.S(a1.Cross(t1, a2, 0)), s2 = a1.S(a2.Cross(t2, a1, 0));
        if (s1 <= 0 || s1 >= a2.Len || s2 <= 0 || s2 >= a1.Len) return null;
        return new() { a1, a2 };
    }

    /// <summary>
    /// Pjesa e betonit që i takon çdo krahu të L-së së pjerrët (CCW): O, skaji i jashtëm, skaji i brendshëm,
    /// dhe kulmi R ku faqja e brendshme e krahut pret faqen e jashtme të krahut tjetër. Katërkëndëshat mbivendosen në nyje.
    /// </summary>
    public List<List<P2>> ArmQuads()
    {
        var res = new List<List<P2>>();
        if (Arms is not { } a) return res;
        var (a1, a2) = (a[0], a[1]);
        res.Add(new() { a1.O, a1.At(a1.Len, 0), a1.At(a1.Len, a1.T), a1.Cross(a1.T, a2, 0) });
        res.Add(new() { a2.O, a2.Cross(a2.T, a1, 0), a2.At(a2.Len, a2.T), a2.At(a2.Len, 0) });
        return res;
    }

    /// <summary>Kopje e zhvendosur/rrotulluar (p.sh. në koordinatat e kolonës së plotë).</summary>
    public Section Map(Func<P2, P2> f)
    {
        var pts = Outline.Select(f).ToList();
        if (Geo.Area(pts) < 0) pts.Reverse();
        var res = new Section(Kind, Name, pts, D, f(Center), Arms is null ? null : SkewArms(pts));
        if (Steel is { } stl) res = res.WithSteel(stl.Map(f));
        if (Holes.Count == 0) return res;
        return res.WithHoles(Holes.Select(h =>
        {
            var q = h.Select(f).ToList();
            if (Geo.Area(q) > 0) q.Reverse();
            return (IReadOnlyList<P2>)q;
        }));
    }

    // ------------------------------------------------------------------ gjeometria

    public bool Contains(P2 p, double tol = 0) =>
        (Kind == ShapeKind.Circle ? (p - Center).Len <= D / 2 + tol : Geo.Inside(Outline, p) || (tol > 0 && Geo.DistToPoly(Outline, p) <= tol))
        && !Holes.Any(h => Geo.Inside(h, p) && Geo.DistToPoly(h, p) > tol);

    /// <summary>Kontura e zvogëluar nga brenda me d (shtresa mbrojtëse, vija e stafës, qendra e shufrave).</summary>
    public List<P2> Inset(double d) =>
        Kind == ShapeKind.Circle ? Geo.CirclePts(Center, D / 2 - d, 72) : Geo.Offset(Outline, d);

    /// <summary>Krahët drejtkëndësh (drejtkëndëshat maksimalë që mbulojnë konturën ortogonale).</summary>
    public List<Box> Legs()
    {
        if (Kind == ShapeKind.Rect) return new() { Bounds };
        if (Kind != ShapeKind.Ortho) return new() { Bounds };
        return Geo.MaxRects(Outline);
    }

    /// <summary>Normalja nga brenda e brinjës më të afërt (për kthesat e shufrave).</summary>
    public P2 InwardNormal(P2 p, P2 prefer = default)
    {
        if (Kind == ShapeKind.Circle) return (Center - p).Unit;
        double best = double.MaxValue; P2 n = new(0, 1);
        for (int i = 0; i < Outline.Count; i++)
        {
            var a = Outline[i]; var b = Outline[(i + 1) % Outline.Count];
            double dist = Geo.DistToSeg(p, a, b);
            var ni = (b - a).Unit.Perp;
            // në qoshe: parapëlqe drejtimin e dhënë (p.sh. sipas v), që shufrat e qosheve të kthehen si faqja e tyre
            double score = dist - (prefer.Len > 0 && Math.Abs(ni.Dot(prefer)) > 0.9 ? 1.5 : 0);
            if (score < best) { best = score; n = ni; }
        }
        // kolona e zbrazët: shufrat pranë vrimës kthehen nga betoni (larg vrimës); vrimat janë CW → Perp drejt betonit
        foreach (var h in Holes)
            for (int i = 0; i < h.Count; i++)
            {
                var a = h[i]; var b = h[(i + 1) % h.Count];
                double dist = Geo.DistToSeg(p, a, b);
                if (dist < best) { best = dist; n = (b - a).Unit.Perp; }
            }
        return n;
    }

    /// <summary>Parametri sipas perimetrit (mm) i pikës më të afërt të konturës.</summary>
    public double PerimeterParam(P2 p) => Geo.PerimeterParam(Kind == ShapeKind.Circle ? Geo.CirclePts(Center, D / 2, 144) : Outline, p);
    public double Perimeter => Kind == ShapeKind.Circle ? Math.PI * D : Geo.Perimeter(Outline);
}

/// <summary>Gjeometri poligonesh (mm).</summary>
public static class Geo
{
    public static double Area(IReadOnlyList<P2> p)
    {
        double a = 0;
        for (int i = 0; i < p.Count; i++) { var q = p[i]; var r = p[(i + 1) % p.Count]; a += q.X * r.Y - r.X * q.Y; }
        return a / 2;
    }

    public static P2 Centroid(IReadOnlyList<P2> p)
    {
        double a = Area(p);
        if (Math.Abs(a) < 1e-9) return new P2(p.Average(q => q.X), p.Average(q => q.Y));
        double cx = 0, cy = 0;
        for (int i = 0; i < p.Count; i++)
        {
            var q = p[i]; var r = p[(i + 1) % p.Count]; double f = q.X * r.Y - r.X * q.Y;
            cx += (q.X + r.X) * f; cy += (q.Y + r.Y) * f;
        }
        return new P2(cx / (6 * a), cy / (6 * a));
    }

    public static Box BoundsOf(IEnumerable<P2> pts) { var b = Box.Empty; foreach (var p in pts) b.Add(p); return b; }

    public static double Perimeter(IReadOnlyList<P2> p)
    {
        double s = 0; for (int i = 0; i < p.Count; i++) s += (p[(i + 1) % p.Count] - p[i]).Len; return s;
    }

    public static List<P2> CirclePts(P2 c, double r, int n) =>
        Enumerable.Range(0, n).Select(i => c + new P2(Math.Cos(2 * Math.PI * i / n), Math.Sin(2 * Math.PI * i / n)) * r).ToList();

    /// <summary>Heq pikat e dyfishta dhe ato në vijë të drejtë.</summary>
    public static List<P2> Clean(IReadOnlyList<P2> raw, double tol = 0.5)
    {
        var p = new List<P2>();
        foreach (var q in raw) if (p.Count == 0 || (q - p[^1]).Len > tol) p.Add(q);
        if (p.Count > 1 && (p[0] - p[^1]).Len <= tol) p.RemoveAt(p.Count - 1);
        bool changed = true;
        while (changed && p.Count > 3)
        {
            changed = false;
            for (int i = 0; i < p.Count; i++)
            {
                var a = p[(i - 1 + p.Count) % p.Count]; var b = p[i]; var c = p[(i + 1) % p.Count];
                var u = b - a; var v = c - b;
                if (u.Len < tol || Math.Abs(u.Unit.Cross(v.Unit)) < 1e-4 && u.Dot(v) > 0) { p.RemoveAt(i); changed = true; break; }
            }
        }
        return p;
    }

    public static bool IsOrtho(IReadOnlyList<P2> p, double tol = 1)
    {
        for (int i = 0; i < p.Count; i++)
        {
            var d = p[(i + 1) % p.Count] - p[i];
            if (Math.Abs(d.X) > tol && Math.Abs(d.Y) > tol) return false;
        }
        return true;
    }

    public static bool IsConvex(IReadOnlyList<P2> p) => Reflex(p) == 0;

    /// <summary>Numri i kulmeve rihyrëse (kënd i brendshëm &gt; 180°) për konturë CCW.</summary>
    public static int Reflex(IReadOnlyList<P2> p)
    {
        int n = 0;
        for (int i = 0; i < p.Count; i++)
        {
            var a = p[(i - 1 + p.Count) % p.Count]; var b = p[i]; var c = p[(i + 1) % p.Count];
            if ((b - a).Cross(c - b) < -1e-6) n++;
        }
        return n;
    }

    /// <summary>Kontrollon nëse kontura është "pistë" (dy gjysmërrathë + dy brinjë të drejta).</summary>
    public static bool IsStadium(IReadOnlyList<P2> p, out (P2 Center, double Short, bool AlongX) st)
    {
        var b = BoundsOf(p);
        bool alongX = b.W >= b.H;
        double sh = Math.Min(b.W, b.H), lg = Math.Max(b.W, b.H);
        st = (b.Center, sh, alongX);
        if (lg < sh * 1.1) return false;
        double r = sh / 2, a = lg / 2 - r, tol = 0.02 * sh + 2;
        foreach (var q0 in p)
        {
            var q = q0 - b.Center; if (!alongX) q = new P2(q.Y, q.X);
            bool ok = (Math.Abs(Math.Abs(q.Y) - r) <= tol && Math.Abs(q.X) <= a + tol)
                      || Math.Abs((q - new P2(Math.Sign(q.X) * a, 0)).Len - r) <= tol;
            if (!ok) return false;
        }
        return true;
    }

    public static bool Inside(IReadOnlyList<P2> poly, P2 p)
    {
        bool c = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            var a = poly[i]; var b = poly[j];
            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) c = !c;
        }
        return c;
    }

    /// <summary>
    /// Qelizat (nga <paramref name="o"/>, hapi <paramref name="g"/>) me qendër brenda poligonit marrin vlerën <paramref name="value"/>. Rezultati
    /// është i njëjtë me <see cref="Inside(IReadOnlyList{P2}, P2)"/> për çdo qelizë, por rreshti pritet vetëm një herë me çdo brinjë.
    /// </summary>
    public static void Raster(bool[,] cell, P2 o, double g, IReadOnlyList<P2> poly, bool value) => Raster(cell, o, g, poly, _ => value);
    /// <summary>Si më sipër, por vlera e re varet nga ajo që qeliza ka tani.</summary>
    public static void Raster<T>(T[,] cell, P2 o, double g, IReadOnlyList<P2> poly, Func<T, T> next)
    {
        int nx = cell.GetLength(0), ny = cell.GetLength(1); if (poly.Count < 3) return;
        var bb = BoundsOf(poly); var xs = new List<double>();
        int j0 = Math.Max(0, (int)Math.Floor((bb.MinY - o.Y) / g) - 1), j1 = Math.Min(ny - 1, (int)Math.Ceiling((bb.MaxY - o.Y) / g) + 1);
        for (int j = j0; j <= j1; j++)
        {
            double y = o.Y + (j + 0.5) * g; xs.Clear();
            for (int i = 0, k = poly.Count - 1; i < poly.Count; k = i++)
            {
                var a = poly[i]; var b = poly[k];
                if ((a.Y > y) != (b.Y > y)) xs.Add((b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X);
            }
            if (xs.Count == 0) continue;
            xs.Sort();
            int i0 = Math.Max(0, (int)Math.Floor((xs[0] - o.X) / g) - 1), n = 0;
            for (int i = i0; i < nx; i++)
            {
                double x = o.X + (i + 0.5) * g;
                while (n < xs.Count && !(x < xs[n])) n++;
                if (n == xs.Count) break;
                if ((xs.Count - n) % 2 == 1) cell[i, j] = next(cell[i, j]);
            }
        }
    }

    public static double DistToSeg(P2 p, P2 a, P2 b)
    {
        var ab = b - a; double l2 = ab.Dot(ab);
        if (l2 < 1e-9) return (p - a).Len;
        double t = Math.Clamp((p - a).Dot(ab) / l2, 0, 1);
        return (p - (a + ab * t)).Len;
    }

    public static double DistToPoly(IReadOnlyList<P2> poly, P2 p)
    {
        double d = double.MaxValue;
        for (int i = 0; i < poly.Count; i++) d = Math.Min(d, DistToSeg(p, poly[i], poly[(i + 1) % poly.Count]));
        return d;
    }

    /// <summary>Pika e konturës në gjatësinë t (mm) nga kulmi i parë, sipas perimetrit.</summary>
    public static P2 PointAt(IReadOnlyList<P2> poly, double t)
    {
        double per = Perimeter(poly);
        t = ((t % per) + per) % per;
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % poly.Count]; double l = (b - a).Len;
            if (t <= l + 1e-9) return a + (b - a) * (l < 1e-9 ? 0 : t / l);
            t -= l;
        }
        return poly[0];
    }

    /// <summary>Pika ku rrezja nga o në drejtimin dir pret konturën (e para); null kur nuk e pret.</summary>
    public static P2? Ray(IReadOnlyList<P2> poly, P2 o, P2 dir)
    {
        var far = o + dir.Unit * 1e6;
        P2? best = null; double bd = double.MaxValue;
        for (int i = 0; i < poly.Count; i++)
            if (Intersect(o, far, poly[i], poly[(i + 1) % poly.Count], out var x) && (x - o).Len < bd) { bd = (x - o).Len; best = x; }
        return best;
    }

    /// <summary>Pika më e afërt e konturës (projeksioni mbi brinjët).</summary>
    public static P2 Closest(IReadOnlyList<P2> poly, P2 p)
    {
        P2 best = poly[0]; double bd = double.MaxValue;
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % poly.Count]; var ab = b - a; double l2 = ab.Dot(ab);
            double t = l2 < 1e-9 ? 0 : Math.Clamp((p - a).Dot(ab) / l2, 0, 1);
            var q = a + ab * t; double d = (p - q).Len;
            if (d < bd) { bd = d; best = q; }
        }
        return best;
    }

    public static double PerimeterParam(IReadOnlyList<P2> poly, P2 p)
    {
        double best = double.MaxValue, at = 0, run = 0;
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % poly.Count]; var ab = b - a; double l = ab.Len;
            double t = l < 1e-9 ? 0 : Math.Clamp((p - a).Dot(ab) / (l * l), 0, 1);
            double d = (p - (a + ab * t)).Len;
            if (d < best) { best = d; at = run + t * l; }
            run += l;
        }
        return at;
    }

    /// <summary>
    /// Sa e mbush figura kutinë me drejtimet <paramref name="u"/> dhe pingul: √(A / (wu·wv)); 1 për drejtkëndëshin e drejtuar njësoj. Rrethi (shumë
    /// kulme) merret me diametrin e tij.
    /// </summary>
    static double Fill(IReadOnlyList<P2> p, double wu, double wv) => p.Count > 8 || wu * wv < 1 ? 1 : Math.Sqrt(Math.Min(1, Math.Abs(Area(p)) / (wu * wv)));
    /// <summary>
    /// Gjerësia e kolonës përgjatë <paramref name="u"/> për momentin e pllakës: drejtkëndëshi i barasvlershëm, me sipërfaqen e saj dhe raportin e
    /// kutisë. Kolona e rrotulluar 45° nuk merret sa diagonalja.
    /// </summary>
    public static double Across(IReadOnlyList<P2> p, P2 u)
    {
        if (p.Count == 0) return 0; var v = u.Perp; double wu = p.Max(q => q.Dot(u)) - p.Min(q => q.Dot(u)), wv = p.Max(q => q.Dot(v)) - p.Min(q => q.Dot(v)); return wu * Fill(p, wu, wv);
    }

    /// <summary>Kontura e zhvendosur nga brenda me d (poligon CCW; brinjët paralele zhvendosen, kulmet priten).</summary>
    public static List<P2> Offset(IReadOnlyList<P2> p, double d)
    {
        int n = p.Count;
        var res = new List<P2>(n);
        for (int i = 0; i < n; i++)
        {
            var a0 = p[(i - 1 + n) % n]; var a1 = p[i]; var a2 = p[(i + 1) % n];
            var n1 = (a1 - a0).Unit.Perp; var n2 = (a2 - a1).Unit.Perp;
            var q1 = a0 + n1 * d; var d1 = a1 - a0;
            var q2 = a1 + n2 * d; var d2 = a2 - a1;
            double den = d1.Cross(d2);
            if (Math.Abs(den) < 1e-9) { res.Add(a1 + n1 * d); continue; }
            double t = (q2 - q1).Cross(d2) / den;
            res.Add(q1 + d1 * t);
        }
        return res;
    }

    /// <summary>
    /// Drejtkëndëshat maksimalë të një konture ortogonale (krahët e L, T, +, U):
    /// rrjeta e x/y të kulmeve, qelizat brenda, pastaj të gjithë drejtkëndëshat e plotë që s'përfshihen në një më të madh.
    /// </summary>
    public static List<Box> MaxRects(IReadOnlyList<P2> poly)
    {
        var xs = poly.Select(p => Math.Round(p.X, 1)).Distinct().OrderBy(v => v).ToArray();
        var ys = poly.Select(p => Math.Round(p.Y, 1)).Distinct().OrderBy(v => v).ToArray();
        int nx = xs.Length - 1, ny = ys.Length - 1;
        var cell = new bool[nx, ny];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < ny; j++)
                cell[i, j] = Inside(poly, new P2((xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2));
        var rects = new List<(int i0, int j0, int i1, int j1)>();
        for (int i0 = 0; i0 < nx; i0++)
            for (int j0 = 0; j0 < ny; j0++)
                for (int i1 = i0; i1 < nx; i1++)
                    for (int j1 = j0; j1 < ny; j1++)
                    {
                        bool full = true;
                        for (int i = i0; i <= i1 && full; i++)
                            for (int j = j0; j <= j1 && full; j++) full = cell[i, j];
                        if (full) rects.Add((i0, j0, i1, j1));
                    }
        var max = rects.Where(r => !rects.Any(o => o != r && o.i0 <= r.i0 && o.j0 <= r.j0 && o.i1 >= r.i1 && o.j1 >= r.j1)).ToList();
        return max.Select(r => new Box(xs[r.i0], ys[r.j0], xs[r.i1 + 1], ys[r.j1 + 1]))
                  .OrderByDescending(b => b.W * b.H).ToList();
    }

    /// <summary>Pikat e kryqëzimit të dy segmenteve (nëse priten).</summary>
    public static bool Intersect(P2 a, P2 b, P2 c, P2 d, out P2 x)
    {
        x = default;
        var r = b - a; var s = d - c; double den = r.Cross(s);
        if (Math.Abs(den) < 1e-9) return false;
        double t = (c - a).Cross(s) / den, u = (c - a).Cross(r) / den;
        if (t < -1e-6 || t > 1 + 1e-6 || u < -1e-6 || u > 1 + 1e-6) return false;
        x = a + r * t; return true;
    }
}
