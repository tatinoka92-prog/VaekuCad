using System.Net;
using System.Text;
using System.Text.Json;

namespace Vk.Core.Sources;

/// <summary>Forcat e një kolone ose trari siç i jep MIDAS, për çdo rast ngarkese veç (kN, kNm, boshtet lokale të shufrës).</summary>
public sealed class MemberForces
{
    /// <summary>Sa vlera ka një skaj shufre: N (tërheqja pozitive), Vy, Vz, T, My, Mz.</summary>
    public const int Comp = 6;
    /// <summary>Vendi i çdo skaji nga P1 (mm; te kolona lartësia), dy vlera për shufër.</summary>
    public double[] S { get; set; } = Array.Empty<double>();
    /// <summary>Për çdo rast (radha e <see cref="MidasForces.Cases"/>): <see cref="Comp"/> vlera për çdo skaj të <see cref="S"/>.</summary>
    public List<double[]> F { get; set; } = new();
    /// <summary>Kolona: zhvendosja (mm) dx, dy, dz e nyjes së poshtme dhe të sipërme për çdo rast; null kur nuk u mor.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public List<double[]>? D { get; set; }
}

/// <summary>Një formë lëkundjeje: perioda (s) dhe masa modale (%) sipas X dhe Y.</summary>
public sealed record MidasMode(int No, double T, double MassX, double MassY);

/// <summary>Ekuilibri i një rasti: ngarkesa që dërgoi programi dhe reaksionet që dha MIDAS (kN: X, Y, Z). Me shenja të kundërta, shuma del zero.</summary>
public sealed record MidasBalance(string Case, double[] Load, double[] Got)
{
    /// <summary>Kufiri: 0.5 % e ngarkesës, por jo nën 1 kN.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool Ok => Load.Length == 3 && Got.Length == 3 && Enumerable.Range(0, 3).All(i => Math.Abs(Load[i] + Got[i]) <= Math.Max(1, 0.005 * Math.Sqrt(Load.Sum(v => v * v))));
}

/// <summary>A është projekti ende ai që u analizua: elementet e ndryshuara, sa u fshinë, ngarkesat ose rregullat, dhe vetë modeli që do të dilte sot.</summary>
/// <param name="Known">Rezultatet dinë me çfarë u bënë; ato të versioneve të mëparshme nuk e dinë.</param>
public sealed record MidasStale(bool Known, IReadOnlyList<string> Changed, int Gone, bool Loads, bool Model)
{
    public bool Same => Changed.Count == 0 && Gone == 0 && !Loads && !Model;
    /// <summary>Bosh kur forcat janë të këtij projekti.</summary>
    public string Text => !Known ? "nuk dihet nëse modeli ndryshoi pas analizës: forcat u morën me një version të mëparshëm të programit" : Same ? "" : "modeli ndryshoi pas analizës – ridërgo te MIDAS (" + string.Join(", ", new[]
        { Changed.Count > 0 ? $"{Changed.Count} {(Changed.Count == 1 ? "element i ndryshuar ose i ri" : "elemente të ndryshuara ose të reja")}" : "", Gone > 0 ? $"{Gone} {(Gone == 1 ? "i fshirë" : "të fshira")}" : "", Loads ? "ngarkesat ose rregullat e modelit" : "", Changed.Count + Gone == 0 && !Loads ? "modeli që del sot nuk është ai i analizuar" : "" }.Where(x => x.Length > 0)) + ")";
}

/// <summary>
/// Rezultatet e analizës (midas_forcat.json te dosja e projektit, edhe brenda .vaeku). Merren për çdo rast ngarkese veç dhe kombinohen këtu:
/// spektri i reagimit nuk ka shenjë, prandaj N, My dhe Mz të tërmetit duhen provuar me të gjitha shenjat, jo me ato që jep një kombinim i gatshëm.
/// </summary>
public sealed partial class MidasForces
{
    public const string FileName = "midas_forcat.json";

    /// <summary>Kur u morën forcat dhe cilit dërgim i përkasin (<see cref="MidasMap.When"/>).</summary>
    public DateTime When { get; set; }
    public DateTime Sent { get; set; }
    public List<string> Cases { get; set; } = new();
    /// <summary>Tipi i çdo rasti; RS dhe E janë pa shenjë (tërmeti).</summary>
    public List<string> Types { get; set; } = new();
    /// <summary>Kombinimet e dërguara: emri, lloji (SGJK, SGJP, SIZ) dhe faktori i çdo rasti.</summary>
    public List<ComboRow> Combos { get; set; } = new();
    public Dictionary<string, MemberForces> Members { get; set; } = new();
    public List<MidasMode> Modes { get; set; } = new();
    /// <summary>Kontrolli i analizës: për çdo rast statik reaksionet e MIDAS-it duhet të mbajnë saktësisht ngarkesën e dërguar. Bosh = nuk u mor.</summary>
    public List<MidasBalance> Balance { get; set; } = new();
    /// <summary>Reaksioni vertikal i çdo pilote për çdo rast (kN, lart = pilota shtypet); tërmeti pa shenjë. Bosh = modeli nuk ka pilota ose nuk u morën.</summary>
    public Dictionary<string, double[]> Piles { get; set; } = new();
    /// <summary>Faktorët e përdredhjes rastësore TX dhe TY te kombinimet (<see cref="Twist"/>); 1 = siç u dërgua.</summary>
    public double TwistX { get; set; } = 1;
    public double TwistY { get; set; } = 1;
    public double Q { get; set; } = 1;
    public double GammaI { get; set; } = 1;
    /// <summary>Pesha sizmike e çdo kati të modelit (kuota mm, kN) dhe forca prerëse në bazë sipas X dhe Y nga masat modale (kN); bosh = nuk dihen.</summary>
    public List<double[]> Tiers { get; set; } = new();
    public double[] Shear { get; set; } = Array.Empty<double>();
    /// <summary>Drejtimi X i tërmetit (gradë nga X i planit). Zhvendosjet dhe masat modale këtu janë tashmë sipas tij dhe pingul me të.</summary>
    public double Axis { get; set; }
    public List<string> Notes { get; set; } = new();
    /// <summary>Me çfarë u bë analiza (<see cref="MidasMap.Shapes"/>, <see cref="MidasMap.Basis"/>, <see cref="MidasMap.Print"/>); bosh te skedarët e vjetër.</summary>
    public Dictionary<string, string> Shapes { get; set; } = new();
    public string Basis { get; set; } = "";
    public string Print { get; set; } = "";

