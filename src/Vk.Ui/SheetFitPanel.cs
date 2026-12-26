using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// "Optimizo fletët": Auto, A3, A2 ose A1 për llojin e hapur ose për të gjitha llojet. "Shiko si dalin" i ndërton fletët në sfond mbi një
/// kopje dhe tregon te çdo pllakë sa fletë dalin, sa mbushen dhe sa nuk nxënë, pa ndryshuar gjë; "Optimizo" e ruan zgjedhjen dhe fletët
/// ndërtohen prapë. Hekuri nuk preket.
/// </summary>
sealed class SheetFitPanel : StackPanel
{
    /// <summary>Çfarë i jep dritarja: llojet e skedës, projekti për provën dhe zgjedhjet e sotme (kopje), dhe si ruhet zgjedhja.</summary>
    public sealed class Source
    {
        /// <summary>Emri i skedës ("trarët") dhe prefiksat e saj; bosh = vetëm "të gjitha llojet".</summary>
        public Func<(string Name, string[] Prefixes)> Own { get; init; } = () => ("", Array.Empty<string>());
        /// <summary>Kopja e projektit të armuar për sfondin (thirret jashtë rrjedhës së dritares).</summary>
        public Func<VkProject?> Model { get; init; } = Copy;
        /// <summary>Zgjedhjet e sotme të fletëve, si kopje.</summary>
        public Func<SheetOptions> Options { get; init; } = Session.CopySheetOpt;
        /// <summary>Ruan formatin (null = Auto) te këta prefiksa dhe i ndërton fletët prapë.</summary>
        public Action<IReadOnlyList<string>, string?> Apply { get; init; } = (_, _) => { };
        public Action<string, Action> Guard { get; init; } = (_, a) => a();

        /// <summary>Projekti i hapur, i kopjuar nën kyç.</summary>
        public static VkProject? Copy() { lock (Session.Gate) return Session.Project is { } p ? RebarEditor.Clone(p, chosen: true) : null; }
    }

    static readonly string[] Tiles = { "Auto", "A3", "A2", "A1" };
    readonly Source _src; bool _all, _list; string _pick = "Auto"; volatile int _job; int _done, _of; string _at = "", _what = "", _err = "";
    /// <summary>Përgjigjet e provës: (prefiksi, formati) → përmbledhja; null = lloji nuk ka fletë.</summary>
    readonly Dictionary<(string Prefix, string Target), FitReport?> _found = new();

    public SheetFitPanel(Source src) { _src = src; _own = Key(); Now(); Fill(); }

    /// <summary>Projekti, armimi ose skeda ndryshoi: provat e vjetra nuk vlejnë më.</summary>
    public void Reset() { _job++; _found.Clear(); _own = Key(); _at = _err = ""; Now(); Fill(); }
    /// <summary>Para se të duket: nëse skeda është tjetër fillon nga e para, përndryshe vetëm formati i vendosur.</summary>
    public void Sync() { if (_own != Key()) Reset(); else { Now(); Fill(); } }
    string _own = ""; string Key() => string.Join(",", _src.Own().Prefixes);
    public void Stop() => _job++;

    List<string> Prefixes()
    {
        if (Session.Project is not { } p) return new(); var opt = _src.Options(); var have = SheetKinds.PrefixesIn(p, opt); var own = _src.Own().Prefixes;
        return _all || own.Length == 0 ? have : own.Where(have.Contains).ToList();
    }
    /// <summary>Formati i vendosur tani te të gjithë prefiksat; null = Auto, "" = të ndryshëm.</summary>
    string? Set() { var o = _src.Options(); var l = Prefixes().Select(o.FitFor).Distinct().ToList(); return l.Count == 0 ? null : l.Count == 1 ? l[0] : ""; }
    void Now() => _pick = Set() switch { null => "Auto", "" => _pick, var x => Tiles.Contains(x) ? x : "Auto" };

    // ================================================================= pamja

