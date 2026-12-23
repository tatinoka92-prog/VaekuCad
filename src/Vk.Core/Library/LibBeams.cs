using Vk.Core.Drawing;
using Vk.Core.Rules;
using static Vk.Core.Library.In;

namespace Vk.Core.Library;

using Dwg = Vk.Core.Drawing.Drawing;

/// <summary>Stafat e trarëve (prerja, përdredhja, varëset, mbivendosja) dhe të nyjeve tra–kolonë.</summary>
static class LibBeams
{
    const string Grp = "Stafat e trarëve", Nodes = "Nyjet tra–kolonë";

    static readonly string[] Place =
    {
        "Stafa e parë ≤ 5 cm nga faqja e kolonës (EC8 5.4.3.1.2(6)).",
        "Zona e dendur te mbështetjet: max(lcr; ¼ e dritës); në mes hapi ≤ 0.75d.",
        "Grepat 135° në zonën e shtypur (sipër në mes të hapësirës); qoshja ndërrohet nga stafa në stafë.",
    };

    internal static LibInput[] Geo0(double b, double h, int nb, int nt) => new[]
    {
        Mm("b", "Gjerësia b", b, 200, 1500), Mm("h", "Lartësia h", h, 200, 2000), Mm("ln", "Drita ln (faqe–faqe)", 4600, 1000, 12000), Mm("bc", "Gjerësia e kolonës", 400, 200, 1500),
        N("nb", "Shufra poshtë", nb, 2, 14), N("nt", "Shufra sipër", nt, 2, 14), In.Long(18), St(), Cover(), Conc(), Cls(),
        Kn("V", "VEd (në largësi d)", 160, 5000, 10), S(),
    };

    /// <summary>Stafa që nuk është poligon i mbyllur (U + kapak, U e hapur …): si vizatohet dhe si pritet.</summary>
    sealed record Custom(string Name, Action<Dwg, P2, double> Section, Func<double, List<(Dwg D, string Name, double L)>> Shapes);

    public static IEnumerable<LibEntry> All()
    {
        yield return Beam("TR-01", "Stafë e mbyllur me 2 këmbë", "51", LibUse.Yes, "", new[] { "Çdo tra me gjerësi deri ≈ 35 cm.", "Mban prerjen, ngujon betonin në zonat kritike dhe lejohet edhe për përdredhje." },
            Array.Empty<string>(), Geo0(300, 500, 3, 3), 2);
        yield return Beam("TR-02", "Stafë dyfishe me 4 këmbë", "51", LibUse.Yes, "", new[] { "Trarë të gjerë (mbi ≈ 35 cm) dhe trarë të sheshtë.", "Kur prerja është e madhe: dyfishi i këmbëve me të njëjtin hap." },
            new[] { "Stafa e brendshme rrethon shufrat e mesit; vihet në të njëjtin vend me të jashtmen." }, Geo0(500, 500, 5, 5).Select(i => i.Key == "V" ? i with { Value = 320 } : i.Key is "nb" or "nt" ? i with { Min = 4 } : i).ToArray(), 4);
        yield return Beam("TR-03", "Stafë U me kapak (dy copa)", "", LibUse.Conditional, "Vetëm kur të katër skajet kanë grep 135° me krah 10Ø rreth një shufre qosheje. Pa këtë nuk lejohet në zonat kritike (EC8 5.6.1(2)) dhe as për përdredhje.",
            new[] { "Kur hekuri i sipërm vendoset pas stafave, p.sh. trau me soletë parafabrikat." }, new[] { "U-ja vihet e para, pastaj hekuri i sipërm, në fund kapaku." }, Geo0(300, 500, 3, 3), 2, "kapak");
        yield return Torsion();
        yield return Hangers();
        yield return LapZone();
        yield return Joint();
    }

    public static LibEntry Beam(string id, string name, string code, LibUse use, string note, string[] where, string[] place, LibInput[] inputs, int legs, string custom = "", string group = Grp) => new()
    {
        Id = id, Group = group, Name = name, ShapeCode = code, Use = use, UseNote = note, Where = where, Place = use == LibUse.KnowOnly ? place : place.Concat(Place).ToArray(), Inputs = inputs,
        Make = (v, R) => Run(R, v, RulesOf(v), legs, custom),
    };

    static LibEntry Torsion() => new()
    {
        Id = "TR-04", Group = Grp, Name = "Stafë për përdredhje", ShapeCode = "51",
        Where = new[] { "Trarë skaji me ballkon, trarë që mbajnë shkallë ose konsolë anash, trarë të harkuar." },
        Place = new[] { "Stafa vetëm e mbyllur, pingul me aksin (EC2 9.2.3(1)).", "Hekuri gjatësor i përdredhjes shpërndahet rreth perimetrit: një shufër në çdo qoshe, largësia ≤ 35 cm (EC2 9.2.3(4))." }.Concat(Place).ToArray(),
        Inputs = Geo0(350, 600, 3, 3).Select(i => i.Key == "V" ? i with { Value = 120 } : i).Append(KnM("T", "TEd", 25, 2000)).ToArray(),
        Make = (v, R) => Run(R, v, RulesOf(v), 2, "", v["T"]),
    };

    static List<Hoop> Hoops(double b, double h, double c, int dst, int dia, int nb, int legs)
    {
        double ex = b / 2 - c - dst / 2.0, ey = h / 2 - c - dst / 2.0, ax = b / 2 - c - dst - dia / 2.0, w = (dia + dst) / 2.0;
        var res = new List<Hoop> { new("jashtme", new P2[] { new(-ex, -ey), new(ex, -ey), new(ex, ey), new(-ex, ey) }) };
        if (legs >= 4 && nb >= 4)
        {
            int i = nb >= 6 ? 2 : 1;                                          // këmbët sa më të baraslarguara
            double x = -ax + i * 2 * ax / (nb - 1);
            if (-x > w) res.Add(new("brendshme", new P2[] { new(x - w, -ey), new(-x + w, -ey), new(-x + w, ey), new(x - w, ey) }));
        }
        return res;
    }

