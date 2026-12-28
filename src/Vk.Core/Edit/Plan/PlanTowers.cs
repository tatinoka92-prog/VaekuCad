using System.Text.Json;
using System.Text.Json.Serialization;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Të dhënat e një ndryshimi mbi kullat (<see cref="PlanTowers"/>).</summary>
public sealed class TowerSpec
{
    /// <summary>Emri i kullës së re (kopja), ose ai i ri (riemërtimi).</summary>
    public string Name { get; set; } = "";
    /// <summary>Kulla që kopjohet, riemërtohet ose fshihet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string From { get => _from; set => _from = value ?? ""; }
    string _from = "";
    /// <summary>Çelësi i kopjes ("t1"): id-ja e çdo elementi dhe kati të saj mbaron me "@t1".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string Key { get => _key; set => _key = value ?? ""; }
    string _key = "";
    /// <summary>Kulla tip: ndjek çdo ndryshim të kullës që kopjon. False = variant, ndryshohet më vete.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Link { get; set; }
    /// <summary>Edhe kolonat dhe muret e nëntokës që vazhdojnë poshtë kullës, dhe hapjet e soletave të përbashkëta nën të.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Below { get; set; }
    /// <summary>Kulla merr kopje të akseve ("1.B", "A.B") në vend që të mbështetet te akset e projektit.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Axes { get; set; }
    /// <summary>Ndarja në kulla: emri dhe zona e secilës; te riemërtimi zona e re.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Tower>? Zones { get; set; }
}

/// <summary>
/// Moduli "Kullat": disa objekte në një projekt mbi nëntokë të përbashkët. Secila ka emrin, zonën në plan dhe katet e veta; kulla e re
/// kopjohet nga një tjetër, si tip (e ndjek) ose si variant (ndryshohet më vete).
/// </summary>
public static class PlanTowers
{
    const string Sep = " · ";
    /// <summary>Kati i kullës: "KULLA A · KATI 1".</summary>
    public static string Join(string tower, string level) => tower + Sep + level;
    /// <summary>Emri i katit pa emrin e kullës.</summary>
    public static string Short(Level l) => l.Tower.Length > 0 && l.Name.StartsWith(l.Tower + Sep, StringComparison.Ordinal) ? l.Name[(l.Tower.Length + Sep.Length)..] : l.Name;
    internal static string Swap(string name, string from, string to) =>
        Join(to, from.Length > 0 && name.StartsWith(from + Sep, StringComparison.Ordinal) ? name[(from.Length + Sep.Length)..] : name);

    /// <summary>Kuota e sipërme e pjesës së përbashkët: kati i fundit pa kullë poshtë kateve të kullave.</summary>
    public static double Base(VkProject p)
    {
        double lo = p.Levels.Where(l => l.Tower.Length > 0).Select(l => l.Elev).DefaultIfEmpty(double.MaxValue).Min();
        return p.Levels.Where(l => l.Tower.Length == 0 && l.Elev < lo).Select(l => l.Elev).DefaultIfEmpty(0).Max();
    }

    /// <summary>
    /// Kulla e një elementi mbi pjesën e përbashkët, "" për pjesën e përbashkët dhe te projekti pa kulla: trarët dhe muret e dy kullave në
    /// të njëjtin aks nuk bëhen kurrë një rresht, edhe kur mes tyre ka vetëm një fugë.
    /// </summary>
    internal static Func<Element, string> Splitter(VkProject p)
    {
        if (p.Towers is not { Count: > 0 }) return _ => "";
        double z = Base(p) + 60; return e => TopOf(e) <= z ? "" : p.TowerOf(e)?.Name ?? "";
    }

    static double TopOf(Element e) => e.Cat == Cat.Wall && e.H > 0 ? PlanLevel.Top(e) : e.Outline.Select(q => q.Z).Append(e.P1.Z).Append(e.P2.Z).Max();
    static double LowOf(Element e) => e.Outline.Select(q => q.Z).Append(e.P1.Z).Append(e.P2.Z).Min();
    /// <summary>I takon pjesës mbi katet e përbashkëta (jo soleta e përdhesës, as ajo që mbaron te ajo).</summary>
    static bool Upper(Element e, double z0) => TopOf(e) > z0 + 600 || e.Cat == Cat.Stair && LowOf(e) >= z0 - 60 && TopOf(e) > z0 + 60;

    // ================================================================================================ propozimi

