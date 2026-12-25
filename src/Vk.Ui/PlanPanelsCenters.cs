using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Qendra e masës dhe e ngurtësisë gjatë gjithë punës: llogaritet në sfond pas çdo ndryshimi dhe ndërsa një mur a kolonë lëviz me mausin,
/// pa dërguar gjë te MIDAS. Kutia mbi plan jep ex, ey dhe kufirin; paneli djathtas gjithë katet.
/// </summary>
public sealed partial class PlanWindow
{
    static readonly Color CenBad = Color.FromRgb(179, 38, 30);
    bool _cenOn = VkSettings.Load().Centers; Centers.Cache _cenCache = new();
    Centers? _cenBase, _cenTrial; VkProject? _cenLive, _cenTried; bool _cenBusy, _cenWait;
    readonly Border _cenFace = new() { Background = Brushes.White, BorderBrush = Ui.B(Edge), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(12, 8, 12, 9), IsHitTestVisible = false };
    readonly Grid _cenBox = new() { Margin = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed };

    /// <summary>Kutia rri mbi plan pa e penguar: klikimi kalon te plani poshtë saj dhe kutia zbehet kur mausi është aty.</summary>
    void CentersBox()
    {
        AutomationProperties.SetAutomationId(_cenBox, "qendratKutia"); _cenBox.Children.Add(_cenFace); _views.Children.Insert(_views.Children.IndexOf(_cv) + 1, _cenBox);
        var x = new Border { Child = Ui.T("✕", 11, false, Ui.Sub), Background = Brushes.Transparent, Padding = new Thickness(6, 5, 9, 5), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Cursor = Cursors.Hand, ToolTip = "Fshihi qendrat (kthehen te SHTRESAT, majtas)" };
        x.MouseLeftButtonDown += (_, e) => { e.Handled = true; Guard("QENDRAT", () => { KeepCenters(false); LayersRow(); }); }; _cenBox.Children.Add(x);
        _cv.MouseMove += (_, e) => { var p = e.GetPosition(_cenBox); _cenFace.Opacity = p.X > -4 && p.Y > -4 && p.X < _cenBox.ActualWidth + 4 && p.Y < _cenBox.ActualHeight + 4 ? 0.25 : 1; };
        _cv.MouseLeave += (_, _) => _cenFace.Opacity = 1;
    }

    void KeepCenters(bool on) { _cenOn = on; var s = VkSettings.Load(); s.Centers = on; s.Save(); if (on) NewCenters(false); ShowCenters(); RefreshRight(); }

    /// <summary>Çfarë duhet llogaritur tani: modeli i vendosur, pastaj ai me ndryshimin nën maus. Vetëm i fundit vlen.</summary>
    async void LiveCenters()
    {
        if (_closed || !_cenOn) return;
        var trial = _ed.Trial; if (trial is null && _cenTrial is not null) { _cenTrial = null; _cenTried = null; ShowCenters(); }
        if (_cenBusy) { _cenWait = true; return; }
        bool isTrial = ReferenceEquals(_cenLive, _s.Live) && _cenBase is not null; var p = isTrial ? trial : _s.Live;
        if (p is null || isTrial && ReferenceEquals(p, _cenTried)) return;
        _cenBusy = true; _cenWait = false;
        try
        {
            var (r, cache, s) = (_s.Rules, _cenCache, _s); var c = await Task.Run(() => Centers.Of(p, r, cache));
            if (_closed || s != _s) return;
            if (isTrial) { _cenTried = p; if (_ed.Trial is not null) { _cenTrial = c; ShowCenters(); } }
            else { _cenLive = p; _cenBase = c; _cenTrial = null; _cenTried = null; ShowCenters(); if (_centersCard) RefreshRight(); }
        }
        catch (Exception ex) { VkLog.Write("QENDRAT", ex); if (isTrial) _cenTried = p; else { _cenLive = p; _cenBase = new Centers(); ShowCenters(); } }
        finally { _cenBusy = false; if (_cenWait || !ReferenceEquals(_cenLive, _s.Live)) LiveCenters(); }
    }

    /// <summary>Rregullat ose projekti ndryshuan: gjithçka nga fillimi.</summary>
    void NewCenters(bool all) { if (all) { _cenCache = new(); _cenBase = null; } _cenLive = null; _cenTried = null; _cenTrial = null; if (all) ShowCenters(); LiveCenters(); }

