using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>
/// As te një vend i traut (mm²): i kërkuari, i vendosuri (me zhvillimin e shufrës te skajet e saj) dhe i prerjes (shufrat e plota); Ø i barazvlershëm
/// Σn·Ø²/Σn·Ø i shufrave që janë aty.
/// </summary>
public readonly record struct BeamCurvePoint(double S, double ReqTop, double ReqBot, double Top, double Bot, double FullTop, double FullBot, double DiaTop = 0, double DiaBot = 0);

/// <summary>
/// Mbulimi i diagramës së momenteve përgjatë hapësirës (EC2 9.2.1.3): çdo shufër merr ngarkesë gradualisht te gjatësia e ankorimit lbd,
/// ndërsa kërkesa zhvendoset me al. Përdoret nga kontrolli i armimit me dorë dhe nga diagrama e dritares "Armimi".
/// </summary>
public static class BeamCurve
{
    /// <summary>Zhvendosja e diagramës: al = z·cotθ/2 (EC2 9.2.1.3(2)).</summary>
    public static double Shift(BeamSpan sp, double cover, Urim r) => 0.9 * (sp.H - cover - r.StirrupDia - 10) * r.BeamCot / 2;

    /// <summary>
    /// Pikat përgjatë dritës, nga faqja në faqe. Te skaji i lirë dhe te thyerja pa mbështetje shufrat mbarojnë brenda mbulesës: aty matet nga
    /// 0.1 e dritës (≤ 50 cm), si te kontrolli i tri prerjeve.
    /// </summary>
    /// <param name="own">Shufrat gjatësore që punojnë në këtë hapësirë (pa hekurin anësor dhe pa ato të pjesës fqinje).</param>
    public static List<BeamCurvePoint> Of(BeamLine ln, BeamSpan sp, IEnumerable<RebarSet> own, double cover, Urim r, double step = 50)
    {
        double a = sp.Face0, b = sp.Face1; var res = new List<BeamCurvePoint>(); if (b - a < 1) return res;
        if (sp.Left is null or { Kind: SupportKind.Knee }) a += sp.CutIn(true, cover, r.StirrupDia); if (sp.Right is null or { Kind: SupportKind.Knee }) b -= sp.CutIn(false, cover, r.StirrupDia);
        var req = Required(ln, sp, cover, r); var bars = own.Where(x => x.Part != BeamPart.Side && x.Curve.Count > 1).Select(x => new Bar(ln, sp, x, r)).ToList();
        // bashkësitë e së njëjtës copë (kryesoret te këndet e stafave dhe ato mes tyre) mblidhen; copat që mbivendosen jo
        var ids = new List<Bar>(); foreach (var x in bars) { x.Piece = ids.FindIndex(o => o.Part == x.Part && Together(o.From, o.To, x.From, x.To)); if (x.Piece < 0) { x.Piece = ids.Count; ids.Add(x); } }
        // një matje çdo 5 cm për çdo tra: çelësat dhe listat bëhen një herë, jo te çdo pikë
        for (int i = 0; i < bars.Count; i++) { bars[i].Cont = Cont(bars[i].Part); bars[i].Key = bars[i].Cont ? -1 - bars.FindIndex(o => o.Part == bars[i].Part) : i; }
        var part = new Dictionary<(int, bool), (double Full, double Dev)>(); var piece = new Dictionary<(int, bool), double>(); var dia = new List<(double, double)>[] { new(), new() };
        int n = Math.Max(4, (int)Math.Ceiling((b - a) / step));
        for (int i = 0; i <= n; i++)
        {
            double s = a + (b - a) * i / n; var (rt, rb) = req(s); double top = 0, bot = 0; part.Clear(); piece.Clear(); dia[0].Clear(); dia[1].Clear();
            foreach (var x in bars)
            {
                for (int side = 0; side < 2; side++)
                {
                    bool up = side == 0; double k = x.At(s, sp.H, up); if (k < 0) continue; double area = x.Area; if (k > 0) dia[side].Add((x.Dia, area)); var key = (x.Key, up);
                    var o = part.GetValueOrDefault(key);
                    // copat që mbivendosen: prerja numërohet një herë, por ngarkesën e ndajnë të dyja
                    if (x.Cont) { area += piece.GetValueOrDefault((x.Piece, up)); piece[(x.Piece, up)] = area; }
                    part[key] = x.Cont ? (Math.Max(o.Full, area), o.Dev + x.Area * k) : (o.Full + area, o.Dev + area * k);
                }
            }
            double ft = 0, fb = 0;
            foreach (var (key, v) in part) { double d = Math.Min(v.Full, v.Dev); if (key.Item2) { ft += v.Full; top += d; } else { fb += v.Full; bot += d; } }
            res.Add(new(s, rt, rb, top, bot, ft, fb, Crack.Mean(dia[0].ToArray()), Crack.Mean(dia[1].ToArray())));
        }
        return res;
    }
    /// <summary>
    /// Dy bashkësi të së njëjtës copë: nisin dhe mbarojnë në të njëjtin vend, ose shkallë-shkallë sipas faqes së murit të pjerrët a të kolonës së rrumbullakët
    /// (deri 60 cm). Copat që mbivendosen nisin shumë më larg njëra-tjetrës.
    /// </summary>
    internal static bool Together(double a0, double a1, double b0, double b1) { double near = Math.Max(8, Math.Min(600, 0.3 * Math.Min(a1 - a0, b1 - b0))); return Math.Abs(a0 - b0) < near && Math.Abs(a1 - b1) < near; }

