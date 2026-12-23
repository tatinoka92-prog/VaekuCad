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

    /// <summary>Armon linjat e trarëve pa armim (Revit / me dorë mbeten si janë). Kthen numrin e linjave të armuara.</summary>
    public static int Run(VkProject p, Urim r, List<string> log)
    {
        r = r.For(p.Info);
        // trarët lidhës: kërkesat EC8 (ρ ≥ 0.4 %, forca lidhëse, trau balancues) para armimit
        PileDesign.Normalize(p);
        if (p.Elements.Any(Footings.IsTie)) Footings.Run(p, r);
        foreach (var b in p.Of(Cat.Beam)) b.Rebar.RemoveAll(x => x.Origin == "auto");
        var lines = Beams.Lines(p);
        int n = 0, kept = 0, minimal = 0;
        foreach (var ln in lines)
        {
            if (ln.Rebar.Any()) { kept++; continue; }
            if (ln.Spans.Count == 0) continue;
            if (!ln.Spans.Any(s => s.Req.Known)) minimal++;
            if (Guard.Try(log, $"trau {ln.Where}", () => new Job(p, ln, r, log).Run())) n++;
            else foreach (var e in ln.Elements) e.Rebar.RemoveAll(x => x.Origin == "auto");
        }
        foreach (var ln in lines.Where(l => l.Carried.Count > 0 && l.Rebar.Any() && l.Rebar.All(x => x.Origin == "auto")))
            Hangers(ln, p, r);
        if (n > 0 || kept > 0)
            log.Add($"Trarët: u armuan {n} linja sipas rregullave" + (kept > 0 ? $", {kept} kanë armim nga Revit/me dorë (vetëm kontrollohen)" : "")
                    + (minimal > 0 ? $"; {minimal} pa As nga MIDAS – armim minimal (EC2/EC8), kontrollo ngarkesat." : "."));
        return n;
    }

    /// <summary>Kthimi (këmba) në skajin e trarit: h − 2(c + Øst), poshtë në shumëfish të 5 cm.</summary>
    public static double Leg(double h, double cover, double dst) => Math.Max(150, Num.Down(h - 2 * (cover + dst), 50));

    /// <summary>Numri maksimal i shufrave në një shtresë (EC2 8.2: hapësira e lirë ≥ max(Ø; 20; dg + 5 = 25)).</summary>
    public static int MaxPerLayer(double b, double cover, double dst, double dia)
    {
        double smin = Math.Max(dia, 25);
        return Math.Max(2, (int)Math.Floor((b - 2 * cover - 2 * dst - dia) / (dia + smin) + 1e-9) + 1);
    }

    sealed class Job
    {
        readonly VkProject p; readonly BeamLine ln; readonly Urim r; readonly List<string> log;
        readonly double c; int dst;
        int k;
        bool manual; double sCritOv, sMidOv, usedCrit, usedMid; int usedDst;
        /// <summary>Zonat e mbivendosjes së copave vazhduese (s0, s1): stafat aty ≤ min(bw/4, 100) (EC8 5.6.3(4)).</summary>
        readonly List<(double A, double B)> lapZones = new();
        public Job(VkProject p, BeamLine ln, Urim r, List<string> log)
        {
            this.p = p; this.ln = ln; this.r = r; this.log = log;
            c = p.Info.CoverBeam; dst = r.StirrupDia;
        }

        double AsMin(BeamSpan s)
        {
            double d = s.H - c - dst - 10, fctm = Eurocode.Fctm(r.Fck);
            // EC2 9.2.1.1(1) dhe EC8 5.4.3.1.2(5): ρmin = 0.5 fctm/fyk në gjithë gjatësinë
            return Math.Max(Math.Max(0.26 * fctm / r.Fyk * s.B * d, 0.0013 * s.B * d), 0.5 * fctm / r.Fyk * s.B * d);
        }

        /// <summary>2Ø14 sipër dhe poshtë në gjithë gjatësinë: EC8 5.5.3.1.3(2) te DCH; te DCM vetëm me <see cref="Urim.BeamMin2d14"/>.</summary>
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
            double tcNeed = Math.Max(Min2d14, spans.Max(s => Math.Max(AsMin(s), s.Req.Known ? s.Req.TopM : 0)));
            tcNeed = Math.Max(tcNeed, 0.25 * topSup.DefaultIfEmpty(0).Max());   // EC8 5.5.3.1.3(3): 1/4 e sipërmes vazhdon
            double bMin = spans.Min(s => s.B);
            double hMin = spans.Min(s => s.H);

            // EC8 5.6.2.2(2): Ø që kalon nëpër nyjet me kolonat (ρ'/ρmax ≈ 0.6 – kontrolli e llogarit me hekurin e vendosur)
            bool dch = r.Class == Ductility.DCH;
            double dJoint = double.MaxValue;
            foreach (var x in sup.Where(x => x.Kind == SupportKind.Column))
            {
                bool interior = spans.Count(s => s.Left == x || s.Right == x) >= 2;
                dJoint = Math.Min(dJoint, Eurocode.JointBarMax(x.W, r.Fck, r.Fyk, dch, interior, 0.6, Beams.NuJoint(p, x, ln.Z, r)));
            }
            var dias = r.BeamDia.Where(d => d <= dJoint + 0.01).DefaultIfEmpty(r.BeamDia.Min()).ToArray();

            // ---------------- sipër vazhdues
            int dT = dias[0], nTc = Math.Max(2, Bars(tcNeed, dT));
            foreach (var d in dias) { dT = d; nTc = Math.Max(2, Bars(tcNeed, d)); if (nTc <= 4) break; }
            // ---------------- shtesat sipër
            int dE = dT;
            var nTe = topSup.Select(t => Math.Max(0, Bars(t - nTc * Urim.Area(dT), dE))).ToArray();
            int cap = 2 * MaxPerLayer(bMin, c, dst, dE) - nTc;
            foreach (var d in dias.Where(x => x >= dT))
            {
                dE = d;
                nTe = topSup.Select(t => Math.Max(0, Bars(t - nTc * Urim.Area(dT), d))).ToArray();
                cap = 2 * MaxPerLayer(bMin, c, dst, d) - nTc;
                if (nTe.DefaultIfEmpty(0).Max() <= cap) break;
            }
            // ---------------- poshtë
            var bNeed = spans.Select(s =>
            {
                double mn = Math.Max(AsMin(s), Min2d14);
                var q = s.Req;
                double need = q.Known ? Math.Max(Math.Max(q.BotM, Math.Max(q.BotI, q.BotJ)), mn) : mn;
                // EC8 5.4.3.1.2(4): në zonat kritike hekuri i shtypur ≥ 0.5 i tërhequri
                if (s.Left is { } a) need = Math.Max(need, 0.5 * topSup[sup.IndexOf(a)]);
                if (s.Right is { } b) need = Math.Max(need, 0.5 * topSup[sup.IndexOf(b)]);
                // konsoli: poshtë shtypet te rrënja, ≥ 0.5 e sipërmes atje (EC8 5.4.3.1.2(4), si kontrolli)
                if (s.Cantilever)
                    need = Math.Max(Math.Max(mn, q.Known ? q.BotM : 0), 0.5 * topSup[sup.IndexOf((s.Left ?? s.Right)!)]);
                return need;
            }).ToArray();
            int dB = dias[0];
            foreach (var d in dias)
            {
                dB = d;
                if (bNeed.Max(x => Math.Max(2, Bars(x, d))) <= MaxPerLayer(bMin, c, dst, d)) break;
            }
            // stafat: Ø10 kur shufrat janë ≥ Ø25 (EC8 5.6.1, dbw ≥ dbL/4)
            if (Math.Max(dT, Math.Max(dE, dB)) >= 25) dst = Math.Max(dst, 10);

            // ---------------- ndryshimet me dorë (redaktori live): zëvendësojnë zgjedhjen automatike, kontrolli i gjykon
            var mv = p.Manual.Get(Kind, Key(ln));
            if (mv.Count > 0)
            {
                manual = true;
                if (ManualValues.Bars(mv, "sipër") is { } tc) { nTc = Math.Max(2, tc.N); dT = tc.D; }
                int dE0 = dE;
                if (ManualValues.Dia(mv, "shtesë Ø") is { } de) dE = de;
                for (int k2 = 0; k2 < nTe.Length; k2++)
                    nTe[k2] = ManualValues.Int(mv, $"shtesë {k2}") is { } ne ? ne
                            : dE != dE0 || mv.ContainsKey("sipër") ? Math.Max(0, Bars(topSup[k2] - nTc * Urim.Area(dT), dE)) : nTe[k2];
                if (ManualValues.Dia(mv, "poshtë Ø") is { } db) dB = db;
                for (int i2 = 0; i2 < bNeed.Length; i2++)
                    if (ManualValues.Int(mv, $"poshtë {i2}") is { } nb) bNeed[i2] = Math.Max(2, nb) * Urim.Area(dB);
                if (ManualValues.Stirrups(mv, "stafat") is { } st) { dst = st.Dia; sCritOv = st.SCrit; sMidOv = st.SNormal; }
            }

            // ---------------- hekuri gjatësor
            BottomPieces(dB, bNeed);
            TopPieces(dT, nTc);
            TopExtras(dT, nTc, dE, nTe);
            SideBars(dB, dT);
            // ---------------- stafat
            foreach (var s in spans) Stirrups(s, Math.Min(dB, dT));
            // zgjedhjet (redaktori live i tregon si vlerat aktuale, me çelësat e ndryshimeve me dorë)
            var ch = new Dictionary<string, string>
            {
                ["sipër"] = $"{nTc}Ø{dT}", ["shtesë Ø"] = $"Ø{dE}", ["poshtë Ø"] = $"Ø{dB}",
                ["stafat"] = $"Ø{(usedDst > 0 ? usedDst : dst)}/{Num.F(usedCrit / 10, "0.#")}/{Num.F(usedMid / 10, "0.#")}",
            };
            for (int k2 = 0; k2 < nTe.Length; k2++) ch[$"shtesë {k2}"] = nTe[k2].ToString(System.Globalization.CultureInfo.InvariantCulture);
            for (int i2 = 0; i2 < bNeed.Length; i2++) ch[$"poshtë {i2}"] = Math.Max(2, Bars(bNeed[i2], dB)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            p.Chosen[Kind + ":" + Key(ln)] = ch;
            int nx = nTe.Count(x => x > 0);
            log.Add($"Trau {ln.Where} {ln.Level}{(manual ? " (me dorë)" : "")}: sipër {nTc}Ø{dT}" + (nx > 0 ? $" + shtesa Ø{dE} te {nx} mbështetje" : "") +
                    $", poshtë Ø{dB} në copa çdo {r.BeamPieceSpans} hapësira, stafa Ø{dst}/{Num.F(r.BeamStirrupCrit / 10)}–{Num.F(r.BeamStirrupMid / 10)}.");
        }

        static int Bars(double need, int d) => need <= 1 ? 0 : (int)Math.Ceiling(need / Urim.Area(d) - 1e-9);

        // ======================================================== copat (çdo dy akse)

        /// <summary>
        /// Ndarja në copa: nyjet e mundshme (mbështetjet poshtë, mesi i hapësirave sipër); nga e majta merren
        /// <see cref="Urim.BeamPieceSpans"/> hapa kur copa del ≤ 12 m, përndryshe një; një hap mbi 12 m ndahet në mes.
        /// </summary>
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
        List<double> Slots(double b, double d, int n)
        {
            double w = b / 2 - c - dst - d / 2;
            if (n <= 1) return new() { 0 };
            return Enumerable.Range(0, n).Select(i => -w + 2 * w * i / (n - 1)).ToList();
        }

        /// <summary>
        /// Poshtë: copat çdo dy akse brenda çdo pjese me të njëjtën lartësi trau. Te ndryshimi i lartësisë (fundi i trarit në
        /// kuotë tjetër) shufrat e të dy anëve futen deri te faqja e largët e mbështetjes dhe kthehen lart (nuk mbivendosen në
        /// kuota të ndryshme; EC2: asnjë shufër e thyer nëpër qoshe të brendshme). Te mbështetjet në skaje copa kthehet lart
        /// brenda kolonës (Urimi), si sipër që kthehet poshtë.
        /// </summary>
        void BottomPieces(int d, double[] need)
        {
            var spans = ln.Spans;
            double lap = r.BeamLap(d, top: false);
            // pjesët me të njëjtin fund trau
            var segs = new List<List<BeamSpan>>();
            foreach (var s in spans)
                if (segs.Count > 0 && Math.Abs(segs[^1][^1].H - s.H) < 20) segs[^1].Add(s); else segs.Add(new() { s });
            int idx = 0;
            foreach (var seg in segs)
            {
                double a0 = seg[0] == spans[0] ? End0 : seg[0].Left!.Lo + c + dst;
                double b0 = seg[^1] == spans[^1] ? End1 : seg[^1].Right!.Hi - c - dst;
                var nodes = new List<double> { a0 };
                nodes.AddRange(ln.Supports.Where(x => x.Lo > a0 && x.Hi < b0 && x.S > a0 + 100 && x.S < b0 - 100).Select(x => x.S));
                nodes.Add(b0);
                double hs = seg[0].H, legs = Leg(hs, c, dst);
                var sp0 = Split(nodes, lap, legs);
                for (int i = 1; i < sp0.Count; i++) lapZones.Add((sp0[i].A, sp0[i - 1].B));
                foreach (var (a, b, e0, e1) in sp0)
                {
                    var cov = seg.Where(s => s.S1 > a + 1 && s.S0 < b - 1).ToList();
                    if (cov.Count == 0) cov = new() { ln.SpanAt((a + b) / 2) };
                    int n = Math.Max(2, cov.Max(s => Bars(need[s.I], d)));
                    double bw = cov.Min(s => s.B);
                    double zb = ln.Z - hs + c + dst + d / 2.0;
                    double sh = idx % 2 == 1 ? d : 0;   // copat fqinje mbivendosen krah njëra-tjetrës
                    Piece(BeamPart.BotCont, d, n, a, b, e0, e1, zb, bw, +1, legs, legs, sh, true);
                    idx++;
                }
            }
        }

        void TopPieces(int d, int n)
        {
            var spans = ln.Spans;
            var nodes = new List<double> { End0 };
            nodes.AddRange(spans.Where(s => !s.Cantilever).Select(s => s.Mid));
            nodes.Add(End1);
            double lap = r.BeamLap(d, top: true, h: ln.Hmax);
            var pcs = Split(nodes, lap, Leg(spans[0].H, c, dst));
            for (int i = 1; i < pcs.Count; i++) lapZones.Add((pcs[i].A, pcs[i - 1].B));
            int idx = 0;
            foreach (var (a, b, e0, e1) in pcs)
            {
                var cov = spans.Where(s => s.S1 > a + 1 && s.S0 < b - 1).ToList();
                double bw = cov.Min(s => s.B);
                double h0 = ln.SpanAt(a + 1).H, h1 = ln.SpanAt(b - 1).H;
                double zt = ln.Z - c - dst - d / 2.0;
                Piece(BeamPart.TopCont, d, n, a, b, e0, e1, zt, bw, -1, Leg(h0, c, dst), Leg(h1, c, dst), idx % 2 == 1 ? d : 0, true);
                idx++;
            }
        }

        /// <summary>
        /// Shtesat sipër: te mbështetja e brendshme drejt, 0.3·L nga aksi në secilën anë (≥ W/2 + lbd); te mbështetja
        /// fundore me kthim poshtë; nga ana e konsolit deri në fund me kthim. Shtesat që takohen bashkohen.
        /// </summary>
        void TopExtras(int dT, int nTc, int d, int[] nTe)
        {
            var sup = ln.Supports;
            var bars = new List<(double A, double B, bool H0, bool H1, int N, double Bw)>();
            for (int i = 0; i < sup.Count; i++)
            {
                if (nTe[i] <= 0) continue;
                var s = sup[i];
                var left = ln.Spans.FirstOrDefault(x => x.Right == s);
                var right = ln.Spans.FirstOrDefault(x => x.Left == s);
                double anc = s.W / 2 + r.Anchorage(d);
                double a, b; bool h0 = false, h1 = false;
                if (left is null) { a = End0; h0 = true; }
                else if (left.Cantilever) { a = End0; h0 = true; }
                else a = s.S - Num.Up(Math.Max(r.BeamExtraFactor * left.L, anc), 50);
                if (right is null) { b = End1; h1 = true; }
                else if (right.Cantilever) { b = End1; h1 = true; }
                else b = s.S + Num.Up(Math.Max(r.BeamExtraFactor * right.L, anc), 50);
                double bw = Math.Min(left?.B ?? double.MaxValue, right?.B ?? double.MaxValue);
                bars.Add((Math.Max(a, End0), Math.Min(b, End1), h0, h1, nTe[i], bw));
            }
            // bashkimi i shtesave që takohen (hapësirë e shkurtër)
            var merged = new List<(double A, double B, bool H0, bool H1, int N, double Bw)>();
            foreach (var x in bars.OrderBy(x => x.A))
            {
                if (merged.Count > 0 && x.A <= merged[^1].B + 300)
                {
                    var m = merged[^1];
                    merged[^1] = (m.A, Math.Max(m.B, x.B), m.H0, x.H1 || (m.H1 && m.B >= x.B), Math.Max(m.N, x.N), Math.Min(m.Bw, x.Bw));
                }
                else merged.Add(x);
            }
            foreach (var x in merged)
            {
                // vendet: fillimisht në boshllëqet e shtresës së parë, pastaj shtresa e dytë
                var cont = Slots(x.Bw, dT, nTc);
                int perGap = Math.Max(0, (int)Math.Floor((cont.Count > 1 ? cont[1] - cont[0] : 0) / (d + Math.Max(d, 25)) + 1e-9) - 1);
                var gaps = Enumerable.Range(0, Math.Max(0, cont.Count - 1)).OrderBy(g => Math.Abs(g - (cont.Count - 2) / 2.0)).ToList();
                var vs1 = new List<double>();
                int left = x.N;
                foreach (var g in gaps)
                {
                    int m = Math.Min(perGap, left);
                    if (m <= 0) break;
                    for (int j = 1; j <= m; j++) vs1.Add(cont[g] + (cont[g + 1] - cont[g]) * j / (m + 1));
                    left -= m;
                }
                double z1 = ln.Z - c - dst - dT / 2.0, z2 = z1 - dT / 2.0 - Math.Max(25, d) - d / 2.0;
                double h0 = ln.SpanAt(x.A + 1).H, h1 = ln.SpanAt(x.B - 1).H;
                // shtesa mbi 12 m (konsol i gjatë): copa me mbivendosje l0 (ngjitje e dobët)
                var segs = Split(new List<double> { x.A, x.B }, r.BeamLap(d, true, Math.Max(h0, h1)), Math.Max(x.H0 ? Leg(h0, c, dst) : 0, x.H1 ? Leg(h1, c, dst) : 0));
                for (int i = 1; i < segs.Count; i++) lapZones.Add((segs[i].A, segs[i - 1].B));
                foreach (var (sa, sb, st0, st1) in segs)
                {
                    bool k0 = x.H0 && st0, k1 = x.H1 && st1;
                    foreach (var v in vs1.OrderBy(v => v))
                        Bar(BeamPart.TopExtra, d, sa, sb, k0, k1, z1, v, -1, Leg(h0, c, dst), Leg(h1, c, dst));
                    if (left > 0)
                    {
                        var vs2 = Slots(x.Bw, d, Math.Max(2, left));
                        if (left == 1) vs2 = new() { vs2[0] };
                        foreach (var v in vs2.Take(left))
                            Bar(BeamPart.TopExtra, d, sa, sb, k0, k1, z2, v, -1, Leg(h0, c, dst) - 50, Leg(h1, c, dst) - 50);
                    }
                }
            }
        }

        /// <summary>h ≥ 60 cm: Ø12/30 në secilën faqe, në copa si hekuri vazhdues sipër, drejt deri te faqja e jashtme e mbështetjes fundore.</summary>
        void SideBars(int dB, int dT)
        {
            var deep = ln.Spans.Where(s => s.H >= r.BeamSkinMinH - 1).ToList();
            if (deep.Count == 0) return;
            int d = r.BeamSkinDia;
            // grupet e hapësirave të njëpasnjëshme të thella
            var runs = new List<List<BeamSpan>>();
            foreach (var s in deep)
                if (runs.Count > 0 && runs[^1][^1].I == s.I - 1) runs[^1].Add(s); else runs.Add(new() { s });
            foreach (var run in runs)
            {
                // deri te skaji i linjës vetëm kur pjesa e thellë arrin skajin; përndryshe ankorim lbd përtej faqes së mbështetjes
                double a = run[0].I == 0 ? End0 : run[0].Face0 - r.Anchorage(d);
                double b = run[^1].I == ln.Spans.Count - 1 ? End1 : run[^1].Face1 + r.Anchorage(d);
                double h = run.Min(s => s.H), bw = run.Min(s => s.B);
                double zt = ln.Z - c - dst - dT - 25, zb = ln.Z - h + c + dst + dB + 25;
                int n = Math.Max(1, (int)Math.Ceiling((zt - zb) / r.BeamSkinSpacing - 1e-9) - 1);
                var nodes = new List<double> { a };
                nodes.AddRange(run.Where(s => !s.Cantilever).Select(s => s.Mid).Where(m => m > a + 500 && m < b - 500));
                nodes.Add(b);
                // EC2 8.4.2(2): ngjitje e dobët për shufrat më afër se 30 cm nga faqja e sipërme
                bool poor = Enumerable.Range(1, n).Any(j => zt - (zt - zb) * j / (n + 1) > ln.Z - 300);
                double lap = r.BeamLap(d, top: poor, h);
                var sp = Split(nodes, lap, 0);
                for (int i = 1; i < sp.Count; i++) lapZones.Add((sp[i].A, sp[i - 1].B));
                foreach (var (pa, pb, _, _) in sp)
                    for (int j = 1; j <= n; j++)
                    {
                        double z = zt - (zt - zb) * j / (n + 1);
                        double w = bw / 2 - c - dst - d / 2.0;
                        Bar(BeamPart.Side, d, pa, pb, false, false, z, -w, 0, 0, 0, setCount: 2, dist: 2 * w);
                    }
            }
        }

        /// <summary>Copë me n shufra të barabarta në gjerësinë bw; kthimet: dir = +1 lart (poshtë), −1 poshtë (sipër).</summary>
        void Piece(string part, int d, int n, double a, double b, bool hook0, bool hook1, double z, double bw, int dir,
                   double leg0, double leg1, double shift, bool uniform)
        {
            var vs = Slots(bw, d, n);
            double w = vs[^1];
            // copat fqinje: zhvendosen nga brenda me Ø (mbivendosja kontakt krah për krah)
            double v0 = -w + shift, dist = n > 1 ? 2 * (w - shift) : 0;
            Bar(part, d, a, b, hook0, hook1, z, v0, dir, leg0, leg1, setCount: n, dist: dist);
        }

        void Bar(string part, int d, double a, double b, bool hook0, bool hook1, double z, double v, int dir,
                 double leg0, double leg1, int setCount = 1, double dist = 0)
        {
            // gjatësia në shumëfish të 5 cm: skaji me mbivendosje zgjatet, skaji me kthim afrohet brenda
            double l = b - a + (hook0 ? leg0 : 0) + (hook1 ? leg1 : 0);
            double target = hook0 && hook1 ? Num.Down(l, 50) : Num.Up(l, 50);
            double extra = target - l;
            if (hook0 && hook1) { a -= extra / 2; b += extra / 2; }
            else if (hook0) b += extra;
            else a -= extra;
            if (a < End0 - 1) { b += End0 - a; a = End0; }
            if (b > End1 + 1) { a -= b - End1; b = End1; }
            var pts = new List<P3>();
            if (hook0 && dir != 0) pts.Add(ln.At(a, v, z + dir * leg0));
            pts.Add(ln.At(a, v, z));
            pts.Add(ln.At(b, v, z));
            if (hook1 && dir != 0) pts.Add(ln.At(b, v, z + dir * leg1));
            string shape = (hook0 && dir != 0) && (hook1 && dir != 0) ? "U" : (hook0 && dir != 0) || (hook1 && dir != 0) ? "L" : "drejt";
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
            bool dch = r.Class == Ductility.DCH;
            double hw = s.H, d = s.H - c - dst - 10;
            double lcr = dch ? 1.5 * hw : hw;
            double scrEc8 = dch ? Math.Min(Math.Min(hw / 4, 24 * dst), Math.Min(175, 6 * dbl)) : Math.Min(Math.Min(hw / 4, 24 * dst), Math.Min(225, 8 * dbl));
            double scr = Math.Min(Num.Down(scrEc8, 25), r.BeamStirrupCrit);
            double smid = Math.Min(Num.Down(0.75 * d, 25), r.BeamStirrupMid);
            if (sCritOv > 0) scr = sCritOv;
            if (sMidOv > 0) smid = sMidOv;
            var loops = Loops(s);
            int legs = loops.Count * 2;
            if (sCritOv <= 0 && s.Req is { Known: true, Shear: > 0 } q)
            {
                double sv = legs * Urim.Area(dst) * 1000 / q.Shear;
                if (sv < scr) scr = Math.Max(50, Num.Down(sv, 25));
                if (sv < smid) smid = Math.Max(scr, Num.Down(sv, 25));
                if (sv < 75 && dst < 10) { dst = 10; loops = Loops(s); Stirrups(s, dbl); dst = r.StirrupDia; return; }
            }
            usedCrit = usedCrit == 0 ? scr : Math.Min(usedCrit, scr); usedMid = Math.Max(usedMid, smid); usedDst = Math.Max(usedDst, dst);
            double f0 = s.Face0, f1 = s.Face1, ln0 = f1 - f0;
            if (ln0 < 200) return;
            double first = r.FirstStirrup;
            bool dense0 = s.Left is not null, dense1 = s.Right is not null;
            double lc = Num.Up(Math.Max(lcr, r.BeamDenseFraction * ln0), 50);
            // konsoli: e dendur vetëm te rrënja; skaji i lirë mesi
            var xs = new List<(double X, string Z, double S)>();
            double l0 = dense0 ? lc : 0, l1 = dense1 ? lc : 0;
            if (l0 + l1 >= ln0 - 2 * smid)
            {
                // gjithë hapësira e dendur
                double g = ln0 - 2 * first; int nn = Math.Max(1, (int)Math.Ceiling(g / scr - 1e-9));
                for (int i = 0; i <= nn; i++) xs.Add((f0 + first + g * i / nn, "L", scr));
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
            // EC8 5.6.3(4): përgjatë mbivendosjes hapi ≤ min(h/4; 100), h = përmasa më e vogël e prerjes
            if (r.BeamLapStirrups)
            {
                double slap = Math.Max(50, Num.Down(Math.Min(Math.Min(s.B, s.H) / 4, 100), 25));
                foreach (var (za, zb0) in lapZones.OrderBy(z => z.A))
                {
                    double a0 = Math.Max(za, f0 + first), b0 = Math.Min(zb0, f1 - first);
                    if (b0 - a0 < 50) continue;
                    // vetëm ku hapi i zonës është më i madh se kufiri
                    if (xs.Where(x => x.X > a0 - x.S && x.X < b0 + x.S).All(x => x.S <= slap)) continue;
                    xs.RemoveAll(x => x.X > a0 - 1 && x.X < b0 + 1);
                    int np = Math.Max(1, (int)Math.Ceiling((b0 - a0) / slap - 1e-9));
                    for (int i = 0; i <= np; i++) xs.Add((a0 + (b0 - a0) * i / np, "P", slap));
                }
                xs = xs.OrderBy(x => x.X).ToList();
                // asnjë boshllëk më i madh se hapi i zonës fqinje (pas heqjes së stafave te skajet e mbivendosjes)
                for (int i = 1; i < xs.Count; i++)
                    if (xs[i].X - xs[i - 1].X < 30) { xs.RemoveAt(xs[i].Z == "P" ? i - 1 : i); i--; }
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
                    double zt = ln.Z - c - dst / 2.0, zb = ln.Z - s.H + c + dst / 2.0;
                    double x0 = pts[0];
                    var loop = new List<P3> { ln.At(x0, va, zb), ln.At(x0, vb, zb), ln.At(x0, vb, zt), ln.At(x0, va, zt) };
                    loop.Add(loop[0]);
                    double per = 2 * (vb - va) + 2 * (zt - zb);
                    var set = new RebarSet
                    {
                        Id = $"{ln.Id}-ST{++k}", Dia = dst, Count = pts.Count, Shape = "stafe", Curve = loop,
                        Dist = pts.Count > 1 ? new P3(ln.U.X * (pts[^1] - x0), ln.U.Y * (pts[^1] - x0), 0) : new P3(0, 0, 0),
                        Spacing = pts.Count > 1 ? Math.Round((pts[^1] - x0) / (pts.Count - 1)) : 0,
                        Length = Num.Up(per + 2 * r.StirrupHook(dst), r.LengthStep), Origin = "auto", Partition = Tag + ln.Id,
                        Part = BeamPart.Stirrup, HooksAlternate = true,
                        Comment = $"z{s.I}:{zg[0].Z}:{nominal:0}",
                    };
                    Attach(set, (x0 + pts[^1]) / 2);
                }
            }
        }

        /// <summary>Stafat e prerjes (v0, v1): një e jashtme; b − 2c &gt; 30 cm → stafa të brendshme që ndajnë degët njëtrajtësisht.</summary>
        List<(double A, double B)> Loops(BeamSpan s)
        {
            double wo = s.B / 2 - c - dst / 2.0;
            int nl = 2 + 2 * (int)Math.Ceiling(Math.Max(0, s.B - 2 * c - r.BeamLegSpacing) / r.BeamLegSpacing - 1e-9);
            var res = new List<(double, double)> { (-wo, wo) };
            if (nl > 2)
            {
                var legs = Enumerable.Range(0, nl).Select(i => -wo + 2 * wo * i / (nl - 1)).ToList();
                for (int j = 1; j + 1 < nl; j += 2) res.Add((legs[j], legs[j + 1]));
            }
            return res;
        }
    }

    /// <summary>
    /// Stafat varëse (EC2 9.2.5) në trarin kryesor ku mbështetet trau sekondar: n stafa në secilën anë me hap 5 cm,
    /// e para 2.5 cm nga faqja e trarit sekondar (praktikë; forca e varjes nuk vjen nga MIDAS).
    /// </summary>
    static void Hangers(BeamLine ln, VkProject p, Urim r)
    {
        double c = p.Info.CoverBeam; int dst = r.StirrupDia, k = 0;
        foreach (var (s, bsec, _) in ln.Carried)
        {
            var sp = ln.SpanAt(s);
            double wo = sp.B / 2 - c - dst / 2.0, zt = ln.Z - c - dst / 2.0, zb = ln.Z - sp.H + c + dst / 2.0;
            foreach (int side in new[] { -1, 1 })
            {
                double x0 = s + side * (bsec / 2 + 25), x1 = x0 + side * 50 * (r.BeamHangersPerSide - 1);
                double xa = Math.Min(x0, x1);
                var loop = new List<P3> { ln.At(xa, -wo, zb), ln.At(xa, wo, zb), ln.At(xa, wo, zt), ln.At(xa, -wo, zt) };
                loop.Add(loop[0]);
                double per = 4 * wo + 2 * (zt - zb);
                var set = new RebarSet
                {
                    Id = $"{ln.Id}-VA{++k}", Dia = dst, Count = r.BeamHangersPerSide, Shape = "stafe", Curve = loop,
                    Dist = new P3(ln.U.X * Math.Abs(x1 - x0), ln.U.Y * Math.Abs(x1 - x0), 0), Spacing = r.BeamHangersPerSide > 1 ? 50 : 0,
                    Length = Num.Up(per + 2 * r.StirrupHook(dst), r.LengthStep), Origin = "auto", Partition = Tag + ln.Id,
                    Part = BeamPart.Hanger, HooksAlternate = true, Comment = "varëse",
                };
                var el = ln.Elements.OrderBy(e => Math.Abs((ln.SOf(e.P1) + ln.SOf(e.P2)) / 2 - s)).First();
                el.Rebar.Add(set);
            }
        }
    }
}
