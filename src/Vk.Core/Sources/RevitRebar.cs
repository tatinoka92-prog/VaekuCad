using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Sources;

/// <summary>
/// Hekuri i modeluar në Revit vjen vetëm si gjeometri: vija qendrore me grepat, Ø, numri dhe shpërndarja. Këtu merr kuptimin që
/// duan kontrolli dhe fletët: stafat bëhen unaza të mbyllura (grepat dhe harqet e përkuljes hiqen), dy bashkësitë e një stafe me
/// grepat e alternuar bashkohen, fitilat e radierit kalojnë te kolona ose muri që nis mbi ta, dhe shufrat e trarëve e të mureve
/// marrin pjesën e tyre (sipër/poshtë, skaj/trup, horizontale …) sipas vendit që zënë në element.
/// </summary>
public static class RevitRebar
{
    static bool Raw(RebarSet x) => x.Origin.Length == 0;

    /// <summary>
    /// Rregulli RG-11: hekuri i modeluar në Revit mbahet (dhe vetëm kontrollohet), ose lihet mënjanë dhe armimin e bën programi nga e para.
    /// </summary>
    public static void Use(VkProject p, bool keep, List<string>? log = null)
    {
        int n = 0, m = 0;
        foreach (var e in p.Elements)
            if (keep) { if (e.Aside is not { } a) continue; e.Rebar.RemoveAll(x => !Raw(x)); e.Rebar.AddRange(a); e.Aside = null; }
            else if (e.Rebar.Any(Raw)) { (e.Aside ??= new()).AddRange(e.Rebar.Where(Raw)); n += e.Rebar.RemoveAll(Raw); m++; }
        if (n > 0) log?.Add($"Revit: hekuri i modeluar ({n} bashkësi shufrash në {m} elemente) nuk merret parasysh, armimin e bën programi (rregulli RG-11).");
    }

    public static void Normalize(VkProject p, List<string> log)
    {
        if (!p.Elements.Any(e => e.Rebar.Any(Raw))) return;
        var r = Urim.Default.For(p.Info);
        foreach (var e in p.Elements)
        {
            foreach (var x in e.Rebar.Where(Raw)) { if (x.Role == BarRole.Stirrup) Loop(x); else Name(x); Upward(x); }
            if (e.Cat is Cat.Column or Cat.Wall or Cat.Beam) MergeAlternate(e);
        }
        foreach (var s in Columns.Stacks(p, r))
            foreach (var st in s.Storeys.Where(t => t.Capital is not null))
                foreach (var x in st.Col.Rebar.Where(x => Raw(x) && x.Partition is not (ColumnDetailer.CapitalPartition or ColumnDetailer.CorbelPartition) && x.Curve.Max(q => q.Z) > st.Z1 - st.JointDepth - 50))
                    // shufrat që dalin nga prerja e kolonës te koka: armimi i kapitelit
                    if (x.Curve.Any(q => { var l = s.Local(q); var v = new P2(l.X, l.Y); return !Geo.Inside(st.Sec.Outline, v) && Geo.DistToPoly(st.Sec.Outline, v) > 20; })) x.Partition = ColumnDetailer.CapitalPartition;
        foreach (var s in Columns.Stacks(p, r))
            foreach (var st in s.Storeys)
                foreach (var c in st.Col.Corbels) Corbel(s, st, c);
        int n = Starters(p, r);
        if (n > 0) log.Add($"Revit: {n} bashkësi fitilash të modeluara te themeli u lidhën me kolonat dhe muret mbi të.");
        foreach (var ln in Beams.Lines(p).Where(l => l.Rebar.Any(x => Raw(x) && x.Part.Length == 0))) Beam(ln);
        var walls = Walls.Build(p, r, pools: true).Stacks;
        // muri që ndahet në disa pjesë te bashkimet: çdo shufër i takon pjesës ku bie
        var shared = walls.SelectMany(s => s.Storeys.SelectMany(t => t.Els).Distinct()).GroupBy(e => e).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        foreach (var s in walls) Wall(s, shared);
    }

    // =============================================================== stafat