    void CentersRow()
    {
        var c = new CheckBox { Content = "Qendrat CM · CR", IsChecked = _cenOn, Margin = new Thickness(0, 2, 12, 2), ToolTip = "Qendra e masës (blu) dhe qendra e ngurtësisë (e kuqe) e katit, gjatë gjithë punës; vetëm në ekran" };
        AutomationProperties.SetAutomationId(c, "qendrat");
        c.Click += (_, _) => Guard("QENDRAT", () => KeepCenters(c.IsChecked == true));
        _layersBox.Children.Add(c);
    }

    static string Lim(double mm) => Num.F(FloorCenter.Limit * mm / 10, "0");
    static string M1(double mm) => Num.F(mm / 1000, "0.0");
    static string PctC(double v) => Num.F(v * 100, "0.00");
    static string CmE(double mm) => Num.F(Math.Round(Math.Abs(mm) / 10), "0");

    void ShowCenters()
    {
        var now = _cenOn ? _cenTrial ?? _cenBase : null; var l = now?.For(_level) ?? Array.Empty<FloorCenter>(); var was = _cenOn && _cenTrial is not null ? _cenBase!.For(_level) : Array.Empty<FloorCenter>();
        _cv.SetCenters(l, was); _cenBox.Visibility = l.Count > 0 && _seg == "Plani" && !_cv.NotesMode ? Visibility.Visible : Visibility.Collapsed; if (l.Count == 0) return;
        // te disa kulla: ajo më pranë mausit
        var q = _ed.Busy ? _ed.Cursor : _cv.At; var f = l.Count == 1 ? l[0] : l.OrderBy(x => (x.Cm - q).Len).First(); var old = was.Where(x => x.Level.Id == f.Level.Id).OrderBy(x => (x.Cm - f.Cm).Len).FirstOrDefault();
        FillCenters(now!, f, old, old is null ? null : _cenBase!);
    }

