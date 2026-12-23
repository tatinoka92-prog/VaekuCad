using Vk.Core.Drawing;
using Vk.Core.Rules;
using static Vk.Core.Library.In;

namespace Vk.Core.Library;

using Dwg = Vk.Core.Drawing.Drawing;

/// <summary>Soletat (rrjeta, kalorësit, U-ja e skajit, shtesat, shpimi) dhe themelet (pilota, ankerat e kolonës).</summary>
static class LibSlabs
{
    const string Slab = "Soletat", Found = "Themelet";
    static readonly int[] Dias = { 8, 10, 12, 14, 16, 18, 20, 22, 25 };

    static LibInput H(double v = 200, double max = 1500) => Mm("h", "Trashësia h", v, 100, max, 10);

    /// <summary>Hapi më i madh i Urimit që jep As (mm²/m) dhe nuk kalon kufirin.</summary>
    static double Space(Urim r, double dia, double need, double smax) =>
        r.SlabSpacing.Select(x => (double)x).Where(x => x <= smax + 0.5).OrderByDescending(x => x).FirstOrDefault(x => Urim.Area(dia) * 1000 / x >= need - 1e-6, r.SlabSpacing.Min());

    public static IEnumerable<LibEntry> All() { yield return Mesh(); yield return Extras(); yield return Edge(); yield return Chair(); yield return Punch(); yield return Starters(); yield return Pile(); }

    // ================================================================= rrjeta