    /// <summary>
    /// Objektet mbi katin <paramref name="ground"/>: pjesët e strukturës që nuk prekin njëra-tjetrën (fuga ≥ 2 cm). Zona e secilës është
    /// mbështjellësja e saj me 30 cm rreth e qark.
    /// </summary>
    public static List<Tower> Propose(VkProject p, Level? ground = null)
    {
        double z0 = (ground ?? p.Levels.OrderBy(l => Math.Abs(l.Elev)).FirstOrDefault())?.Elev ?? 0;
        var els = p.Elements.Where(e => e.Role.Length == 0 && Upper(e, z0) && (e.Cat is Cat.Column or Cat.Wall or Cat.Beam || e.Cat == Cat.Slab && e.Outline.Count >= 3)).Select(e => PlanEl.Outline(e)).Where(o => o.Count >= 3).ToList();
        var box = els.Select(o => { var b = Geo.BoundsOf(o); return new Box(b.MinX - 10, b.MinY - 10, b.MaxX + 10, b.MaxY + 10); }).ToList();
        var root = Enumerable.Range(0, els.Count).ToArray();
        int Find(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
        for (int i = 0; i < els.Count; i++)
            for (int j = i + 1; j < els.Count; j++)
                if (Find(i) != Find(j) && box[i].Overlaps(box[j], 0) && Touch(els[i], els[j])) root[Find(j)] = Find(i);
        var hulls = Enumerable.Range(0, els.Count).GroupBy(Find).Select(g => Hull(g.SelectMany(i => els[i]).ToList()))
            .Where(h => h.Count >= 3 && Math.Abs(Geo.Area(h)) > 9e6).OrderBy(h => Math.Round(Geo.BoundsOf(h).MinX / 1000)).ThenBy(h => Geo.BoundsOf(h).MinY).ToList();
        return hulls.Select((h, i) => new Tower { Name = NameOf(i), Zone = Grow(h, 300) }).ToList();
    }

    /// <summary>KULLA A, KULLA B … KULLA Z, KULLA 27.</summary>
    public static string NameOf(int i) => i < 26 ? $"KULLA {(char)('A' + i)}" : $"KULLA {i + 1}";
    /// <summary>Emri i parë i lirë i një kulle të re.</summary>
    public static string FreeName(VkProject p) { for (int i = 0; ; i++) if (p.Towers?.Any(t => t.Name.Equals(NameOf(i), StringComparison.OrdinalIgnoreCase)) != true) return NameOf(i); }

    static bool Touch(IReadOnlyList<P2> a, IReadOnlyList<P2> b) =>
        a.Any(q => Geo.Inside(b, q) || Geo.DistToPoly(b, q) < 20) || b.Any(q => Geo.Inside(a, q) || Geo.DistToPoly(a, q) < 20) || Crosses(a, b);

    static bool Crosses(IReadOnlyList<P2> a, IReadOnlyList<P2> b)
    {
        for (int i = 0; i < a.Count; i++)
            for (int j = 0; j < b.Count; j++)
            {
                P2 p = a[i], r = a[(i + 1) % a.Count] - p, q = b[j], s = b[(j + 1) % b.Count] - q; double d = r.Cross(s); if (Math.Abs(d) < 1e-9) continue;
                double t = (q - p).Cross(s) / d, u = (q - p).Cross(r) / d; if (t > 0 && t < 1 && u > 0 && u < 1) return true;
            }
        return false;
    }

    /// <summary>Mbështjellësja konvekse, kundër orës.</summary>
    internal static List<P2> Hull(List<P2> pts)
    {
        var s = pts.OrderBy(q => q.X).ThenBy(q => q.Y).ToList(); if (s.Count < 3) return s;
        var h = new List<P2>();
        void Half(IEnumerable<P2> l) { int k = h.Count; foreach (var q in l) { while (h.Count >= k + 2 && (h[^1] - h[^2]).Cross(q - h[^1]) <= 0) h.RemoveAt(h.Count - 1); h.Add(q); } h.RemoveAt(h.Count - 1); }
        Half(s); Half(Enumerable.Reverse(s)); return h;
    }

    /// <summary>Konturi konveks i zgjeruar me d në çdo anë.</summary>
    static List<P2> Grow(List<P2> h, double d) => Hull(h.SelectMany(q => Enumerable.Range(0, 8).Select(i => q + new P2(d, 0).Rot(Math.PI / 4 * i + Math.PI / 8) * 1.0824)).ToList()) is { Count: > 24 } g ? Simplify(g) : Hull(h.SelectMany(q => new[] { q + new P2(d, d), q + new P2(-d, d), q + new P2(-d, -d), q + new P2(d, -d) }).ToList());
    static List<P2> Simplify(List<P2> g) { var b = Geo.BoundsOf(g); return g.Count > 40 ? new() { new(b.MinX, b.MinY), new(b.MaxX, b.MinY), new(b.MaxX, b.MaxY), new(b.MinX, b.MaxY) } : g; }

    /// <summary>Sa mbulohen dy zona (mm²).</summary>
    static double Common(IReadOnlyList<P2> a, IReadOnlyList<P2> b)
    {
        // kampionim: zonat janë të mëdha, mjafton një rrjetë 40 × 40 mbi pjesën e përbashkët
        var x = Geo.BoundsOf(a); var y = Geo.BoundsOf(b); double x0 = Math.Max(x.MinX, y.MinX), x1 = Math.Min(x.MaxX, y.MaxX), y0 = Math.Max(x.MinY, y.MinY), y1 = Math.Min(x.MaxY, y.MaxY);
        if (x1 <= x0 || y1 <= y0) return 0;
        int n = 0; for (int i = 0; i < 40; i++) for (int j = 0; j < 40; j++) { var q = new P2(x0 + (i + 0.5) * (x1 - x0) / 40, y0 + (j + 0.5) * (y1 - y0) / 40); if (Geo.Inside(a, q) && Geo.Inside(b, q)) n++; }
        return n / 1600.0 * (x1 - x0) * (y1 - y0);
    }

    // ================================================================================================ veprimet

    /// <summary>
    /// Ndan objektin në kulla mbi katin <paramref name="ground"/>: katet sipër tij i merr çdo kullë me emrin e vet, ata poshtë mbeten të
    /// përbashkët. Kati që e kanë dy kulla bëhet dy kate, që secila t'i ndryshojë lartësinë dhe emrin më vete.
    /// </summary>
    public static PlanOp Split(VkProject p, List<Tower> zones, Level? ground = null)
    {
        double z0 = (ground ?? p.Levels.Where(l => l.Tower.Length == 0).OrderBy(l => Math.Abs(l.Elev)).FirstOrDefault())?.Elev ?? 0;
        var shared = p.LevelsOf(""); var up = shared.Where(l => l.Elev > z0 + 60).ToList();
        var has = zones.ToDictionary(t => t, _ => new HashSet<Level>());
        foreach (var e in p.Elements.Where(e => e.Role.Length == 0 && Upper(e, z0)))
        {
            var c = e.Outline.Count >= 3 ? Geo.Centroid(e.Outline.Select(q => q.XY).ToList()) : (e.P1.XY + e.P2.XY) / 2;
            if (zones.FirstOrDefault(t => Geo.Inside(t.Zone, c)) is not { } t) continue;
            if (e.Cat != Cat.Stair) foreach (var z in new[] { TopOf(e), LowOf(e) }) if (PlanSheet.LevelOf(z, shared) is { } l) has[t].Add(l);
        }
        var ed = new List<LevelEdit>();
        foreach (var l in up)
        {
            // kati pa elemente (bosh) shkon te kullat që ngrihen mbi të
            var own = zones.Where(t => has[t].Contains(l)).ToList(); if (own.Count == 0) own = zones.Where(t => has[t].Any(x => x.Elev > l.Elev)).ToList();
            for (int i = 0; i < own.Count; i++)
                ed.Add(i == 0 ? new LevelEdit { Key = l.Id, Name = Join(own[i].Name, l.Name), Tower = own[i].Name }
                              : new LevelEdit { Key = $"{l.Id}@@{own[i].Name}", New = true, Like = l.Id, Name = Join(own[i].Name, l.Name), Tower = own[i].Name });
        }
        return new PlanOp { Kind = PlanKinds.Towers, Levels = ed, Tower = new TowerSpec { Zones = zones }, Text = "Kullat: " + string.Join(", ", zones.Select(t => t.Name)) };
    }

    /// <summary>Kullë e re nga një tjetër, e zhvendosur dhe e rrotulluar rreth qendrës së zonës.</summary>
    public static PlanOp Copy(PlanSession s, string from, string name, P2 move, double angle = 0, bool link = false, bool below = true, bool? axes = null)
    {
        var p = s.Live; var src = p.Towers?.FirstOrDefault(t => t.Name == from); var c = src is null ? default : Geo.BoundsOf(src.Zone).Center;
        // kopja e një kulle tip merret nga origjinali i saj, me të dy zhvendosjet
        if (src is { Like.Length: > 0 } && s.File.Ops.FirstOrDefault(o => o.Tower is { Link: true } t && t.Key == src.Key) is { Base: { } c0 } o0)
        {
            double a0 = o0.Angle * Math.PI / 180, a1 = angle * Math.PI / 180; var at = c + (c0 + o0.V - c).Rot(a1) + move;
            from = src.Like; src = p.Towers!.First(t => t.Name == from); move = at - c0; angle = Math.Round(Math.IEEERemainder(o0.Angle + angle, 360), 4); c = c0;
        }
        int k = 1; while (s.File.Ops.Any(o => o.Tower?.Key == $"t{k}")) k++;
        return new PlanOp
        {
            Kind = PlanKinds.TowerCopy, Dx = Math.Round(move.X, 1), Dy = Math.Round(move.Y, 1), Angle = angle, Base = c,
            Tower = new TowerSpec { Name = name.Trim(), From = from, Key = $"t{k}", Link = link, Below = below, Axes = axes ?? !OnGrid(p, src, c, move, angle) },
            Text = $"+{name.Trim()} si {from}{(link ? " (tip)" : " (variant)")}",
        };
    }

    /// <summary>Këmbët e kolonave të kullës në bazën e saj, dhe pikat ku mund të bien: kolonat e nëntokës dhe kryqëzimet e akseve.</summary>
    static (List<P2> Feet, List<P2> Low, List<P2> Axes) Marks(VkProject p, Tower t)
    {
        double z0 = Base(p); string key = t.Key;
        var feet = p.Of(Cat.Column).Where(e => e.Role.Length == 0 && Upper(e, z0) && LowOf(e) < z0 + 700 && p.TowerOf(e) == t).Select(e => e.P1.XY).Distinct().ToList();
        var low = p.Of(Cat.Column).Where(e => LowOf(e) < z0 - 300 && TopOf(e) > z0 - 1000 && !Upper(e, z0) && !(key.Length > 0 && Tagged(e.Id, key))).Select(e => e.P2.XY).Distinct().ToList();
        var ax = new List<P2>(); var g = p.Grids.Where(x => x.C is null && x.Tower.Length == 0).Take(60).ToList();
        for (int i = 0; i < g.Count; i++)
            for (int j = i + 1; j < g.Count; j++)
            {
                P2 a = g[i].A, r = g[i].B - a, b = g[j].A, s = g[j].B - b; double d = r.Cross(s); if (Math.Abs(d) < 1e-6 * r.Len * s.Len + 1e-9) continue;
                double u = (b - a).Cross(s) / d, v = (b - a).Cross(r) / d; if (u is > -0.05 and < 1.05 && v is > -0.05 and < 1.05) ax.Add(a + r * u);
            }
        return (feet, low, ax);
    }

    /// <summary>Zhvendosja e kapur: kur një kolonë e kullës bie pranë një kolone të nëntokës ose një kryqëzimi aksesh, vendoset mbi të; ndryshe çdo 5 cm.</summary>
    public static P2 Snap(VkProject p, string tower, P2 v, double reach = 500)
    {
        if (p.Towers?.FirstOrDefault(t => t.Name == tower) is not { } t) return v;
        var (feet, low, axes) = Marks(p, t);
        foreach (var to in new[] { low, axes })
        {
            P2? best = null; double d = reach;
            foreach (var q in to) foreach (var f in feet) if ((q - f - v).Len is var l && l < d) { d = l; best = q - f; }
            if (best is { } b) return b;
        }
        return new P2(Math.Round(v.X / 50) * 50, Math.Round(v.Y / 50) * 50);
    }

    /// <summary>
    /// Vendi i parë për një kopje: brenda nëntokës, pa prekur kullat e tjera, me sa më shumë kolona mbi kolonat e nëntokës ose akset; kur nuk
    /// ka vend, në anën e djathtë të gjithçkaje.
    /// </summary>
    public static P2 Spot(VkProject p, string from)
    {
        if (p.Towers?.FirstOrDefault(t => t.Name == from) is not { } src) return default;
        double z0 = Base(p); var (feet, low, axes) = Marks(p, src);
        var ground = p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count > 2 && Math.Abs(TopOf(e) - z0) < 700).Select(e => e.Outline.Select(q => q.XY).ToList()).ToList();
        if (ground.Count == 0) ground = p.Of(Cat.Foundation).Where(e => e.Outline.Count > 2).Select(e => e.Outline.Select(q => q.XY).ToList()).ToList();
        (double Score, P2 V)? best = null;
        if (feet.Count > 0)
            foreach (var v in low.Concat(axes).Select(q => q - feet[0]).Select(v => new P2(Math.Round(v.X, 1), Math.Round(v.Y, 1))).Distinct())
            {
                if (v.Len < 1000 || feet.Any(f => !ground.Any(g => Geo.Inside(g, f + v) || Geo.DistToPoly(g, f + v) < 300)) || Clash(p, src.Zone.Select(q => q + v).ToList(), "") is not null) continue;
                double s = feet.Count(f => low.Any(q => (q - f - v).Len < 200)) + 0.6 * feet.Count(f => axes.Any(q => (q - f - v).Len < 200)) - v.Len / 1e6;
                if (best is null || s > best.Value.Score + 1e-9) best = (s, v);
            }
        if (best is { } b) return b.V;
        double right = p.Towers.SelectMany(t => t.Zone).Concat(ground.SelectMany(g => g)).Max(q => q.X);
        return new P2(Math.Round(right + 5000 - src.Zone.Min(q => q.X)), 0);
    }

