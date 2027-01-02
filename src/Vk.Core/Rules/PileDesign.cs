using System.Text.RegularExpressions;
using Vk.Core.Drawing;

namespace Vk.Core.Rules;

/// <summary>Një copë kafazi: shufrat nga Top (sipër, kuota) te Bot, N copë; Foot = këmba e kthyer jashtë në majë (0 = drejt).</summary>
public sealed record CagePiece(double Top, double Bot, int N, double Foot)
{
    public double Len => Top - Bot;
    public double BarLength => Top - Bot + Foot;
}

/// <summary>
/// Pilotat e derdhura në vend (me shpim, CFA) dhe kokat mbi to.
/// <para>
/// Pilota (EC2 9.8.5, EN 1536, EC8-1 5.8.4): gjatësoret As ≥ tab. 9.6N (Ac ≤ 0.5 m² → 0.5 %·Ac; ≤ 1.0 m² → 25 cm²;
/// përndryshe 0.25 %·Ac), ≥ 6 shufra φ ≥ 16, hapi i lirë 100…200 mm; As nga MIDAS kur jep më shumë; në zonën e kokës
/// (10·D) të gjitha shufrat, poshtë saj gjysma kur mjafton. Kafazi në copa ≤ 12 m me mbivendosje l0 (α6 = 1.5); shufrat
/// ankorohen në kokë me lbd (drejt) ose me këmbë kur koka nuk mjafton. Spiralja me hap të dendur në zonën kritike 2D nën
/// kokë (si kolonat DCM: s ≤ min(8φ, 175, D0/2)) dhe ≤ 250 mm jashtë saj; unazat ngurtësuese çdo 2.5 m.
/// Kontrolli: NRd = Ac,red·fck/(γc·kf) + As·fyd, me diametrin e reduktuar të EC2 2.3.4.2(2) dhe kf = 1.1 (2.4.2.5(2)).
/// </para>
/// </summary>
public sealed class PileDesign
{
    /// <summary>Lloji te redaktori dhe vlerat me dorë ("pilotë:id").</summary>
    public const string Kind = "pilotë";
    /// <summary>A u vendos ndonjë vlerë me dorë.</summary>
    public bool Manual { get; set; }
    public string Mark { get; set; } = "PL1";
    public List<string> Ids { get; } = new();
    public int Same => Ids.Count;
    /// <summary>Qendrat e pilotave të këtij tipi në plan (për planin dhe tabelën e piketimit).</summary>
    public List<P2> At { get; } = new();
    public double D { get; init; }
    public double ZHead { get; init; }
    public double ZTip { get; init; }
    public double L => ZHead - ZTip;
    public double Cover { get; init; }
    /// <summary>Koka ose radieri sipër: marka, kuota e sipërme, trashësia dhe futja e pilotës në të.</summary>
    public string CapMark { get; set; } = "";
    public bool UnderRaft { get; set; }
    /// <summary>Marka e gropës së ashensorit që mban pilota ("G1"); bosh = radieri ose koka.</summary>
    public string PitMark { get; set; } = "";
    public double CapTop { get; init; }
    public double CapH { get; init; }
    public double Embed { get; init; }
    public double CapBottom => CapTop - CapH;

    // ngarkesat dhe kontrolli
    public double NEd { get; set; }
    public double NEdMin { get; set; }
    /// <summary>Nën radier: ngarkesa në shfrytëzim dhe aftësia e pilotës nga raporti (<see cref="Urim.PileCap"/>); 0 = nuk dihet ose e kontrollon koka.</summary>
    public double Serve { get; set; }
    public double Allow { get; set; }
    /// <summary>Nën radier: ngarkesa e secilës pilotë të kësaj marke, sipas id-së.</summary>
    public Dictionary<string, Analysis.PileAct> Acts { get; } = new();
    /// <summary>Kombinimi që vendos dhe a vjen ngarkesa nga reaksionet e MIDAS-it (përndryshe nga planet).</summary>
    public string Combo { get; set; } = "";
    public bool Midas { get; set; }
    public double Dred { get; set; }
    public double NRd { get; set; }
    public double AsMin { get; set; }
    public double AsHead { get; set; }
    public double AsLow { get; set; }
    public double AsMidas { get; set; }

    // armimi
    public double Dia { get; set; }
    public int NHead { get; set; }
    public int NLow { get; set; }
    public double HeadZone { get; set; }
    public double ZHeadEnd => ZHead - HeadZone;
    public double Anchor { get; set; }
    public double Foot { get; set; }
    /// <summary>Nga qendra e pilotës te skaji më i afërt i kokës ose radierit: këmba e shufrave nuk del përtej tij.</summary>
    public double Edge { get; set; } = double.MaxValue;
    public double Lap { get; set; }
    public List<CagePiece> Pieces { get; } = new();
    /// <summary>Pozicioni i gjatësoreve të çdo cope (indeksi i copës → shufra në tabelë).</summary>
    public Dictionary<int, PitBar> PieceBar { get; } = new();
    public double DSp { get; set; }
    public double SCr { get; set; }
    public double S { get; set; }
    public double LCr { get; set; }
    public double DRing { get; set; }
    public int Rings { get; set; }
    public int Spacers { get; set; }
    public int Tubes { get; set; }
    /// <summary>Diametri i rrethit të qendrave të gjatësoreve dhe i spirales (mm).</summary>
    public double DBars => D - 2 * Cover - 2 * DSp - Dia;
    public double DSpiral => D - 2 * Cover - DSp;

    public List<PitBar> Bars { get; } = new();
    public List<string> Checks { get; } = new();
    public List<string> Warnings { get; } = new();
    public bool Fail { get; set; }
    public double Weight => Bars.Sum(b => b.Weight) * Same;

    /// <summary>Klasa e betonit kur ndryshon nga ajo e projektit (përndryshe bosh): elementet me klasa të ndryshme janë tipe të ndryshme.</summary>
    public string Concrete { get; init; } = "";
    public string Key => string.Join("|", new[] { D, L, Embed, CapH, Dia, NHead, NLow, DSp, SCr, S, Foot, Anchor }.Select(v => Math.Round(v).ToString()))
                         + "|" + string.Join(";", Pieces.Select(p => $"{Math.Round(p.Len)}:{p.N}:{Math.Round(p.Foot)}")) + (PitMark.Length > 0 ? "|" + PitMark : "") + (Concrete.Length > 0 ? "|" + Concrete : "");

    // ==================================================================================================================
    // njohja
    // ==================================================================================================================

    static readonly Regex PileRx = new(@"PILOT|\bPILE\b|\bPILES\b|\bPAL[IO]\b|MIKROPILOT|MICROPIL", RegexOptions.IgnoreCase);
    static readonly Regex PileMarkRx = new(@"^\s*PL\s*\d", RegexOptions.IgnoreCase);
    public static readonly Regex CapRx = new(@"KOK[EË]|PILE\s*CAP|PLINT|ZATTER|^\s*KK\s*\d", RegexOptions.IgnoreCase);

    public static bool IsPile(Element e) => e.Role == "pilotë";
    public static bool IsCap(Element e) => e.Role == "kokë";

    static bool NamedPile(Element e) => PileRx.IsMatch(e.Type) || PileMarkRx.IsMatch(e.Mark);

    /// <summary>
    /// Gjen pilotat dhe kokat (idempotent): kolonat ose themelet "PILOTA…"/PLn (Revit: kolonë e rrumbullakët "PILOTA D60") dhe
    /// kolonat e MIDAS-it krejt nën nivelin më të ulët bëhen themele me rol "pilotë" (P1 = maja, P2 = koka, B = D);
    /// themelet me kontur që kanë pilota poshtë bëhen "kokë" kur emri është KOKË/PILE CAP/PLINT ose kur janë të vogla
    /// (≤ 80 m²); radieri i madh mbi pilota mbetet radier (radier mbi pilota).
    /// </summary>
    public static void Normalize(VkProject p)
    {
        double zLow = p.Levels.Count > 0 ? p.Levels.Min(l => l.Elev) : double.NaN;
        foreach (var e in p.Elements)
        {
            if (e.Role.Length > 0 || e.Outline.Count >= 3) continue;
            if (e.Cat is not (Cat.Column or Cat.Foundation)) continue;
            double z0 = Math.Min(e.P1.Z, e.P2.Z), z1 = Math.Max(e.P1.Z, e.P2.Z);
            bool below = e.Cat == Cat.Column && !double.IsNaN(zLow) && z1 <= zLow + 100 && z1 - z0 > 2000;
            if (!NamedPile(e) && !below) continue;
            if (z1 - z0 < 1000) continue;
            if (e.P1.Z > e.P2.Z) (e.P1, e.P2) = (e.P2, e.P1);
            double d = e.Profile is { D: > 0 } pr ? pr.D : Math.Max(e.B, e.H);
            if (d <= 0) d = 600;
            e.B = d; e.H = d;
            e.Cat = Cat.Foundation;
            e.Role = "pilotë";
        }
        var piles = p.Elements.Where(IsPile).ToList();
        if (piles.Count == 0) { Footings.Normalize(p); return; }
        foreach (var f in p.Elements.Where(x => x.Cat == Cat.Foundation && x.Outline.Count >= 3 && x.Role.Length == 0))
        {
            if (PlanSheet.KindOf(f) == SlabKind.Pit) continue;
            var poly = f.Outline.Select(q => q.XY).ToList();
            double top = f.Outline.Max(q => q.Z), h = f.B > 0 ? f.B : 600;
            int n = piles.Count(x => Geo.Inside(poly, x.P2.XY) && x.P2.Z <= top + 1 && x.P2.Z >= top - h - 500);
            if (n == 0) continue;
            bool named = CapRx.IsMatch(f.Type) || CapRx.IsMatch(f.Mark);
            bool raftNamed = Regex.IsMatch(f.Type + " " + f.Mark, @"RADIER|RAFT|PLLAK", RegexOptions.IgnoreCase);
            if (named || !raftNamed && Math.Abs(Geo.Area(poly)) <= 80e6) f.Role = "kokë";
        }
        Footings.Normalize(p);
    }

    // ==================================================================================================================
    // projektimi
    // ==================================================================================================================

