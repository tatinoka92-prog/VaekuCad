using System.IO;
using System.Text.Json;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;

namespace Vk.Ui;

/// <summary>
/// Gjendja e sesionit: projekti i ngarkuar, burimet, hekuri me dorë dhe zgjedhjet e fletëve. E njëjta në pluginun e AutoCAD-it
/// dhe në Vaeku Studio.
/// </summary>
static class Session
{
    static VkProject? _project;
    /// <summary>Projekti i armuar. Kush e vendos nga jashtë (hapja, demo, MIDAS) jep modelin burim: <see cref="Prepare"/> e armon një kopje.</summary>
    public static VkProject? Project { get => _project; set => _project = Source = value; }
    /// <summary>Modeli siç erdhi nga Revit/MIDAS, para ndryshimeve të planit dhe para armimit.</summary>
    public static VkProject? Source { get; private set; }
    /// <summary>Ndryshimet e planit të strukturave (vk_plani.json), të zbatuara te <see cref="Project"/>.</summary>
    public static PlanFile Plan = new();
    /// <summary>Të dhënat e projektit për tabelën e fletës (vk_projekti.json), të zbatuara te <see cref="Project"/>.</summary>
    public static ProjectFile Info = new();
    public static string? RevitJson, MidasRaw, Folder;
    public static Urim Rules = Urim.Default;
    public static ManualFile Manual = new();
    public static SheetOptions SheetOpt = new();
    public static List<ElementCheck> Checks = new();
    /// <summary>Ku është vizatuar çdo fletë në model space (kodi → origjina, formati) dhe marka → kodi.</summary>
    public static readonly Dictionary<string, (P2 O, SheetFormat F)> SheetAt = new();
    public static readonly Dictionary<string, string> SheetOfMark = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Titulli i çdo flete të vizatuar, siç shkruhet te shiriti i titullit.</summary>
    public static readonly Dictionary<string, string> SheetTitle = new();
    public static readonly Dictionary<string, string> SheetScales = new();
    public static readonly List<string> Log = new();
    static List<string> _loaded = new();
    /// <summary>
    /// Vërejtjet për modelin (KUJDES…): ato të leximit dhe ato që dalin nga gjeometria e tanishme, prandaj një tra i shtuar te
    /// plani e heq vërejtjen e vet.
    /// </summary>
    public static IReadOnlyList<string> Warnings { get; private set; } = Array.Empty<string>();
    /// <summary>Kyçi i projektit: dritarja e komponentëve punon në sfond mbi një kopje dhe e merr/ndryshon projektin vetëm nën këtë kyç.</summary>
    public static readonly object Gate = new();

    public static string? ManualPath => Folder is null ? null : Path.Combine(Folder, "vk_manual.json");
    /// <summary>Rregullat e projektit, pranë vk_cad.json; null te demoja.</summary>
    public static string? RulesPath => Folder is null ? null : Path.Combine(Folder, RuleStore.FileName);
    /// <summary>Rregullat e studios, për çdo projekt të këtij kompjuteri (%APPDATA%\VAEKU\vk_rregullat.json).</summary>
    public static string StudioRulesPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VAEKU", RuleStore.FileName);
    /// <summary>U hap një projekt ose ndryshuan rregullat, dhe projekti u armua (thirret në fillin që e bëri).</summary>
    public static event Action? RulesChanged;
    public static string? PlanPath => Folder is null ? null : Path.Combine(Folder, PlanFile.FileName);
    public static string? InfoPath => Folder is null ? null : Path.Combine(Folder, ProjectFile.FileName);
    public static string? SheetOptPath => Folder is null ? null : Path.Combine(Folder, "vk_fletet.json");

    /// <summary>Ngarkon projektin nga Revit (vk_cad.json) dhe/ose MIDAS (dosja raw) dhe e përgatit.</summary>
    public static void Open(string? revitJson, string? midasRaw)
    {
        lock (Gate)
        {
            var log = new List<string>();
            Project = Pipeline.Load(revitJson, midasRaw, log);
            Log.AddRange(log);
            _loaded = log.Where(l => l.StartsWith(Pipeline.Warn)).Except(Pipeline.ModelWarnings(Source!, new Vk.Core.Rules.Urim())).ToList();
            RevitJson = revitJson; MidasRaw = midasRaw;
            Folder = revitJson is not null ? Path.GetDirectoryName(revitJson) : midasRaw;
            Prepare();
        }
    }

