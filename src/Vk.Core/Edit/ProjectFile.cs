using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vk.Core.Edit;

/// <summary>
/// Të dhënat e projektit për tabelën e fletës (vk_projekti.json, pranë vk_cad.json): objekti, investitori, faza … vendosen një
/// herë dhe vlejnë për të gjitha fletët, edhe kur modeli eksportohet sërish nga Revit-i. Fusha bosh (null) = si te modeli.
/// Betoni dhe çeliku nuk janë këtu: ata i japin rregullat (vk_rregullat.json).
/// </summary>
public sealed class ProjectFile
{
    public const string FileName = "vk_projekti.json";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Object { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Investor { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Location { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Phase { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Engineer { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Checker { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Date { get; set; }

    /// <summary>Fazat e zakonshme të projektit në Shqipëri (lista e dritares; mund të shkruhet edhe tjetër).</summary>
    public static readonly string[] Phases = { "PROJEKT ZBATIMI", "PROJEKT PËR LEJE NDËRTIMI", "PROJEKT IDE", "PROJEKT SI-NDËRTUAR" };

    /// <summary>Fushat me emrin në dritare, në rendin e shiritit të titullit.</summary>
    public static readonly (string Name, string Label, Func<ProjectFile, string?> Get, Action<ProjectFile, string?> Set, Func<ProjectInfo, string> Model)[] Fields =
    {
        ("object", "Objekti", f => f.Object, (f, v) => f.Object = v, i => i.Object.Length > 0 ? i.Object : i.Name),
        ("investor", "Investitori", f => f.Investor, (f, v) => f.Investor = v, i => i.Investor),
        ("location", "Vendndodhja", f => f.Location, (f, v) => f.Location = v, i => i.Location),
        ("phase", "Faza", f => f.Phase, (f, v) => f.Phase = v, i => i.Phase),
        ("engineer", "Projektuesi", f => f.Engineer, (f, v) => f.Engineer = v, i => i.Engineer),
        ("checker", "Kontrolloi", f => f.Checker, (f, v) => f.Checker = v, i => i.Checker),
        ("date", "Data", f => f.Date, (f, v) => f.Date = v, i => i.Date),
    };

    [JsonIgnore] public bool Empty => Fields.All(x => x.Get(this) is null);

    /// <summary>Shkruan fushat e dhëna te të dhënat e projektit; <paramref name="model"/> = siç erdhën nga Revit/MIDAS.</summary>
    public void Apply(ProjectInfo to, ProjectInfo model)
    {
        to.Object = Object ?? model.Object;
        to.Investor = Investor ?? model.Investor;
        to.Location = Location ?? model.Location;
        to.Phase = Phase ?? model.Phase;
        to.Engineer = Engineer ?? model.Engineer;
        to.Checker = Checker ?? model.Checker;
        to.Date = Date ?? model.Date;
    }

    /// <summary>Lexon skedarin; mungon = bosh. Skedari i prishur jep gabim (thirrësi vendos).</summary>
    public static ProjectFile Load(string? path) => path is null || !File.Exists(path) ? new()
        : JsonSerializer.Deserialize<ProjectFile>(File.ReadAllText(path), VkJson.Options) ?? new();

    public void Save(string path)
    {
        if (Empty) { if (File.Exists(path)) File.Delete(path); return; }
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, VkJson.Options));
        File.Move(tmp, path, true);
    }
}
