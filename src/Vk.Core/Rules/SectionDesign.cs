namespace Vk.Core.Rules;

/// <summary>Armimi i një prerjeje: diametri, pozicionet e shufrave (lokale) dhe stafat e mbyllura.</summary>
public sealed record SectionBars(int Dia, IReadOnlyList<P2> Pos, IReadOnlyList<Hoop> Hoops)
{
    public int Count => Pos.Count;
    public double As => Each is null ? Count * Urim.Area(Dia) : Each.Sum(d => Urim.Area(d));
    /// <summary>Ø e çdo shufre kur nuk janë njësoj (me dorë: qoshet Ø20, mesi Ø16); null = të gjitha <see cref="Dia"/>.</summary>
    public IReadOnlyList<int>? Each { get; init; }
    public int DiaOf(int k) => Each is null ? Dia : Each[k];
    public int MaxDia => Each is null ? Dia : Each.Max();
    public int MinDia => Each is null ? Dia : Each.Min();
    /// <summary>Prerja është bërë me dorë te "Armimi": shufrat vazhdojnë te shoqja më e afërt sipër.</summary>
    public bool Hand { get; init; }
    /// <summary>Shufrat me Ø-në e tyre.</summary>
    public IReadOnlyList<(P2 At, double Dia)> Bars => Pos.Select((p, k) => (p, (double)DiaOf(k))).ToList();
    /// <summary>"12Ø20" ose "4Ø20 + 8Ø16".</summary>
    public string Text => Each is null ? $"{Count}Ø{Dia}" : string.Join(" + ", Each.GroupBy(d => d).OrderByDescending(g => g.Key).Select(g => $"{g.Count()}Ø{g.Key}"));
    /// <summary>Drejtkëndësh: shufrat për faqe (nx × ny).</summary>
    public ColumnBars? Grid { get; init; }
    public override string ToString() => Grid?.ToString() ?? Text;
}

/// <summary>
/// Zgjedhja e hekurit dhe e stafave për çdo formë prerjeje (docs/KOLONAT_MODELET.md):
///  drejtkëndësh (nx × ny, stafa rreth çifteve), rreth (n ≥ 6, rreth i mbyllur me mbivendosje),
///  ovale (brinjët si drejtkëndësh + harqet), poligon (shufër në çdo qoshe), L/T/+ (krahë drejtkëndësh
///  me stafë të vetën, që kryqëzohen në nyje). Fiton zgjidhja me As më të vogël që plotëson
///  As ≥ max(As,nev, ρmin·Ac) dhe largësinë e shufrave ≤ 200/150 mm.
/// </summary>
public static class SectionDesign
{
    public static SectionBars Design(Section s, double asReq, double cover, Urim r, int? minDia = null)
    {
        if (s.Steel is not null) return Composite(s, asReq, cover, r, minDia);
        double asMin = Math.Max(asReq, r.RhoMinColumn * s.Area);
        if (s.Kind == ShapeKind.Rect)
            return FromGrid(s, ColumnDesign.ChooseBars(s.B, s.H, asReq, cover, r, minDia), cover, r);

        SectionBars? best = Best(r.ColumnDia, minDia, d => Layout(s, d, cover, r, asMin))
                            ?? Best(r.ColumnDiaExtra, minDia, d => Layout(s, d, cover, r, asMin));
        if (best is not null) return best;
        // asnjë nuk mjafton: sa më shumë hekur që hyn (kontrolli e raporton)
        var all = r.ColumnDia.Concat(r.ColumnDiaExtra).Where(d => minDia is not int m || d >= m).DefaultIfEmpty(r.ColumnDia.Max());
        return all.Select(d => Layout(s, d, cover, r, double.MaxValue, densest: true)).Where(x => x is not null)
                  .OrderByDescending(x => x!.As).FirstOrDefault()
               ?? Layout(s, r.ColumnDia.Min(), cover, r, 0)!;
    }

    /// <summary>Hekur me dorë: n shufra Ø d në formën e dhënë (sa më afër n); null kur seksioni i rrumbullakët nuk i nxë.</summary>
    public static SectionBars? WithCount(Section s, int d, int n, double cover, Urim r)
    {
        if (s.Steel is not null) return Composite(s, n * Urim.Area(d), cover, r, d, exact: true);
        if (s.Kind == ShapeKind.Rect)
        {
            var g = ManualSpec.ParseLong($"{n}Ø{d}", s.B, s.H) ?? new ColumnBars(d, 2, 2);
            return FromGrid(s, g, cover, r);
        }
        if (s.Kind == ShapeKind.Circle) return Circle(s, d, cover, r, 0, n) ?? Layout(s, d, cover, r, n * Urim.Area(d));
        return Layout(s, d, cover, r, n * Urim.Area(d), densest: false) ?? Layout(s, d, cover, r, 0);
    }

    static SectionBars? Best(IEnumerable<int> dias, int? minDia, Func<int, SectionBars?> make)
    {
        SectionBars? best = null;
        foreach (var d in dias)
        {
            if (minDia is int m && d < m) continue;
            var c = make(d);
            if (c is null) continue;
            if (best is null || c.As < best.As - 1e-6 || (Math.Abs(c.As - best.As) < 1e-6 && c.Count < best.Count)) best = c;
        }
        return best;
    }

    /// <summary>Paraqitja për një Ø: e para që arrin asMin (ose më e dendura kur densest).</summary>
    static SectionBars? Layout(Section s, int d, double cover, Urim r, double asMin, bool densest = false) => s.Kind switch
    {
        ShapeKind.Circle => Circle(s, d, cover, r, densest ? double.MaxValue : asMin),
        ShapeKind.Oval => Oval(s, d, cover, r, densest ? double.MaxValue : asMin),
        ShapeKind.Rect => FromGrid(s, ColumnDesign.ChooseBars(s.B, s.H, 0, cover, r, d), cover, r),
        _ => Edges(s, d, cover, r, densest ? double.MaxValue : asMin),
    };

    static double ClearMin(int d, Urim r) => Math.Max(d, r.MinClearSpacing);

    // =============================================================== drejtkëndësh

