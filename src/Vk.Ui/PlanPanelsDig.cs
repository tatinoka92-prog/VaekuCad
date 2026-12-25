using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Box = Vk.Core.Box;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Moduli "Gërmimi" (rreshti 17): gropa mbi plan (llogaritja dhe vizatimi në sfond) dhe paneli i saj: mënyrat e mbrojtjes, dheu, uji,
/// fqinji, përmasat, prerja, kontrolli, fazat dhe vëllimet. Modeli i strukturës nuk ndryshon; fletët K-GR dalin nga këtu.
/// </summary>
public sealed partial class PlanWindow
{
    // ================================================================= vizatimi në sfond

    readonly Dictionary<string, (Dig Src, DigDesign D)> _digs = new();
    int _digJob; bool _digWas; string _digCode = "";

    /// <summary>Fleta K-GR që i takon zgjedhjes: prerja e anës së zgjedhur, përndryshe plani i gropës.</summary>
    string DigKey(Dig? d) => d is null ? "" : _ed.SelSides.Count > 0 && _digs.TryGetValue(d.Id, out var x) && ReferenceEquals(x.Src, d) && DigSheet.Groups(x.D).FirstOrDefault(g => g.Parts.Any(p => p.I == _ed.SelSides[0])) is { } q ? $"{d.Name} {q.Letter}" : d.Name;

    void PickDig(string id, params int[] sides) { _ed.SelectDig(id, sides); RefreshRight(); _cv.InvalidateVisual(); if (_seg == "Fleta") Sheet(false); }

    /// <summary>Llogarit dhe vizaton gropat e katit; paneli rifreskohet kur vlerat janë gati.</summary>
    async void RedrawDig()
    {
        int job = ++_digJob; bool on = _ed.DigsShown;
        if (on != _digWas) { _digWas = on; Redraw(false); }                 // kuotat e jashtme të planit i lënë vendin gropës
        if (!on) { _cv.ShowDigs(null, null); return; }
        _jobs++; Busy();
        try
        {
            var (live, r, l) = (_s.Live, _s.Rules.For(_s.Live.Info), _ed.Digs.ToList()); double w = _cv.MinW;
            var res = await Task.Run(() =>
            {
                var all = new List<Prim>(); var d = l.Select(g => (g, D: DigDesign.Of(live, g, r))).ToList(); foreach (var x in d) all.AddRange(DigSheet.Plan(x.D, 100).Items);
                return (d, all, G: (DrawingGroup)SheetPainter.Build(all, w));
            });
            if (job != _digJob || _closed) return;
            _digs.Clear(); foreach (var (g, d) in res.d) _digs[g.Id] = (g, d);
            _cv.ShowDigs(res.all, res.G); if (_ed.OneDig is not null) RefreshRight();
        }
        catch (Exception ex) { VkLog.Write("PLANI-GROPA", ex); Say("GABIM te gropa: " + ex.GetBaseException().Message); }
        finally { _jobs--; Busy(); }
    }

    void DigsChanged() => Guard("GROPA", () => { RedrawDig(); FillChanges(); RefreshRight(); SaveState(); _cv.InvalidateVisual(); if (_seg == "Fleta") Sheet(true); Say(_ed.Message); });

    void DigsRow()
    {
        var c = new CheckBox { Content = "Gërmimi", IsChecked = _ed.DigsOn, Margin = new Thickness(0, 2, 12, 2), ToolTip = "Gropa dhe mbrojtja e saj te nëntokat dhe kati i tokës; fletët K-GR dalin gjithmonë" };
        AutomationProperties.SetAutomationId(c, "germimi"); c.Click += (_, _) => Guard("SHTRESAT", () => { _ed.DigsOn = c.IsChecked == true; RedrawDig(); RefreshRight(); _cv.InvalidateVisual(); }); _layersBox.Children.Add(c);
    }

    // ================================================================= gropa e re

