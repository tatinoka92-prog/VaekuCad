using Vk.Core.Drawing;

namespace Vk.Core.Details;

/// <summary>Detajet e soletave dhe të travetave.</summary>
public static partial class DetailCatalog
{
    const double Cs = 25;
    static string SMesh(DetailValues v) => $"Ø{v["sd"]}/{F(v["ss"])}";
    /// <summary>Dy rrjetat e soletës në prerje: shufrat përgjatë x0–x1 dhe të prerat pingul.</summary>
    static void Nets(DetailPen p, DetailValues v, double x0, double x1, double y0, double h, bool top = true) { double d = v["sd"]; p.Bar(d, (x0, y0 + Cs + d / 2), (x1, y0 + Cs + d / 2)); p.Every(d, v["ss"], x0 + 60, x1 - 40, y0 + Cs + d * 1.5 + 2); if (!top) return; p.Bar(d, (x0, y0 + h - Cs - d / 2), (x1, y0 + h - Cs - d / 2)); p.Every(d, v["ss"], x0 + 60, x1 - 40, y0 + h - Cs - d * 1.5 - 2); }

    static IEnumerable<DetailEntry> SlabDetails()
    {
        yield return new()
        {
            Id = "S-01", Cat = Slabs, Name = "Skaji i lirë i soletës me U", Words = "buzë mbyllje kapëse", Scale = 10, Inputs = Of(Slab),
            About = "Skaji i lirë mbyllet me shufra U me krahë ≥ 2h dhe me dy shufra përgjatë buzës (EC2 9.3.1.4).",
            Draw = (p, v) =>
            {
                double h = v["sh"], d = v["sd"], leg = Num.Up(Math.Max(2 * h, 300), 50), L = leg + 450, a = Cs + d + 5; p.CutBox(0, 0, L, h); p.Edge((L, 0), (0, 0), (0, h), (L, h)); p.Break(L, 0, L, h); p.Bar(d, (L, Cs + d / 2), (Cs + 2 * d + 8, Cs + d / 2)); p.Bar(d, (L, h - Cs - d / 2), (Cs + 2 * d + 8, h - Cs - d / 2)); p.Every(d, v["ss"], leg * 0.55, L - 30, Cs + d * 1.5 + 2); p.Every(d, v["ss"], leg * 0.55, L - 30, h - Cs - d * 1.5 - 2);
                p.Bar(d, (Cs + leg, a + d), (Cs + d / 2, a + d), (Cs + d / 2, h - a - d), (Cs + leg, h - a - d)); foreach (var y in new[] { a + 2 * d + 8, h - a - 2 * d - 8 }) p.Dot(12, Cs + d + 9, y); p.Note(Cs + leg * 0.8, h - a - d, $"U Ø{d}/{F(v["ss"])}, krahët {F(leg)} cm (≥ 2h)", Side.Right); p.Note(Cs + d + 9, h - a - 2 * d - 8, "2Ø12 përgjatë buzës", Side.Left); p.Note(L * 0.92, h - Cs - d / 2, $"rrjeta e sipërme {SMesh(v)}", Side.Right); p.Note(L * 0.92, Cs + d / 2, $"rrjeta e poshtme {SMesh(v)}", Side.Right); p.AtLeft(0, h); p.Dim(Cs, 0, Cs + leg, 0, -6, F(leg));
            }
        };
        yield return new()
        {
            Id = "S-02", Cat = Slabs, Name = "Soleta mbi tra: shtesat sipër", Words = "mbështetje mes negativ 0.25L", Inputs = Of(Slab, Mm("kb", "Trau: gjerësia", 300, 150, 1500), Beam.Where(i => i.Key is "bh" or "bs" or "bd" or "bk").ToArray(), Mm("kl", "Hapësira e pastër", 5000, 1500, 12000, 100), Dia("kd", "Ø shtesës", 12), Mm("kk", "Hapi i shtesës", 200, 75, 300, 25)),
            About = "Mbi traun e mesit shtesat sipër shkojnë 0.25·ln nga faqja e traut në të dy anët. Rrjeta e poshtme kalon mbi mbështetje të paktën 10Ø; zakonisht mbivendoset aty.",
            Draw = (p, v) =>
            {
                double h = v["sh"], b = v["kb"], H = Math.Max(v["bh"], h + 100), d = v["sd"], r = Num.Up(0.25 * v["kl"], 50), L = Math.Min(r, 1100) + 300, e = Math.Min(r, 1100), ds = v["bs"], bd = v["bd"], k = Cov + ds + bd / 2, x0 = -b / 2, x1 = b / 2;
                p.Cut((x0 - L, 0), (x0, 0), (x0, h - H), (x1, h - H), (x1, 0), (x1 + L, 0), (x1 + L, h), (x0 - L, h)); p.Edge((x0 - L, 0), (x0, 0), (x0, h - H), (x1, h - H), (x1, 0), (x1 + L, 0)); p.Edge((x0 - L, h), (x1 + L, h)); p.Break(x0 - L, 0, x0 - L, h); p.Break(x1 + L, 0, x1 + L, h);
                Nets(p, v, x0 - L, x1 + L, 0, h); double yt = h - Cs - d - v["kd"] / 2 - 4 - d; p.Bar(v["kd"], (x0 - e, yt), (x1 + e, yt)); p.Hoop(ds, x0 + Cov + ds / 2, h - H + Cov + ds / 2, x1 - Cov - ds / 2, h - Cs - 2 * d - 6); p.Dots(bd, 3, x0 + k, h - H + k, x1 - k, h - H + k); p.Dots(bd, 3, x0 + k, h - Cs - 2 * d - 6 - ds - bd / 2, x1 - k, h - Cs - 2 * d - 6 - ds - bd / 2);
                p.Note(x1 + e * 0.8, yt, $"shtesa Ø{v["kd"]}/{F(v["kk"])}, 0.25·ln = {F(r)} cm nga faqja", Side.Right); p.Note(x1 + L * 0.9, h - Cs - d / 2, $"rrjeta e sipërme {SMesh(v)}", Side.Right); p.Note(x1 + L * 0.9, Cs + d / 2, $"rrjeta e poshtme {SMesh(v)}, kalon mbi tra", Side.Right); p.Note(x0 + Cov, h - H * 0.55, $"stafat e traut Ø{ds}/{F(v["bk"])}", Side.Left); p.Dim(x1, h, x1 + e, h, 6, F(r)); p.Dim(x0 - e, h, x0, h, 6, F(r)); p.AtLeft(0, h); p.Below(x0, x1);
            }
        };
        yield return new()
        {
            Id = "S-03", Cat = Slabs, Name = "Shufrat rreth hapjes në soletë", Words = "vrimë shaft plan diagonale", Scale = 25, Inputs = Of(Slab, Mm("ka", "Hapja: gjerësia", 800, 200, 5000), Mm("kb", "Hapja: gjatësia", 1000, 200, 5000), Dia("kd", "Ø shtesës", 14), N("kn", "Shufra në çdo anë", 2, 1, 6)),
            About = "Shufrat që priten vihen anash hapjes, poshtë dhe sipër, me ankorim l0 përtej cepit. Në cepa 2 shufra 45°. Buza mbyllet me U. Hapja mbi 1/4 e hapësirës kërkon tra ose llogari.",
            Draw = (p, v) =>
            {
                double a = v["ka"], b = v["kb"], d = v["kd"], lb = v.Lap(d), E = Math.Min(lb, 900) + 200, l = Math.Min(lb, 900); int n = v.Int("kn"); p.CutBox(-E, -E, a + E, b + E); p.Hole((0, 0), (a, 0), (a, b), (0, b)); p.Thin((0, 0), (a, b)); p.Thin((0, b), (a, 0)); p.Break(-E, -E, -E, b + E); p.Break(a + E, -E, a + E, b + E); p.Break(-E, -E, a + E, -E); p.Break(-E, b + E, a + E, b + E);
                for (int i = 0; i < n; i++) { double q = 40 + 60 * i; p.Bar(d, (-q, -l), (-q, b + l)); p.Bar(d, (a + q, -l), (a + q, b + l)); p.Bar(d, (-l, -q), (a + l, -q)); p.Bar(d, (-l, b + q), (a + l, b + q)); } double w = 350, o = 50; foreach (var (x, y, sx, sy) in new[] { (0.0, 0.0, -1, -1), (a, 0.0, 1, -1), (a, b, 1, 1), (0.0, b, -1, 1) }) p.Bar(12, (x + sx * (o + w), y + sy * (o - w)), (x + sx * (o - w), y + sy * (o + w)));
                double s = v["ss"]; for (double y = 60; y < b - 20; y += s) { p.Link(v["sd"], (-300, y), (-25, y)); p.Link(v["sd"], (a + 25, y), (a + 300, y)); } for (double x = 60; x < a - 20; x += s) { p.Link(v["sd"], (x, -300), (x, -25)); p.Link(v["sd"], (x, b + 25), (x, b + 300)); }
                p.Note(a + 40, b * 0.65, $"{n}Ø{d} poshtë + {n}Ø{d} sipër në çdo anë", Side.Right); p.Note(a + l * 0.9, b + 40, $"l0 = {F(lb)} cm përtej cepit", Side.Right); p.Note(-o - w * 0.5, w * 0.5 - o, "2Ø12 të pjerrëta 45° në çdo cep", Side.Left); p.Note(-200, b * 0.7, $"U {SMesh(v)} përgjatë buzës", Side.Left); p.Below(0, a); p.AtLeft(0, b);
            }
        };
        yield return new()
        {
            Id = "S-04", Cat = Slabs, Name = "Ballkoni konsol", Words = "dalje pika uji zbritje konsol", Inputs = Of(Slab, Mm("kb", "Trau: gjerësia", 300, 150, 1500), Beam.Where(i => i.Key is "bh" or "bs" or "bd").ToArray(), Mm("kl", "Dalja", 1500, 400, 3000, 100), Mm("kz", "Zbritja nga dyshemeja", 50, 0, 300, 10), Dia("kd", "Ø kryesor", 12), Mm("kk", "Hapi", 125, 75, 250, 25)),
            About = "Hekuri kryesor është sipër dhe hyn në soletën e brendshme 1.5 herë daljen. Gjatë betonimit mbahet me kalorës. Në buzë pikore 2×2 cm që uji të mos kthehet nga poshtë.",
            Draw = (p, v) =>
            {
                double h = v["sh"], b = v["kb"], H = Math.Max(v["bh"], h + 100), z = v["kz"], l = v["kl"], d = v["sd"], kd = v["kd"], I = 1100, yo = h - z, ds = v["bs"], bd = v["bd"], k = Cov + ds + bd / 2, tb = Math.Max(120, h * 0.8);
                p.Cut((-I, 0), (0, 0), (0, h - H), (b, h - H), (b, yo - h), (b + l, yo - tb), (b + l, yo), (b, yo), (b, h), (-I, h)); p.Edge((-I, 0), (0, 0), (0, h - H), (b, h - H), (b, yo - h), (b + l, yo - tb), (b + l, yo), (b, yo), (b, h), (-I, h)); p.Break(-I, 0, -I, h); p.Hole((b + l - 60, yo - tb + (tb - h) * -60 / l * 0 - 2), (b + l - 40, yo - tb - 2), (b + l - 40, yo - tb + 20), (b + l - 60, yo - tb + 20));
                double yt = Math.Min(h, yo) - Cs - kd / 2 - (z > 0 ? 0 : 0); p.Bar(kd, (-I, yt), (b + l - Cs - 6, yt), (b + l - Cs - 6, yo - tb + Cs + 25)); double yb = yo - h + Cs + 6; p.Bar(8, (45, yb), (b, yb), (b + l - Cs - 20, yo - tb + Cs + 6)); p.Bar(d, (-I, Cs + d / 2), (b - 60, Cs + d / 2)); p.Every(d, v["ss"], -I + 60, -60, Cs + 1.5 * d + 2); p.Every(8, 200, b + 100, b + l - 60, yt - kd / 2 - 6);
                p.Hoop(ds, Cov + ds / 2, h - H + Cov + ds / 2, b - Cov - ds / 2, yt - kd / 2 - ds); p.Dots(bd, 3, k, h - H + k, b - k, h - H + k); p.Dots(bd, 3, k, yt - kd / 2 - 2 * ds - bd / 2, b - k, yt - kd / 2 - 2 * ds - bd / 2); p.Skin((b, h + 30), (b - 0, yo + 4), (b + l + 6, yo + 4), (b + l + 6, yo - 60));
                p.Note(b + l * 0.6, yt, $"hekuri kryesor Ø{kd}/{F(v["kk"])} sipër", Side.Right); p.Note(b + l * 0.6, yo - (h + (tb - h) * 0.6) + Cs + 6, "Ø8/20 poshtë (montimi)", Side.Right); p.Note(-I * 0.7, yt, $"hyn brenda ≥ 1.5·l = {F(1.5 * l)} cm", Side.Left); p.Note(-I * 0.6, Cs + d / 2, $"rrjeta e soletës {SMesh(v)}", Side.Left); p.Note(b + l - 50, yo - tb + 12, "pikore 2×2 cm", Side.Right); p.Note(b + l * 0.4, yo + 4, "hidroizolimi, pjerrësi 1.5–2%", Side.Right); if (z > 0) p.Note(b, h - z * 0.5, $"zbritja {F(z)} cm", Side.Left); p.Below(0, b, b + l); p.AtRight(yo - tb, yo); p.AtLeft(0, h);
            }
        };
        yield return new()
        {
            Id = "S-05", Cat = Slabs, Name = "Soletë me ndryshim kuote mbi tra", Words = "zbritje −15 banjë dhëmb", Inputs = Of(Slab, Mm("kb", "Trau: gjerësia", 300, 150, 1500), Beam.Where(i => i.Key is "bh" or "bs" or "bd").ToArray(), Mm("kz", "Ndryshimi i kuotës", 150, 20, 800, 10)),
            About = "Kur ndryshimi është më i vogël se lartësia e traut, trau mban të dyja soletat. Shufrat e sipërme të soletës së ulët ankorohen brenda stafave të traut; asnjë shufër nuk thyhet te cepi i brendshëm.",
            Draw = (p, v) =>
            {
                double h = v["sh"], b = v["kb"], z = v["kz"], H = Math.Max(v["bh"], h + z + 50), d = v["sd"], L = 900, ds = v["bs"], bd = v["bd"], k = Cov + ds + bd / 2, lb = v.Anchor(d, true); p.Cut((-L, 0), (0, 0), (0, h - H), (b, h - H), (b, -z), (b + L, -z), (b + L, h - z), (b, h - z), (b, h), (-L, h)); p.Edge((-L, 0), (0, 0), (0, h - H), (b, h - H), (b, -z), (b + L, -z)); p.Edge((b + L, h - z), (b, h - z), (b, h), (-L, h)); p.Break(-L, 0, -L, h); p.Break(b + L, -z, b + L, h - z);
                double yt = h - Cs - d / 2, yl = h - z - Cs - d / 2; p.Bar(d, (-L, yt), (b - Cov - 14, yt), (b - Cov - 14, yt - Math.Max(200, lb * 0.6))); p.Bar(d, (-L, Cs + d / 2), (b - Cov - 20, Cs + d / 2)); p.Bar(d, (b + L, yl), (Cov + 20, yl), (Cov + 20, yl - Math.Max(150, lb * 0.5))); p.Bar(d, (b + L, -z + Cs + d / 2), (Cov + 30, -z + Cs + d / 2)); p.Every(d, v["ss"], -L + 60, -50, Cs + d * 1.5 + 2); p.Every(d, v["ss"], -L + 60, -50, yt - d - 2); p.Every(d, v["ss"], b + 60, b + L - 40, -z + Cs + d * 1.5 + 2); p.Every(d, v["ss"], b + 60, b + L - 40, yl - d - 2);
                p.Hoop(ds, Cov + ds / 2, h - H + Cov + ds / 2, b - Cov - ds / 2, yt - d); p.Dots(bd, 3, k, h - H + k, b - k, h - H + k); p.Dots(bd, 3, k, yt - d - ds - bd / 2, b - k, yt - d - ds - bd / 2); p.Note(-L * 0.6, yt, $"rrjeta e sipërme {SMesh(v)}, kthesë 90° në tra", Side.Left); p.Note(b + L * 0.6, yl, $"rrjeta e sipërme {SMesh(v)}, ankoruar brenda stafave", Side.Right); p.Note(b + L * 0.6, -z + Cs + d / 2, "rrjeta e poshtme deri te faqja e largët e traut", Side.Right); p.Note(Cov, h - H * 0.8, $"stafat e traut Ø{ds}", Side.Left); p.Below(0, b); p.AtRight(-z, h - z, h); p.AtLeft(h - H, 0, h);
            }
        };
        yield return new()
        {
            Id = "S-06", Cat = Slabs, Name = "Kalorësi i rrjetës së sipërme", Words = "distancues karrige stol", Scale = 10, Inputs = Of(Slab, Dia("kd", "Ø kalorësit", 10, 8, 10, 12, 14)),
            About = "Rrjeta e sipërme mbahet me kalorës ≥ 1 copë/m², që të mos ulet kur shkelet. Këmbët mbështeten mbi rrjetën e poshtme, jo mbi armaturë.",
            Draw = (p, v) =>
            {
                double h = v["sh"], d = v["sd"], kd = v["kd"], L = 1000, y0 = Cs + 2 * d + kd / 2 + 2, y1 = h - Cs - 2 * d - kd / 2 - 2; p.CutBox(0, 0, L, h); p.Edge((0, 0), (L, 0)); p.Edge((0, h), (L, h)); p.Break(0, 0, 0, h); p.Break(L, 0, L, h); Nets(p, v, 0, L, 0, h); p.Line(Layers.Bar, Math.Max(0.4, kd * p.K), (L * 0.22, y0), (L * 0.36, y0), (L * 0.41, y1), (L * 0.63, y1), (L * 0.68, y0), (L * 0.82, y0)); foreach (var x in new[] { L * 0.12, L * 0.9 }) p.Fill(Layers.LeanFill, (x - 15, 0), (x + 15, 0), (x + 15, Cs), (x - 15, Cs));
                p.Note(L * 0.52, y1, $"kalorës Ø{kd}, ≥ 1 copë/m²", Side.Right); p.Note(L * 0.9, h - Cs - d / 2, $"rrjeta e sipërme {SMesh(v)}", Side.Right); p.Note(L * 0.95, Cs + d / 2, $"rrjeta e poshtme {SMesh(v)}", Side.Right); p.Note(L * 0.12, Cs / 2, "distancues 2.5 cm", Side.Left); p.Note(L * 0.25, y0, "këmba mbi rrjetën e poshtme", Side.Left); p.AtLeft(0, h);
            }
        };
        yield return new()
        {
            Id = "S-07", Cat = Slabs, Name = "Soleta me traveta: prerja tërthore", Words = "brinjë polisterol tullë bllok", Scale = 10, Inputs = Of(Mm("kr", "Brinja: gjerësia", 125, 80, 300, 5), Mm("kb", "Blloku: gjerësia", 500, 200, 1000), Mm("kv", "Blloku: lartësia", 230, 100, 500, 10), Mm("kt", "Betoni sipër", 70, 40, 150, 5), N("kn", "Shufra poshtë në brinjë", 2, 1, 4), Dia("kd", "Ø brinjës", 14), St("ks", "Ø stafës së brinjës"), Mm("kk", "Hapi i stafës", 200, 100, 300, 25)),
            About = "Betoni mbi blloqe ≥ 5 cm me rrjetë Ø8/20. Brinjët çdo ≤ 70 cm. Pranë trarëve lihet brez i plotë pa blloqe.",
            Draw = (p, v) =>
            {
                double r = v["kr"], b = v["kb"], hb = v["kv"], t = v["kt"], H = hb + t, d = v["kd"], ds = v["ks"], L = 2 * r + 2 * b; p.CutBox(0, 0, L + r * 0, H); double x = -b / 2 + 0; p.Edge((0, 0), (L, 0)); p.Edge((0, H), (L, H)); foreach (var (x0, x1) in new[] { (0.0, b / 2), (b / 2 + r, 1.5 * b + r), (1.5 * b + 2 * r, L) }) p.Foam(x0, 0, x1, hb); p.Break(0, 0, 0, H); p.Break(L, 0, L, H); int n = v.Int("kn"); _ = x;
                foreach (var x0 in new[] { b / 2, 1.5 * b + r }) { double c = 20 + ds / 2; p.Hoop(ds, x0 + c, c, x0 + r - c, H - 32); p.Dots(d, n, x0 + c + ds / 2 + d / 2, c + ds / 2 + d / 2, x0 + r - c - ds / 2 - d / 2, c + ds / 2 + d / 2); p.Dot(10, x0 + r / 2, H - 32 - 12); }
                p.Bar(8, (0, H - 24), (L, H - 24)); p.Every(8, 200, 60, L - 30, H - 34); p.Note(b / 2 + r * 0.6, 26 + d / 2, $"{n}Ø{d} poshtë në çdo brinjë", Side.Left); p.Note(1.5 * b + 2 * r - 24, hb * 0.6, $"stafa të mbyllura Ø{v["ks"]}/{F(v["kk"])}", Side.Right); p.Note(L * 0.9, H - 24, "rrjeta Ø8/20 në betonin sipër", Side.Right); p.Note(1.5 * b + 2 * r + (L - 1.5 * b - 2 * r) * 0.6, hb * 0.35, "blloku (polisterol ose tullë)", Side.Right); p.Note(b / 2 + r / 2, H - 44, "1Ø10 sipër", Side.Left); p.Below(b / 2, b / 2 + r, 1.5 * b + r, 1.5 * b + 2 * r); p.AtLeft(0, hb, H);
            }
        };
        yield return new()
        {
            Id = "S-08", Cat = Slabs, Name = "Travetat te trau", Words = "brezi i plotë mbështetje brinjë", Inputs = Of(Mm("kb", "Trau: gjerësia", 400, 150, 1500), Beam.Where(i => i.Key is "bh" or "bs" or "bd").Select(i => i.Key == "bh" ? i with { Value = 300 } : i).ToArray(), Mm("kv", "Blloku: lartësia", 230, 100, 500, 10), Mm("kt", "Betoni sipër", 70, 40, 150, 5), Mm("ke", "Brezi i plotë", 150, 0, 1000), Dia("kd", "Ø brinjës", 14), Mm("kl", "Hapësira e pastër", 5000, 1500, 12000, 100)),
            About = "Pranë traut brezi pa blloqe mban prerjen dhe shtypjen poshtë. Shufrat e brinjës hyjnë brenda stafave të traut ≥ 10Ø, sipër shtesa 0.25·ln.",
            Draw = (p, v) =>
            {
                double b = v["kb"], hb = v["kv"], t = v["kt"], H = hb + t, HB = Math.Max(v["bh"], H), e = v["ke"], d = v["kd"], L = e + 900, ds = v["bs"], bd = v["bd"], k = Cov + ds + bd / 2, x0 = -b / 2, x1 = b / 2, r = Num.Up(0.25 * v["kl"], 50); p.Cut((x0 - L, 0), (x0, 0), (x0, H - HB), (x1, H - HB), (x1, 0), (x1 + L, 0), (x1 + L, H), (x0 - L, H)); p.Edge((x0 - L, 0), (x0, 0), (x0, H - HB), (x1, H - HB), (x1, 0), (x1 + L, 0)); p.Edge((x0 - L, H), (x1 + L, H)); p.Foam(x0 - L, 0, x0 - e, hb); p.Foam(x1 + e, 0, x1 + L, hb); p.Break(x0 - L, 0, x0 - L, H); p.Break(x1 + L, 0, x1 + L, H);
                double y = 28 + d / 2; p.Bar(d, (x0 - L, y), (x1 - Cov - 14, y), (x1 - Cov - 14, y + 120)); p.Bar(d, (x1 + L, y + d + 3), (x0 + Cov + 14, y + d + 3), (x0 + Cov + 14, y + d + 123)); p.Bar(8, (x0 - L, H - 24), (x1 + L, H - 24)); double yt = H - 24 - 10 - 6; p.Bar(12, (x0 - Math.Min(r, L - 120), yt), (x1 + Math.Min(r, L - 120), yt));
                p.Hoop(ds, x0 + Cov + ds / 2, H - HB + Cov + ds / 2, x1 - Cov - ds / 2, H - 52); p.Dots(bd, 4, x0 + k, H - HB + k, x1 - k, H - HB + k); p.Dots(bd, 4, x0 + k, H - 52 - ds / 2 - bd / 2, x1 - k, H - 52 - ds / 2 - bd / 2); p.Note(x1 + L * 0.7, y + d + 3, $"shufrat e brinjës Ø{d}, me kthesë brenda stafave të traut", Side.Right); p.Note(x1 + (L - 120) * 0.8, yt, $"shtesa Ø12 mbi brinjë, 0.25·ln = {F(r)} cm", Side.Right); p.Note(x0 - L * 0.7, H - 24, "rrjeta Ø8/20", Side.Left); p.Note(x0 - e * 0.5, hb * 0.7, $"brez i plotë {F(e)} cm pa blloqe", Side.Left); p.Note(x0 - e - 200, hb * 0.35, "blloku", Side.Left); p.Below(x0 - e, x0, x1, x1 + e); p.AtLeft(0, hb, H);
            }
        };
        yield return new()
        {
            Id = "S-09", Cat = Slabs, Name = "Shpimi mbi kolonë (soletë pa trarë)", Words = "punching stafa integritet rrathë", Inputs = Of(Slab.Select(i => i.Key == "sh" ? i with { Value = 250 } : i).ToArray(), Column.Take(3).ToArray(), Dia("kd", "Ø i shtesave sipër", 16), Mm("kk", "Hapi i shtesave", 100, 75, 250, 25), N("kn", "Rreshta stafash", 4, 1, 8)),
            About = "Rreshti i parë i stafave 0.3–0.5d nga faqja e kolonës, të tjerët çdo ≤ 0.75d (EC2 9.4.3). Poshtë, mbi kolonë, kalojnë të paktën 2 shufra integriteti (EC2 9.4.1(3)).",
            Draw = (p, v) =>
            {
                double h = v["sh"], B = v["cb"], d = v["sd"], kd = v["kd"], ef = h - Cs - kd, s0 = Num.Down(0.5 * ef, 5), s = Num.Down(0.75 * ef, 5), D = 450; int n = v.Int("kn"); double L = s0 + (n - 1) * s + 500, x0 = -B / 2, x1 = B / 2; p.Cut((x0 - L, 0), (x0, 0), (x0, -D), (x1, -D), (x1, 0), (x1 + L, 0), (x1 + L, h), (x0 - L, h)); p.Edge((x0 - L, 0), (x0, 0), (x0, -D)); p.Edge((x1, -D), (x1, 0), (x1 + L, 0)); p.Edge((x0 - L, h), (x1 + L, h)); p.Break(x0 - L, 0, x0 - L, h); p.Break(x1 + L, 0, x1 + L, h); p.Break(x0, -D, x1, -D);
                p.Bar(d, (x0 - L, Cs + d / 2), (x1 + L, Cs + d / 2)); p.Every(d, v["ss"], x0 - L + 60, x1 + L - 40, Cs + d * 1.5 + 2); p.Bar(kd, (x0 - L, h - Cs - kd / 2), (x1 + L, h - Cs - kd / 2)); p.Every(kd, v["kk"], x0 - L + 60, x1 + L - 40, h - Cs - kd * 1.5 - 2); int cn = v.Int("cn"); double cd = v["cd"], a = 48; for (int i = 0; i < cn; i++) p.Bar(cd, (x0 + a + (B - 2 * a) * i / (cn - 1.0), -D), (x0 + a + (B - 2 * a) * i / (cn - 1.0), h - 60)); p.Bar(16, (x0 - 700, Cs + d * 2 + 14), (x1 + 700, Cs + d * 2 + 14));
                for (int i = 0; i < n; i++) foreach (int q in new[] { -1, 1 }) { double x = q * (B / 2 + s0 + i * s); p.Link(10, (x, Cs + 6), (x - 25, Cs + 6), (x - 25, h - Cs - 6), (x + 25, h - Cs - 6), (x + 25, Cs + 6), (x, Cs + 6)); }
                p.Note(x1 + L * 0.85, h - Cs - kd / 2, $"shtesa Ø{kd}/{F(v["kk"])} në të dy drejtimet", Side.Right); p.Note(x1 + s0 + 25, h * 0.5, $"{n} rreshta stafash shpimi Ø10: i pari {F(s0)} cm (≤ 0.5d), hapi {F(s)} cm (≤ 0.75d)", Side.Right); p.Note(x0 - 600, Cs + d * 2 + 14, "2Ø16 integriteti nëpër bërthamën e kolonës", Side.Left); p.Note(x0 - L * 0.85, Cs + d / 2, $"rrjeta e poshtme {SMesh(v)}", Side.Left); p.Below(x0, x1); p.AtLeft(0, h);
            }
        };
        yield return new()
        {
            Id = "S-10", Cat = Slabs, Name = "Parapeti në skajin e soletës", Words = "parmak atikë mur i ulët", Inputs = Of(Slab, Mm("kb", "Parapeti: trashësia", 150, 100, 400, 10), Mm("kh", "Parapeti: lartësia", 1000, 200, 2500), Dia("kd", "Ø parapetit", 10), Mm("kk", "Hapi", 200, 75, 300, 25)),
            About = "Prijet e parapetit dalin nga soleta si U: krahu i brendshëm mban përmbysjen dhe ankorohet në rrjetën e sipërme. Fuga e betonimit 5–10 cm mbi soletë, që uji të mos hyjë.",
            Draw = (p, v) =>
            {
                double h = v["sh"], b = v["kb"], Hp = v["kh"], d = v["kd"], sd = v["sd"], L = 900, l0 = v.Lap(d), c = 30, y0 = Cs + 2 * sd + 8, U = Math.Min(Hp, l0 + 500); p.Cut((0, 0), (L, 0), (L, h), (b, h), (b, h + U), (0, h + U)); p.Edge((L, 0), (0, 0), (0, h + U), (b, h + U), (b, h), (L, h)); p.Break(L, 0, L, h); Nets(p, v, 40, L, 0, h);
                p.Bar(d, (c, h + l0), (c, y0), (600, y0)); p.Bar(d, (b - c, h + l0), (b - c, y0 + d + 4), (b - c + 500, y0 + d + 4)); double g = Math.Max(d + 3, p.Mm(0.9)); p.Bar(d, (c + g, h + 80), (c + g, h + U - c), (b - c - g, h + U - c), (b - c - g, h + 80)); foreach (var x in new[] { c + g + d, b - c - g - d }) p.EveryY(8, 200, h + 60, h + U - 60, x); p.Joint(0, h + 60, b, h + 60);
                p.Note(b - c, h + l0 * 0.7, $"prijet U Ø{d}/{F(v["kk"])}, l0 = {F(l0)} cm", Side.Right); p.Note(b - c - g - d, h + U * 0.75, "horizontale Ø8/20 në dy faqet", Side.Right); p.Note(c + g + 4, h + U - c, "mbyllja sipër me U", Side.Right); p.Note(b * 0.5, h + 60, "fuga 5–10 cm mbi soletë", Side.Right); p.Note(L * 0.8, h - Cs - sd / 2, $"rrjeta e soletës {SMesh(v)}", Side.Right); p.Below(0, b); p.AtLeft(0, h, h + U);
            }
        };
        yield return new()
        {
            Id = "S-11", Cat = Slabs, Name = "Fuga e betonimit të soletës", Words = "ndërprerje punimi rrjetë metalike", Scale = 10, Inputs = Slab,
            About = "Ndërprerja bëhet në të tretën e mesme të hapësirës, me rrjetë metalike ose dërrasë me dhëmbë. Rrjetat vazhdojnë pa ndërprerje; faqja pastrohet dhe laget para betonimit tjetër.",
            Draw = (p, v) => { double h = v["sh"], L = 1200, d = v["sd"]; p.CutBox(0, 0, L, h); p.Edge((0, 0), (L, 0)); p.Edge((0, h), (L, h)); p.Break(0, 0, 0, h); p.Break(L, 0, L, h); Nets(p, v, 0, L, 0, h); p.Joint(L / 2, 0, L / 2, h); p.Note(L / 2, h * 0.5, "rrjetë metalike e humbur, faqe e ashpër", Side.Right); p.Note(L * 0.2, h - Cs - d / 2, $"rrjetat {SMesh(v)} kalojnë pa ndërprerje", Side.Left); p.Note(L * 0.25, h * 0.45, "betonimi i parë", Side.Left); p.Note(L * 0.8, h * 0.45, "betonimi i dytë", Side.Right); p.AtLeft(0, h); }
        };
    }
}
