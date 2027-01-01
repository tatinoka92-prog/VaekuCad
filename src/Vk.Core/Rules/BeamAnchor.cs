using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Ankorimi i shufrave të sipërme që mbarojnë në mbështetjen e skajit ose te nyja e ndarë (EC2 8.4.2–8.4.4, EC8 5.6.1, 5.6.2.2(1)P).
/// Gjatësia matet nga faqja e mbështetjes përgjatë shufrës: pjesa horizontale te gjysma e sipërme ka lidhje të dobët (η1 = 0.7 kur h &gt; 25 cm),
/// këmba vertikale lidhje të mirë (fig. 8.2a); kërkohet α1·(Ø/4)·σsd/fbd me α1 = 0.7 vetëm kur cd = min(a/2; c1) &gt; 3Ø (Tab. 8.2).
/// σsd = fyd·As,nev/As,vend kur As,nev dihet; te nyjet e tërmetit (kolona, muri në drejtim të traut) pa As,nev nga analiza (edhe kur ka vetëm vlerësimin e ngarkesave) merret fyd, te trau mbi tra dhe te muri tërthor vlerësimi, jo më pak se ¼ e hekurit të mesit (9.2.1.2(1)).
/// </summary>
public static class BeamAnchor
{
    /// <summary>Një bashkësi shufrash: Have dhe Need me lidhje të mirë (mm), α1 dhe pjesa σsd/fyd.</summary>
    public sealed record Row(BeamSupport Support, bool Left, RebarSet Bar, double Have, double Need, double Alpha1, double Use)
    {
        public bool Ok => Have >= Need - 10 || Shared;
        /// <summary>Kjo shufër ka më pak se gjatësia e plotë, por bashkë me të tjerat e mbajnë forcën (secila sipas lidhjes që ka, EC2 9.2.1.3(3)).</summary>
        public bool Shared { get; init; }
        /// <summary>Shufra qëndron mbi vetë mbështetjen: poshtë traut ka betonin e saj.</summary>
        internal bool Over { get; init; } = true;
        /// <summary>Hekuri (mm², me fyd) që duhet të mbajnë bashkë shufrat me këmbë.</summary>
        internal double Target { get; init; }
        /// <summary>Nyja e tërmetit pa forca nga analiza: ato mbi mbështetje ankorohen me fyd, ato anash saj mbajnë sa lidhja që kanë.</summary>
        internal bool Joint { get; init; }
    }

    /// <summary>Rregullat për shufrën që ankorohet ose kalon te kjo mbështetje: betoni më i dobët i traut dhe i kolonës, murit a traut që e mban.</summary>
    internal static Urim In(Urim r, BeamLine ln, BeamSupport s) => s.El is { } e ? r.Of(ln.Elements.Append(e)) : r;

    /// <summary>Nyja plastike e traut: te kolona dhe te muri në drejtim të traut. Muri tërthor përkulet jashtë planit të vet dhe nuk e mban momentin e saj.</summary>
    internal static bool Hinge(BeamLine ln, BeamSupport sup) => sup.Kind == SupportKind.Column || sup is { Kind: SupportKind.Wall, El: { } wl } && Math.Abs((wl.P2.XY - wl.P1.XY).Unit.Dot(ln.U)) > 0.7;