    static SectionBars Bars(double b, double h, double c, int dst, int dia, int nb, int nt, List<Hoop> hoops, bool skin)
    {
        double ax = b / 2 - c - dst - dia / 2.0, ay = h / 2 - c - dst - dia / 2.0;
        var pos = new List<P2>();
        for (int i = 0; i < nb; i++) pos.Add(new(-ax + i * 2 * ax / (nb - 1), -ay));
        for (int i = 0; i < nt; i++) pos.Add(new(-ax + i * 2 * ax / (nt - 1), ay));
        if (skin)
        {
            int m = (int)Math.Ceiling(2 * ay / 300 - 1e-9) - 1;
            for (int j = 1; j <= m; j++) foreach (var sg in new[] { -1, 1 }) pos.Add(new(sg * ax, -ay + j * 2 * ay / (m + 1)));
        }
        return new SectionBars(dia, pos, hoops);
    }

    static void Run(LibResult R, LibValues v, Urim r, int legs, string custom, double tEd = 0)
    {
        double b = v["b"], h = v["h"], c = v["c"], ln = v["ln"], bc = v["bc"], vEd = v["V"], sUser = v["s"];
        int dst = r.StirrupDia, dia = v.Int("dia"), nb = v.Int("nb"), nt = v.Int("nt"); bool dch = r.Class == Ductility.DCH;
        double hook = r.StirrupHook(dst), d = h - c - dst - dia / 2.0, z = 0.9 * d, fck = r.Fck, fcd = r.Fcd, fyd = r.Fyd, ast = Urim.Area(dst);
        var hoops = Hoops(b, h, c, dst, dia, nb, legs); legs = 2 * hoops.Count;
        double asw = legs * ast, nu1 = 0.6 * (1 - fck / 250);

        R.Head("Prerja e betonit");
        R.Calc("Lartësia efektive", "d = h − c − Øst − Ø/2", $"{F(h)} − {F(c)} − {dst} − {F(dia / 2.0)}", $"{Cm(d)} cm");
        double asl = nb * Urim.Area(dia), kk = Math.Min(2, 1 + Math.Sqrt(200 / d)), rl = Math.Min(0.02, asl / (b * d));
        double vrdc = Math.Max(0.12 * kk * Math.Pow(100 * rl * fck, 1 / 3.0), 0.035 * Math.Pow(kk, 1.5) * Math.Sqrt(fck)) * b * d / 1000;
        R.Calc("Rezistenca pa stafa", "VRd,c = 0.12·k·(100·ρl·fck)^(1/3)·b·d", $"k = {F(kk)}, ρl = {F(rl * 100)} %", $"{F(vrdc, "0")} kN" + (vEd > vrdc ? " < VEd: stafa me llogaritje" : " ≥ VEd: stafa minimale"), "EC2 6.2.2");

        double ang(double ct) => ct + 1 / ct;
        double vMax(double ct) => b * z * nu1 * fcd / ang(ct) / 1000;
        double u = 2 * (b + h), tef = Math.Max(b * h / u, 2 * (c + dst + dia / 2.0)), ak = Math.Max(1, (b - tef) * (h - tef)), uk = 2 * (b - tef + h - tef);
        double tMax(double ct) => 2 * nu1 * fcd * ak * tef / ang(ct) / 1e6;
        double use(double ct) => vEd / vMax(ct) + (tEd > 0 ? tEd / tMax(ct) : 0);
        double cot = 2.5; while (cot > 1 && use(cot) > 1) cot = Math.Max(1, cot - 0.1);
        double cotC = dch ? 1 : cot;                                          // DCH: 45° në zonën kritike
        R.Head("Diagonalja e shtypur dhe stafat");
        if (tEd > 0)
        {
            R.Calc("Muri ekuivalent i përdredhjes", "tef = max(A/u; 2·(c + Øst + Ø/2)); Ak = (b − tef)·(h − tef)", $"tef = {F(tef, "0")} mm, uk = {F(uk, "0")} mm", $"Ak = {F(ak / 100, "0")} cm²", "EC2 6.3.2");
            R.Check("Prerja + përdredhja në beton", "TEd/TRd,max + VEd/VRd,max ≤ 1", $"{F(tEd)}/{F(tMax(cot), "0")} + {F(vEd, "0")}/{F(vMax(cot), "0")}, cotθ = {F(cot, "0.0")}", F(use(cot)), use(cot) <= 1 + 1e-6, "EC2 6.3.2(4)");
        }
        else R.Check("Rezistenca e diagonales", "VRd,max = b·z·ν1·fcd / (cotθ + tanθ)", $"{F(b)}·{F(z, "0")}·{F(nu1, "0.000")}·{F(fcd)} / {F(ang(cot))}, cotθ = {F(cot, "0.0")}", $"{F(vMax(cot), "0")} ≥ {F(vEd, "0")} kN", vMax(cot) >= vEd - 1e-6, "EC2 6.2.3");
        double lcr = (dch ? 1.5 : 1) * h, dense = Math.Min(ln / 2, Num.Up(Math.Max(lcr, r.BeamDenseFraction * ln), 50));
        double vMid = Math.Max(0, vEd * (ln / 2 - dense) / Math.Max(1, ln / 2 - d)), tMid = tEd * (ln / 2 - dense) / (ln / 2);
        // mm²/mm për të gjitha këmbët (përdredhja rëndon çdo këmbë të jashtme)
        double req(double V, double T, double ct) => V * 1000 / (z * fyd * ct) + (T > 0 ? legs * T * 1e6 / (2 * ak * fyd * ct) : 0);
        double reqA = req(vEd, tEd, cotC), reqM = req(vMid, tMid, cot), rmin = 0.08 * Math.Sqrt(fck) / r.Fyk * b;
        R.Calc("Stafat e nevojshme te mbështetja", tEd > 0 ? "Asw/s = VEd/(z·fywd·cotθ) + n·TEd/(2·Ak·fywd·cotθ)" : "Asw/s = VEd / (z·fywd·cotθ)", $"cotθ = {F(cotC, "0.0")}{(dch ? " (θ = 45°, EC8 5.5.3.1.2(2))" : "")}",
            $"{F(reqA * 10, "0.0")} cm²/m", "EC2 6.2.3(3)");
        R.Calc("Stafat minimale", "Asw/s ≥ 0.08·√fck/fyk·b", $"0.08·√{F(fck)}/500·{F(b)}", $"{F(rmin * 10, "0.0")} cm²/m", "EC2 9.2.2(5)");

        R.Head("Hapat");
        double lim = dch ? Math.Min(Math.Min(h / 4, 24 * dst), Math.Min(175, 6 * dia)) : Math.Min(Math.Min(h / 4, 24 * dst), Math.Min(225, 8 * dia));
        double tor = tEd > 0 ? Math.Min(u / 8, Math.Min(b, h)) : 1e9;
        double need(double q) => asw / Math.Max(q, 1e-9);
        double sA = sUser > 0 ? sUser : Math.Max(50, Num.Down(Math.Min(Math.Min(lim, tor), Math.Min(need(Math.Max(reqA, rmin)), r.BeamStirrupCrit)), r.SpacingStep));
        double sM = Math.Max(50, Num.Down(Math.Min(Math.Min(0.75 * d, tor), Math.Min(need(Math.Max(reqM, rmin)), r.BeamStirrupMid)), r.SpacingStep)); if (sUser == 0) sM = Math.Max(sM, sA);
        R.Calc("Zona e dendur", dch ? "max(1.5·h; ln/4)" : "max(h; ln/4)", $"max({F(lcr, "0")}; {F(ln / 4, "0")})", $"{Cm(dense)} cm", dch ? "EC8 5.5.3.1.3(1)" : "EC8 5.4.3.1.2(1)");
        R.Check("Hapi në zonën kritike", dch ? "s ≤ min(h/4; 24·Øst; 175; 6·Ø)" : "s ≤ min(h/4; 24·Øst; 225; 8·Ø)", dch ? $"min({F(h / 4, "0")}; {24 * dst}; 175; {6 * dia})" : $"min({F(h / 4, "0")}; {24 * dst}; 225; {8 * dia})",
            $"{Cm(sA)} cm ≤ {Cm(lim)}", sA <= lim + 0.5, dch ? "EC8 5.5.3.1.3(6)" : "EC8 5.4.3.1.2(6)");
        if (tEd > 0) R.Check("Hapi për përdredhjen", "s ≤ min(u/8; b; h)", $"min({F(u / 8, "0")}; {F(b)}; {F(h)})", $"{Cm(Math.Max(sA, sM))} cm ≤ {Cm(tor)}", Math.Max(sA, sM) <= tor + 0.5, "EC2 9.2.3(3)");
        R.Check("Hapi në mes", "s ≤ 0.75·d", $"0.75·{F(d, "0")}; VEd në fund të zonës së dendur = {F(vMid, "0")} kN", $"{Cm(sM)} cm ≤ {Cm(0.75 * d)}", sM <= 0.75 * d + 0.5, "EC2 9.2.2(6)");
        double leg = hoops.Count == 1 ? b - 2 * c - dst : Math.Max(hoops[1].Corners.Min(p => p.X) + b / 2 - c, hoops[1].Corners.Max(p => p.X) - hoops[1].Corners.Min(p => p.X));
        R.Check("Largësia e këmbëve në gjerësi", "st ≤ min(0.75·d; 600)", $"min({F(0.75 * d, "0")}; 600)", $"{Cm(leg)} cm", leg <= Math.Min(0.75 * d, 600) + 0.5, "EC2 9.2.2(8)");
        R.Check("Stafat e vendosura te mbështetja", "Asw/s ≥ e nevojshmja", $"{legs}Ø{dst}/{Cm(sA)}", $"{F(asw / sA * 10, "0.0")} ≥ {F(Math.Max(reqA, rmin) * 10, "0.0")} cm²/m", asw / sA >= Math.Max(reqA, rmin) - 1e-6, "EC2 6.2.3");
        R.Check("Stafat e vendosura në mes", "Asw/s ≥ e nevojshmja", $"{legs}Ø{dst}/{Cm(sM)}", $"{F(asw / sM * 10, "0.0")} ≥ {F(Math.Max(reqM, rmin) * 10, "0.0")} cm²/m", asw / sM >= Math.Max(reqM, rmin) - 1e-6, "EC2 6.2.3");
        if (tEd > 0)
        {
            double asT = tEd * 1e6 * uk * cot / (2 * ak * fyd);
            R.Calc("Hekuri gjatësor i përdredhjes", "ΣAsl = TEd·uk·cotθ / (2·Ak·fyd)", $"{F(tEd)}·10^6·{F(uk, "0")}·{F(cot, "0.0")} / (2·{F(ak, "0")}·{F(fyd, "0")})", $"{F(asT / 100, "0.0")} cm² shtesë rreth perimetrit", "EC2 6.3.2(3)");
        }
        if (custom is "hapur" or "mbivendosje") R.Check("Stafë e mbyllur me grepa 135°", "kërkohet në zonat kritike", "", "nuk e plotëson", false, "EC8 5.6.1(2)");

        // ---- vendosja
        var zones = new List<Fig.Zone> { new(0, dense, sA, "zona e dendur"), new(dense, ln - dense, sM, "mesi"), new(ln - dense, ln, sA, "zona e dendur") };
        if (ln - 2 * dense < 100) zones = new() { new(0, ln, sA, "e gjitha e dendur") };
        var half = Fig.Positions(zones.Count == 1 ? zones : zones.Take(2).ToList(), 50, ln / 2 - sM * 0.35);
        var pos = half.Concat(half.Select(x => ln - x)).OrderBy(x => x).ToList();
        if (ln - 2 * half[^1] > (zones.Count == 1 ? sA : sM) + 1) pos = pos.Append(ln / 2).OrderBy(x => x).ToList();

        // ---- hekurat dhe figura
        bool skin = h >= r.BeamSkinMinH || tEd > 0 && h > 420;
        var sb = Bars(b, h, c, dst, dia, nb, nt, hoops, skin);
        double kl = Fig.Pick(ln + 2 * bc + 500, 205, 20, 25, 50, 75, 100), ks = Fig.Pick(Math.Max(h, b * 0.8), 82, 10, 15, 20, 25, 50);
        var cu = custom.Length > 0 ? MakeCustom(custom, b, h, c, dst, dia, hook, r) : null;
        var shapes = new List<Dwg>(); int nr = 1;
        if (cu is null)
            foreach (var g in hoops)
            {
                double len = Num.Up(g.Perimeter + 2 * hook, r.LengthStep);
                shapes.Add(Fig.Shape(nr, g, dst, dia, hook, len, ks, $"{pos.Count} copë · grep {Cm(hook)}"));
                R.Bars.Add(new(nr++, "stafë " + g.Kind, dst, len, pos.Count, "stafë"));
            }
        else foreach (var (D, name, L) in cu.Shapes(ks)) { shapes.Add(D); R.Bars.Add(new(nr++, name, dst, L, pos.Count, "stafë")); }
        R.Per = "1 hapësirë (vetëm stafat)";
        var p = R.Picture;
        var lg = Fig.Long(h, ln, bc, zones, pos, dst, dia, dia, c, kl);
        double top = 232;
        Fig.Head(p, new P2(0, top), "VENDOSJA NË GJATËSI", Fig.Sc(kl));
        p.Add(lg, new P2(0, top - 6 - lg.Extents.H));
        double y = top - 6 - lg.Extents.H - 14;
        Fig.Head(p, new P2(0, y), "PRERJA", Fig.Sc(ks));
        var at = new P2(12 + b / 2 * ks, y - 8 - h / 2 * ks);
        Fig.Section(p, Section.Rect(b, h), cu is null ? sb : sb with { Hoops = Array.Empty<Hoop>() }, dst, hook, at, ks);
        cu?.Section(p, at, ks);
        if (cu is not null) foreach (var q in sb.Pos) p.Add(new Circle(at + q * ks, dia / 2.0 * ks, Layers.BarDot, true));
        double xr = 12 + b * ks + 4;
        p.T(new P2(xr, at.Y + h / 2 * ks - 1), 2.0, $"{nt}Ø{dia}", Layers.Text, HA.Left, VA.Top, 0, true);
        if (skin) p.T(new P2(xr, at.Y), 2.0, "hekur anësor", Layers.Text, HA.Left, VA.Middle);
        p.T(new P2(xr, at.Y - h / 2 * ks + 1), 2.0, $"{nb}Ø{dia}", Layers.Text, HA.Left, VA.Bottom, 0, true);
        double xf = xr + 26;
        Fig.Head(p, new P2(xf, y), shapes.Count == 1 ? "FORMA E STAFËS" : "FORMAT E STAFAVE", Fig.Sc(ks));
        Fig.Flow(p, shapes, new P2(xf, y - 6), 205 - xf);
        R.Scale = $"{Fig.Sc(ks)}, {Fig.Sc(kl)}";
    }

