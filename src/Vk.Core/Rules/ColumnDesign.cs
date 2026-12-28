namespace Vk.Core.Rules;

/// <summary>Zgjedhja e hekurit gjatësor të kolonës: Ø, shufra për faqe.</summary>
public sealed record ColumnBars(int Dia, int Nx, int Ny)
{
    /// <summary>Numri total i shufrave (qoshet numërohen një herë).</summary>
    public int Count => 2 * Nx + 2 * Ny - 4;
    public double As => Count * Urim.Area(Dia);
    public override string ToString() => $"{Count}Ø{Dia} ({Nx}×{Ny})";
}

/// <summary>Zonat e stafave të një kati: kritike poshtë, e mesme, kritike lart (EC8).</summary>
/// <summary>Zonat e stafave; SLap = hapi në zonën e mbivendosjes mbi soletë (0 kur s'ka mbivendosje).</summary>
public sealed record StirrupZones(double Lcr, double SCrit, double SNormal, int Dia, bool AllCritical = false, double SLap = 0);

/// <summary>
/// Një stafë e mbyllur në koordinata lokale të kolonës (vija qendrore, pa grepat).
/// Lap: mbivendosja e skajeve (stafa rrethore); Arcs: pjesët e lakuara (qendra, rrezja) që mbajnë shufrat me lakim.
/// Open: stafa e hapur C (Urimi: laku i mbyllur rreth dy shufrave nuk përkulet dot) – një krah me grep 135° në të dy skajet;
/// Corners = skajet e krahut, shufrat në të majtë të drejtimit; Bend = rrezja e grepit rreth shufrës.
/// </summary>
public sealed record Hoop(string Kind, IReadOnlyList<P2> Corners, double Lap = 0, double Radius = 0)
{
    public IReadOnlyList<(P2 C, double R)> Arcs { get; init; } = Array.Empty<(P2, double)>();
    public bool Round => Radius > 0;
    public bool Open { get; init; }
    public double Bend { get; init; }

    /// <summary>Stafa C rreth dy shufrave a, b; w = nga qendra e shufrës te vija qendrore e stafës.</summary>
    public static Hoop Tie(P2 a, P2 b, double w)
    {
        var u = (b - a).Unit; var n = u.Perp * w;
        return new Hoop("C", new[] { a - u * w - n, b + u * w - n }) { Open = true, Bend = w };
    }

    /// <summary>Vija qendrore e stafës C me grepat: krahu, kthesa 135° rreth secilës shufër dhe krahu i grepit (tail).</summary>
    public static List<P2> TiePath(P2 p0, P2 p1, double w, double tail)
    {
        var u = (p1 - p0).Unit; var n = u.Perp;
        w = Math.Min(w, (p1 - p0).Len / 2);
        IEnumerable<P2> Hook(P2 bar, double sg)
        {
            // sg = +1: skaji p1 (krahu vjen me u); −1: skaji p0 (pasqyrë)
            for (int i = 0; i <= 9; i++) { double t = Math.PI * 0.75 * i / 9; yield return bar + (u * (sg * Math.Sin(t)) - n * Math.Cos(t)) * w; }
            double e = Math.PI * 0.75;
            yield return bar + (u * (sg * Math.Sin(e)) - n * Math.Cos(e)) * w + (u * (sg * Math.Cos(e)) + n * Math.Sin(e)) * tail;
        }
        return Hook(p0 + (u + n) * w, -1).Reverse().Concat(Hook(p1 + (n - u) * w, 1)).ToList();
    }

