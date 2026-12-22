using Vk.Core;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Vk.Preview;

// Përdorimi:
//   vk-preview demo [--kate N] <dalja>            projekt prove → fletë SVG + vk_cad.json
//   vk-preview muret [--kate N] [--ashensore 2 [--ndare]] <dalja>   projekt prove i mureve (dy ashensorë: kafaz i dyfishtë / dy kafaze)
//   vk-preview modelet <dalja>                    të gjitha modelet e kolonave (rreth, L, T, reduktime, kapitele)
//   vk-preview planet <dalja>                     planet e strukturave K-SP (bodrum, rampë, pishinë, shkallë, kuota të ndryshme, traveta, plan TIP)
//   vk-preview organike <dalja>                   plan organik: akse radiale me grade, akse harkore, skaj i lirë, kafaz i rrotulluar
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
bool beamInfo = argv.Remove("--trare-info");
bool longBeam = argv.Remove("--gjate");
int mi = argv.IndexOf("--midas");
if (mi >= 0) { midas = argv[mi + 1]; argv.RemoveRange(mi, 2); }
string outDir = argv[^1];
Directory.CreateDirectory(outDir);
var log = new List<string>();
var rules = Urim.Default;

VkProject p;
if (argv.Count >= 2 && argv[0] == "demo") p = floors > 0 ? Demo.Build(floors) : Demo.Build();
else if (argv.Count >= 2 && argv[0] == "modelet") p = floors > 0 ? Demo.Models(floors) : Demo.Models();
else if (argv.Count >= 2 && argv[0] == "trare" && longBeam) p = Demo.LongBeam(12, floors > 0 ? floors : 1);
else if (argv.Count >= 2 && argv[0] == "trare") p = floors > 0 ? Demo.Beams(floors) : Demo.Beams();
else if (argv.Count >= 2 && argv[0] == "planet") p = Demo.Plans();
else if (argv.Count >= 2 && argv[0] == "organike") p = Demo.PlansOrganic();
else if (argv.Count >= 2 && argv[0] == "muret") p = floors > 0 ? Demo.Walls(floors, lifts, apart) : Demo.Walls(lifts: lifts, apart: apart);
else p = Pipeline.Load(argv.Count >= 2 ? argv[0] : null, midas, log);

if (File.Exists(Path.Combine(outDir, "vk_rregullat.json"))) rules = Urim.LoadOrDefault(Path.Combine(outDir, "vk_rregullat.json"));
var manual = ManualFile.Load(Path.Combine(outDir, "vk_manual.json"));
Pipeline.Detail(p, rules, log, manual);
VkJson.Save(p, Path.Combine(outDir, "vk_cad.json"));
if (beamInfo)
{
    var sb = new System.Text.StringBuilder();
    foreach (var ln in Vk.Core.Analysis.Beams.Lines(p))
    {
        sb.AppendLine($"== {ln.Id} {ln.Where} {ln.Level} S0={ln.S0:0} S1={ln.S1:0}");
        foreach (var x in ln.Supports) sb.AppendLine($"   sup {x.Kind} S={x.S:0} W={x.W:0} {x.Grid}");
        foreach (var x in ln.Spans) sb.AppendLine($"   span {x.I} {x.B:0}x{x.H:0} L={x.L:0} Ln={x.Ln:0} req top {x.Req.TopI:0}/{x.Req.TopM:0}/{x.Req.TopJ:0} bot {x.Req.BotI:0}/{x.Req.BotM:0}/{x.Req.BotJ:0} V {x.Req.Shear:0}");
        foreach (var x in Vk.Core.Analysis.Beams.Ordered(ln))
            sb.AppendLine($"   {x.Part} {x.Count}Ø{x.Dia} {x.Shape} L={x.BarLength:0} s={x.Curve.Min(q => ln.SOf(q)):0}..{x.Curve.Max(q => ln.SOf(q)):0} z={x.Curve.Average(q => q.Z) - ln.Z:0} v={ln.VOf(x.Curve[0]):0} sp={x.Spacing:0} {x.Comment}");
    }
    File.WriteAllText(Path.Combine(outDir, "trare.txt"), sb.ToString());
}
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
sheets.AddRange(Pipeline.BeamSheets(p, rules, log));
sheets.AddRange(Pipeline.PlanSheets(p, rules, log));
sheets.Add(Pipeline.CuttingSheet(cuts));
foreach (var s in sheets)
{
    var d = s.Build(p.Info);
    File.WriteAllText(Path.Combine(outDir, s.Code + ".svg"), Svg.Render(d, s.Format.W, s.Format.H));
}
foreach (var l in log) Console.WriteLine(l);
Console.WriteLine($"OK: {sheets.Count} fletë në {Path.GetFullPath(outDir)}");
return 0;
