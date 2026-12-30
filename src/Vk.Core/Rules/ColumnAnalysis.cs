using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Forcat e një skaji të kolonës në një kombinim të MIDAS-it, në boshtet e kolonës (kN, kNm; shtypja pozitive).
/// Mb: momenti me krah sipas b (MIDAS Moment-y), Mh: sipas h (Moment-z); Vb, Vh: prerja sipas b dhe h.
/// </summary>
public sealed class ColumnForce
{
    /// <summary>Emri i ngarkimit siç e jep MIDAS-i: "cLCB3(CBC)", "cLCB5(CBC:max)"…</summary>
    public string Combo { get; set; } = "";
    /// <summary>"I" = skaji i poshtëm i katit, "J" = i sipërmi.</summary>
    public string End { get; set; } = "I";
    public double N { get; set; }
    public double Mb { get; set; }
    public double Mh { get; set; }
    public double Vb { get; set; }
    public double Vh { get; set; }
    /// <summary>Kombinimi ka sizmin (spektri i reagimit ose rasti statik i tipit E).</summary>
    public bool Seismic { get; set; }

    public ColumnForce Swapped() => new() { Combo = Combo, End = End, N = N, Mb = Mh, Mh = Mb, Vb = Vh, Vh = Vb, Seismic = Seismic };
    public ColumnForce Copy() => (ColumnForce)MemberwiseClone();
}

/// <summary>Një pikë projektimi (N, MEd,b, MEd,h) me momentet e rendit të dytë dhe imperfeksionin, kN dhe kNm.</summary>
public sealed record DesignPoint(string Combo, string End, double N, double Mb, double Mh, string Note);

/// <summary>Rezultati i analizës së një kati kolone nga forcat e MIDAS-it.</summary>
public sealed class ColumnAnalysisResult
{
    public string Key { get; set; } = "";
    /// <summary>As e nevojshme vetëm nga forcat (mm²); &gt; 8% Ac kur seksioni nuk mjafton.</summary>
    public double AsStrength { get; set; }
    /// <summary>max(As nga forcat, ρmin·Ac) (mm²).</summary>
    public double AsReq { get; set; }
    public double AsMin { get; set; }
    public double AsMax { get; set; }
    /// <summary>Seksioni mjafton: As ≤ ρmax·Ac, νd ≤ νmax dhe N brenda kapacitetit aksial.</summary>
    public bool Fits { get; set; } = true;
    public string Why { get; set; } = "";
    /// <summary>Seksioni i propozuar kur nuk mjafton ("50×60"); bosh kur mjafton ose s'ka propozim.</summary>
    public string Suggest { get; set; } = "";
    public double SuggestB { get; set; }
    public double SuggestH { get; set; }
    /// <summary>Shtypja max në kombinimet sizmike (ose në të gjitha kur s'ka sizmike), kN.</summary>
    public double NEd { get; set; }
    public double NEdMin { get; set; }
    /// <summary>Shtypja max në të gjitha kombinimet, kN.</summary>
    public double NMax { get; set; }
    public double Nu { get; set; }
    public double NuMax { get; set; }
    public double VEdB { get; set; }
    public double VEdH { get; set; }
    public double L0 { get; set; }
    public double LambdaB { get; set; }
    public double LambdaH { get; set; }
    public double LimB { get; set; }
    public double LimH { get; set; }
    public bool SlenderB => LambdaB > LimB;
    public bool SlenderH => LambdaH > LimH;
    public DesignPoint? Governing { get; set; }
    public int Combos { get; set; }
    public int Points { get; set; }
    /// <summary>Shfrytëzimi me hekurin e vendosur (cache: shufrat → shfrytëzimi, pika qeverisëse).</summary>
    internal Dictionary<string, (double U, DesignPoint? P)> Provided { get; } = new();
}

/// <summary>
/// Analiza e kolonës në plugin nga forcat e MIDAS-it (EC2 5.2, 5.8, 6.1; EC8 5.4.3.2):
///  - për çdo kombinim forcat e skajeve I (poshtë) dhe J (lart); mbështjellëset max/min të spektrit kombinohen në 8 qoshet;
///  - imperfeksioni ei = l0/400 në një drejtim në një kohë (EC2 5.2(7), 5.8.9(2)), ekscentriciteti minimal e0 = max(h/30, 20 mm) (6.1(4));
///  - hollësia λ = l0/i kundrejt λlim = 20·A·B·C/√n (5.8.3.1), me C = 1.7 − rm; kolona e hollë: kurbatura nominale (5.8.8),
///    MEd = max(M02, M0e + M2, M01 + 0.5·M2);
///  - prerja: kontrolli biaksial me shpërndarjen e deformimeve (εcu3, pivoti εc3), bllok drejtkëndor λ·x me η·fcd, çelik elastik–plastik,
///    për çdo kombinim rrezja (MEd,b, MEd,h) kundrejt konturit MRd(N) në 24 drejtime të aksit neutral;
///  - As,nev: shufrat e një shpërndarjeje reference (rregullat e Urimit) me sipërfaqe të njëjtë, sa më pak që shfrytëzimi ≤ 1.
/// </summary>
public static class ColumnAnalysis
{
    const int K = 24;
    public const string SourceTag = "VAEKU (forcat MIDAS)";

