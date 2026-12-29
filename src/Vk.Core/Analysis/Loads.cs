using System.Text.Json.Serialization;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>Llojet e ngarkesave që vizatohen mbi planin.</summary>
public static class LoadKinds
{
    /// <summary>Gjithë fusha (paneli mes trarëve) ku bie pika; ndjek trarët kur ata lëvizin.</summary>
    public const string Field = "fushë";
    /// <summary>Një pjesë e soletës me kontur të vetin (dhoma e arkitektit, magazina).</summary>
    public const string Zone = "zonë";
    /// <summary>kN/m përgjatë një vije: parapet, fasadë, ngarkesë e dhënë.</summary>
    public const string Line = "vijë";
    /// <summary>Mur ndarës: trashësia dhe lartësia japin kN/m.</summary>
    public const string Wall = "mur";
    /// <summary>kN në një pikë: bojler, rezervuar, kolonë metalike.</summary>
    public const string Point = "pikë";
}

/// <summary>
/// Një ngarkesë e vizatuar te plani (hapi 3), mbi soletën e një ose disa kateve. Vlerat janë karakteristike; ajo që mungon merret nga
/// rregullat. Ruhet te vk_plani.json si ndryshim i planit, prandaj zbrapset dhe kopjohet si çdo element.
/// </summary>
public sealed class LoadItem
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = LoadKinds.Field;
    /// <summary>Katet ku vlen (<see cref="Level.Id"/>): ngarkesa qëndron mbi soletën e tyre.</summary>
    public List<string> Levels { get; set; } = new();
    /// <summary>Përdorimi (<see cref="LoadUse.Key"/>); te muri lloji i tij (<see cref="WallType.Key"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string Use { get => _use; set => _use = value ?? ""; }
    string _use = "";
    /// <summary>Emri i dhomës ose i sendit: "Dhoma e ditës", "bojler".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string Name { get => _name; set => _name = value ?? ""; }
    string _name = "";
    /// <summary>Fusha dhe pika: një pikë; zona: kontura; vija dhe muri: boshti (mm plani).</summary>
    public List<P2> Pts { get; set; } = new();
    /// <summary>E përhershme: kN/m² mbi peshën e soletës (fusha, zona), kN/m (vija, muri), kN (pika); null = nga rregullat.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? G { get; set; }
    /// <summary>E përkohshme, në të njëjtat njësi; null = nga përdorimi.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Q { get; set; }
    /// <summary>Muri: trashësia pa suva (mm).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double T { get; set; }
    /// <summary>Muri: lartësia (mm); 0 = deri te trau ose soleta sipër tij.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double H { get; set; }
    /// <summary>Muri: pjesa e hapjeve (dyer, dritare), 0 … 0.9.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Open { get; set; }

    [JsonIgnore] public bool Area => Kind is LoadKinds.Field or LoadKinds.Zone;
    [JsonIgnore] public bool Linear => Kind is LoadKinds.Line or LoadKinds.Wall;
    [JsonIgnore] public double Len => Linear ? Enumerable.Range(1, Math.Max(0, Pts.Count - 1)).Sum(i => (Pts[i] - Pts[i - 1]).Len) : 0;
    public LoadItem Copy() => new() { Id = Id, Kind = Kind, Levels = Levels.ToList(), Use = Use, Name = Name, Pts = Pts.ToList(), G = G, Q = Q, T = T, H = H, Open = Open };
}

/// <summary>Përdorimi i sipërfaqes: kategoria e EN 1991-1-1 tab. 6.1 … 6.10, Q dhe koeficientët ψ (EN 1990 tab. A1.1).</summary>
/// <param name="Rule">Vlera e studios te rregullat (banim, ballkon, shkallë, garazh); null = <paramref name="Q"/>.</param>
public sealed record LoadUse(string Key, string Name, string Cat, double Q, double Psi0, double Psi1, double Psi2, string Hint, Func<Urim, double>? Rule = null)
{
    public double Of(Urim r) => Rule?.Invoke(r) ?? Q;
    /// <summary>Emri i shkurtër për etiketat: "Banim", "Ballkon", "Garazh".</summary>
    public string Short => Name.Split(':')[0].Split(',')[0].Split(" (")[0];
}

