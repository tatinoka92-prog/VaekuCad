using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vk.Core;
using Vk.Core.Details;
using Vk.Core.Drawing;
using Vk.Core.Library;

namespace Vk.Ui;

/// <summary>
/// Paneli i një detaji të vendosur: nga cili element i merr përmasat, përmasat që ndryshohen me dorë, shkalla, titulli dhe çfarë del. I njëjti te
/// dritarja "Detajet" dhe te fleta e çdo elementi.
/// </summary>
sealed class DetailPanel : StackPanel
{
    /// <summary>Projekti (kopje) nga merren përmasat; thirret në sfond.</summary>
    public Func<VkProject?> Model = () => null;
    /// <summary>Gjerësia e listave: paneli i planit është më i ngushtë se ai i dritareve të tjera.</summary>
    public double Wide = 188;
    /// <summary>Zgjedhjet e fletëve (kopje): nga gropat e tyre merren përmasat e mbrojtjes.</summary>
    public Func<SheetOptions> Options = Session.CopySheetOpt;
    /// <summary>Një ndryshim: çfarë (për shiritin poshtë) dhe si.</summary>
    public Action<string, Action<PlacedDetail>> Change = (_, _) => { };
    public Action<PlacedDetail> Remove = _ => { };
    /// <summary>Te fletët e elementeve: detaji kalon te një fletë K-D.</summary>
    public Action<PlacedDetail>? ToPage;
    public Action<string, Action> Guard = (_, a) => a();

    PlacedDetail? _d; Sheet? _s; int _job; string _shown = "";
    /// <summary>Çfarë di projekti për këtë detaj.</summary>
    sealed record Known(Dictionary<string, IReadOnlyList<DetailItem>> Items, Dictionary<string, string> From, Dictionary<string, double> Project, string Error);
    static readonly Known Nothing = new(new(), new(), new(), ""); Known _known = Nothing;
    public PlacedDetail? Detail => _d;

    /// <summary>Detaji i zgjedhur; null = asgjë. Të dhënat e projektit vijnë nga sfondi dhe paneli rifreskohet.</summary>
    public void Show(PlacedDetail? d, Sheet? s)
    {
        int job = ++_job; _d = d?.Copy(); _s = s; if (_d is not { } me || Session.SheetOpt.EntryOf(me.Detail) is not { } e) { _shown = ""; Children.Clear(); return; }
        if (_shown != me.Id) { _known = Nothing; _shown = me.Id; } Fill(); if (e.Needs.Count == 0) return; var opt = Options(); var rules = Session.Rules; var near = s is null ? new() : s.Owners.Concat(SheetOptions.Atoms(SheetPlace.KindOf(s.Code), s)).ToList(); bool own = me.Kind == DetailSheet.Kind;
        Task.Run(() =>
        {
            Known k; try
            {
                if (Model() is not { } p) return; var r = rules.For(p.Info); var src = DetailSources.For(p, r, opt); var from = DetailSheet.From(me, e, src, own ? null : near); var v = new Dictionary<string, double>(StringComparer.Ordinal);
                foreach (var (kind, mark) in from) foreach (var (key, x) in src.Values(kind, mark) ?? new Dictionary<string, double>()) v[key] = x; var all = new DetailValues(e, r, v); k = new(e.Needs.ToDictionary(n => n, n => src.Items(n)), from, v.Keys.Where(q => e.Inputs.Any(i => i.Key == q)).ToDictionary(q => q, q => all[q]), "");
            }
            catch (Exception ex) { VkLog.Write("DETAJI-PANELI", ex); k = Nothing with { Error = ex.GetBaseException().Message }; }
            Dispatcher.BeginInvoke(new Action(() => { if (job != _job) return; _known = k; Fill(); }));
        });
    }

    // ================================================================= pamja

    static Color Sub => Ui.Sub; static TextBlock Wrap(string s, Color c, double size = 12) => new() { Text = s, TextWrapping = TextWrapping.Wrap, FontSize = size, Foreground = Ui.B(c) };
    StackPanel Card(string title, string right = "") { var (card, body, r) = Ui.Card(title); r.Text = right; Children.Add(card); return body; }

