using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// "Nga fletë tjetër" te skeda Fleta: majtas zgjidhet lista e elementeve ose e fletëve; elementi i sjellë del si provë te fleta e hapur dhe
/// ruhet me "Zhvendose" ose "Bëj kopje". Ctrl+Z e kthen. Hekuri nuk ndryshon.
/// </summary>
public sealed partial class ComponentWindow
{
    readonly SheetListPane _cards = new() { Visibility = Visibility.Collapsed }; readonly StackPanel _listMode = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 10, 10, 0) };
    readonly Border _tryBar = new() { Visibility = Visibility.Collapsed, Background = Ui.B(Color.FromRgb(232, 241, 251)), BorderBrush = Ui.B(Blue), BorderThickness = new Thickness(0, 2, 0, 0), Padding = new Thickness(12, 7, 12, 7) };
    readonly WrapPanel _guests = new() { Margin = new Thickness(12, 5, 12, 5), Visibility = Visibility.Collapsed };
    readonly Canvas _ghosts = new() { IsHitTestVisible = false }; bool _onSheets, _cardsOld = true; int _cardJob; SheetListPane.Load? _clip;
    /// <summary>Prova që duket te fleta, para se të ruhet.</summary>
    SheetPlace.Trial? _try; string _tryFrom = "";
    /// <summary>Fleta që duhet hapur kur vijnë të rejat: ajo me këto elemente, ose me këtë kod.</summary>
    List<string>? _wantAtoms; string? _wantCode;

    /// <summary>Prefiksat e skedës (soletat dhe themeli ndajnë të njëjtin lloj fletësh: secila me të vetin).</summary>
    string[] OwnPrefixes() => SheetKinds.Of(_kind).SelectMany(k => k.Prefixes).Select(x => x.TrimEnd('-')).Where(x => _kind == Components.Slabs ? x != "K-TH" : _kind != Components.Foundations || x == "K-TH").ToArray();
    bool CanBring => _seg is "Fleta" or "Pamja" or "Prerjet" && OwnPrefixes().Any(SheetOptions.CanGroup);
    static string KindOf(Sheet s) => SheetPlace.KindOf(s.Code);

    // ================================================================= lista majtas

    UIElement ListMode()
    {
        void B(string text, string id, bool sheets, bool lib = false) { var b = new Button { Content = text, Tag = id, Padding = new Thickness(13, 3, 13, 3), BorderThickness = new Thickness(0), Cursor = Cursors.Hand }; AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Guard("FLETËT", () => { _onLib = lib; ToSheets(sheets); }); _listMode.Children.Add(b); }
        B("Elementet", "listaElementet", false); B("Fletët", "listaFletet", true); B("Detajet", "listaDetajet", false, lib: true); _cards.Open = c => Guard("FLETA", () => OpenCard(c)); _cards.Bring = l => Guard("SILL", () => Bring(l)); _cards.Drop = (l, q) => { bool over = OverSheet(q); if (over) Guard("SILL", () => Bring(l)); return over; }; _cards.Ghost = Ghost;
        return new Border { Child = _listMode, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    void ToSheets(bool on) { _onSheets = on; Layout(); }

    /// <summary>Lista që duket: fletët vetëm te skeda Fleta (te Armimi dhe 3D gjithmonë elementet).</summary>
    void ListLook()
    {
        bool can = CanBring, fleta = _seg is "Fleta" or "Pamja" or "Prerjet", lib = fleta && _onLib, on = can && _onSheets && !lib; _listMode.Visibility = fleta ? Visibility.Visible : Visibility.Collapsed; _cards.Visibility = on ? Visibility.Visible : Visibility.Collapsed; _lib.Visibility = lib ? Visibility.Visible : Visibility.Collapsed;
        foreach (Button b in _listMode.Children) { if ((string)b.Tag == "listaFletet") b.Visibility = can ? Visibility.Visible : Visibility.Collapsed; bool me = (string)b.Tag == (lib ? "listaDetajet" : on ? "listaFletet" : "listaElementet"); b.Background = me ? Ui.B(Ui.Red) : Ui.B(Color.FromRgb(240, 240, 239)); b.Foreground = me ? Brushes.White : Ui.B(Ui.Ink); b.FontWeight = me ? FontWeights.SemiBold : FontWeights.Normal; }
        if (on) { if (_cardsOld) PostCards(); else MarkCards(); } GuestLook();
    }
    void MarkCards() => _cards.Mark(Picked?.Code ?? "", _tryFrom);

    /// <summary>Fletët e llojit ndryshuan (armimi, formati, vendosja): lista ndërtohet prapë, menjëherë kur duket.</summary>
    void OldCards() { _cardsOld = true; _cardJob++; if (_cards.Visibility == Visibility.Visible) PostCards(); }

    /// <summary>Gjithë fletët e llojit, në sfond mbi një kopje të projektit; dritarja punon ndërkohë.</summary>
    void PostCards()
    {
        _cardsOld = false; int job = ++_cardJob; string kind = _kind; var pre = OwnPrefixes(); var opt = Session.CopySheetOpt(); var rules = Session.Rules; _cards.Wait(_cards.Cards.Count == 0 ? "duke ndërtuar fletët…" : "duke rifreskuar fletët…"); if (_cards.Cards.Any(c => !pre.Contains(c.Kind))) _cards.Show(new(), "");
        Task.Run(() =>
        {
            List<SheetCard>? l = null; string err = "";
            try { if (SheetFitPanel.Source.Copy() is { } p) l = pre.SelectMany(x => _cardJob == job ? SheetPlace.Cards(x, p, rules, opt) : new()).ToList(); } catch (Exception ex) { VkLog.Write("FLETËT", ex); err = ex.GetBaseException().Message; }
            Dispatcher.BeginInvoke(new Action(() => { if (_closed || job != _cardJob || kind != _kind) return; _cards.Wait(err.Length > 0 ? "Fletët nuk u ndërtuan: " + err : l is { Count: 0 } ? "Ky lloj nuk ka fletë." : ""); if (l is not null) _cards.Show(l, Picked?.Code ?? "", _tryFrom); GuestLook(); }));
        });
    }

    /// <summary>Klik mbi një fletë të listës: hapet elementi i saj dhe pikërisht ajo fletë.</summary>
    void OpenCard(SheetCard c)
    {
        EndTry(show: false); int at = _sheets.FindIndex(s => s.Code == c.Code && s.Key == c.Key); if (at >= 0) { _sheetIdx = at; FillSheetPick(); ShowSheet(false); ShowOptions(); MarkCards(); GuestLook(); return; }
        if (ItemOf(_items, c) is { } it) { Ask(() => { Want(c); if (_item?.RowKey == it.RowKey) PostSheets(); else Select(it); }, null); return; }
        // K-M mban muret, kafazin dhe bazamentin: elementi është te një skedë tjetër
        string kind = _kind; var rules = Session.Rules; var checks = Session.Checks; _status.Text = $"duke hapur {c.Code}…";
        Task.Run(() =>
        {
            (string Kind, string Mark)? hit = null; try { if (SheetFitPanel.Source.Copy() is { } p) foreach (var k in ComponentKinds.All.Where(k => k.Key != kind && k.Types.Contains(c.Kind) && k.Has(p))) if (ItemOf(Components.List(p, rules, k.Key, checks), c) is { } o) { hit = (k.Key, o.Mark); break; } } catch (Exception ex) { VkLog.Write("FLETËT", ex); }
            Dispatcher.BeginInvoke(new Action(() => Guard("FLETA", () => { if (_closed || kind != _kind) return; if (hit is { } h) SwitchKind(h.Kind, c, h.Mark); else _status.Text = $"{c.Code}: elementi i kësaj flete nuk u gjet."; })));
        });
    }
    void Want(SheetCard c) { _wantCode = c.Code; _wantAtoms = c.Atoms.ToList(); }

    /// <summary>Elementi i listës që e ka këtë fletë: sipas çelësit të fletës, markës, kafazit ose grupit.</summary>
    static ComponentItem? ItemOf(IEnumerable<ComponentItem> items, SheetCard c)
    {
        bool In(IReadOnlyList<string> l, string k) => k.Length > 0 && l.Contains(k, StringComparer.OrdinalIgnoreCase); var mine = items.Where(i => i.SheetType == c.Kind).ToList();
        return mine.FirstOrDefault(i => In(c.Atoms, i.SheetKey)) ?? mine.FirstOrDefault(i => In(c.Atoms, i.Mark) || In(c.Owners, i.Mark)) ?? mine.FirstOrDefault(i => In(c.Owners, i.Owner)) ?? mine.FirstOrDefault(i => In(c.Owners, i.Group));
    }

    /// <summary>Vendi i fletës së kërkuar te të rejat; −1 = nuk u kërkua gjë.</summary>
    int Wanted()
    {
        if (_wantAtoms is not { } w) return -1; string? code = _wantCode; _wantAtoms = null; _wantCode = null; int n = code is null ? -1 : _sheets.FindIndex(s => s.Code == code); if (n >= 0) return n;
        var hit = _sheets.Select((s, i) => (I: i, N: SheetOptions.Atoms(KindOf(s), s) is var a ? w.Count(k => a.Contains(k, StringComparer.OrdinalIgnoreCase)) : 0)).Where(x => x.N > 0).OrderByDescending(x => x.N).ToList(); return hit.Count > 0 ? hit[0].I : -1;
    }

    // ================================================================= tërheqja

    bool OverSheet(Point screen) { var q = _sheetView.PointFromScreen(screen); return _sheetView.IsVisible && q.X >= 0 && q.Y >= 0 && q.X <= _sheetView.ActualWidth && q.Y <= _sheetView.ActualHeight; }
    void Ghost(SheetListPane.Load? l, Point screen)
    {
        if (l is null) { _ghosts.Children.Clear(); Mouse.OverrideCursor = null; return; } bool over = OverSheet(screen); Mouse.OverrideCursor = over ? Cursors.Hand : Cursors.SizeAll;
        if (_ghosts.Children.Count == 0) { var t = new TextBlock { Text = $"{l.Text} · nga {l.Code}", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Ui.B(Blue), MaxWidth = 260, TextTrimming = TextTrimming.CharacterEllipsis }; var g = new Grid(); g.Children.Add(new System.Windows.Shapes.Rectangle { Stroke = Ui.B(Blue), StrokeThickness = 1.6, StrokeDashArray = new DoubleCollection { 4, 3 }, RadiusX = 4, RadiusY = 4, Fill = new SolidColorBrush(Color.FromArgb(225, 240, 246, 253)) }); g.Children.Add(new Border { Child = t, Padding = new Thickness(14, 12, 14, 12) }); _ghosts.Children.Add(g); }
        var q = _ghosts.PointFromScreen(screen); var x = (FrameworkElement)_ghosts.Children[0]; x.Opacity = over ? 1 : 0.65; Canvas.SetLeft(x, q.X + 14); Canvas.SetTop(x, q.Y + 10);
    }

    // ================================================================= prova dhe ruajtja

    /// <summary>Elementet e sjellë provohen te fleta e hapur: fleta del siç do të jetë, me zgjedhjen zhvendosje ose kopje poshtë saj.</summary>
    void Bring(SheetListPane.Load l)
    {
        if (Picked is not { } s) { _status.Text = "Hap më parë fletën ku do ta vendosësh."; return; } string kind = KindOf(s); var host = _try?.Host ?? SheetOptions.Atoms(kind, s);
        if (l.Kind != kind) { _status.Text = $"{l.Code} është lloj tjetër flete: te {kind} vijnë vetëm fletët {kind}."; return; }
        if (!SheetOptions.CanGroup(kind)) { _status.Text = "Kjo fletë ka faqen e vet dhe nuk merr elemente nga të tjerat."; return; }
        var what = l.What.Where(w => !host.Contains(w, StringComparer.OrdinalIgnoreCase)).ToList(); if (what.Count == 0) { _status.Text = $"{l.Text} është tashmë në këtë fletë."; return; }
        var opt = CloneOpt(); var hand = Pending(); var rules = Session.Rules; var had = !_cardsOld && _cards.Cards.Count > 0 ? _cards.Cards.Where(c => c.Kind == kind).ToList() : null; _tryFrom = l.Code; MarkCards(); _status.Text = $"{string.Join(", ", what)}: po provohet te {s.Code}…";
        Post(Lvl.Sheets, "duke provuar fletën…", () =>
        {
            WHand(hand); var p = _wSession?.Current ?? _wBase; if (p is null) return null; var t = SheetPlace.Try(kind, p, rules, opt, host, what, before: had); return new Snap { Trial = t, TrialScene = t.Sheet is { } x ? new SheetScene(x, p.Info) : null };
        }).ContinueWith(t => { if (!t.Result && _try is null) { _tryFrom = ""; MarkCards(); } }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    void ShowTry(SheetPlace.Trial t, SheetScene? scene)
    {
        if (!t.Fits) { EndTry(show: true); _status.Text = t.Say; TryBar(t, null); return; }
        _try = t; _sheetView.AllowMove = false; _sheetView.Select(Array.Empty<string>()); _sheetView.Show(scene, true); _sheetView.Marks = Of(t.Sheet!, t.In, scene); TryBar(t, t.Sheet!.Code); _status.Text = "Kështu del fleta. Enter e zhvendos, Esc e lë si ishte."; _guests.Visibility = Visibility.Collapsed; _sheetView.Focus();
        static List<string> Of(Sheet s, List<string> what, SheetScene? sc) => sc is null ? new() : s.Rows.Where(r => what.Contains(r.Mark, StringComparer.OrdinalIgnoreCase)).Select(r => r.Block).Concat(sc.BlockKeys.Where(k => what.Any(w => k.StartsWith(w + " ", StringComparison.OrdinalIgnoreCase)))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    void TryBar(SheetPlace.Trial t, string? code)
    {
        var g = new DockPanel(); var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(btns, Dock.Right); g.Children.Add(btns);
        void B(string text, string id, bool main, string tip, Action go) { var b = Ui.Flat(text, primary: main); b.Margin = new Thickness(6, 0, 0, 0); b.ToolTip = tip; AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Guard("SILL", go); btns.Children.Add(b); }
        if (code is not null)
        {
            B("Zhvendose", "fletaZhvendose", true, $"{string.Join(", ", t.In)} hiqet nga {_tryFrom} dhe del vetëm këtu; fletët rinumërohen. Ctrl+Z e kthen.", () => Place(false));
            B("Bëj kopje", "fletaKopje", false, $"{string.Join(", ", t.In)} del këtu dhe mbetet edhe te {_tryFrom}. Ctrl+Z e kthen.", () => Place(true));
        }
        B(code is null ? "Në rregull" : "Anulo", "fletaAnulo", false, "Fleta mbetet si ishte.", () => EndTry(show: true));
        var say = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, FontSize = 12.5, Foreground = Ui.B(Ui.Ink) }; AutomationProperties.SetAutomationId(say, "fletaProva");
        say.Text = $"Nga {_tryFrom} · {t.Say}" + (code is null ? "" : t.After < t.Before ? $" Me zhvendosje dalin {t.After} fletë {t.Kind} (janë {t.Before})." : ""); g.Children.Add(say); _tryBar.Child = g; _tryBar.Visibility = Visibility.Visible;
    }

    /// <summary>Prova mbaroi; me <paramref name="show"/> kthehet fleta që ishte.</summary>
    void EndTry(bool show)
    {
        bool was = _try is not null; _try = null; _tryFrom = ""; _tryBar.Visibility = Visibility.Collapsed; _tryBar.Child = null; _sheetView.AllowMove = true; _sheetView.Marks = Array.Empty<string>(); if (was && show) _sheetView.Show(Scene, true); if (show) { MarkCards(); GuestLook(); }
    }

    void Place(bool copy)
    {
        if (_try is not { } t) return; var before = Session.SheetOpt.SnapshotGroups(t.Kind); string from = _tryFrom;
        if (Session.SheetOpt.Join(t.Kind, t.Host, t.In, copy) is { } why) { Session.SheetOpt.Restore(before); EndTry(show: true); _status.Text = why; return; }
        Remember(before); Session.SaveSheetOpt(); EndTry(show: false); _wantAtoms = t.Host.Concat(t.In).ToList(); Placed(); string all = string.Join(", ", t.In);
        _status.Text = copy ? $"{all}: u kopjua këtu, mbeti edhe te {from}. Ctrl+Z e kthen." : $"{all}: u zhvendos këtu nga {from}; fletët {t.Kind} u rinumëruan. Ctrl+Z e kthen."; _sheetView.Focus();
    }

    /// <summary>Vendosja e elementeve ndryshoi: fleta e hapur me numrin e ri, pastaj lista e fletëve.</summary>
    void Placed()
    {
        var opt = CloneOpt(); var hand = Pending(); int ver = BenchVersion; Post(Lvl.Sheets, "duke ndërtuar fletën…", () => { _wCodes = null; var snap = new Snap { For = ver, Refit = true }; WHand(hand); WSheets(snap, opt); return snap; }); OldCards();
    }

    /// <summary>Poshtë fletës: elementet që janë sjellë këtu me dorë (✕ i kthen), ose ftesa për ta mbushur kur fleta është pothuaj bosh.</summary>
    void GuestLook()
    {
        _guests.Children.Clear(); if (!CanBring || Picked is not { } s || _try is not null || !SheetOptions.CanGroup(KindOf(s))) { _guests.Visibility = Visibility.Collapsed; return; } string kind = KindOf(s); var on = SheetOptions.Atoms(kind, s);
        var put = on.Select(a => (A: a, P: Session.SheetOpt.Placed(kind, a))).Where(x => x.P.Placed && on.Count > 1).ToList();
        if (put.Count > 0) _guests.Children.Add(Ui.T("Të sjellë këtu:", 12, false, Ui.Sub, new Thickness(0, 3, 6, 0)));
        foreach (var (a, p) in put)
        {
            var b = new Button { Content = $"{a}{(p.Copy ? " · kopje" : "")}  ✕", Height = 23, Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(0, 0, 5, 2), Background = Brushes.White, BorderBrush = Ui.B(Blue), Foreground = Ui.B(Blue), Cursor = Cursors.Hand, ToolTip = p.Copy ? "Hiq kopjen nga kjo fletë." : "Ktheje te fleta e vet." };
            AutomationProperties.SetAutomationId(b, "ktheje_" + a); b.Click += (_, _) => Guard("KTHEJE", () => { var was = Session.SheetOpt.SnapshotGroups(kind); if (!Session.SheetOpt.Leave(kind, on, a)) return; Remember(was); Session.SaveSheetOpt(); _wantAtoms = on.Where(k => k != a).ToList(); Placed(); _status.Text = p.Copy ? $"{a}: kopja u hoq nga kjo fletë. Ctrl+Z e kthen." : $"{a}: u kthye te fleta e vet. Ctrl+Z e kthen."; _sheetView.Focus(); }); _guests.Children.Add(b);
        }
        var card = SheetCard.Of(kind, s); if (card.Low && !(_cards.Visibility == Visibility.Visible) && _items.Count > 1)
        {
            _guests.Children.Add(Ui.T($"Fleta është e mbushur vetëm {card.Fill * 100:0}%.", 12, false, Ui.Orange, new Thickness(put.Count > 0 ? 10 : 0, 3, 8, 0)));
            var b = new Button { Content = "Sill një element nga fletë tjetër", Height = 23, Padding = new Thickness(8, 0, 8, 0), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), Cursor = Cursors.Hand }; AutomationProperties.SetAutomationId(b, "fletaSill"); b.Click += (_, _) => Guard("FLETËT", () => ToSheets(true)); _guests.Children.Add(b);
        }
        _guests.Visibility = _guests.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Ctrl+C te njëra fletë, Ctrl+V te tjetra; gjatë provës Enter e ruan dhe Esc e lë.</summary>
    bool SheetKeys(KeyEventArgs e)
    {
        if (_seg is Bench or "3D" || Keyboard.FocusedElement is TextBox or ComboBox) return false; bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        if (_tryBar.Visibility == Visibility.Visible && e.Key == Key.Escape) { EndTry(show: true); return true; }
        if (_try is not null && e.Key == Key.Enter && Keyboard.FocusedElement is not Button) { Place(false); return true; }
        if (!CanBring || !ctrl || Picked is not { } s) return false; string kind = KindOf(s);
        if (e.Key == Key.C)
        {
            if (!SheetOptions.CanGroup(kind)) return false; var l = SelectedRows().Select(r => r.Mark).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); if (l.Count == 0) l = SheetOptions.Atoms(kind, s);
            _clip = new(kind, s.Code, l); _status.Text = $"{_clip.Text} ({s.Code}): hap fletën ku do ta vendosësh dhe shtyp Ctrl+V."; return true;
        }
        if (e.Key != Key.V) return false; if (_clip is { } c) Bring(c); else _status.Text = "Ctrl+V: më parë shtyp Ctrl+C te fleta e elementit që do të sjellësh."; return true;
    }
}
