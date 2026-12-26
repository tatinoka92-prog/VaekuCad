using Vk.Core.Drawing;

namespace Vk.Core.Details;

/// <summary>Detajet e gërmimit dhe të shkallëve.</summary>
public static partial class DetailCatalog
{
    static readonly Library.LibInput Retain = new("gl", "Muri mbajtës", "", 0, 0, 2, 1) { Options = new[] { ("pilota", 0.0), ("diafragmë", 1.0), ("mikropilota", 2.0) } };
    static readonly Library.LibInput[] Capping = { Mm("gb", "Trau kurorë: gjerësia", 900, 300, 2500), Mm("gh", "Trau kurorë: lartësia", 600, 300, 1500), N("gn", "Shufra sipër dhe poshtë", 5, 3, 16), Dia("gd", "Ø shufrave", 16), St("gs", "Ø stafës", 10), Mm("gk", "Hapi i stafës", 200, 100, 300, 25) };
    static readonly Library.LibInput[] Anchor = { new Library.LibInput("ga", "Pjerrësia e ankorës", "°", 20, 5, 45, 1), N("gf", "Fije në ankorë (0.6\")", 4, 2, 9) };

    static string Face(DetailValues v) => v.Int("gl") switch { 1 => $"diafragma {F(v["pd"])} cm", 2 => $"mikropilota Ø{F(v["pd"])}", _ => $"pilota Ø{F(v["pd"])}" };
    /// <summary>Hekuri i murit mbajtës në prerje vertikale, nga <paramref name="y0"/> deri <paramref name="y1"/>: kafazi i pilotës, dy rrjetat e diafragmës ose tubi i mikropilotës.</summary>
    static void Cage(DetailPen p, DetailValues v, double y0, double y1)
    {
        double D = v["pd"], pb = v["pb"], ps = v["ps"], c = 75 + ps + pb / 2;
        if (v.Int("gl") == 2) { double od = 0.62 * D; p.SteelBox(D / 2 - od / 2, y0, D / 2 - od / 2 + 10, y1); p.SteelBox(D / 2 + od / 2 - 10, y0, D / 2 + od / 2, y1); return; }
        if (v.Int("gl") == 1) { foreach (double x in new[] { c, D - c }) p.Bar(pb, (x, y0), (x, y1)); foreach (double x in new[] { 75 + ps / 2, D - 75 - ps / 2 }) p.EveryY(ps, 200, y0 + 80, y1 - 40, x); return; }
        p.Rungs(ps, v["pk"], y0, y1, 75, D - 75); foreach (double q in new[] { 95.0, D * 0.35, D * 0.65, D - 95 }) p.Bar(pb, (q, y0), (q, y1));
    }
    /// <summary>Koka e ankorës me dy profile U: faqja e murit te x = <paramref name="D"/>, boshti kalon te lartësia zero.</summary>
    static void AnchorHead(DetailPen p, DetailValues v, double D)
    {
        double a = v["ga"] * Math.PI / 180, w = 220, c = Math.Cos(a), s = Math.Sin(a); (double, double) A(double t, double q) => (D + 60 + t * c - q * s, t * s + q * c);
        foreach (int k in new[] { -1, 1 }) { double y = k * 170; p.Steel((D, y - 100), (D + 14, y - 100), (D + 14, y - 5), (D + w - 14, y - 5), (D + w - 14, y - 100), (D + w, y - 100), (D + w, y + 100), (D + w - 14, y + 100), (D + w - 14, y + 5), (D + 14, y + 5), (D + 14, y + 100), (D, y + 100)); }
        double t0 = w - 40, l = -(D + 660) / c; p.SteelBox(D + w, -190, D + w + 20, 190); p.Steel(A(t0, -110), A(t0 + 40, -110), A(t0 + 40, 110), A(t0, 110)); p.Steel(A(t0 + 40, -65), A(t0 + 95, -65), A(t0 + 95, 65), A(t0 + 40, 65)); p.Fill(Layers.Steel, A(l, -9), A(t0 + 150, -9), A(t0 + 150, 9), A(l, 9)); foreach (var q in new[] { -55.0, 55 }) p.Thin(A(l, q), A(t0, q));
        p.Note(D + w * 0.5, 175, "2 profile U ose HEB si tra shpërndarës", Side.Right); var (hx, hy) = A(t0 + 90, 50); p.Note(hx, hy, "koka me kunja, mbrojtur nga ndryshku", Side.Right); var (px, py) = A(t0 + 20, -95); p.Note(px, py, "pllakë çeliku me pykë, pingul me ankorën", Side.Right); var (kx, ky) = A(-(D + 250) / c, 0); p.Note(kx, ky, $"kavo {v.Int("gf")} fije 0.6\" me tub mbrojtës, {Num.F(v["ga"], "0")}° nga horizontalja", Side.Left);
    }

