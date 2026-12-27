using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Details;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Ui;

/// <summary>
/// Fletët e bazës te "Fleta" (Urimi: "flet per germimin dhe detajet e saj, flet per piketimin e strukturave kjo behet vetem baza"): piketimi K-KP dhe
/// gërmimi K-GR me planin, prerjet dhe detajet e mbrojtjes. Hapen nga lista majtas; tabelat, prerjet dhe detajet lëvizen me maus, Delete i heq, dhe
/// biblioteka e detajeve tërhiqet mbi to njësoj si te fletët e elementeve.
/// </summary>
public sealed partial class PlanWindow
{
    /// <summary>Çelësi i fletës së hapur ("PIKETIMI 1", "GROPA 1", "GROPA 1 a", "GR"); bosh = fleta K-SP e katit.</summary>
    string _base = ""; string? _baseNext;
    List<Sheet> _baseSheets = new(); VkProject? _baseModel; readonly Dictionary<Sheet, SheetScene> _baseScenes = new(); string _baseFor = ""; bool _baseRun, _baseAgain, _baseKeep; int _baseShow;
    /// <summary>Gjendja para çdo ndryshimi të fletës, me sa hapa kishte atëherë plani: Ctrl+Z i kthen të dyja me radhën e tyre.</summary>
    readonly List<(SheetOptions.Edits Was, int Depth)> _baseUndo = new();
    readonly DetailLibraryPane _baseLib = new(); readonly DetailPanel _baseDet = new(); DetailDrag _baseDrag = null!; Border _baseLeft = null!; string? _baseWant; bool _baseLate;

    /// <summary>Po shihet një fletë e bazës (K-KP ose K-GR), jo K-SP e katit.</summary>
    bool OnBase => _seg == "Fleta" && _base.Length > 0;
    Sheet? BaseSheet => _baseSheets.FirstOrDefault(s => s.Key == _base) ?? _baseSheets.FirstOrDefault(s => SheetOptions.Atoms(SheetPlace.KindOf(s.Code), s).Contains(_base, StringComparer.OrdinalIgnoreCase)) ?? (_ed.OneDig is { } d ? _baseSheets.FirstOrDefault(s => s.Key == d.Name) : null);
    /// <summary>Fleta e hapur e bazës, për provat: "K-GR-03 A3 detaje 3".</summary>
    internal string? BaseSheetText => OnBase && _baseFor.Length > 0 && BaseSheet is { } s ? $"{s.Code} {s.Format.Name} blloqe {s.Content.BlockBoxes().Count}" : null;
    internal IReadOnlyList<Sheet> BaseSheets => _baseSheets;

    // ================================================================= ndërtimi

    /// <summary>Zgjedhjet e fletëve me gropat dhe formatet siç janë tani te plani, edhe të paruajtura.</summary>
    SheetOptions BaseOptions() { var o = Session.CopySheetOpt(); o.Plan = _s.Notes.Clone(); return o; }
    /// <summary>Një ndryshim i fletës: zgjedhjet e projektit, që për detajet e gërmimit shohin gropat e tanishme.</summary>
    T BaseEdit<T>(Func<SheetOptions, T> f) { var o = Session.SheetOpt; var was = o.Plan; o.Plan = _s.Notes; try { return f(o); } finally { o.Plan = was; } }
    string BaseState()
    {
        string J(object? x) => System.Text.Json.JsonSerializer.Serialize(x, VkJson.Options); var o = Session.SheetOpt; bool fresh = _built is not null && _builtFor == _s.Version;
        return $"{_s.GetHashCode()}|{_s.Version}|{fresh}|{_s.Rules.GetHashCode()}|{J(_s.Notes.Digs)}|{_s.Notes.FitOf("K-KP")}|{_s.Notes.FitOf("K-GR")}|{J(o.Moves)}|{J(o.Hidden)}|{J(o.Details)}|{J(o.Pages)}|{J(o.PerMark)}";
    }