    /// <summary>Gjatësia që punon për ngujimin: stafa e mbyllur me gjithë perimetrin, stafa C vetëm me krahun.</summary>
    public double Confining => Open ? (Corners[1] - Corners[0]).Len : Perimeter;
    public double Perimeter
    {
        get
        {
            if (Round) return 2 * Math.PI * Radius;
            if (Open) return (Corners[1] - Corners[0]).Len - 2 * Bend + 1.5 * Math.PI * Bend;      // krahu + dy kthesat 135°
            double s = 0; for (int i = 0; i < Corners.Count; i++) s += (Corners[(i + 1) % Corners.Count] - Corners[i]).Len; return s;
        }
    }
    public Hoop Move(P2 d) => this with { Corners = Corners.Select(c => c + d).ToList(), Arcs = Arcs.Select(a => (a.C + d, a.R)).ToList() };
}

public static class ColumnDesign
{
    /// <summary>
    /// Zgjedh hekurin gjatësor me pak diametra:
    ///  - As ≥ max(As,nev, ρmin·Ac), ρmin = 1% (EC8 5.4.3.2.2(1));
    ///  - të paktën 3 shufra për faqe (EC8 5.4.3.2.2(2)P);
    ///  - largësia ndërmjet shufrave të mbajtura ≤ 200 mm DCM / 150 mm DCH (EC8 5.4.3.2.2(11)b, 5.5.3.2.2(12b));
    ///  - hapësira e lirë ≥ max(Ø, dg + 5) (EC2 8.2).
    /// Fiton zgjidhja me As më të vogël; në barazim, ajo me më pak shufra.
    /// Kur 18/20/22 nuk mjaftojnë, provohen Ø25/28.
    /// </summary>
    public static ColumnBars ChooseBars(double b, double h, double asReq, double cover, Urim r, int? minDia = null)
    {
        double asMin = Math.Max(asReq, r.RhoMinColumn * b * h);
        var best = Best(r.ColumnDia, b, h, asMin, cover, r, minDia);
        best ??= Best(r.ColumnDiaExtra, b, h, asMin, cover, r, minDia);
        if (best is not null) return best;
        // Asnjë nuk plotëson: merr Ø më të madh me sa më shumë shufra që hyjnë (kontrolli e raporton).
        var all = r.ColumnDia.Concat(r.ColumnDiaExtra).Where(d => minDia is not int md || d >= md).DefaultIfEmpty(r.ColumnDia.Max()).ToArray();
        ColumnBars? most = null;
        foreach (var d in all)
        {
            var (nx, ny) = (MaxBars(b, d, cover, r), MaxBars(h, d, cover, r));
            var c = new ColumnBars(d, Math.Max(nx, 2), Math.Max(ny, 2));
            if (most is null || c.As > most.As) most = c;
        }
        return most!;
    }

    static ColumnBars? Best(IEnumerable<int> dias, double b, double h, double asMin, double cover, Urim r, int? minDia)
    {
        ColumnBars? best = null;
        int n0 = Math.Max(2, r.MinBarsPerFace);
        foreach (var d in dias)
        {
            if (minDia is int md && d < md) continue;
            double cx = Core(b, d, cover, r), cy = Core(h, d, cover, r);
            if (cx <= 0 || cy <= 0) continue;
            for (int nx = n0; nx <= 15; nx++)
            {
                double sx = cx / (nx - 1);
                if (sx - d < Math.Max(d, r.MinClearSpacing)) break;
                if (sx > r.MaxRestrained) continue;
                for (int ny = n0; ny <= 15; ny++)
                {
                    double sy = cy / (ny - 1);
                    if (sy - d < Math.Max(d, r.MinClearSpacing)) break;
                    if (sy > r.MaxRestrained) continue;
                    var c = new ColumnBars(d, nx, ny);
                    if (c.As + 1e-6 < asMin) continue;
                    if (best is null || c.As < best.As - 1e-6 || (Math.Abs(c.As - best.As) < 1e-6 && c.Count < best.Count))
                        best = c;
                }
            }
        }
        return best;
    }

    /// <summary>Largësia qendër–qendër e shufrave të qosheve në një brinjë.</summary>
    public static double Core(double side, double d, double cover, Urim r) => side - 2 * cover - 2 * r.StirrupDia - d;

