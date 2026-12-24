using System.IO;
using System.Text.Json;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: ExtensionApplication(typeof(Vk.Cad.VkPlugin))]
[assembly: CommandClass(typeof(Vk.Cad.Commands))]

namespace Vk.Cad;

public sealed class VkPlugin : IExtensionApplication
{
    public void Initialize()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is System.Exception ex) VkLog.Write("UNHANDLED", ex);
        };
        VkLog.Write("START", null, $"VaekuCad {typeof(VkPlugin).Assembly.GetName().Version} në AutoCAD {AcApp.Version}");
        try { VkRibbon.Init(); } catch (System.Exception ex) { VkLog.Write("RIBBON", ex); }
        try { McpBridge.Start(); } catch (System.Exception ex) { VkLog.Write("MCP", ex); }
        try { ClaudeLight.Start(); } catch (System.Exception ex) { VkLog.Write("DRITA", ex); }
        CheckPalette.OnOpen = Commands.ZoomToElement;
        HostHooks();
        try { LiveEdit.Start(); } catch (System.Exception ex) { VkLog.Write("REDAKTORI", ex); }
        var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
        ed?.WriteMessage("\nVAEKU Armimi u ngarkua – skeda \"VAEKU Armimi\" në ribbon. Komandat: VKNDIHME.\n");
    }
    public void Terminate() { try { McpBridge.Stop(); } catch { } }

    /// <summary>Dritaret (Vk.Ui) brenda AutoCAD-it: hapen si dritare AutoCAD-i, Design dërgon VKKOLONACAD / VKMURCAD.</summary>
    static void HostHooks()
    {
        Host.Name = "AutoCAD";
        Host.ShowModeless = w => Autodesk.AutoCAD.ApplicationServices.Application.ShowModelessWindow(w);
        Host.Link = () => (ClaudeLight.On, ClaudeLight.On ? "Claude i lidhur" : "Claude i palidhur", "Claude Desktop përmes VkMcp (VKCLAUDE)");
        Host.Design = (kind, marks, layouts) =>
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null) return Task.FromResult("Nuk ka vizatim të hapur në AutoCAD.");
            var k = ComponentKinds.Get(kind);
            if (kind != Components.Columns && !k.Sheets.Contains(SheetKinds.Walls))
            {
                // trarët, soletat, themeli, shkallët, rampa, pishina: fletët e dritares vizatohen direkt
                var done = new List<string>(); var errs = new List<string>();
                lock (Session.Gate)
                    foreach (var sk in k.Sheets)
                        foreach (var pack in Session.PacksOf(sk, marks?.ToHashSet(StringComparer.OrdinalIgnoreCase), new List<string>(), (code, ex) => VkLog.Write("fleta " + code, ex)))
                        {
                            errs.AddRange(pack.Errors);
                            if (pack.Sheets.Count == 0) continue;
                            Commands.DrawPack(pack, layouts);
                            if (done.Count == 0) Commands.ZoomToSheet(pack.Sheets[0].Code);
                            done.AddRange(pack.Sheets.Select(x => x.Code));
                        }
                return Task.FromResult(done.Count == 0 ? "Asnjë fletë për t'u vizatuar. " + string.Join("; ", errs.Take(3))
                    : $"U vizatuan {done.Count} fletë ({done[0]}{(done.Count > 1 ? " … " + done[^1] : "")})." + (errs.Count > 0 ? $" Kujdes, {errs.Count} nuk dolën: {string.Join("; ", errs.Take(3))}" : ""));
            }
            string cmd = kind == Components.Columns ? "VKKOLONACAD" : "VKMURCAD";
            string list = marks is null ? "" : string.Join(",", marks);
            doc.SendStringToExecute($"{cmd} {(layouts ? "Po" : "Jo")} {list}\n", true, false, true);
            return Task.FromResult($"U dërgua në AutoCAD ({cmd}): " + (marks is null
                ? $"të gjitha fletët {Components.SheetType(kind)}"
                : $"vetëm {string.Join(", ", marks)}") + " me ndryshimet dhe zgjedhjet e kësaj dritareje.");
        };
        Host.DrawPack = (pack, layouts) =>
        {
            if (AcApp.DocumentManager.MdiActiveDocument is null) return Task.FromResult("Nuk ka vizatim të hapur në AutoCAD.");
            if (pack.Sheets.Count == 0) return Task.FromResult("Asnjë fletë për t'u vizatuar. " + string.Join("; ", pack.Errors.Take(3)));
            lock (Session.Gate)
            {
                Commands.DrawPack(pack, layouts);
                Commands.ZoomToSheet(pack.Sheets[0].Code);
            }
            return Task.FromResult($"U vizatuan {pack.Sheets.Count} fletë ({pack.Sheets[0].Code}{(pack.Sheets.Count > 1 ? " …" : "")})."
                + (pack.Errors.Count > 0 ? $" Kujdes, {pack.Errors.Count} nuk dolën: {string.Join("; ", pack.Errors.Take(3))}" : ""));
        };
    }
}

public sealed class Commands
{
    internal static Document Doc => AcApp.DocumentManager.MdiActiveDocument;
    internal static Editor Ed => Doc.Editor;

    /// <summary>
    /// Çdo komandë kalon këtu: një gabim i papritur shkruhet në dritaren e komandave dhe në VkLog,
    /// në vend që të rrëzojë AutoCAD-in.
    /// </summary>
    static void Safe(string cmd, Action body)
    {
        VkLog.Write(cmd, null, "· VaekuCad " + Version);
        try { lock (Session.Gate) body(); }
        catch (System.Exception ex)
        {
            VkLog.Write(cmd, ex);
            try
            {
                Ed.WriteMessage($"\nGABIM në {cmd}: {ex.GetBaseException().Message}" +
                                $"\n  Detajet janë te {VkLog.PathText}. Dërgoja Claude-it.\n");
            }
            catch { }
        }
    }

    static void Flush()
    {
        foreach (var l in Session.Log) Ed.WriteMessage("\n  " + l);
        Session.Log.Clear();
        Ed.WriteMessage("\n");
    }

    static bool EnsureProject()
    {
        if (Session.Project is not null) return true;
        new Commands().Import();
        return Session.Project is not null;
    }

    [CommandMethod("VKNDIHME")] public void Help() => Safe("VKNDIHME", HelpCore);
    void HelpCore()
    {
        Ed.WriteMessage(
            "\nVAEKU Armimi – AutoCAD (EC2/EC8, mënyra shqiptare e ndërtimit)" +
            "\n  VKIMPORT     ngarko vk_cad.json (Revit) dhe/ose dosjen raw të MIDAS-it" +
            "\n  VKMIDAS      një klik: merr modelin nga MIDAS-i i hapur dhe e ngarkon (Dokumentet\\VAEKU\\MIDAS\\raw)" +
            "\n  VKCLAUDE     a është Claude i lidhur (drita jeshile/e kuqe) dhe si lidhet" +
            "\n  VKKOLONA     dritarja e kolonave: lista, fleta K-K live, paneli i armimit, FLETA DHE SHKALLA; DESIGN → AutoCAD" +
            "\n  VKMUR        dritarja e mureve (kafazi, muret, bazamenti), si VKKOLONA" +
            "\n  VKKOLONACAD / VKMURCAD   vizaton fletët K-K / K-M direkt (pa dritare)" +
            "\n  VKTRA / VKTHEMEL   armimi i trarëve; kontrolli i themeleve" +
            "\n  VKPLAN       planet e strukturave K-SP në 1:100 (ngjyrat Union Bank; katet bien saktë njëri mbi tjetrin)" +
            "\n  VKPIKETIM    plani i piketimit K-KP: themeli 1:100 dhe tabelat e largësive nga akset (kolonat, muret, themelet, pilotat), pikat e topografit" +
            "\n  VKSOLETE     armimi i soletave K-S dhe i radierit K-TH mbi planet K-SP (rrjeta e poshtme/sipërme, X/Y; pa trarë dhe transferuese)" +
            "\n  VKSHKALLE    armimi i shkallëve K-SH: prerjet e krahëve 1:25 me hekurat e shpalosur, gjunjët me kryqëzim, plani 1:50, tabelat" +
            "\n  VKRAMPE      armimi i rampave K-RA: skema tërthore/gjatësore, gjunjët, skaji i lirë; prerja 1:50, plani, prerja tërthore dhe detajet 1:20" +
            "\n  VKPISHINE    armimi i pishinave K-PI (EN 1992-3): fundi + muret, wk ≤ wk1, fitilat L, qoshet me U; prerjet 1:25, plani 1:50, detajet 1:10" +
            "\n  VKTRAVETA    detajet e soletave me traveta K-ST: brinja si tra T, Poz. 1–6, brezat e plotë, brinjët shpërndarëse; prerjet 1:5/1:20, tabela e brinjëve" +
            "\n  VKKONTROLLO  kontrolli i të gjitha elementeve: KALON / NUK KALON / PA ARMIM + sa mungon" +
            "\n  VKHEKUR      fut vetë hekurin e një kolone (12Ø20, 4x3Ø20, Ø8/10/15); pluginu e kontrollon" +
            "\n  VKEDITO      armimi live: kliko kolonë/tra/mur/soletë/themel → paleta me hekurin, stafat, kontrollet dhe prerjen" +
            "\n  VKEDITOLIVE  ndiz/fik hapjen e paletës me një klikim mbi elementin" +
            "\n  VKHEKURVIZ   vizato vetë një hekur (PLINE) dhe zgjidhe: pluginu e njeh (Ø, sasia, forma, L, tabela, prerja 12 m)" +
            "\n  VKHEKURVIZPASTRO  heq nga lista hekurat me dorë që i ke fshirë nga vizatimi" +
            "\n  VKEXCEL      tabelat e hekurit dhe të betonit të gjithë strukturës në Excel (.xlsx)" +
            "\n  VKPRERJA     hekuri i të gjithë projektit dhe plani i prerjes nga shufrat 12 m (firo minimale), fletët K-PR" +
            "\n  VKFLETA      zgjidh formatin e fletës (për të gjitha ose për një markë)" +
            "\n  VKPROVA      vetëprova: armimi, kontrolli dhe të gjitha fletët pa vizatuar; raporti te %LOCALAPPDATA%\\VAEKU\\VKPROVA.txt" +
            "\n  VKSTUDIO     hap Vaeku Studio, programin më vete (dritaret e armimit, eksporti DWG / DXF / PDF)" +
            "\n  VKBIBLIOTEKA biblioteka e stafave dhe hekurave: figura, ku përdoret, si vendoset, llogaritja EC2/EC8 me vlerat e tua" +
            "\n  VKRREGULLAT  rregullat konstruktive EC2/EC8 dhe të studios: vlera, neni, cilat elemente nuk i plotësojnë; vlerat ndryshohen dhe projekti riarmohet" +
            "\n  VKLISTA      K-00 kopertina, lista e fletëve të vizatuara, specifikimet; një layout për çdo fletë në rendin e listës" +
            "\n  VKPROJEKTI   tabela e fletës: objekti, investitori, faza, projektuesi, data (një herë për projektin)" +
            "\n  VKSTIL / VKINFO / VKRIBBON\n");
    }