    public static SectionBars FromGrid(Section s, ColumnBars b, double cover, Urim r)
    {
        var c = s.Bounds.Center;
        double ax = s.B / 2 - cover - r.StirrupDia - b.Dia / 2.0, ay = s.H / 2 - cover - r.StirrupDia - b.Dia / 2.0;
        var pos = new List<P2>();
        for (int i = 0; i < b.Nx; i++) pos.Add(c + new P2(-ax + i * 2 * ax / (b.Nx - 1), -ay));
        for (int i = 0; i < b.Nx; i++) pos.Add(c + new P2(-ax + i * 2 * ax / (b.Nx - 1), ay));
        for (int j = 1; j < b.Ny - 1; j++) pos.Add(c + new P2(-ax, -ay + j * 2 * ay / (b.Ny - 1)));
        for (int j = 1; j < b.Ny - 1; j++) pos.Add(c + new P2(ax, -ay + j * 2 * ay / (b.Ny - 1)));
        var hoops = ColumnDesign.Hoops(s.B, s.H, b, cover, r).Select(h => h.Move(c)).ToList();
        return new SectionBars(b.Dia, pos, hoops) { Grid = b };
    }

    // =============================================================== rreth

    /// <summary>Mbivendosja e stafës rrethore: max(150; 25Øst) – praktikë, jo nen i EC (Union Bank: Ø12 → 30 cm).</summary>
    public static double CircleLap(int dst) => Num.Up(Math.Max(150, 25 * dst), 10);

    static SectionBars? Circle(Section s, int d, double cover, Urim r, double asMin, int? fixedN = null)
    {
        int dst = r.StirrupDia;
        double rb = s.D / 2 - cover - dst - d / 2.0;
        if (rb <= 2 * d) return null;
        double Clear(int k) => 2 * rb * Math.Sin(Math.PI / k) - d;
        // numër çift (simetri); shumëfish i 4 kur ka stafë katrore të brendshme (Ø ≥ 80 cm)
        int step = s.D >= 800 ? 4 : 2;
        int n = fixedN ?? Math.Max(6, (int)Math.Ceiling(2 * Math.PI * rb / r.MaxRestrained - 1e-9));
        if (fixedN is null) n = (n + step - 1) / step * step;
        if (Clear(n) < ClearMin(d, r)) return null;
        if (fixedN is null)
            while (n * Urim.Area(d) < asMin - 1e-6)
            {
                if (Clear(n + step) < ClearMin(d, r)) { if (asMin < double.MaxValue) return null; break; }
                n += step;
            }
        double t0 = n % 4 == 0 ? Math.PI / n : Math.PI / 2;     // simetrike ndaj të dy akseve
        var pos = Enumerable.Range(0, n).Select(k => s.Center + new P2(Math.Cos(t0 + 2 * Math.PI * k / n), Math.Sin(t0 + 2 * Math.PI * k / n)) * rb).ToList();
        return new SectionBars(d, pos, CircleHoops(s, pos, cover, r));
    }

    static List<Hoop> CircleHoops(Section s, IReadOnlyList<P2> pos, double cover, Urim r)
    {
        int dst = r.StirrupDia;
        double r0 = s.D / 2 - cover - dst / 2.0;
        var res = new List<Hoop> { new Hoop("rreth", Geo.CirclePts(s.Center, r0, 72), CircleLap(dst), r0) { Arcs = new[] { (s.Center, r0) } } };
        // Ø ≥ 80 cm: stafë katrore e brendshme nëpër katër shufra rreth 45° (si Union Bank Ø90)
        if (s.D >= 800 && pos.Count >= 8)
        {
            var corners = new List<P2>();
            foreach (var ang in new[] { 45.0, 135, 225, 315 })
            {
                var dir = new P2(Math.Cos(ang * Math.PI / 180), Math.Sin(ang * Math.PI / 180));
                var bar = pos.OrderByDescending(p => (p - s.Center).Unit.Dot(dir)).First();
                var c = s.Center + (bar - s.Center).Unit * r0;
                if (corners.All(q => (q - c).Len > 1)) corners.Add(c);
            }
            if (corners.Count == 4) res.Add(new Hoop("katror", corners));
        }
        return res;
    }

    // =============================================================== ovale (pistë)

    static SectionBars? Oval(Section s, int d, double cover, Urim r, double asMin)
    {
        int dst = r.StirrupDia;
        var bx = s.Bounds; bool alongX = bx.W >= bx.H;
        double sh = Math.Min(bx.W, bx.H), lg = Math.Max(bx.W, bx.H), R = sh / 2, a = lg / 2 - R;
        if (a < 25) return Circle(Section.Circle(sh, bx.Center), d, cover, r, asMin);
        P2 M(double x, double y) => bx.Center + (alongX ? new P2(x, y) : new P2(y, x));
        double rb = R - cover - dst - d / 2.0, cm = ClearMin(d, r), smax = r.MaxRestrained;
        if (rb <= d) return null;
        int ns = Math.Max(2, (int)Math.Ceiling(2 * a / smax - 1e-9) + 1);
        int m = Math.Max(1, (int)Math.Ceiling(Math.PI * rb / smax - 1e-9) - 1);
        bool StraightOk(int k) => 2 * a / (k - 1) - d >= cm;
        bool ArcOk(int k) => 2 * rb * Math.Sin(Math.PI / (2 * (k + 1))) - d >= cm;
        if (!StraightOk(ns) || !ArcOk(m)) return null;
        while ((2 * ns + 2 * m) * Urim.Area(d) < asMin - 1e-6)
        {
            if (StraightOk(ns + 1) && (2 * a / ns >= Math.PI * rb / (m + 1) || !ArcOk(m + 1))) ns++;
            else if (ArcOk(m + 1)) m++;
            else { if (asMin < double.MaxValue) return null; break; }
        }
        var pos = new List<P2>();
        for (int i = 0; i < ns; i++) pos.Add(M(-a + i * 2 * a / (ns - 1), -rb));
        for (int i = 0; i < ns; i++) pos.Add(M(-a + i * 2 * a / (ns - 1), rb));
        for (int j = 0; j < m; j++)
        {
            double t = -Math.PI / 2 + Math.PI * (j + 1) / (m + 1);
            pos.Add(M(a + rb * Math.Cos(t), rb * Math.Sin(t)));
            pos.Add(M(-a - rb * Math.Cos(t), rb * Math.Sin(t)));
        }
        // stafat: ovalja e jashtme + drejtkëndëshi i pjesës së drejtë + çiftet e brinjëve
        double r0 = R - cover - dst / 2.0, w = d / 2.0 + dst / 2.0;
        var outer = new List<P2>();
        for (int k = 0; k <= 18; k++) { double t = -Math.PI / 2 + Math.PI * k / 18; outer.Add(M(a + r0 * Math.Cos(t), r0 * Math.Sin(t))); }
        for (int k = 0; k <= 18; k++) { double t = Math.PI / 2 + Math.PI * k / 18; outer.Add(M(-a + r0 * Math.Cos(t), r0 * Math.Sin(t))); }
        var hoops = new List<Hoop>
        {
            new("ovale", outer) { Arcs = new[] { (M(a, 0), r0), (M(-a, 0), r0) } },
            new("brendshme", new[] { M(-a - w, -r0), M(a + w, -r0), M(a + w, r0), M(-a - w, r0) }),
        };
        foreach (var (i, j) in ColumnDesign.Pairs(ns))
        {
            double x0 = -a + i * 2 * a / (ns - 1) - w, x1 = -a + j * 2 * a / (ns - 1) + w;
            hoops.Add(new("brendshme", new[] { M(x0, -r0), M(x1, -r0), M(x1, r0), M(x0, r0) }));
        }
        return new SectionBars(d, pos, hoops);
    }