    static int MaxBars(double side, int d, double cover, Urim r)
    {
        double c = Core(side, d, cover, r);
        if (c <= 0) return 2;
        int n = 2;
        while (c / n - d >= Math.Max(d, r.MinClearSpacing)) n++;
        return n;
    }

    /// <summary>
    /// Zonat e stafave sipas EC8/EC2:
    ///  lcr = max(hc, lcl/6, 450) DCM | max(1.5hc, lcl/6, 600) DCH; lcl/hc &lt; 3 → e gjithë kolona kritike;
    ///  sc = min(b0/2, 175, 8dbL) DCM | min(b0/3, 125, 6dbL) DCH;
    ///  sn = min(20Ø, bmin, 400) (EC2 9.5.3);
    ///  zona e mbivendosjes mbi soletë (lap &gt; 0): sLap sipas EC8 5.6.3(3)(4) dhe EC2 9.5.3(4), shih LapSpacing.
    /// </summary>
    public static StirrupZones Stirrups(double b, double h, double clearHeight, double cover, int longDia, Urim r, double lap = 0) =>
        Zones(Math.Max(b, h), Math.Min(b, h), clearHeight, cover, longDia, r, lap);

    /// <summary>Për çdo formë: hc = përmasa më e madhe (Ø te rrethi), bmin = trashësia më e vogël (krahu më i hollë te L/T).</summary>
    public static StirrupZones Stirrups(Section s, double clearHeight, double cover, int longDia, Urim r, double lap = 0) =>
        Zones(s.MaxDim, s.MinThickness, clearHeight, cover, longDia, r, lap);

    static StirrupZones Zones(double hc, double bmin, double clearHeight, double cover, int longDia, Urim r, double lap)
    {
        double b0 = bmin - 2 * cover - r.StirrupDia;
        double lcr = Num.Up(Eurocode.Lcr(hc, clearHeight, r.Class), 50);
        bool all = Eurocode.AllCritical(hc, clearHeight);
        double scMax = r.Class == Ductility.DCH ? Math.Min(r.StirrupCritMax, 125) : r.StirrupCritMax;
        double sc = Num.Down(Math.Min(Eurocode.CritSpacing(b0, longDia, r.Class, r.StirrupDia), scMax), r.SpacingStep);
        double scl = Eurocode.NormalSpacing(longDia, bmin);
        double sn = Math.Min(scl, r.StirrupNormalMax);
        sn = Num.Down(sn, r.SpacingStep);
        sc = Math.Max(sc, 50); sn = Math.Max(sn, sc);
        double sl = lap > 0 ? Math.Min(sc, LapSpacing(bmin, longDia, r.StirrupDia, r)) : 0;
        return new StirrupZones(lcr, sc, sn, r.StirrupDia, all, sl);
    }

    /// <summary>
    /// Hapi maksimal i stafave në zonën e mbivendosjes (të gjitha shufrat mbivendosen te soleta):
    ///  - EC8 5.6.3(3)c: s ≤ min(h/4; 100 mm), h = përmasa më e vogël e prerjes;
    ///  - EC8 5.6.3(4): një degë stafe Ast ≥ s·(dbL/50)·(fyld/fywd) → s ≤ 50·Ast/dbL (i njëjti çelik);
    ///  - EC2 9.5.3(4): ≤ 0.6·scl,tmax kur Ø &gt; 14.
    /// I rrumbullakosur poshtë me hapin e Urimit; të paktën 50 mm.
    /// </summary>
    public static double LapSpacing(double hmin, double dbL, int dst, Urim r)
    {
        double s = Math.Min(hmin / 4, 100);
        s = Math.Min(s, 50 * Urim.Area(dst) / dbL);
        if (dbL > 14) s = Math.Min(s, 0.6 * Eurocode.NormalSpacing(dbL, hmin));
        return Math.Max(50, Num.Down(s, r.SpacingStep));
    }

