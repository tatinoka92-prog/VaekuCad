using System.IO;
using System.Text.Json;
using Vk.Core.Sources;

namespace Vk.Studio;

/// <summary>Një projekt i hapur më parë: skedari .vaeku ose rrugët e burimeve, emri dhe koha.</summary>
public sealed record RecentProject(string? Revit, string? Midas, string Name, DateTime At, string? Doc = null)
{
    public bool Exists => Doc is not null ? File.Exists(Doc) : (Revit is null || File.Exists(Revit)) && (Midas is null || Directory.Exists(Midas));
    public string Where => Doc ?? Revit ?? Midas ?? "";
    /// <summary>Emri i objektit; pa emër, skedari.</summary>
    public string Title => Name.Length > 0 ? Name : Path.GetFileName(Where);
    /// <summary>Dosja e skedarit: "Kati_1\projekti" (dy të fundit), që dy projekte me të njëjtin emër të dallohen.</summary>
    public string Folder => Doc is null && Revit is null && Midas is not null ? Midas : string.Join("\\", (Path.GetDirectoryName(Where) ?? "").Split('\\', '/').Where(x => x.Length > 0).TakeLast(2));
    /// <summary>"Godina.vaeku", ose nga erdhi: "Revit + MIDAS".</summary>
    public string Source => Doc is not null ? Path.GetFileName(Doc) : Revit is not null && Midas is not null ? "Revit + MIDAS" : Revit is not null ? "Revit" : "MIDAS";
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

    public static void Add(RecentProject p)
    {
        if (p.Where.Length == 0) return;
        static bool Eq(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        var list = Load().Where(r => !(Eq(r.Doc, p.Doc) && (p.Doc is not null || Eq(r.Revit, p.Revit) && Eq(r.Midas, p.Midas)))).Prepend(p).Take(8).ToList();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            SafeFile.Write(FilePath, JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { VkLog.Write("STUDIO", ex); }
    }
}
