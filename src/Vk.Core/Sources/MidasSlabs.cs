using System.Text.Json.Serialization;
using Vk.Core.Analysis;

namespace Vk.Core.Sources;

/// <summary>Pllakat horizontale të një solete ose radieri te modeli i analizës: numrat, mesi, sipërfaqja dhe boshti lokal i secilës.</summary>
public sealed class SlabPlates
{
    public List<int> Plates { get; set; } = new();
    /// <summary>Mesi i çdo pllake: x, y (mm).</summary>
    public List<double> X { get; set; } = new();
    /// <summary>Sipërfaqja (m²).</summary>
    public List<double> A { get; set; } = new();
    /// <summary>Boshti lokal x i pllakës te MIDAS: nga mesi i anës 1–4 te mesi i anës 2–3, te trekëndëshi nga nyja 1 te 2 (gradë nga X i planit).</summary>
    public List<double> U { get; set; } = new();
    /// <summary>Radieri ose themeli: merr edhe rastet që te katet nuk e përkulin soletën.</summary>
    public bool Base { get; set; }

    public static Dictionary<string, SlabPlates> Of(StructModel m)
    {
        var res = new Dictionary<string, SlabPlates>();
        foreach (var q in m.Plates)
        {
            if (q.Skin || q.Cat == Cat.Wall || q.N.Length < 3) continue; var c = q.N.Select(m.At).ToArray(); if (c.Max(x => x.Z) - c.Min(x => x.Z) > 1) continue;
            if (!res.TryGetValue(q.Elem, out var s)) res[q.Elem] = s = new() { Base = q.N.Any(m.Springs.ContainsKey) }; s.Base |= q.N.Any(m.Springs.ContainsKey);
            var o = c.Aggregate(new P2(0, 0), (a, x) => a + x.XY) * (1.0 / c.Length); s.Plates.Add(q.Id); s.X.Add(Math.Round(o.X, 1)); s.X.Add(Math.Round(o.Y, 1)); s.A.Add(Math.Round(Math.Abs(Geo.Area(c.Select(x => x.XY).ToList())) / 1e6, 4)); s.U.Add(Math.Round(Turn(c), 2));
        }
        return res;
    }
    internal static double Turn(IReadOnlyList<P3> c) { var u = c.Count == 4 ? (c[1] + c[2] - c[0] - c[3]).XY : (c[1] - c[0]).XY; return Math.Atan2(u.Y, u.X) * 180 / Math.PI; }
}

/// <summary>
/// Një nyje brenda soletës me të gjitha pllakat rreth saj, pa tra, mur a kolonë: këtu shihet si i shkruan MIDAS momentet. Forcat e nyjeve të pllakës nuk
/// kanë marrëveshje boshtesh, prandaj momenti i nxjerrë prej tyre provon tabelën e momenteve për metër.
/// </summary>
public sealed class SlabProbe
{
    public int Node { get; set; }
    /// <summary>Pesha vetjake që i takon nyjes (kN); 0 = nyja mbahet nga toka dhe shuma e saj nuk e tregon shenjën.</summary>
    public double W { get; set; }
    public List<int> Plates { get; set; } = new();
    public List<int[]> N { get; set; } = new();
    /// <summary>x, y e nyjeve të çdo pllake (mm).</summary>
    public List<double[]> X { get; set; } = new();
    const int Most = 30;

