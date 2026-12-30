using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>Një plan në fletën K-SP.</summary>
/// <param name="View">Plani i vizatuar (mm letre, 0,0 i projektit).</param>
/// <param name="At">Ku bie 0,0 e projektit në fletë.</param>
/// <param name="Window">Pjesa që duket (mm reale), null = gjithë plani.</param>
/// <param name="From">Pjesët e planit te përmbajtja e fletës: nga, deri (pa të fundit).</param>
public sealed record SheetPlan(PlanSheet.Floor Floor, Drawing View, PlanSheet.Frame Frame, P2 At, int Sc, Box? Window, int From, int To);

/// <summary>Legjenda ose çelësi i kuotave në fletën K-SP: vendi (mm fletë) dhe pjesët te përmbajtja.</summary>
public sealed record SheetPart(string Name, Box Box, int From, int To)
{
    public const string Legend = "legjenda", Key = "çelësi";
}

public static partial class PlanSheet
{
    static void Place(Drawing c, List<SheetPlan> on, Floor fl, Drawing view, Frame fr, P2 at, int sc, Box? window)
    {
        int n = c.Items.Count; c.Add(view, at); on.Add(new SheetPlan(fl, view, fr, at, sc, window, n, c.Items.Count));
    }
    static void Place(Drawing c, List<SheetPart> on, string name, Drawing part, P2 at)
    {
        int n = c.Items.Count; c.Add(part, at); var e = part.Extents; on.Add(new SheetPart(name, new Box(e.MinX + at.X, e.MinY + at.Y, e.MaxX + at.X, e.MaxY + at.Y), n, c.Items.Count));
    }

