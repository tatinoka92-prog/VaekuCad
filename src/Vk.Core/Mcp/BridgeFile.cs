namespace Vk.Core.Mcp;

/// <summary>
/// Vendi i qëndrueshëm i urës VkMcp.exe (%LOCALAPPDATA%\VAEKU\Claude): Claude e nis nga aty, prandaj përditësimi i VAEKU struct nuk e
/// prish lidhjen dhe nuk pengohet nga ura që Claude e mban të hapur.
/// </summary>
public static class BridgeFile
{
    /// <summary>
    /// Kopjon urën kur mungon ose ndryshon. Një skedar në përdorim riemërtohet (Windows e lejon) dhe fshihet herën tjetër. false =
    /// ishte e njëjtë. Gabim (IOException) kur nuk zëvendësohet dot: e vjetra mbetet në vend.
    /// </summary>
    public static bool Refresh(string source, string target)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(target))!;
        Directory.CreateDirectory(dir);
        foreach (var old in Directory.GetFiles(dir, Path.GetFileName(target) + ".*.vjeter"))
            try { File.Delete(old); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* ende në përdorim */ }
        if (Same(source, target)) return false;
        var tmp = target + ".ri";
        File.Copy(source, tmp, true);
        string? aside = null;
        try
        {
            if (File.Exists(target))
            {
                aside = $"{target}.{Guid.NewGuid():N}.vjeter";
                File.Move(target, aside);
            }
            File.Move(tmp, target);
        }
        catch
        {
            if (aside is not null && File.Exists(aside) && !File.Exists(target)) File.Move(aside, target);
            throw;
        }
        finally { try { File.Delete(tmp); } catch (IOException) { } }
        if (aside is not null) try { File.Delete(aside); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return true;
    }

    static bool Same(string a, string b)
    {
        if (!File.Exists(b) || new FileInfo(a).Length != new FileInfo(b).Length) return false;
        using var x = File.OpenRead(a); using var y = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return System.Security.Cryptography.SHA256.HashData(x).AsSpan().SequenceEqual(System.Security.Cryptography.SHA256.HashData(y));
    }
}
