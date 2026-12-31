using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Checks;

/// <summary>
/// Forca aksiale dhe skajet e mureve sizmike në zonën kritike (EC8 5.4.3.4.1(2), 5.4.3.4.2(4), (6), (12)). Stafat dhe shufrat
/// lexohen nga armimi i vërtetë i murit (nga programi, me dorë ose nga Revit), jo nga vlerat e projektimit.
/// </summary>
internal sealed class WallEndChecks
{
    readonly VkProject p; readonly Urim r;
    Walls.Result? res;
    readonly Dictionary<string, (WallStack S, int K)> at = new();
    readonly Dictionary<WallStack, WallPlan> plans = new();
    readonly Dictionary<(WallStack, int), List<WallFit>> fits = new();
    List<RebarSet>? verts;

    readonly Walls.Result? given;
    /// <param name="given">Struktura e mureve kur është lexuar tashmë.</param>
    public WallEndChecks(VkProject p, Urim r, Walls.Result? given = null) { this.p = p; this.r = r; this.given = given; }

    Walls.Result Built()
    {
        if (res is not null) return res;
        res = given ?? Walls.Build(p, r, pools: false);
        foreach (var s in res.Stacks)
            for (int k = 0; k < s.Storeys.Count; k++)
                foreach (var e in s.Storeys[k].Els) at.TryAdd(e.Id, (s, k));
        return res;
    }

    /// <summary>Kolonat që muri takon në katin e tij: dy pikat e boshtit te faqet e secilës (aty rrjeta e trupit ndërpritet).</summary>
    public List<(P2 A, P2 B)> Columns(Element w)
    {
        Built(); if (!at.TryGetValue(w.Id, out var a)) return new();
        return a.S.Storeys[a.K].Columns.Select(c => (a.S.At(c.U0), a.S.At(c.U1))).ToList();
    }

    /// <param name="asv">Vertikalet e trupit në të dy faqet (mm²/m), nga kontrolli i rrjetës.</param>
    /// <param name="face">Vertikalet e faqes majtas (+) dhe djathtas (−) të boshtit të elementit; të panjohura: gjysma në secilën.</param>
    /// <param name="ash">Horizontalet në të dy faqet (mm²/m), nga kontrolli i rrjetës.</param>
    public IEnumerable<CheckLine> Of(Element w, double asv, (double P, double M)? face = null, double ash = 0) => Rules(w, asv, face).Concat(Forces(w, ash)).Concat(Lintels(w));

    /// <summary>
    /// Sa shfrytëzohet muri i këtij kati: betoni nga prerja dhe νd (seksioni), N + M dhe horizontalet (hekuri i vendosur). Kur programi i ka provuar të gjitha
    /// diametrat dhe përsëri nuk mjafton, është seksioni ai që mungon. Pas <see cref="Of"/>.
    /// </summary>
    public void Uses(Element w, ElementCheck ec)
    {
        if (!at.TryGetValue(w.Id, out var a) || !plans.TryGetValue(a.S, out var pl)) return;
        if (pl.Seismic && a.S.Kind != WallKind.Basement && pl.Levels.FirstOrDefault(x => x.K == a.K) is { NEd: > 0 } L && p.Results is { Walls.Count: > 0 }) ec.Uses(L.Nu / WallConfinement.NuMax(r.Of(a.S.Els).Class), "νd");
        if (!fits.TryGetValue((a.S, a.K), out var l) || l.Count == 0) return; bool mine = a.S.Els.Any(e => e.Rebar.Count > 0) && !a.S.Els.Any(e => e.Rebar.Any(x => x.Partition.StartsWith(WallDetailer.Tag)));
        foreach (var x in Mine(a.S, w, l))
        {
            if (x.VEd > 0) { ec.Uses(x.VEd / Math.Max(x.VRdMax, 1), "V"); ec.Bars(x.VEd / Math.Max(x.VRds, 1), "V"); }
            if (x.Combo.Length > 0) { ec.Bars(x.Util, "N + M"); if (!x.Bends && !mine) ec.Uses(x.Util, "N + M"); }
        }
    }

