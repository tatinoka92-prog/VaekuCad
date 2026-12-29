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
//   vk-preview trare-kuota <dalja>                trarë në kuota të ndryshme, në pjerrësi, konsolë dhe prerje të ndryshme përgjatë aksit
//   vk-preview mbi-tra <dalja>                    kolonë dhe mur që mbillen mbi tra (ankerat në tra, stafat e dendura nën to)
//   vk-preview soletat <dalja>                    soletë pa trarë mbi kolona (PERDHE) dhe soletë transferuese 80 cm (KATI 1)
//   vk-preview organike <dalja>                   plan organik: akse radiale me grade, akse harkore, skaj i lirë, kafaz i rrotulluar
//   vk-preview muret <dalja>                      kafazi i ashensorit, muret sizmike dhe muret e bazamentit
//   vk-preview prova [--shpejt] <dalja>           prova para testit real: çdo demo i rrotulluar/zhvendosur nëpër të gjitha fletët (prova.txt)
//   vk-preview biblioteka [KS-02,…] <dalja>       fletët K-BIB të bibliotekës së stafave dhe hekurave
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
bool plansDemo = argv.Remove("--planet");
bool quickStress = argv.Remove("--shpejt");
int mi = argv.IndexOf("--midas");
if (mi >= 0) { midas = argv[mi + 1]; argv.RemoveRange(mi, 2); }
string outDir = argv[^1];
Directory.CreateDirectory(outDir);
var log = new List<string>();
var rules = Urim.Default;

if (argv.Count >= 2 && argv[0] == "redaktori") return EditorDemo.Run(outDir);
if (argv.Count >= 2 && argv[0] == "biblioteka")
{
    var pick = argv.Count > 2 ? argv[1].Split(',').Select(Vk.Core.Library.LibCatalog.Find).Where(x => x is not null).Select(x => x!) : Vk.Core.Library.LibCatalog.All;
    foreach (var s in Vk.Core.Library.LibSheet.Pack(pick).Sheets)
    {
        File.WriteAllText(Path.Combine(outDir, s.Key + ".svg"), Svg.Render(s.Drawing, s.Format.W, s.Format.H));
        Console.WriteLine($"{s.Key} {s.Format} {s.Title.Split('\n')[^1]}");
    }
    return 0;
}
if (argv.Count >= 2 && argv[0] == "rregullat")
{
    var rb = argv.Count > 2 && File.Exists(argv[1]) ? Vk.Core.Rules.RuleStore.Load(argv[1]) : new Vk.Core.Rules.Urim();
    foreach (var s in Vk.Core.Drawing.RuleSheet.Pack(rb, new ProjectInfo()).Sheets)
    {
        File.WriteAllText(Path.Combine(outDir, s.Code + ".svg"), Svg.Render(s.Drawing, s.Format.W, s.Format.H));
        Console.WriteLine($"{s.Code} {s.Format} {Vk.Core.Rules.RuleBook.All.Count} rregulla");
    }
    return 0;
}
if (argv.Count >= 2 && argv[0] == "figurat")
{
    // figurat e vogla të listës së bibliotekës, të gjitha në një fletë
    var all = new Vk.Core.Drawing.Drawing(); int k = 0;
    foreach (var e in Vk.Core.Library.LibCatalog.All)
    {
        var t = Vk.Core.Library.LibThumb.Of(e); var x = t.Extents;
        double f = Math.Min(36 / x.W, 26 / x.H);
        var at = new P2(5 + k % 9 * 45, 250 - k / 9 * 42);
        foreach (var it in t.Items)
            if (it is Vk.Core.Drawing.Line l) all.L(at + (l.A - new P2(x.MinX, x.MinY)) * f, at + (l.B - new P2(x.MinX, x.MinY)) * f, l.Layer);
            else if (it is Vk.Core.Drawing.PLine q) all.Add(q with { Pts = q.Pts.Select(v => at + (v - new P2(x.MinX, x.MinY)) * f).ToList() });
            else if (it is Vk.Core.Drawing.Circle c) all.Add(c with { C = at + (c.C - new P2(x.MinX, x.MinY)) * f, R = c.R * f });
        all.T(at + new P2(0, -5), 3, e.Id, Vk.Core.Drawing.Layers.Text);
        k++;
    }
    File.WriteAllText(Path.Combine(outDir, "figurat.svg"), Svg.Render(all, 415, 285));
    return 0;
}
if (argv.Count >= 2 && argv[0] == "prova") return Stress.Run(outDir, quickStress);
if (argv.Count >= 2 && argv[0] == "ifc")
{
    // IFC4 i çdo demoje, për kontrollin me lexues të pavarur
    var demos = new (string N, Func<VkProject> F)[]
    {
        ("kolonat", () => Demo.Build()), ("modelet", () => Demo.Models()), ("muret", () => Demo.Walls()), ("radieri", () => Demo.Raft()), ("pilotat", () => Demo.Piles()), ("themelet", () => Demo.Footings()), ("trathemeli", () => Demo.GroundBeams()),
        ("traret", () => Demo.Beams()), ("kuotat", () => Demo.BeamLevels()), ("planet", () => Demo.Plans()), ("soletat", () => Demo.SlabCases()), ("travetat", () => Demo.Joists()), ("organik", () => Demo.PlansOrganic()), ("krahu", () => Demo.Wing()), ("murkolona", () => Demo.WallColumns()), ("harku", () => Demo.RampLoop()), ("shkallet", () => Demo.StairTypes()),
    };
    Parallel.ForEach(demos, d =>
    {
        var q = d.F(); var sw = System.Diagnostics.Stopwatch.StartNew();
        var res = Vk.Export.IfcExport.Write(Path.Combine(outDir, d.N + ".ifc"), q, Urim.Default, "Demo " + d.N);
        long t1 = sw.ElapsedMilliseconds; sw.Restart();
        int tris = Vk.Core.Edit.Solids.Of(q, Urim.Default).SelectMany(x => x.Solid3D).Sum(x => x.Mesh().Tris.Count);
        Console.WriteLine($"{d.N}: {res.Elements} elemente, {res.Storeys} kate, {res.Volume:0.0} m3, ifc {t1} ms, 3D {tris} trekëndësha {sw.ElapsedMilliseconds} ms");
    });
    return 0;
}

