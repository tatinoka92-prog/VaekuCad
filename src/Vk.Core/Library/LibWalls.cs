using Vk.Core.Drawing;
using Vk.Core.Rules;
using static Vk.Core.Library.In;

namespace Vk.Core.Library;

/// <summary>Muret sizmike: elementet skajore (drejt, L, T), lidhja e trupit, arkitra, diagonalet e trarëve lidhës, kapëset U.</summary>
static class LibWalls
{
    const string Grp = "Stafat e mureve";

    static readonly string[] Place =
    {
        "Stafat e mbyllura vihen vetëm në skaje dhe ku takohen dy a më shumë mure; në trup ka shpërndarës horizontalë.",
        "Në hcr hapi i dendur; mbi të hapi normal. Stafat vazhdojnë nëpër soletë.",
        "Horizontalet e trupit futen brenda elementit skajor dhe ankorohen me kthesë.",
    };

    static LibInput[] Ends(double bw, double lw) => new[]
    {
        Mm("bw", "Trashësia e murit bw", bw, 150, 600), Mm("lw", "Gjatësia e murit lw", lw, 1000, 12000, 100), Mm("hw", "Lartësia e murit hw", 19200, 3000, 60000, 100), N("ns", "Katet", 6, 1, 25),
        Mm("H", "Lartësia e katit hs", 3200, 2000, 8000), Mm("hj", "Trashësia e soletës", 200, 120, 600), Dia("dia", "Ø gjatësores", 16, 12, 14, 16, 18, 20, 22, 25), In.St(), Cover(25), Conc(), Cls(),
        Kn("N", "NEd i gjithë murit", 3000, 60000, 100), Dia("db", "Ø vertikal i trupit", 12, 8, 10, 12, 14, 16), Mm("sb", "Hapi i trupit", 200, 100, 300, 25), S(),
    };