    void NewDigPanel(Action<Action> set)
    {
        var c = Card("Si vizatohet");
        c.Children.Add(Line(new[] { (DigForm.Raft, "rreth radierit", "gropaRadier"), (DigForm.Rect, "drejtkëndësh", "gropaDrejt"), (DigForm.Poly, "polilinjë", "gropaPoli") }.Select(f => (UIElement)Id(Radio(f.Item2, _ed.DigForm == f.Item1, () => Guard("GROPA", () => { _ed.DigForm = f.Item1; RefreshRight(); _cv.Focus(); }), "gropaForma"), f.Item3)).ToArray()));
        double sp = _ed.DigSpace > 0 ? _ed.DigSpace : _s.Rules.DigSpace;
        c.Children.Add(Ui.Row("Vendi i punës", Line(Num0("gropaPuna", sp, v => set(() => _ed.DigSpace = v), 200, 10000), Unit("cm mes themelit dhe mbrojtjes")), null, 96));
        if (_ed.DigForm == DigForm.Raft)
        {
            c.Children.Add(Wrap("Kontura, thellësia dhe vendi i punës dalin vetë nga radieri ose themelet; pastaj lëvizen me maus.", Ui.Sub, 11));
            var go = Id(Ui.Flat("Krijo gropën", primary: true), "gropaKrijo"); go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = new Thickness(0, 6, 0, 2); go.Click += (_, _) => Guard("GROPA", () => { _ed.AddDig(); ToolsRow(); RefreshRight(); _cv.Focus(); }); c.Children.Add(go);
        }
        else
        {
            c.Children.Add(Ui.Row("Vija është", Line(Id(Radio("faqja e gropës", !_ed.DigByBase, () => set(() => _ed.DigByBase = false), "gropaVija"), "gropaFaqja"), Id(Radio("kontura e themelit", _ed.DigByBase, () => set(() => _ed.DigByBase = true), "gropaVija"), "gropaThemeli")), null, 96));
            if (_ed.DigForm == DigForm.Rect) c.Children.Add(Ui.Row("Këndi", Line(Deg("gropaKendi", _ed.RectAngle, v => set(() => _ed.RectAngle = v)), Unit("°"), GridAngles(a => set(() => _ed.RectAngle = a))), null, 96));
            c.Children.Add(Wrap(_ed.DigForm == DigForm.Rect ? "Dy cepa me maus, ose përmasat: 1800 Tab 1200 Enter." : "Kulmet me radhë; Enter ose klik te kulmi i parë e mbyll. Backspace heq kulmin e fundit.", Ui.Sub, 11));
        }
        var m = Card("Mbrojtja", _ed.DigNew is null ? "programi zgjedh" : DigSide.NameOf(_ed.DigNew.Value));
        m.Children.Add(Id(Radio("programi e zgjedh për çdo anë", _ed.DigNew is null, () => set(() => _ed.DigNew = null), "gropaMb"), "gropaVete"));
        m.Children.Add(Gallery(k => _ed.DigNew == k, null, (k, _) => set(() => _ed.DigNew = k), holds: false));
        m.Children.Add(Wrap("Pastaj kliko një anë në plan për t’i dhënë mbrojtje tjetër.", Ui.Sub, 11));
    }

    // ================================================================= mënyrat

    static readonly (DigKind Kind, string Name)[] DigKinds =
    {
        (DigKind.Slope, "Shpat i lirë"), (DigKind.Berms, "Me berma"), (DigKind.Berlin, "Berlinez"), (DigKind.Secant, "Të kafshuara"), (DigKind.Tangent, "Tangjente"), (DigKind.Spaced, "Me hapësirë"), (DigKind.TwoRows, "Dy rreshta"),
        (DigKind.Diaphragm, "Diafragmë"), (DigKind.SheetPile, "Palankola"), (DigKind.Nails, "Gozhdim toke"), (DigKind.Micropiles, "Mikropilota"), (DigKind.Jet, "Jet grouting"), (DigKind.Panels, "Me parcela"),
    };
    static readonly (DigHold Hold, string Name)[] DigHolds = { (DigHold.None, "Konsol"), (DigHold.Anchors, "Ankera"), (DigHold.Struts, "Puntela"), (DigHold.Slabs, "Top-down") };

    /// <summary>Kutitë e mënyrave: ikona, emri dhe pse shkon ose jo me vendin; e zgjedhura me të kuqe.</summary>
    WrapPanel Gallery(Func<DigKind, bool> on, IReadOnlyList<(DigKind Kind, bool Ok, string Why)>? why, Action<DigKind, DigHold?> go, bool holds)
    {
        var g = new WrapPanel { Margin = new Thickness(-2, 2, -2, 2) };
        foreach (var (k, name) in DigKinds)
        {
            var y = why?.FirstOrDefault(x => x.Kind == k); bool sel = on(k), no = y is { Ok: false };
            g.Children.Add(Tile(PlanIcons.Dig(k.ToString()), name, y?.Why ?? "", sel, no, "gropa" + k, () => go(k, null)));
        }
        return g;
    }

