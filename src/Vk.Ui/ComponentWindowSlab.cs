using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Ui;

/// <summary>
/// Skeda "Armimi" e soletave dhe e radierit: tavolina (<see cref="SlabBench"/>) mban gjithë katin, ndaj soleta tjetër e të njëjtit kat hapet
/// menjëherë dhe pa pyetur. Travetat, themelet, pilotat dhe gropat kanë tavolinën e fushave (<see cref="FieldBench"/>).
/// </summary>
public sealed partial class ComponentWindow
{
    static bool SlabKind(string kind) => kind is Components.Slabs or Components.Foundations;
    static bool SlabRef(ComponentItem it) => RebarEditor.Parse(it.Ref)?.Kind == SlabDesign.Kind;
    /// <summary>Soletat ose themeli: tavolina është <see cref="SlabBench"/>, për rreshtat që janë soleta të plota.</summary>
    bool OnSlabs => SlabKind(_kind);
    /// <summary>Dritarja kaloi vetë te fleta, se elementi i zgjedhur (travetë, themel) nuk ka tavolinë: te soleta tjetër kthehet "Armimi".</summary>
    bool _away;

    SlabBench? _slabBench; readonly SlabBenchView _slabView = new(); SlabBenchPanel _slabPanel = null!;

    void SlabPane()
    {
        _slabPanel = new SlabBenchPanel(new EditorView { ButtonsVisible = false, Compact = true }, new StackPanel()) { Guard = Guard, Done = _slabView.Grab, Title = b => _items.FirstOrDefault(i => Mine(i, b))?.Mark ?? SlabBench.Name(b.S) }; _slabView.Guard = Guard; _slabView.SaveAsked += () => Save(); _slabView.Visibility = Visibility.Collapsed;
    }

    /// <summary>Në sfond: hap katin e soletës së zgjedhur (ose të asaj që ishte hapur).</summary>
    void WSlab(Snap snap, string? id)
    {
        if (_wItem is not { } it || !SlabRef(it)) return; var at = _wSession?.Current ?? _wBase!; snap.Slab = (id is null ? null : SlabBench.Open(at, Session.Rules, id)) ?? SlabBench.Open(at, Session.Rules, it.ElementId);
    }

    void TakeSlab(Snap s)
    {
        if (_bench is not null) ShowBench(null);
        if (s.Slab is { } b)
        {
            string at = b.S.Id; if (_slabBench is { } was && !_forget) b.Adopt(was); if (b.S.Id != at) b.GoTo(at); if (s.BenchUnsaved) b.Unsaved(); _noSheets = true; ShowSlab(b);
        }
        else if (s.Fresh || s.Saved) ShowSlab(null);
        _forget = false;
        if (_seg == Bench && !Benched) { _seg = "Fleta"; _away = true; } else if (_away && Benched) { _away = false; _seg = Bench; } else return;
        Segs(); Layout();
    }

    void ShowSlab(SlabBench? b)
    {
        if (_slabBench is not null) _slabBench.Changed -= SlabChanged; _slabBench = b; if (b is not null) b.Changed += SlabChanged; _slabView.Show(b); _slabPanel.Show(b); RefreshRows();
        if (b is { Message.Length: > 0 }) _status.Text = b.Message; else if (b is not null && _status.Text == Hint) _status.Text = Tips;
    }

    void SlabChanged()
    {
        if (_slabBench is not { } b) return; if (b.Dirty && !_dirty) _dirty = true; if (b.Dirty) _model3d = null; if (b.Message.Length > 0) _status.Text = b.Message;
        // klikimi te një soletë tjetër e katit e zgjedh atë edhe te lista
        if (_item is { } now && !Mine(now, b) && _items.FirstOrDefault(i => Mine(i, b)) is { } it) { Follow(it); FillList(); }
        RefreshRows();
    }
    static bool Mine(ComponentItem it, SlabBench b) => SlabRef(it) && (it.ElementId == b.S.Id || it.Ids.Contains(b.S.Id));

    /// <summary>Soletë tjetër e të njëjtit kat: ndryshimet e paruajtura mbeten te tavolina, ndaj nuk ka çfarë të pyetet.</summary>
    bool SameFloor(ComponentItem it)
    {
        if (!OnSlabs || _seg != Bench || _slabBench is not { } b || !SlabRef(it) || !b.Holds(it.ElementId)) return false;
        Follow(it); b.GoTo(it.ElementId); FillList(); _slabView.Grab(); return true;
    }
    void Follow(ComponentItem it) { _item = it; Post(Lvl.Hint, "", () => { _wItem = it; return null; }, mustRun: true); }

    /// <summary>Soleta e zgjedhur hapet te lista në shtresat e katit: klik = vetëm ajo shtresë, Ctrl+klik e shton ose e heq.</summary>
    void FillLayers(StackPanel p)
    {
        if (_slabBench is not { } b || p.Tag is not ComponentItem it || !Mine(it, b)) return;
        foreach (var (row, count, hand, text) in b.Rows())
        {
            if (count == 0) continue; var r = row; bool on = b.Shown.Contains(r); string name = SlabBench.RowName(r); var g = new DockPanel(); g.Children.Add(Ui.Dot(on ? hand > 0 ? Blue : Ui.Red : Color.FromRgb(205, 205, 205), 7));
            g.Children.Add(Ui.T(name, 12, on, on ? Ui.DarkRed : Ui.Ink, new Thickness(7, 0, 0, 0))); g.Children.Add(Ui.T(text + (hand > 0 ? $" · {hand} me dorë" : ""), 11, false, Ui.Sub, new Thickness(6, 0, 0, 0)));
            var x = new Button { Content = g, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 4, 3), BorderThickness = new Thickness(on ? 2 : 0, 0, 0, 0), BorderBrush = Ui.B(Ui.Red), Background = on ? Brushes.White : Brushes.Transparent, Cursor = Cursors.Hand, Focusable = false, ToolTip = "Klik: vetëm kjo shtresë · Ctrl+klik: shtoje ose hiqe" };
            AutomationProperties.SetName(x, "segmenti " + name); AutomationProperties.SetAutomationId(x, $"segmenti{(int)r + 1}"); x.Click += (_, e) => { e.Handled = true; Guard("SHTRESA", () => { bool add = Keyboard.Modifiers.HasFlag(ModifierKeys.Control); if (_seg != Bench) Segment(Bench); b.Show(r, add); _slabView.Grab(); }); }; p.Children.Add(x);
        }
    }
}
