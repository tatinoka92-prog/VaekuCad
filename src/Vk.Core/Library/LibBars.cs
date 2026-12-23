using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using static Vk.Core.Library.In;

namespace Vk.Core.Library;

using Dwg = Vk.Core.Drawing.Drawing;

/// <summary>Shufrat: ankorimi, ankorimi i stafës, mbivendosja, kthesa 1:6, tufat, gjatësia e prerjes, prerja nga 12 m.</summary>
static class LibBars
{
    const string Grp = "Shufrat: ankorimi, vazhdimi, prerja";
    static readonly int[] All16 = { 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32 };
    static LibInput Bond() => Pick("bond", "Kushtet e ngjitjes", 1, ("të mira", 1), ("të dobëta (sipër, h > 25 cm)", 0));

    public static IEnumerable<LibEntry> All() { yield return Anchor(); yield return LinkAnchor(); yield return Lap(); yield return Crank(); yield return Bundle(); yield return CutLength(); yield return Stock(); }

    // ================================================================= ankorimi

    static LibEntry Anchor() => new()
    {
        Id = "HE-01", Group = Grp, Name = "Format e ankorimit të shufrës", ShapeCode = "",
        Where = new[] { "Kudo ku shufra mbaron: hekuri i traut në kolonë, i soletës në tra, ankerat në themel.", "Pesë format e EC2 Fig. 8.1: e drejtë, kthesë 90°, grep, lak dhe shufër tërthore e salduar." },
        Place = new[] { "Kthesat dhe grepat ndihmojnë vetëm në tërheqje; në shtypje merret forma e drejtë (EC2 8.4.1(3)).", "Zakonisht: e drejtë kur ka vend, përndryshe kthesë 90°.", "Laku dhe shufra e salduar përdoren rrallë në vepër." },
        Inputs = new[] { Dia("dia", "Ø i shufrës", 20, All16), Conc(), Bond(), Mm("cd", "Betoni rreth shufrës cd", 60, 10, 200, 5, "më e vogla mes mbulesës dhe gjysmës së largësisë"), new LibInput("us", "Shfrytëzimi i hekurit", "%", 100, 20, 100, 5) },
        Make = (v, R) =>
        {
            var r = RulesOf(v); int dia = v.Int("dia"); bool good = v["bond"] > 0.5; double cd = v["cd"], us = v["us"] / 100, fbd = Eurocode.Fbd(r.Fck, dia, good), lb = dia / 4.0 * r.Fyd * us / fbd, min = Math.Max(0.3 * lb, Math.Max(10 * dia, 100));
            R.Head("Ankorimi bazë"); R.Calc("Tensioni i ngjitjes", "fbd = 2.25·η1·η2·fctd", $"η1 = {(good ? "1.0" : "0.7")}, η2 = {F(dia <= 32 ? 1 : (132 - dia) / 100.0)}, fctd = {F(Eurocode.Fctk005(r.Fck) / 1.5)}", $"{F(fbd)} MPa", "EC2 8.4.2");
            R.Calc("Gjatësia bazë", "lb,rqd = (Ø/4)·(σsd/fbd)", $"({dia}/4)·({F(r.Fyd * us, "0")}/{F(fbd)})", $"{Cm(lb)} cm = {F(lb / dia, "0")}Ø", "EC2 8.4.3"); R.Calc("Minimumi (tërheqje)", "max(0.3·lb,rqd; 10·Ø; 100)", "", $"{Cm(min)} cm", "EC2 8.4.4(1)");
            double a2 = Math.Clamp(1 - 0.15 * (cd - dia) / dia, 0.7, 1), a1 = cd > 3 * dia ? 0.7 : 1, a2b = Math.Clamp(1 - 0.15 * (cd - 3 * dia) / dia, 0.7, 1);
            R.Head("Gjatësia lbd për çdo formë"); double L1 = Math.Max(min, a2 * lb), L2 = Math.Max(min, a1 * a2b * lb), L5 = Math.Max(min, 0.7 * lb);
            R.Calc("a) E drejtë", "α2 = 1 − 0.15·(cd − Ø)/Ø, mes 0.7 dhe 1", $"cd = {F(cd, "0")}", $"α2 = {F(a2)}: {Cm(L1)} cm", "EC2 tab. 8.2"); R.Calc("b) Kthesë 90°", "α1 = 0.7 kur cd > 3·Ø; krahu ≥ 5·Ø", $"3·Ø = {3 * dia}", $"α1 = {F(a1)}: {Cm(L2)} cm", "EC2 tab. 8.2");
            R.Calc("c) Grep ≥ 150°", "si kthesa; krahu ≥ 5·Ø", $"5·Ø = {5 * dia}", $"{Cm(L2)} cm", "EC2 Fig. 8.1"); R.Calc("d) Lak (U)", "si kthesa; cd = mbulesa", "", $"{Cm(L2)} cm", "EC2 Fig. 8.1"); R.Calc("e) Shufër tërthore e salduar", "α4 = 0.7; Øt ≥ 0.6·Ø", $"0.6·{dia}", $"{Cm(L5)} cm", "EC2 Fig. 8.1");
            double man = Eurocode.Mandrel(dia); R.Calc("Mandrina e kthesës", dia <= 16 ? "4·Ø (Ø ≤ 16)" : "7·Ø (Ø > 16)", "", $"{Cm(man)} cm", "EC2 tab. 8.1N");
            R.Head("Zgjedhja VAEKU"); R.Calc("E drejtë në gjithë elementet", "lb,rqd pa zbritje, në 5 cm", "", $"{Cm(Num.Up(Math.Max(lb, min), 50))} cm"); R.Calc("Këmba 90° në themel", "max(15·Ø; 30 cm)", "", $"{Cm(r.Foot(dia))} cm");
            var D = R.Picture; double Lm = Math.Max(lb, L1), k = Fig.Pick(Lm + 500, 150, 5, 10, 15, 20, 25); double y = 215, rho = (man + dia) / 2; Fig.Head(D, new P2(0, y), "PESË FORMAT (EC2 FIG. 8.1)", Fig.Sc(k)); y -= 12;
            foreach (var (nm, i, L) in new[] { ("a) e drejtë", 0, L1), ("b) kthesë 90°", 1, L2), ("c) grep", 2, L2), ("d) lak", 3, L2), ("e) e salduar", 4, L5) })
            {
                double hh = Math.Max(100, i is 2 or 3 ? 2 * rho + 2 * dia + 60 : i == 1 ? 5 * dia + rho + 60 : 100), y0 = y - hh * k; var p = new Pen(D, new P2(38, y0), k); double W = Lm + 200, yb = hh - 40 - dia / 2.0;
                p.Fill((0, 0), (W, 0), (W, hh), (0, hh)); p.Edge((0, 0), (0, hh)); D.T(new P2(0, y0 + hh * k / 2), 2.1, nm, Layers.Text, HA.Left, VA.Middle, 0, true);
                double xe = L; var path = i switch { 1 => Pen.Bent(dia, (-150, yb), (xe, yb), (xe, yb - rho - 5 * dia)).ToList(), 2 => new List<P2> { new(-150, yb) }.Concat(Fig.HookAt(new P2(xe - rho, yb - rho), new P2(1, 0), -1, rho, 5 * dia, 150)).ToList(), 3 => new List<P2> { new(-150, yb) }.Concat(Fig.HookAt(new P2(xe - rho, yb - rho), new P2(1, 0), -1, rho, xe - rho + 150, 180)).ToList(), _ => new List<P2> { new(-150, yb), new(xe, yb) } };
                p.Path(path, dia); if (i == 4) p.Dot(xe - 5 * dia, yb - dia * 0.8, 0.6 * dia + 2); p.Dim(0, hh, xe, hh, 3.5, $"{(i == 0 ? "lbd" : i == 4 ? "α4·lb" : "lbd")} = {Cm(L)}"); y = y0 - 13;
            }
            R.Scale = Fig.Sc(k);
        },
    };

