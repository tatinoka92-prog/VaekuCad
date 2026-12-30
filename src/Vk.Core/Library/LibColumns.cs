using Vk.Core.Drawing;
using Vk.Core.Rules;
using static Vk.Core.Library.In;

namespace Vk.Core.Library;

/// <summary>
/// Stafat e kolonave dhe të elementeve skajore të mureve: çdo formë përdor të njëjtat funksione si armimi i projektit
/// (<see cref="SectionDesign"/>, <see cref="Confinement"/>, <see cref="Capacity"/>), që biblioteka dhe fletët të japin të njëjtët numra.
/// </summary>
static class LibColumns
{
    const string Grp = "Stafat e kolonave";

    static readonly string[] Place =
    {
        "Stafa e parë 5 cm mbi soletë; pastaj zona e mbivendosjes, zona kritike lcr, mesi, zona kritike lart dhe nyja.",
        "Grepat 135° me krah 10Ø rreth një shufre qosheje; nga stafa në stafë qoshja e grepave ndërrohet.",
        "Stafat vazhdojnë nëpër nyje me hapin e zonës kritike.",
        "Shufrat e katit dalin l0 mbi soletë dhe aty fillon shufra e katit tjetër; përgjatë l0 stafat janë më të dendura.",
    };

    static LibInput[] Common(bool grid, double storey = 3200, double n = 1200) => new[]
    {
        In.Long(), St(), Cover(), Conc(), Cls(), Mm("H", "Lartësia e katit", storey, 2000, 8000, 50), Mm("hj", "Lartësia e traut / soletës", 500, 150, 1500, 50),
        Kn("N", "NEd", n, 30000, 100), Kn("V", "VEd", 90, 5000, 10), S(),
    };

    static LibEntry E(string id, string name, string code, string[] where, string[] place, LibInput[] geo, Func<LibValues, Urim, (Section, SectionBars, bool)> make,
                      LibInput[]? common = null) => new()
    {
        Id = id, Group = Grp, Name = name, ShapeCode = code, Where = where, Place = place.Concat(Place).ToArray(), Inputs = geo.Concat(common ?? Common(true)).ToArray(),
        Make = (v, res) =>
        {
            var r = RulesOf(v);
            var (s, sb, sp) = make(v, r);
            if (v.Has("n") && sb.Count < v.Int("n"))
                res.Check("Shufrat që nxënë", "largësia e lirë ≥ max(Ø; 20; dg + 5)", $"u kërkuan {v.Int("n")}", $"nxënë {sb.Count}: rrit seksionin ose Ø", false, "EC2 8.2(2)");
            Column(res, s, sb, r, v["c"], v["H"], v["hj"], v["N"], v["V"], v["s"], sp);
        },
    };

    /// <summary>n shufra rreth perimetrit; kur nuk nxënë, aq sa nxënë (kontrolli e thotë).</summary>
    static SectionBars Fit(Section s, LibValues v, Urim r)
    {
        for (int n = v.Int("n"); n > 3; n--) if (SectionDesign.WithCount(s, v.Int("dia"), n, v["c"], r) is { } b) return b;
        return SectionDesign.WithCount(s, 12, 4, v["c"], r) ?? throw new InvalidOperationException("Seksioni është tepër i vogël për këtë mbulesë.");
    }

    static (Section, SectionBars, bool) Grid(LibValues v, Urim r, string form)
    {
        r.ColumnTies = form;
        var s = Section.Rect(v["b"], v["h"]);
        return (s, SectionDesign.FromGrid(s, new ColumnBars(v.Int("dia"), v.Int("nx"), v.Int("ny")), v["c"], r), false);
    }

    /// <summary>Kontura e L / T / + me këndin e poshtëm-majtas te (0,0).</summary>
    public static Section Shape(string kind, double b, double h, double t) => Section.FromOutline(kind switch
    {
        "L" => new P2[] { new(0, 0), new(b, 0), new(b, t), new(t, t), new(t, h), new(0, h) },
        "T" => new P2[] { new(b / 2 - t / 2, 0), new(b / 2 + t / 2, 0), new(b / 2 + t / 2, h - t), new(b, h - t), new(b, h), new(0, h), new(0, h - t), new(b / 2 - t / 2, h - t) },
        _ => new P2[]
        {
            new(b / 2 - t / 2, 0), new(b / 2 + t / 2, 0), new(b / 2 + t / 2, h / 2 - t / 2), new(b, h / 2 - t / 2), new(b, h / 2 + t / 2), new(b / 2 + t / 2, h / 2 + t / 2),
            new(b / 2 + t / 2, h), new(b / 2 - t / 2, h), new(b / 2 - t / 2, h / 2 + t / 2), new(0, h / 2 + t / 2), new(0, h / 2 - t / 2), new(b / 2 - t / 2, h / 2 - t / 2),
        },
    });

