using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;

namespace Vk.Core.Analysis;

/// <summary>
/// Momentet e projektimit të një solete ose radieri nga MIDAS: për çdo pllakë mbështjellësja e kombinimeve, me momentin e përdredhjes të shtuar sipas
/// Wood-Armer (EC2 F.1), te drejtimet e hekurit. Majat e analizës mesatarizohen në një gjerësi, dhe te mbështetja vlera çohet deri te faqja e saj.
/// Plani tip përfaqëson disa kate: çdo kat ka fushën e vet dhe vlen më e madhja.
/// </summary>
internal sealed class SlabDemand
{
    /// <summary>Një pllakë te një rresht hekuri: vendi pingul me hekurin dhe larg nga dy faqet e mbështetjeve (mm).</summary>
    public readonly record struct Spot(int I, double T, double S, double A, double B);

    /// <summary>Fusha e një kati.</summary>
    public sealed class Field
    {
        public string Id { get; init; } = "";
        public P2[] C { get; init; } = Array.Empty<P2>();
        /// <summary>Brinja e barazvlershme e çdo pllake (mm).</summary>
        public double[] Side { get; init; } = Array.Empty<double>();
        public double[] U { get; init; } = Array.Empty<double>();
        /// <summary>Për çdo kombinim: pjesa me shenjë dhe ajo e tërmetit (±), tre komponentë për pllakë te boshtet e saj.</summary>
        public List<(double[] G, double[]? E)> Mix { get; init; } = new();
        readonly System.Collections.Concurrent.ConcurrentDictionary<(int, bool), double[]> _need = new();