    Button Tile(UIElement icon, string name, string sub, bool on, bool no, string id, Action go)
    {
        var s = new StackPanel { Width = 73 }; s.Children.Add(icon);
        s.Children.Add(new TextBlock { Text = name, FontSize = 11, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Ui.B(on ? Ui.Red : no ? Ui.Sub : Ui.Ink), TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 2, 0, 0) });
        if (sub.Length > 0) s.Children.Add(new TextBlock { Text = sub, FontSize = 9.5, Foreground = Ui.B(no ? Ui.Red : Ui.Green), TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var b = new Button { Content = s, Padding = new Thickness(1, 4, 1, 4), Margin = new Thickness(on ? 1.5 : 2), Background = Ui.B(on ? Ui.RedSoft : Colors.White), BorderBrush = Ui.B(on ? Ui.Red : Ui.Line), BorderThickness = new Thickness(on ? 1.5 : 1), Cursor = Cursors.Hand, ToolTip = sub.Length > 0 ? $"{name}: {sub}" : name, Focusable = false };
        AutomationProperties.SetAutomationId(b, id); AutomationProperties.SetName(b, name); b.Click += (_, _) => Guard("GROPA", go); return b;
    }

    // ================================================================= gropa e zgjedhur

    bool _digSoilOpen;

    void DigPanel(Dig d)
    {
        var sides = _ed.SelSides.Count > 0 ? _ed.SelSides.OrderBy(i => i).ToList() : Enumerable.Range(0, d.P.Count).ToList(); bool whole = sides.Count == d.P.Count, one = sides.Count == 1;
        string who = whole ? "gjithë gropa" : one ? $"ana {sides[0] + 1}" : $"anët {Num.Runs(sides.Select(i => i + 1))}"; var s = d.Sides[sides[0]];
        var now = _digs.TryGetValue(d.Id, out var x) && ReferenceEquals(x.Src, d) ? x.D : null;
        var part = now is null ? null : sides.Select(i => now.Parts[i]).OrderBy(p => p.Ok).ThenByDescending(p => p.Length).First();
        _rightHead.Children.Add(Line(Ui.T(d.Name, 16, true), Ui.T($"{Num.F(d.Area / 1e6, "0")} m² · {Num.F(d.H / 1000, "0.00")} m · {d.P.Count} anë · {who}", 12, false, Ui.Sub, new Thickness(10, 3, 0, 0))));
        void Fresh(Func<bool> f) => Guard("GROPA", () => { if (!f()) { Say(_ed.Message); RefreshRight(); } _cv.Focus(); });

        // ---- mënyra
        var c = Card("Mënyra e mbrojtjes", who); bool same = sides.All(i => d.Sides[i].Kind == s.Kind); var why = DigDesign.Suggest(d, one ? sides[0] : sides.MaxBy(i => d.Sides[i].HasNear ? 1e6 - d.Sides[i].Near : 0));
        if (!whole) c.Children.Add(Link("← gjithë gropa", "gropaGjithe", () => PickDig(d.Id)));
        c.Children.Add(Gallery(k => same && s.Kind == k, why, (k, h) => Fresh(() => _ed.SetSide(k, h)), true));
        if (sides.Any(i => d.Sides[i].CanHold))
        {
            bool sameHold = sides.All(i => d.Sides[i].Held == s.Held); var row = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) }; row.Children.Add(Ui.T("Mbahet", 12, false, Ui.Sub, new Thickness(0, 3, 10, 0)));
            row.Children.Add(Id(Radio("vetë", sameHold && s.Held is null, () => Fresh(() => _ed.EditSides(q => { q.Held = null; q.Auto = true; }, "mbështetja vetë")), "gropaMbahet"), "gropaMbVete"));
            foreach (var (h, n) in DigHolds) row.Children.Add(Id(Radio(n.ToLowerInvariant(), sameHold && s.Held == h, () => Fresh(() => _ed.EditSides(q => { if (!q.CanHold) return; q.Held = h; q.Auto = true; }, DigSide.NameOf(h))), "gropaMbahet"), "gropaMb" + h));
            c.Children.Add(row);
        }
        var solve = Id(Ui.Flat("Zgjidhi vetë"), "gropaZgjidh"); solve.ToolTip = "Mënyra dhe përmasat që shkojnë me ujin, fqinjin dhe thellësinë"; solve.HorizontalAlignment = HorizontalAlignment.Left; solve.Margin = new Thickness(0, 6, 0, 0); solve.Click += (_, _) => Fresh(() => _ed.SolveSides(true)); c.Children.Add(solve);

