using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Kulm i një shufre me dorë, i lidhur me trarin: matet nga nyja (kufiri i hapësirës: 0 = skaji majtas) dhe nga faqja e afërt, që
/// shufra ta ndjekë trarin kur lëviz kolona ose ndryshon lartësia.
/// </summary>
public sealed class HandPt
{
    public int Node { get; set; }
    /// <summary>mm nga nyja përgjatë aksit.</summary>
    public double Ds { get; set; }
    /// <summary>Hapësira që jep pjerrësinë dhe faqet.</summary>
    public int Span { get; set; }
    /// <summary>Matet nga faqja e poshtme (përndryshe nga maja).</summary>
    public bool Bottom { get; set; }
    /// <summary>mm nga faqja, pozitive brenda betonit.</summary>
    public double Dz { get; set; }
    public HandPt Copy() => (HandPt)MemberwiseClone();
}

/// <summary>Shufra gjatësore të njëjta (n Ø d) që i vizatoi ose i ndryshoi inxhinieri te "Armimi".</summary>
public sealed class HandBar
{
    public string Id { get; set; } = "";
    public int Dia { get; set; }
    public int Count { get; set; } = 1;
    /// <summary>Pjesa e armimit (<see cref="BeamPart"/>).</summary>
    public string Part { get; set; } = BeamPart.BotCont;
    public List<HandPt> Pts { get; set; } = new();
    /// <summary>Vendet anash (mm nga aksi i traut); null = i shpërndan programi.</summary>
    public List<double>? V { get; set; }
    /// <summary>Gjerësia e traut kur u vendosën <see cref="V"/>.</summary>
    public double B { get; set; }
    /// <summary>Vendet anash i vendosi inxhinieri (te prerja): nuk rishpërndahen kur ndryshon një shufër tjetër.</summary>
    public bool Pin { get; set; }
    /// <summary>Forma siç e dha programi; bosh = llogaritet nga vija.</summary>
    public string Shape { get; set; } = "";
    /// <summary>Numri i pozicionit, vetëm për pamjen.</summary>
    [JsonIgnore] public string Mark { get; set; } = "";
    public HandBar Copy() { var c = (HandBar)MemberwiseClone(); c.Pts = Pts.Select(q => q.Copy()).ToList(); c.V = V?.ToList(); return c; }
}

/// <summary>Një stafë në prerjen e traut: e mbyllur, C e hapur (dy pika) ose me shumë kënde. X = anash nga aksi, Y = nga maja (≤ 0).</summary>
public sealed class HandLoop
{
    public const string Closed = "mbyllur", Tie = "C", Poly = "kënde";
    public string Kind { get; set; } = Closed;
    public List<P2> Pts { get; set; } = new();
    public HandLoop Copy() => new() { Kind = Kind, Pts = Pts.ToList() };
}

/// <summary>Zonë stafash: gjatësia, Ø, hapi dhe stafat e prerjes.</summary>
public sealed class HandZone
{
    /// <summary>Gjatësia (mm); te zona që merr pjesën e mbetur (<see cref="HandStirrups.Flex"/>) nuk përdoret.</summary>
    public double L { get; set; }
    public int Dia { get; set; } = 8;
    public double S { get; set; } = 100;
    public List<HandLoop> Loops { get; set; } = new();
    public HandZone Copy() => new() { L = L, Dia = Dia, S = S, Loops = Loops.Select(x => x.Copy()).ToList() };
}

/// <summary>Stafat me dorë të një hapësire: zonat nga e majta në të djathtë, nga stafa e parë te e fundit.</summary>
public sealed class HandStirrups
{
    public int Span { get; set; }
    /// <summary>Përmasat e traut kur u vizatuan stafat: kur ndryshon seksioni, stafat ndjekin mbulesën.</summary>
    public double B { get; set; }
    public double H { get; set; }
    /// <summary>Zona që merr gjatësinë e mbetur.</summary>
    public int Flex { get; set; }
    public List<HandZone> Zones { get; set; } = new();
    public HandStirrups Copy() { var c = (HandStirrups)MemberwiseClone(); c.Zones = Zones.Select(z => z.Copy()).ToList(); return c; }
}

