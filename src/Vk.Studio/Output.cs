using System.IO;
using System.Windows;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Mcp;
using Vk.Export;

namespace Vk.Studio;

/// <summary>Daljet e VAEKU struct: fletët te AutoCAD-i i hapur ose në skedar DWG / DXF / PDF. Ndërtimi bëhet në sfond.</summary>
static class Output
{
    static volatile bool _cadUp;

    /// <summary>AutoCAD-i me pluginun është hapur (matur së fundi nga <see cref="Watch"/>).</summary>
    public static bool CadUp => _cadUp;

    /// <summary>Kontrollon lidhjen me AutoCAD-in çdo 3 s në një thread të vetin, që drita të mos e ngadalësojë dritaren.</summary>
    public static void Watch()
    {
        var t = new Thread(() => { while (true) { _cadUp = CadClient.IsUp(); Thread.Sleep(3000); } }) { IsBackground = true, Name = "AutoCAD" };
        t.Start();
    }

    public static (bool On, string Text, string Tip) Link() => _cadUp
        ? (true, "AutoCAD i lidhur", "AutoCAD-i me pluginun VaekuCad është hapur: fletët dërgohen direkt në vizatim.")
        : (false, "AutoCAD (me dëshirë)", "Nuk duhet për punën: DWG, DXF dhe PDF dalin pa AutoCAD. Kur AutoCAD-i me pluginun VaekuCad është i hapur, fletët mund të shkojnë direkt në vizatim.");

    static List<SheetPack> Build(IReadOnlyList<SheetKind> kinds, ICollection<string>? only, List<string> log, bool typical = false)
    {
        var packs = new List<SheetPack>();
        foreach (var k in kinds)
            try { packs.AddRange(Session.PacksOf(k, only, log, (code, ex) => VkLog.Write("fleta " + code, ex), typical)); }
            catch (Exception ex)
            {
                // një lloj që dështon nuk i ndal të tjerat
                VkLog.Write("fletët " + k.Codes, ex);
                packs.Add(new SheetPack { Prefix = k.Prefixes[0], Partial = true, Errors = { $"{k.Name} ({k.Codes}): {ex.GetBaseException().Message}" } });
            }
        // projekti i plotë (me planin e prerjes, që mbledh gjithçka) nis me kopertinën dhe listën e fletëve
        if (only is null && kinds.Contains(SheetKinds.Cutting) && Session.Project is { } p)
            try { return CoverSheet.Whole(packs, p, Session.Rules, typical); }
            catch (Exception ex)
            {
                VkLog.Write("K-00", ex);
                packs.Add(new SheetPack { Prefix = CoverSheet.Prefix, Partial = true, Errors = { $"kopertina dhe lista e fletëve: {ex.GetBaseException().Message}" } });
            }
        return packs;
    }

    static HashSet<string>? Set(IReadOnlyCollection<string>? marks) => marks?.ToHashSet(StringComparer.OrdinalIgnoreCase);

    static string Failed(IReadOnlyCollection<string> notes) =>
        notes.Count == 0 ? "" : $" Kujdes, {notes.Count} nuk dolën: {string.Join("; ", notes.Take(3))}{(notes.Count > 3 ? "…" : "")}";

    /// <summary>Dërgon fletët te AutoCAD-i i hapur (vetëm këto marka, ose të gjitha).</summary>
    public static Task<string> ToCad(IReadOnlyList<SheetKind> kinds, IReadOnlyCollection<string>? marks, bool layouts, bool typical = false) =>
        Draw(() => Build(kinds, Set(marks), new List<string>(), typical), layouts);

    /// <summary>Dërgon te AutoCAD-i i hapur paketa që ndërtohen në sfond (fletët e projektit ose të bibliotekës).</summary>
    public static Task<string> Draw(Func<IReadOnlyList<SheetPack>> build, bool layouts) => Task.Run(() =>
    {
        if (!CadClient.IsUp(connectMs: 1500))
            return "AutoCAD-i nuk është i lidhur: hape me pluginun VaekuCad dhe një vizatim, ose përdor \"Eksporto\" për DWG.";
        var packs = build();
        var errors = packs.SelectMany(p => p.Errors).ToList();
        var send = packs.Where(p => p.Sheets.Count > 0).ToList();
        if (send.Count == 0) return "Asnjë fletë për t'u vizatuar." + Failed(errors);
        var (ok, text) = CadClient.Draw(send, layouts);
        if (!ok) return text;
        return $"U vizatuan në AutoCAD {send.Sum(p => p.Sheets.Count)} fletë ({string.Join(", ", send.Select(p => $"{p.Sheets.Count} {p.Prefix.TrimEnd('-')}"))})." + Failed(errors);
    });

