using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Vk.Core;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Paneli "Plani i arkitektit": hap DWG ose DXF si sfond, e vendos me pika, zgjedh shtresat dhe merr vija prej tij.</summary>
public sealed partial class PlanWindow
{
    bool _underBusy;

    /// <summary><paramref name="axes"/> = te projekti bosh akset merren menjëherë nga plani.</summary>
    async void OpenUnder(bool axes = false)
    {
        if (Host.ReadUnder is not { } read || _underBusy) return;
        try
        {
            _underBusy = true; Say("Po lexohet plani i arkitektit…"); var (d, text) = await read(this); if (d is null) { Say(text); return; }
            var ed = _ed; if (ed.Tool != PlanTool.Back) Tool(PlanTool.Back); ed.AddUnder(d); if (axes && ed.TakeAxes()) text = ed.Message; else if (ed.UnderPlaced > 0) text += $" U vendos vetë: {ed.UnderPlaced} akse përputhen."; else if (ed.Unders.Count() < 2) { ed.UnderMode = UnderMode.Point; text += " Vendose me një pikë."; }
            Session.KeepUnder(_s.Under, _s.Notes); if (ed.Lv.Els.Count == 0) _cv.FitUnder(); else _cv.Fit(); Say(text); RefreshRight(); _cv.Focus();
        }
        catch (Exception ex) { VkLog.Write("SFONDI", ex); Say("Plani nuk u hap: " + ex.Message); }
        finally { _underBusy = false; }
    }