VkProject p;
if (argv.Count >= 2 && argv[0] == "demo") p = floors > 0 ? Demo.Build(floors) : Demo.Build();
else if (argv.Count >= 2 && argv[0] == "modelet") p = floors > 0 ? Demo.Models(floors) : Demo.Models();
else if (argv.Count >= 2 && argv[0] == "trare" && longBeam) p = Demo.LongBeam(12, floors > 0 ? floors : 1);
else if (argv.Count >= 2 && argv[0] == "trare") p = floors > 0 ? Demo.Beams(floors) : Demo.Beams();
else if (argv.Count >= 2 && argv[0] == "trare-kuota") p = Demo.BeamLevels();
else if (argv.Count >= 2 && argv[0] == "mbi-tra") p = Demo.PlantedOnBeams();
else if (argv.Count >= 2 && argv[0] is "planet" or "shkallet" or "rampa" or "pishina") p = Demo.Plans();
else if (argv.Count >= 2 && argv[0] == "prerjet") p = Demo.StairTypes();
else if (argv.Count >= 2 && argv[0] == "organike") p = Demo.PlansOrganic();
else if (argv.Count >= 2 && argv[0] == "krahu") p = Demo.Wing();
else if (argv.Count >= 2 && argv[0] == "murkolona") p = Demo.WallColumns();
else if (argv.Count >= 2 && argv[0] == "harku") p = Demo.RampLoop();
else if (argv.Count >= 2 && argv[0] == "oborri") p = Demo.SunkenYard();
else if (argv.Count >= 2 && argv[0] == "soletat") p = Demo.SlabCases();
else if (argv.Count >= 2 && argv[0] == "travetat") p = plansDemo ? Demo.Plans() : Demo.Joists();
else if (argv.Count >= 2 && argv[0] == "radieri") p = floors > 0 ? Demo.Raft(floors) : Demo.Raft();
else if (argv.Count >= 2 && argv[0] == "pilotat") p = floors > 0 ? Demo.Piles(floors) : Demo.Piles();
else if (argv.Count >= 2 && argv[0] == "themelet") p = floors > 0 ? Demo.Footings(floors) : Demo.Footings();
else if (argv.Count >= 2 && argv[0] == "trathemeli") p = floors > 0 ? Demo.GroundBeams(floors) : Demo.GroundBeams();
else if (argv.Count >= 2 && argv[0] == "muret") p = floors > 0 ? Demo.Walls(floors, lifts, apart) : Demo.Walls(lifts: lifts, apart: apart);
else
{
    p = Pipeline.Load(argv.Count >= 2 ? argv[0] : null, midas, log);
    // forcat e marra nga MIDAS, kur rrinë pranë vk_cad.json
    if (argv.Count >= 2 && Path.GetDirectoryName(Path.GetFullPath(argv[0])) is { } beside) p.Results = MidasForces.Load(beside);
}