/// <summary>
/// Armimi me dorë i një linje trarësh (dritarja "Armimi"), në vk_manual.json. <see cref="Bars"/> = null: shufrat i vë programi; kur ndryshon
/// një shufër, ruhen të gjitha shufrat e linjës. Stafat ruhen vetëm për hapësirat që u ndryshuan.
/// </summary>
public sealed class HandBeam
{
    /// <summary>Linja: id e elementit të hapësirës së parë (<see cref="BeamDetailer.Key"/>).</summary>
    public string Key { get; set; } = "";
    /// <summary>Marka dhe vendi, vetëm për lexim.</summary>
    public string Label { get; set; } = "";
    /// <summary>Sa hapësira kishte trau: kur ndryshojnë, armimi me dorë nuk vlen më.</summary>
    public int Spans { get; set; }
    public List<HandBar>? Bars { get; set; }
    public List<HandStirrups> Stirrups { get; set; } = new();
    /// <summary>Kuotat e inxhinierit (<see cref="BeamDim"/>): nuk janë armim.</summary>
    [JsonIgnore] public List<BeamDim> Notes { get; private set; } = new();
    [JsonPropertyName("notes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<BeamDim>? NotesOrNull { get => Notes.Count > 0 ? Notes : null; set => Notes = value ?? new(); }
    /// <summary>Trau armohet si e vë programi (kuotat nuk numërohen).</summary>
    [JsonIgnore] public bool Empty => Bars is null && Stirrups.Count == 0;
    /// <summary>Nuk ka asgjë për t'u ruajtur: as armim me dorë, as kuota.</summary>
    [JsonIgnore] public bool Blank => Empty && Notes.Count == 0;
    public HandBeam Copy()
    {
        var c = (HandBeam)MemberwiseClone();
        c.Bars = Bars?.Select(b => b.Copy()).ToList(); c.Stirrups = Stirrups.Select(s => s.Copy()).ToList(); c.Notes = Notes.Select(n => n.Copy()).ToList();
        return c;
    }
    public HandStirrups? Of(int span) => Stirrups.FirstOrDefault(s => s.Span == span);
}

/// <summary>
/// Vendosja e armimit me dorë të trarëve (<see cref="HandBeam"/>) mbi atë të programit: pas <see cref="BeamDetailer.Run"/> shufrat dhe
/// stafat e ndryshuara zëvendësojnë ato "auto", me origjinën "dore". Kështu mbeten edhe kur modeli rillogaritet.
/// </summary>
public static class BeamHand
{
    /// <summary>Fusha te <see cref="VkProject.Chosen"/> me çelësin e linjës para ndryshimeve me dorë: marka e tipit mbetet (T7 → T7a).</summary>
    public const string Family = "familja";

    /// <summary>Hekuri që e vendosi kjo klasë (jo ai i vizatuar në Revit ose AutoCAD).</summary>
    public static bool Own(RebarSet x) => x.Origin == "dore" && x.Partition.StartsWith(BeamDetailer.Tag, StringComparison.Ordinal);

    public static string Hash(string key) => Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(key)))[..12];

    /// <summary>Vendos armimin me dorë te linjat që e kanë. Kthen sa linja u ndryshuan.</summary>
    public static int Apply(VkProject p, IEnumerable<BeamLine> lines, Urim r, List<string> log)
    {
        if (p.Manual.Beams.Count == 0) return 0;
        int n = 0;
        foreach (var ln in lines)
        {
            string key = BeamDetailer.Key(ln);
            if (p.Manual.Beams.LastOrDefault(b => b.Key == key) is not { Empty: false } h) continue;
            if (ln.Rebar.Any(x => x.Origin != "auto")) { log.Add($"Trau {ln.Where} {ln.Level}: ka hekur nga Revit, armimi me dorë i programit nuk vihet."); continue; }
            if (!Fits(ln, h)) { log.Add($"Trau {ln.Where} {ln.Level}: hapësirat ndryshuan ({h.Spans} → {ln.Spans.Count}); armimi me dorë nuk vlen më dhe u vu ai i programit. Shikoje te \"Armimi\"."); continue; }
            if (p.Chosen.TryGetValue(BeamDetailer.Kind + ":" + key, out var ch)) ch[Family] = Hash(Beams.Key(ln));
            else p.Chosen[BeamDetailer.Kind + ":" + key] = new() { [Family] = Hash(Beams.Key(ln)) };
            Put(p, ln, h, r); n++;
        }
        if (n > 0) log.Add($"Trarët: {n} linja me armim me dorë nga \"Armimi\".");
        return n;
    }

    public static bool Fits(BeamLine ln, HandBeam h) => ln.Spans.Count > 0 && h.Spans == ln.Spans.Count;

    // ================================================================== nga trau te të dhënat

    /// <summary>Pika e shufrës (3D) si kulm i lidhur me nyjen dhe faqen më të afërt.</summary>
    public static HandPt Anchor(BeamLine ln, P3 q) { var (s, zr, sp) = ln.Local(q); return Anchor(sp, s, zr); }

    public static HandPt Anchor(BeamSpan sp, double s, double zr)
    {
        bool right = s - sp.S0 > sp.S1 - s, bot = zr < -sp.H / 2;
        return new HandPt { Node = sp.I + (right ? 1 : 0), Ds = Fine(s - (right ? sp.S1 : sp.S0)), Span = sp.I, Bottom = bot, Dz = Fine(bot ? sp.H + zr : -zr) };
    }
    static double Fine(double v) => Math.Round(v, 3);