    static Custom MakeCustom(string kind, double b, double h, double c, int dst, int dia, double hook, Urim r)
    {
        double ex = b / 2 - c - dst / 2.0, ey = h / 2 - c - dst / 2.0, w = (dia + dst) / 2.0;
        // qendrat e shufrave të qosheve sipër
        P2 tl = new(-ex + w, ey - w), tr = new(ex - w, ey - w);
        List<P2> Round(params P2[] p) => Fig.Fillet(p, w);
        // grepi 135° rreth një shufre: nga vija që vjen me drejtimin u, kthimi majtas (+) ose djathtas (−)
        List<P2> Hook(P2 bar, P2 u, int turn) => Fig.HookAt(bar, u, turn, w, hook);
        switch (kind)
        {
            case "kapak":
            {
                var U = Hook(tl, new P2(0, 1), -1).AsEnumerable().Reverse().Concat(Round(new P2(-ex, ey - w), new P2(-ex, -ey), new P2(ex, -ey), new P2(ex, ey - w))).Concat(Hook(tr, new P2(0, 1), 1)).ToList();
                // kapaku pak më lart (në vepër mbi grepat e U-së)
                var up = new P2(0, dst);
                var K = Hook(tl + up, new P2(-1, 0), 1).AsEnumerable().Reverse().Concat(Hook(tr + up, new P2(1, 0), -1)).ToList();
                double lu = Num.Up(2 * (2 * ey - w) + 2 * ex + 2 * hook, r.LengthStep), lk = Num.Up(2 * ex + 2 * hook, r.LengthStep);
                return new("U + kapak", (d, at, k) => { Fig.Bar(d, U, at, k, dst); Fig.Bar(d, K, at, k, dst); },
                    k => new() { (Fig.Free(1, U, dst, lu, k, "U me grepa 135°", (2 * ex + dst, 2 * ey + dst)), "U me grepa", lu), (Fig.Free(2, K, dst, lk, k, "kapaku me grepa 135°", (2 * ex + dst, 0)), "kapak", lk) });
            }
            case "hapur":
            {
                double leg = Math.Max(10 * dst, 70);
                var U = Round(new P2(-ex + leg, ey), new P2(-ex, ey), new P2(-ex, -ey), new P2(ex, -ey), new P2(ex, ey), new P2(ex - leg, ey));
                double l = Num.Up(4 * ey + 2 * ex + 2 * leg, r.LengthStep);
                return new("U e hapur", (d, at, k) => Fig.Bar(d, U, at, k, dst), k => new() { (Fig.Free(1, U, dst, l, k, "kthesa 90° me krah 10Ø", (2 * ex + dst, 2 * ey + dst)), "U e hapur", l) });
            }
            default:
            {
                double lap = Math.Min(2 * ey - 2 * w, Num.Up(Eurocode.Lap(dst, r.Fck, r.Fyk, 1.5), 10));
                var A = Round(new P2(ex, ey - w - lap), new P2(ex, ey), new P2(-ex, ey), new P2(-ex, -ey), new P2(ex - dst * 1.3, -ey), new P2(ex - dst * 1.3, ey - w));
                double l = Num.Up(4 * ex + 4 * ey + lap, r.LengthStep);
                return new("me mbivendosje", (d, at, k) => Fig.Bar(d, A, at, k, dst), k => new() { (Fig.Free(1, A, dst, l, k, $"mbivendosje {Cm(lap)} në krah", (2 * ex + dst, 2 * ey + dst)), "stafë me mbivendosje", l) });
            }
        }
    }