    // =============================================================== poligon dhe L/T/+ (brinjët e konturës)

    /// <summary>
    /// Shufrat sipas brinjëve: në çdo kulm të konturës së zvogëluar (qoshet, edhe ato të brendshme), te qoshet e stafave
    /// të krahëve, dhe të ndërmjetme që largësia të jetë ≤ smax (≥ 1 në faqet ≥ 200 mm). Kur As nuk mjafton,
    /// dendësohen (smax zvogëlohet) deri sa të mos hyjnë më.
    /// </summary>
    static SectionBars? Edges(Section s, int d, double cover, Urim r, double asMin)
    {
        int dst = r.StirrupDia;
        double a = cover + dst + d / 2.0, ah = cover + dst / 2.0, cm = ClearMin(d, r);
        var inner = s.Inset(a);
        if (Math.Abs(Geo.Area(inner)) < 1 || Geo.Area(inner) < 0) return null;
        var legs = s.Kind == ShapeKind.Ortho ? s.Legs() : new List<Box>();
        SectionBars? last = null;
        for (double f = 1.0; f >= 0.3 - 1e-9; f -= 0.1)
        {
            double smax = r.MaxRestrained * f;
            var all = s.Hollow ? HollowGrid(s, inner, a, smax)
                    : s.Kind == ShapeKind.Ortho ? OrthoGrid(legs, inner, a, smax, cm, d, r)
                    : s.Arms is { } arms ? SkewGrid(s, arms, inner, a, smax, cm, d, r) : PolyGrid(inner, smax);
            var pos = Merge(all, d + cm - 1);
            if (MinClear(pos, d) < cm - 1) break;
            var hoops = s.Hollow ? HollowHoops(s, pos, d, cover, r)
                      : s.Kind == ShapeKind.Ortho ? OrthoHoops(s, legs, pos, d, cover, r)
                      : s.Arms is not null ? SkewHoops(s, pos, d, cover, r) : PolyHoops(s, pos, d, cover, r);
            last = new SectionBars(d, pos, hoops);
            if (last.As >= asMin - 1e-6) return last;
        }
        return asMin < double.MaxValue ? null : last;
    }

    /// <summary>
    /// L/T/+: për çdo krah dhe çdo drejtim, koordinatat (skajet e krahut + vijat e krahëve të tjerë + të ndërmjetme ≤ smax)
    /// vendosen në të dy faqet e krahut, që shufrat të dalin përballë (stafat rreth çifteve). Mbahen vetëm pikat mbi konturë.
    /// </summary>
    static List<P2> OrthoGrid(List<Box> legs, List<P2> inner, double a, double smax, double cm, int d, Urim r)
    {
        var all = new List<P2>(inner);   // kulmet, përfshi qoshet e brendshme
        foreach (var leg in legs)
            foreach (bool alongX in new[] { true, false })
            {
                double c0 = (alongX ? leg.MinX : leg.MinY) + a, c1 = (alongX ? leg.MaxX : leg.MaxY) - a;
                double lo = (alongX ? leg.MinY : leg.MinX) + a, hi = (alongX ? leg.MaxY : leg.MaxX) - a;
                double face = alongX ? leg.W : leg.H;
                var anchors = new List<double> { c0, c1 };
                foreach (var o in legs)
                    foreach (var v in alongX ? new[] { o.MinX + a, o.MaxX - a } : new[] { o.MinY + a, o.MaxY - a })
                        if (v > c0 + 1 && v < c1 - 1 && anchors.All(x => Math.Abs(x - v) > 1)) anchors.Add(v);
                anchors.Sort();
                var coords = new List<double>(anchors);
                for (int k = 1; k < anchors.Count; k++)
                {
                    double gap = anchors[k] - anchors[k - 1];
                    int extra = (int)Math.Ceiling(gap / smax - 1e-9) - 1;
                    // EC8 5.4.3.2.2(2): një shufër e ndërmjetme në çdo faqe (kur ka vend)
                    if (anchors.Count == 2 && extra == 0 && face >= 200 && r.MinBarsPerFace >= 3 && gap / 2 - d >= cm) extra = 1;
                    for (int q = 1; q <= extra; q++) coords.Add(anchors[k - 1] + gap * q / (extra + 1));
                }
                foreach (var x in coords)
                    foreach (var y in new[] { lo, hi })
                    {
                        var p = alongX ? new P2(x, y) : new P2(y, x);
                        if (Geo.DistToPoly(inner, p) < 1) all.Add(p);
                    }
            }
        return all;
    }

    // =============================================================== L me kënd të çfarëdoshëm