    [CommandMethod("VKRIBBON")] public void Ribbon() => Safe("VKRIBBON", RibbonCore);
    void RibbonCore() { VkRibbon.Build(); Ed.WriteMessage("\nSkeda VAEKU Armimi u rikrijua.\n"); }

    /// <summary>Hap Vaeku Studio (programi më vete, te dosja Studio pranë pluginit) me projektin e ngarkuar këtu.</summary>
    [CommandMethod("VKSTUDIO")] public void Studio() => Safe("VKSTUDIO", StudioCore);
    void StudioCore()
    {
        var exe = Path.Combine(Path.GetDirectoryName(typeof(Commands).Assembly.Location) ?? "", "Studio", "VaekuStudio.exe");
        if (!File.Exists(exe)) { Ed.WriteMessage($"\nVaeku Studio nuk u gjet te {exe}. Instalo versionin e fundit të VaekuCad.bundle.\n"); return; }
        var si = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! };
        if (Session.RevitJson is { } r) { si.ArgumentList.Add("--revit"); si.ArgumentList.Add(r); }
        if (Session.MidasRaw is { } m) { si.ArgumentList.Add("--midas"); si.ArgumentList.Add(m); }
        System.Diagnostics.Process.Start(si)?.Dispose();
        Ed.WriteMessage("\nVaeku Studio po hapet. Fletët e tij vijnë këtu me \"Design → AutoCAD\".\n");
    }

    /// <summary>Biblioteka e stafave dhe hekurave (LibraryWindow): modelet, vendosja dhe llogaritja. Nuk i duhet projekt.</summary>
    [CommandMethod("VKBIBLIOTEKA")] public void Library() => Safe("VKBIBLIOTEKA", () => LibraryWindow.Show());

    /// <summary>Rregullat konstruktive (RulesWindow): libri EC2/EC8 me vlerat e studios që ndryshohen. Nuk i duhet projekt.</summary>
    [CommandMethod("VKRREGULLAT")] public void Rules() => Safe("VKRREGULLAT", () => RulesWindow.Show());

    /// <summary>K-00 kopertina, lista e fletëve të vizatuara dhe specifikimet; pastaj një layout për çdo fletë, në rendin e listës.</summary>
    [CommandMethod("VKLISTA")] public void SheetIndex() => Safe("VKLISTA", () =>
    {
        var lk = new PromptKeywordOptions("\nKrijo layout për çdo fletë të vizatuar, në rendin e listës? [Po/Jo]", "Po Jo") { AllowNone = true };
        lk.Keywords.Default = "Po";
        var lr = Ed.GetKeywords(lk);
        if (lr.Status == PromptStatus.Cancel) return;
        Ed.WriteMessage("\n" + SheetIndexCore(lr.StringResult != "Jo") + "\n");
        Flush();
    });

    internal static string SheetIndexCore(bool layouts)
    {
        if (Session.Project is not { } p) return "Hap më parë projektin (Revit ose MIDAS).";
        var list = Session.SheetAt.Where(x => !x.Key.StartsWith(CoverSheet.Prefix))
            .Select(x => new CoverSheet.Entry(x.Key, Session.SheetTitle.GetValueOrDefault(x.Key, "").Replace('\n', ' '), x.Value.F.Name, Session.SheetScales.GetValueOrDefault(x.Key, ""))).ToList();
        if (list.Count == 0) return "Vizato më parë fletët: lista ndërtohet nga ato që janë në vizatim.";
        DrawPack(CoverSheet.Pack(p, Session.Rules, list), false);
        if (!layouts) return $"K-00 dhe lista me {list.Count} fletë u vizatuan.";
        var db = AcApp.DocumentManager.MdiActiveDocument.Database;
        var codes = CoverSheet.Sorted(Session.SheetAt.Keys, k => k).ToList();
        int n = 0;
        foreach (var c in codes)
            try { CadLayouts.Create(db, Session.SheetAt[c].F, c, Session.SheetAt[c].O, Session.Log); n++; }
            catch (System.Exception ex) { Session.Log.Add($"{c}: layout-i dështoi ({ex.Message})."); }
        CadLayouts.Arrange(db, codes, Session.Log);
        return $"K-00, lista dhe {n} layout-e në rendin e listës. PDF: komanda PUBLISH, ose Vaeku Studio → Eksporto projektin → PDF.";
    }

    /// <summary>Tabela e fletës: objekti, investitori, faza, projektuesi, data – një herë për projektin (vk_projekti.json).</summary>
    [CommandMethod("VKPROJEKTI")] public void ProjectData() => Safe("VKPROJEKTI", () =>
    {
        if (Session.Project is null) { Ed.WriteMessage("\nHap më parë projektin (Revit ose MIDAS).\n"); return; }
        if (ProjectInfoWindow.Ask(null)) Ed.WriteMessage("\nTë dhënat u ruajtën: dalin në fletët që vizatohen tani e tutje.\n");
    });

    [CommandMethod("VKSTIL")] public void Style() => Safe("VKSTIL", StyleCore);
    void StyleCore()
    {
        using var lk = Doc.LockDocument();
        using var tr = Doc.Database.TransactionManager.StartTransaction();
        CadStyles.Ensure(Doc.Database, tr);
        foreach (var s in new[] { 10, 20, 25, 50, 75, 100 }) CadStyles.DimStyle(Doc.Database, tr, s);
        tr.Commit();
        Ed.WriteMessage("\nStilet VK u krijuan (shtresat VK-*, tekstet VK/VK-B, kuotat VK-1-10 … VK-1-100 në cm).\n");
    }

    [CommandMethod("VKIMPORT")] public void Import() => Safe("VKIMPORT", ImportCore);
    void ImportCore()
    {
        var kw = new PromptKeywordOptions("\nBurimi i të dhënave [Revit/Midas/Dyja/Demo/demoMure/demoTra]", "Revit Midas Dyja Demo demoMure demoTra") { AllowNone = true };
        kw.Keywords.Default = "Dyja";
        var k = Ed.GetKeywords(kw);
        if (k.Status is not (PromptStatus.OK or PromptStatus.None)) return;
        var mode = k.Status == PromptStatus.None ? "Dyja" : k.StringResult;
        Session.Log.Clear();
        try
        {
            if (mode is "Demo" or "demoMure" or "demoTra")
            {
                Session.Project = mode == "Demo" ? Demo.Build() : mode == "demoTra" ? Demo.Beams() : Demo.Walls();
                Session.RevitJson = Session.MidasRaw = null; Session.Folder = null;
            }
            else
            {
                string? revit = null, midas = null;
                if (mode is "Revit" or "Dyja")
                {
                    var r = Ed.GetFileNameForOpen(new PromptOpenFileOptions("\nZgjidh vk_cad.json (eksport nga Revit)") { Filter = "VAEKU vk_cad (*.json)|*.json" });
                    if (r.Status == PromptStatus.OK) revit = r.StringResult;
                    else if (mode == "Revit") return;
                }
                if (mode is "Midas" or "Dyja")
                {
                    var r = Ed.GetFileNameForOpen(new PromptOpenFileOptions("\nZgjidh një skedar në dosjen raw të MIDAS-it (p.sh. NODE.json)") { Filter = "MIDAS JSON (*.json)|*.json" });
                    if (r.Status == PromptStatus.OK) midas = Path.GetDirectoryName(r.StringResult);
                    else if (mode == "Midas") return;
                }
                Session.Project = Pipeline.Load(revit, midas, Session.Log);
                Session.RevitJson = revit; Session.MidasRaw = midas;
                Session.Folder = Path.GetDirectoryName(revit ?? midas);
            }
            Prepare();
        }
        catch (System.Exception ex) { Session.Log.Add("GABIM: " + ex.Message); }
        Flush();
    }

    /// <summary>Pas ngarkimit: rregullat, hekuri me dorë, formatet; armimi dhe kontrolli; përmbledhja.</summary>
    internal void Prepare()
    {
        Session.Prepare();
        Info();
        ComponentWindow.RefreshAll();
    }

    /// <summary>
    /// Një klik: merr modelin nga MIDAS-i i hapur (API), e ruan te Dokumentet\VAEKU\MIDAS\raw dhe e ngarkon.
    /// .env me çelësin gjendet vetë (dosja midas_api_tools) ose zgjidhet një herë dhe mbahet mend.
    /// </summary>
    [CommandMethod("VKMIDAS")] public void Midas() => Safe("VKMIDAS", MidasCore);
    void MidasCore()
    {
        var set = VkSettings.Load();
        var tried = new List<string>();
        string? env = VkSettings.FindKey(set.MidasEnv, tried);
        if (env is null)
        {
            Ed.WriteMessage("\nNuk e gjeta çelësin e MIDAS-it (rresht MAPI_KEY=…)" +
                            (tried.Count > 0 ? " te:\n  " + string.Join("\n  ", tried) : " (asnjë midas_api_tools\\.env ose keys.txt).") );
            var r = Ed.GetFileNameForOpen(new PromptOpenFileOptions("\nZgjidh skedarin me MAPI_KEY (një herë, pastaj mbahet mend)") { Filter = "env (*.env;*.txt;*.*)|*.env;*.txt;*.*" });
            if (r.Status != PromptStatus.OK) return;
            env = r.StringResult;
            if (MidasSource.KeyIn(env) is null) { Ed.WriteMessage($"\nTe {env} nuk ka rresht MAPI_KEY=… (çelësi nuk u shfaq).\n"); return; }
        }
        if (env.Length == 0) env = null;
        else if (!string.Equals(env, set.MidasEnv, StringComparison.OrdinalIgnoreCase)) { set.MidasEnv = env; set.Save(); }
        var raw = set.MidasRaw ?? VkSettings.DefaultRaw;
        Ed.WriteMessage($"\nPo marr modelin nga MIDAS-i…");
        List<string> got;
        try { got = Task.Run(() => MidasSource.PullAsync(raw, env)).GetAwaiter().GetResult(); }
        catch (System.Exception ex)
        {
            var msg = ex.GetBaseException().Message;
            if (msg.Contains("MAPI_KEY")) { set.MidasEnv = null; set.Save(); }
            Ed.WriteMessage("\nGABIM MIDAS: " + msg +
                            "\n  Kontrollo që MIDAS-i është i hapur dhe i lidhur (Apps → API Settings → Connect).\n");
            return;
        }
        if (!got.Contains("NODE") || !got.Contains("ELEM"))
        {
            Ed.WriteMessage($"\nMIDAS nuk dha nyjet/elementet (u morën: {string.Join(", ", got)}). A është modeli i hapur në MIDAS?\n");
            return;
        }
        Ed.WriteMessage($"\nU morën {string.Join(", ", got)} → {raw}");
        Session.Log.Clear();
        try
        {
            Session.Project = Pipeline.Load(null, raw, Session.Log);
            Session.RevitJson = null; Session.MidasRaw = raw; Session.Folder = raw;
            Prepare();
            Session.Log.Add("Gati. Vazhdo me Kolonat (VKKOLONA) ose Kontrollo (VKKONTROLLO).");
        }
        catch (System.Exception ex) { VkLog.Write("VKMIDAS", ex); Session.Log.Add("GABIM: " + ex.Message); }
        Flush();
    }

    [CommandMethod("VKCLAUDE")] public void Claude() => Safe("VKCLAUDE", () => Ed.WriteMessage(ClaudeLight.Describe()));

    [CommandMethod("VKINFO")] public void Info() => Safe("VKINFO", InfoCore);

    /// <summary>
    /// Vetëprova: kalon projektin e ngarkuar (ose demon, kur nuk ka projekt) nëpër armimin, kontrollin dhe të gjitha
    /// fletët pa vizatuar asgjë; raporti del në rreshtin e komandave dhe ruhet te %LOCALAPPDATA%\VAEKU\VKPROVA.txt.
    /// </summary>
    [CommandMethod("VKPROVA")] public void SelfTestCmd() => Safe("VKPROVA", SelfTestCore);
    void SelfTestCore()
    {
        var p = Session.Project;
        if (p is null) { p = Demo.Build(); Ed.WriteMessage("\nAsnjë projekt i ngarkuar – provoj demon e ndërtesës."); }
        Ed.WriteMessage("\nVKPROVA: armimi, kontrolli dhe të gjitha fletët (pa vizatuar)… mund të zgjasë 1–2 minuta.\n");
        var (text, err) = Vk.Core.Checks.SelfTest.Report(p, Session.Rules, Version);
        var path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(VkLog.Path)!, "VKPROVA.txt");
        try { System.IO.File.WriteAllText(path, text); } catch { }
        VkLog.Write("VKPROVA", null, "\n" + text);
        Ed.WriteMessage("\n" + text.Replace("\r", "") + $"\nRaporti: {path}\n");
    }

    /// <summary>Versioni i pluginit (0.1.0+commit nga GitHub), për ta shkruar në raportin e provës.</summary>
    internal static string Version =>
        typeof(Commands).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion is { } v
            ? (v.Length > 20 && v.Contains('+') ? v[..(v.IndexOf('+') + 8)] : v) : "?";
    void InfoCore() => Ed.WriteMessage(InfoText());

    /// <summary>Përmbledhja e projektit të ngarkuar (VKINFO dhe ura MCP).</summary>
    internal static string InfoText()
    {
        var p = Session.Project;
        var ver = $"\nVaekuCad {Version}";
        if (p is null) return ver + "\nAsnjë projekt i ngarkuar – përdor VKIMPORT ose VKMIDAS.\n";
        var r = Session.Rules.For(p.Info);
        var frame = Math.Abs(p.Info.FrameRotation) > 1e-9 || p.Info.FrameOrigin.Len > 1
            ? $"\n  plani: rrotullimi {p.Info.FrameRotation:0.###}°, origjina ({p.Info.FrameOrigin.X / 1000:0.###}; {p.Info.FrameOrigin.Y / 1000:0.###}) m e modelit origjinal"
            : "";
        return (ver + $"\nProjekti: {p.Info.Object} [{p.Source}]  ·  kate {p.Levels.Count}, akse {p.Grids.Count}" + frame +
                        $"\n  kolona {p.Of(Cat.Column).Count()}, trarë {p.Of(Cat.Beam).Count()}, mure {p.Of(Cat.Wall).Count()}, soleta {p.Of(Cat.Slab).Count()}, themele {p.Of(Cat.Foundation).Count()}" +
                        $"\n  bashkësi shufrash {p.Elements.Sum(e => e.Rebar.Count)}; beton {r.Concrete}, çelik {r.Steel}, klasa {r.Class}; mbivendosja Ø20 = {r.Lap(20):0} mm" +
                        $"\n  formati i fletëve: {Session.SheetOpt.Format ?? "Auto"}{(Session.SheetOpt.PerMark.Count > 0 ? " (" + string.Join(", ", Session.SheetOpt.PerMark.Select(x => $"{x.Key}→{x.Value}")) + ")" : "")}\n");
    }

    // ================================================================= elementet

    /// <summary>VKKOLONA / VKMUR: dritarja e komponentëve (lista | fleta | paneli); DESIGN thërret VKKOLONACAD / VKMURCAD.</summary>
    [CommandMethod("VKKOLONA")] public void ColumnWindow() => Safe("VKKOLONA", () => OpenWindow(Components.Columns));
    [CommandMethod("VKMUR")] public void WallWindow() => Safe("VKMUR", () => OpenWindow(Components.Walls));

    void OpenWindow(string kind)
    {
        if (!EnsureProject()) return;
        // projekt vetëm me kafaz ose vetëm me mure bazamenti: hapet skeda që ka elemente
        if (kind == Components.Walls)
        {
            if (!Session.Project!.Of(Cat.Wall).Any()) { Ed.WriteMessage("\nMuret: asnjë mur në projekt.\n"); return; }
            kind = new[] { Components.Walls, Components.Cores, Components.BasementWalls }.FirstOrDefault(k => ComponentKinds.Get(k).Has(Session.Project!)) ?? kind;
        }
        var w = ComponentWindow.Show(kind);
        Ed.WriteMessage(w is null ? "\nDritarja nuk u hap: ngarko më parë projektin (VKIMPORT / VKMIDAS).\n"
            : $"\nDritarja e armimit – {Components.Title(kind)}: majtas lista, në mes fleta, djathtas paneli. " +
              $"Asgjë nuk vizatohet në AutoCAD pa DESIGN ({(kind == Components.Columns ? "VKKOLONACAD" : "VKMURCAD")}).\n");
    }

    /// <summary>Vizaton fletët K-K në AutoCAD me zgjedhjet e ruajtura (dritarja, VKFLETA, vk_manual.json).</summary>
    [CommandMethod("VKKOLONACAD")] public void ColumnSheets() => Safe("VKKOLONACAD", ColumnSheetsCore);
    void ColumnSheetsCore()
    {
        if (!EnsureProject()) return;
        var lk = new PromptKeywordOptions("\nKrijo layout për çdo fletë? [Po/Jo]", "Po Jo") { AllowNone = true };
        lk.Keywords.Default = "Jo";
        var lr = Ed.GetKeywords(lk);
        if (lr.Status is not (PromptStatus.OK or PromptStatus.None)) return;
        bool layouts = lr.Status == PromptStatus.OK && lr.StringResult == "Po";
        if (!AskOnly("kolonat", "K1,K3", out var only)) return;

        Session.Log.Clear();
        Pipeline.Detail(Session.Project!, Session.Rules, Session.Log, Session.Manual);
        var sheets = Pipeline.ColumnSheets(Session.Project!, Session.Rules, Session.Log, 1, Session.SheetOpt);
        if (!Known(sheets, only)) return;
        DrawSheets(sheets, "K-K-", 0, layouts, 0, only);
        Session.Checks = Pipeline.Check(Session.Project!, Session.Rules, Session.Log);
        var cols = Session.Checks.Where(c => c.Cat == Cat.Column).ToList();
        int drawn = only is null ? sheets.Count : sheets.Count(s => s.OwnedBy(only));
        Ed.WriteMessage($"\nU vizatuan {drawn} fletë K-K{(only is null ? "" : $" ({string.Join(", ", sheets.Where(s => s.OwnedBy(only)).Select(s => s.Key))}; të tjerat nuk u prekën)")}. Kolonat: {cols.Count(c => c.Status == Status.Ok)} kalojnë, {cols.Count(c => c.Status == Status.Fail)} nuk kalojnë.");
        Flush();
        if (cols.Any(c => c.Status != Status.Ok)) CheckPalette.Show(cols, "Kolonat");
        VkLog.Write("HAPI", null, "VKKOLONACAD mbaroi");
        try { Ed.Command("_.ZOOM", "_E"); } catch { }
    }

    [CommandMethod("VKTRA")] public void Beams() => Safe("VKTRA", BeamsCore);
    void BeamsCore()
    {
        if (!EnsureProject()) return;
        if (!Session.Project!.Of(Cat.Beam).Any()) { Ed.WriteMessage("\nTrarët: asnjë tra në projekt.\n"); return; }
        var lk = new PromptKeywordOptions("\nKrijo layout për çdo fletë? [Po/Jo]", "Po Jo") { AllowNone = true };
        lk.Keywords.Default = "Jo";
        var lr = Ed.GetKeywords(lk);
        if (lr.Status is not (PromptStatus.OK or PromptStatus.None)) return;
        bool layouts = lr.Status == PromptStatus.OK && lr.StringResult == "Po";

        Session.Log.Clear();
        Pipeline.Detail(Session.Project!, Session.Rules, Session.Log, Session.Manual);
        var sheets = Pipeline.BeamSheets(Session.Project!, Session.Rules, Session.Log, opt: Session.SheetOpt);
        // fletët e trarëve rreshtohen mbi ato të mureve
        DrawSheets(sheets, "K-B-", BeamRowY, layouts);
        Session.Checks = Pipeline.Check(Session.Project!, Session.Rules, Session.Log);
        var beams = Session.Checks.Where(c => c.Cat == Cat.Beam).ToList();
        Ed.WriteMessage($"\nU vizatuan {sheets.Count} fletë K-B (copat çdo dy akse, prerjet 1:20, tabelat). " +
                        $"Trarët (hapësira): {beams.Count(c => c.Status == Status.Ok)} kalojnë, {beams.Count(c => c.Status == Status.Fail)} nuk kalojnë.");
        Flush();
        if (beams.Any(c => c.Status != Status.Ok)) CheckPalette.Show(beams, "Trarët");
        VkLog.Write("HAPI", null, "VKTRA mbaroi");
        if (sheets.Count > 0) ZoomToSheet(sheets[0].Code);
    }

    /// <summary>Rreshti i fletëve të trarëve në model space: mbi muret.</summary>
    internal const double BeamRowY = 2800;
    [CommandMethod("VKMURCAD")] public void Walls() => Safe("VKMURCAD", WallsCore);
    void WallsCore()
    {
        if (!EnsureProject()) return;
        if (!Session.Project!.Of(Cat.Wall).Any()) { Ed.WriteMessage("\nMuret: asnjë mur në projekt.\n"); return; }
        var lk = new PromptKeywordOptions("\nKrijo layout për çdo fletë? [Po/Jo]", "Po Jo") { AllowNone = true };
        lk.Keywords.Default = "Jo";
        var lr = Ed.GetKeywords(lk);
        if (lr.Status is not (PromptStatus.OK or PromptStatus.None)) return;
        bool layouts = lr.Status == PromptStatus.OK && lr.StringResult == "Po";
        if (!AskOnly("muret", "MURI 1,KAFAZI 1", out var only)) return;

        Session.Log.Clear();
        Pipeline.Detail(Session.Project!, Session.Rules, Session.Log, Session.Manual);
        var sheets = Pipeline.WallSheets(Session.Project!, Session.Rules, Session.Log, 1, Session.SheetOpt);
        if (!Known(sheets, only)) return;
        // fletët e mureve rreshtohen mbi ato të kolonave
        DrawSheets(sheets, "K-M-", WallRowY, layouts, 0, only);
        if (only is not null) Ed.WriteMessage($"\nVetëm fletët e: {string.Join(", ", only)} (të tjerat nuk u prekën).");
        Session.Checks = Pipeline.Check(Session.Project!, Session.Rules, Session.Log);
        var walls = Session.Checks.Where(c => c.Cat == Cat.Wall).ToList();
        Ed.WriteMessage($"\nU vizatuan {sheets.Count} fletë K-M (kafazi: një prerje për fletë; çdo mur në fletën e vet; bazamenti: një fletë tip). " +
                        $"Muret: {walls.Count(c => c.Status == Status.Ok)} kalojnë, {walls.Count(c => c.Status == Status.Fail)} nuk kalojnë.");
        Flush();
        if (walls.Any(c => c.Status != Status.Ok)) CheckPalette.Show(walls, "Muret");
        VkLog.Write("HAPI", null, "VKMURCAD mbaroi");
        if (sheets.Count > 0) ZoomToSheet(sheets[0].Code);
    }

    /// <summary>
    /// "Cilat … [Enter = të gjitha]": markat e ndara me presje (dritarja e dërgon zgjedhjen e saj); bosh ose "*" = të gjitha.
    /// </summary>
    static bool AskOnly(string what, string example, out HashSet<string>? only)
    {
        only = null;
        var po = new PromptStringOptions($"\nCilat {what}? Markat me presje (p.sh. {example}) <të gjitha>: ") { AllowSpaces = true };
        var pr = Ed.GetString(po);
        if (pr.Status is not (PromptStatus.OK or PromptStatus.None)) return false;
        var s = (pr.StringResult ?? "").Trim();
        if (s.Length == 0 || s == "*" || s.Equals("të gjitha", StringComparison.OrdinalIgnoreCase)) return true;
        only = s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (only.Count == 0) only = null;
        return true;
    }

    /// <summary>Markat e zgjedhura duhet të kenë fletë; të panjohurat shënohen (dhe ndalet kur asnjë nuk njihet).</summary>
    static bool Known(List<Sheet> sheets, HashSet<string>? only)
    {
        if (only is null) return true;
        var keys = sheets.SelectMany(s => s.Owners.Append(s.Key)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var bad = only.Where(m => !keys.Contains(m)).ToList();
        if (bad.Count > 0) Ed.WriteMessage($"\nPa fletë: {string.Join(", ", bad)} (elementet: {string.Join(", ", sheets.SelectMany(s => s.Owners).Distinct())}).");
        if (bad.Count == only.Count) return false;
        return true;
    }

    /// <summary>Rreshti i fletëve të mureve në model space: mbi kolonat (A0 vertikal = 1189 mm).</summary>
    internal const double WallRowY = 1400;

    [CommandMethod("VKPLAN")] public void Plans() => Safe("VKPLAN", PlansCore);
    void PlansCore()
    {
        if (!EnsureProject()) return;
        if (Session.Project!.Levels.Count == 0) { Ed.WriteMessage("\nPlanet: projekti nuk ka nivele.\n"); return; }
        var lk = new PromptKeywordOptions("\nKrijo layout për çdo fletë? [Po/Jo]", "Po Jo") { AllowNone = true };
        lk.Keywords.Default = "Jo";
        var lr = Ed.GetKeywords(lk);
        if (lr.Status is not (PromptStatus.OK or PromptStatus.None)) return;
        bool layouts = lr.Status == PromptStatus.OK && lr.StringResult == "Po";

        Session.Log.Clear();
        var sheets = Pipeline.PlanSheets(Session.Project!, Session.Rules, Session.Log, opt: Session.SheetOpt);
        // fletët e planeve rreshtohen mbi trarët; i njëjti format dhe pozicion: zhvendose një fletë me gjerësinë + 50 mm
        // dhe bie saktë mbi tjetrën
        DrawSheets(sheets, "K-SP-", PlanRowY, layouts);
        Ed.WriteMessage($"\nU vizatuan {sheets.Count} fletë K-SP në {sheets.FirstOrDefault()?.Scales ?? "1:100"} " +
                        $"({string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(g => $"{g.Count()}×{g.Key}"))}).");
        Flush();
        VkLog.Write("HAPI", null, "VKPLAN mbaroi");
        if (sheets.Count > 0) ZoomToSheet(sheets[0].Code);
    }

    /// <summary>K-KP: plani i piketimit të themelit me tabelat e largësive nga akset (për topografin).</summary>
    [CommandMethod("VKPIKETIM")] public void SettingOut() => Safe("VKPIKETIM", () =>
    {
        if (!EnsureProject()) return;
        var lk = new PromptKeywordOptions("\nKrijo layout për çdo fletë? [Po/Jo]", "Po Jo") { AllowNone = true };
        lk.Keywords.Default = "Jo";
        var lr = Ed.GetKeywords(lk);
        if (lr.Status is not (PromptStatus.OK or PromptStatus.None)) return;
        Session.Log.Clear();
        Ed.WriteMessage("\n" + SettingOutCore(lr.Status == PromptStatus.OK && lr.StringResult == "Po") + "\n");
        Flush();
    });

    internal static string SettingOutCore(bool layouts)
    {
        if (Session.Project is not { } p) return "Hap më parë projektin (Revit ose MIDAS).";
        var sheets = Pipeline.SettingOutSheets(p, Session.Rules, Session.Log, opt: Session.SheetOpt);
        if (sheets.Count == 0) return "Projekti nuk ka kolona, mure ose pilota për t'u piketuar.";
        DrawSheets(sheets, "K-KP-", SheetRows.SettingOut, layouts);
        ZoomToSheet(sheets[0].Code);
        return $"U vizatuan {sheets.Count} fletë K-KP ({string.Join(", ", sheets.Select(s => $"{s.Code} {s.Format.Name}"))}).";
    }

    /// <summary>Rreshti i fletëve të planeve në model space: mbi trarët.</summary>
    internal const double PlanRowY = 4200;
    [CommandMethod("VKSOLETE")] public void Slabs() => Safe("VKSOLETE", SlabsCore);
    void SlabsCore()
    {
        if (!EnsureProject()) return;
        if (Session.Project!.Levels.Count == 0) { Ed.WriteMessage("\nSoletat: projekti nuk ka nivele.\n"); return; }
        var lk = new PromptKeywordOptions("\nKrijo layout për çdo fletë? [Po/Jo]", "Po Jo") { AllowNone = true };
        lk.Keywords.Default = "Jo";
        var lr = Ed.GetKeywords(lk);
        if (lr.Status is not (PromptStatus.OK or PromptStatus.None)) return;
        bool layouts = lr.Status == PromptStatus.OK && lr.StringResult == "Po";

        Session.Log.Clear();
        var sheets = Pipeline.SlabSheets(Session.Project!, Session.Rules, Session.Log, opt: Session.SheetOpt);
        DrawSlabSheets(sheets, layouts);
        Ed.WriteMessage($"\nU vizatuan {sheets.Count} fletë armimi soletash/radieri në {sheets.FirstOrDefault()?.Scales ?? "1:100"} " +
                        $"({sheets.Count(s => s.Code.StartsWith("K-S-"))} K-S, {sheets.Count(s => s.Code.StartsWith("K-TH-"))} K-TH; " +
                        $"{string.Join(", ", sheets.GroupBy(s => s.Format.Name).Select(g => $"{g.Count()}×{g.Key}"))}).");
        Flush();
        VkLog.Write("HAPI", null, "VKSOLETE mbaroi");
        if (sheets.Count > 0) ZoomToSheet(sheets[0].Code);
    }

    /// <summary>Fletët K-TH (radieri) dhe K-S (soletat) në një rresht mbi planet: e njëjta bazë K-SP, i njëjti format dhe pozicion.</summary>
    internal static void DrawSlabSheets(List<Sheet> sheets, bool layouts)
    {
        var th = sheets.Where(s => s.Code.StartsWith("K-TH-")).ToList();
        var sl = sheets.Where(s => s.Code.StartsWith("K-S-")).ToList();
        DrawSheets(th, "K-TH-", SlabRowY, layouts);
        DrawSheets(sl, "K-S-", SlabRowY, layouts, th.Sum(s => s.Format.W + 50));
    }

    /// <summary>Rreshti i fletëve të armimit të soletave në model space: mbi planet (A0 = 841 mm).</summary>
    internal const double SlabRowY = 5600;
    [CommandMethod("VKTHEMEL")] public void Foundations() => Safe("VKTHEMEL", FoundationsCore);
    void FoundationsCore() => CheckCategory(Cat.Foundation, "Themelet");

    [CommandMethod("VKSHKALLE")] public void Stairs() => Safe("VKSHKALLE", StairsCore);
    void StairsCore()
    {
        if (!EnsureProject()) return;
        if (!Session.Project!.Elements.Any(e => e.Cat == Cat.Stair))
        {
            Ed.WriteMessage("\nShkallët: projekti nuk ka krahë shkalle (eksporti nga Revit: Stairs/Runs/Landings, ose elemente me Steps).\n");
            return;
        }
        Session.Log.Clear();
        var sheets = Pipeline.StairSheets(Session.Project!, Session.Rules, Session.Log, opt: Session.SheetOpt);
        DrawSheets(sheets, "K-SH-", StairRowY, false);
        var cases = StairDesign.Run(Session.Project!, Session.Rules);
        Ed.WriteMessage($"\nShkallët: {cases.Sum(c => c.Flights.Count * c.Same)} krahë, {cases.Count} tipe, {cases.Sum(c => c.Weight):0} kg hekur; " +
                        $"u vizatuan {sheets.Count} fletë K-SH ({string.Join(", ", sheets.GroupBy(x => x.Format.Name).Select(g => $"{g.Count()}×{g.Key}"))}).");
        foreach (var c in cases.Where(c => c.Fail))
            Ed.WriteMessage($"\n  [NUK KALON] {c.Title}: {string.Join("; ", c.Flights.SelectMany(f => f.Checks).Where(l => !l.Ok).Select(l => l.Name + " " + l.Fix))}");
        foreach (var w in cases.SelectMany(c => c.Warnings).Distinct().Take(6)) Ed.WriteMessage("\n  Kujdes: " + w);
        Ed.WriteMessage("\n  Ndryshimet: VKEDITO dhe kliko krahun (kryesoret, sipër te gjunjët, shpërndarëset).\n");
        Flush();
        VkLog.Write("HAPI", null, "VKSHKALLE mbaroi");
        if (sheets.Count > 0) ZoomToSheet(sheets[0].Code);
    }

    /// <summary>Rreshti i fletëve të shkallëve në model space: mbi soletat.</summary>
    internal const double StairRowY = 7000;

    [CommandMethod("VKRAMPE")] public void Ramps() => Safe("VKRAMPE", RampsCore);
    void RampsCore()
    {
        if (!EnsureProject()) return;
        if (!Session.Project!.Elements.Any(RampDesign.IsRamp))
        {
            Ed.WriteMessage("\nRampat: projekti nuk ka rampa (soletë me tipin RAMP… ose me kuota të ndryshme në kontur).\n");
            return;
        }
        Session.Log.Clear();
        var sheets = Pipeline.RampSheets(Session.Project!, Session.Rules, Session.Log, opt: Session.SheetOpt);
        DrawSheets(sheets, "K-RA-", RampRowY, false);
        var cases = RampDesign.Run(Session.Project!, Session.Rules);
        Ed.WriteMessage($"\nRampat: {cases.Count} ({string.Join(", ", cases.Select(c => $"{c.Mark} i={c.I * 100:0.#}% {c.SchemeName}"))}), {cases.Sum(c => c.Weight):0} kg hekur; " +
                        $"u vizatuan {sheets.Count} fletë K-RA ({string.Join(", ", sheets.GroupBy(x => x.Format.Name).Select(g => $"{g.Count()}×{g.Key}"))}).");
        foreach (var c in cases.Where(c => c.Fail))
            Ed.WriteMessage($"\n  [NUK KALON] Rampa {c.Mark}: {string.Join("; ", c.Checks.Where(l => !l.Ok).Select(l => l.Name + " " + l.Fix))}");
        foreach (var w in cases.SelectMany(c => c.Warnings).Distinct().Take(6)) Ed.WriteMessage("\n  Kujdes: " + w);
        Ed.WriteMessage("\n  Ndryshimet: VKEDITO dhe kliko rampën (kryesoret, rrjeta e sipërme, shpërndarëset).\n");
        Flush();
        VkLog.Write("HAPI", null, "VKRAMPE mbaroi");
        if (sheets.Count > 0) ZoomToSheet(sheets[0].Code);
    }

    /// <summary>Rreshti i fletëve të rampave në model space: mbi shkallët.</summary>
    internal const double RampRowY = 8000;

    [CommandMethod("VKPISHINE")] public void Pools() => Safe("VKPISHINE", PoolsCore);
    void PoolsCore()
    {
        if (!EnsureProject()) return;
        if (!Session.Project!.Elements.Any(PoolDesign.IsPoolSlab))
        {
            Ed.WriteMessage("\nPishinat: projekti nuk ka pishina (soletë me tipin PISHIN/POOL/BASEN me 4 mure mbi të).\n");
            return;
        }
        Session.Log.Clear();
        var sheets = Pipeline.PoolSheets(Session.Project!, Session.Rules, Session.Log, opt: Session.SheetOpt);
        DrawSheets(sheets, "K-PI-", PoolRowY, false);
        var cases = PoolDesign.Run(Session.Project!, Session.Rules);
        Ed.WriteMessage($"\nPishinat: {cases.Count} ({string.Join(", ", cases.Select(c => $"{c.Mark} {c.Lx / 1000:0.00}×{c.Ly / 1000:0.00} m H={Num.Cm(c.H)}"))}), {cases.Sum(c => c.Weight):0} kg hekur; " +
                        $"u vizatuan {sheets.Count} fletë K-PI ({string.Join(", ", sheets.GroupBy(x => x.Format.Name).Select(g => $"{g.Count()}×{g.Key}"))}).");
        foreach (var c in cases.Where(c => c.Fail))
            Ed.WriteMessage($"\n  [NUK KALON] Pishina {c.Mark}: {string.Join("; ", c.Checks.Where(l => !l.Ok).Select(l => l.Name + " " + l.Fix))}");
        foreach (var w in cases.SelectMany(c => c.Warnings).Distinct().Take(6)) Ed.WriteMessage("\n  Kujdes: " + w);
        Ed.WriteMessage("\n  Ndryshimet: VKEDITO dhe kliko pishinën ose një mur të saj (vertikalet, horizontalet, rrjetat e fundit).\n");
        Flush();
        VkLog.Write("HAPI", null, "VKPISHINE mbaroi");
        if (sheets.Count > 0) ZoomToSheet(sheets[0].Code);
    }

    /// <summary>Rreshti i fletëve të pishinave në model space: mbi rampat.</summary>
    internal const double PoolRowY = 9000;

    [CommandMethod("VKTRAVETA")] public void Joists() => Safe("VKTRAVETA", JoistsCore);
    void JoistsCore()
    {
        if (!EnsureProject()) return;
        Session.Log.Clear();
        var sheets = Pipeline.JoistSheets(Session.Project!, Session.Rules, Session.Log, opt: Session.SheetOpt);
        if (sheets.Count == 0)
        {
            Ed.WriteMessage("\nTravetat: projekti nuk ka soleta me traveta (tipi TRAVET/ST 30/BLLOK/EPS) ose panele bosh të mbyllura nga trarë.\n");
            return;
        }
        DrawSheets(sheets, "K-ST-", JoistRowY, false);
        var floors = JoistDesign.Run(Session.Project!, Session.Rules);
        Ed.WriteMessage($"\nTravetat: {floors.Sum(f => f.Panels.Count)} panele në {floors.Count} plane, {floors.Sum(f => f.Types.Count)} tipe brinjësh, {floors.Sum(f => f.Weight):0} kg hekur; " +
                        $"u vizatuan {sheets.Count} fletë K-ST ({string.Join(", ", sheets.GroupBy(x => x.Format.Name).Select(g => $"{g.Count()}×{g.Key}"))}).");
        foreach (var f in floors)
            foreach (var t in f.Types.Where(t => t.Rep.Fail))
                Ed.WriteMessage($"\n  [NUK KALON] {f.Name} {t.Mark}: {string.Join("; ", t.Rep.Checks.Where(l => !l.Ok).Select(l => l.Name + " → " + l.Fix))}");
        foreach (var w in floors.SelectMany(f => f.Panels.SelectMany(x => x.Warnings)).Distinct().Take(6)) Ed.WriteMessage("\n  Kujdes: " + w);
        Ed.WriteMessage("\n  Ndryshimet: VKEDITO dhe kliko soletën me traveta në planin K-SP (shtesa poshtë, monkonat, stafat, rrjeta).\n");
        Flush();
        VkLog.Write("HAPI", null, "VKTRAVETA mbaroi");
        ZoomToSheet(sheets[0].Code);
    }

    /// <summary>Rreshti i fletëve të soletave me traveta në model space: mbi pishinat.</summary>
    internal const double JoistRowY = 10000;

    void CheckCategory(Cat cat, string name)
    {
        if (!EnsureProject()) return;
        Session.Log.Clear();
        Session.Checks = Pipeline.Check(Session.Project!, Session.Rules, Session.Log);
        var list = Session.Checks.Where(c => c.Cat == cat).ToList();
        if (list.Count == 0) { Ed.WriteMessage($"\n{name}: asnjë element i kësaj kategorie në projekt.\n"); return; }
        Ed.WriteMessage($"\n{name}: {list.Count(c => c.Status == Status.Ok)} kalojnë, {list.Count(c => c.Status == Status.Fail)} nuk kalojnë, " +
                        $"{list.Count(c => c.Status == Status.NoRebar)} pa armim (nga {list.Count}).");
        foreach (var c in list.Where(c => c.Status != Status.Ok).Take(15))
            Ed.WriteMessage($"\n  [{c.Verdict}] {c.Mark} {c.Where} {c.Level}: {c.Need}");
        Ed.WriteMessage(list.Count(c => c.Status != Status.Ok) > 15 ? "\n  … (shih paletën)\n" : "\n");
        CheckPalette.Show(list, name);
    }

    // ================================================================= kontrolli

    [CommandMethod("VKKONTROLLO")] public void CheckAll() => Safe("VKKONTROLLO", CheckAllCore);
    void CheckAllCore()
    {
        if (!EnsureProject()) return;
        Session.Log.Clear();
        Session.Checks = Pipeline.Check(Session.Project!, Session.Rules, Session.Log);
        Flush();
        if (Session.Folder is not null)
        {
            File.WriteAllText(Path.Combine(Session.Folder, "kontrolli.txt"), Checker.Report(Session.Checks));
            File.WriteAllText(Path.Combine(Session.Folder, "kontrolli.csv"), Checker.Csv(Session.Checks), new System.Text.UTF8Encoding(true));
            Ed.WriteMessage($"\nRaporti: {Path.Combine(Session.Folder, "kontrolli.txt")} (+ .csv për Excel)\n");
        }
        CheckPalette.Show(Session.Checks, "Të gjitha elementet");
    }

    [CommandMethod("VKHEKUR")] public void ManualRebar() => Safe("VKHEKUR", ManualRebarCore);
    void ManualRebarCore()
    {
        if (!EnsureProject()) return;
        var p = Session.Project!;
        var r = Session.Rules.For(p.Info);
        var groups = Columns.Group(Columns.Stacks(p, r));

        var t = Ed.GetString(new PromptStringOptions("\nKolona: marka (K1) ose aksi (B/3)") { AllowSpaces = false });
        if (t.Status != PromptStatus.OK || t.StringResult.Trim().Length == 0) return;
        string target = t.StringResult.Trim().ToUpperInvariant();
        var levels = groups.SelectMany(g => g.Rep.Storeys.Select(s => s.BaseName)).Distinct().ToList();
        var lv = Ed.GetString(new PromptStringOptions($"\nKati ({string.Join(", ", levels.Take(8))}{(levels.Count > 8 ? ", …" : "")}; Enter = të gjithë)") { AllowSpaces = true });
        if (lv.Status is not (PromptStatus.OK or PromptStatus.None)) return;
        string level = string.IsNullOrWhiteSpace(lv.StringResult) ? "*" : lv.StringResult.Trim();
        var lg = Ed.GetString(new PromptStringOptions("\nHekuri gjatësor (12Ø20, 12d20, 4x3d20; Enter = sipas rregullave)"));
        if (lg.Status is not (PromptStatus.OK or PromptStatus.None)) return;
        var sr = Ed.GetString(new PromptStringOptions("\nStafat (8/10/15 = Ø8, 10 cm në zonat kritike, 15 cm në mes; Enter = sipas rregullave)"));
        if (sr.Status is not (PromptStatus.OK or PromptStatus.None)) return;

        var (hit, error) = ApplyManual(target, level, lg.StringResult?.Trim() ?? "", sr.StringResult?.Trim() ?? "");
        if (error is not null) { Ed.WriteMessage("\n" + error + "\n"); return; }
        Flush();
        foreach (var c in hit)
        {
            Ed.WriteMessage($"\n  [{c.Verdict}] {c.Where} {c.Level}: {c.Provided} → {c.Need}");
            foreach (var l in c.Lines.Where(l => !l.Ok)) Ed.WriteMessage($"\n        ✗ {l.Full}");
        }
        Ed.WriteMessage(hit.Count == 0 ? $"\nAsnjë kolonë nuk u gjet për '{target}'. Përdor markën nga fleta (K1) ose aksin (B/3).\n"
                                       : "\nHekuri u ruajt në vk_manual.json. Rigjenero fletët me VKKOLONA.\n");
        if (hit.Count > 0) CheckPalette.Show(hit, $"Hekur me dorë – {target}");
    }

    // ================================================================= prodhimi

    /// <summary>Tabelat e hekurit dhe të betonit të gjithë strukturës në një skedar Excel.</summary>
    [CommandMethod("VKEXCEL")] public void Excel() => Safe("VKEXCEL", () =>
    {
        if (!EnsureProject()) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Eksporto tabelat në Excel", Filter = ExcelOut.Filter, AddExtension = true, FileName = ExcelOut.FileName(null),
            InitialDirectory = Session.Folder is { } f && Directory.Exists(f) ? f : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog() != true) return;
        Ed.WriteMessage("\n" + ExcelOut.Write(dlg.FileName, null) + "\n");
    });

    [CommandMethod("VKPRERJA")] public void Cutting() => Safe("VKPRERJA", CuttingCore);
    /// <summary>
    /// Hekuri me dorë për një kolonë (marka ose aksi; kati ose *): ruhet te vk_manual.json, projekti riarmohet
    /// dhe rikontrollohet. Kthen kontrollet e kolonave të prekura, ose gabimin kur teksti nuk kuptohet.
    /// </summary>
    internal static (List<ElementCheck> Hit, string? Error) ApplyManual(string target, string level, string lng, string stir)
    {
        var p = Session.Project!;
        var r = Session.Rules.For(p.Info);
        target = target.Trim().ToUpperInvariant();
        level = string.IsNullOrWhiteSpace(level) ? "*" : level.Trim();
        var groups = Columns.Group(Columns.Stacks(p, r));
        var spec = new ManualSpec { Target = target, Level = level, Long = lng.Trim(), Stirrups = stir.Trim() };
        var grp = groups.FirstOrDefault(g => g.Mark.Equals(target, StringComparison.OrdinalIgnoreCase));
        if (grp is not null) spec.Locations = grp.Members.Select(m => m.Where).ToList();
        if (spec.Long.Length > 0 && ManualSpec.ParseLong(spec.Long, 400, 400) is null) return (new(), $"'{spec.Long}' nuk kuptohet. Shembuj: 12Ø20, 12d20, 4x3d20.");
        if (spec.Stirrups.Length > 0 && ManualSpec.ParseStirrups(spec.Stirrups) is null) return (new(), $"'{spec.Stirrups}' nuk kuptohet. Shembuj: 8/10/15, Ø8/10.");

        Session.Manual.Columns.RemoveAll(c => c.Target.Equals(spec.Target, StringComparison.OrdinalIgnoreCase) && c.Level.Equals(spec.Level, StringComparison.OrdinalIgnoreCase));
        if (spec.Long.Length > 0 || spec.Stirrups.Length > 0) Session.Manual.Columns.Add(spec);
        if (Session.ManualPath is not null) Session.Manual.Save(Session.ManualPath);

        Session.Log.Clear();
        Pipeline.Detail(p, Session.Rules, Session.Log, Session.Manual);
        Session.Checks = Pipeline.Check(p, Session.Rules, Session.Log);
        var hit = Session.Checks.Where(c => c.Cat == Cat.Column && (c.Where.Equals(target, StringComparison.OrdinalIgnoreCase)
                     || spec.Locations.Contains(c.Where)) && (level == "*" || c.Level.Equals(level, StringComparison.OrdinalIgnoreCase))).ToList();
        return (hit, null);
    }

    void CuttingCore()
    {
        if (!EnsureProject()) return;
        Session.Log.Clear();
        var sheets = Pipeline.CuttingSheets(Session.Project!, Session.Rules, Session.Log, out var plans);
        if (sheets.Count == 0) { Ed.WriteMessage("\nNuk ka hekur për të prerë.\n"); return; }
        double y = -(Session.SheetAt.Values.Select(v => v.F.H).DefaultIfEmpty(594).Max() + 100);
        DrawSheets(sheets, "K-PR-", y, true);
        if (Session.Folder is not null)
            File.WriteAllText(Path.Combine(Session.Folder, "prerja.txt"), Vk.Core.Schedule.Cutting.Report(plans));
        foreach (var pl in plans)
            Ed.WriteMessage($"\n  Ø{pl.Dia:0}: {pl.Bars} shufra 12 m, firo {pl.ScrapPct(1000):0.0}% (mbetje të përdorshme {pl.ReusableM(1000):0} m)");
        Flush();
        ZoomToSheet(sheets[0].Code);
    }

    [CommandMethod("VKFLETA")] public void SheetFormat() => Safe("VKFLETA", SheetFormatCore);
    void SheetFormatCore()
    {
        // Urimi: formati dhe shkallët zgjidhen me dorë për një element (K1, MURI 1, KAFAZI 1) ose për një lloj flete (K-K, K-M)
        var m = Ed.GetString(new PromptStringOptions("\nElementi (K1, MURI 1, KAFAZI 1) ose lloji i fletës (K-K, K-M); Enter = të gjitha kolonat") { AllowSpaces = true });
        if (m.Status is not (PromptStatus.OK or PromptStatus.None)) return;
        string mark = (m.StringResult ?? "").Trim().ToUpperInvariant();
        var o = Session.SheetOpt;
        string? cur = mark.Length == 0 ? o.Format : o.PerMark.GetValueOrDefault(mark);
        var f = AskFormat(mark.Length == 0 ? "\nFormati për të gjitha kolonat" : $"\nFormati për {mark}", cur);
        if (f is null) return;
        int? curV = mark.Length == 0 ? o.ViewScale : o.ViewPerMark.TryGetValue(mark, out var cv) ? cv : null;
        int? curS = mark.Length == 0 ? o.SectionScale : o.SectionPerMark.TryGetValue(mark, out var cs) ? cs : null;
        int? view = AskScale("\nShkalla e pamjes", SheetOptions.ViewScales, curV);
        if (view is -1) return;
        int? sec = AskScale("\nShkalla e prerjeve", SheetOptions.SectionScales, curS);
        if (sec is -1) return;
        // detajet: nyjet e kolonës (K-K), arkitrat mbi dyer (K-M)
        int? curD = mark.Length == 0 ? o.DetailScale : o.DetailPerMark.TryGetValue(mark, out var cd) ? cd : null;
        int? det = AskScale("\nShkalla e detajeve (nyjet, arkitrat)", SheetOptions.DetailScales, curD);
        if (det is -1) return;
        var err = o.Set(mark, f, view, sec, det);
        if (err is not null) { Ed.WriteMessage($"\n{err}\n"); return; }
        SaveSheetOpt();
        Ed.WriteMessage($"\nU ruajt{(Session.SheetOptPath is null ? "" : " në vk_fletet.json")}:\n{SheetOptText()}\nRigjenero me VKKOLONA / VKMUR.\n");
    }

    /// <summary>Pyet për një shkallë (Auto = 0); kthen −1 kur anulohet.</summary>
    static int? AskScale(string msg, int[] allowed, int? current)
    {
        var names = new[] { "Auto" }.Concat(allowed.Select(x => x.ToString())).ToArray();
        var o = new PromptKeywordOptions($"{msg} [{string.Join("/", names)}]", string.Join(" ", names)) { AllowNone = true };
        o.Keywords.Default = current is int c && allowed.Contains(c) ? c.ToString() : "Auto";
        var r = Ed.GetKeywords(o);
        string k = r.Status == PromptStatus.None ? o.Keywords.Default : r.Status == PromptStatus.OK ? r.StringResult : "";
        if (k.Length == 0) return -1;
        return k == "Auto" ? 0 : int.Parse(k);
    }

    /// <summary>Zgjedhjet me dorë të fletëve, një rresht për çdo element.</summary>
    internal static string SheetOptText()
    {
        var o = Session.SheetOpt;
        var keys = o.PerMark.Keys.Concat(o.ViewPerMark.Keys).Concat(o.SectionPerMark.Keys).Concat(o.DetailPerMark.Keys)
                    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(k => k, NaturalComparer.Instance).ToList();
        var sb = new System.Text.StringBuilder();
        static string Sc(int? x) => x is int a ? $"1:{a}" : "Auto";
        string Line(string k, string? f, int? v, int? s, int? d) => $"  {k}: {f ?? "Auto"}, pamja {Sc(v)}, prerjet {Sc(s)}, detajet {Sc(d)}";
        static int? Get(Dictionary<string, int> m, string k) => m.TryGetValue(k, out var x) ? x : null;
        sb.AppendLine(Line("të gjitha kolonat", o.Format, o.ViewScale, o.SectionScale, o.DetailScale));
        foreach (var k in keys)
            sb.AppendLine(Line(k, o.PerMark.GetValueOrDefault(k), Get(o.ViewPerMark, k), Get(o.SectionPerMark, k), Get(o.DetailPerMark, k)));
        return sb.ToString().TrimEnd();
    }

    // ================================================================= ndihmëse

    static string? AskFormat(string msg, string? current)
    {
        var o = new PromptKeywordOptions($"{msg} [{string.Join("/", SheetOptions.Names)}]", string.Join(" ", SheetOptions.Names)) { AllowNone = true };
        o.Keywords.Default = SheetOptions.Names.FirstOrDefault(n => n.Equals(current ?? "Auto", StringComparison.OrdinalIgnoreCase)) ?? "Auto";
        var r = Ed.GetKeywords(o);
        if (r.Status == PromptStatus.None) return o.Keywords.Default;
        return r.Status == PromptStatus.OK ? r.StringResult : null;
    }

    internal static void SaveSheetOpt() => Session.SaveSheetOpt();

    /// <summary>Vizaton fletët njëra pas tjetrës (fshin më parë ato me të njëjtin prefiks) dhe krijon layout-et.</summary>
    /// <summary>
    /// Vizaton fletët në një rresht të model space. <paramref name="only"/> (çelësat e fletëve: K1, MURI 1 …) = vizato vetëm
    /// këto: fshihen dhe rivizatohen vetëm ato, në të njëjtin vend si te vizatimi i plotë; të tjerat nuk preken.
    /// </summary>
    internal static void DrawSheets(List<Sheet> sheets, string prefix, double y, bool layouts, double x0 = 0, ISet<string>? only = null)
    {
        var pack = SheetPack.Make(sheets, prefix, Session.Project!.Info, y, x0, only, (code, ex) => VkLog.Write("fleta " + code, ex));
        DrawPack(pack, layouts);
    }

    /// <summary>
    /// Vizaton një paketë fletësh të ndërtuara (nga komandat e pluginit ose nga Vaeku Studio): fshin më parë fletët me të njëjtin
    /// prefiks (paketa e pjesshme: vetëm të njëjtat kode) dhe i vendos aty ku thotë paketa; layout-et sipas dëshirës.
    /// </summary>
    internal static void DrawPack(SheetPack pack, bool layouts)
    {
        var db = Doc.Database;
        var placed = new List<PackSheet>();
        foreach (var e in pack.Errors) Session.Log.Add($"GABIM: {e} – u kalua (detajet te {VkLog.PathText}).");
        using (Doc.LockDocument())
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadStyles.Ensure(db, tr);
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                var codes = pack.Sheets.Select(s => s.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
                int erased = pack.Partial ? CadRenderer.EraseCodes(tr, ms, codes) : CadRenderer.Erase(tr, ms, pack.Prefix);
                if (erased > 0) Session.Log.Add($"U fshinë {erased} entitete të fletëve {(pack.Partial ? string.Join(", ", codes) : pack.Prefix + "…")} të mëparshme.");
                foreach (var k in Session.SheetAt.Keys.Where(k => pack.Partial ? codes.Contains(k) : k.StartsWith(pack.Prefix)).ToList())
                {
                    Session.SheetAt.Remove(k); Session.SheetTitle.Remove(k); Session.SheetScales.Remove(k);
                    foreach (var m in Session.SheetOfMark.Where(x => x.Value == k).Select(x => x.Key).ToList()) Session.SheetOfMark.Remove(m);
                }
                var rnd = new CadRenderer(db, tr, ms);
                foreach (var s in pack.Sheets)
                {
                    VkLog.Write("HAPI", null, $"vizatoj {s.Code} ({s.Format.Name})");
                    rnd.Draw(s.Drawing, s.Origin, s.Code);
                    placed.Add(s);
                    Session.SheetAt[s.Code] = (s.Origin, s.Format); Session.SheetTitle[s.Code] = s.Title; Session.SheetScales[s.Code] = s.Scales;
                    if (pack.Prefix == "K-K-") foreach (var m in s.Owners) Session.SheetOfMark[m] = s.Code;
                    foreach (var w in s.Warnings) Session.Log.Add($"{s.Code}: {w}");
                }
                if (rnd.Skipped.Count > 0)
                    Session.Log.Add($"{rnd.Skipped.Count} elemente vizatimi u anashkaluan si të pavlefshme (p.sh. {rnd.Skipped[0]}); " +
                                    $"detajet te {VkLog.PathText}.");
                VkLog.Write("HAPI", null, $"ruaj {placed.Count} fletë në model space");
                tr.Commit();
            }
            if (layouts)
                foreach (var s in placed)
                {
                    VkLog.Write("HAPI", null, $"layout {s.Code}");
                    try { CadLayouts.Create(db, s.Format, s.Code, s.Origin, Session.Log); }
                    catch (System.Exception ex) { Session.Log.Add($"{s.Code}: layout-i dështoi ({ex.Message})."); }
                }
        }
    }

    internal static void ZoomToSheet(string code)
    {
        if (!Session.SheetAt.TryGetValue(code, out var at)) return;
        var ed = Ed;
        using var view = ed.GetCurrentView();
        view.CenterPoint = new Point2d(at.O.X + at.F.W / 2, at.O.Y + at.F.H / 2);
        view.Height = at.F.H * 1.05;
        view.Width = at.F.W * 1.05;
        ed.SetCurrentView(view);
    }

    /// <summary>Klik i dyfishtë në paletë: zmadhon fletën K-K të kolonës (nëse është vizatuar).</summary>
    public static void ZoomToElement(ElementCheck c)
    {
        try
        {
            if (c.Cat == Cat.Column && Session.SheetOfMark.TryGetValue(c.Mark, out var code)) ZoomToSheet(code);
            else AcApp.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n{c.CatName} {c.Mark} {c.Where} {c.Level}: {c.Need}\n");
        }
        catch { }
    }
}