    /// <summary>
    /// Stafa nga vija qendrore e Revit-it: harqet e përkuljes (disa korda të shkurtra me kthesë në të njëjtin drejtim) kthehen në
    /// qoshe, bishtat e grepave hiqen dhe unaza mbyllet. Stafat rrethore dhe të hapura me më shumë se dy krahë nuk preken.
    /// </summary>
    public static void Loop(RebarSet x)
    {
        var c = new List<P3>();
        foreach (var q in x.Curve) if (c.Count == 0 || (q - c[^1]).Len > 0.5) c.Add(q);
        if (c.Count == 2 && x.Shape == "stafe") { x.Shape = "C"; return; }     // lidhëse pa grepa në vijën qendrore
        if (c.Count < 4) return;
        double tot = c.Zip(c.Skip(1)).Sum(g => (g.Second - g.First).Len), sml = Math.Max(3.2 * x.Dia, 20);
        // rrethi ose spiralja: pothuajse gjithë gjatësia në korda të shkurtra e të barabarta
        var seg = c.Zip(c.Skip(1)).Select(g => (g.Second - g.First).Len).ToList();
        if (seg.Count >= 12 && seg.Max() <= 1.6 * seg.OrderBy(v => v).ElementAt(seg.Count / 2)) return;
        if (seg.Where(v => v < sml).Sum() > 0.5 * tot) return;
        // harqet → qoshe: pika ku priten krahët e gjatë para dhe pas harkut
        var k = new List<P3> { c[0] };
        for (int i = 1; i < c.Count - 1;)
        {
            int j = i; while (j < c.Count - 1 && (c[j + 1] - c[j]).Len < sml) j++;
            if (j > i && j < c.Count - 1 && Meet(k[^1], c[i], c[j], c[j + 1]) is { } m) { k.Add(m); i = j + 1; }
            else { k.Add(c[i]); i++; }
        }
        k.Add(c[^1]);
        // bishtat e grepave: skaji i parë dhe i fundit, kur qoshja pas tyre është e njëjta
        // (me harqe grepi del pak anash qoshes: qoshja është ku priten dy krahët e unazës)
        if (k.Count >= 6 && (k[1] - k[^2]).Len <= 8 * x.Dia && Math.Max((k[1] - k[0]).Len, (k[^1] - k[^2]).Len) <= 25 * x.Dia
            && ((k[0] - k[^1]).Len >= 1 || Bent(k[^2] - k[^3], k[1] - k[0], k[2] - k[1])))
        {
            var m = (k[1] - k[^2]).Len < 1 ? k[1] : Cross(k[^3], k[^2], k[1], k[2]) ?? k[1];
            k = k.Skip(1).Take(k.Count - 2).ToList(); k[0] = m; k[^1] = m;
        }
        else if ((k[0] - k[^1]).Len >= 1 && k.Count == 4 && Math.Max((k[1] - k[0]).Len, (k[3] - k[2]).Len) < (k[2] - k[1]).Len)
        {
            // lidhëse me një krah dhe grep në të dy skajet: stafë e hapur C
            double l = x.BarLength; x.Curve = new() { k[1], k[2] }; x.Shape = "C"; x.Length = l; return;
        }
        if (k.Count < 4) return;
        if ((k[0] - k[^1]).Len <= 3 * x.Dia + 5) k[^1] = k[0]; else if (k.Count < 5) return;
        double len = x.BarLength; x.Curve = k; x.Length = len;
    }

    /// <summary>Emri i formës për tabelën (kodi BS 8666): e drejtë, L, U (dy këmbë në të njëjtën anë) ose me kthesa.</summary>
    static void Name(RebarSet x)
    {
        if (x.Shape is not ("tjeter" or "")) return;
        var c = new List<P3>(); foreach (var q in x.Curve) if (c.Count == 0 || (q - c[^1]).Len > 0.5) c.Add(q);
        double Cos(P3 a, P3 b) => a.Dot(b) / Math.Max(1e-9, a.Len * b.Len);
        x.Shape = c.Count == 2 ? "drejt" : c.Count == 3 && Math.Abs(Cos(c[1] - c[0], c[2] - c[1])) < 0.2 ? "L"
                : c.Count == 4 && Math.Abs(Cos(c[1] - c[0], c[2] - c[1])) < 0.2 && Cos(c[1] - c[0], c[3] - c[2]) < -0.9 ? "U" : c.Count > 2 ? "kthese" : x.Shape;
    }

