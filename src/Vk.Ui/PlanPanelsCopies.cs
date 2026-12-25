using System.Windows;
using System.Windows.Controls;
using Vk.Core;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Paneli i djathtë: Pasqyro dhe Varg.</summary>
public sealed partial class PlanWindow
{
    void MirrorCard()
    {
        void Again(Action f) { f(); _ed.Move(_ed.Cursor, 0.001); RefreshRight(); }
        void Go(Func<bool> f) => Guard("PASQYRO", () => { f(); ToolsRow(); RefreshRight(); _cv.Focus(); });
        var c = Card("Pasqyro (P)", _ed.Base is null ? "zgjidh boshtin" : "pika e dytë");
        c.Children.Add(Ui.Row("Origjinali", Chips(("mbetet", "pasqyroMban", _ed.MirrorKeep, () => Again(() => _ed.MirrorKeep = true)), ("hiqet", "pasqyroHiq", !_ed.MirrorKeep, () => Again(() => _ed.MirrorKeep = false))), null, LabelW));
        c.Children.Add(Hint("Boshti: kliko dy pika në plan, ose një pikë dhe shkruaj këndin. Me një klik, sipas aksit:"));
        var grids = _s.Live.Grids.Where(g => g.C is null && (g.Tower.Length == 0 || _level.Tower.Length == 0 || g.Tower == _level.Tower)).ToList();
        if (grids.Count > 0) c.Children.Add(Chips(grids.Take(40).Select((g, i) => (g.Name, $"pasqyroAksi{i}", false, (Action)(() => Go(() => _ed.MirrorBy(g))))).ToArray()));
        if (_ed.Base is not null || !_ed.MirrorKeep)
            c.Children.Add(Ui.Row(_ed.Base is not null ? "Nga pika" : "Në vend", Chips(("↔ majtas–djathtas", "pasqyroMD", false, () => Go(() => _ed.MirrorAxis(true))), ("↕ lart–poshtë", "pasqyroLP", false, () => Go(() => _ed.MirrorAxis(false)))), null, LabelW));
        c.Children.Add(Hint(_ed.MirrorKeep ? "Kolona mbi bosht nuk dyfishohet. Elementet e reja marrin forca pasi t'i dërgosh te MIDAS." : "Themeli e ndjek kolonën e tij."));
    }

    void ArrayCard()
    {
        // ndryshimi i formës e nis mjetin nga e para: rreshti ka pikë bazë, rrethi qendër
        void Form(ArrayForm f) { _ed.ArrayForm = f; Tool(PlanTool.Array); }
        void Set(Action f) { f(); _ed.Move(_ed.Cursor, 0.001); RefreshRight(); }
        bool ring = _ed.ArrayForm == ArrayForm.Ring, grid = _ed.ArrayForm == ArrayForm.Grid; int n = _ed.ArrayCount;
        var c = Card("Varg (V)", n > 0 ? $"+{n} element{(n == 1 ? "" : "e")}" : "");
        c.Children.Add(Ui.Row("Forma", Chips(("Rresht", "vargRresht", !ring && !grid, () => Form(ArrayForm.Row)), ("Rrjetë", "vargRrjete", grid, () => Form(ArrayForm.Grid)), ("Në rreth", "vargRreth", ring, () => Form(ArrayForm.Ring))), null, LabelW));
        c.Children.Add(Ui.Row(grid ? "Në rresht" : "Sa gjithsej", Line(Count("vargN", _ed.ArrayN, v => Set(() => _ed.ArrayN = v)), Unit("copë, bashkë me origjinalin")), null, LabelW));
        if (grid) { c.Children.Add(Ui.Row("Rreshta", Line(Count("vargM", _ed.ArrayM, v => Set(() => _ed.ArrayM = v)), Unit("copë")), null, LabelW)); c.Children.Add(Ui.Row("Mes rreshtave", Line(Num0("vargRreshti", _ed.ArrayRow, v => Set(() => _ed.ArrayRow = v), -1e5, 1e5), Unit("cm (− = nga ana tjetër)")), null, LabelW)); }
        if (ring) c.Children.Add(Ui.Row("Këndi gjithsej", Line(Num0("vargKendi", _ed.ArrayDeg * 10, v => Set(() => _ed.ArrayDeg = v / 10), -3600, 3600, null, "gradë"), Unit("° (360 = rreth i plotë)")), null, LabelW));
        else c.Children.Add(Ui.Row("Distanca është", Chips(("hapi", "vargHapi", !_ed.ArrayTotal, () => Set(() => _ed.ArrayTotal = false)), ("gjithsej", "vargGjithsej", _ed.ArrayTotal, () => Set(() => _ed.ArrayTotal = true))), null, LabelW));
        c.Children.Add(Hint(ring ? "Kliko qendrën e rrethit: kopjet rrotullohen rreth saj." : _ed.ArrayTotal ? "Kliko vendin e të fundit, ose shkruaj largësinë në cm dhe Enter." : "Kliko vendin e të dytit, ose shkruaj hapin në cm dhe Enter."));
    }

    /// <summary>Fushë për një numër të plotë.</summary>
    TextBox Count(string id, int now, Action<int> set) => Num0(id, now * 10, v => set((int)Math.Round(v / 10)), 10, 2000, null, "një numër");
}
