using System.Text.Json;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;

namespace Vk.Core.Report;

/// <summary>Çfarë di vetëm projektuesi (gjeologjia, ekspozimi, përdorimi …): ruhet te dosja e projektit dhe hyn te raporti; e pambushur del si "për t'u plotësuar".</summary>
public sealed class ReportInput
{
    public const string FileName = "vk_raporti.json";
    public string Schema { get; set; } = "vk-raporti/1";
    public Dictionary<string, string> Values { get; set; } = new();
    /// <summary>Kapitujt që nuk dalin.</summary>
    public List<string> Skip { get; set; } = new();
    public static readonly IReadOnlyList<(string Key, string Name, string Hint)> Fields = new[]
    {
        ("perdorimi", "Përdorimi i ndërtesës", "p.sh. banim me shërbime në katin përdhe"), ("ekspozimi", "Klasa e ekspozimit", "p.sh. XC1 brenda, XC2 themelet, XC4 ballkonet"), ("zjarri", "Rezistenca ndaj zjarrit", "p.sh. R 120 nëntoka, R 90 katet"),
        ("gjeologjia", "Studimi gjeologjik", "hartuesi, data, numri i shpimeve"), ("shtresat", "Shtresat e tokës", "nga sipër poshtë, me trashësitë"), ("uji", "Uji nëntokësor", "p.sh. −6.50 m nga sipërfaqja, ose nuk u takua"), ("sizmika", "Burimi i a_{gR}", "studimi sizmologjik ose harta e rrezikut"),
        ("uljet", "Uljet e pritshme", "vlera nga raporti gjeologjik ose nga llogaritja"),
    };
    /// <summary>Të njëjtat të dhëna dhe të njëjtët kapituj.</summary>
    public bool Same(ReportInput o) => Values.Count == o.Values.Count && Values.All(v => o.Values.GetValueOrDefault(v.Key) == v.Value) && Skip.ToHashSet().SetEquals(o.Skip);
    public string this[string key] { get => Values.GetValueOrDefault(key, "").Trim(); set { if (string.IsNullOrWhiteSpace(value)) Values.Remove(key); else Values[key] = value.Trim(); } }
    public static ReportInput Load(string? dir)
    {
        try { return Read(dir is null ? null : Path.Combine(dir, FileName)); } catch (JsonException) { return new(); }
    }
    /// <summary>Të dhënat e skedarit; bosh = nuk ka. Skedari i prishur jep gabim.</summary>
    public static ReportInput Read(string? file)
    {
        var r = file is null || !File.Exists(file) ? new() : JsonSerializer.Deserialize<ReportInput>(File.ReadAllText(file), VkJson.Options) ?? new(); r.Values ??= new(); r.Skip ??= new(); return r;
    }
    public void Save(string dir) => SafeFile.Write(Path.Combine(dir, FileName), JsonSerializer.Serialize(this, VkJson.Options));
}

/// <summary>
/// Raporti teknik nga projekti i armuar: çdo numër merret nga i njëjti vend si fletët, kontrolli dhe MIDAS-i, prandaj raporti dhe fletët nuk mund të
/// ndryshojnë nga njëri-tjetri. Ku mungon analiza ose një e dhënë e projektuesit, shkruhet hapur që mungon.
/// </summary>
public sealed partial class ReportBuilder
{
    readonly VkProject _p; readonly Urim _r; readonly IReadOnlyList<ElementCheck> _checks; readonly ReportInput _in; readonly List<string> _log; readonly MidasForces? _f;
    readonly List<PlanSheet.Floor> _floors; readonly List<Level> _levels; Centers? _cen; StructModel? _model; MidasStale? _stale; List<ConcreteItem>? _conc; List<QuantityPart>? _steel; List<LoadPlan>? _loads; List<(string Level, double Z, double H, double X, double Y)>? _drift;

    ReportBuilder(VkProject p, Urim r, IReadOnlyList<ElementCheck> checks, ReportInput input, List<string> log)
    {
        (_p, _r, _checks, _in, _log, _f) = (p, r.For(p.Info), checks, input, log, p.Results); _floors = PlanSheet.Floors(p, _r); _levels = p.Levels.OrderBy(l => l.Elev).ToList();
    }

    /// <summary>Kapitujt për dritaren: cilat të dhëna të projektuesit u duhen dhe cilët presin analizën.</summary>
    public static readonly IReadOnlyList<(string No, string Title, string[] Fields, bool Analysis)> Chapters = new (string, string, string[], bool)[]
    {
        ("1", "Të përgjithshme", new[] { "perdorimi" }, false), ("2", "Normat dhe programet", Array.Empty<string>(), false), ("3", "Materialet", new[] { "ekspozimi", "zjarri" }, false), ("4", "Toka dhe themeli", new[] { "gjeologjia", "shtresat", "uji", "uljet" }, false),
        ("5", "Ngarkesat", Array.Empty<string>(), false), ("6", "Veprimi sizmik", new[] { "sizmika" }, false), ("7", "Kombinimet e ngarkesave", Array.Empty<string>(), false), ("8", "Modeli llogaritës", Array.Empty<string>(), true), ("9", "Rregullsia e ndërtesës", Array.Empty<string>(), false),
        ("10", "Analiza modale", Array.Empty<string>(), true), ("11", "Forcat sizmike dhe zhvendosjet", Array.Empty<string>(), true), ("12", "Dimensionimi", Array.Empty<string>(), false), ("13", "Themelet", Array.Empty<string>(), false), ("14", "Sasitë", Array.Empty<string>(), false), ("15", "Përfundimi", Array.Empty<string>(), false),
        ("A", "Shtojca A – Planet e strukturave", Array.Empty<string>(), false), ("B", "Shtojca B – Kontrolli i të gjitha elementeve", Array.Empty<string>(), false), ("C", "Shtojca C – Diagramat e forcave", Array.Empty<string>(), true), ("D", "Shtojca D – Të dhënat hyrëse të analizës", Array.Empty<string>(), false),
    };

