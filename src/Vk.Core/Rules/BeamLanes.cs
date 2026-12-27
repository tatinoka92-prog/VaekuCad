namespace Vk.Core.Rules;

/// <summary>
/// Vendet anash të shufrave dhe të këmbëve të stafave në prerjen e traut. Stafat e jashtme dhe të brendshme mbajnë shufra: në çdo kënd të
/// tyre ka një shufër (EC2 8.5(1)). Shufrat e tjera ndahen njëtrajtësisht dhe simetrikisht në boshllëqet që mbeten.
/// </summary>
public static class BeamLanes
{
    /// <summary>Gjysma e largësisë mes shufrave të cepit: b/2 − c − Øst − Ø/2.</summary>
    public static double Half(double b, double cover, double dst, double d) => b / 2 - cover - dst - d / 2;

    /// <summary>n vende të baraslarguara nga −w te w; një i vetëm në mes.</summary>
    public static List<double> Even(double w, int n) => n <= 1 ? new() { 0 } : Enumerable.Range(0, n).Select(i => -w + 2 * w * i / (n - 1)).ToList();

    /// <summary>Sa shufra Ød nxë boshllëku i gjerë <paramref name="wide"/> (nga boshti në bosht) mes dy shufrave Ø<paramref name="dAt"/>, me hapësirë të lirë.</summary>
    public static int Room(double wide, double dAt, double d, double clear)
    {
        double free = Math.Max(Math.Max(d, dAt), clear); int n = 0;
        while (wide - dAt - (n + 1) * d >= (n + 2) * free - 0.5) n++;
        return n;
    }

    /// <summary>
    /// Ndan n shufra në boshllëqet mes atyre që janë aty (<paramref name="at"/>, e renditur), simetrikisht dhe me hapësirën më të madhe sa më të
    /// vogël. Kur n është tek dhe në mes ka shufër, një mbetet pa vend. Kthen sa merr çdo boshllëk.
    /// </summary>
    public static int[] Share(IReadOnlyList<double> at, IReadOnlyList<int> room, int n)
    {
        int g = at.Count - 1; var best = new int[Math.Max(0, g)]; if (g < 1 || n < 1) return best;
        double Wide(int i, int k) => (at[i + 1] - at[i]) / (k + 1);
        (int, double, double) Worth(int[] k) { var w = Enumerable.Range(0, g).Select(i => Wide(i, k[i])).ToList(); return (-k.Sum(), Math.Round(w.Max(), 1), Math.Round(w.Max() - w.Min(), 1)); }
        var worth = Worth(best); int mid = g % 2 == 1 ? g / 2 : -1;
        for (int m = 0; m <= (mid < 0 ? 0 : Math.Min(n, room[mid])); m++)
        {
            var k = new int[g]; if (mid >= 0) k[mid] = m;
            for (int pairs = (n - m) / 2; pairs > 0; pairs--)
            {
                int i = Enumerable.Range(0, g / 2).Where(i => k[i] < Math.Min(room[i], room[g - 1 - i])).OrderByDescending(i => Math.Round(Wide(i, k[i]), 1)).ThenByDescending(i => i).DefaultIfEmpty(-1).First();
                if (i < 0) break; k[i]++; k[g - 1 - i]++;
            }
            var v = Worth(k); if (v.CompareTo(worth) < 0) { worth = v; best = k; }
        }
        return best;
    }

    /// <summary>Vendet e reja sipas <see cref="Share"/>: në çdo boshllëk të baraslarguara.</summary>
    public static List<double> Between(IReadOnlyList<double> at, IReadOnlyList<int> k) =>
        k.SelectMany((n, g) => Enumerable.Range(1, n).Select(j => at[g] + (at[g + 1] - at[g]) * j / (n + 1))).ToList();

    /// <summary>
    /// Rreshti i parë i n shufrave: një në çdo kënd stafe (<paramref name="corners"/> vende të baraslarguara), të tjerat mes tyre. Me dy kënde, ose
    /// me më pak shufra se kënde (me dorë), të gjitha të baraslarguara.
    /// </summary>
    public static List<double> Row(double w, double d, int n, int corners, double clear)
    {
        if (corners <= 2 || n <= corners) return Even(w, n);
        var at = Even(w, corners); var room = Enumerable.Range(0, corners - 1).Select(i => Room(at[i + 1] - at[i], d, d, clear)).ToArray();
        var k = Share(at, room, n - corners); return k.Sum() < n - corners ? Even(w, n) : at.Concat(Between(at, k)).OrderBy(v => v).ToList();
    }

    /// <summary>
    /// Rreshti me më pak shufra kryesore se kënde: kryesoret te këndet, sa më të baraslarguara dhe gjithmonë në të dy cepat (n tek: një në
    /// mes), montimi te këndet që mbeten.
    /// </summary>
    public static (List<double> Main, List<double> Fit) Mixed(double w, int n, int corners)
    {
        var at = Even(w, Math.Max(corners, 2)); int m = n - n % 2, half = at.Count / 2; if (corners <= 2 || m >= corners) return (Even(w, n), new());
        var pick = new HashSet<int>();
        for (int j = 0; j < m / 2; j++) { int i = Math.Min(half - 1, (int)Math.Round((at.Count - 1.0) * j / (m - 1))); while (!pick.Add(i)) i--; pick.Add(at.Count - 1 - i); }
        foreach (int i in pick.ToList()) pick.Add(at.Count - 1 - i);
        var main = at.Where((_, i) => pick.Contains(i)).ToList(); if (n % 2 == 1) main.Insert(main.Count / 2, 0);
        return (main, at.Where((_, i) => !pick.Contains(i)).ToList());
    }

    /// <summary>Sa shufra nxë rreshti i parë kur në çdo kënd stafe ka një.</summary>
    public static int Most(double w, double d, int corners, double clear) =>
        corners <= 2 ? Math.Max(2, Room(2 * w, d, d, clear) + 2) : corners + (corners - 1) * Room(2 * w / (corners - 1), d, d, clear);

    /// <summary>Këmbët e stafave me n kënde: e jashtme nga cepi në cep, pastaj të brendshme që kapin nga dy shufra fqinje; këmba kalon nga jashtë shufrës.</summary>
    public static List<(double A, double B)> Loops(double b, double cover, double dst, double d, int n)
    {
        double wo = b / 2 - cover - dst / 2, e = (d + dst) / 2; var at = Even(wo - e, n); var res = new List<(double, double)> { (-wo, wo) };
        for (int i = 1; i + 2 < n; i += 2) res.Add((at[i] - e, at[i + 1] + e));
        return res;
    }

    /// <summary>Hapësira më e vogël mes këmbëve të <see cref="Loops"/>: nga e jashtmja te e brendshmja, ose mes dy stafave të brendshme fqinje.</summary>
    public static double LegMin(double b, double cover, double dst, double d, int n) => (b - 2 * cover - 2 * dst - d) / Math.Max(1, n - 1) - (n > 4 ? d + dst : 0);

    /// <summary>Hapësira më e madhe mes këmbëve të <see cref="Loops"/>: ajo brenda një stafe të brendshme.</summary>
    public static double LegGap(double b, double cover, double dst, double d, int n) => (b - 2 * cover - 2 * dst - d) / Math.Max(1, n - 1) + (n > 2 ? d + dst : 0);
}
