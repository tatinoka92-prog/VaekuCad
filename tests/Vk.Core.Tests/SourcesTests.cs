using Vk.Core.Checks;
using Vk.Core;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

public class SourcesTests
{
    /// <summary>Formati që shkruan revit/vk_cadexport.cs (JW).</summary>
    const string RevitSample = """
    {"schema":"vk-cad/1","source":"revit","info":{"name":"TEST1","object":"OBJEKT PROVE","location":"","investor":"","engineer":"","date":"","concrete":"C35/45"},
     "levels":[{"name":"THEMELI","elev":-500},{"name":"KATI 1","elev":3000}],
     "grids":[{"name":"1","a":[0,-1000],"b":[0,1000]},{"name":"A","a":[-1000,0],"b":[1000,0]}],
     "elements":[
      {"id":"101","cat":"Column","mark":"K7","type":"K 40x40","b":400,"h":400,"p1":[0,0,-500],"p2":[0,0,3000],"angle":0,"baseLevel":"THEMELI","topLevel":"KATI 1",
       "rebar":[
        {"id":"9001","dia":20,"count":3,"spacing":136,"shape":"tjeter","length":4200,"curve":[[-400,-153,-450],[-153,-153,-450],[-153,-153,2950],[-100,-153,2950]],"dist":[272,0,0],"comment":"K7","partition":"G1","mark":"1"},
        {"id":"9002","dia":20,"count":3,"spacing":136,"shape":"tjeter","length":4200,"curve":[[-400,153,-450],[-153,153,-450],[-153,153,2950],[-100,153,2950]],"dist":[272,0,0],"comment":"K7","partition":"G1","mark":"1"},
        {"id":"9003","dia":8,"count":20,"spacing":150,"shape":"stafe","length":1500,"curve":[[-166,-166,-400],[166,-166,-400],[166,166,-400],[-166,166,-400],[-166,-166,-400]],"dist":[0,0,2850],"comment":"K7","partition":"G1","mark":"2"}
       ]},
      {"id":"201","cat":"Foundation","mark":"","type":"Radier 50","b":500,"outline":[[-2000,-2000,-500],[2000,-2000,-500],[2000,2000,-500],[-2000,2000,-500]],"rebar":[]}
     ]}
    """;

    /// <summary>Hapja në formë C ka perimetër më të gjatë se soleta: eksporti i vjetër e jepte si kontur të jashtëm.</summary>
    [Fact]
    public void Slab_with_swapped_loops_gets_its_real_outline()
    {
        const string c = "[1000,1000,3000],[9000,1000,3000],[9000,7000,3000],[1000,7000,3000],[1000,6000,3000],[8000,6000,3000],[8000,2000,3000],[1000,2000,3000]", o = "[0,0,3000],[10000,0,3000],[10000,8000,3000],[0,8000,3000]";
        var path = Path.Combine(Path.GetTempPath(), $"vk_{Guid.NewGuid():N}.json");
        foreach (var (a, b) in new[] { (c, o), (o, c) })
        {
            File.WriteAllText(path, RevitSample.Replace("\"elements\":[", $$"""
                "elements":[{"id":"301","cat":"Slab","type":"S20","b":200,"outline":[{{a}}],"holes":[[{{b}}]],"rebar":[]},
                """));
            var s = Pipeline.Load(path, null, new List<string>()).Elements.First(e => e.Id == "301");
            Assert.Equal(4, s.Outline.Count); Assert.Equal(8, Assert.Single(s.Holes).Count);
        }
        File.Delete(path);
    }

