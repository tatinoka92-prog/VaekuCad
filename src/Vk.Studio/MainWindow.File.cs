using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Vk.Core.Edit;

namespace Vk.Studio;

/// <summary>Skedari: Hap, Ruaj, Ruaj si, Përditëso modelin, projektet e fundit, ruajtja automatike dhe rikuperimi.</summary>
sealed partial class MainWindow
{
    readonly DispatcherTimer _auto = new();
    bool _titling, _autosaving, _closeWhenDone;

    // ================================================================= menuja

    /// <summary>Menuja "Skedari ▾", e njëjta te Ballina dhe te çdo dritare armimi.</summary>
    public void FileMenu(Button at)
    {
        var owner = GetWindow(at) ?? this;
        bool open = Session.Project is not null, busy = _busy;
        var m = new ContextMenu { PlacementTarget = at, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        MenuItem I(ItemsControl to, string h, Action? go, string? key = null, bool on = true, string? tip = null)
        {
            var i = new MenuItem { Header = h.Replace("_", "__"), InputGestureText = key ?? "", IsEnabled = on && (!busy || go is null), ToolTip = tip };
            ToolTipService.SetShowOnDisabled(i, true);
            if (go is not null) i.Click += (_, _) => go();
            to.Items.Add(i);
            return i;
        }

        var ri = I(m, "Projekt i ri", null);
        I(ri, "Bosh: akset, katet, pastaj vizato", () => FromNothing(), "Ctrl+N");
        I(ri, "Si një objekt i mëparshëm (.vaeku)…", FromAnother);
        ri.Items.Add(new Separator());
        I(ri, "Nga MIDAS-i i hapur", FromMidas);
        I(ri, "Nga Revit-i i hapur", FromRevitOrLinks);
        I(ri, "Nga Revit (vk_cad.json)…", OpenRevit);
        I(ri, "Nga Revit + MIDAS…", OpenBoth);
        I(ri, "Nga dosja raw e MIDAS-it…", OpenRaw);
        var demo = I(ri, "Projekt demo", null);
        foreach (var (k, n) in Session.Demos) I(demo, n, () => OpenDemo(k));
        I(m, "Hap…", () => AskOpen(owner), "Ctrl+O");
        var last = Recents.Load();
        var fund = I(m, "Projektet e fundit", null, on: last.Count > 0);
        foreach (var r in last) I(fund, r.Doc is not null ? r.Source : $"{(r.Name.Length > 0 ? r.Name : Path.GetFileName(r.Where))}  ({r.Source})", () => OpenRecent(r), on: r.Exists, tip: r.Exists ? r.Where : "Nuk gjendet më: " + r.Where);
        m.Items.Add(new Separator());
        I(m, "Ruaj", () => _ = SaveFile(owner, false), "Ctrl+S", open, "Modeli dhe të gjitha ndryshimet te një skedar i vetëm .vaeku");
        I(m, "Ruaj si…", () => _ = SaveFile(owner, true), "Ctrl+Shift+S", open);
        m.Items.Add(new Separator());
        bool can = open && ProjectDoc.CanUpdate;
        var up = I(m, "Përditëso modelin", null, on: can, tip: can ? "Modeli i ri te i njëjti projekt: plani, hekuri me dorë, rregullat dhe fletët mbeten."
            : "Për projektet e ruajtura si .vaeku, me model nga Revit-i ose MIDAS-i.");
        I(up, "Nga MIDAS-i i hapur", () => PullMidas(true));
        I(up, "Nga Revit-i i hapur", () => PullRevit(true, false));
        I(up, "Nga Revit (vk_cad.json)…", () => { if (PickRevit() is { } r) Update(r, null); });
        I(up, "Nga dosja raw e MIDAS-it…", () => { if (PickMidas() is { } r) Update(null, r); });
        up.Items.Add(new Separator());
        I(up, "Plotëso nga IFC-ja e Revit-it…", () => { if (PickIfc(owner) is { } r) Shell.CloseThen(async () => await CompleteCore(r)); }, on: can,
            tip: "Dyert dhe dritaret e mureve, muret me hark dhe betoni i çdo elementi, kur mungojnë te vk_cad.json. Elementet njihen nga id-ja e Revit-it.");
        m.Items.Add(new Separator());
        double now = VkSettings.Load().AutosaveMinutes;
        var au = I(m, "Ruajtja automatike", null, tip: ProjectDoc.AutoAt is { } at0 ? $"E fundit: {at0:HH:mm:ss}" : "Ndryshimet që janë ende në dritare ruhen vetë, që të rikuperohen pas një mbylljeje të papritur. Skedari yt nuk preket.");
        foreach (var min in new[] { 0.0, 1, 2, 5, 10 })
            I(au, min == 0 ? "Joaktive" : min == 1 ? "Çdo minutë" : $"Çdo {min:0} minuta", () => { var s = VkSettings.Load(); s.AutosaveMinutes = min; s.Save(); Autosave(); }).IsChecked = min == now;
        I(m, "Rikupero punë të paruajtura…", () => LeaveThen(async () => await AskRecover(true)));
        m.Items.Add(new Separator());
        I(m, "Mbyll projektin", CloseProject, on: open);
        I(m, "Dil", Close);
        m.IsOpen = true;
    }

    /// <summary>Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+Shift+S nga çdo dritare.</summary>
    public void FileKey(string what, Window owner)
    {
        if (_busy) { Note("Programi është duke punuar: provo sërish pas pak."); return; }
        if (what == "i ri") FromNothing(); else if (what == "hap") AskOpen(owner); else _ = SaveFile(owner, what == "ruaj si");
    }

    /// <summary>Mesazhi te Ballina dhe te dritaret e hapura, sepse menuja punon nga të gjitha.</summary>
    void Note(string s) { Say(s); Shell.Say(s); }

    // ================================================================= hapja

    void AskOpen(Window owner)
    {
        var d = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Hap projektin", InitialDirectory = Folder(),
            Filter = "Projekt i VAEKU struct (*.vaeku)|*.vaeku|Ruajtja e mëparshme (*.vaeku.bak)|*.vaeku.bak|Eksporti nga Revit (*.json)|*.json",
        };
        if (d.ShowDialog(owner) == true) OpenPath(d.FileName);
    }