/// <summary>Lloji i murit ndarës: pesha e një m² faqeje nga trashësia e tij (me suva).</summary>
public sealed record WallType(string Key, string Name, double T, Func<Urim, double, double> Kn);

/// <summary>Ngarkesa mbi një fushë: e përhershme mbi peshën vetjake dhe e përkohshme, kN/m².</summary>
/// <param name="Set">E vendosur me dorë (fushë ose zonë), jo nga rregullat.</param>
/// <param name="Walls">Pjesa e G që vjen nga muret, vijat dhe pikat brenda fushës (e barazvlershme).</param>
public readonly record struct AreaLoad(double G, double Q, bool Set, double Walls, double Psi2 = 0.3);

public static class Loads
{
    // ---------------------------------------------------------------- katalogët

    public static readonly IReadOnlyList<LoadUse> Uses = new LoadUse[]
    {
        new("banim", "Banim: dhomë, banjo, kuzhinë", "A", 2.0, 0.7, 0.5, 0.3, "dysheme", r => r.SlabQ),
        new("ballkon", "Ballkon, tarracë e përdorshme", "A", 4.0, 0.7, 0.5, 0.3, "ballkone 2.5–4.0", r => r.SlabQOther),
        new("shkallë", "Shkallë", "A", 3.0, 0.7, 0.5, 0.3, "shkallë 2.0–4.0", r => r.StairLive),
        new("zyrë", "Zyra", "B", 3.0, 0.7, 0.5, 0.3, "2.0–3.0"),
        new("tavolina", "Klasë, kafe, restorant (me tavolina)", "C1", 3.0, 0.7, 0.7, 0.6, "2.0–3.0"),
        new("karrige", "Sallë me karrige fikse", "C2", 4.0, 0.7, 0.7, 0.6, "3.0–4.0"),
        new("hyrje", "Holl, muze, korridor publik", "C3", 5.0, 0.7, 0.7, 0.6, "3.0–5.0"),
        new("palestër", "Palestër, sallë vallëzimi", "C4", 5.0, 0.7, 0.7, 0.6, "4.5–5.0"),
        new("turmë", "Sallë koncertesh, tribunë", "C5", 5.0, 0.7, 0.7, 0.6, "5.0–7.5"),
        new("dyqan", "Dyqan", "D1", 4.0, 0.7, 0.7, 0.6, "4.0–5.0"),
        new("qendër", "Qendër tregtare", "D2", 5.0, 0.7, 0.7, 0.6, "4.0–5.0"),
        new("magazinë", "Magazinë, arkiv, bibliotekë", "E1", 7.5, 1.0, 0.9, 0.8, "≥ 7.5"),
        new("garazh", "Garazh, makina ≤ 3 t", "F", 2.5, 0.7, 0.7, 0.6, "1.5–2.5", r => r.RampLive),
        new("kamion", "Kalim kamionësh 3–16 t", "G", 5.0, 0.7, 0.5, 0.3, "≤ 5.0"),
        new("çati", "Çati e pashkelshme (vetëm mirëmbajtje)", "H", 0.4, 0, 0, 0, "0–1.0; bora veç"),
        new("pishinë", "Pishinë (uji)", "—", 15.0, 1, 1, 1, "10 kN/m³ × thellësia", r => r.SlabQPool),
    };

    public static LoadUse Use(string key) => Uses.FirstOrDefault(u => u.Key == key) ?? Uses[0];

    public static readonly IReadOnlyList<WallType> Walls = new WallType[]
    {
        new("tullë 12", "Tullë 12 cm, me suva", 120, Brick), new("tullë 20", "Tullë 20 cm, me suva", 200, Brick), new("tullë 25", "Tullë 25 cm, me suva", 250, Brick),
        new("bllok", "Bllok i lehtë (gazbeton) 20 cm, me suva", 200, (r, t) => r.AeratedG * t / 1000 + r.PlasterG),
        new("kartongips", "Kartongips", 100, (r, _) => r.DrywallG), new("xham", "Fasadë xhami", 60, (r, _) => r.FacadeG),
    };
    static double Brick(Urim r, double t) => r.MasonryG * t / 1000 + r.PlasterG;
    public static WallType Wall(string key) => Walls.FirstOrDefault(u => u.Key == key) ?? Walls[0];