    /// <param name="own">Shufrat gjatësore që punojnë në këtë hapësirë.</param>
    public static List<Row> Top(BeamLine ln, BeamSpan sp, IReadOnlyList<RebarSet> own, double cover, Urim r)
    {
        var res = new List<Row>(); if (sp.El.Ground is not null || Footings.IsRib(sp.El) || sp.H <= 0) return res;
        var bars = own.Where(x => x.Part != BeamPart.Side && !BeamPart.IsStirrup(x.Part) && x.Curve.Count > 1).Select(x => (Bar: x, Q: x.Curve.Select(c => sp.Loc(ln.PlanOf(c), c.Z)).ToList())).ToList();
        foreach (bool left in new[] { true, false })
        {
            if ((left ? sp.Left : sp.Right) is not { Kind: SupportKind.Column or SupportKind.Wall or SupportKind.Beam, W: > 0 } sup) continue;
            double face = left ? sp.Face0 : sp.Face1, dir = left ? -1 : 1;
            var cross = bars.Select(b => { var (l, leg) = Past(b.Q, face, dir, sp.H, r.Class == Ductility.DCH ? 5 * b.Bar.Dia : 0); return (b.Bar, Len: l, Leg: leg, Ends: left ? b.Q.Min(q => q.S) >= sup.Lo - 1 : b.Q.Max(q => q.S) <= sup.Hi + 1); }).Where(b => b.Len > 0).ToList();
            var ends = cross.Where(b => b.Ends).ToList(); if (ends.Count == 0) continue;
            double gap = Checks.Checker.ClearGap(ln, cross.Select(b => b.Bar).ToList(), face - dir * 50, r).Gap;
            double A1(RebarSet x) => Math.Min(gap / 2, Beside(ln, sp, sup, x, left, cover + r.StirrupDia, 3 * x.Dia + 1, false)) > 3 * x.Dia ? 0.7 : 1;
            double fck = In(r, ln, sup).Fck; double Lb(RebarSet x) => Eurocode.LbRqd(x.Dia, fck, r.Fyk); double As(RebarSet x) => Math.Max(1, x.Count) * Urim.Area(x.Dia);
            // ankorohen ato me këmbë; të drejtat që mbarojnë te mbështetja dhe ato që kalojnë mbajnë pjesën e tyre
            var legs = ends.Any(b => b.Leg) ? ends.Where(b => b.Leg).ToList() : ends; var rest = cross.Except(legs).ToList();
            double prov = legs.Sum(b => As(b.Bar)), held = rest.Sum(b => As(b.Bar) * (b.Ends ? Math.Min(1, b.Len / Lb(b.Bar)) : 1));
            double bot = bars.Where(b => !BeamPart.IsTop(b.Bar.Part) && b.Q.Any(q => q.S < sp.Mid) && b.Q.Any(q => q.S > sp.Mid) && b.Q.Average(q => q.Zr) < -sp.H / 2).Sum(b => As(b.Bar));
            bool hinge = sup.Critical && Hinge(ln, sup);
            double need = sp.Req.Known && !(sp.Req.Est && hinge) ? Math.Max(left ? sp.Req.TopI : sp.Req.TopJ, hinge ? 0 : 0.25 * sp.Req.BotM) - held : hinge ? prov : 0.25 * bot - held, use = Math.Clamp(need / Math.Max(prov, 1), 0, 1);
            // trau më i gjerë se kolona: shufrat anash saj kanë vetëm betonin e traut tërthor (këmba jashtë stafave të kolonës, EC8 5.6.2.2(1)P). Te nyja e tërmetit
            // ankorohen me fyd ato mbi kolonën; të gjitha bashkë mbajnë sa kërkon vlerësimi, dhe të paktën gjysmën e hekurit
            bool joint = hinge && !(sp.Req.Known && !sp.Req.Est); double target = joint ? Math.Max(sp.Req.Known ? (left ? sp.Req.TopI : sp.Req.TopJ) - held : 0, 0.5 * prov) : use * prov;
            res.AddRange(Share(legs.Select(x => { double a1 = A1(x.Bar), lb = Lb(x.Bar) * use; return new Row(sup, left, x.Bar, x.Len, Math.Max(a1 * lb, Math.Max(0.3 * lb, Math.Max(10 * x.Bar.Dia, 100))), a1, use) { Over = !joint || Over(ln, sp, sup, x.Bar, left, cover), Target = target, Joint = joint }; }).ToList()));
        }
        return res;
    }

