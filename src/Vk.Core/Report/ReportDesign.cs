using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;

namespace Vk.Core.Report;

/// <summary>Kapitujt 9–15 dhe shtojcat: rregullsia, analiza, dimensionimi, themelet, sasitë dhe përfundimi.</summary>
public sealed partial class ReportBuilder
{
    // ================================================================= 9. Rregullsia

    /// <summary>Katet ku masa ndryshon ndjeshëm nga kati poshtë (4.2.3.3). Mbulesa e kafazit mbi tarracë nuk është kat: masa e saj e vogël nuk është ndryshim i rregullsisë.</summary>
    (List<(Level Level, double R)> Jump, List<string> Cap) Steps()
    {
        var w = Cen.Floors.GroupBy(x => x.Level.Id).Select(g => (g.First().Level, W: g.Sum(x => x.W))).OrderBy(x => x.Level.Elev).ToList(); var cap = new List<string>(); while (w.Count > 2 && w[^1].W < 0.1 * w[^2].W) { cap.Add(w[^1].Level.Name); w.RemoveAt(w.Count - 1); }
        return (Enumerable.Range(1, Math.Max(0, w.Count - 1)).Select(i => (w[i].Level, R: w[i].W / Math.Max(1, w[i - 1].W))).Where(x => x.R is > 1.5 or < 0.5).ToList(), cap);
    }

    /// <summary>
    /// A e lejon sistemi faktorin q të analizës (EC8 5.2.2.2, tab. 5.1): kur r &lt; ls te një kat, sistemi është i ndjeshëm ndaj përdredhjes dhe q0 = 2.0 (DCM) ose 3.0 (DCH);
    /// përndryshe kufiri i sipërm, ai i kornizave: 3.0·αu/α1 ose 4.5·αu/α1 me αu/α1 = 1.3 (1.1 me një kat), dhe mesatarja me 1.0 kur plani nuk është i rregullt. −20 % kur lartësia nuk është e rregullt.
    /// </summary>
    (bool Ok, bool Flex, double Q, double Max, string Text) Allowed
    {
        get
        {
            double q = _f?.Q ?? _r.SpectrumQ; var fl = Cen.Floors.Where(x => x.Cr is not null).ToList(); if (fl.Count == 0) return (true, false, q, 0, ""); bool dch = _r.Class == Ductility.DCH, flex = fl.Any(x => !x.Stiff), plan = fl.All(x => x.Ok), tall = Steps().Jump.Count == 0;
            double au = fl.Select(x => x.Level.Id).Distinct().Count() > 1 ? 1.3 : 1.1, max = Math.Max(1.5, (flex ? dch ? 3.0 : 2.0 : (dch ? 4.5 : 3.0) * (plan ? au : (1 + au) / 2)) * (tall ? 1 : 0.8)); bool ok = q <= max + 1e-6; string of = flex ? "një sistem i ndjeshëm ndaj përdredhjes (r < l_{s})" : "korniza";
            return (ok, flex, q, max, ok ? $"q = {F(q)} nuk kalon {F(max)}, kufirin për {of} në klasën {_r.Class}" : $"q = {F(q)} kalon {F(max)}, kufirin për {of} në klasën {_r.Class}");
        }
    }

    void Regularity(Chapter c)
    {
        c.P("Rregullsia vlerësohet sipas EN 1998-1, 4.2.3: në plan me ekscentricitetin e_{0} ndërmjet qendrës së masës dhe asaj të ngurtësisë dhe me rrezen e përdredhjes r, në lartësi me masën e kateve.");
        var fl = Cen.Floors.Where(x => x.Cr is not null).OrderByDescending(x => x.Z).ToList(); if (fl.Count == 0) { c.Add(new Todo("qendra e ngurtësisë nuk u llogarit: duhen kolona ose mure që vazhdojnë deri te themeli.")); return; }
        double M(double mm) => mm / 1000; c.Add(Tab("Rregullsia në plan", "Kati|e_{0x} (m)|0.30·r_{x} (m)|e_{0y} (m)|0.30·r_{y} (m)|r_{x} (m)|r_{y} (m)|l_{s} (m)|", "lrrrrrrrl", new[] { 1.9, 1, 1.2, 1, 1.2, 1, 1, 1, 1.4 },
            fl.Select(x => new[] { Cen.Name(_p, x), F(M(Math.Abs(x.E.X)), "0.00"), F(FloorCenter.Limit * M(x.Rx), "0.00"), F(M(Math.Abs(x.E.Y)), "0.00"), F(FloorCenter.Limit * M(x.Ry), "0.00"), F(M(x.Rx), "0.0"), F(M(x.Ry), "0.0"), F(M(x.Ls), "0.0"), Okay(x.Ok) }))); c.Add(new Para("Qendra e ngurtësisë llogaritet nga programi me modelin e tij të thjeshtuar të kateve; kushtet janë e_{0} ≤ 0.30·r dhe r ≥ l_{s} (4.2.3.2(6)).", true));
        // plani i parregullt nuk është vetë një gabim: kërkon model tredimensional, që është ky, dhe q sipas sistemit
        var bad = fl.Where(x => !x.Ok).ToList(); var sys = Allowed; c.Add(new Verdict(bad.Count == 0 || sys.Ok, bad.Count == 0 ? "Ndërtesa është e rregullt në plan." : $"Ndërtesa nuk është e rregullt në plan te {bad.Count} nga {fl.Count} {(fl.GroupBy(x => x.Level.Id).Any(g => g.Count() > 1) ? "pjesët e kateve" : "katet")}{(sys.Flex ? ": r < l_{s} do të thotë se struktura është e ndjeshme ndaj përdredhjes" : "")}. Modeli duhet të jetë tredimensional, siç është ky, dhe faktori q të merret me këtë parasysh (4.2.3.1, 5.2.2.2)."));
        c.Add(new Verdict(sys.Ok, $"Faktori i sjelljes: {sys.Text} (5.2.2.2, tab. 5.1{(Steps().Jump.Count > 0 ? "; −20 % sepse lartësia nuk është e rregullt, 5.2.2.2(3)" : "")}){(sys.Ok ? "" : $". Vendos q = {F(sys.Max)} te rregulli RG-07 dhe ridërgo te MIDAS, ose ngurtësoje strukturën ndaj përdredhjes (mure ose kolona më të forta larg qendrës)")}.")); if (!sys.Flex) c.Add(new Para("Kufiri është ai i kornizave dhe i sistemeve të dyfishta; te muret e palidhura q_{0} është më i vogël (3.0 në DCM) dhe e konfirmon projektuesi.", true));
        double Slim(FloorCenter x) => x.Lx > 0 && x.Ly > 0 ? Math.Max(x.Lx, x.Ly) / Math.Min(x.Lx, x.Ly) : 1; var thin = fl.MaxBy(Slim)!; double lam = Slim(thin); c.P($"Përpjesëtimi më i madh i përmasave në plan λ = L_{{max}} / L_{{min}} = {F(lam, "0.00")} te {Cen.Name(_p, thin)} (kufiri 4, 4.2.3.2(5)): {Okay(lam <= 4)}.");
        var (jump, cap) = Steps();
        c.P(jump.Count == 0 ? "Masa e kateve fqinje nuk ndryshon ndjeshëm në lartësi (masat janë te kapitulli 6)." : $"Masa ndryshon ndjeshëm te {string.Join(", ", jump.Take(5).Select(x => $"{x.Level.Name} ({F(x.R, "0.00")} herë kati poshtë)"))}: rregullsia në lartësi duhet vlerësuar (4.2.3.3)."); if (cap.Count > 0) c.P($"{string.Join(", ", cap)} ka masë nën 10 % të katit poshtë dhe nuk numërohet si kat te ky krahasim.");
        if (_floors.Where(f => !f.Lowest).OrderByDescending(f => f.Copies).Select(f => ReportCharts.CenterPlan(f, fl.Where(x => f.Has(x.Level)).GroupBy(x => x.Level.Id).Select(g => g.OrderBy(x => x.Area.MinX).ThenBy(x => x.Area.MinY).ToList()).FirstOrDefault()?.Select(x => (x, Cen.Name(_p, x))).ToList() ?? new())).FirstOrDefault(x => x is not null) is { } fig) c.Add(fig);
    }