    static string Folder() => Session.OutFolder is { } f && Directory.Exists(f) ? f : Recents.Load().Select(r => r.Doc is { } d ? Path.GetDirectoryName(d) : null).FirstOrDefault(Directory.Exists)
                              ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    /// <summary>Skedar .vaeku, vk_cad.json ose dosje raw: nga dialogu, nga tërheqja me maus ose nga rreshti i komandës.</summary>
    public void OpenPath(string path)
    {
        if (Directory.Exists(path)) Open(null, path);
        else if (ProjectArchive.Is(path)) LeaveThen(async () => await FileCore(path));
        else if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) Open(path, null);
        else Note($"{Path.GetFileName(path)} nuk hapet: duhet .vaeku, vk_cad.json ose dosja raw e MIDAS-it.");
    }

    void OpenRecent(RecentProject r) { if (r.Doc is { } d) OpenPath(d); else Open(r.Revit, r.Midas); }

    internal async Task<bool> FileCore(string path)
    {
        if (!File.Exists(path)) { Say($"Nuk gjendet: {path}"); return false; }
        bool ok = await Run("HAPJA", $"duke hapur {Path.GetFileName(path)}…", () => Task.Run(() =>
        {
            ProjectDoc.Open(path);
            return Summary() + (ProjectArchive.IsBackup(path) ? " Kjo është ruajtja e mëparshme: ruaje me Skedari → Ruaj." : "");
        }));
        AfterOpen(ok);
        return ok;
    }

    void AfterOpen(bool ok)
    {
        if (ok && ProjectDoc.Recent is { } r) Recents.Add(r);
        FillRecents(); ShowProject(); Lights();
    }

    /// <summary>
    /// Para se projekti i hapur të mbyllet: çdo dritare pyet për ndryshimet e veta, pastaj programi për ato që skedari .vaeku nuk i ka.
    /// "Anulo" e ndal.
    /// </summary>
    void LeaveThen(Action go) => Shell.CloseThen(async () => { if (await Kept()) go(); });

    async Task<bool> Kept()
    {
        if (_busy || !await Task.Run(() => ProjectDoc.Dirty)) return !_busy;
        var r = MessageBox.Show(this, $"Projekti \"{ProjectDoc.Title}\" ka ndryshime që nuk janë ruajtur te skedari. T'i ruaj?", "VAEKU", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        return r == MessageBoxResult.No || r == MessageBoxResult.Yes && await SaveCore(this, false);
    }

    void CloseProject() => LeaveThen(async () =>
    {
        await Run("MBYLLJA E PROJEKTIT", "duke mbyllur projektin…", () => Task.Run(() => { ProjectDoc.Close(); return "Projekti u mbyll."; }));
        AfterOpen(false);
    });

    // ================================================================= ruajtja

    /// <summary>Skedari → Ruaj / Ruaj si. Ndryshimet që janë ende te dritaret ruhen bashkë me të tjerat, pa pyetur.</summary>
    Task SaveFile(Window owner, bool saveAs)
    {
        if (_busy || Session.Project is null) { Note(_busy ? "Programi është duke punuar: provo sërish pas pak." : "Asnjë projekt i hapur."); return Task.CompletedTask; }
        var done = new TaskCompletionSource();
        Shell.SaveThen(async () => { try { await SaveCore(owner, saveAs); } finally { done.TrySetResult(); } });
        return done.Task;
    }

    /// <summary>Për provën automatike: Skedari → Ruaj.</summary>
    internal Task SaveCurrent() => SaveFile(this, false);

    async Task<bool> SaveCore(Window owner, bool saveAs)
    {
        string? path = ProjectDoc.File;
        if (path is not null && !saveAs && ProjectDoc.ChangedOutside(path) is { } t)
        {
            var r = MessageBox.Show(owner, $"{Path.GetFileName(path)} u ndryshua nga dikush tjetër më {t:dd.MM HH:mm}, pasi u hap këtu.\n\nPo: zëvendësoje me tëndin (i tij mbetet pranë si .bak).\nJo: ruaje tëndin me emër tjetër.",
                "VAEKU", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
            if (r == MessageBoxResult.Cancel) return false;
            saveAs = r == MessageBoxResult.No;
        }
        if (path is null || saveAs) path = AskPath(owner);
        if (path is null) { Note("Ruajtja u anulua."); return false; }
        string? why = null;
        bool ok = await Run("RUAJTJA", $"duke ruajtur {Path.GetFileName(path)}…", async () =>
        {
            try { await Task.Run(() => ProjectDoc.Save(path)); return $"U ruajt te {path}."; }
            catch (Exception ex) { why = ex.GetBaseException().Message; throw; }
        });
        if (ok) { Shell.Say($"U ruajt te {path}."); Drafts(); }
        else MessageBox.Show(owner, $"Projekti nuk u ruajt te {path}.\n\n{why ?? "Programi është duke punuar: provo sërish pas pak."}\n\nNdryshimet janë ende te programi: ruaji me Skedari → Ruaj si, te një vend tjetër.", "VAEKU", MessageBoxButton.OK, MessageBoxImage.Warning);
        AfterOpen(ok);
        return ok;
    }

    string? AskPath(Window owner)
    {
        string name = ProjectDoc.File is { } f ? Path.GetFileName(f) : Clean(_title.Text) + ProjectArchive.Ext;
        while (true)
        {
            var d = new Microsoft.Win32.SaveFileDialog { Title = "Ruaj projektin", Filter = "Projekt i VAEKU struct (*.vaeku)|*.vaeku", AddExtension = true, DefaultExt = ProjectArchive.Ext, FileName = name, InitialDirectory = Folder() };
            if (d.ShowDialog(owner) != true) return null;
            if (WorkFolder.OpenElsewhere(ProjectDoc.Root, d.FileName) is null) return d.FileName;
            MessageBox.Show(owner, $"{Path.GetFileName(d.FileName)} është i hapur te një dritare tjetër e VAEKU struct. Zgjidh një emër tjetër.", "VAEKU", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    static string Clean(string s)
    {
        var t = string.Concat(s.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c));
        t = string.Join(' ', t.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim(' ', '.');
        return t.Length == 0 ? "Projekti" : t.Length > 60 ? t[..60].Trim(' ', '.') : t;
    }

    // ================================================================= përditësimi i modelit

    /// <summary>Kur është i hapur një projekt me skedar: modeli i ri hyn te ai (true) apo hap një projekt të ri (false)? Null = anulo.</summary>
    bool? IntoOpen(string from)
    {
        if (Session.Project is null || !ProjectDoc.CanUpdate) return false;
        var r = MessageBox.Show(this, $"Projekti i hapur: {ProjectDoc.Title}.\n\nPo: përditëso modelin e tij nga {from}. Plani, hekuri me dorë, rregullat dhe fletët mbeten.\nJo: projekt i ri nga {from}.",
            "VAEKU", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        return r == MessageBoxResult.Cancel ? null : r == MessageBoxResult.Yes;
    }

    void Update(string? revit, string? midas) => Shell.CloseThen(async () => await UpdateCore(revit, midas));

    internal async Task<bool> UpdateCore(string? revit, string? midas, List<string>? notes = null)
    {
        bool ok = await Run("PËRDITËSIMI", "duke përditësuar modelin…", () => Task.Run(() =>
        {
            ProjectDoc.Update(revit, midas, notes);
            return "Modeli u përditësua, ndryshimet mbetën. " + (Session.Project is { Skipped: { Count: > 0 } no } ? PlanEdit.SkippedText(no, 2) + ". " : "") + Summary();
        }));
        AfterOpen(ok);
        return ok;
    }

    static string? PickIfc(Window owner)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = "IFC-ja e eksportuar nga Revit-i", Filter = "IFC (*.ifc)|*.ifc", InitialDirectory = Folder() };
        return d.ShowDialog(owner) == true ? d.FileName : null;
    }

    internal async Task<bool> CompleteCore(string ifc)
    {
        bool ok = await Run("PLOTËSIMI NGA IFC", $"duke lexuar {Path.GetFileName(ifc)}…", () => Task.Run(() => ProjectDoc.Complete(ifc)));
        AfterOpen(ok);
        return ok;
    }

    // ================================================================= titulli, ruajtja automatike

    /// <summary>"Godina.vaeku* – VAEKU struct"; ylli = ka ndryshime që nuk janë te skedari.</summary>
    async void ShowTitle()
    {
        // para se dritarja të hapet (te konstruktori) nuk ka ende ku të kthehet "await": titullin e vendos kohëmatësi
        if (_titling || _busy || _closing || !IsLoaded) return;
        _titling = true;
        try
        {
            var (t, dirty) = await Task.Run(() => (ProjectDoc.Title, ProjectDoc.Dirty));
            string s = t.Length == 0 ? Program.Name : $"{t}{(dirty ? "*" : "")} – {Program.Name}";
            if (Title != s) Title = s;
        }
        finally { _titling = false; }
    }

    /// <summary>Nis ose ndal ruajtjen automatike sipas cilësimit.</summary>
    void Autosave()
    {
        _auto.Stop();
        double min = VkSettings.Load().AutosaveMinutes;
        if (min <= 0) return;
        _auto.Interval = TimeSpan.FromMinutes(Math.Max(min, 0.02)); _auto.Start();
    }

    async void OnAutosave()
    {
        if (_autosaving || _busy || _closing) return;
        _autosaving = true;
        try
        {
            var (panel, plan, was) = (ComponentWindow.Draft(), PlanWindow.Draft(), ProjectDoc.AutoAt);
            await Task.Run(() => ProjectDoc.Autosave(panel, plan));
            if (ProjectDoc.AutoAt is { } t && t != was && !_busy) Say($"Ruajtur automatikisht {t:HH:mm:ss}: ndryshimet që janë ende te dritaret.");
        }
        catch (Exception ex) { VkLog.Write("RUAJTJA AUTOMATIKE", ex); }
        finally { _autosaving = false; }
    }

    /// <summary>Pas çdo ruajtjeje drafti i dritareve rishkruhet: ajo që u ruajt nuk ofrohet më si punë e paruajtur.</summary>
    void Drafts() => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, OnAutosave);

    /// <summary>Menjëherë dhe pa sfond: Windows-i po mbyllet ose programi ka një gabim të papritur.</summary>
    public void AutosaveNow()
    {
        try { ProjectDoc.Autosave(ComponentWindow.Draft(), PlanWindow.Draft()); }
        catch (Exception ex) { VkLog.Write("RUAJTJA AUTOMATIKE", ex); }
    }

    /// <summary>Windows-i po mbyllet: askush nuk pyet, puna mbetet te dosja e saj dhe ofrohet në nisjen tjetër.</summary>
    public void SessionEnding() { AutosaveNow(); Host.Ending = _closing = true; ProjectDoc.Keep(); }

    // ================================================================= rikuperimi

    /// <summary>Punët e mbetura nga një mbyllje e papritur. Kthen true kur u hap njëra prej tyre.</summary>
    public async Task<bool> AskRecover(bool asked)
    {
        var lost = await Task.Run(ProjectDoc.Lost);
        if (lost.Count == 0) { if (asked) Say("Nuk ka punë të paruajtura për të rikuperuar."); return false; }
        return RecoveryWindow.Ask(this, lost) is { } w && await RecoverCore(w);
    }

    internal async Task<bool> RecoverCore(WorkFolder w)
    {
        var (panel, plan) = (w.State.Panel, w.State.Plan);
        bool ok = await Run("RIKUPERIMI", "duke rikuperuar projektin…", () => Task.Run(() =>
        {
            ProjectDoc.Recover(w);
            return $"U rikuperua puna e {w.State.At.ToLocalTime():dd.MM.yyyy HH:mm}. " + (ProjectDoc.Linked ? "" : "Ruaje me Skedari → Ruaj.");
        }));
        AfterOpen(ok);
        if (!ok) return false;
        if (plan is not null) PlanWindow.Restore(plan);
        if (panel is not null) ComponentWindow.Show(panel.Kind, draft: panel);
        return true;
    }
}
