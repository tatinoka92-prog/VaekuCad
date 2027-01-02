using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>Pjesët e armimit të murit (RebarSet.Part) dhe emrat e tyre në fletë.</summary>
public static class WallPart
{
    public const string Starter = "AN", Vert = "V", EndVert = "VS", Hor = "H", HorHoop = "HS", HorU = "HU", Hoop = "SS", Link = "LD",
                        TopCap = "KU", EndCap = "KS", Corner = "LQ", Trim = "HA", Diag = "HD", Lintel = "AR", LintelHoop = "SA", Own = "DO";

    public static string Name(string part) => part switch
    {
        Starter => "ankera", Vert => "vertikale", EndVert => "vertikale skaji", Hor => "horizontale",
        HorHoop => "horizontale e mbyllur", HorU => "horizontale U", Hoop => "stafë skaji",
        Link => "lidhëse", TopCap => "kapëse U", EndCap => "kapëse U skaji", Corner => "L qosheje", Trim => "rreth hapjes",
        Diag => "diagonale", Lintel => "arkitra", LintelHoop => "stafë arkitre", Own => "shtesë", _ => part,
    };

    /// <summary>Shufrat e rrjetës (kontrolli i ρv/ρh): trupi, skajet dhe horizontalet.</summary>
    public static bool IsMesh(string part) => part is Vert or EndVert or Hor or HorHoop or HorU;
    /// <summary>Horizontalet e trupit në çfarëdo forme (të drejta, stafë e mbyllur, U).</summary>
    public static bool IsHor(string part) => part is Hor or HorHoop or HorU;
    public static bool IsVertical(string part) => part is Vert or EndVert or Starter;
}

/// <summary>Lloji i skajit të murit (në një kat).</summary>
public enum EndKind
{
    /// <summary>Skaj i lirë.</summary>
    Free,
    /// <summary>Anë dere (skaj i lirë i shtyllës së murit nën arkitër).</summary>
    Jamb,
    /// <summary>Qoshe L; ky mur zotëron katrorin e qoshes (shkon deri te faqja e jashtme).</summary>
    CornerOwn,
    /// <summary>Qoshe L; katrori i qoshes i përket murit tjetër (ky ndalet te faqja e tij e brendshme).</summary>
    CornerOther,
    /// <summary>Kryqëzim T: ky mur takon trupin e një tjetri.</summary>
    Tee,
    /// <summary>Koloncina në trup: një mur tjetër e takon (T) ose e kalon (+) këtë mur aty.</summary>
    Mid,
    /// <summary>Faqja e një kolone: skajin e mban kolona, muri nuk bën koloncinë; horizontalet hyjnë deri te faqja e saj e përtejme.</summary>
    Column,
}

/// <summary>Skaji i murit në një kat.</summary>
public sealed class WallEnd
{
    public EndKind Kind { get; init; }
    /// <summary>u e faqes së betonit të këtij muri.</summary>
    public double Face { get; init; }
    /// <summary>T dhe qoshja e huaj: u e faqes së largët të murit tjetër; te kolona faqja e saj e largët; përndryshe = Face.</summary>
    public double Far { get; init; }
    /// <summary>+1: muri shtrihet nga Face drejt +u (fillimi); −1 (fundi).</summary>
    public int In { get; init; }
    public WallStack? Other { get; init; }
    public double OtherT { get; init; }
    /// <summary>Drejtimi global i murit tjetër, larg qoshes (për shufrat L).</summary>
    public P2 OtherDir { get; init; }
    /// <summary>Skaji takon një mur tjetër (qoshe me çdo kënd, thyerje ose T), jo skaj i lirë.</summary>
    public bool Meets { get; init; }
    /// <summary>Kolona që e mban skajin (vetëm EndKind.Column).</summary>
    public WallColumn? Column { get; init; }
    /// <summary>Sa vazhdojnë horizontalet drejt përtej skajit, brenda murit më të trashë në të njëjtën vijë (0: mbyllen te faqja).</summary>
    public double On { get; init; }
}

/// <summary>Elementi skajor në një kat: shufrat (u), stafa e jashtme dhe stafat e brendshme.</summary>
public sealed class WallZone
{
    public WallEnd End { get; init; } = null!;
    public List<double> Bars { get; } = new();
    /// <summary>Shtrirja e stafës së jashtme (u e vijës qendrore).</summary>
    public double HoopA { get; set; }
    public double HoopB { get; set; }
    /// <summary>Gjatësia e elementit skajor (lc, mm) dhe gjatësia e shtyllës që e përcakton.</summary>
    public double Lc { get; set; }
    /// <summary>Katrori i takimit me murin tjetër (vetëm EndKind.Mid) dhe nëse shufrat e tij i ka ky mur.</summary>
    public double CoreA { get; set; }
    public double CoreB { get; set; }
    public bool Own { get; set; } = true;
    public double Min => Math.Min(HoopA, HoopB);
    public double Max => Math.Max(HoopA, HoopB);
    /// <summary>Kthesa e murit: stafa e jashtme është një e vetme me murin tjetër.</summary>
    public WallBend? Bend { get; set; }
    /// <summary>Vertikalja te kthesa (u në bosht): te secila faqe bie pak më tej, brenda thyerjes së stafës.</summary>
    public (double U, double Plus, double Minus)? Knee { get; set; }
    /// <summary>u e vërtetë e vertikales u në faqen f.</summary>
    public double At(double u, int f) => Knee is { } k && Math.Abs(u - k.U) < 1 ? f > 0 ? k.Plus : k.Minus : u;
    /// <summary>u e kthesës, kur koloncina thyhet te muri tjetër (shufra atje mbahet nga këndi i stafës së thyer).</summary>
    public double? Turn { get; set; }
    /// <summary>Stafat e brendshme i plotësoi programi sepse koloncina duhet ngujuar.</summary>
    public bool AutoTies { get; set; }
    /// <summary>Rreshtat ose stafat i ka vendosur inxhinieri (<see cref="HandBound"/>).</summary>
    public bool ByHand { get; set; }
    /// <summary>Programi nuk e kishte këtë koloncinë: e shtoi inxhinieri.</summary>
    public bool Added { get; init; }
    /// <summary>Stafat e brendshme me dorë (u e dy rreshtave; A = B stafë C); null = 2–3, 4–5 … si i vë programi.</summary>
    public List<(double A, double B)>? Ties { get; set; }
}

/// <summary>Plani i një kati të murit: skajet, hapjet, shtyllat, elementet skajore dhe pozitat e vertikaleve.</summary>
public sealed class WallLevel
{
    public WallStorey St { get; init; } = null!;
    public int K { get; init; }
    /// <summary>Armimi me dorë i katit; null = i programit.</summary>
    public HandWallLevel? Hand { get; set; }
    public WallEnd E0 { get; set; } = null!;
    public WallEnd E1 { get; set; } = null!;
    public double Ue0 => E0.Face;
    public double Ue1 => E1.Face;
    public double Lw => Ue1 - Ue0;
    public List<WallOpening> Doors { get; } = new();
    public List<WallOpening> Windows { get; } = new();
    /// <summary>Shtyllat e murit nën kokat e dyerve (A, B) me skajet e tyre.</summary>
    public List<(double A, double B, WallEnd EA, WallEnd EB)> Piers { get; } = new();
    public List<WallZone> Zones { get; } = new();
    /// <summary>Pozitat u të vertikaleve (të njëjta në të dy faqet) dhe elementi skajor ku bien.</summary>
    public List<(double U, WallZone? Zone)> Us { get; } = new();
    /// <summary>Dyert dhe dritaret që i pret rrafshi horizontal në kuotën z.</summary>
    public IEnumerable<WallOpening> OpeningsAt(double z) => Doors.Concat(Windows).Where(o => z >= o.Z0 - 1 && z <= o.Z1 + 1);
    public WallOpening? DoorAt(double u) => Doors.FirstOrDefault(d => u > d.U0 + 1 && u < d.U1 - 1);
    public WallOpening? WindowAt(double u) => Windows.FirstOrDefault(d => u > d.U0 + 1 && u < d.U1 - 1);
    public bool Solid(double u) => u >= Ue0 - 1 && u <= Ue1 + 1 && DoorAt(u) is null;
    /// <summary>NEd (kN) në këmbën e katit dhe νd = NEd/(Ac·fcd); te kafazi νd e gjithë kafazit.</summary>
    public double NEd { get; set; }
    public double Nu { get; set; }
    /// <summary>Kati prek zonën kritike (aty kërkohet ngujimi).</summary>
    public bool Critical { get; set; }
    /// <summary>Kati ku vlejnë gjatësia dhe Ø i ngujimit: zona kritike dhe, në DCH, edhe kati mbi të (EC8 5.5.3.4.5).</summary>
    public bool Confined { get; set; }
    /// <summary>
    /// Shtyllëza pranë derës: gjatësia ≤ 4·t dhe e tëra element skajor. Nuk është mur (EC8 5.1.2, EC2 9.6.1): armohet si kolonë,
    /// me vertikale dhe stafa të mbyllura, pa horizontale trupi.
    /// </summary>
    public bool Stub(double a, double b) => Piers.Any(q => Math.Abs(q.A - a) < 2 && Math.Abs(q.B - b) < 2 && q.EA.Kind != EndKind.Column && q.EB.Kind != EndKind.Column && (q.EA.Kind == EndKind.Jamb || q.EB.Kind == EndKind.Jamb) && q.B - q.A <= 4 * St.T + 1
        && Zones.Where(z => z.Bars.Count > 0 && z.Bars[0] >= q.A - 1 && z.Bars[0] <= q.B + 1).ToList() is [var one] && one.Lc >= q.B - q.A - 1);
    /// <summary>Shtylla (ndërmjet dyerve) ku bie elementi skajor; me kolonat që muri takon, sepse punojnë bashkë.</summary>
    public double PierOf(WallZone z) => Piers.Where(q => z.Bars.Count > 0 && z.Bars[0] >= q.A - 1 && z.Bars[0] <= q.B + 1).Select(q => Run(q.A, q.B)).DefaultIfEmpty(Lw).First();
    /// <summary>Gjatësia lw e murit që punon si një ku bie copa a..b: nga dera (ose skaji) te dera tjetër, me kolonat brenda dhe në skaje.</summary>
    public double Run(double a, double b)
    {
        if (St.Columns.Count == 0) return b - a;
        double u = (a + b) / 2, lo = E0.Kind == EndKind.Column ? E0.Far : Ue0, hi = E1.Kind == EndKind.Column ? E1.Far : Ue1;
        foreach (var d in Doors) { if (d.U1 <= u) lo = Math.Max(lo, d.U1); if (d.U0 >= u) hi = Math.Min(hi, d.U0); }
        return Math.Max(b - a, hi - lo);
    }
    /// <summary>Kolonat në trupin e murit dhe në skajet e tij, të shtrira në këtë kat.</summary>
    public WallColumn? ColumnAt(double u) => St.Columns.FirstOrDefault(c => u > c.U0 && u < c.U1);
}

/// <summary>
/// Plani i armimit të një muri (pa krijuar shufrat): diametrat, hapat, zona kritike, elementet skajore dhe llogaritja
/// e bazamentit. E përdorin detajuesi, kontrolli dhe fletët, që të thonë të njëjtën gjë.
/// </summary>
public sealed class WallPlan
{
    public WallStack S { get; init; } = null!;
    public bool Seismic => S.Kind != WallKind.Basement;
    public List<WallLevel> Levels { get; } = new();
    public int DvIn { get; set; }
    public int DvOut { get; set; }
    public int Dh { get; set; }
    public int De { get; set; }
    public int Dst { get; set; }
    public int Dl { get; set; }
    /// <summary>
    /// Horizontalet thyhen brenda stafave të elementit skajor (Objekti D): në trup jashtë vertikaleve, në skaj
    /// ndërmjet stafës dhe vertikaleve. Vertikalet e skajit futen Ø e stafës + Ø e horizontales.
    /// </summary>
    public bool Crank { get; set; }
    public int Dcap { get; set; }
    public double Sv { get; set; }
    public double Sh { get; set; }
    /// <summary>Zona kritike (kuotat absolute, mm) dhe hcr.</summary>
    public double CritBot { get; set; }
    public double CritTop { get; set; }
    public double Hcr { get; set; }
    public double SCrit { get; set; }
    public double SNorm { get; set; }
    public double CoverIn { get; set; }
    public double CoverOut { get; set; }
    public double CoverTop { get; set; }
    public double Kicker { get; set; }
    public BasementResult? Basement { get; set; }
    /// <summary>Nga vjen NEd: "me dorë" ose "vlerësim nga sipërfaqja, G + 0.3Q".</summary>
    public string NFrom { get; set; } = "";
    /// <summary>Gjatësia më e vogël e elementit skajor nga ngujimi (xu·(1 − εcu2/εcu2,c)); 0 = vetëm 0.15·lw dhe 1.5·bw.</summary>
    public double LcMin { get; set; }
    /// <summary>Ø i stafave të skajit mbi zonën e ngujuar kur ngujimi e ka rritur Dst; 0 = njësoj.</summary>
    public int DstUp { get; set; }
    public int DstOf(WallLevel L) => L.Hand is { Dst: > 0 } h ? h.Dst : NeedOf(L.St) is { Ds: > 0 } n ? Math.Max(n.Ds, L.Confined || DstUp == 0 ? Dst : DstUp) : L.Confined || DstUp == 0 ? Dst : DstUp;
    /// <summary>Hapi i stafave të kati: brenda zonës kritike dhe jashtë saj; te copat e shkurtra pranë dyerve ato mbajnë edhe prerjen.</summary>
    public double HoopCrit(WallStorey st) => NeedOf(st) is { Ss: > 0 } n ? Math.Min(n.Ss, SCrit) : SCrit;
    public double HoopNorm(WallStorey st) => NeedOf(st) is { Ss: > 0 } n ? Math.Min(n.Ss, SNorm) : SNorm;
    /// <summary>Kati i planit që i përket këtij kati të murit.</summary>
    public WallLevel? LevelOf(WallStorey st) { foreach (var x in Levels) if (ReferenceEquals(x.St, st)) return x; return null; }
    HandWallLevel? Own(WallStorey st) => HasHand ? LevelOf(st)?.Hand : null;
    /// <summary>Të paktën një kat ka armim me dorë.</summary>
    public bool HasHand { get; set; }
    // vlerat e katit: ato të gjithë murit, veç kur inxhinieri i ka ndryshuar te "Armimi"
    public int EndDia(WallStorey st) => Own(st) is { De: > 0 } h ? h.De : NeedOf(st)?.De ?? De;
    public int BodyDia(WallStorey st, int f) => Own(st) is { } h && (Earth != 0 && f == Earth ? h.DvOut : h.Dv) is > 0 and var d ? d : Math.Max(NeedOf(st)?.Dv ?? 0, Under(st)?.Dv ?? Dv(f));
    public double VStep(WallStorey st) => Own(st) is { Sv: > 0 } h ? h.Sv : NeedOf(st)?.Sv ?? Under(st)?.Sv ?? Sv;
    public int HorDia(WallStorey st) => Own(st) is { Dh: > 0 } h ? h.Dh : Hor.Count > 0 && Hor.TryGetValue(st, out var q) ? q.D : NeedOf(st)?.Dh ?? Under(st)?.Dh ?? Dh;
    public double HStep(WallStorey st) => Own(st) is { Sh: > 0 } h ? h.Sh : Hor.Count > 0 && Hor.TryGetValue(st, out var q) ? q.S : NeedOf(st)?.Sh ?? Under(st)?.Sh ?? Sh;
    /// <summary>Katet ku horizontalet u dendësuan sipas vertikaleve të vëna (EC2 9.6.3(1)).</summary>
    public Dictionary<WallStorey, (int D, double S)> Hor { get; } = new();
    /// <summary>As (mm²/m, të dyja faqet) e vertikaleve të trupit siç vihen në kat, jashtë elementeve skajore; 0 kur muri nuk ka vertikale trupi.</summary>
    public double WebAs(WallLevel L)
    {
        double n = 0, w = 0; bool doors = L.Doors.Count + L.Windows.Count > 0; var us = L.Us;
        for (int i = 0; i < us.Count; i++)
        {
            if (us[i].Zone is not null) continue;
            double Gap(int j) => j < 0 || j >= us.Count || Math.Abs(us[j].U - us[i].U) is var g && doors && g > 600 ? 0 : Math.Abs(us[j].U - us[i].U);
            n++; w += (Gap(i - 1) + Gap(i + 1)) / 2;
        }
        return w <= 0 ? 0 : n * (Urim.Area(BodyDia(L.St, 1)) + Urim.Area(BodyDia(L.St, -1))) * 1000 / w;
    }
    /// <summary>Prerjet me forcat e MIDAS-it (<see cref="WallDemand"/>); bosh kur muri nuk ka forca nga analiza.</summary>
    public List<WallSection> Sections { get; } = new();
    /// <summary>Hekuri më i fortë që kërkojnë këto forca, sipas numrit të katit; bosh kur mjafton ai i rregullave.</summary>
    public Dictionary<int, WallNeed> Needs { get; } = new();
    /// <summary>Arkitra mbi çdo derë dhe dritare të murit, me hekurin e saj.</summary>
    public List<LintelPlan> Lintels { get; } = new();
    public LintelPlan? Lintel(WallLevel L, WallOpening o) => Lintels.FirstOrDefault(x => x.K == L.K && ReferenceEquals(x.O, o));
    WallNeed? NeedOf(WallStorey st) { if (Needs.Count == 0) return null; foreach (var x in Levels) if (ReferenceEquals(x.St, st)) return Needs.GetValueOrDefault(x.K); return null; }
    /// <summary>Hapi më i madh i vertikaleve të skajit në katin k: ai i rregullave, ose më i dendur kur e kërkojnë forcat.</summary>
    public double EndStep(int k, Urim r) => Needs.GetValueOrDefault(k) is { Se: > 0 and var s } ? Math.Min(s, r.WallEndBarSpacing) : r.WallEndBarSpacing;
    /// <summary>Diafragma ose kafazi me dhe në njërën anë: rrjeta e trupit në katet nën tokë (<see cref="Basement"/> jep llogaritjen); bosh te muret e tjera.</summary>
    public Dictionary<WallStorey, (int Dv, double Sv, int Dh, double Sh)> Soil { get; } = new();
    (int Dv, double Sv, int Dh, double Sh)? Under(WallStorey st) => Soil.Count > 0 && Soil.TryGetValue(st, out var m) ? m : null;
    /// <summary>Ø e stafës që përcakton vendin e vertikaleve të skajit.</summary>
    public int HoopDia(WallStorey st) => Own(st) is { Dst: > 0 } h ? h.Dst : Math.Max(Dst, NeedOf(st)?.Ds ?? 0);
    /// <summary>Vija qendrore e stafës së skajit: largësia ndërmjet dy krahëve të gjatë (b0 e bërthamës).</summary>
    public double CoreB(WallStorey st) => VHoop(st, 1, HoopDia(st)) - VHoop(st, -1, HoopDia(st));
    /// <summary>v i vijës qendrore të stafës së skajit në faqen f (te bazamenti shtresa nga dheu është më e trashë).</summary>
    public double VHoop(WallStorey st, int f, int dst) => VVert(st, f, true) + f * (EndDia(st) / 2.0 + (Crank ? HorDia(st) : 0) + dst / 2.0);
    /// <summary>Ngujimi i çdo elementi skajor në katet e zonës kritike, me stafat e zgjedhura (Dst/SCrit).</summary>
    public IEnumerable<(WallLevel L, WallZone Z, WallConfined C)> Confined(Urim r)
    {
        foreach (var L in Levels.Where(x => x.Critical))
            foreach (var z in L.Zones.Where(z => z.Bars.Count > 1))
            {
                // skaji që zë tërë shtyllën: s'ka trup, vertikalet e shpërndara janë ato të skajit (shtyllëza pranë derës: si kolonë, ωv = 0)
                double pier = L.PierOf(z), asv = L.Piers.Any(q => z.Bars[0] >= q.A - 1 && z.Bars[0] <= q.B + 1 && L.Stub(q.A, q.B)) ? 0 : z.Lc >= pier - 1 ? 2 * z.Bars.Count * Urim.Area(EndDia(L.St)) * 1000 / pier : (Urim.Area(BodyDia(L.St, 1)) + Urim.Area(BodyDia(L.St, -1))) * 1000 / Web(L);
                yield return (L, z, WallConfinement.Of(z.Bars, WallConfinement.Hoops(z, EndDia(L.St), HoopDia(L.St)), CoreB(L.St), HoopDia(L.St), EndDia(L.St), L.Hand is { S1: > 0 } h ? h.S1 : SCrit, L.Nu,
                    WallConfinement.OmegaV(asv, L.St.T, r), L.St.T, pier, r));
            }
    }
    /// <summary>Hapi i vërtetë i vertikaleve të trupit (rrumbullakimi e bën më të vogël se Sv).</summary>
    double Web(WallLevel L)
    {
        double s = VStep(L.St);
        for (int i = 1; i < L.Us.Count; i++)
            if ((L.Us[i].Zone is null || L.Us[i - 1].Zone is null) && L.Us[i].U - L.Us[i - 1].U is > 60 and var g) s = Math.Min(s, g);
        return s;
    }
    /// <summary>Faqja nga dheu (+1/−1); 0 te muret sizmike.</summary>
    public int Earth => S.EarthSide;
    public int Dv(int f) => Earth != 0 && f == Earth ? DvOut : DvIn;
    /// <summary>Mbulesa e faqes f në kat: nga dheu më e trashë (te diafragma vetëm në katet nën tokë).</summary>
    public double Cover(WallStorey st, int f) => Earth != 0 && f == Earth || S.Soil != 0 && f == S.Soil && Soil.ContainsKey(st) ? CoverOut : CoverIn;
    /// <summary>v i vertikaleve në faqen f (zona = elementi skajor).</summary>
    public double VVert(WallStorey st, int f, bool zone)
    {
        int d = zone ? EndDia(st) : BodyDia(st, f), dh = HorDia(st), dst = HoopDia(st);
        double inset = Seismic ? (zone && Crank ? dst + dh : Math.Max(dh, zone ? dst : Dl)) + d / 2.0 : (zone ? dst : Dl) + d / 2.0;
        return st.Off + f * (st.T / 2 - Cover(st, f) - inset);
    }
    /// <summary>v i horizontaleve në faqen f.</summary>
    public double VHor(WallStorey st, int f) => Seismic
        ? st.Off + f * (st.T / 2 - Cover(st, f) - HorDia(st) / 2.0)
        : st.Off + f * (st.T / 2 - Cover(st, f) - Math.Max(Dl + BodyDia(st, f), Levels.Any(L => L.Zones.Count > 0) ? HoopDia(st) + EndDia(st) : 0) - HorDia(st) / 2.0);
    /// <summary>"Ø12/20" e vertikaleve të trupit në faqen f.</summary>
    public string VText(int f) => $"Ø{Dv(f)}/{Num.Cm5(Sv)}";
    public string VText(WallStorey st, int f) => $"Ø{BodyDia(st, f)}/{Num.Cm5(VStep(st))}";
    public string HText => $"Ø{Dh}/{Num.Cm5(Sh)}";
    public string HTextOf(WallStorey st) => $"Ø{HorDia(st)}/{Num.Cm5(HStep(st))}";
}

