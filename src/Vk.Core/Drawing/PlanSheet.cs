using System.Text;
using System.Text.RegularExpressions;
using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>Llojet e soletave në plan (docs/SOLETAT_LLOJET.md).</summary>
public enum SlabKind
{
    /// <summary>Soletë monolite (e plotë), një- ose dy-drejtimëshe sipas paneleve.</summary>
    Solid,
    /// <summary>Soletë në kuotë tjetër (e ulur deri 60 cm nën katin, p.sh. ballkoni −0.15).</summary>
    Other,
    /// <summary>Traveta të kryqëzuara me blloqe 50x50 (brinjë 12.5 çdo 62.5 cm në të dy drejtimet).</summary>
    JoistCross,
    /// <summary>Traveta njëdrejtimëshe me blloqe, brinjë shpërndarëse kur hapësira &gt; 4.5 m.</summary>
    JoistOne,
    /// <summary>Pllaka të parafabrikuara me zbrazëti (hollow-core), 1.20 m të gjera.</summary>
    HollowCore,
    /// <summary>Predala / lastra tralicciata (1.20 / 2.40 m).</summary>
    Predalle,
    /// <summary>Soletë kompozite mbi llamarinë (steel deck).</summary>
    Deck,
    /// <summary>Soletë kasetonë (waffle), brinjë në të dy drejtimet.</summary>
    Waffle,
    /// <summary>Soletë me boshllëqe (BubbleDeck, U-Boot, Cobiax).</summary>
    Voided,
    /// <summary>Radieri / pllaka e themelit.</summary>
    Raft,
    /// <summary>Rampë makinash: soletë e pjerrët (shigjeta poshtë pjerrësisë, kuotat në skaje, i = %).</summary>
    Ramp,
    /// <summary>Fundi i pishinës (kuota e tij nën romb; muret e pishinës dalin të prera).</summary>
    Pool,
    /// <summary>
    /// Gropa e ashensorit: konturi = drita e brendshme në kuotën e fundit të gropës, B = trashësia e fundit, H = trashësia e
    /// mureve të gropës; radieri merr hapjen, blloku nën radier del me vijë të ndërprerë (armimi te PitDesign/PitSheet).
    /// </summary>
    Pit,
    /// <summary>Koka mbi pilota (KKn): konturi, B = h; pilotat poshtë me vijë të ndërprerë (armimi te PileDesign/PileSheet).</summary>
    Cap,
    /// <summary>Themel i veçuar/i përbashkët nën kolona (THn) ose shirit nën mur (TSn); armimi te FootingDesign/FootingSheet.</summary>
    Footing,
}

/// <summary>
/// Fletët K-SP: plani i strukturave për çdo nivel në 1:100, si Union Bank K-KP-07 me ngjyrat e matura nga fleta
/// (soleta 243,237,226; trarët nën soletë 220,217,208 me vijë të ndërprerë; kolonat dhe muret e prera 226,154,105;
/// akset vijë-pikë të zeza me kuti stadium në të dy skajet) dhe rregullat e Urimit: tre zinxhirë kuotash në çdo anë
/// (faqet e kolonave, akset, gjithsej), kuotat aks–faqe te çdo kolonë, etiketat K1 40x60 / T1-1 30x50 / M1 25, rombi i
/// soletës "S20 / h=20" me drejtimin e punës dhe dritat ndërmjet faqeve të trarëve në çdo panel, travetat me blloqet
/// dhe zinxhirët e tyre si Objekti D K.22. Katet identikë të njëpasnjëshëm bëhen një plan TIP. Fleta zgjidhet sipas
/// planit (A3 → A2H → A1 → A0); 1:150 / 1:200 vetëm kur plani nuk nxë as në A0. Poshtë: legjenda, tabela e elementeve
/// (me fletët ku detajohen) dhe çelësi i kuotave në cepin poshtë djathtas.
/// </summary>
public static partial class PlanSheet
{
    const double ZTol = 60, Drop = 600;
    internal const double Gap = 8;
    internal static readonly int[] Scales = { 100, 150, 200 };

    /// <summary>
    /// Kolonë ose copë muri në plan; Below = mbaron në këtë kuotë (nën soletë: e fshehur; jashtë soletës: shihet nga sipër);
    /// OnSlab = kolonë që fillon mbi soletë pa vazhdim poshtë (e transferuar: soleta e mban); N = forca aksiale e katit (kN).
    /// </summary>
    public sealed record CutEl(List<P2> Poly, bool Column, string Mark, string Size, P2 C, bool Core, string Asm, bool Basement, bool Below = false,
                               bool OnSlab = false, double N = 0, ColHead? Head = null)
    {
        /// <summary>Id e elementit (kolona e katit ose muri) për redaktorin live.</summary>
        public string Id { get; init; } = "";
        /// <summary>Muri: elementet e të gjitha kateve të tij, që kanë të njëjtën markë.</summary>
        public IReadOnlyList<string> Also { get; init; } = Array.Empty<string>();
        /// <summary>Shenja e redaktorit kur elementi armohet bashkë me një tjetër (muret e pishinës → "pishinë:id e fundit").</summary>
        public string RefAs { get; init; } = "";
        /// <summary>Muri me hark: rrezja e aksit (mm; 0 kur kurba nuk është rreth); null te muri i drejtë.</summary>
        public double? Arc { get; init; }
        /// <summary>Sa del kuota ku fillon (ose mbaron, Below) elementi nga kuota e katit (mm): −150 te pjesa e ulur jashtë.</summary>
        public double Dz { get; init; }
        /// <summary>Në kuotë tjetër, pa prekur në lartësi asnjë soletë sipër a anash tij: nuk është mbështetje e soletave.</summary>
        public bool Free { get; init; }
        /// <summary>Kolona ose muri i pandërprerë që kalon nga ky kat pa filluar ose mbaruar aty (p.sh. kati i ndërmjetëm).</summary>
        public bool Through { get; init; }
        /// <summary>Muri që niset mbi soletë pa mur, tra ose kolonë poshtë (parapeti, muri i katit sipër): ngarkesë e soletës, jo mbështetje.</summary>
        public WallRest? Rest { get; init; }
        /// <summary>Mbështetje e soletave të katit (jo kolona e transferuar mbi soletë, jo muri që e mban soleta, jo elementi që nuk i prek).</summary>
        public bool Holds => !OnSlab && !Free && Rest is null;
        public string Ref => RefAs.Length > 0 ? RefAs : Id.Length == 0 ? "" : (Column ? "kolonë:" : "mur:") + Id;
    }
    /// <summary>
    /// Muri mbi soletë: lartësia, trashësia dhe gjatësia e tij, elementet e modelit; On = vijat e aksit pa mbështetje poshtë (pikat çdo ≈ 10 cm),
    /// Held = copat që vazhdojnë mbi një mur poshtë (ato mbajnë soletën).
    /// </summary>
    public sealed record WallRest(double H, double T, double Len, IReadOnlyList<string> Ids, List<List<P2>> On, List<List<P2>> Held);
    /// <summary>
    /// Koka e kolonës nën soletë (soleta pa trarë): kapiteli (konturi sipër, lartësia hH) dhe/ose pllaka e trashësimit
    /// (konturi, trashësia shtesë hD nën soletë); Col = prerja e kolonës poshtë soletës; Tag = "KP1"… (tipi i kokës).
    /// </summary>
    public sealed record ColHead(Capital Cap, List<P2>? CapPoly, List<P2>? DropPoly, List<P2> Col, P2 C)
    {
        public string Tag { get; set; } = "";
        public double CapDepth => CapPoly is null ? 0 : Cap.Depth;
        public double DropT => DropPoly is null ? 0 : Cap.DropT;
        public string Key => $"{Cap.Kind}|{Cap.Round}|{Math.Round(Cap.B)}|{Math.Round(Cap.H)}|{Math.Round(CapDepth)}|{Math.Round(Cap.DropB)}|{Math.Round(Cap.DropH)}|{Math.Round(DropT)}";
        /// <summary>Përshkrimi për shënimet: "pllakë trashësimi 240x240 cm, +15 cm nën soletë; kapitel Ø150, h = 45 cm".</summary>
        public string Text
        {
            get
            {
                var t = new List<string>();
                if (DropPoly is not null) t.Add($"pllakë trashësimi {Num.Cm(Cap.DropB)}x{Num.Cm(Cap.DropH > 0 ? Cap.DropH : Cap.DropB)} cm, +{Num.Cm(Cap.DropT)} cm nën soletë");
                if (CapPoly is not null) t.Add(Cap.Round ? $"kapitel konik Ø{Num.Cm(Cap.B)}, h = {Num.Cm(Cap.Depth)} cm"
                                                         : $"kapitel {Num.Cm(Cap.B)}x{Num.Cm(Cap.H > 0 ? Cap.H : Cap.B)} cm, h = {Num.Cm(Cap.Depth)} cm");
                return string.Join(" + ", t);
            }
        }
    }
    public sealed record BeamEl(List<P2> Poly, P2 Mid, P2 U, double W, double Ln, string Label, string Size)
    {
        /// <summary>Id e elementit të hapësirës për redaktorin live.</summary>
        public string Id { get; init; } = "";
        /// <summary>Aksi i linjës ("B", "3"); bosh kur trau nuk bie mbi aks.</summary>
        public string Axis { get; init; } = "";
        /// <summary>Copat e tjera të modelit brenda së njëjtës hapësirë: i njëjti emër.</summary>
        public IReadOnlyList<string> Also { get; init; } = Array.Empty<string>();
        /// <summary>Sa del kuota e traut nga kuota e katit (mm).</summary>
        public double Dz { get; init; }
        /// <summary>Lartësia e traut (mm).</summary>
        public double H { get; init; }
        /// <summary>Në kuotë tjetër, pa prekur në lartësi asnjë soletë: nuk është mbështetje e soletave.</summary>
        public bool Free { get; init; }
    }

    /// <summary>Shenja e redaktorit live për një soletë/themel të planit (bosh kur nuk redaktohet).</summary>
    public static string RefOf(SlabEl s) => s.Id.Length == 0 ? "" : s.Kind switch
    {
        SlabKind.Footing => "themel:" + s.Id,
        SlabKind.Ramp when !double.IsNaN(s.ZLow) && s.Z - s.ZLow > 100 => "rampë:" + s.Id,
        SlabKind.Pool => "pishinë:" + s.Id,
        SlabKind.JoistCross or SlabKind.JoistOne => "traveta:" + s.Id,
        SlabKind.Cap or SlabKind.Pit or SlabKind.HollowCore => "",
        _ => "soletë:" + s.Id,
    };
    static string? NullIfEmpty(string s) => s.Length == 0 ? null : s;
    /// <summary>Soleta në plan; te rampa ZLow = kuota e skajit të poshtëm dhe Down = drejtimi i zbritjes.</summary>
    public sealed record SlabEl(List<P2> Outer, List<List<P2>> Holes, double Z, double H, SlabKind Kind, string Mark, string Type,
                                double ZLow = double.NaN, P2 Down = default, string Id = "", double Wall = 0)
    {
        /// <summary>Në kuotë tjetër nga kati (deri 60 cm): mbushja dhe kuota e vet; travetat mbeten traveta.</summary>
        public bool Off { get; init; }
        /// <summary>Klasa e betonit kur soleta ka të vetën, të ndryshme nga ajo e projektit (përndryshe bosh): katet me klasa të ndryshme nuk bëhen një plan tip.</summary>
        public string Concrete { get; init; } = "";
        /// <summary>Travetat e zgjedhura për këtë solet; null = rregullat.</summary>
        public JoistSpec? Joist { get; init; }
        /// <summary>Rampa: profili me kalimet (i njëjti me fletën K-RA).</summary>
        public RampCase? Ramp { get; init; }
    }
    /// <summary>Krah ose pushim shkalle: gjurma, shtegu i ngjitjes From → To, kuotat, numri i ngjitjeve (0 = pushim).</summary>
    public sealed record PileEl(P2 C, double D, string Mark);
    /// <summary>Krahu/pushimi i shkallës në plan; Path = vija e ecjes së krahut të lakuar (helikoidale), nga poshtë lart.</summary>
    public sealed record StairEl(List<P2> Poly, P2 From, P2 To, double Z0, double Z1, int Steps, string Mark, string Type, double T, string Id = "",
                                 List<P2>? Path = null);

    /// <summary>Përmbajtja e planit të një niveli (ose të disa niveleve identike: plan TIP), koordinata plani në mm.</summary>
    public sealed class Floor
    {
        public List<Level> Levels { get; } = new();
        /// <summary>Katet e njëjta të kullave tip: nuk vizatohen, por numërohen (<see cref="Copies"/>).</summary>
        public List<Level> Twins { get; } = new();
        /// <summary>Te kati i përbashkët: kullat që ngrihen mbi të.</summary>
        public List<Tower> Over { get; } = new();
        /// <summary>Sa herë ndërtohet ky kat (katet TIP dhe kullat tip).</summary>
        public int Copies => Math.Max(1, Levels.Count + Twins.Count);
        /// <summary>Kulla e planit; "" = kat i përbashkët ose projekt me një objekt.</summary>
        public string Tower => Levels.Count > 0 ? Levels[0].Tower : "";
        /// <summary>"KATI 1 ÷ KATI 3"; te kullat "KULLA A · KATI 1 ÷ KATI 3", dhe me kullat tip "KULLA A, KULLA C · KATI 1".</summary>
        public string Label => Levels.Count == 0 ? "" : (Tower.Length == 0 ? "" : string.Join(", ", Twins.Select(l => l.Tower).Prepend(Tower).Distinct()) + " · ")
                             + (Levels.Count > 1 ? $"{Edit.PlanTowers.Short(Levels[0])} ÷ {Edit.PlanTowers.Short(Levels[^1])}" : Edit.PlanTowers.Short(Levels[0]));
        public bool Has(Level l) => Levels.Contains(l) || Twins.Contains(l);
        public double Z { get; set; }
        public bool Lowest { get; set; }
        public List<CutEl> Cuts { get; private set; } = new();
        public List<BeamEl> Beams { get; private set; } = new();
        /// <summary>Plani TIP: trarët e kateve sipër të parit, me markat e tyre (betoni është i njëjtë, armimi jo gjithmonë: <see cref="MarksByFloor"/>).</summary>
        public List<(Level Level, List<BeamEl> Beams)> Upper { get; } = new();
        /// <summary>I njëjti plan me markat e trarëve të katit <paramref name="l"/>; vetë plani kur asnjë nuk quhet ndryshe.</summary>
        public Floor At(Level l)
        {
            if (Upper.FirstOrDefault(u => u.Level == l).Beams is not { } own || OtherMarks(this, own) is not { Count: > 0 } other) return this;
            var c = (Floor)MemberwiseClone(); var now = other.ToDictionary(x => x.Beam, x => x.Now); c.Beams = Beams.Select(b => now.TryGetValue(b, out var n) ? b with { Label = n } : b).ToList(); return c;
        }
        /// <summary>Radieri i katit është vetëm një pllakë e vogël (kafazi mbi pilota), jo themeli i gjithë objektit.</summary>
        public bool SmallRaft
        {
            get
            {
                var b = Box.Empty; foreach (var q in Slabs.Where(s => s.Kind is SlabKind.Raft or SlabKind.Pit).SelectMany(s => s.Outer)) b.Add(q);
                if (!Lowest || !Slabs.Any(s => s.Kind == SlabKind.Raft) || Math.Max(b.W, b.H) > 9000) return false; var all = FloorBox(this); return b.W * b.H <= 0.2 * all.W * all.H;
            }
        }
        /// <summary>"Pllaka e kafazit" kur mbi të ngrihet kafazi, përndryshe "Pllaka e themelit".</summary>
        public string SmallName => Cuts.Any(c => c.Core && Slabs.Any(s => s.Kind == SlabKind.Raft && Geo.Inside(s.Outer, Geo.Centroid(c.Poly)))) ? "Pllaka e kafazit" : "Pllaka e themelit";
        /// <summary>I njëjti kat, vetëm me këto pllaka dhe me kolonat, muret e pilotat e tyre: fleta e një pllake të vogël nuk vizaton gjithë katin.</summary>
        public Floor Only(IReadOnlyList<SlabEl> keep)
        {
            var c = (Floor)MemberwiseClone(); c.Part = true; bool On(P2 q) => keep.Any(s => Geo.Inside(s.Outer, q)); c.Slabs = keep.ToList(); c.Beams = new(); c.Stairs = new(); c.Site = new();
            c.Cuts = Cuts.Where(x => On(Geo.Centroid(x.Poly))).ToList(); c.Piles = Piles.Where(x => On(x.C)).ToList(); return c;
        }
        public List<SlabEl> Slabs { get; private set; } = new();
        public List<StairEl> Stairs { get; private set; } = new();
        /// <summary>Sa shkallë ka plani: krahët dhe sheshpushimi i së njëjtës shkallë numërohen një herë.</summary>
        public int StairCount => Vk.Core.Analysis.StairTowers.Count(Stairs.Select((s, i) => new Element { Id = $"{i}", Mark = s.Mark, Outline = s.Poly.Select(q => new P3(q.X, q.Y, 0)).ToList() }));
        /// <summary>Shtrirja e rrjetës së akseve kur objekti po vizatohet nga fillimi: akset dhe kuotat dalin të plota edhe pa asnjë element; bosh te fletët.</summary>
        public List<P2> Site { get; set; } = new();
        /// <summary>Pilotat nën themel (vetëm te plani më i ulët): qendra, D dhe marka PLn.</summary>
        public List<PileEl> Piles { get; private set; } = new();
        /// <summary>Vetëm një pllakë e katit (<see cref="Only"/>): kuotat 15 mm larg saj dhe aksi më i afërt në çdo drejtim.</summary>
        public bool Part { get; private set; }
        /// <summary>Trarët e pushimit që nuk janë në model (supozohen nga armimi i shkallës): konturi në plan.</summary>
        public List<List<P2>> Supposed { get; } = new();
        public string Sig { get; set; } = "";
        /// <summary>N paraprake e kolonave dhe mureve, e njëjtë për të gjitha katet: llogaritet një herë kur katet projektohen bashkë.</summary>
        internal Lazy<Dictionary<string, double>>? Down { get; set; }
        public bool Typical => Levels.Count > 1;
        public bool Empty => Cuts.All(c => c.Through) && Beams.Count == 0 && Slabs.Count == 0 && Stairs.Count == 0;
        /// <summary>Trarët, kolonat dhe muret që ndajnë panelet (jo ata në kuotë tjetër që nuk i prekin soletat).</summary>
        public List<IReadOnlyList<P2>> Obstacles => Beams.Where(b => !b.Free).Select(b => (IReadOnlyList<P2>)b.Poly).Concat(Cuts.Where(c => !c.Free).Select(c => (IReadOnlyList<P2>)c.Poly)).ToList();
        /// <summary>Mbështetjet e soletave: si <see cref="Obstacles"/>, pa kolonat e transferuara mbi soletë.</summary>
        public List<IReadOnlyList<P2>> Supports => Beams.Where(b => !b.Free).Select(b => (IReadOnlyList<P2>)b.Poly).Concat(Cuts.Where(c => c.Holds).Select(c => (IReadOnlyList<P2>)c.Poly)).Concat(HeldWalls).ToList();
        /// <summary>Copat e mureve mbi soletë që kanë mur poshtë (<see cref="WallRest.Held"/>).</summary>
        public IEnumerable<IReadOnlyList<P2>> HeldWalls => Cuts.Where(c => c.Rest is not null).SelectMany(c => c.Rest!.Held);
    }

    static readonly Regex JoistRx = new(@"TRAVET|\bST\s*\d|BLLOK|LATERO|PIGNAT|POLIST|\bEPS\b", RegexOptions.IgnoreCase);
    static readonly Regex OneWayRx = new(@"NJ[EË]\s*DREJT|1\s*D\b|NJ[EË]DREJT|ONE.?WAY", RegexOptions.IgnoreCase);
    static readonly Regex HollowRx = new(@"ALVEOL|HOLLOW|\bHC\s*\d|ZBRAZ[EË]TI|PARAPRES", RegexOptions.IgnoreCase);
    static readonly Regex PredalleRx = new(@"PREDAL|FILIGRAN|TRALICC", RegexOptions.IgnoreCase);
    static readonly Regex DeckRx = new(@"LLAMARIN|LAMIER|DECK|GRECAT|KOMPOZIT", RegexOptions.IgnoreCase);
    static readonly Regex WaffleRx = new(@"KASETON|WAFFLE|CASSETT", RegexOptions.IgnoreCase);
    static readonly Regex VoidRx = new(@"BUBBLE|U-?BOOT|COBIAX|BOSHLL", RegexOptions.IgnoreCase);
    static readonly Regex PoolRx = new(@"PISHIN|POOL|BASEN|PISCIN", RegexOptions.IgnoreCase);
    static readonly Regex PitRx = new(@"GROP|\bPIT\b|LIFT\s*PIT|FOSS[AE]|UNTERFAHRT", RegexOptions.IgnoreCase);
    static readonly Regex RampRx = new(@"RAMP", RegexOptions.IgnoreCase);

    /// <summary>Pllakë themeli (radier); pilota është edhe ajo "themel", por jo pllakë.</summary>
    public static bool IsRaft(Element e) => e.Cat is Cat.Foundation or Cat.Slab && !Rules.PileDesign.IsPile(e) && KindOf(e) == SlabKind.Raft;
    /// <summary>Lloji i soletës nga emri i tipit (Revit/MIDAS).</summary>
    public static SlabKind KindOf(Element e)
    {
        var t = e.Type + " " + e.Mark;
        if (e.Role == "kokë") return SlabKind.Cap;
        if (e.Role is "themel" or "shirit") return SlabKind.Footing;
        if (PitRx.IsMatch(t)) return SlabKind.Pit;
        if (e.Cat == Cat.Foundation) return SlabKind.Raft;
        if (PoolRx.IsMatch(t)) return SlabKind.Pool;
        if (RampRx.IsMatch(t) || e.Outline.Count >= 3 && e.Outline.Max(q => q.Z) - e.Outline.Min(q => q.Z) > 100) return SlabKind.Ramp;
        if (HollowRx.IsMatch(t)) return SlabKind.HollowCore;
        if (PredalleRx.IsMatch(t)) return SlabKind.Predalle;
        if (VoidRx.IsMatch(t)) return SlabKind.Voided;   // para llamarinës: "BUBBLEDECK" ka brenda "DECK"
        if (DeckRx.IsMatch(t)) return SlabKind.Deck;
        if (WaffleRx.IsMatch(t)) return SlabKind.Waffle;
        if (JoistRx.IsMatch(t)) return OneWayRx.IsMatch(t) ? SlabKind.JoistOne : SlabKind.JoistCross;
        return SlabKind.Solid;
    }

    internal static bool IsJoist(SlabKind k) => k is SlabKind.JoistCross or SlabKind.JoistOne;

    // ======================================================================================================
    // 1. Përmbajtja e çdo niveli
    // ======================================================================================================

    /// <summary>Planet e projektit, nga poshtë lart; katet identikë të njëpasnjëshëm bashkohen në një plan TIP.</summary>
    public static List<Floor> Floors(VkProject p, Urim r) => Floors(p, r, null);

    /// <param name="found">Kur jepet: këtu mblidhen panelet pa soletë të çdo kati (kuota dhe kontura), para se katet identikë të bashkohen.</param>
    internal static List<Floor> Floors(VkProject p, Urim r, List<(double Z, List<P2> Cell)>? found)
    {
        List<RampCase>? ramps = null; Dictionary<string, string>? pits = null, marks = null;
        var book = new LevelBook(p); var all = book.All;
        if (all.Count == 0) return new();
        // pilotat dhe kokat: markat PLn/KKn nga projektimi (shkruhen te elementet)
        PileDesign.Normalize(p);
        if (p.Elements.Any(PileDesign.IsPile)) PileDesign.Run(p, r);
        if (p.Elements.Any(e => Footings.IsPad(e) || Footings.IsStrip(e) || Footings.IsTie(e) || Footings.IsRib(e))) Footings.Run(p, r);
        var stacks = Columns.Stacks(p, r);
        Columns.Group(stacks);
        var wres = p.Of(Cat.Wall).Any() ? Walls.Build(p, r) : null;
        // muret e pishinës hapin në redaktor pishinën (fundi + muret)
        var poolOf = p.Elements.Where(e => Rules.PoolDesign.IsPoolSlab(e) && e.Rebar.Count == 0 && Rules.PoolDesign.Why(p, e).Length == 0)
            .SelectMany(sl => Rules.PoolDesign.WallsOf(p, sl).Select(w => (W: w.Id, S: sl.Id))).GroupBy(x => x.W).ToDictionary(g => g.Key, g => g.First().S);
        var lines = Beams.Lines(p);
        Beams.Group(lines); Beams.NameBare(lines);

        // muret poshtë një kolone që fillon në kat: kolona qëndron mbi mur, jo mbi soletë
        var under = p.Of(Cat.Wall).Where(e => e.H > 500).Select(e => (E: e, P: Edit.PlanEl.Outline(e))).ToList();
        var unsupported = StairDesign.Unsupported(p, r);
        var res = new List<Floor>();
        // kulla tip ka të njëjtin plan me kullën e saj: ai vizatohet një herë (Twins)
        var typed = (p.Towers ?? new()).Where(t => t.Like.Length > 0).ToDictionary(t => t.Name, t => t.Like);
        foreach (var L in all.Where(l => !typed.ContainsKey(l.Tower)))
        {
            var fl = new Floor { Z = L.Elev, Lowest = L == all[0] };
            fl.Levels.Add(L);
            if (L.Tower.Length > 0) fl.Twins.AddRange(p.Levels.Where(l => typed.GetValueOrDefault(l.Tower) == L.Tower && Math.Abs(l.Elev - L.Elev) < 1));
            else if (p.Towers is { Count: > 0 } over) fl.Over.AddRange(over.Where(t => t.Zone.Count > 2));
            double z = L.Elev;

            // kolonat: kati sipër nivelit (prerja 1 m mbi soletë); te taraca kati poshtë
            foreach (var s in stacks)
            {
                var levels = book.At(s.At); if (!levels.Contains(L)) continue;
                bool At(double q) => LevelOf(q, levels) == L;
                var (st, above) = StoreyAt(s.Storeys, x => x.Z0, x => x.Z1, L, levels);
                // kolona e pandërprerë që kalon nga ky kat (p.sh. kati i ndërmjetëm): e prerë, si të tjerat
                bool through = st is null && (st = s.Storeys.FirstOrDefault(x => x.Z0 < z && x.Z1 > z + 1000)) is not null;
                if (st is null) continue;
                above |= through;
                double zc = through ? z : above ? st.Z0 : st.Z1;
                var sec = st.Sec;
                var loc = sec.Kind == ShapeKind.Circle ? Geo.CirclePts(sec.Center, sec.D / 2, 40) : sec.Outline.ToList();
                var poly = loc.Select(q => s.Global(q.X, q.Y, zc).XY).ToList();
                string size = sec.Kind == ShapeKind.Circle ? $"Ø{Num.Cm(sec.D)}" : sec.Regular ? sec.Label
                            : (sec.Name.Length > 0 ? sec.Name + " " : "") + $"{Num.Cm(sec.B)}x{Num.Cm(sec.H)}";
                // kolona e transferuar: fillon këtu dhe asnjë kat i saj nuk mbaron këtu (pa kolonë poshtë në të njëjtin vend)
                bool onSlab = above && !through && L != all[0] && !s.Storeys.Any(x => At(x.Z1))
                              && !stacks.Any(o => o != s && o.Storeys.Any(x => At(x.Z1))
                                                  && Geo.Inside(poly, o.Global(0, 0, z).XY))
                              && !under.Any(w => At(Edit.PlanLevel.Top(w.E)) && (Geo.Inside(w.P, s.Global(0, 0, z).XY) || Geo.DistToPoly(w.P, s.Global(0, 0, z).XY) < 50));
                // koka nën soletë: kapiteli/pllaka në majë të katit poshtë kësaj kuote
                ColHead? head = null;
                if (s.Storeys.Where(x => At(x.Z1)).OrderBy(x => Math.Abs(x.Z1 - z)).FirstOrDefault() is { Capital: { } cap } sb && (cap.HasHead || cap.HasDrop))
                {
                    var c0 = sb.Sec.Center;
                    List<P2> G(IEnumerable<P2> q) => q.Select(v => s.Global(v.X, v.Y, z).XY).ToList();
                    List<P2> Rect(double bw, double bh) => new() { c0 + new P2(-bw / 2, -bh / 2), c0 + new P2(bw / 2, -bh / 2), c0 + new P2(bw / 2, bh / 2), c0 + new P2(-bw / 2, bh / 2) };
                    var capPoly = cap.HasHead && cap.B > sb.Sec.MaxDim + 50
                        ? G(cap.Round ? Geo.CirclePts(c0, cap.B / 2, 48) : Rect(cap.B, cap.H > 0 ? cap.H : cap.B)) : null;
                    var dropPoly = cap.HasDrop ? G(Rect(cap.DropB, cap.DropH > 0 ? cap.DropH : cap.DropB)) : null;
                    var colLoc = sb.Sec.Kind == ShapeKind.Circle ? Geo.CirclePts(sb.Sec.Center, sb.Sec.D / 2, 40) : sb.Sec.Outline.ToList();
                    if (capPoly is not null || dropPoly is not null) head = new ColHead(cap, capPoly, dropPoly, G(colLoc), s.Global(c0.X, c0.Y, z).XY);
                }
                fl.Cuts.Add(new CutEl(poly, true, s.Mark.Length > 0 ? s.Mark : "K", size, Geo.BoundsOf(poly).Center, false, "", false, !above,
                                      onSlab, st.Col.Req?.Foot ?? 0, head) { Id = st.Col.Id, Dz = zc - z, Through = through, Free = !above && zc - z > ZTol && At(st.Z0) });
            }

            // muret: dyert dhe dritaret që pret prerja (1 m mbi soletë) lënë boshllëk
            var feet = new List<(int Cut, List<P2> Pts, WallStorey W)>();
            if (wres is not null)
                foreach (var s in wres.Stacks)
                {
                    var levels = book.At(s.Mid); if (!levels.Contains(L)) continue;
                    bool At(double q) => LevelOf(q, levels) == L;
                    var (st, above) = StoreyAt(s.Storeys, x => x.Z0, x => x.Z1, L, levels);
                    bool through = st is null && (st = s.Storeys.FirstOrDefault(x => x.Z0 < z && x.Z1 > z + 1000)) is not null;
                    if (st is null) continue;
                    above |= through;
                    double zcut = (through ? z : st.Z0) + 1000;
                    var cuts = above ? st.Openings.Where(o => o.Z0 <= zcut && o.Z1 >= zcut).OrderBy(o => o.U0).ToList() : new();
                    double u0 = st.U0, u1 = st.U1;
                    var spans = new List<(double A, double B)>();
                    double u = u0;
                    foreach (var o in cuts)
                    {
                        if (o.U0 > u + 1) spans.Add((u, Math.Min(o.U0, u1)));
                        u = Math.Max(u, o.U1);
                    }
                    if (u1 > u + 1) spans.Add((u, u1));
                    var asm = wres.Assemblies.FirstOrDefault(a => a.Id == s.Assembly); List<string>? own = null;
                    var parts = above ? spans.Select(q => (St: st, q.A, q.B, Below: false, Z: through ? z : st.Z0)).ToList()
                                      : spans.SelectMany(q => WallTops(s, st, q.A, q.B)).Select(q => (St: st, q.A, q.B, Below: true, Z: q.Top)).ToList();
                    // muri sipër është më i shkurtër: pjesa tjetër e murit poshtë mbaron këtu dhe del edhe ajo
                    if (above && s.Storeys.Where(x => x != st && At(x.Z1)).OrderBy(x => Math.Abs(x.Z1 - z)).FirstOrDefault() is { } lo)
                        foreach (var (a, b) in new[] { (lo.U0, Math.Min(lo.U1, u0)), (Math.Max(lo.U0, u1), lo.U1) })
                            if (b - a > 100) parts.AddRange(WallTops(s, lo, a, b).Select(q => (lo, q.A, q.B, true, q.Top)));
                    foreach (var (ws, a, b, below, zw) in parts)
                    {
                        var poly = Analysis.WallCorners.Outline(s, ws, a, b, a <= ws.U0 + 1, b >= ws.U1 - 1);   // skajet e lidhura (L, T): qoshja e plotë
                        fl.Cuts.Add(new CutEl(poly, false, s.Mark, Num.Cm(ws.T), s.At((ws.U0 + ws.U1) / 2, ws.Off),
                                              s.Kind == WallKind.Core, asm?.Mark ?? "", s.Kind == WallKind.Basement, below)
                                    { Id = s.Storeys.SelectMany(x => x.Els).FirstOrDefault()?.Id ?? "", Also = own ??= s.Storeys.SelectMany(x => x.Els).Select(x => x.Id).ToList(), Dz = zw - z, Through = through,
                                      Free = below && zw - z > ZTol && At(ws.Z0),      // parapet i ulët mbi soletën e ulur
                                      Arc = s.Axis is { } sx ? sx.R ?? 0 : null,
                                      RefAs = s.Storeys.SelectMany(x => x.Els).Select(x => poolOf.GetValueOrDefault(x.Id)).FirstOrDefault(x => x is not null) is { } ps ? "pishinë:" + ps : "" });
                        if (above && !below && !through && L != all[0] && b - a > 100)
                        {
                            int k = Math.Max(1, (int)Math.Round((b - a) / 100));
                            feet.Add((fl.Cuts.Count - 1, Enumerable.Range(0, k).Select(q => s.At(a + (b - a) * (q + 0.5) / k, ws.Off)).ToList(), ws));
                        }
                    }
                }

            // trarët e këtij plani (në kuotë, të ulur ose të ngritur ≤ 60 cm, si soletat): copë për çdo hapësirë (aks–aks), të prera
            // më pas nga kolonat dhe muret; linja me shkallëzim: çdo hapësirë sipas kuotës së vet
            foreach (var ln in lines)
                foreach (var sp in ln.Spans)
                {
                    var levels = book.For(sp.El); if (!levels.Contains(L)) continue;
                    double zt = sp.Sloped ? ln.Z : Math.Max(sp.Z0, sp.Z1);
                    var own = LevelOf(zt, levels); if (own is null) { zt = ln.Z; own = LevelOf(zt, levels); }
                    if (own != L) continue;
                    double h = sp.B / 2;
                    var a = ln.A + ln.U * sp.S0; var b = ln.A + ln.U * sp.S1; var n = ln.V * h;
                    // skaji i linjës te muri ose trau i pjerrët: prerja ndjek aksin e mbështetjes, që trau të mos dalë jashtë saj;
                    // te trau shkon deri te faqja e jashtme e tij (qoshja e dy trarëve mbyllet e plotë)
                    (P2 K, P2 D) Skew(BeamSupport? x, bool end)
                    {
                        if (!end || x?.El is not { Cat: Cat.Wall or Cat.Beam } e || CurveAxis.Of(e) is not null) return default;
                        var ds = (e.P2.XY - e.P1.XY).Unit; double dv = ds.Dot(ln.V);
                        return Math.Abs(dv) < 0.4 ? default : (ln.U * (h * ds.Dot(ln.U) / dv), e.Cat == Cat.Beam ? ln.U * (e.B / 2 / Math.Abs(dv)) : default);
                    }
                    var (ka, da) = Skew(sp.Left, sp == ln.Spans[0]); var (kb, db) = Skew(sp.Right, sp == ln.Spans[^1]);
                    var poly = new List<P2> { a - n - ka - da, b - n - kb + db, b + n + kb + db, a + n + ka - da };
                    string size = $"{Num.Cm(sp.B)}x{Num.Cm(sp.H)}";
                    fl.Beams.Add(new BeamEl(poly, ln.A + ln.U * sp.Mid, ln.U, sp.B, sp.Ln, sp.Label(ln.Mark.Length > 0 ? ln.Mark : "T"), size) { Id = sp.El.Id, Dz = zt - z, H = sp.H, Axis = ln.Axis, Also = Rest(ln, sp) });
                }
            static string[] Rest(BeamLine ln, BeamSpan sp) => ln.Elements.Count == ln.Spans.Count ? Array.Empty<string>()
                : ln.Elements.Where(e => ln.Spans.All(q => q.El != e) && ln.SpanAt((ln.SOf(e.P1) + ln.SOf(e.P2)) / 2) == sp).Select(e => e.Id).ToArray();

            // soletat dhe radieri që i takojnë këtij plani (shih Owner): në kuotë, të ulura/ngritura ≤ 60 cm, rampat, pishinat
            foreach (var e in p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count >= 3))
            {
                if (Owner(e, book) != L) continue;
                double zs = e.Outline.Max(q => q.Z), zl = e.Outline.Min(q => q.Z);
                var kind = KindOf(e);
                bool offLevel = kind is not (SlabKind.Ramp or SlabKind.Pool or SlabKind.Pit or SlabKind.Cap or SlabKind.Footing) && Math.Abs(zs - z) > ZTol;
                if (offLevel && kind is (SlabKind.Solid or SlabKind.Raft)) kind = SlabKind.Other;       // travetat, alveolare… mbeten ato që janë
                double hh = e.B > 0 ? e.B : kind is SlabKind.Raft or SlabKind.Footing ? r.DefaultFoundation : IsJoist(kind) ? r.JoistDepth : r.DefaultSlab;
                string mark = e.Mark.Length > 0 ? e.Mark : kind switch
                {
                    SlabKind.Raft => "Themel",
                    SlabKind.JoistCross or SlabKind.JoistOne => "ST",
                    SlabKind.HollowCore => "HC",
                    SlabKind.Predalle => "SP",
                    SlabKind.Deck => "SK",
                    SlabKind.Waffle => "SW",
                    SlabKind.Voided => "SB",
                    SlabKind.Ramp => "R" + (fl.Slabs.Count(x => x.Kind == SlabKind.Ramp) + 1),
                    SlabKind.Pool => "PISHINA",
                    SlabKind.Pit => (pits ??= PitDesign.Marks(p, r)).GetValueOrDefault(e.Id, "GROPA"),       // si te fleta K-TH
                    SlabKind.Cap => "KK",
                    SlabKind.Footing => e.Role == "shirit" ? "TS" : "TH",
                    _ => "S" + Num.Cm(hh),
                };
                var outer = Geo.Clean(e.Outline.Select(q => q.XY).ToList());
                var holes = e.Holes.Where(h => h.Count >= 3).Select(h => Geo.Clean(h.Select(q => q.XY).ToList())).ToList();
                if (kind == SlabKind.Ramp)
                {
                    var down = Slope(e.Outline);
                    ramps ??= RampDesign.Shapes(p, r);
                    var rc = ramps.FirstOrDefault(c => c.Ids.Contains(e.Id));       // emri si në fletën K-RA: një numërim për gjithë projektin
                    fl.Slabs.Add(new SlabEl(outer, holes, zs, hh, kind, rc?.Mark ?? mark, e.Type, zl, down, e.Id) { Ramp = rc });
                }
                else fl.Slabs.Add(new SlabEl(outer, holes, zs, hh, kind, mark, e.Type, Id: e.Id, Wall: kind == SlabKind.Pit ? (e.H > 0 ? e.H : r.PitWall > 0 ? r.PitWall : hh) : 0) { Joist = IsJoist(kind) ? e.Joist : null, Off = offLevel, Concrete = ConcreteClass.Own(p.Info, e) });
            }
            // gropa e ashensorit: radieri sipër saj merr hapjen (drita e gropës) kur nuk e ka të modeluar
            foreach (var g in fl.Slabs.Where(x => x.Kind == SlabKind.Pit).ToList())
            {
                var gc = Geo.Centroid(g.Outer);
                foreach (var rf in fl.Slabs.Where(x => x.Kind == SlabKind.Raft && Geo.Inside(x.Outer, gc)))
                    if (!rf.Holes.Any(h => Geo.Inside(h, gc) || Geo.Inside(g.Outer, Geo.Centroid(h)))) rf.Holes.Add(g.Outer.ToList());      // dy hapje me mur ndarës: mbeten të dyja
            }

            // shkallët: krahët dhe pushimet që nisin nga ky kat deri te tjetri
            foreach (var e in p.Of(Cat.Stair).Where(e => e.Outline.Count >= 3))
            {
                double z0 = Math.Min(e.P1.Z, e.P2.Z), z1 = Math.Max(e.P1.Z, e.P2.Z);
                var own = book.For(e).LastOrDefault(l => l.Elev <= z0 + ZTol);
                if (own != L) continue;
                var from = e.P1.Z <= e.P2.Z ? e.P1.XY : e.P2.XY; var to = e.P1.Z <= e.P2.Z ? e.P2.XY : e.P1.XY;
                int steps = e.Steps > 0 ? e.Steps : z1 - z0 > 100 ? (int)Math.Round((z1 - z0) / 170) : 0;
                List<P2>? path = null;
                if (Vk.Core.Analysis.StairForms.Curved(e))
                {
                    var pp = e.Path!.ToList(); if (pp[0].Z > pp[^1].Z) pp.Reverse();
                    path = pp.Select(q => q.XY).ToList();
                }
                // krahu me shkelës të kthyer: vija e ecjes nga kontura (Revit-i jep vijën e drejtë, ku ngritjet nuk nxënë)
                else if (Vk.Core.Analysis.StairForms.Winder(e)) path = Vk.Core.Analysis.WinderPath.Of(e.Outline.Select(q => q.XY).ToList(), from, to);
                fl.Stairs.Add(new StairEl(Geo.Clean(e.Outline.Select(q => q.XY).ToList()), from, to, z0, z1, steps,
                                          (marks ??= Vk.Core.Analysis.StairTowers.Marks(p)).GetValueOrDefault(e.Id, "SHK1"), e.Type, e.B > 0 ? e.B : 180, e.Id, path));
            }

            // trarët e pushimit që mungojnë në model: me vijë të ndërprerë, si te fleta e shkallës
            foreach (var (_, ld) in unsupported.Where(x => ReferenceEquals(book.At(x.Landing.Outline.Count >= 3 ? Geo.Centroid(x.Landing.Outline) : x.Flight.From).LastOrDefault(l => l.Elev <= x.Landing.Z + ZTol), L)))
            {
                var (a, b) = ld.Supposed!.Value; var n = (b - a).Unit.Perp * (StairPlate.SupposedB / 2);
                fl.Supposed.Add(new() { a - n, b - n, b + n, a + n });
            }

            ReachSupports(fl);
            // elementet në kuotë tjetër që nuk i prekin soletat e katit (p.sh. trau 50 cm poshtë soletës) nuk i mbajnë ato
            for (int i = 0; i < fl.Beams.Count; i++) if (fl.Beams[i] is var b0 && Loose(fl, b0.Poly, z + b0.Dz, z + b0.Dz - b0.H, b0.Dz)) fl.Beams[i] = b0 with { Free = true };
            for (int i = 0; i < fl.Cuts.Count; i++) if (fl.Cuts[i] is { Below: true } c0 && Loose(fl, c0.Poly, z + c0.Dz, double.MinValue, c0.Dz)) fl.Cuts[i] = c0 with { Free = true };

            foreach (var (k, pts, ws) in feet) if (fl.Cuts[k].RefAs.Length == 0 && Standing(fl, fl.Cuts[k], pts, ws, under) is { } rest) fl.Cuts[k] = fl.Cuts[k] with { Rest = rest };

            // panelet pa soletë të mbyllura nga trarë/mure: traveta të kryqëzuara (vetëm kur kati ka soleta të modeluara)
            if (r.PlanEmptyPanelsJoist && !p.PanelsFilled && !fl.Lowest && fl.Slabs.Any(s => !s.Off))
                foreach (var cell in EmptyPanels(p, fl))
                {
                    // kuota e shumicës së trarëve përreth: pjesa e ulur −0.15 merr soletë në −0.15
                    var near = fl.Beams.Where(b => cell.Count(q => Geo.DistToPoly(b.Poly, q) < 150 || Geo.Inside(b.Poly, q)) >= 2).ToList();
                    double dz = near.GroupBy(b => Math.Abs(b.Dz) <= ZTol ? 0 : Math.Round(b.Dz)).OrderByDescending(g => g.Sum(b => b.Ln)).ThenBy(g => Math.Abs(g.Key)).FirstOrDefault()?.Key ?? 0;
                    found?.Add((z + dz, cell)); fl.Slabs.Add(new SlabEl(cell, new(), z + dz, r.JoistDepth, SlabKind.JoistCross, "ST", "traveta") { Off = dz != 0 });
                }

            // pilotat nën themel: te plani më i ulët, me vijë të ndërprerë
            if (fl.Lowest)
                foreach (var e in p.Elements.Where(PileDesign.IsPile))
                    fl.Piles.Add(new PileEl(e.P2.XY, e.B, e.Mark.Length > 0 ? e.Mark : "PL"));

            if (fl.Empty) continue;
            // kokat e kolonave: pllaka/kapiteli i prerë te skaji i soletës (kolona anësore ose qoshe)
            for (int i = 0; i < fl.Cuts.Count; i++)
                if (fl.Cuts[i].Head is { } hd && fl.Slabs.FirstOrDefault(x => Geo.Inside(x.Outer, hd.C)) is { } sl)
                {
                    List<P2>? Clip(List<P2>? q)
                    {
                        if (q is null) return null;
                        var bb = Geo.BoundsOf(q); var ob = Geo.BoundsOf(sl.Outer);
                        if (bb.MinX >= ob.MinX && bb.MaxX <= ob.MaxX && bb.MinY >= ob.MinY && bb.MaxY <= ob.MaxY && q.All(v => Geo.Inside(sl.Outer, v))) return q;
                        var c = ClipConvex(sl.Outer, q);
                        return c.Count >= 3 ? c : null;
                    }
                    fl.Cuts[i] = fl.Cuts[i] with { Head = hd with { CapPoly = Clip(hd.CapPoly), DropPoly = Clip(hd.DropPoly) } };
                }
            fl.Sig = Signature(fl);
            res.Add(fl);
        }
        // tipet e kokave KP1, KP2… (të njëjta në të gjithë projektin)
        var heads = res.SelectMany(f => f.Cuts).Where(c => c.Head is not null).Select(c => c.Head!).ToList();
        foreach (var (g, i) in heads.GroupBy(h => h.Key).Select((g, i) => (g, i)))
            foreach (var h in g) h.Tag = $"KP{i + 1}";

        // katet identikë të njëpasnjëshëm → plan TIP
        var merged = new List<Floor>();
        foreach (var fl in res)
        {
            var last = merged.LastOrDefault();
            if (last is not null && !last.Lowest && !fl.Lowest && last.Sig == fl.Sig && last.Tower == fl.Tower) { last.Levels.Add(fl.Levels[0]); last.Twins.AddRange(fl.Twins); last.Upper.Add((fl.Levels[0], fl.Beams)); continue; }
            merged.Add(fl);
        }
        return merged;
    }

    /// <summary>
    /// Plani ku vizatohet soleta: në kuotën e një niveli → ai nivel; rampa → niveli te skaji i saj i sipërm; pishina → niveli
    /// i buzës (kati i vet kur dihet, përndryshe i pari sipër fundit, deri 4.5 m); soletat e ulura ose të ngritura deri 60 cm (jashtë −0.15, banjat, terracat)
    /// → niveli më i afërt (kur janë në mes, ai sipër).
    /// </summary>
    public static Level? Owner(Element e, IReadOnlyList<Level> levels)
    {
        if (e.Outline.Count == 0 || levels.Count == 0) return null;
        double zs = e.Outline.Max(q => q.Z);
        var exact = levels.FirstOrDefault(l => Math.Abs(l.Elev - zs) <= ZTol);
        var kind = KindOf(e);
        if (kind == SlabKind.Pool) return levels.Where(l => l.Elev >= zs - ZTol && l.Elev <= zs + 4500).OrderBy(l => l.Name == e.BaseLevel ? 0 : 1).ThenBy(l => l.Elev).FirstOrDefault() ?? exact;
        // gropa: niveli i radierit sipër saj (deri 3.5 m)
        if (kind == SlabKind.Pit) return levels.Where(l => l.Elev >= zs - ZTol && l.Elev <= zs + 3500).OrderBy(l => l.Elev).FirstOrDefault() ?? exact;
        if (exact is not null) return exact;
        if (kind == SlabKind.Ramp) return levels.OrderBy(l => Math.Abs(l.Elev - zs)).First();
        return LevelOf(zs, levels);
    }

    /// <summary>
    /// Si sipër, por rampa del te plani ku duket nga sipër: te kati i parë mbi të, kur aty nuk e mbulon soleta (jashtë objektit,
    /// ose nën hapjen e vet); pjesa nën soletë ose nën një rampë tjetër të atij kati mbetet te kati poshtë.
    /// </summary>
    public static Level? Owner(Element e, LevelBook book)
    {
        var lv = book.For(e); var near = Owner(e, lv); if (e.Outline.Count < 3 || KindOf(e) != SlabKind.Ramp) return near;
        double zs = e.Outline.Max(q => q.Z); var up = lv.FirstOrDefault(l => l.Elev >= zs - Drop); if (up is null || near is null || up.Elev <= near.Elev) return near;
        var poly = e.Outline.Select(q => q.XY).ToList(); var bb = Geo.BoundsOf(poly);
        var pts = (from i in Enumerable.Range(0, 12) from j in Enumerable.Range(0, 12) select new P2(bb.Min.X + bb.W * (i + 0.5) / 12, bb.Min.Y + bb.H * (j + 0.5) / 12)).Where(q => Geo.Inside(poly, q)).ToList();
        bool Over(Element s) => KindOf(s) == SlabKind.Ramp ? s.Id != e.Id && s.Outline.Min(q => q.Z) >= zs - ZTol && Owner(s, lv) == up : LevelOf(s.Outline.Max(q => q.Z), lv) == up;
        var over = book.Project.Of(Cat.Slab).Where(s => s.Outline.Count >= 3 && Over(s)).Select(s => (Outer: s.Outline.Select(q => q.XY).ToList(), Holes: s.Holes.Select(h => h.Select(q => q.XY).ToList()).ToList())).ToList();
        return pts.Count(q => over.Any(s => Geo.Inside(s.Outer, q) && !s.Holes.Any(h => Geo.Inside(h, q)))) * 2 > pts.Count ? near : up;
    }

    /// <summary>
    /// Niveli i planit për një kuotë: ai në atë kuotë, përndryshe më i afërti deri 60 cm (kur është në mes, ai sipër). I njëjtë për
    /// soletat, trarët, kolonat dhe muret: ajo që ndërtohet në −0.15 del në planin e katit 0.00.
    /// </summary>
    public static Level? LevelOf(double z, IReadOnlyList<Level> levels)
    {
        Level? best = null; double d = double.MaxValue;
        foreach (var l in levels)
        {
            double q = Math.Abs(l.Elev - z);
            if (q <= ZTol) return l;
            if (q <= Drop && (q < d || q == d && l.Elev > best!.Elev)) { best = l; d = q; }
        }
        return best;
    }

    /// <summary>
    /// Kati i kolonës ose murit në planin e nivelit L: ai që fillon aty (prerja 1 m mbi soletë); kur sipër nuk vazhdon, ai që mbaron
    /// aty (Above = false). Copa që fillon dhe mbaron brenda të njëjtit nivel (p.sh. −0.15 → 0.00) nuk është kat më vete.
    /// </summary>
    static (T? St, bool Above) StoreyAt<T>(IReadOnlyList<T> sts, Func<T, double> z0, Func<T, double> z1, Level L, IReadOnlyList<Level> levels) where T : class
    {
        bool At(double q) => LevelOf(q, levels) == L;
        var up = sts.Where(x => Math.Abs(z0(x) - L.Elev) <= ZTol || At(z0(x)) && !At(z1(x))).OrderBy(x => Math.Abs(z0(x) - L.Elev)).FirstOrDefault();
        return up is not null ? (up, true) : (sts.Where(x => At(z1(x))).OrderBy(x => Math.Abs(z1(x) - L.Elev)).FirstOrDefault(), false);
    }

    /// <summary>Një pikë brenda konturit: qendra, ose (te muri me hark, ku qendra bie jashtë tij) pranë mesit të brinjës më të gjatë.</summary>
    static P2 Within(IReadOnlyList<P2> poly)
    {
        var c = Geo.Centroid(poly); if (poly.Count < 5 || Geo.Inside(poly, c)) return c;
        var (a, b) = Enumerable.Range(0, poly.Count).Select(i => (A: poly[i], B: poly[(i + 1) % poly.Count])).MaxBy(e => (e.B - e.A).Len);
        return (a + b) / 2 + (b - a).Unit.Perp * (Geo.Area(poly) > 0 ? 30 : -30);
    }

    /// <summary>
    /// Pjesët e murit të katit poshtë nga a te b sipas majës së elementeve: muri që në një gjysmë mbaron në ±0.00 dhe në tjetrën në
    /// −0.15 del me dy pjesë, secila me kuotën e vet.
    /// </summary>
    static List<(double A, double B, double Top)> WallTops(WallStack s, WallStorey st, double a, double b)
    {
        var one = new List<(double, double, double)> { (a, b, st.Z1) };
        var els = st.Els.Where(e => e.H > 0).Select(e =>
        {
            double ua = s.Local(e.P1.XY).X, ub = s.Local(e.P2.XY).X; return (U0: Math.Min(ua, ub), U1: Math.Max(ua, ub), Top: Math.Min(st.Z1, Edit.PlanLevel.Top(e)));
        }).ToList();
        if (els.Count == 0 || els.All(e => st.Z1 - e.Top <= ZTol)) return one;
        if (s.Axis is not null) return new() { (a, b, els.Max(e => e.Top)) };
        var us = els.SelectMany(e => new[] { e.U0, e.U1 }).Where(u => u > a + 50 && u < b - 50).Append(a).Append(b).OrderBy(u => u).ToList();
        var res = new List<(double A, double B, double Top)>();
        for (int i = 0; i + 1 < us.Count; i++)
        {
            if (us[i + 1] - us[i] < 1) continue;
            double m = (us[i] + us[i + 1]) / 2, top = els.Where(e => e.U0 - 1 <= m && m <= e.U1 + 1).Select(e => e.Top).DefaultIfEmpty(res.Count > 0 ? res[^1].Top : st.Z1).Max();
            if (res.Count > 0 && Math.Abs(res[^1].Top - top) <= ZTol) res[^1] = (res[^1].A, us[i + 1], Math.Max(top, res[^1].Top)); else res.Add((us[i], us[i + 1], top));
        }
        return res.Count > 0 ? res : one;
    }

    /// <summary>
    /// Trarët dalin të plotë deri te faqja e traut, murit ose kolonës ku mbështeten, secila faqe e traut më vete: skaji që në model
    /// mbaron pak para mbështetjes (deri 25 cm), që pritet pingul te një element i pjerrët, ose trau më i gjerë se kolona, që në model
    /// mbaron te aksi i saj. Pa tra a mur aty, trau i gjerë shkon deri te faqja tjetër e kolonës a e murit ku mbaron (brenda soletës). Konsola e lirë mbetet si është.
    /// Cepi që del përtej traut ose murit anësor kthehet te faqja e tij.
    /// </summary>
    static void ReachSupports(Floor fl)
    {
        const double gap = 250, into = 20;
        var all = fl.Beams.Select(b => (P: b.Poly, Top: b.Dz, Bot: b.Dz - Math.Max(b.H, 100), Col: false))
            .Concat(fl.Cuts.Select(c => (P: c.Poly, Top: c.Below ? c.Dz : 1e6, Bot: c.Below || !c.OnSlab ? -1e6 : c.Dz, Col: c.Column)))
            .Select(x => (x.P, x.Top, x.Bot, x.Col, B: Geo.BoundsOf(x.P))).ToList();
        // muret e drejtë: qendra, drejtimi, gjatësia dhe trashësia
        var walls = fl.Cuts.Where(c => !c.Column && c.Holds && c.Arc is null).Select(c =>
        {
            var d = Enumerable.Range(0, c.Poly.Count).Select(e => c.Poly[(e + 1) % c.Poly.Count] - c.Poly[e]).MaxBy(v => v.Len).Unit; var n = d.Perp;
            double s0 = c.Poly.Min(q => q.Dot(d)), s1 = c.Poly.Max(q => q.Dot(d)), t0 = c.Poly.Min(q => q.Dot(n)), t1 = c.Poly.Max(q => q.Dot(n));
            return (D: d, C: d * ((s0 + s1) / 2) + n * ((t0 + t1) / 2), L: s1 - s0, T: t1 - t0, B: Geo.BoundsOf(c.Poly));
        }).Where(x => x.L > x.T).ToList();
        static bool Held(P2 q, IReadOnlyList<P2> p) => Geo.Inside(p, q) || Geo.DistToPoly(p, q) <= 3;
        static bool Touch(IReadOnlyList<P2> a, IReadOnlyList<P2> b) => a.Any(q => Geo.Inside(b, q) || Geo.DistToPoly(b, q) <= 50) || b.Any(q => Geo.Inside(a, q) || Geo.DistToPoly(a, q) <= 50);
        // largësia nga q përgjatë drejtimit deri ku vija hyn (ose del) nga poligoni
        static double Ray(P2 q, P2 dir, IReadOnlyList<P2> p, bool enter)
        {
            double best = double.MaxValue;
            for (int e = 0; e < p.Count; e++)
            {
                var a = p[e]; var c = p[(e + 1) % p.Count]; double L = (c - a).Len; if (L < 1) continue;
                var ed = (c - a) / L; double den = dir.Cross(ed); if (Math.Abs(den) < 0.2) continue;
                double t = (a - q).Cross(ed) / den, s = (a - q).Cross(dir) / den;
                if (t < 0 || s < -1 || s > L + 1 || t >= best || Geo.Inside(p, q + dir * (t + 5)) != enter) continue;
                best = t;
            }
            return best;
        }
        for (int i = 0; i < fl.Beams.Count; i++)
        {
            var b = fl.Beams[i]; if (b.Poly.Count != 4) continue;
            double top = b.Dz, bot = b.Dz - Math.Max(b.H, 100), reach = Math.Max(gap, b.W * 1.5); var u = b.U.Unit;
            var bb = Geo.BoundsOf(b.Poly).Inflate(gap + reach);
            var near = all.Where((x, j) => j != i && x.B.Overlaps(bb) && x.Bot < top - 50 && x.Top > bot + 50).ToList();
            if (near.Count == 0) continue;
            var poly = b.Poly.ToList(); bool ch = false; var mids = new List<P2>[] { new(), new() };
            foreach (var (k0, k1, dir) in new[] { (0, 3, u * -1), (1, 2, u) })
            {
                var m = (poly[k0] + poly[k1]) / 2;
                var free = new[] { k0, k1 }.Where(k => !near.Any(x => Held(poly[k], x.P))).ToList();
                if (free.Count == 0) continue;
                // mbështetja e skajit: ajo ku bie boshti, ose e para përpara tij brenda 25 cm
                var on = near.Where(x => Held(m, x.P)).ToList(); double ahead = 0;
                if (on.Count == 0)
                {
                    var f = near.Select(x => (X: x, T: Ray(m, dir, x.P, true))).Where(x => x.T <= gap).OrderBy(x => x.T).FirstOrDefault();
                    if (f.X.P is null) continue;
                    on.Add(f.X); ahead = f.T;
                }
                // edhe elementet anësore që e prekin mbështetjen; trau ose muri në të njëjtin drejtim nuk është mbështetje anësore
                double Turn(IReadOnlyList<P2> p) => Math.Abs(Enumerable.Range(0, p.Count).Select(e => p[(e + 1) % p.Count] - p[e]).MaxBy(v => v.Len).Unit.Cross(dir)); bool Along(IReadOnlyList<P2> p) => Turn(p) < 0.25;
                var to = near.Where(x => on.Any(o => ReferenceEquals(o.P, x.P)) || !x.Col && !Along(x.P) && on.Any(o => Touch(o.P, x.P))).ToList();
                var past = new double[2];      // sa ka shkuar secili cep deri te faqja tjetër e kolonës a e murit
                foreach (int k in free)
                {
                    // cepi që e ka kaluar traun ose murin anësor (prerja pingul te trau i pjerrët): kthehet te faqja e jashtme e tij
                    // (vija që kalon fiks mbi cepin e mbështetjes: 10 mm më brenda)
                    var qi = poly[k] + (m - poly[k]).Unit * 10;
                    double Hit(P2 d, IReadOnlyList<P2> p) => Math.Min(Ray(poly[k], d, p, true), Ray(qi, d, p, true));
                    double over = to.Where(x => !x.Col).Select(x => Hit(dir * -1, x.P)).Append(double.MaxValue).Min();
                    if (ahead == 0 && over <= b.W) { poly[k] -= dir * (over + into); ch = true; continue; }
                    double t = to.Select(x => Hit(dir, x.P)).Append(double.MaxValue).Min();
                    if (t <= reach + ahead) t += into;
                    else
                    {
                        // te kolona dhe te cepi i murit tërthor; soleta e ndal te skaji i saj (ku trau del përtej saj, derdhet deri te faqja)
                        t = on.Where(x => x.Col || Turn(x.P) > 0.9).Select(x => Ray(m, dir, x.P, false)).Where(x => x < double.MaxValue).Append(ahead).Max();
                        if (fl.Slabs.Where(s => Geo.Inside(s.Outer, poly[k] + dir * 2)).Select(s => Ray(poly[k], dir, s.Outer, false)).DefaultIfEmpty(t).Max() is var lim && lim < t) t = lim > ahead ? lim : ahead;
                        if (ahead == 0) past[k == k0 ? 0 : 1] = t;
                    }
                    if (t < 1) continue;
                    poly[k] += dir * t; ch = true;
                }
                // vetëm një cep del deri te faqja tjetër (tjetrin e mban trau anësor): fundi me shkallë, jo i pjerrët; të dy: fund i drejtë
                if (past[0] >= 1 || past[1] >= 1) { if (Math.Abs(past[0] - past[1]) >= 1) { var (q0, q1) = (m + dir * past[0], m + dir * past[1]); mids[k0 == 0 ? 0 : 1].AddRange(k0 == 0 ? new[] { q1, q0 } : new[] { q0, q1 }); } continue; }
                // fundi i thyer: kur vija mes dy cepave del jashtë mbështetjes (p.sh. në dritën e kafazit), kalon nga aksi i traut
                if (Enumerable.Range(1, 19).Any(j => poly[k0] + (poly[k1] - poly[k0]) * (j / 20.0) is var q && !near.Any(x => Held(q, x.P)) && !Held(q, b.Poly))) mids[k0 == 0 ? 0 : 1].Add(m);
            }
            poly.InsertRange(2, mids[1]); poly.AddRange(mids[0]);
            // cepi i traut të pjerrët që del përtej murit ku trau mbaron (p.sh. brenda kafazit): deri te muri
            P2 ax0 = (b.Poly[0] + b.Poly[3]) / 2, ax1 = (b.Poly[1] + b.Poly[2]) / 2;
            foreach (var w in walls)
            {
                if (Math.Abs(w.D.Cross(u)) < 0.17 || !w.B.Overlaps(bb)) continue;
                foreach (int sg in new[] { 1, -1 })
                {
                    var n = w.D.Perp * sg; double Out(P2 q) => (q - w.C).Dot(n) - w.T / 2;
                    if (Out(ax0) > 5 || Out(ax1) > 5 || poly.Max(Out) < 20) continue;
                    var cut = HalfPlane(poly, q => -Out(q));
                    if (cut.Count < 3 || cut.Any(q => Math.Abs((q - w.C).Dot(w.D)) > w.L / 2 + 10)) continue;
                    poly = HalfPlane(poly, q => Out(q) + 5); ch = true;
                }
            }
            if (ch && poly.Count > 3) fl.Beams[i] = b with { Poly = poly };
        }
        // pjesa e poligonit ku f ≤ 0
        static List<P2> HalfPlane(List<P2> p, Func<P2, double> f)
        {
            var res = new List<P2>();
            for (int i = 0; i < p.Count; i++)
            {
                var a = p[i]; var c = p[(i + 1) % p.Count]; double fa = f(a), fc = f(c);
                if (fa <= 0) res.Add(a);
                if (fa <= 0 != fc <= 0) res.Add(a + (c - a) * (fa / (fa - fc)));
            }
            return res;
        }
    }

    /// <summary>Element në kuotë tjetër që del mbi/nën soletat e katit pa i prekur në lartësi (maja top, fundi bot).</summary>
    static bool Loose(Floor fl, IReadOnlyList<P2> poly, double top, double bot, double dz)
    {
        if (Math.Abs(dz) <= ZTol) return false;
        var bb = Geo.BoundsOf(poly).Inflate(100); var c = Geo.Centroid(poly); bool any = false;
        foreach (var s in fl.Slabs)
        {
            if (!bb.Overlaps(Geo.BoundsOf(s.Outer))) continue;
            if (!poly.Append(c).Any(q => Geo.Inside(s.Outer, q) || Geo.DistToPoly(s.Outer, q) < 100) && !s.Outer.Any(q => Geo.Inside(poly, q))) continue;
            if (Math.Min(s.Z, double.IsNaN(s.ZLow) ? s.Z : s.ZLow) - s.H <= top + 20 && s.Z >= bot - 20) return false;
            any = true;
        }
        return any;
    }

    /// <summary>Drejtimi i zbritjes së rampës (plani z = ax + by + c me katrorët më të vegjël).</summary>
    static P2 Slope(IReadOnlyList<P3> pts)
    {
        double mx = pts.Average(q => q.X), my = pts.Average(q => q.Y), mz = pts.Average(q => q.Z);
        double sxx = 0, sxy = 0, syy = 0, sxz = 0, syz = 0;
        foreach (var q in pts) { double x = q.X - mx, y = q.Y - my, zz = q.Z - mz; sxx += x * x; sxy += x * y; syy += y * y; sxz += x * zz; syz += y * zz; }
        double det = sxx * syy - sxy * sxy;
        if (Math.Abs(det) < 1e-9) return new P2(0, -1);
        double a = (sxz * syy - syz * sxy) / det, b = (syz * sxx - sxz * sxy) / det;
        var gr = new P2(a, b);
        return gr.Len < 1e-9 ? new P2(0, -1) : gr.Unit * -1;
    }

    /// <summary>
    /// Panelet pa soletë të mbyllura nga trarë ose mure, kudo që janë trarët (edhe jashtë akseve, trarë dytësorë, panele të pjerrëta):
    /// kati rasterizohet çdo 100 mm, hiqen trarët, muret, kolonat dhe soletat; zona që nuk del jashtë është panel bosh. Nuk mbushen:
    /// hapjet e soletave, vendi i shkallëve dhe pusi i ashensorit (rrethuar kryesisht nga mure).
    /// </summary>
    static List<List<P2>> EmptyPanels(VkProject p, Floor fl)
    {
        const double g = 100;
        var res = new List<List<P2>>();
        if (fl.Beams.Count < 2) return res;
        var bb = Geo.BoundsOf(fl.Beams.SelectMany(b => b.Poly).Concat(fl.Cuts.SelectMany(c => c.Poly)).Concat(fl.Slabs.SelectMany(s => s.Outer)).ToList()).Inflate(600);
        int nx = (int)Math.Ceiling(bb.W / g), ny = (int)Math.Ceiling(bb.H / g);
        if (nx < 3 || ny < 3 || (long)nx * ny > 4_000_000) return res;
        var c = new byte[nx, ny];                       // 0 bosh, 1 tra, 2 mur/kolonë, 3 soletë, 4 hapje e modeluar ose shkallë
        void Fill(IReadOnlyList<P2> poly, byte v, Func<byte, bool> over) => Geo.Raster(c, bb.Min, g, poly, was => over(was) ? v : was);
        foreach (var s in fl.Slabs) Fill(s.Outer, 3, _ => true);
        foreach (var s in fl.Slabs) foreach (var h in s.Holes) Fill(h, 4, _ => true);
        double z = fl.Z;
        foreach (var e in p.Elements.Where(e => e.Cat == Cat.Stair && e.Outline.Count >= 3 && Math.Min(e.P1.Z, e.P2.Z) <= z + 100 && Math.Max(e.P1.Z, e.P2.Z) >= z - 100))
            Fill(e.Outline.Select(q => q.XY).ToList(), 4, v => v == 0);
        foreach (var b in fl.Beams) Fill(b.Poly, 1, _ => true);
        foreach (var w in fl.Cuts) Fill(w.Poly, 2, _ => true);
        // çarjet e vogla te lidhja tra–kolonë (≤ 20 cm) mbyllen: trarët dhe muret zgjerohen me një qelizë
        var m = (byte[,])c.Clone();
        for (int i = 1; i < nx - 1; i++)
            for (int j = 1; j < ny - 1; j++)
                if (c[i, j] is 0 or 4)
                    for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                        if (c[i + a, j + b] is 1 or 2 && m[i, j] is not 1) m[i, j] = c[i + a, j + b];
        var seen = new bool[nx, ny];
        for (int i0 = 0; i0 < nx; i0++)
            for (int j0 = 0; j0 < ny; j0++)
            {
                if (m[i0, j0] is not (0 or 4) || seen[i0, j0]) continue;
                var comp = new List<(int I, int J)>(); int open = 0, beam = 0, wall = 0, slab = 0; bool outside = false;
                var st = new Stack<(int, int)>(); st.Push((i0, j0)); seen[i0, j0] = true;
                while (st.Count > 0)
                {
                    var (i, j) = st.Pop(); comp.Add((i, j));
                    if (m[i, j] == 4) open++;
                    foreach (var (a, b) in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) })
                    {
                        if (a < 0 || b < 0 || a >= nx || b >= ny) { outside = true; continue; }
                        byte v = m[a, b];
                        if (v == 1) beam++; else if (v == 2) wall++; else if (v == 3) slab++;
                        else if (!seen[a, b]) { seen[a, b] = true; st.Push((a, b)); }
                    }
                }
                int edge = beam + wall + slab;
                if (outside || edge == 0 || comp.Count * g * g < 1.5e6 || open > 0.2 * comp.Count) continue;
                if (slab > 0.05 * edge || beam < 0.35 * edge) continue;
                int ci0 = comp.Min(q => q.I), ci1 = comp.Max(q => q.I), cj0 = comp.Min(q => q.J), cj1 = comp.Max(q => q.J);
                if (ci1 - ci0 < 4 || cj1 - cj0 < 4) continue;
                if (comp.Count >= 0.95 * (ci1 - ci0 + 1) * (cj1 - cj0 + 1))
                {
                    // drejtkëndësh: faqet e sakta të trarëve, skaji i soletës 10 cm brenda tyre
                    var obs = fl.Supports;
                    var mid = new P2(bb.MinX + ((ci0 + ci1) / 2.0 + 0.5) * g, bb.MinY + ((cj0 + cj1) / 2.0 + 0.5) * g);
                    if (ClearBox(mid, fl, obs) is { } cb && Math.Abs(cb.W - (ci1 - ci0 + 1) * g) < 450 && Math.Abs(cb.H - (cj1 - cj0 + 1) * g) < 450)
                    {
                        var o = cb.Inflate(100);
                        res.Add(new() { new(o.MinX, o.MinY), new(o.MaxX, o.MinY), new(o.MaxX, o.MaxY), new(o.MinX, o.MaxY) });
                        continue;
                    }
                }
                if (Contour(comp, 1) is { Count: >= 3 } ct) res.Add(ToFaces(ct.Select(q => new P2(bb.MinX + q.X * g, bb.MinY + q.Y * g)).ToList(), fl));
            }
        return res;
    }

    /// <summary>
    /// Betoni monolit i katit: skaji i soletës që bie brenda traut (ose brenda soletës tjetër në të njëjtën kuotë) nuk vizatohet, sepse aty nuk ka
    /// ndarje; faqja e traut që nuk ka soletë ngjitur shihet nga lart dhe del me vijë të plotë.
    /// </summary>
    internal sealed class Mono
    {
        const double Eps = 30;
        List<(Box B, IReadOnlyList<P2> P, List<List<P2>>? Holes, SlabEl? S)> _c = new();
        /// <summary>Elementet dhe soletat në kuotë tjetër, me kuotën e tyre të sipërme.</summary>
        List<(Box B, IReadOnlyList<P2> P, List<List<P2>>? Holes, SlabEl? S, double Top)> _off = new();
        readonly double _z;
        readonly bool _slabs;
        public bool Slabs => _slabs || _off.Any(x => x.S is not null);

        /// <summary>Soletë në kuotën e katit (jo rampë, pishinë, gropë, soletë në kuotë tjetër).</summary>
        static bool Flush(SlabEl s) => !s.Off && s.Kind is not (SlabKind.Ramp or SlabKind.Pool or SlabKind.Pit or SlabKind.Cap or SlabKind.Footing);

        public Mono(Floor fl)
        {
            _z = fl.Z;
            foreach (var b in fl.Beams)
                if (Math.Abs(b.Dz) <= ZTol) _c.Add((Geo.BoundsOf(b.Poly), b.Poly, null, null)); else _off.Add((Geo.BoundsOf(b.Poly), b.Poly, null, null, _z + b.Dz));
            foreach (var c in fl.Cuts.Where(c => !c.OnSlab))
                if (!c.Below || Math.Abs(c.Dz) <= ZTol) _c.Add((Geo.BoundsOf(c.Poly), c.Poly, null, null)); else _off.Add((Geo.BoundsOf(c.Poly), c.Poly, null, null, _z + c.Dz));
            foreach (var s in fl.Slabs)
                if (Flush(s)) _c.Add((Geo.BoundsOf(s.Outer), s.Outer, s.Holes, s)); else if (s.Off) _off.Add((Geo.BoundsOf(s.Outer), s.Outer, s.Holes, s, s.Z));
            _slabs = fl.Slabs.Any(Flush);
        }

        /// <summary>Beton në kuotë tjetër që arrin të paktën kuotën z.</summary>
        bool Off(P2 q, double z, bool slabs) => _off.Any(x => (slabs || x.S is null) && x.Top >= z - 50 && x.B.Contains(q) && Geo.Inside(x.P, q) && (x.Holes is null || !x.Holes.Any(h => Geo.Inside(h, q))));

        bool In(P2 q, SlabEl? not = null, double z = double.NaN)
        {
            foreach (var (b, p, holes, s) in _c)
                if (b.Contains(q) && (s is null || s != not && (double.IsNaN(z) || Math.Abs(s.Z - z) < 5)) && Geo.Inside(p, q) && (holes is null || !holes.Any(h => Geo.Inside(h, q)))) return true;
            return false;
        }

        bool Member(P2 q) => _c.Any(x => x.S is null && x.B.Contains(q) && Geo.Inside(x.P, q));

        /// <summary>Si <see cref="Split"/>, por kushti sheh vetëm elementet pranë segmentit (kushtet pyesin deri <see cref="Eps"/> anash tij).</summary>
        List<(P2 A, P2 B, bool V)> SplitNear(P2 a, P2 b, Func<P2, P2, bool> f)
        {
            var (c, off) = (_c, _off); var w = Geo.BoundsOf(new[] { a, b }).Inflate(Eps + 5);
            _c = c.FindAll(x => x.B.Overlaps(w)); _off = off.FindAll(x => x.B.Overlaps(w)); try { return Split(a, b, f); } finally { (_c, _off) = (c, off); }
        }

        /// <summary>Copat e segmentit ku kushti është i njëjtë (kufiri me përgjysmim, saktësi 1 mm).</summary>
        static List<(P2 A, P2 B, bool V)> Split(P2 a, P2 b, Func<P2, P2, bool> f)
        {
            var res = new List<(P2, P2, bool)>(); double L = (b - a).Len; if (L < 0.5) return res;
            var u = (b - a) * (1 / L); int n = Math.Max(1, (int)Math.Ceiling(L / 60)); double from = 0, x0 = Math.Min(1, L / 4); bool v = f(a + u * x0, u);
            for (int i = 1; i <= n; i++)
            {
                double x1 = i == n ? L - Math.Min(1, L / 4) : L * i / n; bool w = f(a + u * x1, u);
                if (w != v)
                {
                    double lo = x0, hi = x1; while (hi - lo > 1) { double m = (lo + hi) / 2; if (f(a + u * m, u) == v) lo = m; else hi = m; }
                    if (hi - from > 1) res.Add((a + u * from, a + u * hi, v));
                    from = hi; v = w;
                }
                x0 = x1;
            }
            res.Add((a + u * from, b, v));
            return res;
        }

        /// <summary>Pjesët e konturit që duken: i gjithë konturi i mbyllur ose vijat e hapura mes pjesëve monolite.</summary>
        public List<(List<P2> P, bool Closed)> Edge(SlabEl s, IReadOnlyList<P2> poly)
        {
            if (!Flush(s) && !s.Off || poly.Count < 3) return new() { (poly.ToList(), true) };
            bool other = !Flush(s);
            // të dyja anët në beton: ana e vetë soletës është beton gjithmonë, prandaj duhet të jetë brenda traut a soletës tjetër
            // (soleta në kuotë tjetër: vetëm brenda traut ose kolonës – shkallën e tregon faqja e traut)
            bool On(P2 q) => (other ? Member(q) : In(q, s, s.Z)) || Off(q, s.Z, false);
            // soleta që mbaron te faqja e traut, murit ose kolonës në të njëjtën kuotë: beton i vazhduar, faqen e tregon vija e tyre
            bool Own(P2 q) => Geo.Inside(s.Outer, q) && !s.Holes.Any(h => Geo.Inside(h, q));
            bool Meets(P2 q) => Math.Abs(s.Z - _z) <= 50 && Member(q) || _off.Any(x => x.S is null && Math.Abs(x.Top - s.Z) <= 50 && x.B.Contains(q) && Geo.Inside(x.P, q));
            bool Hid(P2 q, P2 u)
            {
                var a = q + u.Perp * Eps; var b = q - u.Perp * Eps;
                return On(a) && On(b) || Own(a) && Meets(b) || Own(b) && Meets(a);
            }
            bool Joined(P2 q, P2 u) => Hid(q, u) || NextTo(q, u, s);
            var segs = Enumerable.Range(0, poly.Count).SelectMany(i => SplitNear(poly[i], poly[(i + 1) % poly.Count], Joined)).ToList();
            if (segs.All(x => !x.V)) return new() { (poly.ToList(), true) };
            var res = new List<(List<P2>, bool)>();
            int st = segs.FindIndex(x => x.V); List<P2>? cur = null;
            for (int k = 1; k <= segs.Count; k++)
            {
                var (a, b, v) = segs[(st + k) % segs.Count];
                if (v) { if (cur is not null) res.Add((cur, false)); cur = null; continue; }
                cur ??= new() { a }; cur.Add(b);
            }
            if (cur is not null) res.Add((cur, false));
            return res;
        }

        /// <summary>Skaj i përbashkët i dy soletave me të njëjtën trashësi dhe kuotë: beton i vazhduar, pa vijë.</summary>
        bool NextTo(P2 q, P2 u, SlabEl s)
        {
            foreach (var x in _c) if (x.S is not null && Same(x.B, x.P, x.Holes, x.S)) return true;
            foreach (var x in _off) if (x.S is not null && Same(x.B, x.P, x.Holes, x.S)) return true;
            return false;
            bool Same(Box b, IReadOnlyList<P2> p, List<List<P2>>? holes, SlabEl o)
            {
                if (o == s || Math.Abs(o.Z - s.Z) >= 5 || Math.Abs(o.H - s.H) >= 5 || o.Kind != s.Kind) return false;
                return At(q + u.Perp * Eps) || At(q - u.Perp * Eps); bool At(P2 t) => b.Contains(t) && Geo.Inside(p, t) && !holes!.Any(h => Geo.Inside(h, t));
            }
        }

        /// <summary>Copat e faqes së traut, murit ose kolonës që mbaron në kuotën fl.Z + dz: true = pa beton ngjitur (shihet nga lart).</summary>
        public IEnumerable<(P2 A, P2 B, bool Open)> Face(IReadOnlyList<P2> poly, double dz, P2 u, P2 v)
        {
            bool off = Math.Abs(dz) > ZTol; double zb = _z + dz;
            if (!_slabs && !(off && _off.Any(x => x.S is not null))) return new[] { (u, v, false) };
            double sg = Geo.Area(poly) > 0 ? -1 : 1;                          // Perp·sg = jashtë konturit (edhe te muri me hark)
            // trau në kuotë tjetër: e fshehur ku e mbulon ose i ngjitet beton në kuotën e tij ose më lart
            bool Over(P2 q) => Off(q, zb, true) || _z >= zb - 50 && In(q);
            return off ? SplitNear(u, v, (q, w) => !Over(q + w.Perp * (sg * Eps))) : SplitNear(u, v, (q, w) => !In(q + w.Perp * (sg * Eps)));
        }
    }

    /// <summary>
    /// Brinjët e konturit të rasterizuar kalojnë te faqet e sakta të trarëve/mureve, 10 cm brenda tyre (gjysma e gjerësisë te trarët e ngushtë);
    /// kulmet = prerjet e brinjëve fqinje. Brinja pa faqe pranë mbetet aty ku është.
    /// </summary>
    static List<P2> ToFaces(List<P2> poly, Floor fl)
    {
        poly = Geo.Clean(poly); int n = poly.Count; if (n < 3) return poly;
        double sg = Geo.Area(poly) > 0 ? -1 : 1;                              // Perp·sg = jashtë
        var faces = new List<(P2 A, P2 B, P2 In, double D)>();
        foreach (var q in fl.Beams.Select(b => b.Poly).Concat(fl.Cuts.Where(c => !c.OnSlab && !c.Column).Select(c => c.Poly)))
        {
            var c = Geo.Centroid(q);
            for (int i = 0; i < q.Count; i++)
            {
                var a = q[i]; var b = q[(i + 1) % q.Count]; if ((b - a).Len < 300) continue;
                var m = (b - a).Unit.Perp; double w = (c - a).Dot(m); if (w < 0) { m = m * -1; w = -w; }
                faces.Add((a, b, m, Math.Min(100, w)));
            }
        }
        var ls = new List<(P2 P, P2 U, P2 A, P2 B)>();
        for (int i = 0; i < n; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % n]; if ((b - a).Len < 1) continue;
            var u = (b - a).Unit; var o = u.Perp * sg; var mid = (a + b) / 2;
            (P2 P, P2 U, double D)? best = null;
            foreach (var f in faces)
            {
                var fu = (f.B - f.A).Unit;
                if (Math.Abs(fu.Dot(u)) < 0.985 || f.In.Dot(o) < 0.9) continue;     // faqja shikon nga zona
                double off = (f.A - mid).Dot(f.In), t = (mid - f.A).Dot(fu), L = (f.B - f.A).Len;
                if (Math.Abs(off) > 260 || t < -200 || t > L + 200) continue;
                if (best is null || Math.Abs(off) < best.Value.D) best = (f.A + f.In * f.D, fu, Math.Abs(off));
            }
            // kolona që del nga trarët në qoshe, ose hapi i rasterit: brinjë e shkurtër pa faqe trau – qoshja del nga dy faqet fqinje
            if (best is null && (b - a).Len < 700) continue;
            var ln = best is { } z ? (z.P, z.U, a, b) : (a, u, a, b);
            // copat e së njëjtës faqe bashkohen
            if (ls.Count > 0 && Same(ls[^1], ln)) ls[^1] = (ls[^1].P, ls[^1].U, ls[^1].A, b); else ls.Add(ln);
        }
        if (ls.Count > 1 && Same(ls[^1], ls[0])) { ls[0] = (ls[0].P, ls[0].U, ls[^1].A, ls[0].B); ls.RemoveAt(ls.Count - 1); }
        if (ls.Count < 3) return poly;
        var res = new List<P2>();
        for (int i = 0; i < ls.Count; i++)
        {
            var a = ls[(i + ls.Count - 1) % ls.Count]; var b = ls[i]; double cr = a.U.Cross(b.U);
            if (Math.Abs(cr) > 0.02 && a.P + a.U * ((b.P - a.P).Cross(b.U) / cr) is var x && (x - b.A).Len < 900) { res.Add(x); continue; }
            // faqe pothuaj paralele (kërcim): të dyja këmbët
            res.Add(a.P + a.U * (a.B - a.P).Dot(a.U)); res.Add(b.P + b.U * (b.A - b.P).Dot(b.U));
        }
        return Geo.Clean(res);

        static bool Same((P2 P, P2 U, P2 A, P2 B) a, (P2 P, P2 U, P2 A, P2 B) b) => Math.Abs(a.U.Cross(b.U)) < 1e-3 && Math.Abs((b.P - a.P).Cross(a.U)) < 1;
    }

    /// <summary>Konturi i jashtëm i qelizave, i zgjeruar me <paramref name="grow"/> qeliza (futet nën trarët), i thjeshtuar me një qelizë.</summary>
    static List<P2> Contour(List<(int I, int J)> comp, int grow)
    {
        var on = new HashSet<(int, int)>();
        foreach (var (i, j) in comp) for (int a = -grow; a <= grow; a++) for (int b = -grow; b <= grow; b++) on.Add((i + a, j + b));
        // brinjët e skajit, me zonën majtas; nyja me dy dalje (qeliza në diagonale) merr kthesën majtas
        var next = new Dictionary<(int, int), List<(int, int)>>();
        void E(int x0, int y0, int x1, int y1) { if (!next.TryGetValue((x0, y0), out var l)) next[(x0, y0)] = l = new(); l.Add((x1, y1)); }
        foreach (var (i, j) in on)
        {
            if (!on.Contains((i, j - 1))) E(i, j, i + 1, j);
            if (!on.Contains((i + 1, j))) E(i + 1, j, i + 1, j + 1);
            if (!on.Contains((i, j + 1))) E(i + 1, j + 1, i, j + 1);
            if (!on.Contains((i - 1, j))) E(i, j + 1, i, j);
        }
        var best = new List<P2>(); double area = 0;
        while (next.Count > 0)
        {
            var s0 = next.Keys.First(); var at = s0; var prev = (0, 0); var loop = new List<P2>();
            while (next.TryGetValue(at, out var l))
            {
                var pick = l.Count == 1 ? l[0] : l.OrderByDescending(q => prev.Item1 * (q.Item2 - at.Item2) - prev.Item2 * (q.Item1 - at.Item1)).First();
                l.Remove(pick); if (l.Count == 0) next.Remove(at);
                loop.Add(new P2(at.Item1, at.Item2)); prev = (pick.Item1 - at.Item1, pick.Item2 - at.Item2); at = pick;
                if (at == s0) break;
            }
            double ar = loop.Count > 2 ? Math.Abs(Geo.Area(loop)) : 0;
            if (ar > area) { area = ar; best = loop; }
        }
        return Simplify(best, 1.15);
    }

    /// <summary>Douglas–Peucker për një poligon të mbyllur.</summary>
    static List<P2> Simplify(List<P2> poly, double tol)
    {
        if (poly.Count < 4) return poly;
        int far = Enumerable.Range(0, poly.Count).MaxBy(i => (poly[i] - poly[0]).Len);
        List<P2> Dp(List<P2> q)
        {
            if (q.Count < 3) return q;
            int at = -1; double dm = tol;
            for (int i = 1; i < q.Count - 1; i++) { double dd = Columns.DistToSeg(q[i], q[0], q[^1]); if (dd > dm) { dm = dd; at = i; } }
            if (at < 0) return new() { q[0], q[^1] };
            var a = Dp(q.GetRange(0, at + 1)); a.RemoveAt(a.Count - 1); a.AddRange(Dp(q.GetRange(at, q.Count - at)));
            return a;
        }
        var p0 = Dp(poly.GetRange(0, far + 1)); var p1 = Dp(poly.Skip(far).Append(poly[0]).ToList());
        p0.RemoveAt(p0.Count - 1); p1.RemoveAt(p1.Count - 1);
        return Geo.Clean(p0.Concat(p1).ToList());
    }

    /// <summary>Akset vertikale (X) dhe horizontale (Y), të renditura; të pjerrëtat lihen jashtë.</summary>
    internal static (List<(string N, double X)> X, List<(string N, double Y)> Y) OrthoGrids(VkProject p)
    {
        var xs = p.Grids.Where(g => g.C is null && Math.Abs(g.B.X - g.A.X) < 1 && Math.Abs(g.B.Y - g.A.Y) > 1).Select(g => (g.Name, X: g.A.X)).OrderBy(g => g.X).ToList();
        var ys = p.Grids.Where(g => g.C is null && Math.Abs(g.B.Y - g.A.Y) < 1 && Math.Abs(g.B.X - g.A.X) > 1).Select(g => (g.Name, Y: g.A.Y)).OrderBy(g => g.Y).ToList();
        return (xs, ys);
    }

    /// <summary>Firma e planit: tipat dhe pozicionet e kolonave, mureve, trarëve dhe soletave (jo markat).</summary>
    /// <summary>Prerja e poligonit <paramref name="subject"/> me poligonin konveks <paramref name="clip"/> (Sutherland–Hodgman).</summary>
    internal static List<P2> ClipConvex(IReadOnlyList<P2> subject, IReadOnlyList<P2> clip)
    {
        var outp = subject.ToList();
        double sg = Geo.Area(clip) >= 0 ? 1 : -1;
        for (int i = 0; i < clip.Count && outp.Count > 0; i++)
        {
            var a = clip[i]; var b = clip[(i + 1) % clip.Count];
            bool In(P2 q) => sg * (b - a).Cross(q - a) >= -1e-9;
            var inp = outp; outp = new List<P2>();
            for (int j = 0; j < inp.Count; j++)
            {
                var p0 = inp[(j + inp.Count - 1) % inp.Count]; var p1 = inp[j];
                bool i0 = In(p0), i1 = In(p1);
                if (i1 && !i0 || !i1 && i0)
                {
                    double d0 = (b - a).Cross(p0 - a), d1 = (b - a).Cross(p1 - a);
                    outp.Add(p0 + (p1 - p0) * (d0 / (d0 - d1)));
                }
                if (i1) outp.Add(p1);
            }
        }
        return Geo.Clean(outp);
    }

    /// <summary>
    /// Vija e elementit më pak të rëndësishëm pa pjesët që bien brenda ose mbi faqen (≤ 20 mm) e elementeve <paramref name="over"/>:
    /// i njëjti kontur kur nuk pritet askund, përndryshe copat e hapura.
    /// </summary>
    internal static List<(List<P2> P, bool Closed)> CutLine(List<P2> q, bool closed, IReadOnlyList<IReadOnlyList<P2>> over, double tol = 20)
    {
        var res = new List<(List<P2>, bool)>(); int n = q.Count, m = closed ? n : n - 1;
        if (n < 2) return res;
        var bb = Geo.BoundsOf(q).Inflate(tol);
        var cand = over.Select(p => (P: p, B: Geo.BoundsOf(p).Inflate(tol))).Where(x => x.B.Overlaps(bb)).ToList();
        if (cand.Count == 0) { res.Add((q, closed)); return res; }
        bool Under(P2 v) => cand.Any(x => x.B.Contains(v) && (Geo.Inside(x.P, v) || Geo.DistToPoly(x.P, v) <= tol));
        var segs = new List<(P2 A, P2 B, bool V)>();
        for (int i = 0; i < m; i++)
        {
            var a = q[i]; var b = q[(i + 1) % n]; double L = (b - a).Len; if (L < 0.5) continue;
            var u = (b - a) / L; var sb = Geo.BoundsOf(new[] { a, b }).Inflate(tol);
            // vendet ku mund të ndryshojë: prerjet me faqet dhe kulmet pranë vijës
            var ts = new List<double> { 0, L };
            foreach (var x in cand.Where(x => x.B.Overlaps(sb)))
                for (int e = 0; e < x.P.Count; e++)
                {
                    var p0 = x.P[e]; var p1 = x.P[(e + 1) % x.P.Count];
                    if (Geo.Intersect(a, b, p0, p1, out var c)) ts.Add((c - a).Dot(u));
                    if (Math.Abs((p0 - a).Cross(u)) <= tol) ts.Add((p0 - a).Dot(u));
                }
            ts = ts.Where(t => t >= 0 && t <= L).OrderBy(t => t).ToList();
            for (int j = 1; j < ts.Count; j++)
            {
                if (ts[j] - ts[j - 1] < 0.5) continue;
                bool v = !Under(a + u * ((ts[j] + ts[j - 1]) / 2));
                segs.Add((a + u * ts[j - 1], a + u * ts[j], v));
            }
        }
        if (segs.All(x => x.V)) { res.Add((q, closed)); return res; }
        int st = closed ? segs.FindIndex(x => !x.V) : -1; List<P2>? cur = null;
        for (int k = 1; k <= segs.Count; k++)
        {
            var (a, b, v) = segs[(st + k) % segs.Count];
            if (!v) { if (cur is not null) res.Add((Straight(cur), false)); cur = null; continue; }
            cur ??= new() { a }; cur.Add(b);
        }
        if (cur is not null) res.Add((Straight(cur), false));
        return res;

        // kulmet që u shtuan në një vijë të drejtë hiqen
        static List<P2> Straight(List<P2> v) => v.Where((x, i) => i == 0 || i == v.Count - 1 || Math.Abs((x - v[i - 1]).Unit.Cross((v[i + 1] - x).Unit)) > 1e-6).ToList();
    }

    /// <summary>
    /// Muri që niset te kjo kuotë mbi një soletë: çdo ≈ 10 cm të aksit shihet nëse ka poshtë mur, tra ose kolonë. Mbetet mbështetje kur mbahet gjithandej, ose
    /// kur punon si tra i lartë mbi mbështetjet e veta (EC2 5.3.1(3): hapësira ≤ 3h, dalja ≤ h/2 dhe jo më e gjatë se pjesa e mbajtur). Përndryshe e mban soleta.
    /// </summary>
    static WallRest? Standing(Floor fl, CutEl c, List<P2> pts, WallStorey ws, List<(Element E, List<P2> P)> under)
    {
        double z = fl.Z + c.Dz, ds = (ws.U1 - ws.U0) / Math.Max(1, Math.Round((ws.U1 - ws.U0) / 100)), h = ws.Z1 - ws.Z0; if (pts.Count > 1) ds = (pts[1] - pts[0]).Len;
        static bool On(P2 q, IReadOnlyList<P2> p) => Geo.Inside(p, q) || Geo.DistToPoly(p, q) < 50;
        if (fl.Lowest || !fl.Slabs.Any(s => s.Kind is SlabKind.Solid or SlabKind.Other or SlabKind.JoistCross or SlabKind.JoistOne && pts.Count(q => Geo.Inside(s.Outer, q)) * 2 >= pts.Count)) return null;
        var walls = under.Where(w => Edit.PlanLevel.Top(w.E) is var t && t > z - 700 && Math.Min(w.E.P1.Z, w.E.P2.Z) < z - 500).Select(w => w.P).ToList();
        var other = fl.Beams.Where(b => !b.Free && b.Dz < c.Dz + 700).Select(b => (IReadOnlyList<P2>)b.Poly).Concat(fl.Cuts.Where(x => x.Column && x.Holds).Select(x => (IReadOnlyList<P2>)x.Poly)).Concat(fl.Supposed)
            .Concat(fl.Slabs.Where(s => s.Kind is SlabKind.Raft or SlabKind.Footing).Select(s => (IReadOnlyList<P2>)s.Outer)).ToList();
        var wall = pts.Select(q => walls.Any(w => On(q, w))).ToList(); var held = pts.Select((q, i) => wall[i] || other.Any(o => On(q, o))).ToList();
        var runs = new List<(int A, int B, bool Held)>();
        for (int i = 0; i < held.Count; i++) if (runs.Count > 0 && runs[^1].Held == held[i]) runs[^1] = (runs[^1].A, i, held[i]); else runs.Add((i, i, held[i]));
        double Len((int A, int B, bool) r) => (r.B - r.A + 1) * ds;
        if (runs.All(r => r.Held)) return null;
        double sum = runs.Where(r => r.Held).Sum(Len), tip = new[] { runs[0], runs[^1] }.Where(r => !r.Held).Select(Len).DefaultIfEmpty(0).Max();
        double gap = runs.Skip(1).Take(runs.Count - 2).Where(r => !r.Held).Select(Len).DefaultIfEmpty(0).Max();
        if (sum > 0 && gap <= 3 * h && (tip <= 300 || tip <= h / 2 && tip <= sum)) return null;
        List<P2> Strip(int a, int b)
        {
            P2 N(int i) => (pts[Math.Min(i + 1, pts.Count - 1)] - pts[Math.Max(i - 1, 0)]).Unit.Perp * (ws.T / 2); P2 End(int i, double d) => pts[i] + (pts[Math.Min(i + 1, pts.Count - 1)] - pts[Math.Max(i - 1, 0)]).Unit * d;
            var x = Enumerable.Range(a, b - a + 1).Select(i => (Q: i == a ? End(i, -ds / 2) : i == b ? End(i, ds / 2) : pts[i], N: N(i))).ToList();
            return Geo.Clean(x.Select(v => v.Q - v.N).Concat(x.AsEnumerable().Reverse().Select(v => v.Q + v.N)).ToList());
        }
        var strips = new List<List<P2>>();
        for (int i = 0; i < wall.Count; i++) { int k = i; while (k + 1 < wall.Count && wall[k + 1] == wall[i]) k++; if (wall[i] && (k - i + 1) * ds >= 250) strips.Add(Strip(i, k)); i = k; }
        return new WallRest(h, ws.T, pts.Count * ds, ws.Els.Select(e => e.Id).ToList(), runs.Where(r => !r.Held).Select(r => pts.GetRange(r.A, r.B - r.A + 1)).ToList(), strips);
    }

    static string Signature(Floor fl)
    {
        string R(double v) => Num.K(v, 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
        string Pl(IEnumerable<P2> q) => string.Join(";", q.Select(v => R(v.X) + "," + R(v.Y)));
        var parts = new List<string>();
        string Dz(double v) => Math.Abs(v) > ZTol ? "z" + R(v) : "";
        parts.AddRange(fl.Cuts.Select(c => "C" + c.Size + Dz(c.Dz) + ":" + Pl(c.Poly) + (c.Head is { } h ? "^" + h.Key : "") + (c.Rest is { } w ? $"mbi{w.On.Sum(x => x.Count)}" : "")));
        parts.AddRange(fl.Beams.Select(b => "B" + b.Size + Dz(b.Dz) + ":" + Pl(b.Poly)));
        parts.AddRange(fl.Slabs.Select(s => $"S{s.Kind}{s.Concrete}{R(s.H)}{R(s.Z - fl.Z)}{(double.IsNaN(s.ZLow) ? "" : R(s.ZLow - fl.Z))}{(s.Joist is { } j ? $"j{j.Rib}/{j.Block}/{j.Topping}/{j.Fill}/{j.Dir}/{j.Precast}{string.Concat((j.Turns ?? new()).Select(t => $"@{(t.At is { } q ? Pl(new[] { q }) : "")}:{t.Angle:0.##}:{(t.Start is { } w ? Pl(new[] { w }) : "")}"))}" : "")}:" + Pl(s.Outer) + "|" + string.Join("|", s.Holes.Select(Pl))));
        parts.AddRange(fl.Supposed.Select(q => "X:" + Pl(q)));
        parts.AddRange(fl.Piles.Select(q => $"P{R(q.D)}:" + Pl(new[] { q.C })));
        parts.AddRange(fl.Stairs.Select(t => $"H{t.Steps}{R(t.Z0 - fl.Z)}{R(t.Z1 - fl.Z)}:" + Pl(t.Poly) + ">" + Pl(t.Path ?? new List<P2> { t.From, t.To })));
        parts.Sort(StringComparer.Ordinal);
        return string.Join("\n", parts);
    }

    // ======================================================================================================
    // 2. Pamja e planit (mm letre)
    // ======================================================================================================

    public static string ViewTitle(Floor fl)
    {
        if (fl.Lowest && fl.Slabs.Any(s => s.Kind == SlabKind.Raft))
            return $"PLANI I THEMELEVE NË KUOTËN {Num.Level(fl.Z)} m ({fl.Label})";
        if (!fl.Typical) return $"PLANI I STRUKTURAVE NË KUOTËN {Num.Level(fl.Z)} m ({fl.Label})";
        return $"PLANI I STRUKTURAVE TIP NË KUOTAT {Num.Level(fl.Levels[0].Elev)} ÷ {Num.Level(fl.Levels[^1].Elev)} m " +
               $"({fl.Label})";
    }

    /// <summary>Pamja e plotë e një plani në shkallën 1:sc, me kuotat, akset dhe titullin; koordinatat në mm letre.</summary>
    /// <summary>
    /// Korniza e përbashkët e akseve: kutia e zinxhirëve (letër, mm) dhe sa del përmbajtja mbi rreshtin e kutive. Me të
    /// njëjtën kornizë, akset, kutitë dhe titulli bien në të njëjtin vend në çdo kat (planet bien saktë njëri mbi tjetrin).
    /// </summary>
    /// <param name="Compact">Fletët e armimit (K-S, K-TH): zinxhirët vetëm majtas dhe sipër; djathtas dhe poshtë vetëm kutitë e akseve, afër objektit.</param>
    /// <param name="Crop">Kat i vogël më vete: vetëm akset që kalojnë nëpër të.</param>
    public sealed record Frame(Box Cb, double Over, bool Compact = false, bool Crop = false)
    {
        /// <summary>Vendosja e akseve kur objekti ka edhe një rrjetë të pjerrët (e përbashkët për të gjitha katet); null = mënyra e zakonshme.</summary>
        public PlanAxes.Layout? Axes { get; init; }
    }

    public static Drawing View(VkProject p, Floor fl, int sc, Urim r) => View(p, fl, sc, r, null, out _);

    /// <summary>Shkrimi i etiketave dhe i kuotave në plan (mm letre). Urimi: "tekst min. 2.5 mm në letër".</summary>
    internal const double MinText = 2.5;
    /// <summary>Kur teksti nuk hyn në elementin e vet (tra a krah shkalle i shkurtër) zvogëlohet, por jo nën këtë.</summary>
    internal const double TightText = 1.8;
    /// <summary>Lartësia me të cilën teksti hyn në gjatësinë <paramref name="len"/>: e zakonshmja, ose më e vogla që lejohet.</summary>
    static double FitText(string s, double len, bool bold = false, double low = TightText) => Math.Clamp(Math.Floor(len / Math.Max(0.1, TextMetrics.Width(s, 1, bold)) * 10) / 10, low, MinText);

    /// <summary>
    /// Pamja e planit. Me <paramref name="bare"/> vizatohet vetëm baza (mbushjet, konturet, trarët e fshehur, shkallët, akset,
    /// kuotat e jashtme): pa rombet, dritat, travetat, kuotat aks–faqe dhe etiketat, që mbi të të vizatohet armimi (K-S).
    /// </summary>
    /// <param name="window">Vetëm pjesa e planit brenda kësaj kutie (mm reale), me akset dhe titullin rreth saj.</param>
    /// <param name="edge">Vija e hollë rreth pjesës së prerë.</param>
    public static Drawing View(VkProject p, Floor fl, int sc, Urim r, Frame? frame, out Frame own, bool bare = false, string? title = null, PlanNotes? notes = null,
                               bool compact = false, bool crop = false, Box? window = null, bool edge = true)
    {
        compact |= frame?.Compact == true; crop |= frame?.Crop == true;
        var d = new Drawing("plan");
        double k = 1.0 / sc;
        // shënimet me dorë: madhësia dhe fikja sipas llojit këtu (etiketat vendosen me madhësinë e re), zhvendosjet në fund
        notes = bare || notes is null ? PlanNotes.None : notes;
        string lev = fl.Levels.Count > 0 ? fl.Levels[0].Name : Num.Level(fl.Z);
        double Z(string cls) => notes.ScaleOf(cls);
        bool On(string cls) => !notes.Off.Contains(cls);
        NoteInfo Info(string key) => d.Notes.TryGetValue(key, out var x) ? x : d.Notes[key] = new NoteInfo();
        void Tag(int from, string cls, string id, P2? anchor = null, bool scale = false, P2? home = null, P2? dir = null, IEnumerable<List<P2>>? shape = null)
        {
            string key = cls + "|" + id; double f = Z(cls);
            for (int i = from; i < d.Items.Count; i++) if (d.Items[i].Note is null) d.Items[i] = d.Items[i] with { Note = key };
            if (scale && Math.Abs(f - 1) > 0.005) PlanNotes.ScaleAbout(d.Items, Enumerable.Range(from, d.Items.Count - from).ToList(), f);
            var info = Info(key);
            if (anchor is not null) info.Anchor = anchor;
            if ((home ?? anchor) is { } hm) info.Home = hm;
            if (dir is { } dr) info.Dir = dr;
            if (shape is not null) info.Shape = shape.ToList();
        }
        // rreshti i kuotave pranë elementit: lëviz përgjatë out-it nga lo te hi (mm letre), pra mbetet te elementi
        void Along(string key, P2 outward, double lo, double hi) => Info(key).Limit = w =>
        {
            double s = Info(key).N is { } n && n.Dot(outward) < 0 ? -1 : 1;
            return s * Math.Clamp(s * w, lo, hi);
        };
        P2 M(P2 q) => q * k;
        List<P2> Ms(IEnumerable<P2> q) => q.Select(M).ToList();
        var occupied = new List<Box>();
        Box BoxOf(IEnumerable<P2> pts) => Geo.BoundsOf(pts);
        // dy rrjeta (një krah i kthyer): secila me zinxhirët e vet; vendi i tyre zihet para etiketave
        var axAll = frame is null ? PlanAxes.Plan(p, new[] { fl }, sc, r, compact) : frame.Axes;
        var ax = axAll is null ? null : PlanAxes.For(axAll, fl, sc, r, compact);
        if (ax is not null) occupied.AddRange(AxisRoom(ax, fl, k, r));

        // ---- 1. mbushjet: soleta, soleta në kuotë tjetër, trarët, elementet e prera ----
        // (akset futen pas mbushjeve, që etiketat me sfond të bardhë t'i mbulojnë)
        foreach (var s in fl.Slabs.OrderBy(s => s.Off || s.Kind is SlabKind.Ramp or SlabKind.Pool or SlabKind.Pit ? 1 : 0))
            d.Add(new Hatch(Ms(s.Outer), s.Off ? Layers.PlanSlabOther : s.Kind switch { SlabKind.Ramp or SlabKind.Pit => Layers.PlanSlabOther, SlabKind.Pool => Layers.PlanPool, _ => Layers.PlanSlab })
                  { Holes = s.Holes.Select(h => (IReadOnlyList<P2>)Ms(h)).ToList(), Ref = NullIfEmpty(RefOf(s)) });
        foreach (var t in fl.Stairs) d.Add(new Hatch(Ms(t.Poly), Layers.PlanSlabOther) { Ref = t.Id.Length > 0 ? "shkallë:" + t.Id : null });
        foreach (var b in fl.Beams) d.Add(new Hatch(Ms(b.Poly), Layers.PlanBeam) { Ref = b.Id.Length > 0 ? "tra:" + b.Id : null });
        // elementet nën soletë (mbarojnë këtu) si trarët; ato pa soletë sipër shihen nga lart
        // (soleta e ulur e mbulon vetëm atë që mbaron në kuotën e saj ose më poshtë)
        bool Covered(CutEl c) => fl.Slabs.Any(x => (x.Off ? Math.Abs(c.Dz) > ZTol && x.Z >= fl.Z + c.Dz - ZTol : x.Kind is not (SlabKind.Pool or SlabKind.Ramp or SlabKind.Pit) && c.Dz <= ZTol)
                                                  && Within(c.Poly) is var q && Geo.Inside(x.Outer, q) && !x.Holes.Any(h => Geo.Inside(h, q)));
        bool Shown(CutEl c) => !c.Below || !Covered(c);
        // radha e pamjes: soleta, trau, muri, kolona (kolona del mbi të gjitha)
        var order = Enumerable.Range(0, fl.Cuts.Count).OrderBy(i => fl.Cuts[i].Below ? 0 : 1).ThenBy(i => fl.Cuts[i].Column ? 1 : 0).ToList();
        foreach (var c in order.Select(i => fl.Cuts[i])) d.Add(new Hatch(Ms(c.Poly), c.Below ? Layers.PlanBeam : Layers.PlanCut) { Ref = NullIfEmpty(c.Ref) });
        int gridAt = d.Items.Count;

        // ---- 2. vijat: konturi i soletave dhe hapjet, trarët me vijë të ndërprerë, konturi i bashkuar i elementeve të prera ----
        // përparësia: kolona, muri, trau, soleta – vija e elementit të parë mbetet e plotë, e tjetrit pritet te faqja e tij
        var solid = new Mono(fl);
        var above = fl.Cuts.Where(c => !c.Below).Select(c => (IReadOnlyList<P2>)c.Poly).ToList();
        var flush = above.Concat(fl.Cuts.Where(c => c.Below && Math.Abs(c.Dz) <= ZTol).Select(c => (IReadOnlyList<P2>)c.Poly))
                         .Concat(fl.Beams.Where(b => Math.Abs(b.Dz) <= ZTol).Select(b => (IReadOnlyList<P2>)b.Poly)).ToList();
        IEnumerable<(List<P2> P, bool Closed)> Edge(SlabEl s, IReadOnlyList<P2> q) =>
            solid.Edge(s, q).SelectMany(x => CutLine(x.P, x.Closed, s.Kind is SlabKind.Pit or SlabKind.Cap or SlabKind.Footing || !solid.Slabs ? above : flush));
        foreach (var s in fl.Slabs)
        {
            foreach (var (q, closed) in Edge(s, s.Outer)) d.Add(new PLine(Ms(q), closed, Layers.PlanEdge) { Ref = NullIfEmpty(RefOf(s)) });
            foreach (var h in s.Holes) foreach (var (q, closed) in Edge(s, h)) d.Add(new PLine(Ms(q), closed, Layers.PlanEdge));
            // gropa: blloku nën radier (muret e gropës) me vijë të ndërprerë
            if (s.Kind == SlabKind.Pit && s.Wall > 0)
            {
                double sg = Geo.Area(s.Outer) > 0 ? -1 : 1;
                d.Add(new PLine(Ms(Geo.Offset(s.Outer, sg * s.Wall)), true, Layers.PlanBeamEdge));
            }
        }
        foreach (var t in fl.Stairs)
        {
            int n0 = d.Items.Count;
            Stair(d, t, k, occupied, fl, bare);
            // shënimet e shkallës (marka, ngjitjet, kuota) veç; vijat e ngjitjeve mbeten
            int j = 0; d.Items.RemoveAll(x => j++ >= n0 && x is Text && !On(PlanNotes.Stair));
            // konturi i shkallës pritet te faqja e kolonës dhe e murit
            if (d.Items[n0] is PLine { Closed: true } so)
            {
                var part = CutLine(so.Pts.Select(q => q / k).ToList(), true, above);
                d.Items.RemoveAt(n0); d.Items.InsertRange(n0, part.Select(x => so with { Pts = Ms(x.P), Closed = x.Closed }));
            }
            for (int i = n0; i < d.Items.Count; i++) if (d.Items[i] is Text st) d.Items[i] = st with { H = st.H * Z(PlanNotes.Stair), Note = $"{PlanNotes.Stair}|{t.Id}|{i - n0}" };
        }
        // trau i pushimit që nuk është në model: kontur i ndërprerë me shënimin brenda, kur e nxë
        foreach (var q in fl.Supposed)
        {
            var o = Ms(q); var land = fl.Stairs.FirstOrDefault(s => s.Steps <= 1 && Geo.Inside(s.Poly, (q[0] + q[2]) / 2));
            // te sheshpushimi me hark ose i thyer brezi mbaron te kontura
            if (land is not null && q.Any(x => !Geo.Inside(land.Poly, x) && Geo.DistToPoly(land.Poly, x) > 5)) { var cut = Geo.Clean(ClipConvex(Ms(land.Poly), Geo.Area(o) < 0 ? o.AsEnumerable().Reverse().ToList() : o), 0.01); if (cut.Count > 2) o = cut; }
            d.Add(new PLine(o, true, bare ? Layers.PlanBeamEdge : Layers.PlanAssumed));
        }
        // pilotat (nën themel, të fshehura): rrethi me vijë të ndërprerë dhe kryqi në qendër
        foreach (var pl in fl.Piles)
        {
            var c = M(pl.C); double rr = pl.D / 2 * k;
            d.Add(new Circle(c, rr, Layers.PlanBeamEdge));
            d.L(c - new P2(rr * 0.6, 0), c + new P2(rr * 0.6, 0), Layers.Thin);
            d.L(c - new P2(0, rr * 0.6), c + new P2(0, rr * 0.6), Layers.Thin);
        }
        var cutPolys = fl.Cuts.Select(c => (IReadOnlyList<P2>)c.Poly).ToList();
        // vijat e soletave që u vizatuan me të vërtetë
        var edges = fl.Slabs.SelectMany(s => s.Holes.Prepend(s.Outer).SelectMany(q => Edge(s, q))).Select(q => (P: q.Closed ? q.P.Append(q.P[0]).ToList() : q.P, B: Geo.BoundsOf(q.P).Inflate(25))).ToList();
        bool Drawn(P2 u, P2 v)
        {
            var m = (u + v) / 2;
            return edges.Any(o => o.B.Contains(m) && new[] { m, u, v }.All(q => Enumerable.Range(0, o.P.Count - 1).Any(i => Geo.DistToSeg(q, o.P[i], o.P[i + 1]) < 20)));
        }
        for (int i = 0; i < fl.Beams.Count; i++)
        {
            var b = fl.Beams[i];
            // trau në kuotë më të ulët nuk e ndërpret faqen e atij më të lartë: shkalla mes tyre shihet nga lart
            var others = cutPolys.Concat(fl.Beams.Where((x, j) => j != i && x.Dz >= b.Dz - ZTol).Select(x => (IReadOnlyList<P2>)x.Poly)).ToList();
            for (int e = 0; e < b.Poly.Count; e++)
                foreach (var (u, v) in ClipOutside(b.Poly[e], b.Poly[(e + 1) % b.Poly.Count], others))
                {
                    // hapësirat e të njëjtit tra njëra pas tjetrës: betoni vazhdon, pa vijë ndarëse
                    var so = (v - u).Unit.Perp * (Geo.Area(b.Poly) > 0 ? -20 : 20);
                    if (others.Any(x => new[] { 0.1, 0.5, 0.9 }.All(t => Geo.Inside(x, u + (v - u) * t + so)))) continue;
                    // faqja e trarit mbi skajin e soletës: e mbulon konturi i soletës (vijë e plotë)
                    if (Drawn(u, v)) continue;
                    // faqja pa soletë ngjitur shihet nga lart: vijë e plotë
                    foreach (var (a, b1, open) in solid.Face(b.Poly, b.Dz, u, v))
                        d.Add(new PLine(new List<P2> { M(a), M(b1) }, false, open ? Layers.PlanEdge : Layers.PlanBeamEdge) { Ref = open && b.Id.Length > 0 ? "tra:" + b.Id : null });
                }
        }
        foreach (int i in order)
        {
            var c = fl.Cuts[i];
            // kolona pritet vetëm nga kolona, muri nga kolona dhe muri tjetër (konturi i bashkuar); të prerat priten vetëm nga të prerat, ato poshtë nga të gjitha
            var others = fl.Cuts.Where((x, j) => j != i && (c.Below && !x.Below || c.Below == x.Below && (x.Column || !c.Column))).Select(x => (IReadOnlyList<P2>)x.Poly).ToList();
            for (int e = 0; e < c.Poly.Count; e++)
                foreach (var (u, v) in ClipOutside(c.Poly[e], c.Poly[(e + 1) % c.Poly.Count], others))
                {
                    // muret e lidhura njëri pas tjetrit: betoni vazhdon, pa vijë ndarëse
                    var o = (v - u).Unit.Perp * (Geo.Area(c.Poly) > 0 ? -20 : 20);
                    if (others.Any(x => new[] { 0.1, 0.5, 0.9 }.All(t => Geo.Inside(x, u + (v - u) * t + o)))) continue;
                    // muri ose kolona që mbaron këtu: faqja ku i ngjitet soleta është e fshehur, tjetra (edhe te skaji i soletës) shihet nga lart
                    if (!c.Below) d.L(M(u), M(v), Layers.Concrete);
                    else foreach (var (a, b1, open) in solid.Face(c.Poly, c.Dz, u, v)) d.L(M(a), M(b1), open || !solid.Slabs && !Covered(c) ? Layers.PlanEdge : Layers.PlanBeamEdge);
                }
        }
        // kolona e transferuar (mbi soletë, pa kolonë poshtë): kryq në prerje
        foreach (var c in fl.Cuts.Where(c => c.OnSlab))
        {
            var bb = Geo.BoundsOf(c.Poly);
            d.L(M(bb.Min), M(bb.Max), Layers.Concrete);
            d.L(M(new P2(bb.MinX, bb.MaxY)), M(new P2(bb.MaxX, bb.MinY)), Layers.Concrete);
        }
        // kokat e kolonave nën soletë (të fshehura): pllaka e trashësimit, kapiteli dhe brinjët e piramidës te qoshet
        var slabEdges = fl.Slabs.Select(x => (IReadOnlyList<P2>)x.Outer).ToList();
        void Hidden(List<P2> q)
        {
            for (int e = 0; e < q.Count; e++)
            {
                P2 u = q[e], v = q[(e + 1) % q.Count];
                if (slabEdges.Any(o => Geo.DistToPoly(o, (u + v) / 2) < 20)) continue;
                foreach (var (a1, b1) in ClipOutside(u, v, cutPolys)) d.L(M(a1), M(b1), Layers.PlanBeamEdge);
            }
        }
        foreach (var c in fl.Cuts.Where(c => c.Head is not null))
        {
            var h = c.Head!;
            if (h.DropPoly is { } dp) Hidden(dp);
            if (h.CapPoly is not { } cp) continue;
            Hidden(cp);
            if (h.Cap.Round || cp.Count != 4) continue;
            foreach (var q in h.Col.Where(q => cp.All(x => (x - h.C).Len > (q - h.C).Len + 50)))
            {
                var far = cp.MinBy(x => ((x - h.C).Unit - (q - h.C).Unit).Len);
                if (((far - h.C).Unit.Dot((q - h.C).Unit)) < 0.9) continue;
                foreach (var (a1, b1) in ClipOutside(q, far, cutPolys)) d.L(M(a1), M(b1), Layers.PlanBeamEdge);
            }
        }
        var arcs = new HashSet<Box>(); foreach (var c in fl.Cuts) { var l = Ms(c.Poly); if (Strip(l) is { } band) { occupied.AddRange(band); arcs.UnionWith(band); } else occupied.AddRange(Boxes(l)); }
        var (gx, gy) = OrthoGrids(p);
        var grids = p.Grids.ToList();
        if (crop)
        {
            var fb = FloorBox(fl).Inflate(300);
            if (fl.Part)
            {
                double Off(double v, double lo, double hi) => Math.Max(0, Math.Max(lo - v, v - hi)); double nx = gx.Count > 0 ? gx.Min(g => Off(g.X, fb.MinX, fb.MaxX)) : 0, ny = gy.Count > 0 ? gy.Min(g => Off(g.Y, fb.MinY, fb.MaxY)) : 0;
                foreach (var g in gx) if (nx is > 0 and < 4000 && Off(g.X, fb.MinX, fb.MaxX) < nx + 1) { fb.Add(new P2(g.X, fb.MinY)); break; }
                foreach (var g in gy) if (ny is > 0 and < 4000 && Off(g.Y, fb.MinY, fb.MaxY) < ny + 1) { fb.Add(new P2(fb.MinX, g.Y)); break; }
            }
            gx = gx.Where(g => g.X >= fb.MinX && g.X <= fb.MaxX).ToList(); gy = gy.Where(g => g.Y >= fb.MinY && g.Y <= fb.MaxY).ToList();
            grids = grids.Where(g => g.C is null ? BoxHits(g.A, g.B, fb).Count == 2 : ArcPts(g, 32).Any(q => q.X >= fb.MinX && q.X <= fb.MaxX && q.Y >= fb.MinY && q.Y <= fb.MaxY)).ToList();
        }
        // akset pa asnjë element në këtë kat nuk vizatohen
        if (ax is not null) grids = grids.Where(g => !axAll!.Has(g) || ax.Of(g) is not null).ToList();
        var obstacles = fl.Obstacles;

        // gjurma e kullave mbi katin e përbashkët: nën etiketat, që kutitë e tyre ta mbulojnë; emrat vendosen në fund
        bool over1 = !bare && fl.Over.Count > 0 && On(PlanNotes.Tower);
        if (over1) foreach (var t in fl.Over) d.Add(new PLine(Ms(t.Zone), true, Layers.PlanTower));
        if (!bare)
        {
            // ---- 4. kuotat aks–faqe te çdo kolonë (si "45 | 45" te Union Bank), për çdo aks që kalon nga kolona:
            //         të drejtë, të pjerrët ose harkor; zinxhiri pingul me aksin, poshtë/djathtas kolonës ----
            foreach (var c in fl.Cuts.Where(c => c.Column && On(PlanNotes.AxisFace)))
            {
                var cen = Geo.Centroid(c.Poly);
                var chains = new List<(string Grid, P2 Qd, List<P2> Pts)>();
                foreach (var g in p.Grids)
                {
                    P2 o, n;
                    // me dy rrjeta: kolona matet vetëm nga akset e rrjetës së vet, aty ku vizatohet aksi
                    if (ax is not null && axAll!.Has(g) && (ax.Families.FirstOrDefault(f => f.Has(g)) is not { } gf || !gf.Fits(c.Poly) || ax.Of(g) is { } gl && Columns.DistToSeg(cen, gl.A, gl.B) > 150)) continue;
                    if (g.C is { } gc)
                    {
                        double R = (g.A - gc).Len, dc = (cen - gc).Len;
                        if (Math.Abs(dc - R) > 150 || dc < 1) continue;
                        n = (cen - gc).Unit; o = gc + n * R;
                    }
                    else
                    {
                        var t = (g.B - g.A).Unit;
                        if ((g.B - g.A).Len < 1) continue;
                        o = g.A + t * (cen - g.A).Dot(t);
                        if ((cen - o).Len > 150) continue;
                        n = t.Perp;
                    }
                    n = n.Canon;
                    var qd = n.Perp * -1;
                    var vs = c.Poly.Select(q => (q - o).Dot(n)).ToList();
                    double v0 = vs.Min(), v1 = vs.Max(), sMax = c.Poly.Max(q => (q - o).Dot(qd));
                    var vals = new List<double> { v0, v1 };
                    if (0 > v0 + 1 && 0 < v1 - 1) vals.Add(0);
                    vals = vals.OrderBy(v => v).ToList();
                    var pts = vals.Select(v => M(o + n * v + qd * sMax)).ToList();
                    chains.Add((g.Name, qd, pts));
                }
                // zinxhiri i poshtëm afër kolonës; ai anash aq larg sa të kalojë tekstin e tij që del jashtë këndit ("20 | 30")
                double tf = MinText * Z(PlanNotes.AxisFace), side = 5.5;
                foreach (var (i, ch) in chains.OrderByDescending(q => Math.Abs(q.Qd.Y)).Select((q, i) => (i, q)))
                {
                    bool below = i == 0 && Math.Abs(ch.Qd.Y) > 0.7;
                    double off = below ? 2.8 : side;
                    int n0 = d.Items.Count;
                    AxisFace(d, ch.Pts, -off, sc, tf);
                    if (below) side = Math.Max(side, d.Items.Skip(n0).OfType<Dim>().Where(m => m.Shift != 0).Select(m => 0.9 + TextMetrics.Width(m.Value, tf)).DefaultIfEmpty(0).Max() + 0.6 + tf * 1.35);
                    string ak = $"{c.Id}|{ch.Grid}"; Tag(n0, PlanNotes.AxisFace, ak);
                    double depth = c.Poly.Max(q => q.Dot(ch.Qd)) - c.Poly.Min(q => q.Dot(ch.Qd));
                    Along(PlanNotes.AxisFace + "|" + ak, ch.Qd, -(depth * k + 2 * off), 3);
                    // kuota e pjerrët: kuti të vogla përgjatë vijës, jo kutia e madhe që i merr vendin etiketave
                    if (Math.Min(Math.Abs(ch.Qd.X), Math.Abs(ch.Qd.Y)) > 0.02) occupied.AddRange(SegBoxes(ch.Pts[0] + ch.Qd * off, ch.Pts[^1] + ch.Qd * off, 0.8));
                    else occupied.Add(Geo.BoundsOf(ch.Pts.Concat(ch.Pts.Select(q => q + ch.Qd * (off + 2.2)))).Inflate(Math.Abs(ch.Qd.Y) > 0.7 ? 2.5 : 1));
                    occupied.AddRange(d.Items.Skip(n0).OfType<Dim>().Select(q => q.TextBox));
                }
            }

            // ---- 5. kuotat e kafazit dhe të mureve (faqet, hapjet, akset) ----
            if (On(PlanNotes.WallDim))
            foreach (var g in fl.Cuts.Where(c => !c.Column && (!c.Basement || c.Below && Shown(c)) && Shown(c)).GroupBy(c => CoreOf(c) ?? c.Mark))
            {
                bool core = CoreOf(g.First()) is not null;
                if (g.All(c => c.Arc is not null)) continue;   // muri me hark: rrezja te etiketa
                var pts = g.SelectMany(c => c.Poly).ToList();
                // akset e murit/kafazit: brinja më e gjatë (kafazi i rrotulluar matet sipas akseve të tij, jo X/Y)
                var lu = g.SelectMany(c => c.Poly.Select((q, i) => c.Poly[(i + 1) % c.Poly.Count] - q)).OrderByDescending(v => v.Len).First().Unit;
                if (Math.Abs(lu.X) < Math.Abs(lu.Y)) lu = lu.Perp;
                if (lu.X < 0) lu = lu * -1;
                if (Math.Abs(lu.Y) < 0.02) lu = new P2(1, 0);
                var lv = lu.Perp;
                var aa = pts.Select(q => q.Dot(lu)).ToList(); var bb2 = pts.Select(q => q.Dot(lv)).ToList();
                double a0 = aa.Min(), a1 = aa.Max(), b0 = bb2.Min(), b1 = bb2.Max();
                bool alongU = a1 - a0 >= b1 - b0;
                // nga çdo copë vetëm skajet (jo cepat e skajit të prerë me kënd); muri i vetëm: ana ku kuota nuk bie mbi një mur tjetër
                List<double> Ends(P2 w) => Merge(g.SelectMany(c => new[] { c.Poly.Min(q => q.Dot(w)), c.Poly.Max(q => q.Dot(w)) }), 5).ToList();
                bool Flip(P2 from, P2 to, P2 from2, P2 to2)
                {
                    if (core) return false;
                    int Hits(P2 x, P2 y) => Enumerable.Range(0, 21).Count(i => fl.Cuts.Any(c => !g.Contains(c) && Geo.Inside(c.Poly, x + (y - x) * (i / 20.0))));
                    return Hits(from2, to2) < Hits(from, to);
                }
                if (core || alongU)
                {
                    double o3 = 3 * sc; bool low = Flip(lu * a0 + lv * (b1 + o3), lu * a1 + lv * (b1 + o3), lu * a0 + lv * (b0 - o3), lu * a1 + lv * (b0 - o3)); var nv = low ? lv * -1 : lv;
                    var cp = Ends(lu).Select(a => M(lu * a + lv * (low ? b0 : b1))).ToList(); int n0 = d.Items.Count;
                    Chain(d, cp, low ? -3.0 : 3.0, sc, null, MinText * Z(PlanNotes.WallDim)); Tag(n0, PlanNotes.WallDim, $"{lev}|{g.Key}|u");
                    Along($"{PlanNotes.WallDim}|{lev}|{g.Key}|u", nv, -((b1 - b0) * k + 6), 3);
                    if (Math.Abs(lu.Y) > 0.02) occupied.AddRange(SegBoxes(cp[0] + nv * 3, cp[^1] + nv * 3, 0.8)); else occupied.Add(Geo.BoundsOf(cp.Concat(cp.Select(q => q + nv * 5))).Inflate(1));
                    occupied.AddRange(d.Items.Skip(n0).OfType<Dim>().Select(q => q.TextBox));
                }
                if (core || !alongU)
                {
                    double o3 = 3 * sc; bool right = Flip(lu * (a0 - o3) + lv * b0, lu * (a0 - o3) + lv * b1, lu * (a1 + o3) + lv * b0, lu * (a1 + o3) + lv * b1); var nu = right ? lu : lu * -1;
                    var cp = Ends(lv).Select(b => M(lu * (right ? a1 : a0) + lv * b)).ToList(); int n0 = d.Items.Count;
                    Chain(d, cp, right ? -3.0 : 3.0, sc, null, MinText * Z(PlanNotes.WallDim)); Tag(n0, PlanNotes.WallDim, $"{lev}|{g.Key}|v");
                    Along($"{PlanNotes.WallDim}|{lev}|{g.Key}|v", nu, -((a1 - a0) * k + 6), 3);
                    if (Math.Abs(lu.Y) > 0.02) occupied.AddRange(SegBoxes(cp[0] + nu * 3, cp[^1] + nu * 3, 0.8)); else occupied.Add(Geo.BoundsOf(cp.Concat(cp.Select(q => q + nu * 5))).Inflate(1));
                    occupied.AddRange(d.Items.Skip(n0).OfType<Dim>().Select(q => q.TextBox));
                }
            }

            // shënimi i traut të supozuar të pushimit: brenda brezit të tij, kur e nxë, larg kuotave
            foreach (var (o, io) in fl.Supposed.Where(_ => On(PlanNotes.Stair)).Select((q, i) => (Ms(q), i)))
            {
                int n0 = d.Items.Count;
                var u = (o[1] - o[0]).Unit; double rot = Math.Atan2(u.Y, u.X), bl = (o[1] - o[0]).Len, hz = Z(PlanNotes.Stair);
                if (rot > Math.PI / 2 + 1e-6 || rot <= -Math.PI / 2 + 1e-6) rot += Math.PI;
                string s = $"tra {Num.Cm(StairPlate.SupposedB)}x{Num.Cm(StairPlate.SupposedH)} (supozuar)"; if (FitText(s, bl / hz - 1, low: 1.5) < TightText) s = $"supozuar {Num.Cm(StairPlate.SupposedB)}x{Num.Cm(StairPlate.SupposedH)}"; double h = FitText(s, bl / hz - 1, low: 1.5) * hz, slack = (bl - TextMetrics.Width(s, h) - 1) / 2;
                if (slack < 0) continue;
                var c = (o[0] + o[2]) * 0.5;
                var spots = new[] { 0, 0.5, -0.5, 1.0, -1.0 }.Select(q => new Text(c + u * (q * slack), h, s, bare ? Layers.Text : Layers.PlanAssumed, HA.Center, VA.Middle, rot));
                var (t, tb) = spots.Select(q => { var b = Box.Empty; q.Extend(ref b); return (T: q, B: b); }).MinBy(q => occupied.Count(z => z.Overlaps(q.B, 0.1)));
                // te pushimi i vogël shënimi nuk bie mbi kuotën e tij: e thotë vija e kuqe me legjendën
                if (d.Items.Where(q => q is Text or Dim).Select(TextQuad).Any(q => q is not null && Geo.BoundsOf(q).Overlaps(tb, 0))) continue;
                d.Add(t); occupied.Add(tb); Tag(n0, PlanNotes.Stair, $"{lev}|supozuar|{io}", c, shape: new[] { o });
            }
            // hapjet: diagonalet dhe përmasa në mes, si në çdo plan strukturash
            if (On(PlanNotes.Opening))
                foreach (var (o, io) in OpeningsOf(fl).Select((q, i) => (q, i)))
                {
                    int n0 = d.Items.Count; var q = Ms(o.P); var c = M(o.C); double h = MinText * Z(PlanNotes.Opening), rot = Math.Atan2(o.U.Y, o.U.X), tw = TextMetrics.Width(o.Size, h) + 1.6;
                    double lu = (o.P[1] - o.P[0]).Len * k, lv = (o.P[2] - o.P[1]).Len * k; bool turn = tw > lu && lv > lu; if (turn) (lu, rot) = (lv, rot + Math.PI / 2);
                    bool text = tw <= lu && h + 1 <= Math.Min((o.P[1] - o.P[0]).Len, (o.P[2] - o.P[1]).Len) * k; var tu = new P2(Math.Cos(rot), Math.Sin(rot));
                    List<P2> BoxAt(P2 m) => new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.Select(x => m + tu * (x.Item1 * tw / 2) + tu.Perp * (x.Item2 * (h / 2 + 0.7))).ToList();
                    if (text)
                    {
                        // kuota e sheshpushimit ose një shkrim tjetër në mes: përmasa rri në vendin e lirë më të afërt brenda hapjes
                        var words = d.Items.Where(x => x is Text or Dim).Select(TextQuad).OfType<P2[]>().ToList(); double su = (lu - tw) / 2, sw = ((turn ? (o.P[1] - o.P[0]).Len * k : lv) - h - 1) / 2;
                        var at = Enumerable.Range(-16, 33).SelectMany(i => Enumerable.Range(-16, 33).Select(j => tu * (i * 0.5) + tu.Perp * (j * 0.5))).Where(x => Math.Abs(x.Dot(tu)) <= su + 1e-9 && Math.Abs(x.Dot(tu.Perp)) <= sw + 1e-9).OrderBy(x => x.Len)
                                           .Where(x => { var b = BoxAt(c + x).ToArray(); return !words.Any(w => QuadsMeet(w, b, 0)); }).Take(1).ToList();
                        if (at.Count > 0) c += at[0];
                    }
                    var tb = BoxAt(c);
                    foreach (var v in q)
                    {
                        // diagonalja ndalet te kutia e shkrimit
                        double t = 1; if (text) for (int i = 0; i < 4; i++) { var (a, b) = (tb[i], tb[(i + 1) % 4]); var r0 = c - v; var s0 = b - a; double det = r0.X * -s0.Y + s0.X * r0.Y; if (Math.Abs(det) < 1e-9) continue; var w0 = a - v; double x = (w0.X * -s0.Y + s0.X * w0.Y) / det, y = (r0.X * w0.Y - r0.Y * w0.X) / det; if (x is > 0 and < 1 && y is >= 0 and <= 1) t = Math.Min(t, x); }
                        d.L(v, v + (c - v) * t, Layers.Thin);
                    }
                    if (rot > Math.PI / 2 + 1e-6) rot -= Math.PI; else if (rot <= -Math.PI / 2 + 1e-6) rot += Math.PI;
                    if (text) { d.Add(new Text(c, h, o.Size, Layers.Text, HA.Center, VA.Middle, rot)); occupied.Add(Geo.BoundsOf(tb)); }
                    Tag(n0, PlanNotes.Opening, $"{lev}|{io}", c, shape: new[] { q });
                }
            // ---- 6. etiketat: kolonat (kuti stadium), muret, kafazi, trarët ----
            // vendet që etiketat e elementeve të pjerrëta i shmangin: betoni i prerë, shkallët (shumë) dhe trarët (më pak)
            var taken = cutPolys.Select(q => (Poly: Ms(q), W: 6.0)).Concat(fl.Stairs.Select(q => (Poly: Ms(q.Poly), W: 6.0))).Concat(fl.Beams.Select(b => (Poly: Ms(b.Poly), W: 1.0))).ToList();
            // paneli i vogël ka vetëm një vend për rombin e vet: etiketa e kolonës a e murit nuk ia zë
            var panels = PanelAreas(fl, obstacles, marks: true).Select(x => x.P).ToList();
            foreach (var pn in panels.Where(x => x.R * k is > 4 and < 17)) { var pc = M(pn.Pole); double px = Math.Min(8, pn.R * k), py = Math.Min(6, pn.R * k); taken.Add((new List<P2> { pc - new P2(px, 0), pc - new P2(0, py), pc + new P2(px, 0), pc + new P2(0, py) }, 3.0)); }
            var tight = panels.Where(x => x.R * k is >= 3.5 and < 8 && x.S.Kind is not (SlabKind.Raft or SlabKind.Cap or SlabKind.Footing)).Select(x => { var q = M(x.Pole); var (gx, gy) = MarkHalf(x.S.Mark, SlabH(x.S)); return new Box(q.X - gx * 0.7, q.Y - gy * 0.7, q.X + gx * 0.7, q.Y + gy * 0.7); }).ToList();
            foreach (var c in fl.Cuts.Where(c => c.Column && On(PlanNotes.Column)))
            {
                var pb = BoxOf(Ms(c.Poly));
                // dy kolona në të njëjtin vend (ajo sipër ndryshon nga ajo poshtë): thuhet cila është poshtë
                string t = $"{c.Mark} {c.Size}" + (c.Below && fl.Cuts.Any(x => x.Column && !x.Below && (Geo.Centroid(x.Poly) - Geo.Centroid(c.Poly)).Len < 1200) ? " poshtë" : "") + OtherLevel(fl, c.Dz);
                if (c.Poly.Count < 9 && Skew(c.Poly))
                {
                    int m0 = d.Items.Count;
                    LabelNear(d, Ms(c.Poly), t, MinText * Z(PlanNotes.Column), occupied, taken, 1);
                    Tag(m0, PlanNotes.Column, c.Id, M(Geo.Centroid(c.Poly)), dir: c.Poly.Select((q, i) => c.Poly[(i + 1) % c.Poly.Count] - q).MaxBy(v => v.Len).Unit.Canon, shape: new[] { Ms(c.Poly) }); continue;
                }
                double th = MinText * Z(PlanNotes.Column), w = Stadium.Width(t, th), h = Stadium.Height(th); int n0 = d.Items.Count;
                var cands = new[]
                {
                    new P2(pb.MaxX - w / 2, pb.MaxY + 1.2 + h / 2), new P2(pb.Center.X, pb.MaxY + 1.2 + h / 2), new P2(pb.MaxX + 1.0 + w / 2, pb.MaxY + 0.6 + h / 2),
                    new P2(pb.MinX - 1.0 - w / 2, pb.MaxY + 0.6 + h / 2), new P2(pb.MinX - 1.0 - w / 2, pb.Center.Y),
                    new P2(pb.MaxX + 6.5 + w / 2, pb.Center.Y + h), new P2(pb.Center.X, pb.MinY - 7.8 - h / 2),
                    new P2(pb.MinX - 1.0 - w / 2, pb.MinY - 0.6 - h / 2), new P2(pb.MaxX + 1.0 + w / 2, pb.MinY - 0.6 - h / 2),
                    // mbi kuotën aks–faqe të kolonës së ulët, kur ajo del më lart se vetë kolona
                    new P2(pb.MaxX - w / 2, pb.MaxY + 3.6 + h / 2), new P2(pb.Center.X, pb.MaxY + 3.6 + h / 2),
                };
                // mbi ngjitjet e shkallës etiketa fsheh numrin dhe shigjetën e saj: aty vetëm kur s'ka vend tjetër
                bool Steps(P2 q) => fl.Stairs.Any(x => { var o = Ms(x.Poly); return Enumerable.Range(0, 9).Any(i => Enumerable.Range(0, 3).Any(j => Geo.Inside(o, q + new P2(w * (i / 8.0 - 0.5), h * (j / 2.0 - 0.5))))); });
                // në panelin e ngushtë (pranë shkallës a kafazit) rombi nuk ka ku të lëvizë: etiketa kërkon më parë një vend tjetër
                bool Gem(P2 q) => tight.Any(o => o.Overlaps(new Box(q.X - w / 2, q.Y - h / 2, q.X + w / 2, q.Y + h / 2), 0));
                Place(d, cands.OrderBy(q => Steps(q) ? 2 : Gem(q) ? 1 : 0).ToArray(), w, h, occupied, at => Stadium.Draw(d, at, t, th, Layers.Text));
                Tag(n0, PlanNotes.Column, c.Id, M(Geo.Centroid(c.Poly)), shape: new[] { Ms(c.Poly) });
            }
            // ---- 3. panelet: rombi i soletës, drita ndërmjet faqeve në drejtimin e panelit, travetat me blloqet ----
            // vendi i rombit: poli i panelit; kur aty ka kuotë, etiketë a mur: pika më e afërt e lirë brenda panelit, te themelet e
            // veçuara edhe jashtë konturit (maja e rombit prek themelin)
            // trarët, muret, kolonat dhe shkallët me formën e tyre, jo me kutinë përreth: te trau i pjerrët a me hark rombi i ballkonit dhe i
            // vaskës së rrumbullakët gjen vendin e lirë
            var solids = obstacles.Select(o => Ms(o)).Concat(fl.Stairs.Select(t => Ms(t.Poly))).Select(q => (Box: BoxOf(q), Poly: q)).ToList();
            // boshllëku i kafazit dhe çdo hapje e soletës: rombi nuk hyn aty (paneli brenda kafazit e ka të vetin)
            var shafts = fl.Cuts.Where(q => !q.Column && CoreOf(q) is not null).GroupBy(q => CoreOf(q)).Select(g => BoxOf(Ms(g.SelectMany(q => q.Poly).ToList())))
                .Concat(fl.Slabs.SelectMany(x => x.Holes).Where(h => Math.Abs(Geo.Area(h.ToList())) > 0.8 * Geo.BoundsOf(h).W * Geo.BoundsOf(h).H).Select(h => BoxOf(Ms(h)))).ToList();
            P2 MarkSpot(SlabEl s, P2 c, double hx, double hy, Func<P2, bool>? area, bool small = false)
            {
                // themeli, koka e gjatë nën mur dhe ajo më e ngushtë se rombi: rombi mund të dalë edhe anash saj
                bool beside = s.Kind == SlabKind.Footing || s.Kind == SlabKind.Cap && Long(s.Outer);
                bool Long(IReadOnlyList<P2> o)
                {
                    var e = Enumerable.Range(0, o.Count).Select(i => o[(i + 1) % o.Count] - o[i]).MaxBy(v => v.Len); if (e.Len < 1) return false; var u = e.Unit; var n = u.Perp;
                    double wide = o.Max(q => q.Dot(n)) - o.Min(q => q.Dot(n)); return o.Max(q => q.Dot(u)) - o.Min(q => q.Dot(u)) > 3 * wide || wide * k < 2 * hx;
                }
                Box At(P2 q) => new(q.X - hx, q.Y - hy, q.X + hx, q.Y + hy);
                // rregulli i boshllëkut vlen vetëm pranë kafazit; gropa e ashensorit është vetë poshtë tij
                var voids = s.Kind == SlabKind.Pit ? new List<Box>() : shafts.Where(z => !z.Contains(c) && z.Overlaps(new Box(c.X - 26, c.Y - 26, c.X + 26, c.Y + 26), 0)).ToList();
                var panel = area; if (voids.Count == 0) area = null;
                string lt = OtherLevel(fl, s); bool level = lt.Length > 0; double lh = Math.Max(3, TextMetrics.Width(lt, MinText, true) / 2), lv = MinText + 1.2;
                // kandidatët janë deri 30 mm nga qendra (te themeli edhe përgjatë tij): vetëm ç'arrin rombi atje mund ta zërë
                double rx = 31 + Math.Max(hx, lh), ry = 31 + hy + lv; var reach = new Box(c.X - rx, c.Y - ry, c.X + rx, c.Y + ry);
                var near = occupied.Where(o => !arcs.Contains(o)).Concat(voids).Where(o => beside || o.MaxX >= reach.MinX && o.MinX <= reach.MaxX && o.MaxY >= reach.MinY && o.MinY <= reach.MaxY).ToArray();
                var hard = solids.Where(o => beside || o.Box.Overlaps(reach, 0)).ToArray();
                // rombi zë gjysmën e kutisë së vet: qoshet e kutisë janë bosh
                double Hidden(P2 q)
                {
                    double sum = 0; var b = new Box(q.X - hx * 0.72, q.Y - hy * 0.72, q.X + hx * 0.72, q.Y + hy * 0.72); var b1 = new Box(q.X - hx, q.Y - 0.8, q.X + hx, q.Y + 0.8);
                    var b2 = level ? new Box(q.X - lh, q.Y - hy - lv, q.X + lh, q.Y - hy) : b1;      // vendi i kuotës poshtë rombit
                    // dy shkrimet e rombit: "h=…" del pak jashtë brinjëve të tij
                    double tw = TextMetrics.Width(SlabH(s), MinText) / 2, bw = TextMetrics.Width(s.Mark, 2.6, true) / 2; var b3 = new Box(q.X - tw, q.Y - 0.9 - MinText, q.X + tw, q.Y - 0.5); var b4 = new Box(q.X - bw, q.Y + 0.5, q.X + bw, q.Y + 3.5);
                    var on = level ? new[] { b, b1, b2, b3, b4 } : new[] { b, b1, b3, b4 };
                    foreach (var o in near)
                    {
                        double on1 = 0; foreach (var x in on) on1 += Math.Max(0, Math.Min(o.MaxX, x.MaxX) - Math.Max(o.MinX, x.MinX)) * Math.Max(0, Math.Min(o.MaxY, x.MaxY) - Math.Max(o.MinY, x.MinY));
                        sum += on1 > 0.25 * o.W * o.H ? 3 * on1 : on1;      // shkrimi i vogël i mbuluar nuk lexohet më: më mirë pak mbi beton
                    }
                    // pjesa e rombit (5 × 5 pika) dhe e kuotës poshtë tij që bie mbi trarë, mure, kolona a shkallë
                    var bq = At(q); if (level) bq = new Box(Math.Min(bq.MinX, q.X - lh), bq.MinY - lv, Math.Max(bq.MaxX, q.X + lh), bq.MaxY);
                    foreach (var o in hard)
                    {
                        if (!o.Box.Overlaps(bq, 0)) continue;
                        for (int i = -2; i <= 2; i++) for (int j = -2; j <= 2; j++) if (Geo.Inside(o.Poly, q + new P2(hx * 0.21 * (i + j), hy * 0.21 * (i - j)))) sum += hx * hy * 0.08;
                        if (level) for (int i = -2; i <= 2; i++) if (Geo.Inside(o.Poly, new P2(q.X + lh * 0.45 * i, q.Y - hy - lv / 2))) sum += lh * lv * 0.4;
                    }
                    // rombi rri i tëri brenda konturit (ballkoni, copa e vogël në skaj), jo mbi vijën e tij; te themeli del vetë anash
                    if (!beside)
                    {
                        var v = new[] { new P2(hx, 0), new P2(0, hy), new P2(-hx, 0), new P2(0, -hy) };
                        for (int i = 0; i < 4; i++) foreach (var x in new[] { q + v[i], q + (v[i] + v[(i + 1) % 4]) * 0.5 }) if (!Geo.Inside(s.Outer, x * sc)) sum += hx * hy * 0.4;
                    }
                    return Math.Round(sum, 1);
                }
                if (Hidden(c) == 0) return c;
                var cands = new List<P2> { c };
                for (double rr = 2; rr <= 24; rr += 2)
                    for (int a = 0; a < 16; a++) { var q = c + new P2(1, 0).Rot(a * Math.PI / 8) * rr; if (area is not null ? area(q * sc) : Geo.Inside(s.Outer, q * sc)) cands.Add(q); }
                // panel i ngushtuar nga kafazi ose shkalla: vende më të dendura, gjithmonë brenda panelit
                small &= panel is not null && !beside; var inside = area ?? (small ? panel : null);
                if ((inside is not null || !beside && Math.Abs(Geo.Area(s.Outer)) < 20e6) && cands.Min(Hidden) > 0)
                    for (double rr = 1; rr <= 30; rr += 1)
                        for (int a = 0; a < 48; a++) { var q = c + new P2(1, 0).Rot(a * Math.PI / 24) * rr; if (inside is not null ? inside(q * sc) : Geo.Inside(s.Outer, q * sc)) cands.Add(q); }
                if (beside)
                {
                    var o = BoxOf(Ms(s.Outer));
                    foreach (var y in new[] { o.MinY + 2, o.MaxY - 2 }) { cands.Add(new P2(o.MaxX + hx, y)); cands.Add(new P2(o.MinX - hx, y)); }
                    foreach (var x in new[] { o.MaxX - 2, o.MinX + 2 }) { cands.Add(new P2(x, o.MinY - hy)); cands.Add(new P2(x, o.MaxY + hy)); }
                    // themeli i gjatë (shirit, krahu i traut të themelit): anash tij në gjithë gjatësinë, me majën e rombit mbi buzë, jo mbi një themel tjetër
                    var ob = Ms(s.Outer).ToList(); var e0 = Enumerable.Range(0, ob.Count).Select(i => (A: ob[i], B: ob[(i + 1) % ob.Count])).MaxBy(q => (q.B - q.A).Len);
                    var u = (e0.B - e0.A).Unit; var n = u.Perp; var m = Geo.Centroid(ob);
                    double hl = ob.Max(q => Math.Abs((q - m).Dot(u))), hw = ob.Max(q => Math.Abs((q - m).Dot(n)));
                    if (hl > 3 * hw)
                    {
                        double ext = 1 / (Math.Abs(n.X) / hx + Math.Abs(n.Y) / hy) - 0.8;
                        var others = fl.Slabs.Where(x => x != s && x.Kind is SlabKind.Footing or SlabKind.Cap).Select(x => BoxOf(Ms(x.Outer))).ToList();
                        for (double t = 0; t < hl - hx; t += 4)
                            foreach (double sg in new[] { 1.0, -1.0 }) foreach (double sn in new[] { 1.0, -1.0 })
                            {
                                var q = m + u * (t * sg) + n * (sn * (hw + ext));
                                if (!others.Any(x => x.Overlaps(At(q), 0))) cands.Add(q);
                            }
                    }
                }
                return cands.MinBy(Hidden);
            }
            // qendra e panelit: qendra e rëndesës së tij; kur ajo bie jashtë (panel L), pika më larg skajeve
            P2 Middle(Panel pn)
            {
                if (pn.Rect is { } q) return M(q.Center);
                var a = pn.Area.Cells; if (a.Count == 0) return M(pn.Pole);
                var m = a.Aggregate(new P2(0, 0), (x, y) => x + y) / a.Count;
                return M(pn.Area.Contains(m) ? m : pn.Pole);
            }
            // zinxhiri i travetave: lëviz sa kohë skajet dhe mesi i tij mbeten brenda panelit
            void Chained(int n0, Panel pn, string id)
            {
                Tag(n0, PlanNotes.Joist, id);
                var row = d.Items.Skip(n0).OfType<Dim>().ToList(); if (row.Count == 0 || pn.Area.Cells.Count == 0) return;
                var u = row.MaxBy(q => (q.B - q.A).Len)!; var ax = (u.B - u.A).Unit; var pts = row.SelectMany(q => new[] { q.DA, q.DB }).OrderBy(q => q.Dot(ax)).ToList();
                var probe = new[] { pts[0] + ax * 1.5, (pts[0] + pts[^1]) / 2, pts[^1] - ax * 1.5 };
                Info(PlanNotes.Joist + "|" + id).Limit = w => Within(w, t => probe.All(q => pn.Area.Contains((q + u.N * t) / k)));
            }
            // drita: matet sërish në vendin e ri, gjithmonë nga faqja te faqja e të njëjtit panel
            void Remeasured(string key, Panel pn, P2 o, P2 dir)
            {
                var n = dir.Perp;
                Dim? At(double w)
                {
                    foreach (var t in new[] { 0.0, 1, -1, 2, -2, 3, -3, 4, -4, 5, -5, 6, -6, 8, -8, 10, -10 })
                    {
                        var q = o + n * (w * sc) + dir * (t * 500); if (!pn.Area.Contains(q)) continue;
                        if (ClearAlong(q, dir, fl, obstacles) is { } seg && (seg.B - seg.A).Len * k >= 3) return new Dim(M(seg.A), M(seg.B), 0, sc, Layers.Dim, Num.Cm5((seg.B - seg.A).Len));
                    }
                    return null;
                }
                var info = Info(key); info.Measure = At; info.Limit = w => Within(w, t => At(t) is not null);
            }
            // zhvendosja më e madhe drejt w-së ku ende vlen; nga vendi i vetë pa kapërcyer mbi një zonë jashtë panelit. Kontrollohet
            // edhe 2.4 mm më tej, që shkrimi i kuotës të mos bjerë mbi traun
            static double Within(double w, Func<double, bool> ok)
            {
                double at = 0, s = Math.Sign(w);
                while (Math.Abs(at) < Math.Abs(w))
                {
                    double next = s * Math.Min(Math.Abs(w), Math.Abs(at) + 0.5); if (!ok(next) || !ok(next + s * 2.4)) break; at = next;
                }
                return at;
            }
            var nth = new Dictionary<string, int>();
            // trarët e shkurtër kanë pak vende për etiketën: te katet me traveta shkruhen para zinxhirëve, që i lënë vendin
            var named = new HashSet<BeamEl>(); var early = new List<(BeamEl B, int At)>();
            if (On(PlanNotes.Beam) && panels.Any(x => x.Rect is not null && IsJoist(x.S.Kind)))
                foreach (var b in fl.Beams.Where(b => b.Ln * k < TextMetrics.Width(b.Label + " " + b.Size, TightText * Z(PlanNotes.Beam)) + 3)) { named.Add(b); int at = d.Items.Count; BeamLabel(b); if (d.Items.Count > at) early.Add((b, at)); }
            // shkrimet e vizatuara deri tani brenda një dritareje (etiketat e kolonave, trarëve, mureve)
            List<Box> Words(Box w) => d.Items.OfType<Text>().Where(t => w.Contains(t.At)).Select(t => { var b = Box.Empty; t.Extend(ref b); return b.Inflate(0.4); }).ToList();
            foreach (var pn in panels)
            {
                var s = pn.S;
                // çelësi i panelit: soleta dhe numri i panelit brenda saj; soleta e plotësuar nga programi: vendi (10 cm)
                string sid = s.Id.Length > 0 ? s.Id : $"{lev}@{Math.Round(pn.Pole.X / 100)},{Math.Round(pn.Pole.Y / 100)}";
                string pid = $"{sid}#{nth[sid] = nth.GetValueOrDefault(sid) + 1}";
                var cc = M(pn.Pole);
                // radieri, kokat, themelet: një romb i vetëm, në zonën më të gjerë (kokat/themelet edhe kur zona është e vogël)
                bool single = s.Kind is SlabKind.Raft or SlabKind.Cap or SlabKind.Footing;
                if (single && panels.Where(x => x.S == s).MaxBy(x => x.R) != pn) continue;
                if (pn.R * k < 3.5 && !(single && s.Kind != SlabKind.Raft)) continue;
                if (pn.Rect is { } rect && IsJoist(s.Kind)) Joists(d, s, rect, sc, r, occupied, On(PlanNotes.Joist), MinText * Z(PlanNotes.Joist), (n0, ax) => Chained(n0, pn, $"{pid}|{ax}"));
                bool chained = pn.Rect is null && IsJoist(s.Kind) && JoistsFree(d, pn, sc, r, obstacles, fl, occupied, On(PlanNotes.Joist), MinText * Z(PlanNotes.Joist), (n0, ax) => Chained(n0, pn, $"{pid}|{ax}"));
                if (pn.Rect is null && IsJoist(s.Kind)) { }
                else if (pn.Rect is { } rect2 && s.Kind == SlabKind.HollowCore) Planks(d, rect2, sc);
                double l1 = pn.L1, l2 = pn.L2; var u1 = pn.Dir;
                // travetat: rombi dhe dritat tregojnë drejtimin e vërtetë të brinjëve (edhe kur këndi është vënë me dorë), jo atë të soletës
                bool along = l1 <= l2;
                if (IsJoist(s.Kind))
                {
                    var ribs = JoistDirs(pn);
                    if (Math.Abs(ribs[0].Dot(u1)) < 0.9998 && Math.Abs(ribs[0].Cross(u1)) < 0.9998)
                    {
                        double Clear(P2 w) => ClearAlong(pn.Pole, w, fl, obstacles) is { } x ? (x.B - x.A).Len : 0;
                        u1 = ribs[0]; l1 = Clear(u1); l2 = Clear(u1.Perp);
                    }
                    along = Math.Abs(ribs[0].Dot(u1)) > 0.7;
                }
                int ways = s.Kind switch
                {
                    SlabKind.Raft or SlabKind.Pit or SlabKind.Cap or SlabKind.Footing => 0,
                    SlabKind.JoistCross or SlabKind.Waffle or SlabKind.Voided => 3,
                    SlabKind.JoistOne or SlabKind.HollowCore or SlabKind.Predalle or SlabKind.Deck => along ? 1 : 2,
                    _ => Math.Max(l1, l2) / Math.Max(1, Math.Min(l1, l2)) >= 2 ? (l1 <= l2 ? 1 : 2) : 3,
                };
                string extra = OtherLevel(fl, s);
                Mark mk = new(new Box(cc.X, cc.Y, cc.X, cc.Y), 0, 0);
                if (On(PlanNotes.Slab))
                {
                    double f = Z(PlanNotes.Slab); int n0 = d.Items.Count;
                    var (hx, hy) = MarkHalf(s.Mark, SlabH(s));
                    var at = MarkSpot(s, cc, hx * f, hy * f, single || pn.Area.Cells.Count == 0 ? null : pn.Area.Contains, pn.Area.Cells.Count * pn.Area.G * pn.Area.G < 30e6);
                    // rombi i zhvendosur: shigjetat ndalen vetëm para kafazit ose hapjes; gjetkë mbeten të plota, se tregojnë drejtimin e soletës
                    // çdo shigjetë ndalet edhe para një etikete që është shkruar tashmë (emri i kolonës te cepi i panelit)
                    bool moved = (at - cc).Len > 0.01; double rch = Math.Max(hx, hy) + 8;
                    var near = new Box(at.X - rch, at.Y - rch, at.X + rch, at.Y + rch); var words = Words(near);
                    double Room(P2 from, P2 u, double len)
                    {
                        for (double q = 0; q <= len + 0.8; q += 0.5) { var x = from + u * q; if (moved && q > 0 && shafts.Any(o => o.Contains(x)) || pn.Whole is not null && q > 0 && s.Holes.Any(h => Geo.Inside(h, x * sc)) || words.Any(b => b.Contains(x))) return Math.Max(0, q - 1.3); }
                        return len;
                    }
                    mk = SlabMark(d, at, s.Mark, SlabH(s), extra, ways, l1 * k / f, l2 * k / f, u1, Room);
                    Tag(n0, PlanNotes.Slab, pid, null, true, single ? cc : Middle(pn), u1, new[] { Ms(s.Outer) });
                    if (Math.Abs(f - 1) > 0.005) { var bb = Box.Empty; foreach (var it in d.Items.Skip(n0)) it.Extend(ref bb); mk = new Mark(bb, mk.ReachDir * f, mk.ReachPerp * f); }
                    occupied.Add(mk.Box);
                }
                // drita e panelit ndërmjet faqeve (jo te travetat: i kanë zinxhirët e tyre; jo te radieri)
                if (IsJoist(s.Kind) && (pn.Rect is not null || chained) || s.Kind is SlabKind.Raft or SlabKind.Pit or SlabKind.Cap or SlabKind.Footing) continue;
                if (On(PlanNotes.Span))
                foreach (var (dir, across, reach) in new[] { (u1, u1.Perp, mk.ReachPerp), (u1.Perp, u1, mk.ReachDir) })
                {
                    // vija e kuotës kalon në mes ndërmjet majës së shigjetës dhe faqes, në anën e parë të lirë
                    // (edhe shifra mbi vijë); kur s'ka vend ku edhe shifra është e lirë, mjafton vija
                    bool done = false;
                    foreach (var (t, strict) in new[] { (0.5, true), (0.3, true), (0.7, true), (0.5, false), (0.3, false), (0.7, false) })
                    {
                        foreach (var sg in new[] { -1.0, 1.0 })
                        {
                            var side = across * sg;
                            var far = ClearAlong(pn.Pole, side, fl, obstacles);
                            if (far is null) continue;
                            double gap = (far.Value.B - pn.Pole).Len - reach * sc;
                            if (gap < 300) continue;
                            var o = pn.Pole + side * (reach * sc + gap * t);
                            if (ClearAlong(o, dir, fl, obstacles) is not { } seg || (seg.B - seg.A).Len * k < 8) continue;
                            var a = M(seg.A); var b = M(seg.B);
                            var bx = Geo.BoundsOf(new[] { a, b }).Inflate(1.3);
                            var dm = new Dim(a, b, 0, sc, Layers.Dim, Num.Cm5((seg.B - seg.A).Len)) { TextH = MinText * Z(PlanNotes.Span) };
                            if (occupied.Any(q => q.Overlaps(bx, 0) || strict && q.Overlaps(dm.TextBox, 0.1))) continue;
                            d.Add(dm);
                            string sk = $"{pid}|{(dir == u1 ? "a" : "b")}"; Tag(d.Items.Count - 1, PlanNotes.Span, sk);
                            Remeasured(PlanNotes.Span + "|" + sk, pn, o, dir);
                            occupied.Add(bx);
                            done = true; break;
                        }
                        if (done) break;
                    }
                }
            }
            // rampat: shigjeta poshtë pjerrësisë, kuotat në skaje, marka me pjerrësinë
            if (On(PlanNotes.Ramp))
            foreach (var s in fl.Slabs.Where(s => s.Kind == SlabKind.Ramp)) { int n0 = d.Items.Count; Ramp(d, s, fl, k, occupied); Tag(n0, PlanNotes.Ramp, s.Id, null, true); }
            // soletat pa panel (p.sh. shumë të vogla): rombi në qendër
            foreach (var s in fl.Slabs.Where(s => s.Kind != SlabKind.Ramp && On(PlanNotes.Slab) && !panels.Any(x => x.S == s)))
            {
                // vetëm buzë rreth hapjes së shkallës: rombi do të binte mbi shkallë, trashësia lexohet te fusha ngjitur
                if (s.Kind == SlabKind.Solid && s.Holes.Any(h => Geo.Inside(h, InteriorPoint(s.Outer))) && ClearWidth(fl, obstacles, s) < 500) continue;
                var c = InteriorPoint(s.Outer);
                var bb = BoxOf(Ms(s.Outer));
                int ways = s.Kind is SlabKind.Raft or SlabKind.Pit or SlabKind.Cap or SlabKind.Footing ? 0 : bb.W >= 2 * bb.H ? 1 : bb.H >= 2 * bb.W ? 2 : 3;
                int n0 = d.Items.Count;
                occupied.Add(SlabMark(d, M(c), s.Mark, SlabH(s), OtherLevel(fl, s), ways, bb.W, bb.H, new P2(1, 0)).Box);
                Tag(n0, PlanNotes.Slab, s.Id + "#1", null, true, M(c), new P2(1, 0), new[] { Ms(s.Outer) });
            }
            ClearStarts(d, fl, k, occupied);

            // pilotat: marka PLn një herë për çdo grup (koka), në anën e lirë
            var labeled = new List<PileEl>();
            foreach (var pl in fl.Piles)
            {
                if (!On(PlanNotes.Pile) || labeled.Any(o => o.Mark == pl.Mark && (o.C - pl.C).Len < 3000)) continue;
                labeled.Add(pl);
                var c = M(pl.C); double rr = pl.D / 2 * k, th = MinText * Z(PlanNotes.Pile); int n0 = d.Items.Count;
                double w = TextMetrics.Width(pl.Mark, th), h = th;
                double ox = rr * 0.75 + 0.5 + w / 2, oy = rr * 0.75 + h / 2;
                var cands = new[] { c + new P2(ox, oy), c + new P2(-ox, oy), c + new P2(ox, -oy), c + new P2(-ox, -oy), c + new P2(0, -rr - 0.8 - h / 2), c + new P2(0, rr + 0.8 + h / 2), c + new P2(rr + 0.8 + w / 2, 0), c + new P2(-rr - 0.8 - w / 2, 0), c + new P2(0, -rr / 2), c + new P2(0, rr / 2) };
                Place(d, cands, w, h, occupied, at => d.T(at, th, pl.Mark, Layers.Text, HA.Center, VA.Middle), () => TextNear(d, c, rr, w, h, occupied, at => d.T(at, th, pl.Mark, Layers.Text, HA.Center, VA.Middle)));
                Tag(n0, PlanNotes.Pile, $"{pl.Mark}@{Math.Round(pl.C.X / 100)},{Math.Round(pl.C.Y / 100)}", c, shape: new[] { Enumerable.Range(0, 24).Select(i => c + new P2(rr, 0).Rot(i * Math.PI / 12)).ToList() });
            }

            var wallDone = new HashSet<string>();
            foreach (var c in fl.Cuts.Where(c => !c.Column && Shown(c)))
            {
                string? kaf = CoreOf(c); string key = kaf ?? c.Mark;
                if (!wallDone.Add(key) || !On(kaf is not null ? PlanNotes.Core : PlanNotes.Wall)) continue;
                int n0 = d.Items.Count;
                var parts = fl.Cuts.Where(x => !x.Column && (kaf is not null ? CoreOf(x) == kaf : x.Mark == c.Mark)).ToList();
                var bb = BoxOf(parts.SelectMany(x => Ms(x.Poly))); IEnumerable<List<P2>> Own() => parts.Select(x => Ms(x.Poly));
                // kuota e murit në kuotë tjetër, kur e kanë të gjitha copat e emrit
                string lv = parts.All(x => Math.Abs(x.Dz - c.Dz) <= ZTol) ? OtherLevel(fl, c.Dz) : "";
                // muri i pjerrët: etiketa paralele me të, jashtë faqes; kafazi me emra muresh: një etiketë për të gjithë
                var wu = parts.SelectMany(x => x.Poly.Select((q, i) => x.Poly[(i + 1) % x.Poly.Count] - q)).MaxBy(v => v.Len).Unit.Canon;
                if (kaf is null && c.Arc is { } ar)
                {
                    LabelArc(d, Ms(c.Poly), $"{c.Mark} {c.Size}" + (ar > 0 ? $" R={Num.Cm(ar)}" : "") + lv, MinText * Z(PlanNotes.Wall), occupied, taken);
                    Tag(n0, PlanNotes.Wall, $"{lev}|{key}", bb.Center, shape: Own());
                }
                else if (kaf is null && Math.Min(Math.Abs(wu.X), Math.Abs(wu.Y)) > 0.02)
                {
                    LabelAlong(d, parts.SelectMany(x => Ms(x.Poly)).ToList(), wu, $"{c.Mark} {c.Size}{lv}", MinText * Z(PlanNotes.Wall), occupied, taken);
                    Tag(n0, PlanNotes.Wall, $"{lev}|{key}", bb.Center, dir: wu, shape: Own());
                }
                else if (kaf is not null && !c.Core)
                {
                    string t = parts.Select(x => x.Size).Distinct().Count() == 1 ? $"{kaf}  t={c.Size}" : kaf;
                    double th = MinText * Z(PlanNotes.Core); if (Shaft(parts) is { } sh && sh.R * k * 1.7 > Stadium.Width(kaf, th) / 2 && !fl.Slabs.Any(s => Geo.Inside(s.Outer, sh.C) && !s.Holes.Any(q => Geo.Inside(q, sh.C)))) LabelNear(d, new List<P2> { sh.C * k }, kaf, th, occupied, new(), 0);
                    else LabelNear(d, parts.SelectMany(x => Ms(x.Poly)).ToList(), t, th, occupied, taken, 1);
                    Tag(n0, PlanNotes.Core, $"{lev}|{key}", bb.Center, shape: Own());
                }
                else if (c.Core)
                {
                    string t = c.Asm.Length > 0 ? c.Asm : "KAFAZI";
                    double th = MinText * Z(PlanNotes.Core), w = Stadium.Width(t, th), h = Stadium.Height(th);
                    var cands = new List<P2> { bb.Center }; if (Shaft(parts) is { } room && room.R * k > w / 2) cands.Add(room.C * k);
                    cands.AddRange(new[] { new P2(bb.Center.X, bb.MinY - 2 - h / 2), new P2(bb.MaxX + 2 + w / 2, bb.Center.Y), new P2(bb.MinX - 2 - w / 2, bb.Center.Y), new P2(bb.Center.X, bb.MaxY + 2 + h / 2) });
                    foreach (double q in new[] { -0.25, 0.25 }) cands.AddRange(new[] { new P2(bb.Center.X + bb.W * q, bb.MinY - 2 - h / 2), new P2(bb.Center.X + bb.W * q, bb.MaxY + 2 + h / 2), new P2(bb.MaxX + 2 + w / 2, bb.Center.Y + bb.H * q), new P2(bb.MinX - 2 - w / 2, bb.Center.Y + bb.H * q) });
                    // kur rreth e rrotull është zënë (muret me etiketat e tyre): pranë qosheve dhe një hap më larg
                    foreach (double off in new[] { 2.0, 5, 8 }) foreach (double q in new[] { 0, -0.25, 0.25, -0.45, 0.45 }) cands.AddRange(new[] { new P2(bb.Center.X + bb.W * q, bb.MinY - off - h / 2), new P2(bb.Center.X + bb.W * q, bb.MaxY + off + h / 2), new P2(bb.MaxX + off + w / 2, bb.Center.Y + bb.H * q), new P2(bb.MinX - off - w / 2, bb.Center.Y + bb.H * q) });
                    // mbi shkallë dalin emri, ngjitjet dhe kuotat e saj: emri i kafazit aty vetëm kur s'ka vend tjetër
                    bool OnStair(P2 q) => fl.Stairs.Any(x => BoxOf(Ms(x.Poly)).Overlaps(new Box(q.X - w / 2 - 1, q.Y - h / 2 - 1, q.X + w / 2 + 1, q.Y + h / 2 + 1), 0));
                    Place(d, cands.OrderBy(q => OnStair(q) ? 1 : 0).ToArray(), w, h, occupied, at => Stadium.Draw(d, at, t, th, Layers.Text));
                    Tag(n0, PlanNotes.Core, $"{lev}|{key}", bb.Center, shape: Own());
                }
                else
                {
                    // etiketa e murit përgjatë tij, në anën e lirë
                    string t = $"{c.Mark} {c.Size}{lv}";
                    bool horiz = bb.W >= bb.H;
                    double th = MinText * Z(PlanNotes.Wall), w = Stadium.Width(t, th), h = Stadium.Height(th);
                    // në mes, në të dy anët; pastaj te çerekët dhe para skajeve; vendet mbi shkallë vetëm kur s'ka tjetër
                    double lw = horiz ? bb.W : bb.H, near = 1.2 + h / 2;
                    P2 Q(double along, double across) => horiz ? new P2(bb.Center.X + along, across) : new P2(across, bb.Center.Y + along);
                    var (a0, a1) = horiz ? (bb.MinY - near, bb.MaxY + near) : (bb.MaxX + near, bb.MinX - near);
                    var cands = new List<P2>();
                    foreach (var q in new[] { 0.0, -lw / 4, lw / 4, -lw / 8, lw / 8, -lw * 3 / 8, lw * 3 / 8 }) { cands.Add(Q(q, a0)); cands.Add(Q(q, a1)); }
                    double mid = horiz ? bb.Center.Y : bb.Center.X, end = lw / 2 + 2 + w / 2;
                    cands.Add(Q(-end, mid)); cands.Add(Q(end, mid));
                    var (lx, ly) = horiz ? (w, h) : (h, w);
                    bool OnStair(P2 q) => fl.Stairs.Any(x => BoxOf(Ms(x.Poly)).Overlaps(new Box(q.X - lx / 2, q.Y - ly / 2, q.X + lx / 2, q.Y + ly / 2), 0));
                    // muri i zënë nga të dy anët (pusi i ngushtë me përmasën, trau pranë): etiketa del më larg, me vijë treguese
                    Place(d, cands.OrderBy(q => OnStair(q) ? 1 : 0).ToArray(), lx, ly, occupied, at => Stadium.Draw(d, at, t, th, Layers.Text, horiz ? 0 : Math.PI / 2),
                          () => LabelNear(d, parts.SelectMany(x => Ms(x.Poly)).ToList(), t, th, occupied, taken, 1));
                    Tag(n0, PlanNotes.Wall, $"{lev}|{key}", bb.Center, shape: Own());
                }
            }
            foreach (var b in fl.Beams) if (On(PlanNotes.Beam) && !named.Contains(b)) BeamLabel(b);
            // emri i traut të shkurtër që e zuri rombi a zinxhiri i vënë pas tij: kërkohet edhe një herë vend
            foreach (var (b, at) in early)
            {
                var q = TextQuad(d.Items[at])!; if (!Enumerable.Range(0, d.Items.Count).Any(i => i != at && d.Items[i] is Text or Dim && TextQuad(d.Items[i]) is { } o && QuadsMeet(q, o))) continue;
                var old = d.Items[at]; var ob = Geo.BoundsOf(q); d.Items[at] = new Text(new P2(-1e6, -1e6), 1, "", Layers.Text); occupied.RemoveAll(o => (o.Min - ob.Min).Len < 0.3 && (o.Max - ob.Max).Len < 0.3);
                int n = d.Items.Count; BeamLabel(b); if (d.Items.Count > n) { d.Items[at] = d.Items[^1]; d.Items.RemoveAt(d.Items.Count - 1); } else d.Items[at] = old;
            }
            void BeamLabel(BeamEl b)
            {
                var u = b.U; double rot = Math.Atan2(u.Y, u.X);
                if (rot > Math.PI / 2 + 1e-6 || rot <= -Math.PI / 2 + 1e-6) { rot += Math.PI; u = u * -1; }
                var n = u.Perp;
                var mid = M(b.Mid);
                // sa e nxë trau: emri, përmasat dhe kuota (kur është në kuotë tjetër); pastaj pa kuotën; pastaj vetëm emri. Para se të hiqet diçka, shkrimi zvogëlohet pak
                double hz = Z(PlanNotes.Beam), h = 0, tw = 0; string t = "";
                foreach (var (s, free) in new[] { (b.Label + " " + b.Size + OtherLevel(fl, b.Dz), 3), (b.Label + " " + b.Size, 3), (b.Label, 2) })
                {
                    t = s; h = FitText(s, (b.Ln * k - free) / hz) * hz; tw = TextMetrics.Width(s, h); if (b.Ln * k >= tw + free) break;
                }
                // seksioni ndryshon përgjatë linjës: shkruhet gjithmonë, edhe kur emri del pak më i gjatë se trau (T76-1 30x60, T76-2 30x50)
                bool varies = !t.Contains(b.Size) && fl.Beams.Any(o => o.Size != b.Size && o.Label.Contains('-') && o.Label.Split('-')[0] == b.Label.Split('-')[0]);
                if (varies) { t = b.Label + " " + b.Size; h = TightText * hz; tw = TextMetrics.Width(t, h); }
                if (b.Ln * k < tw + 2 && !varies) return;
                double reach = b.Ln * k / 2 + 24;
                var stairs = Box.Empty; foreach (var q in fl.Stairs.SelectMany(x => x.Poly)) stairs.Add(M(q)); var o0 = M(new P2(0, 0));
                var words = d.Items.Where(q => q is Text x && (x.At - mid).Len < reach || q is Dim m && ((m.DA + m.DB) / 2 - mid).Len < reach).Select(TextQuad).Where(q => q is not null).Select(q => Geo.BoundsOf(q!)).ToList();
                (P2 At, double H, string T, Box B, double Cost)? pick = null;
                var texts = new[] { (T: t, H: h) }.Concat(new[] { 2.1, TightText }.Where(z => z * hz < h - 0.05).Select(z => (T: t, H: z * hz)));
                foreach (var (_, hh) in texts)
                {
                h = hh; tw = TextMetrics.Width(t, h);
                double off = b.W / 2 * k + 0.7;
                var centre = M(Geo.BoundsOf(fl.Slabs.SelectMany(x => x.Outer).DefaultIfEmpty(b.Mid)).Center);
                int first = (centre - mid).Dot(n) >= 0 ? 1 : -1;
                // në mes të traut, në të dy anët; pastaj përgjatë tij, sa teksti të mbetet te trau
                double slack = Math.Max(0, b.Ln * k / 2 - tw / 2 - 1);
                var spots = new[] { 0, 0.3, -0.3, 0.6, -0.6, 0.95, -0.95 }.Where(q => q == 0 || slack * Math.Abs(q) > 1).SelectMany(q => new[] { first, -first }.Select(side => (Q: q, Side: side)));
                (P2 At, Box B) Spot((double Q, int Side) z) => SpotAt(z.Q, z.Side, off);
                (P2 At, Box B) SpotAt(double q, int side, double far)
                {
                    var at = mid + u * (q * slack) + n * (side * far) + (side < 0 ? n * -h : new P2(0, 0));
                    var tb = Box.Empty; new Text(at, h, t, Layers.Text, HA.Center, VA.Bottom, rot).Extend(ref tb);
                    return (at, tb);
                }
                var fits = spots.Select(Spot).ToList();
                // trau i gjerë: emri brenda tij, ndërmjet aksit dhe faqes, që të mos bjerë te paneli a te trau tjetër
                if (b.W * k / 2 >= h + 0.4)
                    fits.InsertRange(0, new[] { 0, 0.3, -0.3, 0.6, -0.6, 0.95, -0.95 }.Where(q => q == 0 || slack * Math.Abs(q) > 1).SelectMany(q => new[] { first, -first }.Select(side =>
                    {
                        var at = mid + u * (q * slack) + n * (side * (b.W / 4 * k) - h / 2); var tb = Box.Empty; new Text(at, h, t, Layers.Text, HA.Center, VA.Bottom, rot).Extend(ref tb); return (at, tb);
                    })));
                if (b.W * k >= h + 0.6)
                    foreach (var q in new[] { 0, 0.5, -0.5 })
                    {
                        var at = mid + u * (q * slack) - n * (h / 2); var tb = Box.Empty; new Text(at, h, t, Layers.Text, HA.Center, VA.Bottom, rot).Extend(ref tb); fits.Add((at, tb));
                    }
                foreach (var far in new[] { 3.5, 7.0, 2.0, 5.0 }) foreach (var q in far is 3.5 or 7 ? new[] { 0.0 } : new[] { 0, 0.6, -0.6 }) foreach (var side in new[] { first, -first }) fits.Add(SpotAt(q, side, off + far));   // trau i shkurtër: pak më larg
                // vija e aksit nuk kalon mbi emër: me vend të barabartë zgjidhet ai larg saj
                bool OnAxis(P2 at) { var c = at + n * (h / 2); return p.Grids.Any(g => g.C is null && (g.B - g.A).Unit is var gu && Math.Abs(gu.Cross(u)) < 0.03 && Math.Abs((c - M(g.A)).Cross(gu)) < h / 2 + 0.2); }
                // mbi një shkrim tjetër vetëm kur s'ka asnjë vend tjetër: më mirë mbi një vijë a mbi shigjetë
                // mbi ngjitjet e shkallës emri nuk lexohet: më mirë te ana tjetër e traut
                double OnSteps(Box o) => o.Overlaps(stairs, 0) ? 4.0 * Enumerable.Range(0, 15).Count(i => fl.Stairs.Any(x => Geo.Inside(x.Poly, (new P2(o.MinX + o.W * (i % 5) / 4.0, o.MinY + o.H * (i / 5) / 2.0) - o0) / k))) / 15 : 0;
                double Cost((P2 At, Box B) z) => (OnAxis(z.At) ? 0.05 : 0) + OnSteps(z.B) + 6 * words.Count(o => o.Overlaps(z.B, 0)) + Math.Round(occupied.Sum(o => Math.Max(0, Math.Min(o.MaxX, z.B.MaxX + 0.3) - Math.Max(o.MinX, z.B.MinX - 0.3)) * Math.Max(0, Math.Min(o.MaxY, z.B.MaxY + 0.3) - Math.Max(o.MinY, z.B.MinY - 0.3))), 1);
                var sp = fits.MinBy(Cost); double cost = Cost(sp);
                if (pick is null || cost < pick.Value.Cost - 0.06) pick = (sp.At, h, t, sp.B, cost);
                if (cost < 0.1) break;
                }
                var spot = pick!.Value;
                // ende mbi një shkrim tjetër (trau i shkurtër mes rombeve): vendi i lirë më i afërt, hap pas hapi pranë traut
                if (words.Any(o => o.Overlaps(spot.B, 0)))
                {
                    h = TightText * hz; tw = TextMetrics.Width(t, h); double from = b.W / 2 * k + 0.7, free = Math.Max(0, b.Ln * k / 2 - tw / 2) + 4;
                    (P2 At, Box B) Step(double far, double along) { var at = mid + u * along + n * far - (far < 0 ? n * h : default); var tb = Box.Empty; new Text(at, h, t, Layers.Text, HA.Center, VA.Bottom, rot).Extend(ref tb); return (at, tb); }
                    var near = Enumerable.Range(0, 15).SelectMany(i => Enumerable.Range(-(int)free, 2 * (int)free + 1).SelectMany(j => new[] { 1, -1 }.Select(side => (S: Step(side * (from + i * 0.5), j), C: i * 0.5 + Math.Abs(j) * 0.7))))
                                         .Where(x => !words.Any(o => o.Overlaps(x.S.B, 0)) && !x.S.B.Overlaps(stairs, 0)).OrderBy(x => x.C + 2 * occupied.Sum(o => Math.Max(0, Math.Min(o.MaxX, x.S.B.MaxX) - Math.Max(o.MinX, x.S.B.MinX)) * Math.Max(0, Math.Min(o.MaxY, x.S.B.MaxY) - Math.Max(o.MinY, x.S.B.MinY)))).Select(x => ((P2 At, Box B)?)x.S).FirstOrDefault();
                    if (near is { } ok) spot = (ok.At, h, t, ok.B, 0);
                }
                d.T(spot.At, spot.H, spot.T, Layers.Text, HA.Center, VA.Bottom, rot);
                Tag(d.Items.Count - 1, PlanNotes.Beam, b.Id.Length > 0 ? $"{b.Id}|{b.Label}" : $"{lev}|{b.Label}", mid, dir: u, shape: new[] { Ms(b.Poly) });
                occupied.Add(spot.B);
            }
        }

        // ---- 6b. tipi i kokës së kolonës (KP1…): pas kuotave dhe etiketave, në qoshen e parë të lirë (brenda, pastaj jashtë konturit)
        if (!bare && On(PlanNotes.Head) && fl.Cuts.Any(c => c.Head is { Tag.Length: > 0 }))
        {
            var full = new List<Box>(occupied);
            foreach (var it in d.Items.Where(x => x is Text or Dim)) { var bx = Box.Empty; it.Extend(ref bx); full.Add(bx); }
            foreach (var c in fl.Cuts.Where(c => c.Head is { Tag.Length: > 0 }))
            {
                var h = c.Head!;
                var ob = BoxOf(Ms(h.DropPoly ?? h.CapPoly!));
                double th = MinText * Z(PlanNotes.Head), tw = TextMetrics.Width(h.Tag, th), g = 0.6;
                var cands = new List<(double X, double Y, HA Ha, VA Va)>
                {
                    (ob.MinX + g, ob.MaxY - g, HA.Left, VA.Top), (ob.MaxX - g, ob.MaxY - g, HA.Right, VA.Top),
                    (ob.MinX + g, ob.MinY + g, HA.Left, VA.Bottom), (ob.MaxX - g, ob.MinY + g, HA.Right, VA.Bottom),
                    (ob.MinX, ob.MinY - g, HA.Left, VA.Top), (ob.MaxX, ob.MinY - g, HA.Right, VA.Top),
                    (ob.MinX, ob.MaxY + g, HA.Left, VA.Bottom), (ob.MaxX, ob.MaxY + g, HA.Right, VA.Bottom),
                };
                Box TB((double X, double Y, HA Ha, VA Va) q) => new(q.Ha == HA.Right ? q.X - tw : q.X, q.Va == VA.Top ? q.Y - th : q.Y,
                                                                     q.Ha == HA.Right ? q.X : q.X + tw, q.Va == VA.Top ? q.Y : q.Y + th);
                var pick = cands.FirstOrDefault(q => !full.Any(o => o.Overlaps(TB(q), 0.3)), cands[0]);
                d.Add(new Text(new P2(pick.X, pick.Y), th, h.Tag, Layers.PlanBeamEdge, pick.Ha, pick.Va) { Note = $"{PlanNotes.Head}|{c.Id}" });
                full.Add(TB(pick)); occupied.Add(TB(pick));
            }
        }

        // ---- 6c. emrat e kullave mbi katin e përbashkët, pranë gjurmës së secilës ----
        if (over1)
        {
            var full = new List<Box>(occupied); foreach (var it in d.Items.Where(x => x is Text or Dim)) { var bx = Box.Empty; it.Extend(ref bx); full.Add(bx); }
            foreach (var t in fl.Over)
            {
                int n0 = d.Items.Count;
                double th = 2.8 * Z(PlanNotes.Tower), w = TextMetrics.Width(t.Name, th, true) + 1, h = th + 0.6; var b = BoxOf(Ms(t.Zone));
                var cands = new[] { b.MaxY - h, b.MaxY + h, b.MinY + h, b.MinY - h }.SelectMany(y => new[] { 0.5, 0.35, 0.65, 0.2, 0.8, 0.08, 0.92 }.Select(u => new P2(b.MinX + w / 2 + 1 + (b.W - w - 2) * u, y)))
                                                                         .Concat(Enumerable.Range(1, 9).Select(i => new P2(b.Center.X, b.MinY + b.H * i / 10))).ToArray();
                Place(d, cands, w, h, full, at => { d.Add(new Hatch(new List<P2> { at + new P2(-w / 2, -h / 2), at + new P2(w / 2, -h / 2), at + new P2(w / 2, h / 2), at + new P2(-w / 2, h / 2) }, Layers.PlanMask)); d.T(at, th, t.Name, Layers.PlanTower, HA.Center, VA.Middle, 0, true); });
                occupied.Add(full[^1]); Tag(n0, PlanNotes.Tower, t.Name);
            }
        }

        // ---- 6d. shifrat që bien ende mbi një shkrim tjetër ----
        if (!bare) Declash(d, 0);

        // ---- 7. zinxhirët e jashtëm, akset me kutitë stadium dhe titulli ----
        var ext = FloorBox(fl); if (fl.Part) { foreach (var g in gx) ext.Add(new P2(g.X, ext.MinY)); foreach (var g in gy) ext.Add(new P2(ext.MinX, g.Y)); }
        // zinxhiri i parë 2 m larg objektit (Urimi), pastaj çdo 6 mm; asnjëherë mbi etiketat
        var inner = d.Extents;
        var obj = new Box(ext.MinX * k, ext.MinY * k, ext.MaxX * k, ext.MaxY * k);
        double off0 = fl.Part ? 15 : r.PlanDimOffset * k;
        const double o1 = 2, step = 6;   // o1: vijat ndihmëse 2 mm para vijës së kuotës
        double e0 = off0 - o1, e1 = compact ? 4 : e0;   // e1: anët pa zinxhirë (djathtas dhe poshtë te fletët e armimit)
        var cb = new Box(Math.Min(obj.MinX - e0, inner.MinX - 1), Math.Min(obj.MinY - e1, inner.MinY - 1),
                         Math.Max(obj.MaxX + e1, inner.MaxX + 1), Math.Max(obj.MaxY + e0, inner.MaxY + 1));
        if (ax is not null)
        {
            cb = obj.Inflate(1); cb.Add(inner.Inflate(1));
            foreach (var bx in AxisRoom(ax, fl, k, r)) cb.Add(bx);
        }
        // akset dhe kutitë: korniza e përbashkët e të gjitha kateve (kur jepet), që planet të bien njëri mbi tjetrin
        var gb = cb;
        if (frame is not null) gb.Add(frame.Cb);
        // lart / poshtë: faqet e kolonave të rreshtit të jashtëm, akset, gjithsej
        double od = MinText * Z(PlanNotes.Outer);
        int chains0 = d.Items.Count;
        void Out(List<P2> pts, double off, bool horiz, string side, string what)
        {
            if (!On(PlanNotes.Outer)) return;
            int n0 = d.Items.Count;
            Chain(d, pts, off, sc, horiz, od);
            Tag(n0, PlanNotes.Outer, $"{lev}|{side}|{what}");
        }
        if (fl.Part && ax is null)
        {
            // pllaka më vete: qendrat e pilotave, pastaj aksi–faqe–faqe; gjithsej vetëm kur aksi kalon nëpër të
            var own0 = FloorBox(fl);
            void Rows(double lo, double hi, IEnumerable<double> piles, IEnumerable<double> at, Func<double, P2> pt, double sgn, bool hor, string side)
            {
                int row = 0; var pm = Merge(piles.Append(lo).Append(hi), 5); var am = Merge(at.Append(lo).Append(hi), 5);
                if (pm.Count > 2) Out(pm.Select(pt).ToList(), sgn * (o1 + step * row++), hor, side, "pilotat");
                Out(am.Select(pt).ToList(), sgn * (o1 + step * row++), hor, side, "akset");
                if (am.Any(v => v > lo + 5 && v < hi - 5)) Out(new List<P2> { pt(lo), pt(hi) }, sgn * (o1 + step * row), hor, side, "gjithsej");
            }
            Rows(own0.MinX, own0.MaxX, fl.Piles.Select(q => q.C.X), gx.Select(g => g.X), v => new P2(v * k, cb.MaxY), 1, true, "lart");
            Rows(own0.MinY, own0.MaxY, fl.Piles.Select(q => q.C.Y), gy.Select(g => g.Y), v => new P2(cb.MinX, v * k), 1, false, "majtas");
        }
        foreach (var top in ax is not null || fl.Part ? Array.Empty<bool>() : compact ? new[] { true } : new[] { true, false })
        {
            double edgeY = top ? cb.MaxY : cb.MinY, sgn = top ? 1 : -1;
            var outer = top ? gy.Select(g => g.Y).DefaultIfEmpty(ext.MaxY).Max() : gy.Select(g => g.Y).DefaultIfEmpty(ext.MinY).Min();
            var faces = new List<double> { ext.MinX, ext.MaxX };
            foreach (var c in fl.Cuts)
            {
                var bb = Geo.BoundsOf(c.Poly);
                if (bb.MinY - 800 <= outer && bb.MaxY + 800 >= outer) { faces.Add(bb.MinX); faces.Add(bb.MaxX); }
            }
            var axes = new List<double> { ext.MinX, ext.MaxX }; axes.AddRange(gx.Select(g => g.X));
            int row = 0;
            var fm = Merge(faces, 5);
            // pa akse vertikale (plan organik): vetëm gjithsej; këndet dhe rrezet i japin tufat
            if (gx.Count > 0 && fm.Count > 2) Out(fm.Select(v => new P2(v * k, edgeY)).ToList(), sgn * (o1 + step * row++), true, top ? "lart" : "poshtë", "faqet");
            if (gx.Count > 0) Out(Merge(axes, 5).Select(v => new P2(v * k, edgeY)).ToList(), sgn * (o1 + step * row++), true, top ? "lart" : "poshtë", "akset");
            Out(new List<P2> { new(ext.MinX * k, edgeY), new(ext.MaxX * k, edgeY) }, sgn * (o1 + step * row), true, top ? "lart" : "poshtë", "gjithsej");
        }
        foreach (var left in ax is not null || fl.Part ? Array.Empty<bool>() : compact ? new[] { true } : new[] { true, false })
        {
            double edgeX = left ? cb.MinX : cb.MaxX, sgn = left ? 1 : -1;
            var outer = left ? gx.Select(g => g.X).DefaultIfEmpty(ext.MinX).Min() : gx.Select(g => g.X).DefaultIfEmpty(ext.MaxX).Max();
            var faces = new List<double> { ext.MinY, ext.MaxY };
            foreach (var c in fl.Cuts)
            {
                var bb = Geo.BoundsOf(c.Poly);
                if (bb.MinX - 800 <= outer && bb.MaxX + 800 >= outer) { faces.Add(bb.MinY); faces.Add(bb.MaxY); }
            }
            var axes = new List<double> { ext.MinY, ext.MaxY }; axes.AddRange(gy.Select(g => g.Y));
            int row = 0;
            var fm = Merge(faces, 5);
            if (gy.Count > 0 && fm.Count > 2) Out(fm.Select(v => new P2(edgeX, v * k)).ToList(), sgn * (o1 + step * row++), false, left ? "majtas" : "djathtas", "faqet");
            if (gy.Count > 0) Out(Merge(axes, 5).Select(v => new P2(edgeX, v * k)).ToList(), sgn * (o1 + step * row++), false, left ? "majtas" : "djathtas", "akset");
            Out(new List<P2> { new(edgeX, ext.MinY * k), new(edgeX, ext.MaxY * k) }, sgn * (o1 + step * row), false, left ? "majtas" : "djathtas", "gjithsej");
        }
        if (ax is not null)
            foreach (var s in ax.Sides)
            {
                // zinxhiri i çdo ane, paralel me drejtimin që mat: faqet, akset, gjithsej (vetëm elementet e kësaj rrjete)
                var (lo, hi) = PlanAxes.Range(s, new[] { fl });
                var shown = s.Axes.Where(a => grids.Contains(a.G)).Select(a => a.At).ToList();
                if (shown.Count == 0) continue;
                var fcs = new List<double> { lo, hi }; foreach (var (a, b) in PlanAxes.Faces(s, new[] { fl })) { fcs.Add(a); fcs.Add(b); }
                double at = s.Edge * k + e0, sgn = s.M.Perp.Dot(s.N) > 0 ? 1 : -1;
                List<P2> Pts(IEnumerable<double> v) => v.Select(q => s.M * (q * k) + s.N * at).ToList();
                string nm = PlanAxes.NameOf(s); int row = 0;
                var fm = Merge(fcs, 5); var am = Merge(shown.Append(lo).Append(hi), 5);
                if (fm.Count > 2) OutAny(Pts(fm), sgn * (o1 + step * row++), nm, "faqet");
                OutAny(Pts(am), sgn * (o1 + step * row++), nm, "akset");
                if (am.Count > 2) OutAny(Pts(new[] { am[0], am[^1] }), sgn * (o1 + step * row), nm, "gjithsej");
            }
        // objekti më i vogël se rrjeta e akseve: zinxhiri sipër kalon mbi atë anash; teksti që bie mbi tjetrin zhvendoset përgjatë vijës së vet
        for (int i = chains0; i < d.Items.Count; i++)
        {
            if (d.Items[i] is not Dim q || q.Shift != 0 || q.Lift != 0) continue;
            bool Clash(Dim x) => d.Items.Skip(chains0).Where(y => y != d.Items[i]).OfType<Dim>().Any(y => Math.Abs((y.B - y.A).Unit.Dot((x.B - x.A).Unit)) < 0.5 && y.TextBox.Overlaps(x.TextBox, 0));
            if (!Clash(q)) continue;
            double w = TextMetrics.Width(q.Value, q.TextH), room = ((q.B - q.A).Len - w) / 2 - 1;
            foreach (double sh in new[] { w, -w, 1.5 * w, -1.5 * w }) if (Math.Abs(sh) <= room && q with { Shift = sh } is var mv && !Clash(mv)) { d.Items[i] = mv; break; }
        }
        // shifra e zinxhirit nuk bie mbi vijën e një aksi (gjithsej e ka mesin shpesh mu te aksi): kalon te vendi më i afërt bosh mes dy akseve
        var lines = ax is null ? gx.Select(g => (P: new P2(g.X * k, 0), U: new P2(0, 1))).Concat(gy.Select(g => (P: new P2(0, g.Y * k), U: new P2(1, 0)))).ToList()
                               : ax.Sides.SelectMany(s => s.Axes.Where(a => grids.Contains(a.G)).Select(a => (P: s.M * (a.At * k), U: s.N))).ToList();
        for (int i = chains0; i < d.Items.Count; i++)
        {
            if (d.Items[i] is not Dim q || q.Lift != 0) continue;
            var u = (q.B - q.A).Unit; double len = (q.B - q.A).Len, half = TextMetrics.Width(q.Value, q.TextH) / 2 + 0.7, at = len / 2 + q.Shift;
            var cross = lines.Where(l => Math.Abs(u.Cross(l.U)) > 0.5).Select(l => (l.P - q.DA).Cross(l.U) / u.Cross(l.U)).Where(t => t > 0.5 && t < len - 0.5).OrderBy(t => t).ToList();
            if (!cross.Any(t => Math.Abs(t - at) < half)) continue;
            var ends = cross.Prepend(0).Append(len).ToList();
            foreach (double t in Enumerable.Range(1, ends.Count - 1).Where(j => ends[j] - ends[j - 1] >= 2 * half).Select(j => Math.Clamp(at, ends[j - 1] + half, ends[j] - half)).OrderBy(t => Math.Abs(t - at)))
            {
                var mv = q with { Shift = t - len / 2 };
                if (d.Items.Skip(chains0).Where((_, j) => j != i - chains0).OfType<Dim>().Any(y => y.TextBox.Overlaps(mv.TextBox, 0))) continue;
                d.Items[i] = mv; break;
            }
        }
        void OutAny(List<P2> pts, double off, string side, string what)
        {
            if (!On(PlanNotes.Outer)) return;
            int n0 = d.Items.Count;
            Chain(d, pts, off, sc, null, od);
            Tag(n0, PlanNotes.Outer, $"{lev}|{side}|{what}");
        }
        double ring = o1 + step * 2 + 4, ring1 = compact ? 2 : ring;   // distanca e kutive të akseve nga zinxhiri i parë (ring1: anët pa zinxhirë)
        var gridItems = new Drawing(); int rings0 = d.Items.Count;
        double bt = 2.6 * Z(PlanNotes.Axis), bh = Stadium.Height(bt);
        var bubbles = new List<Box>();
        var arcEnds = new List<(P2 At, double R, double W)>();   // skaji i parë i çdo aksi harkor: aty shkruhet rrezja
        var placed = new List<Box>();
        // vija e aksit dhe treguesit te skajet: vendi i programit, pastaj zgjatja dhe treguesit me dorë (AxisEdit); kthen kutinë e skajit g0
        P2 Axis(Grid g, P2 g0, P2 g1, bool h0, bool h1, double bw, double pad, bool first1 = true, P2? arc = null)
        {
            var u0 = (g1 - g0).Unit; string key = PlanNotes.AxisKey(g); bool flip = arc is null && (Math.Abs(u0.Y) >= Math.Abs(u0.X) ? u0.Y < 0 : u0.X < 0);
            var auto = new AxisMark(key, g.Name, flip ? g1 : g0, flip ? g0 : g1, arc, flip ? h1 : h0, flip ? h0 : h1, 0, 0, bw, bh, pad, sc); notes.Axes.TryGetValue(key, out var ed);
            var mk = auto; if (ed is not null) { var (qa, qb, da, db) = AxisMark.Slide(auto.A, auto.B, arc, ed.A * k, ed.B * k); mk = auto with { A = qa, B = qb, ExtA = da * sc, ExtB = db * sc }; }
            if (arc is null) gridItems.L(flip ? mk.B : mk.A, flip ? mk.A : mk.B, Layers.PlanGrid); else gridItems.Add(new PLine(ed is null ? ArcPts(g, 64).Select(M).ToList() : mk.Pts(), false, Layers.PlanGrid));
            bool Put(bool b)
            {
                bool? hand = b ? ed?.HeadB : ed?.HeadA; if (hand == false || hand is null && !auto.Head(b)) return false;
                // akset që takohen (tufë radiale): kutia vetëm në anën e lirë
                var at0 = auto.BoxOf(b); bool free = !placed.Any(o => o.Overlaps(at0, 0.5)); if (free) placed.Add(at0); if (hand is null && !free && Math.Abs(mk.Ext(b)) < 0.5) return false;
                bubbles.Add(mk.BoxOf(b)); if (On(PlanNotes.Axis)) Stadium.Draw(d, mk.Bubble(b), g.Name, bt, Layers.Text, 0, true, bw); return true;
            }
            bool one = flip ? !first1 : first1; bool x0 = Put(one), x1 = Put(!one); d.Axes.Add(mk with { HeadA = one ? x1 : x0, HeadB = one ? x0 : x1 }); return mk.Bubble(flip);
        }
        var ringBox = new Box(gb.MinX - ring, gb.MinY - ring1, gb.MaxX + ring1, gb.MaxY + ring);
        foreach (var g in grids.OrderBy(g => g.C is null ? 0 : 1))
        {
            var a = M(g.A); var b = M(g.B);
            bool vert = g.C is null && Math.Abs(g.B.X - g.A.X) < 1, hor = g.C is null && Math.Abs(g.B.Y - g.A.Y) < 1;
            double bw = Math.Max(Stadium.Width(g.Name, bt, true), bh * 1.6);
            if (ax?.Of(g) is { } al)
            {
                Axis(g, M(al.A), M(al.B), al.AtA, al.AtB, bw, 0.5);
            }
            else if (vert)
            {
                double y0 = gb.MinY - ring1, y1 = gb.MaxY + ring;
                Axis(g, new P2(a.X, y0), new P2(a.X, y1), true, true, bw, 0);
            }
            else if (hor)
            {
                double x0 = gb.MinX - ring, x1 = gb.MaxX + ring1;
                Axis(g, new P2(x0, a.Y), new P2(x1, a.Y), true, true, bw, 0, false);
            }
            else if (g.C is { } gc)
            {
                // aksi harkor: harku me kutitë në skaje (sipas tangjentes) dhe rrezja "R=8.00" në mes
                var b0 = Axis(g, a, b, true, true, bw, 1.6, false, M(gc));
                arcEnds.Add((b0, (g.A - gc).Len, bw));
            }
            else
            {
                // aksi i pjerrët: skaji jashtë kutisë së përmbajtjes shtrihet deri te kutia e akseve; ai brenda mbetet (tufë radiale)
                var u = (b - a).Unit;
                P2 End(P2 q, P2 dir)
                {
                    if (q.X >= gb.MinX && q.X <= gb.MaxX && q.Y >= gb.MinY && q.Y <= gb.MaxY) return q;
                    var hits = BoxHits(a, b, ringBox);
                    return hits.Count < 2 ? q : (dir.Dot(u) > 0 ? hits[1] : hits[0]);
                }
                var g0 = End(a, u * -1); var g1 = End(b, u);
                Axis(g, g0, g1, true, true, bw, 0.5);
            }
        }
        occupied.AddRange(bubbles);
        // pamja e prerë i vë vetë akset, zinxhirët e tyre dhe titullin rreth kutisë
        if (window is not null) { d.Items.RemoveRange(rings0, d.Items.Count - rings0); d.Items.RemoveAll(x => x.Note is { } n && PlanNotes.ClassOf(n) == PlanNotes.Outer); }
        // tufat radiale: qendra O, këndet ndërmjet akseve (grade), zinxhiri sipas rrezes 2 m larg, kuotat e skajit të lirë
        if (On(PlanNotes.Radial))
        {
            int n0 = d.Items.Count;
            Fans(d, p, fl, sc, r, occupied);
            // skajet harkore të soletave: "R=7.00" me shigjetë drejt qendrës
            // muri me hark poshtë skajit: shigjeta e kalon, ndaj brezi dhe kutia e tij nuk e pengojnë etiketën e rrezes
            var bands = fl.Cuts.Select(c => Ms(c.Poly)).Where(l => Strip(l) is not null).SelectMany(Boxes).Concat(arcs).ToHashSet(); ArcEdges(d, p, fl, sc, occupied, bands);
            for (int i = n0; i < d.Items.Count; i++)
                d.Items[i] = d.Items[i] switch { Text t => t with { H = t.H * Z(PlanNotes.Radial), Note = $"{PlanNotes.Radial}|{lev}|{i - n0}" }, Dim m => m with { TextH = m.TextH * Z(PlanNotes.Radial), Note = $"{PlanNotes.Radial}|{lev}|{i - n0}" }, var x => x };
        }
        // rrezja e aksit harkor nën kutinë e skajit të parë (jashtë ndërtesës); kur aty kalon zinxhiri i kuotave, anash ose mbi kutinë
        foreach (var (b0, rad, bw) in window is null ? arcEnds : new())
        {
            string rt = $"R={Num.Level(rad).TrimStart('+')}"; double rw = TextMetrics.Width(rt, MinText, true);
            var words = d.Items.OfType<Dim>().Select(q => q.TextBox).Concat(d.Items.OfType<Text>().Select(q => { var b = Box.Empty; q.Extend(ref b); return b; })).ToList();
            words.AddRange(d.Items.OfType<Dim>().Where(q => Math.Abs((q.DB - q.DA).X) < 0.01 || Math.Abs((q.DB - q.DA).Y) < 0.01).Select(q => Geo.BoundsOf(new[] { q.DA, q.DB }).Inflate(0.3)));
            var spots = new (P2 At, HA H, VA V)[] { (new(0, -bh / 2 - 0.8), HA.Center, VA.Top), (new(bw / 2 + 0.8, 0), HA.Left, VA.Middle), (new(-bw / 2 - 0.8, 0), HA.Right, VA.Middle), (new(0, bh / 2 + 0.8), HA.Center, VA.Bottom) };
            Box Zone((P2 At, HA H, VA V) q)
            {
                double x = b0.X + q.At.X - (q.H == HA.Left ? 0 : q.H == HA.Center ? rw / 2 : rw), y = b0.Y + q.At.Y - (q.V == VA.Bottom ? 0 : q.V == VA.Middle ? MinText / 2 : MinText);
                return new Box(x, y, x + rw, y + MinText);
            }
            var spot = spots.FirstOrDefault(q => !words.Any(o => o.Overlaps(Zone(q), 0)), spots[0]);
            d.T(b0 + spot.At, MinText, rt, Layers.Text, spot.H, spot.V, 0, true);
        }
        if (window is null) d.Items.InsertRange(gridAt, gridItems.Items);
        var all = d.Extents; if (window is not null) d.Items.Insert(gridAt, new Line(default, default, GridMark));
        // titulli: mbi rreshtin e kutive të kornizës, në të njëjtën lartësi për çdo kat
        double row0 = ax is not null ? gb.MaxY : gb.MaxY + ring + bh;
        own = new Frame(cb, Math.Max(0, all.MaxY - row0), compact, crop) { Axes = axAll };
        // (me kornizë: tejkalimi më i madh i të gjitha kateve, i matur te kutitë e tyre, pra i njëjti për çdo kat)
        double tx = (gb.MinX + gb.MaxX) / 2, ty = frame is null ? all.MaxY + 5 : Math.Max(row0 + frame.Over, all.MaxY) + 5;
        if (On(PlanNotes.Title) && window is null)
        {
            int n0 = d.Items.Count; TitleCentered(d, new P2(tx, ty), title ?? ViewTitle(fl), $"SH. 1:{sc}", crop && bare ? Math.Max(120, all.W) : double.MaxValue);
            Tag(n0, PlanNotes.Title, lev, null, true, new P2(tx, ty + 4.2));
        }
        notes.Apply(d, sc); notes.DrawDims(d, p, fl, sc); notes.DrawTexts(d, p, fl.Levels, sc);
        // vijat e vizatuara me dorë që kërkohen te fleta: brenda pamjes, që të mos e zmadhojnë
        foreach (var l in notes.Lines.Where(l => l.Print && fl.Levels.Any(l.On)))
        {
            var q = l.Pts().Select(v => v * k).ToList(); if (l.Ring && q.Count > 2) q.Add(q[0]);
            foreach (var run in Clip(q, all)) d.Add(new PLine(run, false, l.Dash ? Layers.PlanLineDash : Layers.PlanLine));
        }
        if (window is { } view) return Cut(d, new Box(view.MinX * k, view.MinY * k, view.MaxX * k, view.MaxY * k), d.Axes, notes, lev, title ?? ViewTitle(fl), sc, edge);
        return d;
    }

    /// <summary>Pjesët e një vije brenda një kutie.</summary>
    static List<List<P2>> Clip(IReadOnlyList<P2> p, Box b)
    {
        var res = new List<List<P2>>();
        for (int i = 1; i < p.Count; i++)
        {
            P2 a = p[i - 1], v = p[i] - a; double t0 = 0, t1 = 1; bool on = true;
            foreach (var (d, lo, hi) in new[] { (v.X, b.MinX - a.X, b.MaxX - a.X), (v.Y, b.MinY - a.Y, b.MaxY - a.Y) })
            {
                if (Math.Abs(d) < 1e-9) { if (lo > 0 || hi < 0) on = false; continue; }
                t0 = Math.Max(t0, Math.Min(lo / d, hi / d)); t1 = Math.Min(t1, Math.Max(lo / d, hi / d));
            }
            if (!on || t0 >= t1) continue; var (s, e) = (a + v * t0, a + v * t1);
            if (res.Count > 0 && (res[^1][^1] - s).Len < 1e-6) res[^1].Add(e); else res.Add(new() { s, e });
        }
        return res;
    }

    /// <summary>Vendi (mm letre) i zinxhirëve dhe rrathëve të akseve kur ka dy rrjeta: etiketat nuk bien aty.</summary>
    static List<Box> AxisRoom(PlanAxes.Layout ax, Floor fl, double k, Urim r)
    {
        var res = new List<Box>(); double off = r.PlanDimOffset * k, bh = Stadium.Height(2.6);
        foreach (var s in ax.Sides)
        {
            var (lo, hi) = PlanAxes.Range(s, new[] { fl });
            for (int i = 0; i < 3; i++) res.AddRange(SegBoxes(s.M * (lo * k) + s.N * (s.Edge * k + off + 6 * i), s.M * (hi * k) + s.N * (s.Edge * k + off + 6 * i), 2.6));
        }
        foreach (var l in ax.Lines)
        {
            var u = (l.B - l.A).Unit; double bw = Math.Max(Stadium.Width(l.G.Name, 2.6, true), bh * 1.6), ext = Math.Abs(u.X) * bw / 2 + Math.Abs(u.Y) * bh / 2 + 0.5;
            foreach (var (on, q) in new[] { (l.AtA, l.A * k - u * ext), (l.AtB, l.B * k + u * ext) }) if (on) res.Add(new Box(q.X - bw / 2, q.Y - bh / 2, q.X + bw / 2, q.Y + bh / 2));
        }
        return res;
    }

    /// <summary>Kutia e katit në plan (mm): soletat, elementet e prera dhe trarët.</summary>
    public static Box FloorBox(Floor fl)
    {
        var ext = Box.Empty;
        foreach (var s in fl.Slabs) foreach (var q in s.Outer) ext.Add(q);
        foreach (var c in fl.Cuts) foreach (var q in c.Poly) ext.Add(q);
        foreach (var b in fl.Beams) foreach (var q in b.Poly) ext.Add(q);
        foreach (var q in fl.Site) ext.Add(q);
        return ext;
    }

    static string SlabH(SlabEl s) => $"h={Num.Cm(s.H)}";

    /// <summary>Pikat e aksit harkor nga A te B (kundër orës rreth C).</summary>
    public static List<P2> ArcPts(Grid g, int n)
    {
        var c = g.C!.Value; double R = (g.A - c).Len;
        double a0 = Math.Atan2(g.A.Y - c.Y, g.A.X - c.X), a1 = Math.Atan2(g.B.Y - c.Y, g.B.X - c.X);
        if (a1 <= a0) a1 += 2 * Math.PI;
        return Enumerable.Range(0, n + 1).Select(i => c + new P2(Math.Cos(a0 + (a1 - a0) * i / n), Math.Sin(a0 + (a1 - a0) * i / n)) * R).ToList();
    }

    /// <summary>Tufë akse radiale: qendra dhe akset (drejtimi nga qendra), të renditura sipas këndit.</summary>
    public sealed record Fan(P2 O, List<(Grid G, P2 Dir, double Near, double Far)> Grids);

    /// <summary>Tufat: ≥ 3 akse të drejta, jo paralele, që priten në të njëjtën pikë (±50 mm).</summary>
    public static List<Fan> Fans(VkProject p)
    {
        var lines = p.Grids.Where(g => g.C is null && (g.B - g.A).Len > 1).ToList();
        var pts = new List<(P2 X, Grid A, Grid B)>();
        for (int i = 0; i < lines.Count; i++)
            for (int j = i + 1; j < lines.Count; j++)
            {
                var a = lines[i]; var b = lines[j];
                var ua = (a.B - a.A).Unit; var ub = (b.B - b.A).Unit;
                double den = ua.Cross(ub);
                if (Math.Abs(den) < 0.05) continue;
                double t = (b.A - a.A).Cross(ub) / den;
                pts.Add((a.A + ua * t, a, b));
            }
        var res = new List<Fan>();
        var used = new HashSet<Grid>();
        // dy rrjeta që takohen rastësisht në një nyje nuk janë tufë: çdo aks ka paralelët e vet
        var fam = PlanAxes.Families(p.Grids);
        foreach (var (x, _, _) in pts)
        {
            var near = pts.Where(q => (q.X - x).Len < 50).ToList();
            var gs = near.SelectMany(q => new[] { q.A, q.B }).Distinct().Where(g => !used.Contains(g)).ToList();
            if (gs.Count < 3 || gs.All(g => fam.Any(f => f.Has(g)))) continue;
            var o = new P2(near.Average(q => q.X.X), near.Average(q => q.X.Y));
            var items = gs.Select(g =>
            {
                var far = (g.A - o).Len > (g.B - o).Len ? g.A : g.B; var nr = far == g.A ? g.B : g.A;
                return (G: g, Dir: (far - o).Unit, Near: (nr - o).Dot((far - o).Unit), Far: (far - o).Len);
            }).OrderBy(q => Math.Atan2(q.Dir.Y, q.Dir.X)).ToList();
            // renditja kundër orës duke nisur pas boshllëkut më të madh
            int start = 0; double gap = -1;
            for (int i = 0; i < items.Count; i++)
            {
                double a0 = Math.Atan2(items[i].Dir.Y, items[i].Dir.X), a1 = Math.Atan2(items[(i + 1) % items.Count].Dir.Y, items[(i + 1) % items.Count].Dir.X);
                double gg = a1 - a0; if (gg <= 0) gg += 2 * Math.PI;
                if (gg > gap) { gap = gg; start = (i + 1) % items.Count; }
            }
            items = items.Skip(start).Concat(items.Take(start)).ToList();
            foreach (var g in gs) used.Add(g);
            res.Add(new Fan(o, items));
        }
        return res;
    }

    /// <summary>Kuti të vogla (rreth 5 mm) përgjatë një segmenti, me gjysmëgjerësi <paramref name="w"/>: zënia e një vije të pjerrët.</summary>
    internal static IEnumerable<Box> SegBoxes(P2 a, P2 b, double w)
    {
        int n = Math.Max(1, (int)Math.Ceiling((b - a).Len / 5));
        for (int i = 0; i < n; i++)
            yield return Geo.BoundsOf(new[] { a + (b - a) * ((double)i / n), a + (b - a) * ((double)(i + 1) / n) }).Inflate(w);
    }

    static double Deg(P2 a, P2 b) { double v = Math.Atan2(a.Cross(b), a.Dot(b)) * 180 / Math.PI; return v < 0 ? v + 360 : v; }

    static string DegTxt(double v) => Math.Abs(v - Math.Round(v)) < 0.05 ? $"{Math.Round(v):0}°" : $"{v:0.##}°";

    /// <summary>Hark me tekst këndi (vijë kuote): nga drejtimi d0 te d1 kundër orës, rreze rr (mm letre).</summary>
    static void AngleArc(Drawing d, P2 o, P2 d0, P2 d1, double rr, string text, List<Box> occupied)
    {
        double a0 = Math.Atan2(d0.Y, d0.X), sweep = Deg(d0, d1) * Math.PI / 180;
        int n = Math.Max(6, (int)(sweep * 24));
        var pts = Enumerable.Range(0, n + 1).Select(i => o + new P2(Math.Cos(a0 + sweep * i / n), Math.Sin(a0 + sweep * i / n)) * rr).ToList();
        d.Add(new PLine(pts, false, Layers.Dim));
        foreach (var (q, dir) in new[] { (pts[0], d0), (pts[^1], d1) })
        {
            // vizë e pjerrët si te kuotat e tjera
            var t = dir.Perp; var tk = (dir + t).Unit * 0.9;
            d.L(q - tk, q + tk, Layers.Dim);
        }
        double am = a0 + sweep / 2; var um = new P2(Math.Cos(am), Math.Sin(am));
        double rot = am - Math.PI / 2;
        if (rot > Math.PI / 2 + 1e-6 || rot <= -Math.PI / 2 + 1e-6) rot += Math.PI;
        var tx = d.T(o + um * (rr + 0.6), MinText, text, Layers.Dim, HA.Center, VA.Bottom, rot);
        var b = Box.Empty; tx.Extend(ref b); occupied.Add(b);
    }

    /// <summary>
    /// Tufat radiale në plan: qendra O (kryq + rreth), vija ndihmëse nga O te akset, këndi ndërmjet çdo dy akseve dhe gjithsej
    /// (grade), këndi i aksit të parë me horizontalen; zinxhiri sipas rrezes në akset anësore (O, akset harkore, skajet e
    /// soletës) 2 m larg; dhe kuota e skajit të lirë (konsola) nga aksi harkor i fundit në çdo aks radial.
    /// </summary>
    static void Fans(Drawing d, VkProject p, Floor fl, int sc, Urim r, List<Box> occupied)
    {
        double k = 1.0 / sc;
        var outers = fl.Slabs.Where(s => !s.Off && s.Kind is not (SlabKind.Ramp or SlabKind.Pool or SlabKind.Pit)).ToList();
        foreach (var fan in Fans(p))
        {
            var o = fan.O * k;
            double near = fan.Grids.Min(g => g.Near) * k;
            // qendra O
            d.L(o + new P2(-2.5, 0), o + new P2(2.5, 0), Layers.Text); d.L(o + new P2(0, -2.5), o + new P2(0, 2.5), Layers.Text);
            d.Add(new Circle(o, 1.0, Layers.Text));
            d.T(o + new P2(-1.6, 1.6), 2.6, "O", Layers.Text, HA.Right, VA.Bottom, 0, true);
            foreach (var g in fan.Grids) if (g.Near * k > 1) d.L(o, o + g.Dir * (g.Near * k), Layers.Thin);
            // këndet
            double rr = Math.Clamp(near * 0.55, 9, 28);
            for (int i = 1; i < fan.Grids.Count; i++)
                AngleArc(d, o, fan.Grids[i - 1].Dir, fan.Grids[i].Dir, rr, DegTxt(Deg(fan.Grids[i - 1].Dir, fan.Grids[i].Dir)), occupied);
            if (fan.Grids.Count > 2)
                AngleArc(d, o, fan.Grids[0].Dir, fan.Grids[^1].Dir, rr + 5, DegTxt(Deg(fan.Grids[0].Dir, fan.Grids[^1].Dir)), occupied);
            var d0 = fan.Grids[0].Dir;
            if (Math.Abs(d0.X) > 1e-5 && Math.Abs(d0.Y) > 1e-5)
            {
                // këndi i aksit të parë me horizontalen
                var hx = new P2(d0.X >= 0 ? 1 : -1, 0);
                d.L(o, o + hx * (rr + 4), Layers.Thin);
                var (a, b) = Deg(hx, d0) <= 180 ? (hx, d0) : (d0, hx);
                AngleArc(d, o, a, b, rr - 4, DegTxt(Deg(a, b)), occupied);
            }
            // zinxhiri sipas rrezes në aksin e parë dhe të fundit, 2 m larg nga ana e jashtme
            foreach (var (g, side) in new[] { (fan.Grids[0], -1.0), (fan.Grids[^1], 1.0) })
            {
                var vals = new List<double> { 0 };
                foreach (var ag in p.Grids.Where(x => x.C is { } c && (c - fan.O).Len < 50)) vals.Add((ag.A - ag.C!.Value).Len);
                foreach (var s in outers)
                    foreach (var poly in s.Holes.Prepend(s.Outer))
                        foreach (var q in RayAll(poly, fan.O, g.Dir)) vals.Add((q - fan.O).Len);
                vals = Merge(vals.Where(v => v >= 0 && v <= g.Far + 5000), 20);
                if (vals.Count < 3) continue;
                var pts = vals.Select(v => o + g.Dir * (v * k)).ToList();
                Chain(d, pts, side * r.PlanDimOffset * k, sc, null, MinText);
                // vija e kuotës është e pjerrët: kuti të vogla përgjatë saj (jo kutia e madhe që do zinte gjithë këndin)
                var sh = g.Dir.Perp * (side * r.PlanDimOffset * k);
                occupied.AddRange(SegBoxes(pts[0] + sh, pts[^1] + sh, 3));
            }
            // konsola në çdo aks radial: nga aksi harkor më i jashtëm te skaji i soletës
            var arcs = p.Grids.Where(x => x.C is { } c && (c - fan.O).Len < 50).Select(x => (x.A - x.C!.Value).Len).ToList();
            if (arcs.Count == 0) continue;
            double rg = arcs.Max();
            foreach (var g in fan.Grids)
            {
                var hits = outers.SelectMany(s => RayAll(s.Outer, fan.O, g.Dir)).Select(q => (q - fan.O).Len).Where(v => v > rg + 100).ToList();
                if (hits.Count == 0) continue;
                double re = hits.Max();
                var a = o + g.Dir * (rg * k); var b = o + g.Dir * (re * k);
                // pranë aksit, në anën ku teksti nuk bie mbi kuotat e kolonës
                var dm = new[] { 1.5, -1.5, 4.5, -4.5, 7 }.Select(q => new Dim(a, b, q, sc, Layers.Dim, Num.Cm5(re - rg)) { Shift = (re - rg) * k < 5 ? 4 : 0 })
                    .MinBy(q => occupied.Count(z => z.Overlaps(q.TextBox, 0.2)))!;
                d.Add(dm); occupied.Add(dm.TextBox);
            }
        }
    }

    /// <summary>Skajet harkore të soletave (≥ 5 pika në një rreth): "R=7.00" me shigjetë drejt qendrës; "(O)" kur qendra është e tufës.</summary>
    /// <param name="bands">Brezat e mureve me hark: e pengojnë vetëm rrezen e hapjes (vaska e rrumbullakët shkruhet një herë, te konturi i jashtëm).</param>
    static void ArcEdges(Drawing d, VkProject p, Floor fl, int sc, List<Box> occupied, HashSet<Box> bands)
    {
        double k = 1.0 / sc;
        var fanCs = Fans(p).Select(f => f.O).ToList();
        var done = new List<(P2 C, double R)>();
        // te hapja e shkallës rrezja nuk pritet nga konturet e krahëve dhe të sheshpushimit
        var lines = fl.Stairs.SelectMany(t => t.Poly.Select((q, i) => (A: q * k, B: t.Poly[(i + 1) % t.Poly.Count] * k))).ToList();
        // kur s'ka vend krejt të lirë, rrezja bie më mirë mbi vija sesa mbi shifra e emra
        var words = d.Items.OfType<Dim>().Select(q => q.TextBox).Concat(d.Items.OfType<Text>().Select(q => { var b = Box.Empty; q.Extend(ref b); return b; })).ToList();
        bool Cross(Box b) => lines.Any(e => new P2[] { new(b.MinX, b.MinY), new(b.MaxX, b.MinY), new(b.MaxX, b.MaxY), new(b.MinX, b.MaxY) } is var c && Enumerable.Range(0, 4).Any(i => Geo.Intersect(e.A, e.B, c[i], c[(i + 1) % 4], out _)));
        foreach (var s in fl.Slabs.Where(s => s.Kind != SlabKind.Ramp))
            foreach (var (poly, hole) in s.Holes.Select(h => (h, true)).Prepend((s.Outer, false)))
            {
                int n = poly.Count;
                if (n < 5) continue;
                (P2 C, double R)? Circ(int i) => Thru(poly[(i - 1 + n) % n], poly[i], poly[(i + 1) % n]);
                static (P2 C, double R)? Thru(P2 a, P2 b, P2 c)
                {
                    double den = 2 * ((b - a).Cross(c - a));
                    if (Math.Abs(den) < 1e-6) return null;
                    double A2 = (b - a).Dot(b - a), C2 = (c - a).Dot(c - a);
                    var cen = a + new P2((c - a).Y * A2 - (b - a).Y * C2, (b - a).X * C2 - (c - a).X * A2) * (1 / den);
                    return (cen, (cen - b).Len);
                }
                int i0 = 0, first = done.Count;
                // rrethi i plotë (pishina, soleta e rrumbullakët): një rreze e vetme, nga mesatarja e të gjitha pikave
                (P2 C, double R)? whole = null;
                if (n >= 12) { var g = new P2(poly.Average(q => q.X), poly.Average(q => q.Y)); double lo = poly.Min(q => (q - g).Len), hi = poly.Max(q => (q - g).Len); if (hi - lo < 3) whole = (g, (lo + hi) / 2); }
                while (i0 < n)
                {
                    var c0 = whole ?? Circ(i0);
                    if (c0 is null || c0.Value.R < 1000 || c0.Value.R > 200000) { i0++; continue; }
                    // pikat ruhen me 0.1 mm: te harqet e vogla (hapja e shkallës) rrezja nga tri pika lëviz disa mm
                    double chord = (poly[(i0 + 1) % n] - poly[i0]).Len, tolR = c0.Value.R * Math.Clamp(0.3 * c0.Value.R / Math.Max(1, chord * chord), 0.003, 0.03);
                    int j = whole is null ? i0 + 1 : n;
                    while (j < n && Circ(j) is { } cj && (cj.C - c0.Value.C).Len < tolR && Math.Abs(cj.R - c0.Value.R) < tolR) j++;
                    // rrezja e shkruar matet nga pika të largëta të harkut: nga tri pika fqinje rrumbullakimi 0.1 mm e nxjerr 2.27 në vend të 2.25
                    int st = whole is null ? (j - i0 + 1) / 3 : 0; if (st >= 1 && Thru(poly[(i0 - 1 + n) % n], poly[(i0 - 1 + st + n) % n], poly[(i0 - 1 + 2 * st + n) % n]) is { } far && Math.Abs(far.R - c0.Value.R) < tolR && (far.C - c0.Value.C).Len < 2 * tolR) c0 = far;
                    // hark i vërtetë: ≥ 6 pika në të njëjtin rreth dhe ≥ 10° (vala e lirë nuk është hark)
                    double sweep = j - i0 >= 2 ? Math.Abs(Deg(poly[(i0 - 1 + n) % n] - c0.Value.C, poly[Math.Min(j, n - 1) % n] - c0.Value.C)) : 0;
                    if (sweep > 180) sweep = 360 - sweep;
                    if (whole is not null) sweep = 360;
                    if (j - i0 >= 5 && sweep >= 15 && !done.Any(q => (q.C - c0.Value.C).Len < 50 && Math.Abs(q.R - c0.Value.R) < 20) && !(hole && done.Skip(first).Any(q => Math.Abs(q.R - c0.Value.R) < 20)))
                    {
                        done.Add(c0.Value);
                        var cc = c0.Value.C * k;
                        bool fromO = fanCs.Any(f => (f - c0.Value.C).Len < 100);
                        string t = $"R={Num.Level(c0.Value.R).TrimStart('+')}" + (fromO ? " (O)" : "");
                        double tw = TextMetrics.Width(t, MinText, true), hh = MinText / 2 + 0.3;
                        // pika e harkut ku etiketa nuk zë kutitë e akseve, kuotat apo etiketat e tjera (mesi, pastaj 1/3, 2/3, …)
                        P2 m = default, dir = default, tail = default; double least = double.MaxValue; bool clear = false;
                        var cands = from side in new[] { 1, -1 }
                                    from len in new[] { 7.0, 13, 3.5, 18 }
                                    from fr in new[] { 0.5, 0.4, 0.6, 0.3, 0.7, 0.2, 0.8, 0.1, 0.9 }
                                    select (side, len, fr);
                        foreach (var (side, len, fr) in cands)
                        {
                            var mq = poly[(i0 + (int)Math.Round((j - i0) * fr)) % n] * k;
                            var uq = (cc - mq).Unit;
                            bool ins = Geo.Inside(s.Outer, (mq + uq * 2) / k) && !s.Holes.Any(h => Geo.Inside(h, (mq + uq * 2) / k));
                            var dq = (ins ? uq * -1 : uq) * side;   // së pari nga ana pa soletë, pastaj mbi soletë
                            var tq = mq + dq * len; var at = tq + dq * 0.6;
                            var bx = dq.X >= 0 ? new Box(at.X, at.Y - hh, at.X + tw, at.Y + hh) : new Box(at.X - tw, at.Y - hh, at.X, at.Y + hh);
                            var lb = Geo.BoundsOf(new[] { mq, tq }).Inflate(0.3);
                            var hit = occupied.Where(o => (o.Overlaps(bx, 0.5) || o.Overlaps(lb, 0)) && (hole || !bands.Contains(o))).ToList();
                            bool free = hit.Count == 0 && !(hole && Cross(bx.Inflate(0.3)));
                            double Over(Box x) => hit.Sum(o => Math.Max(0, Math.Min(o.MaxX, x.MaxX) - Math.Max(o.MinX, x.MinX)) * Math.Max(0, Math.Min(o.MaxY, x.MaxY) - Math.Max(o.MinY, x.MinY)));
                            double cost = free ? -1 : Over(bx.Inflate(0.4)) + 0.2 * Over(lb) + 40 * words.Count(o => o.Overlaps(bx, 0));
                            if (cost < least - 0.05) { m = mq; dir = dq; tail = tq; least = cost; }
                            if (free) { clear = true; break; }
                        }
                        if (hole && !clear) { i0 = Math.Max(j, i0 + 1); continue; }     // hapja pa vend të lirë: rrezja lexohet te fleta e shkallës
                        d.L(m, tail, Layers.Text);
                        var tri = new List<P2> { m, m + dir * 1.6 + dir.Perp * 0.5, m + dir * 1.6 - dir.Perp * 0.5 };
                        d.Add(new Hatch(tri, Layers.Text)); d.Add(new PLine(tri, true, Layers.Text));
                        var tx = d.T(tail + dir * 0.6, MinText, t, Layers.Text, dir.X >= 0 ? HA.Left : HA.Right, VA.Middle, 0, true);
                        var b = Box.Empty; tx.Extend(ref b); occupied.Add(b);
                    }
                    i0 = Math.Max(j, i0 + 1);
                }
            }
    }

    /// <summary>Kuota e soletës në kuotë tjetër, nën romb ("−0.15"; në planin TIP sa ndryshon nga kati).</summary>
    static string OtherLevel(Floor fl, SlabEl s) => !s.Off && s.Kind is not (SlabKind.Pool or SlabKind.Pit) ? "" : fl.Typical ? Num.Level(s.Z - fl.Z) + " nga kati" : Num.Level(s.Z);
    /// <summary>Kuota e traut, kolonës ose murit në kuotë tjetër, pas emrit: " (-0.15)"; bosh kur është në kuotën e katit.</summary>
    static string OtherLevel(Floor fl, double dz) => Math.Abs(dz) <= ZTol ? "" : fl.Typical ? $" ({Num.Level(dz)} nga kati)" : $" ({Num.Level(fl.Z + dz)})";

    /// <summary>Paneli i soletës: zona e lidhur ndërmjet trarëve, mureve, kolonave, hapjeve dhe skajeve.</summary>
    public sealed record Panel(SlabEl S, P2 Pole, double R, P2 Dir, double L1, double L2, Box? Rect)
    {
        /// <summary>Zona e panelit (raster): për panelet që nuk janë drejtkëndësh sipas akseve.</summary>
        public PanelArea Area { get; init; } = new();
        /// <summary>Drejtimi i travetave te panelet jo-drejtkëndëshe: ai i shumicës së mbështetjeve (jo i një trau të vetëm të pjerrët).</summary>
        public P2? Rib { get; init; }
        /// <summary>Fusha drejtkëndëshe me një hapje të vogël brenda: drejtimi i brinjëve dhe kutia e gjithë fushës. Blloqet qendërzohen si pa hapjen.</summary>
        public (P2 U, Box Box)? Whole { get; init; }
        /// <summary>Drejtimi i travetave i vënë me dorë (dritarja e planit); bosh = automatik.</summary>
        public P2? Fix { get; init; }
        /// <summary>Cepi i bllokut të parë, i vënë me dorë.</summary>
        public P2? Start { get; init; }
        /// <summary>Mesi i një blloku përgjatë <paramref name="w"/>: nga poli, ose nga pika e nisjes drejt brendësisë së panelit; fusha drejtkëndëshe me një kanal i ka blloqet të qendërzuara.</summary>
        public double Grid(P2 w, double block, double rib)
        {
            if (Start is { } s) return s.Dot(w) + ((Pole - s).Dot(w) < 0 ? -block / 2 : block / 2);
            if (Whole is not { } all || Math.Abs(w.X * w.Y) > 1e-9) return Pole.Dot(w);
            int n = (int)Math.Floor(((Math.Abs(w.X) > 0.5 ? all.Box.W : all.Box.H) - rib) / (block + rib) + 1e-9);
            return all.Box.Center.Dot(w) + (n % 2 == 0 ? (block + rib) / 2 : 0);
        }
    }

    /// <summary>Këndi me dorë i panelit: ai i vënë te ky panel, përndryshe ai i gjithë soletës.</summary>
    internal static JoistTurn? TurnOf(SlabEl s, PanelArea a) =>
        !IsJoist(s.Kind) || s.Joist?.Turns is not { Count: > 0 } l ? null : l.LastOrDefault(t => t.At is { } q && a.Near(q, 300)) ?? l.LastOrDefault(t => t.At is null);

    /// <summary>Vektori i drejtimit nga këndi në gradë, i saktë te 0° dhe 90°.</summary>
    internal static P2 DirOf(double deg)
    {
        double a = (deg % 180 + 180) % 180;
        return a is < 0.005 or > 179.995 ? new P2(1, 0) : Math.Abs(a - 90) < 0.005 ? new P2(0, 1) : new P2(Math.Cos(a * Math.PI / 180), Math.Sin(a * Math.PI / 180)).Canon;
    }

    /// <summary>Drejtimet e brinjëve të një paneli me traveta: një (drita e shkurtër ose e zgjedhura) ose dy, të njëjta për planin K-SP dhe fletën K-ST.</summary>
    internal static P2[] JoistDirs(Panel pn)
    {
        bool one = pn.S.Kind == SlabKind.JoistOne;
        if (one && pn.Fix is { } fix) return new[] { fix };
        if (one && pn.Whole is { } all) return new[] { all.U };   // hapja nuk e kthen drejtimin e fushës
        if (pn.Rect is { } bx) return one ? new[] { JoistAlongY(pn.S, bx) ? new P2(0, 1) : new P2(1, 0) } : new[] { new P2(1, 0), new P2(0, 1) };
        var u = (pn.Fix ?? pn.Rib ?? pn.Dir).Canon; var v = u.Perp.Canon;
        if (Math.Abs(v.X) > Math.Abs(u.X)) (u, v) = (v, u);
        if (!one) return new[] { u, v };
        var (du, dv) = (Chords(pn, u, 600).DefaultIfEmpty().Max(c => (c.B - c.A).Len), Chords(pn, v, 600).DefaultIfEmpty().Max(c => (c.B - c.A).Len));
        return new[] { pn.S.Joist?.Dir switch { "x" => u, "y" => v, _ => du <= dv ? u : v } };
    }

    /// <summary>
    /// Dritat e brinjëve të një paneli të çfarëdoshëm: vijat paralele me <paramref name="w"/> çdo <paramref name="step"/> nga poli (ose nga <paramref name="at"/>), secila nga
    /// faqja në faqe (disa copa kur paneli është me kthesë).
    /// </summary>
    internal static List<(P2 A, P2 B)> Chords(Panel pn, P2 w, double step, double? at = null)
    {
        var a = pn.Area; var n = w.Perp; var res = new List<(P2, P2)>();
        if (a.Cells.Count == 0) return res;
        double t0 = at ?? pn.Pole.Dot(n), u0 = a.Cells.Min(q => q.Dot(w)) - a.G, u1 = a.Cells.Max(q => q.Dot(w)) + a.G;
        int k0 = (int)Math.Ceiling((a.Cells.Min(q => q.Dot(n)) - t0) / step), k1 = (int)Math.Floor((a.Cells.Max(q => q.Dot(n)) - t0) / step);
        for (int k = k0; k <= k1; k++)
        {
            double t = t0 + k * step, from = double.NaN;
            for (double x = u0; x <= u1 + a.G; x += a.G / 2)
            {
                bool inside = x <= u1 && a.Contains(w * x + n * t);
                if (inside && double.IsNaN(from)) from = x;
                if (!inside && !double.IsNaN(from))
                {
                    if (x - from >= 500) res.Add((w * from + n * t, w * x + n * t));
                    from = double.NaN;
                }
            }
        }
        return res;
    }

    /// <summary>Zona e panelit në raster (qeliza g × g nga Origin): për shufrat e soletës që shtrihen në gjithë panelin.</summary>
    public sealed class PanelArea
    {
        public P2 Origin { get; init; }
        public double G { get; init; }
        public bool[,] Mask { get; init; } = new bool[0, 0];
        public List<P2> Cells { get; init; } = new();
        public bool Contains(P2 q)
        {
            int i = (int)Math.Floor((q.X - Origin.X) / G), j = (int)Math.Floor((q.Y - Origin.Y) / G);
            return i >= 0 && j >= 0 && i < Mask.GetLength(0) && j < Mask.GetLength(1) && Mask[i, j];
        }
        /// <summary>Pika brenda zonës ose deri <paramref name="tol"/> mm nga ajo.</summary>
        public bool Near(P2 q, double tol) => Contains(q) || Cells.Any(c => (c - q).Len <= tol);
        /// <summary>Gjerësia e zonës te <paramref name="q"/> përgjatë <paramref name="w"/> (mm, me hap <see cref="G"/> / 2).</summary>
        public double Width(P2 q, P2 w, double max = 1e9)
        {
            double n = 0;
            foreach (var d in new[] { w, w * -1 }) for (double t = G / 2; n < max && Contains(q + d * t); t += G / 2) n += G / 2;
            return n;
        }
    }

    public static List<Panel> Panels(Floor fl, List<IReadOnlyList<P2>> obstacles) => PanelAreas(fl, obstacles).Select(x => x.P).ToList();

    /// <summary>
    /// Panelet e çdo solete, për çdo formë plani (ortogonale, me akse të pjerrëta, organike): soleta rasterizohet çdo 100 mm,
    /// hiqen trarët, kolonat, muret dhe hapjet, dhe çdo zonë e lidhur është një panel. Rombi vendoset në pikën më larg
    /// skajeve (polin); drejtimi i panelit = drejtimi i faqes më të afërt; dritat maten me rreze në atë drejtim dhe pingul.
    /// <paramref name="marks"/>: poli i radierit kërkohet jashtë shkallëve që nisin mbi të (rombi nuk bie mbi to).
    /// </summary>
    /// <param name="only">Vetëm panelet e kësaj solete (id).</param>
    public static List<(Panel P, PanelArea A)> PanelAreas(Floor fl, List<IReadOnlyList<P2>> obstacles, bool ramps = false, bool marks = false, string? only = null)
    {
        var res = Areas(fl, obstacles, ramps, marks, x => only is null || x.Id == only, 250);
        if (marks) return res;
        // soleta që nuk është veç një rrip 30–50 cm (pranë hapjes së shkallës, strehë ose dalje përtej traut): rripi më i gjerë armohet si panel më vete
        var strips = fl.Slabs.Where(x => x.Kind == SlabKind.Solid && (only is null || x.Id == only) && !res.Any(q => ReferenceEquals(q.P.S, x)))
                       .Select(x => Areas(fl, obstacles, false, false, y => ReferenceEquals(x, y), RimHalf).OrderByDescending(q => q.P.R).Take(1)).SelectMany(q => q).ToList();
        if (strips.Count == 0) return res;
        var at = fl.Slabs.Select((x, i) => (x, i)).ToList(); int No(SlabEl s) => at.First(q => ReferenceEquals(q.x, s)).i;
        return res.Concat(strips).OrderBy(q => No(q.P.S)).ToList();
    }

    /// <summary>Gjysma e gjerësisë së rripit më të ngushtë që armohet vetë (30 cm); nën të soleta rreth hapjes derdhet me traun.</summary>
    const double RimHalf = 150;

    /// <summary>
    /// Gjerësia (mm) e copës më të gjerë të soletës që mbetet jashtë trarëve, mureve dhe hapjeve; 0 = asgjë. Nën 50 cm soleta është vetëm buzë rreth
    /// hapjes (shkalla e zë gati gjithë fushën).
    /// </summary>
    public static double ClearWidth(Floor fl, List<IReadOnlyList<P2>> obstacles, SlabEl s) =>
        2 * Areas(fl, obstacles, true, false, x => ReferenceEquals(x, s), 0).Select(q => q.P.R).DefaultIfEmpty(0).Max();

    static List<(Panel P, PanelArea A)> Areas(Floor fl, List<IReadOnlyList<P2>> obstacles, bool ramps, bool marks, Func<SlabEl, bool> want, double min)
    {
        const double g = 100;
        var res = new List<(Panel, PanelArea)>();
        foreach (var s in fl.Slabs.Where(x => (ramps || x.Kind != SlabKind.Ramp) && want(x)))
        {
            var bb = Geo.BoundsOf(s.Outer);
            int nx = (int)Math.Ceiling(bb.W / g), ny = (int)Math.Ceiling(bb.H / g);
            if (nx < 2 || ny < 2 || (long)nx * ny > 4_000_000) continue;
            var obs = (marks && s.Kind == SlabKind.Raft ? obstacles.Concat(fl.Stairs.Select(t => (IReadOnlyList<P2>)t.Poly)) : obstacles).Where(o => Geo.BoundsOf(o).Overlaps(bb));
            // soletat e tjera me përparësi (më të vogla) mbi këtë: zona e tyre nuk i takon kësaj
            double area = Math.Abs(Geo.Area(s.Outer));
            var over = fl.Slabs.Where(o => o != s && Math.Abs(Geo.Area(o.Outer)) < area && Geo.BoundsOf(o.Outer).Overlaps(bb))
                               .Select(o => (IReadOnlyList<P2>)o.Outer);
            var cell = new bool[nx, ny];
            Geo.Raster(cell, bb.Min, g, s.Outer, true);
            foreach (var o in s.Holes.Concat(obs).Concat(over)) Geo.Raster(cell, bb.Min, g, o, false);
            // largësia nga skaji (chamfer 1–√2), pastaj zonat e lidhura
            var dist = new double[nx, ny];
            for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) dist[i, j] = cell[i, j] ? 1e9 : 0;
            double D(int i, int j) => i < 0 || j < 0 || i >= nx || j >= ny ? 0 : dist[i, j];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                    if (cell[i, j]) dist[i, j] = Math.Min(dist[i, j], Math.Min(Math.Min(D(i - 1, j) + 1, D(i, j - 1) + 1), Math.Min(D(i - 1, j - 1) + 1.414, D(i + 1, j - 1) + 1.414)));
            for (int j = ny - 1; j >= 0; j--)
                for (int i = nx - 1; i >= 0; i--)
                    if (cell[i, j]) dist[i, j] = Math.Min(dist[i, j], Math.Min(Math.Min(D(i + 1, j) + 1, D(i, j + 1) + 1), Math.Min(D(i + 1, j + 1) + 1.414, D(i - 1, j + 1) + 1.414)));
            var seen = new bool[nx, ny];
            for (int i0 = 0; i0 < nx; i0++)
                for (int j0 = 0; j0 < ny; j0++)
                {
                    if (!cell[i0, j0] || seen[i0, j0]) continue;
                    var whole = new List<(int I, int J)>();
                    var st = new Stack<(int, int)>(); st.Push((i0, j0)); seen[i0, j0] = true;
                    while (st.Count > 0)
                    {
                        var (i, j) = st.Pop(); whole.Add((i, j));
                        foreach (var (a, b) in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) })
                            if (a >= 0 && b >= 0 && a < nx && b < ny && cell[a, b] && !seen[a, b]) { seen[a, b] = true; st.Push((a, b)); }
                    }
                    foreach (var comp in IsJoist(s.Kind) ? JoistParts(whole, dist) : new() { whole })
                    {
                        var best = comp.OrderByDescending(c => dist[c.I, c.J]).ThenBy(c => c.I).ThenBy(c => c.J).First();
                        double R = dist[best.I, best.J] * g;
                        if (R < min) continue;
                        // poli: mesi i qelizave me largësinë maksimale (në një drejtkëndësh bie në qendër)
                        var top = comp.Where(c => dist[c.I, c.J] >= dist[best.I, best.J] - 0.01).ToList();
                        var pole = new P2(bb.MinX + (top.Average(c => c.I) + 0.5) * g, bb.MinY + (top.Average(c => c.J) + 0.5) * g);
                        if (!comp.Any(c => Math.Abs(bb.MinX + (c.I + 0.5) * g - pole.X) < g && Math.Abs(bb.MinY + (c.J + 0.5) * g - pole.Y) < g))
                            pole = new P2(bb.MinX + (best.I + 0.5) * g, bb.MinY + (best.J + 0.5) * g);
                        // mesi bie brenda një trau të pjerrët që e pret rripin: merret qeliza më e afërt me të, përndryshe fusha do të humbiste
                        if (obstacles.Any(o => Geo.Inside(o, pole))) { var mid = pole; pole = top.Select(c => new P2(bb.MinX + (c.I + 0.5) * g, bb.MinY + (c.J + 0.5) * g)).OrderBy(q => (q - mid).Len).First(); }
                        var dir = PanelDir(pole, s, obstacles);
                        double L(P2 dd) => ClearAlong(pole, dd, fl, obstacles) is { } x ? (x.B - x.A).Len : 0;
                        double l1 = L(dir), l2 = L(dir.Perp);
                        if (l1 <= 0 || l2 <= 0) continue;
                        // drejtkëndësh sipas akseve X/Y (travetat, pllakat): zona e mbushur sa kutia e saj
                        Box? rect = null; (P2 U, Box Box)? same = null;
                        if (Math.Abs(dir.Y) < 1e-5 || Math.Abs(dir.X) < 1e-5)
                        {
                            int ci0 = comp.Min(c => c.I), ci1 = comp.Max(c => c.I), cj0 = comp.Min(c => c.J), cj1 = comp.Max(c => c.J);
                            if (comp.Count >= 0.95 * (ci1 - ci0 + 1) * (cj1 - cj0 + 1)) rect = ClearBox(pole, fl, obstacles);
                            // kutia nga poli ndalet te një hapje e vogël: vlen vetëm kur është sa gjithë zona, përndryshe pjesa pas hapjes do të mbetej pa brinjë
                            bool Part(Box q) => Math.Abs(q.W - (ci1 - ci0 + 1) * g) > 2.5 * g || Math.Abs(q.H - (cj1 - cj0 + 1) * g) > 2.5 * g;
                            if (rect is { } rb && Part(rb))
                            {
                                rect = null;
                                // traveta: poli ra përballë hapjes; kutia matet nga pika më e afërt që nuk e ka përballë
                                if (IsJoist(s.Kind) && s.Holes.Select(h => Geo.BoundsOf(h)).ToList() is { Count: > 0 } hs
                                    && comp.Select(c => new P2(bb.MinX + (c.I + 0.5) * g, bb.MinY + (c.J + 0.5) * g)).Where(q => !hs.Any(b => q.X > b.MinX - g && q.X < b.MaxX + g || q.Y > b.MinY - g && q.Y < b.MaxY + g)).OrderBy(q => (q - pole).Len).Take(1).ToList() is { Count: 1 } free
                                    && ClearBox(free[0], fl, obstacles) is { } around && !Part(around)) rect = around;
                            }
                            // traveta: brinja që mbështetet vetëm në një pjesë të saj (trau mbaron para cepit) nuk është panel i njëtrajtshëm
                            if (rect is { } rc && IsJoist(s.Kind) && HalfHeld(rc, obstacles)) rect = null;
                            // traveta: hapja brenda fushës, sado e vogël kundrejt saj, i pret brinjët dhe ka brinjët e veta rreth e rrotull (ajo nën 30 cm që bie brenda një blloku jo)
                            if (rect is { } rh && IsJoist(s.Kind) && s.Holes.Select(h => Geo.BoundsOf(h)).Any(b => Math.Min(b.MaxX, rh.MaxX) - Math.Max(b.MinX, rh.MinX) is > 50 && Math.Min(b.MaxY, rh.MaxY) - Math.Max(b.MinY, rh.MinY) is > 50)) { same = (JoistAlongY(s, rh) ? new P2(0, 1) : new P2(1, 0), rh); rect = null; }
                        }
                        var mask = new bool[nx, ny];
                        foreach (var (ci, cj) in comp) mask[ci, cj] = true;
                        var pa = new PanelArea
                        {
                            Origin = bb.Min, G = g, Mask = mask,
                            Cells = comp.Select(c => new P2(bb.MinX + (c.I + 0.5) * g, bb.MinY + (c.J + 0.5) * g)).ToList(),
                        };
                        // këndi ose nisja me dorë: paneli drejtkëndësh me traveta të kthyera trajtohet si çdo panel i pjerrët
                        P2? fix = null, start = null, rib = null;
                        if (TurnOf(s, pa) is { } turn)
                        {
                            if (turn.Angle is { } deg) fix = DirOf(deg);
                            start = turn.Start;
                            if (rect is not null && (start is not null || fix is { } f0 && Math.Abs(f0.X * f0.Y) > 1e-9)) { rect = null; rib = new P2(1, 0); }
                        }
                        if (rect is null && IsJoist(s.Kind)) rib ??= same is null ? RibDir(pa, s, obstacles) : new P2(1, 0);
                        res.Add((new Panel(s, pole, R, dir, l1, l2, rect) { Area = pa, Rib = rect is null ? rib : null, Whole = same, Fix = fix, Start = start }, pa));
                    }
                }
        }
        return res;
    }

    /// <summary>
    /// Paneli me traveta pa rripat më të ngushtë se një bllok me brinjët e tij (buza e soletës përtej traut të skajit): ata derdhen të
    /// plotë. Kur rripat lidhnin dy pjesë me drejtime të ndryshme (ballkoni dhe buza rreth kafazit), secila bëhet panel më vete.
    /// </summary>
    static List<List<(int I, int J)>> JoistParts(List<(int I, int J)> comp, double[,] dist)
    {
        const int reach = 4; int ni = dist.GetLength(0), nj = dist.GetLength(1), cores = 0, taken = 0;
        // gjendja e qelizave në tabela: 1 = pjesë e soletës, 2 = bërthamë; matricat janë qindra mijë qeliza për kat
        var state = new byte[ni, nj]; var used = new bool[ni, nj]; foreach (var (i, j) in comp) { bool c = dist[i, j] >= reach; state[i, j] = c ? (byte)2 : (byte)1; if (c) cores++; }
        if (cores == 0) return new() { comp };
        bool Is(int i, int j, int s) => i >= 0 && j >= 0 && i < ni && j < nj && state[i, j] >= s;
        bool Take(int i, int j) { if (used[i, j]) return false; used[i, j] = true; taken++; return true; }
        var res = new List<List<(int I, int J)>>();
        foreach (var c0 in comp)
        {
            if (state[c0.I, c0.J] < 2 || used[c0.I, c0.J]) continue;
            var part = new List<(int I, int J)>(); var st = new Stack<(int I, int J)>(); st.Push(c0); Take(c0.I, c0.J);
            while (st.Count > 0)
            {
                var c = st.Pop(); part.Add(c);
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (Is(c.I + a, c.J + b, 2) && Take(c.I + a, c.J + b)) st.Push((c.I + a, c.J + b));
            }
            res.Add(part);
        }
        // nga bërthama prapa deri te skaji, pa hyrë te rripat; pjesët rriten bashkë që qeliza e përbashkët t'i takojë më të afërtës
        var edge = res.Select(p => p.ToList()).ToList();
        for (int k = 1; k < reach; k++)
            for (int q = 0; q < res.Count; q++)
            {
                var next = new List<(int I, int J)>();
                foreach (var c in edge[q]) for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (Is(c.I + a, c.J + b, 1) && Take(c.I + a, c.J + b)) next.Add((c.I + a, c.J + b));
                res[q].AddRange(next); edge[q] = next;
            }
        // pa rripa të vërtetë (vetëm cepa rreth kolonave) paneli mbetet si ishte
        return res.Count == 1 && comp.Count - taken < 50 ? new() { comp } : res.Where(p => p.Count >= 50).ToList() is { Count: > 0 } big ? big : new() { comp };
    }

    /// <summary>Ndonjë brinjë e kutisë ka mbështetje (deri 8 cm larg) vetëm në një pjesë të saj: të paktën 15 % me dhe 15 % pa.</summary>
    static bool HalfHeld(Box b, List<IReadOnlyList<P2>> obstacles)
    {
        var near = obstacles.Where(o => Geo.BoundsOf(o).Overlaps(b.Inflate(200))).ToList();
        foreach (var (a, c, n) in new[] { (b.Min, new P2(b.MaxX, b.MinY), new P2(0, -1)), (new P2(b.MinX, b.MaxY), b.Max, new P2(0, 1)), (b.Min, new P2(b.MinX, b.MaxY), new P2(-1, 0)), (new P2(b.MaxX, b.MinY), b.Max, new P2(1, 0)) })
        {
            int m = Math.Max(4, (int)((c - a).Len / 250)), on = 0;
            for (int i = 0; i < m; i++) { var q = a + (c - a) * ((i + 0.5) / m) + n * 90; if (near.Any(o => Geo.Inside(o, q))) on++; }
            if (on >= 0.15 * m && on <= 0.85 * m) return true;
        }
        return false;
    }

    /// <summary>Drejtimi (mod 90°) me gjatësinë më të madhe të mbështetjeve rreth panelit; faqet brenda 3° mblidhen bashkë.</summary>
    static P2? RibDir(PanelArea a, SlabEl s, List<IReadOnlyList<P2>> obstacles)
    {
        var bb = Geo.BoundsOf(a.Cells).Inflate(400);
        var by = new List<(double Ang, double L, P2 U)>();
        foreach (var o in obstacles.Prepend(s.Outer))
        {
            if (!Geo.BoundsOf(o).Overlaps(bb)) continue;
            for (int i = 0; i < o.Count; i++)
            {
                var p = o[i]; var q = o[(i + 1) % o.Count]; double len = (q - p).Len; if (len < 150) continue;
                var u = (q - p) * (1 / len); int n = Math.Max(1, (int)(len / 200)), hit = 0;
                for (int k = 0; k < n; k++) { var m = p + u * ((k + 0.5) * len / n); if (a.Contains(m + u.Perp * 120) || a.Contains(m - u.Perp * 120)) hit++; }
                if (hit > 0) by.Add(((Math.Atan2(u.Y, u.X) * 180 / Math.PI % 90 + 90) % 90, hit * len / n, u));
            }
        }
        if (by.Count == 0) return null;
        double Gap(double x, double y) { double d = Math.Abs(x - y); return Math.Min(d, 90 - d); }
        var best = by.MaxBy(x => by.Where(y => Gap(x.Ang, y.Ang) < 3).Sum(y => y.L) + x.L * 1e-3);
        var w = best.U.Canon;
        return Math.Abs(w.Y) < 0.01 || Math.Abs(w.X) < 0.01 ? new P2(1, 0) : w;
    }

    /// <summary>Drejtimi i panelit: faqja më e afërt (tra, mur, skaj); afër akseve X/Y rrumbullakohet.</summary>
    static P2 PanelDir(P2 c, SlabEl s, List<IReadOnlyList<P2>> obstacles)
    {
        double best = double.MaxValue; var dir = new P2(1, 0);
        foreach (var o in obstacles.Concat(s.Holes).Prepend(s.Outer))
            for (int i = 0; i < o.Count; i++)
            {
                var a = o[i]; var b = o[(i + 1) % o.Count];
                if ((b - a).Len < 200) continue;
                double dd = Columns.DistToSeg(c, a, b);
                if (dd < best - 1) { best = dd; dir = (b - a).Unit; }
            }
        dir = dir.Canon;
        if (Math.Abs(dir.Y) < 0.02) return new P2(1, 0);
        if (Math.Abs(dir.X) < 0.02) return new P2(0, 1);
        return dir;
    }

    /// <summary>Drejtkëndëshi i dritës rreth c: rrezet në katër drejtimet deri te faqja e parë (tra, mur, kolonë, skaj soletë, hapje).</summary>
    static Box? ClearBox(P2 c, Floor fl, List<IReadOnlyList<P2>> obstacles)
    {
        double Hit(P2 dir)
        {
            double best = double.MaxValue;
            foreach (var o in obstacles) First(o, c, dir, ref best);
            foreach (var s in fl.Slabs) { First(s.Outer, c, dir, ref best); foreach (var h in s.Holes) First(h, c, dir, ref best); }
            return best;
        }
        double xr = Hit(new P2(1, 0)), xl = Hit(new P2(-1, 0)), yt = Hit(new P2(0, 1)), yb = Hit(new P2(0, -1));
        if (new[] { xr, xl, yt, yb }.Any(v => v > 1e8)) return null;
        return new Box(c.X - xl, c.Y - yb, c.X + xr, c.Y + yt);
    }

    /// <summary>Drita përgjatë një vije nga pika o (në të dy kahet), deri te faqet e para.</summary>
    internal static (P2 A, P2 B)? ClearAlong(P2 o, P2 dir, Floor fl, List<IReadOnlyList<P2>> obstacles)
    {
        if (obstacles.Any(x => Geo.Inside(x, o))) return null;
        double Hit(P2 dd)
        {
            double best = double.MaxValue;
            foreach (var x in obstacles) First(x, o, dd, ref best);
            foreach (var s in fl.Slabs) { First(s.Outer, o, dd, ref best); foreach (var h in s.Holes) First(h, o, dd, ref best); }
            return best;
        }
        double a = Hit(dir * -1), b = Hit(dir);
        if (a > 1e8 || b > 1e8) return null;
        return (o - dir * a, o + dir * b);
    }

    internal static List<P2> RayAll(IReadOnlyList<P2> poly, P2 o, P2 dir)
    {
        var res = new List<P2>(); int n = poly.Count; if (n == 0) return res;
        var far = o + dir.Unit * 1e6; var r = far - o; var c = poly[0]; double kc = (c - o).Cross(r);
        for (int i = 0; i < n; i++)
        {
            var e = poly[(i + 1) % n]; double ke = (e - o).Cross(r);
            if (!Beside(kc, ke) && Geo.Intersect(o, far, c, e, out var x)) res.Add(x);
            c = e; kc = ke;
        }
        return res;
    }
    /// <summary>Brinja është e gjitha në një anë të rrezes (përtej tolerancës së <see cref="Geo.Intersect"/>): s'ka pikë prerjeje.</summary>
    static bool Beside(double a, double b) => (a > 0) == (b > 0) && Math.Min(Math.Abs(a), Math.Abs(b)) > 1e-5 * Math.Abs(a - b);
    /// <summary>Largësia (mbi 1 mm) deri te prerja e parë e rrezes me konturin, kur është më afër se <paramref name="best"/>; si <see cref="RayAll"/>, pa lista.</summary>
    static void First(IReadOnlyList<P2> poly, P2 o, P2 dir, ref double best)
    {
        int n = poly.Count; if (n == 0) return; var far = o + dir.Unit * 1e6; var r = far - o; var c = poly[0]; double kc = (c - o).Cross(r);
        for (int i = 0; i < n; i++)
        {
            var e = poly[(i + 1) % n]; double ke = (e - o).Cross(r);
            if (!Beside(kc, ke) && Geo.Intersect(o, far, c, e, out var x)) { double t = (x - o).Dot(dir); if (t > 1 && t < best) best = t; }
            c = e; kc = ke;
        }
    }

    static P2 InteriorPoint(List<P2> poly)
    {
        var c = Geo.Centroid(poly);
        if (Geo.Inside(poly, c)) return c;
        var bb = Geo.BoundsOf(poly);
        for (int i = 1; i < 20; i++)
            for (int j = 1; j < 20; j++)
            {
                var q = new P2(bb.MinX + bb.W * i / 20, bb.MinY + bb.H * j / 20);
                if (Geo.Inside(poly, q) && Geo.DistToPoly(poly, q) > Math.Min(bb.W, bb.H) / 4) return q;
            }
        return c;
    }

    /// <summary>
    /// Travetat në panelin e dritës: blloqet 50x50 me vijë të ndërprerë, të qendërzuara (brezat e plotë te trarët), dhe
    /// zinxhirët e blloqeve dhe të brinjëve në një rresht dhe një kolonë (si Objekti D K.22). Njëdrejtimëshe: shirita
    /// blloqesh përgjatë travetave, me brinjë shpërndarëse kur drita &gt; 4.5 m. Me <paramref name="gaps"/> (hapjet e vogla të fushës) vihen vetëm
    /// zinxhirët, në një rresht që nuk i pret; blloqet i ka vizatuar <see cref="JoistsFree"/>.
    /// </summary>
    /// <returns>true kur u vizatuan zinxhirët.</returns>
    static bool Joists(Drawing d, SlabEl s, Box clear, int sc, Urim r, List<Box> occupied, bool dims = true, double th = 1.8, Action<int, string>? tag = null, IReadOnlyList<Box>? gaps = null)
    {
        r = r.WithJoist(s.Joist);
        double k = 1.0 / sc, rib = r.JoistRib, blk = r.JoistBlock, m = rib + blk;
        (List<(double A, double B)> Blocks, double Band) Lay(double x0, double len)
        {
            int n = (int)Math.Floor((len - rib) / m + 1e-9);
            var res = new List<(double, double)>();
            if (n <= 0) return (res, len / 2);
            double total = n * blk + (n - 1) * rib, band = (len - total) / 2;
            for (int i = 0; i < n; i++) { double a = x0 + band + i * m; res.Add((a, a + blk)); }
            return (res, band);
        }
        bool one = s.Kind == SlabKind.JoistOne;
        bool alongY = JoistAlongY(s, clear);   // travetat sipas drejtimit të shkurtër, ose si është zgjedhur
        var bx = Lay(clear.MinX, clear.W).Blocks;
        var by = Lay(clear.MinY, clear.H).Blocks;
        if (bx.Count == 0 || by.Count == 0) return false;
        if (gaps is not null) { }
        else if (!one)
        {
            foreach (var (x0, x1) in bx)
                foreach (var (y0, y1) in by)
                    d.Rect(new P2(x0 * k, y0 * k), new P2(x1 * k, y1 * k), Layers.PlanBlock);
        }
        else
        {
            // shiritat e blloqeve ndërmjet travetave; brinjët shpërndarëse: 1 për 4.5–6.5 m, 2 më tej
            double span = alongY ? clear.H : clear.W;
            int nd = Rules.JoistDesign.DistRibs(span); double wd = r.JoistPrecast ? rib : r.JoistDistWidth;   // si te K-ST
            var strips = alongY ? bx : by;
            double s0 = alongY ? clear.MinY : clear.MinX, s1 = alongY ? clear.MaxY : clear.MaxX;
            var cuts = new List<(double, double)>();
            double piece = (s1 - s0 - 2 * rib - nd * wd) / (nd + 1);
            for (int i = 0; i <= nd; i++) { double a = s0 + rib + i * (piece + wd); cuts.Add((a, a + piece)); }
            foreach (var (a, b) in strips)
                foreach (var (c0, c1) in cuts)
                    if (alongY) d.Rect(new P2(a * k, c0 * k), new P2(b * k, c1 * k), Layers.PlanBlock);
                    else d.Rect(new P2(c0 * k, a * k), new P2(c1 * k, b * k), Layers.PlanBlock);
        }
        // zinxhirët: rreshti nën qendër dhe kolona djathtas qendrës (larg rombit dhe njëri nga teksti i tjetrit);
        // paneli i vogël (deri 2 × 2 blloqe, p.sh. në krah të kafazit) mban vetëm rombin: blloqet i kuoton fleta K-ST
        if (!dims || bx.Count <= 2 && by.Count <= 2 || bx.Count * by.Count <= 3) return false;
        var rows = by.Where(q => gaps?.Any(g => g.MinY < q.B + rib && g.MaxY > q.A - rib) != true).ToList(); var cols = bx.Where(q => gaps?.Any(g => g.MinX < q.B + rib && g.MaxX > q.A - rib) != true).ToList();
        if (rows.Count == 0 && !(one && alongY) || cols.Count == 0 && !(one && !alongY)) return false;
        var c = clear.Center;
        double hx = TextMetrics.Width(JoistText(bx, rib), th) / 2 + 2, hy = TextMetrics.Width(JoistText(by, rib), th) / 2 + 2;
        bool longX = hx + 3 < clear.W * k / 2, longY = hy + 3 < clear.H * k / 2;
        double atX = c.X + Math.Max(12, longX ? hx : 0) * sc, atY = c.Y - Math.Max(9, longY ? hy : 0) * sc;
        // tekstet e vizatuara deri tani (etiketat e trarëve, kolonave, kuotat) brenda ose pranë panelit
        List<Box> Texts()
        {
            var near = new Box(clear.MinX * k, clear.MinY * k, clear.MaxX * k, clear.MaxY * k).Inflate(4);
            return d.Items.OfType<Text>().Select(t => { var b = Box.Empty; t.Extend(ref b); return b; }).Concat(d.Items.OfType<Dim>().Select(q => q.TextBox)).Concat(Diamonds(d)).Where(b => b.Overlaps(near)).ToList();
        }
        // kanali i vogël brenda bllokut: zinxhiri nuk kalon mbi të
        var ducts = s.Holes.Select(h => Geo.BoundsOf(h)).Where(b => b.Overlaps(clear)).Select(b => new Box(b.MinX * k, b.MinY * k, b.MaxX * k, b.MaxY * k)).ToList();
        double Hidden(Box b) => occupied.Concat(ducts).Sum(o => Math.Max(0, Math.Min(o.MaxX, b.MaxX) - Math.Max(o.MinX, b.MinX)) * Math.Max(0, Math.Min(o.MaxY, b.MaxY) - Math.Max(o.MinY, b.MinY)));
        // rreshti (ose kolona) i blloqeve ku teksti i kuotës nuk bie mbi tekst tjetër; kur s'ka të tillë, vetëm gjatësia pa ndarjen
        ((double A, double B) At, bool Full) Pick(bool row, bool full)
        {
            var (lines, run) = row ? (rows, bx) : (cols, by); var tx = Texts();
            var (f0, f1) = row ? (clear.MinX, clear.MaxX) : (clear.MinY, clear.MaxY);
            var order = lines.OrderBy(q =>
            {
                double m = (q.A + q.B) / 2 * k;
                return Math.Round(Hidden(row ? new Box(clear.MinX * k - 3, m - 2.5, clear.MaxX * k + 3, m + 5) : new Box(m - 5, clear.MinY * k - 3, m + 2.5, clear.MaxY * k + 3)), 1);
            }).ThenBy(q => Math.Abs((q.A + q.B) / 2 - (row ? atY : atX))).ToList();
            // një rresht i vetëm (p.sh. ballkoni): kur brezat anash bien mbi tekste, vija afrohet te njëra ose tjetra anë e bllokut
            var places = order.Concat(lines.Count > 1 ? Array.Empty<(double A, double B)>() : new[] { 0.3, 0.7, 0.1, 0.9 }.Select(t => { double v = lines[0].A + (lines[0].B - lines[0].A) * t; return (A: v, B: v); })).ToList();
            foreach (bool edges in new[] { true, false })
                foreach (bool f in full ? new[] { true, false } : new[] { false })
                    foreach (var q in edges ? places : order)
                    {
                        double m = (q.A + q.B) / 2 * k; P2 a = row ? new(run[0].A * k, m) : new(m, run[0].A * k), b = row ? new(run[^1].B * k, m) : new(m, run[^1].B * k);
                        var tb = new Dim(a, b, 0, sc, Layers.Dim, f ? JoistText(run, rib) : Num.Cm5(run[^1].B - run[0].A)) { TextH = th }.TextBox;
                        if (tx.Any(t => t.Overlaps(tb))) continue;
                        if (!edges || !JoistChainDims(row ? new P2(0, m / k) : new P2(m / k, 0), row ? new P2(1, 0) : new P2(0, 1), f0, f1, run, rib, sc, th, f, tx).Clash) return (q, f);
                    }
            return (order[0], false);
        }
        // paneli me një rresht të vetëm blloqesh: vetëm zinxhiri i drejtimit tjetër, dy zinxhirë do të kryqëzoheshin në të njëjtin vend
        bool noX = !one && bx.Count == 1 && by.Count > 1, noY = !one && by.Count == 1;
        if ((!one || !alongY) && !noX)
        {
            var (rowY, full) = Pick(true, longX);
            double y = (rowY.A + rowY.B) / 2 * k;
            int n0 = d.Items.Count;
            JoistChain(d, new P2(0, y / k), new P2(1, 0), clear.MinX, clear.MaxX, bx, rib, sc, th, full, Texts());
            tag?.Invoke(n0, "x");
            occupied.Add(new Box(clear.MinX * k, y - 2.5, clear.MaxX * k, y + 5));
            occupied.AddRange(d.Items.Skip(n0).OfType<Dim>().Where(q => q.Lift > 0).Select(q => q.TextBox));
        }
        if ((!one || alongY) && !noY)
        {
            var (colX, full) = Pick(false, longY);
            double x = (colX.A + colX.B) / 2 * k;
            int n0 = d.Items.Count;
            JoistChain(d, new P2(x / k, 0), new P2(0, 1), clear.MinY, clear.MaxY, by, rib, sc, th, full, Texts());
            tag?.Invoke(n0, "y");
            occupied.Add(new Box(x - 5, clear.MinY * k, x + 2.5, clear.MaxY * k));
            occupied.AddRange(d.Items.Skip(n0).OfType<Dim>().Where(q => q.Lift > 0).Select(q => q.TextBox));
        }
        return true;
    }

    /// <summary>
    /// Travetat në një panel që nuk është drejtkëndësh sipas akseve (trarë të pjerrët, panel me kthesë): blloqet sipas drejtimit të panelit,
    /// të prera te trau i pjerrët (<see cref="Blocks"/>); njëdrejtimëshe në shirita nga faqja në faqe. Pjesa pa blloqe derdhet e plotë.
    /// </summary>
    /// <returns>true kur paneli është i plotë sipas drejtimit të vet dhe mori zinxhirët e travetave.</returns>
    static bool JoistsFree(Drawing d, Panel pn, int sc, Urim r, List<IReadOnlyList<P2>> obstacles, Floor fl, List<Box> occupied, bool dims, double th, Action<int, string> tag)
    {
        r = r.WithJoist(pn.S.Joist);
        double k = 1.0 / sc, rib = r.JoistRib, blk = r.JoistBlock, m = rib + blk;
        var bl = Blocks(pn, r, obstacles); var u = bl.U; var v = u.Perp; double cu = bl.Cu, cv = bl.Cv; var put = bl.Put;
        var bb = Geo.BoundsOf(pn.Area.Cells).Inflate(300);
        foreach (var b in bl.List) d.Add(new PLine(b.Select(q => q * k).ToList(), true, Layers.PlanBlock));
        // fusha drejtkëndëshe me një kanal: zinxhirët si pa të
        if (pn.Whole is { } all) return !dims || Joists(d, pn.S, all.Box, sc, r, occupied, true, th, tag, pn.S.Holes.Select(h => Geo.BoundsOf(h)).Where(b => b.Overlaps(all.Box)).ToList());
        if (bl.Cross)
        {
            if (!dims || put.Count < 4) return false;
            // panel i plotë (drejtkëndësh në drejtimin e vet, p.sh. te krahu i kthyer): të njëjtët zinxhirë si te panelet drejt
            int ia = put.Min(q => q.I), ib = put.Max(q => q.I), ja = put.Min(q => q.J), jb = put.Max(q => q.J);
            if (put.Count < 0.93 * (ib - ia + 1) * (jb - ja + 1) || ib - ia < 1 || jb - ja < 1) return false;
            bool Full(bool row, int q) => row ? Enumerable.Range(ia, ib - ia + 1).All(i => put.Contains((i, q))) : Enumerable.Range(ja, jb - ja + 1).All(j => put.Contains((q, j)));
            List<(double A, double B)> Run(double o0, int q0, int q1) => Enumerable.Range(q0, q1 - q0 + 1).Select(q => (o0 + q * m - blk / 2, o0 + q * m + blk / 2)).ToList();
            var ru = Run(cu, ia, ib); var rv = Run(cv, ja, jb);
            double hu = TextMetrics.Width(JoistText(ru, rib), th) / 2 + 2, hv = TextMetrics.Width(JoistText(rv, rib), th) / 2 + 2, Lu = (ru[^1].B - ru[0].A) * k / 2, Lv = (rv[^1].B - rv[0].A) * k / 2;
            bool longU = hu + 3 < Lu, longV = hv + 3 < Lv;
            double midU = (ru[0].A + ru[^1].B) / 2, midV = (rv[0].A + rv[^1].B) / 2;
            double Busy(P2 a, P2 b) => Math.Round(SegBoxes(a * k, b * k, 1.6).Sum(z => occupied.Sum(o => Math.Max(0, Math.Min(o.MaxX, z.MaxX) - Math.Max(o.MinX, z.MinX)) * Math.Max(0, Math.Min(o.MaxY, z.MaxY) - Math.Max(o.MinY, z.MinY)))));
            var rows = Enumerable.Range(ja, jb - ja + 1).Where(q => Full(true, q)).Select(q => cv + q * m).ToList(); var cols = Enumerable.Range(ia, ib - ia + 1).Where(q => Full(false, q)).Select(q => cu + q * m).ToList();
            if (rows.Count == 0 || cols.Count == 0) return false;
            double offV = Math.Max(9, longV ? hv : 0) * sc, offU = Math.Max(12, longU ? hu : 0) * sc;
            double y = rows.OrderBy(q => Busy(u * ru[0].A + v * q, u * ru[^1].B + v * q)).ThenBy(q => Math.Min(Math.Abs(q - (midV - offV)), Math.Abs(q - (midV + offV)) + 1)).First();
            double x = cols.OrderBy(q => Busy(u * q + v * rv[0].A, u * q + v * rv[^1].B)).ThenBy(q => Math.Min(Math.Abs(q - (midU + offU)), Math.Abs(q - (midU - offU)) + 1)).First();
            var texts = d.Items.OfType<Dim>().Select(q => q.TextBox).Concat(d.Items.OfType<Text>().Select(q => { var tb = Box.Empty; q.Extend(ref tb); return tb; })).Concat(Diamonds(d)).Where(b => b.Overlaps(new Box(bb.MinX * k, bb.MinY * k, bb.MaxX * k, bb.MaxY * k))).ToList();
            foreach (var (o, w, run, lng, name) in new[] { (v * y, u, ru, longU, "x"), (u * x, v, rv, longV, "y") })
            {
                double cw = w.Dot(o + w * ((run[0].A + run[^1].B) / 2));
                var o0 = o - w * o.Dot(w); var seg = ClearAlong(o0 + w * cw, w, fl, obstacles);
                double f0 = seg is { } s0 && s0.A.Dot(w) > run[0].A - 1500 ? s0.A.Dot(w) : run[0].A, f1 = seg is { } s1 && s1.B.Dot(w) < run[^1].B + 1500 ? s1.B.Dot(w) : run[^1].B;
                int n0 = d.Items.Count;
                JoistChain(d, o0, w, f0, f1, run, rib, sc, th, lng, texts, w.Dot(u * x + v * y));
                tag(n0, name);
                occupied.AddRange(SegBoxes((o0 + w * f0) * k, (o0 + w * f1) * k, 1.8)); occupied.AddRange(d.Items.Skip(n0).OfType<Dim>().Select(q => q.TextBox));
                texts.AddRange(d.Items.Skip(n0).OfType<Dim>().Select(q => q.TextBox));
            }
            return true;
        }
        return false;
    }

    /// <summary>Travetat njëdrejtimëshe shkojnë sipas Y-it: drita e shkurtër, përveç kur soleta e ka drejtimin të zgjedhur.</summary>
    internal static bool JoistAlongY(SlabEl s, Box clear) => s.Joist?.Dir switch { "x" => false, "y" => true, _ => clear.W >= clear.H };

    /// <summary>Teksti i zinxhirit të travetave: "8×50+7×12.5=487.5" (blloqet, brinjët, gjithsej).</summary>
    static string JoistText(List<(double A, double B)> blocks, double rib)
    {
        double blk = blocks[0].B - blocks[0].A, all = blocks[^1].B - blocks[0].A;
        return blocks.Count == 1 ? Num.Cm5(all) : $"{blocks.Count}×{Num.Cm5(blk)}+{blocks.Count - 1}×{Num.Cm5(rib)}={Num.Cm5(all)}";
    }

    /// <summary>
    /// Zinxhiri i travetave një herë për drejtim: brezi i plotë te trau, blloqet dhe brinjët në një kuotë, brezi i anës tjetër. Pikat
    /// janë o + w·v (mm reale); me <paramref name="full"/> = false shkruhet vetëm gjatësia, kur teksti i plotë nuk hyn.
    /// </summary>
    static void JoistChain(Drawing d, P2 o, P2 w, double f0, double f1, List<(double A, double B)> blocks, double rib, int sc, double th, bool full, List<Box> texts, double? cross = null)
    {
        foreach (var q in JoistChainDims(o, w, f0, f1, blocks, rib, sc, th, full, texts, cross).Dims) d.Add(q);
    }

    /// <summary>Kuotat e zinxhirit të travetave dhe a bie ndonjë brez anash mbi një tekst tjetër. Teksti i blloqeve rrëshqet larg zinxhirit tjetër (<paramref name="cross"/>) dhe larg shkrimeve.</summary>
    static (List<Dim> Dims, bool Clash) JoistChainDims(P2 o, P2 w, double f0, double f1, List<(double A, double B)> blocks, double rib, int sc, double th, bool full, List<Box> texts, double? cross = null)
    {
        double k = 1.0 / sc; var res = new List<Dim>(); bool clash = false;
        P2 Pt(double v) => (o + w * v) * k;
        bool Busy(Dim q) { var tb = q.TextBox; return texts.Any(x => Math.Min(x.MaxX, tb.MaxX) - Math.Max(x.MinX, tb.MinX) > 0.3 && Math.Min(x.MaxY, tb.MaxY) - Math.Max(x.MinY, tb.MinY) > 0.3); }
        void Edge(double a, double b)
        {
            if (b - a < 1) return;
            string val = Num.Cm5(b - a);
            // brezi i ngushtë te trau: teksti një rresht më lart, mbi vendin e vet (paneli fqinj ka brezin e tij pranë)
            var dm = new Dim(Pt(a), Pt(b), 0, sc, Layers.Dim, val) { Lift = (b - a) * k < TextMetrics.Width(val, th) + 0.6 ? th + 0.7 : 0, TextH = th };
            if (Busy(dm) && new Dim(dm.A, dm.B, 0, sc, Layers.Dim, val) { Lift = th + 0.7, TextH = th } is var up && !Busy(up)) dm = up;
            clash |= Busy(dm);
            res.Add(dm);
        }
        Edge(f0, blocks[0].A);
        var main = new Dim(Pt(blocks[0].A), Pt(blocks[^1].B), 0, sc, Layers.Dim, full ? JoistText(blocks, rib) : Num.Cm5(blocks[^1].B - blocks[0].A)) { TextH = th };
        if (cross is { } cr)
        {
            // kur teksti i plotë s'ka vend të lirë, shkruhet vetëm gjatësia
            double at = (cr - (blocks[0].A + blocks[^1].B) / 2) * k; double Half(Dim q) => TextMetrics.Width(q.Value, th) / 2;
            bool Bad(Dim q) => Math.Abs(q.Shift - at) < Half(q) + 0.6 || Busy(q);
            main = new[] { main, main with { Override = Num.Cm5(blocks[^1].B - blocks[0].A) } }.SelectMany(q => Enumerable.Range(0, 1 + Math.Max(0, (int)((q.B - q.A).Len / 2 - Half(q) - 1))).SelectMany(i => new[] { q with { Shift = i }, q with { Shift = -i } }))
                .FirstOrDefault(q => !Bad(q)) ?? main;
        }
        res.Add(main);
        Edge(blocks[^1].B, f1);
        return (res, clash);
    }

    /// <summary>
    /// Kuota aks–faqe e kolonës: dy segmente "45 | 45"; kur gjysma nuk e nxë tekstin e vet, një kuotë e vetme nga faqja në faqe me
    /// tekstin "25|25" dhe shenjën te aksi, që shifrat të mos bien mbi shenjat dhe mbi aksin.
    /// </summary>
    static void AxisFace(Drawing d, List<P2> pts, double off, int sc, double th)
    {
        if (pts.Count == 3)
        {
            double a = (pts[1] - pts[0]).Len, b = (pts[2] - pts[1]).Len;
            string sa = Num.Cm5(a * sc), sb = Num.Cm5(b * sc);
            if (a < TextMetrics.Width(sa, th) + 0.8 || b < TextMetrics.Width(sb, th) + 0.8)
            {
                var u = (pts[2] - pts[0]).Unit; var dm = new Dim(pts[0], pts[2], off, sc, Layers.Dim, $"{sa}|{sb}") { TextH = th };
                // teksti i lexueshëm nga ana tjetër: radha e shifrave ndjek vizatimin
                if (u.X < -1e-6 || Math.Abs(u.X) <= 1e-6 && u.Y < 0) dm = dm with { Override = $"{sb}|{sa}" };
                // në anën e jashtme, pas vijave ndihmëse (1.5 mm), që shifrat të mos priten prej tyre
                dm = dm with { Lift = dm.Up.Dot(dm.N) * off < 0 ? -(th + 0.6 + 1.8) : 1.2 };
                d.Add(dm);
                var q = pts[1] + u.Perp * off; var tk = (u + u.Perp).Unit * 0.9;
                d.L(q - tk, q + tk, Layers.Dim);
                return;
            }
        }
        Chain(d, pts, off, sc, null, th);
    }

    static readonly Regex CoreMark = new(@"^((?:ASH|LIFT|KAFAZ|CORE|ELEV|BERTH|BËRTH)[A-ZË]*(?:[-_ .]?[A-Z]?\d+)?)[-_ .](?:[NSEWVLPJ]|M?\d+)(?:[-_ .]\d+)*$", RegexOptions.IgnoreCase);

    /// <summary>Kafazi të cilit i takon muri: ai i njohur nga lidhjet, ose emri i përbashkët i mureve "ASH-A1-N-1", "ASH-A1-E-1" → "ASH-A1".</summary>
    internal sealed record PlanOpening(List<P2> P, P2 C, P2 U, string Size);

    /// <summary>
    /// Hapjet drejtkëndore të katit: vendet pa beton të rrethuara nga soletat, trarët dhe muret – si vrimë e soletës ose si cep i lënë bosh
    /// mes dy soletave. Jo pusi i ashensorit, jo vendi i shkallës, jo oborri (brinja mbi 5 m).
    /// </summary>
    internal static List<PlanOpening> OpeningsOf(Floor fl) => Memo.GetValue(fl, f =>
    {
        var res = new List<PlanOpening>(); if (f.Slabs.Count == 0) return res;
        Region2.Set S(IReadOnlyList<P2> q) => Region2.Of(Geo.Area(q.ToList()) >= 0 ? q : q.Reverse().ToList());
        var solid = f.Slabs.Select(s => Region2.Of(s.Holes.Select(h => (IReadOnlyList<P2>)h).Prepend(s.Outer))).Concat(f.Beams.Select(b => S(b.Poly))).Concat(f.Cuts.Select(c => S(c.Poly))).ToList();
        var stairs = f.Stairs.Select(t => t.Poly).ToList(); var cores = f.Cuts.Where(q => !q.Column && CoreOf(q) is not null).GroupBy(CoreOf).Select(g => Geo.BoundsOf(g.SelectMany(q => q.Poly).ToList())).ToList();
        foreach (var l0 in Region2.Union(solid).Where(l => Geo.Area(l) < -0.04e6))
        {
            var l = Geo.Clean(l0); if (l.Count < 3) continue; int m = Enumerable.Range(0, l.Count).MaxBy(i => (l[(i + 1) % l.Count] - l[i]).Len); var u = (l[(m + 1) % l.Count] - l[m]).Unit.Canon; if (Math.Abs(u.Y) > Math.Abs(u.X)) u = new P2(Math.Abs(u.Y), u.Y > 0 ? -u.X : u.X); var v = u.Perp;
            double a0 = l.Min(q => q.Dot(u)), a1 = l.Max(q => q.Dot(u)), b0 = l.Min(q => q.Dot(v)), b1 = l.Max(q => q.Dot(v)), w = a1 - a0, h = b1 - b0;
            if (Math.Min(w, h) < 200 || Math.Max(w, h) > 5000 || -Geo.Area(l) < 0.97 * w * h) continue;
            var c = u * ((a0 + a1) / 2) + v * ((b0 + b1) / 2); if (cores.Any(b => b.Contains(c)) || stairs.Any(t => Geo.Inside(t, c) || Geo.Inside(l, Geo.Centroid(t)))) continue;
            res.Add(new PlanOpening(new() { u * a0 + v * b0, u * a1 + v * b0, u * a1 + v * b1, u * a0 + v * b1 }, c, u, $"{Num.Cm(w)}x{Num.Cm(h)}"));
        }
        return res.OrderByDescending(o => Math.Round(o.C.Y / 100)).ThenBy(o => o.C.X).ToList();
    });
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Floor, List<PlanOpening>> Memo = new();
    internal static string? CoreOf(CutEl c) => c.Column ? null : c.Core ? c.Asm : CoreMark.Match(c.Mark) is { Success: true } m ? m.Groups[1].Value : null;

    /// <summary>Zënia e një elementi: kutia e tij; elementi i pjerrët me kuti të vogla përgjatë vetes, që të mos zërë gjithë zonën përreth.</summary>
    static IEnumerable<Box> Boxes(List<P2> poly)
    {
        if (poly.Count >= 9 || !Skew(poly)) return new[] { Geo.BoundsOf(poly) };
        var u = Enumerable.Range(0, poly.Count).Select(i => poly[(i + 1) % poly.Count] - poly[i]).MaxBy(v => v.Len).Unit; var v = u.Perp;
        double a0 = poly.Min(q => q.Dot(u)), a1 = poly.Max(q => q.Dot(u)), b0 = poly.Min(q => q.Dot(v)), b1 = poly.Max(q => q.Dot(v)), h = Math.Min(b1 - b0, a1 - a0) / 2;
        return SegBoxes(u * (a0 + h * 0.6) + v * ((b0 + b1) / 2), u * (a1 - h * 0.6) + v * ((b0 + b1) / 2), h * 0.75);
    }

    /// <summary>Vendi që zë në plan një kolonë ose mur i prerë: kutia e tij, ose kuti të vogla përgjatë harkut/pjerrësisë.</summary>
    internal static IEnumerable<Box> CutBoxes(List<P2> poly) => Strip(poly) ?? Boxes(poly);

    /// <summary>Brezi i një muri me hark, pjesë pas pjese; null kur konturi nuk është i tillë.</summary>
    static List<Box>? Strip(List<P2> poly)
    {
        int n = poly.Count; if (n < 9 || n % 2 != 0) return null; double area = Math.Abs(Geo.Area(poly)); var bb = Geo.BoundsOf(poly); if (area > 0.5 * bb.W * bb.H) return null;
        var quads = Enumerable.Range(0, n / 2 - 1).Select(i => new List<P2> { poly[i], poly[i + 1], poly[n - 2 - i], poly[n - 1 - i] }).ToList();
        return Math.Abs(quads.Sum(q => Math.Abs(Geo.Area(q))) - area) < 0.01 * area ? quads.Select(q => Geo.BoundsOf(q)).ToList() : null;
    }

    /// <summary>A janë brinjët e poligonit të pjerrëta ndaj fletës (më shumë se 1°).</summary>
    static bool Skew(IReadOnlyList<P2> poly)
    {
        var e = Enumerable.Range(0, poly.Count).Select(i => poly[(i + 1) % poly.Count] - poly[i]).MaxBy(v => v.Len).Unit;
        return Math.Min(Math.Abs(e.X), Math.Abs(e.Y)) > 0.0175;
    }

    /// <summary>Hapësira e brendshme e kafazit (rrethi më i madh që nuk prek muret), kur muret e mbyllin nga të gjitha anët.</summary>
    static (P2 C, double R)? Shaft(List<CutEl> parts)
    {
        var bb = Geo.BoundsOf(parts.SelectMany(x => x.Poly)); (P2 C, double R)? best = null;
        var polys = parts.Select(x => (IReadOnlyList<P2>)x.Poly).ToList();
        for (double x = bb.MinX; x <= bb.MaxX; x += 100)
            for (double y = bb.MinY; y <= bb.MaxY; y += 100)
            {
                var q = new P2(x, y);
                if (polys.Any(p => Geo.Inside(p, q))) continue;
                double rr = polys.Min(p => Geo.DistToPoly(p, q));
                if (best is { } b && b.R >= rr) continue;
                if (Enumerable.Range(0, 8).All(i => polys.Any(p => RayAll(p, q, new P2(1, 0).Rot(i * Math.PI / 4)).Count > 0))) best = (q, rr);
            }
        return best;
    }

    /// <summary>Sa e zënë një etiketë: kutitë e zëna plotësisht, poligonet (betoni, shkallët, trarët) sipas peshës së tyre.</summary>
    static double Cover(P2 at, double w, double h, double rot, List<Box> occupied, List<(List<P2> Poly, double W)> polys)
    {
        // pika çdo ≈ 1.8 mm: shifra vertikale e kuotës (2.5 mm) nuk kalon mes tyre as te etiketa e gjatë
        var u = new P2(1, 0).Rot(rot); var v = u.Perp; double sum = 0; int nx = Math.Max(9, (int)Math.Ceiling(w / 1.8)); const int ny = 4;
        var bb = Geo.BoundsOf(new[] { at - u * (w / 2) - v * (h / 2), at + u * (w / 2) + v * (h / 2), at - u * (w / 2) + v * (h / 2), at + u * (w / 2) - v * (h / 2) }).Inflate(0.3);
        var occ = occupied.Where(o => o.Overlaps(bb)).ToList(); var pl = polys.Where(p => Geo.BoundsOf(p.Poly).Overlaps(bb)).ToList();
        for (int i = 0; i <= nx; i++) for (int j = 0; j <= ny; j++)
        {
            var q = at + u * (w * 1.04 * (i / (double)nx - 0.5)) + v * (h * 1.15 * (j / (double)ny - 0.5));
            if (occ.Any(o => o.Contains(q))) sum += 10;
            foreach (var p in pl) if (Geo.Inside(p.Poly, q)) { sum += p.W; break; }
        }
        return sum * 10 / (nx + 1);
    }

    static IEnumerable<Box> LabelBoxes(P2 at, double w, double h, double rot)
    {
        var u = new P2(1, 0).Rot(rot);
        return Math.Abs(u.Y) < 1e-6 ? new[] { new Box(at.X - w / 2, at.Y - h / 2, at.X + w / 2, at.Y + h / 2) } : SegBoxes(at - u * ((w - h) / 2), at + u * ((w - h) / 2), h / 2);
    }

    /// <summary>
    /// Etiketa pranë një elementi të pjerrët: vendi më i lirë rreth tij, me vijë treguese deri te elementi kur del larg.
    /// <paramref name="gap"/> = hapësira nga elementi; me një pikë të vetme etiketa vihet mbi të.
    /// </summary>
    static void LabelNear(Drawing d, List<P2> poly, string text, double th, List<Box> occupied, List<(List<P2> Poly, double W)> polys, double gap)
    {
        double w = Stadium.Width(text, th), h = Stadium.Height(th); var c = poly.Count == 1 ? poly[0] : Geo.BoundsOf(poly).Center;
        var best = (At: c, Cost: double.MaxValue);
        // etiketa largohet deri 18 mm: vetëm ç'është brenda kësaj rrethine mund ta mbulojë
        double far = Geo.BoundsOf(poly) is var pb && poly.Count > 1 ? (new P2(pb.W, pb.H)).Len / 2 + Math.Abs(gap) + 44 + w + h : 0; var zone = new Box(c.X - far, c.Y - far, c.X + far, c.Y + far);
        var occ = occupied.FindAll(o => o.Overlaps(zone)); var pls = polys.FindAll(p => Geo.BoundsOf(p.Poly).Overlaps(zone));
        if (poly.Count > 1)
            // brenda 18 mm gjithçka është e zënë: kërkohet edhe më larg, etiketa lidhet me vijën treguese
            for (double r = 0; r <= (best.Cost < 100 || r <= 18 ? 18 : 42); r += 1.5)
                for (int a = 0; a < 24; a++)
                {
                    var dir = new P2(1, 0).Rot(a * Math.PI / 12);
                    // etiketa prek nga jashtë elementin në drejtimin dir, pastaj largohet r
                    double el = poly.Max(q => (q - c).Dot(dir)), lab = Math.Min(Math.Abs(dir.X) < 1e-9 ? 1e9 : w / 2 / Math.Abs(dir.X), Math.Abs(dir.Y) < 1e-9 ? 1e9 : h / 2 / Math.Abs(dir.Y));
                    var at = c + dir * (el + gap + lab + r);
                    double cost = Cover(at, w, h, 0, occ, pls) + r * 0.9 + (dir.Y < -0.3 ? 0.6 : 0) + (Math.Abs(dir.X) > 0.9 ? 0.3 : 0);
                    if (cost < best.Cost - 1e-9) best = (at, cost);
                }
        // vija treguese nga buza e etiketës te pika më e afërt e elementit
        if (poly.Count > 1)
        {
            var near = Enumerable.Range(0, poly.Count).Select(i => Foot(poly[i], poly[(i + 1) % poly.Count], best.At)).MinBy(q => (q - best.At).Len);
            var v = near - best.At; double edge = Math.Min(Math.Abs(v.X) < 1e-9 ? 1e9 : w / 2 / Math.Abs(v.X), Math.Abs(v.Y) < 1e-9 ? 1e9 : h / 2 / Math.Abs(v.Y));
            if (edge < 1 && v.Len * (1 - edge) > 2.2) { d.Add(new Line(best.At + v * edge, near, Layers.Thin) { Lead = true }); d.Add(new Circle(near, 0.35, Layers.Text) { Fill = true, Lead = true }); }
        }
        Stadium.Draw(d, best.At, text, th, Layers.Text);
        occupied.AddRange(LabelBoxes(best.At, w, h, 0));
    }

    internal static P2 Foot(P2 a, P2 b, P2 q) { var v = b - a; double t = v.Len < 1e-9 ? 0 : Math.Clamp((q - a).Dot(v) / v.Dot(v), 0, 1); return a + v * t; }

    /// <summary>Etiketa e një muri të pjerrët: paralele me të, jashtë faqes, në anën dhe vendin më të lirë përgjatë tij.</summary>
    /// <summary>Etiketa e murit me hark: jashtë harkut, te mesi i tij, paralele me tangjenten atje.</summary>
    static void LabelArc(Drawing d, List<P2> band, string text, double th, List<Box> occupied, List<(List<P2> Poly, double W)> polys)
    {
        // shiriti: gjysma e parë njëra faqe, gjysma e dytë tjetra (e kthyer)
        int n = band.Count / 2; double w = Stadium.Width(text, th), h = Stadium.Height(th); var best = (At: default(P2), Rot: 0.0, Cost: double.MaxValue);
        foreach (var f in new[] { 0.5, 0.35, 0.65, 0.2, 0.8 })
            foreach (var r in new[] { 0.0, 4.0 })
                foreach (int side in new[] { 0, 1 })
                {
                    int i = Math.Clamp((int)Math.Round(f * (n - 1)), 1, n - 2);
                    P2 a = band[i], b = band[2 * n - 1 - i], q = side == 0 ? a : b, outN = (side == 0 ? a - b : b - a).Unit;
                    var t = (band[i + 1] - band[i - 1]).Unit.Canon; var c = band[0] + (band[n - 1] - band[0]) * 0.5;
                    bool convex = (q - c).Dot(outN) > 0;
                    double sag = (Math.Abs((band[0] - a).Dot(t)) is var half && half > 0 ? Math.Abs((band[0] - a).Dot(outN)) * Math.Pow(Math.Min(1, w / 2 / half), 2) : 0);
                    var at = q + outN * (1.2 + h / 2 + r + (convex ? 0 : sag)); double rot = Math.Atan2(t.Y, t.X);
                    double cost = Cover(at, w, h, rot, occupied, polys) + Math.Abs(f - 0.5) * 4 + r + (convex ? 0 : 0.5);
                    if (cost < best.Cost - 1e-9) best = (at, rot, cost);
                }
        if (best.Cost >= 10) { LabelNear(d, band, text, th, occupied, polys, 1); return; }
        Stadium.Draw(d, best.At, text, th, Layers.Text, best.Rot); occupied.AddRange(LabelBoxes(best.At, w, h, best.Rot));
    }

    static void LabelAlong(Drawing d, List<P2> pts, P2 u, string text, double th, List<Box> occupied, List<(List<P2> Poly, double W)> polys)
    {
        var v = u.Perp; double a0 = pts.Min(q => q.Dot(u)), a1 = pts.Max(q => q.Dot(u)), b0 = pts.Min(q => q.Dot(v)), b1 = pts.Max(q => q.Dot(v));
        double w = Stadium.Width(text, th), h = Stadium.Height(th), rot = Math.Atan2(u.Y, u.X), mid = (a0 + a1) / 2, slack = Math.Max(0, (a1 - a0 - w) / 2);
        var best = (At: default(P2), Cost: double.MaxValue);
        var zone = Geo.BoundsOf(pts).Inflate(8 + w + h); var occ = occupied.FindAll(o => o.Overlaps(zone)); var pls = polys.FindAll(p => Geo.BoundsOf(p.Poly).Overlaps(zone));
        foreach (var f in new[] { 0, 0.15, -0.15, 0.3, -0.3, 0.5, -0.5, 0.75, -0.75, 1, -1 })
            foreach (var (side, r) in new[] { (1, 0.0), (-1, 0.0), (1, 4.0), (-1, 4.0) })
            {
                var at = u * (mid + f * slack) + v * (side > 0 ? b1 + 1.2 + h / 2 + r : b0 - 1.2 - h / 2 - r);
                double cost = Cover(at, w, h, rot, occ, pls) + Math.Abs(f) * 2 + r + (side < 0 ? 0.2 : 0);
                if (cost < best.Cost - 1e-9) best = (at, cost);
            }
        if (best.Cost >= 10) { LabelNear(d, pts, text, th, occupied, polys, 1); return; }     // mbi kuotë ose etiketë tjetër: më mirë larg, me vijë treguese
        Stadium.Draw(d, best.At, text, th, Layers.Text, rot);
        occupied.AddRange(LabelBoxes(best.At, w, h, rot));
    }

    /// <summary>Pllakat me zbrazëti: vijat e fugave çdo 1.20 m pingul me drejtimin e punës.</summary>
    static void Planks(Drawing d, Box clear, int sc)
    {
        double k = 1.0 / sc;
        bool alongY = clear.W >= clear.H;   // pllakat punojnë në drejtimin e shkurtër
        double a0 = alongY ? clear.MinX : clear.MinY, a1 = alongY ? clear.MaxX : clear.MaxY;
        for (double v = a0 + 1200; v < a1 - 100; v += 1200)
            if (alongY) d.L(new P2(v * k, clear.MinY * k), new P2(v * k, clear.MaxY * k), Layers.PlanBlock);
            else d.L(new P2(clear.MinX * k, v * k), new P2(clear.MaxX * k, v * k), Layers.PlanBlock);
    }

    /// <summary>Rombi i vizatuar: kutia e zënë dhe sa larg qendrës arrijnë shigjetat (mm letre) sipas drejtimit dhe pingul.</summary>
    public sealed record Mark(Box Box, double ReachDir, double ReachPerp);

    /// <summary>
    /// Rombi i soletës: marka sipër, h poshtë, kuota (kur është në kuotë tjetër) nën të; shigjetat e drejtimit të punës
    /// sipas drejtimit të panelit <paramref name="dir"/>: 1 = sipas dir, 2 = pingul, 3 = dy drejtime, 0 = pa shigjeta.
    /// <paramref name="len1"/>, <paramref name="len2"/> = dritat e panelit (mm letre) sipas dir dhe pingul.
    /// </summary>
    static (double Hx, double Hy) MarkHalf(string top, string bot) => (Math.Max(TextMetrics.Width(top, 2.6, true), TextMetrics.Width(bot, MinText)) / 2 + 3.8, 5.4);

    static Mark SlabMark(Drawing d, P2 c, string top, string bot, string extra, int ways, double len1, double len2, P2 dir, Func<P2, P2, double, double>? room = null)
    {
        var (hx, hy) = MarkHalf(top, bot);
        var pts = new List<P2> { c + new P2(hx, 0), c + new P2(0, hy), c + new P2(-hx, 0), c + new P2(0, -hy) };
        d.Add(new Hatch(pts, Layers.PlanMask));
        d.Add(new PLine(pts, true, Layers.Text));
        d.L(c + new P2(-hx * 0.55, 0), c + new P2(hx * 0.55, 0), Layers.Thin);
        d.T(c + new P2(0, 0.7), 2.6, top, Layers.Text, HA.Center, VA.Bottom, 0, true);
        d.T(c - new P2(0, 0.7), MinText, bot, Layers.Text, HA.Center, VA.Top);
        var bx = new Box(c.X - hx, c.Y - hy, c.X + hx, c.Y + hy); var level = Box.Empty;
        if (extra.Length > 0)
        {
            var t = d.T(c - new P2(0, hy + 0.8), MinText, extra, Layers.Text, HA.Center, VA.Top, 0, true);
            bx.Add(c - new P2(t.Width / 2, hy + 3.7)); bx.Add(c - new P2(-t.Width / 2, hy + 3.7));
            t.Extend(ref level);
        }
        // sa larg shtrihet rombi sipas një drejtimi u: |x|/hx + |y|/hy = 1
        double Ext(P2 u) => 1 / (Math.Abs(u.X) / hx + Math.Abs(u.Y) / hy);
        var perp = dir.Perp;
        double e1 = Ext(dir), e2 = Ext(perp);
        double a1 = Math.Min(6, Math.Max(0, len1 / 2 - e1 - 2)), a2 = Math.Min(5, Math.Max(0, len2 / 2 - e2 - 2));
        double r1 = e1, r2 = e2;
        void Arrow(P2 from, P2 u, double len)
        {
            // shigjeta që do të kalonte mbi kuotën poshtë rombit nis pas saj
            double skip = 0;
            if (extra.Length > 0) for (double s = 0; s <= len; s += 0.25) if (level.Contains(from + u * s) || level.Contains(from + u * s + u.Perp * 0.5) || level.Contains(from + u * s - u.Perp * 0.5)) skip = s + 0.6;
            if (room is not null) len = room(from, u, len);
            from += u * skip; len -= skip;
            if (len < 2) return;
            var tip = from + u * len;
            var n = u.Perp * 0.55;
            var tri = new List<P2> { tip, tip - u * 1.6 + n, tip - u * 1.6 - n };
            d.Add(new Line(from, tip, Layers.Text) { Fix = true });
            d.Add(new Hatch(tri, Layers.Text) { Fix = true });
            d.Add(new PLine(tri, true, Layers.Text) { Fix = true });
            bx.Add(tip + n); bx.Add(tip - n);
        }
        if (ways is 1 or 3) { Arrow(c + dir * e1, dir, a1); Arrow(c - dir * e1, dir * -1, a1); if (a1 >= 2) r1 = e1 + a1; }
        if (ways is 2 or 3) { Arrow(c + perp * e2, perp, a2); Arrow(c - perp * e2, perp * -1, a2); if (a2 >= 2) r2 = e2 + a2; }
        // rombi me tekstin e poshtëm (kuota) shtrihet edhe poshtë
        if (extra.Length > 0) r2 = Math.Max(r2, Math.Abs(perp.Y) > 0.5 ? hy + 3.9 : r2);
        return new Mark(bx, r1, r2);
    }

    /// <summary>
    /// Krahu i shkallës: vijat e ngjitjeve pingul me shtegun, shigjeta e ngjitjes (pika te fillimi, maja te fundi), marka dhe
    /// "n × h/b" (ngjitje × lartësi / shkelje); pushimi: kuota e tij.
    /// </summary>
    static void Stair(Drawing d, StairEl t, double k, List<Box> occupied, Floor fl, bool bare = false)
    {
        var poly = t.Poly.Select(q => q * k).ToList();
        d.Add(new PLine(poly, true, Layers.PlanEdge));
        var bb = Geo.BoundsOf(poly);
        if (t.Steps <= 1)
        {
            var c = InteriorPoint(poly);
            // trau i supozuar zë një rrip te skaji: kuota del në mes të pjesës që mbetet
            foreach (var sb in fl.Supposed)
            {
                var o = sb.Select(q => q * k).ToList(); var bm = (o[0] + o[2]) * 0.5;
                if (!Geo.Inside(poly, bm)) continue;
                var away = (c - bm) - (o[1] - o[0]).Unit * (c - bm).Dot((o[1] - o[0]).Unit);
                var moved = c + (away.Len > 1e-6 ? away.Unit : default) * ((o[2] - o[1]).Len / 2);
                if (Geo.Inside(poly, moved)) c = moved;
            }
            // sipas madhësisë: e zakonshmja, pastaj më e vogla; te secila vendi i lirë më i afërt brenda pushimit
            string lt = Num.Level(t.Z0); double lh = TightText; Box LevelAt(P2 q, double h) { double w = TextMetrics.Width(lt, h, true) / 2 + 0.3; return new(q.X - w, q.Y - h / 2 - 0.3, q.X + w, q.Y + h / 2 + 0.3); }
            foreach (double h in new[] { MinText, 2.1, TightText })
            {
                double w = TextMetrics.Width(lt, h, true) / 2;
                bool Ok(P2 q) => new[] { -w, w }.All(x => new[] { -h / 2, h / 2 }.All(y => Geo.Inside(poly, q + new P2(x, y)))) && !occupied.Any(o => o.Overlaps(LevelAt(q, h), 0.1));
                if (Ok(c)) { lh = h; break; }
                var free = Enumerable.Range(0, 200).Select(i => new P2(bb.MinX + bb.W * ((i % 20 + 0.5) / 20), bb.MinY + bb.H * ((i / 20 + 0.5) / 10))).Where(Ok).ToList();
                if (free.Count > 0) { c = free.MinBy(q => (q - c).Len); lh = h; break; }
            }
            d.T(c, lh, lt, Layers.Text, HA.Center, VA.Middle, 0, true);
            occupied.Add(LevelAt(c, lh));
            return;
        }
        if (t.Path is { Count: > 2 })
        {
            CurvedStair(d, t, k, poly, occupied, fl);
            return;
        }
        var a = t.From * k; var b = t.To * k;
        var u = (b - a).Unit; var n = u.Perp; double len = (b - a).Len;
        (P2, P2)? Across(P2 q) => Chord(poly, q, n);
        for (int i = 0; i < t.Steps; i++)
            if (Across(a + u * (len * i / (t.Steps - 1))) is { } ch) d.L(ch.Item1, ch.Item2, Layers.Thin);
        // shtegu i ngjitjes
        d.L(a, b, Layers.Text);
        d.Add(new Circle(a, 0.5, Layers.Text) { Fill = true });
        var tri = new List<P2> { b, b - u * 1.8 + n * 0.6, b - u * 1.8 - n * 0.6 };
        d.Add(new Hatch(tri, Layers.Text)); d.Add(new PLine(tri, true, Layers.Text));
        double rot = Math.Atan2(u.Y, u.X); var ur = u; var nr = n;
        if (rot > Math.PI / 2 + 1e-6 || rot <= -Math.PI / 2 + 1e-6) { rot += Math.PI; ur = u * -1; nr = n * -1; }
        double rh = (t.Z1 - t.Z0) / t.Steps, tr = len / k / (t.Steps - 1);
        var mid = (a + b) / 2;
        // krahu i shkurtër: marka mbi shteg dhe ngjitjet nën të, që teksti të mos dalë jashtë krahut
        string mark = t.Mark, dim = $"{t.Steps}×{Num.Step(rh)}/{Num.Step(tr)}";
        // madhësia: një rresht mbi shteg ose dy rreshta (marka mbi, ngjitjet nën), sa hyn në gjatësinë dhe gjysmën e gjerësisë së krahut
        double half = Across(mid) is { } cw ? Math.Min((cw.Item1 - mid).Len, (cw.Item2 - mid).Len) - 0.8 : MinText;
        double h1 = Math.Min(FitText($"{mark}  {dim}", len - 1, true, 0.1), half), h2 = Math.Min(FitText(TextMetrics.Width(mark, 1, true) > TextMetrics.Width(dim, 1, true) ? mark : dim, len - 1, true, 0.1), half);
        bool one = bare || h1 >= TightText && h1 >= h2 - 0.3; double th = Math.Clamp(bare ? Math.Min(FitText(mark, len - 1, true), half) : one ? h1 : h2, TightText, MinText);
        if (!bare && TextMetrics.Width(dim, 1.8, true) > len + 0.5 && ShortFlight(d, t, poly, k, a, b, mark, dim, occupied, fl)) { StartLevel(d, t, a, u, k, occupied, fl); return; }
        // një kuotë ose një shkrim tjetër mbi krah: teksti rrëshqet përgjatë shtegut, pastaj zvogëlohet pak
        List<Text> Labels(double s, double h)
        {
            var c = mid + ur * s; var l = new List<Text> { new(c + nr * 0.8, h, one && !bare ? $"{mark}  {dim}" : mark, Layers.Text, HA.Center, VA.Bottom, rot, true) };
            if (!one) l.Add(new(c - nr * 0.8, h, dim, Layers.Text, HA.Center, VA.Top, rot, true));
            return l;
        }
        static Box BoxAll(IEnumerable<Text> l) { var bx = Box.Empty; foreach (var q in l) q.Extend(ref bx); return bx; }
        var words = d.Items.OfType<Dim>().Select(q => q.TextBox).Concat(d.Items.OfType<Text>().Select(q => BoxAll(new[] { q }))).Where(q => q.Overlaps(Geo.BoundsOf(poly), 0)).ToList();
        var labels = new[] { th, 2.1, TightText }.Where(h => h <= th).Distinct().SelectMany(h =>
        {
            double slack = (len - 1 - Labels(0, h).Max(q => TextMetrics.Width(q.S, h, true))) / 2;
            return Enumerable.Range(0, 1 + Math.Max(0, (int)(slack / 0.5))).SelectMany(i => i == 0 ? new[] { 0.0 } : new[] { i * 0.5, -i * 0.5 }).Select(s => Labels(s, h));
        }).FirstOrDefault(l => l.All(q => !words.Any(w => w.Overlaps(BoxAll(new[] { q }), 0.1)))) ?? Labels(0, th);
        foreach (var q in labels) d.Add(q);
        occupied.Add(BoxAll(labels));
        if (bare) return;     // plani i armimit: vetëm marka, që shufrat e hapjes të kenë vend
        if (FromFloor(t, fl) && !FromLanding(t, a, u, k, fl)) CutMark(d, t, poly, a, u, len, labels.Select(q => BoxAll(new[] { q })).Concat(words).ToList());
        StartLevel(d, t, a, u, k, occupied, fl);
    }

    /// <summary>Korda e konturit nëpër q në drejtimin n (pikat më të afërta në të dy anët).</summary>
    static (P2, P2)? Chord(List<P2> poly, P2 q, P2 n)
    {
        var hits = RayAll(poly, q, n).Concat(RayAll(poly, q, n * -1)).ToList();
        var pos = hits.Where(h => (h - q).Dot(n) > 1e-6).OrderBy(h => (h - q).Dot(n)).FirstOrDefault();
        var neg = hits.Where(h => (h - q).Dot(n) < -1e-6).OrderByDescending(h => (h - q).Dot(n)).FirstOrDefault();
        return hits.Count >= 2 && pos != default && neg != default ? (neg, pos) : null;
    }

    /// <summary>Krahu i lakuar: shkelësit pingul me vijën e ecjes (radialë te helikoidalja), vija e ecjes me shigjetë.</summary>
    static void CurvedStair(Drawing d, StairEl t, double k, List<P2> poly, List<Box> occupied, Floor fl)
    {
        var pts = t.Path!.Select(q => q * k).ToList();
        var cum = new List<double> { 0 };
        for (int i = 1; i < pts.Count; i++) cum.Add(cum[^1] + (pts[i] - pts[i - 1]).Len);
        double L = cum[^1];
        if (L < 1e-6) return;
        P2 At(double s)
        {
            s = Math.Clamp(s, 0, L);
            int i = Math.Max(0, cum.FindLastIndex(c => c <= s)); if (i >= pts.Count - 1) i = pts.Count - 2;
            double l = cum[i + 1] - cum[i];
            return pts[i] + (pts[i + 1] - pts[i]) * (l > 0 ? (s - cum[i]) / l : 0);
        }
        P2 Tan(double s) { double h = Math.Min(L / 50, 0.5); var v = At(s + h) - At(s - h); return v.Len > 1e-9 ? v.Unit : (pts[1] - pts[0]).Unit; }
        // ngritja e parë dhe e fundit janë vetë skajet e konturit
        for (int i = 1; i < t.Steps - 1; i++)
        {
            double s = L * i / (t.Steps - 1);
            if (Chord(poly, At(s), Tan(s).Perp) is { } ch) d.L(ch.Item1, ch.Item2, Layers.Thin);
        }
        d.Add(new PLine(pts, false, Layers.Text));
        d.Add(new Circle(pts[0], 0.5, Layers.Text) { Fill = true });
        var b = pts[^1]; var u = Tan(L); var n = u.Perp;
        var tri = new List<P2> { b, b - u * 1.8 + n * 0.6, b - u * 1.8 - n * 0.6 };
        d.Add(new Hatch(tri, Layers.Text)); d.Add(new PLine(tri, true, Layers.Text));
        var um = Tan(L / 2); double rot = Math.Atan2(um.Y, um.X); var nr = um.Perp;
        if (rot > Math.PI / 2 + 1e-6 || rot <= -Math.PI / 2 + 1e-6) { rot += Math.PI; nr = nr * -1; }
        double rh = (t.Z1 - t.Z0) / t.Steps, tr = L / k / Math.Max(1, t.Steps - 1);
        string cd = $"{t.Steps}×{Num.Step(rh)}/{Num.Step(tr)}", ct = $"{t.Mark}  {cd}"; var mid = At(L / 2);
        // një rresht mbi vijën e ecjes; kur harku e nxjerr jashtë krahut, marka mbi vijë dhe ngritjet nën të
        var one = new List<Text> { new(mid + nr * 0.8, FitText(ct, L * 0.6, true), ct, Layers.Text, HA.Center, VA.Bottom, rot, true) };
        List<Text> Two(double h) => new() { new(mid + nr * 0.8, h, t.Mark, Layers.Text, HA.Center, VA.Bottom, rot, true), new(mid - nr * 0.8, h, cd, Layers.Text, HA.Center, VA.Top, rot, true) };
        var put = new[] { one, Two(MinText), Two(2.1), Two(TightText) }.FirstOrDefault(l => l.All(q => TextQuad(q)!.All(c => Geo.Inside(poly, c)))) ?? one;
        var tb = Box.Empty; foreach (var q in put) { d.Add(q); q.Extend(ref tb); } occupied.Add(tb);
        // te erashkat e vogla shkrimi zë gjithë krahun: vija del vetëm kur ka vend (vija e ecjes ≥ 3.5 cm në fletë)
        if (L >= 35 && FromFloor(t, fl) && !FromLanding(t, pts[0], Tan(0), k, fl))
        {
            var words = d.Items.OfType<Dim>().Select(q => q.TextBox).Concat(d.Items.OfType<Text>().Select(q => { var bx = Box.Empty; q.Extend(ref bx); return bx; })).Where(q => q.Overlaps(Geo.BoundsOf(poly), 0)).ToList();
            CutMark(d, t, poly, f => (At(L * f), Tan(L * f)), L, words);
        }
        StartLevel(d, t, pts[0], Tan(0), k, occupied, fl);
    }

    /// <summary>Rampa: shigjeta poshtë pjerrësisë nga skaji i sipërm te i poshtmi, kuotat në skaje, "RAMPË R1 i=16.5% h=25".</summary>
    static void Ramp(Drawing d, SlabEl s, Floor fl, double k, List<Box> occupied)
    {
        // shkrimet e planit dhe etiketat me kornizë (kolonat, rombat) që janë vënë tashmë
        var taken = d.Items.Where(x => x is Text or Dim).Select(TextQuad).OfType<P2[]>().Concat(d.Items.OfType<Hatch>().Where(h => h.Layer == Layers.PlanMask && h.Boundary.Count >= 4).Select(h => Around(h.Boundary))).ToList();
        if (s.Ramp is { Arc: not null } ac) { occupied.AddRange(RampSheet.ArcMarks(d, ac, (x, w) => ac.PlanAt(x, w) * k, taken)); return; }
        var poly = s.Outer.Select(q => q * k).ToList();
        var dn = s.Down.Len < 1e-9 ? new P2(0, -1) : s.Down.Unit; var n = dn.Perp;
        var c = InteriorPoint(poly);
        double t0 = poly.Min(q => (q - c).Dot(dn)), t1 = poly.Max(q => (q - c).Dot(dn)), span = t1 - t0;
        if (span < 5) return;
        double End(double x) => Math.Min(x * span, 6);
        // rampa me disa soleta në model: shënimi vetëm te e para; thyerjet e kalimeve me kuotat e tyre
        if (s.Ramp is { } rc && rc.Ids[0] != s.Id && rc.Ids.Count > 1) { Arrow(c + dn * (t0 + End(0.12)), c + dn * (t1 - End(0.12))); return; }
        if (s.Ramp is { } rp)
            for (int j = 1; j < rp.Prof.Count; j++)
            {
                var t = rp.Prof.Top[j]; var q0 = rp.PlanAt(t.X, -rp.B / 2) * k; var q1 = rp.PlanAt(t.X, rp.B / 2) * k;
                d.L(q0, q1, Layers.Text);
                var side = q0 + (q1 - q0).Unit * 4.4 + rp.Up * (j == 1 ? 2.0 : -2.0);
                var tb = Box.Empty; var tx = d.T(side, MinText, Num.Level(rp.ZBot + t.Y), Layers.Text, HA.Center, VA.Middle, 0, true); tx.Extend(ref tb); occupied.Add(tb); taken.Add(TextQuad(tx)!);
            }
        string slope = $"i={s.Ramp?.SlopeText ?? Num.F((s.Z - s.ZLow) / Math.Max(1, span / k) * 100, "0.#")}%", name = $"RAMPË {s.Mark}", thick = $"h={Num.Cm(s.H)}", top = Num.Level(s.Z), low = Num.Level(s.ZLow);
        double half = Math.Min(-poly.Min(q => (q - c).Dot(n)), poly.Max(q => (q - c).Dot(n)));
        // shkrimet pa kuota të përmbysura: gjatë pjerrësisë (along) dhe gjatë skajit (edge)
        (double R, P2 Up) Read(P2 u) { double a = Math.Atan2(u.Y, u.X); var up = u.Perp; if (a > Math.PI / 2 + 1e-6 || a <= -Math.PI / 2 + 1e-6) { a += Math.PI; up = up * -1; } return (a, up); }
        var (along, nr) = Read(dn); var (edge, ne) = Read(n);
        Text Tx(P2 at, string q, VA va, double rot, bool bold = true) => new(at, MinText, q, Layers.Text, HA.Center, va, rot, bold);
        double Deep(string q) => (Math.Abs(dn.X) * TextMetrics.Width(q, MinText, true) + Math.Abs(dn.Y) * MinText) / 2;     // gjysma e kuotës horizontale sipas pjerrësisë
        // vendosjet me radhë: në një rresht me kuotat në skaje; në dy rreshta; kuotat gjatë skajeve anash; rampa e shkurtër – shkrimi tërthor
        (List<Text> T, P2 Hi, P2 Lo) Lay(int mode, double by, double sh = 0)
        {
            var o = c + n * by; P2 At(double t, double w = 0) => o + dn * t + n * w;
            if (mode == 0)
            {
                P2 hi = At(t0 + End(0.12)), lo = At(t1 - End(0.12)), mid = (hi + lo) / 2 + dn * sh;
                return (new() { Tx(mid + nr * 0.9, $"{name}   {slope}", VA.Bottom, along), Tx(mid - nr * 0.9, thick, VA.Top, along, false), Tx(hi - dn, top, VA.Middle, 0), Tx(lo + dn * 2, low, VA.Middle, 0) }, hi, lo);
            }
            if (mode == 1)
            {
                double a = t0 + 0.8 + Deep(top), b = t1 - 0.8 - Deep(low); P2 hi = At(a + Deep(top) + 0.6), lo = At(b - Deep(low) - 0.6), mid = (hi + lo) / 2;
                if ((lo - hi).Dot(dn) < 4) { hi = At(t0 + 1); lo = At(t1 - 1); mid = (hi + lo) / 2; }
                mid += dn * sh;
                return (new() { Tx(mid + nr * 0.9, slope, VA.Bottom, along), Tx(mid + nr * (0.9 + 1.5 * MinText), name, VA.Bottom, along), Tx(mid - nr * 0.9, thick, VA.Top, along, false), Tx(At(a), top, VA.Middle, 0), Tx(At(b), low, VA.Middle, 0) }, hi, lo);
            }
            double wt = TextMetrics.Width(top, MinText, true) / 2, wl = TextMetrics.Width(low, MinText, true) / 2, sd = by > 0 ? -1 : 1; var mc = At((t0 + t1) / 2 + sh);
            P2 OnEdge(double t, double w) => c + dn * t + n * w;
            if (mode is 2 or 3 or 6 or 7)
            {
                double s2 = mode is 2 or 6 ? sd : -sd, s3 = mode >= 6 ? -s2 : s2;     // rampa shumë e shkurtër: dy kuotat në anë të kundërta
                return (new() { Tx(mc + nr * 0.9, slope, VA.Bottom, along), Tx(mc + nr * (0.9 + 1.5 * MinText), name, VA.Bottom, along), Tx(mc - nr * 0.9, thick, VA.Top, along, false),
                                Tx(OnEdge(t0 + 1.0 + MinText / 2, s2 * (half - wt - 1.5)), top, VA.Middle, edge), Tx(OnEdge(t1 - 1.0 - MinText / 2, s3 * (half - wl - 1.5)), low, VA.Middle, edge) }, At(t0 + 1.2), At(t1 - 1.2));
            }
            string second = $"{slope}  {thick}"; double wide = Math.Max(TextMetrics.Width(name, MinText, true), TextMetrics.Width(second, MinText, true)) / 2; var ar = n * (-sd * (wide + 2)); double lev = Math.Min(half - 1, wide + 4 + 2 * Math.Max(wt, wl));
            return (new() { Tx(mc + ne * 0.5, name, VA.Bottom, edge), Tx(mc - ne * 0.5, second, VA.Top, edge),
                            Tx(OnEdge(t0 + 1.0 + MinText / 2, sd * (lev - wt)), top, VA.Middle, edge), Tx(OnEdge(t1 - 1.0 - MinText / 2, mode == 4 ? sd * (lev - wl) : -sd * (lev - wl)), low, VA.Middle, edge) }, At(t0 + 1.2) + ar, At(t1 - 1.2) + ar);
        }
        double Bad(List<Text> l)
        {
            var q = l.Select(x => TextQuad(x)!).ToList(); double bad = 0;
            for (int i = 0; i < q.Count; i++) { if (taken.Any(o => QuadsMeet(q[i], o, -0.3)) || q.Take(i).Any(o => QuadsMeet(q[i], o, -0.3))) bad += 2; if (q[i].Any(v => !Geo.Inside(poly, v))) bad += 1; }
            return bad;
        }
        var tries = new List<(int Mode, double By)> { (0, 0), (1, 0), (2, 0), (3, 0) };
        foreach (double w in new[] { 6.0, -6, 12, -12, 18, -18 }) if (Math.Abs(w) < half - 4) foreach (int m in new[] { 0, 1, 2, 3 }) tries.Add((m, w));
        tries.AddRange(new[] { (4, 0.0), (5, 0), (4, 1), (5, 1), (6, 0), (7, 0) });
        var best = (Bad: double.MaxValue, L: (T: new List<Text>(), Hi: c, Lo: c));
        foreach (var (m, by) in tries) { var l = Lay(m, by); double bad = Bad(l.T); if (bad < best.Bad - 1e-9) best = (bad, l); if (bad < 1) break; }
        // rampa e gjatë mbi trarë: shkrimi kalon te fusha tjetër e saj
        if (best.Bad >= 1)
            foreach (double sh in Enumerable.Range(1, 8).SelectMany(i => new[] { i * 5.0, -i * 5.0 }).Where(x => Math.Abs(x) < span / 2 - 4))
            {
                foreach (var (m, by) in tries.Where(x => x.Mode < 4)) { var l = Lay(m, by, sh); double bad = Bad(l.T); if (bad < best.Bad - 1e-9) best = (bad, l); if (bad < 1) break; }
                if (best.Bad < 1) break;
            }
        // copa e shkurtër ku shkrimet nuk kanë vend: nuk përsëritet kuota që e shkruan rampa ngjitur ose vetë plani
        if (best.Bad >= 2)
        {
            bool Shown(double z) => Num.Level(z) == Num.Level(fl.Z) || fl.Slabs.Any(o => !ReferenceEquals(o, s) && o.Ramp is { } q && Num.Level(z) is var t && (Num.Level(q.ZBot) == t || Num.Level(q.ZTop) == t));
            bool a = Shown(s.Z), b = Shown(s.ZLow);
            foreach (var (noTop, noLow) in new[] { (false, b), (a, false), (a, b) }.Where(x => x.Item1 || x.Item2))
            {
                foreach (var (m, by) in tries) { var l = Lay(m, by); if (noTop) l.T.Remove(l.T.First(x => x.S == top)); if (noLow) l.T.Remove(l.T.Last(x => x.S == low)); double bad = Bad(l.T); if (bad < best.Bad - 1.5) best = (bad, l); if (bad < 1) break; }
                if (best.Bad < 1) break;
            }
        }
        Arrow(best.L.Hi, best.L.Lo);
        foreach (var t in best.L.T) { d.Add(t); var bx = Box.Empty; t.Extend(ref bx); occupied.Add(bx); }
        occupied.Add(Geo.BoundsOf(new[] { best.L.Hi, best.L.Lo }).Inflate(1));

        void Arrow(P2 hi, P2 lo)
        {
            d.L(hi, lo, Layers.Text);
            var tri = new List<P2> { lo, lo - dn * 2.2 + n * 0.8, lo - dn * 2.2 - n * 0.8 };
            d.Add(new Hatch(tri, Layers.Text)); d.Add(new PLine(tri, true, Layers.Text));
        }
    }

    /// <summary>Shkrimi pranë një rrethi (pilota) kur vendet ngjitur janë zënë: vendi i lirë më i afërt, me vijë treguese deri te rrethi.</summary>
    static void TextNear(Drawing d, P2 c, double rr, double w, double h, List<Box> occupied, Action<P2> draw)
    {
        Box At(P2 q) => new(q.X - w / 2, q.Y - h / 2, q.X + w / 2, q.Y + h / 2); var best = (At: c, Hit: int.MaxValue);
        for (double r = 1.5; r <= 14 && best.Hit > 0; r += 1.5)
            for (int a = 0; a < 24; a++)
            {
                var u = new P2(1, 0).Rot(a * Math.PI / 12); double lab = Math.Min(Math.Abs(u.X) < 1e-9 ? 1e9 : w / 2 / Math.Abs(u.X), Math.Abs(u.Y) < 1e-9 ? 1e9 : h / 2 / Math.Abs(u.Y)); var q = c + u * (rr + r + lab);
                int hit = occupied.Count(o => o.Overlaps(At(q), 0.3)); if (hit < best.Hit) best = (q, hit); if (hit == 0) break;
            }
        var v = c - best.At; double edge = Math.Min(Math.Abs(v.X) < 1e-9 ? 1e9 : (w / 2 + 0.4) / Math.Abs(v.X), Math.Abs(v.Y) < 1e-9 ? 1e9 : (h / 2 + 0.4) / Math.Abs(v.Y));
        if (edge < 1 && v.Len * (1 - edge) - rr > 1) d.Add(new Line(best.At + v * edge, c - v.Unit * rr, Layers.Thin) { Lead = true });
        draw(best.At); occupied.Add(At(best.At));
    }

    /// <summary>Vendos etiketën në vendin e parë të lirë; kur s'ka asnjë, aty ku mbulon më pak – ose me <paramref name="far"/>, kur mbulimi do të lexohej keq.</summary>
    static void Place(Drawing d, P2[] cands, double w, double h, List<Box> occupied, Action<P2> draw, Action? far = null)
    {
        foreach (var c in cands)
        {
            var b = new Box(c.X - w / 2, c.Y - h / 2, c.X + w / 2, c.Y + h / 2);
            if (occupied.Any(o => o.Overlaps(b, 0.3))) continue;
            draw(c); occupied.Add(b); return;
        }
        double Hidden(P2 c) => occupied.Sum(o => Math.Max(0, Math.Min(o.MaxX, c.X + w / 2) - Math.Max(o.MinX, c.X - w / 2)) * Math.Max(0, Math.Min(o.MaxY, c.Y + h / 2) - Math.Max(o.MinY, c.Y - h / 2)));
        var c0 = cands.MinBy(c => Math.Round(Hidden(c), 1));
        // pak nga etiketa e madhe mund të jetë gjithë shkrimi i vogël poshtë saj
        bool Lost(Box o) => Math.Max(0, Math.Min(o.MaxX, c0.X + w / 2) - Math.Max(o.MinX, c0.X - w / 2)) * Math.Max(0, Math.Min(o.MaxY, c0.Y + h / 2) - Math.Max(o.MinY, c0.Y - h / 2)) is var on && on > 1 && on > 0.25 * o.W * o.H;
        if (far is not null && (Hidden(c0) > 0.08 * w * h || occupied.Any(Lost))) { far(); return; }
        draw(c0); occupied.Add(new Box(c0.X - w / 2, c0.Y - h / 2, c0.X + w / 2, c0.Y + h / 2));
    }

    /// <summary>Titulli i planit në qendër: i trashë, i nënvizuar, me shkallën poshtë (si Union Bank).</summary>
    /// <param name="maxW">Te plani i vogël (mbulesa e ashensorit) titulli i gjatë thyhet në rreshta, që të mos e zmadhojë pamjen.</param>
    static void TitleCentered(Drawing d, P2 at, string title, string scale, double maxW = double.MaxValue)
    {
        const double h = 3.5;
        var ls = TextMetrics.Width(title, h, true) <= maxW ? new List<string> { title } : TitleBlock.Wrap(title, maxW, h, true); double w = 0;
        for (int i = 0; i < ls.Count; i++) w = Math.Max(w, d.T(at + new P2(0, 4.2 + (ls.Count - 1 - i) * 5.4), h, ls[i], Layers.Title, HA.Center, VA.Bottom, 0, true).Width);
        d.L(at + new P2(-w / 2, 3.2), at + new P2(w / 2, 3.2), Layers.Title);
        d.T(at + new P2(0, 2.4), MinText, scale, Layers.Text, HA.Center, VA.Top);
    }

    static List<P2> BoxHits(P2 a, P2 b, Box box)
    {
        var u = (b - a).Unit; var o = a - u * 1e5; var e = a + u * 1e5;
        var c = new[] { new P2(box.MinX, box.MinY), new P2(box.MaxX, box.MinY), new P2(box.MaxX, box.MaxY), new P2(box.MinX, box.MaxY) };
        var res = new List<P2>();
        for (int i = 0; i < 4; i++) if (Geo.Intersect(o, e, c[i], c[(i + 1) % 4], out var x)) res.Add(x);
        return res.OrderBy(q => (q - o).Dot(u)).ToList();
    }

    static List<double> Merge(IEnumerable<double> v, double tol)
    {
        var res = new List<double>();
        foreach (var x in v.OrderBy(q => q)) if (res.Count == 0 || x - res[^1] > tol) res.Add(x);
        return res;
    }

    // ---- kuotat ----

    /// <summary>Zinxhir kuotash përgjatë pikave (në vijë horizontale ose vertikale), me tekstin jashtë kur nuk hyn.</summary>
    static void Chain(Drawing d, List<P2> pts, double off, int sc, bool? horiz, double th = 1.8)
    {
        if (pts.Count < 2) return;
        var segs = new List<(P2 A, P2 B, double L)>();
        for (int i = 1; i < pts.Count; i++)
        {
            double l = horiz switch { true => pts[i].X - pts[i - 1].X, false => pts[i].Y - pts[i - 1].Y, null => (pts[i] - pts[i - 1]).Len };
            if (l > 0.05) segs.Add((pts[i - 1], pts[i], l));
        }
        // horizontal A→B majtas-djathtas: normalja e majtë = +Y (off > 0 lart); vertikal poshtë-lart: normalja e majtë = −X (off > 0 majtas)
        d.DimRow(segs.Select(q => new Dim(q.A, q.B, off, sc, Layers.Dim, Num.Cm5(q.L * sc)) { TextH = th }).ToList());
    }

    /// <summary>Zinxhir horizontal në nivelin y (mm letre): off &gt; 0 lart, &lt; 0 poshtë.</summary>
    static void ChainX(Drawing d, List<double> xs, double y, double off, int sc, bool up = false) =>
        Chain(d, xs.Select(x => new P2(x, y)).ToList(), up ? Math.Abs(off) : -Math.Abs(off), sc, true);

    /// <summary>Zinxhir vertikal në x (mm letre): djathtas (off &lt; 0) ose majtas (left).</summary>
    static void ChainY(Drawing d, List<double> ys, double x, double off, int sc, bool left = false) =>
        Chain(d, ys.Select(y => new P2(x, y)).ToList(), left ? Math.Abs(off) : -Math.Abs(off), sc, false);

    /// <summary>Pjesët e segmentit a–b që nuk janë brenda asnjë poligoni (kontura e bashkuar, vijat e fshehura).</summary>
    internal static List<(P2 A, P2 B)> ClipOutside(P2 a, P2 b, IReadOnlyList<IReadOnlyList<P2>> polys, double eps = 2)
    {
        var res = new List<(P2, P2)>();
        var dd = b - a; double L = dd.Len;
        if (L < 1e-6) return res;
        var sb = Geo.BoundsOf(new[] { a, b }).Inflate(eps);
        var cand = polys.Where(pl => Geo.BoundsOf(pl).Overlaps(sb)).ToList();
        if (cand.Count == 0) { res.Add((a, b)); return res; }
        var ts = new List<double> { 0, 1 };
        foreach (var pl in cand)
            for (int i = 0; i < pl.Count; i++)
                if (Geo.Intersect(a, b, pl[i], pl[(i + 1) % pl.Count], out var x)) ts.Add(Math.Clamp((x - a).Dot(dd) / (L * L), 0, 1));
        ts.Sort();
        for (int i = 0; i < ts.Count - 1; i++)
        {
            double t0 = ts[i], t1 = ts[i + 1];
            if ((t1 - t0) * L < 0.5) continue;
            var m = a + dd * ((t0 + t1) / 2);
            if (cand.Any(pl => Geo.Inside(pl, m) && Geo.DistToPoly(pl, m) > eps)) continue;
            var p0 = a + dd * t0; var p1 = a + dd * t1;
            if (res.Count > 0 && (res[^1].Item2 - p0).Len < 1e-6) res[^1] = (res[^1].Item1, p1);
            else res.Add((p0, p1));
        }
        return res;
    }

    // ======================================================================================================
    // 3. Brezi poshtë: legjenda, tabela e elementeve, çelësi i kuotave
    // ======================================================================================================

    internal static Drawing Legend(IReadOnlyList<Floor> fls)
    {
        var d = new Drawing("legjenda");
        d.T(new P2(0, 3), 3.0, "LEGJENDA", Layers.Title, HA.Left, VA.Bottom, 0, true);
        double y = -2;
        void Row(string text, Action<Box> sw)
        {
            var b = new Box(0, y - 5, 10, y);
            sw(b);
            LegendText(d, new P2(13, y - 2.5), text);
            y -= 7.5;
        }
        List<P2> R(Box b) => new() { b.Min, new P2(b.MaxX, b.MinY), b.Max, new P2(b.MinX, b.MaxY) };
        var kinds = fls.SelectMany(f => f.Slabs).Select(s => s.Kind).ToHashSet();
        Row("Kolona dhe mure të prera (sipër soletës)", b => { d.Add(new Hatch(R(b), Layers.PlanCut)); d.Add(new PLine(R(b), true, Layers.Concrete)); });
        if (fls.Any(f => f.Cuts.Any(c => c.OnSlab)))
            Row("Kolonë mbi soletë (e transferuar, pa kolonë poshtë)", b =>
            {
                var q = new Box(b.Center.X - 2, b.MinY, b.Center.X + 2, b.MaxY);
                d.Add(new Hatch(R(q), Layers.PlanCut)); d.Add(new PLine(R(q), true, Layers.Concrete));
                d.L(q.Min, q.Max, Layers.Concrete); d.L(new P2(q.MinX, q.MaxY), new P2(q.MaxX, q.MinY), Layers.Concrete);
            });
        if (kinds.Contains(SlabKind.Raft)) Row("Radieri (pllaka e themelit)", b => { d.Add(new Hatch(R(b), Layers.PlanSlab)); d.Add(new PLine(R(b), true, Layers.PlanEdge)); });
        if (fls.SelectMany(f => f.Slabs).Any(s => !s.Off && s.Kind is not (SlabKind.Raft or SlabKind.Cap or SlabKind.Footing))) Row("Soletë", b => { d.Add(new Hatch(R(b), Layers.PlanSlab)); d.Add(new PLine(R(b), true, Layers.PlanEdge)); });
        if (fls.Any(f => f.Beams.Count > 0 || f.Cuts.Any(c => c.Below)))
            Row(fls.Any(f => f.Cuts.Any(c => c.Below)) ? "Trarë, kolona dhe mure nën soletë (të fshehur)" : "Tra nën soletë (i fshehur)", b =>
            {
                var bb = new Box(b.MinX, b.MinY + 1.2, b.MaxX, b.MaxY - 1.2);
                d.Add(new Hatch(R(bb), Layers.PlanBeam));
                d.L(new P2(bb.MinX, bb.MinY), new P2(bb.MaxX, bb.MinY), Layers.PlanBeamEdge);
                d.L(new P2(bb.MinX, bb.MaxY), new P2(bb.MaxX, bb.MaxY), Layers.PlanBeamEdge);
            });
        if (fls.Any(f => f.Cuts.Any(c => c.Head is not null)))
            Row("Kapitel / pllakë trashësimi nën soletë (KPn, e fshehur)", b =>
            {
                var q = new Box(b.Center.X - 1, b.Center.Y - 1, b.Center.X + 1, b.Center.Y + 1);
                d.Add(new Hatch(R(q), Layers.PlanCut)); d.Add(new PLine(R(q), true, Layers.Concrete));
                var o = new Box(b.MinX + 1.5, b.MinY, b.MaxX - 1.5, b.MaxY);
                foreach (var (u, v) in new[] { (o.Min, new P2(o.MaxX, o.MinY)), (new P2(o.MaxX, o.MinY), o.Max), (o.Max, new P2(o.MinX, o.MaxY)), (new P2(o.MinX, o.MaxY), o.Min) })
                    d.L(u, v, Layers.PlanBeamEdge);
            });
        if (fls.Any(f => f.Slabs.Any(s => s.Off))) Row("Soletë në kuotë tjetër (kuota nën romb)", b => { d.Add(new Hatch(R(b), Layers.PlanSlabOther)); d.Add(new PLine(R(b), true, Layers.PlanEdge)); });
        if (kinds.Any(IsJoist))
            Row("Soletë me traveta: blloqe 50x50, brinjë 12.5", b =>
            {
                d.Add(new Hatch(R(b), Layers.PlanSlab));
                d.Rect(new P2(b.MinX + 0.6, b.MinY + 0.6), new P2(b.MinX + 4.4, b.MaxY - 0.6), Layers.PlanBlock);
                d.Rect(new P2(b.MinX + 5.6, b.MinY + 0.6), new P2(b.MaxX - 0.6, b.MaxY - 0.6), Layers.PlanBlock);
            });
        if (kinds.Contains(SlabKind.Pit))
            Row("Gropa e ashensorit: fundi (kuota nën romb), blloku nën radier", b =>
            {
                d.Add(new Hatch(R(b), Layers.PlanSlabOther)); d.Add(new PLine(R(b), true, Layers.PlanEdge));
                d.Rect(new P2(b.MinX - 0.8, b.MinY - 0.8), new P2(b.MaxX + 0.8, b.MaxY + 0.8), Layers.PlanBeamEdge);
            });
        if (fls.Any(f => f.Piles.Count > 0))
            Row("Pilotë nën kokë/radier (PLn, e fshehur)", b =>
            {
                var c = b.Center; double rr = Math.Min(b.H / 2, 1.6);
                d.Add(new Circle(c, rr, Layers.PlanBeamEdge));
                d.L(c - new P2(rr * 0.6, 0), c + new P2(rr * 0.6, 0), Layers.Thin);
                d.L(c - new P2(0, rr * 0.6), c + new P2(0, rr * 0.6), Layers.Thin);
            });
        if (kinds.Contains(SlabKind.Footing)) Row("Themel i veçuar / shirit (THn, TSn / h)", b => { d.Add(new Hatch(R(b), Layers.PlanSlab)); d.Add(new PLine(R(b), true, Layers.PlanEdge)); });
        if (kinds.Contains(SlabKind.Cap)) Row("Kokë mbi pilota (KKn / h)", b => { d.Add(new Hatch(R(b), Layers.PlanSlab)); d.Add(new PLine(R(b), true, Layers.PlanEdge)); });
        if (kinds.Contains(SlabKind.Pool)) Row("Pishinë: fundi (kuota nën romb), muret e prera", b => { d.Add(new Hatch(R(b), Layers.PlanPool)); d.Add(new PLine(R(b), true, Layers.PlanEdge)); });
        if (kinds.Contains(SlabKind.Ramp))
            Row("Rampë makinash: shigjeta poshtë pjerrësisë, kuotat në skaje", b =>
            {
                d.Add(new Hatch(R(b), Layers.PlanSlabOther)); d.Add(new PLine(R(b), true, Layers.PlanEdge));
                d.L(new P2(b.MinX + 1.5, b.Center.Y), new P2(b.MaxX - 1.5, b.Center.Y), Layers.Text);
                var tp = new P2(b.MaxX - 1.5, b.Center.Y);
                d.Add(new Hatch(new List<P2> { tp, tp + new P2(-1.6, 0.6), tp + new P2(-1.6, -0.6) }, Layers.Text));
            });
        if (fls.Any(f => f.Stairs.Count > 0))
            Row("Shkallë: ngjitjet n × h/b, shigjeta LART, vija e prerjes", b =>
            {
                d.Add(new Hatch(R(b), Layers.PlanSlabOther)); d.Add(new PLine(R(b), true, Layers.PlanEdge));
                for (int i = 1; i < 5; i++) d.L(new P2(b.MinX + i * 2, b.MinY), new P2(b.MinX + i * 2, b.MaxY), Layers.Thin);
                d.L(new P2(b.MinX + 1, b.Center.Y), new P2(b.MaxX - 1, b.Center.Y), Layers.Text);
                foreach (double o in new[] { 0, 0.8 }) d.L(new P2(b.Center.X + 0.6 + o, b.MinY), new P2(b.Center.X + 1.8 + o, b.MaxY), Layers.Text);
            });
        if (fls.Any(f => f.Supposed.Count > 0))
            Row("Tra i supozuar nga programi (nuk është në model): konfirmoje", b => d.Add(new PLine(R(b), true, Layers.PlanAssumed)));
        if (kinds.Contains(SlabKind.HollowCore)) Row("Pllaka me zbrazëti 1.20 m (fugat)", b => { d.Add(new Hatch(R(b), Layers.PlanSlab)); d.L(new P2(b.Center.X, b.MinY), new P2(b.Center.X, b.MaxY), Layers.PlanBlock); });
        if (fls.Any(f => OpeningsOf(f).Count > 0))
            Row("Hapje në soletë: gjerësia x lartësia në plan (cm)", b => { d.Add(new PLine(R(b), true, Layers.PlanEdge)); d.L(new P2(b.MinX, b.MinY), new P2(b.MaxX, b.MaxY), Layers.Thin); d.L(new P2(b.MinX, b.MaxY), new P2(b.MaxX, b.MinY), Layers.Thin); });
        else if (fls.Any(f => f.Slabs.Any(s => s.Holes.Count > 0)))
            Row("Hapje në soletë (shaht, shkallë)", b => d.Add(new PLine(R(b), true, Layers.PlanEdge)));
        Row("S20 / h=20: marka dhe trashësia; shigjetat = drejtimi i punës", b =>
        {
            var c = b.Center; double hx = 5, hy = 2.6;
            d.Add(new PLine(new List<P2> { c + new P2(hx, 0), c + new P2(0, hy), c + new P2(-hx, 0), c + new P2(0, -hy) }, true, Layers.Text));
        });
        if (fls.Any(f => f.Over.Count > 0)) Row("Gjurma e kullës mbi këtë kat", b => d.L(new P2(b.MinX - 1, b.Center.Y), new P2(b.MaxX + 1, b.Center.Y), Layers.PlanTower));
        Row("Aksi i strukturës", b =>
        {
            d.L(new P2(b.MinX - 1, b.Center.Y), new P2(b.MaxX + 1, b.Center.Y), Layers.PlanGrid);
        });
        return d;
    }

    /// <summary>Rreshti i legjendës me shkrim 2.5 mm; ai i gjatë thyhet në dy rreshta, që kolona e legjendës të mos zgjerohet dhe fleta të mos zmadhohet.</summary>
    internal static void LegendText(Drawing d, P2 at, string text)
    {
        var l = TitleBlock.Wrap(text, LegendW, MinText);
        for (int i = 0; i < l.Count; i++) d.T(at + new P2(0, (l.Count - 1) * 1.75 - i * 3.5), MinText, l[i], Layers.Text, HA.Left, VA.Middle);
    }
    const double LegendW = 74;

    /// <summary>ÇELËSI I KUOTAVE: të gjitha nivelet; ato të kësaj flete të theksuara me portokalli dhe ◄.</summary>
    internal static Drawing LevelKey(VkProject p, IReadOnlyList<Floor> fls)
    {
        var d = new Drawing("celesi");
        d.T(new P2(0, 3), 3.0, "ÇELËSI I KUOTAVE", Layers.Title, HA.Left, VA.Bottom, 0, true);
        var mine = fls.SelectMany(f => f.Levels).ToHashSet();
        // te kullat: katet e përbashkëta dhe ato të kullës së kësaj flete, pa emrin e saj përpara
        var lv = p.LevelsOf(fls.Select(f => f.Tower).FirstOrDefault(t => t.Length > 0) ?? "").OrderByDescending(l => l.Elev).ToList();
        double y = -3, x0 = 22, x1 = 42;
        foreach (var l in lv)
        {
            bool hi = mine.Contains(l);
            if (hi) d.Add(new Hatch(new List<P2> { new(x0, y - 0.9), new(x1, y - 0.9), new(x1, y + 0.9), new(x0, y + 0.9) }, Layers.PlanCut));
            d.L(new P2(x0, y), new P2(x1, y), hi ? Layers.Concrete : Layers.Thin);
            d.T(new P2(x0 - 1.5, y), MinText, Edit.PlanTowers.Short(l), Layers.Text, HA.Right, VA.Middle, 0, hi);
            d.T(new P2(x1 + 1.5, y), MinText, Num.Level(l.Elev), Layers.Text, HA.Left, VA.Middle, 0, hi);
            if (hi) d.T(new P2(x1 + 15, y), MinText, "◄", Layers.Text, HA.Left, VA.Middle, 0, true);
            y -= 5;
        }
        // vija vertikale e ndërtesës
        d.L(new P2(x0 + 3, -3), new P2(x0 + 3, y + 5), Layers.Thin);
        d.L(new P2(x1 - 3, -3), new P2(x1 - 3, y + 5), Layers.Thin);
        if (fls.FirstOrDefault(f => f.Tower.Length > 0) is { } own && (p.Whole ?? p) is { Towers.Count: > 0 } all) TowerKey(d, all, own, new P2(0, y - 6));
        return d;
    }

    /// <summary>VENDNDODHJA E KULLËS: nëntoka e përbashkët dhe kullat; ato të kësaj flete të mbushura me portokalli.</summary>
    static void TowerKey(Drawing d, VkProject p, Floor fl, P2 at)
    {
        const double W = 62, H = 42; var tw = p.Towers!; double z0 = Edit.PlanTowers.Base(p); var mine = fl.Twins.Select(l => l.Tower).Append(fl.Tower).ToHashSet();
        var low = p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count > 2 && e.Outline.Max(q => q.Z) <= z0 + 60).Select(e => e.Outline.Select(q => q.XY).ToList()).OrderByDescending(q => Math.Abs(Geo.Area(q))).Take(3).ToList();
        var b = Geo.BoundsOf(low.Concat(tw.Select(t => t.Zone)).SelectMany(q => q)); double k = Math.Min(W / Math.Max(1, b.W), H / Math.Max(1, b.H));
        d.T(at, 3.0, mine.Count > 1 ? "VENDNDODHJA E KULLAVE" : "VENDNDODHJA E KULLËS", Layers.Title, HA.Left, VA.Bottom, 0, true);
        P2 M(P2 q) => at + new P2((q.X - b.MinX) * k, -4 - (b.MaxY - q.Y) * k);
        foreach (var q in low) d.Add(new Hatch(q.Select(M).ToList(), Layers.PlanSlabOther));
        foreach (var q in low) d.Add(new PLine(q.Select(M).ToList(), true, Layers.PlanEdge));
        foreach (var t in tw)
        {
            var q = t.Zone.Select(M).ToList(); bool on = mine.Contains(t.Name); if (on) d.Add(new Hatch(q, Layers.PlanCut));
            d.Add(new PLine(q, true, Layers.PlanEdge)); var c = Geo.BoundsOf(q); double th = Math.Clamp((c.W - 1) / Math.Max(1, TextMetrics.Width(t.Name, 1, true)), 1.2, 2.2);
            d.T(c.Center, th, t.Name, Layers.Text, HA.Center, VA.Middle, 0, on);
        }
    }

    // ======================================================================================================
    // 4. Fletët
    // ======================================================================================================

    /// <summary>Elementet që tregohen te këto plane (për klasat e betonit); kur asnjë element nuk ka klasë të vetën nuk kërkohen.</summary>
    static IEnumerable<Element> On(VkProject p, IReadOnlyList<Floor> fls)
    {
        if (!ConcreteClass.Mixed(p)) return Array.Empty<Element>();
        var ids = fls.SelectMany(f => f.Cuts.Select(c => c.Id).Concat(f.Beams.SelectMany(b => b.Also.Append(b.Id))).Concat(f.Slabs.Select(s => s.Id))).ToHashSet(); return p.Elements.Where(e => ids.Contains(e.Id));
    }

    /// <summary>Shënimet teknike në shiritin e titullit.</summary>
    internal static List<string> Notes(VkProject p, IReadOnlyList<Floor> fls, Urim r)
    {
        var i = p.Info; var cut = fls.SelectMany(f => f.Cuts).Where(c => c.Id.Length > 0).GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First().Mark);        // kolona dhe muri: marka që shihet te plani
        var n = new List<string>
        {
            "Të gjitha përmasat janë në cm, kuotat në m.",
            $"Betoni {ConcreteClass.KindText(i, On(p, fls), e => cut.TryGetValue(e.Id, out var m) ? m : e.Mark)}; çeliku {i.Steel} (fyk = 500 MPa).",
            $"Shtresat mbrojtëse: themele {Num.Cm5(i.CoverFoundation)} cm, kolona {Num.Cm5(i.CoverColumn)} cm, trarë {Num.Cm5(i.CoverBeam)} cm, " +
            $"mure {Num.Cm5(i.CoverWall)} cm, soleta {Num.Cm5(i.CoverSlab)} cm.",
            "Trarët nën soletë me vijë të ndërprerë; kolonat dhe muret e prera me portokalli. Kuotat aks–faqe te çdo kolonë.",
            "Drita e çdo paneli matet ndërmjet faqeve të trarëve; shigjetat te rombi tregojnë drejtimin e punës së soletës.",
        };
        if (fls.Any(f => f.Slabs.Any(s => IsJoist(s.Kind))))
            foreach (var g in fls.SelectMany(f => f.Slabs).Where(s => IsJoist(s.Kind)).GroupBy(s => { var q = r.WithJoist(s.Joist); return (q.JoistRib, q.JoistBlock, q.JoistTopping, q.JoistBrick); }).OrderByDescending(g => g.Count()))
            {
                var (rib, blk, top, brick) = g.Key;
                string mk = fls.SelectMany(f => f.Slabs).Where(s => IsJoist(s.Kind)).Select(s => r.WithJoist(s.Joist)).Select(q => (q.JoistRib, q.JoistBlock, q.JoistTopping, q.JoistBrick)).Distinct().Count() > 1
                    ? $" ({string.Join(", ", g.Select(s => s.Mark).Distinct())}{(g.Select(s => s.H).Distinct().Count() == 1 ? $", h={Num.Cm(g.First().H)}" : "")})" : "";
                n.Add($"Soleta me traveta{mk}: brinjë {Num.Cm5(rib)} cm çdo {Num.Cm5(rib + blk)} cm, blloqe {(brick ? "tulle " : "")}{Num.Cm(blk)}{(brick ? "" : "x" + Num.Cm(blk))} cm, " +
                      $"soletinë {Num.Cm(top)} cm me rrjetë Ø6/20{(top >= 70 ? " (diafragmë, EC8 5.10)" : "")}; brezat e plotë te trarët; brinjë shpërndarëse kur drita > 4.5 m.");
            }
        if (fls.Any(f => f.Slabs.Any(s => s.Off)))
            n.Add("Soletat në kuotë tjetër (ballkone, banja) betonohen bashkë me katin; kuota e tyre shkruhet nën romb.");
        if (fls.Any(f => f.Beams.Any(b => Math.Abs(b.Dz) > ZTol) || f.Cuts.Any(c => Math.Abs(c.Dz) > ZTol)))
            n.Add("Trarët, kolonat dhe muret në kuotë tjetër nga kati: kuota e sipërme në kllapa pas emrit; kur element i prerë fillon aty, kuota e fillimit.");
        if (fls.Any(f => f.Slabs.Any(s => s.Kind == SlabKind.Ramp)))
            n.Add("Rampa: pjerrësia i (%) nga kuotat e skajeve; sipërfaqja e rrudhosur kundër rrëshqitjes; fugat në kalimin rampë–soletë sipas detajit.");
        if (fls.Any(f => f.Slabs.Any(s => s.Kind == SlabKind.Pit)))
            n.Add("Gropa e ashensorit: radieri ka hapjen e gropës; blloku i gropës nën radier me vijë të ndërprerë; armimi në fletën K-TH të gropës.");
        if (fls.Any(f => f.Slabs.Any(s => s.Kind == SlabKind.Pool)))
            n.Add("Pishina: beton hidroizolues (C30/37 XC4, a/c ≤ 0.50), shirit ndalues uji në fugat e betonimit; detajet në fletën e pishinës.");
        var heads = fls.SelectMany(f => f.Cuts).Where(c => c.Head is { Tag.Length: > 0 }).Select(c => c.Head!).GroupBy(h => h.Tag).OrderBy(g => g.Key.Length).ThenBy(g => g.Key);
        if (heads.Any())
            n.Add("Kokat e kolonave nën soletë (vijë e ndërprerë): " + string.Join("; ", heads.Select(g => $"{g.Key} – {g.First().Text}")) +
                  ". Betonohen bashkë me soletën; armimi i kapitelit te fletët e kolonave.");
        if (fls.Any(f => f.Stairs.Count > 0))
            n.Add("Shkallët: shigjeta tregon ngjitjen; n × h/b = ngjitje × lartësi / shkelje (cm); armimi në fletën e shkallëve.");
        if (fls.Any(f => f.Supposed.Count > 0))
            n.Add($"KUJDES: trau i pushimit me vijë të ndërprerë nuk është në model – supozohet {Num.Cm(StairPlate.SupposedB)}x{Num.Cm(StairPlate.SupposedH)} cm te skaji i pushimit. Konfirmoje ose modeloje.");
        if (fls.Any(f => f.Piles.Count > 0))
            n.Add("Pilotat (vijë e ndërprerë) PLn dhe kokat KKn: armimi në fletët K-TH të pilotave dhe të kokave; toleranca e qendrës së pilotës ≤ 0.1·D (≤ 10 cm).");
        n.Add("Akset dhe kuotat të kontrollohen në objekt para betonimit.");
        return n;
    }

    /// <summary>
    /// Fletët K-SP. Të gjitha planet e projektit vizatohen me të njëjtën kornizë akses dhe vendosen në të njëjtin format e
    /// në të njëjtin pozicion: kur fletët vihen njëra mbi tjetrën (ose dy kate në një fletë, njëri mbi tjetrin), akset dhe
    /// elementet bien saktë mbi njëri-tjetrin (Urimi). Formati: më i vogli horizontal që e nxë planin më të madh në 1:100
    /// (1:150 / 1:200 vetëm kur nuk nxë as në A0); dy kate në një fletë, njëri mbi tjetrin, kur nxënë pa e zmadhuar formatin.
    /// Djathtas poshtë: legjenda mbi çelësin e kuotave (pa brez poshtë, pa tabelë elementesh).
    /// </summary>
    public static List<Sheet> All(VkProject p, Urim r, Func<string> nextCode, List<string> log, PlanNotes? notes = null)
    {
        // çdo kullë me kornizën e vet: planet e saj bien njëri mbi tjetrin, në fletën më të vogël që i mban
        var sheets = Floors(p, r).GroupBy(f => f.Tower).SelectMany(g => Layout(p.Scope(g.Key), r, g.ToList(), notes)).ToList();
        foreach (var s in sheets)
        {
            s.Code = nextCode();
            foreach (var w in s.Warnings) log.Add($"{s.Code}: {w}");
        }
        return sheets;
    }

    /// <summary>Korniza e përbashkët e të gjitha kateve në shkallën <paramref name="sc"/>.</summary>
    public static Frame CommonFrame(VkProject p, IReadOnlyList<Floor> fls, int sc, Urim r, PlanNotes? notes = null, bool compact = false, bool crop = false)
    {
        // dy kalime mbi të gjitha katet; brenda kalimit katet janë të pavarura dhe maten paralelisht
        var own1 = new Frame[fls.Count]; var own2 = new Frame[fls.Count];
        var axes = PlanAxes.Plan(p, fls, sc, r, compact);
        var fr0 = axes is null ? null : new Frame(Box.Empty, 0, compact, crop) { Axes = axes };
        Parallel.For(0, fls.Count, i => { View(p, fls[i], sc, r, fr0, out var own, notes: notes, compact: compact, crop: crop, bare: compact); own1[i] = own; });
        var cb = Box.Empty; double over = 0;
        foreach (var own in own1) cb.Add(own.Cb);
        // tejkalimi mbi rreshtin e kutive matet me kornizën e përbashkët (një kat me pak elementë nuk e zgjat kornizën)
        var fr = new Frame(cb, 0, compact, crop) { Axes = axes };
        Parallel.For(0, fls.Count, i => { View(p, fls[i], sc, r, fr, out var own, notes: notes, bare: compact); own2[i] = own; });
        foreach (var own in own2) over = Math.Max(over, own.Over);
        return new Frame(cb, over, compact, crop) { Axes = axes };
    }

    static List<Sheet> Layout(VkProject p, Urim r, List<Floor> fls, PlanNotes? notes = null)
    {
        var sheets = new List<Sheet>();
        if (fls.Count == 0) return sheets;
        if (notes is not null && (notes.Pages.Count > 0 || notes.Fit is not null) && (!notes.CommonPage(fls[0].Tower).Auto || fls.Any(notes.OwnPage))) return ByHand(p, r, fls, notes);
        var notesAll = Notes(p, fls, r);
        var key0 = LevelKey(p, fls); var leg0 = Legend(fls);
        var ke = key0.Extents; var le0 = leg0.Extents;
        double sideW = Math.Max(le0.W, ke.W), sideH = le0.H + Gap + ke.H;
        var scales = Scales.Where(s => s >= r.PlanScale).ToList();
        if (scales.Count == 0) scales.Add(r.PlanScale);
        foreach (var sc in scales)
        {
            var fr = CommonFrame(p, fls, sc, r, notes);
            var views = new Drawing[fls.Count]; Parallel.For(0, fls.Count, i => views[i] = View(p, fls[i], sc, r, fr, out _, notes: notes));
            var u = Box.Empty;
            foreach (var v in views) u.Add(v.Extents);
            // (formati, plane për fletë, plani majtas kolonës apo sipër saj)
            (SheetFormat F, int N, bool Left)? pick = null;
            foreach (var f in Formats.HOR)
            {
                var a = f.Area;
                if (!TitleBlock.NotesFit(f, notesAll) && f != Formats.A0) continue;
                if (sideH > a.H || sideW > a.W) continue;
                (bool ok, bool left) Fits(int n)
                {
                    double ph = n * u.H + Gap * (n - 1);
                    if (u.W + Gap + sideW <= a.W && ph <= a.H) return (true, true);
                    return (u.W <= a.W && ph + Gap + sideH <= a.H, false);
                }
                var one = Fits(1);
                if (!one.ok) continue;
                var two = fls.Count > 1 ? Fits(2) : (ok: false, left: false);
                pick = two.ok ? (f, 2, two.left) : (f, 1, one.left);
                break;
            }
            if (pick is not { } pk) continue;
            var ar = pk.F.Area;
            double availW = pk.Left ? ar.W - sideW - Gap : ar.W, availH = pk.Left ? ar.H : ar.H - sideH - Gap;
            double ph = pk.N * u.H + Gap * (pk.N - 1);
            // e njëjta zhvendosje për çdo plan: pika 0,0 e akseve bie në të njëjtin vend në çdo fletë
            double x = ar.MinX + Math.Max(0, (availW - u.W) / 2) - u.MinX;
            double yTop = ar.MaxY - Math.Max(0, (availH - ph) / 2);
            for (int i = 0; i < fls.Count; i += pk.N)
            {
                var grp = fls.Skip(i).Take(pk.N).ToList();
                var c = new Drawing(); var on = new List<SheetPlan>(); var parts = new List<SheetPart>();
                for (int j = 0; j < grp.Count; j++) Place(c, on, grp[j], views[i + j], fr, new P2(x, yTop - j * (u.H + Gap) - u.MaxY), sc, null);
                var legend = Legend(grp); var le = legend.Extents; var key = LevelKey(p, grp);
                Place(c, parts, SheetPart.Key, key, new P2(ar.MaxX - ke.MaxX, ar.MinY - ke.MinY));
                Place(c, parts, SheetPart.Legend, legend, new P2(ar.MaxX - sideW - le.MinX, ar.MinY + ke.H + Gap - le.MinY));
                var sh = new Sheet
                {
                    Format = pk.F, Content = c, Scales = $"1:{sc}",
                    Title = grp.Count == 1 ? ViewTitle(grp[0]) : "PLANET E STRUKTURAVE: " + string.Join("; ", grp.Select(fl => fl.Typical
                                ? $"{fl.Label} (TIP)" : $"{fl.Label} {Num.Level(fl.Z)}")),
                };
                sh.Notes.AddRange(Notes(p, grp, r)); AddMarks(sh, grp); sh.Plans.AddRange(on); sh.Parts.AddRange(parts);
                if (sc != r.PlanScale) sh.Warnings.Add($"Plani nuk nxë në A0 në 1:{r.PlanScale}: u vizatua në 1:{sc}.");
                sheets.Add(sh);
            }
            return sheets;
        }
        // edhe 1:200 nuk nxë: A0, një kat për fletë, në të njëjtin pozicion, me paralajmërim
        int sb = scales[^1];
        var frb = CommonFrame(p, fls, sb, r, notes);
        var aa = Formats.A0.Area;
        var vb = fls.Select(f => View(p, f, sb, r, frb, out _, notes: notes)).ToList();
        var ub = Box.Empty; foreach (var v in vb) ub.Add(v.Extents);
        for (int i = 0; i < fls.Count; i++)
        {
            var cc = new Drawing(); var on = new List<SheetPlan>();
            Place(cc, on, fls[i], vb[i], frb, new P2(aa.MinX - ub.MinX, aa.MaxY - ub.MaxY), sb, null);
            var last = new Sheet { Format = Formats.A0, Content = cc, Scales = $"1:{sb}", Title = ViewTitle(fls[i]) };
            last.Notes.AddRange(Notes(p, new[] { fls[i] }, r)); AddMarks(last, new[] { fls[i] }); last.Plans.AddRange(on);
            last.Warnings.Add($"Plani nuk nxë as në A0 në 1:{sb}.");
            sheets.Add(last);
        }
        return sheets;
    }
}

/// <summary>Kutia stadium (drejtkëndësh me skaje gjysmërrethore) me tekst të trashë, si te Union Bank.</summary>
public static class Stadium
{
    public static double Height(double h) => h * 2.0;
    public static double Width(string s, double h, bool bold = true) => TextMetrics.Width(s, h, bold) + h * 2.2;

    public static void Draw(Drawing d, P2 c, string s, double h, string layer, double rot = 0, bool bold = true, double minW = 0)
    {
        double w = Math.Max(Width(s, h, bold), minW), ht = Height(h), rr = ht / 2;
        var pts = new List<P2>();
        for (int i = 0; i <= 8; i++) { double a = -Math.PI / 2 + Math.PI * i / 8; pts.Add(new P2(w / 2 - rr + rr * Math.Cos(a), rr * Math.Sin(a))); }
        for (int i = 0; i <= 8; i++) { double a = Math.PI / 2 + Math.PI * i / 8; pts.Add(new P2(-w / 2 + rr + rr * Math.Cos(a), rr * Math.Sin(a))); }
        var g = pts.Select(q => c + q.Rot(rot)).ToList();
        d.Add(new Hatch(g, Layers.PlanMask));
        d.Add(new PLine(g, true, layer));
        d.Add(new Text(c, h, s, layer, HA.Center, VA.Middle, rot, bold));
    }
}
