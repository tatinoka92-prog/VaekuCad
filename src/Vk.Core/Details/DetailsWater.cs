using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Details;

/// <summary>Hidroizolimi, fugat, pishina, rampa dhe detajet e përgjithshme.</summary>
public static partial class DetailCatalog
{
    static IEnumerable<DetailEntry> WaterDetails()
    {
        yield return new()
        {
            Id = "W-01", Cat = Water, Name = "Shiriti ujëndalës mur–pllakë", Words = "waterstop fugë PVC bentonit", Scale = 10, Inputs = Of(Base, Some(Raft, "rd", "rs")),
            About = "Shiriti PVC 24 cm vihet gjysma në pllakë, gjysma në mur, i lidhur me rrjetën çdo 25 cm; bashkimet saldohen. Alternativë: shirit bentoniti i fryrë, ≥ 8 cm nga faqja.",
            Draw = (p, v) =>
            {
                double t = v["ut"], dv = v["ud"], dh = v["uh"], T = 420, E = 380, U = 480, k0 = 40 + dh + dv / 2, k1 = t - 25 - dh - dv / 2, d = v["rd"]; p.Cut((-E * 0.5, 0), (t + E, 0), (t + E, T), (t, T), (t, T + U), (0, T + U), (0, T), (-E * 0.5, T)); p.Edge((-E * 0.5, 0), (-E * 0.5, T), (0, T), (0, T + U)); p.Edge((t + E, T), (t, T), (t, T + U)); p.Break(-E * 0.5, 0, t + E, 0); p.Break(t + E, 0, t + E, T); p.Break(0, T + U, t, T + U); p.Bar(d, (t + E, T - Cf - d / 2), (-E * 0.5 + 60, T - Cf - d / 2), (-E * 0.5 + 60, 30)); p.Every(d, v["rs"], -60, t + E - 30, T - Cf - 1.5 * d - 1);
                foreach (var k in new[] { k0, k1 }) p.Bar(dv, (k, 0), (k, T + U)); foreach (var x in new[] { 40 + dh / 2, t - 25 - dh / 2 }) p.EveryY(dh, v["uk"], T + 90, T + U - 30, x); p.Joint(0, T, t, T); p.Stop(t / 2, T, 240); p.Skin((-E * 0.5 - 5, 0), (-E * 0.5 - 5, T + 5), (-52, T + 5), (-4, T + 55), (-4, T + U)); p.Fill(Layers.LeanFill, (-50, T), (0, T), (0, T + 50)); p.Link(6, (t / 2 - 18, T + 100), (k0 + dv / 2, T + 160)); p.Link(6, (t / 2 + 18, T + 100), (k1 - dv / 2, T + 160));
                p.Note(t / 2, T + 70, "shirit PVC 24 cm me bulba, gjysma në pllakë", Side.Right); p.Note(t * 0.62, T, "fuga e betonimit, e larë me presion", Side.Right); p.Note(t / 2 + 60, T + 135, "lidhet me tel te vertikalet çdo 25 cm", Side.Right); p.Note(-25, T + 15, "fileto 5×5 cm", Side.Left); p.Note(-4, T + U * 0.6, "hidroizolimi nga jashtë", Side.Left); p.Note(k1, T + U * 0.8, $"vertikale {Mesh(v, 'u')}", Side.Right); p.Note(t + E * 0.6, T - Cf - d / 2, $"rrjeta e pllakës {Mesh(v, 'r')}", Side.Right); p.Dim(t / 2 + 45, T, t / 2 + 45, T + 120, 0, "12"); p.Above(0, t);
            }
        };
        yield return new()
        {
            Id = "W-02", Cat = Water, Name = "Fuga e dilatacionit në soletë", Words = "bymim zgjerim mbulesë profil", Scale = 10, Inputs = Of(Slab, Mm("ka", "Fuga: gjerësia", 30, 10, 200, 5), Mm("kb", "Trau: gjerësia", 250, 150, 800), Mm("kh", "Trau: lartësia", 450, 200, 1200)),
            About = "Fuga pret gjithë strukturën mbi themel. Mbushet me material të ngjeshshëm; sipër profil që lëviz, poshtë shirit elastik. Gjerësia sizmike llogaritet nga zhvendosjet (EC8 4.4.2.7).",
            Draw = (p, v) =>
            {
                double h = v["sh"], a = v["ka"], b = v["kb"], H = Math.Max(v["kh"], h + 80), d = v["sd"], L = 450; foreach (int s in new[] { -1, 1 }) { (double, double) Q(double x, double y) => (s * (a / 2 + x), y); p.Cut(Q(0, h), Q(0, h - H), Q(b, h - H), Q(b, 0), Q(b + L, 0), Q(b + L, h)); p.Edge(Q(b + L, h), Q(0, h), Q(0, h - H), Q(b, h - H), Q(b, 0), Q(b + L, 0)); var (bx, by) = Q(b + L, 0); p.Break(bx, by, bx, h); double x0 = Math.Min(s * (a / 2 + 34), s * (a / 2 + b - 34)), x1 = Math.Max(s * (a / 2 + 34), s * (a / 2 + b - 34)); p.Hoop(8, x0, h - H + 34, x1, h - Cs - d - 6); p.Dots(16, 3, x0 + 14, h - H + 48, x1 - 14, h - H + 48); p.Dots(16, 3, x0 + 14, h - Cs - d - 20, x1 - 14, h - Cs - d - 20); p.Bar(d, Q(b + L, h - Cs - d / 2), Q(46, h - Cs - d / 2), Q(46, h - Cs - d / 2 - 180)); p.Bar(d, Q(b + L, Cs + d / 2), Q(46, Cs + d / 2)); }
                p.Foam(-a / 2, h - H, a / 2, h - 35); p.Steel((-a / 2 - 70, h), (a / 2 + 70, h), (a / 2 + 70, h + 6), (-a / 2 - 70, h + 6)); foreach (int s in new[] { -1, 1 }) p.SteelBox(s * (a / 2 + 45) - 3, h - 45, s * (a / 2 + 45) + 3, h); p.Skin((-a / 2 - 60, h - H - 4), (-a / 2, h - H - 4), (0, h - H + 14), (a / 2, h - H - 4), (a / 2 + 60, h - H - 4));
                p.Note(a / 2 + 50, h + 3, "profil mbulesë që lëviz, i fiksuar nga një anë", Side.Right); p.Note(0, h * 0.4, "mbushje e ngjeshshme (EPS, lesh guri)", Side.Left); p.Note(a / 2 + 40, h - H - 4, "shirit elastik poshtë", Side.Right); p.Note(a / 2 + b + L * 0.6, h - Cs - d / 2, $"rrjeta {SMesh(v)} mbyllet te secila anë", Side.Right); p.Note(-a / 2 - b * 0.5, h - H + 34, "dy trarë të ndarë, çdo anë punon vetë", Side.Left); p.Dim(-a / 2, h - H, a / 2, h - H, -7, F(a)); p.AtLeft(0, h);
            }
        };
        yield return new()
        {
            Id = "W-03", Cat = Water, Name = "Kalimi i tubit nëpër murin e bazamentit", Words = "tub depërtim fllanxhë link seal", Scale = 10, Inputs = Of(Base, Mm("ka", "Tubi: diametri", 160, 50, 500, 10)),
            About = "Këllëfi me fllanxhë betonohet bashkë me murin. Mes këllëfit dhe tubit unazë gome që shtrëngohet me bulona; hidroizolimi ngjitet te fllanxha.",
            Draw = (p, v) =>
            {
                double t = v["ut"], D = v["ka"], R = D / 2 + 45, dv = v["ud"], dh = v["uh"], H = R + 420; p.SoilBox(-260, -H, -8, H); p.CutBox(0, -H, t, -R); p.CutBox(0, R, t, H); foreach (int s in new[] { -1, 1 }) p.Edge((0, s * H), (0, s * R), (t, s * R), (t, s * H)); p.Break(0, -H, t, -H); p.Break(0, H, t, H); foreach (int s in new[] { -1, 1 }) { p.SteelBox(-2, s * (R - 3) - 3, t, s * (R - 3) + 3); p.SteelBox(t / 2 - 4, Math.Min(s * R, s * (R + 90)), t / 2 + 4, Math.Max(s * R, s * (R + 90))); p.SteelBox(-250, s * (D / 2 - 4) - 4, t + 250, s * (D / 2 - 4) + 4); p.Fill(Layers.PlanCut, (30, s * (D / 2)), (90, s * (D / 2)), (90, s * (R - 6)), (30, s * (R - 6))); p.Skin((-4, s * H), (-4, s * (R + 4)), (30, s * (R - 9)));
                    double y0 = s * (R + 35); foreach (var x in new[] { 40 + dh + dv / 2, t - 25 - dh - dv / 2 }) p.Bar(dv, (x, s * H), (x, y0)); foreach (var x in new[] { 40 + dh / 2, t - 25 - dh / 2 }) { p.Dot(dh, x, s * (R + 60)); p.Dot(dh, x, s * (R + 60 + v["uk"])); } }
                p.Axis(-280, 0, t + 280, 0); p.Note(t / 2, R + 70, "këllëf çeliku me fllanxhë, i betonuar me murin", Side.Right); p.Note(60, D / 2 + 20, "unazë gome që shtrëngohet me bulona", Side.Right); p.Note(t + 180, -D / 2 + 4, $"tubi Ø{F(D)} cm", Side.Right); p.Note(-4, R + 200, "hidroizolimi ngjitet te këllëfi me rripa butili", Side.Left); p.Note(t - 25 - dh / 2, -R - 60, "2+2 shufra shtesë rreth vrimës", Side.Right); p.Note(-200, H * 0.4, "dheu", Side.Left); p.Below(0, t); p.AtLeft(-R, R);
            }
        };
        yield return new()
        {
            Id = "W-04", Cat = Water, Name = "Hidroizolimi i tarracës te parapeti", Words = "tarracë pjerrësi izolim termik kaldaja", Scale = 10, Inputs = Of(Slab, Mm("ka", "Izolimi termik", 100, 40, 300, 10), Mm("kb", "Parapeti: trashësia", 150, 100, 400, 10), Mm("kc", "Betoni i pjerrësisë", 60, 30, 200, 10)),
            About = "Pjerrësia ≥ 1.5% drejt kullimit. Hidroizolimi ngjitet ≥ 20 cm mbi shtresën e fundit me fileto 5×5 dhe mbaron nën profil ose nën kapakun e parapetit.",
            Draw = (p, v) =>
            {
                double h = v["sh"], b = v["kb"], iz = v["ka"], s = v["kc"], L = 1000, U = h + s + iz + 480, d = v["sd"]; p.Cut((0, 0), (b + L, 0), (b + L, h), (b, h), (b, U), (0, U)); p.Edge((b + L, 0), (0, 0), (0, U), (b, U), (b, h), (b + L, h)); p.Break(b + L, 0, b + L, h + s + iz + 70); Nets(p, v, 35, b + L, 0, h); p.Bar(10, (30, U - 35), (30, Cs + 2 * d + 6), (500, Cs + 2 * d + 6)); p.Bar(10, (b - 30, U - 35), (b - 30, Cs + 2 * d + 18), (b + 400, Cs + 2 * d + 18));
                double y1 = h + s, y2 = y1 + iz, y3 = y2 + 70; p.Fill(Layers.LeanFill, (b, h), (b + L, h), (b + L, y1), (b, y1)); p.Foam(b, y1, b + L, y2); p.Lean(b + 20, y2 + 12, b + L, y3); p.Fill(Layers.LeanFill, (b, y2), (b + 50, y2), (b, y2 + 50)); p.Skin((b + L, y2 + 6), (b + 54, y2 + 6), (b + 5, y2 + 54), (b + 5, y3 + 220)); p.Skin((b + L, h + 3), (b + 3, h + 3), (b + 3, y1)); p.Steel((b, y3 + 235), (b + 25, y3 + 235), (b + 25, y3 + 195), (b + 18, y3 + 195), (b + 18, y3 + 228), (b, y3 + 228)); p.Steel((-35, U), (b + 35, U + 8), (b + 35, U + 14), (-35, U + 6));
                p.Note(b + L * 0.8, y3 - 20, "shtresë mbrojtëse 5–6 cm (pllaka, çakëll)", Side.Right); p.Note(b + L * 0.75, y2 + 6, "hidroizolimi 2 shtresa", Side.Right); p.Note(b + L * 0.7, y1 + iz * 0.5, $"izolim termik XPS {F(iz)} cm", Side.Right); p.Note(b + L * 0.65, h + s * 0.4, $"beton pjerrësie ≥ {F(s)} cm, 1.5–2%", Side.Right); p.Note(b + L * 0.6, h + 3, "barrierë avulli", Side.Right); p.Note(b + 25, y3 + 215, "profil me silikon, ≥ 20 cm mbi dysheme", Side.Right); p.Note(b * 0.4, U + 7, "kapak metalik me pikore, pjerrësi nga brenda", Side.Left); p.Note(b + 20, y2 + 25, "fileto 5×5 cm", Side.Left); p.Note(b + L * 0.5, h - Cs - d / 2, $"soleta {F(h)} cm, {SMesh(v)}", Side.Right); p.Below(0, b); p.AtLeft(0, h);
            }
        };
        yield return new()
        {
            Id = "W-05", Cat = Water, Name = "Drenazhi perimetral i bazamentit", Words = "tub DN gjeotekstil zhavorr", Scale = 20, Inputs = Of(Base, Mm("ka", "Tubi: diametri", 160, 100, 300, 10)),
            About = "Tubi me vrima vihet nën kuotën e sipërme të pllakës, pjerrësi 0.5–1%, me puse kontrolli në çdo cep. Zhavorri mbështillet me gjeotekstil që të mos bllokohet.",
            Draw = (p, v) =>
            {
                double t = v["ut"], T = 500, D = v["ka"], w = 600, U = 1100; p.Soil((-w - 500, -250), (t + 600, -250), (t + 600, -100), (-300, -100), (-300, 0), (-w - 60, 0), (-w - 60, 620), (-60, 620), (-60, T + U), (-w - 500, T + U)); p.Lean(-300, -100, t + 600, 0); p.Cut((-200, 0), (t + 600, 0), (t + 600, T), (t, T), (t, T + U), (0, T + U), (0, T), (-200, T)); p.Edge((t + 600, 0), (-200, 0), (-200, T), (0, T), (0, T + U)); p.Edge((t + 600, T), (t, T), (t, T + U)); p.Break(t + 600, -250, t + 600, T); p.Break(0, T + U, t, T + U); p.Lean(-w - 60, 0, -210, 60); p.Gravel((-w - 55, 65), (-210, 65), (-210, T + 10), (-60, T + 10), (-60, 615), (-w - 55, 615)); p.Line(Layers.Insulation, 0.45, (-w - 58, 62), (-w - 58, 618), (-62, 618), (-62, T + 8), (-207, T + 8), (-207, 62), (-w - 58, 62)); double cx = -w / 2 - 130, cy = 70 + D / 2 + 25; p.Disc(cx, cy, D, Layers.PlanMask); p.Ring(cx, cy, D); p.Ring(cx, cy, D - 24, Layers.Thin);
                p.Skin((-205, 0), (-205, T + 5), (-52, T + 5), (-4, T + 55), (-4, T + U)); p.Fill(Layers.LeanFill, (-50, T), (0, T), (0, T + 50)); p.Foam(-48, T + 60, -8, T + U); p.Studs(-50, T + 60, T + U); p.Joint(0, T, t, T); p.Stop(t / 2, T, 240); p.Note(cx, cy + D / 2, $"tub me vrima DN{Num.F(D, "0")}, pjerrësi 0.5–1%", Side.Left); p.Note(-w * 0.85, 400, "zhavorr i larë 16/32", Side.Left); p.Note(-w - 58, 520, "gjeotekstil 200 g/m², mbivendosje 20 cm", Side.Left); p.Note(-w * 0.8, 40, "beton pjerrësie nën tub", Side.Left); p.Note(-w * 0.6, T + U * 0.6, "mbushje e ngjeshur", Side.Left); p.Note(-50, T + U * 0.8, "fletë drenazhuese me kupa", Side.Right); p.Note(-4, T + U * 0.6, "hidroizolimi", Side.Right); p.Note(-28, T + U * 0.45, "XPS 4–5 cm", Side.Right); p.Note(t / 2, T + 60, "shirit ujëndalës", Side.Right); p.Below(-200, 0, t); p.AtRight(0, T);
            }
        };
        yield return new()
        {
            Id = "W-06", Cat = Water, Name = "Fuga sizmike mes dy objekteve", Words = "gap dyfishtë mure kolona", Scale = 20, Inputs = Of(Slab, Mm("ka", "Fuga: gjerësia", 100, 20, 600, 10), Mm("kc", "Kolona: gjerësia", 400, 200, 1500)),
            About = "Gjerësia ≥ √(d1² + d2²) i zhvendosjeve të dy objekteve (EC8 4.4.2.7), × 0.7 kur katet janë në të njëjtën kuotë. Asnjë lidhje e fortë nëpër fugë; instalimet kalojnë me lidhëse elastike.",
            Draw = (p, v) =>
            {
                double a = v["ka"], b = v["kc"], h = v["sh"], L = 600, U = 600; foreach (int s in new[] { -1, 1 }) { (double, double) Q(double x, double y) => (s * (a / 2 + x), y); p.Cut(Q(0, -U), Q(b, -U), Q(b, 0), Q(b + L, 0), Q(b + L, h), Q(b, h), Q(b, h + U), Q(0, h + U)); p.Edge(Q(0, -U), Q(0, h + U)); p.Edge(Q(b, -U), Q(b, 0), Q(b + L, 0)); p.Edge(Q(b, h + U), Q(b, h), Q(b + L, h)); var (x0, _) = Q(0, 0); var (x1, _) = Q(b, 0); var (x2, _) = Q(b + L, 0); p.Break(x0, -U, x1, -U); p.Break(x0, h + U, x1, h + U); p.Break(x2, 0, x2, h); foreach (var q in new[] { 45.0, b / 2, b - 45 }) p.Bar(18, Q(q, -U), Q(q, h + U)); p.Rungs(8, 100, -U, h + U, Math.Min(s * (a / 2 + 30), s * (a / 2 + b - 30)), Math.Max(s * (a / 2 + 30), s * (a / 2 + b - 30))); p.Bar(v["sd"], Q(b + L, h - 32), Q(50, h - 32), Q(50, h - 150)); p.Bar(v["sd"], Q(b + L, 32), Q(50, 32)); }
                p.Steel((-a / 2 - 110, h), (a / 2 + 110, h), (a / 2 + 110, h + 10), (-a / 2 - 110, h + 10)); p.Dim(-a / 2, h + U, a / 2, h + U, 7, F(a)); p.Note(a / 2 + 60, h + 5, "mbulesë që rrëshqet, e fiksuar nga një anë", Side.Right); p.Note(0, -U * 0.5, "fuga e lirë, pa mbetje betoni ose kallëpi", Side.Left); p.Note(a / 2 + b * 0.6, h + U * 0.6, "objekti 2", Side.Right); p.Note(-a / 2 - b * 0.6, h + U * 0.6, "objekti 1", Side.Left); p.Note(a / 2 + b + L * 0.6, h - 32, $"rrjeta {SMesh(v)} mbyllet te secila anë", Side.Right); p.AtLeft(0, h);
            }
        };
    }