    /// <summary>Pilotat dhe kokat e projektit: kokat (reaksionet, tërheqëset) dhe pastaj armimi i pilotave.</summary>
    public static (List<PileDesign> Piles, List<CapDesign> Caps) Run(VkProject p, Urim r, List<string>? log = null)
    {
        r = r.For(p.Info);
        Normalize(p);
        var piles = p.Elements.Where(IsPile).ToList();
        if (piles.Count == 0) return (new(), new());
        var caps = CapDesign.Run(p, r, piles, log);
        var reaction = new Dictionary<string, double>(); var pull = new Dictionary<string, double>();
        var capOf = new Dictionary<string, CapDesign>();
        foreach (var c in caps)
            foreach (var (pid, rr) in c.PileIds.Zip(c.R))
            {
                reaction[pid] = Math.Max(reaction.GetValueOrDefault(pid), rr);
                capOf[pid] = c; if (c.Pull > 0) pull[pid] = Math.Max(pull.GetValueOrDefault(pid), c.Pull);
            }
        var rafts = p.Elements.Where(x => x.Cat == Cat.Foundation && x.Outline.Count >= 3 && x.Role.Length == 0 && PlanSheet.KindOf(x) == SlabKind.Raft).ToList();

        var raftLoad = rafts.Count > 0 ? Analysis.PileDemand.Of(p, r) : new();
        var one = new List<PileDesign>(); var pits = PitDesign.Blocks(p, r); var pitMarks = pits.Count > 0 ? PitDesign.Marks(p, r) : new();
        foreach (var e in piles)
        {
            // gropa e ashensorit, koka ose radieri sipër
            var pit = pits.FirstOrDefault(g => g.Holds(e.P2));
            Element? f = pit is not null ? null : p.Elements.FirstOrDefault(x => x.Cat == Cat.Foundation && x.Outline.Count >= 3 && (IsCap(x) || rafts.Contains(x))
                                                        && Geo.Inside(x.Outline.Select(q => q.XY).ToList(), e.P2.XY)
                                                        && e.P2.Z <= x.Outline.Max(q => q.Z) + 1 && e.P2.Z >= x.Outline.Max(q => q.Z) - (x.B > 0 ? x.B : r.DefaultFoundation) - 500);
            double capTop = pit?.Top ?? f?.Outline.Max(q => q.Z) ?? e.P2.Z, capH = pit?.H ?? (f is null ? 0 : f.B > 0 ? f.B : r.DefaultFoundation);
            double embed = f is null && pit is null ? 0 : Math.Max(0, e.P2.Z - (capTop - capH));
            var pd = new PileDesign
            {
                Concrete = ConcreteClass.Own(p.Info, e), D = e.B, ZHead = e.P2.Z, ZTip = e.P1.Z, Cover = r.PileCover, CapTop = capTop, CapH = capH, Embed = embed,
            };
            pd.UnderRaft = pit is not null || f is not null && !IsCap(f); if (pit is not null) pd.PitMark = pitMarks.GetValueOrDefault(pit.Id, "G");
            pd.Ids.Add(e.Id); pd.At.Add(e.P2.XY); if (f is not null) pd.Edge = Geo.DistToPoly(f.Outline.Select(q => q.XY).ToList(), e.P2.XY);
            pd.NEd = Math.Max(e.Req?.NEd ?? 0, reaction.GetValueOrDefault(e.Id));
            pd.NEdMin = e.Req is { NEdMin: not 0 } rq ? rq.NEdMin : pd.NEd;
            if (pd.UnderRaft && raftLoad.TryGetValue(e.Id, out var act)) { pd.NEd = Math.Max(pd.NEd, act.N); pd.NEdMin = Math.Min(pd.NEdMin > 0 ? act.N : pd.NEdMin, act.Min); pd.Serve = act.Serve; pd.Allow = r.PileCap(pd.D, pd.L); pd.Combo = act.Combo; pd.Midas = act.Midas; pd.Acts[e.Id] = act; }
            if (pull.TryGetValue(e.Id, out double up)) pd.NEdMin = Math.Min(pd.NEdMin, -up);   // kolona del në tërheqje nga tërmeti
            pd.AsMidas = e.Req?.AsLong ?? 0;
            if (pit is null && f is not null && !IsCap(f) && pits.FirstOrDefault(g => g.Over(e.P2.XY)) is { } hole) pd.Warnings.Add($"Pilota {e.Id}: koka {Num.Level(e.P2.Z)} del mbi fundin e gropës {pitMarks.GetValueOrDefault(hole.Id, "G")} – ule te {Num.Level(hole.Bottom + r.PileEmbed)}.");
            if (f is null && pit is null) pd.Warnings.Add($"Pilota {e.Id}: pa kokë ose radier sipër – shufrat dalin lbd mbi kokë.");
            else if (e.P2.Z < capTop - capH - 1) pd.Warnings.Add($"Pilota {e.Id}: koka {Num.Level(e.P2.Z)} nën fundin e kokës {Num.Level(capTop - capH)}.");
            Design(pd, r.With(pd.Concrete), e.Req?.AsShear ?? 0, p.Manual.Get(Kind, e.Id));
            p.Chosen[$"{Kind}:{e.Id}"] = pd.Values();
            one.Add(pd);
        }

        // tipet: e njëjta gjeometri dhe armim
        var res = new List<PileDesign>();
        foreach (var g in one.GroupBy(x => x.Key).OrderByDescending(g => g.First().D).ThenByDescending(g => g.First().L).ThenByDescending(g => g.Count()))
        {
            var f = g.First();
            foreach (var o in g.Skip(1)) { f.Ids.AddRange(o.Ids); f.At.AddRange(o.At); foreach (var (id, a) in o.Acts) f.Acts[id] = a; }
            f.NEd = g.Max(x => x.NEd);
            f.NEdMin = g.Min(x => x.NEdMin); if (g.MaxBy(x => x.NEd) is { } top) f.Combo = top.Combo; f.Serve = g.Max(x => x.Serve);
            f.Fail = g.Any(x => x.Fail);
            foreach (var w in g.SelectMany(x => x.Warnings).Distinct()) if (!f.Warnings.Contains(w)) f.Warnings.Add(w);
            Check(f, r.With(f.Concrete));
            res.Add(f);
        }
        for (int i = 0; i < res.Count; i++) res[i].Mark = $"PL{i + 1}";
        int nr = 1;                                     // pozicionet e njëpasnjëshme në të gjitha pilotat (një tabelë për fletë)
        foreach (var pd in res)
        {
            var marks = pd.Ids.Where(capOf.ContainsKey).Select(id => capOf[id].Mark).Distinct().ToList();
            pd.CapMark = pd.PitMark.Length > 0 ? $"gropa {pd.PitMark}" : pd.UnderRaft ? "radieri" : string.Join(", ", marks);
            foreach (var b in pd.Bars) b.Nr = nr++;
        }
        // markat te elementet (plani K-SP dhe tabelat i lexojnë nga aty)
        var byId = p.Elements.ToDictionary(x => x.Id);
        foreach (var pd in res) foreach (var id in pd.Ids) if (byId.TryGetValue(id, out var el)) el.Mark = pd.Mark;
        foreach (var c in caps) foreach (var id in c.Ids) if (byId.TryGetValue(id, out var el)) el.Mark = c.Mark;
        foreach (var c in caps)
            c.PileMark = c.PileIds.Select(id => res.First(x => x.Ids.Contains(id)).Mark).Distinct().ToList() is { Count: 1 } one1 ? one1[0]
                       : string.Join("/", c.PileIds.Select(id => res.First(x => x.Ids.Contains(id)).Mark).Distinct());
        if (log is not null)
        {
            foreach (var pd in res) foreach (var w in pd.Warnings) log.Add($"Pilota {pd.Mark}: {w}");
            log.Add($"Pilotat: {piles.Count} copë në {res.Count} tipe, {caps.Count} tipe kokash ({caps.Sum(c => c.Same)} copë), " +
                    $"{res.Sum(x => x.Weight) + caps.Sum(c => c.Weight):0} kg hekur.");
        }
        return (res, caps);
    }

    /// <summary>Tab. 9.6N e EC2: As,min i pilotave të shpuara.</summary>
    public static double AsMinPile(double d)
    {
        double ac = Math.PI * d * d / 4;
        return ac <= 0.5e6 ? 0.005 * ac : ac <= 1.0e6 ? 2500 : 0.0025 * ac;
    }

    /// <summary>EC2 2.3.4.2(2): diametri i projektimit i pilotave të derdhura pa këmishë.</summary>
    public static double DesignDiameter(double d) => d < 400 ? d - 20 : d <= 1000 ? 0.95 * d : d - 50;

    /// <summary>Vlerat e zgjedhura, në formën që shkruhet te paneli.</summary>
    public Dictionary<string, string> Values() => new()
    {
        ["gjatësoret"] = $"{NHead}Ø{Dia:0}",
        ["poshtë"] = $"{NLow}",
        ["spiralja"] = $"Ø{DSp:0}/{Num.Cm5(SCr)}/{Num.Cm5(S)}",
    };

    static void Design(PileDesign pd, Urim r, double asShear, IReadOnlyDictionary<string, string> man)
    {
        double D = pd.D, c = pd.Cover, fyd = r.Fyd;
        double ac = Math.PI * D * D / 4;
        pd.AsMin = AsMinPile(D);
        double tension = pd.NEdMin < 0 ? -pd.NEdMin * 1000 / fyd : 0;
        pd.AsHead = Math.Max(Math.Max(pd.AsMin, pd.AsMidas), Math.Max(r.PileHeadRho * ac, tension));
        pd.AsLow = Math.Max(pd.AsMin, Math.Max(r.PileLowRho * ac, tension));
        // spiralja: Ø sipas D, ≥ ¼ e gjatësores (EN 1536)
        double dsp0 = r.PileSpiralDia > 0 ? r.PileSpiralDia : D <= 600 ? 8 : D <= 1000 ? 10 : 12;
        double clearMin = D < 450 ? 60 : r.PileClearMin;

        // ---- gjatësoret: Ø më i vogël që nxë me hapin e lirë 100…200 mm; numër çift (gjysma vazhdon poshtë)
        double dia = 0; int n = 0;
        foreach (var d0 in r.PileDia.OrderBy(x => x))
        {
            double dsp = Math.Max(dsp0, SpiralFor(d0));
            double dbc = D - 2 * c - 2 * dsp - d0;
            double per = Math.PI * dbc;
            int nmax = (int)Math.Floor(per / (d0 + clearMin) + 1e-9);
            int nn = Math.Max(r.PileMinBars, (int)Math.Ceiling(pd.AsHead / Urim.Area(d0) - 1e-9));
            nn = Math.Max(nn, (int)Math.Ceiling(per / (d0 + r.PileClearMax) - 1e-9));
            if (nn % 2 == 1 && nn + 1 <= nmax) nn++;
            if (nn <= nmax) { dia = d0; n = nn; pd.DSp = dsp; break; }
        }
        if (n == 0)
        {
            dia = r.PileDia.Max();
            pd.DSp = Math.Max(dsp0, SpiralFor(dia));
            n = Math.Max(r.PileMinBars, (int)Math.Ceiling(pd.AsHead / Urim.Area(dia) - 1e-9));
            pd.Warnings.Add($"As = {pd.AsHead:0} mm² nuk nxë në një rresht me hapin e lirë ≥ {clearMin:0} mm: {n}Ø{dia:0} (rrit D).");
            pd.Fail = true;
        }
        // me dorë: Ø dhe numri i gjatësoreve, Ø e spirales (kontrolli tregon nëse mjaftojnë)
        var mSp = ManualValues.Stirrups(man, "spiralja");
        if (mSp is { } ms0) { pd.DSp = ms0.Dia; pd.Manual = true; }
        if (ManualValues.Bars(man, "gjatësoret") is { } mb)
        {
            dia = mb.D; n = Math.Max(3, mb.N); pd.Manual = true; pd.Fail = false; pd.Warnings.RemoveAll(w => w.Contains("nuk nxë në një rresht"));
            if (mSp is null) pd.DSp = Math.Max(dsp0, SpiralFor(dia));
        }
        if (pd.Manual)
        {
            double clr = Math.PI * (D - 2 * c - 2 * pd.DSp - dia) / n - dia;
            if (n * Urim.Area(dia) < pd.AsHead - 1) { pd.Fail = true; pd.Warnings.Add($"Gjatësoret me dorë {n}Ø{dia:0} = {n * Urim.Area(dia):0} mm² < As = {pd.AsHead:0} mm²."); }
            if (clr < clearMin - 1) { pd.Fail = true; pd.Warnings.Add($"Hapi i lirë i gjatësoreve {clr:0} mm < {clearMin:0} mm: betoni nuk kalon."); }
            if (clr > r.PileClearMax + 1) pd.Warnings.Add($"Hapi i lirë i gjatësoreve {clr:0} mm > {r.PileClearMax:0} mm.");
        }
        pd.Dia = dia; pd.NHead = n;
        double dbcF = D - 2 * c - 2 * pd.DSp - dia;
        // poshtë zonës së kokës: gjysma e shufrave kur mjafton (≥ 6, As, hapi i lirë ≤ 200)
        int half = n / 2;
        pd.NLow = n % 2 == 0 && half >= r.PileMinBars && half * Urim.Area(dia) >= pd.AsLow - 1e-6
                  && Math.PI * dbcF / half - dia <= r.PileClearMax ? half : n;
        if (ManualValues.Int(man, "poshtë") is { } ml && ml > 0)
        {
            pd.NLow = Math.Min(ml, n); pd.Manual = true;
            if (pd.NLow * Urim.Area(dia) < pd.AsLow - 1) { pd.Fail = true; pd.Warnings.Add($"Poshtë zonës së kokës {pd.NLow}Ø{dia:0} = {pd.NLow * Urim.Area(dia):0} mm² < As = {pd.AsLow:0} mm²."); }
        }
        pd.HeadZone = Math.Min(pd.L, Num.Up(r.PileHeadZone * D, 50));
        if (pd.NLow == n) pd.HeadZone = pd.L;

        // ---- ankorimi në kokë: drejt lbd ose me këmbë kur koka nuk mjafton
        pd.Lap = r.Lap(dia);
        double lbd = Num.Up(Eurocode.Anchorage(dia, r.Fck, r.Fyk, bent: false), 50);
        double zTop;
        if (pd.CapH > 0)
        {
            double avail = Num.Down(pd.CapH - 50 - 2 * r.CapMeshDia - 20, 10);
            if (lbd <= avail) { pd.Anchor = lbd; pd.Foot = 0; }
            else
            {
                pd.Anchor = avail;
                // këmba del jashtë kafazit: pranë skajit të kokës shkurtohet që të mbetet brenda betonit (të paktën harku + 5Ø drejt)
                double free = pd.Edge < 1e6 ? Num.Down(pd.Edge - pd.DBars / 2 - 50, 50) : double.MaxValue, least = Num.Up((dia <= 16 ? 8 : 9.5) * dia, 10);
                pd.Foot = Math.Min(r.Foot(dia), Math.Max(free, least));
                double lbent = Eurocode.Anchorage(dia, r.Fck, r.Fyk, bent: true);
                if (avail + pd.Foot < lbent) pd.Warnings.Add($"Ankorimi në kokë {Num.Cm(avail)}+{Num.Cm(pd.Foot)} cm < lbd {Num.Cm(lbent)} cm: rrit h e kokës.");
            }
            zTop = pd.CapBottom + pd.Anchor;
        }
        else { pd.Anchor = lbd; zTop = pd.ZHead + lbd; }
        double zBot = pd.ZTip + c;

        // ---- kafazi në copa ≤ 12 m me mbivendosje l0 (të gjitha shufrat në një prerje: α6 = 1.5)
        double total = zTop - zBot, S = r.StockLength, lap = pd.Lap;
        int k = Math.Max(1, (int)Math.Ceiling((total + pd.Foot - lap) / (S - lap) - 1e-9));
        double lp;
        while (true)
        {
            lp = Num.Up((total + (k - 1) * lap) / k, 50);
            if (lp + pd.Foot <= S || k > 20) break;
            k++;
        }
        // copat e barabarta: e para nga lart, e fundit deri te maja; mbivendosja del ≥ l0
        if (k == 1) lp = Num.Up(total, 10);
        double step = k > 1 ? (total - lp) / (k - 1) : 0;
        for (int i = 0; i < k; i++)
        {
            double top = i == k - 1 && k > 1 ? zBot + lp : zTop - i * step;
            double bot = top - lp;
            if (i == k - 1) bot = zBot;
            int nn = top > pd.ZHeadEnd + 1 ? n : pd.NLow;
            pd.Pieces.Add(new CagePiece(top, bot, nn, i == 0 ? pd.Foot : 0));
        }
        if (k > 1) pd.Lap = Math.Round(lp - step);

        // ---- spiralja: zona kritike 2D nën kokë (EC8-1 5.8.4(1)P, si kolonat DCM), pastaj ≤ 250 mm
        double d0c = pd.DSpiral;
        pd.LCr = Math.Min(pd.L, Num.Up(r.PileCritZone * D, 50));
        pd.SCr = Math.Max(50, Num.Down(Math.Min(Math.Min(8 * dia, 175), d0c / 2), 25));
        // ngujimi i kokës si te zona kritike e kolonës: ωwd = 4·Asp·fyd/(s·D0·fcd) ≥ 0.08 (EC8-1 5.4.3.2.2(9))
        double sW = 4 * Urim.Area(pd.DSp) * r.Fyd / (0.08 * d0c * r.Fcd); if (sW < pd.SCr) pd.SCr = Math.Max(50, sW >= 75 ? Num.Down(sW, 5) : Num.Down(sW, 25));
        pd.S = Math.Max(pd.SCr, Num.Down(Math.Min(Math.Min(20 * dia, D), Math.Min(400, r.PileSpiralMax)), 25));
        if (asShear > 0)
        {
            // Asw/s i spirales: dy degë për prerje
            double need = asShear, have = 2 * Urim.Area(pd.DSp) * 1000 / pd.S;
            if (have < need) pd.S = Math.Max(pd.SCr, Num.Down(2 * Urim.Area(pd.DSp) * 1000 / need, 25));
        }
        if (mSp is { } msp)
        {
            double sc0 = pd.SCr, s0 = pd.S;
            pd.SCr = msp.SCrit; pd.S = msp.SNormal;
            if (pd.SCr > sc0 + 1) { pd.Fail = true; pd.Warnings.Add($"Spiralja në zonën kritike /{Num.Cm5(pd.SCr)} cm > {Num.Cm5(sc0)} cm (EC8-1 5.8.4)."); }
            if (pd.S > s0 + 1) { pd.Fail = true; pd.Warnings.Add($"Spiralja jashtë zonës kritike /{Num.Cm5(pd.S)} cm > {Num.Cm5(s0)} cm."); }
        }

        // ---- unazat ngurtësuese dhe distancuesit
        pd.DRing = D <= 1000 ? 16 : 20;
        pd.Rings = pd.Pieces.Sum(q => Math.Max(2, (int)Math.Floor(q.Len / r.PileRingSpacing) + 1));
        pd.Spacers = 4 * ((int)Math.Ceiling(pd.L / 3000.0) + 1);
        pd.Tubes = D <= 600 ? 2 : D <= 1200 ? 3 : 4;

        Positions(pd, r);
    }