    /// <summary>Copat e murit që i takojnë këtij elementi (muri me disa elemente në vijë).</summary>
    static List<WallFit> Mine(WallStack s, Element w, List<WallFit> l)
    {
        double u0 = Math.Min(s.Local(w.P1.XY).X, s.Local(w.P2.XY).X), u1 = Math.Max(s.Local(w.P1.XY).X, s.Local(w.P2.XY).X); var mine = l.Where(x => x.Sec.A < u1 - 1 && x.Sec.B > u0 + 1).ToList(); return mine.Count > 0 ? mine : l;
    }

    /// <summary>Arkitrat mbi hapjet e elementit: përkulja, prerja dhe ankorimi me shufrat e vërteta (EC2 6.1, 6.2.3, 8.4.4; EC8 5.4.2.2, 5.5.3.5).</summary>
    IEnumerable<CheckLine> Lintels(Element w)
    {
        if (!at.TryGetValue(w.Id, out var a) || !plans.TryGetValue(a.S, out var pl) || pl.Levels.FirstOrDefault(x => x.K == a.K) is not { } L) yield break; double u0 = Math.Min(a.S.Local(w.P1.XY).X, a.S.Local(w.P2.XY).X), u1 = Math.Max(a.S.Local(w.P1.XY).X, a.S.Local(w.P2.XY).X);
        var r = this.r.Of(a.S.Els); var bars = L.St.Els.SelectMany(e => e.Rebar).ToList(); var l = pl.Lintels.Where(x => x.K == a.K && x.Beam && (x.O.U0 + x.O.U1) / 2 is var u && u > u0 && u < u1).Select(x => bars.Count > 0 ? LintelDesign.Check(pl, L, x, bars, r) : x).ToList(); if (l.Count == 0) yield break;
        string At(LintelPlan x) => $"mbi {(x.Door ? "derën" : "dritaren")} {x.L / 10:0} cm, h = {x.H / 10:0} cm"; bool quake = pl.Seismic;
        var b = l.MaxBy(x => x.Util)!; yield return new("Arkitra: përkulja", "EC2 6.1", b.Util > 50 ? $"pa shufra ({At(b)})" : $"{100 * b.Util:0}% ({At(b)}; {b.MCombo}: M = {b.MEd:0} kNm{(b.Pull > 0.5 ? $", tërheqje {b.Pull:0} kN" : "")})", $"≤ 100% (MRd = {b.MRd:0} kNm)", b.Bends, "shto shufra ose rrit Ø të arkitrës, ul lartësinë e hapjes ose zmadho trashësinë e murit");
        var s = l.MaxBy(x => x.VEd / Math.Max(1, x.VRds))!; yield return new("Arkitra: stafat", quake ? "EC2 6.2.3, EC8 5.4.2.2, 5.4.2.4(3)" : "EC2 6.2.3", $"VEd = {s.VEd:0} kN ({At(s)}; {s.VFrom}{(Math.Abs(s.Share - 1) > 0.005 ? $"; tërmeti {(s.Share < 1 ? "−" : "+")}{Math.Abs(100 * (s.Share - 1)):0}% nga rishpërndarja mes kateve" : "")})", $"≤ VRd,s = {s.VRds:0} kN", s.Shears, "dendëso stafat e arkitrës ose rrit Ø e tyre");
        var c = l.MaxBy(x => x.VEd / Math.Max(1, x.VRdMax))!; yield return new("Arkitra: betoni", "EC2 6.2.3(3)", $"VEd = {c.VEd:0} kN", $"≤ VRd,max = {c.VRdMax:0} kN", !c.Crushes, "zmadho trashësinë e murit, ul lartësinë e hapjes ose rrit klasën e betonit");
        if (l.Where(x => x.Known).MinBy(x => x.Past - x.PastNeed) is { } e) yield return new("Arkitra: ankorimi", "EC2 8.4.4", $"{e.Past / 10:0} cm përtej hapjes", $"≥ {e.PastNeed / 10:0} cm (Ø{e.Dia})", e.Past >= e.PastNeed * 0.98, "përdor më shumë shufra me Ø më të vogël ose zhvendos hapjen nga skaji i murit");
        foreach (var x in l) if (x.Cross is { } q) { yield return new("Arkitra: diagonalet", "EC8 5.5.3.5(2), (3)", $"trau lidhës i shkurtër (l/h = {x.L / x.H:0.0}) nuk ka diagonale", q.N > 0 ? $"{q.N}Ø{q.Dia} për çdo diagonale (As = {q.As:0} mm²)" : $"As = {q.As:0} mm² për çdo diagonale", false, "vendos diagonalet e modelit MU-06 nga biblioteka, ose bëje hapjen më të ulët që arkitra të përballojë vetë prerjen"); break; }
    }

