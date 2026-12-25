using System.Text.Json.Serialization;
using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>Si vizatohet vija: një vijë, polilinjë (vija dhe harqe), spline nëpër pika, drejtkëndësh, rreth.</summary>
public enum LineForm { Line, Poly, Spline, Rect, Circle }

/// <summary>Në çfarë kthehet vija; None = mbetet vijë.</summary>
public enum LineTo { None, Column, Beam, Wall, Basement, Slab, Hole }

/// <summary>
/// Vijë ndihmëse e planit (moduli "Vija"): vizatohet mbi plan, ngjitja e kap, dhe kthehet në kolonë, tra, mur, soletë ose çarje. Ruhet te
/// shënimet e planit (<see cref="PlanNotes.Lines"/>), nuk është pjesë e modelit; te fleta del vetëm kur kërkohet (<see cref="Print"/>).
/// Pikat në mm plani.
/// </summary>
public sealed class PlanLine
{
    public string Id { get; set; } = "";
    /// <summary>Çelësi i katit (<see cref="Vk.Core.Level.Id"/>) ku u vizatua.</summary>
    public string Level { get; set; } = "";
    /// <summary>Duket në planet e të gjitha kateve.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool All { get; set; }
    public LineForm Form { get; set; }
    /// <summary>Kulmet me radhë; spline: pikat nga ku kalon; rrethi: qendra.</summary>
    public List<P2> P { get; set; } = new();
    /// <summary>Kufiza e harkut nga pika i te tjetra (tan(θ/4), + = kundër orës); null = të gjitha të drejta.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<double>? Bulge { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Closed { get; set; }
    /// <summary>Rrezja e rrethit (mm).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double R { get; set; }
    /// <summary>Vijë e ndërprerë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Dash { get; set; }
    /// <summary>Del edhe te fleta K-SP, DWG dhe PDF.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Print { get; set; }

    public PlanLine Copy() { var c = (PlanLine)MemberwiseClone(); c.P = P.ToList(); c.Bulge = Bulge?.ToList(); return c; }

    [JsonIgnore] public bool Round => Form == LineForm.Circle;
    [JsonIgnore] public bool Ring => Round || Closed && P.Count > 2;
    /// <summary>Vija është e këtij kati; kur kati ndahet në kulla ("çelësi@@…"), vija e tij duket te të gjitha.</summary>
    public bool On(Level l) => All || Level == l.Id || l.Id.StartsWith(Level + "@@", StringComparison.Ordinal);
    double B(int i) => Bulge is { } b && i < b.Count ? b[i] : 0;

    // ================================================================= pikat

    /// <summary>Vija si pika të dendura; te e mbyllura pika e parë nuk përsëritet.</summary>
    public List<P2> Pts()
    {
        if (Round) return P.Count == 0 || R <= 0 ? new() : Circle(P[0], R).Points();
        if (Form == LineForm.Spline) return Spline(P, Closed);
        var res = new List<P2>(); int n = P.Count;
        for (int i = 0; i < n; i++)
        {
            res.Add(P[i]); if (i + 1 >= n && !Ring) break;
            if (B(i) != 0) res.AddRange(Contour.Arc(P[i], P[(i + 1) % n], B(i)));
        }
        return res;
    }

    /// <summary>Rrethi si dy gjysmërrathë.</summary>
    public static Contour Circle(P2 c, double r) { var k = new Contour(); foreach (int s in new[] { -1, 1 }) k.N.Add(new Contour.Node { P = c + new P2(s * r, 0), Bulge = 1 }); return k; }

    /// <summary>Lakorja e lëmuar nëpër pikat e dhëna (Catmull-Rom centripetale: pa sythe edhe kur pikat janë në largësi të ndryshme).</summary>
    public static List<P2> Spline(IReadOnlyList<P2> p, bool closed)
    {
        int n = p.Count; if (n < 3) return p.ToList(); closed &= n > 2;
        P2 At(int i) => closed ? p[((i % n) + n) % n] : i < 0 ? p[0] * 2 - p[1] : i >= n ? p[^1] * 2 - p[^2] : p[i];
        var res = new List<P2>(); int segs = closed ? n : n - 1;
        for (int s = 0; s < segs; s++)
        {
            P2 a = At(s - 1), b = At(s), c = At(s + 1), d = At(s + 2);
            double T(P2 x, P2 y) => Math.Max(1e-3, Math.Sqrt((y - x).Len)); double t1 = T(a, b), t2 = t1 + T(b, c), t3 = t2 + T(c, d);
            int k = Math.Clamp((int)Math.Ceiling((c - b).Len / 150), 8, 32);
            for (int j = 0; j < k; j++)
            {
                double t = t1 + (t2 - t1) * j / k;
                P2 a1 = a * ((t1 - t) / t1) + b * (t / t1), a2 = b * ((t2 - t) / (t2 - t1)) + c * ((t - t1) / (t2 - t1)), a3 = c * ((t3 - t) / (t3 - t2)) + d * ((t - t2) / (t3 - t2));
                P2 b1 = a1 * ((t2 - t) / t2) + a2 * (t / t2), b2 = a2 * ((t3 - t) / (t3 - t1)) + a3 * ((t - t1) / (t3 - t1));
                res.Add(j == 0 ? b : Rnd(b1 * ((t2 - t) / (t2 - t1)) + b2 * ((t - t1) / (t2 - t1))));
            }
        }
        if (!closed) res.Add(p[^1]);
        return res;
    }