    /// <summary>
    /// Stafat e mbyllura të seksionit: e jashtmja + të brendshme rreth çifteve të shufrave,
    /// që çdo shufër e ndërmjetme të jetë në qoshe stafe (EC8 5.4.3.2.2(11)b).
    /// 3×3 shufra → stafë rombike nëpër shufrat e mesit.
    /// </summary>
    public static List<Hoop> Hoops(double b, double h, ColumnBars bars, double cover, Urim r)
    {
        int dst = r.StirrupDia;
        double ex = b / 2 - cover - dst / 2.0, ey = h / 2 - cover - dst / 2.0;
        double ax = b / 2 - cover - dst - bars.Dia / 2.0, ay = h / 2 - cover - dst - bars.Dia / 2.0;
        double w = bars.Dia / 2.0 + dst / 2.0;   // nga qendra e shufrës te vija qendrore e stafës
        var res = new List<Hoop> { new("jashtme", new[] { new P2(-ex, -ey), new P2(ex, -ey), new P2(ex, ey), new P2(-ex, ey) }) };
        string form = r.ColumnTies;
        if (r.ColumnLegsB > 0 || r.ColumnLegsH > 0) return ByLegs(res, bars, r, ex, ey, ax, ay, w);
        if (form == "perimetri") return res;
        if (bars.Nx == 3 && bars.Ny == 3 && form is "" or "romb")
        {
            res.Add(new("rombike", new[] { new P2(0, -ey), new P2(ex, 0), new P2(0, ey), new P2(-ex, 0) }));
            return res;
        }
        double U(int i) => -ax + i * 2 * ax / (bars.Nx - 1);
        double V(int i) => -ay + i * 2 * ay / (bars.Ny - 1);
        if (form == "romb" && bars.Nx % 2 == 1 && bars.Ny % 2 == 1)
        {
            // romb nëpër shufrat e mesit të faqeve; shufrat e tjera të ndërmjetme me stafa çifte
            res.Add(new("rombike", new[] { new P2(0, -ey), new P2(ex, 0), new P2(0, ey), new P2(-ex, 0) }));
            int mx = bars.Nx / 2, my = bars.Ny / 2;
            foreach (var (i, j) in Pairs(bars.Nx).Where(q => q.I != mx && q.J != mx))
                res.Add(new("brendshme", new[] { new P2(Math.Max(U(i) - w, -ex), -ey), new P2(Math.Min(U(j) + w, ex), -ey), new P2(Math.Min(U(j) + w, ex), ey), new P2(Math.Max(U(i) - w, -ex), ey) }));
            foreach (var (i, j) in Pairs(bars.Ny).Where(q => q.I != my && q.J != my))
                res.Add(new("brendshme", new[] { new P2(-ex, Math.Max(V(i) - w, -ey)), new P2(ex, Math.Max(V(i) - w, -ey)), new P2(ex, Math.Min(V(j) + w, ey)), new P2(-ex, Math.Min(V(j) + w, ey)) }));
            return res;
        }
        // rrjetë: stafa rreth çdo çifti shufrash fqinje (të mbivendosura), çifte: çiftet pa mbivendosje
        IEnumerable<(int I, int J)> Pr(int n) => form == "rrjetë" && n >= 3 ? Enumerable.Range(0, n - 1).Select(k => (k, k + 1)) : Pairs(n);
        foreach (var (i, j) in Pr(bars.Nx))
        {
            double u0 = Math.Max(U(i) - w, -ex), u1 = Math.Min(U(j) + w, ex);
            res.Add(new("brendshme", new[] { new P2(u0, -ey), new P2(u1, -ey), new P2(u1, ey), new P2(u0, ey) }));
        }
        foreach (var (i, j) in Pr(bars.Ny))
        {
            double v0 = Math.Max(V(i) - w, -ey), v1 = Math.Min(V(j) + w, ey);
            res.Add(new("brendshme", new[] { new P2(-ex, v0), new P2(ex, v0), new P2(ex, v1), new P2(-ex, v1) }));
        }
        return res;
    }