    /// <summary>Dy vija që takohen te grepat (majat e grepave në të njëjtën pikë): kthesa te qoshja është më e madhe se ajo e unazës.</summary>
    static bool Bent(P3 leg, P3 hook, P3 next)
    {
        double Cos(P3 a, P3 b) => a.Dot(b) / Math.Max(1e-9, a.Len * b.Len);
        return Cos(hook, next) < -0.3 && Cos(leg, next) < 0.8;
    }

    static P3? Cross(P3 a0, P3 a1, P3 b0, P3 b1)
    {
        var u = a1 - a0; var v = b1 - b0; if (u.Len < 1 || v.Len < 1) return null; u *= 1 / u.Len; v *= 1 / v.Len;
        double d = u.Dot(v); if (Math.Abs(d) > 0.985) return null; var w = b0 - a1; return a1 + u * ((w.Dot(u) - w.Dot(v) * d) / (1 - d * d));
    }

    static P3? Meet(P3 a0, P3 a1, P3 b0, P3 b1)
    {
        var u = a1 - a0; var v = b1 - b0; double lu = u.Len, lv = v.Len; if (lu < 1 || lv < 1) return null; u *= 1 / lu; v *= 1 / lv;
        double d = u.Dot(v); if (d > 0.985 || d < -0.94) return null;      // kthesë nën 10° ose mbi 160°
        var w = b0 - a1; double den = 1 - d * d, s = (w.Dot(u) - w.Dot(v) * d) / den, t = (w.Dot(u) * d - w.Dot(v)) / den;
        var q = a1 + u * s; var z = b0 + v * t; return (q - z).Len > 5 || s < -1 || t > 1 ? null : q;
    }

    /// <summary>Shpërndarja gjithmonë nga poshtë lart (Revit e jep edhe nga lart poshtë).</summary>
    static void Upward(RebarSet x)
    {
        if (x.Dist.Z > -1 || Math.Abs(x.Dist.Z) < 0.9 * x.Dist.Len) return;
        x.Curve = x.Curve.Select(q => q + x.Dist).ToList(); x.Dist *= -1;
    }

    /// <summary>
    /// Dy bashkësi të së njëjtës stafe me hap 2s, të zhvendosura me s (grepat në qoshe të ndryshme): një bashkësi me hap s dhe
    /// grepa të alternuar. Pa këtë kontrolli do të lexonte hapin dyfish.
    /// </summary>
    static void MergeAlternate(Element e)
    {
        var st = e.Rebar.Where(x => Raw(x) && x.Role == BarRole.Stirrup && x.Count >= 2 && x.Spacing > 0).ToList();
        for (int i = 0; i < st.Count; i++)
            for (int j = 0; j < st.Count; j++)
            {
                var a = st[i]; var b = st[j]; if (i == j || a.Dia != b.Dia || Math.Abs(a.Spacing - b.Spacing) > 2 || a.Count < b.Count || a.Count - b.Count > 1) continue;
                if (!e.Rebar.Contains(a) || !e.Rebar.Contains(b)) continue;
                var u = a.Dist * (1 / Math.Max(1, a.Dist.Len)); var off = Mid(b) - Mid(a); double sh = off.Dot(u);
                if ((off - u * sh).Len > 3 || Math.Abs(sh - a.Spacing / 2) > 0.1 * a.Spacing || Math.Abs(b.Dist.Dot(u) - b.Dist.Len) > 1) continue;
                if (!a.Curve.All(q => b.Curve.Any(z => (z - off - q).Len < 3)) || !b.Curve.All(q => a.Curve.Any(z => (z + off - q).Len < 3))) continue;
                int n = a.Count + b.Count; double s = a.Spacing / 2;
                a.Count = n; a.Spacing = s; a.Dist = u * (s * (n - 1)); a.HooksAlternate = true; e.Rebar.Remove(b);
            }
    }

