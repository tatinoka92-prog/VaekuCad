using Vk.Core.Drawing;

namespace Vk.Core.Details;

/// <summary>Detajet e trarëve dhe të kolonave.</summary>
public static partial class DetailCatalog
{
    const double Cov = 30;

    /// <summary>Kolona në pamje: stafat dhe shufrat nga y0 te y1.</summary>
    static void Shaft(DetailPen p, DetailValues v, double x0, double x1, double y0, double y1, double step)
    {
        double ds = v["cs"], d = v["cd"], a = x0 + Cov + ds + d / 2, b = x1 - Cov - ds - d / 2; int n = v.Int("cn"); p.Rungs(ds, step, y0, y1, x0 + Cov, x1 - Cov);
        for (int i = 0; i < n; i++) { double x = a + (b - a) * i / Math.Max(1, n - 1); p.Bar(d, (x, y0), (x, y1)); }
    }
    static string Top(DetailValues v) => $"{v.Int("bt")}Ø{v["bd"]} sipër"; static string Bot(DetailValues v) => $"{v.Int("bb")}Ø{v["bd"]} poshtë";
    static string BeamHoop(DetailValues v, bool crit = true) => $"stafa të mbyllura Ø{v["bs"]}/{F(v[crit ? "bk" : "bm"])}";

