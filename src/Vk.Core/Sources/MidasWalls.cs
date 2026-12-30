using System.Text.Json;
using System.Text.Json.Serialization;
using Vk.Core.Analysis;

namespace Vk.Core.Sources;

/// <summary>
/// Një prerje horizontale e murit te modeli i analizës: pllakat një pas një që e prekin, pa hapje mes tyre. Këmba e copës merret nga pllakat sipër
/// prerjes, koka nga ato poshtë saj.
/// </summary>
public sealed class WallCut
{
    /// <summary>Kuota (mm).</summary>
    public double Z { get; set; }
    /// <summary>true: koka e copës; false: këmba e saj.</summary>
    public bool Top { get; set; }
    public List<int> Plates { get; set; } = new();
    /// <summary>Dy nyje për çdo pllakë, sipas gjatësisë së murit.</summary>
    public List<int> Nodes { get; set; } = new();
    /// <summary>Vendi i tyre në plan: x0, y0, x1, y1 për çdo pllakë (mm).</summary>
    public List<double> X { get; set; } = new();

    /// <summary>Prerjet e çdo muri: këmba dhe koka e çdo cope me të njëjtën gjatësi (nga dyshemeja te koka e derës, sipër saj, pranë dritares).</summary>
    public static Dictionary<string, List<WallCut>> Of(StructModel m)
    {
        var res = new Dictionary<string, List<WallCut>>();
        foreach (var g in m.Plates.Where(q => q.Cat == Cat.Wall && q.N.Length == 4).GroupBy(q => q.Elem))
        {
            // çdo rresht pllakash: copat e pandërprera, të njohura nga nyjet që kanë bashkë (radha e pllakave është ajo e aksit)
            var rows = g.GroupBy(q => (B: Math.Round(m.At(q.N[0]).Z), T: Math.Round(m.At(q.N[3]).Z))).OrderBy(x => x.Key.B).Select(x =>
            {
                var runs = new List<List<StructModel.Plate>>(); foreach (var q in x) { if (runs.Count > 0 && runs[^1][^1].N[1] == q.N[0]) runs[^1].Add(q); else runs.Add(new() { q }); }
                return (x.Key.B, x.Key.T, Runs: runs);
            }).ToList();
            var l = res[g.Key] = new(); string Sig(List<StructModel.Plate> r) { P3 a = m.At(r[0].N[0]), b = m.At(r[^1].N[1]); return $"{Num.K(a.X, 1)},{Num.K(a.Y, 1)},{Num.K(b.X, 1)},{Num.K(b.Y, 1)}"; }
            void Put(List<StructModel.Plate> r, double z, bool top)
            {
                var c = new WallCut { Z = z, Top = top }; foreach (var q in r) { int a = top ? q.N[3] : q.N[0], b = top ? q.N[2] : q.N[1]; c.Plates.Add(q.Id); c.Nodes.Add(a); c.Nodes.Add(b); foreach (int n in new[] { a, b }) { var p = m.At(n); c.X.Add(Math.Round(p.X, 1)); c.X.Add(Math.Round(p.Y, 1)); } } l.Add(c);
            }
            for (int i = 0; i < rows.Count; i++)
                foreach (var run in rows[i].Runs)
                {
                    string s = Sig(run); bool Same(int j) => j >= 0 && j < rows.Count && (j < i ? Math.Abs(rows[j].T - rows[i].B) < 1 : Math.Abs(rows[j].B - rows[i].T) < 1) && rows[j].Runs.Any(o => Sig(o) == s);
                    if (!Same(i - 1)) Put(run, rows[i].B, false); if (!Same(i + 1)) Put(run, rows[i].T, true);
                }
        }
        return res;
    }
}

