using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Grupi i mureve: muret e lidhura që zgjedh përdoruesi armohen dhe dalin në fletë bashkë, me koloncinat e tyre te qoshet dhe hapjet. Ctrl+G i grupon,
/// Ctrl+Shift+G i ndan. Në plan muret e tjera të grupit dalin me vijë të ndërprerë dhe me emrin e grupit.
/// </summary>
public sealed partial class PlanWindow
{
    void GroupWalls() => Guard("GRUPI I MUREVE", () => { _ed.GroupWalls(); Say(_ed.Message); RefreshRight(); _cv.InvalidateVisual(); });
    void UngroupWalls(bool only = false) => Guard("GRUPI I MUREVE", () => { _ed.UngroupWalls(only); Say(_ed.Message); RefreshRight(); _cv.InvalidateVisual(); });
    void WallsLike(PlanEl e, bool chain) => Guard("GRUPI I MUREVE", () => { int n = _ed.SelectWalls(e, chain); Say(chain ? $"{n} mure të lidhura në këtë kat" : $"{n} mure të grupit në këtë kat"); RefreshRight(); _cv.InvalidateVisual(); });

    void WallGroupCard(List<PlanEl> sel)
    {
        if (_stage >= 4 || _ed.Tool != PlanTool.Select || sel.Any(e => e.Cat != Cat.Wall) || _ed.SelOpening is not null || _ed.PickedWalls() is not { Stacks.Count: > 0 } w) return;
        Button Do(string text, string id, Action go, bool primary = false, bool on = true)
        {
            var b = Ui.Flat(text, primary: primary); b.Padding = new Thickness(10, 4, 10, 5); b.Margin = new Thickness(0, 6, 8, 0); b.Focusable = false; b.IsEnabled = on; AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => go(); return b;
        }
        var a = _ed.AssemblyOf(sel[0]); var row = new WrapPanel();
        if (w.Group is { } g)
        {
            var st = _ed.StacksOf(g); var c = Card("Grupi i mureve", $"{st.Count} mure"); AutomationProperties.SetAutomationId(c, "grupiKarta");
            c.Children.Add(Ui.Row("Emri", Txt("grupiEmri", g.Name, 150, s => _ed.RenameGroup(g.Name, s)), null, 52));
            c.Children.Add(Wrap(string.Join(" · ", st.Select(s => s.Mark).OrderBy(m => m, NaturalComparer.Instance))));
            c.Children.Add(Wrap(Contents(st), Ui.Sub, 11.5));
            bool all = _ed.Here(st).All(e => _ed.Sel.Contains(e.Id));
            if (!all) row.Children.Add(Do("Zgjidh gjithë grupin", "grupiZgjidh", () => WallsLike(sel[0], false)));
            if (w.Stacks.Count < st.Count) row.Children.Add(Do(w.Stacks.Count == 1 ? "Nxirr këtë mur" : "Nxirr këto mure", "grupiNxirr", () => UngroupWalls(true)));
            row.Children.Add(Do("Shpërbëje", "grupiHiq", () => UngroupWalls())); c.Children.Add(row);
            return;
        }
        var k = Card("Armohen bashkë", w.Can ? "Ctrl+G" : a is { Stacks.Count: > 1 } ? a.Mark.Length < 26 ? a.Mark : $"{a.Stacks.Count} mure" : "mur më vete"); AutomationProperties.SetAutomationId(k, "grupiKarta");
        if (w.Can)
        {
            k.Children.Add(Wrap(w.Into is { } into ? $"Shtohen te {into.Name}: {string.Join(" · ", w.Stacks.Select(s => s.Mark))}" : string.Join(" · ", w.Stacks.Select(s => s.Mark))));
            k.Children.Add(Wrap(Contents(w.Stacks) + ". Prerja e përbashkët për çdo kat, pastaj pamja e secilit mur.", Ui.Sub, 11.5));
            row.Children.Add(Do(w.Into is { } t ? $"Shto te {t.Name}" : $"Grupo {w.Stacks.Count} muret", "grupiBej", GroupWalls, true)); k.Children.Add(row);
        }
        else
        {
            k.Children.Add(Wrap(w.Stacks.Count > 1 ? w.Why : a is { Stacks.Count: > 1 } ? $"Programi e armon bashkë me {string.Join(", ", a.Stacks.Where(s => !ReferenceEquals(s, w.Stacks[0])).Select(s => s.Mark).OrderBy(m => m, NaturalComparer.Instance).Take(6))}{(a.Stacks.Count > 7 ? $" dhe {a.Stacks.Count - 7} të tjera" : "")}, sepse takohen. Për grupin tënd zgjidh edhe muret e tjera me Ctrl." : "Për grup zgjidh edhe një mur që e takon (Ctrl + klik)."));
            if (WallGroups.Chain(_s.Live, _ed.WallsNow, w.Stacks[0]) is { Count: > 1 } ch && _ed.Here(ch).Any(e => !_ed.Sel.Contains(e.Id))) { row.Children.Add(Do("Zgjidh muret e lidhura", "grupiLidhura", () => WallsLike(sel[0], true))); k.Children.Add(row); }
        }
    }

    /// <summary>Çfarë ka brenda grupit: koloncinat e kateve dhe hapjet.</summary>
    static string Contents(IReadOnlyCollection<WallStack> st)
    {
        // takimi te kolona nuk ka koloncinë: skajin e mban kolona
        var cols = st.SelectMany(s => s.Storeys).SelectMany(q => q.Columns).Select(c => c.El).DistinctBy(c => (Math.Round(c.P1.X / 100), Math.Round(c.P1.Y / 100))).ToList(); int own = 0, held = 0;
        foreach (var (s, j) in st.SelectMany(s => s.Joints.Select(j => (s, j))).Where(x => st.Contains(x.j.Other)))
            if (cols.Any(c => Geo.DistToPoly(PlanEl.Outline(c), j.Other.At(j.OtherU)) < 100 || Geo.Inside(PlanEl.Outline(c), j.Other.At(j.OtherU)))) held++; else own++;
        int ops = st.SelectMany(s => s.Storeys).SelectMany(q => q.Els).Distinct().Sum(e => e.Openings.Count); own /= 2; held /= 2;
        var l = new List<string>(); if (own > 0) l.Add(own == 1 ? "1 takim me koloncinë" : $"{own} takime me koloncinë"); if (held > 0) l.Add(held == 1 ? "1 takim te kolona" : $"{held} takime te kolonat"); if (cols.Count > 0) l.Add(cols.Count == 1 ? "1 kolonë si skaj" : $"{cols.Count} kolona si skaje");
        l.Add(ops == 0 ? "pa hapje" : ops == 1 ? "1 hapje me arkitrën" : $"{ops} hapje me arkitrat, në të gjitha katet"); return string.Join(" · ", l);
    }
}
