using System.IO;

namespace Vk.Ui;

/// <summary>
/// Ditari i gabimeve: %LOCALAPPDATA%\VAEKU\VaekuCad.log (Vaeku Studio: VaekuStudio.log). Çdo gabim i papritur shkruhet me "stack trace",
/// që të gjendet ku ndodhi edhe kur AutoCAD-i mbyllet. Skedari nuk rritet përtej ~1 MB.
/// </summary>
public static class VkLog
{
    static readonly object Lock = new();
    public static string FileName { get; set; } = "VaekuCad.log";
    public static string Path =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VAEKU", FileName);
    public static string PathText => @"%LOCALAPPDATA%\VAEKU\" + FileName;

    public static void Write(string where, System.Exception? ex, string? note = null)
    {
        try
        {
            lock (Lock)
            {
                var p = Path;
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p)!);
                if (File.Exists(p) && new FileInfo(p).Length > 1_000_000) File.Delete(p);
                var text = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {where}";
                if (note is not null) text += " " + note;
                if (ex is not null) text += Environment.NewLine + ex;
                File.AppendAllText(p, text + Environment.NewLine + Environment.NewLine);
            }
        }
        catch { /* ditari nuk duhet të rrëzojë kurrë asgjë */ }
    }
}