    static double SpiralFor(double dl)
    {
        double q = Math.Max(6, dl / 4);
        return q <= 8 ? 8 : q <= 10 ? 10 : q <= 12 ? 12 : 14;
    }

    static void Positions(PileDesign pd, Urim r)
    {
        pd.Bars.Clear();
        // gjatësoret: copat e njëjta (numër, gjatësi, këmbë) një pozicion
        pd.PieceBar.Clear();
        foreach (var g in pd.Pieces.GroupBy(q => (q.N, L: Math.Round(q.Len), F: Math.Round(q.Foot))))
        {
            var q = g.First();
            double lv = Num.Up(q.Len, 10), l = Num.Up(q.BarLength, 50);
            if (q.Foot > 0) lv = l - q.Foot;
            var sk = q.Foot > 0 ? new List<P2> { new(0, 0), new(0, lv), new(q.Foot, lv) } : new List<P2> { new(0, 0), new(0, l) };
            pd.Bars.Add(new PitBar
            {
                Name = "gjatësore", Shape = q.Foot > 0 ? "L" : "drejt", Dia = pd.Dia, Count = q.N * g.Count(), Length = l, Sketch = sk,
                Text = q.Foot > 0 ? $"{Num.Cm(lv)}+{Num.Cm(q.Foot)}" : Num.Cm(l),
                Note = pd.Pieces.Count == 1 || g.Count() == pd.Pieces.Count ? (pd.Pieces.Count > 1 ? $"{pd.Pieces.Count} copa" : "")
                     : g.Key.N == pd.NHead && pd.NLow < pd.NHead ? "kafazi i kokës" : pd.Pieces.IndexOf(q) == 0 ? "kafazi i sipërm" : "kafazi i poshtëm",
            });
            foreach (var qq in g) pd.PieceBar[pd.Pieces.IndexOf(qq)] = pd.Bars[^1];
        }
        // spiralja: zona kritike dhe pjesa tjetër (1 spirë e sheshtë në çdo skaj)
        double dsc = pd.DSpiral, per = Math.PI * dsc;
        double Spir(double len, double s) => Num.Up((len / s + 2) * Math.Sqrt(per * per + s * s), 50);
        var circle = Geo.CirclePts(new P2(0, 0), dsc / 2, 24);
        pd.Bars.Add(new PitBar
        {
            Name = "spirale kritike", Shape = "spirale", Role = BarRole.Stirrup, Dia = pd.DSp, Spacing = pd.SCr, Count = 1,
            Length = Spir(pd.LCr, pd.SCr), Sketch = circle, Text = $"Ø{Num.Cm5(dsc + pd.DSp)}",
            Note = $"{Num.Cm(pd.LCr)} cm nën kokë",
        });
        // pjesa tjetër: një spirale për çdo copë kafazi (brenda trupit të pilotës), copat e njëjta një pozicion
        var rest = new List<double>();
        for (int i = 0; i < pd.Pieces.Count; i++)
        {
            var q = pd.Pieces[i];
            double body = Math.Min(q.Top, pd.ZHead) - Math.Max(q.Bot, pd.ZTip + pd.Cover) - (i == 0 ? pd.LCr : 0);
            if (body > 100) rest.Add(body);
        }
        foreach (var g in rest.GroupBy(x => Num.Up(x, 100)).OrderByDescending(g => g.Key))
            pd.Bars.Add(new PitBar
            {
                Name = "spirale", Shape = "spirale", Role = BarRole.Stirrup, Dia = pd.DSp, Spacing = pd.S, Count = g.Count(),
                Length = Spir(g.Key, pd.S), Sketch = circle, Text = $"Ø{Num.Cm5(dsc + pd.DSp)}",
                Note = rest.Count > 1 ? $"{Num.Cm(g.Key)} cm, një për copë" : "",
            });
        // unazat ngurtësuese brenda gjatësoreve (të salduara, mbivendosje 10Ø)
        double dr = pd.DBars - pd.Dia - pd.DRing;
        pd.Bars.Add(new PitBar
        {
            Name = "unazë", Shape = "rreth", Role = BarRole.Stirrup, Dia = pd.DRing, Spacing = r.PileRingSpacing, Count = pd.Rings,
            Length = Num.Up(Math.PI * dr + 10 * pd.DRing, 50), Sketch = Geo.CirclePts(new P2(0, 0), dr / 2, 24),
            Text = $"Ø{Num.Cm5(dr + pd.DRing)}", Note = "unazë ngurtësuese",
        });
    }

    static void Check(PileDesign pd, Urim r)
    {
        pd.Checks.Clear();
        double fcdp = r.AlphaCc * r.Fck / (Eurocode.GammaC * r.PileKf);
        pd.Dred = DesignDiameter(pd.D);
        double acr = Math.PI * pd.Dred * pd.Dred / 4, asP = pd.NHead * Urim.Area(pd.Dia), asL = pd.NLow * Urim.Area(pd.Dia);
        pd.NRd = (acr * fcdp + asP * r.Fyd) / 1000;
        pd.Checks.Add($"As,min (EC2 tab. 9.6N) = {pd.AsMin:0} mm²" + (pd.AsMidas > 0 ? $", MIDAS {pd.AsMidas:0} mm²" : "") +
                      $"; koka {pd.NHead}Ø{pd.Dia:0} = {asP:0} mm²" + (pd.NLow < pd.NHead ? $", poshtë {pd.NLow}Ø{pd.Dia:0} = {asL:0} mm²." : "."));
        if (pd.NEd > 0)
        {
            bool ok = pd.NEd <= pd.NRd;
            pd.Checks.Add($"NEd = {pd.NEd:0} kN ≤ NRd = {pd.NRd:0} kN (Ø red. {Num.Cm(pd.Dred)} cm, fcd = fck/(1.5·{Num.F(r.PileKf)})): " + (ok ? "kalon." : "NUK KALON – rrit D."));
            if (!ok) { pd.Fail = true; pd.Warnings.Add($"NEd {pd.NEd:0} kN > NRd {pd.NRd:0} kN: rrit D."); }
        }
        else pd.Warnings.Add("Pa NEd (as nga MIDAS, as nga kolonat sipër kokës): u kontrollua vetëm armimi minimal.");
        if (pd.Serve > 0 && pd.Allow > 0)
        {
            bool ok = pd.Serve <= pd.Allow + 0.5; string from = pd.Midas ? "reaksioni nga MIDAS" : "ngarkesat e planeve mbi pllakën me susta";
            pd.Checks.Add($"Aftësia e pilotës: {pd.Serve:0} kN në shfrytëzim ({from}) {(ok ? "≤" : ">")} {pd.Allow:0} kN (raporti gjeologjik, rregulli RP-08): " + (ok ? "kalon." : "NUK KALON."));
            if (!ok) { pd.Fail = true; pd.Warnings.Add($"Pilota mban {pd.Serve:0} > {pd.Allow:0} kN në shfrytëzim: shto pilota ose zgjati."); }
        }
        if (pd.NEdMin < 0)
            pd.Checks.Add($"Tërheqja NEd,min = {pd.NEdMin:0} kN: As ≥ {-pd.NEdMin * 1000 / r.Fyd:0} mm² në gjithë gjatësinë.");
    }
}

/// <summary>Brezi i tërheqëseve mbi një vijë pilotash (koordinata lokale të kokës).</summary>
public sealed class CapBand
{
    /// <summary>Drejtimi (njësi) dhe një pikë e vijës; Width = gjerësia e brezit; T = forca (kN).</summary>
    public P2 Dir { get; init; }
    public P2 Through { get; init; }
    public double Width { get; set; }
    public double WMax { get; set; }
    public double AsReq { get; set; }
    public double T { get; set; }
    /// <summary>Largësia e vijës nga origjina, pingul me drejtimin (qendra e brezit).</summary>
    public double Offset => Through.Dot(Dir.Perp);
    public double Dia { get; set; }
    public int N { get; set; }
    public double S { get; set; }
    /// <summary>"u", "v" ose "anë" (koka me 3 pilota).</summary>
    public string Kind { get; init; } = "u";
    public int Nr { get; set; }
}

