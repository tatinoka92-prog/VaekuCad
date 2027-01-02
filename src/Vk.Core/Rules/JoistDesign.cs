using Vk.Core.Analysis;
using System.Text.RegularExpressions;
using Vk.Core.Checks;
using Vk.Core.Drawing;

namespace Vk.Core.Rules;

public enum JoistEnd { Edge, Cont, Free }

/// <summary>Brinja e panelit në një drejtim: drita, skajet, momentet, prerja dhe hekurat për brinjë.</summary>
public sealed class JoistDir
{
    public P2 W { get; init; }
    /// <summary>Drita ndërmjet faqeve të mbështetjeve dhe drita pingul (gjerësia e panelit), mm.</summary>
    public double Ln { get; init; }
    public double Across { get; init; }
    /// <summary>Hapësira e llogaritjes l = ln + h (EC2 5.3.2.2), mm.</summary>
    public double L { get; set; }
    public JoistEnd[] Ends { get; } = new JoistEnd[2];
    /// <summary>Gjerësia dhe lartësia e mbështetjes (trau; 0 = mur), panelet fqinj dhe drita e tyre.</summary>
    /// <summary>Faqet e mbështetjeve të brinjës përfaqësuese (më e gjata te panelet jo-drejtkëndëshe).</summary>
    public P2[] Face { get; } = new P2[2];
    /// <summary>Drejtimi i parë (X në tekste) ose i dyti (Y).</summary>
    public bool First { get; internal set; } = true;
    /// <summary>Te të kryqëzuarat: shtresa e dytë (shufrat mbi ato të drejtimit të parë).</summary>
    public bool Second { get; init; }
    /// <summary>Konsola e një cepi të panelit (<see cref="JoistPanel.Zones"/>), jo brinja përfaqësuese.</summary>
    public bool Zone { get; init; }
    /// <summary>Brinjët e konsolës së cepit: maja dhe vendi ku mbahen.</summary>
    public List<(P2 Tip, P2 Root)> ZoneRibs { get; } = new();
    public double[] T { get; } = new double[2];
    public double[] Hs { get; } = new double[2];
    public int[] Nb { get; } = { -1, -1 };
    public double[] LnNb { get; } = new double[2];
    /// <summary>Kur fqinji është konsol: sa gjatësi të tij mban kjo brinjë (ballkoni i kryqëzuar mbahet nga ana e shkurtër).</summary>
    public double[] LcNb { get; } = new double[2];
    public int Ribs { get; set; }
    public double Share { get; set; } = 1;
    /// <summary>Ngarkesa për brinjë (kN/m), momentet (kNm) dhe prerjet në faqe (kN).</summary>
    public double Q { get; set; }
    public double MSpan { get; set; }
    public double[] MSup { get; } = new double[2];
    /// <summary>Momentet nga MIDAS për një brinjë (kNm): hapësira dhe dy mbështetjet; null = nuk ka.</summary>
    public (double Span, double A, double B)? Fe { get; set; }
    public double[] V { get; } = new double[2];
    public double D { get; set; }
    public double DTop { get; set; }
    public double AsBot { get; set; }
    public double[] AsTop { get; } = new double[2];
    /// <summary>Poz. 1 (baza e travetës, nga prodhuesi; 0 kur brinja derdhet në vend) dhe Poz. 2 (shtesa poshtë; 0 = s'duhet).</summary>
    public int NBase { get; set; }
    public int DiaBase { get; set; }
    public int NBot { get; set; }
    public int DiaBot { get; set; }
    public (int N, int D)[] Top { get; } = new (int, int)[2];
    public int TieDia { get; set; } = 12;
    /// <summary>Brezi i plotë te çdo skaj (mm nga faqja), VRd,c e brinjës dhe e brezit të plotë (kN).</summary>
    public double[] Band { get; } = new double[2];
    public double[] VRdc { get; } = new double[2];
    public double[] VRdcFull { get; } = new double[2];
    public double LdLim { get; set; }
    public double LdAct { get; set; }
    public int DistRibs { get; set; }
    /// <summary>
    /// Stafat e brinjës së derdhur: Ø (0 = pa stafa, traveta me tralicë), hapi në hapësirë, hapi dhe gjatësia e zonës së dendur te çdo
    /// mbështetje (mm; 0 = e njëjta si në hapësirë) dhe VRd,s atje (kN, cotθ = 1).
    /// </summary>
    public int StDia { get; set; }
    public double StS { get; set; }
    public double[] StEnd { get; } = new double[2];
    public double[] StLen { get; } = new double[2];
    public double[] VRds { get; } = new double[2];
    /// <summary>Pas mbështetjes k paneli fqinj është konsol: shufrat sipër shkojnë deri në majën e tij.</summary>
    public bool[] NbTip { get; } = new bool[2];
    /// <summary>Pas mbështetjes k është një ballkon i plotë në konsol, në të njëjtën kuotë: momenti i tij te trau (kNm/m; 0 = jo). Hekurin sipër e sjell vetë ballkoni.</summary>
    public double[] Hog { get; } = new double[2];
    /// <summary>Konsol: një skaj i lirë dhe tjetri i mbështetur; −1 = jo.</summary>
    public int Tip => Ends[0] == JoistEnd.Free && Ends[1] != JoistEnd.Free ? 0 : Ends[1] == JoistEnd.Free && Ends[0] != JoistEnd.Free ? 1 : -1;
    /// <summary>Qendrat e stafave nga faqja e majtë e mbështetjes (mm).</summary>
    public List<double> StX { get; } = new();
    public string StText => StDia == 0 ? "–" : StLen.Any(l => l > 0) ? $"Ø{StDia}/{Num.Cm5(StEnd.Where((_, k) => StLen[k] > 0).Min())}/{Num.Cm5(StS)}" : $"Ø{StDia}/{Num.Cm5(StS)}";
    /// <summary>Prerja që mban brinja te mbështetja k (kN).</summary>
    public double VRd(int k) => Band[k] > 0 ? VRdcFull[k] : Math.Max(VRdc[k], StDia > 0 && StLen[k] > 0 ? VRds[k] : 0);
    public string EndName(int k) => Ends[k] switch { JoistEnd.Cont => "vazhd.", JoistEnd.Free => "i lirë", _ => "skaj" };
    public string TopText(int k) => Top[k].N > 0 ? $"{Top[k].N}Ø{Top[k].D}" : "–";
    public double AsBotProv => NBase * Urim.Area(DiaBase) + NBot * Urim.Area(DiaBot);
    public string BotText => (NBase > 0 ? $"{NBase}Ø{DiaBase}" : "") + (NBot > 0 ? (NBase > 0 ? " + " : "") + $"{NBot}Ø{DiaBot}" : "");
    /// <summary>Ø më i madh poshtë (për d dhe shtresën e dytë te të kryqëzuarat).</summary>
    public int DiaMax => Math.Max(NBase > 0 ? DiaBase : 0, NBot > 0 ? DiaBot : 0);
    public double AsTopProv(int k) => Top[k].N * Urim.Area(Top[k].D);
}

public sealed class JoistPanel
{
    public int Index { get; internal set; }
    public PlanSheet.SlabEl S { get; init; } = null!;
    /// <summary>Numri i panelit brenda soletës ("" kur soleta ka vetëm një panel): trarët e ndajnë një soletë në disa panele.</summary>
    public string Part { get; set; } = "";
    /// <summary>Çelësi i ndryshimeve me dorë dhe shenja në fletë: soleta, ose soleta|numri i panelit.</summary>
    public string Key => Part.Length == 0 ? S.Id : S.Id + "|" + Part;
    /// <summary>I njëjti panel te katet që ndajnë fletën (KATI 1 dhe KATI 2 ÷ 3): ndryshimi me dorë shkon edhe atje.</summary>
    public List<string> Twins { get; } = new();
    public Box Box { get; init; }
    /// <summary>Panel që nuk është drejtkëndësh sipas akseve: zona e tij; brinjët kanë gjatësi të ndryshme dhe armohen si më e gjata.</summary>
    public PlanSheet.PanelArea? Area { get; init; }
    /// <summary>Mesi (poli te panelet jo-drejtkëndëshe) dhe pjesa e kutisë që zë paneli.</summary>
    public P2 C { get; init; }
    public double Part01 { get; init; } = 1;
    public bool Contains(P2 q) => Area is null ? Box.Inflate(5).Contains(q) : Area.Contains(q);
    public bool Cross { get; internal set; }
    public double I { get; init; }
    public double Bw { get; init; }
    public double H { get; init; }
    public double Top { get; init; }
    public double Hb => H - Top;
    /// <summary>Rregullat e kësaj solete (ato të përgjithshmet, me travetat e zgjedhura në plan).</summary>
    public Urim R { get; init; } = Urim.Default;
    /// <summary>Lloji i travetave: panelet me të njëjtin lloj ndajnë prerjen tip.</summary>
    public string Spec => $"{Bw:0}/{I - Bw:0}/{Top:0}/{H:0}/{(R.JoistBrick ? "tullë" : "EPS")}/{(R.JoistPrecast ? "tralicë" : "derdhur")}/{(Cross ? "K" : "N")}";
    public double G1 { get; set; }
    public double PEd { get; set; }
    /// <summary>Plani dhe qelizat e panelit, për ngarkesat e vizatuara mbi të.</summary>
    internal PlanSheet.Floor? Fl { get; init; }
    internal PlanSheet.PanelArea? Cells { get; init; }
    /// <summary>Kolonat dhe muret (parapeti) që nisen mbi panel, si pika ngarkese.</summary>
    internal List<SlabFeet.Foot> Feet { get; } = new();
    public AreaLoad Load { get; set; }
    public List<JoistDir> Dirs { get; } = new();
    /// <summary>Konsolat e cepave: pjesët ku asnjë brinjë nuk mbështetet në të dy skajet.</summary>
    public List<JoistDir> Zones { get; } = new();
    /// <summary>Një pjesë e panelit nuk mbahet në asnjë drejtim.</summary>
    public bool Loose { get; set; }
    /// <summary>Hapjet e vogla (kanalet) te brinjët në një drejtim: brinjët tërthore në buzë të tyre dhe brinjët e dyfishta anash.</summary>
    internal List<JoistTrim> Trims { get; } = new();
    internal IEnumerable<JoistHead> Heads => Trims.SelectMany(t => t.Heads);
    /// <summary>Fushë drejtkëndëshe me një hapje të vogël brenda: brinjët shpërndarëse shkojnë në të gjithë gjerësinë.</summary>
    public bool Whole { get; init; }
    /// <summary>Të gjitha brinjët e panelit jo-drejtkëndësh, sipas drejtimeve të <see cref="Dirs"/>.</summary>
    internal List<List<RibLine>> Lines { get; } = new();
    public string Type { get; set; } = "";
    public int MeshDia { get; set; } = 8;
    public double MeshS { get; set; } = 200;
    public bool Manual { get; set; }
    public List<CheckLine> Checks { get; } = new();
    public List<string> Warnings { get; } = new();
    public bool Fail => Checks.Any(c => !c.Ok);
    public string Sig { get; set; } = "";
}

/// <summary>Tipi i brinjëve: panelet me të njëjtën dritë, skaje dhe hekura (njëri përfaqëson të gjithë).</summary>
public sealed class JoistType
{
    public string Mark { get; init; } = "";
    public List<JoistPanel> Panels { get; } = new();
    public JoistPanel Rep => Panels[0];
}

public sealed class JoistFloor
{
    public PlanSheet.Floor Fl { get; init; } = null!;
    public string Name { get; init; } = "";
    public int Same { get; init; } = 1;
    public List<JoistPanel> Panels { get; } = new();
    public List<JoistType> Types { get; } = new();
    public List<PitBar> Bars { get; } = new();
    public double Weight => Bars.Sum(b => b.Weight) * Same;
    public bool Fail => Panels.Any(x => x.Fail);
}

