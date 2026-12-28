using System.Text.Json;
using Vk.Core.Sources;

namespace Vk.Core.Edit;

/// <summary>
/// Leximi i skedarëve të ndryshimeve pranë projektit (hekuri me dorë, plani, fletët, forcat …). Një skedar i prishur nuk humbet pa u thënë: ruhet
/// mënjanë dhe projekti hapet pa të, me KUJDES. Një skedar që vetëm nuk lexohet dot tani (e mban një program tjetër) e ndalon hapjen: përndryshe
/// ruajtja e parë do ta zëvendësonte me një bosh.
/// </summary>
public static class SideFile
{
    /// <param name="load">Leximi; jep gabim kur përmbajtja është e prishur.</param>
    /// <param name="what">Çfarë mungon, p.sh. "hekurin me dorë".</param>
    /// <param name="keepDir">Ku ruhet kopja e skedarit të prishur; null = pranë tij. Dosja e punës fshihet me projektin, prandaj aty jepet dosja e .vaeku-t.</param>
    /// <param name="prefix">Fillimi i emrit të kopjes te <paramref name="keepDir"/> (projekti).</param>
    /// <param name="tries">Sa herë provohet një skedar i zënë, çdo 100 ms.</param>
    public static T Load<T>(string? path, Func<string?, T> load, Func<T> none, string what, List<string> log, string? keepDir = null, string prefix = "", int tries = 20)
    {
        for (int i = 1; ; i++)
            try { return load(path); }
            catch (Exception ex) when (ex is JsonException or InvalidDataException or ArgumentException or NotSupportedException or NullReferenceException or FormatException)
            {
                string name = Path.GetFileName(path) ?? "", why = ex.GetBaseException().Message; if (why.IndexOf('\n') is > 0 and var n) why = why[..n].TrimEnd();
                log.Add($"{Pipeline.Warn}{name} nuk u lexua ({why}); {Keep(path, keepDir, prefix)}. Projekti u hap pa {what}.");
                return none();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (i < tries) { Thread.Sleep(100); continue; }
                throw new IOException($"{Path.GetFileName(path)} nuk lexohet dot ({ex.Message.TrimEnd('.')}). Projekti nuk u hap, që {what} të mos humbasë: mbylle programin që e mban dhe provo përsëri.", ex);
            }
    }

    static string Keep(string? path, string? dir, string prefix)
    {
        if (path is null || !File.Exists(path)) return "kopja nuk u bë dot";
        string why = "";
        foreach (var d in new[] { dir, Path.GetDirectoryName(Path.GetFullPath(path)) }.Where(d => d is not null).Distinct())
            try
            {
                Directory.CreateDirectory(d!); string to = Path.Combine(d!, (d == dir ? prefix : "") + Path.GetFileName(path) + ".prishur");
                // një skedar i prishur më parë mbetet; i njëjti nuk shumohet te çdo hapje
                for (int i = 2; File.Exists(to) && !File.ReadAllBytes(to).AsSpan().SequenceEqual(File.ReadAllBytes(path)); i++) to = Path.Combine(d!, (d == dir ? prefix : "") + Path.GetFileName(path) + ".prishur" + i);
                if (!File.Exists(to)) File.Copy(path, to);
                return "kopja te " + to;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { why = ex.Message.TrimEnd('.'); }
        return $"kopja nuk u bë dot ({why})";
    }
}