/// <summary>
/// Koka mbi pilota (EC2 9.8.1, 6.5): modeli shtyllë–tërheqëse nga kolona te çdo pilotë (z = 0.9d, nyja e kolonës b/4 nga
/// qendra), forca horizontale H = R·l/z; tërheqëset të përqendruara në breza mbi vijat e pilotave (1.5D të gjerë): 2 pilota
/// – një brez; 3 – brezat në tri anët (ekuilibri i nyjës te pilota); 4 e më shumë – brezat mbi çdo rresht dhe kolonë
/// pilotash; rrjeta Ø16/20 poshtë e sipër si U (e njëjta formë, krahët deri te faqja tjetër) dhe kurora anësore të mbyllura.
/// Kontrollet: këndi i shtyllës θ ≥ 40°, nyjet (σ ≤ ν'fcd te kolona, ≤ 0.85ν'fcd te pilota), prerja te faqja e kolonës me
/// β = av/2d (EC2 6.2.2(6)), dalja nga faqja e pilotës dhe hapi i pilotave.
/// </summary>
public sealed class CapDesign
{
    /// <summary>Klasa e betonit kur ndryshon nga ajo e projektit (përndryshe bosh): elementet me klasa të ndryshme janë tipe të ndryshme.</summary>
    public string Concrete { get; init; } = "";
    /// <summary>Lloji te redaktori dhe vlerat me dorë ("kokë:id").</summary>
    public const string Kind = "kokë";
    public bool Manual { get; set; }
    public string Mark { get; set; } = "KK1";
    public List<string> Ids { get; } = new();
    public int Same => Ids.Count;
    public string PileMark { get; set; } = "";
    /// <summary>Korniza lokale: origjina (qendra e konturit) dhe boshti u (global).</summary>
    public P2 O { get; init; }
    public P2 U { get; init; }
    public P2 V => U.Perp;
    public List<P2> Outline { get; init; } = new();
    public double H { get; init; }
    public double ZTop { get; init; }
    public double Cover { get; init; }
    public double CoverBot { get; init; }
    public double Embed { get; init; }
    public double PileD { get; init; }
    public List<P2> Piles { get; init; } = new();
    public List<string> PileIds { get; init; } = new();
    public List<double> R { get; } = new();
    public List<List<P2>> Columns { get; init; } = new();
    public List<string> ColumnMarks { get; init; } = new();
    public P2 C { get; set; }
    public double NCol { get; set; }
    /// <summary>Tërheqja e çdo pilote (kN) kur kolona del në tërheqje nga tërmeti më shumë se pesha e kokës; 0 = pilotat mbeten në shtypje.</summary>
    public double Pull { get; set; }
    /// <summary>Pilota më e ngarkuar në shfrytëzim me peshën e kokës (kN) dhe aftësia e saj nga raporti (<see cref="Urim.PileCap"/>); 0 = forca nuk njihet.</summary>
    public double PileN { get; set; }
    /// <summary>Momenti më i madh i kolonës te fundi i kokës sipas u dhe v (kNm), nga MIDAS; 0 = nuk njihet.</summary>
    public double MEdU { get; set; }
    public double MEdV { get; set; }
    /// <summary>Reaksionet e çdo pilote (kN) me momentet: më i madhi, më i vogli dhe ai në shfrytëzim (tërmeti / <see cref="Urim.SlsFactor"/>).</summary>
    internal List<(double Max, double Min, double Serve)>? Moved { get; set; }
    public double PileCapacity { get; set; }
    /// <summary>Mbi kokë ka një mur (edhe me kolona brenda tij): pilotat nën to e marrin forcën drejtpërdrejt, pa shtyllë të pjerrët.</summary>
    public bool WallOnly { get; set; }
    public double D { get; set; }
    public double Z { get; set; }
    public double ThetaMin { get; set; }
    public string Layout { get; set; } = "";
    public List<CapBand> Bands { get; } = new();
    public double MeshDia { get; set; }
    public double MeshS { get; set; }
    /// <summary>Hapi i rrjetës sipas drejtimit (më i dendur se MeshS kur drejtimi pa breza nuk arrin As,min).</summary>
    public double MeshSu { get; set; }
    public double MeshSv { get; set; }
    public double MeshSpacing(P2 dir) => Math.Abs(dir.X) > 0.7 ? (MeshSu > 0 ? MeshSu : MeshS) : (MeshSv > 0 ? MeshSv : MeshS);
    public double SideDia { get; set; }
    public double SideS { get; set; }
    public int SideN { get; set; }
    public List<PitBar> Bars { get; } = new();
    public List<string> Checks { get; } = new();
    public List<string> Warnings { get; } = new();
    public bool Fail { get => Short || Untied; set => Short = value; }
    /// <summary>Koka vetë nuk kalon (lartësia, brezat, nyjet).</summary>
    internal bool Short { get; private set; }
    /// <summary>Momenti i kolonës nuk mbahet nga pilotat dhe mungon trau lidhës: lartësia e kokës nuk ndihmon.</summary>
    internal bool Untied { get; set; }
    /// <summary>Momenti i kolonës (kNm) që e mbajnë trarët lidhës, sepse pilotat janë një ose në një rresht.</summary>
    internal double TieM { get; set; }
    public double Weight => Bars.Sum(b => b.Weight) * Same;
    public double VRatio { get; set; }
    public double NodeRatio { get; set; }
    /// <summary>Nyja e vendos kolona, jo pilota: lartësia e kokës nuk ndihmon.</summary>
    public bool NodeAtColumn { get; set; }
    /// <summary>Çfarë e ul sforcimin te nyja që nuk kalon.</summary>
    public string NodeFix => NodeAtColumn ? "rrit seksionin e kolonës ose klasën e betonit të kokës (lartësia nuk ndihmon)" : "rrit h ose D";

    public P2 Local(P2 g) => new((g - O).Dot(U), (g - O).Dot(V));
    public P2 Global(P2 l) => O + U * l.X + V * l.Y;
    public Box Bounds => Geo.BoundsOf(Outline);

    /// <summary>
    /// E njëjta kokë: h, D, konturi, pilotat dhe kolonat (±10 mm) në një nga katër rrotullimet, dhe i njëjti armim
    /// (pozicionet: Ø, hapi, numri, gjatësia).
    /// </summary>
    public bool Matches(CapDesign o)
    {
        if (Concrete != o.Concrete || Math.Abs(H - o.H) > 1 || Math.Abs(PileD - o.PileD) > 1 || Piles.Count != o.Piles.Count || Outline.Count != o.Outline.Count
            || Columns.Count != o.Columns.Count || Bars.Count != o.Bars.Count) return false;
        for (int i = 0; i < Bars.Count; i++)
        {
            var a = Bars[i]; var b = o.Bars[i];
            if (a.Dia != b.Dia || Math.Abs(a.Spacing - b.Spacing) > 1 || a.Count != b.Count || Math.Abs(a.Length - b.Length) > 1) return false;
        }
        static bool Same(IEnumerable<P2> x, IEnumerable<P2> y) { var yl = y.ToList(); return x.All(q => yl.Any(v => (v - q).Len <= 10)); }
        foreach (var rot in new[] { new P2(1, 0), new P2(0, 1), new P2(-1, 0), new P2(0, -1) })
        {
            P2 R(P2 q) => new(q.X * rot.X - q.Y * rot.Y, q.X * rot.Y + q.Y * rot.X);
            if (Same(Outline, o.Outline.Select(R)) && Same(Piles, o.Piles.Select(R))
                && Same(Columns.SelectMany(c => c), o.Columns.SelectMany(c => c).Select(R))) return true;
        }
        return false;
    }

    // ==================================================================================================================