/// <summary>
/// Soletat me traveta (docs/TRAVETAT_MODELET.md, R-TR1…R-TR13; EC2, NTC 2018 §4.1.9):
/// - panelet me traveta të planit K-SP (drejtkëndëshe ndërmjet trarëve/mureve); njëdrejtimëshe sipas dritës së shkurtër, e kryqëzuar në X dhe Y
///   (ngarkesa ndahet me Marcus: kx·qx·lx⁴ = ky·qy·ly⁴, k = 5/2/1 për skajet skaj–skaj / skaj–vazhd. / vazhd.–vazhd.);
/// - brinja si tra T me b = i: M+ = q·l²/8, /11, /16; M− = q·lm²/9 (mbështetja e parë e brendshme), /11, skaji max(0.25·M+, q·l²/24);
/// - poshtë 2Ø për brinjë (≥ As,min), sipër 1–2Ø në shtresë, lidhëse poshtë 1Ø12 nëpër mbështetjen e vazhduar (≥ 0.25·As,hap);
/// - prerja pa stafa (6.2.2): kur VEd > VRd,c → brez i plotë (b = i) deri ku V ≤ VRd,c, rrumbullakuar në 25 cm; l/d (7.16) me Ac mbi hekurin × 0.8;
/// - brinjë shpërndarëse (2Ø12 + 1Ø12) për l > 4.5 m (1) dhe > 6.5 m (2); rrjeta e shtresës Ø6/20 ose Ø8/20 (sizmike).
/// </summary>
public static partial class JoistDesign
{
    public const string Kind = "traveta";
    static readonly Regex HbS = new(@"(\d{2})\s*\+\s*(\d{1,2})\b");
    static readonly int[] Dias = { 10, 12, 14, 16 };

    /// <summary>Soletë me traveta (njëdrejtimëshe ose e kryqëzuar) nga emri i tipit.</summary>
    public static bool IsJoistSlab(Element e) => e.Cat == Cat.Slab && PlanSheet.IsJoist(PlanSheet.KindOf(e));

    /// <summary>Numri i brinjëve shpërndarëse (R-TR9): 0 për l ≤ 4.5 m, 1 për ≤ 6.5 m, 2 më tej.</summary>
    public static int DistRibs(double ln) => ln <= 4500 ? 0 : ln <= 6500 ? 1 : 2;

    /// <param name="floors">Planet e kateve kur janë gati (<see cref="PlanSheet.Floors"/>).</param>
    public static List<JoistFloor> Run(VkProject p, Urim r, List<string>? log = null, List<PlanSheet.Floor>? floors = null)
    {
        r = r.For(p.Info);
        var res = new List<JoistFloor>();
        foreach (var fl in floors ?? PlanSheet.Floors(p, r))
        {
            if (fl.Lowest || !fl.Slabs.Any(s => PlanSheet.IsJoist(s.Kind))) continue;
            var obstacles = fl.Supports;
            var pns = PlanSheet.Panels(fl, obstacles).Where(pn => PlanSheet.IsJoist(pn.S.Kind)).ToList();
            if (pns.Count == 0) continue;
            string name = fl.Levels.Count > 1 ? $"{fl.Levels[0].Name} ÷ {fl.Levels[^1].Name}" : fl.Levels.FirstOrDefault()?.Name ?? Num.Level(fl.Z);
            var jf = new JoistFloor { Fl = fl, Name = name, Same = fl.Copies };
            for (int i = 0; i < pns.Count; i++) jf.Panels.Add(Geometry(p, r.WithJoist(pns[i].S.Joist).With(pns[i].S.Concrete), fl, obstacles, pns[i], i));
            // rripi ku nuk hyn asnjë brinjë derdhet i plotë bashkë me traun
            foreach (var pn in jf.Panels.Where(x => x.Dirs.Count == 0)) log?.Add($"KUJDES: {name}, te {GridRef.Label(p, pn.C)} soleta me traveta ka një rrip ku nuk hyn asnjë brinjë: derdhet i plotë me hekurin e soletës anash.");
            if (jf.Panels.RemoveAll(x => x.Dirs.Count == 0) > 0)
            {
                if (jf.Panels.Count == 0) continue;
                // fqinjët gjenden me numrin e panelit te kjo listë
                for (int i = 0; i < jf.Panels.Count; i++) jf.Panels[i].Index = i;
            }
            foreach (var g in jf.Panels.GroupBy(x => x.S.Id).Where(g => g.Count() > 1))
            {
                int nr = 0;
                foreach (var pn in g.OrderBy(x => -Math.Round(x.C.Y / 100)).ThenBy(x => x.C.X)) pn.Part = (++nr).ToString();
            }
            // fqinjët
            foreach (var pn in jf.Panels)
                foreach (var dr in pn.Dirs)
                    for (int k = 0; k < 2; k++)
                        if (dr.Ends[k] == JoistEnd.Cont)
                        {
                            var probe = Probe(fl, obstacles, dr.Face[k], k == 0 ? dr.W * -1 : dr.W).Beyond;
                            var nb = jf.Panels.FirstOrDefault(o => o != pn && o.Contains(probe));
                            if (nb is null)
                            {
                                // buza e ngushtë përtej traut (më pak se një hap travetash) derdhet e plotë dhe nuk është vazhdim
                                if (PlanSheet.ClearAlong(probe, dr.W, fl, obstacles) is { } nar && (nar.B - nar.A).Len < 0.9 * pn.I) dr.Ends[k] = JoistEnd.Edge;
                                // ballkoni i plotë në konsol: nuk është vazhdim për brinjën, momenti i tij shtyp fundin e brinjës; shufrat e tij hyjnë vetë në shtresë
                                else if (Balcony(p, r, fl, obstacles, pn, probe, k == 0 ? dr.W * -1 : dr.W) is > 0 and var mh) { dr.Ends[k] = JoistEnd.Edge; dr.Hog[k] = mh; }
                                continue;
                            }
                            var nd = nb.Dirs.FirstOrDefault(x => Math.Abs(x.W.Dot(dr.W)) > 0.9);
                            // fqinji me brinjë paralele me traun: sipër nuk ankorohet dot në shtresën 5 cm → skaj monolit
                            if (nd is null) { dr.Ends[k] = JoistEnd.Edge; continue; }
                            if (nb.Area is { } na)
                            {
                                // aty ku brinja hyn te fqinji: drita e brinjës së tij në atë vend; buza e ngushtë përtej traut nuk është vazhdim
                                if (na.Width(probe, dr.W, 2 * nb.I) < 0.9 * nb.I) { dr.Ends[k] = JoistEnd.Edge; continue; }
                                if (nb.Dirs.IndexOf(nd) is var q && q < nb.Lines.Count && LineAt(nb.Lines[q], nd.W, probe, nb.I) is { } ln)
                                {
                                    dr.Nb[k] = nb.Index; dr.LnNb[k] = dr.LcNb[k] = ln.Ln;
                                    dr.NbTip[k] = ln.Ends.Count(e => e == JoistEnd.Free) == 1 && ln.Tip.Max() >= 0.9 * ln.Ln;
                                    continue;
                                }
                            }
                            dr.Nb[k] = nb.Index;
                            dr.LnNb[k] = nd.Ln;
                            // çdo pikë e ballkonit mbahet nga mbështetja më e afërt: konsola gjatë tij nuk është më e gjatë se ana e shkurtër
                            var ot = nb.Dirs.FirstOrDefault(x => x != nd && x.Ends.Any(e => e != JoistEnd.Free));
                            dr.LcNb[k] = ot is null ? nd.Ln : Math.Min(nd.Ln, ot.Tip >= 0 ? ot.Ln : ot.Ln / 2);
                            dr.NbTip[k] = nd.Tip >= 0;
                        }
            foreach (var on in jf.Panels.GroupBy(x => x.S))
            {
                var (cn, wl) = SlabFeet.Loads(p, fl, r); var ps = on.ToList();
                foreach (var f in SlabFeet.Of(fl.Cuts.Where(q => q.Rest is not null || q.OnSlab && q.Column && Geo.Inside(on.Key.Outer, q.C)), on.Key.H, cn, wl).Where(f => Geo.Inside(on.Key.Outer, f.At)))
                    (ps.FirstOrDefault(x => x.Cells?.Contains(f.At) == true) ?? ps.FirstOrDefault(x => x.Cells?.Near(f.At, 150) == true))?.Feet.Add(f);
            }
            foreach (var pn in jf.Panels) Design(p, pn.R, pn);
            // brinjët tërthore te kanalet: një diametër në të gjithë katin
            if (jf.Panels.SelectMany(x => x.Heads).Select(h => h.Dia).DefaultIfEmpty(0).Max() is > 0 and var hd) foreach (var h in jf.Panels.SelectMany(x => x.Heads)) h.Dia = hd;
            // mbështetjet e përbashkëta: sipër sa më i madhi i dy anëve
            foreach (var pn in jf.Panels)
                foreach (var dr in pn.Dirs)
                    for (int k = 0; k < 2; k++)
                    {
                        if (dr.Nb[k] < 0) continue;
                        var nb = jf.Panels[dr.Nb[k]];
                        var nd = nb.Dirs.FirstOrDefault(x => Math.Abs(x.W.Dot(dr.W)) > 0.9);
                        int kk = nd is null ? -1 : nd.Nb[0] == pn.Index ? 0 : nd.Nb[1] == pn.Index ? 1 : -1;
                        if (nd is null || kk < 0) continue;
                        if (nd.AsTopProv(kk) > dr.AsTopProv(k)) dr.Top[k] = nd.Top[kk];
                    }
            foreach (var pn in jf.Panels) Checks(p, pn.R, pn);
            foreach (var pn in jf.Panels.Where(x => x.S.Id.Length > 0))
            {
                var d0 = pn.Dirs[0];
                var top = pn.Dirs.SelectMany(d => d.Top).Where(t => t.N > 0).OrderByDescending(t => t.N * Urim.Area(t.D)).FirstOrDefault();
                p.Chosen[$"{Kind}:{pn.Key}"] = new Dictionary<string, string>
                {
                    ["poshtë"] = d0.NBot > 0 ? $"{d0.NBot}Ø{d0.DiaBot}" : "",
                    ["sipër"] = top.N > 0 ? $"{top.N}Ø{top.D}" : "",
                    ["rrjeta"] = $"Ø{pn.MeshDia}/{Num.Cm5(pn.MeshS)}",
                };
                if (d0.StDia > 0) p.Chosen[$"{Kind}:{pn.Key}"]["stafat"] = d0.StText;
                if (pn.Zones.Select(z => z.Top[1 - z.Tip]).OrderByDescending(t => t.N * Urim.Area(t.D)).FirstOrDefault() is { N: > 0 } zt) p.Chosen[$"{Kind}:{pn.Key}"]["konsola"] = $"{zt.N}Ø{zt.D}";
            }
            Group(jf);
            Bars(r.Lowest(jf.Panels.Select(x => x.S.Concrete)), jf);
            res.Add(jf);
        }
        // katet me të njëjtat panele dhe brinjë (p.sh. KATI 1 dhe KATI 2 ÷ 3 që ndryshojnë vetëm diku tjetër): një fletë
        var merged = new List<JoistFloor>();
        foreach (var g in res.GroupBy(x => (FloorSig(x), x.Fl.Levels.FirstOrDefault()?.Tower)))
        {
            var first = g.First();
            if (g.Count() == 1) { merged.Add(first); continue; }
            var lv = g.SelectMany(x => x.Fl.Levels).OrderBy(l => l.Elev).ToList();
            var idx = lv.Select(l => p.LevelsOf(l.Tower).FindIndex(q => q.Name == l.Name)).ToList();
            bool run = idx.All(i => i >= 0) && idx.Zip(idx.Skip(1), (a, b) => b - a).All(dd => dd == 1);
            string name = run && lv.Count > 1 ? $"{lv[0].Name} ÷ {lv[^1].Name}" : string.Join(", ", g.Select(x => x.Name));
            var jf = new JoistFloor { Fl = first.Fl, Name = name, Same = g.Sum(x => x.Same) };
            foreach (var o in g.Skip(1))
                for (int i = 0; i < first.Panels.Count && i < o.Panels.Count; i++)
                    if (first.Panels.FirstOrDefault(x => (x.C - o.Panels[i].C).Len < 20) is { } same) same.Twins.Add(o.Panels[i].Key);
            jf.Panels.AddRange(first.Panels); jf.Types.AddRange(first.Types); jf.Bars.AddRange(first.Bars);
            merged.Add(jf);
        }
        res = merged;
        if (res.Count > 0)
            log?.Add($"Travetat: {res.Sum(x => x.Panels.Count)} panele në {res.Count} plane, {res.Sum(x => x.Types.Count)} tipe brinjësh, {res.Sum(x => x.Weight):0} kg hekur" +
                     (res.Any(x => x.Fail) ? " – ka panele që nuk kalojnë." : "."));
        return res;
    }