    /// <summary>
    /// L e pjerrët (60°, 120°, 135°…), si L-ja ortogonale por në koordinatat e çdo krahu:
    ///  - shufër në 6 kulmet (edhe qoshja e brendshme) dhe te kulmet R të stafave të krahëve;
    ///  - faqja e skajit të krahut: shufër në mes (EC8 5.4.3.2.2(2)P), me shoqen përballë te nyja;
    ///  - përgjatë krahut shufrat dalin në çifte përballë (faqja e jashtme – e brendshme), që stafat lidhëse
    ///    të jenë pingul me krahun; largësia ≤ smax.
    /// </summary>
    static List<P2> SkewGrid(Section s, IReadOnlyList<Arm> arms, List<P2> inner, double a, double smax, double cm, int d, Urim r)
    {
        var all = new List<P2>(inner);
        double near = d + cm - 1;
        bool OnPerim(P2 p) => Geo.DistToPoly(inner, p) < 1;
        void Add(P2 p) { if (OnPerim(p) && all.All(x => (x - p).Len > near)) all.Add(p); }
        for (int i = 0; i < 2; i++)
        {
            var A = arms[i]; var B = arms[1 - i];
            Add(A.Cross(A.T - a, B, a));                                   // kulmi R i stafës së krahut
        }
        // faqja e skajit: shufrat e mesit + shoqet te nyja (mbi faqen e jashtme të krahut tjetër)
        for (int i = 0; i < 2; i++)
        {
            var A = arms[i]; var B = arms[1 - i];
            double lo = a, hi = A.T - a, gap = hi - lo, e = A.Len - a;
            int extra = (int)Math.Ceiling(gap / smax - 1e-9) - 1;
            if (extra == 0 && A.T >= 200 && r.MinBarsPerFace >= 3 && gap / 2 - d >= cm) extra = 1;
            for (int k = 1; k <= extra; k++)
            {
                double q = lo + gap * k / (extra + 1);
                Add(A.At(e, q));
                Add(A.Cross(q, B, a));
            }
        }
        // përgjatë çdo krahu: çifte përballë + të ndërmjetme
        for (int i = 0; i < 2; i++)
        {
            var A = arms[i]; var B = arms[1 - i];
            double qo = a, qi = A.T - a, e = A.Len - a;
            double sO = A.S(A.Cross(qo, B, a)), sI = A.S(A.Cross(qi, B, B.T - a));
            bool OnO(double x) => x >= sO - 1 && x <= e + 1;
            bool OnI(double x) => x >= sI - 1 && x <= e + 1;
            List<double> Line(double q, Func<double, bool> on) =>
                all.Where(p => Math.Abs(A.Q(p) - q) < 1.5 && on(A.S(p))).Select(A.S).OrderBy(x => x).ToList();
            void Put(double x)
            {
                if (OnO(x)) Add(A.At(x, qo));
                if (OnI(x)) Add(A.At(x, qi));
            }
            // 1. boshllëqet e dy faqeve bashkë: shufra të reja në të dy faqet (çifte përballë)
            var u = Line(qo, OnO).Concat(Line(qi, OnI)).OrderBy(x => x).ToList();
            for (int k = 1; k < u.Count; k++)
            {
                double g = u[k] - u[k - 1];
                int n = (int)Math.Ceiling(g / smax - 1e-9) - 1;
                for (int j = 1; j <= n; j++) Put(u[k - 1] + g * j / (n + 1));
            }
            // 2. boshllëqet e secilës faqe: shufra përballë një shufre të faqes tjetër (sa më larg brenda smax),
            //    që të dalë çift për stafën lidhëse; përndryshe të ndara njëlloj
            foreach (var (q, on, qm, onM) in new[] { (qo, (Func<double, bool>)OnO, qi, (Func<double, bool>)OnI), (qi, OnI, qo, OnO) })
                for (int guard = 0; guard < 20; guard++)
                {
                    var l = Line(q, on);
                    int k = Enumerable.Range(1, Math.Max(0, l.Count - 1)).FirstOrDefault(j => l[j] - l[j - 1] > smax + 1e-6);
                    if (k == 0) break;
                    double x0 = l[k - 1], x1 = l[k];
                    var cand = Line(qm, onM).Where(c => on(c) && c > x0 + near && c < x1 - near && c <= x0 + smax).ToList();
                    if (cand.Count > 0) { Add(A.At(cand.Max(), q)); continue; }
                    int n = (int)Math.Ceiling((x1 - x0) / smax - 1e-9) - 1;
                    for (int j = 1; j <= n; j++) Add(A.At(x0 + (x1 - x0) * j / (n + 1), q));
                    break;
                }
        }
        return all;
    }

    /// <summary>
    /// Stafat e L-së së pjerrët: një stafë e mbyllur për çdo krah (trapez me kënde α dhe 180° − α te nyja,
    /// 90° në skaj) që mbivendosen në nyje; stafë C e gjatë për shufrën e mesit të skajit; stafa lidhëse
    /// pingul me krahun rreth çifteve të shufrave të lira; në fund stafë C për çdo shufër që mbetet e lirë.
    /// </summary>
    static List<Hoop> SkewHoops(Section s, IReadOnlyList<P2> pos, int d, double cover, Urim r)
    {
        int dst = r.StirrupDia;
        double a = cover + dst + d / 2.0, ah = cover + dst / 2.0, w = d / 2.0 + dst / 2.0;
        var arms = s.Arms!;
        var hoops = s.ArmQuads().Select(q => new Hoop("krah", Geo.Offset(q, ah))).ToList();
        bool Held(P2 p) => Restraint.IsHeld(p, d, hoops, dst);
        P2? Bar(P2 p) => pos.Where(b => (b - p).Len < 3).Select(b => (P2?)b).FirstOrDefault();
        // lidhëse e gjatë: shufra e mesit të skajit ↔ shoqja te nyja
        for (int i = 0; i < 2; i++)
        {
            var A = arms[i]; var B = arms[1 - i];
            double e = A.Len - a;
            foreach (var m in pos.Where(p => Math.Abs(A.S(p) - e) < 1.5 && A.Q(p) > a + 2 && A.Q(p) < A.T - a - 2).ToList())
            {
                if (Held(m)) continue;
                if (Bar(A.Cross(A.Q(m), B, a)) is not { } j) continue;
                hoops.Add(Link(j, m, w));
            }
        }
        // lidhëse tërthore në çdo krah: çiftet përballë ku të paktën njëra shufër është e lirë
        for (int i = 0; i < 2; i++)
        {
            var A = arms[i];
            double qo = a, qi = A.T - a;
            var pairs = pos.Where(p => Math.Abs(A.Q(p) - qo) < 1.5 && A.S(p) > -1 && A.S(p) < A.Len)
                           .Select(p => (O: p, I: Bar(A.At(A.S(p), qi))))
                           .Where(x => x.I is not null && (!Held(x.O) || !Held(x.I!.Value)))
                           .Select(x => (S: A.S(x.O), x.O, I: x.I!.Value)).OrderByDescending(x => x.S).ToList();   // nga skaji drejt nyjës
            for (int k = 0; k < pairs.Count; k += 2)
            {
                if (k + 1 >= pairs.Count) { hoops.Add(Link(pairs[k].O, pairs[k].I, w)); break; }
                var (p0, p1) = (pairs[k + 1], pairs[k]);
                double s0 = p0.S - w, s1 = p1.S + w;
                hoops.Add(new Hoop("brendshme", new[] { A.At(s0, qo - w), A.At(s1, qo - w), A.At(s1, qi + w), A.At(s0, qi + w) }));
            }
        }
        var free = pos.Where(p => !Held(p)).ToList();
        hoops.AddRange(TieHoops(s.Center, free, w));
        return hoops;
    }

