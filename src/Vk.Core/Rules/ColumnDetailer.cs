using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Gjeneron armimin 3D të kolonave sipas EC2/EC8 dhe mënyrës së ndërtimit në Shqipëri, kur burimi nuk ka armim
/// (p.sh. vetëm MIDAS me As,nev). Kolonat që kanë armim nga Revit/dora nuk preken (vetëm kontrollohen).
/// Çdo formë prerjeje (docs/KOLONAT_MODELET.md): drejtkëndësh, rreth, ovale, poligon, L/T/+.
///  - shufrat gjatësore për kat, me kthesë 1:6 dhe mbivendosje l0 = α6·lb,rqd (EC2 8.7.3) mbi soletë;
///  - reduktim i faqes ≤ 75 mm: shufra kthehet brenda katit sipër; &gt; 75 mm ose ndryshim forme: shufra poshtë
///    mbyllet me kthim në nyje dhe kati sipër merr ankera të veçantë (l0 poshtë + l0 sipër, ose këmbë në soletë);
///  - kati i parë fillon në themel me këmbë; kati i fundit mbyllet me kthim në soletë (ankorimi EC2 8.4.4);
///  - stafat Ø8 të mbyllura (grep 135°/10Ø; rrethi me mbivendosje), dy shufra përballë: stafë e hapur C, zonat lcr (EC8) dhe ωwd;
///  - asnjë shufër më e gjatë se 12 m.
/// </summary>
public static class ColumnDetailer
{
    /// <summary>EC2 9.5.3 / ACI: zhvendosja maksimale e faqes që kalohet me kthesë (mm).</summary>
    public const double MaxCrankOffset = 75;

    public const string Kind = "kolonë";

    /// <param name="onlyAt">
    /// Vetëm kolona në këtë vend (redaktori live dhe dritarja: kolonat e tjera nuk ndryshojnë, kështu që nuk rillogariten).
    /// </param>
    public static int Run(VkProject p, Urim r, List<string> log, ManualFile? manual = null, P2? onlyAt = null)
    {
        int done = 0;
        r = r.For(p.Info);
        var cover = p.Info.CoverColumn;
        // seksionet e ndryshuara në plugin dhe analiza nga forcat e MIDAS-it (As,nev, NEd) para armimit
        ColumnAnalysis.ApplySections(p, manual, r);
        ColumnAnalysis.EnsureAll(p, r);
        static bool At(ColumnStack s, P2? q) => q is not { } a || (s.At - a).Len < 1;
        // rigjenerim i pastër: hiq armimin e krijuar më parë nga pluginu (auto/dorë), jo atë të Revit-it
        var cols = onlyAt is null ? p.Of(Cat.Column)
                 : Columns.Stacks(p, r).Where(s => At(s, onlyAt)).SelectMany(s => s.Storeys).Select(t => t.Col).Distinct().ToList();
        foreach (var c in cols) c.Rebar.RemoveAll(x => x.Origin is "auto" or "dore");
        var laid = new List<ColumnTypes.Own>(); var stacks = Columns.Stacks(p, r); var hand = new List<ColumnStack>();
        ColumnTypes.Share? Shared(ColumnStack s) => p.ColumnShare.GetValueOrDefault(ColumnTypes.Key(s)) is { } sh && sh.Fits(s) ? sh : null;
        foreach (var s in stacks.Where(s => At(s, onlyAt)))
        {
            // një kolonë e vetme (redaktori) mban armimin e përbashkët të tipit; ndryshimet me dorë vihen mbi të
            if (onlyAt is not null) { if (Lay(s, Shared(s), log)) done++; continue; }
            // kolona me ndryshime me dorë: së pari siç e armon programi (merr tipin e vet), pastaj vetëm ndryshimet
            bool own = manual is not null && s.Storeys.Any(st => Spec(manual, p, s, st) is not null);
            if (Lay(s, null, own ? new() : log, auto: own)) { done++; if (own) hand.Add(s); } else if (own) Lay(s, null, log);
        }
        if (onlyAt is null && ColumnTypes.Run(p, r, laid, (s, bars, i) => Shear(s, i, r.Of(s.Storeys[i].Col), bars).V, (s, sh) => Lay(s, sh, new(), auto: true)) is > 0 and var alike)
            log.Add($"Kolonat: {alike} kolona me gjeometri të njëjtë morën armimin e përbashkët të tipit të tyre (hekuri i grupit deri {Num.F(r.ColumnAlike)}% më shumë).");
        foreach (var s in hand) Lay(s, Shared(s), log);
        return done;

        // prerja e projektimit në çdo drejtim: nga kapaciteti, ose nga analiza kur është më e madhe; nyjet lart e poshtë dhe trarët në mes të lartësisë
        (List<(double V, P2 U)> V, bool Cap) Shear(ColumnStack s, int i, Urim ri, SectionBars[] bars)
        {
            int n = s.Storeys.Count; var st = s.Storeys[i];
            var top = Capacity.JointBeams(p, s, st, ri);
            var bot = i > 0 ? Capacity.JointBeams(p, s, s.Storeys[i - 1], ri) : null;
            IReadOnlyList<(P2 At, double Dia)>? BarsOf(int j) => j >= 0 && j < n && bars[j] is { } bj ? bj.Bars : null;
            var mid = Capacity.MidJoints(p, st, ri);
            var vEd = Capacity.Dirs(s, mid.Select(m => m.Beams).Concat(new[] { top, bot }).ToArray()).Select(q => (V: Capacity.VEd(s, i, q.D, ri, BarsOf, top, bot, mid), U: Capacity.ToLocal(s, q.D))).ToList();
            bool cap = true;
            if (st.Col.Req?.Analysis is { } an) { cap = Math.Max(an.VEdB, an.VEdH) <= vEd.Max(q => q.V); vEd[0] = (Math.Max(vEd[0].V, an.VEdB), vEd[0].U); vEd[1] = (Math.Max(vEd[1].V, an.VEdH), vEd[1].U); }
            return (vEd, cap);
        }

        bool Lay(ColumnStack s, ColumnTypes.Share? share, List<string> log, bool auto = false)
        {
        if (share is not null || hand.Contains(s)) foreach (var st in s.Storeys) st.Col.Rebar.RemoveAll(x => x.Origin is "auto" or "dore");
        var had = s.Storeys.Select(st => st.Col.Rebar.Count).ToArray();
        try
        {
            if (s.Storeys.Any(st => st.Col.Rebar.Count > 0))
            {
                if (manual is not null && s.Storeys.Any(st => Spec(manual, p, s, st) is not null))
                    log.Add($"Kolona te {s.Where} ka armim nga Revit – hekuri me dorë nuk u zbatua (ndryshoje në Revit).");
                return false;   // ka armim (Revit): mos e prek, vetëm kontrollohet
            }
            var n = s.Storeys.Count;
            var bars = new SectionBars[n];
            var specs = s.Storeys.Select(st => manual is null || auto ? null : Spec(manual, p, s, st)).ToArray();
            // opsionet me dorë të kolonës (forma e stafave për kat; këmba dhe maja për gjithë kolonën)
            string foot = specs.FirstOrDefault(x => x is { Foot.Length: > 0 })?.Foot ?? "";
            string topMode = specs.LastOrDefault(x => x is { Top.Length: > 0 })?.Top ?? "";
            var rr = new Urim[n];
            for (int i = 0; i < n; i++) rr[i] = Override(r.Of(s.Storeys[i].Col), specs[i], foot, topMode);
            static bool LongManual(ManualSpec? x) => x is { Long.Length: > 0 } or { Bars.Length: > 0 };
            var own = s.Storeys.Select(st => st.Col.Req).ToArray(); var ris = new Urim[n];
            void Asked(Requirement?[] q) { for (int i = 0; i < n; i++) s.Storeys[i].Col.Req = q[i]; }
            // kolonat e tipit, secila me kërkesat e veta: ndryshimi "për gjithë tipin" nxjerr te të gjitha të njëjtin armim
            T Kin<T>(Func<List<ColumnStack>, T> of) { Asked(own); try { return of(stacks.Where(x => share!.Of.Contains(ColumnTypes.Key(x)) && x.Storeys.Count == n).ToList()); } finally { Asked(share!.Req); } }
            try
            {
            if (share is not null) Asked(share.Req);
            // nga lart poshtë: kati poshtë ka të paktën aq hekur sa kati sipër
            for (int i = n - 1; i >= 0; i--)
            {
                var st = s.Storeys[i];
                var ri0 = rr[i];
                // te "Armimi": shufrat një nga një mbi të njëjtën prerje; kontrolli i vlerëson, programi nuk i ndryshon
                if (specs[i] is { Bars.Length: > 0 } hs && ColumnHand.Dots(hs.Bars) is not null && st.Sec.Steel is null)
                { bars[i] = ColumnHand.Apply(st.Sec, SectionDesign.Design(st.Sec, 0, cover, ri0), hs.Bars, "", cover, ri0); continue; }
                if (specs[i] is { Long.Length: > 0 } sp)
                {
                    var mb = FromSpec(st.Sec, sp.Long, cover, ri0);
                    if (mb is not null) { bars[i] = mb; continue; }
                    log.Add($"VKHEKUR: '{sp.Long}' nuk kuptohet (shembull: 12Ø20 ose 4x3Ø20) – u përdorën rregullat.");
                }
                // armimi i tipit mbetet, përveç kur kati sipër mori me dorë shufra që ky s'i mban
                if (share is not null && (i == n - 1 || ReferenceEquals(bars[i + 1], share.Bars[i + 1]) || bars[i + 1].Count <= share.Bars[i].Count && bars[i + 1].MaxDia <= share.Bars[i].Dia))
                { bars[i] = share.Bars[i]; continue; }
                double req = st.Col.Req?.AsLong ?? 0;
                bars[i] = i < n - 1 && SameSection(st, s.Storeys[i + 1])
                    ? Continue(st.Sec, bars[i + 1], req, cover, ri0)
                    : SectionDesign.Design(st.Sec, req, cover, ri0);
                if (!LongManual(specs[i]) && own[i]?.Analysis is not null) bars[i] = Strength(st, bars[i], req, cover, ri0);
                bool canUp = i < n - 1 && !LongManual(specs[i + 1]); int at = i;
                if (!LongManual(specs[i]) && share is null) bars[i] = StrongColumn(p, s, i, bars, cover, ri0, log, canUp);
                else if (!LongManual(specs[i])) Kin(k => { foreach (var x in k) bars[at] = StrongColumn(p, x, at, bars, cover, ri0, log, canUp); return true; });
                if (i < n - 1 && !LongManual(specs[i])) bars[i] = Under(st, bars[i], bars[i + 1], cover, ri0);
                if (st.Col.Req is { AsLong: > 0 } q && bars[i].As < q.AsLong)
                    log.Add($"Kolona te {s.Where}: {st.BaseName} As,nev={q.AsLong:0} > As,vend={bars[i].As:0} mm² (seksion i vogël).");
                if (bars[i].As > r.RhoMaxColumn * st.Sec.Area)
                    log.Add($"Kolona te {s.Where}: {st.BaseName} ρ={100 * bars[i].As / st.Sec.Area:0.0}% > {100 * r.RhoMaxColumn:0}% – rrit seksionin.");
            }
            // stafat e vizatuara me dorë, pasi janë zgjedhur shufrat e të gjitha kateve
            for (int i = 0; i < n; i++)
                if (specs[i] is { Hoops.Length: > 0 } hh)
                    bars[i] = ColumnHand.Apply(s.Storeys[i].Sec, bars[i], "", hh.Hoops, cover, rr[i], m => log.Add($"Kolona te {s.Where} {s.Storeys[i].BaseName}: {m}."));
            // 1) vertikalet e të gjitha kateve (kthesat, ankerat), 2) Objekti D: copat e zhvendosura, 3) stafat (me mbivendosjet)
            var stirrs = new (int Dia, double SCrit, double SNormal)?[n];
            var cranks = new (double Fu, double Fv)[n];
            for (int i = 0; i < n; i++)
            {
                stirrs[i] = specs[i] is { Stirrups.Length: > 0 } sp ? ManualSpec.ParseStirrups(sp.Stirrups) : null;
                if (specs[i] is { Stirrups.Length: > 0 } sp2 && stirrs[i] is null)
                    log.Add($"VKHEKUR: '{sp2.Stirrups}' nuk kuptohet (shembull: Ø8/10/15) – u përdorën rregullat.");
                ris[i] = stirrs[i] is { } t && t.Dia != r.StirrupDia ? rr[i].WithStirrup(t.Dia) : rr[i];
                // mbivendosja mbi soletën e katit sipër (l0 me dorë te ai kat, në Ø)
                double? lap = i < n - 1 && specs[i + 1] is { LapDia: > 0 } su ? Num.Up(su.LapDia * Math.Max(bars[i].MaxDia, bars[i + 1].MaxDia), 10) : null;
                cranks[i] = LongBars(s, i, bars, cover, ris[i], log, lap);
            }
            if (r.ColumnVertStagger && specs.All(x => x is null || x.Long.Length == 0 && x.Bars.Length == 0 && x.Stirrups.Length == 0 && x.LapDia <= 0)) Stagger(s, cranks, r, log);
            for (int i = 0; i < n; i++)
            {
                var st = s.Storeys[i];
                var ri = ris[i];
                var (vEd, cap) = share is null ? Shear(s, i, ri, bars) : (TypeShear(i, ri), true);
                bool spiral = IsSpiral(st, r, specs[i]?.Stirrups);
                Stirrups(p, s, st, bars[i], cover, ri, log, stirrs[i], cranks[i], vEd, cap, spiral, specs[i]?.SLap ?? 0, specs[i]?.STop ?? 0, specs[i]?.ZoneBot ?? 0, specs[i]?.ZoneTop ?? 0);
                if (st.Capital is { HasHead: true }) CapitalBars(s, st, bars[i], cover, ri, log);
                for (int j = 0; j < st.Col.Corbels.Count; j++) CorbelBars(s, st, bars[i], cover, ri, log, st.Col.Corbels[j], j);
            }
            }
            finally { if (share is not null) Asked(own); }
            // prerja nga të gjitha kolonat e tipit; me shufra të ndryshuara me dorë (këtu ose te katet ngjitur) kapaciteti llogaritet sërish
            List<(double V, P2 U)> TypeShear(int i, Urim ri)
            {
                if (Enumerable.Range(Math.Max(0, i - 1), Math.Min(n - 1, i + 1) - Math.Max(0, i - 1) + 1).All(k => ReferenceEquals(bars[k], share!.Bars[k]))) return share!.Shear[i];
                return Kin(k => k.SelectMany(x => Shear(x, i, ri, bars).V).ToList());
            }
            // origjina sipas katit ku është hekuri (edhe ankerat dhe copat që shtohen te kati sipër)
            for (int i = 0; i < n; i++)
                foreach (var x in s.Storeys[i].Col.Rebar.Where(x => x.Origin.Length == 0)) x.Origin = specs[i] is null ? "auto" : "dore";
            // zgjedhjet për redaktorin live (me formatin e VKHEKUR; stafat i lexon redaktori nga zonat e vendosura)
            for (int i = 0; i < n; i++)
            {
                var st = s.Storeys[i];
                var ch = new Dictionary<string, string>
                {
                    ["gjatësor"] = bars[i].Grid is { } gb ? $"{gb.Nx}x{gb.Ny}Ø{gb.Dia}" : bars[i].Text,
                };
                if (bars[i].Hand) ch["shufrat"] = ColumnHand.Write(ColumnHand.DotsOf(st.Sec, bars[i], cover, ris[i].StirrupDia));
                p.Chosen[Kind + ":" + st.Col.Id] = ch;
            }
            if (share is null && onlyAt is null && specs.All(x => x is null) && s.Storeys.All(st => st.Col.Req is not { Analysis.Fits: false })) laid.Add(new(s, bars));
            return true;
        }
        catch (Exception ex)
        {
            // një kolonë me të dhëna të çuditshme nuk ndal armimin e të tjerave
            // hiq vetëm atë që u shtua tani (armimi i Revit-it mbetet)
            for (int i = 0; i < s.Storeys.Count; i++)
            {
                var rb = s.Storeys[i].Col.Rebar;
                if (rb.Count > had[i]) rb.RemoveRange(had[i], rb.Count - had[i]);
            }
            log.Add($"GABIM te kolona {s.Storeys[0].Col.Mark} ({s.Where}): {ex.GetType().Name}: {ex.Message} – u kalua.");
            return false;
        }
        }
    }