    static string FloorSig(JoistFloor jf) =>
        string.Join(";", jf.Panels.Select(x => $"{Num.K(x.Box.MinX, 10)},{Num.K(x.Box.MinY, 10)},{Num.K(x.Box.W, 10)},{Num.K(x.Box.H, 10)}:{x.Sig}"));

    // ------------------------------------------------------------------------------------------------------------
    // gjeometria
    // ------------------------------------------------------------------------------------------------------------


    /// <summary>Çfarë ka përtej faqes: trau/muri (gjerësia, lartësia) dhe pas tij soletë (vazhdim) ose asgjë (skaj).</summary>
    static (JoistEnd K, double T, double Hs, P2 Beyond) Probe(PlanSheet.Floor fl, List<IReadOnlyList<P2>> obs, P2 face, P2 dout)
    {
        var pr = ProbeAt(fl, obs, face, dout);
        if (pr.T <= WideSupport) return pr;
        // pas traut mbështetës nis një tra ose mur në vazhdim të brinjës: gjerësia e mbështetjes është ajo që shohin brinjët anash
        var side = dout.Perp;
        foreach (double o in new[] { 200.0, -200, 400, -400, 625, -625 })
            if (obs.Any(b => Geo.Inside(b, face + side * o + dout * 3)) && !obs.Any(b => Geo.Inside(b, face + side * o - dout * 3))
                && ProbeAt(fl, obs, face + side * o, dout) is var q && q.T >= 100 && q.T < pr.T - 1) pr = (q.K, q.T, q.Hs, q.Beyond);
        return pr;
    }

    /// <summary>Mbështetja më e gjerë se kaq nuk është tra tërthor (mm).</summary>
    const double WideSupport = 800;

    static (JoistEnd K, double T, double Hs, P2 Beyond) ProbeAt(PlanSheet.Floor fl, List<IReadOnlyList<P2>> obs, P2 face, P2 dout)
    {
        if (!obs.Any(o => Geo.Inside(o, face + dout * 3))) return (JoistEnd.Free, 0, 0, face + dout * 150);
        var q = face;
        for (int it = 0; it < 6; it++)
        {
            var x = q + dout * 2;
            double best = -1;
            foreach (var o in obs)
            {
                if (!Geo.Inside(o, x)) continue;
                double near = double.MaxValue;
                foreach (var h in PlanSheet.RayAll(o, x, dout)) { double t = (h - x).Dot(dout); if (t > 0.5 && t < near) near = t; }
                if (near < double.MaxValue) best = Math.Max(best, near);
            }
            if (best < 0) break;
            q = x + dout * best;
            if ((q - face).Len > 1500) break;
        }
        double tw = (q - face).Len;
        var mid = face + dout * (tw / 2);
        var be = fl.Beams.FirstOrDefault(b => Geo.Inside(b.Poly, mid));
        double hs = 0;
        if (be is not null && Regex.Match(be.Size, @"(\d+)\s*[xX×]\s*(\d+)") is { Success: true } m) hs = double.Parse(m.Groups[2].Value) * 10;
        var beyond = q + dout * 150;
        bool slab = fl.Slabs.Any(s => Geo.Inside(s.Outer, beyond) && !s.Holes.Any(h => Geo.Inside(h, beyond)));
        return (slab ? JoistEnd.Cont : JoistEnd.Edge, tw, hs, beyond);
    }

    /// <summary>Konturi i soletës që mbaron pak para faqes së traut ose murit (vizatimi në Revit, deri 8 cm): brinja shkon deri te faqja.</summary>
    static P2 ToSupport(List<IReadOnlyList<P2>> obs, P2 face, P2 dout)
    {
        if (obs.Any(o => Geo.Inside(o, face + dout * 0.5))) return face;
        double t = obs.SelectMany(o => PlanSheet.RayAll(o, face, dout)).Select(q => (q - face).Dot(dout)).Where(x => x is > 0 and <= 80).DefaultIfEmpty(0).Min();
        return t > 0 && obs.Any(o => Geo.Inside(o, face + dout * (t + 1))) ? face + dout * t : face;
    }

    static JoistPanel Geometry(VkProject p, Urim r, PlanSheet.Floor fl, List<IReadOnlyList<P2>> obs, PlanSheet.Panel pn, int index)
    {
        var bx = pn.Rect ?? pn.Whole?.Box ?? Geo.BoundsOf(pn.Area.Cells).Inflate(pn.Area.G / 2);
        bool free = pn.Rect is null;
        bool cross = pn.S.Kind == SlabKind.JoistCross;
        double h = pn.S.H > 0 ? pn.S.H : r.JoistDepth, top = r.JoistTopping;
        if (!(pn.S.Joist?.Topping > 0) && HbS.Match(pn.S.Type) is { Success: true } m)
        {
            double a = double.Parse(m.Groups[1].Value) * 10, b = double.Parse(m.Groups[2].Value) * 10;
            if (Math.Abs(a + b - h) < 15) top = b;
        }
        var jp = new JoistPanel
        {
            Area = free ? pn.Area : null, C = free ? pn.Pole : bx.Center, Part01 = free ? Math.Min(1, pn.Area.Cells.Count * pn.Area.G * pn.Area.G / Math.Max(1, bx.W * bx.H)) : 1,
            Index = index, S = pn.S, Fl = fl, Cells = pn.Area, Box = bx, Whole = pn.Whole is not null, Cross = cross, I = r.JoistRib + r.JoistBlock, Bw = r.JoistRib, H = h, Top = top, R = r,
        };
        var ws = PlanSheet.JoistDirs(pn);
        double step = r.JoistRib + r.JoistBlock;
        var lines = new List<(P2 W, List<RibLine> L)>();
        if (free)
        {
            var bb = Geo.BoundsOf(pn.Area.Cells).Inflate(3000);
            obs = obs.Where(o => Geo.BoundsOf(o).Overlaps(bb)).ToList();
            for (int k = 0; k < ws.Length; k++) jp.Trims.AddRange(PlanSheet.Trims(pn, r, obs, k));
            foreach (var w in ws) if (Lines(fl, obs, pn, w, step, r.JoistRib, jp.Trims) is { Count: > 0 } ls) lines.Add((w, ls));
            for (int i = 0; i < lines.Count; i++) Tips(lines[i].L, lines[i].W, lines.Count > 1 ? lines[1 - i].L : null, step);
        }
        foreach (var w in ws)
        {
            double ln, across; int nr = 0; var f = new P2[2]; RibLine? rep = null;
            if (free)
            {
                // brinjët me gjatësi të ndryshme: përfaqësuesja për llogaritjen, numri i njëvlershëm nga gjatësia e përgjithshme
                if (lines.FirstOrDefault(x => x.W == w).L is not { } ls) continue;
                rep = Rep(ls, cross, w, lines.Count > 1 ? lines.First(x => x.W != w).L : null, step);
                ln = rep.Ln; f[0] = rep.A; f[1] = rep.B;
                nr = Math.Max(1, (int)Math.Ceiling(ls.Sum(q => q.Ln) / ln - 0.05));
                across = pn.Whole is null ? nr * step : Math.Abs(w.X) > 0.5 ? bx.H : bx.W;
                jp.Lines.Add(ls);
            }
            else
            {
                ln = Math.Abs(w.X) > 0.5 ? bx.W : bx.H; across = Math.Abs(w.X) > 0.5 ? bx.H : bx.W;
                f[0] = bx.Center - w * (ln / 2); f[1] = bx.Center + w * (ln / 2);
            }
            if (rep is null) for (int k = 0; k < 2; k++) { var to = ToSupport(obs, f[k], k == 0 ? w * -1 : w); ln += (to - f[k]).Len; f[k] = to; }
            var dr = new JoistDir { W = w, Ln = ln, Across = across, First = jp.Dirs.Count == 0 ? cross || Math.Abs(w.X) >= Math.Abs(w.Y) : false, Second = cross && jp.Dirs.Count == 1 };
            for (int k = 0; k < 2; k++)
            {
                dr.Face[k] = f[k];
                var pr = Probe(fl, obs, f[k], k == 0 ? w * -1 : w);
                dr.Ends[k] = pr.K; dr.T[k] = pr.T; dr.Hs[k] = pr.Hs;
            }
            int nBlk = (int)Math.Floor((across - r.JoistRib) / (r.JoistRib + r.JoistBlock) + 1e-9);
            dr.Ribs = free ? nr : Math.Max(1, nBlk + 1);
            dr.L = ln + h;
            if (dr.Tip >= 0) dr.L = ln + Math.Min(h, dr.T[1 - dr.Tip]) / 2;   // konsol (EC2 5.3.2.2)
            dr.DistRibs = cross || dr.Tip >= 0 ? 0 : DistRibs(ln);
            jp.Dirs.Add(dr);
        }
        // rripi i ngushtë (p.sh. 60 cm mes traut dhe hapjes së shkallës) mban brinjë vetëm në një drejtim: llogaritet dhe armohet si njëdrejtimësh
        if (cross && jp.Dirs.Count == 1) { jp.Cross = cross = false; var d = jp.Dirs[0]; d.First = Math.Abs(d.W.X) >= Math.Abs(d.W.Y); d.DistRibs = d.Tip >= 0 ? 0 : DistRibs(d.Ln); }
        if (free)
        {
            foreach (var z in Zones(pn, lines, cross, h, step)) if (z is null) jp.Loose = true; else jp.Zones.Add(z);
            // hapja pa brinjë tërthore (më e gjerë se 2 m, ose pa brinjë të plotë anash): brinjët e prera nuk i mban kush në buzë të saj
            if (!cross)
                foreach (var hole in pn.S.Holes.Where(o => o.Count >= 3))
                {
                    bool Near(P2 q) => Geo.DistToPoly(hole, q) < 200;
                    if (lines.SelectMany(x => x.L).Count(l => l.Ends[0] == JoistEnd.Free && Near(l.A) || l.Ends[1] == JoistEnd.Free && Near(l.B)) is > 0 and var freeRibs)
                    { var b = Geo.BoundsOf(hole); jp.Warnings.Add($"hapja {Num.Cm(b.W)}×{Num.Cm(b.H)} cm te {GridRef.Label(p, b.Center)}: {freeRibs} brinjë të prera mbeten konsola; vendos trarë rreth hapjes"); }
                }
            if (lines.Any(x => x.L.Max(l => l.Ln) - x.L.Min(l => l.Ln) > 200))
                jp.Warnings.Add("brinjët kanë gjatësi të ndryshme: priten sipas formës; hekuri dhe tabela janë për brinjën më të ngarkuar");
        }
        return jp;
    }

