using Vk.Core.Drawing;

namespace Vk.Core.Rules;

/// <summary>Pozicioni i armimit të gropës (për gropë): forma, Ø, hapi, numri, gjatësia dhe skica (mm).</summary>
public sealed class PitBar
{
    public int Nr { get; set; }
    /// <summary>Çelësi i brendshëm i grupimit (soletat me traveta: pozicioni, Ø, forma).</summary>
    public string Key { get; init; } = "";
    /// <summary>"U-X", "U-Y", "sythe", "gjatësore X", "gjatësore Y", "kalorës".</summary>
    public string Name { get; init; } = "";
    /// <summary>Fusha e panelit që e ndryshon shufrën ("sipër", "kryesoret" …); null = shufër që e vë vetë programi.</summary>
    public string? Part { get; set; }
    public string Shape { get; init; } = "drejt";
    public BarRole Role { get; init; } = BarRole.Long;
    public double Dia { get; set; }
    public double Spacing { get; set; }
    public int Count { get; set; }
    public double Length { get; set; }
    /// <summary>Skica për tabelën: (w, z) – z përgjatë shufrës, w këmbët (si te Blocks.DrawSketch); stafat: konturi.</summary>
    public List<P2> Sketch { get; set; } = new();
    /// <summary>Segmentet e vërteta (cm) për skicat në fletë, nga fillimi te fundi.</summary>
    public string Text { get; set; } = "";
    /// <summary>Shënim i shkurtër te skica (p.sh. "1 copë / 2 m²").</summary>
    public string Note { get; set; } = "";
    /// <summary>Forma e vërtetë në prerje (mm, koordinatat e prerjes) – shkallët: vizatohet në prerje dhe e shpalosur.</summary>
    public List<P2> Path { get; set; } = new();
    /// <summary>Rampa në hark: çdo shufër e pozicionit me vendin, rrezen dhe gjatësinë e vet (Length = mesatarja).</summary>
    public List<ArcRun>? Runs { get; set; }
    public double Weight => Count * Length / 1000 * Urim.KgPerM(Dia);
}

/// <summary>
/// Një shufër e lakuar sipas harkut të rampës: largësia W nga vija e mesit (majtas ngjitjes +), rrezja, gjatësia e prerjes dhe
/// rruga (s, z) me s të matur te vija e mesit.
/// </summary>
public sealed record ArcRun(double W, double R, double Length, List<P2> Path);

/// <summary>
/// Gropa e ashensorit (si Objekti D K.06, Union Bank K-TH-02 dhe RUBINI K-TH-05 i Urimit):
/// - gjeometria: drita e gropës (konturi i elementit "GROPA…" në kuotën e fundit), fundi Tf, muret Tw rreth e qark;
///   radieri sipër (kuota z0, trashësia hr) merr hapjen; kur fundi del nën radier, blloku i gropës del poshtë tij me
///   betonin e varfër të pjerrët 45° rreth tij;
/// - Poz. 1 U-X dhe Poz. 2 U-Y: fundi armohet me U në të dy drejtimet; U e poshtme me krahët lart dhe U e sipërme me
///   krahët poshtë janë e njëjta formë (krahët = trashësia e fundit − mbulesat), e zhvendosur një Ø: skaji i fundit
///   mbyllet; shufrat kalojnë nëpër muret deri te faqja e jashtme;
/// - Poz. 3 sythe të mbyllura në muret e gropës, nga fundi i bllokut deri te faqja e sipërme e radierit (vertikalet e të dy
///   faqeve, të lidhura poshtë e sipër: faqja nga dheu e vazhduar te qoshja e brendshme radier–gropë, pa shufra të
///   përkulura rreth saj);
/// - Poz. 4/5 gjatësoret X/Y në të dy faqet e mureve (krehri "nØd"), Poz. 6 kalorësit e fundit (1 copë / 2 m²);
/// - anësoret (lidhin radierin me fundin) sa fundi kur modeli nuk i jep: më të trasha se muret e kafazit sipër;
/// - kontrollet: fundi nga presioni neto i tokës (inkastruar te muret: ql²/12 te muret, ql²/24 në mes), muret nga
///   shtytja e dheut në qetësi K0·(γz + q) e inkastruar te radieri dhe te fundi; As ≥ As,min (EC2 9.2.1.1, 9.6).
/// </summary>
/// <summary>
/// Muri ndarës brenda gropës (dy ashensorë ngjitur): vazhdimi i murit ndarës të kafazit deri te fundi i gropës.
/// <paramref name="AlongY"/> = aksi paralel me Y, në x = <paramref name="At"/>; S0–S1 shtrirja përgjatë aksit (drita).
/// </summary>
public sealed record PitDivider(bool AlongY, double At, double T, double S0, double S1)
{
    public double Lo => At - T / 2;
    public double Hi => At + T / 2;
    public double Len => S1 - S0;
}