    // ================================================================= 10. Analiza modale

    void Modal(Chapter c)
    {
        if (_f is not { Modes.Count: > 0 } f)
        {
            c.Add(new Todo(NoAnalysis)); if (Cen.Modes.Count == 0) return; c.P("Deri atëherë, për orientim, këto janë periodat e para nga modeli i thjeshtuar i programit. Nuk përdoren te dimensionimi.");
            c.Add(Tab("Periodat e përafërta", "Forma|T (s)|X (%)|Y (%)|Përdredhja (%)", "lrrrr", new[] { 1, 1, 1, 1, 1.3 }, Cen.Modes.Take(6).Select((m, i) => new[] { $"{i + 1}", F(m.T, "0.00"), F(m.X * (Cen.Modes.Max(x => x.X) <= 1.001 ? 100 : 1), "0"), F(m.Y * (Cen.Modes.Max(x => x.Y) <= 1.001 ? 100 : 1), "0"), F(m.R * (Cen.Modes.Max(x => x.R) <= 1.001 ? 100 : 1), "0") }))); return;
        }
        double mx = f.Modes.Sum(m => m.MassX), my = f.Modes.Sum(m => m.MassY); c.P($"Analiza modale me spektër reagimi (EN 1998-1, 4.3.3.3) merr {f.Modes.Count} forma lëkundjeje. Shuma e masave modale efektive duhet të jetë të paktën 90 % në çdo drejtim.");
        double sx = 0, sy = 0; var rows = new List<string[]>(); foreach (var m in f.Modes.OrderBy(m => m.No)) { sx += m.MassX; sy += m.MassY; rows.Add(new[] { $"{m.No}", F(m.T, "0.000"), F(m.T > 0 ? 1 / m.T : 0, "0.00"), F(StructLoads.Sd(m.T, _r), "0.000"), F(m.MassX, "0.00"), F(sx, "0.00"), F(m.MassY, "0.00"), F(sy, "0.00") }); }
        rows.Add(new[] { "Gjithsej", "", "", "", F(mx, "0.00"), "", F(my, "0.00"), "" }); c.Add(Tab("Format e lëkundjeve", "Forma|T (s)|f (Hz)|S_{d}/g|Masa X (%)|Shuma X|Masa Y (%)|Shuma Y", "lrrrrrrr", new[] { 1.1, 1, 0.9, 1, 1.1, 1, 1.1, 1 }, rows, rows.Count - 1));
        bool ok = mx >= 90 && my >= 90; c.Add(new Verdict(ok, ok ? $"Masa modale {F(mx, "0.0")} % sipas X dhe {F(my, "0.0")} % sipas Y: mjafton." : $"Masa modale {F(mx, "0.0")} % sipas X dhe {F(my, "0.0")} % sipas Y: nën 90 %, duhen më shumë forma."));
        if (f.Modes.OrderByDescending(m => m.T).First() is { } a && a.MassX + a.MassY < 20) c.Add(new Verdict(false, $"Forma me periodën më të gjatë (T = {F(a.T, "0.00")} s) lëviz vetëm {F(a.MassX + a.MassY, "0")} % të masës në zhvendosje: është kryesisht përdredhje."));
    }

    // ================================================================= 11. Forcat dhe zhvendosjet