    public static List<SlabProbe> Of(StructModel m)
    {
        var busy = new HashSet<int>(m.Bars.SelectMany(b => new[] { b.A, b.B }).Concat(m.Rigids.SelectMany(r => r.Slaves.Append(r.Master))).Concat(m.Fixed)); var at = new Dictionary<int, List<StructModel.Plate>>(); var thk = m.Thicknesses.ToDictionary(t => t.Id, t => t.T); var gam = m.Materials.ToDictionary(t => t.Id, t => t.Gamma);
        foreach (var q in m.Plates) foreach (int n in q.N) { if (!at.TryGetValue(n, out var l)) at[n] = l = new(); l.Add(q); }
        var all = new List<(string Elem, SlabProbe P, bool Skew)>();
        foreach (var (n, l) in at)
        {
            if (l.Count < 4 || busy.Contains(n) || l.Any(q => q.Skin || q.Cat == Cat.Wall || q.Elem != l[0].Elem)) continue; var o = m.At(n); double turn = 0; bool flat = true;
            foreach (var q in l)
            {
                int i = Array.IndexOf(q.N, n), k = q.N.Length; P3 a = m.At(q.N[(i + 1) % k]), b = m.At(q.N[(i + k - 1) % k]); flat &= q.N.All(x => Math.Abs(m.At(x).Z - o.Z) < 1); P2 u = (a - o).XY, v = (b - o).XY; turn += Math.Abs(Math.Atan2(u.Cross(v), u.Dot(v)));
            }
            if (!flat || Math.Abs(turn - 2 * Math.PI) > 0.02) continue; bool held = m.Springs.ContainsKey(n);
            var p = new SlabProbe { Node = n, W = held ? 0 : Math.Round(l.Sum(q => q.Area / 1e6 * thk[q.Thk] / 1000 * gam[q.Mat] / q.N.Length), 3) }; bool skew = false;
            foreach (var q in l) { p.Plates.Add(q.Id); p.N.Add(q.N.ToArray()); p.X.Add(q.N.SelectMany(x => { var c = m.At(x); return new[] { Math.Round(c.X, 1), Math.Round(c.Y, 1) }; }).ToArray()); double t = Math.Abs(SlabPlates.Turn(q.N.Select(m.At).ToArray())) % 90; skew |= t > 3 && t < 87; } all.Add((l[0].Elem, p, skew));
        }
        // nga çdo soletë pak, të shpërndara; ato me pllaka të pjerrëta më parë, sepse vetëm ato i dallojnë boshtet lokale nga ato të planit
        var res = new List<SlabProbe>(); var by = all.GroupBy(x => x.Elem).Select(g => { var s = g.Where(x => x.Skew).ToList(); var r = g.Where(x => !x.Skew).ToList(); return Spread(s, 3).Concat(Spread(r, 6)).ToList(); }).ToList();
        for (int i = 0; res.Count < Most && by.Any(l => l.Count > i); i++) foreach (var l in by.Where(l => l.Count > i).Take(Most - res.Count)) res.Add(l[i].P); return res;
        static IEnumerable<T> Spread<T>(List<T> l, int n) => l.Count <= n ? l : Enumerable.Range(0, n).Select(i => l[(int)((i + 0.5) * l.Count / n)]);
    }
}

/// <summary>Momentet e një solete për çdo pllakë dhe rast, te boshtet e planit ose të pllakës (<see cref="U"/>); + = tërheqje poshtë.</summary>
public sealed class SlabMoments
{
    /// <summary>Mxx, Myy, Mxy për çdo pllakë; te spektri pa shenjë.</summary>
    public const int Comp = 3;
    /// <summary>Vlerat ruhen si numra të plotë: 1 = 0.01 kNm/m.</summary>
    public const double Unit = 0.01;
    public double[] X { get; set; } = Array.Empty<double>();
    public double[] A { get; set; } = Array.Empty<double>();
    public double[] U { get; set; } = Array.Empty<double>();
    public bool Base { get; set; }
    /// <summary>Për çdo rast (radha e <see cref="MidasForces.Cases"/>); bosh = rasti nuk e përkul soletën dhe nuk u mor.</summary>
    public List<int[]> F { get; set; } = new();
    [JsonIgnore] public int Count => A.Length;
    internal bool Sound(int cases) => X.Length == 2 * Count && U.Length == Count && F.Count == cases && F.All(a => a.Length == 0 || a.Length == Comp * Count);
}

public sealed partial class MidasForces
{
    /// <summary>Momentet e soletave dhe të radierit, sipas elementit; bosh kur nuk u morën.</summary>
    public Dictionary<string, SlabMoments> Slabs { get; set; } = new();