    // ---------------------------------------------------------------- vlerat

    public static IEnumerable<LoadItem> On(VkProject p, string level) => (p.Loads ?? new()).Where(l => l.Levels.Contains(level));

    /// <summary>Lartësia e murit ndarës: nga soleta e katit deri te trau ose soleta sipër tij (mm).</summary>
    public static double WallHeight(VkProject p, Level lv, LoadItem w)
    {
        if (w.H > 0) return w.H;
        var up = p.LevelsOf(lv.Tower).Where(l => l.Elev > lv.Elev + 1000).OrderBy(l => l.Elev).FirstOrDefault();
        if (up is null || w.Pts.Count < 2) return 2700;
        var m = (w.Pts[0] + w.Pts[1]) / 2; double z = up.Elev, h = z - lv.Elev;
        var beam = p.Of(Cat.Beam).Where(b => Math.Abs(Math.Max(b.P1.Z, b.P2.Z) - z) < 600 && Geo.DistToSeg(m, b.P1.XY, b.P2.XY) <= b.B / 2 + 30).OrderByDescending(b => b.H).FirstOrDefault();
        if (beam is not null) return Math.Max(500, h - (z - Math.Max(beam.P1.Z, beam.P2.Z)) - beam.H);
        var slab = p.Of(Cat.Slab).FirstOrDefault(s => s.Outline.Count >= 3 && Math.Abs(s.Outline.Max(q => q.Z) - z) < 600 && Geo.Inside(s.Outline.Select(q => q.XY).ToList(), m));
        return Math.Max(500, h - (slab is null ? 0 : z - slab.Outline.Max(q => q.Z) + slab.B));
    }

    /// <summary>kN/m² i faqes së murit.</summary>
    public static double WallKn(LoadItem w, Urim r) { var t = Wall(w.Use); return t.Kn(r, w.T > 0 ? w.T : t.T); }

    /// <summary>E përhershmja e vijës ose e murit (kN/m), e pikës (kN).</summary>
    public static double G(VkProject p, Level lv, LoadItem l, Urim r) => l.G ?? (l.Kind == LoadKinds.Wall ? WallKn(l, r) * WallHeight(p, lv, l) / 1000 * (1 - Math.Clamp(l.Open, 0, 0.95)) : 0);

    /// <summary>Përdorimi i fushës kur nuk është vendosur asgjë: ballkoni (konsol ose soletë më poshtë), pishina, rampa, përndryshe banim.</summary>
    public static LoadUse DefaultUse(SlabKind k, bool tip, bool inner = false) => Use(k switch { SlabKind.Pool => "pishinë", SlabKind.Ramp => "garazh", SlabKind.Other => "ballkon", _ => !tip ? "banim" : inner ? "shkallë" : "ballkon" });

    /// <summary>Qeliza brenda zonës; qendra që bie fiks mbi vijë numërohet vetëm nga njëra anë, që sipërfaqja të mos rritet.</summary>
    static bool In(LoadItem l, P2 cell) => Geo.Inside(l.Pts, new P2(cell.X + 0.31, cell.Y + 0.17));
    /// <summary>Fusha ose zona e mbulon qelizën.</summary>
    static bool Covers(LoadItem l, PlanSheet.PanelArea a, P2 cell) => l.Kind == LoadKinds.Field ? l.Pts.Count > 0 && a.Near(l.Pts[0], 150) : l.Pts.Count >= 3 && In(l, cell);

    /// <summary>Ngarkesa e fushës e vendosur me dorë; null = nga rregullat.</summary>
    public static LoadItem? FieldItem(VkProject p, string level, PlanSheet.PanelArea a) => p.Loads is null ? null : On(p, level).LastOrDefault(l => l.Kind == LoadKinds.Field && Covers(l, a, default));

