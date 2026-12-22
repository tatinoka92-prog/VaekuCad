using System.IO;
using System.Windows.Threading;
using Autodesk.AutoCAD.Windows;
using Autodesk.Windows;
using Vk.Core.Mcp;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace Vk.Cad;

/// <summary>
/// Drita e Claude-it: jeshile kur Claude Desktop / Claude Code është i lidhur me pluginun nëpërmjet urës,
/// e kuqe kur nuk është. Shfaqet te skeda "VAEKU Armimi" dhe te shiriti i poshtëm i AutoCAD-it;
/// klikimi jep VKCLAUDE (gjendja dhe si lidhet).
/// </summary>
public static class ClaudeLight
{
    static DispatcherTimer? _timer;
    static RibbonButton? _btn;
    static TrayItem? _tray;
    static int _trayTries;
    static bool? _shown;
    static string _shownTip = "";
    static System.Drawing.Icon? _iconOn, _iconOff;

    public static bool On => McpBridge.Presence.IsOn(DateTime.UtcNow);

    /// <summary>Thirret nga Initialize (thread-i kryesor): kontrollon gjendjen çdo 2 s.</summary>
    public static void Start()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) =>
        {
            try { Tick(); }
            catch (System.Exception ex) { VkLog.Write("DRITA", ex); }
        };
        _timer.Start();
    }

    /// <summary>Butoni i dritës për ribbon-in (krijohet sa herë rindërtohet skeda).</summary>
    public static RibbonButton Button()
    {
        bool on = On;
        _btn = new RibbonButton
        {
            Id = "VK_VKCLAUDE",
            ShowText = true,
            ShowImage = true,
            Size = RibbonItemSize.Large,
            Orientation = System.Windows.Controls.Orientation.Vertical,
            CommandParameter = "VKCLAUDE",
            CommandHandler = VkRibbon.Commands,
        };
        Paint(on, Tip(on));
        return _btn;
    }

    static void Tick()
    {
        EnsureTray();
        bool on = On;
        string tip = Tip(on);
        if (_shown == on && tip == _shownTip) return;
        if (_shown != on) VkLog.Write("DRITA", null, on ? "Claude u lidh: " + string.Join(", ", McpBridge.Presence.Clients(DateTime.UtcNow)) : "Claude u shkëput");
        Paint(on, tip);
    }

    static void Paint(bool on, string tip)
    {
        _shown = on;
        _shownTip = tip;
        if (_btn is not null)
        {
            _btn.Text = on ? "Claude\ni lidhur" : "Claude\ni shkëputur";
            _btn.LargeImage = Icons.Get(on ? Icons.ClaudeOn : Icons.ClaudeOff, 32);
            _btn.Image = Icons.Get(on ? Icons.ClaudeOn : Icons.ClaudeOff, 16);
            _btn.ToolTip = new RibbonToolTip { Title = on ? "Claude: i lidhur" : "Claude: i shkëputur", Content = tip, Command = "VKCLAUDE" };
        }
        if (_tray is not null)
        {
            _tray.Icon = on ? (_iconOn ??= TrayIcon(true)) : (_iconOff ??= TrayIcon(false));
            _tray.ToolTipText = (on ? "VAEKU · Claude i lidhur" : "VAEKU · Claude i shkëputur") + " – kliko për detaje";
            AcApp.StatusBar.Update();
        }
    }

    /// <summary>Ikona te shiriti i poshtëm; shiriti mund të mos jetë gati menjëherë pas nisjes, ndaj provohet disa herë.</summary>
    static void EnsureTray()
    {
        if (_tray is not null || _trayTries >= 30) return;
        _trayTries++;
        try
        {
            var sb = AcApp.StatusBar;
            if (sb is null) return;
            var t = new TrayItem { Visible = true };
            t.MouseDown += (_, _) =>
            {
                try { AcApp.DocumentManager.MdiActiveDocument?.SendStringToExecute("\x03\x03VKCLAUDE ", true, false, true); }
                catch (System.Exception ex) { VkLog.Write("DRITA", ex); }
            };
            sb.TrayItems.Add(t);
            _tray = t;
            _shown = null;                                   // vizatoje në tik-un e radhës
        }
        catch (System.Exception ex)
        {
            if (_trayTries >= 30) VkLog.Write("DRITA", ex, "ikona te shiriti i poshtëm nuk u shtua");
        }
    }

    static System.Drawing.Icon TrayIcon(bool on)
    {
        using var bmp = new System.Drawing.Bitmap(16, 16);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(System.Drawing.Color.Transparent);
            var c = on ? System.Drawing.Color.FromArgb(46, 184, 76) : System.Drawing.Color.FromArgb(214, 40, 40);
            using var fill = new System.Drawing.SolidBrush(c);
            using var edge = new System.Drawing.Pen(System.Drawing.Color.FromArgb(70, 70, 70), 1f);
            using var shine = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(170, 255, 255, 255));
            g.FillEllipse(fill, 2, 2, 12, 12);
            g.DrawEllipse(edge, 2, 2, 12, 12);
            g.FillEllipse(shine, 5, 4, 4, 3);
        }
        return System.Drawing.Icon.FromHandle(bmp.GetHicon());
    }

    static string Tip(bool on)
    {
        var p = McpBridge.Presence;
        var last = p.LastCall is { } l ? $"Thirrja e fundit: {l.Tool} në {l.At.ToLocalTime():HH:mm}." : "Asnjë thirrje ende.";
        return on
            ? $"{string.Join(", ", p.Clients(DateTime.UtcNow))} është i lidhur me pluginun VAEKU dhe mund të punojë në këtë AutoCAD. {last}"
            : "Asnjë Claude i lidhur. Hap Claude Desktop (ose Claude Code) me urën vaeku-autocad. Kliko për udhëzimet.";
    }

    /// <summary>Teksti i VKCLAUDE.</summary>
    public static string Describe()
    {
        bool on = On;
        var p = McpBridge.Presence;
        string exe = Path.Combine(Path.GetDirectoryName(typeof(ClaudeLight).Assembly.Location) ?? "", "VkMcp.exe");
        var s = $"\nClaude: {(on ? "I LIDHUR (" + string.Join(", ", p.Clients(DateTime.UtcNow)) + ")" : "I SHKËPUTUR")}";
        if (p.LastCall is { } l) s += $"\n  thirrja e fundit: {l.Tool} në {l.At.ToLocalTime():HH:mm:ss}";
        s += $"\n  ura: \\\\.\\pipe\\{McpCatalog.PipeName} · {(File.Exists(exe) ? exe : "VkMcp.exe mungon pranë pluginit")}";
        if (!on)
            s += "\n  Si lidhet:" +
                 $"\n    1. një herë, në PowerShell: & \"{exe}\" --install" +
                 "\n    2. mbyll plotësisht Claude Desktop (edhe te ikona pranë orës) dhe hape sërish" +
                 "\n    3. drita bëhet jeshile brenda pak sekondash" +
                 $"\n  Claude Code: claude mcp add {McpCatalog.ServerName} -s user -- \"{exe}\"";
        return s + "\n";
    }
}