    /// <summary>
    /// Stafat sipas numrit të këmbëve të zgjedhur (vendet në b dhe h ku kalon një krah stafe), vetëm të mbyllura:
    /// vendet shpërndahen njëtrajtësisht ndër shufrat (skajet gjithmonë); vendet e brendshme mbyllen nga jashtë brenda me stafa
    /// simetrike që përshkojnë gjithë prerjen; numri tek: dy stafa të mbivendosura rreth shufrës së mesit.
    /// 3×3 me 3 këmbë në të dy drejtimet → stafë rombike. Drejtimi pa zgjedhje ndjek formën (<see cref="Urim.ColumnTies"/>).
    /// </summary>
    static List<Hoop> ByLegs(List<Hoop> res, ColumnBars bars, Urim r, double ex, double ey, double ax, double ay, double w)
    {
        int lb = r.ColumnLegsB > 0 ? Math.Clamp(r.ColumnLegsB, 2, bars.Nx) : 0, lh = r.ColumnLegsH > 0 ? Math.Clamp(r.ColumnLegsH, 2, bars.Ny) : 0;
        if (bars.Nx == 3 && bars.Ny == 3 && lb is 0 or 3 && lh is 0 or 3)
        {
            res.Add(new("rombike", new[] { new P2(0, -ey), new P2(ex, 0), new P2(0, ey), new P2(-ex, 0) }));
            return res;
        }
        string form = r.ColumnTies;
        IEnumerable<(int I, int J)> Auto(int n) => form == "perimetri" ? Array.Empty<(int, int)>()
            : form == "rrjetë" && n >= 3 ? Enumerable.Range(0, n - 1).Select(k => (k, k + 1)) : Pairs(n);
        double U(int i) => -ax + i * 2 * ax / (bars.Nx - 1);
        double V(int i) => -ay + i * 2 * ay / (bars.Ny - 1);
        foreach (var (i, j) in lb > 0 ? LegPairs(bars.Nx, lb) : Auto(bars.Nx))
        {
            double u0 = Math.Max(U(i) - w, -ex), u1 = Math.Min(U(j) + w, ex);
            res.Add(new("brendshme", new[] { new P2(u0, -ey), new P2(u1, -ey), new P2(u1, ey), new P2(u0, ey) }));
        }
        foreach (var (i, j) in lh > 0 ? LegPairs(bars.Ny, lh) : Auto(bars.Ny))
        {
            double v0 = Math.Max(V(i) - w, -ey), v1 = Math.Min(V(j) + w, ey);
            res.Add(new("brendshme", new[] { new P2(-ex, v0), new P2(ex, v0), new P2(ex, v1), new P2(-ex, v1) }));
        }
        return res;
    }

    /// <summary>
    /// Stafat e brendshme (çiftet e shufrave i, j) për <paramref name="legs"/> këmbë në një faqe me n shufra: vendet
    /// round(k·(n−1)/(legs−1)); të brendshmet çiftohen nga jashtë brenda; mesi (numër tek) me dy stafa të mbivendosura me fqinjët.
    /// </summary>
    public static List<(int I, int J)> LegPairs(int n, int legs)
    {
        var res = new List<(int, int)>();
        if (n < 3) return res;
        legs = Math.Clamp(legs, 2, n);
        // simetrike: gjysma e poshtme dhe pasqyra e saj; mesi (numër tek) te shufra e mesit
        var pos = new int[legs];
        for (int k = 0; k < legs / 2; k++)
        {
            pos[k] = (int)Math.Round(k * (n - 1.0) / (legs - 1), MidpointRounding.AwayFromZero);
            pos[legs - 1 - k] = n - 1 - pos[k];
        }
        if (legs % 2 == 1) pos[legs / 2] = (n - 1) / 2;
        var at = pos.Distinct().OrderBy(x => x).ToList();
        var inner = at.Skip(1).Take(at.Count - 2).ToList();
        if (inner.Count == 0) return res;
        if (inner.Count % 2 == 0)
        {
            for (int k = 0; k < inner.Count / 2; k++) res.Add((inner[k], inner[^(k + 1)]));
            return res;
        }
        int m = inner.Count / 2, c = inner[m];
        for (int k = 0; k < m - 1; k++) res.Add((inner[k], inner[^(k + 1)]));
        int left = m >= 1 ? inner[m - 1] : at[0], right = m >= 1 ? inner[m + 1] : at[^1];
        res.Add((left, c)); res.Add((c, right));
        return res;
    }