    /// <param name="checks">Rezultatet e <see cref="Pipeline.Check"/>; projekti duhet të jetë i armuar (<see cref="Pipeline.Detail"/>).</param>
    public static ReportDoc Build(VkProject p, Urim r, IReadOnlyList<ElementCheck> checks, ReportInput? input = null, List<string>? log = null, Action<string>? step = null)
    {
        var b = new ReportBuilder(p, r, checks, input ?? new(), log ?? new()); var i = p.Info; string name = i.Object.Length > 0 ? i.Object : i.Name; var d = new ReportDoc { Title = "Raporti teknik konstruktiv", Subtitle = name };
        void Row(string n, string v) => d.Cover.Add((n, v)); Row("Objekti", name); if (i.Name.Length > 0 && i.Name != name) Row("Projekti", i.Name); Row("Vendndodhja", i.Location); Row("Investitori", i.Investor); Row("Projektuesi", i.Designer); Row("Inxhinieri konstruktor", i.Engineer); if (i.Checker.Length > 0) Row("Kontrolloi", i.Checker); Row("Faza", i.Phase); Row("Data", i.Date);
        foreach (var (no, title, body) in new (string, string, Action<Chapter>)[]
        {
            ("1", "Të përgjithshme", b.General), ("2", "Normat dhe programet", b.Codes), ("3", "Materialet", b.Materials), ("4", "Toka dhe themeli", b.Soil), ("5", "Ngarkesat", b.LoadsCh), ("6", "Veprimi sizmik", b.Quake), ("7", "Kombinimet e ngarkesave", b.Combos), ("8", "Modeli llogaritës", b.ModelCh),
            ("9", "Rregullsia e ndërtesës", b.Regularity), ("10", "Analiza modale", b.Modal), ("11", "Forcat sizmike dhe zhvendosjet", b.Forces), ("12", "Dimensionimi", b.Design), ("13", "Themelet", b.Foundations), ("14", "Sasitë", b.Amounts), ("15", "Përfundimi", c => b.End(c, d)),
            ("A", "Shtojca A – Planet e strukturave", b.Plans), ("B", "Shtojca B – Kontrolli i të gjitha elementeve", b.AllChecks), ("C", "Shtojca C – Diagramat e forcave", b.Diagrams), ("D", "Shtojca D – Të dhënat hyrëse të analizës", b.Inputs),
        })
        {
            if (b._in.Skip.Contains(no)) continue; step?.Invoke(title); var c = new Chapter { No = no, Title = title.StartsWith("Shtojca", StringComparison.Ordinal) ? title[(title.IndexOf('–') + 2)..] : title, NewPage = no is "1" or "12" || !char.IsDigit(no[0]) };
            // një kapitull që dështon nuk e ndal raportin: del me gabimin e vet
            if (!Guard.Try(b._log, $"Raporti, kapitulli {no}", () => body(c))) c.Add(new Todo("ky kapitull nuk u ndërtua; shih shënimet e programit.")); if (c.Blocks.Count > 0) d.Chapters.Add(c);
        }
        Guard.Try(b._log, "Raporti, pamja 3D", () => d.Front = ReportCharts.Structure(p, b._r)); return d;
    }

    // ================================================================= të përbashkëta

    static string N(double v, int dec = 0) { v = Math.Round(v, dec); return (v == 0 ? 0 : v).ToString("#,##0" + (dec > 0 ? "." + new string('0', dec) : ""), System.Globalization.CultureInfo.InvariantCulture).Replace(",", " "); }
    static string F(double v, string f = "0.##") => Num.F(v, f);
    static string Cm(double mm) => F(mm / 10, "0.#");
    static string Kn(double v) => N(v, Math.Abs(v) < 100 ? 1 : 0);
    static Table Tab(string caption, string heads, string aligns, double[] w, IEnumerable<string[]> rows, params int[] strong) => new(caption, heads.Split('|'), w, aligns, rows.ToList(), strong);
    static string Lv(Level l) => $"{PlanTowers.Short(l)} ({Num.Level(l.Elev)})";
    static string Okay(bool ok) => ok ? "✓ kalon" : "✗ nuk kalon";
    static string Okay(CheckLine l) => l.Ok && l.Warn ? "! vërejtje" : Okay(l.Ok);
    void Need(Chapter c, string key, string text) { if (_in[key].Length == 0) c.Add(new Todo(text)); }
    const string NoAnalysis = "analiza te MIDAS nuk është marrë ende. Dërgo modelin te hapi 5 dhe merr rezultatet te hapi 6; kapitulli mbushet vetë.";