    /// <summary>Projektet demo (<see cref="Demos"/>): pa dosje, asgjë nuk ruhet.</summary>
    public static readonly (string Kind, string Text)[] Demos =
    {
        ("Demo", "Ndërtesë 7 kate: kolona, trarë, soleta"),
        ("demoPlane", "Plan i plotë: bodrum, rampë, pishinë, shkallë, traveta"),
        ("demoMure", "Kafaz ashensori dhe mure bazamenti"),
        ("demoTra", "Trarë: hapësira të ndryshme dhe konsol"),
        ("demoSoleta", "Soleta: pa trarë, me kapitele, transferuese"),
        ("demoRadier", "Pllakë themeli me gropë ashensori, 10 kate"),
        ("demoPilota", "Pilota dhe koka mbi pilota"),
        ("demoThemele", "Themele të veçuara, të përbashkëta, shirit"),
        ("demoTraThemeli", "Trarë themeli (T e përmbysur) nën kolona"),
        ("demoShkalle", "Shkallë: të gjitha llojet"),
    };

    public static void OpenDemo(string kind = "Demo")
    {
        lock (Gate)
        {
            Project = kind switch { "demoTra" => Demo.Beams(), "demoMure" => Demo.Walls(), "demoPlane" => Demo.Plans(), "demoSoleta" => Demo.SlabCases(), "demoRadier" => Demo.Raft(),
                                     "demoPilota" => Demo.Piles(), "demoThemele" => Demo.Footings(), "demoTraThemeli" => Demo.GroundBeams(), "demoShkalle" => Demo.StairTypes(), _ => Demo.Build() };
            RevitJson = MidasRaw = null; Folder = null; _loaded = new();
            Prepare();
        }
    }

    /// <summary>Pas ngarkimit: rregullat, hekuri me dorë, formatet; armimi dhe kontrolli.</summary>
    public static void Prepare()
    {
        lock (Gate)
        {
            int from = Log.Count;
            Rules = RuleStore.Load(StudioRulesPath, RulesPath);
            Manual = ManualFile.Load(ManualPath);
            SheetOpt = LoadSheetOpt();
            if (Manual.Columns.Count > 0) Log.Add($"Hekur me dorë: {Manual.Columns.Count} specifikime nga vk_manual.json.");
            Plan = LoadPlan();
            Info = LoadInfo();
            _project = PlanSession.Geometry(Source!, Plan, Log);   // gjithmonë kopje: burimi mbetet i paprekur
            Info.Apply(_project.Info, Source!.Info);
            Pipeline.Detail(_project, Rules, Log, Manual);
            Checks = Pipeline.Check(Project!, Rules, Log);
            _loaded = _loaded.Concat(Log.Skip(from).Where(l => l.StartsWith(Pipeline.Warn))).Distinct().ToList();     // edhe skedarët e prishur
            Warnings = _loaded.Concat(Pipeline.ModelWarnings(_project, Rules)).ToList();
        }
        RulesChanged?.Invoke();
    }

    /// <summary>
    /// Zbaton rregullat te projekti i hapur: i ruan pranë tij (demoja: vetëm në këtë sesion), e riarmon dhe e rikontrollon. Kur
    /// armimi dështon, rregullat dhe skedari mbeten si ishin.
    /// </summary>
    public static void ApplyRules(Urim rules)
    {
        lock (Gate)
        {
            if (Project is null) throw new InvalidOperationException("Asnjë projekt i hapur.");
            var before = Rules;
            try
            {
                Rules = rules;
                Pipeline.Detail(Project, Rules, Log, Manual);
                Checks = Pipeline.Check(Project, Rules, Log);
                if (RulesPath is { } file) RuleStore.Save(file, rules, RuleStore.Load(StudioRulesPath));
            }
            catch
            {
                Rules = before;
                Pipeline.Detail(Project, Rules, Log, Manual);
                Checks = Pipeline.Check(Project, Rules, Log);
                throw;
            }
        }
        RulesChanged?.Invoke();
    }