/// <summary>
/// Forcat e nyjeve te një prerje e murit, siç i jep MIDAS për çdo pllakë (PLATEFORCEG), të kthyera te boshtet e murit. Tërmeti i spektrit është pa shenjë,
/// prandaj ruhen vlerat e çdo nyjeje, jo shuma: shuma e vlerave absolute do ta rriste momentin disa herë.
/// </summary>
public sealed class WallForces
{
    /// <summary>
    /// Për çdo nyje: Fz (lart), Fs (sipas murit), moment rreth aksit të murit (jashtë rrafshit) dhe rreth normales së tij (në rrafsh); kN, kNm. Te spektri
    /// e katërta është forca normale e gjithë pllakës, pa shenjë (0 kur MIDAS nuk e dha).
    /// </summary>
    public const int Comp = 4;
    public double Z { get; set; }
    public bool Top { get; set; }
    /// <summary>x0, y0, x1, y1 për çdo pllakë (mm), si te <see cref="WallCut.X"/>.</summary>
    public double[] X { get; set; } = Array.Empty<double>();
    /// <summary>Për çdo rast (radha e <see cref="MidasForces.Cases"/>): <see cref="Comp"/> vlera për çdo nyje, dy nyje për pllakë.</summary>
    public List<double[]> F { get; set; } = new();
    [JsonIgnore] public int Plates => X.Length / 4;
    internal bool Sound(int cases) => X.Length % 4 == 0 && F.Count == cases && F.All(a => a.Length == Plates * 2 * Comp);
}

public sealed partial class MidasForces
{
    /// <summary>Forcat e mureve te prerjet e tyre, sipas elementit; bosh kur modeli u dërgua ose u mor me një version që nuk i kërkonte.</summary>
    public Dictionary<string, List<WallForces>> Walls { get; set; } = new();

    /// <summary>
    /// +1 kur te MIDAS forca pozitive e nyjes shtyn pllakën lart, −1 kur e kundërta. Lexohet nga pesha vetjake, që e shtyp murin: këmba e çdo cope
    /// duhet të dalë e shtypur.
    /// </summary>
    [JsonIgnore] public double WallSign => _wallSign ??= Up();
    double? _wallSign;
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, object> _memo = new();
    /// <summary>Vlerat që llogariten herën e parë që pyeten: para punës paralele, që dy fije të mos i shkruajnë njëkohësisht.</summary>
    internal void Warm() { _ = WallSign; _ = Mixes; }
    /// <summary>Rezultati i një llogaritjeje mbi këto forca, i ruajtur sipas shenjës së saj: plani i murit kërkohet nga detajuesi, kontrolli dhe çdo fletë.</summary>
    internal T Memo<T>(string key, Func<T> of) where T : class { if (_memo.TryGetValue(key, out var v)) return (T)v; if (_memo.Count > 20000) _memo.Clear(); var x = of(); _memo[key] = x; return x; }
    double Up()
    {
        int g = Cases.IndexOf("G1"); if (g < 0) return 1; double sum = 0; foreach (var c in Walls.Values.SelectMany(l => l)) for (int i = 0; i < c.F[g].Length; i += WallForces.Comp) sum += (c.Top ? -1 : 1) * c.F[g][i]; return sum < 0 ? -1 : 1;
    }