    Centers Cen => _cen ??= Centers.Of(_p, _r);
    StructModel Model => _model ??= StructModel.Of(_p, _r);
    /// <summary>A janë forcat e këtij projekti; null kur nuk ka analizë.</summary>
    MidasStale? Stale => _f is null ? null : _stale ??= _f.Since(_p, _r, Model);
    /// <summary>Forcat e një modeli tjetër thuhen te çdo kapitull që i përdor.</summary>
    void Staleness(Chapter c) { if (Stale is not { Text.Length: > 0 } s) return; string t = char.ToUpper(s.Text[0]) + s.Text[1..]; if (s.Known) c.Add(new Verdict(false, t + ".")); else c.Add(new Todo(s.Text + ". Ridërgo te MIDAS për siguri.")); }
    List<ConcreteItem> Conc => _conc ??= ConcreteTakeoff.Of(_p, _r);
    List<QuantityPart> Steel => _steel ??= Quantities.All(_p, _r, _log, asSheets: true);
    List<LoadPlan> Load => _loads ??= _floors.SelectMany(fl => fl.Levels.Concat(fl.Twins).Select(lv => (fl, lv))).Where(x => x.fl.Slabs.Any(s => s.Kind is not (SlabKind.Raft or SlabKind.Pit or SlabKind.Cap or SlabKind.Footing))).Select(x => LoadPlan.Of(_p, x.fl, x.lv, _r)).OrderByDescending(l => l.Level.Elev).ToList();
    static double Kg(QuantityPart q) => q.Sched.Rows.Sum(b => Urim.KgPerM(b.Dia) * b.LengthMm / 1000 * b.PerElement * b.Elements);
    /// <summary>Kati tip: ai që përsëritet më shumë, dhe mes të barabartëve ai me më shumë elemente.</summary>
    PlanSheet.Floor? Typical => _floors.Where(f => !f.Lowest && f.Slabs.Count > 0).OrderByDescending(f => f.Copies).ThenByDescending(f => f.Cuts.Count + f.Beams.Count).FirstOrDefault();
    double Height => _levels.Count > 1 ? _levels[^1].Elev - _levels[0].Elev : 0;

    /// <summary>Driftet e çdo kati te kolona më e lëvizshme, X dhe Y veç (EC8 4.3.4, 4.4.3.2).</summary>
    List<(string Level, double Z, double H, double X, double Y)> Drift
    {
        get
        {
            if (_drift is not null) return _drift; var res = new Dictionary<string, (string Level, double Z, double H, double X, double Y)>(); var mix = _f?.Mixes.Where(c => c.Seismic).ToList(); if (_f is null || mix is null || mix.Count == 0) return _drift = new(); double nu = Nu;
            foreach (var e in _p.Of(Cat.Column))
            {
                if (!_f.Members.TryGetValue(e.Id, out var m) || m.D is null) continue; double h = Math.Abs(m.S[^1] - m.S[0]); if (h < 1000) continue; double z = Math.Max(e.P1.Z, e.P2.Z); var l = PlanSheet.LevelOf(z, _levels); string n = l is null ? Num.Level(z) : PlanTowers.Short(l);
                double x = _f.Q * mix.Max(c => c.Move(m, 0)) * nu / h, y = _f.Q * mix.Max(c => c.Move(m, 1)) * nu / h; res[n] = res.TryGetValue(n, out var w) ? (n, z, x > w.X || y > w.Y ? h : w.H, Math.Max(x, w.X), Math.Max(y, w.Y)) : (n, z, h, x, y);
            }
            return _drift = res.Values.OrderBy(d => d.Z).ToList();
        }
    }
    double Nu => _f?.GammaI > 1.1 ? 0.4 : 0.5;

    // ================================================================= 1. Të përgjithshme

    void General(Chapter c)
    {
        var i = _p.Info; int over = _levels.Count(l => l.Elev > 100), under = _levels.Count(l => l.Elev < -500); var wr = Walls.Build(_p, _r, pools: false); int cores = wr.Assemblies.Count(a => wr.SheetOf(a.Stacks[0]) == WallKind.Core); var kinds = _p.Of(Cat.Slab).Select(PlanSheet.KindOf).ToHashSet(); var found = FoundText();
        string sys = _p.Of(Cat.Wall).Any() && _p.Of(Cat.Column).Any() ? $"sistem i përzier me {(_p.Of(Cat.Beam).Any() ? "korniza (kolona dhe trarë)" : "kolona, soleta pa trarë")} dhe mure betonarme" : _p.Of(Cat.Wall).Any() ? "sistem me mure betonarme" : "sistem me korniza betonarme";
        c.P($"Ky raport përshkruan strukturën mbajtëse të objektit **{(i.Object.Length > 0 ? i.Object : i.Name)}**{(i.Location.Length > 0 ? ", " + i.Location : "")}: të dhënat e projektimit, ngarkesat, analizën, dimensionimin dhe sasitë. Numrat vijnë nga i njëjti model me të cilin janë nxjerrë fletët e projektit.");
        c.P($"Struktura është {sys}, e derdhur në vend, me lartësi {F(Height / 1000, "0.00")} m nga {Num.Level(_levels.FirstOrDefault()?.Elev ?? 0)} deri në {Num.Level(_levels.LastOrDefault()?.Elev ?? 0)}{(under > 0 ? $", me {under} {(under == 1 ? "nivel" : "nivele")} nën tokë" : "")}.{(cores > 0 ? $" {(cores == 1 ? "Kafazi i ashensorit merr" : $"{cores} kafazet e ashensorit marrin")} pjesën më të madhe të forcave horizontale." : "")} {found}");
        var area = Load.Sum(l => l.Area); double v = Conc.Where(x => x.What != ConcreteTakeoff.Lean).Sum(x => x.Volume), kg = Steel.Sum(Kg);
        c.Add(new Facts(new[] { ("Përdorimi", _in["perdorimi"]), ("Nivelet", $"{_levels.Count}, nga {_levels.FirstOrDefault()?.Name} deri në {_levels.LastOrDefault()?.Name}"), ("Sipërfaqja e soletave", $"{N(area)} m²"), ("Klasa e duktilitetit", _r.Class == Ductility.DCH ? "DCH (e lartë)" : "DCM (e mesme)"), ("Betoni gjithsej", $"{N(v, 1)} m³"), ("Hekuri gjithsej", $"{N(kg / 1000, 1)} t ({N(kg / Math.Max(v, 1))} kg/m³)") }));
        var rows = _levels.AsEnumerable().Reverse().Select(l => { var fl = _floors.FirstOrDefault(f => f.Has(l)); var up = _levels.FirstOrDefault(x => x.Elev > l.Elev + 100 && x.Tower == l.Tower); return new[] { l.Name, Num.Level(l.Elev), up is null ? "–" : F((up.Elev - l.Elev) / 1000, "0.00"), fl is null ? "–" : $"{fl.Cuts.Count(x => x.Column && !x.Below)}", fl is null ? "–" : $"{fl.Cuts.Count(x => !x.Column && !x.Below)}", fl is null ? "–" : $"{fl.Beams.Count}", Load.FirstOrDefault(x => x.Level.Id == l.Id) is { } lp ? N(lp.Area, 1) : "–" }; });
        c.Add(Tab("Katet dhe elementet e tyre", "Niveli|Kuota (m)|Lartësia (m)|Kolona|Mure|Trarë|Soleta (m²)", "lrrrrrr", new[] { 3.0, 1.4, 1.6, 1.2, 1.1, 1.1, 1.6 }, rows));
        c.P($"Llojet e soletave: {string.Join(", ", kinds.Where(k => k is not (SlabKind.Raft or SlabKind.Pit or SlabKind.Cap or SlabKind.Footing)).Select(SlabName).Distinct().DefaultIfEmpty("–"))}. Planet e plota janë te Shtojca A dhe te fletët K-SP."); Need(c, "perdorimi", "përdorimi i ndërtesës (p.sh. banim me shërbime në katin përdhe).");
    }
    static string SlabName(SlabKind k) => k switch { SlabKind.Ramp => "rampë", SlabKind.Pool => "pllaka e pishinës", SlabKind.HollowCore => "panele alveolare", SlabKind.Predalle => "predalla", SlabKind.Deck => "soletë kompozite mbi llamarinë", SlabKind.Waffle => "soletë kasetonë", SlabKind.Voided => "soletë me boshllëqe", _ => k.ToString().Contains("Joist", StringComparison.Ordinal) || k.ToString().Contains("Rib", StringComparison.Ordinal) ? "soletë me traveta" : "soletë monolite" };
    string FoundText()
    {
        var l = new List<string>(); var k = _p.Elements.Where(e => e.Cat is Cat.Foundation or Cat.Slab).Select(PlanSheet.KindOf).ToHashSet(); int piles = Model.Piles; if (k.Contains(SlabKind.Raft)) { var t = _p.Elements.Where(e => PlanSheet.KindOf(e) == SlabKind.Raft).Select(e => e.B).Distinct().OrderByDescending(x => x).ToList(); l.Add($"pllakë themeli me trashësi {string.Join(" / ", t.Select(Cm))} cm"); }
        if (k.Contains(SlabKind.Footing)) l.Add("themele të veçuara dhe shirit"); if (piles > 0) l.Add($"{piles} pilota{(k.Contains(SlabKind.Cap) ? " me koka mbi pilota" : "")}"); return l.Count == 0 ? "" : $"Themeli: {string.Join(", ", l)}.";
    }