    /// <summary>
    /// Forcat e MIDAS-it te prerjet e murit (EC2 6.1, 6.2.3; EC8 5.4.2.4): përkulja me forcë normale në të dy drejtimet, prerja te horizontalet dhe te
    /// betoni, me shufrat e vërteta që presin mesin e katit. Pa forca nga analiza nuk ka rreshta.
    /// </summary>
    IEnumerable<CheckLine> Forces(Element w, double ash)
    {
        var res = Built(); if (p.Results is not { Walls.Count: > 0 } f || !at.TryGetValue(w.Id, out var a) || !plans.TryGetValue(a.S, out var pl) || pl.Sections.Count == 0 || pl.Levels.FirstOrDefault(x => x.K == a.K) is not { } L) yield break;
        var st = L.St; var r = this.r.Of(a.S.Els); bool real = st.Els.Any(e => e.Rebar.Count > 0);
        if (!fits.TryGetValue((a.S, a.K), out var l)) fits[(a.S, a.K)] = l = WallStrength.Check(pl, pl.Levels.IndexOf(L), r, f, real ? Verticals(a.S, st) : null, real && ash > 0 ? ash / 1000 : null);
        var mine = Mine(a.S, w, l); if (mine.Count == 0) yield break;
        string At(WallFit x) => (x.Sec.Top ? "koka" : "këmba") + (l.Count(y => y.Sec.Top == x.Sec.Top) > 1 ? $", copa {x.Sec.L / 10:0} cm" : ""); bool quake = pl.Seismic, h = r.Class == Ductility.DCH;
        var b = mine.MaxBy(x => x.Util)!;
        if (b.Combo.Length > 0) yield return new("N dhe M te muri", quake ? "EC2 6.1, EC8 5.4.2.4(5)" : "EC2 6.1", $"{100 * b.Util:0}% ({At(b)}, {b.Combo}: N = {b.N:0} kN, M = {b.M:0} kNm, jashtë rrafshit {b.Mo:0} kNm)", "≤ 100%", b.Bends, "rrit Ø ose gjatësinë e skajit, dendëso vertikalet e trupit, ose zmadho murin");
        var s = mine.MaxBy(x => x.VEd / Math.Max(x.VRds, 1))!; string up = !quake || !s.VCombo.StartsWith("SIZ") ? "" : h ? ", nga kapaciteti" : ", 1.5·V";
        if (s.VEd > 0) yield return new("Prerja e murit: horizontalet", quake ? h ? "EC2 6.2.3, EC8 5.5.3.4.3" : "EC2 6.2.3, EC8 5.4.2.4(7)" : "EC2 6.2.3", $"VEd = {s.VEd:0} kN ({At(s)}, {s.VCombo}{up})", $"≤ VRd,s = {s.VRds:0} kN" + (L.Stub(s.Sec.A, s.Sec.B) ? " (stafat e copës)" : ""), s.Shears, L.Stub(s.Sec.A, s.Sec.B) ? "dendëso stafat e copës pranë derës, ngushto derën ose zmadho trashësinë e murit" : "dendëso horizontalet ose rrit Ø e tyre");
        var c = mine.MaxBy(x => x.VEd / Math.Max(x.VRdMax, 1))!;
        if (c.VEd > 0) yield return new("Prerja e murit: betoni", h ? "EC2 6.2.3(3), EC8 5.5.3.4.2(1)" : "EC2 6.2.3(3)", $"VEd = {c.VEd:0} kN", $"≤ VRd,max = {c.VRdMax:0} kN", !c.Crushes, "zmadho trashësinë ose gjatësinë e murit, ose klasën e betonit");
    }

