using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Ankorimi i shufrave të sipërme që mbarojnë në mbështetjen e skajit ose te nyja e ndarë (EC2 8.4.2–8.4.4, EC8 5.6.1, 5.6.2.2(1)P).
/// Gjatësia matet nga faqja e mbështetjes përgjatë shufrës: pjesa horizontale te gjysma e sipërme ka lidhje të dobët (η1 = 0.7 kur h &gt; 25 cm),
/// këmba vertikale lidhje të mirë (fig. 8.2a); kërkohet α1·(Ø/4)·σsd/fbd me α1 = 0.7 vetëm kur cd = min(a/2; c1) &gt; 3Ø (Tab. 8.2).
/// σsd = fyd·As,nev/As,vend kur As,nev dihet; te nyjet e tërmetit pa As,nev nga analiza (edhe kur ka vetëm vlerësimin e ngarkesave) merret fyd, te trau mbi tra ¼ e hekurit të mesit (9.2.1.2(1)).
/// </summary>
public static class BeamAnchor
{
    /// <summary>Një bashkësi shufrash: Have dhe Need me lidhje të mirë (mm), α1 dhe pjesa σsd/fyd.</summary>
    public sealed record Row(BeamSupport Support, bool Left, RebarSet Bar, double Have, double Need, double Alpha1, double Use)
    {
        public bool Ok => Have >= Need - 10;
    }