    // ================================================================= 2. Normat

    void Codes(Chapter c)
    {
        c.P("Projektimi bazohet te Eurokodet strukturore. Vlerat që lihen për anekset kombëtare janë ato të zgjedhura te rregullat e projektit dhe jepen në kapitujt përkatës.");
        c.Add(Tab("Normat e përdorura", "Norma|Përmbajtja|Ku përdoret", "lll", new[] { 1.5, 3.4, 3.0 }, new[]
        {
            new[] { "EN 1990", "Bazat e projektimit", "kombinimet, kapitulli 7" }, new[] { "EN 1991-1-1", "Peshat dhe ngarkesat e përdorimit", "kapitulli 5" }, new[] { "EN 1991-1-3", "Ngarkesa nga bora", "kapitulli 5" }, new[] { "EN 1991-1-4", "Veprimi i erës", "kapitulli 5" },
            new[] { "EN 1992-1-1", "Strukturat prej betoni", "dimensionimi dhe detajet, kapitulli 12" }, new[] { "EN 1997-1", "Projektimi gjeoteknik", "themelet, kapitulli 13" }, new[] { "EN 1998-1", "Projektimi për rezistencë ndaj tërmetit", "kapitujt 6, 9–12" }, new[] { "EN 1998-5", "Themelet dhe strukturat mbajtëse në tërmet", "trarët lidhës, kapitulli 13" },
        }));
        c.Add(new Facts(new[] { ("Modeli dhe armimi", $"VAEKU struct {typeof(ReportBuilder).Assembly.GetName().Version?.ToString(3)}"), ("Analiza", _f is null ? "pa analizë të re" : $"MIDAS Gen, rezultatet e marra më {_f.When.ToLocalTime():dd.MM.yyyy HH:mm}"), ("Burimi i modelit", _p.Source.Contains("revit", StringComparison.OrdinalIgnoreCase) ? "Revit" : _p.Source.Contains("midas", StringComparison.OrdinalIgnoreCase) ? "MIDAS" : "vizatuar te VAEKU struct") }));
        c.Add(new Todo("krahaso vlerat e zgjedhura (ngarkesat e përdorimit, ψ, γ, bora, era, a_{g}) me aneksin kombëtar në fuqi ditën e dorëzimit."));
    }

    // ================================================================= 3. Materialet

