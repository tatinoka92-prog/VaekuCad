using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Mcp;
using Vk.Export;

namespace Vk.Studio;

/// <summary>
/// Claude ose ChatGPT direkt me VAEKU struct: dëgjon në kanalin lokal (<see cref="StudioCatalog.PipeName"/>) dhe kryen mjetet e
/// katalogut mbi projektin e hapur. Leximet dhe provat bëhen në sfond nën kyçin e projektit; çdo ndryshim kalon nga dritarja
/// kryesore, me shiritin e punës, dhe refuzohet kur përdoruesi ka diçka të paruajtur ose programi është i zënë.
/// </summary>
static class ClaudeBridge
{
    public static readonly McpPresence Presence = new();
    static MainWindow _w = null!;

    public static void Start(MainWindow w, string pipe = StudioCatalog.PipeName)
    {
        _w = w;
        new Thread(() =>
        {
            // dy VAEKU struct të hapur: Claude flet vetëm me të parin; i dyti e merr kanalin kur i pari mbyllet
            while (CadClient.IsUp(pipe)) Thread.Sleep(3000);
            McpPipe.Serve(pipe, msg => Presence.TryHandle(msg, DateTime.UtcNow, out var r) ? r : McpProtocol.Handle(msg, Call, Program.Version, StudioCatalog.Server),
                          ex => VkLog.Write("MCP", ex), CancellationToken.None);
        }) { IsBackground = true, Name = "VAEKU MCP nisja" }.Start();
    }

    /// <summary>Drita: jeshile sa kohë që një klient e mban urën hapur.</summary>
    public static (bool On, string Text, string Tip) Light()
    {
        var c = Presence.Clients(DateTime.UtcNow);
        if (c.Count == 0) return (false, "Claude", "Claude ose ChatGPT nuk është i lidhur. Kliko: Lidhjet.");
        return (true, string.Join(", ", c), "I lidhur me VAEKU struct" + (Presence.LastCall is { } l ? $". Kërkesa e fundit: {l.Tool}, {l.At.ToLocalTime():HH:mm:ss}" : "") + ".");
    }

    // ================================================================= thirrjet

    static JsonObject Text(string s, bool error = false) => McpProtocol.Text(s, error);

    static JsonObject Call(string name, JsonObject a)
    {
        VkLog.Write("MCP", null, "thirrje " + name);
        Presence.Called(name, DateTime.UtcNow);
        try
        {
            return name switch
            {
                "status" => Status(),
                StudioCatalog.Start => Text("VAEKU struct është i hapur.\n" + State()),
                "read_log" => ProjectTools.ReadLog(a),
                "check" => Read(() => ProjectTools.Check(a)),
                "list_elements" => Read(() => Elements(a)),
                "list_sheets" => Read(() => SheetList(a)),
                "sheet_image" => Image(a),
                "get_rules" => Read(() => ProjectTools.GetRules(a)),
                "quantities" => Read(ProjectTools.Quantities),
                "window_image" => Ui(WindowImage),
                "open_window" => Ui(() => OpenWindow(a)),

                "load_midas" => Load(name, "merr modelin nga MIDAS-i…", a, () => LoadMidas(a)),
                "load_revit" => Load(name, "merr modelin nga Revit-i…", a, () => LoadRevit(a)),
                "load_files" => Load(name, "hap projektin…", a, () => LoadFiles(a)),
                "load_demo" => McpProtocol.Str(a, "kind") is null ? Demos() : Load(name, "hap projektin demo…", a, () => LoadDemo(a)),
                "save_project" => Change(name, "ruan projektin…", () => SaveProject(a)),

                // prova pa ruajtje lexon vetëm; ruajtja kalon nga dritarja
                "edit_rebar" => McpProtocol.Bool(a, "apply", false) || McpProtocol.Bool(a, "reset", false)
                    ? Edit(name, "ndryshon hekurin…", () => ProjectTools.EditRebar(a, ProjectTools.Commit)) : Read(() => ProjectTools.EditRebar(a, _ => { })),
                "set_column_rebar" => Edit(name, "ndryshon hekurin e kolonës…", () => ProjectTools.SetColumnRebar(a)),
                "edit_plan" => McpProtocol.Bool(a, "apply", false) || a["undo"] is not null
                    ? Edit(name, "ndryshon planin e strukturave…", () => EditPlan(a)) : Read(() => EditPlan(a)),
                "set_sheet" => Edit(name, "ndryshon fletën…", () => ProjectTools.SetSheet(a)),
                "details" => Vk.Core.Details.DetailScript.Edits(a) ? Edit(name, "vendos detajet…", () => ProjectTools.Details(a)) : Read(() => ProjectTools.Details(a)),
                "move_block" => McpProtocol.Str(a, "block") is null && !McpProtocol.Bool(a, "reset", false)
                    ? Read(() => ProjectTools.MoveBlock(a)) : Edit(name, "lëviz bllokun e fletës…", () => ProjectTools.MoveBlock(a)),
                "set_rules" => Edit(name, "zbaton rregullat…", () => ProjectTools.SetRules(a)),
                "set_project" => Edit(name, "ndryshon të dhënat e projektit…", () => ProjectTools.SetProject(a)),

                "export" => Export(name, a),
                "export_excel" => Excel(name, a),
                "export_report" => Report(name, a),
                "export_ifc" => Ifc(name, a),
                "draw_in_autocad" => ToCad(name, a),
                _ => Text("Mjet i panjohur: " + name, true),
            };
        }
        catch (Exception ex)
        {
            VkLog.Write("MCP " + name, ex);
            return Text($"GABIM në {name}: {ex.GetBaseException().Message}\n(detajet te {VkLog.PathText})", true);
        }
    }