    static bool Cont(string part) => part is BeamPart.BotCont or BeamPart.BotLayer2 or BeamPart.TopCont or BeamPart.TopLayer2 or BeamPart.BotFit or BeamPart.TopFit;

    /// <summary>Një bashkësi shufrash e matur përgjatë vijës së vet.</summary>
    sealed class Bar
    {
        readonly (double S, double Zr)[] _q; readonly double[] _l; readonly double _b0, _b1;
        public string Part { get; } public double Dia { get; } public double Area { get; } public double From { get; } public double To { get; } public int Piece { get; set; } public int Key { get; set; } public bool Cont { get; set; }
        public Bar(BeamLine ln, BeamSpan sp, RebarSet x, Urim r)
        {
            Part = x.Part; Dia = x.Dia; Area = Math.Max(1, x.Count) * Urim.Area(x.Dia);
            _q = x.Curve.Select(c => sp.Loc(ln.PlanOf(c), c.Z)).ToArray();      // boshti i kësaj hapësire: te thyerjet shufra kalon drejt
            From = _q.Min(c => c.S); To = _q.Max(c => c.S);
            _l = new double[_q.Length];
            for (int i = 1; i < _q.Length; i++) _l[i] = _l[i - 1] + (x.Curve[i] - x.Curve[i - 1]).Len;
            // kushtet e lidhjes: të dobëta sipër te trarët mbi 25 cm (EC2 8.4.2); skaji me kthesë α1 = 0.7 (8.4.4)
            int m = 1; for (int i = 2; i < _q.Length; i++) if (_l[i] - _l[i - 1] > _l[m] - _l[m - 1]) m = i;
            double h = sp.H; bool poor = h > 250 && _q[m].Zr > -h / 2; double k = poor ? 0.7 : 1;
            bool Hook(int i0, int i1) => i1 > 0 && i1 < _q.Length && i0 >= 0 && Math.Abs(_q[i1].S - _q[i0].S) < 0.71 * (_l[i1] - _l[i0]);
            // skaji me kthesë brenda mbështetjes ose te skaji i traut quhet i ankoruar; skaji i drejtë dhe ai në fushë punojnë me lbd
            double End(int e, int i0, int i1)
            {
                bool hook = _q.Length > 2 && Hook(i0, i1); double s = _q[e].S;
                if (hook && (s < ln.S0 + 100 || s > ln.S1 - 100 || ln.Supports.Any(q => q.Kind != SupportKind.Knee && s > q.Lo - 1 && s < q.Hi + 1))) return 1;
                return Eurocode.Anchorage(x.Dia, r.Fck, r.Fyk, hook) / k;
            }
            _b0 = End(0, 0, 1); _b1 = End(_q.Length - 1, _q.Length - 2, _q.Length - 1);
        }
        /// <summary>Pjesa e shufrës që punon te s (0–1), te gjysma e sipërme ose e poshtme e traut; −1 kur nuk kalon aty (kapësja U kalon te të dyja).</summary>
        public double At(double s, double h, bool up)
        {
            double k = -1;
            for (int i = 1; i < _q.Length; i++)
            {
                double a = _q[i - 1].S, b = _q[i].S; if (Math.Abs(b - a) < 0.71 * (_l[i] - _l[i - 1]) || s < Math.Min(a, b) - 0.5 || s > Math.Max(a, b) + 0.5) continue;
                double t = Math.Clamp((s - a) / (b - a), 0, 1), zr = _q[i - 1].Zr + (_q[i].Zr - _q[i - 1].Zr) * t; if (zr > 1 || zr < -h - 1 || zr > -h / 2 != up) continue;
                double l = _l[i - 1] + (_l[i] - _l[i - 1]) * t; k = Math.Max(k, Math.Min(1, Math.Min(l / _b0, (_l[^1] - l) / _b1)));
            }
            return k;
        }
    }