    /// <summary>Fletët e bazës në sfond, kur ka ndryshuar diçka; pastaj lista majtas dhe fleta e hapur.</summary>
    async void DrawBase(bool keep)
    {
        if (_seg != "Fleta" || _closed) return; string now = BaseState(); if (now == _baseFor) { if (OnBase) ShowBase(keep); return; } _baseKeep = keep; if (_baseRun) { _baseAgain = true; return; }
        _baseRun = true; _jobs++; Busy();
        try
        {
            do
            {
                _baseAgain = false; now = BaseState(); bool fresh = _built is not null && _builtFor == _s.Version; var from = fresh ? _built!.Value.P : _s.Live; var r = _s.Rules; var opt = BaseOptions(); string open = _base; double w = SheetScene.MinW(0.9);
                var res = await Task.Run(() =>
                {
                    var p = fresh ? RebarEditor.Clone(from, chosen: true) : PlanEdit.GeoClone(from); var l = Pipeline.SettingOutSheets(p, r, new List<string>(), 1, opt); l.AddRange(Pipeline.DigSheets(p, r, new List<string>(), 1, opt));
                    SheetScene? sc = null; if (open.Length > 0 && l.FirstOrDefault(s => s.Key == open) is { } one) { sc = new SheetScene(one, p.Info); sc.Warm(w); } return (p, l, sc);
                });
                if (_closed) return; _baseModel = res.p; _baseSheets = res.l; _baseScenes.Clear(); if (res.sc is { } q) _baseScenes[q.Sheet] = q; _baseFor = now; _baseDrag.Forget(); if (_seg != "Fleta") break;
                if (now != BaseState()) _baseAgain = true;
                if (OnBase && BaseSheet is null) { _base = ""; SyncSheet(); BaseLeft(); Sheet(false); }      // gropa u fshi: mbetet fleta e katit
                FillLeft(); if (OnBase) ShowBase(_baseKeep);
            } while (_baseAgain && !_closed);
        }
        catch (Exception ex) { VkLog.Write("PLANI-BAZA", ex); Say("GABIM te fletët e bazës: " + ex.GetBaseException().Message); }
        finally { _baseRun = false; _jobs--; Busy(); }
    }

    async void ShowBase(bool keep)
    {
        if (BaseSheet is not { } s || _baseModel is not { } p) return; int job = ++_baseShow; _base = s.Key;
        if (!_baseScenes.TryGetValue(s, out var sc))
        {
            _jobs++; Busy(); try { double w = SheetScene.MinW(0.9); sc = await Task.Run(() => { var x = new SheetScene(s, p.Info); x.Warm(w); return x; }); } finally { _jobs--; Busy(); }
            _baseScenes[s] = sc; if (_closed || job != _baseShow || !OnBase) return;
        }
        if (!ReferenceEquals(_sv.Scene, sc)) _sv.Show(sc, keep && _sv.Scene is { } old && old.W == sc.W && old.H == sc.H); _baseDrag.Forget();
        if (_baseWant is { } b) { _baseWant = null; if (sc.Boxes.ContainsKey(b)) _sv.Select(new[] { b }); }
        AutomationProperties.SetHelpText(_sv, $"{s.Code} {s.Format.Name} blloqe {s.Content.BlockBoxes().Count}"); Prompt(); RefreshRight();
    }