    /// <summary>
    /// Sa pjesë e momentit të vlerësuar mbahet nga shufrat ashtu siç ankorohen te ky skaj, kur kjo është më pak se sa duhet; 1 kur mbahet, ose kur ulja e momentit nuk
    /// e ndihmon (hekuri më i pakët, shufra mbi kolonë që nuk arrin fyd). Share: forca që mbajnë mesatarisht, pjesë e fyd.
    /// </summary>
    internal static (double Held, double Share) Grip(IReadOnlyList<Row> rows)
    {
        if (rows.Count == 0 || rows.All(a => a.Ok) || rows.Any(a => a.Joint && a.Over && !a.Ok)) return (1, 1); double As(Row a) => Math.Max(1, a.Bar.Count) * Urim.Area(a.Bar.Dia); double all = rows.Sum(a => As(a) * Math.Min(1, a.Have / a.Need * a.Use));
        return (Math.Min(1, all / Math.Max(rows[0].Target, 1)), all / rows.Sum(As));
    }

    /// <summary>A qëndron të paktën një nga shufrat mbi vetë mbështetjen: 10 cm nën tra, te këmba e saj, ka beton?</summary>
    static bool Over(BeamLine ln, BeamSpan sp, BeamSupport sup, RebarSet x, bool left, double cover)
    {
        var e = left ? x.Curve.MinBy(ln.PlanOf) : x.Curve.MaxBy(ln.PlanOf); double s = ln.PlanOf(e), z = sp.Plane(ln.SOf(e), -sp.H - 100).Y; return Lanes(ln, x).Any(v => Around(ln, sup, s, v, z, x.Dia, left, cover, true));
    }

    /// <summary>A ka beton rreth shufrës (këmbës) te kjo pikë: anash, nga faqja e jashtme dhe (këmba nën tra) nga ana e hapësirës, sa mbulesa.</summary>
    static bool Around(BeamLine ln, BeamSupport sup, double s, double v, double z, double d, bool left, double cover, bool alone = false)
    {
        double off = d / 2 + Math.Min(20, cover), far = left ? -off : off;
        bool In(double a, double b) => ln.Solid(sup, a, b, z, alone); return In(s, v + off) && In(s, v - off) && In(s + 0.7 * far, v + 0.7 * off) && In(s + 0.7 * far, v - 0.7 * off) && (alone || In(s - far, v));
    }

    /// <summary>
    /// Shufrat që nuk kanë gjatësinë e plotë mbajnë aq sa lidhja që kanë (forca rritet drejt përgjatë ankorimit): mjafton që të gjitha bashkë ta mbajnë
    /// forcën, dhe secila të ketë gjatësinë më të vogël të lejuar.
    /// </summary>
    static List<Row> Share(List<Row> rows)
    {
        if (rows.All(x => x.Ok) || rows.Any(x => x.Joint && x.Over && !x.Ok)) return rows; double As(Row x) => Math.Max(1, x.Bar.Count) * Urim.Area(x.Bar.Dia); double use = rows[0].Use;
        if (use < 0.01 || rows.Any(x => x.Have < Math.Max(0.3 * x.Need / x.Alpha1, Math.Max(10 * x.Bar.Dia, 100)) - 10)) return rows;
        return rows.Sum(x => As(x) * Math.Min(1, x.Have / x.Need * use)) < rows[0].Target * 0.99 ? rows : rows.Select(x => x.Ok ? x : x with { Shared = true }).ToList();
    }