    void Materials(Chapter c)
    {
        var used = Conc.Where(x => x.What != ConcreteTakeoff.Lean).GroupBy(x => x.Class).OrderBy(g => Eurocode.Fck(g.Key)).ToList();
        c.Add(Tab("Betoni", "Klasa|f_{ck}|f_{cd}|f_{ctm}|E_{cm}|Elementet", "lrrrrl", new[] { 1.3, 0.9, 0.9, 0.9, 1.1, 4 }, used.Select(g => { double k = Eurocode.Fck(g.Key); return new[] { g.Key, F(k), F(k / Eurocode.GammaC * _r.Fcd / (_r.Fck / Eurocode.GammaC), "0.0"), F(Eurocode.Fctm(k), "0.00"), N(StructModel.Ecm(g.Key)), string.Join(", ", g.Select(x => x.Group.ToLowerInvariant()).Distinct()) }; }).Append(new[] { ConcreteTakeoff.LeanClass, "12", "–", "–", "–", "beton i varfër nën themele, 10 cm" })));
        c.Add(new Para("Vlerat në N/mm² (MPa). f_{cd} = f_{ck} / γ_{c} me γ_{c} = 1.50.", true));
        c.Add(Tab("Çeliku i armimit", "Klasa|f_{yk}|f_{yd}|E_{s}|Duktiliteti", "lrrrl", new[] { 1.3, 1, 1, 1.2, 4 }, new[] { new[] { _p.Info.Steel, F(_r.Fyk), F(_r.Fyk / Eurocode.GammaS, "0.0"), "200 000", _p.Info.Steel.EndsWith('C') ? "klasa C, e lejuar për elementet parësore sizmike" : "kontrollo klasën për elementet parësore sizmike" } }));
        var i = _p.Info; c.Add(Tab("Shtresa mbrojtëse e betonit (nominale)", "Elementi|c_{nom} (mm)", "lr", new[] { 3, 1.2 }, new[] { ("Themelet", i.CoverFoundation), ("Kolonat", i.CoverColumn), ("Trarët", i.CoverBeam), ("Muret", i.CoverWall), ("Soletat", i.CoverSlab) }.Select(x => new[] { x.Item1, F(x.Item2) }))); c.Add(new Facts(new[] { ("Klasa e ekspozimit", _in["ekspozimi"]), ("Rezistenca ndaj zjarrit", _in["zjarri"]) })); Need(c, "ekspozimi", "klasa e ekspozimit e çdo grupi elementesh (EC2 4.2) dhe rezistenca ndaj zjarrit.");
    }

    // ================================================================= 4. Toka

    void Soil(Chapter c)
    {
        c.P($"{FoundText()} Karakteristikat e tokës më poshtë janë ato me të cilat është llogaritur themeli."); bool piles = Model.Piles > 0;
        var l = new List<(string, string)> { ("Studimi gjeologjik", _in["gjeologjia"]), ("Shtresat", _in["shtresat"]), ("Kategoria e tokës (EC8 3.1.2)", $"{_r.GroundType}, S = {F(_r.SoilS)}"), ("Presioni i lejuar", $"{N(_r.SoilAllow)} kPa"), ("Koeficienti i shtratit k_{s}", $"{N(_r.SoilKs / 1000, 1)} MN/m³"), ("Uji nëntokësor", _in["uji"].Length > 0 ? _in["uji"] : _r.WaterDepth >= 0 ? $"{F(_r.WaterDepth, "0.00")} m nga sipërfaqja" : "") };
        // dy pesha: dheu që shtyn muret e bazamentit dhe dheu mbi themelet e veçuara; del vetëm ajo që hyn në llogari
        bool earth = _r.SoilK0 > 0 && Walls.Build(_p, _r, pools: false).Stacks.Any(s => s.Kind == WallKind.Basement), pads = _p.Elements.Any(e => Footings.IsPad(e) || Footings.IsStrip(e));
        if (earth) l.Add(("Dheu pas mureve të bazamentit", $"γ = {F(_r.SoilGamma)} kN/m³, K_{{0}} = {F(_r.SoilK0)}, mbingarkesa {F(_r.Surcharge)} kPa")); if (pads || !earth) l.Add((earth ? "Dheu mbi themelet" : "Pesha vëllimore", $"{F(_r.SoilWeight)} kN/m³"));
        if (piles) { l.Add(("Aftësia mbajtëse e pilotës Ø60", $"{N(_r.PileCapacity)} kN për L = {F(_r.PileLength / 1000, "0.0")} m")); } l.Add(("Uljet", _in["uljet"])); c.Add(new Facts(l));
        if (Model.Uplift > 0) { bool ok = 0.9 * Model.HeldDown >= Model.Uplift; c.Add(new Verdict(ok, $"Notimi (EC7 2.4.7.4, UPL): ngritja e ujit nën {N(Model.RaftArea, 1)} m² radier është {N(Model.Uplift)} kN; 0.9·G = {N(0.9 * Model.HeldDown)} kN {(ok ? "e mban" : "nuk e mban")}.")); }
        Need(c, "gjeologjia", $"studimi gjeologjik i miratuar: presioni i lejuar{(piles ? ", aftësia mbajtëse e pilotave" : "")}, k_{{s}}, kategoria e tokës dhe uji duhet të vijnë prej tij.");
    }

    // ================================================================= 5. Ngarkesat

