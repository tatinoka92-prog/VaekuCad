namespace Vk.Core.Sources;

/// <summary>
/// Shkrim që nuk e lë kurrë skedarin përgjysmë: teksti shkon te një skedar mënjanë, që pastaj zë vendin e të vjetrit. Kur skedarin e lexon
/// një çast dikush tjetër (një fill tjetër i programit, antivirusi, OneDrive), provohet sërish para se të jepet gabim.
/// </summary>
public static class SafeFile
{
    public static void Write(string path, string text)
    {
        var tmp = path + ".tmp";
        try
        {
            // deri në disk para se të zërë vendin: pas një ndërprerjeje të rrymës emri i ri do të kishte një skedar me zero
            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None)) { f.Write(System.Text.Encoding.UTF8.GetBytes(text)); Down(f); }
            Try(() => File.Move(tmp, path, true));
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    /// <summary>
    /// Vendos <paramref name="ready"/> në vend të <paramref name="path"/>; i vjetri mbetet pranë si .bak. Kur vendosja dështon, i vjetri
    /// kthehet te emri i vet. <paramref name="keepBak"/> = .bak-u që ekziston mbetet siç është (i vjetri është vetëm pak çaste i vjetër).
    /// </summary>
    public static void Replace(string ready, string path, bool keepBak = false)
    {
        var bak = path + ".bak";
        if (!File.Exists(path) || keepBak && File.Exists(bak)) { Try(() => File.Move(ready, path, true)); return; }
        if (File.Exists(bak) && (File.GetAttributes(bak) & FileAttributes.ReadOnly) != 0) File.SetAttributes(bak, File.GetAttributes(bak) & ~FileAttributes.ReadOnly);     // vjen nga një skedar i kopjuar "vetëm për lexim": do të ndalte çdo ruajtje
        Try(() => File.Move(path, bak, true));
        try { Try(() => File.Move(ready, path)); }
        catch { if (!File.Exists(path)) File.Move(bak, path); throw; }
    }

    /// <summary>Kopjon një skedar të tërë: kush e lexon ndërkohë sheh të vjetrin ose të riun, jo gjysmën.</summary>
    public static void Copy(string from, string to)
    {
        var tmp = to + ".tmp";
        try { File.Copy(from, tmp, true); Try(() => File.Move(tmp, to, true)); }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    /// <summary>Përmbajtja e skedarit deri në disk.</summary>
    internal static void Flush(string path) { using var f = new FileStream(path, FileMode.Open, FileAccess.ReadWrite); Down(f); }
    /// <summary>Një disk i plotë jep gabim te hapi i parë; i dyti nuk njihet nga disa disqe rrjeti dhe nuk e ndalon ruajtjen.</summary>
    static void Down(FileStream f) { f.Flush(); try { f.Flush(true); } catch (IOException) { } }

    internal static void Try(Action go)
    {
        for (int i = 0; ; i++)
            try { go(); return; }
            catch (Exception ex) when (i < 12 && (ex is IOException and not (FileNotFoundException or DirectoryNotFoundException) || ex is UnauthorizedAccessException)) { Thread.Sleep(50); }
    }
}