    /// <summary>
    /// Prerja dhe forca normale e çdo pllake nga spektri, prej forcave për metër në mes të saj. Shuma e vlerave absolute të nyjeve e rrit prerjen deri në dy
    /// herë te copat e shkurtra pranë dyerve, sepse dy nyjet kanë edhe një çift që mbyllet vetë; Fxy dhe Fyy e pllakës e japin shumën të saktë. Që boshtet e
    /// pllakave janë ato që priten, shihet te pesha vetjake: aty shuma e nyjeve njihet me shenjë. Pa këtë tabelë mbeten shumat e nyjeve, në anën e sigurt.
    /// </summary>
    static async Task PlateSums(HttpClient http, MidasForces res, MidasMap map, string[] labels, Dictionary<string, int> no, CancellationToken ct)
    {
        int g = res.Cases.IndexOf("G1"); var ask = labels.Where((_, i) => res.Types[i] == "RS" || i == g).ToArray(); int rs = ask.Length - (g < 0 ? 0 : 1); if (rs == 0) return; var at = new Dictionary<int, List<Slot>>(); void Put(int plate, Slot s) { if (!at.TryGetValue(plate, out var to)) at[plate] = to = new(); to.Add(s); }
        foreach (var (id, l) in map.Cuts) for (int q = 0; q < l.Count; q++) for (int i = 0; i < l[q].Plates.Count; i++) { var x = l[q].X; Put(l[q].Plates[i], new(res.Walls[id][q].F, 2 * i * WallForces.Comp, 0, 0, Math.Sqrt(Math.Pow(x[4 * i + 2] - x[4 * i], 2) + Math.Pow(x[4 * i + 3] - x[4 * i + 1], 2)) / 1000, false)); }
        foreach (var (id, l) in map.Lintels) for (int q = 0; q < l.Count; q++) for (int i = 0; i < l[q].Plates.Count; i++) Put(l[q].Plates[i], new(res.Lintels[id][q].F, 2 * i * LintelForces.Comp, 0, 0, Math.Abs(l[q].H[2 * i + 1] - l[q].H[2 * i]) / 1000, true));
        var got = new Dictionary<(int Plate, int Case), (double N, double V, double X)>(); string? why = null; Row? one = null;
        try
        {
            foreach (var part in at.Keys.Order().Chunk(Chunk))
                foreach (var row in await Table(http, "PLATEFORCEUL", part, ask, false, ct))
                    if ((one ??= row) is not null && row.Text("NODE").StartsWith("C", StringComparison.OrdinalIgnoreCase) && no.TryGetValue(Flat(row.Text("LOAD")), out int c)) got[((int)row.Num("ELEM", "ELEMENT"), c)] = (Math.Abs(row.Num("FYY")), Math.Abs(row.Num("FXY")), Math.Abs(row.Num("FXX")));
            if (got.Count < at.Count * ask.Length) why = Partial("PLATEFORCEUL", got.Count, at.Count * ask.Length, one).Message;
            else if (g >= 0)
            {
                double n = 0, n0 = 0; foreach (var (plate, l) in at) if (!l[0].Up) { var (f, k, _, _, w, _) = l[0]; n += got[(plate, g)].N * w; n0 += Math.Abs(f[g][k] + f[g][k + WallForces.Comp]); }
                if (Math.Abs(n - n0) > 0.15 * n0 + 1) why = $"te pesha vetjake forcat për metër japin {n:0} kN, nyjet {n0:0} kN";
            }
        }
        catch (Exception ex) when (Soft(ex, ct)) { why = "tabela e forcave për metër nuk u mor: " + ex.GetBaseException().Message.TrimEnd('.'); }
        if (why is not null) { res.Notes.Add($"Muret: prerja nga tërmeti mblidhet nga forcat e nyjeve ({why}); te copat e shkurtra pranë dyerve del më e madhe se e vërteta."); return; }
        foreach (var ((plate, c), (n, v, x)) in got) if (c != g && at.TryGetValue(plate, out var l)) foreach (var (f, k, _, _, w, up) in l) { f[c][k + 1] = f[c][k + WallForces.Comp + 1] = R(v * w / 2); f[c][k + 3] = f[c][k + WallForces.Comp + 3] = R(Math.Max(1e-3, (up ? x : n) * w)); }
    }