    /// <summary>
    /// As i kërkuar (sipër, poshtë) te çdo vend, i zhvendosur me al. Kur trau ka forca nga MIDAS merret mbështjellësja e vërtetë; përndryshe
    /// nga I/M/J: sipër bie nga faqja te çereku i dritës, poshtë rritet nga faqja te mesi si parabolë.
    /// </summary>
    public static Func<double, (double Top, double Bot)> Required(BeamLine ln, BeamSpan sp, double cover, Urim r)
    {
        double a = sp.Face0, b = sp.Face1, l = b - a, al = Shift(sp, cover, r); var q = sp.Req; if (!q.Known || l < 1) return _ => (0, 0);
        var curves = new List<(double[] S, double[] Top, double[] Bot)>();
        if (q.F is not null)
            // tipi me armim të përbashkët: mbështjellësja e të gjithë trarëve të tij (e njëjta gjeometri, i njëjti s)
            foreach (var (k, e) in (ln.Kin ?? new List<BeamLine> { ln }).SelectMany(k => k.Elements.Select(e => (k, e))))
            {
                if ((q.Est ? e.Gravity : e.Req?.Beam) is not { S.Length: > 1 } d) continue; double s0 = k.SOf(e.P1), s1 = k.SOf(e.P2), len = e.Path is { Count: > 2 } ? d.S.Max() : (e.P2 - e.P1).XY.Len; if (len < 1) continue;
                var s = d.S.Select(x => s0 + (s1 - s0) * x / len).ToArray(); if (s.Max() < a + 1 || s.Min() > b - 1) continue; curves.Add((s, d.AsTop, d.AsBot));
            }
        bool ground = sp.El.Ground is not null;
        if (curves.Count > 0 && !ground)
            return s =>
            {
                double x0 = Math.Max(a, s - al), x1 = Math.Min(b, s + al), t = 0, m = 0;
                foreach (var c in curves) { if (c.S.Max() < x0 - 1 || c.S.Min() > x1 + 1) continue; t = Math.Max(t, BeamDemand.Peak(c.S, c.Top, x0, x1)); m = Math.Max(m, BeamDemand.Peak(c.S, c.Bot, x0, x1)); }
                return (t, m);
            };
        if (sp.Cantilever)
        {
            // konsoli: nga rrënja te skaji, vijë e thyer nëpër mes
            double Lin(double i, double m, double j, double s) { double t = Math.Clamp((s - a) / l, 0, 1); return t < 0.5 ? i + (m - i) * 2 * t : m + (j - m) * (2 * t - 1); }
            double dir = sp.Left is null ? al : -al;
            return s => (Lin(q.TopI, q.TopM, q.TopJ, s + dir), Lin(q.BotI, q.BotM, q.BotJ, s + dir));
        }
        double Near(double end, double mid, double x, bool top)
        {
            double t = Math.Clamp((top ? x - al : x + al) / (l / 4), 0, 1); if (end >= mid == top) return mid + (end - mid) * (1 - t);
            return end + (mid - end) * (1 - (1 - t) * (1 - t));
        }
        return s =>
        {
            double x = s - a, y = b - s;
            return (x < y ? Near(q.TopI, q.TopM, x, true) : Near(q.TopJ, q.TopM, y, true), x < y ? Near(q.BotI, q.BotM, x, false) : Near(q.BotJ, q.BotM, y, false));
        };
    }
}
