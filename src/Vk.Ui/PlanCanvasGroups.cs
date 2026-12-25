using System.Windows;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>Grupet e mureve në plan: kur zgjidhet një mur i grupit, të tjerat dalin me vijë të ndërprerë dhe grupi me emrin e vet.</summary>
public sealed partial class PlanCanvas
{
    static readonly Color GroupInk = Color.FromRgb(0x7A, 0x3E, 0xB1);

    void DrawGroups(DrawingContext dc, PlanEditor ed, List<Rect> used)
    {
        if (ed.S.Live.WallGroups is not { Count: > 0 } gs || ed.Busy || ed.Tool != PlanTool.Select) return;
        foreach (var g in gs)
        {
            var ids = g.Walls.ToHashSet(); var els = ed.Lv.Els.Where(e => e.Cat == Cat.Wall && ids.Contains(e.Id)).ToList(); if (!els.Any(e => ed.Sel.Contains(e.Id) || e.Id == _hover)) continue;
            foreach (var e in els) dc.DrawGeometry(Br(GroupInk, 0.10), Pn(GroupInk, 2, true), Shape(e.Poly, e.Holes));
            var top = els.SelectMany(e => e.Poly).MaxBy(q => q.Y - q.X * 0.2); var at = ToPx(top); Tag(dc, $"{g.Name} · {els.Count} mure", new Point(at.X - 30, at.Y - 30), GroupInk, used);
        }
    }
}