    /// <summary>Çfarë ndryshoi te projekti pas analizës. Me <paramref name="now"/> krahasohet edhe vetë modeli, jo vetëm të dhënat e tij.</summary>
    public MidasStale Since(VkProject p, Rules.Urim r, Analysis.StructModel? now = null)
    {
        if (Shapes.Count == 0 || Basis.Length == 0) return new(false, Array.Empty<string>(), 0, false, false); var (ch, gone, loads) = MidasMap.Since(Shapes, Basis, p, r);
        return new(true, ch, gone, loads, now is not null && Print.Length > 0 && Print != MidasMap.PrintOf(now));
    }
    void Based(MidasMap m) { Shapes = new(m.Shapes); Basis = m.Basis; Print = m.Print; }

    public sealed record ComboRow(string Name, string Kind, double[] F);

    /// <summary>Një kombinim gati për llogaritje: pjesa me shenjë dhe pjesa e tërmetit, që merret me ±.</summary>
    public sealed record Mix(string Name, bool Seismic, double[] Static, double[] Quake)
    {
        public (double G, double E) At(MemberForces m, int end, int comp)
        {
            double g = 0, e = 0; int k = end * MemberForces.Comp + comp; for (int i = 0; i < m.F.Count; i++) { if (Static[i] != 0) g += Static[i] * m.F[i][k]; if (Quake[i] != 0) e += Math.Abs(Quake[i] * m.F[i][k]); } return (g, e);
        }
        /// <summary>Zhvendosja e një skaji të kolonës (mm), e njëjta ndarje.</summary>
        public double Move(MemberForces m, int axis) { double e = 0; if (m.D is { } d) for (int i = 0; i < d.Count; i++) if (Quake[i] != 0) e += Math.Abs(Quake[i]) * Math.Abs(d[i][3 + axis] - d[i][axis]); return e; }
    }

    /// <summary>Rreshtat e gatshëm të çdo kolone dhe analizat e bëra me to: ndahen mes kopjeve të projektit.</summary>
    [System.Text.Json.Serialization.JsonIgnore] internal System.Collections.Concurrent.ConcurrentDictionary<string, List<Rules.ColumnForce>> ColumnRows { get; } = new();
    [System.Text.Json.Serialization.JsonIgnore] internal System.Collections.Concurrent.ConcurrentDictionary<string, List<Rules.FootAct>> FootRows { get; } = new();
    [System.Text.Json.Serialization.JsonIgnore] internal System.Collections.Concurrent.ConcurrentDictionary<string, System.Collections.Concurrent.ConcurrentDictionary<string, Rules.ColumnAnalysisResult>> ColumnRuns { get; } = new();
    [System.Text.Json.Serialization.JsonIgnore] List<Mix>? _mix;
    /// <summary>Kombinimet e gjendjes së fundit: ato të zakonshme dhe tërmeti, ku tetë kombinimet me shenja të ndryshme bëhen një.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public List<Mix> Mixes => _mix ??= Mixed("SGJK", "SIZ");
    public List<Mix> Mixed(params string[] kinds)
    {
        var res = new List<Mix>(); var seen = new HashSet<string>(); bool Free(int i) => Types[i] is "RS" or "E";
        foreach (var c in Combos.Where(c => kinds.Contains(c.Kind)))
        {
            var s = c.F.Select((f, i) => Free(i) ? 0 : f).ToArray(); var q = c.F.Select((f, i) => Free(i) ? Math.Abs(f) : 0).ToArray(); if (!seen.Add(string.Join(";", s.Concat(q).Select(v => Math.Round(v, 4))))) continue; bool e = q.Any(v => v > 0); string name = c.Name;
            if (e && Cases.IndexOf("EX") is >= 0 and var x && Cases.IndexOf("EY") is >= 0 and var y) name = q[x] >= q[y] ? $"SIZ EX + {Num.F(q[y])}·EY" : $"SIZ {Num.F(q[x])}·EX + EY"; res.Add(new(name, e, s, q));
        }
        return res;
    }