    static LibInput[] Arms(double b, double h, double t) => new[]
    {
        Mm("b", "Gjerësia b", b, 300, 2500), Mm("h", "Lartësia h", h, 300, 2500), Mm("t", "Trashësia e krahut t", t, 200, 600), N("n", "Shufra gjithsej", 0, 0, 80, "0 = sa kërkon ρ 1% dhe largësia"),
    };

    static (Section, SectionBars, bool) Free(Section s, LibValues v, Urim r) =>
        (s, SectionDesign.WithCount(s, v.Int("dia"), v.Int("n") > 0 ? v.Int("n") : (int)Math.Ceiling(r.RhoMinColumn * s.Area / Urim.Area(v.Int("dia"))), v["c"], r)
            ?? throw new InvalidOperationException("Seksioni është tepër i vogël për këtë mbulesë."), false);

    public static IEnumerable<LibEntry> All()
    {
        LibInput[] rect(double b, double h, int nx, int ny) => new[]
        {
            Mm("b", "Gjerësia b", b, 200, 2000), Mm("h", "Lartësia h", h, 200, 2500), N("nx", "Shufra në faqen b", nx, 2, 14), N("ny", "Shufra në faqen h", ny, 2, 14),
        };
        yield return E("KS-01", "Stafë e mbyllur drejtkëndëshe", "51",
            new[] { "Stafa e jashtme e çdo kolone drejtkëndëshe.", "Vetëm kur shufrat janë në qoshe ose largësia ndërmjet tyre ≤ 20 cm (DCH 15 cm)." },
            new[] { "Një stafë për nivel." }, rect(250, 250, 2, 2), (v, r) => Grid(v, r, "perimetri"), Common(true, n: 400));
        yield return E("KS-02", "Stafë + stafa të brendshme rreth çifteve", "51",
            new[] { "Kolona me 4 ose më shumë shufra për faqe.", "Çdo shufër e ndërmjetme bie në qoshe stafe, prandaj ngujimi është i mirë." },
            new[] { "Në çdo nivel: stafa e jashtme dhe të brendshmet, njëra mbi tjetrën." }, rect(500, 500, 4, 4), (v, r) => Grid(v, r, "çifte"), Common(true, n: 2000));
        yield return E("KS-03", "Stafë + romb", "51",
            new[] { "Kolona me 8 shufra (3×3).", "Rombi kap katër shufrat e mesit me një stafë të vetme." },
            new[] { "Në çdo nivel: stafa e jashtme dhe rombi." }, rect(400, 400, 3, 3), (v, r) => Grid(v, r, "romb"));
        yield return E("KS-04", "Rrjetë stafash të mbivendosura (këmbë 2–6)", "51",
            new[] { "Kolona të mëdha ose me prerje të lartë, ku duhen 3, 4, 5 ose 6 këmbë.", "Këmbët zgjidhen për secilin drejtim." },
            new[] { "Stafat e brendshme mbyllen nga jashtë brenda; numri tek i këmbëve jepet me dy stafa rreth shufrës së mesit." },
            rect(600, 600, 5, 5).Concat(new[] { N("kb", "Këmbë sipas b", 5, 2, 6), N("kh", "Këmbë sipas h", 5, 2, 6) }).ToArray(),
            (v, r) =>
            {
                r.ColumnLegsB = v.Int("kb"); r.ColumnLegsH = v.Int("kh");
                var s = Section.Rect(v["b"], v["h"]);
                return (s, SectionDesign.FromGrid(s, new ColumnBars(v.Int("dia"), v.Int("nx"), v.Int("ny")), v["c"], r), false);
            }, Common(true, n: 3500));
        yield return E("KS-05", "Stafë e hapur C rreth dy shufrave", "99",
            new[] { "Kolona e ngushtë dhe e gjatë: dy shufra përballë kapen me një krah, me grepa 135° në të dy skajet (EC8 5.4.3.2.2(11)b).", "Laku i mbyllur rreth dy shufrave nuk përkulet dot në vepër, prandaj përdoret C." },
            new[] { "Grepat kapin shufrën dhe hapen nga e njëjta anë; stafa C kthehet nga ana tjetër në rreshtin tjetër." }, new[]
            {
                Mm("b", "Gjerësia b", 250, 200, 400), Mm("h", "Lartësia h", 700, 300, 1600), N("ny", "Shufra në faqen h", 5, 3, 13),
            },
            (v, r) =>
            {
                r.ColumnTies = "perimetri";
                var s = Section.Rect(v["b"], v["h"]);
                int ny = v.Int("ny"), dia = v.Int("dia"), dst = r.StirrupDia; double c = v["c"];
                var sb = SectionDesign.FromGrid(s, new ColumnBars(dia, 2, ny), c, r);
                double ex = s.B / 2 - c - dst / 2.0, ay = s.H / 2 - c - dst - dia / 2.0, w = (dia + dst) / 2.0;
                var hoops = sb.Hoops.ToList();
                for (int j = 1; j < ny - 1; j++)
                {
                    double y = -ay + j * 2 * ay / (ny - 1);
                    double ax = s.B / 2 - c - dst - dia / 2.0;
                    hoops.Add(j % 2 == 1 ? Hoop.Tie(new P2(-ax, y), new P2(ax, y), w) : Hoop.Tie(new P2(ax, y), new P2(-ax, y), w));
                }
                return (s, sb with { Hoops = hoops }, false);
            });
        yield return E("KS-06", "Rreth i mbyllur me mbivendosje", "75",
            new[] { "Kolona rrethore.", "Rrethi i mban të gjitha shufrat; nga Ø80 shtohet stafa katrore e brendshme." },
            new[] { "Mbivendosja ≥ 25Ø dhe ≥ 15 cm me grepa 135° (praktikë; EC2/EC8 nuk japin vlerë). Vendi i mbivendosjes rrotullohet nga stafa në stafë." }, new[]
            {
                Mm("D", "Diametri D", 500, 250, 1500), N("n", "Shufra gjithsej", 8, 6, 40),
            }, (v, r) => { var s = Section.Circle(v["D"]); return (s, Fit(s, v, r), false); });
        yield return E("KS-07", "Spirale e vazhdueshme", "77",
            new[] { "Kolona rrethore dhe pilota.", "Jep αs më të madh se rrathët, sepse nuk ka ndërprerje." },
            new[] { "Në çdo skaj 1.5 spira të sheshta (ankorimi). Vazhdimi: mbivendosje e një spire.", "Hapi i spirales ndryshon nga zona në zonë." }, new[]
            {
                Mm("D", "Diametri D", 500, 250, 1500), N("n", "Shufra gjithsej", 8, 6, 40),
            }, (v, r) => { var s = Section.Circle(v["D"]); return (s, Fit(s, v, r), true); });
        yield return E("KS-08", "Stafa të L-së (një për krah)", "51",
            new[] { "Kolona L në qoshet e ndërtesës.", "Çdo krah ka stafën e vet të mbyllur; stafat kryqëzohen te nyja e krahëve." },
            new[] { "Shufra e qoshes së brendshme rri te kryqëzimi i dy stafave." }, Arms(600, 600, 250), (v, r) => Free(Shape("L", v["b"], v["h"], v["t"]), v, r));
        yield return E("KS-09", "Stafa të T-së", "51",
            new[] { "Kolona T në bashkimin e tre mureve ose trarëve." },
            new[] { "Një stafë për flanxhën dhe një për shpinën, që futet deri te faqja e jashtme e flanxhës." }, Arms(700, 600, 250), (v, r) => Free(Shape("T", v["b"], v["h"], v["t"]), v, r));
        yield return E("KS-10", "Stafa të kryqit (+)", "51",
            new[] { "Kolona në kryqëzimin e katër mureve ndarëse." },
            new[] { "Dy stafa të gjata që kryqëzohen në mes." }, Arms(800, 800, 250), (v, r) => Free(Shape("+", v["b"], v["h"], v["t"]), v, r));
        yield return E("KS-11", "Stafa trapez për L jo 90°", "",
            new[] { "Kolona L ku krahët takohen me 60°, 120°, 135° …" },
            new[] { "Çdo krah merr stafë trapez me këndet e krahut; grepat vihen në një qoshe 90°." }, new[]
            {
                Mm("a", "Krahu 1", 700, 400, 2000), Mm("h", "Krahu 2", 700, 400, 2000), Mm("t", "Trashësia t", 250, 200, 500),
                new LibInput("ang", "Këndi i krahëve", "°", 120, 50, 150, 5), N("n", "Shufra gjithsej", 0, 0, 80, "0 = sa kërkon ρ 1% dhe largësia"),
            }, (v, r) => Free(Skew(v["a"], v["h"], v["t"], v["ang"]), v, r));
        yield return E("KS-12", "Stafë poligonale + stafa C", "",
            new[] { "Kolona gjashtëkëndëshe dhe tetëkëndëshe.", "Një shufër në çdo qoshe (EC2 9.5.2(4))." },
            new[] { "Tetëkëndëshi: dy katrorë të rrotulluar kapin shufrat e brinjëve; gjashtëkëndëshi: stafa C." }, new[]
            {
                Pick("q", "Forma", 8, ("6-këndësh", 6), ("8-këndësh", 8)), Mm("D", "Gjerësia faqe–faqe", 600, 300, 1500), N("n", "Shufra gjithsej", 0, 0, 48, "0 = sa kërkon ρ 1% dhe largësia"),
            }, (v, r) =>
            {
                int q = v.Int("q"); double R = v["D"] / 2 / Math.Cos(Math.PI / q);
                var pts = Enumerable.Range(0, q).Select(i => new P2(R * Math.Cos((2 * i + 1) * Math.PI / q), R * Math.Sin((2 * i + 1) * Math.PI / q))).ToList();
                return Free(Section.FromOutline(pts), v, r);
            });
        yield return E("KS-13", "Stafë ovale", "",
            new[] { "Kolona ovale (dy gjysmërrathë me pjesë të drejtë)." },
            new[] { "Ovalja e jashtme, drejtkëndëshi i pjesës së drejtë dhe stafat rreth çifteve." }, new[]
            {
                Mm("b", "Gjerësia b", 900, 400, 2500), Mm("h", "Lartësia h", 400, 250, 1000), N("n", "Shufra gjithsej", 0, 0, 60, "0 = sa kërkon ρ 1% dhe largësia"),
            }, (v, r) =>
            {
                double sh = Math.Min(v["b"], v["h"]), lg = Math.Max(Math.Max(v["b"], v["h"]), sh + 60), R = sh / 2, a = lg / 2 - R;
                var pts = new List<P2>();
                for (int i = 0; i <= 24; i++) { double t = -Math.PI / 2 + Math.PI * i / 24; pts.Add(new(a + R * Math.Cos(t), R * Math.Sin(t))); }
                for (int i = 0; i <= 24; i++) { double t = Math.PI / 2 + Math.PI * i / 24; pts.Add(new(-a + R * Math.Cos(t), R * Math.Sin(t))); }
                return Free(Section.FromOutline(pts), v, r);
            }, Common(true, n: 2000));
        yield return E("KS-14", "Kolonë e zbrazët: stafa rreth vrimës", "51",
            new[] { "Kolona me vrimë për shkarkime dhe pilat e zbrazëta.", "Shufra dhe stafa në të dy faqet e murit të kolonës." },
            new[] { "Stafa e jashtme, stafa rreth vrimës dhe stafat C nëpër mur.", "Te stafa e vrimës grepat futen në mur, jo në vrimë." }, new[]
            {
                Mm("b", "Gjerësia b", 800, 500, 3000), Mm("h", "Lartësia h", 800, 500, 3000), Mm("t", "Trashësia e murit", 250, 150, 800), N("n", "Shufra gjithsej", 0, 0, 120, "0 = sa kërkon ρ 1% dhe largësia"),
            }, (v, r) =>
            {
                double b = v["b"], h = v["h"], t = Math.Min(v["t"], Math.Min(b, h) / 2 - 75), x = b / 2 - t, y = h / 2 - t;
                return Free(Section.Of(new Element
                {
                    Profile = new Profile
                    {
                        Kind = ShapeKind.Polygon, Outline = new() { new(-b / 2, -h / 2), new(b / 2, -h / 2), new(b / 2, h / 2), new(-b / 2, h / 2) },
                        Holes = new() { new() { new(-x, -y), new(x, -y), new(x, y), new(-x, y) } },
                    },
                }), v, r);
            }, Common(true, n: 3600));
    }

