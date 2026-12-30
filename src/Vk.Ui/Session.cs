using System.IO;
using System.Text.Json;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;

namespace Vk.Ui;

/// <summary>
/// Gjendja e sesionit: projekti i ngarkuar, burimet, hekuri me dorë dhe zgjedhjet e fletëve. E njëjta në pluginun e AutoCAD-it
/// dhe në VAEKU struct.
/// </summary>
static class Session
{
    static VkProject? _project;
    /// <summary>Projekti i armuar. Kush e vendos nga jashtë (hapja, demo, MIDAS) jep modelin burim: <see cref="Prepare"/> e armon një kopje.</summary>
    public static VkProject? Project { get => _project; set => _project = Source = value; }
    /// <summary>Modeli siç erdhi nga Revit/MIDAS, para ndryshimeve të planit dhe para armimit.</summary>
    public static VkProject? Source { get; private set; }
    /// <summary>Ndryshimet e planit të strukturave (vk_plani.json), të zbatuara te <see cref="Project"/>.</summary>
    public static PlanFile Plan = new();
    /// <summary>Të dhënat e projektit për tabelën e fletës (vk_projekti.json), të zbatuara te <see cref="Project"/>.</summary>
    public static ProjectFile Info = new();
    public static string? RevitJson, MidasRaw, Folder;
    /// <summary>Skedari i projektit (.vaeku) te VAEKU struct; null = i hapur drejt nga burimi, ose ende pa skedar.</summary>
    public static string? DocFile;
    /// <summary><see cref="Folder"/> është dosja e punës e programit (jo e përdoruesit): ndryshimet dalin në disk me Skedari → Ruaj.</summary>
    public static bool Working;
    /// <summary>Dosja ku përdoruesi pret skedarët që nxjerr programi: pranë .vaeku-t ose pranë burimit; null = projekti s'ka ende vend.</summary>
    public static string? OutFolder => DocFile is { } f ? Path.GetDirectoryName(f) : Working ? null : Folder;
    /// <summary>Objekti nga të dhënat e projektit (jo vendmbajtësi "[EMRI I PROJEKTIT]"); bosh kur s'është shkruar.</summary>
    public static string ObjectName => Project is not { } p ? "" : new[] { p.Info.Object, p.Info.Name }.Select(s => s.Replace('\n', ' ').Trim()).FirstOrDefault(s => s.Length > 0 && !(s[0] == '[' && s[^1] == ']')) ?? "";
    /// <summary>Emri i propozuar për një skedar të ri: objekti (ose .vaeku), përmbajtja, data.</summary>
    public static string OutName(string what) => Vk.Core.Drawing.SheetKinds.FileName(ObjectName is { Length: > 0 } n ? n : DocFile is { } f ? Path.GetFileNameWithoutExtension(f) : null, what, DateTime.Now);
    /// <summary>Nga erdhi modeli, për dritat MIDAS dhe Revit; te dosja e punës rruga nuk i thotë gjë përdoruesit.</summary>
    /// <summary>Projekti ka të dhëna nga MIDAS: tabelat e modelit ose forcat e analizës.</summary>
    public static bool FromMidas => MidasRaw is not null || Source?.Results is not null;
    public static string MidasTip => MidasRaw is null ? Source?.Results is { } f ? $"Forcat e analizës janë marrë nga MIDAS ({f.When:dd.MM.yyyy HH:mm})" : "Pa të dhëna nga MIDAS" : Working ? "Tabelat e MIDAS-it janë brenda projektit" : MidasRaw;
    /// <summary>Modeli erdhi nga Revit-i (jo i vizatuar te programi).</summary>
    public static bool FromRevit => RevitJson is not null && !NewProject.Is(Source);
    public static string RevitTip => !FromRevit ? RevitJson is null ? "Pa vk_cad.json nga Revit" : "Projekti është vizatuar te programi" : Working ? "Modeli i Revit-it është brenda projektit" : RevitJson;
    /// <summary>Ku shkoi një ruajtje e dritareve, për mesazhin: "te vk_manual.json", "te Godina.vaeku" …</summary>
    public static string SavedTo(string side) =>
        DocFile is { } f ? $"te {Path.GetFileName(f)}" : Working ? "në projekt (ende pa skedar: Skedari → Ruaj)" : Folder is null ? "në projekt (demo: pa skedar)" : "te " + side;
    public static Urim Rules = Urim.Default;
    public static ManualFile Manual = new();
    public static SheetOptions SheetOpt = new();
    /// <summary>Të dhënat e projektuesit për raportin teknik (vk_raporti.json).</summary>
    public static Vk.Core.Report.ReportInput Report = new(); static Vk.Core.Report.ReportInput _reportWas = new();
    public static List<ElementCheck> Checks = new();
    /// <summary>Ku është vizatuar çdo fletë në model space (kodi → origjina, formati) dhe marka → kodi.</summary>
    public static readonly Dictionary<string, (P2 O, SheetFormat F)> SheetAt = new();
    public static readonly Dictionary<string, string> SheetOfMark = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Titulli i çdo flete të vizatuar, siç shkruhet te shiriti i titullit.</summary>
    public static readonly Dictionary<string, string> SheetTitle = new();
    public static readonly Dictionary<string, string> SheetScales = new();
    public static readonly List<string> Log = new();
    static List<string> _loaded = new();
    /// <summary>
    /// Vërejtjet për modelin (KUJDES…): ato të leximit dhe ato që dalin nga gjeometria e tanishme, prandaj një tra i shtuar te
    /// plani e heq vërejtjen e vet.
    /// </summary>
    public static IReadOnlyList<string> Warnings { get; private set; } = Array.Empty<string>();
    /// <summary>Kyçi i projektit: dritarja e komponentëve punon në sfond mbi një kopje dhe e merr/ndryshon projektin vetëm nën këtë kyç.</summary>
    public static readonly object Gate = new();