    static P2 Rnd(P2 q) => new(Math.Round(q.X, 1), Math.Round(q.Y, 1));

    /// <summary>Copat e vijës: të drejta (Path = null) ose me hark, me pikat e boshtit nga A te B.</summary>
    public List<(P2 A, P2 B, List<P2>? Path)> Edges()
    {
        var res = new List<(P2, P2, List<P2>?)>();
        if (Round) { if (R > 0 && P.Count > 0) { var k = Circle(P[0], R); for (int i = 0; i < 2; i++) res.Add((k[i], k[i + 1], Arc(k[i], k[i + 1], 1))); } return res; }
        if (Form == LineForm.Spline && P.Count > 2)
        {
            var q = Pts(); if (!Ring) { res.Add((q[0], q[^1], q)); return res; }
            int h = q.Count / 2; res.Add((q[0], q[h], q.Take(h + 1).ToList())); res.Add((q[h], q[0], q.Skip(h).Append(q[0]).ToList())); return res;
        }
        for (int i = 0; i < (Ring ? P.Count : P.Count - 1); i++) { P2 a = P[i], b = P[(i + 1) % P.Count]; res.Add((a, b, B(i) == 0 ? null : Arc(a, b, B(i)))); }
        return res;
        static List<P2> Arc(P2 a, P2 b, double g) { var l = new List<P2> { a }; l.AddRange(Contour.Arc(a, b, g)); l.Add(b); return l; }
    }

    public double Len { get { if (Round) return 2 * Math.PI * R; var q = Pts(); double s = 0; for (int i = 1; i < q.Count; i++) s += (q[i] - q[i - 1]).Len; return Ring && q.Count > 1 ? s + (q[0] - q[^1]).Len : s; } }
    [JsonIgnore] public double Area => Round ? Math.PI * R * R : Ring ? Math.Abs(Geo.Area(Pts())) : 0;
    [JsonIgnore] public P2 C => Round && P.Count > 0 ? P[0] : Geo.BoundsOf(P.Count > 0 ? Pts() : new List<P2> { new(0, 0) }).Center;

    public double Dist(P2 q)
    {
        if (Round) return P.Count == 0 ? double.MaxValue : Math.Abs((q - P[0]).Len - R);
        var l = Pts(); double d = l.Count == 1 ? (l[0] - q).Len : double.MaxValue; for (int i = 1; i < l.Count; i++) d = Math.Min(d, Geo.DistToSeg(q, l[i - 1], l[i]));
        return Ring && l.Count > 2 ? Math.Min(d, Geo.DistToSeg(q, l[^1], l[0])) : d;
    }

    // ================================================================= ndryshimet

    /// <summary>Vija te vendi i ri (zhvendosje, rrotullim ose pasqyrim): përmasat nuk ndryshojnë. Te pasqyra harqet kthehen nga ana tjetër.</summary>
    public void Map(Func<P2, P2> f, bool mirror = false) { for (int i = 0; i < P.Count; i++) P[i] = Rnd(f(P[i])); if (mirror && Bulge is { } b) for (int i = 0; i < b.Count; i++) b[i] = -b[i]; }

    /// <summary>Pikat e kapjes: "~lëviz" qendra, "~kulmi" pika i, "~harku" mesi i harkut i, "~rrezja" te rrethi.</summary>
    public List<(P2 At, string Kind, int Index)> Grips()
    {
        var g = new List<(P2, string, int)>();
        if (Round) { for (int i = 0; i < 4; i++) g.Add((P[0] + new P2(R, 0).Rot(i * Math.PI / 2), "~rrezja", i)); g.Add((P[0], "~lëviz", 0)); return g; }
        for (int i = 0; i < P.Count; i++) g.Add((P[i], "~kulmi", i));
        for (int i = 0; i < (Ring ? P.Count : P.Count - 1); i++) if (B(i) != 0) { P2 a = P[i], b = P[(i + 1) % P.Count]; g.Add(((a + b) / 2 - (b - a).Perp * (B(i) / 2), "~harku", i)); }
        g.Add((C, "~lëviz", 0)); return g;
    }