    // ================================================================= ankorimi i stafës

    static LibEntry LinkAnchor() => new()
    {
        Id = "HE-02", Group = Grp, Name = "Format e ankorimit të stafës", ShapeCode = "",
        Where = new[] { "Mbyllja e çdo stafe.", "Katër format e EC2 Fig. 8.5; në zona sizmike vlen vetëm grepi 135° me krah 10Ø." }, Place = new[] { "Brenda çdo grepi ose kthese duhet të ketë një shufër gjatësore (EC2 8.5(1)).", "Format e salduara c) dhe d) kërkojnë mbulesë ≥ max(3·Ø; 5 cm)." },
        Inputs = new[] { St(), Long() },
        Make = (v, R) =>
        {
            var r = RulesOf(v); int d = r.StirrupDia, dia = v.Int("dia"); double man = Eurocode.Mandrel(d), a = Math.Max(5 * d, 50), b = Math.Max(10 * d, 70), h = r.StirrupHook(d);
            R.Head("Krahët e drejtë pas kthesës"); R.Calc("a) Grep ≥ 135°", "max(5·Øst; 50 mm)", $"max({5 * d}; 50)", $"{Cm(a)} cm", "EC2 Fig. 8.5 a)"); R.Calc("b) Kthesë 90°", "max(10·Øst; 70 mm)", $"max({10 * d}; 70)", $"{Cm(b)} cm", "EC2 Fig. 8.5 b)"); R.Calc("c) Dy shufra tërthore të salduara", "përmasat në figurën e standardit", "", "—", "EC2 Fig. 8.5 c)"); R.Calc("d) Një shufër tërthore e salduar", "Øt ≥ 1.4·Øst", $"1.4·{d}", $"Ø{F(Math.Ceiling(1.4 * d))}", "EC2 Fig. 8.5 d)");
            R.Head("Zgjedhja VAEKU: grepi sizmik"); R.Check("Krahu i grepit 135°", "≥ 10·Øst", $"10·{d}", $"{Cm(h)} cm", h >= 10 * d, "EC8 5.6.1(2)"); R.Calc("Mandrina", "4·Øst", $"4·{d}", $"{Cm(man)} cm", "EC2 tab. 8.1N"); R.Calc("Hekuri i një grepi", "3π/4·(Ø + Øst)/2 + krahu", $"Ø = {dia}", $"{Cm(0.75 * Math.PI * (dia + d) / 2 + h)} cm");
            R.Note("Format c) dhe d) janë për rrjeta dhe kafaze të salduara në fabrikë; largësitë e sakta të shufrave tërthore shihen në figurën e standardit.");
            var D = R.Picture; double k = 1 / 5.0, rho = (dia + d) / 2.0; Fig.Head(D, new P2(0, 210), "KATËR FORMAT (EC2 FIG. 8.5) DHE GREPI SIZMIK", Fig.Sc(k)); int i = 0;
            foreach (var (nm, note) in new[] { ("a) grep", $"krahu {Cm(a)}"), ("b) kthesë 90°", $"krahu {Cm(b)}"), ("c) dy të salduara", "vetëm rrjeta"), ("d) një e salduar", $"Øt ≥ {F(Math.Ceiling(1.4 * d))}"), ("EC8: 135° me 10Ø", $"krahu {Cm(h)} · PËRDORET") })
            {
                double x = 4 + i % 3 * 66, y = 150 - i / 3 * 72; var p = new Pen(D, new P2(x, y), k); double H = 240, W = 220; p.Rect(0, 0, W, H, false); p.Edge((0, 0), (0, H), (W, H)); double xl = 30 + d / 2.0; var bar = new P2(xl + rho, H - 30 - d / 2.0 - rho);
                if (i is 0 or 4 or 1) { double tail = i == 0 ? a : i == 1 ? b : h; p.Path(new List<P2> { new(xl, 0) }.Concat(Fig.HookAt(bar, new P2(0, 1), -1, rho, tail, i == 1 ? 90 : 135)).ToList(), d, true); p.Dot(bar.X, bar.Y, dia); }
                else { p.Path(new P2[] { new(xl, 0), new(xl, H - 32) }, d, true); p.Dot(xl + d, H - 45, 1.4 * d); if (i == 2) p.Dot(xl + d, H - 80, d); }
                D.T(new P2(x, y - 2.5), 2.1, nm, Layers.Text, HA.Left, VA.Top, 0, true); D.T(new P2(x, y - 6.2), 1.8, note, Layers.Text, HA.Left, VA.Top); i++;
            }
            R.Scale = Fig.Sc(k);
        },
    };