    void LoadsCh(Chapter c)
    {
        c.H("Ngarkesat e përhershme"); c.P($"Pesha vetjake e betonit llogaritet nga gjeometria me 25 kN/m³. Mbi soletat shtohen shtresat bashkë me muret ndarëse si ngarkesë e barazvlershme; ku muret ndarëse janë vizatuar, pjesa e tyre hiqet dhe merret pesha e vërtetë.");
        c.Add(new Facts(new[] { ("Shtresat dhe muret ndarëse", $"{F(_r.SlabG2, "0.00")} kN/m², prej tyre muret {F(_r.SlabPartition, "0.00")}"), ("Shtresat e shkallëve", $"{F(_r.StairFinish, "0.00")} kN/m²") }));
        c.H("Ngarkesat e përkohshme"); var uses = Load.SelectMany(l => l.Fields).GroupBy(f => f.Use.Key).Select(g => (U: Loads.Use(g.Key), Q: g.Select(f => f.Q).Distinct().OrderBy(q => q).ToList(), A: g.Sum(f => f.Gross))).OrderByDescending(x => x.A).ToList();
        c.Add(Tab("Ngarkesat e përdorimit (EN 1991-1-1)", "Përdorimi|Kategoria|q_{k} (kN/m²)|ψ_{0}|ψ_{1}|ψ_{2}|Sipërfaqja (m²)", "lcrrrrr", new[] { 3.4, 1.1, 1.4, 0.8, 0.8, 0.8, 1.6 }, uses.Select(x => new[] { x.U.Name, x.U.Cat, string.Join(" / ", x.Q.Select(q => F(q, "0.0#"))), F(x.U.Psi0), F(x.U.Psi1), F(x.U.Psi2), N(x.A, 1) })));
        c.P("Ngarkesa e përkohshme merret njëherësh mbi të gjitha hapësirat. Vendosja vetëm në disa hapësira (EN 1992-1-1, 5.1.3) nuk është rast më vete: te hapësirat e skajit dhe pranë hapësirave me gjatësi shumë të ndryshme momenti në mes mund të dalë më i madh dhe duhet parë veç.");
        var snow = _r.SnowS > 0 ? $"**Bora:** ngarkesa mbi çati s = {F(_r.SnowS, "0.00")} kN/m², ψ_{{0}} = 0.5, ψ_{{2}} = 0." : "**Bora** nuk është marrë."; c.P(snow); c.P(_r.WindVb > 0 ? $"**Era:** shpejtësia bazë v_{{b}} = {F(_r.WindVb)} m/s, terreni {_r.WindTerrain}, sipas X dhe Y, ψ_{{0}} = 0.6, ψ_{{2}} = 0." : "**Era** nuk është marrë.");
        c.H("Ngarkesat sipas katit"); double S(Func<LoadPlan, double> f) => Load.Sum(f); var rows = Load.Select(l => new[] { l.Level.Name, N(l.Area, 1), N(l.Self), N(l.Finish), N(l.Partition), N(l.Live), N(l.Seismic), l.Area > 1 ? F((l.Self + l.Finish + l.Partition + l.Live) / l.Area, "0.0") : "–" }).Append(new[] { "Gjithsej", N(S(l => l.Area), 1), N(S(l => l.Self)), N(S(l => l.Finish)), N(S(l => l.Partition)), N(S(l => l.Live)), N(S(l => l.Seismic)), S(l => l.Area) > 1 ? F(S(l => l.Self + l.Finish + l.Partition + l.Live) / S(l => l.Area), "0.0") : "–" }).ToList();
        c.Add(Tab("Ngarkesat karakteristike mbi soletat e çdo kati (kN)", "Kati|Sipërfaqja (m²)|Soleta G1|Shtresat G2|Muret G3|Përdorimi Q|G + ψ_{2}·Q|kN/m²", "lrrrrrrr", new[] { 2.4, 1.5, 1.3, 1.3, 1.2, 1.5, 1.4, 1 }, rows, rows.Count - 1)); c.Add(new Para("Vetëm soletat dhe çfarë mbajnë. Trarët, kolonat dhe muret betonarme shtohen te masa sizmike (kapitulli 6) dhe te modeli (kapitulli 8). kN/m² = (G + Q) / sipërfaqja.", true));
        if (Typical is { } fl && Load.FirstOrDefault(l => fl.Has(l.Level)) is { } lp && ReportCharts.Loads(fl, lp) is { } fig) c.Add(fig); var bad = Load.SelectMany(l => l.Checks.Where(x => !x.Ok).Select(x => $"{l.Level.Name}: {x.Text}")).Distinct().Take(6).ToList(); if (bad.Count > 0) c.Add(new Verdict(false, "Për t'u parë te ngarkesat: " + string.Join("; ", bad) + "."));
    }

    // ================================================================= 6. Tërmeti

    (double Tb, double Tc, double Td) Corner => _r.Corners;
    List<(string Name, double T, bool X)> MainModes => _f is null ? new() : new[] { (M: _f.Modes.MaxBy(m => m.MassX), X: true), (M: _f.Modes.MaxBy(m => m.MassY), X: false) }.Where(x => x.M is { } m && (x.X ? m.MassX : m.MassY) > 0).Select(x => (x.X ? "T sipas X" : "T sipas Y", x.M!.T, x.X)).ToList();