    static LibEntry End(string id, string name, string kind, string[] where, string[] place) => new()
    {
        Id = id, Group = Grp, Name = name, ShapeCode = "51", Where = where, Place = place.Concat(Place).ToArray(), Inputs = Ends(250, 3000),
        Make = (v, R) =>
        {
            var r = RulesOf(v); double bw = v["bw"], lw = Math.Max(v["lw"], 4 * bw), hs = v["H"], c = v["c"]; int dst = r.StirrupDia, dia = v.Int("dia"); bool dch = r.Class == Ductility.DCH;
            R.Head("Elementi skajor");
            double lc = Math.Min(WallDesign.BoundaryLength(lw, bw), Math.Floor(lw / 2 / 50) * 50), hcr = WallDesign.Hcr(lw, v["hw"], hs, v.Int("ns"));
            R.Calc("Gjatësia e elementit skajor", "lc ≥ max(0.15·lw; 1.5·bw)", $"max({F(0.15 * lw, "0")}; {F(1.5 * bw, "0")})", $"{Cm(lc)} cm", "EC8 5.4.3.4.2(6)");
            double tmin = WallDesign.BoundaryMinThickness(lc, bw, lw, hs);
            R.Check("Trashësia në skaj", lc <= Math.Max(2 * bw, 0.2 * lw) ? "bw ≥ max(200; hs/15)" : "bw ≥ max(200; hs/10)", $"hs = {F(hs, "0")}", $"{Cm(bw)} ≥ {Cm(tmin)} cm", bw >= tmin - 0.5, "EC8 5.4.3.4.2(10)");
            R.Calc("Lartësia kritike", "hcr = max(lw; hw/6), ≤ 2·lw, ≤ hs (deri 6 kate) ose 2·hs", $"max({F(lw, "0")}; {F(v["hw"] / 6, "0")})", $"{Cm(hcr)} cm", "EC8 5.4.3.4.2(1)");
            double rv = 2 * Urim.Area(v["db"]) / (bw * v["sb"]);
            R.Check("Hekuri vertikal i trupit", "ρv = 2·As/(bw·s) ≥ 0.2 %", $"2Ø{v.Int("db")}/{Cm(v["sb"])}", $"{F(rv * 100)} %", rv >= 0.002 - 1e-6, "EC2 9.6.2");
            Section s; SectionBars sb;
            if (kind == "drejt")
            {
                s = Section.Rect(bw, lc);
                double a = c + dst + dia / 2.0, smax = dch ? 150 : 200;
                int ny = Math.Max(2, (int)Math.Ceiling((lc - 2 * a) / smax - 1e-9) + 1);
                sb = SectionDesign.FromGrid(s, new ColumnBars(dia, 2, ny), c, r);
            }
            else
            {
                double b = kind == "L" ? Math.Max(lc, bw + 250) : bw + 2 * Math.Max(150, Num.Up(lc - bw, 50) / 2);
                s = LibColumns.Shape(kind, Num.Up(b, 50), Math.Max(lc, bw + 250), bw);
                sb = SectionDesign.WithCount(s, dia, (int)Math.Ceiling(Math.Max(r.RhoWallBoundary, 0.008) * s.Area / Urim.Area(dia)), c, r) ?? throw new InvalidOperationException("Seksioni është tepër i vogël për këtë mbulesë.");
            }
            double share = v["N"] * s.Area / (lw * bw);
            R.Calc("Pjesa e NEd në element", "N = NEd·Ac,skaj/(lw·bw)", $"{F(v["N"], "0")}·{F(s.Area / 1000, "0")}/{F(lw * bw / 1000, "0")}", $"{F(share, "0")} kN");
            LibColumns.Column(R, s, sb, r, c, hs, v["hj"], share, 0, v["s"], wall: new(hcr, rv, v["db"]));
            // vendi i elementit në mur
            var d = R.Picture; var e = d.Extents;
            double k = Fig.Pick(lw, 100, 25, 50, 75, 100, 150), y = e.MinY + bw * k + 6;
            if (kind != "drejt") y = Math.Max(y, e.MinY + s.Outline.Max(q => q.Y) * k + 4);
            // nën prerjen dhe format (shtylla majtas deri te 112 mm), sado të larta të jenë
            double low = 1e9; foreach (var it in d.Items) { var ib = Box.Empty; it.Extend(ref ib); if (ib.MaxX < 112) low = Math.Min(low, ib.MinY); }
            y = Math.Min(y, low - 14);
            Fig.Head(d, new P2(0, y + 7), "VENDI NË MUR (PLAN)", Fig.Sc(k));
            var p = new Pen(d, new P2(0, y - bw * k), k);
            p.Rect(0, 0, lw, bw);
            var o = Geo.BoundsOf(s.Outline);
            var spots = kind == "drejt" ? new[] { (0.0, lc), (lw - lc, lw) } : kind == "L" ? new[] { (0.0, o.H) } : new[] { (lw - o.H, lw) };
            foreach (var (a, b) in spots) d.Rect(p.P(a, 0), p.P(b, bw), Layers.Stirrup, 0.5);
            p.Dim(spots[0].Item1, 0, spots[0].Item2, 0, -4);
        },
    };

    public static IEnumerable<LibEntry> All()
    {
        yield return End("MU-01", "Element skajor i drejtë", "drejt", new[] { "Skajet e lira të mureve sizmike dhe anët e hapjeve të mëdha.", "Punon si koloncinë: shufra më të trasha dhe stafa të mbyllura." },
            new[] { "Stafa e jashtme rrethon gjithë lc; stafat e brendshme rrethojnë çiftet e shufrave." });
        yield return End("MU-02", "Element skajor në qoshe (L)", "L", new[] { "Qoshja ku takohen dy mure, p.sh. qoshet e kafazit të ashensorit." },
            new[] { "Një stafë për çdo krah; kryqëzohen në qoshe. Të dy muret armohen si një element." });
        yield return End("MU-03", "Element në bashkim (T)", "T", new[] { "Bashkimi i murit me një mur tjetër, p.sh. muri ndarës mes dy ashensorëve." },
            new[] { "Stafa e krahut të gjatë futet deri te faqja e jashtme e murit tjetër." });
        yield return Body();
        yield return LibBeams.Beam("MU-05", "Arkitra mbi derë (trau lidhës)", "51", LibUse.Yes, "", new[] { "Trau mbi derën e ashensorit ose mbi një hapje në murin sizmik." },
            new[] { "Stafa të dendura në gjithë dritën; hekuri i sipërm dhe i poshtëm hyn në mur me gjatësinë e ankorimit nga dy anët.", "Kur l/h < 3 dhe VEd > fctd·bw·d, duhen diagonale (MU-06)." },
            LibBeams.Geo0(250, 700, 2, 2).Select(i => i.Key switch { "ln" => i with { Value = 2200, Min = 600 }, "V" => i with { Value = 150 }, "dia" => i with { Value = 16 }, "bc" => i with { Label = "Muri anash (pamje)", Value = 600 }, _ => i }).ToArray(), 2, "", Grp);
        yield return Diagonal();
        yield return Caps();
    }