    /// <summary>Hap një fletë të bazës; te gërmimi zgjidhet edhe ana e gropës që tregon ajo.</summary>
    void OpenBase(string key)
    {
        if (PitOf(key) is { } d && _ed.Digs.Contains(d)) PickSide(d, key); else _ed.SelectDig("");
        _sv.Select(Array.Empty<string>()); if (_seg != "Fleta") { _baseNext = key; Segment("Fleta"); return; } _base = key; BaseTurn();
    }
    Dig? PitOf(string key) => _s.Notes.Digs.FirstOrDefault(g => key == g.Name || key.StartsWith(g.Name + " ", StringComparison.Ordinal)) ?? (key.StartsWith(DetailPage.Dig, StringComparison.Ordinal) && !key.StartsWith("GROPA", StringComparison.Ordinal) ? _ed.OneDig ?? _s.Notes.Digs.FirstOrDefault() : null);
    void PickSide(Dig d, string key) { if (key != d.Name && _digs.TryGetValue(d.Id, out var x) && DigSheet.Groups(x.D).FirstOrDefault(g => $"{d.Name} {g.Letter}" == key) is { } q) _ed.SelectDig(d.Id, q.Main.I); else _ed.SelectDig(d.Id); }
    /// <summary>Te plani, me gropën (ose anën) e fletës të zgjedhur.</summary>
    void PitAtPlan(Dig d, string key) { Segment("Plani"); if (!_ed.Digs.Contains(d) && _s.Live.Levels.MinBy(l => l.Elev) is { } low) OpenLevel(low, true); PickSide(d, key); RefreshRight(); _cv.InvalidateVisual(); }
    /// <summary>Nga një fletë e bazës te K-SP e katit.</summary>
    void LeaveBase() { if (_base.Length == 0) return; _base = ""; _ed.SelectDig(""); BaseLeft(); }
    /// <summary>Fleta tjetër e hapur: pamja, lista dhe paneli.</summary>
    void BaseTurn() { SyncSheet(); BaseLeft(); ToolsRow(); FillLeft(); Sheet(false); RefreshRight(); Prompt(); }

    // ================================================================= lista majtas