    public static List<CapDesign> Run(VkProject p, Urim r, List<Element> piles, List<string>? log)
    {
        var one = new List<CapDesign>();
        var cols = p.Elements.Where(e => e.Cat == Cat.Column).ToList();
        var walls = p.Elements.Where(e => e.Cat == Cat.Wall).ToList();
        foreach (var f in p.Elements.Where(PileDesign.IsCap))
        {
            var poly = Geo.Clean(f.Outline.Select(q => q.XY).ToList());
            if (Geo.Area(poly) < 0) poly.Reverse();
            double top = f.Outline.Max(q => q.Z), h = f.B > 0 ? f.B : r.DefaultFoundation;
            var under = piles.Where(x => Geo.Inside(poly, x.P2.XY) && x.P2.Z <= top + 1 && x.P2.Z >= top - h - 500).ToList();
            if (under.Count == 0) continue;
            // boshti u: brinja më e gjatë (afër X kur janë të barabarta)
            P2 u = new(1, 0); double best = -1;
            for (int i = 0; i < poly.Count; i++)
            {
                var ed = poly[(i + 1) % poly.Count] - poly[i];
                var dir = ed.Unit;
                dir = dir.Canon;
                double sc = ed.Len * 1000 + Math.Abs(dir.X);
                if (sc > best + 1e-6) { best = sc; u = dir; }
            }
            // kokë me dy pilota: boshti përgjatë vijës së pilotave
            if (under.Count == 2)
            {
                var dir = (under[1].P2.XY - under[0].P2.XY).Unit;
                dir = dir.Canon;
                u = dir;
            }
            if (Math.Abs(u.X) > 0.999) u = new P2(1, 0);
            if (Math.Abs(u.Y) > 0.999) u = new P2(0, 1);
            var o = Geo.Centroid(poly);
            P2 L(P2 g) => new((g - o).Dot(u), (g - o).Dot(u.Perp));
            double embed = under.Average(x => Math.Max(0, x.P2.Z - (top - h)));
            var above = cols.Where(c => Math.Abs(c.P1.Z - top) <= 150 && Geo.Inside(poly, c.P1.XY)).ToList();
            var aboveW = walls.Where(w => Math.Abs(w.P1.Z - top) <= 150 && Geo.Inside(poly, (w.P1.XY + w.P2.XY) / 2)).ToList();
            var cd = new CapDesign
            {
                Concrete = ConcreteClass.Own(p.Info, f), O = o, U = u, Outline = poly.Select(L).ToList(), H = h, ZTop = top, Cover = p.Info.CoverFoundation,
                CoverBot = Math.Max(p.Info.CoverFoundation, embed + 25), Embed = embed, PileD = under.Max(x => x.B),
                Piles = under.Select(x => L(x.P2.XY)).ToList(), PileIds = under.Select(x => x.Id).ToList(),
                Columns = above.Select(c => Analysis.Beams.ColumnFootprint(c).Select(L).ToList())
                               .Concat(aboveW.Select(w => OnCap(WallPoly(w).Select(L).ToList(), Geo.BoundsOf(poly.Select(L))))).ToList(),
                ColumnMarks = above.Select(c => c.Mark).Concat(aboveW.Select(w => w.Mark)).ToList(),
            };
            cd.Ids.Add(f.Id);
            // ngarkesa: N e kolonave (kati i parë) dhe pesha e kokës ×1.35; muret pa N
            double nCol = above.Sum(c => c.Req?.Foot ?? 0);
            // shiriti mbi pilota nën mure: N e murit, dhe pilotat që janë nën të e marrin drejtpërdrejt
            // (kolonat brenda murit e japin forcën te ai; ajo e qoshes ndahet mes shiritave të saj)
            cd.WallOnly = aboveW.Count > 0 && above.All(c => aboveW.Any(w => Geo.DistToSeg(c.P1.XY, w.P1.XY, w.P2.XY) < w.B / 2 + Math.Min(c.B, c.H > 0 ? c.H : c.B) / 2));
            int CapsUnder(Element c) => Math.Max(1, p.Elements.Count(x => PileDesign.IsCap(x) && x.Outline.Count > 2 && Geo.Inside(x.Outline.Select(q => q.XY).ToList(), c.P1.XY)));
            if (cd.WallOnly) nCol = aboveW.Sum(w => w.Req?.Foot ?? 0) + above.Sum(c => (c.Req?.Foot ?? 0) / CapsUnder(c));
            // muret me forcat e tyre nga MIDAS: N dhe momenti në planin e secilit, bashkë me kolonat brenda ose pranë tyre
            var feetW = aboveW.Count > 0 ? Analysis.WallDemand.Feet(p, aboveW, 1e9) : null; if (feetW is not null && (feetW.Count == 0 || above.Any(c => c.Req?.Feet is not { Count: > 0 } a || a.Count != feetW[0].Acts.Count))) feetW = null;
            var bodies = feetW is null ? null : above.Select(c => new FootBody(c.P1.XY, c.Angle, c.Req!.Feet!.Select(a => a.Part(1.0 / CapsUnder(c))).ToList(), c)).Concat(feetW).ToList(); double Rest(Element e) => Most(bodies!.Where(x => x.Wall?.Id == e.Id || x.Column?.Id == e.Id), false);
            static double Most(IEnumerable<FootBody> on, bool quake) { var l = on.ToList(); return l.Count == 0 ? 0 : Math.Max(0, Enumerable.Range(0, l[0].Acts.Count).Where(k => !l[0].Acts[k].Service && (quake || !l[0].Acts[k].Seismic)).Select(k => l.Sum(x => x.Acts[k].N + (quake ? x.Acts[k].NE : 0))).DefaultIfEmpty(0).Max()); }
            if (bodies is not null) nCol = Most(bodies, true);
            cd.NCol = nCol;
            double g = 1.35 * 25 * Math.Abs(Geo.Area(poly)) / 1e6 * h / 1000;
            var cw = cd.WallOnly ? new List<Element>() : above.Where(c => (c.Req?.Foot ?? 0) > 0).ToList();
            P2 cl = bodies is not null ? Middle(cd.Columns, above.Concat(aboveW).Select(Rest).ToList()) : cw.Count > 0 ? L(new P2(cw.Sum(c => c.Req!.Foot * c.P1.X) / nCol, cw.Sum(c => c.Req!.Foot * c.P1.Y) / nCol))
                  : Middle(cd.Columns, above.Select(c => (c.Req?.Foot ?? 0) / CapsUnder(c)).Concat(aboveW.Select(w => w.Req?.Foot ?? 0)).ToList());
            cd.C = cl;
            if (!cd.WallOnly && above.Count > 0 && under.Count > 0 && above.Sum(c => Capacity.NMin(c.Req)) + g / 1.35 is < 0 and var lift)
            {
                cd.Pull = -lift / under.Count;
                cd.Warnings.Add($"Kolona del në tërheqje nga tërmeti (NEd,min = {above.Sum(c => Capacity.NMin(c.Req)):0} kN): çdo pilotë armohet për {cd.Pull:0} kN tërheqje. Kontrollo aftësinë në tërheqje te raporti gjeologjik dhe rrjetën sipër të kokës.");
            }
            if (bodies is not null)
            {
                // rregulli RB-02 "vetëm N": momentet i mbajnë trarët lidhës
                if (r.FootMoment == 0) bodies = bodies.Select(b => b with { Acts = b.Acts.Select(a => a with { Mb = 0, Mh = 0, Sb = 0, Sh = 0, MbE = 0, MhE = 0, SbE = 0, ShE = 0 }).ToList() }).ToList();
                Moments(cd, p, r.With(cd.Concrete), bodies, cd.Columns.Take(above.Count).Select(q => Geo.Centroid(q)).Concat(feetW!.Select(x => L(x.At))).ToList(), g);
            }
            else if (!cd.WallOnly && aboveW.Count == 0 && above.Count > 0 && r.FootMoment != 0 && above.All(c => c.Req?.Feet is { Count: > 0 }))
                Moments(cd, p, r.With(cd.Concrete), above.Select(c => new FootBody(c.P1.XY, c.Angle, c.Req!.Feet!, c)).ToList(), cd.Columns.Take(above.Count).Select(q => Geo.Centroid(q)).ToList(), g);
            Design(cd, r.With(cd.Concrete), under, nCol + g, p.Manual.Get(Kind, f.Id));
            if (nCol > 0)
            {
                double ns = cd.WallOnly ? aboveW.Sum(w => w.Req?.Serve(r.SlsFactor) ?? 0) + above.Sum(c => (c.Req?.Serve(r.SlsFactor) ?? 0) / CapsUnder(c)) : above.Sum(c => c.Req?.Serve(r.SlsFactor) ?? 0);
                cd.PileN = cd.R.DefaultIfEmpty(0).Max() * (ns + g / 1.35) / (nCol + g); if (cd.Moved is { } mv) cd.PileN = mv.Max(x => x.Serve); cd.PileCapacity = under.Min(x => r.PileCap(x.B, Math.Abs(x.P2.Z - x.P1.Z)));
            }
            p.Chosen[$"{Kind}:{f.Id}"] = cd.Values();
            if (nCol <= 0 && under.All(x => (x.Req?.NEd ?? 0) <= 0))
                cd.Warnings.Add("Pa N te kolonat sipër dhe pa reaksione nga MIDAS: tërheqëset dolën minimale – jep NEd.");
            if (aboveW.Count > 0 && bodies is null && !(cd.WallOnly && nCol > 0)) cd.Warnings.Add($"Muret {string.Join(", ", aboveW.Select(w => w.Mark).Distinct())} mbi kokë: pa N, reaksionet vetëm nga kolonat.");
            one.Add(cd);
        }
        var res = new List<CapDesign>();
        // tipet: e njëjta formë, pilotat, kolonat dhe armimi, edhe kur koka është e rrotulluar 90°/180°/270°
        // (tipi mban shifrat e kokës më të ngarkuar)
        foreach (var c in one.OrderByDescending(x => x.Piles.Count).ThenByDescending(x => Math.Abs(Geo.Area(x.Outline))).ThenByDescending(x => Math.Round(Math.Max(x.NodeRatio, x.VRatio), 2)))
        {
            var f = res.FirstOrDefault(x => x.Matches(c));
            if (f is null) { res.Add(c); continue; }
            f.Ids.AddRange(c.Ids); f.PileIds.AddRange(c.PileIds); f.R.AddRange(c.R);
            f.NCol = Math.Max(f.NCol, c.NCol); f.MEdU = Math.Max(f.MEdU, c.MEdU); f.MEdV = Math.Max(f.MEdV, c.MEdV); f.Pull = Math.Max(f.Pull, c.Pull); f.PileN = Math.Max(f.PileN, c.PileN); if (c.PileCapacity > 0) f.PileCapacity = f.PileCapacity > 0 ? Math.Min(f.PileCapacity, c.PileCapacity) : c.PileCapacity;
            f.VRatio = Math.Max(f.VRatio, c.VRatio); if (c.NodeRatio > f.NodeRatio) (f.NodeRatio, f.NodeAtColumn) = (c.NodeRatio, c.NodeAtColumn); f.ThetaMin = Math.Min(f.ThetaMin, c.ThetaMin);
            f.Short |= c.Short; f.Untied |= c.Untied; f.TieM = Math.Max(f.TieM, c.TieM);
            foreach (var w in c.Warnings) if (!f.Warnings.Contains(w)) f.Warnings.Add(w);
        }
        foreach (var c in res.Where(c => c.PileCapacity > 0))
        {
            bool ok = c.PileN <= c.PileCapacity + 0.5; c.Checks.Add($"Aftësia e pilotës: {c.PileN:0} kN në shfrytëzim {(ok ? "≤" : ">")} {c.PileCapacity:0} kN (raporti gjeologjik, rregulli RP-08).");
            if (!ok) { c.Fail = true; c.Warnings.Add($"Pilota mban {c.PileN:0} > {c.PileCapacity:0} kN: shto pilota ose zgjati."); }
        }
        int nr = 1;
        for (int i = 0; i < res.Count; i++)
        {
            res[i].Mark = $"KK{i + 1}";
            foreach (var b in res[i].Bars) b.Nr = nr++;
            foreach (var w in res[i].Warnings) log?.Add($"Koka {res[i].Mark}: {w}");
        }
        return res;
    }

    /// <summary>
    /// Reaksionet e pilotave me momentet e kolonës (koka e ngurtë): R = (N + G)/n ± M·x/Σx² për çdo kombinim dhe shenjë të tërmetit, me pjesën e
    /// tërmetit × γRd·Ω (EC8 4.4.2.6). Një pilotë ose një rresht i vetëm nuk e mban momentin pingul: aty duhet tra lidhës.
    /// </summary>
    static void Moments(CapDesign cd, VkProject p, Urim r, List<FootBody> on, List<P2> at, double g)
    {
        var (last, serve) = FootStates.Of(on, at, cd.U, cd.H, r); if (last.Count == 0) return; string who = on.All(b => b.Wall is null) ? "i kolonës" : "i murit";
        int n = cd.Piles.Count; var gc = new P2(cd.Piles.Average(q => q.X), cd.Piles.Average(q => q.Y)); double ix = cd.Piles.Sum(q => Math.Pow(q.X - gc.X, 2)) / 1e6, iy = cd.Piles.Sum(q => Math.Pow(q.Y - gc.Y, 2)) / 1e6, tol = Math.Pow(0.3 * cd.PileD / 1000, 2) * n; bool ux = ix > tol, uy = iy > tol;
        var spread = Spread(cd.Piles, cd.PileD); var off = at.Select(q => q - gc).ToList(); var res = Enumerable.Range(0, n).Select(_ => (Max: double.MinValue, Min: double.MaxValue, Serve: 0.0)).ToArray(); (double M, string Combo, char Way) lost = (0, "", ' ');
        foreach (var (s, sls) in last.Select(s => (s, false)).Concat(serve.Select(s => (s, true))))
        {
            var m = s.About(off); var own = s.M.Aggregate(new P2(0, 0), (a, b) => a + b); if (!sls) { cd.MEdU = Math.Max(cd.MEdU, Math.Abs(own.X)); cd.MEdV = Math.Max(cd.MEdV, Math.Abs(own.Y)); }
            if (!sls && !ux && Math.Abs(own.X) > lost.M) lost = (Math.Abs(own.X), s.Combo, 'u'); if (!sls && !uy && Math.Abs(own.Y) > lost.M) lost = (Math.Abs(own.Y), s.Combo, 'v');
            for (int i = 0; i < n; i++)
            {
                double b = spread(m * 1000, cd.Piles[i] - gc), hi = (s.Sum + g) / n + b, lo = (s.Sum + g / 1.35) / n + b; var o = res[i];
                res[i] = sls ? (o.Max, o.Min, Math.Max(o.Serve, lo)) : (Math.Max(o.Max, hi), Math.Min(o.Min, lo), s.Seismic ? Math.Max(o.Serve, lo / r.SlsFactor) : o.Serve);
            }
        }
        cd.Moved = res.ToList(); cd.NCol = Math.Max(cd.NCol, last.Max(s => s.Sum)); double over = last.Where(s => s.Seismic).Select(s => s.Factor).DefaultIfEmpty(1).Max(), low = res.Min(x => x.Min);
        cd.Checks.Add($"Momenti {who} te fundi i kokës: Mu = {cd.MEdU:0}, Mv = {cd.MEdV:0} kNm" + (over > 1.001 ? $" (tërmeti × γRd·Ω, deri {over:0.00}, EC8 4.4.2.6)" : "") + $" → pilotat {low:0}…{res.Max(x => x.Max):0} kN (R = N/n ± M·x/Σx²).");
        if (low < -0.5 && -low > cd.Pull) { cd.Pull = -low; cd.Warnings.RemoveAll(w => w.StartsWith("Kolona del në tërheqje")); cd.Warnings.Add($"Një pilotë del në tërheqje nga momenti i tërmetit: {cd.Pull:0} kN. Pilotat armohen për të; kontrollo aftësinë në tërheqje te raporti gjeologjik dhe rrjetën sipër të kokës."); }
        if (lost.M <= Math.Max(10, 0.02 * last.Max(s => s.Sum))) return;
        // pingul me murin: ai e çon momentin te pllaka e dyshemesë dhe te muret e tjera, si te shiritat
        if (cd.WallOnly && on.Where(b => b.Wall is not null).All(b => Math.Abs(new P2(Math.Cos(b.Angle), Math.Sin(b.Angle)).Dot(lost.Way == 'u' ? cd.U : cd.U.Perp)) < 0.3)) { cd.Checks.Add($"M = {lost.M:0} kNm pingul me murin ({lost.Combo}) nuk u jepet pilotave: e mbajnë pllaka e dyshemesë ose trarët lidhës."); return; }
        // trarët lidhës që dalin nga koka në drejtimin e momentit
        var dir = lost.Way == 'u' ? cd.U : cd.U.Perp; var poly = cd.Outline.Select(cd.Global).ToList(); bool tied = p.Of(Cat.Beam).Where(Footings.IsTie).Any(t => Math.Abs((t.P2.XY - t.P1.XY).Unit.Dot(dir)) > 0.7 && Math.Abs(Math.Max(t.P1.Z, t.P2.Z) - cd.ZTop) < cd.H + 200 && (Geo.Inside(poly, t.P1.XY) || Geo.Inside(poly, t.P2.XY) || Geo.DistToPoly(poly, t.P1.XY) < 100 || Geo.DistToPoly(poly, t.P2.XY) < 100));
        string why = $"M = {lost.M:0} kNm {(n == 1 ? "mbi një pilotë" : "pingul me rreshtin e pilotave")} ({lost.Combo})"; cd.Checks.Add($"{why}: {(tied ? "e mbajnë trarët lidhës." : "pa tra lidhës në atë drejtim ✗")}");
        if (!tied) { cd.Untied = true; cd.Warnings.Add($"Momenti {who} {why} nuk mbahet nga pilotat: shto tra lidhës në atë drejtim ose pilota."); } else { cd.TieM = Math.Max(cd.TieM, lost.M); cd.Warnings.Add($"Trarët lidhës te koka duhen llogaritur edhe për momentin {(who == "i murit" ? "e murit" : "e kolonës")} {why}."); }
    }

