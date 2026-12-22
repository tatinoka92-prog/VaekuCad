namespace Vk.Core.Rules;

/// <summary>
/// Rregullat e armimit të VAEKU (Urim) sipas EN 1992-1-1 / EN 1998-1 dhe mënyrës së ndërtimit në Shqipëri.
/// Mund të mbishkruhen me vk_rregullat.json pranë vk_cad.json.
/// </summary>
public sealed class Urim
{
    public static Urim Default { get; } = new();

    // ---- materialet dhe klasa sizmike (merren nga projekti nëse nuk jepen) ----
    public string? Concrete { get; set; }
    public string? Steel { get; set; }
    /// <summary>Klasa e duktilitetit EC8 (DCM zakonisht në Shqipëri; DCH për ndërtesa të rëndësishme).</summary>
    public Ductility Class { get; set; } = Ductility.DCM;

    // ---- diametrat: pak diametra ----
    public int[] ColumnDia { get; set; } = { 18, 20, 22 };
    /// <summary>Diametrat rezervë kur 18/20/22 nuk mjaftojnë (seksione të ngarkuara).</summary>
    public int[] ColumnDiaExtra { get; set; } = { 25, 28 };
    public int[] BeamDia { get; set; } = { 16, 18, 20 };
    public int[] WallEndDia { get; set; } = { 16, 18, 20 };
    public int WallBodyDia { get; set; } = 12;
    public int StirrupDia { get; set; } = 8;

    // ---- kolonat ----
    /// <summary>
    /// 0 = mbivendosja sipas EC2 8.7.3 (α6 = LapAlpha6). Vlerë &gt; 0 = mbivendosje fikse ×Ø (p.sh. 50).
    /// </summary>
    public double LapFactor { get; set; } = 0;
    /// <summary>α6 i EC2 Tab. 8.3: 1.5 kur të gjitha shufrat mbivendosen në një prerje (kolonat për kat).</summary>
    public double LapAlpha6 { get; set; } = 1.5;
    /// <summary>Pjerrësia e kthesës 1:6 (zhvendosja × 6 = lartësia e kthesës), EC2 9.5.3(4).</summary>
    public double CrankSlope { get; set; } = 6;
    /// <summary>Kthesa mbaron kaq poshtë kuotës së soletës (mm).</summary>
    public double CrankBelowFloor { get; set; } = 50;
    /// <summary>Gjatësia e shufrës në treg (Shqipëri: 12 m).</summary>
    public double StockLength { get; set; } = 12000;
    public double MaxBarLength { get; set; } = 12000;
    /// <summary>EC8 5.4.3.2.2(1): 1% ≤ ρ ≤ 4%.</summary>
    public double RhoMinColumn { get; set; } = 0.01;
    public double RhoMaxColumn { get; set; } = 0.04;
    /// <summary>Largësia maksimale ndërmjet shufrave gjatësore (kufizohet edhe nga EC8: 200 DCM / 150 DCH).</summary>
    public double ColumnBarMaxSpacing { get; set; } = 200;
    /// <summary>EC2 8.2: hapësira e lirë ≥ max(Ø, dg + 5, 20); dg = 20 mm.</summary>
    public double MinClearSpacing { get; set; } = 25;
    /// <summary>EC8 5.4.3.2.2(8): të paktën një shufër e ndërmjetme në çdo faqe → ≥ 3 shufra për faqe.</summary>
    public int MinBarsPerFace { get; set; } = 3;
    /// <summary>Këmba e shufrave në themel: max(15Ø, kjo vlerë), rrumbullakosur 50 mm.</summary>
    public double FootMin { get; set; } = 300;
    /// <summary>Kthimi në majë të kolonës së fundit: max(15Ø, kjo vlerë).</summary>
    public double TopHookMin { get; set; } = 300;
    /// <summary>
    /// Hapi i gjatësive (mm): mbivendosja, këmba, kthimi dhe gjatësia e plotë e çdo shufre e stafe dalin shumëfish i tij
    /// (Urimi: 50 → 420, 425, 430 cm, jo 421 apo 432).
    /// </summary>
    public double LengthStep { get; set; } = 50;

    // ---- stafat: vetëm të mbyllura, grep 135° ----
    public double StirrupHookFactor { get; set; } = 10;   // EC8 5.6.1: 10 dbw
    public double StirrupHookMin { get; set; } = 70;
    /// <summary>Kufiri praktik i hapit në zonën kritike (EC8 DCM: 175; DCH: 125).</summary>
    public double StirrupCritMax { get; set; } = 175;
    /// <summary>Kufiri praktik i hapit jashtë zonës kritike (EC2 9.5.3: ≤ min(20Ø, b, 400)).</summary>
    public double StirrupNormalMax { get; set; } = 200;
    public double SpacingStep { get; set; } = 25;
    /// <summary>Stafa e parë kaq larg soletës/themelit (EC8: ≤ 50 mm).</summary>
    public double FirstStirrup { get; set; } = 50;
    /// <summary>αcc i EC2 3.1.6 (Aneksi Kombëtar; rekomanduar 1.0).</summary>
    public double AlphaCc { get; set; } = 1.0;

    // ---- kolonat çelik–beton (EN 1994-1-1) ----
    /// <summary>Klasa e çelikut të profileve kur Revit nuk e jep.</summary>
    public string ProfileSteel { get; set; } = "S355";
    /// <summary>γM0 i EN 1993-1-1 6.1 (rekomanduar 1.0).</summary>
    public double GammaM0 { get; set; } = 1.0;

