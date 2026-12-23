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
    public static VkProject? Project;
    public static string? RevitJson, MidasRaw, Folder;
    public static Urim Rules = Urim.Default;
    public static ManualFile Manual = new();
    public static SheetOptions SheetOpt = new();
    public static List<ElementCheck> Checks = new();
    /// <summary>Ku është vizatuar çdo fletë në model space (kodi → origjina, formati) dhe marka → kodi.</summary>
    public static readonly Dictionary<string, (P2 O, SheetFormat F)> SheetAt = new();
    public static readonly Dictionary<string, string> SheetOfMark = new(StringComparer.OrdinalIgnoreCase);
    public static readonly List<string> Log = new();
    /// <summary>Kyçi i projektit: dritarja e komponentëve punon në sfond mbi një kopje dhe e merr/ndryshon projektin vetëm nën këtë kyç.</summary>
    public static readonly object Gate = new();

    public static string? ManualPath => Folder is null ? null : Path.Combine(Folder, "vk_manual.json");
    /// <summary>Rregullat e projektit, pranë vk_cad.json; null te demoja.</summary>
    public static string? RulesPath => Folder is null ? null : Path.Combine(Folder, RuleStore.FileName);
    /// <summary>Rregullat e studios, për çdo projekt të këtij kompjuteri (%APPDATA%\VAEKU\vk_rregullat.json).</summary>
    public static string StudioRulesPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VAEKU", RuleStore.FileName);
    /// <summary>U hap një projekt ose ndryshuan rregullat, dhe projekti u armua (thirret në fillin që e bëri).</summary>
    public static event Action? RulesChanged;
    public static string? SheetOptPath => Folder is null ? null : Path.Combine(Folder, "vk_fletet.json");

    /// <summary>Ngarkon projektin nga Revit (vk_cad.json) dhe/ose MIDAS (dosja raw) dhe e përgatit.</summary>
    public static void Open(string? revitJson, string? midasRaw)
    {
        lock (Gate)
        {
            Project = Pipeline.Load(revitJson, midasRaw, Log);
            RevitJson = revitJson; MidasRaw = midasRaw;
            Folder = revitJson is not null ? Path.GetDirectoryName(revitJson) : midasRaw;
            Prepare();
        }
    }

    /// <summary>Projekti demo ("Demo", "demoMure", "demoTra", "demoPlane"): pa dosje, asgjë nuk ruhet.</summary>
    public static void OpenDemo(string kind = "Demo")
    {
        lock (Gate)
        {
            Project = kind switch { "demoTra" => Demo.Beams(), "demoMure" => Demo.Walls(), "demoPlane" => Demo.Plans(), _ => Demo.Build() };
            RevitJson = MidasRaw = null; Folder = null;
            Prepare();
        }
    }

    /// <summary>Pas ngarkimit: rregullat, hekuri me dorë, formatet; armimi dhe kontrolli.</summary>
    public static void Prepare()
    {
        lock (Gate)
        {
            Rules = RuleStore.Load(StudioRulesPath, RulesPath);
            Manual = ManualFile.Load(ManualPath);
            SheetOpt = LoadSheetOpt();
            if (Manual.Columns.Count > 0) Log.Add($"Hekur me dorë: {Manual.Columns.Count} specifikime nga vk_manual.json.");
            Pipeline.Detail(Project!, Rules, Log, Manual);
            Checks = Pipeline.Check(Project!, Rules, Log);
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
    public static List<SheetPack> PacksOf(SheetKind kind, ICollection<string>? only, List<string> log, Action<string, Exception>? failed = null)
    {
        lock (Gate)
        {
            if (Project is null) return new List<SheetPack>();
            return SheetKinds.Packs(kind, Project, Rules, SheetOpt, Manual, only, log, failed);
        }
    }
}