    /// <summary>
    /// Shufrat e zgjedhura plotësojnë analizën biaksiale me forcat e MIDAS-it (shpërndarja e vërtetë, jo ajo e referencës):
    /// përndryshe rritet As,nev me shfrytëzimin dhe zgjidhet sërish (deri 4 herë).
    /// </summary>
    static SectionBars Strength(Storey st, SectionBars b, double req, double cover, Urim r)
    {
        for (int k = 0; k < 4; k++)
        {
            var u = ColumnAnalysis.Utilization(st, r, cover, b.Bars.ToList());
            if (u is not { } uu || uu.U <= 1 + 1e-3) return b;
            req = Math.Max(Math.Max(req, b.As) * Math.Min(uu.U, 2) * 1.02, b.As + Urim.Area(b.Dia));
            var nb = SectionDesign.Design(st.Sec, req, cover, r);
            if (nb.As <= b.As + 1) return b;
            b = nb;
        }
        return b;
    }

    /// <summary>Rregullat e një kati me opsionet me dorë (forma e stafave, këmba, maja).</summary>
    static Urim Override(Urim r, ManualSpec? sp, string foot, string top)
    {
        string ties = sp?.Ties ?? "";
        int lb = sp?.LegsB ?? 0, lh = sp?.LegsH ?? 0;
        if (ties.Length == 0 && foot.Length == 0 && top.Length == 0 && lb == 0 && lh == 0) return r;
        var c = r.Copy();
        if (ties.Length > 0) c.ColumnTies = ties;
        if (lb > 0) c.ColumnLegsB = lb;
        if (lh > 0) c.ColumnLegsH = lh;
        if (foot.Length > 0) c.ColumnFoot = foot;
        if (top.Length > 0) c.ColumnTop = top;
        return c;
    }

    static ManualSpec? Spec(ManualFile m, VkProject p, ColumnStack s, Storey st) =>
        m.For(Columns.BaseMark(st.Col.Mark), s.Where, st.BaseName);

    /// <summary>E njëjta prerje në të njëjtin vend (forma, përmasat, ekscentriciteti).</summary>
    public static bool SameSection(Storey a, Storey b) => a.Sec.Key == b.Sec.Key;

    /// <summary>Hekuri me dorë: "12Ø20" / "4x3Ø20" (drejtkëndësh) ose "16Ø20" për çdo formë.</summary>
    public static SectionBars? FromSpec(Section sec, string spec, double cover, Urim r)
    {
        if (sec.IsRect && sec.Steel is null)
        {
            var g = ManualSpec.ParseLong(spec, sec.B, sec.H);
            return g is null ? null : SectionDesign.FromGrid(sec, g, cover, r);
        }
        return ManualSpec.ParseCount(spec) is { } c ? SectionDesign.WithCount(sec, c.Dia, c.N, cover, r) : null;
    }

    /// <summary>
    /// Kati poshtë me të njëjtën prerje: mban të njëjtën paraqitje (çdo shufër sipër ka shoqen poshtë) dhe rrit Ø
    /// derisa As ≥ As,nev; kur nuk mjafton, shton shufra.
    /// </summary>
    internal static SectionBars Continue(Section sec, SectionBars up, double req, double cover, Urim r)
    {
        double need = Math.Max(Math.Max(req, up.As), r.RhoMinColumn * sec.Area);
        foreach (var d in r.ColumnDia.Concat(r.ColumnDiaExtra).Where(d => d >= up.Dia).Distinct().OrderBy(d => d))
        {
            var c = up.Grid is { } g ? SectionDesign.FromGrid(sec, g with { Dia = d }, cover, r) : SectionDesign.WithCount(sec, d, up.Count, cover, r);
            if (c is null || c.Count != up.Count || c.As < need - 1e-6 || !Fits(c, r)) continue;
            return c;
        }
        var res = SectionDesign.Design(sec, need, cover, r, up.Dia);
        return res.As >= up.As - 1e-6 ? res : up;
    }

    /// <summary>
    /// Ku ndryshon seksioni, kati poshtë s'ka shufra më të holla se sipër: te këmba e katit sipër prerjen e kalojnë vetëm shufrat që vijnë nga poshtë
    /// (secila e lidhur me shoqen e saj), ndaj 10Ø18 poshtë nuk mbajnë 10Ø20 sipër.
    /// </summary>
    internal static SectionBars Under(Storey st, SectionBars b, SectionBars up, double cover, Urim r)
    {
        if (up.Dia <= b.Dia || st.Sec.Steel is not null || b.Hand || up.Hand) return b;
        var c = SectionDesign.Design(st.Sec, b.As, cover, r, up.Dia);
        return c.Dia >= up.Dia && c.As >= b.As - 1e-6 && c.As <= r.RhoMaxColumn * st.Sec.Area && Fits(c, r) ? c : b;
    }

    static bool Fits(SectionBars b, Urim r)
    {
        double cm = Math.Max(b.Dia, r.MinClearSpacing);
        for (int i = 0; i < b.Pos.Count; i++)
            for (int j = i + 1; j < b.Pos.Count; j++)
                if ((b.Pos[i] - b.Pos[j]).Len - b.Dia < cm - 1) return false;
        return true;
    }

    /// <summary>Si vazhdon shufra e katit poshtë në katin sipër.</summary>
    public sealed record Continuation(P2 Pos, P2 Inward, P2 Crank, bool Stop, double Shift) { public int Dia { get; init; } }