    public static string? ManualPath => Folder is null ? null : Path.Combine(Folder, "vk_manual.json");
    /// <summary>Rregullat e projektit, pranë vk_cad.json; null te demoja.</summary>
    public static string? RulesPath => Folder is null ? null : Path.Combine(Folder, RuleStore.FileName);
    /// <summary>Rregullat e studios, për çdo projekt të këtij kompjuteri (%APPDATA%\VAEKU\vk_rregullat.json).</summary>
    public static string StudioRulesPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VAEKU", RuleStore.FileName);
    /// <summary>U hap një projekt ose ndryshuan rregullat, dhe projekti u armua (thirret në fillin që e bëri).</summary>
    public static event Action? RulesChanged;
    public static string? PlanPath => Folder is null ? null : Path.Combine(Folder, PlanFile.FileName);
    /// <summary>Planet e arkitektit në sfond (vk_sfondet.json).</summary>
    public static string? UnderPath => Folder is null ? null : Path.Combine(Folder, UnderFile.FileName);
    /// <summary>Vizatimet e lexuara të sfondit.</summary>
    public static UnderFile Under { get; private set; } = new();
    static string _underWas = "";
    /// <summary>
    /// Shkruan vizatimet që përdorin këto shënime dhe ato të ruajturat; të tjerat mbeten vetëm në kujtesë (zbrapsja i kthen). Skedari është i madh, prandaj
    /// shkruhet vetëm kur ndryshon lista.
    /// </summary>
    public static void KeepUnder(UnderFile all, PlanNotes notes)
    {
        lock (Gate)
        {
            Under = all; if (UnderPath is not { } path) return; var use = notes.Unders.Concat(SheetOpt.Plan?.Unders ?? new()).Select(u => u.Drawing).ToHashSet();
            var keep = all.Drawings.Where(d => use.Contains(d.Id)).ToList(); string now = string.Join("|", keep.Select(d => $"{d.Id}:{d.Name}:{d.Paths.Count}:{d.Origin}")); if (now == _underWas) return;
            new UnderFile { Drawings = keep }.Save(path); _underWas = now;
        }
    }
    public static string? InfoPath => Folder is null ? null : Path.Combine(Folder, ProjectFile.FileName);
    public static string? SheetOptPath => Folder is null ? null : Path.Combine(Folder, "vk_fletet.json");

    /// <summary>
    /// Ngarkon projektin nga Revit (vk_cad.json) dhe/ose MIDAS (dosja raw) dhe e përgatit. Ndryshimet lexohen pranë burimit, ose te
    /// <paramref name="work"/> (dosja e punës e VAEKU struct) kur projekti vjen nga skedari <paramref name="doc"/>. Kur hapja dështon,
    /// projekti i mëparshëm mbetet i hapur siç ishte. <paramref name="notes"/> = vërejtjet e marrjes së modelit, që i lexon përdoruesi bashkë me të tijat.
    /// </summary>
    public static void Open(string? revitJson, string? midasRaw, string? work = null, string? doc = null, IEnumerable<string>? notes = null) => Whole(() =>
    {
        var log = new List<string>(notes ?? Array.Empty<string>());
        Project = Pipeline.Load(revitJson, midasRaw, log);
        Log.AddRange(log);
        _loaded = log.Where(l => l.StartsWith(Pipeline.Warn)).Except(Pipeline.ModelWarnings(Source!, new Vk.Core.Rules.Urim())).ToList();
        RevitJson = revitJson; MidasRaw = midasRaw;
        Folder = work ?? (revitJson is not null ? Path.GetDirectoryName(revitJson) : midasRaw); Working = work is not null; DocFile = doc;
    });

