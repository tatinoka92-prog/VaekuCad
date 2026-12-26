using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Shkrimet dhe shënimet e përdoruesit mbi plan: kapen me maus njësoj si elementet (klik, zvarritje, doreza e rrethit rrotullon, katrori te maja e
/// shigjetës e çon te një element tjetër), dhe pamja e shkrimit të ri gjatë vendosjes.
/// </summary>
public sealed partial class PlanCanvas
{
    /// <summary>Klik i dyfishtë mbi një shkrim: hapet për t'u ndryshuar.</summary>
    public event Action<string>? TextOpened;
    /// <summary>Maja e shigjetës u zvarrit te pika (mm plani).</summary>
    public event Action<string, P2>? TextPointed;
    /// <summary>Teksti që po shkruhet tani, për pamjen mbi plan; null = kutia e shkrimit është e mbyllur.</summary>
    public string? TextLive { get => _textLive; set { _textLive = value; InvalidateVisual(); } }
    string? _textLive;
    IReadOnlyList<Prim>? _hold;
    /// <summary>Mban në ekran shkrimin e sapo vendosur derisa të vijë plani i ri.</summary>
    public void Hold(IReadOnlyList<Prim>? l) { _hold = l; InvalidateVisual(); }

    /// <summary>Sa pika ekrani janë mm letre.</summary>
    public double Px(double paper) => paper * _zoom;

    bool TextFree(PlanEditor ed) => !NotesMode && ed.Tool == PlanTool.Select && !ed.Busy;
    string? TextUnder(PlanEditor ed, Point p) => TextFree(ed) ? _pick.At(ToPaper(p), 3 / _zoom, PlanNotes.Own) ?? _pick.At(ToPaper(p), 3 / _zoom, PlanNotes.Mine) : null;
    /// <summary>Maja e shigjetës së shënimit të zgjedhur, në ekran.</summary>
    Point? TipAt() => _notes.Count == 1 && _pick.Info.TryGetValue(_notes[0], out var i) && i.Tip is { } t ? new Point(_pan.X + t.X * _zoom, _pan.Y - t.Y * _zoom) : null;

    /// <summary>Kur zgjidhet një element ose nis një mjet, shkrimi lëshohet.</summary>
    void TextFollow() { if (!NotesMode && _notes.Count > 0 && Ed is { } ed && (ed.Tool != PlanTool.Select || ed.Sel.Count > 0 || ed.SelLines.Count > 0)) { _notes.Clear(); NotePicked?.Invoke(); } }

    /// <summary>Klik mbi një shkrim ose mbi dorezat e tij: true = e mori shkrimi.</summary>
    bool TextDown(PlanEditor ed, Point p, bool more, int clicks)
    {
        if (!TextFree(ed)) return false; _noteDrag = default;
        if (TipAt() is { } t && (t - p).Length <= 8) { _mode = Drag.TextTip; CaptureMouse(); return true; }
        if (_notes.Count > 0 && Handle() is { } g && (g.At - p).Length <= 10) { _mode = Drag.NoteTurn; _noteDeg = _pick.Pose(Note!).Rot; CaptureMouse(); return true; }
        if (TextUnder(ed, p) is not { } hit) { if (_notes.Count > 0 && !more) PickNotes(Array.Empty<string>()); return false; }
        if (clicks == 2 && PlanNotes.ClassOf(hit) == PlanNotes.Own) { _mode = Drag.None; PickNote(hit); TextOpened?.Invoke(hit); return true; }
        if (ed.Sel.Count > 0 || ed.SelLines.Count > 0) ed.Select(Array.Empty<string>()); if (_axSel.Count > 0) PickAxes(Array.Empty<string>());
        _mode = Drag.Note; _keep = false; CaptureMouse();
        if (more) { if (!_notes.Remove(hit)) _notes.Add(hit); else _mode = Drag.None; }
        else if (_notes.Contains(hit)) { _keep = _notes.Count > 1; HitDim(p); InvalidateVisual(); return true; }
        else { _notes.Clear(); _notes.Add(hit); }
        HitDim(p);
        if (_mode == Drag.None) ReleaseMouseCapture(); NotePicked?.Invoke(); InvalidateVisual(); return true;
    }

    /// <summary>Kursori mbi shkrimin; edhe elementi poshtë tij nuk ndriçohet.</summary>
    Cursor? TextCursor(PlanEditor ed, Point p)
    {
        if (!TextFree(ed)) { if (!NotesMode && _noteHover is not null) { _noteHover = null; InvalidateVisual(); } return null; }
        bool grip = TipAt() is { } t && (t - p).Length <= 8 || _notes.Count > 0 && Handle() is { } g && (g.At - p).Length <= 10; var n = grip ? null : TextUnder(ed, p);
        if (n != _noteHover) { _noteHover = n; InvalidateVisual(); } if ((n is not null || grip) && _hover is not null) { _hover = null; InvalidateVisual(); }
        return grip ? Cursors.Hand : n is not null ? Cursors.SizeAll : null;
    }

    void TextUp(Point p) { if (_moved && Note is { } n) TextPointed?.Invoke(n, ToModel(p)); }

    /// <summary>Shkrimet e zgjedhura, shkrimi i ri nën maus dhe ai që po shkruhet.</summary>
    void DrawTexts(DrawingContext dc, PlanEditor ed)
    {
        if (_hold is not null) Ghost(dc, _hold);
        if (ed.Tool == PlanTool.Select && (_notes.Count > 0 || _noteHover is not null || _mode is Drag.Note or Drag.NoteTurn)) DrawNotes(dc);
        if (_mode == Drag.TextTip && _moved && Note is { } n)
        {
            var q = ToModel(_mouse); Target(dc, ed, q); if (ed.Pointed(n, q, Tol * 0.4) is { } moved) Ghost(dc, moved.Ghost(ed.S.Live, Scale)); Dot(ToPx(q));
        }
        else if (TipAt() is { } t && _mode is not (Drag.Note or Drag.NoteTurn)) Dot(t);
        if (ed.Tool != PlanTool.Text) return;
        if (ed.TextDraft is { } d) { Draw(d, _textLive is { Length: > 0 } s ? s : " "); return; }
        if (!_inside) return;
        if (ed.TextPick) { Target(dc, ed, ToModel(_mouse)); return; }
        if (ed.TextAt(ToModel(_mouse), ed.TextKind == TextKind.Arrow ? "Shënimi" : "Shkrimi") is { } g) Draw(g, g.Text);
        void Draw(PlanText x, string text) { var c = x.Copy(); var h = c.Hook(Scale); c.Text = text; c.Hang(h, Scale); Ghost(dc, c.Ghost(ed.S.Live, Scale)); }
        void Dot(Point at) => dc.DrawRectangle(Br(Blue), Pn(Colors.White, 1), Sq(at, 4.5));
    }

    /// <summary>Elementi ku do tregojë shigjeta.</summary>
    void Target(DrawingContext dc, PlanEditor ed, P2 q) { if (ed.Lv.At(q, Tol * 0.4).FirstOrDefault() is { } e) dc.DrawGeometry(e.Plate ? null : Br(Blue, 0.10), Pn(Blue, 1.8), Shape(e.Poly)); }
}