    /// <summary>Qendra e ngarkesës mbi kokë: qendrat e kolonave dhe të mureve me peshën e forcës së secilit; kur forcat nuk njihen, të sipërfaqes.</summary>
    internal static P2 Middle(IReadOnlyList<List<P2>> bodies, IReadOnlyList<double> n)
    {
        var w = n.Any(x => x > 0) ? n.Select(x => Math.Max(0, x)).ToList() : bodies.Select(q => Math.Abs(Geo.Area(q))).ToList(); double all = w.Sum();
        return all > 0 ? bodies.Zip(w).Aggregate(new P2(0, 0), (a, x) => a + Geo.Centroid(x.First) * (x.Second / all)) : new P2(0, 0);
    }

    /// <summary>
    /// Koka e ngurtë: sa shton te pilota në q (nga qendra e pilotave) momenti m = Σ N·e. Kur pilotat nuk janë simetrike momenti në një drejtim ngarkon
    /// edhe tjetrin (Σxy ≠ 0); një rresht i vetëm mban vetëm momentin përgjatë tij.
    /// </summary>
    internal static Func<P2, P2, double> Spread(IReadOnlyList<P2> piles, double d)
    {
        int n = piles.Count; var g = new P2(piles.Average(q => q.X), piles.Average(q => q.Y)); double ix = 0, iy = 0, xy = 0; foreach (var q in piles) { var a = q - g; ix += a.X * a.X; iy += a.Y * a.Y; xy += a.X * a.Y; }
        // boshtet kryesore të grupit
        double th = Math.Atan2(2 * xy, ix - iy) / 2, tol = Math.Pow(0.3 * d, 2) * n; var u = new P2(Math.Cos(th), Math.Sin(th)); var v = u.Perp;
        double iu = ix * u.X * u.X + iy * u.Y * u.Y + 2 * xy * u.X * u.Y, iv = ix + iy - iu;
        return (m, q) => (iu > tol ? m.Dot(u) * q.Dot(u) / iu : 0) + (iv > tol ? m.Dot(v) * q.Dot(v) / iv : 0);
    }

    /// <summary>Pjesa e murit që bie mbi kokë: muri që vazhdon mbi kokat ngjitur nuk e zhvendos qendrën e ngarkesës së kësaj.</summary>
    static List<P2> OnCap(List<P2> wall, Box cap)
    {
        var u = (wall[1] - wall[0]).Unit; if (Math.Min(Math.Abs(u.X), Math.Abs(u.Y)) > 0.09) return wall;
        var cut = wall.Select(q => Math.Abs(u.X) > 0.9 ? new P2(Math.Clamp(q.X, cap.MinX, cap.MaxX), q.Y) : new P2(q.X, Math.Clamp(q.Y, cap.MinY, cap.MaxY))).ToList(); return Math.Abs(Geo.Area(cut)) > 1e4 ? cut : wall;
    }

    static List<P2> WallPoly(Element w)
    {
        var a = w.P1.XY; var b = w.P2.XY; var n = (b - a).Unit.Perp * (w.B / 2);
        return new() { a - n, b - n, b + n, a + n };
    }

    /// <summary>Vlerat e zgjedhura, në formën që shkruhet te paneli.</summary>
    public Dictionary<string, string> Values()
    {
        var v = new Dictionary<string, string>
        {
            ["rrjeta"] = $"Ø{MeshDia:0}/{Num.Cm5(MeshS)}",
            ["kurora"] = $"Ø{SideDia:0}/{Num.Cm5(SideS)}",
        };
        foreach (var g in Bands.GroupBy(b => b.Kind)) v["brezi " + g.Key] = $"{g.First().N}Ø{g.First().Dia:0}";
        return v;
    }