    /// <summary>Lidhësja e dy shufrave: stafë e hapur C (një krah, grepa 135° në të dy skajet).</summary>
    static Hoop Link(P2 a, P2 b, double w) => Hoop.Tie(a, b, w);

    // =============================================================== kolona e zbrazët

    /// <summary>
    /// Kolona e zbrazët: dy unaza shufrash — vija e jashtme (në a nga faqet) dhe vija rreth çdo vrime (në a nga vrima).
    /// Në çdo brinjë: kulmet + projeksionet e kulmeve/shufrave të unazës tjetër që i qëndrojnë përballë (që shufrat
    /// të dalin çifte përmes murit, për lidhëset) + të ndërmjetme me hap ≤ smax.
    /// </summary>
    static List<P2> HollowGrid(Section s, List<P2> outer, double a, double smax)
    {
        var holes = s.HoleOffset(a);
        var outerPts = Ring(outer, holes.SelectMany(h => h).ToList(), smax);
        var res = new List<P2>(outerPts);
        foreach (var h in holes) res.AddRange(Ring(h, outerPts, smax));
        return res;
    }

    /// <summary>Shufrat e një unaze: kulmet, projeksionet e pikave përballë (në brinjën më të afërt) dhe të ndërmjetmet ≤ smax.</summary>
    static List<P2> Ring(List<P2> line, List<P2> others, double smax)
    {
        var res = new List<P2>();
        int n = line.Count;
        for (int i = 0; i < n; i++)
        {
            var p0 = line[i]; var p1 = line[(i + 1) % n]; var e = p1 - p0; double L = e.Len;
            if (L < 1) continue;
            var u = e.Unit;
            var ts = new List<double> { 0, L };
            foreach (var q in others)
            {
                double dmin = Enumerable.Range(0, n).Min(j => Geo.DistToSeg(q, line[j], line[(j + 1) % n]));
                double t = (q - p0).Dot(u);
                if (t <= 1 || t >= L - 1) continue;
                if (Math.Abs(Geo.DistToSeg(q, p0, p1) - dmin) > 1) continue;
                if (ts.All(x => Math.Abs(x - t) > 1)) ts.Add(t);
            }
            ts.Sort();
            var all = new List<double>(ts);
            for (int k = 1; k < ts.Count; k++)
            {
                double gap = ts[k] - ts[k - 1];
                int extra = (int)Math.Ceiling(gap / smax - 1e-9) - 1;
                for (int q = 1; q <= extra; q++) all.Add(ts[k - 1] + gap * q / (extra + 1));
            }
            foreach (var t in all.Where(t => t < L - 1)) res.Add(p0 + u * t);
        }
        return res;
    }

    /// <summary>A është shufra në unazën rreth vrimës (më afër vrimës se faqes së jashtme).</summary>
    public static bool InnerRing(Section s, P2 p) => s.Holes.Any(h => Geo.DistToPoly(h, p) < Geo.DistToPoly(s.Outline, p));

    /// <summary>
    /// Stafat e kolonës së zbrazët: stafa e jashtme, stafa rreth çdo vrime dhe stafa C përmes murit
    /// për çdo shufër që s'mbahet (me shoqen përballë në unazën tjetër).
    /// </summary>
    static List<Hoop> HollowHoops(Section s, IReadOnlyList<P2> pos, int d, double cover, Urim r)
    {
        int dst = r.StirrupDia;
        double ah = cover + dst / 2.0, w = d / 2.0 + dst / 2.0;
        var hoops = new List<Hoop> { new("jashtme", s.Inset(ah)) };
        hoops.AddRange(s.HoleOffset(ah).Select(h => new Hoop("vrima", h)));
        var linked = new HashSet<int>();
        for (int i = 0; i < pos.Count; i++)
        {
            if (linked.Contains(i) || Restraint.IsHeld(pos[i], d, hoops, dst)) continue;
            bool inner = InnerRing(s, pos[i]);
            int best = -1; double bd = double.MaxValue;
            for (int j = 0; j < pos.Count; j++)
            {
                if (j == i || InnerRing(s, pos[j]) == inner) continue;
                double dd = (pos[j] - pos[i]).Len;
                if (dd < bd) { bd = dd; best = j; }
            }
            if (best < 0) continue;
            hoops.Add(Link(pos[i], pos[best], w));
            linked.Add(i); linked.Add(best);
        }
        return hoops;
    }

    // =============================================================== çelik–beton