        /// <summary>
        /// Momenti që duhet mbajtur nga hekuri në drejtimin <paramref name="w"/> (kNm/m, ≥ 0), poshtë ose sipër, për çdo pllakë: Wood-Armer me hekur në
        /// <paramref name="w"/> dhe pingul me të. Tërmeti merret me shenjën më të keqe të çdo komponenti.
        /// </summary>
        public double[] Need(P2 w, bool bottom)
        {
            double deg = Math.Atan2(w.Y, w.X) * 180 / Math.PI; return _need.GetOrAdd(((int)Math.Round(((deg % 180 + 180) % 180) * 10) % 1800, bottom), _ =>
            {
                var res = new double[C.Length]; double sg = bottom ? 1 : -1;
                for (int i = 0; i < C.Length; i++)
                {
                    double a = (deg - U[i]) * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a), cc = c * c, ss = s * s, cs = c * s, most = 0; int k = 3 * i;
                    foreach (var (g, e) in Mix)
                    {
                        double x = g[k], y = g[k + 1], t = g[k + 2], mw = sg * (x * cc + y * ss + 2 * t * cs), mn = sg * (x * ss + y * cc - 2 * t * cs), mt = Math.Abs((y - x) * cs + t * (cc - ss));
                        if (e is not null) { double ex = e[k], ey = e[k + 1], et = e[k + 2], p = Math.Abs(cs); mw += ex * cc + ey * ss + 2 * et * p; mn += ex * ss + ey * cc + 2 * et * p; mt += (ex + ey) * p + et * Math.Abs(cc - ss); }
                        // kur pingul nuk ka tërheqje, përdredhja e shton këtu vetëm m²/|mn|
                        double m = mn < 0 && mt < -mn ? mw + mt * mt / -mn : mw + mt; if (m > most) most = m;
                    }
                    res[i] = most;
                }
                return res;
            });
        }
    }

    public List<Field> Fields { get; } = new();

    /// <summary>Fushat e soletës dhe të njëjtave në katet që përfaqëson plani; null kur analiza nuk i ka.</summary>
    /// <param name="serve">Vetëm kombinimi pothuajse i përhershëm (plasaritja).</param>
    public static SlabDemand? Of(VkProject p, PlanSheet.Floor fl, PlanSheet.SlabEl s, Urim r, bool serve = false)
    {
        if (p.Results is not { Slabs.Count: > 0 } f || s.Id.Length == 0) return null; var quasi = serve ? f.Mixed("SGJP").TakeLast(1).ToList() : null; if (quasi is { Count: 0 }) return null; var second = new ForceDesign.Second(p, f); var res = new SlabDemand(); var o = Geo.Centroid(s.Outer);
        foreach (var id in Checks.SlabChecks.Same(p, fl, s))
        {
            if (!f.Slabs.TryGetValue(id, out var m) || m.Count == 0) continue; var el = p.Elements.FirstOrDefault(e => e.Id == id); double z = el is { Outline.Count: > 2 } ? el.Outline.Max(q => q.Z) : s.Z; var shift = el is { Outline.Count: > 2 } && id != s.Id ? o - Geo.Centroid(el.Outline.Select(q => q.XY).ToList()) : default; if (shift.Len < 60) shift = default;
            // themeli i përbashkët i disa kolonave e mureve: pjesa e tërmetit × γRd (EC8 4.4.2.6(8)), përveçse kur sjellja është gati elastike
            var mix = quasi ?? second.Slab(z); double over = m.Base && r.SpectrumQ > 1.5 ? Math.Max(1, r.RaftOver) : 1; string key = $"soletë|{id}|{shift.X:0},{shift.Y:0}|{over}|{string.Join(";", mix.Select(x => $"{string.Join(",", x.Static)}/{string.Join(",", x.Quake)}"))}";
            res.Fields.Add(f.Memo(key, () =>
            {
                var l = new List<(double[], double[]?)>(); int n = SlabMoments.Comp * m.Count;
                foreach (var x in mix)
                {
                    var g = new double[n]; double[]? e = null; for (int c = 0; c < m.F.Count; c++) { var a = m.F[c]; if (a.Length == 0) continue; double u = x.Static[c] * SlabMoments.Unit, q = x.Quake[c] * SlabMoments.Unit * over; if (u != 0) for (int i = 0; i < n; i++) g[i] += u * a[i]; if (q != 0) { e ??= new double[n]; for (int i = 0; i < n; i++) e[i] += Math.Abs(q * a[i]); } }
                    l.Add((g, e));
                }
                return new Field { Id = id, C = Enumerable.Range(0, m.Count).Select(i => new P2(m.X[2 * i], m.X[2 * i + 1]) + shift).ToArray(), Side = m.A.Select(a => 1000 * Math.Sqrt(Math.Max(1e-6, a))).ToArray(), U = m.U, Mix = l };
            }));
        }
        return res.Fields.Count > 0 ? res : null;
    }

    /// <summary>Sa hyn pllaka te brezi me gjerësi <paramref name="wide"/> rreth <paramref name="t"/> (mm).</summary>
    static double Over(double at, double side, double t, double wide) => Math.Max(0, Math.Min(at + side / 2, t + wide / 2) - Math.Max(at - side / 2, t - wide / 2));

    /// <summary>
    /// Më e madhja e mesatareve në gjerësinë <paramref name="wide"/>, pingul me hekurin: çdo pllakë me fqinjët e rreshtit të saj. Hekuri i një brezi e ndan
    /// momentin mes shufrave, prandaj maja e një pllake të vetme nuk vendos.
    /// </summary>
    public static double Most(Field f, double[] m, IReadOnlyList<Spot> on, double wide)
    {
        if (on.Count == 0) return 0; const double G = 500; var grid = on.ToLookup(q => ((int)Math.Floor(q.S / G), (int)Math.Floor(q.T / G))); double best = 0; int reach = (int)Math.Ceiling((wide / 2 + 500) / G);
        foreach (var q in on)
        {
            if (m[q.I] <= 0) continue; double half = 0.45 * f.Side[q.I], sum = 0, w = 0; int si = (int)Math.Floor(q.S / G), ti = (int)Math.Floor(q.T / G);
            for (int a = si - 1; a <= si + 1; a++) for (int b = ti - reach; b <= ti + reach; b++) foreach (var x in grid[(a, b)])
                    { if (Math.Abs(x.S - q.S) > half) continue; double o = Over(x.T, f.Side[x.I], q.T, wide); sum += o * m[x.I]; w += o; }
            if (w > 0) best = Math.Max(best, sum / w);
        }
        return best;
    }

    /// <summary>
    /// Momenti te faqja e mbështetjes, mesatare në gjerësinë <paramref name="wide"/> përgjatë saj: vlerat e pllakave të para (deri 1 m) zgjaten me vijë të
    /// drejtë deri te faqja, sepse mesi i pllakës së parë rri rreth 10–25 cm larg saj.
    /// </summary>
    /// <param name="near">Pllakat dhe largësia e secilës nga faqja (mm).</param>
    /// <param name="only">Vetëm brezi rreth kësaj pike (kolona); null = brezi lëviz përgjatë mbështetjes.</param>
    public static double AtFace(Field f, double[] m, IReadOnlyList<(int I, double T, double D)> near, double wide, double? only = null)
    {
        var on = near.Where(q => q.D is > -100 and < 1000).OrderBy(q => q.T).ToList(); if (on.Count == 0) return 0; double best = 0; int lo = 0;
        foreach (double t in only is { } one ? new[] { one } : on.Select(q => q.T).Distinct().ToArray())
        {
            while (lo < on.Count && on[lo].T < t - wide / 2 - 600) lo++; double w = 0, sd = 0, sm = 0, sdd = 0, sdm = 0, d0 = double.MaxValue; var row = new List<(double W, double D, double M)>();
            for (int i = lo; i < on.Count && on[i].T <= t + wide / 2 + 600; i++) { double o = Over(on[i].T, f.Side[on[i].I], t, wide); if (o <= 0) continue; double d = Math.Max(0, on[i].D), v = m[on[i].I]; row.Add((o, d, v)); w += o; sd += o * d; sm += o * v; sdd += o * d * d; sdm += o * d * v; d0 = Math.Min(d0, d); }
            if (w <= 0) continue; var first = row.Where(x => x.D < d0 + 200).ToList(); double m1 = first.Sum(x => x.W * x.M) / first.Sum(x => x.W), det = w * sdd - sd * sd, face = m1; if (det > 1e4 * w * w) face = (sm * sdd - sd * sdm) / det; best = Math.Max(best, Math.Clamp(face, m1, 1.5 * m1));
        }
        return best;
    }
}

/// <summary>Momentet e një paneli nga MIDAS (kNm/m), të njëjtat vende si ato të llogaritjes së programit.</summary>
public sealed class SlabFe
{
    /// <summary>Hapësira: më i madhi poshtë në gjithë panelin (te radieri sipër, ku tërhiqet faqja e sipërme).</summary>
    public double[] Span { get; } = new double[2];
    /// <summary>Te faqja e mbështetjeve ku ka shtesa.</summary>
    public double[,] Sup { get; } = new double[2, 2];
    /// <summary>Faqja tjetër jashtë zonave të shtesave: e mban rrjeta vetë.</summary>
    public double[] Mesh { get; } = new double[2];
    /// <summary>Sa kate përfaqëson dhe te cili doli më i madhi.</summary>
    public int Floors { get; set; }
}