    /// <summary>Numri i vendeve ku kalojnë krahët e stafave paralel me v (këmbët sipas drejtimit tjetër).</summary>
    public static int LegPlaces(IEnumerable<Hoop> hoops, P2 v)
    {
        v = v.Unit; var u = v.Perp;
        var at = new List<double>();
        foreach (var h in hoops)
        {
            if (h.Round) continue;
            var c = h.Corners;
            for (int i = 0; i < c.Count; i++)
            {
                var a = c[i]; var b = c[(i + 1) % c.Count]; var d = b - a;
                if (d.Len < 1 || Math.Abs(d.Unit.Dot(v)) < 0.98) continue;
                double t = (a.Dot(u) + b.Dot(u)) / 2;
                // dy stafa të mbivendosura rreth së njëjtës shufër kanë krahët në të dy anët e saj (±(Ø + Østafe)/2): një vend
                if (!at.Any(x => Math.Abs(x - t) < 35)) at.Add(t);
            }
        }
        return at.Count;
    }

    /// <summary>
    /// Çiftet (i, j) të shufrave të një faqeje me n shufra që mbyllen nga stafat e brendshme:
    /// nga të dy skajet drejt mesit; shufra e mesit që mbetet çiftohet me fqinjin.
    /// </summary>
    public static List<(int I, int J)> Pairs(int n)
    {
        var res = new List<(int, int)>();
        if (n < 3) return res;
        var covered = new bool[n];
        covered[0] = covered[n - 1] = true;
        int lo = 1, hi = n - 2;
        while (hi - lo >= 1)
        {
            res.Add((lo, lo + 1)); covered[lo] = covered[lo + 1] = true;
            if (hi - 1 >= lo + 2) { res.Add((hi - 1, hi)); covered[hi - 1] = covered[hi] = true; }
            lo += 2; hi -= 2;
        }
        for (int k = 1; k < n - 1; k++)
            if (!covered[k]) { res.Add((k - 1, k)); covered[k] = true; }
        return res.OrderBy(p => p.Item1).ToList();
    }

    /// <summary>
    /// ωwd = (Vstafa / Vbërthamë) · fyd / fcd (EC8 5.4.3.2.2(8)): b0, h0 te vija qendrore e stafës së jashtme.
    /// </summary>
    public static double OmegaWd(IEnumerable<Hoop> hoops, int dst, double s, Urim r)
    {
        var list = hoops.ToList();
        var outer = list[0].Corners;
        double b0 = outer.Max(p => p.X) - outer.Min(p => p.X), h0 = outer.Max(p => p.Y) - outer.Min(p => p.Y);
        double vol = list.Sum(x => x.Confining) * Urim.Area(dst);
        return vol / (b0 * h0 * s) * r.Fyd / r.Fcd;
    }