    /// <summary>
    /// Për çdo shufër poshtë: kthesa (zhvendosja deri pranë shufrës sipër, brenda prerjes sipër) ose ndalimi në nyje
    /// kur faqja zhvendoset &gt; 75 mm (EC2 9.5.3, ACI 318 10.7.4: atëherë ankera të veçantë).
    /// </summary>
    public static List<Continuation> Cranks(Section lo, SectionBars lb, Section? up, SectionBars? ub, double cover, Urim r)
    {
        var res = new List<Continuation>();
        int dst = r.StirrupDia;
        var prefer = new P2(0, 1);
        if (up is null || ub is null)
        {
            for (int k = 0; k < lb.Count; k++) res.Add(new(lb.Pos[k], lo.InwardNormal(lb.Pos[k], prefer), default, true, 0) { Dia = lb.DiaOf(k) });
            return res;
        }
        var lines = new Dictionary<int, List<List<P2>>>();
        List<List<P2>> Line(int x) => lines.TryGetValue(x, out var l) ? l : lines[x] = up.BarLines(cover + dst + x / 2.0);
        bool sameShape = lo.Kind == up.Kind && (lo.Kind != ShapeKind.Ortho || lo.Name == up.Name);
        // prerja me dorë: çdo shufër poshtë shkon te shoqja më e afërt sipër (secila një herë), deri 75 mm larg
        var mate = new Dictionary<int, int>();
        if (lb.Hand || ub.Hand)
            foreach (var (a, b, _) in Enumerable.Range(0, lb.Count).SelectMany(a => Enumerable.Range(0, ub.Count).Select(b => (a, b, Len: (lb.Pos[a] - ub.Pos[b]).Len)))
                                                .Where(x => x.Len <= MaxCrankOffset).OrderBy(x => x.Len))
                if (!mate.ContainsKey(a) && !mate.ContainsValue(b)) mate[a] = b;
        for (int k = 0; k < lb.Count; k++)
        {
            var p = lb.Pos[k]; int d = lb.DiaOf(k);
            int nb = mate.TryGetValue(k, out var mk) ? ub.DiaOf(mk) : ub.Each is null ? ub.Dia : ub.DiaOf(Enumerable.Range(0, ub.Count).OrderBy(j => (ub.Pos[j] - p).Len).First());
            var line2 = Line(nb);           // vija(t) e qendrave të shufrave sipër (+ rreth vrimave)
            var line2d = Line(d);           // e njëjta me Ø e poshtme (zhvendosja e faqes)
            var n1 = lo.InwardNormal(p, prefer);
            var q = mate.ContainsKey(k) ? ub.Pos[mk] : Section.Nearest(line2, p);
            bool inside = up.Contains(p) && Section.Within(line2d, p);
            double shift = (Section.Nearest(line2d, p) - p).Len;
            var n2 = up.InwardNormal(q, prefer);
            var t = q + n2 * ((d + nb) / 2.0);
            // ndalim: zhvendosje e madhe, shufra mbetet në mes të prerjes sipër (kolona zmadhohet), ose forma ndryshon
            bool stop = shift > MaxCrankOffset || (inside && shift > 5) || (!sameShape && shift > 5);
            res.Add(new(p, n1, stop ? default : t - p, stop, shift) { Dia = d });
        }
        return res;
    }

    /// <summary>Grupet e shufrave të njëjta: e njëjta kthesë, në një vijë me hap të njëjtë (bashkësi Revit/AutoCAD).</summary>
    static List<(int First, int Count, P2 Step)> Runs(Section sec, List<Continuation> cs)
    {
        var order = Enumerable.Range(0, cs.Count).OrderBy(k => sec.PerimeterParam(cs[k].Pos)).ToList();
        var runs = new List<(int First, int Count, P2 Step, int Last)>();
        foreach (var k in order)
        {
            var c = cs[k];
            if (runs.Count > 0)
            {
                var (f, n, step, last) = runs[^1];
                var a = cs[last]; var fst = cs[f];
                var dv = c.Pos - a.Pos;
                bool same = a.Stop == c.Stop && a.Dia == c.Dia && (a.Crank - c.Crank).Len < 1 && a.Inward.Dot(c.Inward) > 0.999
                            && Math.Abs(dv.Unit.Dot(a.Inward)) < 0.01;
                bool even = n == 1 ? dv.Len <= 1000 : (dv - step).Len < 2;
                if (same && even) { runs[^1] = (f, n + 1, n == 1 ? dv : step, k); continue; }
            }
            runs.Add((k, 1, default, k));
        }
        return runs.Select(x => (x.First, x.Count, x.Step)).ToList();
    }

    /// <summary>Sa larg shkon betoni i modelit nga pika (lokale) në një drejtim (mm); pa fund kur te kjo kuotë modeli s'ka themel a soletë.</summary>
    static double Room(ColumnStack s, P2 p0, P2 dir, double z, double most)
    {
        var at = s.Global(p0.X, p0.Y, z).XY; if (s.Model is not { } m) return most;
        var c = Concrete.Near(m, at, most + 500, z - 50, z + 50); return c.Has(at, z) ? c.Room(at, z, s.GlobalDir(dir.X, dir.Y, 0).XY.Unit, most) : most;
    }

    /// <summary>Kthen forcën tërthore të kthesave (Fu, Fv) kur kthesa e poshtme bie nën soletë/tra.</summary>
    static (double Fu, double Fv) LongBars(ColumnStack s, int i, SectionBars[] bars, double cover, Urim r, List<string> log, double? lapOverride = null)
    {
        var st = s.Storeys[i];
        var b = bars[i];
        int dMax = b.MaxDia;
        bool first = i == 0, last = i == s.Storeys.Count - 1;
        double zStart = first ? s.FoundBot + 50 : st.Z0;           // themeli: mbi shtresën mbrojtëse
        // mbi tra transferues: këmba mbi hekurin poshtë të traut (stafa + Ø më i madh i traut), përgjatë aksit të traut,
        // që të mbetet brenda stafave të tij
        P2? beamU = null;
        if (first && s.OnTransferBeam && s.Foundation is { } tb)
        {
            zStart = s.FoundBot + cover + r.StirrupDia + r.BeamDia.Max() + dMax / 2.0;
            var g = (tb.P2.XY - tb.P1.XY).Unit;
            beamU = new P2(g.Dot(s.Ux), g.Dot(s.Uy));
        }
        double zTop = st.Z1 - cover;
        var up = last ? null : s.Storeys[i + 1];
        var cs = Cranks(st.Sec, b, up?.Sec, last ? null : bars[i + 1], cover, r);
        double lap = last ? 0 : lapOverride ?? r.Of(new[] { st.Col, s.Storeys[i + 1].Col }).Lap(Math.Max(dMax, bars[i + 1].MaxDia));
        if (!last && cs.Any(c => c.Stop))
        {
            double mx = cs.Where(c => c.Stop).Max(c => c.Shift);
            log.Add($"Kolona te {s.Where}: ndryshim seksioni {st.TopName} ({st.Sec.Label} → {up!.Sec.Label}), " +
                    $"zhvendosja e faqes {mx:0} mm – shufrat poshtë mbyllen në nyje, kati sipër merr ankera.");
        }

        int k = 0;
        bool anchorLogged = false;
        foreach (var (f, cnt, step) in Runs(st.Sec, cs))
        {
            var c = cs[f]; int d = c.Dia;
            var pts = new List<P3>();
            P3 G(P2 q, double z) => s.Global(q.X, q.Y, z);
            var p0 = c.Pos;
            if (first)
            {
                double foot = r.ColumnFoot == "drejt" ? 0 : r.Foot(d);
                double emb = s.FoundTop - zStart, kt = Capacity.TensionAnchorage(st.Col.Req), lbd = Num.Up(kt * Columns.InBase(r, s, st).Anchorage(d), 10);
                if (kt > 1 && foot > 0) foot = Math.Max(foot, Num.Up(lbd - emb, 50));      // tërheqja në tërmet: këmba zgjatet (EC8 5.6.2.1(2))
                if (!anchorLogged && emb + foot < lbd)
                    log.Add($"Kolona te {s.Where}: ankorimi në themel {emb + foot:0} < lbd={lbd:0} mm – rrit këmbën ose themelin.");
                anchorLogged = true;
                if (beamU is { } bu)
                {
                    // larg qendrës përgjatë aksit të traut; shufrat në mes të faqes paralele alternojnë anën
                    double t = (p0 - st.Sec.Center).Dot(bu);
                    double sg = Math.Abs(t) > 1 ? Math.Sign(t) : (k % 2 == 0 ? 1 : -1);
                    if (foot > 0) pts.Add(G(p0 + bu * (sg * foot), zStart));
                }
                else if (foot > 0)
                {
                    // këmba nga jashtë (ose brenda); pranë skajit të themelit nga ana ku ka beton
                    double sg = r.ColumnFoot == "brenda" ? 1 : -1; double Free(double side) => Enumerable.Range(0, cnt).Min(j => Room(s, p0 + step * j, c.Inward * side, zStart, foot + cover)) - cover;
                    if (Free(sg) < foot) { if (Free(-sg) > Free(sg)) sg = -sg; foot = Math.Max(Math.Min(foot, Num.Down(Free(sg), 10)), 5 * d); }
                    pts.Add(G(p0 + c.Inward * (sg * foot), zStart));
                }
            }
            pts.Add(G(p0, zStart));
            string shape;
            if (!c.Stop)
            {
                double off = c.Crank.Len;
                double zc2 = st.Z1 - r.CrankBelowFloor;
                double zc1 = zc2 - r.CrankSlope * off;
                pts.Add(G(p0, zc1));
                pts.Add(G(p0 + c.Crank, zc2));
                pts.Add(G(p0 + c.Crank, st.Z1 + lap));
                shape = "kthese";
            }
            else
            {
                double hook = r.ColumnTop == "drejt" ? 0 : r.TopHook(d);
                // mbi kthimin horizontal mbetet mbulesa pa shmangien e lejuar 10 mm (EC2 4.4.1.3): deri Ø20 maja rri te mbulesa, që gjatësitë të dalin numra fiks
                double zk = hook > 0 && d > 20 ? zTop - 10 : zTop;
                double lbd = Num.Up(Capacity.TensionAnchorage(st.Col.Req) * Columns.InJoint(r, st).Anchorage(d), 10), anc = st.JointDepth - (st.Z1 - zk) + hook;
                if (hook > 0)
                {
                    // gjatësia e plotë e shufrës në numër fiks. Nyja e cekët ose kolona në tërheqje (EC8 5.6.2.1(2)): kthimi zgjatet; nga brenda deri te
                    // faqja përballë e kolonës, dhe vetëm kur ankorimi nuk mjafton më tej brenda traut a soletës që e takon aty. Kurrë jashtë betonit: te
                    // kolona e vogël e skajit kthimi 30 cm do të dilte nga fasada. Provohet së pari i njëjti kthim për gjithë shufrat e katit (një pozicion, i
                    // njëjtë te të gjitha kolonat e këtij lloji), pastaj sa ka vend vetë shufra; kur këmba e shkurtër nuk e mbush numrin fiks, ulet pak maja
                    double straight = Math.Abs(zk - pts[^1].Z) + pts.Zip(pts.Skip(1), (a, b) => (b - a).Len).Sum(), want = hook + Math.Max(0, lbd - anc), more = Num.Up(straight + want, r.LengthStep) - straight;
                    var dir = c.Inward * (r.ColumnTop == "jashtë" ? -1 : 1); var side = dir.Perp * (d / 2.0 + 15);
                    // edhe anash këmbës: trau më i ngushtë se kolona nuk e mbulon këmbën që del nga faqja e saj
                    bool In(P2 q, bool around) => st.Sec.Contains(q) || around && st.ConcreteAtTop(G(q + side, zk).XY) && st.ConcreteAtTop(G(q - side, zk).XY);
                    double Free(P2 q, P2 way, bool around) { double room = 0; while (room < more + 200 && In(q + way * (room + 10), around)) room += 10; return room - cover; }
                    (double Leg, double Drop) Fit(double a)
                    {
                        if (a >= more) return (more, 0); double x = Num.Down(straight + a, r.LengthStep) - straight; if (x >= hook) return (x, 0);
                        double leg = Math.Max(Math.Min(hook, Num.Down(a, 10)), 5 * d); return (leg, straight + leg - Num.Down(straight + leg, r.LengthStep));
                    }
                    var (most, drop) = (more, 0.0); double Anc() => anc + most - hook - drop;
                    if (r.ColumnTop != "jashtë")
                    {
                        (most, drop) = Fit(cs.Where(x => x.Stop && x.Dia == d).Min(x => Free(x.Pos, x.Inward, false)));
                        double Run(bool around) => Enumerable.Range(0, cnt).Min(j => Free(p0 + step * j, dir, around)); if (Anc() < lbd) (most, drop) = Fit(Run(false)); if (Anc() < lbd) (most, drop) = Fit(Run(true));
                    }
                    else if (Room(s, p0, dir, zk, 100) < 100) (most, drop) = Fit(Free(p0, dir, true));
                    anc = Anc(); hook = most; zk -= drop;
                }
                if (k == 0 && anc < lbd)
                    log.Add($"Kolona te {s.Where}: ankorimi në majë {anc:0} < lbd={lbd:0} mm – zgjat kthimin.");
                pts.Add(G(p0, zk));
                if (hook > 0) pts.Add(G(p0 + c.Inward * (r.ColumnTop == "jashtë" ? -hook : hook), zk));
                bool footed = first && pts.Count > 3 || first && hook == 0 && pts.Count > 2;
                shape = hook > 0 ? (footed ? "U" : "L") : footed ? "L" : "drejt";
            }
            Add(s, st, pts, d, cnt, step, shape, r, log, ref k);
        }

        // ankerat: shufrat e katit sipër pa shoqe poshtë (reduktim > 75 mm, ndryshim forme, ose më shumë shufra sipër)
        if (!last) Starters(s, i, cs, bars, cover, r, log);

        // EC2 9.5.3(5): kthesa e poshtme nën soletë/tra → stafat pranë saj mbajnë forcën tërthore
        var cr = cs.Where(c => !c.Stop && c.Crank.Len > 1).ToList();
        if (cr.Count == 0) return (0, 0);
        double zLow = st.Z1 - r.CrankBelowFloor - r.CrankSlope * cr.Max(c => c.Crank.Len);
        if (zLow >= st.Z1 - st.JointDepth) return (0, 0);   // brenda nyjes: e mban soleta/trau
        return ColumnDesign.CrankForce(cr.Select(c => (c.Crank, (double)c.Dia, 1)), r);
    }

