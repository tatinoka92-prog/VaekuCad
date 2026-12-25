using System.Windows.Controls;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Rampa si te faqja "Rampë e re" e PDF-së: modelet majtas, çfarë klikohet sipër planit, gjerësia, katet, muret dhe kontrollet djathtas.
/// Kalimet, makinën dhe hekurin i nxjerr fleta K-RA; këtu del i njëjti rezultat përpara se të vendoset.
/// </summary>
public sealed partial class PlanWindow
{
    static readonly (RampForm Form, string Icon, string Name, string Id, string Tip)[] RampForms =
    {
        (RampForm.Line, "g-ram-drejt", "E drejtë", "rampaDrejt", "Ku nis dhe ku mbaron"), (RampForm.Corner, "g-ram-hark", "Me kthesë", "rampaKthese", "Ku nis, ku kthen dhe ku mbaron; harku del vetë"),
        (RampForm.Turn, "g-ram-kthese", "Kthesë 180°", "rampa180", "Ku nis, ku fillon kthesa dhe ana ku kthehet"), (RampForm.Spiral, "g-ram-spirale", "Spirale", "rampaSpirale", "Qendra dhe ku nis; këndi te paneli"),
        (RampForm.Poly, "g-ram-poli", "Disa kthesa", "rampaPoli", "Polilinjë: çdo kulm bëhet hark, Enter e mbaron"),
    };
    static readonly double[] MyRamps = { 300, 350, 400, 600 };

    /// <summary>Ndez mjetin; rampa vizatohet te plani i katit ku del, ndaj nga kati më i ulët hapet ai sipër.</summary>
    void Ramp()
    {
        if (_cv.NotesMode) NotesMode(false); if (_seg != "Plani") Segment("Plani");
        var lv = _s.Live.LevelsOf(_level.Tower); if (lv.Count > 1 && lv[0].Id == _level.Id) { var up = _s.Home(lv[1]); OpenLevel(up, false); Say($"Rampa vizatohet te plani ku del: {up.Name} ({Num.Level(up.Elev)})."); }
        Tool(PlanTool.Ramp);
    }

    string RampSub() => _ed.RampLevels is { } l ? $"{l.A.Name} → {l.B.Name}" : _level.Name;

    void RampGallery(ref string title, ref string sizesTitle, Action<string, string, string?, bool, Action, string> add, Action<string, bool, Action> size, Action<(string, string, string, bool, Action, string)> key)
    {
        title = "MODELET E RAMPAVE"; foreach (var (f, icon, n, id, tip) in RampForms) add(icon, n, id, _ed.RampForm == f, () => _ed.RampForm = f, tip);
        key(("k-rampe", "Vija e mesit → rampë", "Pjerrësia dhe kalimet\nllogariten vetë.", _ed.RampForm == RampForm.Corner, () => _ed.RampForm = RampForm.Corner, "rampaKarta"));
        sizesTitle = "GJERËSITË E MIA"; foreach (double w in MyRamps) size($"{w:0} cm", Same(_ed.RampNew.W, w * 10), () => { _ed.RampNew = _ed.RampNew with { W = w * 10 }; _ed.Move(_ed.Cursor, 0.001); });
    }

    void RampModes(Action<string, string?, bool, string, Action> m)
    {
        m("Vija e mesit", "rampaMesi", _ed.RampLine == RampLine.Mid, "Klikohet mesi i rampës", () => _ed.RampLine = RampLine.Mid);
        m("Skaji i majtë", "rampaMajtas", _ed.RampLine == RampLine.Left, "Klikohet skaji majtas, në drejtimin e vizatimit (p.sh. faqja e murit)", () => _ed.RampLine = RampLine.Left);
        m("Skaji i djathtë", "rampaDjathtas", _ed.RampLine == RampLine.Right, "Klikohet skaji djathtas, në drejtimin e vizatimit", () => _ed.RampLine = RampLine.Right);
    }

    void RampPanel(Action<Action> set)
    {
        var s = _ed.RampNew; void New(RampSpec x) => set(() => _ed.RampNew = x); var c = Card("Rampa", "Tab ndërron drejtimin");
        c.Children.Add(Ui.Row("Gjerësia", Line(Num0("rampaW", s.W, v => New(_ed.RampNew with { W = v }), 900, 12000), Unit("cm")), null, LabelW));
        c.Children.Add(Ui.Row("Trashësia", Line(Num0("rampaT", s.T, v => New(_ed.RampNew with { T = v }), 120, 600), Unit("cm")), null, LabelW));
        if (_ed.RampForm is not (RampForm.Line or RampForm.Spiral)) c.Children.Add(Ui.Row("Rrezja jashtë", Line(Num0("rampaR", s.R, v => New(_ed.RampNew with { R = v }), 1500, 40000), Unit("cm")), null, LabelW));
        if (_ed.RampForm == RampForm.Spiral)
        {
            c.Children.Add(Ui.Row("Këndi", Line(Deg("rampaKendi", Math.Abs(_ed.RampSweep), v => set(() => _ed.RampSweep = Math.Max(30, Math.Abs(v)) * Math.Sign(_ed.RampSweep))), Unit("°")), null, LabelW));
            c.Children.Add(Ui.Row("Kthehet", Chips(("Majtas", "rampaKmajtas", _ed.RampSweep > 0, () => set(() => _ed.RampSweep = Math.Abs(_ed.RampSweep))), ("Djathtas", "rampaKdjathtas", _ed.RampSweep < 0, () => set(() => _ed.RampSweep = -Math.Abs(_ed.RampSweep)))), null, LabelW));
        }
        if (_ed.RampLevels is { } l)
        {
            var all = _s.Live.LevelsOf(_level.Tower).OrderByDescending(x => x.Elev).Select(x => (x.Id, $"{x.Name}  {Num.Level(x.Elev)}")).ToList();
            c.Children.Add(Ui.Row("Nis nga", Pick("rampaNga", all, l.A.Id, k => set(() => _ed.SetRampLevels(k, k == l.B.Id ? l.A.Id : l.B.Id))), null, LabelW)); c.Children.Add(Ui.Row("Mbaron te", Pick("rampaTe", all, l.B.Id, k => set(() => _ed.SetRampLevels(k == l.A.Id ? l.B.Id : l.A.Id, k))), null, LabelW));
        }
        else c.Children.Add(Hint("Duhen të paktën dy kate: shtoji te \"Katet\"."));
        var w = Card("Muret anash"); w.Children.Add(Chips(("Në dy anët", "rampaDyAnet", s.Sides == RampSides.Both, () => New(_ed.RampNew with { Sides = RampSides.Both })), ("Vetëm jashtë", "rampaJashte", s.Sides == RampSides.Outer, () => New(_ed.RampNew with { Sides = RampSides.Outer })), ("Pa mure", "rampaPaMure", s.Sides == RampSides.None, () => New(_ed.RampNew with { Sides = RampSides.None }))));
        if (s.Sides != RampSides.None) w.Children.Add(Ui.Row("Trashësia", Line(Num0("rampaMuri", s.WallT, v => New(_ed.RampNew with { WallT = v }), 150, 800), Unit("cm")), null, LabelW));
        w.Children.Add(Check("hapja në soletën sipër krijohet vetë", "rampaHapja", s.Cut, v => New(_ed.RampNew with { Cut = v })));
        w.Children.Add(Hint("Ku ka tashmë një mur, ai e mban rampën dhe i riu nuk vihet."));
    }
}