    /// <summary>Vendi i kulmit te trau i sotëm: s përgjatë aksit dhe zr nga maja.</summary>
    public static (double S, double Zr, BeamSpan Sp) Place(BeamLine ln, HandPt q)
    {
        var sp = ln.Spans[Math.Clamp(q.Span, 0, ln.Spans.Count - 1)];
        int n = Math.Clamp(q.Node, 0, ln.Spans.Count);
        double s = (n == 0 ? ln.Spans[0].S0 : ln.Spans[n - 1].S1) + q.Ds;
        return (s, q.Bottom ? -sp.H + q.Dz : -q.Dz, sp);
    }

    /// <summary>
    /// Hapësira që i jep faqet një pike: brenda një mbështetjeje ajo nga vjen shufra (mid = mesi i saj), që skaji i ankoruar te kolona
    /// të ndjekë trarin e vet dhe jo fqinjin me lartësi tjetër.
    /// </summary>
    public static BeamSpan SpanFor(BeamLine ln, double s, double mid)
    {
        foreach (var z in ln.Supports)
        {
            if (z.Kind == SupportKind.Knee || s < z.Lo - 1 || s > z.Hi + 1) continue;
            if (ln.Spans.FirstOrDefault(x => ReferenceEquals(mid > s ? x.Left : x.Right, z)) is { } sp) return sp;
        }
        return ln.SpanAt(s);
    }

    /// <summary>Vija e shufrës në pamjen e shtrirë: s përgjatë aksit, Y nga maja e hapësirës së parë. Te thyerjet e traut shufra e drejtë del e thyer.</summary>
    public static List<(double S, double Y)> Path(BeamLine ln, HandBar b)
    {
        var q = b.Pts.Select(x => Place(ln, x)).ToList(); var res = new List<(double, double)>(); if (q.Count == 0) return res; res.Add((q[0].S, q[0].Sp.Off + q[0].Zr));
        for (int i = 1; i < q.Count; i++)
        {
            var (a, c) = (q[i - 1], q[i]); double lo = Math.Min(a.S, c.S), hi = Math.Max(a.S, c.S);
            if (ln.Spans.Any(x => x.S1 > lo && x.S0 < hi && Math.Abs(x.Sin - a.Sp.Sin) > 1e-3))
            {
                var p0 = a.Sp.Plane(a.S, a.Zr); var p1 = c.Sp.Plane(c.S, c.Zr); const int n = 40;
                for (int k = 1; k < n; k++) { var (s, zr, sp) = ln.Local(ln.FromPlane(p0 + (p1 - p0) * ((double)k / n), 0)); res.Add((s, sp.Off + zr)); }
            }
            res.Add((c.S, c.Sp.Off + c.Zr));
        }
        return res;
    }

    /// <summary>Shufrat gjatësore të programit si shufra që ndryshohen me dorë, saktësisht në vendin e tyre.</summary>
    public static List<HandBar> Snapshot(BeamLine ln)
    {
        var res = new List<HandBar>(); int k = 0;
        foreach (var g in Beams.Ordered(ln).Where(x => !BeamPart.IsStirrup(x.Part) && x.Curve.Count > 1)
                               .GroupBy(x => (x.Part, x.Dia, C: string.Join(";", x.Curve.Select(q => { var l = ln.Local(q); return $"{Math.Round(l.S)}/{Math.Round(l.Zr)}"; })))))
        {
            var x = g.First(); int li = 1; for (int i = 2; i < x.Curve.Count; i++) if ((x.Curve[i] - x.Curve[i - 1]).Len > (x.Curve[li] - x.Curve[li - 1]).Len) li = i;
            double mid = (ln.SOf(x.Curve[li - 1]) + ln.SOf(x.Curve[li])) / 2;
            HandPt At(P3 q) { double s = ln.SOf(q); var sp = SpanFor(ln, s, mid); var (u, zr) = sp.Loc(ln.PlanOf(q), q.Z); return ReferenceEquals(sp, ln.Local(q).Sp) ? Anchor(ln, q) : Anchor(sp, u, zr); }
            res.Add(new HandBar
            {
                Id = $"s{++k}", Mark = x.Mark, Dia = (int)Math.Round(x.Dia), Count = g.Sum(q => Math.Max(1, q.Count)), Part = x.Part, Shape = x.Shape,
                Pts = x.Curve.Select(At).ToList(), B = MinB(ln, x.Curve.Min(q => ln.SOf(q)), x.Curve.Max(q => ln.SOf(q))),
                V = g.SelectMany(q => Enumerable.Range(0, Math.Max(1, q.Count)).Select(i => Fine(ln.VOf(q.Curve[0] + q.Offset(i))))).OrderBy(v => v).ToList(),
            });
        }
        return res;
    }

    /// <summary>Gjerësia më e vogël e traut ndërmjet dy pozitave.</summary>
    public static double MinB(BeamLine ln, double s0, double s1) =>
        ln.Spans.Where(q => q.S1 > s0 + 1 && q.S0 < s1 - 1).Select(q => q.B).DefaultIfEmpty(ln.SpanAt((s0 + s1) / 2).B).Min();