    static P3 Mid(RebarSet x)
    {
        double a = x.Curve.Min(q => q.X), b = x.Curve.Max(q => q.X), c = x.Curve.Min(q => q.Y), d = x.Curve.Max(q => q.Y), e = x.Curve.Min(q => q.Z), f = x.Curve.Max(q => q.Z);
        return new P3((a + b) / 2, (c + d) / 2, (e + f) / 2);
    }

    /// <summary>Hekuri që hyn te konsola (del nga faqja e kolonës brenda lartësisë së saj): laqet, shufrat e lidhjes dhe lidhëset.</summary>
    static void Corbel(ColumnStack s, Storey st, Corbel c)
    {
        var fr = CorbelDesign.FrameOf(st.Sec, c);
        foreach (var x in st.Col.Rebar.Where(x => Raw(x) && x.Partition is not (ColumnDetailer.CapitalPartition or ColumnDetailer.CorbelPartition)))
        {
            var l = x.Curve.Select(q => s.Local(q)).ToList(); double U(P3 q) => new P2(q.X, q.Y).Dot(fr.N);
            var arm = l.Where(q => U(q) > fr.Face + 30).ToList();
            if (arm.Count == 0 || arm.Any(q => q.Z > c.Top + 10 || q.Z < c.Top - c.Depth - 10)) continue;
            x.Partition = ColumnDetailer.CorbelPartition; x.Comment = $"{x.Comment} {ColumnDetailer.CorbelTag(st, c)}".Trim();
            // laku në plan: dy krahë te faqja e largët, mbyllja te skaji i konsolës
            if (x.Role != BarRole.Stirrup && l.Count >= 4 && l.Zip(l.Skip(1)).Count(g => Math.Abs(U(g.Second) - U(g.First)) > 0.5 * c.Length && Math.Abs(g.Second.Z - g.First.Z) < 20) == 2) x.Shape = "lak";
        }
    }

    // =============================================================== fitilat

    /// <summary>Fitilat e modeluar te radieri, themeli ose soleta poshtë: kalojnë te kolona ose muri që nis mbi ta.</summary>
    static int Starters(VkProject p, Urim r)
    {
        int n = 0; var hosts = p.Elements.Where(e => e.Cat is Cat.Foundation or Cat.Slab && e.Rebar.Any(Raw)).ToList(); if (hosts.Count == 0) return 0;
        var cols = Columns.Stacks(p, r).Where(s => !s.OnTransferBeam).ToList(); var walls = Walls.Build(p, r, pools: true).Stacks.Where(s => s.Storeys.Count > 0).ToList();
        foreach (var h in hosts)
            foreach (var x in h.Rebar.Where(Raw).ToList())
            {
                // pjesa vertikale që del mbi themel
                int i = Enumerable.Range(1, x.Curve.Count - 1).FirstOrDefault(k => Math.Abs(x.Curve[k].Z - x.Curve[k - 1].Z) > 300 && (x.Curve[k].XY - x.Curve[k - 1].XY).Len < 0.2 * Math.Abs(x.Curve[k].Z - x.Curve[k - 1].Z));
                if (i < 1) continue;
                double z0 = Math.Min(x.Curve[i].Z, x.Curve[i - 1].Z), z1 = Math.Max(x.Curve[i].Z, x.Curve[i - 1].Z); var at = x.Curve[i].Z > x.Curve[i - 1].Z ? x.Curve[i].XY : x.Curve[i - 1].XY;
                bool On(double top) => z0 < top - 50 && z1 > top + 200;
                var pts = Enumerable.Range(0, Math.Max(1, x.Count)).Select(k => at + x.Offset(k).XY).ToList();
                var cs = cols.FirstOrDefault(s => On(s.FoundTop) && pts.All(q => { var l = s.Local(new P3(q.X, q.Y, z1)); return Geo.Inside(s.Storeys[0].Sec.Outline, new P2(l.X, l.Y)); }));
                if (cs is not null) { x.Comment = (x.Comment + " ankera").Trim(); h.Rebar.Remove(x); cs.Storeys[0].Col.Rebar.Add(x); n++; continue; }
                var ws = walls.FirstOrDefault(s => On(s.Base.Z0) && pts.All(q => { var l = s.Local(q); return l.X > s.U0 - 5 && l.X < s.U1 + 5 && Math.Abs(l.Y - s.Base.Off) < s.Base.T / 2 + 5; }));
                if (ws is not null) { h.Rebar.Remove(x); x.Part = WallPart.Starter; ws.Base.El.Rebar.Add(x); n++; }
            }
        return n;
    }

