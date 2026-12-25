using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>Mënyra e ndërtimit të krahut (docs/SHKALLET_MODELET.md §1–§12).</summary>
public enum StairForm
{
    /// <summary>Pllakë e pjerrët me shkelës sipër (§1–§5): rasti i zakonshëm, i armuar nga pluginu.</summary>
    Monolit,
    /// <summary>Pllakë e palosur pa pllakë poshtë, "sharrë" (§12).</summary>
    Sharre,
    /// <summary>Shkelës konsolë nga muri (§7).</summary>
    Konsol,
    /// <summary>Pllakë që punon tërthor ndërmjet dy mureve/trarëve anësorë (§6).</summary>
    Terthore,
    /// <summary>Krah i lakuar: helikoidale ose spirale (§9–§10).</summary>
    Helikoidale,
}

/// <summary>Njohja e llojit të krahut dhe e paraqitjes së shkallës (U, L, në vijë, tre krahë, helikoidale…).</summary>
public static class StairForms
{
    public static bool IsFlight(Element e) => e.Cat == Cat.Stair && (e.Steps > 0 || Math.Abs(e.P2.Z - e.P1.Z) > 100);

    /// <summary>Krah i lakuar: vija e ecjes largohet &gt; 50 mm nga korda P1 → P2.</summary>
    public static bool Curved(Element e)
    {
        if (e.Path is not { Count: > 2 } path) return false;
        var a = path[0].XY; var b = path[^1].XY;
        if ((b - a).Len < 1) return true;
        return path.Any(q => Geo.DistToSeg(q.XY, a, b) > 50);
    }

    public static StairForm Of(Element e)
    {
        var t = (e.Type + " " + e.Mark).ToUpperInvariant();
        if (Curved(e) || t.Contains("HELIK") || t.Contains("SPIRAL") || t.Contains("LAKUAR")) return StairForm.Helikoidale;
        if (t.Contains("KONSOL")) return StairForm.Konsol;
        if (t.Contains("SHARR") || t.Contains("PALOS") || t.Contains("FOLDED")) return StairForm.Sharre;
        if (t.Contains("TËRTHOR") || t.Contains("TERTHOR")) return StairForm.Terthore;
        return StairForm.Monolit;
    }

    public static string Name(StairForm f) => f switch
    {
        StairForm.Sharre => "sharrë (pllakë e palosur)",
        StairForm.Konsol => "shkelës konsolë nga muri",
        StairForm.Terthore => "pllakë tërthore ndërmjet mureve",
        StairForm.Helikoidale => "helikoidale (krah i lakuar)",
        _ => "monolite (pllakë e pjerrët)",
    };

    public static string Short(StairForm f) => f switch
    {
        StairForm.Sharre => "sharrë", StairForm.Konsol => "konsol", StairForm.Terthore => "tërthore", StairForm.Helikoidale => "helikoidale",
        _ => "monolite",
    };

    /// <summary>Paraqitja e krahëve të një kati: "një krah", "në vijë", "U", "L", "tre krahë", "helikoidale", "n krahë".</summary>
    public static string Layout(IReadOnlyList<Element> flights)
    {
        if (flights.Count == 0) return "";
        if (flights.Any(Curved)) return "helikoidale";
        var d = flights.OrderBy(f => Math.Min(f.P1.Z, f.P2.Z)).Select(Dir).ToList();
        if (d.Count == 1) return "një krah";
        bool Par(P2 a, P2 b) => a.Dot(b) > 0.98;
        bool Anti(P2 a, P2 b) => a.Dot(b) < -0.98;
        bool Perp(P2 a, P2 b) => Math.Abs(a.Dot(b)) < 0.1;
        if (d.Count == 2) return Par(d[0], d[1]) ? "në vijë me pushim" : Anti(d[0], d[1]) ? "U me pushim në mes" : Perp(d[0], d[1]) ? "L me pushim në qoshe" : "dy krahë";
        if (d.Count == 3 && Perp(d[0], d[1]) && Perp(d[1], d[2]) && Anti(d[0], d[2])) return "tre krahë rreth vrimës";
        if (d.All(x => Par(x, d[0]))) return $"{d.Count} krahë në vijë";
        return $"{d.Count} krahë";
    }

