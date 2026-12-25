using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Vk.Core;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Paneli i shkallës (moduli "Shkalla"): shkalla e re – forma, vendosja, krahët, sheshpushimi – dhe e zgjedhura, ku këndi, thellësia dhe
/// forma e sheshpushimit ndryshohen me numra. Kontrollet (2r + g, gjerësia, lartësia e lirë …) ndjekin mausin.
/// </summary>
public sealed partial class PlanWindow
{
    static readonly (StairShape Shape, string Name, string Id, string Tip)[] StairShapes =
    {
        (StairShape.One, "një krah", "shkNje", "Pa sheshpushim"), (StairShape.Line, "në vijë", "shkVije", "Dy krahë drejt, me sheshpushim në mes"), (StairShape.U, "U", "shkU", "Dy krahë mbrapsht, sheshpushimi në fund"),
        (StairShape.L, "L", "shkL", "Dy krahë me 90°"), (StairShape.Angle, "me kënd", "shkKend", "Dy krahë me çdo kënd"), (StairShape.Three, "tre krahë", "shkTre", "Tre krahë rreth një vrime"),
    };
    static readonly (LandForm Form, string Name, string Id, string Tip)[] LandForms =
    {
        (LandForm.Straight, "i drejtë", "pushDrejt", "Drejtkëndësh, ose sipas dy krahëve kur kthehen"), (LandForm.Skew, "me kënd", "pushKend", "Skaji i largët i pjerrët"),
        (LandForm.Cut, "i thyer", "pushThyer", "Cepat e jashtëm priten"), (LandForm.Arc, "me hark", "pushHark", "Skaji i jashtëm me hark"),
    };
    StackPanel? _stairBox; string _stairSeen = "";

