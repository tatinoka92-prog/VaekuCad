using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using Vk.Core.Sources;

namespace Vk.Core.Edit;

/// <summary>Kreu i skedarit .vaeku: versioni i formatit, programi që e ruajti dhe nga erdhi modeli.</summary>
public sealed class ArchiveHead
{
    public int Format { get; set; } = ProjectArchive.Format;
    public string Program { get; set; } = "";
    public string Name { get; set; } = "";
    public DateTime Saved { get; set; }
    /// <summary>Projekti demo prej të cilit nisi (pa model të vetin); null = model nga Revit-i ose MIDAS-i.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Demo { get; set; }
}

/// <summary>
/// Skedari i projektit (.vaeku): një zip me modelin siç erdhi nga Revit-i dhe MIDAS-i dhe me të gjitha ndryshimet (plani, hekuri me dorë,
/// rregullat, fletët, të dhënat e projektit). Fletët dhe armimi nuk ruhen: dalin gjithmonë nga këto. Përmbajtja është ajo e dosjes së
/// punës (<see cref="WorkFolder"/>), me të njëjtët emra.
/// </summary>
public static class ProjectArchive
{
    /// <summary>
    /// Rritet vetëm kur një version i vjetër do ta lexonte gabim skedarin: ai nuk e hap (<see cref="Head(string)"/>). Një pjesë e re që i vjetri nuk e
    /// njeh nuk e rrit: ruhet siç është (<see cref="WorkFolder.OtherName"/>).
    /// </summary>
    public const int Format = 1;
    public const string Ext = ".vaeku";
    /// <summary>Kreu brenda zip-it.</summary>
    public const string HeadName = "vaeku.json";
    const long MaxSize = 4L << 30;   // mbrojtje nga një zip i prishur me qëllim

    public static bool Is(string path) => path.EndsWith(Ext, StringComparison.OrdinalIgnoreCase) || IsBackup(path);
    /// <summary>Ruajtja e mëparshme, që mbetet pranë skedarit.</summary>
    public static bool IsBackup(string path) => path.EndsWith(Ext + ".bak", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Ruan dosjen e punës te <paramref name="path"/>. Zip-i shkruhet mënjanë dhe lexohet para se të zërë vendin e skedarit të vjetër, që
    /// mbetet pranë si .bak: një ruajtje që dështon nuk prek asgjë. <paramref name="keepBak"/> = mos e përtëri .bak-un.
    /// </summary>
    public static void Save(string path, WorkFolder work, ArchiveHead head, bool keepBak = false)
    {
        var tmp = path + ".tmp";
        try
        {
            // ndryshimet merren të gjitha përnjëherë: një dritare mund t'i shkruajë sërish ndërkohë
            var files = work.Files().Select(f => (f.Name, f.File, Data: WorkFolder.Side.Contains(f.Name) ? File.ReadAllBytes(f.File) : null)).ToList();
            var size = new Dictionary<string, long>();
            using (var zip = ZipFile.Open(Fresh(tmp), ZipArchiveMode.Create))
            {
                void Put(string name, Stream from, DateTime at)
                {
                    var e = zip.CreateEntry(name, CompressionLevel.Fastest); e.LastWriteTime = InZip(at);     // data e tabelave të MIDAS-it lexohet nga skedari
                    using var to = e.Open(); from.CopyTo(to); size[name] = from.Length;
                }
                using (var h = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(head, VkJson.Options))) Put(HeadName, h, DateTime.Now);
                foreach (var (name, file, data) in files) { using Stream from = data is null ? File.OpenRead(file) : new MemoryStream(data); Put(name, from, File.GetLastWriteTime(file)); }
            }
            using (var z = ZipFile.OpenRead(tmp))
                if (z.Entries.Count != size.Count || size.Any(f => z.GetEntry(f.Key)?.Length != f.Value)) throw new IOException("Skedari i ri nuk u shkrua i plotë.");
            SafeFile.Flush(tmp); SafeFile.Replace(tmp, path, keepBak);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    /// <summary>Zip-i njeh vetëm vitet 1980–2107: një skedar pa datë (1601, 1970) merr të parën, që ruajtja të mos dështojë.</summary>
    static DateTime InZip(DateTime t) => t.Year < 1980 ? new DateTime(1980, 1, 1) : t.Year > 2107 ? new DateTime(2107, 12, 31) : t;

    static string Fresh(string f) { File.Delete(f); return f; }

    /// <summary>Kreu i skedarit; gabim i qartë kur nuk është projekt ose kur e ka ruajtur një version më i ri.</summary>
    public static ArchiveHead Head(string path)
    {
        using var zip = Open(path);
        return Head(zip, path);
    }

    static ZipArchive Open(string path)
    {
        try { return ZipFile.OpenRead(path); }
        catch (InvalidDataException) { throw new InvalidDataException($"{Path.GetFileName(path)} nuk është projekt i VAEKU struct, ose është i prishur.{Backup(path)}"); }
    }

    static string Backup(string path) => File.Exists(path + ".bak") ? $" Ruajtja e mëparshme është pranë tij: {Path.GetFileName(path)}.bak; hapet me Skedari → Hap." : "";

    static ArchiveHead Head(ZipArchive zip, string path)
    {
        ArchiveHead? h = null;
        if (zip.GetEntry(HeadName) is { } e)
            try { using var r = new StreamReader(e.Open()); h = JsonSerializer.Deserialize<ArchiveHead>(r.ReadToEnd(), VkJson.Options); }
            catch (Exception ex) when (ex is JsonException or InvalidDataException) { }
        if (h is null) throw new InvalidDataException($"{Path.GetFileName(path)} nuk është projekt i VAEKU struct, ose është i prishur.{Backup(path)}");
        if (h.Format > Format) throw new InvalidDataException($"{Path.GetFileName(path)} është ruajtur me një version më të ri ({h.Program}). Përditëso VAEKU struct dhe hape sërish.");
        return h;
    }

    /// <summary>
    /// Nxjerr projektin te një dosje pune bosh. Pjesët që ky version nuk i njeh (nga një më i ri) ruhen mënjanë dhe kthehen te skedari në çdo ruajtje;
    /// asnjë skedar nuk del jashtë dosjes.
    /// </summary>
    public static ArchiveHead Extract(string path, WorkFolder work)
    {
        using var zip = Open(path);
        var h = Head(zip, path);
        if (zip.Entries.Sum(e => e.Length) > MaxSize) throw new InvalidDataException($"{Path.GetFileName(path)} është i prishur.{Backup(path)}");
        try
        {
            foreach (var e in zip.Entries)
                if (work.Target(e.FullName) is { } to) { Directory.CreateDirectory(Path.GetDirectoryName(to)!); e.ExtractToFile(to, true); }
        }
        catch (InvalidDataException) { throw new InvalidDataException($"{Path.GetFileName(path)} është i prishur.{Backup(path)}"); }
        if (h.Demo is null && work.Revit is null && work.Midas is null) throw new InvalidDataException($"{Path.GetFileName(path)} nuk ka model brenda.{Backup(path)}");
        return h;
    }
}