    // ------------------------------------------------------------------------------------------------------------
    // projektimi
    // ------------------------------------------------------------------------------------------------------------

    /// <summary>Momenti (kNm/m) i ballkonit të plotë në konsol pas traut; 0 kur aty s'ka ballkon, kur është në tjetër kuotë ose kur mbahet edhe nga ana tjetër.</summary>
    static double Balcony(VkProject p, Urim r, PlanSheet.Floor fl, List<IReadOnlyList<P2>> obs, JoistPanel pn, P2 at, P2 dout)
    {
        PlanSheet.SlabEl? On(P2 q) => fl.Slabs.Where(s => Geo.Inside(s.Outer, q) && !s.Holes.Any(h => Geo.Inside(h, q))).MinBy(s => Math.Abs(Geo.Area(s.Outer)));
        bool Sup(P2 q) => obs.Any(o => Geo.Inside(o, q) || Geo.DistToPoly(o, q) < 90);
        if (On(at) is not { Kind: SlabKind.Solid or SlabKind.Other } s || Math.Abs(s.Z - pn.S.Z) > 50 || PlanSheet.ClearAlong(at, dout, fl, obs) is not { } cl) return 0;
        var far = (cl.A - at).Dot(dout) > (cl.B - at).Dot(dout) ? cl.A : cl.B; if (Sup(far) || On(far + dout * 60) is not null) return 0;
        double len = (cl.A - cl.B).Len; if (PlanSheet.ClearAlong((cl.A + cl.B) / 2, dout.Perp, fl, obs) is { } ac && (ac.A - ac.B).Len < 2.5 * len && Sup(ac.A) && Sup(ac.B)) return 0;   // lozha mes dy mureve
        double l = (len + s.H / 2) / 1000, q0 = Math.Max(r.SlabQ, r.SlabQOther);
        var ld = PlanSheet.PanelAreas(fl, obs, only: s.Id).Where(x => x.P.S == s && x.A.Contains(at)).Select(x => x.A).FirstOrDefault() is { } a ? Loads.Design(p, r, fl, a, r.SlabG2, q0) : new AreaLoad(r.SlabG2, q0, false, 0);
        return (1.35 * (25 * s.H / 1000 + ld.G) + 1.5 * ld.Q) * l * l / 2 + 1.35 * r.SlabEdgeG * l;
    }

    /// <summary>
    /// Brinja pas një konsoli të plotë (EC2 6.1, 6.2): momenti m (kNm për brinjë) shtyp fundin e brinjës bw, prerja rritet me m/L. As = hekuri sipër për brinjë;
    /// Band = brezi i plotë nga faqja e traut deri ku brinja e mban vetë momentin dhe prerjen (0 = nuk duhet); MRd dhe VRd janë të brinjës.
    /// </summary>
    internal static (double As, double Band, double V, double MRd, double VRd) Hogging(Urim r, double m, double q, double l, double d, double asl)
    {
        double bw = r.JoistRib, fcd = 0.85 * r.Fck / 1.5, mu = m * 1e6 / (bw * d * d * fcd), z = mu < 0.295 ? d * (1 - 0.5 * (1 - Math.Sqrt(1 - 2 * mu))) : 0.82 * d, need = m * 1e6 / (z * r.Fyd), mr = 0.295 * bw * d * d * fcd / 1e6, v = q * l / 2 + m / l;
        double vr = VRdc(Math.Max(asl, need), bw, d, r.Fck), z0 = 0.9 * d;
        if (!r.JoistPrecast && r.JoistStirrupDia > 0) vr = Math.Max(vr, Math.Min(bw * z0 * 0.6 * (1 - r.Fck / 250) * (r.Fck / 1.5) / 2 / 1000, 2 * Urim.Area(r.JoistStirrupDia) / CastSteps[^1] * z0 * r.Fyd / 1000));
        double band = v > vr ? (v - vr) / q : 0; if (m > mr) { double disc = v * v - 2 * q * (m - mr); band = Math.Max(band, disc > 0 ? (v - Math.Sqrt(disc)) / q : l); }
        return (need, band > 0.001 ? Math.Ceiling(band * 1000 / r.JoistBandStep) * r.JoistBandStep : 0, v, mr, vr);
    }
    /// <summary>Pesha vetjake e soletës me traveta (kN/m²).</summary>
    internal static double SelfG(Urim r, bool cross, double h)
    {
        double i = r.JoistRib + r.JoistBlock, bw = r.JoistRib, s = r.JoistTopping, hb = h - s; return (cross ? 25 * (s + hb * (2 * bw * i - bw * bw) / (i * i)) : 25 * (bw * hb / i + s)) / 1000 + (r.JoistBrick ? r.JoistBrickG * hb / 1000 * (cross ? Math.Pow((i - bw) / i, 2) : (i - bw) / i) : 0);
    }

    static double KMarcus(JoistDir d) => d.Ends.All(e => e == JoistEnd.Free) ? 1e9 : d.Tip >= 0 ? 48 : d.Ends.Count(e => e == JoistEnd.Cont) switch { 0 => 5, 1 => 2, _ => 1 };

    static double VRdc(double asl, double b, double d, double fck)
    {
        double k = Math.Min(2, 1 + Math.Sqrt(200 / d)), rho = Math.Min(0.02, asl / (b * d));
        return Math.Max(0.12 * k * Math.Pow(100 * rho * fck, 1.0 / 3), 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(fck)) * b * d / 1000;
    }

    /// <summary>Travetat e kryqëzuara: momenti i pllakës së barazvlershme nga MIDAS (kNm/m) × hapi i brinjëve, te hapësira dhe te faqet e mbështetjeve.</summary>
    static void FromMidas(Analysis.SlabDemand fe, Urim r, JoistPanel pn, JoistDir dr)
    {
        if (pn.Cells is not { } area) return; var w = dr.W; var n = w.Perp; double i = pn.I / 1000, wide = Math.Max(r.SlabMidasWide, r.SlabMidasStrip * pn.Dirs.Min(x => x.L)), span = 0; var sup = new double[2];
        foreach (var f in fe.Fields)
        {
            var bot = f.Need(w, true); var top = f.Need(w, false); var on = new List<Analysis.SlabDemand.Spot>(); var near = new[] { new List<(int, double, double)>(), new() };
            for (int k = 0; k < f.C.Length; k++)
            {
                var q = f.C[k]; if (!area.Contains(q)) continue; double a = (q - dr.Face[0]).Dot(w), b = (dr.Face[1] - q).Dot(w); on.Add(new(k, q.Dot(n), q.Dot(w), a, b)); near[0].Add((k, q.Dot(n), a)); near[1].Add((k, q.Dot(n), b));
            }
            span = Math.Max(span, Analysis.SlabDemand.Most(f, bot, on, wide)); for (int k = 0; k < 2; k++) if (dr.Tip != k) sup[k] = Math.Max(sup[k], Analysis.SlabDemand.AtFace(f, top, near[k], wide));
        }
        bool only = r.SlabMidas == 1; dr.Fe = (span * i, sup[0] * i, sup[1] * i); dr.MSpan = only ? span * i : Math.Max(dr.MSpan, span * i); for (int k = 0; k < 2; k++) dr.MSup[k] = only ? sup[k] * i : Math.Max(dr.MSup[k], sup[k] * i);
    }