    /// <summary>Rregullat për shufrën që ankorohet ose kalon te kjo mbështetje: betoni më i dobët i traut dhe i kolonës, murit a traut që e mban.</summary>
    internal static Urim In(Urim r, BeamLine ln, BeamSupport s) => s.El is { } e ? r.Of(ln.Elements.Append(e)) : r;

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
            double gap = Checks.Checker.ClearGap(ln, cross.Select(b => b.Bar).ToList(), face - dir * 50, r).Gap, side = 1e4;
            if (sup is { Kind: SupportKind.Column, El: { } col }) { var v = Beams.ColumnFootprint(col).Select(q => (q - ln.A).Dot(ln.V)).ToList(); side = Math.Min(v.Max(), -v.Min()) - sp.B / 2; }
            double A1(RebarSet x) => Math.Min(gap / 2, cover + r.StirrupDia + Math.Max(0, side)) > 3 * x.Dia ? 0.7 : 1;
            double fck = In(r, ln, sup).Fck; double Lb(RebarSet x) => Eurocode.LbRqd(x.Dia, fck, r.Fyk); double As(RebarSet x) => Math.Max(1, x.Count) * Urim.Area(x.Dia);
            // ankorohen ato me këmbë; të drejtat që mbarojnë te mbështetja dhe ato që kalojnë mbajnë pjesën e tyre
            var legs = ends.Any(b => b.Leg) ? ends.Where(b => b.Leg).ToList() : ends; var rest = cross.Except(legs).ToList();
            double prov = legs.Sum(b => As(b.Bar)), held = rest.Sum(b => As(b.Bar) * (b.Ends ? Math.Min(1, b.Len / Lb(b.Bar)) : 1));
            double bot = bars.Where(b => !BeamPart.IsTop(b.Bar.Part) && b.Q.Any(q => q.S < sp.Mid) && b.Q.Any(q => q.S > sp.Mid) && b.Q.Average(q => q.Zr) < -sp.H / 2).Sum(b => As(b.Bar));
            double need = sp.Req.Known && !(sp.Req.Est && sup.Critical) ? Math.Max(left ? sp.Req.TopI : sp.Req.TopJ, sup.Critical ? 0 : 0.25 * sp.Req.BotM) - held : sup.Critical ? prov : 0.25 * bot - held, use = Math.Clamp(need / Math.Max(prov, 1), 0, 1);
            foreach (var x in legs) { double a1 = A1(x.Bar), lb = Lb(x.Bar) * use; res.Add(new(sup, left, x.Bar, x.Len, Math.Max(a1 * lb, Math.Max(0.3 * lb, Math.Max(10 * x.Bar.Dia, 100))), a1, use)); }
        }
        return res;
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
            double face = left ? sp.Face0 : sp.Face1, dir = left ? -1 : 1; bool hinge = sup.Kind == SupportKind.Column || sup is { Kind: SupportKind.Wall, El: { } wl } && Math.Abs((wl.P2.XY - wl.P1.XY).Unit.Dot(ln.U)) > 0.7;
            var cross = bars.Select(b => { var (l, leg) = Past(b.Q, face, dir, sp.H, r.Class == Ductility.DCH && hinge ? 5 * b.Bar.Dia : 0, true); return (b.Bar, Len: l, Leg: leg, Ends: left ? b.Q.Min(q => q.S) >= sup.Lo - 1 : b.Q.Max(q => q.S) <= sup.Hi + 1); }).Where(b => b.Len > 0).ToList();
            var ends = cross.Where(b => b.Ends).ToList(); if (ends.Count == 0) continue;
            double gap = Checks.Checker.ClearGap(ln, cross.Select(b => b.Bar).ToList(), face - dir * 50, r).Gap, side = 1e4;
            if (sup is { Kind: SupportKind.Column, El: { } col }) { var v = Beams.ColumnFootprint(col).Select(q => (q - ln.A).Dot(ln.V)).ToList(); side = Math.Min(v.Max(), -v.Min()) - sp.B / 2; }
            double A1(RebarSet x, bool leg) => leg && Math.Min(gap / 2, cover + r.StirrupDia + Math.Max(0, side)) > 3 * x.Dia ? 0.7 : 1;
            double fck = In(r, ln, sup).Fck; double Lb(RebarSet x) => Eurocode.LbRqd(x.Dia, fck, r.Fyk); double As(RebarSet x) => Math.Max(1, x.Count) * Urim.Area(x.Dia);
            var legs = ends.Any(b => b.Leg) ? ends.Where(b => b.Leg).ToList() : ends; var rest = cross.Except(legs).ToList();
            double prov = legs.Sum(b => As(b.Bar)), held = rest.Sum(b => As(b.Bar) * (b.Ends ? Math.Min(1, b.Len / Lb(b.Bar)) : 1)), fyd = r.Fyk / Eurocode.GammaS;
            double ved = sp.Req.F is { } f ? left ? f.VI : f.VJ : 0, tie = 1000 * Math.Abs(ved) * 0.5 * r.BeamCot / fyd;
            double mid = 0.25 * (sp.Req.Known ? sp.Req.BotM : bars.Where(b => b.Q.Any(q => q.S < sp.Mid) && b.Q.Any(q => q.S > sp.Mid) && b.Q.Average(q => q.Zr) < -sp.H / 2).Sum(b => As(b.Bar)));
            var es = Checks.Checker.EndSteel(ln, sp, cover); double half = hinge ? 0.5 * (left ? es.TopI : es.TopJ) : 0;
            double need = Math.Max(Math.Max(mid, half), Math.Max(tie, left ? sp.Req.BotI : sp.Req.BotJ)) - held, use = Math.Clamp(need / Math.Max(prov, 1), 0, 1);
            foreach (var x in legs) { double a1 = A1(x.Bar, x.Leg), lb = Lb(x.Bar) * use; res.Add(new(sup, left, x.Bar, x.Len, Math.Max(a1 * lb, Math.Max(0.3 * lb, Math.Max(10 * x.Bar.Dia, 100))), a1, use)); }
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
    /// Zgjat këmbën poshtë me hapa 5 cm derisa ankorimi mjafton (te kolona dhe muri këmba vazhdon poshtë traut, te trau kryesor deri te mbulesa e tij).
    /// Kthen false kur shufra s'ka këmbë, s'ka vend, ose do dilte mbi gjatësinë e lejuar.
    /// </summary>
    public static bool Lengthen(BeamLine ln, Row a, double cover, double dst, Urim r)
    {
        var x = a.Bar; int n = x.Curve.Count; if (n < 3) return false;
        bool first = ln.SOf(x.Curve[0]) < ln.SOf(x.Curve[^1]) == a.Left; int e = first ? 0 : n - 1, b = first ? 1 : n - 2; var leg = x.Curve[e] - x.Curve[b];
        if (leg.Z >= 0 || leg.XY.Len > 0.5 * -leg.Z) return false;
        double add = Num.Up(a.Need - a.Have, 50);
        if (a.Support is { Kind: SupportKind.Beam, El: { } g }) add = Math.Min(add, Num.Down(x.Curve[e].Z - (Math.Min(g.P1.Z, g.P2.Z) - g.H + cover + dst), 50));
        if (add < 50 || x.BarLength + add > r.MaxBarLength + 1) return false;
        x.Curve[e] = x.Curve[e] - new P3(0, 0, add); if (x.Length > 0) x.Length += add;
        return true;
    }
}
