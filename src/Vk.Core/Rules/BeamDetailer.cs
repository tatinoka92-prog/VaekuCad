using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Armimi i trarëve sipas rregullave të Urimit dhe mënyrës së Objektit D (K.30–K.35):
/// <list type="bullet">
/// <item>poshtë: hekuri vazhdues në copa që mbulojnë dy hapësira ("çdo dy akse"), mbivendosja l0 me qendër te aksi i mbështetjes;</item>
/// <item>sipër: hekuri vazhdues në copa ≈ dy hapësira, mbivendosja në mes të hapësirës; shtesat mbi mbështetje 0.3·L nga aksi;</item>
/// <item>skajet: kthim 90° brenda mbështetjes fundore (sipër poshtë, poshtë lart), këmba h − 2c;</item>
/// <item>stafat e mbyllura: zona e dendur max(lcr; drita/4) me Ø8/10, mesi Ø8/20; b &gt; 36 cm → stafë e dytë brenda (4 degë);</item>
/// <item>h ≥ 60 cm: hekur anësor Ø12/30; ku mbështetet trau sekondar: stafa varëse (EC2 9.2.5).</item>
/// </list>
/// Gjatësitë në shumëfish të 5 cm, asnjë copë mbi 12 m.
/// </summary>
public static class BeamDetailer
{
    public const string Tag = "VKB:";
    /// <summary>Lloji i ndryshimeve me dorë në vk_manual.json.</summary>
    public const string Kind = "tra";

    /// <summary>Çelësi i qëndrueshëm i linjës për ndryshimet me dorë: id e elementit të hapësirës së parë.</summary>
    public static string Key(BeamLine ln) => ln.Spans.Count > 0 ? ln.Spans[0].El.Id : ln.Elements.FirstOrDefault()?.Id ?? ln.Id;

    /// <summary>
    /// Armon linjat e trarëve pa armim (Revit / me dorë mbeten si janë), pastaj vendos hekurin me dorë të dritares "Armimi"
    /// (<see cref="BeamHand"/>). Kthen numrin e linjave të armuara. <paramref name="only"/>: vetëm linjat me këto çelësa.
    /// <paramref name="late"/>: trarët e themelit armohen sërish pas kolonave (<see cref="Again"/>), ndaj mesazhet e tyre dalin atëherë.
    /// </summary>
    public static int Run(VkProject p, Urim r, List<string> log, ISet<string>? only = null, bool late = false)
    {
        r = r.For(p.Info);
        // trarët lidhës: kërkesat EC8 (ρ ≥ 0.4 %, forca lidhëse, trau balancues) para armimit
        PileDesign.Normalize(p);
        if (p.Elements.Any(e => Footings.IsTie(e) || Footings.IsRib(e))) Footings.Run(p, r);
        var lines = Beams.Lines(p); var all = lines; var bad = new Dictionary<BeamLine, int>();
        if (only is not null) lines = lines.Where(l => only.Contains(Key(l))).ToList();
        foreach (var b in only is null ? p.Of(Cat.Beam) : lines.SelectMany(l => l.Elements)) b.Rebar.RemoveAll(x => x.Origin == "auto" || BeamHand.Own(x));
        int n = 0, kept = 0, minimal = 0;
        // çdo linjë lexon dhe shkruan vetëm hekurin e vet: armohen paralelisht, mesazhet dhe numërimet mblidhen sipas radhës së linjave
        var laid = new (bool Done, bool Ok, int? Bad, List<string> Log)[lines.Count]; p.Results?.Warm();
        void One(int i)
        {
            var ln = lines[i]; var notes = new List<string>(); int? w = null; if (ln.Rebar.Any() || ln.Spans.Count == 0) return;
            bool ok = Guard.Try(notes, $"trau {ln.Where}", () =>
            {
                if (only is not null) BeamTypes.Again(p, ln, all);
                if (!Beams.Flips(ln)) { w = Lay(p, ln, r, notes); return; }
                // trau i themelit: armohet si tra i kthyer përmbys, pastaj hekuri pasqyrohet
                var up = Beams.UpsideDown(ln); var own = new List<string>();
                Lay(p, up, r, own);
                Beams.TakeBack(ln, up);
                notes.AddRange(own.Select(Beams.FlipWords));
            });
            if (!ok) foreach (var e in ln.Elements) e.Rebar.RemoveAll(x => x.Origin == "auto");
            laid[i] = (true, ok, w, notes);
        }
        if (only is not null) for (int i = 0; i < lines.Count; i++) One(i); else Parallel.For(0, lines.Count, One);
        for (int i = 0; i < lines.Count; i++)
        {
            var (done, ok, w, notes) = laid[i]; if (!done) { if (lines[i].Rebar.Any()) kept++; continue; }
            if (!lines[i].Spans.Any(s => s.Req.Known)) minimal++;
            if (!late || !ok || !OnSoil(lines[i])) log.AddRange(notes); if (ok) n++; if (ok && w is int b) bad[lines[i]] = b;
        }
        // trarët e njëjtë në disa kate ose akse: një armim, kur hekuri që shtohet është i vogël
        int alike = only is null ? BeamTypes.Run(p, lines.Where(bad.ContainsKey).ToList(), bad, r, ln => Lay(p, ln, r, new List<string>())) : 0;
        foreach (var ln in lines.Where(l => l.Carried.Count > 0 && l.Rebar.Any() && l.Rebar.All(x => x.Origin == "auto")))
            Hangers(ln, p, r);
        BeamHand.Apply(p, lines, r, log);
        if (alike > 0) log.Add($"Trarët: {alike} linja me gjeometri të njëjtë morën armimin e përbashkët të tipit të tyre (hekuri i grupit deri {Num.F(r.BeamAlike)}% më shumë).");
        if (only is null && (n > 0 || kept > 0))
            log.Add($"Trarët: u armuan {n} linja sipas rregullave" + (kept > 0 ? $", {kept} kanë armim nga Revit/me dorë (vetëm kontrollohen)" : "")
                    + (minimal > 0 ? $"; {minimal} pa As nga MIDAS – armim minimal (EC2/EC8), kontrollo ngarkesat." : "."));
        return n;
    }

    internal static bool OnSoil(Element e) => Footings.IsTie(e) || Footings.IsRib(e);
    internal static bool OnSoil(BeamLine l) => l.Elements.Any(OnSoil);

    /// <summary>
    /// Trarët lidhës dhe brinjët e themelit pasi janë armuar kolonat: momenti që kolona i jep themelit (EC8 4.4.2.6) varet nga hekuri i saj, ndaj
    /// kërkesa e tyre dihet vetëm tani. Pa këtë mbanin hekurin e llogaritjes së parë, ndërsa fleta dhe kontrolli kërkojnë më shumë.
    /// </summary>
    internal static void Again(VkProject p, Urim r, List<string> log)
    {
        if (!p.Of(Cat.Beam).Any(OnSoil)) return; var keys = Beams.Lines(p).Where(OnSoil).Select(Key).ToHashSet(); if (keys.Count > 0) Run(p, r, log, keys);
    }

    /// <summary>
    /// Armon linjën, e kontrollon me hekurin që u vendos vërtet dhe, kur diçka nuk kalon, provon çka mund të rregullojë armimi vetë: më shumë hekur të shtypur
    /// poshtë (ρ ≤ ρmax, EC8 5.4.3.1.2(4)b), mbivendosje mbi njëra-tjetrën ose Ø më të madh kur shufrat nuk nxënë, shufra kryesore te këndet e stafave, vend
    /// për këmbën më të gjatë ose Ø më të vogël kur ankorimi te skaji është i shkurtër. Mbetet zgjidhja me më pak kontrolle që nuk kalojnë.
    /// </summary>
    /// <returns>Pesha e kontrolleve që nuk kalojnë; 0 = të gjitha kalojnë.</returns>
    static int Lay(VkProject p, BeamLine ln, Urim r, List<string> log)
    {
        r = r.Of(ln.Elements);
        (Job J, List<string> Notes, List<Checks.CheckLine> Bad) Try(Wish w)
        {
            foreach (var e in ln.Elements) e.Rebar.RemoveAll(x => x.Origin == "auto");
            var ease = w.Ease ?? Array.Empty<(int, bool, double, bool, double)>(); if (ln.Kin is null) BeamGravity.Ease(p, ln, r, ease); else BeamTypes.Ease(p, ln, r, ease);
            var notes = new List<string>(); var j = new Job(p, ln, r, notes, w); j.Run();
            return (j, notes, ln.Spans.Where(s => s.El.Ground is null).SelectMany(s => Checks.Checker.BeamSpan(p, ln, s, r).Lines.Where(l => !l.Ok)).ToList());
        }
        // shufrat që nuk nxënë numërohen më shumë: ato nuk vendosen dot
        int Weight(List<Checks.CheckLine> bad) => bad.Sum(l => l.Name.StartsWith(Tight, StringComparison.Ordinal) ? 10 : 1);
        // çdo provë mban propozimet e veta (lexohen nga hekuri i saj). Radha: ato të më të mirës, pastaj të atyre që i lënë po aq gabime, se një gabim shpesh
        // zgjidhet me dy hapa (momenti i ulur te skaji mban sipër, por poshtë do edhe një shufër). Kur ato mbarojnë, edhe disa nga ato që i dolën me më shumë
        // gabime: shufra e shtuar që nuk nxë në radhë nxë kur copat mbivendosen mbi njëra-tjetrën
        var tried = new List<(Wish W, int Bad, List<string> Notes, List<Wish> Next)>(); var seen = new HashSet<string>(); int best = 0; bool manual = false;
        void Go(Wish w) { var t = Try(w); int b = Weight(t.Bad); manual = t.J.Manual; tried.Add((w, b, t.Notes, b > 0 && !t.J.Manual ? t.J.Moves(w, t.Bad) : new())); }
        bool New(Wish w) => seen.Add($"{w with { Bot = Array.Empty<double>(), Ease = null }} {string.Join(' ', w.Bot.Select(x => Math.Round(x)))} {string.Join(' ', w.Ease ?? Array.Empty<(int, bool, double, bool, double)>())}");
        var first = new Wish(new double[ln.Spans.Count], Ease: ln.Kin is { } kin ? BeamTypes.Common(p, kin) : null); New(first); Go(first);
        for (int n = 0, far = 0; n < 16 && tried[best].Bad > 0; n++)
        {
            var next = tried.Where(t => t.Bad == tried[best].Bad).SelectMany(t => t.Next).FirstOrDefault(New); if (next is null && far++ < 6) next = tried.Where(t => t.Bad > tried[best].Bad).OrderBy(t => t.Bad).SelectMany(t => t.Next).FirstOrDefault(New); if (next is null) break;
            Go(next); if (tried[^1].Bad < tried[best].Bad) best = tried.Count - 1;
        }
        if (best < tried.Count - 1) Go(tried[best].W); log.AddRange(tried[^1].Notes); if (tried[^1].W.Ease is { Length: > 0 } eased) p.BeamEase[Key(ln)] = eased; else p.BeamEase.TryRemove(Key(ln), out _);
        if (!manual) BeamTidy.Run(p, ln, r, () => Weight(ln.Spans.Where(s => s.El.Ground is null).SelectMany(s => Checks.Checker.BeamSpan(p, ln, s, r).Lines.Where(l => !l.Ok)).ToList()), tried[^1].Bad);
        return tried[^1].Bad;
    }
    const string Tight = "Hapësira e lirë ndërmjet shufrave", CornerBar = "Një shufër në çdo kënd të stafës";

    /// <summary>
    /// Çka i kërkon armimit prova tjetër: hekuri më i pakët poshtë te çdo hapësirë (mm²), Ø i detyruar (0 = i zgjedhur), këmba shtesë te skajet (mm), copat që
    /// mbivendosen mbi njëra-tjetrën (jo krah), pa montim poshtë / sipër (çdo kënd stafe me shufër kryesore), skajet ku momenti i vlerësuar ulet (K) dhe sa herë më
    /// shumë hekur se ai i momentit të ulur vihet atje, se çdo shufër mban vetëm një pjesë të fyd (Gain).
    /// </summary>
    sealed record Wish(double[] Bot, int Dia = 0, double Leg = 0, bool Stack = false, bool FullBot = false, bool FullTop = false, (int Span, bool Left, double K, bool Elastic, double Gain)[]? Ease = null);

    /// <summary>Kthimi (këmba) në skajin e trarit: h − 2(c + Øst), poshtë në shumëfish të 5 cm.</summary>
    public static double Leg(double h, double cover, double dst) => Math.Max(150, Num.Down(h - 2 * (cover + dst), 50));

    /// <summary>Numri maksimal i shufrave në një shtresë (EC2 8.2: hapësira e lirë ≥ max(Ø; 20; dg + 5 = 25)).</summary>
    public static int MaxPerLayer(double b, double cover, double dst, double dia, double clear = 25)
    {
        double smin = Math.Max(dia, clear);
        return Math.Max(2, (int)Math.Floor((b - 2 * cover - 2 * dst - dia) / (dia + smin) + 1e-9) + 1);
    }

    const double KinkMin = 2 * Math.PI / 180;

    /// <summary>
    /// Kërcimi vertikal i faqes (−1 sipër, +1 poshtë) te nyja, nga e majta në të djathtë. Kur pjerrësitë ndryshojnë dhe vijat e
    /// faqes takohen pranë nyjes (brenda h), faqja është e vazhduar (thyerje), jo hap: kërcimi 0.
    /// </summary>
    internal static double Jump(BeamSpan l, BeamSpan rr, int face)
    {
        var pa = l.Plane(l.S1, face < 0 ? 0 : -l.H); var pb = rr.Plane(rr.S0, face < 0 ? 0 : -rr.H);
        var da = new P2(l.Cos, l.Sin); var db = new P2(rr.Cos, rr.Sin);
        double den = da.Cross(db);
        if (Math.Abs(den) > 1e-4)
        {
            double t = (pb - pa).Cross(db) / den, u = (pb - pa).Cross(da) / den;
            if (Math.Abs(t) <= Math.Max(l.H, rr.H) && Math.Abs(u) <= Math.Max(l.H, rr.H)) return 0;
        }
        // vertikalisht, në planin e pikës së majtë
        double zb = pb.Y + (pa.X - pb.X) * (Math.Abs(db.X) > 1e-9 ? db.Y / db.X : 0);
        return zb - pa.Y;
    }

    /// <summary>
    /// Nyja e faqes (−1 sipër, +1 poshtë) te mbështetja x: 0 e vazhduar (drejt ose e përkulur te faqja konvekse), 1 e thyer me
    /// pjerrësi 1:6 (hap ≤ 75 mm që nxë brenda mbështetjes, ACI 10.7.4 / praktikë), 2 e ndarë: hap më i madh, ose faqja konkave te
    /// thyerja (shufra e tërhequr nuk ndjek qoshen e brendshme, SP-34 / EC2 J.2.3). Përdoret edhe nga kontrolli.
    /// </summary>
    public static int NodeOf(BeamLine ln, BeamSupport x, double cover, int face)
    {
        var l = ln.Spans.FirstOrDefault(q => q.Right == x); var rr = ln.Spans.FirstOrDefault(q => q.Left == x);
        if (l is null || rr is null) return 2;
        // ndryshim gjerësie (p.sh. tra i thellë 30 → tra i sheshtë 60): shufrat e pjesës së gjerë nuk nxënë në të ngushtën
        if (Math.Abs(l.B - rr.B) >= 50) return 2;
        double da = Math.Atan2(rr.Sin, rr.Cos) - Math.Atan2(l.Sin, l.Cos);
        bool concave = face < 0 ? da > KinkMin : da < -KinkMin;
        double j = Math.Abs(Jump(l, rr, face));
        if (j > 2)
            return x.Kind != SupportKind.Knee && x.W > 0 && j <= 75 && 6 * j <= x.W - 2 * cover && !concave ? 1 : 2;
        return concave ? 2 : 0;
    }

