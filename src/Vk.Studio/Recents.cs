using System.IO;
using System.Text.Json;

namespace Vk.Studio;

/// <summary>Një projekt i hapur më parë: rrugët e burimeve, emri dhe koha.</summary>
public sealed record RecentProject(string? Revit, string? Midas, string Name, DateTime At)
{
    public bool Exists => (Revit is null || File.Exists(Revit)) && (Midas is null || Directory.Exists(Midas));
    public string Where => Revit ?? Midas ?? "";
}

/// <summary>Projektet e fundit (deri në 8), te %APPDATA%\VAEKU\studio.json.</summary>
public static class Recents
{
    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VAEKU", "studio.json");

    public static List<RecentProject> Load()
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<List<RecentProject>>(File.ReadAllText(FilePath)) ?? new() : new(); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public static void Add(string? revit, string? midas, string name)
    {
        if (revit is null && midas is null) return;
        bool Same(RecentProject r) => string.Equals(r.Revit, revit, StringComparison.OrdinalIgnoreCase) && string.Equals(r.Midas, midas, StringComparison.OrdinalIgnoreCase);
        var list = Load().Where(r => !Same(r)).Prepend(new RecentProject(revit, midas, name, DateTime.Now)).Take(8).ToList();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { VkLog.Write("STUDIO", ex); }
    }
}
