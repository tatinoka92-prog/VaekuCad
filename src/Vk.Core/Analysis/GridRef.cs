namespace Vk.Core.Analysis;

/// <summary>Emërtimi i pozicionit sipas akseve: "B/3" (aksi me shkronjë / aksi me numër).</summary>
public static class GridRef
{
    public static string Label(VkProject p, P2 at, double tol = 600)
    {
        var near = new List<(string Name, P2 Dir, double D)>();
        foreach (var g in p.Grids)
        {
            var dir = g.B - g.A;
            if (dir.Len < 1) continue;
            double d = Columns.DistToSeg(at, g.A, g.B);
            // vija e pafundme: largësia pingule
            var u = dir.Unit;
            double perp = Math.Abs((at - g.A).Dot(u.Perp));
            near.Add((g.Name, u, Math.Min(d, perp)));
        }
        var hits = near.Where(x => x.D <= tol).OrderBy(x => x.D).ToList();
        if (hits.Count == 0) return Between(p, at) ?? $"x={at.X / 1000:0.00}, y={at.Y / 1000:0.00}";
        var a = hits[0];
        var b = hits.Skip(1).FirstOrDefault(x => Math.Abs(x.Dir.Dot(a.Dir)) < 0.5);
        if (b.Name is null)
        {
            // ndërmjet dy akseve (kolonë mbi tra transferues): "F/2–3"
            var cross = near.Where(x => Math.Abs(x.Dir.Dot(a.Dir)) < 0.5).Select(x =>
            {
                var g = p.Grids.First(q => q.Name == x.Name);
                return (x.Name, T: (g.A - at).Dot(a.Dir) - (g.A - at).Dot(x.Dir) * x.Dir.Dot(a.Dir));
            }).ToList();
            var lo = cross.Where(x => x.T < 0).OrderByDescending(x => x.T).FirstOrDefault();
            var hi = cross.Where(x => x.T > 0).OrderBy(x => x.T).FirstOrDefault();
            if (lo.Name is null || hi.Name is null) return a.Name;
            var pair = new[] { lo.Name, hi.Name }.OrderBy(x => x, NaturalComparer.Instance).ToArray();
            bool num = char.IsDigit(pair[0][0]);
            return num ? $"{a.Name}/{pair[0]}–{pair[1]}" : $"{pair[0]}–{pair[1]}/{a.Name}";
        }
        // shkronja para numrit
        bool aNum = a.Name.Length > 0 && char.IsDigit(a.Name[0]);
        bool bNum = b.Name.Length > 0 && char.IsDigit(b.Name[0]);
        return aNum && !bNum ? $"{b.Name}/{a.Name}" : $"{a.Name}/{b.Name}";
    }

    /// <summary>
    /// Pika larg akseve (p.sh. kafazi i ashensorit): akset që e rrethojnë në çdo drejtim, "B–C/2–3".
    /// </summary>
    public static string? Between(VkProject p, P2 at)
    {
        var fams = new List<(P2 Dir, List<(string Name, double T)> Lines)>();
        foreach (var g in p.Grids)
        {
            var dir = g.B - g.A;
            if (dir.Len < 1) continue;
            var u = dir.Unit;
            var fam = fams.FirstOrDefault(f => Math.Abs(f.Dir.Cross(u)) < 0.05);
            if (fam.Lines is null) { fam = (u, new()); fams.Add(fam); }
            // largësia me shenjë nga aksi, sipas normales së familjes
            fam.Lines.Add((g.Name, (at - g.A).Dot(fam.Dir.Perp)));
        }
        var parts = new List<string>();
        foreach (var (_, lines) in fams)
        {
            var lo = lines.Where(x => x.T >= 0).OrderBy(x => x.T).FirstOrDefault();
            var hi = lines.Where(x => x.T < 0).OrderByDescending(x => x.T).FirstOrDefault();
            if (lo.Name is null || hi.Name is null) continue;
            var pair = new[] { lo.Name, hi.Name }.OrderBy(x => x, NaturalComparer.Instance).ToArray();
            parts.Add($"{pair[0]}–{pair[1]}");
        }
        if (parts.Count == 0) return null;
        // shkronjat para numrave
        return string.Join("/", parts.OrderBy(x => char.IsDigit(x[0]) ? 1 : 0));
    }

    /// <summary>"A/3, A/4, B/6" – renditur natyrshëm.</summary>
    public static string List(IEnumerable<string> labels) =>
        string.Join(", ", labels.Distinct().OrderBy(x => x, NaturalComparer.Instance));
}

/// <summary>Renditje natyrore: A2 &lt; A10.</summary>
public sealed class NaturalComparer : IComparer<string>
{
    public static readonly NaturalComparer Instance = new();
    public int Compare(string? x, string? y)
    {
        x ??= ""; y ??= "";
        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            if (char.IsDigit(x[i]) && char.IsDigit(y[j]))
            {
                int si = i, sj = j;
                while (i < x.Length && char.IsDigit(x[i])) i++;
                while (j < y.Length && char.IsDigit(y[j])) j++;
                var c = long.Parse(x[si..i]).CompareTo(long.Parse(y[sj..j]));
                if (c != 0) return c;
            }
            else
            {
                var c = char.ToUpperInvariant(x[i]).CompareTo(char.ToUpperInvariant(y[j]));
                if (c != 0) return c;
                i++; j++;
            }
        }
        return (x.Length - i).CompareTo(y.Length - j);
    }
}