    static IEnumerable<DetailEntry> DigDetails()
    {
        yield return new()
        {
            Id = "G-01", Cat = Digs, Name = "Trau kurorë i murit mbajtës", Words = "capping beam kokë mbrojtje gropë pilota diafragmë mikropilota", Inputs = Of(Pile, Retain, Capping),
            About = "Lidh kokat e pilotave (ose panelet e diafragmës) që të punojnë bashkë. Shufrat hyjnë 40Ø në tra; koka futet 5–10 cm. Betonohet para gërmimit.",
            Draw = (p, v) =>
            {
                int kind = v.Int("gl"); double D = v["pd"], B = Math.Max(v["gb"], D + 100), H = v["gh"], d = v["gd"], ds = v["gs"], U = 1100, m = B / 2, x0 = m - D / 2, x1 = m + D / 2, k = 40 + ds + d / 2, pb = v["pb"]; p.SoilBox(-600, -U, 0, H * 0.8); p.Soil((0, -U), (x0, -U), (x0, -100), (0, -100)); p.Lean(0, -100, x0, 0); p.Lean(x1, -100, B, 0);
                p.Box(0, 0, B, H); p.CutBox(x0, -U, x1, 80); p.Edge((x0, -U), (x0, 80), (x1, 80), (x1, -U)); p.Break(x0, -U, x1, -U); double l = Num.Up(40 * pb, 50), h = Math.Min(l, H - 80 - k - 25);
                if (kind == 2)
                {
                    double od = 0.62 * D, top = Math.Min(H - k - 60, 80 + 0.55 * H); foreach (double x in new[] { m - od / 2, m + od / 2 - 10 }) p.SteelBox(x, -U, x + 10, top); p.SteelBox(m - od / 2 - 45, top, m + od / 2 + 45, top + 15);
                    p.Note(m + od / 2 - 5, 80 + (top - 80) * 0.5, "tubi hyn në tra, me pllakë të salduar", Side.Right); p.Note(m + od / 2 - 5, -U * 0.5, "tub çeliku në mortajë, sipas prerjes", Side.Right);
                }
                else
                {
                    if (kind == 1) foreach (double x in new[] { x0 + 75 + v["ps"] / 2, x1 - 75 - v["ps"] / 2 }) p.EveryY(v["ps"], 200, -U + 80, 0, x); else p.Rungs(v["ps"], v["pk"], -U, 40, x0 + 75, x1 - 75); int n = kind == 1 ? 2 : Math.Max(3, v.Int("pn") / 2 + 1);
                    for (int i = 0; i < n; i++) { double x = m - (D / 2 - 75 - v["ps"] - pb / 2) * Math.Cos(Math.PI * i / (n - 1)), s = i < n / 2.0 ? -1 : 1; if (l > h + 1) p.Bar(pb, (x, -U), (x, 80 + h - (i % 2) * 26), (Math.Clamp(x + s * Math.Max(120, l - h), 40 + ds + 6, B - 40 - ds - 6), 80 + h - (i % 2) * 26)); else p.Bar(pb, (x, -U), (x, 80 + l)); }
                    p.Note(x1 - 95, H * 0.5, kind == 1 ? $"vertikalet e diafragmës Ø{pb}/{F(v["pk"])}, {F(l)} cm në tra" : $"shufrat e pilotës {v.Int("pn")}Ø{pb}, {F(l)} cm në tra", Side.Right); p.Note(x1 - 75, -U * 0.5, kind == 1 ? $"horizontale Ø{v["ps"]}/20" : $"spirale Ø{v["ps"]}/{F(v["pk"])}", Side.Right);
                }
                p.Hoop(ds, 40 + ds / 2, 40 + ds / 2, B - 40 - ds / 2, H - 40 - ds / 2); p.Dots(d, v.Int("gn"), k, k, B - k, k); p.Dots(d, v.Int("gn"), k, H - k, B - k, H - k); int sk = Math.Max(1, (int)Math.Ceiling((H - 2 * k) / 300) - 1); for (int i = 1; i <= sk; i++) { double y = k + (H - 2 * k) * i / (sk + 1); p.Dot(12, k, y); p.Dot(12, B - k, y); }
                p.Note(B - k, H - k, $"{v.Int("gn")}Ø{d} sipër dhe {v.Int("gn")}Ø{d} poshtë", Side.Right); p.Note(B - 40, H * 0.35, $"stafa të mbyllura Ø{ds}/{F(v["gk"])}", Side.Right); p.Note(B - k, k + (H - 2 * k) / (sk + 1), $"{sk}+{sk} Ø12 anësore", Side.Right); p.Note(-300, -U * 0.3, "dheu që mbahet", Side.Left); p.Note(x0 + 40, -U * 0.75, Face(v), Side.Left); p.Note(x1 + 60, -U * 0.85, "ana e gropës", Side.Right); p.Below(0, B); p.AtLeft(0, H);
            }
        };
        yield return new()
        {
            Id = "G-02", Cat = Digs, Name = "Pilota të kafshuara (plan)", Words = "secant pilota pa armim me armim radhë", Scale = 25, Inputs = Of(Pile.Select(i => i.Key == "pd" ? i with { Min = 400 } : i).ToArray(), Mm("go", "Kafshimi", 100, 50, 300, 10)),
            About = "Radha: së pari pilotat pa armim (1, 3, 5) me beton të dobët, pastaj ato me armim (2, 4) që presin 10–15 cm nga dy fqinjat para se betoni të forcohet. Muri del i papërshkueshëm nga uji.",
            Draw = (p, v) =>
            {
                double D = v["pd"], e = D - Math.Min(v["go"], D * 0.35), r = D / 2; for (int i = 0; i < 5; i += 2) { p.Disc(i * e, 0, D, Layers.LeanFill); p.Ring(i * e, 0, D, Layers.Thin); } p.Soil((-r, r + 20), (4 * e + r, r + 20), (4 * e + r, r + 320), (-r, r + 320)); int n = v.Int("pn"); double k = r - 75 - v["ps"] - v["pb"] / 2, q = r - 75 - v["ps"] / 2;
                foreach (int i in new[] { 1, 3 }) { p.Disc(i * e, 0, D, Layers.ConcreteFill); p.Ring(i * e, 0, D); p.Line(Layers.Stirrup, 0.35, Enumerable.Range(0, 49).Select(a => (i * e + q * Math.Cos(a * Math.PI / 24), q * Math.Sin(a * Math.PI / 24))).ToArray()); for (int a = 0; a < n; a++) p.Dot(v["pb"], i * e + k * Math.Cos((a * 360.0 / n + 90) * Math.PI / 180), k * Math.Sin((a * 360.0 / n + 90) * Math.PI / 180)); }
                for (int i = 0; i < 5; i++) p.Say(i * e, r * 0.3, $"{(i % 2 == 0 ? i / 2 + 1 : i / 2 + 4)}", HA.Center, 0, true, 2.5); p.Axis(-r - 150, 0, 4 * e + r + 150, 0); p.Note(3 * e + k * 0.8, k * 0.55, $"me armim {n}Ø{v["pb"]}, spirale Ø{v["ps"]}/{F(v["pk"])}", Side.Right); p.Note(4 * e + r * 0.6, -r * 0.5, "pa armim, beton plastik C8/10–C12/15", Side.Right); p.Note(e * 0.5, r * 0.55, $"kafshimi {F(v["go"])} cm", Side.Left); p.Note(0, r + 150, "dheu që mbahet", Side.Left); p.Note(-r * 0.5, -r * 0.6, "numrat: radha e shpimit", Side.Left); p.Below(0, e, 2 * e, 3 * e, 4 * e);
            }
        };
        yield return new()
        {
            Id = "G-03", Cat = Digs, Name = "Koka e ankorës me tra shpërndarës", Words = "ankerë kavo parandehje waler pilota diafragmë", Inputs = Of(Pile, Retain, Anchor),
            About = "Kavo me fije 0.6\" në tub; koka mbështetet pingul me ankorën mbi pllakë çeliku dhe dy profile. Çdo ankorë provohet para bllokimit (EN 1537). Forca dhe gjatësia janë te prerja e gropës.",
            Draw = (p, v) =>
            {
                double D = v["pd"], H = 900; p.SoilBox(-900, -H, 0, H); p.CutBox(0, -H, D, H); p.Edge((0, -H), (0, H)); p.Edge((D, -H), (D, H)); p.Break(0, -H, D, -H); p.Break(0, H, D, H); AnchorHead(p, v, D); p.Note(D * 0.5, H * 0.7, Face(v), Side.Left); p.Note(-600, H * 0.4, "dheu që mbahet", Side.Left); p.Below(0, D, D + 220);
            }
        };
        yield return new()
        {
            Id = "G-04", Cat = Digs, Name = "Mbështetja e puntelës", Words = "strut puntello tub çeliku trau kurorë shpërndarës waler", Inputs = Of(Pile, Retain, Capping, new Library.LibInput("gv", "Mbështetet te", "", 0, 0, 1, 1) { Options = new[] { ("trau kurorë", 0.0), ("tra shpërndarës", 1.0) } }, Mm("gt", "Tubi: diametri", 400, 150, 1500, 10)),
            About = "Tubi i çelikut mbështetet mbi pllakë me brinjë të salduara. Kur puntela është më poshtë se trau kurorë, forca shpërndahet me një tra HEB mbi konzola. Hiqet vetëm pasi soleta e bazamentit të marrë forcën.",
            Draw = (p, v) =>
            {
                double Dt = v["gt"];
                if (v.Int("gv") == 1)
                {
                    double D = v["pd"], H = 800, w = 300, x = D + 40, L = x + w + 1100; p.SoilBox(-500, -H, 0, H); p.CutBox(0, -H, D, H); p.Edge((0, -H), (0, H)); p.Edge((D, -H), (D, H)); p.Break(0, -H, D, -H); p.Break(0, H, D, H); Cage(p, v, -H, H); double hw = Math.Max(150, Math.Min(H - 250, Dt / 2 + 20));
                    p.Lean(D, -150, x, 150); p.SteelBox(x, -150, x + 19, 150); p.SteelBox(x + w - 19, -150, x + w, 150); p.SteelBox(x + 19, -6, x + w - 19, 6); foreach (int s in new[] { -1, 1 }) p.Thin((x + 19, s * 148), (x + w - 19, s * 148)); p.Steel((D, -150), (x + w, -150), (x + w, -170), (D + 30, -420), (D, -420)); p.Steel((D - 160, -230), (D + 25, -230), (D + 25, -250), (D - 160, -250)); p.Steel((D - 160, -370), (D + 25, -370), (D + 25, -390), (D - 160, -390));
                    p.SteelBox(x + w, -hw, x + w + 25, hw); foreach (int s in new[] { -1, 1 }) p.SteelBox(x + w + 25, s * Dt / 2 - 6, L, s * Dt / 2 + 6); p.Axis(x - 60, 0, L + 100, 0); p.Break(L, -Dt / 2 - 20, L, Dt / 2 + 20);
                    p.Note(L - 250, Dt / 2, $"tub çeliku Ø{F(Dt)} cm, sipas llogarisë", Side.Right); p.Note(x + w + 12, -hw + 15, "pllakë çeliku t = 25 mm e salduar te tubi", Side.Right); p.Note(x + w * 0.5, 145, "tra shpërndarës HEB 300, i forcuar me brinjë te puntela", Side.Right); p.Note(D + 60, -330, "konzolë çeliku me ankorues Ø20 në beton", Side.Right); p.Note(D + 20, 110, "llaç pa tkurrje mes traut dhe murit", Side.Left); p.Note(D * 0.5, H * 0.7, Face(v), Side.Left); p.Note(-300, -H * 0.4, "dheu që mbahet", Side.Left); p.Below(0, D, x + w); return;
                }
                {
                    double B = v["gb"], H = v["gh"], D = Math.Min(Dt, H - 60), d = v["gd"], ds = v["gs"], k = 40 + ds + d / 2, L = 1100, y = H / 2; p.SoilBox(-500, -300, 0, H * 0.85); p.Box(0, 0, B, H); p.Hoop(ds, 40 + ds / 2, 40 + ds / 2, B - 40 - ds / 2, H - 40 - ds / 2); p.Dots(d, v.Int("gn"), k, k, B - k, k); p.Dots(d, v.Int("gn"), k, H - k, B - k, H - k); double q = Math.Min(H / 2 - 20, D / 2 + 90);
                    p.Lean(B, y - q, B + 25, y + q); p.SteelBox(B + 25, y - q, B + 50, y + q); foreach (int s in new[] { -1, 1 }) { p.SteelBox(B + 50, y + s * D / 2 - 6, B + L, y + s * D / 2 + 6); p.Steel((B + 50, y + s * (D / 2 + 6)), (B + 50, y + s * q), (B + 190, y + s * (D / 2 + 6))); p.Steel((B - 220, y + s * (q - 40) - 10), (B + 80, y + s * (q - 40) - 10), (B + 80, y + s * (q - 40) + 10), (B - 220, y + s * (q - 40) + 10)); } p.Axis(B - 60, y, B + L + 100, y); p.Break(B + L, y - D / 2 - 20, B + L, y + D / 2 + 20);
                    p.Note(B + L * 0.7, y + D / 2, $"tub çeliku Ø{F(D)} cm, sipas llogarisë", Side.Right); p.Note(B + 120, y - D / 2 - 30, "brinjë të salduara t = 15 mm", Side.Right); p.Note(B + 38, y - q + 10, "pllakë çeliku t = 25 mm mbi llaç pa tkurrje", Side.Right); p.Note(B - 160, y + q - 40, "4 bulona ankorimi M24, 8.8", Side.Left); p.Note(k, H - k, $"trau kurorë {v.Int("gn")}+{v.Int("gn")}Ø{d}, stafa Ø{ds}/{F(v["gk"])}", Side.Left); p.Below(0, B); p.AtLeft(0, H);
                }
            }
        };
        yield return new()
        {
            Id = "G-05", Cat = Digs, Name = "Drenazhi i gropës dhe pusi", Words = "ujë pompë kanal pus sump", Scale = 25, Inputs = new[] { Mm("ka", "Kanali: gjerësia", 400, 200, 1000), Mm("kb", "Kanali: thellësia", 400, 200, 1500), Mm("kc", "Pusi: gjerësia", 1000, 600, 3000), Mm("kd", "Pusi: thellësia", 1200, 600, 4000) },
            About = "Uji mblidhet në kanalin anash gropës dhe shkon te pusi me pompë (edhe një rezervë). Niveli i ujit mbahet ≥ 50 cm nën tabanin deri sa pesha e objektit të mbajë ngritjen.",
            Draw = (p, v) =>
            {
                double a = v["ka"], b = v["kb"], c = v["kc"], d = Math.Max(v["kd"], b + 200), g = 1200, X = 500 + a + g; double x1 = X + c, E = x1 + 700, y = -d - 450; p.Soil((0, y), (E, y), (E, 0), (x1, 0), (x1, -d), (X, -d), (X, 0), (500 + a, 0), (500 + a * 0.85, -b), (500 + a * 0.15, -b), (500, 0), (0, 0)); p.Edge((0, 0), (500, 0), (500 + a * 0.15, -b), (500 + a * 0.85, -b), (500 + a, 0), (X, 0)); p.Edge((x1, 0), (E, 0)); p.Break(0, y, 0, 0); p.Break(E, y, E, 0);
                p.Gravel((500 + a * 0.15, -b + 6), (500 + a * 0.85, -b + 6), (500 + a * 0.97, -70), (500 + a * 0.03, -70)); p.Ring(500 + a / 2, -b + 110, 160); foreach (var (q0, q1) in new[] { (X, X + 80), (x1 - 80, x1) }) p.Lean(q0, -d, q1, 100); p.GravelBox(X + 80, -d, x1 - 80, -d + 200); p.Line(Layers.Water, 0.35, (X + 80, -d + 520), (x1 - 80, -d + 520)); p.SteelBox(X + c / 2 - 90, -d + 210, X + c / 2 + 90, -d + 480); p.Line(Layers.Steel, 0.8, (X + c / 2, -d + 480), (X + c / 2, 350), (E, 350)); p.Hide((500 + a, -b + 110), (X, -b + 60));
                p.Note(500 + a / 2, -b + 110, "tub drenazhi DN160 me vrima, pjerrësi 0.5–1%", Side.Left); p.Note(500 + a * 0.3, -b * 0.5, "zhavorr 16/32 i mbështjellë me gjeotekstil", Side.Left); p.Note(X + c / 2 + 60, -d + 350, "pompë zhytëse me galexhant + 1 rezervë", Side.Right); p.Note(x1 - 40, -d * 0.35, "unaza betoni me vrima", Side.Right); p.Note(x1 - 140, -d + 520, "niveli i ujit ≥ 50 cm nën taban", Side.Right); p.Note(X + c * 0.7, -d + 100, "zhavorr 20 cm", Side.Right); p.Note(E - 100, 350, "shkarkimi jashtë gropës, me matës", Side.Right); p.Note(200, 0, "tabani i gropës, pjerrësi 1% drejt kanalit", Side.Left); p.Below(500, 500 + a, X, x1); p.AtRight(-d, 0);
            }
        };
        yield return new()
        {
            Id = "G-06", Cat = Digs, Name = "Muri i bazamentit ngjitur me murin mbajtës", Words = "faqe e vetme kallëp hidroizolim torkret pilota diafragmë", Inputs = Of(Pile, Retain, Base),
            About = "Faqja e pilotave rrafshohet me beton të spërkatur, mbi të ngjitet hidroizolimi (i ngjitshëm nga betoni i freskët) dhe muri betonohet me kallëp nga një anë. Mes tyre nuk mbetet boshllëk.",
            Draw = (p, v) =>
            {
                double D = v["pd"], t = v["ut"], H = 1500, sh = 80, x = D + sh, dv = v["ud"], dh = v["uh"], k0 = x + 40 + dh + dv / 2, k1 = x + t - 25 - dh - dv / 2; p.SoilBox(-450, 0, 0, H); p.CutBox(0, 0, D, H); p.Edge((0, 0), (0, H)); p.Edge((D, 0), (D, H)); p.Break(0, 0, D, 0); p.Break(0, H, D, H); p.Fill(Layers.LeanFill, (D, 0), (x, 0), (x, H), (D, H)); p.Link(6, (D + sh / 2, 0), (D + sh / 2, H)); p.CutBox(x, 0, x + t, H); p.Edge((x, 0), (x, H)); p.Edge((x + t, 0), (x + t, H)); p.Break(x, 0, x + t, 0); p.Break(x, H, x + t, H); p.Skin((x + 3, 0), (x + 3, H));
                p.Bar(dv, (k0, 0), (k0, H)); p.Bar(dv, (k1, 0), (k1, H)); foreach (var q in new[] { x + 40 + dh / 2, x + t - 25 - dh / 2 }) p.EveryY(dh, v["uk"], 80, H - 40, q); for (double y = 80 + v["uk"]; y < H - 60; y += 2 * v["uk"]) p.Tie(8, k0, y + 14, k1, y + 14); Cage(p, v, 0, H);
                p.Note(D * 0.35, H * 0.75, Face(v), Side.Left); p.Note(-250, H * 0.5, "dheu", Side.Left); p.Note(D + sh * 0.3, H * 0.3, $"beton i spërkatur {F(sh)} cm me rrjetë Ø6/15", Side.Left); p.Note(x + 3, H * 0.9, "hidroizolim që ngjitet me betonin e freskët", Side.Right); p.Note(k1, H * 0.7, $"vertikale {Mesh(v, 'u')}", Side.Right); p.Note(x + t - 25 - dh / 2, H * 0.5, $"horizontale {MeshH(v, 'u')}", Side.Right); p.Note((k0 + k1) / 2, 80 + v["uk"] + 14, "lidhëse C Ø8, ≥ 4 copë/m²", Side.Right); p.Below(0, D, x, x + t);
            }
        };
        yield return new()
        {
            Id = "G-07", Cat = Digs, Name = "Skarpata e lirë dhe bankinat", Words = "pjerrësi gërmim i hapur berma shpat", Scale = 100, Inputs = new[] { Mm("gz", "Thellësia e gërmimit", 5000, 1000, 15000, 100), new Library.LibInput("gq", "Pjerrësia e skarpatës", "°", 45, 14, 90, 1), N("gy", "Bankina", 1, 0, 5), Mm("gc", "Bankina: gjerësia", 1000, 300, 5000, 100), Mm("gw", "Hapësira e punës", 800, 300, 3000, 100) },
            About = "Pjerrësia sipas raportit gjeologjik. Skarpata mbulohet me plastmas ose rrjetë kur mbetet e hapur; ngarkesat dhe makineritë ≥ 1–2 m larg buzës. Sipër kanal që uji të mos zbresë në skarpatë.",
            Draw = (p, v) =>
            {
                double H = v["gz"], a = v["gq"] * Math.PI / 180, bk = v["gc"], w = v["gw"], X = 3000; int n = v.Int("gy"); double h = H / (n + 1), r = v["gq"] > 89 ? 0 : h / Math.Tan(a); var top = new List<(double, double)> { (0, H), (X, H) }; double cx = X, cy = H; for (int i = 0; i <= n; i++) { cx += r; cy -= h; top.Add((cx, i == n ? 0 : cy)); if (i < n) { cx += bk; top.Add((cx, cy)); } }
                double xe = cx; top.Add((xe + w + 2500, 0)); var all = top.ToList(); all.Add((xe + w + 2500, -1000)); all.Add((0, -1000)); p.Soil(all.ToArray()); p.Edge(top.ToArray()); p.Break(0, -1000, 0, H); p.Break(xe + w + 2500, -1000, xe + w + 2500, 0);
                p.Lean(xe + w - 100, 0, xe + w + 2500, 100); p.CutBox(xe + w, 100, xe + w + 2500, 700); p.Edge((xe + w + 2500, 100), (xe + w, 100), (xe + w, 700), (xe + w + 2500, 700)); p.Hole((X - 1300, H), (X - 1200, H - 300), (X - 1000, H - 300), (X - 900, H)); p.Line(Layers.Membrane, 0.35, top.Skip(1).Take(top.Count - 2).Select(q => (q.Item1 + 60, q.Item2 + 60)).ToArray());
                p.Note(X - 1100, H - 150, "kanal për ujin e shiut", Side.Left); p.Note(X + r * 0.5 + 60, H - h * 0.5 + 60, "mbulesë kundër shiut (plastmas ose rrjetë)", Side.Right); p.Note(X * 0.3, H, "ngarkesa vetëm ≥ 1–2 m larg buzës", Side.Left); if (n > 0) p.Note(X + r + bk * 0.6, H - h, n == 1 ? $"bankina {F(bk)} cm" : $"{n} bankina nga {F(bk)} cm", Side.Right); p.Note(xe + w + 1500, 400, "pllaka e themelit", Side.Right); p.Note(xe + w * 0.5, 0, $"hapësira e punës {F(w)} cm", Side.Right); if (r > 0) p.Say(X + r * 0.32 - p.Mm(1), H - h * 0.75, $"{Num.F(v["gq"], "0")}°", HA.Center, 0, true); p.Below(top.Select(q => q.Item1).Skip(1).Take(top.Count - 2).Append(xe + w).Distinct().ToArray()); p.AtLeft(0, H);
            }
        };
        yield return new()
        {
            Id = "G-08", Cat = Digs, Name = "Lidhja e pllakës me murin mbajtës", Words = "radier pilotë puntim ankorim soletë fugë anësore", Inputs = Of(Pile, Retain, Raft),
            About = "Kur muri mbajtës nuk mban objektin, mes tij dhe pllakës lihet shtresë ndarëse 2 cm, që pllaka të ulet lirisht. Pllaka betonohet deri te muri dhe punon si puntelë poshtë.",
            Draw = (p, v) =>
            {
                double D = v["pd"], T = v["rh"], d = v["rd"], sh = 80, x = D + sh + 20, L = Math.Max(1200, T * 1.4), leg = Math.Min(T - 2 * Cf - 40, Math.Max(300, v.Leg(d))), a = x + Cf + d / 2; p.SoilBox(-350, -500, 0, T + 500); p.CutBox(0, -500, D, T + 500); p.Edge((0, -500), (0, T + 500)); p.Edge((D, -500), (D, T + 500)); p.Break(0, -500, D, -500); p.Break(0, T + 500, D, T + 500); p.Fill(Layers.LeanFill, (D, -150), (D + sh, -150), (D + sh, T + 500), (D, T + 500)); p.Foam(D + sh, -50, x, T); Cage(p, v, -500, T + 500);
                p.Lean(D, -150, x + L, -50); p.Lean(x, -50, x + L, 0); p.Skin((x + L, -50), (D + sh + 2, -50), (D + sh + 2, T + 500)); p.CutBox(x, 0, x + L, T); p.Edge((x + L, 0), (x, 0), (x, T), (x + L, T)); p.Break(x + L, -150, x + L, T); p.SoilBox(D, -500, x + L, -150); p.Bar(d, (x + L, Cf + d / 2), (a, Cf + d / 2), (a, Cf + d / 2 + leg)); p.Bar(d, (x + L, T - Cf - d / 2), (a + d + 4, T - Cf - d / 2), (a + d + 4, T - Cf - d / 2 - leg)); p.Every(d, v["rs"], a + 90, x + L - 40, Cf + d * 1.5 + 1); p.Every(d, v["rs"], a + 90, x + L - 40, T - Cf - d * 1.5 - 1);
                p.Note(D + sh + 10, T * 0.6, "shtresë ndarëse 2 cm", Side.Left); p.Note(D + sh * 0.5, T + 350, "beton i spërkatur, faqe e rrafshët", Side.Left); p.Note(D * 0.5, T + 200, Face(v), Side.Left); p.Note(D + sh + 2, T + 420, "hidroizolimi vazhdon te muri", Side.Right); p.Note(x + L * 0.7, T - Cf - d / 2, $"rrjeta e sipërme {Mesh(v, 'r')}", Side.Right); p.Note(x + L * 0.7, Cf + d / 2, $"rrjeta e poshtme {Mesh(v, 'r')}", Side.Right); p.Note(x + L * 0.5, -100, "beton i varfër 10 cm", Side.Right); p.Below(0, D, x); p.AtRight(0, T);
            }
        };
        yield return new()
        {
            Id = "G-09", Cat = Digs, Name = "Koka e ankorës te berlinezi ose palankola", Words = "ankerë kavo waler HEB dërrasa profile çeliku", Inputs = Of(new Library.LibInput("gp", "Muri", "", 0, 0, 1, 1) { Options = new[] { ("profile me dërrasa", 0.0), ("palankola", 1.0) } }, Mm("gi", "Lartësia e profilit", 200, 100, 1000, 10), Mm("gj", "Dërrasat: trashësia", 80, 40, 250, 10), Anchor),
            About = "Trau shpërndarës me dy profile U kalon forcën e ankorës te çdo profil. Dërrasat vihen gjatë gërmimit, jo më shumë se 1 m lartësi e hapur, dhe boshllëku pas tyre mbushet menjëherë.",
            Draw = (p, v) =>
            {
                double H = v["gi"], t = Math.Min(v["gj"], H * 0.7), Y = 900, tf = Math.Clamp(H * 0.07, 10, 25), xf = H - tf; bool sheet = v.Int("gp") == 1; double soil = sheet ? H - 12 : xf - 5 - t; p.SoilBox(-900, -Y, soil, Y);
                if (sheet) { p.SteelBox(H - 12, -Y, H, Y); p.Hide((0, -Y), (0, Y)); p.Hide((12, -Y), (12, Y)); }
                else { p.Fill(Layers.InsulationFill, (soil, -Y), (soil + t, -Y), (soil + t, Y), (soil, Y)); p.Thin((soil, -Y), (soil, Y)); p.Thin((soil + t, -Y), (soil + t, Y)); for (double y = -Y; y <= Y + 1; y += 225) p.Thin((soil, y), (soil + t, y)); p.SteelBox(xf, -Y, H, Y); p.Hide((0, -Y), (0, Y)); p.Hide((tf, -Y), (tf, Y)); }
                AnchorHead(p, v, H); p.Note(sheet ? H - 6 : soil + t * 0.5, Y * 0.72, sheet ? "palankola çeliku" : $"dërrasa C24, t {F(t)} cm", Side.Left); p.Note(H - tf / 2, -Y * 0.62, sheet ? "bashkimi i palankolave te boshti" : $"profil HEB, h {F(H)} cm", Side.Right); p.Note(-600, Y * 0.4, "dheu që mbahet, i mbushur pas murit", Side.Left); p.Below(0, H, H + 220);
            }
        };
        yield return new()
        {
            Id = "G-10", Cat = Digs, Name = "Koka e gozhdës dhe betoni i spërkatur", Words = "soil nail gozhdim torkret shpat", Scale = 10, Inputs = new[] { Mm("gm", "Betoni i spërkatur: trashësia", 150, 80, 300, 10), new Library.LibInput("ga", "Pjerrësia e gozhdës", "°", 15, 5, 30, 1), Mm("gu", "Gozhda: gjatësia", 4000, 2000, 20000, 500), Mm("gg", "Hapi i gozhdëve", 1500, 800, 2500, 50) },
            About = "Shpimi, gozhda me qendërzues dhe injeksioni nga fundi; pastaj shtresa e parë me rrjetë, pllaka me dado dhe shtresa e dytë. Pas betonit shirita drenazhi. Çdo shkallë gërmimi 1–1.5 m.",
            Draw = (p, v) =>
            {
                double t = v["gm"], a = v["ga"] * Math.PI / 180, Y = 480, c = Math.Cos(a), s = Math.Sin(a), l = -650 / c; (double, double) A(double u, double q) => (u * c - q * s, -10 + u * s + q * c); p.SoilBox(-650, -Y, 0, Y); p.CutBox(0, -Y, t, Y); p.Edge((0, -Y), (0, Y)); p.Edge((t, -Y), (t, Y)); p.Break(0, -Y, t, -Y); p.Break(0, Y, t, Y);
                p.Fill(Layers.LeanFill, A(l, -50), A(0, -50), A(0, 50), A(l, 50)); p.Thin(A(l, -50), A(0, -50)); p.Thin(A(l, 50), A(0, 50)); foreach (double x in new[] { 30.0, t - 30 }) { p.Bar(6, (x, -Y), (x, Y)); p.EveryY(6, 150, -Y + 50, Y - 20, x + (x < t / 2 ? 7 : -7)); } foreach (int q in new[] { -1, 1 }) p.Dot(12, 45, q * 90); double ye = t * Math.Tan(a) - 10;
                p.Bar(25, A(l, 0), A((t + 95) / c, 0)); p.SteelBox(t, ye - 100, t + 20, ye + 100); p.Steel(A((t + 24) / c, -26), A((t + 58) / c, -26), A((t + 58) / c, 26), A((t + 24) / c, 26));
                p.Note(-400, A(-400 / c, 40).Item2, "vrima e mbushur me injeksion çimentoje", Side.Left); p.Note(-250, A(-250 / c, 0).Item2, $"gozhdë Ø25, L {F(v["gu"])} cm, çdo {F(v["gg"])}×{F(v["gg"])} cm, {Num.F(v["ga"], "0")}°", Side.Left); p.Note(t + 10, ye + 90, "pllakë 200×200×20 me dado", Side.Right); p.Note(t - 30, Y * 0.72, "dy rrjeta Ø6/15 (Q188)", Side.Right); p.Note(t * 0.5, -Y * 0.6, $"beton i spërkatur C25/30, {F(t)} cm në dy shtresa", Side.Right); p.Note(45, -90, "2Ø12 çdo drejtim pas pllakës", Side.Right); p.Note(-500, Y * 0.75, "dheu natyror", Side.Left); p.Below(0, t);
            }
        };
        yield return new()
        {
            Id = "G-11", Cat = Digs, Name = "Betoni i spërkatur mes pilotave (plan)", Words = "torkret pilota me hapësirë rrjetë", Inputs = Of(Pile, Mm("gx", "Hapi i pilotave", 900, 400, 3000, 10)),
            About = "Dheu mes pilotave me hapësirë mbahet nga betoni i spërkatur me rrjetë, i lidhur te pilotat me shufra të shpuara. Vihet menjëherë pas çdo shkalle gërmimi, me tuba që uji të dalë.",
            Draw = (p, v) =>
            {
                double D = v["pd"], r = D / 2, e = Math.Max(v["gx"], D + 100), t = 100, y0 = -0.25 * r, y1 = y0 - t, x0 = Math.Sqrt(r * r - y0 * y0), xb = Math.Sqrt(r * r - y1 * y1), k = r - 75 - v["ps"] - v["pb"] / 2, q = r - 75 - v["ps"] / 2, top = r + 300; int n = v.Int("pn"); double th = Math.Asin(0.25);
                (double, double)[] Arc(double cx, double a0, double a1) => Enumerable.Range(0, 25).Select(i => a0 + (a1 - a0) * i / 24).Select(a => (cx + r * Math.Cos(a), r * Math.Sin(a))).ToArray();
                p.Soil(new (double, double)[] { (0, top) }.Concat(Arc(0, Math.PI / 2, -th)).Concat(Arc(e, Math.PI + th, Math.PI / 2)).Append((e, top)).ToArray()); p.Soil(new (double, double)[] { (-r - 250, top), (0, top) }.Concat(Arc(0, Math.PI / 2, Math.PI + th)).Append((-r - 250, y0)).ToArray()); p.Soil(new (double, double)[] { (e + r + 250, top), (e, top) }.Concat(Arc(e, Math.PI / 2, -th)).Append((e + r + 250, y0)).ToArray());
                p.Cut((x0, y0), (e - x0, y0), (e - xb, y1), (xb, y1)); p.Edge((x0, y0), (e - x0, y0)); p.Edge((xb, y1), (e - xb, y1)); p.Cut((-r - 250, y0), (-x0, y0), (-xb, y1), (-r - 250, y1)); p.Edge((-r - 250, y0), (-x0, y0)); p.Edge((-r - 250, y1), (-xb, y1)); p.Cut((e + r + 250, y0), (e + x0, y0), (e + xb, y1), (e + r + 250, y1)); p.Edge((e + r + 250, y0), (e + x0, y0)); p.Edge((e + r + 250, y1), (e + xb, y1)); p.Break(-r - 250, y1, -r - 250, top); p.Break(e + r + 250, y1, e + r + 250, top);
                foreach (double cx in new[] { 0, e }) { p.Disc(cx, 0, D, Layers.ConcreteFill); p.Ring(cx, 0, D); p.Line(Layers.Stirrup, 0.35, Enumerable.Range(0, 49).Select(a => (cx + q * Math.Cos(a * Math.PI / 24), q * Math.Sin(a * Math.PI / 24))).ToArray()); for (int a = 0; a < n; a++) p.Dot(v["pb"], cx + k * Math.Cos((a * 360.0 / n + 90) * Math.PI / 180), k * Math.Sin((a * 360.0 / n + 90) * Math.PI / 180)); }
                double ym = (y0 + y1) / 2; p.Bar(6, (xb + 10, ym), (e - xb - 10, ym)); p.Every(6, 150, xb + 60, e - xb - 40, ym + 7); foreach (var (s, cx) in new[] { (1, 0.0), (-1, e) }) p.Bar(12, (cx + s * (x0 - 110), ym - 12), (cx + s * (x0 + Math.Min(180, (e - 2 * x0) * 0.35)), ym - 12));
                p.Axis(-r - 350, 0, e + r + 350, 0); p.Note(e + k * 0.7, k * 0.7, $"pilota {n}Ø{v["pb"]}, spirale Ø{v["ps"]}/{F(v["pk"])}", Side.Right); p.Note(e * 0.5, r + 150, "dheu që mbahet", Side.Left); p.Note(e * 0.5 + 40, y1 + 20, $"beton i spërkatur {F(t)} cm, rrjetë Ø6/15", Side.Right); p.Note(e - x0 + 40, ym - 12, "shufra Ø12/50 të shpuara 10 cm në pilotë", Side.Right); p.Note(e * 0.5 - 60, y1, "tub Ø50 për ujin, çdo 2–3 m", Side.Left); p.Below(0, e);
            }
        };
    }