    /// <summary>
    /// Gjatësi me numra fiks (Urimi): shufra del shumëfish i r.LengthStep (p.sh. 420, 425 cm). Diferenca (&lt; 5 cm)
    /// shtohet te segmenti i fundit – mbivendosja sipër, krahu i kthimit ose këmba – që mbivendosja dhe ankorimi
    /// vetëm të rriten; vizatimi dhe tabela mbeten të njëjta me gjatësinë.
    /// </summary>
    public static void FixLength(RebarSet set, Urim r)
    {
        double l = set.CurveLength, target = Num.Up(l, r.LengthStep), extra = target - l;
        if (extra > 0.05 && set.Curve.Count >= 2)
        {
            var a = set.Curve[^2]; var b = set.Curve[^1]; var v = b - a; double len = v.Len;
            if (len > 1e-6) set.Curve[^1] = b + v * (extra / len);
        }
        set.Length = target;
    }

    static void Add(ColumnStack s, Storey st, List<P3> pts, int d, int cnt, P2 step, string shape, Urim r, List<string> log, ref int k, string tag = "")
    {
        var set = new RebarSet
        {
            Id = $"{st.Col.Id}-L{++k}{tag}",
            Dia = d, Count = cnt, Shape = shape, Curve = s.Follow(pts),
            Dist = cnt > 1 ? s.GlobalDir(step.X * (cnt - 1), step.Y * (cnt - 1), 0) : new P3(0, 0, 0),
            Spacing = cnt > 1 ? Math.Round(step.Len) : 0,
            Comment = $"{st.Col.Mark} {st.BaseName}{(tag.Length > 0 ? " ankera" : "")}".Trim(), Partition = "G1-KOLONA",
        };
        FixLength(set, r);
        if (set.Length > r.MaxBarLength)
            log.Add($"Kolona te {s.Where} {st.BaseName}: shufra {set.Length:0} mm > 12 m – ndaje me mbivendosje.");
        st.Col.Rebar.Add(set);
    }

    /// <summary>
    /// Ankerat për shufrat e katit sipër që nuk kanë shufër poshtë pranë tyre: brenda kolonës poshtë → drejt, l0 poshtë
    /// dhe l0 sipër soletës; jashtë saj (kolona sipër del jashtë) → me këmbë në fund të soletës/traut.
    /// I përkasin katit sipër (dalin në prerjen dhe tabelën e tij).
    /// </summary>
    static void Starters(ColumnStack s, int i, List<Continuation> cs, SectionBars[] bars, double cover, Urim r, List<string> log)
    {
        var lo = s.Storeys[i]; var up = s.Storeys[i + 1];
        var lb = bars[i]; var ub = bars[i + 1];
        int dst = r.StirrupDia;
        var prefer = new P2(0, 1);
        var ends = cs.Where(c => !c.Stop).Select(c => (At: c.Pos + c.Crank, c.Dia)).ToList();
        double z1 = lo.Z1;
        var free = new List<(P2 At, P2 Inward, bool Straight, int Dia)>();
        for (int j = 0; j < ub.Count; j++)
        {
            var q = ub.Pos[j]; int nb = ub.DiaOf(j); var inner1 = lo.Sec.BarLines(cover + dst + nb / 2.0);
            if (ends.Any(t => (t.At - q).Len <= (t.Dia + nb) / 2.0 + 15)) continue;
            var n2 = up.Sec.InwardNormal(q, prefer);
            var a = q + n2 * nb;                               // pranë shufrës sipër (mbivendosje me kontakt)
            free.Add((a, n2, Section.Within(inner1, a), nb));
        }
        if (free.Count == 0) return;
        int k = up.Col.Rebar.Count(x => x.Id.Contains("-A")); var both = r.Of(new[] { lo.Col, up.Col }); var low = Columns.InJoint(r, lo);
        double zb = z1 - lo.JointDepth + cover + dst;
        if (free.Where(f => !f.Straight).Select(f => f.Dia).DefaultIfEmpty(0).Max() is > 0 and var nm && lo.JointDepth - cover - dst + r.Foot(nm) < low.Anchorage(nm))
            log.Add($"Kolona te {s.Where}: ankerat në soletë {lo.JointDepth - cover - dst + r.Foot(nm):0} < lbd={low.Anchorage(nm):0} mm – zgjat këmbën.");
        foreach (var f in free)
        {
            int nb = f.Dia; double foot = r.Foot(nb), l0 = both.Lap(nb);
            List<P3> pts;
            P3 G(P2 q, double z) => s.Global(q.X, q.Y, z);
            if (f.Straight) pts = new() { G(f.At, z1 - l0), G(f.At, z1 + l0) };
            else
            {
                var dir = (lo.Sec.Center - f.At).Unit;            // këmba drejt kolonës poshtë, në shtresën e poshtme
                pts = new() { G(f.At + dir * foot, zb), G(f.At, zb), G(f.At, z1 + l0) };
            }
            var set = new RebarSet
            {
                Id = $"{up.Col.Id}-A{++k}", Dia = nb, Count = 1, Shape = f.Straight ? "drejt" : "L", Curve = s.Follow(pts),
                Comment = $"{up.Col.Mark} {up.BaseName} ankera".Trim(), Partition = "G1-KOLONA",
            };
            FixLength(set, r);
            up.Col.Rebar.Add(set);
        }
    }

    sealed class VBar
    {
        public int I;
        public RebarSet Set = null!;
        public List<P3> Loc = null!;
        public int Base;
        public P2 Xy;
        public int Dia;
        public VBar? Up;
        public bool HasDown;
    }