    /// <summary>Ndryshimet e planit nga skedari. Një skedar i prishur ruhet mënjanë (nuk mbishkruhet) dhe projekti hapet pa to.</summary>
    static PlanFile LoadPlan()
    {
        try { return PlanFile.Load(PlanPath); }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            string keep = PlanPath + ".prishur";
            try { File.Copy(PlanPath!, keep, true); } catch (IOException) { }
            Log.Add($"KUJDES: {PlanFile.FileName} nuk u lexua ({ex.Message}); kopja te {keep}. Projekti u hap pa ndryshimet e planit.");
            return new PlanFile();
        }
    }

    /// <summary>
    /// Ruan ndryshimet e planit dhe shënimet dhe i zbaton te projekti: riarmohet, rikontrollohet dhe dritaret e tjera e marrin modelin e
    /// ri. <paramref name="ready"/> = projekti i ndërtuar tashmë në sfond për të njëjtat ndryshime (përndryshe ndërtohet këtu).
    /// </summary>
    public static void ApplyPlan(PlanFile plan, PlanNotes notes, ManualFile manual, (VkProject P, List<ElementCheck> Checks)? ready = null)
    {
        lock (Gate)
        {
            if (Source is null) throw new InvalidOperationException("Asnjë projekt i hapur.");
            bool geo = JsonSerializer.Serialize(plan, VkJson.Options) != JsonSerializer.Serialize(Plan, VkJson.Options) || !ReferenceEquals(manual, Manual);
            if (geo)
            {
                var log = new List<string>();
                var built = ready;
                if (built is null) { var b = PlanSession.Build(Source, plan, Rules, manual); built = (b.P, b.Checks); log = b.Log; }
                // skedarët para gjendjes: kur ruajtja dështon, projekti mbetet siç ishte
                if (PlanPath is { } pp) plan.Save(pp);
                if (!ReferenceEquals(manual, Manual) && ManualPath is { } mp) manual.Save(mp);
                Info.Apply(built.Value.P.Info, Source.Info);
                Plan = plan.Clone(); Manual = manual; _project = built.Value.P; Checks = built.Value.Checks; Log.AddRange(log);
                Warnings = _loaded.Concat(Pipeline.ModelWarnings(_project, Rules)).ToList();
            }
            SheetOpt.Plan = notes.Empty ? null : notes.Clone();
            SaveSheetOpt();
        }
        RulesChanged?.Invoke();
    }

    /// <summary>Të dhënat e projektit nga skedari; një skedar i prishur ruhet mënjanë dhe projekti hapet me ato të modelit.</summary>
    static ProjectFile LoadInfo()
    {
        try { return ProjectFile.Load(InfoPath); }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            string keep = InfoPath + ".prishur";
            try { File.Copy(InfoPath!, keep, true); } catch (IOException) { }
            Log.Add($"KUJDES: {ProjectFile.FileName} nuk u lexua ({ex.Message}); kopja te {keep}.");
            return new ProjectFile();
        }
    }

    /// <summary>Ruan të dhënat e projektit dhe i shkruan te fletët (armimi nuk preket).</summary>
    public static void SaveInfo(ProjectFile info)
    {
        lock (Gate)
        {
            if (Project is null) throw new InvalidOperationException("Asnjë projekt i hapur.");
            if (InfoPath is { } path) info.Save(path);
            Info = info;
            Info.Apply(Project.Info, Source!.Info);
        }
        RulesChanged?.Invoke();
    }

    public static SheetOptions LoadSheetOpt()
    {
        var path = SheetOptPath;
        if (path is null || !File.Exists(path)) return new SheetOptions();
        try { return JsonSerializer.Deserialize<SheetOptions>(File.ReadAllText(path), VkJson.Options) ?? new SheetOptions(); }
        catch { return new SheetOptions(); }
    }

    public static void SaveSheetOpt()
    {
        if (SheetOptPath is { } path) File.WriteAllText(path, JsonSerializer.Serialize(SheetOpt, VkJson.Options));
    }

    /// <summary>Paketat e fletëve të llojit (vetëm <paramref name="only"/>, ose të gjitha), gati për AutoCAD, DWG, DXF ose PDF.</summary>
    public static List<SheetPack> PacksOf(SheetKind kind, ICollection<string>? only, List<string> log, Action<string, Exception>? failed = null, bool typical = false)
    {
        lock (Gate)
        {
            if (Project is null) return new List<SheetPack>();
            return SheetKinds.Packs(kind, Project, Rules, SheetOpt, Manual, only, log, failed, typical);
        }
    }
}