    /// <summary>
    /// Betoni anash shufrës së skajit te përkulja (c1, Tab. 8.2): mbulesa e traut, aq sa kolona del më e gjerë, dhe trau tërthor ose soleta kur e mbështjellin
    /// nyjen. Më i vogli i dy anëve, deri në <paramref name="most"/>.
    /// </summary>
    static double Beside(BeamLine ln, BeamSpan sp, BeamSupport sup, RebarSet x, bool left, double cover, double most, bool bottom)
    {
        double side = sup.Kind == SupportKind.Column ? 0 : 1e4; if (sup is { Kind: SupportKind.Column, El: { } col }) { var v = Beams.ColumnFootprint(col).Select(q => (q - ln.A).Dot(ln.V)).ToList(); side = Math.Min(v.Max(), -v.Min()) - sp.B / 2; }
        double own = cover + Math.Max(0, side); if (own > most || ln.Model is null) return own;
        var q = left ? x.Curve.MinBy(ln.PlanOf) : x.Curve.MaxBy(ln.PlanOf); double s = ln.PlanOf(q), z = bottom ? x.Curve.Min(c => c.Z) + 4 * x.Dia : x.Curve.Max(c => c.Z) - 4 * x.Dia; var vs = Lanes(ln, x); double k = own;
        while (k < most && ln.Solid(sup, s, vs.Max() + k + 10, z) && ln.Solid(sup, s, vs.Min() - k - 10, z)) k += 10; return k;
    }

    /// <summary>Pozitat anash (v) të shufrave të bashkësisë.</summary>
    static List<double> Lanes(BeamLine ln, RebarSet x)
    {
        double v = (x.Curve[0].XY - ln.A).Dot(ln.V), d = x.Dist.XY.Dot(ln.V); int n = Math.Max(1, x.Count); return Enumerable.Range(0, n).Select(i => v + (n > 1 ? d * i / (n - 1) : 0)).ToList();
    }

    /// <summary>
    /// Shufrat poshtë që mbarojnë te mbështetja (EC2 9.2.1.4(2), 9.2.1.5; te nyja e tërmetit EC8 5.6.2.2(1)P). Forca: FEd = VEd·cotθ/2 (al/z me stafa) ose hekuri
    /// poshtë që kërkon momenti pozitiv te faqja, më i madhi, jo më pak se ¼ e mesit (9.2.1.4(1)). Te kolona dhe te muri në drejtim të traut (nyja plastike) edhe
    /// gjysma e hekurit sipër, që tërmeti e tërheq kur ndërron shenjë (EC8 5.4.3.1.2(4)a); muri tërthor nuk mban moment. Lidhja e mirë në të gjithë gjatësinë.
    /// </summary>
    public static List<Row> Bottom(BeamLine ln, BeamSpan sp, IReadOnlyList<RebarSet> own, double cover, Urim r)
    {
        var res = new List<Row>(); if (sp.El.Ground is not null || Footings.IsRib(sp.El) || sp.H <= 0 || sp.Cantilever) return res;
        var bars = own.Where(x => x.Part != BeamPart.Side && !BeamPart.IsStirrup(x.Part) && x.Curve.Count > 1).Select(x => (Bar: x, Q: x.Curve.Select(c => sp.Loc(ln.PlanOf(c), c.Z)).ToList())).ToList();
        foreach (bool left in new[] { true, false })
        {
            if ((left ? sp.Left : sp.Right) is not { Kind: SupportKind.Column or SupportKind.Wall or SupportKind.Beam, W: > 0 } sup) continue;
            double face = left ? sp.Face0 : sp.Face1, dir = left ? -1 : 1; bool hinge = Hinge(ln, sup);
            var cross = bars.Select(b => { var (l, leg) = Past(b.Q, face, dir, sp.H, r.Class == Ductility.DCH && hinge ? 5 * b.Bar.Dia : 0, true); return (b.Bar, Len: l, Leg: leg, Ends: left ? b.Q.Min(q => q.S) >= sup.Lo - 1 : b.Q.Max(q => q.S) <= sup.Hi + 1); }).Where(b => b.Len > 0).ToList();
            var ends = cross.Where(b => b.Ends).ToList(); if (ends.Count == 0) continue;
            double gap = Checks.Checker.ClearGap(ln, cross.Select(b => b.Bar).ToList(), face - dir * 50, r).Gap;
            double A1(RebarSet x, bool leg) => leg && Math.Min(gap / 2, Beside(ln, sp, sup, x, left, cover + r.StirrupDia, 3 * x.Dia + 1, true)) > 3 * x.Dia ? 0.7 : 1;
            double fck = In(r, ln, sup).Fck; double Lb(RebarSet x) => Eurocode.LbRqd(x.Dia, fck, r.Fyk); double As(RebarSet x) => Math.Max(1, x.Count) * Urim.Area(x.Dia);
            var legs = ends.Any(b => b.Leg) ? ends.Where(b => b.Leg).ToList() : ends; var rest = cross.Except(legs).ToList();
            double prov = legs.Sum(b => As(b.Bar)), held = rest.Sum(b => As(b.Bar) * (b.Ends ? Math.Min(1, b.Len / Lb(b.Bar)) : 1)), fyd = r.Fyk / Eurocode.GammaS;
            double ved = sp.Req.F is { } f ? left ? f.VI : f.VJ : 0, tie = 1000 * Math.Abs(ved) * 0.5 * r.BeamCot / fyd;
            double mid = 0.25 * (sp.Req.Known ? sp.Req.BotM : bars.Where(b => b.Q.Any(q => q.S < sp.Mid) && b.Q.Any(q => q.S > sp.Mid) && b.Q.Average(q => q.Zr) < -sp.H / 2).Sum(b => As(b.Bar)));
            var es = Checks.Checker.EndSteel(ln, sp, cover); double half = hinge ? 0.5 * (left ? es.TopI : es.TopJ) : 0;
            double need = Math.Max(Math.Max(mid, half), Math.Max(tie, left ? sp.Req.BotI : sp.Req.BotJ)) - held, use = Math.Clamp(need / Math.Max(prov, 1), 0, 1);
            res.AddRange(Share(legs.Select(x => { double a1 = A1(x.Bar, x.Leg), lb = Lb(x.Bar) * use; return new Row(sup, left, x.Bar, x.Len, Math.Max(a1 * lb, Math.Max(0.3 * lb, Math.Max(10 * x.Bar.Dia, 100))), a1, use) { Target = use * prov }; }).ToList()));
        }
        return res;
    }

