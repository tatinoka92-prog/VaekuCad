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
    /// <summary>Krah me shkelës të kthyer (me erashkë): vija e ecjes në model është e drejtë dhe më e shkurtër se shkelësit (§4).</summary>
    Kthyer,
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

    /// <summary>Shkelësi më i vogël që ecet; nën të ngritjet nuk nxënë në vijën e drejtë P1 → P2 (shkallë me shkelës të kthyer).</summary>
    public const double LeastTread = 200;

    /// <summary>
    /// Krah me shkelës të kthyer: Revit jep vijë të drejtë, por ngritjet nuk nxënë në të (p.sh. 15 ngritje në 1.62 m),
    /// ose vija del jashtë konturës (krah L me shumë shkelës).
    /// </summary>
    public static bool Winder(Element e) => e.Steps > 2 && !Curved(e) && ((e.P2.XY - e.P1.XY).Len / (e.Steps - 1) < LeastTread || Bends(e));

    static bool Bends(Element e)
    {
        if (e.Outline.Count < 6) return false; var ol = e.Outline.Select(q => q.XY).ToList(); var a = e.P1.XY; var d = e.P2.XY - a;
        return Enumerable.Range(1, 9).Select(i => a + d * (i / 10.0)).Any(q => !Geo.Inside(ol, q) && Geo.DistToPoly(ol, q) > 150);
    }

    /// <summary>Vija e ecjes (nga poshtë lart) e krahut me shkelës të kthyer, nga kontura; null kur krahu nuk është i tillë.</summary>
    public static List<P2>? WinderWalk(Element e)
    {
        if (e.Outline.Count < 6 || !Winder(e)) return null; bool up = e.P1.Z <= e.P2.Z;
        return WinderPath.Of(e.Outline.Select(q => q.XY).ToList(), up ? e.P1.XY : e.P2.XY, up ? e.P2.XY : e.P1.XY);
    }

    static IEnumerable<IGrouping<(double, double), Element>> Runs(IEnumerable<Element> flights) =>
        flights.GroupBy(f => (Math.Round(Math.Min(f.P1.Z, f.P2.Z) / 20), Math.Round(Math.Max(f.P1.Z, f.P2.Z) / 20)));

    /// <summary>Krahët e një ngjitjeje: nga ata krah për krah (të njëjtat kuota) merret vetëm një.</summary>
    public static List<Element> Climb(IReadOnlyList<Element> flights) => Runs(flights).Select(g => g.First()).ToList();

    /// <summary>Sa shkallë të plota janë krah për krah në të njëjtin kat: çdo pjesë e lartësisë ka po aq krahë.</summary>
    public static int Twins(IReadOnlyList<Element> flights) => Runs(flights).Select(g => g.Count()).Distinct().ToList() is { Count: 1 } one ? one[0] : 1;

    public static StairForm Of(Element e)
    {
        var t = (e.Type + " " + e.Mark).ToUpperInvariant();
        if (Curved(e) || t.Contains("HELIK") || t.Contains("SPIRAL") || t.Contains("LAKUAR")) return StairForm.Helikoidale;
        if (t.Contains("KONSOL")) return StairForm.Konsol;
        if (t.Contains("SHARR") || t.Contains("PALOS") || t.Contains("FOLDED")) return StairForm.Sharre;
        if (t.Contains("TËRTHOR") || t.Contains("TERTHOR")) return StairForm.Terthore;
        return Winder(e) ? StairForm.Kthyer : StairForm.Monolit;
    }

    public static string Name(StairForm f) => f switch
    {
        StairForm.Sharre => "sharrë (pllakë e palosur)",
        StairForm.Konsol => "shkelës konsolë nga muri",
        StairForm.Terthore => "pllakë tërthore ndërmjet mureve",
        StairForm.Helikoidale => "helikoidale (krah i lakuar)",
        StairForm.Kthyer => "me shkelës të kthyer",
        _ => "monolite (pllakë e pjerrët)",
    };

    public static string Short(StairForm f) => f switch
    {
        StairForm.Sharre => "sharrë", StairForm.Konsol => "konsol", StairForm.Terthore => "tërthore", StairForm.Helikoidale => "helikoidale", StairForm.Kthyer => "shkelës të kthyer",
        _ => "monolite",
    };

    /// <summary>Paraqitja e krahëve të një kati: "një krah", "në vijë", "U", "L", "tre krahë", "helikoidale", "n krahë".</summary>
    public static string Layout(IReadOnlyList<Element> flights)
    {
        if (flights.Count == 0) return "";
        if (Twins(flights) is > 1 and var tw) return $"{tw} shkallë, {Layout(Climb(flights))}";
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
    /// <summary>Vendi sipas akseve, vetëm kur e njëjta markë ka shkallë të ndryshme në vende të ndryshme.</summary>
    public string At { get; set; } = "";
    /// <summary>Sa shkallë të njëjta (ose të pasqyruara) me këtë markë ka në plan: vizatohet vetëm e para.</summary>
    public int Copies { get; set; } = 1;
    /// <summary>Elementet e kësaj shkalle dhe të shkallëve të njëjta me të.</summary>
    public HashSet<string> Ids { get; } = new();
    public string Name => (Tower.Length > 0 ? $"{Mark} – {Tower}" : Mark) + (At.Length > 0 ? $" ({At})" : "");
    public string Title => Copies > 1 ? $"{Name} (×{Copies})" : Name;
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
    /// <summary>Sa shkallë bëjnë këto elemente: krahët dhe sheshpushimet e së njëjtës shkallë numërohen një herë.</summary>
    public static int Count(IEnumerable<Element> els) => els.GroupBy(e => e.Mark).Sum(g => Math.Max(1, Spots(g).Values.Distinct().Count()));

    /// <summary>
    /// Vendet në plan të shkallëve me të njëjtën markë (p.sh. dy kafaze, një në çdo objekt): elementet me kontura më larg se 3 m
    /// nga njëra-tjetra janë shkallë të ndryshme; ato pa markë (Revit) më larg se 1 m, se atje asgjë nuk thotë që janë një shkallë.
    /// Numrat nga lart-majtas; id e elementit → vendi.
    /// </summary>
    public static Dictionary<string, int> Spots(IEnumerable<Element> els)
    {
        var groups = new List<(Box B, List<string> Ids, bool Named)>();
        foreach (var e in els.Where(e => e.Outline.Count >= 3))
        {
            var b = Geo.BoundsOf(e.Outline.Select(q => q.XY)); var ids = new List<string> { e.Id }; bool named = e.Mark.Length > 0;
            bool Near((Box B, List<string> Ids, bool Named) g) { double far = named && g.Named ? 3000 : 1000; return g.B.MinX <= b.MaxX + far && g.B.MaxX >= b.MinX - far && g.B.MinY <= b.MaxY + far && g.B.MaxY >= b.MinY - far; }
            foreach (var g in groups.Where(Near).ToList())
            {
                b.Add(g.B); ids.AddRange(g.Ids); named |= g.Named; groups.Remove(g);
            }
            groups.Add((b, ids, named));
        }
        return groups.OrderByDescending(g => Math.Round(g.B.Center.Y / 1000)).ThenBy(g => g.B.Center.X).SelectMany((g, i) => g.Ids.Select(id => (id, i))).GroupBy(x => x.id).ToDictionary(x => x.Key, x => x.First().i);
    }

    /// <summary>Forma e shkallës në gjithë lartësinë, e njëjtë edhe kur është pasqyruar ose rrotulluar.</summary>
    static string Shape(StairTower t)
    {
        double R(double x) => Math.Round(x / 20);
        var b = t.Bounds;
        return $"{R(Math.Min(b.W, b.H))}x{R(Math.Max(b.W, b.H))}|{t.Landings.Count}|" + string.Join(";", t.Storeys.Select(s => $"{s.Level}:{R(s.Z0)}:{R(s.Z1)}:" +
            string.Join(",", s.Flights.Select(f => $"{StairForms.Of(f)}/{f.Steps}/{R((f.P2.XY - f.P1.XY).Len)}/{R(Math.Min(f.P1.Z, f.P2.Z))}/{R(f.B)}"))));
    }

    /// <summary>
    /// Emri i çdo elementi shkalle: marka e vet; pa markë (Revit) ai i shkallës ku bën pjesë, përndryshe SHK1, SHK2, … sipas vendit në plan.
    /// Shkallët krejt të njëjta (edhe të pasqyruara) marrin të njëjtin emër.
    /// </summary>
    public static Dictionary<string, string> Marks(VkProject p)
    {
        var all = p.Of(Cat.Stair).ToList(); var res = all.ToDictionary(e => e.Id, e => e.Mark.Length > 0 ? e.Mark : "SHK1");
        if (all.All(e => e.Mark.Length > 0)) return res;
        var used = all.Where(e => e.Mark.Length > 0).Select(e => e.Mark).ToHashSet(); var named = new List<(string Shape, string Mark)>(); var book = new LevelBook(p); int next = 1;
        static double Apart(Element a, Element b)
        {
            Box x = Geo.BoundsOf(a.Outline.Select(q => q.XY)), y = Geo.BoundsOf(b.Outline.Select(q => q.XY));
            return new P2(Math.Max(0, Math.Max(x.MinX - y.MaxX, y.MinX - x.MaxX)), Math.Max(0, Math.Max(x.MinY - y.MaxY, y.MinY - x.MaxY))).Len;
        }
        foreach (var g in all.Where(e => e.Outline.Count >= 3).GroupBy(e => p.TowerOf(e)?.Name ?? "").OrderBy(g => g.Key, NaturalComparer.Instance))
        {
            var blank = g.Where(e => e.Mark.Length == 0).ToList(); var given = g.Where(e => e.Mark.Length > 0).ToList(); var spots = Spots(blank); var levels = book.Of(g.Key);
            foreach (var sp in blank.GroupBy(e => spots[e.Id]).OrderBy(x => x.Key))
            {
                // pushimi pa markë pranë krahëve me markë: emri i shkallës më të afërt
                var own = given.Select(e => (e.Mark, D: sp.Min(o => Apart(o, e)))).Where(x => x.D <= 1000).OrderBy(x => x.D).FirstOrDefault(); string? mark = own.Mark;
                if (mark is null)
                {
                    var t = Make("", g.Key, levels, sp); string shape = t.Flights.Count > 0 ? Shape(t) : "";
                    mark = named.FirstOrDefault(x => x.Shape == shape).Mark;
                    if (mark is null) { while (used.Contains($"SHK{next}")) next++; mark = $"SHK{next}"; used.Add(mark); named.Add((shape, mark)); }
                }
                foreach (var e in sp) res[e.Id] = mark;
            }
        }
        return res;
    }

    /// <summary>Emri i shkallës së një elementi (<see cref="Marks"/>).</summary>
    public static string MarkOf(VkProject p, Element e) => e.Mark.Length > 0 ? e.Mark : Marks(p).GetValueOrDefault(e.Id, "SHK1");

    /// <summary>Një shkallë nga elementet e saj, me krahët sipas kateve.</summary>
    static StairTower Make(string mark, string tower, List<Level> levels, IEnumerable<Element> els)
    {
        var t = new StairTower { Mark = mark, Tower = tower };
        foreach (var e in els) { (StairForms.IsFlight(e) ? t.Flights : t.Landings).Add(e); t.Ids.Add(e.Id); }
        foreach (var f in t.Flights) t.Forms.Add(StairForms.Of(f));
        // katet: krahët që nisin ndërmjet dy niveleve të njëpasnjëshme
        foreach (var sg in t.Flights.GroupBy(f => levels.LastOrDefault(l => l.Elev <= Math.Min(f.P1.Z, f.P2.Z) + 60)?.Name ?? Num.Level(Math.Min(f.P1.Z, f.P2.Z)))
                                    .OrderBy(sg => sg.Min(f => Math.Min(f.P1.Z, f.P2.Z))))
        {
            var fl = sg.OrderBy(f => Math.Min(f.P1.Z, f.P2.Z)).ToList();
            t.Storeys.Add((sg.Key, fl.Min(f => Math.Min(f.P1.Z, f.P2.Z)), fl.Max(f => Math.Max(f.P1.Z, f.P2.Z)), StairForms.Layout(fl), fl));
        }
        return t;
    }

    public static List<StairTower> Of(VkProject p)
    {
        var res = new List<StairTower>(); var marks = Marks(p);
        var book = new LevelBook(p);
        // çdo kullë ka shkallën e vet; ajo e kullës tip është e njëjtë me të parën dhe nuk vizatohet përsëri
        foreach (var g in p.Of(Cat.Stair).Where(e => e.Outline.Count >= 3).GroupBy(e => (Mark: marks[e.Id], Tower: p.TowerOf(e))).Where(g => g.Key.Tower is not { Like.Length: > 0 })
                              .OrderBy(g => g.Key.Mark, NaturalComparer.Instance).ThenBy(g => g.Key.Tower?.Name ?? "", NaturalComparer.Instance))
        {
            var levels = book.Of(g.Key.Tower?.Name ?? "");
            var spots = Spots(g); var made = new List<StairTower>();
            foreach (var sp in g.GroupBy(e => spots[e.Id]).OrderBy(x => x.Key))
            {
                var t = Make(g.Key.Mark, g.Key.Tower?.Name ?? "", levels, sp);
                if (t.Flights.Count == 0) continue;
                if (made.FirstOrDefault(x => Shape(x) == Shape(t)) is { } same) { same.Copies++; same.Ids.UnionWith(t.Ids); continue; }
                made.Add(t);
            }
            if (made.Count > 1) foreach (var t in made) t.At = GridRef.Label(p, t.Bounds.Center, 1e9);
            res.AddRange(made);
        }
        return res;
    }
}