    [Fact]
    public void LoadsRevitExportFormat()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vk_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, RevitSample);
        var log = new List<string>();
        var p = Pipeline.Load(path, null, log);
        Assert.Equal("C35/45", p.Info.Concrete);
        var col = Assert.Single(p.Of(Cat.Column));
        Assert.Equal("K7", col.Mark);
        Assert.Equal(3, col.Rebar.Count);
        Assert.Equal(BarRole.Long, col.Rebar[0].Role);
        Assert.Equal(BarRole.Stirrup, col.Rebar[2].Role);

        // RG-11 "Mbahet": armimi nga Revit nuk preket nga rregullat
        var keep = new Urim { RevitRebar = true };
        Pipeline.Detail(p, keep, log);
        Assert.Equal(3, col.Rebar.Count);
        Assert.All(col.Rebar, x => Assert.Equal("", x.Origin));
        var sheets = Pipeline.ColumnSheets(p, keep, log);
        var sh = Assert.Single(sheets);
        Assert.Contains("K7", sh.Title);

        // pa të: hekuri i modeluar rri mënjanë dhe kolonën e armon programi
        Pipeline.Detail(p, Urim.Default, log);
        Assert.NotEmpty(col.Rebar);
        Assert.DoesNotContain(col.Rebar, x => x.Origin.Length == 0);
        Assert.Equal(3, col.Aside!.Count);
        File.Delete(path);
    }

    /// <summary>Profili dhe kapiteli siç i shkruan vk_cadexport.cs (ProfileOf / CapitalOf).</summary>
    [Fact]
    public void LoadsRevitProfileAndCapital()
    {
        const string json = """
        {"schema":"vk-cad/1","source":"revit","info":{"name":"T","concrete":"C30/37"},
         "levels":[{"name":"THEMELI","elev":-500},{"name":"KATI 1","elev":3200}],
         "grids":[{"name":"1","a":[0,-1000],"b":[0,1000]},{"name":"A","a":[-1000,0],"b":[1000,0]}],
         "elements":[
          {"id":"1","cat":"Column","mark":"","type":"KR 60","b":600,"h":600,"p1":[0,0,-500],"p2":[0,0,3200],"angle":0,"baseLevel":"THEMELI","topLevel":"KATI 1",
           "profile":{"kind":"Circle","d":600},
           "capital":{"kind":"kapitel","b":1500,"h":1500,"depth":450,"round":true,"source":"revit: KAPITEL KONIK"},"rebar":[]},
          {"id":"2","cat":"Column","mark":"","type":"KL","b":800,"h":800,"p1":[6000,0,-500],"p2":[6000,0,3200],"angle":0,"baseLevel":"THEMELI","topLevel":"KATI 1",
           "profile":{"kind":"Polygon","outline":[[-400,-400],[400,-400],[400,-100],[-100,-100],[-100,400],[-400,400]]},"rebar":[]},
          {"id":"3","cat":"Slab","mark":"","type":"S25","b":250,"outline":[[-3000,-3000,3200],[9000,-3000,3200],[9000,3000,3200],[-3000,3000,3200]],"rebar":[]}
         ]}
        """;
        var path = Path.Combine(Path.GetTempPath(), $"vk_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        var log = new List<string>();
        var p = Pipeline.Load(path, null, log);
        var cols = p.Of(Cat.Column).OrderBy(c => c.P1.X).ToList();
        Assert.Equal(ShapeKind.Circle, Section.Of(cols[0]).Kind);
        Assert.True(cols[0].Capital is { HasHead: true, Round: true, Depth: 450 });
        Assert.Equal("L", Section.Of(cols[1]).Name);
        Pipeline.Detail(p, Urim.Default, log);
        Assert.Contains(cols[0].Rebar, r => r.Shape == "rreth");
        Assert.Contains(cols[0].Rebar, r => r.Partition == ColumnDetailer.CapitalPartition);
        Assert.NotEmpty(cols[1].Rebar);
        File.Delete(path);
    }

    [Fact]
    public void LoadsMidasRawTablesAndDesign()
    {
        var dir = Directory.CreateTempSubdirectory("midas").FullName;
        File.WriteAllText(Path.Combine(dir, "UNIT.json"), """{"UNIT":{"1":{"FORCE":"KN","DIST":"M"}}}""");
        File.WriteAllText(Path.Combine(dir, "NODE.json"), """{"NODE":{"1":{"X":0,"Y":0,"Z":0},"2":{"X":0,"Y":0,"Z":3.2},"3":{"X":0,"Y":0,"Z":6.4},"4":{"X":6,"Y":0,"Z":3.2}}}""");
        File.WriteAllText(Path.Combine(dir, "ELEM.json"), """
            {"ELEM":{"1":{"TYPE":"BEAM","MATL":1,"SECT":1,"NODE":[1,2,0,0,0,0,0,0],"ANGLE":0},
                     "2":{"TYPE":"BEAM","MATL":1,"SECT":1,"NODE":[2,3,0,0,0,0,0,0],"ANGLE":0},
                     "3":{"TYPE":"BEAM","MATL":1,"SECT":2,"NODE":[2,4,0,0,0,0,0,0],"ANGLE":0}}}
            """);
        File.WriteAllText(Path.Combine(dir, "SECT.json"), """
            {"SECT":{"1":{"SECTTYPE":"DBUSER","SECT_NAME":"K 40x60","SECT_BEFORE":{"SHAPE":"SB","SECT_I":{"vSIZE":[0.6,0.4]}}},
                     "2":{"SECTTYPE":"DBUSER","SECT_NAME":"T 30x50","SECT_BEFORE":{"SHAPE":"SB","SECT_I":{"vSIZE":[0.5,0.3]}}}}}
            """);
        File.WriteAllText(Path.Combine(dir, "STOR.json"), """{"STOR":{"1":{"STORY_NAME":"PERDHE","STORY_LEVEL":0},"2":{"STORY_NAME":"KATI 1","STORY_LEVEL":3.2},"3":{"STORY_NAME":"TARACA","STORY_LEVEL":6.4}}}""");
        File.WriteAllText(Path.Combine(dir, "DESIGN_CD-TABLE.json"), """{"CD":{"HEAD":["MEMB","Section","Ast","N_Ed"],"DATA":[[1,"K 40x60",0.0031,1250.5],[1,"K 40x60",0.0029,820],[2,"K 40x60",0.0024,600]]}}""");

        var log = new List<string>();
        var p = MidasSource.Load(dir, log);
        var cols = p.Of(Cat.Column).OrderBy(c => c.P1.Z).ToList();
        Assert.Equal(2, cols.Count);
        Assert.Equal(3100, cols[0].Req!.AsLong, 0);
        Assert.Equal(2400, cols[1].Req!.AsLong, 0);
        Assert.Equal(1250, cols[0].Req!.NEd, 0);          // N_Ed (kN): max dhe min nga rreshtat e elementit (rrumbullakosur)
        Assert.Equal(820, cols[0].Req!.NEdMin, 0);
        Assert.Equal(600, cols[1].Req!.NEd, 0);
        Assert.Equal(600, cols[0].B + cols[0].H - 400, 0);
        Assert.Single(p.Of(Cat.Beam));
        Assert.Equal(3, p.Levels.Count);
        Assert.NotEmpty(p.Grids);

        Pipeline.Detail(p, Urim.Default, log);
        double asProv = cols[0].Rebar.Where(r => r.Role == BarRole.Long).Sum(r => r.Count * Urim.Area(r.Dia));
        Assert.True(asProv >= 3100);
        Directory.Delete(dir, true);
    }

    [Fact]
    public void MidasColumnForcesAreReadAndThePluginDesignsTheColumn()
    {
        var dir = Directory.CreateTempSubdirectory("midasf").FullName;
        File.WriteAllText(Path.Combine(dir, "UNIT.json"), """{"UNIT":{"1":{"FORCE":"KN","DIST":"M"}}}""");
        File.WriteAllText(Path.Combine(dir, "NODE.json"), """{"NODE":{"1":{"X":0,"Y":0,"Z":0},"2":{"X":0,"Y":0,"Z":3.2},"3":{"X":0,"Y":0,"Z":6.4},"4":{"X":6,"Y":0,"Z":3.2}}}""");
        // elementi 2 është i kthyer (I lart): skaji i poshtëm i katit është PartJ
        File.WriteAllText(Path.Combine(dir, "ELEM.json"), """
            {"ELEM":{"1":{"TYPE":"BEAM","MATL":1,"SECT":1,"NODE":[1,2,0,0,0,0,0,0],"ANGLE":0},
                     "2":{"TYPE":"BEAM","MATL":1,"SECT":1,"NODE":[3,2,0,0,0,0,0,0],"ANGLE":0},
                     "3":{"TYPE":"BEAM","MATL":1,"SECT":2,"NODE":[2,4,0,0,0,0,0,0],"ANGLE":0}}}
            """);
        File.WriteAllText(Path.Combine(dir, "SECT.json"), """
            {"SECT":{"1":{"SECTTYPE":"DBUSER","SECT_NAME":"K 40x60","SECT_BEFORE":{"SHAPE":"SB","SECT_I":{"vSIZE":[0.6,0.4]}}},
                     "2":{"SECTTYPE":"DBUSER","SECT_NAME":"T 30x50","SECT_BEFORE":{"SHAPE":"SB","SECT_I":{"vSIZE":[0.5,0.3]}}}}}
            """);
        File.WriteAllText(Path.Combine(dir, "STOR.json"), """{"STOR":{"1":{"STORY_NAME":"PERDHE","STORY_LEVEL":0},"2":{"STORY_NAME":"KATI 1","STORY_LEVEL":3.2},"3":{"STORY_NAME":"TARACA","STORY_LEVEL":6.4}}}""");
        File.WriteAllText(Path.Combine(dir, "STLD.json"), """{"STLD":{"1":{"NAME":"DL","TYPE":"D"},"2":{"NAME":"LL","TYPE":"L"}}}""");
        File.WriteAllText(Path.Combine(dir, "LCOM-CONC.json"), """
            {"LCOM-CONC":{"1":{"NAME":"cLCB1","ACTIVE":"STRENGTH","vCOMB":[{"ANAL":"ST","LCNAME":"DL","FACTOR":1.35},{"ANAL":"ST","LCNAME":"LL","FACTOR":1.5}]},
                          "2":{"NAME":"cLCB2","ACTIVE":"STRENGTH","vCOMB":[{"ANAL":"ST","LCNAME":"DL","FACTOR":1},{"ANAL":"RS","LCNAME":"RX","FACTOR":1}]}}}
            """);
        // MIDAS: Axial negativ = shtypje; mbështjellëset e spektrit si (CBC:max) / (CBC:min); edhe raste të thjeshta që hidhen
        File.WriteAllText(Path.Combine(dir, MidasSource.ForcesFile), """
            {"VK_FORCAT_KOLONAT":{"FORCE":"kN","DIST":"m","HEAD":["Index","Elem","Load","Part","Axial","Shear-y","Shear-z","Torsion","Moment-y","Moment-z"],
             "DATA":[[1,1,"DL(ST)","I[1]",-900,0,0,0,1,1],
                     [2,1,"cLCB1(CBC)","I[1]",-1450,4,10,0,22,8],[3,1,"cLCB1(CBC)","J[2]",-1420,4,10,0,-18,-6],
                     [4,1,"cLCB2(CBC:max)","I[1]",-700,60,140,0,310,150],[5,1,"cLCB2(CBC:max)","J[2]",-680,60,140,0,190,90],
                     [6,1,"cLCB2(CBC:min)","I[1]",-1300,-60,-140,0,-300,-140],[7,1,"cLCB2(CBC:min)","J[2]",-1280,-60,-140,0,-180,-80],
                     [8,2,"cLCB1(CBC)","I[3]",-640,2,5,0,30,12],[9,2,"cLCB1(CBC)","J[2]",-660,2,5,0,-40,-15]]}}
            """);

        var log = new List<string>();
        var p = MidasSource.Load(dir, log);
        var cols = p.Of(Cat.Column).OrderBy(c => c.P1.Z).ToList();
        Assert.Equal(2, cols.Count);
        var f0 = cols[0].Req!.Forces!;
        Assert.Equal(6, f0.Count);                                         // 3 ngarkime × 2 skaje, pa DL(ST)
        Assert.Equal(1450, f0.First(f => f.Combo == "cLCB1(CBC)" && f.End == "I").N, 0);
        Assert.Equal(140, f0.First(f => f.Combo == "cLCB2(CBC:max)" && f.End == "I").Vb, 0);   // Shear-z sipas b
        Assert.True(f0.Where(f => f.Combo.StartsWith("cLCB2")).All(f => f.Seismic));
        Assert.False(f0.First(f => f.Combo == "cLCB1(CBC)").Seismic);
        Assert.Equal(1300, cols[0].Req!.NEd, 0);                           // shtypja max në kombinimet sizmike
        Assert.Equal(680, cols[0].Req!.NEdMin, 0);
        // elementi i kthyer: skaji i poshtëm (I i katit) = PartJ i MIDAS-it
        Assert.Equal(-40, cols[1].Req!.Forces!.First(f => f.End == "I").Mb, 0);
        Assert.Contains(log, l => l.Contains("pluginu i projekton vetë"));

        Pipeline.Detail(p, Urim.Default, log);
        var q = cols[0].Req!;
        Assert.Equal(ColumnAnalysis.SourceTag, q.Source);
        Assert.NotNull(q.Analysis);
        Assert.True(q.Analysis!.AsStrength > 0);
        var chk = Checker.Run(p, Urim.Default, Cat.Column).First(c => c.Ids.Contains(cols[0].Id));
        var bi = chk.Lines.First(l => l.Name.StartsWith("Përkulja biaksiale"));
        Assert.True(bi.Ok, bi.Value);
        Assert.Contains("cLCB2", bi.Name);
        Assert.Contains(chk.Lines, l => l.Name.StartsWith("Hollësia"));
        Directory.Delete(dir, true);
    }

    [Fact]
    public void ApiKeyFromEnvFile()
    {
        var f = Path.GetTempFileName();
        File.WriteAllText(f, "# MIDAS\nMAPI_KEY=\"abc123\"\n");
        var old = Environment.GetEnvironmentVariable("MAPI_KEY");
        Environment.SetEnvironmentVariable("MAPI_KEY", null);
        Assert.Equal("abc123", MidasSource.ApiKey(f));
        Environment.SetEnvironmentVariable("MAPI_KEY", old);
        File.Delete(f);
    }

    [Theory]
    [InlineData(".env", "\uFEFFMAPI_KEY=k-001\n", "k-001")]
    [InlineData(".env", "export MAPI_KEY='k-002' # komenti\n", "k-002")]
    [InlineData(".env", "MAPI-Key: k-003\n", "k-003")]
    [InlineData(".env", "$env:MAPI_KEY = \"k-004\"\n", "k-004")]
    [InlineData(".env", "OTHER=x\nAPI_KEY=k-005\n", "k-005")]
    [InlineData("keys.txt", "openai: zzz\nMIDAS API KEY: k-006\n", "k-006")]
    [InlineData("keys.txt", "API_KEY=zzz\n", null)]
    [InlineData(".env", "MAPI_KEY=\n# MAPI_KEY=old\n", null)]
    public void KeyFoundInManyFileFormats(string name, string text, string? key)
    {
        var dir = Path.Combine(Path.GetTempPath(), "vkkey_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var f = Path.Combine(dir, name);
        File.WriteAllText(f, text);
        Assert.Equal(key, MidasSource.KeyIn(f));
        var old = Environment.GetEnvironmentVariable("MAPI_KEY");
        Environment.SetEnvironmentVariable("MAPI_KEY", null);
        var empty = Path.Combine(dir, "bosh.env");
        File.WriteAllText(empty, "# pa çelës\n");
        Assert.Equal(key is null ? null : f, MidasSource.KeyFile(new[] { empty, Path.Combine(dir, "mungon.env"), f }));
        Environment.SetEnvironmentVariable("MAPI_KEY", old);
        Directory.Delete(dir, true);
    }

    [Theory]
    [InlineData("K 40x60", 600, 400)]
    [InlineData("C0.4x0.6", 600, 400)]
    [InlineData("T 300X500", 500, 300)]
    public void SizeFromName(string name, double h, double b)
    {
        var (hh, bb) = MidasSource.SizeFromName(name);
        Assert.Equal(h, hh, 0); Assert.Equal(b, bb, 0);
    }
}