    public static MidasForces? Load(string? dir)
    {
        try { return Read(dir is null ? null : Path.Combine(dir, FileName)); } catch (JsonException) { return null; }
    }

    /// <summary>Forcat e skedarit; null = nuk ka. Skedari i prishur ose i paplotë jep gabim: pa to elementet do të armoheshin pa e thënë kush.</summary>
    public static MidasForces? Read(string? file)
    {
        if (file is null || !File.Exists(file)) return null;
        MidasForces? r; bool ok; try { r = JsonSerializer.Deserialize<MidasForces>(File.ReadAllText(file), Opt); ok = r is not null && r.Sound; } catch (NullReferenceException) { r = null; ok = false; }
        if (!ok) throw new JsonException("forcat nuk janë të plota: një element pa rreshtat e të gjitha rasteve");
        if (!r!.Real) throw new JsonException("forcat nuk janë numra të vërtetë: një pjesë e modelit te MIDAS lëvizte lirisht");
        // skedarët e mëparshëm nuk e dinë me çfarë u bënë: i merr nga harta e të njëjtit dërgim pranë tyre
        if (r!.Basis.Length == 0 && MidasMap.Load(Path.GetDirectoryName(file)) is { } m && Math.Abs((m.When - r.Sent).TotalSeconds) < 1) r.Based(m); return r;
    }

    /// <summary>Skedari është i plotë: çdo element ka një rresht për çdo rast.</summary>
    bool Sound => Types.Count == Cases.Count && Combos.All(c => c.F.Length == Cases.Count) && Members.Values.All(m => m.F.Count == Cases.Count && m.F.All(a => a.Length == m.S.Length * MemberForces.Comp) && (m.D is null || m.D.Count == Cases.Count && m.D.All(a => a.Length == 6))) && Walls.Values.All(l => l.All(w => w.Sound(Cases.Count))) && Lintels.Values.All(l => l.All(w => w.Sound(Cases.Count))) && Slabs.Values.All(s => s.Sound(Cases.Count)) && Piles.Values.All(a => a.Length == Cases.Count);

    static readonly JsonSerializerOptions Opt = new(VkJson.Options) { WriteIndented = false };
    public void Save(string dir) => SafeFile.Write(Path.Combine(dir, FileName), JsonSerializer.Serialize(this, Opt));

    // ================================================================= marrja

    public const string Look = "Modeli te MIDAS", Forces = "Forcat e kolonave dhe trarëve", WallsStep = "Forcat e mureve", SlabsStep = "Momentet e soletave", Moves = "Zhvendosjet", Modal = "Periodat dhe masat", Hold = "Reaksionet dhe ngarkesat";
    public static readonly string[] Steps = { Look, Forces, WallsStep, SlabsStep, Moves, Modal, Hold };
    const int Chunk = 200;

