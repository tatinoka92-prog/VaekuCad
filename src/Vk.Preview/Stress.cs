using Vk.Core.Checks;
using System.Diagnostics;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;

namespace Vk.Preview;

/// <summary>
/// Prova para testit real: çdo model demo, i rrotulluar dhe i zhvendosur si një projekt i vërtetë nga Revit-i
/// (kënd i çfarëdoshëm, koordinata larg origjinës), kalon nëpër JSON (si vk_cad.json, pikat në 0.001 mm si eksporti)
/// dhe nëpër të gjitha fletët. Rezultati krahasohet me modelin e pazhvendosur: numri i hekurave dhe i fletëve duhet të jetë i njëjtë.
/// Shkruan prova.txt me gabimet (vendi i parë në kod) dhe kohët.
/// </summary>
static class Stress
{
    public static int Run(string outDir, bool quick)
    {
        var demos = new (string Name, Func<VkProject> Make)[]
        {
            ("demo", () => Demo.Build()), ("modelet", () => Demo.Models()), ("muret", () => Demo.Walls()),
            ("muret2", () => Demo.Walls(lifts: 2, apart: true)), ("radieri", () => Demo.Raft()), ("pilotat", () => Demo.Piles()),
            ("themelet", () => Demo.Footings()), ("trathemeli", () => Demo.GroundBeams()), ("trare", () => Demo.Beams()), ("gjate", () => Demo.LongBeam()),
            ("planet", () => Demo.Plans()), ("soletat", () => Demo.SlabCases()), ("travetat", () => Demo.Joists()),
            ("organike", () => Demo.PlansOrganic()), ("krahu", () => Demo.Wing()), ("murkolona", () => Demo.WallColumns()), ("harku", () => Demo.RampLoop()), ("oborri", () => Demo.SunkenYard()), ("shkallët", () => Demo.StairTypes()),
            ("trarët në kuota", () => Demo.BeamLevels()),
            ("mbi tra", () => Demo.PlantedOnBeams()),
        };
        var moves = quick
            ? new (string Name, double Deg, double Dx, double Dy)[] { ("0", 0, 0, 0), ("r23+larg", 23, 4.4e6, 4.6e6) }
            : new (string Name, double Deg, double Dx, double Dy)[]
              { ("0", 0, 0, 0), ("r90", 90, 0, 0), ("r23", 23, 0, 0), ("larg", 0, 4.4e6, 4.6e6), ("r-37+larg", -37, 1.2e7, -3.5e6) };
        var rules = Urim.Default;
        var report = new List<string>();
        int fails = 0, runs = 0, diffs = 0;
        string baseCounts = "";
        foreach (var (name, make) in demos)
            foreach (var mv in moves)
            {
                runs++;
                var tag = $"{name}/{mv.Name}";
                var sw = Stopwatch.StartNew();
                VkProject p;
                try
                {
                    p = make();
                    ModelFrame.Move(p, mv.Deg * Math.PI / 180, new P2(mv.Dx, mv.Dy));
                    var path = Path.Combine(outDir, "prova_vk_cad.json");
                    VkJson.Save(p, path);
                    p = Pipeline.Load(path, null, new List<string>());
                }
                catch (Exception ex) { fails++; report.Add($"✗ {tag} ngarkimi: {Where(ex)}"); continue; }
                var log = new List<string>();
                var st = SelfTest.Run(p, rules, log, (sh, d) => Svg.Render(d, sh.Format.W, sh.Format.H));
                foreach (var e in st.Where(x => !x.Ok)) { fails++; report.Add($"✗ {tag} {e.Stage}: {e.Error}"); }
                var stages = st.Where(x => x.Ok).Select(x => $"{x.Stage} {x.Count} ({x.Ms} ms)").ToList();
                var counts = SelfTest.Counts(st);
                if (mv.Name == "0") baseCounts = counts;
                else if (counts != baseCounts) { diffs++; report.Add($"≠ {tag}: {counts}\n   0: {baseCounts}"); }
                report.Add($"  {tag} {sw.ElapsedMilliseconds} ms: {string.Join(" · ", stages)}");
            }
        report.Insert(0, $"PROVA: {runs} raste, {fails} gabime, {diffs} ndryshime nga modeli i pazhvendosur");
        File.WriteAllLines(Path.Combine(outDir, "prova.txt"), report);
        foreach (var l in report) Console.WriteLine(l);
        return fails == 0 ? 0 : 2;
    }

    static string Where(Exception ex) => SelfTest.Where(ex);
}