    /// <summary>Gjatësia pas faqes, me lidhje të mirë: horizontalja sipër × 0.7 (h &gt; 25 cm), këmba e plotë; 0 kur shufra s'e kalon faqen sipër (poshtë). DCH: matet nga 5Ø brenda.</summary>
    static (double Len, bool Leg) Past(List<(double S, double Zr)> q, double face, double dir, double h, double inside, bool bottom = false)
    {
        for (int i = 1; i < q.Count; i++)
        {
            var a = q[i - 1]; var b = q[i]; double ds = b.S - a.S, len = Math.Sqrt(ds * ds + (b.Zr - a.Zr) * (b.Zr - a.Zr));
            if (Math.Abs(ds) < 0.71 * len || (a.S - face) * (b.S - face) > 0 || (bottom ? Math.Min(a.Zr, b.Zr) > -h / 2 : Math.Max(a.Zr, b.Zr) < -h / 2)) continue;
            // nga pika e kalimit drejt mbështetjes
            int step = Math.Sign(ds) == Math.Sign(dir) ? 1 : -1; var p = (S: face, Zr: a.Zr + (b.Zr - a.Zr) * (face - a.S) / ds); double sum = 0, k = h > 250 && !bottom ? 0.7 : 1; bool leg = false;
            for (int j = step > 0 ? i : i - 1; j >= 0 && j < q.Count; j += step)
            {
                double l = Math.Sqrt((q[j].S - p.S) * (q[j].S - p.S) + (q[j].Zr - p.Zr) * (q[j].Zr - p.Zr)); bool v = Math.Abs(q[j].S - p.S) < 0.71 * l; leg |= v && l > 90; sum += v ? l : k * l; p = q[j];
            }
            return (Math.Max(0, sum - k * inside), leg);
        }
        return (0, false);
    }