    static IEnumerable<DetailEntry> PoolDetails()
    {
        yield return new()
        {
            Id = "U-01", Cat = Pool, Name = "Buza e pishinës me kanal", Words = "skimmer overflow kanal tejmbushje", Inputs = new[] { Mm("ka", "Muri: trashësia", 250, 200, 600), Mm("kb", "Kanali: gjerësia", 250, 150, 500), Mm("kc", "Kanali: thellësia", 250, 150, 600), Dia("kd", "Ø rrjetës", 12), Mm("kk", "Hapi", 150, 75, 200, 25) },
            About = "Uji tejmbush buzën dhe mblidhet në kanal me rrjetë. Betoni i papërshkueshëm nga uji, plasaritja wk ≤ 0.2 mm; mbulesa nga ana e ujit 5 cm.",
            Draw = (p, v) =>
            {
                double t = v["ka"], w = v["kb"], c = v["kc"], d = v["kd"], D = 1000, q = 150, W = t + w + q; p.Cut((0, -D), (t, -D), (t, -c - 150), (W, -c - 150), (W, 0), (t + w, 0), (t + w, -c), (t, -c), (t, -20), (0, 0)); p.Edge((0, -D), (0, 0), (t, -20), (t, -c), (t + w, -c), (t + w, 0), (W, 0), (W, -c - 150), (t, -c - 150), (t, -D)); p.Break(0, -D, t, -D); p.SoilBox(t + 6, -D, W + 350, -c - 160); p.SoilBox(W + 6, -c - 160, W + 350, -140); p.Lean(W + 6, -140, W + 350, -40);
                p.Fill(Layers.PlanCut, (W, -40), (W + 350, -40), (W + 350, -10), (W, -10)); double k = 50 + d / 2, m = 35 + d / 2; p.Bar(d, (k, -D), (k, -60), (t - m, -70), (t - m, -D)); p.Bar(d, (Math.Max(k, t - 250), -c - 150 + m), (W - m, -c - 150 + m), (W - m, -m), (t + w + m, -m), (t + w + m, -c - 150 + m + d + 4)); p.Bar(d, (k + d + 4, -c - m), (W - m - d - 4, -c - m)); p.EveryY(d, v["kk"], -D + 60, -120, k + d + 2); p.EveryY(d, v["kk"], -D + 60, -120, t - m - d - 2); p.SteelBox(t - 5, -25, t + w + 5, -5);
                p.Line(Layers.Water, 0.35, (-450, 0), (0, 0)); p.Line(Layers.Membrane, 0.35, (-6, -D), (-6, 6), (t + 6, -14), (t + 6, -c + 6), (t + w - 6, -c + 6), (t + w - 6, -20)); p.Note(-300, 0, "niveli i ujit", Side.Left); p.Note(-6, -D * 0.5, "hidroizolim elastik + pllaka", Side.Left); p.Note(t + w * 0.5, -15, "rrjeta e kanalit", Side.Right); p.Note(t + w * 0.6, -c + 6, "kanali, pjerrësi 0.5% drejt kullimit", Side.Right); p.Note(t - m, -D * 0.8, $"rrjetat Ø{d}/{F(v["kk"])} në dy faqet", Side.Right); p.Note(W + 200, -25, "pllaka kundër rrëshqitjes, pjerrësi 2% larg ujit", Side.Right); p.Note(W - m, -c * 0.6, $"U Ø{d}/{F(v["kk"])} rreth kanalit", Side.Right); p.Below(0, t, t + w, W); p.AtLeft(-c, 0);
            }
        };
        yield return new()
        {
            Id = "U-02", Cat = Pool, Name = "Këmba e rampës me ulluk", Words = "ramp kanal shi makina parkim", Inputs = Of(Slab, Mm("ka", "Ulluku: gjerësia", 200, 100, 500, 10), Mm("kb", "Ulluku: thellësia", 200, 100, 500, 10), new Library.LibInput("kc", "Pjerrësia e rampës", "%", 15, 3, 25, 1)),
            About = "Në fund të rampës kanal me rrjetë D400, që uji të mos hyjë në bazament. Thyerja e pjerrësisë me pjesë kaluese kur kalon 10–12%.",
            Draw = (p, v) =>
            {
                double h = Math.Max(v["sh"], 150), a = v["ka"], b = v["kb"], q = v["kc"] / 100, L = 1500, E = 900, d = v["sd"], w = 150; double H = b + 150; p.Cut((-E, -h), (-w, -h), (-w, -H), (a + w, -H), (a + w, -h + 0), (a + w + L, q * L - h), (a + w + L, q * L), (a + w, 0), (a, 0), (a, -b), (0, -b), (0, 0), (-E, 0)); p.Edge((-E, -h), (-w, -h), (-w, -H), (a + w, -H), (a + w, -h), (a + w + L, q * L - h)); p.Edge((-E, 0), (0, 0), (0, -b), (a, -b), (a, 0), (a + w, 0), (a + w + L, q * L)); p.Break(-E, -h, -E, 0); p.Break(a + w + L, q * L - h, a + w + L, q * L); p.GravelBox(-E, -H - 150, a + w + 300, -H);
                p.SteelBox(-8, -40, a + 8, -2); double k = 35 + d / 2; p.Bar(d, (-E, -k), (-k, -k), (-k, -H + k), (a + k, -H + k), (a + k, -k), (a + w + 10, -k), (a + w + L, q * (L - 10) - k)); p.Bar(d, (-E, -h + k), (-w + k + 0, -h + k), (-w + k, -H + k + d + 4)); p.Bar(d, (a + w - k, -H + k + d + 4), (a + w - k, -h + k), (a + w + L, q * (L + k) - h + k)); p.Every(d, v["ss"], -E + 80, -w - 40, -k - d - 2);
                p.Note(a * 0.5, -20, "rrjetë gize D400, e bulonuar", Side.Left); p.Note(a * 0.6, -b, "ulluku, pjerrësi 0.5–1% drejt pusit", Side.Left); p.Note(a + w + L * 0.6, q * L * 0.6 - k, $"rrjeta e rampës {SMesh(v)}", Side.Right); p.Note(a + w + L * 0.5, q * L * 0.5, "kanale 2×2 cm në formë peshku kundër rrëshqitjes", Side.Right); p.Note(-E * 0.6, -k, $"rrjeta e dyshemesë {SMesh(v)}", Side.Left); p.Note(a + k, -b - 60, "U rreth ullukut", Side.Right); p.Say(a + w + L * 0.75, q * L * 0.75 + p.Mm(5), $"{Num.F(v["kc"], "0")}%", HA.Center, Math.Atan(q) * 180 / Math.PI, true); p.Below(-w, 0, a, a + w); p.AtLeft(-h, 0);
            }
        };
    }

