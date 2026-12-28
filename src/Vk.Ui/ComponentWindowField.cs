using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Ui;

/// <summary>
/// Skeda "Armimi" e shkallëve, rampave, pishinave, themeleve, pilotave, kokave, gropave dhe travetave: tavolina (<see cref="FieldBench"/>) mban vlerat e panelit; çdo ndryshim rillogaritet në sfond dhe kthehet si tavolinë e
/// re me të njëjtën zgjedhje dhe zbrapsje. Projekti ndryshon me "Ruaj ndryshimet".
/// </summary>
public sealed partial class ComponentWindow
{
    static readonly HashSet<string> FieldKinds = new() { StairDesign.Kind, RampDesign.Kind, PoolDesign.Kind, PitDesign.Kind, PileDesign.Kind, CapDesign.Kind, Footings.Kind, JoistDesign.Kind };
    static bool FieldTab(string kind) => kind is Components.Stairs or Components.Ramps or Components.Pools;
    static bool FieldRef(ComponentItem it) => RebarEditor.Parse(it.Ref)?.Kind is { } k && FieldKinds.Contains(k);
    /// <summary>Elementi i hapur e ka armimin te <see cref="FieldBench"/>.</summary>
    bool OnFields => _item is { } it ? FieldRef(it) : FieldTab(_kind);
    /// <summary>A ka elementi skedën "Armimi": te soletat dhe shkallët jo çdo rresht (shkalla helikoidale, për shembull, nuk armohet vetë).</summary>
    static bool BenchFor(string kind, ComponentItem? it) => HasBench(kind) && (it is null || !SlabKind(kind) && !FieldTab(kind) || SlabRef(it) || FieldRef(it));

    FieldBench? _fieldBench; readonly FieldBenchView _fieldView = new(); FieldBenchPanel _fieldPanel = null!;

    void FieldPane()
    {
        _fieldPanel = new FieldBenchPanel { Guard = Guard, Done = _fieldView.Grab }; _fieldView.Guard = Guard; _fieldView.SaveAsked += () => Save(); _fieldView.Visibility = Visibility.Collapsed;
    }

    void TakeField(Snap s)
    {
        if (_bench is not null) ShowBench(null); if (s.FieldJob < _fieldJob) return;      // vlerat ndryshuan prapë ndërkohë: vjen llogaritja tjetër
        if (s.Field is { } b)
        {
            _noSheets = true; if (_fieldBench is { } was) { if (was.Drag is not null && was.Ref == b.Ref && !s.Fresh && !s.Saved) { _fieldNext = b; return; } if (!_forget) b.Adopt(was); } ShowField(b);
        }
        else if (s.HasSession) ShowField(null);
        _forget = false; Away();
    }

    void ShowField(FieldBench? b)
    {
        _fieldNext = null; if (_fieldBench is { } was) { was.Changed -= FieldChanged; was.Edited -= FieldEdited; } _fieldBench = b; if (b is not null) { b.Changed += FieldChanged; b.Edited += FieldEdited; }
        _fieldView.Show(b); _fieldPanel.Show(b); _fieldSig = ""; RefreshRows(); if (b is not null && (_status.Text == Hint || _status.Text.StartsWith("Klik = zgjidh"))) _status.Text = Tips;
    }

    string _fieldSig = ""; int _fieldJob;
    /// <summary>Llogaritja erdhi ndërsa po tërhiqet një pikë: shfaqet kur lëshohet.</summary>
    FieldBench? _fieldNext;
    void FieldChanged()
    {
        if (_fieldBench is not { } b) return; if (_fieldNext is { } n && b.Drag is null) { _fieldNext = null; if (Same(b.Values, n.Values)) { n.Adopt(b); ShowField(n); return; } } if (b.Message.Length > 0) _status.Text = b.Message; string s = $"{b.Version}|{b.Scope}"; if (s == _fieldSig) return; _fieldSig = s; RefreshRows();
    }
    void FieldEdited() { if (_fieldBench is not { } b) return; _fieldJob++; PostUpdate(new Dictionary<string, string>(b.Values)); }

    /// <summary>Elementi i zgjedhur pa tavolinë (shkallë që nuk armohet vetë): hapet fleta; te tjetri kthehet "Armimi".</summary>
    void Away()
    {
        if (_seg == Bench && !Benched) { _seg = "Fleta"; _away = true; } else if (_away && Benched) { _away = false; _seg = Bench; } else return; Segs(); Layout();
    }

    /// <summary>Shkalla e zgjedhur hapet te lista në katet e saj: një klik = armimi vlen vetëm për atë kat.</summary>
    void FillScopes(StackPanel p)
    {
        if (_fieldBench is not { ScopeField: { } f } b || p.Tag is not ComponentItem it || b.Ref != it.Ref) return;
        for (int i = 0; i < f.Options.Count; i++)
        {
            string o = f.Options[i], name = o.StartsWith(EditSession.StoreyOne) ? o[EditSession.StoreyOne.Length..] : o; bool on = b.Scope == o; var g = new DockPanel(); g.Children.Add(Ui.Dot(on ? b.View.Pass ? b.AnyHand ? Blue : Ui.Green : Ui.Red : Color.FromRgb(205, 205, 205), 7)); g.Children.Add(Ui.T(name, 12, on, on ? Ui.DarkRed : Ui.Ink, new Thickness(7, 0, 0, 0)));
            var x = new Button { Content = g, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 4, 3), BorderThickness = new Thickness(on ? 2 : 0, 0, 0, 0), BorderBrush = Ui.B(Ui.Red), Background = on ? Brushes.White : Brushes.Transparent, Cursor = Cursors.Hand, Focusable = false, ToolTip = i == 0 ? "Armimi vlen për të gjitha katet e shkallës" : "Armimi vlen vetëm për këtë kat" };
            AutomationProperties.SetName(x, "segmenti " + name); AutomationProperties.SetAutomationId(x, $"segmenti{i}"); x.Click += (_, e) => { e.Handled = true; Guard("KATI", () => { if (_seg != Bench) Segment(Bench); b.Scope = o; _fieldView.Grab(); }); }; p.Children.Add(x);
        }
    }
}
