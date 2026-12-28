using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core.Checks;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Skeda "Armimi" e kolonave: tavolina (<see cref="ColumnBench"/>) mban vlerat e katit të hapur; paneli djathtas dhe vizatimi
/// ndryshojnë të njëjtat vlera. Kati tjetër hapet pa pyetur për ruajtje: ndryshimet e paruajtura e ndjekin kolonën
/// (<see cref="ColumnCarry"/>) dhe shkojnë te projekti me një "Ruaj ndryshimet".
/// </summary>
public sealed partial class ComponentWindow
{
    ColumnBench? _colBench; readonly ColumnBenchView _colView = new();
    /// <summary>Rillogaritja që erdhi gjatë një tërheqjeje me maus: shfaqet kur lëshohet miu.</summary>
    ColumnBench? _colNext;

    /// <summary>Ctrl+Z dhe Ctrl+Y vlejnë për vizatimin te "Armimi" edhe kur tastet i ka lista ose një buton (jo një fushë me shkrim).</summary>
    void ToBench(KeyEventArgs e)
    {
        if (e.Key is not (Key.Z or Key.Y) || Keyboard.Modifiers != ModifierKeys.Control || Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase) return;
        var was = Keyboard.FocusedElement; Grab(); if (Keyboard.FocusedElement is not UIElement c || ReferenceEquals(c, was)) return;
        c.RaiseEvent(new KeyEventArgs(e.KeyboardDevice, e.InputSource, e.Timestamp, e.Key) { RoutedEvent = Keyboard.KeyDownEvent }); e.Handled = true;
    }

    void Grab() { if (Col) _colView.Grab(); else if (OnWalls) _wallView.Grab(); else if (OnFields) _fieldView.Grab(); else if (OnSlabs) _slabView.Grab(); else _benchView.Grab(); }

    /// <summary>Gjatë hapjes së një elementi ose kati tjetër asgjë nuk ndryshohet: ndryshimi do të humbte.</summary>
    void Hold(bool on) { _right.IsEnabled = !on; _benchView.IsHitTestVisible = !on; _wallView.IsHitTestVisible = !on; _slabView.IsHitTestVisible = !on; _colView.Held = on; }

    void FromColumnPanel(Dictionary<string, string> vals) { if (_colBench is { } b) { _status.Text = Tips; b.FromPanel(vals); } else PostUpdate(vals); }

    // ================================================================= shfaqja

    void TakeColumn(Snap s)
    {
        if (s.Col is { } b)
        {
            _noSheets = true; if (_colBench is { } was)
            {
                if (_colView.Dragging && !s.Fresh && !s.Saved && was.Ref == b.Ref) { _colNext = b; return; }
                if (!_forget) b.Adopt(was, s.Saved);
            }
            ShowColumn(b);
        }
        else if (s.HasSession) ShowColumn(null);
        _forget = false;
    }

    void ShowColumn(ColumnBench? b)
    {
        if (_colBench?.Ref != b?.Ref) _colPanel.Copy.Reset(); _colNext = null; if (_colBench is { } was) { was.Changed -= ColumnChanged; was.Edited -= ColumnEdited; was.Jump -= ColumnJump; }
        _colBench = b; if (b is not null) { b.Changed += ColumnChanged; b.Edited += ColumnEdited; b.Jump += ColumnJump; } _colView.Show(b); _colPanel.Copy.List = () => b is { Locked.Length: 0 } && (_colPanel.Copy.Open || b.Also.Count > 0) ? Copies(b) : null; RefreshRows(); if (b is not null && _status.Text == Hint) _status.Text = Tips;
    }