    // ------------------------------------------------------------------ hyrja

    /// <summary>Analizon (ose merr nga kesh-i) të gjitha katet e kolonave me forca; vendos Req.AsLong, NEd, NEdMin.</summary>
    public static void EnsureAll(VkProject p, Urim r)
    {
        r = r.For(p.Info);
        double cover = p.Info.CoverColumn;
        var todo = Columns.Stacks(p, r).SelectMany(s => s.Storeys).Where(st => st.Col.Req is { Forces.Count: > 0 }).ToList();
        if (todo.Count == 0) return;
        // një Requirement mund të jetë i përbashkët për dy elemente (kopje e vjetër): analizohet secili me të vetin
        foreach (var g in todo.GroupBy(st => st.Col.Req!).Where(g => g.Count() > 1))
            foreach (var st in g.Skip(1)) st.Col.Req = st.Col.Req!.Clone(false);
        Parallel.ForEach(todo, st => Ensure(st, r, cover));
    }

    /// <summary>
    /// Seksionet e ndryshuara në plugin (ManualSpec.Section): kthen së pari përmasat origjinale të të gjitha kolonave, pastaj vendos
    /// b × h e reja te katet që përputhen (vetëm kolonat drejtkëndëshe). Idempotent; kthen numrin e kateve të ndryshuara.
    /// </summary>
    public static int ApplySections(VkProject p, ManualFile? manual, Urim r)
    {
        foreach (var c in p.Of(Cat.Column))
            if (c.SrcB > 0 && c.SrcH > 0) { c.B = c.SrcB; c.H = c.SrcH; }
        manual ??= p.Manual;
        if (!manual.Columns.Any(x => x.Section.Length > 0)) return 0;
        int n = 0;
        foreach (var s in Columns.Stacks(p, r.For(p.Info)))
        {
            string grid = s.Where;
            foreach (var st in s.Storeys)
            {
                if (st.Col.Profile is not null) continue;
                var sp = manual.For(Columns.BaseMark(st.Col.Mark), grid, st.BaseName);
                if (sp is not { Section.Length: > 0 } || ManualSpec.ParseSection(sp.Section) is not { } bh) continue;
                if (Math.Abs(bh.B - st.Col.B) < 1 && Math.Abs(bh.H - st.Col.H) < 1) continue;
                if (st.Col.SrcB <= 0) { st.Col.SrcB = st.Col.B; st.Col.SrcH = st.Col.H; }
                st.Col.B = bh.B; st.Col.H = bh.H; n++;
            }
        }
        return n;
    }

    /// <summary>Analiza e një kati (null kur s'ka forca ose prerja është çelik–beton).</summary>
    public static ColumnAnalysisResult? Ensure(Storey st, Urim r, double cover)
    {
        var q = st.Col.Req;
        if (q?.Forces is not { Count: > 0 } || st.Sec.Steel is not null) return null;
        r = r.Of(st.Col);
        string key = Key(st, r, cover);
        if (q.Analysis is { } old && old.Key == key) return old;
        if (q.Cache is null || !q.Cache.TryGetValue(key, out var res)) { res = Run(st.Sec, q.Forces, BuckleHeight(st, r), r, cover); res.Key = key; q.Cache?.TryAdd(key, res); }
        if (q.Source != SourceTag) q.MidasAs = q.AsLong;
        // seksioni që nuk mbahet as me ρ = 8 %: kërkesa mbetet numër (ajo më e madhja që u provua), "nuk kalon" e thotë Fits
        q.AsLong = Math.Round(double.IsFinite(res.AsStrength) ? res.AsStrength : 2 * res.AsMax);
        q.NEd = Math.Round(res.NEd);
        q.NEdMin = Math.Round(res.NEdMin);      // negative = tërheqje në tërmet
        q.Source = SourceTag;
        q.Analysis = res;
        return res;
    }

    /// <summary>Lartësia e lirë e katit (pa trarët/soletën lart), mm.</summary>
    public static double ClearHeight(Storey st) => Math.Max(st.Height - Math.Max(st.SlabDepth, 0), 0.5 * st.Height);

    /// <summary>
    /// Lartësia që shumëzuar me <see cref="Urim.ColumnL0Factor"/> jep l0: lartësia e lirë; kolona me majë të lirë punon si konsol, l0 = 2·l mbi gjithë
    /// lartësinë (EC2 5.8.3.2, fig. 5.7b), sado i vogël të jetë faktori i rregullave.
    /// </summary>
    internal static double BuckleHeight(Storey st, Urim r) => st.Free ? st.Height * Math.Max(1, 2 / Math.Max(r.ColumnL0Factor, 0.1)) : ClearHeight(st);

