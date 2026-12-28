using System.Text;
using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Schedule;

/// <summary>Një copë që duhet prerë: emri i pozicionit (K1-③), gjatësia dhe sasia.</summary>
public sealed record CutPiece(string Label, double Dia, double Length, int Qty, bool Coil = false);

/// <summary>Një skemë prerjeje e një shufre 12 m, e përsëritur Reps herë.</summary>
public sealed class CutPattern
{
    public List<(CutPiece Piece, int N)> Parts { get; } = new();
    public int Reps { get; set; }
    public double Used => Parts.Sum(p => p.Piece.Length * p.N);
    public string Text => string.Join(" + ", Parts.Select(p => p.N > 1 ? $"{p.N}×{p.Piece.Length / 1000:0.00}" : $"{p.Piece.Length / 1000:0.00}"));
}

/// <summary>Plani i prerjes për një diametër.</summary>
public sealed class CutPlan
{
    public double Dia { get; init; }
    public double Stock { get; init; }
    public List<CutPattern> Patterns { get; } = new();
    /// <summary>Spiralet: priten nga rrotulla (jo nga shufrat 12 m), jashtë optimizimit.</summary>
    public List<CutPiece> Coil { get; } = new();
    public double CoilM => Coil.Sum(c => c.Length * c.Qty) / 1000;
    public double CoilKg => CoilM * Urim.KgPerM(Dia);
    /// <summary>Copa më të gjata se shufra e tregut (duhen ndarë me mbivendosje).</summary>
    public List<CutPiece> TooLong { get; } = new();
    public int Bars => Patterns.Sum(p => p.Reps);
    public double NeedM => Patterns.Sum(p => p.Used * p.Reps) / 1000;
    public double BoughtM => Bars * Stock / 1000;
    public double WasteM => BoughtM - NeedM;
    public double WastePct => BoughtM > 0 ? 100 * WasteM / BoughtM : 0;
    /// <summary>Mbetjet ≥ pragu (të përdorshme për copa të tjera), m.</summary>
    public double ReusableM(double min) => Patterns.Where(p => Stock - p.Used >= min).Sum(p => (Stock - p.Used) * p.Reps) / 1000;
    public double BoughtKg => BoughtM * Urim.KgPerM(Dia);
    public double WasteKg => WasteM * Urim.KgPerM(Dia);
    /// <summary>Firo e vërtetë: vetëm mbetjet më të shkurtra se pragu (m).</summary>
    public double ScrapM(double min) => WasteM - ReusableM(min);
    public double ScrapPct(double min) => BoughtM > 0 ? 100 * ScrapM(min) / BoughtM : 0;
}

/// <summary>
/// Optimizimi i prerjes nga shufrat e tregut (12 m): për çdo Ø zgjidhet përsëritur skema që
/// shfrytëzon më mirë shufrën (knapsack i kufizuar në cm), deri sa të priten të gjitha copat
/// (procedura heuristike sekuenciale). Jep numrin e shufrave 12 m dhe firon.
/// </summary>
public static class Cutting
{
    public static List<CutPlan> Optimize(IEnumerable<CutPiece> pieces, double stock = 12000)
    {
        var res = new List<CutPlan>();
        foreach (var g in pieces.Where(p => p.Qty > 0).GroupBy(p => p.Dia).OrderByDescending(g => g.Key))
        {
            var plan = new CutPlan { Dia = g.Key, Stock = stock };
            plan.Coil.AddRange(g.Where(p => p.Coil));
            // bashko copat me të njëjtën gjatësi (cm) – etiketat ruhen
            var items = g.Where(p => !p.Coil).GroupBy(p => (int)Math.Ceiling(p.Length / 10 - 1e-9))
                         .Select(x => new CutPiece(string.Join(", ", x.Select(y => y.Label).Distinct()), g.Key, x.Key * 10, x.Sum(y => y.Qty)))
                         .OrderByDescending(x => x.Length).ToList();
            foreach (var t in items.Where(x => x.Length > stock)) plan.TooLong.Add(t);
            items = items.Where(x => x.Length <= stock).ToList();
            var left = items.Select(x => x.Qty).ToArray();
            int cap = (int)Math.Floor(stock / 10 + 1e-9);
            var len = items.Select(x => (int)(x.Length / 10)).ToArray();
            while (left.Any(x => x > 0))
            {
                var take = Knapsack(len, left, cap);
                if (take.Sum() == 0) break;
                int reps = int.MaxValue;
                for (int i = 0; i < take.Length; i++) if (take[i] > 0) reps = Math.Min(reps, left[i] / take[i]);
                var pat = new CutPattern { Reps = reps };
                for (int i = 0; i < take.Length; i++)
                    if (take[i] > 0) { pat.Parts.Add((items[i], take[i])); left[i] -= take[i] * reps; }
                plan.Patterns.Add(pat);
            }
            // skemat e njëjta bashkohen
            res.Add(Merge(plan));
        }
        return res;
    }