    /// <summary>Sa metra të vijës bien brenda fushës.</summary>
    public static double Inside(LoadItem l, PlanSheet.PanelArea a)
    {
        double n = 0;
        for (int i = 1; i < l.Pts.Count; i++)
        {
            var v = l.Pts[i] - l.Pts[i - 1]; int k = Math.Max(1, (int)Math.Ceiling(v.Len / 50));
            for (int j = 0; j < k; j++) if (a.Contains(l.Pts[i - 1] + v * ((j + 0.5) / k))) n += v.Len / k / 1000;
        }
        return n;
    }

    /// <summary>
    /// Ngarkesa e një fushe te një kat (kN/m², pa peshën e soletës). Muret, vijat dhe pikat që bien mbi soletë merren si ngarkesë e
    /// shpërndarë e barazvlershme: P/A herë <see cref="Urim.SlabLineFactor"/>, se te mesi i hapësirës një ngarkesë e përqendruar jep
    /// P·l/4, dyfishin e së njëjtës ngarkese të shpërndarë. Ku muret janë vizatuar, pjesa e tyre te G2 e rregullave (ndarëset) hiqet.
    /// </summary>
    public static AreaLoad Of(VkProject p, Urim r, Level lv, PlanSheet.PanelArea a, double g2, double q)
    {
        if (p.Loads is null || a.Cells.Count == 0) return new(g2, q, false, 0);
        var on = On(p, lv.Id).ToList(); if (on.Count == 0) return new(g2, q, false, 0);
        double m2 = a.Cells.Count * a.G * a.G / 1e6, add = 0, live = 0; bool walls = false;
        foreach (var l in on.Where(l => !l.Area))
        {
            double w = l.Kind == LoadKinds.Point ? l.Pts.Count > 0 && a.Contains(l.Pts[0]) ? 1 : 0 : Inside(l, a); if (w < 0.05) continue;
            add += w * G(p, lv, l, r) / m2 * r.SlabLineFactor; live += w * (l.Q ?? 0) / m2 * r.SlabLineFactor; walls |= l.Kind == LoadKinds.Wall;
        }
        double own = walls ? Math.Max(0, g2 - r.SlabPartition) : g2; var area = on.Where(l => l.Area && l.Pts.Count > 0).ToList(); if (area.Count == 0) return new(own + add, q + live, false, add);
        double sg = 0, sq = 0, sp = 0; bool set = false; int field = area.FindLastIndex(l => l.Kind == LoadKinds.Field && Covers(l, a, default)); var zones = area.Skip(field + 1).Where(l => l.Kind == LoadKinds.Zone).ToList();
        (double G, double Q, double P) V(LoadItem l) => (l.G ?? own, l.Q ?? (l.Use.Length > 0 ? Use(l.Use).Of(r) : q), l.Use.Length > 0 ? Use(l.Use).Psi2 : 0.3);
        var (bg, bq, bp) = field >= 0 ? V(area[field]) : (own, q, 0.3); set = field >= 0;
        foreach (var c in a.Cells) { var z = zones.LastOrDefault(l => In(l, c)); if (z is null) { sg += bg; sq += bq; sp += bq * bp; } else { var (zg, zq, zp) = V(z); sg += zg; sq += zq; sp += zq * zp; set = true; } }
        return new(sg / a.Cells.Count + add, sq / a.Cells.Count + live, set, add, sq > 0 ? sp / sq : 0.3);
    }

    /// <summary>Ngarkesa për armimin e një fushe: te katet e njëjta (TIP) ajo e katit më të ngarkuar, se armohen njësoj.</summary>
    public static AreaLoad Design(VkProject p, Urim r, PlanSheet.Floor fl, PlanSheet.PanelArea a, double g2, double q) => p.Loads is null || fl.Levels.Count == 0
        ? new(g2, q, false, 0) : fl.Levels.Select(l => Of(p, r, l, a, g2, q)).MaxBy(x => 1.35 * x.G + 1.5 * x.Q);
}
