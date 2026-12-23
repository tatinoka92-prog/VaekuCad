using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Autodesk.AutoCAD.Windows;
using Vk.Core;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Drawing;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Cad;

/// <summary>
/// Paleta "VAEKU – Armimi live": hapet kur klikon një element (kolonë, tra, mur, soletë, themel) në plan ose në fletë.
/// Majtas fushat (Ø, numri, hapi i stafave…), djathtas prerja e elementit me armimin aktual; poshtë kontrollet KALON / NUK KALON.
/// Çdo ndryshim rillogaritet menjëherë në një kopje të projektit; "Zbato" e shkruan te vk_manual.json dhe rivizaton fletët.
/// </summary>
public static class EditorPalette
{
    static PaletteSet? _ps;
    static EditorView? _view;

    /// <summary>Thirret kur projektuesi shtyp "Zbato dhe rivizato" (kategoria e elementit).</summary>
    public static Action<EditSession>? OnCommit { get => EditorView.DefaultCommit; set => EditorView.DefaultCommit = value; }
    public static Action<EditSession>? OnReset { get => EditorView.DefaultReset; set => EditorView.DefaultReset = value; }

    public static bool Visible => _ps?.Visible == true;

    public static void Show(EditSession s)
    {
        if (_ps is null)
        {
            _ps = new PaletteSet("VAEKU – Armimi live", new Guid("2f7d0c61-58a4-4b0e-9d3f-7c2e5a9b1e44"))
            {
                MinimumSize = new System.Drawing.Size(420, 500),
                Style = PaletteSetStyles.ShowCloseButton | PaletteSetStyles.ShowAutoHideButton | PaletteSetStyles.ShowPropertiesMenu,
                DockEnabled = DockSides.Left | DockSides.Right,
            };
            _view = new EditorView();
            _ps.AddVisual("Armimi", _view);
            _ps.Size = new System.Drawing.Size(560, 900);
            try { _ps.Dock = DockSides.Right; } catch { }
        }
        _view!.Bind(s);
        _ps.Visible = true;
    }
}