    static IEnumerable<DetailEntry> BeamDetails()
    {
        yield return new()
        {
            Id = "T-01", Cat = Beams, Name = "Nyja tra–kolonë në skaj", Words = "nyje fasade grep kthesë 90 ankorim", Inputs = Of(Column, Beam),
            About = "Shufrat e traut ankorohen me kthesë 90° brenda bërthamës së kolonës, drejt nyjes (EC8 5.6.2.2). Stafat e kolonës vazhdojnë pa ndërprerje brenda nyjes (EC8 5.4.3.3).",
            Draw = (p, v) =>
            {
                double B = v["cb"], H = v["bh"], L = H + 650, U = 600, ds = v["bs"], d = v["bd"], x = Cov + v["cs"] + v["cd"] + d / 2 + 5, yt = H - Cov - ds - d / 2, yb = Cov + ds + d / 2, leg = Math.Min(v.Leg(d), H - 2 * Cov - 40);
                p.Cut((0, -U), (B, -U), (B, 0), (B + L, 0), (B + L, H), (B, H), (B, H + U), (0, H + U)); p.Edge((0, -U), (0, H + U)); p.Edge((B, -U), (B, 0), (B + L, 0)); p.Edge((B, H + U), (B, H), (B + L, H));
                p.Break(0, -U, B, -U); p.Break(0, H + U, B, H + U); p.Break(B + L, 0, B + L, H); Shaft(p, v, 0, B, -U, H + U, v["ck"]);
                p.Links(ds, v["bk"], B + 50, B + H, Cov, H - Cov); p.Links(ds, v["bm"], B + H + v["bm"], B + L - 20, Cov, H - Cov);
                p.Bar(d, (B + L, yt), (x, yt), (x, yt - leg)); p.Bar(d, (B + L, yb), (x + d + 25, yb), (x + d + 25, yb + leg));
                p.Note(B + H * 0.7, yt, Top(v) + $", krahu {F(leg)} cm drejt nyjes", Side.Right); p.Note(B + H * 0.7, yb, Bot(v) + $", krahu {F(leg)} cm", Side.Right); p.Note(Cov, H * 0.45, $"stafat e kolonës Ø{v["cs"]}/{F(v["ck"])} edhe brenda nyjes", Side.Left);
                p.Note(B + 50, H * 0.3, "stafa e parë e traut 5 cm nga faqja e kolonës", Side.Right); p.Note(B + H * 0.45, H * 0.6, BeamHoop(v) + " në zonën kritike lcr = h", Side.Right); p.Note(Cov + v["cs"] + v["cd"] / 2, H + U * 0.6, $"shufrat e kolonës Ø{v["cd"]}", Side.Left);
                p.Below(0, B, B + H); p.AtRight(0, H);
            }
        };
        yield return new()
        {
            Id = "T-02", Cat = Beams, Name = "Nyja tra–kolonë në mes", Words = "nyje brendshme kalon", Inputs = Of(Column, Beam),
            About = "Shufrat e traut kalojnë drejt nëpër kolonë; mbivendosjet jashtë nyjes dhe jashtë zonave kritike (EC2 8.7.2(2)). Diametri kufizohet nga thellësia e kolonës (EC8 5.6.2.2(2)).",
            Draw = (p, v) =>
            {
                double B = v["cb"], H = v["bh"], L = H + 450, U = 550, ds = v["bs"], d = v["bd"], yt = H - Cov - ds - d / 2, yb = Cov + ds + d / 2;
                p.Cut((0, -U), (B, -U), (B, 0), (B + L, 0), (B + L, H), (B, H), (B, H + U), (0, H + U), (0, H), (-L, H), (-L, 0), (0, 0)); p.Edge((0, -U), (0, 0), (-L, 0)); p.Edge((-L, H), (0, H), (0, H + U)); p.Edge((B, -U), (B, 0), (B + L, 0)); p.Edge((B, H + U), (B, H), (B + L, H));
                p.Break(0, -U, B, -U); p.Break(0, H + U, B, H + U); p.Break(B + L, 0, B + L, H); p.Break(-L, 0, -L, H); Shaft(p, v, 0, B, -U, H + U, v["ck"]);
                p.Links(ds, v["bk"], B + 50, B + H, Cov, H - Cov); p.Links(ds, v["bk"], -H, -50, Cov, H - Cov); p.Links(ds, v["bm"], B + H + v["bm"], B + L - 20, Cov, H - Cov); p.Links(ds, v["bm"], -L + 20, -H - v["bm"], Cov, H - Cov);
                p.Bar(d, (-L, yt), (B + L, yt)); p.Bar(d, (-L, yb), (B + L, yb));
                p.Note(B + H * 0.6, yt, Top(v) + ", pa ndërprerje në nyje", Side.Right); p.Note(B + H * 0.6, yb, Bot(v) + ", pa ndërprerje në nyje", Side.Right); p.Note(Cov, H * 0.5, $"stafat e kolonës Ø{v["cs"]}/{F(v["ck"])} edhe brenda nyjes", Side.Left);
                p.Note(B + H * 0.45, H * 0.45, BeamHoop(v) + " në lcr = h nga të dy anët", Side.Right); p.Note(-H * 0.5, yt, $"mbivendosja e shufrave sipër: në mes të hapësirës, l0 = {F(v.Lap(d))} cm", Side.Left);
                p.Below(-H, 0, B, B + H); p.AtRight(0, H);
            }
        };
        yield return new()
        {
            Id = "T-03", Cat = Beams, Name = "Nyja e katit të fundit në skaj", Words = "tarracë cep kapak kolonë mbaron", Inputs = Of(Column, Beam),
            About = "Te kati i fundit kolona mbaron në nyje: shufrat e jashtme të kolonës kthehen në tra dhe mbivendosen me shufrat e sipërme të tij; të tjerat mbyllen me kthesë 90°.",
            Draw = (p, v) =>
            {
                double B = v["cb"], H = v["bh"], d = v["bd"], cd = v["cd"], ds = v["bs"], l0 = v.Lap(cd), L = Math.Max(H + 450, l0 - B + 350), U = 650, c = Cov + v["cs"], yt = H - Cov - ds - d / 2, yb = Cov + ds + d / 2, leg = Math.Min(v.Leg(d), H - 2 * Cov - 40);
                p.Cut((0, -U), (B, -U), (B, 0), (B + L, 0), (B + L, H), (0, H)); p.Edge((0, -U), (0, H), (B + L, H)); p.Edge((B, -U), (B, 0), (B + L, 0)); p.Break(0, -U, B, -U); p.Break(B + L, 0, B + L, H);
                p.Rungs(v["cs"], v["ck"], -U, H - 90, Cov, B - Cov); p.Links(ds, v["bk"], B + 50, B + H, Cov, H - Cov); p.Links(ds, v["bm"], B + H + v["bm"], B + L - 20, Cov, H - Cov);
                double xo = c + cd / 2, y2 = yt - d - 6, xi = B - c - cd / 2; int n = v.Int("cn"); p.Bar(cd, (xo, -U), (xo, y2), (xo + l0, y2)); for (int i = 1; i < n; i++) { double x = xo + (xi - xo) * i / (n - 1.0), y = y2 - cd - 8 - (i % 2) * 14; p.Bar(cd, (x, -U), (x, y), (x + (i < n - 1 ? 1 : -1) * Math.Min(v.Leg(cd), B * 0.6), y)); }
                p.Bar(d, (B + L, yt), (c + cd + d + 12, yt), (c + cd + d + 12, yt - leg)); p.Bar(d, (B + L, yb), (c + cd + d + 45, yb), (c + cd + d + 45, yb + leg));
                p.Note(xo, -U * 0.5, $"shufrat e jashtme të kolonës Ø{cd} kthehen në tra, l0 = {F(l0)} cm", Side.Left); p.Note(B + H * 0.8, yt, Top(v), Side.Right); p.Note(B + H * 0.8, yb, Bot(v), Side.Right); p.Note(xi, -U * 0.4, $"shufrat e tjera të kolonës: kthesë 90°, {F(v.Leg(cd))} cm", Side.Right);
                p.Note(Cov, H * 0.35, $"stafat e kolonës Ø{v["cs"]}/{F(v["ck"])} deri lart", Side.Left); p.Note(B + H * 0.5, H * 0.5, BeamHoop(v), Side.Right); p.Dim(xo, H, xo + l0, H, 5, "l0 = " + F(l0)); p.Below(0, B, B + H); p.AtRight(0, H);
            }
        };
        yield return new()
        {
            Id = "T-04", Cat = Beams, Name = "Mbivendosja e shufrave të traut", Words = "lap l0 stafa të dendura", Inputs = Beam,
            About = "Te mbivendosja stafat vihen jo më larg se h/4 dhe 10 cm (EC8 5.6.3(3)); lidhja nuk bëhet në zonën kritike dhe jo të gjitha shufrat në të njëjtin vend.",
            Draw = (p, v) =>
            {
                double H = v["bh"], d = v["bd"], ds = v["bs"], l0 = v.R.BeamLap(d, true, H), s = Math.Min(100, Math.Floor(H / 4 / 25) * 25), E = 450, L = l0 + 2 * E, yt = H - Cov - ds - d / 2, yb = Cov + ds + d / 2;
                p.CutBox(0, 0, L, H); p.Edge((0, 0), (L, 0)); p.Edge((0, H), (L, H)); p.Break(0, 0, 0, H); p.Break(L, 0, L, H); p.Links(ds, s, E, E + l0, Cov, H - Cov); p.Links(ds, v["bm"], 25, E - v["bm"], Cov, H - Cov); p.Links(ds, v["bm"], E + l0 + v["bm"], L - 25, Cov, H - Cov);
                double g = Math.Max(d + 2, p.Mm(1.1)); p.Bar(d, (0, yt), (E + l0, yt)); p.Bar(d, (E, yt - g), (L, yt - g)); p.Bar(d, (0, yb), (L, yb));
                p.Note(E * 0.55, yt, $"shufra 1 – {v.Int("bt")}Ø{d}", Side.Left); p.Note(L - E * 0.55, yt - g, $"shufra 2 – {v.Int("bt")}Ø{d}", Side.Right); p.Note(E + l0 * 0.7, H * 0.45, $"stafat te mbivendosja Ø{ds}/{F(s)} (≤ h/4, ≤ 10 cm)", Side.Right); p.Note(E * 0.4, H * 0.4, BeamHoop(v, false) + " jashtë saj", Side.Left); p.Note(E * 0.8, yb, Bot(v), Side.Left);
                p.Below(0, E, E + l0, L); p.AtRight(0, H); p.Dim(E, H, E + l0, H, 5, $"l0 = {F(l0)} cm ({Num.F(l0 / d, "0")}Ø)");
            }
        };
        yield return new()
        {
            Id = "T-05", Cat = Beams, Name = "Tra dytësor mbi tra kryesor", Words = "varëse kryqëzim sekondar", Inputs = Of(Beam, Mm("kb", "Trau dytësor: gjerësia", 300, 150, 1000), Mm("kh", "Trau dytësor: lartësia", 500, 150, 1500), N("kn", "Stafa varëse në çdo anë", 3, 1, 8)),
            About = "Reaksioni i traut dytësor ngrihet lart me stafa varëse të vendosura brenda kryqëzimit dhe pranë tij (EC2 9.2.5): As = F/fywd, përveç stafave për prerjen.",
            Draw = (p, v) =>
            {
                double H = v["bh"], h2 = Math.Min(v["kh"], H - 50), b = v["kb"], d = v["bd"], ds = v["bs"], L = b + 2 * Math.Max(650, H), x0 = (L - b) / 2, x1 = x0 + b, yt = H - Cov - ds - d / 2, yb = Cov + ds + d / 2; int n = v.Int("kn");
                p.CutBox(0, 0, L, H); p.Edge((0, 0), (L, 0)); p.Edge((0, H), (L, H)); p.Break(0, 0, 0, H); p.Break(L, 0, L, H); p.Hide((x0, H), (x0, H - h2), (x1, H - h2), (x1, H));
                p.Links(ds, 60, x0 - 50 - (n - 1) * 60, x0 - 50, Cov, H - Cov); p.Links(ds, 60, x1 + 50, x1 + 50 + (n - 1) * 60, Cov, H - Cov); p.Links(ds, v["bk"], x0 + 40, x1 - 40, Cov, H - Cov);
                p.Links(ds, v["bm"], 30, x0 - 50 - (n - 1) * 60 - v["bm"], Cov, H - Cov); p.Links(ds, v["bm"], x1 + 50 + (n - 1) * 60 + v["bm"], L - 30, Cov, H - Cov); p.Bar(d, (0, yt), (L, yt)); p.Bar(d, (0, yb), (L, yb));
                p.Dots(d, 3, x0 + 60, H - Cov - ds - 2 * d - 10, x1 - 60, H - Cov - ds - 2 * d - 10); p.Dots(d, 3, x0 + 60, H - h2 + Cov + ds + d, x1 - 60, H - h2 + Cov + ds + d);
                p.Note(x1 - 30, H - h2 * 0.6, "trau dytësor", Side.Right); p.Note(x0 - 50, H * 0.45, $"stafa varëse {n}+{n} Ø{ds}/6 anash kryqëzimit", Side.Left); p.Note((x0 + x1) / 2, H * 0.25, $"stafat vazhdojnë brenda kryqëzimit Ø{ds}/{F(v["bk"])}", Side.Right); p.Note(x0 * 0.4, yb, Bot(v) + " (trau kryesor)", Side.Left); p.Note(L - x0 * 0.4, yt, Top(v), Side.Right);
                p.Note(x0 + 60, H - h2 + Cov + ds + d, "shufrat e poshtme të traut dytësor mbi ato të traut kryesor", Side.Left); p.Below(0, x0, x1, L); p.AtRight(0, H - h2, H);
            }
        };
        yield return new()
        {
            Id = "T-06", Cat = Beams, Name = "Vrimë në tra për instalime", Words = "hapje tub kanal ajrimi rreth", Inputs = Of(Beam, Mm("kd", "Vrima: diametri", 150, 50, 600, 10), Mm("ke", "Largësia nga mbështetja", 900, 100, 5000)),
            About = "Vrima bëhet në mes të lartësisë, me diametër deri h/3 dhe të paktën h larg mbështetjes, jashtë zonës kritike. Anash saj stafa të dyfishta, mbi dhe nën të shufra shtesë. Vrimat më të mëdha llogariten.",
            Draw = (p, v) =>
            {
                double H = v["bh"], D = Math.Min(v["kd"], H * 0.45), d = v["bd"], ds = v["bs"], L = D + 2 * Math.Max(650, H), m = L / 2, y = H / 2, r = D / 2, yt = H - Cov - ds - d / 2, yb = Cov + ds + d / 2, a = r + 40, e = Math.Min(v.Anchor(12), m - 60);
                p.CutBox(0, 0, L, H); p.Edge((0, 0), (L, 0)); p.Edge((0, H), (L, H)); p.Break(0, 0, 0, H); p.Break(L, 0, L, H); p.Disc(m, y, D, Layers.PlanMask); p.Ring(m, y, D);
                foreach (int s in new[] { -1, 1 }) { p.Links(ds, 50, m + s * a, m + s * (a + 100), Cov, H - Cov); double q0 = m + s * (a + 100 + v["bk"]), q1 = s < 0 ? 30 : L - 30; p.Links(ds, v["bk"], q0, q1, Cov, H - Cov); }
                p.Bar(d, (0, yt), (L, yt)); p.Bar(d, (0, yb), (L, yb)); p.Bar(12, (m - a - e * 0.6, y + r + 40), (m + a + e * 0.6, y + r + 40)); p.Bar(12, (m - a - e * 0.6, y - r - 40), (m + a + e * 0.6, y - r - 40));
                double k = r + 45, h7 = Math.Max(40, Math.Min(180, H / 2 - Cov - 40 - k * 0.707)); foreach (int s in new[] { -1, 1 }) foreach (int w in new[] { -1, 1 }) { double mx = m + s * k * 0.707, my = y + w * k * 0.707; p.Bar(12, (mx + s * h7, my - w * h7), (mx - s * h7, my + w * h7)); }
                p.Note(m + a + 50, H * 0.32, $"2+2 stafa Ø{ds}/5 në çdo anë të vrimës", Side.Right); p.Note(m - a - e * 0.4, y + r + 40, "2Ø12 mbi dhe nën vrimë", Side.Left); p.Note(m + r * 0.7, y + r * 0.7, $"vrima Ø{F(D)} cm ≤ h/3", Side.Right); p.Note(m - k * 0.707 - 30, y - k * 0.707 + 30, "2Ø12 të pjerrëta 45° në çdo cep", Side.Left); p.Note(L * 0.08, yt, Top(v), Side.Left); p.Note(L * 0.08, yb, Bot(v), Side.Left);
                p.Below(0, m - r, m + r, L); p.AtRight(0, y - r, y + r, H); p.Note(L - 60, H * 0.7, $"≥ h dhe të paktën {F(v["ke"])} cm nga mbështetja", Side.Right);
            }
        };
        yield return new()
        {
            Id = "T-07", Cat = Beams, Name = "Tra me ndryshim kuote", Words = "shkallë thyerje dhëmb zbritje", Inputs = Of(Beam, Mm("kz", "Ndryshimi i kuotës", 300, 50, 1500, 10)),
            About = "Te dhëmbi shufrat nuk thyhen: secila vazhdon drejt dhe ankorohet lbd përtej thyerjes. Stafat e dhëmbit mbajnë forcën që ndryshon drejtim.",
            Draw = (p, v) =>
            {
                double H = v["bh"], z = v["kz"], d = v["bd"], ds = v["bs"], lb = v.Anchor(d), W = Math.Max(400, H * 0.7), A = Math.Max(700, lb + 150), xa = A, xb = A + W, L = xb + A, k = Cov + ds + d / 2;
                p.Cut((0, 0), (xb, 0), (xb, -z), (L, -z), (L, H - z), (xb, H - z), (xb, H), (0, H)); p.CutBox(xa, -z, xb, 0);
                p.Edge((0, 0), (xa, 0), (xa, -z), (L, -z)); p.Edge((0, H), (xb, H), (xb, H - z), (L, H - z)); p.Break(0, 0, 0, H); p.Break(L, -z, L, H - z);
                p.Links(ds, v["bk"], xa + Cov, xb - Cov, -z + Cov, H - Cov); p.Links(ds, v["bk"], 30, xa - 50, Cov, H - Cov); p.Links(ds, v["bk"], xb + 50, L - 30, -z + Cov, H - z - Cov);
                p.Bar(d, (0, H - k), (xb - k, H - k), (xb - k, H - k - Math.Min(lb, H + z - 2 * k))); p.Bar(d, (0, k), (Math.Min(xa + lb, L - 40), k)); p.Bar(d, (L, H - z - k), (Math.Max(40, xb - lb), H - z - k)); p.Bar(d, (L, -z + k), (xa + k, -z + k), (xa + k, -z + k + Math.Min(lb, H + z - 2 * k)));
                p.Note(xa * 0.3, H - k, Top(v) + $", kthehet poshtë {F(lb)} cm", Side.Left); p.Note(xa * 0.3, k, Bot(v) + $", vazhdon lbd = {F(lb)} cm", Side.Left); p.Note(L - A * 0.3, H - z - k, Top(v) + $", vazhdon lbd = {F(lb)} cm", Side.Right); p.Note(L - A * 0.3, -z + k, Bot(v) + ", kthehet lart", Side.Right);
                p.Note((xa + xb) / 2, H * 0.2, $"stafa të mbyllura me gjithë lartësinë e dhëmbit Ø{ds}/{F(v["bk"])}", Side.Right); p.Below(0, xa, xb, L); p.AtRight(-z, H - z, H); p.AtLeft(-z, 0, H);
            }
        };
        yield return new()
        {
            Id = "T-08", Cat = Beams, Name = "Tra konsol", Words = "ballkon dalë cantilever", Inputs = Of(Column, Beam, Mm("kl", "Dalja", 1500, 400, 4000, 100), Mm("ke", "Lartësia në majë", 350, 150, 1500)),
            About = "Hekuri kryesor është sipër: kalon nëpër kolonë pa mbivendosje dhe vazhdon në hapësirën e brendshme të paktën 1.5 herë daljen ose lbd. Në majë mbyllet me kthesë poshtë.",
            Draw = (p, v) =>
            {
                double B = v["cb"], H = v["bh"], l = v["kl"], h1 = Math.Min(H, v["ke"]), d = v["bd"], ds = v["bs"], A = Math.Max(H, 700) + 200, U = 450, k = Cov + ds + d / 2;
                p.Cut((-A, 0), (0, 0), (0, -U), (B, -U), (B, 0), (B + l, H - h1), (B + l, H), (B, H), (B, H + U), (0, H + U), (0, H), (-A, H)); p.Edge((-A, 0), (0, 0), (0, -U)); p.Edge((B, -U), (B, 0), (B + l, H - h1), (B + l, H), (B, H), (B, H + U)); p.Edge((0, H + U), (0, H), (-A, H));
                p.Break(-A, 0, -A, H); p.Break(0, -U, B, -U); p.Break(0, H + U, B, H + U); Shaft(p, v, 0, B, -U, H + U, v["ck"]);
                double Yb(double x) => (H - h1) * (x - B) / l; foreach (var x in Enumerable.Range(0, 200).Select(i => B + 50 + i * v["bk"]).Where(x => x < B + l - 40)) p.Link(ds, (x, Yb(x) + Cov), (x, H - Cov)); p.Links(ds, v["bk"], -A + 30, -50, Cov, H - Cov);
                p.Bar(d, (-A, H - k), (B + l - k, H - k), (B + l - k, H - h1 + k)); p.Bar(12, (B - v.Anchor(12), Cov + ds + 6), (B, Cov + ds + 6), (B + l - k - 30, Yb(B + l - k - 30) + Cov + ds + 6)); p.Bar(d, (-A, k), (B - Cov - 30, k));
                p.Note(B + l * 0.6, H - k, Top(v) + " – hekuri kryesor", Side.Right); p.Note(B + l * 0.6, Yb(B + l * 0.6) + Cov + ds + 6, "2Ø12 poshtë (montimi)", Side.Right); p.Note(B + l * 0.35, H * 0.6, BeamHoop(v) + " në gjithë daljen", Side.Right); p.Note(-A * 0.6, H - k, $"vazhdon brenda ≥ 1.5·l = {F(1.5 * l)} cm", Side.Left); p.Note(-A * 0.6, k, Bot(v), Side.Left);
                p.Below(0, B, B + l); p.AtRight(H - h1, H); p.AtLeft(0, H);
            }
        };
        yield return new()
        {
            Id = "T-09", Cat = Beams, Name = "Prerja e traut të lartë me shufra anësore", Words = "seksion h > 60 lëkurë stafa C", Scale = 10, Inputs = Of(Mm("kb", "Trau: gjerësia", 300, 200, 1200), Beam.Select(i => i.Key == "bh" ? i with { Value = 800 } : i).ToArray(), Dia("kd", "Ø anësore", 12, 10, 12, 14, 16)),
            About = "Trau më i lartë se 60 cm merr shufra anësore Ø12 çdo ≤ 30 cm, të lidhura me C. Mbulesa e stafës 3 cm, e mbajtur me distancues; hapësira mes shufrave ≥ 2.5 cm dhe ≥ Ø.",
            Draw = (p, v) =>
            {
                double b = v["kb"], H = v["bh"], d = v["bd"], ds = v["bs"], k = Cov + ds + d / 2, c = Cov + ds / 2; int nt = v.Int("bt"), nb = v.Int("bb"), per = Math.Max(2, (int)((b - 2 * k) / (d + Math.Max(25, d))) + 1);
                p.Box(0, 0, b, H); p.Hoop(ds, c, c, b - c, H - c); void Rows(int n, double y, int dir) { for (int row = 0; n > 0; row++) { int m = Math.Min(n, per); p.Dots(d, m, k, y + dir * row * (d + 25), b - k, y + dir * row * (d + 25)); n -= m; } } Rows(nt, H - k, -1); Rows(nb, k, 1);
                int side = H > 600 ? Math.Max(1, (int)Math.Ceiling((H - 2 * k) / 300) - 1) : 0; for (int i = 1; i <= side; i++) { double y = k + (H - 2 * k) * i / (side + 1); p.Dot(v["kd"], Cov + ds + v["kd"] / 2, y); p.Dot(v["kd"], b - Cov - ds - v["kd"] / 2, y); p.Tie(ds, Cov + ds + v["kd"] / 2, y, b - Cov - ds - v["kd"] / 2, y); }
                foreach (var x in new[] { b * 0.3, b * 0.7 }) p.Fill(Layers.LeanFill, (x - 12, 0), (x + 12, 0), (x + 12, Cov), (x - 12, Cov));
                p.Note(b * 0.6, H - k, Top(v), Side.Right); p.Note(b * 0.6, k, Bot(v), Side.Right); if (side > 0) p.Note(b - Cov - ds, k + (H - 2 * k) / (side + 1), $"{side}+{side} Ø{v["kd"]} anësore, çdo ≤ 30 cm", Side.Right); if (side > 0) p.Note(b * 0.4, k + (H - 2 * k) * side / (side + 1), $"lidhëse C Ø{ds}, grepa 135°", Side.Left);
                p.Note(c, H * 0.42, $"stafë e mbyllur Ø{ds}, grepa 135° · 10Ø", Side.Left); p.Note(b * 0.3, Cov / 2, "distancues 3 cm", Side.Left); p.Below(0, b); p.AtRight(0, H);
            }
        };
        yield return new()
        {
            Id = "T-10", Cat = Beams, Name = "Tra i sheshtë mbi kolonë (plan)", Words = "i fshehur gjerësi", Inputs = Of(Column, Mm("ch", "Kolona: ana tjetër", 500, 200, 2000), Mm("kb", "Trau: gjerësia", 800, 300, 3000), Beam.Select(i => i.Key == "bh" ? i with { Value = 300 } : i.Key == "bt" ? i with { Value = 8 } : i).ToArray()),
            About = "Gjerësia e traut të sheshtë: bw ≤ min(bc + hw; 2bc) (EC8 5.4.1.2.1(3)). Pjesa më e madhe e shufrave kalon brenda bërthamës së kolonës; ato jashtë saj mbahen nga stafat.",
            Draw = (p, v) =>
            {
                double B = v["cb"], C = v["ch"], b = Math.Min(v["kb"], Math.Min(C + v["bh"], 2 * C)), L = 800, d = v["bd"], ds = v["bs"]; int n = v.Int("bt"), inn = Math.Max(2, n - 2 * (int)Math.Floor(n * 0.2)); double y0 = -b / 2, y1 = b / 2;
                p.CutBox(-L, y0, B + L, y1); p.Edge((-L, y0), (B + L, y0)); p.Edge((-L, y1), (B + L, y1)); p.Break(-L, y0, -L, y1); p.Break(B + L, y0, B + L, y1); p.Line(Layers.Concrete, 0.7, (0, -C / 2), (B, -C / 2), (B, C / 2), (0, C / 2), (0, -C / 2));
                p.Links(ds, v["bk"], B + 50, B + L - 40, y0 + Cov, y1 - Cov); p.Links(ds, v["bk"], -L + 40, -50, y0 + Cov, y1 - Cov); var ys = new List<double>(); double ci = C / 2 - 60; for (int i = 0; i < inn; i++) ys.Add(-ci + 2 * ci * i / (inn - 1)); int o = n - inn; for (int i = 0; i < o; i++) { double lo = C / 2 + 30, hi = b / 2 - Cov - ds - d / 2; if (hi <= lo) continue; double t = o / 2 <= 1 ? 1 : (i / 2) / (o / 2.0 - 1); ys.Add((i % 2 == 0 ? 1 : -1) * (lo + (hi - lo) * Math.Min(1, t))); }
                foreach (var y in ys) p.Bar(d, (-L, y), (B + L, y)); foreach (var (x, y) in new[] { (60.0, C / 2 - 60), (B - 60, C / 2 - 60), (B - 60, -C / 2 + 60), (60, -C / 2 + 60) }) p.Dot(v["cd"], x, y);
                p.Note(B + L * 0.6, ci, $"{inn}Ø{d} brenda bërthamës së kolonës (≥ 60%)", Side.Right); if (ys.Count > inn) p.Note(B + L * 0.6, ys[inn], $"{ys.Count - inn}Ø{d} jashtë saj", Side.Right); p.Note(-L * 0.45, y0 + b * 0.3, BeamHoop(v), Side.Left); p.Note(B * 0.5, C / 2, $"kolona {F(B)}×{F(C)}", Side.Left); p.Below(0, B); p.AtRight(y0, -C / 2, C / 2, y1);
            }
        };
        yield return new()
        {
            Id = "T-11", Cat = Beams, Name = "Fuga e betonimit të traut", Words = "ndërprerje punimi betonim", Inputs = Beam,
            About = "Betonimi ndërpritet në të tretën e mesme të hapësirës, ku prerja është më e vogël. Faqja del e ashpër dhe pingule me traun; shufrat vazhdojnë. Para betonimit tjetër pastrohet dhe laget.",
            Draw = (p, v) =>
            {
                double H = v["bh"], L = 2400, d = v["bd"], ds = v["bs"], k = Cov + ds + d / 2, m = L / 2; p.CutBox(0, 0, L, H); p.Edge((0, 0), (L, 0)); p.Edge((0, H), (L, H)); p.Break(0, 0, 0, H); p.Break(L, 0, L, H); p.Links(ds, v["bm"], 50, m - 60, Cov, H - Cov); p.Links(ds, v["bm"], m + 60, L - 50, Cov, H - Cov);
                p.Bar(d, (0, H - k), (L, H - k)); p.Bar(d, (0, k), (L, k)); p.Joint(m, 0, m, H); p.Note(m, H * 0.55, "fuga e betonimit: pingule, e ashpër, e pastruar", Side.Right); p.Note(m * 0.4, H - k, "shufrat kalojnë pa ndërprerje", Side.Left); p.Note(m * 0.6, H * 0.4, "betonimi i parë", Side.Left); p.Note(m * 1.6, H * 0.4, "betonimi i dytë", Side.Right);
                p.Note(m + 60, H * 0.25, "stafë 5–6 cm nga fuga në të dy anët", Side.Right); p.AtRight(0, H); p.Dim(0, 0, m, 0, -5, "1/3 ÷ 1/2 e hapësirës");
            }
        };
    }
}