    /// <summary>
    /// Fletët kur përdoruesi ka zgjedhur vetë shkallën, formatin, pjesën që duket ose vendin (<see cref="PlanPage"/>). Planet me zgjedhje të
    /// përbashkëta bien edhe këtu njëri mbi tjetrin; kati me fletën e vet del më vete, në radhën e tij.
    /// </summary>
    static List<Sheet> ByHand(VkProject p, Urim r, List<Floor> fls, PlanNotes notes)
    {
        // planet e plota për çdo shkallë: një herë, me kornizën e përbashkët të të gjitha kateve
        var full = new Dictionary<int, (Frame Fr, Drawing[] V, Box U)>();
        (Frame Fr, Drawing[] V, Box U) Full(int sc)
        {
            if (full.TryGetValue(sc, out var x)) return x;
            var fr = CommonFrame(p, fls, sc, r, notes); var v = new Drawing[fls.Count]; Parallel.For(0, fls.Count, i => v[i] = View(p, fls[i], sc, r, fr, out _, notes: notes));
            var u = Box.Empty; foreach (var d in v) u.Add(d.Extents); return full[sc] = (fr, v, u);
        }
        var common = notes.CommonPage(fls[0].Tower); var res = new List<(int Order, Sheet S)>();
        var rest = Enumerable.Range(0, fls.Count).Where(i => !notes.OwnPage(fls[i])).ToList(); if (rest.Count > 0) Sheets(rest, common);
        for (int i = 0; i < fls.Count; i++) if (notes.OwnPage(fls[i])) Sheets(new List<int> { i }, notes.PageOf(fls[i]));
        return res.OrderBy(x => x.Order).Select(x => x.S).ToList();

        void Sheets(List<int> ix, PlanPage o)
        {
            var mine = ix.Select(i => fls[i]).ToList(); var text = Notes(p, mine, r); var window = o.Window;
            var ke = o.NoKey ? Box.Empty : LevelKey(p, mine).Extents; var le0 = o.NoLegend ? Box.Empty : Legend(mine).Extents;
            double sideW = Math.Max(ke.W, le0.W), sideH = le0.H + ke.H + (ke.H > 0 && le0.H > 0 ? Gap : 0), gap = sideW > 0 ? Gap : 0;
            var scales = o.Sc > 0 ? new List<int> { o.Sc } : Scales.Where(s => s >= r.PlanScale).DefaultIfEmpty(r.PlanScale).ToList();
            for (int si = 0; si < scales.Count; si++)
            {
                int sc = scales[si]; bool last = si == scales.Count - 1; Frame fr; Drawing[] views; Box u;
                if (window is { } w)
                {
                    var f = full.TryGetValue(sc, out var known) ? known.Fr : CommonFrame(p, fls, sc, r, notes); var v = new Drawing[ix.Count]; fr = f;
                    Parallel.For(0, ix.Count, i => v[i] = View(p, mine[i], sc, r, f, out _, notes: notes, window: w, edge: !o.NoFrame));
                    views = v; u = Box.Empty; foreach (var d in v) u.Add(d.Extents);
                }
                else { var a = Full(sc); (fr, u) = (a.Fr, a.U); views = ix.Select(i => a.V[i]).ToArray(); }
                (bool Ok, bool Left) Fits(SheetFormat f, int n)
                {
                    var a = f.Area; double ph = n * u.H + Gap * (n - 1); if (sideH > a.H || sideW > a.W) return (false, false);
                    return u.W + gap + sideW <= a.W && ph <= a.H ? (true, true) : (u.W <= a.W && ph + (sideH > 0 ? Gap : 0) + sideH <= a.H, false);
                }
                (SheetFormat F, int N, bool Left, bool Ok)? pick = null; int two = o.One || mine.Count < 2 ? 1 : 2;
                foreach (var f in o.Sheet is { } hand ? new[] { hand } : Formats.HOR)
                {
                    if (o.Sheet is null && f != Formats.A0 && !TitleBlock.NotesFit(f, text)) continue;
                    var one = Fits(f, 1); if (!one.Ok) continue; var both = two == 2 ? Fits(f, 2) : default;
                    pick = both.Ok ? (f, 2, both.Left, true) : (f, 1, one.Left, true); break;
                }
                // shkalla ose formati me dorë mbetet edhe kur plani nuk nxë: paralajmërim, jo ndryshim i fshehtë
                if (pick is null && !last) continue;
                var pk = pick ?? (o.Sheet ?? Formats.A0, 1, true, false); var ar = pk.Item1.Area; int per = pk.Item2;
                double availW = pk.Item3 ? ar.W - sideW - gap : ar.W, availH = pk.Item3 ? ar.H : ar.H - sideH - (sideH > 0 ? Gap : 0), all = per * u.H + Gap * (per - 1);
                double x = ar.MinX + (pk.Item4 ? Math.Max(0, (availW - u.W) / 2) : (availW - u.W) / 2) - u.MinX + o.Dx, yTop = ar.MaxY - (pk.Item4 ? Math.Max(0, (availH - all) / 2) : (availH - all) / 2) + o.Dy;
                for (int i = 0; i < mine.Count; i += per)
                {
                    var grp = mine.Skip(i).Take(per).ToList(); var c = new Drawing(); var on = new List<SheetPlan>(); var parts = new List<SheetPart>();
                    for (int j = 0; j < grp.Count; j++) Place(c, on, grp[j], views[i + j], fr, new P2(x, yTop - j * (u.H + Gap) - u.MaxY), sc, window);
                    if (!o.NoKey) { var key = LevelKey(p, grp); Place(c, parts, SheetPart.Key, key, new P2(ar.MaxX - ke.MaxX, ar.MinY - ke.MinY) + PlanPage.Shift(o.Key)); }
                    if (!o.NoLegend) { var legend = Legend(grp); var le = legend.Extents; Place(c, parts, SheetPart.Legend, legend, new P2(ar.MaxX - sideW - le.MinX, ar.MinY + (o.NoKey ? 0 : ke.H + Gap) - le.MinY) + PlanPage.Shift(o.Legend)); }
                    var sh = new Sheet { Format = pk.Item1, Content = c, Scales = $"1:{sc}", Title = grp.Count == 1 ? ViewTitle(grp[0]) : "PLANET E STRUKTURAVE: " + string.Join("; ", grp.Select(fl => fl.Typical ? $"{fl.Label} (TIP)" : $"{fl.Label} {Num.Level(fl.Z)}")) };
                    sh.Notes.AddRange(Notes(p, grp, r)); AddMarks(sh, grp); sh.Plans.AddRange(on); sh.Parts.AddRange(parts);
                    if (!pk.Item4) sh.Warnings.Add($"Plani nuk nxë në {pk.Item1.Name} në 1:{sc}: zgjidh shkallë ose fletë tjetër, ose prit pamjen.");
                    else if (o.Sc == 0 && sc != r.PlanScale) sh.Warnings.Add($"Plani nuk nxë në {(o.Sheet ?? Formats.A0).Name} në 1:{r.PlanScale}: u vizatua në 1:{sc}.");
                    res.Add((ix[i], sh));
                }
                return;
            }
        }
    }
}
