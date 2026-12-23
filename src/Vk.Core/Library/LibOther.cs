using Vk.Core.Drawing;
using Vk.Core.Rules;
using static Vk.Core.Library.In;

namespace Vk.Core.Library;

using Dwg = Vk.Core.Drawing.Drawing;

/// <summary>Stafat e kapitelit dhe format që i njeh Eurokodi, por që VAEKU nuk i përdor (me arsyen dhe zëvendësimin).</summary>
static class LibOther
{
    const string Grp = "Vetëm për njohje (nuk përdoren)";
    static readonly int[] Bars = { 12, 14, 16, 18, 20, 22, 25, 28, 32 };

    // ================================================================= kapiteli

    public static LibEntry Capital() => new()
    {
        Id = "KS-15", Group = "Stafat e kolonave", Name = "Stafat e kapitelit (përmasa që ndryshojnë)", ShapeCode = "51",
        Where = new[] { "Koka e kolonës nën soletë pa trarë; kolona konike." },
        Place = new[] { "Stafa e parë 10 cm mbi fillimin e kapitelit, pastaj çdo 15 cm; e fundit ≥ 5 cm nën soletë.", "Çdo stafë ka përmasën e vet dhe numrin e vet në tabelë.", "Shufrat e pjerrëta ankorohen lbd poshtë në kolonë dhe mbyllen me krah horizontal në soletë, mbi rrjetën e poshtme." },
        Inputs = new[]
        {
            Pick("form", "Forma", 0, ("piramidë (kolonë katrore)", 0), ("kon (kolonë rrethore)", 1)), Mm("b", "Kolona b / D", 400, 250, 1200), Mm("B", "Gjerësia lart B", 1400, 500, 4000), Mm("hH", "Lartësia e kapitelit hH", 500, 200, 1500), Mm("hs", "Trashësia e soletës", 250, 150, 800, 10),
            Dia("dia", "Ø i shufrave të pjerrëta", 12, 10, 12, 14, 16), Dia("dk0", "Ø gjatësores së kolonës", 20, 12, 14, 16, 18, 20, 22, 25, 28, 32), St(), Cover(), Conc(), Mm("s", "Hapi i stafave", 150, 50, 200, 25),
        },
        Make = (v, R) =>
        {
            var r = RulesOf(v); bool round = v["form"] > 0.5; double b = v["b"], B = Math.Max(v["B"], b + 200), hH = v["hH"], hs = v["hs"], c = v["c"], s = v["s"]; int d = v.Int("dia"), dst = r.StirrupDia, dk = v.Int("dk0");
            R.Head("Gjeometria"); double lH = (B - b) / 2, ang = Math.Atan2(hH, lH) * 180 / Math.PI, de = hs - 35; R.Check("Dalja e kapitelit", "lH ≤ hH (koni 45°)", $"({F(B, "0")} − {F(b, "0")})/2", $"{Cm(lH)} ≤ {Cm(hH)} cm", lH <= hH + 0.5, "VAEKU"); R.Calc("Pjerrësia e faqes", "arctan(hH/lH)", $"{F(hH, "0")}/{F(lH, "0")}", $"{F(ang, "0")}°");
            double rc = round ? 2 * de + lH + b / 2 : 2 * de + Math.Min(0.56 * B, 0.69 * B); R.Calc("Perimetri i kontrollit të shpimit", round ? "rcont = 2·d + lH + 0.5·D" : "rcont = 2·d + min(0.56·√(l1·l2); 0.69·l1)", $"d ≈ {Cm(de)} cm", $"{Cm(rc)} cm nga boshti", "EC2 6.4.2(8)–(9)");
            // shufrat e pjerrëta, si armimi i projektit (ColumnDetailer.CapitalBars)
            double sin = hH / Math.Sqrt(lH * lH + hH * hH), cot = lH / hH, sh = (c + dst + d / 2.0) / sin, inset = c + dst + dk + d / 2.0, zl = hH + c + 10 + d / 2.0, rl = Math.Max(b / 2 - inset, 20), zb = (rl - b / 2 + sh) / cot, rt = b / 2 + zl * cot - sh;
            double lb = Num.Up(Eurocode.Anchorage(d, r.Fck, r.Fyk, false), 50), leg = r.Foot(d), L = Num.Up(lb + Math.Sqrt((rt - rl) * (rt - rl) + (zl - zb) * (zl - zb)) + leg, r.LengthStep), per = round ? Math.PI * B : 4 * B; int n = (Math.Max(8, (int)Math.Ceiling(per / r.CapitalBarSpacing - 1e-9)) + 3) / 4 * 4;
            R.Head("Shufrat e pjerrëta"); R.Calc("Sasia", "perimetri lart / 20 cm, shumëfish i 4", $"{F(per, "0")}/{F(r.CapitalBarSpacing, "0")}", $"{n}Ø{d}"); R.Calc("Ankorimi në kolonë", "lbd e drejtë, në 5 cm", "", $"{Cm(lb)} cm", "EC2 8.4.4"); R.Calc("Gjatësia", "lbd + pjesa e pjerrët + krahu", $"{F(lb, "0")} + {F(Math.Sqrt((rt - rl) * (rt - rl) + (zl - zb) * (zl - zb)), "0")} + {F(leg, "0")}", $"{Cm(L)} cm");
            R.Head("Stafat"); R.Bars.Add(new(1, "të pjerrëta", d, L, n, "kapitel")); var hoops = new List<(double Z, double Side, double Len)>(); double hook = r.StirrupHook(dst);
            for (double z = 100; z <= hH - 50 + 1e-6; z += s) { double w = b + (B - b) * z / hH - 2 * (c + dst / 2.0) / sin; hoops.Add((z, w, Num.Up((round ? Math.PI * w + SectionDesign.CircleLap(dst) : 4 * w) + 2 * hook, r.LengthStep))); }
            R.Calc("Brinja e stafës në lartësinë z", "a(z) = b + (B − b)·z/hH − 2·c/sinα", $"α = {F(ang, "0")}°", $"{hoops.Count} stafa të ndryshme"); R.Check("Hapi", "s ≤ 15 cm", "", $"{Cm(s)} cm", s <= r.CapitalHoopSpacing + 0.5, "VAEKU");
            foreach (var (q, i) in hoops.Select((q, i) => (q, i))) { R.Calc($"Stafa {i + 2}, z = {Cm(q.Z)} cm", round ? "π·a + mbivendosja + 2 grepa" : "4·a + 2 grepa", $"a = {F(q.Side, "0")} mm", $"L = {Cm(q.Len)} cm"); R.Bars.Add(new(i + 2, $"stafë z = {Cm(q.Z)}", dst, q.Len, 1, round ? "rreth" : "stafë")); }
            R.Per = "1 kapitel";
            var D = R.Picture; double W = Math.Max(B, 2 * (rt + leg)) + 300, below = lb + 150, T = below + hH + hs, k = Fig.Pick(Math.Max(W, T * 1.2), 190, 10, 15, 20, 25, 50); Fig.Head(D, new P2(0, 215), "PAMJA", Fig.Sc(k)); var p = new Pen(D, new P2(8 + W / 2 * k, 205 - (hH + hs) * k), k);
            p.Fill((-b / 2, -below), (b / 2, -below), (b / 2, 0), (B / 2, hH), (W / 2, hH), (W / 2, hH + hs), (-W / 2, hH + hs), (-W / 2, hH), (-B / 2, hH), (-b / 2, 0)); p.Edge((-W / 2, hH + hs), (W / 2, hH + hs)); foreach (var g in new[] { -1, 1 }) { p.Edge((g * b / 2, -below), (g * b / 2, 0), (g * B / 2, hH), (g * W / 2, hH)); p.Break(g * W / 2, hH, g * W / 2, hH + hs); } p.Break(-b / 2, -below, b / 2, -below);
            foreach (var g in new[] { -1, 1 }) { p.Bar(d, (g * rl, zb - lb), (g * rl, zb), (g * rt, zl), (g * (rt + leg), zl)); double x = b / 2 - c - dst - dk / 2.0; p.Path(new P2[] { new(g * x, -below), new(g * x, hH + hs) }, dk); }
            for (double z = -50; z > -below + 20; z -= 100) p.Path(new P2[] { new(-b / 2 + c, z), new(b / 2 - c, z) }, dst, true); foreach (var q in hoops) p.Path(new P2[] { new(-q.Side / 2, q.Z), new(q.Side / 2, q.Z) }, dst, true);
            p.Dim(-B / 2, hH + hs, B / 2, hH + hs, 5); p.Dim(-b / 2, -below, b / 2, -below, -5); p.Dim(-W / 2, 0, -W / 2, hH, 4); p.Dim(-W / 2, hH, -W / 2, hH + hs, 4); p.Dim(b / 2, zb - lb, b / 2, zb, -7, $"lbd = {Cm(lb)}"); p.Lead((rl + rt) / 2, (zb + zl) / 2, 18, -12, $"(1) {n}Ø{d} L={Num.Cm(L)}"); if (hoops.Count > 0) p.Lead(-hoops[^1].Side / 2, hoops[^1].Z, -8, -12, $"StØ{dst}/{Cm(s)}");
            double y2 = 205 - (hH + hs + below) * k - 18, ks = Fig.Pick(B * Math.Min(3, hoops.Count), 150, 10, 15, 20, 25, 50, 75); Fig.Head(D, new P2(0, y2), "FORMAT E STAFAVE", Fig.Sc(ks)); double e(double w) => w / 2;
            Fig.Flow(D, hoops.Take(6).Select((q, i) => Fig.Free(i + 2, round ? Fig.RingPath(default, e(q.Side), SectionDesign.CircleLap(dst), dst, hook) : Fig.HoopPath(new P2[] { new(-e(q.Side), -e(q.Side)), new(e(q.Side), -e(q.Side)), new(e(q.Side), e(q.Side)), new(-e(q.Side), e(q.Side)) }, (Eurocode.Mandrel(dst) + dst) / 2, hook, i), dst, q.Len, ks, $"z = {Cm(q.Z)} cm", (q.Side + dst, q.Side + dst))), new P2(4, y2 - 6), 190);
            R.Scale = $"{Fig.Sc(k)}, {Fig.Sc(ks)}";
        },
    };