    /// <summary>
    /// Merr rezultatet nga modeli i hapur te MIDAS. Vetëm lexon. Modeli duhet të jetë ai që u dërgua nga ky projekt: numri i nyjeve dhe i
    /// elementeve krahasohet para se të merret ndonjë forcë.
    /// </summary>
    public static async Task<MidasForces> PullAsync(string key, string? baseUrl, MidasMap map, IProgress<MidasProgress>? progress = null, HttpMessageHandler? handler = null, CancellationToken ct = default)
    {
        progress?.Report(new(Look, 0, 1)); var open = await MidasSend.LookAsync(key, baseUrl, handler, ct);
        if (open.State != MidasSource.LinkState.Ok) throw new InvalidOperationException(open.Text);
        if (!map.CanPull) throw new InvalidOperationException("Modeli u dërgua me një version të vjetër të programit: dërgoje përsëri te hapi 5.");
        string name = map.File.Length > 0 ? map.File[(map.File.LastIndexOfAny(new[] { '\\', '/' }) + 1)..] : "modelin e dërguar";
        if (open.Nodes != map.Nodes || open.Elements != map.Elements)
            throw new InvalidOperationException((open.Nodes + open.Elements == 0 ? "Te MIDAS është hapur një dokument bosh." : $"Te MIDAS është hapur një model tjetër: {open.Nodes} nyje dhe {open.Elements} elemente, ndërsa ky projekt dërgoi {map.Nodes} dhe {map.Elements}.") + $" Hap {name} (File → Open) dhe provo përsëri.");
        progress?.Report(new(Look, 1, 1));

        var res = new MidasForces { When = DateTime.Now, Sent = map.When, Cases = map.Cases.Keys.ToList(), Types = map.Cases.Values.ToList(), Q = map.Q, GammaI = map.GammaI, Axis = map.Axis }; res.Based(map);
        foreach (var (n, k) in map.Combos) if (map.Factors.TryGetValue(n, out var f)) res.Combos.Add(new(n, k, res.Cases.Select(c => f.GetValueOrDefault(c)).ToArray()));
        using var http = MidasSource.Client(key, baseUrl, TimeSpan.FromMinutes(10), handler);
        var bars = new Dictionary<int, (string Elem, int At, bool Back)>(); var back = map.Back.ToHashSet();
        foreach (var (id, l) in map.Bars)
        {
            if (!map.At.TryGetValue(id, out var at) || at.Count != 2 * l.Count) continue; res.Members[id] = new() { S = at.ToArray(), F = res.Cases.Select(_ => new double[at.Count * MemberForces.Comp]).ToList() }; for (int i = 0; i < l.Count; i++) bars[l[i]] = (id, i, back.Contains(l[i]));
        }
        if (bars.Count == 0) throw new InvalidOperationException("Modeli i dërguar nuk ka kolona ose trarë.");

        // si i quan MIDAS rastet te tabelat: pyetet me një element, pa emra. Rasti statik kërkohet si "G1(ST)", por kthehet "G1"
        var labels = res.Cases.Select((c, i) => $"{c}({(res.Types[i] == "RS" ? "RS" : "ST")})").ToArray(); var probe = await Table(http, "BEAMFORCE", new[] { bars.Keys.Min() }, null, true, ct, quiet: true);
        foreach (var row in probe) { string l = row.Text("LOAD"); int i = l.LastIndexOf('('); if (i > 0 && res.Cases.IndexOf(l[..i].Trim()) is >= 0 and var k && l.IndexOf(':', i) < 0) labels[k] = l; }
        var no = new Dictionary<string, int>(); for (int i = 0; i < labels.Length; i++) { no.TryAdd(Flat(labels[i]), i); no.TryAdd(Flat(res.Cases[i]), i); }

        var ids = bars.Keys.OrderBy(i => i).ToList(); int done = 0; progress?.Report(new(Forces, 0, ids.Count)); var got = new int[res.Cases.Count];
        foreach (var part in ids.Chunk(Chunk))
        {
            foreach (var row in await Table(http, "BEAMFORCE", part, labels, true, ct))
            {
                if (!no.TryGetValue(Flat(row.Text("LOAD")), out int c) || !bars.TryGetValue((int)row.Num("ELEM", "ELEMENT"), out var b)) continue; string pt = row.Text("PART").ToUpperInvariant(); bool j = pt.Contains('J'); if (!j && !pt.Contains('I')) continue;
                var m = res.Members[b.Elem]; int k = (2 * b.At + (j != b.Back ? 1 : 0)) * MemberForces.Comp; var v = m.F[c]; v[k] = R(row.Num("AXIAL")); v[k + 1] = R(row.Num("SHEARY")); v[k + 2] = R(row.Num("SHEARZ")); v[k + 3] = R(row.Num("TORSION")); v[k + 4] = R(row.Num("MOMENTY")); v[k + 5] = R(row.Num("MOMENTZ")); got[c]++;
            }
            done += part.Length; progress?.Report(new(Forces, done, ids.Count));
        }
        var miss = res.Cases.Where((_, i) => got[i] < 2 * ids.Count).ToList();
        if (miss.Count == res.Cases.Count) throw new InvalidOperationException("Modeli te MIDAS nuk ka ende rezultate: nise analizën (F5) dhe provo përsëri.");
        if (miss.Count > 0) throw new InvalidOperationException($"MIDAS nuk i dha të plota rezultatet e {(miss.Count == 1 ? "rastit" : "rasteve")} {string.Join(", ", miss)}: përsërite analizën (F5) dhe provo përsëri. Asnjë forcë nuk u ndryshua te projekti.");

        if (!res.Real) throw new InvalidOperationException(Free("Forcat nga MIDAS nuk janë numra të vërtetë"));
        await PlateForces(http, res, map, labels, no, progress, ct); await SlabForces(http, res, map, labels, no, progress, ct); await Displacements(http, res, map, labels, no, progress, ct); await Eigen(http, res, map, progress, ct);
        if (res.Modes.Select(m => m.T).DefaultIfEmpty(0).Max() is > MaxPeriod and var slow) throw new InvalidOperationException(Free($"Perioda e parë doli {slow:0} s")); Turn(res); Twist(res, map); BaseShear(res, map); await Reactions(http, res, map, labels, no, progress, ct); await PileLoads(http, res, map, labels, no, ct); return res;
    }

    /// <summary>Asnjë ndërtesë nuk lëkundet kaq ngadalë (s): një pjesë e modelit nuk mbahet nga asgjë.</summary>
    const double MaxPeriod = 20;
    static string Free(string what) => what + ": një pjesë e strukturës rrotullohet ose lëviz lirisht, prandaj analiza nuk vlen. Shiko vërejtjet te hapi 4 (Modeli analitik), lidhe pjesën dhe dërgoje përsëri. Asnjë forcë nuk u ndryshua te projekti.";
    /// <summary>Çdo forcë është numër i fundëm.</summary>
    bool Real => Members.Values.All(m => m.F.All(a => a.All(double.IsFinite)));

    static double R(double v) => Math.Round(v, Math.Abs(v) >= 100 ? 1 : 2);
    static string Flat(string s) => s.Replace(" ", "").ToUpperInvariant();