    static string BaseName(Sheet s, int pits)
    {
        if (s.Page is not null) return "Detajet e mbrojtjes"; if (s.Code.StartsWith("K-KP", StringComparison.Ordinal)) return s.Key.EndsWith(" 1", StringComparison.Ordinal) && !s.Title.Contains("TABELAT", StringComparison.Ordinal) ? "Piketimi i bazës" : "Piketimi: tabelat";
        var a = SheetOptions.Atoms("K-GR", s); string own = pits > 1 && s.Owners.Count > 0 ? $" · {s.Owners[0]}" : ""; string One(string k) => s.Owners.Contains(k) ? "Plani i gërmimit" : $"Prerja {k.Split(' ')[^1]}-{k.Split(' ')[^1]}"; return string.Join(", ", a.Select(One).Distinct()) + own;
    }
    /// <summary>"FLETAT E BAZËS" nën katet, kur shihen fletët.</summary>
    void BaseRows()
    {
        if (_seg != "Fleta" || _check || _search.Text.Trim().Length > 0) return; _checkFoot.Children.Add(new Border { Child = Ui.T("FLETAT E BAZËS", 12, true, Color.FromRgb(51, 51, 51), new Thickness(5, 10, 8, 6)), BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 1, 0, 0) });
        if (_baseSheets.Count == 0) { Tell(_baseFor.Length == 0 ? "duke lexuar…" : "Ende pa bazë: piketimi del me kolonat ose muret."); return; }
        int pits = _s.Notes.Digs.Count; var open = OnBase ? BaseSheet : null; foreach (var s in _baseSheets)
        {
            bool on = ReferenceEquals(s, open); var g = new DockPanel(); var code = Ui.T(s.Code, 11, false, Ui.Sub); DockPanel.SetDock(code, Dock.Right); g.Children.Add(code); g.Children.Add(new TextBlock { Text = BaseName(s, pits), FontSize = 12.5, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis });
            var b = new Button { Content = g, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(on ? 6 : 5, 4, 6, 5), Background = on ? Ui.B(Ui.RedSoft) : Brushes.White, BorderBrush = Ui.B(on ? Ui.Red : Ui.Line), BorderThickness = new Thickness(on ? 3 : 0, 0, 0, 1), Cursor = Cursors.Hand, Focusable = false, ToolTip = $"{s.Title}\n{s.Format.Name} · {s.Scales}" };
            AutomationProperties.SetAutomationId(b, "baza_" + s.Code); AutomationProperties.SetName(b, $"{s.Code} {BaseName(s, pits)}"); b.Click += (_, _) => { if (!on) Guard("BAZA", () => OpenBase(s.Key)); }; _checkFoot.Children.Add(b);
        }
        if (pits == 0) Tell("Gërmimi del kur vizatohet gropa (ikona Gërmim).");
        void Tell(string s) => _checkFoot.Children.Add(new TextBlock { Text = s, FontSize = 11, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(5, 5, 6, 6) });
    }

    /// <summary>Biblioteka e detajeve mbi listën majtas, kur hapet te një fletë e bazës.</summary>
    Border BaseLibrary()
    {
        var g = new DockPanel(); var back = Link("← Fletët", "bazaFletet", () => BaseLib(false)); back.Margin = new Thickness(14, 9, 8, 4); DockPanel.SetDock(back, Dock.Top); g.Children.Add(back); g.Children.Add(_baseLib); _baseLeft = new Border { Child = g, Background = Brushes.White, Visibility = Visibility.Collapsed };
        _baseDrag = new DetailDrag(_sv, () => OnBase ? BaseSheet : null, () => _baseModel, BaseOptions); _baseLib.Dragging = (e, q) => Guard("DETAJI", () => _baseDrag.Over(e, q)); _baseLib.Dropped = (e, q) => Guard("DETAJI", () => { if (_baseDrag.Drop(q, out var top)) BaseAdd(e, top); else Say($"{e.Name}: lëshoje mbi fletë."); });
        _baseLib.Add = e => Guard("DETAJI", () => BaseAdd(e, null)); _baseLib.Deleted = e => Say($"{e.Name}: u fshi nga biblioteka; te fletët ku është përdorur mbetet.");
        _baseLib.SaveOwn = () => Guard("DETAJI IM", () => { if (BaseSheet is not { } s || _sv.Selected.Count == 0) Say("Zgjidh më parë te fleta vizatimin (ose disa, me Ctrl+klik) që do të ruash si detaj."); else if (OwnDetailSave.Ask(this, s, _sv.Selected, _baseLib) is { } o) Say($"{o.Name}: u ruajt te \"Të miat\" dhe del te çdo projekt."); });
        _baseDet.Model = () => _baseModel; _baseDet.Options = BaseOptions; _baseDet.Wide = 148; _baseDet.Guard = Guard; _baseDet.Change = BaseChange; _baseDet.Remove = d => { _sv.Select(Array.Empty<string>()); BaseGone(new[] { d.Name }); };
        AutomationProperties.SetAutomationId(_sv, "bazaFleta"); _sv.AllowMove = true; _sv.Groups = () => OnBase && BaseSheet is { } s ? BaseEdit(o => o.BoundFor(s.EditKey)) : Array.Empty<IReadOnlyList<string>>(); _sv.BlocksMoved += m => Guard("LËVIZ", () => BaseMoved(m)); _sv.BlocksDeleted += k => Guard("FSHIJ", () => BaseGone(k)); _sv.UndoAsked += () => Guard("MBRAPSHT", Undo); _sv.SelectionChanged += () => Guard("ZGJEDHJA", BasePicked); _sv.MouseUp += (_, _) => { if (_baseLate) Guard("ZGJEDHJA", BasePicked); };
        return _baseLeft;
    }
    void BaseLib(bool on) { _baseLeft.Visibility = on && OnBase ? Visibility.Visible : Visibility.Collapsed; RefreshRight(); }
    /// <summary>Biblioteka rri e hapur vetëm te fletët e bazës.</summary>
    void BaseLeft() { if (!OnBase) _baseLeft.Visibility = Visibility.Collapsed; }

    // ================================================================= paneli djathtas

    /// <summary>Detaji i zgjedhur te fleta, kur zgjedhja është vetëm një.</summary>
    PlacedDetail? BaseDetail() => _sv.Selected is { } l && l.Count == 1 && _sv.Scene is not null ? BaseEdit(o => o.DetailAt(l[0])) : null;
    /// <summary>Zgjedhja ndryshoi; me miun e shtypur pritet lëshimi, që fleta të mos lëvizë nën dorë.</summary>
    void BasePicked()
    {
        if (!OnBase) return; if (Mouse.LeftButton == MouseButtonState.Pressed && _sv.IsMouseCaptured) { _baseLate = true; return; } _baseLate = false; RefreshRight(); if (_sv.Selected.Count > 1) Say($"Zgjedhur {_sv.Selected.Count} blloqe: tërhiqi bashkë, Delete i heq.");
    }

    void BasePanel()
    {
        var s = _baseFor.Length > 0 ? BaseSheet : null; _rightHead.Children.Add(Line(Ui.T("Fleta", 16, true), Ui.T(s is null ? "duke u ndërtuar…" : $"{s.Code} · {s.Format.Name} · {s.Scales}", 12, false, Ui.Sub, new Thickness(10, 3, 0, 0)))); if (s is null) return;
        var d = BaseDetail(); _baseDet.Show(d, s); if (d is not null) { (_baseDet.Parent as Panel)?.Children.Remove(_baseDet); _right.Children.Add(_baseDet); return; }
        var c = Card(BaseName(s, _s.Notes.Digs.Count), $"{s.Content.BlockBoxes().Count} blloqe"); c.Children.Add(Wrap(Cap(s.Title), null, 12)); foreach (var w in s.Warnings) c.Children.Add(Wrap("⚠ " + w, Ui.Orange, 11.5));
        c.Children.Add(Hint("Tërhiq me maus tabelat, planin, prerjet ose detajet; Delete i heq, Ctrl+Z e kthen."));
        bool lib = _baseLeft.Visibility == Visibility.Visible; if (!lib) c.Children.Add(Link("+ Detaj nga biblioteka…", "bazaDetaje", () => BaseLib(true)));
        if (_sv.Selected.Count > 1) { var a = Card("Rreshto", $"{_sv.Selected.Count} blloqe"); (BaseAlign.Parent as Panel)?.Children.Remove(BaseAlign); BaseAlign.Look(); a.Children.Add(BaseAlign); }
        if (BaseEdit(o => o.HasEdits(s))) c.Children.Add(Link("↺ Blloqet në vendet e programit", "bazaKthe", () => { BaseRemember(s); BaseEdit(o => o.ClearMoves(s)); BaseSaved("Blloqet u kthyen në vendet e programit (edhe ato të fshira). Ctrl+Z e kthen."); }));
        if (s.Page is not null) c.Children.Add(Link("Titulli, formati dhe fletët gati: skeda Detajet", "bazaSkeda", () => SaveFirst(() => { DetailsWindow.Show(DetailPage.Dig); return Task.CompletedTask; })));
        if (PitOf(s.Key) is { } pit) c.Children.Add(Link("Ndrysho mbrojtjen e gropës te plani", "bazaPlani", () => PitAtPlan(pit, s.Key)));
        FitCard();
    }

    AlignBar? _baseAlign; AlignBar BaseAlign => _baseAlign ??= MakeBaseAlign();
    AlignBar MakeBaseAlign()
    {
        var bar = new AlignBar(new AlignHost
        {
            Keys = () => _sv.Selected, Groups = () => _sv.Groups!(), Units = _sv.Units, Guard = Guard, Back = () => _sv.Focus(), Say = Say, Area = () => _sv.Scene?.Sheet.Format.Area, Grids = () => _s.Live.Grids,
            Apply = (by, what) => { _sv.MoveBlocks(by); Say($"{what}. Ctrl+Z e kthen."); },
            Regroup = (g, say) => { if (BaseSheet is not { } s) return; BaseRemember(s); BaseEdit(o => { o.SetBound(s.EditKey, g); return 0; }); Session.SaveSheetOpt(); _sv.InvalidateVisual(); Say(say); },
        }, title: false);
        _sv.GroupAsked += on => Guard("GRUPI", () => { if (on) bar.Bind(); else bar.Loose(); }); return bar;
    }

    // ================================================================= ndryshimet

    void BaseRemember(Sheet s) { _baseUndo.Add((BaseEdit(o => { if (s.Page is not null) o.Settle(); return o.Snapshot(s); }), _s.Depth)); if (_baseUndo.Count > 100) _baseUndo.RemoveAt(0); }
    void BaseSaved(string say) { Session.SaveSheetOpt(); Say(say); DrawBase(true); if (_baseSheets.Any(s => s.Page is not null)) DetailsWindow.Outdate(); }
    string BaseBlock(string key) => Session.SheetOpt.DetailAt(key) is { } d ? $"detaji '{(string.IsNullOrWhiteSpace(d.Title) ? Session.SheetOpt.EntryOf(d.Detail)?.Name ?? d.Detail : d.Title)}'" : SheetOptions.BlockName(key);

    void BaseMoved(IReadOnlyDictionary<string, P2> moves)
    {
        if (!OnBase || BaseSheet is not { } s || moves.Count == 0) return; BaseRemember(s); string one = moves.Keys.First(); int away = 0;
        if (s.Page is not null) { away = BaseEdit(o => o.MoveDetails(s, moves)).Count; _base = s.Key; _baseWant = moves.Count == 1 ? one : null; }
        else { BaseEdit(o => { foreach (var kv in moves) o.MoveBuilt(s, kv.Key, kv.Value.X, kv.Value.Y); return 0; }); _baseFor = BaseState(); }      // fleta është zhvendosur tashmë: s'ka pse ndërtohet prapë
        BaseSaved((moves.Count == 1 ? $"{Cap(BaseBlock(one))}: u zhvendos" : $"{moves.Count} blloqe u zhvendosën bashkë") + (away > 0 ? $"; {away} detaje morën vend tjetër vetë" : "") + ". Ctrl+Z e kthen."); RefreshRight();
    }
    void BaseGone(IReadOnlyList<string> blocks)
    {
        if (!OnBase || BaseSheet is not { } s || blocks.Count == 0) return; var name = Cap(BaseBlock(blocks[0])); BaseRemember(s); BaseEdit(o => { foreach (var b in blocks) o.HideBuilt(s, b); return 0; }); if (s.Page is null) _baseFor = BaseState();
        BaseSaved(blocks.Count == 1 ? $"{name}: u hoq nga fleta. Ctrl+Z e kthen." : $"{blocks.Count} blloqe u hoqën nga fleta. Ctrl+Z i kthen."); RefreshRight();
    }
    void BaseAdd(DetailEntry e, P2? at)
    {
        if (!OnBase || BaseSheet is not { } s) return; BaseRemember(s); if (e.Own && _baseLib.Own.FirstOrDefault(o => o.Id == e.Id) is { } own) Session.SheetOpt.Own.TryAdd(own.Id, own);
        if (BaseEdit(o => o.AddDetail(e.Id, s, at)) is not { } d) { _baseUndo.RemoveAt(_baseUndo.Count - 1); Say($"{e.Id}: ky detaj nuk njihet."); return; } _baseWant = d.Name; BaseSaved($"+ {e.Name} te {s.Code}. Ctrl+Z e kthen."); _sv.Focus();
    }
    void BaseChange(string what, Action<PlacedDetail> edit)
    {
        if (BaseSheet is not { } s || _baseDet.Detail is not { } at) return; BaseRemember(s); if (Session.SheetOpt.Details.FirstOrDefault(d => d.Id == at.Id) is not { } d) return; edit(d); _baseWant = d.Name; BaseSaved(what + ". Ctrl+Z e kthen.");
    }
    /// <summary>Ctrl+Z te një fletë e bazës: së pari ndryshimi i fundit i saj, kur pas tij plani nuk ka ndryshuar.</summary>
    bool BaseBack()
    {
        if (!OnBase || _baseUndo.Count == 0 || _baseUndo[^1].Depth < _s.Depth) return false; var was = _baseUndo[^1].Was; _baseUndo.RemoveAt(_baseUndo.Count - 1); BaseEdit(o => { o.Restore(was); return 0; }); _sv.Select(Array.Empty<string>()); BaseSaved("U kthye ndryshimi i fundit i fletës."); return true;
    }
}
