using Vk.Core.Drawing;

namespace Vk.Core.Details;

/// <summary>Detajet e mureve (në plan dhe në prerje).</summary>
public static partial class DetailCatalog
{
    const double Cw = 25;
    static Library.LibInput[] Edge => new[] { Mm("we", "Koloncina: gjatësia", 500, 250, 2000), N("wn", "Shufra në faqen e koloncinës", 4, 2, 10), Dia("wb", "Ø koloncinës", 16), St("wz", "Ø stafës së koloncinës"), Mm("wy", "Hapi i stafave", 100, 50, 250, 25) };
    static string Mesh(DetailValues v, char k) => $"Ø{v[k + "d"]}/{F(v[k + "s"])}"; static string MeshH(DetailValues v, char k) => $"Ø{v[k + "h"]}/{F(v[k + "k"])}";
    static string EdgeHoop(DetailValues v) => $"stafa të mbyllura Ø{v["wz"]}/{F(v["wy"])}";

    /// <summary>Shufrat e koloncinës drejtkëndëshe në plan me stafën e saj.</summary>
    static void Boundary(DetailPen p, DetailValues v, double x0, double y0, double x1, double y1, int n, bool alongX = true, int turn = 0)
    {
        double ds = v["wz"], d = v["wb"], c = Cw + ds / 2, k = Cw + ds + d / 2; p.Hoop(ds, x0 + c, y0 + c, x1 - c, y1 - c, turn);
        for (int i = 0; i < n; i++) { double t = i / (n - 1.0); if (alongX) { double x = x0 + k + (x1 - x0 - 2 * k) * t; p.Dot(d, x, y0 + k); p.Dot(d, x, y1 - k); if (n > 3 && i > 0 && i < n - 1 && i % 2 == 1) p.Tie(ds, x, y0 + k, x, y1 - k); } else { double y = y0 + k + (y1 - y0 - 2 * k) * t; p.Dot(d, x0 + k, y); p.Dot(d, x1 - k, y); if (n > 3 && i > 0 && i < n - 1 && i % 2 == 1) p.Tie(ds, x0 + k, y, x1 - k, y); } }
    }

