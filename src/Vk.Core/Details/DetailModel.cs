using System.Text.Json.Serialization;
using Vk.Core.Drawing;
using Vk.Core.Library;
using Vk.Core.Rules;

namespace Vk.Core.Details;

using Dwg = Vk.Core.Drawing.Drawing;

/// <summary>Vlerat e një detaji: ato të programit, mbi to ato të projektit, mbi to ato që shkruan përdoruesi.</summary>
public sealed class DetailValues
{
    readonly Dictionary<string, double> v = new(StringComparer.Ordinal);
    public Urim R { get; }
    public DetailValues(DetailEntry e, Urim? r = null, params IReadOnlyDictionary<string, double>?[] over)
    {
        R = r ?? Urim.Default;
        foreach (var i in e.Inputs)
        {
            double x = i.Value; foreach (var o in over) if (o is not null && o.TryGetValue(i.Key, out var g) && double.IsFinite(g)) x = g;
            if (i.Options is { Count: > 0 } l) x = l.OrderBy(q => Math.Abs(q.Value - x)).First().Value;
            v[i.Key] = Math.Clamp(x, i.Min, i.Max);
        }
    }
    public double this[string key] => v[key];
    public int Int(string key) => (int)Math.Round(v[key]);
    /// <summary>Gjatësia e mbivendosjes sipas rregullave të projektit (50Ø).</summary>
    public double Lap(double dia) => R.Lap(dia);
    /// <summary>Ankorimi i drejtë lbd dhe ai me kthesë, i rrumbullakosur në 5 cm.</summary>
    public double Anchor(double dia, bool bent = false) => Num.Up(Eurocode.Anchorage(dia, R.Fck, R.Fyk, bent), 50);
    /// <summary>Krahu i grepit 90°: 12Ø, i rrumbullakosur në 5 cm.</summary>
    public double Leg(double dia) => Math.Max(150, Num.Up(12 * dia, 50));
}

/// <summary>Një detaj konstruktiv i bibliotekës: vizatohet nga përmasat e veta në çdo shkallë.</summary>
public sealed class DetailEntry
{
    public required string Id { get; init; }
    public required string Cat { get; init; }
    public required string Name { get; init; }
    /// <summary>Fjalë për kërkimin përveç emrit.</summary>
    public string Words { get; init; } = "";
    /// <summary>Ku përdoret dhe çfarë duhet parë, me nenin kur ka.</summary>
    public string About { get; init; } = "";
    public int Scale { get; init; } = 20;
    /// <summary>Vizatim i ruajtur nga përdoruesi: pa përmasa dhe pa shkallë tjetër.</summary>
    public bool Own { get; init; }
    /// <summary>Shkallët që mund të zgjidhen: ato afër shkallës së detajit, ku shkrimet nuk përplasen.</summary>
    public IReadOnlyList<int> Scales => Own ? new[] { Scale } : new[] { 5, 10, 15, 20, 25, 50, 75, 100 }.Where(s => s >= Scale / 2.01 && s <= Scale * 2.6).ToList();
    public required IReadOnlyList<LibInput> Inputs { get; init; }
    public required Action<DetailPen, DetailValues> Draw { get; init; }
    /// <summary>Elementet e projektit nga merren përmasat ("kolonë", "tra" …): nga prefiksi i fushave (<see cref="DetailSources"/>).</summary>
    public IReadOnlyList<string> Needs => needs ??= DetailSources.Kinds.Where(k => Inputs.Any(i => i.Key.StartsWith(k.Prefix, StringComparison.Ordinal))).Select(k => k.Kind).ToList();
    IReadOnlyList<string>? needs;

    /// <summary>Vizatimi pa titull, me cepin poshtë-majtas te zeroja.</summary>
    public Dwg Build(DetailValues v, int? scale = null, bool dims = true, bool labels = true) { var p = new DetailPen(scale ?? Scale) { Dims = dims, Labels = labels }; Draw(p, v); return p.Done(); }
}

