using Vk.Core;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Vk.Preview;

// Përdorimi:
//   vk-preview demo [--kate N] <dalja>            projekt prove → fletë SVG + vk_cad.json
//   vk-preview muret [--kate N] [--ashensore 2 [--ndare]] <dalja>   projekt prove i mureve (dy ashensorë: kafaz i dyfishtë / dy kafaze)
//   vk-preview modelet <dalja>                    të gjitha modelet e kolonave (rreth, L, T, reduktime, kapitele)
//   vk-preview muret <dalja>                      kafazi i ashensorit, muret sizmike dhe muret e bazamentit
//   vk-preview <vk_cad.json> [--midas <raw>] <dalja>
//   vk-preview --midas <raw> <dalja>
var argv = args.ToList();
if (argv.Count == 0 || argv.Contains("-h") || argv.Contains("--help"))
{
    Console.WriteLine("vk-preview demo <dalja> | vk-preview [vk_cad.json] [--midas <dosja raw>] <dalja>");
    return 1;
}
string? midas = null;
int fx = argv.IndexOf("--format"); if (fx >= 0) argv.RemoveRange(fx, 2);
int floors = 0;
int kx = argv.IndexOf("--kate"); if (kx >= 0) { floors = int.Parse(argv[kx + 1]); argv.RemoveRange(kx, 2); }
int lifts = 1;
int lx = argv.IndexOf("--ashensore"); if (lx >= 0) { lifts = int.Parse(argv[lx + 1]); argv.RemoveRange(lx, 2); }
bool apart = argv.Remove("--ndare");
int mi = argv.IndexOf("--midas");
if (mi >= 0) { midas = argv[mi + 1]; argv.RemoveRange(mi, 2); }
string outDir = argv[^1];
Directory.CreateDirectory(outDir);
var log = new List<string>();
var rules = Urim.Default;

VkProject p;
if (argv.Count >= 2 && argv[0] == "demo") p = floors > 0 ? Demo.Build(floors) : Demo.Build();
else if (argv.Count >= 2 && argv[0] == "modelet") p = floors > 0 ? Demo.Models(floors) : Demo.Models();
else if (argv.Count >= 2 && argv[0] == "muret") p = floors > 0 ? Demo.Walls(floors, lifts, apart) : Demo.Walls(lifts: lifts, apart: apart);
else p = Pipeline.Load(argv.Count >= 2 ? argv[0] : null, midas, log);

if (File.Exists(Path.Combine(outDir, "vk_rregullat.json"))) rules = Urim.LoadOrDefault(Path.Combine(outDir, "vk_rregullat.json"));
var manual = ManualFile.Load(Path.Combine(outDir, "vk_manual.json"));
Pipeline.Detail(p, rules, log, manual);
VkJson.Save(p, Path.Combine(outDir, "vk_cad.json"));
var checks = Pipeline.Check(p, rules, log);
File.WriteAllText(Path.Combine(outDir, "kontrolli.txt"), Vk.Core.Checks.Checker.Report(checks));
File.WriteAllText(Path.Combine(outDir, "kontrolli.csv"), Vk.Core.Checks.Checker.Csv(checks));
var cuts = Pipeline.CutPlans(p, rules, log);
File.WriteAllText(Path.Combine(outDir, "prerja.txt"), Vk.Core.Schedule.Cutting.Report(cuts));
var opt = new Vk.Core.Drawing.SheetOptions();
int fi = Array.IndexOf(args, "--format");
if (fi >= 0) opt.Format = args[fi + 1];
var sheets = argv[0] == "muret" ? new List<Vk.Core.Drawing.Sheet>() : Pipeline.ColumnSheets(p, rules, log, 1, opt);
sheets.AddRange(Pipeline.WallSheets(p, rules, log));
sheets.Add(Pipeline.CuttingSheet(cuts));
foreach (var s in sheets)
{
    var d = s.Build(p.Info);
    File.WriteAllText(Path.Combine(outDir, s.Code + ".svg"), Svg.Render(d, s.Format.W, s.Format.H));
}
foreach (var l in log) Console.WriteLine(l);
Console.WriteLine($"OK: {sheets.Count} fletë në {Path.GetFullPath(outDir)}");
return 0;