    /// <summary>
    /// Objekti D (K-08, <see cref="Urim.ColumnVertStagger"/>): shufrat kat për kat që vazhdojnë drejt në katin sipër
    /// (e njëjta prerje, i njëjti vend, i njëjti Ø) bashkohen në një vijë nga themeli/reduktimi deri te maja/reduktimi
    /// dhe priten në copa. Grupet ○ ◐ alternojnë rreth perimetrit; grupi 1 mbivendoset në mes të kateve 1, 3, 5…
    /// të vargut, grupi 2 në katet 2, 4, 6… (l0 në mes të lartësisë së lirë, jashtë zonave kritike kur nxë), që në asnjë
    /// prerje të mos mbivendosen të gjitha shufrat. Copa e parë mban këmbën, e fundit kthesën/kthimin në majë.
    /// Kthesa e mbivendosjes mbi soletë hiqet (copat janë drejt), prandaj forca e kthesës në ato kate bie.
    /// </summary>
    static void Stagger(ColumnStack s, (double Fu, double Fv)[] cranks, Urim r, List<string> log)
    {
        int n = s.Storeys.Count;
        if (n < 2 || s.Inclined) return;
        var per = new List<VBar>[n];
        for (int i = 0; i < n; i++)
        {
            var st = s.Storeys[i];
            per[i] = new();
            foreach (var set in st.Col.Rebar.Where(x => x.Id.StartsWith($"{st.Col.Id}-L") && x.Partition == "G1-KOLONA" && !x.Comment.EndsWith("ankera")))
                for (int k = 0; k < set.Count; k++)
                {
                    var loc = set.Curve.Select(q => s.Local(q + set.Offset(k))).ToList();
                    if (loc.Count < 2) continue;
                    int b0 = Math.Abs(loc[1].Z - loc[0].Z) < 1 ? 1 : 0;           // këmba në themel
                    per[i].Add(new VBar { I = i, Set = set, Loc = loc, Base = b0, Xy = new P2(loc[b0].X, loc[b0].Y), Dia = (int)Math.Round(set.Dia) });
                }
        }
        // vazhdimi drejt: shufra e katit sipër në të njëjtin vend me të njëjtin Ø
        for (int i = 0; i + 1 < n; i++)
            foreach (var b in per[i].Where(b => b.Set.Shape == "kthese"))
            {
                var m = per[i + 1].FirstOrDefault(u => !u.HasDown && u.Dia == b.Dia && (u.Xy - b.Xy).Len < 2);
                if (m is null) continue;
                b.Up = m; m.HasDown = true;
            }
        var chains = new List<List<VBar>>();
        for (int i = 0; i < n; i++)
            foreach (var b in per[i].Where(b => !b.HasDown && b.Up is not null))
            {
                var c = new List<VBar> { b };
                while (c[^1].Up is { } u) c.Add(u);
                chains.Add(c);
            }
        if (chains.Count == 0) return;

        // grupet: rreth perimetrit, njëra pas tjetrës, për çdo kat ku fillon vargu
        var group = new Dictionary<List<VBar>, int>(ReferenceEqualityComparer.Instance);
        foreach (var gc in chains.GroupBy(c => c[0].I))
        {
            var sec = s.Storeys[gc.Key].Sec;
            int j = 0;
            foreach (var c in gc.OrderBy(c => sec.PerimeterParam(c[0].Xy))) group[c] = j++ % 2;
        }

        // bashkësitë që preken hiqen; shufrat e tyre jashtë vargjeve rikthehen një nga një siç ishin
        var chained = new HashSet<VBar>(chains.SelectMany(c => c), ReferenceEqualityComparer.Instance);
        var touched = new HashSet<RebarSet>(chained.Select(v => v.Set), ReferenceEqualityComparer.Instance);
        var cnt = new int[n];
        RebarSet New(int i, List<P3> loc, int d, string shape, int grp)
        {
            var st = s.Storeys[i];
            var set = new RebarSet
            {
                Id = $"{st.Col.Id}-LG{++cnt[i]}", Dia = d, Count = 1, Shape = shape,
                Curve = s.Follow(loc.Select(q => s.Global(q.X, q.Y, q.Z)).ToList()),
                Comment = $"{st.Col.Mark} {st.BaseName}".Trim(), Partition = "G1-KOLONA", Group = grp,
            };
            FixLength(set, r);
            if (set.Length > r.MaxBarLength)
                log.Add($"Kolona te {s.Where} {st.BaseName}: copa {set.Length:0} mm > 12 m – shto një mbivendosje.");
            st.Col.Rebar.Add(set);
            return set;
        }
        for (int i = 0; i < n; i++)
        {
            foreach (var v in per[i].Where(v => touched.Contains(v.Set) && !chained.Contains(v)))
                New(i, v.Loc, v.Dia, v.Set.Shape, 0);
            s.Storeys[i].Col.Rebar.RemoveAll(x => touched.Contains(x));
        }

        int Owner(double z)
        {
            for (int i = n - 1; i >= 0; i--) if (z >= s.Storeys[i].Z0 - 1) return i;
            return 0;
        }
        foreach (var c in chains)
        {
            int g = group[c], d = c[0].Dia;
            double l0 = r.Of(c.Select(v => s.Storeys[v.I].Col)).Lap(d);
            var first = c[0]; var last = c[^1];
            var head = first.Loc.Take(first.Base).ToList();                  // këmba (nëse ka)
            double zBot = first.Loc[first.Base].Z;
            var tail = last.Loc.Skip(last.Base + 1).ToList();               // kthesa ose kthimi në majë
            double zEnd = tail.Count > 0 ? tail[0].Z : last.Loc[^1].Z;
            var xy = first.Xy;
            // vendet e mundshme të mbivendosjes: në mes të lartësisë së lirë të çdo kati të vargut
            var cand = new List<(int J, double A)>();
            for (int j = 0; j < c.Count; j++)
            {
                var st = s.Storeys[c[j].I];
                double clear = st.Height - st.JointDepth;
                double a = st.Z0 + Num.Round(Math.Max(0, (clear - l0) / 2), 50);
                if (a > zBot + 1000 && a + l0 < zEnd - 300) cand.Add((j, a));
            }
            var laps = cand.Where(x => x.J % 2 == g).Select(x => x.A).ToList();
            // copë më e gjatë se 12 m: shto mbivendosje në një kat të ndërmjetëm
            double extra = (head.Count > 0 ? (head[0] - first.Loc[first.Base]).Len : 0) + 600;
            for (int guard = 0; guard < 20; guard++)
            {
                var st0 = new List<double> { zBot }; st0.AddRange(laps);
                var en0 = laps.Select(a => a + l0).ToList(); en0.Add(zEnd);
                int bad = Enumerable.Range(0, st0.Count).FirstOrDefault(q => en0[q] - st0[q] + extra > r.MaxBarLength, -1);
                if (bad < 0) break;
                var add = cand.Where(x => x.A > st0[bad] + 1000 && x.A + l0 < en0[bad] - 1000 && !laps.Contains(x.A))
                              .OrderBy(x => Math.Abs(x.A - (st0[bad] + en0[bad]) / 2)).FirstOrDefault();
                if (add.A == 0) break;
                laps.Add(add.A); laps.Sort();
            }
            int pieces = laps.Count + 1;
            for (int q = 0; q < pieces; q++)
            {
                double za = q == 0 ? zBot : laps[q - 1];
                double zb = q == laps.Count ? zEnd : laps[q] + l0;
                var pts = new List<P3>();
                if (q == 0) pts.AddRange(head);
                pts.Add(new P3(xy.X, xy.Y, za));
                pts.Add(new P3(xy.X, xy.Y, zb));
                bool top = q == pieces - 1;
                if (top) pts.AddRange(tail.Skip(1));
                bool foot = q == 0 && head.Count > 0, hook = top && last.Set.Shape != "kthese" && tail.Count > 1;
                string shape = top && last.Set.Shape == "kthese" ? "kthese" : foot && hook ? "U" : foot || hook ? "L" : "drejt";
                New(q == 0 ? first.I : Owner(za), pts, d, shape, g + 1);
            }
        }
        // kthesa mbi soletë mbetet vetëm ku vargu ndërpritet (reduktim) ose shufra s'ka vazhdim drejt
        for (int i = 0; i < n; i++)
            if (!per[i].Any(b => b.Set.Shape == "kthese" && (b.Up is null)))
                cranks[i] = (0, 0);
    }

    public const string CapitalPartition = "G1-KAPITEL";
    public const string CorbelPartition = "G1-KONSOLA";

    /// <summary>Komenti i armimit të konsolës j të katit (lidh hekurin me konsolën te kontrolli dhe fleta).</summary>
    public static string CorbelTag(Storey st, Corbel c) => $"konsola {c.Face.Trim()} {Num.Level(c.Top)}";

    /// <summary>
    /// Konsola (EC2 J.3, docs/KOLONAT_MODELET.md): lidhja kryesore me laqe horizontale (U në plan, krah për krah) nën
    /// mbulesën e sipërme, nga skaji i konsolës deri te faqja e largët e kolonës, ku kthehen poshtë kur pjesa e drejtë
    /// nuk mjafton për lbd; lidhëse të mbyllura horizontale brenda 2/3·d (ac ≤ 0.5hc) ose vertikale (ac &gt; 0.5hc,
    /// FEd &gt; VRd,c). Stafat e kolonës vazhdojnë si zakonisht nëpër zonën e konsolës.
    /// </summary>
    static void CorbelBars(ColumnStack s, Storey st, SectionBars b, double cover, Urim r, List<string> log, Corbel c, int idx)
    {
        if (c.Depth <= 0 || c.Length <= 0 || c.FEd <= 0)
        {
            log.Add($"Kolona te {s.Where} {st.BaseName}: konsola {c.Face} pa përmasa ose pa FEd – nuk u armua.");
            return;
        }
        int dl = r.StirrupDia, dst = r.StirrupDia;
        var (des, loops, sp) = CorbelDesign.Choose(c, st.Sec, cover, r, dl, dst, b.MaxDia);
        var fr = CorbelDesign.FrameOf(st.Sec, c);
        int d = des.Dia;
        double zt = c.Top - des.AH;
        string tag = CorbelTag(st, c);
        string cm = $"{st.Col.Mark} {st.BaseName} {tag}".Trim();
        P3 G(double u, double v, double z) { var q = fr.At(u, v); return s.Global(q.X, q.Y, z); }

        // laqet: krahët skajorë në ±(bc/2 − c − Ølidh − Ø/2), krahët e brendshëm me hap të njëjtë; krahu që bie mbi
        // një shufër të kolonës (kalon nëpër gjithë kolonën) zhvendoset pranë saj, nga brenda
        var legs = CorbelDesign.Legs(des, loops, cover, fr.Tc, b.Pos.Select(q => q.Dot(fr.T)), b.MaxDia, r);
        if (legs is null)
        {
            legs = Enumerable.Range(0, 2 * loops).Select(k => fr.Tc - CorbelDesign.LegWidth(des, cover) / 2 + k * sp).ToList();
            log.Add($"Kolona te {s.Where} {st.BaseName}: krahët e lakëve të konsolës {c.Face} prekin shufrat e kolonës – kontrollo në vend.");
        }
        double uTip = fr.Face + c.Length - cover - d / 2.0;
        double uFar = fr.Back + cover + dst + d / 2.0;
        // krahët poshtë kur pjesa e drejtë nuk mjafton; pa to, shkurtimi për 5 cm (≤ 25 mm për krah) s'duhet ta ulë nën lbd
        double down = des.DownLeg;
        if (down <= 0 && des.LStraight - r.LengthStep / 2 < des.LbdStraight - 1e-6)
            down = Num.Up(Math.Max(des.LbdBent - des.LStraight, 10 * d), r.LengthStep);
        for (int k = 0; k < loops; k++)
        {
            double va = legs[2 * k], vb = legs[2 * k + 1];
            // gjatësia shumëfish i 5 cm, simetrike, për këtë lak (hapi i krahëve ndryshon pak nga laku te laku)
            double dn = down, uf = uFar;
            double l0 = 2 * (uTip - uf) + (vb - va) + 2 * dn;
            if (dn > 0) dn += (Num.Up(l0, r.LengthStep) - l0) / 2;
            else uf += (l0 - Num.Down(l0, r.LengthStep)) / 2;
            var pts = new List<P3>();
            if (dn > 0) pts.Add(G(uf, va, zt - dn));
            pts.Add(G(uf, va, zt)); pts.Add(G(uTip, va, zt)); pts.Add(G(uTip, vb, zt)); pts.Add(G(uf, vb, zt));
            if (dn > 0) pts.Add(G(uf, vb, zt - dn));
            var tie = new RebarSet
            {
                Id = $"{st.Col.Id}-KN{idx + 1}L{k + 1}", Dia = d, Count = 1, Shape = "lak", Curve = pts,
                Comment = cm, Partition = CorbelPartition,
            };
            tie.Length = Num.Round(tie.CurveLength, 1);
            st.Col.Rebar.Add(tie);
        }
        double asProv = loops * 2 * Urim.Area(d);
        string links = "";

        double hw = Math.Min(des.Bc, fr.ColWidth) / 2 - cover - dl / 2.0;
        if (des.Horizontal)
        {
            // lidhëse horizontale të mbyllura nën lidhjen, brenda 2/3·d: rrethojnë shufrat e kolonës dhe konsolën;
            // skaji ndjek fundin e pjerrët (mbulesa nga faqja e pjerrët)
            var (n, sl) = CorbelDesign.HorizontalLinks(des, asProv);
            double ub = fr.Back + cover + dl / 2.0;
            var lvls = new List<(double Z, double Ut)>();
            for (int j = 1; j <= n; j++)
            {
                double z = zt - j * sl;
                double need = c.Top - z + cover + dl / 2.0;            // lartësia e nevojshme e konsolës te skaji i lidhëses
                double x = c.Depth > c.Ho + 1 ? c.Length * (c.Depth - need) / (c.Depth - c.Ho) : c.Length;
                x = Math.Min(x, c.Length - cover);
                if (x < 100) { log.Add($"Kolona te {s.Where} {st.BaseName}: lidhësja e konsolës në {Num.Level(z)} nuk nxë – u kalua."); continue; }
                lvls.Add((z, Num.Round(fr.Face + x - dl / 2.0, 5)));
            }
            int h = 0;
            foreach (var grp in lvls.GroupBy(q => q.Ut))
            {
                var zs = grp.Select(q => q.Z).OrderBy(z => z).ToList();
                double ut = grp.Key, z0 = zs[0];
                var loop = new List<P3> { G(ub, fr.Tc - hw, z0), G(ut, fr.Tc - hw, z0), G(ut, fr.Tc + hw, z0), G(ub, fr.Tc + hw, z0) };
                loop.Add(loop[0]);
                double per = 2 * (ut - ub) + 4 * hw;
                st.Col.Rebar.Add(new RebarSet
                {
                    Id = $"{st.Col.Id}-KN{idx + 1}H{++h}", Dia = dl, Count = zs.Count, Shape = "stafe", Curve = loop,
                    Dist = new P3(0, 0, zs[^1] - z0), Spacing = zs.Count > 1 ? sl : 0,
                    Length = Num.Up(per + 2 * r.StirrupHook(dl), r.LengthStep), Comment = cm, Partition = CorbelPartition,
                });
            }
            links = $", {lvls.Count} StØ{dl}/{Num.F(sl / 10, "0.#")} horizontale";
        }
        else if (des.NeedVertical)
        {
            // lidhëse vertikale të mbyllura përgjatë daljes, rreth lidhjes lart dhe fundit të pjerrët
            int n = CorbelDesign.VerticalLinks(des);
            double xa = 50 + dl / 2.0, xb = c.Length - cover - dl / 2.0;
            double zTop = c.Top - cover - dl / 2.0;
            for (int j = 0; j < n; j++)
            {
                double x = n > 1 ? xa + (xb - xa) * j / (n - 1) : (xa + xb) / 2;
                double zBot = c.Top - c.DepthAt(x) + cover + dl / 2.0;
                double u = fr.Face + x;
                var loop = new List<P3> { G(u, fr.Tc - hw, zBot), G(u, fr.Tc + hw, zBot), G(u, fr.Tc + hw, zTop), G(u, fr.Tc - hw, zTop) };
                loop.Add(loop[0]);
                double per = 2 * (zTop - zBot) + 4 * hw;
                st.Col.Rebar.Add(new RebarSet
                {
                    Id = $"{st.Col.Id}-KN{idx + 1}V{j + 1}", Dia = dl, Count = 1, Shape = "stafe", Curve = loop,
                    Length = Num.Up(per + 2 * r.StirrupHook(dl), r.LengthStep), Comment = cm, Partition = CorbelPartition,
                });
            }
            links = $", {n} StØ{dl} vertikale";
        }
        log.Add($"Kolona te {s.Where} {st.BaseName}: konsola {c.Face} FEd = {c.FEd:0} kN, ac = {Num.Cm(c.LoadAt)} cm → " +
                $"{loops} lak Ø{d} (As = {asProv:0} ≥ {des.AsReq:0} mm²){links}" +
                (down > 0 ? $"; krahët kthehen poshtë {Num.Cm(down)} cm në faqen e largët." : "."));
    }

