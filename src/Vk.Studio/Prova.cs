using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Studio;

/// <summary>
/// "VaekuStudio.exe --prova dosja": prova pa njeri (CI). Hap demon, fotografon ballinën dhe dritaret e armimit si PNG, eksporton
/// çdo lloj fletësh në DWG, DXF dhe PDF dhe shkruan prova.txt. Kodi i daljes 1 = diçka dështoi.
/// </summary>
static class Prova
{
    /// <summary>Edhe një gabim në nisje (para dritares) shkruhet te prova.txt.</summary>
    public static int Start(string dir)
    {
        Directory.CreateDirectory(dir);
        try { return Run(new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }, dir); }
        catch (Exception ex)
        {
            VkLog.Write("PROVA", ex);
            File.WriteAllText(Path.Combine(dir, "prova.txt"), $"{Program.Name} {Program.Version}\nGABIM në nisje: {ex}\n", new UTF8Encoding(true));
            return 1;
        }
    }

    static int Run(Application app, string dir)
    {
        var rep = new StringBuilder($"{Program.Name} {Program.Version}\n");
        int code = 0;
        void Fail(string s) { code = 1; rep.AppendLine("GABIM: " + s); }
        app.DispatcherUnhandledException += (_, e) => { e.Handled = true; Fail(e.Exception.ToString()); };
        var w = new MainWindow();
        app.MainWindow = w;
        w.Loaded += async (_, _) =>
        {
            try
            {
                await Settle();
                Shot(w, "01_ballina_bosh");
                foreach (var (demo, kind, tag) in new[] { ("Demo", Components.Columns, "kolonat"), ("demoMure", Components.Walls, "muret") })
                {
                    if (!await w.DemoCore(demo)) Fail("demo " + demo);
                    await Settle();
                    Shot(w, $"02_ballina_{tag}");
                    if (ComponentWindow.Show(kind) is not { } c) { Fail("dritarja " + tag); continue; }
                    foreach (var seg in new[] { "Fleta", "Prerjet", "3D" })
                    {
                        c.ShowSegment(seg);
                        if (!await Until(() => c.Idle, 90)) Fail($"{tag} {seg}: nuk mbaroi për 90 s");
                        await Settle();
                        Shot(c, $"03_{tag}_{seg}");
                    }
                    rep.AppendLine($"{tag}: {c.StatusText}");
                    if (c.StatusText.StartsWith("GABIM")) Fail(c.StatusText);
                    var closed = new TaskCompletionSource();
                    ComponentWindow.CloseThen(closed.SetResult);
                    await closed.Task;
                }
                if (!await w.DemoCore("demoPlane")) Fail("demo demoPlane");
                await Settle();
                Shot(w, "04_ballina_plani");
                foreach (var ext in new[] { "dwg", "dxf", "pdf" })
                {
                    var text = await Output.ToFile(Path.Combine(dir, $"projekti.{ext}"), SheetKinds.All, null);
                    rep.AppendLine(text);
                    if (text.Contains("nuk dolën") || !File.Exists(Path.Combine(dir, $"projekti.{ext}"))) Fail("eksporti " + ext);
                }
            }
            catch (Exception ex) { Fail(ex.ToString()); }
            app.Shutdown();
        };
        app.Run(w);
        rep.AppendLine(code == 0 ? "NË RREGULL" : "DËSHTOI");
        File.WriteAllText(Path.Combine(dir, "prova.txt"), rep.ToString(), new UTF8Encoding(true));
        return code;

        async Task<bool> Until(Func<bool> ok, int seconds)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (!ok()) { if (DateTime.UtcNow > end) return false; await Task.Delay(100); }
            return true;
        }

        async Task Settle()
        {
            for (int i = 0; i < 3; i++) { await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); await Task.Delay(150); }
        }

        void Shot(Window win, string name)
        {
            var el = (FrameworkElement)win.Content;
            const double k = 1.5;
            var bmp = new RenderTargetBitmap((int)(el.ActualWidth * k), (int)(el.ActualHeight * k), 96 * k, 96 * k, PixelFormats.Pbgra32);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) dc.DrawRectangle(win.Background, null, new Rect(0, 0, el.ActualWidth, el.ActualHeight));
            bmp.Render(dv);
            bmp.Render(el);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var f = File.Create(Path.Combine(dir, name + ".png"));
            enc.Save(f);
        }
    }
}
