using System.Net;
using System.Text.Json;
using Vk.Core.Edit;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Marrja e modelit nga MIDAS-i te dosja raw: tabelat zëvendësohen të gjitha ose aspak, dhe ndryshimet e një ndërtese nuk kalojnë te një tjetër.</summary>
public sealed class MidasFolderTests : IDisposable
{
    readonly string _root = Directory.CreateTempSubdirectory("vk_raw_").FullName;
    string Raw => Path.Combine(_root, "raw");
    string F(string name) => Path.Combine(Raw, name);
    public void Dispose() => Directory.Delete(_root, true);

    /// <summary>MIDAS i rremë: një kornizë nx × 2 kolona, 2 kate; <see cref="Off"/> = tabelat që nuk i jep.</summary>
    sealed class Fake : HttpMessageHandler
    {
        public string Name = "GODINA A"; public double Step = 6; public int Nx = 3; public bool Forces = true;
        public readonly Dictionary<string, HttpStatusCode> Off = new();
        public Action<string>? Before;
        readonly Dictionary<string, object> _nodes = new(), _elems = new(); readonly List<int> _cols = new();
        void Build()
        {
            _nodes.Clear(); _elems.Clear(); _cols.Clear(); int n = 0, e = 0;
            for (int k = 0; k <= 2; k++) for (int y = 0; y < 2; y++) for (int x = 0; x < Nx; x++) _nodes[$"{++n}"] = new { X = x * Step, Y = y * 5.0, Z = 3.2 * k };
            for (int k = 0; k < 2; k++) for (int i = 1; i <= 2 * Nx; i++) { _cols.Add(++e); _elems[$"{e}"] = new { TYPE = "BEAM", MATL = 1, SECT = 1, NODE = new[] { i + 2 * Nx * k, i + 2 * Nx * (k + 1), 0, 0 }, ANGLE = 0 }; }
        }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Build(); var t = r.RequestUri!.AbsolutePath.Split('/')[^1]; Before?.Invoke(t);
            static string J(string name, object rows) => JsonSerializer.Serialize(new Dictionary<string, object> { [name] = rows });
            if (Off.TryGetValue(t, out var c)) return Reply(c, "{\"message\":\"no data\"}");
            string? body = t switch
            {
                "UNIT" => """{"UNIT":{"1":{"FORCE":"KN","DIST":"M"}}}""",
                "NODE" => J(t, _nodes), "ELEM" => J(t, _elems),
                "SECT" => """{"SECT":{"1":{"SECTTYPE":"DBUSER","SECT_NAME":"K 40x50","SECT_BEFORE":{"SHAPE":"SB","SECT_I":{"vSIZE":[0.5,0.4]}}}}}""",
                "STOR" => """{"STOR":{"1":{"STORY_NAME":"PERDHE","STORY_LEVEL":0},"2":{"STORY_NAME":"KATI 1","STORY_LEVEL":3.2},"3":{"STORY_NAME":"TARACA","STORY_LEVEL":6.4}}}""",
                "PJCF" => J(t, new Dictionary<string, object> { ["1"] = new { PROJECT = Name } }),
                "LCOM-CONC" => """{"LCOM-CONC":{"1":{"NAME":"cLCB1","ACTIVE":"STRENGTH","vCOMB":[{"ANAL":"ST","LCNAME":"DL","FACTOR":1.35}]}}}""",
                "table" when Forces => J("VK", new { FORCE = "kN", DIST = "m", HEAD = new[] { "Index", "Elem", "Load", "Part", "Axial", "Shear-y", "Shear-z", "Torsion", "Moment-y", "Moment-z" },
                    DATA = _cols.SelectMany(i => new[] { new object[] { i, i, "cLCB1(CBC)", "I[1]", -900, 4, 10, 0, 60, 20 }, new object[] { i, i, "cLCB1(CBC)", "J[2]", -880, 4, 10, 0, -50, -15 } }).ToArray() }),
                _ => null,
            };
            return body is null ? Reply(HttpStatusCode.NotFound, "{\"message\":\"no data\"}") : Reply(HttpStatusCode.OK, body);
            static Task<HttpResponseMessage> Reply(HttpStatusCode c, string b) => Task.FromResult(new HttpResponseMessage(c) { Content = new StringContent(b) });
        }
    }

    Task<List<string>> Pull(Fake f) => MidasSource.PullAsync(Raw, key: "abcDEF123456", handler: f);
    Dictionary<string, string> Files(string dir) => Directory.GetFiles(dir).ToDictionary(f => Path.GetFileName(f)!, File.ReadAllText);

    [Fact]
    public async Task Tables_that_do_not_come_this_time_do_not_stay_from_the_old_model()
    {
        var got = await Pull(new Fake()); Assert.Contains("forcat e kolonave (24 rreshta)", got); Assert.DoesNotContain(got, x => x.StartsWith(Pipeline.Warn));
        var first = Files(Raw); Assert.Contains(MidasSource.ForcesFile, first.Keys); Assert.False(Directory.Exists(MidasFolder.Previous(Raw)));
        var log = new List<string>(); Assert.All(MidasSource.Load(Raw, log).Of(Cat.Column), c => Assert.NotNull(c.Req)); Assert.DoesNotContain(log, x => x.StartsWith(Pipeline.Warn));
        // i njëjti model, analiza e pabërë dhe pa kate: as forcat, as katet e vjetra
        var g = new Fake { Forces = false }; g.Off["STOR"] = HttpStatusCode.InternalServerError;
        got = await Pull(g);
        Assert.Contains(got, x => x.StartsWith(Pipeline.Warn + "pa forca kolonash (analiza nuk është bërë)")); Assert.Contains(got, x => x.StartsWith(Pipeline.Warn) && x.Contains("STOR"));
        Assert.False(File.Exists(F(MidasSource.ForcesFile))); Assert.False(File.Exists(F("STOR.json"))); Assert.True(File.Exists(F("NODE.json")));
        Assert.Equal(first, Files(MidasFolder.Previous(Raw)));
        log.Clear(); Assert.All(MidasSource.Load(Raw, log).Of(Cat.Column), c => Assert.Null(c.Req)); Assert.Contains(log, x => x.StartsWith(Pipeline.Warn + "pa forca kolonash"));
        Assert.Equal(new[] { "raw", "raw_para" }, Directory.GetFileSystemEntries(_root).Select(Path.GetFileName).Order());     // asgjë tjetër nuk mbetet pranë
    }

    [Theory]
    [InlineData("NODE", 404)] [InlineData("ELEM", 500)] [InlineData("SECT", 404)] [InlineData("SECT", 500)]
    public async Task Without_the_model_nothing_changes(string table, int code)
    {
        await Pull(new Fake()); File.WriteAllText(F("vk_manual.json"), "{}"); var before = Files(Raw);
        var f = new Fake { Step = 7 }; f.Off[table] = (HttpStatusCode)code;
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Pull(f)); Assert.Contains(table, ex.Message); Assert.Contains("nuk u prekën", ex.Message);
        Assert.Equal(before, Files(Raw)); Assert.Equal(new[] { "raw" }, Directory.GetFileSystemEntries(_root).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("STOR")] [InlineData("table")]
    public async Task A_link_that_breaks_half_way_leaves_the_folder_as_it_was(string at)
    {
        await Pull(new Fake()); var before = Files(Raw);
        await Assert.ThrowsAsync<TaskCanceledException>(() => Pull(new Fake { Step = 7, Before = t => { if (t == at) throw new TaskCanceledException(); } }));
        Assert.Equal(before, Files(Raw)); Assert.Equal(new[] { "raw" }, Directory.GetFileSystemEntries(_root).Select(Path.GetFileName));
    }

    [Fact]
    public async Task A_swap_cut_in_the_middle_is_finished_by_the_next_reading()
    {
        await Pull(new Fake()); var old = Files(Raw); await Pull(new Fake { Nx = 4, Forces = false }); var now = Files(Raw);
        // sikur kompjuteri u fik: tabelat e reja gati, te dosja vetëm njëra prej tyre
        foreach (var f in Directory.GetFiles(Raw)) File.Delete(f); foreach (var (n, t) in old) File.WriteAllText(F(n), t);
        Directory.CreateDirectory(Raw + ".gati"); foreach (var (n, t) in now) File.WriteAllText(Path.Combine(Raw + ".gati", n), t); File.WriteAllText(F("NODE.json"), now["NODE.json"]);
        Assert.Equal(16, MidasSource.Load(Raw, new List<string>()).Of(Cat.Column).Count());
        Assert.Equal(now, Files(Raw)); Assert.False(Directory.Exists(Raw + ".gati"));
    }

    [Fact]
    public async Task Edits_of_another_building_are_put_aside_and_never_deleted()
    {
        await Pull(new Fake()); File.WriteAllText(F("vk_manual.json"), "{\"columns\":[]}"); File.WriteAllText(F(PlanFile.FileName), "{\"ops\":[]}"); File.WriteAllText(F("projektimi.json"), "[1]");
        // e njëjta ndërtesë me një kampatë më shumë... numrat ndryshojnë; me të njëjtët numra dhe emër tjetër mbeten
        var got = await Pull(new Fake { Name = "GODINA A v2" }); Assert.True(File.Exists(F("vk_manual.json"))); Assert.DoesNotContain(got, x => x.StartsWith(Pipeline.Warn));
        got = await Pull(new Fake { Name = "GODINA B", Step = 7.5, Nx = 5 });
        var warn = Assert.Single(got, x => x.StartsWith(Pipeline.Warn)); Assert.Contains("vk_manual.json", warn); Assert.Contains(PlanFile.FileName, warn);
        Assert.False(File.Exists(F("vk_manual.json"))); Assert.False(File.Exists(F("projektimi.json")));
        var kept = Assert.Single(Directory.GetDirectories(Raw)); Assert.StartsWith("para_", Path.GetFileName(kept));
        Assert.Equal(new[] { "projektimi.json", "vk_manual.json", PlanFile.FileName }.Order(), Directory.GetFiles(kept).Select(Path.GetFileName).Order()); Assert.Equal("{\"columns\":[]}", File.ReadAllText(Path.Combine(kept, "vk_manual.json")));
    }

    [Fact]
    public async Task Edits_beside_a_Revit_model_belong_to_it()
    {
        await Pull(new Fake()); File.WriteAllText(F("vk_manual.json"), "{}"); File.WriteAllText(F(WorkFolder.RevitName), "{}");
        await Pull(new Fake { Name = "GODINA B", Step = 7.5, Nx = 5 }); Assert.True(File.Exists(F("vk_manual.json")));
    }

    [Fact]
    public async Task A_table_with_another_name_does_not_cover_the_new_one()
    {
        await Pull(new Fake()); File.Move(F("NODE.json"), F("zz_nyjet.json"));
        await Pull(new Fake { Nx = 4 }); Assert.False(File.Exists(F("zz_nyjet.json"))); Assert.Equal(16, MidasSource.Load(Raw, new List<string>()).Of(Cat.Column).Count());
        Assert.Single(Directory.GetFiles(Raw, "zz_nyjet.json", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task The_same_building_is_known_when_it_changes_a_little()
    {
        await Pull(new Fake()); string b = Path.Combine(_root, "b"); Directory.CreateDirectory(b);
        foreach (var f in Directory.GetFiles(Raw)) File.Copy(f, Path.Combine(b, Path.GetFileName(f)));
        Assert.True(MidasFolder.Same(Raw, b));
        // MIDAS-i te milimetrat, dhe dy kolona pa forma të njohura: e njëjta
        var n = JsonDocument.Parse(File.ReadAllText(F("NODE.json"))).RootElement.GetProperty("NODE").EnumerateObject().ToDictionary(x => x.Name, x => (object)new { X = x.Value.GetProperty("X").GetDouble() * 1000, Y = x.Value.GetProperty("Y").GetDouble() * 1000, Z = x.Value.GetProperty("Z").GetDouble() * 1000 });
        File.WriteAllText(Path.Combine(b, "NODE.json"), JsonSerializer.Serialize(new { NODE = n })); File.WriteAllText(Path.Combine(b, "UNIT.json"), """{"UNIT":{"1":{"FORCE":"KN","DIST":"MM"}}}""");
        Assert.True(MidasFolder.Same(Raw, b));
        File.Delete(Path.Combine(b, "ELEM.json")); Assert.False(MidasFolder.Same(Raw, b)); Assert.False(MidasFolder.Same(Raw, Path.Combine(_root, "s'ka")));
    }
}