    static JsonObject Read(Func<JsonObject> go)
    {
        lock (Session.Gate) return Session.Project is null ? ProjectTools.NeedProject() : go();
    }

    static Func<JsonObject> Gated(Func<JsonObject> go) => () => Read(go);

    /// <summary>Në fillin e dritareve; asnjëherë me kyçin e projektit në dorë.</summary>
    static T Ui<T>(Func<Task<T>> go) => _w.Dispatcher.InvokeAsync(go).Task.Unwrap().GetAwaiter().GetResult();

    static JsonObject Change(string what, string busy, Func<JsonObject> work, bool load = false) => Ui(() => _w.FromClaude(what, busy, work, load));

    /// <summary>Një ndryshim i ruajtur nga Claude vlen si "Ruaj" te dritarja: projekti që ka skedar .vaeku ruhet edhe te ai.</summary>
    static JsonObject Edit(string what, string busy, Func<JsonObject> work) => Change(what, busy, () =>
    {
        var r = Read(work);
        if (r["isError"]?.GetValue<bool>() != true && ProjectDoc.SaveQuiet() is { } why)
            (r["content"] as JsonArray)?.Add(new JsonObject { ["type"] = "text", ["text"] = $"KUJDES: ndryshimi u bë, por skedari nuk u ruajt: {why}" });
        return r;
    });

    /// <summary>Hapja e një projekti tjetër refuzohet kur ai i hapur ka ndryshime jashtë skedarit, veç kur përdoruesi e ka thënë.</summary>
    static JsonObject Load(string what, string busy, JsonObject a, Func<JsonObject> work) =>
        !McpProtocol.Bool(a, "discard", false) && !McpProtocol.Bool(a, "update", false) && ProjectDoc.Dirty
            ? Text($"Nuk u bë: projekti i hapur ({ProjectDoc.Title}) ka ndryshime që nuk janë ruajtur te skedari. Pyet përdoruesin: save_project i ruan, discard=true i hedh poshtë.", true)
            : Change(what, busy, work, load: true);

    /// <summary>Modeli i ri: te projekti i hapur (update) ose si projekt i ri.</summary>
    static void Take(JsonObject a, string? revit, string? midas)
    {
        if (McpProtocol.Bool(a, "update", false)) ProjectDoc.Update(revit, midas); else ProjectDoc.Link(revit, midas);
    }

