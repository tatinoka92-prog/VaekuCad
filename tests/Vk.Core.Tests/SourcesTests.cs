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

        // armimi nga Revit nuk preket nga rregullat
        Pipeline.Detail(p, Urim.Default, log);
        Assert.Equal(3, col.Rebar.Count);
        var sheets = Pipeline.ColumnSheets(p, Urim.Default, log);
        var sh = Assert.Single(sheets);
        Assert.Contains("K7", sh.Title);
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
