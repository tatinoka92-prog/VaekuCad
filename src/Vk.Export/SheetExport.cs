using Vk.Core.Drawing;

namespace Vk.Export;

/// <summary>Fletët në skedar sipas prapashtesës: .dwg dhe .dxf (përmasa reale, prerjet në shkallë) ose .pdf (si letra).</summary>
public static class SheetExport
{
    /// <summary>Filtri i dialogut "Ruaj si".</summary>
    public const string Filter = "DWG – AutoCAD 2018 (*.dwg)|*.dwg|DXF – AutoCAD 2018 (*.dxf)|*.dxf|PDF – si letra (*.pdf)|*.pdf";

    public sealed record Done(string Path, int Sheets, List<string> Notes);

    public static Done Write(string path, IEnumerable<SheetPack> packs, string title)
    {
        var list = packs.ToList();
        var sheets = list.SelectMany(p => p.Sheets).ToList();
        if (sheets.Count == 0) throw new InvalidOperationException("Asnjë fletë për eksport.");
        var notes = list.SelectMany(p => p.Errors).ToList();
        // shkruhet pranë dhe zëvendësohet në fund: një gabim në mes nuk e prish skedarin e mëparshëm
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var ext = Path.GetExtension(full).ToLowerInvariant();
        var tmp = Path.Combine(Path.GetDirectoryName(full)!, $"~{Guid.NewGuid():N}{ext}");
        try
        {
            switch (ext)
            {
                case ".pdf": PdfExport.Write(tmp, sheets, title); break;
                case ".dwg" or ".dxf": notes.AddRange(CadExport.Write(tmp, sheets).Skipped); break;
                default: throw new NotSupportedException($"Prapashtesë e panjohur: {ext} (dwg, dxf ose pdf).");
            }
            File.Move(tmp, full, true);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
        return new Done(full, sheets.Count, notes);
    }
}
