using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Threading;
using Autodesk.AutoCAD.ApplicationServices;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Mcp;
using Vk.Core.Rules;
using Vk.Core.Sources;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace Vk.Cad;

/// <summary>
/// Ura MCP brenda AutoCAD-it: dëgjon në kanalin lokal (named pipe) dhe ekzekuton mjetet e katalogut
/// (Vk.Core.Mcp.McpCatalog) në thread-in kryesor të AutoCAD-it. Lidhet me Claude Desktop / Claude Code
/// nëpërmjet VkMcp.exe (në të njëjtën dosje me pluginin).
/// </summary>
public static class McpBridge
{
    /// <summary>Kush është i lidhur (drita te ribbon-i dhe te shiriti i poshtëm).</summary>
    public static readonly McpPresence Presence = new();
    static Dispatcher? _ui;
    static CancellationTokenSource? _cts;
    static string Version => typeof(McpBridge).Assembly.GetName().Version?.ToString(3) ?? "0";

    /// <summary>Thirret nga Initialize (thread-i kryesor).</summary>
    public static void Start()
    {
        _ui = Dispatcher.CurrentDispatcher;
        _cts = new CancellationTokenSource();
        McpPipe.Serve(McpCatalog.PipeName,
                      msg => Presence.TryHandle(msg, DateTime.UtcNow, out var r) ? r : McpProtocol.Handle(msg, Call, Version),
                      ex => VkLog.Write("MCP", ex), _cts.Token);
        VkLog.Write("MCP", null, $"ura gati në \\\\.\\pipe\\{McpCatalog.PipeName}");
    }

    public static void Stop() => _cts?.Cancel();

    static JsonObject Call(string name, JsonObject args)
    {
        VkLog.Write("MCP", null, "thirrje " + name);
        Presence.Called(name, DateTime.UtcNow);
        if (name == "read_log") return ProjectTools.ReadLog(args);
        if (_ui is null) return McpProtocol.Text("Ura nuk është nisur.", true);
        var r = _ui.Invoke(() => { lock (Session.Gate) return Execute(name, args); }, DispatcherPriority.Normal, CancellationToken.None, TimeSpan.FromMinutes(30));
        return r ?? McpProtocol.Text("AutoCAD-i nuk u përgjigj (i zënë?). Provo sërish.", true);
    }

