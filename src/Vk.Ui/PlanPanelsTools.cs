using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Vk.Core;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Paneli djathtas i planit: hapjet e mureve, matja dhe filtri i zgjedhjes.</summary>
sealed partial class PlanWindow
{
    // ================================================================= hapja e murit

    void AskOpening(OpeningInfo i) => Guard("HAPJA", () => { OpeningWindow.Ask(this, _ed, i); ToolsRow(); RefreshRight(); Prompt(); _cv.Focus(); });

    /// <summary>Hapja e re: përmasat që merr te klikimi.</summary>
    void NewOpeningPanel(Action<Action> set)
    {
        var s = _ed.NewOpening; var c = Card("Hapja");
        c.Children.Add(Line(Radio("derë", s.Kind == "derë", () => set(() => { s.Kind = "derë"; s.Sill = 0; }), "hapja"), Radio("dritare", s.Kind != "derë", () => set(() => { if (s.Kind == "derë") { double h = s.Head; s.Sill = 900; s.Head = Math.Max(h, 1500); } s.Kind = "dritare"; }), "hapja")));
        OpeningFields(c, s, () => set(() => { }));
        var o = Card("Vendosja");
        o.Children.Add(Check("hap dritaren kur klikoj murin", "hapjaPyet", _ed.OpeningAsk, v => _ed.OpeningAsk = v));
        o.Children.Add(Wrap("Afro mausin te muri: largësitë nga faqet dalin anash. Shkruaj p.sh. 40 Enter = 40 cm nga faqja më e afërt.", Ui.Sub, 11));
        ScopeOpening(null);
    }

    void OpeningFields(StackPanel c, OpeningSpec s, Action done)
    {
        c.Children.Add(Ui.Row("Gjerësia", Line(Num0("hapjaB", s.Width, v => { s.Width = v; done(); }, 200, 20000), Unit("cm")), null, 92));
        c.Children.Add(Ui.Row("Lartësia", Line(Num0("hapjaH", s.Height, v => { s.Head = s.Sill + v; done(); }, 200, 20000), Unit("cm")), null, 92));
        c.Children.Add(Ui.Row("Nga dyshemeja", Line(Num0("hapjaZ", s.Sill, v => { double h = s.Height; s.Sill = v; s.Head = v + h; done(); }, 0, 20000), Unit("cm")), null, 92));
    }

    void ScopeOpening(Element? w)
    {
        var v = Card("Vlen për");
        v.Children.Add(Radio(w is null ? "të gjitha katet e murit" : "gjithë murin: " + _ed.OpeningFloors(w), _ed.All, () => _ed.All = true, "vlen")); v.Children.Add(Radio("vetëm " + _level.Name, !_ed.All, () => _ed.All = false, "vlen"));
    }

    /// <summary>Hapja e zgjedhur: përmasat, vendi përgjatë murit, dritarja, fshirja.</summary>
    void OpeningPanel(OpeningInfo i)
    {
        _rightHead.Children.Add(Line(Ui.T(i.Spec.Kind == "derë" ? "Derë" : "Dritare", 16, true), Ui.T($"në {_s.Name(i.Wall.E)} · {_level.Name}", 12, false, Ui.Sub, new Thickness(10, 3, 0, 0))));
        void Set(OpeningSpec? s, P2? at) { if (!_ed.SetOpening(s, at)) Say(_ed.Message); RefreshRight(); }
        var c = Card("Përmasat"); OpeningFields(c, i.Spec, () => Set(i.Spec, null));
        var d = Card("Vendi përgjatë murit"); var k = _ed.Clear(i); double u = i.U;
        P2 At(double du) => PlanOpenings.At(i.Wall.E, u + du);
        bool vert = Math.Abs(i.Wall.B.Y - i.Wall.A.Y) > Math.Abs(i.Wall.B.X - i.Wall.A.X), flip = vert ? i.Wall.B.Y < i.Wall.A.Y : i.Wall.B.X < i.Wall.A.X;
        var (l, lo, r, ro) = flip ? (k.Right, k.RightOf, k.Left, k.LeftOf) : (k.Left, k.LeftOf, k.Right, k.RightOf); int sg = flip ? -1 : 1;
        d.Children.Add(Ui.Row(vert ? "Nga poshtë" : "Majtas", Line(Num0("hapjaM", l, v => Set(null, At(sg * (v - l))), -20000, 100000), Unit("cm · " + lo)), null, 92));
        d.Children.Add(Ui.Row(vert ? "Nga lart" : "Djathtas", Line(Num0("hapjaD", r, v => Set(null, At(sg * (r - v))), -20000, 100000), Unit("cm · " + ro)), null, 92));
        var mid = Ui.Flat("Në mes"); mid.Padding = new Thickness(10, 3, 10, 3); AutomationProperties.SetAutomationId(mid, "hapjaMes"); mid.Click += (_, _) => Guard("HAPJA", () => Set(null, At((k.Right - k.Left) / 2)));
        d.Children.Add(Line(mid)); d.Children.Add(Wrap("Ose kap pikën e kuqe në plan dhe tërhiqe; shigjetat 1 cm.", Ui.Sub, 11));
        var b = Ui.Flat("Dritarja e hapjes…"); b.Padding = new Thickness(10, 4, 10, 4); AutomationProperties.SetAutomationId(b, "hapjaDritarja"); b.Click += (_, _) => Guard("HAPJA", _ed.AskOpening);
        var x = Ui.Flat("Fshi hapjen", outlineRed: true); x.Padding = new Thickness(10, 4, 10, 4); AutomationProperties.SetAutomationId(x, "hapjaFshi"); x.Click += (_, _) => Guard("FSHI", () => { _ed.DeleteOpening(); _cv.Focus(); });
        Card("Veprime").Children.Add(Line(b, x));
        ScopeOpening(i.Wall.E); SnapCard();
    }