    // =============================================================== trarët

    /// <summary>
    /// Pjesa e shufrës në tra: stafat; gjatësoret sipas kuotës (e treta e sipërme / e poshtme, përndryshe anësore) dhe sipas shtrirjes
    /// (vazhduese kur kalon mesin e hapësirës sipër, ose një mbështetje a një të tretën e hapësirës poshtë; përndryshe shtesë).
    /// </summary>
    static void Beam(BeamLine ln)
    {
        if (ln.Spans.Count == 0) return;
        if (Beams.Flips(ln))
        {
            // trau i themelit lexohet si tra i kthyer përmbys (shtesat janë poshtë te kolonat)
            var up = Beams.UpsideDown(ln);
            Beam(up);
            for (int i = 0; i < ln.Elements.Count; i++)
                for (int j = 0; j < ln.Elements[i].Rebar.Count; j++)
                {
                    var (x, u) = (ln.Elements[i].Rebar[j], up.Elements[i].Rebar[j]);
                    x.Part = Beams.FlipPart(u.Part); x.Comment = u.Comment;
                }
            return;
        }
        var lng = new List<(RebarSet X, double A, double B, double Depth, double H, bool Top)>();
        foreach (var x in ln.Rebar.Where(x => Raw(x) && x.Part.Length == 0).ToList())
        {
            if (x.Role == BarRole.Stirrup || x.Shape is "stafe" or "C")
            {
                // stafat varëse: disa stafa ngjitur pranë traut sekondar
                double mid = ln.SOf(Mid(x) + x.Dist * 0.5);
                x.Part = x.Count is >= 2 and <= 8 && x.Dist.Len / (x.Count - 1) <= 65 && ln.Carried.Any(k => Math.Abs(k.S - mid) < k.B / 2 + 500) ? BeamPart.Hanger : BeamPart.Stirrup;
                // zona e stafave për krehrin, prerjet dhe etiketat: hapësira dhe hapi
                x.Comment = x.Part == BeamPart.Hanger ? "varëse" : $"z{ln.SpanAt(mid).I}:R:{Num.Round(x.Spacing > 0 ? x.Spacing : x.Count > 1 ? x.Dist.Len / (x.Count - 1) : 0, 5):0}";
                continue;
            }
            double a = x.Curve.Min(ln.SOf), b = x.Curve.Max(ln.SOf); if (b - a < 100) continue;
            // thellësia lexohet në hapësirën ku shufra ka pjesën më të madhe; kur fqinji është në kuotë tjetër, shufra i takon hapësirës
            // ku është pranë faqes së sipërme ose të poshtme (te tjetra vetëm ankorohet, në mes të lartësisë)
            var segs = x.Curve.Zip(x.Curve.Skip(1)).Select(g => (g.First, g.Second, A: ln.SOf(g.First), B: ln.SOf(g.Second))).Where(g => Math.Abs(g.B - g.A) > 1).ToList(); if (segs.Count == 0) continue;
            double Over(BeamSpan h) => Math.Min(b, h.S1) - Math.Max(a, h.S0);
            double Depth(BeamSpan h)
            {
                double sm = Math.Clamp((Math.Max(a, h.S0) + Math.Min(b, h.S1)) / 2, a, b);
                var g = segs.OrderBy(g => sm >= Math.Min(g.A, g.B) - 1 && sm <= Math.Max(g.A, g.B) + 1 ? 0 : 1).ThenByDescending(g => Math.Abs(g.B - g.A)).First();
                return -ln.ZRel(g.First + (g.Second - g.First) * Math.Clamp((sm - g.A) / (g.B - g.A), 0, 1));
            }
            double most = ln.Spans.Max(Over);
            var (sp, dp) = ln.Spans.Where(h => Over(h) >= 0.35 * most).Select(h => (H: h, D: Depth(h))).OrderBy(z => Math.Round(Math.Abs(Math.Min(z.D, z.H.H - z.D)) / 40)).ThenByDescending(z => Over(z.H)).First();
            if (dp > 0.36 * sp.H && dp < 0.64 * sp.H || sp.H >= 500 && dp > 0.25 * sp.H && dp < 0.75 * sp.H) { x.Part = BeamPart.Side; continue; }
            lng.Add((x, a, b, dp, sp.H, dp < sp.H / 2));
        }
        // stafa e vetme (mbyll një zonë) merr hapin e zonës më të afërt të së njëjtës hapësirë
        double Sm(RebarSet x) => ln.SOf(Mid(x) + x.Dist * 0.5);
        var zoned = ln.Rebar.Where(x => Raw(x) && x.Part == BeamPart.Stirrup && x.Comment.StartsWith('z')).ToList();
        foreach (var x in zoned.Where(x => x.Comment.EndsWith(":0")).ToList())
        {
            string sp = x.Comment[..^1]; double at = Sm(x);
            if (zoned.Where(o => o.Comment.StartsWith(sp) && !o.Comment.EndsWith(":0")).OrderBy(o => Math.Max(0, Math.Abs(Sm(o) - at) - ln.Run(o) / 2)).FirstOrDefault() is { } near) x.Comment = near.Comment;
        }
        foreach (var top in new[] { true, false })
        {
            var g = lng.Where(q => q.Top == top).ToList(); if (g.Count == 0) continue;
            foreach (var q in g)
            {
                var over = ln.Spans.Where(s => q.B > s.S0 && q.A < s.S1).ToList();
                // sipër: kalon mesin e hapësirës, ose arrin pranë tij dhe mbivendoset aty me copën që e kalon (shtesat mbarojnë te 0.3·L)
                bool Mid(BeamSpan s, double a, double b) => a < (s.S0 + s.S1) / 2 - 1 && b > (s.S0 + s.S1) / 2 + 1;
                bool cont = top ? over.Any(s => Mid(s, q.A, q.B) || Mid(s, q.A - 0.1 * s.L, q.B + 0.1 * s.L) && g.Any(z => z.X != q.X && Mid(s, z.A, z.B) && Math.Min(z.B, q.B) - Math.Max(z.A, q.A) > 15 * q.X.Dia))
                                : over.Any(s => q.A <= s.S0 + 0.12 * s.L || q.B >= s.S1 - 0.12 * s.L);
                q.X.Part = top ? cont ? BeamPart.TopCont : BeamPart.TopExtra : cont ? BeamPart.BotCont : BeamPart.BotExtra;
            }
            // montimi: shufra vazhduese e hollë ndërmjet kryesoreve më të trasha, te këndet e stafave të brendshme
            double Out(RebarSet x) => Enumerable.Range(0, Math.Max(1, x.Count)).Max(i => Math.Abs(ln.VOf(x.Curve[0] + x.Offset(i))));
            foreach (var q in g.Where(q => q.X.Part is BeamPart.TopCont or BeamPart.BotCont && q.X.Dia <= 16).ToList())
                if (g.Any(z => z.X.Part is BeamPart.TopCont or BeamPart.BotCont && z.X.Dia >= q.X.Dia + 4 && Math.Abs(z.Depth - q.Depth) < 20 && Math.Min(z.B, q.B) - Math.Max(z.A, q.A) > 0.5 * (q.B - q.A) && Out(z.X) > Out(q.X) + 20))
                    q.X.Part = top ? BeamPart.TopFit : BeamPart.BotFit;
            // dy bashkësi "vazhduese" në të njëjtin vend (jo thjesht mbivendosje copash, as bashkësi të së njëjtës copë): më e gjata është
            // vazhduesja, tjetra shtesë
            string pc = top ? BeamPart.TopCont : BeamPart.BotCont; var kept = new List<(RebarSet X, double A, double B, double Depth, double H, bool Top)>();
            foreach (var q in g.Where(q => q.X.Part == pc).OrderByDescending(q => Math.Round((q.B - q.A) / 500)).ThenByDescending(q => q.X.Count).ThenBy(q => q.A).ToList())
                if (kept.Any(z => !(Math.Abs(z.A - q.A) < 8 && Math.Abs(z.B - q.B) < 8 && z.X.Dia == q.X.Dia) && Math.Abs(z.Depth - q.Depth) < q.X.Dia + 20 && Math.Min(z.B, q.B) - Math.Max(z.A, q.A) > 0.5 * (q.B - q.A))) q.X.Part = top ? BeamPart.TopExtra : BeamPart.BotExtra;
                else kept.Add(q);
            // shtresa e dytë: më thellë se shtresa e parë e të njëjtit vend me ≥ Ø + 20 mm
            foreach (var q in g.Where(q => q.X.Part == (top ? BeamPart.TopCont : BeamPart.BotCont)).ToList())
            {
                double D((RebarSet X, double A, double B, double Depth, double H, bool Top) z) => top ? z.Depth : z.H - z.Depth;
                var first = g.Where(z => Math.Min(z.B, q.B) - Math.Max(z.A, q.A) > 0.5 * (q.B - q.A)).Min(D);
                if (D(q) - first >= q.X.Dia + 20) q.X.Part = top ? BeamPart.TopLayer2 : BeamPart.BotLayer2;
            }
        }
    }