    /// <summary>
    /// Forca tërthore në kthesat e shufrave (EC2 9.5.3(5): pjerrësi &gt; 1:12 → merret parasysh; ACI 318 10.7.6.4:
    /// 1.5 × komponenti horizontal i forcës në pjesën e pjerrët). Për çdo drejtim (u, v): ana me forcën më të madhe, N.
    /// </summary>
    public static (double Fu, double Fv) CrankForce(IEnumerable<(P2 Crank, double Dia, int Count)> bars, Urim r)
    {
        double up = 0, un = 0, vp = 0, vn = 0;
        foreach (var (c, d, n) in bars)
        {
            double rise = r.CrankSlope * c.Len;
            if (rise < 1) continue;
            double f = n * Urim.Area(d) * r.Fyd / rise;
            if (c.X > 0) up += f * c.X; else un -= f * c.X;
            if (c.Y > 0) vp += f * c.Y; else vn -= f * c.Y;
        }
        return (1.5 * Math.Max(up, un), 1.5 * Math.Max(vp, vn));
    }

    /// <summary>
    /// Krahët e stafave që mbajnë forcën në drejtimin dir (EC2 6.2.3: stafa lidh brezin e shtypur me hekurin e tërhequr): numërohen vetëm
    /// stafat që përshkojnë gjithë bërthamën sipas dir; brinja e pjerrët me cosα dhe me pjesën e lartësisë që mbulon (drejtkëndëshi 2, rombi
    /// 4·0.707·½ = 1.41). Stafa e shkurtër e një çifti shufrash s'numërohet në drejtimin e shkurtër. Te rrethi dhe kolona e zbrazët stafa
    /// e brendshme (katrori, stafa rreth vrimës), te L-ja e pjerrët stafa e çdo krahu numërohet me pjesën e lartësisë që mbulon.
    /// </summary>
    public static double Legs(IEnumerable<Hoop> hoops, P2 dir, Section? sec = null)
    {
        dir = dir.Unit;
        var hs = hoops.Select(h => (H: h, Ext: h.Round ? 2 * h.Radius : h.Corners.Max(q => q.Dot(dir)) - h.Corners.Min(q => q.Dot(dir)))).ToList();
        double span = hs.Count == 0 ? 0 : hs.Max(x => x.Ext), n = 0;
        // stafat e modeluara mund të mos e kenë stafën e jashtme: bërthama matet edhe nga prerja (mbulimi i zakonshëm ≤ 5 cm)
        if (sec is not null) span = Math.Max(span, sec.Outline.Max(q => q.Dot(dir)) - sec.Outline.Min(q => q.Dot(dir)) - 120);
        if (span < 1) return 0;
        // sa e lartësisë duhet të mbulojë stafa jo e plotë: unazat 0.6; L-ja e pjerrët (çdo krah mban pjesën e vet) 0.4
        double part = sec?.Arms is not null ? 0.4 : sec is { Hollow: true } || hs.Any(x => x.H.Round && x.Ext >= 0.85 * span) ? 0.6 : 2;
        foreach (var (h, ext) in hs)
        {
            bool full = ext >= 0.85 * span;
            if (!full && ext < part * span) continue;
            if (h.Round) { n += full ? 2 : 2 * ext / span; continue; }   // rrethi: dy krahë në çdo drejtim
            var c = h.Corners;
            for (int i = 0; i < (h.Open ? 1 : c.Count); i++)
            {
                var d = c[(i + 1) % c.Count] - c[i]; if (d.Len < 1) continue;
                double k = Math.Abs(d.Dot(dir));
                n += k / d.Len * (h.Open ? 1 : k / (full ? ext : span));
            }
        }
        return n;
    }

    /// <summary>Hapi maksimal i stafave rreth kthesës (±150 mm) që të mbajnë forcën F me krahët e dhënë.</summary>
    public static double CrankSpacing(double f, double legs, int dst, Urim r)
    {
        if (f <= 0) return double.MaxValue;
        double perLayer = legs * Urim.Area(dst) * r.Fyd;
        int layers = (int)Math.Ceiling(f / Math.Max(perLayer, 1) - 1e-9);
        return layers <= 1 ? 300 : 300.0 / layers;
    }

    /// <summary>ωwd minimal: DCM 0.08 (baza e kolonës), DCH 0.12.</summary>
    public static double OmegaMin(Ductility dc) => dc == Ductility.DCH ? 0.12 : 0.08;
}