/// <summary>
/// Armimi i mureve sipas Urimit, EC2 9.6 dhe EC8 5.4.3.4 (docs/MURET_MODELET.md): rrjeta në dy faqe, elementet skajore
/// me stafa të mbyllura të mbivendosura, kapëse U te skajet dhe lart, shufra L te qoshet, ankera nga themeli,
/// mbivendosje mbi çdo soletë, hapjet me shufra anësore dhe diagonale, arkitra mbi dyer, lidhëse të mbyllura.
/// Muri i bazamentit llogaritet nga shtytja e dheut.
/// </summary>
public static partial class WallDetailer
{
    public const string Tag = "VKW:";
    /// <summary>Lloji i ndryshimeve me dorë në vk_manual.json.</summary>
    public const string Kind = "mur";

    /// <summary>Çelësi i qëndrueshëm i murit për ndryshimet me dorë: id e elementit të katit më të ulët.</summary>
    public static string Key(WallStack s) => s.Storeys.SelectMany(st => st.Els).FirstOrDefault()?.Id ?? s.Id;

    public static Walls.Result Run(VkProject p, Urim r, List<string> log)
    {
        r = r.For(p.Info);
        foreach (var w in p.Of(Cat.Wall)) w.Rebar.RemoveAll(x => x.Origin == "auto");
        var res = Walls.Build(p, r, pools: false);
        int n = 0, kept = 0;
        foreach (var s in res.Stacks)
        {
            if (Kept(s)) { kept++; continue; }
            bool ok = Guard.Try(log, "muri " + (s.Storeys.FirstOrDefault()?.Els.FirstOrDefault()?.Mark ?? "?"), () =>
            {
                var plan = Plan(p, res, s, r);
                new Job(p, plan, r.Of(s.Els)).Run();
            });
            if (ok) n++;
            else foreach (var st in s.Storeys) foreach (var e in st.Els) e.Rebar.RemoveAll(x => x.Origin == "auto");
        }
        if (n > 0 || kept > 0)
            log.Add($"Muret: u armuan {n} mure sipas rregullave" + (kept > 0 ? $", {kept} kanë armim nga Revit/me dorë (vetëm kontrollohen)." : "."));
        Passing(res, log);
        return Walls.Build(p, r, pools: false);
    }

    /// <summary>Muret që te modeli e kalojnë qoshen me njëri-tjetrin: betoni dhe hekuri mbarojnë te takimi i akseve; inxhinieri e sheh që ta rregullojë modelin.</summary>
    static void Passing(Walls.Result res, List<string> log)
    {
        const double lim = 300; var seen = new HashSet<string>();
        foreach (var s in res.Stacks)
            foreach (var st in s.Storeys)
                for (int e = 0; e < 2; e++)
                {
                    if (st.Ends[e] is not { Kind: "L" } j || double.IsNaN(j.Node)) continue;
                    double past = e == 0 ? j.Node - st.U0 : st.U1 - j.Node; if (past < lim || !seen.Add($"{s.Mark}|{j.Other.Mark}|{e}")) continue;
                    log.Add($"Kujdes: muri {s.Mark} ({st.BaseName}) te modeli e kalon qoshen me murin {j.Other.Mark} me {Num.F(Math.Round(past / 10))} cm. Betoni dhe hekuri i tij mbarojnë te qoshja; po të duhet pjesa përtej, zhvendos skajin e murit te modeli.");
                }
    }

    /// <summary>
    /// Riarmon vetëm muret e dhëna mbi strukturën e lexuar një herë (dritarja "Armimi": çdo ndryshim shihet menjëherë) dhe rifreskon hekurat
    /// e kateve të tyre. Kthen planet; muret me armim nga Revit nuk preken.
    /// </summary>
    internal static Dictionary<WallStack, WallPlan> Again(VkProject p, Walls.Result res, Urim r, IReadOnlyList<WallStack> only)
    {
        r = r.For(p.Info); var plans = new Dictionary<WallStack, WallPlan>(ReferenceEqualityComparer.Instance);
        foreach (var s in only) { var kept = Kept(s); if (!kept) foreach (var st in s.Storeys) { foreach (var e in st.Els) e.Rebar.RemoveAll(x => x.Origin == "auto"); st.Bars.Clear(); } var pl = plans[s] = Plan(p, res, s, r); if (!kept) new Job(p, pl, r.Of(s.Els)).Run(); }
        Walls.Refresh(only); return plans;
    }

    // ================================================================== plani

    /// <param name="hand">false = vetëm vlerat e programit, pa ndryshimet e dritares "Armimi".</param>
    public static WallPlan Plan(VkProject p, Walls.Result res, WallStack s, Urim r, bool hand = true)
    {
        r = r.For(p.Info).Of(s.Els);
        var pl = Core(p, res, s, r, hand); Bends(p, res, pl, r); Restrain(pl, r); return pl;
    }

    /// <summary>Plani i murit më vete, para se koloncinat e kthesave të bashkohen me murin tjetër.</summary>
    static WallPlan Core(VkProject p, Walls.Result res, WallStack s, Urim r, bool hand = true)
    {
        r = r.Of(s.Els); var pl = new WallPlan { S = s };
        var b0 = s.Base;
        double t = b0.T;
        pl.CoverIn = p.Info.CoverWall;
        pl.CoverOut = s.Kind == WallKind.Basement ? Math.Max(r.CoverEarth, p.Info.CoverWall) : p.Info.CoverWall;
        pl.CoverTop = p.Info.CoverSlab;
        pl.Kicker = s.Kind == WallKind.Basement && !s.OnSlab && !s.OnBeam ? r.Kicker : 0;
        pl.Dst = r.StirrupDia;
        pl.Crank = s.Kind != WallKind.Basement && r.WallHorCrank && !r.WallHorHoops;
        pl.Dl = r.WallLinkDia;
        pl.Dcap = r.WallCapDia;
        int body = t <= 200 ? r.WallThinDia : r.WallBodyDia;
        double smax = WallDesign.BodyMax(t, r.Class, body);
        double s0 = Num.Down(Math.Min(r.WallBodySpacing, smax), r.SpacingStep);
        // ρv ≥ 0.002 (gjysma në çdo faqe)
        double sRho = Num.Down(Urim.Area(body) * 1000 / (0.001 * 1000 * t), r.SpacingStep);
        pl.DvIn = pl.DvOut = pl.Dh = body;
        pl.Sv = pl.Sh = Math.Max(100, Math.Min(s0, sRho));
        if (s.Kind == WallKind.Basement)
        {
            double zg = Walls.Ground(p);
            var parts = s.Storeys.TakeWhile((st, i) => i == 0 || st.Z0 < zg - 300).Select(st => new SoilPart(st.Z0, st.Z1, st.T)).ToList();
            var bd = WallDesign.Basement(parts, s.Props, Math.Max(zg, s.Props.Max(x => x.Free ? zg : x.Z[^1])), r, pl.CoverIn, pl.CoverOut, pl.Dl, s.FoundBot, s.Across, s.Soil == 0);
            pl.Basement = bd;
            pl.DvIn = bd.VIn.Dia; pl.DvOut = bd.VOut.Dia;
            pl.Sv = Math.Min(bd.VIn.S, bd.VOut.S);
            pl.Dh = bd.H.Dia; pl.Sh = bd.H.S;
        }
        else if (s.Soil != 0 && Walls.Ground(p) is var zs && s.Storeys.TakeWhile(st => st.Z0 < zs - 500).ToList() is { Count: > 0 } under)
        {
            // diafragma që mban dhe: katet nën tokë, edhe ai që del pjesërisht mbi tokë, armohen si mur bazamenti; mbi tokë rrjeta e saj
            pl.CoverOut = Math.Max(r.CoverEarth, pl.CoverIn);
            double zt = s.Props.Max(x => x.Z[^1]);
            pl.Basement = WallDesign.Basement(under.Select(st => new SoilPart(st.Z0, st.Z1, st.T)).ToList(), s.Props, zt > zs && zt <= zs + 300 ? zt : zs, r, pl.CoverIn, pl.CoverOut, pl.Dl, s.FoundBot, s.Across);
            foreach (var st in under) pl.Soil[st] = WallDesign.SoilMesh(pl.Basement, pl.Basement.PartAt(st.Z0)!, pl.DvIn, pl.Sv, pl.Dh, pl.Sh, pl.CoverIn, pl.CoverOut, pl.Dl, r);
        }
        // zona kritike: baza = themeli, ose maja e bazamentit të ngurtë (+ një kat poshtë në bazament)
        double zgr = Walls.Ground(p);
        double zb = s.Base.Z0;
        double critBot = zb;
        if (s.Kind != WallKind.Basement && zb < zgr - 300)
        {
            var below = s.Storeys.LastOrDefault(st => st.Z1 <= zgr + 300);
            zb = below?.Z1 ?? zb;
            critBot = below?.Z0 ?? s.Base.Z0;
        }
        // mbi murin e bazamentit: zona kritike vazhdon brenda tij deri te themeli
        if (s.OnWall) critBot = s.WallBase;
        var above = s.Storeys.Where(st => st.Z0 >= zb - 1).ToList();
        double hw = s.Top - zb, hs = above.Count > 0 ? above[0].Height : s.Base.Height;
        double lwMax = s.Storeys.Max(st => st.Length);
        pl.Hcr = WallDesign.Hcr(lwMax, hw, hs, above.Count);
        pl.CritBot = critBot;
        pl.CritTop = zb + pl.Hcr;
        // elementet skajore: Ø nga Urimi (16/18/20) me ρ ≥ 0.5%
        pl.De = r.WallEndDia.Min();
        foreach (var (st, k) in s.Storeys.Select((x, i) => (x, i))) pl.Levels.Add(Level(p, s, st, k, pl, r));
        if (pl.Seismic)
        {
            foreach (var d in r.WallEndDia.OrderBy(x => x))
            {
                pl.De = d;
                bool ok = true;
                foreach (var L in pl.Levels)
                {
                    L.Zones.Clear(); L.Us.Clear();
                    Layout(L, pl, r);
                    foreach (var z in L.Zones)
                        if (2 * z.Bars.Count * Urim.Area(d) < r.RhoWallBoundary * z.Lc * L.St.T) ok = false;
                }
                if (ok) break;
            }
            double b0c = t - pl.CoverIn - (pl.Soil.Count > 0 ? pl.CoverOut : pl.CoverIn) - pl.Dst;
            pl.SCrit = WallDesign.HoopCrit(b0c, pl.De, r);
            pl.SNorm = WallDesign.HoopNormal(pl.De, t, r);
        }
        else
        {
            // muri i bazamentit: koloncina te qoshet, thyerjet dhe bashkimet, me Ø më të madh se trupi
            pl.De = r.WallEndDia.Where(d => d > Math.Max(pl.DvIn, pl.DvOut)).DefaultIfEmpty(Math.Max(r.WallEndDia.Max(), Math.Max(pl.DvIn, pl.DvOut))).Min();
            pl.SCrit = pl.SNorm = WallDesign.HoopNormal(pl.De, t, r);
            foreach (var L in pl.Levels) Layout(L, pl, r);
        }
        // ndryshimet me dorë (redaktori live): trupi, horizontalet, skajet dhe stafat e tyre; kontrolli i gjykon
        var mv = p.Manual.Get(Kind, Key(s));
        if (mv.Count > 0)
        {
            if (ManualValues.Mesh(mv, "vertikale") is { } vv) { pl.DvIn = pl.DvOut = vv.D; pl.Sv = vv.S; foreach (var k in pl.Soil.Keys.ToList()) pl.Soil[k] = pl.Soil[k] with { Dv = vv.D, Sv = vv.S }; }
            if (ManualValues.Mesh(mv, "horizontale") is { } hh) { pl.Dh = hh.D; pl.Sh = hh.S; foreach (var k in pl.Soil.Keys.ToList()) pl.Soil[k] = pl.Soil[k] with { Dh = hh.D, Sh = hh.S }; }
            if (ManualValues.Dia(mv, "skajet Ø") is { } de)
            {
                pl.De = de;
                if (!pl.Seismic) pl.SCrit = pl.SNorm = WallDesign.HoopNormal(de, t, r);
                else { pl.SCrit = WallDesign.HoopCrit(t - pl.CoverIn - (pl.Soil.Count > 0 ? pl.CoverOut : pl.CoverIn) - pl.Dst, de, r); pl.SNorm = WallDesign.HoopNormal(de, t, r); }
            }
            if (ManualValues.Stirrups(mv, "stafat") is { } st) { pl.Dst = st.Dia; pl.SCrit = st.SCrit; pl.SNorm = st.SNormal; }
            Relay(pl, r);
        }
        if (pl.Seismic)
        {
            Axial(p, res, pl, r);
            Confine(pl, r, ManualValues.Stirrups(mv, "stafat") is not null);
        }
        Strength(p, pl, r, mv);
        // armimi me dorë i kateve (dritarja "Armimi") vihet mbi atë të programit: një ndryshim i vogël nuk ndryshon Ø, hapat dhe lc e të tjerëve
        if (hand && p.Manual.Walls.Count > 0 && p.Manual.Walls.LastOrDefault(w => w.Key == Key(s)) is { Empty: false } hw0)
            foreach (var L in pl.Levels) if (hw0.Of(LevelKey(L.St)) is { Empty: false } h) { L.Hand = h; pl.HasHand = true; }
        if (pl.HasHand) { Relay(pl, r); if (pl.Seismic) Restrain(pl, r); }
        if (ManualValues.Mesh(mv, "horizontale") is null) Quarter(pl, r);
        LintelDesign.Run(p, res, pl, r);
        var base0 = pl.Needs.GetValueOrDefault(0); var ch = new Dictionary<string, string>
        {
            ["vertikale"] = $"Ø{base0?.Dv ?? pl.DvIn}/{Num.F((base0?.Sv ?? pl.Sv) / 10, "0.#")}", ["horizontale"] = $"Ø{base0?.Dh ?? pl.Dh}/{Num.F((base0?.Sh ?? pl.Sh) / 10, "0.#")}",
        };
        if (pl.Seismic || pl.Levels.Any(L => L.Zones.Count > 0))
        {
            ch["skajet Ø"] = $"Ø{pl.Needs.GetValueOrDefault(0)?.De ?? pl.De}";
            ch["stafat"] = $"Ø{pl.Dst}/{Num.F(pl.SCrit / 10, "0.#")}/{Num.F(pl.SNorm / 10, "0.#")}";
            if (pl.Seismic) ch["NEd"] = Num.F(pl.Levels[0].NEd, "0");
        }
        p.Chosen[Kind + ":" + Key(s)] = ch;
        return pl;
    }