    void Forces(Chapter c)
    {
        if (_f is null) { c.Add(new Todo(NoAnalysis)); return; } Staleness(c);
        // pesha e modelit të analizuar, kur dihet; përndryshe ajo e kateve nga programi
        double w = _f.Tiers.Count > 0 ? _f.Tiers.Sum(x => x[1]) : Cen.Floors.Sum(x => x.W); if (_f.Modes.Count > 0 && w > 0)
        {
            double V(Func<MidasMode, double> m) => Math.Sqrt(_f.Modes.Sum(x => Math.Pow(StructLoads.Sd(x.T, _r) * m(x) / 100 * w, 2))); double vx = V(m => m.MassX), vy = V(m => m.MassY); c.H("Forca prerëse në bazë");
            c.Add(Tab("Forca sizmike në bazë, nga masat modale", "Drejtimi|Pesha sizmike (kN)|F_{b} (kN)|F_{b} / W", "lrrr", new[] { 1.2, 1.6, 1.4, 1.2 }, new[] { new[] { "X", N(w), N(vx), F(vx / w * 100, "0.0") + " %" }, new[] { "Y", N(w), N(vy), F(vy / w * 100, "0.0") + " %" } })); c.Add(new Para($"Vlerë kontrolli: masat modale të MIDAS-it, spektri dhe pesha sizmike e {(_f.Tiers.Count > 0 ? "modelit të dërguar" : "kateve nga programi")}, të bashkuara me SRSS. Forcat e elementeve merren direkt nga MIDAS.", true));
        }
        c.H("Zhvendosjet relative të kateve"); if (Drift.Count == 0) { c.Add(new Todo("zhvendosjet e kateve nuk janë marrë nga MIDAS: merr rezultatet përsëri te hapi 6.")); return; } double lim = _r.DriftLimit; c.P($"Zhvendosja e projektimit d_{{r}} = q · d_{{e}} me q = {F(_f.Q)} (4.3.4) krahasohet me kufizimin e dëmtimit ν · d_{{r}} ≤ {F(lim * 100, "0.0#")} % · h, me ν = {F(Nu)} (4.4.3.2). Për çdo kat merret kolona më e lëvizshme.");
        string Of(double u, double h) => F(u * h / Nu, "0.0"); c.Add(Tab("Zhvendosjet relative", "Kati|h (m)|d_{r} X (mm)|ν·d_{r}/h X (%)|d_{r} Y (mm)|ν·d_{r}/h Y (%)|Kufiri (%)|", "lrrrrrrl", new[] { 1.9, 0.9, 1.2, 1.4, 1.2, 1.4, 1, 1.4 }, Drift.AsEnumerable().Reverse().Select(d => new[] { d.Level, F(d.H / 1000, "0.00"), Of(d.X, d.H), F(d.X * 100, "0.00"), Of(d.Y, d.H), F(d.Y * 100, "0.00"), F(lim * 100, "0.0#"), Okay(Math.Max(d.X, d.Y) <= lim + 1e-9) })));
        c.Add(new Para("MIDAS i jep zhvendosjet e spektrit si vlera më të mëdha të çdo nyjeje. d_{e} këtu është dallimi i tyre mes kokës dhe këmbës së kolonës, jo më i madhi i dallimit të çdo forme lëkundjeje: te katet e poshtme janë pothuajse njësoj, te katet e fundit të një godine të lartë vlera e vërtetë mund të jetë rreth 25 % më e madhe. Kur një kat i sipërm është pranë kufirit, lexohet zhvendosja relative te MIDAS.", true));
        c.Add(ReportCharts.Drifts(Drift.Select(d => (d.Level, d.X, d.Y)).ToList(), lim)); var top = Drift.MaxBy(d => Math.Max(d.X, d.Y)); double t = Math.Max(top.X, top.Y); c.Add(new Verdict(t <= lim + 1e-9, $"Vlera më e madhe {F(t * 100, "0.00")} % te {top.Level}, kufiri {F(lim * 100, "0.0#")} %{(t <= lim + 1e-9 ? "" : ": struktura duhet ngurtësuar")}."));
        c.H("Efektet e rendit të dytë (P-Δ)"); if (Theta.Count == 0) { c.Add(new Todo("θ nuk u llogarit: mungojnë periodat ose peshat e kateve të modelit të dërguar. Ridërgo te MIDAS dhe merr rezultatet përsëri.")); return; }
        c.P($"Për çdo kat θ = P_{{tot}} · d_{{r}} / (V_{{tot}} · h) (4.4.2.2(2)). P_{{tot}} është pesha sizmike e modelit në kat dhe mbi të, d_{{r}} = q · d_{{e}} mesatarja e kolonave të katit. V_{{tot}} nuk lexohet nga MIDAS: del nga masat modale dhe spektri (SRSS) dhe ndahet në lartësi si W · z (4.3.3.2.3). Deri 0.10 efekti nuk merret; nga 0.10 deri 0.20 forcat sizmike të kolonave dhe të trarëve shumëzohen me 1 / (1 − θ).");
        c.Add(Tab("Koeficienti θ i kateve", "Kati|P_{tot} (kN)|V_{tot} X (kN)|d_{r} X (mm)|θ X|V_{tot} Y (kN)|d_{r} Y (mm)|θ Y|1/(1−θ)|", "lrrrrrrrrl", new[] { 1.7, 1.2, 1.2, 1.0, 0.8, 1.2, 1.0, 0.8, 0.9, 1.4 }, Theta.AsEnumerable().Reverse().Select(x => new[] { x.Level, N(x.P), N(x.VX), F(x.DrX, "0.0"), F(x.X, "0.000"), N(x.VY), F(x.DrY, "0.0"), F(x.Y, "0.000"), F(StoreyTheta.Factor(x.Worst), "0.00"), Okay(x.Worst <= StoreyTheta.Simple) })));
        var w1 = Theta.MaxBy(x => x.Worst)!; double th = w1.Worst; c.Add(new Verdict(th <= StoreyTheta.Simple, $"θ më i madh {F(th, "0.00")} te {w1.Level}: " + (th <= StoreyTheta.Free ? "nën 0.10, efektet e rendit të dytë nuk merren." : th <= StoreyTheta.Simple ? "mes 0.10 dhe 0.20, forcat sizmike u shumëzuan me 1 / (1 − θ) te katet përkatëse (4.4.2.2(3))." : th <= StoreyTheta.Never ? "mbi 0.20, faktori 1 / (1 − θ) nuk mjafton më: duhet analizë e rendit të dytë ose strukturë më e ngurtë." : "kalon kufirin 0.30 që nuk lejohet në asnjë rast (4.4.2.2(4)): struktura duhet ngurtësuar.")));
    }
    List<StoreyTheta>? _theta; List<StoreyTheta> Theta => _theta ??= ForceDesign.Thetas(_p);

    // ================================================================= 12. Dimensionimi

    /// <summary>Kontrolli i një elementi: rreshtat siç dalin te programi, me normën dhe kufirin.</summary>
    static Table Lines(ElementCheck e, string caption) => Tab(caption, "Kontrolli|Norma|Vlera|Kufiri|", "lllll", new[] { 3.2, 1.7, 1.8, 1.8, 1.2 }, e.Lines.Where(l => !(l.Ok && l.Value == "mungon")).Select(l => new[] { l.Name, l.Ref, l.Value, l.Limit, Okay(l) }));
    static string Pct(double u) => u > 0 ? F(u * 100, "0") + " %" : "–";

    /// <summary>Përmbledhja sipas markës: sa elemente, armimi dhe elementi më i ngarkuar.</summary>
    /// <summary>Përmbledhja e një grupi: një rresht për çdo markë, ose – kur markat janë shumë – një rresht për çdo seksion me të njëjtin armim.</summary>
    void Summary(Chapter c, string caption, List<ElementCheck> l)
    {
        static string State(List<ElementCheck> g) { int bad = g.Count(e => e.Status == Status.Fail), none = g.Count(e => e.Status is not (Status.Ok or Status.Fail)), n = g.Count; return bad > 0 ? $"✗ {bad} nga {n}" : none > 0 ? $"✗ {none} pa armim" : "✓ kalon"; }
        if (l.Select(e => e.Mark).Distinct().Count() > 40)
        {
            var by = l.GroupBy(e => (e.Section, e.Provided)).OrderBy(g => g.Key.Section, NaturalComparer.Instance).ThenByDescending(g => g.Count()).Select(g =>
            {
                var m = g.Select(e => e.Mark.Length > 0 ? e.Mark : e.Where).Distinct().OrderBy(x => x, NaturalComparer.Instance).ToList(); return new[] { g.Key.Section, g.Key.Provided, string.Join(", ", m.Take(3)) + (m.Count > 3 ? $" (+{m.Count - 3})" : ""), $"{g.Count()}", Pct(g.Max(e => e.Shown.U)), State(g.ToList()) };
            }).ToList(); c.Add(Tab(caption + " sipas seksionit dhe armimit", "Seksioni|Armimi|Markat|Nr.|Shfrytëzimi|", "lllrrl", new[] { 1.3, 3.0, 2.2, 0.6, 1.1, 1.4 }, by)); return;
        }
        var rows = l.GroupBy(e => e.Mark.Length > 0 ? e.Mark : e.Where).OrderBy(g => g.Key, NaturalComparer.Instance).Select(g =>
        {
            var worst = g.OrderByDescending(e => e.Status == Status.Fail).ThenByDescending(e => e.Shown.U).First(); string sec = string.Join(", ", g.Select(e => e.Section).Where(s => s.Length > 0).Distinct().Take(2));
            return new[] { g.Key, sec, $"{g.Count()}", worst.Provided, Pct(worst.Shown.U), State(g.ToList()) };
        }).ToList(); c.Add(Tab(caption, "Marka|Seksioni|Nr.|Armimi te më i ngarkuari|Shfrytëzimi|", "llrlrl", new[] { 1.2, 1.4, 0.6, 3.2, 1.2, 1.4 }, rows));
    }
    ElementCheck? Worst(IEnumerable<ElementCheck> l) => l.Where(e => e.HasRebar && e.Lines.Count > 0).OrderByDescending(e => e.Status == Status.Ok).ThenByDescending(e => e.Shown.U).ThenByDescending(e => e.Lines.Count).FirstOrDefault();

    void Design(Chapter c)
    {
        var (nCol, nBeam, nWall) = (Of(Cat.Column), Of(Cat.Beam), Of(Cat.Wall)); List<ElementCheck> Of(Cat k) => _checks.Where(e => e.Cat == k).ToList(); int est = _p.Of(Cat.Beam).Count(e => e.Gravity is not null);
        string src = _f is null ? (est > 0 ? "Pa rezultate analize: armimi i kolonave dhe i mureve del nga kushtet minimale dhe konstruktive të EC2 dhe EC8, ndërsa trarët llogariten nga ngarkesat vertikale (1.35·G + 1.5·Q), pa tërmetin. Forcat duhen marrë para dorëzimit."
                                             : "Pa rezultate analize, armimi del nga kushtet minimale dhe konstruktive të EC2 dhe EC8; forcat duhen marrë para dorëzimit.")
                              : $"Forcat e kolonave{(_f.Walls.Count > 0 ? ", të trarëve dhe të mureve" : " dhe të trarëve")} merren nga MIDAS për çdo kombinim dhe çdo shenjë të tërmetit." + (est > 0 ? $" Për {est} trarë që mungojnë në analizë, vlerat vlerësohen nga ngarkesat vertikale, pa tërmetin." : "");
        c.P($"Çdo element kontrollohet sipas EN 1992-1-1 dhe EN 1998-1 për klasën {_r.Class}. {src} Për çdo grup jepet një element i llogaritur i plotë, pastaj përmbledhja; të gjitha elementet janë te Shtojca B.");
        if (_f is { Slabs.Count: > 0 }) c.P($"Momentet e soletave dhe të radierit merren nga MIDAS për çdo pllakë dhe kombinim dhe bëhen momente projektimi sipas Wood-Armer (EN 1992-1-1, F.1), me mesatare në gjerësi dhe me vlerën te faqja e mbështetjes." + (_r.SlabMidas switch { 1 => "", 2 => " Me rregullin e zgjedhur armimi i tyre del vetëm nga llogaritja e programit.", _ => " Vlen më i madhi mes tyre dhe llogaritjes së programit nga ngarkesat vertikale." }) + (_r.RaftOver > 1 ? $" Te radieri pjesa e tërmetit shumëzohet me {F(_r.RaftOver)} (EN 1998-1, 4.4.2.6(8))." : ""));
        else if (_f is not null) c.Add(new Para($"{(_f.Walls.Count > 0 ? "Soletat dimensionohen" : "Muret dhe soletat dimensionohen")} nga programi me ngarkesat e zonës së tyre dhe me kushtet konstruktive; forcat e tyre nga MIDAS nuk futen ende vetë.", true));
        if (nCol.Count > 0)
        {
            c.H("12.1 Kolonat"); c.P("Kontrollohen përkulja me forcë aksiale në dy drejtime, forca aksiale e normalizuar ν_{d}, prerja nga kapaciteti, ngujimi i zonave kritike dhe armimi minimal e maksimal."); if (Worst(nCol) is { } e) { c.H($"Shembull: {e.Mark}, {e.Where}, {e.Level}", 3); ColumnFigures(c, e); c.Add(Lines(e, $"Kontrolli i kolonës {e.Mark} ({e.Section}, {e.Provided})")); } Summary(c, "Kolonat", nCol);
        }
        if (nBeam.Count > 0) { c.H("12.2 Trarët"); c.P("Kontrollohen përkulja në hapësirë dhe mbi mbështetje, prerja nga kapaciteti, zonat kritike, armimi minimal e maksimal dhe ulja."); if (Worst(nBeam) is { } e) { c.H($"Shembull: {e.Mark}, {e.Where}, {e.Level}", 3); foreach (var id in e.Ids) if (Env(id, 4) is { } g) { c.Add(g); break; } c.Add(Lines(e, $"Kontrolli i traut {e.Mark} ({e.Section}, {e.Provided})")); } Sagging(c, nBeam); Summary(c, "Trarët", nBeam); }
        if (nWall.Count > 0) { c.H("12.3 Muret"); c.P("Kontrollohen armimi vertikal dhe horizontal, elementet skajore me ngujimin e tyre, trashësia dhe forca aksiale." + (_f is { Walls.Count: > 0 } ? $" Me forcat e analizës kontrollohet çdo prerje në këmbë dhe në kokë të katit: përkulja me forcë aksiale në të dy drejtimet, me mbështjellësen e momentit (EN 1998-1, 5.4.2.4(5)), dhe prerja, {(_r.Class == Ductility.DCH ? "e rritur nga kapaciteti i bazës (5.5.2.4.1)" : "e rritur 1.5 herë te kombinimet sizmike (5.4.2.4(7))")}." : "")); if (Worst(nWall) is { } e) { c.H($"Shembull: {e.Mark}, {e.Where}, {e.Level}", 3); c.Add(Lines(e, $"Kontrolli i murit {e.Mark} ({e.Section})")); } Summary(c, "Muret", nWall); }
        var slab = Of(Cat.Slab); if (slab.Count > 0) { c.H("12.4 Soletat"); c.P("Kontrollohen përkulja në hapësirë dhe mbi mbështetje, armimi minimal, hapat e shufrave dhe, te soletat pa trarë, shpimi."); if (Worst(slab) is { } e) { c.H($"Shembull: {(e.Mark + ", " + e.Where).Trim(' ', ',')}, {e.Level}", 3); c.Add(Lines(e, $"Kontrolli i soletës {e.Mark} ({e.Section})")); } Summary(c, "Soletat", slab); }
        var st = Of(Cat.Stair); if (st.Count > 0) { c.H("12.5 Shkallët dhe rampat"); if (Worst(st) is { } e) c.Add(Lines(e, $"Kontrolli i shkallës {e.Mark} ({e.Section})")); Summary(c, "Shkallët dhe rampat", st); }
    }

    /// <summary>Ulja e trarëve (EC2 7.4.3): si llogaritet dhe hapësirat më të ulura, me ngritjen e kallëpit.</summary>
    void Sagging(Chapter c, List<ElementCheck> beams)
    {
        var l = beams.Where(x => x.Sag is not null).OrderByDescending(x => x.Sag!.Mm / x.Sag.Limit).ToList(); if (l.Count == 0) return; int up = l.Count(x => x.Sag!.Camber > 0);
        c.H("Ulja e trarëve", 3); c.P($"Ulja llogaritet nën G + ψ_{{2}}·Q duke integruar kurbaturën mes mbështetjeve, me hekurin e vendosur, plasaritjen, zvarritjen φ = {F(_r.BeamCreep)} dhe tkurrjen {F(_r.BeamShrink)} ‰ (EN 1992-1-1, 7.4.3). Kufiri është L/{F(_r.BeamSagLimit)}; mbështetjet merren pa ulje. " +
            (up > 0 ? $"Te {up} nga {l.Count} hapësira kallëpi ngrihet në mes, siç lejon pika 7.4.1(4)." : $"Asnjë nga {l.Count} hapësirat nuk ka nevojë për ngritje të kallëpit."));
        c.Add(Tab("Trarët me ulje më të madhe", "Trau|Kati|Seksioni|L (m)|Ulja (mm)|Ngritja (mm)|Mbetet (mm)|Kufiri (mm)|Pas mureve (mm)", "lllrrrrrr", new[] { 1.1, 1.7, 1.2, 0.8, 0.9, 1.0, 1.0, 1.0, 1.2 },
            l.Take(Math.Clamp(up, 8, 30)).Select(x => new[] { x.Mark, x.Level, x.Section, F(x.Sag!.L / 1000, "0.00"), F(x.Sag.Mm, "0"), x.Sag.Camber > 0 ? F(x.Sag.Camber, "0") : "–", F(x.Sag.Net, "0"), F(x.Sag.Limit, "0"), x.Sag.AfterLimit > 0 ? $"{F(x.Sag.After, "0")} / {F(x.Sag.AfterLimit, "0")}" : "–" })));
        var late = beams.Where(x => x.Sag is { AfterLimit: > 0 }).ToList(); if (late.Count == 0) return; int over = late.Count(x => !x.Sag!.WallsOk);
        c.P($"Muret ndarëse ndërtohen kur trau mban vetëm peshën vetjake dhe {F(_r.BeamSagDone)} % e zvarritjes ka ndodhur. Ulja që vjen pas tyre krahasohet me kufirin e rekomanduar L/{F(_r.BeamSagWalls)} (7.4.1(5)): " + (over == 0 ? "plotësohet te të gjitha hapësirat." : $"{over} nga {late.Count} hapësira e kalojnë. Atje muret ndarëse bëhen të lehta, me fugë te trau dhe ndërtohen sa më vonë, ose trari bëhet më i lartë."));
        var wk = beams.SelectMany(x => x.Lines).Where(x => x.Name == "Plasaritja e traut").ToList(); if (wk.Count > 0) c.P($"Plasaritja nën të njëjtat ngarkesa (EN 1992-1-1, 7.3.4) nuk duhet të kalojë {F(_r.BeamCrack)} mm: " + (wk.All(x => x.Ok) ? "plotësohet te të gjithë trarët." : $"{wk.Count(x => !x.Ok)} hapësira nuk e plotësojnë."));
    }

    /// <summary>Prerja e kolonës me shufrat e saj dhe kurba N–M me pikat e analizës.</summary>
    void ColumnFigures(Chapter c, ElementCheck e)
    {
        foreach (var s in Columns.Stacks(_p, _r)) foreach (var st in s.Storeys)
        {
            if (!e.Ids.Contains(st.Col.Id)) continue; var bars = Columns.BarsAt(s, st, (st.Z0 + st.Z1) / 2).Select(b => (b.At, b.Dia)).ToList(); if (bars.Count == 0 || st.Sec.Steel is not null) return; double cover = _p.Info.CoverColumn; c.Add(ReportCharts.Column(st.Sec, bars, cover, $"Prerja e kolonës {e.Mark}, {F(st.B / 10, "0.#")} × {F(st.H / 10, "0.#")} cm"));
            if (st.Col.Req?.Forces is not { Count: > 0 } q || ColumnAnalysis.Ensure(st, _r, cover) is not { } an) return; var u = ColumnAnalysis.Utilization(st, _r, cover, bars); if (ReportCharts.Interaction(st.Sec, bars, q, u?.P ?? an.Governing, _r.Of(st.Col)) is { } g) c.Add(g);
            var p = u?.P ?? an.Governing; c.Add(new Facts(new[] { ("N_{Ed} te kombinimet sizmike", $"{N(an.NEd)} kN, ν_{{d}} = {F(an.Nu, "0.00")} (kufiri {F(an.NuMax, "0.00")})"), ("Pika qeverisëse", p is null ? "–" : $"{p.Combo}: N = {N(p.N)} kN, M_{{b}} = {N(p.Mb, 1)} kNm, M_{{h}} = {N(p.Mh, 1)} kNm{(p.Note.Length > 0 ? " (" + p.Note + ")" : "")}"), ("Hollësia λ_{b} / λ_{h}", $"{F(an.LambdaB, "0.0")} / {F(an.LambdaH, "0.0")} (kufijtë {F(an.LimB, "0.0")} / {F(an.LimH, "0.0")})"), ("A_{s} e nevojshme / e vendosur", $"{N(an.AsReq)} / {N(bars.Sum(b => Urim.Area(b.Dia)))} mm²"), ("Kombinimet e provuara", $"{N(an.Combos)}") })); return;
        }
    }

    // ================================================================= 13. Themelet

    void Foundations(Chapter c)
    {
        var l = _checks.Where(e => e.Cat == Cat.Foundation).ToList(); c.P($"{FoundText()} Presioni i lejuar i tokës është {N(_r.SoilAllow)} kPa{(Model.Piles > 0 ? $" dhe aftësia mbajtëse e pilotës {N(_r.PileCapacity)} kN" : "")}.".TrimStart()); if (l.Count == 0) { c.Add(new Todo("projekti nuk ka themele të kontrolluara.")); return; }
        if (Worst(l) is { } e) { c.H($"Shembull: {(e.Mark + ", " + e.Where).Trim(' ', ',')}", 3); c.Add(Lines(e, $"Kontrolli i themelit {e.Mark} ({e.Section})")); } Summary(c, "Themelet", l); var it = Conc.Where(x => x.Group == Quantities.Raft && x.What != ConcreteTakeoff.Lean).GroupBy(x => x.What).ToList();
        if (it.Count > 0) c.Add(Tab("Elementet e themelit", "Elementi|Copë|Betoni (m³)", "lrr", new[] { 3.0, 1, 1.4 }, it.Select(g => new[] { g.Key, $"{g.Select(x => x.Id).Distinct().Count()}", N(g.Sum(x => x.Volume), 1) }))); c.P("Planet e themelit, të pilotave dhe të gropave janë te fletët K-TH; gërmimi dhe mbrojtja e tij, kur ka, te fletët K-GR.");
    }

    // ================================================================= 14. Sasitë

    void Amounts(Chapter c)
    {
        var con = Conc.Where(x => x.What != ConcreteTakeoff.Lean).ToList(); var kg = Steel.GroupBy(q => q.Group).ToDictionary(g => g.Key, g => g.Sum(Kg)); double vol = con.Sum(x => x.Volume), all = kg.Values.Sum(), area = Load.Sum(l => l.Area); c.P("Sasitë vijnë nga trupat 3D të modelit (betoni dhe kallëpi, pa numëruar dy herë vendet ku elementet bashkohen) dhe nga tabelat e hekurit të fletëve. Humbja nga prerja nuk është përfshirë.");
        var rows = Quantities.Order.Where(g => con.Any(x => x.Group == g) || kg.GetValueOrDefault(g) > 0).Select(g => { double v = con.Where(x => x.Group == g).Sum(x => x.Volume), k = kg.GetValueOrDefault(g); return new[] { g, N(v, 1), N(con.Where(x => x.Group == g).Sum(x => x.Formwork)), N(k), v > 0.01 ? N(k / v) : "–" }; }).Append(new[] { "Gjithsej", N(vol, 1), N(con.Sum(x => x.Formwork)), N(all), vol > 0 ? N(all / vol) : "–" }).ToList();
        c.Add(Tab("Betoni, kallëpi dhe hekuri sipas elementeve", "Elementet|Betoni (m³)|Kallëpi (m²)|Hekuri (kg)|kg/m³", "lrrrr", new[] { 2.4, 1.3, 1.3, 1.3, 1 }, rows, rows.Count - 1)); double lean = Conc.Where(x => x.What == ConcreteTakeoff.Lean).Sum(x => x.Volume); if (lean > 0) c.P($"Betoni i varfër {ConcreteTakeoff.LeanClass} nën themele: {N(lean, 1)} m³, veç tabelës."); if (area > 1) c.P($"Për sipërfaqen e soletave {N(area)} m²: {F(vol / area, "0.00")} m³/m² beton dhe {F(all / area, "0.0")} kg/m² hekur.");
        var lv = con.GroupBy(x => (x.Level, x.LevelZ)).OrderBy(g => g.Key.LevelZ).Select(g => new[] { g.Key.Level.Length > 0 ? g.Key.Level : "–", N(g.Sum(x => x.Volume), 1), N(g.Sum(x => x.Formwork)) }).Append(new[] { "Gjithsej", N(vol, 1), N(con.Sum(x => x.Formwork)) }).ToList(); c.Add(Tab("Betoni sipas kateve", "Kati|Betoni (m³)|Kallëpi (m²)", "lrr", new[] { 2.4, 1.3, 1.3 }, lv, lv.Count - 1));
        var dia = Steel.SelectMany(q => q.Sched.Rows).GroupBy(b => b.Dia).OrderBy(g => g.Key).Select(g => (D: g.Key, M: g.Sum(b => b.LengthMm / 1000 * b.PerElement * b.Elements))).ToList(); double kgs = dia.Sum(x => x.M * Urim.KgPerM(x.D)); var dr = dia.Select(x => new[] { "Ø" + F(x.D), N(x.M), F(Urim.KgPerM(x.D), "0.000"), N(x.M * Urim.KgPerM(x.D)), F(x.M * Urim.KgPerM(x.D) / Math.Max(kgs, 1) * 100, "0.0") }).Append(new[] { "Gjithsej", N(dia.Sum(x => x.M)), "", N(kgs), "100.0" }).ToList();
        c.Add(Tab("Hekuri sipas diametrit", "Diametri|Gjatësia (m)|kg/m|Pesha (kg)|%", "lrrrr", new[] { 1.2, 1.4, 1, 1.4, 0.8 }, dr, dr.Count - 1)); if (Math.Abs(kgs - all) > 1) c.Add(new Verdict(false, $"Shuma sipas diametrit ({N(kgs)} kg) nuk del sa shuma sipas elementeve ({N(all)} kg)."));
    }

    // ================================================================= 15. Përfundimi

    void End(Chapter c, ReportDoc d)
    {
        int ok = _checks.Count(e => e.Status == Status.Ok), bad = _checks.Count(e => e.Status == Status.Fail), no = _checks.Count(e => e.Status == Status.NoRebar); c.P($"U kontrolluan {_checks.Count} elemente: {ok} kalojnë, {bad} nuk kalojnë{(no > 0 ? $" dhe {no} janë pa armim" : "")}.");
        c.Add(Tab("Rezultati i kontrollit", "Elementet|Gjithsej|Kalojnë|Nuk kalojnë|Pa armim", "lrrrr", new[] { 2, 1.0, 1, 1.2, 1 }, _checks.GroupBy(e => e.CatName).Select(g => new[] { g.Key, $"{g.Count()}", $"{g.Count(e => e.Status == Status.Ok)}", $"{g.Count(e => e.Status == Status.Fail)}", $"{g.Count(e => e.Status == Status.NoRebar)}" })));
        var fail = _checks.Where(e => e.Status == Status.Fail).ToList(); if (fail.Count > 0) { c.Add(Tab("Elementet që nuk kalojnë", "Elementi|Vendi|Kontrolli që nuk plotësohet|Çfarë duhet", "llll", new[] { 1.4, 1.6, 3, 3 }, fail.Take(60).Select(e => new[] { $"{e.CatName} {e.Mark}", $"{e.Where} {e.Level}".Trim(), string.Join("; ", e.Lines.Where(x => !x.Ok).Take(3).Select(x => $"{x.Name}: {x.Value} ({x.Limit})")), e.Need }))); if (fail.Count > 60) c.P($"… dhe {fail.Count - 60} të tjera, te Shtojca B."); }
        if (_f is null) c.Add(new Verdict(false, "Analiza e plotë mungon: ky raport nuk mund të dorëzohet ende si llogaritje përfundimtare."));
        else
        {
            // çdo gjë që nuk plotësohet, me kapitullin e vet; edhe ajo që nuk u mor nga MIDAS, edhe kur kapitulli i saj nuk del te raporti
            double t = Drift.Select(x => Math.Max(x.X, x.Y)).DefaultIfEmpty(0).Max(), mx = _f.Modes.Sum(m => m.MassX), my = _f.Modes.Sum(m => m.MassY); var why = new List<(string No, string Text)>(); void Not(string no, bool when, string text) { if (when) why.Add((no, text)); }
            Not("12", bad + no > 0, $"{bad + no} elemente duhen rregulluar"); Not("8", Stale is { Known: true, Same: false }, "modeli ndryshoi pas analizës – ridërgo te MIDAS"); Not("8", _f.Balance.Count == 0, "reaksionet nuk u morën nga MIDAS, ekuilibri nuk dihet"); Not("8", _f.Balance.Any(b => !b.Ok), "reaksionet nuk barazojnë ngarkesat");
            Not("9", !Allowed.Ok, Allowed.Text); Not("10", mx <= 0 || my <= 0, "masat modale nuk u morën nga MIDAS"); Not("10", mx > 0 && my > 0 && Math.Min(mx, my) < 90, $"masa modale {F(Math.Min(mx, my), "0.0")} % është nën 90 %"); Not("11", Drift.Count == 0, "zhvendosjet e kateve nuk u morën nga MIDAS"); Not("11", t > _r.DriftLimit + 1e-9, $"zhvendosja e kateve kalon kufirin ({F(t * 100, "0.00")} %)");
            double th = Theta.Select(x => x.Worst).DefaultIfEmpty(0).Max(); Not("11", th > StoreyTheta.Simple, $"efekti P-Δ, θ = {F(th, "0.00")}, kalon 0.20");
            var named = why.Select(x => x.No).ToHashSet(); foreach (var x in d.Chapters.Where(x => !named.Contains(x.No) && x.Blocks.OfType<Verdict>().Any(v => !v.Ok))) why.Add((x.No, "një kontroll nuk plotësohet")); bool all = why.Count == 0;
            c.Add(new Verdict(all, all ? $"Struktura i plotëson kontrollet e bëra për gjendjen kufitare të fundit, për tërmetin dhe për zhvendosjet{(Stale is { Known: false } ? ", me kushtin që modeli të mos ketë ndryshuar pas analizës (nuk dihet)" : "")}." : $"Struktura nuk i plotëson të gjitha kontrollet: {string.Join("; ", why.Select(x => $"{x.Text} (kapitulli {x.No})"))}."));
            var open = d.Chapters.SelectMany(x => x.Blocks.OfType<Verdict>().Where(v => !v.Ok).Select(v => new[] { $"{x.No}. {x.Title}", v.Text })).ToList(); if (open.Count > 0) c.Add(Tab("Kontrollet që nuk plotësohen, sipas kapitullit", "Kapitulli|Çfarë thotë", "ll", new[] { 1.8, 5 }, open));
        }
        c.H("Kërkesat për zbatimin"); foreach (var s in new[] { $"Betoni dhe çeliku sipas kapitullit 3, me certifikata dhe prova për çdo derdhje.", "Shtresa mbrojtëse sigurohet me distancatorë; armimi pranohet me procesverbal para derdhjes.", "Mbivendosjet, stafat e zonave kritike dhe ngujimi te nyjet bëhen siç janë te fletët, pa zëvendësime pa miratimin e konstruktorit.", "Tabani i themelit pranohet nga inxhinieri gjeolog para betonit të varfër.", "Çdo ndryshim i hapjeve, i mureve ose i ngarkesave i kalon konstruktorit para zbatimit." }) c.P("– " + s);
        var miss = d.Chapters.SelectMany(x => x.Missing.Select(m => (x.No, x.Title, M: m))).GroupBy(x => x.M).Select(g => g.First()).ToList(); if (miss.Count > 0) { c.H("Çfarë mbetet për t'u plotësuar"); c.Add(Tab("", "Kapitulli|Çfarë duhet", "ll", new[] { 1.8, 5 }, miss.Select(x => new[] { $"{x.No}. {x.Title}", x.M == NoAnalysis ? "analiza te MIDAS" : x.M }))); }
    }

    // ================================================================= shtojcat

    void Plans(Chapter c)
    {
        c.P("Planet janë zvogëluar për faqen; në shkallën 1:100, me të gjitha kuotat dhe tabelat, janë te fletët K-SP.");
        foreach (var fl in _floors.Where(f => !f.Empty).OrderBy(f => f.Z))
        {
            Vk.Core.Drawing.Drawing? v = null; if (!Guard.Try(_log, $"Raporti, plani {fl.Label}", () => v = PlanSheet.View(_p, fl, 100, _r)) || v is null) continue; var e = v.Extents; if (e.W < 1 || e.H < 1) continue; e = e.Inflate(3); double k = Math.Min(165 / e.W, (e.W > 1.1 * e.H ? 108 : 215) / e.H); c.Add(new Figure(v.Items, e, Math.Min(165, e.W * k), $"Plani i strukturave, {fl.Label}"));
        }
    }

    void AllChecks(Chapter c)
    {
        var rank = _levels.Select((l, i) => (N: PlanTowers.Short(l), i)).Concat(_levels.Select((l, i) => (N: l.Name, i))).GroupBy(x => x.N).ToDictionary(x => x.Key, x => x.First().i); int Order(string s) => rank.GetValueOrDefault(s, 999);
        c.P("Çdo element i kontrolluar, me armimin e vendosur dhe shfrytëzimin më të madh. Elementet me të njëjtën markë, seksion dhe armim janë bashkuar; shfrytëzimi është i atij më të ngarkuar.");
        foreach (var g in _checks.GroupBy(e => e.CatName))
        {
            var rows = g.GroupBy(e => (e.Mark, e.Section, e.Provided, e.Status)).Select(x =>
            {
                var w = x.MaxBy(e => e.Shown.U)!; var at = x.Select(e => e.Where).Distinct().ToList(); var lv = x.Select(e => e.Level).Distinct().OrderBy(Order).ToList(); string where = at.Count > 2 ? $"{w.Where} (+{at.Count - 1})" : string.Join(", ", at);
                // katet njëri pas tjetrit shkruhen si varg; kur mungon ndonjë në mes, me presje
                var run = new List<string>(); for (int i = 0; i < lv.Count;) { int j = i; while (j + 1 < lv.Count && Order(lv[j + 1]) == Order(lv[j]) + 1) j++; run.Add(j > i + 1 ? $"{lv[i]} ÷ {lv[j]}" : j > i ? $"{lv[i]}, {lv[j]}" : lv[i]); i = j + 1; }
                return (Z: lv.Count > 0 ? Order(lv[0]) : 0, R: new[] { x.Key.Mark, where, string.Join(", ", run), x.Key.Section, x.Key.Provided, $"{x.Count()}", Pct(w.Shown.U), w.Status switch { Status.Ok => "✓ kalon", Status.Fail => "✗ nuk kalon", _ => "✗ pa armim" } });
            }).OrderBy(x => x.R[0], NaturalComparer.Instance).ThenBy(x => x.Z).Select(x => x.R).ToList(); c.Add(Tab(g.First().Cat switch { Cat.Column => "Kolonat", Cat.Beam => "Trarët", Cat.Wall => "Muret", Cat.Slab => "Soletat", Cat.Foundation => "Themelet", Cat.Stair => "Shkallët dhe rampat", _ => g.Key }, "Marka|Vendi|Kati|Seksioni|Armimi|Nr.|Shfr.|", "lllllrrl", new[] { 1, 1.5, 1.9, 1.1, 2.8, 0.5, 0.8, 1.4 }, rows));
        }
    }

    Dictionary<string, ElementCheck>? _byId;
    ElementCheck? CheckOf(string id) { if (_byId is null) { _byId = new(); foreach (var e in _checks) foreach (var i in e.Ids) _byId.TryAdd(i, e); } return _byId.GetValueOrDefault(id); }
    string MarkOf(Element e) => CheckOf(e.Id) is { Mark.Length: > 0 } k ? k.Mark : e.Mark.Length > 0 ? e.Mark : e.Id;
    string Name(Element e) { var k = CheckOf(e.Id); return $"{(e.Cat == Cat.Beam ? "trau" : "kolona")} {MarkOf(e)}{(k is null ? "" : $", {k.Where}, {k.Level}")}"; }

    Figure? Env(string id, int comp)
    {
        if (_f is null || _p.Elements.FirstOrDefault(e => e.Id == id) is not { } e || !_f.Members.TryGetValue(id, out var m) || m.S.Length < 2) return null; var (hi, lo) = ForceDesign.Envelope(_f, m, comp, "", e.Cat == Cat.Beam ? ForceDesign.Sagging(_f) : 1); double s0 = m.S.Min(); var at = m.S.Select(s => Math.Abs(s - s0)).ToArray(); var (n, u, t) = comp switch { 0 => ("N", "kN", "Forca aksiale"), 2 => ("V", "kN", "Forca prerëse"), _ => ("M", "kNm", "Momenti përkulës") };
        return ReportCharts.Envelope(at, hi, lo, n, u, $"{t} {n}, {Name(e)}: mbështjellësja e të gjitha kombinimeve", comp == 4 && e.Cat == Cat.Beam);
    }

    void Diagrams(Chapter c)
    {
        if (_f is null) { c.Add(new Todo(NoAnalysis)); return; } c.P("Mbështjellëset e forcave për elementet më të ngarkuara, nga të gjitha kombinimet: vija e kuqe është vlera më e madhe, ajo blu më e vogla. Momenti i trarëve vizatohet nga ana e tërhequr.");
        foreach (var (cat, comp, name, take) in new[] { (Cat.Beam, 4, "Trarët me momentin më të madh", 3), (Cat.Beam, 2, "Trarët me prerjen më të madhe", 2), (Cat.Column, 0, "Kolonat me forcën aksiale më të madhe", 1), (Cat.Column, 4, "Kolonat me momentin më të madh", 2) })
        {
            var l = ForceDesign.Diagrams(_p, comp).Where(d => d.E.Cat == cat).OrderByDescending(d => d.Peak).GroupBy(d => MarkOf(d.E)).Select(g => g.First()).Take(take).ToList(); if (l.Count == 0) continue; c.H(name); foreach (var d in l) c.Add(Env(d.E.Id, comp));
        }
    }

    void Inputs(Chapter c)
    {
        var m = Model; c.P("Të dhënat me të cilat është ndërtuar modeli llogaritës, për kontroll të pavarur."); c.Add(Tab("Materialet", "Emri|E (N/mm²)|E e plasaritur|γ (kN/m³)", "lrrr", new[] { 2, 1.3, 1.4, 1.2 }, m.Materials.Select(x => new[] { x.Class, N(x.E), N(x.E * m.Options.Cracked), F(x.Gamma, "0.0") })));
        if (m.Sections.Count > 0) c.Add(Tab("Seksionet e shufrave", "Nr.|Emri|Forma|b × h (mm)|A (cm²)", "llllr", new[] { 0.7, 2.2, 1.2, 1.6, 1.2 }, m.Sections.Select(s => new[] { $"{s.Id}", s.Name, s.Round ? "rreth" : "drejtkëndësh", s.Round ? "Ø" + F(s.H) : $"{F(s.B)} × {F(s.H)}", N(s.Area / 100) }))); if (m.Thicknesses.Count > 0) c.Add(Tab("Trashësitë e elementeve sipërfaqësore", "Nr.|Emri|t (cm)", "llr", new[] { 0.7, 2.4, 1 }, m.Thicknesses.Select(t => new[] { $"{t.Id}", t.Name, Cm(t.T) })));
        var tot = m.Cases.Where(x => x.Type is not "E").Select(x => (x, T: m.Total(x.Name))).ToList(); c.Add(Tab("Rastet e ngarkimit", "Rasti|Lloji|Përshkrimi", "lll", new double[] { 1, 1, 4 }, tot.Select(x => new[] { x.x.Name, x.x.Type, Sq(x.x.Desc) })));
        if (m.Spectrum.Count > 0) { int s = Math.Max(1, m.Spectrum.Count / 24); c.Add(Tab("Spektri i futur te MIDAS", "T (s)|S_{d} / g|T (s)|S_{d} / g|T (s)|S_{d} / g", "rrrrrr", new double[] { 1, 1, 1, 1, 1, 1 }, m.Spectrum.Where((_, i) => i % s == 0).Chunk(3).Select(k => Enumerable.Range(0, 3).SelectMany(i => i < k.Length ? new[] { F(k[i].T, "0.00"), F(k[i].Sd, "0.0000") } : new[] { "", "" }).ToArray()))); }
    }
}