    // ================================================================= mbivendosja

    static LibEntry Lap() => new()
    {
        Id = "HE-03", Group = Grp, Name = "Mbivendosja e shufrave", ShapeCode = "00", Where = new[] { "Kur shufra duhet më e gjatë se 12 m ose kur armimi vazhdon nga kati në kat." },
        Place = new[] { "Mbivendosjet vihen larg momentit më të madh: poshtë te mbështetja, sipër në mes të dritës.", "Fqinjët zhvendosen me ≥ 0.3·l0 mes skajeve; hapësira mes dy shufrave që mbivendosen ≤ min(4·Ø; 50 mm).", "Nga Ø20 stafat përqendrohen në dy të tretat e jashtme (EC2 8.7.4)." },
        Inputs = new[] { Dia("dia", "Ø i shufrës", 16, All16), Conc(), Bond(), Pick("p1", "Shufra të mbivendosura në një prerje", 50, ("≤ 25 %", 25), ("33 %", 33), ("50 %", 50), ("mbi 50 %", 100)), new LibInput("us", "Shfrytëzimi i hekurit", "%", 100, 20, 100, 5), In.St(), Mm("h", "Përmasa më e vogël e seksionit", 300, 100, 1500) },
        Make = (v, R) =>
        {
            var r = RulesOf(v); int dia = v.Int("dia"), dst = r.StirrupDia; bool good = v["bond"] > 0.5; double us = v["us"] / 100, fbd = Eurocode.Fbd(r.Fck, dia, good), lb = dia / 4.0 * r.Fyd * us / fbd, p1 = v["p1"], a6 = p1 >= 99 ? 1.5 : Math.Clamp(Math.Sqrt(p1 / 25), 1, 1.5), min = Math.Max(0.3 * a6 * lb, Math.Max(15 * dia, 200)), l0 = Num.Up(Math.Max(a6 * lb, min), r.LengthStep), gap = Num.Up(0.3 * l0, 50);
            R.Head("Gjatësia"); R.Calc("Tensioni i ngjitjes", "fbd = 2.25·η1·η2·fctd", $"η1 = {(good ? "1.0" : "0.7")}", $"{F(fbd)} MPa", "EC2 8.4.2"); R.Calc("Ankorimi bazë", "lb,rqd = (Ø/4)·(σsd/fbd)", $"({dia}/4)·({F(r.Fyd * us, "0")}/{F(fbd)})", $"{Cm(lb)} cm", "EC2 8.4.3"); R.Calc("Faktori i përqindjes", "α6 = √(ρ1/25), mes 1 dhe 1.5", $"ρ1 = {(p1 >= 99 ? "> 50" : F(p1))} %", F(a6), "EC2 tab. 8.3");
            R.Calc("Minimumi", "max(0.3·α6·lb,rqd; 15·Ø; 200)", "", $"{Cm(min)} cm", "EC2 8.7.3"); R.Calc("Mbivendosja", "l0 = α6·lb,rqd, në 5 cm", $"{F(a6)}·{F(lb, "0")}", $"{Cm(l0)} cm = {F(l0 / dia, "0")}Ø", "EC2 8.7.3"); R.Calc("Zhvendosja mes skajeve", "≥ 0.3·l0", $"0.3·{F(l0, "0")}", $"{Cm(gap)} cm", "EC2 8.7.2");
            R.Head("Stafat mbi mbivendosje"); double sE = Math.Min(v["h"] / 4, 100), sA = 50.0 * Urim.Area(dst) / dia, s = Math.Max(50, Num.Down(Math.Min(sE, sA), 25)); R.Calc("Hapi sizmik", "s ≤ min(h/4; 100)", $"min({F(v["h"] / 4, "0")}; 100)", $"{F(sE / 10, "0.0")} cm", "EC8 5.6.3(3)"); R.Calc("Nga forca", "s ≤ 50·Ast/Ø", $"50·{F(Urim.Area(dst), "0")}/{dia}", $"{F(sA / 10, "0.0")} cm", "EC8 5.6.3(4)"); R.Calc("Zgjidhet", "", "", $"StØ{dst}/{Cm(s)}");
            R.Check("Lloji i vazhdimit", "me mbivendosje deri Ø32", "", $"Ø{dia}", dia <= 32, "EC2 8.8");
            double waste = l0 / 12000 * 100; R.Calc("Hekur shtesë për mbivendosje", "l0 / 12 m", "", $"{F(waste, "0.0")} %"); R.Bars.Add(new(1, "pjesa e mbivendosur", dia, l0, 1, "drejt")); R.Per = "1 mbivendosje";
            var D = R.Picture; double W = 2 * l0 + gap + 800, k = Fig.Pick(W, 190, 10, 15, 20, 25, 50); Fig.Head(D, new P2(0, 205), p1 >= 99 ? "TË GJITHA NË NJË PRERJE (α6 = 1.5)" : "NË SHAH", Fig.Sc(k)); double dy = 11 / k, H = 5 * dy; var p = new Pen(D, new P2(2, 190 - H * k), k); p.Fill((0, 0), (W, 0), (W, H), (0, H));
            for (int i = 0; i < 4; i++) { double y = H - dy * (i + 1), x0 = 300 + (p1 >= 99 || i % 2 == 0 ? 0 : l0 + gap), o = 1.0 / k; p.Path(new P2[] { new(20, y + o), new(x0 + l0, y + o) }, dia); p.Path(new P2[] { new(x0, y - o), new(W - 20, y - o) }, dia); }
            p.Dim(300, H, 300 + l0, H, 5, $"l0 = {Cm(l0)}"); if (p1 < 99) { p.Dim(300 + l0, H, 300 + l0 + gap, H, 5, $"≥ {Cm(gap)}"); p.Dim(300 + l0 + gap, H, 300 + 2 * l0 + gap, H, 5, $"l0 = {Cm(l0)}"); }
            double y2 = 190 - H * k - 18; Fig.Head(D, new P2(0, y2), "STAFAT NË ZONËN E MBIVENDOSJES", Fig.Sc(k)); double hh = Math.Max(v["h"], 200); var q = new Pen(D, new P2(2, y2 - 12 - hh * k), k); q.Rect(0, 0, W, hh, false); q.Edge((0, 0), (W, 0)); q.Edge((0, hh), (W, hh)); double ya = 40 + dst + dia / 2.0; q.Path(new P2[] { new(20, ya), new(300 + l0, ya) }, dia); q.Path(new P2[] { new(300, ya + dia * 1.2), new(W - 20, ya + dia * 1.2) }, dia); q.Path(new P2[] { new(20, hh - ya), new(W - 20, hh - ya) }, dia);
            for (double x = 300; x <= 300 + l0 + 1; x += s) q.Path(new P2[] { new(x, 40), new(x, hh - 40) }, dst, true); for (double x = 300 + l0 + 200; x < W - 40; x += 200) q.Path(new P2[] { new(x, 40), new(x, hh - 40) }, dst, true); q.Dim(300, 0, 300 + l0, 0, -5); q.Txt(300 + l0 / 2, hh, $"StØ{dst}/{Cm(s)}", 0, 2, HA.Center, VA.Bottom, 2.0, true);
            R.Scale = Fig.Sc(k);
        },
    };