    // ---- sizmika (EC8) ----
    /// <summary>q0 bazë (EC8 Tab. 5.1); 0 = korniza shumëkatëshe shumëhapëshe: 3.0·1.3 = 3.9 DCM, 4.5·1.3 = 5.85 DCH.</summary>
    public double Q0 { get; set; } = 0;
    /// <summary>Perioda T1 e ndërtesës dhe TC e spektrit (s); T1 = 0 → μφ = 2q0 − 1 (T1 ≥ TC).</summary>
    public double T1 { get; set; } = 0;
    public double Tc { get; set; } = 0.5;
    /// <summary>Kolonat rrethore me spirale në vend të rrathëve (përndryshe vetëm kur tipi përmban "spiral" ose VKHEKUR "SP Ø8/7.5").</summary>
    public bool Spiral { get; set; } = false;
    /// <summary>Tabela e hekurit me kolonën "Kodi" (kodi i formës BS 8666). Si parazgjedhje jo (fletët si Union Bank).</summary>
    public bool ShapeCodes { get; set; } = false;
    /// <summary>Spirat e sheshta shtesë në çdo skaj të spirales (ankorimi, praktikë / EC2 8.5).</summary>
    public double SpiralEndTurns { get; set; } = 1.5;
    /// <summary>Kontrolli kolonë e fortë – tra i dobët ΣMRc ≥ 1.3·ΣMRb (EC8 4.4.2.3(4)).</summary>
    public bool StrongColumn { get; set; } = true;

    // ---- kapiteli (soleta pa trarë) ----
    /// <summary>Shufrat e pjerrëta të kapitelit: Ø dhe hapi maksimal sipas perimetrit të sipërm.</summary>
    public int CapitalDia { get; set; } = 12;
    public double CapitalBarSpacing { get; set; } = 200;
    /// <summary>Hapi i stafave me përmasa të ndryshueshme në kapitel.</summary>
    public double CapitalHoopSpacing { get; set; } = 150;

    // ---- përgjithshme ----
    public double DefaultSlab { get; set; } = 200;
    public double DefaultFoundation { get; set; } = 600;

    // ---- materialet efektive ----
    public double Fck => Eurocode.Fck(Concrete ?? "C30/37");
    public double Fyk => Eurocode.Fyk(Steel ?? "B500C");
    public double Fcd => AlphaCc * Fck / Eurocode.GammaC;
    public double Fyd => Fyk / Eurocode.GammaS;
    public double Q0Eff => Q0 > 0 ? Q0 : Class == Ductility.DCH ? 5.85 : 3.9;
    /// <summary>Çeliku i klasës B (B500B): EC8 5.2.3.4(4) kërkon μφ ×1.5.</summary>
    public bool SteelClassB => (Steel ?? "B500C").Trim().ToUpperInvariant().EndsWith("B");
    /// <summary>Duktiliteti i kurbaturës μφ (EC8 5.2.3.4(3)(4)).</summary>
    public double MuPhi => Eurocode.MuPhi(Q0Eff, T1, Tc) * (SteelClassB ? 1.5 : 1);
    /// <summary>γRd i projektimit me kapacitet për prerjen e kolonave (EC8 5.4.2.3: 1.1 DCM; 5.5.2.2: 1.3 DCH).</summary>
    public double GammaRdShear => Class == Ductility.DCH ? 1.3 : 1.1;

    /// <summary>Kopje me betonin/çelikun e projektit (kur nuk janë dhënë në vk_rregullat.json).</summary>
    public Urim For(ProjectInfo info)
    {
        var c = (Urim)MemberwiseClone();
        c.Concrete ??= info.Concrete;
        c.Steel ??= info.Steel;
        return c;
    }

    /// <summary>Kopje me tjetër Ø stafe (hekuri me dorë).</summary>
    public Urim WithStirrup(int d) { var c = (Urim)MemberwiseClone(); c.StirrupDia = d; return c; }

    public static double Area(double d) => Math.PI * d * d / 4.0;
    /// <summary>Pesha njësi (kg/m) e shufrës Ø d: d²/162.</summary>
    public static double KgPerM(double d) => d * d * 0.00617;

    /// <summary>Mbivendosja e shufrave të kolonës (mm), sipas EC2 me α6, rrumbullakosur 50 mm.</summary>
    public double Lap(double d) => LapFactor > 0
        ? Num.Up(LapFactor * d, 10)
        : Num.Up(Eurocode.Lap(d, Fck, Fyk, LapAlpha6), LengthStep);
    /// <summary>Mbivendosja shprehur në Ø (për shënimet).</summary>
    public double LapInDia(double d) => Lap(d) / d;
    /// <summary>Gjatësia e ankorimit me kthesë (EC2 8.4.4, α1 = 0.7).</summary>
    public double Anchorage(double d) => Num.Up(Eurocode.Anchorage(d, Fck, Fyk, bent: true), 10);
    public double Foot(double d) => Num.Up(Math.Max(15 * d, FootMin), LengthStep);
    public double TopHook(double d) => Num.Up(Math.Max(15 * d, TopHookMin), LengthStep);
    public double StirrupHook(double d) => Num.Up(Math.Max(StirrupHookFactor * d, StirrupHookMin), 10);
    /// <summary>Largësia maksimale ndërmjet shufrave të mbajtura nga stafat.</summary>
    public double MaxRestrained => Math.Min(ColumnBarMaxSpacing, Eurocode.MaxRestrainedDistance(Class));

    public static Urim LoadOrDefault(string? path)
    {
        if (path is null || !File.Exists(path)) return Default;
        return System.Text.Json.JsonSerializer.Deserialize<Urim>(File.ReadAllText(path), VkJson.Options) ?? Default;
    }
}