/// <summary>
/// Biblioteka e detajeve konstruktive (Urimi: "nje biblotek shum te detajuar me detaje konstruktive qe me drag and drop mund ti fus ne flet"):
/// çdo detaj ka përmasat e veta, merr hekurin nga projekti dhe del në çdo shkallë pa shkrime të mbivendosura.
/// </summary>
public static partial class DetailCatalog
{
    public const string Beams = "Trarë", Columns = "Kolona", Walls = "Mure", Slabs = "Soleta", Found = "Themele", Piles = "Pilota", Digs = "Gërmim", Stairs = "Shkallë", Water = "Hidroizolim dhe fuga", Pool = "Pishinë dhe rampë", General = "Të përgjithshme";
    static readonly Lazy<IReadOnlyList<DetailEntry>> all = new(() => BeamDetails().Concat(ColumnDetails()).Concat(WallDetails()).Concat(SlabDetails()).Concat(FoundDetails()).Concat(PileDetails()).Concat(DigDetails()).Concat(StairDetails()).Concat(WaterDetails()).Concat(PoolDetails()).Concat(GeneralDetails()).ToList());
    public static IReadOnlyList<DetailEntry> All => all.Value;
    public static IReadOnlyList<string> Cats { get; } = new[] { Beams, Columns, Walls, Slabs, Found, Piles, Digs, Stairs, Water, Pool, General };
    public static DetailEntry? Find(string id) => All.FirstOrDefault(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Kërkimi: çdo fjalë duhet të jetë te emri, kodi, kategoria ose fjalët e detajit (pa dallim ë/e, ç/c).</summary>
    public static IEnumerable<DetailEntry> Search(string text, string cat = "")
    {
        var w = Plain(text).Split(' ', StringSplitOptions.RemoveEmptyEntries); return All.Where(e => (cat.Length == 0 || e.Cat == cat) && Plain($"{e.Id} {e.Name} {e.Cat} {e.Words}") is var s && w.All(s.Contains));
    }
    public static string Plain(string s) => s.ToLowerInvariant().Replace('ë', 'e').Replace('ç', 'c').Replace('–', ' ').Replace('-', ' ');

    // fushat që përsëriten: prefiksi tregon elementin e projektit nga merren (c = kolona, b = trau, w = muri, u = muri i bazamentit, s = soleta, r = pllaka e themelit, p = pilota, h = shkalla)
    static LibInput Mm(string key, string label, double v, double min, double max, double step = 50) => new(key, label, "mm", v, min, max, step);
    static LibInput N(string key, string label, int v, int min, int max) => new(key, label, "copë", v, min, max, 1);
    static LibInput Dia(string key, string label, int v, params int[] list) { if (list.Length == 0) list = new[] { 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32 }; return new(key, label, "", v, list.Min(), list.Max(), 1) { Options = list.Select(d => ($"Ø{d}", (double)d)).ToList() }; }
    static LibInput Pick(string key, string label, double v, params (string, double)[] list) => new(key, label, "", v, list.Min(x => x.Item2), list.Max(x => x.Item2), 1) { Options = list };
    static LibInput St(string key, string label, int v = 8) => Dia(key, label, v, 6, 8, 10, 12);

    static LibInput[] Column => new[] { Mm("cb", "Kolona: gjerësia në pamje", 500, 200, 2000), N("cn", "Shufra në faqe", 4, 2, 10), Dia("cd", "Ø kolonës", 20), St("cs", "Ø stafës së kolonës"), Mm("ck", "Hapi kritik i stafës", 100, 50, 250, 25) };
    static LibInput[] Beam => new[] { Mm("bh", "Trau: lartësia h", 600, 200, 2000), N("bt", "Shufra sipër", 4, 2, 12), N("bb", "Shufra poshtë", 3, 2, 12), Dia("bd", "Ø traut", 18), St("bs", "Ø stafës së traut"), Mm("bk", "Hapi kritik i stafës", 100, 50, 300, 25), Mm("bm", "Hapi në mes", 200, 50, 400, 25) };
    static LibInput[] Wall => new[] { Mm("wt", "Muri: trashësia", 250, 150, 1000), Dia("wd", "Ø vertikale", 12), Mm("ws", "Hapi vertikal", 200, 75, 400, 25), Dia("wh", "Ø horizontale", 12), Mm("wk", "Hapi horizontal", 200, 75, 400, 25) };
    static LibInput[] Base => new[] { Mm("ut", "Muri: trashësia", 300, 200, 1000), Dia("ud", "Ø vertikale", 14), Mm("us", "Hapi vertikal", 200, 75, 400, 25), Dia("uh", "Ø horizontale", 12), Mm("uk", "Hapi horizontal", 200, 75, 400, 25) };
    static LibInput[] Slab => new[] { Mm("sh", "Soleta: trashësia", 200, 100, 800, 10), Dia("sd", "Ø rrjetës", 10), Mm("ss", "Hapi i rrjetës", 200, 75, 300, 25) };
    static LibInput[] Raft => new[] { Mm("rh", "Pllaka: trashësia", 800, 300, 3000), Dia("rd", "Ø rrjetës", 20), Mm("rs", "Hapi i rrjetës", 200, 75, 300, 25) };
    static LibInput[] Pile => new[] { Mm("pd", "Pilota: diametri", 600, 300, 2000, 100), N("pn", "Shufra", 10, 6, 40), Dia("pb", "Ø shufrave", 20), Dia("ps", "Ø spirales", 10, 8, 10, 12, 14), Mm("pk", "Hapi i spirales", 150, 50, 300, 25) };
    static LibInput[] Stair => new[] { Mm("ht", "Shkalla: trashësia e krahut", 180, 120, 400, 10), Mm("hr", "Lartësia e shkallarit", 170, 120, 200, 5), Mm("hg", "Thellësia e shkallarit", 290, 220, 400, 10), Dia("hd", "Ø shkallës", 12), Mm("hs", "Hapi", 125, 75, 250, 25) };
    static LibInput[] Of(params object[] parts) => parts.SelectMany(x => x is LibInput i ? new[] { i } : (LibInput[])x).ToArray();
    static LibInput[] Some(LibInput[] all, params string[] keys) => keys.Select(k => all.First(i => i.Key == k)).ToArray();
    static string F(double mm) => Num.F(mm / 10, "0.#");
}