    /// <summary>Stafat e hapësirës si zona: vargjet e njëpasnjëshme me të njëjtin Ø, hap dhe forma bëhen një zonë.</summary>
    public static HandStirrups SnapStirrups(BeamLine ln, BeamSpan sp, double cover, Urim r)
    {
        var res = new HandStirrups { Span = sp.I, B = sp.B, H = sp.H };
        var zones = new List<(string Key, double A, double B)>();
        foreach (var g in StationsOf(ln, sp))
        {
            string key = LoopKey(g.Sets) + $"|{g.S:0}";
            if (zones.Count > 0 && zones[^1].Key == key) { zones[^1] = zones[^1] with { B = g.At }; continue; }
            zones.Add((key, g.At, g.At));
            res.Zones.Add(new HandZone { Dia = (int)Math.Round(g.Sets.Max(x => x.Dia)), S = g.S, Loops = g.Sets.Select(x => LoopOf(ln, x)).ToList() });
        }
        if (res.Zones.Count == 0)
        {
            double s = Num.Down(Math.Min(0.75 * (sp.H - 60), 200), 25);
            res.Zones.Add(new HandZone { Dia = r.StirrupDia, S = Math.Max(50, s), Loops = { Outer(sp, cover, r.StirrupDia) } });
            return res;
        }
        // kufiri mes dy zonave: te stafa e fundit e zonës më të dendur
        var cut = new List<double> { zones[0].A };
        for (int i = 0; i + 1 < zones.Count; i++) cut.Add(res.Zones[i].S <= res.Zones[i + 1].S ? zones[i].B : zones[i + 1].A);
        cut.Add(zones[^1].B);
        for (int i = 0; i < zones.Count; i++) res.Zones[i].L = Fine(Math.Max(0, cut[i + 1] - cut[i]));
        res.Flex = Enumerable.Range(0, zones.Count).OrderByDescending(i => res.Zones[i].S).ThenByDescending(i => res.Zones[i].L).First();
        return res;
    }

    /// <summary>Vendet ku ka stafa në hapësirë: pozita, hapi nominal dhe stafat e atij vendi.</summary>
    static List<(double At, double S, List<RebarSet> Sets)> StationsOf(BeamLine ln, BeamSpan sp)
    {
        var all = new List<(double At, double S, RebarSet X)>();
        foreach (var x in ln.Rebar.Where(x => x.Part == BeamPart.Stirrup && Of(x) == sp.I))
            for (int i = 0; i < Math.Max(1, x.Count); i++) all.Add((ln.SOf(x.Curve[0] + x.Offset(i)), Nominal(x), x));
        var res = new List<(double At, double S, List<RebarSet> Sets)>();
        foreach (var q in all.OrderBy(q => q.At))
            if (res.Count > 0 && q.At - res[^1].At < 15) res[^1].Sets.Add(q.X); else res.Add((q.At, q.S, new() { q.X }));
        return res;
    }

