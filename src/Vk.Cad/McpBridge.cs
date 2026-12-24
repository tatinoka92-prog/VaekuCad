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
        if (name == "read_log") return ReadLog(args);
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
                "check" => Check(a),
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
                "set_column_rebar" => SetColumnRebar(a),
                "edit_rebar" => EditRebar(a),
                "set_sheet" => SetSheet(a),
                "open_window" => OpenWindow(a),
                "move_block" => MoveBlock(a),
                "get_rules" => McpProtocol.Text(JsonSerializer.Serialize(Session.Rules, VkJson.Options)),
                "set_rules" => SetRules(a),
                "set_project" => SetProject(a),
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

    static string TakeLog()
    {
        var t = string.Join("\n", Session.Log.Select(l => "  " + l));
        Session.Log.Clear();
        return t.Length == 0 ? "" : "\nMesazhet:\n" + t;
    }

    static JsonObject NeedProject() =>
        McpProtocol.Text("Asnjë projekt i ngarkuar – thirr load_midas, load_demo ose load_files.", true);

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
            var tried = new List<string>();
            string? env = VkSettings.FindKey(set.MidasEnv, tried);
            if (env is null)
                return McpProtocol.Text("Nuk e gjeta çelësin e MIDAS-it (rresht MAPI_KEY=…)" +
                    (tried.Count > 0 ? " te: " + string.Join("; ", tried) : " (asnjë midas_api_tools\\.env ose keys.txt)") +
                    ". Jep një herë VKMIDAS në AutoCAD që ta zgjedhësh; pastaj mbahet mend.", true);
            if (env.Length == 0) env = null;
            else if (!string.Equals(env, set.MidasEnv, StringComparison.OrdinalIgnoreCase)) { set.MidasEnv = env; set.Save(); }
            List<string> tables;
            try { tables = Task.Run(() => MidasSource.PullAsync(raw, env)).GetAwaiter().GetResult(); }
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

    static readonly Dictionary<string, Cat> Cats = new(StringComparer.OrdinalIgnoreCase)
    {
        ["column"] = Cat.Column, ["beam"] = Cat.Beam, ["wall"] = Cat.Wall, ["slab"] = Cat.Slab, ["foundation"] = Cat.Foundation,
        ["kolona"] = Cat.Column, ["trare"] = Cat.Beam, ["mure"] = Cat.Wall, ["soleta"] = Cat.Slab, ["themele"] = Cat.Foundation,
    };

    static JsonObject Check(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        Session.Checks = Pipeline.Check(Session.Project, Session.Rules, Session.Log);
        IEnumerable<ElementCheck> list = Session.Checks;
        var cat = McpProtocol.Str(a, "category");
        if (cat is not null && !cat.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            if (!Cats.TryGetValue(cat, out var c)) return McpProtocol.Text($"Kategori e panjohur: {cat}.", true);
            list = list.Where(x => x.Cat == c);
        }
        if (McpProtocol.Str(a, "where") is { } w)
            list = list.Where(x => x.Mark.Equals(w, StringComparison.OrdinalIgnoreCase) || x.Where.Equals(w, StringComparison.OrdinalIgnoreCase));
        var all = list.ToList();
        bool onlyFail = McpProtocol.Bool(a, "only_failing", true), details = McpProtocol.Bool(a, "details", false);
        var sb = new StringBuilder();
        sb.AppendLine($"{all.Count(x => x.Status == Status.Ok)} kalojnë, {all.Count(x => x.Status == Status.Fail)} nuk kalojnë, " +
                      $"{all.Count(x => x.Status == Status.NoRebar)} pa armim (nga {all.Count}).");
        int n = 0;
        foreach (var c in all.Where(x => !onlyFail || x.Status != Status.Ok))
        {
            if (++n > 200 || sb.Length > 60000) { sb.AppendLine("… (më shumë: përdor category/where)"); break; }
            sb.AppendLine($"[{c.Verdict}] {c.CatName} {c.Mark} {c.Where} {c.Level} {c.Section}: {c.Provided} → {c.Need}");
            foreach (var l in c.Lines.Where(l => details || !l.Ok))
                sb.AppendLine($"    {(l.Ok ? "✓" : "✗")} {l.Name}: {l.Value} (kufiri {l.Limit}, {l.Ref}){(l.Ok || l.Fix.Length == 0 ? "" : " → " + l.Fix)}");
        }
        if (Session.Folder is not null)
        {
            File.WriteAllText(Path.Combine(Session.Folder, "kontrolli.txt"), Checker.Report(Session.Checks));
            File.WriteAllText(Path.Combine(Session.Folder, "kontrolli.csv"), Checker.Csv(Session.Checks), new UTF8Encoding(true));
            sb.AppendLine($"Raporti: {Path.Combine(Session.Folder, "kontrolli.txt")}");
        }
        return McpProtocol.Text(sb.ToString() + TakeLog());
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

    /// <summary>Paketa e fletëve nga Vaeku Studio: vetëm vizatohet, në vendin që thotë paketa.</summary>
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

    /// <summary>"K1, K3" → {K1, K3}; bosh = null (të gjitha).</summary>
    static HashSet<string>? Marks(JsonObject a)
    {
        var s = (McpProtocol.Str(a, "marks") ?? "").Trim();
        if (s.Length == 0 || s == "*") return null;
        var h = s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return h.Count == 0 ? null : h;
    }

    static JsonObject SetSheet(JsonObject a)
    {
        string mark = McpProtocol.Str(a, "mark") ?? "";
        int? view = a["view_scale"] is null ? null : McpProtocol.Int(a, "view_scale", 0);
        int? sec = a["section_scale"] is null ? null : McpProtocol.Int(a, "section_scale", 0);
        int? det = a["detail_scale"] is null ? null : McpProtocol.Int(a, "detail_scale", 0);
        var err = Session.SheetOpt.Set(mark, McpProtocol.Str(a, "format"), view, sec, det);
        if (err is not null) return McpProtocol.Text(err, true);
        Commands.SaveSheetOpt();
        ComponentWindow.RefreshAll();
        return McpProtocol.Text("U ruajt. Zgjedhjet me dorë:\n" + Commands.SheetOptText() + "\nRivizato fletët (draw_columns / draw_walls).");
    }

    static string KindOf(string? k) => (k ?? "").Trim().ToLowerInvariant() switch
    {
        "walls" or "wall" or "muret" or "mur" or "k-m" => Components.Walls,
        "beams" or "beam" or "traret" or "trarët" or "tra" or "k-b" => Components.Beams,
        "core" or "cores" or "kafazi" => Components.Cores,
        "basement" or "bazamenti" => Components.BasementWalls,
        "slabs" or "slab" or "soletat" or "k-s" or "k-st" => Components.Slabs,
        "foundations" or "foundation" or "raft" or "themeli" or "k-th" => Components.Foundations,
        "stairs" or "stair" or "shkallet" or "shkallët" or "k-sh" => Components.Stairs,
        "ramp" or "ramps" or "rampa" or "k-ra" => Components.Ramps,
        "pool" or "pools" or "pishina" or "k-pi" => Components.Pools,
        _ => Components.Columns,
    };

    /// <summary>Hap dritaren e komponentëve në AutoCAD (Urimi e sheh dhe e kontrollon), me listën e elementeve.</summary>
    static JsonObject OpenWindow(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        string kind = KindOf(McpProtocol.Str(a, "kind"));
        var w = ComponentWindow.Show(kind, McpProtocol.Str(a, "mark"));
        if (w is null) return McpProtocol.Text("Dritarja nuk u hap.", true);
        var items = Components.List(Session.Project, Session.Rules, kind, Session.Checks);
        var sb = new StringBuilder($"U hap dritarja e {Components.Title(kind).ToLowerInvariant()} në AutoCAD ({items.Count} elemente). " +
                                   "Asgjë nuk vizatohet pa DESIGN (ose draw_columns / draw_walls).\n");
        foreach (var it in items) sb.AppendLine($"  {it.Mark,-10} {it.Verdict,-10} {(it.Group.Length > 0 ? it.Group + " · " : "")}{it.Sub}");
        return McpProtocol.Text(sb.ToString());
    }

    /// <summary>
    /// Zhvendos me dorë një bllok të fletës së një elementi (si tërheqja në dritare). Pa "block": kthen blloqet e fletës
    /// me pozicionet e tyre. reset=true i kthen të gjitha në vendet e pluginit.
    /// </summary>
    static JsonObject MoveBlock(JsonObject a)
    {
        var p = Session.Project;
        if (p is null) return NeedProject();
        string mark = (McpProtocol.Str(a, "mark") ?? "").Trim();
        if (mark.Length == 0) return McpProtocol.Text("Jep markën e elementit (K1, MURI 1, M1, BAZAMENTI).", true);
        ComponentItem? item = null; string kind = Components.Columns;
        foreach (var k in Components.Kinds)
        {
            item = Components.List(p, Session.Rules, k).FirstOrDefault(i => i.Mark.Equals(mark, StringComparison.OrdinalIgnoreCase) || i.SheetKey.Equals(mark, StringComparison.OrdinalIgnoreCase));
            if (item is not null) { kind = k; break; }
        }
        if (item is null) return McpProtocol.Text($"Elementi '{mark}' nuk u gjet te asnjë dritare (kolonat, trarët, muret, kafazi, bazamenti, soletat, themeli, shkallët, rampa, pishina).", true);
        var log = new List<string>();
        var sheets = Components.Sheets(p, Session.Rules, kind, item.ElementId, Session.SheetOpt, log);
        var sh = sheets.FirstOrDefault(s => s.Key.Equals(item.SheetKey, StringComparison.OrdinalIgnoreCase)) ?? sheets.FirstOrDefault();
        if (sh is null) return McpProtocol.Text($"{mark}: pa fletë. " + string.Join(" ", log), true);
        string Blocks(Sheet s) => string.Join("\n", s.Content.BlockBoxes().OrderByDescending(b => b.Value.MaxY).ThenBy(b => b.Value.MinX)
            .Select(b => $"  {b.Key,-16} x {b.Value.MinX:0.#}–{b.Value.MaxX:0.#}  y {b.Value.MinY:0.#}–{b.Value.MaxY:0.#} mm"));
        if (McpProtocol.Bool(a, "reset", false))
        {
            Session.SheetOpt.ClearMoves(sh.Key);
            Commands.SaveSheetOpt();
            ComponentWindow.RefreshAll();
            return McpProtocol.Text($"{sh.Key}: blloqet u kthyen në vendet e pluginit (edhe ato të fshira).");
        }
        string block = (McpProtocol.Str(a, "block") ?? "").Trim();
        var boxes = sh.Content.BlockBoxes();
        if (block.Length == 0 || !boxes.ContainsKey(block))
            return McpProtocol.Text($"Fleta {sh.Key} ({sh.Format.Name}, fusha {sh.Format.Area.MinX:0}–{sh.Format.Area.MaxX:0} × {sh.Format.Area.MinY:0}–{sh.Format.Area.MaxY:0} mm). " +
                                    (block.Length > 0 ? $"Blloku '{block}' nuk ekziston. " : "") + "Blloqet:\n" + Blocks(sh), block.Length > 0);
        if (McpProtocol.Bool(a, "delete", false))
        {
            Session.SheetOpt.HideBlock(sh.Key, block);
            Commands.SaveSheetOpt();
            var left = Components.Sheets(p, Session.Rules, kind, item.ElementId, Session.SheetOpt, log).FirstOrDefault(s => s.Key == sh.Key) ?? sh;
            ComponentWindow.RefreshAll();
            return McpProtocol.Text($"{sh.Key}: '{block}' u fshi nga fleta (ruhet në vk_fletet.json; reset=true e kthen).\nBlloqet tani:\n" + Blocks(left));
        }
        double dx = McpProtocol.Num(a, "dx", 0), dy = McpProtocol.Num(a, "dy", 0);
        Session.SheetOpt.MoveBlock(sh.Key, block, dx, dy);
        Commands.SaveSheetOpt();
        var after = Components.Sheets(p, Session.Rules, kind, item.ElementId, Session.SheetOpt, log).FirstOrDefault(s => s.Key == sh.Key) ?? sh;
        ComponentWindow.RefreshAll();
        return McpProtocol.Text($"{sh.Key}: '{block}' u zhvendos {dx:0.#} / {dy:0.#} mm (ruhet në vk_fletet.json; vlen edhe në DESIGN / draw_*).\n" +
                                (after.Warnings.Count > 0 ? "Paralajmërime:\n" + string.Join("\n", after.Warnings.Select(w => "  " + w)) + "\n" : "") +
                                "Blloqet tani:\n" + Blocks(after));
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
                sb.AppendLine($"  {c.Mark} {c.Level} {fd.Cut}-{fd.Cut}: t={fd.F.T:0} {fd.F.N}×{fd.F.R:0}/{fd.F.G:0} MEd={fd.MSpan:0.0} → Ø{fd.DiaB:0}/{fd.SB:0} poshtë, " +
                              $"Ø{fd.DiaT:0}/{fd.ST:0} sipër, Ø{fd.DiaD:0}/{fd.SD:0}{(fd.Fail ? "  NUK KALON" : "")}");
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
            sb.AppendLine($"  {c.Mark} {c.Level}: h={c.H:0} B={c.B:0} i={c.I * 100:0.#}% {c.SchemeName}, l={c.L:0} MEd={c.MSpan:0.0} → Ø{c.DiaM:0}/{c.SM:0} kryesoret, " +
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
                    sb.AppendLine($"  {f.Name} {t.Mark} ({t.Panels.Count} pan.) ln={d.Ln:0} {d.EndName(0)}/{d.EndName(1)}: q={d.Q:0.00} kN/m, M+={d.MSpan:0.0}, M−={d.MSup.Max():0.0} kNm, " +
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
            sb.AppendLine($"  {c.Mark} {c.Level}: {c.Lx:0}×{c.Ly:0} H={c.H:0} hw={c.Tw:0} hb={c.Hb:0}; MA={c.MA:0.0} MB={c.MB:0.0} kNm/m, As,min={c.AsMinWall:0} mm²/m, " +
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
            sb.AppendLine($"  Ø{pl.Dia:0}: {pl.Bars} shufra 12 m, firo {pl.ScrapPct(1000):0.0}% (mbetje të përdorshme {pl.ReusableM(1000):0} m)");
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

    static JsonObject SetColumnRebar(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        var target = McpProtocol.Str(a, "target");
        if (target is null) return McpProtocol.Text("Jep target: marka (K1) ose aksi (B/3).", true);
        var (hit, error) = Commands.ApplyManual(target, McpProtocol.Str(a, "level") ?? "*",
                                                McpProtocol.Str(a, "longitudinal") ?? "", McpProtocol.Str(a, "stirrups") ?? "");
        if (error is not null) return McpProtocol.Text(error, true);
        if (hit.Count == 0) return McpProtocol.Text($"Asnjë kolonë nuk u gjet për '{target}'. Përdor markën nga fleta (K1) ose aksin (B/3).", true);
        var sb = new StringBuilder();
        foreach (var c in hit)
        {
            sb.AppendLine($"[{c.Verdict}] {c.Where} {c.Level}: {c.Provided} → {c.Need}");
            foreach (var l in c.Lines.Where(l => !l.Ok)) sb.AppendLine($"    ✗ {l.Name}: {l.Value} (kufiri {l.Limit}, {l.Ref})");
        }
        sb.AppendLine("U ruajt në vk_manual.json. Thirr draw_columns për t'i rivizatuar fletët.");
        return McpProtocol.Text(sb + TakeLog());
    }

    static JsonObject EditRebar(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        var rf = McpProtocol.Str(a, "element");
        if (rf is null) return McpProtocol.Text("Jep element: kolonë:id, tra:id, mur:id, soletë:id ose themel:id.", true);
        Session.Project.Manual = Session.Manual;
        var s = Vk.Core.Edit.RebarEditor.Open(Session.Project, Session.Rules, rf);
        if (s is null) return McpProtocol.Text($"'{rf}' nuk u gjet ose nuk redaktohet (llojet: kolonë, tra, mur, soletë, themel).", true);
        if (a["reset"]?.GetValue<bool>() == true) s.Reset();
        if (a["values"] is JsonObject vals)
        {
            var d = s.Values.ToDictionary(x => x.Key, x => x.Value);
            foreach (var kv in vals) d[kv.Key] = kv.Value?.ToString() ?? "";
            s.Update(d);
        }
        bool apply = a["apply"]?.GetValue<bool>() == true || a["reset"]?.GetValue<bool>() == true;
        if (apply) { LiveEdit.CommitFromMcp(s); s = Vk.Core.Edit.RebarEditor.Open(Session.Project, Session.Rules, rf) ?? s; }
        var v = s.View;
        var sb = new StringBuilder();
        sb.AppendLine($"{v.Title} · {v.Where} · {v.Section} → {v.Verdict} ({v.Checks.Count(c => c.Ok)}/{v.Checks.Count})");
        foreach (var f in v.Fields)
            sb.AppendLine($"  {f.Key} = {(f.Value.Length > 0 ? f.Value : "—")}{(f.Manual ? "  (me dorë; pluginu: " + f.Auto + ")" : "")}" +
                          (f.Options.Count > 0 && f.Kind == Vk.Core.Edit.FieldKind.Choice ? "  [" + string.Join(" | ", f.Options) + "]" : ""));
        foreach (var c in v.Checks.Where(c => !c.Ok)) sb.AppendLine($"  ✗ {c.Name}: {c.Value} ({c.Limit}, {c.Ref}) → {c.Fix}");
        foreach (var n in v.Notes) sb.AppendLine("  ! " + n);
        foreach (var dbar in v.Drawn) sb.AppendLine("  ✎ " + dbar);
        sb.AppendLine(apply ? "U ruajt dhe u rivizatua." : "Vetëm provë: thirr me apply=true për ta ruajtur.");
        return McpProtocol.Text(sb + TakeLog());
    }

    static JsonObject SetProject(JsonObject a)
    {
        if (Session.Project is not { } p) return McpProtocol.Text("Asnjë projekt i hapur.", true);
        var f = JsonSerializer.Deserialize<ProjectFile>(JsonSerializer.Serialize(Session.Info, VkJson.Options), VkJson.Options) ?? new();
        int n = 0;
        foreach (var (name, _, _, set, _) in ProjectFile.Fields)
            if (a[name] is JsonValue v) { var s = v.ToString().Trim(); set(f, s.Length == 0 ? null : s); n++; }
        if (n > 0) Session.SaveInfo(f);
        return McpProtocol.Text(string.Join("\n", ProjectFile.Fields.Select(x => $"{x.Label}: {x.Model(p.Info)}")) + $"\nBetoni: {p.Info.Concrete}; çeliku: {p.Info.Steel}");
    }

    static JsonObject SetRules(JsonObject a)
    {
        if (a["rules"] is not JsonObject patch) return McpProtocol.Text("Jep rules si objekt JSON.", true);
        string? file = Session.RulesPath;
        var cur = file is not null ? Vk.Core.Rules.RuleStore.Read(file) : JsonNode.Parse(JsonSerializer.Serialize(Session.Rules, VkJson.Options)) as JsonObject ?? new JsonObject();
        foreach (var kv in patch)
        {
            // "LapFactor" dhe "lapFactor" janë e njëjta fushë
            if (cur.Select(x => x.Key).FirstOrDefault(k => k.Equals(kv.Key, StringComparison.OrdinalIgnoreCase)) is { } old) cur.Remove(old);
            cur[kv.Key] = kv.Value?.DeepClone();
        }
        var rules = JsonSerializer.Deserialize<Urim>(cur.ToJsonString(), VkJson.Options)
                    ?? throw new InvalidOperationException("rregullat nuk lexohen");
        if (file is not null)
        {
            File.WriteAllText(file, cur.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            if (Session.Project is not null) return AfterLoad($"Rregullat u ruajtën te {file}.");
            Session.Rules = rules;
            return McpProtocol.Text($"Rregullat u ruajtën te {file}.");
        }
        if (Session.Project is null) { Session.Rules = rules; return McpProtocol.Text("Rregullat u ndryshuan (vetëm në këtë sesion)."); }
        Session.ApplyRules(rules);
        return McpProtocol.Text("Rregullat u ndryshuan për këtë sesion (projekt demo, pa dosje) dhe projekti u rikontrollua.\n" +
                                Commands.InfoText().Trim('\n') + TakeLog());
    }

    static JsonObject RunCommand(Document doc, JsonObject a)
    {
        var cmd = McpProtocol.Str(a, "command");
        if (cmd is null) return McpProtocol.Text("Jep command.", true);
        doc.SendStringToExecute(cmd.TrimEnd() + " ", true, false, true);
        return McpProtocol.Text($"U dërgua në AutoCAD: {cmd}. Ekzekutohet pas kësaj thirrjeje; rezultati shihet në AutoCAD ose me status/read_log.");
    }

    static JsonObject ReadLog(JsonObject a)
    {
        int n = Math.Clamp(McpProtocol.Int(a, "lines", 80), 1, 2000);
        if (!File.Exists(VkLog.Path)) return McpProtocol.Text("Log-u është bosh.");
        string[] lines;
        using (var fs = new FileStream(VkLog.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var sr = new StreamReader(fs)) lines = sr.ReadToEnd().Split('\n');
        return McpProtocol.Text(string.Join("\n", lines.TakeLast(n)));
    }
}
