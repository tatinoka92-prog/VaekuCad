using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>
/// Fleta K-SP siç punohet në ekran: plani i katit të hapur (etiketat dhe kuotat e tij kapen) dhe poshtë tij pjesa tjetër e fletës – korniza,
/// titulli, legjenda, çelësi i kuotave dhe plani i dytë kur ka. Gjithçka në koordinatat e planit (mm letre, 0,0 i projektit).
/// </summary>
public sealed class PlanPaper
{
    public Sheet Sheet { get; }
    public SheetPlan Plan { get; }
    /// <summary>Kufiri i letrës.</summary>
    public Box Page { get; }
    /// <summary>Kutia e planit të vizatuar.</summary>
    public Box View { get; }
    public IReadOnlyList<Prim> Ground { get; }
    /// <summary>Legjenda dhe çelësi i kuotave, që zhvendosen me maus.</summary>
    public IReadOnlyList<(string Name, Box Box, IReadOnlyList<Prim> Items)> Parts { get; }
    /// <summary>Planet e tjera në të njëjtën fletë.</summary>
    public IReadOnlyList<(PlanSheet.Floor Floor, Box Box)> Others { get; }

    PlanPaper(Sheet s, SheetPlan plan, ProjectInfo info)
    {
        Sheet = s; Plan = plan; var by = plan.At * -1; Box Of(Box b) => new(b.MinX + by.X, b.MinY + by.Y, b.MaxX + by.X, b.MaxY + by.Y);
        Page = Of(new Box(0, 0, s.Format.W, s.Format.H)); View = plan.View.Extents;
        var all = s.Build(info).Items; int n = all.Count - s.Content.Items.Count;      // përpara përmbajtjes: korniza dhe titulli
        Ground = all.Where((_, i) => i < n + plan.From || i >= n + plan.To).Select(x => x.Move(by)).ToList();
        Parts = s.Parts.Select(x => (x.Name, Of(x.Box), (IReadOnlyList<Prim>)s.Content.Items.Skip(x.From).Take(x.To - x.From).Select(i => i.Move(by)).ToList())).ToList();
        Others = s.Plans.Where(x => x != plan).Select(x => { var e = x.View.Extents; return (x.Floor, Of(new Box(e.MinX + x.At.X, e.MinY + x.At.Y, e.MaxX + x.At.X, e.MaxY + x.At.Y))); }).ToList();
    }

    /// <summary>Fleta ku del kati; null kur asnjë fletë nuk e ka.</summary>
    public static PlanPaper? Of(IEnumerable<Sheet> sheets, Level lv, ProjectInfo info)
    {
        foreach (var s in sheets) if (s.Plans.FirstOrDefault(x => x.Floor.Has(lv)) is { } plan) return new PlanPaper(s, plan, info);
        return null;
    }

    /// <summary>Pjesa e fletës nën pikën <paramref name="q"/>: legjenda ose çelësi.</summary>
    public string? PartAt(P2 q) => Parts.Where(x => x.Box.Inflate(1).Contains(q)).Select(x => x.Name).FirstOrDefault();
}