    static Section Skew(double a, double h, double t, double deg)
    {
        double g = deg * Math.PI / 180;
        P2 u = new(1, 0), w = new(Math.Cos(g), Math.Sin(g));
        // brendësia e krahut 1 është mbi të (+y), e krahut 2 djathtas tij
        P2 n1 = new(0, 1), n2 = new(Math.Sin(g), -Math.Cos(g));
        var inner = Fig.Cross(n1 * t, u, n2 * t, w) ?? n1 * t;
        return Section.FromOutline(new[] { new P2(0, 0), u * a, u * a + n1 * t, inner, w * h + n2 * t, w * h });
    }

    // ================================================================= llogaritja

    /// <summary>Ndryshimet e elementit skajor të murit ndaj kolonës.</summary>
    public sealed record WallEnd(double Hcr, double RhoV, double BodyDia);

    /// <summary>Largësia më e madhe ndërmjet shufrave të njëpasnjëshme të kapura (sipas perimetrit; e zbrazëta: çdo unazë më vete).</summary>
    static double MaxGap(Section s, IReadOnlyList<P2> held)
    {
        double g = 0;
        var rings = s.Hollow ? held.GroupBy(p => SectionDesign.InnerRing(s, p)).Select(x => x.Key
                ? x.OrderBy(p => Geo.PerimeterParam(s.Holes[0], p)).ToList() : x.OrderBy(s.PerimeterParam).ToList()).ToList()
            : new List<List<P2>> { held.ToList() };
        foreach (var ring in rings)
            for (int i = 0; i < ring.Count && ring.Count > 1; i++) g = Math.Max(g, (ring[(i + 1) % ring.Count] - ring[i]).Len);
        return g;
    }