    /// <summary>
    /// EC2 9.6.3(1): horizontalet ≥ 25% e vertikaleve që vihen vërtet. Copa e murit nuk është shumëfish i hapit, ndaj vertikalet dalin pak më të dendura
    /// se hapi i zgjedhur; ku hekuri minimal nuk e mbulon këtë, horizontalet dendësohen.
    /// </summary>
    static void Quarter(WallPlan pl, Urim r)
    {
        foreach (var L in pl.Levels)
        {
            var st = L.St; double need = 0.25 * pl.WebAs(L); int d0 = pl.HorDia(st); double s0 = pl.HStep(st);
            if (need <= 0 || L.Hand is { } h && (h.Dh > 0 || h.Sh > 0) || 2 * Urim.Area(d0) * 1000 / s0 >= need - 1) continue;
            var l = WallStrength.Meshes(d0, s0, Math.Max(s0, r.WallBodySpacing), r).Concat(new[] { 20, 25 }.Where(d => d > d0).SelectMany(d => new[] { 200.0, 150, 125, 100 }.Select(s => (D: d, S: s)))).Where(q => 2 * Urim.Area(q.D) * 1000 / q.S >= need - 1).ToList();
            if (l.Count > 0) pl.Hor[st] = l.MinBy(q => (q.D, -q.S));
        }
        // rrjeta e murit të bazamentit është një për gjithë lartësinë (fleta tip): merret ajo e katit më të ngarkuar
        if (pl.Hor.Count == 0 || pl.S.Kind != WallKind.Basement) return;
        var top = pl.Hor.Values.MaxBy(q => Urim.Area(q.D) / q.S); pl.Hor.Clear(); pl.Dh = top.D; pl.Sh = top.S;
    }

    /// <summary>NEd (kN) e murit nga MIDAS: pjesa e tij e gjithë prerjes që punon bashkë (kafazi), por jo më pak se ngarkesat e vetë murit.</summary>
    static double? Pull(VkProject p, IReadOnlyList<WallStack>? core, WallStack s, WallStorey st, Func<WallStorey, double> area)
    {
        if (p.Results is not { Walls.Count: > 0 } || WallDemand.Axial(p, new[] { st }, s) is not { } own) return null; if (core is null) return Math.Max(0, own.G + own.E);
        var same = core.SelectMany(x => x.Storeys).Where(x => x.Z0 < st.Z0 + 150 && x.Z1 > st.Z0 + 150).ToList(); if (same.Count < 2) return Math.Max(0, own.G + own.E); if (WallDemand.Axial(p, same, s) is not { } all) return null;
        return Math.Max(0, Math.Max(own.G, (all.G + all.E) * area(st) / same.Sum(area)));
    }

    /// <summary>NEd dhe νd e çdo kati: me dorë (te baza) ose vlerësimi i Takedown; muret e kafazit punojnë si një seksion.</summary>
    static void Axial(VkProject p, Walls.Result res, WallPlan pl, Urim r)
    {
        var load = res.Loads ??= Takedown.Of(p, r);
        double Load(WallStorey st) => st.Els.Sum(e => load.GetValueOrDefault(e.Id));
        static double Area(WallStorey st) => Math.Max(1, st.Length - st.Openings.Where(o => o.Z0 <= st.Z0 + 50).Sum(o => o.U1 - o.U0)) * st.T;
        var s = pl.S; double given = ManualValues.Num(p.Manual.Get(Kind, Key(s)), "NEd") ?? 0;
        // kafazi, dhe muret e grupit që takohen: një seksion
        var core = res.Assemblies.FirstOrDefault(a => a.Together && a.Stacks.Contains(s)) is { } asm ? asm.Kind == WallKind.Core ? asm.Stacks : WallGroups.OneSection(asm, s) : null;
        pl.NFrom = given > 0 ? "me dorë" : "vlerësim nga sipërfaqja, G + 0.3Q";
        double n0 = Load(s.Base);
        // forcat e analizës: N e kombinimit sizmik për muret që punojnë si një prerje; vetëm kur i kanë të gjitha katet e zonës kritike
        var got = given > 0 ? new() : pl.Levels.Select(L => (L.K, N: Pull(p, core, s, L.St, Area))).Where(x => x.N is not null).ToDictionary(x => x.K, x => x.N!.Value);
        if (got.Count > 0 && pl.Levels.Any(L => L.St.Z0 < pl.CritTop - 1 && L.St.Z1 > pl.CritBot + 1 && !got.ContainsKey(L.K))) got.Clear(); if (got.Count > 0) pl.NFrom = WallStrength.From;
        foreach (var L in pl.Levels)
        {
            L.Critical = L.St.Z0 < pl.CritTop - 1 && L.St.Z1 > pl.CritBot + 1;
            L.Confined = L.Critical || r.Class == Ductility.DCH && L.K > 0 && pl.Levels[L.K - 1].Critical;
            double n = Load(L.St), a = Area(L.St);
            L.NEd = given > 0 ? n0 > 0 ? given * n / n0 : given : n;
            if (got.TryGetValue(L.K, out var nm)) L.NEd = nm;
            else if (given <= 0 && core is not null)
            {
                // kafazi: ngarkesa ndahet në gjithë seksionin
                var same = core.SelectMany(x => x.Storeys).Where(x => x.Z0 < L.St.Z0 + 150 && x.Z1 > L.St.Z0 + 150).ToList();
                double na = same.Sum(Load), aa = same.Sum(Area);
                if (aa > 0) L.NEd = Math.Max(L.NEd, na * a / aa);
            }
            L.Nu = Confinement.Nu(L.NEd, a, r);
        }
    }

    /// <summary>Hekuri nga forcat e MIDAS-it (EC2 6.1, 6.2, EC8 5.4.2.4); vlerat e dhëna me dorë mbeten dhe kontrolli i gjykon.</summary>
    static void Strength(VkProject p, WallPlan pl, Urim r, IReadOnlyDictionary<string, string> mv)
    {
        if (p.Results is not { Walls.Count: > 0 } f) return; string geo = WallStrength.GeoKey(p, pl); pl.Sections.AddRange(f.Memo("P" + geo, () => WallDemand.Sections(p, pl))); if (pl.Sections.Count == 0) return;
        bool v = ManualValues.Mesh(mv, "vertikale") is not null, h = ManualValues.Mesh(mv, "horizontale") is not null; if (!pl.Seismic) { Basement(pl, r, f, geo, v, h); return; }
        bool e = ManualValues.Dia(mv, "skajet Ø") is not null, given = ManualValues.Stirrups(mv, "stafat") is not null;
        for (int turn = 0; turn < 2; turn++)
        {
            var need = f.Memo($"H{v}{h}{e}{turn}{geo}{WallStrength.BarKey(pl, r)}", () => WallStrength.Need(pl, r, f, L => { L.Zones.Clear(); L.Us.Clear(); Layout(L, pl, r); }, v, h, e, given));
            pl.Needs.Clear(); foreach (var (k, n) in need) pl.Needs[k] = n; if (need.Count == 0) return; Relay(pl, r);
            // skaji i zgjatur ose Ø i ri ndryshon ngujimin: stafat shihen përsëri, pastaj edhe forcat
            int d = pl.Dst; double s = pl.SCrit, c = pl.LcMin; Confine(pl, r, given); if (d == pl.Dst && s == pl.SCrit && c == pl.LcMin) break;
        }
    }

    /// <summary>
    /// Muri i bazamentit ka një rrjetë për gjithë lartësinë (fleta tip): kur forcat e MIDAS-it (dheu, tërmeti dhe kati mbi të bashkë) duan më shumë se
    /// llogaritja e dheut dhe minimumi, dendësohet e pastaj trashet rrjeta e të dyja faqeve; horizontalet kur e kërkon prerja.
    /// </summary>
    static void Basement(WallPlan pl, Urim r, Sources.MidasForces f, string geo, bool fixV, bool fixH)
    {
        var need = f.Memo($"B{fixV}{fixH}{geo}{WallStrength.BarKey(pl, r)}", () =>
        {
            var from = new WallNeed(0, 0, Math.Min(pl.DvIn, pl.DvOut), pl.Sv, pl.Dh, pl.Sh); var now = from; void Put(WallNeed n) { Mesh(pl, n, r); Relay(pl, r); }
            var own = (pl.DvIn, pl.DvOut, pl.Sv, pl.Dh, pl.Sh, pl.De, pl.SCrit, pl.SNorm, Soil: pl.Soil.ToList()); bool Bends() => pl.Levels.All(L => WallStrength.Check(pl, L.K, r, f).All(x => x.Bends)); bool Shears() => pl.Levels.All(L => WallStrength.Check(pl, L.K, r, f).All(x => x.Shears));
            if (!fixV && !Bends()) foreach (var (d, s) in WallStrength.Meshes(now.Dv, now.Sv, pl.Sv, r)) { Put(now = now with { Dv = d, Sv = s }); if (Bends()) break; }
            if (!fixH && !Shears()) foreach (var (d, s) in WallStrength.Meshes(now.Dh, now.Sh, pl.Sh, r)) { Put(now = now with { Dh = d, Sh = s }); if (Shears()) break; }
            (pl.DvIn, pl.DvOut, pl.Sv, pl.Dh, pl.Sh, pl.De, pl.SCrit, pl.SNorm) = (own.DvIn, own.DvOut, own.Sv, own.Dh, own.Sh, own.De, own.SCrit, own.SNorm); foreach (var (k, m) in own.Soil) pl.Soil[k] = m; Relay(pl, r); return now == from ? null : now;
        });
        if (need is not null) { Mesh(pl, need, r); Relay(pl, r); }
        static void Mesh(WallPlan pl, WallNeed n, Urim r)
        {
            pl.DvIn = Math.Max(pl.DvIn, n.Dv); pl.DvOut = Math.Max(pl.DvOut, n.Dv); pl.Sv = Math.Min(pl.Sv, n.Sv); pl.Dh = Math.Max(pl.Dh, n.Dh); pl.Sh = Math.Min(pl.Sh, n.Sh);
            foreach (var k in pl.Soil.Keys.ToList()) pl.Soil[k] = pl.Soil[k] with { Dv = Math.Max(pl.Soil[k].Dv, n.Dv), Sv = Math.Min(pl.Soil[k].Sv, n.Sv), Dh = Math.Max(pl.Soil[k].Dh, n.Dh), Sh = Math.Min(pl.Soil[k].Sh, n.Sh) };
            // koloncinat e qosheve kanë Ø më të madh se trupi
            int body = Math.Max(pl.DvIn, pl.DvOut); if (pl.De <= body && r.WallEndDia.Where(d => d > body).DefaultIfEmpty(0).Min() is > 0 and var de) { pl.De = de; pl.SCrit = pl.SNorm = WallDesign.HoopNormal(de, pl.Levels.Min(L => L.St.T), r); }
        }
    }

    /// <summary>
    /// EC8 5.4.3.4.2(4), (6), (9): kur νd &gt; 0.15, hapi (dhe pastaj Ø) i stafave të skajeve në zonën kritike zgjidhet që
    /// α·ωwd ≥ 30·μφ·(νd + ωv)·εsy,d·bc/b0 − 0.035, dhe elementi skajor zgjatet sa zona ku betoni jashtë stafave shkërmoqet.
    /// </summary>
    /// <param name="given">Stafat janë dhënë me dorë: mbeten ashtu, zgjatet vetëm elementi skajor; kontrolli i gjykon.</param>
    static void Confine(WallPlan pl, Urim r, bool given)
    {
        if (!pl.Levels.Any(L => L.Critical && L.Nu > WallConfinement.NuFree)) return;
        int d0 = pl.Dst; double s0 = pl.SCrit; pl.DstUp = d0; Restrain(pl, r);
        bool Ok() => pl.Confined(r).Where(x => x.L.Nu > WallConfinement.NuFree).All(x => x.C.Ok);
        for (int turn = 0; turn < 4; turn++)
        {
            bool found = false;
            // Ø më i vogël deri çdo 7.5 cm, pastaj Ø10 dhe Ø12: më pak hekur se Ø i madh me hap të rrallë
            double smin = given ? s0 : 75;
            foreach (var d in given ? new[] { d0 } : new[] { d0, 10, 12 }.Where(x => x >= d0).Distinct().ToArray())
            {
                if (pl.Dst != d) { pl.Dst = d; Relay(pl, r); Restrain(pl, r); }
                for (pl.SCrit = s0; ; pl.SCrit -= r.SpacingStep)
                {
                    if (found = Ok()) break;
                    if (pl.SCrit - r.SpacingStep < smin - 1e-6) break;
                }
                if (found) break;
            }
            // gjatësia e ngujuar ndaj xu: elementet që nuk e mbulojnë zgjaten (përveç kur e zënë tërë shtyllën)
            double need = pl.Confined(r).Where(x => x.L.Nu > WallConfinement.NuFree && x.Z.End.Kind != EndKind.Mid && x.Z.Lc < x.L.PierOf(x.Z) - 1)
                                        .Where(x => x.C.LcStrain > x.C.H0 + 1).Select(x => x.C.LcStrain).DefaultIfEmpty(0).Max();
            if (need <= 0 || Num.Up(need + 50, 50) <= pl.LcMin) break;
            pl.LcMin = Num.Up(need + 50, 50);
            pl.Dst = d0; pl.SCrit = s0; Relay(pl, r); Restrain(pl, r);
        }
    }

    /// <summary>Shtylla, elementet skajore dhe vertikalet vihen përsëri pas ndryshimit të Ø-ve ose të gjatësisë së skajit.</summary>
    static void Relay(WallPlan pl, Urim r)
    {
        foreach (var L in pl.Levels) { L.Zones.Clear(); L.Us.Clear(); Layout(L, pl, r); }
    }

    static WallLevel Level(VkProject p, WallStack s, WallStorey st, int k, WallPlan pl, Urim r)
    {
        var L = new WallLevel { St = st, K = k };
        L.E0 = EndOf(s, st, 0);
        L.E1 = EndOf(s, st, 1);
        foreach (var o in st.Openings.OrderBy(o => o.U0))
        {
            if (o.U1 <= L.Ue0 + 50 || o.U0 >= L.Ue1 - 50) continue;
            if (o.Z0 <= st.Z0 + 50) L.Doors.Add(o); else L.Windows.Add(o);
        }
        // shtyllat nën kokat e dyerve, të ndara edhe te kolonat që muri takon në trup
        double a = L.Ue0; var ea = L.E0;
        void Cut(double x0, double x1, WallColumn? c)
        {
            var eb = new WallEnd { Kind = c is null ? EndKind.Jamb : EndKind.Column, Face = x0, Far = c is null ? x0 : x1, In = -1, Column = c };
            if (x0 - a > Least(ea, eb)) L.Piers.Add((a, x0, ea, eb));
            if (x1 > a) { a = x1; ea = new WallEnd { Kind = eb.Kind, Face = x1, Far = c is null ? x1 : x0, In = +1, Column = c }; }
        }
        // copa shumë e shkurtër pranë kolonës (nën 10 cm) nuk armohet më vete
        static double Least(WallEnd x, WallEnd y) => x.Kind == EndKind.Column || y.Kind == EndKind.Column ? 100 : 50;
        foreach (var (x0, x1, c) in L.Doors.Select(d => (d.U0, d.U1, (WallColumn?)null)).Concat(st.Columns.Where(c => c.U0 > L.Ue0 - 1 && c.U1 < L.Ue1 + 1).Select(c => (c.U0, c.U1, (WallColumn?)c))).OrderBy(x => x.Item1))
            Cut(x0, x1, c);
        if (L.Ue1 - a > Least(ea, L.E1)) L.Piers.Add((a, L.Ue1, ea, L.E1));
        return L;
    }