    static void Design(VkProject p, Urim r, JoistPanel pn)
    {
        double fck = r.Fck, fyk = r.Fyk, fyd = r.Fyd, fcd = 0.85 * fck / 1.5, c = p.Info.CoverSlab;
        double i = pn.I, bw = pn.Bw, h = pn.H, s = pn.Top;
        pn.G1 = pn.Cross ? 25 * (s + pn.Hb * (2 * bw * i - bw * bw) / (i * i)) / 1000 : 25 * (bw * pn.Hb / i + s) / 1000;
        // blloqet e tullës peshojnë: vëllimi ndërmjet brinjëve × pesha njësi (polisteroli ≈ 0)
        if (r.JoistBrick) pn.G1 += r.JoistBrickG * pn.Hb / 1000 * (pn.Cross ? Math.Pow((i - bw) / i, 2) : (i - bw) / i);
        // konsoli = ballkon: ngarkesa e ballkoneve (EC1 tab. 6.2)
        bool tip = pn.Dirs.Any(x => x.Tip >= 0);
        double q0 = tip || pn.S.Off ? Math.Max(r.SlabQ, r.SlabQOther) : r.SlabQ;
        var ld = pn.Fl is { } fl && pn.Cells is { } cells ? Loads.Design(p, r, fl, cells, r.SlabG2, q0) : new AreaLoad(r.SlabG2, q0, false, 0); pn.Load = ld;
        pn.PEd = 1.35 * (pn.G1 + ld.G) + 1.5 * ld.Q;
        double qr = pn.PEd * i / 1000, qz = (1.35 * (pn.G1 + ld.G) + 1.5 * (ld.Set ? ld.Q : Math.Max(r.SlabQ, r.SlabQOther))) * i / 1000;
        var man = p.Manual.Get(Kind, pn.Key);
        if (man.Count == 0 && pn.Part.Length > 0) man = p.Manual.Get(Kind, pn.S.Id);   // ndryshimi për gjithë soletën
        if (pn.Cross)
        {
            var (dx, dy) = (pn.Dirs[0], pn.Dirs[1]);
            double kx = KMarcus(dx), ky = KMarcus(dy), lx4 = Math.Pow(dx.L / 1000, 4), ly4 = Math.Pow(dy.L / 1000, 4);
            dx.Share = ky * ly4 / (kx * lx4 + ky * ly4); dy.Share = 1 - dx.Share;
            // ballkoni: çdo pjesë e tij mbahet nga një drejtim i vetëm, pa ndarje
            if (pn.Area is not null && pn.Lines.Count > 0 && !pn.Lines.Any(x => x.Any(l => l.Held))) { if (dx.Tip >= 0) dx.Share = 1; if (dy.Tip >= 0) dy.Share = 1; }
        }
        double ag = r.SeismicAg * SoilS(r.GroundType);
        pn.MeshDia = ag >= 0.25 || r.Class == Ductility.DCH ? 8 : 6; pn.MeshS = 200;
        if (ManualValues.Mesh(man, "rrjeta") is { } mm) { pn.MeshDia = mm.D; pn.MeshS = mm.S; pn.Manual = true; }
        double prevDia = 0, prevTop = 0;
        bool cast = !r.JoistPrecast; var fe = pn.Cross && r.SlabMidas != 2 && pn.Fl is { } own ? Analysis.SlabDemand.Of(p, own, pn.S, r) : null;
        foreach (var dr in pn.Dirs.Concat(pn.Zones))
        {
            if (dr.Zone) (prevDia, prevTop) = dr.Second ? (pn.Dirs[0].DiaMax, Math.Max(pn.Dirs[0].Top[0].D, pn.Dirs[0].Top[1].D)) : (0, 0);
            double q = dr.Q = Math.Max(1e-3, dr.Zone ? qz : qr * dr.Share), l = dr.L / 1000;
            // pas mbështetjes me konsol hapësira punon si e lirë (lehtësimi nga konsoli nuk merret): M+ me q·l²/8 ose /11
            int nC = Enumerable.Range(0, 2).Count(k => dr.Ends[k] == JoistEnd.Cont && !dr.NbTip[k]);
            dr.MSpan = q * l * l / (nC == 0 ? 8 : nC == 1 ? 11 : 16);
            for (int k = 0; k < 2; k++)
            {
                if (dr.Ends[k] == JoistEnd.Cont && dr.NbTip[k]) { double lc = (dr.LcNb[k] + Math.Min(h, dr.T[k]) / 2) / 1000; double qc = q + (tip ? 0 : 1.5 * Math.Max(0, r.SlabQOther - r.SlabQ) * i / 1000 * dr.Share); dr.MSup[k] = Math.Max(qc * lc * lc / 2 + TipLoad(r, pn) * lc, 0.25 * dr.MSpan); }
                else if (dr.Ends[k] == JoistEnd.Cont)
                {
                    double lm = (dr.LnNb[k] > 0 ? (dr.Ln + dr.LnNb[k]) / 2 : dr.Ln) / 1000 + h / 1000;
                    dr.MSup[k] = q * lm * lm / (nC == 1 ? 9 : 11);
                }
                else dr.MSup[k] = Math.Max(0.25 * dr.MSpan, q * l * l / 24);
                dr.V[k] = q * dr.Ln / 1000 / 2 * (dr.Ends[k] == JoistEnd.Cont && nC == 1 ? 1.15 : 1.0);
            }
            if (dr.Tip >= 0)
            {
                // konsol: gjithë momenti dhe prerja te mbështetja; poshtë vetëm hekuri minimal
                int kS = 1 - dr.Tip;
                double pt = TipLoad(r, pn);
                dr.MSpan = 0; dr.MSup[kS] = q * l * l / 2 + pt * l; dr.MSup[dr.Tip] = 0; dr.V[kS] = q * dr.Ln / 1000 + pt; dr.V[dr.Tip] = 0;
            }
            // kolonat dhe muret (parapeti) që nisen mbi panel: pjesa e një brinje
            if (pn.Feet.Count > 0 && pn.Cells is { } pc && dr.Share > 0)
            {
                var n = dr.W.Perp; bool S(int k) => dr.Ends[k] != JoistEnd.Free; bool C(int k) => dr.Ends[k] == JoistEnd.Cont && !dr.NbTip[k];
                var spots = pn.Feet.Select(f => new SlabFeet.Spot(Math.Max(0, (f.At - dr.Face[0]).Dot(dr.W)), Math.Max(0, (dr.Face[1] - f.At).Dot(dr.W)), S(0), S(1), f.At.Dot(n), f.N * (dr.Zone ? 1 : dr.Share), Math.Max(f.B0, i))).ToList();
                var e = SlabFeet.Along(spots, h, C(0), C(1), pc.Cells.Min(x => x.Dot(n)) - pc.G / 2, pc.Cells.Max(x => x.Dot(n)) + pc.G / 2); double m = i / 1000;
                if (dr.Tip < 0) dr.MSpan += e.Span * m; if (S(0)) dr.MSup[0] += e.SupA * m; if (S(1)) dr.MSup[1] += e.SupB * m; for (int k = 0; k < 2; k++) if (S(k)) dr.V[k] += e.V * m;
            }
            if (fe is not null && !dr.Zone) FromMidas(fe, r, pn, dr);
            // kanalet: brinja e prerë dhe brinjët e dyfishta anash saj, kur janë më të ngarkuara se brinja përfaqësuese
            if (TrimMore(pn, dr, q) is > 1.001 and var more) { dr.MSpan *= more; for (int k = 0; k < 2; k++) { dr.MSup[k] *= more; dr.V[k] *= more; } }
            // ballkoni pas traut: momenti i tij rrit prerjen e brinjës te ai trau (M/L)
            for (int k = 0; k < 2; k++) if (dr.Hog[k] > 0) dr.V[k] += dr.Hog[k] * i / 1000 / l;
            dr.StDia = cast ? r.JoistStirrupDia : 0;
            dr.StS = pn.Cross ? pn.I : r.JoistStirrupSpacing;
            var ms = cast ? ManualValues.Stirrups(man, "stafat", StirrupCm) : null;
            if (ms is { } m0) { dr.StDia = m0.Dia; dr.StS = m0.SNormal; pn.Manual = true; }
            // poshtë: Poz. 1 (baza e travetës) + Poz. 2 (shtesa 1–2 Ø10–Ø16) kur As,req > As,1
            dr.NBase = r.JoistPrecast ? r.JoistBaseN : 0; dr.DiaBase = r.JoistPrecast ? r.JoistBaseDia : 0;
            int db = 12;
            for (int it = 0; it < 3; it++)
            {
                dr.D = h - c - dr.StDia - prevDia - Math.Max(db, dr.DiaBase) / 2.0;
                double asMin = Math.Max(0.26 * Eurocode.Fctm(fck) / fyk, 0.0013) * bw * dr.D;
                dr.AsBot = Math.Max(dr.MSpan * 1e6 / (0.9 * dr.D * fyd), asMin);
                double need = dr.AsBot - dr.NBase * Urim.Area(dr.DiaBase);
                var opts = new List<(int N, int D)>();
                foreach (var n in cast ? new[] { 2 } : new[] { 1, 2 }) foreach (var d in cast ? CastDias.Where(x => x >= r.JoistRibDia) : Dias) opts.Add((n, d));
                var pick = need <= 1 ? (0, 0) : opts.Where(o => o.N * Urim.Area(o.D) >= need - 1e-6).OrderBy(o => o.N * Urim.Area(o.D)).ThenBy(o => o.N).FirstOrDefault();
                if (need > 1 && pick.Item1 == 0) pick = (2, cast ? CastDias[^1] : 16);
                dr.NBot = pick.Item1; dr.DiaBot = pick.Item2;
                int nd = Math.Max(dr.DiaBot, dr.DiaBase);
                if (nd == db) break;
                db = nd;
            }
            if (ManualValues.Bars(man, "poshtë") is { } mb) { dr.NBot = mb.N; dr.DiaBot = mb.D; pn.Manual = true; }
            if (cast && dr.NBot < 2) pn.Warnings.Add("brinja me stafa të mbyllura do të paktën 2 shufra poshtë (një në çdo qoshe)");
            dr.TieDia = 0.25 * dr.AsBotProv > Urim.Area(12) ? 14 : 12;
            prevDia = pn.Cross ? dr.DiaMax : 0;
            // sipër te mbështetjet (në shtresë, mbi rrjetën)
            for (int k = 0; k < 2; k++)
            {
                dr.DTop = cast ? h - c - dr.StDia - prevTop - r.JoistRibTopDia / 2.0 : h - c - pn.MeshDia - 7;
                double M = dr.MSup[k], mu = M * 1e6 / (bw * dr.DTop * dr.DTop * fcd);
                double z = mu < 0.295 ? dr.DTop * (1 - 0.5 * (1 - Math.Sqrt(1 - 2 * mu))) * 0.98 : 0.82 * dr.DTop;
                dr.AsTop[k] = M * 1e6 / (z * fyd);
                var opts = new List<(int N, int D)>();
                foreach (var n in cast ? new[] { 2 } : new[] { 1, 2 }) foreach (var d in cast ? CastDias.Where(x => x >= r.JoistRibTopDia) : Dias) opts.Add((n, d));
                var pick = opts.Where(o => o.N * Urim.Area(o.D) >= dr.AsTop[k] - 1e-6).OrderBy(o => o.N * Urim.Area(o.D)).ThenBy(o => o.N).FirstOrDefault();
                dr.Top[k] = pick.N > 0 ? pick : (2, cast ? CastDias[^1] : 16);
                if (ManualValues.Bars(man, dr.Zone ? "konsola" : "sipër") is { } mt) { dr.Top[k] = mt; pn.Manual = true; }
                // brezi i plotë: prerja (pa stafa) dhe shtypja në brinjë (μ > 0.295)
                double mHog = dr.Hog[k] * i / 1000, asHog = mHog > 0 ? mHog * 1e6 / (0.9 * dr.DTop * fyd) : 0;   // hekuri i ballkonit në shtresë punon për të njëjtën brinjë
                dr.VRdc[k] = VRdc(dr.AsTopProv(k) + asHog, bw, dr.DTop, fck);
                dr.VRdcFull[k] = VRdc(dr.AsTopProv(k) + asHog, i, dr.DTop, fck);
                if (mHog > M) { M = mHog; mu = M * 1e6 / (bw * dr.DTop * dr.DTop * fcd); }
                double band = dr.V[k] > dr.VRdc[k] ? (dr.V[k] - dr.VRdc[k]) / q * 1000 : 0;
                if (dr.StDia > 0)
                {
                    // stafat (EC2 6.2.3, cotθ = 1): ku VEd > VRd,c hapi dendësohet (≤ 0.75d); brezi i plotë vetëm kur nuk mjaftojnë as ato
                    double z0 = 0.9 * dr.DTop, vmax = bw * z0 * 0.6 * (1 - fck / 250) * (fck / 1.5) / 2 / 1000;
                    double Vs(double sp) => Math.Min(vmax, 2 * Urim.Area(dr.StDia) / sp * z0 * fyd / 1000);
                    dr.StEnd[k] = dr.StS; dr.VRds[k] = Vs(dr.StS);
                    if (ms is { } mv && mv.SCrit < mv.SNormal) { dr.StEnd[k] = mv.SCrit; dr.VRds[k] = Vs(mv.SCrit); dr.StLen[k] = Num.Up(Math.Max(band + dr.DTop, dr.Ln / 5), 50); }
                    if (band > 0)
                    {
                        double sel = ms is null ? CastSteps.Where(sp => sp <= Math.Min(0.75 * dr.DTop, dr.StS)).FirstOrDefault(sp => Vs(sp) >= dr.V[k]) : dr.StEnd[k] <= 0.75 * dr.DTop + 1 ? dr.StEnd[k] : 0;
                        if (sel > 0)
                        {
                            dr.StEnd[k] = sel; dr.VRds[k] = Vs(sel);
                            dr.StLen[k] = Math.Max(dr.StLen[k], Num.Up(band + dr.DTop, 50));
                            if (dr.VRds[k] >= dr.V[k] - 0.05) band = 0;
                        }
                    }
                }
                if (mu > 0.295)
                {
                    double mlim = 0.295 * bw * dr.DTop * dr.DTop * fcd / 1e6, v0 = dr.V[k];
                    // M(x) = M − V·x + q·x²/2 = Mlim
                    double disc = v0 * v0 - 2 * q * (M - mlim);
                    double x = disc > 0 ? (v0 - Math.Sqrt(disc)) / q : M / Math.Max(v0, 1e-6);
                    band = Math.Max(band, x * 1000);
                }
                dr.Band[k] = band > 1 ? Math.Ceiling(band / r.JoistBandStep) * r.JoistBandStep : 0;
            }
            if (dr.Tip >= 0) dr.Top[dr.Tip] = (0, 0);
            if (pn.Cross) prevTop = Math.Max(dr.Top[0].D, dr.Top[1].D);
            if (dr.StDia > 0) StirrupPlaces(pn, dr);
            if (!dr.Zone && !pn.Cross && pn.Trims.Count > 0) Heads(p, r, pn, dr, q);
            // ulja (7.16) me Ac mbi hekurin (flanxha e shtypur) × 0.8 (b/bw > 3)
            double ac = i * s + bw * (dr.D - s), baseLd = Eurocode.SpanDepth(1, dr.AsBot / ac, fck);
            double K = dr.Tip >= 0 ? 0.4 : nC == 0 ? 1.0 : nC == 1 ? 1.3 : 1.5;
            dr.LdLim = K * baseLd * 0.8 * Math.Min(1.5, dr.AsBotProv / Math.Max(1, dr.AsBot)) * (dr.L > 7000 ? 7000 / dr.L : 1);
            dr.LdAct = dr.L / dr.D;
        }
    }

