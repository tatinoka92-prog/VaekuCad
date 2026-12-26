using Vk.Core.Drawing;

namespace Vk.Core.Details;

/// <summary>Detajet e themeleve dhe të pilotave.</summary>
public static partial class DetailCatalog
{
    const double Cf = 50;
    /// <summary>Shtresat nën themel nga lart poshtë: mbrojtja, hidroizolimi, betoni i varfër, çakëlli.</summary>
    static void Under(DetailPen p, double x0, double x1, bool skin = true, double gravel = 150)
    {
        double y = 0; if (skin) { p.Lean(x0, -50, x1, 0); p.Skin((x0, -50), (x1, -50)); y = -50; }
        p.Lean(x0, y - 100, x1, y); if (gravel > 0) p.GravelBox(x0, y - 100 - gravel, x1, y - 100);
    }
    static void RaftNets(DetailPen p, DetailValues v, double x0, double x1, double y0 = 0) { double T = v["rh"], d = v["rd"], s = v["rs"]; p.Bar(d, (x0, y0 + Cf + d / 2), (x1, y0 + Cf + d / 2)); p.Bar(d, (x0, y0 + T - Cf - d / 2), (x1, y0 + T - Cf - d / 2)); p.Every(d, s, x0 + 70, x1 - 40, y0 + Cf + d * 1.5 + 1); p.Every(d, s, x0 + 70, x1 - 40, y0 + T - Cf - d * 1.5 - 1); }