    // ================================================================= kthesa 1:6

    static LibEntry Crank() => new()
    {
        Id = "HE-04", Group = Grp, Name = "Kthesa e shufrës te mbivendosja (1:6)", ShapeCode = "26", Where = new[] { "Kolonat dhe skajet e mureve: shufra e katit poshtë kthehet brenda nyjës që të futet pranë shufrës së katit sipër." },
        Place = new[] { "Kthesa bëhet brenda soletës/traut, jo në mes të kolonës.", "Pjerrësia më e madhe 1:6 (praktikë); deri 1:12 forca anësore nuk llogaritet (EC2 9.5.3(5)).", "Stafat rreth pikës së kthesës mbajnë forcën anësore." },
        Inputs = new[] { Dia("dia", "Ø gjatësores", 20, 12, 14, 16, 18, 20, 22, 25, 28, 32), Mm("off", "Zhvendosja anash", 0, 0, 100, 5, "0 = Ø + 5 mm"), new LibInput("sl", "Pjerrësia 1 :", "", 6, 6, 16, 1), Mm("hj", "Lartësia e nyjës", 500, 150, 1500), In.St(), N("nb", "Shufra që kthehen", 6, 1, 40), N("legs", "Këmbë stafash në drejtim", 2, 2, 8), Conc() },
        Make = (v, R) =>
        {
            var r = RulesOf(v); int dia = v.Int("dia"), dst = r.StirrupDia, nb = v.Int("nb"), legs = v.Int("legs"); double off = v["off"] > 0 ? v["off"] : Num.Up(dia + 5, 5), sl = v["sl"], len = off * sl, hj = v["hj"], F1 = nb * Urim.Area(dia) * r.Fyd / sl, per = legs * Urim.Area(dst) * r.Fyd, sp = Math.Min(200, Math.Max(50, Num.Down(ColumnDesign.CrankSpacing(F1, legs, dst, r), 25))); int need = (int)Math.Ceiling(F1 / per - 1e-9);
            R.Head("Gjeometria"); R.Calc("Zhvendosja anash", "Ø + 5 mm", $"{dia} + 5", $"{Cm(off)} cm"); R.Calc("Lartësia e pjesës së pjerrët", "zhvendosja × pjerrësia", $"{F(off)}·{F(sl)}", $"{Cm(len)} cm"); R.Check("Hyn brenda nyjës", "≤ hj − 10 cm", "", $"{Cm(len)} ≤ {Cm(hj - 100)} cm", len <= hj - 100);
            R.Head("Forca anësore"); if (sl >= 12) R.Note("Pjerrësia ≤ 1:12: forca anësore mund të mos llogaritet (EC2 9.5.3(5)).");
            R.Calc("Forca në pikën e kthesës", "F = n·As·fyd / pjerrësia", $"{nb}·{F(Urim.Area(dia), "0")}·{F(r.Fyd, "0")}/{F(sl)}", $"{F(F1 / 1000, "0")} kN", "EC2 9.5.3(5)"); R.Calc("Një stafë mban", "këmbë·Ast·fyd", $"{legs}·{F(Urim.Area(dst), "0")}·{F(r.Fyd, "0")}", $"{F(per / 1000, "0")} kN"); int have = (int)Math.Floor(300 / sp + 1e-9) + 1;
            R.Check("Stafa rreth kthesës (±15 cm)", "n ≥ F / Fstafë", $"{F(F1 / 1000, "0")}/{F(per / 1000, "0")}", $"{have} ≥ {need} me hap {Cm(sp)} cm", have >= need);
            double l0 = r.Lap(dia), L = Num.Up(1500 + hj + l0, 50); R.Calc("Mbivendosja mbi soletë", "l0", "", $"{Cm(l0)} cm", "EC2 8.7.3");
            var D = R.Picture; double T = 700 + hj + l0 + 200, k = Fig.Pick(T, 185, 10, 15, 20, 25), b = 400; Fig.Head(D, new P2(0, 212), "NYJA ME KTHESËN", Fig.Sc(k)); var p = new Pen(D, new P2(34 + b / 2 * k, 205 - T * k), k); double z0 = 700, z1 = z0 + hj, w = b / 2 + 250;
            p.Fill((-b / 2, 0), (b / 2, 0), (b / 2, z0), (-b / 2, z0)); p.Fill((-w, z0), (w, z0), (w, z1), (-w, z1)); p.Fill((-b / 2, z1), (b / 2, z1), (b / 2, T), (-b / 2, T)); foreach (var sg in new[] { -1, 1 }) { p.Edge((sg * b / 2, 0), (sg * b / 2, z0), (sg * w, z0)); p.Edge((sg * w, z1), (sg * b / 2, z1), (sg * b / 2, T)); p.Break(sg * w, z0, sg * w, z1); }
            double x = b / 2 - 30 - dst - dia / 2.0, zt = z1 - 50, zb = zt - len; foreach (var sg in new[] { -1, 1 }) { p.Path(new P2[] { new(sg * x, 0), new(sg * x, zb), new(sg * (x - off), zt), new(sg * (x - off), z1 + l0) }, dia); p.Path(new P2[] { new(sg * x, z1), new(sg * x, T) }, dia); }
            for (double z = 50; z < zb - 160; z += 150) p.Path(new P2[] { new(-b / 2 + 30, z), new(b / 2 - 30, z) }, dst, true); for (double z = zb - 150; z <= zb + 151; z += sp) p.Path(new P2[] { new(-b / 2 + 30, z), new(b / 2 - 30, z) }, dst, true); for (double z = z1 + 50; z < z1 + l0; z += 100) p.Path(new P2[] { new(-b / 2 + 30, z), new(b / 2 - 30, z) }, dst, true);
            p.Dim(b / 2, z1, b / 2, z1 + l0, -6, $"l0 = {Cm(l0)}"); p.Dim(-w, zb, -w, zt, 5); p.Dim(-w, z0, -w, z1, 11); p.Lead(x - off / 2, (zb + zt) / 2, 26, 8, $"1:{F(sl)}"); p.Lead(b / 2 - 30, zb - sp / 2, 22, -9, $"StØ{dst}/{Cm(sp)} rreth kthesës"); p.Lead(-(x - off), z1 + l0 * 0.8, -14, 5, $"Ø{dia}");
            R.Bars.Add(new(1, "stafa rreth kthesës", dst, Num.Up(4 * (b - 60) + 2 * r.StirrupHook(dst), 50), have, "stafë")); R.Per = "1 nyje"; R.Scale = Fig.Sc(k);
        },
    };