    /// <summary>Hapja si një e tërë: burimi, pastaj ndryshimet dhe armimi; një gabim e kthen sesionin te projekti i mëparshëm.</summary>
    static void Whole(Action load)
    {
        lock (Gate)
        {
            var was = (_project, Source, RevitJson, MidasRaw, Folder, Working, DocFile, _loaded, Rules, Manual, SheetOpt, Plan, Info, Checks, Warnings, Report, _reportWas);
            try { load(); ReadReport(); Read(); }
            catch
            {
                (_project, Source, RevitJson, MidasRaw, Folder, Working, DocFile, _loaded, Rules, Manual, SheetOpt, Plan, Info, Checks, Warnings, Report, _reportWas) = was;
                throw;
            }
        }
        RulesChanged?.Invoke();
    }

    /// <summary>Mbyll projektin: programi mbetet pa projekt, si në nisje.</summary>
    public static void Close()
    {
        lock (Gate)
        {
            _project = Source = null; RevitJson = MidasRaw = Folder = DocFile = null; Working = false; _loaded = new();
            Rules = Urim.Default; Manual = new(); SheetOpt = new(); Plan = new(); Info = new(); Checks = new(); Warnings = Array.Empty<string>(); Log.Clear(); Report = new(); _reportWas = new();
        }
        RulesChanged?.Invoke();
    }

    /// <summary>Projekti i hapur drejt nga burimi (ose demo) kaloi te një skedar .vaeku: ndryshimet e tjera shkojnë te dosja e punës.</summary>
    public static void MoveTo(string work, string? revitJson, string? midasRaw, string doc)
    {
        lock (Gate) { Folder = work; Working = true; RevitJson = revitJson; MidasRaw = midasRaw; DocFile = doc; }
    }

    /// <summary>Projektet demo (<see cref="Demos"/>): pa dosje, asgjë nuk ruhet.</summary>
    public static readonly (string Kind, string Text)[] Demos =
    {
        ("Demo", "Ndërtesë 7 kate: kolona, trarë, soleta"),
        ("demoPlane", "Plan i plotë: bodrum, rampë, pishinë, shkallë, traveta"),
        ("demoMure", "Kafaz ashensori dhe mure bazamenti"),
        ("demoTra", "Trarë: hapësira të ndryshme dhe konsol"),
        ("demoSoleta", "Soleta: pa trarë, me kapitele, transferuese"),
        ("demoRadier", "Pllakë themeli me gropë ashensori, 10 kate"),
        ("demoKrah", "Krah i kthyer 21°: radier dhe traveta mbi dy rrjeta aksesh"),
        ("demoPilota", "Pilota dhe koka mbi pilota"),
        ("demoThemele", "Themele të veçuara, të përbashkëta, shirit"),
        ("demoTraThemeli", "Trarë themeli (T e përmbysur) nën kolona"),
        ("demoShkalle", "Shkallë: të gjitha llojet"),
        ("demoKullat", "Dy objekte mbi një nëntokë: moduli Kullat"),
    };

    public static void OpenDemo(string kind = "Demo", string? work = null, string? doc = null) => Whole(() =>
    {
        Project = kind switch { "demoTra" => Demo.Beams(), "demoMure" => Demo.Walls(), "demoPlane" => Demo.Plans(), "demoSoleta" => Demo.SlabCases(), "demoRadier" => Demo.Raft(), "demoKrah" => Demo.Wing(),
                                 "demoPilota" => Demo.Piles(), "demoThemele" => Demo.Footings(), "demoTraThemeli" => Demo.GroundBeams(), "demoShkalle" => Demo.StairTypes(), "demoKullat" => Demo.TwoBuildings(), _ => Demo.Build() };
        RevitJson = MidasRaw = null; Folder = work; Working = work is not null; DocFile = doc; _loaded = new();
    });