    static void Design(CapDesign cd, Urim r, List<Element> piles, double pTot, IReadOnlyDictionary<string, string> man)
    {
        int n = cd.Piles.Count;
        double fyd = r.Fyd, fck = r.Fck, fcd = r.Fcd;
        double dBand0 = 20;
        cd.D = cd.H - cd.CoverBot - dBand0;
        cd.Z = 0.9 * cd.D;
        // ---- reaksionet: koka e ngurtë (P/n + momenti nga ekscentriciteti i ngarkesës), ≥ MIDAS
        var gc = new P2(cd.Piles.Average(q => q.X), cd.Piles.Average(q => q.Y));
        var e = cd.C - gc; var spread = Spread(cd.Piles, cd.PileD);
        for (int i = 0; i < n; i++)
        {
            double ri = pTot / n + spread(e * pTot, cd.Piles[i] - gc);
            cd.R.Add(Math.Max(cd.Moved is { } mv ? mv[i].Max : ri, piles[i].Req?.NEd ?? 0));
        }
        if (n > 1 && Math.Abs(e.X) + Math.Abs(e.Y) > 50)
            cd.Checks.Add($"Ekscentriciteti i ngarkesës nga qendra e pilotave {Num.Cm(e.Len)} cm: reaksionet {cd.R.Min():0}…{cd.R.Max():0} kN.");

        // ---- shtyllat dhe forcat horizontale
        var H = new List<P2>();
        cd.ThetaMin = 90;
        // shtylla niset nga çereku i kolonës në secilin drejtim: tërheqësi i një drejtimi është momenti te ai vend / z
        var foot = Geo.BoundsOf(cd.Columns.SelectMany(c => c)); double qu = cd.Columns.Count > 0 ? foot.W / 4 : 0, qv = cd.Columns.Count > 0 ? foot.H / 4 : 0;
        for (int i = 0; i < n; i++)
        {
            var ri = cd.Piles[i] - cd.C;
            double len = ri.Len;
            if (len < 1) { H.Add(new P2(0, 0)); continue; }
            var t = ri / len; var arm = new P2(Math.Sign(ri.X) * Math.Max(0, Math.Abs(ri.X) - qu), Math.Sign(ri.Y) * Math.Max(0, Math.Abs(ri.Y) - qv));
            double li = arm.Len; if (cd.WallOnly) li = cd.Columns.Min(c => Geo.Inside(c, cd.Piles[i]) ? 0 : Geo.DistToPoly(c, cd.Piles[i]));
            double th = Math.Atan2(cd.Z, li) * 180 / Math.PI;
            cd.ThetaMin = Math.Min(cd.ThetaMin, th);
            H.Add((cd.WallOnly ? t * li : arm) * (cd.R[i] / cd.Z));
        }

        // ---- paraqitja e pilotave dhe brezat
        // tërheqësi në një rresht mban shumën e forcave të pilotave në njërën anë të kolonës (ekuilibri i momentit), jo vetëm të njërës pilotë
        static double Tie(IEnumerable<double> h) { double a = 0, b = 0; foreach (double x in h) if (x > 0) a += x; else b -= x; return Math.Max(a, b); }
        double D = cd.PileD, tol = 0.3 * D;
        var bb = cd.Bounds;
        bool collinear = n >= 2 && cd.Piles.All(q => Math.Abs(q.Y - cd.Piles[0].Y) < tol);
        // një pilotë ose një rresht i vetëm nuk e mban momentin pingul: duhen trarët lidhës
        // muri është vetë trau që e çon forcën përgjatë: te një pilotë nën mur mbetet vetëm zhvendosja pingul me murin
        double off = n == 1 ? cd.WallOnly && cd.Columns.LastOrDefault() is { Count: 4 } wl ? Math.Abs(e.Dot((wl[1] - wl[0]).Unit.Perp)) : e.Len : collinear ? Math.Abs(e.Y) : 0;
        if (off > 50 && pTot > 0)
        {
            cd.Fail = true; cd.Warnings.Add($"Ngarkesa bie {Num.Cm(off)} cm jashtë {(n == 1 ? "pilotës" : "rreshtit të pilotave")}: momenti N·e = {pTot * off / 1000:0} kNm nuk mbahet nga pilotat – zhvendos pilotat ose jepja trarëve lidhës.");
            cd.Checks.Add($"Ekuilibri: e = {Num.Cm(off)} cm pingul me pilotat, M = {pTot * off / 1000:0} kNm ✗");
        }
        if (n == 1) cd.Layout = "1 pilotë";
        else if (collinear)
        {
            cd.Layout = $"{n} pilota në një vijë";
            double y = cd.Piles.Average(q => q.Y);
            cd.Bands.Add(new CapBand { Kind = "u", Dir = new P2(1, 0), Through = new P2(0, y), T = Tie(H.Select(h => h.X)) });
        }
        else if (n == 3)
        {
            cd.Layout = "3 pilota (trekëndësh)";
            var tie = new double[3];                      // brinja i–(i+1)
            for (int i = 0; i < 3; i++)
            {
                int a = (i + 1) % 3, b = (i + 2) % 3;
                var ea = (cd.Piles[a] - cd.Piles[i]).Unit; var eb = (cd.Piles[b] - cd.Piles[i]).Unit;
                var rhs = H[i] * -1;
                double det = ea.X * eb.Y - ea.Y * eb.X;
                if (Math.Abs(det) < 1e-9) continue;
                double ta = (rhs.X * eb.Y - rhs.Y * eb.X) / det, tb = (ea.X * rhs.Y - ea.Y * rhs.X) / det;
                tie[i] = Math.Max(tie[i], ta);           // brinja i–a
                tie[b] = Math.Max(tie[b], tb);           // brinja b–i (= b–(b+1) sepse b+1 = i)
            }
            for (int i = 0; i < 3; i++)
            {
                var a = cd.Piles[i]; var b = cd.Piles[(i + 1) % 3];
                var dir = (b - a).Unit;
                dir = dir.Canon;
                cd.Bands.Add(new CapBand { Kind = "anë", Dir = dir, Through = a, T = Math.Max(0, tie[i]) });
            }
        }
        else
        {
            cd.Layout = $"{n} pilota";
            // rreshtat (v) dhe kolonat (u) me ≥ 2 pilota
            foreach (var (kind, dir) in new[] { ("u", new P2(1, 0)), ("v", new P2(0, 1)) })
            {
                var lines = new List<List<int>>();
                foreach (int i in Enumerable.Range(0, n).OrderBy(i => kind == "u" ? cd.Piles[i].Y : cd.Piles[i].X))
                {
                    double c0 = kind == "u" ? cd.Piles[i].Y : cd.Piles[i].X;
                    var ln = lines.FirstOrDefault(l => Math.Abs((kind == "u" ? cd.Piles[l[0]].Y : cd.Piles[l[0]].X) - c0) < tol);
                    if (ln is null) lines.Add(new List<int> { i }); else ln.Add(i);
                }
                foreach (var ln in lines.Where(l => l.Count >= 2))
                {
                    double at = ln.Average(i => kind == "u" ? cd.Piles[i].Y : cd.Piles[i].X);
                    double t = Tie(ln.Select(i => kind == "u" ? H[i].X : H[i].Y));
                    cd.Bands.Add(new CapBand { Kind = kind, Dir = dir, Through = kind == "u" ? new P2(0, at) : new P2(at, 0), T = t });
                }
            }
            // pilotat jashtë rreshtave/kolonave me forcë: forca shpërndahet te brezat e drejtimit
            foreach (int i in Enumerable.Range(0, n))
            {
                bool inU = cd.Bands.Any(b => b.Kind == "u" && Math.Abs(b.Through.Y - cd.Piles[i].Y) < tol);
                bool inV = cd.Bands.Any(b => b.Kind == "v" && Math.Abs(b.Through.X - cd.Piles[i].X) < tol);
                if (!inU && Math.Abs(H[i].X) > 1) foreach (var b in cd.Bands.Where(b => b.Kind == "u")) b.T = Math.Max(b.T, Math.Abs(H[i].X));
                if (!inV && Math.Abs(H[i].Y) > 1) foreach (var b in cd.Bands.Where(b => b.Kind == "v")) b.T = Math.Max(b.T, Math.Abs(H[i].Y));
            }
            // ekuilibri i gjithë kokës: brezat e një drejtimi bashkë mbajnë forcat e të gjitha pilotave në një anë të kolonës
            foreach (var (kind, all) in new[] { ("u", Tie(H.Select(h => h.X))), ("v", Tie(H.Select(h => h.Y))) })
                if (cd.Bands.Where(b => b.Kind == kind).ToList() is { Count: > 0 } bs && all - bs.Sum(b => b.T) is > 0 and var miss) foreach (var b in bs) b.T += miss / bs.Count;
        }

        // ---- shufrat e brezave: gjerësia maksimale 1.5D (jo më shumë se brezi paralel fqinj dhe skaji)
        cd.MeshDia = r.CapMeshDia; cd.MeshS = r.CapMeshSpacing;
        cd.SideDia = r.CapSideDia; cd.SideS = r.CapSideSpacing;
        if (ManualValues.Mesh(man, "rrjeta") is { } mm) { cd.MeshDia = mm.D; cd.MeshS = mm.S; cd.Manual = true; }
        if (ManualValues.Mesh(man, "kurora") is { } mk) { cd.SideDia = mk.D; cd.SideS = mk.S; cd.Manual = true; }
        foreach (var b in cd.Bands)
        {
            double w = r.CapBandWidth * D;
            foreach (var o in cd.Bands.Where(o => o != b && Math.Abs(o.Dir.Cross(b.Dir)) < 0.05))
                w = Math.Min(w, 0.8 * Math.Abs((o.Through - b.Through).Cross(b.Dir)));
            double edge = Math.Min(Side(cd.Outline, b.Through, b.Dir, 1), Side(cd.Outline, b.Through, b.Dir, -1));
            b.WMax = Math.Max(2 * 75, Math.Min(w, 2 * (edge - cd.Cover - cd.SideDia - 20)));
            b.AsReq = b.T * 1000 / fyd;
        }
        bool Select(CapBand b)
        {
            foreach (var d0 in r.CapDia.OrderBy(x => x))
            {
                int nb = Math.Max(3, (int)Math.Ceiling(b.AsReq / Urim.Area(d0) - 1e-9));
                double s = Num.Down((b.WMax - d0) / (nb - 1), 25);
                if (s < Math.Max(75, 2.5 * d0)) continue;
                b.Dia = d0; b.N = nb; b.S = Math.Min(s, 150); b.Width = (nb - 1) * b.S;
                return true;
            }
            b.Dia = r.CapDia.Max();
            b.N = Math.Max(3, (int)Math.Ceiling(b.AsReq / Urim.Area(b.Dia) - 1e-9));
            b.S = Math.Max(75, 2.5 * b.Dia); b.Width = (b.N - 1) * b.S;
            return false;
        }
        // As,min i prerjes (EC2 9.2.1.1) me brezat dhe rrjetën e poshtme jashtë brezave, për çdo drejtim
        foreach (var (kind, dir) in new[] { ("u", new P2(1, 0)), ("v", new P2(0, 1)) })
        {
            var bbI = Geo.BoundsOf(Inset(cd.Outline, cd.Cover));
            double width = kind == "u" ? bbI.H : bbI.W;
            // pilotat në një rresht: tërthor nuk ka përkulje, mjafton hekuri shpërndarës 20 % (EC2 9.3.1.1(2))
            bool across = kind == "v" && collinear; double asMin = across ? 0.2 * cd.Bands.Sum(b => b.N * Urim.Area(b.Dia)) : Eurocode.AsMinFlexure(width, cd.D, fck, r.Fyk);
            var bs = cd.Bands.Where(b => Math.Abs(b.Dir.Dot(dir)) > 0.7).ToList();
            double have = 0; bool topped = false;
            for (int it = 0; it < 40; it++)
            {
                foreach (var b in bs) Select(b);
                have = MeshRows(cd, dir, r).Count(m => m.Bottom) * Urim.Area(cd.MeshDia) + bs.Sum(b => b.N * Urim.Area(b.Dia));
                if (have >= asMin - 1) break;
                topped = true;
                if (bs.Count > 0) foreach (var b in bs) b.AsReq += Math.Max(Urim.Area(b.Dia), (asMin - have) / bs.Count);
                else
                {
                    // pa breza në këtë drejtim: rrjeta më e dendur (deri 10 cm)
                    double sNow = cd.MeshSpacing(dir);
                    if (sNow <= 100) break;
                    if (kind == "u") cd.MeshSu = sNow - 25; else cd.MeshSv = sNow - 25;
                }
            }
            bool okMin = have >= asMin - 1;
            cd.Checks.Add($"Drejtimi {kind}: As poshtë = {have:0} mm² " + (topped ? bs.Count > 0 ? "(brezat u plotësuan) " : $"(rrjeta /{Num.Cm(cd.MeshSpacing(dir))}) " : "")
                          + (okMin ? "≥" : "<") + $" As,min = {asMin:0} mm² ({(across ? "20 % e brezit, EC2 9.3.1.1(2)" : "EC2 9.2.1.1")}).");
            if (!okMin) cd.Fail = true; if (!okMin) cd.Warnings.Add($"Drejtimi {kind}: As {have:0} < As,min {asMin:0} mm² – rrit Ø e rrjetës.");
        }
        // brezat e të njëjtit drejtim (dhe tri anët e kokës me 3 pilota) me të njëjtat shufra: më i forti për të gjithë
        foreach (var g in cd.Bands.GroupBy(b => b.Kind == "anë" ? "anë" : b.Kind))
        {
            var m = g.OrderByDescending(b => b.N * Urim.Area(b.Dia)).First();
            foreach (var b in g)
            {
                b.AsReq = m.N * Urim.Area(m.Dia);
                b.Dia = m.Dia; b.N = m.N;
                double s0 = Num.Down((b.WMax - b.Dia) / Math.Max(1, b.N - 1), 25);
                b.S = Math.Min(Math.Min(s0, 150), m.S >= Math.Max(75, 2.5 * m.Dia) ? Math.Max(m.S, Math.Min(s0, 150)) : m.S);
                b.S = Math.Max(Math.Max(75, 2.5 * b.Dia), Math.Min(b.S, s0));
                b.Width = (b.N - 1) * b.S;
            }
        }
        // brezat me dorë: numri dhe Ø për të gjithë brezat e drejtimit; krahasohen me As e nevojshme
        foreach (var g in cd.Bands.GroupBy(b => b.Kind))
        {
            if (ManualValues.Bars(man, "brezi " + g.Key) is not { } mb) continue;
            cd.Manual = true;
            foreach (var b in g)
            {
                double need = b.T * 1000 / fyd;
                b.Dia = mb.D; b.N = Math.Max(2, mb.N);
                b.S = Math.Max(Math.Max(75, 2.5 * b.Dia), Math.Min(150, Num.Down((b.WMax - b.Dia) / Math.Max(1, b.N - 1), 25)));
                b.Width = (b.N - 1) * b.S;
                if (b.N * Urim.Area(b.Dia) < need - 1) { cd.Fail = true; cd.Warnings.Add($"Brezi {g.Key} me dorë {b.N}Ø{b.Dia:0} = {b.N * Urim.Area(b.Dia):0} mm² < As = {need:0} mm² (T = {b.T:0} kN)."); break; }
                if (b.Width + b.Dia > b.WMax + 1) { cd.Fail = true; cd.Warnings.Add($"Brezi {g.Key}: {b.N}Ø{b.Dia:0} nuk nxë në {Num.Cm(b.WMax)} cm."); break; }
            }
        }
        if (cd.Manual)
        {
            // As,min e prerjes me vlerat përfundimtare
            foreach (var (kind, dir) in new[] { ("u", new P2(1, 0)), ("v", new P2(0, 1)) })
            {
                var bbI = Geo.BoundsOf(Inset(cd.Outline, cd.Cover));
                double asMin = kind == "v" && collinear ? 0.2 * cd.Bands.Sum(b => b.N * Urim.Area(b.Dia)) : Eurocode.AsMinFlexure(kind == "u" ? bbI.H : bbI.W, cd.D, fck, r.Fyk);
                double have = MeshRows(cd, dir, r).Count(m => m.Bottom) * Urim.Area(cd.MeshDia) + cd.Bands.Where(b => Math.Abs(b.Dir.Dot(dir)) > 0.7).Sum(b => b.N * Urim.Area(b.Dia));
                cd.Checks.RemoveAll(x => x.StartsWith($"Drejtimi {kind}:")); cd.Warnings.RemoveAll(x => x.StartsWith($"Drejtimi {kind}:"));
                bool ok = have >= asMin - 1;
                cd.Checks.Add($"Drejtimi {kind}: As poshtë = {have:0} mm² {(ok ? "≥" : "<")} As,min = {asMin:0} mm² (EC2 9.2.1.1).");
                if (!ok) { cd.Fail = true; cd.Warnings.Add($"Drejtimi {kind}: As {have:0} < As,min {asMin:0} mm² – shto brezat ose rrjetën."); }
            }
        }
        foreach (var b in cd.Bands.Where(b => !cd.Manual && b.Dia >= r.CapDia.Max() && b.S < Math.Max(75, 2.5 * b.Dia) + 1))
        {
            cd.Warnings.Add($"Brezi {b.Kind}: {b.N}Ø{b.Dia:0} nuk nxë në {Num.Cm(b.WMax)} cm – dy shtresa ose rrit h.");
            cd.Fail = true;
        }
        double hIn = cd.H - cd.CoverBot - cd.Cover - 2 * (cd.MeshDia * 2);
        cd.SideN = Math.Max(1, (int)Math.Floor(hIn / cd.SideS - 1e-9));

        Verify(cd, r);
        Positions(cd, r);
    }

    /// <summary>Një shufër e rrjetës: largësia pingul (offset), skajet përgjatë drejtimit; Bottom = edhe në shtresën e poshtme.</summary>
    public sealed record MeshRow(double Offset, double T0, double T1, bool Bottom);

    /// <summary>
    /// Shufrat e rrjetës paralele me <paramref name="dir"/> ("u" = (1,0), "v" = (0,1)) brenda konturit (mbulesa + kurora),
    /// me hapin e rrjetës; në shtresën e poshtme hiqen ato brenda brezave paralelë (brezi i zëvendëson).
    /// </summary>
    public static List<MeshRow> MeshRows(CapDesign cd, P2 dir, Urim r)
    {
        var res = new List<MeshRow>();
        var inner = Inset(cd.Outline, cd.Cover + cd.SideDia);
        var perp = dir.Perp;
        double dm = cd.MeshDia > 0 ? cd.MeshDia : r.CapMeshDia, sm = cd.MeshS > 0 ? cd.MeshSpacing(dir) : r.CapMeshSpacing;
        var off = inner.Select(q => q.Dot(perp)).ToList();
        double lo = off.Min() + dm / 2, hi = off.Max() - dm / 2;
        int nb = Math.Max(2, (int)Math.Ceiling((hi - lo) / sm - 1e-9) + 1);
        double step = (hi - lo) / (nb - 1);
        var par = cd.Bands.Where(b => Math.Abs(b.Dir.Cross(dir)) < 0.05).ToList();
        for (int i = 0; i < nb; i++)
        {
            double o = lo + step * i;
            var (t0, t1) = Clip(inner, perp * o, dir);
            if (t1 - t0 < 200) continue;
            bool inBand = par.Any(b => Math.Abs(o - b.Through.Dot(perp)) < b.Width / 2 + sm / 2);
            res.Add(new MeshRow(o, t0, t1, !inBand));
        }
        return res;
    }

