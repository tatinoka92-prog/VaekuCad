namespace Vk.Core.Edit;

/// <summary>Me çfarë nis një projekt i vizatuar nga fillimi: hapësirat e akseve, katet dhe materialet.</summary>
public sealed class StartSpec
{
    public string Name { get; set; } = "";
    /// <summary>Hapësirat e akseve vertikale 1, 2, 3 … dhe horizontale A, B, C … (m).</summary>
    public string X { get; set; } = "6.00 6.00 5.00 6.00";
    public string Y { get; set; } = "3×5.50";
    public string FirstX { get; set; } = "1";
    public string FirstY { get; set; } = "A";
    /// <summary>Katet mbi përdhesë pa tarracën, dhe nëntokat.</summary>
    public int Above { get; set; } = 3;
    public int Below { get; set; } = 1;
    public bool Roof { get; set; } = true;
    /// <summary>Lartësia e përdhesës, e kateve sipër dhe e nëntokave (mm).</summary>
    public double Ground { get; set; } = 3400;
    public double Height { get; set; } = 3200;
    public double Under { get; set; } = 3200;
    /// <summary>Pa nëntokë: sa poshtë përdhesës është themeli (mm).</summary>
    public double Depth { get; set; } = 1200;
    public string Concrete { get; set; } = "C30/37";
    public string Steel { get; set; } = "B500C";
}

/// <summary>
/// Projekti bosh i VAEKU struct: akset, katet dhe materialet, pa asnjë element. Çdo gjë tjetër vizatohet te plani dhe ruhet si ndryshim i tij,
/// njësoj si te një projekt i ardhur nga Revit-i.
/// </summary>
public static class NewProject
{
    /// <summary><see cref="VkProject.Source"/> i një projekti të vizatuar te programi.</summary>
    public const string Source = "vaeku";
    public static bool Is(VkProject? p) => p is not null && (p.Source == Source || p.Source.StartsWith(Source + "|"));
    /// <summary>Skedari i objektit të mëparshëm nga i cili u morën akset, katet dhe rregullat; "" = nisur bosh.</summary>
    public static string From(VkProject? p) => Is(p) && p!.Source.Length > Source.Length ? p.Source[(Source.Length + 1)..] : "";

    public static VkProject Create(StartSpec? spec = null)
    {
        var s = spec ?? new(); var (x, ex) = Spans.Parse(s.X); var (y, ey) = Spans.Parse(s.Y); if ((ex ?? ey) is { } why) throw new ArgumentException(why);
        var p = new VkProject { Source = Source, PanelsFilled = true, Info = new ProjectInfo { Name = s.Name.Trim(), Object = s.Name.Trim(), Concrete = s.Concrete, Steel = s.Steel } };
        p.Grids = PlanGrids.Make(new GridSet { X = x, Y = y, FirstX = s.FirstX, FirstY = s.FirstY }); p.Levels = Floors(s);
        return p;
    }

    /// <summary>THEMELI, KATI -1 …, PERDHE ±0.00, KATI 1 …, TARRACA.</summary>
    public static List<Level> Floors(StartSpec s)
    {
        var l = new List<Level>(); int below = Math.Clamp(s.Below, 0, 20), above = Math.Clamp(s.Above, 0, 200);
        if (below == 0) l.Add(new Level { Name = "THEMELI", Elev = -s.Depth });
        for (int i = below; i >= 1; i--) l.Add(new Level { Name = i == below ? "THEMELI" : $"KATI -{i}", Elev = -i * s.Under });
        l.Add(new Level { Name = "PERDHE", Elev = 0 }); double z = s.Ground;
        for (int i = 1; i <= above; i++, z += s.Height) l.Add(new Level { Name = $"KATI {i}", Elev = z });
        // katet sipër të parit e përsërisin: çka vizatohet te KATI 1 del te të gjitha
        foreach (var x in l.Where(x => x.Name.StartsWith("KATI ") && x.Elev > s.Ground + 1)) x.Tip = "KATI 1";
        if (s.Roof) l.Add(new Level { Name = "TARRACA", Elev = z });
        return l;
    }

    /// <summary>Si një objekt i mëparshëm: katet, akset dhe materialet e tij, pa elementet.</summary>
    public static VkProject Like(VkProject o, string name = "", string from = "") => new()
    {
        Source = from.Length > 0 ? $"{Source}|{from}" : Source, Info = new ProjectInfo { Name = name, Object = name, Designer = o.Info.Designer, Engineer = o.Info.Engineer, Checker = o.Info.Checker, Phase = o.Info.Phase, Concrete = o.Info.Concrete, Steel = o.Info.Steel,
            CoverColumn = o.Info.CoverColumn, CoverBeam = o.Info.CoverBeam, CoverWall = o.Info.CoverWall, CoverSlab = o.Info.CoverSlab, CoverFoundation = o.Info.CoverFoundation },
        Levels = o.Levels.Where(l => l.Tower.Length == 0 || o.Levels.All(x => x.Tower.Length > 0)).Select(l => new Level { Name = l.Name, Elev = l.Elev, Key = l.Key, Tip = l.Tip }).ToList(),
        Grids = o.Grids.Where(g => g.Tower.Length == 0).Select(g => new Grid { Name = g.Name, A = g.A, B = g.B, C = g.C }).ToList(),
    };
}