    /// <summary>Forca në majën e një brinje konsol (kN, llogaritëse): parapeti dhe betoni i brezit që zë vendin e blloqeve.</summary>
    static double TipLoad(Urim r, JoistPanel pn) =>
        1.35 * (r.SlabEdgeG * pn.I + (r.JoistPrecast ? 0 : 25 * r.JoistTipBand / 1000 * pn.Hb / 1000 * (pn.I - pn.Bw))) / 1000;

    static readonly int[] CastDias = { 10, 12, 14, 16, 18 };
    static readonly double[] CastSteps = { 200, 150, 125, 100 };

    /// <summary>Te brinjët një stafë për çdo bllok është çdo 62.5 cm: deri këtu numri i shkruar është cm, jo mm.</summary>
    public const double StirrupCm = 99;

    /// <summary>Vendet e stafave përgjatë brinjës: 5 cm nga faqja, zona e dendur, pastaj hapi i hapësirës (te të kryqëzuarat në mes të çdo blloku).</summary>
    static void StirrupPlaces(JoistPanel pn, JoistDir dr)
    {
        const double first = 50;
        dr.StX.Clear();
        double a = first, b = dr.Ln - first;
        void Run(double x0, double x1, double s, bool ends)
        {
            int n = Math.Max(1, (int)Math.Ceiling((x1 - x0) / s - 1e-6));
            for (int i = ends ? 0 : 1; i <= (ends ? n : n - 1); i++) dr.StX.Add(x0 + (x1 - x0) * i / n);
        }
        double l0 = Math.Min(dr.StLen[0], dr.Ln / 2), l1 = Math.Min(dr.StLen[1], dr.Ln / 2);
        if (l0 > 0) { Run(a, l0, dr.StEnd[0], true); a = l0; }
        if (l1 > 0) { Run(dr.Ln - l1, b, dr.StEnd[1], true); b = dr.Ln - l1; }
        if (pn.Cross)
        {
            // një stafë në mes të çdo blloku; blloqet janë të qendërzuara në dritë
            double block = pn.I - pn.Bw;
            int nb = Math.Max(0, (int)Math.Floor((dr.Ln - pn.Bw) / pn.I + 1e-9));
            double e = (dr.Ln - nb * pn.I - pn.Bw) / 2;
            int per = Math.Max(1, (int)Math.Round(pn.I / dr.StS));
            for (int i = 0; i < nb; i++)
                for (int j = 0; j < per; j++)
                {
                    double x = e + pn.Bw + i * pn.I + block * (j + 0.5) / per;
                    if (x > a + (l0 > 0 ? 60 : 0) && x < b - (l1 > 0 ? 60 : 0)) dr.StX.Add(x);
                }
        }
        else Run(a, b, dr.StS, l0 <= 0 && l1 <= 0);
        if (!pn.Cross && l0 <= 0 && l1 > 0) dr.StX.Add(a);
        if (!pn.Cross && l0 > 0 && l1 <= 0) dr.StX.Add(b);
        dr.StX.Sort();
    }

    static double SoilS(string g) => g switch { "A" => 1.0, "B" => 1.2, "C" => 1.15, "D" => 1.35, _ => 1.4 };

    static void Checks(VkProject p, Urim r, JoistPanel pn)
    {
        var ch = pn.Checks;
        double ag = r.SeismicAg * SoilS(r.GroundType), sMin = ag >= 0.25 ? 50 : 40;
        ch.Add(new("Shtresa e betonit s", "NTC 4.1.9", $"{Num.Cm(pn.Top)} cm", $"≥ {Num.Cm(sMin)} cm", pn.Top >= sMin - 0.5, $"s = {Num.Cm(sMin)} cm"));
        // EC8 5.10(1), (2)a: shtresa mbi blloqe quhet diafragmë vetëm me trashësi ≥ 7 cm dhe rrjetë në të dy drejtimet
        if (pn.Top < 69.5) pn.Warnings.Add($"shtresa {Num.Cm(pn.Top)} cm: EC8 5.10(1) e quan soletën diafragmë vetëm nga 7 cm; me më pak, diafragma verifikohet më vete");
        ch.Add(new("Brinja bw ≥ max(i/8, 8 cm)", "NTC 4.1.9", $"{pn.Bw / 10:0.#} cm", $"≥ {Math.Max(pn.I / 8, 80) / 10:0.#} cm", pn.Bw >= Math.Max(pn.I / 8, 80) - 0.5, "brinjë më e gjerë"));
        ch.Add(new("Blloku ≤ 52 cm", "NTC 4.1.9", $"{Num.Cm5(pn.I - pn.Bw)} cm", "≤ 52 cm", pn.I - pn.Bw <= 520.5, "bllok më i ngushtë"));
        ch.Add(new("Interaksi i ≤ 15·s", "NTC 4.1.9", $"{pn.I / 10:0.#} cm", $"≤ {15 * pn.Top / 10:0.#} cm", pn.I <= 15 * pn.Top + 0.5, "shtresë më e trashë"));
        if (pn.Loose) ch.Add(new("Mbështetja e brinjëve", "EC2 5.3.2", "një pjesë pa mbështetje", "tra ose mur", false, "shto tra te skaji i lirë"));
        double lmax = pn.Dirs.Min(d => d.Tip >= 0 ? 2.5 * d.L : d.L);   // konsoli: l/10 në vend të l/25
        foreach (var z in pn.Zones) lmax = Math.Max(lmax, 2.5 * z.L);
        ch.Add(new("Lartësia h ≥ l/25", "NTC 4.1.9", $"{Num.Cm(pn.H)} cm", $"≥ {lmax / 25 / 10:0.#} cm", pn.H >= lmax / 25 - 1, "rrit h (bllok më i lartë)"));
        foreach (var dr in pn.Dirs.Concat(pn.Zones))
        {
            string w = (pn.Cross ? (dr.First ? " X" : " Y") : "") + (dr.Zone ? $" te cepi i lirë, konsol {Num.Cm(dr.Ln)} cm" : "");
            if (!dr.Zone) ch.Add(new($"Poshtë{w} (M+ = {dr.MSpan:0.0} kNm/brinjë)", "EC2 6.1, 9.2.1.1", $"{dr.BotText} = {dr.AsBotProv:0} mm²", $"≥ {dr.AsBot:0} mm²",
                       dr.AsBotProv >= dr.AsBot - 1 && !(dr.NBot == 2 && dr.DiaBot > 14 && dr.NBase > 0), "brinjë e dyfishtë (2 traveta) ose h më e madhe"));
            for (int k = 0; k < 2; k++)
            {
                if (dr.Ends[k] == JoistEnd.Free)
                {
                    if (dr.Tip < 0) { if (k == 0 && !(pn.Cross && pn.Dirs.Any(x => x != dr && !x.Ends.All(e => e == JoistEnd.Free)))) pn.Warnings.Add($"brinja{w} nuk ka mbështetje në asnjë skaj: kontrollo drejtimin ose shto tra"); }
                    else if (dr.Ends[1 - k] == JoistEnd.Edge && !dr.Zone) pn.Warnings.Add($"konsola{w} ({Num.Cm(dr.Ln)} cm) nuk ka soletë pas traut: trau punon në përdredhje – zgjati brinjët në panelin pas tij ose kontrollo traun");
                    continue;
                }
                string side = k == 0 ? "majtas/poshtë" : "djathtas/sipër";
                ch.Add(new($"Sipër{w} {side} (M− = {dr.MSup[k]:0.0} kNm)", "EC2 6.1, 9.3.1.2", $"{dr.TopText(k)} = {dr.AsTopProv(k):0} mm²", $"≥ {dr.AsTop[k]:0} mm²",
                           dr.AsTopProv(k) >= dr.AsTop[k] - 1, "shto shufër sipër"));
                bool st = dr.Band[k] <= 0 && dr.StDia > 0 && dr.V[k] > dr.VRdc[k];
                ch.Add(new($"Prerja{w} {side}: VEd ≤ {(st ? "VRd,s" : "VRd,c")}" + (dr.Band[k] > 0 ? $" (brez i plotë {Num.Cm(dr.Band[k])} cm)" : st ? $" (stafa Ø{dr.StDia}/{Num.Cm5(dr.StEnd[k])})" : ""), st ? "EC2 6.2.3" : "EC2 6.2.2",
                           $"{dr.V[k]:0.0} kN", dr.Band[k] > 0 ? $"≤ {dr.VRdcFull[k]:0.0} kN (b = i)" : $"≤ {(st ? dr.VRds[k] : dr.VRdc[k]):0.0} kN",
                           dr.V[k] <= (dr.Band[k] > 0 ? dr.VRdcFull[k] : st ? dr.VRds[k] : dr.VRdc[k]) + 0.05, dr.StDia > 0 ? "stafa më të dendura ose h më e madhe" : "stafa në brinjë ose h më e madhe"));
            }
            ch.Add(new($"Ulja{w} l/d", "EC2 7.4.2", $"{dr.LdAct:0.0}", $"≤ {dr.LdLim:0.0}", dr.LdAct <= dr.LdLim + 0.05, "rrit poshtë (≤ 1.5×) ose h"));
        }
        foreach (var h in pn.Heads.GroupBy(h => (Math.Round(h.Ln / 50), Math.Round(h.M, 1))).Select(g => g.First()))
        {
            ch.Add(new($"Brinja tërthore te hapja, l = {Num.Cm(h.Ln)} cm (M+ = {h.M:0.0} kNm)", "EC2 6.1, 9.2.1.1", $"2Ø{h.Dia} = {2 * Urim.Area(h.Dia):0} mm²", $"≥ {h.As:0} mm²", 2 * Urim.Area(h.Dia) >= h.As - 1, "tra rreth hapjes"));
            ch.Add(new($"Prerja te brinja tërthore: VEd ≤ VRd,s (stafa Ø{h.StDia}/{Num.Cm5(h.StS)})", "EC2 6.2.3", $"{h.V:0.0} kN", $"≤ {h.VRd:0.0} kN", h.V <= h.VRd + 0.05, "tra rreth hapjes"));
        }
        if (pn.Cross && pn.Dirs.Any(d => d.Ends.Count(e => e == JoistEnd.Edge) >= 1))
            pn.Warnings.Add("qoshet me dy skaje monolite: Ø8/20 sipër dhe poshtë në 0.2·lx (EC2 9.3.1.3) – në rrjetën e shtresës");
    }

    // ------------------------------------------------------------------------------------------------------------
    // tipet dhe hekurat
    // ------------------------------------------------------------------------------------------------------------

    static string DirSig(JoistDir d)
    {
        // pasqyra (skaj–vazhd. = vazhd.–skaj) është i njëjti tip
        string a = $"{d.EndName(0)}|{d.TopText(0)}|{d.Band[0]:0}", b = $"{d.EndName(1)}|{d.TopText(1)}|{d.Band[1]:0}";
        if (string.CompareOrdinal(a, b) > 0) (a, b) = (b, a);
        return $"{Math.Round(d.Ln / 50)}:{d.BotText}:{d.TieDia}:{a}:{b}:{d.DistRibs}:{d.StText}";
    }

    static void Group(JoistFloor jf)
    {
        int n = 0;
        foreach (var pn in jf.Panels.OrderByDescending(x => x.Cross ? 0 : 1).ThenBy(x => -x.C.Y).ThenBy(x => x.C.X))
        {
            pn.Sig = (pn.Cross ? "K" : "N") + string.Join("/", pn.Dirs.Concat(pn.Zones).Select(DirSig)) + $"/{pn.MeshDia}/{pn.Spec}{(pn.S.Concrete.Length > 0 ? "/" + pn.S.Concrete : "")}";
            var t = jf.Types.FirstOrDefault(x => x.Rep.Sig == pn.Sig);
            if (t is null) { t = new JoistType { Mark = $"TR{++n}" }; jf.Types.Add(t); }
            t.Panels.Add(pn);
            pn.Type = t.Mark;
        }
    }