    /// <summary>Kolonat e kopjes bien te akset e projektit (atëherë nuk duhen akse të tjera).</summary>
    static bool OnGrid(VkProject p, Tower? src, P2 c, P2 move, double angle)
    {
        if (src is null || p.Grids.Count == 0) return true;
        var cols = p.Of(Cat.Column).Where(e => p.TowerOf(e) == src).Select(e => e.P1.XY).ToList(); if (cols.Count == 0) return true;
        bool At(P2 q) => p.Grids.Count(g => g.C is null && Geo.DistToSeg(q, g.A, g.B) < 1000) >= 2;
        double was = cols.Count(At), now = cols.Count(q => At(c + (q - c).Rot(angle * Math.PI / 180) + move));
        return now >= 0.7 * was;
    }

    /// <summary>Kulla zhvendoset dhe rrotullohet rreth qendrës së saj, me kolonat e nëntokës që erdhën bashkë me të.</summary>
    public static PlanOp Move(VkProject p, string tower, P2 v, double angle = 0) => new()
    {
        Kind = PlanKinds.TowerEdit, Dx = Math.Round(v.X, 1), Dy = Math.Round(v.Y, 1), Angle = angle, Base = p.Towers?.FirstOrDefault(t => t.Name == tower) is { } w ? Geo.BoundsOf(w.Zone).Center : null,
        Tower = new TowerSpec { From = tower, Name = tower }, Text = $"{tower} → {Num.F(v.X / 1000, "0.00")}, {Num.F(v.Y / 1000, "0.00")} m{(angle != 0 ? $", {Num.F(angle, "0.##")}°" : "")}",
    };
    public static PlanOp Rename(string from, string to) => new() { Kind = PlanKinds.TowerEdit, Tower = new TowerSpec { From = from, Name = to.Trim() }, Text = $"{from} quhet {to.Trim()}" };
    public static PlanOp Zone(string tower, List<P2> zone) => new() { Kind = PlanKinds.TowerEdit, Tower = new TowerSpec { From = tower, Name = tower, Zones = new() { new Tower { Name = tower, Zone = zone } } }, Text = $"{tower}: zona e re" };
    public static PlanOp Delete(string tower) => new() { Kind = PlanKinds.TowerDelete, Tower = new TowerSpec { From = tower }, Text = $"−{tower}" };