    /// <summary>Pas ngarkimit: rregullat, hekuri me dorë, formatet; armimi dhe kontrolli.</summary>
    public static void Prepare()
    {
        lock (Gate) Read();
        RulesChanged?.Invoke();
    }

    static void Read()
    {
        int from = Log.Count;
        Rules = RuleStore.Load(StudioRulesPath, RulesPath);
        Manual = LoadSide(ManualPath, ManualFile.Load, () => new ManualFile(), "hekurin me dorë");
        SheetOpt = LoadSide(SheetOptPath, SheetOptions.Load, () => new SheetOptions(), "zgjedhjet e fletëve dhe shënimet e planit");
        if (Manual.Columns.Count > 0) Log.Add($"Hekur me dorë: {Manual.Columns.Count} specifikime nga vk_manual.json.");
        Plan = LoadSide(PlanPath, PlanFile.Load, () => new PlanFile(), "ndryshimet e planit");
        Under = LoadSide(UnderPath, UnderFile.Load, () => new UnderFile(), "planet e arkitektit në sfond"); _underWas = "?";
        Info = LoadSide(InfoPath, ProjectFile.Load, () => new ProjectFile(), "të dhënat e projektit");
        Source!.Results = LoadSide(Beside(Vk.Core.Sources.MidasForces.FileName), Vk.Core.Sources.MidasForces.Read, () => null, "forcat e MIDAS-it: kolonat, trarët dhe muret u armuan pa to");
        LoadSide(Beside(Vk.Core.Sources.MidasMap.FileName), Vk.Core.Sources.MidasMap.Read, () => null, "numrat e elementeve te MIDAS: për të marrë forcat dërgoje përsëri"); Panels();
        _project = PlanSession.Geometry(Source, Plan, Log);   // gjithmonë kopje: burimi mbetet i paprekur
        Info.Apply(_project.Info, Source.Info);
        Pipeline.Detail(_project, Rules, Log, Manual);
        Checks = Pipeline.Check(Project!, Rules, Log);
        Manual = Manual.Follow(_project, Rules.For(_project.Info)); FollowSheets(false);      // emrat dhe markat e modelit të tanishëm
        _loaded = _loaded.Concat(Log.Skip(from).Where(l => l.StartsWith(Pipeline.Warn))).Distinct().ToList();     // edhe skedarët e prishur
        Warnings = _loaded.Concat(Pipeline.ModelWarnings(_project, Rules)).ToList();
    }

    /// <summary>Burimi dhe rregullat me të cilat u bënë soletat me traveta të paneleve bosh.</summary>
    static (VkProject? Of, bool On, double H) _panels;

    /// <summary>
    /// Panelet pa soletë të modelit të Revit-it bëhen soleta me traveta (<see cref="JoistPanels"/>): një herë kur hapet, dhe përsëri kur ndryshon
    /// rregulli i tyre – te një kopje e burimit, sepse planin mund ta lexojë ndërkohë një dritare tjetër. True = burimi ndryshoi.
    /// </summary>
    static bool Panels()
    {
        if (Source is null || Folder is null || !JoistPanels.For(Source)) return false; var key = (Source, Rules.PlanEmptyPanelsJoist, Rules.JoistDepth); if (ReferenceEquals(_panels.Of, Source) && (_panels.On, _panels.H) == (key.PlanEmptyPanelsJoist, key.JoistDepth)) return false;
        if (Source.PanelsFilled) Source = RebarEditor.Clone(Source); JoistPanels.Again(Source, Rules, Log); _panels = (Source, Rules.PlanEmptyPanelsJoist, Rules.JoistDepth); return true;
    }

    /// <summary>Armimi dhe kontrolli me rregullat e tanishme; kur ndryshoi rregulli i paneleve me traveta, edhe soletat e tyre.</summary>
    static void Remade()
    {
        if (Panels())
        {
            var b = PlanSession.Build(Source!, Plan, Rules, Manual); Info.Apply(b.P.Info, Source!.Info); _project = b.P; Checks = b.Checks; Log.AddRange(b.Log);
            Warnings = _loaded.Concat(Pipeline.ModelWarnings(_project, Rules)).ToList(); FollowSheets(); return;
        }
        Pipeline.Detail(Project!, Rules, Log, Manual); Checks = Pipeline.Check(Project!, Rules, Log); FollowSheets();
    }