    static double Lbd(Urim r, double d) => Math.Max(Num.Up(Eurocode.LbRqd(d, r.Fck, r.Fyk), 50), 40 * d);

    /// <summary>
    /// Shufrat e brinjës në prerjen gjatësore (x nga faqja e majtë e mbështetjes, z nga faqja e poshtme e soletës):
    /// Poz. 2 shtesa poshtë (drejt, 10Ø në mbështetje; e derdhur në vend: L me këmbë lart te skajet), Poz. 3 lidhëse poshtë
    /// (vazhdim: 2·max(lbd, 0.15·l) + tra; skaj: L me këmbë 10Ø lart, lbd nga faqja), Poz. 4 sipër (vazhdim: mbi tra, max(0.25·l, brezi + lbd)
    /// nga faqja; skaj: 0.2·l me këmbë poshtë h − 2c). End = −1 për shufrat e hapësirës, 0/1 për ato të mbështetjes.
    /// </summary>
    public static List<(int Poz, string Name, int N, int Dia, List<P2> Path, int End)> RibBars(Urim r, JoistPanel pn, JoistDir dr, double cover = 25)
    {
        if (dr.Zone) return new() { (4, "sipër te cepi i lirë", dr.Top[1 - dr.Tip].N, dr.Top[1 - dr.Tip].D, ZoneBar(r, pn, dr, cover), 1 - dr.Tip) };
        if (!r.JoistPrecast) return CastBars(r, pn, dr, cover);
        var res = new List<(int, string, int, int, List<P2>, int)>();
        double h = pn.H, c = cover, ln = dr.Ln, leg = h - 2 * c - 10;
        double zb = c + Math.Max(dr.DiaBase, dr.DiaBot) / 2.0 + (dr.Second ? pn.Dirs[0].DiaMax : 0);
        double In(int k) => Math.Max(0, dr.T[k] - 30);
        if (dr.NBot > 0)
        {
            double anc = Math.Max(10 * dr.DiaBot, 100);
            var pb = new List<P2>();
            bool l0 = !r.JoistPrecast && dr.Ends[0] == JoistEnd.Edge && dr.T[0] > 0, l1 = !r.JoistPrecast && dr.Ends[1] == JoistEnd.Edge && dr.T[1] > 0;
            double xa = l0 ? -In(0) : -Math.Min(anc, In(0)), xb = ln + (l1 ? In(1) : Math.Min(anc, In(1)));
            if (l0) pb.Add(new P2(xa, zb + leg));
            pb.Add(new P2(xa, zb)); pb.Add(new P2(xb, zb));
            if (l1) pb.Add(new P2(xb, zb + leg));
            res.Add((2, "shtesë poshtë", dr.NBot, dr.DiaBot, pb, -1));
        }
        double zt = h - c - 8 - Math.Max(dr.Top[0].D, dr.Top[1].D) / 2.0;
        double zTie = zb + Math.Max(dr.DiaBase, dr.DiaBot) / 2.0 + dr.TieDia / 2.0;
        double lmax(int k) => Math.Max(dr.L, dr.LnNb[k] + h);
        for (int k = 0; k < 2; k++)
        {
            if (dr.Ends[k] == JoistEnd.Free) continue;
            double sg = k == 0 ? -1 : 1, x0 = k == 0 ? 0 : ln;
            if (dr.Ends[k] == JoistEnd.Cont)
            {
                double lt = Math.Max(Lbd(r, dr.TieDia), 0.15 * lmax(k));
                res.Add((3, "lidhëse poshtë", 1, dr.TieDia, new List<P2> { new(x0 - sg * lt, zTie), new(x0 + sg * (dr.T[k] + lt), zTie) }, k));
                if (dr.Top[k].N == 0) continue;
                double into = Math.Max(0.25 * lmax(k), dr.Band[k] + Lbd(r, dr.Top[k].D));
                res.Add((4, "sipër vazhd.", dr.Top[k].N, dr.Top[k].D, new List<P2> { new(x0 - sg * into, zt), new(x0 + sg * (dr.T[k] + into), zt) }, k));
            }
            else
            {
                double xs = x0 + sg * In(k), lt = Lbd(r, dr.TieDia);
                res.Add((3, "lidhëse skaj", 1, dr.TieDia, new List<P2> { new(xs, zTie + 10 * dr.TieDia), new(xs, zTie), new(x0 - sg * lt, zTie) }, k));
                if (dr.Top[k].N == 0) continue;
                double into = Math.Max(0.2 * dr.L, dr.Band[k] + Lbd(r, dr.Top[k].D));
                res.Add((4, "sipër skaj", dr.Top[k].N, dr.Top[k].D, new List<P2> { new(xs, zt - leg), new(xs, zt), new(x0 - sg * into, zt) }, k));
            }
        }
        return res;
    }

    /// <summary>
    /// Brinja e derdhur në vend (Objekti D K.29): 2Ø poshtë nga mbështetja në mbështetje (te vazhdimi mbivendosen me ato të fqinjit mbi tra, te
    /// skaji këmbë lart) dhe 2Ø sipër për çdo mbështetje, nga mesi i hapësirës në mes të tjetrës (mbivendosja në mes, ku momenti
    /// negativ është zero); te skaji këmbë poshtë, te konsoli deri në majë me këmbë poshtë.
    /// </summary>
    static List<(int Poz, string Name, int N, int Dia, List<P2> Path, int End)> CastBars(Urim r, JoistPanel pn, JoistDir dr, double c)
    {
        var res = new List<(int, string, int, int, List<P2>, int)>();
        double h = pn.H, ln = dr.Ln, st = dr.StDia, leg = h - 2 * c - 10, tipX = 30;
        bool second = dr.Second;
        double Lap(double d) => Num.Up(r.Lap(d), 50);
        double In(int k) => Math.Max(0, dr.T[k] - 30);
        if (dr.NBot > 0)
        {
            double z = c + st + dr.DiaBot / 2.0 + (second ? pn.Dirs[0].DiaBot : 0);
            bool up0 = dr.Ends[0] == JoistEnd.Edge && dr.T[0] > 0, up1 = dr.Ends[1] == JoistEnd.Edge && dr.T[1] > 0;
            double Ext(int k) => dr.Ends[k] switch { JoistEnd.Free => -tipX, JoistEnd.Edge => In(k), _ => dr.T[k] / 2 + Lap(dr.DiaBot) / 2 };
            var pb = new List<P2>();
            if (up0) pb.Add(new P2(-Ext(0), z + leg));
            pb.Add(new P2(-Ext(0), z)); pb.Add(new P2(ln + Ext(1), z));
            if (up1) pb.Add(new P2(ln + Ext(1), z + leg));
            res.Add((2, "poshtë", dr.NBot, dr.DiaBot, pb, -1));
        }
        double zt(int dia) => h - c - st - dia / 2.0 - (second ? Math.Max(pn.Dirs[0].Top[0].D, pn.Dirs[0].Top[1].D) : 0);
        bool one = dr.Ends[0] == JoistEnd.Edge && dr.Ends[1] == JoistEnd.Edge && ln + In(0) + In(1) + 2 * leg <= r.MaxBarLength;
        if (one && dr.Top.All(t => t.N > 0))
        {
            // dy skaje: një shufër e tërë me këmbë poshtë në të dy trarët
            var t = dr.Top[0].N * Urim.Area(dr.Top[0].D) >= dr.Top[1].N * Urim.Area(dr.Top[1].D) ? dr.Top[0] : dr.Top[1];
            double z = zt(t.D);
            res.Add((4, "sipër", t.N, t.D, new List<P2> { new(-In(0), z - leg), new(-In(0), z), new(ln + In(1), z), new(ln + In(1), z - leg) }, 0));
            return res;
        }
        for (int k = 0; k < 2; k++)
        {
            if (dr.Ends[k] == JoistEnd.Free || dr.Top[k].N == 0) continue;
            var (n, d) = dr.Top[k];
            double sg = k == 0 ? -1 : 1, x0 = k == 0 ? 0 : ln, z = zt(d), lap = Lap(d);
            var path = new List<P2>();
            // ana e jashtme
            if (dr.Ends[k] == JoistEnd.Edge) { path.Add(new P2(x0 + sg * In(k), z - leg)); path.Add(new P2(x0 + sg * In(k), z)); }
            else
            {
                double o = dr.T[k] + (dr.NbTip[k] ? dr.LnNb[k] - tipX : dr.LnNb[k] > 0 ? dr.LnNb[k] / 2 + lap / 2 : Math.Max(0.25 * dr.L, Lbd(r, d)));
                if (dr.NbTip[k]) path.Add(new P2(x0 + sg * o, z - leg));
                path.Add(new P2(x0 + sg * o, z));
            }
            // ana e panelit: deri në majë te konsoli, përndryshe gjysmë mbivendosjeje përtej mesit
            if (dr.Tip >= 0) { double e = x0 - sg * (ln - tipX); path.Add(new P2(e, z)); path.Add(new P2(e, z - leg)); }
            else path.Add(new P2(x0 - sg * (ln / 2 + lap / 2), z));
            res.Add((4, dr.Ends[k] == JoistEnd.Edge ? "sipër skaj" : "sipër mbi tra", n, d, path, k));
        }
        return res;
    }

    /// <summary>Stafa e mbyllur (b × h jashtë–jashtë, mm) me grepa 135° (10Ø): gjatësia si te trarët.</summary>
    public static double StirrupLen(Urim r, double b, double h, int dia) => Num.Up(2 * (b + h) + 2 * r.StirrupHook(dia), 50);
    /// <summary>Boshti i shufrës së stafës b×h (jashtë–jashtë), për skicën e tabelës: tabela i shton vetë Ø-në.</summary>
    public static List<P2> StirrupAxis(double b, double h, double dia) => new() { new(0, 0), new(b - dia, 0), new(b - dia, h - dia), new(0, h - dia) };
    /// <summary>Përmasat jashtë–jashtë të stafës së brinjës, të brinjës shpërndarëse dhe të brezit (mm).</summary>
    public static (double B, double H) StirrupBox(double width, JoistPanel pn, double cover = 25) => (width - 2 * cover, pn.H - 2 * cover);
    static string StirrupKey(string what, double b, double h, int dia) => $"stafë {what}|{dia}|{b:0}x{h:0}";
    public static int NrOf(JoistFloor jf, string what, double width, JoistPanel pn, int dia)
    {
        var (b, h) = StirrupBox(width, pn);
        return jf.Bars.FirstOrDefault(x => x.Key == StirrupKey(what, b, h, dia))?.Nr ?? 0;
    }
    public const string Rib = "e brinjës", Dist = "e brinjës shpërndarëse", TipBand = "e brezit";

    /// <summary>Skaji i panelit fqinj mbi të njëjtën mbështetje, kur edhe ai ka këtë panel si fqinj; null kur fqinji (më i gjerë) shikon një panel tjetër.</summary>
    static (JoistPanel Pn, JoistDir Dr, int K)? Across(JoistFloor jf, JoistPanel pn, JoistDir dr, int k)
    {
        if (dr.Ends[k] != JoistEnd.Cont || dr.Nb[k] < 0) return null;
        var nb = jf.Panels[dr.Nb[k]]; if (nb.Dirs.FirstOrDefault(x => Math.Abs(x.W.Dot(dr.W)) > 0.9) is not { } nd) return null;
        int kk = nd.Nb[0] == pn.Index ? 0 : nd.Nb[1] == pn.Index ? 1 : -1; return kk < 0 ? null : (nb, nd, kk);
    }