    /// <summary>Skaji e (0 fillimi, 1 fundi) i murit në katin st: i lirë, qoshe L (e zotëruar ose jo) ose T.</summary>
    static WallEnd EndOf(WallStack s, WallStorey st, int e)
    {
        double uEnd = e == 0 ? st.U0 : st.U1;
        int sign = e == 0 ? -1 : 1;
        // skaji te një kolonë: atë e mban kolona, edhe kur aty takohet me një mur tjetër
        if (st.ColumnEnd(e) is { } col) return new WallEnd { Kind = EndKind.Column, Face = e == 0 ? col.U1 : col.U0, Far = e == 0 ? col.U0 : col.U1, In = -sign, Column = col };
        var free = new WallEnd { Kind = EndKind.Free, Face = uEnd, Far = uEnd, In = -sign };
        if (st.Ends[e] is not { } j) return free;
        var o = j.Other;
        var ost = o.Storeys.FirstOrDefault(x => Math.Abs(x.Z0 - st.Z0) < 150 || (x.Z0 <= st.Z0 + 1 && x.Z1 >= st.Z1 - 1));
        if (ost is null) return free;
        // muri vazhdon në të njëjtën vijë me trashësi tjetër: horizontalet e më të hollit hyjnë te më i trashi sa mbivendosja
        if (j.Kind == "I")
            return st.T < ost.T - 1 || Math.Abs(st.T - ost.T) <= 1 && NaturalComparer.Instance.Compare(s.Id, o.Id) < 0
                ? new WallEnd { Kind = EndKind.Free, Face = uEnd, Far = uEnd, In = -sign, On = ost.Length } : free;
        var pt = s.At(uEnd, st.Off);
        double uo = o.Local(pt).X; var ou = o.Dir(uo);
        var dir = s.Dir(uEnd) * sign;
        double kk = dir.Dot(ou.Perp);
        if (Math.Abs(kk) < (j.Kind == "T" ? 0.3 : 0.1)) return free;      // nën 6° muri vazhdon drejt
        double vP = o.Local(pt).Y;
        double d1 = (ost.Off - ost.T / 2 - vP) / kk, d2 = (ost.Off + ost.T / 2 - vP) / kk;
        double near = Math.Min(d1, d2), far = Math.Max(d1, d2);
        double uNear = uEnd + sign * near, uFar = uEnd + sign * far;
        // drejtimi i murit tjetër larg qoshes
        var odir = Math.Abs(uo - ost.U0) < Math.Abs(ost.U1 - uo) ? ou : ou * -1;
        if (j.Kind == "T")
            return new WallEnd { Meets = true, Kind = EndKind.Tee, Face = uNear, Far = uFar, In = -sign, Other = o, OtherT = ost.T, OtherDir = odir };
        // kur skaji i murit tjetër është te një kolonë, katrorin e qoshes e ka ky mur
        bool own = NaturalComparer.Instance.Compare(s.Id, o.Id) < 0 || ost.ColumnEnd(Math.Abs(uo - ost.U0) < Math.Abs(ost.U1 - uo) ? 0 : 1) is not null;
        // këndi jo i drejtë: skaji i armuar mbaron aty ku të dyja faqet e murit janë ende brenda murit tjetër
        double slip = st.T / 2 * Math.Abs(dir.Dot(ou)) / Math.Abs(kk);
        // qoshe e hapur (thyerje e vogël): muri tjetër mbaron te vija e thyerjes, ndaj vertikalet e këtij nisin menjëherë pas saj, jo pas gjithë faqes së tij
        double cb = dir.Dot(odir), sb = Math.Abs(kk);
        if (!own && cb > 0.1)
        {
            double past = Math.Max(0, (st.T / 2 - ost.T / 2 * cb) / sb);
            // matet nga takimi i akseve: vija e murit te modeli shpesh e kalon atë (ose mbaron para tij), por betoni pritet te qoshja
            double mid = (near + far) / 2;
            uNear = uEnd + sign * mid - sign * Math.Min(mid - near, (past + st.T / 2 * sb) / cb);
        }
        if (slip > 5) uFar = sign * Math.Max(sign * uNear, sign * uFar - slip);
        return own
            ? new WallEnd { Meets = true, Kind = EndKind.CornerOwn, Face = uFar, Far = uFar, In = -sign, Other = o, OtherT = ost.T, OtherDir = odir }
            : new WallEnd { Meets = true, Kind = EndKind.CornerOther, Face = uNear, Far = uFar, In = -sign, Other = o, OtherT = ost.T, OtherDir = odir };
    }

    /// <summary>Pozitat e vertikaleve: elementet skajore në skajet e çdo shtylle, trupi ndërmjet me hap të barabartë.</summary>
    static void Layout(WallLevel L, WallPlan pl, Urim r)
    {
        var st = L.St;
        double c = pl.CoverIn, se = pl.EndStep(L.K, r);
        foreach (var (a, b, ea, eb) in L.Piers)
        {
            // te kolona nuk ka koloncinë: trupi nis pranë faqes së saj; skaji tjetër llogaritet me gjithë gjatësinë që punon bashkë
            bool ca = ea.Kind == EndKind.Column, cb = eb.Kind == EndKind.Column;
            double len = b - a, run = L.Run(a, b), room = ca || cb ? len - 40 : len;
            WallZone? za = null, zb = null;
            var mids = new List<WallZone>();
            // muri i bazamentit: elementi me stafa vihet ku muri ndryshon kënd ose takon një tjetër; skajet e lira dhe trupi jo
            if (!pl.Seismic && r.WallJointColumns)
            {
                double lc = Math.Min(Num.Up(1.5 * st.T, 50), room), ce = Math.Max(c, pl.CoverOut);
                if (ea.Meets) za = Zone(ea, a, lc, pl, L, ce, r);
                if (eb.Meets) zb = Zone(eb, b, lc, pl, L, ce, r);
                foreach (var m in Mids(L, pl, a, b, c, r))
                    if ((za is null || m.Bars[0] - za.Bars.Max() >= pl.VStep(st) / 2) && (zb is null || zb.Bars.Min() - m.Bars[^1] >= pl.VStep(st) / 2) && (mids.Count == 0 || m.Bars[0] - mids[^1].Bars[^1] >= pl.VStep(st) / 2)) mids.Add(m);
                if (za is not null && zb is not null && zb.Bars.Min() - za.Bars.Max() < pl.VStep(st) / 2)
                {
                    var whole = new WallZone { End = ea, Lc = len, HoopA = za.HoopA, HoopB = zb.HoopA };
                    Fill(whole.Bars, za.Bars.Min(), zb.Bars.Max(), mids, se);
                    L.Zones.Add(whole);
                    foreach (var u in whole.Bars) L.Us.Add((u, whole));
                    continue;
                }
                if (za is not null) { L.Zones.Add(za); foreach (var u in za.Bars) L.Us.Add((u, za)); }
                L.Zones.AddRange(mids); if (zb is not null) L.Zones.Add(zb);
            }
            else if (pl.Seismic)
            {
                double lc = Math.Min(Math.Max(WallDesign.BoundaryLength(run, st.T), Math.Max(L.Confined ? pl.LcMin : 0, pl.Needs.GetValueOrDefault(L.K)?.Lc ?? 0)), room);
                za = ca ? null : Zone(ea, a, lc, pl, L, c, r);
                zb = cb ? null : Zone(eb, b, lc, pl, L, c, r);
                bool Joined() => za is { Bars.Count: > 0 } && zb is { Bars.Count: > 0 } && zb.Bars.Min() - za.Bars.Max() < r.WallEndBarSpacing + 1;
                // (krahasimi me hapin e rregullave: dendësimi i shufrave nuk i ndan elementet skajore)
                var all = Mids(L, pl, a, b, c, r);
                // bashkimet në trup (T, +): koloncina që kapet me skajin bëhet një me të, përndryshe zonë më vete
                if (!Joined())
                    foreach (var m in all)
                    {
                        if (za is { Bars.Count: > 0 } && m.Bars[0] - za.Bars.Max() < r.WallEndBarSpacing + 1) za = Merge(za, m);
                        else if (zb is { Bars.Count: > 0 } && zb.Bars.Min() - m.Bars[^1] < r.WallEndBarSpacing + 1) zb = Merge(zb, m);
                        else mids.Add(m);
                    }
                // shtylla e shkurtër (ose e mbushur nga bashkimi): një element skajor i vetëm në gjithë gjatësinë
                if (Joined())
                {
                    var whole = new WallZone { End = ea, Lc = len };
                    Fill(whole.Bars, za!.Bars.Min(), zb!.Bars.Max(), all, se);
                    whole.HoopA = za.HoopA; whole.HoopB = zb.HoopA;     // skajet e jashtme të të dyve
                    L.Zones.Add(whole);
                    foreach (var u in whole.Bars) L.Us.Add((u, whole));
                    continue;
                }
                if (za is not null) L.Zones.Add(za);
                L.Zones.AddRange(mids); if (zb is not null) L.Zones.Add(zb);
                if (za is not null) foreach (var u in za.Bars) L.Us.Add((u, za));
            }
            // trupi
            double dv = Math.Max(pl.BodyDia(st, 1), pl.BodyDia(st, -1));
            double xa = za is { Bars.Count: > 0 } ? za.Bars.Max() : a + EndInset(ea, pl, st, dv);
            double xb = zb is { Bars.Count: > 0 } ? zb.Bars.Min() : b - EndInset(eb, pl, st, dv);
            // ndërmjet elementit skajor dhe kolonës mbetet pak vend: mjaftojnë shufrat e skajit; ndërmjet dy kolonave të afërta një vijë në mes
            if ((ca || cb) && xb - xa < 80)
            {
                if (za is null && zb is null) L.Us.Add(((a + b) / 2, null));
                foreach (var m in mids) foreach (var u in m.Bars) L.Us.Add((u, m));
                if (zb is not null) foreach (var u in zb.Bars) L.Us.Add((u, zb));
                continue;
            }
            if (za is null) L.Us.Add((xa, null));
            foreach (var m in mids.Append(null))
            {
                double xe = m?.Bars[0] ?? xb;
                int ni = Math.Max(0, (int)Math.Ceiling((xe - xa) / pl.VStep(st) - 1e-9) - 1);
                for (int i = 1; i <= ni; i++) L.Us.Add((xa + (xe - xa) * i / (ni + 1), null));
                if (m is null) break;
                foreach (var u in m.Bars) L.Us.Add((u, m));
                xa = m.Bars[^1];
            }
            if (zb is null) L.Us.Add((xb, null));
            if (zb is not null) foreach (var u in zb.Bars) L.Us.Add((u, zb));
        }
        L.Us.Sort((x, y) => x.U.CompareTo(y.U));
        ByHand(L, pl, r);
    }

    /// <summary>
    /// Koloncinat në trupin e shtyllës a..b: ku një mur tjetër e takon (T) ose e kalon (+). Shufrat vihen në katrorin e takimit
    /// te vijat e vertikaleve të murit tjetër, që stafat e të dy krahëve të kapin të njëjtat shufra, dhe në të dy krahët.
    /// Te kryqi shufrat e katrorit i ka vetëm njëri mur.
    /// </summary>
    static List<WallZone> Mids(WallLevel L, WallPlan pl, double a, double b, double c, Urim r)
    {
        var res = new List<WallZone>();
        if (!r.WallJointColumns) return res;
        var s = pl.S; var st = L.St;
        foreach (var j in s.Joints.Where(x => x.End == -1 && (!pl.Seismic || x.Other.Kind != WallKind.Basement)).OrderBy(x => x.OtherU))
        {
            var o = j.Other;
            var ost = o.Storeys.FirstOrDefault(x => Math.Abs(x.Z0 - st.Z0) < 150 || (x.Z0 <= st.Z0 + 1 && x.Z1 >= st.Z1 - 1));
            var sd = s.Dir(j.OtherU); var od = o.Dir(o.Axis is null ? 0 : o.Local(s.At(j.OtherU, st.Off)).X);
            double sin = Math.Abs(od.Cross(sd));
            if (ost is null || sin < 0.3) continue;
            double uo = j.OtherU + (ost.Off - o.Base.Off) * od.Perp.Dot(sd), half = ost.T / 2 / sin;
            if (o.Axis is null && Columns.DistToSeg(s.At(uo, st.Off), o.At(ost.U0, ost.Off), o.At(ost.U1, ost.Off)) > st.T / 2 + ost.T / 2 + 30) continue;
            if (uo - half < a + 50 || uo + half > b - 50) continue;
            double lc = pl.Seismic ? WallDesign.BoundaryLength(L.Run(a, b), st.T) : 0;
            double arm = Math.Max(r.WallJointArm, Num.Up((lc - 2 * half) / 2, 50));
            double x0 = Math.Max(a + c + pl.HoopDia(st), uo - half - arm) + pl.EndDia(st) / 2.0, x1 = Math.Min(b - c - pl.HoopDia(st), uo + half + arm) - pl.EndDia(st) / 2.0;
            double w = half - c - (pl.Crank ? pl.HoopDia(st) + pl.HorDia(st) : Math.Max(pl.HorDia(st), pl.HoopDia(st))) - pl.EndDia(st) / 2.0;
            if (w < 20 || x0 > uo - w - 20 || x1 < uo + w + 20) continue;
            bool own = j.Kind != "+" || NaturalComparer.Instance.Compare(s.Id, o.Id) < 0;
            var z = new WallZone
            {
                End = new WallEnd { Kind = EndKind.Mid, Face = uo, Far = uo, In = +1, Other = o, OtherT = ost.T, OtherDir = od },
                Lc = x1 - x0 + pl.EndDia(st) - (own ? 0 : 2 * half), CoreA = uo - w, CoreB = uo + w, Own = own,
            };
            Fill(z.Bars, x0, x1, new[] { z }, pl.EndStep(L.K, r));
            double h = pl.EndDia(st) / 2.0 + pl.DstOf(L) / 2.0;
            z.HoopA = z.Bars[0] - h; z.HoopB = z.Bars[^1] + h;
            res.Add(z);
        }
        return res;
    }

    /// <summary>
    /// Shufrat e skajit nga x0 te x1 me hap ≤ smax, me shufra të detyruara te katrorët e bashkimeve (vijat e murit tjetër).
    /// Kur shufrat e katrorit i ka muri tjetër (kryqi), aty nuk vihen.
    /// </summary>
    static void Fill(List<double> bars, double x0, double x1, IReadOnlyList<WallZone> mids, double smax)
    {
        void Run(double p, double q, bool last)
        {
            int n = Math.Max(1, (int)Math.Ceiling((q - p) / smax - 1e-9));
            for (int i = 1; i <= (last ? n : n - 1); i++) bars.Add(p + (q - p) * i / n);
        }
        bars.Add(x0);
        double at = x0;
        foreach (var m in mids.Where(m => m.CoreA > x0 + 60 && m.CoreB < x1 - 60).OrderBy(m => m.CoreA))
        {
            Run(at, m.CoreA, m.Own);
            if (m.Own) Run(m.CoreA, m.CoreB, true);
            at = m.CoreB;
        }
        Run(at, x1, true);
    }

    /// <summary>Koloncina e bashkimit pranë skajit: një element i vetëm, me shufrat e të dyve dhe stafën rreth të gjithëve.</summary>
    static WallZone Merge(WallZone end, WallZone m)
    {
        var bars = end.Bars.Where(u => (u < m.Bars[0] || u > m.Bars[^1]) && m.Bars.All(q => Math.Abs(q - u) > 60)).Concat(m.Bars).OrderBy(u => u).ToList();
        double lo = Math.Min(end.Min, m.Min), hi = Math.Max(end.Max, m.Max);
        var z = new WallZone { End = end.End, Lc = Math.Max(end.Lc, hi - lo), HoopA = end.End.In > 0 ? lo : hi, HoopB = end.End.In > 0 ? hi : lo };
        z.Bars.AddRange(end.End.In > 0 ? bars : Enumerable.Reverse(bars));
        return z;
    }

    /// <summary>Largësia nga faqja e skajit te vertikalja e parë e trupit (pa element skajor).</summary>
    static double EndInset(WallEnd e, WallPlan pl, WallStorey st, double d) => pl.CoverIn + pl.HorDia(st) + pl.Dl + d / 2;

    static WallZone Zone(WallEnd e, double face, double lc, WallPlan pl, WallLevel L, double c, Urim r)
    {
        var z = new WallZone { End = e, Lc = lc }; var st = L.St;
        double x0 = c + (pl.Crank ? pl.HoopDia(st) : Math.Max(pl.HorDia(st), pl.HoopDia(st))) + pl.EndDia(st) / 2.0;
        double span = (e.Kind == EndKind.CornerOwn ? e.OtherT : 0) + lc;
        double x1 = span - pl.EndDia(st) / 2.0;
        double se = pl.EndStep(L.K, r); int n = Math.Max(2, (int)Math.Ceiling((x1 - x0) / se - 1e-9) + 1);
        for (int i = 0; i < n; i++) z.Bars.Add(face + e.In * (x0 + (x1 - x0) * i / (n - 1)));
        // mbi zonën e ngujuar skaji shkurtohet: mbeten shufrat e para të katit poshtë, që mbivendosja të jetë drejt
        if (L.K > 0 && (pl.LcMin > 0 && !L.Confined || pl.Needs.Count > 0))
        {
            var low = pl.Levels[L.K - 1].Us.Where(x => x.Zone is not null && (x.U - z.Bars[0]) * e.In > -40).Select(x => x.U).OrderBy(u => (u - z.Bars[0]) * e.In).ToList();
            double want = Math.Abs(z.Bars[^1] - z.Bars[0]); int m = low.FindIndex(u => Math.Abs(u - low[0]) >= want - 20);
            if (m > 0 && Math.Abs(low[0] - z.Bars[0]) <= 40 && Enumerable.Range(1, m).All(i => Math.Abs(low[i] - low[i - 1]) <= se + 1))
            { z.Bars.Clear(); z.Bars.AddRange(low.Take(m + 1)); }
        }
        int dst = pl.DstOf(L); double h = pl.EndDia(st) / 2.0 + dst / 2.0;
        // (te kthesat > 100° stafa bëhet një me murin tjetër, shih WallBends) stafa e jashtme; te qoshja e huaj dhe te T-ja mbivendoset deri te faqja e largët e murit tjetër
        double ha = e.Kind is EndKind.CornerOther or EndKind.Tee ? e.Far + e.In * (c + dst / 2.0) : z.Bars[0] - e.In * h;
        z.HoopA = ha;
        z.HoopB = z.Bars[^1] + e.In * h;
        return z;
    }