public sealed class PitDesign
{
    /// <summary>Lloji te redaktori dhe vlerat me dorë ("gropë:id").</summary>
    public const string Kind = "gropë";
    public bool Manual { get; set; }
    public string Id { get; init; } = "";
    public string Mark { get; set; } = "G1";
    /// <summary>Gropat e njëjta (gjeometri dhe armim): fleta një, n gjithsej = n/gropë × Same.</summary>
    public int Same { get; set; } = 1;
    public List<string> Ids { get; } = new();
    /// <summary>Kalorësit: 1 copë për kaq m² të fundit.</summary>
    public double ChairArea { get; set; } = 2;
    /// <summary>Këndi i gropës në plan (rad, −45° … 45°): X0…Y1 dhe muret ndarëse janë te boshtet e veta të gropës.</summary>
    public double Ang { get; init; }
    /// <summary>Pika e modelit te boshtet e gropës dhe anasjelltas.</summary>
    public P2 Local(P2 q) => Ang == 0 ? q : q.Rot(-Ang);
    public P2 World(P2 q) => Ang == 0 ? q : q.Rot(Ang);
    /// <summary>Mesi i gropës në plan (koordinatat e modelit).</summary>
    public P2 Center => World(new P2((X0 + X1) / 2, (Y0 + Y1) / 2));
    /// <summary>Drita e gropës në plan (mm), te boshtet e saj.</summary>
    public double X0 { get; init; }
    public double X1 { get; init; }
    public double Y0 { get; init; }
    public double Y1 { get; init; }
    /// <summary>Faqja e sipërme e radierit, trashësia e tij, kuota e fundit të gropës, trashësia e fundit, muret, mbulesa.</summary>
    public double Z0 { get; init; }
    public double Hr { get; init; }
    public double Zf { get; init; }
    public double Tf { get; init; }
    public double Tw { get; init; }
    public double Cover { get; init; }
    public bool HasRaft { get; init; }
    public double Zb => Zf - Tf;
    public double Depth => Z0 - Zf;
    public double Bx => X1 - X0;
    public double By => Y1 - Y0;
    /// <summary>Fundi i gropës del nën radier (blloku i trashësuar poshtë radierit).</summary>
    public bool Below => Zb < Z0 - Hr - 1;
    /// <summary>Muret ndarëse brenda gropës (ashensorë ngjitur).</summary>
    public List<PitDivider> Dividers { get; } = new();
    /// <summary>Qelizat e dritës në X dhe Y (ndërmjet mureve dhe mureve ndarëse).</summary>
    public List<(double A, double B)> CellsX => Cells(true);
    public List<(double A, double B)> CellsY => Cells(false);
    List<(double A, double B)> Cells(bool x)
    {
        var cuts = Dividers.Where(d => d.AlongY == x).OrderBy(d => d.At).ToList();
        var res = new List<(double, double)>();
        double a = x ? X0 : Y0;
        foreach (var d in cuts) { res.Add((a, d.Lo)); a = d.Hi; }
        res.Add((a, x ? X1 : Y1));
        return res;
    }
    /// <summary>Qendra e qelizës më të madhe (etiketa, prerjet a-a/b-b larg mureve ndarëse).</summary>
    public double CellMidX { get { var c = CellsX.OrderByDescending(q => q.B - q.A).First(); return (c.A + c.B) / 2; } }
    public double CellMidY { get { var c = CellsY.OrderByDescending(q => q.B - q.A).First(); return (c.A + c.B) / 2; } }
    /// <summary>Ø e rrjetës së radierit (shufrat e pllakës në prerje).</summary>
    public double RaftDia { get; set; } = 16;
    public double RaftSpacing { get; set; } = 200;

    // armimi i zgjedhur
    public double DU { get; set; }
    public double SU { get; set; }
    public double DL { get; set; }
    public double SL { get; set; }
    public double DH { get; set; }
    public double SH { get; set; }
    /// <summary>Kuotat e gjatësoreve në faqen e jashtme dhe të brendshme të mureve.</summary>
    public List<double> ZOut { get; } = new();
    public List<double> ZIn { get; } = new();
    public List<PitBar> Bars { get; } = new();
    public List<string> Checks { get; } = new();
    public List<string> Warnings { get; } = new();
    public bool Fail { get; set; }
    public double Weight => Bars.Sum(b => b.Weight) * Same;

    // kontrollet (për testet dhe shënimet)
    public double Q { get; set; }
    public double MFloor { get; set; }
    public double AsFloorReq { get; set; }
    public double AsFloorProv { get; set; }
    public double PWall { get; set; }
    public double MWall { get; set; }
    public double AsWallReq { get; set; }
    public double AsWallProv { get; set; }

    /// <summary>Qendrat e shufrave në prerje: U e poshtme dhe e sipërme (z), këmbët (x) – për fletën.</summary>
    public double ZUBot => Zb + Cover + DL + DU / 2;
    public double ZUTop => Zf - Cover - DU / 2;