    /// <summary>Vertikalet e murit, të të dyja faqeve, që presin mesin e katit: u përgjatë murit, v nga mesi i trashësisë.</summary>
    List<(double U, double V, double As)> Verticals(WallStack s, WallStorey st)
    {
        verts ??= Uprights(); double zm = (st.Z0 + st.Z1) / 2; var l = new List<(double, double, double)>();
        foreach (var x in verts.Where(x => x.Curve.Min(q => q.Z) < zm && x.Curve.Max(q => q.Z) > zm))
        {
            int i = Enumerable.Range(1, x.Curve.Count - 1).OrderByDescending(j => Math.Abs(x.Curve[j].Z - x.Curve[j - 1].Z)).First();
            for (int k = 0; k < Math.Max(1, x.Count); k++) { var q = s.Local((x.Curve[i] + x.Offset(k)).XY); if (Math.Abs(q.Y - st.Off) < st.T / 2 && q.X > st.U0 - 600 && q.X < st.U1 + 600) l.Add((q.X, q.Y - st.Off, Urim.Area(x.Dia))); }
        }
        return l;
    }

    List<RebarSet> Uprights() => p.Of(Cat.Wall).SelectMany(o => o.Rebar).Where(x => x.Curve.Count > 1 && x.Curve.Max(q => q.Z) - x.Curve.Min(q => q.Z) > 700).ToList();