    static string Key(Storey st, Urim r, double cover)
    {
        var f = st.Col.Req!.Forces!;
        double sum = 0; foreach (var x in f) sum += x.N + 0.37 * x.Mb + 0.71 * x.Mh;
        return string.Join("|", st.Sec.Key, Math.Round(BuckleHeight(st, r)), cover, r.Fck, r.Fyk, r.Class, r.ColumnL0Factor, r.ColumnPhiEf, r.ColumnSway,
            r.RhoMinColumn, r.RhoMaxColumn, f.Count, Math.Round(sum, 3));
    }

    /// <summary>
    /// Shfrytëzimi i prerjes me shufrat e vendosura (≤ 1 kalon) dhe pika qeverisëse; null kur kati s'ka forca.
    /// </summary>
    public static (double U, DesignPoint? P)? Utilization(Storey st, Urim r, double cover, IReadOnlyList<(P2 At, double Dia)> bars)
    {
        r = r.Of(st.Col); var res = Ensure(st, r, cover);
        if (res is null || bars.Count == 0) return null;
        string sig = string.Join(";", bars.Select(b => $"{Math.Round(b.At.X)},{Math.Round(b.At.Y)},{b.Dia}"));
        lock (res.Provided)
            if (res.Provided.TryGetValue(sig, out var hit)) return hit;
        var prep = Prep.Of(st.Sec, BuckleHeight(st, r), r, cover);
        var cases = Cases(st.Col.Req!.Forces!);
        var arr = bars.Select(b => new Bar(b.At, Urim.Area(b.Dia))).ToArray();
        double om = arr.Sum(b => b.A) * prep.M.Fyd / (prep.G.A * prep.M.Fcd);
        var pts = Points(prep, cases, om, r);
        var (u, gov) = Check(prep, arr, pts, exact: true);
        lock (res.Provided) res.Provided[sig] = (u, gov);
        return (u, gov);
    }

    /// <summary>
    /// Shfrytëzimi i prerjes për një pikë (N kN, Mb, Mh kNm) me shufrat e dhëna, pa imperfeksion ose rend të dytë (≤ 1 kalon; 99 kur N
    /// del jashtë kapacitetit aksial).
    /// </summary>
    public static double SectionUtil(Section s, IReadOnlyList<(P2 At, double Dia)> bars, double nKn, double mb, double mh, Urim r)
    {
        var g = Geom.Of(s);
        var pr = new Prep { G = g, M = MatOf(r) };
        var c = Contour(pr, bars.Select(b => new Bar(b.At, Urim.Area(b.Dia))).ToArray(), nKn);
        return c is null ? 99 : Util(c, mb, mh);
    }

    /// <summary>
    /// Shfrytëzimi i një prerjeje muri lw × t me shufrat (u, v, As në mm²) për pikat (N kN, M në rrafsh, Mo jashtë rrafshit, kNm), matur nga qendra e saj.
    /// Muri shtypet sipas gjatësisë derisa bëhet katror: sforcimet varen vetëm nga raportet, kështu konturi i kapacitetit del me të njëjtën saktësi në të dy
    /// drejtimet edhe kur muri është dhjetë herë më i gjatë se i trashë. Kthen shfrytëzimin (≤ 1 kalon) dhe numrin e pikës që e përcakton.
    /// </summary>
    internal static (double U, int At) WallUtil(double lw, double t, IReadOnlyList<(double U, double V, double As)> bars, IReadOnlyList<(double N, double M, double Mo)> pts, Urim r)
    {
        if (pts.Count == 0 || lw <= 0 || t <= 0) return (0, -1); double k = t / lw; var pr = new Prep { G = Geom.Of(Section.Rect(t, t)), M = MatOf(r) }; var arr = bars.Select(b => new Bar(new P2(b.U * k, b.V), b.As * k)).ToArray();
        var at = pts.Select((q, i) => new DesignPoint(i.ToString(), "", q.N * k, q.M * k * k, q.Mo * k, "")).ToList(); var (u, p) = Check(pr, arr, at, exact: true); return (u, p is null ? -1 : int.Parse(p.Combo));
    }

    // ------------------------------------------------------------------ analiza