    void Fill()
    {
        // fusha ku po shkruhet mbetet e zgjedhur edhe pas rindërtimit
        string focus = Keyboard.FocusedElement is DependencyObject f && IsAncestorOf(f) ? AutomationProperties.GetAutomationId(f) : ""; Children.Clear(); if (_d is not { } d || Session.SheetOpt.EntryOf(d.Detail) is not { } e) return;
        var head = new StackPanel { Margin = new Thickness(16, 12, 14, 10) }; var t = Ui.T(string.IsNullOrWhiteSpace(d.Title) ? e.Name : d.Title!, 17, true); t.TextWrapping = TextWrapping.Wrap; AutomationProperties.SetAutomationId(t, "detEmri"); head.Children.Add(t); head.Children.Add(Ui.T(e.Own ? "detaj i ruajtur nga ti" : $"detaj nga biblioteka · {e.Id} · {e.Cat}", 12, false, Sub)); Children.Add(head);
        if (e.Inputs.Count > 0) Sizes(d, e); Place(d, e); if (e.About.Length > 0) Card("Ku përdoret").Children.Add(Wrap(e.About, Ui.Ink)); if (focus.Length > 0 && Find(this, focus) is { } again) { again.Focus(); (again as TextBox)?.SelectAll(); }
    }
    static UIElement? Find(DependencyObject d, string id) { foreach (var c in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>()) { if (c is UIElement u && AutomationProperties.GetAutomationId(c) == id) return u; if (Find(c, id) is { } r) return r; } return null; }