    // ================================================================= tufat

    static LibEntry Bundle() => new()
    {
        Id = "HE-05", Group = Grp, Name = "Tufa shufrash", ShapeCode = "", Use = LibUse.Conditional, UseNote = "Vetëm kur shufrat një nga një nuk nxënë; së pari provohet Ø më i madh ose dy shtresa.",
        Where = new[] { "Trarë dhe kolona me shumë hekur, ku largësia e lirë nuk mjafton." }, Place = new[] { "Shufrat e tufës prekin njëra-tjetrën dhe lidhen me tel; të njëjtin Ø (EC2 8.9.1).", "Mbulesa dhe largësia maten nga skaji i tufës me Øn." },
        Inputs = new[] { Dia("dia", "Ø i shufrës", 20, All16), Pick("nb", "Shufra në tufë", 2, ("2", 2), ("3", 3), ("4 (shtypje, mbivendosje)", 4)), N("nt", "Tufa në rresht", 3, 2, 10), Mm("b", "Gjerësia b", 300, 200, 1500), In.St(), Cover(30), Conc(), Mm("dg", "Kokrriza më e madhe dg", 20, 8, 40, 1) },
        Make = (v, R) =>
        {
            var r = RulesOf(v); int dia = v.Int("dia"), nb = v.Int("nb"), nt = v.Int("nt"), dst = r.StirrupDia; double b = v["b"], c = v["c"], phn = Math.Min(dia * Math.Sqrt(nb), 1e3), wb = nb == 2 ? dia : 2 * dia, min = Math.Max(phn, Math.Max(v["dg"] + 5, 20)), ax = b / 2 - c - dst - wb / 2.0, gap = nt > 1 ? 2 * ax / (nt - 1) - wb : 1e3;
            R.Head("Ø ekuivalent"); R.Check("Øn", "Øn = Ø·√nb ≤ 55 mm", $"{dia}·√{nb}", $"{F(phn, "0.0")} mm", phn <= 55, "EC2 8.9.1(2)"); R.Calc("Hekuri i rreshtit", "nt·nb·As", $"{nt}·{nb}·{F(Urim.Area(dia), "0")}", $"{F(nt * nb * Urim.Area(dia) / 100)} cm²");
            R.Head("Largësitë"); R.Check("Largësia e lirë", "a ≥ max(Øn; dg + 5; 20)", $"max({F(phn, "0")}; {F(v["dg"] + 5)}; 20)", $"{Cm(gap)} ≥ {Cm(min)} cm", gap >= min - 0.5, "EC2 8.2, 8.9.1"); R.Check("Mbulesa", "c + Øst ≥ Øn", $"{F(c)} + {dst}", $"{Cm(c + dst)} ≥ {Cm(phn)} cm", c + dst >= phn, "EC2 4.4.1.2(3)"); R.Head("Ankorimi"); double lb = phn / 4 * r.Fyd / Eurocode.Fbd(r.Fck, Math.Min(phn, 32)); R.Calc("lb,rqd me Øn", "(Øn/4)·(fyd/fbd)", "", $"{Cm(lb)} cm", "EC2 8.9.2"); R.Calc("Shufrat e tufës mbarojnë në shah", "zhvendosja ≥ 1.3·lb,rqd kur Øn ≥ 32", "", $"{Cm(1.3 * lb)} cm", "EC2 8.9.2");
            var D = R.Picture; double h = Math.Max(400, b * 0.9), k = Fig.Pick(Math.Max(b, h), 110, 5, 10, 15, 20); Fig.Head(D, new P2(0, 205), "PRERJA", Fig.Sc(k)); var p = new Pen(D, new P2(12, 193 - h * k), k); p.Rect(0, 0, b, h); double e = c + dst / 2.0, w0 = (dia + dst) / 2.0; p.Path(Fig.HoopPath(new P2[] { new(e, e), new(b - e, e), new(b - e, h - e), new(e, h - e) }, w0, r.StirrupHook(dst)), dst, true);
            for (int i = 0; i < nt; i++) { double x = b / 2 + (nt == 1 ? 0 : -ax + 2 * ax * i / (nt - 1)), y = c + dst + dia / 2.0; var pts = nb switch { 2 => new[] { (0.0, 0.0), (0.0, (double)dia) }, 3 => new[] { (-dia / 2.0, 0.0), (dia / 2.0, 0.0), (0.0, dia * 0.87) }, _ => new[] { (-dia / 2.0, 0.0), (dia / 2.0, 0.0), (-dia / 2.0, (double)dia), (dia / 2.0, (double)dia) } }; foreach (var (dx, dy) in pts) p.Dot(x + dx, y + dy, dia); }
            foreach (var sx in new[] { -1, 1 }) p.Dot(b / 2 + sx * (b / 2 - c - dst - dia / 2.0), h - c - dst - dia / 2.0, dia); p.Dim(0, 0, b, 0, -5); p.Dim(0, 0, 0, h, 5); p.Txt(b, c + dst + dia, $"{nt} × ({nb}Ø{dia})", 5, 0, h: 2.1, bold: true); R.Scale = Fig.Sc(k);
        },
    };