    static IEnumerable<DetailEntry> FoundDetails()
    {
        yield return new()
        {
            Id = "F-01", Cat = Found, Name = "Skaji i pllakës së themelit", Words = "radier buzë U mbyllje", Inputs = Raft,
            About = "Rrjetat kthehen në skaj dhe mbivendosen me U anësore; përgjatë buzës shufra Ø12/20. Pllaka del 50 cm nga muri ose kolona e fundit (praktikë).",
            Draw = (p, v) =>
            {
                double T = v["rh"], d = v["rd"], L = Math.Max(1500, T * 1.6), leg = Math.Min(T - 2 * Cf - 40, Math.Max(300, v.Leg(d))); Under(p, -100, L); p.CutBox(0, 0, L, T); p.Edge((L, 0), (0, 0), (0, T), (L, T)); p.Break(L, -300, L, T); double a = Cf + d / 2 + 16;
                p.Bar(d, (L, Cf + d / 2), (a, Cf + d / 2), (a, Cf + d / 2 + leg)); p.Bar(d, (L, T - Cf - d / 2), (a + d + 4, T - Cf - d / 2), (a + d + 4, T - Cf - d / 2 - leg)); p.Every(d, v["rs"], a + 90, L - 40, Cf + d * 1.5 + 1); p.Every(d, v["rs"], a + 90, L - 40, T - Cf - d * 1.5 - 1);
                double u = Num.Up(Math.Max(600, 50 * 12), 50); p.Bar(12, (Cf + u, Cf + 2 * d + 14), (Cf + 6, Cf + 2 * d + 14), (Cf + 6, T - Cf - 2 * d - 14), (Cf + u, T - Cf - 2 * d - 14)); int n = Math.Max(1, (int)Math.Ceiling((T - 2 * Cf - 4 * d - 100) / 200)); p.Dots(12, n, Cf + 22, Cf + 2 * d + 110, Cf + 22, T - Cf - 2 * d - 110);
                p.Note(L * 0.75, T - Cf - d / 2, $"rrjeta e sipërme {Mesh(v, 'r')}, kthesë {F(leg)} cm", Side.Right); p.Note(L * 0.75, Cf + d / 2, $"rrjeta e poshtme {Mesh(v, 'r')}, kthesë {F(leg)} cm", Side.Right); p.Note(Cf + u * 0.8, T - Cf - 2 * d - 14, $"U Ø12/20, krahët {F(u)} cm", Side.Right); p.Note(Cf + 22, T * 0.5, "Ø12/20 përgjatë buzës", Side.Left);
                p.Note(L * 0.6, -50, "hidroizolimi, mbrojtje 5 cm", Side.Right); p.Note(L * 0.5, -100, "beton i varfër 10 cm", Side.Right); p.Note(L * 0.4, -230, "çakëll i ngjeshur 15 cm", Side.Right); p.AtLeft(-300, -150, 0, T);
            }
        };
        yield return new()
        {
            Id = "F-02", Cat = Found, Name = "Kalorësi i pllakës", Words = "distancues karrige radier", Inputs = Of(Raft, Dia("kd", "Ø kalorësit", 16, 12, 14, 16, 18, 20, 22, 25), Mm("kk", "Hapi i kalorësve", 1000, 400, 1500, 50)),
            About = "Rrjeta e sipërme e pllakës mbahet nga kalorës të fortë që durojnë peshën e hekurit, të njerëzve dhe të betonit. Këmbët mbi rrjetën e poshtme, 1 copë/m² ose sipas peshës.",
            Draw = (p, v) =>
            {
                double T = v["rh"], d = v["rd"], kd = v["kd"], s = v["kk"], L = s + 1100, y0 = Cf + 2 * d + kd / 2 + 2, y1 = T - Cf - 2 * d - kd / 2 - 2; Under(p, 0, L, false, 0); p.CutBox(0, 0, L, T); p.Edge((0, 0), (L, 0)); p.Edge((0, T), (L, T)); p.Break(0, -100, 0, T); p.Break(L, -100, L, T); RaftNets(p, v, 0, L);
                foreach (var m in new[] { 550.0, 550 + s }) p.Line(Layers.Bar, Math.Max(0.5, kd * p.K), (m - 330, y0), (m - 170, y0), (m - 130, y1), (m + 130, y1), (m + 170, y0), (m + 330, y0)); foreach (var x in new[] { 90, 550 + s / 2, L - 90 }) p.Fill(Layers.LeanFill, (x - 30, 0), (x + 30, 0), (x + 30, Cf), (x - 30, Cf));
                p.Note(550 + s + 150, T * 0.5, $"kalorës Ø{kd} çdo {F(s)} cm në të dy drejtimet", Side.Right); p.Note(L * 0.9, T - Cf - d / 2, $"rrjeta e sipërme {Mesh(v, 'r')}", Side.Right); p.Note(L * 0.9, Cf + d / 2, $"rrjeta e poshtme {Mesh(v, 'r')}", Side.Right); p.Note(90, Cf / 2, "distancues betoni 5 cm", Side.Left); p.Note(550 - 300, y0, "këmba e lidhur me rrjetën e poshtme", Side.Left); p.AtLeft(0, T); p.Below(550, 550 + s);
            }
        };
        yield return new()
        {
            Id = "F-03", Cat = Found, Name = "Themel i veçuar me kolonë", Words = "plint pad prije", Scale = 25, Inputs = Of(Column, Mm("kb", "Themeli: gjerësia", 2000, 800, 6000, 100), Mm("kh", "Themeli: lartësia", 600, 300, 2000), Dia("kd", "Ø rrjetës", 16), Mm("kk", "Hapi i rrjetës", 150, 75, 300, 25)),
            About = "Rrjeta poshtë në të dy drejtimet me kthesa në skaje; prijet e kolonës me këmbë mbi rrjetë. Lartësia e themelit duhet të mjaftojë për shpimin dhe për ankorimin e prijeve.",
            Draw = (p, v) =>
            {
                double B = v["kb"], T = v["kh"], b = Math.Min(v["cb"], B - 200), d = v["kd"], cd = v["cd"], l0 = v.Lap(cd), U = l0 + 250, x0 = (B - b) / 2, x1 = x0 + b, a = Cov + v["cs"] + cd / 2, g = Math.Max(cd + 4, p.Mm(1)), yb = Cf + 2 * d + cd / 2; int n = v.Int("cn"); p.SoilBox(-350, 0, 0, T + 250); p.SoilBox(B, 0, B + 350, T + 250); p.Soil((0, T), (x0, T), (x0, T + 250), (0, T + 250)); p.Soil((x1, T), (B, T), (B, T + 250), (x1, T + 250));
                p.Lean(-100, -100, B + 100, 0); p.Box(0, 0, B, T); p.CutBox(x0, T - 1, x1, T + U); p.Edge((x0, T), (x0, T + U)); p.Edge((x1, T), (x1, T + U)); p.Break(x0, T + U, x1, T + U); double leg = Math.Min(T - 100, Math.Max(200, v.Leg(d))); p.Bar(d, (Cf + d / 2, Cf + d / 2 + leg), (Cf + d / 2, Cf + d / 2), (B - Cf - d / 2, Cf + d / 2), (B - Cf - d / 2, Cf + d / 2 + leg)); p.Every(d, v["kk"], Cf + d * 1.5 + 20, B - Cf - d - 10, Cf + d * 1.5 + 1);
                p.Rungs(v["cs"], v["ck"], T + 50, T + U, x0 + Cov, x1 - Cov); p.Rungs(v["cs"], 200, yb + 130, T - 80, x0 + Cov, x1 - Cov); for (int i = 0; i < n; i++) { double x = x0 + a + (b - 2 * a) * i / (n - 1.0), s = i < n / 2.0 ? 1 : -1; p.Bar(cd, (x - s * v.Leg(cd), yb + (i % 2) * (cd + 4)), (x, yb + (i % 2) * (cd + 4)), (x, T + l0)); p.Bar(cd, (x + s * g, T + 10), (x + s * g, T + U)); }
                p.Note(B * 0.85, Cf + d / 2, $"rrjeta e poshtme Ø{d}/{F(v["kk"])} në të dy drejtimet", Side.Right); p.Note(x0 + a, T + l0 * 0.7, $"prijet Ø{cd}, l0 = {F(l0)} cm", Side.Left); p.Note(x0 + a - v.Leg(cd) * 0.7, yb, $"këmba {F(v.Leg(cd))} cm mbi rrjetë", Side.Left); p.Note(x1 - Cov, T + l0 * 0.5, $"stafa Ø{v["cs"]}/{F(v["ck"])}", Side.Right); p.Note(x1 - Cov, T * 0.6, "2–3 stafa brenda themelit", Side.Right); p.Note(B + 60, -50, "beton i varfër 10 cm", Side.Right); p.Note(B + 200, T + 100, "mbushje e ngjeshur në shtresa 25 cm", Side.Right); p.Below(0, x0, x1, B); p.AtLeft(0, T, T + l0);
            }
        };
        yield return new()
        {
            Id = "F-04", Cat = Found, Name = "Themel shirit nën mur", Words = "strip trashë mur", Inputs = Of(Wall, Mm("kb", "Shiriti: gjerësia", 1000, 400, 4000, 100), Mm("kh", "Shiriti: lartësia", 500, 250, 1500), Dia("kd", "Ø tërthore", 14), Mm("kk", "Hapi tërthor", 200, 75, 300, 25), N("kn", "Shufra gjatësore poshtë", 6, 3, 20)),
            About = "Shufrat tërthore punojnë si konsol nga muri; gjatësoret lidhin shiritin dhe kalojnë pa ndërprerje nën hapjet. Prijet e murit me këmbë mbi rrjetë.",
            Draw = (p, v) =>
            {
                double B = v["kb"], T = v["kh"], t = Math.Min(v["wt"], B - 100), d = v["kd"], dv = v["wd"], dh = v["wh"], l0 = v.Lap(dv), U = l0 + 250, x0 = (B - t) / 2, x1 = x0 + t, k = Cw + dh + dv / 2, g = Math.Max(dv + 3, p.Mm(0.9)), yb = Cf + d + 14 + dv / 2; p.Lean(-100, -100, B + 100, 0); p.Box(0, 0, B, T); p.CutBox(x0, T - 1, x1, T + U); p.Edge((x0, T), (x0, T + U)); p.Edge((x1, T), (x1, T + U)); p.Break(x0, T + U, x1, T + U);
                double leg = Math.Min(T - 2 * Cf, Math.Max(200, v.Leg(d))); p.Bar(d, (Cf + d / 2, Cf + d / 2 + leg), (Cf + d / 2, Cf + d / 2), (B - Cf - d / 2, Cf + d / 2), (B - Cf - d / 2, Cf + d / 2 + leg)); p.Dots(14, v.Int("kn"), Cf + d + 10, Cf + d + 7, B - Cf - d - 10, Cf + d + 7); p.Bar(10, (Cf + 6, T - Cf - 6), (B - Cf - 6, T - Cf - 6)); p.Dots(12, Math.Max(3, v.Int("kn") / 2), Cf + 20, T - Cf - 18, B - Cf - 20, T - Cf - 18);
                foreach (var (x, s) in new[] { (x0 + k, 1), (x1 - k, -1) }) { p.Bar(dv, (x - s * Math.Min(v.Leg(dv), x0 + k - Cf - 20), yb + (s > 0 ? 0 : dv + 3)), (x, yb + (s > 0 ? 0 : dv + 3)), (x, T + l0)); p.Bar(dv, (x + s * g, T + 10), (x + s * g, T + U)); } foreach (var x in new[] { x0 + Cw + dh / 2, x1 - Cw - dh / 2 }) p.EveryY(dh, v["wk"], T + 60, T + U - 40, x); p.Joint(x0, T, x1, T);
                p.Note(B * 0.82, Cf + d / 2, $"tërthore Ø{d}/{F(v["kk"])}", Side.Right); p.Note(B - Cf - d - 10, Cf + d + 7, $"{v.Int("kn")}Ø14 gjatësore", Side.Right); p.Note(B * 0.85, T - Cf - 6, "sipër Ø10/20 + Ø12 gjatësore", Side.Right); p.Note(x0 + k, T + l0 * 0.6, $"prijet {Mesh(v, 'w')}, l0 = {F(l0)} cm", Side.Left); p.Note(x1 - Cw - dh / 2, T + l0 * 0.7, $"horizontale {MeshH(v, 'w')}", Side.Right); p.Note(B * 0.2, -50, "beton i varfër 10 cm", Side.Left); p.Below(0, x0, x1, B); p.AtLeft(0, T, T + l0);
            }
        };
        yield return new()
        {
            Id = "F-05", Cat = Found, Name = "Trau lidhës mes themeleve", Words = "tie balancues", Inputs = Of(Mm("kb", "Trau: gjerësia", 300, 250, 1000), Mm("kh", "Trau: lartësia", 500, 400, 1500), N("kn", "Shufra sipër dhe poshtë", 3, 2, 8), Dia("kd", "Ø shufrave", 16), St("ks", "Ø stafës"), Mm("kk", "Hapi i stafës", 200, 100, 300, 25), Mm("ke", "Themeli: lartësia", 600, 300, 2000)),
            About = "Trarët lidhës mbajnë themelet bashkë gjatë tërmetit (EC8 5.8.2, EN 1998-5 5.4.1.2): b ≥ 25 cm, h ≥ 40 cm, ρ ≥ 0.4% sipër dhe poshtë. Shufrat ankorohen brenda themelit përtej faqes së kolonës.",
            Draw = (p, v) =>
            {
                double h = v["kh"], T = Math.Max(v["ke"], h), d = v["kd"], ds = v["ks"], P1 = 1000, L = 1300, k = 40 + ds + d / 2, lb = v.Anchor(d); p.Lean(-60, -100, P1 + 60, 0); p.Lean(P1 + 60, T - h - 100, P1 + L, T - h); p.Soil((P1 + 60, -100), (P1 + L, -100), (P1 + L, T - h - 100), (P1 + 60, T - h - 100)); p.Cut((0, 0), (P1, 0), (P1, T - h), (P1 + L, T - h), (P1 + L, T), (0, T)); p.Edge((0, 0), (P1, 0), (P1, T - h), (P1 + L, T - h)); p.Edge((0, T), (P1 + L, T)); p.Break(0, -100, 0, T); p.Break(P1 + L, T - h - 100, P1 + L, T);
                double cx = 150, cb = 400; p.CutBox(cx, T - 1, cx + cb, T + 350); p.Edge((cx, T), (cx, T + 350)); p.Edge((cx + cb, T), (cx + cb, T + 350)); p.Break(cx, T + 350, cx + cb, T + 350); p.Links(ds, v["kk"], P1 + 50, P1 + L - 40, T - h + 40, T - 40); p.Links(ds, v["kk"], P1 - 250, P1 - 50, T - h + 40, T - 40); double x = Math.Max(60, Math.Min(cx + 60, P1 - lb)); p.Bar(d, (P1 + L, T - k), (x, T - k), (x, T - k - 250)); p.Bar(d, (P1 + L, T - h + k), (x + d + 20, T - h + k), (x + d + 20, T - h + k + 200)); p.Bar(16, (0, Cf + 8), (P1 - Cf, Cf + 8), (P1 - Cf, Cf + 8 + 180));
                p.Note(P1 + L * 0.6, T - k, $"{v.Int("kn")}Ø{d} sipër", Side.Right); p.Note(P1 + L * 0.6, T - h + k, $"{v.Int("kn")}Ø{d} poshtë", Side.Right); p.Note(P1 + L * 0.35, T - h * 0.5, $"stafa të mbyllura Ø{ds}/{F(v["kk"])}", Side.Right); p.Note(x, T - k - 150, $"ankorimi përtej kolonës, lbd ≥ {F(lb)} cm", Side.Left); p.Note(P1 + L * 0.7, T - h - 50, "beton i varfër 10 cm", Side.Right); p.Note(P1 * 0.3, Cf + 8, "rrjeta e themelit", Side.Left); p.AtRight(T - h, T); p.AtLeft(0, T);
            }
        };
        yield return new()
        {
            Id = "F-06", Cat = Found, Name = "Gropa e ashensorit te pllaka", Words = "pit thellim pllakë pjerrët", Scale = 25, Inputs = Of(Raft, Mm("ka", "Gropa: gjerësia e pastër", 1650, 800, 6000), Mm("kz", "Thellësia", 1000, 300, 3000), Mm("kt", "Trashësia anash", 500, 200, 1500)),
            About = "Trashësia e pllakës ruhet edhe nën gropë; rrjetat e pllakës zbresin dhe ankorohen lbd përtej thyerjes, asnjë shufër nuk thyhet te cepi i brendshëm. Hidroizolimi vazhdon pa ndërprerje nën gropë.",
            Draw = (p, v) =>
            {
                double T = v["rh"], a = v["ka"], z = v["kz"], w = v["kt"], d = v["rd"], lb = v.Anchor(d), E = Math.Max(lb, 600) + 250, x0 = -w - E, x1 = a + w + E, yb = -z; p.Cut((x0, 0), (-w, 0), (-w, yb), (a + w, yb), (a + w, 0), (x1, 0), (x1, T), (a, T), (a, T - z), (0, T - z), (0, T), (x0, T)); p.Edge((x0, 0), (-w, 0), (-w, yb), (a + w, yb), (a + w, 0), (x1, 0)); p.Edge((x0, T), (0, T), (0, T - z), (a, T - z), (a, T), (x1, T)); p.Break(x0, -100, x0, T); p.Break(x1, -100, x1, T);
                p.Lean(x0, -100, -w - 100, 0); p.Lean(a + w + 100, -100, x1, 0); p.Cut((0, 0)); p.Fill(Layers.LeanFill, (-w - 100, 0), (-w, 0), (-w, yb), (a + w, yb), (a + w, 0), (a + w + 100, 0), (a + w + 100, yb - 100), (-w - 100, yb - 100)); p.Thin((-w - 100, -100), (-w - 100, yb - 100), (a + w + 100, yb - 100), (a + w + 100, -100)); p.Skin((x0, -30), (-w - 30, -30), (-w - 30, yb - 30), (a + w + 30, yb - 30), (a + w + 30, -30), (x1, -30));
                double c = Cf + d / 2, u = Math.Min(z + T - 2 * c, z + lb); p.Bar(d, (x0, T - c), (-c, T - c), (-c, Math.Max(yb + c, T - c - Math.Max(z + 0, lb)))); p.Bar(d, (x1, T - c), (a + c, T - c), (a + c, Math.Max(yb + c, T - c - Math.Max(z, lb)))); p.Bar(d, (x0, c), (Math.Min(-w + lb, -c - d - 6), c)); p.Bar(d, (x1, c), (Math.Max(a + w - lb, a + c + d + 6), c));
                p.Bar(d, (-w + c, T - c - d - 6), (-w + c, yb + c), (a + w - c, yb + c), (a + w - c, T - c - d - 6)); double s0 = T - z - c; p.Bar(d, (-w + c + d + 6, s0), (a + w - c - d - 6, s0)); p.Every(d, v["rs"], -w + c + 60, a + w - c - 40, yb + c + d + 1); p.Every(d, v["rs"], -w + c + 60, a + w - c - 40, s0 - d - 1); p.Every(d, v["rs"], x0 + 60, -w - 60, c + d + 1); p.Every(d, v["rs"], x0 + 60, -c - 60, T - c - d - 1); p.Every(d, v["rs"], a + w + 60, x1 - 40, c + d + 1); p.Every(d, v["rs"], a + c + 60, x1 - 40, T - c - d - 1); _ = u;
                p.Note(x1 - 200, T - c, $"rrjeta e sipërme {Mesh(v, 'r')}, zbret në gropë", Side.Right); p.Note(x1 - 200, c, $"rrjeta e poshtme {Mesh(v, 'r')}, vazhdon lbd = {F(lb)} cm", Side.Right); p.Note(a + w - c, yb * 0.4, $"U {Mesh(v, 'r')} rreth gropës", Side.Right); p.Note(a * 0.6, s0, $"rrjeta e sipërme e gropës {Mesh(v, 'r')}", Side.Right); p.Note(-w - 30, yb * 0.6, "hidroizolimi pa ndërprerje", Side.Left); p.Note(-w - 70, yb * 0.85, "beton i varfër 10 cm", Side.Left); p.Below(-w, 0, a, a + w); p.AtLeft(yb, T - z, T); p.AtRight(0, T);
            }
        };
        yield return new()
        {
            Id = "F-07", Cat = Found, Name = "Shtresat nën pllakën e themelit", Words = "stratigrafi beton varfër çakëll gjeotekstil", Scale = 10, Inputs = Of(Raft, Mm("ka", "Betoni i varfër", 100, 50, 200, 10), Mm("kb", "Mbrojtja e hidroizolimit", 50, 0, 100, 10), Mm("kc", "Çakëlli i ngjeshur", 200, 0, 600)),
            About = "Bazamenti pritet nga gjeologu para betonimit; çakëlli ngjishet deri Ev2 ≥ 80 MPa ose sipas raportit gjeologjik. Hidroizolimi mbivendoset 10 cm dhe provohet.",
            Draw = (p, v) =>
            {
                double T = v["rh"], a = v["ka"], b = v["kb"], c = v["kc"], L = 1100, h = Math.Min(T, 420), d = v["rd"], y1 = -b, y2 = y1 - a, y3 = y2 - c; p.CutBox(0, 0, L, h); p.Edge((0, 0), (L, 0)); if (b > 0) p.Lean(0, y1, L, 0); p.Lean(0, y2, L, y1); if (c > 0) p.GravelBox(0, y3, L, y2); p.SoilBox(0, y3 - 160, L, y3); p.Skin((0, y1), (L, y1)); p.Line(Layers.Insulation, 0.3, (0, y3), (L, y3)); p.Break(0, y3 - 160, 0, h); p.Break(L, y3 - 160, L, h); p.Break(0, h, L, h); p.Bar(d, (0, Cf + d / 2), (L, Cf + d / 2)); p.Every(d, v["rs"], 80, L - 40, Cf + d * 1.5 + 1);
                p.Note(L * 0.85, h * 0.7, $"pllaka e themelit {F(T)} cm", Side.Right); p.Note(L * 0.85, Cf + d / 2, $"rrjeta e poshtme {Mesh(v, 'r')}, mbulesa 5 cm", Side.Right); if (b > 0) p.Note(L * 0.85, y1 * 0.5, $"shtresë mbrojtëse {F(b)} cm", Side.Right); p.Note(L * 0.8, y1, "hidroizolimi 2 shtresa, mbivendosje 10 cm", Side.Right); p.Note(L * 0.75, (y1 + y2) / 2, $"beton i varfër C12/15, {F(a)} cm", Side.Right); if (c > 0) p.Note(L * 0.7, (y2 + y3) / 2, $"çakëll i ngjeshur {F(c)} cm", Side.Right); p.Note(L * 0.65, y3, "gjeotekstil 200 g/m²", Side.Right); p.Note(L * 0.6, y3 - 80, "tabani natyror, i pranuar nga gjeologu", Side.Right); p.AtLeft(y3, y2, y1, 0);
            }
        };
        yield return new()
        {
            Id = "F-08", Cat = Found, Name = "Fuga e betonimit të pllakës", Words = "ndërprerje punimi waterstop radier", Inputs = Raft,
            About = "Fuga bëhet në të tretën e mesme të hapësirës, me rrjetë metalike dhe shirit ujëndalës në mes. Rrjetat vazhdojnë pa ndërprerje; para betonimit tjetër faqja lahet me presion.",
            Draw = (p, v) =>
            {
                double T = v["rh"], d = v["rd"], L = Math.Max(1800, 2.2 * T); Under(p, 0, L); p.CutBox(0, 0, L, T); p.Edge((0, 0), (L, 0)); p.Edge((0, T), (L, T)); p.Break(0, -300, 0, T); p.Break(L, -300, L, T); RaftNets(p, v, 0, L); p.Joint(L / 2, 0, L / 2, T); p.Stop(L / 2, T / 2, 240, false); foreach (int s in new[] { -1, 1 }) p.Bar(12, (L / 2 + s * 40, Cf + 2 * d + 8), (L / 2 + s * 40, T - Cf - 2 * d - 8));
                p.Note(L / 2 + 100, T / 2, "shirit ujëndalës 24 cm në mes të trashësisë", Side.Right); p.Note(L / 2, T * 0.75, "rrjetë metalike e humbur, faqe e ashpër", Side.Left); p.Note(L / 2 - 40, T * 0.3, "Ø12/20 vertikale në të dy anët", Side.Left); p.Note(L * 0.85, T - Cf - d / 2, $"rrjetat {Mesh(v, 'r')} kalojnë pa ndërprerje", Side.Right); p.Note(L * 0.8, -50, "hidroizolimi vazhdon poshtë", Side.Right); p.AtLeft(0, T);
            }
        };
        yield return new()
        {
            Id = "F-09", Cat = Found, Name = "Pllaka me ndryshim kuote", Words = "shkallë thyerje radier dhëmb", Scale = 25, Inputs = Of(Raft, Mm("kz", "Ndryshimi i kuotës", 600, 100, 3000)),
            About = "Thyerja bëhet me pjerrësi 45°–60° poshtë, që të mos ketë përqendrim sforcimesh dhe hidroizolimi të kthehet lehtë. Shufrat kryqëzohen dhe ankorohen lbd.",
            Draw = (p, v) =>
            {
                double T = v["rh"], z = v["kz"], d = v["rd"], lb = v.Anchor(d), E = lb + 500, c = Cf + d / 2, x = 0; double xa = -E, xb = T + z + E; // sipër: thyerja te x = 0; poshtë: pjerrësi 45°
                double q0 = -T * 0.41, q1 = q0 + z; p.Cut((xa, 0), (0 + T + 0, 0), (T, 0), (T, -0)); p.Fill(Layers.ConcreteFill, (xa, -z), (-T - z * 0 + 0, -z), (0, -z), (xb, -z)); _ = (q0, q1, x);
                p.Cut((xa, 0), (0, 0), (z, -z), (xb, -z), (xb, T - z), (T * 0.9 + z * 0.0, T - z), (T * 0.9, T), (xa, T)); p.Edge((xa, 0), (0, 0), (z, -z), (xb, -z)); p.Edge((xa, T), (T * 0.9, T), (T * 0.9, T - z), (xb, T - z)); p.Break(xa, -100, xa, T); p.Break(xb, -z - 100, xb, T - z);
                p.Fill(Layers.LeanFill, (xa, 0), (0, 0), (z, -z), (xb, -z), (xb, -z - 100), (z - 41, -z - 100), (-41, -100), (xa, -100)); p.Thin((xa, -100), (-41, -100), (z - 41, -z - 100), (xb, -z - 100)); double xt = T * 0.9 - c;
                p.Bar(d, (xa, T - c), (xt, T - c), (xt, Math.Max(-z + c + d + 6, T - c - Math.Max(lb, z)))); p.Bar(d, (xa, c), (Math.Min(lb, xb - 60), c)); double r = c * 0.41; p.Bar(d, (Math.Max(xa + 60, -r - lb * 0.75), c + d + 6 + 0), (-r + 10, c + d + 6), (z - r + 10, -z + c + d + 6), (Math.Min(xb - 60, z + lb * 0.75), -z + c + d + 6)); p.Bar(d, (xb, -z + c), (z - r, -z + c), (z - r - Math.Min(z - 40, 350), -z + c + Math.Min(z - 40, 350))); p.Bar(d, (xb, T - z - c), (Math.Max(xa + 60, T * 0.9 - lb), T - z - c));
                p.Note(xa + 200, T - c, $"rrjeta e sipërme {Mesh(v, 'r')}, zbret te thyerja", Side.Left); p.Note(xa + 200, c, $"rrjeta e poshtme {Mesh(v, 'r')}, vazhdon lbd = {F(lb)} cm", Side.Left); p.Note(xb - 200, T - z - c, $"rrjeta e sipërme, futet lbd = {F(lb)} cm", Side.Right); p.Note(z * 0.5, -z * 0.5 + c + d + 6, $"shufra të pjerrëta {Mesh(v, 'r')}", Side.Left); p.Note(xb - 250, -z + c, $"rrjeta e poshtme {Mesh(v, 'r')}", Side.Right); p.Note(xb - 350, -z - 50, "beton i varfër dhe hidroizolimi, pjerrësi 45°", Side.Right); p.AtRight(-z, T - z, T); p.AtLeft(0, T);
            }
        };
        yield return new()
        {
            Id = "F-10", Cat = Found, Name = "Muri mbi pllakën e themelit", Words = "prije mur starter këmbë", Inputs = Of(Wall, Raft),
            About = "Prijet e murit me këmbë mbi rrjetën e poshtme (te muret sizmike) ose lbd brenda pllakës. Fuga 0–10 cm mbi pllakë, e pastruar.",
            Draw = (p, v) =>
            {
                double t = v["wt"], T = v["rh"], dv = v["wd"], dh = v["wh"], d = v["rd"], l0 = v.Lap(dv), U = l0 + 250, E = 700, k = Cw + dh + dv / 2, g = Math.Max(dv + 3, p.Mm(0.9)), yb = Cf + 2 * d + dv / 2 + 3, leg = v.Leg(dv); p.Lean(-E, -100, t + E, 0); p.CutBox(-E, 0, t + E, T); p.CutBox(0, T - 1, t, T + U); p.Edge((-E, 0), (t + E, 0)); p.Edge((-E, T), (0, T), (0, T + U)); p.Edge((t + E, T), (t, T), (t, T + U)); p.Break(-E, -100, -E, T); p.Break(t + E, -100, t + E, T); p.Break(0, T + U, t, T + U); RaftNets(p, v, -E, t + E);
                foreach (var (x, s) in new[] { (k, 1), (t - k, -1) }) { p.Bar(dv, (x - s * leg, yb), (x, yb), (x, T + l0)); p.Bar(dv, (x + s * g, T + 10), (x + s * g, T + U)); } foreach (var x in new[] { Cw + dh / 2, t - Cw - dh / 2 }) { p.EveryY(dh, v["wk"], T + 60, T + U - 40, x); p.Dots(dh, 2, x, T * 0.4, x, T * 0.7); } p.Joint(0, T, t, T);
                p.Note(k, T + l0 * 0.6, $"prijet {Mesh(v, 'w')}, l0 = {F(l0)} cm", Side.Left); p.Note(k - leg * 0.7, yb, $"këmba {F(leg)} cm mbi rrjetën e poshtme", Side.Left); p.Note(t - Cw - dh / 2, T + l0 * 0.5, $"horizontale {MeshH(v, 'w')}", Side.Right); p.Note(t + E * 0.6, T - Cf - d / 2, $"rrjeta e sipërme {Mesh(v, 'r')}", Side.Right); p.Note(t + E * 0.6, Cf + d / 2, $"rrjeta e poshtme {Mesh(v, 'r')}", Side.Right); p.Note(t * 0.8, T, "fuga e betonimit, e pastruar", Side.Right); p.Below(0, t); p.AtLeft(0, T, T + l0);
            }
        };
    }

