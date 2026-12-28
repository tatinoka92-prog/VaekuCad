using System.Windows.Controls;
using Vk.Core;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Pishina: format majtas, faqja që klikohet sipër planit, thellësia dhe trashësitë djathtas. Pas vendosjes klikimi mbi fundin e zgjedh të
/// gjithën, dhe po këto fusha e ndryshojnë; hapja në soletë e ndjek. Hekurin e nxjerr fleta K-PI.
/// </summary>
public sealed partial class PlanWindow
{
    static readonly (PoolForm Form, string Icon, string Name, string Id, string Tip)[] PoolForms =
    {
        (PoolForm.Rect, "g-pis-drejt", "Me dy cepa", "pishinaKatror", "Dy cepa, ose përmasat e ujit: 800 Tab 400 Enter"), (PoolForm.Circle, "g-pis-rreth", "Rrethore", "pishinaRreth", "Qendra dhe rrezja e ujit"),
        (PoolForm.Poly, "g-pis-l", "Me polilinjë", "pishinaPoli", "Kulmet me radhë; Tab bën brinjën tjetër hark, Enter e mbyll"),
    };
    static readonly double[] MyPools = { 120, 150, 180, 210 };

    /// <summary>Ndez mjetin; buza e pishinës është në kuotën e katit, ndaj nga plani i themelit hapet kati sipër tij.</summary>
    void Pool()
    {
        if (_cv.NotesMode) NotesMode(false); if (_seg != "Plani") Segment("Plani"); var lv = _s.Live.LevelsOf(_level.Tower);
        if (lv.Count > 1 && lv[0].Id == _level.Id && _ed.Lv.Els.Any(e => e.Cat == Cat.Foundation)) { var up = _s.Home(lv[1]); OpenLevel(up, false); Say($"Pishina vizatohet te plani i buzës së saj: {up.Name} ({Num.Level(up.Elev)})."); }
        Tool(PlanTool.Pool);
    }

    void PoolGallery(ref string title, ref string sizesTitle, Action<string, string, string?, bool, Action, string> add, Action<string, bool, Action> size, Action<(string, string, string, bool, Action, string)> key)
    {
        title = "FORMAT E PISHINAVE"; foreach (var (f, icon, n, id, tip) in PoolForms) add(icon, n, id, _ed.PoolForm == f, () => _ed.PoolForm = f, tip);
        key(("k-pishine", "Faqja e ujit → pishinë", "Fundi, muret dhe hapja\nnë soletë dalin vetë.", _ed.PoolForm == PoolForm.Rect, () => _ed.PoolForm = PoolForm.Rect, "pishinaKarta"));
        sizesTitle = "THELLËSITË E MIA"; foreach (double h in MyPools) size($"{h:0} cm", Same(_ed.PoolNew.Deep, h * 10), () => { _ed.PoolNew = _ed.PoolNew.To(h * 10); _ed.Move(_ed.Cursor, 0.001); });
    }

    void PoolModes(Action<string, string?, bool, string, Action> m)
    {
        m("Faqja e ujit", "pishinaUji", _ed.PoolFace == PoolFace.Water, "Klikohet pishina e pastër: përmasat e ujit", () => _ed.PoolFace = PoolFace.Water);
        m("Faqja e jashtme", "pishinaJashte", _ed.PoolFace == PoolFace.Outer, "Klikohet faqja e jashtme e murit", () => _ed.PoolFace = PoolFace.Outer);
    }

    void PoolPanel(Action<Action> set)
    {
        var s = _ed.PoolNew; void New(PoolSpec x) => set(() => _ed.PoolNew = x); var c = Card("Pishina", _ed.PoolFace == PoolFace.Water ? "përmasat e ujit" : "përmasat e jashtme");
        if (_ed.PoolForm == PoolForm.Rect) c.Children.Add(Ui.Row("Këndi", Line(Deg("pishinaKendi", _ed.RectAngle, v => set(() => _ed.RectAngle = v)), Unit("°"), GridAngles(a => set(() => _ed.RectAngle = a))), null, LabelW));
        if (_ed.PoolForm == PoolForm.Poly) c.Children.Add(Ui.Row("Brinja tjetër", Chips(("Vijë", "pishinaVije", !_ed.ArcNext, () => set(() => _ed.ArcNext = false)), ("Hark", "pishinaHark", _ed.ArcNext, () => set(() => _ed.ArcNext = true))), null, LabelW));
        PoolFields(c, s, New); c.Children.Add(Check("hapja në soletën e katit krijohet vetë", "pishinaHapja", s.Cut, v => New(_ed.PoolNew with { Cut = v })));
        c.Children.Add(Hint(s.Cut ? "Hiqe shenjën për një depozitë uji nën soletë." : "Soleta kalon mbi të: depozitë uji."));
    }