    sealed class Job
    {
        readonly VkProject p; readonly BeamLine ln; readonly Urim r; readonly List<string> log;
        readonly double c; int dst;
        int k;
        bool manual; double sCritOv, sMidOv, usedCrit, usedMid; int usedDst;
        /// <summary>Stafat që kërkon prerja: Ø dhe numri i degëve për çdo hapësirë.</summary>
        readonly Dictionary<BeamSpan, (int Dia, int Legs)> shear = new();
        /// <summary>Ø më i madh gjatësor i linjës: këmbët e stafave të brendshme kalojnë nga jashtë shufrave.</summary>
        double main = 20;
        /// <summary>Ø i montimit: shufrat te këndet e stafave ku nuk ka shufër kryesore. 0 = pa montim, çdo kënd merr shufër kryesore.</summary>
        int fit;
        /// <summary>Prerja nga kapaciteti te I, M, J (kN), vetëm kur ka forca nga analiza.</summary>
        readonly Dictionary<BeamSpan, double[]> cap = new();
        /// <summary>Zonat e mbivendosjes së copave vazhduese (s0, s1): stafat aty ≤ min(bw/4, 100) (EC8 5.6.3(4)).</summary>
        readonly List<(double A, double B)> lapZones = new();
        readonly Wish wish;
        public bool Manual => manual;
        public Job(VkProject p, BeamLine ln, Urim r, List<string> log, Wish wish)
        {
            this.p = p; this.ln = ln; this.r = r; this.log = log; this.wish = wish;
            c = Beams.Cover(p, ln); dst = r.StirrupDia;
        }

