using System.Diagnostics;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Checks;

/// <summary>Rezultati i një faze të vetëprovës: sa elemente/fletë doli, sa zgjati dhe gabimi (nëse pati).</summary>
public sealed record StageResult(string Stage, int Count, long Ms, string? Error)
{
    public bool Ok => Error is null;
    public override string ToString() => Ok ? $"{Stage,-9} {Count,5}   ({Ms} ms)" : $"{Stage,-9}  GABIM: {Error}";
}

/// <summary>
/// Vetëprova e pluginit mbi një projekt (VKPROVA në AutoCAD, "prova" në Vk.Preview): kalon nëpër të gjitha fazat –
/// armimi, kontrolli, fletët K-K … K-PR – pa vizatuar asgjë në AutoCAD, dhe për çdo fazë jep numrin ose gabimin
/// e saktë (klasa, mesazhi, vendi në kod). Një fletë që dështon raportohet me kodin e saj dhe të tjerat vazhdojnë.
/// </summary>
public static class SelfTest
{
    public static List<StageResult> Run(VkProject p, Urim rules, List<string> log, Action<Sheet, Drawing.Drawing>? render = null)
    {
        var res = new List<StageResult>();
        bool Stage(string st, Func<int> f)
        {
            var t = Stopwatch.StartNew();
            try { res.Add(new(st, f(), t.ElapsedMilliseconds, null)); return true; }
            catch (Exception ex) { res.Add(new(st, 0, t.ElapsedMilliseconds, Where(ex))); return false; }
        }
        int Build(string st, List<Sheet> sh)
        {
            foreach (var s in sh)
            {
                try
                {
                    var d = s.Build(p.Info);
                    render?.Invoke(s, d);
                }
                catch (Exception ex) { res.Add(new($"{st} {s.Code}", 0, 0, Where(ex))); }
            }
            return sh.Count;
        }
        if (!Stage("armimi", () => { Pipeline.Detail(p, rules, log); return p.Elements.Sum(e => e.Rebar.Count); })) return res;
        Stage("kontrolli", () => Pipeline.Check(p, rules, log).Count);
        Stage("K-K", () => Build("K-K", Pipeline.ColumnSheets(p, rules, log)));
        Stage("K-M", () => Build("K-M", Pipeline.WallSheets(p, rules, log)));
        Stage("K-B", () => Build("K-B", Pipeline.BeamSheets(p, rules, log)));
        Stage("K-SP", () => Build("K-SP", Pipeline.PlanSheets(p, rules, log)));
        Stage("K-KP", () => Build("K-KP", Pipeline.SettingOutSheets(p, rules, log)));
        Stage("K-S/K-TH", () => Build("K-S", Pipeline.SlabSheets(p, rules, log)));
        Stage("K-SH", () => Build("K-SH", Pipeline.StairSheets(p, rules, log)));
        Stage("K-RA", () => Build("K-RA", Pipeline.RampSheets(p, rules, log)));
        Stage("K-PI", () => Build("K-PI", Pipeline.PoolSheets(p, rules, log)));
        Stage("K-ST", () => Build("K-ST", Pipeline.JoistSheets(p, rules, log)));
        Stage("K-PR", () => Build("K-PR", Pipeline.CuttingSheets(p, rules, log, out _)));
        return res;
    }

    /// <summary>
    /// Vetëprova mbi një kopje të projektit (projekti i ngarkuar nuk preket) dhe raporti si tekst: një rresht për çdo
    /// fazë, gabimet me vendin në kod, dhe mesazhet "KUJDES"/"GABIM" të fazave.
    /// </summary>
    public static (string Text, int Errors) Report(VkProject p, Urim rules, string version)
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"vk_prova_{Environment.ProcessId}.json");
        VkProject copy;
        try { VkJson.Save(p, tmp); copy = VkJson.Load(tmp); }
        finally { try { File.Delete(tmp); } catch { } }
        var log = new List<string>();
        var t = Stopwatch.StartNew();
        var st = Run(copy, rules, log);
        var sb = new System.Text.StringBuilder();
        int err = st.Count(x => !x.Ok);
        sb.AppendLine($"VKPROVA · VaekuCad {version} · {DateTime.Now:yyyy-MM-dd HH:mm}");
        sb.AppendLine($"Projekti: {p.Info.Object} [{p.Source}] · kate {p.Levels.Count}, akse {p.Grids.Count}, elemente {p.Elements.Count}");
        if (Math.Abs(p.Info.FrameRotation) > 1e-9 || p.Info.FrameOrigin.Len > 1)
            sb.AppendLine(Num.Inv, $"Plani: rrotullimi {p.Info.FrameRotation:0.###}°, origjina ({p.Info.FrameOrigin.X / 1000:0.###}; {p.Info.FrameOrigin.Y / 1000:0.###}) m");
        foreach (var x in st) sb.AppendLine("  " + x);
        var warn = log.Where(l => l.StartsWith("GABIM") || l.StartsWith("KUJDES") || l.Contains(": GABIM")).Distinct().Take(40).ToList();
        if (warn.Count > 0) { sb.AppendLine("Mesazhet:"); foreach (var w in warn) sb.AppendLine("  " + w); }
        sb.AppendLine(err == 0 ? $"REZULTATI: të gjitha fazat kaluan ({t.ElapsedMilliseconds / 1000.0:0.0} s)."
                               : $"REZULTATI: {err} gabime – dërgoja këtë raport Claude-it.");
        return (sb.ToString(), err);
    }

    /// <summary>Numrat e fazave pa kohët ("armimi 4219 kontrolli 233 K-K 23 …"), për krahasim.</summary>
    public static string Counts(IEnumerable<StageResult> r) =>
        string.Join(" ", r.Where(x => !x.Stage.Contains(' ')).Select(x => x.Ok ? $"{x.Stage} {x.Count}" : $"{x.Stage} ✗"));

    /// <summary>Gabimi me vendin e parë në Vk.Core (skedari:rreshti kur ka simbole).</summary>
    public static string Where(Exception ex)
    {
        var b = ex.GetBaseException();
        var line = (b.StackTrace ?? "").Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.Contains("Vk.Core")) ?? "";
        return $"{b.GetType().Name}: {b.Message} | {line}";
    }
}