    public void SetGrip(string kind, int i, P2 to)
    {
        switch (kind)
        {
            case "~kulmi" when i < P.Count: P[i] = Rnd(to); if (Form == LineForm.Rect) Form = LineForm.Poly; break;      // drejtkëndëshi me një kulm të lëvizur është polilinjë
            case "~rrezja": R = Math.Max(10, Math.Round((to - P[0]).Len, 1)); break;
            case "~harku" when Bulge is { } b && i < b.Count: { double k = Contour.BulgeOf(P[i], P[(i + 1) % P.Count], to); if (Math.Abs(k) < 20) b[i] = Math.Abs(k) < 0.01 ? 0 : k; break; }
        }
    }

    static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");
    public string Name => Form switch { LineForm.Line => "Vijë", LineForm.Spline => "Spline", LineForm.Rect => "Drejtkëndësh", LineForm.Circle => "Rreth", _ => "Polilinjë" };
    /// <summary>"polilinjë 12.40 m · 8.20 m²", "rreth R 150 cm", "drejtkëndësh 60×40 cm".</summary>
    public string Text()
    {
        string n = Name.ToLowerInvariant(); if (Round) return $"{n} R {Cm(R)} cm";
        if (Form == LineForm.Rect && P.Count == 4) { double w = (P[1] - P[0]).Len, h = (P[2] - P[1]).Len; if (Math.Max(w, h) < 10000) return $"{n} {Cm(w)}×{Cm(h)} cm"; }
        return $"{n} {Num.F(Len / 1000, "0.00")} m" + (Ring ? $" · {Num.F(Area / 1e6, Area < 1e6 ? "0.000" : "0.00")} m²" : "");
    }

    /// <summary>Arsyeja pse vija nuk vlen (shumë e shkurtër, pa përmasa); "" kur vlen.</summary>
    [JsonIgnore] public string Error => Round ? R < 10 ? "rrethi ka nevojë për rreze" : "" : P.Count < 2 || Len < 20 ? "vija është shumë e shkurtër" : "";
}

/// <summary>Format e kolonës që vizatohen me përmasa.</summary>
public enum ColForm { Rect, Round, L, T, Plus, U, Oval, Hex, Oct }

/// <summary>
/// Seksioni i kolonës së re: format me përmasa (L, T, +, U, ovale, 6- dhe 8-këndësh) dhe çdo konturë e mbyllur e vizatuar në plan.
/// Kontura është në boshtet e kolonës, me origjinën në mes të kutisë së saj (pika 5 e kapjes).
/// </summary>
public static class ColShapes
{
    public static readonly (ColForm Form, string Name)[] All =
    {
        (ColForm.Rect, "drejtkëndëshe"), (ColForm.Round, "rrethore"), (ColForm.L, "L"), (ColForm.T, "T"), (ColForm.Plus, "+"), (ColForm.U, "U"), (ColForm.Oval, "ovale"), (ColForm.Hex, "6-këndësh"), (ColForm.Oct, "8-këndësh"),
    };
    public static string Name(ColForm f) => All.First(x => x.Form == f).Name;
    /// <summary>Forma ka krahë me trashësi t.</summary>
    public static bool Arms(ColForm f) => f is ColForm.L or ColForm.T or ColForm.Plus or ColForm.U;
    /// <summary>Forma e rregullt: një përmasë (mes faqeve).</summary>
    public static bool Regular(ColForm f) => f is ColForm.Hex or ColForm.Oct;

