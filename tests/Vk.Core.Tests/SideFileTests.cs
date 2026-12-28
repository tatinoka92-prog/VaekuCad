using System.Text.Json;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Report;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Skedarët e ndryshimeve që nuk lexohen: asnjë nuk humbet pa u thënë dhe asnjë i zënë nuk zëvendësohet me një bosh.</summary>
public sealed class SideFileTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("vk_side_").FullName;
    string F(string name) => Path.Combine(_dir, name);
    public void Dispose() => Directory.Delete(_dir, true);

    /// <summary>Çdo skedar i projektit që lexohet kur hapet, me leximin e vet.</summary>
    static readonly (string Name, Func<string?, object?> Load)[] All =
    {
        ("vk_manual.json", ManualFile.Load), (PlanFile.FileName, PlanFile.Load), (ProjectFile.FileName, ProjectFile.Load), (WorkFolder.SheetsName, SheetOptions.Load),
        (MidasForces.FileName, MidasForces.Read), (MidasMap.FileName, MidasMap.Read), (ReportInput.FileName, ReportInput.Read),
    };

    [Fact]
    public void A_damaged_file_is_kept_and_said()
    {
        Assert.Equal(WorkFolder.Side.Where(n => n != RuleStore.FileName).Order(), All.Select(a => a.Name).Order());     // rregullat e prishura e ndalin hapjen vetë
        string keep = F("projekti");
        foreach (var (name, load) in All)
        {
            var log = new List<string>(); Assert.Same(name, SideFile.Load(F(name), p => { load(p); return name; }, () => "bosh", "këtë", log)); Assert.Empty(log);      // pa skedar: asgjë për të thënë
            File.WriteAllText(F(name), "{ \"columns\": [ gjysmë");
            Assert.Equal("bosh", SideFile.Load(F(name), p => { load(p); return name; }, () => "bosh", "këtë", log, keep, "Godina_"));
            var line = Assert.Single(log); Assert.StartsWith($"{Pipeline.Warn}{name} nuk u lexua", line); Assert.EndsWith("Projekti u hap pa këtë.", line);
            var copy = Path.Combine(keep, "Godina_" + name + ".prishur"); Assert.Contains("kopja te " + copy, line); Assert.Equal("{ \"columns\": [ gjysmë", File.ReadAllText(copy));
        }
        // hapja e dytë nuk e shumon kopjen; një prishje tjetër nuk e zëvendëson të parën
        var l = new List<string>(); void Again() => SideFile.Load(F("vk_manual.json"), ManualFile.Load, () => new ManualFile(), "hekurin me dorë", l, keep, "Godina_");
        Again(); Assert.Equal(All.Length, Directory.GetFiles(keep).Length); File.WriteAllText(F("vk_manual.json"), "tjetër"); Again();
        Assert.Equal("tjetër", File.ReadAllText(Path.Combine(keep, "Godina_vk_manual.json.prishur2"))); Assert.Equal("{ \"columns\": [ gjysmë", File.ReadAllText(Path.Combine(keep, "Godina_vk_manual.json.prishur")));
    }

    [Fact]
    public void A_copy_that_failed_is_not_promised()
    {
        File.WriteAllText(F("vk_manual.json"), "x"); File.WriteAllText(F("zene"), ""); var log = new List<string>();
        SideFile.Load(F("vk_manual.json"), ManualFile.Load, () => new ManualFile(), "hekurin me dorë", log, F("zene"));      // dosja nuk krijohet dot: kopja del pranë skedarit
        Assert.Contains("kopja te " + F("vk_manual.json.prishur"), Assert.Single(log)); log.Clear();
        SideFile.Load<ManualFile>(F("nuk_ka.json"), _ => throw new JsonException("x"), () => new ManualFile(), "hekurin me dorë", log); Assert.Contains("kopja nuk u bë dot", Assert.Single(log));
    }

    [Fact]
    public void A_busy_file_is_tried_again_and_then_stops_the_opening()
    {
        File.WriteAllText(F("vk_manual.json"), "{\"columns\":[{\"target\":\"K1\",\"long\":\"8Ø16\"}]}"); int n = 0; var log = new List<string>();
        ManualFile Busy(string? p, int until) => ++n < until ? throw new IOException("e mban një program tjetër") : ManualFile.Load(p);
        Assert.Single(SideFile.Load(F("vk_manual.json"), p => Busy(p, 3), () => new ManualFile(), "hekurin me dorë", log).Columns); Assert.Equal(3, n); Assert.Empty(log);
        var ex = Assert.Throws<IOException>(() => SideFile.Load(F("vk_manual.json"), p => Busy(p, 99), () => new ManualFile(), "hekuri me dorë", log, tries: 2));
        Assert.Contains("Projekti nuk u hap, që hekuri me dorë të mos humbasë", ex.Message); Assert.Empty(log); Assert.Empty(Directory.GetFiles(_dir, "*.prishur"));
    }

    [Fact]
    public void Empty_lists_and_rows_do_not_break_the_program()
    {
        File.WriteAllText(F("m.json"), "{\"columns\":null,\"beams\":[null],\"walls\":null,\"slabs\":null,\"edits\":[{\"kind\":\"tra\",\"values\":null}],\"drawn\":null}");
        var m = ManualFile.Load(F("m.json")); Assert.Empty(m.Columns); Assert.Empty(m.Beams); Assert.Empty(m.Walls); Assert.Empty(m.Slabs); Assert.Empty(m.Drawn); Assert.Empty(m.Get("tra", ""));
        File.WriteAllText(F("p.json"), "{\"ops\":null}"); Assert.Empty(PlanFile.Load(F("p.json")).Ops); File.WriteAllText(F("p.json"), "{\"ops\":[null]}"); Assert.Empty(PlanFile.Load(F("p.json")).Ops);
        File.WriteAllText(F("s.json"), "{\"perMark\":null,\"moves\":null,\"groups\":null,\"details\":null,\"pages\":null}"); var o = SheetOptions.Load(F("s.json")); Assert.False(o.Picked("K1")); Assert.Empty(o.Groups); Assert.Empty(o.Details);
        File.WriteAllText(F("r.json"), "{\"values\":null,\"skip\":null}"); Assert.Equal("", ReportInput.Read(F("r.json"))["uji"]);
    }

    [Fact]
    public void Forces_that_are_not_whole_are_an_error_not_a_silence()
    {
        var f = new MidasForces { Cases = { "DL", "LL" }, Types = { "D" } }; f.Save(_dir);
        Assert.Null(MidasForces.Load(_dir)); Assert.Throws<JsonException>(() => MidasForces.Read(F(MidasForces.FileName))); Assert.Null(MidasForces.Read(F("s'ka.json")));
    }
}