    void FillCenters(Centers c, FloorCenter f, FloorCenter? old, Centers? oldAll)
    {
        var g = new Grid(); for (int i = 0; i < 4; i++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); int row = 0;
        void Put(string s, int col, Color? color = null, bool bold = false, string? id = null)
        {
            var t = Ui.T(s, col == 1 ? 13 : 11.5, bold, color, new Thickness(col == 0 ? 0 : 10, 1, 0, 1)); t.VerticalAlignment = VerticalAlignment.Center; if (id is not null) AutomationProperties.SetAutomationId(t, id);
            if (col == 1) t.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetRow(t, row); Grid.SetColumn(t, col); g.Children.Add(t);
        }
        void Add(string name, string value, string limit, bool ok, string before, string? id = null)
        {
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); Put(name, 0, Ui.Sub); Put(value, 1, ok ? null : CenBad, true, id); Put((ok ? "✓ " : "✕ ") + limit, 2, ok ? Ui.Green : CenBad); if (before.Length > 0) Put(before, 3, Ui.Sub); row++;
        }
        string Was(string s, string v) => old is null || s == v ? "" : "ishte " + s;
        if (f.Cr is null) Add("Ngurtësia", "–", "asgjë nuk e mban katin", false, "");
        else
        {
            Add("ex", CmE(f.E.X) + " cm", "≤ " + Lim(f.Rx), f.OkX, Was(CmE(old?.E.X ?? 0), CmE(f.E.X)), "qendraEx"); Add("ey", CmE(f.E.Y) + " cm", "≤ " + Lim(f.Ry), f.OkY, Was(CmE(old?.E.Y ?? 0), CmE(f.E.Y)), "qendraEy");
            double r = Math.Min(f.Rx, f.Ry), r0 = old is null ? 0 : Math.Min(old.Rx, old.Ry); Add("Rrezja r", M1(r) + " m", "≥ ls " + M1(f.Ls) + " m", f.Stiff, Was(M1(r0), M1(r)), "qendraR");
        }
        if (c.Drift(f) is { } d) { double m = Math.Max(d.X, d.Y), lim = _s.Rules.DriftLimit; var o = old is null ? null : oldAll!.Drift(old); Add("Drifti", PctC(m) + " %", "≤ " + PctC(lim) + (d.X >= d.Y ? " (X)" : " (Y)"), m <= lim, o is null ? "" : Was(PctC(Math.Max(o.X, o.Y)), PctC(m)), "qendraDrift"); }
        if (c.Modes.Count > 0) { var m = c.Modes[0]; bool twist = m.R > Math.Max(m.X, m.Y); Add("T1", Num.F(m.T, "0.00") + " s", twist ? "përdredhje" : m.X >= m.Y ? "lëkundje në X" : "lëkundje në Y", !twist, oldAll is { Modes.Count: > 0 } ? Was(Num.F(oldAll.Modes[0].T, "0.00"), Num.F(m.T, "0.00")) : "", "qendraT1"); }
        var head = Line(Ui.T($"Ekscentriciteti · {f.Level.Name}", 12, true), Ui.T("vlerësim", 11, false, Ui.Sub, new Thickness(8, 1, 22, 0)));
        var all = new StackPanel(); all.Children.Add(head); if (f.Level.Id != _level.Id) all.Children.Add(Ui.T("kati që mbajnë kolonat dhe muret e këtij plani", 10.5, false, Ui.Sub, new Thickness(0, 0, 0, 4))); all.Children.Add(g); _cenFace.Child = all;
    }

    /// <summary>Paneli djathtas është ai i katit: rimbushet kur mbaron llogaritja.</summary>
    bool _centersCard;
    /// <summary>Gjithë katet me ekscentricitetin, driftin dhe periodat; kliko një kat dhe hapet plani që e mban.</summary>
    void CentersCard()
    {
        _centersCard = true; if (!_cenOn || _cenBase is not { Floors.Count: > 0 } c) return;
        var body = Card("Qendrat e kateve", "vlerësim"); var g = new Grid { Margin = new Thickness(0, 2, 0, 2) }; foreach (var w in new[] { 1.0, 0, 0, 0, 0 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w > 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        int row = 0; double lim = _s.Rules.DriftLimit;
        void Put(string s, int col, Color? color, bool bold, Action? go = null) { var t = Ui.T(s, col == 0 || row > 0 ? 12 : 11, bold, color, new Thickness(col == 0 ? 0 : 12, 2, 0, 2)); if (col > 0) t.HorizontalAlignment = HorizontalAlignment.Right; else t.TextTrimming = TextTrimming.CharacterEllipsis; if (go is not null) { t.Cursor = Cursors.Hand; t.MouseLeftButtonDown += (_, e) => { e.Handled = true; go(); }; } Grid.SetRow(t, row); Grid.SetColumn(t, col); g.Children.Add(t); }
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); int i = 0; foreach (var h in new[] { "", "ex cm", "ey cm", "r / ls", "drifti %" }) Put(h, i++, Ui.Sub, false); row++;
        var here = c.For(_level); int bad = 0;
        foreach (var f in c.Floors.OrderByDescending(f => f.Z))
        {
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); var d = c.Drift(f); double dr = d is null ? 0 : Math.Max(d.X, d.Y), k = f.Cr is null ? 0 : Math.Min(f.Rx, f.Ry) / f.Ls; if (!f.Ok || dr > lim) bad++;
            var lv = c.PlanOf(f) is { } id ? _s.Live.Levels.FirstOrDefault(x => x.Id == id) : null; Action? go = lv is null ? null : () => Guard("KATI", () => OpenLevel(lv, false));
            Put(f.Level.Name, 0, lv is null ? null : Blue, here.Contains(f), go); Put(f.Cr is null ? "–" : CmE(f.E.X), 1, f.OkX ? null : CenBad, !f.OkX); Put(f.Cr is null ? "–" : CmE(f.E.Y), 2, f.OkY ? null : CenBad, !f.OkY);
            Put(f.Cr is null ? "–" : Num.F(k, "0.00"), 3, f.Stiff ? null : CenBad, !f.Stiff); Put(d is null ? "–" : PctC(dr), 4, dr <= lim ? null : CenBad, dr > lim); row++;
        }
        body.Children.Add(g);
        body.Children.Add(Hint((c.Modes.Count == 0 ? "" : "Periodat: " + string.Join(" · ", c.Modes.Take(3).Select(m => $"{Num.F(m.T, "0.00")} s {(m.R > Math.Max(m.X, m.Y) ? "përdredhje" : m.X >= m.Y ? "X" : "Y")}")) + ".\n") + $"Kufijtë: ex, ey ≤ 0.30·r; r / ls ≥ 1; drifti ≤ {PctC(lim)} %. " + (bad == 0 ? "Të gjitha katet brenda kufijve." : "Me të kuqe: jashtë kufirit.") + "\nKatet merren të ngurta dhe baza e ngulur; numrat e projektit vijnë nga MIDAS."));
    }
}