    /// <summary>Segmenti i vijës (pika, drejtimi) brenda poligonit, me parametrin t përgjatë drejtimit nga pika.</summary>
    public static (double T0, double T1) Clip(IReadOnlyList<P2> poly, P2 at, P2 dir)
    {
        var ts = new List<double>();
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % poly.Count];
            var e = b - a;
            double den = dir.Cross(e);
            if (Math.Abs(den) < 1e-12) continue;
            double t = (a - at).Cross(e) / den, s = (a - at).Cross(dir) / den;
            if (s >= -1e-9 && s <= 1 + 1e-9) ts.Add(t);
        }
        if (ts.Count < 2) return (0, 0);
        return (ts.Min(), ts.Max());
    }

    /// <summary>Largësia nga vija te skaji i poligonit në anën <paramref name="sg"/> (pingul me vijën), te mesi i saj.</summary>
    static double Side(IReadOnlyList<P2> poly, P2 at, P2 dir, int sg)
    {
        var (t0, t1) = Clip(poly, at, dir);
        var m = at + dir * ((t0 + t1) / 2);
        var (a0, a1) = Clip(poly, m, dir.Perp * sg);
        return Math.Max(0, a1);
    }

    static void Verify(CapDesign cd, Urim r)
    {
        double fck = r.Fck, fcd = r.Fcd, nu = 1 - fck / 250;
        int n = cd.Piles.Count;
        double D = cd.PileD;
        // këndi i shtyllës
        if (n > 1)
        {
            bool ok = cd.ThetaMin >= r.CapThetaMin;
            cd.Checks.Add($"Këndi i shtyllës kolonë–pilotë θmin = {cd.ThetaMin:0}° (z = 0.9d = {Num.Cm(cd.Z)} cm) " + (ok ? $"≥ {r.CapThetaMin:0}°." : $"< {r.CapThetaMin:0}°: rrit h."));
            if (!ok) { cd.Warnings.Add($"θ = {cd.ThetaMin:0}° < {r.CapThetaMin:0}°: rrit h e kokës."); cd.Fail = true; }
        }
        // nyjet
        double ap = Math.PI * D * D / 4, rmax = cd.R.DefaultIfEmpty(0).Max();
        double sinT = Math.Sin(Math.Max(cd.ThetaMin, 1) * Math.PI / 180);
        double sp = rmax * 1000 / (ap * (n > 1 ? sinT * sinT : 1)), spMax = 0.85 * nu * fcd;
        double sc = 0, scMax = nu * fcd;
        if (cd.Columns.Count > 0 && cd.NCol > 0)
        {
            double acol = cd.Columns.Sum(c => Math.Abs(Geo.Area(c)));
            sc = cd.NCol * 1000 / acol;
        }
        cd.NodeRatio = Math.Max(sp / spMax, sc / scMax); cd.NodeAtColumn = sc / scMax > sp / spMax;
        cd.Checks.Add($"Nyja te pilota: σ = R/(Ap·sin²θ) = {sp:0.0} MPa ≤ 0.85ν'fcd = {spMax:0.0} MPa" + (sc > 0 ? $"; te kolona σ = {sc:0.0} ≤ ν'fcd = {scMax:0.0} MPa." : "."));
        if (cd.NodeRatio > 1) { cd.Warnings.Add($"Nyja e shtyllës nuk kalon: {cd.NodeFix}."); cd.Fail = true; }
        // prerja te faqja e kolonës (β = av/2d)
        cd.VRatio = 0;
        if (n > 1 && cd.Columns.Count > 0)
        {
            var colPts = cd.Columns.SelectMany(c => c).ToList();
            foreach (var (dir, width) in new[] { (new P2(1, 0), cd.Bounds.H), (new P2(0, 1), cd.Bounds.W) })
                foreach (int sg in new[] { -1, 1 })
                {
                    double face = sg > 0 ? colPts.Max(q => q.Dot(dir)) : -colPts.Min(q => q.Dot(dir));
                    var beyond = Enumerable.Range(0, n).Where(i => sg * cd.Piles[i].Dot(dir) > face).ToList();
                    if (beyond.Count == 0) continue;
                    double v = beyond.Sum(i => cd.R[i]);
                    double av = Math.Max(0.5 * cd.D, beyond.Min(i => sg * cd.Piles[i].Dot(dir)) - D / 2 - face + 0.2 * D);
                    double asT = cd.Bands.Where(b => Math.Abs(b.Dir.Dot(dir)) > 0.7).Sum(b => b.N * Urim.Area(b.Dia)) + Urim.Area(cd.MeshDia) * width / cd.MeshSpacing(dir);
                    double rho = Math.Min(0.02, asT / (width * cd.D));
                    double k = Math.Min(2, 1 + Math.Sqrt(200 / cd.D));
                    double vrdc = Math.Max(0.18 / Eurocode.GammaC * k * Math.Pow(100 * rho * fck, 1.0 / 3), 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(fck)) * width * cd.D / 1000;
                    double vrd = Math.Min(vrdc * 2 * cd.D / av, 0.5 * width * cd.D * 0.6 * (1 - fck / 250) * fcd / 1000);
                    cd.VRatio = Math.Max(cd.VRatio, v / vrd);
                }
            bool ok = cd.VRatio <= 1;
            cd.Checks.Add($"Prerja te faqja e kolonës (EC2 6.2.2(6), β = av/2d): VEd/VRd = {cd.VRatio:0.00} " + (ok ? "– kalon." : "– NUK KALON: rrit h."));
            if (!ok) { cd.Warnings.Add($"Prerja te faqja e kolonës VEd/VRd = {cd.VRatio:0.00}: rrit h."); cd.Fail = true; }
        }
        // gjeometria
        double edge = cd.Piles.Min(q => Geo.DistToPoly(cd.Outline, q)) - D / 2;
        if (edge < r.CapEdgeMin - 1) cd.Warnings.Add($"Dalja e kokës nga faqja e pilotës {Num.Cm(edge)} cm < {Num.Cm(r.CapEdgeMin)} cm.");
        if (n > 1)
        {
            double smin = double.MaxValue;
            for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) smin = Math.Min(smin, (cd.Piles[i] - cd.Piles[j]).Len);
            if (smin < 2.5 * D - 1) cd.Warnings.Add($"Hapi i pilotave {Num.Cm(smin)} cm < 2.5D = {Num.Cm(2.5 * D)} cm (praktika 3D).");
        }
    }

    static void Positions(CapDesign cd, Urim r)
    {
        cd.Bars.Clear();
        double c = cd.Cover, cb = cd.CoverBot, dm = cd.MeshDia;
        // krahët e U: nga shtresa e poshtme te e sipërmja (e njëjta formë sipër e poshtë, e zhvendosur një Ø)
        double leg = Num.Down(cd.H - cb - c - 2 * dm, 10);
        var inner = Inset(cd.Outline, c + cd.SideDia);
        // ---- rrjeta poshtë/sipër: U në të dy drejtimet
        foreach (var (kind, dir) in new[] { ("u", new P2(1, 0)), ("v", new P2(0, 1)) })
        {
            // sipër të gjitha; poshtë vetëm jashtë brezave paralelë
            var rows = MeshRows(cd, dir, r);
            var lens = rows.Select(m => Num.Down(m.T1 - m.T0, 10)).Concat(rows.Where(m => m.Bottom).Select(m => Num.Down(m.T1 - m.T0, 10))).ToList();
            if (lens.Count == 0) continue;
            double hzMax = lens.Max(), avg = lens.Average();
            bool var = lens.Max() - lens.Min() > 50;
            double l = Num.Down(2 * leg + avg, 10);
            double lFix = Num.Down(2 * leg + hzMax, 50);
            double hzF = lFix - 2 * leg;
            cd.Bars.Add(new PitBar
            {
                Name = $"rrjetë {kind}", Shape = "U", Dia = dm, Spacing = cd.MeshSpacing(dir), Count = lens.Count,
                Length = var ? Num.Round(l, 10) : lFix,
                Sketch = new() { new(leg, 0), new(0, 0), new(0, var ? avg : hzF), new(leg, var ? avg : hzF) },
                Text = $"{Num.Cm(leg)}+{Num.Cm(var ? avg : hzF)}+{Num.Cm(leg)}",
                Note = (var ? $"L var. {Num.Cm(2 * leg + lens.Min())}–{Num.Cm(2 * leg + hzMax)}; " : "")
                       + (rows.All(m => m.Bottom) ? "sipër e poshtë" : $"{rows.Count} sipër, {rows.Count(m => m.Bottom)} poshtë"),
            });
        }
        // ---- brezat: U me krahët lart, ndërmjet shufrave të rrjetës së poshtme
        foreach (var g in cd.Bands.GroupBy(b => (b.Kind, b.Dia, b.N, b.S)))
        {
            var b = g.First();
            var (t0, t1) = Clip(inner, b.Through, b.Dir);
            double hz = Num.Down(t1 - t0, 10);
            double l = Num.Down(2 * leg + hz, 50), hzF = l - 2 * leg;
            var pb = new PitBar
            {
                Name = $"brez {b.Kind}", Shape = "U", Dia = b.Dia, Spacing = b.S, Count = b.N * g.Count(), Length = l,
                Sketch = new() { new(leg, 0), new(0, 0), new(0, hzF), new(leg, hzF) }, Text = $"{Num.Cm(leg)}+{Num.Cm(hzF)}+{Num.Cm(leg)}",
                Note = cd.Bands.Count(x => x.Kind == b.Kind) > 1 ? $"{g.Count()} breza" : "brez",
            };
            cd.Bars.Add(pb);
        }
        // ---- kurorat anësore: stafa horizontale të mbyllura rreth kokës
        var ring = Inset(cd.Outline, c + cd.SideDia / 2);
        double per = Geo.Perimeter(ring);
        double hook = r.StirrupHook(cd.SideDia);
        // më e gjatë se shufra 12 m: copa të hapura me mbivendosje në mes të brinjëve të gjata (dy U te koka drejtkëndëshe)
        if (Num.Up(per + 2 * hook, 50) > r.StockLength)
        {
            double lap = Num.Up(r.Lap(cd.SideDia), 50);
            int n = Math.Max(2, (int)Math.Ceiling(per / (r.StockLength - lap)));
            var half = Along(ring, -lap / 2, per / n + lap);
            cd.Bars.Add(new PitBar
            {
                Name = "kurorë", Shape = "U", Role = BarRole.Long, Dia = cd.SideDia, Spacing = cd.SideS, Count = n * cd.SideN,
                Length = Num.Up(per / n + lap, 50), Sketch = Edit.DrawnBars.ProfileSketch(half, false),
                Text = string.Join("+", Enumerable.Range(1, half.Count - 1).Select(i => Num.Cm((half[i] - half[i - 1]).Len))),
                Note = $"kurorë në {n} copa, l0={Num.Cm(lap)}",
            });
            return;
        }
        cd.Bars.Add(new PitBar
        {
            Name = "kurorë", Shape = "stafe", Role = BarRole.Stirrup, Dia = cd.SideDia, Spacing = cd.SideS, Count = cd.SideN,
            Length = Num.Up(per + 2 * hook, 50), Sketch = ring.ToList(), Text = Num.Cm(per), Note = "kurorë anësore",
        });
    }

    /// <summary>
    /// Pjesa e konturit të mbyllur me gjatësi <paramref name="len"/>, që nis <paramref name="from"/> mm pas mesit të brinjës më
    /// të gjatë (negative = para tij).
    /// </summary>
    internal static List<P2> Along(IReadOnlyList<P2> ring, double from, double len)
    {
        int n = ring.Count, e0 = Enumerable.Range(0, n).OrderByDescending(i => Math.Round((ring[(i + 1) % n] - ring[i]).Len)).First();
        double per = Geo.Perimeter(ring);
        double at = (ring[(e0 + 1) % n] - ring[e0]).Len / 2 + from;    // nga kulmi e0
        while (at < 0) at += per;
        var res = new List<P2>();
        double pos = 0, end = at + len;
        for (int i = 0; pos < end && i < 3 * n; i++)
        {
            P2 a = ring[(e0 + i) % n], b = ring[(e0 + i + 1) % n];
            double l = (b - a).Len;
            if (res.Count == 0 && at < pos + l) res.Add(a + (b - a).Unit * (at - pos));
            if (res.Count > 0) res.Add(end < pos + l ? a + (b - a).Unit * (end - pos) : b);
            pos += l;
        }
        return res;
    }

    /// <summary>Poligoni i ngushtuar nga brenda me <paramref name="d"/> (konturi CCW).</summary>
    public static List<P2> Inset(IReadOnlyList<P2> poly, double d) => Geo.Offset(poly, Geo.Area(poly) > 0 ? d : -d);
}