    static IEnumerable<DetailEntry> WallDetails()
    {
        yield return new()
        {
            Id = "M-01", Cat = Walls, Name = "Skaji i murit (koloncina)", Words = "element skajor kunj fund muri", Scale = 15, Inputs = Of(Wall, Edge),
            About = "Në fund të murit shufrat vertikale mbyllen me stafa (EC8 5.4.3.4.2). Horizontalet hyjnë brenda koloncinës dhe mbyllen me kthesë.",
            Draw = (p, v) =>
            {
                double t = v["wt"], e = v["we"], L = e + 900, dh = v["wh"], dv = v["wd"], y0 = Cw + dh / 2, y1 = t - y0; p.CutBox(0, 0, L, t); p.Edge((L, 0), (0, 0), (0, t), (L, t)); p.Break(L, 0, L, t); double ds = v["wz"];
                p.Bar(dh, (L, Cw + ds + v["wb"] + dh), (60 + ds, Cw + ds + v["wb"] + dh), (60 + ds, t / 2 - 8)); p.Bar(dh, (L, t - Cw - ds - v["wb"] - dh), (60 + ds, t - Cw - ds - v["wb"] - dh), (60 + ds, t / 2 + 8)); Boundary(p, v, 0, 0, e, t, v.Int("wn"));
                double yv = Cw + dv / 2 + 4; p.Every(dv, v["ws"], e + v["ws"] * 0.7, L - 40, yv); p.Every(dv, v["ws"], e + v["ws"] * 0.7, L - 40, t - yv); p.Tie(8, e + v["ws"] * 1.7, yv, e + v["ws"] * 1.7, t - yv);
                p.Note(e * 0.5, t - Cw - v["wz"] / 2, EdgeHoop(v), Side.Left); p.Note(e - Cw - ds - 8, Cw + ds + 8, $"{2 * v.Int("wn")}Ø{v["wb"]} koloncina", Side.Right); p.Note(L - 120, t - Cw - ds - v["wb"] - dh, $"horizontale {MeshH(v, 'w')} brenda koloncinës, me kthesë", Side.Right); p.Note(e + v["ws"] * 0.7 + v["ws"], yv, $"vertikale {Mesh(v, 'w')}", Side.Right); p.Note(e + v["ws"] * 1.7, t * 0.5, "lidhëse C Ø8, 4 copë/m²", Side.Right);
                p.Below(0, e, L); p.AtLeft(0, t);
            }
        };
        yield return new()
        {
            Id = "M-02", Cat = Walls, Name = "Qoshja L e dy mureve", Words = "cep koloncinë kthesë bashkim", Scale = 20, Inputs = Of(Wall, Edge, Mm("wq", "Muri tjetër: trashësia", 250, 150, 1000)),
            About = "Te qoshja koloncina merr formën L: dy stafa të mbyllura që kryqëzohen në cep. Horizontalet e secilit mur ankorohen te faqja e largët e murit tjetër.",
            Draw = (p, v) =>
            {
                double t = v["wt"], q = v["wq"], e = v["we"], A = q + e + 550, B = t + e + 550, ds = v["wz"], d = v["wb"], k = Cw + ds + d / 2, c = Cw + ds / 2, dh = v["wh"], z = Cw + ds + d + dh; int n = v.Int("wn");
                p.Cut((0, 0), (A, 0), (A, t), (q, t), (q, B), (0, B)); p.Edge((A, 0), (0, 0), (0, B)); p.Edge((A, t), (q, t), (q, B)); p.Break(A, 0, A, t); p.Break(0, B, q, B);
                p.Bar(dh, (A, z), (z, z), (z, z + v.Leg(dh))); p.Bar(dh, (A, t - z), (z, t - z), (z, t - z + v.Leg(dh))); p.Bar(dh, (z + dh + 4, B), (z + dh + 4, z + dh + 4), (z + dh + 4 + v.Leg(dh), z + dh + 4)); p.Bar(dh, (q - z, B), (q - z, z + dh + 4), (q - z + v.Leg(dh), z + dh + 4));
                p.Hoop(ds, c, c, q + e - c, t - c, 1); p.Hoop(ds, c, c, q - c, t + e - c, 3); void At(double x, double y) => p.Dot(d, x, y);
                foreach (var x in new[] { k, q - k }) foreach (var y in new[] { k, t - k }) At(x, y); int m = Math.Max(1, n - 2); for (int i = 1; i <= m; i++) { double s = (double)i / m; At(q - k + (e) * s, k); At(q - k + e * s, t - k); At(k, t - k + e * s); At(q - k, t - k + e * s); }
                for (double x = q + e + v["ws"] * 0.6; x < A - 30; x += v["ws"]) { p.Dot(v["wd"], x, Cw + v["wd"] / 2 + 4); p.Dot(v["wd"], x, t - Cw - v["wd"] / 2 - 4); } for (double y = t + e + v["ws"] * 0.6; y < B - 30; y += v["ws"]) { p.Dot(v["wd"], Cw + v["wd"] / 2 + 4, y); p.Dot(v["wd"], q - Cw - v["wd"] / 2 - 4, y); }
                p.Note(q + e * 0.5, t - c, EdgeHoop(v) + ", një për çdo krah", Side.Right); p.Note(q - k + e, k, $"{4 + 4 * m}Ø{d} koloncina L", Side.Right); p.Note(A - 200, z, $"horizontale {MeshH(v, 'w')}, ankoruar te faqja e largët", Side.Right); p.Note(q - Cw - v["wd"] / 2 - 4, t + e + v["ws"] * 1.6, $"vertikale {Mesh(v, 'w')}", Side.Right); p.Note(z, z + v.Leg(dh) * 0.7, $"krahu {F(v.Leg(dh))} cm", Side.Left);
                p.Below(0, q, q + e); p.AtLeft(0, t, t + e);
            }
        };
        yield return new()
        {
            Id = "M-03", Cat = Walls, Name = "Bashkimi T i mureve", Words = "koloncinë degëzim", Scale = 20, Inputs = Of(Wall, Edge, Mm("wq", "Muri që vjen: trashësia", 250, 150, 1000)),
            About = "Koloncina T: një stafë e gjatë te muri që vazhdon dhe një që hyn te muri që vjen. Horizontalet e murit që vjen ankorohen te faqja e largët me kthesë.",
            Draw = (p, v) =>
            {
                double t = v["wt"], q = v["wq"], e = v["we"], f = Math.Max(200, e * 0.5), A = f + 550, B = e + 550, ds = v["wz"], d = v["wb"], k = Cw + ds + d / 2, c = Cw + ds / 2, dh = v["wh"], z = Cw + ds + d + dh; double x0 = -q / 2, x1 = q / 2;
                p.Cut((x0 - A, 0), (x1 + A, 0), (x1 + A, t), (x1, t), (x1, t + B), (x0, t + B), (x0, t), (x0 - A, t)); p.Edge((x0 - A, 0), (x1 + A, 0)); p.Edge((x0 - A, t), (x0, t), (x0, t + B)); p.Edge((x1 + A, t), (x1, t), (x1, t + B)); p.Break(x0 - A, 0, x0 - A, t); p.Break(x1 + A, 0, x1 + A, t); p.Break(x0, t + B, x1, t + B);
                p.Bar(dh, (x0 - A, z), (x1 + A, z)); p.Bar(dh, (x0 - A, t - z), (x1 + A, t - z)); p.Bar(dh, (x0 + z, t + B), (x0 + z, z + dh + 4), (x0 + z - v.Leg(dh), z + dh + 4)); p.Bar(dh, (x1 - z, t + B), (x1 - z, z + dh + 4), (x1 - z + v.Leg(dh), z + dh + 4));
                p.Hoop(ds, x0 - f + c, c, x1 + f - c, t - c, 1); p.Hoop(ds, x0 + c, c, x1 - c, t + e - c, 3); foreach (var x in new[] { x0 - f + k, x0 + k, x1 - k, x1 + f - k }) { p.Dot(d, x, k); p.Dot(d, x, t - k); } int m = Math.Max(1, v.Int("wn") - 2); for (int i = 1; i <= m; i++) { double y = t - k + e * i / m; p.Dot(d, x0 + k, y); p.Dot(d, x1 - k, y); }
                foreach (int s in new[] { -1, 1 }) for (double x = q / 2 + f + v["ws"] * 0.6; x < q / 2 + A - 30; x += v["ws"]) { p.Dot(v["wd"], s * x, Cw + v["wd"] / 2 + 4); p.Dot(v["wd"], s * x, t - Cw - v["wd"] / 2 - 4); } for (double y = t + e + v["ws"] * 0.6; y < t + B - 30; y += v["ws"]) { p.Dot(v["wd"], x0 + Cw + v["wd"] / 2 + 4, y); p.Dot(v["wd"], x1 - Cw - v["wd"] / 2 - 4, y); }
                p.Note(x1 - c, t + e * 0.6, EdgeHoop(v) + ", dy që kryqëzohen", Side.Right); p.Note(x1 + f - k, k, $"{8 + 2 * m}Ø{d} koloncina T", Side.Right); p.Note(x0 + z, t + B - 150, $"horizontale {MeshH(v, 'w')}, kthesë {F(v.Leg(dh))} cm te faqja e largët", Side.Left); p.Note(x0 - A + 120, t - z, "horizontalet e murit që vazhdon: pa ndërprerje", Side.Left); p.Note(x1 - Cw - 10, t + e + v["ws"] * 0.6, $"vertikale {Mesh(v, 'w')}", Side.Right);
                p.Below(x0 - f, x0, x1, x1 + f); p.AtRight(0, t, t + e);
            }
        };
        yield return new()
        {
            Id = "M-04", Cat = Walls, Name = "Muri që thyhet me kënd", Words = "kthesë kënd stafë e përkulur i pjerrët", Scale = 20, Inputs = Of(Wall, Edge.Select(i => i.Key == "we" ? i with { Value = 400 } : i).ToArray(), new Library.LibInput("wa", "Këndi mes mureve", "°", 150, 100, 172, 1)),
            About = "Ku muri ndryshon kënd vihet gjithmonë koloncinë: një stafë e mbyllur që përkulet bashkë me murin. Horizontalet e faqes së brendshme nuk thyhen: kryqëzohen dhe ankorohen te faqja tjetër.",
            Draw = (p, v) =>
            {
                double t = v["wt"], e = v["we"], L = e + 600, a = (180 - v["wa"]) * Math.PI / 180, ds = v["wz"], d = v["wb"], dh = v["wh"]; var u = new P2(Math.Cos(a), Math.Sin(a)); var n = u.Perp; double h = Math.Tan(a / 2);
                // faqja e poshtme thyhet te (0,0); e sipërme te (−t·tan(a/2), t)
                (double, double) W(double s, double q) { if (s < 0) return (s, q); var r = u * s + n * q; return (r.X, r.Y); } (double, double) K(double q) => (-q * h, q);
                p.Cut((-L, 0), (0, 0), W(L, 0), W(L, t), K(t), (-L, t)); p.Edge((-L, 0), (0, 0), W(L, 0)); p.Edge((-L, t), K(t), W(L, t)); p.Break(-L, 0, -L, t); var (bx, by) = W(L, 0); var (cx, cy) = W(L, t); p.Break(bx, by, cx, cy);
                double c = Cw + ds / 2, k = Cw + ds + d / 2, z = Cw + ds + d + dh; p.HoopOf(ds, new[] { (-e + c, c), K(c), W(e - c, c), W(e - c, t - c), K(t - c), (-e + c, t - c) }); int m = Math.Max(1, v.Int("wn") - 2);
                foreach (var q in new[] { k, t - k }) { var (x, y) = K(q); p.Dot(d, x, y); for (int i = 1; i <= m; i++) { double s = (e - k) * i / m; p.Dot(d, -s, q); var (x2, y2) = W(s, q); p.Dot(d, x2, y2); } }
                double lb = v.Anchor(dh); p.Bar(dh, (-L, z), K(z), W(L, z)); { var g = new P2(-(t - z) * h, t - z); var far = Math.Min(lb, (t - 2 * z) / Math.Max(0.12, Math.Sin(a))); p.Bar(dh, (-L, t - z), (g.X + far, t - z)); var w = g - u * far; p.Bar(dh, W(L, t - z), (w.X, w.Y)); }
                for (double s = e + v["ws"] * 0.6; s < L - 30; s += v["ws"]) foreach (var q in new[] { Cw + v["wd"] / 2 + 4, t - Cw - v["wd"] / 2 - 4 }) { p.Dot(v["wd"], -s, q); var (x, y) = W(s, q); p.Dot(v["wd"], x, y); }
                p.Note(-e * 0.6, c, EdgeHoop(v) + ", e përkulur me murin", Side.Left); var (nx, ny) = W(e - k, t - k); p.Note(nx, ny, $"{2 + 4 * m}Ø{d} koloncina", Side.Right); var (ox, oy) = W(L - 150, z); p.Note(ox, oy, $"horizontalet e jashtme {MeshH(v, 'w')}: thyhen me murin", Side.Right); p.Note(-L + 150, t - z, "horizontalet e brendshme: kryqëzohen, pa u thyer", Side.Left); p.Note(-L + 80, Cw + 10, $"vertikale {Mesh(v, 'w')}", Side.Left);
                p.Below(-e, 0); p.AtLeft(0, t); p.Say(0, -p.Mm(4), $"{Num.F(v["wa"], "0")}°", HA.Center, 0, true);
            }
        };
        yield return new()
        {
            Id = "M-05", Cat = Walls, Name = "Arkitra mbi derë", Words = "trau lidhës hapje portë", Scale = 25, Inputs = Of(Wall, Mm("ka", "Hapja: gjerësia", 1000, 500, 4000, 100), Mm("kh", "Arkitra: lartësia", 700, 200, 2000), N("kn", "Shufra sipër dhe poshtë", 3, 2, 8), Dia("kd", "Ø arkitrës", 16), St("ks", "Ø stafës"), Mm("kk", "Hapi i stafës", 100, 50, 250, 25)),
            About = "Shufrat e arkitrës futen në mur lbd përtej skajit të derës. Stafat mbyllin gjithë trashësinë; e para 5 cm nga skaji. Vertikalet e murit ndërpriten te dera dhe zëvendësohen anash saj.",
            Draw = (p, v) =>
            {
                double a = v["ka"], h = v["kh"], d = v["kd"], ds = v["ks"], lb = Math.Max(600, v.Anchor(d)), E = lb + 300, D = 900, k = 30 + ds + d / 2; p.CutBox(-E, 0, a + E, h); p.CutBox(-E, -D, 0, 1); p.CutBox(a, -D, a + E, 1); p.Edge((0, -D), (0, 0), (a, 0), (a, -D)); p.Edge((-E, h), (a + E, h)); p.Break(-E, -D, -E, h); p.Break(a + E, -D, a + E, h); p.Break(-E, -D, 0, -D); p.Break(a, -D, a + E, -D);
                foreach (var (x0, x1) in new[] { (-E + 60, -200.0), (a + 200, a + E - 60) }) { p.Links(v["wd"], v["ws"], x0, x1, -D, h); p.Rungs(v["wh"], v["wk"], -D + 80, h - 60, x0 < 0 ? -E : a + 25, x0 < 0 ? -25 : a + E); } foreach (var x in new[] { 45.0, 45 + 70 }) { p.Bar(16, (-x, -D), (-x, h - 40)); p.Bar(16, (a + x, -D), (a + x, h - 40)); }
                p.Links(ds, v["kk"], 50, a - 50, 30, h - 30); p.Bar(d, (-lb, k), (a + lb, k)); p.Bar(d, (-lb, h - k), (a + lb, h - k)); int sk = (int)Math.Max(0, Math.Ceiling((h - 2 * k) / 250) - 1); for (int i = 1; i <= sk; i++) p.Bar(10, (-v.Anchor(10), k + (h - 2 * k) * i / (sk + 1)), (a + v.Anchor(10), k + (h - 2 * k) * i / (sk + 1)));
                p.Note(a * 0.75, h - k, $"{v.Int("kn")}Ø{d} sipër", Side.Right); p.Note(a * 0.75, k, $"{v.Int("kn")}Ø{d} poshtë", Side.Right); p.Note(a * 0.35, h * 0.4, $"stafa të mbyllura Ø{ds}/{F(v["kk"])}", Side.Left); if (sk > 0) p.Note(a * 0.8, k + (h - 2 * k) / (sk + 1), $"{sk}+{sk} Ø10 anësore", Side.Right); p.Note(-lb, k, $"futen lbd = {F(lb)} cm në mur", Side.Left); p.Note(a + 45, -D * 0.6, "2+2Ø16 në skajet e derës", Side.Right);
                p.Below(-lb, 0, a, a + lb); p.AtRight(0, h);
            }
        };
        yield return new()
        {
            Id = "M-06", Cat = Walls, Name = "Hapja në mur (dritare)", Words = "rreth hapjes diagonale 45", Scale = 25, Inputs = Of(Wall, Mm("ka", "Hapja: gjerësia", 1200, 300, 4000, 100), Mm("kb", "Hapja: lartësia", 1000, 300, 3000, 100), Dia("kd", "Ø rreth hapjes", 16), N("kn", "Shufra në çdo anë", 2, 1, 6)),
            About = "Hekuri që pritet nga hapja vihet anash saj, me ankorim lbd përtej cepit, dhe në çdo cep 2 shufra të pjerrëta 45° kundër plasaritjes. Skajet mbyllen me U.",
            Draw = (p, v) =>
            {
                double a = v["ka"], b = v["kb"], d = v["kd"], lb = Math.Max(500, v.Anchor(d)), E = lb + 150; int n = v.Int("kn"); p.CutBox(-E, -E, a + E, b + E); p.Hole((0, 0), (a, 0), (a, b), (0, b)); p.Break(-E, -E, -E, b + E); p.Break(a + E, -E, a + E, b + E); p.Break(-E, -E, a + E, -E); p.Break(-E, b + E, a + E, b + E);
                double sv = v["ws"], sh = v["wk"]; for (double x = -E + 60; x < a + E - 30; x += sv) if (x < -n * 60 - 40 || x > a + n * 60 + 40) p.Link(v["wd"], (x, -E), (x, b + E)); else if (x > 30 && x < a - 30) { p.Link(v["wd"], (x, -E), (x, -30)); p.Link(v["wd"], (x, b + 30), (x, b + E)); }
                for (double y = -E + 60; y < b + E - 30; y += sh) if (y < -n * 60 - 40 || y > b + n * 60 + 40) p.Link(v["wh"], (-E, y), (a + E, y)); else if (y > 30 && y < b - 30) { p.Link(v["wh"], (-E, y), (-30, y)); p.Link(v["wh"], (a + 30, y), (a + E, y)); }
                for (int i = 0; i < n; i++) { double q = 45 + 60 * i; p.Bar(d, (-q, -lb), (-q, b + lb)); p.Bar(d, (a + q, -lb), (a + q, b + lb)); p.Bar(d, (-lb, -q), (a + lb, -q)); p.Bar(d, (-lb, b + q), (a + lb, b + q)); }
                double w = Math.Max(300, lb * 0.55), o = 55; foreach (var (x, y, sx, sy) in new[] { (0.0, 0.0, -1, -1), (a, 0.0, 1, -1), (a, b, 1, 1), (0.0, b, -1, 1) }) p.Bar(12, (x + sx * (o + w), y + sy * (o - w)), (x + sx * (o - w), y + sy * (o + w)));
                p.Thin((0, 0), (a, b)); p.Thin((0, b), (a, 0)); p.Note(a + 45, b * 0.6, $"{n}Ø{d} në çdo anë dhe faqe", Side.Right); p.Note(a + lb * 0.9, b + 45, $"kalojnë cepin lbd = {F(lb)} cm", Side.Right); p.Note(a + o + w * 0.6, w * 0.6 - o, "2Ø12 të pjerrëta 45° në çdo cep", Side.Right); p.Note(-E + 60, b * 0.3, $"vertikale {Mesh(v, 'w')}", Side.Left); p.Note(-E * 0.7, b * 0.7, $"horizontale {MeshH(v, 'w')}, mbyllen me U te hapja", Side.Left); p.Below(0, a); p.AtLeft(0, b);
            }
        };
        yield return new()
        {
            Id = "M-07", Cat = Walls, Name = "Soleta e ndërmjetme te muri", Words = "lidhje soletë mur mbivendosje kati", Inputs = Of(Wall, Slab),
            About = "Vertikalet e murit kalojnë nëpër soletë dhe mbivendosen mbi të. Rrjeta e poshtme e soletës hyn deri te faqja e largët e murit; e sipërmja kthehet poshtë me kthesë 90°.",
            Draw = (p, v) =>
            {
                double t = v["wt"], h = v["sh"], dv = v["wd"], dh = v["wh"], l0 = v.Lap(dv), U = l0 + 250, D = 600, L = 1000, k = Cw + dh + dv / 2, off = Math.Max(dv + 3, p.Mm(0.9)), sd = v["sd"]; p.Cut((0, -D), (t, -D), (t, 0), (t + L, 0), (t + L, h), (t, h), (t, h + U), (0, h + U)); p.Edge((0, -D), (0, h + U)); p.Edge((t, -D), (t, 0), (t + L, 0)); p.Edge((t, h + U), (t, h), (t + L, h)); p.Break(0, -D, t, -D); p.Break(0, h + U, t, h + U); p.Break(t + L, 0, t + L, h);
                foreach (var (x, s) in new[] { (k, 1), (t - k, -1) }) { p.Bar(dv, (x, -D), (x, h + l0)); p.Bar(dv, (x + s * off, h + 10), (x + s * off, h + U)); } foreach (var x in new[] { Cw + dh / 2, t - Cw - dh / 2 }) p.EveryY(dh, v["wk"], -D + 80, h + U - 40, x);
                p.Bar(sd, (t + L, 25 + sd / 2), (Cw + dh + dv + 8, 25 + sd / 2)); double leg = Math.Max(150, h - 60); p.Bar(sd, (t + L, h - 25 - sd / 2), (Cw + dh + dv + 8, h - 25 - sd / 2), (Cw + dh + dv + 8, h - 25 - sd / 2 - leg - 60)); p.Every(sd, v["ss"], t + 60, t + L - 40, 25 + sd * 1.5 + 2); p.Every(sd, v["ss"], t + 60, t + L - 40, h - 25 - sd * 1.5 - 2);
                p.Joint(0, h, t, h); p.Joint(0, 0, t, 0); p.Note(k, h + l0 * 0.6, $"vertikale {Mesh(v, 'w')}, l0 = {F(l0)} cm", Side.Left); p.Note(Cw + dh / 2, -D * 0.5, $"horizontale {MeshH(v, 'w')}", Side.Left); p.Note(t + L * 0.6, h - 25 - sd / 2, $"rrjeta e sipërme Ø{sd}/{F(v["ss"])}, kthesë 90° në mur", Side.Right); p.Note(t + L * 0.6, 25 + sd / 2, $"rrjeta e poshtme Ø{sd}/{F(v["ss"])} deri te faqja e largët", Side.Right); p.Note(t * 0.8, h, "fuga e betonimit, e pastruar", Side.Right); p.Below(0, t); p.AtRight(0, h); p.AtLeft(h, h + l0);
            }
        };
        yield return new()
        {
            Id = "M-08", Cat = Walls, Name = "Koka e murit te soleta e fundit", Words = "kapak mbyllja lart tarracë", Inputs = Of(Wall, Slab),
            About = "Vertikalet e murit mbyllen me kthesë brenda soletës, shufrat e sipërme të soletës ulen në mur: qoshja punon si e ngurtë. Asnjë shufër nuk mbaron e hapur.",
            Draw = (p, v) =>
            {
                double t = v["wt"], h = v["sh"], dv = v["wd"], dh = v["wh"], sd = v["sd"], D = 1000, L = 1100, k = Cw + dh + dv / 2, l = v.Lap(sd), y = h - 25 - sd / 2; p.Cut((0, -D), (t, -D), (t, 0), (t + L, 0), (t + L, h), (0, h)); p.Edge((0, -D), (0, h), (t + L, h)); p.Edge((t, -D), (t, 0), (t + L, 0)); p.Break(0, -D, t, -D); p.Break(t + L, 0, t + L, h);
                p.Bar(dv, (k, -D), (k, y - sd - dv / 2 - 4), (k + Math.Max(400, v.Leg(dv)), y - sd - dv / 2 - 4)); p.Bar(dv, (t - k, -D), (t - k, y - sd - 1.5 * dv - 10), (t - k + 250, y - sd - 1.5 * dv - 10)); p.Bar(sd, (t + L, y), (k + dv + 8, y), (k + dv + 8, Math.Max(-D + 80, y - l))); p.Bar(sd, (t + L, 25 + sd / 2), (k + dv + 8, 25 + sd / 2)); p.Every(sd, v["ss"], t + 60, t + L - 40, y - sd - 2); p.Every(sd, v["ss"], t + 60, t + L - 40, 25 + sd * 1.5 + 2);
                foreach (var x in new[] { Cw + dh / 2, t - Cw - dh / 2 }) p.EveryY(dh, v["wk"], -D + 80, -20, x); p.Dots(12, 2, k + 16, y - sd - dv - 20, t - k - 16, y - sd - dv - 26);
                p.Note(k, -D * 0.6, $"vertikale {Mesh(v, 'w')}, mbyllen me kthesë në soletë", Side.Left); p.Note(t + L * 0.6, y, $"rrjeta e sipërme Ø{sd}/{F(v["ss"])}, ulet {F(l)} cm në mur", Side.Right); p.Note(t + L * 0.6, 25 + sd / 2, $"rrjeta e poshtme Ø{sd}/{F(v["ss"])}", Side.Right); p.Note(t - Cw - dh / 2, -D * 0.5, $"horizontale {MeshH(v, 'w')}", Side.Right); p.Note(k + 16, y - sd - dv - 20, "2Ø12 përgjatë kokës së murit", Side.Left); p.Below(0, t); p.AtRight(0, h);
            }
        };
        yield return new()
        {
            Id = "M-09", Cat = Walls, Name = "Muri i bazamentit: këmba", Words = "hidroizolim waterstop drenazh themel dhe", Scale = 20, Inputs = Of(Base, Raft.Select(i => i.Key == "rh" ? i with { Value = 600 } : i).ToArray()),
            About = "Prijet dalin nga pllaka me këmbë 90°; në fugë shirit ujëndalës. Hidroizolimi kalon nën pllakë, ngjitet te muri pa ndërprerje mbi fileto 5×5 cm dhe mbrohet me XPS e fletë drenazhuese.",
            Draw = (p, v) =>
            {
                double t = v["ut"], T = v["rh"], dv = v["ud"], dh = v["uh"], rd = v["rd"], l0 = v.Lap(dv), toe = 200, U = l0 + 350, L = 950, k = 40 + dh + dv / 2, kt = t - 25 - dh - dv / 2, off = Math.Max(dv + 3, p.Mm(0.9)), so = toe + 420;
                p.Soil((-so, -450), (t + L, -450), (t + L, -300), (-toe - 100, -300), (-toe - 100, -150), (-so, -150)); p.Soil((-so, T + 420), (-70, T + 420), (-70, T + U), (-so, T + U)); p.Gravel((-so, -150), (-toe - 106, -150), (-toe - 106, 0), (-toe - 12, 0), (-toe - 12, T + 10), (-75, T + 10), (-75, T + 420), (-so, T + 420)); p.GravelBox(-toe - 100, -300, t + L, -150);
                p.Lean(-toe - 100, -150, t + L, -50); p.Lean(-toe, -50, t + L, 0); p.Cut((-toe, 0), (t + L, 0), (t + L, T), (t, T), (t, T + U), (0, T + U), (0, T), (-toe, T)); p.Edge((t + L, 0), (-toe, 0), (-toe, T), (0, T), (0, T + U)); p.Edge((t + L, T), (t, T), (t, T + U)); p.Break(t + L, -450, t + L, T); p.Break(0, T + U, t, T + U);
                p.Fill(Layers.LeanFill, (-50, T), (0, T), (0, T + 50)); p.Foam(-58, T + 60, -8, T + U); p.Studs(-60, T + 60, T + U); p.Skin((t + L, -50), (-toe - 5, -50), (-toe - 5, T + 5), (-52, T + 5), (-4, T + 55), (-4, T + U)); p.Ring(-toe - 250, -40, 150); p.Ring(-toe - 250, -40, 128, Layers.Thin);
                double y0 = 50 + rd * 2 + dv / 2 + 4, leg = Math.Max(300, v.Leg(dv)); p.Bar(rd, (t + L, 50 + rd / 2), (-toe + 50 + rd / 2, 50 + rd / 2), (-toe + 50 + rd / 2, T - 60)); p.Bar(rd, (t + L, T - 50 - rd / 2), (-toe + 60 + rd * 1.5, T - 50 - rd / 2), (-toe + 60 + rd * 1.5, 110)); p.Every(rd, v["rs"], -toe + 130, t + L - 40, 50 + rd * 1.5); p.Every(rd, v["rs"], -toe + 130, t + L - 40, T - 50 - rd * 1.5);
                p.Bar(dv, (k + leg, y0), (k, y0), (k, T + l0)); p.Bar(dv, (kt + leg, y0 + dv + 4), (kt, y0 + dv + 4), (kt, T + l0)); p.Bar(dv, (k + off, T + 10), (k + off, T + U)); p.Bar(dv, (kt - off, T + 10), (kt - off, T + U)); foreach (var x in new[] { 40 + dh / 2, t - 25 - dh / 2 }) p.EveryY(dh, v["uk"], T + 60, T + U - 40, x);
                p.Joint(0, T, t, T); p.Stop(t / 2, T, 240); p.Note(t / 2, T + 80, "shirit ujëndalës PVC 24 cm në mes të fugës", Side.Right); p.Note(kt, T + l0 * 0.75, $"prijet {Mesh(v, 'u')}, l0 = {F(l0)} cm", Side.Right); p.Note(t - 25 - dh / 2, T + l0 * 0.5, $"horizontale {MeshH(v, 'u')}", Side.Right); p.Note(t + L * 0.6, T - 50 - rd / 2, $"rrjeta e pllakës {Mesh(v, 'r')}", Side.Right); p.Note(kt + leg * 0.7, y0 + dv + 4, $"këmba e prijeve {F(leg)} cm", Side.Right); p.Note(t + L * 0.75, -50, "hidroizolimi mbi betonin e varfër, mbrojtje 5 cm", Side.Right); p.Note(t + L * 0.5, -100, "beton i varfër 10 cm", Side.Right); p.Note(t + L * 0.4, -230, "çakëll i ngjeshur 15 cm", Side.Right);
                p.Note(-4, T + U * 0.8, "hidroizolimi vazhdon pa ndërprerje", Side.Left); p.Note(-30, T + U * 0.6, "XPS 5 cm", Side.Left); p.Note(-65, T + U * 0.45, "fletë drenazhuese me gjeotekstil", Side.Left); p.Note(-30, T + 20, "fileto 5×5 cm", Side.Left); p.Note(-toe - 250, 30, "tub drenazhi DN150 në zhavorr 16/32", Side.Left); p.Below(-toe, 0, t); p.AtRight(0, T);
            }
        };
        yield return new()
        {
            Id = "M-10", Cat = Walls, Name = "Muri i bazamentit: koka te terreni", Words = "hidroizolim fund PERDHE xokol", Scale = 20, Inputs = Of(Base, Slab, Mm("kt", "Soleta mbi terren", 150, 0, 1000, 10)),
            About = "Hidroizolimi ngjitet të paktën 30 cm mbi terren dhe mbaron nën profil metalik të silikonuar. Terreni jashtë ka pjerrësi 2% larg murit.",
            Draw = (p, v) =>
            {
                double t = v["ut"], h = v["sh"], g = -v["kt"], D = 1100, L = 900, dv = v["ud"], dh = v["uh"], sd = v["sd"], so = 700, k = 40 + dh + dv / 2, kt = t - 25 - dh - dv / 2, U = 550, y = h - 25 - sd / 2; double zt = h + g;
                p.Soil((-so, -D), (-70, -D), (-70, zt), (-so, zt - 14)); p.Cut((0, -D), (t, -D), (t, 0), (t + L, 0), (t + L, h), (t, h), (t, h + U), (0, h + U)); p.Edge((0, -D), (0, h + U)); p.Edge((t, -D), (t, 0), (t + L, 0)); p.Edge((t, h + U), (t, h), (t + L, h)); p.Break(0, -D, t, -D); p.Break(0, h + U, t, h + U); p.Break(t + L, 0, t + L, h);
                double top = Math.Min(h + U - 60, zt + 300); p.Foam(-58, -D, -8, zt); p.Studs(-60, -D, zt - 80); p.Skin((-4, -D), (-4, top)); p.Steel((-4, top + 20), (-22, top + 20), (-22, top - 25), (-14, top - 25), (-14, top + 12), (-4, top + 12)); p.Edge((-so, zt - 14), (-4, zt));
                p.Bar(dv, (k, -D), (k, h + U)); p.Bar(dv, (kt, -D), (kt, h + U)); foreach (var x in new[] { 40 + dh / 2, t - 25 - dh / 2 }) p.EveryY(dh, v["uk"], -D + 80, h + U - 40, x); p.Bar(sd, (t + L, y), (k + dv + 8, y), (k + dv + 8, y - 400)); p.Bar(sd, (t + L, 25 + sd / 2), (k + dv + 8, 25 + sd / 2)); p.Every(sd, v["ss"], t + 60, t + L - 40, y - sd - 2); p.Every(sd, v["ss"], t + 60, t + L - 40, 25 + 1.5 * sd + 2);
                p.Note(-18, top, "profil metalik i silikonuar", Side.Left); p.Note(-4, top - 60, "hidroizolimi ≥ 30 cm mbi terren", Side.Left); p.Note(-so * 0.6, zt - 10, "terreni, pjerrësi 2% larg murit", Side.Left); p.Note(-30, -D * 0.4, "XPS 5 cm dhe fletë drenazhuese", Side.Left); p.Note(-so * 0.5, -D * 0.6, "mbushje e ngjeshur në shtresa 25 cm", Side.Left); p.Note(t + L * 0.6, y, $"rrjeta e soletës Ø{sd}/{F(v["ss"])}, kthesë në mur", Side.Right); p.Note(kt, -D * 0.5, $"vertikale {Mesh(v, 'u')}", Side.Right); p.Note(t - 25 - dh / 2, -D * 0.75, $"horizontale {MeshH(v, 'u')}", Side.Right); p.Dim(-so * 0.35, zt, -so * 0.35, top, 0, F(top - zt)); p.Below(0, t); p.AtRight(0, h); p.Level(t + L * 0.45, h, "±0.00");
            }
        };
        yield return new()
        {
            Id = "M-11", Cat = Walls, Name = "Rrjetat e murit dhe distancuesit", Words = "lidhëse C mbulesë shirita", Scale = 10, Inputs = Wall,
            About = "Dy rrjeta, horizontalet nga jashtë. Lidhëset C me grepa 135° ≥ 4 copë/m² (EC2 9.6.4). Distancuesit mbajnë mbulesën 2.5 cm (4–5 cm nga dheu).",
            Draw = (p, v) =>
            {
                double t = v["wt"], dv = v["wd"], dh = v["wh"], s = v["ws"], L = Math.Max(900, 4.6 * s), yh = Cw + dh / 2, yv = Cw + dh + dv / 2; p.CutBox(0, 0, L, t); p.Edge((0, 0), (L, 0)); p.Edge((0, t), (L, t)); p.Break(0, 0, 0, t); p.Break(L, 0, L, t); p.Bar(dh, (0, yh), (L, yh)); p.Bar(dh, (0, t - yh), (L, t - yh)); var xs = new List<double>(); for (double x = s * 0.4; x < L - 30; x += s) { xs.Add(x); p.Dot(dv, x, yv); p.Dot(dv, x, t - yv); }
                for (int i = 1; i < xs.Count; i += 2) p.Tie(8, xs[i], yv, xs[i], t - yv); foreach (var x in new[] { xs[0] + s * 0.5, xs[2] + s * 0.5 }) { p.Fill(Layers.LeanFill, (x - 15, 0), (x + 15, 0), (x + 15, Cw), (x - 15, Cw)); p.Fill(Layers.LeanFill, (x - 15, t - Cw), (x + 15, t - Cw), (x + 15, t), (x - 15, t)); }
                p.Note(L * 0.85, t - yh, $"horizontale {MeshH(v, 'w')} (nga jashtë)", Side.Right); p.Note(xs[^1], yv, $"vertikale {Mesh(v, 'w')}", Side.Right); p.Note(xs[1], t * 0.55, "lidhëse C Ø8, grepa 135°, ≥ 4 copë/m²", Side.Left); p.Note(xs[0] + s * 0.5, Cw / 2, "distancues 2.5 cm", Side.Left); p.Below(xs.Take(4).ToArray()); p.AtLeft(0, t);
            }
        };
    }
}