    public static ColumnAnalysisResult Run(Section sec, IReadOnlyList<ColumnForce> forces, double clear, Urim r, double cover)
    {
        var prep = Prep.Of(sec, clear, r, cover);
        var cases = Cases(forces);
        var res = new ColumnAnalysisResult { L0 = prep.L0, Combos = forces.Select(f => Base(f.Combo)).Distinct().Count() };
        var seis = forces.Where(f => f.Seismic).ToList();
        var nset = seis.Count > 0 ? seis : forces.ToList();
        res.NEd = Math.Max(0, nset.Max(f => f.N));
        res.NEdMin = nset.Min(f => f.N);
        res.NMax = Math.Max(0, forces.Max(f => f.N));
        res.VEdB = forces.Max(f => Math.Abs(f.Vb));
        res.VEdH = forces.Max(f => Math.Abs(f.Vh));
        res.Nu = res.NEd * 1000 / (prep.G.A * r.Fcd);
        res.NuMax = Eurocode.NuMax(r.Class);
        res.LambdaB = prep.L0 / prep.IB; res.LambdaH = prep.L0 / prep.IH;
        res.AsMin = r.RhoMinColumn * prep.G.A;
        res.AsMax = r.RhoMaxColumn * prep.G.A;

        var (asNeed, gov, pts) = Required(prep, cases, r, 2 * res.AsMax);
        res.AsStrength = asNeed;
        res.AsReq = Math.Max(asNeed, res.AsMin);
        res.Governing = gov;
        res.Points = pts;
        (res.LimB, res.LimH) = Limits(prep, cases, Math.Max(asNeed, res.AsMin) * prep.M.Fyd / (prep.G.A * prep.M.Fcd), r);

        var why = new List<string>();
        if (asNeed > res.AsMax + 1) why.Add(double.IsPositiveInfinity(asNeed) ? "MEd/NEd kalojnë kapacitetin edhe me ρ = 8%" : $"As,nev = {asNeed:0} mm² > ρmax·Ac = {res.AsMax:0} mm²");
        if (res.Nu > res.NuMax + 1e-3) why.Add($"νd = {res.Nu:0.00} > {res.NuMax:0.00}");
        res.Fits = why.Count == 0;
        res.Why = string.Join("; ", why);
        if (!res.Fits && sec.IsRect) Suggest(res, sec, forces, cases, clear, r, cover);
        return res;
    }

    /// <summary>As më e vogël (mm²) që shfrytëzimi ≤ 1 me shpërndarjen e referencës; +∞ kur nuk mjafton as hi.</summary>
    static (double As, DesignPoint? Gov, int Pts) Required(Prep prep, List<Case> cases, Urim r, double hi)
    {
        var pos = prep.Ref;
        if (pos.Count == 0) return (0, null, 0);
        (double U, DesignPoint? P, int N) At(double As, bool exact)
        {
            var bars = pos.Select(q => new Bar(q, As / pos.Count)).ToArray();
            double om = As * prep.M.Fyd / (prep.G.A * prep.M.Fcd);
            var pts = Points(prep, cases, om, r);
            var (u, g) = Check(prep, bars, pts, exact);
            return (u, g, pts.Count);
        }
        var z = At(0, false);
        if (z.U <= 1) { var ze = At(0, true); if (ze.U <= 1) return (0, ze.P, ze.N); }
        var top = At(hi, true);
        if (top.U > 1) return (double.PositiveInfinity, top.P, top.N);
        double lo = 0, up = hi;
        for (int k = 0; k < 16 && up - lo > Math.Max(5, 0.005 * up); k++)
        {
            double mid = (lo + up) / 2;
            if (At(mid, false).U <= 1) up = mid; else lo = mid;
        }
        // verifikimi i saktë (konturi në N e pikave qeverisëse)
        for (int k = 0; k < 4; k++)
        {
            var e = At(up, true);
            if (e.U <= 1 + 1e-3) return (up, e.P, e.N);
            up = Math.Min(hi, up * Math.Max(1.02, e.U));
        }
        var last = At(up, true);
        return (last.U <= 1 + 1e-3 ? up : double.PositiveInfinity, last.P, last.N);
    }

    /// <summary>Seksioni drejtkëndësh më i vogël (hapa 5 cm) që mbahet me ρ ≤ 2.5% dhe νd ≤ νmax, me të njëjtat forca.</summary>
    static void Suggest(ColumnAnalysisResult res, Section sec, IReadOnlyList<ColumnForce> forces, List<Case> cases, double clear, Urim r, double cover)
    {
        double b0 = Num.Up(sec.B, 50), h0 = Num.Up(sec.H, 50);
        var cands = new List<(double B, double H)>();
        for (int i = 0; i <= 12; i++)
            for (int j = 0; j <= 12; j++)
                if (i + j > 0) cands.Add((b0 + 50 * i, h0 + 50 * j));
        double nEd = res.NEd;
        int tries = 0;
        foreach (var (b, h) in cands.OrderBy(c => c.B * c.H).ThenBy(c => Math.Abs(c.B - c.H)))
        {
            if (nEd * 1000 / (b * h * r.Fcd) > Eurocode.NuMax(r.Class)) continue;
            if (++tries > 40) break;
            var s = Section.Rect(b, h);
            var prep = Prep.Of(s, clear, r, cover);
            var pos = prep.Ref;
            double As = 0.025 * b * h;
            var bars = pos.Select(q => new Bar(q, As / pos.Count)).ToArray();
            var pts = Points(prep, cases, As * r.Fyd / (b * h * r.Fcd), r);
            if (Check(prep, bars, pts, exact: false).U <= 1)
            {
                res.SuggestB = b; res.SuggestH = h; res.Suggest = $"{Num.Cm(b)}×{Num.Cm(h)}";
                return;
            }
        }
    }