    static CutPlan Merge(CutPlan p)
    {
        var m = new CutPlan { Dia = p.Dia, Stock = p.Stock };
        m.TooLong.AddRange(p.TooLong);
        m.Coil.AddRange(p.Coil);
        foreach (var g in p.Patterns.GroupBy(x => string.Join("|", x.Parts.Select(y => $"{y.Piece.Length}:{y.N}"))))
        {
            var first = g.First();
            var c = new CutPattern { Reps = g.Sum(x => x.Reps) };
            c.Parts.AddRange(first.Parts);
            m.Patterns.Add(c);
        }
        return m;
    }

    /// <summary>Knapsack i kufizuar: maksimizon gjatësinë e prerë në një shufër (njësi cm).</summary>
    static int[] Knapsack(int[] len, int[] left, int cap)
    {
        int n = len.Length;
        var best = new int[cap + 1];
        var from = new int[n + 1, cap + 1];          // sasia e artikullit i në zgjidhjen me kapacitet c
        var dp = new int[n + 1, cap + 1];
        for (int i = 1; i <= n; i++)
        {
            int l = len[i - 1], kmax = Math.Min(left[i - 1], l > 0 ? cap / l : 0);
            for (int c = 0; c <= cap; c++)
            {
                int bv = dp[i - 1, c], bk = 0;
                for (int k = 1; k <= kmax && k * l <= c; k++)
                {
                    int v = dp[i - 1, c - k * l] + k * l;
                    if (v > bv) { bv = v; bk = k; }
                }
                dp[i, c] = bv; from[i, c] = bk;
            }
        }
        var take = new int[n];
        int cc = cap;
        for (int i = n; i >= 1; i--) { int k = from[i, cc]; take[i - 1] = k; cc -= k * len[i - 1]; }
        return take;
    }

    /// <summary>Copat e kolonave: çdo pozicion × sasia në element × numri i kolonave të grupit.</summary>
    public static List<CutPiece> PiecesOf(IEnumerable<ColumnGroup> groups) =>
        groups.SelectMany(g => g.Positions.Select(p => new CutPiece($"{g.Mark}-{p.Nr}", p.Dia, p.Length, p.PerElement * g.Count, p.Shape == "spirale"))).ToList();

    public static string Report(List<CutPlan> plans, double reusableMin = 1000)
    {
        var sb = new StringBuilder();
        sb.AppendLine("PLANI I PRERJES SË HEKURIT (shufra 12 m)");
        foreach (var p in plans)
        {
            sb.AppendLine(Num.Inv, $"\nØ{p.Dia:0}: {p.Bars} shufra 12 m ({p.BoughtKg:0} kg) – nevojë {p.NeedM:0.0} m; mbetje {p.WasteM:0.0} m, " +
                          $"nga të cilat të përdorshme (≥{reusableMin / 1000:0.#} m) {p.ReusableM(reusableMin):0.0} m; firo e vërtetë {p.ScrapM(reusableMin):0.0} m = {p.ScrapPct(reusableMin):0.0}%");
            foreach (var t in p.Patterns.OrderByDescending(x => x.Reps))
                sb.AppendLine(Num.Inv, $"   {t.Reps,4} ×  {t.Text,-44} mbetje {(p.Stock - t.Used) / 1000:0.00} m   [{string.Join("; ", t.Parts.Select(x => x.Piece.Label).Distinct())}]");
            foreach (var t in p.TooLong) sb.AppendLine(Num.Inv, $"   ! {t.Label} L={t.Length / 1000:0.00} m > 12 m – ndaje me mbivendosje");
            if (p.Coil.Count > 0)
            {
                sb.AppendLine(Num.Inv, $"   Spirale nga rrotulla Ø{p.Dia:0}: {p.CoilM:0.0} m ({p.CoilKg:0} kg) – jashtë shufrave 12 m");
                foreach (var c in p.Coil) sb.AppendLine(Num.Inv, $"      {c.Qty,4} × {c.Length / 1000:0.00} m   [{c.Label}]");
            }
        }
        double kg = plans.Sum(p => p.BoughtKg), skg = plans.Sum(p => p.ScrapM(reusableMin) * Urim.KgPerM(p.Dia)),
               rkg = plans.Sum(p => p.ReusableM(reusableMin) * Urim.KgPerM(p.Dia));
        sb.AppendLine(Num.Inv, $"\nGJITHSEJ: {plans.Sum(p => p.Bars)} shufra, {kg:0} kg të blera; mbetje të përdorshme {rkg:0} kg; firo e vërtetë {skg:0} kg ({(kg > 0 ? 100 * skg / kg : 0):0.0}%).");
        if (plans.Any(p => p.Coil.Count > 0))
            sb.AppendLine(Num.Inv, $"SPIRALE nga rrotulla: {plans.Sum(p => p.CoilM):0.0} m, {plans.Sum(p => p.CoilKg):0} kg.");
        return sb.ToString();
    }
}