    /// <summary>Forcat e pllakave të mureve te prerjet e hartës; pa to muret mbeten me rregullat dhe vlerësimin e programit.</summary>
    static async Task PlateForces(HttpClient http, MidasForces res, MidasMap map, string[] labels, Dictionary<string, int> no, IProgress<MidasProgress>? progress, CancellationToken ct)
    {
        if (map.Cuts.Count == 0) { if (map.OldWalls) res.Notes.Add("Forcat e mureve nuk u morën: modeli u dërgua me një version të mëparshëm të programit. Dërgoje përsëri te hapi 5."); progress?.Report(new(WallsStep, 1, 1)); return; }
        var at = new Dictionary<(int Plate, int Node), List<Slot>>(); void Put(int plate, int node, Slot s) { if (!at.TryGetValue((plate, node), out var to)) at[(plate, node)] = to = new(1); to.Add(s); }
        foreach (var (id, l) in map.Cuts)
            foreach (var c in l)
            {
                var w = new WallForces { Z = c.Z, Top = c.Top, X = c.X.ToArray(), F = res.Cases.Select(_ => new double[c.Nodes.Count * WallForces.Comp]).ToList() }; if (!res.Walls.TryGetValue(id, out var to)) res.Walls[id] = to = new(); to.Add(w);
                for (int i = 0; i < c.Plates.Count; i++) { var s = new P2(c.X[4 * i + 2] - c.X[4 * i], c.X[4 * i + 3] - c.X[4 * i + 1]).Unit; for (int k = 0; k < 2; k++) Put(c.Plates[i], c.Nodes[2 * i + k], new(w.F, (2 * i + k) * WallForces.Comp, s.X, s.Y, 0, false)); }
            }
        foreach (var (id, l) in map.Lintels)
            foreach (var c in l)
            {
                var w = new LintelForces { Z = c.Z, X = c.X.ToArray(), Left = c.Left, Line = c.Line, H = c.H.ToArray(), F = res.Cases.Select(_ => new double[c.Nodes.Count * LintelForces.Comp]).ToList() }; if (!res.Lintels.TryGetValue(id, out var to)) res.Lintels[id] = to = new(); to.Add(w);
                var s = new P2(c.X[2] - c.X[0], c.X[3] - c.X[1]).Unit; for (int i = 0; i < c.Nodes.Count; i++) Put(c.Plates[i / 2], c.Nodes[i], new(w.F, i * LintelForces.Comp, s.X, s.Y, 0, true));
            }
        var ids = at.Keys.Select(k => k.Plate).Distinct().Order().ToList(); int done = 0, got = 0; Row? one = null; progress?.Report(new(WallsStep, 0, ids.Count));
        try
        {
            foreach (var part in ids.Chunk(Chunk))
            {
                foreach (var row in await Table(http, "PLATEFORCEG", part, labels, false, ct))
                {
                    one ??= row; if (!no.TryGetValue(Flat(row.Text("LOAD")), out int c) || !at.TryGetValue(((int)row.Num("ELEM", "ELEMENT"), (int)row.Num("NODE")), out var all)) continue;
                    double fx = row.Num("FX"), fy = row.Num("FY"), fz = row.Num("FZ"), mx = row.Num("MX"), my = row.Num("MY"), mz = row.Num("MZ"); got++; bool rs = res.Types[c] == "RS";
                    foreach (var a in all)
                    {
                    var v = a.F[c];
                    // faqja e arkitrës: normalja e prerjes është boshti i murit, prerja është vertikale
                    if (a.Up) { if (rs) (v[a.K], v[a.K + 1], v[a.K + 2]) = (R(Math.Abs(fx * a.Sx) + Math.Abs(fy * a.Sy)), R(Math.Abs(fz)), R(Math.Abs(mx * a.Sy) + Math.Abs(my * a.Sx))); else (v[a.K], v[a.K + 1], v[a.K + 2], v[a.K + 3]) = (R(fx * a.Sx + fy * a.Sy), R(fz), R(mz), R(mx * a.Sy - my * a.Sx)); continue; }
                    v[a.K] = R(fz);
                    // spektri nuk ka shenjë: komponentët mblidhen me vlerë absolute; momenti rreth normales mbyllet brenda pllakës dhe nuk numërohet
                    if (rs) { v[a.K] = Math.Abs(v[a.K]); v[a.K + 1] = R(Math.Abs(fx * a.Sx) + Math.Abs(fy * a.Sy)); v[a.K + 2] = R(Math.Abs(mx * a.Sx) + Math.Abs(my * a.Sy)); }
                    else { v[a.K + 1] = R(fx * a.Sx + fy * a.Sy); v[a.K + 2] = R(mx * a.Sx + my * a.Sy); v[a.K + 3] = R(mx * a.Sy - my * a.Sx); }
                    }
                }
                done += part.Length; progress?.Report(new(WallsStep, done, ids.Count));
            }
            if (got < at.Count * res.Cases.Count) throw Partial("PLATEFORCEG", got, at.Count * res.Cases.Count, one);
            await PlateSums(http, res, map, labels, no, ct);
        }
        catch (Exception ex) when (Soft(ex, ct)) { res.Walls.Clear(); res.Lintels.Clear(); res.Notes.Add("Forcat e mureve nuk u morën: " + ex.GetBaseException().Message); progress?.Report(new(WallsStep, 0, ids.Count, "nuk u morën")); }
    }
}