    // ================================================================== shufrat

    sealed record Bar(string Part, int Dia, string Shape, List<(double U, double V, double Z)> Pts, int Fit, double Length = 0, int Grp = 0);

    /// <summary>Stafat e skajit në kat: në zonën kritike me SCrit, pastaj me SNorm.</summary>
    internal static IEnumerable<(double Z0, int N, double S)> HoopRuns(WallPlan pl, WallStorey st, Urim r) =>
        pl.HasHand && pl.LevelOf(st)?.Hand is { Runs: true } h ? Runs(st, h, AutoRuns(pl, st, r).ToList()) : AutoRuns(pl, st, r);

    internal static IEnumerable<(double Z0, int N, double S)> AutoRuns(WallPlan pl, WallStorey st, Urim r)
    {
        double a = st.Z0 + 50, b = st.Z1 - 50;
        double ct = Math.Min(b, Math.Max(a, pl.CritTop)), sc = pl.HoopCrit(st), sn = pl.HoopNorm(st);
        bool crit = pl.Seismic && st.Z0 < pl.CritTop - 1 && st.Z1 > pl.CritBot + 1;
        double prev = a - sn;   // stafa e fundit e vënë deri këtu
        if (crit && ct > a + 1)
        {
            int n = (int)Math.Floor((ct - a) / sc + 1e-9) + 1;
            yield return (a, n, sc);
            a = a + n * sc; prev = a - sc;
        }
        if (b < a - 1) yield break;
        // Objekti D: jashtë zonës kritike stafat dendësohen pranë soletave (/10 në skajet e katit, /20 në mes)
        double se = Math.Max(sc, Num.Down(sn / 2, 25));
        if (!r.WallHoopEnds || se >= sn - 1)
        {
            int n = (int)Math.Floor((b - a) / sn + 1e-9) + 1;
            yield return (a, n, sn);
            yield break;
        }
        double le = Num.Up(Math.Max((st.Z1 - st.SlabDepth - st.Z0) / 4, r.WallHoopEndMin), 50);
        // poshtë: nga a me se deri në Z0 + le
        double next = a;
        if (a < st.Z0 + le - 1)
        {
            int n = (int)Math.Floor((st.Z0 + le - a) / se + 1e-9) + 1;
            yield return (a, n, se);
            prev = a + (n - 1) * se; next = prev + sn;
        }
        if (next > b + 1) yield break;
        // lart: nga b poshtë me se deri në Z1 − soleta − le
        int m = (int)Math.Floor((b - Math.Max(st.Z1 - st.SlabDepth - le, next)) / se + 1e-9);
        double ft = b - m * se;
        // mesi me SNorm (hapësira e fundit ≤ SNorm)
        if (ft > next + 1)
        {
            // një stafë në mes vetëm kur duhet; kur e fundit bie ngjitur me zonën lart, ajo zonë nis një hap më poshtë në vend të saj
            int n = ft - prev <= sn + 1 ? 0 : (int)Math.Ceiling((ft - next) / sn - 1e-9);
            if (n > 0 && ft - next - (n - 1) * sn < se - 1 && (n > 1 ? sn : next - prev) > se + 1) { n--; m++; ft -= se; }
            if (n > 0) yield return (next, n, sn);
        }
        else if (ft < next - 1) { m = (int)Math.Floor((b - next + sn - se) / se + 1e-9); ft = b - m * se; }
        if (m >= 0) yield return (ft, m + 1, se);
    }

    sealed class Job
    {
        readonly VkProject p; readonly WallPlan pl; readonly WallStack s; readonly Urim r;
        public Job(VkProject p, WallPlan pl, Urim r) { this.p = p; this.pl = pl; s = pl.S; this.r = r; }

        double Lap(int d) => r.WallLap(d);

        public void Run()
        {
            for (int k = 0; k < pl.Levels.Count; k++)
            {
                var L = pl.Levels[k];
                Verticals(k);
                Horizontals(L);
                Hoops(L);
                Links(L);
                Openings(L);
                Drawn(L);
            }
            if (Stagger) MergeVerticals();
        }

        // ---------------------------------------------------------- vertikalet në grupe (Objekti D)

        sealed record VRaw(int K, double U, int F, int D, Bar B, Bot Bot, Top Top, double V, double VTop, int Group);
        readonly List<VRaw> vraw = new();
        readonly Dictionary<(long, int), Bar> vstart = new();
        bool Stagger => pl.Seismic && r.WallVertStagger;
        static long R(double u) => (long)Math.Round(u);

        /// <summary>
        /// Çdo vijë vertikale (ankeri + vertikalet e kateve që vazhdojnë drejt) bëhet një shufër e vazhdueshme
        /// dhe pritet në copa: e para sipas grupit (3/4 m), të mesmet 6 m (pjesëtues të 12 m), e fundit me majën.
        /// Grupet e skajeve alternojnë, trupi është grup më vete: mbivendosjet nuk bien në të njëjtën kuotë.
        /// </summary>
        void MergeVerticals()
        {
            var used = new HashSet<VRaw>(ReferenceEqualityComparer.Instance);
            var byLevel = new Dictionary<int, List<(double Pos, Bar B)>>();
            void Put(double zb, double u, Bar b)
            {
                int k = pl.Levels.FindLastIndex(x => zb >= x.St.Z0 - 1);
                if (k < 0) k = 0;
                if (!byLevel.TryGetValue(k, out var l)) byLevel[k] = l = new();
                l.Add((u, b));
            }
            foreach (var a in vraw.OrderBy(x => x.K).ThenBy(x => x.U))
            {
                if (used.Contains(a)) continue;
                var chain = new List<VRaw> { a }; used.Add(a);
                var cur = a;
                while (cur.Top == Top.Lap)
                {
                    var c0 = cur;
                    var nx = vraw.FirstOrDefault(x => x.K == c0.K + 1 && !used.Contains(x) && x.F == c0.F && x.D == c0.D && x.Bot == Bot.Lap
                                                      && Math.Abs(x.U - c0.U) <= 5 && Math.Abs(x.V - c0.VTop) <= 3);
                    if (nx is null) break;
                    chain.Add(nx); used.Add(nx); cur = nx;
                }
                var first = chain[0]; var last = chain[^1];
                double u = first.U;
                string headPart = first.B.Part;
                List<(double U, double V, double Z)> head;
                if (first.K == 0 && first.Bot == Bot.Kicker && vstart.Remove((R(u), first.F), out var sb))
                { head = sb.Pts.Take(sb.Pts.Count - 1).ToList(); headPart = WallPart.Starter; }
                else head = first.B.Pts.Take(first.Bot == Bot.Foot ? 2 : 1).ToList();
                var tail = last.B.Pts.Skip(last.Bot == Bot.Foot ? 2 : 1).ToList();
                head = head.Select(q => (u, q.V, q.Z)).ToList();
                tail = tail.Select(q => (u, q.V, q.Z)).ToList();
                double zS = head[^1].Z, zE = tail[0].Z, v = head[^1].V;
                double headLen = Dev(head), tailLen = Dev(tail);
                double lap = Lap(first.D);
                var firsts = r.WallVertFirst;
                double l1 = firsts.Length > 0 ? firsts[Math.Min(first.Group, firsts.Length - 1)] : r.WallVertPiece;
                double lm = r.WallVertPiece, minLast = lap + 1000;
                // prerjet në z (fillimi, fundi i pjesës së drejtë të çdo cope)
                var cuts = new List<(double S, double E)>();
                double s0 = zS; bool fp = true;
                while (true)
                {
                    double cap = fp ? l1 : lm;
                    double remaining = (zE - s0) + tailLen + (fp ? headLen : 0);
                    if (remaining <= cap + 1) { cuts.Add((s0, zE)); break; }
                    double e = s0 + cap - (fp ? headLen : 0);
                    double rest = (zE - (e - lap)) + tailLen;
                    if (rest < minLast) e = zE + tailLen - minLast + lap;
                    if (e - s0 < lap + 300) { cuts.Add((s0, zE)); break; }
                    cuts.Add((s0, e)); s0 = e - lap; fp = false;
                }
                for (int i = 0; i < cuts.Count; i++)
                {
                    var (cs, ce) = cuts[i];
                    bool isFirst = i == 0, isLast = i == cuts.Count - 1;
                    var pts = new List<(double U, double V, double Z)>();
                    if (isFirst) pts.AddRange(head); else pts.Add((u, v, cs));
                    if (isLast) pts.AddRange(tail.Where((q, j) => j > 0 || Math.Abs(q.Z - pts[^1].Z) > 1 || Math.Abs(q.V - pts[^1].V) > 1));
                    else pts.Add((u, v, ce));
                    string part = isFirst ? headPart : first.B.Part;
                    string shape = pts.Count > 2 ? "kthese" : "drejt";
                    var bar = isLast ? new Bar(part, first.D, shape, pts, last.B.Fit, 0, first.Group + 1)
                                     : new Bar(part, first.D, shape, pts, 0, Num.Up(Dev(pts), r.LengthStep), first.Group + 1);
                    Put(cs, u, bar);
                }
            }
            // ankerat pa vazhdim (p.sh. dritare në katin e parë)
            foreach (var ((uk, f), b) in vstart) Put(b.Pts[^1].Z - 1, b.Pts[^1].U, b);
            vstart.Clear();
            foreach (var (k, list) in byLevel) Emit(pl.Levels[k], list, 0);
        }

        // ---------------------------------------------------------- vertikalet

        enum Bot { Lap, Kicker, Embed, CapUp, Foot }
        enum Top { Lap, Crank, Cap, Hook }

        void Verticals(int k)
        {
            var L = pl.Levels[k]; var st = L.St;
            slabSide = st.SlabSide; topT = st.T;
            var lo = k > 0 ? pl.Levels[k - 1] : null;
            var hi = k + 1 < pl.Levels.Count ? pl.Levels[k + 1] : null;
            double ct = pl.CoverTop;
            var items = new List<(double Pos, Bar B)>();
            var caps = new List<(double U, double Z, bool Up)>();
            var starters = new List<(double Pos, Bar B)>();
            // grupi: vertikalet e skajeve alternojnë 0/1, trupi = 2
            var zus = L.Us.Where(x => x.Zone is not null).Select(x => x.U).OrderBy(x => x).ToList();
            foreach (var f in new[] { +1, -1 })
            {
                foreach (var (u, zone) in L.Us)
                {
                    int grp = zone is null ? 2 : zus.FindIndex(x => Math.Abs(x - u) < 1) % 2;
                    int d = zone is not null ? pl.EndDia(st) : pl.BodyDia(st, f);
                    double v = pl.VVert(st, f, zone is not null), uf = zone?.At(u, f) ?? u;      // te kthesa: brenda thyerjes së stafës
                    string part = zone is not null ? WallPart.EndVert : WallPart.Vert;
                    // vertikalja që vazhdon sipër ngjitur me derën e katit tjetër: rri te shufra e tij, që të ketë mbulesën edhe atje
                    double mg = pl.CoverIn + d / 2.0 - 10; bool Held(double x) => hi!.Solid(x - mg) && hi.Solid(x + mg);
                    if (hi is not null && !Held(uf) && hi.Us.Select(x => x.U).Where(x => Math.Abs(x - u) <= 40 && Held(x)).OrderBy(x => Math.Abs(x - u)).Cast<double?>().FirstOrDefault() is { } hx) uf = hx;
                    // fundi
                    Bot bot; double zBot;
                    if (k == 0)
                    {
                        bot = Bot.Kicker; zBot = st.Z0 + pl.Kicker;
                        if (Stagger) vstart[(R(uf), f)] = Starter(st, uf, v, f, d, zone is not null);
                        else starters.Add((uf, Starter(st, uf, v, f, d, zone is not null)));
                    }
                    else if (Match(lo!, u, out var lz) && Math.Abs(pl.VVert(lo!.St, f, lz is not null) - v) <= r.WallCrankMax)
                    { bot = Bot.Lap; zBot = st.Z0; }
                    else if (lo!.Solid(u) && Math.Abs(v - lo.St.Off) <= lo.St.T / 2 - pl.CoverIn - d / 2.0 + 1)
                    { bot = Bot.Embed; zBot = st.Z0 - Lap(d); }
                    else if (lo.DoorAt(u) is { } dr && Math.Abs(v - lo.St.Off) <= lo.St.T / 2)
                    {
                        double zl = dr.Z1 + pl.CoverIn + pl.HoopDia(st) + r.LintelDia + 10;
                        if (st.Z0 - zl >= Lap(d)) { bot = Bot.Embed; zBot = st.Z0 - Lap(d); }
                        else { bot = pl.Seismic ? Bot.CapUp : Bot.Foot; zBot = zl; }
                    }
                    else { bot = Bot.Foot; zBot = st.Z0 - lo.St.SlabDepth + pl.CoverTop + 20; }
                    // maja
                    Top top; double zTop; double vTop = v;
                    if (hi is not null && Match(hi, u, out var hz))
                    {
                        double v2 = pl.VVert(hi.St, f, hz is not null);
                        double dv = Math.Abs(v2 - v);
                        if (dv <= 3) { top = Top.Lap; zTop = st.Z1 + Lap(d); }
                        else if (dv <= r.WallCrankMax) { top = Top.Crank; zTop = st.Z1 + Lap(d); vTop = v2; }
                        else { top = TopEnd(st, u, d, zone is not null); zTop = st.Z1 - ct - (top == Top.Cap ? pl.Dcap : d / 2.0); }
                    }
                    else { top = TopEnd(st, u, d, zone is not null); zTop = st.Z1 - ct - (top == Top.Cap ? pl.Dcap : d / 2.0); }
                    // dritarja e ndan vertikalen në dy copa
                    var w = L.WindowAt(u);
                    if (w is not null)
                    {
                        double zs = w.Z0 - pl.CoverIn - (pl.Seismic ? pl.Dcap : d / 2.0);
                        double zh = w.Z1 + pl.CoverIn + (pl.Seismic ? pl.Dcap : d / 2.0);
                        if (zs - zBot > 200) items.Add((uf, VBar(part, d, uf, v, v, zBot, zs, bot, pl.Seismic ? Top.Cap : Top.Hook, f)));
                        if (zTop - zh > 200) items.Add((uf, VBar(part, d, uf, v, vTop, zh, zTop, pl.Seismic ? Bot.CapUp : Bot.Foot, top, f)));
                        if (f == 1 && pl.Seismic) { caps.Add((u, w.Z0 - pl.CoverIn - pl.Dcap / 2.0, false)); caps.Add((u, w.Z1 + pl.CoverIn + pl.Dcap / 2.0, true)); }
                    }
                    else if (Stagger) vraw.Add(new VRaw(k, uf, f, d, VBar(part, d, uf, v, vTop, zBot, zTop, bot, top, f), bot, top, v, vTop, grp));
                    else items.Add((uf, VBar(part, d, uf, v, vTop, zBot, zTop, bot, top, f)));
                    if (f == 1 && pl.Seismic)
                    {
                        if (top == Top.Cap) caps.Add((u, st.Z1 - ct - pl.Dcap / 2.0, false));
                        if (bot == Bot.CapUp) caps.Add((u, zBot - pl.Dcap / 2.0, true));
                    }
                }
            }
            Emit(L, items, 0);
            Emit(L, starters, 0);
            // kapëset U: mbyllin vertikalet e të dy faqeve te maja (dhe te parapeti/koka e dritares)
            var capItems = new List<(double Pos, Bar B)>();
            double ofs = (pl.EndDia(st) + pl.Dcap) / 2.0;
            foreach (var (u, z, up) in caps)
            {
                var zone = L.Us.First(x => Math.Abs(x.U - u) < 1).Zone;
                double va = pl.VVert(st, +1, zone is not null), vb = pl.VVert(st, -1, zone is not null);
                double leg = r.CapLeg(pl.Dcap);
                double zl = up ? z + leg : z - leg;
                double uc = (zone?.At(u, +1) ?? u) + ofs, um = (zone?.At(u, -1) ?? u) + ofs;
                capItems.Add((uc, new Bar(WallPart.TopCap, pl.Dcap, "U", new() { (uc, va, zl), (uc, va, z), (um, vb, z), (um, vb, zl) }, +1)));
            }
            Emit(L, capItems, 0);
        }

        int slabSide; double topT;

        /// <summary>
        /// Maja kur muri nuk vazhdon: stili VAEKU = kthim 90° në soletë; ose kapëse U (WallTopHook = false, muret sizmike). Kapësja edhe kur kthimi i
        /// shufrës së trashë nuk nxë: as soletë në asnjë anë, as vend brenda murit për përkuljen dhe 5Ø drejt (Ø20 te muri 25 cm).
        /// </summary>
        Top TopEnd(WallStorey st, double u, int d, bool zone)
        {
            if (!pl.Seismic) return Top.Hook; if (!r.WallTopHook) return Top.Cap;
            double z = st.Z1 - pl.CoverTop - d / 2.0; bool Fits(int f) { double v = pl.VVert(st, f, zone), leg = r.WallHook(d); int dir = HookDir(f); Reach(u, v, z, leg, pl.CoverIn, ref dir, out double a); return a >= Math.Min(leg, BendLeg(d)) - 10; }
            return Fits(1) && Fits(-1) ? Top.Hook : Top.Cap;
        }

        /// <summary>Këmba më e shkurtër që përkulet: Ø, rrezja e mandrinës dhe 5Ø drejt (EC2 8.3, 8.4.1).</summary>
        static double BendLeg(double d) => d + Eurocode.Mandrel(d) / 2 + 5 * d;

