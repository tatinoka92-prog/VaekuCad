using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Dritarja e hapjes së murit (Urimi: "hapjet e mureve të më hapet dritare që shkruan dimensionet e hapjes dhe lartësinë nga
/// dyshemeja"): majtas muri i parë përballë me hapjen live, djathtas përmasat, lartësia nga dyshemeja, largësitë anash dhe katet.
/// </summary>
sealed class OpeningWindow : Window
{
    readonly PlanEditor _ed; readonly OpeningInfo _i; readonly View _view; readonly bool _flip;
    readonly Dictionary<string, TextBox> _box = new(); readonly TextBlock _note = new() { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
    readonly Button _ok; bool _fill, _gone; string _bad = "";

    /// <summary>Hap dritaren; true = plani ndryshoi.</summary>
    public static bool Ask(Window owner, PlanEditor ed, OpeningInfo i) => new OpeningWindow(ed, i) { Owner = owner }.ShowDialog() == true;

    static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");

    OpeningWindow(PlanEditor ed, OpeningInfo i)
    {
        _ed = ed; _i = i; Title = "VAEKU struct – Hapja e murit"; Width = 940; Height = 560; MinWidth = 760; MinHeight = 460; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Ui.B(Ui.Paper); FontFamily = new FontFamily("Segoe UI"); ShowInTaskbar = false; Ui.Theme(this);
        // majtas në pamje = majtas (ose poshtë) në plan
        var d = i.Wall.B - i.Wall.A; bool vertical = Math.Abs(d.Y) > Math.Abs(d.X); _flip = vertical ? d.Y < 0 : d.X < 0;
        string left = vertical ? "Nga poshtë" : "Majtas", right = vertical ? "Nga lart" : "Djathtas";

        var root = new DockPanel { Margin = new Thickness(16, 12, 16, 14) }; Content = root;
        var head = new StackPanel { Margin = new Thickness(0, 0, 0, 10) }; DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);
        head.Children.Add(Ui.T(i.New ? "Hapje e re në mur" : "Hapja e murit", 18, true));
        head.Children.Add(Ui.T($"{ed.S.Name(i.Wall.E)} · t = {Cm(i.Wall.E.B)} cm · {ed.Level.Name} · muri {Num.F(PlanOpenings.LenOf(i.Wall.E) / 1000, "0.00")} × {Num.F(i.H / 1000, "0.00")} m", 12.5, false, Ui.Sub, new Thickness(0, 2, 0, 0)));

        var foot = new DockPanel { Margin = new Thickness(0, 12, 0, 0) }; DockPanel.SetDock(foot, Dock.Bottom); root.Children.Add(foot);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = Ui.Flat("Anulo"); cancel.IsCancel = true; _ok = Ui.Flat(i.New ? "Vendos hapjen" : "Zbato", primary: true); _ok.IsDefault = true; Id(_ok, "hapja_ok"); btns.Children.Add(cancel); btns.Children.Add(_ok);
        DockPanel.SetDock(btns, Dock.Right); foot.Children.Add(btns);
        if (!i.New) { var del = Ui.Flat("Fshi hapjen", outlineRed: true); del.HorizontalAlignment = HorizontalAlignment.Left; Id(del, "hapja_fshi"); del.Click += (_, _) => { _gone = true; Go(); }; foot.Children.Add(del); }
        else
        {
            var ask = new CheckBox { Content = "hape këtë dritare sa herë klikoj një mur", IsChecked = ed.OpeningAsk, FontSize = 12, VerticalAlignment = VerticalAlignment.Center }; Id(ask, "hapja_pyet");
            ask.Click += (_, _) => ed.OpeningAsk = ask.IsChecked == true; foot.Children.Add(ask);
        }

        var side = new StackPanel { Width = 300, Margin = new Thickness(16, 0, 0, 0) }; DockPanel.SetDock(side, Dock.Right); root.Children.Add(side);
        var kinds = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        foreach (var (k, t) in new[] { ("derë", "Derë"), ("dritare", "Dritare") })
        {
            var r = new RadioButton { Content = t, GroupName = "hapja_lloji", IsChecked = i.Spec.Kind == k, FontSize = 12.5, Margin = new Thickness(0, 0, 18, 0) }; Id(r, "hapja_" + (k == "derë" ? "dere" : "dritare"));
            r.Click += (_, _) =>
            {
                if (i.Spec.Kind == k) return; i.Spec.Kind = k;
                // dera nis nga dyshemeja; dritarja 90 cm mbi të, me të njëjtën majë
                double head0 = i.Spec.Head; i.Spec.Sill = k == "derë" ? 0 : 900; i.Spec.Head = Math.Max(head0, i.Spec.Sill + 600); Fill();
            };
            kinds.Children.Add(r);
        }
        side.Children.Add(kinds);
        Field(side, "Gjerësia", "gjeresia", v => { i.Spec.Width = v; });
        Field(side, "Lartësia", "lartesia", v => { i.Spec.Head = i.Spec.Sill + v; });
        Field(side, "Nga dyshemeja", "dyshemeja", v => { double h = i.Spec.Height; i.Spec.Sill = v; i.Spec.Head = v + h; });
        side.Children.Add(Ui.T("Vendi përgjatë murit", 12.5, true, null, new Thickness(0, 10, 0, 4)));
        Field(side, left, "majtas", v => Shift(v, false)); Field(side, right, "djathtas", v => Shift(v, true));
        var mid = Ui.Flat("Në mes"); mid.Padding = new Thickness(10, 3, 10, 3); mid.HorizontalAlignment = HorizontalAlignment.Left; mid.Margin = new Thickness(110, 2, 0, 0); Id(mid, "hapja_mes");
        mid.Click += (_, _) => { var c = ed.Clear(i); MoveBy((c.Right - c.Left) / 2); Fill(); }; side.Children.Add(mid);
        side.Children.Add(Ui.T("Vlen për", 12.5, true, null, new Thickness(0, 12, 0, 4)));
        foreach (var (all, t) in new[] { (true, "gjithë murin: " + ed.OpeningFloors(i.Wall.E)), (false, "vetëm " + ed.Level.Name) })
        {
            var r = new RadioButton { Content = t, GroupName = "hapja_vlen", IsChecked = ed.All == all, FontSize = 12.5, Margin = new Thickness(0, 2, 0, 2) }; Id(r, all ? "hapja_gjitha" : "hapja_kati"); r.Click += (_, _) => ed.All = all; side.Children.Add(r);
        }
        side.Children.Add(_note);

        _view = new View(this); Id(_view, "hapja_pamja");
        root.Children.Add(new Border { Child = _view, Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), ClipToBounds = true });
        _ok.Click += (_, _) => { ReadAll(); if (_bad.Length == 0) Go(); };
        Fill();
        Loaded += (_, _) => { _box["gjeresia"].Focus(); _box["gjeresia"].SelectAll(); };
    }

    static void Id(DependencyObject o, string id) => AutomationProperties.SetAutomationId(o, id);

    void Field(Panel to, string text, string id, Action<double> set)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
        var l = Ui.T(text, 12.5); l.Width = 110; l.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(l);
        var b = new TextBox { Width = 74, Height = 25, TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center, FontSize = 13, Tag = set }; Id(b, "hapja_" + id); _box[id] = b;
        b.TextChanged += (_, _) => { if (_fill || !Read(b.Text, out var v)) return; set(v * 10); Show(b); };
        b.LostKeyboardFocus += (_, _) => Fill();
        row.Children.Add(b); row.Children.Add(Ui.T("cm", 12, false, Ui.Sub, new Thickness(6, 4, 0, 0))); to.Children.Add(row);
    }
    static bool Read(string s, out double v) => double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);

    void ReadAll() { foreach (var b in _box.Values) if (!Read(b.Text, out _)) { _bad = "shkruaj numra në cm"; Tell(_bad, Ui.Red); return; } Show(null); }

    /// <summary>Largësia majtas (ose djathtas) në pamje: hapja lëviz, përmasat mbeten.</summary>
    void Shift(double v, bool right) { var c = _ed.Clear(_i); bool r = right != _flip; MoveBy(r ? c.Right - v : v - c.Left); }
    void MoveBy(double du) => _i.At = PlanOpenings.At(_i.Wall.E, _i.U + du);

    void Fill() => Show(null);

    /// <summary>Fushat (përveç asaj që po shkruhet), pamja dhe vërejtjet.</summary>
    void Show(TextBox? but)
    {
        _fill = true;
        var c = _ed.Clear(_i); var s = _i.Spec;
        foreach (var (k, v) in new[] { ("gjeresia", s.Width), ("lartesia", s.Height), ("dyshemeja", s.Sill), ("majtas", _flip ? c.Right : c.Left), ("djathtas", _flip ? c.Left : c.Right) })
            if (_box[k] != but) _box[k].Text = Cm(v);
        _fill = false;
        var (err, notes) = _ed.Verify(_i); _bad = err ?? ""; _ok.IsEnabled = err is null;
        if (err is not null) Tell(Up(err), Ui.Red);
        else if (notes.Count > 0) Tell(string.Join("\n", notes.GroupBy(x => x.What).Select(g => "· " + Up($"{g.Key} {string.Join(", ", g.Select(x => x.Value).Distinct())}".Trim()))), notes.Any(x => x.I == Impact.Bad) ? Ui.Red : Color.FromRgb(176, 104, 8));
        else Tell($"Arkitra mbi hapje: {Cm(_i.H - s.Head)} cm. Armimi rreth hapjes dhe arkitra llogariten vetë.", Ui.Sub);
        _view.InvalidateVisual();
    }
    static string Up(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
    void Tell(string s, Color c) { _note.Text = s; _note.Foreground = Ui.B(c); }

    void Go()
    {
        bool ok = _gone ? _ed.DeleteOpening() : _i.New ? _ed.AddOpening(_i.Wall.Id, _i.At, _i.Spec) : _ed.SetOpening(_i.Spec, _i.At);
        if (!ok) { _gone = false; Tell(_ed.Message, Ui.Red); return; }
        if (_i.New) _ed.NewOpening = new OpeningSpec { Width = _i.Spec.Width, Sill = _i.Spec.Sill, Head = _i.Spec.Head, Kind = _i.Spec.Kind };
        DialogResult = true;
    }

    /// <summary>Muri i parë përballë: hapja me kuotat e saj, kolonat dhe muret që e takojnë, hapjet e tjera.</summary>
    sealed class View : FrameworkElement
    {
        readonly OpeningWindow _w; double _sc, _x0, _y0, _drag; bool _on;
        public View(OpeningWindow w) { _w = w; Focusable = false; }
        static readonly Color Blue = Color.FromRgb(21, 101, 192), Concrete = Color.FromRgb(236, 236, 232);
        static readonly Typeface Face = new("Segoe UI");
        FormattedText Ft(string s, double size, Color c) => new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Face, size, Ui.B(c), VisualTreeHelper.GetDpi(this).PixelsPerDip);

        double L => PlanOpenings.LenOf(_w._i.Wall.E);
        double X(double u) => _x0 + (_w._flip ? L - u : u) * _sc;
        double Y(double z) => _y0 - z * _sc;
        Rect R(double u0, double u1, double z0, double z1) => new(new Point(X(u0), Y(z0)), new Point(X(u1), Y(z1)));

        protected override void OnRender(DrawingContext dc)
        {
            var i = _w._i; double H = Math.Max(500, i.H), len = L; if (ActualWidth < 60 || ActualHeight < 60 || len < 1) return;
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
            _sc = Math.Min((ActualWidth - 130) / len, (ActualHeight - 120) / H); _x0 = (ActualWidth - len * _sc) / 2 + 14; _y0 = (ActualHeight + H * _sc) / 2 - 8;
            var ink = new Pen(Ui.B(Ui.Ink), 1.6); var thin = new Pen(Ui.B(Ui.Sub), 0.8);
            dc.DrawRectangle(Ui.B(Concrete), ink, R(0, len, 0, H));
            // dyshemeja dhe soleta sipër
            dc.DrawLine(new Pen(Ui.B(Ui.Ink), 2.4), new Point(X(0) + (_w._flip ? 26 : -26), Y(0)), new Point(X(len) + (_w._flip ? -26 : 26), Y(0)));
            foreach (var o in _w._ed.Around(i).Where(o => o.A > double.MinValue && o.B < double.MaxValue))
            {
                double a = Math.Max(0, o.A), b = Math.Min(len, o.B); if (b - a < 1) continue;
                if (o.E is null) continue;
                dc.DrawRectangle(Ui.B(Color.FromRgb(205, 205, 198)), thin, R(a, b, 0, H));
                var t = Ft(o.What, 11, Ui.Ink); double cx = (X(a) + X(b)) / 2, cy = Y(H / 2);
                dc.PushTransform(new RotateTransform(-90, cx, cy)); if (t.Height < (b - a) * _sc + 6) dc.DrawText(t, new Point(cx - t.Width / 2, cy - t.Height / 2)); dc.Pop();
            }
            double z0 = PlanOpenings.BaseOf(i.Wall.E) - _w._ed.Level.Elev;
            foreach (var o in i.Wall.E.Openings.Where(o => o != i.Was && z0 + o.Head > 0 && z0 + o.Sill < H))
                dc.DrawRectangle(Brushes.White, thin, R(o.Offset, o.Offset + o.Width, Math.Max(0, z0 + o.Sill), Math.Min(H, z0 + o.Head)));
            // hapja
            var s = i.Spec; double u0 = i.U - s.Width / 2, u1 = i.U + s.Width / 2; bool bad = _w._bad.Length > 0; var col = bad ? Ui.Red : Blue; var pen = new Pen(Ui.B(col), 2);
            var r = R(u0, u1, s.Sill, s.Head); dc.DrawRectangle(Brushes.White, pen, r);
            if (s.Kind == "derë") { dc.DrawLine(new Pen(Ui.B(col), 0.8), r.TopLeft, new Point(r.Right, (r.Top + r.Bottom) / 2)); dc.DrawLine(new Pen(Ui.B(col), 0.8), new Point(r.Right, (r.Top + r.Bottom) / 2), r.BottomLeft); }
            else { dc.DrawLine(new Pen(Ui.B(col), 0.8), r.TopLeft, r.BottomRight); dc.DrawLine(new Pen(Ui.B(col), 0.8), r.TopRight, r.BottomLeft); }
            // kuotat: anash dhe gjerësia poshtë, lartësitë djathtas murit
            var c = _w._ed.Clear(i); double yd = Y(0) + 26;
            Dim(dc, new Point(X(u0 - c.Left), yd), new Point(X(u0), yd), Cm(c.Left)); Dim(dc, new Point(X(u0), yd), new Point(X(u1), yd), Cm(s.Width), col); Dim(dc, new Point(X(u1), yd), new Point(X(u1 + c.Right), yd), Cm(c.Right));
            double xd = Math.Max(X(0), X(len)) + 34;
            if (s.Sill > 0.5) Dim(dc, new Point(xd, Y(0)), new Point(xd, Y(s.Sill)), Cm(s.Sill)); Dim(dc, new Point(xd, Y(s.Sill)), new Point(xd, Y(s.Head)), Cm(s.Height), col); if (H - s.Head > 0.5) Dim(dc, new Point(xd, Y(s.Head)), new Point(xd, Y(H)), Cm(H - s.Head));
            foreach (double z in new[] { s.Sill, s.Head }) dc.DrawLine(new Pen(Ui.B(Ui.Line), 1), new Point(Math.Max(r.Left, r.Right) + 3, Y(z)), new Point(xd + 4, Y(z)));
            dc.DrawText(Ft(_w._ed.Level.Name + " " + Num.Level(_w._ed.Level.Elev), 11, Ui.Sub), new Point(6, Y(0) + 4));
        }

        void Dim(DrawingContext dc, Point a, Point b, string s, Color? c = null)
        {
            var col = c ?? Ui.Sub; var p = new Pen(Ui.B(col), 1); double len = (b - a).Length; if (len < 1) return; dc.DrawLine(p, a, b);
            foreach (var q in new[] { a, b }) dc.DrawLine(new Pen(Ui.B(col), 1.6), new Point(q.X - 3.5, q.Y + 3.5), new Point(q.X + 3.5, q.Y - 3.5));
            var t = Ft(s, 12.5, c ?? Ui.Ink); bool v = Math.Abs(b.X - a.X) < 1; var m = new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            if (v) dc.DrawText(t, new Point(m.X + 7, m.Y - t.Height / 2)); else dc.DrawText(t, new Point(m.X - t.Width / 2, m.Y + (t.Width > len - 4 ? 16 : 3)));
        }

        // hapja zvarritet përgjatë murit me maus, me hap 5 cm
        protected override void OnMouseLeftButtonDown(System.Windows.Input.MouseButtonEventArgs e)
        {
            var p = e.GetPosition(this); var i = _w._i; var s = i.Spec; if (!R(i.U - s.Width / 2, i.U + s.Width / 2, s.Sill, s.Head).Contains(p)) return;
            _on = true; _drag = p.X; CaptureMouse(); e.Handled = true;
        }
        protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
        {
            if (!_on || _sc <= 0) return; var p = e.GetPosition(this); double du = (p.X - _drag) / _sc * (_w._flip ? -1 : 1), step = Math.Round(du / 50) * 50; if (Math.Abs(step) < 1) return;
            double half = _w._i.Spec.Width / 2, u = Math.Clamp(_w._i.U + step, Math.Min(half, L / 2), Math.Max(L - half, L / 2)); _w.MoveBy(u - _w._i.U); _drag += step * _sc * (_w._flip ? -1 : 1); _w.Fill();
        }
        protected override void OnMouseLeftButtonUp(System.Windows.Input.MouseButtonEventArgs e) { _on = false; ReleaseMouseCapture(); }
    }
}