    IEnumerable<CheckLine> Rules(Element w, double asv, (double P, double M)? face)
    {
        var res = Built();
        if (!at.TryGetValue(w.Id, out var a)) yield break;
        if (!plans.TryGetValue(a.S, out var pl)) plans[a.S] = pl = WallDetailer.Plan(p, res, a.S, this.r);
        var at0 = a.S.Storeys[a.K]; var r = this.r.Of(a.S.Els);
        if (pl.Basement is { } soil && soil.PartAt(at0.Z0) is { } part)
        {
            // dheu: secila faqe me hekurin e vet, me trashësinë dhe momentin e katit; ana e panjohur = të dyja si faqja më e ngarkuar
            int e = a.S.Soil != 0 ? a.S.Soil : a.S.EarthSide; bool turned = (w.P2.XY - w.P1.XY).Dot(a.S.Dir(a.S.Local((w.P1.XY + w.P2.XY) * 0.5).X)) < 0;
            var (fp, fm) = face ?? (asv / 2, asv / 2); if (turned) (fp, fm) = (fm, fp); var (hOut, hIn) = e > 0 ? (fp, fm) : (fm, fp);
            double sv = pl.VStep(at0), cIn = a.S.Soil == 0 ? pl.CoverOut : pl.CoverIn;
            double nOut = WallDesign.FaceNeed(part.MSupport, part.MSupportQp, part.T, pl.BodyDia(at0, e), sv, pl.CoverOut, pl.Dl, r), nIn = WallDesign.FaceNeed(part.MSpan, part.MSpanQp, part.T, pl.BodyDia(at0, -e), sv, cIn, pl.Dl, r);
            string free = soil.Free > 0 ? $"; muri pa soletë lart, konsol {soil.Free / 1000:0.00} m" : "";
            // betoni i shtypur nuk e mban momentin me asnjë sasi hekuri: thuhet kështu, jo si hekur që mungon
            string Need(double n) => double.IsInfinity(n) ? $"nuk mbahet me t = {Num.Cm(part.T)} cm" : $"{n:0}";
            if (asv > 0)
                yield return new("Shtytja e dheut: vertikalet", "EC2 6.1, 7.3.3", $"nga dheu {hOut:0}, brenda {hIn:0} mm²/m", $"≥ {Need(nOut)} / {Need(nIn)} mm²/m (MEd = {part.MSupport:0} / {part.MSpan:0} kNm/m{free})", hOut >= nOut * 0.98 && hIn >= nIn * 0.98,
                    double.IsInfinity(nOut + nIn) ? "zmadho trashësinë e murit: betoni nuk e mban momentin me asnjë hekur" :
                    free.Length > 0 ? "zmadho trashësinë e murit, vendos soletë ose tra që e mban lart, ose rrit Ø e vertikaleve" : "rrit Ø e vertikaleve të trupit, zvogëlo hapin e tyre ose zmadho trashësinë");
            double vr = WallDesign.SoilShear(at0.T, pl.BodyDia(at0, e), sv, pl.CoverOut, pl.Dl, r);
            yield return new("Shtytja e dheut: prerja", "EC2 6.2.2(1)", $"VEd = {part.VEd:0} kN/m", $"≤ VRd,c = {vr:0} kN/m", part.VEd <= vr * 1.005, "zmadho trashësinë e murit ose klasën e betonit");
            if (soil.MAcross > 0)
            {
                double ah = Urim.Area(pl.HorDia(at0)) * 1000 / pl.HStep(at0), nh = WallDesign.AsBending(soil.MAcross, at0.T - pl.CoverOut - pl.Dl - pl.BodyDia(at0, e) - pl.HorDia(at0) / 2.0, r);
                yield return new("Shtytja e dheut anash: horizontalet", "EC2 6.1", $"{ah:0} mm²/m në çdo faqe", (double.IsInfinity(nh) ? "nuk mbahet me këtë trashësi" : $"≥ {nh:0} mm²/m") + $" (pa soletë {a.S.Across.Max(x => x.L) / 1000:0.0} m, MEd = {soil.MAcross:0} kNm/m)", ah >= nh * 0.98,
                    double.IsInfinity(nh) ? "zmadho trashësinë e murit ose jepi mbështetje lart (soletë, tra, kundërfort)" : "dendëso horizontalet ose rrit Ø e tyre");
            }
        }
        if (a.S.Kind == WallKind.Basement) yield break;
        if (!pl.Seismic || pl.Levels.FirstOrDefault(x => x.K == a.K) is not { } L) yield break;
        double hs = Math.Max(at0.Height - at0.SlabDepth, 0), tMin = WallDesign.MinThickness(hs);
        yield return new("Trashësia e murit", "EC8 5.4.1.2.3(1)", $"{at0.T:0} mm", $"≥ {tMin:0} mm (hs = {hs / 1000:0.00} m)", at0.T >= tMin - 1, "zmadho trashësinë e murit");
        if (L.NEd <= 0) yield break;
        bool h = r.Class == Ductility.DCH; double nu = L.Nu, max = WallConfinement.NuMax(r.Class);
        yield return new("νd i murit", h ? "EC8 5.5.3.4.1(2)" : "EC8 5.4.3.4.1(2)", $"{nu:0.00} (N = {L.NEd:0} kN, {pl.NFrom})", $"≤ {max:0.00}", nu <= max + 0.005,
            "zmadho trashësinë ose gjatësinë e murit, ose klasën e betonit");
        // trashësia e skajit: vetëm ku skaji ngujohet (νd > 0.15); jo te kolona, shtyllëza dhe skaji me krah të madh (bf > hs/15, lf > hs/5: 5.4.3.4.2(7))
        if (L.Critical && nu > WallConfinement.NuFree)
        {
            var thin = L.Piers.Where(q => !L.Stub(q.A, q.B)).SelectMany(q => new[] { (E: q.EA, U: q.A), (E: q.EB, U: q.B) }
                .Where(x => x.E.Kind is not (EndKind.Column or EndKind.Mid) && !(x.E.Other is { } o && o.Storeys.FirstOrDefault(y => y.Z0 < at0.Z1 - 100 && y.Z1 > at0.Z0 + 100) is { } os && os.T > hs / 15 && os.Length > hs / 5))
                .Select(x => { double lw = L.Run(q.A, q.B), lc = L.Zones.Where(z => z.Max > x.U - 150 && z.Min < x.U + 150).Select(z => z.Lc).DefaultIfEmpty(WallDesign.BoundaryLength(lw, at0.T)).Max(); return (Min: WallDesign.BoundaryMinThickness(lc, at0.T, lw, at0.Height), Lc: lc); }))
                .OrderByDescending(x => x.Min).ToList();
            if (thin.Count > 0) yield return new("Trashësia e elementit skajor", "EC8 5.4.3.4.2(10)", $"{at0.T:0} mm", $"≥ {thin[0].Min:0} mm (lc = {thin[0].Lc / 10:0} cm, hs = {at0.Height / 1000:0.00} m)", at0.T >= thin[0].Min - 1, "zmadho trashësinë e murit, ose vendos kolonë ose krah në skajin e tij");
        }
        var bars = a.S.Storeys[a.K].Els.SelectMany(e => e.Rebar).ToList();
        if (!L.Critical || bars.Count == 0) yield break;

        // skaji te një kolonë: elementin skajor e jep kolona; duhet të ketë të paktën sipërfaqen lc·bw që do kishte koloncina
        foreach (var g in L.Piers.SelectMany(q => new[] { q.EA, q.EB }).Where(e => e.Column is not null && (ReferenceEquals(e, L.E0) || ReferenceEquals(e, L.E1))).GroupBy(e => e.Column!.El.Id))
        {
            var col = g.First().Column!; double lc = WallDesign.BoundaryLength(L.Run(g.First().Face - 1, g.First().Face + 1), L.St.T), need = lc * L.St.T, have = Section.Of(col.El).Area;
            yield return new("Kolona si skaj i murit", "EC8 5.4.3.4.2(6)", $"{col.Label}: {have / 100:0} cm²", nu <= WallConfinement.NuFree ? $"νd = {nu:0.00} ≤ 0.15 (lc·bw = {need / 100:0} cm²)" : $"≥ lc·bw = {need / 100:0} cm²",
                nu <= WallConfinement.NuFree || have >= need * 0.98, "zmadho kolonën në skajin e murit");
        }
        const string conf = "Ngujimi i skajeve α·ωwd", rf = "EC8 5.4.3.4.2(4)";
        // muri ndërmjet dy kolonave nuk ka koloncinë të vetën: ngujimin e japin stafat e kolonave
        if (L.Zones.Count == 0 && L.Piers.Count > 0 && L.Piers.All(q => q.EA.Kind == EndKind.Column && q.EB.Kind == EndKind.Column)) yield break;
        if (nu <= WallConfinement.NuFree)
        {
            yield return new(conf, "EC8 5.4.3.4.2(12)", $"νd = {nu:0.00}", "≤ 0.15: mjaftojnë stafat e EC2", true);
            yield break;
        }
        var ends = Ends(pl, L, bars, asv);
        if (ends.Count == 0)
        {
            yield return new(conf, rf, "pa stafa në skaje", $"νd = {nu:0.00} > 0.15", false, "vendos stafa të mbyllura në skajet e murit brenda zonës kritike");
            yield break;
        }
        var c = ends.OrderBy(x => x.C.Alpha * x.C.Omega - x.C.Need).First();
        yield return new(conf, rf, $"{c.C.Alpha * c.C.Omega:0.000} (α = {c.C.Alpha:0.00}, ωwd = {c.C.Omega:0.00}, stafa çdo {c.S / 10:0.#} cm)", $"≥ {Math.Max(0, c.C.Need):0.000}",
            c.C.Alpha * c.C.Omega >= c.C.Need - 0.0005, "dendëso stafat e skajit ose rrit Ø e tyre");
        double om = ends.Min(x => x.C.Omega), omin = c.C.OmegaMin;
        yield return new("ωwd i skajeve", h ? "EC8 5.5.3.4.5(9)" : "EC8 5.4.3.2.2(9)", $"{om:0.000}", $"≥ {omin:0.00}", om >= omin - 0.0005, "dendëso stafat e skajit ose rrit Ø e tyre");
        double far = ends.Max(x => x.Far), lim = Eurocode.MaxRestrainedDistance(r.Class);
        yield return new("Shufrat e skajit të mbajtura", h ? "EC8 5.5.3.4.5(9)" : "EC8 5.4.3.4.2(9)", $"çdo {far / 10:0.#} cm", $"≤ {lim / 10:0} cm", far <= lim + 5, "shto stafë C ose të mbyllur mbi rreshtin e lirë");
        // gjatësia e ngujuar ndaj zonës ku shkërmoqet betoni: vetëm te skajet që nuk e zënë tërë shtyllën
        var len = ends.Where(x => x.AtEnd && !x.Whole).OrderByDescending(x => x.C.LcStrain - x.C.H0).ToList();
        if (len.Count > 0)
            yield return new("Gjatësia e skajit lc", "EC8 5.4.3.4.2(6)", $"{len[0].C.H0 / 10:0} cm", $"≥ {len[0].C.LcStrain / 10:0} cm (xu = {len[0].C.Xu / 10:0} cm)",
                len[0].C.H0 >= len[0].C.LcStrain - 10, "zgjat elementin skajor të murit");
    }