    static JsonObject Execute(string name, JsonObject a)
    {
        try
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null) return McpProtocol.Text("Nuk ka vizatim të hapur në AutoCAD. Hap ose krijo një vizatim dhe provo sërish.", true);
            bool busyOk = name is "status" or "list_sheets" or "get_rules" or "check" or "run_command";
            if (!busyOk && !string.IsNullOrEmpty(doc.CommandInProgress))
                return McpProtocol.Text($"AutoCAD-i është në mes të komandës {doc.CommandInProgress}. Shtyp Esc në AutoCAD dhe provo sërish.", true);
            // mjetet që vetëm lexojnë nuk e bllokojnë vizatimin (punojnë edhe kur një komandë është në mes)
            using DocumentLock? lk = busyOk ? null : doc.LockDocument();
            Session.Log.Clear();
            doc.Editor.WriteMessage($"\n[Claude] {name}…");
            var res = name switch
            {
                "status" => StatusInfo(doc),
                "load_midas" => LoadMidas(a),
                "load_demo" => LoadDemo(a),
                "load_files" => LoadFiles(a),
                "check" => ProjectTools.Check(a),
                "self_test" => McpProtocol.Text(Vk.Core.Checks.SelfTest.Report(Session.Project ?? Demo.Build(), Session.Rules, Commands.Version).Text),
                "draw_columns" => DrawColumns(a),
                "draw_walls" => DrawWalls(a),
                "draw_beams" => DrawBeams(a),
                "draw_plans" => DrawPlans(a),
                "draw_setting_out" => McpProtocol.Text(Commands.SettingOutCore(McpProtocol.Bool(a, "layouts", false)) + "\n" + TakeLog()),
                "draw_slabs" => DrawSlabs(a),
                "draw_stairs" => DrawStairs(a),
                "draw_ramps" => DrawRamps(a),
                "draw_pools" => DrawPools(a),
                "draw_joists" => DrawJoists(a),
                "draw_cutting" => DrawCutting(),
                "draw_pack" => DrawPack(a),
                "list_sheets" => McpProtocol.Text(SheetList()),
                "sheet_image" => SheetImage(doc, a),
                "set_column_rebar" => ProjectTools.SetColumnRebar(a, "Thirr draw_columns për t'i rivizatuar fletët."),
                "edit_rebar" => ProjectTools.EditRebar(a, LiveEdit.CommitFromMcp),
                "set_sheet" => Refreshed(ProjectTools.SetSheet(a, "Rivizato fletët (draw_columns / draw_walls).")),
                "open_window" => OpenWindow(a),
                "move_block" => Refreshed(ProjectTools.MoveBlock(a)),
                "details" => Refreshed(ProjectTools.Details(a, "Vizatoji me VKDETAJE ose nga dritarja Detajet.")),
                "get_rules" => ProjectTools.GetRules(a),
                "set_rules" => ProjectTools.SetRules(a),
                "set_project" => ProjectTools.SetProject(a),
                "draw_index" => McpProtocol.Text(Commands.SheetIndexCore(McpProtocol.Bool(a, "layouts", false)) + TakeLog()),
                "run_command" => RunCommand(doc, a),
                _ => McpProtocol.Text("Mjet i panjohur: " + name, true),
            };
            doc.Editor.WriteMessage(" gati.\n");
            return res;
        }
        catch (System.Exception ex)
        {
            VkLog.Write("MCP " + name, ex);
            return McpProtocol.Text($"GABIM në {name}: {ex.GetBaseException().Message}\n(detajet te {VkLog.PathText})", true);
        }
    }

    static string TakeLog() => ProjectTools.TakeLog();
    static JsonObject NeedProject() => ProjectTools.NeedProject();
    static HashSet<string>? Marks(JsonObject a) => ProjectTools.Marks(a);
    /// <summary>Dritarja e hapur e armimit merr ndryshimin.</summary>
    static JsonObject Refreshed(JsonObject r) { ComponentWindow.RefreshAll(); DetailsWindow.RefreshAll(); return r; }

    static JsonObject StatusInfo(Document doc)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"VaekuCad {Version} · AutoCAD {AcApp.Version} · vizatimi: {Path.GetFileName(doc.Name)}");
        if (!string.IsNullOrEmpty(doc.CommandInProgress)) sb.AppendLine($"Komanda aktive: {doc.CommandInProgress}");
        sb.Append(Commands.InfoText().Trim('\n'));
        sb.AppendLine();
        if (Session.Folder is not null) sb.AppendLine($"Dosja e projektit: {Session.Folder}");
        if (Session.Checks.Count > 0)
            sb.AppendLine($"Kontrolli: {Session.Checks.Count(c => c.Status == Status.Ok)} kalojnë, " +
                          $"{Session.Checks.Count(c => c.Status == Status.Fail)} nuk kalojnë, {Session.Checks.Count(c => c.Status == Status.NoRebar)} pa armim.");
        sb.AppendLine(Session.SheetAt.Count > 0 ? $"Fletë të vizatuara: {string.Join(", ", Session.SheetAt.Keys.OrderBy(k => k, Vk.Core.Analysis.NaturalComparer.Instance))}" : "Asnjë fletë e vizatuar.");
        return McpProtocol.Text(sb.ToString());
    }

    static JsonObject AfterLoad(string what)
    {
        new Commands().Prepare();
        var c = Session.Checks;
        return McpProtocol.Text($"{what}\n{Commands.InfoText().Trim('\n')}\n" +
            $"Kontrolli: {c.Count(x => x.Status == Status.Ok)} kalojnë, {c.Count(x => x.Status == Status.Fail)} nuk kalojnë, " +
            $"{c.Count(x => x.Status == Status.NoRebar)} pa armim." + TakeLog());
    }

    static JsonObject LoadMidas(JsonObject a)
    {
        var set = VkSettings.Load();
        string raw = McpProtocol.Str(a, "raw_folder") ?? set.MidasRaw ?? VkSettings.DefaultRaw;
        string got = "";
        if (McpProtocol.Bool(a, "pull", true))
        {
            List<string> tables;
            try { tables = Task.Run(() => MidasLink.PullAsync(raw)).GetAwaiter().GetResult(); }
            catch (System.Exception ex)
            {
                return McpProtocol.Text("GABIM MIDAS: " + ex.GetBaseException().Message +
                    "\nKontrollo që MIDAS-i është i hapur dhe i lidhur (Apps → API Settings → Connect).", true);
            }
            if (!tables.Contains("NODE") || !tables.Contains("ELEM"))
                return McpProtocol.Text($"MIDAS nuk dha nyjet/elementet (u morën: {string.Join(", ", tables)}). A është modeli i hapur në MIDAS?", true);
            got = $"U morën nga MIDAS-i: {string.Join(", ", tables)} → {raw}";
        }
        else if (!Directory.Exists(raw)) return McpProtocol.Text($"Dosja {raw} nuk ekziston.", true);
        Session.Project = Pipeline.Load(null, raw, Session.Log);
        Session.RevitJson = null; Session.MidasRaw = raw; Session.Folder = raw;
        return AfterLoad(got.Length > 0 ? got : $"U ngarkua dosja {raw}");
    }

    static JsonObject LoadDemo(JsonObject a)
    {
        bool models = McpProtocol.Bool(a, "models", false), walls = McpProtocol.Bool(a, "walls", false), beams = McpProtocol.Bool(a, "beams", false),
             raft = McpProtocol.Bool(a, "raft", false), piles = McpProtocol.Bool(a, "piles", false), footings = McpProtocol.Bool(a, "footings", false),
             stairs = McpProtocol.Bool(a, "stairs", false), beamLevels = McpProtocol.Bool(a, "beam_levels", false),
             planted = McpProtocol.Bool(a, "planted", false), groundBeams = McpProtocol.Bool(a, "ground_beams", false);
        if (groundBeams)
        {
            Session.Project = Demo.GroundBeams();
            Session.RevitJson = Session.MidasRaw = null; Session.Folder = null;
            return AfterLoad("U ngarkua demo e trarëve të themelit (skarë T të përmbysura 50x100 me krahë 120–180 cm nën 12 kolona, 6 kate).");
        }
        if (planted)
        {
            Session.Project = Demo.PlantedOnBeams();
            Session.RevitJson = Session.MidasRaw = null; Session.Folder = null;
            return AfterLoad("U ngarkua demo e kolonave dhe mureve mbi tra (kolona 40x40 në mes të traut transferues 50x90, muri M1 t=25 mbi traun 40x80).");
        }
        if (beamLevels)
        {
            Session.Project = Demo.BeamLevels();
            Session.RevitJson = Session.MidasRaw = null; Session.Folder = null;
            return AfterLoad("U ngarkua demo e trarëve në kuota të ndryshme dhe në pjerrësi (hap te kolona, hap i vogël 1:6, çati me kulm, thyerje në hapësirë, hap pa kolonë, hap më i madh se h).");
        }
        if (stairs)
        {
            Session.Project = Demo.StairTypes();
            Session.RevitJson = Session.MidasRaw = null; Session.Folder = null;
            return AfterLoad("U ngarkua demo e llojeve të shkallëve (9 shkallë në 3 kate: U, një krah, në vijë, L, tre krahë, helikoidale, konsol, sharrë, tërthore).");
        }
        int floors = McpProtocol.Int(a, "floors", footings ? 4 : models ? 5 : walls ? 6 : beams ? 3 : raft ? 10 : 7);
        Session.Project = footings ? Demo.Footings(floors) : piles ? Demo.Piles(floors - 1) : raft ? Demo.Raft(floors) : beams ? Demo.Beams(floors) : walls ? Demo.Walls(floors) : models ? Demo.Models(floors) : Demo.Build(floors);
        Session.RevitJson = Session.MidasRaw = null; Session.Folder = null;
        return AfterLoad(footings ? $"U ngarkua demo e themeleve të veçuara ({floors} kate: themele të veçuara, të përbashkët, ekscentrikë me tra balancues, shirita nën mure, trarë lidhës)." : piles ? $"U ngarkua demo e pilotave ({floors} kate mbi 15 koka me 1–6 pilota Ø60/Ø80)." : raft ? $"U ngarkua demo e radierit ({floors} kate mbi radier 100 cm)." : beams ? $"U ngarkua demo e trarëve ({floors} kate)." : walls ? $"U ngarkua demo e mureve ({floors} kate mbi tokë, 2 bodrume)."
                       : models ? $"U ngarkuan modelet e kolonave ({floors} kate)." : $"U ngarkua ndërtesa demo ({floors} kate).");
    }

    static JsonObject LoadFiles(JsonObject a)
    {
        string? revit = McpProtocol.Str(a, "revit_json"), midas = McpProtocol.Str(a, "midas_raw");
        if (revit is null && midas is null) return McpProtocol.Text("Jep revit_json dhe/ose midas_raw.", true);
        if (revit is not null && !File.Exists(revit)) return McpProtocol.Text($"Skedari {revit} nuk ekziston.", true);
        if (midas is not null && !Directory.Exists(midas)) return McpProtocol.Text($"Dosja {midas} nuk ekziston.", true);
        Session.Project = Pipeline.Load(revit, midas, Session.Log);
        Session.RevitJson = revit; Session.MidasRaw = midas;
        Session.Folder = Path.GetDirectoryName(revit ?? midas);
        return AfterLoad("U ngarkua projekti nga " + string.Join(" + ", new[] { revit, midas }.Where(x => x is not null)));
    }

    static JsonObject DrawColumns(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        var fmt = McpProtocol.Str(a, "format") ?? Session.SheetOpt.Format ?? "Auto";
        var name = SheetOptions.Names.FirstOrDefault(n => n.Equals(fmt, StringComparison.OrdinalIgnoreCase));
        if (name is null) return McpProtocol.Text($"Format i panjohur: {fmt}. Të mundshmit: {string.Join(", ", SheetOptions.Names)}.", true);
        Session.SheetOpt.Format = name == "Auto" ? null : name;
        Commands.SaveSheetOpt();
        Pipeline.Detail(Session.Project, Session.Rules, Session.Log, Session.Manual);
        var typ = TypicalMarks(a, SheetKinds.Columns);
        var sheets = Pipeline.ColumnSheets(Session.Project, Session.Rules, Session.Log, 1, Session.SheetOpt, typ);
        var only = typ is null ? Marks(a) : null;
        Commands.DrawSheets(sheets, "K-K-", 0, McpProtocol.Bool(a, "layouts", false), 0, only);
        if (only is not null) sheets = sheets.Where(s => s.OwnedBy(only)).ToList();
        Session.Checks = Pipeline.Check(Session.Project, Session.Rules, Session.Log);
        var cols = Session.Checks.Where(c => c.Cat == Cat.Column).ToList();
        if (sheets.Count > 0) Commands.ZoomToSheet(sheets[0].Code);
        var sb = new StringBuilder($"U vizatuan {sheets.Count} fletë K-K. Kolonat: {cols.Count(c => c.Status == Status.Ok)} kalojnë, " +
                                   $"{cols.Count(c => c.Status == Status.Fail)} nuk kalojnë.\n");
        foreach (var s in sheets) sb.AppendLine($"  {s.Code}  {s.Format.Name}  {s.Title}");
        return McpProtocol.Text(sb + TakeLog());
    }

    /// <summary>Paketa e fletëve nga VAEKU struct: vetëm vizatohet, në vendin që thotë paketa.</summary>
    static JsonObject DrawPack(JsonObject a)
    {
        var path = McpProtocol.Str(a, "path");
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return McpProtocol.Text($"Paketa nuk u gjet: {path}", true);
        var pack = SheetPack.Load(path);
        if (McpProtocol.Bool(a, "delete", true)) try { File.Delete(path); } catch { }
        Commands.DrawPack(pack, McpProtocol.Bool(a, "layouts", false));
        if (pack.Sheets.Count > 0) Commands.ZoomToSheet(pack.Sheets[0].Code);
        var sb = new StringBuilder($"U vizatuan {pack.Sheets.Count} fletë {pack.Prefix}{(pack.Partial ? " (vetëm këto; të tjerat nuk u prekën)" : "")}.\n");
        foreach (var s in pack.Sheets) sb.AppendLine($"  {s.Code}  {s.Format.Name}  {s.Title}");
        foreach (var e in pack.Errors) sb.AppendLine("  GABIM: " + e);
        return McpProtocol.Text(sb + TakeLog());
    }

    /// <summary>marks = "typical": vetëm përfaqësuesit e çdo prerjeje (oponenca), të rigrupuar në fletë; projekti është armuar më parë.</summary>
    static HashSet<string>? TypicalMarks(JsonObject a, SheetKind kind) =>
        (McpProtocol.Str(a, "marks") ?? "").Trim().ToLowerInvariant() is "typical" or "tipikë" or "tipike" ? Typical.Marks(kind, Session.Project!, Session.Rules) : null;

    /// <summary>Hap dritaren e komponentëve në AutoCAD (Urimi e sheh dhe e kontrollon), me listën e elementeve.</summary>
    static JsonObject OpenWindow(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        string kind = StudioCatalog.Component(McpProtocol.Str(a, "kind")) is { } k0 && k0 != Components.Plan ? k0 : Components.Columns;
        if (kind == Components.Details) { DetailsWindow.Show(McpProtocol.Str(a, "mark")); return McpProtocol.Text("U hap dritarja Detajet: biblioteka dhe fletët K-D."); }
        if (ComponentWindow.Current is { Unsaved: true }) return McpProtocol.Text("Te dritarja e armimit ka ndryshime të paruajtura: përdoruesi duhet t'i ruajë ose t'i hedhë poshtë.", true);
        var w = ComponentWindow.Show(kind, McpProtocol.Str(a, "mark"));
        if (w is null) return McpProtocol.Text("Dritarja nuk u hap.", true);
        var items = Components.List(Session.Project, Session.Rules, kind, Session.Checks);
        var sb = new StringBuilder($"U hap dritarja e {Components.Title(kind).ToLowerInvariant()} në AutoCAD ({items.Count} elemente). " +
                                   "Asgjë nuk vizatohet pa DESIGN (ose draw_columns / draw_walls).\n");
        foreach (var it in items) sb.AppendLine($"  {it.Mark,-10} {it.Verdict,-10} {(it.Group.Length > 0 ? it.Group + " · " : "")}{it.Sub}");
        return McpProtocol.Text(sb.ToString());
    }

    static JsonObject DrawWalls(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        if (!Session.Project.Of(Cat.Wall).Any()) return McpProtocol.Text("Projekti nuk ka mure.");
        Pipeline.Detail(Session.Project, Session.Rules, Session.Log, Session.Manual);
        var sheets = Pipeline.WallSheets(Session.Project, Session.Rules, Session.Log, 1, Session.SheetOpt);
        var only = Marks(a);
        Commands.DrawSheets(sheets, "K-M-", Commands.WallRowY, McpProtocol.Bool(a, "layouts", false), 0, only);
        if (only is not null) sheets = sheets.Where(s => s.OwnedBy(only)).ToList();
        Session.Checks = Pipeline.Check(Session.Project, Session.Rules, Session.Log);
        var walls = Session.Checks.Where(c => c.Cat == Cat.Wall).ToList();
        if (sheets.Count > 0) Commands.ZoomToSheet(sheets[0].Code);
        var sb = new StringBuilder($"U vizatuan {sheets.Count} fletë K-M. Muret: {walls.Count(c => c.Status == Status.Ok)} kalojnë, " +
                                   $"{walls.Count(c => c.Status == Status.Fail)} nuk kalojnë.\n");
        foreach (var s in sheets) sb.AppendLine($"  {s.Code}  {s.Format.Name}  {s.Title}");
        return McpProtocol.Text(sb + TakeLog());
    }

    static JsonObject DrawBeams(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        if (!Session.Project.Of(Cat.Beam).Any()) return McpProtocol.Text("Projekti nuk ka trarë.");
        Pipeline.Detail(Session.Project, Session.Rules, Session.Log, Session.Manual);
        var typ = TypicalMarks(a, SheetKinds.Beams);
        var sheets = Pipeline.BeamSheets(Session.Project, Session.Rules, Session.Log, opt: Session.SheetOpt, only: typ);
        var only = typ is null ? Marks(a) : null;
        Commands.DrawSheets(sheets, "K-B-", Commands.BeamRowY, McpProtocol.Bool(a, "layouts", false), 0, only);
        if (only is not null) sheets = sheets.Where(s => s.OwnedBy(only)).ToList();
        Session.Checks = Pipeline.Check(Session.Project, Session.Rules, Session.Log);
        var beams = Session.Checks.Where(c => c.Cat == Cat.Beam).ToList();
        if (sheets.Count > 0) Commands.ZoomToSheet(sheets[0].Code);
        var sb = new StringBuilder($"U vizatuan {sheets.Count} fletë K-B. Trarët (hapësira): {beams.Count(c => c.Status == Status.Ok)} kalojnë, " +
                                   $"{beams.Count(c => c.Status == Status.Fail)} nuk kalojnë.\n");
        foreach (var s in sheets) sb.AppendLine($"  {s.Code}  {s.Format.Name}  {s.Title}");
        return McpProtocol.Text(sb + TakeLog());
    }

    static JsonObject DrawPlans(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        if (Session.Project.Levels.Count == 0) return McpProtocol.Text("Projekti nuk ka nivele.");
        var sheets = Pipeline.PlanSheets(Session.Project, Session.Rules, Session.Log, opt: Session.SheetOpt);
        Commands.DrawSheets(sheets, "K-SP-", Commands.PlanRowY, McpProtocol.Bool(a, "layouts", false));
        if (sheets.Count > 0) Commands.ZoomToSheet(sheets[0].Code);
        var sb = new StringBuilder($"U vizatuan {sheets.Count} fletë K-SP (të gjitha në të njëjtin format dhe pozicion: katet bien saktë njëri mbi tjetrin).\n");
        foreach (var s in sheets) sb.AppendLine($"  {s.Code}  {s.Format.Name}  {s.Scales}  {s.Title}");
        return McpProtocol.Text(sb + TakeLog());
    }

    static JsonObject DrawSlabs(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        if (Session.Project.Levels.Count == 0) return McpProtocol.Text("Projekti nuk ka nivele.");
        var sheets = Pipeline.SlabSheets(Session.Project, Session.Rules, Session.Log, opt: Session.SheetOpt);
        Commands.DrawSlabSheets(sheets, McpProtocol.Bool(a, "layouts", false));
        if (sheets.Count > 0) Commands.ZoomToSheet(sheets[0].Code);
        var sb = new StringBuilder($"U vizatuan {sheets.Count} fletë K-S/K-TH (baza K-SP, i njëjti format dhe pozicion; tabela e hekurit sipër legjendës).\n");
        foreach (var s in sheets) sb.AppendLine($"  {s.Code}  {s.Format.Name}  {s.Scales}  {s.Title}");
        return McpProtocol.Text(sb + TakeLog());
    }

    static JsonObject DrawStairs(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        var sheets = Pipeline.StairSheets(Session.Project, Session.Rules, Session.Log, opt: Session.SheetOpt);
        if (sheets.Count == 0) return McpProtocol.Text("Projekti nuk ka krahë shkalle.\n" + TakeLog());
        Commands.DrawSheets(sheets, "K-SH-", Commands.StairRowY, McpProtocol.Bool(a, "layouts", false));
        Commands.ZoomToSheet(sheets[0].Code);
        var sb = new StringBuilder($"U vizatuan {sheets.Count} fletë K-SH (një tip shkalle në fletë; katet e njëjta ×n).\n");
        foreach (var s in sheets) sb.AppendLine($"  {s.Code}  {s.Format.Name}  {s.Scales}  {s.Title}");
        foreach (var c in StairDesign.Run(Session.Project, Session.Rules))
            foreach (var fd in c.Flights)
                sb.AppendLine(Num.Inv, $"  {c.Mark} {c.Level} {fd.Cut}-{fd.Cut}: t={fd.F.T:0} {fd.F.N}×{fd.F.R:0}/{fd.F.G:0} MEd={fd.MSpan:0.0} → Ø{fd.DiaB:0}/{fd.SB:0} poshtë, " +
                              $"Ø{fd.DiaT:0}/{fd.ST:0} sipër, Ø{fd.DiaD:0}/{fd.SD:0}{(fd.Fail ? "  NUK KALON" : "")}");
        foreach (var c in StairCurve.Run(Session.Project, Session.Rules))
            sb.AppendLine(Num.Inv, $"  {c.Mark} {c.Level} {StairCurve.Kind(c)}: t={c.F.T:0} {c.F.N}×{c.F.R:0}/{c.F.G:0} MEd={c.Forces.MSpan:0.0}/{c.Forces.MSup:0.0} TEd={c.Forces.TEd:0.0} → Ø{c.DiaB:0}/{c.SB:0} poshtë, " +
                          $"Ø{c.DiaT:0}/{c.ST:0} sipër, StØ{c.DiaD:0}/{c.SD:0}{(c.Fail ? "  NUK KALON" : "")}");
        foreach (var c in StairOther.Run(Session.Project, Session.Rules)) sb.AppendLine(Num.Inv, $"  {c.Mark} {c.Level} {StairOther.Kind(c)}: {StairOther.Size(c)} → {StairOther.Provided(c)}{(c.Fail ? "  NUK KALON" : "")}");
        return McpProtocol.Text(sb + TakeLog());
    }

    static JsonObject DrawRamps(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        var sheets = Pipeline.RampSheets(Session.Project, Session.Rules, Session.Log, opt: Session.SheetOpt);
        if (sheets.Count == 0) return McpProtocol.Text("Projekti nuk ka rampa me pjerrësi.\n" + TakeLog());
        Commands.DrawSheets(sheets, "K-RA-", Commands.RampRowY, McpProtocol.Bool(a, "layouts", false));
        Commands.ZoomToSheet(sheets[0].Code);
        var sb = new StringBuilder($"U vizatuan {sheets.Count} fletë K-RA (një rampë në fletë).\n");
        foreach (var s in sheets) sb.AppendLine($"  {s.Code}  {s.Format.Name}  {s.Scales}  {s.Title}");
        foreach (var c in RampDesign.Run(Session.Project, Session.Rules))
            sb.AppendLine(Num.Inv, $"  {c.Mark} {c.Level}: h={c.H:0} B={c.B:0} i={c.I * 100:0.#}% {c.SchemeName}, l={c.L:0} MEd={c.MSpan:0.0} → Ø{c.DiaM:0}/{c.SM:0} kryesoret, " +
                          $"Ø{c.DiaT:0}/{c.ST:0} sipër, Ø{c.DiaD:0}/{c.SD:0} shpërndarëse, skajet {c.LoName} / {c.HiName}{(c.Fail ? "  NUK KALON" : "")}");
        return McpProtocol.Text(sb + TakeLog());
    }

    static JsonObject DrawJoists(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        var sheets = Pipeline.JoistSheets(Session.Project, Session.Rules, Session.Log, opt: Session.SheetOpt);
        if (sheets.Count == 0) return McpProtocol.Text("Projekti nuk ka soleta me traveta (TRAVET/ST/BLLOK/EPS) ose panele bosh të mbyllura nga trarë.\n" + TakeLog());
        Commands.DrawSheets(sheets, "K-ST-", Commands.JoistRowY, McpProtocol.Bool(a, "layouts", false));
        Commands.ZoomToSheet(sheets[0].Code);
        var sb = new StringBuilder($"U vizatuan {sheets.Count} fletë K-ST (një plan ose plan TIP në fletë).\n");
        foreach (var s in sheets) sb.AppendLine($"  {s.Code}  {s.Format.Name}  {s.Scales}  {s.Title}");
        foreach (var f in JoistDesign.Run(Session.Project, Session.Rules))
            foreach (var t in f.Types)
                foreach (var d in t.Rep.Dirs)
                    sb.AppendLine(Num.Inv, $"  {f.Name} {t.Mark} ({t.Panels.Count} pan.) ln={d.Ln:0} {d.EndName(0)}/{d.EndName(1)}: q={d.Q:0.00} kN/m, M+={d.MSpan:0.0}, M−={d.MSup.Max():0.0} kNm, " +
                                  $"V={d.V.Max():0.0}/VRd,c={d.VRdc.Min():0.0} kN → poshtë {d.BotText}, sipër {d.TopText(0)}/{d.TopText(1)}, lidhëse 1Ø{d.TieDia}, brez {d.Band[0]:0}/{d.Band[1]:0}, shpërnd. {d.DistRibs}{(t.Rep.Fail ? "  NUK KALON" : "")}");
        return McpProtocol.Text(sb + TakeLog());
    }

    static JsonObject DrawPools(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        var sheets = Pipeline.PoolSheets(Session.Project, Session.Rules, Session.Log, opt: Session.SheetOpt);
        if (sheets.Count == 0) return McpProtocol.Text("Projekti nuk ka pishina (soletë PISHIN/POOL me 4 mure).\n" + TakeLog());
        Commands.DrawSheets(sheets, "K-PI-", Commands.PoolRowY, McpProtocol.Bool(a, "layouts", false));
        Commands.ZoomToSheet(sheets[0].Code);
        var sb = new StringBuilder($"U vizatuan {sheets.Count} fletë K-PI (një pishinë në fletë).\n");
        foreach (var s in sheets) sb.AppendLine($"  {s.Code}  {s.Format.Name}  {s.Scales}  {s.Title}");
        foreach (var c in PoolDesign.Run(Session.Project, Session.Rules))
            sb.AppendLine(Num.Inv, $"  {c.Mark} {c.Level}: {c.Lx:0}×{c.Ly:0} H={c.H:0} hw={c.Tw:0} hb={c.Hb:0}; MA={c.MA:0.0} MB={c.MB:0.0} kNm/m, As,min={c.AsMinWall:0} mm²/m, " +
                          $"wk1={c.Wk1:0.000}, wk pengim={c.WkRestraint:0.000} → vertikale Ø{c.DiaVW:0}/{c.SVW:0} ujë, Ø{c.DiaVE:0}/{c.SVE:0} dhé, horizontale Ø{c.DiaH:0}/{c.SH:0}, " +
                          $"fundi Ø{c.DiaBB:0}/{c.SBB:0} + Ø{c.DiaBT:0}/{c.SBT:0}, {c.Weight:0} kg{(c.Fail ? "  NUK KALON" : "")}");
        return McpProtocol.Text(sb + TakeLog());
    }

    static JsonObject DrawCutting()
    {
        if (Session.Project is null) return NeedProject();
        var sheets = Pipeline.CuttingSheets(Session.Project, Session.Rules, Session.Log, out var plans);
        if (sheets.Count == 0) return McpProtocol.Text("Nuk ka hekur për të prerë (projekti nuk ka elemente të armuara).");
        double y = -(Session.SheetAt.Values.Select(v => v.F.H).DefaultIfEmpty(594).Max() + 100);
        Commands.DrawSheets(sheets, "K-PR-", y, false);
        if (Session.Folder is not null)
            File.WriteAllText(Path.Combine(Session.Folder, "prerja.txt"), Vk.Core.Schedule.Cutting.Report(plans));
        Commands.ZoomToSheet(sheets[0].Code);
        var sb = new StringBuilder($"U vizatuan {string.Join(", ", sheets.Select(s => s.Code))} (hekuri i të gjitha elementeve).\n");
        foreach (var pl in plans)
            sb.AppendLine(Num.Inv, $"  Ø{pl.Dia:0}: {pl.Bars} shufra 12 m, firo {pl.ScrapPct(1000):0.0}% (mbetje të përdorshme {pl.ReusableM(1000):0} m)");
        return McpProtocol.Text(sb + TakeLog());
    }

    static string SheetList() => Session.SheetAt.Count == 0
        ? "Asnjë fletë e vizatuar – thirr draw_columns."
        : string.Join("\n", CoverSheet.Sorted(Session.SheetAt, k => k.Key).Select(k =>
            $"{k.Key}  {k.Value.F.Name} {k.Value.F.W:0}×{k.Value.F.H:0} mm  te ({k.Value.O.X:0}, {k.Value.O.Y:0})" +
            $"  {Session.SheetTitle.GetValueOrDefault(k.Key, "").Replace('\n', ' ')}"));

    static JsonObject SheetImage(Document doc, JsonObject a)
    {
        var code = McpProtocol.Str(a, "code")?.ToUpperInvariant() ?? "";
        if (!Session.SheetAt.TryGetValue(code, out var at))
            return McpProtocol.Text($"Fleta {code} nuk është vizatuar. Fletët: {string.Join(", ", Session.SheetAt.Keys.OrderBy(k => k, Vk.Core.Analysis.NaturalComparer.Instance))}.", true);
        int w = Math.Clamp(McpProtocol.Int(a, "width", 1400), 400, 2400);
        int h = (int)Math.Round(w * at.F.H / at.F.W);
        Commands.ZoomToSheet(code);
        doc.Editor.Regen();
        AcApp.UpdateScreen();
        using var bmp = doc.CapturePreviewImage((uint)w, (uint)h);
        using var ms = new MemoryStream();
        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        return McpProtocol.Image(ms.ToArray(), $"{code} ({at.F.Name}), {w}×{h} px, siç e shfaq AutoCAD-i.");
    }

    static JsonObject RunCommand(Document doc, JsonObject a)
    {
        var cmd = McpProtocol.Str(a, "command");
        if (cmd is null) return McpProtocol.Text("Jep command.", true);
        doc.SendStringToExecute(cmd.TrimEnd() + " ", true, false, true);
        return McpProtocol.Text($"U dërgua në AutoCAD: {cmd}. Ekzekutohet pas kësaj thirrjeje; rezultati shihet në AutoCAD ose me status/read_log.");
    }
}
