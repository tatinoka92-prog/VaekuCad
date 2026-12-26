using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Vk.Core;
using Vk.Core.Details;
using Vk.Core.Drawing;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Biblioteka e detajeve te fleta e çdo elementi: majtas "Detajet", detaji tërhiqet mbi fletë dhe djathtas dalin përmasat e tij. Rri te kjo fletë me
/// numrin e vet (D1, D2 …) dhe ndjek elementin edhe kur fletët rinumërohen.
/// </summary>
public sealed partial class ComponentWindow
{
    readonly DetailLibraryPane _lib = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0) }; readonly DetailPanel _detPanel = new(); ScrollViewer _detPane = null!; DetailDrag _detDrag = null!;
    bool _onLib, _libOld = true, _detLate; string? _wantBlock; (string? Block, string Say) _detSaid; readonly object _libLock = new(); VkProject? _libCopy;

    UIElement DetailPane() => _detPane = new ScrollViewer { Content = _detPanel, Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Visibility = Visibility.Collapsed };
    /// <summary>Një detaj është i zgjedhur te fleta: djathtas del paneli i tij.</summary>
    bool DetailOn => _detPanel.Detail is not null && _seg is "Fleta" or "Pamja" or "Prerjet";

    void LibSetup(Grid g)
    {
        _detDrag = new DetailDrag(_sheetView, () => _try is null ? Picked : null, LibModel); Grid.SetColumn(_detDrag.Far, 0); Grid.SetColumnSpan(_detDrag.Far, 5); Panel.SetZIndex(_detDrag.Far, 9); g.Children.Add(_detDrag.Far);
        _detPanel.Model = LibModel; _detPanel.Guard = Guard; _detPanel.Change = DetailChange; _detPanel.Remove = d => { _sheetView.Select(Array.Empty<string>()); Deleted(new[] { d.Name }); PostSheets(); };
        _detPanel.ToPage = d =>
        {
            if (Picked is not { } s || Session.SheetOpt.Details.FirstOrDefault(x => x.Id == d.Id) is not { } at) return; Remember(s); var pg = Session.SheetOpt.ToPage(at); Session.SaveSheetOpt(); _sheetView.Select(Array.Empty<string>()); OldCards(); PostSheets(); DetailsWindow.Outdate(); _status.Text = $"{Session.SheetOpt.EntryOf(at.Detail)?.Name}: te fleta \"{pg.Title}\" (skeda Detajet). Ctrl+Z e kthen.";
        };
        _lib.Dragging = (e, q) => Guard("DETAJI", () => _detDrag.Over(e, q)); _lib.Dropped = (e, q) => Guard("DETAJI", () => { if (_detDrag.Drop(q, out var top)) DetailAdd(e, top); else _status.Text = Picked is null ? "Hap më parë fletën ku do ta vendosësh." : $"{e.Name}: lëshoje mbi fletë."; });
        _lib.Add = e => Guard("DETAJI", () => DetailAdd(e, null)); _lib.SaveOwn = () => Guard("DETAJI IM", LibSave); _lib.Deleted = e => _status.Text = $"{e.Name}: u fshi nga biblioteka; te fletët ku është përdorur mbetet."; _sheetView.MouseUp += (_, _) => { if (_detLate) Guard("DETAJI", DetailLook); };
        Session.RulesChanged += LibOld; Closed += (_, _) => Session.RulesChanged -= LibOld;
    }
    void LibOld() { lock (_libLock) _libCopy = null; }
    /// <summary>Projekti nga marrin përmasat hija dhe paneli (kopje, në sfond).</summary>
    VkProject? LibModel() { lock (_libLock) { if (_libOld) { _libCopy = null; _libOld = false; } return _libCopy ??= SheetFitPanel.Source.Copy(); } }

    /// <summary>Emri që i thuhet një blloku: ai i detajit, ose i vizatimit.</summary>
    static string BlockText(string key) => Session.SheetOpt.DetailAt(key) is { } d ? $"detaji '{(string.IsNullOrWhiteSpace(d.Title) ? Session.SheetOpt.EntryOf(d.Detail)?.Name ?? d.Detail : d.Title)}'" : SheetOptions.BlockName(key);

    /// <summary>Zgjedhja ndryshoi. Me miun e shtypur pritet lëshimi, që fleta të mos lëvizë nën dorë kur hapet paneli.</summary>
    void DetailLook()
    {
        if (Mouse.LeftButton == MouseButtonState.Pressed && _sheetView.IsMouseCaptured) { _detLate = true; return; } _detLate = false; var l = _sheetView.Selected; var d = _try is null && l.Count == 1 ? Session.SheetOpt.DetailAt(l[0]) : null; bool was = _detPanel.Detail is not null; if (d is null && !was) return;
        _detPanel.Show(d, Picked); if (was != d is not null) Layout();
    }
    /// <summary>Fleta u ndërtua prapë: detaji i sapovendosur zgjidhet dhe paneli merr vlerat e reja.</summary>
    void DetailShown() { _detDrag.Forget(); if (_wantBlock is { } w && _sheetView.Scene?.Boxes.ContainsKey(w) == true) { _wantBlock = null; _sheetView.Select(new[] { w }); } DetailLook(); }

    void DetailAdd(DetailEntry e, P2? at)
    {
        if (Picked is not { } s || _try is not null) { _status.Text = "Hap më parë fletën ku do ta vendosësh."; return; } var was = Session.SheetOpt.Snapshot(s); if (e.Own && _lib.Own.FirstOrDefault(o => o.Id == e.Id) is { } own) Session.SheetOpt.Own.TryAdd(own.Id, own);
        if (Session.SheetOpt.AddDetail(e.Id, s, at) is not { } d) { _status.Text = $"{e.Id}: ky detaj nuk njihet."; return; } Remember(was); Session.SaveSheetOpt(); _wantBlock = d.Name; OldCards(); PostSheets(); DetailSay(d.Name, $"+ {e.Name} te {s.Code}. Ctrl+Z e kthen."); _sheetView.Focus();
    }
    void DetailChange(string what, Action<PlacedDetail> edit)
    {
        if (Picked is not { } s || _detPanel.Detail is not { } at || Session.SheetOpt.Details.FirstOrDefault(d => d.Id == at.Id) is not { } d) return; Remember(s); edit(d); Session.SaveSheetOpt(); _wantBlock = d.Name; PostSheets(); DetailSay(d.Name, what + ". Ctrl+Z e kthen.");
    }
    /// <summary>Çfarë u bë me detajin; mbetet te rreshti i gjendjes sa kohë është i zgjedhur ai.</summary>
    void DetailSay(string block, string say) { _detSaid = (block, say); _status.Text = say; }
    void LibSave()
    {
        if (Picked is not { } s || _sheetView.Selected.Count == 0) { _status.Text = "Zgjidh më parë te fleta vizatimin (ose disa, me Ctrl+klik) që do të ruash si detaj."; return; } if (OwnDetailSave.Ask(this, s, _sheetView.Selected, _lib) is { } o) _status.Text = $"{o.Name}: u ruajt te \"Të miat\" dhe del te çdo projekt.";
    }
}