    /// <summary>Numër i plotë (ngritjet): bosh ose 0 = automatik kur lejohet.</summary>
    TextBox Int(string id, int v, Action<int> set, int min, int max, bool auto = false)
    {
        string Show(int x) => auto && x == 0 ? "auto" : x.ToString();
        var t = new TextBox { Text = Show(v), Width = 48, Height = 24, TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(2, 0, 4, 0) }; AutomationProperties.SetAutomationId(t, id);
        void Take()
        {
            string s = t.Text.Trim(); if (s == Show(v)) return; int x = auto && (s.Length == 0 || s.StartsWith("a", StringComparison.OrdinalIgnoreCase)) ? 0 : int.TryParse(s, out var y) ? y : -1;
            if (!(auto && x == 0) && (x < min || x > max)) { Say($"'{t.Text}': shkruaj një numër nga {min} deri {max}"); t.Text = Show(v); return; }
            if (x != v) { v = x; Guard("VLERA", () => set(x)); }
        }
        t.LostKeyboardFocus += (_, _) => Take(); t.GotKeyboardFocus += (_, _) => t.SelectAll();
        t.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Take(); _cv.Focus(); } if (e.Key == Key.Escape) { t.Text = Show(v); _cv.Focus(); e.Handled = true; } };
        return t;
    }

    static Button Quick(string text, string tip, Action go, bool on = false)
    {
        var b = Ui.Flat(text); b.Padding = new Thickness(6, 2, 6, 2); b.Margin = new Thickness(0, 0, 4, 0); b.ToolTip = tip; if (on) { b.BorderBrush = Ui.B(Ui.Red); b.Foreground = Ui.B(Ui.Red); }
        b.Click += (_, _) => go(); return b;
    }

    // ================================================================= shkalla e re

    void NewStairPanel(Action<Action> set)
    {
        var f = Card("Forma"); var g = new WrapPanel();
        foreach (var (s, name, id, tip) in StairShapes) { var r = Id(Radio(name, _ed.StairShape == s, () => Guard("SHKALLA", () => { _ed.StairShape = s; RefreshRight(); _cv.Focus(); }), "shkForma"), id); r.ToolTip = tip; g.Children.Add(r); }
        f.Children.Add(g);

        bool boxy = _ed.StairShape is StairShape.One or StairShape.Line or StairShape.U, box = boxy && _ed.StairBox; var v = Card("Vendosja");
        if (boxy) v.Children.Add(Line(Id(Radio("kuti (dy cepa)", _ed.StairBox, () => Guard("SHKALLA", () => { _ed.StairBox = true; RefreshRight(); }), "shkVend"), "shkKuti"), Id(Radio("pikë dhe drejtim", !_ed.StairBox, () => Guard("SHKALLA", () => { _ed.StairBox = false; RefreshRight(); }), "shkVend"), "shkPike")));
        if (box)
        {
            v.Children.Add(Ui.Row("Këndi", Line(Deg("shkKutiKendi", _ed.StairRot, x => set(() => _ed.StairRot = x)), Unit("°"), GridAngles(a => set(() => _ed.StairRot = a))), null, 74));
            v.Children.Add(Wrap("Ngjitja nis te cepi i parë dhe shkon sipas brinjës së gjatë. Kutia shkruhet edhe me numra: 250 Tab 500 Enter.", Ui.Sub, 11));
        }
        else
        {
            v.Children.Add(Ui.Row("Kliko te", Line(Id(Radio("cepi i majtë", _ed.StairSide < 0, () => set(() => _ed.StairSide = -1), "shkAna"), "shkMajtas"), Id(Radio("mesi", _ed.StairSide == 0, () => set(() => _ed.StairSide = 0), "shkAna"), "shkMesi"), Id(Radio("cepi i djathtë", _ed.StairSide > 0, () => set(() => _ed.StairSide = 1), "shkAna"), "shkDjathtas")), null, 62));
            if (_ed.StairShape is not (StairShape.One or StairShape.Line)) v.Children.Add(Ui.Row("Kthehet", Line(Id(Radio("majtas", !_ed.StairRight, () => set(() => _ed.StairRight = false), "shkKthehet"), "shkKthMajtas"), Id(Radio("djathtas", _ed.StairRight, () => set(() => _ed.StairRight = true), "shkKthehet"), "shkKthDjathtas")), null, 62));
            v.Children.Add(Wrap("Ngritja e parë, pastaj drejtimi i ngjitjes (kliko, ose p.sh. 300<21.3 Enter).", Ui.Sub, 11));
        }

        var k = Card("Krahët");
        if (_ed.StairShape == StairShape.Angle) k.Children.Add(Ui.Row("Këndi", Line(Deg("shkKendi", _ed.StairTurn, x => set(() => _ed.StairTurn = Math.Clamp(Math.Abs(x), 5, 180))), Unit("°"), Line(new[] { 30.0, 45, 60, 90 }.Select(a => (UIElement)Quick($"{a:0}°", "Këndi mes dy krahëve", () => Guard("SHKALLA", () => set(() => _ed.StairTurn = a)), Math.Abs(_ed.StairTurn - a) < 0.1)).ToArray())), null, 74));
        k.Children.Add(Ui.Row("Gjerësia", box ? Ui.T("nga kutia", 12, false, Ui.Sub) : Line(Num0("shkW", _ed.StairW, x => set(() => _ed.StairW = x), 600, 5000), Unit("cm")), null, 74));
        k.Children.Add(Ui.Row("Shkelja g", Line(Num0("shkG", _ed.StairG, x => set(() => _ed.StairG = x), 200, 400), Unit("cm")), null, 74));
        k.Children.Add(Ui.Row("Ngritje", Line(Int("shkN", _ed.StairN, x => set(() => _ed.StairN = x), 2, 60, true), Unit(_ed.StairN == 0 ? $"= {_ed.StairAuto} sipas lartësisë së katit" : "gjithsej")), null, 74));
        k.Children.Add(Ui.Row("Pllaka t", Line(Num0("shkT", _ed.StairT, x => set(() => _ed.StairT = x), 100, 500), Unit("cm")), null, 74));
        if (_ed.StairShape is StairShape.U) k.Children.Add(Ui.Row("Vrima", Line(Num0("shkGap", _ed.StairGap, x => set(() => _ed.StairGap = x), 0, 3000), Unit("cm mes krahëve")), null, 74));
        if (_ed.StairShape != StairShape.One) LandCard("Sheshpushimi", _ed.StairLand, box, _ed.StairW, (_, a) => set(a), (form, r, skew) => { var l = _ed.StairLand; l.Form = form; l.R = r; l.Skew = skew; }, d => _ed.StairLand.D = d);

        StairCheckCard();
        var h = Card("Soleta sipër"); h.Children.Add(Check("hapja krijohet bashkë me shkallën", "shkHapja", _ed.StairHole, x => set(() => _ed.StairHole = x)));
        var w = Card("Vlen për"); w.Children.Add(Radio("çdo kat që ka soletë mbi të", _ed.All, () => set(() => _ed.All = true), "vlen")); w.Children.Add(Radio("vetëm " + _level.Name, !_ed.All, () => set(() => _ed.All = false), "vlen"));
    }

    /// <summary>Karta e një sheshpushimi: forma, thellësia, dhe vlera që i duhet formës. <paramref name="apply"/> mban edhe përshkrimin e hapit.</summary>
    void LandCard(string title, StairLand l, bool box, double width, Action<string, Action> apply, Action<LandForm, double, double> form, Action<double> depth, Action? contour = null, string id = "")
    {
        var c = Card(title, l.Form == LandForm.Free ? "konturë me dorë" : ""); var g = new WrapPanel();
        foreach (var (f, name, fid, tip) in LandForms) { var r = Id(Radio(name, l.Form == f, () => { if (l.Form != f) apply($"sheshpushimi {name}", () => form(f, 0, f == LandForm.Skew ? 15 : 0)); }, "shkPushimi" + id), fid + id); r.ToolTip = tip; g.Children.Add(r); }
        c.Children.Add(g);
        double d = l.D > 0 ? l.D : width;
        if (box) c.Children.Add(Ui.Row("Thellësia", Ui.T("sa mbetet në kuti", 12, false, Ui.Sub), null, 74));
        else c.Children.Add(Ui.Row("Thellësia", Line(Num0("pushD" + id, d, v => apply($"sheshpushimi {Cm(v)} cm", () => depth(v)), 300, 20000), Unit("cm"), Unit(Math.Abs(d - width) < 1 ? "= gjerësia e krahut" : "")), null, 74));
        switch (l.Form)
        {
            case LandForm.Skew: c.Children.Add(Ui.Row("Pjerrësia", Line(Deg("pushSkew" + id, l.Skew, v => apply($"skaji {Num.F(v, "0.#")}°", () => form(LandForm.Skew, 0, Math.Clamp(v, -60, 60)))), Unit("° (minus = nga ana tjetër)")), null, 74)); break;
            case LandForm.Cut: c.Children.Add(Ui.Row("Prerja", Line(Num0("pushCut" + id, l.R > 0 ? l.R : 0.35 * d, v => apply($"cepat {Cm(v)} cm", () => form(LandForm.Cut, v, 0)), 50, 10000), Unit("cm nga cepi")), null, 74)); break;
            case LandForm.Arc: c.Children.Add(Ui.Row("Rrezja", Line(Num0("pushR" + id, l.R, v => apply(v < 1 ? "harku automatik" : $"harku R {Cm(v)} cm", () => form(LandForm.Arc, v, 0)), 0, 100000), Unit(l.R < 1 ? "0 = harku që nxë sheshpushimi" : "cm")), null, 74)); break;
        }
        if (contour is not null) { var b = Ui.Flat("Ndrysho konturën me maus…"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 6, 0, 0); b.ToolTip = "Vetëm sheshpushimi: shto pikë, bëj hark në brinjë ose në kulm"; AutomationProperties.SetAutomationId(b, "pushKontura" + id); b.Click += (_, _) => Guard("SHKALLA", contour); c.Children.Add(b); }
    }

    // ================================================================= shkalla e zgjedhur

    void StairPanel(PlanEditor.StairSel st)
    {
        if (st.Spec is not { } s) { Card("Krahët").Children.Add(Wrap("Krahët e lakuar vijnë nga modeli i Revit-it dhe ndryshohen atje; këtu lëvizen, kopjohen dhe fshihen.", Ui.Sub)); return; }
        void Set(string what, Action<StairSpec> f) => Guard("SHKALLA", () => { if (!_ed.SetStair(f, what)) Say(_ed.Message); ToolsRow(); RefreshRight(); _cv.Focus(); });

        var f0 = Card("Forma"); var g = new WrapPanel(); var now = StairPlan.ShapeOf(s);
        foreach (var (sh, name, id, tip) in StairShapes) { var r = Id(Radio(name, now == sh, () => { if (now != sh) Set(name, c => c.Take(StairPlan.Reshape(c, sh))); }, "shkForma"), id); r.ToolTip = tip; g.Children.Add(r); }
        f0.Children.Add(g);

        var k = Card("Krahët", string.Join(" + ", s.Legs.Select(l => l.N)) + " ngritje");
        k.Children.Add(Ui.Row("Drejtimi", Line(Deg("shkDrejtimi", Math.Round(s.Angle, 1), v => Set($"drejtimi {Num.F(v, "0.#")}°", c => c.Angle = StairPlan.Norm(v))), Unit("°"), GridAngles(a => Set($"drejtimi {Num.F(a, "0.#")}°", c => c.Angle = Near(c.Angle, a)))), null, 74));
        for (int i = 1; i < s.Legs.Count; i++)
        {
            int j = i; var l = s.Legs[i]; double t = Math.Round(Math.Abs(l.Turn), 1); int sign = l.Turn < 0 ? -1 : 1; string nr = s.Legs.Count > 2 ? $"Këndi {i}–{i + 1}" : "Këndi";
            void Turn(double v) => Set($"këndi mes krahëve {Num.F(Math.Abs(v), "0.#")}°", c => StairPlan.SetTurn(c, j, v));
            var row = new WrapPanel(); k.Children.Add(Ui.Row(nr, Line(Deg("shkKendi" + (i > 1 ? i.ToString() : ""), t, v => Turn(Math.Clamp(Math.Abs(v), 0, 180) * sign)), Unit("°"), Quick("⇄ ana tjetër", "Kthehet nga ana tjetër", () => Turn(-l.Turn))), null, 74));
            foreach (double a in new[] { 45.0, 60, 90, 180 }) row.Children.Add(Quick($"{a:0}°", "Këndi mes krahëve", () => Turn(a * sign), Math.Abs(t - a) < 0.1));
            if (StairAxis(s, i) is { } ax && Math.Abs(ax - l.Turn) > 0.1 && Math.Abs(ax) > 3) row.Children.Add(Quick("sipas aksit", $"Krahu {i + 1} paralel me aksin më të afërt: {Num.F(Math.Abs(ax), "0.#")}°", () => Turn(ax)));
            row.Margin = new Thickness(74, 0, 0, 4); k.Children.Add(row);
        }
        k.Children.Add(Ui.Row("Gjerësia", Line(Num0("shkW", s.W, v => Set($"krahu {Cm(v)} cm", c => StairPlan.SetWidth(c, v)), 600, 5000), Unit("cm")), null, 74));
        k.Children.Add(Ui.Row("Shkelja g", Line(Num0("shkG", Math.Round(s.G, 1), v => Set($"g {Cm(v)} cm", c => { foreach (var x in c.Legs) x.G = v; }), 200, 400), Unit("cm")), null, 74));
        var by = new StackPanel { Orientation = Orientation.Horizontal }; by.Children.Add(Int("shkN", s.N, v => Set($"{v} ngritje", c => StairPlan.SetRisers(c, v)), Math.Max(2, s.Legs.Count), 60)); by.Children.Add(Unit("gjithsej"));
        if (s.Legs.Count > 1)
            for (int i = 0; i < s.Legs.Count; i++) { int j = i; if (i > 0) by.Children.Add(Unit("+")); by.Children.Add(Int("shkN" + (i + 1), s.Legs[i].N, v => Set($"krahu {j + 1}: {v} ngritje", c => c.Legs[j].N = v), 1, 40)); }
        k.Children.Add(Ui.Row("Ngritje", by, null, 74));
        k.Children.Add(Ui.Row("Lartësia r", Ui.T($"{Num.F((st.Z1 - st.Z0) / Math.Max(1, s.N) / 10, "0.0")} cm", 12, true), null, 74));
        k.Children.Add(Ui.Row("Pllaka t", Line(Num0("shkT", s.T, v => Set($"t {Cm(v)} cm", c => { if (Math.Abs(c.TLand - c.T) < 1) c.TLand = v; c.T = v; }), 100, 500), Unit("cm")), null, 74));
        if (s.Legs.Skip(1).Any(l => Math.Abs(l.Turn) > 135)) k.Children.Add(Ui.Row("Vrima", Line(Num0("shkGap", s.Legs.Skip(1).First(l => Math.Abs(l.Turn) > 135).Gap, v => Set($"vrima {Cm(v)} cm", c => { foreach (var x in c.Legs.Skip(1).Where(l => Math.Abs(l.Turn) > 135)) x.Gap = v; }), 0, 3000), Unit("cm mes krahëve")), null, 74));

        for (int i = 1; i < s.Legs.Count; i++)
        {
            int j = i; var l = s.Legs[i].Land ?? new StairLand(); double w = Math.Max(s.Legs[i - 1].W, s.Legs[i].W); string id = i > 1 ? i.ToString() : "";
            var land = st.Els.Where(e => !Vk.Core.Analysis.StairForms.IsFlight(e)).ElementAtOrDefault(i - 1);
            (LandForm F, double R, double Skew)? next = null; double? deep = null;
            LandCard(s.Legs.Count > 2 ? $"Sheshpushimi {i}" : "Sheshpushimi", l, false, w,
                (what, a) => { next = null; deep = null; a(); Set(what, c => { if (next is { } n) StairPlan.SetForm(c, j, n.F, n.R, n.Skew); if (deep is { } d) StairPlan.SetDepth(c, j, d); }); },
                (f, r, skew) => next = (f, r, skew), d => deep = d,
                land is null || _ed.Lv.Get(land.Id) is null ? null : () => { _ed.Select(new[] { land.Id }); RefreshRight(); _cv.Focus(); }, id);
        }
        StairCheckCard();
    }

    static double Near(double was, double grid) { double a = grid + 90 * Math.Round((was - grid) / 90); return StairPlan.Norm(a); }

    /// <summary>Kthesa me të cilën krahu i del paralel me aksin më të afërt.</summary>
    double? StairAxis(StairSpec s, int i)
    {
        var l = StairPlan.Of(s); if (i >= l.Legs.Count) return null; double prev = Math.Atan2(l.Legs[i - 1].Dir.Y, l.Legs[i - 1].Dir.X) * 180 / Math.PI, dir = prev + s.Legs[i].Turn; double? best = null; double gap = 999;
        foreach (var g in _s.Live.Grids.Where(g => g.C is null && (g.B - g.A).Len > 1))
        {
            var u = g.B - g.A; double t = Math.Atan2(u.Y, u.X) * 180 / Math.PI, a = Near(dir, t), d = Math.Abs(StairPlan.Norm(a - dir)); if (d >= gap - 0.05) continue; gap = d;
            best = Math.Round(StairPlan.Norm(a - prev), 1);
        }
        return best;
    }

    /// <summary>Vetëm sheshpushimi (klikimi i dytë): kontura e tij, si e soletës.</summary>
    void LandingPanel(PlanEl e)
    {
        var c = Card("Kontura e sheshpushimit"); c.Children.Add(Wrap("Kliko një pikë blu: kulmi, mesi i brinjës ose harku. Pastaj zgjidh: lëviz, shto pikë ose bëj hark. Krahët rrinë në vend; hapja në soletë e ndjek konturën."));
        var b = Ui.Flat("Gjithë shkalla"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 6, 0, 0); AutomationProperties.SetAutomationId(b, "shkGjithe"); b.Click += (_, _) => Guard("SHKALLA", () => { _ed.SelectStair(e.Id); RefreshRight(); _cv.Focus(); }); c.Children.Add(b);
    }

    // ================================================================= kontrolli gjatë vizatimit

    void StairCheckCard() { var (card, body, right) = Ui.Card("Kontrolli"); right.Text = "live"; _right.Children.Add(card); _stairBox = body; _stairSeen = ""; FillStair(); }

    void FillStair()
    {
        if (_stairBox is null) return; var l = _ed.StairChecks(); string s = string.Join("|", l); if (s == _stairSeen && _stairBox.Children.Count > 0) return; _stairSeen = s; _stairBox.Children.Clear();
        if (l.Count == 0) { _stairBox.Children.Add(Wrap("Del sapo nis vizatimi: 2r + g, gjerësia, sheshpushimi, lartësia e lirë.", Ui.Sub, 11)); return; }
        foreach (var x in l)
        {
            var g = new DockPanel { Margin = new Thickness(0, 2, 0, 2) }; var ic = Ui.T(x.Ok ? "✓" : "✗", 12, true, x.Ok ? Ui.Green : Ui.Red); ic.Width = 18; DockPanel.SetDock(ic, Dock.Left); g.Children.Add(ic);
            var v = new TextBlock { Text = x.Value, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, MaxWidth = 180, TextAlignment = TextAlignment.Right, Foreground = Ui.B(x.Ok ? Ui.Ink : Ui.Red) }; DockPanel.SetDock(v, Dock.Right); g.Children.Add(v);
            g.Children.Add(new TextBlock { Text = x.Name, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 6, 0) }); _stairBox.Children.Add(g);
        }
    }
}
