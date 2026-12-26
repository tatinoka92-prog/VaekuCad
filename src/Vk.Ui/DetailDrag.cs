using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Details;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Ui;

/// <summary>
/// Detaji që vjen nga biblioteka mbi një fletë: hija në përmasat e vërteta, rreshtimi me të tjerët dhe vendi ku bie. E njëjta ngjitje vlen edhe kur
/// lëvizet një detaj që është tashmë në fletë.
/// </summary>
sealed class DetailDrag
{
    readonly SheetView _view; readonly Func<Sheet?> _sheet; readonly Func<VkProject?> _model; readonly Func<SheetOptions> _options;
    Sheet? _of; List<(string Key, string Name, Box Box)> _taken = new(); DetailEntry? _e; DetailFigure? _fig; DrawingGroup? _pic; int _ask; Point _last;
    readonly Canvas _far = new() { IsHitTestVisible = false }; public UIElement Far => _far;

    /// <param name="sheet">Fleta e hapur, kur mund të marrë detaje.</param>
    /// <param name="model">Projekti (kopje) nga merren përmasat; thirret në sfond.</param>
    public DetailDrag(SheetView view, Func<Sheet?> sheet, Func<VkProject?> model, Func<SheetOptions>? options = null) { _options = options ?? Session.CopySheetOpt; _view = view; _sheet = sheet; _model = model; view.Snap = Snap; }

    IReadOnlyList<(string Key, string Name, Box Box)> Taken(Sheet s) { if (!ReferenceEquals(s, _of) || _taken.Count(t => t.Key.Length > 0) != _view.Scene?.Boxes.Count) { _taken = DetailDrop.Taken(Session.SheetOpt, s); _of = s; } return _taken; }
    public void Forget() => _of = null;

    (P2 D, IReadOnlyList<(P2 A, P2 B)> Lines, string Text)? Snap(string block, Box b, P2 d)
    {
        if (_sheet() is not { } s || Session.SheetOpt.DetailAt(block) is null) return null; var top = new P2(b.MinX + d.X, b.MaxY + d.Y); var q = DetailDrop.At(s, Taken(s), top, b.W, b.H, 7 / _view.Zoom, block);
        return (new P2(q.Top.X - b.MinX, q.Top.Y - b.MaxY), q.Lines, q.Text);
    }

    /// <summary>Miu lëviz me detajin në dorë (pika e ekranit); null = mbaroi.</summary>
    public void Over(DetailEntry? e, Point screen)
    {
        if (e is null) { _view.Ghost = null; _far.Children.Clear(); _e = null; _ask++; Mouse.OverrideCursor = null; return; }
        _last = screen; if (!ReferenceEquals(e, _e)) { _e = e; Forget(); Figure(e); } Look();
    }

    /// <summary>Figura del menjëherë me përmasat e detajit; ato të projektit vijnë pas pak nga sfondi.</summary>
    void Figure(DetailEntry e)
    {
        int ask = ++_ask; var opt = _options(); if (e.Own && !opt.Own.ContainsKey(e.Id) && new DetailFigure(new(), e, e.Build(new DetailValues(e)), e.Name, "") is var own) { Take(own, Draw(own)); return; }
        var d = new PlacedDetail { Detail = e.Id }; var rules = Session.Rules; var near = _sheet()?.Owners.ToList(); var plain = new DetailFigure(d, e, e.Build(new DetailValues(e, rules)), e.Name, $"1:{e.Scale}"); Take(plain, Draw(plain));
        Task.Run(() =>
        {
            try { if (_model() is not { } p) return; var r = rules.For(p.Info); if (DetailSheet.Figure(d, opt, DetailSources.For(p, r, opt), r, near) is not { } f) return; var g = Draw(f); _view.Dispatcher.BeginInvoke(new Action(() => { if (ask != _ask) return; Take(f, g); Look(); })); }
            catch (Exception ex) { VkLog.Write("DETAJI-HIJA", ex); }
        });
        void Take(DetailFigure f, DrawingGroup g) { _fig = f; _pic = g; }
        DrawingGroup Draw(DetailFigure f) { var g = SheetPainter.Build(f.Draw("+").Items, 0.12); g.Freeze(); return g; }
    }

    void Look()
    {
        if (_e is not { } e || _fig is not { } f || _pic is not { } g) return; if (Place(f, _last) is not { } at) { _view.Ghost = null; Mouse.OverrideCursor = Cursors.SizeAll; Label(e); return; }
        _far.Children.Clear(); Mouse.OverrideCursor = Cursors.Hand; _view.Ghost = new(g, f.W, f.H, at.Top, at.Lines, (f.Scale.Length > 0 ? $"SH. {f.Scale} · " : "") + at.Text, at.Clear || Exact);
    }
    static bool Exact => (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

    DetailDrop? Place(DetailFigure f, Point screen)
    {
        if (_sheet() is not { } s || _view.OnSheet(screen) is not { } q) return null; return DetailDrop.At(s, Taken(s), new P2(q.X - f.W / 2, q.Y + f.H / 2), f.W, f.H, Exact ? 0 : 7 / _view.Zoom, null, Exact);
    }

    /// <summary>Jashtë fletës: vetëm emri pranë miut.</summary>
    void Label(DetailEntry e)
    {
        if (_far.Children.Count == 0) _far.Children.Add(new Border { Child = Ui.T($"{e.Id}  {e.Name}", 12, true, Color.FromRgb(21, 101, 192)), Background = Brushes.White, BorderBrush = Ui.B(Color.FromRgb(21, 101, 192)), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(4), Padding = new Thickness(9, 5, 9, 5) });
        if (PresentationSource.FromVisual(_far) is null) return; var p = _far.PointFromScreen(_last); Canvas.SetLeft(_far.Children[0], p.X + 14); Canvas.SetTop(_far.Children[0], p.Y + 10);
    }

    /// <summary>Lëshimi mbi fletë: cepi lart-majtas, ose null kur vendi është i zënë dhe e gjen programi. false = jashtë fletës.</summary>
    public bool Drop(Point screen, out P2? top)
    {
        top = null; if (_fig is not { } f || Place(f, screen) is not { } at) return false; if (at.Clear || Exact) top = at.Top; return true;
    }
}
