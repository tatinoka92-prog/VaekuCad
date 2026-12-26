using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core.Checks;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Skeda "Armimi" e mureve, e kafazit dhe e bazamentit: tavolina (<see cref="WallBench"/>) mban gjithë murin me katet e tij, ndaj kati
/// tjetër hapet menjëherë. Të gjitha ndryshimet e murit shkojnë te projekti me një "Ruaj ndryshimet".
/// </summary>
public sealed partial class ComponentWindow
{
    WallBench? _wallBench; readonly WallBenchView _wallView = new(); WallBenchPanel _wallPanel = null!; readonly EditorView _wallFields = new() { ButtonsVisible = false, Compact = true };

    void WallPane()
    {
        var reset = Ui.Flat("Kthe automatikun"); reset.HorizontalAlignment = HorizontalAlignment.Left; reset.Margin = new Thickness(0, 6, 0, 0); reset.ToolTip = "Kthen vlerat e mësipërme te ato që zgjedh programi (ruhet me \"Ruaj ndryshimet\").";
        reset.Click += (_, _) =>
        {
            if (_session is null) return; var v = _values.Where(kv => EditSession.Meta(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
            PostUpdate(v).ContinueWith(t => { if (t.Result is { } ev) _wallFields.ShowView(ev, keepEditors: false); }, TaskScheduler.FromCurrentSynchronizationContext());
        };
        // rrjeta, skajet dhe stafat ndryshohen te vizatimi: këtu mbeten vetëm NEd dhe vlerat e vëna më parë me dorë
        _wallFields.Only = f => f.Key == "NEd" || f.Manual; _wallFields.UpdateAsync = PostUpdate; _wallPanel = new WallBenchPanel(_wallFields, reset) { Guard = Guard, Done = _wallView.Grab }; _wallView.Guard = Guard; _wallView.SaveAsked += () => Save(); _wallView.Visibility = Visibility.Collapsed;
    }

    /// <summary>Vlerat e programit: ato që duken te paneli dhe zgjedhja e shtrirjes, që nuk është armim.</summary>
    Dictionary<string, string> Program(EditorView f) { var v = f.Read(); foreach (var (k, x) in _values) if (EditSession.Meta(k)) v.TryAdd(k, x); return v; }

    void TakeWall(Snap s)
    {
        if (_bench is not null) ShowBench(null);
        if (s.Wall is { } b)
        {
            if (_wallBench is { } was && !_forget) b.Adopt(was); if (s.BenchSpan is { } i) b.GoTo(i); if (s.BenchUnsaved) b.Unsaved(); _noSheets = true; ShowWall(b);
        }
        else if (s.Fresh || s.Saved) ShowWall(null);
        _forget = false;
    }

    void ShowWall(WallBench? b)
    {
        if (_wallBench is not null) _wallBench.Changed -= WallChanged; _wallBench = b; if (b is not null) b.Changed += WallChanged; _wallView.Show(b); _wallPanel.Show(b); RefreshRows();
        if (b is { Message.Length: > 0 }) _status.Text = b.Message; else if (b is not null && _status.Text == Hint) _status.Text = Tips;
    }

    void WallChanged()
    {
        if (_wallBench is not { } b) return; if (b.Dirty && !_dirty) _dirty = true; if (b.Dirty) _model3d = null; if (b.Message.Length > 0) _status.Text = b.Message;
        RefreshRows();
    }

    /// <summary>Muri i zgjedhur hapet te lista në katet e tij, nga lart poshtë si në vizatim.</summary>
    void FillWall(StackPanel p)
    {
        if (_wallBench is not { } b || p.Tag is not ComponentItem it || !it.Ids.Contains(b.St.El.Id)) return;
        for (int k = b.Pl.Levels.Count - 1; k >= 0; k--)
        {
            int i = k; bool on = i == b.I, hand = b.HandAt(i); var st = b.State(i); string name = b.Pl.Levels[i].St.BaseName; var g = new DockPanel(); g.Children.Add(Ui.Dot(st == Status.Fail ? Ui.Red : st == Status.NoRebar ? Ui.Grey : hand ? Blue : Ui.Green, 7));
            g.Children.Add(Ui.T(name, 12, true, on ? Ui.DarkRed : Ui.Ink, new Thickness(7, 0, 0, 0))); g.Children.Add(Ui.T(b.StoreyText(i) + (hand ? " · me dorë" : ""), 11, false, Ui.Sub, new Thickness(6, 0, 0, 0)));
            var x = new Button { Content = g, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 4, 3), BorderThickness = new Thickness(on ? 2 : 0, 0, 0, 0), BorderBrush = Ui.B(Ui.Red), Background = on ? Brushes.White : Brushes.Transparent, Cursor = Cursors.Hand, Focusable = false };
            AutomationProperties.SetName(x, "segmenti " + name); AutomationProperties.SetAutomationId(x, $"segmenti{i + 1}"); x.Click += (_, e) => { e.Handled = true; Guard("KATI", () => { if (_seg != Bench) Segment(Bench); b.GoTo(i); _wallView.Grab(); }); }; p.Children.Add(x);
        }
    }
}