    // ================================================================= matja

    TextBlock? _measureNow;

    void MeasurePanel()
    {
        bool area = _ed.Tool == PlanTool.Area;
        _rightHead.Children.Add(Line(Ui.T(area ? "Sipërfaqja" : "Matja", 16, true), Ui.T(area ? "kulmet me radhë" : "pikë pas pike", 12, false, Ui.Sub, new Thickness(10, 3, 0, 0))));
        var c = Card("Rezultati"); var t = _measureNow = Wrap(_ed.MeasureNow, null, 14); AutomationProperties.SetAutomationId(t, "matja"); c.Children.Add(t);
        Card("Si matet").Children.Add(Wrap(area ? "Kliko kulmet; Enter, klik djathtas ose klik mbi të parin e mbyll. Del sipërfaqja, perimetri dhe çdo brinjë."
                                               : "Kliko pikën e parë dhe të dytën; vazhdo për një vijë me disa pjesë. Enter ose klik djathtas e mbaron. Pikat ngjiten te cepat, akset dhe faqet; distanca edhe shkruhet.", Ui.Sub));
        SnapCard();
    }

    // ================================================================= filtri i zgjedhjes

    /// <summary>Elementet ku punon filtri: zgjedhja e parë, që një rresht i hequr të kthehet përsëri.</summary>
    List<string> _filterFrom = new();
    /// <summary>Zgjedhja që la filtri vetë: një element i vetëm i klikuar në plan e mbyll filtrin.</summary>
    HashSet<string> _filterKept = new();

    void SelectAll() { _ed.Select(_ed.Lv.Els.Where(e => !e.Below).Select(e => e.Id)); _filterFrom.Clear(); _tab = "Gjeometria"; ToolsRow(); RefreshRight(); Prompt(); _cv.Focus(); }

    /// <summary>Karta "Filtri": elementi, përmasat dhe sa copë; shenja e mban ose e heq nga zgjedhja, klikimi i emrit mban vetëm atë.</summary>
    void FilterCard()
    {
        var now = _ed.Sel.ToHashSet();
        if (_filterFrom.Count == 0 || now.Count == 0 || !now.IsSubsetOf(_filterFrom) || now.Count == 1 && !_filterKept.SetEquals(now)) _filterFrom = now.ToList();
        if (_filterFrom.Count < 2) return;
        var rows = PlanFilter.Of(_filterFrom.Select(i => _ed.Lv.Get(i)).OfType<PlanEl>()); if (rows.Count < 2) return;
        var c = Card("Filtri i zgjedhjes", $"{now.Count} nga {_filterFrom.Count}");
        void Keep(IEnumerable<string> ids) => Guard("FILTRI", () => { var from = _filterFrom; _filterKept = ids.ToHashSet(); _ed.Select(_filterKept); _filterFrom = from; RefreshRight(); _cv.Focus(); });
        foreach (var g in rows.GroupBy(r => r.Cat))
        {
            Row(Cap(CatName(g.Key, 2)), g.SelectMany(r => r.Ids).ToList(), true, $"filtri_{g.Key}");
            if (g.Count() > 1 || g.First().Size.Length > 0) foreach (var r in g) Row(r.Size, r.Ids, false, $"filtri_{g.Key}_{r.Size.Replace(" ", "")}");
        }
        c.Children.Add(Wrap("Shenja e mban në zgjedhje; klik mbi emrin = vetëm ai.", Ui.Sub, 11));
        void Row(string text, List<string> ids, bool head, string id)
        {
            int on = ids.Count(now.Contains); var d = new DockPanel { Margin = new Thickness(head ? 0 : 20, head ? 5 : 1, 0, 1) };
            var n = Ui.T(ids.Count.ToString(), 12, head, head ? null : Ui.Sub); DockPanel.SetDock(n, Dock.Right); d.Children.Add(n);
            var k = new CheckBox { IsThreeState = false, IsChecked = on == 0 ? false : on == ids.Count ? true : null, Focusable = false, VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetAutomationId(k, id);
            k.Click += (_, _) => Keep(on == ids.Count ? _ed.Sel.Except(ids).ToList() : _ed.Sel.Union(ids).ToList()); DockPanel.SetDock(k, Dock.Left); d.Children.Add(k);
            var t = Ui.T(text, 12.5, head, null, new Thickness(6, 0, 0, 0)); t.Cursor = Cursors.Hand; t.ToolTip = "Vetëm këto"; t.MouseLeftButtonUp += (_, e) => { e.Handled = true; Keep(ids); }; d.Children.Add(t);
            c.Children.Add(d);
        }
    }
}