    /// <summary>Klasa e betonit kur ndryshon nga ajo e projektit (përndryshe bosh): elementet me klasa të ndryshme janë tipe të ndryshme.</summary>
    public string Concrete { get; init; } = "";
    /// <summary>Tipi: e njëjta gjeometri dhe i njëjti armim = një fletë.</summary>
    public string Key => string.Join("|", new[] { DU, SU, DL, SL, DH, SH }.Select(v => Math.Round(v).ToString())) + "|" + Form;
    string Form => string.Join("|", new[] { Bx, By, Depth, Tf, Tw, Hr }.Select(v => Math.Round(v).ToString()))
                         + string.Concat(Dividers.Select(d => $"|{(d.AlongY ? "y" : "x")}{Math.Round(d.At - (d.AlongY ? X0 : Y0))}:{Math.Round(d.T)}")) + (Concrete.Length > 0 ? "|" + Concrete : "");

    // ==================================================================================================================

    /// <summary>Gropat e projektit: elementet "GROPA…" (themel ose soletë), me radierin sipër dhe armimin.</summary>
    public static List<PitDesign> Run(VkProject p, Urim r, List<string>? log = null, IReadOnlyList<SlabFloorDesign>? designs = null)
    {
        r = r.For(p.Info);
        var res = new List<PitDesign>();
        var shapes = Shapes(p, r);
        if (shapes.Count == 0) return res;
        bool raft = p.Elements.Any(e => e.Cat == Cat.Foundation && e.Outline.Count >= 3 && PlanSheet.KindOf(e) == SlabKind.Raft);
        // Ø e rrjetës së radierit nga projektimi i soletave (më i madhi i radierit), përndryshe nga rregullat
        // (kontrolli, paneli dhe lista e dritares pa projektimet e gatshme: radieri projektohet këtu, që gropa të dalë njësoj si në fletë)
        double raftDia = 0, raftSp = 200;
        if (raft) designs ??= SlabDesign.Run(p, r, null, fl => fl.Lowest);
        if (designs is not null)
            foreach (var fd in designs.Where(x => x.Raft))
                foreach (var s in fd.Sets.Where(s => s.Role == SlabSet.Mesh))
                    if (s.Dia > raftDia) { raftDia = s.Dia; raftSp = s.S; }
        if (raftDia <= 0) raftDia = r.RaftDia.Length > 2 ? r.RaftDia[2] : 16;

        foreach (var pd in shapes)
        {
            pd.RaftDia = raftDia; pd.RaftSpacing = raftSp;
            Design(p, pd, r.With(pd.Concrete), p.Manual.Get(Kind, pd.Id), designs?.Where(x => x.Raft && x.Fl.Slabs.Any(s => s.Kind == SlabKind.Raft && Geo.Inside(s.Outer, pd.Center))).Select(x => x.Q).DefaultIfEmpty(0).Max() ?? 0);
            p.Chosen[$"{Kind}:{pd.Id}"] = pd.Values();
            var same = res.FirstOrDefault(x => x.Mark == pd.Mark && x.Key == pd.Key);
            if (same is not null) { same.Same++; same.Ids.Add(pd.Id); continue; }
            res.Add(pd);
        }
        log?.Add($"Gropat e ashensorit: {res.Sum(x => x.Same)} ({res.Count} tipe), {res.Sum(x => x.Weight):0} kg hekur.");
        foreach (var w in res.SelectMany(x => x.Warnings)) log?.Add(w);
        return res;
    }

    /// <summary>Emrat e gropave sipas elementit – të njëjtët te plani K-SP dhe te fletët K-TH.</summary>
    /// <summary>Blloku i betonit të gropës (mm): kontura me anësoret, faqja dhe trashësia e fundit. Pilotat poshtë tij mbajnë fundin, jo radierin.</summary>
    public sealed record Block(string Id, List<P2> Poly, double Top, double H)
    {
        public double Bottom => Top - H;
        public bool Over(P2 q) => Geo.Inside(Poly, q);
        /// <summary>Koka e pilotës hyn te fundi i gropës.</summary>
        public bool Holds(P3 head) => head.Z <= Top + 1 && head.Z >= Bottom - 500 && Over(head.XY);
        public bool Same(Block? o) => o is not null && Math.Abs(Top - o.Top) < 1 && Math.Abs(H - o.H) < 1 && Poly.Count == o.Poly.Count && Poly.Zip(o.Poly).All(x => (x.First - x.Second).Len < 1);
    }

    public static Block BlockOf(Element e, Urim? rules = null)
    {
        var r = rules ?? Urim.Default; var poly = Geo.Clean(e.Outline.Select(q => q.XY).ToList()); if (Geo.Area(poly) < 0) poly.Reverse(); double h = e.B > 0 ? e.B : r.DefaultFoundation, tw = e.H > 0 ? e.H : r.PitWall > 0 ? r.PitWall : h;
        return new Block(e.Id, Geo.Offset(poly, -tw), e.Outline.Max(q => q.Z), h);
    }