    // ================================================================= gjatësia e prerjes

    static LibEntry CutLength() => new()
    {
        Id = "HE-06", Group = Grp, Name = "Gjatësia e prerjes së shufrës", ShapeCode = "11", Where = new[] { "Tabela e hekurit: sa pritet shufra para se të përkulet." }, Place = new[] { "Përmasat në skicë janë jashtë–jashtë.", "Gjatësia rrumbullakoset në 5 cm; tepria shkon te krahu i lirë ose te grepat." },
        Inputs = new[] { Dia("dia", "Ø i shufrës", 16, All16), Mm("A", "Krahu A (jashtë)", 400, 50, 6000), Mm("B", "Pjesa B (jashtë)", 3000, 50, 12000), Mm("C", "Krahu C (jashtë)", 400, 0, 6000, 50, "0 = pa krah të tretë (formë L)") },
        Make = (v, R) =>
        {
            int dia = v.Int("dia"); double A = v["A"], B = v["B"], C = v["C"], man = Eurocode.Mandrel(dia), ro = man / 2 + dia, rc = man / 2 + dia / 2.0; int n = C > 0 ? 2 : 1; double sum = A + B + C, cut = n * (2 * ro - Math.PI / 2 * rc), ex = sum - cut, L = Num.Up(ex, 50);
            R.Head("Llogaritja"); R.Calc("Shuma jashtë–jashtë", n == 2 ? "A + B + C" : "A + B", n == 2 ? $"{F(A, "0")} + {F(B, "0")} + {F(C, "0")}" : $"{F(A, "0")} + {F(B, "0")}", $"{Cm(sum)} cm"); R.Calc("Mandrina", dia <= 16 ? "4·Ø" : "7·Ø", "", $"{Cm(man)} cm", "EC2 tab. 8.1N"); R.Calc("Zbritja për një kthesë 90°", "2·(D/2 + Ø) − (π/2)·(D/2 + Ø/2)", $"2·{F(ro)} − 1.571·{F(rc)}", $"{Cm(cut / n)} cm"); R.Calc("Gjatësia e saktë", "shuma − kthesat", $"{F(sum, "0")} − {F(cut, "0")}", $"{Cm(ex)} cm"); R.Calc("Gjatësia e prerjes", "rrumbullakosur lart në 5 cm", "", $"{Cm(L)} cm", "VAEKU"); R.Check("Një copë nga shufra", "L ≤ 12 m", "", $"{F(L / 1000)} m", L <= 12000);
            R.Head("Vendi për përkulje"); R.Check("Krahu më i shkurtër", "≥ D/2 + Ø + 5·Ø", $"{F(ro + 5 * dia, "0")} mm", $"{Cm(n == 2 ? Math.Min(A, C) : A)} cm", (n == 2 ? Math.Min(A, C) : A) >= ro + 5 * dia, "EC2 Fig. 8.1"); R.Bars.Add(new(1, n == 2 ? "forma U" : "forma L", dia, L, 1, n == 2 ? "U" : "L")); R.Per = "1 copë";
            var D = R.Picture; double k = Fig.Pick(B, 150, 5, 10, 15, 20, 25, 50, 75, 100); Fig.Head(D, new P2(0, 205), "SKICA NË TABELË", Fig.Sc(k)); double H = Math.Max(A, C); if (H * k > 80) k = Fig.Pick(H, 80, 10, 15, 20, 25, 50, 75, 100); var p = new Pen(D, new P2(14, 190 - H * k), k); double o = dia / 2.0; var pts = n == 2 ? Pen.Bent(dia, (o, A), (o, o), (B - o, o), (B - o, C)) : Pen.Bent(dia, (o, A), (o, o), (B, o)); p.Path(pts, dia); p.Dim(0, 0, 0, A, 5, "A = " + Cm(A)); p.Dim(0, 0, B, 0, -5, "B = " + Cm(B)); if (n == 2) p.Dim(B, 0, B, C, -5, "C = " + Cm(C));
            double y2 = 190 - H * k - 26, kb = 60 / (6 * ro); Fig.Head(D, new P2(0, y2), "KTHESA", "pa shkallë"); var q = new Pen(D, new P2(20, y2 - 58), kb); q.Path(Pen.Bent(dia, (o, 4 * ro), (o, o), (4 * ro, o)), dia); D.Add(new Circle(q.P(ro, ro), man / 2 * kb, Layers.Hidden)); q.Txt(ro, ro, "D = " + Cm(man), 0, 0, HA.Center, h: 2.0); q.Thin((-0.6 * ro, 0), (0, 0)); q.Thin((0, -0.6 * ro), (0, 0)); q.Txt(4 * ro, o, $"Ø{dia}", 3, 0, h: 2.0, bold: true); R.Scale = Fig.Sc(k);
        },
    };