    // ------------------------------------------------------------------ kombinimet dhe pikat

    sealed record Case(string Label, double NI, double NJ, double MbI, double MbJ, double MhI, double MhJ);

    /// <summary>"cLCB5(CBC:max)" → "cLCB5(CBC)".</summary>
    public static string Base(string combo)
    {
        int i = combo.IndexOf(':');
        int j = combo.LastIndexOf(')');
        return i > 0 && j > i ? combo[..i] + combo[j..] : combo;
    }

    static string Var(string combo)
    {
        int i = combo.IndexOf(':');
        int j = combo.LastIndexOf(')');
        return i > 0 && j > i ? combo[(i + 1)..j].ToLowerInvariant() : "";
    }

    static List<Case> Cases(IReadOnlyList<ColumnForce> forces)
    {
        var res = new List<Case>();
        foreach (var g in forces.GroupBy(f => Base(f.Combo)))
        {
            var vars = g.GroupBy(f => Var(f.Combo)).ToDictionary(x => x.Key, x =>
            {
                var i = x.FirstOrDefault(f => f.End == "I") ?? x.First();
                var j = x.FirstOrDefault(f => f.End == "J") ?? i;
                return (I: i, J: j);
            });
            var keys = vars.Keys.OrderBy(k => k).ToList();
            foreach (var vn in keys)
                foreach (var vb in keys)
                    foreach (var vh in keys)
                    {
                        string lab = keys.Count > 1 ? $"{g.Key} [N {vn}, Mb {vb}, Mh {vh}]" : g.Key;
                        res.Add(new Case(lab, vars[vn].I.N, vars[vn].J.N, vars[vb].I.Mb, vars[vb].J.Mb, vars[vh].I.Mh, vars[vh].J.Mh));
                    }
        }
        return res;
    }

    /// <summary>Pikat e projektimit me ω të dhënë (për Kr): çdo kombinim × N i dy skajeve × imperfeksioni sipas b ose h.</summary>
    static List<DesignPoint> Points(Prep pr, List<Case> cases, double omega, Urim r)
    {
        var pts = new List<DesignPoint>(cases.Count * 4);
        foreach (var c in cases)
            foreach (var (n, end) in c.NI == c.NJ ? new[] { (c.NI, "I") } : new[] { (c.NI, "I"), (c.NJ, "J") })
                for (int imp = 0; imp < 2; imp++)
                {
                    var (mb, nb) = Dir(pr, c.MbI, c.MbJ, n, pr.IB, pr.DB, pr.E0B, imp == 0, omega, r);
                    var (mh, nh) = Dir(pr, c.MhI, c.MhJ, n, pr.IH, pr.DH, pr.E0H, imp == 1, omega, r);
                    string note = (imp == 0 ? "ei sipas b" : "ei sipas h") + (nb.Length > 0 ? ", " + nb : "") + (nh.Length > 0 ? ", " + nh : "");
                    pts.Add(new DesignPoint(c.Label, end, n, mb, mh, note));
                }
        return pts;
    }

    /// <summary>MEd në një drejtim (kNm) nga momentet e skajeve, me imperfeksionin dhe rendin e dytë kur kolona është e hollë.</summary>
    static (double M, string Note) Dir(Prep pr, double mI, double mJ, double nKn, double iRad, double d, double e0, bool imp, double omega, Urim r)
    {
        double a = Math.Abs(mI), b = Math.Abs(mJ);
        double mMax = Math.Max(a, b);
        double big = a >= b ? mI : mJ, small = a >= b ? mJ : mI;
        double m01s = mMax < 1e-9 ? mMax : small * Math.Sign(big);          // pozitiv kur të dy skajet tërhiqen në të njëjtën anë
        double rm = mMax < 1e-9 ? 1 : m01s / mMax;
        double n = Math.Max(nKn, 0);
        double ei = imp ? pr.L0 / 400 : 0;                                    // mm
        double m02 = mMax + n * ei / 1000, m01 = m01s + n * ei / 1000;
        double med = m02;
        string note = "";
        double lim = Lim(pr, n, rm, omega, r);
        double lam = pr.L0 / iRad;
        if (n > 0 && lam > lim)
        {
            double nrel = n * 1000 / (pr.G.A * pr.M.Fcd);
            double nu = 1 + omega;
            double kr = Math.Clamp((nu - nrel) / (nu - 0.4), 0, 1);
            double beta = 0.35 + r.Fck / 200 - lam / 150;
            double kphi = Math.Max(1, 1 + beta * r.ColumnPhiEf);
            double eyd = pr.M.Fyd / pr.M.Es;
            double curv = kr * kphi * eyd / (0.45 * d);
            double e2 = curv * pr.L0 * pr.L0 / 10;                            // c = 10 (≈ π²)
            double m2 = n * e2 / 1000;
            double m0e = Math.Max(0.6 * m02 + 0.4 * m01, 0.4 * m02);
            med = Math.Max(m02, Math.Max(m0e + m2, Math.Abs(m01) + 0.5 * m2));
            note = $"e hollë (λ = {lam:0} > {lim:0}), M2 = {m2:0.#} kNm";
        }
        if (imp) med = Math.Max(med, n * e0 / 1000);
        return (med, note);
    }