    // ================================================================= varëset

    static LibEntry Hangers() => new()
    {
        Id = "TR-05", Group = Grp, Name = "Stafa varëse te trau sekondar", ShapeCode = "51",
        Where = new[] { "Te kryqëzimi ku trau sekondar mbështetet anash trarit kryesor (jo mbi kolonë).", "E ngrenë reaksionin nga fundi i trarit kryesor deri sipër." },
        Place = new[]
        {
            "Shtesë mbi stafat e prerjes së trarit kryesor, gjysma në secilën anë të trarit sekondar, me hap 5 cm (EC2 9.2.5, Fig. 9.7).",
            "Hekuri poshtë i trarit sekondar kalon mbi hekurin poshtë të kryesorit.", "Stafa të mbyllura me grepa 135°, si stafat e tjera.",
        },
        Inputs = new[]
        {
            Mm("b", "Trau kryesor b", 300, 200, 1200), Mm("h", "Trau kryesor h", 600, 250, 2000), Mm("b2", "Trau sekondar b", 250, 150, 800), Mm("h2", "Trau sekondar h", 450, 200, 2000),
            Kn("F", "Reaksioni i sekondarit VEd", 140, 3000), In.Long(18), St(), Cover(), Conc(),
        },
        Make = (v, R) =>
        {
            var r = RulesOf(v);
            double b = v["b"], h = v["h"], b2 = v["b2"], h2 = Math.Min(v["h2"], h), f = v["F"], c = v["c"]; int dst = r.StirrupDia, dia = v.Int("dia");
            double hook = r.StirrupHook(dst), ast = 2 * Urim.Area(dst), need = f * 1000 / r.Fyd;
            R.Head("Sasia");
            R.Calc("Hekuri varës", "As,var = VEd / fywd", $"{F(f)}·10³ / {F(r.Fyd, "0")}", $"{F(need / 100, "0.0")} cm²", "EC2 9.2.5(1)");
            int n = Math.Max(2, (int)Math.Ceiling(need / ast - 1e-9)), side = Math.Max(r.BeamHangersPerSide, (n + 1) / 2);
            R.Calc("Numri i stafave", "n = As,var / (2·π·Øst²/4)", $"{F(need, "0")} / {F(ast, "0")} = {F(need / ast)}", $"{side} + {side} StØ{dst}");
            R.Check("Kapaciteti", "n·2·Ast·fywd ≥ VEd", $"{2 * side}·{F(ast, "0")}·{F(r.Fyd, "0")}", $"{F(2 * side * ast * r.Fyd / 1000, "0")} ≥ {F(f)} kN", 2 * side * ast * r.Fyd / 1000 >= f - 1e-6, "EC2 9.2.5(1)");
            double reach = 50 + (side - 1) * 50;
            R.Check("Shtrirja në secilën anë", "≤ h/2 e trarit kryesor (praktikë)", $"5 + {side - 1}·5", $"{Cm(reach)} ≤ {Cm(h / 2)} cm", reach <= h / 2 + 0.5, "EC2 Fig. 9.7");
            R.Note("Pa zbritje kur trau sekondar është i lartë: në anën e sigurt. Kur del jashtë zonës, rrit Ø e stafës.");
            var hoops = Hoops(b, h, c, dst, dia, 3, 2); var sb = Bars(b, h, c, dst, dia, 3, 3, hoops, h >= r.BeamSkinMinH);
            double len = Num.Up(hoops[0].Perimeter + 2 * hook, r.LengthStep);
            R.Bars.Add(new(1, "stafë varëse", dst, len, 2 * side, "stafë")); R.Per = "1 kryqëzim";
            // figura: pamja e trarit kryesor me prerjen e sekondarit
            var p = R.Picture; double span = b2 + 2 * Math.Max(900, h * 1.2), k = Fig.Pick(span, 150, 10, 15, 20, 25, 50), ks = Fig.Pick(h, 75, 10, 15, 20, 25, 50), top = 232, xl = -span / 2, xr = span / 2;
            Fig.Head(p, new P2(0, top), "PAMJA E TRARIT KRYESOR", Fig.Sc(k));
            var o = new P2(12 - xl * k, top - 18 - h * k); P2 P(double x, double y) => o + new P2(x, y) * k;
            p.Add(new Hatch(new[] { P(xl, 0), P(xr, 0), P(xr, h), P(xl, h) }, Layers.ConcreteFill));
            p.L(P(xl, 0), P(xr, 0), Layers.Concrete); p.L(P(xl, h), P(xr, h), Layers.Concrete);
            for (double x = b2 / 2 + 50 + side * 50 + 50; x < xr - 20; x += 150) foreach (var sg in new[] { -1, 1 }) p.Add(new PLine(new[] { P(sg * x, c), P(sg * x, h - c) }, false, Layers.Stirrup, 0.3));
            for (int i = 0; i < side; i++) foreach (var sg in new[] { -1, 1 }) { double x = sg * (b2 / 2 + 50 + i * 50); p.Add(new PLine(new[] { P(x, c), P(x, h - c) }, false, Layers.Bar, Math.Max(0.6, dst * k))); }
            foreach (var y in new[] { c + dst + dia / 2.0, h - c - dst - dia / 2.0 }) p.Add(new PLine(new[] { P(xl, y), P(xr, y) }, false, Layers.Bar, Math.Max(0.4, dia * k)));
            p.Rect(P(-b2 / 2, h - h2), P(b2 / 2, h), Layers.Concrete); p.T(P(0, h - h2 / 2), 2.0, "sekondari", Layers.Text, HA.Center, VA.Middle);
            p.Add(new Dim(P(-b2 / 2, 0), P(b2 / 2, 0), -5, 1 / k, Layers.Dim));
            foreach (var sg in new[] { -1, 1 })
            {
                double a = sg < 0 ? -b2 / 2 - reach : b2 / 2, e = sg < 0 ? -b2 / 2 : b2 / 2 + reach;
                p.Add(new Dim(P(a, 0), P(e, 0), -5, 1 / k, Layers.Dim));
                p.T(P((a + e) / 2, h) + new P2(sg * 6, 4), 2.0, $"{side} StØ{dst}/5", Layers.Text, HA.Center, VA.Bottom, 0, true);
            }
            p.Add(new Dim(P(xl, 0), P(xl, h), 5, 1 / k, Layers.Dim)); p.Add(new Dim(P(xr, h - h2), P(xr, h), -5, 1 / k, Layers.Dim));
            double y2 = o.Y - 24;
            Fig.Head(p, new P2(0, y2), "PRERJA E TRARIT KRYESOR", Fig.Sc(ks));
            Fig.Section(p, Section.Rect(b, h), sb, dst, hook, new P2(12 + b / 2 * ks, y2 - 8 - h / 2 * ks), ks);
            Fig.Head(p, new P2(80, y2), "FORMA E STAFËS", Fig.Sc(ks));
            Fig.Flow(p, new[] { Fig.Shape(1, hoops[0], dst, dia, hook, len, ks, $"{2 * side} copë shtesë") }, new P2(80, y2 - 6), 100);
            R.Scale = $"{Fig.Sc(k)}, {Fig.Sc(ks)}";
        },
    };

