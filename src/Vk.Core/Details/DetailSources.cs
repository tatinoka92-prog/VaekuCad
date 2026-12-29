using System.Runtime.CompilerServices;
using System.Text.Json;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Details;

using Vals = Dictionary<string, double>;

/// <summary>Nga merren përmasat e një detaji: elementi i projektit për çdo grup fushash.</summary>
public sealed record DetailKind(string Kind, string Prefix, string Name);

/// <summary>Një element i projektit që mund t'i japë përmasat një detaji: "T3" me "30×60 · 4Ø18".</summary>
public sealed record DetailItem(string Kind, string Mark, string Text, double Weight = 1);

/// <summary>
/// Përmasat dhe hekuri i elementeve të projektit për detajet: detaji mban vetëm markën, vlerat lexohen sa herë ndërtohet fleta – kur
/// ndryshon hekuri i traut, ndryshon edhe detaji. Lista e elementeve del shpejt; soletat projektohen vetëm kur kërkohen.
/// </summary>
public sealed class DetailSources
{
    /// <summary>Prefiksi i fushës → elementi. Fushat me "k" janë vetëm të detajit.</summary>
    public static IReadOnlyList<DetailKind> Kinds { get; } = new DetailKind[]
    {
        new("kolonë", "c", "Kolona"), new("tra", "b", "Trau"), new("mur", "w", "Muri"), new("bazament", "u", "Muri i bazamentit"), new("soletë", "s", "Soleta"), new("themel", "r", "Pllaka e themelit"), new("pilotë", "p", "Pilota"), new("shkallë", "h", "Shkalla"), new("gropë", "g", "Gropa")
    };
    public static DetailKind? KindOf(string kind) => Kinds.FirstOrDefault(k => k.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase));

    static readonly ConditionalWeakTable<VkProject, Tuple<long, DetailSources>> cache = new();
    /// <summary>Burimet e projektit; të njëjtat për sa kohë gjeometria dhe hekuri nuk ndryshojnë.</summary>
    public static DetailSources For(VkProject p, Urim r, SheetOptions? opt = null)
    {
        long key = Print(p, r, opt?.Plan); lock (cache) { if (cache.TryGetValue(p, out var t) && t.Item1 == key) return t.Item2; var s = new DetailSources(p, r, opt?.Plan); cache.AddOrUpdate(p, Tuple.Create(key, s)); return s; }
    }
    static long Print(VkProject p, Urim r, PlanNotes? n)
    {
        var h = new HashCode(); h.Add(JsonSerializer.Serialize(r, VkJson.Options)); h.Add(p.Results is null ? 0 : RuntimeHelpers.GetHashCode(p.Results)); h.Add(p.Info.Concrete);
        foreach (var e in p.Elements) { h.Add(e.Id); h.Add(e.Mark); h.Add(e.Material); h.Add(e.B); h.Add(e.H); h.Add(e.P1); h.Add(e.P2); h.Add(e.Rebar.Count); foreach (var b in e.Rebar) { h.Add(b.Dia); h.Add(b.Count); h.Add(b.Spacing); } }
        foreach (var g in n?.Digs ?? new()) h.Add(JsonSerializer.Serialize(g, VkJson.Options)); return h.ToHashCode();
    }

    readonly VkProject p; readonly Urim r; readonly PlanNotes? notes; readonly BarDesigns ds; readonly Dictionary<string, List<(DetailItem Item, Lazy<Vals> Values)>> made = new(StringComparer.OrdinalIgnoreCase);
    public DetailSources(VkProject p, Urim r, PlanNotes? notes = null) { this.p = p; this.r = r.For(p.Info); this.notes = notes; ds = new BarDesigns(p, r); }

    List<(DetailItem Item, Lazy<Vals> Values)> Of(string kind)
    {
        lock (made)
        {
            if (made.TryGetValue(kind, out var l)) return l;
            try { l = (kind.ToLowerInvariant() switch { "kolonë" => Columns(), "tra" => Beams(), "mur" => Walls(false), "bazament" => Walls(true), "soletë" => Slabs(false), "themel" => Slabs(true), "pilotë" => Piles(), "shkallë" => Stairs(), "gropë" => Digs(), _ => Enumerable.Empty<(DetailItem, Lazy<Vals>)>() }).ToList(); }
            catch (Exception) { l = new(); }   // një element i papërfunduar nuk e ndal fletën: detaji del me përmasat e veta
            return made[kind] = l;
        }
    }

    public IReadOnlyList<DetailItem> Items(string kind) => Of(kind).Select(x => x.Item).ToList();
    /// <summary>Vlerat e elementit (vetëm ato që njihen); null kur elementi nuk është më.</summary>
    public IReadOnlyDictionary<string, double>? Values(string kind, string mark)
    {
        var x = Of(kind).FirstOrDefault(q => q.Item.Mark.Equals(mark, StringComparison.OrdinalIgnoreCase)); if (x.Item is null) return null; lock (made) { try { return x.Values.Value; } catch (Exception) { return null; } }
    }
    /// <summary>
    /// Elementi nga merr përmasat detaji kur përdoruesi nuk ka zgjedhur: ai i fletës ku u vendos (<paramref name="near"/>), përndryshe më i shpeshti
    /// i projektit. Detajet e gërmimit marrin pilotat e gropës, të tjerat ato të themelit.
    /// </summary>
    public string? Default(string kind, DetailEntry e, IEnumerable<string>? near = null)
    {
        var l = Items(kind); if (l.Count == 0) return null;
        foreach (var m in near ?? Enumerable.Empty<string>()) if (l.FirstOrDefault(i => i.Mark.Equals(m, StringComparison.OrdinalIgnoreCase)) is { } hit) return hit.Mark;
        // ana e gropës që i ka më shumë nga vlerat e detajit: ankorat te ana me ankora, kafshimi te pilotat e kafshuara
        if (kind == "gropë") return l.MaxBy(i => (Values(kind, i.Mark) is { } v ? e.Inputs.Count(q => v.ContainsKey(q.Key)) : 0, i.Weight))!.Mark;
        if (kind == "pilotë" && e.Needs.Contains("gropë") && Default("gropë", e, near) is { } side && l.Any(i => i.Mark == side)) return side;
        if (kind == "pilotë") { bool dig = e.Cat == DetailCatalog.Digs; return (l.FirstOrDefault(i => InDig(i) == dig) ?? (dig ? null : l.FirstOrDefault(i => !InDig(i))))?.Mark; }
        return l.MaxBy(i => i.Weight)!.Mark;
    }
    bool InDig(DetailItem i) => notes?.Digs.Any(g => i.Mark.StartsWith(g.Name + " ", StringComparison.OrdinalIgnoreCase)) == true;

    // ---------------------------------------------------------------------------------------------------------------- elementet

    static double Mode(IEnumerable<double> l, double none = double.NaN) => l.Where(x => double.IsFinite(x) && x > 0).GroupBy(x => Math.Round(x, 1)).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).Select(g => g.Key).FirstOrDefault(none);
    static double Step(RebarSet b) => b.Spacing > 0 ? b.Spacing : b.Count > 1 ? new P2(b.Dist.XY.Len, b.Dist.Z).Len / (b.Count - 1) : double.NaN;
    static void Put(Vals v, string key, double x) { if (double.IsFinite(x) && x > 0) v[key] = x; }
    static Lazy<Vals> Get(Func<Vals> f) => new(f);
    static string Cm(double mm) => Num.F(mm / 10, "0.#");

    IEnumerable<(DetailItem, Lazy<Vals>)> Columns()
    {
        var st = Analysis.Columns.Stacks(p, r);
        foreach (var g in Analysis.Columns.Group(st).Where(g => g.Rep.Storeys.Count > 0))
        {
            var s = g.Rep; var t = s.Storeys.FirstOrDefault(x => x.Long.Count > 0) ?? s.Storeys[0];
            yield return (new("kolonë", g.Mark, t.Sec.Label, g.Members.Count), Get(() =>
            {
                var v = new Vals { ["cb"] = Math.Max(t.B, t.H), ["ch"] = Math.Min(t.B, t.H) }; var bars = Analysis.Columns.BarsAt(s, t, Analysis.Columns.CutZ(t, r)); if (bars.Count == 0) bars = Analysis.Columns.BarsAt(s, t, t.Z0 + t.Height / 2);
                Put(v, "cd", Mode(bars.Select(b => b.Dia)));
                // shufrat e faqes së gjerë: ato që shihen në pamje
                bool x = t.B >= t.H; if (bars.Count > 3) { double top = bars.Max(b => x ? b.At.Y : b.At.X); Put(v, "cn", bars.Count(b => (x ? b.At.Y : b.At.X) > top - 15)); }
                var z = Analysis.Columns.StirrupZones(t).Where(q => q.S > 0).ToList(); if (z.Count > 0) { Put(v, "cs", z.MinBy(q => q.S).Dia); Put(v, "ck", z.Min(q => q.S)); }
                return v;
            }));
        }
    }

    IEnumerable<(DetailItem, Lazy<Vals>)> Beams()
    {
        var lines = Analysis.Beams.Lines(p); Analysis.Beams.Group(lines);
        foreach (var g in lines.Where(l => l.Spans.Count > 0).GroupBy(l => l.Mark))
        {
            var ln = g.First(); var sp = ln.Spans.MaxBy(x => x.L)!;
            yield return (new("tra", ln.Mark, $"{Cm(sp.B)}×{Cm(sp.H)}", g.Count() * ln.Spans.Count), Get(() =>
            {
                var v = new Vals { ["bh"] = sp.H }; if (!ln.Rebar.Any()) return v; double mid = (sp.Face0 + sp.Face1) / 2, sup = sp.Right is { } q ? (q.Lo + q.Hi) / 2 : sp.Left is { } w ? (w.Lo + w.Hi) / 2 : mid;
                var bot = BeamSheet.BarsAt(ln, mid).Where(b => b.Z < -sp.H / 2).ToList(); var top = BeamSheet.BarsAt(ln, sup).Where(b => b.Z > -sp.H / 2).ToList();
                Put(v, "bb", bot.Count); Put(v, "bt", top.Count); Put(v, "bd", Mode(bot.Concat(top).Select(b => b.Dia)));
                var hoops = ln.Rebar.Where(b => b.Part == BeamPart.Stirrup).ToList(); Put(v, "bs", Mode(hoops.Select(b => b.Dia))); var steps = hoops.Select(BeamHand.Nominal).Where(s => double.IsFinite(s) && s >= 40).ToList();
                if (steps.Count > 0) { v["bk"] = steps.Min(); v["bm"] = steps.Max(); }
                return v;
            }));
        }
    }

    IEnumerable<(DetailItem, Lazy<Vals>)> Walls(bool basement)
    {
        var res = Analysis.Walls.Build(p, r, pools: false);
        foreach (var s in res.Stacks.Where(s => s.Kind == WallKind.Basement == basement && s.Storeys.Count > 0).OrderBy(s => s.Mark, NaturalComparer.Instance))
        {
            var t = s.Base; char k = basement ? 'u' : 'w';
            yield return (new(basement ? "bazament" : "mur", s.Mark, $"t {Cm(t.T)}", s.Storeys.Sum(x => x.Length)), Get(() =>
            {
                var v = new Vals { [$"{k}t"] = t.T }; var bars = s.Storeys.FirstOrDefault(x => x.Bars.Count > 0)?.Bars; if (bars is null) return v;
                if (bars.All(b => b.Origin == "auto"))
                {
                    // hapat dhe koloncinat siç shkruhen te fleta e murit
                    var pl = WallDetailer.Plan(p, res, s, r); var L = pl.Levels[0]; var z0 = L.Zones.OrderByDescending(x => x.Bars.Count).FirstOrDefault(); v[$"{k}d"] = pl.BodyDia(L.St, 1); v[$"{k}s"] = pl.VStep(L.St); v[$"{k}h"] = pl.HorDia(L.St); v[$"{k}k"] = pl.HStep(L.St);
                    if (!basement && z0 is not null) { v["wb"] = pl.EndDia(L.St); v["wz"] = pl.DstOf(L); v["wy"] = pl.SCrit; v["we"] = Num.Round(z0.Lc, 50); v["wn"] = z0.Bars.Count; }
                    return v;
                }
                List<RebarSet> Part(params string[] q) => bars.Where(b => q.Contains(b.Part)).ToList();
                var ver = Part(WallPart.Vert); var hor = Part(WallPart.Hor, WallPart.HorHoop); Put(v, $"{k}d", Mode(ver.Select(b => b.Dia))); Put(v, $"{k}s", Mode(ver.Select(Step).Where(x => x >= 75))); Put(v, $"{k}h", Mode(hor.Select(b => b.Dia))); Put(v, $"{k}k", Mode(hor.Select(Step).Where(x => x >= 75)));
                var end = Part(WallPart.EndVert); if (basement || end.Count == 0) return v;
                Put(v, "wb", Mode(end.Select(b => b.Dia))); var hoop = Part(WallPart.Hoop); Put(v, "wz", Mode(hoop.Select(b => b.Dia))); Put(v, "wy", hoop.Select(Step).Where(x => double.IsFinite(x) && x >= 40).DefaultIfEmpty(double.NaN).Min());
                // koloncina e parë: shufrat te fillimi i murit deri te boshllëku i parë më i madh se 30 cm
                double z = t.Z0 + t.Height * 0.6; var us = end.SelectMany(b => WallSheet.BarsAtZ(b, z)).Select(q => (q.XY - s.O).Dot(s.U)).OrderBy(x => x).ToList();
                if (us.Count > 3) { int i = 1; while (i < us.Count && us[i] - us[i - 1] < 300) i++; double len = us[i - 1] - us[0] + 2 * (p.Info.CoverWall + 8 + end[0].Dia / 2); if (len is > 200 and < 2100) { v["we"] = Num.Round(len, 50); Put(v, "wn", us.Take(i).GroupBy(x => Math.Round(x / 20)).Count()); } }
                return v;
            }));
        }
    }

    IEnumerable<(DetailItem, Lazy<Vals>)> Slabs(bool raft)
    {
        foreach (var fl in ds.Floors.Where(f => f.Slabs.Any(s => raft ? s.Kind == SlabKind.Raft : SlabDesign.Designable(s.Kind) && s.Kind != SlabKind.Raft)))
        {
            var mine = fl.Slabs.Where(s => raft == (s.Kind == SlabKind.Raft)).ToList(); double area = mine.Sum(s => Geo.Area(s.Outer)), h = Mode(mine.Select(s => s.H)); if (!(h > 0)) continue; char k = raft ? 'r' : 's';
            yield return (new(raft ? "themel" : "soletë", raft ? "PLLAKA" : fl.Label, $"h {Cm(h)}", Math.Abs(area) * fl.Copies), Get(() =>
            {
                var v = new Vals { [$"{k}h"] = h }; var fd = ds.Slabs(x => ReferenceEquals(x, fl)).FirstOrDefault(); if (fd is null) return v; var pn = fd.Panels.Where(q => Math.Abs(q.H - h) < 1).ToList(); if (pn.Count == 0) pn = fd.Panels;
                var m = pn.SelectMany(q => q.Bot).Where(q => q.D > 0 && q.S > 0).GroupBy(q => q).MaxBy(g => g.Count())?.Key; if (m is { } b) { v[$"{k}d"] = b.D; v[$"{k}s"] = b.S; }
                return v;
            }));
        }
    }

    IEnumerable<(DetailItem, Lazy<Vals>)> Piles()
    {
        foreach (var q in ds.Piles.Piles.Where(q => q.D > 0)) yield return (new("pilotë", q.Mark, $"Ø{Cm(q.D)}", q.Same), Get(() => { var v = new Vals { ["pd"] = q.D }; Put(v, "pn", q.NHead); Put(v, "pb", q.Dia); Put(v, "ps", q.DSp); Put(v, "pk", q.SCr); return v; }));
        foreach (var g in notes?.Digs ?? new())
        {
            var dd = DigDesign.Of(p, g, r); if (g.Error.Length > 0) continue;
            foreach (var x in DigSheet.Groups(dd).Where(x => x.Main.Side.Piles && x.Main.Bars > 0 || x.Main.Side.Kind is DigKind.Diaphragm or DigKind.Micropiles)) { var q = x.Main; yield return (new("pilotë", $"{g.Name} {x.Letter}", q.Label, x.Parts.Sum(y => y.Length)), Get(() => { var v = new Vals { ["pd"] = q.D }; Put(v, "pn", q.Bars); Put(v, "pb", q.Dia); Put(v, "ps", q.DiaSp); Put(v, "pk", q.StepSp); return v; })); }
        }
    }

    IEnumerable<(DetailItem, Lazy<Vals>)> Digs()
    {
        foreach (var g in (notes?.Digs ?? new()).Where(g => g.Error.Length == 0)) foreach (var x in DigSheet.Groups(DigDesign.Of(p, g, r))) yield return (new("gropë", $"{g.Name} {x.Letter}", $"{x.Main.Kind} {x.Main.Label}", x.Parts.Sum(y => y.Length)), Get(() => Side(g, x.Main)));
    }
    /// <summary>Çfarë di projektimi i anës së gropës për detajet: vetëm vlerat që i ka mbrojtja e saj.</summary>
    Vals Side(Dig g, DigPart q)
    {
        var v = new Vals(); var s = q.Side; bool body = s.Piles || s.Kind is DigKind.Diaphragm or DigKind.Micropiles or DigKind.Jet, steel = s.Kind is DigKind.Berlin or DigKind.SheetPile;
        if (body)
        {
            double b = q.D + 300 + (s.Kind == DigKind.TwoRows ? Num.Up(1.2 * q.D, 50) : 0), h = DigDesign.CapH(q); v["gl"] = s.Kind == DigKind.Diaphragm ? 1 : s.Kind == DigKind.Micropiles ? 2 : 0; v["gb"] = b; v["gh"] = h;
            // armimi i traut kurorë: minimumi i EC2 9.2.1.1 dhe hapi deri 20 cm
            int n = Math.Max(3, (int)Math.Ceiling((b - 120) / 200) + 1); double need = Eurocode.AsMinFlexure(b, h - 60, r.Fck, r.Fyk), d = new[] { 14.0, 16, 18, 20, 25 }.FirstOrDefault(x => n * Urim.Area(x) >= need, 25); v["gn"] = n; v["gd"] = Math.Max(16, d);
        }
        if (s.Kind == DigKind.Secant) v["go"] = q.D - q.Step; if (s.Kind is DigKind.Spaced or DigKind.TwoRows) v["gx"] = q.Step;
        if (steel) { v["gp"] = s.Kind == DigKind.SheetPile ? 1 : 0; if (SteelProfile.Parse(q.Profile) is { } pr) Put(v, "gi", pr.H); else if (s.Kind == DigKind.SheetPile) v["gi"] = 400; Put(v, "gj", q.Lag); }
        if (q.Ties.Count > 0 && s.Embedded && s.Hold == DigHold.Anchors) { v["ga"] = q.Ties[0].Tilt; Put(v, "gf", q.Ties.Max(t => t.Strands)); }
        if (q.Ties.Count > 0 && s.Embedded && s.Hold == DigHold.Struts) { v["gv"] = body && q.Ties[0].Z * 1000 <= DigDesign.CapH(q) ? 0 : 1; if (System.Text.RegularExpressions.Regex.Match(q.Ties[0].Section, @"\d+(\.\d+)?") is { Success: true } m) Put(v, "gt", double.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture)); }
        if (s.Open) { v["gz"] = q.H * 1000; v["gq"] = q.Ratio > 0 ? Math.Atan(1 / q.Ratio) * 180 / Math.PI : 90; v["gy"] = s.Kind == DigKind.Berms ? q.Face.Zip(q.Face.Skip(1)).Count(x => Math.Abs(x.First.Y - x.Second.Y) < 0.01 && Math.Abs(x.First.X - x.Second.X) > 0.3) : 0; v["gc"] = 1000; Put(v, "gw", g.Space); }
        if (s.Kind == DigKind.Nails && q.Ties.Count > 0) { v["gm"] = q.D; v["ga"] = q.Ties[0].Tilt; v["gu"] = q.Nail * 1000; v["gg"] = q.Step; }
        return v;
    }

    IEnumerable<(DetailItem, Lazy<Vals>)> Stairs()
    {
        foreach (var g in ds.Stairs.Where(s => s.Flights.Count > 0).GroupBy(s => s.Mark))
        {
            var f = g.First().Flights[0];
            yield return (new("shkallë", g.Key, $"{f.F.N} × {Cm(f.F.R)}/{Cm(f.F.G)}, t {Cm(f.F.T)}", g.Sum(s => s.Same)), Get(() => { var v = new Vals(); Put(v, "ht", f.F.T); Put(v, "hr", f.F.R); Put(v, "hg", f.F.G); Put(v, "hd", f.DiaB); Put(v, "hs", f.SB); return v; }));
        }
        foreach (var g in ds.Curves.GroupBy(s => s.Mark).Where(g => ds.Stairs.All(s => s.Mark != g.Key)))
        {
            var c = g.First(); yield return (new("shkallë", g.Key, $"{c.F.N} × {Cm(c.F.R)}/{Cm(c.F.G)}, t {Cm(c.F.T)}", g.Sum(s => s.Same)), Get(() => { var v = new Vals(); Put(v, "ht", c.F.T); Put(v, "hr", c.F.R); Put(v, "hg", c.F.G); Put(v, "hd", c.DiaB); Put(v, "hs", c.SB); return v; }));
        }
    }
}