    /// <summary>Blloqet e të gjitha gropave.</summary>
    public static List<Block> Blocks(VkProject p, Urim? r = null) => p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count >= 3 && PlanSheet.KindOf(e) == SlabKind.Pit).Select(e => BlockOf(e, r)).ToList();

    public static Dictionary<string, string> Marks(VkProject p, Urim r) => Shapes(p, r.For(p.Info)).ToDictionary(x => x.Id, x => x.Mark);

    /// <summary>Gjeometria e gropave (pa armimin), me emrat G1, G2… sipas tipit kur modeli nuk i jep.</summary>
    static List<PitDesign> Shapes(VkProject p, Urim r)
    {
        var res = new List<PitDesign>();
        var pits = p.Elements.Where(e => e.Cat is Cat.Slab or Cat.Foundation && e.Outline.Count >= 3 && PlanSheet.KindOf(e) == SlabKind.Pit).ToList();
        if (pits.Count == 0) return res;
        var rafts = p.Elements.Where(e => e.Cat == Cat.Foundation && e.Outline.Count >= 3 && PlanSheet.KindOf(e) == SlabKind.Raft).ToList();
        var named = new Dictionary<string, string>();                       // emri -> tipi (forma dhe vlerat me dorë)
        foreach (var e in pits.OrderBy(x => x.Outline.Average(q => q.X)).ThenBy(x => x.Outline.Average(q => q.Y)))
        {
            var poly = Geo.Clean(e.Outline.Select(q => q.XY).ToList());
            double ang = Turn(poly);
            P2 L(P2 q) => ang == 0 ? q : q.Rot(-ang);
            var bb = Snap(Geo.BoundsOf(poly.Select(L).ToList()));
            var c = Geo.Centroid(poly);
            double zf = e.Outline.Max(q => q.Z);
            var raft = rafts.Where(x => Geo.Inside(x.Outline.Select(q => q.XY).ToList(), c) && x.Outline.Max(q => q.Z) > zf + 100)
                            .OrderBy(x => x.Outline.Max(q => q.Z)).FirstOrDefault();
            double hr = raft is null ? 0 : raft.B > 0 ? raft.B : r.DefaultFoundation;
            double z0 = raft?.Outline.Max(q => q.Z) ?? zf + 1400;
            double tf = e.B > 0 ? e.B : Math.Max(hr, r.DefaultFoundation);
            double tw = e.H > 0 ? e.H : r.PitWall > 0 ? r.PitWall : tf;
            var pd = new PitDesign
            {
                Id = e.Id, Ang = ang, Concrete = ConcreteClass.Own(p.Info, e),
                X0 = bb.MinX, X1 = bb.MaxX, Y0 = bb.MinY, Y1 = bb.MaxY,
                Z0 = z0, Hr = hr, Zf = zf, Tf = tf, Tw = tw, Cover = p.Info.CoverFoundation, HasRaft = raft is not null,
            };
            pd.Ids.Add(e.Id);
            // muret ndarëse të kafazit mbi gropë (dy ashensorë ngjitur): vazhdojnë poshtë deri te fundi
            foreach (var w in p.Of(Cat.Wall).Where(w => Math.Abs(Math.Min(w.P1.Z, w.P2.Z) - z0) <= 150))
            {
                var a = L(w.P1.XY); var b = L(w.P2.XY); var dv = b - a;
                if (dv.Len < 500) continue;
                bool ay = Math.Abs(dv.X) < 1, ax = Math.Abs(dv.Y) < 1;
                if (!ay && !ax) continue;
                double at = ay ? a.X : a.Y, lo = ay ? bb.MinX : bb.MinY, hi = ay ? bb.MaxX : bb.MaxY;
                if (at - w.B / 2 < lo + 100 || at + w.B / 2 > hi - 100) continue;
                double s0 = Math.Min(ay ? a.Y : a.X, ay ? b.Y : b.X), s1 = Math.Max(ay ? a.Y : a.X, ay ? b.Y : b.X);
                double c0 = ay ? bb.MinY : bb.MinX, c1 = ay ? bb.MaxY : bb.MaxX;
                if (s0 > c0 + 1 || s1 < c1 - 1) continue;           // vetëm muret që e ndajnë gropën nga njëra faqe te tjetra
                if (pd.Dividers.Any(x => x.AlongY == ay && Math.Abs(x.At - at) < 1)) continue;
                pd.Dividers.Add(new PitDivider(ay, at, w.B, c0, c1));
            }
            // emri i modelit mbetet; pa emër, tipi i ri merr numrin e parë të lirë
            string type = pd.Form + "|" + string.Join("|", (p.Manual.Get(Kind, e.Id) ?? new Dictionary<string, string>()).OrderBy(x => x.Key).Select(x => $"{x.Key}={x.Value}"));
            pd.Mark = e.Mark.Length > 0 ? e.Mark : named.FirstOrDefault(x => x.Value == type).Key
                      ?? Enumerable.Range(1, pits.Count + 1).Select(i => $"G{i}").First(m => !named.ContainsKey(m) && pits.All(x => x.Mark != m));
            named.TryAdd(pd.Mark, type);
            if (raft is null) pd.Warnings.Add($"Gropa {pd.Mark}: nuk u gjet radieri sipër saj – thellësia u mor 1.40 m.");
            if (Math.Abs(Geo.Area(poly)) < bb.W * bb.H * 0.97)
                pd.Warnings.Add($"Gropa {pd.Mark}: konturi nuk është drejtkëndësh – armimi sipas drejtkëndëshit përreth.");
            res.Add(pd);
        }
        return res;
    }

    /// <summary>Përmasat nga Revit-i me kënd vijnë 1649.6 ose 1650.5: brenda 2 mm merren në 5 mm të plota, rreth të njëjtit mes.</summary>
    static Box Snap(Box b)
    {
        (double, double) S(double a, double c) { double w = c - a, t = Math.Round(w / 5) * 5; return Math.Abs(t - w) is > 1e-6 and < 2 ? ((a + c - t) / 2, (a + c + t) / 2) : (a, c); }
        var (x0, x1) = S(b.MinX, b.MaxX); var (y0, y1) = S(b.MinY, b.MaxY);
        return new Box(x0, y0, x1, y1);
    }

    /// <summary>
    /// Këndi i konturit në plan (rad, −45° … 45°): brinja që jep drejtkëndëshin më të vogël përreth (njësoj të vegjël: brinja më e
    /// gjatë). Gropa e një kafazi me kënd armohet dhe vizatohet sipas mureve të saj, jo sipas fletës.
    /// </summary>
    internal static double Turn(IReadOnlyList<P2> poly)
    {
        double best = 0, area = double.MaxValue, len = 0;
        for (int i = 0; i < poly.Count; i++)
        {
            var dv = poly[(i + 1) % poly.Count] - poly[i];
            if (dv.Len < 1) continue;
            double a = Math.Atan2(dv.Y, dv.X); a -= Math.Round(a / (Math.PI / 2)) * Math.PI / 2;
            var bb = Geo.BoundsOf(poly.Select(q => q.Rot(-a)).ToList()); double ar = bb.W * bb.H;
            if (ar > area * 1.001 || ar > area * 0.999 && dv.Len <= len) continue;
            (best, area, len) = (a, ar, dv.Len);
        }
        return Math.Abs(best) < 1e-3 ? 0 : best;               // nën 0.06° është drejt (numrat e Revit-it)
    }

    static double Pick(IEnumerable<double> dias, double sp, double need, out double prov)
    {
        prov = 0;
        double last = 0;
        foreach (var d in dias)
        {
            last = d;
            prov = Urim.Area(d) * 1000 / sp;
            if (prov >= need) return d;
        }
        return last;
    }

    /// <summary>Vlerat e zgjedhura, në formën që shkruhet te paneli.</summary>
    public Dictionary<string, string> Values() => new()
    {
        ["fundi"] = $"Ø{DU:0}/{Num.Cm5(SU)}", ["muret"] = $"Ø{DL:0}/{Num.Cm5(SL)}", ["gjatësoret"] = $"Ø{DH:0}/{Num.Cm5(SH)}",
    };

    static void Design(VkProject p, PitDesign pd, Urim r, IReadOnlyDictionary<string, string> man, double raftQ)
    {
        double fck = r.Fck, fyk = r.Fyk;
        // ---- ngarkesat: i njëjti presion neto i tokës si radieri; pa të, ngarkesat e kolonave mbi radier / sipërfaqja e tij
        double nSum = p.Of(Cat.Column).Where(e => e.Req is not null && Math.Abs(Math.Min(e.P1.Z, e.P2.Z) - pd.Z0) <= 150).Sum(e => e.Req!.Foot);
        var raft = p.Elements.FirstOrDefault(e => e.Cat == Cat.Foundation && e.Outline.Count >= 3 && PlanSheet.KindOf(e) == SlabKind.Raft
                                                  && Geo.Inside(e.Outline.Select(q => q.XY).ToList(), pd.Center));
        double area = raft is null ? 0 : Math.Abs(Geo.Area(raft.Outline.Select(q => q.XY).ToList())) / 1e6;
        double qNet = area > 0 ? nSum / area : 0;
        pd.Q = Math.Max(raftQ, Math.Max(r.SoilNetMin, Math.Ceiling(qNet / 5) * 5));
        double ground = p.Levels.Count > 0 ? p.Levels.Where(l => l.Elev <= 100).Select(l => l.Elev).DefaultIfEmpty(0).Max() : 0;
        // uji nën fund: 1.35·γw·h − 1.0·pesha e pllakës (pa ngarkesat sipër), kur e kalon presionin e tokës
        double head = r.WaterDepth >= 0 ? Math.Max(0, (ground - r.WaterDepth * 1000 - (pd.Zf - pd.Tf)) / 1000) : 0, lift = 1.35 * 10 * head - 25 * pd.Tf / 1000; bool wet = lift > pd.Q; if (wet) pd.Q = Math.Ceiling(lift / 5) * 5;

        // ---- fundi: inkastruar te muret, drejtimi i shkurtër (në anën e sigurisë, si pllakë njëdrejtimëshe)
        // muret ndarëse e ndajnë fundin në qeliza: hapësira = qeliza më e madhe në drejtimin e shkurtër
        double cx = pd.CellsX.Max(q => q.B - q.A), cy = pd.CellsY.Max(q => q.B - q.A);
        double lx = Math.Min(cx, cy) + pd.Tw, ly = Math.Max(cx, cy) + pd.Tw;
        double lxm = lx / 1000;
        double mSup = pd.Q * lxm * lxm / 12, mSpan = pd.Q * lxm * lxm / 24;
        // Ø e sytheve para U-ve (U-të kalojnë brenda sytheve)
        double dl0 = pd.Tw <= 250 ? 12 : pd.Tw <= 400 ? 14 : 16;
        double duMin = Math.Max(14, pd.RaftDia);
        var uDias = new double[] { 14, 16, 18, 20, 22, 25, 28 }.Where(d => d >= duMin - 1e-6).ToList();
        double sp = r.PitSpacing, du = 0, prov = 0, need = 0, dEff = 0;
        foreach (var s in new[] { sp, 125.0, 100.0 })
        {
            double dTry = uDias[0];
            dEff = pd.Tf - pd.Cover - dl0 - 1.5 * dTry;
            need = Math.Max(Math.Max(WallDesign.AsBending(mSup, dEff, r), WallDesign.AsBending(mSpan, dEff, r)), Eurocode.AsMinFlexure(1000, dEff, fck, fyk));
            du = Pick(uDias, s, need, out prov);
            dEff = pd.Tf - pd.Cover - dl0 - 1.5 * du;
            need = Math.Max(Math.Max(WallDesign.AsBending(mSup, dEff, r), WallDesign.AsBending(mSpan, dEff, r)), Eurocode.AsMinFlexure(1000, dEff, fck, fyk));
            sp = s;
            if (prov >= need) break;
        }
        if (ManualValues.Mesh(man, "fundi") is { } mf)
        {
            du = mf.D; sp = mf.S; prov = Urim.Area(du) * 1000 / sp; pd.Manual = true;
            dEff = pd.Tf - pd.Cover - dl0 - 1.5 * du;
            need = Math.Max(Math.Max(WallDesign.AsBending(mSup, dEff, r), WallDesign.AsBending(mSpan, dEff, r)), Eurocode.AsMinFlexure(1000, dEff, fck, fyk));
        }
        pd.DU = du; pd.SU = sp; pd.MFloor = mSup; pd.AsFloorReq = need; pd.AsFloorProv = prov;
        bool okF = prov >= need - 1e-6;
        pd.Checks.Add($"Fundi: q = {pd.Q:0} kN/m² ({(wet ? $"uji {Num.F(head, "0.0")} m nga poshtë, 1.35·γw·h − pesha" : "presioni neto i tokës")}), l = {lxm:0.00} m, M = ql²/12 = {mSup:0.0} kNm/m, " +
                      $"As,nev = {need:0} mm²/m {(okF ? "≤" : ">")} Ø{du:0}/{Num.Cm5(sp)} = {prov:0} mm²/m {(okF ? "✓" : "✗")}");
        if (!okF) { pd.Fail = true; pd.Warnings.Add($"Gropa {pd.Mark}: fundi nuk kalon (As,nev {need:0} > {prov:0} mm²/m) – rrit trashësinë e fundit."); }

        // ---- muret: shtytja e dheut (dhe e ujit) në qetësi në fund të gropës, inkastruar te radieri dhe te fundi
        double zDepth = Math.Max(0, (ground - pd.Zf) / 1000);
        pd.PWall = WallDesign.EarthLoad(ground, r, 1.35, 1.5)(pd.Zf);
        double hw = Math.Max(0.3, ((pd.Z0 - pd.Hr / 2) - (pd.Zf - pd.Tf / 2)) / 1000);
        pd.MWall = pd.PWall * hw * hw / 12;
        double dw = pd.Tw - pd.Cover - dl0 / 2;
        double wNeed = Math.Max(Math.Max(WallDesign.AsBending(pd.MWall, dw, r), Eurocode.AsMinFlexure(1000, dw, fck, fyk)), 0.001 * pd.Tw * 1000);
        var lDias = new double[] { 12, 14, 16, 18, 20 }.Where(d => d >= dl0 - 1e-6).ToList();
        double sl = r.PitSpacing, wProv = 0, dl = dl0;
        foreach (var s in new[] { sl, 125.0, 100.0 })
        {
            dl = Pick(lDias, s, wNeed, out wProv);
            sl = s;
            if (wProv >= wNeed) break;
        }
        if (ManualValues.Mesh(man, "muret") is { } mw) { dl = mw.D; sl = mw.S; wProv = Urim.Area(dl) * 1000 / sl; pd.Manual = true; }
        pd.DL = dl; pd.SL = sl; pd.AsWallReq = wNeed; pd.AsWallProv = wProv;
        bool okW = wProv >= wNeed - 1e-6;
        pd.Checks.Add($"Muret: p = 1.35·{(head > 0 ? "(K0·γ′·z + uji)" : "K0·γ·z")} + 1.5·K0·q = {pd.PWall:0} kN/m² (z = {zDepth:0.0} m, K0 = {r.SoilK0:0.0}, γ = {r.SoilGamma:0}, q = {r.Surcharge:0}), h = {hw:0.00} m, " +
                      $"M = ph²/12 = {pd.MWall:0.0} kNm/m, As,nev = {wNeed:0} mm²/m {(okW ? "≤" : ">")} sythe Ø{dl:0}/{Num.Cm5(sl)} = {wProv:0} mm²/m {(okW ? "✓" : "✗")}");
        if (!okW) { pd.Fail = true; pd.Warnings.Add($"Gropa {pd.Mark}: muret nuk kalojnë – rrit trashësinë e mureve."); }
        // gjatësoret ≥ 25% e vertikaleve dhe ≥ 0.001·Ac (EC2 9.6.3), hapi ≤ 200 (Urimi)
        double dh = dl >= 16 ? 14 : 12, sh = r.PitLongSpacing;
        while (Urim.Area(dh) * 1000 / sh < Math.Max(0.25 * wProv, 0.0005 * pd.Tw * 1000) && dh < 16) dh += 2;
        double hNeed = Math.Max(0.25 * wProv, 0.0005 * pd.Tw * 1000);
        if (ManualValues.Mesh(man, "gjatësoret") is { } mh) { dh = mh.D; sh = mh.S; pd.Manual = true; }
        pd.DH = dh; pd.SH = sh;
        double hProv = Urim.Area(dh) * 1000 / sh;
        if (pd.Manual)
        {
            bool okH = hProv >= hNeed - 1;
            pd.Checks.Add($"Gjatësoret e mureve: As,nev = {hNeed:0} mm²/m {(okH ? "≤" : ">")} Ø{dh:0}/{Num.Cm5(sh)} = {hProv:0} mm²/m {(okH ? "✓" : "✗")}");
            if (!okH) { pd.Fail = true; pd.Warnings.Add($"Gropa {pd.Mark}: gjatësoret Ø{dh:0}/{Num.Cm5(sh)} nuk mjaftojnë ({hNeed:0} mm²/m)."); }
        }

        Positions(pd, r);
    }

    /// <summary>Pozicionet, numri dhe gjatësitë (r. LengthStep) – qendrat e shufrave si në prerjet e fletës.</summary>
    static void Positions(PitDesign pd, Urim r)
    {
        double c = pd.Cover, dl = pd.DL, du = pd.DU, dh = pd.DH, step = r.LengthStep;
        double xo = pd.Bx + 2 * pd.Tw, yo = pd.By + 2 * pd.Tw;
        double inset = c + dl + du / 2;                         // U-të brenda sytheve
        double legX = pd.ZUTop - pd.ZUBot;                      // U-X: krahu = nga shtresa e poshtme te e sipërmja
        double legY = legX - 2 * du;                            // U-Y: shtresa e dytë (sipër U-X poshtë, poshtë U-X sipër)
        int Count(double len, double s) => (int)Math.Floor(len / s + 1e-9) + 1;

        PitBar U(string name, double horiz, double leg, int nAcross)
        {
            // krahët në cm të plota poshtë, L poshtë në hapin e gjatësive (mbulesa rritet ≤ 5 cm), pjesa e mesme = L − 2·krah:
            // etiketat e skicës dhe të tabelës mbledhin saktë L
            leg = Math.Floor(leg / 10) * 10;
            double l = Math.Floor((horiz + 2 * leg) / step + 1e-9) * step;
            horiz = l - 2 * leg;
            return new PitBar
            {
                Name = name, Shape = "U", Dia = du, Spacing = pd.SU, Count = 2 * nAcross, Length = l,
                Sketch = new() { new(leg, 0), new(0, 0), new(0, horiz), new(leg, horiz) },
                Text = $"{Num.Cm(leg)}+{Num.Cm(horiz)}+{Num.Cm(leg)}",
            };
        }
        // U-X: shtrihen në X (nga faqja e jashtme te tjetra), të vendosura çdo SU përgjatë Y në gjithë gjerësinë e jashtme
        double hx = xo - 2 * inset, hy = yo - 2 * inset;
        pd.Bars.Add(U("U-X", hx, legX, Count(yo - 2 * inset, pd.SU)));
        pd.Bars.Add(U("U-Y", hy, legY, Count(xo - 2 * inset, pd.SU)));

        // sythet: nga fundi i bllokut te faqja e sipërme e radierit, gjerësia = mur − 2c
        double lw = pd.Tw - 2 * c - dl, lh = pd.Z0 - pd.Zb - 2 * c - dl;
        int nLoopY = Count(yo - 2 * c - dl, pd.SL);              // muret në Y (perëndim, lindje), përgjatë gjithë gjatësisë
        int nLoopX = Math.Max(0, Count(pd.Bx - 2 * c, pd.SL));    // muret në X, ndërmjet mureve tërthore
        double hook = r.StirrupHook(dl);
        pd.Bars.Add(new PitBar
        {
            Name = "sythe", Shape = "sythe", Role = BarRole.Stirrup, Dia = dl, Spacing = pd.SL, Count = 2 * nLoopY + 2 * nLoopX,
            Length = Num.Up(2 * (lw + lh) + 2 * hook, step),
            Sketch = new() { new(0, 0), new(lw, 0), new(lw, lh), new(0, lh) },
            Text = $"{Num.Cm(lw + dl)}x{Num.Cm(lh + dl)}",
        });

        // gjatësoret: faqja e jashtme nga sipër shtresave të poshtme të fundit, e brendshmja nga fundi i gropës, deri te maja
        // faqja e jashtme vetëm nën radier (sipër saj është rrjeta e radierit); e brendshmja në gjithë lartësinë e gropës
        double zHi = pd.Z0 - c - dl - dh / 2, zHiOut = pd.Z0 - pd.Hr - dh / 2 - 10;
        void Rows(List<double> zs, double zLo, double zTop)
        {
            if (zTop - zLo < 100) return;
            int n = Math.Max(2, (int)Math.Ceiling((zTop - zLo) / pd.SH - 1e-9) + 1);
            for (int i = 0; i < n; i++) zs.Add(zLo + (zTop - zLo) * i / (n - 1));
        }
        if (pd.Below) Rows(pd.ZOut, pd.ZUBot + 2 * du + dh / 2 + 5, zHiOut);
        Rows(pd.ZIn, pd.Zf + c + dh / 2, zHi);
        int perWall = pd.ZOut.Count + pd.ZIn.Count;
        double lx = Num.Up(xo - 2 * c, step), ly = Num.Up(yo - 2 * c, step);
        pd.Bars.Add(new PitBar { Name = "gjatësore X", Dia = dh, Spacing = pd.SH, Count = 2 * perWall, Length = lx, Sketch = new() { new(0, 0), new(0, lx) }, Text = Num.Cm(lx) });
        pd.Bars.Add(new PitBar { Name = "gjatësore Y", Dia = dh, Spacing = pd.SH, Count = 2 * perWall, Length = ly, Sketch = new() { new(0, 0), new(0, ly) }, Text = Num.Cm(ly) });
        // muret ndarëse: sythe të mbyllura nga fundi i bllokut te faqja e sipërme e radierit (nën murin ndarës të kafazit)
        // dhe gjatësoret në të dy faqet, të ankoruara deri te faqet e jashtme të mureve të gropës
        if (pd.Dividers.Count > 0)
        {
            double tdv = pd.Dividers.Min(x => x.T);
            double lwd = Math.Max(60, tdv - 2 * c - dl);
            if (tdv - 2 * c - dl < 60) pd.Warnings.Add($"Gropa {pd.Mark}: muri ndarës {Num.Cm(tdv)} cm është i hollë për sythe Ø{dl:0} me mbulesë {Num.Cm(c)} cm.");
            int nDl = pd.Dividers.Sum(x => Count(x.Len, pd.SL));
            pd.Bars.Add(new PitBar
            {
                Name = "sythe ndarëse", Shape = "sythe", Role = BarRole.Stirrup, Dia = dl, Spacing = pd.SL, Count = nDl,
                Length = Num.Up(2 * (lwd + lh) + 2 * hook, step),
                Sketch = new() { new(0, 0), new(lwd, 0), new(lwd, lh), new(0, lh) },
                Text = $"{Num.Cm(lwd + dl)}x{Num.Cm(lh + dl)}",
            });
            double ld = Num.Up(pd.Dividers.Max(x => x.Len) + 2 * (pd.Tw - c), step);
            pd.Bars.Add(new PitBar
            {
                Name = "gjatësore ndarëse", Dia = dh, Spacing = pd.SH, Count = pd.Dividers.Count * 2 * pd.ZIn.Count, Length = ld,
                Sketch = new() { new(0, 0), new(0, ld) }, Text = Num.Cm(ld),
            });
        }
        // kalorësit (kavallota) e fundit: mbajnë rrjetën e sipërme mbi të poshtmen, 1 copë / PitChairArea m² (Objekti D: Ø14 1/2 m²)
        double dch = Math.Max(12, du - 4), rise = Math.Floor((legX - 3 * du - dch) / 10) * 10, foot = 350, topL = 500;
        pd.ChairArea = r.PitChairArea;
        int nCh = Math.Max(2, (int)Math.Ceiling(xo * yo / 1e6 / r.PitChairArea - 1e-9));
        double lch = Num.Up(2 * foot + 2 * rise + topL, step);
        topL = lch - 2 * rise - 2 * foot;                         // pjesa e sipërme merr diferencën: brinjët në cm të plotë
        pd.Bars.Add(new PitBar
        {
            Name = "kalorës", Shape = "kalorës", Dia = dch, Count = nCh, Length = lch,
            Sketch = new() { new(0, 0), new(0, foot), new(rise, foot), new(rise, foot + topL), new(0, foot + topL), new(0, 2 * foot + topL) },
            Text = $"{Num.Cm(foot)}+{Num.Cm(rise)}+{Num.Cm(topL)}+{Num.Cm(rise)}+{Num.Cm(foot)}",
            Note = $"1 copë / {r.PitChairArea.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} m²",
        });
        for (int i = 0; i < pd.Bars.Count; i++) pd.Bars[i].Nr = i + 1;
    }
}