    /// <summary>Drejtimi i ngjitjes në plan (nga poshtë lart).</summary>
    public static P2 Dir(Element e)
    {
        bool up = e.P1.Z <= e.P2.Z;
        var a = up ? e.P1.XY : e.P2.XY; var b = up ? e.P2.XY : e.P1.XY;
        if (e.Path is { Count: > 1 } path)
        {
            var q0 = path[0].Z <= path[^1].Z ? path[0].XY : path[^1].XY;
            var q1 = path[0].Z <= path[^1].Z ? path[1].XY : path[^2].XY;
            return (q1 - q0).Len > 1e-6 ? (q1 - q0).Unit : new P2(1, 0);
        }
        return (b - a).Len > 1e-6 ? (b - a).Unit : new P2(1, 0);
    }
}

/// <summary>Një shkallë në gjithë lartësinë (të gjitha katet e së njëjtës markë).</summary>
public sealed class StairTower
{
    public string Mark { get; init; } = "";
    /// <summary>Kulla ku ngrihet; "" = pjesa e përbashkët ose projekt me një objekt.</summary>
    public string Tower { get; init; } = "";
    public string Name => Tower.Length > 0 ? $"{Mark} – {Tower}" : Mark;
    public List<Element> Flights { get; } = new();
    public List<Element> Landings { get; } = new();
    public IEnumerable<Element> All => Flights.Concat(Landings);
    public double Z0 => All.Min(e => Math.Min(e.P1.Z, e.P2.Z));
    public double Z1 => All.Max(e => Math.Max(e.P1.Z, e.P2.Z));
    public Box Bounds => Geo.BoundsOf(All.SelectMany(e => e.Outline.Select(q => q.XY)));
    /// <summary>Paraqitja e katit të parë dhe e kateve të tjera (zakonisht e njëjtë).</summary>
    public List<(string Level, double Z0, double Z1, string Layout, List<Element> Flights)> Storeys { get; } = new();
    public HashSet<StairForm> Forms { get; } = new();
    public string Layout => string.Join(" / ", Storeys.Select(s => s.Layout).Distinct());
    public string FormText => string.Join(", ", Forms.Select(StairForms.Name));
}

public static class StairTowers
{
    public static List<StairTower> Of(VkProject p)
    {
        var res = new List<StairTower>();
        var book = new LevelBook(p);
        // çdo kullë ka shkallën e vet; ajo e kullës tip është e njëjtë me të parën dhe nuk vizatohet përsëri
        foreach (var g in p.Of(Cat.Stair).Where(e => e.Outline.Count >= 3).GroupBy(e => (Mark: e.Mark.Length > 0 ? e.Mark : "SHK1", Tower: p.TowerOf(e))).Where(g => g.Key.Tower is not { Like.Length: > 0 })
                              .OrderBy(g => g.Key.Mark, NaturalComparer.Instance).ThenBy(g => g.Key.Tower?.Name ?? "", NaturalComparer.Instance))
        {
            var levels = book.Of(g.Key.Tower?.Name ?? "");
            var t = new StairTower { Mark = g.Key.Mark, Tower = g.Key.Tower?.Name ?? "" };
            foreach (var e in g) (StairForms.IsFlight(e) ? t.Flights : t.Landings).Add(e);
            if (t.Flights.Count == 0) continue;
            foreach (var f in t.Flights) t.Forms.Add(StairForms.Of(f));
            // katet: krahët që nisin ndërmjet dy niveleve të njëpasnjëshme
            foreach (var sg in t.Flights.GroupBy(f => levels.LastOrDefault(l => l.Elev <= Math.Min(f.P1.Z, f.P2.Z) + 60)?.Name ?? Num.Level(Math.Min(f.P1.Z, f.P2.Z)))
                                        .OrderBy(sg => sg.Min(f => Math.Min(f.P1.Z, f.P2.Z))))
            {
                var fl = sg.OrderBy(f => Math.Min(f.P1.Z, f.P2.Z)).ToList();
                t.Storeys.Add((sg.Key, fl.Min(f => Math.Min(f.P1.Z, f.P2.Z)), fl.Max(f => Math.Max(f.P1.Z, f.P2.Z)), StairForms.Layout(fl), fl));
            }
            res.Add(t);
        }
        return res;
    }
}