    /// <summary>
    /// Te skaji mbi tra këmba nuk del poshtë traut kryesor: sa herë më shumë hekur sipër duhet që lidhja e mundshme (0.7·gjerësia + këmba deri te mbulesa) ta
    /// mbajë forcën, σsd = fyd·As,nev/As,vend.
    /// </summary>
    public static double OnBeam(BeamLine ln, BeamSpan s, BeamSupport x, double d, double cover, double dst, Urim r)
    {
        if (x is not { Kind: SupportKind.Beam, W: > 0, El: { } g } || s.Sloped) return 1; double top = ln.TopAtSupport(x) - cover - dst - d / 2, leg = Math.Max(BeamDetailer.Leg(s.H, cover, dst), Num.Down(top - (Math.Min(g.P1.Z, g.P2.Z) - g.H + cover + dst), 50));
        return Math.Max(1, Eurocode.LbRqd(d, r.Fck, r.Fyk) / ((s.H > 250 ? 0.7 : 1) * (x.W - cover - dst - d / 2) + leg));
    }

    /// <summary>
    /// Këmbët sipër te mbështetjet e hapësirës zbresin aq sa e kërkon ankorimi. Te trau më i gjerë se kolona shufrat anash saj nuk kanë beton poshtë traut:
    /// këmba e tyre mbetet brenda traut dhe ato mbi kolonën zbresin më shumë, derisa të gjitha bashkë e mbajnë forcën; kur një bashkësi ka shufra të të dy
    /// llojeve, ndahet, por vetëm nëse kështu forca mbahet.
    /// </summary>
    public static void Hold(BeamLine ln, BeamSpan sp, double cover, double dst, Urim r, Func<IReadOnlyList<RebarSet>> own)
    {
        foreach (bool left in new[] { true, false })
        {
            List<Row> Rows() => Top(ln, sp, own(), cover, r).Where(a => a.Left == left).ToList();
            var rows = Rows(); foreach (var a in rows) if (!a.Ok) Lengthen(ln, a, a.Need - a.Have, cover, dst, r); if ((rows = Rows()).All(a => a.Ok)) continue;
            double As(Row a) => Math.Max(1, a.Bar.Count) * Urim.Area(a.Bar.Dia); double use = rows[0].Use; if (use < 0.01) continue;
            // sa mban secila kur këmbët mbi kolonën zbresin deri te gjatësia e plotë: nëse nuk mjafton, zgjedh projektuesi Ø tjetër
            double Held(Row a) => Math.Min(1, a.Have / a.Need * use); double Most(Row a) { var v = Lanes(ln, a.Bar); return As(a) * v.Average(x => Room(ln, a, x, cover, dst, 50) >= 50 ? 1 : Held(a)); }
            if (rows.Sum(Most) < rows[0].Target * 0.99 && !(sp.Req.Est && ln.Kin is null)) continue;      // momenti i vlerësuar mund të ulet pastaj sa ta mbajnë
            foreach (var a in rows)
            {
                var v = Lanes(ln, a.Bar); var on = v.Select(x => Room(ln, a, x, cover, dst, 50) >= 50).ToList(); if (on.All(x => x == on[0]) || ln.Elements.FirstOrDefault(e => e.Rebar.Contains(a.Bar)) is not { } el) continue;
                int at = el.Rebar.IndexOf(a.Bar); el.Rebar.RemoveAt(at); int k = 0; double dx = v.Count > 1 ? v[1] - v[0] : 0; var groups = new List<List<int>> { Enumerable.Range(0, v.Count).Where(i => on[i]).ToList() };
                var off = Enumerable.Range(0, v.Count).Where(i => !on[i]).ToList(); if (off.Count <= 2 || off.Zip(off.Skip(1), (i, j) => j - i).Distinct().Count() == 1) groups.Add(off); else groups.AddRange(off.Select(i => new List<int> { i }));
                foreach (var g in groups)
                {
                    var c = a.Bar.Copy(); c.Id = a.Bar.Id + (k == 0 ? "" : "-" + k); k++; var move = new P3(ln.V.X, ln.V.Y, 0) * (v[g[0]] - v[0]); double d = v[g[^1]] - v[g[0]];
                    c.Curve = a.Bar.Curve.Select(q => q + move).ToList(); c.Count = g.Count; c.Dist = new P3(ln.V.X, ln.V.Y, 0) * d; c.Spacing = g.Count > 1 ? Math.Round(Math.Abs(d) / (g.Count - 1)) : 0; el.Rebar.Insert(at++, c);
                }
            }
            for (int it = 0; it < 40; it++)
            {
                rows = Rows(); if (rows.Count == 0 || rows.All(a => a.Ok)) break;
                bool any = false; foreach (var a in rows.Where(a => a.Have / a.Need * use < 1)) any |= Lengthen(ln, a, 50, cover, dst, r); if (!any) break;
            }
        }
    }