    static IEnumerable<DetailEntry> PileDetails()
    {
        yield return new()
        {
            Id = "P-01", Cat = Piles, Name = "Koka e pilotës te pllaka", Words = "kokë ankorim futja radier", Inputs = Of(Pile, Raft),
            About = "Koka pritet deri te betoni i shëndoshë dhe futet 10 cm në pllakë. Shufrat e pilotës hyjnë në pllakë me lbd ose 40Ø; rrjeta e poshtme kalon mbi kokën. Hidroizolimi mbyllet rreth pilotës me mastiks.",
            Draw = (p, v) =>
            {
                double D = v["pd"], T = v["rh"], d = v["pb"], ds = v["ps"], E = 600, U = 900, em = 100, l = Num.Up(40 * d, 50), h = Math.Min(l, T - em - 90), c = 75 + ds + d / 2, rd = v["rd"]; int n = Math.Max(3, v.Int("pn") / 2 + 1); p.Soil((-E, -U), (0, -U), (0, -150), (-E, -150)); p.Soil((D, -U), (D + E, -U), (D + E, -150), (D, -150)); p.Lean(-E, -150, 0, -50); p.Lean(D, -150, D + E, -50); p.Lean(-E, -50, 0, 0); p.Lean(D, -50, D + E, 0);
                p.CutBox(-E, 0, D + E, T); p.CutBox(0, -U, D, em); p.Edge((-E, 0), (0, 0), (0, em), (D, em), (D, 0), (D + E, 0)); p.Edge((-E, T), (D + E, T)); p.Edge((0, 0), (0, -U)); p.Edge((D, 0), (D, -U)); p.Break(0, -U, D, -U); p.Break(-E, -150, -E, T); p.Break(D + E, -150, D + E, T); p.Skin((-E, -50), (-4, -50), (-4, 60)); p.Skin((D + E, -50), (D + 4, -50), (D + 4, 60));
                p.Rungs(ds, v["pk"], -U, em - 40, 75, D - 75); for (int i = 0; i < n; i++) { double x = D / 2 - (D / 2 - c) * Math.Cos(Math.PI * i / (n - 1)); if (l > h + 1) { double s = i < n / 2.0 ? -1 : 1, hh = h - (i % 2) * (d + 10); p.Bar(d, (x, -U), (x, em + hh), (x + s * Math.Max(150, l - hh), em + hh)); } else p.Bar(d, (x, -U), (x, em + l)); }
                double y0 = em + Cf + rd / 2; p.Bar(rd, (-E, y0), (D + E, y0)); p.Every(rd, v["rs"], -E + 60, D + E - 40, y0 + rd + 1); p.Bar(rd, (-E, T - Cf - rd / 2), (D + E, T - Cf - rd / 2)); p.Every(rd, v["rs"], -E + 60, D + E - 40, T - Cf - rd * 1.5 - 1);
                p.Note(D - c, em + h * 0.6, $"{v.Int("pn")}Ø{d}, futen {F(l)} cm (40Ø) në pllakë", Side.Right); p.Note(D - 75, -U * 0.55, $"spirale Ø{ds}/{F(v["pk"])}", Side.Right); p.Note(D * 0.4, em, "koka e pastruar deri te betoni i shëndoshë, futet 10 cm", Side.Left); p.Note(D + 4, 20, "hidroizolimi mbyllet te pilota me mastiks", Side.Right); p.Note(-E * 0.6, y0, $"rrjeta e poshtme {Mesh(v, 'r')} mbi kokën e pilotës", Side.Left); p.Note(-E * 0.6, T - Cf - rd / 2, $"rrjeta e sipërme {Mesh(v, 'r')}", Side.Left); p.Note(-E * 0.7, -100, "beton i varfër 10 cm", Side.Left); p.Below(0, D); p.AtRight(0, T);
            }
        };
        yield return new()
        {
            Id = "P-02", Cat = Piles, Name = "Prerja e pilotës", Words = "seksion rrethor kafaz spirale", Scale = 10, Inputs = Pile,
            About = "Të paktën 6 shufra Ø16; hapësira mes tyre ≥ 10 cm që betoni të kalojë (EN 1536). Mbulesa 7.5 cm me rrotullues distancues.",
            Draw = (p, v) =>
            {
                double D = v["pd"], r = D / 2, d = v["pb"], ds = v["ps"], q = r - 75 - ds / 2, k = r - 75 - ds - d / 2; int n = v.Int("pn"); p.Disc(r, r, D, Layers.ConcreteFill); p.Ring(r, r, D); p.Loop(ds, r, r, q); p.Line(Layers.Bar, Math.Max(0.35, 16 * p.K), Enumerable.Range(0, 49).Select(i => (r + (k - d / 2 - 8) * Math.Cos(i * Math.PI / 24), r + (k - d / 2 - 8) * Math.Sin(i * Math.PI / 24))).ToArray());
                for (int i = 0; i < n; i++) p.Dot(d, r + k * Math.Cos((i * 360.0 / n + 90) * Math.PI / 180), r + k * Math.Sin((i * 360.0 / n + 90) * Math.PI / 180)); foreach (var a in new[] { 45, 135, 225, 315 }) p.Ring(r + (r - 38) * Math.Cos(a * Math.PI / 180), r + (r - 38) * Math.Sin(a * Math.PI / 180), 70, Layers.Thin);
                p.Note(r + k * 0.95, r + k * 0.3, $"{n}Ø{d}", Side.Right); p.Note(r - q * 0.95, r + q * 0.3, $"spirale Ø{ds}/{F(v["pk"])}", Side.Left); p.Note(r - (k - 20) * 0.9, r - (k - 20) * 0.4, "unazë montimi Ø16/200", Side.Left); p.Note(r + (r - 38) * 0.72, r - (r - 38) * 0.72, "rrotullues distancues 7.5 cm", Side.Right); p.Below(0, D);
            }
        };
        yield return new()
        {
            Id = "P-03", Cat = Piles, Name = "Kafazi i pilotës në lartësi", Words = "kafaz mbivendosje këmbë pamje", Scale = 50, Inputs = Of(Pile, Mm("kl", "Gjatësia e pilotës", 12000, 4000, 40000, 500), Mm("kk", "Hapi i spirales poshtë", 200, 100, 300, 25)),
            About = "Te koka spiralja është e dendur në gjatësinë 3D. Kafazet mbivendosen 50Ø dhe saldohen për montim; këmba kthehet brenda. Betonimi me tub nga fundi lart, koka del ≥ 50 cm mbi kuotë dhe pritet.",
            Draw = (p, v) =>
            {
                double D = v["pd"], L = v["kl"], d = v["pb"], ds = v["ps"], l0 = Num.Up(50 * d, 50), show = 2200 + l0, c = 75 + ds + d / 2, crit = 3 * D, top = 0, gap = 500; double y1 = -Math.Max(crit + 700, 2500), y2 = y1 - gap, y3 = y2 - show; int n = Math.Max(3, v.Int("pn") / 2 + 1);
                p.SoilBox(-500, y3 - 400, 0, top); p.SoilBox(D, y3 - 400, D + 500, top); p.SoilBox(0, y3 - 400, D, y3); p.CutBox(0, y1, D, top + 500); p.CutBox(0, y3, D, y2); p.Edge((0, y1), (0, top + 500)); p.Edge((D, y1), (D, top + 500)); p.Hide((0, top + 500), (D, top + 500)); p.Edge((0, top), (D, top)); p.Edge((0, y2), (0, y3), (D, y3), (D, y2)); p.Break(0, y1, D, y1); p.Break(0, y2, D, y2); p.Rungs(ds, v["pk"], -crit, top - 40, 75, D - 75); p.Rungs(ds, v["kk"], y1, -crit - v["kk"], 75, D - 75); p.Rungs(ds, v["kk"], y3 + 100, y2, 75, D - 75);
                double g = Math.Max(d, p.Mm(0.8)); double lap = y2 - 500; for (int i = 0; i < n; i++) { double x = D / 2 - (D / 2 - c) * Math.Cos(Math.PI * i / (n - 1)), s = i < n / 2.0 ? 1 : -1; p.Bar(d, (x, y1), (x, top + 40 * d)); p.Bar(d, (x, lap - l0), (x, y2)); p.Bar(d, (x + s * g, lap), (x + s * g, y3 + 300), (x + s * (g + D * 0.12), y3 + 100)); }
                p.Note(D - c, top + 30 * d, $"{v.Int("pn")}Ø{d}, dalin {F(40 * d)} cm mbi kuotën e prerjes", Side.Right); p.Note(D - 75, -crit * 0.5, $"spirale Ø{ds}/{F(v["pk"])} në 3D = {F(crit)} cm", Side.Right); p.Note(D - 75, -crit - 500, $"spirale Ø{ds}/{F(v["kk"])} më poshtë", Side.Right); p.Note(D - c - g / 2, lap - l0 / 2, $"mbivendosja e kafazeve 50Ø = {F(l0)} cm", Side.Right); p.Note(D * 0.5, top + 450, "beton i dobët, pritet deri te kuota", Side.Left); p.Note(D * 0.5, top, "kuota e prerjes", Side.Left); p.Note(c + g, y3 + 250, "këmba e kthyer brenda, 10 cm mbi fund", Side.Left); p.Note(D * 0.1, (y1 + y2) / 2, $"gjatësia e pilotës {Num.F(L / 1000, "0.##")} m", Side.Left); p.AtLeft(-crit, 0); p.Below(0, D);
            }
        };
        yield return new()
        {
            Id = "P-04", Cat = Piles, Name = "Kokë mbi dy pilota", Words = "plint shtyllë lidhës strut tie", Scale = 25, Inputs = Of(Pile, Column, Mm("kh", "Koka: lartësia", 1000, 500, 2500), Mm("ks", "Largësia mes pilotave", 1800, 900, 6000), Dia("kd", "Ø kryesor poshtë", 25), N("kn", "Shufra kryesore poshtë", 6, 3, 16)),
            About = "Forca kalon me shtypje të pjerrët nga kolona te pilotat; hekuri i poshtëm punon si terheqës dhe ankorohet plotësisht përtej aksit të pilotës me kthesë lart. Largësia ≥ 3D.",
            Draw = (p, v) =>
            {
                double D = v["pd"], H = v["kh"], s = Math.Max(v["ks"], D + 300), o = Math.Max(150, D / 4), B = s + D + 2 * o, m = B / 2, cb = Math.Min(v["cb"], B - 200), d = v["kd"], U = 600, xa = o, xb = B - o - D, y0 = 100 + Cf + d / 2; p.Lean(-100, -100, xa, 0); p.Lean(xa + D, -100, xb, 0); p.Lean(xb + D, -100, B + 100, 0); p.Box(0, 0, B, H); foreach (var x in new[] { xa, xb }) { p.CutBox(x, -U, x + D, 100); p.Edge((x, 100), (x, -U)); p.Edge((x + D, 100), (x + D, -U)); p.Edge((x, 100), (x + D, 100)); p.Break(x, -U, x + D, -U); p.Rungs(v["ps"], v["pk"], -U, 60, x + 75, x + D - 75); int n = Math.Max(3, v.Int("pn") / 2 + 1); for (int i = 0; i < n; i++) { double q = x + D / 2 - (D / 2 - 95) * Math.Cos(Math.PI * i / (n - 1)); p.Bar(v["pb"], (q, -U), (q, Math.Min(H - 120, 100 + 40 * v["pb"]))); } }
                p.CutBox(m - cb / 2, H - 1, m + cb / 2, H + 500); p.Edge((m - cb / 2, H), (m - cb / 2, H + 500)); p.Edge((m + cb / 2, H), (m + cb / 2, H + 500)); p.Break(m - cb / 2, H + 500, m + cb / 2, H + 500); int cn = v.Int("cn"); for (int i = 0; i < cn; i++) { double x = m - cb / 2 + 50 + (cb - 100) * i / (cn - 1.0), q = i < cn / 2.0 ? -1 : 1; p.Bar(v["cd"], (x + q * v.Leg(v["cd"]), y0 + d + 10 + (i % 2) * 22), (x, y0 + d + 10 + (i % 2) * 22), (x, H + 500)); } p.Rungs(v["cs"], v["ck"], H + 50, H + 500, m - cb / 2 + Cov, m + cb / 2 - Cov);
                double leg = Math.Min(H - 200, Math.Max(300, v.Leg(d))); p.Bar(d, (Cf + d / 2, y0 + leg), (Cf + d / 2, y0), (B - Cf - d / 2, y0), (B - Cf - d / 2, y0 + leg)); p.Bar(14, (Cf + 30, H - 60 - leg * 0.6), (Cf + 30, H - 60), (B - Cf - 30, H - 60), (B - Cf - 30, H - 60 - leg * 0.6)); p.Links(10, 200, Cf + 60, B - Cf - 60, 60, H - 45); int sk = Math.Max(1, (int)((H - 300) / 250)); for (int i = 1; i <= sk; i++) p.Bar(12, (Cf + 10, y0 + (H - y0 - 60) * i / (sk + 1)), (B - Cf - 10, y0 + (H - y0 - 60) * i / (sk + 1))); p.Hide((m - cb / 4, H), (xa + D / 2, 100)); p.Hide((m + cb / 4, H), (xb + D / 2, 100));
                p.Note(B * 0.62, y0, $"{v.Int("kn")}Ø{d} terheqësi, kthesë {F(leg)} cm lart", Side.Right); p.Note(B * 0.9, H - 60, "Ø14/15 sipër", Side.Right); p.Note(B - Cf - 60, H * 0.62, "stafa të mbyllura Ø10/20", Side.Right); p.Note(Cf + 40, y0 + (H - y0 - 60) / (sk + 1), $"{sk}+{sk} Ø12 anësore", Side.Left); p.Note(xa + 95, H * 0.45, "shufrat e pilotës 40Ø brenda kokës", Side.Left); p.Note(m - cb / 2 + 50, H + 250, $"prijet e kolonës Ø{v["cd"]}", Side.Left); p.Note(xb + D - 75, -U * 0.5, $"pilota Ø{F(D)}", Side.Right); p.Below(0, xa + D / 2, xb + D / 2, B); p.AtRight(0, H);
            }
        };
    }
}