    static IEnumerable<DetailEntry> GeneralDetails()
    {
        yield return new()
        {
            Id = "D-01", Cat = General, Name = "Grepat dhe kthesat e shufrave", Words = "mandrina 135 90 hook përkulje", Scale = 5, Inputs = new[] { Dia("kd", "Ø shufrës", 16), St("ks", "Ø stafës") },
            About = "Diametri i mandrinës: 4Ø deri Ø16, 7Ø mbi të (EC2 tab. 8.1N). Grepi i stafës 135° me krah 10Ø ≥ 7 cm (EC8 5.6.1). Kthesa 90° me krah 12Ø.",
            Draw = (p, v) =>
            {
                double d = v["kd"], ds = v["ks"], m = Eurocode.Mandrel(d), leg = 12 * d, L = Math.Max(300, leg + m); p.Bar(d, (0, 0), (L, 0), (L, leg + m / 2 + d)); p.Ring(L - d / 2 - m / 2, d / 2 + m / 2, m, Layers.Hidden); p.Say(L * 0.4, leg * 0.75 + m / 2, "KTHESA 90°", HA.Center, 0, true); double y = -Math.Max(260, 10 * ds + 160), w = 220; p.Hoop(ds, 60, y - 40, 60 + w, y + 130); p.Dot(14, 60 + ds / 2 + 7, y + 130 - ds / 2 - 7); p.Dot(14, 60 + w - ds / 2 - 7, y + 130 - ds / 2 - 7); p.Dot(14, 60 + ds / 2 + 7, y - 40 + ds / 2 + 7); p.Dot(14, 60 + w - ds / 2 - 7, y - 40 + ds / 2 + 7);
                double y2 = y - 160; p.Tie(ds, 70, y2, 60 + w - 10, y2); p.Dot(14, 70, y2); p.Dot(14, 50 + w, y2); p.Note(L - d / 2 - m / 2, d / 2 + m / 2, $"mandrina {(d <= 16 ? 4 : 7)}Ø = {F(m)} cm", Side.Right); p.Note(L, leg * 0.8, $"krahu 12Ø = {F(leg)} cm", Side.Right); p.Note(60 + ds, y + 90, $"grep 135°, krahu 10Ø = {F(Math.Max(70, 10 * ds))} cm", Side.Right); p.Note(60 + w, y + 10, $"stafë e mbyllur Ø{ds}", Side.Right); p.Note(60 + w * 0.6, y2, $"lidhëse C Ø{ds}, grepa 135° në dy skajet", Side.Right);
            }
        };
        yield return new()
        {
            Id = "D-02", Cat = General, Name = "Tabela e ankorimit dhe e mbivendosjes", Words = "lbd l0 gjatësi betoni klasa", Scale = 10, Inputs = new[] { Pick("ka", "Klasa e betonit", 0, ("e projektit", 0), ("C25/30", 25), ("C30/37", 30), ("C35/45", 35), ("C40/50", 40)) },
            About = "lbd sipas EC2 8.4.4 (kushte të mira lidhjeje), mbivendosja sipas rregullit të projektit. Për shufrat sipër te trarët e lartë (kushte jo të mira) gjatësitë shumëzohen me 1.43.",
            Draw = (p, v) =>
            {
                double fck = v["ka"] > 0 ? v["ka"] : v.R.Fck, fyk = v.R.Fyk; var rows = new List<string[]> { new[] { "Ø", "lbd drejt", "lbd me kthesë", "l0", "kthesa 90°" }, new[] { "mm", "cm", "cm", "cm", "cm" } }; foreach (int d in new[] { 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32 }) rows.Add(new[] { $"Ø{d}", F(Num.Up(Eurocode.Anchorage(d, fck, fyk, false), 10)), F(Num.Up(Eurocode.Anchorage(d, fck, fyk, true), 10)), F(v.Lap(d)), F(v.Leg(d)) });
                p.Table(0, 0, new[] { 12.0, 20, 24, 16, 22 }, rows); p.Say(0, p.Mm(4), $"fck = {Num.F(fck, "0")} MPa · fyk = {Num.F(fyk, "0")} MPa", HA.Left, 0, true);
            }
        };
        yield return new()
        {
            Id = "D-03", Cat = General, Name = "Mbulesat e betonit sipas elementit", Words = "cover distancues mbrojtje klasa ekspozimi", Scale = 10, Inputs = new[] { Mm("ka", "Themele (kundër dheut)", 50, 30, 100, 5), Mm("kb", "Mure të bazamentit nga jashtë", 40, 25, 75, 5), Mm("kc", "Kolona dhe trarë", 30, 20, 60, 5), Mm("ke", "Mure dhe soleta", 25, 15, 60, 5), Mm("kf", "Pishina nga ana e ujit", 50, 30, 75, 5), Mm("kg", "Pilota", 75, 50, 100, 5) },
            About = "Mbulesa nominale te stafa ose te shufra më e jashtme: cnom = cmin + 10 mm (EC2 4.4.1). Distancuesit: 4 copë/m² te soletat, çdo 1 m te trarët e kolonat.",
            Draw = (p, v) => p.Table(0, 0, new[] { 56.0, 18, 24 }, new[] { new[] { "Elementi", "Mbulesa", "Ekspozimi" }, new[] { "Themele, kundër betonit të varfër", F(v["ka"]) + " cm", "XC2" }, new[] { "Mure bazamenti, faqja me dhe", F(v["kb"]) + " cm", "XC2–XA1" }, new[] { "Kolona dhe trarë", F(v["kc"]) + " cm", "XC1–XC3" }, new[] { "Mure dhe soleta brenda", F(v["ke"]) + " cm", "XC1" }, new[] { "Pishina, faqja me ujë", F(v["kf"]) + " cm", "XC4–XD2" }, new[] { "Pilota", F(v["kg"]) + " cm", "XC2–XA1" } })
        };
        yield return new()
        {
            Id = "D-04", Cat = General, Name = "Radha e shtrirjes së rrjetave", Words = "drejtim X Y shtresa poshtë sipër", Scale = 10, Inputs = Slab,
            About = "Shtresa e parë poshtë dhe e fundit sipër shkojnë në drejtimin e hapësirës së shkurtër, ku momenti është më i madh. Radha shkruhet në çdo plan armimi.",
            Draw = (p, v) =>
            {
                double h = v["sh"], d = v["sd"], L = 900; p.CutBox(0, 0, L, h); p.Edge((0, 0), (L, 0)); p.Edge((0, h), (L, h)); p.Break(0, 0, 0, h); p.Break(L, 0, L, h); Nets(p, v, 0, L, 0, h); p.Note(L * 0.8, Cs + d / 2, $"1 · poshtë, hapësira e shkurtër {SMesh(v)}", Side.Right); p.Note(60 + 3 * v["ss"], Cs + d * 1.5 + 2, $"2 · poshtë, hapësira e gjatë {SMesh(v)}", Side.Right); p.Note(60 + 2 * v["ss"], h - Cs - d * 1.5 - 2, $"3 · sipër, hapësira e gjatë {SMesh(v)}", Side.Right); p.Note(L * 0.7, h - Cs - d / 2, $"4 · sipër, hapësira e shkurtër {SMesh(v)}", Side.Right); p.AtLeft(0, h);
            }
        };
    }
}