    static LibEntry Mesh() => new()
    {
        Id = "SO-01", Group = Slab, Name = "Rrjeta e soletës nga momenti", ShapeCode = "00",
        Where = new[] { "Çdo soletë monolite, poshtë në hapësirë dhe sipër mbi mbështetje." },
        Place = new[] { "Shtresa e parë është ajo me momentin më të madh (më afër faqes).", "Rrjeta shkon nga trau në tra pa ndërprerje; mbivendosja bëhet mbi tra.", "Distancuesit poshtë çdo 1 m, kalorësit nën rrjetën e sipërme." },
        Inputs = new[] { H(), Cover(25) with { Label = "Mbulesa c" }, Conc(), KnM("m", "Momenti MEd për 1 m", 25, 2000), Dia("dia", "Ø i rrjetës", 10, Dias), Mm("s", "Hapi", 0, 0, 300, 25, "0 = e zgjedh programi; një vlerë tjetër kontrollohet") },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double h = v["h"], c = v["c"], m = v["m"]; int dia = v.Int("dia"); double d = h - c - dia / 2.0;
            R.Head("Hekuri i nevojshëm");
            R.Calc("Lartësia efektive", "d = h − c − Ø/2", $"{F(h)} − {F(c)} − {F(dia / 2.0)}", $"{Cm(d)} cm");
            double mu = m * 1e6 / (1000 * d * d * r.Fcd), z = Math.Min(0.95 * d, d * (1 + Math.Sqrt(Math.Max(0, 1 - 2 * mu))) / 2), asM = m * 1e6 / (z * r.Fyd), amin = Eurocode.AsMinFlexure(1000, d, r.Fck, r.Fyk);
            bool ok = R.Check("Momenti i reduktuar", "μ = MEd/(b·d²·fcd) ≤ 0.295", $"{F(m)}·10^6/(1000·{F(d, "0")}²·{F(r.Fcd)})", F(mu, "0.000"), mu <= 0.295, "EC2 6.1");
            if (!ok) R.Note("Trashësia nuk mjafton për këtë moment: rrit h ose betonin.");
            R.Calc("Krahu i forcave", "z = d·(1 + √(1 − 2μ))/2 ≤ 0.95·d", "", $"{Cm(z)} cm");
            R.Calc("Nga momenti", "As = MEd/(z·fyd)", $"{F(m)}·10^6/({F(z, "0")}·{F(r.Fyd, "0")})", $"{F(asM / 100)} cm²/m", "EC2 6.1");
            R.Calc("Minimumi", "As,min = max(0.26·fctm/fyk; 0.0013)·b·d", $"{F(Eurocode.Fctm(r.Fck))}/{F(r.Fyk, "0")}", $"{F(amin / 100)} cm²/m", "EC2 9.2.1.1");
            double need = Math.Max(asM, amin), smax = Math.Min(3 * h, 400), s = v["s"] > 0 ? v["s"] : Space(r, dia, need, smax), have = Urim.Area(dia) * 1000 / s;
            R.Head("Zgjedhja");
            R.Check($"Ø{dia}/{Cm(s)}", "As = (π·Ø²/4)·1000/s", $"{F(Urim.Area(dia), "0.0")}·1000/{F(s, "0")}", $"{F(have / 100)} ≥ {F(need / 100)} cm²/m", have >= need - 1e-6);
            R.Check("Hapi kryesor", "s ≤ min(3·h; 400)", $"min({F(3 * h, "0")}; 400)", $"{Cm(s)} ≤ {Cm(smax)} cm", s <= smax + 0.5, "EC2 9.3.1.1(3)");
            double as2 = Math.Max(0.2 * have, amin), s2 = Space(r, dia, as2, Math.Min(3.5 * h, 450)); double have2 = Urim.Area(dia) * 1000 / s2;
            R.Check($"Drejtimi tjetër Ø{dia}/{Cm(s2)}", "≥ 20 % e hekurit kryesor", $"0.2·{F(have / 100)}", $"{F(have2 / 100)} ≥ {F(0.2 * have / 100)} cm²/m", have2 >= 0.2 * have, "EC2 9.3.1.1(2)");
            int n1 = (int)Math.Ceiling(1000 / s), n2 = (int)Math.Ceiling(1000 / s2);
            R.Bars.Add(new(1, "kryesore", dia, 1000, n1, "drejt")); R.Bars.Add(new(2, "drejtimi tjetër", dia, 1000, n2, "drejt")); R.Per = "1 m² (një rrjetë)";
            var D = R.Picture; double k = Fig.Pick(h, 40, 5, 10, 15, 20, 25), L = Math.Min(1200, 150 / k), kp = 1 / 15.0;
            Fig.Head(D, new P2(0, 200), "PRERJA", Fig.Sc(k)); var p = new Pen(D, new P2(12, 188 - h * k), k);
            Strip(p, L, h); p.Bar(dia, (20, c + dia / 2.0), (L - 20, c + dia / 2.0)); p.Dots(80, 80 + Math.Floor((L - 160) / s2) * s2, s2, c + 1.5 * dia, dia);
            p.Dim(0, 0, 0, h, 5); p.Dim(80, 0, 80 + s2, 0, -5); p.Dim(L, c + dia / 2.0, L, h, -6, $"d = {Cm(d)}");
            p.Lead(L * 0.45, c + dia / 2.0, 6, -12, $"Ø{dia}/{Cm(s)} kryesore"); p.Lead(80 + s2, c + 1.5 * dia, 6, h * k + 4, $"Ø{dia}/{Cm(s2)} drejtimi tjetër");
            double y2 = 188 - h * k - 30; Fig.Head(D, new P2(0, y2), "RRJETA NË PLAN (1 × 1 m)", Fig.Sc(kp)); var q = new Pen(D, new P2(12, y2 - 8 - 1000 * kp), kp);
            q.Rect(0, 0, 1000, 1000);
            for (double y = s / 2; y < 1000; y += s) q.Path(new P2[] { new(-60, y), new(1060, y) }, dia); for (double x = s2 / 2; x < 1000; x += s2) q.Path(new P2[] { new(x, -60), new(x, 1060) }, dia);
            q.Dim(-60, s / 2, -60, s * 1.5, 4); q.Dim(s2 / 2, -60, s2 * 1.5, -60, -4);
            R.Scale = $"{Fig.Sc(k)}, {Fig.Sc(kp)}";
        },
    };

    static void Strip(Pen p, double L, double h)
    {
        p.Fill((0, 0), (L, 0), (L, h), (0, h)); p.Edge((0, 0), (L, 0)); p.Edge((0, h), (L, h)); p.Break(0, 0, 0, h); p.Break(L, 0, L, h);
    }

    // ================================================================= shtesat mbi mbështetje

    static LibEntry Extras() => new()
    {
        Id = "SO-02", Group = Slab, Name = "Shtesat sipër mbi mbështetje", ShapeCode = "00",
        Where = new[] { "Mbi trarët dhe muret ku soleta vazhdon dhe momenti kalon rrjetën e sipërme.", "I njëjti parim te trarët: shtesat sipër deri 0.30·ln nga faqja." },
        Place = new[] { "Shtesa vihet në mes të dy shufrave të rrjetës, në të njëjtën shtresë.", "Shtrihet 0.25·ln përtej faqes në secilën anë (trarët 0.30·ln)." },
        Inputs = new[]
        {
            Mm("l1", "Drita majtas ln1", 5000, 1500, 12000, 100), Mm("l2", "Drita djathtas ln2", 4500, 1500, 12000, 100), Mm("bt", "Gjerësia e traut", 300, 150, 1500), Mm("ht", "Lartësia e traut", 500, 200, 1500), H(), Cover(25) with { Label = "Mbulesa c" }, Conc(),
            KnM("m", "MEd mbi mbështetje për 1 m", 45, 2000), Dia("dr", "Ø i rrjetës", 10, Dias), Mm("sr", "Hapi i rrjetës", 200, 100, 250, 25), Dia("dia", "Ø i shtesës", 12, Dias),
        },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double h = v["h"], c = v["c"], bt = v["bt"], m = v["m"], sr = v["sr"]; int dia = v.Int("dia"), dr = v.Int("dr"); double d = h - c - Math.Max(dia, dr) / 2.0;
            double mu = m * 1e6 / (1000 * d * d * r.Fcd), need = Math.Max(WallDesign.AsBending(Math.Min(m, 0.45 * 1000 * d * d * r.Fcd / 1e6), d, r), Eurocode.AsMinFlexure(1000, d, r.Fck, r.Fyk)), mesh = Urim.Area(dr) * 1000 / sr, ex = Math.Max(0, need - mesh);
            R.Head("Sa hekur mungon"); if (mu > 0.295) R.Check("Momenti i reduktuar", "μ = MEd/(b·d²·fcd) ≤ 0.295", "", F(mu, "0.000") + ": rrit trashësinë", false, "EC2 6.1");
            R.Calc("I nevojshëm", "As = MEd/(z·fyd)", $"d = {Cm(d)} cm", $"{F(need / 100)} cm²/m", "EC2 6.1"); R.Calc("Rrjeta e sipërme", $"Ø{dr}/{Cm(sr)}", "", $"{F(mesh / 100)} cm²/m"); R.Calc("Mungon", "As − As,rrjeta", $"{F(need / 100)} − {F(mesh / 100)}", $"{F(ex / 100)} cm²/m");
            double s = ex <= 0 ? sr : new[] { sr, sr / 2 }.FirstOrDefault(x => Urim.Area(dia) * 1000 / x >= ex, sr / 2), have = mesh + Urim.Area(dia) * 1000 / s;
            R.Check($"Shtesa Ø{dia}/{Cm(s)}", "As,rrjeta + As,shtesa ≥ As", $"{F(mesh / 100)} + {F(Urim.Area(dia) * 10 / s)}", $"{F(have / 100)} ≥ {F(need / 100)} cm²/m", have >= need - 1e-6);
            R.Head("Gjatësia");
            double ln = Math.Max(v["l1"], v["l2"]), reach = Num.Up(r.SlabExtraReach * ln, 50), lb = Eurocode.Anchorage(dia, r.Fck, r.Fyk, false), L = Num.Up(2 * reach + bt, r.LengthStep);
            R.Calc("Shtrirja nga faqja", "0.25·ln (drita më e madhe)", $"0.25·{F(ln, "0")}", $"{Cm(reach)} cm", "VAEKU"); R.Check("Ankorimi", "shtrirja ≥ lbd + d", $"{F(lb, "0")} + {F(d, "0")}", $"{Cm(reach)} ≥ {Cm(lb + d)} cm", reach >= lb + d, "EC2 9.2.1.3");
            R.Calc("Gjatësia e shufrës", "2·0.25·ln + b", $"2·{F(reach, "0")} + {F(bt, "0")}", $"{Cm(L)} cm");
            R.Bars.Add(new(1, "shtesa sipër", dia, L, (int)Math.Ceiling(1000 / s), "drejt")); R.Per = "1 m tra";
            var D = R.Picture; double ht = Math.Max(v["ht"], h), E = reach + 500, k = Fig.Pick(2 * E + bt, 190, 10, 15, 20, 25, 50);
            Fig.Head(D, new P2(0, 200), "PRERJA MBI TRA", Fig.Sc(k)); var p = new Pen(D, new P2(6 + E * k, 180 - ht * k), k);
            p.Fill((-E, ht - h), (0, ht - h), (0, 0), (bt, 0), (bt, ht - h), (bt + E, ht - h), (bt + E, ht), (-E, ht)); p.Edge((-E, ht), (bt + E, ht)); p.Edge((-E, ht - h), (0, ht - h), (0, 0), (bt, 0), (bt, ht - h), (bt + E, ht - h));
            p.Break(-E, ht - h, -E, ht); p.Break(bt + E, ht - h, bt + E, ht);
            double yt = ht - c - dr / 2.0, yb = ht - h + c + dr / 2.0; p.Bar(dr, (-E + 20, yt), (bt + E - 20, yt)); p.Bar(dr, (-E + 20, yb), (bt + E - 20, yb));
            p.Path(new P2[] { new(-reach, yt - dr * 1.6), new(bt + reach, yt - dr * 1.6) }, dia * 1.3); p.Dots(-E + 80, bt + E - 80, 200, yb + dr, dr);
            p.Dim(-reach, ht, 0, ht, 5); p.Dim(0, ht, bt, ht, 5); p.Dim(bt, ht, bt + reach, ht, 5); p.Dim(-reach, ht, bt + reach, ht, 11);
            p.Lead(-reach * 0.6, yt - dr * 1.6, -4, -(h * k + 7), $"(1) Ø{dia}/{Cm(s)} L={Num.Cm(L)}"); p.Lead(bt + reach * 0.6, yt, 4, -(h * k + 7), $"Ø{dr}/{Cm(sr)} rrjeta sipër");
            double y2 = 180 - ht * k - 22; Fig.Head(D, new P2(0, y2), "VENDI NË PLAN: SHTESAT MES SHUFRAVE", Fig.Sc(k)); double B = Math.Min(1000, 60 / k); var q = new Pen(D, new P2(6 + E * k, y2 - 8 - B * k), k);
            q.Fill((-E, 0), (bt + E, 0), (bt + E, B), (-E, B)); q.Edge((0, 0), (0, B)); q.Edge((bt, 0), (bt, B));
            for (double y = sr / 2; y < B; y += sr) q.Path(new P2[] { new(-E, y), new(bt + E, y) }, 6); for (double y = s == sr ? sr : sr / 4; y < B; y += s == sr ? sr : sr / 2) q.Path(new P2[] { new(-reach, y), new(bt + reach, y) }, 18);
            R.Scale = Fig.Sc(k);
        },
    };

    // ================================================================= U në skaj

    static LibEntry Edge() => new()
    {
        Id = "SO-03", Group = Slab, Name = "U në skajin e lirë", ShapeCode = "21",
        Where = new[] { "Skaji i lirë i soletës, ballkonet, hapjet pa tra dhe skaji i radierit." }, Place = new[] { "Një U për çdo shufër të rrjetës; këmbët sipër dhe poshtë përgjatë rrjetave.", "Brenda U-së 2 shufra përgjatë skajit, në qoshe." },
        Inputs = new[] { H(200, 2000), Cover(25) with { Label = "Mbulesa c" }, Conc(), Dia("dia", "Ø i U-së", 10, Dias), Mm("s", "Hapi", 200, 100, 300, 25), Dia("dr", "Ø i rrjetës", 10, Dias) },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double h = v["h"], c = v["c"], s = v["s"]; int dia = v.Int("dia"), dr = v.Int("dr");
            double lap = Num.Up(Eurocode.Lap(dia, r.Fck, r.Fyk, 1.5), 50), leg = Math.Max(Num.Up(2 * h, 50), lap), w = h - 2 * c - dia, len = Num.Up(2 * leg + w, r.LengthStep);
            R.Head("Këmbët"); R.Calc("Nga trashësia", "≥ 2·h", $"2·{F(h, "0")}", $"{Cm(2 * h)} cm", "EC2 9.3.1.4"); R.Calc("Mbivendosja me rrjetën", "l0 (α6 = 1.5)", "", $"{Cm(lap)} cm", "EC2 8.7.3"); R.Calc("Këmba", "max(2·h; l0), në 5 cm", "", $"{Cm(leg)} cm");
            R.Head("Kurrizi"); double nd = Eurocode.Mandrel(dia) + 2 * dia; R.Check("Vendi për kthesën", "h − 2c ≥ mandrina + 2Ø", $"{F(nd, "0")} mm", $"{Cm(h - 2 * c)} ≥ {Cm(nd)} cm", h - 2 * c >= nd, "EC2 8.3"); R.Check("Hapi", "s ≤ min(3·h; 400)", "", $"{Cm(s)} cm", s <= Math.Min(3 * h, 400) + 0.5, "EC2 9.3.1.1(3)");
            R.Bars.Add(new(1, "U në skaj", dia, len, (int)Math.Ceiling(1000 / s), "U")); R.Bars.Add(new(2, "përgjatë skajit", Math.Max(dr, 10), 1000, 2, "drejt")); R.Per = "1 m skaj";
            var D = R.Picture; double L = leg + 400, k = Fig.Pick(L, 150, 5, 10, 15, 20, 25, 50); Fig.Head(D, new P2(0, 200), "PRERJA NË SKAJ", Fig.Sc(k)); var p = new Pen(D, new P2(12, 182 - h * k), k);
            p.Fill((0, 0), (L, 0), (L, h), (0, h)); p.Edge((L, 0), (0, 0), (0, h), (L, h)); p.Break(L, 0, L, h);
            double a = c + dia / 2.0, o = (dia + dr) / 2.0 * 1.1; p.Bar(dr, (a + 70, a + o), (L - 20, a + o)); p.Bar(dr, (a + 70, h - a - o), (L - 20, h - a - o)); p.Bar(dia, (a + leg, a), (a, a), (a, h - a), (a + leg, h - a));
            double yy = a + o + dr; for (double x = c + dia + 8; x < L - 20; x += 200) { p.Dot(x, yy, dr); p.Dot(x, h - yy, dr); }
            p.Dim(c, h, a + leg, h, 5, Cm(leg)); p.Dim(0, 0, 0, h, 5); p.Lead(a + leg * 0.4, a, -4, -11, $"(1) UØ{dia}/{Cm(s)} L={Num.Cm(len)}"); p.Lead(L * 0.8, a + o, 5, -11, $"rrjeta Ø{dr}");
            double y2 = 182 - h * k - 30; Fig.Head(D, new P2(0, y2), "FORMA", Fig.Sc(k)); Fig.Flow(D, new[] { Fig.Free(1, Pen.Bent(dia, (leg, 0), (0, 0), (0, w), (leg, w)), dia, len, k, "një për çdo shufër të rrjetës", (leg, w + dia), "UØ") }, new P2(4, y2 - 8), 180);
            R.Scale = Fig.Sc(k);
        },
    };

    // ================================================================= kalorësit

    static LibEntry Chair() => new()
    {
        Id = "SO-04", Group = Slab, Name = "Kalorës (mbajtës i rrjetës së sipërme)", ShapeCode = "99",
        Where = new[] { "Radieri dhe soletat ku rrjeta e sipërme rri mbi të poshtmen.", "Mban peshën e rrjetës së sipërme dhe të punëtorëve deri në betonim; nuk është hekur llogaritjeje." },
        Place = new[] { "Këmbët mbi rrjetën e poshtme, pjesa e sipërme nën rrjetën e sipërme.", "1 copë për m² te radieri, 1 copë për 2 m² te gropa e ashensorit; në rreshta të zhvendosur." },
        Inputs = new[] { H(600, 3000), Cover(50) with { Label = "Mbulesa c" }, Dia("dp", "Ø i rrjetës poshtë", 16, 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32), Dia("dt", "Ø i rrjetës sipër", 16, 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32), new LibInput("A", "Sipërfaqja", "m²", 100, 1, 10000, 10), new LibInput("a1", "m² për 1 kalorës", "m²", 1, 0.5, 4, 0.5) },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double h = v["h"], c = v["c"]; int dp = v.Int("dp"), dt = v.Int("dt"); double dia = h <= 300 ? 10 : h <= 500 ? 14 : h <= 800 ? 16 : h <= 1200 ? 20 : 22, foot = h <= 300 ? 200 : 400, top0 = h <= 300 ? 300 : 500;
            double rise = Math.Max(40, Num.Down(h - 2 * c - 2 * dp - 2 * dt, 10)), L = Num.Up(2 * foot + 2 * rise + top0, 50), top = L - 2 * foot - 2 * rise; int n = Math.Max(1, (int)Math.Ceiling(v["A"] / v["a1"] - 1e-9));
            R.Head("Përmasat"); R.Calc("Lartësia", "h − 2·c − 2·Øposhtë − 2·Øsipër, në 1 cm poshtë", $"{F(h, "0")} − 2·{F(c, "0")} − 2·{dp} − 2·{dt}", $"{Cm(rise)} cm"); R.Calc("Ø sipas trashësisë", "h ≤ 80 → Ø16, ≤ 120 → Ø20, më shumë Ø22", "", $"Ø{F(dia)}", "VAEKU");
            R.Calc("Gjatësia", "2·këmba + 2·lartësia + sipër, në 5 cm", $"2·{F(foot, "0")} + 2·{F(rise, "0")} + {F(top, "0")}", $"{Cm(L)} cm"); R.Head("Sasia"); R.Calc("Copë", "A / (m² për copë)", $"{F(v["A"])} / {F(v["a1"])}", $"{n} copë");
            double each = 1.5 * v["a1"] / 2, ncr = Math.PI * Math.PI * 200000 * Math.PI * Math.Pow(dia, 4) / 64 / (rise * rise) / 1000; R.Check("Epja e këmbës", "Ncr = π²·E·I/H² ≥ 3·N (1.5 kN/m² mbi rrjetë)", $"3·{F(each)}", $"{F(ncr, "0.0")} ≥ {F(3 * each, "0.0")} kN", ncr >= 3 * each, "praktikë");
            R.Bars.Add(new(1, "kalorës", dia, L, n, "kalorës")); R.Per = $"{F(v["A"])} m²";
            var D = R.Picture; double W = top + 2 * foot + 400, k = Fig.Pick(Math.Max(W, h * 1.6), 160, 5, 10, 15, 20, 25, 50); Fig.Head(D, new P2(0, 210), "PRERJA", Fig.Sc(k)); var p = new Pen(D, new P2(12, 200 - h * k), k); Strip(p, W, h);
            double yb = c + dp / 2.0, yt = h - c - dt / 2.0, x0 = 200, y0 = c + 2 * dp + dia / 2, y1 = y0 + rise - dia; p.Bar(dp, (20, yb), (W - 20, yb)); p.Bar(dt, (20, yt), (W - 20, yt)); p.Dots(80, W - 80, 200, yb + dp, dp); p.Dots(80, W - 80, 200, yt - dt, dt);
            p.Bar(dia, (x0, y0), (x0 + foot, y0), (x0 + foot, y1), (x0 + foot + top, y1), (x0 + foot + top, y0), (x0 + 2 * foot + top, y0));
            p.Dim(x0, 0, x0 + foot, 0, -5); p.Dim(x0 + foot, 0, x0 + foot + top, 0, -5); p.Dim(x0 + foot + top, 0, x0 + 2 * foot + top, 0, -5); p.Dim(0, 0, 0, h, 5); p.Dim(x0 + foot, y0 - dia / 2, x0 + foot, y1 + dia / 2, 6);
            p.Txt(x0 + foot + top / 2, (y0 + y1) / 2, $"(1) Ø{F(dia)} L={Num.Cm(L)}", 0, 0, HA.Center, h: 2.0, bold: true);
            R.Scale = Fig.Sc(k);
        },
    };

    // ================================================================= shpimi

    static LibEntry Punch() => new()
    {
        Id = "SO-05", Group = Slab, Name = "Kunja kundër shpimit (shina)", ShapeCode = "", Use = LibUse.Conditional, UseNote = "Vetëm kur vEd > vRd,c në perimetrin 2d. Kunjat në shina janë produkt me miratim teknik; prodhuesi jep Ø dhe rezistencën.",
        Where = new[] { "Soleta pa trarë mbi kolona dhe radieri nën kolona, kur betoni nuk mjafton.", "EC2 Fig. 9.10: të njëjtat hapa vlejnë edhe për këmbë stafash të mbyllura." },
        Place = new[] { "Shinat dalin nga faqet e kolonës si yll; kunja e parë 0.3–0.5·d nga faqja.", "Hapi radial ≤ 0.75·d; largësia mes shinave ≤ 1.5·d brenda perimetrit 2d.", "Koka e kunjës arrin në nivelin e rrjetave sipër dhe poshtë." },
        Inputs = new[]
        {
            Mm("c1", "Kolona b", 400, 200, 1500), Mm("c2", "Kolona h", 400, 200, 1500), H(250), Cover(25) with { Label = "Mbulesa c" }, Conc(), Kn("V", "VEd në kolonë", 600, 20000), Dia("dt", "Ø rrjeta + shtesa sipër", 16, Dias), Mm("st", "Hapi sipër", 100, 75, 250, 25),
        },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double c1 = v["c1"], c2 = v["c2"], h = v["h"], c = v["c"], V = v["V"], fck = r.Fck; int dt = v.Int("dt"); double d = Math.Max(60, h - c - dt), rho = Math.Min(0.02, Urim.Area(dt) / (v["st"] * d)), beta = 1.15;
            double u0 = 2 * (c1 + c2), u1 = u0 + 4 * Math.PI * d, kk = Math.Min(2, 1 + Math.Sqrt(200 / d)), vrdc = Math.Max(0.12 * kk * Math.Pow(100 * rho * fck, 1 / 3.0), 0.035 * Math.Pow(kk, 1.5) * Math.Sqrt(fck)), ve0 = beta * V * 1000 / (u0 * d), ve1 = beta * V * 1000 / (u1 * d), vmax = 0.4 * 0.6 * (1 - fck / 250) * r.Fcd;
            R.Head("Kontrolli i shpimit (kolonë e brendshme)"); R.Calc("Lartësia efektive", "d = h − c − Ø", $"{F(h)} − {F(c)} − {dt}", $"{Cm(d)} cm", "EC2 6.4.2"); R.Check("Te faqja e kolonës", "vEd = β·VEd/(u0·d) ≤ vRd,max", $"1.15·{F(V * 1000, "0")}/({F(u0, "0")}·{F(d, "0")})", $"{F(ve0)} ≤ {F(vmax)} MPa", ve0 <= vmax, "EC2 6.4.5(3)");
            R.Calc("Perimetri kritik", "u1 = 2(b + h) + 4π·d", $"{F(u0, "0")} + 4π·{F(d, "0")}", $"{Cm(u1)} cm", "EC2 6.4.2"); R.Calc("Tensioni në u1", "vEd = β·VEd/(u1·d)", "", $"{F(ve1)} MPa"); R.Calc("Betoni pa armim", "vRd,c = 0.12·k·(100·ρl·fck)^(1/3)", $"k = {F(kk)}, ρl = {F(rho * 100)} %", $"{F(vrdc)} MPa" + (ve1 > vrdc ? " < vEd: duhen kunja" : " ≥ vEd: s'duhen kunja"), "EC2 6.4.4");
            bool need = ve1 > vrdc; double sr = Math.Max(50, Num.Down(0.75 * d, 25)), s0 = Math.Clamp(Num.Round(0.4 * d, 10), 0.3 * d, 0.5 * d), fyw = Math.Min(250 + 0.25 * d, r.Fyd); int nr = Math.Max(8, (int)Math.Ceiling(u1 / (1.5 * d) / 4) * 4), dia = r.StudDia[^1];
            double asw = Math.Max(0, ve1 - 0.75 * vrdc) * u1 * sr / (1.5 * fyw), uo = beta * V * 1000 / (vrdc * d), rOut = Math.Max(2 * d, (uo - u0) / (2 * Math.PI)), last = Math.Max(rOut - 1.5 * d, s0 + sr); int N = Math.Max(2, (int)Math.Ceiling((last - s0) / sr - 1e-6) + 1);
            for (int it = 0; it < 60; it++) { double am = 0.08 * Math.Sqrt(fck) / r.Fyk * sr * Math.Min(1.5 * d, u1 / nr) / 1.5; var pk = r.StudDia.FirstOrDefault(x => nr * Urim.Area(x) >= asw && Urim.Area(x) >= am); if (pk > 0) { dia = pk; break; } nr += 4; }
            double sh = Num.Down(h - 2 * c, 10);
            if (need)
            {
                R.Head("Kunjat"); R.Check("Tensioni maksimal me kunja", "vEd ≤ 1.5·vRd,c", $"1.5·{F(vrdc)}", $"{F(ve1)} ≤ {F(1.5 * vrdc)} MPa", ve1 <= 1.5 * vrdc, "EC2 6.4.5(1), A1"); R.Calc("Për një perimetër", "Asw = (vEd − 0.75·vRd,c)·u1·sr/(1.5·fywd,ef)", $"fywd,ef = {F(fyw, "0")} MPa", $"{F(asw / 100)} cm²", "EC2 6.4.5"); R.Check("Shinat", $"{nr} shina × Ø{dia}", $"{nr}·{F(Urim.Area(dia), "0")}", $"{F(nr * Urim.Area(dia) / 100)} ≥ {F(asw / 100)} cm²", nr * Urim.Area(dia) >= asw - 1e-6);
                R.Check("Hapi radial", "sr ≤ 0.75·d", $"0.75·{F(d, "0")}", $"{Cm(sr)} ≤ {Cm(0.75 * d)} cm", sr <= 0.75 * d + 0.5, "EC2 9.4.3(1)"); R.Check("Largësia mes shinave te u1", "st ≤ 1.5·d", "", $"{Cm(u1 / nr)} ≤ {Cm(1.5 * d)} cm", u1 / nr <= 1.5 * d + 1, "EC2 9.4.3(1)");
                R.Calc("Perimetri ku mjafton betoni", "uout = β·VEd/(vRd,c·d)", "", $"{Cm(uo)} cm → {N} kunja për shinë", "EC2 6.4.5(4)"); R.Bars.Add(new(1, "kunja me kokë", dia, sh, nr * N, "kunja")); R.Per = "1 kolonë";
            }
            else R.Note("Kunjat në figurë tregojnë vendosjen tip; për këtë ngarkesë nuk duhen.");
            var D = R.Picture; double ext = Math.Max(s0 + (N - 1) * sr, 2 * d) + 250, k = Fig.Pick(2 * ext + c1, 110, 15, 20, 25, 50, 75); Fig.Head(D, new P2(0, 225), "PLANI", Fig.Sc(k)); var p = new Pen(D, new P2(8 + (ext + c1 / 2) * k, 216 - (ext + c2 / 2) * k), k);
            double X = c1 / 2 + ext, Y = c2 / 2 + ext; p.Fill((-X, -Y), (X, -Y), (X, Y), (-X, Y)); D.Rect(p.P(-c1 / 2, -c2 / 2), p.P(c1 / 2, c2 / 2), Layers.Concrete, 0.6);
            var per = new List<P2>(); for (int q = 0; q < 4; q++) { double cx = (q is 0 or 3 ? 1 : -1) * c1 / 2, cy = (q < 2 ? 1 : -1) * c2 / 2; for (int i = 0; i <= 10; i++) { double t = Math.PI / 2 * (q + i / 10.0); per.Add(p.P(cx + 2 * d * Math.Cos(t), cy + 2 * d * Math.Sin(t))); } } D.Add(new PLine(per, true, Layers.Hidden));
            int m = Math.Max(1, (nr - 4) / 4); void Rail(double x, double y, double ux, double uy) { var u = new P2(ux, uy).Unit; p.Thin((x, y), (x + u.X * (s0 + (N - 1) * sr), y + u.Y * (s0 + (N - 1) * sr))); for (int i = 0; i < N; i++) p.Dot(x + u.X * (s0 + i * sr), y + u.Y * (s0 + i * sr), Math.Max(dia, 1.2 / k)); }
            foreach (var sg in new[] { -1, 1 }) for (int i = 0; i < m; i++) { double f = m == 1 ? 0 : -1 + 2.0 * i / (m - 1); Rail(sg * c1 / 2, f * (c2 / 2 - 30), sg, 0); Rail(f * (c1 / 2 - 30), sg * c2 / 2, 0, sg); } foreach (var sx in new[] { -1, 1 }) foreach (var sy in new[] { -1, 1 }) Rail(sx * c1 / 2, sy * c2 / 2, sx, sy);
            p.Txt(0, 2 * d + c2 / 2, "u1 (2d)", 0, 1.5, HA.Center, VA.Bottom, 1.8); p.Dim(-c1 / 2, -Y, c1 / 2, -Y, -4);
            double x2 = 8 + 2 * X * k + 12, ks = Fig.Pick(Math.Max(h * 2, s0 + 3 * sr + 300), 60, 5, 10, 15, 20, 25); Fig.Head(D, new P2(x2, 225), "SHINA", Fig.Sc(ks)); var w = new Pen(D, new P2(x2 + 10, 210 - h * ks), ks); double Lw = Math.Min(s0 + (N - 1) * sr + 200, 68 / ks); w.Fill((-150, 0), (Lw, 0), (Lw, h), (-150, h)); w.Edge((0, 0), (Lw, 0)); w.Edge((-150, h), (Lw, h)); w.Edge((0, 0), (0, -100)); w.Break(Lw, 0, Lw, h);
            for (int i = 0; i < N && s0 + i * sr < Lw - 20; i++) { double x = s0 + i * sr; w.Path(new P2[] { new(x, c), new(x, h - c) }, dia); w.Path(new P2[] { new(x - 1.5 * dia, h - c), new(x + 1.5 * dia, h - c) }, dia * 0.7); } w.Bar(6, (s0 / 2, c), (Math.Min(Lw - 10, s0 + (N - 0.5) * sr), c));
            w.Dim(0, 0, s0, 0, -5); w.Dim(s0, 0, s0 + sr, 0, -5); w.Dim(Lw, 0, Lw, h, -4); w.Txt(0, h, $"{nr} shina × {N} Ø{dia} h={Cm(sh)}", 0, 4, HA.Left, VA.Bottom, 2.0, true);
            R.Scale = $"{Fig.Sc(k)}, {Fig.Sc(ks)}";
        },
    };

    // ================================================================= ankerat e kolonës në themel

    static LibEntry Starters() => new()
    {
        Id = "TH-01", Group = Found, Name = "Ankerat e kolonës në themel", ShapeCode = "11",
        Where = new[] { "Çdo kolonë dhe element skajor muri që niset nga themeli ose radieri." }, Place = new[] { "Këmba rri mbi rrjetën e poshtme, e kthyer nga jashtë.", "Brenda themelit 2–3 stafa, që shufrat të mos lëvizin gjatë betonimit.", "Mbi themel shufra del l0 dhe aty fillon shufra e katit të parë." },
        Inputs = new[] { Dia("dia", "Ø gjatësores", 20, 12, 14, 16, 18, 20, 22, 25, 28, 32), Mm("h", "Lartësia e themelit", 700, 300, 3000), Mm("b", "Gjerësia e kolonës", 400, 200, 1500), Cover(50) with { Label = "Mbulesa e themelit" }, Conc(), Dia("dm", "Ø i rrjetës poshtë", 16, 10, 12, 14, 16, 18, 20, 22, 25), In.St(), N("n", "Shufra", 8, 4, 40) },
        Make = (v, R) =>
        {
            var r = RulesOf(v); int dia = v.Int("dia"), dst = r.StirrupDia; double h = v["h"], b = v["b"], c = v["c"], dm = v["dm"], av = Num.Down(h - c - 2 * dm, 10), lb = Eurocode.Anchorage(dia, r.Fck, r.Fyk, true), ls = Eurocode.Anchorage(dia, r.Fck, r.Fyk, false), foot = r.Foot(dia), l0 = r.Lap(dia), L = Num.Up(foot + av + l0, r.LengthStep);
            R.Head("Ankorimi në themel"); R.Calc("Ankorimi bazë", "lb,rqd = (Ø/4)·(fyd/fbd)", $"({dia}/4)·({F(r.Fyd, "0")}/{F(Eurocode.Fbd(r.Fck, dia))})", $"{Cm(Eurocode.LbRqd(dia, r.Fck, r.Fyk))} cm", "EC2 8.4.3"); R.Check(av >= ls ? "E drejtë mjafton" : "Me kthesë 90°", av >= ls ? "lbd = lb,rqd" : "lbd = 0.7·lb,rqd (cd > 3Ø)", "", $"{Cm(av >= ls ? av : av + foot)} ≥ {Cm(av >= ls ? ls : lb)} cm", (av >= ls ? av - ls : av + foot - lb) >= -1, "EC2 8.4.4");
            R.Calc("Këmba", "max(15·Ø; 30 cm), në 5 cm", $"15·{dia}", $"{Cm(foot)} cm", "VAEKU"); R.Calc("Mbivendosja mbi themel", "l0 = 1.5·lb,rqd", "", $"{Cm(l0)} cm", "EC2 8.7.3"); R.Check("Lartësia e themelit", "vendi vertikal ≥ 10·Ø", $"{F(h, "0")} − {F(c, "0")} − 2·{F(dm)}", $"{Cm(av)} cm", av >= 10 * dia, "EC2 8.4.4(1)");
            int ns = h > 900 ? 4 : h > 500 ? 3 : 2; double hook = r.StirrupHook(dst), lst = Num.Up(4 * (b - 60 - dst) + 2 * hook, r.LengthStep); R.Bars.Add(new(1, "ankera", dia, L, v.Int("n"), "L")); R.Bars.Add(new(2, "stafa në themel", dst, lst, ns, "stafë")); R.Per = "1 kolonë";
            var D = R.Picture; double W = b + 2 * (foot + 250), T = h + l0 + 300, k = Fig.Pick(T, 175, 10, 15, 20, 25, 50); Fig.Head(D, new P2(0, 205), "PRERJA", Fig.Sc(k)); var p = new Pen(D, new P2(20 + W / 2 * k, 198 - T * k), k);
            p.Fill((-W / 2, 0), (W / 2, 0), (W / 2, h), (-W / 2, h)); p.Fill((-b / 2, h), (b / 2, h), (b / 2, T), (-b / 2, T)); p.Edge((-W / 2, 0), (W / 2, 0)); p.Edge((-W / 2, h), (-b / 2, h), (-b / 2, T)); p.Edge((W / 2, h), (b / 2, h), (b / 2, T)); p.Break(-W / 2, 0, -W / 2, h); p.Break(W / 2, 0, W / 2, h); p.Break(-b / 2, T, b / 2, T);
            p.Bar(dm, (-W / 2 + 20, c + dm / 2), (W / 2 - 20, c + dm / 2)); p.Dots(-W / 2 + 80, W / 2 - 80, 200, c + 1.5 * dm, dm); double x = b / 2 - 30 - dst - dia / 2.0, y = c + 2 * dm + dia / 2.0;
            foreach (var sg in new[] { -1, 1 }) p.Bar(dia, (sg * (x + foot), y), (sg * x, y), (sg * x, h + l0)); for (int i = 0; i < ns; i++) { double ys = y + 100 + (h - y - 150) * i / Math.Max(1, ns - 1); p.Path(new P2[] { new(-b / 2 + 30, ys), new(b / 2 - 30, ys) }, dst, true); } for (double ys = h + 50; ys < h + l0; ys += 100) p.Path(new P2[] { new(-b / 2 + 30, ys), new(b / 2 - 30, ys) }, dst, true);
            p.Dim(-b / 2, h, -b / 2, h + l0, 9, $"l0 = {Cm(l0)}"); p.Dim(-W / 2, 0, -W / 2, h, 5); p.Dim(x, 0, x + foot, 0, -5); p.Dim(-b / 2, T, b / 2, T, 4); p.Lead(x, h + l0 * 0.6, 14, 5, $"(1) {v.Int("n")}Ø{dia} L={Num.Cm(L)}"); p.Lead(b / 2 - 30, h - 60, 16, 7, $"(2) {ns} StØ{dst} L={Num.Cm(lst)}");
            double xf = 20 + W * k + 34; Fig.Head(D, new P2(xf, 205), "FORMA", Fig.Sc(k)); Fig.Flow(D, new[] { Fig.Free(1, Pen.Bent(dia, (foot, 0), (0, 0), (0, av + l0)), dia, L, k, "", (foot, av + l0), "Ø") }, new P2(xf, 196), 60);
            R.Scale = Fig.Sc(k);
        },
    };

    // ================================================================= pilota

    static LibEntry Pile() => new()
    {
        Id = "TH-02", Group = Found, Name = "Kafazi i pilotës: spirale dhe unaza", ShapeCode = "77", Where = new[] { "Pilota të shpuara dhe të derdhura në vend." },
        Place = new[] { "Spirale e dendur në 2·D nën kokë, pastaj më e rrallë.", "Unaza ngurtësuese të salduara çdo ≈ 2.5 m, që kafazi të mos deformohet kur ngrihet.", "Gjatësoret hyjnë në kokën e pilotës me gjatësinë e ankorimit.", "Mbulesa ≥ 7.5 cm me distancues rrethorë." },
        Inputs = new[] { Mm("D", "Diametri D", 600, 300, 2000), Mm("L", "Gjatësia", 12000, 3000, 40000, 500), N("n", "Shufra", 10, 6, 40), Dia("dia", "Ø gjatësores", 16, 12, 14, 16, 18, 20, 22, 25, 28, 32), Dia("dst", "Ø spirales", 8, 6, 8, 10, 12, 14, 16), Mm("c", "Mbulesa", 75, 50, 120, 5), Conc(), Kn("N", "NEd", 1200, 30000, 100) },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double D0 = v["D"], c = v["c"], L = v["L"]; int n = v.Int("n"), dia = v.Int("dia"), dst = v.Int("dst"); double ac = Math.PI * D0 * D0 / 4, As = n * Urim.Area(dia), amin = PileDesign.AsMinPile(D0), ds = D0 - 2 * c - dst, db = ds - dst - dia, gap = Math.PI * db / n - dia;
            R.Head("Gjatësoret"); R.Check("Hekuri minimal", D0 <= 798 ? "As ≥ 0.5 % Ac (Ac ≤ 0.5 m²)" : "As ≥ max(25 cm²; 0.25 % Ac)", $"Ac = {F(ac / 1e6)} m²", $"{F(As / 100)} ≥ {F(amin / 100)} cm²", As >= amin - 1e-6, "EC2 tab. 9.6N"); R.Check("Largësia e lirë", "10 cm ≤ a ≤ 20 cm", $"π·{F(db, "0")}/{n} − {dia}", $"{Cm(gap)} cm", gap >= 99 && gap <= 201, "EN 1536"); R.Check("Numri dhe Ø", "n ≥ 6, Ø ≥ 16", "", $"{n}Ø{dia}", n >= 6 && dia >= 16, "EC2 9.8.5(3)");
            double dd = PileDesign.DesignDiameter(D0), nrd = (Math.PI * dd * dd / 4 * r.Fcd / 1.1 + As * r.Fyd) / 1000; R.Check("Shtypja (vetëm boshtore)", "NRd = Ac,d·fcd/kf + As·fyd (kf = 1.1)", $"d = {Cm(dd)} cm", $"{F(nrd, "0")} ≥ {F(v["N"], "0")} kN", nrd >= v["N"], "EC2 2.3.4.2, 2.4.2.5");
            R.Head("Spiralja"); R.Check("Ø i spirales", "≥ max(6; Ø/4)", $"max(6; {F(dia / 4.0)})", $"Ø{dst}", dst >= Math.Max(6, dia / 4.0), "EN 1536, EC2 9.5.3"); double sc = Math.Max(50, Num.Down(Math.Min(Math.Min(8 * dia, 175), ds / 2), 25)), sn = Math.Max(sc, Num.Down(Math.Min(Math.Min(20 * dia, D0), 250), 25)), lcr = Math.Min(L, Num.Up(2 * D0, 50));
            R.Calc("Zona kritike nën kokë", "2·D", $"2·{F(D0, "0")}", $"{Cm(lcr)} cm", "EC8 5.8.4(1)P"); R.Calc("Hapi në zonën kritike", "min(8·Ø; 175; D0/2)", $"min({8 * dia}; 175; {F(ds / 2, "0")})", $"{Cm(sc)} cm", "EC8 5.4.3.2.2(11)"); R.Calc("Hapi më poshtë", "min(20·Ø; D; 250)", $"min({20 * dia}; {F(D0, "0")}; 250)", $"{Cm(sn)} cm", "EC2 9.5.3(3)");
            double turn = Math.PI * ds, coil = lcr / sc * Math.Sqrt(turn * turn + sc * sc) + (L - lcr) / sn * Math.Sqrt(turn * turn + sn * sn) + 3 * turn, lb = Num.Up(Eurocode.Anchorage(dia, r.Fck, r.Fyk, false), 50), lbar = L - c + lb, dr = db - dia - 14; int pcs = Math.Max(1, (int)Math.Ceiling((lbar - r.Lap(dia)) / (r.StockLength - r.Lap(dia)))), rings = (int)Math.Ceiling(L / r.PileRingSpacing) + 1; double lp = Num.Up((lbar + (pcs - 1) * r.Lap(dia)) / pcs, 50);
            R.Calc("Gjatësia e spirales", "Σ(L/s)·√((π·Ds)² + s²) + 3 spira", $"Ds = {Cm(ds)} cm", $"{F(coil / 1000, "0.0")} m"); R.Calc("Copat e gjatësores", "≤ 12 m, me mbivendosje l0", $"{F(lbar / 1000)} m", $"{pcs} × {Cm(lp)} cm");
            R.Bars.Add(new(1, "gjatësore", dia, lp, n * pcs, "drejt")); R.Bars.Add(new(2, "spirale", dst, Num.Up(coil, 50), 1, "spirale")); R.Bars.Add(new(3, "unazë ngurtësuese", 14, Num.Up(Math.PI * Math.Max(100, dr) + 150, 50), rings, "rreth")); R.Per = "1 pilotë";
            var d = R.Picture; double ks = Fig.Pick(D0, 70, 10, 15, 20, 25, 50), kz = Fig.Pick(Math.Max(D0, 100) + 0, 26, 20, 25, 50, 75, 100); Fig.Head(d, new P2(0, 225), "PRERJA", Fig.Sc(ks)); var o = new P2(12 + D0 / 2 * ks, 214 - D0 / 2 * ks); d.Add(new Hatch(Geo.CirclePts(o, D0 / 2 * ks, 72), Layers.ConcreteFill)); d.Add(new Circle(o, D0 / 2 * ks, Layers.Concrete)); d.Add(new PLine(Geo.CirclePts(o, ds / 2 * ks, 72), true, Layers.Stirrup, Math.Max(0.3, dst * ks))); d.Add(new PLine(Geo.CirclePts(o, Math.Max(100, dr) / 2 * ks, 72), true, Layers.BarThin));
            for (int i = 0; i < n; i++) { double t = 2 * Math.PI * i / n + Math.PI / 2; d.Add(new Circle(o + new P2(Math.Cos(t), Math.Sin(t)) * (db / 2 * ks), dia / 2.0 * ks, Layers.BarDot, true)); } d.Add(new Dim(o + new P2(-D0 / 2 * ks, -D0 / 2 * ks), o + new P2(D0 / 2 * ks, -D0 / 2 * ks), -6, 1 / ks, Layers.Dim, "Ø" + Cm(D0))); d.T(o, 2.0, $"{n}Ø{dia}", Layers.Text, HA.Center, VA.Middle, 0, true);
            // pamja: koka, zona e dendur, një pjesë poshtë (e prerë)
            double x0 = 12 + D0 * ks + 45, show = Math.Min(L, lcr + 8 * sn), Z = show * kz + lb * kz; double kv = Z > 185 ? 185 / (show + lb) : kz; Fig.Head(d, new P2(x0, 225), "KAFAZI (PJESA E SIPËRME)", kv == kz ? Fig.Sc(kz) : "pa shkallë"); var p = new Pen(d, new P2(x0 + 22 + D0 / 2 * kv, 212 - lb * kv), kv);
            p.Fill((-D0 / 2, -show), (D0 / 2, -show), (D0 / 2, 0), (-D0 / 2, 0)); p.Edge((-D0 / 2, -show), (-D0 / 2, 0)); p.Edge((D0 / 2, -show), (D0 / 2, 0)); p.Edge((-D0 / 2 - 200, 0), (D0 / 2 + 200, 0)); p.Break(-D0 / 2, -show, D0 / 2, -show); for (int i = 0; i < Math.Min(n, 5); i++) { double x = -db / 2 + db * i / (Math.Min(n, 5) - 1); p.Bar(dia, (x, -show + 40), (x, lb)); }
            bool up = false; for (double z = 0; z + (z < lcr ? sc : sn) / 2 < show - 30; z += (z < lcr ? sc : sn) / 2, up = !up) { double z2 = z + (z < lcr ? sc : sn) / 2; p.Path(new P2[] { new(up ? ds / 2 : -ds / 2, -z), new(up ? -ds / 2 : ds / 2, -z2) }, dst, true); }
            p.Dim(D0 / 2, -lcr, D0 / 2, 0, -5); p.Dim(-D0 / 2, 0, -D0 / 2, lb, 5); p.Txt(D0 / 2, -lcr / 2, $"SpØ{dst}/{Cm(sc)}", 11, 0, bold: true); p.Txt(D0 / 2, -(lcr + show) / 2, $"SpØ{dst}/{Cm(sn)}", 11, 0, bold: true); p.Txt(D0 / 2, lb / 2, "ankorimi në kokë", 4, 0);
            R.Scale = kv == kz ? $"{Fig.Sc(ks)}, {Fig.Sc(kz)}" : Fig.Sc(ks);
        },
    };
}
