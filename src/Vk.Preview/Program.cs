using Vk.Core;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Vk.Preview;

// Përdorimi:
//   vk-preview demo [--kate N] <dalja>            projekt prove → fletë SVG + vk_cad.json
//   vk-preview muret [--kate N] [--ashensore 2 [--ndare]] <dalja>   projekt prove i mureve (dy ashensorë: kafaz i dyfishtë / dy kafaze)
//   vk-preview modelet <dalja>                    të gjitha modelet e kolonave (rreth, L, T, reduktime, kapitele)
//   vk-preview planet <dalja>                     planet e strukturave K-SP (bodrum, rampë, pishinë, shkallë, kuota të ndryshme, traveta, plan TIP)
//   vk-preview shkallet <dalja>                   fletët e shkallëve K-SH (shkalla U e demos së planeve)
//   vk-preview rampa <dalja>                      fleta e rampës K-RA (rampa e demos së planeve: mbi radier, mure anësore)
//   vk-preview soletat <dalja>                    soletë pa trarë mbi kolona (PERDHE) dhe soletë transferuese 80 cm (KATI 1)
//   vk-preview organike <dalja>                   plan organik: akse radiale me grade, akse harkore, skaj i lirë, kafaz i rrotulluar
//   vk-preview muret <dalja>                      kafazi i ashensorit, muret sizmike dhe muret e bazamentit
//   vk-preview redaktori <dalja>                  paleta "Armimi live" (kolonë, tra, mur, soletë, themel; auto dhe me dorë)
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
bool trace = argv.Remove("--gjurmo");
int mi = argv.IndexOf("--midas");
if (mi >= 0) { midas = argv[mi + 1]; argv.RemoveRange(mi, 2); }
string outDir = argv[^1];
Directory.CreateDirectory(outDir);
var log = new List<string>();
var rules = Urim.Default;

if (argv.Count >= 2 && argv[0] == "redaktori") return EditorDemo.Run(outDir);

VkProject p;
if (argv.Count >= 2 && argv[0] == "demo") p = floors > 0 ? Demo.Build(floors) : Demo.Build();
else if (argv.Count >= 2 && argv[0] == "modelet") p = floors > 0 ? Demo.Models(floors) : Demo.Models();
else if (argv.Count >= 2 && argv[0] == "trare" && longBeam) p = Demo.LongBeam(12, floors > 0 ? floors : 1);
else if (argv.Count >= 2 && argv[0] == "trare") p = floors > 0 ? Demo.Beams(floors) : Demo.Beams();
else if (argv.Count >= 2 && argv[0] is "planet" or "shkallet" or "rampa" or "pishina") p = Demo.Plans();
else if (argv.Count >= 2 && argv[0] == "organike") p = Demo.PlansOrganic();
else if (argv.Count >= 2 && argv[0] == "soletat") p = Demo.SlabCases();
else if (argv.Count >= 2 && argv[0] == "radieri") p = floors > 0 ? Demo.Raft(floors) : Demo.Raft();
else if (argv.Count >= 2 && argv[0] == "pilotat") p = floors > 0 ? Demo.Piles(floors) : Demo.Piles();
else if (argv.Count >= 2 && argv[0] == "themelet") p = floors > 0 ? Demo.Footings(floors) : Demo.Footings();
else if (argv.Count >= 2 && argv[0] == "muret") p = floors > 0 ? Demo.Walls(floors, lifts, apart) : Demo.Walls(lifts: lifts, apart: apart);
else p = Pipeline.Load(argv.Count >= 2 ? argv[0] : null, midas, log);