        /// <summary>
        /// Nga kthehet këmba e majës: larg dheut te bazamenti; te muret sizmike nga ana ku është soleta
        /// (nga faqja e vet kur soleta është në të dyja anët); përndryshe nga brenda.
        /// </summary>
        int HookDir(int f) => pl.Earth != 0 ? -pl.Earth
            : pl.Seismic && r.WallTopHook ? (slabSide == 0 ? f : slabSide)
            : -f;

        bool Match(WallLevel o, double u, out WallZone? zone)
        {
            foreach (var (x, z) in o.Us)
                if (Math.Abs(x - u) <= 40) { zone = z; return true; }
            zone = null; return false;
        }

        static double Dev(IReadOnlyList<(double U, double V, double Z)> q)
        {
            double l = 0;
            for (int i = 1; i < q.Count; i++)
                l += Math.Sqrt(Math.Pow(q[i].U - q[i - 1].U, 2) + Math.Pow(q[i].V - q[i - 1].V, 2) + Math.Pow(q[i].Z - q[i - 1].Z, 2));
            return l;
        }

        /// <summary>Vertikalja nga zBot në zTop me fundin dhe majën sipas rregullave (kthesa 1:6, kthim në soletë, këmbë).</summary>
        Bar VBar(string part, int d, double u, double v, double vTop, double zBot, double zTop, Bot bot, Top top, int f)
        {
            var pts = new List<(double, double, double)>();
            double inward = pl.Seismic ? -f : (pl.Earth != 0 ? -pl.Earth : -f);
            if (bot == Bot.Foot) pts.Add((u, v + inward * r.Foot(d), zBot));
            pts.Add((u, v, zBot));
            if (top == Top.Crank)
            {
                double z2 = pl.Levels.First(x => zTop > x.St.Z1 - 1 && zTop - r.WallLap(d) <= x.St.Z1 + 1).St.Z1 - r.CrankBelowFloor;
                double dz = r.CrankSlope * Math.Abs(vTop - v);
                pts.Add((u, v, z2 - dz));
                pts.Add((u, vTop, z2));
            }
            pts.Add((u, vTop, zTop));
            int fit = top is Top.Lap or Top.Crank ? +1 : -1;
            if (top == Top.Hook)
            {
                // maja pa soletë: këmba mbetet brenda trashësisë së murit
                double leg = r.WallTopHook ? r.WallHook(d) : r.TopHook(d); int dir = HookDir(f);
                if (pl.Basement is { Free: > 0 } && pl.Earth != 0 && s.Props.Any(x => x.Free && Math.Abs(x.Z[^1] - zTop) < 300)) { dir = -f; leg = Math.Min(leg, Num.Down(topT - pl.CoverIn - pl.CoverOut - 2 * pl.Dl - d, 10)); }
                else zTop -= Fit(u, vTop, zTop, Dev(pts), d, pl.CoverIn, ref dir, ref leg);
                pts[^1] = (u, vTop, zTop);
                pts.Add((u, vTop + dir * leg, zTop)); fit = +1;
            }
            return new Bar(part, d, pts.Count > 2 ? "kthese" : "drejt", pts, fit);
        }

        /// <summary>
        /// Këmba mbetet në beton: kur nga kjo anë nuk ka soletë (hapësira e ashensorit, skaji i godinës, gropa) kthehet nga ana tjetër; kur nuk ka
        /// as atje, mbetet brenda trashësisë së murit. <paramref name="straight"/> = pjesa tjetër e shufrës, që gjatësia e plotë të dalë numër fiks.
        /// Kthen sa ulet maja (mm) kur këmba e shkurtër nuk e mbush vetë numrin fiks.
        /// </summary>
        double Fit(double u, double v, double z, double straight, double d, double cover, ref int dir, ref double leg)
        {
            double want = straight > 0 ? Num.Up(straight + leg, r.LengthStep) - straight : leg; Reach(u, v, z, want, cover, ref dir, out double a); if (a >= want) return 0;
            if (straight <= 0) { leg = Math.Max(Num.Down(a, 10), 50); return 0; }
            double x = Num.Down(straight + a, r.LengthStep) - straight; if (x >= BendLeg(d) - 10) { leg = x; return 0; }
            leg = Math.Max(Num.Down(a, 10), 50); return straight + leg - Num.Down(straight + leg, r.LengthStep);
        }

        /// <summary>Sa beton ka këmba (pa mbulesën) nga ana <paramref name="dir"/>; kur nuk mjafton, ana tjetër nëse ka më shumë.</summary>
        void Reach(double u, double v, double z, double want, double cover, ref int dir, out double a)
        {
            a = want; var q = s.At(u, v); var c = Concrete.Near(p, q, want + 600, z - 50, z + 50); if (!c.Has(q, z)) return;
            // edhe 3 cm në të dy anët e shufrës: te skaji i soletës këmba nuk mbetet gjysma jashtë
            double Free(int f) => new[] { -30, 0, 30 }.Select(d => s.At(u + d, v)).Where(x => c.Has(x, z)).Min(x => c.Room(x, z, s.N * f, want + cover + 10)) - cover;
            a = Free(dir); if (a < want && Free(-dir) is var b && b > a) { dir = -dir; a = b; }
        }

        /// <summary>Ankeri nga themeli (ose soleta poshtë): këmba mbi rrjetën e poshtme, del l0 mbi kunjë.</summary>
        Bar Starter(WallStorey st, double u, double v, int f, int d, bool zone)
        {
            double cf = s.OnSlab ? p.Info.CoverSlab : s.OnBeam ? p.Info.CoverBeam : p.Info.CoverFoundation;
            double zf = s.FoundBot + cf + (s.OnSlab ? 20 : 32);
            double dir = pl.Seismic ? f : (pl.Earth != 0 ? -pl.Earth : f);
            if (s.OnSlab) dir = -f;
            double foot = r.Foot(d);
            if (s.OnBeam && s.Foundation is { } bm)
            {
                // mbi tra: këmba mbi hekurin e poshtëm të traut (stafa Ø8 + shufra Ø20), drejt brendisë, brenda gjerësisë së traut
                zf = s.FoundBot + cf + r.StirrupDia + 20 + d / 2.0;
                dir = -f;
                var bu = (bm.P2.XY - bm.P1.XY).Unit;
                double vb = (bm.P1.XY + bu * (s.At(u, 0) - bm.P1.XY).Dot(bu) - s.O).Dot(s.N);
                double half = bm.B / 2 - cf - r.StirrupDia - d / 2.0;
                double avail = dir > 0 ? vb + half - v : v - (vb - half);
                foot = Math.Max(Math.Min(foot, Num.Down(avail, 10)), 0);
                if (foot < 4 * d) foot = 0;
            }
            if (s.OnWall)
            {
                // mbi murin e bazamentit: skajet zbresin brenda tij deri te rrjeta e poshtme e themelit; trupi ankorohet l0
                if (zone) dir = -f;
                else { foot = 0; zf = Math.Max(zf, st.Z0 - Lap(d)); }
            }
            else if (!s.OnBeam && foot > 0) { int fd = dir < 0 ? -1 : 1; Fit(u, v, zf, 0, d, cf, ref fd, ref foot); dir = fd; }
            double zt = st.Z0 + pl.Kicker + Lap(d);
            // muri i ulët (p.sh. 90 cm nën derën e katit sipër): ankeri nuk del në hapësirën e derës
            if (zt > st.Z1 - pl.CoverTop && !Concrete.Near(p, s.At(u, v), 300, st.Z1, zt + 50).Has(s.At(u, v), zt - 1)) { double most = Math.Max(foot, 0) + st.Z1 - pl.CoverTop - zf; zt = st.Z1 - pl.CoverTop - (most - Num.Down(most, r.LengthStep)); }
            if (foot <= 0) return new Bar(WallPart.Starter, d, "drejt", new() { (u, v, zf), (u, v, zt) }, +1);
            return new Bar(WallPart.Starter, d, "L", new() { (u, v + dir * foot, zf), (u, v, zf), (u, v, zt) }, +1);
        }

        // ---------------------------------------------------------- horizontalet

        void Horizontals(WallLevel L)
        {
            var st = L.St;
            double sh = pl.HStep(st), c = pl.CoverIn;
            var zs = new List<double>();
            for (double z = st.Z0 + 50; z <= st.Z1 - 50 + 1; z += sh) zs.Add(z);
            // brezat: intervalet e plota në u për çdo z
            var rows = zs.Select(z => (Z: z, Iv: Intervals(L, z))).ToList();
            var items = new List<(double Pos, Bar B)>();
            // stili VAEKU: stafa e mbyllur për çdo krah; te qoshja krahët pingulë mbështeten njëri mbi tjetrin (+Ø)
            bool hoops = pl.Seismic && r.WallHorHoops;
            bool crank = pl.Crank;
            // te qoshja krahët pingulë mbështeten njëri mbi tjetrin (+Ø)
            double zOff = (hoops || crank) && Math.Abs(s.U.Y) > Math.Abs(s.U.X) ? pl.HorDia(st) : 0;
            const double run = 100, gap = 20;
            foreach (var (z0, iv) in rows)
                foreach (var (a, b, ea, eb) in iv)
                {
                    if (L.Stub(a, b)) continue;
                    // copa që mbetet e tëra brenda kolonës (kolona ndërmjet dy dyerve): hekurin e ka kolona
                    if (st.Columns.Count > 0 && b - a - st.Columns.Sum(q => Math.Max(0, Math.Min(b, q.U1) - Math.Max(a, q.U0))) < 100) continue;
                    if (hoops && ea.On <= 0 && eb.On <= 0 && HoopRow(st, a, b, ea, eb, z0 + zOff, items)) continue;
                    double z = crank ? z0 + zOff : z0;
                    var into = new[] { -1, 0, +1 }.Select(f => f == 0 ? new() : Into(L, f)).ToArray();      // kolonat ku horizontalja futet brenda kafazit të tyre
                    var za = crank ? ZoneNear(L, a, ea) : null;
                    var zb = crank ? ZoneNear(L, b, eb) : null;
                    foreach (var f in new[] { +1, -1 })
                    {
                        double v = pl.VHor(st, f);
                        var path = crank || into[f + 1].Count > 0 ? CrankPath(L, a, b, run, gap, crank, pl.HoopDia(st), into[f + 1]) : null;
                        double ua = ea.On > 0 ? a - ea.In * Math.Min(Lap(pl.HorDia(st)), ea.On - c) : za is not null ? HEnd(st, ea, a, c) : InColumn(ea, v, c, st) ?? HStart(ea, a, c);
                        double ub = eb.On > 0 ? b - eb.In * Math.Min(Lap(pl.HorDia(st)), eb.On - c) : zb is not null ? HEnd(st, eb, b, c) : InColumn(eb, v, c, st) ?? HStart(eb, b, c);
                        int dir = ub >= ua ? 1 : -1;
                        // thyerja: bari kalon brenda stafës pak para elementit skajor ose koloncinës së bashkimit (1:5)
                        double At(double u)
                        {
                            for (int q = 1; q < path!.Count; q++)
                                if (u <= path[q].U) return path[q - 1].In + (path[q].In - path[q - 1].In) * (u - path[q - 1].U) / Math.Max(1e-6, path[q].U - path[q - 1].U);
                            return path[^1].In;
                        }
                        var pieces = Split(ua, ub, pl.HorDia(st)).ToList();
                        for (int i = 0; i < pieces.Count; i++)
                        {
                            var (x0, x1) = pieces[i];
                            var pts = new List<(double U, double V, double Z)>();
                            if (path is null) { pts.Add((x0, v, z)); pts.Add((x1, v, z)); }
                            else
                            {
                                pts.Add((x0, v - f * At(x0), z));
                                foreach (var q in dir > 0 ? path : Enumerable.Reverse(path))
                                    if ((q.U - x0) * dir > 1 && (x1 - q.U) * dir > 1) pts.Add((q.U, v - f * q.In, z));
                                pts.Add((x1, v - f * At(x1), z));
                            }
                            items.Add((z, new Bar(WallPart.Hor, pl.HorDia(st), pts.Count > 2 ? "kthese" : "drejt", pts, -1)));
                        }
                        // skajet pa element skajor: kapëse U (skaj i lirë, anë dere, T) dhe L te qoshja e zotëruar
                        if (f != 1) continue;
                        if (za is null && ea.On <= 0) EndPiece(L, ea, a, b, z, items);
                        if (zb is null && eb.On <= 0) EndPiece(L, eb, b, a, z, items);
                    }
                }
            Emit(L, items, 2);
        }

        /// <summary>
        /// Vija e horizontales përgjatë intervalit a..b: sa mm futet brenda (Ø e stafës te elementet skajore dhe koloncinat e bashkimeve;
        /// te kolona brenda shufrave të saj), 0 = në trup jashtë vertikaleve; kalimi ka gjatësinë run dhe mbaron gap para stafës.
        /// Zonat e afërta bashkohen.
        /// </summary>
        static List<(double U, double In)> CrankPath(WallLevel L, double a, double b, double run, double gap, bool zones, double dst, List<(WallColumn C, double In)> into)
        {
            double lo = Math.Min(a, b) - 1000, hi = Math.Max(a, b) + 1000;
            var regs = new List<(double A, double B, double In)>();
            foreach (var (A, B, In) in L.Zones.Where(_ => zones).Select(q => (A: q.Min, B: q.Max, In: dst)).Concat(into.Select(q => (A: q.C.U0, B: q.C.U1, q.In)))
                                              .Where(q => q.B > Math.Min(a, b) - 60 && q.A < Math.Max(a, b) + 60).OrderBy(q => q.A))
            {
                double x0 = A - gap, x1 = B + gap;
                if (regs.Count > 0 && x0 - regs[^1].B < 2 * run + 50)
                {
                    // zonat e afërta: e njëjta thellësi bashkohet; ndryshe kalohet drejt nga njëra te tjetra
                    var q = regs[^1];
                    if (Math.Abs(q.In - In) < 1 || x0 < q.B + 40) regs[^1] = (q.A, Math.Max(q.B, x1), Math.Max(q.In, In)); else regs.Add((x0, x1, In));
                }
                else regs.Add((x0, x1, In));
            }
            var path = new List<(double U, double In)>();
            if (regs.Count == 0 || regs[0].A - run > lo) path.Add((lo, 0));
            for (int i = 0; i < regs.Count; i++)
            {
                var (x0, x1, d) = regs[i];
                bool near = i > 0 && x0 - regs[i - 1].B < 2 * run + 50, next = i + 1 < regs.Count && regs[i + 1].A - x1 < 2 * run + 50;
                if (path.Count == 0) path.Add((Math.Min(lo, x0), d)); else { if (!near) path.Add((x0 - run, 0)); path.Add((x0, d)); }
                path.Add((x1, d)); if (!next) path.Add((x1 + run, 0));
            }
            path.Add((Math.Max(hi, path[^1].U + 1), 0));
            return path;
        }

        /// <summary>
        /// Kolonat ku horizontalja e faqes f duhet të futet brenda: faqja e kolonës është pranë asaj të murit, ndaj aty janë stafa dhe shufrat e
        /// kolonës. Kur kolona del përtej murit horizontalja hyn drejt; kur muri del përtej kolonës kalon para saj.
        /// </summary>
        List<(WallColumn C, double In)> Into(WallLevel L, int f)
        {
            var res = new List<(WallColumn, double)>(); double v = pl.VHor(L.St, f) * f, h = pl.HorDia(L.St) / 2.0;
            foreach (var c in L.St.Columns.Where(c => c.Square))
            {
                double face = f > 0 ? c.V1 : -c.V0; if (face < v + h + 10) continue;
                double need = v - (face - p.Info.CoverColumn - r.StirrupDia - r.ColumnDia.Max() - h);
                if (need > 5) res.Add((c, need));
            }
            return res;
        }

        /// <summary>
        /// Një rresht horizontalesh si stafë e mbyllur rreth krahut (deri te faqja e jashtme e qoshes, përtej murit tjetër
        /// te T-ja), ose dy U me këmbët sa trashësia kur stafa del &gt; 12 m. False = shumë e gjatë edhe për U.
        /// </summary>
        bool HoopRow(WallStorey st, double a, double b, WallEnd ea, WallEnd eb, double z, List<(double Pos, Bar B)> items)
        {
            double c = pl.CoverIn, h = pl.HorDia(st) / 2.0;
            double ua = HStart(ea, a, c) + ea.In * h, ub = HStart(eb, b, c) + eb.In * h;
            double va = pl.VHor(st, +1), vb = pl.VHor(st, -1);
            double w = Math.Abs(ub - ua), t = Math.Abs(va - vb);
            double len = Num.Up(2 * (w + t) + 2 * r.StirrupHook(pl.HorDia(st)), r.LengthStep);
            if (len <= r.MaxBarLength)
            {
                items.Add((z, new Bar(WallPart.HorHoop, pl.HorDia(st), "stafe", new() { (ua, va, z), (ub, va, z), (ub, vb, z), (ua, vb, z), (ua, va, z) }, 0, len)));
                return true;
            }
            if (w + 2 * t <= r.MaxBarLength)
            {
                foreach (var f in new[] { +1, -1 })
                {
                    double vf = pl.VHor(st, f), vo = pl.VHor(st, -f);
                    items.Add((z, new Bar(WallPart.HorU, pl.HorDia(st), "U", new() { (ua, vo, z), (ua, vf, z), (ub, vf, z), (ub, vo, z) }, +1)));
                }
                return true;
            }
            return false;
        }