    /// <summary>Shkruan fletët në skedarin e dhënë; formati nga prapashtesa.</summary>
    public static Task<string> ToFile(string path, IReadOnlyList<SheetKind> kinds, IReadOnlyCollection<string>? marks, bool typical = false) =>
        ToFile(path, () => Build(kinds, Set(marks), new List<string>(), typical));

    public static Task<string> ToFile(string path, Func<IReadOnlyList<SheetPack>> build) => Task.Run(() =>
    {
        var packs = build();
        var errors = packs.SelectMany(p => p.Errors).ToList();
        if (packs.All(p => p.Sheets.Count == 0)) return "Asnjë fletë për eksport." + Failed(errors);
        var r = SheetExport.Write(path, packs, Session.Project?.Info.Object is { Length: > 0 } o ? o : "VAEKU");
        return $"U ruajtën {r.Sheets} fletë: {r.Path}." + Failed(r.Notes);
    });

    /// <summary>Dialogu "Ruaj si" dhe eksporti. <paramref name="ext"/> = formati i parazgjedhur (dwg, dxf, pdf).</summary>
    public static Task<string> AskFile(Window owner, IReadOnlyList<SheetKind> kinds, IReadOnlyCollection<string>? marks, string ext, Action<string>? busy = null, bool typical = false) =>
        AskFile(owner, SheetKinds.Codes(Used(kinds)) + (typical ? "_oponenca" : ""), ext, () => Build(kinds, Set(marks), new List<string>(), typical), busy);

    /// <summary>Llojet që nxjerrin vërtet fletë te ky projekt (pa gërmim dhe pa prerje kur nuk ka).</summary>
    static IReadOnlyList<SheetKind> Used(IReadOnlyList<SheetKind> kinds) => Session.Project is { } p ? kinds.Where(k => k.In(p, Session.SheetOpt)).ToList() is { Count: > 0 } l ? l : kinds : kinds;

    static string? _underDir;
    /// <summary>Plani i arkitektit për sfond: zgjidhet dhe lexohet jashtë fillit të dritares.</summary>
    public static async Task<(UnderDrawing? Drawing, string Text)> AskUnder(Window owner)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Hap planin e arkitektit", Filter = "Vizatime (*.dwg, *.dxf)|*.dwg;*.dxf", CheckFileExists = true, InitialDirectory = _underDir ?? "" };
        if (dlg.ShowDialog(owner) != true) return (null, "Asnjë plan nuk u hap."); _underDir = Path.GetDirectoryName(dlg.FileName);
        try
        {
            var d = await Task.Run(() => UnderRead.Read(dlg.FileName)); var b = d.Bounds;
            return (d, $"{d.Name}: {d.Paths.Count} vija në {d.Layers.Count} shtresa, {b.W / 1000:0.0} × {b.H / 1000:0.0} m.");
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) { return (null, ex.Message); }
    }

    /// <summary>Modeli 3D në IFC4 (Revit, ArchiCAD, Tekla, BIMcollab).</summary>
    public static async Task<string> AskIfc(Window owner, Vk.Core.VkProject p, Vk.Core.Rules.Urim r, string name)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Eksporto modelin IFC4", Filter = "IFC4 (*.ifc)|*.ifc", AddExtension = true, FileName = name,
            InitialDirectory = Session.OutFolder is { } f && Directory.Exists(f) ? f : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(owner) != true) return "Eksporti u anulua.";
        try
        {
            var res = await Task.Run(() => IfcExport.Write(dlg.FileName, p, r, p.Info.Object is { Length: > 0 } o ? o : p.Info.Name));
            return $"U ruajt modeli IFC4: {res.Elements} elemente, {res.Storeys} kate, {res.Volume:0.0} m³ beton, {res.Path}.";
        }
        catch (IOException ex) { return $"Skedari nuk u ruajt ({ex.Message}). Nëse është i hapur diku, mbylle dhe provo sërish."; }
    }

    /// <summary>I njëjti dialog për çdo paketë; <paramref name="what"/> = pjesa e mesit e emrit të skedarit.</summary>
    public static async Task<string> AskFile(Window owner, string what, string ext, Func<IReadOnlyList<SheetPack>> build, Action<string>? busy = null)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Eksporto fletët", Filter = SheetExport.Filter, FilterIndex = ext switch { "dxf" => 2, "pdf" => 3, _ => 1 }, AddExtension = true,
            FileName = Session.OutName(what),
            InitialDirectory = Session.OutFolder is { } f && Directory.Exists(f) ? f : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(owner) != true) return "Eksporti u anulua.";
        busy?.Invoke($"duke ndërtuar dhe ruajtur {Path.GetFileName(dlg.FileName)}…");
        try { return await ToFile(dlg.FileName, build); }
        catch (IOException ex) { return $"Skedari nuk u ruajt ({ex.Message}). Nëse është i hapur në AutoCAD ose në lexuesin PDF, mbylle dhe provo sërish."; }
    }
}