    /// <summary>
    /// Zgjedhjet e fletëve kalojnë te markat që kanë tani elementet e tyre (<see cref="SheetOptions.FollowMarks"/>): pas çdo ndryshimi të modelit ose
    /// të hekurit, nën <see cref="Gate"/>. True = diçka ndryshoi.
    /// </summary>
    public static bool FollowSheets(bool save = true)
    {
        if (_project is not { } p) return false;
        try { if (!SheetOpt.FollowMarks(p, Rules)) return false; }
        catch (Exception ex) { VkLog.Write("MARKAT E FLETËVE", ex); return false; }     // zgjedhjet mbeten me markat e vjetra; projekti hapet
        if (save) SaveSheetOpt(); return true;
    }

    /// <summary>
    /// Zbaton rregullat te projekti i hapur: i ruan pranë tij (demoja: vetëm në këtë sesion), e riarmon dhe e rikontrollon. Kur
    /// armimi dështon, rregullat dhe skedari mbeten si ishin.
    /// </summary>
    public static void ApplyRules(Urim rules)
    {
        lock (Gate)
        {
            if (Project is null) throw new InvalidOperationException("Asnjë projekt i hapur.");
            var before = Rules;
            try
            {
                Rules = rules; Remade();
                if (RulesPath is { } file) RuleStore.Save(file, rules, RuleStore.Load(StudioRulesPath));
            }
            catch
            {
                Rules = before; Remade();
                throw;
            }
        }
        RulesChanged?.Invoke();
    }

    static string? Beside(string name) => Folder is null ? null : Path.Combine(Folder, name);