        // ---- prerja dhe përmasat
        if (part is null) { Card("Prerja").Children.Add(Ui.T("duke llogaritur…", 12, false, Ui.Sub)); }
        else
        {
            var v = Card("Prerja", $"ana {part.I + 1}"); v.Children.Add(Wrap(Cap(part.Label), null, 12)); var pic = SectionPicture(now!, part); if (pic is not null) v.Children.Add(pic);
            v.Children.Add(Link("Hape të madhe, me presionet dhe momentin", "gropaPrerja", () => SectionWindow(now!, part)));
            SizesCard(d, part, one || same, Fresh);
        }

        // ---- gropa
        var gr = Card("Gropa", d.FromRaft ? "sipas radierit" : "me dorë");
        gr.Children.Add(Ui.Row("Thellësia", Line(Met("gropaThellesia", d.H, v => Fresh(() => _ed.EditDig(q => q.Bottom = q.Ground - v, $"thellësia {Num.F(v / 1000, "0.00")} m")), 500, 30000), Unit("m"), Unit($"fundi {Num.Level(d.Bottom)}")), null, 96));
        gr.Children.Add(Ui.Row("Kuota e tokës", Line(Met("gropaToka", d.Ground, v => Fresh(() => _ed.EditDig(q => { q.Ground = v; }, $"toka {Num.Level(v)}")), -50000, 50000), Unit("m")), null, 96));
        double? room = d.Room(_s.Live);
        if (d.FromRaft) gr.Children.Add(Ui.Row("Vendi i punës", Line(Num0("gropaVendi", d.Space, v => Fresh(() => _ed.EditDig(q => { q.Space = v; if (Dig.AroundRaft(_s.Live, _s.Rules, v) is { } n) q.Reshape(n.P); }, $"vendi i punës {Cm(v)} cm")), 200, 10000), Unit("cm")), null, 96));
        if (room is { } rm && rm < Math.Min(d.Space, 600) - 5) gr.Children.Add(Wrap(rm < 0 ? $"Themeli del {Cm(-rm)} cm jashtë gropës." : $"Më i ngushti: {Cm(rm)} cm mes themelit dhe mbrojtjes.", rm < 300 ? Ui.Red : Ui.Orange, 11.5));
        var tools = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) }; void Tool1(string text, string id, Action go) { var b = Id(Ui.Flat(text), id); b.Padding = new Thickness(8, 3, 8, 3); b.Margin = new Thickness(0, 0, 6, 4); b.Click += (_, _) => Guard("GROPA", go); tools.Children.Add(b); }
        if (Dig.AroundRaft(_s.Live, _s.Rules, d.Space) is { } raft && (!d.FromRaft || Math.Abs(raft.Area - d.Area) > 1e4 || Math.Abs(raft.Bottom - d.Bottom) > 1)) Tool1("Sipas radierit", "gropaSipas", () => Fresh(_ed.DigToRaft));
        Tool1("Lëviz (M)", "gropaLeviz", () => { _ed.Start(PlanTool.Move); ToolsRow(); RefreshRight(); _cv.Focus(); }); Tool1("Fshi gropën", "gropaFshi", () => { _ed.DeleteDig(); RefreshRight(); _cv.Focus(); }); gr.Children.Add(tools);

        // ---- toka dhe rrethina
        SoilCard(d, sides, who, Fresh);

        // ---- kontrolli, fazat, vëllimet
        if (part is null) return;
        var k1 = Card("Kontrolli", $"ana {part.I + 1}");
        foreach (var ck in part.Checks) k1.Children.Add(CheckRow(ck));
        if (now!.Parts.Where(p => !p.Ok && p.I != part.I).Select(p => p.I).ToList() is { Count: > 0 } bad) k1.Children.Add(Link($"Nuk kalojnë edhe anët {Num.Runs(bad.Select(i => i + 1))}", "gropaTeTjera", () => PickDig(d.Id, bad[0])));
        var ph = Card("Fazat e punës"); int no = 1; foreach (var f in part.Phases) ph.Children.Add(Wrap($"{no++}. {f.Title}: {f.Text}", null, 11.5));
        var q1 = Card("Vëllimet", "gjithë gropa"); foreach (var q in now.Qty) q1.Children.Add(Ui.Row(q.Name, Ui.T($"{Num.F(q.Value, q.Value < 10 ? "0.0" : "0")} {q.Unit}", 12, true), null, 170));
        q1.Children.Add(Wrap("Vlerat e dheut janë të zakonshme për fazën e parë: vendos ato të raportit gjeologjik.", Ui.Sub, 11));
        var sh = Card("Fletët K-GR", "dalin edhe te eksporti"); sh.Children.Add(Link("Plani i gërmimit me tabelat", "gropaFletaPlani", () => { PickDig(d.Id); Segment("Fleta"); }));
        foreach (var g in DigSheet.Groups(now)) sh.Children.Add(Link($"Prerja {g.Letter}-{g.Letter} · {(g.Parts.Count == 1 ? "ana" : "anët")} {g.Sides} · {DigSide.NameOf(g.Main.Side.Kind)}", "gropaFleta" + g.Letter, () => { PickDig(d.Id, g.Main.I); Segment("Fleta"); }));
    }

    Button Link(string text, string id, Action go)
    {
        var b = new Button { Content = text, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.B(Blue), Padding = new Thickness(0, 2, 0, 2), HorizontalAlignment = HorizontalAlignment.Left, Cursor = Cursors.Hand, FontSize = 11.5, Focusable = false };
        AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Guard("GROPA", go); return b;
    }

    static UIElement CheckRow(DigCheck k)
    {
        var g = new Grid { Margin = new Thickness(0, 1, 0, 1), ToolTip = k.Fix.Length > 0 ? k.Fix : null }; foreach (var w in new[] { new GridLength(18), new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        var col = k.Ok == true ? Ui.Green : k.Ok == false ? Ui.Red : Ui.Orange; void Put(UIElement e, int c) { Grid.SetColumn(e, c); g.Children.Add(e); }
        Put(Ui.T(k.Ok == true ? "✓" : k.Ok == false ? "✗" : "!", 12, true, col), 0); Put(new TextBlock { Text = k.Name, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis }, 1); Put(Line(Ui.T(k.Value, 12, true, k.Ok == false ? Ui.Red : Ui.Ink), Ui.T(" " + k.Limit, 11.5, false, Ui.Sub)), 2);
        if (k.Ok == true || k.Fix.Length == 0) return g; var s = new StackPanel(); s.Children.Add(g); s.Children.Add(new TextBlock { Text = k.Fix, FontSize = 11, Foreground = Ui.B(col), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18, 0, 0, 3) }); return s;
    }

    /// <summary>Përmasat e mbrojtjes: programi i zgjedh dhe i ndryshon me thellësinë; një numër me dorë i mban siç janë.</summary>
    void SizesCard(Dig d, DigPart q, bool same, Action<Func<bool>> fresh)
    {
        if (!same) return; var s = q.Side; var c = Card("Përmasat", s.Auto ? "i zgjedh programi" : "me dorë");
        void Own(Action<DigSide> f, string t) => fresh(() => _ed.EditSides(x => { Keep(x, q); f(x); }, t, own: true));
        // vlerat e tanishme shkruhen te ana, që ndryshimi i njërës të mos i prekë të tjerat
        static void Keep(DigSide x, DigPart q) { if (!x.Auto) return; if (x.D <= 0) x.D = q.D; if (x.Step <= 0) x.Step = q.Step; if (x.Embedded && x.Len <= 0) x.Len = q.Wall * 1000; if (x.Hold is DigHold.Anchors or DigHold.Struts && x.Rows <= 0) x.Rows = q.Ties.Count; }
        void Num1(string label, string id, double v, Action<DigSide, double> set, double min, double max, string unit = "cm") => c.Children.Add(Ui.Row(label, Line(Num0(id, v, n => Own(x => set(x, n), $"{label.ToLowerInvariant()} {Cm(n)} cm"), min, max), Unit(unit)), null, 110));
        if (s.Piles || s.Kind is DigKind.Jet or DigKind.Micropiles) Num1("Diametri", "gropaD", q.D, (x, n) => x.D = n, 100, 2000);
        if (s.Kind is DigKind.Diaphragm or DigKind.Nails or DigKind.Panels) Num1("Trashësia", "gropaD", q.D, (x, n) => x.D = n, 80, 1500);
        if (s.Kind is not (DigKind.Slope or DigKind.Berms or DigKind.Diaphragm or DigKind.SheetPile)) Num1("Hapi", "gropaHapi", q.Step, (x, n) => x.Step = n, 100, 5000);
        if (s.Embedded) c.Children.Add(Ui.Row("Gjatësia", Line(Met("gropaL", q.Wall * 1000, n => Own(x => x.Len = n, $"L {Num.F(n / 1000, "0.0")} m"), 1000, 60000), Unit("m"), Unit($"nën gropë {Num.F(q.Embed, "0.0")} m")), null, 110));
        if (s.Open) c.Children.Add(Ui.Row("Shpati 1 :", Line(Dbl("gropaShpati", q.Ratio, n => Own(x => x.Ratio = n, $"shpati 1 : {Num.F(n, "0.##")}"), 0.1, 5), Unit("(1 = 45°)")), null, 110));
        if (DigDesign.ProfilesOf(s.Kind) is { Count: > 0 } pr)
        {
            var cb = Ui.Combo(130); AutomationProperties.SetAutomationId(cb, "gropaProfili"); if (s.Kind is DigKind.Secant or DigKind.Tangent or DigKind.Spaced) cb.Items.Add("kafaz hekuri"); foreach (var n in pr) cb.Items.Add(n); cb.SelectedItem = q.Profile.Length > 0 ? q.Profile : cb.Items[0];
            cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is string n) Own(x => x.Profile = n == "kafaz hekuri" ? null : n, n); }; c.Children.Add(Ui.Row(s.Kind is DigKind.Micropiles or DigKind.Jet ? "Tubi" : s.Piles ? "Brenda" : "Profili", cb, null, 110));
        }
        if (s.Kind == DigKind.Secant) c.Children.Add(Ui.Row("Pa armim", Line(Id(Radio("1 mes dy me armim", q.Plain == 1, () => Own(x => x.Plain = 0, "1 pa armim"), "gropaPa"), "gropaPa1"), Id(Radio("2", q.Plain == 2, () => Own(x => x.Plain = 2, "2 pa armim"), "gropaPa"), "gropaPa2")), null, 110));
        if (s.Hold is DigHold.Anchors or DigHold.Struts)
        {
            c.Children.Add(Ui.Row(s.Hold == DigHold.Anchors ? "Radhë ankerash" : "Radhë puntelash", Line(Dbl("gropaRadhe", q.Ties.Count, n => Own(x => x.Rows = (int)Math.Round(n), $"{Math.Round(n)} radhë"), 1, 8), Unit("copë lartësisë")), null, 110));
            if (q.Ties.Count > 0) c.Children.Add(Ui.Row(s.Hold == DigHold.Anchors ? "Ankerat çdo" : "Puntelat çdo", Line(Num0("gropaCdo", q.Ties[0].Along * 1000, n => Own(x => x.Along = n, $"çdo {Cm(n)} cm"), 500, 10000), Unit("cm")), null, 110));
        }
        if (q.Steel.Length > 0) c.Children.Add(Ui.Row("Hekuri", Ui.T(q.Steel, 12, true), null, 110));
        if (!s.Auto) c.Children.Add(Link("Le t’i zgjedhë programi", "gropaAuto", () => fresh(() => _ed.SolveSides(false))));
    }

    /// <summary>Metra, me presje ose pikë.</summary>
    TextBox Met(string id, double mm, Action<double> set, double min, double max) => Dbl(id, mm / 1000, v => set(Math.Round(v * 1000)), min / 1000, max / 1000);
    TextBox Dbl(string id, double v, Action<double> set, double min, double max)
    {
        string was = Num.F(v, "0.##"); var t = new TextBox { Text = was, Width = 58, Height = 24, TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(2, 0, 4, 0) }; AutomationProperties.SetAutomationId(t, id);
        void Go() { if (t.Text == was) return; if (!Read(t.Text, out var x) || x < min || x > max) { Say($"'{t.Text}': shkruaj nga {Num.F(min, "0.##")} deri {Num.F(max, "0.##")}"); t.Text = was; return; } was = t.Text; set(x); }
        t.LostKeyboardFocus += (_, _) => Guard("FUSHA", Go); t.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Guard("FUSHA", Go); _cv.Focus(); } }; t.GotKeyboardFocus += (_, _) => t.SelectAll(); return t;
    }

    void SoilCard(Dig d, List<int> sides, string who, Action<Func<bool>> fresh)
    {
        var c = Card("Dheu dhe uji", "gjithë gropa"); void Soil(int i, Action<DigLayer> f, string t) => fresh(() => _ed.EditDig(q => f(q.Soil[i]), t));
        for (int n = 0; n < d.Soil.Count; n++)
        {
            int i = n; var l = d.Soil[i]; var cb = Ui.Combo(138); AutomationProperties.SetAutomationId(cb, $"gropaDheu{i + 1}"); foreach (var x in DigSoil.All) cb.Items.Add(x.Name); cb.SelectedItem = DigSoil.Of(l.Soil).Name;
            cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is string name) Soil(i, q => { q.Soil = name; q.Gamma = q.Phi = q.C = q.E = null; }, name); };
            var row = Line(cb); void Add(UIElement e) => ((StackPanel)row).Children.Add(e);
            if (i < d.Soil.Count - 1) { Add(Unit(" ")); Add(Met($"gropaT{i + 1}", l.T, v => Soil(i, q => q.T = v, $"shtresa {i + 1}: {Num.F(v / 1000, "0.0")} m"), 100, 50000)); Add(Unit("m")); } else Add(Unit(d.Soil.Count > 1 ? "deri poshtë" : "gjithë thellësia"));
            if (d.Soil.Count > 1) { var no = Link("✕", $"gropaHiq{i + 1}", () => fresh(() => _ed.EditDig(q => q.Soil.RemoveAt(i), "shtresë më pak"))); no.ToolTip = "Hiq shtresën"; Add(no); }
            c.Children.Add(row); var v = l.Values;
            if (!_digSoilOpen) c.Children.Add(Ui.T($"γ {Num.F(v.Gamma, "0.#")} · φ′ {Num.F(v.Phi, "0.#")}° · c′ {Num.F(v.C, "0.#")} kPa · Eoed {Num.F(v.E / 1000, "0.#")} MPa{(l.Own ? " (raporti)" : "")}", 11, false, Ui.Sub, new Thickness(2, 0, 0, 5)));
            else c.Children.Add(new Border { Margin = new Thickness(0, 2, 0, 6), Child = Line(Unit("γ"), Dbl($"gropaG{i + 1}", v.Gamma, x => Soil(i, q => q.Gamma = x, "γ"), 9, 29), Unit("φ′"), Dbl($"gropaF{i + 1}", v.Phi, x => Soil(i, q => q.Phi = x, "φ′"), 6, 49), Unit("c′"), Dbl($"gropaC{i + 1}", v.C, x => Soil(i, q => q.C = x, "c′"), 0, 499), Unit("E"), Dbl($"gropaE{i + 1}", v.E / 1000, x => Soil(i, q => q.E = x * 1000, "Eoed"), 0.6, 2000)) });
        }
        var add = Link("+ Shtresë", "gropaShtrese", () => fresh(() => _ed.EditDig(q => q.Soil.Insert(q.Soil.Count - 1, new DigLayer { Soil = q.Soil.Count == 1 ? "mbushje" : "argjilë mesatare", T = q.Soil.Count == 1 ? 1500 : 3000 }), "shtresë e re")));
        var vals = Link(_digSoilOpen ? "Mbyll vlerat" : "Vlerat e raportit gjeologjik…", "gropaVlerat", () => { _digSoilOpen = !_digSoilOpen; RefreshRight(); }); vals.Margin = new Thickness(16, 0, 0, 0); c.Children.Add(Line(add, vals));
        c.Children.Add(Line(Check("Uji në thellësinë", "gropaUji", d.Water is not null, on => fresh(() => _ed.EditDig(q => q.Water = on ? q.Ground - Math.Round(q.H / 2 / 100) * 100 : null, on ? "me ujë" : "pa ujë"))),
            d.Water is { } w ? Line(Unit(" "), Met("gropaUjiZ", d.Ground - w, v => fresh(() => _ed.EditDig(q => q.Water = q.Ground - v, $"uji {Num.F(-v / 1000, "0.00")} m")), 0, 50000), Unit("m nga toka")) : new StackPanel()));

        var e = Card("Rrethina", who); var s = d.Sides[sides[0]]; void Side(Action<DigSide> f, string t) => fresh(() => _ed.EditSides(f, t));
        if (sides.Select(i => (d.Sides[i].Near, d.Sides[i].NearFloors, d.Sides[i].NearDepth, d.Sides[i].Load)).Distinct().Count() > 1) { e.Children.Add(Wrap("Anët kanë rrethinë të ndryshme: kliko një anë në plan për fqinjin dhe rrugën e saj.", Ui.Sub, 11.5)); return; }
        e.Children.Add(Ui.Row("Rruga, makineri", Line(Dbl("gropaRruga", s.Load, v => Side(q => q.Load = v, $"ngarkesa {Num.F(v, "0")} kN/m²"), 0, 200), Unit("kN/m²")), null, 110));
        e.Children.Add(Check("Ndërtesë fqinje", "gropaFqinji", s.HasNear, on => Side(q => q.Near = on ? 2000 : -1, on ? "fqinji 2.00 m" : "pa fqinj")));
        if (!s.HasNear) return;
        e.Children.Add(Ui.Row("Larg gropës", Line(Met("gropaLarg", s.Near, v => Side(q => q.Near = v, $"fqinji {Num.F(v / 1000, "0.00")} m"), 0, 100000), Unit("m"), Dbl("gropaKate", s.NearFloors, v => Side(q => q.NearFloors = (int)Math.Round(v), $"{Math.Round(v)} kate"), 1, 40), Unit("kate")), null, 110));
        e.Children.Add(Ui.Row("Themeli i tij", Line(Met("gropaThem", s.NearDepth, v => Side(q => q.NearDepth = v, $"themeli i fqinjit {Num.F(v / 1000, "0.00")} m"), 0, 20000), Unit("m nën tokë")), null, 110));
    }

    // ================================================================= prerja

    /// <summary>Prerja e vogël pa shkrime: dheu, muri, ankerat, uji dhe radieri.</summary>
    UIElement? SectionPicture(DigDesign d, DigPart q)
    {
        var dd = DigSheet.Section(d, q, 100, _s.Rules.For(_s.Live.Info), DigSheet.Raft(_s.Live, d.Dig), false); var b = Box.Empty; foreach (var h in dd.Items.OfType<Hatch>().Where(h => h.Layer == Layers.DigFill)) h.Extend(ref b); if (b.W < 1 || b.H < 1) return null;
        b = new Box(b.MinX, b.MinY, b.MaxX, b.MaxY + 5);
        var img = Picture(dd.Items.Where(p => p is not (Text or Dim)).ToList(), b, 340, 210); AutomationProperties.SetAutomationId(img, "gropaPamja"); img.Cursor = Cursors.Hand; img.MouseLeftButtonUp += (_, _) => Guard("GROPA", () => SectionWindow(d, q)); return img;
    }

    static Image Picture(IReadOnlyList<Prim> items, Box a, double w, double h)
    {
        double k = Math.Min(w / a.W, h / a.H); var g = new DrawingGroup { ClipGeometry = new RectangleGeometry(new Rect(0, 0, a.W * k, a.H * k)) };
        g.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, a.W * k, a.H * k))));
        var i = new DrawingGroup { Transform = new MatrixTransform(k, 0, 0, k, -a.MinX * k, a.MaxY * k) }; i.Children.Add(SheetPainter.Build(items, 0.9 / k)); g.Children.Add(i); g.Freeze();
        return new Image { Source = new DrawingImage(g), Width = a.W * k, Height = a.H * k, Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 2) };
    }

    void SectionWindow(DigDesign d, DigPart q)
    {
        var dd = DigSheet.Section(d, q, 100, _s.Rules.For(_s.Live.Info), DigSheet.Raft(_s.Live, d.Dig), true); var b = dd.Extents; b = new Box(b.MinX - 4, b.MinY - 4, b.MaxX + 4, b.MaxY + 4);
        var im = Picture(dd.Items, b, 1160, 640); im.Margin = new Thickness(12); im.HorizontalAlignment = HorizontalAlignment.Center;
        var w = new Window { Title = $"{d.Dig.Name}, ana {q.I + 1}: {q.Label}", Owner = this, Content = new ScrollViewer { Content = im, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, Background = Brushes.White, SizeToContent = SizeToContent.WidthAndHeight, MaxWidth = 1300, MaxHeight = 860, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); }; w.ShowDialog();
    }

    /// <summary>Asgjë e zgjedhur: gropat e këtij kati.</summary>
    void DigsFloor()
    {
        var l = _ed.Digs.ToList(); if (l.Count == 0) return; var c = Card("Gërmimi", l.Count == 1 ? "1 gropë" : $"{l.Count} gropa");
        foreach (var d in l)
        {
            var now = _digs.TryGetValue(d.Id, out var x) && ReferenceEquals(x.Src, d) ? x.D : null;
            c.Children.Add(RowOf(Row2(now is null ? Ui.Grey : now.Ok ? Ui.Green : Ui.Red, d.Name, $"{Num.F(d.Area / 1e6, "0")} m² · {Num.F(d.H / 1000, "0.00")} m", string.Join(", ", d.Sides.Select(s => DigSide.NameOf(s.Kind)).Distinct())), false, () => Guard("GROPA", () => PickDig(d.Id)), d.Name));
        }
    }
}