    // ================================================================= prerja nga 12 m

    static LibEntry Stock() => new()
    {
        Id = "HE-07", Group = Grp, Name = "Prerja nga shufrat 12 m", ShapeCode = "00", Where = new[] { "Plani i prerjes për çdo Ø: si dalin copat nga shufrat 12 m me firo sa më të vogël." }, Place = new[] { "Copat e gjata priten të parat, mbetjet plotësohen me copa të shkurtra.", "Mbetjet mbi 1 m ruhen për stafa, distancuesa dhe shtesa.", "Mbivendosjet vendosen që gjatësitë të dalin 12, 6, 4 ose 3 m." },
        Inputs = new[] { Dia("dia", "Ø", 16, All16), Mm("L1", "Copa 1", 4300, 300, 12000), N("n1", "Sasia 1", 24, 0, 500), Mm("L2", "Copa 2", 3150, 300, 12000), N("n2", "Sasia 2", 16, 0, 500), Mm("L3", "Copa 3", 1500, 300, 12000), N("n3", "Sasia 3", 30, 0, 500) },
        Make = (v, R) =>
        {
            int dia = v.Int("dia"); var pcs = new List<CutPiece>(); for (int i = 1; i <= 3; i++) if (v.Int("n" + i) > 0) { pcs.Add(new CutPiece(i.ToString(), dia, v["L" + i], v.Int("n" + i))); R.Bars.Add(new(i, "copa " + i, dia, v["L" + i], v.Int("n" + i), "drejt")); }
            R.Per = "listën"; if (pcs.Count == 0) { R.Note("Shkruaj të paktën një sasi."); return; }
            var pl = Cutting.Optimize(pcs, 12000)[0]; R.Head("Rezultati"); R.Calc("Hekuri i nevojshëm", "Σ n·L", "", $"{F(pl.NeedM)} m"); R.Calc("Shufra 12 m", "", "", $"{pl.Bars} copë = {F(pl.BoughtM, "0")} m = {F(pl.BoughtKg, "0")} kg"); R.Calc("Firoja", "(blerë − nevojshme)/blerë", $"({F(pl.BoughtM, "0")} − {F(pl.NeedM)})/{F(pl.BoughtM, "0")}", $"{F(pl.WastePct, "0.0")} % = {F(pl.WasteKg, "0")} kg"); R.Calc("Prej saj mbetje ≥ 1 m", "ripërdoret", "", $"{F(pl.ReusableM(1000))} m"); R.Calc("Humbja e vërtetë", "mbetjet < 1 m", "", $"{F(pl.ScrapPct(1000), "0.0")} %");
            R.Head("Modelet e prerjes"); foreach (var q in pl.Patterns) R.Calc($"{q.Reps} shufra", q.Text + " m", "", $"mbetet {Cm(12000 - q.Used)} cm");
            var D = R.Picture; double k = 160 / 12000.0, y = 200; Fig.Head(D, new P2(0, 208), "SI PRITEN SHUFRAT 12 m", "1:75");
            foreach (var q in pl.Patterns.Take(16)) { double x = 16; D.T(new P2(12, y - 2), 2.1, $"{q.Reps} ×", Layers.Text, HA.Right, VA.Middle, 0, true); foreach (var (pc, m) in q.Parts) for (int i = 0; i < m; i++) { double w = pc.Length * k; D.Rect(new P2(x, y - 4), new P2(x + w, y), Layers.Bar); if (w > 5) D.T(new P2(x + w / 2, y - 2), 1.7, w > 12 ? $"{pc.Label}: {Cm(pc.Length)}" : pc.Label, Layers.Text, HA.Center, VA.Middle); x += w; } if (12000 - q.Used > 1) { double w = (12000 - q.Used) * k; D.Add(new Hatch(new[] { new P2(x, y - 4), new P2(x + w, y - 4), new P2(x + w, y), new P2(x, y) }, Layers.ConcreteFill)); D.Rect(new P2(x, y - 4), new P2(x + w, y), Layers.Thin); D.T(new P2(x + w + 1.5, y - 2), 1.7, Cm(12000 - q.Used), Layers.Text, HA.Left, VA.Middle); } y -= 8; }
            if (pl.Patterns.Count > 16) D.T(new P2(16, y - 2), 1.9, $"… dhe {pl.Patterns.Count - 16} modele të tjera", Layers.Text, HA.Left, VA.Middle); D.T(new P2(16, y - 7), 1.8, "gri = mbetja (cm)", Layers.Text, HA.Left, VA.Middle); R.Scale = "1:75";
        },
    };
}