    /// <summary>
    /// Shufrat mbi një mbështetje të përbashkët numërohen një herë: nga paneli me numrin më të vogël, për brinjët e veta që nuk i numëron një
    /// panel tjetër përballë; paneli që e shikon fqinjin pa u parë prej tij numëron të vetat. 0 brinjë = i numëron paneli By.
    /// </summary>
    static (int Ribs, (JoistPanel Pn, JoistDir Dr, int K)? By) OwnRibs(JoistFloor jf, JoistPanel pn, JoistDir dr, int k)
    {
        if (dr.Zone || dr.Ends[k] != JoistEnd.Cont) return (dr.Ribs, null);
        var o = Across(jf, pn, dr, k); if (o is { } q && q.Pn.Index < pn.Index) return (0, o);
        (JoistPanel Pn, JoistDir Dr, int K)? big = null;
        double side = k == 0 ? -1 : 1; int rest = dr.Ribs;
        foreach (var x in jf.Panels.Where(x => x != pn))
            foreach (var d in x.Dirs.Where(d => Math.Abs(d.W.Dot(dr.W)) > 0.9))
                for (int j = 0; j < 2; j++) if (d.Nb[j] == pn.Index && Across(jf, x, d, j) is null && (d.Face[j] - dr.Face[1 - k]).Dot(dr.W) * side > 0.6 * dr.Ln)
                    { rest -= d.Ribs; if (big is not { } g || d.Ribs > g.Dr.Ribs) big = (x, d, j); }
        rest = Math.Max(rest, o is { } m ? Math.Min(m.Dr.Ribs, dr.Ribs) : 0); return (rest, rest > 0 ? null : big);
    }

    /// <summary>
    /// Shufrat e një brinje me numrat e tabelës (për fletën). Mbi mbështetjen që e numëron fqinji vizatohet shufra e tij, e njëjta që është
    /// në tabelë, edhe kur dritat e dy paneleve ndryshojnë.
    /// </summary>
    public static List<(int Poz, string Name, int N, int Dia, List<P2> Path, int End, int Nr)> RibBarsNumbered(Urim r, JoistFloor jf, JoistPanel pn, JoistDir dr) =>
        RibBars(r, pn, dr).Select(x =>
        {
            int Nr(string key) => jf.Bars.FirstOrDefault(b => b.Key == key)?.Nr ?? 0;
            if (x.End >= 0 && OwnRibs(jf, pn, dr, x.End).By is { } o)
            {
                var own = RibBars(o.Pn.R, o.Pn, o.Dr).FirstOrDefault(b => b.Poz == x.Poz && b.End == o.K);
                if (own.Path is { } pth)
                {
                    double a = o.K == 0 ? -1 : 1, xa = o.K == 0 ? 0 : o.Dr.Ln, b = x.End == 0 ? -1 : 1, xb = x.End == 0 ? 0 : dr.Ln;
                    return (own.Poz, own.Name, own.N, own.Dia, pth.Select(q => new P2(xb + b * (dr.T[x.End] - a * (q.X - xa)), q.Y)).ToList(), x.End, Nr(BarKey(own.Poz, own.Name, own.Dia, pth, o.Dr, o.Pn)));
                }
            }
            return (x.Poz, x.Name, x.N, x.Dia, x.Path, x.End, Nr(BarKey(x.Poz, x.Name, x.Dia, x.Path, dr, pn)));
        }).ToList();

    static string Dirw(JoistPanel pn, JoistDir dr) => pn.Cross ? (dr.First ? " X" : " Y") : "";

    static string BarKey(int poz, string name, int dia, List<P2> path, JoistDir dr, JoistPanel pn)
    {
        double len = Num.Up(PathLen(path), 50);
        return $"Poz. {poz} {name}|{dia}|{len}|{SegText(Canon(path), len)}";
    }

    /// <summary>Shufra me këmbë vetëm në njërën anë dhe pasqyra e saj janë e njëjta shufër: drejtimi me segmentin e shkurtër në fillim.</summary>
    static List<P2> Canon(List<P2> path)
    {
        if (path.Count < 3) return path;
        double first = (path[1] - path[0]).Len, last = (path[^1] - path[^2]).Len;
        return first <= last + 1 ? path : Enumerable.Reverse(path).Select(q => new P2(-q.X, q.Y)).ToList();
    }

    /// <summary>Segmentet në cm që mblidhen saktë në L (e rrumbullakosur në 5 cm): diferenca shkon te segmenti më i gjatë.</summary>
    static string SegText(List<P2> path, double len)
    {
        var cm = Enumerable.Range(1, path.Count - 1).Select(i => (int)Math.Round((path[i] - path[i - 1]).Len / 10)).ToArray();
        int diff = (int)Math.Round(len / 10) - cm.Sum(), im = Array.IndexOf(cm, cm.Max());
        cm[im] += diff;
        return string.Join("+", cm);
    }

    static double PathLen(List<P2> pts) { double s = 0; for (int i = 1; i < pts.Count; i++) s += (pts[i] - pts[i - 1]).Len; return s; }

    static void Bars(Urim r, JoistFloor jf)
    {
        var map = new Dictionary<string, PitBar>();
        void Add(string key, string name, int dia, double spacing, int count, List<P2> path, string note)
        {
            path = Canon(path);
            double len = Num.Up(PathLen(path), 50);
            string text = SegText(path, len);
            if (len > r.MaxBarLength)
            {
                double lap = Num.Up(r.Lap(dia), 50);
                int np = (int)Math.Ceiling((len - lap) / (r.MaxBarLength - lap));
                len = Num.Up((len + (np - 1) * lap) / np, 50); count *= np;
                path = new List<P2> { new(0, 0), new(len, 0) };
                text = Num.Cm(len);
                note = (note.Length > 0 ? note + ", " : "") + $"{np} copa, mbivendosje {Num.Cm(lap)}";
            }
            if (map.TryGetValue(key, out var b)) { b.Count += count; return; }
            map[key] = new PitBar
            {
                Key = key, Name = name, Shape = path.Count > 2 ? "e përkulur" : "drejt", Role = BarRole.Long, Dia = dia, Spacing = spacing, Count = count, Length = len,
                Path = path, Text = text, Note = note, Sketch = Edit.DrawnBars.ProfileSketch(path, false),
            };
        }
        void Stirrup(string what, double width, JoistPanel pn, int dia, double spacing, int count)
        {
            if (count <= 0) return;
            var (b, h) = StirrupBox(width, pn);
            string key = StirrupKey(what, b, h, dia);
            if (map.TryGetValue(key, out var x)) { x.Count += count; return; }
            var o = new List<P2> { new(0, 0), new(b, 0), new(b, h), new(0, h) };
            map[key] = new PitBar { Key = key, Name = "Poz. 7 stafë " + what, Shape = "stafe", Role = BarRole.Stirrup, Dia = dia, Spacing = spacing, Count = count, Length = StirrupLen(r, b, h, dia), Path = o, Sketch = StirrupAxis(b, h, dia), Text = $"{Num.Cm5(b)}×{Num.Cm5(h)}", Note = "stafë " + what };
        }
        foreach (var pn in jf.Panels)
        {
            foreach (var dr in pn.Dirs)
            {
                if (dr.StDia > 0) Stirrup(Rib, pn.Bw, pn, dr.StDia, dr.StS, dr.StX.Count * dr.Ribs);
                if (dr.Tip >= 0 && !pn.R.JoistPrecast && pn.R.JoistTipBand > 0)
                {
                    // brezi në majën e konsolës: 3Ø12 poshtë + 3Ø12 sipër, stafa Ø8/20
                    double lb = Num.Up(dr.Across, 50);
                    Add($"brez majë|{lb}", "Poz. 8 brezi i majës", 12, 0, 6, new List<P2> { new(0, 0), new(lb, 0) }, "3Ø12 poshtë + 3Ø12 sipër");
                    Stirrup(TipBand, pn.R.JoistTipBand, pn, 8, 200, (int)Math.Floor((dr.Across - 100) / 200) + 1);
                }
                foreach (var (poz, name, n, dia, path, end) in RibBars(pn.R, pn, dr))
                {
                    int ribs = end >= 0 ? OwnRibs(jf, pn, dr, end).Ribs : dr.Ribs; if (ribs <= 0) continue;
                    Add(BarKey(poz, name, dia, path, dr, pn), $"Poz. {poz} {name}", dia, 0, n * ribs, path, $"{n} për brinjë");
                }
                if (dr.DistRibs > 0)
                {
                    double ld = Num.Up(dr.Across + 2 * Math.Min(250, Math.Max(dr.T[0], 250)), 50);
                    var pth = new List<P2> { new(0, 0), new(ld, 0) };
                    if (pn.R.JoistPrecast)
                    {
                        Add($"Poz. 6 poshtë|{ld}", "Poz. 6 shpërndarëse poshtë", 12, 0, 2 * dr.DistRibs, pth, "2Ø12 poshtë");
                        Add($"Poz. 6 sipër|{ld}", "Poz. 6 shpërndarëse sipër", 12, 0, dr.DistRibs, pth, "1Ø12 sipër");
                    }
                    else
                    {
                        Add($"Poz. 6|{ld}", "Poz. 6 shpërndarëse", 12, 0, 4 * dr.DistRibs, pth, "2Ø12 poshtë + 2Ø12 sipër");
                        Stirrup(Dist, pn.R.JoistDistWidth, pn, dr.StDia, pn.R.JoistStirrupSpacing, dr.DistRibs * ((int)Math.Floor((dr.Across - 100) / pn.R.JoistStirrupSpacing) + 1));
                    }
                }
            }
            foreach (var z in pn.Zones)
                foreach (var (poz, name, n, dia, path, _) in RibBars(pn.R, pn, z)) Add(BarKey(poz, name, dia, path, z, pn), $"Poz. {poz} {name}", dia, 0, n * z.Ribs, path, $"{n} për brinjë");
            // kanalet: brinja tërthore në buzë të hapjes
            foreach (var h in pn.Heads)
            {
                var bar = HeadBar(pn, h); double len = HeadLen(pn, h);
                if (h.Dia == 12) Add(HeadKey(12, len, ""), "Poz. 9 tërthore te hapja", 12, 0, 4, bar, "2Ø12 poshtë + 2Ø12 sipër");
                else { Add(HeadKey(h.Dia, len, "poshtë"), "Poz. 9 tërthore te hapja, poshtë", h.Dia, 0, 2, bar, $"2Ø{h.Dia} poshtë"); Add(HeadKey(12, len, "sipër"), "Poz. 9 tërthore te hapja, sipër", 12, 0, 2, bar, "2Ø12 sipër"); }
                Stirrup(HeadStirrup(jf, h), h.Wd, pn, h.StDia, h.StS, HeadStirrups(h));
            }
            // rrjeta e shtresës: të dy drejtimet, hyn 20 cm në trarë
            double lx = pn.Box.W + 400, ly = pn.Box.H + 400;
            Add($"Poz. 5 X|{pn.MeshDia}|{Num.Up(lx, 50)}", "Poz. 5 rrjeta X", pn.MeshDia, pn.MeshS, (int)Math.Ceiling((Math.Floor(pn.Box.H / pn.MeshS) + 1) * pn.Part01), new List<P2> { new(0, 0), new(lx, 0) }, "");
            Add($"Poz. 5 Y|{pn.MeshDia}|{Num.Up(ly, 50)}", "Poz. 5 rrjeta Y", pn.MeshDia, pn.MeshS, (int)Math.Ceiling((Math.Floor(pn.Box.W / pn.MeshS) + 1) * pn.Part01), new List<P2> { new(0, 0), new(ly, 0) }, "");
        }
        int nr = 1;
        foreach (var b in map.Values.OrderBy(b => b.Name).ThenByDescending(b => b.Dia).ThenByDescending(b => b.Length))
        { b.Nr = nr++; jf.Bars.Add(b); }
    }
}