    static IEnumerable<DetailEntry> StairDetails()
    {
        // shkallarët mbi vijën e poshtme të pjerrët: kthen konturën sipër nga (x0, y0) lart
        static List<(double X, double Y)> Steps(double x0, double y0, double g, double r, int n) { var l = new List<(double, double)>(); double x = x0, y = y0; for (int i = 0; i < n; i++) { l.Add((x, y)); y += r; l.Add((x, y)); x += g; } l.Add((x, y)); return l; }
        static string S(DetailValues v) => $"Ø{v["hd"]}/{F(v["hs"])}";
        yield return new()
        {
            Id = "H-01", Cat = Stairs, Name = "Këmba e shkallës", Words = "nisja krahu soletë pllakë prije", Inputs = Of(Stair, Mm("sh", "Soleta: trashësia", 200, 100, 800, 10)),
            About = "Shufrat e poshtme të krahut hyjnë në soletë lbd; sipër vihet shtesë mbi nisjen, që nyja të mos çahet. Shkallari i parë i njëjtë me të tjerët pas shtresave.",
            Draw = (p, v) =>
            {
                double t = v["ht"], r = v["hr"], g = v["hg"], d = v["hd"], h = v["sh"], a = Math.Atan2(r, g), c = Math.Cos(a), s = Math.Sin(a), E = 900; int n = 4; double lb = v.Anchor(d); double B(double x) => (x - 0) * r / g - t / c; double xb = t / c * g / r; // vija e poshtme takon faqen e sipërme të soletës
                var st = Steps(0, 0, g, r, n); double xe = n * g, L = Math.Max(xe, xb) + 0; var poly = new List<(double, double)> { (-E, -h), (L + 250, -h), (L + 250, 0), (xb, 0), (xe, B(xe)), (xe, n * r) }; for (int i = st.Count - 1; i >= 0; i--) poly.Add(st[i]); poly.Add((-E, 0)); if (xb >= xe) { poly = new() { (-E, -h), (xe + 250, -h), (xe + 250, 0), (xe, 0), (xe, n * r) }; for (int i = st.Count - 1; i >= 0; i--) poly.Add(st[i]); poly.Add((-E, 0)); }
                p.Cut(poly.ToArray()); double xr = xb < xe ? L + 250 : xe + 250; p.Edge((-E, -h), (xr, -h)); p.Edge(new[] { (-E, 0.0) }.Concat(st).ToArray()); if (xb < xe) p.Edge((xr, 0), (xb, 0), (xe, B(xe))); p.Break(-E, -h, -E, 0); p.Break(xr, -h, xr, 0); p.Break(xe, Math.Max(0, B(xe)), xe, n * r);
                double k = (25 + d / 2) / c; double Y(double x) => B(x) + k; double xs = (-h + 25 + d / 2 - Y(0)) * g / r; double y0 = -h + 25 + d / 2; if (Y(xe) > y0) p.Bar(d, (xs - Math.Max(300, lb), y0), (xs, y0), (xe, Y(xe))); double T(double x) => x * r / g - (25 + d / 2) / c; double yt = -25 - d / 2, xt = (yt + (25 + d / 2) / c) * g / r; double run = 1200 * c; p.Bar(d, (Math.Max(-E + 40, xt - 700), yt), (xt, yt), (Math.Min(xe - 10, xt + run), T(Math.Min(xe - 10, xt + run))));
                for (double x = g * 0.6; x < xe - 20; x += 200 * c) if (Y(x) > -h + 40) p.Dot(8, x, Y(x) + (d / 2 + 5) / c); for (double x = g * 0.6; x < xe - 20; x += 250 * c) p.Dot(8, x, T(x) - (d / 2 + 5) / c); p.Bar(10, (-E, -h + 30), (xr, -h + 30));
                p.Note(xe * 0.8, Y(xe * 0.8), $"poshtë {S(v)}, hyn në soletë {F(Math.Max(300, lb))} cm", Side.Right); p.Note(xe * 0.55, T(xe * 0.55), $"sipër {S(v)}: 120 cm në krah + 70 cm në soletë", Side.Left); p.Note(xe * 0.9, T(xe * 0.9) - 10, "shpërndarëse Ø8/20 poshtë, Ø8/25 sipër", Side.Right); p.Note(-E * 0.6, -h + 30, "rrjeta e soletës", Side.Left); p.Note(xe * 0.7, (Y(xe * 0.7) + T(xe * 0.7)) / 2, $"trashësia e krahut {F(t)} cm pingul", Side.Right); p.Dim((n - 1) * g, n * r, n * g, n * r, 4, F(g)); p.Dim(0, 0, 0, r, 4, F(r)); p.AtLeft(-h, 0);
            }
        };
        yield return new()
        {
            Id = "H-02", Cat = Stairs, Name = "Nyja krah–sheshpushim (poshtë krahut që ngjitet)", Words = "pushim thyerje e brendshme kryqëzim", Inputs = Stair,
            About = "Te cepi i brendshëm shufrat nuk ndjekin thyerjen: kryqëzohen dhe secila ankorohet te faqja përballë. Një shufër e thyer aty do ta shpërthente mbulesën (EC2 8.3).",
            Draw = (p, v) =>
            {
                double t = v["ht"], r = v["hr"], g = v["hg"], d = v["hd"], a = Math.Atan2(r, g), c = Math.Cos(a); int n = 3; double P = 1100, lb = v.Anchor(d), x0 = -n * g, k = 25 + d / 2; double B(double x) => x * r / g - t / c + r * 0 + (t - t * 0) * 0; double xi = (-t + t / c) * g / r; // sheshpushimi: sipër 0, poshtë -t
                var st = new List<(double, double)>(); double x = x0, y = -n * r; for (int i = 0; i < n; i++) { st.Add((x, y)); y += r; st.Add((x, y)); x += g; } st.Add((0, 0)); double off = -r; double Bt(double q) => q * r / g + off - t / c + r; var poly = new List<(double, double)>(st) { (P, 0), (P, -t), (xi, -t), (x0, B(x0)) }; p.Cut(poly.ToArray()); p.Edge(st.Append((P, 0.0)).ToArray()); p.Edge((x0, B(x0)), (xi, -t), (P, -t)); p.Break(P, -t, P, 0); p.Break(x0, B(x0), x0, -n * r); _ = Bt(0);
                double Yb(double q) => B(q) + k / c; double Yt(double q) => q * r / g - k / c; double e = Math.Min(P - 60, lb + 100); double qx = (-k + k / c + 0) * g / r; double s1 = Math.Min(P - 80, qx + 0); _ = s1; double up = (-k + t / c - k / c) * g / r; p.Bar(d, (x0, Yb(x0)), (up, -k), (up + Math.Max(450, lb), -k)); double dn = (-t + k + k / c) * g / r; p.Bar(d, (P, -t + k), (dn, -t + k), (dn - Math.Max(300, lb * 0.6) * c, Yt(dn - Math.Max(300, lb * 0.6) * c))); p.Bar(d, (x0, Yt(x0)), (-k * 0.3, -k - d - 5), (Math.Min(P - 60, e + 200), -k - d - 5));
                for (double q = x0 + 100; q < -60; q += 200 * c) p.Dot(8, q, Yb(q) + (d / 2 + 5) / c); for (double q = xi + 250; q < P - 50; q += 200) p.Dot(8, q, -t + k + d / 2 + 5); p.Note(x0 * 0.6, Yb(x0 * 0.6), $"poshtë krahut {S(v)}, shkon te faqja e sipërme + {F(Math.Max(450, lb))} cm", Side.Left); p.Note(P * 0.7, -t + k, $"poshtë sheshpushimit {S(v)}, shkon te faqja e sipërme e krahut", Side.Right); p.Note(P * 0.5, -k - d - 5, $"sipër {S(v)}", Side.Right); p.Note(xi, -t, "cepi i brendshëm: asnjë shufër e thyer", Side.Right); p.Note(x0 * 0.75, Yb(x0 * 0.75) + 12, "shpërndarëse Ø8/20", Side.Left); p.AtRight(-t, 0);
            }
        };
        yield return new()
        {
            Id = "H-03", Cat = Stairs, Name = "Koka e shkallës te soleta", Words = "mbërritja tra kati sipër", Inputs = Of(Stair, Mm("sh", "Soleta: trashësia", 200, 100, 800, 10), Mm("kb", "Trau: gjerësia", 300, 150, 1000), Mm("bh", "Trau: lartësia h", 500, 200, 2000), Dia("bd", "Ø traut", 16), St("bs", "Ø stafës së traut")),
            About = "Krahu mbështetet te trau i katit: shufrat e poshtme hyjnë brenda stafave të traut, sipër shtesa vazhdon në soletë 0.25 e hapësirës.",
            Draw = (p, v) =>
            {
                double t = v["ht"], r = v["hr"], g = v["hg"], d = v["hd"], h = v["sh"], b = v["kb"], H = Math.Max(v["bh"], h + 100), a = Math.Atan2(r, g), c = Math.Cos(a), P = 1000, k = 25 + d / 2; int n = 3; double x0 = -n * g; double B(double x) => (x + g) * r / g - r - t / c + 0; double yb0 = Math.Min(B(0), -60); var st = new List<(double, double)>(); double x = x0, y = -(n + 0) * r; for (int i = 0; i < n; i++) { st.Add((x, y)); y += r; st.Add((x, y)); x += g; } st.Add((0, 0)); double bot = Math.Min(-H, yb0 - 60);
                var poly = new List<(double, double)>(st) { (b + P, 0), (b + P, -h), (b, -h), (b, bot), (0, bot), (0, yb0), (x0, B(x0)) }; p.Cut(poly.ToArray()); p.Edge(st.Append((b + P, 0.0)).ToArray()); p.Edge((x0, B(x0)), (0, yb0), (0, bot), (b, bot), (b, -h), (b + P, -h)); p.Break(b + P, -h, b + P, 0); p.Break(x0, B(x0), x0, -n * r); double Yb(double q) => B(q) + k / c; double Yt(double q) => q * r / g - k / c;
                p.Bar(d, (x0, Yb(x0)), (0, Yb(0)), (b - 45, Yb(0)), (b - 45, Yb(0) + 120)); double xt = (-k + k / c) * g / r; double run = Math.Min(-x0 - 20, 1000 * c); p.Bar(d, (-run, Yt(-run)), (xt, -k), (Math.Min(b + P - 40, b + 700), -k)); double ds = v["bs"], bd = v["bd"]; p.Hoop(ds, 30 + ds / 2, bot + 30 + ds / 2, b - 30 - ds / 2, -k - d / 2 - ds / 2 - 2); p.Dots(bd, 3, 30 + ds + bd / 2, bot + 30 + ds + bd / 2, b - 30 - ds - bd / 2, bot + 30 + ds + bd / 2); p.Dots(bd, 3, 30 + ds + bd / 2, -k - d / 2 - ds - 2 - bd / 2, b - 30 - ds - bd / 2, -k - d / 2 - ds - 2 - bd / 2); p.Bar(10, (b + P, -h + 30), (b - 45, -h + 30));
                for (double q = x0 + 100; q < -40; q += 200 * c) p.Dot(8, q, Yb(q) + (d / 2 + 5) / c); p.Note(x0 * 0.6, Yb(x0 * 0.6), $"poshtë {S(v)}, brenda stafave të traut", Side.Left); p.Note(b + P * 0.5, -k, $"sipër {S(v)}, 70 cm në soletë", Side.Right); p.Note(b - 34, bot * 0.7, $"stafat e traut Ø{ds}", Side.Right); p.Note(x0 * 0.75, Yb(x0 * 0.75) + 12, "shpërndarëse Ø8/20", Side.Left); p.Note(b + P * 0.6, -h + 30, "rrjeta e soletës", Side.Right); p.Below(0, b); p.AtRight(-h, 0);
            }
        };
        yield return new()
        {
            Id = "H-04", Cat = Stairs, Name = "Sheshpushimi te muri", Words = "pushim prije box mur mbështetje", Inputs = Of(Stair, Wall),
            About = "Muri betonohet i pari: lihen prije me kthesë në kuti (box) ose shufra të shpuara me rrëshirë. Shtresa e sipërme lidhet me l0.",
            Draw = (p, v) =>
            {
                double t = v["ht"], w = v["wt"], d = v["hd"], dv = v["wd"], dh = v["wh"], L = 1200, U = 500, k = 25 + d / 2, l0 = v.Lap(d); p.Cut((0, -t - U), (w, -t - U), (w, -t), (w + L, -t), (w + L, 0), (w, 0), (w, U), (0, U)); p.Edge((0, -t - U), (0, U)); p.Edge((w, -t - U), (w, -t), (w + L, -t)); p.Edge((w, U), (w, 0), (w + L, 0)); p.Break(0, -t - U, w, -t - U); p.Break(0, U, w, U); p.Break(w + L, -t, w + L, 0); p.Joint(w, -t, w, 0);
                double x = Cw + dh + dv + 6, q = Math.Min(L - 80, l0); foreach (var (y, s) in new[] { (-k, -1), (-t + k, 1) }) { p.Bar(d, (x, y + s * Math.Min(150, t - 2 * k)), (x, y), (w + q, y)); p.Bar(d, (w + 30, y + s * (d + 4)), (w + L, y + s * (d + 4))); } foreach (var z in new[] { Cw + dh + dv / 2, w - Cw - dh - dv / 2 }) p.Bar(dv, (z, -t - U), (z, U)); foreach (var z in new[] { Cw + dh / 2, w - Cw - dh / 2 }) p.EveryY(dh, v["wk"], -t - U + 60, U - 40, z); for (double z = w + 120; z < w + L - 40; z += 200) { p.Dot(8, z, -t + k + 2 * d + 6); p.Dot(8, z, -k - 2 * d - 6); }
                p.Note(w + q * 0.5, -k, $"prijet {S(v)} me kthesë, l0 = {F(l0)} cm", Side.Right); p.Note(w + L * 0.85, -k - d - 4, $"sipër sheshpushimit {S(v)}", Side.Right); p.Note(w + L * 0.85, -t + k + d + 4, $"poshtë sheshpushimit {S(v)}", Side.Right); p.Note(w, -t * 0.55, "kuti (box) prijesh ose Ø të shpuara me rrëshirë", Side.Left); p.Note(Cw + dh + dv / 2, U * 0.6, $"vertikale {Mesh(v, 'w')}", Side.Left); p.Below(0, w); p.AtRight(-t, 0);
            }
        };
        yield return new()
        {
            Id = "H-05", Cat = Stairs, Name = "Shkallarët: shtresat dhe përmasat", Words = "lartësi thellësi 2h+b mermer", Scale = 10, Inputs = Some(Stair, "ht", "hr", "hg"),
            About = "Rregulli i hapit: 2h + b = 60–65 cm. Të gjithë shkallarët e një krahu janë të njëjtë pas shtresave; në beton i pari dhe i fundit korrigjohen me trashësinë e dyshemesë.",
            Draw = (p, v) =>
            {
                double t = v["ht"], r = v["hr"], g = v["hg"], c = Math.Cos(Math.Atan2(r, g)); int n = 3; var st = Steps(0, 0, g, r, n); double xe = n * g; double B(double x) => x * r / g - t / c; var poly = st.ToList(); poly.Add((xe, B(xe))); poly.Add((0, B(0))); p.Cut(poly.ToArray()); p.Edge(st.ToArray()); p.Edge((0, B(0)), (xe, B(xe))); p.Break(0, B(0), 0, 0); p.Break(xe, B(xe), xe, n * r);
                for (int i = 0; i < n; i++) { double x = i * g, y = (i + 1) * r; p.Fill(Layers.LeanFill, (x, y), (x + g, y), (x + g, y + 20), (x, y + 20)); p.Fill(Layers.PlanCut, (x - 45, y + 20), (x + g - (i < n - 1 ? 20 : 0), y + 20), (x + g - (i < n - 1 ? 20 : 0), y + 50), (x - 45, y + 50)); p.Fill(Layers.PlanCut, (x - 25, y - r + (i == 0 ? 0 : 50)), (x - 5, y - r + (i == 0 ? 0 : 50)), (x - 5, y + 20), (x - 25, y + 20)); }
                p.Note(1.5 * g, 2 * r + 35, "shkelëse 3 cm", Side.Left); p.Note(1.7 * g, 2 * r + 10, "llaç 2 cm", Side.Right); p.Note(g - 15, 1.6 * r, "ballore 2 cm", Side.Left); p.Note(xe * 0.8, B(xe * 0.8), $"krahu {F(t)} cm pingul me pjerrësinë", Side.Right); p.Note(2 * g - 45, 3 * r + 35, "hunda 2–3 cm, shirit kundër rrëshqitjes", Side.Left); p.Dim(g, r, 2 * g, r, -4, "b = " + F(g)); p.Dim(2 * g + 90, 2 * r, 2 * g + 90, 3 * r, 0, F(r)); p.Say(xe * 0.35, B(xe * 0.35) - p.Mm(5), $"2h + b = {F(2 * r + g)} cm", HA.Left, 0, true);
            }
        };
    }
}