    void UnderPanel()
    {
        var u = _ed.OneUnder; var d = u is null ? null : _ed.DrawingOf(u); _rightHead.Children.Add(Line(Ui.T("Plani i arkitektit", 17, true), Ui.T(_level.Name, 12.5, false, Ui.Sub, new Thickness(10, 4, 0, 0))));
        void Edit(Action<PlanUnder> f, string? merge = null) => Guard("SFONDI", () => { _ed.EditUnder(f, merge); RefreshRight(); });
        void Mode(UnderMode m) => Guard("SFONDI", () => { _ed.UnderMode = _ed.UnderMode == m ? UnderMode.None : m; RefreshRight(); _cv.Focus(); });

        var c = Card("Skedari", "DWG ose DXF"); var open = Ui.Flat(u is null ? "Hap planin…" : "Hap një tjetër…", primary: u is null); open.HorizontalAlignment = HorizontalAlignment.Left; open.Padding = new Thickness(12, 5, 12, 5); open.Margin = new Thickness(0, 2, 0, 6);
        AutomationProperties.SetAutomationId(open, "sfondiHap"); open.IsEnabled = Host.ReadUnder is not null; open.Click += (_, _) => OpenUnder();
        var all = _ed.Unders.ToList(); if (all.Count > 1) c.Children.Add(Chips(all.Select((x, i) => (_ed.DrawingOf(x)!.Name, $"sfondi{i + 1}", x.Id == u!.Id, (Action)(() => { _ed.OneUnder = x; RefreshRight(); }))).ToArray()));
        else if (d is not null) c.Children.Add(Ui.T(d.Name, 12.5, true, Ui.Ink, new Thickness(0, 0, 0, 6)));
        c.Children.Add(open);
        if (Host.ReadUnder is null) c.Children.Add(Hint("Te AutoCAD-i përdor XREF; ky mjet është te VAEKU struct."));
        if (u is null || d is null) { c.Children.Add(Hint("Plani i arkitektit duket gri nën planin tënd dhe nuk del te fletët. Mausi ngjitet te vijat e tij.")); return; }

        var del = Ui.Flat("Hiqe sfondin", outlineRed: true); del.HorizontalAlignment = HorizontalAlignment.Left; del.Margin = new Thickness(8, 2, 0, 6); del.Padding = new Thickness(12, 5, 12, 5); AutomationProperties.SetAutomationId(del, "sfondiHiq"); del.Click += (_, _) => Guard("SFONDI", () => { _ed.RemoveUnder(); RefreshRight(); _cv.Focus(); }); c.Children.Remove(open); c.Children.Add(Line(open, del));

        var v = Card("Vendosja"); UIElement B(string t, string id, UnderMode m, string tip) { var b = Id(Chip(t, _ed.UnderMode == m, () => Mode(m)), id); b.ToolTip = tip; return b; }
        var w = new WrapPanel(); w.Children.Add(B("Me 1 pikë", "sfondi1Pike", UnderMode.Point, "Kliko një pikë të sfondit, pastaj ku bie te struktura")); w.Children.Add(B("Me 2 pika", "sfondi2Pika", UnderMode.Two, "Edhe kthehet: dy pika të sfondit dhe vendet e tyre")); v.Children.Add(w);
        var found = _ed.AxesOf(u); if (found.Count > 1) w.Children.Add(Id(Chip("Sipas akseve", false, () => Guard("SFONDI", () => { bool ok = _ed.FitUnder(); Say(_ed.Message); if (ok) _cv.Fit(); RefreshRight(); _cv.Focus(); })), "sfondiAkset"));
        v.Children.Add(Check("me 2 pika ndryshon edhe madhësia", "sfondiMadhesia", _ed.UnderScale, x => _ed.UnderScale = x));
        double unit = d.Unit * u.Scale;
        v.Children.Add(Ui.Row("Njësia", Chips(new[] { ("mm", 1.0), ("cm", 10.0), ("m", 1000.0) }.Select(x => (x.Item1, "sfondi_" + x.Item1, Math.Abs(unit / x.Item2 - 1) < 1e-6, (Action)(() => Edit(y => y.Around(y.At, scale: x.Item2 / d.Unit))))).ToArray()), null, LabelW));
        if (d.Guessed) v.Children.Add(Hint("Skedari nuk e thotë njësinë: u mor nga madhësia e vizatimit."));
        var k = d.Bounds; v.Children.Add(Ui.Row("Madhësia", Ui.T($"{Num.F(k.W * u.Scale / 1000, "0.00")} × {Num.F(k.H * u.Scale / 1000, "0.00")} m", 12, true), null, LabelW));
        v.Children.Add(Ui.Row("Këndi", Line(Deg("sfondiKendi", u.Rot, x => Edit(y => y.Around(y.At, rot: x))), Unit("°")), null, LabelW));

        var m = Card("Merr prej tij"); bool blank = _s.Live.Elements.Count == 0; UIElement take = Id(Chip("Merr akset", false, () => Guard("SFONDI", () => { bool ok = _ed.TakeAxes(); Say(_ed.Message); if (ok) _cv.Fit(); RefreshRight(); _cv.Focus(); })), "sfondiMerrAkset");
        if (found.Count > 1) m.Children.Add(Ui.Row("Akset", Ui.T(string.Join(", ", PlanGrids.Families(new VkProject { Grids = UnderAxes.Named(found) }).Select(f => f.Names)), 12, true), null, LabelW));
        m.Children.Add(Line((blank && found.Count > 1 ? new[] { take } : Array.Empty<UIElement>()).Append(B("Merr kolonat", "sfondiKolonat", UnderMode.Columns, "Kliko një kolonë të sfondit: të gjitha konturet e mbyllura të asaj shtrese bëhen kolona")).Append(B("Merr muret", "sfondiMuret", UnderMode.Walls, "Dy vija paralele janë një mur: kliko një mur të sfondit dhe bëhet mur i strukturës me trashësinë e tij")).Append(B("Merr vijën", "sfondiMerr", UnderMode.Take, "Kliko një vijë të sfondit: bëhet vijë e planit, pastaj mur, tra, kolonë ose soletë")).ToArray()));
        if (_ed.UnderMode == UnderMode.Walls)
        {
            void W(Action f) => Guard("SFONDI", () => { f(); RefreshRight(); _cv.InvalidateVisual(); _cv.Focus(); });
            m.Children.Add(Ui.Row("Një klikim", Chips(new[] { ("ky mur", UnderScope.One), ("të lidhurit", UnderScope.Joined), ("shtresa", UnderScope.Layer) }.Select((x, i) => (x.Item1, $"sfondiSa{i + 1}", _ed.WallScope == x.Item2, (Action)(() => W(() => _ed.WallScope = x.Item2)))).ToArray()), null, LabelW));
            if (_ed.WallScope != UnderScope.One) m.Children.Add(Check("vetëm me të njëjtën trashësi", "sfondiNjesoj", _ed.WallSameT, x => _ed.WallSameT = x));
            m.Children.Add(Ui.Row("Bëhen", Chips(("mure", "sfondiMur", !_ed.WallsBasement, () => W(() => _ed.WallsBasement = false)), ("mure bazamenti", "sfondiBaz", _ed.WallsBasement, () => W(() => _ed.WallsBasement = true))), null, LabelW));
            m.Children.Add(Ui.Row("Trashësia", Line(Num0("sfondiT", _ed.WallTakeT, x => W(() => _ed.WallTakeT = x), 0, 1000), Unit("cm · 0 = si te plani")), null, LabelW));
            m.Children.Add(Check("ku muri ndërpritet deri 200 cm: derë", "sfondiDyer", _ed.WallDoorH > 0, x => W(() => _ed.WallDoorH = x ? 2200 : 0)));
            if (_ed.WallDoorH > 0) m.Children.Add(Ui.Row("Lartësia", Line(Num0("sfondiDeraH", _ed.WallDoorH, x => W(() => _ed.WallDoorH = x), 1500, 4000), Unit("cm")), null, LabelW));
        }
        else m.Children.Add(Hint("Vija e marrë mbetet e zgjedhur dhe paneli e kthen në element."));

        var s = Card("Pamja"); s.Children.Add(Check("duket", "sfondiDuket", !u.Hide, x => Edit(y => y.Hide = !x))); s.Children.Add(Check("mausi ngjitet te vijat e tij", "sfondiNgjit", !u.NoSnap, x => Edit(y => y.NoSnap = !x)));
        s.Children.Add(Check("në çdo kat", "sfondiKatet", u.All, x => Edit(y => { y.All = x; if (!x) y.Level = _level.Id; })));

        var n = d.Counts(); var ord = Enumerable.Range(0, d.Layers.Count).Where(i => n[i] > 0).OrderBy(i => d.Layers[i], StringComparer.OrdinalIgnoreCase).ToList(); int on = ord.Count(i => u.Off?.Contains(d.Layers[i]) != true);
        var l = Card("Shtresat", $"{on} nga {ord.Count}"); var r = new WrapPanel(); foreach (var (t, id, off) in new[] { ("Të gjitha", "sfondiTeGjitha", false), ("Asnjë", "sfondiAsnje", true) }) r.Children.Add(Id(Chip(t, false, () => Edit(y => y.Off = off ? d.Layers.ToList() : null)), id)); l.Children.Add(r);
        var list = new StackPanel(); foreach (int i in ord) { string name = d.Layers[i]; list.Children.Add(Check($"{name}  ({n[i]})", "shtresa_" + name, u.Off?.Contains(name) != true, x => Edit(y => { var o = y.Off ?? new(); if (x) o.Remove(name); else if (!o.Contains(name)) o.Add(name); y.Off = o.Count > 0 ? o : null; }))); }
        // rrota e mausit mbi një listë të shkurtër lëviz panelin, jo listën
        if (ord.Count <= 14) l.Children.Add(list); else l.Children.Add(new ScrollViewer { Content = list, MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
    }
}