    static JsonObject SaveProject(JsonObject a)
    {
        if (Session.Project is null) return ProjectTools.NeedProject();
        string? path = McpProtocol.Str(a, "path"), was = ProjectDoc.File;
        if (path is null && was is null) return Text("Projekti nuk ka ende skedar: jep path, p.sh. C:\\Projekte\\Godina.vaeku.", true);
        bool same = path is null || string.Equals(path, was, StringComparison.OrdinalIgnoreCase);
        if (same && ProjectDoc.ChangedOutside(was!) is { } t && !McpProtocol.Bool(a, "overwrite", false))
            return Text($"{was} u ndryshua nga dikush tjetër më {t:dd.MM HH:mm}, pasi u hap këtu. Pyet përdoruesin: path tjetër, ose overwrite=true.", true);
        if (!same) path = Target(a, "Projekti", ProjectArchive.Ext.TrimStart('.'));
        ProjectDoc.Save(path ?? was!);
        return Text($"U ruajt projekti: {ProjectDoc.File}");
    }

    // ================================================================= gjendja

    static string State()
    {
        var sb = new StringBuilder();
        lock (Session.Gate)
        {
            if (Session.Project is not { } p) sb.AppendLine("Projekti: asnjë i hapur (load_midas, load_revit, load_files ose load_demo).");
            else
            {
                sb.AppendLine($"Projekti: {(p.Info.Object.Length > 0 ? p.Info.Object.Replace('\n', ' ') : p.Info.Name)}");
                sb.AppendLine($"Skedari: {ProjectDoc.File ?? (ProjectDoc.Linked ? "i hapur drejt nga burimi (save_project e bën .vaeku)" : "ende asnjë (save_project)")}{(ProjectDoc.Dirty ? ", me ndryshime të paruajtura" : "")}");
                sb.AppendLine($"Burimi: {(Session.RevitJson is null && Session.MidasRaw is null ? "demo" : string.Join(" + ", Session.Working ? new[] { Session.RevitJson is null ? null : "Revit", Session.MidasRaw is null ? null : "MIDAS" }.Where(x => x is not null) : new[] { Session.RevitJson, Session.MidasRaw }.Where(x => x is not null)))}");
                sb.AppendLine($"Katet: {string.Join(", ", p.Levels.OrderBy(l => l.Elev).Select(l => $"{l.Name} {l.Elev / 1000:+0.00;-0.00;0.00}"))}");
                sb.AppendLine($"Elementet: {string.Join(", ", p.Elements.GroupBy(e => e.Cat).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"))}");
                sb.AppendLine($"Rregullat: {Vk.Core.Rules.ConcreteClass.All(p)}, {p.Info.Steel}, {Session.Rules.Class}; ndryshime në plan: {Session.Plan.Ops.Count}; kolona me hekur me dorë: {Session.Manual.Columns.Count}");
                sb.AppendLine(ProjectTools.Totals());
                foreach (var w in Session.Warnings.Take(10)) sb.AppendLine("  " + w);
            }
        }
        return sb.ToString().TrimEnd();
    }

    static JsonObject Status()
    {
        var win = Ui(() => Task.FromResult(_w.Dialog ? "një dialog pret përgjigjen e përdoruesit" : _w.Busy ? "duke punuar" : Shown() is { } s ? $"{s.Title}{(Unsaved() is { } u ? " · " + u : "")}" : "Ballina"));
        var midas = MidasLink.Find(out var where) is null ? "pa çelës (Lidhjet → MIDAS)" : "çelësi " + where;
        return Text($"{Program.Name} {Program.Version}\n{State()}\nDritarja: {win}\nMIDAS: {midas}\nAutoCAD: {(Output.CadUp ? "i hapur me pluginun" : "jo i lidhur")}");
    }

    static Window? Shown() => PlanWindow.Current is { IsActive: true } a ? a : ComponentWindow.Current is { IsVisible: true } c ? c : PlanWindow.Current is { IsVisible: true } p ? p : null;

    /// <summary>Ndryshimet që përdoruesi nuk i ka ruajtur ende: Claude nuk punon mbi to.</summary>
    public static string? Unsaved() =>
        PlanWindow.Current is { } p && p.Plan.Dirty ? "te \"Plani i strukturave\" ka ndryshime të paruajtura"
        : ComponentWindow.Current is { Unsaved: true } ? "te dritarja e armimit ka ndryshime të paruajtura" : null;

    // ================================================================= hapja

    static JsonObject Loaded(string what)
    {
        lock (Session.Gate) return Text(what + "\n" + State() + ProjectTools.TakeLog());
    }

    static JsonObject LoadMidas(JsonObject a)
    {
        var folder = McpProtocol.Str(a, "raw_folder");
        if (folder is not null)
        {
            if (!File.Exists(Path.Combine(folder, "NODE.json"))) return Text($"Te {folder} nuk ka NODE.json: duhet dosja raw e MIDAS-it.", true);
            Take(a, null, folder);
            return Loaded($"U ngarkua dosja {folder}");
        }
        var raw = VkSettings.Load().MidasRaw ?? VkSettings.DefaultRaw;
        var got = Links.PullMidas(raw).GetAwaiter().GetResult();
        var notes = got.Where(x => x.StartsWith(Pipeline.Warn)).ToList();
        if (McpProtocol.Bool(a, "update", false)) ProjectDoc.Update(null, raw, notes); else ProjectDoc.Midas(raw, notes);
        return Loaded($"U morën nga MIDAS-i: {string.Join(", ", got)}");
    }

    static JsonObject LoadRevit(JsonObject a)
    {
        var (ok, text, path) = Links.PullRevit().GetAwaiter().GetResult();
        if (!ok || path is null) return Text(text, true);
        string? raw = null;
        if (McpProtocol.Bool(a, "with_midas", false))
        {
            raw = Links.Raw;
            if (!File.Exists(Path.Combine(raw, "NODE.json"))) return Text($"Modeli i Revit-it u mor ({path}), por te {raw} nuk ka tabela të MIDAS-it. Thirr load_midas më parë ose load_files.", true);
        }
        Take(a, path, raw);
        return Loaded($"U mor nga Revit-i: {path}\n{text}");
    }

    static JsonObject LoadFiles(JsonObject a)
    {
        string? revit = McpProtocol.Str(a, "revit_json"), midas = McpProtocol.Str(a, "midas_raw");
        if (McpProtocol.Str(a, "project_file") is { } file)
        {
            if (!File.Exists(file)) return Text($"Skedari {file} nuk ekziston.", true);
            ProjectDoc.Open(file);
            return Loaded($"U hap {file}.");
        }
        if (revit is null && midas is null) return Text("Jep project_file (.vaeku), ose revit_json dhe/ose midas_raw.", true);
        if (revit is not null && !File.Exists(revit)) return Text($"Skedari {revit} nuk ekziston.", true);
        if (midas is not null && !Directory.Exists(midas)) return Text($"Dosja {midas} nuk ekziston.", true);
        Take(a, revit, midas);
        return Loaded("U hap projekti.");
    }

    static JsonObject Demos() => Text("Demot (kind):\n" + string.Join("\n", Session.Demos.Select(d => $"  {d.Kind}: {d.Text}")));

    static JsonObject LoadDemo(JsonObject a)
    {
        var k = McpProtocol.Str(a, "kind")!;
        if (Session.Demos.All(d => !d.Kind.Equals(k, StringComparison.OrdinalIgnoreCase))) return Text($"Demo '{k}' nuk ekziston.\n" + Demos()["content"]![0]!["text"], true);
        ProjectDoc.Demo(Session.Demos.First(d => d.Kind.Equals(k, StringComparison.OrdinalIgnoreCase)).Kind);
        return Loaded("U hap projekti demo.");
    }

    // ================================================================= elementet dhe fletët

    static JsonObject Elements(JsonObject a)
    {
        var p = Session.Project!;
        if (StudioCatalog.Component(McpProtocol.Str(a, "kind")) is not { } k) return Text("Lloji nuk njihet: columns, beams, walls, cores, basement, slabs, foundations, stairs, ramps, pools, details ose plan.", true);
        if (k == Components.Details) return ProjectTools.Details(new JsonObject());
        if (k == Components.Plan)
        {
            var (ok, text) = PlanScript.List(PlanNow(), McpProtocol.Str(a, "level"));
            return Text(text, !ok);
        }
        if (!ComponentKinds.Get(k).Has(p)) return Text($"Projekti nuk ka: {ComponentKinds.Get(k).Title}.");
        var all = Components.List(p, Session.Rules, k, Session.Checks);
        bool fail = McpProtocol.Bool(a, "only_failing", false);
        var sb = new StringBuilder($"{ComponentKinds.Get(k).Title}: {all.Count}. marka | referenca | seksioni | armimi | vendi | kontrolli\n");
        foreach (var i in all.Where(i => !fail || i.Status != Vk.Core.Checks.Status.Ok))
        {
            if (sb.Length > 60000) { sb.AppendLine("…"); break; }
            sb.AppendLine($"  {i.Mark}{(i.Copies > 1 ? " ×" + i.Copies : "")} | {(i.Ref.Length > 0 ? i.Ref : "—")} | {i.Section} | {i.Bars} | {string.Join(" ", new[] { string.Join(",", i.Axes.Take(8)), i.Levels }.Where(x => x.Length > 0))} | {i.Verdict}{(i.Reason.Length > 0 ? ": " + i.Reason : "")}{(i.Manual ? " | me dorë" : "")}");
        }
        return Text(sb.ToString().TrimEnd());
    }

    /// <summary>Fletët e një lloji; bosh = gjithë projekti. "cutting" = plani i prerjes.</summary>
    static IReadOnlyList<SheetKind>? Kinds(JsonObject a, out string? comp)
    {
        var s = McpProtocol.Str(a, "kind"); comp = null;
        if (s is null || s == "*" || s.Equals("all", StringComparison.OrdinalIgnoreCase)) return SheetKinds.All.Where(k => k.In(Session.Project!, Session.SheetOpt)).ToList();
        if (s.ToLowerInvariant() is "cutting" or "prerja" or "k-pr") return new[] { SheetKinds.Cutting };
        if (StudioCatalog.Component(s) is not { } c) return null;
        comp = c;
        return SheetKinds.Of(c);
    }

    /// <summary>Kafazi, muret dhe bazamenti ndajnë fletët K-M: pa marka merren vetëm ato të skedës.</summary>
    static HashSet<string>? Owners(string? comp, HashSet<string>? marks) => marks ?? (comp is null or Components.Plan or Components.Details || !ComponentKinds.Get(comp).Shared ? null
        : Components.List(Session.Project!, Session.Rules, comp, Session.Checks).Select(i => i.Owner).ToHashSet(StringComparer.OrdinalIgnoreCase));

    static List<PackSheet> Sheets(IReadOnlyList<SheetKind> kinds, ICollection<string>? only, List<string> notes)
    {
        var res = new List<PackSheet>();
        foreach (var k in kinds)
            foreach (var pack in Session.PacksOf(k, only, new List<string>(), (code, ex) => VkLog.Write("fleta " + code, ex)))
            { res.AddRange(pack.Sheets); notes.AddRange(pack.Errors); }
        return res;
    }

    static JsonObject SheetList(JsonObject a)
    {
        if (Kinds(a, out var comp) is not { } kinds) return Text("Lloji i fletëve nuk njihet.", true);
        var notes = new List<string>();
        var all = Sheets(kinds, Owners(comp, null), notes);
        var sb = new StringBuilder($"{all.Count} fletë. kodi | formati | shkallët | titulli\n");
        foreach (var s in all)
        {
            sb.AppendLine($"  {s.Code} | {s.Format.Name} | {s.Scales} | {s.Title.Replace('\n', ' ')}{(s.Owners.Count > 0 ? " | " + string.Join(", ", s.Owners.Take(12)) : "")}");
            foreach (var w in s.Warnings) sb.AppendLine("      ! " + w);
        }
        foreach (var n in notes) sb.AppendLine("  nuk doli: " + n);
        return Text(sb.ToString().TrimEnd());
    }

    static JsonObject Image(JsonObject a)
    {
        PackSheet? sheet; string? why = null;
        lock (Session.Gate)
        {
            if (Session.Project is null) return ProjectTools.NeedProject();
            sheet = FindSheet(a, out why);
        }
        if (sheet is null) return Text(why ?? "Fleta nuk u gjet.", true);
        var area = new Box(0, 0, sheet.Format.W, sheet.Format.H);
        if (McpProtocol.Str(a, "block") is { } b)
        {
            var boxes = sheet.Drawing.BlockBoxes();
            if (!boxes.TryGetValue(b, out var bb)) return Text($"Blloku '{b}' nuk ekziston te {sheet.Code}. Blloqet: {string.Join(", ", boxes.Keys)}.", true);
            area = bb.Inflate(4);
        }
        var png = SheetImage.Png(sheet.Drawing.Items, area, McpProtocol.Int(a, "width", 1600));
        return McpProtocol.Image(png, $"{sheet.Code} · {sheet.Title.Replace('\n', ' ')} · {sheet.Format.Name} · {sheet.Scales}{string.Concat(sheet.Warnings.Select(w => "\n! " + w))}");
    }

    static PackSheet? FindSheet(JsonObject a, out string? why)
    {
        why = null; var notes = new List<string>();
        if (McpProtocol.Str(a, "code") is { } code)
        {
            var kind = SheetKinds.All.FirstOrDefault(k => k.Prefixes.Any(p => code.StartsWith(p, StringComparison.OrdinalIgnoreCase)));
            if (kind is null) { why = $"Kodi '{code}' nuk njihet. Llojet: {string.Join(", ", SheetKinds.All.Select(k => k.Codes))}."; return null; }
            var all = Sheets(new[] { kind }, null, notes);
            var s = all.FirstOrDefault(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
            if (s is null) why = $"Fleta {code} nuk ekziston. {(all.Count > 0 ? "Janë: " + string.Join(", ", all.Select(x => x.Code)) : string.Join("; ", notes))}";
            return s;
        }
        if (Kinds(a, out var comp) is not { } kinds || McpProtocol.Str(a, "kind") is null) { why = "Jep code (K-K-01) ose kind dhe mark (columns, K1)."; return null; }
        var mark = McpProtocol.Str(a, "mark");
        if (mark is null || comp is null or Components.Plan or Components.Details)
        {
            var s = Sheets(kinds.Take(1).ToList(), Owners(comp, null), notes);
            var hit = mark is null ? s.FirstOrDefault() : s.FirstOrDefault(x => x.Key.Contains(mark, StringComparison.OrdinalIgnoreCase) || x.Title.Contains(mark, StringComparison.OrdinalIgnoreCase));
            if (hit is null) why = $"Nuk u gjet fletë për '{mark}'. {string.Join("; ", notes)}";
            return hit;
        }
        if (ProjectTools.Item(mark, comp) is not { } it) { why = $"'{mark}' nuk u gjet te {ComponentKinds.Get(comp).Title}."; return null; }
        var own = Sheets(kinds, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { it.Item.Owner }, notes);
        var res = own.FirstOrDefault(x => x.Key.Equals(it.Item.SheetKey, StringComparison.OrdinalIgnoreCase)) ?? own.FirstOrDefault();
        if (res is null) why = $"{mark}: pa fletë. {string.Join("; ", notes)}";
        return res;
    }

    // ================================================================= plani

    static PlanSession PlanNow() => new(Session.Source!, Session.Plan, Session.SheetOpt.Plan, Session.Rules, Session.Manual);

    static JsonObject EditPlan(JsonObject a)
    {
        var s = PlanNow(); bool apply = McpProtocol.Bool(a, "apply", false);
        string text;
        if (a["undo"] is not null)
        {
            int n = McpProtocol.Int(a, "undo", 0);
            if (n < 1 || n > s.File.Ops.Count) return Text($"Ndryshimi {n} nuk ekziston. {PlanScript.Changes(s.File)}", true);
            var what = s.File.Ops[n - 1].Text; int gone = s.Remove(n - 1);
            if (gone == 0) return Text($"Ndryshimi {n} nuk u hoq dot.", true);
            text = $"U hoq ndryshimi {n}: {what}{(gone > 1 ? $" (bashkë me {gone - 1} që vareshin prej tij)" : "")}.{(s.RemovedNote.Length > 0 ? "\n" + Pipeline.Warn + s.RemovedNote : "")}";
            apply = true;
        }
        else if (a["steps"] is JsonArray { Count: > 0 } steps)
        {
            var (ok, t) = PlanScript.Run(s, steps, McpProtocol.Str(a, "level"), McpProtocol.Bool(a, "all_storeys", true));
            if (!ok) return Text(t, true);
            text = t;
        }
        else return Text(PlanScript.Changes(s.File));
        var man = s.ManualFor(s.File);
        var b = PlanSession.Build(s.Source, s.File, s.Rules, man);
        text += "\n" + PlanScript.Compare(Session.Checks, b.Checks);
        if (apply) Session.ApplyPlan(s.File, s.Notes, man, (b.P, b.Checks));
        return Text(text + (apply ? $"\nU ruajt {Session.SavedTo(PlanFile.FileName)}; fletët dhe dritaret e marrin planin e ri."
                                  : "\nVetëm provë: thirr me apply=true për ta ruajtur."));
    }

    // ================================================================= dritaret

    static async Task<JsonObject> OpenWindow(JsonObject a)
    {
        if (Session.Project is not { } p) return ProjectTools.NeedProject();
        if (_w.Dialog || _w.Busy) return Text("Programi është i zënë ose pret një përgjigje te një dialog. Provo sërish pas pak.", true);
        if (StudioCatalog.Component(McpProtocol.Str(a, "kind")) is not { } k) return Text("Kjo dritare nuk ekziston.", true);
        if (!Shell.Has(k)) return Text("Projekti nuk ka elemente të këtij lloji.", true);
        var mark = McpProtocol.Str(a, "mark");
        if (ComponentWindow.Current is { Unsaved: true } && k != Components.Plan) return Text("Te dritarja e armimit ka ndryshime të paruajtura: përdoruesi duhet t'i ruajë ose t'i hedhë poshtë.", true);
        if (k == Components.Plan)
        {
            string? id = null;
            if (mark is not null)
            {
                id = p.Elements.FirstOrDefault(e => e.Id == mark)?.Id ?? ProjectTools.Item(mark)?.Item.ElementId;
                if (id is null) return Text($"'{mark}' nuk u gjet.", true);
            }
            PlanWindow.Show(id);
            await Until(() => PlanWindow.Current?.Idle == true);
            return Text("U hap \"Plani i strukturave\"" + (mark is null ? "." : $" me {mark} të zgjedhur."));
        }
        if (k == Components.Details)
        {
            DetailsWindow.Show(mark); await Until(() => DetailsWindow.Current?.Idle == true);
            return Text("U hap \"Detajet\": biblioteka e detajeve dhe fletët K-D.");
        }
        if (mark is not null && ProjectTools.Item(mark, k) is null) return Text($"'{mark}' nuk u gjet te {ComponentKinds.Get(k).Title}.", true);
        ComponentWindow.Show(k, mark);
        await Until(() => ComponentWindow.Current?.Idle == true);
        return Text($"U hap {ComponentKinds.Get(k).Title}{(mark is null ? "" : " te " + mark)}.");
    }

    static async Task Until(Func<bool> ok)
    {
        var end = DateTime.UtcNow.AddSeconds(90);
        await Task.Delay(200);
        while (!ok() && DateTime.UtcNow < end) await Task.Delay(100);
        await Task.Delay(200);
    }

    static Task<JsonObject> WindowImage()
    {
        var w = Shown() ?? _w;
        if (w.WindowState == WindowState.Minimized) return Task.FromResult(Text($"\"{w.Title}\" është e minimizuar.", true));
        return Task.FromResult(McpProtocol.Image(SheetImage.Png(w), w.Title));
    }

    // ================================================================= daljet

    /// <summary>Skedari i kërkuar; pa rrugë, një emër i lirë me datën te dosja e projektit. Asnjë skedar nuk mbishkruhet pa overwrite.</summary>
    static string Target(JsonObject a, string name, string ext)
    {
        if (McpProtocol.Str(a, "path") is { } given)
        {
            if (!Path.IsPathFullyQualified(given)) throw new InvalidOperationException($"Jep rrugën e plotë, jo '{given}'.");
            if (Path.GetExtension(given).Length == 0) given += "." + ext;
            if (!Path.GetExtension(given).Equals("." + ext, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException($"Skedari duhet të mbarojë me .{ext}.");
            if (!Directory.Exists(Path.GetDirectoryName(given))) throw new InvalidOperationException($"Dosja {Path.GetDirectoryName(given)} nuk ekziston.");
            if (File.Exists(given) && !McpProtocol.Bool(a, "overwrite", false)) throw new InvalidOperationException($"{given} ekziston. Pyet përdoruesin, pastaj thirr me overwrite=true ose me emër tjetër.");
            return given;
        }
        var dir = Session.OutFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VAEKU");
        Directory.CreateDirectory(dir);
        for (int i = 1; ; i++)
        {
            var f = Path.Combine(dir, $"VAEKU_{name}_{DateTime.Now:yyyyMMdd}{(i > 1 ? "_" + i : "")}.{ext}");
            if (!File.Exists(f)) return f;
        }
    }

    static JsonObject Written(string file, string text) => Text(text, !File.Exists(file) || text.StartsWith("Skedari nuk"));

    static JsonObject Export(string tool, JsonObject a)
    {
        var ext = (McpProtocol.Str(a, "format") ?? "").ToLowerInvariant();
        if (ext is not ("dwg" or "dxf" or "pdf")) return Text("format: dwg, dxf ose pdf.", true);
        if (Session.Project is null) return ProjectTools.NeedProject();
        if (Kinds(a, out var comp) is not { } kinds) return Text("Lloji i fletëve nuk njihet.", true);
        var marks = Owners(comp, ProjectTools.Marks(a));
        var file = Target(a, comp is null && kinds.Count > 1 ? "PROJEKTI" : string.Join("_", kinds.SelectMany(k => k.Prefixes).Select(p => p.TrimEnd('-'))), ext);
        return Change(tool, $"ruan {Path.GetFileName(file)}…", () => Written(file, Output.ToFile(file, kinds, marks).GetAwaiter().GetResult()));
    }

    /// <summary>Raporti teknik: të dhënat e projektuesit që jep thirrja ruhen me projektin, pastaj shkruhet skedari Word.</summary>
    static JsonObject Report(string tool, JsonObject a)
    {
        if (Session.Project is null) return ProjectTools.NeedProject(); var file = Target(a, "Raporti_teknik", "docx");
        return Change(tool, $"ruan {Path.GetFileName(file)}…", () => { foreach (var f in Vk.Core.Report.ReportInput.Fields) if (McpProtocol.Str(a, f.Key) is { } v) Session.Report[f.Key] = v; Session.SaveReport(); return Written(file, ReportOut.Write(file)); });
    }

    static JsonObject Excel(string tool, JsonObject a)
    {
        if (Session.Project is null) return ProjectTools.NeedProject();
        string? comp = null;
        if (McpProtocol.Str(a, "kind") is { } k && !k.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            comp = StudioCatalog.Component(k);
            if (comp is null or Components.Plan or Components.Details) return Text("Tabelat dalin për: columns, beams, walls, slabs, foundations, stairs, ramps, pools, ose bosh për gjithë strukturën.", true);
        }
        var file = Target(a, "Tabelat_" + (comp is null ? "PROJEKTI" : Components.Title(comp)), "xlsx");
        return Change(tool, $"ruan {Path.GetFileName(file)}…", () => Written(file, ExcelOut.Write(file, comp)));
    }

    static JsonObject Ifc(string tool, JsonObject a)
    {
        if (Session.Project is not { } p) return ProjectTools.NeedProject();
        var file = Target(a, "Modeli", "ifc");
        return Change(tool, $"ruan {Path.GetFileName(file)}…", Gated(() =>
        {
            var r = IfcExport.Write(file, p, Session.Rules, p.Info.Object is { Length: > 0 } o ? o : p.Info.Name);
            return Text($"U ruajt modeli IFC4: {r.Elements} elemente, {r.Storeys} kate, {r.Volume:0.0} m³ beton, {r.Path}.");
        }));
    }

    static JsonObject ToCad(string tool, JsonObject a)
    {
        if (Session.Project is null) return ProjectTools.NeedProject();
        if (Kinds(a, out var comp) is not { } kinds) return Text("Lloji i fletëve nuk njihet.", true);
        var marks = Owners(comp, ProjectTools.Marks(a));
        return Change(tool, "vizaton në AutoCAD…", () => { var t = Output.ToCad(kinds, marks, McpProtocol.Bool(a, "layouts", false)).GetAwaiter().GetResult(); return Text(t, !t.StartsWith("U vizatuan")); });
    }
}