        /// <summary>Intervalet e plota të murit në kuotën z (hapjet i ndajnë), me llojin e skajit në secilin anë.</summary>
        List<(double A, double B, WallEnd EA, WallEnd EB)> Intervals(WallLevel L, double z)
        {
            var res = new List<(double, double, WallEnd, WallEnd)>();
            double a = L.Ue0; var ea = L.E0;
            foreach (var o in L.Doors.Concat(L.Windows).Where(o => z >= o.Z0 - 1 && z <= o.Z1 + 1).OrderBy(o => o.U0))
            {
                if (o.U0 - a > 50) res.Add((a, o.U0, ea, new WallEnd { Kind = EndKind.Jamb, Face = o.U0, Far = o.U0, In = -1 }));
                a = o.U1; ea = new WallEnd { Kind = EndKind.Jamb, Face = o.U1, Far = o.U1, In = +1 };
            }
            if (L.Ue1 - a > 50) res.Add((a, L.Ue1, ea, L.E1));
            return res;
        }

        /// <summary>Elementi skajor te skaji (sipas skajit ose vendit).</summary>
        static WallZone? ZoneNear(WallLevel L, double x, WallEnd e) => e.Kind == EndKind.Column ? null :
            L.Zones.FirstOrDefault(zn => ReferenceEquals(zn.End, e)) ?? L.Zones.FirstOrDefault(zn => x >= zn.Min - 60 && x <= zn.Max + 60);

        /// <summary>Horizontalja e thyer mbaron brenda stafës së skajit: faqja (ose faqja e largët e murit tjetër) − mbulesa − Ø stafës.</summary>
        double HEnd(WallStorey st, WallEnd e, double face, double c) =>
            (e.Kind is EndKind.CornerOther or EndKind.Tee ? e.Far : face) + e.In * (c + pl.HoopDia(st));

        /// <summary>Ku mbaron horizontalja: te faqja (− mbulesa), ose përtej murit tjetër te qoshja e huaj dhe te T-ja, ose te faqja e përtejme e kolonës.</summary>
        static double HStart(WallEnd e, double face, double c) => e.Kind is EndKind.CornerOther or EndKind.Tee or EndKind.Column
            ? e.Far + e.In * c
            : face + e.In * c;

        /// <summary>Kolona me kënd ndaj murit: horizontalja mbaron ku faqja e përtejme e kolonës pret vijën e saj, me mbulesë edhe te cepi.</summary>
        readonly Dictionary<(double, double, double, double), double> _solid = new();
        double? InColumn(WallEnd e, double v, double c, WallStorey st)
        {
            if (e is not { Kind: EndKind.Column, Column: { } col }) return null;
            // sa larg shkon betoni nga faqja e afërt e kolonës, në vijën e horizontales dhe në gjithë lartësinë e murit (trau lart nuk i mban rreshtat poshtë)
            double Solid(double reach)
            {
                if (_solid.TryGetValue((st.Z0, e.Face, v, reach), out double least)) return least;
                var near = Concrete.Near(p, s.At(e.Face, v), reach + 300, st.Z0, st.Z1); least = reach;
                foreach (double k in new[] { 0.1, 0.3, 0.5, 0.7, 0.9 })
                {
                    double z = st.Z0 + k * (st.Z1 - st.Z0), t = 0; while (t < least && near.Has(s.At(e.Face - e.In * (t + 10), v), z)) t += 10;
                    least = Math.Min(least, t);
                }
                return _solid[(st.Z0, e.Face, v, reach)] = least;
            }
            // muri që e ka në kolonë vetëm një pjesë të trashësisë: horizontalja jashtë saj mbaron ku mbaron betoni i vetë murit
            if (col.Square) return v >= col.V0 + 5 && v <= col.V1 - 5 ? null : e.Face - e.In * (Solid(Math.Abs(e.Far - e.Face)) - c);
            var f = Beams.ColumnFootprint(col.El).Select(s.Local).ToList(); double res = e.Far;
            foreach (var y in new[] { v - c, v, v + c })
            {
                var xs = new List<double>();
                for (int i = 0; i < f.Count; i++) { P2 q = f[i], w = f[(i + 1) % f.Count]; if ((q.Y - y) * (w.Y - y) < 0) xs.Add(q.X + (w.X - q.X) * (y - q.Y) / (w.Y - q.Y)); }
                if (xs.Count > 0) res = e.In > 0 ? Math.Max(res, xs.Min()) : Math.Min(res, xs.Max());
            }
            // kolona L, T ose +: horizontalja që bie jashtë krahut të saj nuk kalon nëpër pjesën bosh
            if (f.Count > 4 && !Geo.IsConvex(f) && Math.Abs(res - e.Face) is var reach && Solid(reach) is var t && t < reach - 15) return e.Face - e.In * (t - c);
            // pa kaluar te faqja e afërt e saj
            return e.In > 0 ? Math.Min(res + c, e.Face) : Math.Max(res - c, e.Face);
        }

        /// <summary>Copat ≤ 12 m me mbivendosje l0 (gjatësi të barabarta).</summary>
        IEnumerable<(double, double)> Split(double ua, double ub, int d)
        {
            double len = Math.Abs(ub - ua), lap = Lap(d), max = r.MaxBarLength;
            int sgn = ub >= ua ? 1 : -1;
            if (len <= max) { yield return (ua, ub); yield break; }
            int k = (int)Math.Ceiling((len - lap) / (max - lap) - 1e-9);
            double piece = Num.Up((len + (k - 1) * lap) / k, r.LengthStep);
            for (int i = 0; i < k; i++)
            {
                double x0 = ua + sgn * i * (piece - lap);
                double x1 = i == k - 1 ? ub : x0 + sgn * piece;
                yield return (x0, x1);
            }
        }

        void EndPiece(WallLevel L, WallEnd e, double face, double other, double z, List<(double, Bar)> items)
        {
            var st = L.St;
            double c = pl.CoverIn;
            int d = pl.HorDia(st);
            double leg = r.CapLeg(d);
            // kapëset shtrihen pranë horizontaleve, nga brenda
            double va = pl.VHor(st, +1) - pl.HorDia(st), vb = pl.VHor(st, -1) + pl.HorDia(st);
            // muri i hollë: U-ja nuk përkulet më ngushtë se mandrina (EC2 8.3: 4Ø, mbi Ø16 7Ø), prandaj vendoset e pjerrët, me krahët në dy lartësi
            List<(double, double, double)> U(double ul, double v0, double ub, double v1)
            {
                double w = Math.Abs(v1 - v0), need = (d <= 16 ? 5 : 8) * d, dz = w >= need - 1 ? 0 : Math.Sqrt(need * need - w * w) / 2;
                // krahu mbetet brenda murit edhe kur pjesa mes dy hapjeve është më e shkurtër se mbivendosja; gjatësia e plotë numër fiks
                double back = Math.Sqrt(w * w + 4 * dz * dz), l = Math.Abs(ul - ub), room = Math.Abs(other - e.In * c - ub), tot = Num.Up(2 * l + back, r.LengthStep);
                if (tot - l - back > room + 1 && Num.Down(2 * room + back, r.LengthStep) is var t && t - back > 200) ul = ub + e.In * (t - back) / 2;
                // te maja e murit krahu i sipërm mbetet brenda betonit
                double zu = dz > 0 && ReferenceEquals(st, s.Storeys[^1]) ? Math.Min(z + dz, Math.Max(z, st.Z1 - c - d / 2.0)) : z + dz, zl = zu - 2 * dz;
                return new() { (ul, v0, zl), (ub, v0, zl), (ub, v1, zu), (ul, v1, zu) };
            }
            switch (e.Kind)
            {
                case EndKind.Free:
                case EndKind.Jamb:
                {
                    double ub = face + e.In * c, ul = ub + e.In * leg;
                    items.Add((z, new Bar(WallPart.EndCap, d, "U", U(ul, va, ub, vb), +1)));
                    break;
                }
                case EndKind.Tee:
                {
                    double ub = e.Far + e.In * c, ul = face + e.In * leg;
                    items.Add((z, new Bar(WallPart.EndCap, d, "U", U(ul, va, ub, vb), +1)));
                    break;
                }
                case EndKind.Column:
                {
                    // ankorimi në kolonë: U që mbyll horizontalet te faqja e përtejme, brenda shufrave të kolonës
                    double In(int f) => Into(L, f).Where(q => ReferenceEquals(q.C, e.Column)).Select(q => q.In).DefaultIfEmpty(0).Max();
                    double ub = e.Far + e.In * c, ul = face + e.In * leg, wa = va - In(+1), wb = vb + In(-1);
                    if ((InColumn(e, wa, c, st), InColumn(e, wb, c, st)) is var (ka0, kb0) && (ka0 is not null || kb0 is not null) && (ka0 ?? ub) is var ka && (kb0 ?? ub) is var kb) ub = e.In > 0 ? Math.Max(ka, kb) : Math.Min(ka, kb);
                    items.Add((z, new Bar(WallPart.EndCap, d, "U", U(ul, wa, ub, wb), +1)));
                    break;
                }
                case EndKind.CornerOwn:
                {
                    // ana e brendshme e qoshes: nga ana ku shtrihet muri tjetër
                    int sg = e.OtherDir.Dot(s.N) >= 0 ? 1 : -1;
                    double vOut = pl.VHor(st, -sg), vIn = pl.VHor(st, sg);
                    var ou = s.Dir(face); var od = new P2(e.OtherDir.Dot(ou), e.OtherDir.Dot(ou.Perp));   // drejtimi i murit tjetër në koordinatat lokale (u, v)
                    // përkulja bie ku vija e horizontales takon atë të murit tjetër, me çdo kënd ndërmjet tyre
                    var o = e.Other!; var ost = o.Storeys.FirstOrDefault(x => Math.Abs(x.Z0 - st.Z0) < 150 || (x.Z0 <= st.Z0 + 1 && x.Z1 >= st.Z1 - 1)) ?? o.Base;
                    var mid = s.Local(o.At(o.Local(s.At(face, st.Off)).X, ost.Off));
                    var no = od.Perp.X * e.In < 0 ? od.Perp : od.Perp * -1;      // nga ana e jashtme e murit tjetër
                    // krahu i dytë rri te vija e horizontales së murit tjetër (njësoj larg faqes sa këtu)
                    // te stafa e thyer: brenda vertikaleve të murit tjetër, me mbulesën e tij
                    var op = L.Zones.FirstOrDefault(x => ReferenceEquals(x.End, e))?.Bend?.Other;
                    double Bend(double v, int side)
                    {
                        var q = mid + no * (side * (e.OtherT / 2 - st.T / 2 + Math.Abs(v - st.Off)));
                        if (op is not null)
                        {
                            double uo = o.Local(s.At(face, st.Off)).X; int f = (s.Local(o.At(uo, ost.Off + 100)) - mid).Dot(no) * side > 0 ? 1 : -1;
                            q = s.Local(o.At(uo, op.VVert(ost, f, true) - f * (op.EndDia(ost) + pl.HorDia(st)) / 2.0));
                        }
                        return q.X + od.X * (v - q.Y) / od.Y;
                    }
                    // L e jashtme: qoshja e jashtme, krahët përgjatë dy faqeve të jashtme
                    double u0 = Bend(vOut, +1);
                    var p0 = (u0, vOut, z);
                    var p1 = (u0 + e.In * leg, vOut, z);
                    var p2 = (u0 + od.X * leg, vOut + od.Y * leg, z);
                    items.Add((z, new Bar(WallPart.Corner, d, "L", new() { p1, p0, p2 }, +1)));
                    // L e brendshme: qoshja e brendshme, krahët përgjatë dy faqeve të brendshme
                    double ui = Bend(vIn, -1);
                    var q0 = (ui, vIn, z);
                    var q1 = (ui + e.In * leg, vIn, z);
                    var q2 = (ui + od.X * leg, vIn + od.Y * leg, z);
                    items.Add((z, new Bar(WallPart.Corner, d, "L", new() { q1, q0, q2 }, +1)));
                    break;
                }
            }
        }

        // ---------------------------------------------------------- stafat e skajeve dhe lidhëset

        void Hoops(WallLevel L)
        {
            var st = L.St;
            int dst = pl.DstOf(L);
            var items = new List<(double Pos, Bar B)>();
            foreach (var zn in L.Zones)
            {
                double va = pl.VHoop(st, -1, dst), vb = pl.VHoop(st, +1, dst);
                var rects = new List<(double A, double B)> { (zn.Min, zn.Max) };
                var bars = zn.Bars.OrderBy(x => x).ToList();
                if (zn.Bend is { } bend)
                {
                    // kthesa: stafa e jashtme e përbashkët (te njëri mur) dhe stafa C e dy shufrave të saj; të brendshmet numërohen nga kthesa
                    if (bend.Owner(pl))
                    {
                        var ring = bend.Ring.Append(bend.Ring[0]).Select(s.Local).ToList(); int bd = bend.Dst;
                        double rl = Num.Up(ring.Zip(ring.Skip(1), (x, y) => (y - x).Len).Sum() + 2 * r.StirrupHook(bd), r.LengthStep);
                        var tie = Hoop.Tie(bend.Pair.A, bend.Pair.B, (pl.EndDia(st) + bd) / 2.0); var tp = tie.Corners.Select(s.Local).ToList();
                        double tl = Num.Up(tie.Perimeter + 2 * r.StirrupHook(bd), r.LengthStep);
                        foreach (var (z0, n, sp) in bend.Runs.Concat(bend.Other.S.OnWall ? BaseRuns(L) : new List<(double, int, double)>()))
                            for (int i = 0; i < n; i++)
                            {
                                double z = z0 + i * sp;
                                items.Add((z, new Bar(WallPart.Hoop, bd, "stafe", ring.Select(q => (q.X, q.Y, z)).ToList(), 0, rl)));
                                items.Add((z, new Bar(WallPart.Hoop, bd, "C", tp.Select(q => (q.X, q.Y, z)).ToList(), 0, tl)));
                            }
                    }
                    rects.Clear(); if (zn.End.In < 0) bars.Reverse();
                    if (bend.Owner(pl)) bars.RemoveAt(0);
                    for (int i = 0; i + 1 <= bars.Count - 2; i += 2)
                        rects.Add((Math.Min(bars[i], bars[i + 1]) - (pl.EndDia(st) + dst) / 2.0, Math.Max(bars[i], bars[i + 1]) + (pl.EndDia(st) + dst) / 2.0));
                    if (!(bend.Own.S.OnWall && bend.Other.S.OnWall))
                        foreach (var (z0, n, sp) in BaseRuns(L)) AddRect(zn.Min, zn.Max, z0, n, sp);
                }
                // stafat e brendshme të mbivendosura: çdo shufër e dytë e mbajtur (EC8 5.4.3.2.2(11))
                else
                for (int i = 1; i + 1 <= bars.Count - 2; i += 2)
                    rects.Add((bars[i] - pl.EndDia(st) / 2.0 - dst / 2.0, bars[i + 1] + pl.EndDia(st) / 2.0 + dst / 2.0));
                if (zn.Ties is { } own)
                {
                    // stafat e brendshme që zgjodhi inxhinieri ose që kërkon ngujimi (Restrain): e mbyllur mbi dy rreshta ose C përmes trashësisë
                    if (zn.Bend is null) rects.RemoveRange(1, rects.Count - 1); else rects.Clear(); double e = (pl.EndDia(st) + dst) / 2.0;
                    foreach (var (a, b) in own)
                    {
                        if (b - a > 1) { rects.Add((a - e, b + e)); continue; }
                        var tie = Hoop.Tie(new P2(a, pl.VVert(st, -1, true)), new P2(a, pl.VVert(st, 1, true)), e); double tl = Num.Up(tie.Perimeter + 2 * r.StirrupHook(dst), r.LengthStep);
                        foreach (var (z0, n, sp) in HoopRuns(pl, st, r).Concat(BaseRuns(L))) for (int i = 0; i < n; i++) { double z = z0 + i * sp; items.Add((z, new Bar(WallPart.Hoop, dst, "C", tie.Corners.Select(q => (q.X, q.Y, z)).ToList(), 0, tl))); }
                    }
                }
                foreach (var (a, b) in rects)
                    foreach (var (z0, n, sp) in HoopRuns(pl, st, r).Concat(BaseRuns(L))) AddRect(a, b, z0, n, sp);
                void AddRect(double a, double b, double z0, int n, double sp)
                {
                        var rect = new List<(double, double, double)> { (a, va, z0), (b, va, z0), (b, vb, z0), (a, vb, z0), (a, va, z0) };
                        double per = 2 * (Math.Abs(b - a) + vb - va);
                        double len = Num.Up(per + 2 * r.StirrupHook(dst), r.LengthStep);
                        for (int i = 0; i < n; i++)
                            items.Add((z0 + i * sp, new Bar(WallPart.Hoop, dst, "stafe", Shift(rect, z0 + i * sp - z0), 0, len)));
                }
            }
            Emit(L, items, 2);
        }

        /// <summary>Stafat e skajeve brenda murit të bazamentit (OnWall), nga themeli deri te fillimi i murit.</summary>
        IEnumerable<(double Z0, int N, double S)> BaseRuns(WallLevel L)
        {
            if (L.K != 0 || !s.OnWall) yield break;
            double a = s.WallBase + 50, b = L.St.Z0 - 50;
            if (b > a + 1) yield return (a, (int)Math.Floor((b - a) / pl.SCrit + 1e-9) + 1, pl.SCrit);
        }

        static List<(double U, double V, double Z)> Shift(List<(double U, double V, double Z)> pts, double dz) =>
            pts.Select(q => (q.U, q.V, q.Z + dz)).ToList();