    // ================================================================= mbivendosja në tra

    static LibEntry LapZone() => new()
    {
        Id = "TR-06", Group = Grp, Name = "Stafat te mbivendosja e shufrave", ShapeCode = "51",
        Where = new[] { "Përgjatë mbivendosjes së hekurit kryesor në trarë (poshtë te mbështetja, sipër në mes)." },
        Place = new[] { "Stafat dendësohen në gjithë gjatësinë l0; së paku një stafë në çdo skaj të mbivendosjes.", "Copat krah për krah; largësia e lirë ndërmjet tyre ≤ 4Ø ose 5 cm (EC2 8.7.2(3)).", "Sipër merret ngjitja e dobët (η1 = 0.7) kur h > 25 cm." },
        Inputs = new[]
        {
            Mm("b", "Gjerësia b", 300, 200, 1500), Mm("h", "Lartësia h", 500, 200, 2000), N("n", "Shufra që mbivendosen", 3, 2, 12), In.Long(20), St(), Cover(), Conc(), Cls(),
            Pick("poz", "Vendi", 0, ("poshtë (ngjitje e mirë)", 0), ("sipër (ngjitje e dobët)", 1)),
        },
        Make = (v, R) =>
        {
            var r = RulesOf(v); double b = v["b"], h = v["h"], c = v["c"]; int dst = r.StirrupDia, dia = v.Int("dia"), n = v.Int("n"); bool topB = v["poz"] > 0.5;
            double l0 = r.BeamLap(dia, topB, h), fbd = Eurocode.Fbd(r.Fck, dia, !(topB && h > 250)), hook = r.StirrupHook(dst);
            R.Head("Gjatësia e mbivendosjes");
            R.Calc("Ngjitja", "fbd = 2.25·η1·η2·fctd", $"2.25·{(topB && h > 250 ? "0.7" : "1.0")}·1.0·{F(Eurocode.Fctk005(r.Fck) / 1.5)}", $"{F(fbd)} MPa", "EC2 8.4.2");
            R.Calc("Mbivendosja", "l0 = α6·(Ø/4)·(fyd/fbd), α6 = 1.5", $"1.5·({dia}/4)·({F(r.Fyd, "0")}/{F(fbd)})", $"{Cm(l0)} cm = {F(l0 / dia, "0")}Ø", "EC2 8.7.3");
            R.Head("Stafat");
            double s = Math.Max(50, Num.Down(Math.Min(Math.Min(b, h) / 4, 100), r.SpacingStep)); int ns = (int)Math.Ceiling(l0 / s) + 1;
            R.Check("Hapi përgjatë l0", "s ≤ min(h/4; 100), h = përmasa më e vogël", $"min({F(Math.Min(b, h) / 4, "0")}; 100)", $"{Cm(s)} cm", s <= Math.Min(Math.Min(b, h) / 4, 100) + 0.5, "EC8 5.6.3(3)");
            double sum = ns * Urim.Area(dst), one = Urim.Area(dia);
            R.Check("Hekuri tërthor në mbivendosje", "ΣAst ≥ As e një shufre", $"{ns}·{F(Urim.Area(dst), "0")}", $"{F(sum / 100, "0.0")} ≥ {F(one / 100, "0.0")} cm²", sum >= one || dia < 20, "EC2 8.7.4.1(3)");
            var hoops = Hoops(b, h, c, dst, dia, n, 2); var sb = Bars(b, h, c, dst, dia, n, 2, hoops, false);
            double len = Num.Up(hoops[0].Perimeter + 2 * hook, r.LengthStep); R.Bars.Add(new(1, "stafë", dst, len, ns, "stafë")); R.Per = "1 mbivendosje";
            var p = R.Picture; double span = l0 + 1200, k = Fig.Pick(span, 195, 10, 15, 20, 25, 50), ks = Fig.Pick(h, 80, 10, 15, 20, 25, 50), top = 232;
            Fig.Head(p, new P2(0, top), "MBIVENDOSJA", Fig.Sc(k));
            var o = new P2(8, top - 14 - h * k); P2 P(double x, double y) => o + new P2(x, y) * k;
            p.Add(new Hatch(new[] { P(0, 0), P(span, 0), P(span, h), P(0, h) }, Layers.ConcreteFill)); p.L(P(0, 0), P(span, 0), Layers.Concrete); p.L(P(0, h), P(span, h), Layers.Concrete);
            double y1 = topB ? h - c - dst - dia / 2.0 : c + dst + dia / 2.0, dy = topB ? -dia * 1.15 : dia * 1.15, yo = topB ? c + dst + dia / 2.0 : h - c - dst - dia / 2.0;
            for (int i = 0; i < ns; i++) { double x = 600 + i * l0 / (ns - 1); p.Add(new PLine(new[] { P(x, c), P(x, h - c) }, false, Layers.Stirrup, Math.Max(0.3, dst * k))); }
            foreach (var x in new[] { 200.0, 400, span - 400, span - 200 }) p.Add(new PLine(new[] { P(x, c), P(x, h - c) }, false, Layers.Stirrup, Math.Max(0.3, dst * k)));
            p.Add(new PLine(new[] { P(0, y1), P(600 + l0, y1) }, false, Layers.Bar, Math.Max(0.5, dia * k))); p.Add(new PLine(new[] { P(600, y1 + dy), P(span, y1 + dy) }, false, Layers.Bar, Math.Max(0.5, dia * k)));
            p.Add(new PLine(new[] { P(0, yo), P(span, yo) }, false, Layers.Bar, 0.4));
            p.Add(new Dim(P(600, 0), P(600 + l0, 0), -6, 1 / k, Layers.Dim)); p.T(P(600 + l0 / 2, h) + new P2(0, 2), 2.1, $"{ns} StØ{dst}/{Cm(s)}", Layers.Text, HA.Center, VA.Bottom, 0, true);
            double y2 = o.Y - 24;
            Fig.Head(p, new P2(0, y2), "PRERJA", Fig.Sc(ks)); Fig.Section(p, Section.Rect(b, h), sb, dst, hook, new P2(12 + b / 2 * ks, y2 - 8 - h / 2 * ks), ks);
            Fig.Head(p, new P2(80, y2), "FORMA E STAFËS", Fig.Sc(ks)); Fig.Flow(p, new[] { Fig.Shape(1, hoops[0], dst, dia, hook, len, ks, $"{ns} copë") }, new P2(80, y2 - 6), 100);
            R.Scale = $"{Fig.Sc(k)}, {Fig.Sc(ks)}";
        },
    };