    // =============================================================== muret

    /// <summary>
    /// Pjesa e shufrës në mur sipas formës dhe vendit: unazat (skaji, trupi, arkitra), vertikalet brenda unazave të skajit ose jashtë
    /// tyre, horizontalet, kapëset, lidhëset dhe shufrat rreth hapjeve.
    /// </summary>
    static void Wall(WallStack s, HashSet<Element> shared)
    {
        bool Mine(Element e, RebarSet x) { if (!shared.Contains(e)) return true; double u = s.Local((Mid(x) + x.Dist * 0.5).XY).X; return u >= s.U0 - 1 && u < s.U1; }
        var own = s.Storeys.SelectMany(st => st.Els).Distinct().SelectMany(e => e.Rebar.Where(x => Raw(x) && Mine(e, x))).Distinct().ToList();
        var all = own.Where(x => x.Part.Length == 0 && x.Curve.Count >= 2).ToList(); if (own.Count == 0) return;
        // si hekuri i rregullave: shufrat mbajnë emrin e murit, që kontrolli i trupit t'i mbledhë nga të gjitha pjesët dhe katet
        foreach (var x in own) x.Partition = WallDetailer.Tag + s.Id;
        WallStorey At(double z) => s.Storeys.FirstOrDefault(t => z >= t.Z0 - 1 && z < t.Z1) ?? (z < s.Base.Z0 ? s.Base : s.Storeys[^1]);
        var geo = all.Select(x =>
        {
            var q = x.Curve.Select(c => (L: s.Local(c.XY), c.Z)).ToList();
            return (X: x, U0: q.Min(c => c.L.X), U1: q.Max(c => c.L.X), V0: q.Min(c => c.L.Y), V1: q.Max(c => c.L.Y), Z0: q.Min(c => c.Z), Z1: q.Max(c => c.Z), Closed: x.Curve.Count >= 4 && (x.Curve[0] - x.Curve[^1]).Len < 1);
        }).ToList();
        var rings = new List<(double U0, double U1, double Z0, double Z1)>();
        foreach (var g in geo.Where(g => g.Closed))
        {
            double du = g.U1 - g.U0, dz = g.Z1 - g.Z0; var st = At(g.Z0 + g.X.Dist.Z / 2);
            if (dz > 0.5 * Math.Max(du, g.V1 - g.V0)) { g.X.Part = WallPart.LintelHoop; continue; }
            // unazat e vogla me hap të madh lidhin dy rrjetat (EC2 9.6.4); stafat e skajit janë të dendura
            g.X.Part = du > 0.6 * st.Length && du > 1200 ? WallPart.HorHoop : g.X.Spacing >= 350 && du < 400 ? WallPart.Link : WallPart.Hoop;
            if (g.X.Part == WallPart.Hoop) rings.Add((g.U0, g.U1, g.Z0, g.Z0 + g.X.Dist.Z));
        }
        foreach (var g in geo.Where(g => !g.Closed))
        {
            var x = g.X; double du = g.U1 - g.U0, dv = g.V1 - g.V0, dz = g.Z1 - g.Z0; double u1 = g.U1 + Math.Max(0, new P2(x.Dist.X, x.Dist.Y).Dot(s.U)), u0 = g.U0 + Math.Min(0, new P2(x.Dist.X, x.Dist.Y).Dot(s.U));
            var st = At((g.Z0 + g.Z1 + x.Dist.Z) / 2); double t = st.T;
            var hole = st.Openings.Where(o => u1 > o.U0 - 400 && u0 < o.U1 + 400).OrderBy(o => Math.Abs((u0 + u1 - o.U0 - o.U1) / 2)).FirstOrDefault();
            if (x.Shape == "C" || du < t && dv < t + 60 && dz < 60) { x.Part = WallPart.Link; continue; }
            // kapëse U: këmbët në të njëjtën anë, kurrizi nëpër trashësi
            if (du < 60 && dz > 100 && dv > 0.4 * t && x.Curve.Count == 4 && (x.Curve[1].Z - x.Curve[0].Z) * (x.Curve[3].Z - x.Curve[2].Z) < 0 && Math.Abs(x.Curve[2].Z - x.Curve[1].Z) < 5) { x.Part = WallPart.TopCap; continue; }
            if (dz > 3 * Math.Max(du, dv))
            {
                if (g.Z0 < s.Base.Z0 - 50 && g.Z1 < s.Base.Z0 + 0.7 * s.Base.Height) { x.Part = WallPart.Starter; continue; }
                double zm = (g.Z0 + g.Z1) / 2; const double e = 5;
                // çdo shufër për vete: një bashkësi mund të ketë shufra në të dy skajet e murit
                double du1 = new P2(x.Dist.X, x.Dist.Y).Dot(s.U); int nb = Math.Max(1, x.Count);
                bool inRing = Enumerable.Range(0, nb).All(k => { double o1 = nb > 1 ? du1 * k / (nb - 1) : 0; return rings.Any(o => g.U0 + o1 > o.U0 - e && g.U1 + o1 < o.U1 + e && o.Z0 < g.Z1 && o.Z1 > g.Z0 - 200); });
                bool trim = !inRing && hole is not null && (dz < 0.95 * st.Height && x.Dist.Len < 400 || x.Count <= 3 && x.Dist.Len <= 200 && Math.Min(Math.Abs(u1 - hole.U0), Math.Abs(u0 - hole.U1)) < 200);
                x.Part = trim ? WallPart.Trim : inRing ? WallPart.EndVert : WallPart.Vert; continue;
            }
            var main = x.Curve.Zip(x.Curve.Skip(1)).OrderByDescending(z => (z.Second - z.First).Len).First(); double mu = Math.Abs((main.Second.XY - main.First.XY).Dot(s.U)), mz = Math.Abs(main.Second.Z - main.First.Z);
            if (mz > 0.3 * mu && mu > 0.3 * mz) { x.Part = WallPart.Diag; continue; }
            if (hole is not null && x.Count <= 6 && x.Dist.Len < 500 && du < hole.Width + 3000 && (du < 0.9 * st.Length || x.Count <= 3) && g.U0 < hole.U0 && g.U1 > hole.U1)
            {
                bool lintel = g.Z0 >= hole.Z1 - 1 && geo.Any(o => o.X.Part == WallPart.LintelHoop && o.Z0 < g.Z1 + 60 && o.Z1 > g.Z0 - 60 && o.U0 < hole.U1 && o.U0 + new P2(o.X.Dist.X, o.X.Dist.Y).Dot(s.U) > hole.U0);
                x.Part = lintel ? WallPart.Lintel : WallPart.Trim; continue;
            }
            bool uShape = x.Curve.Count == 4 && dv > 0.3 * t && Math.Abs(s.Local(x.Curve[0].XY).X - s.Local(x.Curve[3].XY).X) < 0.4 * du;
            if (uShape) { x.Part = du > 0.5 * st.Length ? WallPart.HorU : WallPart.EndCap; continue; }
            x.Part = dv > t + 50 && du < 0.5 * st.Length ? WallPart.Corner : WallPart.Hor;
        }
    }
}
