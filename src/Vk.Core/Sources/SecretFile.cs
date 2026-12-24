using System.Runtime.InteropServices;
using System.Text;

namespace Vk.Core.Sources;

/// <summary>
/// Një vlerë sekrete (çelësi i MIDAS-it) në një skedar të shifruar nga Windows-i për këtë përdorues (DPAPI): në një kompjuter tjetër, ose
/// nga një përdorues tjetër, nuk hapet. Vlera nuk shkruhet asnjëherë në log ose në ekran.
/// </summary>
public sealed class SecretFile
{
    readonly string _path; readonly Func<byte[], byte[]> _lock, _open;

    public SecretFile(string path, Func<byte[], byte[]>? protect = null, Func<byte[], byte[]>? unprotect = null)
    {
        _path = path; _lock = protect ?? (b => Dpapi.Run(b, true)); _open = unprotect ?? (b => Dpapi.Run(b, false));
    }

    public string FilePath => _path;
    public DateTime? SavedAt => File.Exists(_path) ? File.GetLastWriteTime(_path) : null;

    public void Save(string value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var tmp = _path + ".tmp";
        File.WriteAllBytes(tmp, _lock(Encoding.UTF8.GetBytes(value)));
        File.Move(tmp, _path, true);
    }

    /// <summary>Vlera, ose null kur s'ka skedar ose nuk hapet (kopjuar nga një kompjuter tjetër).</summary>
    public string? Load()
    {
        try { return File.Exists(_path) && Encoding.UTF8.GetString(_open(File.ReadAllBytes(_path))) is { Length: > 0 } s ? s : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { return null; }
    }

    public void Delete() { if (File.Exists(_path)) File.Delete(_path); }

    static class Dpapi
    {
        [StructLayout(LayoutKind.Sequential)] struct Blob { public int Size; public IntPtr Data; }
        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CryptProtectData(ref Blob input, string? descr, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CryptUnprotectData(ref Blob input, IntPtr descr, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr h);
        const int NoUi = 1;     // CRYPTPROTECT_UI_FORBIDDEN

        public static byte[] Run(byte[] data, bool protect)
        {
            if (!OperatingSystem.IsWindows()) throw new InvalidOperationException("Çelësi ruhet i shifruar vetëm në Windows.");
            var pin = GCHandle.Alloc(data, GCHandleType.Pinned);
            Blob o = default;
            try
            {
                var i = new Blob { Size = data.Length, Data = pin.AddrOfPinnedObject() };
                bool ok = protect ? CryptProtectData(ref i, "VAEKU", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoUi, out o)
                                  : CryptUnprotectData(ref i, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoUi, out o);
                if (!ok) throw new InvalidOperationException($"Windows-i nuk e {(protect ? "shifroi" : "hapi")} çelësin (gabimi {Marshal.GetLastWin32Error()}).");
                var res = new byte[o.Size];
                Marshal.Copy(o.Data, res, 0, o.Size);
                return res;
            }
            finally { pin.Free(); if (o.Data != IntPtr.Zero) LocalFree(o.Data); }
        }
    }
}
