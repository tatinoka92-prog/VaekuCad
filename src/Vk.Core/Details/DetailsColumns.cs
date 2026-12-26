using Vk.Core.Drawing;

namespace Vk.Core.Details;

public static partial class DetailCatalog
{
    static IEnumerable<DetailEntry> ColumnDetails()
    {
        yield return new()
        {
            Id = "K-01", Cat = Columns, Name = "Mbivendosja e shufrave të kolonës në kat", Words = "lap kthesë 1:6 zona kritike", Scale = 25, Inputs = Of(Column, Mm("bh", "Trau: lartësia h", 600, 200, 2000)),
            About = "Shufrat e poshtme kthehen 1:6 brenda bërthamës dhe mbivendosen mbi soletë me ato të katit tjetër. Te mbivendosja dhe në zonat kritike stafat janë të dendura (EC8 5.4.3.2.2, 5.6.3).",
            Draw = (p, v) =>
            {
                double B = v["cb"], H = v["bh"], d = v["cd"], ds = v["cs"], l0 = v.Lap(d), E = 450, U = l0 + 350, D = 650, a = Cov + ds + d / 2, off = d + 6;
                p.Cut((0, -D), (B, -D), (B, 0), (B + E, 0), (B + E, H), (B, H), (B, H + U), (0, H + U), (0, H), (-E, H), (-E, 0), (0, 0)); p.Edge((0, -D), (0, 0), (-E, 0)); p.Edge((-E, H), (0, H), (0, H + U)); p.Edge((B, -D), (B, 0), (B + E, 0)); p.Edge((B, H + U), (B, H), (B + E, H));
                p.Break(0, -D, B, -D); p.Break(0, H + U, B, H + U); p.Break(-E, 0, -E, H); p.Break(B + E, 0, B + E, H); p.Rungs(ds, v["ck"], -D, H + U, Cov, B - Cov); int n = v.Int("cn"); double show = Math.Max(off, p.Mm(1.0));
                for (int i = 0; i < n; i++) { double x = a + (B - 2 * a) * i / (n - 1.0), s = i < n / 2.0 ? 1 : -1; p.Bar(d, (x, -D), (x, H - 6 * show), (x + s * show, H), (x + s * show, H + l0)); p.Bar(d, (x, H + 10), (x, H + U)); }
                p.Note(a, -D * 0.5, $"shufrat e katit poshtë Ø{d}", Side.Left); p.Note(a + show * 0.5, H - 3 * show, "kthesa 1:6 brenda nyjes", Side.Left); p.Note(B - a, H + U - 120, $"shufrat e katit sipër Ø{d}", Side.Right); p.Note(B - Cov, H + l0 * 0.55, $"stafa Ø{ds}/{F(v["ck"])} në gjithë mbivendosjen", Side.Right); p.Note(B - Cov, H * 0.5, "stafat edhe brenda nyjes", Side.Right); p.Note(B - Cov, -D * 0.4, "zona kritike poshtë traut", Side.Right);
                p.AtLeft(0, H, H + l0); p.Below(0, B); p.Say(-E * 0.55, H + 60, "KATI", HA.Center, 0, true);
            }
        };
        yield return new()
        {
            Id = "K-02", Cat = Columns, Name = "Nisja e kolonës nga themeli", Words = "ankera prije starter këmbë", Scale = 25, Inputs = Of(Column, Raft),
            About = "Prijet ulen deri mbi rrjetën e poshtme me këmbë 90° dhe mbahen nga dy–tri stafa brenda themelit. Mbi themel mbivendosen me shufrat e kolonës, me stafa të dendura.",
            Draw = (p, v) =>
            {
                double B = v["cb"], T = v["rh"], d = v["cd"], ds = v["cs"], l0 = v.Lap(d), E = 550, U = l0 + 300, a = Cov + ds + d / 2, rd = v["rd"], off = Math.Max(d + 4, p.Mm(1.0)), yb = 50 + 2 * rd + d / 2, foot = v.Leg(d); int n = v.Int("cn");
                p.Lean(-E - 40, -100, B + E + 40, 0); p.CutBox(-E, 0, B + E, T); p.CutBox(0, T, B, T + U); p.Edge((-E, 0), (B + E, 0)); p.Edge((-E, T), (0, T), (0, T + U)); p.Edge((B + E, T), (B, T), (B, T + U)); p.Break(-E, 0, -E, T); p.Break(B + E, 0, B + E, T); p.Break(0, T + U, B, T + U);
                p.Bar(rd, (-E, 50 + rd / 2), (B + E, 50 + rd / 2)); p.Every(rd, v["rs"], -E + 60, B + E - 40, 50 + rd * 1.5); p.Bar(rd, (-E, T - 50 - rd / 2), (B + E, T - 50 - rd / 2)); p.Every(rd, v["rs"], -E + 60, B + E - 40, T - 50 - rd * 1.5);
                p.Rungs(ds, Math.Max(200, (T - 250) / 2), 150 + yb, T - 100, Cov, B - Cov); p.Rungs(ds, v["ck"], T + 50, T + U, Cov, B - Cov);
                for (int i = 0; i < n; i++) { double x = a + (B - 2 * a) * i / (n - 1.0), s = i < n / 2.0 ? 1 : -1; p.Bar(d, (x - s * foot, yb + (i % 2) * (d + 4)), (x, yb + (i % 2) * (d + 4)), (x, T + l0)); p.Bar(d, (x + s * off, T + 10), (x + s * off, T + U)); }
                p.Note(a, T + l0 * 0.6, $"prijet Ø{d}, l0 = {F(l0)} cm mbi themel", Side.Left); p.Note(a - foot * 0.6, yb, $"këmba {F(foot)} cm mbi rrjetën e poshtme", Side.Left); p.Note(B - Cov, T + l0 * 0.4, $"stafa Ø{ds}/{F(v["ck"])}", Side.Right); p.Note(B - Cov, T * 0.5, "2–3 stafa brenda themelit", Side.Right); p.Note(B - a - off, T + U - 100, $"shufrat e kolonës Ø{d}", Side.Right); p.Note(B + E * 0.6, 50 + rd / 2, $"rrjeta e poshtme Ø{rd}/{F(v["rs"])}", Side.Right); p.Note(B + E * 0.6, -50, "beton i varfër 10 cm", Side.Right);
                p.AtLeft(0, T, T + l0); p.Below(0, B);
            }
        };
        yield return new()
        {
            Id = "K-03", Cat = Columns, Name = "Ndryshimi i seksionit të kolonës", Words = "reduktim zvogëlim kat", Scale = 25, Inputs = Of(Column, Mm("ke", "Kolona sipër: gjerësia", 400, 200, 2000), Mm("bh", "Trau: lartësia h", 600, 200, 2000)),
            About = "Kur ana hyn deri 7.5 cm, shufra kthehet 1:6 brenda nyjes. Kur hyn më shumë, shufrat e poshtme mbyllen me kthesë 90° nën soletë dhe të rejat ulen lbd poshtë saj.",
            Draw = (p, v) =>
            {
                double B = v["cb"], B2 = Math.Min(v["ke"], B), H = v["bh"], d = v["cd"], ds = v["cs"], l0 = v.Lap(d), lb = v.Anchor(d), E = 400, D = Math.Max(500, lb - H + 250), U = l0 + 250, a = Cov + ds + d / 2, step = B - B2; int n = v.Int("cn"); bool crank = step <= 75;
                p.Cut((0, -D), (B, -D), (B, 0), (B + E, 0), (B + E, H), (B2, H), (B2, H + U), (0, H + U), (0, H), (-E, H), (-E, 0), (0, 0)); p.Edge((0, -D), (0, 0), (-E, 0)); p.Edge((-E, H), (0, H), (0, H + U)); p.Edge((B, -D), (B, 0), (B + E, 0)); p.Edge((B2, H + U), (B2, H), (B + E, H));
                p.Break(0, -D, B, -D); p.Break(0, H + U, B2, H + U); p.Break(-E, 0, -E, H); p.Break(B + E, 0, B + E, H); p.Rungs(ds, v["ck"], -D, H - 60, Cov, B - Cov); p.Rungs(ds, v["ck"], H + 50, H + U, Cov, B2 - Cov); double g = Math.Max(d + 4, p.Mm(1));
                for (int i = 0; i < n; i++)
                {
                    double x = a + (B - 2 * a) * i / (n - 1.0), q = a + (B2 - 2 * a) * i / (n - 1.0); bool on = crank || q + g / 2 >= x - 1;
                    if (on) { p.Bar(d, (x, -D), (x, H - 6 * Math.Max(g, x - q)), (q + g, H), (q + g, H + l0)); p.Bar(d, (q, H + 10), (q, H + U)); }
                    else { double y = H - Cov - 20 - i * 12; p.Bar(d, (x, -D), (x, y), (x - Math.Min(v.Leg(d), B * 0.4), y)); p.Bar(d, (q - (i % 2) * g * 0.5, H - lb), (q - (i % 2) * g * 0.5, H + U)); }
                }
                p.Note(a, -D * 0.5, $"shufrat e katit poshtë Ø{d}", Side.Left); p.Note(a, H + U * 0.7, $"shufrat e katit sipër Ø{d}, l0 = {F(l0)} cm", Side.Left); if (!crank) { p.Note(B - a - 40, H - Cov - 20 - (n - 1) * 12, "mbyllen me kthesë 90° nën soletë", Side.Right); p.Note(a + (B2 - 2 * a) * (n - 1.0) / (n - 1), H - lb * 0.8, $"shufra të reja, lbd = {F(lb)} cm poshtë", Side.Right); }
                else p.Note(B - a, H - 3 * step, $"kthesa 1:6 (hyrja {F(step)} ≤ 7.5 cm)", Side.Right); p.Note(B2 - Cov, H + U * 0.4, $"stafa Ø{ds}/{F(v["ck"])}", Side.Right); p.Below(0, B); p.Above(0, B2); p.AtRight(0, H);
            }
        };
        yield return new()
        {
            Id = "K-04", Cat = Columns, Name = "Koka e kolonës te tarraca", Words = "mbyllja kati fundit", Inputs = Of(Column, Mm("bh", "Trau: lartësia h", 600, 200, 2000)),
            About = "Asnjë shufër nuk mbaron e hapur: të gjitha mbyllen me kthesë 90° nën rrjetën e sipërme, të alternuara në lartësi që të mos ngatërrohen.",
            Draw = (p, v) =>
            {
                double B = v["cb"], H = v["bh"], d = v["cd"], ds = v["cs"], E = 550, D = 600, a = Cov + ds + d / 2, leg = v.Leg(d); int n = v.Int("cn"); p.Cut((0, -D), (B, -D), (B, 0), (B + E, 0), (B + E, H), (-E, H), (-E, 0), (0, 0)); p.Edge((0, -D), (0, 0), (-E, 0)); p.Edge((B, -D), (B, 0), (B + E, 0)); p.Edge((-E, H), (B + E, H)); p.Break(0, -D, B, -D); p.Break(-E, 0, -E, H); p.Break(B + E, 0, B + E, H);
                p.Rungs(ds, v["ck"], -D, H - 110, Cov, B - Cov); for (int i = 0; i < n; i++) { double x = a + (B - 2 * a) * i / (n - 1.0), s = i < n / 2.0 ? -1 : 1, y = H - Cov - 25 - d / 2 - (i % 2) * (d + 12); p.Bar(d, (x, -D), (x, y), (x + s * leg, y)); }
                p.Note(a - leg * 0.6, H - Cov - 25 - d / 2, $"kthesë 90°, {F(leg)} cm, drejt traut", Side.Left); p.Note(B - Cov, H * 0.4, $"stafa Ø{ds}/{F(v["ck"])} deri lart", Side.Right); p.Note(B - a, -D * 0.5, $"shufrat e kolonës Ø{d}", Side.Right); p.Below(0, B); p.AtLeft(0, H); p.Level(B + E * 0.35, H, "tarraca");
            }
        };
        yield return new()
        {
            Id = "K-05", Cat = Columns, Name = "Prerja e kolonës me stafa të brendshme", Words = "seksion stafë mbyllur romb C", Scale = 10, Inputs = Of(Column, Mm("ch", "Kolona: ana tjetër", 400, 200, 2000), N("km", "Shufra në anën tjetër", 3, 2, 10)),
            About = "Çdo shufër e dytë mbahet nga cep stafe ose C me grepa 135°; largësia mes shufrave të mbajtura ≤ 20 cm (EC8 5.4.3.2.2(11)). Grepat alternohen në çdo stafë.",
            Draw = (p, v) =>
            {
                double B = v["cb"], C = v["ch"], d = v["cd"], ds = v["cs"], k = Cov + ds + d / 2, c = Cov + ds / 2; int n = v.Int("cn"), m = v.Int("km"); p.Box(0, 0, B, C); p.Hoop(ds, c, c, B - c, C - c);
                double X(int i) => k + (B - 2 * k) * i / (n - 1.0); double Y(int j) => k + (C - 2 * k) * j / (m - 1.0); double w = d / 2 + ds / 2;
                if (n >= 4) { int a = (n - 1) / 3, b = n - 1 - a; if (a < 1) { a = 1; b = n - 2; } p.Hoop(ds, X(a) - w, c, X(b) + w, C - c, 2); }
                else if (n == 3) p.Tie(ds, X(1), k, X(1), C - k); for (int j = 1; j < m - 1; j++) p.Tie(ds, k, Y(j), B - k, Y(j));
                for (int i = 0; i < n; i++) { p.Dot(d, X(i), k); p.Dot(d, X(i), C - k); } for (int j = 1; j < m - 1; j++) { p.Dot(d, k, Y(j)); p.Dot(d, B - k, Y(j)); }
                p.Note(X(n - 1), C - k, $"{2 * n + 2 * (m - 2)}Ø{d}", Side.Right); p.Note(c, C * 0.35, $"stafa e jashtme Ø{ds}/{F(v["ck"])}", Side.Left); if (n >= 4) p.Note(X(1) - w, C * 0.62, $"stafë e brendshme e mbyllur Ø{ds}/{F(v["ck"])}", Side.Left); if (m > 2) p.Note(B * 0.62, Y(1), $"C Ø{ds}/{F(v["ck"])}, grepa 135° në dy skajet", Side.Right);
                p.Note(B - Cov / 2, C * 0.2, "mbulesa e stafës 3 cm", Side.Right); p.Below(new[] { 0.0 }.Concat(Enumerable.Range(0, n).Select(X)).Append(B).ToArray()); p.Above(0, B); p.AtRight(0, C);
            }
        };
        yield return new()
        {
            Id = "K-06", Cat = Columns, Name = "Kolonë e mbjellë mbi tra", Words = "transferues mbi tra ndërpritet", Scale = 25, Inputs = Of(Column, Beam.Select(i => i.Key == "bh" ? i with { Value = 900 } : i).ToArray()),
            About = "Prijet e kolonës zbresin gjithë lartësinë e traut deri mbi shufrat e poshtme. Stafat e traut dendësohen nën kolonë dhe h anash saj; ngarkesa e kolonës hyn në llogaritjen e traut.",
            Draw = (p, v) =>
            {
                double B = v["cb"], H = v["bh"], d = v["cd"], ds = v["cs"], bd = v["bd"], bs = v["bs"], l0 = v.Lap(d), E = Math.Max(H, 700) + 150, U = l0 + 250, a = Cov + ds + d / 2, k = Cov + bs + bd / 2, yb = Cov + bs + bd + d / 2 + 5, off = Math.Max(d + 4, p.Mm(1)); int n = v.Int("cn");
                p.Cut((-E, 0), (B + E, 0), (B + E, H), (B, H), (B, H + U), (0, H + U), (0, H), (-E, H)); p.Edge((-E, 0), (B + E, 0)); p.Edge((-E, H), (0, H), (0, H + U)); p.Edge((B + E, H), (B, H), (B, H + U)); p.Break(-E, 0, -E, H); p.Break(B + E, 0, B + E, H); p.Break(0, H + U, B, H + U);
                p.Links(bs, v["bk"], -E + 30, B + E - 30, Cov, H - Cov); p.Rungs(ds, v["ck"], H + 50, H + U, Cov, B - Cov); p.Rungs(ds, 250, 200, H - 100, Cov, B - Cov); p.Bar(bd, (-E, k), (B + E, k)); p.Bar(bd, (-E, H - k), (B + E, H - k));
                for (int i = 0; i < n; i++) { double x = a + (B - 2 * a) * i / (n - 1.0), s = i < n / 2.0 ? 1 : -1; p.Bar(d, (x - s * v.Leg(d), yb + (i % 2) * (d + 4)), (x, yb + (i % 2) * (d + 4)), (x, H + l0)); p.Bar(d, (x + s * off, H + 10), (x + s * off, H + U)); }
                p.Note(a, H * 0.5, $"prijet Ø{d} deri mbi shufrat e poshtme", Side.Left); p.Note(a, H + l0 * 0.6, $"l0 = {F(l0)} cm", Side.Left); p.Note(B + E * 0.5, k, Bot(v), Side.Right); p.Note(B + E * 0.5, H - k, Top(v), Side.Right); p.Note(B + E * 0.35, H * 0.5, $"stafat e traut Ø{bs}/{F(v["bk"])} nën kolonë dhe h anash", Side.Right); p.Note(B - Cov, H + l0 * 0.4, $"stafat e kolonës Ø{ds}/{F(v["ck"])}", Side.Right);
                p.Below(-H, 0, B, B + H); p.AtLeft(0, H, H + l0);
            }
        };
        yield return new()
        {
            Id = "K-07", Cat = Columns, Name = "Kolona e rrumbullakët", Words = "rreth spirale unaza diametër", Scale = 10, Inputs = Of(Mm("kd", "Diametri", 500, 250, 1500), N("kn", "Shufra", 8, 6, 24), Dia("cd", "Ø kolonës", 20), St("cs", "Ø stafës së kolonës", 10), Mm("ck", "Hapi kritik i stafës", 100, 50, 250, 25)),
            About = "Unazë me mbivendosje dhe dy grepa 135° rreth shufrave, ose spirale me hap ≤ hapi kritik. Të paktën 6 shufra.",
            Draw = (p, v) =>
            {
                double D = v["kd"], r = D / 2, d = v["cd"], ds = v["cs"], q = r - Cov - ds / 2, k = r - Cov - ds - d / 2; int n = v.Int("kn"); p.Disc(r, r, D, Layers.ConcreteFill); p.Ring(r, r, D); p.Loop(ds, r, r, q);
                for (int i = 0; i < n; i++) p.Dot(d, r + k * Math.Cos((i * 360.0 / n + 90) * Math.PI / 180), r + k * Math.Sin((i * 360.0 / n + 90) * Math.PI / 180));
                p.Note(r + k * 0.7, r + k * 0.72, $"{n}Ø{d}", Side.Right); p.Note(r - q * 0.94, r - q * 0.34, $"unazë ose spirale Ø{ds}/{F(v["ck"])}", Side.Left); p.Note(r + r * 0.93, r - r * 0.3, "mbulesa 3 cm", Side.Right); p.Note(r - q * 0.4, r + q * 0.85, "mbivendosja me grepa 135°, e alternuar", Side.Left); p.Below(0, D);
            }
        };
    }
}