    /// <summary>Si i shkruan MIDAS momentet për metër, i gjetur nga forcat e nyjeve: boshtet (lokale ose të planit), cili është Mxx dhe shenjat.</summary>
    internal sealed record SlabWay(bool Local, bool Swap, int Bend, int Twist, double Error)
    {
        public (double X, double Y, double T) Of(double x, double y, double t) => (Bend * (Swap ? y : x), Bend * (Swap ? x : y), Twist * t);
    }

    /// <summary>
    /// Momenti mesatar i pllakës nga forcat e nyjeve të saj, me punën virtuale të një përkuljeje të njëtrajtshme: Σ F·δu = A·(M : κ). Vlen për çdo element pllake
    /// që e jep saktë përkuljen e njëtrajtshme, pa ditur si i quan programi boshtet. Kthen Mxx, Myy, Mxy te boshtet e planit (kNm/m, + = tërheqje poshtë).
    /// </summary>
    internal static (double X, double Y, double T) Mean(double[] x, double[][] f)
    {
        int k = f.Length; double cx = 0, cy = 0, a = 0; for (int i = 0; i < k; i++) { cx += x[2 * i] / k; cy += x[2 * i + 1] / k; int j = (i + 1) % k; a += (x[2 * i] * x[2 * j + 1] - x[2 * j] * x[2 * i + 1]) / 2e6; }
        a = Math.Abs(a); double mx = 0, my = 0, mt = 0; if (a <= 0) return default;
        for (int i = 0; i < k; i++) { double u = (x[2 * i] - cx) / 1000, v = (x[2 * i + 1] - cy) / 1000, fz = f[i][0], rx = f[i][1], ry = f[i][2]; mx += fz * u * u / 2 - ry * u; my += fz * v * v / 2 + rx * v; mt += (fz * u * v + rx * u - ry * v) / 2; }
        return (mx / a, my / a, mt / a);
    }
    /// <summary>Tensori i momenteve te boshtet e kthyera me <paramref name="deg"/> gradë.</summary>
    internal static (double X, double Y, double T) Turned((double X, double Y, double T) m, double deg)
    {
        if (deg == 0) return m; double a = deg * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a); return (m.X * c * c + m.Y * s * s + 2 * m.T * c * s, m.X * s * s + m.Y * c * c - 2 * m.T * c * s, (m.Y - m.X) * c * s + m.T * (c * c - s * s));
    }
    /// <summary>Mënyra që i përputhet më mirë provave: boshtet lokale me shenjën + poshtë provohen të parat.</summary>
    internal static SlabWay Way(List<((double X, double Y, double T) True, (double X, double Y, double T) Table, double U)> l)
    {
        double all = l.Sum(q => Sq(q.True)); SlabWay? best = null; static double Sq((double X, double Y, double T) v) => v.X * v.X + v.Y * v.Y + 2 * v.T * v.T;
        foreach (bool local in new[] { true, false }) foreach (bool swap in new[] { false, true }) foreach (int b in new[] { 1, -1 }) foreach (int t in new[] { 1, -1 })
                    { var w = new SlabWay(local, swap, b, t, 0); double e = 0; foreach (var (tr, tb, u) in l) { var g = Turned(tr, local ? u : 0); var h = w.Of(tb.X, tb.Y, tb.T); e += Sq((g.X - h.X, g.Y - h.Y, g.T - h.T)); } e = all > 0 ? Math.Sqrt(e / all) : 1; if (best is null || e < best.Error - 1e-6) best = w with { Error = e }; }
        return best!;
    }

    /// <summary>
    /// Momentet për metër në mes të çdo pllake të soletave dhe radierit (PLATEFORCEUL). Para tyre merret një mostër e vogël me forcat e nyjeve: prej saj dalin
    /// boshtet dhe shenjat e tabelës, që asnjë moment të mos lexohet mbrapsht. Kur mostra nuk përputhet, soletat mbeten me llogaritjen e programit.
    /// </summary>
    static async Task SlabForces(HttpClient http, MidasForces res, MidasMap map, string[] labels, Dictionary<string, int> no, IProgress<MidasProgress>? progress, CancellationToken ct)
    {
        int g1 = res.Cases.IndexOf("G1"); if (map.Slabs.Count == 0 || g1 < 0) { if (map.OldSlabs) res.Notes.Add("Momentet e soletave nuk u morën: modeli u dërgua me një version të mëparshëm të programit. Dërgoje përsëri te hapi 5."); progress?.Report(new(SlabsStep, 1, 1)); return; }
        var ids = map.Slabs.Values.SelectMany(s => s.Plates).Order().ToList(); int done = 0; progress?.Report(new(SlabsStep, 0, ids.Count));
        try
        {
            // ---- mostra: forcat e nyjeve kundrejt tabelës për metër te pesha vetjake
            var one = new[] { labels[g1] }; var probe = map.Probes.SelectMany(q => q.Plates).Distinct().Order().ToList(); if (probe.Count == 0) throw new InvalidOperationException("soletat nuk kanë asnjë nyje të lirë ku të provohet tabela e momenteve"); var node = new Dictionary<(int, int), double[]>(); var unit = new Dictionary<int, (double, double, double)>(); Row? first = null, mean = null;
            foreach (var row in await Table(http, "PLATEFORCEG", probe, one, false, ct)) if ((first ??= row) is not null && no.TryGetValue(Flat(row.Text("LOAD")), out int c) && c == g1) node[((int)row.Num("ELEM", "ELEMENT"), (int)row.Num("NODE"))] = new[] { row.Num("FZ"), row.Num("MX"), row.Num("MY") };
            bool slim = true; async Task<List<Row>> Unit(IReadOnlyCollection<int> part, IReadOnlyCollection<string> ask)
            {
                // vetëm kolonat që duhen; kur MIDAS nuk e pranon zgjedhjen, e gjithë tabela
                if (slim) { try { var r = await Table(http, "PLATEFORCEUL", part, ask, false, ct, columns: SlabColumns); if (r.Count > 0 && r[0].Head.ContainsKey("MXY")) return r; } catch (Exception ex) when (Soft(ex, ct)) { } slim = false; }
                return await Table(http, "PLATEFORCEUL", part, ask, false, ct);
            }
            static bool Mid(Row row) => row.Text("NODE").StartsWith("C", StringComparison.OrdinalIgnoreCase);
            foreach (var row in await Unit(probe, one)) if ((mean ??= row) is not null && Mid(row)) unit[(int)row.Num("ELEM", "ELEMENT")] = (row.Num("MXX"), row.Num("MYY"), row.Num("MXY"));
            // shenja e forcave: te nyja e lirë shuma e pllakave është ngarkesa e saj, poshtë kur forcat veprojnë mbi pllakat; te radieri i vetëm vlen ajo e mureve
            double sum = 0, own = 0; foreach (var q in map.Probes.Where(q => q.W > 0)) { own += q.W; foreach (int e in q.Plates) sum += node.TryGetValue((e, q.Node), out var v) ? v[0] : 0; }
            double sg = own > 0 && Math.Abs(sum) > 0.3 * own ? -Math.Sign(sum) : res.Walls.Count > 0 ? res.WallSign : 1; var fit = new List<((double, double, double), (double, double, double), double)>(); var seen = new HashSet<int>();
            foreach (var q in map.Probes) for (int i = 0; i < q.Plates.Count; i++)
                {
                    int e = q.Plates[i]; if (!seen.Add(e) || !unit.TryGetValue(e, out var tb)) continue; var f = q.N[i].Select(n => node.GetValueOrDefault((e, n))).ToArray(); if (f.Any(v => v is null)) continue;
                    fit.Add((Mean(q.X[i], f.Select(v => v!.Select(z => z * sg).ToArray()).ToArray()), tb, SlabPlates.Turn(Enumerable.Range(0, q.X[i].Length / 2).Select(k => new P3(q.X[i][2 * k], q.X[i][2 * k + 1], 0)).ToList())));
                }
            if (fit.Count < Math.Max(4, probe.Count / 2)) throw new InvalidOperationException($"mostra nuk u mor e plotë ({fit.Count} nga {probe.Count} pllaka){(fit.Count > 0 ? "" : $"; PLATEFORCEG: {first?.Seen ?? "asnjë rresht"}; PLATEFORCEUL: {mean?.Seen ?? "asnjë rresht"}")}");
            var way = Way(fit); if (way.Error > 0.2) throw new InvalidOperationException($"momentet për metër nuk përputhen me forcat e nyjeve te pesha vetjake (ndryshimi {100 * way.Error:0}%)"); res.SlabNote = $"{(way.Local ? "boshtet e pllakës" : "boshtet e planit")}{(way.Swap ? ", Mxx rreth x" : "")}{(way.Bend < 0 ? ", + sipër" : "")}{(way.Twist * way.Bend < 0 ? ", Mxy e kundërt" : "")}; ndryshimi nga forcat e nyjeve {100 * way.Error:0.#}% te {fit.Count} pllaka";
            // ---- të gjitha pllakat: katet pa shtytjen e dheut (rri në rrafshin e tyre), radieri me çdo rast
            bool Bends(int c, bool foot) => res.Combos.Any(x => x.F[c] != 0) && (foot || res.Types[c] != "EP"); var at = new Dictionary<int, (SlabMoments M, int K)>(); int need = 0, got = 0; mean = null;
            foreach (var (id, s) in map.Slabs)
            {
                var m = res.Slabs[id] = new() { X = s.X.ToArray(), A = s.A.ToArray(), U = way.Local ? s.U.ToArray() : new double[s.U.Count], Base = s.Base, F = res.Cases.Select((_, c) => Bends(c, s.Base) ? new int[SlabMoments.Comp * s.Plates.Count] : Array.Empty<int>()).ToList() };
                for (int i = 0; i < s.Plates.Count; i++) at[s.Plates[i]] = (m, SlabMoments.Comp * i); need += s.Plates.Count * m.F.Count(a => a.Length > 0);
            }
            foreach (var g in map.Slabs.GroupBy(s => s.Value.Base))
            {
                var ask = labels.Where((_, c) => Bends(c, g.Key)).ToArray(); if (ask.Length == 0) continue;
                foreach (var part in g.SelectMany(s => s.Value.Plates).Order().Chunk(2 * Chunk))
                {
                    foreach (var row in await Unit(part, ask))
                    {
                        mean ??= row; if (!Mid(row) || !no.TryGetValue(Flat(row.Text("LOAD")), out int c) || !at.TryGetValue((int)row.Num("ELEM", "ELEMENT"), out var a) || a.M.F[c].Length == 0) continue; var v = way.Of(row.Num("MXX"), row.Num("MYY"), row.Num("MXY")); got++;
                        if (res.Types[c] == "RS") v = (Math.Abs(v.X), Math.Abs(v.Y), Math.Abs(v.T)); var f = a.M.F[c]; f[a.K] = (int)Math.Round(v.X / SlabMoments.Unit); f[a.K + 1] = (int)Math.Round(v.Y / SlabMoments.Unit); f[a.K + 2] = (int)Math.Round(v.T / SlabMoments.Unit);
                    }
                    done += part.Length; progress?.Report(new(SlabsStep, done, ids.Count));
                }
            }
            if (got < need) throw Partial("PLATEFORCEUL", got, need, mean);
        }
        catch (Exception ex) when (Soft(ex, ct)) { res.Slabs.Clear(); res.SlabNote = ""; res.Notes.Add("Momentet e soletave nuk u morën: " + ex.GetBaseException().Message + ". Soletat dhe radieri mbeten me llogaritjen e programit."); progress?.Report(new(SlabsStep, 0, ids.Count, "nuk u morën")); }
    }
    static readonly string[] SlabColumns = { "Elem", "Load", "Node", "Mxx", "Myy", "Mxy" };
    /// <summary>Si u lexuan momentet e soletave (boshtet, shenjat dhe sa përputhen me forcat e nyjeve); bosh = nuk u morën.</summary>
    public string SlabNote { get; set; } = "";
}