    void Quake(Chapter c)
    {
        var (tb, tc, td) = Corner; double q = _f?.Q ?? _r.SpectrumQ; c.P("Veprimi sizmik jepet nga spektri i projektimit tip 1 (EN 1998-1, 3.2.2.5), me sjelljen plastike të përfshirë nga faktori q.");
        c.Add(new Facts(new[] { ("Nxitimi i truallit a_{gR}", $"{F(_r.SeismicAg, "0.###")} g"), ("Burimi i vlerës", _in["sizmika"]), ("Faktori i rëndësisë γ_{I}", F(_r.ImportanceI, "0.0#")), ("Kategoria e tokës", $"{_r.GroundType} (S = {F(_r.SoilS)}, T_{{B}} = {F(tb)} s, T_{{C}} = {F(tc)} s, T_{{D}} = {F(td)} s{(_r.SpectrumTB > 0 || _r.SpectrumTC > 0 || _r.SpectrumTD > 0 ? ", nga studimi i sheshit" : "")})"), ("Faktori i sjelljes q", F(_r.SpectrumQ, "0.0#")), ("Klasa e duktilitetit", _r.Class.ToString()), ("Ekscentriciteti rastësor", "±5 % e gjerësisë (4.3.2), si moment përdredhës për çdo kat"), ("Drejtimet", "E_{X} + 0.30·E_{Y} dhe 0.30·E_{X} + E_{Y} (4.3.3.5.1)") }));
        if (_f is not null && (Math.Abs(q - _r.SpectrumQ) > 1e-6 || Math.Abs(_f.GammaI - _r.ImportanceI) > 1e-6)) c.Add(new Verdict(false, $"Analiza e marrë është bërë me q = {F(q)} dhe γ_{{I}} = {F(_f.GammaI)}; rregullat tani kanë q = {F(_r.SpectrumQ)} dhe γ_{{I}} = {F(_r.ImportanceI)}. Analiza duhet përsëritur."));
        double ax = _f?.Axis ?? Model.Axis; if (ax != 0) c.P($"Akset e godinës janë të kthyera {F(ax, "0.0#")}° nga X i planit. Tërmeti E_{{X}} dhe E_{{Y}}, përdredhja rastësore dhe era merren sipas akseve (4.3.3.1(11)): te masat modale dhe te zhvendosjet e këtij raporti X dhe Y janë drejtimet e akseve.");
        if (_f is not null && Math.Abs(_f.Axis - Model.Axis) > 0.5) c.Add(new Verdict(false, $"Analiza e marrë e ka tërmetin {F(_f.Axis, "0.0#")}° nga X i planit, kurse akset e godinës janë {F(Model.Axis, "0.0#")}°: ridërgo te MIDAS."));
        c.Add(ReportCharts.Spectrum(_r, MainModes)); var tiers = (_f is { Tiers.Count: > 0 } fw ? fw.Tiers.Select(x => (Z: x[0], W: x[1])) : Model.Tiers).OrderByDescending(x => x.Z).ToList(); var fl = Cen.Floors.OrderByDescending(x => x.Z).ToList();
        // pesha e modelit që shkon te MIDAS; pa të (ag = 0) ajo e modelit të thjeshtuar, me emrin e saj
        if (tiers.Count > 0) { var rows = tiers.Select(x => new[] { PlanSheet.LevelOf(x.Z, _levels)?.Name ?? Num.Level(x.Z), Num.Level(x.Z), N(x.W), N(x.W / 9.81, 1) }).Append(new[] { "Gjithsej", "", N(tiers.Sum(x => x.W)), N(tiers.Sum(x => x.W) / 9.81, 1) }).ToList(); c.Add(Tab("Masa sizmike e kateve te modeli i analizës, G + ψ_{2}·Q", "Kati|Kuota (m)|Pesha (kN)|Masa (t)", "lrrr", new[] { 3, 1.4, 1.6, 1.4 }, rows, rows.Count - 1)); }
        else if (fl.Count > 0) { var rows = fl.Select(x => new[] { Cen.Name(_p, x), Num.Level(x.Z), N(x.W), N(x.W / 9.81, 1) }).Append(new[] { "Gjithsej", "", N(fl.Sum(x => x.W)), N(fl.Sum(x => x.W) / 9.81, 1) }).ToList(); c.Add(Tab("Masa sizmike e kateve sipas modelit të thjeshtuar, G + ψ_{E}·Q", "Kati|Kuota (m)|Pesha (kN)|Masa (t)", "lrrr", new[] { 3, 1.4, 1.6, 1.4 }, rows, rows.Count - 1)); }
        Need(c, "sizmika", "burimi i a_{gR}: studimi sizmologjik i sheshit ose harta zyrtare e rrezikut sizmik.");
    }

    // ================================================================= 7. Kombinimet

    /// <summary>Përshkrimet e rasteve shkohen te MIDAS pa ë dhe ç; te raporti dalin siç shkruhen.</summary>
    static string Sq(string s) => s.Replace("perkohshme", "përkohshme").Replace("Perdredhja rastesore per", "Përdredhja rastësore për").Replace("ndares", "ndarëse").Replace("Termeti", "Tërmeti");
    static string Psi(double v) => F(v, "0.##");
    void Combos(Chapter c)
    {
        c.P("Kombinimet ndërtohen automatikisht nga rastet e ngarkimit sipas EN 1990 (6.10) dhe EN 1998-1. γ_{G} = 1.35 (1.00 kur ndihmon), γ_{Q} = 1.50. Te kombinimet sizmike shenja ± do të thotë se janë marrë të gjitha shenjat.");
        var cases = _f is { } f ? f.Cases.ToList() : Model.Cases.Select(x => x.Name).Concat(Model.Spectrum.Count > 0 ? new[] { "EX", "EY" } : Array.Empty<string>()).Distinct().ToList(); var all = _f is { } g ? g.Combos.Select(k => (k.Name, k.Kind, Fs: cases.Select((n, i) => k.F[i]).ToArray())).ToList() : Model.Combos.Where(k => k.Kind != "MBESHTJELLESE").Select(k => (k.Name, k.Kind, Fs: cases.Select(n => k.Parts.Where(x => x.Case == n).Sum(x => x.F)).ToArray())).ToList();
        int Rank(string n) => n.StartsWith("G") ? 0 : n.StartsWith("Q") ? 1 : n == "S" ? 2 : n.StartsWith("W") ? 3 : n.StartsWith("E") ? 4 : 5; var show = cases.Select((n, i) => (n, i)).OrderBy(x => Rank(x.n)).ThenBy(x => x.n, StringComparer.Ordinal).ToList(); var desc = Model.Cases.ToDictionary(x => x.Name, x => Sq(x.Desc)); desc.TryAdd("EX", "Tërmeti sipas X (spektri)"); desc.TryAdd("EY", "Tërmeti sipas Y (spektri)"); c.Add(Tab("Rastet e ngarkimit", "Rasti|Përshkrimi|ψ_{0}|ψ_{2}", "llrr", new[] { 1, 4, 0.9, 0.9 }, show.Select(x => x.n).Select(n => { var k = Model.Cases.FirstOrDefault(x => x.Name == n); bool q = k is not null && k.Type is not ("D" or "E"); return new[] { n, desc.GetValueOrDefault(n, "–"), q ? Psi(k!.Psi0) : "–", q ? Psi(k!.Psi2) : "–" }; })));
        foreach (var (kind, name) in new[] { ("SGJK", "Gjendja kufitare e fundit"), ("SIZ", "Gjendja sizmike"), ("SGJP", "Gjendja kufitare e përdorimit") })
        {
            var l = all.Where(x => x.Kind == kind || kind == "SGJP" && x.Kind is not ("SGJK" or "SIZ" or "MBESHTJELLESE")).ToList(); if (l.Count == 0) continue; var cols = show.Where(x => l.Any(k => k.Fs[x.i] != 0)).ToList(); var gr = l.GroupBy(k => string.Join(";", k.Fs.Select(v => Math.Round(Math.Abs(v), 3)))).ToList();
            c.H($"{name} ({l.Count} kombinime)"); c.Add(Tab("", "Kombinimi|" + string.Join("|", cols.Select(x => x.n)), "l" + new string('c', cols.Count), new[] { 2.4 }.Concat(cols.Select(_ => 1.0)).ToArray(), gr.Select(k => new[] { k.Count() == 1 ? k.First().Name : $"{k.First().Name} … {Last(k.Last().Name)}" }.Concat(cols.Select(x => { var v = k.Select(y => y.Fs[x.i]).Distinct().ToList(); return v.All(y => y == 0) ? "" : (v.Any(y => y > 0) && v.Any(y => y < 0) ? "±" : "") + F(v.Count > 1 ? Math.Abs(v[0]) : v[0], "0.0##"); })).ToArray())));
        }
        static string Last(string n) { int i = n.LastIndexOf('-'); return i > 0 ? n[(i + 1)..] : n; }
    }

    // ================================================================= 8. Modeli

    void ModelCh(Chapter c)
    {
        var m = Model; c.P($"Struktura është modeluar në tre përmasa me elemente të fundme: kolonat dhe trarët si shufra, muret, soletat dhe pllaka e themelit si elemente sipërfaqësore me rrjetë {Cm(m.Options.Mesh)} cm. Akset e elementeve lidhen në të njëjtat nyje; ku boshtet nuk përputhen, lidhja është e ngurtë.{(m.Plates.Any(x => x.Skin) ? " Te soletat me traveta në një drejtim ngarkesat shkojnë te trarët, kurse shtresa e betonit mbi blloqe i lidh ata në plan si diafragmë (EN 1998-1, 5.10)." : "")}");
        c.Add(new Facts(new[] { ("Nyjet", N(m.Nodes.Count)), ("Shufrat", $"{N(m.Bars.Count)} ({m.Count(Cat.Column)} kolona, {m.Count(Cat.Beam)} trarë)"), ("Elementet sipërfaqësore", $"{N(m.Plates.Count)} ({m.Count(Cat.Wall)} mure, {m.Count(Cat.Slab) + m.Count(Cat.Foundation)} soleta dhe themele)"), ("Lidhje të ngurta", N(m.Rigids.Count)), ("Mbështetja", m.Springs.Count > 0 ? $"{N(m.Springs.Count)} susta{(m.Piles > 0 ? $" ({m.Piles} pilota)" : $" me k_{{s}} = {F(_r.SoilKs / 1000)} MN/m³")}{(m.Fixed.Count > 0 ? $" dhe {N(m.Fixed.Count)} nyje të ngulura" : "")}" : $"{N(m.Fixed.Count)} nyje të ngulura"), ("Ngurtësia e plasaritur", $"{F(m.Options.Cracked * 100)} % e ngurtësisë elastike (EN 1998-1, 4.3.1(7))"), ("Pesha e modelit", $"{N(m.ModelWeight)} kN") }));
        var (geo, own) = m.WeightCheck; c.P($"Kontrolli i peshës{(m.GroundWeight > 0 && m.ConcreteAbove > 0 ? ", pa themelet" : "")}: betoni i sasive × 25 jep {N(geo)} kN, modeli llogaritës {N(own)} kN, ndryshimi {F((own / Math.Max(geo, 1) - 1) * 100, "+0.0;−0.0")} % (te modeli shufrat dhe pllakat mbivendosen te nyjet, te sasitë jo).");
        Staleness(c); if (_f is { Balance.Count: > 0 } f)
        {
            c.Add(Tab("Shuma e ngarkesave dhe e reaksioneve te MIDAS (kN)", "Rasti|Ngarkesa X|Ngarkesa Y|Ngarkesa Z|Reaksioni X|Reaksioni Y|Reaksioni Z|", "lrrrrrrl", new[] { 1.0, 1.3, 1.3, 1.4, 1.3, 1.3, 1.4, 1.3 }, f.Balance.Select(b => new[] { b.Case }.Concat(b.Load.Select(v => N(v, 1))).Concat(b.Got.Select(v => N(v, 1))).Append(Okay(b.Ok)).ToArray()))); bool ok = f.Balance.All(b => b.Ok); c.Add(new Verdict(ok, ok ? "Reaksionet janë të barabarta me ngarkesat te çdo rast: modeli i mban të gjitha ngarkesat." : "Te një rast reaksionet nuk i barazojnë ngarkesat: modeli duhet parë para se të përdoren rezultatet."));
        }
        else c.Add(new Todo(NoAnalysis)); var open = m.Issues.Where(i => i.Kind != IssueKind.Solved && !i.Accepted).ToList(); if (open.Count > 0) c.Add(new Verdict(false, $"{open.Count} vërejtje të pazgjidhura te modeli: {string.Join("; ", open.Take(4).Select(i => i.Text.TrimEnd('.')))}{(open.Count > 4 ? " …" : "")}.")); if (m.AsLoad.Count > 0) c.Add(new Para($"Si ngarkesa, jo si elemente mbajtëse, janë marrë: {string.Join(", ", m.AsLoad.Distinct().Take(12))}.", true));
    }
}