    // ================================================================= nyja

    static LibEntry Joint() => new()
    {
        Id = "NY-01", Group = Nodes, Name = "Stafat horizontale të nyjes", ShapeCode = "51",
        Where = new[] { "Në çdo nyje tra–kolonë, në gjithë lartësinë e trarit.", "Pa to nyja çahet diagonalisht në tërmet dhe hekuri i trarit rrëshqet." },
        Place = new[]
        {
            "Stafat e kolonës vazhdojnë nëpër nyje me hapin e zonës kritike; vihen para se të mbyllet kallëpi i trarëve.",
            "Kur trarët hyjnë nga të katër anët dhe secili është ≥ ¾ e kolonës, hapi dyfishohet, por ≤ 15 cm (EC8 5.4.3.3(2)).",
            "Së paku një shufër e ndërmjetme e kolonës në çdo faqe të nyjes.", "Te nyja e jashtme hekuri i trarit kthehet 90° brenda stafave, në faqen e largët.",
        },
        Inputs = new[]
        {
            Mm("b", "Kolona b", 400, 200, 1500), Mm("h", "Kolona h (paralel me traun)", 500, 200, 1500), Mm("bw", "Trau b", 300, 200, 1200), Mm("hb", "Trau h", 500, 250, 1500),
            N("n1", "Shufra të trarit sipër", 4, 2, 12), N("n2", "Shufra të trarit poshtë", 3, 2, 12), Dia("db", "Ø e trarit", 18, 14, 16, 18, 20, 22, 25), In.Long(20, "Ø e kolonës"), St(), Cover(), Conc(), Cls(),
            Kn("N", "NEd i kolonës sipër", 1200, 30000, 100), Pick("lloj", "Nyja", 0, ("e brendshme", 0), ("e jashtme", 1)), Pick("kater", "Trarë nga të katër anët", 0, ("jo", 0), ("po, ≥ ¾ e kolonës", 1)), S(),
        },
        Make = JointCalc,
    };

