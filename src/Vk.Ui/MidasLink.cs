using System.IO;
using Vk.Core.Sources;

namespace Vk.Ui;

/// <summary>
/// Çelësi dhe adresa e API-së së MIDAS-it, njësoj për Vaeku Studio dhe për pluginun. Radha: çelësi i ngjitur te dritarja "Lidhjet"
/// (i shifruar, vetëm për këtë përdorues të Windows-it), variabli MAPI_KEY, pastaj midas_api_tools\.env. Vlera nuk shfaqet asnjëherë.
/// </summary>
public static class MidasLink
{
    static SecretFile Store => new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VAEKU", "midas.key"));

    /// <summary>Çelësi i ruajtur nga vetë programi.</summary>
    public static bool HasOwn => Store.SavedAt is not null;
    public static void SaveKey(string clean) => Store.Save(clean);
    public static void Forget() => Store.Delete();

    /// <summary>Çelësi që përdoret tani dhe nga vjen (<paramref name="where"/>, pa vlerën). Null = s'ka asnjë; <paramref name="tried"/> = skedarët e parë.</summary>
    public static string? Find(out string where, List<string>? tried = null)
    {
        var store = Store;
        if (store.Load() is { } own) { where = $"i ruajtur në program, i shifruar ({store.SavedAt:dd.MM.yyyy HH:mm})"; return own; }
        var set = VkSettings.Load();
        var env = VkSettings.FindKey(set.MidasEnv, tried ?? new List<string>());
        if (env is null) { where = ""; return null; }
        if (env.Length == 0) { where = "nga variabli MAPI_KEY i Windows-it"; return MidasSource.ApiKey(null); }
        if (!string.Equals(env, set.MidasEnv, StringComparison.OrdinalIgnoreCase)) { set.MidasEnv = env; set.Save(); }
        where = "nga " + env;
        return MidasSource.KeyIn(env);
    }

    /// <summary>Shkarkon tabelat nga MIDAS-i i hapur te <paramref name="raw"/>. Pa çelës: gabim me udhëzimin.</summary>
    public static Task<List<string>> PullAsync(string raw)
    {
        var tried = new List<string>();
        var key = Find(out _, tried) ?? throw new InvalidOperationException(
            "Nuk ka çelës të MIDAS-it. Te Vaeku Studio: Lidhjet → MIDAS, ngjit MAPI-Key (te MIDAS-i: Apps → API Settings)" +
            (tried.Count > 0 ? $". Pa çelës janë edhe: {string.Join("; ", tried)}." : "."));
        return MidasSource.PullAsync(raw, baseUrl: VkSettings.Load().MidasUrl, key: key);
    }
}
