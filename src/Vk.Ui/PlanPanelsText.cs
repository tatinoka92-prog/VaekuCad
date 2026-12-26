using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Shkrimi i lirë dhe shënimi me shigjetë që i bën përdoruesi: butonat "Shkrim" dhe "Shënim", kutia e shkrimit mbi plan (Enter mbaron,
/// Shift+Enter rresht i ri, Esc anulon) dhe paneli i shkrimit të zgjedhur.
/// </summary>
public sealed partial class PlanWindow
{
    static readonly double[] TextSizes = { 2, 2.5, 3.5, 5 };
    TextBox? _tbox; string? _tnote; PlanText? _tat; bool _tclosing;

    void Write(TextKind k) { CloseText(true); _ed.TextKind = k; Tool(PlanTool.Text); }

    // ================================================================= kutia e shkrimit mbi plan

    /// <summary>Hap kutinë te vendi i shkrimit; <paramref name="note"/> = shkrimi që ndryshon, null = shkrim i ri.</summary>
    void OpenText(PlanText t, string? note)
    {
        CloseText(true); _tat = t; _tnote = note; _cv.TextLive = t.Text;
        var b = new TextBox
        {
            Text = t.Text, AcceptsReturn = true, MinWidth = 96, FontFamily = new FontFamily("Arial"), FontSize = Math.Clamp(_cv.Px(t.H) * 1.38, 12, 44), Background = Brushes.White, BorderBrush = Ui.B(Blue), BorderThickness = new Thickness(1.5),
            Padding = new Thickness(3, 2, 3, 2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, ToolTip = "Enter mbaron · Shift+Enter rresht i ri · Esc anulon",
        };
        AutomationProperties.SetAutomationId(b, "shkrimiKutia"); _tbox = b;
        b.TextChanged += (_, _) => _cv.TextLive = b.Text; b.SizeChanged += (_, _) => PlaceText();
        b.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { e.Handled = true; Guard("SHKRIMI", () => CloseText(false)); _cv.Focus(); }
            else if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0) { e.Handled = true; Guard("SHKRIMI", () => CloseText(true)); _cv.Focus(); }
        };
        // dritarja që humbet fokusin (Alt+Tab) ose menuja e kutisë nuk e mbyll shkrimin
        b.LostKeyboardFocus += (_, e) => { if (!(e.NewFocus is null || e.NewFocus is ContextMenu || e.NewFocus is MenuItem)) Guard("SHKRIMI", () => CloseText(true)); };
        _views.Children.Add(b); PlaceText(); Prompt();
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() => { if (_tbox != b) return; b.Focus(); b.SelectAll(); }));
    }

    /// <summary>Kutia ndjek planin kur zmadhohet; rri mbi vendin ku del shkrimi.</summary>
    void PlaceText()
    {
        if (_tbox is not { } b || _tat is not { } t) return; var (shift, _) = t.Shift(_s.Live); var p = _cv.ToPx(t.Hook(_cv.Scale) + shift); double w = b.ActualWidth, h = b.ActualHeight;
        double x = t.ToRight ? p.X - 5 : p.X - w + 5, y = t.Frame ? p.Y - h / 2 : t.Tip is null ? p.Y - b.FontSize * 0.6 - 4 : p.Y - h + 3;
        b.Margin = new Thickness(Math.Clamp(x, 0, Math.Max(0, _views.ActualWidth - w)), Math.Clamp(y, 0, Math.Max(0, _views.ActualHeight - h)), 0, 0);
    }

    /// <summary>Mbyll kutinë; <paramref name="keep"/> = teksti ruhet.</summary>
    void CloseText(bool keep)
    {
        if (_tbox is not { } b || _tclosing) return; _tclosing = true;
        try
        {
            string text = b.Text; var note = _tnote; _tbox = null; _tat = null; _tnote = null; _views.Children.Remove(b); _cv.TextLive = null;
            if (note is not null) { if (keep) _ed.SetText(note, text); } else _ed.TextEnd(keep ? text : "");
        }
        finally { _tclosing = false; }
        Prompt();
    }

    void EditText(string note) { if (_s.Notes.TextOf(note) is { } t) OpenText(t.Copy(), note); }

    /// <summary>Shkrimet ndryshuan: i riu mbetet në ekran derisa të vijë plani i ri.</summary>
    void TextsChanged()
    {
        if (_ed.Tool == PlanTool.Text && _s.Notes.Texts.LastOrDefault() is { } t) _cv.Hold(t.Ghost(_s.Live, _cv.Scale));
        NotesChanged(); Say(_ed.Message);
    }

    /// <summary>Tastet e shkrimit të zgjedhur kur kapen elementet: si te "Shënimet", plus Enter = ndrysho dhe Ctrl+C = kopje.</summary>
    bool TextKey(Key k, bool shift, bool ctrl)
    {
        if (_cv.NotesMode || _cv.Notes.Count == 0 || _ed.Tool != PlanTool.Select || _ed.Busy) return false;
        if (ctrl) { if (k != Key.C) return false; CopyTexts(); return true; }
        if (k == Key.Enter && _cv.Notes.Count == 1 && _s.Notes.TextOf(_cv.Note!) is not null) { EditText(_cv.Note!); return true; }
        return NoteKey(k, shift);
    }
    void CopyTexts() { var made = _ed.CopyTexts(_cv.Notes); if (made.Count > 0) _pickAfter = made; }
    /// <summary>Shkrimet që zgjidhen sapo të vijë plani i ri.</summary>
    List<string>? _pickAfter;

    // ================================================================= paneli

    UIElement Sizes(double now, Action<double> set) => Line(new UIElement[] { Dbl("shkrimiH", now, v => set(Math.Round(v, 2)), 1, 10), Unit("mm") }.Concat(TextSizes.Select(h =>
    {
        var b = Ui.Flat(Num.F(h, "0.#")); b.Padding = new Thickness(6, 2, 6, 2); b.Margin = new Thickness(4, 0, 0, 0); b.ToolTip = "Lartësia në letër"; b.Focusable = false; AutomationProperties.SetAutomationId(b, "shkrimiH" + Num.F(h, "0.#").Replace(".", "_"));
        if (Math.Abs(h - now) < 0.01) { b.BorderBrush = Ui.B(Ui.Red); b.Foreground = Ui.B(Ui.Red); } b.Click += (_, _) => Guard("SHKRIMI", () => set(h)); return (UIElement)b;
    })).ToArray());

    void NewTextPanel(Action<Action> set)
    {
        bool arrow = _ed.TextKind == TextKind.Arrow; var c = Card(arrow ? "Shënimi" : "Shkrimi");
        c.Children.Add(Ui.Row("Lloji", Chips(("I lirë", "shkrimILire", !arrow, () => set(() => _ed.TextKind = TextKind.Free)), ("Me shigjetë", "shkrimShigjete", arrow, () => set(() => _ed.TextKind = TextKind.Arrow))), null, LabelW));
        c.Children.Add(Ui.Row("Lartësia", Sizes(_ed.TextH, h => set(() => _ed.TextH = h)), null, LabelW));
        c.Children.Add(Ui.Row("Këndi", Line(Deg("shkrimiKendi", _ed.TextAngle, a => set(() => _ed.TextAngle = a)), Unit("°"), GridAngles(a => set(() => _ed.TextAngle = a))), null, LabelW));
        c.Children.Add(Check("me kornizë", "shkrimiKornize", _ed.TextFrame, v => set(() => _ed.TextFrame = v))); c.Children.Add(Check("del në çdo kat", "shkrimiKate", _ed.TextAll, v => set(() => _ed.TextAll = v)));
        c.Children.Add(Hint(arrow ? "Kliko elementin ku tregon shigjeta, pastaj vendin e shkrimit, dhe shkruaj. Shënimi mbetet i lidhur: kur elementi lëviz, lëviz edhe ai." : "Kliko vendin dhe shkruaj. Enter mbaron, Shift+Enter rresht i ri."));
        c.Children.Add(Hint("Del njësoj në fletë, DWG dhe PDF. Më vonë: klik e zgjedh, klik i dyfishtë e ndryshon."));
    }

    /// <summary>Shkrimet e zgjedhura: teksti, madhësia, këndi, korniza, shigjeta.</summary>
    void TextsPanel()
    {
        var l = _cv.Notes.Select(_s.Notes.TextOf).OfType<PlanText>().ToList(); if (l.Count == 0) { var dl = _cv.Notes.Select(_s.Notes.DimOf).OfType<PlanDim>().ToList(); if (dl.Count > 0) DimsPanel(dl); return; } var t = l[0]; bool one = l.Count == 1;
        _rightHead.Children.Add(Line(Ui.T(!one ? $"{l.Count} shkrime" : t.Tip is null ? "Shkrim" : "Shënim", 16, true), Ui.T(one ? t.All ? "në çdo kat" : _level.Name : "", 12, false, Ui.Sub, new Thickness(10, 3, 0, 0)))); TextCards(l);
        var del = Ui.Flat("Fshi (Del)", outlineRed: true); del.Click += (_, _) => Guard("SHKRIMI", () => NoteKey(Key.Delete, false)); AutomationProperties.SetAutomationId(del, "shkrimiFshi");
        var cp = Ui.Flat("Kopjo (Ctrl+C)"); cp.Click += (_, _) => Guard("SHKRIMI", CopyTexts); cp.Margin = new Thickness(8, 0, 0, 0); _rightFoot.Children.Add(Line(del, cp));
    }

    void TextCards(IReadOnlyList<PlanText> l)
    {
        var t = l[0]; bool one = l.Count == 1; void Each(Action<PlanText> f, string say = "") => Guard("SHKRIMI", () => { _ed.EditTexts(n => { foreach (var x in l) if (n.TextOf(x.Key) is { } y) f(y); }, say); });
        // madhësia ndryshon nga pika e kapjes: fillimi i shkrimit rri në vend
        void Keep(Action<PlanText> f) => Each(x => { var h = x.Hook(_cv.Scale); f(x); x.Hang(h, _cv.Scale); });
        if (one)
        {
            var c = Card("Teksti", "klik i dyfishtë te plani");
            var b = new TextBox { Text = t.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 50, MaxHeight = 160, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(4, 3, 4, 3), FontSize = 13 }; AutomationProperties.SetAutomationId(b, "shkrimiTeksti");
            b.LostKeyboardFocus += (_, e) => { if (!(e.NewFocus is null || e.NewFocus is ContextMenu || e.NewFocus is MenuItem) && b.Text.Trim().Length > 0) Guard("SHKRIMI", () => _ed.SetText(t.Key, b.Text)); }; b.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; b.Text = t.Text; _cv.Focus(); } }; c.Children.Add(b);
        }
        var p = Card("Pamja");
        p.Children.Add(Ui.Row("Lartësia", Sizes(t.H, h => Keep(x => x.H = h)), null, LabelW));
        p.Children.Add(Ui.Row("Këndi", Line(Deg("shkrimiKendi", t.Angle, a => Each(x => x.Angle = PlanNotePick.Upright(a))), Unit("°"), GridAngles(a => Each(x => x.Angle = PlanNotePick.Upright(a)))), null, LabelW));
        p.Children.Add(Check("me kornizë", "shkrimiKornize", l.All(x => x.Frame), v => Each(x => x.Frame = v))); p.Children.Add(Check("del në çdo kat", "shkrimiKate", l.All(x => x.All), v => Each(x => { x.All = v; if (!v) x.Level = _level.Id; })));
        if (!one) return;
        var s = Card("Shigjeta");
        if (t.Tip is { } tip)
        {
            string at = t.El is null ? "një pikë e planit" : _s.Live.Elements.FirstOrDefault(e => e.Id == t.El) is { } e ? $"{_s.Name(e)} · {Describe(e)}" : "elementi nuk është më"; s.Children.Add(Ui.Row("Tregon te", Ui.T(at, 12.5, true), null, LabelW));
            s.Children.Add(Ui.Row("Mbaron me", Chips(("Shigjetë", "shkrimiMaje", !t.Dot, () => Each(x => x.Dot = false)), ("Pikë", "shkrimiPike", t.Dot, () => Each(x => x.Dot = true))), null, LabelW));
            s.Children.Add(Hint("Zvarrit katrorin blu te maja për ta çuar te një element tjetër.")); s.Children.Add(Link("Hiq shigjetën", "shkrimiPaShigjete", () => _ed.PointText(t.Key, null)));
        }
        else { s.Children.Add(Hint("Shkrim i lirë, pa shigjetë.")); s.Children.Add(Link("Shto shigjetë", "shkrimiMeShigjete", () => _ed.PointText(t.Key, t.At + new P2(-12, -14) * _cv.Scale))); }
    }
}