    void ColumnChanged()
    {
        if (_colBench is { Message.Length: > 0 } b) _status.Text = b.Message;
        _colPanel.Copy.Look(); RefreshRows();
    }
    /// <summary>Kolonat e tjera me të njëjtin seksion te katet ku vlen ndryshimi.</summary>
    static CopyList Copies(ColumnBench b)
    {
        var (fit, others) = b.Targets(); static string Key(ColumnTarget t) => string.Join("|", t.Axes); var by = fit.ToDictionary(Key); string what = b.Scope == EditSession.ColAll ? "gjithë kolona, kat për kat" : b.Scope == EditSession.ColSame ? "katet me të njëjtin seksion" : $"vetëm kati {b.St.BaseName}";
        return new CopyList(fit.Select(t => new CopyRow(Key(t), $"{t.Mark}{(t.Axes.Count > 1 ? $" ×{t.Axes.Count}" : "")} · {t.Section}", "akset " + string.Join(", ", t.Axes), "akset " + string.Join(", ", t.Axes.Take(6)) + (t.Axes.Count > 6 ? "…" : "") + (t.Hand ? " · ka armim me dorë" : ""), t.Axes.Count, () => b.TryOn(t))).ToList(), $"Kopjohet: {what} (ndryshohet te \"Vlen për\").",
            others > 0 ? $"{others} {(others == 1 ? "kolonë tjetër nuk e merr" : "kolona të tjera nuk e marrin")} dot: kanë seksion tjetër te këto kate, ose hekur nga Revit." : "", $"Asnjë kolonë tjetër nuk ka seksionin e {b.Mark} te këto kate.", "kolonë", "kolona",
            b.Also.Count, fit.Where(t => t.Axes.All(b.Also.Contains)).Select(Key).ToList(), keys => b.CopyTo(keys.Select(k => by[k])));
    }

    void ColumnEdited() { if (_colBench is { } b) PostUpdate(new Dictionary<string, string>(b.Values)); }
    /// <summary>Zbrapsja prek një kat tjetër: hapet ai kat me gjendjen e kolonës në atë çast.</summary>
    void ColumnJump(ColState to) => PostStorey(to.Ref, () => (to.Carry, to.Values), true);

    // ================================================================= katet

    /// <summary>Kati tjetër i kolonës, bashkë me ndryshimet e paruajtura.</summary>
    void OpenStorey(int i)
    {
        if (_colBench is not { } b || _session is not { } from || i < 0 || i >= b.S.Storeys.Count) return; if (i == b.I) { Grab(); return; }
        var vals = new Dictionary<string, string>(b.Values); bool dirty = _dirty;
        PostStorey(b.RefOf(i), () => { if (!dirty) return (null, null); if (!Same(vals, from.Values)) from.Update(vals); return (from.Carry(), null); }, dirty);
    }
    void PostStorey(string reference, Func<(ColumnCarry? Carry, Dictionary<string, string>? Values)> state, bool unsaved)
    {
        if (_item is null) return; var it = _item; var opt = CloneOpt(); Hold(true); _model3d = null;
        Post(Lvl.Open, "duke hapur katin…", () => { var (carry, values) = state(); var snap = new Snap { KeepView = true, Unsaved = unsaved }; WOpen(snap, it, reference, opt, carry: carry, values: values); return snap; });
    }

    /// <summary>Kolona e zgjedhur hapet te lista në katet e saj, nga lart poshtë si në vizatim.</summary>
    void FillStoreys(StackPanel p)
    {
        if (_colBench is not { } b || p.Tag is not ComponentItem it || !it.Ids.Contains(b.St.Col.Id)) return;
        for (int k = b.S.Storeys.Count - 1; k >= 0; k--)
        {
            int i = k; bool on = i == b.I, hand = b.HandAt(i); var st = b.State(i); string name = b.S.Storeys[i].BaseName; var g = new DockPanel(); g.Children.Add(Ui.Dot(st == Status.Fail ? Ui.Red : st == Status.NoRebar ? Ui.Grey : hand ? Blue : Ui.Green, 7));
            g.Children.Add(Ui.T(name, 12, true, on ? Ui.DarkRed : Ui.Ink, new Thickness(7, 0, 0, 0))); g.Children.Add(Ui.T(b.StoreyText(i) + (hand ? " · me dorë" : ""), 11, false, Ui.Sub, new Thickness(6, 0, 0, 0)));
            var x = new Button { Content = g, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 4, 3), BorderThickness = new Thickness(on ? 2 : 0, 0, 0, 0), BorderBrush = Ui.B(Ui.Red), Background = on ? Brushes.White : Brushes.Transparent, Cursor = Cursors.Hand, Focusable = false };
            AutomationProperties.SetName(x, "segmenti " + name); AutomationProperties.SetAutomationId(x, $"segmenti{i + 1}"); x.Click += (_, e) => { e.Handled = true; Guard("KATI", () => { if (_seg != Bench) Segment(Bench); OpenStorey(i); }); }; p.Children.Add(x);
        }
    }
}