    /// <summary>Zhvendosjet e nyjeve të kolonave nga tërmeti; pa to projekti punon, mungon vetëm kontrolli i zhvendosjes së katit.</summary>
    static async Task Displacements(HttpClient http, MidasForces res, MidasMap map, string[] labels, Dictionary<string, int> no, IProgress<MidasProgress>? progress, CancellationToken ct)
    {
        var quake = Enumerable.Range(0, res.Cases.Count).Where(i => res.Types[i] is "RS" or "E").ToList(); var at = new Dictionary<int, List<(MemberForces M, int K)>>(); if (quake.Count == 0) return;
        foreach (var (id, e) in map.Ends) if (res.Members.TryGetValue(id, out var m) && e.Length == 2) for (int k = 0; k < 2; k++) { if (!at.TryGetValue(e[k], out var l)) at[e[k]] = l = new(); l.Add((m, 3 * k)); }
        var ids = at.Keys.OrderBy(i => i).ToList(); int done = 0, got = 0; Row? one = null; progress?.Report(new(Moves, 0, ids.Count));
        try
        {
            foreach (var part in ids.Chunk(Chunk))
            {
                foreach (var row in await Table(http, "DISPLACEMENTG", part, quake.Select(i => labels[i]).ToList(), false, ct))
                    if ((one ??= row) is not null && no.TryGetValue(Flat(row.Text("LOAD")), out int c) && at.TryGetValue((int)row.Num("NODE"), out var l))
                    { got++; foreach (var (m, k) in l) { m.D ??= res.Cases.Select(_ => new double[6]).ToList(); m.D[c][k] = Math.Round(row.Num("DX") * 1000, 3); m.D[c][k + 1] = Math.Round(row.Num("DY") * 1000, 3); m.D[c][k + 2] = Math.Round(row.Num("DZ") * 1000, 3); } }
                done += part.Length; progress?.Report(new(Moves, done, ids.Count));
            }
            if (got < ids.Count * quake.Count) throw Partial("DISPLACEMENTG", got, ids.Count * quake.Count, one);
        }
        catch (Exception ex) when (Soft(ex, ct)) { foreach (var m in res.Members.Values) m.D = null; res.Notes.Add("Zhvendosjet e kateve nuk u morën: " + ex.GetBaseException().Message); progress?.Report(new(Moves, 0, ids.Count, "nuk u morën")); }
    }

    /// <summary>Periodat dhe masat modale. Emrat e kolonave të kësaj tabele nuk janë të dokumentuar plotësisht: çfarë nuk njihet lihet bosh.</summary>
    static async Task Eigen(HttpClient http, MidasForces res, MidasMap map, IProgress<MidasProgress>? progress, CancellationToken ct)
    {
        if (!res.Types.Contains("RS")) return; progress?.Report(new(Modal, 0, 1));
        try
        {
            int node = map.Ends.Values.Select(e => e[^1]).DefaultIfEmpty(1).Max(); var arg = Arg("EIGENVALUEMODE", new[] { node }, null, false); arg["COMPONENTS"] = new[] { "Node", "Mode", "UX", "UY", "UZ", "RX", "RY", "RZ" }; arg["MODES"] = Enumerable.Range(1, 60).Select(i => $"Mode {i}").ToArray();
            using var doc = JsonDocument.Parse(await Post(http, arg, ct)); var t = new Dictionary<int, double>(); var mx = new Dictionary<int, double>(); var my = new Dictionary<int, double>();
            foreach (var top in doc.RootElement.EnumerateObject())
                if (MidasSource.Prop(top.Value, "SUB_TABLES") is { ValueKind: JsonValueKind.Array } subs)
                    foreach (var one in subs.EnumerateArray()) foreach (var sub in one.EnumerateObject())
                    {
                        string n = Flat(sub.Name); if (MidasSource.Prop(sub.Value, "HEAD") is not { ValueKind: JsonValueKind.Array } h || MidasSource.Prop(sub.Value, "DATA") is not { ValueKind: JsonValueKind.Array } d) continue;
                        var head = h.EnumerateArray().Select(x => Flat(x.ToString())).ToList(); int im = head.FindIndex(x => x.StartsWith("MODE")); if (im < 0) continue;
                        void Into(Dictionary<int, double> to, int col) { if (col < 0) return; foreach (var row in d.EnumerateArray()) { var c = row.EnumerateArray().ToList(); if (Math.Max(im, col) < c.Count && (int)MidasSource.Cell(c[im]) is > 0 and var no) to[no] = MidasSource.Cell(c[col]); } }
                        if (n.StartsWith("EIGENVALUEANALYSIS")) Into(t, head.FindIndex(x => x.StartsWith("PERIOD")));
                        // te tabela e masave në përqindje kolona e parë TRAN-X është masa, e dyta shuma
                        else if (n.StartsWith("MODALPARTICIPATIONMASSESPRINTOUT") && (n.EndsWith("(1)") || n == "MODALPARTICIPATIONMASSESPRINTOUT") && mx.Count == 0) { Into(mx, head.FindIndex(x => x.StartsWith("TRAN-X") || x.StartsWith("TRANX"))); Into(my, head.FindIndex(x => x.StartsWith("TRAN-Y") || x.StartsWith("TRANY"))); }
                    }
            foreach (var (no, p) in t.OrderBy(x => x.Key)) if (p > 0) res.Modes.Add(new(no, p, mx.GetValueOrDefault(no), my.GetValueOrDefault(no)));
            if (res.Modes.Count == 0) throw new InvalidOperationException("tabela nuk u kuptua"); if (mx.Count == 0) res.Notes.Add("Masat modale nuk u lexuan: shihi te MIDAS (Results → Vibration Mode Shapes)."); progress?.Report(new(Modal, 1, 1));
        }
        catch (Exception ex) when (Soft(ex, ct)) { res.Notes.Add("Periodat nuk u morën: " + ex.GetBaseException().Message); progress?.Report(new(Modal, 0, 1, "nuk u morën")); }
    }