    /// <summary>λlim = 20·A·B·C/√n (EC2 5.8.3.1), A = 1/(1 + 0.2φef), B = 1.1, C = 1.7 − rm (0.7 te kolonat e lëvizshme).</summary>
    static double Lim(Prep pr, double nKn, double rm, double omega, Urim r)
    {
        double nrel = Math.Max(nKn * 1000 / (pr.G.A * pr.M.Fcd), 1e-6);
        // B = 1.1 (EC2 5.8.3.1(1) kur ω nuk dihet): λlim nuk varet nga hekuri që po kërkohet
        double A = 1 / (1 + 0.2 * r.ColumnPhiEf), B = 1.1;
        double C = r.ColumnSway ? 0.7 : Math.Clamp(1.7 - rm, 0.7, 2.7);
        return 20 * A * B * C / Math.Sqrt(nrel);
    }

    /// <summary>λlim më e vogël ndër kombinimet në secilin drejtim (për t'u treguar).</summary>
    static (double B, double H) Limits(Prep pr, List<Case> cases, double omega, Urim r)
    {
        double lb = double.MaxValue, lh = double.MaxValue;
        foreach (var c in cases)
        {
            double n = Math.Max(Math.Max(c.NI, c.NJ), 0);
            if (n <= 0) continue;
            lb = Math.Min(lb, Lim(pr, n, Rm(c.MbI, c.MbJ), omega, r));
            lh = Math.Min(lh, Lim(pr, n, Rm(c.MhI, c.MhJ), omega, r));
        }
        return (lb == double.MaxValue ? 999 : lb, lh == double.MaxValue ? 999 : lh);
    }

    static double Rm(double mI, double mJ)
    {
        double a = Math.Abs(mI), b = Math.Abs(mJ), m = Math.Max(a, b);
        if (m < 1e-9) return 1;
        double big = a >= b ? mI : mJ, small = a >= b ? mJ : mI;
        return small * Math.Sign(big) / m;
    }

    // ------------------------------------------------------------------ prerja

    readonly record struct Bar(P2 P, double A);

    readonly record struct Mat(double Fcd, double Fyd, double Es, double EpsCu, double EpsC3, double Lam, double Eta);

    static Mat MatOf(Urim r)
    {
        double fck = r.Fck;
        bool hi = fck > 50;
        return new Mat(r.Fcd, r.Fyd, Capacity.Es,
            hi ? (2.6 + 35 * Math.Pow((90 - fck) / 100, 4)) / 1000 : 0.0035,
            hi ? (1.75 + 0.55 * (fck - 50) / 40) / 1000 : 0.00175,
            hi ? 0.8 - (fck - 50) / 400 : 0.8,
            hi ? 1 - (fck - 50) / 200 : 1);
    }

    sealed class Geom
    {
        public P2[] Poly = Array.Empty<P2>();
        public P2[][] Holes = Array.Empty<P2[]>();
        public P2 C;
        public double A;
        /// <summary>∫(x − xc)² dA (krahu sipas b) dhe ∫(y − yc)² dA.</summary>
        public double Ib, Ih;

        public static Geom Of(Section s)
        {
            var g = new Geom();
            var poly = s.Outline.ToArray();
            if (Geo.Area(poly) < 0) Array.Reverse(poly);
            g.Poly = poly;
            g.Holes = s.Holes.Select(h => { var q = h.ToArray(); if (Geo.Area(q) > 0) Array.Reverse(q); return q; }).ToArray();
            double a = 0, sx = 0, sy = 0, ixx = 0, iyy = 0;
            void Acc(P2[] p)
            {
                for (int i = 0; i < p.Length; i++)
                {
                    var q = p[i]; var w = p[(i + 1) % p.Length];
                    double f = q.X * w.Y - w.X * q.Y;
                    a += f / 2; sx += (q.X + w.X) * f / 6; sy += (q.Y + w.Y) * f / 6;
                    ixx += (q.X * q.X + q.X * w.X + w.X * w.X) * f / 12;
                    iyy += (q.Y * q.Y + q.Y * w.Y + w.Y * w.Y) * f / 12;
                }
            }
            Acc(poly);
            foreach (var h in g.Holes) Acc(h);
            g.A = a;
            g.C = new P2(sx / a, sy / a);
            g.Ib = ixx - a * g.C.X * g.C.X;
            g.Ih = iyy - a * g.C.Y * g.C.Y;
            return g;
        }
    }