    void Sizes(PlacedDetail d, DetailEntry e)
    {
        bool hand = d.Values is { Count: > 0 }; var c = Card("Përmasat e detajit", _known.Items.Count == 0 && e.Needs.Count > 0 && _known.Error.Length == 0 ? "duke lexuar projektin…" : hand ? $"{d.Values!.Count} me dorë" : _known.From.Count > 0 ? "nga projekti" : ""); var left = e.Inputs.ToList(); bool first = true;
        foreach (var n in e.Needs)
        {
            var kind = DetailSources.KindOf(n)!; var mine = left.Where(i => i.Key.StartsWith(kind.Prefix, StringComparison.Ordinal)).ToList(); foreach (var i in mine) left.Remove(i); Head(kind.Name); var items = _known.Items.GetValueOrDefault(n) ?? Array.Empty<DetailItem>(); string? set = d.From?.GetValueOrDefault(n);
            if (items.Count > 0)
            {
                var cb = Ui.Combo(Wide); AutomationProperties.SetAutomationId(cb, "detNga_" + kind.Prefix); void It(string text, string? v) { cb.Items.Add(new ComboBoxItem { Content = text, Tag = v ?? "?" }); if (v == set) cb.SelectedIndex = cb.Items.Count - 1; }
                It("vetë: " + (set is null && _known.From.TryGetValue(n, out var auto) ? auto : "ai i fletës ose më i shpeshti"), null); foreach (var i in items) It(i.Text, i.Mark); It("asnjë (përmasat e shkruara këtu)", ""); if (cb.SelectedIndex < 0) cb.SelectedIndex = 0;
                cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is not ComboBoxItem { Tag: string v }) return; Change(v == "?" ? $"{kind.Name}: elementin e zgjedh programi" : v.Length == 0 ? $"{kind.Name}: përmasat e detajit" : $"{kind.Name}: përmasat nga {v}", x => { if (v == "?") x.From?.Remove(n); else (x.From ??= new(StringComparer.OrdinalIgnoreCase))[n] = v; if (x.From is { Count: 0 }) x.From = null; foreach (var i in mine) x.Values?.Remove(i.Key); if (x.Values is { Count: 0 }) x.Values = null; }); };
                c.Children.Add(Ui.Row("Merri nga", cb, null, 152));
            }
            foreach (var i in mine) Field(i, _known.From.GetValueOrDefault(n));
        }
        if (left.Count > 0) { if (e.Needs.Count > 0) Head("Të detajit"); foreach (var i in left) Field(i, null); }
        if (_known.Error.Length > 0) c.Children.Add(Wrap("Projekti nuk u lexua: " + _known.Error, Ui.Red, 11.5));
        if (hand || d.From is not null) c.Children.Add(Link(e.Needs.Count > 0 ? "Kthe vlerat nga projekti" : "Kthe vlerat e programit", "detKthe", () => Change("Vlerat u kthyen nga projekti", x => { x.Values = null; x.From = null; })));

        void Head(string text) { c.Children.Add(Ui.T(text, 12, true, Ui.DarkRed, new Thickness(0, first ? 0 : 8, 0, 3))); first = false; }
        void Field(LibInput i, string? from)
        {
            double at = d.Values is { } h && h.TryGetValue(i.Key, out var own) ? own : _known.Project.TryGetValue(i.Key, out var pr) ? pr : i.Value; bool mine = d.Values?.ContainsKey(i.Key) == true; string label = i.Label.Contains(": ") ? i.Label[(i.Label.IndexOf(": ", StringComparison.Ordinal) + 2)..] : i.Label; label = char.ToUpper(label[0]) + label[1..]; string id = "detF_" + i.Key; FrameworkElement ctl;
            void Set(double v) { if (Math.Abs(v - at) < 1e-9) return; bool back = _known.Project.TryGetValue(i.Key, out var pv) ? Math.Abs(pv - v) < 1e-9 : Math.Abs(i.Value - v) < 1e-9; Change($"{label}: {Show(i, v)}", x => { if (back) { x.Values?.Remove(i.Key); if (x.Values is { Count: 0 }) x.Values = null; } else (x.Values ??= new(StringComparer.Ordinal))[i.Key] = v; }); }
            if (i.Options is { } o)
            {
                var cb = Ui.Combo(o.Any(q => q.Text.Length > 9) ? Wide : 88); foreach (var (text, v) in o) cb.Items.Add(new ComboBoxItem { Content = text, Tag = v }); cb.SelectedIndex = Math.Max(0, o.ToList().FindIndex(q => Math.Abs(q.Value - at) < 1e-9) is var n && n >= 0 ? n : Nearest(o, at)); cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is ComboBoxItem { Tag: double v }) Guard("DETAJI", () => Set(v)); }; ctl = cb;
            }
            else
            {
                double k = i.Unit == "mm" ? 10 : 1; string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture); var tb = new TextBox { Width = 88, Height = 25, Margin = new Thickness(4, 0, 4, 0), TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center, Text = N(at / k), ToolTip = $"{(i.Tip.Length > 0 ? i.Tip + " · " : "")}{N(i.Min / k)} – {N(i.Max / k)} {UnitOf(i)}" }; string was = tb.Text;
                void Go() { if (tb.Text == was) return; if (!double.TryParse(tb.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) { tb.Text = was; return; } v = Math.Clamp(v * k, i.Min, i.Max); if (i.Unit == "copë") v = Math.Round(v); tb.Text = was = N(v / k); Guard("DETAJI", () => Set(v)); }
                tb.LostKeyboardFocus += (_, _) => Go(); tb.GotKeyboardFocus += (_, _) => tb.SelectAll(); tb.PreviewKeyDown += (_, a) => { if (a.Key == Key.Enter) { a.Handled = true; Go(); tb.SelectAll(); } else if (a.Key == Key.Escape) { a.Handled = true; tb.Text = was; } }; ctl = tb;
            }
            AutomationProperties.SetAutomationId(ctl, id); UIElement after = i.Options is null ? Ui.T(UnitOf(i), 11, false, Sub) : new TextBlock(); if (mine)
            {
                var b = Link("↺", id + "Kthe", () => Change($"{label}: vlera e projektit", x => { x.Values?.Remove(i.Key); if (x.Values is { Count: 0 }) x.Values = null; })); b.ToolTip = _known.Project.TryGetValue(i.Key, out var pv) ? $"{from}: {Show(i, pv)}" : $"e programit: {Show(i, i.Value)}"; b.Margin = new Thickness(6, 0, 0, 0); b.FontSize = 14; var two = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; two.Children.Add(after); two.Children.Add(b); after = two;
            }
            var row = Ui.Row(label, ctl, after, 152); c.Children.Add(row); if (mine && row is Panel p && p.Children.OfType<TextBlock>().FirstOrDefault() is { } l) { l.FontWeight = FontWeights.SemiBold; l.Foreground = Ui.B(Ui.Ink); }
        }
        static int Nearest(IReadOnlyList<(string Text, double Value)> o, double v) => o.Select((q, i) => (i, Math.Abs(q.Value - v))).MinBy(q => q.Item2).i;
    }
    static string UnitOf(LibInput i) => i.Unit == "mm" ? "cm" : i.Unit;
    static string Show(LibInput i, double v) => i.Options is { } o && o.FirstOrDefault(q => Math.Abs(q.Value - v) < 1e-9).Text is { } t ? t : (v / (i.Unit == "mm" ? 10 : 1)).ToString("0.###", CultureInfo.InvariantCulture) + " " + UnitOf(i);

    void Place(PlacedDetail d, DetailEntry e)
    {
        var c = Card("Në fletë", _s?.Code ?? "");
        if (e.Scales.Count > 1)
        {
            // te "Auto" programi mund ta ketë zbritur një hap që të kursehet një fletë: thuhet sa doli vërtet
            string real = _s?.Content.Items.OfType<Vk.Core.Drawing.Text>().FirstOrDefault(x => d.Name.Equals(x.Blk, StringComparison.OrdinalIgnoreCase) && x.S.StartsWith("SH. 1:", StringComparison.Ordinal))?.S[4..] ?? $"1:{e.Scale}"; var chips = new WrapPanel { MaxWidth = 232 };
            void Chip(string text, string id, bool on, int? v, string tip) { var b = new Button { BorderThickness = new Thickness(1), Content = text, Height = 24, Padding = new Thickness(7, 0, 7, 0), Margin = new Thickness(0, 0, 3, 3), FontSize = 12, Cursor = Cursors.Hand, ToolTip = tip, Background = on ? Ui.B(Ui.Red) : Brushes.White, Foreground = on ? Brushes.White : Ui.B(Ui.Ink), BorderBrush = Ui.B(on ? Ui.Red : Ui.Line) }; AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => { if (!on) Change(v is null ? "Shkalla: e detajit" : $"Shkalla 1:{v}", x => { x.Scale = v; x.Kept = null; }); }; chips.Children.Add(b); }
            Chip(d.Scale is null ? $"Auto {real}" : "Auto", "detShkallaAuto", d.Scale is null, null, "Shkalla e detajit; programi e zbret vetë kur fleta është plot ose kur kursehet një fletë."); foreach (var s in e.Scales) Chip($"1:{s}", "detShkalla" + s, d.Scale == s, s, ""); c.Children.Add(Ui.Row("Shkalla", chips, null, 84));
        }
        var tb = new TextBox { Width = Wide + 40, MinHeight = 25, Margin = new Thickness(4, 0, 4, 0), Padding = new Thickness(3, 2, 3, 2), TextWrapping = TextWrapping.Wrap, VerticalContentAlignment = VerticalAlignment.Center, Text = string.IsNullOrWhiteSpace(d.Title) ? e.Name : d.Title }; string was = tb.Text; AutomationProperties.SetAutomationId(tb, "detTitulli");
        void Go() { string t = tb.Text.Trim(); if (t == was) return; was = t; Change("Titulli u ndryshua", x => x.Title = t.Length == 0 || t == e.Name ? null : t); }
        tb.LostKeyboardFocus += (_, _) => Go(); tb.PreviewKeyDown += (_, a) => { if (a.Key == Key.Enter) { a.Handled = true; Go(); } else if (a.Key == Key.Escape) { a.Handled = true; tb.Text = was; } }; c.Children.Add(Ui.Row("Titulli", tb, null, 84));
        if (!e.Own)
        {
            var show = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 2, 0, 2) }; void Check(string text, string id, bool on, Action<PlacedDetail, bool> set) { var b = new CheckBox { Content = text, IsChecked = on, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => { bool v = b.IsChecked == true; Change($"{text}: {(v ? "dalin" : "nuk dalin")}", x => set(x, v)); }; show.Children.Add(b); }
            Check("Kuotat", "detKuotat", !d.NoDims, (x, v) => x.NoDims = !v); Check("Shkrimet", "detShkrimet", !d.NoLabels, (x, v) => x.NoLabels = !v); c.Children.Add(Ui.Row("Del me", show, null, 84));
        }
        if (d.Kind != DetailSheet.Kind && ToPage is { } to) c.Children.Add(Link("Zhvendose te një fletë K-D", "detTeKD", () => to(d)));
        c.Children.Add(Link("Hiqe nga fleta", "detHiqe", () => Remove(d)));
    }

    Button Link(string text, string id, Action go)
    {
        var x = new Button { Content = text, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.B(Ui.Red), Padding = new Thickness(0), FontSize = 12, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) }; AutomationProperties.SetAutomationId(x, id); x.Click += (_, _) => Guard("DETAJI", go); return x;
    }
}
