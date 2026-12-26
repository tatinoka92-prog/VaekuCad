using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Mcp;

namespace Vk.Studio;

/// <summary>
/// "VaekuStudio.exe --prova dosja": prova pa njeri (CI). Hap demon, fotografon ballinën dhe dritaret e armimit si PNG, eksporton
/// çdo lloj fletësh në DWG, DXF dhe PDF dhe shkruan prova.txt. Kodi i daljes 1 = diçka dështoi.
/// </summary>
static class Prova
{
    /// <summary>Edhe një gabim në nisje (para dritares) shkruhet te prova.txt.</summary>
    public static int Start(string dir)
    {
        Directory.CreateDirectory(dir);
        try { return Run(new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }, dir); }
        catch (Exception ex)
        {
            VkLog.Write("PROVA", ex);
            File.WriteAllText(Path.Combine(dir, "prova.txt"), $"{Program.Name} {Program.Version}\nGABIM në nisje: {ex}\n", new UTF8Encoding(true));
            return 1;
        }
    }

    static int Run(Application app, string dir)
    {
        var rep = new StringBuilder($"{Program.Name} {Program.Version}\n");
        int code = 0;
        string step = "nisja";
        // një dialog i papritur e bllokon provën: pas 6 minutash shkruhet hapi ku ngeci dhe programi del
        new Thread(() =>
        {
            Thread.Sleep(TimeSpan.FromMinutes(9));
            File.WriteAllText(Path.Combine(dir, "prova.txt"), $"{rep}GABIM: prova ngeci te hapi \"{step}\"\n", new UTF8Encoding(true));
            Environment.Exit(1);
        }) { IsBackground = true }.Start();
        void Fail(string s) { code = 1; rep.AppendLine("GABIM: " + s); }
        app.DispatcherUnhandledException += (_, e) => { e.Handled = true; Fail(e.Exception.ToString()); };
        // punët e përdoruesit nuk preken: prova ka dosjen e vet të punës
        var temp = Path.Combine(Path.GetTempPath(), "VaekuStudio_prova_" + Environment.ProcessId);
        ProjectDoc.Root = Path.Combine(temp, "Punimi");
        var w = new MainWindow();
        Fix(w, 1280, 800);
        app.MainWindow = w;
        w.Loaded += async (_, _) =>
        {
            try
            {
                await Settle();
                Shot(w, "01_ballina_bosh");
                foreach (var (demo, kind, tag) in new[] { ("Demo", Components.Columns, "kolonat"), ("demoMure", Components.Walls, "muret") })
                {
                    step = "demo " + demo;
                    if (!await w.DemoCore(demo)) Fail("demo " + demo);
                    await Settle();
                    Shot(w, $"02_ballina_{tag}");
                    if (ComponentWindow.Show(kind) is not { } c) { Fail("dritarja " + tag); continue; }
                    Fix(c, 1720, 980);
                    foreach (var seg in ComponentWindow.HasBench(kind) ? new[] { "Armimi", "Fleta", "Prerjet", "3D" } : new[] { "Fleta", "Prerjet", "3D" })
                    {
                        step = $"{tag} {seg}";
                        c.ShowSegment(seg);
                        if (!await Until(() => c.Idle, 90)) Fail($"{tag} {seg}: nuk mbaroi për 90 s");
                        await Settle();
                        Shot(c, $"03_{tag}_{seg}");
                    }
                    rep.AppendLine($"{tag}: {c.StatusText}");
                    if (c.StatusText.StartsWith("GABIM")) Fail(c.StatusText);
                    await Task.Delay(800);   // më shumë se vonesa e panelit
                    if (c.Unsaved) Fail($"{tag}: dritarja thotë \"ndryshime të paruajtura\" pa prekur asgjë");
                    step = "mbyllja e dritares: " + tag;
                    var closed = new TaskCompletionSource();
                    ComponentWindow.CloseThen(closed.SetResult);
                    await closed.Task;
                }
                step = "demo demoPlane";
                if (!await w.DemoCore("demoPlane")) Fail("demo demoPlane");
                await Settle();
                Shot(w, "04_ballina_plani");
                // çdo skedë tjetër: lista, fleta dhe 3D, pa asnjë ndryshim të paruajtur
                foreach (var kind in ComponentKinds.All.Where(k => k.Key is not (Components.Columns or Components.Walls) && k.Has(Session.Project!)))
                {
                    step = "dritarja " + kind.Key;
                    if (ComponentWindow.Show(kind.Key) is not { } c) { Fail(step); continue; }
                    Fix(c, 1720, 980);
                    foreach (var seg in ComponentWindow.HasBench(kind.Key) ? new[] { "Armimi", "Fleta", "3D" } : new[] { "Fleta", "3D" })
                    {
                        step = $"dritarja {kind.Key} {seg}";
                        c.ShowSegment(seg);
                        if (!await Until(() => c.Idle, 90)) Fail($"{step}: nuk mbaroi për 90 s");
                        await Settle();
                        Shot(c, $"08_{kind.Key}_{seg}");
                    }
                    rep.AppendLine($"{kind.Key}: {c.StatusText}");
                    if (c.StatusText.StartsWith("GABIM")) Fail($"{kind.Key}: {c.StatusText}");
                    await Task.Delay(800);
                    if (c.Unsaved) Fail($"{kind.Key}: dritarja thotë \"ndryshime të paruajtura\" pa prekur asgjë");
                }
                // biblioteka e detajeve: një fletë gati, një detaj me dorë, pastaj hiqen prapë
                step = "dritarja detajet";
                if (DetailsWindow.Show() is { } dw)
                {
                    Fix(dw, 1720, 980); if (!await Until(() => dw.Idle, 60)) Fail("detajet: nuk mbaroi për 60 s"); dw.AddReady("nyjet"); await Task.Delay(300); if (!await Until(() => dw.Idle, 60)) Fail("detajet: fleta gati nuk mbaroi"); await Settle(); Shot(dw, "08_detajet");
                    if (dw.Sheets.Count != 1 || dw.Sheets[0].Warnings.Count > 0) Fail($"detajet: {dw.Sheets.Count} fletë, {string.Join("; ", dw.Sheets.SelectMany(s => s.Warnings))}"); else rep.AppendLine($"detajet: {dw.Sheets[0].Code} {dw.Sheets[0].Format.Name}, {Session.SheetOpt.Details.Count} detaje");
                    foreach (var pg in Session.SheetOpt.Pages.ToList()) Session.SheetOpt.DropPage(pg.Id); Session.SaveSheetOpt(); DetailsWindow.RefreshAll(); if (!await Until(() => dw.Idle && dw.Sheets.Count == 0, 30)) Fail("detajet: fleta nuk u hoq");
                }
                else Fail(step);
                step = "mbyllja e dritares së komponentëve";
                var all = new TaskCompletionSource();
                ComponentWindow.CloseThen(all.SetResult);
                await all.Task;
                await PlanSteps();
                step = "biblioteka";
                var lib = LibraryWindow.Show("KS-02");
                Fix(lib, 1560, 920);
                async Task Lib(string tag)
                {
                    step = "biblioteka " + tag;
                    if (!await Until(() => lib.Idle, 60)) Fail($"biblioteka {tag}: nuk mbaroi për 60 s");
                    await Settle();
                    Shot(lib, "05_biblioteka_" + tag);
                    rep.AppendLine($"biblioteka {tag}: {lib.VerdictText}");
                }
                await Lib("kolona");
                if (!lib.VerdictText.StartsWith("KALON")) Fail("biblioteka: KS-02 nuk kalon me vlerat e fillimit");
                lib.Set("N", 6000);
                await Lib("nuk_kalon");
                if (!lib.VerdictText.StartsWith("NUK KALON")) Fail("biblioteka: KS-02 me NEd = 6000 kN duhej të mos kalonte");
                lib.Find("stafa horizontale nyje");
                await Lib("kerkimi");
                if (lib.Id != "NY-01") Fail($"biblioteka: kërkimi i nyjes zgjodhi {lib.Id}");
                lib.Find("jo 90");
                if (!await Until(() => lib.Idle, 60)) Fail("biblioteka L jo 90°: nuk mbaroi");
                lib.ShowFigure();
                await Lib("figura");
                lib.Close();
                foreach (var ext in new[] { "dwg", "dxf", "pdf" })
                {
                    step = "eksporti i bibliotekës " + ext;
                    var file = Path.Combine(dir, $"biblioteka.{ext}");
                    var text = await Output.ToFile(file, () => new[] { Vk.Core.Library.LibSheet.Pack(Vk.Core.Library.LibCatalog.All) });
                    rep.AppendLine(text);
                    if (text.Contains("nuk dolën") || !File.Exists(file)) Fail("eksporti i bibliotekës " + ext);
                }
                // rregullat: te demo e kolonave ndryshohet një vlerë, zbatohet dhe projekti riarmohet (skedari i studios nuk preket)
                step = "rregullat";
                if (!await w.DemoCore("Demo")) Fail("demo për rregullat");
                var rw = RulesWindow.Show("RK-11");
                Fix(rw, 1480, 900);
                async Task Rule(string tag)
                {
                    step = "rregullat " + tag;
                    if (!await Until(() => rw.Idle, 60)) Fail($"rregullat {tag}: nuk mbaroi për 60 s");
                    await Settle();
                    Shot(rw, "06_rregullat_" + tag);
                    rep.AppendLine($"rregullat {tag}: {rw.Id} {rw.ValueText} {rw.BadText} | {rw.StatusText}");
                }
                await Rule("kolonat");
                if (rw.Set("StirrupNormalMax", "15") is { } err) Fail("rregullat: 15 cm nuk u pranua: " + err);
                if (rw.Set("ColumnBarMaxSpacing", "abc") is null) Fail("rregullat: teksti \"abc\" u pranua si numër");
                if (rw.ChangedCount != 1) Fail($"rregullat: {rw.ChangedCount} ndryshime, duhej 1");
                await rw.ApplyCore();
                await Rule("zbatuar");
                if (Math.Abs(Session.Rules.StirrupNormalMax - 150) > 1e-6 || rw.ChangedCount != 0) Fail("rregullat: vlera e re nuk u zbatua te projekti");
                if (Session.Checks.Count == 0) Fail("rregullat: projekti nuk u rikontrollua");
                rw.Set("StirrupHookFactor", "5");
                rw.Find("grepi");
                await Rule("jashte_normes");
                if (rw.Id != "RH-07" || rw.BadText.Length == 0) Fail($"rregullat: grepi 5Ø duhej të dilte jashtë normës ({rw.Id} {rw.BadText})");
                rw.CloseNow();
                foreach (var ext in new[] { "dwg", "dxf", "pdf" })
                {
                    step = "eksporti i rregullave " + ext;
                    var file = Path.Combine(dir, $"rregullat.{ext}");
                    var text = await Output.ToFile(file, () => new[] { RuleSheet.Pack(new Vk.Core.Rules.Urim()) });
                    rep.AppendLine(text);
                    if (text.Contains("nuk dolën") || !File.Exists(file)) Fail("eksporti i rregullave " + ext);
                }
                step = "demo demoPlane (eksporti)";
                if (!await w.DemoCore("demoPlane")) Fail("demo demoPlane (eksporti)");
                foreach (var ext in new[] { "dwg", "dxf", "pdf" })
                {
                    step = "eksporti " + ext;
                    var text = await Output.ToFile(Path.Combine(dir, $"projekti.{ext}"), SheetKinds.All, null);
                    rep.AppendLine(text);
                    if (text.Contains("nuk dolën") || !File.Exists(Path.Combine(dir, $"projekti.{ext}"))) Fail("eksporti " + ext);
                }
                await FileSteps(w);
                step = "demo demoPlane (Claude)";
                if (!await w.DemoCore("demoPlane")) Fail(step);
                await BridgeSteps(w);
                step = "raporti teknik (Word)"; var docx = Path.Combine(dir, "raporti.docx"); var said = await ReportOut.ToFile(docx); rep.AppendLine(said); if (said.Contains("KUJDES") || !File.Exists(docx)) Fail(step);
                foreach (var comp in new[] { null, Components.Columns })
                {
                    step = "eksporti Excel " + comp;
                    var file = Path.Combine(dir, $"tabelat{comp}.xlsx"); var text = await ExcelOut.ToFile(file, comp);
                    rep.AppendLine(text);
                    if (text.Contains("KUJDES") || !File.Exists(file)) Fail(step);
                }
            }
            catch (Exception ex) { Fail(ex.ToString()); }
            app.Shutdown();
        };
        app.Run(w);
        try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch (IOException) { }
        rep.AppendLine(code == 0 ? "NË RREGULL" : "DËSHTOI");
        File.WriteAllText(Path.Combine(dir, "prova.txt"), rep.ToString(), new UTF8Encoding(true));
        return code;

        // skedari .vaeku: ruajtja, hapja, .bak, përditësimi i modelit, ruajtja automatike dhe rikuperimi pas një mbylljeje të papritur
        async Task FileSteps(MainWindow main)
        {
            Directory.CreateDirectory(temp);
            string file = Path.Combine(temp, "Prova e skedarit.vaeku");
            void Is(bool ok, string what) { if (!ok) Fail($"skedari: {what}"); }
            static Task Bg(Action go) => Task.Run(go);
            static Task Rebar(string mark, string bars) => Bg(() => { lock (Session.Gate) ProjectTools.SetColumnRebar(A(("target", mark), ("longitudinal", bars), ("stirrups", "8/10/15"))); });
            async Task Close()     // pa pyetur: ndryshimet e provës hidhen poshtë
            {
                Host.Ending = true;
                var done = new TaskCompletionSource(); Shell.CloseThen(done.SetResult); await done.Task;
                Host.Ending = false;
            }

            step = "skedari: demo";
            if (!await main.DemoCore("Demo")) Fail(step);
            Is(!ProjectDoc.Dirty && ProjectDoc.File is null, "demoja e sapohapur thotë \"e paruajtur\"");
            await Rebar("K1", "12Ø20");
            Is(ProjectDoc.Dirty, "hekuri me dorë nuk e bëri projektin të paruajtur");
            step = "skedari: ruajtja";
            await Bg(() => ProjectDoc.Save(file));
            Is(File.Exists(file) && !ProjectDoc.Dirty && ProjectDoc.File == file && Session.DocFile == file, "ruajtja e parë");
            await Rebar("K2", "12Ø20");
            Is(ProjectDoc.Dirty, "ndryshimi i dytë nuk u pa");
            Is(await Task.Run(ProjectDoc.SaveQuiet) is null && !ProjectDoc.Dirty && File.Exists(file + ".bak"), "ruajtja pas dritares ose .bak");
            step = "skedari: mbyllja dhe hapja";
            await Bg(ProjectDoc.Close);
            Is(Session.Project is null && ProjectDoc.Title == "", "mbyllja e projektit");
            Is(await main.FileCore(file) && Session.Manual.Columns.Count == 2 && !ProjectDoc.Dirty, $"hapja: {Session.Manual.Columns.Count} kolona me dorë");
            await Settle(); Shot(main, "11_skedari_ballina");
            Is(await main.FileCore(file + ".bak") && Session.Manual.Columns.Count == 1 && ProjectDoc.File is null && ProjectDoc.Dirty, $"hapja e .bak: {Session.Manual.Columns.Count} kolona me dorë");
            await File.WriteAllTextAsync(Path.Combine(temp, "i prishur.vaeku"), "kjo nuk është zip");
            Is(!await main.FileCore(Path.Combine(temp, "i prishur.vaeku")) && Session.Manual.Columns.Count == 1, "skedari i prishur duhej refuzuar dhe projekti të mbetej");

            // ndryshime ende në dritare → ruajtja automatike → programi "rrëzohet" → rikuperimi
            step = "skedari: rikuperimi";
            if (!await main.FileCore(file)) Fail(step);
            var row = Components.List(Session.Project!, Session.Rules, Components.Columns, Session.Checks).First(i => i.Ref.Length > 0);
            var draft = new PanelDraft(Components.Columns, row.Ref, row.Mark, new() { ["stafat"] = "Ø8/10/45" });
            var cw = ComponentWindow.Show(Components.Columns, draft: draft)!; Fix(cw, 1720, 980);
            if (!await Until(() => cw.Idle, 90)) Fail("skedari: dritarja e kolonave nuk mbaroi");
            await Settle(); Shot(cw, "11_skedari_paneli");
            var kept = ComponentWindow.Draft();
            Is(cw.Unsaved && kept is not null && kept.Ref == row.Ref && kept.Values.GetValueOrDefault("stafat") == "Ø8/10/45", $"paneli i rikthyer: {cw.StatusText} / {kept?.Values.GetValueOrDefault("stafat")}");
            var pw = PlanWindow.Show()!; Fix(pw, 1720, 980);
            if (!await Until(() => pw.Idle, 90)) Fail("skedari: plani nuk mbaroi");
            pw.Editor.Select(new[] { pw.Editor.Lv.Els.First(e => e.Cat == Vk.Core.Cat.Column && !e.Below).Id }); pw.Editor.By(new Vk.Core.P2(150, 0), PlanTool.Move);
            Is(PlanWindow.Draft()?.File.Ops.Count == 1, "plani i paruajtur nuk u pa");
            main.AutosaveNow();
            Is(ProjectDoc.AutoAt is not null, "ruajtja automatike nuk shkroi");
            // "rrëzimi": një kopje e dosjes së punës me një proces që nuk ekziston
            string work = Session.Folder!, dead = work + "_rrezuar";
            Directory.CreateDirectory(dead);
            foreach (var f in Directory.GetFiles(work)) File.Copy(f, Path.Combine(dead, Path.GetFileName(f)));
            var state = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(dead, WorkFolder.StateName)))!;
            state["pid"] = 1; state["started"] = "2001-01-01T00:00:00Z";
            await File.WriteAllTextAsync(Path.Combine(dead, WorkFolder.StateName), state.ToJsonString());
            await Close(); await Bg(ProjectDoc.Close);
            var lost = await Task.Run(ProjectDoc.Lost);
            Is(lost.Count == 1, $"{lost.Count} punë për rikuperim, duhej 1");
            if (lost.Count == 0) return;
            var rec = new RecoveryWindow(lost) { ShowInTaskbar = true, WindowStartupLocation = WindowStartupLocation.CenterScreen }; rec.Show(); await Settle(); Shot(rec, "11_skedari_rikuperimi"); rec.Close();
            Is(await main.RecoverCore(lost[0]), "rikuperimi dështoi");
            cw = ComponentWindow.Current; pw = PlanWindow.Current;
            if (cw is null || pw is null) { Fail("skedari: rikuperimi nuk hapi dy dritaret"); return; }
            if (!await Until(() => cw.Idle && pw.Idle, 90)) Fail("skedari: dritaret e rikuperuara nuk mbaruan");
            await Settle();
            Is(cw.Unsaved && ComponentWindow.Draft()?.Values.GetValueOrDefault("stafat") == "Ø8/10/45" && pw.Plan.Dirty && pw.Plan.File.Ops.Count == 1 && ProjectDoc.File == file && !ProjectDoc.Dirty,
               $"pas rikuperimit: paneli {cw.StatusText}, plani {pw.Plan.File.Ops.Count} ndryshime, skedari {ProjectDoc.File}");
            step = "skedari: ruajtja nga menuja";
            await main.SaveCurrent();     // si Ctrl+S: së pari dritaret, pastaj skedari
            Is(!cw.Unsaved && !pw.Plan.Dirty && !ProjectDoc.Dirty && Session.Plan.Ops.Count == 1, $"Ruaj: paneli i paruajtur {cw.Unsaved}, plani {pw.Plan.Dirty}, skedari {ProjectDoc.Dirty}; {cw.StatusText}");
            Is(Session.Manual.Columns.Any(c => c.Stirrups.Contains("10/45")), "ruajtja e planit e hodhi poshtë ndryshimin e panelit");
            Is((await Task.Run(ProjectDoc.Lost)).Count == 0, "puna e rikuperuar ofrohet përsëri");
            bool clean = await Until(() => JsonNode.Parse(File.ReadAllText(Path.Combine(Session.Folder!, WorkFolder.StateName)))! is { } g && g["plan"] is null && g["panel"] is null, 20);
            Is(clean, "drafti i ruajtur mbeti te dosja e punës: do ofrohej si punë e paruajtur");

            // projekt nga burimi → .vaeku → modeli i ri, ndryshimet mbeten
            step = "skedari: përditësimi i modelit";
            await Close();
            string src = Path.Combine(temp, "burimi"), json = Path.Combine(src, "vk_cad.json"), file2 = Path.Combine(temp, "Nga burimi.vaeku");
            Directory.CreateDirectory(src);
            var model = Vk.Core.Sources.Demo.Build(); model.Info.Object = "PROVA E SKEDARIT"; Vk.Core.VkJson.Save(model, json);
            await Bg(() => ProjectDoc.Link(json, null));
            Is(ProjectDoc.Linked && !ProjectDoc.Dirty && Session.DocFile is null, "hapja nga burimi");
            await Rebar("K1", "12Ø20");
            Is(File.Exists(Path.Combine(src, "vk_manual.json")) && !ProjectDoc.Dirty, "te projekti nga burimi ndryshimet ruhen pranë tij");
            await Bg(() => ProjectDoc.Save(file2));
            Is(!ProjectDoc.Linked && ProjectDoc.CanUpdate && Session.Working, "projekti nga burimi nuk kaloi te skedari");
            int levels = Session.Project!.Levels.Count; var before = await File.ReadAllTextAsync(Path.Combine(src, "vk_manual.json"));
            model.Info.Object = "MODELI I RI"; Vk.Core.VkJson.Save(model, json);
            await Rebar("K2", "12Ø20");
            Is(await File.ReadAllTextAsync(Path.Combine(src, "vk_manual.json")) == before, "pas ruajtjes si .vaeku ndryshimet shkruhen ende te burimi");
            Is(await main.UpdateCore(json, null) && Session.Project!.Info.Object == "MODELI I RI" && Session.Manual.Columns.Count == 2 && Session.Project.Levels.Count == levels && ProjectDoc.File == file2 && ProjectDoc.Dirty,
               $"përditësimi: {Session.Project!.Info.Object}, {Session.Manual.Columns.Count} kolona me dorë, skedari {ProjectDoc.File}");
            rep.AppendLine($"skedari: {new FileInfo(file).Length / 1024} KB, {new FileInfo(file2).Length / 1024} KB; {ProjectDoc.Title}{(ProjectDoc.Dirty ? "*" : "")}");
            await Bg(ProjectDoc.Close);
        }

        static JsonObject A(params (string K, JsonNode? V)[] v) { var o = new JsonObject(); foreach (var (k, x) in v) o[k] = x; return o; }

        // mjetet e Claude-it nga kanali i vërtetë, si ura: leximi, provat, ruajtja, pamjet; pastaj dritarja "Lidhjet"
        async Task BridgeSteps(MainWindow main)
        {
            step = "Claude: nisja";
            var pipe = "VAEKU_Studio_PROVA_" + Environment.ProcessId;
            ClaudeBridge.Start(main, pipe);
            if (!await Until(() => CadClient.IsUp(pipe, 100), 20)) { Fail("Claude: kanali nuk u hap"); return; }
            async Task<string> Tool(string name, JsonObject? a = null, bool bad = false, string? png = null)
            {
                step = "Claude: " + name;
                var r = await Task.Run(() => McpPipe.Send(pipe, new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = "tools/call", ["params"] = new JsonObject { ["name"] = name, ["arguments"] = a ?? new JsonObject() } }));
                var content = r?["result"]?["content"] as JsonArray;
                var text = content?.FirstOrDefault(c => c?["type"]?.ToString() == "text")?["text"]?.ToString() ?? r?.ToJsonString() ?? "pa përgjigje";
                if (content?.FirstOrDefault(c => c?["type"]?.ToString() == "image") is { } im && png is not null) File.WriteAllBytes(Path.Combine(dir, $"09_claude_{png}.png"), Convert.FromBase64String(im["data"]!.ToString()));
                else if (png is not null) Fail($"Claude {name}: pa pamje: {text}");
                if ((r?["result"]?["isError"]?.GetValue<bool>() ?? true) != bad) Fail($"Claude {name}: {(bad ? "duhej refuzuar" : "gabim")}: {text}");
                rep.AppendLine($"Claude {name}: {text.Split('\n')[0]}");
                return text;
            }

            var st = await Tool("status");
            if (!st.Contains("demo")) Fail("Claude status: " + st);
            foreach (var k in ComponentKinds.All.Where(k => k.Has(Session.Project!)))
                if (!(await Tool("list_elements", A(("kind", KeyFor(k.Key))))).Contains(" | ")) Fail("Claude list_elements bosh: " + k.Key);
            static string KeyFor(string key) => "columns walls beams cores basement slabs foundations stairs ramps pools".Split(' ').First(n => StudioCatalog.Component(n) == key);
            await Tool("list_sheets", A(("kind", "columns")));
            await Tool("sheet_image", A(("code", "K-SP-02"), ("width", 1800)), png: "plani");
            await Tool("sheet_image", A(("kind", "columns"), ("mark", "K1")), png: "K1");
            await Tool("sheet_image", A(("kind", "columns"), ("mark", "K1"), ("block", "prerja1")), png: "K1_prerja");
            await Tool("sheet_image", A(("code", "K-K-99")), bad: true);
            var one = Components.List(Session.Project!, Session.Rules, Components.Columns, Session.Checks).First(i => i.Ref.Length > 0);
            await Tool("edit_rebar", A(("element", one.Ref)));
            await Tool("edit_rebar", A(("element", one.Ref), ("values", A(("stafat", "Ø8/10/45")))));
            if (Session.Manual.Columns.Count != 0) Fail("Claude: prova pa apply u ruajt");
            await Tool("set_column_rebar", A(("target", one.Mark), ("longitudinal", "12Ø20"), ("stirrups", "8/10/15")));
            if (Session.Manual.Columns.Count == 0) Fail("Claude: hekuri i kolonës nuk u ruajt");
            var plan = await Tool("list_elements", A(("kind", "plan")));
            var id = Session.Project!.Elements.First(e => e.Cat == Vk.Core.Cat.Column && plan.Contains($"  {e.Id} | ")).Id;
            JsonArray Move() => new(A(("do", "move"), ("ids", new JsonArray(id)), ("dx", 20)));
            await Tool("edit_plan", A(("steps", Move())));
            if (Session.Plan.Ops.Count != 0) Fail("Claude: prova e planit u ruajt");
            await Tool("edit_plan", A(("steps", Move()), ("apply", true)));
            if (Session.Plan.Ops.Count != 1) Fail("Claude: ndryshimi i planit nuk u ruajt");
            await Tool("edit_plan", A(("undo", 1)));
            if (Session.Plan.Ops.Count != 0) Fail("Claude: ndryshimi i planit nuk u hoq");
            await Tool("open_window", A(("kind", "beams"), ("mark", "T1")));
            await Tool("window_image", png: "dritarja");
            await Tool("open_window", A(("kind", "plan")));
            // ndryshime të paruajtura të përdoruesit: Claude nuk punon mbi to
            var pw = PlanWindow.Current!; pw.Editor.Select(new[] { id }); pw.Editor.By(new Vk.Core.P2(100, 0), PlanTool.Move);
            await Tool("set_rules", A(("rules", A(("class", "DCH")))), bad: true);
            pw.Editor.Undo();
            await Tool("get_rules", A(("search", "class")));
            await Tool("check");
            await Tool("quantities");
            await Tool("export", A(("format", "dwg"), ("kind", "beams"), ("marks", "T1"), ("path", Path.Combine(dir, "claude_T1.dwg"))));
            await Tool("export", A(("format", "dwg"), ("kind", "beams"), ("path", Path.Combine(dir, "claude_T1.dwg"))), bad: true);
            await Tool("export_excel", A(("path", Path.Combine(dir, "claude.xlsx"))));
            await Tool("export_ifc", A(("path", Path.Combine(dir, "claude.ifc"))));
            // demoja ka hekurin me dorë të Claude-it: pa e ruajtur, një projekt tjetër hapet vetëm kur përdoruesi e thotë
            await Tool("load_demo", A(("kind", "nuk ka"), ("discard", true)), bad: true);
            await Tool("load_demo", A(("kind", "Demo")), bad: true);
            var mine = Path.Combine(dir, "claude.vaeku");
            await Tool("save_project", bad: true);
            await Tool("save_project", A(("path", mine)));
            if (!File.Exists(mine) || ProjectDoc.Dirty) Fail("Claude save_project: skedari mungon ose projekti mbeti i paruajtur");
            await Tool("load_demo", A(("kind", "Demo")));
            await Tool("load_files", A(("project_file", mine)));
            if (Session.Manual.Columns.Count != 1) Fail("Claude load_files: hekuri me dorë nuk u kthye nga skedari");
            await Tool("set_column_rebar", A(("target", one.Mark), ("longitudinal", "14Ø20"), ("stirrups", "8/10/15")));
            if (ProjectDoc.Dirty) Fail("Claude: ndryshimi i ruajtur nuk shkoi te skedari");
            await Tool("load_demo", A(("kind", "Demo"), ("discard", true)));
            if (Shell.AnyOpen) Fail("Claude load_demo: dritaret e projektit të vjetër mbetën hapur");
            step = "Lidhjet";
            var lw = LinksWindow.Show(main);
            await Settle();
            Shot(lw, "10_lidhjet");
            foreach (var c in new[] { "midas", "revit", "claude", "gpt", "autocad" }) if (lw.Text(c).Length == 0) Fail("Lidhjet: gjendja bosh te " + c);
            lw.Close();
            await Tool("load_demo", A(("kind", "demoPlane")));
        }

        // dritarja e planit: pamjet, lëvizja me distancë të shkruar, hapja, kontrolli, shënimet, 3D, ruajtja
        async Task PlanSteps()
        {
            step = "plani: hapja";
            if (PlanWindow.Show() is not { } w) { Fail("dritarja e planit nuk u hap"); return; }
            Fix(w, 1720, 980);
            async Task Pl(string tag)
            {
                step = "plani " + tag;
                if (!await Until(() => w.Idle, 90)) Fail($"plani {tag}: nuk mbaroi për 90 s");
                await Settle();
                Shot(w, "07_plani_" + tag);
                rep.AppendLine($"plani {tag}: {w.StatusText}");
                if (w.StatusText.StartsWith("GABIM")) Fail($"plani {tag}: {w.StatusText}");
            }
            await Pl("hapja");
            if (w.Plan.Dirty) Fail("plani: ndryshime të paruajtura pa prekur asgjë");
            var ed = w.Editor;
            var col = ed.Lv.Els.Where(e => e.Cat == Vk.Core.Cat.Column && !e.Below).OrderBy(e => (e.A - new Vk.Core.P2(5000, 10000)).Len).First();
            PlanWindow.Show(col.Id);
            await Pl("kolona");
            ed.Start(PlanTool.Move);
            ed.Move(col.A + new Vk.Core.P2(700, 40), 60);
            foreach (var ch in "20") ed.Type(ch);
            await Pl("levizja");
            ed.Key("Enter");
            if (!ed.Message.Contains("20") && w.Plan.File.Ops.Count != 1) Fail("plani: lëvizja 20 cm nuk u bë: " + ed.Message);
            await Pl("pas_levizjes");
            ed.Resize(300, 300);
            w.ShowCheck(true);
            await Pl("kontrolli");
            ed.Select(Array.Empty<string>());
            var slab = ed.Lv.Els.Where(e => e.Cat == Vk.Core.Cat.Slab).OrderByDescending(e => Math.Abs(Vk.Core.Geo.Area(e.Poly))).First();
            w.ShowCheck(false);
            ed.Select(new[] { slab.Id });
            if (!ed.SetSlab(SlabKind.JoistCross, 300, new Vk.Core.JoistSpec { Fill = "tullë" })) Fail("plani: soleta me traveta: " + ed.Message);
            await Pl("traveta");
            w.ShowSegment("3D");
            await Pl("3D");
            w.ShowSegment("Fleta");
            await Pl("fleta");
            w.ShowSegment("Prerjet");
            if (!ed.AddCut(ed.CutProposal(true)!)) Fail("prerjet: vija 1-1: " + ed.Message);
            await Pl("prerja_1-1");
            ed.EditPage(x => { x.Bars = true; x.Levels = new() { ed.Level.Id }; }, "me armim");
            await Pl("prerja_kati_me_armim");
            if (w.CutSheetText is not { } po || !po.StartsWith("K-PO-01") || po.EndsWith(" hekura 0")) Fail("prerjet: fleta K-PO: " + w.CutSheetText);
            w.ShowSegment("Plani");
            w.ShowNotes(true);
            await Pl("shenimet");
            w.ShowNotes(false);
            int n = w.Plan.File.Ops.Count;
            while (w.Plan.CanUndo) ed.Undo();
            await Pl("zbrapsja");
            if (n != 3 || w.Plan.File.Ops.Count != 0) Fail($"plani: {n} ndryshime para zbrapsjes (duhej 3), {w.Plan.File.Ops.Count} pas saj");
            step = "plani: mbyllja";
            var closed = new TaskCompletionSource();
            PlanWindow.CloseThen(closed.SetResult);
            await closed.Task;
        }

        async Task<bool> Until(Func<bool> ok, int seconds)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (!ok()) { if (DateTime.UtcNow > end) return false; await Task.Delay(100); }
            return true;
        }

        async Task Settle()
        {
            for (int i = 0; i < 3; i++) { await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); await Task.Delay(150); }
        }

        // përmasa e fiksuar e pamjes, sado i vogël të jetë ekrani i makinës që bën provën
        static void Fix(Window win, double width, double height)
        {
            var el = (FrameworkElement)win.Content;
            win.Content = null;
            el.Width = width; el.Height = height;
            var cv = new Canvas();
            cv.Children.Add(el);
            win.Content = cv;
        }

        void Shot(Window win, string name)
        {
            var el = win.Content is Canvas cv ? (FrameworkElement)cv.Children[0] : (FrameworkElement)win.Content;
            const double k = 1.25;
            double w = el.ActualWidth + el.Margin.Left + el.Margin.Right, h = el.ActualHeight + el.Margin.Top + el.Margin.Bottom;
            var bmp = new RenderTargetBitmap((int)(w * k), (int)(h * k), 96 * k, 96 * k, PixelFormats.Pbgra32);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) dc.DrawRectangle(win.Background, null, new Rect(0, 0, w, h));
            bmp.Render(dv);
            bmp.Render(el);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var f = File.Create(Path.Combine(dir, name + ".png"));
            enc.Save(f);
        }
    }
}