    /// <param name="Far">Largësia më e madhe mes dy shufrave radhazi të mbajtura nga stafat (mm).</param>
    sealed record End(WallConfined C, double S, bool AtEnd, bool Whole, double Far);

    /// <summary>Elementet skajore të gjetura nga stafat e vërteta të katit, brenda zonës kritike.</summary>
    List<End> Ends(WallPlan pl, WallLevel L, List<RebarSet> bars, double asv)
    {
        var s = pl.S; var st = L.St; var l = new List<End>(); var r = this.r.Of(s.Els);
        double z0 = Math.Max(st.Z0, pl.CritBot), z1 = Math.Min(st.Z1, pl.CritTop);
        // stafat e mbyllura horizontale: shtrirja përgjatë murit, gjerësia dhe kuotat e copave
        var hoops = new List<(double A, double B, double W, double Dia, List<double> Z)>();
        foreach (var x in bars.Where(x => (x.Part == WallPart.Hoop || x.Part.Length == 0 && x.Shape == "stafe") && x.Curve.Count >= 4))
        {
            if (x.Curve.Max(q => q.Z) - x.Curve.Min(q => q.Z) > 60 || L.Zones.Any(z => z.Bend is { } b && (x.Curve[0].XY - b.Ring[0]).Len < 5)) continue;
            var q = x.Curve.Select(c => s.Local(c.XY)).ToList();
            double a = q.Min(c => c.X), b = q.Max(c => c.X), w = q.Max(c => c.Y) - q.Min(c => c.Y);
            if (w < st.T / 3 || b - a < 50) continue;
            var zs = Enumerable.Range(0, Math.Max(1, x.Count)).Select(k => x.Curve[0].Z + x.Offset(k).Z).Where(z => z >= z0 - 1 && z <= z1 + 1).ToList();
            if (zs.Count == 0) continue;
            int i = hoops.FindIndex(o => Math.Abs(o.A - a) < 12 && Math.Abs(o.B - b) < 12);
            if (i >= 0) hoops[i].Z.AddRange(zs); else hoops.Add((a, b, w, x.Dia, zs));
        }
        // stafa e thyer te kthesa: për këtë krah punon si drejtkëndësh nga skaji i saj deri te kthesa, edhe kur e mban muri tjetër
        foreach (var z in L.Zones.Where(z => z.Bend is not null))
        {
            var ring = WallBend.Outer(pl, L, z); if (ring.Count == 0) continue;
            var zs = ring.SelectMany(x => Enumerable.Range(0, Math.Max(1, x.Count)).Select(k => x.Curve[0].Z + x.Offset(k).Z)).Where(q => q >= z0 - 1 && q <= z1 + 1).ToList();
            int d = (int)Math.Round(ring[0].Dia); if (zs.Count > 0) hoops.Add((z.Min, z.Max, pl.VHoop(st, 1, d) - pl.VHoop(st, -1, d), d, zs));
        }
        if (hoops.Count == 0) return l;
        // stafat C me dorë brenda një koloncine (një krah përmes trashësisë); ajo e kthesës i takon stafës së thyer
        foreach (var x in bars.Where(x => x.Part == WallPart.Hoop && x.Shape == "C" && x.Curve.Count == 2))
        {
            var a = s.Local(x.Curve[0].XY); var b = s.Local(x.Curve[1].XY); double u = (a.X + b.X) / 2; if (L.Zones.All(z => z.Ties is null || u < z.Min || u > z.Max || z.Knee is { } k && Math.Abs(u - k.U) < 30)) continue;
            var zs = Enumerable.Range(0, Math.Max(1, x.Count)).Select(k => x.Curve[0].Z + x.Offset(k).Z).Where(z => z >= z0 - 1 && z <= z1 + 1).ToList(); if (zs.Count == 0) continue;
            int i = hoops.FindIndex(o => o.A == o.B && Math.Abs(o.A - u) < 12); if (i >= 0) hoops[i].Z.AddRange(zs); else hoops.Add((u, u, st.T, x.Dia, zs));
        }
        verts ??= Uprights();
        double zm = (z0 + z1) / 2;
        var at = new List<(double U, double Dia)>();
        foreach (var x in verts.Where(x => x.Curve.Min(q => q.Z) < zm && x.Curve.Max(q => q.Z) > zm))
        {
            int i = Enumerable.Range(1, x.Curve.Count - 1).OrderByDescending(j => Math.Abs(x.Curve[j].Z - x.Curve[j - 1].Z)).First();
            for (int k = 0; k < Math.Max(1, x.Count); k++)
            {
                var q = s.Local((x.Curve[i] + x.Offset(k)).XY);
                if (q.Y > st.Off && q.Y < st.Off + st.T / 2 && q.X > st.U0 - 600 && q.X < st.U1 + 600) at.Add((q.X, x.Dia));
            }
        }
        double omV = WallConfinement.OmegaV(asv, st.T, r);
        // dritarja brenda koloncinës: aty shufrat janë të prera, largësia nuk matet përmes saj
        bool Holed(double u, double v) => st.Openings.Any(o => o.U0 > u && o.U1 < v && o.Z0 < zm && o.Z1 > zm);
        foreach (var cl in Clusters(hoops))
        {
            double a = cl.Min(h => h.A), b = cl.Max(h => h.B), b0 = cl.Min(h => h.W);
            // hapi më i madh ndërmjet dy stafave të të njëjtit drejtkëndësh
            double sMax = cl.Max(h => { var z = h.Z.Distinct().OrderBy(v => v).ToList(); return z.Count < 2 ? z1 - z0 : z.Zip(z.Skip(1), (u, v) => v - u).Max(); });
            var vs = at.Where(v => v.U > a && v.U < b).ToList();
            if (vs.Count < 2) continue;
            int dst = (int)Math.Round(cl.Min(h => h.Dia)), dv = (int)Math.Round(vs.Max(v => v.Dia));
            var us = vs.Select(v => v.U).OrderBy(u => u).ToList();
            var pier = L.Piers.Where(q => q.B > a && q.A < b).OrderByDescending(q => Math.Min(q.B, b) - Math.Max(q.A, a)).FirstOrDefault();
            double pa = pier.B > pier.A ? pier.A : st.U0, pb = pier.B > pier.A ? pier.B : st.U1;
            var c = WallConfinement.Of(us, cl.Select(h => (h.A, h.B)).ToList(), b0, dst, dv, sMax, L.Nu, L.Stub(pa, pb) ? 0 : omV, st.T, pb - pa, r);
            if (L.St.Columns.Count > 0) c = WallConfinement.Of(us, cl.Select(h => (h.A, h.B)).ToList(), b0, dst, dv, sMax, L.Nu, L.Stub(pa, pb) ? 0 : omV, st.T, L.Run(pa, pb), r);
            // shufrat e murit tjetër (përtej faqes te qoshja, në katrorin e T-së) i mbajnë stafat e tij
            var foreign = L.Zones.SelectMany(z => WallDetailer.Squares(pl, z)).Append((A: double.MinValue, B: L.Ue0)).Append((A: L.Ue1, B: double.MaxValue)).ToList(); double tol = (dv + dst) / 2.0 * Math.Sqrt(2) + 15;
            var held = us.Where(u => cl.Any(h => Math.Abs(h.A - u) <= tol || Math.Abs(h.B - u) <= tol) || foreign.Any(f => u > f.A && u < f.B)).ToList();
            l.Add(new End(c, sMax, a < pa + 150 || b > pb - 150, a < pa + 150 && b > pb - 150, held.Zip(held.Skip(1), (u, v) => Holed(u, v) ? 0 : v - u).DefaultIfEmpty(0).Max()));
        }
        return l;
    }

    static IEnumerable<List<(double A, double B, double W, double Dia, List<double> Z)>> Clusters(List<(double A, double B, double W, double Dia, List<double> Z)> hoops)
    {
        List<(double A, double B, double W, double Dia, List<double> Z)>? cur = null; double end = 0;
        foreach (var h in hoops.OrderBy(h => h.A))
        {
            if (cur is not null && h.A < end) { cur.Add(h); end = Math.Max(end, h.B); continue; }
            if (cur is not null) yield return cur;
            cur = new() { h }; end = h.B;
        }
        if (cur is not null) yield return cur;
    }
}
