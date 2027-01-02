using Vk.Core.Analysis;
using System.Text.RegularExpressions;
using Vk.Core.Drawing;
using Vk.Core.Schedule;

namespace Vk.Core.Rules;

/// <summary>Shtresa e armimit të soletës.</summary>
public enum SlabLayer { Bottom, Top }

/// <summary>
/// Çfarë gjen shufra në skajin e dritës: mbështetje anësore (tra/mur pa soletë përtej), mbështetje me panel tjetër përtej
/// (vazhdim), mbështetje me buzë të ngushtë soletë përtej (≤ 1.5 m, konsol i vogël), skaj i lirë ose hapje.
/// </summary>
public enum SlabEnd { Edge, Cont, Lip, Free, Hole, Lap }

/// <summary>
/// Një shufër e soletës në plan: aksi S→E (mm), këmbët në skaje (+ lart, − poshtë, 0 pa këmbë) dhe gjatësia e plotë
/// (shumëfish i 5 cm). T = pozicioni tërthor (përgjatë N të bashkësisë).
/// </summary>
public sealed record SlabBar(double T, P2 S, P2 E, double LegS, double LegE, double Length,
                             SlabEnd KS = SlabEnd.Free, SlabEnd KE = SlabEnd.Free, bool Split = false)
{
    /// <summary>Shufra e përkulur në plan (mjeti "Polilinjë"): kulmet ndërmjet S dhe E; null = e drejtë.</summary>
    public IReadOnlyList<P2>? Via { get; init; }
    public bool Bent => Via is { Count: > 0 };
    /// <summary>Vija në plan nga fillimi te fundi, me kulmet.</summary>
    public IReadOnlyList<P2> Pts => Bent ? Via!.Prepend(S).Append(E).ToList() : new[] { S, E };
    /// <summary>Brinja më e gjatë: drejtimi i shufrës në plan dhe vendi i etiketës.</summary>
    public (P2 A, P2 B) Long { get { if (!Bent) return (S, E); var p = Pts; int k = 1; for (int i = 2; i < p.Count; i++) if ((p[i] - p[i - 1]).Len > (p[k] - p[k - 1]).Len + 1) k = i; return (p[k - 1], p[k]); } }
    /// <summary>Mesi i shufrës, përgjatë saj.</summary>
    public P2 Mid => Bent ? Along(Pts, Len(Pts) / 2) : (S + E) / 2;
    public static double Len(IReadOnlyList<P2> p) { double s = 0; for (int i = 1; i < p.Count; i++) s += (p[i] - p[i - 1]).Len; return s; }
    /// <summary>Pika në largësinë <paramref name="s"/> nga fillimi i vijës.</summary>
    public static P2 Along(IReadOnlyList<P2> p, double s) { for (int i = 1; i < p.Count; i++) { double l = (p[i] - p[i - 1]).Len; if (s <= l || i == p.Count - 1) return l < 1e-9 ? p[i] : p[i - 1] + (p[i] - p[i - 1]) * (s / l); s -= l; } return p[^1]; }
}

/// <summary>Një pozicion (bashkësi shufrash të njëjta me hap të njëtrajtshëm) i rrjetës, i shtesës ose i hapjes.</summary>
public sealed class SlabSet
{
    public const string Mesh = "rrjetë", Extra = "shtesë", Trim = "hapje", Integrity = "integritet", Band = "brez", Drop = "pllakë";
    public int Nr { get; set; }
    /// <summary>Id e grupit me dorë (<see cref="HandSlabSet"/>); bosh = grup i programit.</summary>
    public string Hand { get; init; } = "";
    public SlabLayer Layer { get; init; }
    public string Role { get; init; } = Mesh;
    /// <summary>Drejtimi i shufrave (njësi; X ≥ 0).</summary>
    public P2 W { get; init; }
    public P2 N => W.Perp;
    public double Dia { get; init; }
    /// <summary>Hapi (mm); te shufrat rreth hapjeve: largësia ndërmjet tyre.</summary>
    public double S { get; set; }
    public int Panel { get; init; } = -1;
    public List<SlabBar> Bars { get; } = new();
    public int Count => Bars.Count;
    public bool Var => Bars.Select(b => b.Length).Distinct().Count() > 1;
    public double LMin => Bars.Min(b => b.Length);
    public double LMax => Bars.Max(b => b.Length);
    /// <summary>Gjatësia (mm): e njëjtë për të gjitha, ose mesatarja kur gjatësia ndryshon (L=var).</summary>
    public double Length => Var ? Bars.Average(b => b.Length) : Bars[0].Length;
    public double LegS => Bars[0].LegS;
    public double LegE => Bars[0].LegE;
    /// <summary>Plani X (shufrat më afër horizontales) ose Y.</summary>
    public bool DirX => Math.Abs(W.X) >= Math.Abs(W.Y) - 1e-9;
    /// <summary>Shufra të përkulura në plan (polilinjë).</summary>
    public bool Bent => Bars.Count > 0 && Bars[0].Bent;
    /// <summary>Forma e shufrave të përkulura në plan: vizatohet në tabelë si duket nga sipër.</summary>
    public const string Flat = "kënde";
    public string Shape => Bent ? Flat : ((LegS != 0 ? 1 : 0) + (LegE != 0 ? 1 : 0)) switch { 0 => "drejt", 1 => "L", _ => "U" };
    /// <summary>
    /// Çelësi i pozicionit: shufrat e njëjta (Ø, forma, L, këmbët) marrin të njëjtin numër; te L=var kur e gjithë seria e gjatësive
    /// është e njëjtë (p.sh. dy anët simetrike të një harku).
    /// </summary>
    public string Key => $"{(Var ? "var" + string.Join(",", Bars.Select(b => Math.Round(b.Length)).OrderBy(l => l)) : Bars[0].Length)}|{Dia}|{Layer}|{Math.Abs(LegS) + Math.Abs(LegE)}|{Math.Sign(LegS + LegE)}|{Role}{(Bent ? "|" + Form(Bars[0].Pts) : "")}";
    /// <summary>Forma në plan pa vendin dhe drejtimin e saj: brinjët dhe kthesat, e njëjtë nga të dy skajet.</summary>
    static string Form(IReadOnlyList<P2> p)
    {
        string Of(IReadOnlyList<P2> q, int sg) { var l = new List<string>(); for (int i = 1; i < q.Count; i++) { var v = q[i] - q[i - 1]; l.Add($"{Math.Round(v.Len / 10)}"); if (i + 1 < q.Count) { var u = q[i + 1] - q[i]; l.Add($"<{sg * (int)Math.Round(Math.Atan2(v.Cross(u), v.Dot(u)) * 180 / Math.PI)}"); } } return string.Join(" ", l); }
        var back = p.Reverse().ToList(); return new[] { Of(p, 1), Of(p, -1), Of(back, 1), Of(back, -1) }.Min(StringComparer.Ordinal)!;      // e kthyer përmbys është e njëjta shufër
    }
    /// <summary>
    /// Brinjët e drejta të grupit, secila si grup më vete me hapin e saj të vërtetë: kështu matet hekuri që mban çdo drejtim. Te kthesa shufra
    /// vazhdon, prandaj pjesa tjetër e saj vlen si këmbë (ankorim).
    /// </summary>
    public IEnumerable<SlabSet> Pieces()
    {
        if (!Bent) { yield return this; yield break; }
        var f = Bars[0].Pts; double all = SlabBar.Len(f), at = 0; var step = Count > 1 ? Bars[1].S - Bars[0].S : new P2(0, 0);
        for (int i = 1; i < f.Count; i++)
        {
            double l = (f[i] - f[i - 1]).Len, before = at; at += l; if (l < 1) continue; var u = (f[i] - f[i - 1]).Unit; var w = u.Canon; double s = Count > 1 ? Math.Max(20, Math.Abs(step.Cross(u))) : S;
            var q = new SlabSet { Layer = Layer, Role = Role, W = w, Dia = Dia, S = s, Panel = Panel, Hand = Hand, Nr = Nr }; bool flip = w.Dot(u) < 0;
            foreach (var b in Bars) { var p = b.Pts; var (a, e, l0, l1) = flip ? (p[i], p[i - 1], all - at, before) : (p[i - 1], p[i], before, all - at); q.Bars.Add(new SlabBar(a.Dot(w.Perp), a, e, l0, l1, l)); }
            q.Bars.Sort((x, y) => x.T.CompareTo(y.T)); yield return q;
        }
    }
    public double TotalM => Bars.Sum(b => b.Length) / 1000.0;
    public double Weight => TotalM * Urim.KgPerM(Dia);

    /// <summary>Skica (w, z) për tabelën: z përgjatë shufrës, w = këmba (+ lart, − poshtë).</summary>
    public List<P2> Sketch()
    {
        if (Bent) { var (a, e) = Bars[0].Long; var u = (e - a).Unit; if (Bars[0].Pts.Average(q => (q - a).Dot(u.Perp)) < 0) u = u * -1; return Bars[0].Pts.Select(q => new P2((q - a).Dot(u.Perp), (q - a).Dot(u))).ToList(); }
        double ls = Length - Math.Abs(LegS) - Math.Abs(LegE);
        var pts = new List<P2>();
        if (LegS != 0) pts.Add(new P2(LegS, 0));
        pts.Add(new P2(0, 0));
        pts.Add(new P2(0, ls));
        if (LegE != 0) pts.Add(new P2(LegE, ls));
        return pts;
    }

    public string Label(bool count = true)
    {
        string l = Var ? $"L=var {Num.Cm(LMin)}–{Num.Cm(LMax)}" : $"L={Num.Cm(Length)}";
        string sp = Role is Trim or Integrity ? $"{Count}Ø{Dia:0}" : (count ? $"{Count}" : "") + $"Ø{Dia:0}/{Num.Cm5(S)}";
        return $"{sp} {l}";
    }
}

/// <summary>Projektimi i një paneli: ngarkesa, shpërndarja në dy drejtimet, momentet, As dhe rrjetat e zgjedhura.</summary>
public sealed class SlabPanelDesign
{
    public PlanSheet.Panel P { get; init; } = null!;
    public PlanSheet.PanelArea A { get; init; } = null!;
    public double H { get; init; }
    public double PEd { get; set; }
    /// <summary>Radieri: presioni i tokës nga forcat e llogaritura ΣNEd/A (≤ PEd), kN/m².</summary>
    public double Soil { get; set; }
    /// <summary>Radieri në shfrytëzim: presioni më i madh i tokës (N, pesha e pllakës dhe ekscentriciteti i ngarkesave), kN/m²; 0 = nuk dihet.</summary>
    public double SoilSls { get; set; }
    /// <summary>σ e lejuar e tokës me të cilën krahasohet, kN/m².</summary>
    public double SoilAllow { get; set; }
    /// <summary>Radieri: ekscentriciteti i rezultantes nga qendra e pllakës (mm).</summary>
    public P2 SoilE { get; set; }
    /// <summary>Ngarkesa e fushës mbi peshën vetjake: nga plani i ngarkesave ose nga rregullat.</summary>
    public AreaLoad Load { get; set; }
    /// <summary>Drejtimet e panelit: W[0] = drejtimi i panelit (si te plani K-SP), W[1] pingul.</summary>
    public P2[] W { get; } = new P2[2];
    public double[] Ln { get; } = new double[2];
    public SlabEnd[,] Ends { get; } = new SlabEnd[2, 2];
    public string[] Kind { get; } = { "", "" };
    public double[] Share { get; } = new double[2];
    public double[] MSpan { get; } = new double[2];
    public double[,] MSup { get; } = new double[2, 2];
    public double[] AsBot { get; } = new double[2];
    public double[] AsTop { get; } = new double[2];
    public double[,] AsSup { get; } = new double[2, 2];
    public (double D, double S)[] Bot { get; } = new (double, double)[2];
    public (double D, double S)[] Top { get; } = new (double, double)[2];
    public string Way { get; set; } = "";
    /// <summary>Soletë pa trarë mbi kolona (EC2 9.4, Aneksi I): shiritat e kolonave dhe të mesit.</summary>
    public bool Flat { get; set; }
    /// <summary>Soletë transferuese: mban kolona që nuk vazhdojnë poshtë.</summary>
    public bool Transfer { get; set; }
    /// <summary>Ngarkesa e kolonave të transferuara e shpërndarë mbi soletë (kN/m², vetëm për rrjetat).</summary>
    public double PTr { get; set; }
    /// <summary>Soleta pa trarë: momenti negativ i shiritit të mesit (kNm/m) dhe gjerësia e shiritit të kolonave (mm).</summary>
    public double[] MidTop { get; } = new double[2];
    /// <summary>Momentet e të njëjtave vende nga MIDAS; null = nuk ka, ose rregulli merr vetëm llogaritjen e programit.</summary>
    public Analysis.SlabFe? Fe { get; set; }
    /// <summary>(G + ψ2·Q) / (1.35·G + 1.5·Q): nga momenti i llogaritjes te ai pothuajse i përhershëm, kur nuk ka momente nga MIDAS.</summary>
    public double Serve { get; set; }
    /// <summary>Radieri dhe soletat mbi 20 cm: të njëjtat momente në kombinimin pothuajse të përhershëm (plasaritja).</summary>
    public Analysis.SlabFe? FeServe { get; set; }
    /// <summary>Plasaritja: momenti pothuajse i përhershëm që mban rrjeta poshtë dhe sipër (kNm/m) dhe lartësia efektive (mm). Te radieri të dyja janë njësoj.</summary>
    public double[] MqMesh { get; } = new double[2];
    public double[] MqTop { get; } = new double[2];
    public double[] DMesh { get; } = new double[2];
    public double ColStrip { get; set; }
    /// <summary>Soleta pa trarë: momenti i plotë i hapësirës M0 = p·l2·ln²/8 (kNm) në secilin drejtim.</summary>
    public double[] M0 { get; } = new double[2];
    /// <summary>Kolonat dhe muret mbi panel: sa shtojnë te momentet e secilit drejtim (<see cref="SlabFeet"/>) dhe sa kN mbajnë gjithsej.</summary>
    public SlabFeet.Effect[] Feet { get; } = new SlabFeet.Effect[2];
    /// <summary>Skaji ku soleta vazhdon si hapësirë tjetër (jo konsol, jo shkallë): vetëm ai e ul momentin e hapësirës.</summary>
    public bool[,] Fixed { get; } = new bool[2, 2];
    public int Conts(int j) => (Fixed[j, 0] ? 1 : 0) + (Fixed[j, 1] ? 1 : 0);
    /// <summary>Momenti (kNm/m) i krahut konsol, kur drejtimi te poli është hapësirë.</summary>
    public double[] Nib { get; } = new double[2];
    /// <summary>Konsoli me traveta pas traut: sa hyjnë shufrat sipër në shtresën e tyre nga faqja e traut (mm), pa ankorimin; 0 = jo.</summary>
    public double[,] RibIn { get; } = new double[2, 2];
    /// <summary>Konsoli te një bashkim pa tra me një soletë që mbahet anash (muri ose trau paralel): sa larg është ajo mbështetje (mm); 0 = jo.</summary>
    public double[,] SideIn { get; } = new double[2, 2];
    /// <summary>Ulja (EC2 7.4.2): l/d, kufiri me hekurin e vendosur dhe hapësira e llogaritjes (mm).</summary>
    public double LdAct { get; set; }
    public double LdLim { get; set; }
    public double LdL { get; set; }
    /// <summary>Ballkoni rreth qoshes: pjesa e qoshes varet te të dy krahët.</summary>
    public bool Corner { get; set; }
    public double FeetN { get; set; }
    /// <summary>Rrjetat u vendosën me dorë (redaktori live).</summary>
    public bool Manual { get; set; }
    public double ProvBot(int j) => Urim.Area(Bot[j].D) * 1000 / Bot[j].S;
    public double ProvTop(int j) => Urim.Area(Top[j].D) * 1000 / Top[j].S;
}

/// <summary>
/// Kontrolli i shpimit (EC2 6.4) te një kolonë dhe kunjat me kokë në shina kur duhen (9.4.3): u1 në 2d, β 1.15/1.4/1.5,
/// vRd,c, vRd,max te u0, uout,ef, kunja e parë 0.4d, hapi radial ≤ 0.75d, hapi tangjencial ≤ 1.5d brenda u1.
/// </summary>
public sealed class PunchZone
{
    public PlanSheet.CutEl Col { get; init; } = null!;
    /// <summary>"e brendshme", "anësore" ose "qoshe".</summary>
    public string Type { get; init; } = "";
    /// <summary>Nën kolonën e transferuar (ngarkesa nga sipër, hekuri tërheqës poshtë).</summary>
    public bool Under { get; init; }
    public double VEd { get; init; }
    public double Beta { get; init; }
    public double D { get; init; }
    public double U0 { get; init; }
    public double U1 { get; init; }
    public double Rho { get; set; }
    /// <summary>Lartësia efektive te faqja e kolonës (me pllakën dhe kapitelin), për vRd,max te u0.</summary>
    public double D0 { get; init; }
    /// <summary>Seksioni i kontrollit kur kolona ka kokë: "jashtë kapitelit", "jashtë pllakës", "brenda pllakës"; bosh pa kokë.</summary>
    public string Sect { get; init; } = "";
    /// <summary>Sipërfaqja e ngarkuar (kolona, kapiteli efektiv ose pllaka): u1 në 2d prej saj dhe shinat nga faqet e saj.</summary>
    public List<P2> Area { get; init; } = new();
    /// <summary>
    /// Radieri (EC2 6.4.4(2)): VEd = VEd,red në perimetrin kritik (ngarkesa e kolonës pa reaksionin e tokës brenda tij),
    /// VFull = ngarkesa e plotë (për u0), A = largësia e perimetrit kritik nga faqja (≤ 2d); VRdc = vRd,c·2d/a.
    /// </summary>
    public bool Raft { get; init; }
    public double VFull { get; init; }
    public double A { get; init; }
    /// <summary>Kombinimi që vendos kur β vjen nga momenti i kolonës; bosh me β të tipit.</summary>
    public string Combo { get; init; } = "";
    /// <summary>Fundi ose qoshja e murit (<see cref="WallNode"/>) dhe jo një kolonë a mur i tërë.</summary>
    public bool Wall { get; init; }
    /// <summary>Pilota që shpon radierin nga poshtë: hekuri tërheqës është rrjeta e sipërme.</summary>
    public bool Pile { get; init; }
    /// <summary>Drejtimi i parë i rrjetës mbi pilotë (i dyti pingul me të).</summary>
    public P2 Axis { get; init; }
    /// <summary>Emri në tekst: "K5", "fundi i murit M1", "qoshja M1+M2", "pilota PL1".</summary>
    public string Name => Pile ? $"pilota {Col.Mark}" : !Wall ? Col.Mark : Type.StartsWith("fund") ? $"fundi i murit {Col.Mark}" : $"qoshja {Col.Mark}";
    /// <summary>I njëjti emër pas "nën": "fundin e murit M1", "qoshen M1+M2".</summary>
    public string Below => Pile || !Wall ? Name : Type.StartsWith("fund") ? $"fundin e murit {Col.Mark}" : $"qoshen {Col.Mark}";
    /// <summary>Sa i ngarkuar është kontrolli që vendos (≤ 1 kalon).</summary>
    public double Ratio => Math.Max(VEd1 / Math.Max(1e-6, VRdc), VEd0 / Math.Max(1e-6, VRdMax));
    public double VEd0 => Beta * (VFull > 0 ? VFull : VEd) * 1000 / (U0 * (D0 > 0 ? D0 : D));
    public double VEd1 => Beta * VEd * 1000 / (U1 * D);
    public double VRdc { get; set; }
    public double VRdMax { get; init; }
    public bool Need => VEd1 > VRdc;
    /// <summary>Me kunja: vEd në u1 ≤ kmax·vRd,c (EC2 6.4.5(1), A1:2014); mbi të shpohet edhe me kunja.</summary>
    public double KMax { get; init; } = 1.5;
    public bool Over => !Raft && Need && VEd1 > KMax * VRdc + 1e-6;
    public bool Fail => VEd0 > VRdMax || Over;
    /// <summary>Shinat: pika në faqen e kolonës dhe drejtimi jashtë (njësi).</summary>
    public List<(P2 A, P2 Dir)> Rails { get; } = new();
    public double S0 { get; set; }
    public double Sr { get; set; }
    public int N { get; set; }
    public double Dia { get; set; }
    public double StudH { get; set; }
    public int Nr { get; set; }
    public int Studs => Rails.Count * N;
    public double Weight => Studs * StudH / 1000.0 * Urim.KgPerM(Dia);
    public string Key => $"{Rails.Count}|{N}|{Dia}|{StudH}|{S0}|{Sr}";
    public string Label => $"{Rails.Count} shina × {N} kunja Ø{Dia:0} h={Num.Cm(StudH)}";
    /// <summary>I njëjti kontroll kur hekuri tërheqës është <paramref name="k"/> herë ai i programit (EC2 6.4.4(1): vRd,c ∝ ρ^⅓, ≥ vmin).</summary>
    public PunchZone WithRho(double k, Urim r)
    {
        var z = (PunchZone)MemberwiseClone(); double kd = Math.Min(2, 1 + Math.Sqrt(200 / D)), vmin = 0.035 * Math.Pow(kd, 1.5) * Math.Sqrt(r.Fck) * (Raft && A > 0 ? 2 * D / A : 1);
        z.Rho = Math.Min(0.02, Rho * k); z.VRdc = Math.Max(Rho > 0 ? VRdc * Math.Pow(z.Rho / Rho, 1.0 / 3) : VRdc, Math.Min(VRdc, vmin)); return z;
    }
}

/// <summary>
/// Kalorësit e radierit (Union Bank: Ø22 L=370, 40–120–50–120–40): mbajnë rrjetën e sipërme mbi të poshtmen, këmbët mbi
/// rrjetën e poshtme, pjesa e sipërme nën rrjetën e sipërme; 1 copë për RaftChairArea m².
/// </summary>
public sealed class RaftChair
{
    public int Nr { get; set; }
    public double Dia { get; init; }
    public double Rise { get; init; }
    public double Foot { get; init; }
    public double Top { get; init; }
    public double Length { get; init; }
    public int Count { get; set; }
    public double Area { get; init; }
    public double Weight => Count * Length / 1000.0 * Urim.KgPerM(Dia);
    public List<P2> Sketch => new() { new(0, 0), new(0, Foot), new(Rise, Foot), new(Rise, Foot + Top), new(0, Foot + Top), new(0, 2 * Foot + Top) };
    public string Text => $"{Num.Cm(Foot)}+{Num.Cm(Rise)}+{Num.Cm(Top)}+{Num.Cm(Rise)}+{Num.Cm(Foot)}";
}

/// <summary>Armimi i soletave të një kati (ose kati tip): panelet dhe pozicionet e shufrave.</summary>
public sealed class SlabFloorDesign
{
    public PlanSheet.Floor Fl { get => _fl; init => _fl = value; }
    PlanSheet.Floor _fl = null!;
    /// <summary>Pllaka e vogël e themelit te një kat me koka ose themele të veçuara (kafazi mbi pilota): fleta e saj vizaton vetëm zonën e vet.</summary>
    public bool Patch { get; private set; }
    /// <summary>I njëjti armim me planin e prerë te pllaka; vetë projektimi kur radieri zë katin.</summary>
    internal SlabFloorDesign Cropped()
    {
        if (Patch || !Raft || !Fl.SmallRaft) return this; var mine = Fl.Slabs.Where(s => s.Kind is SlabKind.Raft or SlabKind.Pit).ToList();
        var c = (SlabFloorDesign)MemberwiseClone(); c._fl = Fl.Only(mine); c.Patch = true; return c;
    }
    /// <summary>Betoni i llogaritjes: klasa më e ulët e soletave të katit, sepse shufrat kalojnë nga një panel te tjetri.</summary>
    public string Concrete { get; init; } = "";
    public List<SlabPanelDesign> Panels { get; } = new();
    public List<SlabSet> Sets { get; } = new();
    public List<PunchZone> Punch { get; } = new();
    /// <summary>Sa hekur duhet te hapësirat, mbështetjet dhe kolonat, me pikat ku matet.</summary>
    public List<SlabNeed> Needs { get; } = new();
    public double Fck { get; init; }
    /// <summary>fcd dhe fyd (MPa) të rregullave me të cilat u llogarit hekuri.</summary>
    public double Fcd { get; init; }
    public double Fyd { get; init; }
    /// <summary>Hapësira e lirë më e vogël mes shufrave (mm), rregulli RH-06.</summary>
    public double MinClear { get; init; } = 25;
    /// <summary>Hapësira e lirë mesatare mes shtesave dhe rrjetës së tyre (EC2 8.2(2)), për çdo grup shtesash paralel me rrjetën.</summary>
    public IEnumerable<(SlabSet Set, (double D, double S) Mesh, double Free, double Lim, int Panel)> Tight
    {
        get
        {
            foreach (var x in Sets.Where(x => x.Role == SlabSet.Extra && !x.Bent && x.Count > 2 && x.S > 0 && x.Panel >= 0 && x.Panel < Panels.Count))
            {
                var pd = Panels[x.Panel]; int j = Math.Abs(pd.W[0].Dot(x.W)) > 0.999 ? 0 : Math.Abs(pd.W[1].Dot(x.W)) > 0.999 ? 1 : -1; if (j < 0) continue; var m = x.Layer == SlabLayer.Top ? pd.Top[j] : pd.Bot[j]; if (m.D <= 0 || m.S <= 0) continue;
                double pitch = 1 / (1 / m.S + 1 / x.S); yield return (x, m, pitch - Math.Max((m.D + x.Dia) / 2, x.S < m.S - 1 ? x.Dia : 0), Math.Max(Math.Max(m.D, x.Dia), MinClear), x.Panel);
            }
        }
    }
    /// <summary>Projektimi i programit, kur ky ka grupe me dorë; null = pa ndryshime grupesh.</summary>
    public SlabFloorDesign? Auto { get; init; }
    public List<string> Warnings { get; } = new();
    /// <summary>Kontrollet e veçanta të një solete (muri ose kolona mbi të, shkalla, përdredhja e traut…), përveç atyre të rrjetave dhe shpimit.</summary>
    public List<(PlanSheet.SlabEl S, Checks.CheckLine Line)> Own { get; } = new();
    /// <summary>Kontrolli i veçantë; kur nuk kalon del edhe te paralajmërimet e fletës.</summary>
    internal void Check(PlanSheet.SlabEl s, Checks.CheckLine l)
    {
        if (Own.Any(x => x.S == s && x.Line == l)) return;
        Own.Add((s, l)); if (!l.Ok) Warnings.Add($"Soleta {(s.Mark.Length > 0 ? s.Mark : s.Type)}: {l.Line}: {l.Fix}.");
    }
    /// <summary>Shënimet e veçanta të katit (soleta pa trarë, transferuese, brezat dhe prerja).</summary>
    public List<string> Notes { get; } = new();
    public bool Raft => Fl.Lowest && Fl.Slabs.Any(s => s.Kind == SlabKind.Raft);
    public bool Flat => Panels.Any(p => p.Flat);
    public bool Transfer => Panels.Any(p => p.Transfer);
    /// <summary>Kufijtë ndërmjet zonave të radierit ose të soletës pa trarë mbi dy rrjeta aksesh.</summary>
    public List<SlabCut> Cuts { get; } = new();
    /// <summary>Radieri: presioni neto i tokës (kN/m²) dhe kalorësit.</summary>
    public double Q { get; set; }
    public RaftChair? Chair { get; set; }
    public double Weight => (Sets.Sum(s => s.Weight) + Punch.Sum(z => z.Weight) + (Chair?.Weight ?? 0)) * Fl.Copies;
}

/// <summary>
/// Armimi i soletave monolite sipas EC2 (Urimi):
/// - panelet merren nga plani i strukturave (K-SP): zonat ndërmjet trarëve, mureve dhe kolonave;
/// - mbështetjet: tra/mur në perimetër (skaj i mbështetur), vazhdim mbi tra/mur te paneli tjetër, skaj i lirë, hapje;
/// - ngarkesa pEd = 1.35·(25·h + G2) + 1.5·Q, shpërndarja në dy drejtimet nga barazimi i uljeve (Marcus/Grashof:
///   α = 5 / 2 / 1 për asnjë / një / dy skaje të vazhduara, konsoli 48); λ &gt; 2 → një drejtim;
/// - momentet: hapësira pl²/8, /11, /16; mbështetjet e vazhduara pl²/11, /16; konsoli pl²/2 + ngarkesa e skajit (parapeti);
/// - As nga momentet (EC2 6.1), ≥ As,min (9.2.1.1), drejtimi dytësor ≥ 20% (9.3.1.1(2)), rrjeta minimale Ø8/20;
///   kërkesat e MIDAS (Req.AsBot/AsTop [X, Y]) merren kur janë më të mëdha;
/// - rrjeta e poshtme dhe e sipërme nga tra në tra (Urimi), me këmbë në skajet e lira dhe te hapjet, rrjeta e sipërme me
///   kthesë poshtë te trarët anësorë dhe me mbivendosje lap/2 përtej trarëve të vazhduar;
/// - shtesat e sipërme mbi mbështetjet ku momenti kalon rrjetën, 0.25·ln nga faqja në të dy anët;
/// - shufrat rreth hapjeve (2Ø12 në çdo anë, L = brinja + 2·lbd);
/// - radieri: rrjeta minimale në të dy shtresat (shtesat nga momentet e MIDAS, K-TH-03).
/// </summary>
public static class SlabDesign
{
    const double G = 100;
    /// <summary>Gjurmimi (vetëm për kontroll): rreshtat e çdo paneli me skajet e tyre.</summary>
    public static List<string>? Trace;

    static readonly Regex TransferRx = new(@"TRANSFER", RegexOptions.IgnoreCase);

    /// <summary>Grupimi i koordinatave (qendrat e kolonave) në vija me tolerancë; mesataret e renditura.</summary>
    static List<double> Cluster(IEnumerable<double> xs, double tol = 400)
    {
        var res = new List<List<double>>();
        foreach (var x in xs.OrderBy(v => v))
            if (res.Count > 0 && x - res[^1][^1] <= tol) res[^1].Add(x); else res.Add(new List<double> { x });
        return res.Select(g => g.Average()).ToList();
    }

    /// <summary>Lloji i ndryshimeve me dorë në vk_manual.json (çelësi = id e soletës).</summary>
    public const string Kind = "soletë";

    public static bool Designable(SlabKind k) => k is SlabKind.Solid or SlabKind.Other or SlabKind.Raft or SlabKind.Pool or SlabKind.Ramp;

    /// <param name="want">Vetëm këto plane (kontrolli i disa elementeve); null = të gjitha.</param>
    public static List<SlabFloorDesign> Run(VkProject p, Urim r, List<string>? log = null, Func<PlanSheet.Floor, bool>? want = null)
    {
        r = r.For(p.Info);
        var res = new List<SlabFloorDesign>();
        var fls = PlanSheet.Floors(p, r).Where(fl => fl.Slabs.Any(s => Designable(s.Kind)) && (want is null || want(fl))).ToList();
        var fds = new SlabFloorDesign[fls.Count]; var down = new Lazy<Dictionary<string, double>>(() => Down(p, r)); foreach (var fl in fls) fl.Down = down;
        // katet janë të pavarura nga njëri-tjetri: projektohen paralelisht (gjurmimi i do me radhë)
        if (Trace is not null)
            for (int i = 0; i < fls.Count; i++) { Trace.Add("== " + PlanSheet.ViewTitle(fls[i])); fds[i] = Floor(p, fls[i], r); }
        else Parallel.For(0, fls.Count, i => fds[i] = Floor(p, fls[i], r));
        foreach (var fd in fds)
        {
            var fl = fd.Fl;
            if (fd.Sets.Count == 0) continue;
            res.Add(fd);
            log?.Add($"Soletat {PlanSheet.ViewTitle(fl).Replace("PLANI I STRUKTURAVE ", "").Replace("PLANI I THEMELEVE ", "")}: " +
                     $"{fd.Panels.Count} panele, {fd.Sets.Count} pozicione, {fd.Weight:0} kg");
        }
        return res;
    }

    /// <summary>Lap me Next ≥ 0 = bashkimi me soletën tjetër pa tra ose mur poshtë; Step = fqinji është në tjetër kuotë; Rib = pas mbështetjes ka soletë me traveta në të njëjtën kuotë; Deep = shufra hyn në një tra ose mur paralel me të.</summary>
    sealed record EndInfo(SlabEnd K, P2 Face, P2 Far, P2 Tip, int Next, bool Step = false, PlanSheet.SlabEl? Rib = null, bool Deep = false) { public bool Joint => K == SlabEnd.Lap && Next >= 0; }
    /// <summary>Hapësira e një vije nga mbështetja në mbështetje, edhe nëpër bashkimet pa tra (Thru = panelet që kalon): Kind "hapësirë", "konsol" ose "pa"; Side = skaji ku soleta pas bashkimit mbahet anash, sa larg është mbështetja (0 = jo).</summary>
    sealed record Run1(string Kind, double Ln, EndInfo A, EndInfo B, List<int> Thru, bool Step = false) { public EndInfo E(int k) => k == 0 ? A : B; public double[] Side { get; init; } = new double[2]; }
    static readonly EndInfo Nothing = new(SlabEnd.Free, default, default, default, -1);
    /// <summary>Kufiri i zonave (<see cref="EndInfo.Next"/>): shufra kalon me l0 të plotë, ose ndalet te kufiri.</summary>
    const int LapFull = -2, LapStop = -3;
    sealed record Line(double T, P2 A, P2 B, EndInfo EA, EndInfo EB);

    /// <summary>Skaji i lirë i një muri: pika, drejtimi përjashta, mbështetja (ose skaji i soletës) përpara, dera deri te muri tjetër në të njëjtin aks (0 = nuk ka).</summary>
    sealed record WallTip(P2 E, P2 O, double L, bool Span, double Door, P2 W, int J, bool Straight);

    /// <summary>Një mur që mban soletën pa trarë ose që ngrihet mbi radier: aksi, shtesat pingul me të (<see cref="W"/>, rreshtat T0…T1) dhe hapësirat në dy anët.</summary>
    sealed class WallLine
    {
        public required PlanSheet.CutEl At { get; init; }
        public P2 A { get; init; }
        public P2 U { get; init; }
        public P2 W { get; init; }
        public double Len { get; init; }
        public double T { get; init; }
        /// <summary>Sa kalojnë shtesat përtej fillimit dhe fundit të murit (mm).</summary>
        public double E0 { get; init; }
        public double E1 { get; init; }
        public int J { get; init; }
        public bool Along { get; init; }
        public double T0 { get; init; }
        public double T1 { get; init; }
        public (double L, bool Span) Sa { get; init; }
        public (double L, bool Span) Sb { get; init; }
        public double Far => Math.Max(Sa.Span ? Sa.L : 0, Sb.Span ? Sb.L : 0);
        public List<WallTip> Tips { get; } = new();
    }

    const string WallNote = " Fundi i lirë dhe qoshja e murit: punon copa 1.5d nga nyja, β = 1.35 / 1.20 (DIN EN 1992-1-1/NA, 6.4.3).";
    static P2 Norm(P2 w) => w.Canon;

    /// <summary>Elementet e soletave që armohen bashkë te ky plan.</summary>
    internal static IEnumerable<Element> Els(VkProject p, PlanSheet.Floor fl) { var ids = fl.Slabs.Where(s => Designable(s.Kind)).Select(s => s.Id).ToHashSet(); return p.Elements.Where(e => ids.Contains(e.Id)); }

    /// <summary>Projektimi i katit me armimin me dorë të inxhinierit mbi të.</summary>
    public static SlabFloorDesign Floor(VkProject p, PlanSheet.Floor fl, Urim r)
    {
        var hands = SlabHand.Of(p, fl); var fd = Auto(p, fl, r, hands); return hands.Count == 0 ? fd : SlabHand.Apply(fd, hands.Select(h => h.Hand).ToList(), r);
    }

    /// <summary>Projektimi i programit; nga armimi me dorë merren vetëm rrjetat dhe këndet e paneleve.</summary>
    public static SlabFloorDesign Auto(VkProject p, PlanSheet.Floor fl, Urim r, IReadOnlyList<(HandSlab Hand, PlanSheet.SlabEl Slab)>? hands = null)
    {
        var fd = Make(p, fl, r, hands, null); if (r.ExtraDiaMax <= 0) return fd;
        // pak diametra shtesash në një fletë (RS-21): n diametrat që e rrisin më pak hekurin e shtresës; kur rritja del e madhe, një diametër më shumë
        var many = fd.Sets.Where(x => x.Role == SlabSet.Extra).GroupBy(x => x.Layer).Where(g => g.Select(x => x.Dia).Distinct().Count() > r.ExtraDiaMax).ToDictionary(g => g.Key, g => g.ToList()); if (many.Count == 0) return fd;
        double All(SlabFloorDesign f, SlabLayer ly) => f.Sets.Where(x => x.Layer == ly).Sum(x => x.Weight); int Low(SlabFloorDesign f) => f.Needs.Count(x => x.Prov < x.Need - 0.5);
        for (int n = r.ExtraDiaMax; n <= r.ExtraDiaMax + 1; n++)
        {
            var few = many.Where(g => g.Value.Select(x => x.Dia).Distinct().Count() > n).ToDictionary(g => g.Key, g => SlabExtras.Few(g.Value.GroupBy(x => x.Dia).Select(x => (x.Key, x.Sum(y => y.Weight))).ToList(), n)); if (few.Count == 0) break;
            var f = Make(p, fl, r, hands, few); if (Low(f) <= Low(fd) && few.Keys.All(ly => All(f, ly) <= All(fd, ly) * (1 + r.ExtraDiaMore))) return f;
        }
        return fd;
    }

    /// <summary>Projektimi i katit; <paramref name="limit"/> = diametrat e vetëm të shtesave për shtresë.</summary>
    static SlabFloorDesign Make(VkProject p, PlanSheet.Floor fl, Urim r, IReadOnlyList<(HandSlab Hand, PlanSheet.SlabEl Slab)>? hands, IReadOnlyDictionary<SlabLayer, double[]>? limit)
    {
        (double D, int Per) Extra(SlabLayer ly, double x, double sp, double mesh, IReadOnlyList<double> dias, double h) =>
            limit?.GetValueOrDefault(ly) is { } f && f.Where(d => dias.Contains(d) || d <= h / 10).ToArray() is { Length: > 0 } own ? SlabExtras.Choose(x, sp, mesh, own, Array.Empty<int>(), h, r.MinClearSpacing) : SlabExtras.Choose(x, sp, mesh, dias, r.ExtraDia, h, r.MinClearSpacing);
        r = r.Of(Els(p, fl)); var fd = new SlabFloorDesign { Fl = fl, Concrete = r.Concrete ?? "", Fck = r.Fck, Fcd = r.Fcd, Fyd = r.Fyd, MinClear = r.MinClearSpacing };
        List<HandSlabPanel> HandsOf(PlanSheet.SlabEl s, PlanSheet.PanelArea a) => hands is null || hands.Count == 0 ? new() : hands.Where(h => h.Slab == s).SelectMany(h => h.Hand.Panels).Where(q => q.At is not { } at || a.Contains(at)).OrderBy(q => q.At is null ? 0 : 1).ToList();
        // kolonat e transferuara (mbi soletë, pa kolonë poshtë) nuk janë mbështetje: shufrat kalojnë poshtë tyre
        var obstacles = fl.Supports;
        var obsBox = obstacles.Select(o => Geo.BoundsOf(o)).ToList();
        // radieri pa forca nga MIDAS: N paraprake nga zbritja e ngarkesave të planeve (G + Q, × SlsFactor për gjendjen kufitare)
        var early = fl.Slabs.Any(s => s.Kind == SlabKind.Raft) ? Early(p, fl, r) : new();
        // muret me forca nga MIDAS: N e tyre te këmba (pa tërmet) dhe ajo e shfrytëzimit zënë vendin e zbritjes së ngarkesave
        // pilotat që mbajnë një radier, me ngarkesën e secilës (reaksionet e MIDAS-it ose ngarkesat e planeve)
        Dictionary<string, Analysis.PileAct>? pileActs = null; var pilesOf = new Dictionary<string, List<(Element E, P2 At, double D, Analysis.PileAct Act)>>();
        List<(Element E, P2 At, double D, Analysis.PileAct Act)> PilesUnder(PlanSheet.SlabEl s)
        {
            if (pilesOf.TryGetValue(s.Id, out var l)) return l; l = pilesOf[s.Id] = new(); if (s.Kind != SlabKind.Raft || p.Elements.FirstOrDefault(e => e.Id == s.Id) is not { } raft) return l;
            foreach (var e in Edit.PlanEdit.PilesOf(p, raft)) { pileActs ??= Analysis.PileDemand.Of(p, r); if (pileActs.TryGetValue(e.Id, out var a)) l.Add((e, e.P2.XY, e.B, a)); } return l;
        }
        var serveW = new Dictionary<string, double>(); double raftOver = r.SpectrumQ > 1.5 ? Math.Max(1, r.RaftOver) : 1;
        if (early.Count > 0 && p.Results is { Walls.Count: > 0 } wallF)
        {
            early = new(early); foreach (string id in fl.Cuts.Where(c => !c.Column && c.Holds).Select(c => c.Id).Distinct()) if (Analysis.WallDemand.Foot(wallF, new[] { (id, (Func<P2, P2, double>?)null) }, 1) is { } wn) { early[id] = Math.Max(0, wn.Dead); serveW[id] = Math.Max(0, wn.Serve); }
        }
        // kolonat dhe muret që nisen mbi soletë
        var (plantedN, wallN) = SlabFeet.Loads(p, fl, r);
        bool Bears(PlanSheet.CutEl q) => q.Rest is { } w && wallN(w) > 1.5 * 1.35 * 25 * w.T * w.H / 1e6;
        var preN = new HashSet<string>();
        var supCols = fl.Cuts.Where(c => c.Column && c.Holds).Select(c => { if (c.N > 0 || early.GetValueOrDefault(c.Id) is not (> 0 and var n)) return c; preN.Add(c.Id); return c with { N = n }; }).ToList();
        var wallPolys = fl.Cuts.Where(c => !c.Column && c.Holds).Select(c => (IReadOnlyList<P2>)c.Poly).Concat(fl.HeldWalls).ToList();
        bool Touch(PlanSheet.CutEl c)
        {
            var cb = Geo.BoundsOf(c.Poly);
            double rr = Math.Max(cb.W, cb.H) / 2 + 150;
            return fl.Beams.Any(b => !b.Free && (Geo.Inside(b.Poly, c.C) || Geo.DistToPoly(b.Poly, c.C) < rr));
        }
        // kolona brenda murit ose e ngjitur me të: soletën e mban muri
        bool InWall(PlanSheet.CutEl c) { var cb = Geo.BoundsOf(c.Poly); return wallPolys.Any(w => Geo.Inside(w, c.C) || Geo.DistToPoly(w, c.C) < Math.Max(cb.W, cb.H) / 2 + 50); }
        // kolona ku trarët dalin në dy ose më shumë drejtime: soleta mbështetet te trarët, jo te kolona; me një tra të vetëm anët e tjera shpohen
        bool Carried(PlanSheet.CutEl c)
        {
            if (InWall(c)) return true; if (!Touch(c)) return false; var cb = Geo.BoundsOf(c.Poly); double rr = Math.Max(cb.W, cb.H) / 2 + 400; var arms = new List<P2>();
            foreach (var b in fl.Beams.Where(b => !b.Free && (Geo.Inside(b.Poly, c.C) || Geo.DistToPoly(b.Poly, c.C) < rr - 250)))
            {
                var u = Enumerable.Range(0, b.Poly.Count).Select(i => b.Poly[(i + 1) % b.Poly.Count] - b.Poly[i]).MaxBy(e => e.Len).Unit;
                foreach (var d in new[] { u, u * -1 }) if (b.Poly.Max(q => (q - c.C).Dot(d)) > rr && !arms.Any(a => a.Dot(d) > 0.87)) arms.Add(d);
            }
            return arms.Count >= 2;
        }
        // e vetmja kolonë brenda soletës që nuk prek as tra as mur
        PlanSheet.CutEl? Alone(PlanSheet.SlabEl sl) => supCols.Where(c => Geo.Inside(sl.Outer, c.C) && !Touch(c) && !InWall(c)).ToList() is { Count: 1 } one ? one[0] : null;
        // trarët dhe muret tërthor si vija mbështetjeje të soletës pa trarë: largësia nga kolona te aksi i tyre (muri në vijë me kolonën nuk merret: skaji i tij nuk e mban gjithë shiritin)
        double ToLine(PlanSheet.SlabEl sl, P2 at, P2 dir)
        {
            double best = double.NaN; var edge = PlanSheet.RayAll(sl.Outer, at, dir).Select(q => (q - at).Dot(dir)).Where(t => t > 1).DefaultIfEmpty(1e9).Min();
            foreach (var o in fl.Beams.Where(b => !b.Free).Select(b => (IReadOnlyList<P2>)b.Poly).Concat(wallPolys))
                if (PlanSheet.RayAll(o, at, dir).Select(q => (q - at).Dot(dir)).Where(t => t > 1).OrderBy(t => t).ToList() is { Count: >= 1 } hits && (hits.Count < 2 || hits[1] - hits[0] < 1200) && hits[0] < edge && !(hits[0] >= best)) best = hits.Count > 1 ? (hits[0] + hits[1]) / 2 : hits[0];
            return best;
        }
        // soletë pa trarë: ≥ 2 kolona mbajtëse brenda saj që nuk takojnë asnjë tra (EC2 9.4)
        var flatSlabs = fl.Slabs.Where(sl => sl.Kind is SlabKind.Solid or SlabKind.Other
                                             && (supCols.Count(c => Geo.Inside(sl.Outer, c.C) && !Touch(c) && !InWall(c)) >= 2 || Alone(sl) is { } && sl.Id.Length > 0 && PlanSheet.PanelAreas(fl, obstacles, only: sl.Id).Count == 1)).ToHashSet();
        // soletë transferuese: mban kolona që nuk vazhdojnë poshtë (ose tipi "transfer…")
        var transferSlabs = fl.Slabs.Where(sl => Designable(sl.Kind) && sl.Kind != SlabKind.Raft
                                                 && (fl.Cuts.Any(c => c.OnSlab && Geo.Inside(sl.Outer, c.C)) || flatSlabs.Contains(sl) && fl.Cuts.Any(c => Bears(c) && Geo.Inside(sl.Outer, c.C)) || TransferRx.IsMatch(sl.Type))).ToHashSet();
        // rampat me pjerrësi të njohur armohen në fletët K-RA (RampDesign): këtu vetëm shënimi
        var ownRamps = fl.Slabs.Where(sl => sl.Kind == SlabKind.Ramp && p.Elements.FirstOrDefault(e => e.Id == sl.Id) is { } re && RampDesign.IsRamp(re)).ToHashSet();
        foreach (var sl in ownRamps)
            fd.Notes.Add($"Rampa {(sl.Mark.Length > 0 ? sl.Mark : "R")} ({sl.Type}): armimi në fletët K-RA (skema tërthore/gjatësore, gjunjët, skaji i lirë).");
        // pishinat (fundi + 4 mure) armohen në fletët K-PI (PoolDesign, EN 1992-3)
        var ownPools = fl.Slabs.Where(sl => sl.Kind == SlabKind.Pool && p.Elements.FirstOrDefault(e => e.Id == sl.Id) is { } pe && PoolDesign.IsPoolSlab(pe)
                                            && pe.Rebar.Count == 0 && PoolDesign.Why(p, pe).Length == 0).ToHashSet();
        foreach (var sl in ownPools)
            fd.Notes.Add($"Pishina {(sl.Mark.Length > 0 ? sl.Mark : "P")} ({sl.Type}): armimi i fundit dhe i mureve në fletët K-PI (EN 1992-3).");
        if (fl.Slabs.Any(sl => PlanSheet.IsJoist(sl.Kind)))
            fd.Notes.Add("Soletat me traveta (ST): brinjët, monkonat, brinjët shpërndarëse dhe rrjeta e shtresës në fletët K-ST.");
        var areas = PlanSheet.PanelAreas(fl, obstacles, ramps: true).Where(x => Designable(x.P.S.Kind) && !ownRamps.Contains(x.P.S) && !ownPools.Contains(x.P.S)).ToList();
        // radieri dhe soleta pa trarë: një panel i vetëm (shufrat nga skaji në skaj, nën/mbi kolonat)
        areas = areas.Where(x => x.P.S.Kind != SlabKind.Raft && !flatSlabs.Contains(x.P.S)
                                 || areas.Where(y => y.P.S == x.P.S).MaxBy(y => y.A.Cells.Count) == x).ToList();
        // zonat e tyre sipas këndit të kolonave dhe akseve: secila panel më vete, me drejtimet e veta
        var zones = new Dictionary<int, (List<P2> Poly, List<int> Group, List<List<P2>> Cuts)>();
        void Zoned(PlanSheet.Panel pn, PlanSheet.PanelArea pa, List<(PlanSheet.Panel P, PlanSheet.PanelArea A)> to)
        {
            var s = pn.S; var own = hands?.Where(h => h.Slab == s && h.Hand.Cuts is not null).Select(h => h.Hand.Cuts).LastOrDefault();
            var (zs, cuts) = SlabZones.Of(s, fl.Cuts.Where(c => c.Holds), p.Grids.Where(g => fl.Tower.Length == 0 || g.Tower.Length == 0 || g.Tower == fl.Tower), own);
            fd.Cuts.AddRange(cuts.Select(q => new SlabCut(s, q, own is not null)));
            if (zs.Count == 1)
            {
                to.Add((zs[0].Ang is { } g && SlabZones.Turn(g, SlabHand.Deg(pn.Dir)) > 1 ? pn with { Dir = SlabZones.Dir(g) } : pn, pa)); return;
            }
            // gjithë pjesët e pllakës (muret e ndajnë rasterin), jo vetëm më e madhja
            int nx = pa.Mask.GetLength(0), ny = pa.Mask.GetLength(1); var free = new bool[nx, ny];
            Geo.Raster(free, pa.Origin, G, s.Outer, true); foreach (var o in s.Holes.Concat(obstacles.Where((_, i) => obsBox[i].Overlaps(Geo.BoundsOf(s.Outer))))) Geo.Raster(free, pa.Origin, G, o, false);
            var group = Enumerable.Range(to.Count, zs.Count).ToList();
            foreach (var z in zs)
            {
                var mask = new bool[nx, ny]; Geo.Raster(mask, pa.Origin, G, z.Poly, true); var cells = new List<P2>();
                for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) if (mask[i, j] &= free[i, j]) cells.Add(new P2(pa.Origin.X + (i + 0.5) * G, pa.Origin.Y + (j + 0.5) * G));
                // poli: pika më larg skajeve, mbështetjeve dhe kufirit
                var near = obstacles.Where((_, i) => obsBox[i].Overlaps(Geo.BoundsOf(z.Poly))).Concat(s.Holes).ToList(); double Room(P2 q) => near.Select(o => Geo.DistToPoly(o, q)).Append(Geo.DistToPoly(z.Poly, q)).Min();
                var pole = cells.Where((_, i) => i % 37 == 0).DefaultIfEmpty(Geo.Centroid(z.Poly)).MaxBy(Room); var area = new PlanSheet.PanelArea { Origin = pa.Origin, G = G, Mask = mask, Cells = cells };
                zones[to.Count] = (z.Poly, group, cuts); to.Add((pn with { Pole = pole, Dir = z.Ang is { } g ? SlabZones.Dir(g) : pn.Dir, Area = area }, area));
            }
        }
        // çdo kolonë ose mur i takon një zone të vetme; pa zona gjithë pllaka
        bool Mine(int pi, P2 q) => !zones.TryGetValue(pi, out var z) || z.Group.MinBy(k => Geo.Inside(zones[k].Poly, q) ? 0 : Geo.DistToPoly(zones[k].Poly, q)) == pi;
        bool First(int pi) => !zones.TryGetValue(pi, out var z) || z.Group[0] == pi;
        // dritat ndërmjet vijave të mbështetjes përgjatë w, dhe largësia e vërtetë nga çdo kolonë te më e afërta brenda ±45° nga w: kur
        // kolonat nuk janë në një rrjetë (dy rrjeta me kënd, kufiri i zonave), vijat e projektuara bien dendur dhe hapësira do të dilte më e vogël.
        // Dy kolona janë fqinje kur asnjë tjetër nuk bie në rrethin me diametër largësinë e tyre
        // muri që mban pllakën para asaj kolone (në rreze, ose më afër se ajo brenda ±45°): mbështetja tjetër është muri
        bool Wall(P2 o, P2 dir, P2 v, double d) => wallPolys.Any(q => PlanSheet.RayAll(q, o, v).Any(h => (h - o).Dot(v) is > 0 and var t && t < d)
            || Enumerable.Range(0, q.Count).Any(i => { var a = q[i]; var b = q[(i + 1) % q.Count]; int n = Math.Max(1, (int)((b - a).Len / 300));
                return Enumerable.Range(0, n).Any(k => { var x = a + (b - a) * ((double)k / n) - o; return x.Dot(dir) > 300 && Math.Abs(x.Dot(dir.Perp)) <= x.Dot(dir) && x.Len < d; }); }));
        List<double> Spans(int pi, P2 w, IEnumerable<double> at, List<PlanSheet.CutEl> cols)
        {
            var pos = Cluster(at); var res = pos.Zip(pos.Skip(1), (a, b) => b - a).Where(x => x >= 1500).ToList(); int lines = res.Count;
            var mine = cols.Where(c => Mine(pi, c.C)).ToList();
            foreach (var a in mine) foreach (var dir in new[] { w, w * -1 })
            {
                var next = cols.Where(c => c != a && (c.C - a.C).Dot(dir) > 300 && Math.Abs((c.C - a.C).Dot(w.Perp)) <= (c.C - a.C).Dot(dir)).MinBy(c => (c.C - a.C).Len); if (next is null) continue;
                var v = (next.C - a.C).Unit; double d = (next.C - a.C).Len; if (d is >= 1500 and <= 12000 && !res.Take(lines).Any(x => Math.Abs(x - d) <= 0.03 * d) && !Wall(a.C, dir, v, d) && !cols.Any(c => c != a && c != next && (a.C - c.C).Dot(next.C - c.C) <= 0.02 * d * d)) res.Add(d);
            }
            return res;
        }
        // shiritat konsolë të lakuar (ballkon rreth një skaji organik): ndahen sipas segmentit të trarit/murit më të afërt
        var bands = new HashSet<int>();
        {
            var sup = fl.Beams.Where(b => !b.Free).Select(b => (IReadOnlyList<P2>)b.Poly).Concat(fl.Cuts.Where(c => !c.Column && !c.Free && c.Rest is null).Select(c => (IReadOnlyList<P2>)c.Poly)).Concat(fl.HeldWalls).ToList();
            var outAreas = new List<(PlanSheet.Panel P, PlanSheet.PanelArea A)>();
            foreach (var x in areas)
            {
                if (x.P.S.Kind == SlabKind.Raft || flatSlabs.Contains(x.P.S)) { Zoned(x.P, x.A, outAreas); continue; }
                var parts = x.P.S.Kind == SlabKind.Raft || flatSlabs.Contains(x.P.S) ? null : SplitBand(x.P, x.A, sup);
                if (parts is null) { outAreas.Add(x); continue; }
                foreach (var pp in parts) { bands.Add(outAreas.Count); outAreas.Add(pp); }
            }
            areas = outAreas;
        }
        double fck = r.Fck, fyk = r.Fyk;
        var elems = p.Elements.Where(e => e.Id.Length > 0).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());

        bool InObs(P2 q) { for (int i = 0; i < obstacles.Count; i++) { var b = obsBox[i]; if (q.X >= b.MinX && q.X <= b.MaxX && q.Y >= b.MinY && q.Y <= b.MaxY && Geo.Inside(obstacles[i], q)) return true; } return false; }
        // qeliza me qendër fiks te faqja e traut ose murit: vija që niset prej saj nuk e sheh atë mbështetje dhe do dukej konsol
        bool OnFace(P2 q) { for (int i = 0; i < obstacles.Count; i++) if (obsBox[i].Inflate(2) is var b && q.X >= b.MinX && q.X <= b.MaxX && q.Y >= b.MinY && q.Y <= b.MaxY && Geo.DistToPoly(obstacles[i], q) < 1.5) return true; return false; }
        PlanSheet.SlabEl? SlabAt(P2 q) => fl.Slabs.Where(s => Geo.Inside(s.Outer, q) && !s.Holes.Any(h => Geo.Inside(h, q)))
                                                  .OrderBy(s => Math.Abs(Geo.Area(s.Outer))).FirstOrDefault();
        int PanelAt(P2 q) => areas.FindIndex(a => a.A.Contains(q));
        double Cover(PlanSheet.SlabEl s) => s.Kind == SlabKind.Raft ? p.Info.CoverFoundation : p.Info.CoverSlab;

        // kuotat e dy soletave ndryshojnë më shumë se sa kthehet një shufër (rampat shihen te fletët e tyre)
        bool Off(P2 a, P2 b) => SlabAt(a) is { } sa && SlabAt(b) is { } sb && sa.Kind != SlabKind.Ramp && sb.Kind != SlabKind.Ramp && Math.Abs(sa.Z - sb.Z) > 50;

        // ---- skaji i dritës: çfarë ka në faqe dhe përtej saj ----
        EndInfo Resolve(P2 face, P2 dout, bool gap = false)
        {
            bool sup = false;
            for (int i = 0; i < obstacles.Count && !sup; i++)
                if (obsBox[i].Inflate(5).Overlaps(new Box(face.X, face.Y, face.X, face.Y)) && Geo.DistToPoly(obstacles[i], face) < 3) sup = true;
            if (!sup && !gap)
            {
                // skaji i soletës pak para trarit/murit (boshllëk ≤ 8 cm në model): mbështetje nga faqja e tij
                double near = double.MaxValue;
                for (int i = 0; i < obstacles.Count; i++)
                {
                    if (!obsBox[i].Inflate(100).Overlaps(new Box(face.X, face.Y, face.X, face.Y))) continue;
                    foreach (var h in PlanSheet.RayAll(obstacles[i], face, dout)) { double t = (h - face).Dot(dout); if (t > 0.5 && t < near) near = t; }
                }
                if (near <= 80)
                {
                    var e = Resolve(face + dout * near, dout, true);
                    if (e.K is SlabEnd.Edge or SlabEnd.Cont or SlabEnd.Lip) return e with { Face = face };
                }
            }
            if (!sup)
            {
                bool hole = fl.Slabs.Any(s => s.Holes.Any(h => Geo.DistToPoly(h, face) < 3));
                if (!hole)
                {
                    // shkallë ndërmjet soletave (p.sh. ballkoni −0.15 ngjitur me soletën): shufrat vazhdojnë te paneli tjetër
                    foreach (var dd in new[] { 60.0, 160 })
                    {
                        var pr = face + dout * dd;
                        if (InObs(pr)) break;
                        // qelizat e panelit dalin pak jashtë skajit me hark: vazhdim vetëm kur aty ka vërtet soletë
                        if (SlabAt(pr) is null) continue;
                        int n = PanelAt(pr);
                        if (n >= 0) return new EndInfo(SlabEnd.Lap, face, face, face, n, Off(face - dout * 60, pr));
                    }
                }
                return new EndInfo(hole ? SlabEnd.Hole : SlabEnd.Free, face, face, face, -1);
            }
            // kalimi nëpër mbështetjen (trarë dhe mure që takohen): dalja e fundit
            var q = face; double wide = Math.Max(1200, 1.5 * fl.Beams.Where(b => Geo.Inside(b.Poly, face + dout * 40)).Select(b => b.W).DefaultIfEmpty().Max());   // trarët e gjerë 120 cm priten tërthor
            for (int it = 0; it < 8; it++)
            {
                var x = q + dout * (it == 0 ? 4 : 2);   // mbështetja njihet deri 3 mm larg skajit të soletës
                double best = -1;
                for (int i = 0; i < obstacles.Count; i++)
                {
                    var b = obsBox[i];
                    if (x.X < b.MinX || x.X > b.MaxX || x.Y < b.MinY || x.Y > b.MaxY || !Geo.Inside(obstacles[i], x)) continue;
                    double near = double.MaxValue;
                    foreach (var h in PlanSheet.RayAll(obstacles[i], x, dout)) { double t = (h - x).Dot(dout); if (t > 0.5 && t < near) near = t; }
                    if (near < double.MaxValue) best = Math.Max(best, near);
                }
                if (best < 0) break;
                q = x + dout * best;
                if ((q - face).Len > wide) break;
            }
            // muri paralel me shufrën (shufra hyn në fundin e tij): mbështetje anësore me gjerësi të zakonshme
            if ((q - face).Len > wide) return new EndInfo(SlabEnd.Edge, face, face + dout * 250, face + dout * 250, -1, Deep: true);
            var far = q; PlanSheet.SlabEl? rib = null;
            foreach (var dd in new[] { 60.0, 160, 260 })
            {
                var pr = far + dout * dd;
                if (InObs(pr)) continue;
                var s = SlabAt(pr);
                if (s is null) break;
                int n = PanelAt(pr);
                // qoshja e panelit fqinj pranë kolonës (qelizat e rrjetës nuk arrijnë deri te faqja): kërko anash
                for (int k = 1; n < 0 && k <= 4; k++)
                {
                    var side = dout.Perp * (k % 2 == 1 ? 1 : -1) * (100 * ((k + 1) / 2));
                    if (!InObs(pr + side) && SlabAt(pr + side) == s) n = PanelAt(pr + side);
                }
                // soleta përtej në tjetër kuotë: shufrat e secilës mbarojnë me këmbë në tra, jo drejt nëpër shkallën
                if (n >= 0) return Off(face - dout * 60, pr) ? new EndInfo(SlabEnd.Edge, face, far, far, n, true) : new EndInfo(SlabEnd.Cont, face, far, far, n);
                if (PlanSheet.IsJoist(s.Kind) && Math.Abs((SlabAt(face - dout * 60)?.Z ?? s.Z) - s.Z) <= 50) rib = s;
                if (!Designable(s.Kind)) break;
                // buza e ngushtë e soletës përtej mbështetjes (pa panel): deri te skaji i saj
                double tip = double.MaxValue;
                foreach (var o in obstacles.Concat(fl.Slabs.SelectMany(x => x.Holes.Prepend(x.Outer))))
                    foreach (var h in PlanSheet.RayAll(o, pr, dout)) { double t = (h - pr).Dot(dout); if (t > 1 && t < tip) tip = t; }
                if (tip < 1500) return new EndInfo(SlabEnd.Lip, face, far, pr + dout * tip, -1);
                break;
            }
            return new EndInfo(SlabEnd.Edge, face, far, far, -1, Rib: rib);
        }

        Line? LineAt(P2 o, P2 w, double t)
        {
            if (PlanSheet.ClearAlong(o, w, fl, obstacles) is not { } cl) return null;
            return new Line(t, cl.A, cl.B, Resolve(cl.A, w * -1), Resolve(cl.B, w));
        }

        bool InWallPast(EndInfo e, P2 d) => wallPolys.Any(q => Geo.Inside(q, e.Face + d * 40) || Geo.Inside(q, e.Far - d * 40));
        static bool Held(SlabEnd k) => k is SlabEnd.Edge or SlabEnd.Cont or SlabEnd.Lip;
        // kolonat dhe muret që nisen mbi soletë dhe paneli që i mban (muri te skaji: qelizat nuk arrijnë deri te buza)
        var feet = new Dictionary<PlanSheet.SlabEl, List<SlabFeet.Foot>>();
        List<SlabFeet.Foot> Feet(PlanSheet.SlabEl s) => feet.TryGetValue(s, out var got) ? got : feet[s] = SlabFeet.Of(fl.Cuts.Where(q => q.Rest is not null || q.OnSlab && q.Column && Geo.Inside(s.Outer, q.C)), s.H, plantedN, wallN).Where(f => SlabAt(f.At) == s).ToList();
        int FootPanel(P2 q) => PanelAt(q) is >= 0 and var i ? i : areas.FindIndex(a => a.A.Near(q, 150));

        // kapiteli efektiv: pjesa brenda konit 45° nga faqja e kolonës (lH ≤ hH)
        List<P2>? CapEff(PlanSheet.CutEl q)
        {
            if (q.Head is not { CapPoly: { } cp } h) return null;
            var cb = Geo.BoundsOf(h.Col); var kb = Geo.BoundsOf(cp);
            double lH = Math.Min(kb.W - cb.W, kb.H - cb.H) / 2;
            if (lH <= h.Cap.Depth + 1) return cp;
            return h.Cap.Round ? Geo.CirclePts(h.C, Math.Max(cb.W, cb.H) / 2 + h.Cap.Depth, 48)
                               : Geo.Offset(h.Col, Geo.Area(h.Col) > 0 ? -h.Cap.Depth : h.Cap.Depth);
        }

        // soleta pa trarë (EC2 Aneksi I): momenti i plotë i hapësirës M0 = p·l2·ln²/8 ndahet si te hapësira e skajit
        // (−0.70 / +0.52 / −0.26 M0); shiriti i kolonave (l_min/4 në çdo anë) merr 75% të negativit dhe 55% të pozitivit
        void FlatMoments(SlabPanelDesign pd, int pi)
        {
            var s = pd.P.S;
            pd.Flat = true;
            pd.Way = pd.Transfer ? "transferuese" : "pa trarë";
            double pE = pd.PEd + pd.PTr;
            var all = supCols.Where(c => Geo.Inside(s.Outer, c.C)).ToList(); if (all.Any(c => Mine(pi, c.C) && !Carried(c))) all.RemoveAll(Carried); var cols = all.Where(c => Mine(pi, c.C)).ToList();
            var l1 = new double[2];
            for (int j = 0; j < 2; j++)
            {
                var spans = Spans(pi, pd.W[j], cols.Select(c => c.C.Dot(pd.W[j])), all);
                // hapësira e skajit deri te trau ose muri
                foreach (var a in cols) foreach (var dir in new[] { pd.W[j], pd.W[j] * -1 })
                    if (ToLine(s, a.C, dir) is >= 1500 and var tl && !all.Any(b => (b.C - a.C).Dot(dir) is > 300 and var ab && ab < tl && Math.Abs((b.C - a.C).Dot(dir.Perp)) <= Math.Max(1000, 0.35 * ab))) spans.Add(tl);
                l1[j] = spans.Count > 0 ? spans.Max() : 0;
                pd.Ln[j] = l1[j];
                pd.Kind[j] = "pa trarë";
                pd.Ends[j, 0] = pd.Ends[j, 1] = SlabEnd.Free;
            }
            double lmin = l1.Where(x => x > 0).DefaultIfEmpty(6000).Min();
            pd.ColStrip = 0.5 * lmin;
            // ln nga faqja e mbështetjes: me kapitel, faqja e konit 45° (lH ≤ hH)
            double cAvg = cols.Count > 0 ? cols.Average(c =>
            {
                var b = Geo.BoundsOf(c.Poly); double cc = (b.W + b.H) / 2;
                if (CapEff(c) is { } ce) { var e = Geo.BoundsOf(ce); cc = Math.Max(cc, (e.W + e.H) / 2); }
                return cc;
            }) : 400;
            for (int j = 0; j < 2; j++)
            {
                double L1 = (l1[j] > 0 ? l1[j] : lmin) / 1000, L2 = (l1[1 - j] > 0 ? l1[1 - j] : lmin) / 1000;
                double ln = Math.Max(0.65 * L1, L1 - cAvg / 1000);
                double m0 = pE * L2 * ln * ln / 8, mPos = 0.52 * m0, mNeg = 0.70 * m0;
                pd.M0[j] = m0;
                double bcs = pd.ColStrip / 1000, bms = Math.Max(0.5, L2 - bcs);
                pd.MSpan[j] = Math.Max(r.FlatColPos * mPos / bcs, (1 - r.FlatColPos) * mPos / bms);
                pd.MSup[j, 0] = pd.MSup[j, 1] = r.FlatColNeg * mNeg / bcs;
                pd.MidTop[j] = (1 - r.FlatColNeg) * mNeg / bms;
                pd.Share[j] = 0.5;
            }
        }

        // radieri (soletë pa trarë e përmbysur, EC2 Aneksi I): ngarkesa = presioni neto i tokës q = max(ΣNEd/A, qmin) nga
        // poshtë, mbështetjet = kolonat dhe muret; M0 = q·l2·ln²/8, shiriti i kolonave merr FlatColNeg të momentit mbi
        // kolonë (shtesat poshtë) dhe FlatColPos të hapësirës (rrjeta e sipërme)
        void RaftMoments(SlabPanelDesign pd, int pi)
        {
            // presioni në shfrytëzim te skaji më i ngarkuar, pllaka e ngurtë: σ = N/A ± M·y/I + 25·h (EC7 6.5.2, 6.6.2)
            void Bearing(SlabPanelDesign pd, List<PlanSheet.CutEl> all)
            {
                var s = pd.P.S; double N = 0; P2 at = default; void Put(P2 c, double n) { N += n; at += c * n; }
                foreach (var c in all) Put(c.C, p.Elements.FirstOrDefault(e => e.Id == c.Id)?.Req is { Foot: > 0 } q ? q.Serve(r.SlsFactor) : c.N / r.SlsFactor);
                var cuts = fl.Cuts.Where(c => !c.Column && c.Holds && Geo.Inside(s.Outer, c.C) && early.GetValueOrDefault(c.Id) > 0).ToList(); foreach (var g in cuts.GroupBy(c => c.Id)) { double t = g.Sum(c => Math.Abs(Geo.Area(c.Poly))); double nk = serveW.TryGetValue(g.Key, out double sw) ? sw : early[g.Key] / r.SlsFactor; foreach (var c in g) Put(c.C, nk * Math.Abs(Geo.Area(c.Poly)) / Math.Max(1, t)); }
                if (N <= 0) return; at /= N; double A = 0, xx = 0, yy = 0, xy = 0; P2 cg = default; var rings = s.Holes.Select(h => (P: h, S: -1.0)).Prepend((P: s.Outer, S: 1.0)).ToList();
                foreach (var (o, sg) in rings) { double a = Math.Abs(Geo.Area(o)) * sg; A += a; cg += Geo.Centroid(o) * a; } cg /= A;
                foreach (var (o, sg) in rings)
                {
                    double k = sg * Math.Sign(Geo.Area(o)); for (int i = 0; i < o.Count; i++) { P2 a = o[i] - cg, b = o[(i + 1) % o.Count] - cg; double c = a.Cross(b) * k; xx += c * (a.X * a.X + a.X * b.X + b.X * b.X) / 12; yy += c * (a.Y * a.Y + a.Y * b.Y + b.Y * b.Y) / 12; xy += c * (a.X * b.Y + 2 * a.X * a.Y + 2 * b.X * b.Y + b.X * a.Y) / 24; }
                }
                var e = at - cg; double det = xx * yy - xy * xy, kx = 0, ky = 0; if (det > 0) { kx = (e.X * yy - e.Y * xy) / det; ky = (e.Y * xx - e.X * xy) / det; }
                pd.SoilE = e; pd.SoilAllow = r.SoilAllow; pd.SoilSls = N * 1e6 * s.Outer.Max(q => 1 / A + kx * (q.X - cg.X) + ky * (q.Y - cg.Y)) + 25 * s.H / 1000;
                if (pi == areas.FindIndex(x => x.P.S == s) && pd.SoilSls > r.SoilAllow + 0.5) fd.Warnings.Add($"Radieri: presioni i tokës në shfrytëzim {pd.SoilSls:0} > σlej = {r.SoilAllow:0} kN/m² (e = {Num.Cm(e.Len)} cm): zgjero radierin, vendos pilota ose ndrysho σ e lejuar sipas studimit gjeologjik (RB-01).");
            }

            var s = pd.P.S;
            pd.Way = "radier";
            bool Solid(P2 x) => Geo.Inside(s.Outer, x) && !s.Holes.Any(h => Geo.Inside(h, x));
            var all = supCols.Where(c => Solid(c.C)).ToList(); var cols = all.Where(c => Mine(pi, c.C)).ToList();
            var walls = fl.Cuts.Where(c => !c.Column && c.Holds && Solid(c.C) && c.Poly.Count == 4 && Mine(pi, c.C)).ToList();
            double area = (Math.Abs(Geo.Area(s.Outer)) - s.Holes.Sum(h => Math.Abs(Geo.Area(h)))) / 1e6;
            // muret e mbajnë pjesën e tyre: forca e tyre vjen nga MIDAS, përndryshe nga planet
            double sumN = all.Sum(c => c.N) + fl.Cuts.Where(c => !c.Column && c.Holds && Solid(c.C)).DistinctBy(c => c.Id).Sum(c => early.GetValueOrDefault(c.Id));
            double q = Math.Max(r.SoilNetMin, Math.Ceiling(sumN / Math.Max(1, area) / 5) * 5);
            pd.PEd = q; pd.Soil = Math.Min(q, sumN / Math.Max(1, area)); if (PilesUnder(s).Count == 0) Bearing(pd, all);
            fd.Q = Math.Max(fd.Q, q);
            var l1 = new double[2];
            for (int j = 0; j < 2; j++)
            {
                var w = pd.W[j];
                // vijat e mbështetjes pingul me w: kolonat dhe muret pingul me w
                var at = cols.Select(c => c.C.Dot(w)).Concat(walls.Where(c => Math.Abs((c.Poly[1] - c.Poly[0]).Unit.Dot(w)) < 0.2).Select(c => c.C.Dot(w)));
                var spans = Spans(pi, w, at, all);
                l1[j] = spans.Count > 0 ? spans.Max() : 0;
                pd.Ln[j] = l1[j];
                pd.Kind[j] = "radier";
                pd.Ends[j, 0] = pd.Ends[j, 1] = SlabEnd.Free;
            }
            double lmin = l1.Where(x => x > 0).DefaultIfEmpty(6000).Min();
            pd.ColStrip = 0.5 * lmin;
            for (int j = 0; j < 2; j++)
            {
                double cAvg = cols.Count > 0 ? cols.Average(c => Geo.Across(c.Poly, pd.W[j])) : 400;
                double L1 = (l1[j] > 0 ? l1[j] : lmin) / 1000, L2 = (l1[1 - j] > 0 ? l1[1 - j] : lmin) / 1000;
                double ln = Math.Max(0.65 * L1, L1 - cAvg / 1000);
                double m0 = q * L2 * ln * ln / 8, mPos = 0.52 * m0, mNeg = 0.70 * m0;
                double bcs = pd.ColStrip / 1000, bms = Math.Max(0.5, L2 - bcs);
                pd.M0[j] = m0;
                pd.MSpan[j] = Math.Max(r.FlatColPos * mPos / bcs, (1 - r.FlatColPos) * mPos / bms);
                pd.MSup[j, 0] = pd.MSup[j, 1] = r.FlatColNeg * mNeg / bcs;
                pd.MidTop[j] = (1 - r.FlatColNeg) * mNeg / bms;
                pd.Share[j] = 0.5;
            }
        }

        // ---- hapësirat: vija nëpër pikën, me vazhdimin nëpër bashkimet pa tra ----
        Run1 SpanAt(P2 o, P2 w)
        {
            var thru = new List<int>(); if (LineAt(o, w, 0) is not { } ln) return new("pa", 0, Nothing, Nothing, thru);
            double len = (ln.B - ln.A).Len; var e = new[] { ln.EA, ln.EB }; bool step = false; var beside = new double[2];
            for (int k = 0; k < 2; k++)
            {
                (double Len, EndInfo At)? cross = null; bool level = true, flat = false;
                for (int it = 0; it < 12 && (e[k].Joint || e[k].K == SlabEnd.Hole); it++)
                {
                    var d = k == 0 ? w * -1 : w;
                    // hapja e ngushtë pritet, por shiriti i saj kalon te shufrat anash: hapësira vazhdon përtej saj
                    if (e[k].K == SlabEnd.Hole)
                    {
                        if (fl.Slabs.SelectMany(q => q.Holes).FirstOrDefault(h => Geo.DistToPoly(h, e[k].Face) < 3) is not { } hole || Extent(hole, w.Perp) > r.SlabHoleNarrow) break;
                        var past = hole.MaxBy(q => q.Dot(d)); var f = e[k].Face + d * (past.Dot(d) - e[k].Face.Dot(d) + 60); if (InObs(f) || SlabAt(f) is null || LineAt(f, w, 0) is not { } y) break;
                        var t1 = k == 0 ? y.A : y.B; len += Math.Max(0, (t1 - e[k].Face).Dot(d)); e[k] = k == 0 ? y.EA : y.EB; continue;
                    }
                    cross ??= (len, e[k]); level &= !e[k].Step; thru.Add(e[k].Next); step |= e[k].Step;
                    // soleta pa trarë pas bashkimit mbahet te rreshti i kolonave: konsoli mbaron aty, jo te ana tjetër e ndërtesës
                    if (ColumnLine(e[k], d) is { } row)
                    {
                        var far = e[k].Face + d * row; double own = len; len += row; if (!e[k].Step) { beside[k] = row + len; flat = true; } e[k] = new EndInfo(SlabEnd.Cont, e[k].Face, far, far, e[k].Next); break;
                    }
                    var x = LineAt(e[k].Face + d * 60, w, 0) ?? LineAt(e[k].Face + d * 160, w, 0); if (x is null) { e[k] = e[k] with { K = SlabEnd.Free, Next = -1 }; break; }
                    var to = k == 0 ? x.A : x.B; len += Math.Max(0, (to - e[k].Face).Dot(d)); e[k] = k == 0 ? x.EA : x.EB;
                }
                // soleta pas bashkimit mbahet anash (mur ose tra paralel me vijën) më afër se ku mbaron vija: forca shkon atje me 45°, mbështetja merret b/2 pas bashkimit
                if (!flat && cross is { } cj && level && Beside(cj.At.Face, k == 0 ? w * -1 : w) is { } b && b / 2 < len - cj.Len && (!Held(e[k].K) || b < (len - cj.Len) / 2))
                {
                    var far = cj.At.Face + (k == 0 ? w * -1 : w) * (b / 2); len = cj.Len + b / 2; beside[k] = b; e[k] = new EndInfo(SlabEnd.Cont, cj.At.Face, far, far, cj.At.Next);
                }
            }
            int ns = (Held(e[0].K) ? 1 : 0) + (Held(e[1].K) ? 1 : 0);
            return new(ns == 2 ? "hapësirë" : ns == 1 ? "konsol" : "pa", len, e[0], e[1], thru, step) { Side = beside };
        }
        // largësia nga bashkimi te rreshti i kolonave që mban soletën pa trarë pas tij: kolona më e afërt përpara, deri te aksi i saj; null = jo soletë pa trarë
        double? ColumnLine(EndInfo at, P2 d)
        {
            if (at.Next < 0 || at.Next >= areas.Count || areas[at.Next].P.S is not { } s || !flatSlabs.Contains(s)) return null;
            return supCols.Where(c => Geo.Inside(s.Outer, c.C)).Select(c => c.C - at.Face).Where(v => v.Dot(d) > -50).OrderBy(v => v.Len).Select(v => (double?)Math.Max(0, v.Dot(d))).FirstOrDefault();
        }
        // sa larg anash e mbajnë soletën pas një bashkimi trau ose muri paralel me vijën: e njëjta anë 30 cm, 80 cm dhe 130 cm pas bashkimit
        double? Beside(P2 at, P2 d)
        {
            var side = new double?[2]; int n = 0;
            foreach (double t in new[] { 300.0, 800, 1300 })
            {
                if (LineAt(at + d * t, d.Perp, 0) is not { } x) return null; var o = at + d * t;
                for (int k = 0; k < 2; k++) { double b = ((k == 0 ? x.A : x.B) - o).Len; side[k] = Held((k == 0 ? x.EA : x.EB).K) && (n == 0 || side[k] is not null) ? Math.Max(side[k] ?? 0, b) : null; }
                n++;
            }
            return side[0] is { } a && side[1] is { } c ? Math.Min(a, c) : side[0] ?? side[1];
        }
        // As e përkuljes; mbi aftësinë e seksionit (μ ≥ 0.5) numri i fundëm i seksionit plot i shtypur, jo pafundësi: kontrolli bëhet me fjalë
        double Bend(double m, double d) => WallDesign.AsBending(m, d, r) is var a && double.IsFinite(a) ? a : 1000 * Math.Max(1, d) * r.Fcd / r.Fyd;
        // skajet te trau pas të cilit nuk vazhdon soletë e plotë (Rib = ka traveta në të njëjtën kuotë), një për çdo rresht 20 cm
        List<EndInfo> BeamEnds(int pi, P2 w, P2 dout) => areas[pi].A.Cells.Where(q => !InObs(q)).GroupBy(q => (int)Math.Floor(q.Dot(w.Perp) / 200)).OrderBy(g => g.Key).Select(g => LineAt(g.MaxBy(q => q.Dot(dout)), w, 0)).Where(l => l is not null)
            .Select(l => dout.Dot(w) < 0 ? l!.EA : l!.EB).Where(z => z.K == SlabEnd.Edge).ToList();
        P2[] Axes(int pi)
        {
            var (pn, pa) = areas[pi]; var w = Norm(pn.Dir.Unit); if (HandsOf(pn.S, pa).LastOrDefault(q => q.Ang is not null)?.Ang is { } turn) w = Norm(new P2(1, 0).Rot(turn * Math.PI / 180));
            return new[] { w, Norm(w.Perp) };
        }
        // D = secili drejtim (kur poli nuk ka mbështetje, ai i krahut konsol më të gjatë); Nib = krahu konsol i një drejtimi që te poli është hapësirë;
        // Free = qelizat pa mbështetje në asnjë drejtim (qoshja e ballkonit L, ose vërtet pa mbështetje)
        var geom = new Dictionary<int, (Run1[] D, Run1?[] Nib, List<P2> Free)>();
        (Run1[] D, Run1?[] Nib, List<P2> Free) Geom(int pi)
        {
            if (geom.TryGetValue(pi, out var got)) return got;
            var (pn, pa) = areas[pi]; var ax = Axes(pi); var d = ax.Select(w => SpanAt(pn.Pole, w)).ToArray(); var free = new List<P2>(); var nib = new Run1?[2]; double cell = pa.G * pa.G / 1e6;
            var u = pa.Cells.Select(q => (q.Dot(ax[0]), q.Dot(ax[1]))).ToList(); double box = (u.Max(x => x.Item1) - u.Min(x => x.Item1) + pa.G) * (u.Max(x => x.Item2) - u.Min(x => x.Item2) + pa.G) / 1e6;
            // paneli drejtkëndësh me mbështetje në një drejtim: vija e polit mjafton; përndryshe shihen të gjitha rreshtat çdo 20 cm
            if (pn.S.Kind != SlabKind.Raft && !flatSlabs.Contains(pn.S) && !bands.Contains(pi) && (d.All(x => x.Kind == "pa") || pa.Cells.Count * cell < 0.97 * box))
            {
                var at = new Dictionary<(int, int, int), Run1>();
                Run1 Row(P2 q, int j)
                {
                    // copa e rreshtit (në mes të brezit 20 cm) ku bie qeliza
                    int t = (int)Math.Floor(q.Dot(ax[1 - j]) / 200); double s0 = q.Dot(ax[j]); var mid = q + ax[1 - j] * ((t + 0.5) * 200 - q.Dot(ax[1 - j])); if (pa.Contains(mid) && !InObs(mid) && !OnFace(mid)) q = mid;
                    for (int n = 0; ; n++)
                    {
                        if (!at.TryGetValue((j, t, n), out var r1)) { at[(j, t, n)] = r1 = SpanAt(q, ax[j]); return r1; }
                        if (r1.Ln > 0 && s0 > r1.A.Face.Dot(ax[j]) - 60 && s0 < r1.B.Face.Dot(ax[j]) + 60 || r1.Ln <= 0) return r1;
                    }
                }
                // krahët te trau i gjatë (vazhdon soleta pas) dhe ata te fundi i një trau paralel: vlen lloji me më shumë sipërfaqe
                var arm = new Dictionary<int, Run1>[2, 2]; for (int i = 0; i < 4; i++) arm[i / 2, i % 2] = new(); var area = new double[2, 2];
                foreach (var q in pa.Cells)
                {
                    if (InObs(q) || OnFace(q)) continue; var a = Row(q, 0); var b = Row(q, 1);
                    for (int j = 0; j < 2; j++) if ((j == 0 ? a : b) is { Kind: "konsol" } m && (j == 0 ? b : a).Kind == "pa") { int k = (Held(m.A.K) ? m.A : m.B) is { Next: >= 0 } ? 0 : 1; area[j, k] += cell; int t = (int)Math.Floor(q.Dot(ax[1 - j]) / 200); if (!arm[j, k].TryGetValue(t, out var o) || m.Ln > o.Ln) arm[j, k][t] = m; }
                    if (a.Kind == "pa" && b.Kind == "pa") free.Add(q);
                }
                // krahu më i gjatë, pa rreshtin e vetëm që kalon anash një kolone ose fundi trau
                Run1? Longest(Dictionary<int, Run1> a) => a.Where(x => a.Any(y => Math.Abs(y.Key - x.Key) == 1 && y.Value.Ln > 0.9 * x.Value.Ln)).Select(x => x.Value).MaxBy(x => x.Ln);
                for (int j = 0; j < 2; j++) if (area[j, 0] + area[j, 1] >= 0.5 && Longest(arm[j, area[j, 0] >= area[j, 1] ? 0 : 1]) is { } m) { if (d[j].Kind == "hapësirë") nib[j] = m; else if (d[j].Kind == "pa" || m.Ln > d[j].Ln + 50) d[j] = m; }
                if (free.Count * cell < 0.5) free.Clear();
            }
            return geom[pi] = (d, nib, free);
        }
        // vazhdim i vërtetë: përtej mbështetjes soleta është hapësirë, jo konsol (ai jep vetëm momentin e vet)
        bool Fixed(EndInfo e, P2 w)
        {
            if (e.K != SlabEnd.Cont || e.Next < 0 || e.Next >= areas.Count || areas[e.Next].P.S.Kind == SlabKind.Raft || flatSlabs.Contains(areas[e.Next].P.S)) return e.K == SlabEnd.Cont;
            var ax = Axes(e.Next); int j = Math.Abs(ax[0].Dot(w)) > 0.9 ? 0 : Math.Abs(ax[1].Dot(w)) > 0.9 ? 1 : -1; return j < 0 || Geom(e.Next).D[j].Kind == "hapësirë";
        }
        // ngarkesat e vizatuara te plani (fusha, muret ndarëse); pa to ato të rregullave
        (AreaLoad On, double P) Press(int pi)
        {
            var (pn, pa) = areas[pi]; var on = Loads.Design(p, r, fl, pa, r.SlabG2, pn.S.Kind switch { SlabKind.Other or SlabKind.Ramp => r.SlabQOther, SlabKind.Pool => PoolDesign.Water(fl.Z, pn.S.Z, r), _ => r.SlabQ }); if (pn.S.Kind == SlabKind.Pool) on = on with { Psi2 = 1 };
            return (on, 1.35 * (25 * pn.S.H / 1000 + on.G) + 1.5 * on.Q);
        }

        foreach (var sl in fl.Slabs.Where(x => x.Kind is SlabKind.Solid or SlabKind.Other && !flatSlabs.Contains(x)))
            if (Alone(sl) is { } lone && SlabAt(lone.C + new P2(lone.Poly.Max(q => q.X) - lone.C.X + 60, 0)) is not null)
                fd.Check(sl, new($"Kolona {lone.Mark} pa trarë brenda një soletë me trarë", "EC2 6.4, 9.4", "shpimi dhe momentet mbi kolonë nuk llogariten", "tra te kolona", false, "çoji trarët te kolona, ose ndaje atë fushë si soletë më vete (pa trarë)"));

        // ---- momentet nga MIDAS, te të njëjtat vende ku programi llogarit të vetat ----
        var demands = new Dictionary<PlanSheet.SlabEl, SlabDemand?>(); var served = new Dictionary<PlanSheet.SlabEl, SlabDemand?>();
        SlabDemand? FeOf(PlanSheet.SlabEl s, bool serve = false) { if (r.SlabMidas == 2) return null; var m = serve ? served : demands; return m.TryGetValue(s, out var got) ? got : m[s] = SlabDemand.Of(p, fl, s, r, serve); }
        // plasaritja (EC2 7.3.4) e radierit dhe e soletave mbi 20 cm (deri 20 cm mjaftojnë hapat e 9.3, 7.3.3(1)): momenti elastik i MIDAS-it në kombinimin pothuajse të përhershëm; pa të momenti i shfrytëzimit del nga ai i llogaritjes me raportin e ngarkesave G + ψ2·Q
        var quasi = new Lazy<double>(() => { double all = early.Count > 0 ? Analysis.Takedown.Of(p, r, 1).Values.Sum() : 0; return all > 0 ? Math.Clamp(Analysis.Takedown.Of(p, r).Values.Sum() / all, 0.5, 1) / r.SlsFactor : 1 / r.SlsFactor; });
        double Wk(PlanSheet.SlabEl s) => s.Kind == SlabKind.Raft ? r.RaftCrack : s.Kind is SlabKind.Solid or SlabKind.Other && s.H > 200.5 ? r.SlabCrack : 0;
        bool Cracks(PlanSheet.SlabEl s) => Wk(s) > 0;
        // te soletat nën 0.7·Mcr as ngarkesa karakteristike nuk e plasarit betonin (7.1(2)); radieri e ka tkurrjen të penguar nga toka, prandaj matet gjithmonë
        double Quasi(SlabPanelDesign pd, double own, double? fe, double deep = 0)
        {
            if (pd.P.S.Kind == SlabKind.Raft) return fe ?? own * quasi.Value; double m = fe ?? own * pd.Serve, h = pd.P.S.H + deep; return m * 1e6 > 0.7 * Eurocode.Fctm(fck) * 1000 * h * h / 6 ? m : 0;
        }
        // shtesa më e vogël me të cilën rrjeta dhe shtesa bashkë e mbajnë plasaritjen; mesh: rrjeta në atë drejtim
        double Slot(int per, int q, double sp, double mesh, double d) => SlabExtras.At(per, q, sp, mesh, d, r.MinClearSpacing);
        (double D, int Per) Tight(PlanSheet.SlabEl s, double mq, double d, (double D, double S) mesh, double have, double extra, double sp, Func<double, double, double, (double D, int Per)> choose, double deep = 0)
        {
            var x = choose(extra, sp, mesh.D); if (!Cracks(s) || mq <= 0) return x;
            for (int i = 0; i < 12; i++) { double a = Urim.Area(x.D) * 1000 * x.Per / sp; if (Crack.Holds(mq, s.H + deep, d + deep, new[] { (mesh.D, have), (x.D, a) }, fck, Wk(s))) break; var y = choose(a * 1.001 + 1, sp, mesh.D); if (y == x) break; x = y; }
            return x;
        }
        bool Tears(PlanSheet.SlabEl s, double mq, double d, (double D, double S) mesh, double have, double deep = 0) => Cracks(s) && !Crack.Holds(mq, s.H + deep, d + deep, new[] { (mesh.D, have) }, fck, Wk(s));
        double Take(double own, double? fe) => fe is not { } m ? own : r.SlabMidas == 1 ? m : Math.Max(own, m);
        // momenti te faqja e kolonës në shiritin e saj, ana më e ngarkuar
        double? FeColumn(PlanSheet.SlabEl s, PlanSheet.CutEl col, P2 w, double strip, bool bottom, bool serve = false)
        {
            if (FeOf(s, serve) is not { } fe) return null; var n = w.Perp; double cw = (col.Poly.Max(q => q.Dot(w)) - col.Poly.Min(q => q.Dot(w))) / 2, best = 0, t0 = col.C.Dot(n), s0 = col.C.Dot(w);
            foreach (var f in fe.Fields) { var m = f.Need(w, bottom); foreach (int k in new[] { -1, 1 }) { var near = new List<(int, double, double)>(); for (int i = 0; i < f.C.Length; i++) if (k * (f.C[i].Dot(w) - s0) - cw is > -100 and < 1000 and var d && Math.Abs(f.C[i].Dot(n) - t0) < strip / 2 + 600) near.Add((i, f.C[i].Dot(n), d)); best = Math.Max(best, SlabDemand.AtFace(f, m, near, strip, t0)); } }
            return best;
        }
        // momenti pingul me murin te faqet e tij, mesatare përgjatë tij
        double? FeWall(PlanSheet.SlabEl s, WallLine l, double wide, bool bottom, bool serve = false)
        {
            if (FeOf(s, serve) is not { } fe) return null; var n = l.U.Perp; double best = 0;
            foreach (var f in fe.Fields) { var m = f.Need(l.W, bottom); foreach (int k in new[] { -1, 1 }) { var near = new List<(int, double, double)>(); for (int i = 0; i < f.C.Length; i++) { var q = f.C[i] - l.A; if (q.Dot(l.U) is var x && x > -l.E0 && x < l.Len + l.E1 && k * q.Dot(n) - l.T / 2 is > -100 and < 1000 and var d) near.Add((i, x, d)); } best = Math.Max(best, SlabDemand.AtFace(f, m, near, Math.Min(wide, l.Len + l.E0 + l.E1))); } }
            return best;
        }
        // momenti përgjatë murit te skaji i tij, në një brez me gjerësi strip rreth aksit
        double? FeEnd(PlanSheet.SlabEl s, P2 e, P2 o, P2 w, double strip, bool bottom, bool serve = false)
        {
            if (FeOf(s, serve) is not { } fe) return null; var n = o.Perp; double best = 0;
            foreach (var f in fe.Fields) { var m = f.Need(w, bottom); var near = new List<(int, double, double)>(); for (int i = 0; i < f.C.Length; i++) { var q = f.C[i] - e; if (q.Dot(o) is > -100 and < 1000 and var d && Math.Abs(q.Dot(n)) < strip / 2 + 600) near.Add((i, q.Dot(n), d)); } best = Math.Max(best, SlabDemand.AtFace(f, m, near, strip, 0)); }
            return best;
        }

        // ---- muret nën soletën pa trarë dhe mbi radier: aksi, drejtimi i shtesave, sa kalojnë skajet, mbështetja tjetër në çdo anë ----
        var wallLines = new Dictionary<int, List<WallLine>>();
        List<WallLine> WallsOf(int pi, SlabPanelDesign pd)
        {
            if (wallLines.TryGetValue(pi, out var got)) return got; var res = wallLines[pi] = new(); var s = pd.P.S; var bounds = s.Holes.Prepend(s.Outer).ToList(); bool Solid(P2 x) => Geo.Inside(s.Outer, x) && !s.Holes.Any(h => Geo.Inside(h, x));
            double Reach(P2 x, P2 dir) { double best = 1e9; foreach (var b in bounds) foreach (var h in PlanSheet.RayAll(b, x, dir)) { double t = (h - x).Dot(dir); if (t > 1 && t < best) best = t; } return best; }
            var walls = fl.Cuts.Where(x => !x.Column && x.Holds && x.Poly.Count == 4 && Solid(x.C)).ToList(); var cols = supCols.Where(x => Solid(x.C)).ToList(); var posts = fl.Cuts.Where(x => x.Column && x.Holds).ToList();
            foreach (var wq in walls)
            {
                if (zones.ContainsKey(pi) && !Enumerable.Range(0, 9).Any(i => Mine(pi, wq.Poly[0] + (wq.Poly[1] - wq.Poly[0]) * (i / 8.0)))) continue;
                var ev = wq.Poly[1] - wq.Poly[0]; double wl = ev.Len; if (wl < 300) continue; var u = ev * (1 / wl); double tw = (wq.Poly[3] - wq.Poly[0]).Len; var nn = u.Perp; var a0 = (wq.Poly[0] + wq.Poly[3]) / 2; int j = Math.Abs(pd.W[0].Dot(nn)) >= Math.Abs(pd.W[1].Dot(nn)) ? 0 : 1;
                // muri i pjerrët ndaj rrjetës: shtesat shkojnë pingul me murin, me rreshtat e vet; rrjeta ndihmon me cos² të këndit
                bool along = Math.Abs(pd.W[j].Dot(nn)) >= 0.95; var w = along ? pd.W[j] : Norm(nn); var n = w.Perp; double t0 = wq.Poly.Min(x => x.Dot(n)), t1 = wq.Poly.Max(x => x.Dot(n)); bool cut0 = false, cut1 = false;
                if (zones.ContainsKey(pi))
                {
                    // muri nëpër dy zona: këtu vetëm pjesa e tij në këtë zonë
                    var on = Enumerable.Range(0, (int)(wl / 250) + 1).Select(i => a0 + u * Math.Min(wl, i * 250.0)).Where(x => Mine(pi, x)).Select(x => x.Dot(n)).ToList();
                    if (on.Count == 0) continue; if (on.Min() > t0 + 300) { t0 = on.Min() - 125; cut0 = true; } if (on.Max() < t1 - 300) { t1 = on.Max() + 125; cut1 = true; }
                }
                // skaji mban si kolonë, me shiritin e saj: shtesat pingul kalojnë ColStrip/2 përtej tij, përveç kur muri vazhdon, takohet me kolonë ose përfundon te mesi i një muri tjetër (T); i lirë kur nuk takon asgjë
                (double Ext, bool Free, double Gap, PlanSheet.CutEl? Next) End(P2 e, P2 o)
                {
                    var side = o.Perp; double gap = 1e9; PlanSheet.CutEl? next = null; bool corner = false;
                    foreach (var x in walls)
                    {
                        if (x == wq) continue; var v = (x.Poly[1] - x.Poly[0]).Unit;
                        if (Math.Abs(v.Dot(o)) > 0.99 && Math.Abs((x.C - e).Dot(side)) < tw / 2 + 50) { double d = x.Poly.Min(q => (q - e).Dot(o)); if (x.C.Dot(o) > e.Dot(o) && d < gap) { gap = d; next = x; } continue; }
                        if (!Geo.Inside(x.Poly, e) && Geo.DistToPoly(x.Poly, e) > 60) continue; if (x.Poly.Min(q => (q - e).Dot(side)) < -tw / 2 - 150 && x.Poly.Max(q => (q - e).Dot(side)) > tw / 2 + 150) return (0, false, 0, null); corner = true;
                    }
                    if (gap < 60 || posts.Any(x => Geo.Inside(x.Poly, e) || Geo.DistToPoly(x.Poly, e) < 60)) return (0, false, 0, null); return (Math.Min(pd.ColStrip / 2, gap / 2), !corner, gap, next);
                }
                var ea = End(a0, u * -1); var eb = End(a0 + u * wl, u); bool turn = u.Dot(n) < 0; if (turn ? cut1 : cut0) ea = (0, false, 0, null); if (turn ? cut0 : cut1) eb = (0, false, 0, null);
                // muri tjetër përballë një pike, edhe kur është i pjerrët ose me hark; muri që shkon sipas vetë rrezes nuk numërohet
                double Hit(P2 x, P2 dir, double from) { double best = double.MaxValue; foreach (var o in fl.Cuts) { if (o == wq || o.Column || !o.Holds || o.Poly.Count == 4 && Math.Abs((o.Poly[1] - o.Poly[0]).Unit.Dot(dir)) > 0.9) continue; foreach (var h in PlanSheet.RayAll(o.Poly, x, dir)) if ((h - x).Dot(dir) is var t && t > from && t < best) best = t; } return best; }
                (double L, bool Span) Side(P2 dir)
                {
                    double p0 = wq.C.Dot(dir), lo = t0 - 3000, hi = t1 + 3000, sup = cols.Where(x => x.C.Dot(n) >= lo && x.C.Dot(n) <= hi).Select(x => x.C.Dot(dir) - p0)
                        .Concat(walls.Where(o => o != wq && Math.Abs((o.Poly[1] - o.Poly[0]).Unit.Dot(u)) > 0.95 && o.C.Dot(n) >= lo && o.C.Dot(n) <= hi).Select(o => o.C.Dot(dir) - p0)).Concat(new[] { 0.25, 0.5, 0.75 }.Select(f => Hit(a0 + u * (wl * f), dir, tw / 2 + 300))).Where(x => x > tw / 2 + 300).DefaultIfEmpty(double.MaxValue).Min(), e = Reach(wq.C, dir);
                    return sup < e ? (sup, true) : (Math.Max(0, e - tw / 2), false);
                }
                // përgjatë murit, nga skaji i lirë te mbështetja tjetër
                (double L, bool Span) Ahead(P2 e, P2 o, double l1)
                {
                    // së pari brenda shiritit; kur aty nuk ka asgjë deri te skaji, brenda një hapësire në çdo anë: vetëm pas saj pjesa punon vërtet si konsol
                    var side = o.Perp; double h = Reach(e + o * 20, o);
                    foreach (double band in new[] { Math.Max(1500, pd.ColStrip / 2), l1 })
                    {
                        double sup = cols.Where(x => Math.Abs((x.C - e).Dot(side)) <= band).Select(x => (x.C - e).Dot(o)).Concat(walls.Where(x => x != wq && x.Poly.Min(q => (q - e).Dot(side)) < band && x.Poly.Max(q => (q - e).Dot(side)) > -band).Select(x => x.Poly.Min(q => (q - e).Dot(o)))).Concat(new[] { -1, -0.5, 0, 0.5, 1 }.Select(f => Hit(e + side * (f * band), o, 300))).Where(x => x > 300).DefaultIfEmpty(double.MaxValue).Min();
                        if (sup < h) return (sup, true); if (h < l1 / 2) break;
                    }
                    return (h, false);
                }
                var sa = Side(w * -1); var sb = Side(w); var line = new WallLine { At = wq, A = a0, U = u, Len = wl, T = tw, E0 = ea.Ext, E1 = eb.Ext, W = w, J = j, Along = along, T0 = t0 - (turn ? eb.Ext : ea.Ext), T1 = t1 + (turn ? ea.Ext : eb.Ext), Sa = sa, Sb = sb }; res.Add(line);
                foreach (var (x, e, o) in new[] { (ea, a0, u * -1), (eb, a0 + u * wl, u) })
                {
                    if (!x.Free || !Solid(e + o * 100)) continue; int k = Math.Abs(pd.W[0].Dot(o)) >= Math.Abs(pd.W[1].Dot(o)) ? 0 : 1; var (l, span) = Ahead(e, o, pd.Ln[k] > 0 ? pd.Ln[k] : 6000); bool straight = Math.Abs(pd.W[k].Dot(o)) >= 0.95;
                    // dera: të dy skajet përballë mbahen nga i njëjti grup
                    bool door = x.Next is not null && x.Gap < 2 * r.FlatReach * (pd.Ln[k] > 0 ? pd.Ln[k] : 6000); if (door && walls.IndexOf(x.Next!) < walls.IndexOf(wq)) continue;
                    line.Tips.Add(new WallTip(e, o, l, span, door ? x.Gap : 0, straight ? pd.W[k] : Norm(o), k, straight));
                }
            }
            return res;
        }
        // shtesat që mbajnë momentin mbi (radieri: nën) muret: M = 0.70·q·l²/8 kur ka hapësirë në të dy anët; 0.26 kur njëra anë është skaj (≥ q·e²/2 për pjesën që del);
        // FlatReach·l nga faqja në çdo anë, të prera te skaji me këmbë; te skaji i lirë edhe përgjatë murit, si te kolona. Me forcat e MIDAS-it merret momenti i analizës.
        // other: faqja tjetër, ku tërheqja vjen vetëm nga kthimi i momentit prej tërmetit – vetëm me forcat e MIDAS-it.
        bool OverWalls(int pi, double q, double d, double c, bool top, bool other, Func<P2, P2, double, double, SlabBar?> bar, Func<double, double, double, (double D, int Per)> choose, Func<PlanSheet.CutEl, double> also, Action<PlanSheet.CutEl, int, double> placed, Func<P2, double>? tip = null, Action<P2, int, double>? tipped = null)
        {
            var pd = fd.Panels[pi]; var s = pd.P.S; bool any = false; var layer = top ? SlabLayer.Top : SlabLayer.Bottom; double Prov(int j) => top ? pd.ProvTop(j) : pd.ProvBot(j);
            double Have(int j, bool along, P2 w) => along ? Prov(j) : Prov(0) * Math.Pow(pd.W[0].Dot(w), 2) + Prov(1) * Math.Pow(pd.W[1].Dot(w), 2);
            double Mi(double l) => 0.70 * q * Math.Pow(l / 1000, 2) / 8; double Lip(double e) => q * Math.Pow(e / 1000, 2) / 2;
            // rreshtat e shtesave ndërmjet shufrave të rrjetës; pingul me një mur të pjerrët ndaj rrjetës nuk ka shufra paralele: hap i njëtrajtshëm
            IEnumerable<double> Rows2(int j, bool along, double sp, int per, double dia, double a, double b) => (along ? Rows(pi, j, sp) : Enumerable.Range(0, (int)Math.Max(0, (b - a) / sp) + 1).Select(i => a + c - sp / 4 + i * sp)).SelectMany(t => Enumerable.Range(0, per).Select(q => t + (along ? Slot(per, q, sp, Mesh(j).D, dia) : sp * (q + 0.5) / per))).Where(t => t >= a + c && t <= b - c);
            (double D, double S) Mesh(int j) => top ? pd.Top[j] : pd.Bot[j];
            void Need(PlanSheet.CutEl of, int j, P2 w, double need, double prov, double half, List<P2> at, double mq, double dia) { if ((need > 1 || mq > 1) && at.Count > 0) fd.Needs.Add(new SlabNeed { Kind = "muri", Panel = pi, J = j, W = w, Layer = layer, Need = need, Prov = prov, Half = half, Pts = at, Name = of.Mark, Mq = mq, WkMax = Wk(s), H = s.H, D = d, DiaAuto = dia }); }
            if (other && FeOf(s) is null) return false; double Own(double m) => other ? 0 : m;
            foreach (var l in WallsOf(pi, pd))
            {
                var (sa, sb) = (l.Sa, l.Sb); var (w, n) = (l.W, l.W.Perp); double sp = (top ? pd.Top[l.J] : pd.Bot[l.J]).S, prov = Have(l.J, l.Along, w);
                double M = sa.Span && sb.Span ? Mi(Math.Max(sa.L, sb.L)) : sa.Span || sb.Span ? Math.Max(0.26 / 0.70 * Mi(sa.Span ? sa.L : sb.L), Lip(sa.Span ? sb.L : sa.L)) : Lip(Math.Max(sa.L, sb.L));
                double brim = Math.Max(r.SlabMidasWide, pd.ColStrip / 2), mq = Cracks(s) ? Quasi(pd, Own(M), FeWall(s, l, brim, !top, true)) : 0, dia = Mesh(l.J).D;
                double flex = Bend(Take(Own(M), FeWall(s, l, brim, !top)), d), extra = Math.Max(flex, also(l.At)) - prov, un = l.U.Dot(n); bool square = Math.Abs(un) > 0.9999; P2 On(double t) => square ? n * t + w * l.At.C.Dot(w) : l.A + l.U * ((t - l.A.Dot(n)) / un);
                if (extra > 1 || Tears(s, mq, d, Mesh(l.J), prov))
                {
                    var (dd, per) = Tight(s, mq, d, Mesh(l.J), prov, extra, sp, choose); double half = l.T / 2 + Math.Max(Num.Up(r.FlatReach * l.Far, 50), r.Anchorage(dd));
                    var bars = Rows2(l.J, l.Along, sp, per, dd, l.T0, l.T1).Select(t => bar(On(t), w, half, half)).OfType<SlabBar>().Select(b => (0, b)).ToList();
                    if (bars.Count > 0) { Group(fd, bars, layer, SlabSet.Extra, w, dd, sp / per, pi); double more = Urim.Area(dd) * 1000 * per / sp; dia = Crack.Mean((dia, prov), (dd, more)); prov += more; placed(l.At, l.Along ? l.J : -1, more); any = true; }
                }
                int parts = Math.Max(1, (int)((l.T1 - l.T0) / 1000)); Need(l.At, l.J, w, flex, prov, Math.Min(500, (l.T1 - l.T0) / 2), Enumerable.Range(0, parts).Select(i => On(l.T0 + (l.T1 - l.T0) * (i + 0.5) / parts)).ToList(), mq, dia);
                foreach (var e in l.Tips)
                {
                    double strip = pd.ColStrip, l1 = pd.Ln[e.J] > 0 ? pd.Ln[e.J] : 6000, m0 = r.FlatColNeg * pd.M0[e.J] / (pd.ColStrip / 1000) * Math.Min(1, Math.Pow(e.L / l1, 2)), own = e.Door > 0 ? 0 : e.Span ? 0.70 * m0 : Math.Max(0.26 * m0, Lip(e.L)); var far = e.E + e.O * e.Door;
                    double? fe = FeEnd(s, e.E, e.O, e.W, strip, !top); if (e.Door > 0 && FeEnd(s, far, e.O * -1, e.W, strip, !top) is { } back) fe = Math.Max(fe ?? 0, back);
                    double mq2 = 0, dia2 = Mesh(e.J).D; if (Cracks(s)) { var fq = FeEnd(s, e.E, e.O, e.W, strip, !top, true); if (e.Door > 0 && FeEnd(s, far, e.O * -1, e.W, strip, !top, true) is { } bq) fq = Math.Max(fq ?? 0, bq); mq2 = Quasi(pd, Own(own), fq); }
                    double have = Have(e.J, e.Straight, e.W), flex2 = Bend(Take(Own(own), fe), d), need = Math.Max(flex2, tip is null ? 0 : Math.Max(tip(e.E), e.Door > 0 ? tip(far) : 0)), s2 = (top ? pd.Top[e.J] : pd.Bot[e.J]).S, more = need - have; var n2 = e.W.Perp; double mid = e.E.Dot(n2);
                    if (more > 1 || Tears(s, mq2, d, Mesh(e.J), have))
                    {
                        var (dd, per) = Tight(s, mq2, d, Mesh(e.J), have, more, s2, choose); double inside = r.Anchorage(dd) + strip / 2, outside = e.Door > 0 ? e.Door + inside : Math.Max(Num.Up(r.FlatReach * e.L, 50), r.Anchorage(dd)); bool fwd = e.W.Dot(e.O) > 0;
                        var bars = Rows2(e.J, e.Straight, s2, per, dd, mid - strip / 2 - c, mid + strip / 2 + c).Select(t => bar(e.E + n2 * (t - mid), e.W, fwd ? inside : outside, fwd ? outside : inside)).OfType<SlabBar>().Select(b => (0, b)).ToList();
                        if (bars.Count > 0) { Group(fd, bars, layer, SlabSet.Extra, e.W, dd, s2 / per, pi); double put = Urim.Area(dd) * 1000 * per / s2; dia2 = Crack.Mean((dia2, have), (dd, put)); have += put; tipped?.Invoke(e.E, e.J, put); if (e.Door > 0) tipped?.Invoke(far, e.J, put); any = true; }
                    }
                    Need(l.At, e.J, e.W, flex2, have, strip / 2, new() { e.E }, mq2, dia2);
                }
            }
            return any;
        }
        // hekuri i shpimit te nyja e murit, në akset e vetë murit: rrjeta (edhe e pjerrët ndaj tij), shtesat pingul me çdo mur dhe ato te fundi i lirë
        (double A, double B) NodeAs(WallNode nd, SlabPanelDesign pd, double p0, double p1, Dictionary<PlanSheet.CutEl, (int J, double As)> wall, List<(P2 Tip, int J, double As)> tips)
        {
            double Mesh(P2 w) => p0 * Math.Pow(pd.W[0].Dot(w), 2) + p1 * Math.Pow(pd.W[1].Dot(w), 2); double On(WallNode.Arm a) => Mesh(a.U.Perp) + (wall.TryGetValue(a.Wall, out var x) ? x.As : 0);
            return (On(nd.Arms[0]), nd.Corner ? On(nd.Arms[1]) : Mesh(nd.Arms[0].U) + tips.Where(x => (x.Tip - nd.Tip).Len < 80).Select(x => x.As).DefaultIfEmpty(0).Max());
        }
        void FeMoments(SlabPanelDesign pd, int pi, bool serve = false)
        {
            var s = pd.P.S; if (FeOf(s, serve) is not { } fe) return; bool raft = s.Kind == SlabKind.Raft, strips = raft || pd.Flat; var res = new SlabFe { Floors = fe.Fields.Count }; double wide = Math.Max(r.SlabMidasWide, strips ? pd.ColStrip : r.SlabMidasStrip * Math.Min(pd.Ln[0], pd.Ln[1])); var area = areas[pi].A;
            // zonat ku shtesat mbi (radieri: nën) kolonat dhe muret e mbajnë momentin; jashtë tyre e mban rrjeta
            var pts = strips ? supCols.Where(c => Geo.Inside(s.Outer, c.C) && (raft || !Carried(c))).ToList() : new(); var walls = strips ? WallsOf(pi, pd) : new();
            foreach (var f in fe.Fields)
                for (int j = 0; j < 2; j++)
                {
                    var w = pd.W[j]; var n = w.Perp; var face = f.Need(w, !raft); var other = f.Need(w, raft); var on = new List<SlabDemand.Spot>(); var free = new List<SlabDemand.Spot>(); var near = new List<(int I, double T, double D)>[] { new(), new() }; var ends = new List<(int I, double T, double D)>[] { new(), new() };
                    double l1 = pd.Ln[j] > 0 ? pd.Ln[j] : 6000, reach = strips ? r.FlatReach * l1 : r.SlabExtraReach * l1; var rows = new Dictionary<int, List<Line>>();
                    for (int i = 0; i < f.C.Length; i++)
                    {
                        var q = f.C[i]; if (!area.Contains(q) || InObs(q)) continue; double t = q.Dot(n), x = q.Dot(w);
                        if (strips)
                        {
                            var at = new SlabDemand.Spot(i, t, x, 0, 0);
                            // te muret shtesat e veta mbajnë edhe faqen tjetër, kur tërmeti e kthen momentin
                            bool wall = walls.Any(l => Math.Abs(l.W.Dot(w)) > 0.7 && (q - l.A).Dot(l.U) is var y && y > -l.E0 && y < l.Len + l.E1 && Math.Abs((q - l.A).Dot(l.U.Perp)) <= r.FlatReach * l.Far + l.T / 2
                                || l.Tips.Any(e => Math.Abs(e.W.Dot(w)) > 0.7 && Math.Abs((q - e.E).Dot(e.O.Perp)) <= pd.ColStrip / 2 && (q - e.E).Dot(e.O) is var z && z > -pd.ColStrip / 2 && z < (e.Door > 0 ? e.Door + pd.ColStrip / 2 : r.FlatReach * e.L)));
                            if (wall) continue; on.Add(at);
                            bool held = pts.Any(c => Math.Abs((q - c.C).Dot(n)) <= pd.ColStrip / 2 && Math.Abs((q - c.C).Dot(w)) <= reach + (c.Poly.Max(z => z.Dot(w)) - c.Poly.Min(z => z.Dot(w))) / 2);
                            if (!held) free.Add(at); continue;
                        }
                        int key = (int)Math.Floor(t / 100); if (!rows.TryGetValue(key, out var l)) rows[key] = l = new(); var ln = l.FirstOrDefault(z => x > z.A.Dot(w) - 5 && x < z.B.Dot(w) + 5); if (ln is null) { ln = LineAt(q, w, t); if (ln is null) continue; l.Add(ln); }
                        double a = x - ln.A.Dot(w), b = ln.B.Dot(w) - x; var sp = new SlabDemand.Spot(i, t, x, a, b); on.Add(sp); bool mid = true;
                        foreach (int e in new[] { 0, 1 }) { var k = (e == 0 ? ln.EA : ln.EB).K; double d = e == 0 ? a : b; if (k == SlabEnd.Cont && pd.Kind[j] == "hapësirë") { near[e].Add((i, t, d)); if (d < reach) mid = false; } else if (Held(k)) ends[e].Add((i, t, d)); }
                        if (mid) free.Add(sp);
                    }
                    res.Span[j] = Math.Max(res.Span[j], SlabDemand.Most(f, face, on, wide)); res.Mesh[j] = Math.Max(res.Mesh[j], SlabDemand.Most(f, other, free, wide));
                    for (int e = 0; e < 2 && !strips; e++)
                    {
                        double end = SlabDemand.AtFace(f, other, ends[e], wide); res.Mesh[j] = Math.Max(res.Mesh[j], end); res.Sup[j, e] = Math.Max(res.Sup[j, e], pd.Kind[j] == "konsol" ? end : SlabDemand.AtFace(f, other, near[e], wide));
                    }
                }
            if (serve) pd.FeServe = res; else pd.Fe = res;
        }

        // ---- 1. panelet: ngarkesa, drejtimet, mbështetjet dhe momentet ----
        var joists = new Lazy<List<PlanSheet.Panel>>(() => PlanSheet.Panels(fl, obstacles).Where(x => PlanSheet.IsJoist(x.S.Kind)).ToList()); var hogs = new List<(PlanSheet.SlabEl S, double U, Checks.CheckLine L)>();
        for (int pi = 0; pi < areas.Count; pi++)
        {
            var (pn, pa) = areas[pi];
            var s = pn.S;
            var pd = new SlabPanelDesign { P = pn, A = pa, H = s.H };
            (pd.W[0], pd.W[1]) = Axes(pi) is var aw ? (aw[0], aw[1]) : default;
            var byHand = HandsOf(s, pa); var (on, pEd) = Press(pi); pd.Load = on; pd.PEd = pEd; pd.Serve = pEd > 0 ? (25 * s.H / 1000 + on.G + on.Psi2 * on.Q) / pEd : 0;
            pd.Transfer = transferSlabs.Contains(s);
            if (pd.Transfer)
            {
                // ngarkesa e kolonave të transferuara e shpërndarë (vetëm për rrjetat; brezat marrin forcat e përqendruara)
                double sumP = fl.Cuts.Where(c => c.OnSlab && Geo.Inside(s.Outer, c.C)).Sum(plantedN);
                pd.PTr = sumP / Math.Max(1, Math.Abs(Geo.Area(s.Outer)) / 1e6);
            }
            if (flatSlabs.Contains(s)) pd.PTr += Feet(s).Where(f => f.Wall).Sum(f => f.N) / Math.Max(1, Math.Abs(Geo.Area(s.Outer)) / 1e6);
            if (s.Kind == SlabKind.Raft) RaftMoments(pd, pi);
            else if (flatSlabs.Contains(s)) FlatMoments(pd, pi);
            else
            {
                var alpha = new double[2]; var leff = new double[2]; var (runs, nib, free) = Geom(pi);
                for (int j = 0; j < 2; j++)
                {
                    var ln = runs[j]; pd.Ln[j] = ln.Ln; pd.Kind[j] = ln.Kind;
                    for (int e = 0; e < 2; e++) { pd.Ends[j, e] = ln.E(e).K; pd.Fixed[j, e] = Fixed(ln.E(e), pd.W[j]); if (ln.Kind == "konsol") pd.SideIn[j, e] = ln.Side[e]; }
                    if (ln.Kind == "hapësirë") { alpha[j] = pd.Conts(j) switch { 0 => 5, 1 => 2, _ => 1 }; leff[j] = ln.Ln + s.H; }
                    else if (ln.Kind == "konsol") { alpha[j] = 48; leff[j] = ln.Ln + s.H / 2; }
                    else alpha[j] = double.PositiveInfinity;
                }
                // ballkoni rreth qoshes: secili krah mban veten, nuk ndajnë të njëjtën ngarkesë
                bool arms = runs.All(x => x.Kind == "konsol") && free.Count > 0; pd.Corner = arms;
                double m2(int n) => n * pa.G * pa.G / 1e6;
                if (runs.All(x => x.Kind == "pa") || free.Count > 0 && !arms)
                    fd.Check(s, new("Mbështetja e soletës", "EC2 5.3.1", $"{m2(runs.All(x => x.Kind == "pa") ? pa.Cells.Count : free.Count):0.0} m² pa mbështetje", "tra, mur ose kolonë në të paktën një anë", false, "vendos tra ose mur: kjo pjesë nuk llogaritet"));
                if (s.Kind == SlabKind.Raft) { pd.Way = "radier"; }
                else
                {
                    // shpërndarja: barazimi i uljeve në mes (1/(α·l⁴)); λ > 2 → i gjithë në drejtimin e shkurtër
                    var k = new double[2];
                    for (int j = 0; j < 2; j++) k[j] = double.IsInfinity(alpha[j]) || leff[j] <= 0 ? 0 : 1 / (alpha[j] * Math.Pow(leff[j] / 1000, 4));
                    if (pd.Kind[0] == "hapësirë" && pd.Kind[1] == "hapësirë" && Math.Max(leff[0], leff[1]) > 2 * Math.Min(leff[0], leff[1]))
                    {
                        int sh = leff[0] <= leff[1] ? 0 : 1;
                        k[sh] = 1; k[1 - sh] = 0;
                    }
                    double sum = k[0] + k[1];
                    for (int j = 0; j < 2; j++) pd.Share[j] = arms ? 1 : sum > 0 ? k[j] / sum : 0;
                    for (int j = 0; j < 2; j++)
                    {
                        if (pd.Share[j] <= 0.1) continue;
                        if (runs[j].Step) fd.Check(s, new("Bashkimi me soletën në tjetër kuotë", "EC2 5.3.1", "pa tra ose mur poshtë", "momenti nuk kalon te shkalla", false, "vendos tra poshtë bashkimit"));
                        if (runs[j].Kind == "konsol" && runs[j].Side.Max() == 0 && runs[j].Thru.Any(q => q != pi && Axes(q) is var aq && Geom(q).D[Math.Abs(aq[0].Dot(pd.W[j])) > 0.7 ? 1 : 0].Kind == "hapësirë"))
                            fd.Check(s, new("Ballkoni te buza pa tra", "EC2 5.3.1", $"{runs[j].Ln / 1000:0.0} m deri te mbështetja", "tra ose mur poshtë bashkimit", false, "vendos tra te buza e soletës që mban ballkonin"));
                    }
                    pd.Way = pd.Share[0] > 0.05 && pd.Share[1] > 0.05 ? "2 drejtime" : pd.Kind.Contains("konsol") ? "konsol" : "1 drejtim";
                    for (int j = 0; j < 2; j++)
                    {
                        double pj = runs[j].Thru.Where(q => q != pi).Select(q => Press(q).P).Append(pd.PEd).Max() * pd.Share[j], l = leff[j] / 1000;
                        if (pd.Kind[j] == "hapësirë")
                        {
                            int nc = pd.Conts(j);
                            pd.MSpan[j] = pj * l * l / (nc switch { 0 => 8.0, 1 => 11.0, _ => 16.0 });
                            for (int e = 0; e < 2; e++)
                                pd.MSup[j, e] = pd.Fixed[j, e] ? pj * l * l / (nc == 1 ? 11.0 : 16.0) : 0;
                        }
                        else if (pd.Kind[j] == "konsol")
                        {
                            // ballkoni i modeluar si pjesë e soletës së katit: ngarkesa e ballkoneve (EC1 tab. 6.2), jo ajo e banimit
                            if (!on.Set && s.Kind == SlabKind.Solid && r.SlabQOther > r.SlabQ) pj += 1.5 * (r.SlabQOther - r.SlabQ) * pd.Share[j];
                            for (int e = 0; e < 2; e++)
                                pd.MSup[j, e] = pd.Ends[j, e] is SlabEnd.Edge or SlabEnd.Cont or SlabEnd.Lip ? pj * l * l / 2 + 1.35 * r.SlabEdgeG * l : 0;
                        }
                        // krahu konsol i një paneli që te poli është hapësirë: hekuri i tij sipër te e gjithë rrjeta
                        if (nib[j] is { } nb) { double ln = (nb.Ln + s.H / 2) / 1000; pd.Nib[j] = pd.PEd * ln * ln / 2 + 1.35 * r.SlabEdgeG * ln; }
                    }
                }

            }

            // kolonat dhe muret që nisen mbi panel
            if (!pd.Flat && s.Kind != SlabKind.Raft && Feet(s).Where(f => FootPanel(f.At) == pi).ToList() is { Count: > 0 } on0)
            {
                pd.FeetN = on0.Sum(f => f.N);
                for (int j = 0; j < 2; j++)
                {
                    if (pd.Kind[j] == "pa" || pd.Share[j] <= 0) continue;
                    var w = pd.W[j]; var n = w.Perp;
                    var spots = on0.Select(f => (f, Ln: LineAt(f.At, w, 0))).Where(x => x.Ln is not null).Select(x => new SlabFeet.Spot((x.f.At - x.Ln!.A).Dot(w), (x.Ln.B - x.f.At).Dot(w), Held(x.Ln.EA.K), Held(x.Ln.EB.K), x.f.At.Dot(n), x.f.N * pd.Share[j], x.f.B0)).ToList();
                    if (spots.Count == 0) continue;
                    var e = pd.Feet[j] = SlabFeet.Along(spots, s.H, pd.Fixed[j, 0], pd.Fixed[j, 1], pa.Cells.Min(q => q.Dot(n)) - G / 2, pa.Cells.Max(q => q.Dot(n)) + G / 2);
                    if (pd.Kind[j] == "hapësirë") pd.MSpan[j] += e.Span;
                    pd.MSup[j, 0] += e.SupA; pd.MSup[j, 1] += e.SupB;
                }
            }

            FeMoments(pd, pi); if (Cracks(pd.P.S)) FeMoments(pd, pi, true);
            // ---- As: momentet, minimumi, MIDAS ----
            double c = Cover(s);
            var dias = (s.Kind == SlabKind.Raft ? r.RaftDia : pd.Transfer ? r.TransferDia : r.SlabDia).Select(x => (double)x).ToArray();
            double dAssumed = s.Kind == SlabKind.Raft ? 16 : pd.Transfer ? 20 : 10;
            double d1 = s.H - c - dAssumed / 2, d2 = d1 - dAssumed;
            int main = pd.MSpan[0] >= pd.MSpan[1] ? 0 : 1;
            double minMesh = s.Kind == SlabKind.Raft ? 0 : Urim.Area(r.SlabMinDia) * 1000 / r.SlabMinSpacing;
            // soleta transferuese (element i thellë): ≥ 0.1% Ac dhe ≥ 150 mm²/m në çdo faqe dhe drejtim (EC2 9.7), ≥ As,min
            if (pd.Transfer) minMesh = Math.Max(Math.Max(minMesh, 150), Math.Max(0.001 * s.H * 1000, Eurocode.AsMinFlexure(1000, d1, fck, fyk)));
            var req = s.Id.Length > 0 && elems.TryGetValue(s.Id, out var el) ? el.Req : null;
            double Midas(double[]? a, int j)
            {
                if (a is not { Length: >= 2 }) return 0;
                return Math.Abs(pd.W[j].X) >= Math.Abs(pd.W[j].Y) ? a[0] : a[1];
            }
            for (int j = 0; j < 2; j++)
            {
                double dj = j == main ? d1 : d2;
                double asMin = Eurocode.AsMinFlexure(1000, dj, fck, fyk);
                // mbi mbështetje: As,min, por jo më shumë se 1.2·As (EC2 9.2.1.1(1), shënimi 2); rrjeta minimale që i mungon ≤ 3% mjafton
                double Over(double a) { if (a <= 0 || s.Kind == SlabKind.Raft) return a; double v = Math.Max(a, Math.Min(asMin, 1.2 * a)); return a <= minMesh && v <= 1.03 * minMesh ? Math.Min(v, minMesh) : v; }
                bool bends = pd.Kind[j] != "pa" && (pd.MSpan[j] > 0 || pd.MSup[j, 0] > 0 || pd.MSup[j, 1] > 0);
                double ab = Bend(Take(pd.MSpan[j], pd.Fe?.Span[j]), dj);
                pd.AsBot[j] = Math.Max(ab, bends || s.Kind == SlabKind.Raft ? asMin : 0);
                for (int e = 0; e < 2; e++) pd.AsSup[j, e] = Math.Max(Over(Bend(Take(pd.MSup[j, e], pd.Fe?.Sup[j, e]), dj)), Midas(req?.AsTop, j));
                pd.AsBot[j] = Math.Max(pd.AsBot[j], Midas(req?.AsBot, j));
                // radieri: rrjetat e njëjta poshtë e sipër – hapësira (sipër) dhe shiriti i mesit mbi vijat e kolonave (poshtë)
                if (s.Kind == SlabKind.Raft) pd.AsBot[j] = Math.Max(pd.AsBot[j], Math.Max(Bend(Take(pd.MidTop[j], pd.Fe?.Mesh[j]), dj), Midas(req?.AsTop, j)));
            }
            // momenti mbi aftësinë e seksionit me hekur vetëm në tërheqje: kontroll me fjalë, hekuri mbetet ai më i dendur që vizatohet
            var lim = new[] { double.MaxValue, double.MaxValue };
            if (s.Kind != SlabKind.Raft)
                for (int j = 0; j < 2; j++)
                {
                    double dj = j == main ? d1 : d2, cap = 0.5 * dj * dj * r.Fcd / 1000, most = Urim.Area(dias.Max()) * 1000 / r.SlabSpacing.Min(), m = new[] { Take(pd.MSpan[j], pd.Fe?.Span[j]), Take(pd.MSup[j, 0], pd.Fe?.Sup[j, 0]), Take(pd.MSup[j, 1], pd.Fe?.Sup[j, 1]), pd.Nib[j], pd.Flat ? Take(pd.MidTop[j], pd.Fe?.Mesh[j]) : pd.Fe?.Mesh[j] ?? 0 }.Max(); if (m < cap) continue; lim[j] = most;
                    pd.AsBot[j] = Math.Min(pd.AsBot[j], most); for (int e = 0; e < 2; e++) pd.AsSup[j, e] = Math.Min(pd.AsSup[j, e], most);
                    fd.Check(s, new($"Aftësia e seksionit në përkulje, {(pd.Kind[j] == "konsol" ? "konsoli" : "drita")} {pd.Ln[j] / 1000:0.0} m", "EC2 6.1", $"M = {m:0} kNm/m", $"≤ {cap:0} kNm/m (h = {Num.Cm(s.H)} cm)", false, $"momenti kalon aftësinë e seksionit h = {Num.Cm(s.H)} cm: rrit trashësinë ose vendos tra"));
                }
            // konsoli me traveta pas traut (e njëjta kuotë): hekuri sipër hyn drejt në shtresën e tyre dhe momentin e mbajnë brinjët
            if (!pd.Flat && s.Kind != SlabKind.Raft)
                for (int j = 0; j < 2; j++)
                    for (int e = 0; e < 2 && pd.Kind[j] == "konsol"; e++)
                    {
                        if (pd.MSup[j, e] <= 0 || pd.Ends[j, e] != SlabEnd.Edge) continue; var dout = pd.W[j] * (e == 0 ? -1 : 1); var ends = BeamEnds(pi, pd.W[j], dout).Where(z => z.Rib is not null).ToList(); if (ends.Count == 0) continue;
                        var en = ends[ends.Count / 2]; var rib = en.Rib!; var at = en.Far + dout * 150; var jr = r.WithJoist(rib.Joist); double wi = jr.JoistRib + jr.JoistBlock, dj = j == main ? d1 : d2, dRib = Math.Min(Math.Max(dj, rib.H - (s.H - dj)), rib.H - c - (jr.JoistPrecast ? 13 : jr.JoistStirrupDia + jr.JoistRibTopDia / 2.0)), mRib = pd.MSup[j, e] * wi / 1000;
                        if (PlanSheet.ClearAlong(at, dout, fl, obstacles) is not { } back) continue; double lb = ((back.B - back.A).Len + rib.H) / 1000; string over = fl.Beams.FirstOrDefault(b => Geo.Inside(b.Poly, en.Face + dout * 40)) is { } bm ? $"trau {bm.Label}" : "muri";
                        double gRib = JoistDesign.SelfG(jr, rib.Kind == SlabKind.JoistCross, rib.H) + r.SlabG2, la = lb, part = 1;
                        // traveta në dy drejtime: pjesa e brinjës pingul me traun (l⁴), si te llogaria e tyre
                        if (rib.Kind == SlabKind.JoistCross && PlanSheet.ClearAlong((back.A + back.B) / 2, dout.Perp, fl, obstacles) is { } side) { la = ((side.B - side.A).Len + rib.H) / 1000; part = Math.Pow(la, 4) / (Math.Pow(la, 4) + Math.Pow(lb, 4)); }
                        double qRib = (1.35 * gRib + 1.5 * r.SlabQ) * wi / 1000 * Math.Max(0.2, part);
                        // zona me moment negativ pas traut: Mk·(1 − x/L) = g·x·(L − x)/2, me ngarkesën e përhershme të travetave që e lehtëson; plus zhvendosja al = d (EC2 9.2.1.3)
                        pd.RibIn[j, e] = Math.Max(pd.Ln[j], Math.Min(lb * 1000, 2 * pd.MSup[j, e] / (gRib * lb) * 1000 + dRib));
                        bool along = joists.Value.FirstOrDefault(x => x.S == rib && x.Area.Contains(at)) is not { } jp || PlanSheet.JoistDirs(jp).Any(u => Math.Abs(u.Dot(dout)) > 0.9);
                        if (!along) { hogs.Add((s, 1e6, new($"Konsoli {pd.Ln[j] / 1000:0.0} m mbi {over}, traveta pas", "EC2 5.3.2", "brinjët janë paralele me traun", $"brinjë pingul me traun ose brez i plotë {Num.Cm(Num.Up(pd.Ln[j], 100))} cm", false, "kthe travetat pingul me traun ose bëj brez të plotë pas tij"))); continue; }
                        var hog = JoistDesign.Hogging(jr, mRib, qRib, lb, dRib, pd.AsSup[j, e] * wi / 1000); pd.AsSup[j, e] = Math.Max(pd.AsSup[j, e], Math.Min(hog.As * 1000 / wi, Urim.Area(dias.Max()) * 1000 / r.SlabSpacing.Min()));
                        hogs.Add((s, Math.Max(mRib / hog.MRd, hog.V / hog.VRd), new($"Konsoli {pd.Ln[j] / 1000:0.0} m mbi {over}, traveta pas", "EC2 6.1, 6.2", $"M = {mRib:0.0} kNm, V = {hog.V:0.0} kN për brinjë" + (hog.Band > 0 ? $" → brez i plotë {Num.Cm(hog.Band)} cm pas traut" : ""),
                            hog.Band > 0 ? $"≤ {Num.Cm(400 * lb)} cm (brinja vetë {hog.MRd:0.0} kNm, {hog.VRd:0.0} kN)" : $"≤ {hog.MRd:0.0} kNm, {hog.VRd:0.0} kN", hog.Band <= 400 * lb, "tra më i afërt, konsol më i shkurtër ose soletë e plotë pas traut")));
                    }
            // ulja (EC2 7.4.2): drejtimi që mban më shumë; kur l/d nuk kalon, hekuri i tij rritet deri SlabDeflMore herë (310/σs)
            int jd = pd.Flat ? (pd.Ln[0] >= pd.Ln[1] ? 0 : 1) : pd.Share[0] >= pd.Share[1] ? 0 : 1; double asDefl = 0, ldNet = 0;
            if (s.Kind != SlabKind.Raft && !(pd.Flat && pd.Transfer) && pd.Kind[jd] != "pa" && pd.Ln[jd] > 0)
            {
                bool tip = pd.Kind[jd] == "konsol"; double dj = jd == main ? d1 : d2, l = pd.Ln[jd] + (pd.Flat ? 0 : tip ? s.H / 2 : s.H), kS = pd.Flat ? 1.2 : tip ? 0.4 : pd.Conts(jd) switch { 0 => 1.0, 1 => 1.3, _ => 1.5 }, lMax = pd.Flat ? 8500 : 7000;
                asDefl = WallDesign.AsBending(tip ? Math.Max(pd.MSup[jd, 0], pd.MSup[jd, 1]) : pd.MSpan[jd], dj, r); pd.LdAct = l / dj; pd.LdL = l;
                if (double.IsInfinity(asDefl)) asDefl = 0; else if (asDefl > 0)
                {
                    asDefl = Math.Max(asDefl, Eurocode.AsMinFlexure(1000, dj, fck, fyk));
                    ldNet = Eurocode.SpanDepth(kS, asDefl / (1000 * dj), fck) * (l > lMax && !tip ? lMax / l : 1) * 500 / fyk; double more = pd.LdAct / ldNet;
                    if (more > 1 && more <= r.SlabDeflMore + 1e-6) { if (tip) for (int e = 0; e < 2; e++) { if (pd.MSup[jd, e] > 0) pd.AsSup[jd, e] = Math.Max(pd.AsSup[jd, e], more * asDefl); } else pd.AsBot[jd] = Math.Max(pd.AsBot[jd], more * asDefl); }
                }
            }
            for (int j = 0; j < 2; j++)
            {
                // drejtimi dytësor ≥ 20% i atij kryesor; rrjeta minimale
                pd.AsBot[j] = Math.Max(Math.Max(pd.AsBot[j], 0.2 * pd.AsBot[1 - j]), minMesh);
                if (s.Kind == SlabKind.Raft) pd.AsBot[j] = Math.Max(pd.AsBot[j], Eurocode.AsMinFlexure(1000, j == main ? d1 : d2, fck, fyk));
                // rrjeta e sipërme: minimale, ≥ 25% e hapësirës (EC2 9.3.1.2(2)); konsoli e merr të gjithë momentin
                double top = Math.Max(minMesh, 0.25 * pd.AsBot[j]);
                if (pd.Kind[j] == "konsol") top = Math.Max(top, Math.Max(pd.AsSup[j, 0], pd.AsSup[j, 1]));
                if (pd.Nib[j] > 0) top = Math.Max(top, Bend(pd.Nib[j], j == main ? d1 : d2));
                // pa trarë: rrjeta e sipërme mban shiritin e mesit; shtesat mbi kolonat bëjnë pjesën tjetër
                if (pd.Flat) top = Math.Max(top, Bend(Take(pd.MidTop[j], pd.Fe?.Mesh[j]), j == main ? d1 : d2)); else if (pd.Fe is { } fm) top = Math.Max(top, Bend(fm.Mesh[j], j == main ? d1 : d2));
                if (s.Kind == SlabKind.Raft) top = pd.AsBot[j];
                // radieri: rrjeta (e njëjta në të dy faqet) mban edhe plasaritjen te hapësira dhe te shiriti i mesit; me Ø më të madh duhet më shumë hekur
                pd.DMesh[j] = j == main ? d1 : d2;
                if (Cracks(s) && s.Kind != SlabKind.Raft)
                {
                    // soleta: poshtë hapësira; sipër konsoli ose shiriti i mesit (mbështetjet marrin shtesat e tyre)
                    double dj = pd.DMesh[j]; bool lip = pd.Kind[j] == "konsol"; pd.MqMesh[j] = lip ? 0 : Quasi(pd, pd.MSpan[j], pd.FeServe?.Span[j]);
                    pd.MqTop[j] = lip ? Math.Max(Quasi(pd, pd.MSup[j, 0], pd.FeServe?.Sup[j, 0]), Quasi(pd, pd.MSup[j, 1], pd.FeServe?.Sup[j, 1])) : Quasi(pd, pd.Flat ? pd.MidTop[j] : 0, pd.FeServe?.Mesh[j]);
                    double Grow(double a0, double m) { for (int i = 0; i < 12; i++) { double a = Crack.Steel(m, s.H, dj, Pick(a0, dias, r.SlabSpacing).D, fck, Wk(s)); if (!double.IsFinite(a) || a <= a0) break; a0 = a; } return a0; }
                    pd.AsBot[j] = Math.Min(Grow(pd.AsBot[j], pd.MqMesh[j]), lim[j]); top = Grow(top, pd.MqTop[j]);
                }
                if (Cracks(s) && s.Kind == SlabKind.Raft)
                {
                    double dj = pd.DMesh[j], mq = pd.MqMesh[j] = pd.MqTop[j] = Math.Max(Quasi(pd, pd.MSpan[j], pd.FeServe?.Span[j]), Quasi(pd, pd.MidTop[j], pd.FeServe?.Mesh[j])), set = r.RaftMeshDia > 0 && r.RaftMeshSpacing > 0 ? Urim.Area(r.RaftMeshDia) * 1000 / r.RaftMeshSpacing : 0;
                    for (int i = 0; i < 12; i++) { double dia = set >= pd.AsBot[j] - 1 && set > 0 ? r.RaftMeshDia : Pick(pd.AsBot[j], dias, r.SlabSpacing).D, a = Crack.Steel(mq, s.H, dj, dia, fck, r.RaftCrack); if (!double.IsFinite(a) || a <= pd.AsBot[j]) break; pd.AsBot[j] = a; }
                    top = pd.AsBot[j];
                }
                pd.AsTop[j] = Math.Min(top, lim[j]);
                pd.Bot[j] = Pick(pd.AsBot[j], dias, r.SlabSpacing);
                pd.Top[j] = Pick(pd.AsTop[j], dias, r.SlabSpacing);
                if (s.Kind == SlabKind.Raft && r.RaftMeshDia > 0 && r.RaftMeshSpacing > 0)
                {
                    double basis = Urim.Area(r.RaftMeshDia) * 1000 / r.RaftMeshSpacing;
                    if (basis >= pd.AsBot[j] - 1) pd.Bot[j] = pd.Top[j] = (r.RaftMeshDia, r.RaftMeshSpacing);
                    else
                        fd.Warnings.Add($"Radieri {s.Type}: rrjeta bazë Ø{r.RaftMeshDia}/{Num.F(r.RaftMeshSpacing / 10, "0.#")} jep {basis:0} mm²/m, duhen {pd.AsBot[j]:0} mm²/m: u vu Ø{pd.Bot[j].D:0}/{Num.F(pd.Bot[j].S / 10, "0.#")}.");
                }
                // ndryshimet me dorë (redaktori live): rrjetat e soletës sipas drejtimit global X/Y; kontrolli i gjykon
                var mv = s.Id.Length > 0 ? p.Manual.Get(Kind, s.Id) : null;
                if (mv is { Count: > 0 })
                {
                    string ax = Math.Abs(pd.W[j].X) >= Math.Abs(pd.W[j].Y) ? "X" : "Y";
                    if (ManualValues.Mesh(mv, "poshtë " + ax) is { } mb) pd.Bot[j] = (mb.D, mb.S);
                    if (ManualValues.Mesh(mv, "sipër " + ax) is { } mt) pd.Top[j] = (mt.D, mt.S);
                    pd.Manual = true;
                }
                foreach (var q in byHand)
                {
                    bool x = Math.Abs(pd.W[j].X) >= Math.Abs(pd.W[j].Y);
                    if (q.Get(false, x) is { } hb && ManualSpec.ParseStirrups(hb) is { } b1) { pd.Bot[j] = (b1.Dia, b1.SCrit); pd.Manual = true; }
                    if (q.Get(true, x) is { } ht && ManualSpec.ParseStirrups(ht) is { } t1) { pd.Top[j] = (t1.Dia, t1.SCrit); pd.Manual = true; }
                }
            }
            // konsoli nga një tra pa soletë pas: M për metër e mban vetëm përdredhja e traut (EC2 6.3.1(1), 6.3.2); trarët nuk kanë stafa të llogaritura për të
            if (!pd.Flat && s.Kind != SlabKind.Raft)
                for (int j = 0; j < 2; j++)
                    for (int e = 0; e < 2 && pd.Kind[j] == "konsol" && pd.Kind[1 - j] != "hapësirë"; e++)
                    {
                        if (pd.Ends[j, 1 - e] != SlabEnd.Free || pd.Ends[j, e] != SlabEnd.Edge || pd.MSup[j, e] <= 0 || Geom(pi).D[j].E(e) is not { Step: false } en) continue;
                        // vetëm rreshtat pa asgjë pas; kur anash ka traveta, boshllëku deri 1 m (kolona, trau paralel) kalohet nga shufrat fqinje
                        var back = BeamEnds(pi, pd.W[j], pd.W[j] * (e == 0 ? -1 : 1)); int at0 = 0, most0 = back.Count; if (back.Any(z => z.Rib is not null || z.Deep)) { most0 = 0; for (int q = 0, run = 0; q < back.Count; q++) { run = back[q] is { Rib: null, Deep: false } ? run + 1 : 0; if (run > most0) (most0, at0) = (run, q - run + 1); } if (most0 <= 5) continue; en = back[at0 + most0 / 2]; }
                        if (wallPolys.Any(q => Geo.DistToPoly(q, en.Face) < 60 || Geo.Inside(q, en.Face)) || InWallPast(en, pd.W[j] * (e == 0 ? -1 : 1))) continue;
                        if (fl.Beams.FirstOrDefault(b => !b.Free && (Geo.Inside(b.Poly, en.Face + pd.W[j] * (e == 0 ? -40 : 40)))) is not { } bm || bm.H <= 0) continue;
                        double lw = Math.Min(bm.Ln > 0 ? bm.Ln : 1e9, most0 * 200.0) / 1000, T = pd.MSup[j, e] * lw / 2;
                        double tef = bm.W * bm.H / (2 * (bm.W + bm.H)), trd = 2 * (bm.W - tef) * (bm.H - tef) * tef * 0.7 * Eurocode.Fctm(fck) / Eurocode.GammaC / 1e6; if (T <= 0.25 * trd) continue;
                        fd.Check(s, new($"Konsoli {pd.Ln[j] / 1000:0.0} m nga trau {bm.Label}, pa soletë pas", "EC2 6.3.1(1)", $"përdredhje T ≈ {T:0} kNm (TRd,c = {trd:0} kNm)", "trau nuk ka stafa për përdredhje", false, "soletë pas traut, mur, ose stafa të llogaritura për T"));
                    }
            // muri ose kolona mbi panel: prerja në 1 m te mbështetja (EC2 6.2.2) dhe shpimi nën kolonë (6.4)
            for (int j = 0; j < 2 && pd.FeetN > 0; j++)
            {
                if (pd.Feet[j].V <= 0) continue; double dj = j == main ? d1 : d2;
                double v = pd.PEd * pd.Share[j] * pd.Ln[j] / 1000 * (pd.Kind[j] == "konsol" ? 1 : 0.5) + pd.Feet[j].V, vr = WallDesign.VRdc(dj, pd.Kind[j] == "konsol" ? pd.ProvTop(j) : pd.ProvBot(j), fck);
                fd.Check(s, new($"Prerja {(Math.Abs(pd.W[j].X) >= Math.Abs(pd.W[j].Y) ? "X" : "Y")} me ngarkesën mbi soletë (muri/kolona, {pd.FeetN:0} kN)", "EC2 6.2.2", $"{v:0} kN/m", $"≤ {vr:0} kN/m", v <= vr + 0.5, "tra poshtë murit/kolonës ose soletë më e trashë"));
            }
            if (!pd.Flat && s.Kind != SlabKind.Raft)
                foreach (var q in fl.Cuts.Where(q => q.OnSlab && q.Column && FootPanel(q.C) == pi && SlabAt(q.C) == s))
                {
                    double Edge(P2 o, P2 dir, bool holes) => s.Holes.Take(holes ? s.Holes.Count : 0).Prepend(s.Outer).SelectMany(b => PlanSheet.RayAll(b, o, dir)).Select(h => (h - o).Dot(dir)).Where(t => t > 1).DefaultIfEmpty(1e9).Min();
                    double dq = s.H - c - 1.5 * Math.Max(pd.Bot[0].D, pd.Bot[1].D); fd.Punch.Add(Punch(q, plantedN(q), dq, pd.ProvBot(0) / (1000 * dq), pd.ProvBot(1) / (1000 * dq), true, pd, Edge, c, r));
                    if (q.N <= 0) fd.Warnings.Add($"Kolona e transferuar {q.Mark}: mungon NEd nga MIDAS; u mor {plantedN(q):0} kN{(plantedN(q) == 1500 ? "" : " nga ngarkesat e planeve")}.");
                }
            if (ldNet > 0) pd.LdLim = ldNet * Math.Min(r.SlabDeflMore, (pd.Kind[jd] == "konsol" ? pd.ProvTop(jd) : pd.ProvBot(jd)) / asDefl);
            fd.Panels.Add(pd);
        }
        // travetat pas konsoleve: një rresht për çdo soletë, konsoli më i keq
        foreach (var g in hogs.GroupBy(x => x.S)) fd.Check(g.Key, g.MaxBy(x => (x.L.Ok ? 0 : 1e9) + x.U).L);
        // zgjedhjet për redaktorin live: për çdo soletë rrjetat e panelit më të ngarkuar, sipas drejtimit global X/Y
        foreach (var g in fd.Panels.Where(x => x.P.S.Id.Length > 0).GroupBy(x => x.P.S.Id))
        {
            var ch = new Dictionary<string, string>();
            foreach (var pd in g.OrderByDescending(x => Math.Max(x.AsBot[0], x.AsBot[1])))
                for (int j = 0; j < 2; j++)
                {
                    string ax = Math.Abs(pd.W[j].X) >= Math.Abs(pd.W[j].Y) ? "X" : "Y";
                    ch.TryAdd("poshtë " + ax, $"Ø{pd.Bot[j].D:0}/{Num.F(pd.Bot[j].S / 10, "0.#")}");
                    ch.TryAdd("sipër " + ax, $"Ø{pd.Top[j].D:0}/{Num.F(pd.Top[j].S / 10, "0.#")}");
                }
            lock (p.Chosen) p.Chosen[Kind + ":" + g.Key] = ch;
        }

        // ulja: një rresht për çdo soletë, paneli më i keq
        foreach (var g in fd.Panels.Where(x => x.LdLim > 0).GroupBy(x => x.P.S))
        {
            var pd = g.MaxBy(x => x.LdAct / x.LdLim)!; bool tip = !pd.Flat && pd.Kind[pd.Share[0] >= pd.Share[1] ? 0 : 1] == "konsol";
            fd.Check(g.Key, new($"Ulja l/d, {(tip ? "konsoli" : "drita")} {pd.LdL / 1000:0.0} m", "EC2 7.4.2 (7.16)", $"{pd.LdAct:0.0}", $"≤ {pd.LdLim:0.0}", pd.LdAct <= pd.LdLim + 0.05, pd.Flat ? "rrit trashësinë ose shto kapitele" : "rrit trashësinë, ose llogarit uljen (7.4.3)") { Use = pd.LdAct / Math.Max(pd.LdLim, 1), UseBy = "ulja l/d" });
        }

        // ---- 2. shufrat e rrjetave: rreshta me hap s nëpër panel, nga mbështetja në mbështetje ----
        var lines = new Dictionary<(int P, int J, double S), List<Line>>();
        List<Line> Lines(int pi, int j, double sp)
        {
            if (lines.TryGetValue((pi, j, sp), out var got)) return got;
            var (pn, pa) = areas[pi];
            var w = fd.Panels[pi].W[j]; var n = w.Perp;
            if (pn.S.Kind == SlabKind.Raft || fd.Panels[pi].Flat) return lines[(pi, j, sp)] = PolyLines(pn.S, w, sp, fd.Panels[pi].Flat ? wallPolys : null, pi);
            var proj = pa.Cells.Select(c => (T: c.Dot(n), A: c.Dot(w))).ToList();
            double tmin = proj.Min(x => x.T) - G / 2, tmax = proj.Max(x => x.T) + G / 2;
            if (PlanSheet.ClearAlong(pn.Pole, n, fl, obstacles) is { } cl)
            {
                double ta = cl.A.Dot(n), tb = cl.B.Dot(n);
                if (Math.Abs(ta - tmin) < 1.5 * G) tmin = ta;
                if (Math.Abs(tb - tmax) < 1.5 * G) tmax = tb;
            }
            int nb = Math.Max(1, (int)Math.Floor((tmax - tmin - 100) / sp) + 1);
            double t0 = (tmin + tmax) / 2 - (nb - 1) * sp / 2;
            var res = new List<Line>(); var marks = obstacles.SelectMany(q => q).Select(q => q.Dot(n)).Order().ToArray();
            EndInfo Moved(EndInfo e, double by) => e with { Face = e.Face - n * by, Far = e.Far - n * by, Tip = e.Tip - n * by };
            Line Back(Line l, double by) => l with { A = l.A - n * by, B = l.B - n * by, EA = Moved(l.EA, by), EB = Moved(l.EB, by) };
            for (int k = 0; k < nb; k++)
            {
                double t = t0 + k * sp;
                var band = proj.Where(x => Math.Abs(x.T - t) <= G * 0.75).Select(x => x.A).OrderBy(x => x).ToList();
                if (band.Count == 0) continue;
                var runs = new List<(double A0, double A1, List<double> Pts)>();
                var cur = new List<double> { band[0] };
                for (int i = 1; i <= band.Count; i++)
                {
                    if (i < band.Count && band[i] - band[i - 1] <= 2.5 * G) { cur.Add(band[i]); continue; }
                    runs.Add((cur[0], cur[^1], cur)); if (i < band.Count) cur = new List<double> { band[i] };
                }
                foreach (var run in runs)
                {
                    double am = (run.A0 + run.A1) / 2; var row = new List<Line>();
                    // qelizat shihen deri 7.5 cm anash: rreshti vetë mund të bjerë në hapje ose në buzën e saj. Ajo copë nuk vihet (aty janë shufrat rreth hapjes), copat para dhe pas saj po
                    var slit = Slits(pn.S.Holes.Prepend(pn.S.Outer), Cover(pn.S), n, t, run.A0 - G / 2, run.A1 + G / 2); var far = runs.Count == 1 ? new() : Slits(pn.S.Holes.Prepend(pn.S.Outer), Cover(pn.S), n, t, band[0] - G / 2, band[^1] + G / 2).Where(x => !slit.Any(y => Math.Abs(x - y) < 1)).ToList(); bool graze = slit.Count == 0 && Array.BinarySearch(marks, t - 2) is var at && (at < 0 ? ~at : at) is var m0 && m0 < marks.Length && marks[m0] < t + 2;
                    // një rresht mund të ketë disa copa: muri ose hapja që e pret brenda fushës
                    foreach (double a in run.Pts.Append(am).OrderBy(a => Math.Abs(a - am)))
                    {
                        if (row.Any(x => a > x.A.Dot(w) - 1 && a < x.B.Dot(w) + 1)) continue;
                        var o = n * t + w * a; bool own = pa.Contains(o); if (a == am && !own && run.Pts.Count > 1 && !run.Pts.Contains(am) || row.Count > 0 && !own || InObs(o) || slit.Count > 0 && Bare(o, n)) continue;
                        // pika fiks mbi buzën e hapjes: rreshti matet nga ana me beton
                        bool Empty(P2 q) => !InObs(q) && SlabAt(q) is null; if (slit.Count == 0) { bool lo = Empty(o - w * 3), hi = Empty(o + w * 3); if (lo && hi) continue; if (lo || hi) o += w * (lo ? 5 : -5); if (Empty(o)) continue; }
                        // disa buzë në të njëjtin rresht (dy hapje, ose hapja dhe dhëmbi i soletës): secila e pret nga ana e saj
                        Line? ln = null; if (slit.Count == 0) ln = LineAt(o, w, t); foreach (double by in slit) if (LineAt(o + n * by, w, t) is { } cut && Back(cut, by) is var c0) ln = ln is null ? c0 : Common(ln, c0, w);
                        // rreshti fiks mbi faqen e një kolone: kalon anash saj, nuk ndalet te cepi (te kolona e skajit mbaron te buza e soletës)
                        if (graze)
                        {
                            var sides = new[] { 3.0, -3 }.Where(by => !InObs(o + n * by) && SlabAt(o + n * by) is not null).Select(by => LineAt(o + n * by, w, t) is { } l ? Back(l, by) : null).OfType<Line>().ToList();
                            // çdo skaj më vete: te trau pas të cilit soleta vazhdon (kur deri atje ka beton nga të dyja anët e rreshtit); përndryshe përtej kolonës kur rreshti vazhdon, te buza e soletës kur aty mbaron
                            bool Full(EndInfo p, EndInfo q) => Enumerable.Range(0, 11).All(k => q.Far + (p.Far - q.Far) * (k / 10.0) is var v && !Empty(v + n * 3) && !Empty(v - n * 3));
                            bool First(EndInfo p, EndInfo q, double gap) => p.K == SlabEnd.Cont && q.K != SlabEnd.Cont && Full(p, q) || !(q.K == SlabEnd.Cont && p.K != SlabEnd.Cont && Full(q, p)) && (gap > 0) == (Math.Abs(gap) > 1000);
                            if (sides.Count > 0) { Line x = sides[0], y = sides[^1]; var a0 = First(x.EA, y.EA, (y.EA.Far - x.EA.Far).Dot(w)) ? x : y; var b0 = First(x.EB, y.EB, (x.EB.Far - y.EB.Far).Dot(w)) ? x : y; ln = x with { A = a0.A, EA = a0.EA, B = b0.B, EB = b0.EB }; }
                        }
                        // buza e një hapjeje më tej në të njëjtin rresht, mbi të cilën bie shufra: e ndal vetëm ajo hapje, jo kolona a trau pranë
                        if (ln is not null) foreach (double by in far) if (LineAt(o + n * by, w, t) is { } cut)
                            {
                                // te hapja drejtpërdrejt, ose te muri a trau pas të cilit është hapja
                                bool Stop(EndInfo e, P2 d) => e.K == SlabEnd.Hole || e.K == SlabEnd.Edge && pn.S.Holes.Any(h => Geo.Inside(h, e.Far + d * 20));
                                ln = Common(ln, Back(cut, by), w, Stop(cut.EA, w * -1), Stop(cut.EB, w));
                            }
                        // shiriti i ndarë: shufrat paralele me trarin priten te kufiri i pjesës, me mbivendosje me fqinjin
                        if (ln is not null && bands.Contains(pi))
                        {
                            double lo = run.A0 - G / 2, hi = run.A1 + G / 2;
                            if (ln.A.Dot(w) < lo - 200) { var q = n * t + w * lo; ln = ln with { A = q, EA = new EndInfo(SlabEnd.Lap, q, q, q, -1) }; }
                            if (ln.B.Dot(w) > hi + 200) { var q = n * t + w * hi; ln = ln with { B = q, EB = new EndInfo(SlabEnd.Lap, q, q, q, -1) }; }
                        }
                        if (ln is null || (ln.B - ln.A).Len < 150) continue;
                        row.Add(ln); if (!res.Any(x => Math.Abs(x.T - t) < 1 && (x.A - ln.A).Len < 5)) res.Add(ln);
                    }
                }
            }
            lines[(pi, j, sp)] = res;
            if (Trace is not null)
                foreach (var l in res)
                    Trace.Add($"p{pi} j{j} s{sp} T={l.T:0} A=({l.A.X:0},{l.A.Y:0}) {l.EA.K}{(l.EA.Next >= 0 ? "→p" + l.EA.Next : "")} far=({l.EA.Far.X:0},{l.EA.Far.Y:0})  B=({l.B.X:0},{l.B.Y:0}) {l.EB.K}{(l.EB.Next >= 0 ? "→p" + l.EB.Next : "")} far=({l.EB.Far.X:0},{l.EB.Far.Y:0})");
            return res;
        }

        // rreshti kalon në hapje (ose jashtë skajit) apo më afër se mbulesa prej buzës së saj, paralel me të: sa zhvendoset matja e tij që buza ta presë; null = jo
        List<double> Slits(IEnumerable<IReadOnlyList<P2>> rings, double c, P2 n, double t, double a0, double a1)
        {
            var got = new List<(double E, double By)>(); var w = n.Perp * -1; bool Empty(P2 x) => !InObs(x) && SlabAt(x) is null;
            foreach (var h in rings)
                for (int i = 0; i < h.Count; i++)
                {
                    P2 a = h[i], b = h[(i + 1) % h.Count]; if (Math.Abs((b - a).Dot(n)) > 2) continue; double e = (a.Dot(n) + b.Dot(n)) / 2 - t; if (Math.Abs(e) >= Math.Max(c, 100)) continue;
                    double s0 = Math.Max(a0, Math.Min(a.Dot(w), b.Dot(w))), s1 = Math.Min(a1, Math.Max(a.Dot(w), b.Dot(w))); if (s1 - s0 < 20) continue;
                    // ana ku nuk ka beton (pjesa e buzës brenda traut ose murit nuk numërohet)
                    double side = 0; foreach (double k in new[] { 0.5, 0.15, 0.85 }) { var m = n * (t + e) + w * (s0 + (s1 - s0) * k); bool up = Empty(m + n * 3), dn = Empty(m - n * 3); if (up != dn) { side = up ? 1 : -1; break; } }
                    if (side != 0 && e * side < c - 1 && e * side > -100 && e + side * 3 is var by && !got.Any(x => Math.Abs(x.By - by) < 1)) got.Add((Math.Abs(e), by));
                }
            return got.OrderBy(x => x.E).Select(x => x.By).ToList();
        }
        // pjesa e përbashkët e dy matjeve të të njëjtit rresht
        static Line Common(Line x, Line y, P2 w, bool stopA = true, bool stopB = true) { double da = (y.A - x.A).Dot(w), db = (x.B - y.B).Dot(w); bool a = stopA && (da > 1 || da > -1 && (y.EA.Far - x.EA.Far).Dot(w) > 1), b = stopB && (db > 1 || db > -1 && (x.EB.Far - y.EB.Far).Dot(w) > 1); return x with { A = a ? y.A : x.A, EA = a ? y.EA : x.EA, B = b ? y.B : x.B, EB = b ? y.EB : x.EB }; }
        // pika e rreshtit në hapje, ose më afër se mbulesa prej saj (edhe fiks mbi buzë)
        bool Bare(P2 q, P2 n) { double c = p.Info.CoverSlab - 1; foreach (double k in new[] { -c, 0, c }) foreach (double v in new[] { -2, 2.0 }) if (q + n * k + n.Perp * v is var x && !InObs(x) && SlabAt(x) is null) return true; return false; }

        // hapat e rrjetës për shtesat mbi kolonat: te zonat vazhdojnë me të njëjtin hap edhe matanë kufirit
        List<double> Rows(int pi, int j, double sp)
        {
            var ts = Lines(pi, j, sp).Select(l => l.T).Distinct().OrderBy(t => t).ToList(); if (ts.Count == 0 || !zones.ContainsKey(pi)) return ts;
            var n = fd.Panels[pi].W[j].Perp; var all = areas[pi].P.S.Outer.Select(q => q.Dot(n)).ToList(); int a = (int)Math.Ceiling((all.Min() - ts[0]) / sp), b = (int)Math.Floor((all.Max() - ts[0]) / sp);
            return Enumerable.Range(a, Math.Max(0, b - a + 1)).Select(k => ts[0] + k * sp).ToList();
        }

        // rreshtat nëpër gjithë poligonin e soletës (radieri): ndërprerjet vetëm te skajet dhe hapjet; te zonat edhe te kufiri
        List<Line> PolyLines(PlanSheet.SlabEl sl, P2 w, double sp, List<IReadOnlyList<P2>>? walls = null, int pi = -1)
        {
            var n = w.Perp; bool zoned = zones.TryGetValue(pi, out var zone); IReadOnlyList<P2> outer = zoned ? zone.Poly : sl.Outer;
            // te kufiri kalon me l0 të plotë shufra që e pret më drejt; tjetra ndalet te kufiri: të dyja kanë ≥ l0 bashkë, pa dy rrjeta njëra mbi tjetrën
            EndInfo Edge(bool hole, P2 at, P2 dout)
            {
                // soleta ngjitur pa tra (ballkoni, fusha e vizatuar më vete): rrjeta kalon te ajo me gjysmën e mbivendosjes, si te soletat me trarë
                if (!hole && sl.Kind != SlabKind.Raft && at + dout * 60 is var pass && !InObs(pass) && SlabAt(pass) is { } next && next != sl && next.Kind != SlabKind.Ramp && PanelAt(pass) is >= 0 and var np && !Off(at - dout * 60, pass)) return new EndInfo(SlabEnd.Lap, at, at, at, np);
                if (hole || !zoned) return new EndInfo(hole ? SlabEnd.Hole : SlabEnd.Free, at, at, at, -1);
                foreach (var cut in zone.Cuts)
                    for (int i = 0; i + 1 < cut.Count; i++)
                    {
                        if (Geo.DistToSeg(at, cut[i], cut[i + 1]) > 20) continue; int nb = zone.Group.Where(k => k != pi && Geo.Inside(zones[k].Poly, at + dout * 40)).DefaultIfEmpty(-1).First(); if (nb < 0) continue;
                        var ne = (cut[i + 1] - cut[i]).Unit.Perp; double mine = Math.Abs(w.Dot(ne)), other = Math.Abs(fd.Panels[nb].W.MaxBy(v => Math.Abs(v.Dot(w))).Dot(ne));
                        return new EndInfo(SlabEnd.Lap, at, at, at, mine > other + 1e-3 || Math.Abs(mine - other) <= 1e-3 && pi < nb ? LapFull : LapStop);
                    }
                return new EndInfo(SlabEnd.Free, at, at, at, -1);
            }
            var ts = outer.Select(q => q.Dot(n)).ToList();
            double tmin = ts.Min(), tmax = ts.Max();
            // rrezja nis 1 m para soletës (jo nga origjina: projektet larg origjinës nuk i humbin shufrat)
            double wmin = outer.Min(q => q.Dot(w)) - 1000;
            int nb = Math.Max(1, (int)Math.Floor((tmax - tmin - 100) / sp) + 1);
            double t0 = (tmin + tmax) / 2 - (nb - 1) * sp / 2;
            var res = new List<Line>();
            var polys = sl.Holes.Select(h => (P: (IReadOnlyList<P2>)h, Hole: true)).Prepend((P: outer, Hole: false)).ToList();
            for (int k = 0; k < nb; k++)
            {
                double t = t0 + k * sp;
                var o = n * t + w * wmin;
                // rreshti mbi një brinjë paralele (p.sh. buza e hapjes): prerjet llogariten pak më tej, që të mos dalin copa
                var slits = Slits(polys.Select(x => x.P), Cover(sl), n, t, -1e9, 1e9); if (slits.Count == 0) slits.Add(0);
                P2 oc = o; List<(double A0, double A1, bool H0, bool H1)>? parts = null;
                // disa buzë në të njëjtin rresht: mbetet vetëm pjesa që është në beton te secila matje
                foreach (double by in slits)
                {
                    double tr = t + by; for (int g = 0; g < 5 && polys.Select(x => x.P).Concat(walls ?? new()).Any(pp => pp.Any(v => Math.Abs(v.Dot(n) - tr) < 2)); g++) tr += 3;
                    var at = o + n * (tr - t); if (parts is null) oc = at; var hits = new List<(double A, bool Hole)>();
                    foreach (var (poly, hole) in polys)
                        foreach (var q in PlanSheet.RayAll(poly, at, w)) hits.Add(((q - at).Dot(w), hole));
                    hits = hits.OrderBy(x => x.A).ToList(); var own = new List<(double A0, double A1, bool H0, bool H1)>();
                    for (int i = 0; i + 1 < hits.Count; i++)
                        if (hits[i + 1].A - hits[i].A >= 1 && at + w * ((hits[i].A + hits[i + 1].A) / 2) is var mid && Geo.Inside(outer, mid) && !sl.Holes.Any(h => Geo.Inside(h, mid))) own.Add((hits[i].A, hits[i + 1].A, hits[i].Hole, hits[i + 1].Hole));
                    parts = parts is null ? own : parts.SelectMany(x => own.Select(y => (A0: Math.Max(x.A0, y.A0), A1: Math.Min(x.A1, y.A1), H0: x.A0 >= y.A0 ? x.H0 : y.H0, H1: x.A1 <= y.A1 ? x.H1 : y.H1))).Where(x => x.A1 > x.A0).ToList();
                }
                foreach (var (a0, a1, h0, h1) in parts!)
                {
                    if (a1 - a0 < 150) continue;
                    var pa = o + w * a0; var pb = o + w * a1;
                    var ea = Edge(h0, pa, w * -1);
                    var eb = Edge(h1, pb, w);
                    // soleta pa trarë: muret (bërthama) janë mbështetje, shufra hyn në mur deri te faqja e largët
                    var cuts = new List<(double E0, double E1)>();
                    if (walls is not null)
                        foreach (var wp in walls)
                        {
                            var hs = PlanSheet.RayAll(wp, oc, w).Select(q => (q - oc).Dot(w)).OrderBy(x => x).ToList();
                            for (int k2 = 0; k2 + 1 < hs.Count; k2 += 2)
                                if (hs[k2 + 1] > a0 && hs[k2] < a1 && hs[k2 + 1] - hs[k2] > 1) cuts.Add((hs[k2], hs[k2 + 1]));
                        }
                    double cur = a0; var ce = ea;
                    foreach (var (e0, e1) in cuts.OrderBy(x => x.E0))
                    {
                        if (e0 - cur >= 150)
                        {
                            var f0 = o + w * e0; var f1 = o + w * Math.Min(e1, a1);
                            res.Add(new Line(t, o + w * cur, f0, ce, new EndInfo(SlabEnd.Edge, f0, f1, f1, -1)));
                        }
                        if (e1 >= a1) { cur = a1; break; }
                        var g0 = o + w * e1; var g1 = o + w * Math.Max(e0, a0);
                        ce = new EndInfo(SlabEnd.Edge, g0, g1, g1, -1);
                        cur = e1;
                    }
                    if (a1 - cur >= 150) res.Add(new Line(t, o + w * cur, pb, ce, eb));
                }
            }
            return res;
        }

        double Leg(double h, double c) => Math.Max(100, Num.Down(h - 2 * c, 50));
        // këmba poshtë në tra/mur që shufra të ketë lbd (EC2 8.4.4) nga faqja e mbështetjes
        double Hook(double dia, EndInfo e, double leg, double c) => Math.Max(leg, Num.Up(r.Anchorage(dia) - (e.Far - e.Face).Len + c, 50));
        // rreshtat ku matet hekuri: jo ata afër skajeve të fushës, deri n copë të shpërndara njëlloj
        List<Line> Inner(List<Line> ls, int n)
        {
            if (ls.Count == 0) return ls; double t0 = ls.Min(x => x.T), t1 = ls.Max(x => x.T), half = Math.Min(500, (t1 - t0) / 2); var mid = ls.Where(x => x.T >= t0 + half - 1 && x.T <= t1 - half + 1).OrderBy(x => x.T).ToList();
            if (mid.Count == 0) mid = new() { ls.OrderBy(x => Math.Abs(x.T - (t0 + t1) / 2)).First() }; return mid.Count <= n ? mid : Enumerable.Range(0, n).Select(i => mid[(int)Math.Round(i * (mid.Count - 1.0) / (n - 1))]).ToList();
        }
        // gjysma e brezit 1 m ku mesatarizohet hekuri; te fushat e ngushta sa vetë fusha
        double Strip(List<Line> ls) => ls.Count < 2 ? 500 : Math.Clamp((ls.Max(x => x.T) - ls.Min(x => x.T)) / 2, 150, 500);

        for (int pi = 0; pi < fd.Panels.Count; pi++)
        {
            var pd = fd.Panels[pi];
            var s = pd.P.S;
            double c = Cover(s), leg = Leg(s.H, c);
            // radieri mbi dy rrjeta (edhe kur kufirin e cakton inxhinieri): copat e skajeve çdo 50 cm (pjesa tjetër hyn te mbivendosja), që tabela të ketë pak pozicione
            bool few = zones.TryGetValue(pi, out var zw) && zw.Cuts.Count > 0 || s.Kind == SlabKind.Raft && hands?.Any(h => h.Slab == s && h.Hand.Cuts is not null) == true;
            double slope = 0;
            if (s.Kind == SlabKind.Ramp && !double.IsNaN(s.ZLow) && s.Down.Len > 0.5)
            {
                var proj = s.Outer.Select(q => q.Dot(s.Down.Unit)).ToList();
                double run = proj.Max() - proj.Min();
                if (run > 1) slope = (s.Z - s.ZLow) / run;
            }
            for (int j = 0; j < 2; j++)
            {
                var w = pd.W[j];
                foreach (var layer in new[] { SlabLayer.Bottom, SlabLayer.Top })
                {
                    var (dia, sp) = layer == SlabLayer.Bottom ? pd.Bot[j] : pd.Top[j];
                    double lap = r.Lap(dia);
                    var bars = new List<(int Piece, SlabBar B)>();
                    var ls = Lines(pi, j, sp);
                    var longs = new List<LongRow>();
                    double tRow = ls.Count > 0 ? ls.Min(x => x.T) : 0;
                    for (int li = 0; li < ls.Count; li++)
                    {
                        var ln = ls[li];
                        // gjysma e mbivendosjes te bashkimi, dhe largësia deri te buza e soletës ose e hapjes më tej
                        double HalfLap(EndInfo e) => Num.Up(Math.Max(lap, e.Next >= 0 && e.Next < fd.Panels.Count && fd.Panels[e.Next] is { } nx ? r.Lap((layer == SlabLayer.Bottom ? nx.Bot : nx.Top).Where((_, k) => Math.Abs(nx.W[k].Dot(w)) > 0.9).Select(x => x.D).DefaultIfEmpty(dia).Max()) : 0) / 2, 50);
                        bool Void(P2 q) => !InObs(q) && SlabAt(q) is null;
                        double Open(P2 q0, P2 dout) { double t = double.MaxValue; foreach (double k in new[] { 0.0, 3, -3 }) { var q = q0 + dout.Perp * k; foreach (var x in fl.Slabs.SelectMany(z => z.Holes.Prepend(z.Outer))) foreach (var h in PlanSheet.RayAll(x, q, dout)) if ((h - q).Dot(dout) is > 20 and var v && v < t && Void(h + dout * 20)) t = v; } return t; }
                        // skajet: pika e shufrës dhe këmba
                        (P2 At, double Leg, bool Ext) End(EndInfo e, P2 dout)
                        {
                            bool bottom = layer == SlabLayer.Bottom;
                            switch (e.K)
                            {
                                // konsoli pa vazhdim drejt (tra pa soletë pas, ose soleta tjetër në tjetër kuotë): këmba plotëson ankorimin në tra
                                // konsoli te bashkimi me një soletë që mbahet anash: shufrat kalojnë mbështetjen e saj me lbd
                                case SlabEnd.Lap when !bottom && e.Joint && !e.Step && pd.SideIn[j, dout.Dot(w) > 0 ? 1 : 0] is > 0 and var aside:
                                    double far1 = Num.Up(aside + Eurocode.Anchorage(dia, fck, fyk, bent: false), 50), near = double.MaxValue; var pk = e.Face + dout * 60;
                                    // te soleta pa trarë shufra kalon nëpër kolonë, si rrjeta e saj
                                    bool open = flatSlabs.Contains(areas[e.Next].P.S);
                                    foreach (var o in obstacles.Where(o => !open || !supCols.Any(q => ReferenceEquals(q.Poly, o))).Concat(fl.Slabs.SelectMany(x => x.Holes.Prepend(x.Outer)))) foreach (var h in PlanSheet.RayAll(o, pk, dout)) { double t = (h - pk).Dot(dout); if (t > 1 && t < near) near = t; }
                                    return (e.Face + dout * Math.Max(Num.Up(lap / 2, 50), Math.Min(far1, Num.Down(near + 60 - c, 50))), 0, true);
                                case SlabEnd.Edge when !bottom && e.Rib is not null && pd.Kind[j] == "konsol" && pd.RibIn[j, dout.Dot(w) > 0 ? 1 : 0] is > 0 and var into:
                                    double full = Math.Max(into, Num.Up(Eurocode.Anchorage(dia, fck, fyk, bent: false) + s.H, 50)), stop = double.MaxValue; var pj = e.Far + dout * 60;
                                    foreach (var o in obstacles.Concat(fl.Slabs.SelectMany(x => x.Holes.Prepend(x.Outer)))) foreach (var h in PlanSheet.RayAll(o, pj, dout)) { double t = (h - pj).Dot(dout); if (t > 1 && t < stop) stop = t; }
                                    return (e.Far + dout * Math.Min(full, Num.Down(stop + 60 - c - 50, 50)), 0, true);
                                // rreshti i matur nga ana e kolonës, kur vetë kalon pranë saj: mbaron te buza e soletës, jo te faqja tjetër e kolonës
                                case SlabEnd.Edge when Open(e.Face + dout * 5, dout) + 5 is var rim && rim < (e.Far - e.Face).Dot(dout) - 1: return (e.Face + dout * (rim - c), bottom ? 0 : -leg, false);
                                case SlabEnd.Edge: return (e.Far - dout * c, bottom ? 0 : -(pd.Kind[j] == "konsol" ? Hook(dia, e, leg, c) : leg), false);
                                case SlabEnd.Cont:
                                    if (bottom) return (e.Far - dout * c, 0, false);
                                    // rrjeta e sipërme vazhdon përtej trarit: lap/2; konsoli: ≥ drita e konsolit
                                    double ext = pd.Kind[j] == "konsol" ? Math.Max(lap, pd.Ln[j]) : lap / 2;
                                    double room = double.MaxValue;
                                    var pr = e.Far + dout * 60;
                                    // soleta përtej traut mbaron pikërisht mbi rresht (buza anësore e ballkonit): shufra mbyllet te trau
                                    if (Void(pr + dout.Perp * 3) || Void(pr - dout.Perp * 3)) return (e.Far - dout * c, -leg, false);
                                    foreach (var o in obstacles.Concat(fl.Slabs.SelectMany(x => x.Holes.Prepend(x.Outer))))
                                        foreach (var h in PlanSheet.RayAll(o, pr, dout)) { double t = (h - pr).Dot(dout); if (t > 1 && t < room) room = t; }
                                    // te buza e hapjes ose e soletës përtej traut shufra mbaron me këmbë, si rrjeta e asaj soletë
                                    if (Open(e.Far + dout * 5, dout) + 5 is var end && end < room + 61 && end - c < ext && end - c >= 50) return (e.Far + dout * (end - c), -Math.Min(leg, Leg(SlabAt(pr)?.H ?? s.H, c)), false);
                                    ext = Math.Min(ext, room + 60 - c);
                                    return (e.Far + dout * ext, 0, true);
                                case SlabEnd.Lip: return (e.Tip - dout * c, bottom ? leg : -leg, false);
                                case SlabEnd.Lap when e.Step: return (e.Face - dout * c, bottom ? leg : -leg, false);
                                case SlabEnd.Lap when e.Next == LapStop: return (e.Face, 0, true);
                                case SlabEnd.Lap when e.Next == LapFull:
                                    double past = Num.Up(lap, 50), free = double.MaxValue; var o0 = e.Face + dout * 5;
                                    foreach (var q in s.Holes.Prepend(s.Outer)) foreach (var h in PlanSheet.RayAll(q, o0, dout)) { double t = (h - e.Face).Dot(dout); if (t > 6 && t < free) free = t; }
                                    return free >= past + c ? (e.Face + dout * past, 0, true) : (e.Face + dout * (free - c), bottom ? leg : -leg, false);
                                // te bashkimi: gjysma e mbivendosjes së shufrës më të trashë nga të dy anët
                                case SlabEnd.Lap when Open(e.Face + dout * 5, dout) + 5 is var gap && gap - c < HalfLap(e):
                                    return gap - c < 50 ? (e.Face - dout * c, bottom ? leg : -leg, false) : (e.Face + dout * (gap - c), bottom ? leg : -leg, false);
                                case SlabEnd.Lap: return (e.Face + dout * HalfLap(e), 0, true);
                                default: return (e.Face - dout * c, bottom ? leg : -leg, false);
                            }
                        }
                        var (pa_, la, xa) = End(ln.EA, w * -1);
                        var (pb_, lb, xb) = End(ln.EB, w); var (ka, kb) = (xa && ln.EA.K == SlabEnd.Edge ? SlabEnd.Cont : ln.EA.K, xb && ln.EB.K == SlabEnd.Edge ? SlabEnd.Cont : ln.EB.K);
                        // gjatësia në 5 cm: me zgjatim → zgjatet ai skaj; përndryshe shkurtohet në mes (mbulesa rritet ≤ 2.5 cm)
                        double l0 = (pb_ - pa_).Dot(w);
                        if (l0 < 200) continue;
                        double lr = xa || xb ? Num.Up(l0, 50) : Num.Down(l0, 50);
                        if (few && (ln.EA.K == SlabEnd.Lap || ln.EB.K == SlabEnd.Lap))
                        {
                            double legs = Math.Abs(la) + Math.Abs(lb), want = Num.Up(lr + legs - 0.5, 500) - legs; if (lr + legs <= r.MaxBarLength) want = Math.Min(want, r.MaxBarLength - legs);
                            var (tip, dir) = xb ? (pb_, w) : (pa_, w * -1); double free = double.MaxValue; foreach (var q in s.Holes.Prepend(s.Outer)) foreach (var h in PlanSheet.RayAll(q, tip - dir * 5, dir)) free = Math.Min(free, Math.Max(0, (h - tip).Dot(dir)));
                            if (want - l0 + c <= free) lr = want;
                        }
                        double diff = lr - l0;
                        if (xb) pb_ += w * diff; else if (xa) pa_ -= w * diff; else { pa_ -= w * (diff / 2); pb_ += w * (diff / 2); }
                        // rampa: gjatësia e vërtetë përgjatë pjerrësisë
                        if (slope > 1e-4) lr = Num.Up(lr * Math.Sqrt(1 + Math.Pow(slope * w.Dot(s.Down.Unit), 2)), 50);
                        double total = lr + Math.Abs(la) + Math.Abs(lb);
                        // > 12 m: shufra të plota në mes, prerja te e para dhe e fundit; rreshtat fqinjë i kanë bashkimet ≥ 1.3·l0 larg
                        if (total <= r.MaxBarLength)
                        {
                            bars.Add((0, new SlabBar(ln.T, pa_, pb_, la, lb, total, ka, kb)));
                            continue;
                        }
                        longs.Add(new LongRow(ln.T, (int)Math.Round((ln.T - tRow) / sp), pa_, pb_, la, lb, lr, ka, kb, slope > 1e-4));
                    }
                    CutRows(longs, bars, w, sp, Num.Up(lap, 50), r.MaxBarLength, r.StockLength, few);
                    Group(fd, bars, layer, SlabSet.Mesh, w, dia, sp, pi);
                    double asNeed = layer == SlabLayer.Bottom ? pd.AsBot[j] : pd.AsTop[j]; if (asNeed <= 0 || ls.Count == 0) continue;
                    bool wide = pd.Flat || s.Kind == SlabKind.Raft; var rows = Inner(ls, wide ? 24 : 7);
                    fd.Needs.Add(new SlabNeed { Kind = "hapësira", Panel = pi, J = j, W = w, Layer = layer, Need = asNeed, Prov = layer == SlabLayer.Bottom ? pd.ProvBot(j) : pd.ProvTop(j), Half = Strip(ls), Mq = layer == SlabLayer.Bottom ? pd.MqMesh[j] : pd.MqTop[j], WkMax = Wk(s), H = s.H, D = pd.DMesh[j], DiaAuto = layer == SlabLayer.Bottom ? pd.Bot[j].D : pd.Top[j].D,
                        Pts = rows.SelectMany(x => { double len = (x.B - x.A).Len; int k = wide ? Math.Clamp((int)(len / 2500), 1, 12) : 1; return Enumerable.Range(0, k).Select(i => x.A + (x.B - x.A) * ((i + 0.5) / k)); }).ToList() });
                }
            }
        }

        // shufrat sipër të soletës pas trarit që mban një konsol në tjetër kuotë: As e konsolit, me këmbë në tra dhe të paktën sa drita e tij brenda
        void Behind(int pi, int j, int tip, double need, double over)
        {
            var pd = fd.Panels[pi]; var w = pd.W[j]; var (dm, sp) = pd.Top[j]; double c = Cover(pd.P.S), leg = Leg(pd.H, c), extra = need - pd.ProvTop(j);
            var at = Lines(pi, j, sp).SelectMany(l => new[] { (l.T, E: l.EA, D: w * -1), (l.T, E: l.EB, D: w) }).Where(x => x.E.Next == tip && x.E.Step && x.E.K == SlabEnd.Edge).ToList(); if (at.Count == 0) return;
            var dias = r.SlabDia.Select(x => (double)x).ToArray(); int per = 1; double dia = 0;
            if (extra > 1) (dia, per) = Extra(SlabLayer.Top, extra, sp, dm, dias, pd.H);
            double reach = Math.Max(Num.Up(Math.Max(over, r.SlabExtraReach * pd.Ln[j]), 50), r.Anchorage(Math.Max(dia, 8))); var bars = new List<(int, SlabBar)>();
            if (dia > 0)
                foreach (var (t, e, d) in at)
                    for (int q = 0; q < per; q++)
                    {
                        double dt = Slot(per, q, sp, dm, dia); var off = w.Perp * dt; if (!areas[pi].A.Contains(e.Face - d * 60 + off) || InObs(e.Face - d * 60 + off)) continue;
                        double hook = Hook(dia, e, leg, c), lr = Num.Up((e.Far - e.Face).Len - c + reach, 50); var a = e.Far - d * c + off; var b = a - d * lr; bool back = d.Dot(w) > 0;
                        bars.Add((0, new SlabBar(t + dt, back ? b : a, back ? a : b, back ? 0 : -hook, back ? -hook : 0, lr + hook, back ? SlabEnd.Cont : SlabEnd.Edge, back ? SlabEnd.Edge : SlabEnd.Cont)));
                    }
            if (bars.Count > 0) Group(fd, bars, SlabLayer.Top, SlabSet.Extra, w, dia, sp / per, pi);
            var ls = Lines(pi, j, sp).Where(l => l.EA.Next == tip || l.EB.Next == tip).ToList();
            fd.Needs.Add(new SlabNeed { Kind = "konsoli", Panel = pi, J = j, W = w, Layer = SlabLayer.Top, Need = need, Prov = pd.ProvTop(j) + (dia > 0 ? Urim.Area(dia) * 1000 * per / sp : 0), Half = Strip(ls), Reach = dia > 0 ? reach : 0, In = at[0].D * -1, Pts = Inner(ls, 7).Select(l => l.EA.Next == tip ? l.EA.Face : l.EB.Face).ToList() });
        }

        // ---- 2b. qoshja e ballkonit L: katrori a × a varet te të dy krahët, gjysma te secili në gjerësinë a ngjitur me qoshen: +p·a²/4 mbi p·a²/2 ----
        for (int pi = 0; pi < fd.Panels.Count; pi++)
        {
            var pd = fd.Panels[pi]; if (!pd.Corner) continue; double c = Cover(pd.P.S);
            for (int j = 0; j < 2; j++)
            {
                var (dia0, sp) = pd.Top[j]; var w = pd.W[j]; var n = w.Perp; double a = pd.Ln[1 - j], m = Math.Max(pd.MSup[j, 0], pd.MSup[j, 1]); var ts = Geom(pi).Free.Select(q => q.Dot(n)).Distinct().ToList();
                bool Near(double t) => ts.Any(x => Math.Abs(x - t) <= a); var rows = Lines(pi, j, sp).Where(l => Near(l.T) && (Held(l.EA.K) || Held(l.EB.K))).ToList(); if (rows.Count == 0 || m <= 0) continue;
                double need = Bend(1.5 * m, pd.H - c - 1.5 * dia0), extra = need - pd.ProvTop(j); var dias = r.SlabDia.Select(x => (double)x).ToArray(); double dia = extra <= 1 ? 0 : dias.FirstOrDefault(d => Urim.Area(d) * 1000 / sp >= extra); if (extra > 1 && dia == 0) dia = dias[^1];
                if (dia > 0)
                {
                    var bars = fd.Sets.Where(x => x.Role == SlabSet.Mesh && x.Layer == SlabLayer.Top && x.Panel == pi && Math.Abs(x.W.Dot(w)) > 0.95).SelectMany(x => x.Bars).Where(b => rows.Any(l => Math.Abs(l.T - b.T) < 1))
                        .Select(b => b with { T = b.T + sp / 2, S = b.S + n * (sp / 2), E = b.E + n * (sp / 2) }).Where(b => SlabAt((b.S + b.E) / 2) is not null || InObs((b.S + b.E) / 2)).Select(b => (0, b)).ToList();
                    Group(fd, bars, SlabLayer.Top, SlabSet.Extra, w, dia, sp, pi);
                }
                fd.Needs.Add(new SlabNeed { Kind = "konsoli", Panel = pi, J = j, W = w, Layer = SlabLayer.Top, Need = need, Prov = pd.ProvTop(j) + (dia > 0 ? Urim.Area(dia) * 1000 / sp : 0), Half = Strip(rows), Pts = Inner(rows, 7).Select(l => Held(l.EA.K) ? l.EA.Face : l.EB.Face).ToList() });
            }
        }

        // sa larg shkon betoni (soletë, tra, mur) nga o në drejtimin d, deri te limit
        double Ahead(P2 o, P2 d, double limit)
        {
            var at = fl.Slabs.SelectMany(s => s.Holes.Prepend(s.Outer)).Concat(obstacles).SelectMany(q => PlanSheet.RayAll(q, o, d)).Select(h => (h - o).Dot(d)).Where(t => t > 0 && t < limit).Append(limit).OrderBy(t => t).ToList(); double cur = 0;
            foreach (double t in at) { if (t - cur > 2 && o + d * ((cur + t) / 2) is var m && !InObs(m) && SlabAt(m) is null) return cur; cur = t; }
            return limit;
        }

        // ---- 3. shtesat e sipërme mbi mbështetjet e vazhduara ----
        var done = new HashSet<string>();
        for (int pi = 0; pi < fd.Panels.Count; pi++)
        {
            var pd = fd.Panels[pi];
            if (pd.P.S.Kind == SlabKind.Raft || pd.Flat) continue;
            for (int j = 0; j < 2; j++)
            {
                var w = pd.W[j];
                var (mdia, msp) = pd.Top[j];
                var ls = Lines(pi, j, msp);
                foreach (int side in new[] { 0, 1 })
                {
                    var groups = ls.Select(l => side == 0 ? l.EA : l.EB).Where(e => e.K == SlabEnd.Cont || e.K == SlabEnd.Edge && e.Step).GroupBy(e => e.Next);
                    foreach (var gq in groups)
                    {
                        int nx = gq.Key;
                        string key = $"{Math.Min(pi, nx)}|{Math.Max(pi, nx)}|{(Math.Abs(w.X) >= Math.Abs(w.Y) ? "X" : "Y")}";
                        if (!done.Add(key)) continue;
                        var nd = nx >= 0 && nx < fd.Panels.Count ? fd.Panels[nx] : null;
                        int jn = nd is null ? -1 : Math.Abs(nd.W[0].Dot(w)) > 0.95 ? 0 : Math.Abs(nd.W[1].Dot(w)) > 0.95 ? 1 : -1;
                        double need = pd.AsSup[j, side];
                        if (nd is not null && jn >= 0) need = Math.Max(need, Math.Max(nd.AsSup[jn, 0], nd.AsSup[jn, 1]));
                        double cap = pd.ProvTop(j);
                        if (nd is not null && jn >= 0) cap = Math.Min(cap, nd.ProvTop(jn));
                        double extra = need - cap;
                        bool lip = pd.Kind[j] == "konsol" || nd is not null && jn >= 0 && nd.Kind[jn] == "konsol";
                        // te konsoli momenti i mbështetjes është ai i konsolit (ekuilibri i nyjës), jo ai i fushës së brendshme
                        double asLip = Math.Max(pd.Kind[j] == "konsol" ? pd.AsSup[j, side] : 0, nd is not null && jn >= 0 && nd.Kind[jn] == "konsol" ? Math.Max(nd.AsSup[jn, 0], nd.AsSup[jn, 1]) : 0);
                        bool step = gq.First().Step; if (step && !lip) continue;
                        var over = ls.Where(l => (side == 0 ? l.EA : l.EB) is { K: SlabEnd.Cont or SlabEnd.Edge } e0 && e0.Next == nx).ToList(); double have = lip ? Math.Max(pd.Kind[j] == "konsol" ? pd.ProvTop(j) : 0, nd is not null && jn >= 0 && nd.Kind[jn] == "konsol" ? nd.ProvTop(jn) : 0) : cap;
                        // plasaritja mbi mbështetje: ana më e ngarkuar; te konsoli e mban rrjeta e tij
                        double mqS = 0, hS = pd.H, dS = pd.DMesh[j], diaS = mdia; var sWk = pd.P.S; if (!lip && Cracks(sWk)) mqS = Quasi(pd, pd.MSup[j, side], pd.FeServe?.Sup[j, side]);
                        if (!lip && nd is not null && jn >= 0 && Cracks(nd.P.S)) for (int e = 0; e < 2; e++) if (Quasi(nd, nd.MSup[jn, e], nd.FeServe?.Sup[jn, e]) is var mo && mo > mqS) (mqS, hS, dS, sWk) = (mo, nd.H, nd.DMesh[jn], nd.P.S);
                        if (lip) { bool mine0 = pd.Kind[j] == "konsol"; var kp = mine0 ? pd : nd!; int kj = mine0 ? j : jn; (mqS, hS, dS, diaS, sWk) = (kp.MqTop[kj], kp.H, kp.DMesh[kj], kp.Top[kj].D, kp.P.S); }
                        void Need(double prov, double away, double across = 0) => fd.Needs.Add(new SlabNeed
                        {
                            Kind = lip ? "konsoli" : "mbështetja", Panel = pi, J = j, W = w, Layer = SlabLayer.Top, Need = lip ? asLip : need, Prov = prov, Half = Strip(over), Reach = away, Wide = across, In = side == 0 ? w : w * -1, Mq = mqS, WkMax = Wk(sWk), H = hS, D = dS, DiaAuto = diaS,
                            Pts = Inner(over, 7).Select(l => side == 0 ? l.EA.Face : l.EB.Face).ToList(),
                        });
                        bool tears = !lip && Tears(sWk, mqS, dS, (mdia, msp), cap); if (need > 1 && (extra <= 1 && !tears || lip)) Need(have, 0);
                        // soleta në tjetër kuotë: hekuri i konsolit mbaron në tra, momentin e tij e merr soleta pas me shufra të veta, me këmbë në të njëjtin tra
                        if (step && nd is not null && jn >= 0 && (pd.Kind[j] == "konsol") != (nd.Kind[jn] == "konsol")) { if (pd.Kind[j] == "konsol") Behind(nx, jn, pi, asLip, pd.Ln[j]); else Behind(pi, j, nx, asLip, nd.Ln[jn]); }
                        if (extra <= 1 && !tears) continue;
                        // konsoli: rrjeta e tij e sipërme mban momentin dhe hyn ≥ drita e konsolit përtej mbështetjes
                        if (lip) continue;
                        var dias = r.SlabDia.Select(x => (double)x).ToArray();
                        // ndërmjet shufrave të rrjetës: një shtesë në çdo hap (s), ose dy (s/2) kur një nuk mjafton
                        (double D, int Per) Choose(double x, double sp, double mesh) => Extra(SlabLayer.Top, x, sp, mesh, dias, hS);
                        var (pd0, per) = Tight(sWk, mqS, dS, (mdia, msp), cap, extra, msp, Choose);
                        var pick = (D: pd0, S: msp / per);
                        double lnMax = Math.Max(pd.Ln[j], nd is not null && jn >= 0 ? nd.Ln[jn] : 0);
                        double reach = Math.Max(Num.Up(r.SlabExtraReach * lnMax, 50), r.Anchorage(pick.D));
                        var dout = side == 0 ? w * -1 : w;
                        var bars = new List<(int, SlabBar)>();
                        var mine = ls.Where(l => (side == 0 ? l.EA : l.EB) is { K: SlabEnd.Cont } e && e.Next == nx).ToList();
                        double wide = mine.Count == 0 ? 0 : mine.Max(l => { var e = side == 0 ? l.EA : l.EB; return (e.Far - e.Face).Len; });
                        double lr = Num.Up(2 * reach + wide, 50);
                        foreach (var l in mine)
                        {
                            var e = side == 0 ? l.EA : l.EB;
                            for (int q = 0; q < per; q++)
                            {
                                double dt = Slot(per, q, msp, mdia, pick.D);
                                var off = w.Perp * dt;
                                if (!areas[pi].A.Contains(e.Face - dout * 60 + off) || InObs(e.Face - dout * 60 + off)) continue;
                                // e përqendruar te mbështetja, e njëjta gjatësi për të gjitha
                                var cmid = (e.Face + e.Far) / 2 + off;
                                // hapja ose skaji i soletës më afër se maja: shufra mbaron aty, me këmbë poshtë
                                double In(P2 d) { double far3 = lr / 2 + Cover(pd.P.S), at = new[] { 0.0, 3, -3 }.Where(k => k == 0 || InObs(cmid + d.Perp * k) || SlabAt(cmid + d.Perp * k) is not null).Min(k => Ahead(cmid + d.Perp * k, d, far3)); return at >= lr / 2 + Cover(pd.P.S) - 1 ? lr / 2 : Num.Down(at - Cover(pd.P.S), 10); }
                                double ra = In(dout * -1), rb = In(dout), all = ra + rb; if (ra < lr / 2 || rb < lr / 2) { all = Num.Down(all, 50); if (rb < lr / 2) rb = all - ra; else ra = all - rb; if (ra < 100 || rb < 100) continue; }
                                double leg3 = Leg(pd.H, Cover(pd.P.S)), la3 = ra < lr / 2 ? -leg3 : 0, lb3 = rb < lr / 2 ? -leg3 : 0;
                                var a = cmid - dout * ra; var b = cmid + dout * rb;
                                if (side == 0) { (a, b) = (b, a); (la3, lb3) = (lb3, la3); }
                                bars.Add((0, new SlabBar(l.T + dt, a, b, la3, lb3, all + Math.Abs(la3) + Math.Abs(lb3), la3 < 0 ? SlabEnd.Hole : SlabEnd.Cont, lb3 < 0 ? SlabEnd.Hole : SlabEnd.Cont)));
                            }
                        }
                        Group(fd, bars, SlabLayer.Top, SlabSet.Extra, w, pick.D, pick.S, pi);
                        diaS = Crack.Mean((mdia, cap), (pick.D, Urim.Area(pick.D) * 1000 / pick.S)); Need(cap + Urim.Area(pick.D) * 1000 / pick.S, reach, wide);
                    }
                }
            }
        }

        // ---- 3b. soleta pa trarë dhe transferuese: shtesat mbi kolonat, brezat, integriteti, shpimi ----
        var extraV = new Dictionary<PlanSheet.CutEl, double>();
        var topAt = new Dictionary<PlanSheet.CutEl, double[]>();
        var botAt = new Dictionary<PlanSheet.CutEl, double[]>();
        double[] At(Dictionary<PlanSheet.CutEl, double[]> m, PlanSheet.CutEl k) => m.TryGetValue(k, out var v) ? v : m[k] = new double[2];
        for (int pi = 0; pi < fd.Panels.Count; pi++)
        {
            var pd = fd.Panels[pi];
            if (!pd.Flat) continue;
            var s = pd.P.S;
            double c = Cover(s), hU = Num.Down(s.H - 2 * c, 10);
            var dias = (pd.Transfer ? r.TransferDia : r.SlabDia).Select(x => (double)x).ToArray();
            var allCols = supCols.Where(q => Geo.Inside(s.Outer, q.C)).ToList(); var cols = allCols.Where(q => Mine(pi, q.C)).ToList();
            var planted = fl.Cuts.Where(q => q.OnSlab && q.Column && Geo.Inside(s.Outer, q.C) && Mine(pi, q.C)).Select(q => q with { N = plantedN(q) })
                .Concat(fl.Cuts.Where(q => Bears(q) && Geo.Inside(s.Outer, q.C) && Mine(pi, q.C)).Select(q => q with { N = wallN(q.Rest!) * q.Rest!.On.Sum(x => x.Count) * 0.1 })).ToList();
            // muret pa kate sipër (parapete, fasada): te kolona më e afërt
            if (allCols.Count > 0) foreach (var f in Feet(s).Where(f => f.Wall && Mine(pi, f.At) && !planted.Any(q => Geo.Inside(q.Poly, f.At)))) { var to = allCols.MinBy(q => (q.C - f.At).Len)!; extraV[to] = extraV.GetValueOrDefault(to) + f.N; }
            var bounds = new List<IReadOnlyList<P2>> { s.Outer }; bounds.AddRange(s.Holes);
            // largësia nga pika te kufiri i soletës përgjatë dir (skaji i jashtëm, ose edhe hapjet)
            double Reach(P2 q, P2 dir, bool holes = true)
            {
                double best = 1e9;
                foreach (var b in holes ? bounds : bounds.Take(1))
                    foreach (var h in PlanSheet.RayAll(b, q, dir)) { double t = (h - q).Dot(dir); if (t > 1 && t < best) best = t; }
                return best;
            }
            (double Lo, double Hi) Proj(PlanSheet.CutEl q, P2 dir) => (q.Poly.Min(x => x.Dot(dir)), q.Poly.Max(x => x.Dot(dir)));
            double Size(PlanSheet.CutEl q, P2 dir) { var (lo, hi) = Proj(q, dir); return hi - lo; }
            double HalfP(IReadOnlyList<P2> q, P2 o, P2 dir) => q.Max(x => (x - o).Dot(dir));
            // shufër e drejtë rreth q përgjatë w, e prerë te kufiri me këmbë (lart për poshtë, poshtë për sipër)
            SlabBar? Bar(P2 q, P2 w, double ra, double rb, bool top)
            {
                bool Solid(P2 x) => Geo.Inside(s.Outer, x) && !s.Holes.Any(h => Geo.Inside(h, x));
                q = Inward(bounds, q, w, c, Solid); bool sa = Solid(q - w * 3), sb = Solid(q + w * 3); if (!sa && !sb) return null;
                double ma = sa ? Reach(q - w * 2, w * -1) + 2 - c : -c, mb = sb ? Reach(q + w * 2, w) + 2 - c : -c;
                bool ca = ma < ra, cb = mb < rb;
                ra = Math.Min(ra, ma); rb = Math.Min(rb, mb);
                if (ra + rb < 300) return null;
                double leg = top ? -hU : hU;
                double la = ca ? leg : 0, lb = cb ? leg : 0; (ra, rb) = Stock(ra, rb, ref ca, ref cb, ref la, ref lb, r.MaxBarLength);
                double tot = ra + rb + Math.Abs(la) + Math.Abs(lb), L = Num.Up(tot, 50), ex = L - tot;
                if (!cb) rb += ex; else if (!ca) ra += ex;
                else { L = Num.Down(tot, 50); double cut = (tot - L) / 2; la = Math.Sign(la) * (Math.Abs(la) - cut); lb = Math.Sign(lb) * (Math.Abs(lb) - cut); }
                return new SlabBar(q.Dot(w.Perp), q - w * ra, q + w * rb, la, lb, L, ca ? SlabEnd.Free : SlabEnd.Cont, cb ? SlabEnd.Free : SlabEnd.Cont);
            }
            (double D, int Per) Choose(double extra, double sp, double mesh) => Extra(SlabLayer.Top, extra, sp, mesh, dias, s.H);
            List<double> MeshT(int j, double sp) => Rows(pi, j, sp);

            // a) kolonat e transferuara: brezat poshtë ndërmjet mbështetjeve (P·a·b/l), reaksionet te kolonat mbajtëse
            var tbands = new List<(PlanSheet.CutEl Tc, int J, double A, double B, PlanSheet.CutEl Ca, PlanSheet.CutEl Cb, double P)>();
            foreach (var tc in planted)
            {
                double P = tc.N; string what = tc.Column ? "Kolona e transferuar" : "Muri mbi soletë";
                if (tc.Column && fl.Cuts.Any(q => q.OnSlab && q.Id == tc.Id && q.C == tc.C && q.N <= 0)) fd.Warnings.Add($"Kolona e transferuar {tc.Mark}: mungon NEd nga MIDAS; u mor {P:0} kN{(P == 1500 ? "" : " nga ngarkesat e planeve")}.");
                var found = new List<(int J, double A, double B, PlanSheet.CutEl Ca, PlanSheet.CutEl Cb)>();
                for (int j = 0; j < 2; j++)
                {
                    var w = pd.W[j]; var n = w.Perp;
                    double tw = tc.C.Dot(w), tn = tc.C.Dot(n);
                    var near = allCols.Where(q => Math.Abs(q.C.Dot(n) - tn) <= 3500).ToList();
                    var pos = Cluster(near.Select(q => q.C.Dot(w)));
                    if (pos.Any(x => Math.Abs(x - tw) < 300)) continue;
                    var lo = pos.Where(x => x < tw).DefaultIfEmpty(double.NaN).Max();
                    var hi = pos.Where(x => x > tw).DefaultIfEmpty(double.NaN).Min();
                    if (double.IsNaN(lo) || double.IsNaN(hi)) continue;
                    var ca = near.Where(q => Math.Abs(q.C.Dot(w) - lo) < 450).MinBy(q => Math.Abs(q.C.Dot(n) - tn))!;
                    var cb = near.Where(q => Math.Abs(q.C.Dot(w) - hi) < 450).MinBy(q => Math.Abs(q.C.Dot(n) - tn))!;
                    found.Add((j, lo, hi, ca, cb));
                }
                if (found.Count == 0) { fd.Check(s, new($"{what} {tc.Mark}", "EC2 5.3, 9.7", $"N = {P:0} kN", "nuk ka kolona në të dy anët: brezi nuk projektohet", false, "tra ose kolonë poshtë, ose llogaritje më vete e konsolit transferues")); continue; }
                foreach (var b in found)
                {
                    double pj = P / found.Count, L = b.B - b.A, tw = tc.C.Dot(pd.W[b.J]);
                    tbands.Add((tc, b.J, b.A, b.B, b.Ca, b.Cb, pj));
                    extraV[b.Ca] = extraV.GetValueOrDefault(b.Ca) + pj * (b.B - tw) / L;
                    extraV[b.Cb] = extraV.GetValueOrDefault(b.Cb) + pj * (tw - b.A) / L;
                }
            }
            foreach (var bd in tbands)
            {
                int j = bd.J;
                var w = pd.W[j]; var n = w.Perp;
                var (bdia, bsp) = pd.Bot[j];
                double d = s.H - c - 1.5 * bdia;
                double tw = bd.Tc.C.Dot(w), tn = bd.Tc.C.Dot(n), L = bd.B - bd.A, a1 = tw - bd.A, b1 = bd.B - tw;
                double M = r.TransferBandFactor * bd.P * a1 * b1 / L / 1000;
                // brezi: c + 2d, i prerë te skaji i soletës (kolona anësore)
                double bLo = Math.Min((Size(bd.Tc, n) + 2 * d) / 2, Reach(bd.Tc.C, n * -1, false) - c);
                double bHi = Math.Min((Size(bd.Tc, n) + 2 * d) / 2, Reach(bd.Tc.C, n, false) - c);
                double bw = bLo + bHi;
                double need = Bend(M / (bw / 1000), d), extra = need - pd.ProvBot(j);
                var at = At(botAt, bd.Tc);
                at[j] = Math.Max(at[j], pd.ProvBot(j));
                string bname = $"{bd.Tc.Mark} ({(Math.Abs(w.X) >= Math.Abs(w.Y) ? "X" : "Y")})";
                if (extra > 1)
                {
                    var (dd, per) = Extra(SlabLayer.Bottom, extra, bsp, pd.Bot[j].D, dias, s.H);
                    double lbd = Num.Up(Eurocode.Anchorage(dd, fck, fyk, bent: false), 10);
                    // nga faqja e brendshme e kolonës mbajtëse: lbd përtej saj (nyja e shiritit tërheqës)
                    double ea = bd.A + Size(bd.Ca, w) / 2 - lbd, eb = bd.B - Size(bd.Cb, w) / 2 + lbd;
                    var bars = new List<(int, SlabBar)>();
                    foreach (double t in MeshT(j, bsp))
                        for (int q = 0; q < per; q++)
                        {
                            double tt = t + Slot(per, q, bsp, pd.Bot[j].D, dd);
                            if (tt < tn - bLo || tt > tn + bHi) continue;
                            var mid = n * tt + w * ((ea + eb) / 2);
                            var sb = Bar(mid, w, (eb - ea) / 2, (eb - ea) / 2, top: false);
                            if (sb is not null) bars.Add((0, sb));
                        }
                    if (bars.Count > 0)
                    {
                        if (bars.Any(x => x.Item2.Length > r.MaxBarLength)) fd.Warnings.Add($"Brezi nën {bname}: shufra mbi {r.MaxBarLength / 1000:0} m, duhet bashkim mekanik.");
                        Group(fd, bars, SlabLayer.Bottom, SlabSet.Band, w, dd, bsp / per, pi);
                        at[j] = pd.ProvBot(j) + Urim.Area(dd) * 1000 * per / bsp;
                    }
                }
                fd.Check(s, new($"Brezi nën {bname}, As poshtë", "EC2 6.1", $"{at[j]:0} mm²/m", double.IsInfinity(need) ? "shtypja e betonit kalon" : $"≥ {need:0} mm²/m", at[j] >= need - 1, "rrit trashësinë e soletës ose vendos tra"));
                // prerja në brez (EC2 6.2): V = reaksioni më i madh; stafa të mbyllura kur V > VRd,c
                double V = bd.P * Math.Max(a1, b1) / L;
                double k = Math.Min(2, 1 + Math.Sqrt(200 / d)), rho = Math.Min(0.02, at[j] / (1000 * d));
                double vrdc = Math.Max(0.18 / Eurocode.GammaC * k * Math.Pow(100 * rho * fck, 1.0 / 3), 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(fck));
                double VRdc = vrdc * bw * d / 1000;
                if (V <= VRdc)
                    fd.Notes.Add($"Brezi nën {bname}: M = {M:0} kNm, V = {V:0} kN ≤ VRd,c = {VRdc:0} kN, pa stafa.");
                else
                {
                    double nu1 = 0.6 * (1 - fck / 250), cot = 2.0, z = 0.9 * d;
                    double VRdMax = bw * z * nu1 * r.Fcd / (cot + 1 / cot) / 1000;
                    double asws = V * 1000 / (z * r.Fyd * cot);
                    int legs = Math.Max(2, 2 * (int)Math.Ceiling((bw / Math.Min(0.75 * d, 600) + 1) / 2));
                    double sd = 12, ss = Math.Min(Num.Down(0.75 * d, 50), 300);
                    foreach (var dt in new[] { 10.0, 12, 14, 16 }) { sd = dt; double s2 = Num.Down(legs * Urim.Area(dt) / asws, 25); if (s2 >= 100) { ss = Math.Min(ss, s2); break; } }
                    fd.Notes.Add($"Brezi nën {bname}: M = {M:0} kNm, V = {V:0} kN > VRd,c = {VRdc:0} kN → stafa të mbyllura Ø{sd:0}/{Num.Cm5(ss)} me {legs} degë në gjerësinë {Num.Cm(bw)} cm, nga mbështetja te kolona.");
                    if (V > VRdMax) fd.Check(s, new($"Brezi nën {bname}, prerja", "EC2 6.2.3", $"{V:0} kN", $"≤ VRd,max = {VRdMax:0} kN", false, "rrit trashësinë e soletës"));
                }
            }

            // b) reaksionet e kolonave mbajtëse: zona e ngarkimit (gjysma e dritave, deri te skaji) + ngarkesat e transferuara
            // mesatarja e fushave të kësaj solete, sipas sipërfaqes
            var mine = fd.Panels.Where(x => x.P.S == s && x.PEd > 0).Select(x => (x.Load, A: (double)x.P.Area.Cells.Count)).ToList(); double sum = mine.Sum(x => x.A);
            double gk = 25 * s.H / 1000 + (sum > 0 ? mine.Sum(x => x.Load.G * x.A) / sum : r.SlabG2), qk = sum > 0 ? mine.Sum(x => x.Load.Q * x.A) / sum : s.Kind == SlabKind.Other ? r.SlabQOther : r.SlabQ;
            double Trib(PlanSheet.CutEl col, P2 w)
            {
                var n = w.Perp;
                double side(P2 dir)
                {
                    var nb = allCols.Where(q => q != col).Select(q => (A: (q.C - col.C).Dot(dir), T: Math.Abs((q.C - col.C).Dot(n))))
                                 .Where(x => x.A > 300 && x.T <= Math.Max(1000, 0.35 * x.A)).Select(x => x.A).DefaultIfEmpty(double.NaN).Min();
                    // skaji mbi tra ose mur (mbështetje e thjeshtë): kolona merr 0.6 të hapësirës, jo gjysmën
                    double tl = ToLine(s, col.C, dir); if (!double.IsNaN(tl) && !(nb < tl - 300)) return 0.6 * tl;
                    return double.IsNaN(nb) ? Math.Min(Reach(col.C, dir, false), 8000) : nb / 2;
                }
                return side(w) + side(w * -1);
            }
            var vEd = new Dictionary<PlanSheet.CutEl, double>();
            foreach (var col in cols)
            {
                vEd[col] = pd.PEd * Trib(col, pd.W[0]) * Trib(col, pd.W[1]) / 1e6 + extraV.GetValueOrDefault(col);
                // pesha e kokës: pllaka hD·A dhe kapiteli (trung piramide ≈ hH·(A + Ak)/2), 25 kN/m³ × 1.35
                if (col.Head is { } hw)
                    vEd[col] += 1.35 * 25 * ((hw.DropPoly is { } q ? hw.Cap.DropT * Math.Abs(Geo.Area(q)) : 0)
                                            + (hw.CapPoly is { } k2 ? hw.Cap.Depth * (Math.Abs(Geo.Area(k2)) + Math.Abs(Geo.Area(hw.Col))) / 2 : 0)) / 1e9;
            }

            // kontrollet e shpimit për çdo kolonë (EC2 6.4.2(8)–(12)): pa kokë te kolona; me kapitel (lH ≤ hH, kon 45°) vetëm
            // jashtë tij; me pllakë jashtë saj (2d nga skaji, d e soletës) dhe, kur lH ≥ 2hD, edhe brenda me dH = d + hD
            double dTop = s.H - c - 1.5 * Math.Max(pd.Top[0].D, pd.Top[1].D);
            var checks = new Dictionary<PlanSheet.CutEl, List<(List<P2>? Area, double D, string Sect, double StudH)>>();
            var depth0 = new Dictionary<PlanSheet.CutEl, double>();
            foreach (var col in cols)
            {
                var list = new List<(List<P2>?, double, string, double)>();
                var ce = CapEff(col); var dp = col.Head?.DropPoly;
                double hD = dp is null ? 0 : col.Head!.Cap.DropT;
                depth0[col] = dTop + hD + (ce is null ? 0 : col.Head!.Cap.Depth);
                if (dp is not null)
                {
                    IReadOnlyList<P2> inner = (IReadOnlyList<P2>?)ce ?? col.Poly;
                    var open = new[] { pd.W[0], pd.W[0] * -1, pd.W[1], pd.W[1] * -1 }.Where(dir => Reach(col.C, dir, false) - HalfP(dp, col.C, dir) > 50).ToList();
                    double lH = open.Count > 0 ? open.Min(dir => HalfP(dp, col.C, dir) - HalfP(inner, col.C, dir)) : 0;
                    list.Add((dp, dTop, "jashtë pllakës", 0));
                    if (lH >= 2 * hD) list.Add((ce, dTop + hD, "brenda pllakës", Num.Down(s.H + hD - 2 * c, 10)));
                }
                else if (ce is not null) list.Add((ce, dTop, "jashtë kapitelit", 0));
                else list.Add((null, dTop, "", 0));
                checks[col] = list;
            }
            // β nga momenti i vërtetë i kolonës (EC2 6.4.3(3)), kur analiza e ka dhënë; kati tip: nga çdo nivel i tij
            var acts = r.PunchMoment == 0 ? new() : cols.Where(q => !Carried(q)).ToDictionary(q => q, q => fl.Levels.Select(l => l.Elev - fl.Levels[0].Elev).DefaultIfEmpty(0).SelectMany(dz => SlabActs.Of(p, q.C, s.Z + dz, pd.W[0])).ToList());
            PunchZone Check(PlanSheet.CutEl col, (List<P2>? Area, double D, string Sect, double StudH) ck, double asX, double asY)
            {
                // momenti që mban soleta përreth kolonës: hekuri sipër dhe poshtë në gjerësinë c + 3h
                double Cap(double a, int j) => (a + pd.ProvBot(j)) * r.Fyd * 0.9 * ck.D / 1e6 * (Size(col, pd.W[0].Perp) * (j == 0 ? 1 : 0) + Size(col, pd.W[0]) * (j == 1 ? 1 : 0) + 3 * s.H) / 1000;
                return Punch(col, vEd[col], ck.D, asX / (1000 * ck.D), asY / (1000 * ck.D), false, pd, Reach, c, r, ck.Area, depth0[col], ck.Sect, ck.StudH, acts: acts.GetValueOrDefault(col), cap: new P2(Cap(asX, 0), Cap(asY, 1)));
            }

            // hekuri sipër që duhet te kolona që vRd,c ≥ vEd në u1 (ρl deri në PunchRhoMax; mbi të, kunjat)
            var needAs = new Dictionary<PlanSheet.CutEl, double>();
            // mbi trarët dhe muret soleta nuk shpohet: ngarkesa hyn në kolonë nga trau
            foreach (var col in cols.Where(q => !Carried(q)))
                foreach (var ck in checks[col])
                {
                    var z0 = Check(col, ck, pd.ProvTop(0), pd.ProvTop(1));
                    double k0 = Math.Min(2, 1 + Math.Sqrt(200 / ck.D));
                    double rq = z0.VEd1 <= 0.035 * Math.Pow(k0, 1.5) * Math.Sqrt(fck) ? 0 : Math.Pow(z0.VEd1 / (0.18 / Eurocode.GammaC * k0), 3) / (100 * fck);
                    needAs[col] = Math.Max(needAs.GetValueOrDefault(col), Math.Min(rq * 1.02, r.PunchRhoMax) * 1000 * ck.D);
                }

            // pllaka merret për momentet vetëm kur hD ≥ h/4 dhe shtrihet ≥ l/6 nga aksi në çdo drejtim (praktikë, ACI 318 8.2.4)
            var dropFlex = new HashSet<PlanSheet.CutEl>();
            foreach (var col in cols.Where(q => q.Head?.DropPoly is not null))
            {
                var dp = col.Head!.DropPoly!;
                bool ok = col.Head.Cap.DropT >= s.H / 4 - 1
                          && Enumerable.Range(0, 2).All(j => Math.Max(HalfP(dp, col.C, pd.W[j]), HalfP(dp, col.C, pd.W[j] * -1)) >= (pd.Ln[j] > 0 ? pd.Ln[j] : 6000) / 6 - 1);
                if (ok) dropFlex.Add(col);
                else fd.Warnings.Add($"Pllaka e trashësimit {col.Head.Tag} te {col.Mark}: hD < h/4 ose shtrirja < l/6 nga aksi; merret vetëm për shpimin, jo për momentet.");
            }

            // c) shtesat sipër mbi kolonat: shiriti i kolonave, 0.30·l nga faqja (9.4.1(2): gjysma brenda 0.125·l)
            for (int j = 0; j < 2; j++)
            {
                var w = pd.W[j]; var n = w.Perp;
                var (mdia, msp) = pd.Top[j];
                double d = s.H - c - mdia;
                var ts = MeshT(j, msp);
                double l1 = pd.Ln[j] > 0 ? pd.Ln[j] : 6000;
                foreach (var col in cols)
                {
                    var at = At(topAt, col);
                    at[j] = pd.ProvTop(j);
                    double cw = Size(col, w), cn = Size(col, n);
                    bool edgeW = Reach(col.C, w, false) - cw / 2 < 2 * d || Reach(col.C, w * -1, false) - cw / 2 < 2 * d;
                    double coef = edgeW ? 0.26 : 0.70;
                    // EC2 I.1.2(2): pllaka më e gjerë se l/3 → shiriti i kolonave = gjerësia e pllakës
                    double csW = pd.ColStrip;
                    if (dropFlex.Contains(col))
                    {
                        var dq = col.Head!.DropPoly!;
                        double bD = HalfP(dq, col.C, n) + HalfP(dq, col.C, n * -1);
                        if (bD >= 2 * pd.ColStrip / 3 - 1) csW = bD;
                    }
                    double mcs = Take(r.FlatColNeg * coef * pd.M0[j] / (csW / 1000), FeColumn(s, col, w, csW, false));
                    // mbi pllakën d + hD; te skaji i saj d e soletës me momentin atje: M(ξ)/Mneg = 1 − 4(ξ − ξ²)/coef
                    double need = Bend(mcs, d), dropHalf = 0, deep = 0;
                    if (dropFlex.Contains(col))
                    {
                        var dp = col.Head!.DropPoly!;
                        deep = col.Head.Cap.DropT; double xd = Math.Min(HalfP(dp, col.C, w), HalfP(dp, col.C, w * -1)) - cw / 2, xi = Math.Clamp(xd / l1, 0, 0.5);
                        need = Math.Max(Bend(mcs, d + col.Head.Cap.DropT), Bend(mcs * Math.Max(0, 1 - 4 * (xi - xi * xi) / coef), d));
                        dropHalf = Math.Max(HalfP(dp, col.C, w), HalfP(dp, col.C, w * -1));
                    }
                    double flex = need; need = Math.Max(need, needAs.GetValueOrDefault(col));   // shpimi kontrollohet më vete (Punch)
                    double mq = Cracks(s) ? Quasi(pd, r.FlatColNeg * coef * pd.M0[j] / (csW / 1000), FeColumn(s, col, w, csW, false, true), deep) : 0, dia = mdia;
                    double extra = need - pd.ProvTop(j);
                    void Need() => fd.Needs.Add(new SlabNeed { Kind = "kolona", Panel = pi, J = j, W = w, Layer = SlabLayer.Top, Need = flex, Prov = at[j], Half = csW / 2, Pts = { col.C }, Col = col, Name = col.Mark, Mq = mq, WkMax = Wk(s), H = s.H + deep, D = d + deep, DiaAuto = dia });
                    if (extra <= 1 && !Tears(s, mq, d, pd.Top[j], pd.ProvTop(j), deep)) { Need(); continue; }
                    var (dd, per) = Tight(s, mq, d, pd.Top[j], pd.ProvTop(j), extra, msp, Choose, deep);
                    double half = Math.Max(cw / 2 + Math.Max(Num.Up(r.FlatReach * l1, 50), r.Anchorage(dd)), dropHalf + r.Anchorage(dd));
                    double cT = col.C.Dot(n), cW = col.C.Dot(w);
                    var bars = new List<(int, SlabBar)>();
                    foreach (double t in ts)
                        for (int q = 0; q < per; q++)
                        {
                            double tt = t + Slot(per, q, msp, pd.Top[j].D, dd);
                            if (Math.Abs(tt - cT) > csW / 2) continue;
                            var sb = Bar(n * tt + w * cW, w, half, half, top: true);
                            if (sb is not null) bars.Add((0, sb));
                        }
                    if (bars.Count == 0) { Need(); continue; }
                    Group(fd, bars, SlabLayer.Top, SlabSet.Extra, w, dd, msp / per, pi);
                    dia = Crack.Mean((mdia, pd.ProvTop(j)), (dd, Urim.Area(dd) * 1000 * per / msp)); at[j] = pd.ProvTop(j) + Urim.Area(dd) * 1000 * per / msp; Need();
                }
            }

            // c2) shtesat sipër mbi muret që e mbajnë soletën dhe te skajet e tyre të lira
            OverWalls(pi, 0, s.H - c - Math.Max(pd.Bot[0].D, pd.Bot[1].D), c, false, true, (x, w, a, b) => Bar(x, w, a, b, top: false), Choose, _ => 0, (_, _, _) => { });
            // shpimi te fundi i lirë dhe te qoshja e murit: ngarkesa e fushës që e ka atë copë mbështetjen më të afërt; vetëm ku soleta vazhdon rreth nyjës
            var nodes = new List<(WallNode Nd, PlanSheet.CutEl At, double As)>(); var tipAs = new List<(P2 Tip, int J, double As)>(); var wallAs = new Dictionary<PlanSheet.CutEl, (int J, double As)>();
            {
                bool In(P2 q) => Geo.Inside(s.Outer, q) && !s.Holes.Any(h => Geo.Inside(h, q)); var beams = fl.Beams.Where(b => !b.Free).Select(b => (IReadOnlyList<P2>)b.Poly).ToList(); double pTop = pd.PEd + pd.PTr, k0 = Math.Min(2, 1 + Math.Sqrt(200 / dTop));
                foreach (var nd in WallNode.Of(fl.Cuts.Where(x => !x.Column && x.Holds && x.Poly.Count == 4 && Geo.Inside(s.Outer, x.C)).ToList(), fl.Cuts.Where(x => x.Column && x.Holds).ToList(), dTop))
                {
                    if (!Mine(pi, nd.Tip)) continue; var u = nd.Arms[0].U; double far = 2 * dTop, side = nd.Arms[0].T / 2 + far;
                    var round = nd.Corner ? new[] { nd.Tip - u * far, nd.Tip - nd.Arms[1].U * far, nd.Tip - (u + nd.Arms[1].U) * (0.7 * far) } : new[] { nd.Tip - u * far, nd.Tip + u.Perp * side, nd.Tip - u.Perp * side };
                    if (round.Any(q => !In(q)) || beams.Any(b => Geo.Inside(b, nd.Tip) || Geo.DistToPoly(b, nd.Tip) < 60)) continue;
                    double v = pTop * nd.Tributary(In, fl.Supports); if (v <= 0) continue; var z0 = Corner(nd, nd.At with { N = v }, pd.ProvTop(0), pd.ProvTop(1));
                    double rq = z0.VEd1 <= 0.035 * Math.Pow(k0, 1.5) * Math.Sqrt(fck) ? 0 : Math.Pow(z0.VEd1 / (0.18 / Eurocode.GammaC * k0), 3) / (100 * fck); nodes.Add((nd, nd.At with { N = v }, Math.Min(rq * 1.02, r.PunchRhoMax) * 1000 * dTop));
                }
            }
            PunchZone Corner(WallNode nd, PlanSheet.CutEl at, double asX, double asY) => Punch(at, at.N, dTop, asX / (1000 * dTop), asY / (1000 * dTop), false, pd, (q, dir, holes) => nd.Into(dir) ? at.Poly.Max(x => (x - q).Dot(dir)) : Reach(q, dir, holes), c, r, node: nd);
            double NeedW(PlanSheet.CutEl w) => nodes.Where(x => x.Nd.Arms.Any(a => a.Wall == w)).Select(x => x.As).DefaultIfEmpty(0).Max(); double NeedT(P2 q) => nodes.Where(x => !x.Nd.Corner && (x.Nd.Tip - q).Len < 80).Select(x => x.As).DefaultIfEmpty(0).Max();
            if (OverWalls(pi, pd.PEd + pd.PTr, s.H - c - Math.Max(pd.Top[0].D, pd.Top[1].D), c, true, false, (x, w, a, b) => Bar(x, w, a, b, top: true), Choose, NeedW, (x, j, a) => wallAs[x] = (j, a), NeedT, (q, j, a) => tipAs.Add((q, j, a))))
                fd.Notes.Add($"Shtesat sipër mbi muret: pingul me murin, {r.FlatReach:0.00}·l nga faqja në çdo anë; te skaji i lirë i murit edhe përgjatë tij, sepse aty muri e shpon soletën si kolonë.");

            // d) shpimi te kolonat mbajtëse (hekuri tërheqës sipër) dhe nën kolonat e transferuara (poshtë)
            foreach (var col in cols.Where(q => !Carried(q)))
            {
                var at = At(topAt, col);
                foreach (var ck in checks[col]) fd.Punch.Add(Check(col, ck, at[0], at[1]));
            }
            foreach (var (nd, at, _) in nodes)
            {
                var (h0, h1) = NodeAs(nd, pd, pd.ProvTop(0), pd.ProvTop(1), wallAs, tipAs); fd.Punch.Add(Corner(nd, at, h0, h1));
            }

            // d2) pllaka e trashësimit: rrjeta e poshtme (≥ As,min me d e pllakës, Ø10/20) me këmbë lart te skajet (U)
            foreach (var col in cols.Where(q => q.Head?.DropPoly is not null))
            {
                var dp = col.Head!.DropPoly!;
                double hD = col.Head.Cap.DropT, hDrop = Num.Down(s.H + hD - 2 * c, 10);
                for (int j = 0; j < 2; j++)
                {
                    var w = pd.W[j]; var n = w.Perp;
                    double dD = s.H + hD - c - 12;
                    double asMin = Math.Max(Eurocode.AsMinFlexure(1000, dD, fck, fyk), Urim.Area(10) * 1000 / 200);
                    var (dd, sp) = Pick(asMin, r.SlabDia.Select(x => (double)x).Where(x => x >= 10).ToArray(), r.SlabSpacing);
                    double tLo = dp.Min(x => x.Dot(n)) + c + dd / 2, tHi = dp.Max(x => x.Dot(n)) - c - dd / 2;
                    if (tHi <= tLo) continue;
                    int nb = (int)Math.Floor((tHi - tLo) / sp + 1e-6) + 1;
                    double t0 = (tLo + tHi) / 2 - (nb - 1) * sp / 2, wc = col.C.Dot(w);
                    var bars = new List<(int, SlabBar)>();
                    for (int i = 0; i < nb; i++)
                    {
                        double tt = t0 + i * sp;
                        var q = n * tt + w * wc;
                        var hits = PlanSheet.RayAll(dp, q - w * 1e5, w).Select(x => x.Dot(w)).OrderBy(x => x).ToList();
                        if (hits.Count < 2) continue;
                        double a0 = hits[0] + c, b0 = hits[^1] - c, straight = b0 - a0;
                        if (straight < 300) continue;
                        double tot = straight + 2 * hDrop, L = Num.Down(tot, 50), leg = hDrop - (tot - L) / 2;
                        bars.Add((0, new SlabBar(tt, n * tt + w * a0, n * tt + w * b0, leg, leg, L)));
                    }
                    if (bars.Count > 0) Group(fd, bars, SlabLayer.Bottom, SlabSet.Drop, w, dd, sp, pi);
                }
            }
            foreach (var tc in planted)
            {
                var at = At(botAt, tc);
                for (int j = 0; j < 2; j++) at[j] = Math.Max(at[j], pd.ProvBot(j));
                double d = s.H - c - 1.5 * Math.Max(pd.Bot[0].D, pd.Bot[1].D);
                fd.Punch.Add(Punch(tc, tc.N, d, at[0] / (1000 * d), at[1] / (1000 * d), true, pd, Reach, c, r));
            }

            // e) integriteti (EC2 9.4.1(3), fib MC2010 7.3.5.6): ≥ 2 shufra poshtë nëpër kolonë në çdo drejtim dhe
            //    ΣAs·fyk ≥ VEd në situatën e jashtëzakonshme (G + 0.3Q)
            foreach (var col in cols)
            {
                double vAcc = vEd[col] * (gk + 0.3 * qk) / Math.Max(1, pd.PEd), req = vAcc * 1000 / fyk / 2;
                for (int j = 0; j < 2; j++)
                {
                    var w = pd.W[j]; var n = w.Perp;
                    var (bdia, bsp) = pd.Bot[j];
                    double cn = Size(col, n), cT = col.C.Dot(n), cw = Size(col, w);
                    int through = MeshT(j, bsp).Count(t => Math.Abs(t - cT) <= cn / 2 - c - bdia / 2);
                    double have = through * Urim.Area(bdia) + fd.Sets.Where(x => x.Role == SlabSet.Band && x.Layer == SlabLayer.Bottom && Math.Abs(x.W.Dot(w)) > 0.95)
                                     .Sum(x => x.Bars.Count(b => Math.Abs(b.T - cT) <= cn / 2 && (b.S.Dot(w) - col.C.Dot(w)) * (b.E.Dot(w) - col.C.Dot(w)) < 0) * Urim.Area(x.Dia));
                    if (through >= 2 && have >= req) continue;
                    double dd = Math.Max(12, bdia);
                    int nb = Math.Max(2, (int)Math.Ceiling(Math.Max(0, req - have) / Urim.Area(dd)));
                    double room = cn - 2 * c - 2 * dd, st = nb > 1 ? Math.Min(100, room / (nb - 1)) : 0;
                    if (room < 0) continue;
                    double half = cw / 2 + Math.Max(Num.Up(r.Lap(dd), 50), r.Anchorage(dd));
                    var set = new SlabSet { Layer = SlabLayer.Bottom, Role = SlabSet.Integrity, W = w, Dia = dd, S = Math.Max(st, 1), Panel = pi };
                    for (int k = 0; k < nb; k++)
                    {
                        double tt = cT + (k - (nb - 1) / 2.0) * st;
                        var sb = Bar(n * tt + w * col.C.Dot(w), w, half, half, top: false);
                        if (sb is not null) set.Bars.Add(sb);
                    }
                    if (set.Count > 0) fd.Sets.Add(set);
                }
            }

            // f) shënimet
            string hh = Num.Cm(s.H);
            if (pd.Transfer)
            {
                fd.Notes.Add($"Soleta transferuese h = {hh} cm: rrjetat ≥ 0.1% Ac dhe ≥ As,min në çdo faqe dhe drejtim (EC2 9.7); ngarkesa e kolonave të transferuara " +
                             $"{pd.PTr:0.0} kN/m² e shpërndarë për rrjetat, brezat B poshtë nën kolonat (gjerësia c + 2d, M = {r.TransferBandFactor:0.0}·P·a·b/l) " +
                             "ankorohen lbd përtej faqes së brendshme të kolonës mbajtëse.");
                fd.Notes.Add("Kolonat e transferuara: shufrat e pritjes zbresin deri te rrjeta e poshtme me këmbë 90° të lidhura me të; stafat e kolonës vazhdojnë " +
                             "në soletë (2–3 rreshta). Faqet anësore: U nga rrjetat + shufra horizontale Ø12/20.");
                fd.Notes.Add("Rrjeta e sipërme mbahet me këmbalecë çeliku (L50 ose Ø20) çdo 1.0–1.5 m" + (s.H > 1200 ? "; rrjeta e mesit Ø12/30 për h > 120 cm." : ".") +
                             " Betonim në shtresa me kontroll të temperaturës (≤ 70 °C, ΔT ≤ 20 °C). EC8: ndërtesë jo e rregullt në lartësi (q0 × 0.8); " +
                             "komponenti vertikal kur avg > 0.25g (4.3.3.5.2).");
            }
            else
                fd.Notes.Add($"Soletë pa trarë h = {hh} cm (EC2 9.4, Aneksi I): shiriti i kolonave l/4 në çdo anë të aksit merr {r.FlatColNeg * 100:0}% të momentit " +
                             $"negativ dhe {r.FlatColPos * 100:0}% të pozitivit (M0 = p·l2·ln²/8; −0.70/+0.52/−0.26 M0 në hapësirën e skajit).");
            fd.Notes.Add($"Shtesat sipër mbi kolonat shtrihen {r.FlatReach:0.00}·l nga faqja, të njëtrajtshme në shiritin e kolonave (gjysma brenda 0.125·l, EC2 9.4.1(2)); " +
                         "shufrat e integritetit poshtë kalojnë nëpër kolona në të dy drejtimet (9.4.1(3)).");
            var heads = cols.Where(q => q.Head is not null).Select(q => q.Head!).GroupBy(h => h.Tag).OrderBy(g => g.Key.Length).ThenBy(g => g.Key).ToList();
            if (heads.Count > 0)
            {
                fd.Notes.Add("Kokat e kolonave: " + string.Join("; ", heads.Select(g => $"{g.Key} – {g.First().Text}")) + ". Shpimi (EC2 6.4.2(8)–(12)): " +
                             "kapiteli merret brenda konit 45° (lH ≤ hH) dhe kontrollohet jashtë tij; pllaka kontrollohet jashtë saj (2d nga skaji, d e soletës) " +
                             "dhe, kur lH ≥ 2hD, brenda saj me dH = d + hD. Drita ln matet nga faqja e kapitelit.");
                if (cols.Any(q => q.Head?.DropPoly is not null))
                    fd.Notes.Add("Pllaka e trashësimit (hD ≥ h/4, gjerësia ≥ l/3): shiriti i kolonave merret sa gjerësia e pllakës (EC2 I.1.2(2)); shtesat sipër mbi kolonë " +
                                 "llogariten me d + hD mbi pllakë dhe me d te skaji i saj, dhe kalojnë skajin e pllakës me lbd; rrjeta e poshtme e pllakës me këmbë lart (U). " +
                                 "Kapiteli armohet te fleta e kolonës (shufra të pjerrëta + stafa).");
            }
            if (fd.Punch.Any(x => x.Need))
                fd.Notes.Add($"Shpimi (EC2 6.4): u1 në 2d, β = 1.15 / 1.4 / 1.5{(fd.Punch.Any(x => !x.Raft && x.Combo.Length > 0) ? ", ose nga momenti i kolonës (MIDAS, 6.39) kur jep më shumë" : "")}; kunjat me kokë në shina (ETA), e para në 0.4d, hapi ≤ 0.75d, ≥ 2 rreshta, " +
                             "e fundit brenda 1.5d nga uout,ef; shinat poshtë rrjetës së poshtme, kokat te shtresat e jashtme." + (fd.Punch.Any(x => x.Wall) ? WallNote : ""));
        }

        if (fd.Panels.Where(x => x.Fe is not null).ToList() is { Count: > 0 } feOn)
            fd.Notes.Add("Momentet e soletave nga MIDAS, të gjitha kombinimet, me përdredhjen sipas Wood-Armer (EC2 F.1)" + (r.SlabMidas == 1 ? "." : "; vlen më i madhi mes tyre dhe llogaritjes nga ngarkesat vertikale.") + (feOn.Any(x => x.P.S.Kind == SlabKind.Raft) && r.RaftOver > 1 ? $" Radieri: tërmeti × {Num.F(r.RaftOver)} (EC8 4.4.2.6(8))." : ""));
        // ---- 3c. radieri: shtesat poshtë nën kolonat e lira dhe nën muret, shpimi me reaksionin e tokës (EC2 6.4.4(2)), kalorësit ----
        for (int pi = 0; pi < fd.Panels.Count; pi++)
        {
            var pd = fd.Panels[pi];
            var s = pd.P.S;
            if (s.Kind != SlabKind.Raft) continue;
            double c = Cover(s), hU = Leg(s.H, c), q = pd.PEd;
            var dias = r.RaftDia.Select(x => (double)x).ToArray();
            var bounds = new List<IReadOnlyList<P2>> { s.Outer }; bounds.AddRange(s.Holes);
            bool Solid(P2 x) => Geo.Inside(s.Outer, x) && !s.Holes.Any(h => Geo.Inside(h, x));
            double Reach(P2 x, P2 dir)
            {
                double best = 1e9;
                foreach (var b in bounds)
                    foreach (var h in PlanSheet.RayAll(b, x, dir)) { double t = (h - x).Dot(dir); if (t > 1 && t < best) best = t; }
                return best;
            }
            double Size(PlanSheet.CutEl x, P2 dir) => x.Poly.Max(v => v.Dot(dir)) - x.Poly.Min(v => v.Dot(dir));
            var walls = fl.Cuts.Where(x => !x.Column && x.Holds && Solid(x.C) && x.Poly.Count == 4).ToList();
            bool Near(PlanSheet.CutEl x) => !zones.ContainsKey(pi) || Enumerable.Range(0, 9).Any(i => Mine(pi, x.Poly[0] + (x.Poly[1] - x.Poly[0]) * (i / 8.0)));
            var allCols = supCols.Where(x => Solid(x.C)).ToList();
            // kolonat e lira: jo ato që prekin mur; muret që preken mes tyre dhe kolonat e tyre (kafazi, muri i shkurtër) shpojnë bashkë, si një sipërfaqe
            static bool Meets(PlanSheet.CutEl a, PlanSheet.CutEl b)
            {
                if (!Geo.BoundsOf(a.Poly).Inflate(20).Overlaps(Geo.BoundsOf(b.Poly))) return false; if (a.Poly.Any(v => Geo.Inside(b.Poly, v) || Geo.DistToPoly(b.Poly, v) <= 20) || b.Poly.Any(v => Geo.Inside(a.Poly, v) || Geo.DistToPoly(a.Poly, v) <= 20)) return true;
                for (int i = 0; i < a.Poly.Count; i++) for (int k = 0; k < b.Poly.Count; k++) { P2 o = a.Poly[i], u = a.Poly[(i + 1) % a.Poly.Count] - o, q = b.Poly[k], v = b.Poly[(k + 1) % b.Poly.Count] - q; double den = u.Cross(v); if (Math.Abs(den) < 1e-6) continue; double t = (q - o).Cross(v) / den, m = (q - o).Cross(u) / den; if (t is >= 0 and <= 1 && m is >= 0 and <= 1) return true; }
                return false;
            }
            var cols = allCols.Where(x => Mine(pi, x.C) && !walls.Any(wq => Meets(wq, x))).ToList();
            var groups = new List<(PlanSheet.CutEl At, List<PlanSheet.CutEl> Walls)>();
            {
                var rest = walls.Concat(allCols.Except(cols)).ToList(); while (rest.Count > 0)
                {
                    var g = new List<PlanSheet.CutEl> { rest[0] }; rest.RemoveAt(0); for (int i = 0; i < g.Count; i++) { var near = rest.Where(x => Meets(g[i], x)).ToList(); g.AddRange(near); rest.RemoveAll(near.Contains); }
                    var gw = g.Where(x => !x.Column).ToList(); if (gw.Count == 0) continue; var hull = Dig.Hull(g.SelectMany(x => x.Poly)); if (Geo.Area(hull) < 0) hull.Reverse(); var c0 = Geo.Centroid(hull); if (!Mine(pi, c0) || Math.Abs(Geo.Area(hull)) > 0.4 * Math.Abs(Geo.Area(s.Outer))) continue;
                    double nw = g.Where(x => x.Column).Sum(x => x.N) + gw.Sum(x => early.GetValueOrDefault(x.Id) * Math.Abs(Geo.Area(x.Poly)) / Math.Max(1, fl.Cuts.Where(y => !y.Column && y.Holds && y.Id == x.Id).Sum(y => Math.Abs(Geo.Area(y.Poly))))); string mk = WallNode.Marks(g.Select(x => x.Mark));
                    // copat e murit që i takojnë këtij grupi (muri me derë te këmba ndahet në dy)
                    if (Analysis.WallDemand.Foot(p.Results, gw.Select(x => x.Id).Distinct().Select(id => (id, (Func<P2, P2, double>?)((a, b) => gw.Any(x => x.Id == id && (Geo.Inside(x.Poly, (a + b) / 2) || Geo.DistToPoly(x.Poly, (a + b) / 2) < 60)) ? 1 : 0))), raftOver) is { } gf) nw = g.Where(x => x.Column).Sum(x => x.N) + gf.Last;
                    if (nw > 0) groups.Add((new PlanSheet.CutEl(hull, false, mk, "", c0, false, "", false, N: nw) { Id = gw[0].Id }, gw));
                }
            }
            // shufër poshtë rreth x përgjatë w; te skaji/hapja e prerë me këmbë lart (mbyllet me këmbën e rrjetës së sipërme)
            SlabBar? Bar(P2 x, P2 w, double ra, double rb, bool top = false)
            {
                x = Inward(s.Holes.Prepend(s.Outer), x, w, c, Solid); bool sa = Solid(x - w * 3), sb = Solid(x + w * 3); if (!sa && !sb) return null;
                double ma = sa ? Reach(x - w * 2, w * -1) + 2 - c : -c, mb = sb ? Reach(x + w * 2, w) + 2 - c : -c;
                bool ca = ma < ra, cb = mb < rb;
                ra = Math.Min(ra, ma); rb = Math.Min(rb, mb);
                if (ra + rb < 300) return null;
                double la = ca ? hU : 0, lb = cb ? hU : 0; (ra, rb) = Stock(ra, rb, ref ca, ref cb, ref la, ref lb, r.MaxBarLength);
                double tot = ra + rb + la + lb, L = Num.Up(tot, 50), ex = L - tot;
                if (!cb) rb += ex; else if (!ca) ra += ex;
                else { L = Num.Down(tot, 50); double cut = (tot - L) / 2; la -= cut; lb -= cut; }
                if (top) (la, lb) = (-la, -lb);
                return new SlabBar(x.Dot(w.Perp), x - w * ra, x + w * rb, la, lb, L, ca ? SlabEnd.Free : SlabEnd.Cont, cb ? SlabEnd.Free : SlabEnd.Cont);
            }
            (double D, int Per) Choose(double extra, double sp, double mesh) => Extra(SlabLayer.Bottom, extra, sp, mesh, dias, s.H);
            List<double> MeshT(int j, double sp) => Rows(pi, j, sp);
            // lartësia efektive mesatare e rrjetës së poshtme (dy shtresat): d = h − c − Ø
            double dB = s.H - c - Math.Max(pd.Bot[0].D, pd.Bot[1].D); var onPiles = PilesUnder(s);
            // brenda perimetrit të shpimit toka e shtyn kolonën lart; mbi pilota vetëm ato që janë krejt brenda tij, me ngarkesën që e kanë gjithmonë
            double Borne(IReadOnlyList<P2> cb, double a, double ar) => onPiles.Count == 0 ? pd.Soil * ar / 1e6 : onPiles.Sum(x => (Geo.Inside(cb, x.At) ? 0 : Geo.DistToPoly(cb, x.At)) + x.D / 2 <= a ? x.Act.Low : 0);

            // fundi i lirë dhe qoshja e murit: copa e tyre 1.5d me forcën që i jep MIDAS, përndryshe me tokën që mblidhet aty
            var nodes = new Dictionary<PlanSheet.CutEl, WallNode>(); var standing = fl.Cuts.Where(x => x.Holds).Select(x => (IReadOnlyList<P2>)x.Poly).ToList();
            foreach (var nd in WallNode.Of(walls, allCols, dB))
            {
                if (!Mine(pi, nd.Tip)) continue; double On(WallNode.Arm a, P2 x, P2 y) { double s0 = (x - nd.Tip).Dot(a.U), s1 = (y - nd.Tip).Dot(a.U); if (s0 > s1) (s0, s1) = (s1, s0); return Geo.DistToPoly(a.Wall.Poly, (x + y) / 2) > 60 && !Geo.Inside(a.Wall.Poly, (x + y) / 2) ? 0 : s1 - s0 < 1 ? 0 : Math.Max(0, Math.Min(s1, a.Len) - Math.Max(s0, -a.T)) / (s1 - s0); }
                double nw = Analysis.WallDemand.Foot(p.Results, nd.Arms.Select(a => (a.Wall.Id, (Func<P2, P2, double>?)((x, y) => On(a, x, y)))), raftOver) is { } nf ? nf.Last : pd.Soil * nd.Tributary(Solid, standing); if (nw <= 0) continue;
                nodes[nd.At with { N = nw }] = nd;
            }
            // β e kolonës nga momentet e saj (EC2 6.4.3(3)), kur analiza i ka dhënë: te radieri tërmeti × γRd·Ω
            var states = cols.Where(x => p.Elements.FirstOrDefault(e => e.Id == x.Id)?.Req?.Feet is not null).ToDictionary(x => x, x => FootStates.Of(new[] { p.Elements.First(e => e.Id == x.Id) }, new[] { new P2(0, 0) }, OwnAxes(x.Poly, pd.W)[0], 0, r, raftOver).Last);
            // a) shpimi: gjeometria e perimetrave në largësinë a = 0.25d … 2d nga faqja (pjesa brenda radierit) dhe sipërfaqja
            //    brenda tyre (rrjetë me hap g), që VEd,red = VEd − q·A(a) dhe vEd = β·VEd,red/(u·d) ≤ vRd,c·2d/a
            var geo = new Dictionary<PlanSheet.CutEl, (string Type, double Beta, double U0, List<(double A, double U, double Ar, double Wu, double Wv)> Steps)>();
            (string Type, double Beta, double U0, List<(double A, double U, double Ar, double Wu, double Wv)> Steps)? Around(PlanSheet.CutEl col, double d)
            {
                var cb = col.Poly; var nd = nodes.GetValueOrDefault(col); bool In(P2 q) => Solid(q) && nd?.Blind(q) != true; var ax = OwnAxes(cb, pd.W)[0];
                double g = Math.Max(20, d / 12);
                var fr = Edges(cb, col.C, pd.W, dir => Reach(col.C, dir), 2 * d);
                var free = fr.Sides.Where(x => x.Free).Select(x => x.Dir).ToList();
                string type = free.Count == 0 ? "e brendshme" : free.Count == 1 || free.Count == 2 && Math.Abs(free[0].Dot(free[1])) > 0.5 ? "anësore" : "qoshe";
                double beta = type == "e brendshme" ? 1.15 : type == "anësore" ? 1.4 : 1.5;
                // kufiri 3d është për kolonën: kafazi te qoshja e radierit mbështetet me të dy faqet e tij
                double u0 = type == "e brendshme" ? Geo.Perimeter(cb) : type == "anësore" ? EdgeU0(cb, fr, free[0], pd.W, d) : Math.Min(col.Column ? 3 * d : double.MaxValue, CornerU0(cb, pd.W));
                if (nd is not null) (type, beta, u0) = (nd.Type, nd.Beta, nd.Corner ? Math.Min(3 * d, nd.Arms.Sum(a => a.Len)) : nd.Arms[0].T + 2 * nd.Arms[0].Len);
                // rrjeta e mostrave simetrike rreth qendrës së kolonës: kolonat simetrike japin të njëjtin rezultat
                var dist = new List<double>();
                var bb = Geo.BoundsOf(cb).Inflate(2 * d + g);
                int nx = (int)Math.Ceiling(Math.Max(col.C.X - bb.MinX, bb.MaxX - col.C.X) / g), ny = (int)Math.Ceiling(Math.Max(col.C.Y - bb.MinY, bb.MaxY - col.C.Y) / g);
                for (int ix = -nx; ix < nx; ix++)
                    for (int iy = -ny; iy < ny; iy++)
                    {
                        var pt = new P2(col.C.X + (ix + 0.5) * g, col.C.Y + (iy + 0.5) * g);
                        if (In(pt)) dist.Add(Geo.Inside(cb, pt) ? 0 : Geo.DistToPoly(cb, pt));
                    }
                dist.Sort();
                double sg = Geo.Area(cb) > 0 ? 1 : -1;
                (double U, double Wu, double Wv) PerimAt(double a)
                {
                    double len = 0, wu = 0, wv = 0; void Put(P2 q, double l) { len += l; wu += Math.Abs((q - col.C).Dot(ax)) * l; wv += Math.Abs((q - col.C).Cross(ax)) * l; }
                    int m = cb.Count;
                    for (int i = 0; i < m; i++)
                    {
                        var p0 = cb[i]; var p1 = cb[(i + 1) % m]; var p2 = cb[(i + 2) % m];
                        var e1 = p1 - p0; double l1 = e1.Len;
                        if (l1 < 1e-6) continue;
                        var u1 = e1 * (1 / l1); var n1 = u1.Perp * -sg;
                        int ns = Math.Max(2, (int)Math.Ceiling(l1 / 25));
                        for (int t = 0; t < ns; t++) if (p0 + u1 * (l1 * (t + 0.5) / ns) + n1 * a is var q0 && In(q0)) Put(q0, l1 / ns);
                        // harku te kulmi p1 (vetëm kulmet konvekse)
                        var e2 = p2 - p1; double l2 = e2.Len;
                        if (l2 < 1e-6) continue;
                        var n2 = (e2 * (1 / l2)).Perp * -sg;
                        double ang = Math.Atan2(n1.Cross(n2), n1.Dot(n2));
                        if (ang * sg <= 1e-6) continue;
                        double arc = a * Math.Abs(ang);
                        int na = Math.Max(2, (int)Math.Ceiling(arc / 25));
                        for (int t = 0; t < na; t++)
                        {
                            double th = ang * (t + 0.5) / na;
                            var dv = new P2(n1.X * Math.Cos(th) - n1.Y * Math.Sin(th), n1.X * Math.Sin(th) + n1.Y * Math.Cos(th));
                            if (In(p1 + dv * a)) Put(p1 + dv * a, arc / na);
                        }
                    }
                    return (len, wu, wv);
                }
                var steps = new List<(double, double, double, double, double)>();
                for (double a = 0.25 * d; a <= 2 * d + 1e-6; a += 0.05 * d)
                {
                    int idx = dist.BinarySearch(a);
                    int cnt = idx >= 0 ? idx + 1 : ~idx;
                    var (pu, wu, wv) = PerimAt(a); steps.Add((a, pu, cnt * g * g, wu, wv));
                }
                // muri në skaj të radierit: rrethi i kontrollit bie më shumë se gjysma jashtë, ngarkesa shkon si shirit (hekuri pingul me murin)
                if (!col.Column && steps[^1].Item2 < 0.5 * (nd is null ? Geo.Perimeter(cb) + 4 * Math.PI * d : nd.Corner ? nd.Arms.Sum(a => a.Len) + Math.PI * d : nd.Arms[0].T + 2 * nd.Arms[0].Len + 2 * Math.PI * d)) return null;
                return (type, beta, u0, steps);
            }
            foreach (var col in cols.Where(x => x.N > 0).Concat(groups.Select(x => x.At)).Concat(nodes.Keys)) if (Around(col, dB) is { } sh) geo[col] = sh;
            PunchZone Zone(PlanSheet.CutEl col, double rho)
            {
                var (type, beta, u0, steps) = geo[col];
                double d = dB, fck = r.Fck, V = col.N;
                double k = Math.Min(2, 1 + Math.Sqrt(200 / d));
                double vr = Math.Max(0.18 / Eurocode.GammaC * k * Math.Pow(100 * Math.Min(0.02, rho) * fck, 1.0 / 3), 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(fck));
                double best = -1, aC = 2 * d, uC = 1, vC = V, rC = vr, vF = V, bC = beta; string by = "";
                foreach (var (a, u, ar, _, _) in steps)
                {
                    if (u <= 1) continue;
                    // lehtësimi vetëm nga presioni i vërtetë ΣNEd/A, jo nga minimumi i rregullit
                    double vred = Math.Max(0, V - Borne(col.Poly, a, ar));
                    double ratio = beta * vred * 1000 / (u * d) / (vr * 2 * d / a);
                    if (ratio > best) { best = ratio; aC = a; uC = u; vC = vred; rC = vr * 2 * d / a; }
                }
                // me momentin e vërtetë të kolonës (EC2 6.4.4(2), 6.51): jo më pak se β e tipit
                if (states.TryGetValue(col, out var st) && st.Count > 0)
                {
                    var ax = OwnAxes(col.Poly, pd.W)[0]; bool round = col.Poly.Count > 12; double c1 = Extent(col.Poly, ax), c2 = Extent(col.Poly, ax.Perp), ku = Footings.PunchK(c1, c2, round), kv = Footings.PunchK(c2, c1, round);
                    foreach (var x in st)
                        foreach (var (a, u, ar, wu, wv) in steps)
                        {
                            double n = x.N[0], vred = n - Borne(col.Poly, a, ar); if (u <= 1 || n <= 0 || vred < 0.05 * n) continue; double bt = Math.Max(beta, 1 + Footings.Bent(x.M[0], wu, wv, ku, kv) * u / (vred * 1000)), ratio = bt * vred * 1000 / (u * d) / (vr * 2 * d / a);
                            if (ratio > best) { best = ratio; aC = a; uC = u; vC = vred; rC = vr * 2 * d / a; vF = n; bC = bt; by = x.Combo; }
                        }
                }
                return new PunchZone
                {
                    Col = col, Type = type, Raft = true, Wall = nodes.ContainsKey(col), VEd = vC, VFull = vF, Beta = bC, Combo = by, D = d, D0 = d, U0 = u0, U1 = uC, Rho = rho, A = aC,
                    VRdc = rC, VRdMax = 0.4 * 0.6 * (1 - fck / 250) * r.Fcd, Sect = $"a = {aC / d:0.00}·d", Area = col.Poly.ToList(),
                };
            }
            // ρ që duhet nën kolonë që shpimi të kalojë (deri në PunchRhoMax): hyn te shtesat poshtë
            var needAs = new Dictionary<PlanSheet.CutEl, double>();
            double rho0 = Math.Sqrt(pd.ProvBot(0) * pd.ProvBot(1)) / (1000 * dB);
            foreach (var col in geo.Keys)
            {
                if (!Zone(col, rho0).Need) continue;
                double rq = rho0;
                while (rq < r.PunchRhoMax - 1e-9 && Zone(col, rq).Need) rq = Math.Min(r.PunchRhoMax, rq + 0.0005);
                needAs[col] = rq * 1000 * dB;
            }
            // muret: hekuri pingul me ta rritet derisa ρ = √(ρx·ρy) të mjaftojë
            var needW = new Dictionary<PlanSheet.CutEl, double>(); var wallAs = new Dictionary<PlanSheet.CutEl, (int J, double As)>();
            foreach (var g in groups) if (needAs.Remove(g.At, out double an)) { double rq = an / (1000 * dB); foreach (var w in g.Walls) needW[w] = Math.Min(r.PunchRhoMax, g.Walls.Count > 1 ? rq : Math.Max(rq, rq * rq / Math.Max(rho0, 1e-6))) * 1000 * dB; }

            // fundi i murit: shtesat pingul me murin dhe ato përgjatë tij; qoshja: ato pingul me të dy muret
            var needT = new List<(P2 Tip, double As)>(); var tipAs = new List<(P2 Tip, int J, double As)>();
            foreach (var (at, nd) in nodes) if (needAs.Remove(at, out double an)) { foreach (var a in nd.Arms) needW[a.Wall] = Math.Max(needW.GetValueOrDefault(a.Wall), an); if (!nd.Corner) needT.Add((nd.Tip, an)); }

            // b) shtesat poshtë nën kolonat e lira: shiriti i kolonave, 0.30·l nga faqja (soleta pa trarë e përmbysur, 9.4.1(2))
            var rBot = new Dictionary<PlanSheet.CutEl, double[]>();
            bool colExtra = false, wallExtra = false;
            for (int j = 0; j < 2; j++)
            {
                var w = pd.W[j]; var n = w.Perp;
                var (bd, bsp) = pd.Bot[j];
                var ts = MeshT(j, bsp);
                double l1 = pd.Ln[j] > 0 ? pd.Ln[j] : 6000;
                foreach (var col in cols)
                {
                    if (!rBot.TryGetValue(col, out var at)) rBot[col] = at = new double[2];
                    at[j] = pd.ProvBot(j);
                    double cw = Size(col, w);
                    bool edgeW = Reach(col.C, w) - cw / 2 < 2 * dB || Reach(col.C, w * -1) - cw / 2 < 2 * dB;
                    double mcs = Take(r.FlatColNeg * (edgeW ? 0.26 : 0.70) * pd.M0[j] / (pd.ColStrip / 1000), FeColumn(s, col, w, pd.ColStrip, true)), mq = Cracks(s) ? Quasi(pd, r.FlatColNeg * (edgeW ? 0.26 : 0.70) * pd.M0[j] / (pd.ColStrip / 1000), FeColumn(s, col, w, pd.ColStrip, true, true)) : 0, dia = bd;
                    double flex = Bend(mcs, dB), need = Math.Max(flex, needAs.GetValueOrDefault(col));
                    double extra = need - pd.ProvBot(j);
                    void Need() => fd.Needs.Add(new SlabNeed { Kind = "kolona", Panel = pi, J = j, W = w, Layer = SlabLayer.Bottom, Need = flex, Prov = at[j], Half = pd.ColStrip / 2, Pts = { col.C }, Col = col, Name = col.Mark, Mq = mq, WkMax = Wk(s), H = s.H, D = dB, DiaAuto = dia });
                    if (extra <= 1 && !Tears(s, mq, dB, pd.Bot[j], pd.ProvBot(j))) { Need(); continue; }
                    var (dd, per) = Tight(s, mq, dB, pd.Bot[j], pd.ProvBot(j), extra, bsp, Choose);
                    double half = cw / 2 + Math.Max(Num.Up(r.FlatReach * l1, 50), r.Anchorage(dd));
                    double cT = col.C.Dot(n), cW = col.C.Dot(w);
                    var bars = new List<(int, SlabBar)>();
                    foreach (double t in ts)
                        for (int k2 = 0; k2 < per; k2++)
                        {
                            double tt = t + Slot(per, k2, bsp, pd.Bot[j].D, dd);
                            if (Math.Abs(tt - cT) > pd.ColStrip / 2) continue;
                            var sb = Bar(n * tt + w * cW, w, half, half);
                            if (sb is not null) bars.Add((0, sb));
                        }
                    if (bars.Count == 0) { Need(); continue; }
                    Group(fd, bars, SlabLayer.Bottom, SlabSet.Extra, w, dd, bsp / per, pi);
                    dia = Crack.Mean((bd, pd.ProvBot(j)), (dd, Urim.Area(dd) * 1000 * per / bsp)); at[j] = pd.ProvBot(j) + Urim.Area(dd) * 1000 * per / bsp; Need();
                    colExtra = true;
                }
            }

            // c) shtesat poshtë nën muret dhe te skajet e tyre të lira
            OverWalls(pi, 0, s.H - c - Math.Max(pd.Top[0].D, pd.Top[1].D), c, true, true, (x, w, a, b) => Bar(x, w, a, b, true), Choose, _ => 0, (_, _, _) => { });
            wallExtra = OverWalls(pi, q, dB, c, false, false, (x, w, a, b) => Bar(x, w, a, b), Choose, x => needW.GetValueOrDefault(x), (x, j, a) => wallAs[x] = (j, a), q => needT.Where(x => (x.Tip - q).Len < 80).Select(x => x.As).DefaultIfEmpty(0).Max(), (q, j, a) => tipAs.Add((q, j, a)));

            // d) shpimi me hekurin e vendosur (rrjeta + shtesat nën kolonë)
            var weak = new List<(PunchZone Z, string At)>();
            foreach (var col in geo.Keys)
            {
                var at = rBot.GetValueOrDefault(col) ?? new[] { pd.ProvBot(0), pd.ProvBot(1) };
                if (nodes.TryGetValue(col, out var nd)) { var (b0, b1) = NodeAs(nd, pd, pd.ProvBot(0), pd.ProvBot(1), wallAs, tipAs); at = new[] { b0, b1 }; }
                else if (!col.Column) for (int j = 0; j < 2; j++) at[j] += groups.First(x => x.At == col).Walls.Select(w => wallAs.TryGetValue(w, out var x) && x.J == j ? x.As : 0).Max();
                var z = Zone(col, Math.Sqrt(at[0] * at[1]) / (1000 * dB));
                fd.Punch.Add(z); if (z.Fail || z.Need) weak.Add((z, Analysis.GridRef.Label(p, col.C)));
            }
            // qoshet e të njëjtit kafaz në të njëjtën fushë: një mesazh, për më të keqen
            foreach (var same in weak.GroupBy(x => (x.Z.Below, x.At, x.Z.Fail)))
            {
                var z = same.MaxBy(x => x.Z.Fail ? x.Z.VEd0 / Math.Max(x.Z.VRdMax, 1e-9) : x.Z.VEd1 / Math.Max(x.Z.VRdc, 1e-9)).Z; string at = same.Key.At + (same.Count() > 1 ? $" ({same.Count()} vende, më e keqja)" : "");
                if (z.Fail)
                    fd.Warnings.Add($"Shpimi i radierit nën {z.Below} te akset {at}: vEd,0 = {z.VEd0:0.00} > vRd,max = {z.VRdMax:0.00} MPa te faqja{(z.Wall ? "" : " e kolonës")}; rrit trashësinë e radierit.");
                else
                    fd.Warnings.Add($"Shpimi i radierit nën {z.Below} te akset {at}: vEd = {z.VEd1:0.00} > vRd = {z.VRdc:0.00} MPa edhe me ρl = {r.PunchRhoMax * 100:0.00}%; " +
                                    $"rrit trashësinë e radierit ose shto trashësim poshtë {(z.Wall ? "tij" : "kolonës")}.");
            }
            // e) pilota e shpon radierin nga poshtë: d nga koka e saj te rrjeta e sipërme; perimetri deri në mes të rrugës për te pilota fqinje.
            //    Kolona, muri dhe pesha që qëndrojnë brenda perimetrit shkojnë drejt te pilota (EC2 6.4.4(2))
            var pushed = onPiles.Where(x => Mine(pi, x.At) && x.Act.N > 0 && x.E.P2.Z >= s.Z - s.H - 1).ToList();
            if (pushed.Count > 0)
            {
                var above = Analysis.PileDemand.Loads(p, p.Elements.First(e => e.Id == s.Id), r, false); double dT0 = s.H - c - Math.Max(pd.Top[0].D, pd.Top[1].D), own = 25 * s.H / 1000; int over = 0;
                foreach (var x in pushed)
                {
                    double dp = dT0 - Math.Max(0, x.E.P2.Z - (s.Z - s.H)); if (dp < 100) continue; var ring = Enumerable.Range(0, 24).Select(i => x.At + new P2(Math.Cos(i * Math.PI / 12), Math.Sin(i * Math.PI / 12)) * (x.D / 2)).ToList();
                    var cut = new PlanSheet.CutEl(ring, true, x.E.Mark.Length > 0 ? x.E.Mark : "PL", $"Ø{Num.Cm(x.D)}", x.At, false, "", false, N: x.Act.N) { Id = x.E.Id }; if (Around(cut, dp) is not { } sh) continue;
                    double clear = onPiles.Where(o => o.E != x.E).Select(o => (o.At - x.At).Len - (o.D + x.D) / 2).DefaultIfEmpty(1e9).Min(), lim = Math.Max(0.25 * dp, Math.Min(2 * dp, clear / 2)); var near = above.Select(o => (R: (o.At - x.At).Len - x.D / 2, o.Low)).Where(o => o.R <= 2 * dp).ToList();
                    double rho = Math.Sqrt(pd.ProvTop(0) * pd.ProvTop(1)) / (1000 * dp), k = Math.Min(2, 1 + Math.Sqrt(200 / dp)), vr = Math.Max(0.18 / Eurocode.GammaC * k * Math.Pow(100 * Math.Min(0.02, rho) * r.Fck, 1.0 / 3), 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(r.Fck));
                    double best = -1, aC = 0, uC = 1, vC = 0; foreach (var (a, u, inside, _, _) in sh.Steps) { if (u <= 1 || a > lim + 1e-6) continue; double v = Math.Max(0, x.Act.N - near.Where(o => o.R <= a).Sum(o => o.Low) - own * inside / 1e6), q0 = sh.Beta * v * 1000 / (u * dp) / (vr * 2 * dp / a); if (q0 > best) (best, aC, uC, vC) = (q0, a, u, v); }
                    if (best < 0) continue;
                    fd.Punch.Add(new PunchZone { Col = cut, Type = sh.Type, Raft = true, Pile = true, Axis = pd.W[0], VEd = vC, VFull = x.Act.N, Beta = sh.Beta, Combo = x.Act.Combo, D = dp, D0 = dp, U0 = sh.U0, U1 = uC, Rho = rho, A = aC, VRdc = vr * 2 * dp / aC, VRdMax = 0.4 * 0.6 * (1 - r.Fck / 250) * r.Fcd, Sect = $"a = {aC / dp:0.00}·d", Area = ring }); if (fd.Punch[^1] is { Fail: true } or { Need: true }) over++;
                }
                if (over > 0) { var z = fd.Punch.Where(q0 => q0.Pile && (q0.Fail || q0.Need)).MaxBy(q0 => q0.Ratio)!; fd.Warnings.Add($"Shpimi i radierit nga {(over == 1 ? z.Name : $"{over} pilota (më keq {z.Name} te akset {Analysis.GridRef.Label(p, z.Col.C)})")}: {(z.Fail ? $"vEd,0 = {z.VEd0:0.00} > vRd,max = {z.VRdMax:0.00}" : $"vEd = {z.VEd1:0.00} > vRd = {z.VRdc:0.00}")} MPa; rrit trashësinë e radierit, dendëso rrjetën e sipërme ose shto pilota."); }
            }
            int noN = cols.Count(x => x.N <= 0);
            if (noN > 0) fd.Warnings.Add($"Radieri: {noN} kolona pa NEd nga MIDAS; shpimi nuk u kontrollua për to.");
            if (First(pi) && preN.Count > 0) fd.Warnings.Add($"Radieri: {preN.Count} kolona pa NEd nga MIDAS; shpimi dhe presioni u llogaritën me N paraprake nga ngarkesat e planeve ({Num.F(r.SlsFactor)}·(G + Q)).");

            if (!First(pi)) continue;
            // e) kalorësit: këmbët mbi rrjetën e poshtme, pjesa e sipërme nën rrjetën e sipërme; 1 copë për RaftChairArea m²
            double chD = s.H <= 800 ? 16 : s.H <= 1200 ? 20 : 22;
            // brinjët në cm të plotë: këmbët 40, lartësia në cm, pjesa e sipërme ≥ 50 merr diferencën deri te L (shumëfish i 5 cm)
            double rise = Num.Down(s.H - 2 * c - pd.Bot[0].D - pd.Bot[1].D - pd.Top[0].D - pd.Top[1].D, 10), foot = 400;
            double lch = Num.Up(2 * foot + 2 * rise + 500, 50), topL = lch - 2 * foot - 2 * rise;
            double areaM2 = (Math.Abs(Geo.Area(s.Outer)) - s.Holes.Sum(h => Math.Abs(Geo.Area(h)))) / 1e6;
            int nch = Math.Max(1, (int)Math.Ceiling(areaM2 / r.RaftChairArea - 1e-9));
            if (fd.Chair is { } ch0 && ch0.Dia == chD && Math.Abs(ch0.Length - lch) < 1) ch0.Count += nch;
            else fd.Chair ??= new RaftChair { Dia = chD, Rise = rise, Foot = foot, Top = topL, Length = lch, Count = nch, Area = r.RaftChairArea };

            // f) shënimet
            string ar = r.RaftChairArea.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            fd.Notes.Add($"Radieri h = {Num.Cm(s.H)} cm: soletë pa trarë e përmbysur (EC2 Aneksi I) nën {(PilesUnder(s).Count > 0 ? "reaksionin e pilotave të shpërndarë njëtrajtësisht" : "presionin neto të tokës")} q = max(ΣNEd/A, " +
                         $"{Num.F(r.SoilNetMin)}) = {Num.F(q)} kN/m²; M0 = q·l2·ln²/8, shiriti i kolonave (l/4 në çdo anë) merr {r.FlatColNeg * 100:0}% " +
                         $"të momentit mbi kolonë (poshtë) dhe {r.FlatColPos * 100:0}% të hapësirës (sipër); rrjetat e njëjta poshtë e sipër, ≥ As,min (9.3.1.1).");
            if (onPiles.Count > 0)
            {
                var top = onPiles.MaxBy(x => x.Act.N); bool solved = top.Act.Midas; fd.Notes.Add($"Radieri mbi {onPiles.Count} pilota: pilota më e ngarkuar NEd = {top.Act.N:0} kN, në shfrytëzim {onPiles.Max(x => x.Act.Serve):0} kN ({(solved ? "reaksionet e MIDAS-it" + (raftOver > 1 ? $", tërmeti × {Num.F(raftOver)}" : "") : "ngarkesat e planeve, të ndara sipas uljes së pllakës")}); çdo pilotë kontrollohet edhe në shpim nga poshtë, me rrjetën e sipërme.");
                if (!solved) fd.Warnings.Add("Radieri mbi pilota pa rezultate nga MIDAS: momentet janë me reaksion të shpërndarë njëtrajtësisht. Dërgoje modelin te MIDAS që të merren momentet dhe reaksionet e vërteta të pilotave.");
            }
            if (colExtra || wallExtra)
                fd.Notes.Add("Shtesat poshtë vendosen ndërmjet shufrave të rrjetës, " + (colExtra ? "nën kolonat në shiritin e kolonave, " : "") +
                             (wallExtra ? "nën muret pingul me murin (M = 0.70·q·l²/8; 0.26 te muret në skaj, ≥ q·e²/2), " : "") +
                             $"{r.FlatReach:0.00}·l nga faqja në çdo anë; te skaji kthehen lart.");
            if (geo.Count > 0)
                fd.Notes.Add("Shpimi nën kolonat (EC2 6.4.4(2)): VEd,red = VEd − " + (PilesUnder(s).Count > 0 ? "reaksionet e pilotave që janë të tëra brenda perimetrit" : "(ΣNEd/A)·A(a)") + ", perimetri në largësinë a ≤ 2d me raportin më të madh, " +
                             "vRd = vRd,c·2d/a (≥ vmin·2d/a); te faqja e kolonës VEd i plotë ≤ vRd,max." + (groups.Count > 0 ? " Kafazet dhe muret me kolonat që prekin: një sipërfaqe e ngarkuar." : "") + (fd.Punch.Any(x => x.Raft && x.Wall) ? WallNote : "") +
                             (states.Count > 0 ? $" β e kolonave nga momenti i MIDAS-it (6.51), jo nën 1.15 / 1.4 / 1.5" + (raftOver > 1 ? $"; tërmeti × {Num.F(raftOver)} (EC8 4.4.2.6(8))." : ".") : ""));
            if (Cracks(s)) fd.Notes.Add($"Plasaritja (EC2 7.3.4): wk ≤ {Num.F(Wk(s))} mm me ngarkesat pothuajse të përhershme (G + ψ2·Q){(FeOf(s, true) is null ? "" : ", momentet nga MIDAS")}, shtresa {Num.Cm(c)} cm.");
            fd.Notes.Add($"Kalorësit Ø{chD:0} L={Num.Cm(lch)} ({fd.Chair!.Text}), 1 copë/{ar} m² ({fd.Chair.Count} copë), mbajnë rrjetën e sipërme gjatë betonimit.");
        }

        // ---- 4. shufrat rreth hapjeve: në çdo anë gjysma e hekurit që pret hapja (EC2 9.3.1.4, 9.2.1.5), të paktën 2Ø12, poshtë dhe sipër ----
        foreach (var s in fl.Slabs.Where(x => Designable(x.Kind) && x.Kind != SlabKind.Raft))
        {
            double c = Cover(s); var dias = r.SlabDia.Select(x => (double)x).Append(r.SlabTrimDia).Where(x => x >= r.SlabTrimDia).Distinct().OrderBy(x => x).ToList(); double lack = 0, lackNeed = 0;
            foreach (var h in s.Holes)
            {
                var hb = Geo.BoundsOf(h);
                if (Math.Min(hb.W, hb.H) < 300) continue;
                double sg = Geo.Area(h) > 0 ? 1 : -1;
                for (int i = 0; i < h.Count; i++)
                {
                    var a = h[i]; var b = h[(i + 1) % h.Count];
                    if ((b - a).Len < 300) continue;
                    var u = (b - a).Unit;
                    // jashtë hapjes (në soletë): për CCW, e djathta e brinjës
                    var o = u.Perp * -sg;
                    var mid = (a + b) / 2 + o * (c + 40);
                    if (InObs(mid) || !Geo.Inside(s.Outer, mid)) continue;
                    var w = Norm(u); int pi = PanelAt((a + b) / 2 + o * 160); var pd = pi >= 0 && pi < fd.Panels.Count ? fd.Panels[pi] : null; int j = pd is null ? -1 : Math.Abs(pd.W[0].Dot(w)) > 0.9 ? 0 : Math.Abs(pd.W[1].Dot(w)) > 0.9 ? 1 : -1;
                    foreach (var layer in new[] { SlabLayer.Bottom, SlabLayer.Top })
                    {
                        // sa pritet: gjerësia e hapjes pingul me shufrat × As e rrjetës që duhet; brinja e një hapjeje me shumë qoshe merr pjesën e vet
                        double cut = j < 0 ? 0 : (layer == SlabLayer.Bottom ? pd!.AsBot[j] : pd!.AsTop[j]) * Extent(h, w.Perp) / 1000 / 2, td = dias.FirstOrDefault(d => Math.Max(r.SlabTrimCount, 4) * Urim.Area(d) >= cut); if (td == 0) td = dias[^1];
                        int count = Math.Max(r.SlabTrimCount, (int)Math.Ceiling(cut / Urim.Area(td) - 1e-6)); if (count > 8) { if (cut > lackNeed) (lack, lackNeed) = (8 * Urim.Area(td), cut); count = 8; }
                        bool main = layer == SlabLayer.Bottom && j >= 0 && pd!.Share[j] >= 0.5 && Extent(h, w.Perp) > 600; double anc = r.Anchorage(td);
                        var bars = new List<(int, SlabBar)>();
                        for (int k = 0; k < count; k++)
                        {
                            var m = (a + b) / 2 + o * (c + 40 + k * 60);
                            if (InObs(m) || !Geo.Inside(s.Outer, m)) continue;
                            // drejtimi kryesor: deri te mbështetjet, se ngarkesën e shiritit të prerë e çojnë atje këto shufra
                            double half = main ? r.MaxBarLength / 2 : (b - a).Len / 2 + anc;
                            // nuk del nga soleta, as brenda murit
                            double Room(P2 dir)
                            {
                                double best = half;
                                foreach (var x in obstacles.Concat(new[] { (IReadOnlyList<P2>)s.Outer }))
                                    foreach (var q in PlanSheet.RayAll(x, m, dir)) { double t = (q - m).Dot(dir); if (t > 1 && t - c < best) best = t - c; }
                                foreach (var x in s.Holes) foreach (var q in PlanSheet.RayAll(x, m, dir)) { double t = (q - m).Dot(dir); if (t > 1 && t - c < best) best = t - c; }
                                return best;
                            }
                            double ra = Room(w * -1), rb = Room(w);
                            double l0 = ra + rb, lr = Num.Down(l0, 50); if (lr < 300) continue;
                            var pa_ = m - w * (ra - (l0 - lr) / 2); var pb_ = m + w * (rb - (l0 - lr) / 2);
                            double t = m.Dot(w.Perp);
                            bars.Add((0, new SlabBar(t, pa_, pb_, 0, 0, lr)));
                        }
                        if (bars.Count == 0) continue;
                        var set = new SlabSet { Layer = layer, Role = SlabSet.Trim, W = w, Dia = td, S = 60, Panel = -1 };
                        set.Bars.AddRange(bars.Select(x => x.Item2).OrderBy(x => x.T));
                        fd.Sets.Add(set);
                    }
                }
            }
            if (lackNeed > lack + 1) fd.Check(s, new("Shufrat rreth hapjes", "EC2 9.3.1.4", $"{lack:0} mm² në anë", $"≥ {lackNeed:0} mm² (gjysma e të prerave)", false, "vendos trarë rreth hapjes"));
        }
        // dy shtesa për hap aty ku në çerekët nuk nxënë: vendi i tyre thuhet, sepse "Ø20/7.5" vetëm do t'i vinte ngjitur me rrjetën
        foreach (var g in fd.Tight.Where(x => SlabExtras.Thirds(x.Mesh.S, x.Mesh.D, x.Set.Dia, r.MinClearSpacing) && Math.Abs(x.Set.S * 2 - x.Mesh.S) < 1).GroupBy(x => x.Mesh).OrderBy(g => g.Key.S).ToList())
        {
            var l = g.Select(x => (x.Set.Dia, x.Set.S)).Distinct().OrderBy(x => x.Dia).Select(x => $"Ø{x.Dia:0}/{Num.Cm5(x.S)}").ToList();
            fd.Notes.Add($"Shtesat {string.Join(", ", l.SkipLast(1)) + (l.Count > 1 ? " dhe " : "") + l[^1]}: dy shufra mes çdo dy shufrave të rrjetës Ø{g.Key.D:0}/{Num.Cm5(g.Key.S)}, të gjitha të baraslarguara (një shufër çdo {Num.Cm5(g.Key.S / 3)} cm), që betoni të kalojë mes tyre (EC2 8.2).");
        }
        return fd;
    }

    /// <summary>Shtesa nuk kalon shufrën e tregut (12 m): te hapësirat mbi 19 m shkurtohen skajet që mbarojnë brenda fushës.</summary>
    static (double A, double B) Stock(double a, double b, ref bool cutA, ref bool cutB, ref double legA, ref double legB, double max)
    {
        double over = a + b + Math.Abs(legA) + Math.Abs(legB) - max; if (over <= 0) return (a, b);
        // të dy skajet te buza e soletës ose e hapjes: krahu më i gjatë mbaron pak para buzës, pa këmbë
        if (cutA && cutB)
        {
            if (a >= b) { over -= Math.Abs(legA); legA = 0; cutA = false; } else { over -= Math.Abs(legB); legB = 0; cutB = false; }
            over = Math.Max(over, 50); return cutA ? (a, b - over) : (a - over, b);
        }
        return cutA ? (a, b - over) : cutB ? (a - over, b) : (a - over / 2, b - over / 2);
    }

    /// <summary>Shufra paralele me skajin e soletës ose të hapjes, më afër se mbulesa prej tij: zhvendoset brenda, në largësinë e mbulesës.</summary>
    static P2 Inward(IEnumerable<IReadOnlyList<P2>> rings, P2 q, P2 w, double c, Func<P2, bool> solid)
    {
        var n = w.Perp; double t = q.Dot(n), s = q.Dot(w);
        foreach (var h in rings)
            for (int i = 0; i < h.Count; i++)
            {
                P2 a = h[i], b = h[(i + 1) % h.Count]; double e = (a.Dot(n) + b.Dot(n)) / 2 - t; if (Math.Abs((b - a).Dot(n)) > 2 || Math.Abs(e) >= c - 0.5 || s < Math.Min(a.Dot(w), b.Dot(w)) - 1 || s > Math.Max(a.Dot(w), b.Dot(w)) + 1) continue;
                var m = q + n * e; bool up = solid(m + n * 3), dn = solid(m - n * 3); if (up != dn) return q + n * (e + (up ? c : -c));
            }
        return q;
    }

    static double Extent(IReadOnlyList<P2> q, P2 dir) => q.Max(x => x.Dot(dir)) - q.Min(x => x.Dot(dir));

    /// <summary>
    /// Drejtimet e faqeve të vetë seksionit (drejtkëndëshi më i vogël rreth tij), në rendin e <paramref name="w"/>. Kolona e kthyer nuk
    /// matet sipas rrjetës së hekurit: projeksioni i saj është më i madh se faqja (50×50 në 45° do të dilte 71 cm). Rrethi dhe seksioni
    /// që rri sipas rrjetës marrin drejtimet e rrjetës.
    /// </summary>
    internal static P2[] OwnAxes(IReadOnlyList<P2> q, IReadOnlyList<P2> w)
    {
        double best = Extent(q, w[0]) * Extent(q, w[1]) * 0.98; P2? own = null;
        for (int i = 0; i < q.Count; i++)
        {
            var e = q[(i + 1) % q.Count] - q[i]; if (e.Len < 20) continue;
            var u = e.Unit; double a = Extent(q, u) * Extent(q, u.Perp); if (a < best) { best = a; own = u; }
        }
        if (own is not { } o) return new[] { w[0], w[1] };
        return Math.Abs(o.Dot(w[0])) >= Math.Abs(o.Perp.Dot(w[0])) ? new[] { o, o.Perp } : new[] { o.Perp, o };
    }

    /// <summary>Anët e kolonës dhe largësia e tyre nga buza e soletës. Skew: buza më e afërt nuk është paralele me faqet e kolonës.</summary>
    readonly record struct ColumnSides(List<(P2 Dir, double E, bool Free)> Sides, bool Skew);

    /// <summary>
    /// Ku është buza e lirë: matet pingul me faqet e kolonës; kur kolona është e kthyer dhe buza është paralele me rrjetën (largësia
    /// sipas rrjetës del më e vogël), sipas rrjetës. E lirë = më afër se <paramref name="lim"/> nga faqja.
    /// </summary>
    static ColumnSides Edges(IReadOnlyList<P2> q, P2 at, IReadOnlyList<P2> w, Func<P2, double> reach, double lim)
    {
        List<(P2 Dir, double E, bool Free)> By(IReadOnlyList<P2> f) => new[] { f[0], f[0] * -1, f[1], f[1] * -1 }
            .Select(d => (d, reach(d) - q.Max(x => (x - at).Dot(d)))).Select(x => (x.d, x.Item2, x.Item2 < lim)).ToList();
        var own = OwnAxes(q, w); var a = By(own);
        if (Math.Abs(own[0].Dot(w[0])) > 0.9999) return new(a, false);
        var b = By(w); return b.Min(x => x.E) < 0.95 * a.Min(x => x.E) ? new(b, true) : new(a, false);
    }

    /// <summary>u0 i kolonës anësore (EC2 6.4.5(3)): c2 + 3d ≤ c2 + 2c1, me faqet e vetë kolonës; me kënd ndaj buzës, më i vogli i dy anëve.</summary>
    static double EdgeU0(IReadOnlyList<P2> col, ColumnSides s, P2 free, IReadOnlyList<P2> w, double d)
    {
        var o = OwnAxes(col, w); double k1 = Extent(col, o[0]), k2 = Extent(col, o[1]);
        double U(double perp, double par) => Math.Min(par + 3 * d, par + 2 * perp);
        return s.Skew ? Math.Min(U(k1, k2), U(k2, k1)) : Math.Abs(free.Dot(o[0])) >= Math.Abs(free.Dot(o[1])) ? U(k1, k2) : U(k2, k1);
    }
    /// <summary>c1 + c2 i kolonës së qoshes, me faqet e vetë kolonës.</summary>
    static double CornerU0(IReadOnlyList<P2> col, IReadOnlyList<P2> w) { var o = OwnAxes(col, w); return Extent(col, o[0]) + Extent(col, o[1]); }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PlanSheet.Floor, Dictionary<string, double>> _early = new();
    /// <summary>N paraprake (kN) te këmba e kolonave dhe mureve mbi radier, sipas id-së; një herë për çdo kat të ndërtuar.</summary>
    internal static Dictionary<string, double> Early(VkProject p, PlanSheet.Floor fl, Urim r) => _early.GetValue(fl, _ => fl.Down?.Value ?? Down(p, r));
    static Dictionary<string, double> Down(VkProject p, Urim r) => Takedown.Of(p, r, 1).ToDictionary(x => x.Key, x => Math.Max(0, x.Value) * r.SlsFactor);

    /// <summary>U1 = pjesa e perimetrit në 2d që humbet pas hapjeve; U0 = mm të faqeve të kolonës me hapje më afër se d.</summary>
    static (bool Any, double U1, double U0) HoleLoss(PlanSheet.CutEl col, List<P2> ar, double d, double d0, PlanSheet.SlabEl s)
    {
        var near = s.Holes.Where(h => h.Any(q => Geo.DistToPoly(ar, q) <= 6 * d) || ar.Any(q => Geo.DistToPoly(h, q) <= 6 * d)).ToList(); if (near.Count == 0) return default;
        // këndet e tangjenteve; hapja e gjatë drejt kolonës (l1 > l2) merret me gjerësi √(l1·l2) (fig. 6.14)
        var cones = near.Select(h =>
        {
            var u = (Geo.Centroid(h) - col.C).Unit; double lo = 0, hi = 0; foreach (var q in h) { var v = q - col.C; double a = Math.Atan2(u.X * v.Y - u.Y * v.X, u.Dot(v)); lo = Math.Min(lo, a); hi = Math.Max(hi, a); }
            double l1 = Extent(h, u), l2 = Extent(h, u.Perp); if (l1 > l2 && l2 > 1) { double g = Math.Sqrt(l1 / l2); lo = Math.Atan(Math.Tan(Math.Max(lo, -1.5)) * g); hi = Math.Atan(Math.Tan(Math.Min(hi, 1.5)) * g); }
            return (u, lo, hi);
        }).ToList();
        double all = 0, lost = 0; P2? was = null;
        for (int i = 0; i <= 720; i++)
        {
            // pika e perimetrit në 2d nga faqja, në këtë drejtim nga qendra
            var dir = new P2(1, 0).Rot(i * Math.PI / 360); double a = 0, b = 4 * d + ar.Max(q => (q - col.C).Len); for (int it = 0; it < 24; it++) { double m = (a + b) / 2; var q = col.C + dir * m; if (Geo.Inside(ar, q) || Geo.DistToPoly(ar, q) < 2 * d) a = m; else b = m; }
            var at = col.C + dir * a; if (was is { } p0 && Geo.Inside(s.Outer, at)) { double l = (at - p0).Len; all += l; if (cones.Any(c => Math.Atan2(c.u.X * dir.Y - c.u.Y * dir.X, c.u.Dot(dir)) is var t && t >= c.lo && t <= c.hi)) lost += l; } was = at;
        }
        double face = 0; double sg = Geo.Area(col.Poly) > 0 ? -1 : 1;
        for (int i = 0; i < col.Poly.Count; i++)
        {
            var p = col.Poly[i]; var v = col.Poly[(i + 1) % col.Poly.Count] - p; int n = Math.Max(1, (int)(v.Len / 25)); var o = v.Unit.Perp * sg;
            for (int k = 0; k < n; k++) { var q = p + v * ((k + 0.5) / n); if (near.Any(h => PlanSheet.RayAll(h, q, o).Any(x => (x - q).Dot(o) is >= 0 and var t && t < d0))) face += v.Len / n; }
        }
        return (true, all > 0 ? Math.Min(0.75, lost / all) : 0, face);
    }

    /// <summary>Perimetri në largësinë <paramref name="a"/> nga sipërfaqja e ngarkuar, vetëm brenda soletës: gjatësia, qendra (nga kolona, sipas u dhe v) dhe W = Σ|e|·dl rreth saj (6.40).</summary>
    static (double Len, P2 G, double Wu, double Wv) Ring(IReadOnlyList<P2> area, bool round, double a, P2 at, P2 u, PlanSheet.SlabEl s)
    {
        var ct = Footings.Contour(area, Geo.BoundsOf(area), round, a); var bits = new List<(P2 Q, double L)>(); double len = 0; var g = new P2(0, 0);
        for (int i = 0; i < ct.Count; i++)
        {
            P2 p0 = ct[i], e = ct[(i + 1) % ct.Count] - p0; int n = Math.Max(1, (int)Math.Ceiling(e.Len / 25));
            for (int k = 0; k < n; k++) { var q = p0 + e * ((k + 0.5) / n); if (!Geo.Inside(s.Outer, q) || s.Holes.Any(h => Geo.Inside(h, q))) continue; var w = new P2((q - at).Dot(u), (q - at).Dot(u.Perp)); double l = e.Len / n; bits.Add((w, l)); len += l; g += w * l; }
        }
        if (len > 0) g /= len; return (len, g, bits.Sum(b => Math.Abs(b.Q.X - g.X) * b.L), bits.Sum(b => Math.Abs(b.Q.Y - g.Y) * b.L));
    }

    /// <summary>
    /// Shpimi (EC2 6.4, 9.4.3) te një kolonë: lloji nga largësia te skaji (&lt; 2d), u0, u1, β, vRd,c, vRd,max dhe, kur duhen,
    /// kunjat me kokë në shina (sr ≤ 0.75d, s0 = 0.4d, e fundit brenda 1.5d nga uout,ef, st ≤ 1.5d në u1).
    /// </summary>
    static PunchZone Punch(PlanSheet.CutEl col, double vEd, double d, double rx, double ry, bool under, SlabPanelDesign pd,
                           Func<P2, P2, bool, double> reach, double cover, Urim r,
                           IReadOnlyList<P2>? area = null, double d0 = 0, string sect = "", double studH = 0, WallNode? node = null, List<SlabAct>? acts = null, P2 cap = default)
    {
        double fck = r.Fck, fyk = r.Fyk;
        var ar = (area ?? col.Poly).ToList();
        bool head = area is not null;
        double Half(P2 dir) => ar.Max(x => (x - col.C).Dot(dir));
        var fr = Edges(ar, col.C, pd.W, dd => reach(col.C, dd, false), 2 * d); var free = fr.Sides;
        int nf = free.Count(x => x.Free);
        // c1, c2: përmasat e sipërfaqes së ngarkuar (u1), sipas faqeve të veta; u0 te faqja e kolonës
        var own = OwnAxes(ar, pd.W); double c1 = Extent(ar, own[0]), c2 = Extent(ar, own[1]);
        double dF = d0 > 0 ? d0 : d;
        double per = Geo.Perimeter(ar), perC = Geo.Perimeter(col.Poly);
        string type; double u0, u1, beta; Func<double, double> uAt;
        if (nf == 0)
        {
            type = "e brendshme"; beta = 1.15; u0 = perC; u1 = per + 4 * Math.PI * d; uAt = x => per + 2 * Math.PI * x;
            // koka drejtkëndëshe (EC2 6.4.2(9), (6.36)–(6.37)): rrethi ekuivalent rcont = 2d + min(0.56√(l1·l2), 0.69·l1)
            if (head)
            {
                double l1 = Math.Min(c1, c2), l2 = Math.Max(c1, c2);
                u1 = Math.Min(u1, 2 * Math.PI * (2 * d + Math.Min(0.56 * Math.Sqrt(l1 * l2), 0.69 * l1)));
            }
        }
        else if (nf == 1 || nf == 2 && free.Where(x => x.Free).Select(x => Math.Abs(x.Dir.Dot(free[0].Dir)) > 0.5).Distinct().Count() == 1)
        {
            var f = free.First(x => x.Free);
            bool first = Math.Abs(f.Dir.Dot(own[0])) >= Math.Abs(f.Dir.Dot(own[1]));
            double cPerp = first ? c1 : c2, cPar = first ? c2 : c1, e = Math.Max(0, f.E);
            if (fr.Skew) (cPerp, cPar) = (Math.Min(c1, c2), Math.Max(c1, c2));      // me kënd ndaj buzës: b0 më i vogli
            type = "anësore"; beta = 1.4;
            u0 = EdgeU0(col.Poly, fr, f.Dir, pd.W, dF);
            double b0 = cPar + 2 * cPerp + 2 * e;
            u1 = b0 + 2 * Math.PI * d; uAt = x => b0 + Math.PI * x;
        }
        else
        {
            var fs = free.Where(x => x.Free).Take(2).ToList();
            double e1 = Math.Max(0, fs[0].E), e2 = Math.Max(0, fs[1].E);
            type = "qoshe"; beta = 1.5;
            u0 = Math.Min(3 * dF, CornerU0(col.Poly, pd.W));
            double b0 = c1 + c2 + e1 + e2;
            u1 = b0 + Math.PI * d; uAt = x => b0 + Math.PI / 2 * x;
        }
        if (node is not null) beta = node.Beta;
        // momenti i kolonës (EC2 6.39): β = 1 + k·(u1/W1)·M/V rreth qendrës së perimetrit, pra te skaji dhe qoshja hyn edhe zhvendosja e tij; jo nën β e tipit
        string by = "";
        if (acts is { Count: > 0 })
        {
            var (len, g, wu, wv) = Ring(ar, ar.Count > 12, 2 * d, col.C, pd.W[0], pd.P.S); double cu = Extent(ar, pd.W[0]), cv = Extent(ar, pd.W[0].Perp); bool round = ar.Count > 12; double ku = Footings.PunchK(cu, cv, round), kv = Footings.PunchK(cv, cu, round), least = beta, v0 = vEd, q = r.PunchMoment == 2 ? Math.Max(1, r.SpectrumQ) : 1;
            foreach (var x in acts) foreach (var (v, m) in x.States(q, cap)) if (v > 0.05 * v0 && len > 1 && Math.Max(least, 1 + Footings.Bent(m - g * (v / 1000), wu, wv, ku, kv) * len / (v * 1000)) is var b && b * v > beta * vEd) (vEd, beta, by) = (v, b, x.Combo);
        }
        // hapjet deri 6d nga kolona: pjesa e perimetrit ndërmjet tangjenteve nga qendra e saj nuk punon (EC2 6.4.2(3))
        if (HoleLoss(col, ar, d, dF, pd.P.S) is { Any: true } lose) { u1 *= 1 - lose.U1; var full = uAt; uAt = x => full(x) * (1 - lose.U1); u0 = Math.Max(0.25 * u0, u0 - lose.U0); }
        double k = Math.Min(2, 1 + Math.Sqrt(200 / d)), rho = Math.Min(0.02, Math.Sqrt(Math.Max(rx, 1e-6) * Math.Max(ry, 1e-6)));
        double vrdc = Math.Max(0.18 / Eurocode.GammaC * k * Math.Pow(100 * rho * fck, 1.0 / 3), 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(fck));
        double nu = 0.6 * (1 - fck / 250);
        var z = new PunchZone
        {
            Col = col, Type = node?.Type ?? type, Wall = node is not null, Under = under, VEd = vEd, Beta = beta, Combo = by, D = d, D0 = dF, U0 = u0, U1 = u1, Rho = rho, VRdc = vrdc,
            VRdMax = 0.4 * nu * r.Fcd, Sect = sect, Area = ar, KMax = r.PunchKMax,
        };
        if (!z.Need) return z;
        // kunjat: sasia në një perimetër dhe shtrirja deri te uout,ef
        double fyw = Math.Min(250 + 0.25 * d, r.Fyd);
        z.Sr = Math.Max(50, Num.Down(0.75 * d, 25));
        z.S0 = Math.Clamp(Num.Round(0.4 * d, 10), 0.3 * d, 0.5 * d);
        double asw = Math.Max(0, z.VEd1 - 0.75 * vrdc) * u1 * z.Sr / (1.5 * fyw);
        double uOut = beta * vEd * 1000 / (vrdc * d);
        double rOut = 0, step = 10;
        while (uAt(rOut) < uOut && rOut < 20 * d) rOut += step;
        double rLast = Math.Max(rOut - 1.5 * d, z.S0 + z.Sr);
        z.N = Math.Max(2, (int)Math.Ceiling((rLast - z.S0) / z.Sr - 1e-6) + 1);
        int faces = type == "e brendshme" ? 4 : type == "anësore" ? 3 : 2, diag = type == "e brendshme" ? 4 : type == "anësore" ? 2 : 1;
        int ix = type == "e brendshme" ? 0 : type == "anësore" ? 1 : 2;
        int nr = Math.Max(r.StudRailsMin[ix], (int)Math.Ceiling(u1 / (1.5 * d)));
        double dia = r.StudDia[^1];
        for (int it = 0; it < 40; it++)
        {
            int m = Math.Max(1, (int)Math.Ceiling((nr - diag) / (double)faces));
            nr = diag + faces * m;
            // kunja minimale (9.4.3(2)): Asw,min·1.5/(sr·st) ≥ 0.08√fck/fyk, st = hapi tangjencial te u1
            double amin = 0.08 * Math.Sqrt(fck) / fyk * z.Sr * Math.Min(1.5 * d, u1 / nr) / 1.5;
            var pick = r.StudDia.Select(x => (double)x).FirstOrDefault(x => nr * Urim.Area(x) >= asw && Urim.Area(x) >= amin);
            if (pick > 0) { dia = pick; break; }
            nr += faces;
        }
        z.Dia = dia;
        z.StudH = studH > 0 ? studH : Num.Down(pd.H - 2 * cover, 10);
        // shinat: pingul me faqet jo të lira (m në çdo faqe) dhe diagonale te qoshet ndërmjet dy faqeve jo të lira
        int mm = Math.Max(1, (nr - diag) / faces);
        var faceDirs = free.Where(x => !x.Free).Select(x => x.Dir).ToList();
        foreach (var fdir in faceDirs)
        {
            var t = fdir.Perp;
            double h0 = Half(fdir), lo = -Half(t * -1), hi = Half(t);
            for (int i = 0; i < mm; i++)
            {
                double o = lo + (hi - lo) * (i + 0.5) / mm;
                z.Rails.Add((col.C + fdir * h0 + t * o, fdir));
            }
        }
        for (int i = 0; i < faceDirs.Count; i++)
            for (int j = i + 1; j < faceDirs.Count; j++)
            {
                var a = faceDirs[i]; var b = faceDirs[j];
                if (Math.Abs(a.Dot(b)) > 0.1) continue;
                z.Rails.Add((col.C + a * Half(a) + b * Half(b), (a + b).Unit));
            }
        return z;
    }

    /// <summary>
    /// Paneli me skaj të lirë rreth mbështetjeve me drejtime të ndryshme (≥ 3, p.sh. shirit konsol përgjatë një trari me
    /// korda): qelizat ndahen sipas segmentit më të afërt të trarit/murit; çdo pjesë ka drejtimin pingul me segmentin
    /// (shufrat kryesore të konsolës) dhe paralel me të (shpërndarëset). Pjesët më të ngushta se 30 cm hiqen (i mbulon
    /// buza e panelit fqinj).
    /// </summary>
    static List<(PlanSheet.Panel, PlanSheet.PanelArea)>? SplitBand(PlanSheet.Panel pn, PlanSheet.PanelArea pa, List<IReadOnlyList<P2>> sup)
    {
        int nx = pa.Mask.GetLength(0), ny = pa.Mask.GetLength(1);
        double g = pa.G;
        (int I, int J) Idx(P2 c) => ((int)Math.Floor((c.X - pa.Origin.X) / g), (int)Math.Floor((c.Y - pa.Origin.Y) / g));
        bool In(int i, int j) => i >= 0 && j >= 0 && i < nx && j < ny && pa.Mask[i, j];
        var bb = Box.Empty; foreach (var c in pa.Cells) bb.Add(c);
        bb = bb.Inflate(300);
        var segs = new List<(P2 A, P2 B)>();
        foreach (var o in sup)
        {
            var ob = Geo.BoundsOf(o);
            if (!ob.Overlaps(bb)) continue;
            for (int e = 0; e < o.Count; e++) if ((o[(e + 1) % o.Count] - o[e]).Len >= 250) segs.Add((o[e], o[(e + 1) % o.Count]));
        }
        if (segs.Count == 0) return null;
        // qelizat e kufirit: mbi mbështetje ose të lira
        var near = new HashSet<int>(); int free = 0, edge = 0;
        foreach (var c in pa.Cells)
        {
            var (i, j) = Idx(c);
            if (In(i + 1, j) && In(i - 1, j) && In(i, j + 1) && In(i, j - 1)) continue;
            edge++;
            int best = -1; double bd = 160;
            for (int k = 0; k < segs.Count; k++) { double dd = Geo.DistToSeg(c, segs[k].A, segs[k].B); if (dd < bd) { bd = dd; best = k; } }
            if (best >= 0) near.Add(best);
            else if (Geo.DistToPoly(pn.S.Outer, c) < 160) free++;   // vetëm skaji i jashtëm i soletës (jo hapjet)
        }
        // shirit konsol: skaji i lirë i jashtëm ≥ 30% e kufirit
        if (free < 3 || free < 0.3 * edge || near.Count == 0) return null;
        double Ang(int k) { var v = segs[k].B - segs[k].A; double a = Math.Atan2(v.Y, v.X) * 180 / Math.PI; a %= 180; if (a < 0) a += 180; return a; }
        var angs = new List<double>();
        foreach (int k in near) { double a = Ang(k); if (!angs.Any(x => Math.Min(Math.Abs(x - a), 180 - Math.Abs(x - a)) < 3)) angs.Add(a); }
        if (angs.Count < 3) return null;
        // çdo qelizë te segmenti më i afërt (nga ata në kufi); pjesët: segmenti × zona e lidhur
        var nearL = near.ToList();
        var own = new Dictionary<(int, int), int>();
        foreach (var c in pa.Cells)
        {
            int best = nearL[0]; double bd = double.MaxValue;
            foreach (int k in nearL) { double dd = Geo.DistToSeg(c, segs[k].A, segs[k].B); if (dd < bd) { bd = dd; best = k; } }
            own[Idx(c)] = best;
        }
        var res = new List<(PlanSheet.Panel, PlanSheet.PanelArea)>();
        var seen = new HashSet<(int, int)>();
        foreach (var start in own.Keys)
        {
            if (!seen.Add(start)) continue;
            int k = own[start];
            var comp = new List<(int I, int J)> { start };
            var st = new Stack<(int, int)>(); st.Push(start);
            while (st.Count > 0)
            {
                var (i, j) = st.Pop();
                foreach (var nb in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) })
                    if (own.TryGetValue(nb, out int kk) && kk == k && seen.Add(nb)) { comp.Add(nb); st.Push(nb); }
            }
            var cells = comp.Select(c => new P2(pa.Origin.X + (c.I + 0.5) * g, pa.Origin.Y + (c.J + 0.5) * g)).ToList();
            var u = (segs[k].B - segs[k].A).Unit; var nrm = u.Perp;
            var proj = cells.Select(c => c.Dot(nrm)).ToList();
            if (proj.Max() - proj.Min() + g < 300 || comp.Count < 6) continue;
            var mask = new bool[nx, ny];
            foreach (var (i, j) in comp) mask[i, j] = true;
            var cen = new P2(cells.Average(c => c.X), cells.Average(c => c.Y));
            var pole = cells.OrderBy(c => (c - cen).Len).First();
            var area = new PlanSheet.PanelArea { Origin = pa.Origin, G = g, Mask = mask, Cells = cells };
            res.Add((new PlanSheet.Panel(pn.S, pole, pn.R, nrm, 0, 0, null), area));
        }
        return res.Count > 0 ? res : null;
    }

    /// <summary>
    /// Një rresht i rrjetës më i gjatë se shufra 12 m: skajet, këmbët, gjatësia pa këmbë dhe numri i rreshtit (bashkimet tek/çift).
    /// <paramref name="RateA"/>, <paramref name="RateB"/>: sa lëviz skaji nga një rresht te fqinji (skaj i pjerrët); 0 = skaj i drejtë.
    /// </summary>
    sealed record LongRow(double T, int Row, P2 A, P2 B, double LegA, double LegB, double L, SlabEnd KA, SlabEnd KB, bool Alone)
    {
        public double RateA { get; set; }
        public double RateB { get; set; }
    }

    /// <summary>Vijat e bashkimeve: fundi i copës së parë për rreshtat çift (0) dhe tek (1), nga skaji A; pastaj një bashkim çdo 12 m − l0.</summary>
    sealed record LapGrid(double A, double[] First);

    /// <summary>
    /// Copat e një rreshti mbi 12 m (rregulli i Urimit për pllakën e themelit): në mes shufra të plota nga tregu, prerja vetëm te e para
    /// dhe e fundit. Kthen numrin e copave dhe dy gjatësitë e skajeve me këmbët (Short ≤ Long): rreshtat çift nisin me të shkurtrën, tekët
    /// me të gjatën, kështu bashkimet fqinje janë ≥ 1.3·l0 larg dhe dalin vetëm dy gjatësi të prera. Zgjidhen ato me më pak firo;
    /// kur janë njësoj, Long është shufër e plotë 12 m dhe rreshti ka vetëm një shufër të prerë.
    /// </summary>
    internal static (int Np, double Short, double Long) RowEnds(double total, double lap, double maxL, double stock, double minP, double shift)
    {
        int np0 = Math.Max(2, (int)Math.Ceiling((total - lap) / (maxL - lap) - 1e-9));
        for (int np = np0; np <= np0 + 2; np++)
        {
            double sum = total + (np - 1) * lap - (np - 2) * maxL;   // e para + e fundit
            double lo = Num.Up(Math.Max(minP, sum - maxL), 50), hi = (sum - shift) / 2;
            (double W, double S)? best = null;
            for (double a = lo; a <= hi + 0.5; a += 50)
            {
                double w = EndWaste(a, sum - a, stock);
                if (best is null || w < best.Value.W - 0.5) best = (w, a);
            }
            if (best is { } q) return (np, q.S, sum - q.S);
        }
        double half = Num.Up((total + (np0 - 1) * lap - (np0 - 2) * maxL) / 2, 50);
        return (np0, half, half);
    }

    /// <summary>Firoja (mm) e dy copave të skajeve kur priten nga shufra e tregut: secila më vete, ose të dyja nga e njëjta shufër.</summary>
    static double EndWaste(double a, double b, double stock)
    {
        double One(double x) { double n = Math.Max(1, Math.Floor(stock / x + 1e-9)); return (stock - n * x) / n; }
        return a + b <= stock ? Math.Min(One(a) + One(b), stock - a - b) : One(a) + One(b);
    }

    /// <summary>
    /// Prerja e rreshtave mbi 12 m në copa me mbivendosje (<see cref="RowEnds"/>). Bashkimet i cakton rreshti më i gjatë; rreshtat te
    /// skaji i pjerrët përdorin të njëjtat vija, që shufrat e plota të mesit të mbeten në të njëjtin vend dhe të ndryshojë vetëm copa te
    /// skaji; kur skaji ndryshon pak nga pak, ajo copë ka gjatësi çdo 50 cm dhe pjesa tjetër hyn te mbivendosja: radieri trapez ka pak
    /// pozicione, jo një për çdo 5 cm. Rreshtat me gjatësi tjetër (dhëmbët, hapjet) marrin vijat e tyre kur kështu kanë më pak firo.
    /// </summary>
    static void CutRows(List<LongRow> rows, List<(int, SlabBar)> bars, P2 w, double sp, double lapU, double maxL, double stock, bool few = false)
    {
        const double Module = 500;
        double shift = Num.Up(1.3 * lapU, 50), minP = Math.Max(1500, lapU + shift), minS = lapU + 300, pitch = maxL - lapU;
        // sa lëviz çdo skaj nga rreshti fqinj (më i vogli nga të dy anët: një shkallë e konturit nuk është pjerrësi)
        foreach (var q in rows)
        {
            double ra = double.MaxValue, rb = double.MaxValue;
            foreach (int side in new[] { -1, 1 })
            {
                var near = rows.Where(x => Math.Abs(x.T - q.T - side * sp) < 0.3 * sp && Math.Min(x.B.Dot(w), q.B.Dot(w)) > Math.Max(x.A.Dot(w), q.A.Dot(w))).ToList();
                if (near.Count == 0) continue;
                ra = Math.Min(ra, near.Min(x => Math.Abs((x.A - q.A).Dot(w)))); rb = Math.Min(rb, near.Min(x => Math.Abs((x.B - q.B).Dot(w))));
            }
            // rrumbullakimi i gjatësisë e lëviz skajin deri 2.5 cm: jo pjerrësi; e butë = të paktën 4 shufra për çdo 50 cm
            q.RateA = ra == double.MaxValue ? 0 : ra; q.RateB = rb == double.MaxValue ? 0 : rb;
        }
        double Grid(double rate, double end, Func<LongRow, double> at)
        {
            if (few) return Module; if (rate * 8 > Module) return 50;
            // skaji i drejtë: shumica e rreshtave në të njëjtin vend
            return rows.Count(x => Math.Abs(at(x) - end) < 30) >= 0.5 * rows.Count(x => Math.Abs(at(x) - end) < 1500) ? 50 : Module;
        }
        // copa te skaji: në 5 cm, ose te skaji i pjerrët çdo 50 cm nga 2.5 m; mbi 11 m shufra e plotë (mbetja nën 1 m do të hidhej)
        double Piece(double l, double m) { double v = Num.Up(l - 0.5, m); return m <= 50 || l > maxL + 0.5 ? v : v > maxL - 2 * m ? maxL : Math.Max(v, 5 * m); }
        var grids = new List<LapGrid>();
        foreach (var q in rows.OrderByDescending(x => Math.Round(x.L)).ThenBy(x => x.T))
        {
            double a = q.A.Dot(w), la = Math.Abs(q.LegA), lb = Math.Abs(q.LegB); int par = q.Row % 2 != 0 ? 1 : 0;
            var own = RowEnds(q.L + la + lb, lapU, maxL, stock, minP, shift);
            double qa = q.Alone ? 50 : Grid(q.RateA, a, x => x.A.Dot(w)), qb = q.Alone ? 50 : Grid(q.RateB, a + q.L, x => x.B.Dot(w));
            // copat sipas vijave të g: (numri, fillimi, fundi) nga g.A; null kur nuk dalin me kaq copa ose del ndonjë mbi 12 m
            // d = zhvendosja e gjithë bashkimeve të rreshtit
            List<(int K, double S, double E)>? Cut(LapGrid g, int gi, int most, double min, double d = 0)
            {
                double first = g.First[par] + d;
                // rreshti fqinj (grupi tjetër) mbetet të paktën l0 larg
                if (d != 0) { double off = Math.Abs(first - g.First[1 - par]) % pitch; if (Math.Min(off, pitch - off) < lapU) return null; }
                double s0 = a - g.A, e1 = s0 + q.L;
                var js = new List<(double End, double Next, int K)>();
                for (int k = (int)Math.Floor((s0 - first) / pitch) - 1; ; k++)
                {
                    double e = first + k * pitch;
                    if (e - lapU > e1) break;
                    if (e - s0 + la >= min - 0.5 && e1 - (e - lapU) + lb >= min - 0.5 && e > s0 && e - lapU < e1) js.Add((e, e - lapU, 1000 * gi + k + 100));
                }
                if (js.Count + 1 > most || js.Count == 0) return null;
                var res = new List<(int, double, double)>();
                for (int i = 0; i <= js.Count; i++)
                {
                    double s = i == 0 ? s0 : js[i - 1].Next, e = i == js.Count ? e1 : js[i].End;
                    if (i == 0) e = s0 + Piece(e - s0 + la, qa) - la;
                    if (i == js.Count) s = e1 - (Piece(e1 - s + lb, qb) - lb);
                    if (e - s + (i == 0 ? la : 0) + (i == js.Count ? lb : 0) > maxL + 0.5) return null;
                    if (i > 0 && (s < res[^1].Item2 + 150 || e < res[^1].Item3 + 150)) return null;   // hapi 50 cm e nxori copën përtej fqinjës
                    res.Add((i == js.Count ? js[i - 1].K + 1 : js[i].K, s, e));
                }
                return res;
            }
            double Waste(List<(int K, double S, double E)> l) => EndWaste(l[0].E - l[0].S + la, l[^1].E - l[^1].S + lb, stock);
            List<(int K, double S, double E)>? pcs = null; double org = 0;
            // te skaji i pjerrët lejohet edhe një copë më shumë ose më e shkurtër, ose pak zhvendosje, që bashkimet të mbeten në të njëjtat vija
            bool slant = q.RateA > 26 || q.RateB > 26 || qa > 50 || qb > 50;
            if (!q.Alone)
                foreach (var (more, min, d) in slant ? new[] { (0, minP, 0.0), (0, minS, 0), (0, minS, 350), (0, minS, -350), (1, minP, 0), (1, minS, 0), (1, minS, 350), (1, minS, -350), (1, minS, 700), (1, minS, -700) } : new[] { (0, minP, 0.0) })
                    for (int gi = 0; gi < grids.Count && pcs is null; gi++)
                    {
                        pcs = Cut(grids[gi], gi, own.Np + more, min, d); org = grids[gi].A;
                        if (pcs is not null && !slant && Waste(pcs) > EndWaste(own.Short, own.Long, stock) + 300) pcs = null;
                    }
            if (pcs is null)
            {
                grids.Add(new LapGrid(a, new[] { own.Short - la, own.Long - la })); org = a;
                pcs = Cut(grids[^1], grids.Count - 1, own.Np, Math.Min(minS, own.Short));
                if (pcs is null)
                {
                    // copat pikërisht sipas ndarjes së vet, pa hapin 50 cm
                    pcs = new(); double s = 0;
                    for (int k = 0; k < own.Np; k++)
                    {
                        double e = k == own.Np - 1 ? q.L : grids[^1].First[par] + k * pitch;
                        pcs.Add((1000 * (grids.Count - 1) + k + 100, s, e)); s = e - lapU;
                    }
                }
            }
            for (int i = 0; i < pcs.Count; i++)
            {
                var (k, s0, e0) = pcs[i]; bool f = i == 0, z = i == pcs.Count - 1;
                double lk = Num.Round(e0 - s0, 50) + (f ? la : 0) + (z ? lb : 0);
                bars.Add((k, new SlabBar(q.T, q.A + w * (s0 - (a - org)), q.A + w * (e0 - (a - org)), f ? q.LegA : 0, z ? q.LegB : 0, lk,
                                         f ? q.KA : SlabEnd.Free, z ? q.KB : SlabEnd.Free, true)));
            }
        }
    }

    /// <summary>
    /// Shufrat e njëpasnjëshme me të njëjtën formë bëhen një pozicion; kur gjatësia ndryshon pak nga pak (forma organike)
    /// shumë pozicione të vogla bashkohen në një me L=var.
    /// </summary>
    static void Group(SlabFloorDesign fd, List<(int Piece, SlabBar B)> bars, SlabLayer layer, string role, P2 w, double dia, double sp, int panel)
    {
        double off = role is SlabSet.Extra or SlabSet.Band ? 0.35 : 0.3;     // dy shtesa në të tretat e hapit të rrjetës (SlabExtras) alternojnë ±1/3 e hapit mesatar: mbeten një pozicion
        foreach (var pg in bars.GroupBy(b => b.Piece))
        {
            // ndjekja e rreshtave: shufra vazhdon pozicionin e hapur kur është një hap më tej, me të njëjtën formë dhe
            // pothuajse në të njëjtin vend përgjatë
            var sets = new List<SlabSet>();
            foreach (var row in pg.Select(x => x.B).GroupBy(b => Math.Round(b.T, 1)).OrderBy(g => g.Key))
                foreach (var b in row.OrderBy(b => b.S.Dot(w)))
                {
                    SlabSet? hit = null;
                    // 1) e njëjta formë (ose ndryshim vetëm mbi mbështetje) një ose dy hapa më parë; 2) skaj i pjerrët: L=var
                    foreach (var (step, grad) in new[] { (1, false), (2, false), (1, true), (2, true) })
                    {
                        foreach (var st in sets)
                        {
                            var last = st.Bars[^1];
                            // hapi 2s: rreshtat tek me bashkimin e zhvendosur (> 12 m), që alternojnë
                            if (st.Count > 1 && Math.Abs(st.S - step * sp) > 1) continue;
                            if (Math.Abs(b.T - last.T - step * sp) >= sp * off || last.LegS != b.LegS || last.LegE != b.LegE) continue;
                            if (grad && (step == 2) != b.Split) continue;
                            bool ok = !grad
                                ? Math.Abs(last.Length - b.Length) < 1 && Math.Abs((b.S - last.S).Dot(w)) < 400 || Fits(st.Bars[0], b, w)
                                : Gradual(last, b, w) && (st.Count == 1 || st.Var);
                            if (ok) { hit = st; break; }
                        }
                        if (hit is not null) { if (hit.Count == 1) hit.S = step * sp; break; }
                    }
                    if (hit is null) { hit = new SlabSet { Layer = layer, Role = role, W = w, Dia = dia, S = sp, Panel = panel }; sets.Add(hit); }
                    hit.Bars.Add(b);
                }
            foreach (var st in sets) Even(st, w, fd.Fl, fd.Panels.ElementAtOrDefault(st.Panel)?.P.S);
            // bashkimi i pozicioneve të vogla (≤ 3 shufra) të njëpasnjëshme, me të njëjtat këmbë dhe në të njëjtin vend: L=var
            sets = sets.OrderBy(x => x.Bars[0].T).ThenBy(x => x.Bars[0].S.Dot(w)).ToList();
            var outSets = new List<SlabSet>();
            var used = new bool[sets.Count];
            for (int i = 0; i < sets.Count; i++)
            {
                if (used[i]) continue;
                used[i] = true;
                var chain = new List<SlabSet> { sets[i] };
                while (chain[^1].Count <= 3)
                {
                    var tail = chain[^1];
                    int nx = -1;
                    for (int k = 0; k < sets.Count; k++)
                    {
                        if (used[k] || sets[k].Count > 3 || sets[k].LegS != tail.LegS || sets[k].LegE != tail.LegE) continue;
                        var a = tail.Bars[^1]; var b = sets[k].Bars[0];
                        if (Math.Abs(b.T - a.T - sp) < sp * 0.3 && Math.Abs((b.S - a.S).Dot(w)) < 1500 && Math.Abs((b.E - a.E).Dot(w)) < 1500) { nx = k; break; }
                    }
                    if (nx < 0) break;
                    used[nx] = true; chain.Add(sets[nx]);
                }
                if (chain.Count >= 3 && chain[0].Count <= 3)
                {
                    var m = new SlabSet { Layer = layer, Role = role, W = w, Dia = dia, S = sp, Panel = panel };
                    foreach (var c in chain) m.Bars.AddRange(c.Bars);
                    outSets.Add(m);
                }
                else
                {
                    // zinxhiri i shkurtër: secili mbetet më vete
                    outSets.AddRange(chain);
                }
            }
            Absorb(outSets, w, sp, fd.Fl);
            fd.Sets.AddRange(outSets);
        }
    }

    /// <summary>
    /// Pozicionet e vogla (≤ 2 shufra) ngjitur me një pozicion tjetër me të njëjtat këmbë, një hap larg dhe që mbivendosen
    /// përgjatë: hyjnë në të (L=var), që plani dhe tabela të mos mbushen me copa të veçuara. Shufra shumë më e gjatë ose më e
    /// shkurtër (brezi pranë hapjes, 6.90 m pranë 1.05 m) mbetet pozicion më vete: "L=var 105–690" nuk tregon ku shkon cila.
    /// </summary>
    static void Absorb(List<SlabSet> sets, P2 w, double sp, PlanSheet.Floor fl)
    {
        // pika brenda betonit të katit, jo brenda një hapjeje
        bool In(P2 q) => fl.Slabs.Any(x => Geo.Inside(x.Outer, q) && !x.Holes.Any(h => Geo.Inside(h, q))) || fl.Beams.Any(x => Geo.Inside(x.Poly, q)) || fl.Cuts.Any(x => Geo.Inside(x.Poly, q));
        // skaji i ri dhe gjithë rruga nga skaji i vjetër deri tek ai (një kanal i vogël mund të jetë në mes)
        bool Along(P2 a, P2 b) { int k = (int)Math.Ceiling((b - a).Len / 50); for (int i = 1; i <= k; i++) if (!In(a + (b - a) * ((double)i / k))) return false; return true; }
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var sm in sets.Where(x => x.Count <= 2).OrderBy(x => x.Count).ToList())
            {
                SlabSet? best = null; double bestOv = 0;
                foreach (var c in sets)
                {
                    if (c == sm || c.LegS != sm.LegS || c.LegE != sm.LegE || Math.Abs(c.S - sp) > 1 && c.Count > 1) continue;
                    var near = new[] { (A: c.Bars[0], B: sm.Bars[^1]), (A: sm.Bars[0], B: c.Bars[^1]) }
                        .Where(x => Math.Abs(x.A.T - x.B.T - sp) < 0.3 * sp).ToList();
                    if (near.Count == 0) continue;
                    var (p, q) = near[0];
                    double p0 = Math.Min(p.S.Dot(w), p.E.Dot(w)), p1 = Math.Max(p.S.Dot(w), p.E.Dot(w));
                    double q0 = Math.Min(q.S.Dot(w), q.E.Dot(w)), q1 = Math.Max(q.S.Dot(w), q.E.Dot(w));
                    double ov = (Math.Min(p1, q1) - Math.Max(p0, q0)) / Math.Max(1, Math.Min(p1 - p0, q1 - q0));
                    if (Math.Abs(p1 - p0 - q1 + q0) > 3000 && Math.Min(p1 - p0, q1 - q0) < 0.25 * Math.Max(p1 - p0, q1 - q0)) continue;
                    if (ov > 0.3 && ov > bestOv && !p.Split && !q.Split) { bestOv = ov; best = c; }
                }
                if (best is null) continue;
                var all = best.Bars.Concat(sm.Bars).OrderBy(b => b.T).ToList();
                best.Bars.Clear(); best.Bars.AddRange(all);
                best.S = sp;
                sets.Remove(sm);
                changed = true;
                break;
            }
        }
        // shufra e parë/e fundit e një rreshti që ndalet te faqja e kolonës (në vend të trarit) merr formën e fqinjëve:
        // kalon pranë kolonës si të tjerat (praktika), që pozicioni të mos copëtohet në shufra të vetme
        changed = true;
        while (changed)
        {
            changed = false;
            foreach (var sm in sets.Where(x => x.Count <= 2 && !x.Bars.Any(b => b.Split)).ToList())
            {
                foreach (var c in sets)
                {
                    if (c == sm || c.Count < 3 || c.Bars.Any(b => b.Split) || Math.Abs(c.S - sp) > 1) continue;
                    SlabBar? q = null;
                    if (Math.Abs(c.Bars[0].T - sm.Bars[^1].T - sp) < 0.3 * sp) q = c.Bars[0];
                    else if (Math.Abs(sm.Bars[0].T - c.Bars[^1].T - sp) < 0.3 * sp) q = c.Bars[^1];
                    if (q is null || !sm.Bars.All(b => Conforms(b, q, w))) continue;
                    var n = w.Perp;
                    // forma e fqinjit që këtu bie brenda hapjes (shkalla pranë kolonës) nuk merret: shufra mban skajin e vet me këmbë
                    if (In(q.S) && In(q.E) && sm.Bars.Any(b => !Along(b.S, q.S + n * (b.T - q.T)) || !Along(b.E, q.E + n * (b.T - q.T)))) continue;
                    foreach (var b in sm.Bars)
                        c.Bars.Add(q with { T = b.T, S = q.S + n * (b.T - q.T), E = q.E + n * (b.T - q.T) });
                    c.Bars.Sort((x, y) => x.T.CompareTo(y.T));
                    sets.Remove(sm);
                    changed = true;
                    break;
                }
                if (changed) break;
            }
        }
    }

    /// <summary>
    /// A mund shufra b të marrë formën e fqinjës q: mbivendosen ≥ 60% dhe skajet ndryshojnë vetëm aty ku b ndalet mbi
    /// mbështetje (faqja e kolonës/trarit, ≤ 50 cm), kurrë te një hapje ose skaj i lirë.
    /// </summary>
    static bool Conforms(SlabBar b, SlabBar q, P2 w)
    {
        bool fb = b.S.Dot(w) <= b.E.Dot(w), fq = q.S.Dot(w) <= q.E.Dot(w);
        double b0 = Math.Min(b.S.Dot(w), b.E.Dot(w)), b1 = Math.Max(b.S.Dot(w), b.E.Dot(w));
        double q0 = Math.Min(q.S.Dot(w), q.E.Dot(w)), q1 = Math.Max(q.S.Dot(w), q.E.Dot(w));
        var (bk0, bk1) = fb ? (b.KS, b.KE) : (b.KE, b.KS);
        var (qk0, qk1) = fq ? (q.KS, q.KE) : (q.KE, q.KS);
        double ov = Math.Min(b1, q1) - Math.Max(b0, q0);
        if (ov < 0.6 * Math.Min(b1 - b0, q1 - q0)) return false;
        bool End(double d, SlabEnd kb, SlabEnd kq) => Math.Abs(d) < 50 && (kb == kq || Sup(kb) && Sup(kq)) || Math.Abs(d) <= 500 && Sup(kb) && Sup(kq);
        return End(q0 - b0, bk0, qk0) && End(q1 - b1, bk1, qk1);
    }

    static bool Sup(SlabEnd k) => k is SlabEnd.Edge or SlabEnd.Cont;

    /// <summary>
    /// Skaj i pjerrët ose i lakuar (forma organike): shufra fqinje mbulon ≥ 60% të së shkurtrës dhe gjatësia ndryshon
    /// ≤ 25 cm nga rreshti në rresht → i njëjti pozicion me L=var.
    /// </summary>
    static bool Gradual(SlabBar a, SlabBar b, P2 w)
    {
        // skaji mbi mbështetje / i lirë / te hapja: këmbët e njëjta (kontrolluar më lart) mjaftojnë; hapja jo me të tjerat
        if ((a.KS == SlabEnd.Hole) != (b.KS == SlabEnd.Hole) || (a.KE == SlabEnd.Hole) != (b.KE == SlabEnd.Hole)) return false;
        double a0 = Math.Min(a.S.Dot(w), a.E.Dot(w)), a1 = Math.Max(a.S.Dot(w), a.E.Dot(w));
        double b0 = Math.Min(b.S.Dot(w), b.E.Dot(w)), b1 = Math.Max(b.S.Dot(w), b.E.Dot(w));
        double ov = Math.Min(a1, b1) - Math.Max(a0, b0);
        if (ov < 0.6 * Math.Min(a1 - a0, b1 - b0)) return false;
        // ndryshim i vogël, ose njëri skaj në vend (pyka: skaji tjetër te trari i pjerrët / skaji i lakuar)
        double ds = Math.Abs((b.S - a.S).Dot(w)), de = Math.Abs((b.E - a.E).Dot(w));
        return Math.Abs(a.Length - b.Length) <= 250 || Math.Min(ds, de) <= 60 && Math.Abs(a.Length - b.Length) <= 0.6 * Math.Max(a.Length, b.Length);
    }

    /// <summary>
    /// Shufra që ndryshon nga e para e pozicionit vetëm te skajet mbi mbështetje (≤ 35 cm, p.sh. ndesh kolonën në vend të
    /// trarit): i takon të njëjtit pozicion; gjatësia barazohet me Even.
    /// </summary>
    static bool Fits(SlabBar a, SlabBar b, P2 w)
    {
        double ds = (b.S - a.S).Dot(w), de = (b.E - a.E).Dot(w);
        bool okS = Math.Abs(ds) <= 5 || Sup(a.KS) && Sup(b.KS) && Math.Abs(ds) <= 350;
        bool okE = Math.Abs(de) <= 5 || Sup(a.KE) && Sup(b.KE) && Math.Abs(de) <= 350;
        return okS && okE && (Math.Abs(ds) > 5 || Math.Abs(de) > 5);
    }

    /// <summary>Shufrat e një pozicioni me skaje mbi mbështetje: zgjaten te skaji më i largët, me të njëjtën gjatësi.</summary>
    static void Even(SlabSet st, P2 w, PlanSheet.Floor fl, PlanSheet.SlabEl? own)
    {
        if (!st.Var || st.Count < 2) return;
        if (!st.Bars.All(b => Fits(st.Bars[0], b, w) || Math.Abs(b.Length - st.Bars[0].Length) < 1 && Math.Abs((b.S - st.Bars[0].S).Dot(w)) <= 5)) return;
        double s0 = st.Bars.Min(b => b.S.Dot(w)), e0 = st.Bars.Max(b => b.E.Dot(w)), s1 = st.Bars.Max(b => b.S.Dot(w)), e1 = st.Bars.Min(b => b.E.Dot(w));
        // skaji më i largët mund të bjerë jashtë betonit te shufrat e tjera (kolona më e gjerë se trari, mbështetja me kënd): deri 10 cm merret skaji i brendshëm, më shumë mbeten gjatësi të ndryshme
        bool In(P2 q) => own is not null && Geo.Inside(own.Outer, q) && !own.Holes.Any(h => Geo.Inside(h, q) || Geo.DistToPoly(h, q) < 15) || fl.Beams.Any(x => Geo.Inside(x.Poly, q)) || fl.Cuts.Any(x => Geo.Inside(x.Poly, q)) || st.Layer == SlabLayer.Top && st.Bars.Any(b => b.KS == SlabEnd.Cont || b.KE == SlabEnd.Cont) && fl.Slabs.Any(x => PlanSheet.IsJoist(x.Kind) && Geo.Inside(x.Outer, q) && !x.Holes.Any(h => Geo.Inside(h, q) || Geo.DistToPoly(h, q) < 15));
        bool Along(P2 a, P2 b) { int k = (int)Math.Ceiling((b - a).Len / 50); for (int i = 1; i < k; i++) if (!In(a + (b - a) * ((double)i / k))) return false; return In(b); }
        if (st.Bars.Any(b => Sup(b.KS) && !Along(b.S, b.S - w * (b.S.Dot(w) - s0)))) { if (s1 - s0 > 100) return; s0 = s1; }
        if (st.Bars.Any(b => Sup(b.KE) && !Along(b.E, b.E + w * (e0 - b.E.Dot(w))))) { if (e0 - e1 > 100) return; e0 = e1; }
        var nb = st.Bars.Select(b =>
        {
            double ext = (Sup(b.KS) ? b.S.Dot(w) - s0 : 0) + (Sup(b.KE) ? e0 - b.E.Dot(w) : 0);
            var S = Sup(b.KS) ? b.S - w * (b.S.Dot(w) - s0) : b.S;
            var E = Sup(b.KE) ? b.E + w * (e0 - b.E.Dot(w)) : b.E;
            return b with { S = S, E = E, Length = b.Length + (ext >= 0 ? Num.Up(ext, 50) : -Num.Down(-ext, 50)) };
        }).ToList();
        double L = nb.Max(b => b.Length);
        st.Bars.Clear();
        st.Bars.AddRange(nb.Select(b => b with { Length = L }));
    }

    /// <summary>Ø dhe hapi me sipërfaqen më të vogël ≥ As (mm²/m); barazim → hap më i madh.</summary>
    public static (double D, double S) Pick(double asReq, double[] dias, int[] spacings)
    {
        (double D, double S) best = (dias[^1], spacings.Min());
        double bestA = double.MaxValue;
        foreach (var d in dias)
            foreach (var s in spacings.OrderByDescending(x => x))
            {
                double a = Urim.Area(d) * 1000 / s;
                if (a + 1e-6 < asReq) continue;
                // hapat e vegjël kushtojnë punë: ×1.05 (15), ×1.09 (12.5), ×1.15 (10)
                double score = a * (1 + 0.15 * (200.0 / s - 1));
                if (score < bestA - 1 || Math.Abs(score - bestA) <= 1 && s > best.S) { bestA = score; best = (d, s); }
            }
        return best;
    }

    /// <summary>Tabela e hekurit (BarSchedule) për pozicionet e dhëna, me numrat Nr të caktuar më parë.</summary>
    public static BarSchedule Schedule(IEnumerable<SlabSet> sets, int elements)
    {
        var sch = new BarSchedule();
        foreach (var g in sets.GroupBy(s => s.Nr).OrderBy(g => g.Key))
        {
            var f = g.First();
            int per = g.Sum(s => s.Count);
            double len = f.Var ? g.Sum(s => s.Bars.Sum(b => b.Length)) / per : f.Length;
            string note = f.Var ? $"L var. {Num.Cm(g.Min(s => s.LMin))}–{Num.Cm(g.Max(s => s.LMax))}" : f.Role == SlabSet.Extra ? "shtesë" : f.Role == SlabSet.Trim ? "rreth hapjes"
                        : f.Role == SlabSet.Band ? "brez" : f.Role == SlabSet.Integrity ? "integritet" : f.Role == SlabSet.Drop ? "pllakë trashësimi" : "";
            sch.Rows.Add(new BarRow(g.Key, f.Dia, f.Shape, BarRole.Long, Math.Round(len), per, elements, f.Sketch()) { Note = note });
        }
        sch.Summarize();
        return sch;
    }
}