    /// <summary>Kontura e formës me kuti b × h dhe trashësi krahu t; null te drejtkëndëshi dhe rrethi, ose kur përmasat nuk japin formë.</summary>
    public static List<P2>? Of(ColForm f, double b, double h, double t, bool mirror = false)
    {
        List<P2> p;
        switch (f)
        {
            case ColForm.L when t < b - 1 && t < h - 1: p = new() { new(0, 0), new(b, 0), new(b, t), new(t, t), new(t, h), new(0, h) }; break;
            case ColForm.T when t < b - 1 && t < h - 1: { double a = (b - t) / 2; p = new() { new(a, 0), new(a + t, 0), new(a + t, h - t), new(b, h - t), new(b, h), new(0, h), new(0, h - t), new(a, h - t) }; break; }
            case ColForm.Plus when t < b - 1 && t < h - 1: { double a = (b - t) / 2, c = (h - t) / 2; p = new() { new(a, 0), new(a + t, 0), new(a + t, c), new(b, c), new(b, c + t), new(a + t, c + t), new(a + t, h), new(a, h), new(a, c + t), new(0, c + t), new(0, c), new(a, c) }; break; }
            case ColForm.U when 2 * t < b - 1 && t < h - 1: p = new() { new(0, 0), new(b, 0), new(b, h), new(b - t, h), new(b - t, t), new(t, t), new(t, h), new(0, h) }; break;
            case ColForm.Oval when Math.Max(b, h) > 1.1 * Math.Min(b, h):
            {
                bool x = b >= h; double s = Math.Min(b, h), r = s / 2, a = Math.Max(b, h) / 2 - r; p = new();
                for (int side = 1; side >= -1; side -= 2) for (int i = 0; i <= 12; i++) { var q = new P2(side * a, 0) + new P2(side * r, 0).Rot(-Math.PI / 2 + i * Math.PI / 12); p.Add(new P2(x ? q.X : -q.Y, x ? q.Y : q.X)); }
                return p.Select(q => new P2(Math.Round(q.X, 1), Math.Round(q.Y, 1))).ToList();
            }
            case ColForm.Hex or ColForm.Oct:
            {
                int n = f == ColForm.Hex ? 6 : 8; double r = b / 2 / Math.Cos(Math.PI / n);     // b = mes dy faqeve përballë
                return Enumerable.Range(0, n).Select(i => new P2(r, 0).Rot(-Math.PI / 2 - Math.PI / n + i * 2 * Math.PI / n)).Select(q => new P2(Math.Round(q.X, 1), Math.Round(q.Y, 1))).ToList();
            }
            default: return null;
        }
        p = p.Select(q => new P2(q.X - b / 2, q.Y - h / 2)).ToList();
        if (mirror) { p = p.Select(q => new P2(-q.X, q.Y)).ToList(); p.Reverse(); }
        return p;
    }

    /// <summary>
    /// Kolona nga një konturë e mbyllur e planit: qendra, këndi (sipas brinjës më të gjatë), kutia dhe forma. Drejtkëndëshi kthehet pa
    /// formë (B × H), rrethi me H = 0. Error = pse nuk bëhet kolonë.
    /// </summary>
    public static (P2 C, double Angle, double B, double H, List<P2>? Shape, string Error) FromPlan(IReadOnlyList<P2> poly)
    {
        var p = Geo.Clean(poly); (P2, double, double, double, List<P2>?, string) No(string why) => (default, 0, 0, 0, null, why);
        if (p.Count < 3 || Math.Abs(Geo.Area(p)) < 1e4) return No("kontura nuk ka sipërfaqe"); if (Geo.Area(p) < 0) p.Reverse();
        if (PlanEdit.SelfCuts(p)) return No("kontura pret vetveten");
        var sec = Section.FromOutline(p);
        if (sec.Kind == ShapeKind.Circle) return Size((sec.Center, 0, Math.Round(sec.D), 0, null, ""));
        int at = Enumerable.Range(0, p.Count).MaxBy(i => (p[(i + 1) % p.Count] - p[i]).Len); var u = p[(at + 1) % p.Count] - p[at];
        double a = Math.Atan2(u.Y, u.X); while (a > Math.PI / 4 + 1e-6) a -= Math.PI / 2; while (a <= -Math.PI / 4 - 1e-6) a += Math.PI / 2;
        if (Math.Abs(a) < 1e-4) a = 0;
        var l = p.Select(q => q.Rot(-a)).ToList(); var b = Geo.BoundsOf(l); var c = b.Center.Rot(a);
        var s = l.Select(q => new P2(Math.Round(q.X - b.Center.X, 1), Math.Round(q.Y - b.Center.Y, 1))).ToList();
        return Size((c, a * 180 / Math.PI, Math.Round(b.W, 1), Math.Round(b.H, 1), Section.FromOutline(s).Kind == ShapeKind.Rect ? null : s, ""));

        (P2, double, double, double, List<P2>?, string) Size((P2 C, double A, double B, double H, List<P2>? S, string E) x)
        {
            double min = x.S is { } o ? Section.FromOutline(o).MinThickness : x.H > 0 ? Math.Min(x.B, x.H) : x.B, max = Math.Max(x.B, x.H);
            return min < 149 ? No($"kolona del {Cm(min)} cm e trashë: të paktën 15 cm") : max > 6000 ? No($"kontura është {Cm(max)} cm e gjatë: shumë për një kolonë") : x;
        }
        static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");
    }

    /// <summary>Tipi i kolonës: "K 40x60", "K Ø50", "K L 60x60x30".</summary>
    public static string TypeOf(double b, double h, List<P2>? shape)
    {
        static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");
        if (h <= 0) return $"K Ø{Cm(b)}"; if (shape is null) return $"K {Cm(b)}x{Cm(h)}";
        var s = Section.FromOutline(shape); if (s.Regular) return $"K {s.Label}"; string n = s.Name.Length > 0 ? s.Name : "formë"; bool arm = s.Kind == ShapeKind.Ortho || s.Arms is not null;
        return $"K {n} {Cm(b)}x{Cm(h)}{(arm ? "x" + Cm(s.MinThickness) : "")}";
    }
}