if (File.Exists(Path.Combine(outDir, "vk_rregullat.json"))) rules = Urim.LoadOrDefault(Path.Combine(outDir, "vk_rregullat.json"));
var manual = ManualFile.Load(Path.Combine(outDir, "vk_manual.json"));
Pipeline.Detail(p, rules, log, manual);
VkJson.Save(p, Path.Combine(outDir, "vk_cad.json"));
if (argv[0] is "shkallet" or "rampa" or "pishina")
{
    // vetëm fletët e shkallëve K-SH, të rampave K-RA ose të pishinave K-PI
    var sh = argv[0] switch { "shkallet" => Pipeline.StairSheets(p, rules, log), "rampa" => Pipeline.RampSheets(p, rules, log), _ => Pipeline.PoolSheets(p, rules, log) };
    foreach (var s in sh) File.WriteAllText(Path.Combine(outDir, s.Code + ".svg"), Svg.Render(s.Build(p.Info), s.Format.W, s.Format.H));
    foreach (var l in log) Console.WriteLine(l);
    Console.WriteLine($"OK: {sh.Count} fletë në {Path.GetFullPath(outDir)}");
    return 0;
}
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
{
    // armimi i soletave: panelet, momentet, rrjetat dhe pozicionet (për kontroll)
    var sb = new System.Text.StringBuilder();
    SlabDesign.Trace = trace ? new() : null;
    foreach (var fd in SlabDesign.Run(p, rules))
    {
        sb.AppendLine($"== {Vk.Core.Drawing.PlanSheet.ViewTitle(fd.Fl)}  ({fd.Weight:0} kg)");
        foreach (var pd in fd.Panels)
        {
            sb.AppendLine($"  panel {pd.P.S.Mark} h={pd.H:0} pole=({pd.P.Pole.X:0},{pd.P.Pole.Y:0}) pEd={pd.PEd:0.00} {pd.Way}");
            for (int j = 0; j < 2; j++)
                sb.AppendLine($"     W=({pd.W[j].X:0.00},{pd.W[j].Y:0.00}) ln={pd.Ln[j]:0} {pd.Kind[j]} {pd.Ends[j, 0]}-{pd.Ends[j, 1]} k={pd.Share[j]:0.00} " +
                              $"M+={pd.MSpan[j]:0.0} M-={pd.MSup[j, 0]:0.0}/{pd.MSup[j, 1]:0.0} As bot={pd.AsBot[j]:0} top={pd.AsTop[j]:0} sup={pd.AsSup[j, 0]:0}/{pd.AsSup[j, 1]:0} " +
                              $"→ Ø{pd.Bot[j].D}/{pd.Bot[j].S} | Ø{pd.Top[j].D}/{pd.Top[j].S}");
        }
        foreach (var st in fd.Sets)
            sb.AppendLine($"  {st.Layer} {st.Role} {(st.DirX ? "X" : "Y")} p{st.Panel} {st.Label()} legs {st.LegS}/{st.LegE} T={st.Bars[0].T:0}..{st.Bars[^1].T:0}");
        foreach (var z in fd.Punch)
            sb.AppendLine($"  shpim {(z.Under ? "nën " : "")}{z.Col.Mark} ({z.Col.C.X:0},{z.Col.C.Y:0}) {z.Type} VEd={z.VEd:0} β={z.Beta} d={z.D:0} u0={z.U0:0} u1={z.U1:0} ρ={z.Rho:0.0000} " +
                          $"vEd0={z.VEd0:0.00}/{z.VRdMax:0.00} vEd1={z.VEd1:0.00}/{z.VRdc:0.00}" + (z.Need ? $" → {z.Label} s0={z.S0} sr={z.Sr}" : ""));
        foreach (var x in fd.Notes) sb.AppendLine("  shënim: " + x);
        foreach (var x in fd.Warnings) sb.AppendLine("  KUJDES: " + x);
    }
    File.WriteAllText(Path.Combine(outDir, "soletat.txt"), sb.ToString());
    if (SlabDesign.Trace is { } tr) File.WriteAllLines(Path.Combine(outDir, "soletat_gjurma.txt"), tr);
    SlabDesign.Trace = null;
}
var checks = Pipeline.Check(p, rules, log);
File.WriteAllText(Path.Combine(outDir, "kontrolli.txt"), Vk.Core.Checks.Checker.Report(checks));
File.WriteAllText(Path.Combine(outDir, "kontrolli.csv"), Vk.Core.Checks.Checker.Csv(checks));
var cuts = Pipeline.CutPlans(p, rules, log);
File.WriteAllText(Path.Combine(outDir, "prerja.txt"), Vk.Core.Schedule.Cutting.Report(cuts));
var opt = new Vk.Core.Drawing.SheetOptions();
int fi = Array.IndexOf(args, "--format");
if (fi >= 0) opt.Format = args[fi + 1];
var sheets = argv[0] is "muret" or "radieri" or "pilotat" or "themelet" ? new List<Vk.Core.Drawing.Sheet>() : Pipeline.ColumnSheets(p, rules, log, 1, opt);
sheets.AddRange(Pipeline.WallSheets(p, rules, log));
sheets.AddRange(Pipeline.BeamSheets(p, rules, log));
sheets.AddRange(Pipeline.PlanSheets(p, rules, log));
sheets.AddRange(Pipeline.SlabSheets(p, rules, log));
sheets.AddRange(Pipeline.StairSheets(p, rules, log));
sheets.AddRange(Pipeline.RampSheets(p, rules, log));
sheets.Add(Pipeline.CuttingSheet(cuts));
foreach (var s in sheets)
{
    var d = s.Build(p.Info);
    File.WriteAllText(Path.Combine(outDir, s.Code + ".svg"), Svg.Render(d, s.Format.W, s.Format.H));
}
foreach (var l in log) Console.WriteLine(l);
Console.WriteLine($"OK: {sheets.Count} fletë në {Path.GetFullPath(outDir)}");
return 0;