    /// <summary>
    /// Kolona çelik–beton (EN 1994-1-1 6.7.5): shufra në qoshe + 1–2 të ndërmjetme në çdo faqe, secila ≤ 150 mm nga
    /// shufra e qoshes (EC2 9.5.3(6): s'duan lidhëse, që s'mund të kalojnë nëpër profil); vetëm stafa e jashtme.
    /// As ≥ max(As,nev, 0.3%·Ac). Fiton zgjidhja me As më të vogël.
    /// </summary>
    static SectionBars Composite(Section s, double asReq, double cover, Urim r, int? minDia, bool exact = false)
    {
        var st = s.Steel!;
        double asMin = Math.Max(asReq, 0.003 * (s.Area - st.Area));
        var b = s.Bounds; var c = b.Center;
        int dst = r.StirrupDia;
        double ex = b.W / 2 - cover - dst / 2.0, ey = b.H / 2 - cover - dst / 2.0;
        var hoop = new Hoop("jashtme", new[] { c + new P2(-ex, -ey), c + new P2(ex, -ey), c + new P2(ex, ey), c + new P2(-ex, ey) });
        SectionBars? best = null, densest = null;
        var dias = exact && minDia is int md ? new[] { md } : r.ColumnDia.Concat(r.ColumnDiaExtra).Where(d => minDia is not int m || d >= m).ToArray();
        foreach (var d in dias)
        {
            double ax = b.W / 2 - cover - dst - d / 2.0, ay = b.H / 2 - cover - dst - d / 2.0, cm = ClearMin(d, r);
            List<double> Face(double half)
            {
                // ≤ 150 mm nga qoshja: një në mes kur gjysma ≤ 150, përndryshe dy pranë qosheve
                var v = new List<double> { -half, half };
                if (half <= 150) { if (half - d >= cm) v.Add(0); }
                else
                {
                    double t = Math.Min(150, half - (d + cm) / 2);
                    if (t >= d + cm) { v.Add(-half + t); v.Add(half - t); }
                }
                return v.OrderBy(x => x).ToList();
            }
            var xs = Face(ax); var ys = Face(ay);
            var pos = new List<P2>();
            foreach (var x in xs) { pos.Add(c + new P2(x, -ay)); pos.Add(c + new P2(x, ay)); }
            foreach (var y in ys.Skip(1).SkipLast(1)) { pos.Add(c + new P2(-ax, y)); pos.Add(c + new P2(ax, y)); }
            var sb = new SectionBars(d, pos, new[] { hoop });
            if (densest is null || sb.As > densest.As) densest = sb;
            if (sb.As < asMin - 1e-6) continue;
            if (best is null || sb.As < best.As - 1e-6) best = sb;
        }
        return best ?? densest!;
    }

    /// <summary>Poligon: shufër në çdo kulm + të ndërmjetme kur brinja &gt; smax.</summary>
    static List<P2> PolyGrid(List<P2> inner, double smax)
    {
        var all = new List<P2>(inner);
        for (int i = 0; i < inner.Count; i++)
        {
            var p0 = inner[i]; var p1 = inner[(i + 1) % inner.Count]; var e = p1 - p0;
            int extra = (int)Math.Ceiling(e.Len / smax - 1e-9) - 1;
            for (int q = 1; q <= extra; q++) all.Add(p0 + e * (q / (double)(extra + 1)));
        }
        return all;
    }

    /// <summary>
    /// Stafat e poligonit: stafa poligonale + stafa lidhëse nëpër katër shufra të ndërmjetme (çifte të kundërta),
    /// që çdo shufër të jetë në qoshe stafe.
    /// </summary>
    static List<Hoop> PolyHoops(Section s, IReadOnlyList<P2> pos, int d, double cover, Urim r)
    {
        int dst = r.StirrupDia;
        var hoops = new List<Hoop> { new("poligon", s.Inset(cover + dst / 2.0)) };
        var free = pos.Where(p => !Restraint.IsHeld(p, d, hoops, dst)).ToList();
        hoops.AddRange(TieHoops(s.Center, free, d / 2.0 + dst / 2.0));
        return hoops;
    }

    /// <summary>Stafa lidhëse (katërkëndësha) nëpër çifte shufrash diametralisht të kundërta.</summary>
    static IEnumerable<Hoop> TieHoops(P2 c, List<P2> free, double w)
    {
        var u = free.OrderBy(p => Math.Atan2(p.Y - c.Y, p.X - c.X)).ToList();
        int n = u.Count;
        if (n < 2) yield break;
        var pairs = new List<(P2 A, P2 B)>();
        for (int i = 0; i < n / 2; i++) pairs.Add((u[i], u[i + n / 2]));
        if (pairs.Count == 1) { yield return Hoop.Tie(pairs[0].A, pairs[0].B, w); yield break; }
        if (pairs.Count % 2 == 0)
        {
            // çifte me kënd 90° ndërmjet tyre → stafa katrore (p.sh. tetëkëndëshi: dy katrorë të rrotulluar 45°)
            int h = pairs.Count / 2;
            for (int k = 0; k < h; k++) yield return Quad(c, w, pairs[k].A, pairs[k + h].A, pairs[k].B, pairs[k + h].B);
            yield break;
        }
        for (int k = 0; k < pairs.Count; k += 2)
        {
            var p1 = pairs[k]; var p2 = k + 1 < pairs.Count ? pairs[k + 1] : pairs[k - 1];
            yield return Quad(c, w, p1.A, p2.A, p1.B, p2.B);
        }
    }

    static Hoop Quad(P2 c, double w, P2 a, P2 b, P2 e, P2 f)
    {
        var pts = new[] { a, b, e, f }.OrderBy(p => Math.Atan2(p.Y - c.Y, p.X - c.X)).ToList();
        return new Hoop("katrore", pts.Select(p => p + (p - c).Unit * w).ToList());
    }

    static List<P2> Merge(List<P2> pts, double tol)
    {
        var res = new List<P2>();
        foreach (var p in pts) if (res.All(q => (q - p).Len > tol)) res.Add(p);
        return res;
    }

    static double MinClear(IReadOnlyList<P2> pos, int d)
    {
        double m = double.MaxValue;
        for (int i = 0; i < pos.Count; i++)
            for (int j = i + 1; j < pos.Count; j++) m = Math.Min(m, (pos[i] - pos[j]).Len - d);
        return m;
    }