    sealed class Prep
    {
        public Geom G = null!;
        public Mat M;
        public double L0, IB, IH, DB, DH, E0B, E0H;
        /// <summary>Pozicionet e shufrave të shpërndarjes së referencës.</summary>
        public IReadOnlyList<P2> Ref = Array.Empty<P2>();

        public static Prep Of(Section s, double clear, Urim r, double cover)
        {
            var g = Geom.Of(s);
            var pr = new Prep { G = g, M = MatOf(r) };
            pr.L0 = r.ColumnL0Factor * clear;
            pr.IB = Math.Sqrt(g.Ib / g.A); pr.IH = Math.Sqrt(g.Ih / g.A);
            double hb = g.Poly.Max(q => q.X) - g.Poly.Min(q => q.X), hh = g.Poly.Max(q => q.Y) - g.Poly.Min(q => q.Y);
            double dd = cover + r.StirrupDia + 10;
            pr.DB = Math.Max(hb - dd, 0.6 * hb); pr.DH = Math.Max(hh - dd, 0.6 * hh);
            pr.E0B = Math.Max(hb / 30, 20); pr.E0H = Math.Max(hh / 30, 20);
            try { pr.Ref = SectionDesign.Design(s, r.RhoMinColumn * g.A, cover, r).Pos; }
            catch { pr.Ref = Array.Empty<P2>(); }
            return pr;
        }
    }

    /// <summary>Shfrytëzimi max mbi pikat dhe pika qeverisëse; exact = konturi në N të saktë për 3 pikat më të rënda.</summary>
    static (double U, DesignPoint? P) Check(Prep pr, Bar[] bars, List<DesignPoint> pts, bool exact)
    {
        if (pts.Count == 0) return (0, null);
        double nRef = pr.G.A * pr.M.Fcd / 1000;
        double n0 = pts.Min(p => p.N), n1 = pts.Max(p => p.N);
        int gN = n1 - n0 < 1e-6 ? 1 : Math.Clamp((int)Math.Ceiling((n1 - n0) / (0.08 * nRef)) + 1, 2, 7);
        var grid = new double[gN];
        var cont = new P2[]?[gN];
        for (int i = 0; i < gN; i++)
        {
            grid[i] = gN == 1 ? n0 : n0 + i * (n1 - n0) / (gN - 1);
            cont[i] = Contour(pr, bars, grid[i]);
        }
        var approx = new double[pts.Count];
        var tmp = new P2[K];
        for (int k = 0; k < pts.Count; k++)
        {
            var p = pts[k];
            P2[]? c;
            if (gN == 1) c = cont[0];
            else
            {
                double t = (p.N - n0) / (n1 - n0) * (gN - 1);
                int i = Math.Clamp((int)Math.Floor(t), 0, gN - 2);
                double w = Math.Clamp(t - i, 0, 1);
                var a = cont[i]; var b = cont[i + 1];
                if (a is null || b is null) c = Contour(pr, bars, p.N);
                else { for (int j = 0; j < K; j++) tmp[j] = a[j] * (1 - w) + b[j] * w; c = tmp; }
            }
            approx[k] = c is null ? 99 : Util(c, p.Mb, p.Mh);
        }
        var order = Enumerable.Range(0, pts.Count).OrderByDescending(k => approx[k]).ToList();
        if (!exact) return (approx[order[0]], pts[order[0]]);
        double best = -1; DesignPoint? gov = null;
        foreach (var k in order.Take(3))
        {
            var c = Contour(pr, bars, pts[k].N);
            double u = c is null ? 99 : Util(c, pts[k].Mb, pts[k].Mh);
            if (u > best) { best = u; gov = pts[k]; }
        }
        return (best, gov);
    }

