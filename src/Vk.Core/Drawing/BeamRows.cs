using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Një rresht i pamjes së traut në fletë: blloku i tij, marka, numri i rreshtit (<paramref name="No"/> nga <paramref name="Of"/>) dhe akset e
/// brendshme ku mund të pritet. <paramref name="X0"/> është vendi i fillimit <paramref name="S0"/> në fletë (mm letre, vendi i programit).
/// </summary>
public sealed record BeamRow(string Block, string Mark, int No, int Of, double X0, double Y0, double Y1, IReadOnlyList<double> Joints, double S0, int Scale)
{
    public double XOf(double s) => X0 + (s - S0) / Scale;
}

/// <summary>
/// "Prit" dhe "Bashko" te fleta e trarëve: pamja e traut ndahet te aksi i zgjedhur dhe pjesa tjetër vazhdon në rreshtin poshtë, ose dy
/// rreshta fqinjë bëhen një. Trau dhe armimi i tij nuk preken; ndarja ruhet te <see cref="SheetOptions.BeamCuts"/>.
/// </summary>
public static class BeamRows
{
    static BeamLine? LineOf(VkProject p, string mark) => Beams.Group(Beams.Lines(p)).FirstOrDefault(g => g.Mark.Equals(mark, StringComparison.OrdinalIgnoreCase))?.Rep;

    static List<double> Now(BeamLine ln, Urim r, SheetOptions opt, string mark) => BeamSheet.Rows(ln, r.BeamRowSpans, opt.CutsFor(mark)).Skip(1).Select(x => x.S0).ToList();

    /// <summary>Pret pamjen e traut te aksi më i afërt me <paramref name="s"/> (mm nga fillimi i traut). Kthen arsyen kur nuk pritet.</summary>
    public static string? Cut(VkProject p, Urim r, SheetOptions opt, string mark, double s, string? sheetKey = null)
    {
        if (LineOf(p, mark) is not { } ln) return $"Trau {mark} nuk gjendet.";
        var now = Now(ln, r, opt, mark);
        var free = BeamSheet.Joints(ln).Where(j => now.All(c => Math.Abs(c - j) > 1)).ToList();
        if (free.Count == 0) return ln.Spans.Count < 2 ? $"{mark} ka vetëm një hapësirë: nuk ka aks ku të pritet." : $"{mark} është i prerë te çdo aks.";
        double at = free.MinBy(j => Math.Abs(j - s)); int row = now.Count(c => c < at) + 1;
        now.Add(at);
        Renumber(opt, sheetKey, mark, k => k > row ? k + 1 : k);
        opt.SetCuts(mark, now.OrderBy(x => x).Select(x => Math.Round(x, 1)));
        return null;
    }

    /// <summary>
    /// Bashkon rreshtat e zgjedhur (çdo rresht ndërmjet të parit dhe të fundit); me një të vetëm bashkohet me rreshtin poshtë tij, ose me atë
    /// sipër kur është i fundit. Kthen arsyen kur nuk bashkohen.
    /// </summary>
    public static string? Join(VkProject p, Urim r, SheetOptions opt, IReadOnlyList<BeamRow> rows, string? sheetKey = null)
    {
        if (rows.Count == 0) return "Zgjidh rreshtat e traut që do të bashkohen (Ctrl+klik).";
        string mark = rows[0].Mark;
        if (rows.Any(x => !x.Mark.Equals(mark, StringComparison.OrdinalIgnoreCase)))
            return $"Bashkohen vetëm rreshtat e të njëjtit tra; {string.Join(" dhe ", rows.Select(x => x.Mark).Distinct().Take(3))} janë trarë më vete.";
        if (LineOf(p, mark) is not { } ln) return $"Trau {mark} nuk gjendet.";
        var now = Now(ln, r, opt, mark);
        if (now.Count == 0) return $"{mark} është tashmë në një rresht.";
        int a = rows.Min(x => x.No), b = rows.Max(x => x.No);
        if (a == b) { if (b <= now.Count) b++; else a--; }
        // rreshti k nis te prerja k − 2 (rreshti i parë nis te fillimi i traut)
        now = now.Where((_, i) => i + 2 <= a || i + 2 > b).ToList();
        opt.SetCuts(mark, now.Select(x => Math.Round(x, 1)));
        Renumber(opt, sheetKey, mark, k => k <= a ? k : k <= b ? 0 : k - (b - a));
        return null;
    }

    /// <summary>Zhvendosjet dhe fshirjet me dorë ndjekin rreshtin e tyre kur numrat ndryshojnë; 0 = rreshti nuk ekziston më.</summary>
    static void Renumber(SheetOptions opt, string? sheetKey, string mark, Func<int, int> to)
    {
        if (sheetKey is null) return;
        string pre = $"tra-{mark}-";
        int? No(string k) => k.StartsWith(pre, StringComparison.OrdinalIgnoreCase) && int.TryParse(k[pre.Length..], out int n) ? n : null;
        if (opt.MovesFor(sheetKey) is { } m)
        {
            var own = m.Where(kv => No(kv.Key) is not null).ToList();
            foreach (var kv in own) m.Remove(kv.Key);
            foreach (var kv in own) if (to(No(kv.Key)!.Value) is > 0 and var n) m[pre + n] = kv.Value;
            if (m.Count == 0) opt.Moves.Remove(opt.Moves.First(kv => ReferenceEquals(kv.Value, m)).Key);
        }
        if (opt.HiddenFor(sheetKey) is { } h)
        {
            var own = h.Where(k => No(k) is not null).ToList();
            h.RemoveAll(own.Contains);
            foreach (var k in own) if (to(No(k)!.Value) is > 0 and var n) h.Add(pre + n);
            if (h.Count == 0) opt.Hidden.Remove(opt.Hidden.First(kv => ReferenceEquals(kv.Value, h)).Key);
        }
    }
}
