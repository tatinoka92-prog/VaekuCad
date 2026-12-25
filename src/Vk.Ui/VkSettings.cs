using System.IO;
using System.Text.Json;

namespace Vk.Ui;

/// <summary>
/// Cilësimet e pluginit që mbahen mend ndërmjet hapjeve të AutoCAD-it (%APPDATA%\VAEKU\vk_cad.json):
/// ku është .env i MIDAS-it, adresa e API-së dhe ku ruhen tabelat. Çelësi vetë nuk ruhet këtu (shih <see cref="MidasLink"/>).
/// </summary>
public sealed class VkSettings
{
    public string? MidasEnv { get; set; }
    public string? MidasRaw { get; set; }
    /// <summary>Adresa e API-së së MIDAS-it; null = ajo e zakonshmja.</summary>
    public string? MidasUrl { get; set; }
    /// <summary>Emri i serverit MCP të Revit-it te konfigurimi i Claude-it, kur ka më shumë se një (dritarja "Lidhjet").</summary>
    public string? RevitServer { get; set; }
    /// <summary>VAEKU struct: sa shpesh ruhen automatikisht ndryshimet që janë ende në dritare, në minuta; 0 = kurrë.</summary>
    public double AutosaveMinutes { get; set; } = 2;
    /// <summary>Trashësitë e vërteta të vijave edhe në ekran; false = vija të holla gjatë punës.</summary>
    public bool LineWeights { get; set; }
    /// <summary>Qendra e masës dhe e ngurtësisë mbi plan gjatë punës.</summary>
    public bool Centers { get; set; } = true;

    static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VAEKU", "vk_cad.json");

    public static VkSettings Load()
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<VkSettings>(File.ReadAllText(FilePath)) ?? new() : new(); }
        catch { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { VkLog.Write("CILESIMET", ex); }
    }

    /// <summary>Dosja e paracaktuar e tabelave të MIDAS-it: Dokumentet\VAEKU\MIDAS\raw.</summary>
    public static string DefaultRaw =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VAEKU", "MIDAS", "raw");

    /// <summary>
    /// Kërkon .env te një dosje "midas_api_tools" në Dokumentet, Desktop dhe dosjen e përdoruesit
    /// (deri në 4 nivele thellë). Kthen rrugën e parë që gjen, ose null.
    /// </summary>
    public static string? FindEnv() => FindEnvAll().FirstOrDefault();

    /// <summary>
    /// Skedari i parë që ka vërtet çelësin e MIDAS-it: i mbajturi mend, pastaj çdo midas_api_tools\.env që gjendet,
    /// pastaj keys.txt te dosja e përdoruesit / Dokumentet. "" = çelësi është te variabli MAPI_KEY. null = asnjë.
    /// <paramref name="tried"/> merr skedarët e parë (vetëm rrugët, jo çelësin) për mesazhin e gabimit.
    /// </summary>
    public static string? FindKey(string? remembered, List<string> tried)
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var cands = new List<string>();
        if (remembered is { Length: > 0 }) cands.Add(remembered);
        cands.AddRange(FindEnvAll());
        cands.Add(Path.Combine(home, "keys.txt"));
        cands.Add(Path.Combine(docs, "keys.txt"));
        cands = cands.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        tried.AddRange(cands);
        return Vk.Core.Sources.MidasSource.KeyFile(cands);
    }

    /// <summary>Të gjitha midas_api_tools\.env që gjenden (rendi: Dokumentet, Desktop, dosja e përdoruesit, C:\VAEKU).</summary>
    public static List<string> FindEnvAll()
    {
        var found = new List<string>();
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            home, @"C:\VAEKU",
        }.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase);
        var opt = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint };
        int visited = 0;
        foreach (var root in roots)
        {
            var queue = new Queue<(string Dir, int Depth)>();
            queue.Enqueue((root, 0));
            while (queue.Count > 0 && visited < 20000)
            {
                var (dir, depth) = queue.Dequeue();
                visited++;
                if (Path.GetFileName(dir).Equals("midas_api_tools", StringComparison.OrdinalIgnoreCase))
                {
                    var env = Path.Combine(dir, ".env");
                    if (File.Exists(env) && !found.Contains(env, StringComparer.OrdinalIgnoreCase)) found.Add(env);
                }
                if (depth >= 4) continue;
                IEnumerable<string> subs;
                try { subs = Directory.EnumerateDirectories(dir, "*", opt); } catch { continue; }
                foreach (var s in subs)
                {
                    var n = Path.GetFileName(s);
                    if (n is "AppData" or "node_modules" or "bin" or "obj" or ".git" || n.StartsWith('.')) continue;
                    queue.Enqueue((s, depth + 1));
                }
            }
        }
        return found;
    }
}