    /// <summary>
    /// Një skedar ndryshimesh (<see cref="SideFile"/>). Kopja e të prishurit rri ku e gjen përdoruesi: pranë .vaeku-t ose pranë burimit, jo te dosja
    /// e punës, që fshihet kur mbyllet projekti.
    /// </summary>
    static T LoadSide<T>(string? path, Func<string?, T> load, Func<T> none, string what) =>
        SideFile.Load(path, load, none, what, Log, DocFile is { } f ? Path.GetDirectoryName(f) : Working ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VAEKU") : null, DocFile is { } d ? Path.GetFileNameWithoutExtension(d) + "_" : "");

    /// <summary>
    /// Ruan ndryshimet e planit dhe shënimet dhe i zbaton te projekti: riarmohet, rikontrollohet dhe dritaret e tjera e marrin modelin e
    /// ri. <paramref name="ready"/> = projekti i ndërtuar tashmë në sfond për të njëjtat ndryshime (përndryshe ndërtohet këtu).
    /// </summary>
    public static void ApplyPlan(PlanFile plan, PlanNotes notes, ManualFile manual, (VkProject P, List<ElementCheck> Checks)? ready = null)
    {
        lock (Gate)
        {
            if (Source is null) throw new InvalidOperationException("Asnjë projekt i hapur.");
            bool geo = JsonSerializer.Serialize(plan, VkJson.Options) != JsonSerializer.Serialize(Plan, VkJson.Options) || !ReferenceEquals(manual, Manual);
            if (geo)
            {
                var log = new List<string>();
                var built = ready;
                if (built is null) { var b = PlanSession.Build(Source, plan, Rules, manual); built = (b.P, b.Checks); log = b.Log; }
                // skedarët para gjendjes: kur ruajtja dështon, projekti mbetet siç ishte
                if (PlanPath is { } pp) plan.Save(pp);
                if (!ReferenceEquals(manual, Manual) && ManualPath is { } mp) manual.Save(mp);
                Info.Apply(built.Value.P.Info, Source.Info);
                Plan = plan.Clone(); Manual = manual; _project = built.Value.P; Checks = built.Value.Checks; Log.AddRange(log);
                Warnings = _loaded.Concat(Pipeline.ModelWarnings(_project, Rules)).ToList();
            }
            SheetOpt.Plan = notes.Empty ? null : notes.Clone(); if (geo) FollowSheets(false);
            SaveSheetOpt(); if (Under.Drawings.Count > 0) KeepUnder(Under, notes);
        }
        RulesChanged?.Invoke();
    }

    /// <summary>
    /// Forcat e marra nga MIDAS (null = hiqen): ruhen pranë projektit dhe gjithë kolonat e trarët armohen e kontrollohen prej tyre. Kur
    /// armimi dështon, projekti mbetet me forcat e mëparshme.
    /// </summary>
    /// <param name="of">Projekti të cilit i përkasin; kur ndërkohë u hap një tjetër, nuk vendosen.</param>
    public static void SetForces(Vk.Core.Sources.MidasForces? f, VkProject? of = null)
    {
        lock (Gate)
        {
            if (Source is null || of is not null && !ReferenceEquals(of, Source)) throw new InvalidOperationException("Ndërkohë u hap një projekt tjetër: forcat nuk u vendosën."); var before = Source.Results;
            try
            {
                Source.Results = f; var b = PlanSession.Build(Source, Plan, Rules, Manual); Info.Apply(b.P.Info, Source.Info);
                if (Folder is { } dir) { if (f is not null) f.Save(dir); else if (File.Exists(Path.Combine(dir, Vk.Core.Sources.MidasForces.FileName))) File.Delete(Path.Combine(dir, Vk.Core.Sources.MidasForces.FileName)); }
                _project = b.P; Checks = b.Checks; Log.AddRange(b.Log); Warnings = _loaded.Concat(Pipeline.ModelWarnings(_project, Rules)).ToList(); FollowSheets();
            }
            catch { Source.Results = before; throw; }
        }
        RulesChanged?.Invoke();
    }

    /// <summary>Ruan të dhënat e projektit dhe i shkruan te fletët (armimi nuk preket).</summary>
    public static void SaveInfo(ProjectFile info)
    {
        lock (Gate)
        {
            if (Project is null) throw new InvalidOperationException("Asnjë projekt i hapur.");
            if (InfoPath is { } path) info.Save(path);
            Info = info;
            Info.Apply(Project.Info, Source!.Info);
        }
        RulesChanged?.Invoke();
    }

    static void ReadReport()
    {
        int from = Log.Count; Report = LoadSide(Beside(Vk.Core.Report.ReportInput.FileName), Vk.Core.Report.ReportInput.Read, () => new(), "të dhënat e raportit teknik");
        _reportWas = Vk.Core.Report.ReportInput.Load(Folder); _loaded = _loaded.Concat(Log.Skip(from).Where(l => l.StartsWith(Pipeline.Warn))).ToList();
    }
    /// <summary>Shkruan të dhënat e raportit te dosja e projektit, vetëm kur ndryshuan.</summary>
    public static void SaveReport()
    {
        if (Report.Same(_reportWas)) return; if (Folder is { } f) { Report.Save(f); _reportWas = Vk.Core.Report.ReportInput.Load(f); }
    }

    /// <summary>"Optimizo fletët" u vendos ose u hoq: prefiksat dhe formati (null = Auto).</summary>
    public static event Action<IReadOnlyList<string>, string?>? FitChanged;
    /// <summary>Vendos "Optimizo fletët" (null = Auto) te këta prefiksa, e ruan dhe u thotë dritareve ta ndërtojnë fletën prapë.</summary>
    public static void SetFit(IReadOnlyList<string> prefixes, string? target)
    {
        lock (Gate) { foreach (var k in prefixes) SheetOpt.SetFit(k, target); SaveSheetOpt(); }
        FitChanged?.Invoke(prefixes, target);
    }
    /// <summary>Kopje e zgjedhjeve të fletëve, për punën në sfond.</summary>
    public static SheetOptions CopySheetOpt() => JsonSerializer.Deserialize<SheetOptions>(JsonSerializer.Serialize(SheetOpt, VkJson.Options), VkJson.Options) ?? new SheetOptions();
    public static void SaveSheetOpt()
    {
        // markat e reja te zgjedhjet marrin elementet e tyre; kur projekti është i zënë në sfond, ruajtja tjetër
        if (_project is { } p && Monitor.TryEnter(Gate, 200))
            try { SheetOpt.StampMarks(p, Rules); }
            catch (Exception ex) { VkLog.Write("MARKAT E FLETËVE", ex); }
            finally { Monitor.Exit(Gate); }
        if (SheetOptPath is { } path) SafeFile.Write(path, JsonSerializer.Serialize(SheetOpt.Stored(), VkJson.Options));
    }

    /// <summary>Paketat e fletëve të llojit (vetëm <paramref name="only"/>, ose të gjitha), gati për AutoCAD, DWG, DXF ose PDF.</summary>
    public static List<SheetPack> PacksOf(SheetKind kind, ICollection<string>? only, List<string> log, Action<string, Exception>? failed = null, bool typical = false)
    {
        lock (Gate)
        {
            if (Project is null) return new List<SheetPack>();
            return SheetKinds.Packs(kind, Project, Rules, SheetOpt, Manual, only, log, failed, typical);
        }
    }
}