    /// <summary>
    /// MIDAS i jep zhvendosjet dhe masat modale sipas X dhe Y të planit; kur akset e godinës janë të kthyera, këtu kalojnë te drejtimet e tërmetit. Rastet statike kthehen
    /// saktë. Vlerat e spektrit janë pa shenjë: sipas drejtimit që lëkund merret kufiri i sipërm |u|·cos + |v|·sin (i saktë kur kati shkon drejt), pingul ajo që mbetet nga
    /// √(u² + v²). Masat: një formë me masa X dhe Y shkon te ±atan √(Y/X); merret shenja më afër akseve të godinës.
    /// </summary>
    internal static void Turn(MidasForces res)
    {
        if (res.Axis == 0) return; double a = res.Axis * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a), ac = Math.Abs(c), sn = Math.Abs(s);
        foreach (var m in res.Members.Values) if (m.D is { } d) for (int i = 0; i < d.Count; i++) for (int k = 0; k < 6; k += 3)
                {
                    double x = d[i][k], y = d[i][k + 1]; if (res.Types[i] != "RS") { (x, y) = (x * c + y * s, y * c - x * s); }
                    else { x = Math.Abs(x); y = Math.Abs(y); bool ey = res.Cases[i] == "EY"; double all = x * x + y * y, on = ey ? x * sn + y * ac : x * ac + y * sn, off = Math.Sqrt(Math.Max(0, all - on * on)); (x, y) = ey ? (off, on) : (on, off); }
                    d[i][k] = Math.Round(x, 3); d[i][k + 1] = Math.Round(y, 3);
                }
        // rreth 45° të dyja shenjat janë njësoj afër akseve: atëherë vendos ortogonaliteti i formave (Σ Γx·Γy = 0), dhe cili aks e ka periodën më të gjatë e thonë zhvendosjet
        List<MidasMode> Split(bool first)
        {
            var o = res.Modes.ToList(); double run = 0; foreach (int i in Enumerable.Range(0, o.Count).OrderByDescending(i => o[i].MassX * o[i].MassY))
            {
                var m = o[i]; double t = m.MassX + m.MassY, w = Math.Sqrt(m.MassX * m.MassY); if (t <= 0) continue; double f = Math.Atan2(Math.Sqrt(m.MassY), Math.Sqrt(m.MassX)), p = Math.Pow(Math.Cos(f - a), 2), q = Math.Pow(Math.Cos(f + a), 2), by = Math.Max(p, 1 - p) - Math.Max(q, 1 - q);
                bool plus = Math.Abs(by) > 0.15 ? by > 0 : run == 0 ? first : run < 0; run += plus ? w : -w; double x = plus ? p : q; o[i] = m with { MassX = Math.Round(t * x, 3), MassY = Math.Round(t * (1 - x), 3) };
            }
            return o;
        }
        if (res.Modes.Count == 0) return; double Top(string l, int k) => res.Cases.IndexOf(l) is >= 0 and var i ? res.Members.Values.Where(m => m.D is not null).Select(m => m.D![i][3 + k]).DefaultIfEmpty(0).Max() : 0; static double Gap(List<MidasMode> l) => l.MaxBy(m => m.MassX)!.T - l.MaxBy(m => m.MassY)!.T;
        var one = Split(true); res.Modes = Gap(one) * (Top("EX", 0) - Top("EY", 1)) >= 0 ? one : Split(false);
    }

    /// <summary>
    /// Përdredhja rastësore (EC8 4.3.3.3.3) del nga forcat e kateve me Sd(T1). Para analizës T1 dihet vetëm përafërsisht (0.05·H^0.75), që te ndërtesat
    /// e buta i jep forcat disa herë më të mëdha: këtu ato kthehen te perioda e vërtetë, ajo e formës me masën më të madhe në atë drejtim.
    /// </summary>
    static void Twist(MidasForces res, MidasMap map)
    {
        double k0 = map.Sd(map.TwistT); if (map.TwistT <= 0 || k0 <= 0 || !res.Modes.Any(m => m.MassX > 0) || !res.Modes.Any(m => m.MassY > 0)) return;
        res.TwistX = Math.Round(map.Sd(res.Modes.MaxBy(m => m.MassX)!.T) / k0, 3); res.TwistY = Math.Round(map.Sd(res.Modes.MaxBy(m => m.MassY)!.T) / k0, 3);
        foreach (var (c, k) in new[] { ("TX", res.TwistX), ("TY", res.TwistY) }) if (res.Cases.IndexOf(c) is >= 0 and var i) foreach (var b in res.Combos) b.F[i] *= k;
    }

    /// <summary>Forca prerëse në bazë nga format e MIDAS-it: SRSS e Sd(T) · masa modale · pesha e modelit. MIDAS nuk e jep si tabelë që lexohet këtu.</summary>
    static void BaseShear(MidasForces res, MidasMap map)
    {
        res.Tiers = map.Tiers.Select(x => x.ToArray()).ToList(); double w = res.Tiers.Sum(x => x[1]); if (w <= 0 || map.Spectrum.Count == 0 || !res.Modes.Any(m => m.MassX > 0) || !res.Modes.Any(m => m.MassY > 0)) return;
        double V(Func<MidasMode, double> m) => Math.Round(Math.Sqrt(res.Modes.Sum(x => Math.Pow(map.Sd(x.T) * m(x) / 100 * w, 2))), 1); res.Shear = new[] { V(m => m.MassX), V(m => m.MassY) };
    }

    /// <summary>Shuma e reaksioneve te mbështetjet për çdo rast statik. Kur nuk e mban ngarkesën, modeli i analizuar nuk është ai i programit.</summary>
    static async Task Reactions(HttpClient http, MidasForces res, MidasMap map, string[] labels, Dictionary<string, int> no, IProgress<MidasProgress>? progress, CancellationToken ct)
    {
        var stat = Enumerable.Range(0, res.Cases.Count).Where(i => res.Types[i] != "RS" && map.Sums.ContainsKey(res.Cases[i])).ToList(); if (stat.Count == 0 || map.Base.Count == 0) return; int done = 0; progress?.Report(new(Hold, 0, map.Base.Count));
        try
        {
            var sum = stat.ToDictionary(i => i, _ => new double[3]); int got = 0; Row? one = null;
            foreach (var part in map.Base.Chunk(Chunk))
            {
                // rreshti i shumës që shton MIDAS në fund të tabelës nuk ka numër nyjeje
                var keys = part.ToHashSet(); foreach (var row in await Table(http, "REACTIONG", part, stat.Select(i => labels[i]).ToList(), false, ct))
                    if ((one ??= row) is not null && no.TryGetValue(Flat(row.Text("LOAD")), out int c) && sum.TryGetValue(c, out var s) && keys.Contains((int)row.Num("NODE"))) { got++; s[0] += row.Num("FX"); s[1] += row.Num("FY"); s[2] += row.Num("FZ"); }
                done += part.Length; progress?.Report(new(Hold, done, map.Base.Count));
            }
            if (got < map.Base.Count * stat.Count) throw Partial("REACTIONG", got, map.Base.Count * stat.Count, one);
            foreach (int i in stat) res.Balance.Add(new(res.Cases[i], map.Sums[res.Cases[i]], sum[i].Select(v => Math.Round(v, 2)).ToArray())); var bad = res.Balance.Where(b => !b.Ok).ToList();
            if (bad.Count > 0) res.Notes.Add($"Reaksionet nuk e mbajnë ngarkesën te {(bad.Count == 1 ? "rasti" : "rastet")} {string.Join(", ", bad.Select(b => b.Case))}: modeli te MIDAS është ndryshuar pas dërgimit. Dërgoje përsëri te hapi 5.");
        }
        catch (Exception ex) when (Soft(ex, ct)) { res.Balance.Clear(); res.Notes.Add("Reaksionet nuk u morën: " + ex.GetBaseException().Message); progress?.Report(new(Hold, 0, map.Base.Count, "nuk u morën")); }
    }

    /// <summary>Reaksioni i kokës së çdo pilote për çdo rast, edhe për spektrin; pilotat në të njëjtën nyje e ndajnë barabar.</summary>
    static async Task PileLoads(HttpClient http, MidasForces res, MidasMap map, string[] labels, Dictionary<string, int> no, CancellationToken ct)
    {
        if (map.Piles.Count == 0) return; var at = map.Piles.GroupBy(x => x.Value).ToDictionary(g => g.Key, g => g.Select(x => x.Key).ToList()); var v = at.Keys.ToDictionary(n => n, _ => new double[res.Cases.Count]); int got = 0; Row? one = null;
        try
        {
            foreach (var part in at.Keys.Order().Chunk(Chunk)) foreach (var row in await Table(http, "REACTIONG", part, labels, false, ct))
                if ((one ??= row) is not null && no.TryGetValue(Flat(row.Text("LOAD")), out int c) && v.TryGetValue((int)row.Num("NODE"), out var a)) { got++; double z = row.Num("FZ"); a[c] = R((res.Types[c] == "RS" ? Math.Abs(z) : z) / at[(int)row.Num("NODE")].Count); }
            if (got < at.Count * res.Cases.Count) throw Partial("REACTIONG", got, at.Count * res.Cases.Count, one); foreach (var (n, ids) in at) foreach (var id in ids) res.Piles[id] = v[n];
        }
        catch (Exception ex) when (Soft(ex, ct)) { res.Piles.Clear(); res.Notes.Add("Reaksionet e pilotave nuk u morën: " + ex.GetBaseException().Message + ". Pilotat llogariten me ngarkesat e planeve."); }
    }

    static bool Soft(Exception ex, CancellationToken ct) => ex is InvalidOperationException and not MidasSource.RefusedException or JsonException or HttpRequestException || ex is TaskCanceledException && !ct.IsCancellationRequested;

    // ----------------------------------------------------------------- tabela

    sealed record Row(Dictionary<string, int> Head, List<JsonElement> Cells)
    {
        JsonElement? At(string[] k) { foreach (var n in k) if (Head.TryGetValue(n, out int i) && i < Cells.Count) return Cells[i]; return null; }
        public string Text(params string[] k) => At(k)?.ToString().Trim() ?? "";
        public double Num(params string[] k) => At(k) is { } c ? MidasSource.Cell(c) : 0;
        /// <summary>Kolonat dhe rreshti i parë siç i dha MIDAS: kur tabela nuk lexohet, mesazhi tregon vetë pse.</summary>
        public string Seen => $"kolonat [{string.Join(", ", Head.OrderBy(h => h.Value).Select(h => h.Key).Take(16))}], rreshti i parë [{string.Join(", ", Cells.Take(16).Select(c => c.ToString().Trim()))}]";
    }

    /// <summary>Tabela erdhi, por jo e plotë: sa rreshta u njohën, sa duheshin dhe si duket ajo që dha MIDAS.</summary>
    static InvalidOperationException Partial(string type, int got, int need, Row? first) => new($"tabela {type} nuk është e plotë ({got} nga {need} rreshta{(first is null ? "; MIDAS nuk dha asnjë rresht" : got == 0 ? "; " + first.Seen : "")})");

    static Dictionary<string, object> Arg(string type, IReadOnlyCollection<int> keys, IReadOnlyCollection<string>? loads, bool ends, string[]? columns = null)
    {
        var a = new Dictionary<string, object>
        {
            ["TABLE_NAME"] = "SS_Table", ["TABLE_TYPE"] = type, ["UNIT"] = new Dictionary<string, string> { ["FORCE"] = "kN", ["DIST"] = "m" }, ["STYLES"] = new Dictionary<string, object> { ["FORMAT"] = "Fixed", ["PLACE"] = 6 },
            ["NODE_ELEMS"] = new Dictionary<string, object> { ["KEYS"] = keys },
        };
        if (loads is not null) a["LOAD_CASE_NAMES"] = loads; if (ends) a["PARTS"] = new[] { "PartI", "PartJ" }; if (columns is not null) a["COMPONENTS"] = columns;
        // forcat për metër: vetëm në mes të pllakës, pa mesatare me fqinjët
        if (type.StartsWith("PLATEFORCEU", StringComparison.Ordinal)) { a["AVERAGE_NODAL_RESULT"] = false; a["NODE_FLAG"] = new Dictionary<string, bool> { ["CENTER"] = true, ["NODES"] = false }; }
        return a;
    }

    static async Task<string> Post(HttpClient http, Dictionary<string, object> arg, CancellationToken ct)
    {
        for (int i = 1; ; i++)
        {
            try
            {
                using var r = await http.PostAsync("post/table", new StringContent(JsonSerializer.Serialize(new { Argument = arg }), Encoding.UTF8, "application/json"), ct); var body = await r.Content.ReadAsStringAsync(ct);
                if (MidasSource.Refused(r.StatusCode, body) is { } why) throw new MidasSource.RefusedException(why); if ((int)r.StatusCode >= 500 && MidasSend.Message(body) is null && i < 3) { await Task.Delay(1000, ct); continue; }
                if (MidasSend.Message(body) is { } m) throw new InvalidOperationException($"MIDAS nuk dha tabelën {arg["TABLE_TYPE"]}: {m.TrimEnd('.')}. A është bërë analiza (F5)?"); if (!r.IsSuccessStatusCode) throw new InvalidOperationException($"MIDAS nuk dha tabelën {arg["TABLE_TYPE"]} (gabim {(int)r.StatusCode})."); return body;
            }
            catch (HttpRequestException) when (i < 3) { await Task.Delay(1000, ct); }
        }
    }

    static async Task<List<Row>> Table(HttpClient http, string type, IReadOnlyCollection<int> keys, IReadOnlyCollection<string>? loads, bool ends, CancellationToken ct, bool quiet = false, string[]? columns = null)
    {
        var res = new List<Row>(); string body; try { body = await Post(http, Arg(type, keys, loads, ends, columns), ct); } catch (InvalidOperationException ex) when (quiet && ex is not MidasSource.RefusedException) { return res; }
        using var doc = JsonDocument.Parse(body); if (doc.RootElement.ValueKind != JsonValueKind.Object) return res;
        foreach (var t in doc.RootElement.EnumerateObject())
        {
            if (MidasSource.Prop(t.Value, "HEAD") is not { ValueKind: JsonValueKind.Array } h || MidasSource.Prop(t.Value, "DATA") is not { ValueKind: JsonValueKind.Array } d) continue;
            var head = new Dictionary<string, int>(); int i = 0; foreach (var x in h.EnumerateArray()) head.TryAdd(MidasSource.Key(x.ToString()), i++);
            // njësitë e tabelës: kërkohen kN dhe m; përgjigjja në njësi të tjera nuk përdoret verbërisht
            if (MidasSource.Str(t.Value, "FORCE") is { Length: > 0 } f && !f.Equals("kN", StringComparison.OrdinalIgnoreCase) || MidasSource.Str(t.Value, "DIST") is { Length: > 0 } u && !u.Equals("m", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException($"MIDAS dha tabelën {type} në {MidasSource.Str(t.Value, "FORCE")}, {MidasSource.Str(t.Value, "DIST")}: te MIDAS, Tools → Unit System, zgjidh kN dhe m.");
            foreach (var row in d.EnumerateArray()) res.Add(new(head, row.EnumerateArray().Select(c => c.Clone()).ToList()));
        }
        return res;
    }
}
