using Vk.Core.Drawing;

namespace Vk.Core.Analysis;

/// <summary>
/// Soletat që modeli i Revit-it i ka larg çdo kati (mbulesa e ashensorit mbi tarracë, mezanina pa Level) nuk i takojnë asnjë plani: do të mbeteshin
/// pa plan strukture, pa armim dhe jashtë analizës. Kur lexohet modeli ato marrin katin e vet; kati riemërtohet ose fshihet te Katet, si çdo tjetër.
/// </summary>
public static class SlabLevels
{
    /// <summary>Fillimi i çelësit; pjesa tjetër është kuota në cm, që çelësi të mbetet i njëjtë edhe pas një eksporti të ri.</summary>
    public const string Prefix = "LV_";
    /// <summary>Soleta mes dy kateve bëhet kat vetëm mbi këtë sipërfaqe: më e vogla është pushim shkalle ose raft.</summary>
    public const double MinArea = 15e6;
    const double Near = 600;

    public static bool Is(Level l) => l.Key.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>Shton katet që mungojnë; kthen sa u shtuan.</summary>
    public static int Fill(VkProject p, List<string>? log = null)
    {
        if (p.Levels.Count == 0) return 0; var book = new LevelBook(p);
        var free = p.Of(Cat.Slab).Where(e => e.Role.Length == 0 && e.Outline.Count >= 3 && PlanSheet.KindOf(e) is not (SlabKind.Ramp or SlabKind.Pool or SlabKind.Pit or SlabKind.Cap or SlabKind.Footing or SlabKind.Raft) && PlanSheet.Owner(e, book) is null)
            .Select(e => (E: e, Z: Math.Round(e.Outline.Max(q => q.Z)), A: Math.Abs(Geo.Area(e.Outline.Select(q => q.XY).ToList())), Tower: p.TowerOf(e)?.Name ?? "", Lv: book.For(e))).Where(x => x.Lv.Count > 0 && x.Z > x.Lv[0].Elev).ToList();
        int n = 0;
        foreach (var t in free.GroupBy(x => x.Tower))
        {
            double top = t.First().Lv[^1].Elev; var left = t.OrderByDescending(x => x.A).ThenBy(x => x.Z).ToList();
            while (left.Count > 0)
            {
                // kuota e soletës më të madhe; të tjerat deri 60 cm larg saj dalin në të njëjtin plan, si soletat e ulura
                double z = left[0].Z; var on = left.Where(x => Math.Abs(x.Z - z) <= Near).ToList(); left.RemoveAll(on.Contains);
                bool roof = z > top; if (!roof && on.Sum(x => x.A) < MinArea) continue;
                string name = !roof ? $"KUOTA {Num.Level(z)}" : on.All(x => OverCore(p, x.E, z)) ? "MBULESA E ASHENSORIT" : "MBULESA"; string own = name; for (int i = 2; p.Levels.Any(l => l.Tower == t.Key && l.Name == name); i++) name = $"{own} {i}";
                p.Levels.Add(new Level { Name = name, Elev = z, Tower = t.Key, Key = FormattableString.Invariant($"{Prefix}{Math.Round(z / 10):0}") + (t.Key.Length > 0 ? "_" + t.Key : "") }); n++;
                log?.Add($"{on.Count} {(on.Count == 1 ? "soletë" : "soleta")} në kuotën {Num.Level(z)} nuk i {(on.Count == 1 ? "takonte" : "takonin")} asnjë kati të modelit: u shtua kati «{name}», që të kenë planin dhe armimin e tyre.");
            }
        }
        if (n > 0) p.Levels = p.Levels.OrderBy(l => l.Elev).ToList();
        return n;
    }

    /// <summary>Soleta që mbulon një kafaz: së paku tri mure mbarojnë nën të, brenda konturit të saj.</summary>
    static bool OverCore(VkProject p, Element e, double z)
    {
        var o = e.Outline.Select(q => q.XY).ToList(); bool In(P2 q) => Geo.Inside(o, q) || Geo.DistToPoly(o, q) < 300;
        return p.Of(Cat.Wall).Count(w => Math.Abs(Edit.PlanLevel.Top(w) - z) <= Near && In(w.P1.XY) && In(w.P2.XY)) >= 3;
    }
}