    /// <summary>
    /// Stafat e L/T/+: një stafë e mbyllur për çdo krah (kryqëzohen në nyje) + stafa rreth çifteve të shufrave
    /// të ndërmjetme të çdo krahu, si te drejtkëndëshi.
    /// </summary>
    static List<Hoop> OrthoHoops(Section s, List<Box> legs, IReadOnlyList<P2> pos, int d, double cover, Urim r)
    {
        int dst = r.StirrupDia;
        double a = cover + dst + d / 2.0, ah = cover + dst / 2.0, w = d / 2.0 + dst / 2.0;
        var hoops = legs.Select(l => new Hoop("krah", new[] { new P2(l.MinX + ah, l.MinY + ah), new P2(l.MaxX - ah, l.MinY + ah), new P2(l.MaxX - ah, l.MaxY - ah), new P2(l.MinX + ah, l.MaxY - ah) })).ToList();
        foreach (var l in legs)
        {
            // dy drejtimet: çiftet përgjatë krahut (stafa tërthore) dhe përgjatë faqeve të shkurtra (stafa gjatësore)
            foreach (bool alongX in new[] { true, false })
            {
                double lo = alongX ? l.MinY + a : l.MinX + a, hi = alongX ? l.MaxY - a : l.MaxX - a;
                double c0 = alongX ? l.MinX + a : l.MinY + a, c1 = alongX ? l.MaxX - a : l.MaxY - a;
                double Along(P2 p) => alongX ? p.X : p.Y;
                double Across(P2 p) => alongX ? p.Y : p.X;
                var onLo = pos.Where(p => Math.Abs(Across(p) - lo) < 2 && Along(p) >= c0 - 2 && Along(p) <= c1 + 2).Select(Along).ToList();
                var onHi = pos.Where(p => Math.Abs(Across(p) - hi) < 2 && Along(p) >= c0 - 2 && Along(p) <= c1 + 2).Select(Along).ToList();
                var common = onLo.Where(x => onHi.Any(y => Math.Abs(x - y) < 3)).OrderBy(x => x).ToList();
                if (common.Count < 3) continue;
                foreach (var (i, j) in ColumnDesign.Pairs(common.Count))
                {
                    var quad = new[] { common[i], common[j] }.SelectMany(x => new[] { P(x, lo), P(x, hi) }).ToList();
                    if (quad.All(q => Restraint.IsHeld(q, d, hoops, dst))) continue;
                    double x0 = common[i] - w, x1 = common[j] + w, y0 = lo - w, y1 = hi + w;
                    hoops.Add(new Hoop("brendshme", new[] { P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1) }));
                }
                P2 P(double along, double across) => alongX ? new P2(along, across) : new P2(across, along);
            }
        }
        return hoops;
    }

    /// <summary>
    /// ωwd = (Σ gjatësi stafash · Asw) / (Abërthamës · s) · fyd/fcd (EC8 5.4.3.2.2(8)); bërthama deri te vija qendrore e stafës.
    /// Për rrethin del 4·Asp/(D0·s)·fyd/fcd.
    /// </summary>
    public static double OmegaWd(Section s, IEnumerable<Hoop> hoops, int dst, double spacing, double cover, Urim r)
    {
        double core = s.CoreArea(cover + dst / 2.0);
        if (s.Kind == ShapeKind.Circle) { double d0 = s.D - 2 * cover - dst; core = Math.PI * d0 * d0 / 4; }
        double vol = hoops.Sum(h => h.Confining) * Urim.Area(dst);
        return vol / (core * Math.Max(spacing, 1)) * r.Fyd / r.Fcd;
    }
}

public static class Confinement
{
    /// <summary>
    /// Faktori i efektivitetit të ngujimit α = αn·αs (EC8 5.4.3.2.2(8)):
    ///  drejtkëndësh: αn = 1 − Σbi²/(6·b0·h0), αs = (1 − s/2b0)(1 − s/2h0);
    ///  rreth: αn = 1, αs = (1 − s/2D0)²; spirale: αs = 1 − s/2D0;
    ///  forma të tjera (L/T/+, poligon, ovale): αn = 1 − Σbi²/(6·A0) dhe αs me trashësinë më të vogël të bërthamës (në anën e sigurt).
    /// bi = largësitë ndërmjet shufrave të njëpasnjëshme të mbajtura (sipas perimetrit).
    /// </summary>
    public static (double An, double As) Alpha(Section s, IReadOnlyList<P2> restrained, double sp, double cover, int dst, bool spiral = false)
    {
        double c = cover + dst / 2.0;
        if (s.Kind == ShapeKind.Circle)
        {
            double d0 = s.D - 2 * c;
            return (1, spiral ? 1 - sp / (2 * d0) : Math.Pow(1 - sp / (2 * d0), 2));
        }
        double a0 = s.CoreArea(c);
        double sum = 0;
        // kolona e zbrazët: largësitë bi brenda çdo unaze (e jashtme / rreth vrimës)
        var rings = s.Hollow
            ? new[] { restrained.Where(p => !SectionDesign.InnerRing(s, p)).OrderBy(s.PerimeterParam).ToList() }
                .Concat(s.Holes.Select(h => restrained.Where(p => SectionDesign.InnerRing(s, p) && Geo.DistToPoly(h, p) <= s.Holes.Min(o => Geo.DistToPoly(o, p)) + 1)
                                                      .OrderBy(p => Geo.PerimeterParam(h, p)).ToList())).ToList()
            : new List<List<P2>> { restrained.ToList() };
        foreach (var ring in rings)
            for (int k = 0; k < ring.Count && ring.Count > 1; k++)
            {
                double bi = (ring[(k + 1) % ring.Count] - ring[k]).Len;
                sum += bi * bi;
            }
        double an = Math.Max(0, 1 - sum / (6 * a0));
        double b0, h0;
        if (s.IsRect) { b0 = s.B - 2 * c; h0 = s.H - 2 * c; }
        else { b0 = h0 = s.MinThickness - 2 * c; }
        double asf = Math.Max(0, (1 - sp / (2 * b0)) * (1 - sp / (2 * h0)));
        return (an, asf);
    }

    /// <summary>Shufrat e mbajtura nga stafat, sipas perimetrit (për bi te αn).</summary>
    public static List<P2> Restrained(Section s, IEnumerable<(P2 At, double Dia)> bars, IReadOnlyList<Hoop> hoops, int dst) =>
        bars.Where(b => Restraint.IsHeld(b.At, b.Dia, hoops, dst)).Select(b => b.At).OrderBy(s.PerimeterParam).ToList();

    /// <summary>νd = NEd / (Ac·fcd).</summary>
    public static double Nu(double nEdKn, double ac, Urim r) => nEdKn * 1000 / (ac * r.Fcd);

    /// <summary>
    /// Ana e djathtë e EC8 (8): 30·μφ·νd·εsy,d·bc/b0 − 0.035. bc/b0 me përmasën më të vogël (rreth: D/D0).
    /// </summary>
    public static double Need(Section s, double nud, double cover, int dst, Urim r)
    {
        double bc = s.Kind == ShapeKind.Circle ? s.D : s.MinThickness;
        double b0 = bc - 2 * cover - dst;
        return Eurocode.ConfinementNeed(r.MuPhi, nud, Eurocode.EpsSyd(r.Fyk), bc, b0);
    }
}