        void Links(WallLevel L)
        {
            var st = L.St;
            int dl = pl.Dl;
            // EC2 9.6.4(2): ≥ 4 lidhëse/m² → hapi vertikal nga hapi horizontal i lidhëseve (ku·Sv)
            int ku = Math.Max(2, (int)Math.Round(r.WallLinkGrid / pl.VStep(st)));
            double zstep = Math.Max(1, Math.Floor(1e6 / (4 * ku * pl.VStep(st)) / pl.HStep(st) + 1e-9)) * pl.HStep(st);
            var web = L.Us.Where(x => x.Zone is null).Select(x => x.U).ToList();
            var items = new List<(double Pos, Bar B)>();
            int col = 0;
            for (int i = 0; i + 1 < web.Count; i += ku)
            {
                double a = web[i], b = web[i + 1];
                if (b - a > pl.VStep(st) * 1.5 || L.DoorAt((a + b) / 2) is not null || st.Columns.Any(q => q.U0 < b && q.U1 > a)) continue;
                double dv = Math.Max(pl.BodyDia(st, 1), pl.BodyDia(st, -1));
                double vp = Math.Abs(pl.VVert(st, 1, false) - st.Off) + dv / 2 + dl / 2.0;
                double vm = Math.Abs(pl.VVert(st, -1, false) - st.Off) + dv / 2 + dl / 2.0;
                double ua = a - dv / 2 - dl / 2.0, ub = b + dv / 2 + dl / 2.0;
                double z0 = st.Z0 + 50 + pl.HStep(st) / 2 + (col++ % 2 == 1 ? pl.HStep(st) : 0);
                var rect = new List<(double, double, double)> { (ua, st.Off - vm, z0), (ub, st.Off - vm, z0), (ub, st.Off + vp, z0), (ua, st.Off + vp, z0), (ua, st.Off - vm, z0) };
                double len = Num.Up(2 * (ub - ua + vp + vm) + 2 * r.StirrupHook(dl), r.LengthStep);
                var w = L.WindowAt((a + b) / 2);
                for (double z = z0; z <= st.Z1 - 50; z += zstep)
                {
                    if (w is not null && z > w.Z0 - 50 && z < w.Z1 + 50) continue;
                    items.Add((z, new Bar(WallPart.Link, dl, "stafe", Shift(rect, z - z0), 0, len)));
                }
            }
            Emit(L, items, 2);
        }

        // ---------------------------------------------------------- hapjet

        void Openings(WallLevel L)
        {
            var st = L.St;
            double c = pl.CoverIn;
            var vItems = new List<(double Pos, Bar B)>();
            var hItems = new List<(double Pos, Bar B)>();
            var single = new List<(double Pos, Bar B)>();
            foreach (var w in L.Windows)
            {
                var own = Own(L, w); int dt = own?.Dia ?? r.OpeningBarDia;
                double la = Math.Max(Lap(dt), 600);
                int nt = own?.N is { } given ? Math.Max(0, given) : Trims(pl, L, w, dt);
                double z0 = Math.Max(st.Z0 + 50, w.Z0 - la), z1 = Math.Min(st.Z1 - pl.CoverTop - 10, w.Z1 + la);
                foreach (var f in new[] { +1, -1 })
                {
                    double v = pl.VVert(st, f, false);
                    for (int k = 0; k < nt; k++)
                    {
                        double ul = w.U0 - 40 - k * 60, ur = w.U1 + 40 + k * 60;
                        if (ul > L.Ue0 + c && L.ColumnAt(ul) is null) vItems.Add((ul, new Bar(WallPart.Trim, dt, "drejt", new() { (ul, v, z0), (ul, v, z1) }, -1)));
                        if (ur < L.Ue1 - c && L.ColumnAt(ur) is null) vItems.Add((ur, new Bar(WallPart.Trim, dt, "drejt", new() { (ur, v, z0), (ur, v, z1) }, -1)));
                    }
                    double vh = pl.VHor(st, f);
                    double ua = Math.Max(L.Ue0 + c, w.U0 - la), ub = Math.Min(L.Ue1 - c, w.U1 + la);
                    for (int k = 0; k < nt; k++)
                    {
                        if (w.Z0 - st.Z0 > 200) hItems.Add((w.Z0 - 40 - k * 60, new Bar(WallPart.Trim, dt, "drejt", new() { (ua, vh, w.Z0 - 40 - k * 60), (ub, vh, w.Z0 - 40 - k * 60) }, -1)));
                        if (st.Z1 - w.Z1 > 200 && pl.Lintel(L, w) is not { Beam: true }) hItems.Add((w.Z1 + 40 + k * 60, new Bar(WallPart.Trim, dt, "drejt", new() { (ua, vh, w.Z1 + 40 + k * 60), (ub, vh, w.Z1 + 40 + k * 60) }, -1)));
                    }
                    // diagonalet në qoshet (45°), të qendërzuara 120 mm jashtë qoshes
                    int dd = own?.Diag ?? r.OpeningDiagDia; if (dd <= 0) continue;
                    double ld = Num.Up(Math.Max(1000, 2 * r.Anchorage(dd)), r.LengthStep);
                    foreach (var (cu, cz, su, sz) in new[] { (w.U0, w.Z0, -1, -1), (w.U1, w.Z0, 1, -1), (w.U0, w.Z1, -1, 1), (w.U1, w.Z1, 1, 1) })
                    {
                        if (sz < 0 && w.Z0 - st.Z0 < 300) continue;
                        double mu = cu + su * 85, mz = cz + sz * 85;
                        double hu = ld / 2 / Math.Sqrt(2);
                        // pingul me përgjysmoren: drejtimi (su, −sz)
                        var a = (mu - su * hu, v + 0.0, mz + sz * hu);
                        var b = (mu + su * hu, v + 0.0, mz - sz * hu);
                        single.Add((mu, new Bar(WallPart.Diag, dd, "drejt", new() { a, b }, 0, ld)));
                    }
                }
            }
            // arkitrat mbi dyer, dhe mbi dritaret ku forcat e kërkojnë (LintelDesign)
            foreach (var q in pl.Lintels.Where(q => q.K == L.K && q.Beam))
            {
                var d = q.O; double hl = q.H; int dL = q.Dia, dst = q.Hoop;
                double lL = Lap(dL);
                double ua = Math.Max(L.Ue0 + c, d.U0 - lL), ub = Math.Min(L.Ue1 - c, d.U1 + lL);
                double vL = st.T / 2 - c - dst - dL / 2.0;
                double zb = d.Z1 + c + dst + dL / 2.0, zt = st.Z1 - pl.CoverTop - dst - dL / 2.0 - pl.HorDia(st);
                // lart dhe poshtë së paku As,min (EC2 9.2.1.1) për lartësinë e vërtetë; dy te faqet, të tjerat ndërmjet
                int nb = 1, mid = Math.Max(2, q.First) - 2, two = Math.Max(0, q.Bars - Math.Max(2, q.First));
                // stili VAEKU: shufrat me kthim 90° (këmbët drejt mesit të arkitrës) në të dy anët
                double hk = r.LintelHooks ? Math.Min(r.WallHook(dL), Math.Max(0, zt - zb - 40)) : 0;
                if (hk < 100) hk = 0;
                Bar LBar(int dia, double z, int sgn, double leg) => leg > 0
                    ? new Bar(WallPart.Lintel, dia, "U", new() { (ua, 0, z + sgn * leg), (ua, 0, z), (ub, 0, z), (ub, 0, z + sgn * leg) }, +1)
                    : new Bar(WallPart.Lintel, dia, "drejt", new() { (ua, 0, z), (ub, 0, z) }, -1);
                Bar At(Bar b0, double vv) => b0 with { Pts = b0.Pts.Select(q => (q.U, vv, q.Z)).ToList() };
                foreach (var f in new[] { +1, -1 })
                    for (int i = 0; i < nb; i++)
                    {
                        double vv = st.Off + f * (vL - i * 0);
                        hItems.Add((zb, At(LBar(dL, zb, +1, hk), vv)));
                        if (zt > zb + 50) hItems.Add((zt, At(LBar(dL, zt, -1, hk), vv)));
                    }
                // më shumë se dy shufra në rresht (me dorë): të tjerat ndahen barabar në gjerësi
                for (int i = 1; i <= mid; i++) { double vv = st.Off - vL + 2 * vL * i / (mid + 1); hItems.Add((zb, At(LBar(dL, zb, +1, hk), vv))); if (zt > zb + 50) hItems.Add((zt, At(LBar(dL, zt, -1, hk), vv))); }
                // rreshti i dytë: 5 cm më brenda në secilin skaj, që këmbët të mos takohen
                for (int i = 0; i < two && zt - zb > 4 * q.RowGap; i++)
                {
                    double vv = two == 1 ? st.Off : st.Off - vL + 2 * vL * i / (two - 1); foreach (var (z, sg) in new[] { (zb + q.RowGap, +1), (zt - q.RowGap, -1) }) { var b0 = LBar(dL, z, sg, hk); hItems.Add((z, At(b0 with { Pts = b0.Pts.Select(w => (w.U + (w.U < (ua + ub) / 2 ? 50 : -50), w.V, w.Z)).ToList() }, vv))); }
                }
                // shufrat anësore kur arkitra është e lartë (EC2 9.2.4): hapi ≤ LintelSkinSpacing
                if (r.LintelHooks && st.Z1 - d.Z1 > 500)
                {
                    int ds = r.LintelSkinDia;
                    int ns = (int)Math.Ceiling((zt - zb) / r.LintelSkinSpacing - 1e-9) - 1;
                    double vs0 = st.T / 2 - c - dst - ds / 2.0;
                    for (int j = 1; j <= ns; j++)
                    {
                        double zj = zb + j * (zt - zb) / (ns + 1);
                        double legj = Math.Min(r.WallHook(ds), (zt - zb) / 2 - 20);
                        int sg = zj < (zb + zt) / 2 ? +1 : -1;
                        foreach (var f in new[] { +1, -1 })
                            hItems.Add((zj, At(LBar(ds, zj, sg, legj >= 100 ? legj : 0), st.Off + f * vs0)));
                    }
                }
                // stafat e mbyllura në (v, z)
                double sa = q.Step;
                double a0 = d.U0 + 50, a1 = d.U1 - 50;
                int n = Math.Max(2, (int)Math.Ceiling((a1 - a0) / sa - 0.05) + 1);
                double sp = (a1 - a0) / (n - 1);
                double vs = st.T / 2 - c - dst / 2.0;
                double z0 = d.Z1 + c + dst / 2.0, z1 = st.Z1 - pl.CoverTop - dst / 2.0;
                double len = Num.Up(2 * (2 * vs + (z1 - z0)) + 2 * r.StirrupHook(dst), r.LengthStep);
                for (int i = 0; i < n; i++)
                {
                    double u = a0 + i * sp;
                    vItems.Add((u, new Bar(WallPart.LintelHoop, dst, "stafe", new()
                        { (u, st.Off - vs, z0), (u, st.Off + vs, z0), (u, st.Off + vs, z1), (u, st.Off - vs, z1), (u, st.Off - vs, z0) }, 0, len)));
                }
            }
            Emit(L, vItems, 0);
            Emit(L, hItems, 2);
            foreach (var it in single) Emit(L, new() { it }, 0);
        }
        static HandOpening? Own(WallLevel L, WallOpening o) => WallDetailer.Own(L.Hand, L.St, o);

        // ---------------------------------------------------------- shufrat e vizatuara me dorë

        /// <summary>
        /// Shufrat që inxhinieri vizatoi te pamja: vertikalet, të pjerrëtat dhe polilinjat në shtresën e vertikaleve të trupit, horizontalet
        /// në atë të horizontaleve; rreshti përsëritet pingul me shufrën.
        /// </summary>
        void Drawn(WallLevel L)
        {
            if (L.Hand is not { Bars.Count: > 0 } h) return; var st = L.St;
            foreach (var b in h.Bars.Where(b => b.Pts.Count > 1 && b.Dia > 0 && b.Count > 0))
            {
                var (pts, axis, sg) = Line(st, b); bool flat = axis == 2;
                foreach (int f in b.Face == 0 ? new[] { +1, -1 } : new[] { Math.Sign(b.Face) })
                {
                    double v = flat ? pl.VHor(st, f) : pl.VVert(st, f, false), leg = HookLeg(st, b.Dia); var q = pts.Select(x => (x.U, V: v, x.Z)).ToList();
                    if (b.Hook0) q.Insert(0, (q[0].U, v - f * leg, q[0].Z)); if (b.Hook1) q.Add((q[^1].U, v - f * leg, q[^1].Z));
                    double len = Num.Down(q.Zip(q.Skip(1), (x, y) => Math.Sqrt(Math.Pow(y.U - x.U, 2) + Math.Pow(y.V - x.V, 2) + Math.Pow(y.Z - x.Z, 2))).Sum() + 0.5, r.LengthStep); var items = new List<(double, Bar)>();
                    for (int i = 0; i < b.Count; i++) { double at = i * b.Step * sg; items.Add((axis == 2 ? q[0].Z + at : q[0].U + at, new Bar(WallPart.Own, b.Dia, q.Count > 2 ? "kthese" : "drejt", q.Select(x => axis == 2 ? (x.U, x.V, x.Z + at) : (x.U + at, x.V, x.Z)).ToList(), 0, len))); }
                    int n0 = st.El.Rebar.Count; Emit(L, items, axis); foreach (var x in st.El.Rebar.Skip(n0)) { x.Bar = b.Id; x.Comment = $"{s.Mark} {st.BaseName}: shtesë me dorë"; }
                }
            }
        }
        double HookLeg(WallStorey st, int d) => WallDetailer.HookLeg(pl, st, d, r);

        // ---------------------------------------------------------- krijimi i bashkësive

        /// <summary>
        /// Bashkon shufrat e njëjta të njëpasnjëshme me hap të barabartë në një RebarSet (axis 0 = sipas u, 2 = sipas z)
        /// dhe ia shton elementit të katit.
        /// </summary>
        void Emit(WallLevel L, List<(double Pos, Bar B)> items, int axis)
        {
            if (items.Count == 0) return;
            var groups = items.GroupBy(x => Key(x.B, axis, x.Pos));
            foreach (var g in groups)
            {
                var list = g.OrderBy(x => x.Pos).ToList();
                int i = 0;
                while (i < list.Count)
                {
                    int j = i + 1;
                    double step = 0;
                    if (j < list.Count) step = list[j].Pos - list[i].Pos;
                    while (j < list.Count && step > 1 && Math.Abs(list[j].Pos - list[j - 1].Pos - step) < 2) j++;
                    if (j == i + 1) step = 0;
                    Add(L, list[i].B, j - i, step, axis);
                    i = j;
                }
            }
        }

        static string Key(Bar b, int axis, double pos)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(b.Part).Append('|').Append(b.Dia).Append('|').Append(b.Shape).Append('|').Append(Math.Round(b.Length)).Append('|').Append(b.Grp).Append('|');
            foreach (var q in b.Pts)
            {
                double u = axis == 0 ? q.U - pos : q.U, z = axis == 2 ? q.Z - pos : q.Z;
                sb.Append(Math.Round(u)).Append(',').Append(Math.Round(q.V)).Append(',').Append(Math.Round(z)).Append(';');
            }
            return sb.ToString();
        }

        void Add(WallLevel L, Bar b, int count, double step, int axis)
        {
            var st = L.St;
            // muri me hark: gjatësitë dalin nga shufra e hapur (u, v, z), pastaj vija ndjek harkun
            var curve = b.Pts.Select(q => s.Axis is null ? s.G(q.U, q.V, q.Z) : new P3(q.U, q.V, q.Z)).ToList();
            var dist = count <= 1 ? new P3(0, 0, 0)
                : axis == 0 ? new P3(s.U.X * step * (count - 1), s.U.Y * step * (count - 1), 0)
                : new P3(0, 0, step * (count - 1));
            var set = new RebarSet
            {
                Dia = b.Dia, Count = count, Spacing = count > 1 ? step : 0, Shape = b.Shape, Curve = curve, Dist = dist,
                Origin = "auto", Partition = Tag + s.Id, Part = b.Part, Group = b.Grp,
                Comment = $"{s.Mark} {st.BaseName}: {WallPart.Name(b.Part)}",
                Id = $"{s.Id}-{L.K}-{st.El.Rebar.Count + 1}",
            };
            if (b.Length > 0) set.Length = b.Length;
            else if (b.Fit > 0) ColumnDetailer.FixLength(set, r);
            else if (b.Fit < 0) Shorten(set);
            else set.Length = Num.Round(set.CurveLength, 1);
            if (s.Axis is { } ax)
            {
                var flat = set.Curve; var bent = new List<P3>();
                for (int i = 0; i < flat.Count; i++)
                {
                    // stafa, lidhësja dhe kapësja e shkurtër mbeten të drejta (harku nën to është pak mm), që format të mos shumohen
                    if (i > 0 && Math.Abs(flat[i].X - flat[i - 1].X) is var du && du > (b.Shape is "stafe" or "C" or "U" ? 800 : 1))
                        foreach (var u in ax.Between(flat[i - 1].X, flat[i].X))
                        { double t = Math.Abs(u - flat[i - 1].X) / du; var q = flat[i - 1] + (flat[i] - flat[i - 1]) * t; bent.Add(s.G(u, q.Y, q.Z)); }
                    bent.Add(s.G(flat[i].X, flat[i].Y, flat[i].Z));
                }
                if (bent.Count > flat.Count && set.Shape == "drejt") set.Shape = "hark";
                set.Curve = bent;
                if (count > 1 && axis == 0)
                {
                    set.Axis = ax; set.AxisStep = step;
                    var g = s.At(flat[0].X + step * (count - 1), flat[0].Y); set.Dist = new P3(g.X - bent[0].X, g.Y - bent[0].Y, 0);
                }
            }
            st.El.Rebar.Add(set);
        }

        /// <summary>Gjatësi me numra fiks duke shkurtuar segmentin e fundit (maja nën mbulesë, horizontalet te faqja).</summary>
        void Shorten(RebarSet set)
        {
            double l = set.CurveLength, target = Num.Down(l, r.LengthStep), cut = l - target;
            if (cut > 0.05 && set.Curve.Count >= 2)
            {
                var a = set.Curve[^2]; var b = set.Curve[^1]; var v = b - a; double len = v.Len;
                if (len > cut + 1) set.Curve[^1] = b - v * (cut / len);
                else { ColumnDetailer.FixLength(set, r); return; }
            }
            set.Length = target;
        }
    }
}
