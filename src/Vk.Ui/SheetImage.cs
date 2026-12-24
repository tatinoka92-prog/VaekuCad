using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Drawing;

namespace Vk.Ui;

/// <summary>Fleta ose dritarja si figurë PNG, për Claude-in dhe ChatGPT-në. Fleta del me trashësitë e printimit.</summary>
static class SheetImage
{
    /// <summary>
    /// Fleta (mm letre, origjina poshtë-majtas), ose vetëm fusha <paramref name="area"/> e saj. Punon në çdo fill: pikturimi bëhet në një
    /// fill të vetin STA, që nuk e ngadalëson dritaren.
    /// </summary>
    public static byte[] Png(IReadOnlyList<Prim> items, Box area, int width)
    {
        width = Math.Clamp(width, 200, 3000);
        double w = Math.Max(1, area.MaxX - area.MinX), h = Math.Max(1, area.MaxY - area.MinY), k = width / w;
        // një shirit shumë i gjatë (kolona 7-katëshe) nuk e kalon 4000 px në lartësi
        if (h * k > 4000) k = 4000 / h;
        int pw = Math.Max(1, (int)Math.Round(w * k)), ph = Math.Max(1, (int)Math.Round(h * k));
        return Sta(() =>
        {
            var g = SheetPainter.Build(items, 0.9 / k);      // jo më hollë se ~1 piksel
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, pw, ph));
                dc.PushTransform(new MatrixTransform(k, 0, 0, k, -area.MinX * k, area.MaxY * k));   // piktori e ka y me shenjë minus
                dc.DrawDrawing(g);
                dc.Pop();
            }
            var bmp = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(dv);
            return Encode(bmp);
        });
    }

    /// <summary>Çfarë tregon dritarja tani (në fillin e saj).</summary>
    public static byte[] Png(Window win, double k = 1)
    {
        var el = (FrameworkElement)win.Content;
        double w = Math.Max(1, el.ActualWidth), h = Math.Max(1, el.ActualHeight);
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(w * k), (int)Math.Ceiling(h * k), 96 * k, 96 * k, PixelFormats.Pbgra32);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen()) dc.DrawRectangle(win.Background ?? Brushes.White, null, new Rect(0, 0, w, h));
        bmp.Render(dv);
        bmp.Render(el);
        return Encode(bmp);
    }

    static byte[] Encode(BitmapSource bmp)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    static T Sta<T>(Func<T> go)
    {
        T? res = default; Exception? err = null;
        var t = new Thread(() =>
        {
            try { res = go(); } catch (Exception ex) { err = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        }) { IsBackground = true, Name = "VAEKU PNG" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start(); t.Join();
        return err is null ? res! : throw new InvalidOperationException("figura nuk doli: " + err.GetBaseException().Message, err);
    }
}