/// <summary>Cilat shufra mbahen nga stafat (EC8 5.4.3.2.2(11), EC2 9.5.3(6)).</summary>
public static class Restraint
{
    /// <summary>Largësitë ndërmjet shufrave të njëpasnjëshme të mbajtura (sipas perimetrit; kolona e zbrazët: brenda çdo unaze).</summary>
    public static List<(P2 A, P2 B, double Len)> Gaps(Section sec, IEnumerable<P2> held)
    {
        var restrained = held.OrderBy(q => sec.PerimeterParam(q)).ToList();
        var rings = sec.Hollow
            ? new[] { restrained.Where(q => !SectionDesign.InnerRing(sec, q)).ToList() }
                .Concat(sec.Holes.Select(h => restrained.Where(q => SectionDesign.InnerRing(sec, q) && Geo.DistToPoly(h, q) <= sec.Holes.Min(o => Geo.DistToPoly(o, q)) + 1)
                                                        .OrderBy(q => Geo.PerimeterParam(h, q)).ToList())).ToList()
            : new List<List<P2>> { restrained };
        return rings.SelectMany(ring => ring.Select((q, k) => (q, ring[(k + 1) % ring.Count], (ring[(k + 1) % ring.Count] - q).Len))).ToList();
    }

    /// <summary>
    /// Shufra mbahet kur është: në një qoshe stafe me kënd të brendshëm ≤ 135°, në kryqëzimin e dy stafave
    /// (qoshja e brendshme e L/T), ose përgjatë një pjese të lakuar (rreth, harqet e ovales).
    /// </summary>
    public static bool IsHeld(P2 bar, double dia, IReadOnlyList<Hoop> hoops, double dst)
    {
        double w = (dia + dst) / 2, tol = w * Math.Sqrt(2) + 15;
        foreach (var h in hoops)
        {
            var c = h.Corners;
            if (h.Arcs.Count > 0 && Geo.DistToPoly(c, bar) <= w + 15)
                foreach (var (ac, ar) in h.Arcs)
                    if (Math.Abs((bar - ac).Len - (ar - w)) <= 15) return true;
            for (int i = 0; i < c.Count; i++)
            {
                var a = c[(i - 1 + c.Count) % c.Count]; var b = c[i]; var n = c[(i + 1) % c.Count];
                var u = (b - a).Unit; var v = (n - b).Unit;
                double turn = Math.Acos(Math.Clamp(u.Dot(v), -1, 1)) * 180 / Math.PI;
                if (turn >= 44 && (bar - b).Len <= tol) return true;
            }
        }
        // kryqëzimet e krahëve të dy stafave të ndryshme
        for (int i = 0; i < hoops.Count; i++)
            for (int j = i + 1; j < hoops.Count; j++)
                foreach (var x in Crossings(hoops[i].Corners, hoops[j].Corners))
                    if ((bar - x).Len <= tol) return true;
        return false;
    }

    /// <summary>
    /// Stafa nga një polilinjë (p.sh. e lexuar nga Revit/AutoCAD): heq pikën mbyllëse dhe njeh pjesët e lakuara
    /// (≥ 4 kulme radhazi me kthesë të vogël në të njëjtin drejtim) si harqe rrethi.
    /// </summary>
    public static Hoop FromPolyline(IReadOnlyList<P2> raw, string kind = "stafe")
    {
        var c = raw.ToList();
        if (c.Count > 2 && (c[0] - c[^1]).Len < 1) c.RemoveAt(c.Count - 1);
        int n = c.Count;
        if (n == 2) return new Hoop(kind, c) { Open = true };
        if (n < 6) return new Hoop(kind, c);
        double Turn(int i)
        {
            var a = c[(i - 1 + n) % n]; var b = c[i]; var e = c[(i + 1) % n];
            var u = (b - a).Unit; var v = (e - b).Unit;
            return Math.Atan2(u.Cross(v), u.Dot(v)) * 180 / Math.PI;
        }
        var t = Enumerable.Range(0, n).Select(Turn).ToArray();
        double Seg(int i) => (c[(i + 1) % n] - c[i]).Len;
        // kulm harku: kthesë e vogël dhe dy korda të barabarta (skaji i harkut ngjitur me brinjë të drejtë nuk llogaritet)
        bool Soft(int i)
        {
            double a = Seg((i - 1 + n) % n), b = Seg(i);
            return Math.Abs(t[i]) > 0.5 && Math.Abs(t[i]) < 25 && Math.Abs(a - b) <= 0.2 * Math.Max(a, b) + 0.5;
        }
        // rreth i plotë
        var cen = Geo.Centroid(c);
        double rm = c.Average(p => (p - cen).Len);
        if (n >= 16 && c.All(p => Math.Abs((p - cen).Len - rm) <= 0.01 * rm + 1))
            return new Hoop(kind == "stafe" ? "rreth" : kind, c, 0, rm) { Arcs = new[] { (cen, rm) } };
        var arcs = new List<(P2, double)>();
        int start = Enumerable.Range(0, n).FirstOrDefault(i => !Soft(i));
        for (int k = 0; k < n; k++)
        {
            int i = (start + k) % n;
            if (!Soft(i)) continue;
            int j = k; var run = new List<P2>();
            while (j < n && Soft((start + j) % n) && Math.Sign(t[(start + j) % n]) == Math.Sign(t[i])) { run.Add(c[(start + j) % n]); j++; }
            if (run.Count >= 4)
            {
                var p0 = run[0]; var pm = run[run.Count / 2]; var p1 = run[^1];
                if (Circumcircle(p0, pm, p1) is { } cc) arcs.Add(cc);
            }
            k = j - 1;
        }
        return new Hoop(kind, c) { Arcs = arcs };
    }

    static (P2 C, double R)? Circumcircle(P2 a, P2 b, P2 c)
    {
        double d = 2 * (a.X * (b.Y - c.Y) + b.X * (c.Y - a.Y) + c.X * (a.Y - b.Y));
        if (Math.Abs(d) < 1e-9) return null;
        double a2 = a.Dot(a), b2 = b.Dot(b), c2 = c.Dot(c);
        var o = new P2((a2 * (b.Y - c.Y) + b2 * (c.Y - a.Y) + c2 * (a.Y - b.Y)) / d, (a2 * (c.X - b.X) + b2 * (a.X - c.X) + c2 * (b.X - a.X)) / d);
        return (o, (a - o).Len);
    }

    static IEnumerable<P2> Crossings(IReadOnlyList<P2> a, IReadOnlyList<P2> b)
    {
        for (int i = 0; i < a.Count; i++)
            for (int j = 0; j < b.Count; j++)
                if (Geo.Intersect(a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count], out var x)) yield return x;
    }
}