    /// <summary>Thellësia, trashësitë, dalja dhe buza: të njëjtat fusha te pishina e re dhe te e zgjedhura.</summary>
    void PoolFields(StackPanel c, PoolSpec s, Action<PoolSpec> go)
    {
        c.Children.Add(Ui.Row("Thellësia", Line(Num0("pishinaThellesia", s.Deep, v => go(s.To(v)), 300, 6000), Unit("cm, nga buza")), null, LabelW));
        c.Children.Add(Ui.Row("Muri", Line(Num0("pishinaMuri", s.WallT, v => go(s with { WallT = v }), 150, 1000), Unit("cm")), null, LabelW));
        c.Children.Add(Ui.Row("Fundi", Line(Num0("pishinaFundi", s.T, v => go(s with { T = v }), 150, 1500), Unit("cm")), null, LabelW));
        c.Children.Add(Ui.Row("Dalja", Line(Num0("pishinaDalja", s.Out, v => go(s with { Out = v }), 0, 3000), Unit("cm e fundit jashtë murit")), null, LabelW));
        c.Children.Add(Ui.Row("Buza", Line(Num0("pishinaBuza", s.Drop, v => go(s with { Drop = v }), -2000, 2000), Unit("cm nën kuotën e katit")), null, LabelW));
    }

    (string Key, List<DrawCheck> C, List<DrawLink> K) _poolRows = ("", new(), new());

    /// <summary>Pishina e zgjedhur: përmasat e ujit, thellësia, trashësitë, dhe kontrollet e fletës K-PI.</summary>
    void PoolCard(PoolSel p)
    {
        if (p.Plan is not { } q) { Card("Pishina").Children.Add(Wrap("Muret nuk mbyllin një vaskë: zgjidh dhe ndrysho secilin veçmas.", Ui.Sub)); return; }
        void Edit(Func<PoolSpec, PoolSpec> f, (double, double)? size = null, double? r = null) => Guard("PISHINA", () => { if (!_ed.EditPool(f, size, r)) Say(_ed.Message); ToolsRow(); RefreshRight(); _cv.Focus(); });
        var c = Card("Pishina", $"{Num.F(q.Litres(_s.Rules.PoolFreeboard) / 1e9, "0")} m³ ujë · {Num.F(q.Volume(q.Spec) / 1e9, "0.0")} m³ beton");
        if (!p.Same) c.Children.Add(Wrap("Muret kanë trashësi, bazë ose majë të ndryshme: kliko përsëri mbi një pjesë dhe ndryshoje veçmas.", Ui.Sub));
        else
        {
            if (q.Size is { } s) c.Children.Add(Ui.Row("Uji", Line(Num0("pishinaLx", Math.Round(s.Lx), v => Edit(x => x, (v, s.Ly)), 1000, 100000), Unit("×"), Num0("pishinaLy", Math.Round(s.Ly), v => Edit(x => x, (s.Lx, v)), 1000, 100000), Unit("cm")), null, LabelW));
            else if (q.Radius is { } r) c.Children.Add(Ui.Row("Rrezja", Line(Num0("pishinaR", r, v => Edit(x => x, null, v), 800, 50000), Unit("cm e ujit")), null, LabelW));
            PoolFields(c, q.Spec, x => Edit(_ => x));
        }
        string key = $"{_s.Version}|{_level.Id}|{p.Slab.Id}"; if (_poolRows.Key != key) { var (ck, lk) = _ed.PoolState(); _poolRows = (key, ck, lk); }
        var k = Card("Kontrolli", _poolRows.C.Any(x => !x.Ok && !x.Soft) ? "nuk kalon" : _poolRows.C.Any(x => !x.Ok) ? "kalon, me vërejtje" : "kalon"); foreach (var x in _poolRows.C) k.Children.Add(CheckLine(x)); foreach (var x in _poolRows.K) k.Children.Add(Wrap(x.Text, x.Ok ? Ui.Sub : Ui.Red, 11.5));
    }
}