    /// <summary>
    /// Kapiteli i zgjeruar (docs/KOLONAT_MODELET.md §4): shufra të pjerrëta Ø12 çdo ≤ 20 cm sipas perimetrit të sipërm,
    /// që ankorohen drejt lbd në kolonë (brenda shufrave të saj), ndjekin faqen dhe mbyllen me krah horizontal 30 cm
    /// nën pllakë/soletë; stafa me përmasa të ndryshueshme çdo 15 cm (rreth me mbivendosje te kapiteli konik).
    /// Pllaka e trashësimit armohet me rrjetat e soletës (K-S).
    /// </summary>
    static void CapitalBars(ColumnStack s, Storey st, SectionBars b, double cover, Urim r, List<string> log)
    {
        var cap = st.Capital!;
        int d = r.CapitalDia, dst = r.StirrupDia;
        double zTop = st.Z1 - st.SlabDepth - (cap.HasDrop ? cap.DropT : 0);
        double zBot = zTop - cap.Depth;
        var c = st.Sec.Center;
        double capH = cap.Round ? cap.B : (cap.H > 0 ? cap.H : cap.B);
        if (cap.B < st.Sec.MaxDim + 100)
        {
            log.Add($"Kolona te {s.Where} {st.BaseName}: kapiteli {Num.Cm(cap.B)} cm nuk del jashtë kolonës – u kalua.");
            return;
        }
        List<P2> Outline(double bw, double bh) => cap.Round ? Geo.CirclePts(c, bw / 2, 72)
            : new List<P2> { c + new P2(-bw / 2, -bh / 2), c + new P2(bw / 2, -bh / 2), c + new P2(bw / 2, bh / 2), c + new P2(-bw / 2, bh / 2) };
        // shufrat ndjekin konturin e betonit të zhvendosur nga mbulesa: në planin vertikal radial (r, z) faqja e pjerrët
        // r(z) = rK + (z − zBot)·lH/hH; shufra paralel me të, brenda stafave (c + Øst + Ø/2 pingul me faqen); kthesa poshtë ku
        // vija takon këmbën vertikale (brenda shufrave të kolonës, lbd poshtë), kthesa sipër mbi taven (në soletë/pllakë,
        // mbi shtresën e saj të poshtme) me krah 15Ø jashtë, si konturi i betonit
        var top = Outline(cap.B, capH);
        var colRaw = st.Sec.Outline.ToList();
        double per = Geo.Perimeter(top);
        int n = Math.Max(8, (int)Math.Ceiling(per / r.CapitalBarSpacing - 1e-9));
        n = (n + 3) / 4 * 4;
        double lb = Num.Up(Eurocode.Anchorage(d, r.Fck, r.Fyk, bent: false), 50);
        double leg = r.Foot(d);
        double zLeg = zTop + cover + 10 + d / 2.0;
        double inset = cover + dst + b.MaxDia + d / 2.0;
        var colIn = st.Sec.Inset(inset);
        string cm = $"{st.Col.Mark} {st.BaseName} kapitel".Trim();
        int k = 0;
        // kulmi i parë te qoshja (drejtkëndësh) që shufrat të dalin simetrike
        for (int i = 0; i < n; i++)
        {
            var pt = Geo.PointAt(top, per * i / n);
            var dir = (pt - c).Unit;
            var pf = Geo.Ray(colRaw, c, dir) ?? c;
            double rT = (pt - c).Len, rK = (pf - c).Len, lH = Math.Max(1, rT - rK);
            double sinA = cap.Depth / Math.Sqrt(lH * lH + cap.Depth * cap.Depth), cotA = lH / cap.Depth;
            double sh = (cover + dst + d / 2.0) / sinA;
            // këmba vertikale brenda shufrave të kolonës (poligoni i zhvendosur, edhe te qoshet)
            double rLeg = (Geo.Ray(colIn, c, dir) is { } pc ? (pc - c).Len : rK - inset);
            double zB = zBot + (rLeg - rK + sh) / cotA;
            double rTop = rK + (zLeg - zBot) * cotA - sh;
            P3 G(double rr, double z) { var q = c + dir * rr; return s.Global(q.X, q.Y, z); }
            var pts = new List<P3> { G(rLeg, zB - lb), G(rLeg, zB), G(rTop, zLeg), G(rTop + leg, zLeg) };
            var set = new RebarSet
            {
                Id = $"{st.Col.Id}-K{++k}", Dia = d, Count = 1, Shape = "kapitel", Curve = pts,
                Comment = cm, Partition = CapitalPartition,
            };
            FixLength(set, r);
            st.Col.Rebar.Add(set);
        }
        // stafat me përmasa të ndryshueshme
        double colB = cap.Round ? (st.Sec.Kind == ShapeKind.Circle ? st.Sec.D : Math.Min(st.Sec.B, st.Sec.H)) : st.Sec.B;
        double colH = cap.Round ? colB : st.Sec.H;
        int h = 0;
        for (double z = zBot + 100; z <= zTop - 50 + 1e-6; z += r.CapitalHoopSpacing)
        {
            double t = (z - zBot) / cap.Depth;
            double bw = colB + (cap.B - colB) * t, bh = colH + (capH - colH) * t;
            double lHx = Math.Max(1, (cap.B - colB) / 2), sinX = cap.Depth / Math.Sqrt(lHx * lHx + cap.Depth * cap.Depth);
            var loop = Geo.Offset(Outline(bw, bh), (cover + dst / 2.0) / sinX);
            var pts = loop.Select(q => s.Global(q.X, q.Y, z)).ToList();
            pts.Add(pts[0]);
            double perim = Geo.Perimeter(loop);
            var set = new RebarSet
            {
                Id = $"{st.Col.Id}-KS{++h}", Dia = dst, Count = 1, Shape = cap.Round ? "rreth" : "stafe", Curve = pts,
                Comment = cm, Partition = CapitalPartition,
            };
            set.Length = Num.Up(perim + (cap.Round ? SectionDesign.CircleLap(dst) : 0) + 2 * r.StirrupHook(dst), r.LengthStep);   // tepria shkon te grepat
            st.Col.Rebar.Add(set);
        }
    }

    /// <summary>
    /// Kolonë e fortë – tra i dobët (EC8 4.4.2.3(4)): kur MRc(i) + MRc(i+1) &lt; 1.3·ΣMRb në nyjen sipër katit i,
    /// shtohet hekuri i katit i (radha nga lart poshtë: kati sipër është caktuar). Jo në katin e fundit (4.4.2.3(6)).
    /// </summary>
    static SectionBars StrongColumn(VkProject p, ColumnStack s, int i, SectionBars[] bars, double cover, Urim r, List<string> log, bool canUp)
    {
        var b = bars[i];
        if (!r.StrongColumn || i >= s.Storeys.Count - 1 || bars[i + 1] is null) return b;
        var st = s.Storeys[i];
        var beams = Capacity.JointBeams(p, s, st, r);
        if (beams is not { Count: > 0 }) return b;
        var up = s.Storeys[i + 1];
        bool Ok(SectionBars x, SectionBars y)
        {
            var own = x.Bars.ToList();
            var upb = y.Bars.ToList();
            foreach (var (_, d) in Capacity.Dirs(s, beams))
            {
                double mb = Capacity.SumMRb(beams, d);
                if (mb <= 0) continue;
                var dl = Capacity.ToLocal(s, d);
                double mc = Capacity.MRcMin(st.Sec, own, st.Col.Req, dl, r.Of(st.Col)) + Capacity.MRcMin(up.Sec, upb, up.Col.Req, dl, r.Of(up.Col));
                if (mc < Capacity.Overstrength * mb - 0.5) return false;
            }
            return true;
        }
        if (Ok(b, bars[i + 1])) return b;
        // shto hekur ngadalë te kolona me ρ më të vogël (poshtë ose sipër nyjes; EC8 lejon çdo shpërndarje)
        var lo = b; var hi = bars[i + 1];
        double reqLo = lo.As, reqHi = hi.As;
        bool loMax = false, hiMax = !canUp;
        for (int k = 0; k < 60 && !Ok(lo, hi) && !(loMax && hiMax); k++)
        {
            bool growLo = hiMax || (!loMax && lo.As / st.Sec.Area <= hi.As / up.Sec.Area);
            var sec = growLo ? st.Sec : up.Sec;
            double asMax = r.RhoMaxColumn * sec.Area;
            if (growLo) reqLo *= 1.12; else reqHi *= 1.12;
            double req = growLo ? reqLo : reqHi;
            var c = req > asMax ? null : SectionDesign.Design(sec, req, cover, r, (growLo ? lo : hi).Dia);
            if (c is null || c.As > asMax) { if (growLo) loMax = true; else hiMax = true; continue; }
            if (growLo && c.As > lo.As) lo = c;
            else if (!growLo && c.As > hi.As) hi = c;
        }
        if (Ok(lo, hi) && hi.As > bars[i + 1].As)
        {
            log.Add($"Kolona te {s.Where} {up.BaseName}: {bars[i + 1]} → {hi} që ΣMRc ≥ 1.3·ΣMRb në nyjen {st.TopName} (EC8 4.4.2.3).");
            bars[i + 1] = hi;
        }
        else hi = bars[i + 1];
        if (Ok(lo, hi))
        {
            if (lo.As > b.As) log.Add($"Kolona te {s.Where} {st.BaseName}: {b} → {lo} që ΣMRc ≥ 1.3·ΣMRb në nyjen {st.TopName} (EC8 4.4.2.3).");
            return lo;
        }
        log.Add($"Kolona te {s.Where} {st.BaseName}: ΣMRc < 1.3·ΣMRb në nyjen {st.TopName} edhe me ρ = {100 * r.RhoMaxColumn:0}% – rrit seksionin ose ul hekurin e trarëve.");
        return b;
    }

