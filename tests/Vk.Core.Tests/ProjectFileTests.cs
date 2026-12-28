using System.IO.Compression;
using System.Text.Json;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Skedari .vaeku, dosja e punës, ruajtja e sigurt dhe rikuperimi pas një mbylljeje të papritur.</summary>
public sealed class ProjectFileTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("vaeku_").FullName;
    public void Dispose() => Directory.Delete(_dir, true);
    string F(params string[] p) => Path.Combine(p.Prepend(_dir).ToArray());
    string Root => F("Punimi");
    static bool Dead(int pid, DateTime at) => false;
    static bool Live(int pid, DateTime at) => true;

    /// <summary>Burimi siç vjen nga Revit-i dhe MIDAS-i, me ndryshime pranë tij.</summary>
    (string Revit, string Midas) Source()
    {
        Directory.CreateDirectory(F("raw"));
        var revit = F("vk_cad.json"); VkJson.Save(Demo.Beams(), revit);
        File.WriteAllText(F("raw", "NODE.json"), """{"NODE":{"1":{"X":0,"Y":0,"Z":0}}}""");
        File.WriteAllText(F("raw", "ELEM.json"), """{"ELEM":{}}""");
        File.WriteAllText(F("raw", "vk_manual.json"), """{"columns":[]}""");
        return (revit, F("raw"));
    }

    static ManualFile Man(string v = "4Ø16") { var m = new ManualFile(); m.Set("tra", "T1|A", new Dictionary<string, string> { ["poshte"] = v }, "T1"); return m; }

    [Fact]
    public void A_project_is_saved_and_opened_with_the_model_and_all_changes()
    {
        var (revit, midas) = Source();
        var w = WorkFolder.Create(Root); w.SetModel(revit, midas);
        Man().Save(Path.Combine(w.Dir, "vk_manual.json"));
        new ProjectFile { Object = "Godina e provës" }.Save(Path.Combine(w.Dir, ProjectFile.FileName));
        File.SetLastWriteTime(Path.Combine(w.Midas!, "NODE.json"), new DateTime(2026, 3, 5, 10, 20, 30));
        var file = F("Projekti im.vaeku");
        ProjectArchive.Save(file, w, new ArchiveHead { Program = "VAEKU struct 1", Name = "Godina e provës", Saved = DateTime.UtcNow });
        Assert.False(File.Exists(file + ".tmp")); Assert.False(File.Exists(file + ".bak"));

        var x = WorkFolder.Create(Root);
        var head = ProjectArchive.Extract(file, x);
        Assert.Equal("Godina e provës", head.Name); Assert.Null(head.Demo);
        Assert.Equal(File.ReadAllBytes(revit), File.ReadAllBytes(x.Revit!));
        Assert.Equal(new[] { "ELEM.json", "NODE.json" }, Directory.GetFiles(x.Midas!).Select(Path.GetFileName).Order());
        Assert.Equal("4Ø16", ManualFile.Load(Path.Combine(x.Dir, "vk_manual.json")).Get("tra", "T1|A")["poshte"]);
        Assert.Equal(w.Stamp(), x.Stamp());
        Assert.Equal(new DateTime(2026, 3, 5, 10, 20, 30), File.GetLastWriteTime(Path.Combine(x.Midas!, "NODE.json")));
        Assert.True(ProjectArchive.Is(file) && ProjectArchive.Is(file + ".bak") && ProjectArchive.IsBackup(file + ".bak") && !ProjectArchive.Is(revit) && !ProjectArchive.IsBackup(file));
        var log = new List<string>();
        Assert.Equal(Pipeline.Load(revit, null, log).Elements.Count, Pipeline.Load(x.Revit, null, log).Elements.Count);
    }

    [Fact]
    public void Saving_again_keeps_the_previous_file_and_a_failed_save_touches_nothing()
    {
        var w = WorkFolder.Create(Root, new WorkState { Demo = "Demo" }); var file = F("a.vaeku");
        var head = new ArchiveHead { Demo = "Demo", Name = "e para" };
        ProjectArchive.Save(file, w, head);
        head.Name = "e dyta"; ProjectArchive.Save(file, w, head);
        Assert.Equal("e dyta", ProjectArchive.Head(file).Name); Assert.Equal("e para", ProjectArchive.Head(file + ".bak").Name);
        // .bak-u i mbetur "vetëm për lexim" nuk e ndal ruajtjen
        File.SetAttributes(file + ".bak", FileAttributes.ReadOnly); ProjectArchive.Save(file, w, head); ProjectArchive.Save(file, w, head);
        Assert.Equal("e dyta", ProjectArchive.Head(file + ".bak").Name); Assert.False(File.GetAttributes(file + ".bak").HasFlag(FileAttributes.ReadOnly));
        // disku nuk e pranon skedarin e ri (këtu: vendi i skedarit mënjanë është një dosje): i vjetri mbetet
        Directory.CreateDirectory(file + ".tmp"); File.WriteAllText(Path.Combine(file + ".tmp", "x"), "");
        head.Name = "e treta";
        Assert.ThrowsAny<Exception>(() => ProjectArchive.Save(file, w, head));
        Assert.Equal("e dyta", ProjectArchive.Head(file).Name);
    }

    [Fact]
    public void Files_that_are_not_projects_are_explained()
    {
        var f = F("x.vaeku"); File.WriteAllText(f, "jo zip");
        var w = WorkFolder.Create(Root);
        Assert.Contains("nuk është projekt", Assert.Throws<InvalidDataException>(() => ProjectArchive.Extract(f, w)).Message);
        File.Delete(f); using (var z = ZipFile.Open(f, ZipArchiveMode.Create)) z.CreateEntry("tjeter.txt");
        Assert.Contains("nuk është projekt", Assert.Throws<InvalidDataException>(() => ProjectArchive.Extract(f, w)).Message);
        void Zip(ArchiveHead h, params (string Name, string Text)[] files)
        {
            File.Delete(f); using var z = ZipFile.Open(f, ZipArchiveMode.Create);
            foreach (var (n, t) in files.Prepend((ProjectArchive.HeadName, JsonSerializer.Serialize(h, VkJson.Options)))) { using var s = new StreamWriter(z.CreateEntry(n).Open()); s.Write(t); }
        }
        Zip(new ArchiveHead { Format = ProjectArchive.Format + 1, Program = "VAEKU struct 9", Demo = "Demo" });
        Assert.Contains("version më të ri (VAEKU struct 9)", Assert.Throws<InvalidDataException>(() => ProjectArchive.Extract(f, w)).Message);
        Zip(new ArchiveHead());
        Assert.Contains("nuk ka model", Assert.Throws<InvalidDataException>(() => ProjectArchive.Extract(f, w)).Message);
        // emrat e huaj nuk dalin jashtë dosjes së punës
        Zip(new ArchiveHead { Demo = "Demo" }, ("../jashte.json", "{}"), ("midas/../../jashte.json", "{}"), ("midas/..\\jashte.json", "{}"), ("tjeter.exe", "x"), ("vk_manual.json", "{}"));
        ProjectArchive.Extract(f, w);
        Assert.Equal(new[] { WorkFolder.StateName, "vk_manual.json" }, Directory.GetFiles(w.Dir, "*", SearchOption.AllDirectories).Select(Path.GetFileName).Order());
        Assert.Empty(Directory.GetFiles(_dir, "jashte*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Only_a_real_change_makes_the_project_unsaved()
    {
        var (revit, midas) = Source();
        var w = WorkFolder.Create(Root); w.SetModel(revit, midas); w.State.SavedStamp = w.Stamp();
        Assert.False(w.Dirty);
        // skedarë pa asgjë brenda, siç i shkruajnë dritaret: nuk është ndryshim
        new ManualFile().Save(Path.Combine(w.Dir, "vk_manual.json"));
        File.WriteAllText(Path.Combine(w.Dir, WorkFolder.SheetsName), JsonSerializer.Serialize(new SheetOptions(), VkJson.Options));
        Assert.False(w.Dirty);
        Man().Save(Path.Combine(w.Dir, "vk_manual.json")); Assert.True(w.Dirty);
        new ManualFile().Save(Path.Combine(w.Dir, "vk_manual.json")); Assert.False(w.Dirty);
        var opt = new SheetOptions(); opt.MoveBlock("K-K-01", "pamja", 5, 0);
        File.WriteAllText(Path.Combine(w.Dir, WorkFolder.SheetsName), JsonSerializer.Serialize(opt, VkJson.Options)); Assert.True(w.Dirty);
        w.State.SavedStamp = w.Stamp(); Assert.False(w.Dirty);
        // modeli i ri nga MIDAS-i: ndryshimet mbeten, tabelat e vjetra ikin
        File.Delete(Path.Combine(midas, "ELEM.json")); File.WriteAllText(Path.Combine(midas, "SECT.json"), "{}");
        w.SetModel(null, midas); Assert.True(w.Dirty);
        Assert.Equal(new[] { "NODE.json", "SECT.json" }, Directory.GetFiles(w.Midas!).Select(Path.GetFileName).Order());
        Assert.NotNull(w.Revit); Assert.True(File.Exists(Path.Combine(w.Dir, WorkFolder.SheetsName)));
    }

    [Fact]
    public void After_a_crash_the_unsaved_work_is_found_and_the_rest_is_cleaned()
    {
        // 1: ndryshime të ruajtura te dritaret, jo te skedari; 2: ndryshime ende në dritare; 3: pa asgjë për të shpëtuar
        var a = WorkFolder.Create(Root, new WorkState { Demo = "Demo", Name = "a" }); a.State.SavedStamp = a.Stamp(); a.SaveState();
        Man().Save(Path.Combine(a.Dir, "vk_manual.json"));
        var b = WorkFolder.Create(Root, new WorkState { LinkRevit = @"C:\p\vk_cad.json", Name = "b" });
        var plan = new PlanFile(); plan.Ops.Add(new PlanOp { Kind = PlanKinds.Move, Ids = new() { "k1" }, Dx = 200, Text = "K1 u zhvendos" });
        b.State.Panel = new PanelDraft("kolonat", "kolonë:k1", "K1", new() { ["shufrat"] = "12Ø20" }); b.State.Plan = new PlanDraft(plan, new PlanNotes()); b.SaveState();
        var c = WorkFolder.Create(Root, new WorkState { Demo = "Demo", Name = "c" }); c.State.SavedStamp = c.Stamp(); c.SaveState();
        Directory.CreateDirectory(Path.Combine(Root, "tjeter"));

        Assert.Empty(WorkFolder.Lost(Root, Live));     // programi punon ende
        Assert.True(Directory.Exists(c.Dir));
        var lost = WorkFolder.Lost(Root, Dead);
        Assert.Equal(new[] { "a", "b" }, lost.Select(w => w.State.Name).Order());
        Assert.False(Directory.Exists(c.Dir)); Assert.True(Directory.Exists(Path.Combine(Root, "tjeter")));
        var bb = lost.Single(w => w.State.Name == "b").State;
        Assert.True(bb.Linked); Assert.Equal("12Ø20", bb.Panel!.Values["shufrat"]); Assert.Equal(200, bb.Plan!.File.Ops.Single().Dx); Assert.Equal("K1 u zhvendos", bb.Plan.File.Ops[0].Text);
        // dosja kalon te programi i ri: nuk ofrohet më
        foreach (var w in lost) { w.Mine(); w.SaveState(); }
        Assert.Empty(WorkFolder.Lost(Root));
        foreach (var w in lost) w.Delete();
        Assert.Empty(WorkFolder.Lost(Root, Dead));
    }

    [Fact]
    public void The_same_file_open_in_another_program_is_noticed()
    {
        var w = WorkFolder.Create(Root, new WorkState { File = F("x.vaeku") });
        Assert.Null(WorkFolder.OpenElsewhere(Root, F("x.vaeku"), Live));     // ky vetë
        w.State.Pid = 1; w.SaveState();
        Assert.NotNull(WorkFolder.OpenElsewhere(Root, F("X.VAEKU"), Live)); Assert.Null(WorkFolder.OpenElsewhere(Root, F("x.vaeku"), Dead)); Assert.Null(WorkFolder.OpenElsewhere(Root, F("y.vaeku"), Live));
    }

    [Fact]
    public void The_same_source_open_in_another_program_is_noticed()
    {
        // dy dritare drejt mbi vk_cad.json ose mbi tabelat: ndryshimet do t'i shkruanin te e njëjta dosje
        var a = WorkFolder.Create(Root, new WorkState { LinkRevit = F("p", "vk_cad.json"), LinkMidas = F("raw") });
        Assert.Null(WorkFolder.LinkedElsewhere(Root, F("p"), Live));         // ky vetë
        a.State.Pid = 1; a.SaveState();
        Assert.NotNull(WorkFolder.LinkedElsewhere(Root, WorkFolder.EditsOf(F("P", "VK_CAD.json"), null), Live)); Assert.NotNull(WorkFolder.LinkedElsewhere(Root, F("p", "..", "p") + Path.DirectorySeparatorChar, Live));
        Assert.Null(WorkFolder.LinkedElsewhere(Root, F("p"), Dead)); Assert.Null(WorkFolder.LinkedElsewhere(Root, WorkFolder.EditsOf(null, F("raw")), Live)); Assert.Null(WorkFolder.LinkedElsewhere(Root, null, Live));
        a.State.LinkRevit = null; a.SaveState(); Assert.NotNull(WorkFolder.LinkedElsewhere(Root, WorkFolder.EditsOf(null, F("raw")), Live));
        // projekti i ruajtur si .vaeku ka dosjen e vet: burimi është i lirë
        a.State.LinkMidas = null; a.State.File = F("x.vaeku"); a.SaveState(); Assert.Null(WorkFolder.LinkedElsewhere(Root, F("raw"), Live));
    }

    [Theory]
    [InlineData("")] [InlineData("{\"name\":\"x\",")] [InlineData("null")] [InlineData(null)]
    public void Work_with_a_damaged_state_file_is_still_offered(string? state)
    {
        var (revit, midas) = Source(); var w = WorkFolder.Create(Root, new WorkState { Name = "x" }); w.SetModel(revit, midas); Man().Save(Path.Combine(w.Dir, "vk_manual.json"));
        string f = Path.Combine(w.Dir, WorkFolder.StateName); if (state is null) File.Delete(f); else File.WriteAllText(f, state);
        // pa model nuk ka çfarë të hapet, dhe një dosje me emër tjetër nuk është punë
        var e = WorkFolder.Create(Root); File.WriteAllText(Path.Combine(e.Dir, WorkFolder.StateName), ""); Directory.CreateDirectory(Path.Combine(Root, "tjeter")); File.Copy(revit, Path.Combine(Root, "tjeter", WorkFolder.RevitName));
        int asked = 0; Assert.Empty(WorkFolder.Lost(Root, (pid, _) => { asked++; Assert.Equal(Environment.ProcessId, pid); return true; })); Assert.Equal(1, asked);     // programi punon ende
        Assert.Empty(WorkFolder.Lost(Root));
        var got = Assert.Single(WorkFolder.Lost(Root, Dead)); Assert.Equal(w.Dir, got.Dir); Assert.True(got.State.Broken); Assert.Null(got.State.File); Assert.False(got.State.Linked); Assert.True(got.State.At > DateTime.UtcNow.AddMinutes(-5));
        Assert.Equal("4Ø16", ManualFile.Load(Path.Combine(got.Dir, "vk_manual.json")).Get("tra", "T1|A")["poshte"]); Assert.NotNull(got.Revit);
        got.Mine(); got.SaveState(); Assert.False(Assert.Single(WorkFolder.Lost(Root, Dead)).State.Broken);       // e rikuperuar: gjendja u shkrua përsëri
    }

    [Fact]
    public void Parts_from_a_newer_version_come_back_to_the_file()
    {
        var (revit, midas) = Source(); var w = WorkFolder.Create(Root); w.SetModel(revit, midas); var f = F("i_ri.vaeku"); ProjectArchive.Save(f, w, new ArchiveHead());
        using (var z = ZipFile.Open(f, ZipArchiveMode.Update))
            foreach (var (n, t) in new[] { ("vk_te_reja.json", "{\"a\":1}"), ("fotot/kati 1.png", "x"), ("midas/shenim.txt", "y"), ("../jashte.json", "{}"), ("a/../../jashte.json", "{}"), ("C:/jashte.json", "{}"), ("con.json", "{}"), ("tjeter.exe", "x") }) { using var s = new StreamWriter(z.CreateEntry(n).Open()); s.Write(t); }
        var o = WorkFolder.Create(Root); ProjectArchive.Extract(f, o); Assert.Equal(new[] { "fotot/kati 1.png", "midas/shenim.txt", "vk_te_reja.json" }, o.Unknown); Assert.Empty(Directory.GetFiles(_dir, "jashte*", SearchOption.AllDirectories));
        Assert.Equal(new[] { "ELEM.json", "NODE.json" }, Directory.GetFiles(o.Midas!).Select(Path.GetFileName).Order());
        // modeli i përditësuar kalon te një dosje tjetër pune (ProjectDoc.Update)
        var u = WorkFolder.Create(Root); u.SetModel(o.Revit, o.Midas); u.SetEdits(o.Dir); Assert.Equal(o.Stamp(), u.Stamp()); Man().Save(Path.Combine(u.Dir, "vk_manual.json")); ProjectArchive.Save(f, u, new ArchiveHead());
        using var r = ZipFile.OpenRead(f); using var t1 = new StreamReader(r.GetEntry("vk_te_reja.json")!.Open()); Assert.Equal("{\"a\":1}", t1.ReadToEnd()); Assert.NotNull(r.GetEntry("fotot/kati 1.png")); Assert.NotNull(r.GetEntry("midas/shenim.txt")); Assert.Null(r.GetEntry("tjeter.exe"));
    }

    [Theory]
    [InlineData(1975, 1980)] [InlineData(2026, 2026)] [InlineData(2110, 2107)]
    public void A_file_without_a_sensible_date_is_saved(int year, int kept)
    {
        var (revit, midas) = Source(); var w = WorkFolder.Create(Root); w.SetModel(revit, midas); File.SetLastWriteTime(Path.Combine(w.Midas!, "NODE.json"), new DateTime(year, 6, 1));
        var f = F("x.vaeku"); ProjectArchive.Save(f, w, new ArchiveHead()); using var z = ZipFile.OpenRead(f); Assert.Equal(kept, z.GetEntry("midas/NODE.json")!.LastWriteTime.Year);
    }

    [Fact]
    public void A_file_being_read_does_not_stop_the_save()
    {
        var f = F("vk_manual.json"); Man().Save(f);
        using (var r = File.Open(f, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var t = new Thread(() => { Thread.Sleep(150); r.Dispose(); }); t.Start();      // fill i vetin: Task.Run pret radhën kur testet punojnë bashkë
            Man("5Ø20").Save(f); t.Join();
        }
        Assert.Equal("5Ø20", ManualFile.Load(f).Get("tra", "T1|A")["poshte"]);
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }
}