    static void JointCalc(LibValues v, LibResult R)
    {
        var r = RulesOf(v); double b = v["b"], h = v["h"], bw = v["bw"], hb = v["hb"], c = v["c"]; int dst = r.StirrupDia, dia = v.Int("dia"), db = v.Int("db"), n1 = v.Int("n1"), n2 = v.Int("n2");
        bool dch = r.Class == Ductility.DCH, inner = v["lloj"] < 0.5, four = v["kater"] > 0.5 && inner;
        var sec = Section.Rect(b, h); int F0(double x) => Math.Max(3, (int)Math.Ceiling((x - 2 * c - 2 * dst - dia) / r.MaxRestrained - 1e-9) + 1);
        var sb = SectionDesign.FromGrid(sec, new ColumnBars(dia, F0(b), F0(h)), c, r);
        double b0 = Math.Min(b, h) - 2 * c - dst, lim = Eurocode.CritSpacing(b0, dia, r.Class, dst), s0 = Math.Max(50, Num.Down(Math.Min(lim, dch ? 125 : r.StirrupCritMax), r.SpacingStep));
        double limJ = four ? Math.Min(2 * lim, 150) : lim, nu = v["N"] * 1000 / (b * h * r.Fcd), as1 = n1 * Urim.Area(db), as2 = n2 * Urim.Area(db), as12 = inner ? as1 + as2 : as1;
        double hjc = h - 2 * (c + dst) - dia; int legs = (int)Math.Round(ColumnDesign.Legs(sb.Hoops, new P2(0, 1)));
        double sJ = four ? Math.Max(s0, Math.Min(Num.Down(limJ, r.SpacingStep), 2 * s0)) : s0;
        double ash = dch ? Capacity.AshNeed(as1 + as2, as2, inner, nu, r) : 0;
        if (v["s"] > 0) sJ = v["s"];
        // stafat e kolonës mbarojnë 5 cm jashtë trarit; ndërmjet tyre n stafa të baraslarguara me hap ≤ s
        double yb = c + dst + db / 2.0, yt = hb - yb;
        List<double> Levels(double q) { int m = Math.Max(1, (int)Math.Ceiling((hb + 100) / q - 1e-9) - 1); return Enumerable.Range(1, m).Select(i => -50 + i * (hb + 100) / (m + 1)).ToList(); }
        int Inside(double q) => Levels(q).Count(y => y > yb - 1 && y < yt + 1);
        if (v["s"] == 0 && dch) while (sJ > 50.1 && Inside(sJ) * legs * Urim.Area(dst) < ash) sJ -= r.SpacingStep;
        R.Head("Hapi i stafave në nyje");
        R.Calc("Zona kritike e kolonës", dch ? "s ≤ min(b0/3; 125; 6·Ø)" : "s ≤ min(b0/2; 175; 8·Ø)", dch ? $"min({F(b0 / 3, "0")}; 125; {6 * dia})" : $"min({F(b0 / 2, "0")}; 175; {8 * dia})", $"{Cm(lim)} cm", dch ? "EC8 5.5.3.2.2(12)" : "EC8 5.4.3.2.2(11)");
        R.Check("Hapi në nyje", four ? "s ≤ min(2·s,kritik; 150)" : "s ≤ s,kritik", four ? "trarë nga të katër anët" : "", $"{Cm(sJ)} cm ≤ {Cm(limJ)}", sJ <= limJ + 0.5, dch ? "EC8 5.5.3.3" : "EC8 5.4.3.3");
        var lev = Levels(sJ); int nl = lev.Count, ni = Inside(sJ);
        R.Calc("Stafat në lartësinë e trarit", "n = (hb + 100)/s − 1", $"{F(hb + 100, "0")}/{F(sJ, "0")} − 1", $"{nl} nivele × {legs} këmbë Ø{dst}");
        R.Head("Hekuri i trarit nëpër nyje");
        double ratio = Math.Min(1, as2 / as1), mx = Eurocode.JointBarMax(h, r.Fck, r.Fyk, dch, inner, inner ? ratio * 0.5 : 0, nu);
        R.Check("Ø maksimal i trarit", inner ? "Ø ≤ hc·7.5·fctm/(γRd·fyd)·(1 + 0.8νd)/(1 + 0.75·kD·ρ'/ρmax)" : "Ø ≤ hc·7.5·fctm/(γRd·fyd)·(1 + 0.8νd)", $"νd = {F(nu)}{(inner ? $", ρ'/ρmax = {F(ratio * 0.5)} (e supozuar)" : "")}", $"Ø{db} ≤ {F(mx, "0.0")} mm", db <= mx + 1e-6, "EC8 5.6.2.2(2)");
        if (dch)
        {
            R.Head("Prerja e nyjes (DCH)");
            var (vj, vrd) = Capacity.JointShear(as12, inner, nu, b, h, bw, hjc, r);
            R.Check("Diagonalja e shtypur", "Vjhd = γRd·As·fyd ≤ η·fcd·√(1 − νd/η)·bj·hjc", $"γRd = {F(Capacity.GammaRdJoint)}, As = {F(as12 / 100, "0.0")} cm²", $"{F(vj, "0")} ≤ {F(vrd, "0")} kN", vj <= vrd, "EC8 5.5.3.3(2)");
            R.Check("Stafat e nyjes", inner ? "Ash·fywd ≥ γRd·(As1 + As2)·fyd·(1 − 0.8νd)" : "Ash·fywd ≥ γRd·As2·fyd·(1 − 0.8νd)", $"{ni} nivele ndërmjet hekurit · {legs}·{F(Urim.Area(dst), "0")}", $"{F(ni * legs * Urim.Area(dst) / 100, "0.0")} ≥ {F(ash / 100, "0.0")} cm²", ni * legs * Urim.Area(dst) >= ash - 1e-6, "EC8 5.5.3.3(4)");
        }
        else R.Note("Te DCM nyja nuk llogaritet në prerje: mjaftojnë stafat e zonës kritike dhe shufrat e ndërmjetme (EC8 5.4.3.3).");
        // figura
        double hook = r.StirrupHook(dst), stub = 700; var p = R.Picture; double total = h + 2 * 800, k = Fig.Pick(Math.Max(total, hb + 2 * stub), 115, 10, 15, 20, 25), ks = Fig.Pick(Math.Max(b, h), 70, 10, 15, 20, 25), top = 232;
        Fig.Head(p, new P2(0, top), "NYJA", Fig.Sc(k));
        var o = new P2(14 + 800 * k, top - 12 - (hb + stub) * k); P2 P(double x, double y) => o + new P2(x, y) * k;      // (0,0) = faqja majtas e kolonës, fundi i trarit
        double xL = inner ? -800 : 0;
        p.Add(new Hatch(new[] { P(xL, 0), P(h + 800, 0), P(h + 800, hb), P(xL, hb) }, Layers.ConcreteFill)); p.Add(new Hatch(new[] { P(0, -stub), P(h, -stub), P(h, hb + stub), P(0, hb + stub) }, Layers.ConcreteFill));
        foreach (var x in new[] { 0.0, h }) { bool open = x > 0 || inner; p.L(P(x, -stub), P(x, open ? 0 : hb + stub), Layers.Concrete); if (open) p.L(P(x, hb), P(x, hb + stub), Layers.Concrete); }
        foreach (var y in new[] { 0.0, hb }) { if (inner) p.L(P(-800, y), P(0, y), Layers.Concrete); p.L(P(h, y), P(h + 800, y), Layers.Concrete); }
        for (double y = -50; y > -stub + 20; y -= s0) p.Add(new PLine(new[] { P(c, y), P(h - c, y) }, false, Layers.Stirrup, Math.Max(0.3, dst * k)));
        for (double y = hb + 50; y < hb + stub - 20; y += s0) p.Add(new PLine(new[] { P(c, y), P(h - c, y) }, false, Layers.Stirrup, Math.Max(0.3, dst * k)));
        foreach (var y in lev) { p.Add(new PLine(new[] { P(c, y), P(h - c, y) }, false, Layers.Bar, Math.Max(0.6, dst * k))); }
        foreach (var x in sb.Pos.Select(q => q.Y).Distinct()) p.Add(new PLine(new[] { P(h / 2 + x, -stub), P(h / 2 + x, hb + stub) }, false, Layers.Bar, Math.Max(0.4, dia * k)));
        double xe = c + dst + dia + db / 2.0 + 5;
        foreach (var (y, dir) in new[] { (yb, 1), (yt, -1) })
            p.Add(new PLine((inner ? new List<P2> { P(-800, y), P(h + 800, y) } : Fig.Fillet(new[] { new P2(xe, y + dir * Math.Min(15 * db, yt - yb - 60)), new P2(xe, y), new P2(h + 800, y) }, 4 * db).Select(q => P(q.X, q.Y)).ToList()), false, Layers.Bar, Math.Max(0.5, db * k)));
        for (double x = 50; x < 780; x += 100) { p.Add(new PLine(new[] { P(h + x, c), P(h + x, hb - c) }, false, Layers.Stirrup, 0.3)); if (inner) p.Add(new PLine(new[] { P(-x, c), P(-x, hb - c) }, false, Layers.Stirrup, 0.3)); }
        p.Add(new Dim(P(h + 800, 0), P(h + 800, hb), -5, 1 / k, Layers.Dim)); p.Add(new Dim(P(0, -stub), P(h, -stub), -5, 1 / k, Layers.Dim));
        p.L(P(h - c, hb * 0.55), P(h + 800, hb * 0.55) + new P2(8, 14), Layers.Thin); p.T(P(h + 800, hb * 0.55) + new P2(9, 14), 2.1, $"{nl} × StØ{dst}/{Cm(sJ)} në nyje", Layers.Text, HA.Left, VA.Middle, 0, true);
        double y2 = P(0, -stub).Y - 18;
        Fig.Head(p, new P2(0, y2), "PRERJA E KOLONËS NË NYJE", Fig.Sc(ks)); Fig.Section(p, sec, sb, dst, hook, new P2(12 + b / 2 * ks, y2 - 8 - h / 2 * ks), ks);
        var shapes = new List<Dwg>(); int nr = 1;
        foreach (var g in sb.Hoops.GroupBy(x => (x.Kind, Math.Round(x.Perimeter))))
        {
            double len = Num.Up(g.First().Perimeter + 2 * hook, r.LengthStep); R.Bars.Add(new(nr, "stafë " + g.First().Kind, dst, len, g.Count() * nl, "stafë"));
            shapes.Add(Fig.Shape(nr++, g.First(), dst, dia, hook, len, ks * 0.7, $"{g.Count()} për nivel"));
        }
        R.Per = "1 nyje"; double xs = Math.Max(12 + b * ks + 18, 66); Fig.Head(p, new P2(xs, y2), "FORMAT E STAFAVE"); Fig.Flow(p, shapes, new P2(xs, y2 - 6), 205 - xs);
        R.Scale = $"{Fig.Sc(k)}, {Fig.Sc(ks)}";
    }
}
