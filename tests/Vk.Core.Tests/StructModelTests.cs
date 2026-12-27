using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Modeli analitik i gjithë ndërtesës, ngarkesat e tij dhe dërgimi te MIDAS (me një server të rremë që ruan çfarë merr).</summary>
public class StructModelTests
{
    static Element Col(string id, double x, double y, double b = 500, double h = 500, double z0 = 0, double z1 = 3000) => new() { Id = id, Mark = id, Cat = Cat.Column, B = b, H = h, P1 = new P3(x, y, z0), P2 = new P3(x, y, z1) };
    static Element Beam(string id, double x1, double y1, double x2, double y2, double b = 300, double h = 500, double z = 3000) => new() { Id = id, Mark = id, Cat = Cat.Beam, B = b, H = h, P1 = new P3(x1, y1, z), P2 = new P3(x2, y2, z) };
    static Element Slab(string id, double x0, double y0, double x1, double y1, double t = 200, double z = 3000) => new() { Id = id, Mark = id, Cat = Cat.Slab, Type = "S20", B = t, Outline = new() { new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z) } };
    static VkProject New(params Element[] els) { var p = new VkProject(); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 }); p.Elements.AddRange(els); return p; }

    /// <summary>Një dhomë 6 × 5 m mbi 4 kolona; <paramref name="e"/> = sa jashtë qendrës së kolonave janë trarët.</summary>
    static VkProject Room(double e = 0) => New(Col("K1", 0, 0), Col("K2", 6000, 0), Col("K3", 6000, 5000), Col("K4", 0, 5000),
        Beam("T1", 0, -e, 6000, -e), Beam("T2", 6000 + e, 0, 6000 + e, 5000), Beam("T3", 6000, 5000 + e, 0, 5000 + e), Beam("T4", -e, 5000, -e, 0), Slab("S1", 150 - e, 150 - e, 5850 + e, 4850 + e));
    static Urim Rules() => new() { SnowS = 0, WindVb = 0 };
    static double SlabArea(StructModel m) => m.Plates.Where(p => p.Cat == Cat.Slab).Sum(p => p.Area) / 1e6;

    // ================================================================= rrjeta

    [Fact]
    public void The_mesh_keeps_the_area_and_leaves_no_loose_node_on_an_edge()
    {
        var pts = new List<P2> { new(0, 0), new(6000, 0), new(6000, 4500), new(0, 4500), new(2300, 4500) }; var m = MeshPlan.Of(pts, new[] { (0, 1), (1, 2), (2, 4), (4, 3), (3, 0) }, 500, _ => 1);
        double area = m.Faces.Sum(f => Math.Abs(Geo.Area(f.Select(i => m.Pts[i]).ToList()))) / 1e6; Assert.Equal(27.0, area, 3);
        Assert.All(m.Faces, f => Assert.True(Geo.Area(f.Select(i => m.Pts[i]).ToList()) > 0)); Assert.Equal(pts, m.Pts.Take(5));
        // çdo brinjë e brendshme ka saktësisht dy pllaka, brinja e skajit një
        var count = new Dictionary<(int, int), int>(); foreach (var f in m.Faces) for (int i = 0; i < f.Length; i++) { int a = f[i], b = f[(i + 1) % f.Length]; var k = (Math.Min(a, b), Math.Max(a, b)); count[k] = count.GetValueOrDefault(k) + 1; }
        foreach (var ((a, b), n) in count) { P2 c = (m.Pts[a] + m.Pts[b]) / 2; bool rim = c.X < 1 || c.X > 5999 || c.Y < 1 || c.Y > 4499; Assert.Equal(rim ? 1 : 2, n); }
    }

    // ================================================================= modeli

    [Fact]
    public void A_room_has_one_connected_model_with_the_weight_of_its_concrete()
    {
        var p = Room(); var m = StructModel.Of(p, Rules()); Assert.DoesNotContain(m.Issues, i => i.Kind != IssueKind.Solved); Assert.Equal(30, SlabArea(m), 1); Assert.Equal(4, m.Fixed.Count); Assert.Empty(m.Springs);
        Assert.InRange(m.ModelWeight / m.Concrete, 0.97, 1.03); Assert.Equal(m.Nodes.Count, m.Nodes.Select(n => (Math.Round(n.P.X), Math.Round(n.P.Y), Math.Round(n.P.Z))).Distinct().Count());
        foreach (var id in new[] { "K1", "K2", "K3", "K4", "T1", "T2", "T3", "T4", "S1" }) Assert.NotEmpty(m.Of(id));
        // trau ndahet te çdo nyje e rrjetës së soletës: pllaka dhe trau punojnë bashkë
        var used = m.Plates.SelectMany(x => x.N).ToHashSet(); Assert.All(m.Bars.Where(b => b.Elem == "T1"), b => { Assert.Contains(b.A, used); Assert.Contains(b.B, used); });
    }

    [Theory]
    [InlineData(100)]
    [InlineData(150)]
    [InlineData(200)]
    public void Facade_beams_outside_the_column_axis_still_close_the_slab_field(double e)
    {
        var m = StructModel.Of(Room(e), Rules()); Assert.DoesNotContain(m.Issues, i => i.Kind == IssueKind.Error || i.Text.Contains("rrjetë")); Assert.NotEmpty(m.Rigids);
        double a = (6 + 2 * e / 1000) * (5 + 2 * e / 1000); Assert.InRange(SlabArea(m), a - 0.6, a + 0.1); Assert.InRange(m.ModelWeight / m.Concrete, 0.95, 1.05);
        // një nyje e varur ka vetëm një nyje kryesore dhe nuk është vetë kryesore
        var slaves = m.Rigids.SelectMany(r => r.Slaves).ToList(); Assert.Equal(slaves.Count, slaves.Distinct().Count()); Assert.DoesNotContain(m.Rigids, r => slaves.Contains(r.Master));
    }

    [Fact]
    public void A_slab_that_touches_nothing_is_an_error_and_stops_the_sending()
    {
        var p = Room(); p.Elements.Add(Slab("S9", 9000, 0, 11000, 2000)); var m = StructModel.Of(p, Rules());
        var i = Assert.Single(m.Issues, x => x.Kind == IssueKind.Error); Assert.Contains("S9", i.Elems); var c = MidasSend.Before(m); Assert.Contains(c, x => !x.Ok && x.Stops); Assert.All(MidasSend.Before(StructModel.Of(Room(), Rules())), x => Assert.True(x.Ok, x.Text));
    }

    [Fact]
    public void Every_demo_building_gives_a_model_without_errors_and_with_its_own_weight()
    {
        foreach (var (name, p) in new[] { ("plans", Demo.Plans()), ("walls", Demo.Walls()), ("organic", Demo.PlansOrganic()), ("joists", Demo.Joists()), ("towers", Demo.Towers()), ("footings", Demo.Footings()), ("wing", Demo.Wing()), ("wallcols", Demo.WallColumns()) })
        {
            var m = StructModel.Of(p, new Urim()); Assert.True(m.Issues.All(i => i.Kind == IssueKind.Solved), $"{name}: {string.Join("; ", m.Issues.Where(i => i.Kind != IssueKind.Solved).Select(i => i.Text))}");
            Assert.True(Math.Abs(m.ModelWeight / m.Concrete - 1) < 0.05, $"{name}: {m.ModelWeight:0} / {m.Concrete:0}");
        }
    }

    // ================================================================= ngarkesat

    [Fact]
    public void The_field_loads_reach_the_plates_and_the_wall_line_keeps_its_total()
    {
        var p = Room(); var r = Rules(); var lv = p.Levels[1]; var m0 = StructModel.Of(p, r); double a = SlabArea(m0); Assert.Equal(r.SlabG2 * a, m0.Total("G2"), 1); Assert.Equal(r.SlabQ * a, m0.Total("QA"), 1); Assert.DoesNotContain(m0.Cases, c => c.Name == "G3");
        (p.Loads ??= new()).Add(new LoadItem { Id = "N1", Kind = LoadKinds.Line, Levels = new() { lv.Id }, Pts = new() { new P2(1000, 700), new P2(4000, 3200) }, G = 8 }); var m = StructModel.Of(p, r);
        double len = new P2(3000, 2500).Len / 1000; Assert.Equal(8 * len, m.Total("G3"), 2);
        // edhe qendra e forcës mbetet ku u vizatua vija
        var f = m.NodeLoads.Where(x => x.Key.Case == "G3").Select(x => (P: m.At(x.Key.Node), F: -x.Value.Z)).ToList(); double s = f.Sum(x => x.F); Assert.Equal(2500, f.Sum(x => x.F * x.P.X) / s, 0); Assert.Equal(1950, f.Sum(x => x.F * x.P.Y) / s, 0);
    }

    [Fact]
    public void Combinations_follow_the_eurocode_and_the_torsion_has_no_resultant()
    {
        var m = StructModel.Of(Room(), new Urim()); var ulsQ = m.Combos.First(c => c.Name == "SGJK1").Parts.ToDictionary(x => x.Case, x => x.F); Assert.Equal(1.35, ulsQ["G1"]); Assert.Equal(1.35, ulsQ["G2"]); Assert.Equal(1.5, ulsQ["QA"]); Assert.Equal(0.75, ulsQ["S"], 3);
        var siz = m.Combos.Where(c => c.Kind == "SIZ").ToList(); Assert.Equal(16, siz.Count); foreach (var c in siz) { var d = c.Parts.ToDictionary(x => x.Case, x => x.F); Assert.Equal(1, d["G1"]); Assert.Equal(0.3, d["QA"], 3); Assert.Equal(1.3, Math.Abs(d["EX"]) + Math.Abs(d["EY"]), 3); }
        foreach (var c in new[] { "TX", "TY" }) { var f = m.NodeLoads.Where(x => x.Key.Case == c).Select(x => x.Value).ToList(); Assert.NotEmpty(f); Assert.Equal(0, f.Sum(x => x.X), 6); Assert.Equal(0, f.Sum(x => x.Y), 6); }
    }

    /// <summary>Fundi i gropës së ashensorit rri mbi tokë si radieri; muri mes dy ashensorëve, që nis prej tij, nuk ngulet.</summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public void The_bottom_of_the_lift_pit_stands_on_the_ground(int lifts, bool apart)
    {
        var p = Demo.Walls(2, lifts, apart); var m = StructModel.Of(p, Urim.Default.For(p.Info)); Assert.Empty(m.Fixed); var pits = m.Plates.Where(q => q.Cat == Cat.Slab || q.Cat == Cat.Foundation).Where(q => q.N.All(n => m.At(n).Z < -6000)).ToList();
        Assert.True(pits.Select(q => q.Elem).Distinct().Count() >= 2); Assert.All(pits, q => Assert.All(q.N, n => Assert.Contains(n, m.Springs.Keys)));
    }

    [Fact]
    public void The_design_spectrum_has_the_values_of_EC8_3_2_2_5()
    {
        var r = new Urim { SeismicAg = 0.25, GroundType = "C", SpectrumQ = 3, ImportanceI = 1 }; double s = 0.25 * 1.15;
        Assert.Equal(s * 2 / 3, StructLoads.Sd(0, r), 5); Assert.Equal(s * 2.5 / 3, StructLoads.Sd(0.4, r), 5); Assert.Equal(s * 2.5 / 3 * 0.6 / 1.2, StructLoads.Sd(1.2, r), 5); Assert.Equal(0.2 * 0.25, StructLoads.Sd(4, r), 5);
    }

    // ================================================================= tabelat e MIDAS

    static Dictionary<string, JsonObject> Read(List<MidasTable> l) => l.GroupBy(t => t.Path.ToUpperInvariant()[4..]).ToDictionary(g => g.Key, g => { var o = new JsonObject(); foreach (var t in g) foreach (var (k, v) in JsonNode.Parse(t.Json)!["Assign"]!.AsObject()) o[k] = v!.DeepClone(); return o; });

    [Fact]
    public void Every_reference_in_the_tables_points_to_something_that_was_sent_before()
    {
        var m = StructModel.Of(Demo.Plans(), new Urim()); var l = MidasExport.Tables(m, new Urim()); var t = Read(l);
        Assert.Equal(m.Nodes.Count, t["NODE"].Count); Assert.Equal(m.Bars.Count + m.Plates.Count, t["ELEM"].Count); Assert.True(l.All(x => x.Count <= 4000)); var order = l.Select(x => Array.IndexOf(MidasExport.Steps, x.Step)).ToList(); Assert.Equal(order.OrderBy(x => x), order);
        foreach (var (_, e) in t["ELEM"]) { bool beam = (string)e!["TYPE"]! == "BEAM"; Assert.True(t["MATL"].ContainsKey(e["MATL"]!.ToString())); Assert.True(t[beam ? "SECT" : "THIK"].ContainsKey(e["SECT"]!.ToString())); Assert.All(e["NODE"]!.AsArray(), n => Assert.True(t["NODE"].ContainsKey(n!.ToString()))); }
        var cases = t["STLD"].Select(x => (string)x.Value!["NAME"]!).ToHashSet(); foreach (string k in new[] { "CNLD", "PRES" }) foreach (var (id, v) in t[k]) { Assert.True(t[k == "PRES" ? "ELEM" : "NODE"].ContainsKey(id)); Assert.All(v!["ITEMS"]!.AsArray(), i => Assert.Contains((string)i!["LCNAME"]!, cases)); }
        var known = cases.Concat(new[] { "EX", "EY" }).ToHashSet(); foreach (var (_, c) in t["LCOM-GEN"]) { foreach (var x in c!["vCOMB"]!.AsArray()) Assert.Contains((string)x!["LCNAME"]!, known); known.Add((string)c["NAME"]!); }
        Assert.Equal(m.Springs.Count, t["NSPR"].Count); Assert.Equal(m.Springs.Count + m.Fixed.Count, t["CONS"].Count);
    }

    [Fact]
    public void No_load_is_sent_with_the_value_zero()
    {
        // MIDAS e refuzon: "Load value has(have) been incorrectly entered". Te godina simetrike përdredhja e rastit është zero në nyjen e qendrës.
        var m = StructModel.Of(Demo.Piles(), new Urim()); var t = Read(MidasExport.Tables(m, new Urim())); string[] f = { "FX", "FY", "FZ" };
        foreach (var (_, v) in t["CNLD"]) { var l = v!["ITEMS"]!.AsArray(); Assert.NotEmpty(l); Assert.All(l, i => Assert.Contains(f, k => (double)i![k]! != 0)); }
        foreach (var (_, v) in t["PRES"]) Assert.All(v!["ITEMS"]!.AsArray(), i => Assert.NotEqual(0, (double)i!["FORCES"]![0]!)); Assert.Contains(m.Cases, c => c.Name == "TX");
        // masa vetëm sipas X dhe Y ("Convert to X, Y"), format jo më shumë se lëvizjet e lira
        Assert.Equal(2, (int)t["STYP"]["1"]!["SMASS"]!); Assert.Equal("XY", (string)t["LTOM"]["1"]!["DIR"]!); Assert.InRange((int)t["EIGV"]["1"]!["iFREQ"]!, 12, 60); Assert.True(m.TwistT > 0); Assert.Equal(0, StructModel.Of(Demo.Towers(), new Urim()).TwistT);
    }

    [Fact]
    public void The_sent_model_reads_back_as_the_same_columns()
    {
        // boshtet dhe seksionet: ajo që dërgohet lexohet nga vetë programi si kolona 60 × 40 (b sipas X)
        var p = Room(); p.Elements.RemoveAll(e => e.Id == "K1"); p.Elements.Add(Col("K1", 0, 0, 600, 400)); var m = StructModel.Of(p, Rules()); var t = Read(MidasExport.Tables(m, Rules()));
        var bar = m.Bars.First(b => b.Elem == "K1"); var s = t["SECT"][bar.Sec.ToString()]!["SECT_BEFORE"]!["SECT_I"]!["vSIZE"]!.AsArray(); Assert.Equal(0.6, (double)s[0]!, 3); Assert.Equal(0.4, (double)s[1]!, 3); Assert.Equal(0, bar.Angle);
    }

    [Fact]
    public void Every_name_fits_what_midas_accepts()
    {
        // MIDAS i vërtetë nuk e pranoi "C30/37 pllaka trav": emri i materialit ka deri 16 shkronja
        foreach (var p in new[] { Demo.Plans(), Demo.Towers(), Demo.Models(), Demo.PlansOrganic() })
        {
            var t = Read(MidasExport.Tables(StructModel.Of(p, new Urim()), new Urim()));
            foreach (var (table, field) in new[] { ("MATL", "NAME"), ("SECT", "SECT_NAME"), ("THIK", "NAME"), ("STLD", "NAME"), ("LCOM-GEN", "NAME"), ("LCOM-CONC", "NAME"), ("STOR", "STORY_NAME") })
            {
                var names = t[table].Select(x => (string)x.Value![field]!).ToList(); Assert.All(names, n => { Assert.InRange(n.Length, 1, MidasExport.MaxName); Assert.All(n, c => Assert.True(char.IsAscii(c), n)); }); Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            }
        }
        // katet pranohen vetëm me të gjitha fushat e MIDAS-it, edhe ato që mbeten zero
        var tier = Read(MidasExport.Tables(StructModel.Of(Room(), Rules()), Rules()))["STOR"].First().Value!.AsObject(); foreach (var k in new[] { "WIND_FLOOR_WIDTH_X", "WIND_ECCENT_Y", "SEIS_ACC_ECCENT_X", "SEIS_INHERENT_ECCENT_Y", "SEIS_TORSIONAL_AMP_FACTOR_X" }) Assert.True(tier.ContainsKey(k), k);
        var used = new HashSet<string>(); Assert.Equal("KULLA B TARRACA", MidasExport.Name("KULLA B · TARRACA B", used)); Assert.Equal("KULLA B TARRAC~2", MidasExport.Name("KULLA B · TARRACA", used)); Assert.Equal("K e zbrazet 120x", MidasExport.Name("K e zbrazët 120x120/25", used));
    }

    // ================================================================= dërgimi

    /// <summary>MIDAS i rremë: ruan tabelat, i kthen mbrapsht dhe mund të refuzojë një prej tyre.</summary>
    sealed class Fake : HttpMessageHandler
    {
        public readonly Dictionary<string, JsonObject> Db = new(StringComparer.OrdinalIgnoreCase); public readonly List<string> Calls = new(); public string Refuse = "", Lose = ""; public int Down; public bool Odd;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            string path = r.RequestUri!.AbsolutePath["/gen/".Length..]; Calls.Add($"{r.Method} {path}"); HttpResponseMessage Say(HttpStatusCode c, string b) => new(c) { Content = new StringContent(b, Encoding.UTF8, "application/json") };
            if (r.Method == HttpMethod.Get) { string t = path[3..]; if (t == "UNIT") return Say(HttpStatusCode.OK, "{\"UNIT\":{\"1\":{\"FORCE\":\"KN\",\"DIST\":\"M\"}}}"); if (Odd) return Say(HttpStatusCode.OK, "{\"message\":\"busy\"}"); return Say(HttpStatusCode.OK, Db.TryGetValue(t, out var o) && o.Count > 0 ? new JsonObject { [t] = o.DeepClone() }.ToJsonString() : "{\"message\":\"\"}"); }
            var body = JsonNode.Parse(await r.Content!.ReadAsStringAsync(ct))!; if (Down > 0 && path == "db/NODE") { Down--; throw new HttpRequestException("lidhja u ndërpre"); }
            if (Refuse.Length > 0 && path.EndsWith(Refuse, StringComparison.OrdinalIgnoreCase)) return Say(HttpStatusCode.BadRequest, "{\"error\":{\"message\":\"wrong data\"}}");
            if (path.StartsWith("db/")) { string t = path[3..]; if (!Db.TryGetValue(t, out var o)) Db[t] = o = new(); foreach (var (k, v) in body["Assign"]!.AsObject()) if (t != Lose || o.Count < 5) o[k] = v!.DeepClone(); }
            return Say(HttpStatusCode.OK, "{\"message\":\"MIDAS GEN NX command complete\"}");
        }
    }
    const string Key = "prove1234567890"; static List<MidasTable> Small() => MidasExport.Tables(StructModel.Of(Room(), Rules()), Rules());
    static Task<MidasSend.Result> Go(Fake f, string save = "", bool analyse = true, IProgress<MidasProgress>? pr = null) => MidasSend.RunAsync(Key, null, Small(), save, analyse, pr, f, default, TimeSpan.Zero);
    sealed class Log : IProgress<MidasProgress> { public readonly List<MidasProgress> L = new(); public void Report(MidasProgress p) => L.Add(p); }

    [Fact]
    public async Task The_model_goes_into_the_empty_document_is_read_back_saved_and_analysed()
    {
        var f = new Fake(); var log = new Log(); var r = await Go(f, @"C:\prova\Objekti.mgbx", true, log); Assert.True(r.Analysed); Assert.Equal(@"C:\prova\Objekti.mgbx", r.File); Assert.Empty(r.Notes); Assert.Equal(r.Nodes, f.Db["NODE"].Count); Assert.Equal(r.Elements, f.Db["ELEM"].Count);
        Assert.Equal("POST doc/ANAL", f.Calls[^1]); Assert.Equal("POST doc/SAVEAS", f.Calls[^2]); Assert.DoesNotContain(f.Calls, c => c.Contains("doc/NEW") || c.StartsWith("DELETE")); foreach (string s in MidasExport.Steps) Assert.Contains(log.L, x => x.Step == s && x.Done == x.Total);
    }

    [Fact]
    public async Task A_document_that_already_has_a_model_is_never_touched()
    {
        var f = new Fake(); f.Db["NODE"] = new JsonObject { ["1"] = new JsonObject { ["X"] = 0 } }; var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Go(f)); Assert.Contains("nuk preket", ex.Message); Assert.All(f.Calls, c => Assert.StartsWith("GET", c));
        // as një përgjigje që nuk kuptohet nuk merret si dokument bosh
        f = new Fake { Odd = true }; await Assert.ThrowsAsync<InvalidOperationException>(() => Go(f)); Assert.All(f.Calls, c => Assert.StartsWith("GET", c));
    }

    [Fact]
    public async Task A_refused_table_stops_the_sending_and_says_which_one()
    {
        var f = new Fake { Refuse = "CONS" }; var ex = await Assert.ThrowsAsync<MidasSend.RejectedException>(() => Go(f, "C:\\a.mgbx")); Assert.Equal("/db/CONS", ex.Table); Assert.Contains("wrong data", ex.Message); Assert.Contains("përgjysmuar", ex.Message); Assert.DoesNotContain(f.Calls, c => c.Contains("doc/"));
        // një tabelë e refuzuar para nyjeve e lë dokumentin bosh: thuhet ashtu dhe dërgimi mund të përsëritet aty
        f = new Fake { Refuse = "MATL" }; ex = await Assert.ThrowsAsync<MidasSend.RejectedException>(() => Go(f)); Assert.Contains("ende bosh", ex.Message); f.Refuse = ""; Assert.True((await Go(f)).Analysed);
        // kombinimet e projektimit nuk e ndalin: modeli është i plotë edhe pa to
        f = new Fake { Refuse = "LCOM-CONC" }; var r = await Go(f); Assert.True(r.Analysed); Assert.Contains("LCOM-CONC", Assert.Single(r.Notes));
    }

    [Fact]
    public async Task A_lost_connection_is_tried_again_and_missing_rows_are_noticed()
    {
        var f = new Fake { Down = 2 }; var r = await Go(f); Assert.Equal(r.Nodes, f.Db["NODE"].Count); await Assert.ThrowsAsync<HttpRequestException>(() => Go(new Fake { Down = 3 }));
        var ex = await Assert.ThrowsAsync<MidasSend.RejectedException>(() => Go(new Fake { Lose = "NODE" })); Assert.Contains("u gjetën 5", ex.Message);
    }

    [Fact]
    public async Task When_the_file_cannot_be_saved_the_analysis_waits_for_the_user()
    {
        var f = new Fake { Refuse = "SAVEAS" }; var r = await Go(f, "Z:\\nuk-ka\\a.mgbx"); Assert.False(r.Analysed); Assert.Equal("", r.File); Assert.Contains("Save As", Assert.Single(r.Notes)); Assert.DoesNotContain(f.Calls, c => c.Contains("ANAL"));
    }

    // ================================================================= zgjidhjet e hapit 4 dhe harta e numrave

    static PlanSession Open(VkProject p) => new(p, new PlanFile(), null, new Urim { SnowS = 0, WindVb = 0 });
    static StructModel Model(PlanSession s) => StructModel.Of(s.Live, s.Rules);

    [Fact]
    public void A_beam_that_stops_short_of_the_wall_is_asked_and_reaches_it_with_one_click()
    {
        // trau T5 niset nga trau T1 dhe mbaron 12 cm para traut T3
        var p = Room(); p.Elements.Add(Beam("T5", 3000, 0, 3000, 4730)); var s = Open(p); var i = Assert.Single(Model(s).Issues, x => x.Kind == IssueKind.Ask); Assert.Equal(IssueCode.BeamEnd, i.Code); Assert.Equal("T5", i.Elems[0]); Assert.Contains("12 cm para traut", i.Text);
        var f = PlanFixes.For(s, i); Assert.StartsWith("Zgjate te trau", f[0].Text); Assert.True(f[0].Main); Assert.Equal("Lëre konsol", f[1].Text);
        Assert.True(s.Do(f[0].Ops).Ok); Assert.Equal(5000, s.Live.Elements.First(e => e.Id == "T5").P2.Y, 0); Assert.DoesNotContain(Model(s).Issues, x => x.Kind != IssueKind.Solved);
        // zbrapsja e kthen; "Lëre konsol" e pranon pa e ndryshuar traun
        s.Undo(); var j = Assert.Single(Model(s).Issues, x => x.Kind == IssueKind.Ask); Assert.True(s.Do(PlanFixes.For(s, j)[1].Ops).Ok); var m = Model(s); Assert.DoesNotContain(m.Issues, x => x.Kind == IssueKind.Ask); Assert.True(m.Issues.Single(x => x.Code == IssueCode.BeamEnd).Accepted); Assert.Equal(4730, s.Live.Elements.First(e => e.Id == "T5").P2.Y, 0);
        Assert.True(s.Do(PlanFixes.Reopen(s, j)).Ok); Assert.Single(Model(s).Issues, x => x.Kind == IssueKind.Ask);
    }

    [Fact]
    public void A_real_cantilever_is_not_asked()
    {
        var p = Room(); p.Elements.Add(Beam("T5", 6000, 0, 7800, 0)); Assert.DoesNotContain(StructModel.Of(p, Rules()).Issues, x => x.Kind == IssueKind.Ask);
    }

    [Fact]
    public void A_missing_storey_of_a_column_is_added_down_to_what_carries_it()
    {
        // tre kate; kolona K9 mungon te kati i mesit dhe poshtë saj ka një kolonë
        var p = Room(); p.Levels.Add(new Level { Name = "KATI 2", Elev = 6000 }); p.Levels.Add(new Level { Name = "KATI 3", Elev = 9000 });
        foreach (var (z, n) in new[] { (6000.0, "a"), (9000.0, "b") }) { foreach (var e in Room().Elements) { e.Id += n; double d = z - 3000; e.P1 = e.P1 with { Z = e.P1.Z + d }; e.P2 = e.P2 with { Z = e.P2.Z + d }; e.Outline = e.Outline.Select(q => q with { Z = q.Z + d }).ToList(); p.Elements.Add(e); } }
        p.Elements.Add(Col("K9", 3000, 2500)); p.Elements.Add(Col("K9b", 3000, 2500, 400, 600, 6000, 9000)); p.Elements.Last().Angle = Math.PI / 6;
        p.Elements.RemoveAll(e => e.Id is "S1a"); var s = Open(p); var i = Assert.Single(Model(s).Issues, x => x.Kind == IssueKind.Error && x.Code == IssueCode.ColumnAir); Assert.Equal("K9b", i.Elems[0]);
        var f = PlanFixes.For(s, i); Assert.Equal("Shto kolonën", f[0].Text); Assert.True(s.Do(f[0].Ops).Ok); var c = s.Live.Of(Cat.Column).Single(e => e.Id.StartsWith("vk")); Assert.Equal((3000.0, 6000.0, 400.0, 600.0), (c.P1.Z, c.P2.Z, c.B, c.H)); Assert.Equal(Math.PI / 6, c.Angle, 4);
        Assert.DoesNotContain(Model(s).Issues, x => x.Kind == IssueKind.Error);
    }

    [Fact]
    public void A_loose_slab_can_stay_out_of_midas_and_come_back()
    {
        var p = Room(); p.Elements.Add(Slab("S9", 20000, 0, 23000, 3000)); var s = Open(p); var m = Model(s); var i = Assert.Single(m.Issues, x => x.Kind == IssueKind.Error); Assert.Equal(IssueCode.Loose, i.Code); Assert.Contains(MidasSend.Before(m), c => !c.Ok && c.Stops);
        var skip = PlanFixes.For(s, i).Single(f => f.Text == "Mos e dërgo"); Assert.False(skip.Main); Assert.True(s.Do(skip.Ops).Ok); var o = Model(s); Assert.DoesNotContain(o.Plates, x => x.Elem == "S9"); Assert.DoesNotContain(MidasSend.Before(o), c => !c.Ok); Assert.Contains(s.Live.Elements, e => e.Id == "S9");
        // ruhet te projekti dhe kthehet me një klik
        var file = System.Text.Json.JsonSerializer.Deserialize<PlanFile>(System.Text.Json.JsonSerializer.Serialize(s.File, VkJson.Options), VkJson.Options)!; Assert.Equal(new[] { "S9" }, new PlanSession(p, file, null, s.Rules).Live.Midas!.Skip);
        Assert.True(s.Do(PlanFixes.Back(s, "S9")).Ok); Assert.Null(s.Live.Midas); Assert.Contains(Model(s).Issues, x => x.Kind == IssueKind.Error);
    }

    [Fact]
    public void Accept_all_applies_only_the_main_fixes_as_one_step()
    {
        var p = Room(); p.Elements.Add(Beam("T5", 2000, 0, 2000, 4730)); p.Elements.Add(Beam("T6", 4000, 0, 4000, 4700)); p.Elements.Add(Slab("S9", 20000, 0, 23000, 3000)); var s = Open(p); var ops = PlanFixes.Proposed(s, Model(s).Issues); Assert.Equal(2, ops.Count);
        Assert.True(s.Do(ops).Ok); Assert.Single(s.File.Steps()); Assert.Equal(IssueCode.Loose, Assert.Single(Model(s).Issues, x => x.Kind != IssueKind.Solved).Code); s.Undo(); Assert.Empty(s.File.Ops);
    }

    [Fact]
    public void What_was_solved_is_listed_by_kind()
    {
        var m = StructModel.Of(Room(200), Rules()); var b = Assert.Single(m.Solved, x => x.Title == "Trarët te kolonat"); Assert.Equal(8, b.Count); Assert.Contains("deri 20 cm", b.Text);
        Assert.Contains(StructModel.Of(Demo.Plans(), Urim.Default).Solved, x => x.Title == "Shkallët dhe rampat");
    }

    [Fact]
    public void The_number_map_follows_each_element_from_its_start()
    {
        var p = Demo.Plans(); var m = StructModel.Of(p, Urim.Default); var map = MidasMap.Of(m, p, new DateTime(2026, 1, 2)); Assert.Equal(m.Bars.Count + m.Plates.Count, map.Bars.Values.Sum(l => l.Count) + map.Plates.Values.Sum(l => l.Count));
        foreach (var (id, l) in map.Bars)
        {
            var e = p.Elements.First(x => x.Id == id); double last = -1; foreach (int n in l) { var b = m.Bars.First(x => x.Id == n); double d = (((m.At(b.A) + m.At(b.B)) * 0.5) - e.P1).Len; Assert.True(d > last); last = d; }
        }
        var dir = Directory.CreateTempSubdirectory("vkmap").FullName; try { map.Save(dir); var back = MidasMap.Load(dir)!; Assert.Equal(map.Bars.Count, back.Bars.Count); Assert.Equal(map.Combos["SGJK1"], back.Combos["SGJK1"]); Assert.Null(MidasMap.Load(Path.Combine(dir, "nuk-ka"))); } finally { Directory.Delete(dir, true); }
    }
}