    // ================================================================= trupi

    static LibEntry Body() => new()
    {
        Id = "MU-04", Group = Grp, Name = "Stafat lidhëse të trupit", ShapeCode = "51",
        Where = new[] { "Lidhin rrjetat e dy faqeve në trupin e murit.", "Detyrim kur hekuri vertikal i kalon 2 % ose është jashtë horizontaleve (EC2 9.6.4)." },
        Place = new[] { "Stafë e mbyllur rreth dy vertikaleve fqinje në të dy faqet (jo lak i ngushtë), në shah.", "Rrjeti i lidhjeve 40×40 cm: 6.3 copë për m², më shumë se 4 që kërkon EC2.", "Grepat 135°, si te stafat e tjera." },
        Inputs = new[]
        {
            Mm("bw", "Trashësia bw", 250, 150, 600), Mm("lw", "Gjatësia lw", 3000, 1000, 12000, 100), Dia("dv", "Ø vertikal", 12, 8, 10, 12, 14, 16), Mm("sv", "Hapi vertikal", 200, 100, 300, 25),
            Dia("dh", "Ø horizontal", 10, 8, 10, 12, 14, 16), Mm("sh", "Hapi horizontal", 200, 100, 300, 25), Mm("g", "Rrjeti i lidhjeve", 400, 200, 600), In.St(), Cover(25), Conc(), Cls(), Kn("V", "VEd nga analiza", 500, 20000),
        },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double bw = v["bw"], lw = v["lw"], sv = v["sv"], sh = v["sh"], g = Math.Max(v["g"], sv), c = v["c"]; int dv = v.Int("dv"), dh = v.Int("dh"), dst = r.StirrupDia; bool dch = r.Class == Ductility.DCH;
            double av = 2 * Urim.Area(dv) / sv, ah = 2 * Urim.Area(dh) / sh, hook = r.StirrupHook(dst);
            R.Head("Rrjetat e dy faqeve");
            R.Check("Vertikali", "As,v = 2·As/s ≥ 0.002·Ac", $"2Ø{dv}/{Cm(sv)}; 0.002·{F(bw, "0")}·1000", $"{F(av * 10)} ≥ {F(0.02 * bw)} cm²/m", av >= 0.002 * bw - 1e-9, "EC2 9.6.2");
            R.Check("Hapi vertikal", "s ≤ min(3·bw; 400)" + (dch ? ", DCH ≤ min(250; 25·Ø)" : ""), $"min({F(3 * bw, "0")}; 400)", $"{Cm(sv)} ≤ {Cm(WallDesign.BodyMax(bw, r.Class, dv))} cm", sv <= WallDesign.BodyMax(bw, r.Class, dv) + 0.5, "EC2 9.6.2(3)");
            double hmin = Math.Max(0.25 * av, 0.001 * bw);
            R.Check("Horizontali", "As,h ≥ max(25 % As,v; 0.001·Ac)", $"max({F(2.5 * av)}; {F(0.01 * bw)})", $"{F(ah * 10)} ≥ {F(hmin * 10)} cm²/m", ah >= hmin - 1e-9, "EC2 9.6.3");
            R.Head("Prerja e murit");
            double ve = 1.5 * v["V"], z = 0.8 * lw, nu = 0.6 * (1 - r.Fck / 250), rs = ah * z * r.Fyd * 2.5 / 1000, rm = bw * z * nu * r.Fcd / 2.9 / 1000;
            R.Calc("Prerja e projektimit", "VEd' = 1.5·VEd", $"1.5·{F(v["V"], "0")}", $"{F(ve, "0")} kN", "EC8 5.4.2.4(7)");
            R.Check("Rezistenca e prerjes", "VRd = min(As,h·0.8lw·fywd·cotθ; VRd,max), cotθ = 2.5", $"min({F(rs, "0")}; {F(rm, "0")})", $"{F(Math.Min(rs, rm), "0")} ≥ {F(ve, "0")} kN", Math.Min(rs, rm) >= ve, "EC2 6.2.3");
            R.Head("Lidhja e rrjetave");
            double n = 1e6 / (g * g), rv = av / bw;
            R.Check("Lidhje për m²", "n = 1/(g·g) ≥ 4", $"1/({F(g / 1000)}·{F(g / 1000)})", $"{F(n, "0.0")} copë/m²", n >= 4 - 1e-6, "EC2 9.6.4(2)");
            R.Check("Hekuri vertikal gjithsej", "ρv ≤ 2 %, përndryshe stafa si te kolonat", "", $"{F(rv * 100)} %", rv <= 0.02, "EC2 9.6.4(1)");
            double yh = bw / 2 - c - dh / 2.0, yv = yh - dh / 2.0 - dv / 2.0, w = (dv + dst) / 2.0, yl = yv + w;
            var hoop = new Hoop("lidhëse trupi", new P2[] { new(-w, -yl), new(sv + w, -yl), new(sv + w, yl), new(-w, yl) });
            double len = Num.Up(hoop.Perimeter + 2 * hook, r.LengthStep); int cnt = (int)Math.Ceiling(n);
            R.Bars.Add(new(1, "vertikale", dv, 1000, 2 * (int)Math.Ceiling(1000 / sv), "drejt")); R.Bars.Add(new(2, "horizontale", dh, 1000, 2 * (int)Math.Ceiling(1000 / sh), "drejt"));
            R.Bars.Add(new(3, "stafë lidhëse", dst, len, cnt, "stafë")); R.Per = "1 m² mur";

            var d = R.Picture; double k = 1 / 10.0, kf = 1 / 25.0, L = 1500;
            Fig.Head(d, new P2(0, 210), "PRERJA NË PLAN", Fig.Sc(k));
            var p = new Pen(d, new P2(12, 198 - bw / 2 * k), k);
            p.Fill((0, -bw / 2), (L, -bw / 2), (L, bw / 2), (0, bw / 2)); p.Edge((0, bw / 2), (L, bw / 2)); p.Edge((0, -bw / 2), (L, -bw / 2)); p.Break(0, -bw / 2, 0, bw / 2); p.Break(L, -bw / 2, L, bw / 2);
            foreach (var sg in new[] { -1, 1 }) p.Path(new P2[] { new(20, sg * yh), new(L - 20, sg * yh) }, dh);
            var xs = new List<double>(); for (double x = 100; x < L - 40; x += sv) xs.Add(x);
            foreach (var x in xs) foreach (var sg in new[] { -1, 1 }) p.Dot(x, sg * yv, dv);
            int step = Math.Max(2, (int)Math.Round(g / sv)); int q = 0;
            for (int i = 0; i + 1 < xs.Count; i += step) p.Path(Fig.HoopPath(hoop.Corners.Select(o => o + new P2(xs[i], 0)).ToList(), w, hook, q++), dst, true);
            p.Dim(0, -bw / 2, 0, bw / 2, 5); p.Dim(xs[0], -bw / 2, xs[1], -bw / 2, -5); if (xs.Count > step) p.Dim(xs[0], -bw / 2, xs[step], -bw / 2, -11);
            p.Lead(xs[^1], yv, 8, 10, $"Ø{dv}/{Cm(sv)} vertikale"); p.Lead(xs[^1] - 60, yh, 2, 13.5 + (bw / 2 - yh) * 0, $"Ø{dh}/{Cm(sh)} horizontale");
            double y2 = 198 - bw * k - 26;
            Fig.Head(d, new P2(0, y2), "PAMJA (LIDHJET NË SHAH)", Fig.Sc(kf));
            var e = new Pen(d, new P2(8, y2 - 8 - 2000 * kf), kf); double H = 2000, B = 2400;
            e.Rect(0, 0, B, H);
            for (double x = 100; x < B; x += sv) e.Thin((x, 0), (x, H)); for (double y = 100; y < H; y += sh) e.Thin((0, y), (B, y));
            int row = 0; double gv = Math.Max(sh, Math.Round(g / sh) * sh), gh = Math.Max(sv, Math.Round(g / sv) * sv);
            for (double y = 100; y < H - 1; y += gv, row++)
                for (double x = 100 + (row % 2) * Math.Round(gh / 2 / sv) * sv; x + sv < B; x += gh) e.Path(new P2[] { new(x - 20, y), new(x + sv + 20, y) }, 30, true);
            e.Dim(100, 0, 100 + gh, 0, -4); e.Dim(0, 100, 0, 100 + gv, 4);
            Fig.Head(d, new P2(120, y2), "FORMA E STAFËS", Fig.Sc(k));
            Fig.Flow(d, new[] { Fig.Shape(3, hoop, dst, dv, hook, len, k, $"{F(n, "0.0")} copë/m² · grep {Cm(hook)}") }, new P2(120, y2 - 7), 85);
            R.Scale = $"{Fig.Sc(k)}, {Fig.Sc(kf)}";
        },
    };

    // ================================================================= diagonalet

    static LibEntry Diagonal() => new()
    {
        Id = "MU-06", Group = Grp, Name = "Diagonale me stafa te trau lidhës", ShapeCode = "51", Use = LibUse.Conditional,
        UseNote = "Vetëm te trau lidhës i shkurtër (l/h ≤ 3) kur VEd > fctd·bw·d (EC8 5.5.3.5(2), (3)). Brinja e çdo grupi të jetë të paktën 0.5·bw.",
        Where = new[] { "Trau lidhës i shkurtër dhe i lartë mes dy mureve sizmike, kryesisht në DCH." },
        Place = new[]
        {
            "Dy grupe diagonale në X; secili punon si kolonë me stafat e veta të mbyllura.", "Në mes grupet kryqëzohen: shufrat e njërit kalojnë brenda tjetrit, prandaj stafat e tij janë më të ngushta me 2·(Ø + Øst).",
            "Ankorimi në mur 50 % më i gjatë se i zakonshmi.", "Në faqet e traut vihet rrjetë e hollë; gjatësoret e saj nuk ankorohen në mure, hyjnë vetëm 15 cm.",
        },
        Inputs = new[]
        {
            Mm("l", "Drita l", 1500, 600, 5000), Mm("h", "Lartësia h", 800, 400, 3000), Mm("bw", "Trashësia bw", 300, 200, 800), N("n", "Shufra për diagonale", 4, 4, 8), Dia("dia", "Ø diagonales", 22, 12, 14, 16, 18, 20, 22, 25, 28, 32),
            In.St(), Cover(25), Conc(), Kn("V", "VEd", 400, 5000),
        },
        Make = (v, R) =>
        {
            var r = RulesOf(v); r.Class = Ductility.DCH; double l = v["l"], h = v["h"], bw = v["bw"], c = v["c"]; int n = v.Int("n") / 2 * 2, dia = v.Int("dia"), dst = r.StirrupDia;
            double d0 = h - c - 30, fctd = 0.7 * Eurocode.Fctm(r.Fck) / 1.5, vc = fctd * bw * d0 / 1000;
            // grupi: dy kolona shufrash, brinjët ≥ 0.5·bw
            double bi = Math.Max((n / 2 - 1) * (dia + 40.0), 0.55 * bw - dst - dia), hi = Math.Max(40, Math.Min(0.6 * bw, bw - 2 * c - 20) - 2 * dst - dia), a = Math.Atan2(h - 2 * c - 2 * dst - bi - dia, l);
            R.Head("A duhen diagonale?");
            R.Calc("Prerja që mban betoni", "fctd·bw·d", $"{F(fctd)}·{F(bw, "0")}·{F(d0, "0")}", $"{F(vc, "0")} kN" + (v["V"] > vc ? " < VEd" : " ≥ VEd"), "EC8 5.5.3.5(2)");
            bool need = v["V"] > vc && l / h <= 3;
            R.Calc("Raporti i dritës", "l/h > 3 → si tra i zakonshëm", $"{F(l, "0")}/{F(h, "0")}", F(l / h), "EC8 5.5.3.5(2)");
            R.Note(need ? "Duhen diagonale: VEd e kalon rezistencën e betonit dhe trau është i shkurtër." : "Diagonalet nuk janë të detyrueshme: mjafton arkitra e zakonshme (MU-05).");
            R.Head("Diagonalet");
            double asi = n * Urim.Area(dia), vr = 2 * asi * r.Fyd * Math.Sin(a) / 1000;
            R.Calc("Këndi me aksin", "tanα = (h − 2c − grupi)/l", "", $"{F(a * 180 / Math.PI, "0.0")}°");
            R.Check("Rezistenca e X-it", "VEd ≤ 2·Asi·fyd·sinα", $"2·{F(asi, "0")}·{F(r.Fyd, "0")}·{F(Math.Sin(a), "0.000")}", $"{F(vr, "0")} ≥ {F(v["V"], "0")} kN", vr >= v["V"], "EC8 5.5.3.5(3)a");
            double lb = Num.Up(1.5 * Eurocode.Anchorage(dia, r.Fck, r.Fyk, false), 50);
            R.Calc("Ankorimi në mur", "1.5·lbd", $"1.5·{F(Eurocode.Anchorage(dia, r.Fck, r.Fyk, false), "0")}", $"{Cm(lb)} cm", "EC8 5.5.3.5(3)b");
            double b0 = Math.Min(bi, hi) + dia, lim = Math.Min(b0 / 3, Math.Min(125, 6 * dia)), s = Math.Max(50, Num.Down(Math.Min(lim, r.StirrupCritMax), r.SpacingStep));
            R.Check("Hapi i stafave të grupit", "s ≤ min(b0/3; 125; 6·Ø), si kolona DCH", $"min({F(b0 / 3, "0")}; 125; {6 * dia})", $"{Cm(s)} ≤ {Cm(lim)} cm", s <= lim, "EC8 5.5.3.5(3)c, 5.5.3.2.2(12)");
            double hook = r.StirrupHook(dst), Ld = l / Math.Cos(a), Lb = Num.Up(Ld + 2 * lb, r.LengthStep), wx = bi + dia + dst, wy = hi + dia + dst; int ns = (int)Math.Ceiling(Ld / s) + 1;
            var hp = new Hoop("diagonales", new P2[] { new(-wx / 2, -wy / 2), new(wx / 2, -wy / 2), new(wx / 2, wy / 2), new(-wx / 2, wy / 2) }); double len = Num.Up(hp.Perimeter + 2 * hook, r.LengthStep);
            R.Bars.Add(new(1, "diagonale", dia, Lb, 2 * n, "drejt")); R.Bars.Add(new(2, "stafë e grupit", dst, len, 2 * ns, "stafë")); R.Per = "1 tra lidhës";

            var d = R.Picture; double ext = lb * Math.Cos(a) + 150, k = Fig.Pick(l + 2 * ext, 190, 15, 20, 25, 50, 75), ks = Fig.Pick(h, 80, 10, 15, 20, 25);
            Fig.Head(d, new P2(0, 220), "PAMJA", Fig.Sc(k));
            double over = lb * Math.Sin(a) + 150; var p = new Pen(d, new P2(6 + ext * k, 212 - (h + over) * k), k);
            p.Fill((-ext, -over), (0, -over), (0, 0), (l, 0), (l, -over), (l + ext, -over), (l + ext, h + over), (l, h + over), (l, h), (0, h), (0, h + over), (-ext, h + over));
            p.Edge((0, -over), (0, 0), (l, 0), (l, -over)); p.Edge((0, h + over), (0, h), (l, h), (l, h + over));
            foreach (var sg in new[] { 1, -1 })
            {
                var u = new P2(Math.Cos(a), sg * Math.Sin(a)); var m = new P2(l / 2, h / 2); var nn = u.Perp;
                for (int i = 0; i < n / 2; i++) { double o = n / 2 == 1 ? 0 : -bi / 2 + bi * i / (n / 2 - 1); p.Path(new[] { m + nn * o - u * (Lb / 2), m + nn * o + u * (Lb / 2) }, dia); }
                for (int i = 0; i < ns; i++) { double t = -Ld / 2 + Ld * i / (ns - 1); p.Path(new[] { m + u * t - nn * (wx / 2), m + u * t + nn * (wx / 2) }, dst, true); }
            }
            p.Dim(0, 0, l, 0, -5); p.Dim(l, 0, l, h, -5 - 0.0);
            p.Txt(l / 2, h, $"2 × {n}Ø{dia} L={Num.Cm(Lb)}, StØ{dst}/{Cm(s)}", 0, 3.5, HA.Center, VA.Bottom, 2.0, true);
            double y2 = p.P(0, -over).Y - 14;
            Fig.Head(d, new P2(0, y2), "PRERJA NË ¼ E DRITËS", Fig.Sc(ks));
            var q = new Pen(d, new P2(12, y2 - 6 - h * ks), ks); q.Rect(0, 0, bw, h);
            // dy grupet, secili në mes të trashësisë; prerja e pjerrët e grupit është 1/cosα më e lartë
            int z = 0; double off = Math.Max(l / 4 * Math.Tan(a), 0), fy = 1 / Math.Cos(a), ho = (bi + dia + dst) / 2 * fy; off = Math.Clamp(Math.Max(off, ho + 10), 0, Math.Max(0, h / 2 - ho - c));
            foreach (var yc in new[] { h / 2 - off, h / 2 + off })
            {
                var rc = new P2[] { new(bw / 2 - wy / 2, yc - ho), new(bw / 2 + wy / 2, yc - ho), new(bw / 2 + wy / 2, yc + ho), new(bw / 2 - wy / 2, yc + ho) };
                q.Path(Fig.HoopPath(rc, (dia + dst) / 2.0, hook, z++), dst, true);
                for (int i = 0; i < n / 2; i++) foreach (var sx in new[] { -1, 1 }) q.Dot(bw / 2 + sx * hi / 2, yc + (n / 2 == 1 ? 0 : (-bi / 2 + bi * i / (n / 2 - 1)) * fy), dia);
            }
            q.Dim(0, 0, bw, 0, -5); q.Dim(0, 0, 0, h, 5);
            double xf = Math.Max(12 + bw * ks + 25, 68); Fig.Head(d, new P2(xf, y2), "FORMA E STAFËS", Fig.Sc(ks));
            Fig.Flow(d, new[] { Fig.Shape(2, hp, dst, dia, hook, len, ks, $"{2 * ns} copë · grep {Cm(hook)}") }, new P2(xf, y2 - 7), 90);
            R.Scale = $"{Fig.Sc(k)}, {Fig.Sc(ks)}";
        },
    };

    // ================================================================= kapëset U

    static LibEntry Caps() => new()
    {
        Id = "MU-07", Group = Grp, Name = "Kapëse U në skajin e murit", ShapeCode = "21",
        Where = new[] { "Skaji i lirë i murit pa element skajor (p.sh. muri i bazamentit), maja e murit dhe anët e hapjeve.", "Mbyllin rrjetat e dy faqeve që shufrat të mos mbeten të hapura në skaj." },
        Place = new[] { "Një U për çdo horizontale, me të njëjtin hap dhe Ø.", "Këmbët = gjatësia e mbivendosjes me horizontalet e trupit.", "Brenda U-së vihen 2 shufra vertikale në qoshe." },
        Inputs = new[] { Mm("bw", "Trashësia bw", 250, 150, 800), Dia("dh", "Ø i U-së", 12, 8, 10, 12, 14, 16), Mm("sh", "Hapi", 200, 100, 300, 25), Dia("dv", "Ø vertikal", 12, 8, 10, 12, 14, 16, 18, 20), Cover(25), Conc(), Mm("H", "Lartësia e murit", 3000, 500, 10000) },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double bw = v["bw"], sh = v["sh"], c = v["c"]; int dh = v.Int("dh"), dv = v.Int("dv");
            double leg = r.CapLeg(dh), w = bw - 2 * c - dh, len = Num.Up(2 * leg + w, r.LengthStep), man = Eurocode.Mandrel(dh); int n = (int)Math.Ceiling(v["H"] / sh) + 1;
            R.Head("Këmbët dhe hapi");
            R.Calc("Këmba e U-së = mbivendosja", "l0 = 1.5·(Ø/4)·(fyd/fbd), në 5 cm", $"1.5·({dh}/4)·({F(r.Fyd, "0")}/{F(Eurocode.Fbd(r.Fck, dh))})", $"{Cm(leg)} cm", "EC2 8.7.3");
            R.Calc("Kurrizi jashtë–jashtë", "bw − 2·c", $"{F(bw, "0")} − 2·{F(c, "0")}", $"{Cm(bw - 2 * c)} cm");
            R.Check("Kurrizi e lejon kthesën", "bw − 2c ≥ 4Ø + 2Ø (mandrina)", $"{F(man + 2 * dh, "0")} mm", $"{Cm(bw - 2 * c)} ≥ {Cm(man + 2 * dh)} cm", bw - 2 * c >= man + 2 * dh, "EC2 8.3");
            R.Check("Hapi", "s ≤ 400 mm", "", $"{Cm(sh)} cm", sh <= 400, "EC2 9.6.3(2)");
            R.Bars.Add(new(1, "kapëse U", dh, len, n, "U")); R.Bars.Add(new(2, "vertikale në qoshe", dv, Num.Up(v["H"], 50), 2, "drejt")); R.Per = "1 skaj muri";
            var d = R.Picture; double L = leg + 350, k = Fig.Pick(L, 120, 5, 10, 15, 20), y = 200;
            Fig.Head(d, new P2(0, y), "PRERJA NË PLAN", Fig.Sc(k));
            var p = new Pen(d, new P2(12, y - 14 - bw * k), k);
            p.Fill((0, 0), (L, 0), (L, bw), (0, bw)); p.Edge((L, 0), (0, 0), (0, bw), (L, bw)); p.Break(L, 0, L, bw);
            double a = c + dh / 2.0, o = dh * 1.15;
            p.Bar(dh, (a + leg, a), (a, a), (a, bw - a), (a + leg, bw - a));
            p.Bar(dh, (a + 60, a + o), (L - 20, a + o)); p.Bar(dh, (a + 60, bw - a - o), (L - 20, bw - a - o));
            double yv = a + o + dh / 2.0 + dv / 2.0; for (double x = c + dh + dv / 2.0 + 4; x < L - 20; x += 200) { p.Dot(x, yv, dv); p.Dot(x, bw - yv, dv); }
            p.Dim(a - dh / 2.0, bw, a + leg, bw, 5, $"l0 = {Cm(leg)}"); p.Dim(0, 0, 0, bw, 5);
            p.Lead(L * 0.75, a + o, 5, -11, $"Ø{dh}/{Cm(sh)} horizontale e trupit"); p.Lead(a + leg * 0.35, a, -4, -11, $"(1) UØ{dh}/{Cm(sh)}");
            double y2 = y - 14 - bw * k - 30; Fig.Head(d, new P2(0, y2), "FORMA", Fig.Sc(k));
            Fig.Flow(d, new[] { Fig.Free(1, Pen.Bent(dh, (leg, 0), (0, 0), (0, w), (leg, w)), dh, len, k, $"{n} copë për H = {Cm(v["H"])} cm", (leg, w + dh), "UØ") }, new P2(4, y2 - 8), 150);
            R.Scale = Fig.Sc(k);
        },
    };
}
