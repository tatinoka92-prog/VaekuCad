using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>
/// Panelet mes trarëve që modeli i Revit-it i lë pa soletë janë soleta me traveta (zakoni i studios). Kur lexohet modeli ato bëhen soleta si të
/// tjerat, me id të vetën: i njohin njësoj plani, analiza, sasitë, 3D-ja dhe eksportet, dhe përdoruesi i zgjedh, i ndryshon ose i fshin.
/// </summary>
public static class JoistPanels
{
    /// <summary>Fillimi i id-së; pjesa tjetër është vendi i panelit, që id-ja të mbetet e njëjtë edhe pas një eksporti të ri.</summary>
    public const string Prefix = "ST_";

    /// <summary>Vlen për modelet e Revit-it; te projekti i vizatuar këtu fusha pa soletë është bosh, dhe MIDAS-i i jep vetë të gjitha soletat.</summary>
    public static bool For(VkProject p) => p.Source.StartsWith("revit", StringComparison.OrdinalIgnoreCase);

    public static bool Is(Element e) => e.Cat == Cat.Slab && e.Id.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>Kthen numrin e soletave që u shtuan; 0 kur rregulli RV-05 është i fikur ose kur kati nuk ka asnjë soletë në model.</summary>
    public static int Fill(VkProject p, Urim r, List<string>? log = null)
    {
        if (p.PanelsFilled || !r.PlanEmptyPanelsJoist) return 0;
        var found = new List<(double Z, List<P2> Cell)>(); PlanSheet.Floors(p, r.For(p.Info), found); p.PanelsFilled = true; if (found.Count == 0) return 0;
        var used = p.Elements.Select(e => e.Id).ToHashSet(); double area = 0; string type = SlabTypes.TypeOf(SlabKind.JoistCross, r.JoistDepth);
        foreach (var (z, cell) in found)
        {
            var c = Geo.Centroid(cell); string at = FormattableString.Invariant($"{Prefix}{Math.Round(z / 10):0}_{Math.Round(c.X / 100):0}_{Math.Round(c.Y / 100):0}"), id = at; for (int i = 2; !used.Add(id); i++) id = $"{at}_{i}";
            var lv = p.LevelsAt(c).OrderBy(l => Math.Abs(l.Elev - z)).FirstOrDefault(); area += Math.Abs(Geo.Area(cell)) / 1e6;
            p.Elements.Add(new Element { Id = id, Cat = Cat.Slab, Type = type, B = r.JoistDepth, BaseLevel = lv?.Name ?? "", Outline = cell.Select(q => new P3(q.X, q.Y, z)).ToList(), P1 = new P3(c.X, c.Y, z), P2 = new P3(c.X, c.Y, z) });
        }
        log?.Add($"Soletat me traveta: {found.Count} panele pa soletë në model ({Num.F(area, "0.#")} m²) u bënë soleta me traveta të kryqëzuara, h = {Num.Cm(r.JoistDepth)} cm (rregulli RV-05)."); return found.Count;
    }

    /// <summary>Kur ndryshon rregulli RV-05 ose lartësia e travetave: soletat e shtuara hiqen dhe bëhen përsëri sipas rregullave të reja.</summary>
    public static void Again(VkProject p, Urim r, List<string>? log = null)
    {
        if (!For(p)) return; p.Elements.RemoveAll(Is); p.PanelsFilled = false; Fill(p, r, log);
    }

    /// <summary>Soletat e shtuara që mbulohen nga një soletë e re në të njëjtin kat: e reja i zëvendëson.</summary>
    public static List<Element> Under(VkProject p, Element slab)
    {
        var o = slab.Outline.Select(q => q.XY).ToList(); if (o.Count < 3) return new(); var box = Geo.BoundsOf(o); double z = slab.Outline.Max(q => q.Z);
        return p.Elements.Where(e => Is(e) && e != slab && Math.Abs(e.Outline[0].Z - z) <= 650).Where(e =>
        {
            var c = e.Outline.Select(q => q.XY).ToList(); var b = Geo.BoundsOf(c); if (!b.Overlaps(box)) return false;
            var at = (from i in Enumerable.Range(0, 12) from j in Enumerable.Range(0, 12) select new P2(b.MinX + b.W * (i + 0.5) / 12, b.MinY + b.H * (j + 0.5) / 12)).Where(q => Geo.Inside(c, q)).ToList();
            return at.Count > 0 && at.Count(q => Geo.Inside(o, q)) >= 0.75 * at.Count;
        }).ToList();
    }
}