        /// <summary>Provat e tjera për atë që nuk kaloi, nga më e lira.</summary>
        public List<Wish> Moves(Wish w, List<Checks.CheckLine> bad)
        {
            var res = new List<Wish>(); double[] floor = (double[])w.Bot.Clone(), over = (double[])w.Bot.Clone(), hold = (double[])w.Bot.Clone(); bool any = false, full = false, thin = false, grip = false; double leg = 0; var ease = (w.Ease ?? Array.Empty<(int Span, bool Left, double K, bool Elastic, double Gain)>()).ToDictionary(x => (x.Span, x.Left), x => (x.K, x.Elastic, x.Gain)); bool eased = false;
            bool Has(string name, string value = "") => bad.Any(l => l.Name.StartsWith(name, StringComparison.Ordinal) && l.Value.Contains(value, StringComparison.Ordinal));
            foreach (var (s, i) in ln.Spans.Select((s, i) => (s, i)).Where(x => x.s.El.Ground is null))
            {
                var e = Checks.Checker.EndSteel(ln, s, c); double k0 = Eurocode.RhoMax(0, r.Fck, r.Fyk, r.MuPhi) * s.B * (s.H - c - r.StirrupDia - 8);
                foreach (var (x, top, bot) in new[] { (s.Left, e.TopI, e.BotI), (s.Right, e.TopJ, e.BotJ) })
                    if (Math.Max(0.5 * top, top - k0) is var need && x is { Critical: true } && bot < need - 1 && need > over[i] + 1) { over[i] = need; if (Bars(need, diaBot) > 2 * PerRow(s, diaBot)) full = true; else { floor[i] = need; any = true; } }
                var own = ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part) && !Checks.Checker.Foreign(ln, s, x, c)).ToList();
                if (own.Count > 0) foreach (var a in BeamAnchor.Top(ln, s, own, c, r).Where(a => !a.Ok)) { thin = true; if (BeamAnchor.CanDrop(ln, a, c, dst)) leg = Math.Max(leg, Num.Up(a.Need - a.Have, 50)); }
                // momenti nga vlerësimi që skaji nuk e mban dot ulet dhe shkon te mesi: te nyja e tërmetit deri 30% (EC2 5.5(4)), te muri tërthor edhe më shumë
                if (s.Req is { Known: true, Est: true } && p.GravityForces is not null && own.Count > 0)
                    foreach (var g in BeamAnchor.Top(ln, s, own, c, r).GroupBy(a => a.Left))
                    {
                        bool hinge = BeamAnchor.Hinge(ln, g.First().Support); double was = ease.TryGetValue((i, g.Key), out var q) ? q.K : 1, gain = q.Gain > 0 ? q.Gain : 1; var (held, share) = BeamAnchor.Grip(g.ToList()); if (held >= 1) continue;
                        double k = Math.Max(hinge ? 0.7 : 0.3, Math.Floor(was * held * 20) / 20); gain = Math.Clamp(1 / Math.Max(share, 0.1), gain, 2); if (k < was - 0.01 || gain > q.Gain + 0.02) { ease[(i, g.Key)] = (k, hinge, gain); eased = true; }
                    }
                // te muri i pjerrët jo çdo shufër arrin faqen: momenti i vlerësuar ulet sa e mbajnë ato që arrijnë
                if (s.Req is { Known: true, Est: true } && p.GravityForces is not null && own.Count > 0)
                    foreach (bool left in new[] { true, false })
                    {
                        if ((left ? s.Left : s.Right) is not { Critical: true } sup) continue; double at = left ? s.Face0 : s.Face1, few = BeamCurve.Of(ln, s, own, c, r).Where(x => Math.Abs(x.S - at) < 60 && x.ReqTop > x.Top + 1 && x.Top > 1).Select(x => x.Top / x.ReqTop).DefaultIfEmpty(1).Min(); if (few > 0.98) continue;
                        bool hinge = BeamAnchor.Hinge(ln, sup); var q = ease.GetValueOrDefault((i, left), (K: 1, Elastic: hinge, Gain: 1)); double k = Math.Max(hinge ? 0.7 : 0.3, Math.Floor(q.K * few * 20) / 20); if (k < q.K - 0.01) { ease[(i, left)] = (k, hinge, Math.Clamp(1 / k, q.Gain, 2)); eased = true; }
                    }
                // ankorimi poshtë: këmba s'zgjatet mbi pllakë, ndaj më shumë shufra (kur forca dihet) ose Ø më i vogël; vetëm sa nxënë dy shtresa, se te një
                // hapësirë fare e shkurtër shufra ka pak milimetra dhe "duhet / ka" del qindra herë
                foreach (var a in BeamAnchor.Bottom(ln, s, own, c, r).Where(a => !a.Ok)) { thin = true; if (a.Use < 0.99 && (a.Left ? e.BotI : e.BotJ) * a.Need / Math.Max(a.Have, 1) is var more && Bars(more, diaBot) <= 2 * PerRow(s, diaBot)) { grip = true; hold[i] = Math.Max(hold[i], more); } }
            }
            var big = new[] { 20, 25 }.Where(d => d > main).ToList();
            // momenti i vlerësuar që skaji nuk e mban shkon te mesi para se shufrat të hollohen: Ø20 dhe Ø18 mbeten kryesoret
            if (eased) res.Add(w with { Ease = ease.OrderBy(x => x.Key).Select(x => (x.Key.Span, x.Key.Left, x.Value.K, x.Value.Elastic, x.Value.Gain)).ToArray() });
            if (Has(Tight))
            {
                if (!w.Stack) res.Add(w with { Stack = true });
                foreach (int d in big) { res.Add(w with { Dia = d }); if (!w.Stack) res.Add(w with { Dia = d, Stack = true }); }
            }
            if (Has(CornerBar, "poshtë") && !w.FullBot) res.Add(w with { FullBot = true }); if (Has(CornerBar, "sipër") && !w.FullTop) res.Add(w with { FullTop = true });
            // më shumë se dy shtresa poshtë: Ø më i madh, përndryshe seksioni është i vogël
            if (any) res.Add(w with { Bot = floor }); if (full) res.AddRange((w.Dia > 0 ? big.Prepend(w.Dia) : big).Select(d => w with { Bot = over, Dia = d }));
            if (leg > 0)
            {
                // këmba nuk u zgjat dot se copa dilte mbi 12 m: prerja tjetër i lë vend; pastaj Ø më i vogël
                if (leg > w.Leg) res.Add(w with { Leg = leg });
                res.AddRange(r.BeamDia.Where(d => d < main).OrderByDescending(d => d).Select(d => w with { Dia = d }));
            }
            if (grip) res.Add(w with { Bot = hold });
            if (thin && leg <= 0) res.AddRange(r.BeamDia.Where(d => d < main).OrderByDescending(d => d).Select(d => w with { Dia = d }));
            return res;
        }
        /// <summary>Ø i hekurit të vazhduar poshtë.</summary>
        int diaBot;

        /// <summary>νd te nyja: më i vogli i trarëve të tipit, që Ø të kalojë nëpër kolonat e të gjithëve.</summary>
        double Nu(BeamSupport x) { int i = ln.Supports.IndexOf(x); return ln.Kin is { } kin ? kin.Min(k => Beams.NuJoint(p, k.Supports[i], k.TopAtSupport(k.Supports[i]), r)) : Beams.NuJoint(p, x, ln.TopAtSupport(x), r); }

        double AsMin(BeamSpan s)
        {
            double d = s.H - c - dst - 10, fctm = Eurocode.Fctm(r.Fck);
            // EC2 9.2.1.1(1) dhe EC8 5.4.3.1.2(5): ρmin = 0.5 fctm/fyk në gjithë gjatësinë
            return Math.Max(Math.Max(0.26 * fctm / r.Fyk * s.B * d, 0.0013 * s.B * d), 0.5 * fctm / r.Fyk * s.B * d);
        }

        /// <summary>2Ø14 sipër dhe poshtë në gjithë gjatësinë: EC8 5.5.3.1.3(5)P b te DCH; te DCM vetëm me <see cref="Urim.BeamMin2d14"/>.</summary>
        double Min2d14 => r.Class == Ductility.DCH || r.BeamMin2d14 ? 2 * Urim.Area(14) : 0;

        public void Run()
        {
            var spans = ln.Spans;
            var sup = ln.Supports;
            // ---------------- kërkesat
            double[] topSup = new double[sup.Count];
            foreach (var s in spans)
            {
                double mn = AsMin(s);
                var q = s.Req;
                double tI = q.Known ? Math.Max(q.TopI, mn) : mn, tJ = q.Known ? Math.Max(q.TopJ, mn) : mn;
                if (s.Left is { } a) topSup[sup.IndexOf(a)] = Math.Max(topSup[sup.IndexOf(a)], tI);
                if (s.Right is { } b) topSup[sup.IndexOf(b)] = Math.Max(topSup[sup.IndexOf(b)], tJ);
            }
            // te nyja e ndarë (ndryshim gjerësie, kuotë tjetër) copat e secilës anë ankorohen më vete: çdo anë merr kërkesën e vet; te konsoli
            // të dyja anët marrin më të madhen, sepse hapësira fqinje mban momentin e tij
            double[] topL = (double[])topSup.Clone(), topR = (double[])topSup.Clone();
            for (int i = 0; i < sup.Count; i++)
                if (LeftOf(sup[i]) is { Cantilever: false } sl && RightOf(sup[i]) is { Cantilever: false } sr && Node(sup[i], -1) == Jn.Split && sl.Req.Known && sr.Req.Known)
                    (topL[i], topR[i]) = (Math.Max(sl.Req.TopJ, AsMin(sl)), Math.Max(sr.Req.TopI, AsMin(sr)));
            var segT = Segments(-1); var segB = Segments(+1);
            // hekuri i vazhduar sipër për çdo pjesë; EC8 5.5.3.1.3(5)P c: 1/4 e sipërmes vazhdon
            var tcNeed = segT.Select(g => Math.Max(Math.Max(Min2d14, g.Max(s => Math.Max(AsMin(s), s.Req.Known ? s.Req.TopM : 0))),
                0.25 * g.Max(s => Math.Max(s.Left is { } a ? topR[sup.IndexOf(a)] : 0, s.Right is { } b ? topL[sup.IndexOf(b)] : 0)))).ToArray();
            double hMin = spans.Min(s => s.H);

            // EC8 5.6.2.2(2): Ø që kalon nëpër nyjet me kolonat (ρ'/ρmax ≈ 0.6 – kontrolli e llogarit me hekurin e vendosur)
            bool dch = r.Class == Ductility.DCH;
            double dJoint = double.MaxValue;
            foreach (var x in sup.Where(x => x.Kind == SupportKind.Column))
            {
                bool interior = spans.Count(s => s.Left == x || s.Right == x) >= 2;
                dJoint = Math.Min(dJoint, Eurocode.JointBarMax(x.W, BeamAnchor.In(r, ln, x).Fck, r.Fyk, dch, interior, 0.6, Nu(x)));
            }
            // ---------------- kërkesa poshtë
            var bNeed = spans.Select((s, i) =>
            {
                double mn = Math.Max(Math.Max(AsMin(s), Min2d14), wish.Bot[i]);
                var q = s.Req;
                double need = q.Known ? Math.Max(Math.Max(q.BotM, Math.Max(q.BotI, q.BotJ)), mn) : mn;
                // EC8 5.4.3.1.2(4): në zonat kritike hekuri i shtypur ≥ 0.5 i tërhequri
                if (s.Left is { } a) need = Math.Max(need, 0.5 * topR[sup.IndexOf(a)]);
                if (s.Right is { } b) need = Math.Max(need, 0.5 * topL[sup.IndexOf(b)]);
                // konsoli: poshtë shtypet te rrënja, ≥ 0.5 e sipërmes atje (EC8 5.4.3.1.2(4), si kontrolli)
                if (s.Cantilever)
                    need = Math.Max(Math.Max(mn, q.Known ? q.BotM : 0), 0.5 * topSup[sup.IndexOf((s.Left ?? s.Right)!)]);
                return need;
            }).ToArray();
            fit = FitDia(spans); int dT = 0, dE = 0, dB = 0; int[] nTc = Array.Empty<int>(), nTl = Array.Empty<int>(), nTr = Array.Empty<int>();
            int Part(BeamSpan s) => segT.FindIndex(g => g.Contains(s));
            // shtesat te secila anë e çdo mbështetjeje: çfarë mbetet pas hekurit të vazhduar të asaj pjese. Kur në mes të trarit nuk ka vend,
            // shtesat shkojnë çift, që prerja të dalë simetrike
            void Extras(int d)
            {
                int Of(BeamSpan? s, double need)
                {
                    if (s is null) return 0; int n = Math.Max(0, Bars(need - TopAs(Part(s)), d));
                    return n % 2 == 1 && !Centre(s, nTc[Part(s)], TopCn(Part(s)), dT, d) ? n + 1 : n;
                }
                // te skaji mbi tra: aq hekur sa ankorohet te gjerësia e tij
                double Gain(BeamSpan? s, bool left) => wish.Ease?.FirstOrDefault(q => s is not null && ln.Spans[q.Span] == s && q.Left == left).Gain ?? 0;
                double Held(BeamSpan? s, BeamSupport x, double req, double need) => s is { Req.Known: true } && (LeftOf(x) is null || RightOf(x) is null) ? Math.Max(need, BeamAnchor.OnBeam(ln, s, x, d, c, dst, r) * Math.Max(req, 0.25 * s.Req.BotM)) : need;
                nTl = sup.Select((x, i) => Of(LeftOf(x), Math.Max(Gain(LeftOf(x), false) * (LeftOf(x)?.Req.TopJ ?? 0), Held(LeftOf(x), x, LeftOf(x)?.Req.TopJ ?? 0, topL[i])))).ToArray();
                nTr = sup.Select((x, i) => Of(RightOf(x), Math.Max(Gain(RightOf(x), true) * (RightOf(x)?.Req.TopI ?? 0), Held(RightOf(x), x, RightOf(x)?.Req.TopI ?? 0, topR[i])))).ToArray();
            }
            // një shufër në çdo kënd stafe (EC2 8.5(1)): kryesoret aq sa duhen, këndet që mbeten i zë montimi, që numërohet edhe ai te As
            int TopCn(int i) => segT[i].Max(Corners);
            double TopAs(int i) => RowAs(nTc[i], dT, TopCn(i));
            int[] TopN(int d) => segT.Select((_, i) => wish.FullTop ? Math.Max(TopCn(i), Bars(tcNeed[i], d)) : Middle(Main(tcNeed[i], d, TopCn(i)), segT[i].Min(s => s.B), d, TopCn(i))).ToArray();
            var own = new Dictionary<int, int>();    // numrat poshtë me dorë
            int BotN(BeamSpan s, int d) => own.TryGetValue(s.I, out int nb) ? nb : wish.FullBot ? Math.Max(Corners(s), Bars(bNeed[spans.IndexOf(s)], d)) : Middle(Main(bNeed[spans.IndexOf(s)], d, Corners(s)), s.B, d, Corners(s));
            // shtesat nxënë në dy shtresa bashkë me hekurin e vazhduar të pjesës
            bool Room(int[] n, Func<BeamSupport, BeamSpan?> of, int d) => sup.Select((x, i) => (S: of(x), N: n[i])).Where(q => q.S is not null)
                .All(q => q.N <= 2 * MaxPerLayer(segT[Part(q.S!)].Min(s => s.B), c, dst, d, r.MinClearSpacing) - nTc[Part(q.S!)] - Fits(nTc[Part(q.S!)], TopCn(Part(q.S!))));
            // dy kalime: i dyti me ρ'/ρmax e hekurit të zgjedhur, kur ajo e ul Ø që lejon nyja
            for (int pass = 0; pass < 3; pass++)
            {
                var dias = r.BeamDia.Append(r.BeamDiaMain).Where(d => d > 0 && d <= dJoint + 0.05).Distinct().OrderBy(d => d).DefaultIfEmpty(r.BeamDia.Min()).ToArray();
                // Ø kryesor i studios i pari; kur nyja nuk e lejon, më i madhi që lejon
                if (r.BeamDiaMain > 0) dias = dias.Where(d => d >= Math.Min(r.BeamDiaMain, dias[^1])).ToArray();
                if (wish.Dia > 0) dias = new[] { wish.Dia };
                // ---------------- sipër vazhdues
                foreach (var d in dias) { nTc = TopN(dT = d); if (nTc.Select((n, i) => n - Math.Max(4, fit > 0 ? 0 : TopCn(i))).Max() <= 0) break; }
                // ---------------- shtesat sipër
                dE = dT;
                foreach (var d in dias.Where(x => x >= dT))
                {
                    dE = d;
                    Extras(d);
                    if (Room(nTl, LeftOf, d) && Room(nTr, RightOf, d)) break;
                }
                // ---------------- poshtë
                foreach (var d in dias)
                {
                    dB = d;
                    if (segB.All(g => g.Max(s => BotN(s, d)) <= g.Min(s => PerRow(s, d)))) break;
                }
                double real = double.MaxValue;
                foreach (var x in sup.Where(x => x.Kind == SupportKind.Column))
                    foreach (var s in spans.Where(s => s.Left == x || s.Right == x))
                    {
                        double rc = RowAs(BotN(s, dB), dB, Corners(s)) / (s.B * (s.H - c - dst - 8));
                        real = Math.Min(real, Eurocode.JointBarMax(x.W, BeamAnchor.In(r, ln, x).Fck, r.Fyk, dch, spans.Count(o => o.Left == x || o.Right == x) >= 2,
                                                                   rc / Eurocode.RhoMax(rc, r.Fck, r.Fyk, r.MuPhi), Nu(x)));
                    }
                if (Math.Max(dT, Math.Max(dE, dB)) <= real + 0.05 || real >= dJoint || wish.Dia > 0 || dias[0] <= r.BeamDia.Min()) break;
                dJoint = real;
            }
            // stafat: Ø10 kur shufrat janë ≥ Ø25 (EC8 5.6.1, dbw ≥ dbL/4)
            if (Math.Max(dT, Math.Max(dE, dB)) >= 25) dst = Math.Max(dst, 10);

            // ---------------- ρmax te çernierat (EC8 5.4.3.1.2(4)b): hekuri sipër që u vendos lejohet vetëm me aq hekur të shtypur poshtë;
            // shtohet deri sa nxë një shtresë, përtej saj kontrolli thotë të rritet seksioni
            for (int i = 0; i < spans.Count; i++)
                foreach (var x in new[] { spans[i].Left, spans[i].Right })
                {
                    if (x is not { Critical: true } || sup.IndexOf(x) is not (>= 0 and var k)) continue; var s = spans[i]; double bd = s.B * (s.H - c - r.StirrupDia - 8), top = TopAs(Part(s)) + Math.Max(nTl[k], nTr[k]) * Urim.Area(dE);
                    double need = Math.Max(0.5 * top, top - Eurocode.RhoMax(0, r.Fck, r.Fyk, r.MuPhi) * bd); if (need > bNeed[i] && Bars(need, dB) <= PerRow(s, dB)) bNeed[i] = need;
                }

            // ---------------- ndryshimet me dorë (redaktori live): zëvendësojnë zgjedhjen automatike, kontrolli i gjykon
            var mv = p.Manual.Get(Kind, Key(ln));
            if (mv.Count > 0)
            {
                manual = true;
                if (ManualValues.Bars(mv, "sipër") is { } tc) { Array.Fill(nTc, Math.Max(2, tc.N)); dT = tc.D; }
                int dE0 = dE;
                if (ManualValues.Dia(mv, "shtesë Ø") is { } de) dE = de;
                if (dE != dE0 || mv.ContainsKey("sipër")) Extras(dE);
                for (int k2 = 0; k2 < nTl.Length; k2++) if (ManualValues.Int(mv, $"shtesë {k2}") is { } ne) nTl[k2] = nTr[k2] = ne;
                if (ManualValues.Dia(mv, "poshtë Ø") is { } db) dB = db;
                for (int i2 = 0; i2 < bNeed.Length; i2++)
                    if (ManualValues.Int(mv, $"poshtë {i2}") is { } nb) own[i2] = Math.Max(2, nb);
                if (ManualValues.Stirrups(mv, "stafat") is { } st) { dst = st.Dia; sCritOv = st.SCrit; sMidOv = st.SNormal; }
            }

            // ---------------- Ø dhe degët e stafave sipas prerjes; shufrat vendosen brenda stafës më të trashë të linjës
            // prerja nga kapaciteti (EC8 5.4.2.2) me hekurin që u zgjodh: te DCM dhe DCH çernierat te kolonat japin prerjen, jo vetëm analiza
            // Ø kryesor që u zgjodh ndryshon vendin e këmbëve të brendshme: këndet që u numëruan për As-në e montimit shihen përsëri
            var used = spans.Select(Corners).ToArray(); main = Math.Max(dT, Math.Max(dE, dB));
            // më shumë këmbë për prerjen duan shufra edhe te këndet e tyre, dhe hekuri i ri e rrit prerjen nga kapaciteti: disa kalime
            for (int turn = 0; turn < 4; turn++)
            {
                int[] BotOf(int d) => spans.Select(s => BotN(s, d)).ToArray();
                bool Hinge(BeamSpan s) => s.Left?.Critical == true || s.Right?.Critical == true;
                if (spans.Any(Hinge))
                {
                    var bAt = BottomBars(dB, BotOf(dB));
                    foreach (var s in spans.Where(Hinge))
                    {
                        // shtesa mbi mbështetje kalon në të dyja anët: numri më i madh i të dyjave
                        double T(BeamSupport? x) => TopAs(Part(s)) + (x is null || sup.IndexOf(x) is not (>= 0 and var k) ? 0 : Math.Max(nTl[k], nTr[k]) * Urim.Area(dE)); double b = bAt.GetValueOrDefault(s, 2 * Urim.Area(dB));
                        cap[s] = ForceDesign.Capacity(s, T(s.Left), b, T(s.Right), b, c, r);
                    }
                }
                foreach (var s in spans) shear[s] = sCritOv > 0 ? (dst, 0) : ShearPick(s);
                // stafa më e trashë e një hapësire e ul lartësinë e punës së gjithë linjës: kur ajo do më shumë këmbë, i marrin të gjitha hapësirat
                if (sCritOv <= 0 && shear.Values.Max(x => x.Dia) is var thick && thick > dst)
                {
                    int was = dst; dst = thick; var legs = spans.Select(Corners).ToArray(); dst = was;
                    for (int i = 0; i < legs.Length; i++) if (Corners(spans[i]) < legs[i]) shear[spans[i]] = ShearPick(spans[i], legs[i]);
                }
                // hapësirat ngjitur me të njëjtën gjerësi marrin të njëjtat këmbë: shufrat vazhdojnë nga njëra te tjetra dhe duhet të bien te këndet e stafave në të dyja
                if (sCritOv <= 0)
                    for (int i = 0, j; i < spans.Count; i = j)
                    {
                        for (j = i + 1; j < spans.Count && Math.Abs(spans[j].B - spans[i].B) < 1; j++) { }
                        var run = spans.GetRange(i, j - i); int most = run.Max(Corners); foreach (var s in run.Where(s => Corners(s) < most)) shear[s] = ShearPick(s, most);
                    }
                var now = spans.Select(Corners).ToArray(); if (now.SequenceEqual(used)) break; used = now;
                if (!mv.ContainsKey("sipër")) nTc = TopN(dT);
                Extras(dE); for (int k2 = 0; k2 < nTl.Length; k2++) if (ManualValues.Int(mv, $"shtesë {k2}") is { } ne) nTl[k2] = nTr[k2] = ne;
            }
            dst = Math.Max(dst, shear.Values.Max(x => x.Dia));
            // stafat e çdo hapësire marrin këmbët për të cilat vendosen shufrat e linjës
            if (r.BeamCornerBars) foreach (var s in spans) shear[s] = (shear[s].Dia, Corners(s));
            // ---------------- hekuri gjatësor
            var nB = spans.Select(s => BotN(s, dB)).ToArray();
            BottomPieces(dB, nB);
            TopPieces(dT, nTc);
            CoveredExtras(dT, dE, nTl, nTr);
            // këmba te mbështetja e skajit zbret aq sa e kërkon ankorimi (EC2 8.4.4)
            foreach (var s in spans)
                BeamAnchor.Hold(ln, s, c, dst, r, () => ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part) && !Checks.Checker.Foreign(ln, s, x, c)).ToList());
            SideBars(dB, dT);
            // ---------------- stafat
            // prerja nga kapaciteti me shufrat që u vendosën vërtet (prerjet, simetria dhe shtesat mund ta kenë shtuar hekurin te faqja)
            foreach (var s in spans.Where(s => s.Left?.Critical == true || s.Right?.Critical == true))
            {
                var e = Checks.Checker.EndSteel(ln, s, c); cap[s] = ForceDesign.Capacity(s, e.TopI, e.BotI, e.TopJ, e.BotJ, c, r);
                if (sCritOv <= 0 && ShearPick(s, shear[s].Legs) is var re && re.Legs == shear[s].Legs && re.Dia <= dst) shear[s] = re;
            }
            diaBot = dB;
            foreach (var s in spans) Stirrups(s, ln.Rebar.Any(x => x.Part is BeamPart.BotFit or BeamPart.TopFit) ? Math.Min(fit, Math.Min(dB, dT)) : Math.Min(dB, dT));
            // zgjedhjet (redaktori live i tregon si vlerat aktuale, me çelësat e ndryshimeve me dorë)
            int[] nTe = nTl.Zip(nTr, Math.Max).ToArray();
            var ch = new Dictionary<string, string>
            {
                ["sipër"] = $"{nTc.Max()}Ø{dT}", ["shtesë Ø"] = $"Ø{dE}", ["poshtë Ø"] = $"Ø{dB}",
                ["stafat"] = $"Ø{(usedDst > 0 ? usedDst : dst)}/{Num.F(usedCrit / 10, "0.#")}/{Num.F(usedMid / 10, "0.#")}",
            };
            for (int k2 = 0; k2 < nTe.Length; k2++) ch[$"shtesë {k2}"] = nTe[k2].ToString(System.Globalization.CultureInfo.InvariantCulture);
            for (int i2 = 0; i2 < nB.Length; i2++) ch[$"poshtë {i2}"] = nB[i2].ToString(System.Globalization.CultureInfo.InvariantCulture);
            p.Chosen[Kind + ":" + Key(ln)] = ch;
            int nx = nTe.Count(x => x > 0);
            log.Add($"Trau {ln.Where} {ln.Level}{(manual ? " (me dorë)" : "")}: sipër {(nTc.Min() == nTc.Max() ? "" : nTc.Min() + "–")}{nTc.Max()}Ø{dT}" + (nx > 0 ? $" + shtesa Ø{dE} te {nx} mbështetje" : "") +
                    (ln.Rebar.Any(x => x.Part is BeamPart.BotFit or BeamPart.TopFit) ? $", montim Ø{fit} te këndet e stafave" : "") + $", poshtë Ø{dB} në copa çdo {r.BeamPieceSpans} hapësira, stafa Ø{dst}/{Num.F(r.BeamStirrupCrit / 10)}–{Num.F(r.BeamStirrupMid / 10)}.");
        }

        /// <summary>
        /// Ø i montimit: më i vogli që nuk i afron stafat e zonës kritike (hapi ≤ 8·dbL te DCM, 6·dbL te DCH, dbL = shufra më e hollë, EC8
        /// 5.4.3.1.2(6)). 0 kur studioja nuk do montim, ose kur asnjë Ø më i vogël se kryesorja nuk del.
        /// </summary>
        int FitDia(List<BeamSpan> spans)
        {
            if (r.BeamFitDia <= 0) return 0; int big = Math.Max(r.BeamDiaMain, r.BeamDia.Max());
            double Step(BeamSpan s, double dbl) => Math.Min(Num.Down(CritMax(s, dbl), 25), r.BeamStirrupCrit);
            return new[] { r.BeamFitDia, 12, 14, 16 }.Where(f => f >= r.BeamFitDia && f < r.BeamDia.Max()).Distinct().OrderBy(f => f).FirstOrDefault(f => spans.Where(s => Corners(s) > 2).All(s => Step(s, f) >= Step(s, big)));
        }

        /// <summary>Hapi më i madh i stafave te zona kritike (EC8 5.4.3.1.2(6), 5.5.3.1.3(6)).</summary>
        double CritMax(BeamSpan s, double dbl) => r.Class == Ductility.DCH ? Math.Min(Math.Min(s.H / 4, 24 * dst), Math.Min(175, 6 * dbl)) : Math.Min(Math.Min(s.H / 4, 24 * dst), Math.Min(225, 8 * dbl));

        /// <summary>Sa kënde stafash mbeten për montimin kur rreshti ka n shufra kryesore; n tek: një kryesore rri në mes, jo te një kënd.</summary>
        int Fits(int n, int corners) => fit <= 0 || n >= corners ? 0 : corners - (n - n % 2);
        /// <summary>A ka vend për një shtesë Ø d mu në mes të rreshtit me n kryesore: numri i vendeve çift dhe boshllëku i mesit mjaftueshëm i gjerë.</summary>
        bool Centre(BeamSpan s, int n, int corners, int dRow, int d)
        {
            if (n % 2 == 1) return false; int m = Fits(n, corners); int at = m > 0 ? corners : n;
            return BeamLanes.Room(2 * (BeamLanes.Half(s.B, c, dst, dRow) - dRow) / (at - 1), m > 0 ? Math.Max(fit, n > 2 ? dRow : fit) : dRow, d, r.MinClearSpacing) > 0;
        }
        /// <summary>As e rreshtit: kryesoret dhe montimi.</summary>
        double RowAs(int n, int d, int corners) => n * Urim.Area(d) + Fits(n, corners) * Urim.Area(fit);
        /// <summary>Numri më i vogël i shufrave kryesore që, bashkë me montimin, jep As e kërkuar.</summary>
        int Main(double need, int d, int corners)
        {
            int all = Math.Max(2, Bars(need, d)); if (corners <= 2) return all; if (fit <= 0) return Math.Max(corners, all);
            for (int n = 2; n < all; n++) if (RowAs(n, d, corners) >= need - 1e-6) return n;
            return all;
        }

        /// <summary>Numri tek me montim vë një shufër në mes të dy këndeve qendrore: kur aty nuk ka hapësirë të lirë (shumë këmbë stafash), merret një më shumë.</summary>
        int Middle(int n, double bw, int d, int corners) =>
            n % 2 == 1 && n < corners && corners % 2 == 0 && BeamLanes.Half(bw, c, dst, d) / (corners - 1) - d < Math.Max(d, r.MinClearSpacing) - 1 ? n + 1 : n;

        static int Bars(double need, int d) => need <= 1 ? 0 : (int)Math.Ceiling(need / Urim.Area(d) - 1e-9);

        // ======================================================== copat (çdo dy akse)

        /// <summary>
        /// Ndarja në copa: nyjet e mundshme (mbështetjet poshtë, mesi i hapësirave sipër); nga e majta merren
        /// <see cref="Urim.BeamPieceSpans"/> hapa kur copa del ≤ 12 m, përndryshe një; një hap mbi 12 m ndahet në mes.
        /// </summary>
        /// <summary>
        /// Qendra e mbivendosjes sipër në hapësirë: mesi, por jo nën kolonën / murin që mbillet mbi tra (zhvendoset anash tij,
        /// brenda hapësirës, ≥ l0/2 + 0.2·ln nga faqet).
        /// </summary>
        double LapAt(BeamSpan q, double lap)
        {
            double m = q.Mid;
            var hit = ln.Planted.Where(z => !z.Wall && z.S1 + lap / 2 + 100 > q.S0 && z.S0 - lap / 2 - 100 < q.S1).ToList();
            bool Free(double x) => hit.All(z => x + lap / 2 + 100 <= z.S0 || x - lap / 2 - 100 >= z.S1);
            if (Free(m)) return m;
            double lo = q.Face0 + lap / 2 + 0.2 * q.Ln, hi = q.Face1 - lap / 2 - 0.2 * q.Ln;
            var cands = hit.SelectMany(z => new[] { z.S0 - lap / 2 - 100, z.S1 + lap / 2 + 100 })
                           .Where(x => x >= lo && x <= hi && Free(x)).OrderBy(x => Math.Abs(x - m)).ToList();
            return cands.Count > 0 ? cands[0] : m;
        }

        /// <summary>
        /// Nyjet ku mbivendosja nxihet e plotë deri te skajet e shufrës; te një hapësirë më e shkurtër se l0 ajo do të pritej nga fundi i trarit.
        /// Kur pa ato nyje një copë del mbi 12 m, mbeten të gjitha (<paramref name="all"/>).
        /// </summary>
        List<double> Fitting(double a, double b, double lap, double legs, IEnumerable<double> good, IEnumerable<double> all)
        {
            var fit = good.Where(x => x - lap / 2 >= a && x + lap / 2 <= b).Distinct().Order().Prepend(a).Append(b).ToList();
            bool ok = Enumerable.Range(1, fit.Count - 1).All(i => fit[i] - fit[i - 1] + (i > 1 ? lap / 2 : legs) + (i < fit.Count - 1 ? lap / 2 : legs) <= r.MaxBarLength);
            return ok ? fit : all.Prepend(a).Append(b).ToList();
        }

        List<(double A, double B, bool StartEnd, bool EndEnd)> Split(List<double> nodes, double lap, double legs)
        {
            var res = new List<(double, double, bool, bool)>();
            nodes = nodes.Distinct().OrderBy(x => x).ToList();
            int last = nodes.Count - 1, i = 0;
            double Len(int a, int b) => nodes[b] - nodes[a] + (a > 0 ? lap / 2 : 0) + (b < last ? lap / 2 : 0) + (a == 0 ? legs : 0) + (b == last ? legs : 0);
            while (i < last)
            {
                int j = Math.Min(last, i + Math.Max(1, r.BeamPieceSpans));
                while (j > i + 1 && Len(i, j) > r.MaxBarLength) j--;
                if (Len(i, j) > r.MaxBarLength)
                {
                    // një hap i vetëm del mbi 12 m: nyje e re në mes
                    nodes.Insert(i + 1, (nodes[i] + nodes[i + 1]) / 2); last++;
                    continue;
                }
                res.Add((nodes[i] - (i > 0 ? lap / 2 : 0), nodes[j] + (j < last ? lap / 2 : 0), i == 0, j == last));
                i = j;
            }
            return res;
        }

        /// <summary>Skajet e linjës: shufra shkon deri te faqja e jashtme − c − Øst.</summary>
        double End0 => ln.S0 + c + dst;
        double End1 => ln.S1 - c - dst;

        /// <summary>Pozitat anësore v të n shufrave të barabarta në gjerësinë b.</summary>
        List<double> Slots(double b, double d, int n) => BeamLanes.Even(BeamLanes.Half(b, c, dst, d), n);

        // ======================================================== nyjet: shkallëzimet, thyerjet, pjerrësia

        enum Jn { Cont, Crank, Split }

        BeamSpan? LeftOf(BeamSupport x) => ln.Spans.FirstOrDefault(q => q.Right == x);
        BeamSpan? RightOf(BeamSupport x) => ln.Spans.FirstOrDefault(q => q.Left == x);


        /// <summary>
        /// Nyja për faqen (−1 sipër, +1 poshtë): e vazhduar (drejt ose e përkulur te faqja konvekse), e thyer me pjerrësi 1:6
        /// (shkallëzim ≤ 75 mm që nxë brenda mbështetjes, ACI 10.7.4 / praktikë), ose e ndarë: shkallëzim më i madh, ose faqja
        /// konkave te thyerja (shufra e tërhequr nuk ndjek qoshen e brendshme).
        /// </summary>
        Jn Node(BeamSupport x, int face) => (Jn)NodeOf(ln, x, c, face);

        /// <summary>Pjesët e faqes: hapësirat e njëpasnjëshme pa nyje të ndarë.</summary>
        List<List<BeamSpan>> Segments(int face)
        {
            var segs = new List<List<BeamSpan>>();
            foreach (var sp in ln.Spans)
                if (segs.Count > 0 && sp.Left is { } x && Node(x, face) != Jn.Split) segs[^1].Add(sp); else segs.Add(new() { sp });
            return segs;
        }

        /// <summary>Kuota lokale e shufrës në hapësirë: sipër −depth, poshtë −h + depth (pingul me aksin).</summary>
        static double Zr(BeamSpan sp, int face, double depth) => face < 0 ? -depth : -sp.H + depth;

        /// <summary>Skaji i shufrës: pozita s, kthim (këmbë vertikale) ose bisht (pas kryqëzimit te thyerja).</summary>
        readonly record struct End(double S, bool Hook, P2 Tail = default);

        /// <summary>
        /// Skaji i shufrës së hapësirës <paramref name="own"/> te nyja e ndarë <paramref name="x"/> (side = +1 shufra vjen nga e
        /// majta, −1 nga e djathta). Te mbështetja: kur shufra bie brenda kafazit të trarit tjetër vazhdon drejt lbd pas faqes së
        /// largët; përndryshe deri te faqja e largët − c − Øst me kthim (sipër poshtë, poshtë lart). Te thyerja pa mbështetje:
        /// kryqëzim, drejt në pjesën tjetër me lbd pas nyjes; kur del nga betoni, vazhdon përgjatë faqes tjetër (si gjuri i shkallës).
        /// </summary>
        End EndAt(BeamSupport x, int side, int face, double depth, int d, BeamSpan own)
        {
            var other = side > 0 ? RightOf(x) : LeftOf(x);
            // zgjatimi i drejtë në kafazin fqinj: lbd pa zvogëlimin për kthesë (α1 = 1.0)
            double lbd = Num.Up(Eurocode.Anchorage(d, BeamAnchor.In(r, ln, x).Fck, r.Fyk, bent: false), 50);
            double zr = Zr(own, face, depth);
            double cv = c + dst + d / 2.0;
            bool Inside(double s)
            {
                // ndryshim gjerësie: secili tra ankorohet me kthim brenda nyjes (pa kalim të drejtë te tjetri)
                if (other is null || Math.Abs(own.B - other.B) >= 50) return false;
                var q = own.Plane(s, zr);
                var (_, zo) = other.Loc(q.X, q.Y);
                return zo <= -cv + 1 && zo >= -other.H + cv - 1;
            }
            if (x.Kind == SupportKind.Knee || x.W <= 0)
            {
                if (other is null) return new End(x.S, false);
                double ext = 0;
                for (double e = 50; e <= lbd + 1; e += 25) { if (!Inside(x.S + side * e)) break; ext = e; }
                if (ext >= lbd - 1) return new End(x.S + side * lbd, false);
                // shufra nuk hyn fare në pjesën tjetër (faqja e hapit): kthim brenda pjesës së vet
                if (ext < 50) return new End(x.S - side * (c + dst), true);
                // del nga betoni: bisht përgjatë faqes tjetër të pjesës fqinje
                var dirO = new P2(other.Cos, other.Sin) * side;
                return new End(x.S + side * ext, false, dirO * Math.Max(10 * d, lbd - ext));
            }
            double far = side > 0 ? x.Hi : x.Lo;
            // konsoli: hekuri i sipërm (kryesor) hyn në hapësirën fqinje ≥ max(lbd; gjatësia e konsolit)
            double need = own.Cantilever && face < 0 ? Math.Max(lbd, Num.Up(own.L, 50)) : lbd;
            if (other is not null && other.L > need + lbd)
            {
                bool ok = true;
                for (double e = 0; e <= need + 1 && ok; e += 50) ok = Inside(far + side * e);
                if (ok) return new End(far + side * need, false);
            }
            // muri në drejtim të traut është i gjatë: shufra mbaron drejt me lbd pas faqes, jo te skaji tjetër i murit (sipër lidhja e dobët, η1 = 0.7)
            if (x.Kind == SupportKind.Wall && Num.Up(face < 0 && own.H > 250 ? lbd / 0.7 : lbd, 50) is var go && x.W - c - dst > go + 200) return new End((side > 0 ? x.Lo : x.Hi) + side * go, false);
            return new End(far - side * (c + dst), true);
        }

        /// <summary>Indeksi i hapësirës ku bie s, brenda [lo, hi].</summary>
        int SpanIdx(double s, int lo, int hi)
        {
            for (int k2 = lo; k2 <= hi; k2++) if (s < ln.Spans[k2].S1 + 1e-6) return k2;
            return hi;
        }

        /// <summary>
        /// Vija e shufrës në planin vertikal të trarit (s në plan, z) nga a te b: në çdo hapësirë paralel me aksin (pingul −zr),
        /// te nyjet e vazhduara takimi i dy vijave (përkulje te faqja konvekse), te nyjet e thyera pjerrësi 1:6 brenda mbështetjes.
        /// </summary>
        List<P2> Path(double a, double b, int i0, int i1, int face, double depth)
        {
            var sp = ln.Spans;
            var pl = new List<P2> { sp[i0].Plane(a, Zr(sp[i0], face, depth)) };
            for (int k2 = i0; k2 < i1; k2++)
            {
                var x = sp[k2].Right; if (x is null || x.S <= a + 1 || x.S >= b - 1) continue;
                var l = sp[k2]; var rr = sp[k2 + 1];
                double zl = Zr(l, face, depth), zR = Zr(rr, face, depth);
                var kind = Node(x, face);
                if (kind == Jn.Crank)
                {
                    double half = 3 * Math.Abs(Jump(l, rr, face));
                    pl.Add(l.Plane(x.S - half, zl)); pl.Add(rr.Plane(x.S + half, zR));
                    continue;
                }
                var pa = l.Plane(x.S, zl); var pb = rr.Plane(x.S, zR);
                var da = new P2(l.Cos, l.Sin); var db = new P2(rr.Cos, rr.Sin);
                double den = da.Cross(db);
                if (Math.Abs(den) < 1e-9) { if ((pa - pb).Len > 1) { pl.Add(pa); pl.Add(pb); } continue; }
                double t = (pb - pa).Cross(db) / den;
                pl.Add(pa + da * t);
            }
            pl.Add(sp[i1].Plane(b, Zr(sp[i1], face, depth)));
            return pl;
        }

        /// <summary>Lartësia e hapësirës së pjesës ku bie s (skajet e pjesës: hapësira e saj e fundit, jo fqinja).</summary>
        double HIn(List<BeamSpan> seg, double s) => ln.Spans[SpanIdx(s, seg[0].I, seg[^1].I)].H;

        static double PolyLen(List<P2> q) { double L = 0; for (int i = 1; i < q.Count; i++) L += (q[i] - q[i - 1]).Len; return L; }

        /// <summary>Skajet dhe copat e hekurit poshtë të një pjese pa nyje të ndarë.</summary>
        (End E0, End E1, List<(double A, double B, bool S0, bool S1)> Pieces) BottomSplit(List<BeamSpan> seg, int d)
        {
            double depth = c + dst + d / 2.0;
            var e0 = seg[0] == ln.Spans[0] ? new End(End0, true) : EndAt(seg[0].Left!, -1, +1, depth, d, seg[0]);
            var e1 = seg[^1] == ln.Spans[^1] ? new End(End1, true) : EndAt(seg[^1].Right!, +1, +1, depth, d, seg[^1]);
            double a0 = e0.S, b0 = e1.S;
            double lap = r.BeamLap(d, top: false), leg = Leg(seg.Max(q => q.H), c, dst);
            var sup = ln.Supports.Where(x => x.Kind != SupportKind.Knee && x.Lo > a0 && x.Hi < b0 && x.S > a0 + 100 && x.S < b0 - 100
                                             && x.S > seg[0].S0 + 1 && x.S < seg[^1].S1 - 1).Select(x => x.S).ToList();
            return (e0, e1, Split(Fitting(a0, b0, lap, leg, sup, sup), lap, leg));
        }

        /// <summary>As poshtë te çdo hapësirë: copa që mbulon disa hapësira merr numrin e më të ngarkuarës.</summary>
        Dictionary<BeamSpan, double> BottomBars(int d, int[] n)
        {
            var res = new Dictionary<BeamSpan, double>();
            foreach (var seg in Segments(+1))
                foreach (var (a, b, _, _) in BottomSplit(seg, d).Pieces)
                {
                    var cov = seg.Where(q => q.S1 > a + 1 && q.S0 < b - 1).ToList(); if (cov.Count == 0) continue;
                    double a1 = RowAs(cov.Max(q => n[q.I]), d, cov.Max(Corners)); foreach (var q in cov) res[q] = Math.Max(a1, res.GetValueOrDefault(q));
                }
            return res;
        }

        /// <summary>
        /// Poshtë: copat çdo dy akse brenda çdo pjese të faqes së poshtme pa nyje të ndarë. Te ndryshimi i lartësisë / kuotës së
        /// fundit dhe te thyerja konkave shufrat ndahen: futen deri te faqja e largët e mbështetjes dhe kthehen lart, ose vazhdojnë
        /// drejt lbd kur bien brenda kafazit të trarit tjetër; te mbështetjet në skaje copa kthehet lart brenda kolonës (Urimi).
        /// </summary>
        void BottomPieces(int d, int[] ns)
        {
            double depth = c + dst + d / 2.0;
            int idx = 0;
            foreach (var seg in Segments(+1))
            {
                FitBars(seg, +1, cov => (cov.Max(q => ns[q.I]), cov.Max(Corners)), d);
                var (e0, e1, sp0) = BottomSplit(seg, d);
                for (int i = 1; i < sp0.Count; i++) lapZones.Add((sp0[i].A, sp0[i - 1].B));
                bool sideways = true;
                foreach (var (a, b, _, _) in sp0) foreach (var q in seg.Where(q => q.S1 > a + 1 && q.S0 < b - 1)) if (LapSide(q.B, d, Layers(q.B, d, ns[q.I], Corners(q)).N1, 1, Corners(q)).Up > 0) sideways = false;
                foreach (var (a, b, s0, s1) in sp0)
                {
                    var cov = seg.Where(q => q.S1 > a + 1 && q.S0 < b - 1).ToList();
                    if (cov.Count == 0) cov = new() { ln.SpanAt((a + b) / 2) };
                    int n = cov.Max(q => ns[q.I]);
                    double bw = cov.Min(q => q.B); int cn = cov.Max(Corners);
                    var ea = s0 ? e0 : new End(a, false); var eb = s1 ? e1 : new End(b, false);
                    // sa nxë shtresa e parë (EC2 8.2); të tjerat në shtresën e dytë, me këmbën 5 cm më të shkurtër
                    var (n1, n2) = Layers(bw, d, n, cn);
                    double l0 = Leg(HIn(seg, a + 1), c, dst), l1 = Leg(HIn(seg, b - 1), c, dst);
                    var (sh, up) = LapSide(bw, d, n1, idx, cn);
                    Piece(BeamPart.BotCont, d, n1, ea, eb, seg[0].I, seg[^1].I, +1, depth + up, bw, +1, up > 0 ? l0 - 50 : l0, up > 0 ? l1 - 50 : l1, sh, cn);
                    var (sh2, up2) = LapSide(bw, d, n2, idx);
                    if (n2 > 0) Piece(BeamPart.BotLayer2, d, n2, ea, eb, seg[0].I, seg[^1].I, +1, depth + (sideways ? 0 : d) + d + Math.Max(d, r.MinClearSpacing) + up2, bw, +1, l0 - 50, l1 - 50, sh2);
                    idx++;
                }
            }
        }

        /// <summary>Skajet dhe copat e hekurit sipër të një pjese pa nyje të ndarë.</summary>
        (End E0, End E1, List<(double A, double B, bool S0, bool S1)> Pieces) TopSplit(List<BeamSpan> seg, int d)
        {
            double lap = r.BeamLap(d, top: true, h: ln.Hmax), depth = c + dst + d / 2.0;
            var e0 = seg[0] == ln.Spans[0] ? new End(End0, true) : EndAt(seg[0].Left!, -1, -1, depth, d, seg[0]);
            var e1 = seg[^1] == ln.Spans[^1] ? new End(End1, true) : EndAt(seg[^1].Right!, +1, -1, depth, d, seg[^1]);
            var mids = seg.Where(q => !q.Cantilever).Select(q => (q.Ln, S: LapAt(q, lap))).Where(m => m.S > e0.S + 100 && m.S < e1.S - 100).ToList();
            double leg = Leg(seg[0].H, c, dst) + wish.Leg; var nodes = Fitting(e0.S, e1.S, lap, leg, mids.Where(m => m.Ln >= lap).Select(m => m.S), mids.Select(m => m.S));
            return (e0, e1, Split(nodes, lap, leg));
        }

        /// <summary>
        /// Montimi i një pjese: copat Ø<see cref="fit"/> te këndet e stafave ku nuk ka shufër kryesore, të prera dhe të ankoruara si ato, që të
        /// punojnë bashkë me to.
        /// </summary>
        void FitBars(List<BeamSpan> seg, int face, Func<List<BeamSpan>, (int N, int Corners)> row, int d)
        {
            if (fit <= 0) return; var (e0, e1, pcs) = face > 0 ? BottomSplit(seg, fit) : TopSplit(seg, fit); int idx = 0;
            for (int i = 1; i < pcs.Count; i++) lapZones.Add((pcs[i].A, pcs[i - 1].B));
            foreach (var (a, b, s0, s1) in pcs)
            {
                var cov = seg.Where(q => q.S1 > a + 1 && q.S0 < b - 1).DefaultIfEmpty(ln.SpanAt((a + b) / 2)).ToList(); var (n, cn) = row(cov);
                double w = BeamLanes.Half(cov.Min(q => q.B), c, dst, d), sh = idx++ % 2 == 1 ? fit : 0, up = 0; if (wish.Stack) (sh, up) = (0, sh);
                foreach (var v in BeamLanes.Mixed(w, n, Fits(n, cn) > 0 ? cn : 0).Fit.Where(v => v > 0))
                    Bar(face > 0 ? BeamPart.BotFit : BeamPart.TopFit, fit, s0 ? e0 : new End(a, false), s1 ? e1 : new End(b, false), seg[0].I, seg[^1].I, face, c + dst + fit / 2.0 + up,
                        -(v - sh), face, Leg(HIn(seg, a + 1), c, dst), Leg(HIn(seg, b - 1), c, dst), setCount: 2, dist: 2 * (v - sh));
            }
        }

        /// <summary>Copat sipër për çdo pjesë pa nyje të ndarë; <paramref name="ns"/> = numri i shufrave të çdo pjese.</summary>
        void TopPieces(int d, int[] ns)
        {
            double depth = c + dst + d / 2.0;
            int idx = 0, part = 0;
            foreach (var seg in Segments(-1))
            {
                int n = ns[part++], cn0 = seg.Max(Corners);
                FitBars(seg, -1, _ => (n, cn0), d);
                var (e0, e1, pcs) = TopSplit(seg, d);
                for (int i = 1; i < pcs.Count; i++) lapZones.Add((pcs[i].A, pcs[i - 1].B));
                int cn = seg.Max(Corners); var (n1, n2) = Layers(seg.Min(q => q.B), d, n, cn);
                bool stacked = pcs.Count > 1 && LapSide(seg.Min(q => q.B), d, n1, 1, cn).Up > 0;
                foreach (var (a, b, s0, s1) in pcs)
                {
                    var cov = seg.Where(q => q.S1 > a + 1 && q.S0 < b - 1).DefaultIfEmpty(ln.SpanAt((a + b) / 2)).ToList();
                    double bw = cov.Min(q => q.B);
                    double h0 = HIn(seg, a + 1), h1 = HIn(seg, b - 1);
                    var ea = s0 ? e0 : new End(a, false); var eb = s1 ? e1 : new End(b, false);
                    var (sh, up) = LapSide(bw, d, n1, idx, cn); double lg0 = Leg(h0, c, dst), lg1 = Leg(h1, c, dst);
                    Piece(BeamPart.TopCont, d, n1, ea, eb, seg[0].I, seg[^1].I, -1, depth + up, bw, -1, up > 0 ? lg0 - 50 : lg0, up > 0 ? lg1 - 50 : lg1, sh, cn);
                    var (sh2, up2) = LapSide(bw, d, n2, idx);
                    if (n2 > 0) Piece(BeamPart.TopLayer2, d, n2, ea, eb, seg[0].I, seg[^1].I, -1, depth + (stacked ? d : 0) + d + Math.Max(d, r.MinClearSpacing) + up2, bw, -1, lg0 - 50, lg1 - 50, sh2);
                    idx++;
                }
            }
        }

        /// <summary>
        /// Shtesat sipër: te mbështetja e brendshme drejt, 0.3·L nga aksi në secilën anë (≥ W/2 + lbd); te mbështetja
        /// fundore me kthim poshtë; nga ana e konsolit deri në fund me kthim. Te nyja e ndarë (shkallëzim, thyerje konkave sipër)
        /// shtesa ndahet në dy: secila anë ankorohet si te mbështetja fundore. Shtesat që takohen bashkohen.
        /// </summary>
        /// <summary>
        /// Shtesat sipër që mbulojnë diagramën e zhvendosur (EC2 9.2.1.3): te hapësirat e shkurtra 0.3·L nuk mjafton për al + lbd, dhe forcat e
        /// analizës mund të japin moment sipër më larg. Ana që mbetet pa mbuluar zgjatet nga 5 cm; kur zgjatja nuk ndihmon, mbetet si ishte.
        /// </summary>
        void CoveredExtras(int dT, int d, int[] nTl, int[] nTr)
        {
            int n = ln.Supports.Count, k0 = k; reachL = new double[n]; reachR = new double[n]; var had = ln.Elements.ToDictionary(e => e, e => e.Rebar.ToHashSet());
            void Place() { k = k0; foreach (var (e, was) in had) e.Rebar.RemoveAll(x => !was.Contains(x)); TopExtras(dT, d, nTl, nTr); }
            HashSet<(int I, bool Left)> Open()
            {
                var res = new HashSet<(int, bool)>(); var bars = ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part)).ToList();
                foreach (var sp in ln.Spans.Where(q => q.Req.Known && !q.Cantilever))
                    foreach (var x in BeamCurve.Of(ln, sp, bars.Where(b => !Checks.Checker.Foreign(ln, sp, b, c)), c, r).Where(x => x.ReqTop > x.Top * 1.02 + 1))
                        if ((x.S < sp.Mid ? sp.Left : sp.Right) is { } z && ln.Supports.IndexOf(z) is >= 0 and var i && Math.Max(nTl[i], nTr[i]) > 0) res.Add((i, x.S > sp.Mid));
                return res;
            }
            Place(); var open = Open();
            for (int pass = 0; pass < 60 && open.Count > 0; pass++)
            {
                foreach (var (i, left) in open) (left ? reachL : reachR)[i] += 50;
                Place(); open = Open();
            }
            if (open.Count == 0) return;
            foreach (var (i, left) in open) (left ? reachL : reachR)[i] = 0;
            Place();
        }
        /// <summary>Zgjatja e shtesave përtej 0.3·L, majtas dhe djathtas çdo mbështetjeje (mm).</summary>
        double[] reachL = Array.Empty<double>(), reachR = Array.Empty<double>();

        void TopExtras(int dT, int d, int[] nTl, int[] nTr)
        {
            var sup = ln.Supports;
            double d1 = c + dst + dT / 2.0;
            var bars = new List<(End A, End B, int N, double Bw, int I0, int I1)>();
            for (int i = 0; i < sup.Count; i++)
            {
                int n = Math.Max(nTl[i], nTr[i]);
                if (n <= 0) continue;
                var s = sup[i];
                var left = LeftOf(s); var right = RightOf(s);
                double anc = s.W / 2 + r.Anchorage(d);
                End a, b;
                // te konsoli shtesa hyn në hapësirën fqinje ≥ gjatësia e konsolit (hekuri kryesor i konsolit është sipër)
                double cantL = Math.Max(left is { Cantilever: true } ? left.L : 0, right is { Cantilever: true } ? right.L : 0);
                if (left is null || left.Cantilever) a = new End(End0, true);
                else a = new End(Math.Max(End0, s.S - Num.Up(Math.Max(Math.Max(r.BeamExtraFactor * left.L, anc), cantL), 50) - reachL[i]), false);
                if (right is null || right.Cantilever) b = new End(End1, true);
                else b = new End(Math.Min(End1, s.S + Num.Up(Math.Max(Math.Max(r.BeamExtraFactor * right.L, anc), cantL), 50) + reachR[i]), false);
                if (left is not null && right is not null && Node(s, -1) == Jn.Split)
                {
                    if (nTl[i] > 0) bars.Add((a, EndAt(s, +1, -1, d1, d, left), nTl[i], left.B, left.I, left.I));
                    if (nTr[i] > 0) bars.Add((EndAt(s, -1, -1, d1, d, right), b, nTr[i], right.B, right.I, right.I));
                    continue;
                }
                double bw = Math.Min(left?.B ?? double.MaxValue, right?.B ?? double.MaxValue);
                int i0 = left?.I ?? right!.I, i1 = right?.I ?? left!.I;
                bars.Add((a, b, n, bw, i0, i1));
            }
            // bashkimi i shtesave që takohen (hapësirë e shkurtër), jo përtej një nyjeje të ndarë
            bool SplitBetween(double x0, double x1) => sup.Any(x => x.S > x0 && x.S < x1 && LeftOf(x) is not null && RightOf(x) is not null && Node(x, -1) == Jn.Split);
            var merged = new List<(End A, End B, int N, double Bw, int I0, int I1)>();
            foreach (var x in bars.OrderBy(x => x.A.S))
            {
                if (merged.Count > 0 && x.A.S <= merged[^1].B.S + 300 && !SplitBetween(merged[^1].A.S, x.B.S))
                {
                    var m = merged[^1];
                    var nb = x.B.S >= m.B.S ? x.B : m.B;
                    merged[^1] = (m.A, nb, Math.Max(m.N, x.N), Math.Min(m.Bw, x.Bw), Math.Min(m.I0, x.I0), Math.Max(m.I1, x.I1));
                }
                else merged.Add(x);
            }
            foreach (var x in merged)
            {
                // shtresa e parë, pastaj e dyta (ku mund të ketë edhe shufra vazhduese), pastaj e treta
                double q0 = Math.Max(x.A.S, ln.Spans[x.I0].S0), q1 = Math.Min(x.B.S, ln.Spans[x.I1].S1);
                double over = Math.Min(Over(x.A, d), Over(x.B, d));
                int left = x.N; var vs1 = Gaps(BeamPart.TopCont, q0, q1, dT, d, ref left, over); var vs2 = Gaps(BeamPart.TopLayer2, q0, q1, dT, d, ref left, over);
                if (left % 2 == 1 && vs1.RemoveAll(v => Math.Abs(v) < 2) == 1) left++;    // ajo e mesit dhe e vetmja poshtë saj: të dyja në cepat e shtresës tjetër
                if (left == 1) left = 2;    // një e vetme në shtresën tjetër do të rrinte në një cep: dy, në të dy cepat
                double z1 = DeepOf(BeamPart.TopCont, q0, q1, d1), z2 = DeepOf(BeamPart.TopLayer2, q0, q1, z1 + dT / 2.0 + Math.Max(r.MinClearSpacing, d) + d / 2.0);
                var vs3 = new List<double>(); double wide = Math.Min(x.Bw, 2 * (over + c + dst + d / 2.0)); int cap2 = MaxPerLayer(wide, c, dst, d, r.MinClearSpacing);
                if (left > 0 && !ContOf(BeamPart.TopLayer2, q0, q1).Any()) { int m = Math.Min(left, cap2); if (left - m == 1) left++; vs2 = Slots(wide, d, m); left -= m; }
                if (left > 0) vs3 = Slots(wide, d, Math.Max(2, left));
                // lartësia e pjesës ku bën pjesë shtesa (jo e fqinjës përtej nyjes së ndarë)
                double h0 = ln.Spans[x.I0].H, h1 = ln.Spans[x.I1].H;
                // shtesa mbi 12 m (konsol i gjatë): copa me mbivendosje l0 (ngjitje e dobët)
                double lapE = r.BeamLap(d, true, Math.Max(h0, h1)), legE = Math.Max(x.A.Hook ? Leg(h0, c, dst) : 0, x.B.Hook ? Leg(h1, c, dst) : 0) + wish.Leg; var cut = new List<double> { x.A.S, x.B.S };
                // mbi 12 m: mbivendosja te mesi i një hapësire, jo te zona kritike e nyjes, ku shufrat e dyfishta do të shtonin ρ dhe MRb
                if (x.B.S - x.A.S + legE > r.MaxBarLength)
                {
                    var ms = ln.Spans.Where(q => q.I >= x.I0 && q.I <= x.I1 && !q.Cantilever && q.Ln >= lapE).Select(q => LapAt(q, lapE)).Where(m => m > x.A.S + lapE && m < x.B.S - lapE).OrderBy(m => m).ToList();
                    var one = ms.Where(m => Math.Max(m - x.A.S, x.B.S - m) + lapE / 2 + legE <= r.MaxBarLength).OrderBy(m => Math.Abs(m - (x.A.S + x.B.S) / 2)).Take(1).ToList();
                    // një prerje nuk mjafton: nga e majta çdo copë sa më e gjatë, deri te mesi i hapësirës që nxë
                    for (double a = x.A.S; one.Count == 0 && x.B.S - a + (a > x.A.S ? lapE / 2 : 0) + legE > r.MaxBarLength;)
                    {
                        double m = ms.LastOrDefault(z => z > a + lapE && z - a + lapE / 2 + (a > x.A.S ? lapE / 2 : legE) <= r.MaxBarLength, double.NaN); if (double.IsNaN(m)) break; cut.Add(a = m);
                    }
                    cut.AddRange(one);
                }
                var segs = Split(cut, lapE, legE);
                for (int i = 1; i < segs.Count; i++) lapZones.Add((segs[i].A, segs[i - 1].B));
                foreach (var (sa, sb, st0, st1) in segs)
                {
                    var ea = st0 ? x.A : new End(sa, false); var eb = st1 ? x.B : new End(sb, false);
                    foreach (var v in vs1.OrderBy(v => v))
                        Bar(BeamPart.TopExtra, d, ea, eb, x.I0, x.I1, -1, d1, v, -1, Leg(h0, c, dst), Leg(h1, c, dst));
                    foreach (var (vs, z) in new[] { (vs2, z2), (vs3, z2 + d + Math.Max(r.MinClearSpacing, d)) })
                        foreach (var v in vs.OrderBy(v => v)) Bar(BeamPart.TopExtra, d, ea, eb, x.I0, x.I1, -1, z, v, -1, Leg(h0, c, dst) - 50, Leg(h1, c, dst) - 50);
                }
            }
        }

        /// <summary>
        /// Shtesat që kthehen te kolona e skajit qëndrojnë mbi të, brenda stafave të saj (EC8 5.6.2.2(1)P): gjysma e gjerësisë që u mbetet, nga aksi i traut.
        /// Pa kufi kur trau nuk del anash mbështetjes, ose kur ajo është shumë mënjanë.
        /// </summary>
        double Over(End e, int d)
        {
            if (!e.Hook || ln.Supports.FirstOrDefault(q => q.W > 0 && e.S >= q.Lo - 1 && e.S <= q.Hi + 1) is not { Kind: SupportKind.Column or SupportKind.Wall, El: { } el }) return 1e6;
            var v = (el.Cat == Cat.Wall ? Beams.WallFootprint(el) : Beams.ColumnFootprint(el)).Select(q => (q - ln.A).Dot(ln.V)).ToList(); double half = Math.Min(v.Max(), -v.Min()) - (el.Cat == Cat.Wall ? p.Info.CoverWall : p.Info.CoverColumn) - r.StirrupDia - d / 2.0;
            return half < 100 ? 1e6 : half;
        }

        /// <summary>
        /// h ≥ 60 cm: Ø12/30 në secilën faqe, në copa si hekuri vazhdues sipër, drejt deri te faqja e jashtme e mbështetjes fundore;
        /// te shkallëzimet ankorohen lbd përtej faqes.
        /// </summary>
        void SideBars(int dB, int dT)
        {
            // përdredhja kërkon shufra gjatësore çdo ≤ 35 cm edhe në faqet anësore (EC2 9.2.3(4))
            var deep = ln.Spans.Where(s => s.H >= r.BeamSkinMinH - 1 || s.H - 2 * (c + dst) - (dB + dT) / 2.0 > 350 && BeamTorsion.Of(s, c, r) is not null).ToList();
            if (deep.Count == 0) return;
            int d = r.BeamSkinDia;
            // grupet e hapësirave të njëpasnjëshme të thella, pa shkallëzim ndërmjet
            var runs = new List<List<BeamSpan>>();
            foreach (var s in deep)
                if (runs.Count > 0 && runs[^1][^1].I == s.I - 1 && s.Left is { } x && Node(x, -1) != Jn.Split && Node(x, +1) != Jn.Split) runs[^1].Add(s);
                else runs.Add(new() { s });
            bool SplitAt(BeamSupport? x) => x is not null && LeftOf(x) is not null && RightOf(x) is not null && (Node(x, -1) == Jn.Split || Node(x, +1) == Jn.Split);
            foreach (var run in runs)
            {
                // deri te skaji i linjës vetëm kur pjesa e thellë arrin skajin; përndryshe ankorim lbd përtej faqes së mbështetjes;
                // te hapi (kuotë tjetër) si shufrat kryesore: drejt lbd kur bie brenda pjesës tjetër, përndryshe deri te faqja e hapit
                double h = run.Min(s => s.H), bw = run.Min(s => s.B);
                double dt0 = c + dst + dT + 25, db0 = h - (c + dst + dB + 25);
                int n = Math.Max(1, (int)Math.Ceiling((db0 - dt0) / r.BeamSkinSpacing - 1e-9) - 1);
                double depMid = (dt0 + db0) / 2;
                var ea0 = run[0].I == 0 ? new End(End0, false) : SplitAt(run[0].Left) ? EndAt(run[0].Left!, -1, -1, depMid, d, run[0]) with { Tail = default }
                                        : new End(run[0].Face0 - r.Anchorage(d), false);
                var eb0 = run[^1].I == ln.Spans.Count - 1 ? new End(End1, false) : SplitAt(run[^1].Right) ? EndAt(run[^1].Right!, +1, -1, depMid, d, run[^1]) with { Tail = default }
                                        : new End(run[^1].Face1 + r.Anchorage(d), false);
                double a = ea0.S, b = eb0.S;
                var nodes = new List<double> { a };
                nodes.AddRange(run.Where(s => !s.Cantilever).Select(s => s.Mid).Where(m => m > a + 500 && m < b - 500));
                nodes.Add(b);
                // EC2 8.4.2(2): ngjitje e dobët për shufrat më afër se 30 cm nga faqja e sipërme
                bool poor = Enumerable.Range(1, n).Any(j => dt0 + (db0 - dt0) * j / (n + 1) < 300);
                double lap = r.BeamLap(d, top: poor, h);
                var sp = Split(nodes, lap, 0);
                for (int i = 1; i < sp.Count; i++) lapZones.Add((sp[i].A, sp[i - 1].B));
                foreach (var (pa, pb, st0, st1) in sp)
                    for (int j = 1; j <= n; j++)
                    {
                        double dep = dt0 + (db0 - dt0) * j / (n + 1);
                        double w = bw / 2 - c - dst - d / 2.0;
                        Bar(BeamPart.Side, d, st0 ? ea0 with { S = pa } : new End(pa, false), st1 ? eb0 with { S = pb } : new End(pb, false),
                            run[0].I, run[^1].I, -1, dep, -w, 0, 0, 0, setCount: 2, dist: 2 * w);
                    }
            }
        }

        /// <summary>Copat vazhduese të pjesës <paramref name="part"/> përgjatë s0–s1 (jo ato të fqinjës që vetëm ankorohen aty: nën një të katërtën).</summary>
        IEnumerable<RebarSet> ContOf(string part, double s0, double s1) => ln.Rebar.Where(q => q.Part == part && Math.Min(q.Curve.Max(z => ln.SOf(z)), s1) - Math.Max(q.Curve.Min(z => ln.SOf(z)), s0) > 0.25 * (s1 - s0));

        /// <summary>
        /// Vendet e shtesave Ø<paramref name="d"/> në boshllëqet e shufrave vazhduese të një shtrese: të ndara në gjithë gjerësinë, simetrikisht, me
        /// hapësirë të lirë ≥ max(Ø; 25 mm); sipas copës që kalon aty (ajo e zhvendosur nga brenda ka boshllëqe më të ngushta).
        /// <paramref name="left"/>: sa mbeten pa vend.
        /// </summary>
        List<double> Gaps(string part, double s0, double s1, int dT, int d, ref int left, double over = 1e6)
        {
            List<double> Narrow(string of) => ContOf(of, s0, s1).GroupBy(q => (Math.Round(q.Curve.Min(z => ln.SOf(z)) / 10), Math.Round(q.Curve.Max(z => ln.SOf(z)) / 10)))
                                           .Select(g => g.SelectMany(q => Enumerable.Range(0, q.Count).Select(i => ln.VOf(q.Curve[0] + q.Offset(i)))).OrderBy(v => v).ToList())
                                           .Where(q => q.Count > 1).OrderBy(q => q[^1] - q[0]).FirstOrDefault() ?? new();
            var cont = Narrow(part); if (cont.Count == 0 || left <= 0) return new();
            if (part == BeamPart.TopCont) cont = cont.Concat(Narrow(BeamPart.TopFit)).OrderBy(v => v).Aggregate(new List<double>(), (l, v) => { if (l.Count == 0 || v - l[^1] > 40) l.Add(v); return l; });
            var room = Enumerable.Range(0, cont.Count - 1).Select(g => BeamLanes.Room(cont[g + 1] - cont[g], dT, d, r.MinClearSpacing)).ToArray();
            // copat që mbivendosen janë zhvendosur me Ø nga njëra-tjetra: shtesa mban hapësirën nga të dyja
            var near = ln.Rebar.Where(q => (q.Part == part || part == BeamPart.TopCont && q.Part == BeamPart.TopFit) && Math.Min(q.Curve.Max(z => ln.SOf(z)), s1) - Math.Max(q.Curve.Min(z => ln.SOf(z)), s0) > 50).SelectMany(q => Enumerable.Range(0, q.Count).Select(i => (V: ln.VOf(q.Curve[0] + q.Offset(i)), q.Dia))).ToList();
            var k = BeamLanes.Share(cont, room, left);
            for (int turn = 0; turn < 40; turn++)
            {
                int bad = Enumerable.Range(0, k.Length).FirstOrDefault(g => k[g] > 0 && Enumerable.Range(1, k[g]).Select(j => cont[g] + (cont[g + 1] - cont[g]) * j / (k[g] + 1)).Any(v => Math.Abs(v) > over + 1 || near.Any(q => Math.Abs(q.V - v) - (q.Dia + d) / 2 < Math.Max(Math.Max(q.Dia, d), r.MinClearSpacing) - 1)), -1);
                if (bad < 0) break; room[bad] = Math.Max(0, k[bad] - 1); room[k.Length - 1 - bad] = Math.Min(room[k.Length - 1 - bad], room[bad]); k = BeamLanes.Share(cont, room, left);
            }
            left -= k.Sum();
            // numri tek me dorë dhe një shufër e vazhduar në mes: e fundit te boshllëku më i gjerë, sa më afër mesit
            if (left == 1 && Enumerable.Range(0, k.Length).Where(g => k[g] < room[g] && Enumerable.Range(1, k[g] + 1).All(j => Math.Abs(cont[g] + (cont[g + 1] - cont[g]) * j / (k[g] + 2)) <= over + 1)).OrderByDescending(g => Math.Round((cont[g + 1] - cont[g]) / (k[g] + 1))).ThenBy(g => Math.Round(Math.Abs(cont[g] + cont[g + 1]))).Select(g => (int?)g).FirstOrDefault() is { } f) { k[f]++; left = 0; }
            return BeamLanes.Between(cont, k);
        }

        /// <summary>Thellësia (nga faqja e sipërme) e copës vazhduese më të ulët të një shtrese aty; <paramref name="def"/> kur nuk ka.</summary>
        double DeepOf(string part, double s0, double s1, double def)
            => ContOf(part, s0, s1).Select(q => -q.Curve.Zip(q.Curve.Skip(1)).Where(g => Math.Abs(ln.SOf(g.First) - ln.SOf(g.Second)) > 100).Select(g => ln.ZRel(g.First)).DefaultIfEmpty(-def).Max()).DefaultIfEmpty(def).Max();

        /// <summary>Ndarja e n shufrave në dy shtresa: sa nxë e para (EC2 8.2(2)); e dyta të paktën 2 (në qoshet e stafës).</summary>
        (int N1, int N2) Layers(double bw, int d, int n, int corners)
        {
            int cap = PerRow(bw, d, corners); if (n <= cap) return (n, 0);
            int n2 = Math.Max(2, n - cap); return (Math.Max(2, n - n2), n2);
        }

        /// <summary>
        /// Copa çift (e dyta, e katërta …) mbivendoset me fqinjen në kontakt: krah saj (zhvendosur Ø nga brenda), ose mbi të / nën të kur
        /// zhvendosja anash do ta ngushtonte hapësirën e lirë nën max(Ø; 25 mm) (EC2 8.2(2)).
        /// </summary>
        (double Side, double Up) LapSide(double bw, int d, int n, int idx, int corners = 2)
        {
            if (idx % 2 == 0 || n <= 0) return (0, 0); if (wish.Stack) return (0, d); if (n < 2) return (d, 0);
            var row = BeamLanes.Row(BeamLanes.Half(bw, c, dst, d) - d, d, n, corners, r.MinClearSpacing);
            if (Fits(n, corners) > 0) row = BeamLanes.Even(BeamLanes.Half(bw, c, dst, d) - d, n % 2 == 1 ? 2 * corners - 1 : corners);
            return row.Zip(row.Skip(1), (a, b) => b - a).Min() - d >= Math.Max(d, r.MinClearSpacing) - 0.5 ? (d, 0) : (0, d);
        }

        /// <summary>Sa kënde stafash ka prerja e hapësirës: aq shufra duhen në rreshtin e parë, sipër dhe poshtë (EC2 8.5(1)).</summary>
        int Corners(BeamSpan s) => r.BeamCornerBars ? Legs(s, shear.TryGetValue(s, out var x) ? x.Legs : 0) : 2;
        int PerRow(BeamSpan s, int d) => PerRow(s.B, d, Corners(s));
        int PerRow(double bw, int d, int corners) => corners <= 2 ? MaxPerLayer(bw, c, dst, d, r.MinClearSpacing) : BeamLanes.Most(BeamLanes.Half(bw, c, dst, d), d, corners, r.MinClearSpacing);

        /// <summary>Copë me n shufra të barabarta në gjerësinë bw; kthimet: dir = +1 lart (poshtë), −1 poshtë (sipër).</summary>
        void Piece(string part, int d, int n, End a, End b, int i0, int i1, int face, double depth, double bw, int dir,
                   double leg0, double leg1, double shift, int corners = 2)
        {
            void Set(double v, int cnt) => Bar(part, d, a, b, i0, i1, face, depth, cnt > 1 ? -v : v, dir, leg0, leg1, setCount: cnt, dist: cnt > 1 ? 2 * v : 0);
            // copat fqinje: zhvendosen nga brenda me Ø (mbivendosja kontakt krah për krah)
            double w = BeamLanes.Half(bw, c, dst, d) - shift; if (n <= 1) { Set(shift, 1); return; }
            var row = Fits(n, corners) > 0 ? BeamLanes.Mixed(w, n, corners).Main : BeamLanes.Row(w, d, n, corners, r.MinClearSpacing); var even = BeamLanes.Even(w, n);
            if (row.Zip(even, (x, y) => Math.Abs(x - y)).Max() < 1) { Set(w, n); return; }
            if (n < corners) { foreach (var v in row.Where(v => v > 1)) Set(v, 2); if (n % 2 == 1) Set(0, 1); return; }
            // ato te këndet e stafave një bashkësi, të tjerat në çifte simetrike dhe një në mes
            Set(w, corners); var rest = row.Where(v => BeamLanes.Even(w, corners).All(q => Math.Abs(q - v) > 1)).ToList();
            foreach (var v in rest.Where(v => v > 1)) Set(v, 2);
            foreach (var v in rest.Where(v => Math.Abs(v) <= 1)) Set(v, 1);
        }

        /// <summary>
        /// Shufra nga a te b në hapësirat i0..i1, në thellësinë <paramref name="depth"/> nga faqja (−1 sipër, +1 poshtë):
        /// paralel me aksin (edhe te trau i pjerrët), e përkulur te nyjet e vazhduara, e thyer 1:6 te shkallëzimet e vogla;
        /// kthimet vertikale (brenda kolonës); bishti pas kryqëzimit te thyerja. Gjatësia e vërtetë në shumëfish të 5 cm.
        /// </summary>
        void Bar(string part, int d, End ea, End eb, int i0, int i1, int face, double depth, double v, int dir,
                 double leg0, double leg1, int setCount = 1, double dist = 0)
        {
            // kur njëra shufër e bashkësisë nuk hyn fare te mbështetja (muri i pjerrët, ose që mbulon vetëm një pjesë të traut), ato që hyjnë nuk ndalen bashkë me të
            if (setCount > 1)
            {
                var at = Enumerable.Range(0, setCount).Select(i => v + dist * i / (setCount - 1)).ToList();
                foreach (var (e, side, i, leg) in new[] { (ea, -1, i0, leg0), (eb, 1, i1, leg1) })
                {
                    if (ln.Supports.FirstOrDefault(q => q.W > 0 && e.S >= q.Lo - 1 && e.S <= q.Hi + 1) is not { Kind: SupportKind.Wall } x) continue; double edge = side < 0 ? x.Hi : x.Lo;
                    bool In(IReadOnlyList<double> q) => side * (Pull(e, side, ln.Spans[i], leg, q).S - edge) > 50; if (In(at)) continue;
                    var on = at.Select(q => In(new[] { q })).ToList(); if (!on.Contains(true)) continue;
                    foreach (bool way in new[] { true, false })
                    {
                        var of = at.Where((_, j) => on[j] == way).ToList(); bool even = of.Count < 3 || of.Zip(of.Skip(1), (p0, p1) => p1 - p0).All(q => Math.Abs(q - (of[1] - of[0])) < 1);
                        if (even) Bar(part, d, ea, eb, i0, i1, face, depth, of[0], dir, leg0, leg1, of.Count, of[^1] - of[0]); else foreach (var q in of) Bar(part, d, ea, eb, i0, i1, face, depth, q, dir, leg0, leg1);
                    }
                    return;
                }
            }
            // faqja e jashtme nuk është gjithmonë e drejtë: te kolona e rrumbullakët a L shufrat mbarojnë ku mbaron betoni i saj, dhe te muri që trau
            // e prek vetëm me një cep kthehen brenda vetë traut
            End Pull(End e, int side, BeamSpan sp, double leg, IReadOnlyList<double>? lanes = null)
            {
                bool last = side < 0 ? i0 == 0 && e.S <= ln.Supports[0].Hi + 1 : i1 == ln.Spans.Count - 1 && e.S >= ln.Supports[^1].Lo - 1;      // edhe skaji i drejtë (hekurat anësorë) te mbështetja e fundit
                if (!e.Hook && !last || ln.Supports.FirstOrDefault(q => q.W > 0 && e.S >= q.Lo - 1 && e.S <= q.Hi + 1) is not { Kind: SupportKind.Column or SupportKind.Wall } x) return e;
                double z = sp.Plane(e.S, Zr(sp, face, depth)).Y; var zs = new[] { z, z + dir * (leg + (leg > 0 ? 20 : 0)) }; var vs = lanes ?? Enumerable.Range(0, Math.Max(1, setCount)).Select(i => v + (setCount > 1 ? dist * i / (setCount - 1) : 0)).ToList();
                // muri pak më i hollë se trau që vjen në drejtim të tij (25 me 30): shufra e cepit përkulet deri 3.5 cm nga brenda sa hyn
                double mid = 0, slim = 0; if (x is { Kind: SupportKind.Wall, El: { } wl } && BeamAnchor.Hinge(ln, x)) { var q = Beams.WallFootprint(wl).Select(t => (t - ln.A).Dot(ln.V)).ToList(); mid = (q.Max() + q.Min()) / 2; if (wl.B < sp.B - 1 && wl.B > sp.B - 70) slim = 35; }
                double m = c + dst - 3; bool In(double s, double q, double y) => At(s, q, y) || slim > 0 && Enumerable.Range(1, (int)(slim / 5)).Any(t => At(s, q + Math.Sign(mid - q) * Math.Min(t * 5, Math.Abs(mid - q)), y)); bool At(double s, double q, double y) => ln.Solid(x, s + side * m, q, y) && ln.Solid(x, s + side * 0.7 * m, q + 0.7 * m, y) && ln.Solid(x, s + side * 0.7 * m, q - 0.7 * m, y);
                double K(IReadOnlyList<double> at) { for (double k2 = 0; k2 <= x.W + 2 * m; k2 += 10) if (vs.All(q => at.All(y => In(e.S - side * k2, q, y)))) return k2; return -1; }
                double k0 = K(zs); if (k0 < 0) return e;
                // këmba që zgjatet poshtë traut për ankorimin mbetet në kolonën vetë: te kolona e rrumbullakët aty nuk ka më qoshe trarësh
                double under = sp.Plane(e.S, -sp.H - 100).Y; if (e.Hook && dir < 0 && leg > 0 && ln.Solid(x, x.S, 0, under) && K(zs.Append(under).ToList()) is var k1 && k1 > k0 && k1 <= k0 + 60) k0 = k1;
                return k0 > 0 ? e with { S = e.S - side * k0, Hook = e.Hook || dir == 0 } : e;
            }
            ea = Pull(ea, -1, ln.Spans[i0], leg0); eb = Pull(eb, 1, ln.Spans[i1], leg1);
            bool hook0 = ea.Hook && dir != 0, hook1 = eb.Hook && dir != 0;
            bool tail0 = ea.Tail.Len > 1, tail1 = eb.Tail.Len > 1;
            double a = ea.S, b = eb.S, t0 = ea.Tail.Len, t1 = eb.Tail.Len;
            List<P2> Build()
            {
                int j0 = SpanIdx(a, i0, i1), j1 = SpanIdx(b, i0, i1);
                if (j1 < j0) j1 = j0;
                var pl = Path(a, b, j0, j1, face, depth);
                if (tail0) pl.Insert(0, pl[0] + ea.Tail.Unit * t0);
                else if (hook0) pl.Insert(0, pl[0] + new P2(0, dir * leg0));
                if (tail1) pl.Add(pl[^1] + eb.Tail.Unit * t1);
                else if (hook1) pl.Add(pl[^1] + new P2(0, dir * leg1));
                return pl;
            }
            // gjatësia në shumëfish të 5 cm: skaji i lirë zgjatet, skaji me kthim/bisht (ose te faqja e hapit) afrohet; disa kalime
            // (pjerrësia). Kur skaji i lirë do dilte nga trau dhe tjetri është i fiksuar, copa shkurtohet nga skaji i lirë.
            bool fixed0 = hook0 || tail0 || ea.Hook, fixed1 = hook1 || tail1 || eb.Hook;
            double target = 0, a00 = a, b00 = b;
            for (int pass = 0; pass < 2; pass++)
            {
                a = a00; b = b00; t0 = ea.Tail.Len; t1 = eb.Tail.Len;
                bool clamped = false;
                for (int it = 0; it < 3; it++)
                {
                    double l = PolyLen(Build());
                    if (it == 0) target = fixed0 && fixed1 || pass == 1 ? Num.Down(l, 50) : Num.Up(l, 50);
                    double extra = target - l;
                    if (Math.Abs(extra) < 0.05) break;
                    if (fixed0 && fixed1)
                    {
                        if (tail0) t0 += extra / 2; else a -= extra / 2;
                        if (tail1) t1 += extra / 2; else b += extra / 2;
                    }
                    else if (fixed0) b += extra;
                    else a -= extra;
                    if (a < End0 - 1 && !tail0) { if (fixed1) clamped = true; b += End0 - a; a = End0; }
                    if (b > End1 + 1 && !tail1) { if (fixed0) clamped = true; a -= b - End1; b = End1; }
                }
                if (!clamped) break;
            }
            var pts = Build().Select(q => ln.FromPlane(q, v)).ToList();
            string shape = hook0 && hook1 ? "U" : hook0 || hook1 || tail0 || tail1 ? "L" : pts.Count > 2 ? "thyer" : "drejt";
            if (tail0 && tail1 || (hook0 || tail0) && (hook1 || tail1)) shape = "U";
            var set = new RebarSet
            {
                Id = $"{ln.Id}-{part}{++k}", Dia = d, Count = setCount, Shape = shape, Curve = pts,
                Dist = setCount > 1 ? new P3(ln.V.X * dist, ln.V.Y * dist, 0) : new P3(0, 0, 0),
                Spacing = setCount > 1 ? Math.Round(dist / (setCount - 1)) : 0,
                Length = target, Origin = "auto", Partition = Tag + ln.Id, Part = part,
                Comment = $"{ln.Level} {ln.Where}",
            };
            Attach(set, (a + b) / 2);
        }

        void Attach(RebarSet set, double s)
        {
            var el = ln.Elements.OrderBy(e => Dist(e, s)).First();
            el.Rebar.Add(set);
        }

        double Dist(Element e, double s)
        {
            double a = ln.SOf(e.P1), b = ln.SOf(e.P2);
            if (a > b) (a, b) = (b, a);
            return s < a ? a - s : s > b ? s - b : 0;
        }

        // ======================================================== stafat

        /// <summary>
        /// Zonat e stafave të hapësirës: e dendur max(lcr; drita·0.25) pranë çdo mbështetjeje (lcr = hw DCM, 1.5hw DCH, EC8 5.4.3.1.2 /
        /// 5.5.3.1.3), hapi min(hw/4; 24Øst; 225 | 175; 8 | 6 dbL) dhe ≤ 10 cm (praktikë); mesi ≤ min(0.75d; 20 cm) dhe Asw/s i MIDAS-it.
        /// Stafa e parë 5 cm nga faqja.
        /// </summary>
        void Stirrups(BeamSpan s, int dbl)
        {
            int line = dst; dst = shear[s].Dia;
            StirrupsOf(s, dbl);
            dst = line;
        }

        /// <summary>Asw/s (mm²/m) që kërkon prerja: MIDAS, ose NEd i kolonës që mbillet mbi hapësirë kur MIDAS-i nuk e jep.</summary>
        double ShearNeed(BeamSpan s)
        {
            if (s.Req.F is not null) return Math.Max(ZoneNeed(s, true), ZoneNeed(s, false));
            if (s.Req is { Known: true, Shear: > 0 } q) return Math.Max(q.Shear, CapNeed(s));
            double d = s.H - c - dst - 10;
            return ln.Planted.Where(z => z.N > 0 && z.S > s.Face0 && z.S < s.Face1)
                     .Select(z => Checks.Checker.PlantedShear(s, z) * 1e6 / (0.9 * d * r.Fyk / 1.15)).DefaultIfEmpty(0).Max() + CapNeed(s);
        }

        /// <summary>Asw/s (mm²/m) nga kapaciteti kur analiza nuk jep forca: vetëm γRd·ΣMRb/lcl, njësoj në gjithë dritën.</summary>
        double CapNeed(BeamSpan s) => s.Req.F is null && cap.GetValueOrDefault(s) is { } k ? ForceDesign.Asw(k.Max(), s.H, c, r) : 0;

        /// <summary>Asw/s (mm²/m) te skajet ose në mes, nga forcat e analizës dhe nga kapaciteti.</summary>
        double ZoneNeed(BeamSpan s, bool ends)
        {
            var f = s.Req.F!; var k = cap.GetValueOrDefault(s) ?? new double[3]; double v = ends ? Math.Max(Math.Max(f.VI, f.VJ), Math.Max(k[0], k[2])) : Math.Max(f.VM, k[1]); return ForceDesign.Asw(v, s.H, c, r);
        }

        /// <summary>
        /// Stafa më e thjeshtë që e mban prerjen me hap ≥ 7.5 cm: Ø e studios, pastaj Ø deri <see cref="Urim.BeamStirrupDiaMax"/>, pastaj
        /// dy degë më shumë (largësia mesatare ndërmjet tyre ≥ <see cref="Urim.BeamLegMin"/>, asgjëkundi nën 5 cm). Kur asnjëra nuk mjafton, ajo me më shumë çelik:
        /// hapi zbret deri 5 cm dhe kontrolli thotë nëse prerja e traut është e vogël.
        /// </summary>
        (int Dia, int Legs) ShearPick(BeamSpan s, int least = 0)
        {
            int legs = Legs(s, least); double need = ShearNeed(s), tor = BeamTorsion.Of(s, c, r)?.Leg ?? 0;       // përdredhja: çdo krah mban edhe të vetën
            if (need <= 0 && tor <= 0) return (dst, least);
            var dias = new[] { dst, Math.Max(dst, r.BeamStirrupDiaMax) }.Distinct().ToList();
            var all = new List<(int Dia, int Legs)>();
            for (int n = legs; n == legs || (s.B - 2 * c - dst) / (n - 1) >= r.BeamLegMin && BeamLanes.LegMin(s.B, c, dst, main, n) >= 50; n += 2) all.AddRange(dias.Select(d => (d, n)));
            foreach (var x in all) if (x.Legs * Urim.Area(x.Dia) * 1000 / (need + x.Legs * tor) >= 75) return x;
            return all.OrderByDescending(x => x.Legs * Urim.Area(x.Dia)).First();
        }

        void StirrupsOf(BeamSpan s, int dbl)
        {
            bool dch = r.Class == Ductility.DCH;
            double hw = s.H, d = s.H - c - dst - 10;
            double lcr = dch ? 1.5 * hw : hw;
            double scrEc8 = CritMax(s, dbl);
            double scr = Math.Min(Num.Down(scrEc8, 25), r.BeamStirrupCrit);
            double smid = Math.Min(Num.Down(0.75 * d, 25), r.BeamStirrupMid);
            if (sCritOv > 0) scr = sCritOv;
            if (sMidOv > 0) smid = sMidOv;
            var loops = Loops(s, shear[s].Legs);
            int legs = loops.Count * 2;
            var tor = BeamTorsion.Of(s, c, r);
            if (sCritOv <= 0 && s.Req is { Known: true, Shear: > 0 } q)
            {
                double tl = legs * (tor?.Leg ?? 0), sv = legs * Urim.Area(dst) * 1000 / (q.F is null ? q.Shear : Math.Max(ZoneNeed(s, true) + tl, 1)), sm = q.F is null ? sv : legs * Urim.Area(dst) * 1000 / Math.Max(ZoneNeed(s, false) + tl, 1);
                if (tor is not null) { sv = Math.Min(sv, tor.Step); sm = Math.Min(sm, tor.Step); }
                if (sv < scr) scr = Math.Max(50, Num.Down(sv, 25));
                if (sm < smid) smid = Math.Max(scr, Num.Down(sm, 25));
            }
            if (sCritOv <= 0 && CapNeed(s) is > 0 and var ck) { double sk = Math.Max(50, Num.Down(legs * Urim.Area(dst) * 1000 / ck, 25)); scr = Math.Min(scr, sk); smid = Math.Max(scr, Math.Min(smid, sk)); }
            // thyerja pa mbështetje: stafat e devijimit Asw = 2·As·fyd·sin(Δθ/2)/fywd brenda ±h/2 (≥ 3 të mbyllura, praktikë)
            if (sCritOv <= 0)
                foreach (var x in new[] { s.Left, s.Right })
                {
                    if (x is not { Kind: SupportKind.Knee } || LeftOf(x) is not { } kl || RightOf(x) is not { } kr) continue;
                    double dth = Math.Abs(Math.Atan2(kr.Sin, kr.Cos) - Math.Atan2(kl.Sin, kl.Cos));
                    double asb = ln.Rebar.Where(z => z.Part is BeamPart.BotCont or BeamPart.TopCont && z.Curve.Count > 2)
                                         .Where(z => z.Curve.Min(q => ln.SOf(q)) < x.S - 50 && z.Curve.Max(q => ln.SOf(q)) > x.S + 50)
                                         .GroupBy(z => z.Part).Select(g => g.Sum(z => z.Count * Urim.Area((int)z.Dia))).DefaultIfEmpty(0).Max();
                    int nReq = Math.Max(3, (int)Math.Ceiling(2 * asb * Math.Sin(dth / 2) / (legs * Urim.Area(dst)) - 1e-9));
                    double sk = Math.Max(50, Num.Down(s.H / 2 / Math.Ceiling(nReq / 2.0), 25));
                    if (sk < scr) scr = sk;
                }
            usedCrit = usedCrit == 0 ? scr : Math.Min(usedCrit, scr); usedMid = Math.Max(usedMid, smid); usedDst = Math.Max(usedDst, dst);
            double f0 = s.Face0, f1 = s.Face1, ln0 = f1 - f0;
            // hapësirë e shkurtër ndërmjet dy kolonave ose konsol i shkurtër (stub): stafa të dendura në gjithë dritën;
            // vetëm nën 4 cm nuk ka vend për stafë (aty e mban nyja e kolonës)
            if (ln0 < 40) return;
            double first = r.FirstStirrup;
            bool dense0 = s.Left is not null, dense1 = s.Right is not null;
            double lc = Num.Up(Math.Max(lcr, r.BeamDenseFraction * ln0), 50);
            // konsoli: e dendur vetëm te rrënja; skaji i lirë mesi
            var xs = new List<(double X, string Z, double S)>();
            double l0 = dense0 ? lc : 0, l1 = dense1 ? lc : 0;
            if (l0 + l1 >= ln0 - 2 * smid)
            {
                // gjithë hapësira e dendur; drita < 2·5 + 3 cm: një stafë në mes
                double g = ln0 - 2 * first; int nn = Math.Max(1, (int)Math.Ceiling(g / scr - 1e-9));
                if (g < 30) xs.Add(((f0 + f1) / 2, "L", scr));
                else for (int i = 0; i <= nn; i++) xs.Add((f0 + first + g * i / nn, "L", scr));
            }
            else
            {
                var left = new List<double>(); var right = new List<double>();
                if (dense0) for (double x = f0 + first; x <= f0 + l0 + 1; x += scr) left.Add(x);
                else left.Add(f0 + first);
                if (dense1) for (double x = f1 - first; x >= f1 - l1 - 1; x -= scr) right.Add(x);
                else right.Add(f1 - first);
                right.Reverse();
                double ga = left[^1], gb = right[0], gap = gb - ga;
                int nm = Math.Max(1, (int)Math.Ceiling(gap / smid - 1e-9));
                foreach (var x in left) xs.Add((x, dense0 ? "L" : "M", dense0 ? scr : smid));
                for (int i = 1; i < nm; i++) xs.Add((ga + gap * i / nm, "M", smid));
                foreach (var x in right) xs.Add((x, dense1 ? "R" : "M", dense1 ? scr : smid));
            }
            // zona e re fillon dhe mbaron te një stafë ekzistuese: asnjë hap më i madh se ai i zonës fqinje
            void Snap(ref double a, ref double b)
            {
                double a1 = a, b1 = b;
                a = xs.Where(x => x.X <= a1 + 1).Select(x => x.X).DefaultIfEmpty(a1).Max(); b = xs.Where(x => x.X >= b1 - 1).Select(x => x.X).DefaultIfEmpty(b1).Min();
            }
            // EC8 5.6.3(4): përgjatë mbivendosjes hapi ≤ min(h/4; 100), h = përmasa më e vogël e prerjes
            if (r.BeamLapStirrups)
            {
                double slap = Math.Max(50, Num.Down(Math.Min(Math.Min(s.B, s.H) / 4, 100), 5));
                // mbivendosja më afër se dy hapa mesi me zonën e dendur (ose me një tjetër) vazhdon deri te ajo: një rrip 17 cm me hap 17.5 mes dy
                // zonave me hap 7.5 nuk bëhet në kantier
                var laps = new List<(double A, double B)>();
                foreach (var (za, zb0) in lapZones.OrderBy(z => z.A))
                {
                    double a0 = Math.Max(za, f0 + first), b0 = Math.Min(zb0, f1 - first); if (b0 - a0 < 50) continue;
                    if (dense0 && a0 > f0 + l0 && a0 - (f0 + l0) < 2 * smid) a0 = f0 + l0;
                    if (dense1 && b0 < f1 - l1 && f1 - l1 - b0 < 2 * smid) b0 = f1 - l1;
                    if (laps.Count > 0 && a0 - laps[^1].B < 2 * smid) laps[^1] = (Math.Min(laps[^1].A, a0), Math.Max(laps[^1].B, b0)); else laps.Add((a0, b0));
                }
                foreach (var (za, zb0) in laps)
                {
                    double a0 = za, b0 = zb0;
                    // vetëm ku hapi i zonës është më i madh se kufiri
                    if (xs.Where(x => x.X > a0 - x.S && x.X < b0 + x.S).All(x => x.S <= slap)) continue;
                    Snap(ref a0, ref b0);
                    xs.RemoveAll(x => x.X > a0 - 1 && x.X < b0 + 1);
                    int np = Math.Max(1, (int)Math.Ceiling((b0 - a0) / slap - 1e-9));
                    for (int i = 0; i <= np; i++) xs.Add((a0 + (b0 - a0) * i / np, "P", slap));
                }
                xs = xs.OrderBy(x => x.X).ToList();
                // asnjë boshllëk më i madh se hapi i zonës fqinje (pas heqjes së stafave te skajet e mbivendosjes)
                for (int i = 1; i < xs.Count; i++)
                    if (xs[i].X - xs[i - 1].X < 30) { xs.RemoveAt(xs[i].Z == "P" ? i - 1 : i); i--; }
            }
            // nën kolonën / murin që mbillet mbi tra: stafa të dendura (hapi kritik) në gjatësinë e tij + 2h nga secila anë (EC8 5.4.3.1.2(2))
            bool planted = false;
            foreach (var pz in ln.Planted.Where(z => z.S1 > f0 && z.S0 < f1))
            {
                double reach = Eurocode.PlantedReach(s.H), a0 = Math.Max(pz.S0 - reach, f0 + first), b0 = Math.Min(pz.S1 + reach, f1 - first);
                if (b0 - a0 < 50) continue;
                double sk = scr;
                // pa Asw nga MIDAS: prerja nga NEd e elementit (cotθ = 1, EC2 6.2.3)
                if (sCritOv <= 0 && !(s.Req is { Known: true, Shear: > 0 }) && pz.N > 0 && pz.S > f0 && pz.S < f1)
                {
                    double v = Checks.Checker.PlantedShear(s, pz) * 1000, sv = legs * Urim.Area(dst) * 0.9 * d * r.Fyk / 1.15 / Math.Max(v, 1);
                    if (sv < sk) sk = Math.Max(50, Num.Down(sv, 25));
                }
                usedCrit = Math.Min(usedCrit, sk);
                // afër zonës së dendur te mbështetja (< 3 hapa mesi, pra ≤ 2 stafa mesi ndërmjet): bashkohen
                if (dense0 && a0 - (f0 + l0) < 3 * smid) a0 = f0 + first;
                if (dense1 && (f1 - l1) - b0 < 3 * smid) b0 = f1 - first;
                if (xs.Where(x => x.X > a0 - x.S && x.X < b0 + x.S).All(x => x.S <= sk))
                {
                    // zonat janë të dendura, por mes dy zonave (mbështetja – mbivendosja) mund të ketë mbetur një hap mesi: mbushet
                    var near = xs.Where(x => x.X > a0 - sk && x.X < b0 + sk).Select(x => x.X).OrderBy(x => x).ToList();
                    for (int i = 1; i < near.Count; i++)
                    {
                        double gap = near[i] - near[i - 1]; int n = (int)Math.Ceiling(gap / sk - 0.05);
                        for (int k = 1; k < n; k++) { xs.Add((near[i - 1] + gap * k / n, "K", sk)); planted = true; }
                    }
                    continue;
                }
                Snap(ref a0, ref b0);
                xs.RemoveAll(x => x.X > a0 - 1 && x.X < b0 + 1);
                int np = Math.Max(1, (int)Math.Ceiling((b0 - a0) / sk - 1e-9));
                for (int i = 0; i <= np; i++) xs.Add((a0 + (b0 - a0) * i / np, "K", sk));
                planted = true;
            }
            if (planted)
            {
                xs = xs.OrderBy(x => x.X).ToList();
                for (int i = 1; i < xs.Count; i++)
                    if (xs[i].X - xs[i - 1].X < 30) { xs.RemoveAt(xs[i].Z == "K" ? i - 1 : i); i--; }
            }
            // bashkësitë: një për çdo varg të njëpasnjëshëm të së njëjtës zonë (hap i njëtrajtshëm) dhe për stafë
            var runs = new List<List<(double X, string Z, double S)>>();
            foreach (var x in xs.OrderBy(x => x.X))
                if (runs.Count > 0 && runs[^1][^1].Z == x.Z && Math.Abs(runs[^1][^1].S - x.S) < 1) runs[^1].Add(x); else runs.Add(new() { x });
            // vargu me hap jo të njëtrajtshëm (pas heqjeve) ndahet që çdo bashkësi të ketë hap të barabartë
            var even = new List<List<(double X, string Z, double S)>>();
            foreach (var rn in runs)
            {
                var cur = new List<(double X, string Z, double S)> { rn[0] };
                for (int i = 1; i < rn.Count; i++)
                {
                    if (cur.Count >= 2 && Math.Abs((rn[i].X - cur[^1].X) - (cur[1].X - cur[0].X)) > 2) { even.Add(cur); cur = new(); }
                    cur.Add(rn[i]);
                }
                even.Add(cur);
            }
            foreach (var zg in even)
            {
                var pts = zg.Select(x => x.X).OrderBy(x => x).ToList();
                double nominal = zg[0].S;
                for (int li = 0; li < loops.Count; li++)
                {
                    var (va, vb) = loops[li];
                    // pingul me aksin (edhe te trau i pjerrët, EC2 9.2.2(1): 45°–90°)
                    double zt = -c - dst / 2.0, zb = -s.H + c + dst / 2.0;
                    double x0 = pts[0];
                    var loop = new List<P3> { ln.P(x0, va, zb, s), ln.P(x0, vb, zb, s), ln.P(x0, vb, zt, s), ln.P(x0, va, zt, s) };
                    loop.Add(loop[0]);
                    double per = 2 * (vb - va) + 2 * (zt - zb);
                    double run = pts[^1] - x0;
                    var set = new RebarSet
                    {
                        Id = $"{ln.Id}-ST{++k}", Dia = dst, Count = pts.Count, Shape = "stafe", Curve = loop,
                        Dist = pts.Count > 1 ? new P3(ln.U.X * s.Cos * run, ln.U.Y * s.Cos * run, s.Sin * run) : new P3(0, 0, 0),
                        Spacing = pts.Count > 1 ? Math.Round((pts[^1] - x0) / (pts.Count - 1)) : 0,
                        Length = Num.Up(per + 2 * r.StirrupHook(dst), r.LengthStep), Origin = "auto", Partition = Tag + ln.Id,
                        Part = BeamPart.Stirrup, HooksAlternate = true,
                        Comment = $"z{s.I}:{zg[0].Z}:{nominal:0}",
                    };
                    Attach(set, (x0 + pts[^1]) / 2);
                }
            }
        }

        /// <summary>Stafat e prerjes (v0, v1): një e jashtme dhe të brendshme që kapin nga dy shufra fqinje.</summary>
        List<(double A, double B)> Loops(BeamSpan s, int legsMin) => BeamLanes.Loops(s.B, c, dst, main, Legs(s, legsMin));

        /// <summary>Numri i këmbëve: dy; b − 2c &gt; 30 cm → stafa të brendshme që ndajnë këmbët njëtrajtësisht.</summary>
        int Legs(BeamSpan s, int legsMin)
        {
            double wo = s.B / 2 - c - dst / 2.0;
            int nl = 2 + 2 * (int)Math.Ceiling(Math.Max(0, s.B - 2 * c - r.BeamLegSpacing) / r.BeamLegSpacing - 1e-9);
            // EC2 9.2.2(8): largësia tërthore e degëve ≤ 0.75d ≤ 600 mm (trarët e gjerë e të ulët, p.sh. 70x30)
            double st = Math.Min(Math.Min(r.BeamLegSpacing, 0.75 * (s.H - c - dst - 10)), 600);
            int need = (int)Math.Ceiling(2 * wo / st - 1e-9) + 1;
            nl = Math.Max(Math.Max(nl, need + need % 2), legsMin);
            while (nl > 2 && BeamLanes.LegGap(s.B, c, dst, main, nl) > st + 5) nl += 2;
            return nl;
        }
    }

    /// <summary>
    /// Stafat varëse (EC2 9.2.5) në trarin kryesor ku mbështetet trau sekondar: n stafa në secilën anë me hap 5 cm,
    /// e para 2.5 cm nga faqja e trarit sekondar (praktikë; forca e varjes nuk vjen nga MIDAS).
    /// </summary>
    static void Hangers(BeamLine ln, VkProject p, Urim r)
    {
        double c = Beams.Cover(p, ln); int dst = r.StirrupDia, k = 0;
        foreach (var (s, bsec, _) in ln.Carried)
        {
            var sp = ln.SpanAt(s);
            double wo = sp.B / 2 - c - dst / 2.0, zt = -c - dst / 2.0, zb = -sp.H + c + dst / 2.0;
            foreach (int side in new[] { -1, 1 })
            {
                double x0 = s + side * (bsec / 2 + 25), x1 = x0 + side * 50 * (r.BeamHangersPerSide - 1);
                double xa = Math.Min(x0, x1), run = Math.Abs(x1 - x0);
                var loop = new List<P3> { ln.P(xa, -wo, zb, sp), ln.P(xa, wo, zb, sp), ln.P(xa, wo, zt, sp), ln.P(xa, -wo, zt, sp) };
                loop.Add(loop[0]);
                double per = 4 * wo + 2 * (zt - zb);
                var set = new RebarSet
                {
                    Id = $"{ln.Id}-VA{++k}", Dia = dst, Count = r.BeamHangersPerSide, Shape = "stafe", Curve = loop,
                    Dist = new P3(ln.U.X * sp.Cos * run, ln.U.Y * sp.Cos * run, sp.Sin * run), Spacing = r.BeamHangersPerSide > 1 ? 50 : 0,
                    Length = Num.Up(per + 2 * r.StirrupHook(dst), r.LengthStep), Origin = "auto", Partition = Tag + ln.Id,
                    Part = BeamPart.Hanger, HooksAlternate = true, Comment = "varëse",
                };
                var el = ln.Elements.OrderBy(e => Math.Abs((ln.SOf(e.P1) + ln.SOf(e.P2)) / 2 - s)).First();
                el.Rebar.Add(set);
            }
        }
    }
}
