using System.IO;
using System.Windows;
using Vk.Core.Edit;
using Vk.Core.Schedule;

namespace Vk.Ui;

/// <summary>Tabelat e hekurit dhe të betonit në Excel (.xlsx), njësoj nga VAEKU struct dhe nga pluginu. Excel-i nuk duhet të jetë i instaluar.</summary>
public static class ExcelOut
{
    public const string Filter = "Excel: tabelat e hekurit dhe të betonit (*.xlsx)|*.xlsx";

    /// <summary>Emri i propozuar i skedarit; <paramref name="component"/> = null për gjithë strukturën.</summary>
    public static string FileName(string? component) => Session.OutName("Tabelat_" + (component is null ? "PROJEKTI" : Components.Title(component).Replace(' ', '_')));

    /// <summary>Dialogu "Ruaj si" dhe eksporti në sfond. Kthen tekstin për shiritin poshtë.</summary>
    public static async Task<string> Ask(Window? owner, string? component, Action<string>? busy = null)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Eksporto tabelat në Excel", Filter = Filter, AddExtension = true, FileName = FileName(component),
            InitialDirectory = Session.OutFolder is { } f && Directory.Exists(f) ? f : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if ((owner is null ? dlg.ShowDialog() : dlg.ShowDialog(owner)) != true) return "Eksporti u anulua.";
        busy?.Invoke($"duke llogaritur betonin dhe hekurin për {Path.GetFileName(dlg.FileName)}…");
        return await ToFile(dlg.FileName, component);
    }

    public static Task<string> ToFile(string path, string? component) => Task.Run(() => Write(path, component));

    /// <summary>Shkruan librin; për një komponent vetëm grupet e tij.</summary>
    public static string Write(string path, string? component)
    {
        if (Session.Project is not { } p) return "Ngarko më parë projektin.";
        try
        {
            var log = new List<string>();
            Xlsx x;
            lock (Session.Gate) x = QuantityBook.Build(p, Session.Rules, log, Session.Checks, component is null ? null : QuantityBook.GroupsOf(component));
            x.Save(path);
            foreach (var l in log) VkLog.Write("Excel", null, l);
            return $"U ruajtën tabelat në Excel: {path} ({x.Sheets.Count} fletë: {string.Join(", ", x.Sheets.Select(s => s.Name))}).{(log.Any(l => l.StartsWith("KUJDES")) ? " " + log.First(l => l.StartsWith("KUJDES")) : "")}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return $"Skedari nuk u ruajt ({ex.Message}). Nëse është i hapur në Excel, mbylle dhe provo sërish."; }
    }
}