    /// <summary>
    /// Kolonë rrethore me spirale: tipi përmban "spiral", rregulli Urim.Spiral, ose VKHEKUR "SP Ø8/7.5".
    /// EC8 5.4.3.2.2(8) i lejon spiralet (αs = 1 − s/2D0); rregulli i Urimit "vetëm stafa të mbyllura" i referohet lidhëseve.
    /// </summary>
    public static bool IsSpiral(Storey st, Urim r, string? manualStirrups = null) =>
        st.Sec.Kind == ShapeKind.Circle &&
        (r.Spiral || st.Col.Type.Contains("spiral", StringComparison.OrdinalIgnoreCase)
         || (manualStirrups ?? "").Trim().StartsWith("SP", StringComparison.OrdinalIgnoreCase));

    static void Stirrups(VkProject p, ColumnStack s, Storey st, SectionBars b, double cover, Urim r, List<string> log,
                         (int Dia, double SCrit, double SNormal)? manual = null, (double Fu, double Fv) crank = default,
                         IReadOnlyList<(double V, P2 U)>? vEd = null, bool cap = true, bool spiral = false, double sLapManual = 0, double sTopManual = 0, double zoneBot = 0, double zoneTop = 0)
    {
        int d = r.StirrupDia;
        double clear = st.Height - st.JointDepth;
        // zona e mbivendosjes: nga soleta deri ku mbarojnë shufrat e katit poshtë (ose ankerat)
        var lz = Columns.LapZone(s, s.Storeys.IndexOf(st));
        double lap = lz is { } lzv ? lzv.Top - st.Z0 : 0;
        // EC8 5.4.3.2.2(11)a: dbL = Ø më i vogël i shufrave në kat, edhe i atyre që vijnë nga poshtë në mbivendosje
        int dbL = lz is { } lzd && lzd.DbL > 0 ? Math.Min(b.MinDia, (int)Math.Round(lzd.DbL)) : b.MinDia;
        var z = ColumnDesign.Stirrups(st.Sec, clear, cover, dbL, r, lap);
        // trau i ndërmjetëm (sheshpushimi, gjysmëkati) lë një pjesë me lcl/hc < 3: i gjithë kati zonë kritike
        if (!z.AllCritical && st.Short) { z = z with { AllCritical = true }; log.Add($"Kolona te {s.Where} {st.BaseName}: kolonë e shkurtër te trau i ndërmjetëm (lcl = {st.Clear().Min(q => q.Z1 - q.Z0) / 10:0} cm < 3·hc) – stafa të dendura në gjithë katin (EC8 5.4.3.2.2(5))."); }
        int idx0 = s.Storeys.IndexOf(st);
        if (r.Class == Ductility.DCH)
        {
            // EC8 5.5.3.2.2(13)P: në dy katet e poshtme zona kritike zgjatet me gjysmën e saj
            if (idx0 <= 1 && !z.AllCritical) z = z with { Lcr = Num.Up(1.5 * z.Lcr, 50) };
            // EC8 5.5.3.2.2(12)a: dbw ≥ 0.4·dbL,max·√(fydL/fydw) (i njëjti çelik)
            if (manual is null && d < 0.4 * b.MaxDia) d = (int)(Math.Ceiling(0.4 * b.MaxDia / 2) * 2);
        }
        var hoops = b.Hoops;   // Ø stafe me dorë (Ø10): vija qendrore ndryshon ≤ 1 mm – mbahet

        if (manual is { } m)
            z = z with { SCrit = m.SCrit, SNormal = m.SNormal };     // me dorë: vendoset siç është, kontrolli e vlerëson
        else
        {
            // EC8: ωwd ≥ 0.08 (DCM) / 0.12 (DCH) në zonën kritike → ul hapin nëse duhet;
            // me NEd nga MIDAS edhe α·ωwd ≥ 30·μφ·νd·εsy,d·bc/b0 − 0.035 (te baza DCM, në çdo kat DCH)
            double sc = z.SCrit;
            double omin = ColumnDesign.OmegaMin(r.Class);
            int idx = s.Storeys.IndexOf(st);
            double nud = st.Col.Req is { NEd: > 0 } nq ? Confinement.Nu(nq.NEd, st.Sec.Area, r) : 0;
            bool full = nud > 0 && (idx == 0 || r.Class == Ductility.DCH) && st.Sec.Steel is null;   // çelik–beton: EN 1998-1 7.6
            var held = full ? Confinement.Restrained(st.Sec, b.Bars, hoops, d) : new List<P2>();
            bool Ok(int dd, double sp)
            {
                double w = SectionDesign.OmegaWd(st.Sec, hoops, dd, sp, cover, r);
                if (w < omin) return false;
                if (!full) return true;
                var (an, asf) = Confinement.Alpha(st.Sec, held, sp, cover, dd, spiral);
                return an * asf * w >= Confinement.Need(st.Sec, nud, cover, dd, r);
            }
            while (!Ok(d, sc) && sc - r.SpacingStep >= 50) sc -= r.SpacingStep;
            // hap < 10 cm vështirë për t'u betonuar: Ø10 në vend të Ø8 (p.sh. kolonat rrethore, ωwd)
            if (sc < 100 && d < 10)
            {
                int d2 = 10; double sc2 = z.SCrit;
                while (!Ok(d2, sc2) && sc2 - r.SpacingStep >= 50) sc2 -= r.SpacingStep;
                if (sc2 > sc || (!Ok(d, sc) && Ok(d2, sc2)))
                {
                    log.Add($"Kolona te {s.Where} {st.BaseName}: ngujimi kërkon Ø{d}/{sc / 10:0.#} – u përdor Ø{d2}/{sc2 / 10:0.#}.");
                    d = d2; sc = sc2;
                }
            }
            // prerja nga kapaciteti (EC8 5.4.2.3): Asw/s·z·fyd·cotθ ≥ VEd në zonat kritike dhe në mes të katit (VEd nuk ndryshon me lartësinë)
            double sNorm = z.SNormal;
            if (vEd?.Select(q => q.V).DefaultIfEmpty(0).Max() is > 0 and var vMax)
            {
                double nMin = Capacity.NMin(st.Col.Req);
                double SV(int dd) => vEd!.Min(q => Capacity.MaxSpacing(st.Sec, hoops, dd, b.MaxDia, nMin, q.V, q.U, cover, r));
                double sv = SV(d);
                if (sv <= 0)
                    log.Add($"Kolona te {s.Where} {st.BaseName}: VEd = {vMax:0} kN > VRd,max – rrit seksionin (EC2 6.2.3).");
                else if (sv < sc)
                {
                    if (sv < 75 && d < 10 && SV(10) > sv) { d = 10; sv = SV(10); }
                    if (sv < 50 && d < 12 && SV(12) > sv) { d = 12; sv = SV(12); }
                    sc = Math.Max(50, Num.Down(Math.Min(sc, sv), r.SpacingStep));
                    log.Add($"Kolona te {s.Where} {st.BaseName}: prerja nga {(cap ? "kapaciteti" : "analiza")} VEd = {vMax:0} kN → stafa Ø{d}/{sc / 10:0.#} në zonat kritike.");
                }
                if (sv > 0) sNorm = Math.Max(50, Num.Down(Math.Min(sNorm, sv), r.SpacingStep));
            }
            if (!Ok(d, sc))
                log.Add($"Kolona te {s.Where} {st.BaseName}: ngujimi nuk plotësohet edhe me Ø{d}/{sc:0}" +
                        (full ? $" (νd = {nud:0.00}) – rrit seksionin ose shto stafa të brendshme." : " – përdor Ø10."));
            z = z with { SCrit = sc, SNormal = Math.Max(sNorm, sc) };
        }
        // EC8 5.6.3(3)(4): në mbivendosje s ≤ min(h/4; 100) dhe Ast ≥ s·dbL/50 (me Ø-në përfundimtare të stafës)
        if (lap > 0)
            z = z with { SLap = sLapManual > 0 ? sLapManual : Math.Min(z.SCrit, ColumnDesign.LapSpacing(st.Sec.MinDim, lz!.Value.DbL, d, r)) };
        // mbivendosjet e copave të zhvendosura në mes të katit (Objekti D): i njëjti hap në gjithë mbivendosjen;
        // kur mbivendosja hyn në zonën kritike, edhe hapi kritik ulet
        var mids = Columns.MidLaps(s, idx0)
                          .Select(ml => (ml.Z0, ml.Z1, S: Math.Min(z.SNormal, ColumnDesign.LapSpacing(st.Sec.MinDim, ml.DbL, d, r)), N: "mbivendosja në mes")).ToList();
        // te trau i ndërmjetëm: zona kritike mbi dhe nën të
        if (!z.AllCritical) mids.AddRange(st.Mid.Select(m => (m.Bot - z.Lcr, m.Top + z.Lcr, z.SCrit, "kritike te trau i ndërmjetëm")));
        foreach (var ml in mids)
            if (ml.Z0 < st.Z0 + z.Lcr + r.FirstStirrup || ml.Z1 > st.Z1 - st.JointDepth - z.Lcr)
                z = z with { SCrit = Math.Min(z.SCrit, ml.S) };
        // kthesa nën soletë: hapi lart që forca tërthore të mbahet nga stafat ±150 mm rreth kthesës
        double sTop = z.SCrit;
        if (crank.Fu > 0 || crank.Fv > 0)
        {
            double sReq = Math.Min(ColumnDesign.CrankSpacing(crank.Fu, ColumnDesign.Legs(hoops, new P2(1, 0), st.Sec), d, r),
                                   ColumnDesign.CrankSpacing(crank.Fv, ColumnDesign.Legs(hoops, new P2(0, 1), st.Sec), d, r));
            if (sReq < sTop)
            {
                sTop = Math.Max(50, Num.Down(sReq, r.SpacingStep));
                if (sReq < 50) log.Add($"Kolona te {s.Where} {st.BaseName}: forca e kthesës kërkon hap {sReq:0} mm – shto stafa të brendshme ose përdor Ø10.");
            }
        }

        // nyja: hapi i zonës kritike (EC8 5.4.3.3(1)); i dyfishuar ≤ 150 kur trarët hyjnë nga katër anët (5.4.3.3(2));
        // DCH: Ash·fywd ≥ γRd·(As1 + As2)·fyd·(1 − 0.8νd) (5.5.3.3(4))
        double sJ = sTop;
        if (manual is null && st.JointDepth > 0)
        {
            bool crankHere = crank.Fu > 0 || crank.Fv > 0;
            if (r.Class == Ductility.DCM && !crankHere && Capacity.FourSided(p, s, st))
                sJ = Math.Max(sTop, Math.Min(Num.Down(2 * z.SCrit, r.SpacingStep), 150));
            if (r.Class == Ductility.DCH && Capacity.JointBeams(p, s, st, r) is { Count: > 0 } jb)
            {
                double nudUp = idx0 + 1 < s.Storeys.Count && s.Storeys[idx0 + 1].Col.Req is { NEd: > 0 } qu
                    ? Confinement.Nu(qu.NEd, s.Storeys[idx0 + 1].Sec.Area, r) : 0;
                foreach (var (_, dg) in Capacity.Dirs(s, jb))
                {
                    if (Capacity.JointSteel(jb, dg) is not { } js) continue;
                    double ash = Capacity.AshNeed(js.As12, js.As2, js.Interior, nudUp, r);
                    double legs = ColumnDesign.Legs(hoops, Capacity.ToLocal(s, dg), st.Sec);
                    double hjw = js.Hb - 2 * (p.Info.CoverBeam + r.StirrupDia + 10);
                    if (legs <= 0 || hjw <= 0 || ash <= 0) continue;
                    int layers = (int)Math.Ceiling(ash / (legs * Urim.Area(d)) - 1e-9);
                    // në nyje hyjnë më së shumti (min(jd, hb) − f)/50 + 1 shtresa: kur s'mjaftojnë, Ø më i madh (10 → 12)
                    int fit = (int)Math.Floor((Math.Min(st.JointDepth, js.Hb) - r.FirstStirrup) / 50.0) + 1;   // brenda lartësisë së traut (trari i sheshtë te nyja me tra të lartë)
                    while (layers > fit && d < 12)
                    {
                        d += 2;
                        layers = (int)Math.Ceiling(ash / (legs * Urim.Area(d)) - 1e-9);
                        log.Add($"Kolona te {s.Where} {st.BaseName}: Ash në nyjen {st.TopName} kërkon stafa Ø{d} (EC8 5.5.3.3).");
                    }
                    double sa = Math.Max(50, Num.Down(hjw / Math.Max(layers, 1), r.SpacingStep));
                    if (sa < sJ) sJ = sa;
                }
            }
        }

        // me dorë: hapi i zonës kritike lart dhe i nyjes
        if (sTopManual > 0) { sTop = sTopManual; sJ = sTopManual; }

        // kolona e pjerrët: stafat horizontale (praktikë); kufijtë e hapit vlejnë sipas boshtit (s/cosθ), prandaj hapi
        // vertikal = s·cosθ, rrumbullakuar poshtë në 5 mm
        if (st.Inclined && manual is null)
        {
            double ct = st.CosTheta;
            double V(double x) => x <= 0 ? x : Math.Max(50, Num.Down(x * ct, 5));
            z = z with { SCrit = V(z.SCrit), SNormal = V(z.SNormal), SLap = V(z.SLap) };
            sTop = V(sTop); sJ = V(sJ);
            log.Add($"Kolona te {s.Where} {st.BaseName}: e pjerrët θ = {st.ThetaDeg:0.0}° – hapat vertikalë të stafave = s·cosθ ({Num.F(z.SCrit / 10, "0.#")}/{Num.F(z.SNormal / 10, "0.#")} cm).");
        }

        // zonat: [mbivendosja] + kritike poshtë | mes | kritike lart + nyja; hapat të njëpasnjëshëm pa boshllëqe
        // kufijtë e tërhequr me dorë te "Armimi": vendosen siç janë, kontrolli i krahason me lcr
        double lcrB = zoneBot > 0 ? zoneBot : z.Lcr, lcrT = zoneTop > 0 ? zoneTop : z.Lcr; if (zoneBot > 0 || zoneTop > 0) z = z with { AllCritical = false };
        double f = r.FirstStirrup;
        double zA = st.Z0 + f, zD = st.Z1 - f;
        var topZones = new List<(double z0, double z1, double s, string n)>();
        double s3;
        if (Math.Abs(sJ - sTop) > 1)
        {
            // nyja me hapin e vet, pastaj lcr nën të me sTop. Stafa e parë e nyjes rri te faqja e traut ose sipër saj:
            // hapi i nyjes (p.sh. i dyfishuar ≤ 150 mm, EC8 5.4.3.3(2)) nuk zbret në zonën kritike të kolonës
            int cj = (int)Math.Floor((st.JointDepth - f) / sJ + 1e-9) + 1;
            double zj = zD - (cj - 1) * sJ;
            int ct = (int)Math.Ceiling((zj - (st.Z1 - st.JointDepth - lcrT)) / sTop - 1e-9);
            s3 = zj - Math.Max(ct, 0) * sTop;
            if (ct >= 1) topZones.Add((s3, zj - sTop, sTop, "kritike lart"));
            topZones.Add((zj, zD, sJ, "nyja"));
            if (ct < 1) s3 = zj;
        }
        else
        {
            int c3 = (int)Math.Ceiling((st.JointDepth + lcrT - f) / sTop - 1e-9) + 1;    // mbulon nyjen + lcr
            s3 = zD - (c3 - 1) * sTop;
            topZones.Add((s3, zD, sTop, "kritike lart"));
        }
        var zones = new List<(double z0, double z1, double s, string n)>();
        double e1;                                                                    // stafa e fundit e zonave poshtë
        if (lap > 0 && z.SLap > 0)
        {
            // mbivendosja me hapin e saj (EC8 5.6.3), pastaj pjesa e lcr që mbetet sipër saj
            double lapTop = Math.Min(st.Z0 + lap, zD);
            int cl = (int)Math.Ceiling((lapTop - zA) / z.SLap - 1e-9) + 1;
            e1 = zA + (cl - 1) * z.SLap;
            zones.Add((zA, e1, z.SLap, "mbivendosja"));
            int cc = (int)Math.Ceiling((st.Z0 + lcrB - e1) / z.SCrit - 1e-9);
            if (cc >= 1) { zones.Add((e1 + z.SCrit, e1 + cc * z.SCrit, z.SCrit, "kritike poshtë")); e1 += cc * z.SCrit; }
        }
        else
        {
            int c1 = (int)Math.Ceiling((lcrB - f) / z.SCrit - 1e-9) + 1;            // mbulon [Z0, Z0+lcr]
            e1 = zA + (c1 - 1) * z.SCrit;
        }
        int c2 = (int)Math.Floor((s3 - e1 - 1e-6) / z.SNormal);                      // stafat e mesit
        if (z.AllCritical || s3 - e1 <= 2 * z.SCrit || c2 < 1)
        {
            double sa = Math.Min(z.SCrit, Math.Min(sTop, sJ));
            if (zones.Count == 0)
            {
                // kur hapi nuk e ndan saktë lartësinë, stafa e fundit mbetet në beton: kolona që vazhdon e mban deri te kuota e katit, përndryshe deri te mbulesa;
                // kur as atje nuk nxë, hapësira e fundit del më e vogël (gjatësia e zonës në shumëfish të 5 cm)
                double most = idx0 + 1 < s.Storeys.Count ? st.Z1 - 10 : Math.Max(zD, st.Z1 - p.Info.CoverColumn - d / 2.0);
                int c = (int)Math.Ceiling((zD - zA) / sa - 1e-9); if (zA + c * sa > most) c--; double e0 = zA + c * sa, zL = zA + Num.Down(most - zA, 50);
                zones.Add((zA, e0, sa, "kritike")); if (zL - e0 >= 50) zones.Add((zL, zL, sa, "kritike"));
            }
            else
            {
                // pas mbivendosjes: deri te stafa e fundit (zD), me hap ≤ sa
                int c = (int)Math.Ceiling((zD - e1) / sa - 1e-9);
                if (c >= 1) zones.Add((zD - (c - 1) * sa, zD, sa, "kritike"));
            }
        }
        else
        {
            if (zones.Count == 0) zones.Add((zA, e1, z.SCrit, "kritike poshtë"));
            // mesi me hapin normal; mbivendosjet në mes të katit me hapin e tyre
            double cur = e1;
            foreach (var ml in mids.Where(x => x.Z1 > e1 && x.Z0 < s3).OrderBy(x => x.Z0))
            {
                // mes zonës së dendur dhe mbivendosjes më pak se tre hapa normalë: zona e dendur vazhdon pa ndërprerje
                // (një zonë normale me 1–2 stafa vetëm sa copëton krehrin)
                int cn = (int)Math.Floor((ml.Z0 - cur - 1e-6) / z.SNormal);
                if (cn >= 3) { zones.Add((cur + z.SNormal, cur + cn * z.SNormal, z.SNormal, "mesi")); cur += cn * z.SNormal; }
                double lt = Math.Min(ml.Z1, s3 - ml.S);
                if (s3 - lt < 3 * z.SNormal + 1) lt = s3 - ml.S;
                int cl = (int)Math.Ceiling((lt - cur) / ml.S - 1e-9);
                if (cl >= 1) { zones.Add((cur + ml.S, cur + cl * ml.S, ml.S, ml.N)); cur += cl * ml.S; }
            }
            int cm = (int)Math.Floor((s3 - cur - 1e-6) / z.SNormal);
            if (cm >= 1) zones.Add((cur + z.SNormal, cur + cm * z.SNormal, z.SNormal, "mesi"));
            zones.AddRange(topZones);
        }

        int k = 0;
        var valid = zones.Where(zn => zn.z1 - zn.z0 >= 0).ToList();
        for (int zi = 0; zi < valid.Count; zi++)
        {
            var zn = valid[zi];
            double len = zn.z1 - zn.z0;
            int cnt = (int)Math.Round(len / zn.s) + 1;
            foreach (var hp in hoops)
            {
                var pts = hp.Corners.Select(c => s.Global(c.X, c.Y, zn.z0)).ToList();
                if (!hp.Open) pts.Add(pts[0]);
                bool sp = spiral && hp.Round;
                var set = new RebarSet
                {
                    Id = $"{st.Col.Id}-S{++k}", Dia = d, Count = cnt, Spacing = zn.s, Shape = sp ? "spirale" : hp.Round ? "rreth" : hp.Open ? "C" : "stafe",
                    // kolona e pjerrët: qendra e stafave ndjek boshtin (zhvendosja nga stafa e parë te e fundit)
                    Curve = pts, Dist = s.Global(0, 0, zn.z1) - s.Global(0, 0, zn.z0), Partition = "G1-KOLONA",
                    Comment = $"{st.Col.Mark} {st.BaseName}".Trim(),
                    HooksAlternate = !sp, Zone = zn.n,
                };
                if (sp)
                {
                    // spiralja e zonës: një copë nga rrotulla me hapin e zonës, cnt spira × √((πD0)² + s²);
                    // në fund dhe në krye të katit 1.5 spira të sheshta (ankorimi); te zona e mëparshme mbivendoset 1 spirë.
                    double turn = hp.Perimeter;
                    double tot = cnt * Math.Sqrt(turn * turn + zn.s * zn.s);
                    tot += zi == 0 ? r.SpiralEndTurns * turn : turn;
                    if (zi == valid.Count - 1) tot += r.SpiralEndTurns * turn;
                    set.Length = Num.Up(tot, r.LengthStep);
                }
                else
                    set.Length = Num.Up(hp.Perimeter + hp.Lap + 2 * r.StirrupHook(d), r.LengthStep);   // tepria shkon te grepat
                st.Col.Rebar.Add(set);
            }
        }
    }
}
