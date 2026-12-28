using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Ankorimi i shufrave të sipërme që mbarojnë në mbështetjen e skajit ose te nyja e ndarë (EC2 8.4.2–8.4.4, EC8 5.6.1, 5.6.2.2(1)P).
/// Gjatësia matet nga faqja e mbështetjes përgjatë shufrës: pjesa horizontale te gjysma e sipërme ka lidhje të dobët (η1 = 0.7 kur h &gt; 25 cm),
/// këmba vertikale lidhje të mirë (fig. 8.2a); kërkohet α1·(Ø/4)·σsd/fbd me α1 = 0.7 vetëm kur cd = min(a/2; c1) &gt; 3Ø (Tab. 8.2).
/// σsd = fyd·As,nev/As,vend kur As,nev dihet; te nyjet e tërmetit pa As,nev merret fyd, te trau mbi tra ¼ e hekurit të mesit (9.2.1.2(1)).
/// </summary>
public static class BeamAnchor
{
    /// <summary>Një bashkësi shufrash: Have dhe Need me lidhje të mirë (mm), α1 dhe pjesa σsd/fyd.</summary>
    public sealed record Row(BeamSupport Support, bool Left, RebarSet Bar, double Have, double Need, double Alpha1, double Use)
    {
        public bool Ok => Have >= Need - 10;
    }

    /// <param name="own">Shufrat gjatësore që punojnë në këtë hapësirë.</param>
    public static List<Row> Top(BeamLine ln, BeamSpan sp, IReadOnlyList<RebarSet> own, double cover, Urim r)
    {
        var res = new List<Row>(); if (sp.El.Ground is not null || Footings.IsRib(sp.El) || sp.H <= 0) return res;
        var bars = own.Where(x => x.Part != BeamPart.Side && !BeamPart.IsStirrup(x.Part) && x.Curve.Count > 1).Select(x => (Bar: x, Q: x.Curve.Select(c => sp.Loc(ln.PlanOf(c), c.Z)).ToList())).ToList();
        foreach (bool left in new[] { true, false })
        {
            if ((left ? sp.Left : sp.Right) is not { Kind: SupportKind.Column or SupportKind.Wall or SupportKind.Beam, W: > 0 } sup) continue;
            double face = left ? sp.Face0 : sp.Face1, dir = left ? -1 : 1;
            var cross = bars.Select(b => (b.Bar, Len: Past(b.Q, face, dir, sp.H, r.Class == Ductility.DCH ? 5 * b.Bar.Dia : 0), Ends: left ? b.Q.Min(q => q.S) >= sup.Lo - 1 : b.Q.Max(q => q.S) <= sup.Hi + 1)).Where(b => b.Len > 0).ToList();
            var ends = cross.Where(b => b.Ends).ToList(); if (ends.Count == 0) continue;
            double prov = cross.Sum(b => Math.Max(1, b.Bar.Count) * Urim.Area(b.Bar.Dia));
            double bot = bars.Where(b => !BeamPart.IsTop(b.Bar.Part) && b.Q.Any(q => q.S < sp.Mid) && b.Q.Any(q => q.S > sp.Mid) && b.Q.Average(q => q.Zr) < -sp.H / 2).Sum(b => Math.Max(1, b.Bar.Count) * Urim.Area(b.Bar.Dia));
            double need = sp.Req.Known ? Math.Max(left ? sp.Req.TopI : sp.Req.TopJ, sup.Critical ? 0 : 0.25 * sp.Req.BotM) : sup.Critical ? prov : 0.25 * bot, use = Math.Clamp(need / Math.Max(prov, 1), 0, 1);
            double gap = Checks.Checker.ClearGap(ln, cross.Select(b => b.Bar).ToList(), face - dir * 50, r).Gap, side = 1e4;
            if (sup is { Kind: SupportKind.Column, El: { } col }) { var v = Beams.ColumnFootprint(col).Select(q => (q - ln.A).Dot(ln.V)).ToList(); side = Math.Min(v.Max(), -v.Min()) - sp.B / 2; }
            foreach (var (x, len, _) in ends)
            {
                double cd = Math.Min(gap / 2, cover + r.StirrupDia + Math.Max(0, side)), a1 = cd > 3 * x.Dia ? 0.7 : 1, lb = Eurocode.LbRqd(x.Dia, r.Fck, r.Fyk) * use;
                res.Add(new(sup, left, x, len, Math.Max(a1 * lb, Math.Max(0.3 * lb, Math.Max(10 * x.Dia, 100))), a1, use));
            }
        }
        return res;
    }

    /// <summary>Gjatësia pas faqes, me lidhje të mirë: horizontalja sipër × 0.7 (h &gt; 25 cm), këmba e plotë; 0 kur shufra s'e kalon faqen sipër. DCH: matet nga 5Ø brenda.</summary>
    static double Past(List<(double S, double Zr)> q, double face, double dir, double h, double inside)
    {
        for (int i = 1; i < q.Count; i++)
        {
            var a = q[i - 1]; var b = q[i]; double ds = b.S - a.S, len = Math.Sqrt(ds * ds + (b.Zr - a.Zr) * (b.Zr - a.Zr));
            if (Math.Abs(ds) < 0.71 * len || (a.S - face) * (b.S - face) > 0 || Math.Max(a.Zr, b.Zr) < -h / 2) continue;
            // nga pika e kalimit drejt mbështetjes
            int step = Math.Sign(ds) == Math.Sign(dir) ? 1 : -1; var p = (S: face, Zr: a.Zr + (b.Zr - a.Zr) * (face - a.S) / ds); double sum = 0, k = h > 250 ? 0.7 : 1;
            for (int j = step > 0 ? i : i - 1; j >= 0 && j < q.Count; j += step)
            {
                double l = Math.Sqrt((q[j].S - p.S) * (q[j].S - p.S) + (q[j].Zr - p.Zr) * (q[j].Zr - p.Zr)); sum += Math.Abs(q[j].S - p.S) < 0.71 * l ? l : k * l; p = q[j];
            }
            return Math.Max(0, sum - k * inside);
        }
        return 0;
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