if (File.Exists(Path.Combine(outDir, "vk_rregullat.json"))) rules = Urim.LoadOrDefault(Path.Combine(outDir, "vk_rregullat.json"));
Vk.Core.Analysis.JoistPanels.Again(p, rules, log);
var manual = ManualFile.Load(Path.Combine(outDir, "vk_manual.json"));
Pipeline.Detail(p, rules, log, manual);
VkJson.Save(p, Path.Combine(outDir, "vk_cad.json"));
if (argv[0] == "travetat")
{
    // vetëm fletët e detajeve të soletave me traveta K-ST (dhe një përmbledhje teksti e projektimit)
    var sb = new System.Text.StringBuilder();
    foreach (var jf in JoistDesign.Run(p, rules))
    {
        sb.AppendLine($"== {jf.Name} ×{jf.Same}: {jf.Panels.Count} panele, {jf.Types.Count} tipe, {jf.Weight:0} kg");
        foreach (var pn in jf.Panels)
        {
            sb.AppendLine($"  P{pn.Index} {pn.Type} {(pn.Cross ? "kryq" : "njëdr")} {pn.Box.W:0}x{pn.Box.H:0} h={pn.H} s={pn.Top} g1={pn.G1:0.00} pEd={pn.PEd:0.00} rrjeta Ø{pn.MeshDia}/{pn.MeshS / 10}");
            foreach (var d in pn.Dirs)
                sb.AppendLine($"     W=({d.W.X:0},{d.W.Y:0}) ln={d.Ln:0} b={d.Across:0} ribs={d.Ribs} share={d.Share:0.00} q={d.Q:0.00} ends={d.EndName(0)}/{d.EndName(1)} T={d.T[0]:0}/{d.T[1]:0} nb={d.Nb[0]}/{d.Nb[1]} " +
                              $"M+={d.MSpan:0.0} M-={d.MSup[0]:0.0}/{d.MSup[1]:0.0} V={d.V[0]:0.0}/{d.V[1]:0.0} VRdc={d.VRdc[0]:0.0}/{d.VRdc[1]:0.0} bot {d.BotText} ({d.AsBot:0}) tie Ø{d.TieDia} top {d.TopText(0)}/{d.TopText(1)} ({d.AsTop[0]:0}/{d.AsTop[1]:0}) band={d.Band[0]:0}/{d.Band[1]:0} l/d={d.LdAct:0.0}/{d.LdLim:0.0} dist={d.DistRibs}");
            foreach (var c in pn.Checks.Where(c => !c.Ok)) sb.AppendLine($"     FAIL {c.Name}: {c.Value} {c.Limit}");
            foreach (var w in pn.Warnings) sb.AppendLine($"     ! {w}");
        }
        foreach (var b in jf.Bars) sb.AppendLine($"  {b.Nr,2} {b.Name} {b.Count}Ø{b.Dia} L={b.Length:0} {b.Text} {b.Note}");
    }
    File.WriteAllText(Path.Combine(outDir, "travetat.txt"), sb.ToString());
    var sh = Pipeline.JoistSheets(p, rules, log);
    foreach (var s in sh) File.WriteAllText(Path.Combine(outDir, s.Code + ".svg"), Svg.Render(s.Build(p.Info), s.Format.W, s.Format.H));
    foreach (var l in log) Console.WriteLine(l);
    Console.WriteLine($"OK: {sh.Count} fletë në {Path.GetFullPath(outDir)}");
    return 0;
}
if (argv[0] is "shkallet" or "rampa" or "pishina" or "prerjet")
{
    // vetëm fletët e shkallëve K-SH, të rampave K-RA ose të pishinave K-PI
    if (argv[0] == "prerjet")
        foreach (var s in Pipeline.PlanSheets(p, rules, log)) File.WriteAllText(Path.Combine(outDir, s.Code + ".svg"), Svg.Render(s.Build(p.Info), s.Format.W, s.Format.H));
    var sh = argv[0] switch { "shkallet" or "prerjet" => Pipeline.StairSheets(p, rules, log), "rampa" => Pipeline.RampSheets(p, rules, log), _ => Pipeline.PoolSheets(p, rules, log) };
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
            sb.AppendLine($"   {x.Part} {x.Count}Ø{x.Dia} {x.Shape} L={x.BarLength:0} s={x.Curve.Min(q => ln.SOf(q)):0}..{x.Curve.Max(q => ln.SOf(q)):0} z={x.Curve.Average(q => ln.ZRel(q)):0} v={ln.VOf(x.Curve[0]):0} sp={x.Spacing:0} {x.Comment}");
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
File.WriteAllText(Path.Combine(outDir, "kontrolli.txt"), Vk.Core.Checks.Checker.Report(checks, Vk.Core.Checks.Checker.NoForces(p, checks)));
File.WriteAllText(Path.Combine(outDir, "kontrolli.csv"), Vk.Core.Checks.Checker.Csv(checks));
var cutSheets = Pipeline.CuttingSheets(p, rules, log, out var cuts);
File.WriteAllText(Path.Combine(outDir, "prerja.txt"), Vk.Core.Schedule.Cutting.Report(cuts));
var opt = new Vk.Core.Drawing.SheetOptions();
int fi = Array.IndexOf(args, "--format");
if (fi >= 0) opt.Format = args[fi + 1];
var sheets = argv[0] is "muret" or "radieri" or "pilotat" or "themelet" ? new List<Vk.Core.Drawing.Sheet>() : Pipeline.ColumnSheets(p, rules, log, 1, opt);
sheets.AddRange(Pipeline.WallSheets(p, rules, log));
sheets.AddRange(Pipeline.BeamSheets(p, rules, log));
sheets.AddRange(Pipeline.PlanSheets(p, rules, log));
sheets.AddRange(Pipeline.SettingOutSheets(p, rules, log));
sheets.AddRange(Pipeline.SlabSheets(p, rules, log));
sheets.AddRange(Pipeline.StairSheets(p, rules, log));
sheets.AddRange(Pipeline.RampSheets(p, rules, log));
sheets.AddRange(cutSheets);
foreach (var s in sheets)
{
    var d = s.Build(p.Info);
    File.WriteAllText(Path.Combine(outDir, s.Code + ".svg"), Svg.Render(d, s.Format.W, s.Format.H));
}
foreach (var l in log) Console.WriteLine(l);
Console.WriteLine($"OK: {sheets.Count} fletë në {Path.GetFullPath(outDir)}");
return 0;