    // ================================================================= vetëm për njohje

    public static IEnumerable<LibEntry> Know()
    {
        yield return TwoBarTies();
        yield return LibBeams.Beam("NJ-02", "Stafë U e hapur", "", LibUse.KnowOnly, "Nuk është e mbyllur: nuk lejohet në zonat kritike (EC8 5.6.1(2)) dhe as për përdredhje (EC2 9.2.3(1)). Në vend të saj: TR-01, ose TR-03 kur hekuri i sipërm vihet pas stafave.",
            new[] { "Trarë dytësorë jo sizmikë dhe breza soletash (EC2 9.2.2(2), Fig. 9.5)." }, new[] { "Krahët ankorohen në zonën e shtypur, me kthesë 90° dhe krah 10Ø rreth një shufre.", "Stafa e parë ≤ 5 cm nga faqja e kolonës." }, LibBeams.Geo0(300, 500, 3, 3), 2, "hapur", Grp);
        yield return LibBeams.Beam("NJ-03", "Stafë me mbivendosje në krah", "", LibUse.KnowOnly, "Pa grepa 135° mbivendosja hapet kur bie mbulesa: nuk lejohet në zonat kritike (EC8 5.6.1(2)) dhe as për përdredhje (EC2 9.2.2(3)). Në vend të saj: TR-01.",
            new[] { "Trarë jo sizmikë me lartësi të madhe, ku mbivendosja l0 nxë në krah (EC2 9.2.2(3))." }, new[] { "Mbivendosja vihet në krahun anësor, pranë faqes së trupit; vendi ndërrohet majtas–djathtas nga stafa në stafë." }, LibBeams.Geo0(300, 700, 3, 3), 2, "mbivendosje", Grp);
        yield return Inclined();
        yield return BentUp();
        yield return WeldedRing();
        yield return Ladder();
    }

