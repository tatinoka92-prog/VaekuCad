using System.Globalization;
using System.Text.Json;
using Vk.Core.Edit;

namespace Vk.Core.Sources;

/// <summary>
/// Dosja e tabelave të marra nga MIDAS-i (raw) zëvendësohet e tëra ose aspak: tabelat e reja mblidhen mënjanë (<c>raw.shkarkim-…</c>), dhe vetëm kur
/// janë të gjitha zënë vendin e të vjetrave, që mbeten te <see cref="Previous"/> (një kopje). Tabela që MIDAS-i nuk e dha këtë herë nuk mbetet nga
/// modeli i mëparshëm. Dosja është një për çdo objekt, prandaj kur te MIDAS-i është hapur një ndërtesë tjetër, ndryshimet e ruajtura pranë
/// tabelave (vk_*.json) çohen te një nëndosje me datë: nuk fshihen dhe nuk zbatohen te modeli i gabuar.
/// </summary>
public static class MidasFolder
{
    static string Trim(string raw) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(raw));
    /// <summary>Tabelat e shkarkimit të mëparshëm.</summary>
    public static string Previous(string raw) => Trim(raw) + "_para";
    /// <summary>Tabelat e reja të plota, që po zënë vendin e tyre; ekziston vetëm gjatë zëvendësimit (ose kur ai u ndërpre).</summary>
    static string Ready(string raw) => Trim(raw) + ".gati";
    /// <summary>Dosje e re për tabelat që po shkarkohen; ato që mbetën nga një shkarkim i ndërprerë para më shumë se një dite hiqen.</summary>
    internal static string Temp(string raw)
    {
        raw = Trim(raw); const string tag = ".shkarkim-";
        if (Path.GetDirectoryName(raw) is { } up && Directory.Exists(up))
            foreach (var d in Directory.GetDirectories(up, Path.GetFileName(raw) + tag + "*").Where(d => Directory.GetLastWriteTimeUtc(d) < DateTime.UtcNow.AddDays(-1)))
                try { Directory.Delete(d, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return raw + tag + Guid.NewGuid().ToString("N")[..8];
    }

    static bool Own(string file) => MidasSource.OwnFiles.Contains(Path.GetFileName(file), StringComparer.OrdinalIgnoreCase);
    static IEnumerable<string> Json(string dir) => Directory.Exists(dir) ? Directory.GetFiles(dir, "*.json", SearchOption.TopDirectoryOnly) : Array.Empty<string>();

    /// <summary>Vendos tabelat e <paramref name="fresh"/> (dosje më vete, që mbaron këtu) në vend të atyre të <paramref name="raw"/>. Kthen vërejtjet (KUJDES…).</summary>
    internal static List<string> Swap(string raw, string fresh)
    {
        raw = Trim(raw); var notes = new List<string>();
        using var _ = Lock(raw);
        Finish(raw);
        Directory.CreateDirectory(raw);
        // një tabelë e MIDAS-it me emër tjetër (e nxjerrë me dorë) do të lexohej bashkë me të rejat
        var move = Json(raw).Where(f => !Own(f) && !Side(f) && MidasSource.HasTables(f)).ToList();
        bool other = !Same(raw, fresh);
        var edits = other && !File.Exists(Path.Combine(raw, WorkFolder.RevitName)) ? WorkFolder.Side.Select(n => Path.Combine(raw, n)).Where(File.Exists).ToList() : new();
        if (other) move.AddRange(Json(raw).Where(f => !Own(f) && !Side(f) && !move.Contains(f)));

        string prev = Previous(raw), next = prev + ".ri";
        bool had = Json(raw).Any(Own);
        if (had)
        {
            Clear(next); Directory.CreateDirectory(next);
            foreach (var f in Json(raw).Where(Own)) File.Copy(f, Path.Combine(next, Path.GetFileName(f)));
            Clear(prev); Directory.Move(next, prev);
        }
        Directory.Move(fresh, Ready(raw));
        try { Finish(raw); }
        catch
        {
            // një skedar mbahet i hapur nga dikush tjetër: të gjitha kthehen si ishin
            Clear(Ready(raw));
            foreach (var f in Json(raw).Where(Own)) if (!had || !File.Exists(Path.Combine(prev, Path.GetFileName(f)))) File.Delete(f);
            if (had) foreach (var f in Json(prev)) SafeFile.Copy(f, Path.Combine(raw, Path.GetFileName(f)));
            throw;
        }
        if (move.Count + edits.Count == 0) return notes;
        var to = Path.Combine(raw, "para_" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture)); Directory.CreateDirectory(to);
        foreach (var f in move.Concat(edits)) File.Move(f, Path.Combine(to, Path.GetFileName(f)), true);
        if (edits.Count > 0) notes.Add($"{Pipeline.Warn}te MIDAS-i është hapur një model tjetër nga ai i dosjes; ndryshimet e ruajtura për të ({string.Join(", ", edits.Select(Path.GetFileName))}) nuk zbatohen dhe u ruajtën te {to}");
        if (move.Count > 0) notes.Add($"tabelat e vjetra {string.Join(", ", move.Select(Path.GetFileName))} u çuan te {to}");
        return notes;
    }

    /// <summary>Mbaron një zëvendësim që u ndërpre në mes (programi u mbyll, u fik kompjuteri). Pa të nuk bën asgjë.</summary>
    internal static void Finish(string raw)
    {
        raw = Trim(raw); var ready = Ready(raw);
        if (!Directory.Exists(ready)) return;
        Directory.CreateDirectory(raw);
        var names = Json(ready).Select(f => Path.GetFileName(f)!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var n in names) SafeFile.Copy(Path.Combine(ready, n), Path.Combine(raw, n));
        foreach (var f in Json(raw).Where(f => Own(f) && !names.Contains(Path.GetFileName(f)))) SafeFile.Try(() => File.Delete(f));
        Clear(ready);
    }

    /// <summary>Para leximit të dosjes: një zëvendësim që u ndërpre mbarohet, dhe ai që po bëhet nga një program tjetër pritet.</summary>
    internal static void Settle(string raw)
    {
        if (!Directory.Exists(Ready(raw))) return;
        using var _ = Lock(Trim(raw));
        Finish(raw);
    }

    /// <summary>Dy programe (VAEKU struct dhe AutoCAD-i) mund ta marrin modelin njëkohësisht te e njëjta dosje.</summary>
    static FileStream Lock(string raw)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(raw) ?? raw);
        for (int i = 0; ; i++)
            try { return new FileStream(raw + ".kyc", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
            catch (Exception ex) when (i < 100 && ex is IOException or UnauthorizedAccessException) { Thread.Sleep(50); }
    }

    static void Clear(string dir) { if (Directory.Exists(dir)) SafeFile.Try(() => { if (Directory.Exists(dir)) Directory.Delete(dir, true); }); }
    static bool Side(string f) => Path.GetFileName(f).StartsWith("vk_", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Të dy dosjet kanë të njëjtën ndërtesë: elementet BEAM (kur s'ka, të gjithë) me të njëjtin numër dhe të njëjtat skaje (±1 cm) janë të paktën gjysma e
    /// modelit më të vogël – ose 90%, kur edhe emri i projektit është tjetër. Një kat ose një tra i shtuar e lë të njëjtën ndërtesë.
    /// </summary>
    public static bool Same(string a, string b)
    {
        var (na, ea) = MidasSource.Identity(a); var (nb, eb) = MidasSource.Identity(b);
        if (ea.Count == 0 || eb.Count == 0) return false;
        int eq = ea.Count(x => eb.TryGetValue(x.Key, out var y) && Near(x.Value.A, y.A) && Near(x.Value.B, y.B));
        bool named = na.Length > 0 && nb.Length > 0 && !string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
        return eq >= (named ? 0.9 : 0.5) * Math.Min(ea.Count, eb.Count);
        static bool Near(P3 p, P3 q) => Math.Abs(p.X - q.X) <= 10 && Math.Abs(p.Y - q.Y) <= 10 && Math.Abs(p.Z - q.Z) <= 10;
    }
}
