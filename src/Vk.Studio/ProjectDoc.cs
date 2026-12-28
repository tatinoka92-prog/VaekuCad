using System.IO;
using System.Text.Json;
using Vk.Core;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Studio;

/// <summary>
/// Projekti i hapur si dokument: skedari .vaeku, dosja e punës, ruajtja automatike dhe rikuperimi. Tre mënyra: nga skedari .vaeku (modeli dhe
/// ndryshimet te dosja e punës), demo (njësoj, ende pa skedar) dhe drejt nga burimi (ndryshimet pranë vk_cad.json, si te pluginu; këtu ruhen
/// vetëm ato që janë ende në dritare). Metodat thirren në sfond, përveç vetive që lexojnë gjendjen.
/// </summary>
static class ProjectDoc
{
    public static string Root { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VAEKU", "Punimi");

    /// <summary>Një hapje ose ruajtje njëherësh. Gjithmonë para <see cref="Session.Gate"/>, kurrë brenda tij.</summary>
    static readonly object Io = new();
    static WorkFolder? _w;
    static string _draft = "";
    static bool _dirty;
    /// <summary>Kur u përtëri .bak-u i skedarit: ruajtjet brenda një minute (dritaret, pastaj skedari) vlejnë si një.</summary>
    static (string Path, DateTime At) _bak = ("", default);

    public static string? File => _w?.State.File;
    /// <summary>I hapur drejt nga vk_cad.json ose nga dosja raw.</summary>
    public static bool Linked => _w?.State.Linked == true;
    /// <summary>Modeli mund të merret sërish nga burimi pa humbur ndryshimet (projekt me skedar, jo demo).</summary>
    public static bool CanUpdate => _w is { State: { Linked: false, Demo: null } } && !NewProject.Is(Session.Source);
    /// <summary>Kur u ruajtën automatikisht ndryshimet që janë ende në dritare; null = nuk ka.</summary>
    public static DateTime? AutoAt { get; private set; }

    /// <summary>Ka ndryshime që nuk janë te skedari .vaeku.</summary>
    public static bool Dirty
    {
        get
        {
            try { return _dirty = _w?.Dirty == true; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return _dirty; }     // një skedar po shkruhet pikërisht tani
        }
    }

    /// <summary>Emri për titullin: "Godina.vaeku", "vk_cad.json", "pa emër"; "" = asnjë projekt.</summary>
    public static string Title => _w is not { } w || Session.Project is null ? "" : w.State.File is { } f ? Path.GetFileName(f) : w.State.LinkRevit is { } r ? Path.GetFileName(r) : w.State.LinkMidas is not null ? "MIDAS" : "pa emër";

    // ================================================================= hapja

    /// <summary>Drejt nga burimi: ndryshimet ruhen pranë tij.</summary>
    public static void Link(string? revit, string? midas) { Free(revit, midas); Enter(new WorkState { LinkRevit = revit, LinkMidas = midas }, Load); }

    /// <summary>Dy dritare mbi të njëjtin burim do t'ia mbishkruanin ndryshimet njëra-tjetrës.</summary>
    static void Free(string? revit, string? midas)
    {
        if (WorkFolder.LinkedElsewhere(Root, WorkFolder.EditsOf(revit, midas)) is not null) throw new InvalidOperationException($"{Path.GetFileName(revit ?? midas)} është i hapur te një dritare tjetër e VAEKU struct, dhe ndryshimet ruhen te e njëjta dosje. Mbylle atje, ose ruaje atje si .vaeku (Skedari → Ruaj si).");
    }

    /// <summary>
    /// Modeli i sapomarrë nga MIDAS-i (<paramref name="raw"/>): projekt i ri me kopjen e vet të tabelave, ende pa skedar. Dosja raw është një për çdo
    /// objekt, prandaj asgjë nuk ruhet më pranë saj; ndryshimet që gjenden aty (nga pluginu) janë të së njëjtës ndërtesë (<see cref="Vk.Core.Sources.MidasFolder"/>) dhe merren.
    /// </summary>
    public static void Midas(string raw, IEnumerable<string>? notes = null) => Enter(new WorkState(), w =>
    {
        w.SetModel(null, raw); var said = new List<string>(notes ?? Array.Empty<string>());
        if (!System.IO.File.Exists(Path.Combine(raw, WorkFolder.RevitName)))
        {
            w.SetEdits(raw); var with = WorkFolder.Side.Where(n => System.IO.File.Exists(Path.Combine(w.Dir, n))).ToList();
            if (with.Count > 0) said.Add($"U morën edhe ndryshimet e ruajtura pranë tabelave: {string.Join(", ", with)}.");
        }
        Load(w, said); w.State.SavedStamp = w.Stamp();
    });

    public static void Demo(string kind) => Enter(new WorkState { Demo = kind }, w => { Load(w); w.State.SavedStamp = w.Stamp(); });

    /// <summary>
    /// Projekt bosh që vizatohet nga fillimi: akset, katet dhe materialet. <paramref name="like"/> = një .vaeku nga i cili merren akset, katet dhe rregullat
    /// (me ndryshimet e planit të tij), pa elementet.
    /// </summary>
    public static void New(string? like = null) => Enter(new WorkState(), w =>
    {
        VkProject p;
        if (like is null) p = NewProject.Create();
        else
        {
            var o = WorkFolder.Create(Path.Combine(Root, "si"));
            try
            {
                if (ProjectArchive.Extract(like, o).Demo is { } demo) throw new InvalidOperationException($"{Path.GetFileName(like)} është projekt demo ({demo}): zgjidh një projekt të vërtetë.");
                var log = new List<string>(); var src = Pipeline.Load(o.Revit, o.Midas, log); var now = PlanSession.Geometry(src, PlanFile.Load(Path.Combine(o.Dir, PlanFile.FileName)), log);
                ProjectFile.Load(Path.Combine(o.Dir, ProjectFile.FileName)).Apply(now.Info, src.Info); p = NewProject.Like(now, from: Path.GetFileName(like));
                string rules = Path.Combine(o.Dir, RuleStore.FileName); if (System.IO.File.Exists(rules)) System.IO.File.Copy(rules, Path.Combine(w.Dir, RuleStore.FileName), true);
            }
            finally { Drop(o); }
        }
        string tmp = Path.Combine(w.Dir, "i_ri.tmp"); VkJson.Save(p, tmp); try { w.SetModel(tmp, null); } finally { System.IO.File.Delete(tmp); }
        Load(w); w.State.SavedStamp = w.Stamp();
    });

    /// <summary>Nga skedari .vaeku; nga ruajtja e mëparshme (.bak) hapet si projekt pa emër, që të mos e zëvendësojë vetë kopjen.</summary>
    public static void Open(string path)
    {
        bool bak = ProjectArchive.IsBackup(path);
        if (!bak && WorkFolder.OpenElsewhere(Root, path) is not null) throw new InvalidOperationException($"{Path.GetFileName(path)} është i hapur te një dritare tjetër e VAEKU struct.");
        path = Path.GetFullPath(path);
        Enter(new WorkState { File = bak ? null : path }, w =>
        {
            var time = System.IO.File.GetLastWriteTimeUtc(path);
            w.State.Demo = ProjectArchive.Extract(path, w).Demo;
            if (!bak) { w.State.SavedStamp = w.Stamp(); w.State.FileTime = time; }
            Load(w, w.Unknown is { Count: > 0 } more ? new[] { $"{Pipeline.Warn}{Path.GetFileName(path)} ka pjesë nga një version më i ri i programit ({string.Join(", ", more.Take(3))}{(more.Count > 3 ? " …" : "")}): ruhen siç janë, por këtu nuk përdoren." } : null);
        });
    }

    static void Load(WorkFolder w) => Load(w, null);
    static void Load(WorkFolder w, IEnumerable<string>? notes)
    {
        var s = w.State;
        Session.Log.Clear();
        if (s.Linked) Session.Open(s.LinkRevit, s.LinkMidas);
        else if (s.Demo is { } kind) Session.OpenDemo(kind, w.Dir, s.File);
        else Session.Open(w.Revit, w.Midas, w.Dir, s.File, notes);
    }

    /// <summary>Hap projektin te një dosje e re pune; kur dështon, projekti i mëparshëm mbetet siç ishte.</summary>
    static void Enter(WorkState state, Action<WorkFolder> go)
    {
        lock (Io)
        {
            var w = WorkFolder.Create(Root, state);
            try { go(w); }
            catch { Drop(w); throw; }
            Take(w);
        }
    }

    static void Take(WorkFolder w)
    {
        w.State.Name = Named(); w.SaveState();
        // pas rikuperimit drafti i vjetër është ende te gjendja: ruajtja automatike e parë e shkruan nga e para (ose e heq)
        var old = _w; _w = w; _draft = w.State.Panel is null && w.State.Plan is null ? "" : "?"; AutoAt = null;
        if (old is not null && !ReferenceEquals(old, w)) Drop(old);
    }

    static string Named() => Session.Project is not { } p ? "" : new[] { p.Info.Object, p.Info.Name }.Select(s => s.Replace('\n', ' ').Trim()).FirstOrDefault(s => s.Length > 0 && !(s[0] == '[' && s[^1] == ']')) ?? "";

    /// <summary>Emri që shihet: objekti nga të dhënat e projektit (jo vendmbajtësi "[EMRI I PROJEKTIT]"), përndryshe skedari.</summary>
    public static string Heading => Named() is { Length: > 0 } n ? n : File is { } f ? Path.GetFileNameWithoutExtension(f) : "Projekt pa emër";

    static void Drop(WorkFolder w)
    {
        try { w.Delete(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { VkLog.Write("DOSJA E PUNËS", ex); }
    }

    /// <summary>Modeli i ri nga Revit-i dhe/ose MIDAS-i te i njëjti projekt: plani, hekuri me dorë, rregullat dhe fletët mbeten.</summary>
    public static void Update(string? revit, string? midas, IEnumerable<string>? notes = null)
    {
        lock (Io)
        {
            if (!CanUpdate || _w is not { } o) throw new InvalidOperationException("Përditësohet vetëm një projekt i ruajtur si .vaeku, me model nga Revit-i ose MIDAS-i.");
            var said = new List<string>(notes ?? Array.Empty<string>());
            if (midas is not null && o.Midas is { } old && !Vk.Core.Sources.MidasFolder.Same(old, midas)) said.Add(Pipeline.Warn + "modeli i ri i MIDAS-it nuk duket ndërtesa e këtij projekti: ndryshimet e planit dhe hekuri me dorë mund të mos gjejnë elementet e tyre");
            Enter(new WorkState { File = o.State.File, SavedStamp = o.State.SavedStamp, FileTime = o.State.FileTime }, w =>
            {
                w.SetModel(revit ?? o.Revit, midas ?? o.Midas); w.SetEdits(o.Dir);
                Load(w, said);
            });
        }
    }

    /// <summary>Çfarë i mungon modelit merret nga IFC-ja e Revit-it (dyert e mureve, muret me hark, betoni i çdo elementi); ndryshimet mbeten.</summary>
    public static string Complete(string ifc)
    {
        lock (Io)
        {
            if (!CanUpdate || _w is not { Revit: { } json } o) throw new InvalidOperationException("Plotësohet vetëm një projekt i ruajtur si .vaeku, me model nga Revit-i.");
            string next = Path.Combine(o.Dir, "ifc-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                var r = Vk.Core.Sources.RevitIfc.Complete(json, ifc, next);
                if (r.Any) Update(next, null);
                return string.Join(" ", r.Log);
            }
            finally { if (System.IO.File.Exists(next)) System.IO.File.Delete(next); }
        }
    }

    /// <summary>Projekti mbyllet; çfarë nuk është ruajtur humbet (pyetjen e bën dritarja kryesore).</summary>
    public static void Close()
    {
        lock (Io)
        {
            Session.Close();
            if (_w is { } w) Drop(w);
            _w = null; _draft = ""; AutoAt = null;
        }
    }

    /// <summary>Programi mbyllet siç duhet: nuk ka çfarë të rikuperohet. Një punë që zgjat ende e lë dosjen; nisja tjetër e sheh.</summary>
    public static void Leave()
    {
        if (!Monitor.TryEnter(Io, 15000)) return;
        try { if (_w is { } w) Drop(w); _w = null; }
        finally { Monitor.Exit(Io); }
    }

    /// <summary>Windows-i po mbyllet: dosja mbetet, dhe nisja tjetër e ofron kur ka diçka të paruajtur.</summary>
    public static void Keep() => _w = null;

    /// <summary>Për "Projektet e fundit"; null = demo ose projekt ende pa skedar.</summary>
    public static RecentProject? Recent =>
        _w?.State is not { } s || (s.File ?? s.LinkRevit ?? s.LinkMidas) is null ? null : new RecentProject(s.LinkRevit, s.LinkMidas, Named(), DateTime.Now, s.File);

    // ================================================================= ruajtja

    /// <summary>Skedari i hapur u ndryshua nga dikush tjetër pas hapjes ose ruajtjes së fundit këtu (koha e tij); null = jo.</summary>
    public static DateTime? ChangedOutside(string path)
    {
        if (_w?.State is not { FileTime: { } t } s || !string.Equals(s.File, path, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(path)) return null;
        var now = System.IO.File.GetLastWriteTimeUtc(path);
        return Math.Abs((now - t).TotalSeconds) > 2 ? now.ToLocalTime() : null;
    }

    /// <summary>Ruan projektin te skedari; projekti i hapur drejt nga burimi kalon te ai, me një kopje të modelit dhe të ndryshimeve.</summary>
    public static void Save(string path)
    {
        lock (Io)
        {
            if (_w is not { } w || Session.Project is null) throw new InvalidOperationException("Asnjë projekt i hapur.");
            if (WorkFolder.OpenElsewhere(Root, path) is not null) throw new InvalidOperationException($"{Path.GetFileName(path)} është i hapur te një dritare tjetër e VAEKU struct.");
            var s = w.State; bool link = s.Linked;
            if (link) { w.SetModel(s.LinkRevit, s.LinkMidas); w.SetEdits(Session.Folder!); }
            // rregullat e studios që kanë vlerë të ndryshme shkojnë me projektin: te një kompjuter tjetër armimi del i njëjti
            if (System.IO.File.Exists(Session.StudioRulesPath)) lock (Session.Gate) RuleStore.Save(Path.Combine(w.Dir, RuleStore.FileName), Session.Rules, RuleStore.Load(Session.StudioRulesPath));
            var stamp = w.Stamp();
            bool keep = _bak.Path == path && DateTime.UtcNow - _bak.At < TimeSpan.FromMinutes(1) && ChangedOutside(path) is null;
            ProjectArchive.Save(path, w, new ArchiveHead { Program = $"{Program.Name} {Program.Version}", Name = Named(), Saved = DateTime.UtcNow, Demo = s.Demo }, keep);
            if (!keep) _bak = (path, DateTime.UtcNow);
            if (link) s.LinkRevit = s.LinkMidas = null;
            Session.MoveTo(w.Dir, w.Revit, w.Midas, path);
            s.File = path; s.SavedStamp = stamp; s.FileTime = System.IO.File.GetLastWriteTimeUtc(path); s.Name = Named();
            w.SaveState();
        }
    }

    /// <summary>Pas "Ruaj" te një dritare: projekti me skedar ruhet edhe te ai, pa pyetur. Kthen pse nuk u ruajt; null = në rregull.</summary>
    public static string? SaveQuiet()
    {
        try
        {
            if (File is not { } f || !Dirty && System.IO.File.Exists(f)) return null;
            if (ChangedOutside(f) is { } t) return $"{Path.GetFileName(f)} u ndryshua nga dikush tjetër në {t:HH:mm}. Përdor Skedari → Ruaj ose Ruaj si.";
            Save(f);
            return null;
        }
        catch (Exception ex) { VkLog.Write("RUAJTJA", ex); return ex.GetBaseException().Message; }
    }

    // ================================================================= ruajtja automatike dhe rikuperimi

    /// <summary>Shkruan te dosja e punës ndryshimet që janë ende në dritare. Skedari .vaeku nuk preket.</summary>
    public static void Autosave(PanelDraft? panel, PlanDraft? plan)
    {
        // gjatë një hapjeje ose ruajtjeje të gjatë: herën tjetër
        if (!Monitor.TryEnter(Io, 200)) return;
        try
        {
            if (_w is not { } w) return;
            var now = panel is null && plan is null ? "" : JsonSerializer.Serialize(panel, VkJson.Options) + JsonSerializer.Serialize(plan, VkJson.Options);
            if (now == _draft) return;
            w.State.Panel = panel; w.State.Plan = plan; w.SaveState();
            _draft = now; AutoAt = now.Length == 0 ? null : DateTime.Now;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { VkLog.Write("RUAJTJA AUTOMATIKE", ex); }
        finally { Monitor.Exit(Io); }
    }

    public static List<WorkFolder> Lost()
    {
        try { return WorkFolder.Lost(Root); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { VkLog.Write("RIKUPERIMI", ex); return new(); }
    }

    /// <summary>Hap punën e mbetur nga një mbyllje e papritur; ndryshimet e dritareve (te gjendja e saj) i kthen dritarja kryesore.</summary>
    public static void Recover(WorkFolder w)
    {
        lock (Io)
        {
            Free(w.State.LinkRevit, w.State.LinkMidas); var (pid, started) = (w.State.Pid, w.State.Started);
            w.Mine(); w.SaveState();
            try { Load(w, w.State.Broken ? new[] { Pipeline.Warn + "gjendja e punës ishte e prishur: u shpëtuan modeli dhe ndryshimet e ruajtura, por jo emri i skedarit dhe as ç'ishte ende në dritare. Kontrolloje dhe ruaje me Skedari → Ruaj." } : null); }
            catch { w.State.Pid = pid; w.State.Started = started; w.SaveState(); throw; }     // mbetet për një herë tjetër
            Take(w);
        }
    }
}