    /// <summary>Sa mund të zbresë më tej këmba e shufrës në pozitën v (deri në <paramref name="most"/>): vetëm ku poshtë traut ka beton rreth saj.</summary>
    static double Room(BeamLine ln, Row a, double v, double cover, double dst, double most)
    {
        var x = a.Bar; if (x.Curve.Count < 3) return 0; var e = a.Left ? x.Curve.MinBy(ln.PlanOf) : x.Curve.MaxBy(ln.PlanOf); double s = ln.PlanOf(e), z = new[] { x.Curve[0], x.Curve[^1] }.MinBy(q => Math.Abs(ln.PlanOf(q) - s)).Z, k = 0;
        if (a.Support is { Kind: SupportKind.Beam, El: { } g }) most = Math.Min(most, Num.Down(z - (Math.Min(g.P1.Z, g.P2.Z) - g.H + cover + dst), 50));
        while (k < most && Around(ln, a.Support, s, v, z - k - 50, x.Dia, a.Left, cover)) k += 50; return Math.Min(k, most);
    }

    /// <summary>A ka vend këmba e kësaj bashkësie të zbresë edhe 5 cm (përndryshe ndihmon vetëm Ø ose seksioni)?</summary>
    internal static bool CanDrop(BeamLine ln, Row a, double cover, double dst) => Lanes(ln, a.Bar).Any(v => Room(ln, a, v, cover, dst, 50) >= 50);

    /// <summary>
    /// Zgjat këmbën poshtë me hapa 5 cm derisa ankorimi mjafton (te kolona dhe muri këmba vazhdon poshtë traut, te trau kryesor deri te mbulesa e tij).
    /// Kthen false kur shufra s'ka këmbë, s'ka vend, ose do dilte mbi gjatësinë e lejuar.
    /// </summary>
    static bool Lengthen(BeamLine ln, Row a, double by, double cover, double dst, Urim r)
    {
        var x = a.Bar; int n = x.Curve.Count; if (n < 3) return false;
        bool first = ln.SOf(x.Curve[0]) < ln.SOf(x.Curve[^1]) == a.Left; int e = first ? 0 : n - 1, b = first ? 1 : n - 2; var leg = x.Curve[e] - x.Curve[b];
        if (leg.Z >= 0 || leg.XY.Len > 0.5 * -leg.Z) return false;
        double add = Num.Up(by, 50); add = Math.Min(add, Lanes(ln, x).Min(v => Room(ln, a, v, cover, dst, add)));
        if (add < 50 || x.BarLength + add > r.MaxBarLength + 1) return false;
        x.Curve[e] = x.Curve[e] - new P3(0, 0, add); if (x.Length > 0) x.Length += add;
        return true;
    }
}