    /// <summary>Shfrytëzimi |MEd| / MRd në drejtimin e (Mb, Mh), max mbi katër kahet (konventa e shenjave nuk ndikon).</summary>
    static double Util(P2[] c, double mb, double mh)
    {
        double len = Math.Sqrt(mb * mb + mh * mh) * 1e6;
        if (len < 1) return 0;
        double u = 0;
        foreach (var (sb, sh) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
        {
            var d = new P2(sb * mb, sh * mh).Unit;
            double cap = Cap(c, d);
            u = Math.Max(u, cap <= 0 ? 99 : len / cap);
        }
        return u;
    }

    /// <summary>Largësia nga origjina te konturi në drejtimin d (Nmm); 0 kur rrezja nuk e pret.</summary>
    static double Cap(P2[] c, P2 d)
    {
        double best = 0;
        for (int i = 0; i < c.Length; i++)
        {
            var p = c[i]; var e = c[(i + 1) % c.Length] - p;
            double den = d.Cross(e);
            if (Math.Abs(den) < 1e-12) continue;
            double t = p.Cross(e) / den, s = -d.Cross(p) / den;
            if (s >= -1e-9 && s <= 1 + 1e-9 && t > best) best = t;
        }
        return best;
    }

    /// <summary>Konturi MRd (Nmm) në shtypjen n (kN) për K drejtime të aksit neutral; null kur n del jashtë kapacitetit aksial.</summary>
    static P2[]? Contour(Prep pr, Bar[] bars, double nKn)
    {
        var res = new P2[K];
        for (int k = 0; k < K; k++)
        {
            double th = 2 * Math.PI * k / K;
            var m = MomentAt(pr.G, bars, new P2(Math.Cos(th), Math.Sin(th)), nKn * 1000, pr.M);
            if (m is null) return null;
            res[k] = m.Value;
        }
        return res;
    }

    static P2? MomentAt(Geom g, Bar[] bars, P2 u, double n, Mat m)
    {
        double tmax = double.MinValue, tmin = double.MaxValue;
        foreach (var q in g.Poly) { double t = q.Dot(u); if (t > tmax) tmax = t; if (t < tmin) tmin = t; }
        double h = tmax - tmin;
        double X(double s) => h * s / (1 - s);
        const double s0 = 1e-7, s1 = 1 - 1e-7;
        if (Eval(g, bars, u, tmax, h, X(s0), m).N > n) return null;
        if (Eval(g, bars, u, tmax, h, X(s1), m).N < n) return null;
        double lo = s0, hi = s1;
        for (int k = 0; k < 32; k++)
        {
            double mid = (lo + hi) / 2;
            if (Eval(g, bars, u, tmax, h, X(mid), m).N < n) lo = mid; else hi = mid;
        }
        return Eval(g, bars, u, tmax, h, X((lo + hi) / 2), m).M;
    }

    /// <summary>N (N) dhe momenti (Nmm, rreth qendrës së rëndesës) për aksin neutral në thellësinë x nga fibra më e shtypur (drejtimi u).</summary>
    static (double N, P2 M) Eval(Geom g, Bar[] bars, P2 u, double tmax, double h, double x, Mat m)
    {
        double blk = Math.Min(m.Lam * x, h), tb = tmax - blk;
        double ac = 0, sx = 0, sy = 0;
        Clip(g.Poly, u, tb, ref ac, ref sx, ref sy);
        foreach (var hole in g.Holes) Clip(hole, u, tb, ref ac, ref sx, ref sy);
        double fc = m.Eta * m.Fcd;
        double n = fc * ac, mx = fc * (sx - ac * g.C.X), my = fc * (sy - ac * g.C.Y);
        double yc = h * (1 - m.EpsC3 / m.EpsCu);                        // pivoti C
        foreach (var b in bars)
        {
            double t = b.P.Dot(u), y = tmax - t;
            double eps = x <= h ? m.EpsCu * (x - y) / x : m.EpsC3 * (x - y) / (x - yc);
            double sig = Math.Clamp(m.Es * eps, -m.Fyd, m.Fyd);
            if (t >= tb) sig -= fc;                                       // betoni i zënë nga shufra
            double f = sig * b.A;
            n += f; mx += f * (b.P.X - g.C.X); my += f * (b.P.Y - g.C.Y);
        }
        return (n, new P2(mx, my));
    }

    /// <summary>Pjesa e poligonit me p·u ≥ tb: shton sipërfaqen (me shenjë: vrimat CW zbresin) dhe momentet e para.</summary>
    static void Clip(P2[] p, P2 u, double tb, ref double area, ref double sx, ref double sy)
    {
        bool has = false; P2 first = default, prev = default;
        double a2 = 0, cx = 0, cy = 0;
        void Emit(P2 q)
        {
            if (!has) { first = prev = q; has = true; return; }
            double f = prev.X * q.Y - q.X * prev.Y;
            a2 += f; cx += (prev.X + q.X) * f; cy += (prev.Y + q.Y) * f;
            prev = q;
        }
        int n = p.Length;
        for (int i = 0; i < n; i++)
        {
            var q = p[i]; var w = p[(i + 1) % n];
            double tq = q.Dot(u) - tb, tw = w.Dot(u) - tb;
            if (tq >= 0) Emit(q);
            if (tq >= 0 != tw >= 0) Emit(q + (w - q) * (tq / (tq - tw)));
        }
        if (!has) return;
        Emit(first);
        area += a2 / 2; sx += cx / 6; sy += cy / 6;
    }
}