    void Fill()
    {
        Children.Clear(); var (name, own) = _src.Own(); var pre = Prefixes(); var set = Set();
        var (card, c, right) = Ui.Card("Optimizo fletët"); right.Text = own.Length == 0 || _all ? "të gjitha llojet" : $"gjithë {name}"; card.BorderBrush = Ui.B(Ui.Red); Children.Add(card);
        if (pre.Count == 0) { c.Children.Add(Wrap("Ky projekt nuk ka fletë të këtij lloji.", Ui.Sub)); return; }
        var g = new Grid { Margin = new Thickness(-3, 2, -3, 6) };
        for (int i = 0; i < Tiles.Length; i++) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); var t = Tile(Tiles[i], pre, set); Grid.SetColumn(t, i); g.Children.Add(t); }
        c.Children.Add(g);
        if (own.Length > 0) c.Children.Add(Ui.Row("Vlen për", Line(Chip(name, "optimizoLloji", !_all, () => Scope(false)), Chip("të gjitha llojet", "optimizoGjitha", _all, () => Scope(true))), null, 70));
        c.Children.Add(Wrap("Fletët e vogla bashkohen, të mëdhatë ndahen ose marrin një shkallë më të vogël. Ato që i ke rregulluar me dorë mbeten si janë; hekuri nuk ndryshon.", Ui.Sub, 11.5));
        if (_at.Length > 0) { var w = Wrap(_at, Ui.Orange, 11.5); AutomationProperties.SetAutomationId(w, "optimizoPuna"); w.Margin = new Thickness(0, 6, 0, 0); c.Children.Add(w); }

        if (_err.Length > 0) c.Children.Add(Wrap(_err, Ui.Red, 11.5));
        var row = new Grid { Margin = new Thickness(12, 0, 12, 10) }; row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition());
        bool busy = _at.Length > 0; var see = Ui.Flat(busy ? "Ndale" : "Shiko si dalin"); see.Margin = new Thickness(0, 0, 4, 0); see.ToolTip = "I ndërton fletët në A3, A2 dhe A1 për provë dhe tregon sa dalin; asgjë nuk ndryshon."; Id(see, "optimizoShiko");
        see.Click += (_, _) => _src.Guard("OPTIMIZO", () => { if (busy) { _job++; _at = ""; Fill(); } else Look(); });
        var go = Ui.Flat("Optimizo", primary: true); go.Margin = new Thickness(4, 0, 0, 0); Id(go, "optimizoBej"); go.IsEnabled = (set ?? "Auto") != _pick;
        go.ToolTip = go.IsEnabled ? _pick == "Auto" ? "Kthen fletët siç i vendos programi." : $"Të gjitha fletët ({(_all ? "çdo lloj" : name)}) në {_pick}." : "Fletët janë tashmë kështu.";
        go.Click += (_, _) => _src.Guard("OPTIMIZO", Do); Grid.SetColumn(go, 1); row.Children.Add(see); row.Children.Add(go); Children.Add(row);
        Result(pre);
    }

    Border Tile(string t, List<string> pre, string? set)
    {
        bool on = _pick == t, now = (set ?? "Auto") == t; var p = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center }; void L(string s, double size, bool bold, Color c) { var x = Ui.T(s, size, bold, c); x.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(x); }
        L(t, 16, true, on ? Ui.Red : Ui.Ink); string said = t;
        if (Sum(t, pre) is var (n, fill, bad, part))
        {
            L($"{n} fletë{(part ? " …" : "")}", 12, false, Ui.Ink); L($"mbushur {fill * 100:0}%", 11, false, Ui.Sub); said += $" {n} fletë {fill * 100:0}%";
            if (bad > 0) { L($"{bad} nuk {(bad == 1 ? "nxë" : "nxënë")}", 11, true, Ui.Red); said += $" {bad} nuk nxë"; }
        }
        else L(now ? "tani" : "–", 11.5, false, Ui.Sub);
        var b = new Button { Content = p, Background = on ? Ui.B(Ui.RedSoft) : Brushes.White, BorderThickness = new Thickness(0), Padding = new Thickness(2, 7, 2, 7), Cursor = Cursors.Hand, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Top, MinHeight = 78 };
        Id(b, "optimizo" + t); AutomationProperties.SetName(b, said); b.ToolTip = t == "Auto" ? "Formati më i vogël që e nxë çdo fletë, si i vendos programi." : $"Çdo fletë në {t}."; b.Click += (_, _) => { _pick = t; Fill(); };
        return new Border { Child = b, BorderBrush = Ui.B(on ? Ui.Red : Ui.Line), BorderThickness = new Thickness(on ? 1.6 : 1), CornerRadius = new CornerRadius(5), Margin = new Thickness(3), Background = on ? Ui.B(Ui.RedSoft) : Brushes.White };
    }

    /// <summary>Shuma e pllakës: sa fletë, sa mbushen, sa nuk nxënë, dhe a mungon ende ndonjë lloj.</summary>
    (int N, double Fill, int Bad, bool Part)? Sum(string t, List<string> pre)
    {
        // "Auto" vjen nga cilado provë: secila i ndërton edhe fletët si janë
        FitReport? Of(string x, out bool known)
        {
            foreach (var k in t == "Auto" ? Tiles.Skip(1) : new[] { t }) if (_found.TryGetValue((x, k), out var r)) { known = true; return r; }
            known = false; return null;
        }
        var l = new List<SheetBrief>(); int have = 0; foreach (var x in pre) { var r = Of(x, out bool known); if (!known) continue; have++; if (r is not null) l.AddRange(t == "Auto" ? r.Before : r.After); }
        return have == 0 ? null : (l.Count, l.Count == 0 ? 0 : l.Average(x => x.Fill), l.Count(x => x.How == SheetFit.TooBig), have < pre.Count);
    }

    /// <summary>Fletët e pllakës së zgjedhur, një rresht secila: kodi, çfarë mban, formati dhe çfarë u bë me të.</summary>
    void Result(List<string> pre)
    {
        var l = new List<SheetBrief>(); foreach (var x in pre) foreach (var k in _pick == "Auto" ? Tiles.Skip(1) : new[] { _pick }) if (_found.TryGetValue((x, k), out var r) && r is not null) { l.AddRange(_pick == "Auto" ? r.Before : r.After); break; }
        if (l.Count == 0) return; var (card, c, right) = Ui.Card($"Si dalin në {(_pick == "Auto" ? "Auto" : _pick)}"); right.Text = FitReport.Formats_(l); Children.Add(card);
        foreach (var s in l.OrderBy(x => x.How == SheetFit.TooBig ? 0 : 1).Take(_list ? 400 : 12))
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 2) }; foreach (double w in new double[] { 66, 0, 44, 40 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
            void P(int i, string t, bool bold, Color col, HorizontalAlignment a = HorizontalAlignment.Left) { var x = Ui.T(t, 11.5, bold, col); x.HorizontalAlignment = a; x.ToolTip = t; Grid.SetColumn(x, i); g.Children.Add(x); }
            bool bad = s.How == SheetFit.TooBig; P(0, s.Code, true, bad ? Ui.Red : Ui.Ink); P(1, s.Key + (s.How.Length > 0 ? $" · {s.How}" : ""), false, bad ? Ui.Red : Ui.Sub); P(2, s.Format.Split(' ')[0], false, bad ? Ui.Red : Ui.Ink, HorizontalAlignment.Right); P(3, $"{s.Fill * 100:0}%", false, Ui.Sub, HorizontalAlignment.Right);
            c.Children.Add(g);
        }
        if (l.Count > 12) { var x = new Button { Content = _list ? "Vetëm të parat" : $"Të gjitha {l.Count} fletët", Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.B(Ui.Red), Padding = new Thickness(0, 4, 0, 0), FontSize = 12, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left }; Id(x, "optimizoLista"); x.Click += (_, _) => { _list = !_list; Fill(); }; c.Children.Add(x); }
    }

    static void Id(DependencyObject d, string id) => AutomationProperties.SetAutomationId(d, id);
    static TextBlock Wrap(string s, Color c, double size = 12) => new() { Text = s, TextWrapping = TextWrapping.Wrap, FontSize = size, Foreground = Ui.B(c) };
    static StackPanel Line(params UIElement[] e) { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var x in e) p.Children.Add(x); return p; }
    static Button Chip(string text, string id, bool on, Action go)
    {
        var x = new Button { Content = text, Height = 24, Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(0, 0, 4, 3), FontSize = 12, Cursor = Cursors.Hand, Background = on ? Ui.B(Ui.Red) : Brushes.White, Foreground = on ? Brushes.White : Ui.B(Ui.Ink), BorderBrush = Ui.B(on ? Ui.Red : Ui.Line) };
        Id(x, id); x.Click += (_, _) => go(); return x;
    }

    // ================================================================= veprimet

    void Scope(bool all) { if (_all == all) return; _all = all; Now(); Fill(); }

    void Do()
    {
        var pre = Prefixes(); if (pre.Count == 0) return; string? t = _pick == "Auto" ? null : _pick; _src.Apply(pre, t); Fill();
    }

    /// <summary>Prova në sfond: tre formatet njëkohësisht, lloj pas lloji; pllakat mbushen sapo vjen përgjigjja.</summary>
    void Look()
    {
        var want = Prefixes().SelectMany(x => Tiles.Skip(1).Select(t => (Prefix: x, Target: t))).Where(k => !_found.ContainsKey(k)).ToList(); if (want.Count == 0) { Fill(); return; }
        int job = ++_job; (_done, _of) = (0, want.Count); var opt = _src.Options(); var rules = Session.Rules; var model = _src.Model; _what = _err = ""; Told();
        foreach (var g in want.GroupBy(k => k.Target))
            Task.Run(() =>
            {
                try
                {
                    if (model() is not { } p) return; foreach (var (x, t) in g) { if (_job != job) return; Back(() => { _what = $" · {SheetKinds.NameOf(x)} në {t}"; Told(); }); var r = SheetKinds.Preview(x, p, rules, opt, t); Back(() => { _found[(x, t)] = r; _done++; Told(); }); }
                }
                catch (Exception ex) { VkLog.Write("OPTIMIZO", ex); Back(() => { _job++; _at = ""; _err = "Prova nuk u bë: " + ex.GetBaseException().Message; Fill(); }); }
            });
        void Back(Action a) => Dispatcher.BeginInvoke(new Action(() => { if (_job == job) a(); }));
        void Told() { _at = _done >= _of ? "" : $"Po provohen fletët: {_done} nga {_of}{_what} …"; Fill(); }
    }
}