    /// <summary>Hapësira ku bën pjesë bashkësia e stafave ("z{hapësira}:…"), −1 kur s'dihet.</summary>
    public static int Of(RebarSet x) => x.Comment.StartsWith('z') && x.Comment.Split(':') is { Length: 3 } c && int.TryParse(c[0].AsSpan(1), out int i) ? i : -1;
    public static double Nominal(RebarSet x) => x.Comment.Split(':') is { Length: 3 } c && double.TryParse(c[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && v > 0 ? v : x.Spacing;

    internal static string LoopKey(List<RebarSet> sets) => string.Join("+", sets.Select(x => $"{x.Dia:0}{x.Shape}{Math.Round(x.Length)}").OrderBy(x => x));

    static HandLoop LoopOf(BeamLine ln, RebarSet x)
    {
        var q = x.Curve.Select(c => new P2(Fine(ln.VOf(c)), Fine(ln.ZRel(c)))).ToList();
        if (q.Count > 2 && (q[0] - q[^1]).Len < 1) q.RemoveAt(q.Count - 1);
        return new HandLoop { Kind = q.Count == 2 ? HandLoop.Tie : q.Count == 4 && Geo.IsOrtho(q, 1) ? HandLoop.Closed : HandLoop.Poly, Pts = q };
    }

    /// <summary>Stafa e jashtme e mbyllur e hapësirës.</summary>
    public static HandLoop Outer(BeamSpan sp, double cover, int dia) => Rect(-(sp.B / 2 - cover - dia / 2.0), sp.B / 2 - cover - dia / 2.0, -sp.H + cover + dia / 2.0, -cover - dia / 2.0);

    public static HandLoop Rect(double va, double vb, double zb, double zt) =>
        new() { Pts = new() { new(va, zb), new(vb, zb), new(vb, zt), new(va, zt) } };

    // ================================================================== nga të dhënat te trau

    /// <summary>Vendos armimin me dorë te linja, në vend të atij të programit.</summary>
    public static void Put(VkProject p, BeamLine ln, HandBeam h, Urim r)
    {
        double c = Beams.Cover(p, ln);
        if (h.Bars is { } bars)
        {
            foreach (var e in ln.Elements) e.Rebar.RemoveAll(x => !BeamPart.IsStirrup(x.Part));
            foreach (var x in Sets(ln, bars, c, r)) Attach(ln, x);
        }
        foreach (var st in h.Stirrups)
        {
            if (st.Span < 0 || st.Span >= ln.Spans.Count) continue;
            foreach (var e in ln.Elements) e.Rebar.RemoveAll(x => x.Part == BeamPart.Stirrup && Of(x) == st.Span);
            foreach (var x in Sets(ln, st, c, r)) Attach(ln, x);
        }
    }

    static void Attach(BeamLine ln, RebarSet x)
    {
        double s = (x.Curve.Min(q => ln.SOf(q)) + x.Curve.Max(q => ln.SOf(q)) + ln.Run(x)) / 2;
        double Dist(Element e) { double a = ln.SOf(e.P1), b = ln.SOf(e.P2); if (a > b) (a, b) = (b, a); return s < a ? a - s : s > b ? s - b : 0; }
        ln.Elements.OrderBy(Dist).First().Rebar.Add(x);
    }

    /// <summary>Shufrat gjatësore si bashkësi: secila në vendin e vet anash (<see cref="Lanes"/>), me gjatësinë në shumëfish të 5 cm.</summary>
    public static List<RebarSet> Sets(BeamLine ln, List<HandBar> bars, double cover, Urim r)
    {
        var res = new List<RebarSet>(); var lanes = Lanes(ln, bars, cover, r); int k = 0;
        for (int i = 0; i < bars.Count; i++)
        {
            var b = bars[i]; if (b.Pts.Count < 2 || b.Count < 1) continue;
            var line = Line(ln, b); double len = Len(line);
            foreach (var run in Runs(lanes[i]))
            {
                double dist = run[^1] - run[0];
                res.Add(new RebarSet
                {
                    Id = $"{ln.Id}-{b.Part}d{++k}", Dia = b.Dia, Count = run.Count, Shape = b.Shape.Length > 0 ? b.Shape : ShapeOf(line),
                    Curve = line.Select(q => ln.FromPlane(q, run[0])).ToList(), Dist = run.Count > 1 ? new P3(ln.V.X * dist, ln.V.Y * dist, 0) : new P3(0, 0, 0),
                    Spacing = run.Count > 1 ? Math.Round(dist / (run.Count - 1)) : 0, Length = Num.Up(len - 0.5, 50), Origin = "dore",
                    Partition = BeamDetailer.Tag + ln.Id, Part = b.Part, Comment = $"{ln.Level} {ln.Where}", Bar = b.Id,
                });
            }
        }
        return res;
    }

    /// <summary>Vija e shufrës në planin vertikal të traut (s në plan, z).</summary>
    public static List<P2> Line(BeamLine ln, HandBar b) => b.Pts.Select(q => { var (s, zr, sp) = Place(ln, q); return sp.Plane(s, zr); }).ToList();
    public static double Len(List<P2> q) { double l = 0; for (int i = 1; i < q.Count; i++) l += (q[i] - q[i - 1]).Len; return l; }

    /// <summary>Forma nga vija: kthimet në skaje ≥ 45° ndaj pjesës më të gjatë; "thyer" kur ka vetëm përkulje në mes.</summary>
    public static string ShapeOf(List<P2> q)
    {
        if (q.Count < 3) return "drejt";
        int li = 1; for (int i = 2; i < q.Count; i++) if ((q[i] - q[i - 1]).Len > (q[li] - q[li - 1]).Len) li = i;
        var u = (q[li] - q[li - 1]).Unit;
        bool Hook(P2 v) => Math.Abs(v.Unit.Dot(u)) < 0.75 || v.Unit.Dot(u) < 0;
        bool a = li > 1 && Hook(q[1] - q[0]), b = li < q.Count - 1 && Hook(q[^1] - q[^2]);
        return a && b ? "U" : a || b ? "L" : "thyer";
    }

    /// <summary>Vendet anash ndahen në vargje me hap të njëjtë (një bashkësi për secilin varg).</summary>
    static IEnumerable<List<double>> Runs(List<double> v)
    {
        var cur = new List<double>();
        foreach (double x in v.OrderBy(x => x))
        {
            if (cur.Count >= 2 && Math.Abs(x - cur[^1] - (cur[1] - cur[0])) > 1.5) { yield return cur; cur = new(); }
            cur.Add(x);
        }
        if (cur.Count > 0) yield return cur;
    }

    /// <summary>Pjesa kryesore e shufrës (segmenti më i gjatë): shtrirja, faqja dhe thellësia nga ajo faqe.</summary>
    public static (double S0, double S1, bool Bottom, double Dz) Main(BeamLine ln, HandBar b)
    {
        var q = b.Pts.Select(x => Place(ln, x)).ToList(); int li = 1;
        double L(int i) => Math.Sqrt(Math.Pow(q[i].S - q[i - 1].S, 2) + Math.Pow(q[i].Zr - q[i - 1].Zr, 2));
        for (int i = 2; i < q.Count; i++) if (L(i) > L(li)) li = i;
        var (a, c) = (q[li - 1], q[li]); double s0 = q.Min(x => x.S), s1 = q.Max(x => x.S);
        if (ReferenceEquals(a.Sp, c.Sp) || Math.Abs(a.S - c.S) < 1) return (s0, s1, b.Pts[li - 1].Bottom, b.Pts[li - 1].Dz);
        // copa mbi disa hapësira: faqja dhe thellësia maten në mesin e saj
        var m = ln.Local(ln.FromPlane((a.Sp.Plane(a.S, a.Zr) + c.Sp.Plane(c.S, c.Zr)) * 0.5, 0)); bool bot = m.Zr < -m.Sp.H / 2; return (s0, s1, bot, bot ? m.Sp.H + m.Zr : -m.Zr);
    }

    /// <summary>
    /// Vendet anash të çdo shufre. Ato me vend të dhënë mbeten; të tjerat i shpërndan programi: vazhdueset njëtrajtësisht nga cepi në cep,
    /// copa që mbivendoset me fqinjen e vet krah saj, shtesat në boshllëqet më të mëdha të së njëjtës shtresë.
    /// </summary>
    public static List<List<double>> Lanes(BeamLine ln, List<HandBar> bars, double cover, Urim r)
    {
        var m = bars.Select(b => b.Pts.Count > 1 ? Main(ln, b) : default).ToList();
        var res = bars.Select(_ => (List<double>?)null).ToList();
        double Edge(int d) => cover + r.StirrupDia + d / 2.0;
        for (int i = 0; i < bars.Count; i++)
            if (bars[i].V is { } v && v.Count == bars[i].Count && bars[i].Pts.Count > 1)
            {
                double b1 = MinB(ln, m[i].S0, m[i].S1), b0 = bars[i].B > 0 ? bars[i].B : b1, e = Edge(bars[i].Dia);
                res[i] = v.Select(x => Math.Abs(b1 - b0) < 0.5 || b0 / 2 - e < 1 ? x : x * (b1 / 2 - e) / (b0 / 2 - e)).ToList();
            }
        static bool Cont(HandBar b) => b.Part is not (BeamPart.TopExtra or BeamPart.BotExtra);
        foreach (int i in Enumerable.Range(0, bars.Count).Where(i => res[i] is null).OrderBy(i => Cont(bars[i]) ? 0 : 1).ThenBy(i => m[i].S0).ThenByDescending(i => bars[i].Count))
        {
            if (res[i] is not null) continue; var b = bars[i]; if (b.Pts.Count < 2 || b.Count < 1) { res[i] = new(); continue; }
            double w = MinB(ln, m[i].S0, m[i].S1) / 2 - Edge(b.Dia);
            List<double> Slots(double half) => b.Count == 1 ? new() { -half } : Enumerable.Range(0, b.Count).Select(k => -half + 2 * half * k / (b.Count - 1)).ToList();
            var near = new List<double>(); double lap = 0;
            for (int j = 0; j < bars.Count; j++)
            {
                if (j == i || res[j] is not { Count: > 0 } o || m[j].Bottom != m[i].Bottom || Math.Abs(m[j].Dz - m[i].Dz) > 12) continue;
                double ov = Math.Min(m[i].S1, m[j].S1) - Math.Max(m[i].S0, m[j].S0); if (ov < 20) continue;
                // copa fqinje e të njëjtit varg: vetëm mbivendosja, jo një shtresë tjetër
                if (Cont(b) && bars[j].Part == b.Part && b.Count > 1 && ov < 0.45 * Math.Min(m[i].S1 - m[i].S0, m[j].S1 - m[j].S0))
                { if (o.Max() > w - 3) lap = Math.Max(lap, (b.Dia + bars[j].Dia) / 2.0); continue; }
                near.AddRange(o);
            }
            if (near.Count == 0) { res[i] = Slots(Math.Max(0, w - lap)); continue; }
            if (Cont(b)) { res[i] = Fill(near, b.Count, w, b.Dia); continue; }
            // shtesat që mbivendosen të gjitha me njëra-tjetrën shpërndahen bashkë, që hapësirat mes tyre të dalin të barabarta
            bool Meet(int x, int y) => m[x].Bottom == m[y].Bottom && Math.Abs(m[x].Dz - m[y].Dz) <= 12 && Math.Min(m[x].S1, m[y].S1) - Math.Max(m[x].S0, m[y].S0) >= 20;
            var set = new List<int> { i }; for (int j = 0; j < bars.Count; j++) if (j != i && res[j] is null && !Cont(bars[j]) && bars[j].Pts.Count > 1 && bars[j].Count > 0 && set.All(k => Meet(k, j))) set.Add(j);
            var free = Fill(near, set.Sum(j => bars[j].Count), w, set.Max(j => bars[j].Dia));
            // numri tek merr mesin; të tjerat marrin çifte simetrike nga cepi drejt mesit
            foreach (int j in set.OrderBy(j => bars[j].Count % 2 == 1 ? 0 : 1).ThenBy(j => j))
            {
                var mine = new List<double>(); if (bars[j].Count % 2 == 1) { mine.Add(free[free.Count / 2]); free.RemoveAt(free.Count / 2); }
                while (mine.Count < bars[j].Count) { mine.Add(free[0]); mine.Add(free[^1]); free.RemoveAt(free.Count - 1); free.RemoveAt(0); }
                res[j] = mine.OrderBy(v => v).ToList();
            }
        }
        return res.Select(x => x ?? new()).ToList();
    }

    /// <summary>n vende të reja mes shufrave që janë aty: cepat e lirë, pastaj çdo herë boshllëku më i gjerë (i pari më afër mesit).</summary>
    static List<double> Fill(List<double> near, int n, double w, double d)
    {
        var at = new List<double>(); foreach (double v in near.OrderBy(v => v)) if (at.Count == 0 || v - at[^1] > 5) at.Add(v);
        var res = new List<double>();
        if (at[0] > -w + 2 * d + 20 && res.Count < n) { res.Add(-w); at.Insert(0, -w); }
        if (at[^1] < w - 2 * d - 20 && res.Count < n) { res.Add(w); at.Add(w); }
        if (at.Count < 2) { at.Add(at[0] > 0 ? -w : w); at.Sort(); }
        var k = new int[at.Count - 1];
        for (int t = res.Count; t < n; t++)
        {
            int g = Enumerable.Range(0, k.Length).OrderByDescending(i => Math.Round((at[i + 1] - at[i]) / (k[i] + 1))).ThenBy(i => Math.Round(Math.Abs(at[i] + at[i + 1]))).ThenBy(i => i).First();
            k[g]++;
        }
        for (int g = 0; g < k.Length; g++) for (int j = 1; j <= k[g]; j++) res.Add(at[g] + (at[g + 1] - at[g]) * j / (k[g] + 1));
        return res.OrderBy(v => v).ToList();
    }

    // ================================================================== stafat

    /// <summary>Kufijtë e zonave (s): nga stafa e parë te e fundit; zona <see cref="HandStirrups.Flex"/> merr atë që mbetet.</summary>
    public static List<double> Borders(BeamSpan sp, HandStirrups st, Urim r)
    {
        double f0 = sp.Face0 + r.FirstStirrup, f1 = sp.Face1 - r.FirstStirrup; int n = st.Zones.Count;
        if (f1 - f0 < 30) f0 = f1 = (f0 + f1) / 2;       // dritë fare e shkurtër: një stafë në mes
        double all = f1 - f0; var res = new List<double> { f0 }; if (n == 0) { res.Add(f1); return res; }
        int fx = Math.Clamp(st.Flex, 0, n - 1);
        double fix = st.Zones.Where((_, i) => i != fx).Sum(z => Math.Max(0, z.L)), k = fix > all ? all / fix : 1;
        for (int i = 0; i < n; i++) res.Add(res[^1] + (i == fx ? Math.Max(0, all - fix * k) : Math.Max(0, st.Zones[i].L) * k));
        res[^1] = f1;
        return res;
    }

    /// <summary>
    /// Kufiri i dy zonave si shkruhet në kuota, matur nga faqja e zonës së dendur: vendi i stafës së fundit të dendur kur është cm i plotë,
    /// përndryshe 5 cm i plotë para stafës së parë të rrallë (me hap 7.5: 177.5 → 180), që gjatësitë të jenë numra fiks dhe trau simetrik të
    /// dalë simetrik.
    /// </summary>
    public static double Mark(double dense, double sparse, double face)
    {
        double d = Math.Abs(dense - face), w = Math.Round(d / 10) * 10; if (Math.Abs(d - w) > 1) { w = Math.Ceiling(d / 50 - 1e-6) * 50; if (w > Math.Abs(sparse - face) + 1) return dense; } return face + Math.Sign(dense - face) * w;
    }
    /// <summary>Kufijtë si i tregojnë kuotat (<see cref="Mark"/>), nga faqja në faqe; stafat mbeten te <see cref="Stations"/>.</summary>
    public static List<double> Marks(BeamSpan sp, HandStirrups st, Urim r)
    {
        var b = Borders(sp, st, r); var at = Stations(sp, st, r); var res = new List<double> { sp.Face0 };
        for (int i = 1; i + 1 < b.Count; i++) { bool left = st.Zones[i - 1].S <= st.Zones[i].S; var o = at[left ? i : i - 1]; res.Add(o.Count == 0 ? b[i] : Mark(b[i], left ? o[0] : o[^1], left ? sp.Face0 : sp.Face1)); }
        res.Add(sp.Face1); return res;
    }

    /// <summary>Vendet e stafave të çdo zone; stafa te kufiri i takon zonës më të dendur.</summary>
    public static List<List<double>> Stations(BeamSpan sp, HandStirrups st, Urim r)
    {
        var b = Borders(sp, st, r); var res = st.Zones.Select(_ => new List<double>()).ToList();
        if (b[^1] - b[0] < 1) { if (res.Count > 0) res[0].Add(b[0]); return res; }
        bool Owns(int i, int j) => st.Zones[i].S < st.Zones[j].S || st.Zones[i].S == st.Zones[j].S && i < j;
        for (int i = 0; i < st.Zones.Count; i++)
        {
            double l = b[i + 1] - b[i]; if (l < 1 && b[^1] - b[0] >= 1) continue;
            int n = l < 1 ? 0 : Math.Max(1, (int)Math.Ceiling(l / Math.Max(25, st.Zones[i].S) - 0.02));
            for (int k = 0; k <= n; k++)
            {
                if (k == 0 && i > 0 && !Owns(i, i - 1) || k == n && n > 0 && i + 1 < st.Zones.Count && !Owns(i, i + 1)) continue;
                res[i].Add(b[i] + (n == 0 ? 0 : l * k / n));
            }
        }
        return res;
    }

    static List<RebarSet> Sets(BeamLine ln, HandStirrups st, double cover, Urim r)
    {
        var sp = ln.Spans[st.Span]; var res = new List<RebarSet>(); var at = Stations(sp, st, r); int k = 0;
        for (int i = 0; i < st.Zones.Count; i++)
        {
            var z = st.Zones[i]; if (at[i].Count == 0) continue;
            double x0 = at[i][0], run = at[i][^1] - x0;
            foreach (var lp in z.Loops)
            {
                var q = Fit(lp, st, sp, cover, z.Dia); if (q.Count < 2) continue;
                bool tie = q.Count == 2; var cur = q.Select(v => ln.P(x0, v.X, v.Y, sp)).ToList(); if (!tie) cur.Add(cur[0]);
                res.Add(new RebarSet
                {
                    Id = $"{ln.Id}-ST{st.Span}d{++k}", Dia = z.Dia, Count = at[i].Count, Shape = tie ? "C" : "stafe", Curve = cur,
                    Dist = at[i].Count > 1 ? new P3(ln.U.X * sp.Cos * run, ln.U.Y * sp.Cos * run, sp.Sin * run) : new P3(0, 0, 0),
                    Spacing = at[i].Count > 1 ? Math.Round(run / (at[i].Count - 1)) : 0, Length = Num.Up(Around(q, z.Dia) + 2 * r.StirrupHook(z.Dia), r.LengthStep),
                    Origin = "dore", Partition = BeamDetailer.Tag + ln.Id, Part = BeamPart.Stirrup, HooksAlternate = true, Comment = $"z{st.Span}:D{i}:{z.S:0}",
                });
            }
        }
        return res;
    }

    /// <summary>Gjatësia e vijës pa grepat: stafa e mbyllur = perimetri; C = krahu me dy kthesat 135° (si te kolonat).</summary>
    static double Around(List<P2> q, int dia)
    {
        if (q.Count == 2) { double w = 10 + dia / 2.0; return Math.Max(0, (q[1] - q[0]).Len - 2 * w) + 1.5 * Math.PI * w; }
        double l = 0; for (int i = 0; i < q.Count; i++) l += (q[(i + 1) % q.Count] - q[i]).Len; return l;
    }

    /// <summary>Stafa te seksioni i sotëm: anash ndjek gjerësinë (mbulesa mbetet), lart e poshtë faqen më të afërt.</summary>
    public static List<P2> Fit(HandLoop lp, HandStirrups st, BeamSpan sp, double cover, int dia)
    {
        double e = cover + dia / 2.0, b0 = st.B > 0 ? st.B : sp.B, h0 = st.H > 0 ? st.H : sp.H;
        double kv = Math.Abs(b0 - sp.B) < 0.5 || b0 / 2 - e < 1 ? 1 : (sp.B / 2 - e) / (b0 / 2 - e);
        return lp.Pts.Select(q => new P2(q.X * kv, q.Y > -h0 / 2 ? q.Y : -sp.H + (h0 + q.Y))).ToList();
    }

    /// <summary>
    /// Këmbët e stafës në gjysmën e lartësisë: anash (v) dhe sa punon secila për prerjen (sin i pjerrësisë, EC2 6.2.3(4)). Stafa drejtkëndëshe
    /// ka dy këmbë, C vertikale një, C horizontale asnjë.
    /// </summary>
    public static List<(double V, double K)> Legs(IReadOnlyList<P2> q, double h)
    {
        var res = new List<(double, double)>(); double y = -h / 2 + 0.013;
        int n = q.Count == 2 ? 1 : q.Count;
        for (int i = 0; i < n; i++)
        {
            var a = q[i]; var b = q[(i + 1) % q.Count]; if ((a.Y - y) * (b.Y - y) >= 0) continue;
            double t = (y - a.Y) / (b.Y - a.Y); res.Add((a.X + (b.X - a.X) * t, Math.Abs(b.Y - a.Y) / (b - a).Len));
        }
        return res;
    }
}