    // ================================================================================================ zbatimi

    internal static void Apply(VkProject p, PlanOp op, PlanResult res)
    {
        var t = op.Tower ?? new TowerSpec();
        switch (op.Kind)
        {
            case PlanKinds.Towers: Divide(p, op, t, res); break;
            case PlanKinds.TowerCopy: Copy(p, op, t, res); break;
            case PlanKinds.TowerEdit: Edit(p, op, t, res); break;
            case PlanKinds.TowerDelete: Delete(p, t, res); break;
        }
    }

    static string? Taken(VkProject p, string name, string? but = null) => string.IsNullOrWhiteSpace(name) ? "kulla duhet të ketë emër"
        : p.Towers?.Any(t => t.Name != but && t.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)) == true ? $"ka tashmë një {name}" : null;

    static string? Clash(VkProject p, IReadOnlyList<P2> zone, string name)
    {
        foreach (var o in p.Towers ?? new()) if (o.Name != name && Common(o.Zone, zone) is var a && a > 1e6) return $"{name} bie mbi {o.Name} ({Num.F(a / 1e6, "0")} m²)";
        return null;
    }

    static void Say(PlanResult res, string n, string what, string v, Impact i = Impact.Info) => res.Effects.Add(new PlanEffect("", n, what, v, i));

    static void Divide(VkProject p, PlanOp op, TowerSpec t, PlanResult res)
    {
        var zones = (t.Zones ?? new()).Where(z => z.Zone.Count >= 3).ToList();
        if (zones.Count == 0) { res.Error = "asnjë zonë kulle"; return; }
        var list = p.Towers?.ToList() ?? new();
        foreach (var z in zones)
        {
            if (Taken(new VkProject { Towers = list }, z.Name) is { } why || (why = Clash(new VkProject { Towers = list }, z.Zone, z.Name)!) is not null) { res.Error = why; return; }
            list.Add(new Tower { Name = z.Name, Zone = z.Zone.ToList() });
        }
        var old = p.Levels.ToList(); var by = old.GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First());
        var name = new Dictionary<(string Tower, string Was), string>(); var now = old.ToDictionary(l => l, l => l);
        var add = new List<Level>();
        foreach (var e in op.Levels ?? new())
        {
            if (!by.TryGetValue(e.New ? e.Like ?? "" : e.Key, out var l)) continue;
            var n = new Level { Name = e.Name ?? l.Name, Elev = l.Elev, Key = e.New ? e.Key : l.Id, Tower = e.Tower ?? "" };
            if (e.New) add.Add(n); else now[l] = n;
            name[(n.Tower, l.Name)] = n.Name;
        }
        p.Towers = list; p.Levels = old.Select(l => now[l]).Concat(add).OrderBy(l => l.Elev).ToList();
        double z0 = Base(p); int outside = 0;
        foreach (var e in p.Elements)
        {
            var tw = p.TowerOf(e)?.Name ?? ""; bool up = e.Role.Length == 0 && Upper(e, z0);
            if (up && tw.Length == 0) { outside++; continue; }
            if (tw.Length == 0) continue;
            if (name.TryGetValue((tw, e.BaseLevel), out var b)) e.BaseLevel = b;
            if (name.TryGetValue((tw, e.TopLevel), out var c)) e.TopLevel = c;
        }
        foreach (var z in zones) Say(res, z.Name, "kate më vete", Range(p, z.Name));
        if (outside > 0) Say(res, "Jashtë zonave", $"{outside} elemente mbi {p.LevelsOf("").LastOrDefault()?.Name} nuk i takojnë asnjë kulle", "zgjero zonën", Impact.Bad);
        res.Changed.Add("");
    }

    /// <summary>"8 kate, +3.00 deri +24.00".</summary>
    public static string Range(VkProject p, string tower)
    {
        var l = p.Levels.Where(x => x.Tower == tower).OrderBy(x => x.Elev).ToList();
        return l.Count == 0 ? "pa kate" : l.Count == 1 ? $"1 kat, {Num.Level(l[0].Elev)}" : $"{l.Count} kate, {Num.Level(l[0].Elev)} deri {Num.Level(l[^1].Elev)}";
    }

    static void Copy(VkProject p, PlanOp op, TowerSpec t, PlanResult res)
    {
        if (p.Towers?.FirstOrDefault(x => x.Name == t.From) is not { } src) { res.Error = $"{(t.From.Length > 0 ? t.From : "kulla")} nuk gjendet në model"; return; }
        if (Taken(p, t.Name) is { } why) { res.Error = why; return; }
        double a = op.Angle * Math.PI / 180; var c = op.Base ?? Geo.BoundsOf(src.Zone).Center; var v = op.V;
        P2 T(P2 q) => c + (q - c).Rot(a) + v;
        var zone = src.Zone.Select(T).ToList(); if (Clash(p, zone, t.Name) is { } hit) { res.Error = hit; return; }
        double z0 = Base(p); string tag = "@" + t.Key; var all = p.Elements.ToList(); var ids = all.Select(e => e.Id).ToHashSet();
        var levels = p.Levels.Where(l => l.Tower == src.Name).ToList(); var rename = levels.ToDictionary(l => l.Name, l => Swap(l.Name, src.Name, t.Name));
        var up = all.Where(e => e.Role.Length == 0 && Upper(e, z0) && p.TowerOf(e) == src).ToList(); var take = up.ToList();
        if (t.Below)
        {
            // nëntoka: vetëm ajo që mban kullën (kolona ose mur që vazhdon sipër), kur te vendi i ri nuk ka një tjetër
            bool Holds(Element e) => up.Any(u => u.Cat == e.Cat && LowOf(u) <= TopOf(e) + 700 && (e.Cat == Cat.Column ? (u.P1.XY - e.P2.XY).Len < 400
                : Math.Abs((u.P2.XY - u.P1.XY).Unit.Cross((e.P2.XY - e.P1.XY).Unit)) < 0.05 && Geo.DistToSeg((u.P1.XY + u.P2.XY) / 2, e.P1.XY, e.P2.XY) < 200 && (e.P2.XY - e.P1.XY).Len < 1.5 * (u.P2.XY - u.P1.XY).Len + 500));
            var low = all.Where(e => e.Role.Length == 0 && e.Cat is Cat.Column or Cat.Wall && !Upper(e, z0) && p.TowerOf(e) == src).ToList();
            var keep = new HashSet<Element>(); foreach (var e in low.OrderByDescending(TopOf)) if (Holds(e) || keep.Any(u => u.Cat == e.Cat && LowOf(u) <= TopOf(e) + 700 && LowOf(u) > LowOf(e) && ((u.P1.XY + u.P2.XY) / 2 - (e.P1.XY + e.P2.XY) / 2).Len < 600)) keep.Add(e);
            int busy = 0;
            foreach (var e in keep)
            {
                var m = T((e.P1.XY + e.P2.XY) / 2); double zm = (LowOf(e) + TopOf(e)) / 2;
                if (all.Any(o => o.Cat is Cat.Column or Cat.Wall && LowOf(o) < zm && TopOf(o) > zm && (o.Cat == Cat.Column ? (o.P1.XY - m).Len < 400 : Geo.DistToSeg(m, o.P1.XY, o.P2.XY) < 300))) busy++;
                else take.Add(e);
            }
            if (busy > 0) Say(res, t.Name, $"{busy} kolona dhe mure të nëntokës ishin tashmë aty dhe nuk u kopjuan", "");
            Holes(p, src, T, z0, t.Name, res);
        }
        foreach (var e in take)
        {
            var q = PlanEdit.Fresh(e, e.Id + tag); if (ids.Contains(q.Id)) continue;
            if (t.Link) q.Req = e.Req;          // e njëjta kullë: të njëjtat forca dhe i njëjti armim
            PlanEdit.Place(q, T, a, op.Angle);
            if (rename.TryGetValue(q.BaseLevel, out var b)) q.BaseLevel = b;
            if (rename.TryGetValue(q.TopLevel, out var h)) q.TopLevel = h;
            p.Elements.Add(q); res.Changed.Add(q.Id);
        }
        PlanLoads.Tower(p, levels.Select(l => l.Id).ToHashSet(), T, tag);
        p.Levels = p.Levels.Concat(levels.Select(l => new Level { Name = rename[l.Name], Elev = l.Elev, Key = l.Id + tag, Tower = t.Name })).OrderBy(l => l.Elev).ToList();
        if (t.Axes)
        {
            string letter = t.Name.Split(' ')[^1]; var b = Geo.BoundsOf(src.Zone);
            p.Grids = p.Grids.Concat(p.GridsAt(b.Center).Select(g => Clip(g, src.Zone, 2000)).OfType<Grid>()
                .Select(g => new Grid { Name = $"{g.Name.Split('.')[0]}.{letter}", A = T(g.A), B = T(g.B), C = g.C is { } gc ? T(gc) : null, Tower = t.Name })).ToList();
        }
        p.Towers = p.Towers!.Append(new Tower { Name = t.Name, Zone = zone, Like = t.Link ? src.Name : "", Key = t.Key }).ToList();
        Say(res, t.Name, t.Link ? "tip" : "variant", $"si {src.Name}, {Range(p, t.Name)}");
        Say(res, "Elemente të reja", Count(take), t.Link ? "si te " + src.Name : "pa forca nga MIDAS-i", t.Link ? Impact.Info : Impact.Warn);
        if (zone.Any(q => !p.Of(Cat.Slab).Concat(p.Of(Cat.Foundation)).Any(s => s.Outline.Count >= 3 && Math.Abs(TopOf(s) - z0) < 700 && Geo.Inside(s.Outline.Select(x => x.XY).ToList(), q))) && p.Of(Cat.Slab).Any(s => Math.Abs(TopOf(s) - z0) < 700))
            Say(res, t.Name, "del jashtë soletës së përbashkët në " + Num.Level(z0), "zgjero nëntokën ose lëviz kullën", Impact.Warn);
    }

    static string Count(List<Element> l) => $"{l.Count(e => e.Cat == Cat.Column)} kolona, {l.Count(e => e.Cat == Cat.Beam)} trarë, {l.Count(e => e.Cat == Cat.Wall)} mure, {l.Count(e => e.Cat == Cat.Slab)} soleta";

    /// <summary>Pjesa e aksit brenda zonës, me <paramref name="m"/> përtej saj në çdo skaj (sa e ka vetë aksi); null = nuk kalon nga zona.</summary>
    internal static Grid? Clip(Grid g, List<P2> zone, double m)
    {
        if (g.C is not null) return Enumerable.Range(0, 33).Any(i => Geo.Inside(zone, Arc(g, i / 32.0))) ? g : null;
        var d = g.B - g.A; double len = d.Len; if (len < 1) return null;
        var hit = new List<double>(); if (Geo.Inside(zone, g.A)) hit.Add(0); if (Geo.Inside(zone, g.B)) hit.Add(1);
        for (int i = 0; i < zone.Count; i++)
        {
            P2 a = zone[i], s = zone[(i + 1) % zone.Count] - a; double x = d.Cross(s); if (Math.Abs(x) < 1e-9) continue;
            double t = (a - g.A).Cross(s) / x, u = (a - g.A).Cross(d) / x; if (t is >= 0 and <= 1 && u is >= 0 and <= 1) hit.Add(t);
        }
        if (hit.Count < 2 || (hit.Max() - hit.Min()) * len < 500) return null;
        return new Grid { Name = g.Name, A = g.A + d * Math.Max(0, hit.Min() - m / len), B = g.A + d * Math.Min(1, hit.Max() + m / len), Tower = g.Tower };
    }
    static P2 Arc(Grid g, double t)
    {
        var c = g.C!.Value; var a = g.A - c; var b = g.B - c; double s = Math.Atan2(a.Cross(b), a.Dot(b)); if (s <= 0) s += 2 * Math.PI;
        return c + a.Rot(s * t);
    }

    /// <summary>Hapjet e shkallës dhe të ashensorit te soletat e përbashkëta nën kullë kalojnë edhe te vendi i ri.</summary>
    static void Holes(VkProject p, Tower src, Func<P2, P2> T, double z0, string name, PlanResult res)
    {
        int n = 0;
        foreach (var s in p.Of(Cat.Slab).Where(s => TopOf(s) <= z0 + 60 && s.Holes.Count > 0).ToList())
            foreach (var h in s.Holes.ToList())
            {
                if (h.Count < 3 || !Geo.Inside(src.Zone, Geo.Centroid(h.Select(q => q.XY).ToList()))) continue;
                var g = h.Select(q => { var v = T(q.XY); return new P3(v.X, v.Y, q.Z); }).ToList(); var gc = Geo.Centroid(g.Select(q => q.XY).ToList());
                var to = p.Of(Cat.Slab).FirstOrDefault(o => Math.Abs(TopOf(o) - TopOf(s)) < 60 && g.All(q => Geo.Inside(o.Outline.Select(x => x.XY).ToList(), q.XY)));
                if (to is null || to.Holes.Any(o => o.Count >= 3 && Geo.Inside(o.Select(q => q.XY).ToList(), gc))) continue;
                to.Holes.Add(g); res.Changed.Add(to.Id); n++;
            }
        if (n > 0) Say(res, name, $"{n} hapje të reja te soletat e përbashkëta (shkalla, ashensori)", "");
    }

    static void Edit(VkProject p, PlanOp op, TowerSpec t, PlanResult res)
    {
        if (p.Towers?.FirstOrDefault(x => x.Name == t.From) is not { } src) { res.Error = $"{t.From} nuk gjendet në model"; return; }
        if (Taken(p, t.Name, src.Name) is { } why) { res.Error = why; return; }
        var zone = t.Zones?.FirstOrDefault()?.Zone is { Count: >= 3 } z ? z.ToList() : src.Zone; if (Clash(new VkProject { Towers = p.Towers.Where(x => x != src).ToList() }, zone, t.Name) is { } hit) { res.Error = hit; return; }
        if (op.V.Len > 0.05 || Math.Abs(op.Angle) > 1e-4)
        {
            double a = op.Angle * Math.PI / 180, z0 = Base(p); var c = op.Base ?? Geo.BoundsOf(src.Zone).Center; P2 T(P2 q) => c + (q - c).Rot(a) + op.V;
            zone = zone.Select(T).ToList(); if (Clash(p, zone, src.Name) is { } on) { res.Error = on; return; }
            var set = p.Elements.Where(e => Tagged(e.Id, src.Key) || e.Role.Length == 0 && Upper(e, z0) && p.TowerOf(e) == src).ToList();
            foreach (var e in set) { PlanEdit.Place(e, T, a, op.Angle); res.Changed.Add(e.Id); }
            var own = p.Levels.Where(l => l.Tower == src.Name).Select(l => l.Id).ToHashSet(); PlanLoads.Move(p, (q, l) => l.Levels.All(own.Contains) ? T(q) : q);
            p.Grids = p.Grids.Select(g => g.Tower == src.Name ? new Grid { Name = g.Name, A = T(g.A), B = T(g.B), C = g.C is { } gc ? T(gc) : null, Tower = g.Tower } : g).ToList();
            Say(res, src.Name, "zhvendoset", $"{Num.F(op.Dx / 1000, "0.00")}, {Num.F(op.Dy / 1000, "0.00")} m{(op.Angle != 0 ? $", {Num.F(op.Angle, "0.##")}°" : "")}");
            if (set.Any(e => e.Cat == Cat.Stair)) Say(res, src.Name, "hapjet e shkallës te soletat e përbashkëta nuk lëvizin vetë", "kontrollo planin poshtë", Impact.Warn);
        }
        if (t.Name != src.Name)
        {
            var map = p.Levels.Where(l => l.Tower == src.Name).ToDictionary(l => l.Name, l => Swap(l.Name, src.Name, t.Name));
            foreach (var e in p.Elements) { if (map.TryGetValue(e.BaseLevel, out var b)) e.BaseLevel = b; if (map.TryGetValue(e.TopLevel, out var h)) e.TopLevel = h; }
            p.Levels = p.Levels.Select(l => l.Tower == src.Name ? new Level { Name = map[l.Name], Elev = l.Elev, Key = l.Id, Tower = t.Name } : l).ToList();
            p.Grids = p.Grids.Select(g => g.Tower == src.Name ? new Grid { Name = g.Name, A = g.A, B = g.B, C = g.C, Tower = t.Name } : g).ToList();
            Say(res, src.Name, "quhet", t.Name);
        }
        p.Towers = p.Towers.Select(x => x == src ? new Tower { Name = t.Name, Zone = zone, Like = x.Like, Key = x.Key } : x.Like == src.Name ? new Tower { Name = x.Name, Zone = x.Zone, Like = t.Name, Key = x.Key } : x).ToList();
        res.Changed.Add("");
    }

    static void Delete(VkProject p, TowerSpec t, PlanResult res)
    {
        if (p.Towers?.FirstOrDefault(x => x.Name == t.From) is not { } src) { res.Error = $"{t.From} nuk gjendet në model"; return; }
        double z0 = Base(p); var drop = p.Elements.Where(e => e.Role.Length == 0 && Upper(e, z0) && p.TowerOf(e) == src).ToHashSet();
        p.Elements.RemoveAll(drop.Contains); foreach (var e in drop) res.Changed.Add(e.Id);
        p.Levels = p.Levels.Where(l => l.Tower != src.Name).ToList(); p.Grids = p.Grids.Where(g => g.Tower != src.Name).ToList(); PlanLoads.Follow(p);
        p.Towers = p.Towers.Where(x => x != src).ToList() is { Count: > 0 } l ? l : null;
        Say(res, src.Name, "fshihet", Count(drop.ToList())); res.Changed.Add("");
    }

    // ================================================================================================ kullat tip

    /// <summary>Elementi ose kati i një kulle tip: del nga kulla e vet, nuk ndryshohet më vete.</summary>
    internal static bool Tagged(string id, string key) => key.Length > 0 && id.Split('@').Skip(1).Any(x => x == key);

    /// <summary>Heq nga modeli kullat tip, që ndryshimi të bëhet mbi origjinalin; pastaj ato dalin përsëri prej tij.</summary>
    internal static void Strip(VkProject p, IEnumerable<PlanOp> linked)
    {
        var keys = linked.Select(o => o.Tower!.Key).ToHashSet(); if (keys.Count == 0 || p.Towers is null) return;
        bool Mine(string id) => id.Contains('@') && id.Split('@').Skip(1).Any(keys.Contains);
        var names = p.Levels.Where(l => Mine(l.Id)).Select(l => l.Tower).Concat(linked.Select(o => o.Tower!.Name)).ToHashSet();
        p.Elements.RemoveAll(e => Mine(e.Id)); p.Levels = p.Levels.Where(l => !Mine(l.Id)).ToList(); PlanLoads.Follow(p);
        p.Grids = p.Grids.Where(g => g.Tower.Length == 0 || !names.Contains(g.Tower)).ToList();
        p.Towers = p.Towers.Where(t => t.Like.Length == 0).ToList() is { Count: > 0 } l ? l : null;
    }

    /// <summary>Kullat tip të një kulle.</summary>
    internal static List<Tower> Tips(VkProject p, string tower) => tower.Length == 0 || p.Towers is null ? new() : p.Towers.Where(t => t.Like == tower && t.Key.Length > 0).ToList();

    /// <summary>Nga vendi te kulla origjinale te vendi përkatës i kullës tip (nga zonat, që janë kopje pikë për pikë).</summary>
    internal static Func<P2, P2>? Map(VkProject p, Tower tip)
    {
        if (p.Towers?.FirstOrDefault(t => t.Name == tip.Like) is not { } o || o.Zone.Count != tip.Zone.Count || o.Zone.Count < 2) return null;
        P2 a = o.Zone[0], u = (o.Zone[1] - a).Unit, b = tip.Zone[0], v = (tip.Zone[1] - b).Unit; double w = Math.Atan2(u.Cross(v), u.Dot(v));
        return q => b + (q - a).Rot(w);
    }

    /// <summary>Elementet dhe përgjegjësit e tyre te kullat tip ("S12" → "S12", "S12@t1").</summary>
    internal static List<string> WithTips(VkProject p, List<string> ids)
    {
        var tips = (p.Towers ?? new()).Where(t => t.Like.Length > 0 && t.Key.Length > 0).ToList(); if (tips.Count == 0) return ids;
        var have = p.Elements.Select(e => e.Id).ToHashSet();
        return ids.Concat(tips.SelectMany(t => ids.Select(i => $"{i}@{t.Key}")).Where(have.Contains)).Distinct().ToList();
    }

    /// <summary>Pse ky ndryshim nuk bëhet mbi një kullë tip; null = lejohet.</summary>
    internal static string? Locked(PlanOp op, IReadOnlyList<PlanOp> linked)
    {
        foreach (var o in linked)
        {
            var t = o.Tower!;
            if (op.Ids.Any(id => Tagged(id, t.Key)) || (op.Levels?.Any(l => Tagged(l.Key, t.Key)) ?? false) || op.Kind is PlanKinds.TowerEdit or PlanKinds.TowerDelete && op.Tower?.From == t.Name)
                return $"{t.Name} është tip, e njëjtë me {t.From}: ndrysho te {t.From}, ose bëje {t.Name} variant te \"Kullat…\"";
            if (op.Kind is PlanKinds.TowerDelete && op.Tower?.From == t.From) return $"{t.Name} është tip i {t.From}: bëje variant ose fshije atë më parë";
        }
        return null;
    }

    /// <summary>
    /// Hekuri me dorë i kullave tip: ai i kullës origjinale vlen edhe te ato (id-ja "C12" → "C12@t1", aksi dhe kati përkatës). Lista e re
    /// nuk varet nga ajo që ishte shkruar më parë te kulla tip.
    /// </summary>
    internal static ManualFile Mirror(VkProject p, ManualFile m)
    {
        var typed = (p.Towers ?? new()).Where(t => t.Like.Length > 0 && t.Key.Length > 0).ToList(); if (typed.Count == 0) return m;
        m = m.Clone(); var byId = p.Elements.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        var far = p.Levels.Where(l => typed.Any(t => t.Name == l.Tower)).Select(l => l.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        m.Columns.RemoveAll(c => far.Contains(c.Level.Trim())); m.Edits.RemoveAll(e => typed.Any(t => Tagged(e.Target, t.Key)));
        foreach (var t in typed)
        {
            string tag = "@" + t.Key;
            var grid = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in p.Of(Cat.Column).Where(e => Tagged(e.Id, t.Key))) if (byId.TryGetValue(e.Id[..^tag.Length], out var o)) grid.TryAdd(GridRef.Label(p, o.P1.XY), GridRef.Label(p, e.P1.XY));
            var level = p.Levels.Where(l => l.Tower == t.Name).ToDictionary(l => Swap(l.Name, t.Name, t.Like), l => l.Name, StringComparer.OrdinalIgnoreCase);
            foreach (var c in m.Columns.ToList())
            {
                foreach (var g in c.Locations.Append(c.Target).Where(grid.ContainsKey).Select(g => grid[g]).ToList()) if (!c.Locations.Contains(g)) c.Locations.Add(g);
                if (!level.TryGetValue(c.Level.Trim(), out var lv)) continue;
                var n = JsonSerializer.Deserialize<ManualSpec>(JsonSerializer.Serialize(c, VkJson.Options), VkJson.Options)!; n.Level = lv; m.Columns.Add(n);
            }
            foreach (var e in m.Edits.ToList())
                if (byId.ContainsKey(e.Target[(e.Target.LastIndexOf('|') + 1)..] + tag)) m.Edits.Add(new ManualEdit { Kind = e.Kind, Target = e.Target + tag, Label = e.Label, Values = new(e.Values) });
        }
        return m;
    }
}