    public static void Column(LibResult R, Section s, SectionBars sb, Urim r, double c, double H, double hj, double nEd, double vEd, double sUser, bool spiral = false, WallEnd? wall = null)
    {
        int dia = sb.Dia, dst = r.StirrupDia; bool dch = r.Class == Ductility.DCH, rc = s.Kind == ShapeKind.Circle;
        hj = Math.Min(hj, H / 2);
        double lcl = H - hj, hook = r.StirrupHook(dst), l0 = wall is null ? r.Lap(dia) : r.WallLap(dia);
        double hc = s.MaxDim, bmin = s.MinDim, thin = s.MinThickness, b0 = (rc ? s.D : thin) - 2 * c - dst;
        var held = Confinement.Restrained(s, sb.Pos.Select(p => (p, (double)dia)), sb.Hoops, dst);

        // ---- hekuri gjatësor
        double rho = sb.As / s.Area;
        R.Head("Hekuri gjatësor");
        double rmin = wall is null ? r.RhoMinColumn : r.RhoWallBoundary;
        R.Check("Përqindja e hekurit", "ρ = n·(π·Ø²/4) / Ac", $"{sb.Count}·{F(Urim.Area(dia), "0")} / {F(s.Area, "0")}", $"{F(rho * 100)} %  (As = {F(sb.As / 100, "0.0")} cm²)",
            rho >= rmin - 1e-6 && rho <= r.RhoMaxColumn + 1e-6, wall is null ? "EC8 5.4.3.2.2(1): 1–4 %" : "EC8 5.4.3.4.2(8): ≥ 0.5 %");
        R.Calc("Mbivendosja mbi soletë", "l0 = 1.5·(Ø/4)·(fyd/fbd), në 5 cm", $"1.5·({dia}/4)·({F(r.Fyd, "0")}/{F(Eurocode.Fbd(r.Fck, dia))})", $"{Cm(l0)} cm", "EC2 8.7.3");

        // ---- stafa
        R.Head("Stafa dhe grepi");
        double dmin = Math.Max(6, dia / 4.0); if (dch) dmin = Math.Max(dmin, 0.4 * dia);
        R.Check("Ø i stafës", dch ? "Øst ≥ max(6; Ø/4; 0.4·Ø)" : "Øst ≥ max(6; Ø/4)", $"max(6; {F(dia / 4.0)}{(dch ? $"; {F(0.4 * dia)}" : "")})", $"Ø{dst} ≥ {F(dmin)}", dst >= dmin - 1e-6,
            dch ? "EC2 9.5.3(1), EC8 5.5.3.2.2" : "EC2 9.5.3(1)");
        R.Calc("Krahu i grepit 135°", "max(10·Øst; 70)", $"max({10 * dst}; 70)", $"{Cm(hook)} cm", "EC8 5.6.1(2)");
        R.Calc("Mandrina e përkuljes", "4·Øst", $"4·{dst}", $"{Cm(Eurocode.Mandrel(dst))} cm", "EC2 tab. 8.1N");
        double gap = MaxGap(s, held), gmax = Eurocode.MaxRestrainedDistance(r.Class);
        R.Check("Largësia e shufrave të kapura", $"bi ≤ {gmax:0} mm", $"{held.Count} nga {sb.Count} shufra të kapura", $"{Cm(gap)} cm", gap <= gmax + 1, dch ? "EC8 5.5.3.2.2(12)" : "EC8 5.4.3.2.2(11)");
        double far = sb.Pos.Max(p => held.Count == 0 ? 1e4 : held.Min(q => (q - p).Len));
        R.Check("Shufra e lirë më e largët", "≤ 150 mm nga një e kapur", "", far < 1 ? "të gjitha të kapura" : $"{Cm(far)} cm", far <= 150.5, "EC2 9.5.3(6)");

        // ---- hapat
        R.Head("Zona kritike dhe hapat");
        double lcr; bool all;
        if (wall is null)
        {
            lcr = Num.Up(Eurocode.Lcr(hc, lcl, r.Class), 50); all = Eurocode.AllCritical(hc, lcl);
            R.Calc("Zona kritike", dch ? "lcr = max(1.5·hc; lcl/6; 600)" : "lcr = max(hc; lcl/6; 450)", $"max({F(dch ? 1.5 * hc : hc, "0")}; {F(lcl / 6, "0")}; {(dch ? 600 : 450)})",
                all ? "gjithë kolona (lcl/hc < 3)" : $"{Cm(lcr)} cm", dch ? "EC8 5.5.3.2.2(4)" : "EC8 5.4.3.2.2(4)");
        }
        else { lcr = Math.Min(wall.Hcr, lcl); all = wall.Hcr >= lcl - 1; }
        double lim = Eurocode.CritSpacing(b0, dia, r.Class, dst);
        double sLim = Math.Max(50, Num.Down(Math.Min(lim, dch ? Math.Min(r.StirrupCritMax, 125) : r.StirrupCritMax), r.SpacingStep));
        double om(double x) => SectionDesign.OmegaWd(s, sb.Hoops, dst, x, c, r);
        (double An, double As) al(double x) => Confinement.Alpha(s, held, x, c, dst, spiral);
        double nu = Confinement.Nu(nEd, s.Area, r), nuMax = wall is null ? Eurocode.NuMax(r.Class) : dch ? 0.35 : 0.40;
        double omv = wall?.RhoV * r.Fyd / r.Fcd ?? 0, need = Confinement.Need(s, nu + omv, c, dst, r), omin = ColumnDesign.OmegaMin(r.Class);
        double sc = sLim;
        if (sUser > 0) sc = sUser;
        else while (sc > 50.1 && (om(sc) < omin || al(sc).An * al(sc).As * om(sc) < need)) sc = Math.Max(50, sc - r.SpacingStep);
        R.Check("Hapi i zonës kritike", dch ? "s ≤ min(b0/3; 125; 6·Ø)" : "s ≤ min(b0/2; 175; 8·Ø)", dch ? $"min({F(b0 / 3, "0")}; 125; {6 * dia})" : $"min({F(b0 / 2, "0")}; 175; {8 * dia})",
            $"{Cm(sc)} cm ≤ {Cm(lim)}", sc <= lim + 0.5, dch ? "EC8 5.5.3.2.2(12)" : "EC8 5.4.3.2.2(11)");
        double snMax = Eurocode.NormalSpacing(dia, bmin), sn = Math.Max(Num.Down(Math.Min(snMax, wall is null ? r.StirrupNormalMax : r.WallHoopNormal), r.SpacingStep), Math.Min(sc, 200));
        R.Calc("Hapi jashtë zonës kritike", "s ≤ min(20·Ø; bmin; 400), VAEKU ≤ 200", $"min({20 * dia}; {F(bmin, "0")}; 400; 200)", $"{Cm(sn)} cm", "EC2 9.5.3(3)");
        double sl = Math.Min(sc, ColumnDesign.LapSpacing(bmin, dia, dst, r));
        R.Calc("Hapi te mbivendosja", "s ≤ min(h/4; 100; 50·Ast/Ø)", $"min({F(bmin / 4, "0")}; 100; {F(50 * Urim.Area(dst) / dia, "0")})", $"{Cm(sl)} cm", "EC8 5.6.3(3)(4)");

        // ---- ngujimi
        R.Head("Ngujimi me hapin " + Cm(sc) + " cm");
        R.Check("Forca normale e reduktuar", "νd = NEd / (Ac·fcd)", $"{F(nEd * 1000, "0")} / ({F(s.Area, "0")}·{F(r.Fcd)})", $"{F(nu)} ≤ {F(nuMax)}", nu <= nuMax + 1e-9,
            wall is null ? dch ? "EC8 5.5.3.2.1(3)" : "EC8 5.4.3.2.1(3)" : dch ? "EC8 5.5.3.4.1(2)" : "EC8 5.4.3.4.1(2)");
        double vol = sb.Hoops.Sum(x => x.Confining) * Urim.Area(dst);
        R.Check("Shkalla vëllimore e stafave", "ωwd = (Σl·Ast / (A0·s))·(fyd/fcd)", $"({F(vol / 1000, "0")}·10³ / (A0·{F(sc, "0")}))·({F(r.Fyd, "0")}/{F(r.Fcd)})", $"{F(om(sc), "0.000")} ≥ {F(omin)}", om(sc) >= omin - 1e-9,
            wall is null ? "EC8 5.4.3.2.2(9)" : "EC8 5.4.3.4.2(9)");
        var (an, asf) = al(sc);
        R.Calc("Efektiviteti", rc ? spiral ? "α = 1 − s/2D0" : "α = (1 − s/2D0)²" : "α = (1 − Σbi²/6b0h0)·(1 − s/2b0)·(1 − s/2h0)", $"{F(an)}·{F(asf)}", F(an * asf), "EC8 5.4.3.2.2(8)");
        R.Check("Kushti i ngujimit", wall is null ? "α·ωwd ≥ 30·μφ·νd·εsy,d·bc/b0 − 0.035" : "α·ωwd ≥ 30·μφ·(νd + ωv)·εsy,d·bc/b0 − 0.035",
            $"30·{F(r.MuPhi)}·{F(nu + omv, "0.000")}·{F(Eurocode.EpsSyd(r.Fyk) * 1000)}·10^-3·{F((rc ? s.D : thin) / b0)} − 0.035", $"{F(an * asf * om(sc), "0.000")} ≥ {F(Math.Max(0, need), "0.000")}",
            an * asf * om(sc) >= need - 1e-9, wall is null ? "EC8 5.4.3.2.2(8)" : "EC8 5.4.3.4.2(4)");

        // ---- prerja
        if (vEd > 0 && wall is null)
        {
            R.Head("Prerja në mes të kolonës (s = " + Cm(sn) + " cm)");
            foreach (var (u, name, legs) in new[] { (new P2(1, 0), "sipas b", ColumnDesign.Legs(sb.Hoops, new P2(1, 0), s)), (new P2(0, 1), "sipas h", ColumnDesign.Legs(sb.Hoops, new P2(0, 1), s)) })
            {
                var (vr, cot) = Capacity.ShearResistance(s, sb.Hoops, dst, sn, dia, nEd, vEd, u, c, r);
                R.Check("VRd " + name, "Asw/s·0.9d·fywd·cotθ ≤ VRd,max", $"{F(legs, "0.#")} këmbë Ø{dst}/{Cm(sn)}, cotθ = {F(cot, "0.0")}", $"{F(vr, "0")} ≥ {F(vEd, "0")} kN", vr >= vEd - 1e-6, "EC2 6.2.3");
                if (rc) break;
            }
        }

        // ---- vendosja
        var zones = new List<Fig.Zone>();
        void Z(double a, double b, double sp, string n) { a = Math.Max(a, zones.Count > 0 ? zones[^1].B : 0); if (b - a > 1) zones.Add(new(a, b, sp, n)); }
        Z(0, Math.Min(l0, lcl), sl, "mbivendosja l0");
        if (all) Z(l0, lcl, sc, "zonë kritike");
        else { Z(l0, Math.Min(lcr, lcl), sc, "kritike poshtë"); Z(l0, lcl - (wall is null ? lcr : 0), sn, "mesi"); if (wall is null) Z(lcl - lcr, lcl, sc, "kritike lart"); }
        Z(lcl, H, sc, "nyja");
        var pos = Fig.Positions(zones, r.FirstStirrup, H - 50);

        // ---- hekurat e një kati
        int nr = 1;
        R.Bars.Add(new(nr++, "gjatësore", dia, Num.Up(H + l0, r.LengthStep), sb.Count, "drejt"));
        var shapes = new List<(Hoop H, int N, double L, int Nr)>();
        foreach (var h in sb.Hoops)
        {
            double len;
            if (spiral && h.Round)
            {
                double turn = h.Perimeter; len = 2 * r.SpiralEndTurns * turn;
                foreach (var z in zones) { int n = pos.Count(p => p >= z.A - 0.5 && p < z.B - 0.5); len += n * Math.Sqrt(turn * turn + z.S * z.S); }
                len = Num.Up(len, r.LengthStep);
            }
            else len = Num.Up(h.Perimeter + h.Lap + 2 * hook, r.LengthStep);
            var bb = Geo.BoundsOf(h.Corners);
            int same = shapes.FindIndex(x => Math.Abs(x.L - len) < 1 && x.H.Kind == h.Kind && Same(Geo.BoundsOf(x.H.Corners), bb));
            if (same >= 0) shapes[same] = shapes[same] with { N = shapes[same].N + 1 };
            else shapes.Add((h, 1, len, nr++));
        }
        foreach (var x in shapes)
            R.Bars.Add(new(x.Nr, spiral && x.H.Round ? "spirale" : "stafë " + x.H.Kind, dst, x.L, spiral && x.H.Round ? 1 : x.N * pos.Count, spiral && x.H.Round ? "spirale" : "stafë"));
        R.Per = "1 kat";
        static bool Same(Box a, Box b) => Math.Abs(a.W - b.W) < 2 && Math.Abs(a.H - b.H) < 2 || Math.Abs(a.W - b.H) < 2 && Math.Abs(a.H - b.W) < 2;

        // ---- figura: majtas prerja dhe format, djathtas lartësia
        var o = Geo.BoundsOf(s.Outline);
        double ks = Fig.Pick(Math.Max(o.W, o.H * 0.95), 88, 10, 15, 20, 25, 50), kz = Math.Min(Fig.Pick(H + l0 + 900, 215, 20, 25, 50, 75), Fig.Pick(o.W + 2 * Math.Max(250, o.W * 0.45), 50, 20, 25, 50, 75)), leftW = 112;
        var d = R.Picture;
        double top = 232;
        Fig.Head(d, new P2(0, top), "PRERJA", Fig.Sc(ks));
        double xs = 12 - o.MinX * ks, ys = top - 12 - o.MaxY * ks;
        Fig.Section(d, s, sb, dst, hook, new P2(xs, ys), ks, spiral);
        d.T(new P2(12 + o.W * ks + 11, top - 13), 2.2, sb.ToString().Split(' ')[0], Layers.Text, HA.Left, VA.Top, 0, true);
        d.T(new P2(12 + o.W * ks + 11, top - 17), 2.0, $"c = {Cm(c)} cm", Layers.Text, HA.Left, VA.Top);
        double y2 = ys + o.MinY * ks - 22;
        double kf = Fig.Pick(shapes.Max(x => { var q = Geo.BoundsOf(x.H.Corners); return Math.Max(q.W, q.H); }), shapes.Count > 3 ? 32 : 44, 10, 15, 20, 25, 50);
        Fig.Head(d, new P2(0, y2), spiral ? "SPIRALJA" : shapes.Count == 1 ? "FORMA E STAFËS" : "FORMAT E STAFAVE", Fig.Sc(kf));
        Fig.Flow(d, shapes.Select(x => Fig.Shape(x.Nr, x.H, dst, dia, hook, x.L, kf, spiral && x.H.Round ? "" : $"{x.N} për nivel, {x.N * pos.Count} për kat · grep {Cm(hook)}", spiral && x.H.Round)),
            new P2(0, y2 - 5), leftW);
        Fig.Head(d, new P2(leftW + 6, top), "VENDOSJA NË LARTËSI", Fig.Sc(kz));
        var xsb = sb.Pos.Select(p => Math.Round(p.X - o.Center.X)).Distinct().OrderBy(x => x).ToList();
        var bx = xsb.Count > 6 ? new List<double> { xsb[0], xsb[^1] } : xsb;
        var tall = Fig.Tall(o.W, H, hj, zones, pos, dst, dia, c, l0, kz, bx, spiral);
        d.Add(tall, new P2(leftW + 6, top - 6 - tall.Extents.H));
        R.Scale = ks == kz ? Fig.Sc(ks) : $"{Fig.Sc(ks)}, {Fig.Sc(kz)}";
    }
}
