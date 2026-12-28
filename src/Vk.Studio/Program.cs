using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Vk.Core.Drawing;

namespace Vk.Studio;

/// <summary>
/// Hyrja e VAEKU struct. Argumentet (të gjitha me dëshirë): projekti .vaeku ose vk_cad.json, --revit skedari, --midas dosja raw, --demo [lloji],
/// --biblioteka (hap edhe bibliotekën e armimit), --rregullat (hap edhe rregullat konstruktive), --prova dosja (prova e pakontrolluar: demo, pamjet PNG dhe eksportet; kodi i daljes 0 = në rregull).
/// </summary>
static class Program
{
    public const string Name = "VAEKU struct";
    public static string Version => typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "";

    [STAThread]
    static int Main(string[] args)
    {
        VkLog.FileName = "VaekuStudio.log";
        // numrat me pikë, si në fletë dhe në skedarët JSON, pavarësisht nga gjuha e Windows-it
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception ex) VkLog.Write("UNHANDLED", ex); };
        TaskScheduler.UnobservedTaskException += (_, e) => { VkLog.Write("SFONDI", e.Exception); e.SetObserved(); };

        Host.Name = Name;
        Host.LoadHint = "Ballina";
        Host.Link = Output.Link;
        Host.Design = (kind, marks, layouts) => Output.ToCad(SheetKinds.Of(kind), marks, layouts);
        Host.ExportSheets = (owner, kind, marks) => Output.AskFile(owner, SheetKinds.Of(kind), marks, "dwg");
        Host.SaveIfc = Output.AskIfc; Host.ReadUnder = Output.AskUnder;
        Host.DrawPack = (pack, layouts) => Output.Draw(() => new[] { pack }, layouts);
        Host.SavePack = (owner, what, ext, make) => Output.AskFile(owner, what, ext, () => new[] { make() });

        var a = Args.Parse(args);
        VkLog.Write("START", null, $"{Name} {Version}");
        if (a.Prova is { } dir) return Prova.Start(dir);
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };

        app.DispatcherUnhandledException += (_, e) =>
        {
            VkLog.Write("GABIM", e.Exception);
            e.Handled = true;
            (app.MainWindow as MainWindow)?.AutosaveNow();
            MessageBox.Show($"{e.Exception.GetBaseException().Message}\n\nDetajet janë te {VkLog.PathText}.", Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        Output.Watch();
        MainWindow w = null!;
        Host.Claude = ClaudeBridge.Light;
        Host.OpenLinks = () => LinksWindow.Show(w);
        w = new MainWindow();
        app.MainWindow = w;
        Host.NewProject = w.StartFrom;
        app.SessionEnding += (_, _) => w.SessionEnding();
        ClaudeBridge.Start(w);
        Task.Run(Links.RefreshAtStart);
        w.Loaded += async (_, _) =>
        {
            if (a.Library) Vk.Ui.LibraryWindow.Show();
            if (a.Rules) Vk.Ui.RulesWindow.Show();
            // puna e mbetur nga një mbyllje e papritur ka përparësi ndaj argumenteve
            if (await w.AskRecover(false)) return;
            if (a.Demo is { } d) w.OpenDemo(d);
            else if (a.File is { } f) w.OpenPath(Path.GetFullPath(f));
            else if (a.Revit is not null || a.Midas is not null) w.Open(a.Revit, a.Midas);
        };
        return app.Run(w);
    }

    sealed record Args(string? Revit, string? Midas, string? Demo, string? Prova, bool Library, bool Rules, string? File)
    {
        public static Args Parse(string[] v)
        {
            string? revit = null, midas = null, demo = null, prova = null, file = null; bool lib = false, rules = false;
            for (int i = 0; i < v.Length; i++)
            {
                string? Next() => i + 1 < v.Length && !v[i + 1].StartsWith("--") ? v[++i] : null;
                switch (v[i])
                {
                    case "--revit": revit = Next(); break;
                    case "--midas": midas = Next(); break;
                    case "--demo": demo = Next() ?? "Demo"; break;
                    case "--biblioteka": lib = true; break;
                    case "--rregullat": rules = true; break;
                    case "--prova": prova = Next() ?? Path.Combine(Path.GetTempPath(), "VaekuStudio_prova"); break;
                    default:
                        if (v[i].EndsWith(".json", StringComparison.OrdinalIgnoreCase)) revit = v[i];
                        else if (Vk.Core.Edit.ProjectArchive.Is(v[i])) file = v[i];
                        break;
                }
            }
            return new Args(revit, midas, demo, prova, lib, rules, file);
        }
    }
}
