using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Forcat që kthehen nga MIDAS (hapi 6): marrja, vendi i tyre te elementet, armimi, shfrytëzimi dhe zhvendosja e katit.</summary>
public class ForceDesignTests
{
    static Element Col(string id, double x, double y) => new() { Id = id, Mark = id, Cat = Cat.Column, B = 500, H = 500, P1 = new P3(x, y, 0), P2 = new P3(x, y, 3000), BaseLevel = "PERDHE", TopLevel = "KATI 1" };
    static Element Beam(string id, double x1, double y1, double x2, double y2) => new() { Id = id, Mark = id, Cat = Cat.Beam, B = 300, H = 500, P1 = new P3(x1, y1, 3000), P2 = new P3(x2, y2, 3000), BaseLevel = "KATI 1" };
    /// <summary>Një dhomë 6 × 5 m; T1 shkon sipas X, T3 është vizatuar mbrapsht.</summary>
    static VkProject Room()
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        p.Elements.AddRange(new[] { Col("K1", 0, 0), Col("K2", 6000, 0), Col("K3", 6000, 5000), Col("K4", 0, 5000), Beam("T1", 0, 0, 6000, 0), Beam("T2", 6000, 0, 6000, 5000), Beam("T3", 6000, 5000, 0, 5000), Beam("T4", 0, 5000, 0, 0) });
        p.Elements.Add(new Element { Id = "S1", Mark = "S1", Cat = Cat.Slab, Type = "S20", B = 200, BaseLevel = "KATI 1", Outline = new() { new(150, 150, 3000), new(5850, 150, 3000), new(5850, 4850, 3000), new(150, 4850, 3000) } }); return p;
    }
    internal static Urim Rules() => new() { SnowS = 0, WindVb = 0 };
    const string Key = "prove1234567890";

    // ================================================================= MIDAS i rremë

    /// <summary>Forcat e një tra dhe të një kolone si formula: kështu dihet saktësisht çfarë duhet të kthehet.</summary>
    static class Truth
    {
        public static double W(string c) => c switch { "G1" => 20, "G2" => 10, "G3" => 5, _ => c.StartsWith("Q") ? 8 : 0 };
        /// <summary>Tra i ngulur në të dy skajet: barkëzim pozitiv; tërmeti ±100 kNm te skajet (vlerë e pashenjë).</summary>
        public static double M(string c, double x, double l) => c is "EX" or "EY" ? Math.Abs(100 * (1 - 2 * x / l)) : W(c) * (x * (l - x) / 2 - l * l / 12);
        public static double V(string c, double x, double l) => c is "EX" or "EY" ? 200 / l : W(c) * (l / 2 - x);
        public static double N(string c) => c is "EX" or "EY" ? 60 : c is "TX" or "TY" ? 0 : -12 * W(c);
    }

    internal sealed class Midas : HttpMessageHandler
    {
        public readonly StructModel M; public readonly VkProject P; public double Sign = 1, First = 0.62; public string Units = "kN", Without = "", Label = ""; public bool Analysed = true, Moves = true, Modal = true, Holds = true; /// <summary>Reaksioni vertikal i një nyjeje për një rast; bosh = ngarkesa e ndarë njësoj.</summary>
        public Func<int, string, double>? Support; /// <summary>Emri tjetër i një kolone te një tabelë (tabela, kolona) → emri.</summary>
        public Func<string, string, string>? Rename; public double Lost; public int Extra; public readonly List<string> Asked = new();
        /// <summary>Forcat e nyjes i (0–3) të një pllake muri për një rast: FX, FY, FZ, MX, MY, MZ; dhe Fyy, Fxy në mes të saj. Bosh: MIDAS nuk e ka tabelën.</summary>
        public Func<StructModel.Plate, string, int, double[]>? PlateNode; public Func<StructModel.Plate, string, (double Fyy, double Fxy)>? PlateUnit; /// <summary>Mxx, Myy, Mxy në mes të një pllake, siç i shkruan tabela.</summary>
        public Func<StructModel.Plate, string, (double X, double Y, double T)>? PlateBend; public Func<StructModel.Plate, string, bool>? Skip; /// <summary>Fxx (sipas boshtit të murit) në mes të një pllake.</summary>
        public Func<StructModel.Plate, string, double>? PlateAcross;
        readonly Dictionary<int, StructModel.Bar> _bar; public Midas(VkProject p, StructModel m) { P = p; M = m; _bar = m.Bars.ToDictionary(b => b.Id); }
        /// <summary>MIDAS Gen NX: rasti statik kërkohet si "G1(ST)" dhe kthehet "G1"; spektri mbetet "EX(RS)".</summary>
        static string Shown(string l) => l.EndsWith("(ST)") ? l[..^4] : l;
        static string F(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            string path = r.RequestUri!.AbsolutePath["/gen/".Length..]; Asked.Add($"{r.Method} {path}"); HttpResponseMessage Say(string b, HttpStatusCode c = HttpStatusCode.OK) => new(c) { Content = new StringContent(b, Encoding.UTF8, "application/json") };
            JsonObject Many(string t, int n) { var o = new JsonObject(); for (int i = 1; i <= n; i++) o[i.ToString()] = new JsonObject { ["X"] = i }; return new() { [t] = o }; }
            if (r.Method == HttpMethod.Get) return Say(path == "db/UNIT" ? "{\"UNIT\":{\"1\":{\"FORCE\":\"KN\",\"DIST\":\"M\"}}}" : path == "db/NODE" ? Many("NODE", M.Nodes.Count + Extra).ToJsonString() : Many("ELEM", M.Bars.Count + M.Plates.Count).ToJsonString());
            var a = JsonNode.Parse(await r.Content!.ReadAsStringAsync(ct))!["Argument"]!; string type = (string)a["TABLE_TYPE"]!; if (!Analysed) return Say("{\"message\":\"\"}");
            var keys = a["NODE_ELEMS"]!["KEYS"]!.AsArray().Select(k => (int)k!).ToList(); var loads = a["LOAD_CASE_NAMES"]?.AsArray().Select(k => (string)k!).ToList() ?? new() { "G1(ST)" }; var rows = new JsonArray(); string[] head; int no = 1;
            if (type == "BEAMFORCE")
            {
                head = new[] { "Index", "Elem", "Load", "Part", "Axial", "Shear-y", "Shear-z", "Torsion", "Moment-y", "Moment-z" };
                foreach (var id in keys) foreach (var full in loads)
                {
                    string c = full[..full.IndexOf('(')]; if (c == Without) continue; var b = _bar[id]; var e = P.Elements.First(x => x.Id == b.Elem);
                    foreach (var (part, node) in new[] { ("I[", b.A), ("J[", b.B) })
                    {
                        double[] f; var q = M.At(node);
                        if (e.Cat == Cat.Beam) { double l = (e.P2 - e.P1).XY.Len / 1000, x = (q - e.P1).XY.Len / 1000; f = new[] { 0, 0, Truth.V(c, x, l), 0, Sign * Truth.M(c, x, l), 0 }; }
                        else { double s = q.Z / 3000; f = new[] { Truth.N(c), c == "EY" ? 40 : 0, c == "EX" ? 50 : 0, 0, c == "EX" ? 150 - 40 * s : 0, c == "EY" ? 120 - 40 * s : 0 }; }
                        rows.Add(new JsonArray(new[] { (no++).ToString(), id.ToString(), Shown(full), part + node + "]" }.Concat(f.Select(F)).Select(x => (JsonNode)x!).ToArray()));
                    }
                }
            }
            else if (type is "PLATEFORCEG" or "PLATEFORCEUL")
            {
                if (type == "PLATEFORCEG" ? PlateNode is null : PlateUnit is null) return Say("{\"error\":{\"message\":\"no table\"}}", HttpStatusCode.BadRequest); var by = M.Plates.ToDictionary(q => q.Id);
                head = type == "PLATEFORCEG" ? new[] { "Index", "Elem", "Load", "Node", "FX", "FY", "FZ", "MX", "MY", "MZ" } : new[] { "Index", "Elem", "Load", "Node", "Fxx", "Fyy", "Fxy", "Fmax", "Fmin", "Angle", "Mxx", "Myy", "Mxy", "Mmax", "Mmin", "Angle", "Vxx", "Vyy" };
                foreach (var id in keys) foreach (var full in loads)
                {
                    var q = by[id]; string c = full[..full.IndexOf('(')]; if (Skip?.Invoke(q, c) == true) continue; void Row(string node, IEnumerable<double> f) => rows.Add(new JsonArray(new[] { (no++).ToString(), id.ToString(), Shown(full), node }.Concat(f.Select(F)).Select(x => (JsonNode)x!).ToArray()));
                    if (type == "PLATEFORCEG") for (int i = 0; i < q.N.Length; i++) Row(q.N[i].ToString(), PlateNode!(q, c, i)); else { var (n, v) = PlateUnit!(q, c); var b = PlateBend?.Invoke(q, c) ?? default; Row("Cent", new[] { PlateAcross?.Invoke(q, c) ?? 0, n, v, 0, 0, 0, b.X, b.Y, b.T, 0, 0, 0, 0, 0 }); }
                }
            }
            else if (type == "DISPLACEMENTG")
            {
                head = new[] { "Index", "Node", "Load", "DX", "DY", "DZ", "RX", "RY", "RZ" }; if (!Moves) return Say("{\"error\":{\"message\":\"no table\"}}", HttpStatusCode.BadRequest);
                foreach (var id in keys) foreach (var full in loads) { double z = M.At(id).Z / 3000, x = full.StartsWith("EX") ? 0.004 * z : 0, y = full.StartsWith("EY") ? 0.003 * z : 0; rows.Add(new JsonArray(new[] { (no++).ToString(), id.ToString(), Shown(full), F(x), F(y), "0", "0", "0", "0" }.Select(v => (JsonNode)v!).ToArray())); }
            }
            else if (type == "REACTIONG")
            {
                head = new[] { "Index", "Node", "Load", "FX", "FY", "FZ", "MX", "MY", "MZ" }; if (!Holds) return Say("{\"error\":{\"message\":\"no table\"}}", HttpStatusCode.BadRequest); double n = M.Fixed.Count + M.Springs.Count;
                foreach (var full in loads) foreach (var id in keys)
                {
                    string c = full[..full.IndexOf('(')]; var l = M.NodeLoads.Where(x => x.Key.Case == c).Select(x => x.Value).ToList(); double z = c == "G1" ? M.ModelWeight - Lost : M.Total(c);
                    rows.Add(new JsonArray(new[] { (no++).ToString(), id.ToString(), Shown(full), F(-l.Sum(v => v.X) / n), F(-l.Sum(v => v.Y) / n), F(Support?.Invoke(id, c) ?? z / n), "0", "0", "0" }.Select(v => (JsonNode)v!).ToArray()));
                }
            }
            else
            {
                if (!Modal) return Say("{\"error\":{\"message\":\"no table\"}}", HttpStatusCode.BadRequest);
                return Say("{\"SS_Table\":{\"HEAD\":[\"Node\",\"Mode\"],\"DATA\":[],\"SUB_TABLES\":[{\"EIGENVALUE ANALYSIS\":{\"HEAD\":[\"Mode No\",\"Frequency(rad/sec)\",\"Frequency(cycle/sec)\",\"Period(sec)\",\"Tolerance\"],\"DATA\":[[\"1\",\"10\",\"1.6\",\"" + F(First) + "\",\"0\"],[\"2\",\"12\",\"1.9\",\"0.52\",\"0\"]]}},{\"MODAL PARTICIPATION MASSES PRINTOUT\":{\"HEAD\":[\"Mode No\",\"TRAN-X MASS(%)\",\"TRAN-X SUM(%)\",\"TRAN-Y MASS(%)\",\"TRAN-Y SUM(%)\"],\"DATA\":[[\"1\",\"91\",\"91\",\"0\",\"0\"],[\"2\",\"0\",\"91\",\"93\",\"93\"]]}}]}}");
            }
            return Say(new JsonObject { ["SS_Table"] = new JsonObject { ["FORCE"] = Units, ["DIST"] = "m", ["HEAD"] = new JsonArray(head.Select(h => (JsonNode)(Rename?.Invoke(type, h) ?? h)!).ToArray()), ["DATA"] = rows } }.ToJsonString());
        }
    }

    internal static (VkProject P, MidasMap Map, Midas Fake) Sent(Urim? r = null) { var p = Room(); var m = StructModel.Of(p, r ?? Rules()); Assert.DoesNotContain(m.Issues, i => i.Kind == IssueKind.Error); return (p, MidasMap.Of(m, p, new DateTime(2026, 12, 1, 10, 0, 0), r ?? Rules()), SlabForceTests.Fake(p, m)); }
    internal static Task<MidasForces> Pull(MidasMap map, Midas f, IProgress<MidasProgress>? pr = null) => MidasForces.PullAsync(Key, null, map, pr, f);
    sealed class Log : IProgress<MidasProgress> { public readonly List<MidasProgress> L = new(); public void Report(MidasProgress p) => L.Add(p); }

    // ================================================================= vendi i forcave

    [Fact]
    public void The_map_places_every_bar_along_its_element()
    {
        var (p, map, fake) = Sent(); Assert.True(map.CanPull); Assert.Equal(2, map.Bars.Keys.Count(k => map.Cases[k == "K1" ? "EX" : "EY"] == "RS" && k is "K1" or "T1"));
        foreach (var (id, l) in new[] { ("T1", 6000.0), ("T2", 5000.0), ("T3", 6000.0), ("T4", 5000.0) })
        {
            var at = map.At[id]; Assert.Equal(2 * map.Bars[id].Count, at.Count); Assert.Equal(0, at[0], 0); Assert.Equal(l, at[^1], 0); Assert.Equal(at.OrderBy(x => x), at); for (int i = 1; i + 1 < at.Count; i += 2) Assert.Equal(at[i], at[i + 1]);
        }
        foreach (var id in new[] { "K1", "K2", "K3", "K4" }) { Assert.Equal(0, fake.M.At(map.Ends[id][0]).Z, 0); Assert.Equal(3000, map.At[id][^1], 0); }
        Assert.Contains(map.Factors.Values, f => f.GetValueOrDefault("G1") == 1.35); Assert.DoesNotContain(map.Combos, c => c.Value == "MBESHTJELLESE" && map.Factors.ContainsKey(c.Key));
    }

    /// <summary>Struktura që lëviz lirisht jep perioda pa kuptim ose NaN: thuhet, asnjë forcë nuk merret.</summary>
    [Fact]
    public async Task A_model_that_moves_freely_is_refused()
    {
        var (_, map, fake) = Sent(); fake.First = 855963; var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Pull(map, fake)); Assert.Contains("lëviz lirisht", ex.Message);
        (_, map, fake) = Sent(); fake.Sign = double.NaN; ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Pull(map, fake)); Assert.Contains("lëviz lirisht", ex.Message);
    }

    [Fact]
    public async Task Forces_come_back_to_the_right_place_of_the_right_element()
    {
        var (p, map, fake) = Sent(); var log = new Log(); var f = await Pull(map, fake, log); Assert.Equal(8, f.Members.Count); Assert.Empty(f.Notes); Assert.Equal(MidasForces.Steps, log.L.Select(x => x.Step).Distinct()); Assert.All(fake.Asked, a => Assert.True(a.StartsWith("GET ") || a == "POST post/table", a));
        // trau i vizatuar mbrapsht (T3) dhe ai drejt (T1) kanë të njëjtat forca nga skaji i tyre
        foreach (var id in new[] { "T1", "T2", "T3", "T4" }) foreach (var c in new[] { "G1", "G2", "EX" })
        {
            var m = f.Members[id]; double l = m.S[^1] / 1000; int k = f.Cases.IndexOf(c); for (int i = 0; i < m.S.Length; i++) { Assert.Equal(Truth.M(c, m.S[i] / 1000, l), m.F[k][i * 6 + 4], 1); Assert.Equal(Truth.V(c, m.S[i] / 1000, l), m.F[k][i * 6 + 2], 1); }
        }
        var col = f.Members["K3"]; int ex = f.Cases.IndexOf("EX"), g1 = f.Cases.IndexOf("G1"); Assert.Equal(-240, col.F[g1][0], 1); Assert.Equal(150, col.F[ex][4], 1); Assert.Equal(110, col.F[ex][^2], 1); Assert.Equal(4, col.D![ex][3], 2); Assert.Equal(0, col.D[ex][0], 2);
        Assert.Equal(new[] { 0.62, 0.52 }, f.Modes.Select(x => x.T)); Assert.Equal(91, f.Modes[0].MassX); Assert.Equal(93, f.Modes[1].MassY);
    }

    [Fact]
    public async Task Accidental_torsion_follows_the_period_that_MIDAS_found()
    {
        // një kat 3 m: perioda e përafërt 0.05·3^0.75 = 0.114 s; MIDAS jep 0.62 s sipas X dhe 0.52 s sipas Y (toka C: rrafshi i spektrit 0.2–0.6 s)
        var (_, map, fake) = Sent(); Assert.Equal(0.05 * Math.Pow(3, 0.75), map.TwistT, 3); Assert.Equal(fake.M.Spectrum.Count, map.Spectrum.Count); Assert.Equal(StructLoads.Sd(0.43, Rules()), map.Sd(0.43), 4); Assert.Equal(map.Spectrum[^1][1], map.Sd(9));
        var f = await Pull(map, fake); double k0 = map.Sd(map.TwistT); Assert.Equal(map.Sd(0.62) / k0, f.TwistX, 3); Assert.Equal(map.Sd(0.52) / k0, f.TwistY, 3); Assert.NotEqual(1, f.TwistX);
        int tx = f.Cases.IndexOf("TX"), ty = f.Cases.IndexOf("TY"), ex = f.Cases.IndexOf("EX"); var c = f.Combos.First(x => x.Kind == "SIZ"); Assert.Equal(f.TwistX, Math.Abs(c.F[tx]), 6); Assert.Equal(0.3 * f.TwistY, Math.Abs(c.F[ty]), 6); Assert.Equal(1, Math.Abs(c.F[ex]), 6);
        // një ndërtesë shumë e butë: forcat e përdredhjes bien me spektrin; pa periodat, pa spektrin ose me disa kulla mbeten siç u dërguan
        var soft = new MidasMap { TwistT = 0.5, Spectrum = map.Spectrum }; Assert.InRange(soft.Sd(2.3) / soft.Sd(0.5), 0.2, 0.3);
        fake.Modal = false; f = await Pull(map, fake); Assert.Equal(1, f.TwistX); Assert.Equal(1, Math.Abs(f.Combos.First(x => x.Kind == "SIZ").F[tx]), 6); fake.Modal = true; map.TwistT = 0; f = await Pull(map, fake); Assert.Equal((1, 1), (f.TwistX, f.TwistY)); map.TwistT = 0.1; map.Spectrum.Clear(); Assert.Equal(1, (await Pull(map, fake)).TwistY);
    }

    [Fact]
    public async Task Another_model_or_one_without_results_gives_no_forces()
    {
        var (p, map, fake) = Sent(); async Task<string> No(Action<Midas> set, Action<MidasMap>? m = null) { var (_, mp, f) = Sent(); set(f); m?.Invoke(mp); var ex = await Assert.ThrowsAnyAsync<InvalidOperationException>(() => Pull(mp, f)); if (f.Extra > 0) Assert.DoesNotContain("POST post/table", f.Asked); return ex.Message; }
        string s = await No(f => f.Extra = 3, m => m.File = @"C:\prova\Objekti.mgbx"); Assert.Contains("model tjetër", s); Assert.Contains("Objekti.mgbx", s);
        Assert.Contains("F5", await No(f => f.Analysed = false)); s = await No(f => f.Without = "G2"); Assert.Contains("G2", s); Assert.Contains("Asnjë forcë nuk u ndryshua", s); Assert.Contains("kN dhe m", await No(f => f.Units = "tonf"));
        Assert.Contains("version të vjetër", await No(_ => { }, m => m.At.Clear()));
        // pa zhvendosjet dhe periodat forcat përdoren, dhe shkruhet çfarë mungon
        fake.Moves = fake.Modal = false; var r = await Pull(map, fake); Assert.Equal(2, r.Notes.Count); Assert.All(r.Members.Values, m => Assert.Null(m.D)); Assert.Empty(r.Modes); p.Results = r; Assert.Empty(ForceDesign.Drifts(p, Rules()));
    }

    [Fact]
    public async Task Reactions_must_hold_what_the_program_sent()
    {
        var wind = Rules(); wind.WindVb = 25; var (_, map, fake) = Sent(wind); Assert.Equal(4, map.Base.Count); Assert.Equal(-fake.M.ModelWeight, map.Sums["G1"][2], 1); Assert.True(map.Sums["WX"][0] > 1 && Math.Abs(map.Sums["WX"][2]) < 0.01);
        var f = await Pull(map, fake); Assert.Empty(f.Notes); Assert.Equal(map.Cases.Count(c => c.Value != "RS"), f.Balance.Count); Assert.All(f.Balance, b => Assert.True(b.Ok, b.Case)); Assert.DoesNotContain(f.Balance, b => b.Case is "EX" or "EY");
        // dikush fshiu një soletë te MIDAS: pesha që mbajnë mbështetjet është më e vogël
        fake.Lost = 0.02 * fake.M.ModelWeight; f = await Pull(map, fake); Assert.Equal("G1", Assert.Single(f.Balance, b => !b.Ok).Case); Assert.Contains("rasti G1", Assert.Single(f.Notes));
        // pa tabelën e reaksioneve forcat merren njësoj; dërgimet e vjetra, pa shumat, nuk e kërkojnë
        fake.Holds = false; f = await Pull(map, fake); Assert.Empty(f.Balance); Assert.Contains("Reaksionet nuk u morën", Assert.Single(f.Notes)); map.Sums.Clear(); f = await Pull(map, fake); Assert.Empty(f.Notes); Assert.Empty(f.Balance);
        // ajo që dha MIDAS i vërtetë për modelin e provës (dy kate, 6 × 5 m)
        Assert.True(new MidasBalance("G1", new[] { 0, 0, -518.40 }, new[] { 0, 0, 518.40 }).Ok); Assert.False(new MidasBalance("WX", new[] { 16.25, 0, 0 }, new[] { 16.25, 0, 0 }).Ok);
    }

    [Fact]
    public async Task Forces_are_saved_with_the_project_and_a_broken_file_is_not_used()
    {
        var (_, map, fake) = Sent(); var f = await Pull(map, fake); string dir = Directory.CreateTempSubdirectory("vkf").FullName;
        try
        {
            f.Save(dir); var g = MidasForces.Load(dir)!; Assert.Equal(f.Cases, g.Cases); Assert.Equal(f.Members["T3"].F[0], g.Members["T3"].F[0]); Assert.Equal(f.Members["K1"].D![1], g.Members["K1"].D![1]); Assert.Equal(f.Sent, g.Sent); Assert.Equal(f.Mixes.Select(x => x.Name), g.Mixes.Select(x => x.Name));
            map.Save(dir); Assert.Equal(map.At["T3"], MidasMap.Load(dir)!.At["T3"]); Assert.Contains(MidasForces.FileName, WorkFolder.Side); Assert.Contains(MidasMap.FileName, WorkFolder.Side);
            g.Members["T1"].F.RemoveAt(0); g.Save(dir); Assert.Null(MidasForces.Load(dir)); File.WriteAllText(Path.Combine(dir, MidasForces.FileName), "{ gjysma"); Assert.Null(MidasForces.Load(dir)); Assert.Null(MidasForces.Load(null));
        }
        finally { Directory.Delete(dir, true); }
    }

    // ================================================================= kombinimet dhe armimi

    [Fact]
    public async Task Seismic_combinations_with_different_signs_become_one()
    {
        var (_, map, fake) = Sent(); var f = await Pull(map, fake); int siz = f.Combos.Count(c => c.Kind == "SIZ"); var e = f.Mixes.Where(x => x.Seismic).ToList(); Assert.True(siz >= 16); Assert.Equal(2, e.Count); Assert.Equal(new[] { "SIZ EX + 0.3·EY", "SIZ 0.3·EX + EY" }, e.Select(x => x.Name));
        var m = f.Members["T1"]; var (g, q) = e[0].At(m, 0, 4); double psi = map.Factors.First(x => map.Combos[x.Key] == "SIZ").Value.First(x => x.Key.StartsWith("Q")).Value; Assert.DoesNotContain("G3", f.Cases); Assert.Equal((30 + 8 * psi) * -3, g, 1); Assert.Equal(130, q, 1);
        double uls = 1.35 * 30 + 1.5 * 8; var (hi, lo) = ForceDesign.Envelope(f, m, 4); Assert.Equal(g - q, lo[0], 1); Assert.Equal(g + q, hi[0], 1); var (h2, l2) = ForceDesign.Envelope(f, m, 4, "SGJK"); Assert.Equal(-uls * 3, l2[0], 0); Assert.True(h2[0] < 0); int mid = m.S.Length / 2; Assert.InRange(h2[mid], uls * 1.4, uls * 1.5 + 0.5);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public async Task Beams_get_top_steel_at_the_supports_whatever_sign_MIDAS_uses(double sign)
    {
        var (p, map, fake) = Sent(); fake.Sign = sign; p.Results = await Pull(map, fake); Assert.Equal(sign, ForceDesign.Sagging(p.Results)); var r = Rules(); Assert.Equal((4, 4), ForceDesign.Apply(p, r)); var q = p.Elements.First(e => e.Id == "T1").Req!;
        Assert.True(q.AsTop[0] > 1.5 * q.AsTop[1] && q.AsTop[2] > 1.5 * q.AsTop[1], string.Join(" ", q.AsTop)); Assert.True(q.AsBot[1] > 300); Assert.Equal(q.AsTop[0], q.AsTop[2]);
        // As sipër te aksi: M = 97.2 nga pesha dhe Q + 130 nga tërmeti, d ≈ 44 cm
        double d = 500 - p.Info.CoverBeam - r.StirrupDia - 10, want = 227.2e6 / (0.87 * d * 434.8); Assert.InRange(q.AsTop[0], want * 0.95, want * 1.05); var log = new List<string>(); Pipeline.Detail(p, r, log); var c = Pipeline.Check(p, r, log).Where(x => x.Cat is Cat.Beam or Cat.Column).ToList();
        Assert.Equal(8, c.Count); Assert.All(c, x => Assert.True(x.Status == Status.Ok, $"{x.Mark}: {string.Join("; ", x.Lines.Where(l => !l.Ok).Select(l => $"{l.Name} {l.Value} {l.Limit}"))}"));
        Assert.All(c, x => { Assert.InRange(x.Use, 0.05, 1); Assert.InRange(x.BarUse, 0.1, 1.005); Assert.NotEqual("", x.UseBy); Assert.Equal((x.Use, x.UseBy), x.Shown); }); Assert.Contains(c.First(x => x.Cat == Cat.Beam).Lines, l => l.Name.StartsWith("ρ sipër ≤ ρmax")); Assert.Contains(c.First(x => x.Cat == Cat.Beam).Lines, l => l.Name.StartsWith("Prerja te skajet") && l.Ref.Contains("5.4.2.2"));
    }

    [Fact]
    public void Bending_steel_follows_EC2()
    {
        var r = new Urim(); double fcd = r.Fcd, fyd = r.Fyk / 1.15, d = 500 - 30 - r.StirrupDia - 10; var (t, c) = ForceDesign.Flexure(120, 300, 500, 30, r); Assert.Equal(0, c); double x = t * fyd / (300 * fcd); Assert.Equal(120, t * fyd * (d - x / 2) / 1e6, 1); Assert.Equal((0, 0), ForceDesign.Flexure(-5, 300, 500, 30, r));
        // mbi x/d = 0.45 shtohet hekur i shtypur: ekuilibri mbetet
        var (t2, c2) = ForceDesign.Flexure(480, 300, 500, 30, r); Assert.True(c2 > 0 && t2 > c2); double dd = d - 25, a = 0.36 * dd, d2 = 30 + r.StirrupDia + 10; Assert.Equal(480, ((t2 - c2) * fyd * (dd - a / 2) + c2 * fyd * (dd - d2)) / 1e6, 0);
        double asw = ForceDesign.Asw(200, 500, 30, r); Assert.Equal(200, ForceDesign.VRds(asw, 500, 30, r), 3); Assert.True(ForceDesign.VRdMax(300, 500, 30, r) > 200); Assert.InRange(ForceDesign.TRdc(300, 500, r), 5, 25);
    }

    [Fact]
    public void Beams_and_columns_of_a_typical_floor_have_the_same_name_on_every_storey()
    {
        var s = new PlanSession(Demo.Plans(), new PlanFile(), null, Urim.Default); var f = s.Floors().Single(x => x.Typical); int n = 0;
        foreach (var cat in new[] { Cat.Beam, Cat.Column })
            foreach (var a in s.Live.Of(cat).Where(e => Math.Abs((cat == Cat.Beam ? e.P1.Z : e.P2.Z) - f.Levels[0].Elev) < 1 && f.Beams.Select(b => b.Id).Concat(f.Cuts.Select(c => c.Id)).Contains(e.Id)))
            {
                var up = s.Live.Of(cat).FirstOrDefault(e => (e.P1.XY - a.P1.XY).Len < 1 && (e.P2.XY - a.P2.XY).Len < 1 && Math.Abs(e.P1.Z - a.P1.Z - (f.Levels[1].Elev - f.Levels[0].Elev)) < 1 && e.B == a.B && e.H == a.H); if (up is null) continue;
                Assert.Equal(s.Name(a), s.Name(up)); n++;
            }
        Assert.True(n > 30, n.ToString()); Assert.All(s.Live.Of(Cat.Beam), b => Assert.NotEqual("Trau", s.Name(b)));
    }

    [Fact]
    public async Task Heavy_top_steel_at_a_plastic_hinge_gets_the_bottom_steel_that_allows_it()
    {
        // tërmeti ×1.9: ρ sipër kalon dyfishin e ρmax pa hekur të shtypur (EC8 5.4.3.1.2(4)b), prandaj gjysma poshtë nuk mjafton
        var (p, map, fake) = Sent(); var f = await Pull(map, fake); int ex = f.Cases.IndexOf("EX"); var v = f.Members["T1"].F[ex]; for (int i = 4; i < v.Length; i += 6) v[i] *= 1.9; p.Results = f; var r = Rules(); Pipeline.Detail(p, r, new());
        double bd = 300 * (500 - p.Info.CoverBeam - r.StirrupDia - 8), x = Eurocode.RhoMax(0, r.Fck, r.Fyk, r.MuPhi) * bd; var c = Pipeline.Check(p, r, new()).First(k => k.Ids.Contains("T1")); var l = c.Lines.Where(k => k.Name.StartsWith("ρ sipër ≤ ρmax")).ToList(); Assert.Equal(2, l.Count);
        Assert.All(l, k => Assert.True(k.Ok, k.Value + " " + k.Limit)); double Pct(string t) => double.Parse(t.Trim('≤', ' ', '%'), CultureInfo.InvariantCulture) / 100 * bd; double top = Pct(l[0].Value), bot = Pct(l[0].Limit) - x; Assert.True(top > 2 * x, $"{top} {x}"); Assert.True(bot > 0.5 * top + 1, $"{bot} {top}");
    }

    [Fact]
    public async Task A_column_that_is_too_small_says_so_and_a_larger_one_is_found()
    {
        var (p, map, fake) = Sent(); var f = await Pull(map, fake); int ex = f.Cases.IndexOf("EX"); foreach (var v in f.Members["K1"].F[ex].Chunk(6).Select((_, i) => i)) f.Members["K1"].F[ex][v * 6 + 4] = 900; p.Results = f; var r = Rules(); var log = new List<string>(); Pipeline.Detail(p, r, log);
        var c = Pipeline.Check(p, r, log).First(x => x.Ids.Contains("K1")); Assert.Equal(Status.Fail, c.Status); Assert.True(c.Use > 1, $"{c.Use}"); Assert.Equal("N + M", c.UseBy); var k1 = p.Elements.First(e => e.Id == "K1"); var l = SectionSuggest.For(p, r, new ManualFile(), k1, new[] { "K1" }); var ok = l.First(o => o.Ok); Assert.True(ok.B > 500); Assert.InRange(ok.Use, 0.05, 1); Assert.InRange(ok.Nu, 0.001, ok.NuMax);
        var one = SectionSuggest.Try(p, r, new ManualFile(), k1, new[] { "K1" }, ok.B, ok.H); Assert.True(one.Ok); Assert.Equal(ok.Use, one.Use, 3); Assert.Equal(500, k1.B); Assert.False(SectionSuggest.Try(p, r, new ManualFile(), k1, new[] { "K1" }, 450, 450).Ok);
    }

    [Fact]
    public async Task The_storey_drift_is_q_times_the_analysis_displacement()
    {
        var (p, map, fake) = Sent(); var f = p.Results = await Pull(map, fake); var r = Rules(); var d = Assert.Single(ForceDesign.Drifts(p, r)); Assert.Equal("KATI 1", d.Level); Assert.Equal(f.Q * Math.Max(4 + 0, 3), d.Dr, 1); Assert.Equal(d.Dr * 0.5 / 3000, d.Ratio, 6); Assert.True(d.Ok); Assert.Equal(d.Ratio / d.Limit, ForceDesign.DriftUse(f, f.Members["K1"], r), 6);
        Assert.Equal(0, d.Dir); Assert.Null(ForceDesign.DriftAdvice(new[] { d })); var strict = new Urim { SnowS = 0, WindVb = 0, DriftLimit = 0.001 }; var over = Assert.Single(ForceDesign.Drifts(p, strict)); Assert.False(over.Ok); double k = over.Ratio / 0.001; Assert.True(k > 1.1); Assert.StartsWith($"Një kat kalon kufirin, më shumë KATI 1 në drejtimin X: {Num.F(100 * over.Ratio, "0.00")} % nga 0.1 %. Struktura duhet rreth {Num.F(k, "0.0")}–{Num.F(k * k, "0.0")} herë më e ngurtë në X", ForceDesign.DriftAdvice(new[] { over })); f.GammaI = 1.4; Assert.Equal(d.Ratio * 0.8, Assert.Single(ForceDesign.Drifts(p, r)).Ratio, 6);
    }

    // ================================================================= ndryshimet dhe pamja

    [Fact]
    public async Task Changes_after_sending_are_counted_and_the_forces_stay()
    {
        var (p, map, fake) = Sent(); var r = Rules(); var none = map.Since(p, r); Assert.Empty(none.Changed); Assert.Equal((0, false), (none.Gone, none.Loads)); p.Results = await Pull(map, fake); var s = new PlanSession(p, new PlanFile(), null, r);
        Assert.True(s.Do(new PlanOp { Kind = PlanKinds.Section, Ids = new() { "K1" }, B = 400, H = 600, Level = "KATI 1" }).Ok); Assert.Same(p.Results, s.Live.Results); Assert.Equal(new[] { "K1" }, map.Since(s.Live, r).Changed); Assert.True(s.Undo()); Assert.Empty(map.Since(s.Live, r).Changed);
        var less = Room(); less.Elements.RemoveAll(e => e.Id == "T4"); Assert.Equal(1, map.Since(less, r).Gone); Assert.True(map.Since(p, new Urim { SnowS = 0, WindVb = 0, SlabQ = 3 }).Loads); Assert.False(map.Since(p, new Urim { SnowS = 0, WindVb = 0, BeamDiaMain = 18 }).Loads);
        // armimi nuk ndikon te modeli i analizës
        Pipeline.Detail(p, r, new()); Assert.Empty(map.Since(p, r).Changed);
    }

    [Fact]
    public void Columns_of_the_same_type_are_found_with_all_their_storeys()
    {
        var p = new VkProject(); for (int k = 0; k < 4; k++) p.Levels.Add(new Level { Name = $"KATI {k}", Elev = 3000 * k });
        // katër kolona 40×40 në tri kate; e treta ngushtohet te kati i fundit, e katërta ka seksion tjetër
        for (int c = 0; c < 4; c++) for (int k = 0; k < 3; k++) { double b = c == 3 ? 600 : c == 2 && k == 2 ? 300 : 400; p.Elements.Add(new() { Id = $"{c}{k}", Cat = Cat.Column, B = b, H = b, P1 = new(5000 * c, 0, 3000 * k), P2 = new(5000 * c, 0, 3000 * (k + 1)), BaseLevel = $"KATI {k}" }); }
        // te kati i sipërm emri është tjetër (plan tip tjetër): përsëri i ndjekin kolonat e poshtme
        string Name(Element e) => e.B > 500 ? "K2" : e.Id[1] == '0' ? "K1" : "K5"; Element E(string id) => p.Elements.First(e => e.Id == id); var stack = PlanLevel.Stack(p, E("00")); Assert.Equal(new[] { "00", "01", "02" }, stack.Select(x => x.Id));
        var (n, parts) = PlanLevel.Alike(p, E("00"), stack, Name); Assert.Equal(2, n); Assert.Equal(new[] { "10", "11", "12", "20", "21" }, parts.Select(x => x.Id).OrderBy(x => x, StringComparer.Ordinal));
        (n, parts) = PlanLevel.Alike(p, E("00"), new[] { E("02") }, Name); Assert.Equal(1, n); Assert.Equal("12", Assert.Single(parts).Id); Assert.Equal(0, PlanLevel.Alike(p, E("30"), PlanLevel.Stack(p, E("30")), Name).Others);
    }

    [Fact]
    public async Task Diagrams_lie_on_the_axis_of_their_element()
    {
        var (p, map, fake) = Sent(); Assert.Empty(ForceDesign.Diagrams(p, 4)); p.Results = await Pull(map, fake); var my = ForceDesign.Diagrams(p, 4); Assert.Equal(8, my.Count); var t3 = my.First(d => d.E.Id == "T3"); Assert.Equal(6000, t3.At[0].X, 0); Assert.Equal(0, t3.At[^1].X, 0); Assert.All(t3.At, q => Assert.Equal(5000, q.Y, 0)); Assert.Equal(227, t3.Peak, 0);
        var n = ForceDesign.Diagrams(p, 0); Assert.All(n, d => Assert.Equal(Cat.Column, d.E.Cat)); Assert.All(n, d => Assert.True(d.Min.Min() < -600 && d.Max.Max() < 0)); var arc = new Element { Cat = Cat.Beam, P1 = new(0, 0, 0), P2 = new(2000, 0, 0), Path = new() { new(0, 0, 0), new(1000, 1000, 0), new(2000, 0, 0) } }; var mid = ForceDesign.PointAt(arc, 1000 * Math.Sqrt(2)); Assert.Equal(1000, mid.X, 0); Assert.Equal(1000, mid.Y, 0);
    }

    [Theory]
    [InlineData(0, 0, false, "")]
    [InlineData(1, 0, false, "1 element ndryshoi")]
    [InlineData(4, 1, false, "5 elemente ndryshuan")]
    [InlineData(0, 0, true, "Ngarkesat ndryshuan")]
    [InlineData(5, 0, true, "5 elemente dhe ngarkesat ndryshuan")]
    public void What_changed_after_the_sending_in_words(int changed, int gone, bool loads, string text) => Assert.Equal(text, MidasMap.SinceText(changed, gone, loads));
}