    // ---------------------------------------------------------------- dy shufra përballë

    static LibEntry TwoBarTies() => new()
    {
        Id = "NJ-01", Group = Grp, Name = "Lidhja e dy shufrave: format e tjera", ShapeCode = "", Use = LibUse.KnowOnly, UseNote = "VAEKU përdor vetëm formën a) C me 135° në të dy skajet (KS-05). Në trupin e murit përdoret stafë e mbyllur rreth dy vertikaleve fqinje (MU-04).",
        Where = new[] { "Shufrat e mesit përballë njëra-tjetrës në kolona dhe elemente skajore (EC8 5.4.3.2.2(11)b: stafa ose lidhëse).", "Rrjetat e dy faqeve të murit: ≥ 4 copë/m² (EC2 9.6.4(2))." },
        Place = new[] { "a) C: grepat 135° hapen nga e njëjta anë; futet nga ana, drejt e te shufrat.", "b) S: grepat në anë të kundërta; rrotullohet kur futet.", "c) 135° dhe 90°: lehtë për t'u futur, por skaji 90° hapet nën ngarkesë të madhe.", "d) Lak i mbyllur: gjerësia e brendshme është sa Ø i shufrës, më e vogël se mandrina; nuk përkulet." },
        Inputs = new[] { Mm("b", "Trashësia e betonit", 250, 150, 1000), In.Long(), St(), Cover(), Mm("st", "Hapi i stafave", 100, 50, 300, 25) },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double b = v["b"], c = v["c"], s = v["st"]; int dia = v.Int("dia"), dst = r.StirrupDia; double w = (dia + dst) / 2.0, ax = Math.Max(b / 2 - c - dst - dia / 2.0, dia), hook = r.StirrupHook(dst), man = Eurocode.Mandrel(dst), t90 = Math.Max(10 * dst, 70);
            double lC = Hoop.Tie(new P2(-ax, 0), new P2(ax, 0), w).Perimeter + 2 * hook, l90 = 2 * ax + (0.75 + 0.5) * Math.PI * w + hook + t90, lD = 4 * ax + 2 * Math.PI * w + 2 * hook + Math.PI * w / 2; double Up(double x) => Num.Up(x, r.LengthStep);
            R.Head("Pse laku i ngushtë nuk përkulet"); R.Calc("Gjerësia e brendshme", "= Ø i shufrës", "", $"{Cm(dia)} cm"); R.Calc("Mandrina e stafës", "4·Øst", $"4·{dst}", $"{Cm(man)} cm" + (dia < man ? ": më e madhe se laku" : ""), "EC2 tab. 8.1N"); double mach = 2 * (man / 2 + dst) + 5 * dst; R.Calc("Brinja më e shkurtër që përkulet", "2·(D/2 + Øst) + 5·Øst, jashtë–jashtë", "", $"{Cm(mach)} cm; laku ka {Cm(dia + 2 * dst)} cm", "praktikë");
            R.Head("Krahasimi"); double A = Urim.Area(dst) / s * 1000; R.Calc("a) C me 135° + 135°", "1 krah në ngujim", $"Asw/s = {F(A / 100)} cm²/m", $"L = {Cm(Up(lC))} cm, PËRDORET", "EC8 5.6.1(2)"); R.Calc("b) S me 135° + 135°", "1 krah, i njëjti hekur", "", $"L = {Cm(Up(lC))} cm, jo (rregull VAEKU)"); R.Calc("c) 135° + 90°", "1 krah; skaji 90° i alternuar", "", $"L = {Cm(Up(l90))} cm, jo", "EN 1998-2 6.2.1"); R.Calc("d) Lak i mbyllur", "2 krahë", $"Asw/s = {F(2 * A / 100)} cm²/m", $"L = {Cm(Up(lD))} cm, nuk bëhet"); R.Calc("Krahu i grepit 135°", "≥ 10·Øst", $"10·{dst}", $"{Cm(hook)} cm", "EC8 5.6.1(2)");
            R.Bars.Add(new(1, "C (përdoret)", dst, Up(lC), 1, "C")); R.Per = "1 lidhje";
            var D = R.Picture; double H = 2 * (w + hook) + 60, k = Fig.Pick(b, 70, 5, 10, 15, 20, 25); Fig.Head(D, new P2(0, 210), "KATËR FORMAT", Fig.Sc(k)); int i = 0; P2 l = new(-ax, 0), q = new(ax, 0), ux = new(1, 0); var tie = Hoop.Tie(l, q, w);
            foreach (var (nm, note, path) in new (string, string, List<P2>)[]
            {
                ("a) C  135° + 135°", "PËRDORET", Hoop.TiePath(tie.Corners[0], tie.Corners[1], w, hook)),
                ("b) S  135° + 135°", "nuk përdoret", Fig.HookAt(l, ux * -1, 1, w, hook).AsEnumerable().Reverse().Concat(Fig.HookAt(q, ux, 1, w, hook)).ToList()),
                ("c) 135° + 90°", "nuk përdoret", Fig.HookAt(l, ux * -1, -1, w, hook).AsEnumerable().Reverse().Concat(Fig.HookAt(q, ux, 1, w, t90, 90)).ToList()),
                ("d) lak i mbyllur", "nuk përkulet", Fig.HoopPath(new P2[] { new(-ax - w, -w), new(ax + w, -w), new(ax + w, w), new(-ax - w, w) }, w, hook)),
            })
            {
                double x = 6 + i % 2 * (b * k + 24), y = 196 - i / 2 * (H * k + 20); var p = new Pen(D, new P2(x + b / 2 * k, y - H / 2 * k), k); p.Fill((-b / 2, -H / 2), (b / 2, -H / 2), (b / 2, H / 2), (-b / 2, H / 2)); p.Edge((-b / 2, -H / 2), (-b / 2, H / 2)); p.Edge((b / 2, -H / 2), (b / 2, H / 2)); p.Path(path, dst, true); p.Dot(-ax, 0, dia); p.Dot(ax, 0, dia);
                D.T(new P2(x, y - H * k - 2.5), 2.1, nm, Layers.Text, HA.Left, VA.Top, 0, true); D.T(new P2(x, y - H * k - 6), 1.8, note, i == 0 ? Layers.Text : Layers.Bar, HA.Left, VA.Top); if (i == 0) p.Dim(-b / 2, H / 2, b / 2, H / 2, 4); i++;
            }
            R.Scale = Fig.Sc(k);
        },
    };

    // ---------------------------------------------------------------- prerja: këndi i diagonales

    static (double Cot, double Max) Strut(double V, double b, double z, Urim r, double ca)
    {
        double nu = 0.6 * (1 - r.Fck / 250); double M(double q) => b * z * nu * r.Fcd * (q + ca) / (1 + q * q) / 1000; double ct = 2.5; while (ct > 1 && M(ct) < V) ct = Math.Max(1, ct - 0.1); return (ct, M(ct));
    }

    static LibEntry Inclined() => new()
    {
        Id = "NJ-04", Group = Grp, Name = "Stafa të pjerrëta", ShapeCode = "51", Use = LibUse.KnowOnly, UseNote = "Punojnë vetëm në një drejtim të prerjes; tërmeti ia ndërron shenjën, prandaj në trarët sizmikë vihen stafa vertikale (TR-01).",
        Where = new[] { "Trarë me ngarkesë vetëm vertikale, transferues, konsola (EC2 9.2.2(1): α nga 45° në 90°)." }, Place = new[] { "Stafa anon nga mbështetja: pjesa e sipërme më afër kolonës, që të presë plasaritjen pingul.", "Lidhen me shufrat gjatësore që të mos rrëshqasin." },
        Inputs = new[] { Mm("b", "Gjerësia b", 300, 200, 1500), Mm("h", "Lartësia h", 600, 200, 2000), new LibInput("al", "Këndi α", "°", 45, 45, 90, 5), In.Long(18), St(), Cover(), Conc(), Kn("V", "VEd", 250, 5000), Mm("s", "Hapi", 0, 0, 600, 25, "0 = e zgjedh programi; një vlerë tjetër kontrollohet") },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double b = v["b"], h = v["h"], c = v["c"], V = v["V"], a = v["al"] * Math.PI / 180, ca = Math.Abs(v["al"] - 90) < 0.01 ? 0 : 1 / Math.Tan(a), sa = Math.Sin(a); int dst = r.StirrupDia, dia = v.Int("dia"); double d = h - c - dst - dia / 2.0, z = 0.9 * d, A = 2 * Urim.Area(dst); var (ct, vm) = Strut(V, b, z, r, ca);
            R.Head("Prerja"); R.Check("Diagonalja e shtypur", "VRd,max = b·z·ν1·fcd·(cotθ + cotα)/(1 + cot²θ)", $"cotθ = {F(ct, "0.0")}, cotα = {F(ca)}", $"{F(vm, "0")} ≥ {F(V, "0")} kN", vm >= V - 1e-6, "EC2 6.2.3(4)"); double sl = 0.75 * d * (1 + ca), sn = A * z * r.Fyd * (ct + ca) * sa / Math.Max(V * 1000, 1), rm = 0.08 * Math.Sqrt(r.Fck) / r.Fyk, sr = A / (rm * b * sa), s = v["s"] > 0 ? v["s"] : Math.Max(50, Num.Down(Math.Min(Math.Min(sl, sn), Math.Min(sr, 300)), 25)), vs = A / s * z * r.Fyd * (ct + ca) * sa / 1000;
            R.Check("Stafat", "VRd,s = (Asw/s)·z·fywd·(cotθ + cotα)·sinα", $"2Ø{dst}/{Cm(s)}, z = {Cm(z)} cm", $"{F(vs, "0")} ≥ {F(V, "0")} kN", vs >= V - 1e-6, "EC2 6.2.3(4)"); R.Check("Hapi gjatësor", "sl ≤ 0.75·d·(1 + cotα)", $"0.75·{F(d, "0")}·{F(1 + ca)}", $"{Cm(s)} ≤ {Cm(sl)} cm", s <= sl + 0.5, "EC2 9.2.2(6)"); R.Check("Sasia minimale", "ρw = Asw/(s·b·sinα) ≥ 0.08·√fck/fyk", "", $"{F(A / (s * b * sa) * 1000)} ≥ {F(rm * 1000)} ‰", A / (s * b * sa) >= rm - 1e-9, "EC2 9.2.2(5)");
            var (c0, _) = Strut(V, b, z, r, 0); double s0 = Math.Max(50, Num.Down(Math.Min(Math.Min(0.75 * d, A * z * r.Fyd * c0 / Math.Max(V * 1000, 1)), Math.Min(A / (rm * b), 300)), 25)), hook = r.StirrupHook(dst), wx = b - 2 * c - dst, wy = (h - 2 * c - dst) / sa, L = Num.Up(2 * (wx + wy) + 2 * hook, r.LengthStep), L0 = Num.Up(2 * (wx + h - 2 * c - dst) + 2 * hook, r.LengthStep);
            R.Head("Krahasimi me stafat vertikale"); R.Calc("Të pjerrëta", $"Ø{dst}/{Cm(s)}, L = {Num.Cm(L)}", "", $"{F(L / s * Urim.KgPerM(dst), "0.0")} kg/m"); R.Calc("Vertikale", $"Ø{dst}/{Cm(s0)}, L = {Num.Cm(L0)}", "", $"{F(L0 / s0 * Urim.KgPerM(dst), "0.0")} kg/m"); R.Bars.Add(new(1, "stafë e pjerrët", dst, L, (int)Math.Ceiling(1000 / s), "stafë")); R.Per = "1 m tra";
            var D = R.Picture; double Lx = Math.Min(3000, 5 * h), k = Fig.Pick(Lx + 500, 180, 10, 15, 20, 25, 50, 75); Fig.Head(D, new P2(0, 205), "PAMJA TE MBËSHTETJA", Fig.Sc(k)); double yo = 195 - (h + 200) * k; var p = Support(D, new P2(8 + 400 * k, yo), k, Lx, h); double y0 = c + dst / 2.0, y1 = h - y0, dx = (y1 - y0) * ca; p.Path(new P2[] { new(-350, c + dst + dia / 2.0), new(Lx - 20, c + dst + dia / 2.0) }, dia); p.Path(new P2[] { new(-350, h - c - dst - dia / 2.0), new(Lx - 20, h - c - dst - dia / 2.0) }, dia);
            for (double x = 50; x + dx < Lx - 20; x += s) p.Path(new P2[] { new(x + dx, y0), new(x, y1) }, dst, true); D.Add(new PLine(new[] { p.P(60, 0), p.P(Math.Min(Lx - 60, 60 + h * ct), h) }, false, Layers.Hidden)); double xm = 50 + Math.Floor((Lx * 0.55) / s) * s; p.Dim(xm, h, Math.Min(xm + s, Lx), h, 5); p.Dim(Lx, 0, Lx, h, -5); p.Txt(xm + s, h, $"StØ{dst}/{Cm(s)}, α = {F(v["al"])}°", 3, 7, bold: true);
            double y2 = yo - 250 * k - 12; Fig.Head(D, new P2(0, y2), "FORMA (NË PLANIN E SAJ)", "1:10"); Fig.Flow(D, new[] { Fig.Free(1, Fig.HoopPath(new P2[] { new(0, 0), new(wx, 0), new(wx, wy), new(0, wy) }, (Eurocode.Mandrel(dst) + dst) / 2, hook), dst, L, 0.1, "lartësia e pjerrët = h′/sinα", (wx + dst, wy + dst)) }, new P2(4, y2 - 6), 120); R.Scale = $"{Fig.Sc(k)}, 1:10";
        },
    };

    /// <summary>Trau te kolona: këndi poshtë-majtas i dritës në (0,0); kolona 40 cm majtas.</summary>
    static Pen Support(Dwg D, P2 at, double k, double Lx, double h)
    {
        var p = new Pen(D, at, k); p.Fill((-400, -250), (0, -250), (0, 0), (Lx, 0), (Lx, h), (0, h), (0, h + 200), (-400, h + 200)); p.Edge((-400, -250), (-400, h + 200)); p.Edge((0, -250), (0, 0), (Lx, 0)); p.Edge((0, h + 200), (0, h), (Lx, h)); p.Break(-400, -250, 0, -250); p.Break(-400, h + 200, 0, h + 200); p.Break(Lx, 0, Lx, h); return p;
    }

    // ---------------------------------------------------------------- shufrat e përkulura

    static LibEntry BentUp() => new()
    {
        Id = "NJ-05", Group = Grp, Name = "Shufra të përkulura (hekur i ngritur)", ShapeCode = "", Use = LibUse.KnowOnly, UseNote = "Nuk ngujojnë betonin dhe punojnë vetëm në një drejtim. Në trarët sizmikë prerja mbahet e gjitha me stafa vertikale (TR-01, TR-02).",
        Where = new[] { "Trarë dhe soleta të vjetra; e gjen kur përforcon një objekt ekzistues.", "Vetëm bashkë me stafa: stafat mbajnë të paktën gjysmën e prerjes (EC2 9.2.2(4))." }, Place = new[] { "Shufra ngrihet nga poshtë lart afër mbështetjes me kënd 45° (60° kur h > 80 cm).", "Pas ngritjes ankorohet 1.3·lbd në zonën e tërhequr ose 0.7·lbd në të shtypurën (EC2 9.2.1.3(4))." },
        Inputs = new[] { Mm("b", "Gjerësia b", 300, 200, 1500), Mm("h", "Lartësia h", 600, 200, 2000), Pick("al", "Këndi α", 45, ("45°", 45), ("60°", 60)), Dia("dia", "Ø i shufrës së ngritur", 18, Bars), N("n", "Shufra të ngritura në një vend", 2, 1, 6), N("m", "Vende njëri pas tjetrit", 2, 1, 4), St(), Mm("s", "Hapi i stafave", 150, 50, 400, 25), Cover(), Conc(), Kn("V", "VEd", 250, 5000) },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double b = v["b"], h = v["h"], c = v["c"], V = v["V"], s = v["s"], a = v["al"] * Math.PI / 180, ca = 1 / Math.Tan(a), sa = Math.Sin(a); int dst = r.StirrupDia, dia = v.Int("dia"), n = v.Int("n"), m = v.Int("m"); double d = h - c - dst - dia / 2.0, z = 0.9 * d; var (ct, vm) = Strut(V, b, z, r, 0);
            double sb = Num.Down(0.6 * d * (1 + ca), 50), vs = 2 * Urim.Area(dst) / s * z * r.Fyd * ct / 1000, vb = n * Urim.Area(dia) / sb * z * r.Fyd * (ct + ca) * sa / 1000;
            R.Head("Prerja"); R.Check("Diagonalja e shtypur", "VRd,max = b·z·ν1·fcd/(cotθ + tanθ)", $"cotθ = {F(ct, "0.0")}", $"{F(vm, "0")} ≥ {F(V, "0")} kN", vm >= V - 1e-6, "EC2 6.2.3"); R.Calc("Stafat", "VRd,s = (Asw/s)·z·fywd·cotθ", $"2Ø{dst}/{Cm(s)}", $"{F(vs, "0")} kN", "EC2 6.2.3(3)"); R.Calc("Shufrat e ngritura", "VRd,b = (Asb/sb)·z·fyd·(cotθ + cotα)·sinα", $"{n}Ø{dia} çdo {Cm(sb)} cm", $"{F(vb, "0")} kN", "EC2 6.2.3(4)"); R.Check("Gjithsej", "VRd,s + VRd,b ≥ VEd", $"{F(vs, "0")} + {F(vb, "0")}", $"{F(vs + vb, "0")} ≥ {F(V, "0")} kN", vs + vb >= V - 1e-6); R.Check("Pjesa e stafave", "VRd,s ≥ 0.5·VEd (β3 = 0.5)", $"0.5·{F(V, "0")}", $"{F(vs, "0")} ≥ {F(0.5 * V, "0")} kN", vs >= 0.5 * V - 1e-6, "EC2 9.2.2(4)");
            R.Head("Vendosja"); R.Calc("Hapi i vendeve të ngritjes", "sb ≤ 0.6·d·(1 + cotα)", $"0.6·{F(d, "0")}·{F(1 + ca)}", $"{Cm(sb)} cm", "EC2 9.2.2(7)"); double lbd = Eurocode.Anchorage(dia, r.Fck, r.Fyk, false), an = Num.Up(1.3 * lbd, 50); R.Calc("Ankorimi pas ngritjes", "1.3·lbd (zonë e tërhequr)", $"1.3·{F(lbd, "0")}", $"{Cm(an)} cm", "EC2 9.2.1.3(4)");
            double rise = h - 2 * (c + dst) - dia, dx = rise * ca, low = 1000, L = Num.Up(an + rise / sa + low, r.LengthStep); R.Calc("Hekur shtesë nga pjerrësia", "Δ = h′·(1/sinα − cotα)", $"h′ = {F(rise, "0")}", $"{Cm(rise * (1 / sa - ca))} cm për ngritje"); R.Bars.Add(new(1, "e ngritur (deri 1 m poshtë)", dia, L, n * m, "e përkulur")); R.Per = "1 mbështetje";
            var D = R.Picture; double Lx = Math.Max(2.2 * h + m * sb, 100 + m * sb + dx + 600), top = Math.Min(an, 900), k = Fig.Pick(Lx + 500 + top, 190, 10, 15, 20, 25, 50, 75, 100); Fig.Head(D, new P2(0, 205), "PAMJA TE MBËSHTETJA", Fig.Sc(k)); var o = new P2(8 + (400 + top) * k, 190 - (h + 200) * k); var p = new Pen(D, o, k); p.Fill((-400 - top, 0), (-400, 0), (-400, -250), (0, -250), (0, 0), (Lx, 0), (Lx, h), (-400 - top, h)); p.Edge((-400 - top, h), (Lx, h)); p.Edge((-400 - top, 0), (-400, 0), (-400, -250)); p.Edge((0, -250), (0, 0), (Lx, 0)); p.Break(-400, -250, 0, -250); p.Break(-400 - top, 0, -400 - top, h); p.Break(Lx, 0, Lx, h);
            double yb = c + dst + dia / 2.0, yt = h - yb; for (int i = 0; i < m; i++) { double x = 50 + i * sb, e = i * dia * 1.3; p.Bar(dia, (-400 - top + 20 + i * 150, yt - e), (x, yt - e), (x + dx - e * ca, yb), (Lx - 20, yb)); } p.Path(new P2[] { new(-400, yb), new(Lx - 20, yb) }, dia); for (double x = 50; x < Lx - 20; x += s) p.Path(new P2[] { new(x, c), new(x, h - c) }, dst, true);
            if (m > 1) p.Dim(50, h, 50 + sb, h, 5, $"sb = {Cm(sb)}"); p.Dim(Lx, 0, Lx, h, -5); p.Lead(50 + (m - 1) * sb + dx * 0.5, h / 2, 14, -(h / 2 * k + 9), $"(1) {m}×{n}Ø{dia}, α = {F(v["al"])}°"); p.Txt(Lx, h, $"StØ{dst}/{Cm(s)}", -2, 3, HA.Right, bold: true); R.Scale = Fig.Sc(k);
        },
    };

    // ---------------------------------------------------------------- rrethi i salduar

    static LibEntry WeldedRing() => new()
    {
        Id = "NJ-06", Group = Grp, Name = "Rreth i salduar", ShapeCode = "", Use = LibUse.KnowOnly, UseNote = "Saldimi i shufrës kërkon procedurë dhe saldator të certifikuar (EN ISO 17660) dhe provë force. Në vepër përdoret rrethi me grepa (KS-06) ose spiralja (KS-07).",
        Where = new[] { "Kafaze kolonash rrethore dhe pilotash të bëra në fabrikë." }, Place = new[] { "Saldimi mban forcën e plotë të shufrës; vendi i tij rrotullohet nga rrethi në rreth.", "Unazat ngurtësuese të pilotës (TH-02) saldohen, por nuk hyjnë në llogaritje." },
        Inputs = new[] { Mm("D", "Diametri i kolonës D", 500, 250, 2000), St(10), In.Long(), N("n", "Shufra", 8, 6, 40), Cover(), Conc(), Mm("s", "Hapi", 100, 50, 300, 25) },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double D0 = v["D"], c = v["c"], s = v["s"]; int dst = r.StirrupDia, dia = v.Int("dia"), n = v.Int("n"); double ds = D0 - 2 * c - dst, hook = r.StirrupHook(dst), lap = SectionDesign.CircleLap(dst), w = 10 * dst, Lw = Num.Up(Math.PI * ds + w, r.LengthStep), Ll = Num.Up(Math.PI * ds + lap + 2 * hook, r.LengthStep), F0 = Urim.Area(dst) * r.Fyd / 1000;
            R.Head("Ngujimi (si çdo rreth i mbyllur)"); R.Calc("Shkalla vëllimore", "ωwd = 4·Ast/(D0·s)·(fyd/fcd)", $"4·{F(Urim.Area(dst), "0")}/({F(ds, "0")}·{F(s, "0")})·{F(r.Fyd / r.Fcd, "0.0")}", F(4 * Urim.Area(dst) / (ds * s) * r.Fyd / r.Fcd, "0.000"), "EC8 5.4.3.2.2(8)"); double al = Math.Pow(Math.Max(0, 1 - s / (2 * ds)), 2); R.Calc("Efektiviteti", "αn = 1; αs = (1 − s/(2·D0))²", $"(1 − {F(s, "0")}/{F(2 * ds, "0")})²", F(al), "EC8 5.4.3.2.2(8)");
            R.Head("Saldimi"); R.Calc("Forca që mban", "F = Ast·fyd", $"{F(Urim.Area(dst), "0")}·{F(r.Fyd, "0")}", $"{F(F0, "0.0")} kN"); R.Calc("Gjatësia e saldimit me mbivendosje", "≈ 10·Øst nga njëra anë", $"10·{dst}", $"{Cm(w)} cm", "EN ISO 17660-1, kontrolloje në tekst"); R.Calc("Mandrina pranë saldimit", "5·Ø ose 20·Ø sipas vendit të saldimit", "", $"D0 = {Cm(ds)} cm", "EC2 tab. 8.1N b), kontrolloje në tekst"); R.Note("EC8 5.6.3(1): mbivendosja me saldim e shufrave gjatësore nuk lejohet në zonat kritike. Për rrathët teksti nuk u verifikua.");
            R.Head("Krahasimi"); R.Calc("Rrethi i salduar", "π·Ds + 10·Øst", "", $"L = {Cm(Lw)} cm"); R.Calc("Rrethi me grepa (KS-06)", "π·Ds + mbivendosja + 2 grepa", $"{F(Math.PI * ds, "0")} + {F(lap, "0")} + 2·{F(hook, "0")}", $"L = {Cm(Ll)} cm, PËRDORET"); R.Bars.Add(new(1, "rreth i salduar", dst, Lw, 1, "rreth")); R.Per = "1 rreth";
            var D = R.Picture; double k = Fig.Pick(D0, 80, 5, 10, 15, 20, 25, 50), rad = D0 / 2; Fig.Head(D, new P2(0, 210), "I SALDUAR", Fig.Sc(k)); void Sec(double x, bool weld)
            {
                var o = new P2(x + rad * k, 200 - rad * k); D.Add(new Hatch(Geo.CirclePts(o, rad * k, 72), Layers.ConcreteFill)); D.Add(new Circle(o, rad * k, Layers.Concrete)); double lw = Math.Max(0.3, dst * k), rb = ds / 2 - dst / 2.0 - dia / 2.0; for (int i = 0; i < n; i++) { double t = 2 * Math.PI * i / n + Math.PI / 2; D.Add(new Circle(o + new P2(Math.Cos(t), Math.Sin(t)) * (rb * k), dia / 2.0 * k, Layers.BarDot, true)); }
                if (!weld) { Fig.Bar(D, Fig.RingPath(default, ds / 2, lap, dst, hook), o, k, dst); return; }
                double half = w / 2 / (ds / 2), t0 = Math.PI / 2 + Math.PI / n; List<P2> A(double r0, double a0, double a1) => Enumerable.Range(0, 73).Select(i => a0 + (a1 - a0) * i / 72).Select(t => o + new P2(Math.Cos(t), Math.Sin(t)) * (r0 * k)).ToList(); D.Add(new PLine(A(ds / 2, t0 - half, t0 + 2 * Math.PI - half), false, Layers.Stirrup, lw)); D.Add(new PLine(A(ds / 2 - dst, t0 - half, t0 + half), false, Layers.Stirrup, lw)); D.Add(new PLine(A(ds / 2 - dst / 2.0, t0 - half * 0.9, t0 + half * 0.9), false, Layers.BarDot, lw * 0.5)); var q = o + new P2(Math.Cos(t0), Math.Sin(t0)) * (ds / 2 * k); D.L(q, q + new P2(-12, 9), Layers.Thin); D.T(q + new P2(-12.8, 9), 1.9, $"saldim {Cm(w)}", Layers.Text, HA.Right, VA.Middle, 0, true);
            }
            double x1 = 24; Sec(x1, true); double x2 = x1 + D0 * k + 26; Fig.Head(D, new P2(x2 - 4, 210), "ME GREPA (KS-06)", Fig.Sc(k)); Sec(x2, false); D.Add(new Dim(new P2(x1, 200 - D0 * k), new P2(x1 + D0 * k, 200 - D0 * k), -6, 1 / k, Layers.Dim, "Ø" + Cm(D0))); R.Scale = Fig.Sc(k);
        },
    };

    // ---------------------------------------------------------------- shkalla e salduar

    static LibEntry Ladder() => new()
    {
        Id = "NJ-07", Group = Grp, Name = "Shkallë dhe kafaz i salduar", ShapeCode = "", Use = LibUse.KnowOnly, UseNote = "Nuk ngujon betonin dhe nuk mban shufrat gjatësore: vetëm shtesë për prerjen në elemente jo sizmike. Rrjeta duhet me brinjë dhe klasë B ose C (EC8 5.4.1.1(4)).",
        Where = new[] { "Trarë të parafabrikuar, traveta me kapriatë, trarë të gjerë me ngarkesë vertikale (EC2 9.2.2(2)).", "Soleta: shkallë kundër shpimit; në vend të tyre SO-05." }, Place = new[] { "Shkalla futet mes stafave; telat horizontalë ankorojnë vertikalet sipër dhe poshtë (EC2 Fig. 8.5 c), d)).", "Stafat e mbyllura mbeten: mbajnë të paktën gjysmën e prerjes." },
        Inputs = new[] { Mm("b", "Gjerësia b", 400, 200, 2000), Mm("h", "Lartësia h", 500, 200, 2000), N("nl", "Shkallë në gjerësi", 2, 1, 8), Dia("dl", "Ø i shkallës", 8, 6, 8, 10, 12), Mm("sl", "Hapi i vertikaleve", 150, 50, 400, 25), In.Long(18), St(), Mm("s", "Hapi i stafave", 150, 50, 400, 25), Cover(), Conc(), Kn("V", "VEd", 250, 5000) },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double b = v["b"], h = v["h"], c = v["c"], V = v["V"], s = v["s"], sl = v["sl"]; int dst = r.StirrupDia, dia = v.Int("dia"), nl = v.Int("nl"), dl = v.Int("dl"); double d = h - c - dst - dia / 2.0, z = 0.9 * d, dt = Math.Ceiling(1.4 * dl); var (ct, vm) = Strut(V, b, z, r, 0); double vs = 2 * Urim.Area(dst) / s * z * r.Fyd * ct / 1000, vl = nl * Urim.Area(dl) / sl * z * r.Fyd * ct / 1000;
            R.Head("Prerja"); R.Check("Diagonalja e shtypur", "VRd,max = b·z·ν1·fcd/(cotθ + tanθ)", $"cotθ = {F(ct, "0.0")}", $"{F(vm, "0")} ≥ {F(V, "0")} kN", vm >= V - 1e-6, "EC2 6.2.3"); R.Calc("Stafat", "(Asw/s)·z·fywd·cotθ", $"2Ø{dst}/{Cm(s)}", $"{F(vs, "0")} kN"); R.Calc("Shkallët", "(n·As/sl)·z·fywd·cotθ", $"{nl}Ø{dl}/{Cm(sl)}", $"{F(vl, "0")} kN", "EC2 9.2.2(2)"); R.Check("Gjithsej", "≥ VEd", $"{F(vs, "0")} + {F(vl, "0")}", $"{F(vs + vl, "0")} ≥ {F(V, "0")} kN", vs + vl >= V - 1e-6); R.Check("Pjesa e stafave", "≥ 0.5·VEd (β3 = 0.5)", "", $"{F(vs, "0")} ≥ {F(0.5 * V, "0")} kN", vs >= 0.5 * V - 1e-6, "EC2 9.2.2(4)"); R.Check("Hapi", "sl ≤ 0.75·d", "", $"{Cm(sl)} ≤ {Cm(0.75 * d)} cm", sl <= 0.75 * d + 0.5, "EC2 9.2.2(6)");
            R.Head("Ankorimi i vertikaleve"); R.Calc("Një shufër tërthore e salduar", "Øt ≥ 1.4·Ø", $"1.4·{dl}", $"Ø{F(dt)}", "EC2 Fig. 8.5 d)"); double cov = Math.Max(3 * dl, 50); R.Calc("Mbulesa e pjesës së salduar", "≥ max(3·Ø; 50 mm)", $"max({3 * dl}; 50)", $"{Cm(cov)} cm", "EC2 8.5(2)"); R.Note("Largësitë e shufrave tërthore të salduara: kontrolloji te EC2 Fig. 8.5 c) dhe d) në tekst.");
            double yl = c + dst + dia + 8, hl = Math.Max(h - 2 * yl, 60); R.Bars.Add(new(1, "vertikale e shkallës", dl, hl, nl * (int)Math.Ceiling(1000 / sl), "drejt")); R.Bars.Add(new(2, "horizontale e shkallës", Math.Min(dt, 40), 1000, 2 * nl, "drejt")); R.Per = "1 m tra";
            var D = R.Picture; double k = Fig.Pick(Math.Max(b, h), 85, 5, 10, 15, 20, 25, 50); Fig.Head(D, new P2(0, 210), "PRERJA", Fig.Sc(k)); var p = new Pen(D, new P2(10, 200 - h * k), k); p.Rect(0, 0, b, h); double e = c + dst / 2.0, w0 = (dia + dst) / 2.0; p.Path(Fig.HoopPath(new P2[] { new(e, e), new(b - e, e), new(b - e, h - e), new(e, h - e) }, w0, r.StirrupHook(dst)), dst, true); double ax = c + dst + dia / 2.0; int nb = Math.Max(3, (int)Math.Ceiling((b - 2 * ax) / 150)); p.Dots(ax, b - ax, (b - 2 * ax) / nb, ax, dia); p.Dots(ax, b - ax, (b - 2 * ax) / nb, h - ax, dia);
            for (int i = 1; i <= nl; i++) { double x = ax + (b - 2 * ax) * i / (nl + 1) + dia * 0.9; p.Path(new P2[] { new(x, yl), new(x, yl + hl) }, dl, true); foreach (var y in new[] { yl + dt, yl + hl - dt }) p.Dot(x + (dl + dt) / 2, y, dt); } p.Dim(0, 0, b, 0, -5); p.Dim(0, 0, 0, h, 5);
            double x2 = 10 + b * k + 22, kl = Fig.Pick(Math.Max(1000, h * 1.5), 80, 10, 15, 20, 25, 50); Fig.Head(D, new P2(x2, 210), "SHKALLA", Fig.Sc(kl)); var q = new Pen(D, new P2(x2 + 4, 200 - h * kl), kl); q.Rect(0, 0, 1000, h, false); q.Edge((0, 0), (1000, 0)); q.Edge((0, h), (1000, h)); q.Break(0, 0, 0, h); q.Break(1000, 0, 1000, h); foreach (var y in new[] { yl + dt, yl + hl - dt }) q.Path(new P2[] { new(20, y), new(980, y) }, dt); double xa = 0.5 * (1000 % sl) + (1000 % sl == 0 ? sl / 2 : 0); for (double x = Math.Max(xa, 40); x < 980; x += sl) q.Path(new P2[] { new(x, yl), new(x, yl + hl) }, dl, true); q.Dim(Math.Max(xa, 40), 0, Math.Max(xa, 40) + sl, 0, -5); q.Txt(500, h, $"{nl} × Ø{dl}/{Cm(sl)}", 0, 2, HA.Center, VA.Bottom, 2.0, true); R.Scale = $"{Fig.Sc(k)}, {Fig.Sc(kl)}";
        },
    };
}
