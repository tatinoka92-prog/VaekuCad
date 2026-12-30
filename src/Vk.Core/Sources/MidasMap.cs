using System.Text.Json;
using Vk.Core.Analysis;

namespace Vk.Core.Sources;

/// <summary>
/// Cili element i projektit është cili numër te MIDAS (midas_elementet.json te dosja e projektit, edhe brenda .vaeku). Shkruhet pasi modeli u
/// dërgua: me të forcat kthehen te i njëjti element, edhe te ata që u vizatuan nga zero.
/// </summary>
public sealed class MidasMap
{
    public const string FileName = "midas_elementet.json";

    public DateTime When { get; set; }
    /// <summary>Skedari .mgbx që u ruajt; bosh = nuk u ruajt.</summary>
    public string File { get; set; } = "";
    public int Nodes { get; set; }
    public int Elements { get; set; }
    public bool Analysed { get; set; }
    /// <summary>Shufrat e një kolone ose trari, me radhë nga P1 te P2.</summary>
    public Dictionary<string, List<int>> Bars { get; set; } = new();
    /// <summary>Pllakat e një soletë ose muri.</summary>
    public Dictionary<string, List<int>> Plates { get; set; } = new();
    /// <summary>Prerjet e çdo muri ku merren forcat e pllakave të tij (<see cref="WallCut"/>); bosh te dërgimet e mëparshme.</summary>
    public Dictionary<string, List<WallCut>> Cuts { get; set; } = new();
    /// <summary>Dy faqet e çdo arkitre mbi hapjet e mureve (<see cref="LintelCut"/>); <see cref="Spanning"/>: dërgimi i di, edhe kur s'ka asnjë hapje.</summary>
    public Dictionary<string, List<LintelCut>> Lintels { get; set; } = new();
    public bool Spanning { get; set; }
    /// <summary>Dërgimi i di prerjet e mureve, edhe kur s'ka asnjë mur.</summary>
    public bool Cutting { get; set; }
    /// <summary>Pllakat e çdo solete dhe radieri ku merren momentet, dhe mostra me të cilën provohet tabela e tyre.</summary>
    public Dictionary<string, SlabPlates> Slabs { get; set; } = new();
    public List<SlabProbe> Probes { get; set; } = new();
    /// <summary>Dërgimi i njeh pllakat e soletave; false te versionet që nuk i kërkonin momentet e tyre.</summary>
    public bool Slabbing { get; set; }
    /// <summary>Kombinimet e dërguara: emri dhe lloji (SGJK, SGJP, SIZ).</summary>
    public Dictionary<string, string> Combos { get; set; } = new();
    /// <summary>Ku bie çdo shufër e një elementi: largësia nga P1 (mm; te kolona lartësia) e dy skajeve të saj, dy vlera për shufër.</summary>
    public Dictionary<string, List<double>> At { get; set; } = new();
    /// <summary>Shufrat që te MIDAS shkojnë nga P2 te P1: skaji I i tyre është ai më larg P1.</summary>
    public List<int> Back { get; set; } = new();
    /// <summary>Nyja e poshtme dhe e sipërme e çdo kolone: prej tyre dalin zhvendosjet e kateve.</summary>
    public Dictionary<string, int[]> Ends { get; set; } = new();
    /// <summary>Rastet e dërguara: emri dhe tipi (D, L, S, W, E; RS për spektrin).</summary>
    public Dictionary<string, string> Cases { get; set; } = new();
    /// <summary>Faktorët e çdo kombinimi: kombinimi → rasti → faktori.</summary>
    public Dictionary<string, Dictionary<string, double>> Factors { get; set; } = new();
    /// <summary>Shuma e ngarkesës së çdo rasti statik siç u dërgua (kN: X, Y, Z; poshtë = negative), me peshën vetjake te G1.</summary>
    public Dictionary<string, double[]> Sums { get; set; } = new();
    /// <summary>Nyjet e mbështetura: shuma e reaksioneve të tyre krahasohet me <see cref="Sums"/>.</summary>
    public List<int> Base { get; set; } = new();
    /// <summary>Nyja e kokës së çdo pilote: reaksioni i saj është ngarkesa e pilotës.</summary>
    public Dictionary<string, int> Piles { get; set; } = new();
    public bool Piling { get; set; }
    /// <summary>Spektri i dërguar (perioda, Sd/g) dhe perioda e përafërt e forcave të përdredhjes rastësore (<see cref="StructModel.TwistT"/>).</summary>
    public List<double[]> Spectrum { get; set; } = new();
    public double TwistT { get; set; }
    /// <summary>Drejtimi i EX, WX dhe TX: gradë nga X i planit (<see cref="StructModel.Axis"/>).</summary>
    public double Axis { get; set; }
    /// <summary>Pesha sizmike e çdo kati siç u dërgua: kuota (mm) dhe G + ψ2·Q (kN), <see cref="StructModel.Tiers"/>.</summary>
    public List<double[]> Tiers { get; set; } = new();
    /// <summary>Forma e çdo elementi kur u dërgua (<see cref="ShapeOf"/>): prej saj dihet çfarë ndryshoi pas analizës.</summary>
    public Dictionary<string, string> Shapes { get; set; } = new();
    /// <summary>Ngarkesat, sizmika dhe betoni me të cilat u bë analiza (<see cref="BasisOf"/>).</summary>
    public string Basis { get; set; } = "";
    /// <summary>Shenja e modelit që u dërgua (<see cref="PrintOf"/>); bosh te dërgimet e vjetra.</summary>
    public string Print { get; set; } = "";
    /// <summary>Faktori i sjelljes q dhe rëndësia γI e spektrit të dërguar.</summary>
    public double Q { get; set; } = 1;
    public double GammaI { get; set; } = 1;

    public static MidasMap Of(StructModel m, VkProject p, DateTime when, Rules.Urim? rules = null)
    {
        var r = (rules ?? Rules.Urim.Default).For(p.Info); var res = new MidasMap { When = when, Nodes = m.Nodes.Count, Elements = m.Bars.Count + m.Plates.Count, Q = Math.Max(1, r.SpectrumQ), GammaI = r.ImportanceI, Basis = BasisOf(p, r), Print = PrintOf(m), TwistT = Math.Round(m.TwistT, 4), Axis = m.Axis, Tiers = m.Tiers.Select(x => new[] { x.Z, x.W }).ToList(), Spectrum = m.Spectrum.Select(x => new[] { x.T, x.Sd }).ToList() }; var el = p.Elements.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var g in m.Bars.GroupBy(b => b.Elem))
        {
            P3 o = el.TryGetValue(g.Key, out var e) ? e.P1 : m.At(g.First().A); var bars = g.OrderBy(b => (m.At(b.A) - o).Len + (m.At(b.B) - o).Len).ToList(); res.Bars[g.Key] = bars.Select(b => b.Id).ToList();
            bool col = g.First().Cat == Cat.Column; if (col) res.Ends[g.Key] = new[] { bars[0].A, bars[^1].B };
            // trau i drejtë: projeksioni mbi aksin (nyja mund të jetë jashtë skajit fizik, te mesi i kolonës); trau me hark: gjatësia e mbledhur
            var u = e is null || e.Path is { Count: > 2 } ? default : (e.P2 - e.P1).XY.Unit; double sum = 0; var at = res.At[g.Key] = new();
            foreach (var b in bars)
            {
                P3 a = m.At(b.A), z = m.At(b.B); bool back = !col && (z - o).Len < (a - o).Len; if (back) { (a, z) = (z, a); res.Back.Add(b.Id); }
                if (col) { at.Add(Math.Round(a.Z - o.Z, 1)); at.Add(Math.Round(z.Z - o.Z, 1)); }
                else if (u.Len > 0.5) { at.Add(Math.Round((a - o).XY.Dot(u), 1)); at.Add(Math.Round((z - o).XY.Dot(u), 1)); }
                else { at.Add(Math.Round(sum, 1)); at.Add(Math.Round(sum += (z - a).XY.Len, 1)); }
            }
        }
        foreach (var g in m.Plates.GroupBy(b => b.Elem)) res.Plates[g.Key] = g.Select(b => b.Id).ToList(); res.Cuts = WallCut.Of(m); res.Lintels = LintelCut.Of(m); res.Slabs = SlabPlates.Of(m); res.Probes = SlabProbe.Of(m); res.Piles = new(m.PileNodes); res.Cutting = res.Slabbing = res.Piling = res.Spanning = true;
        foreach (var c in m.Combos) { res.Combos[c.Name] = c.Kind; if (c.Kind != "MBESHTJELLESE") res.Factors[c.Name] = c.Parts.GroupBy(x => x.Case).ToDictionary(x => x.Key, x => x.Sum(y => y.F)); }
        foreach (var c in m.Cases) res.Cases[c.Name] = c.Type; if (m.Spectrum.Count > 0) res.Cases["EX"] = res.Cases["EY"] = "RS";
        var at0 = m.NodeLoads.ToLookup(x => x.Key.Case, x => x.Value); foreach (var c in m.Cases) res.Sums[c.Name] = new[] { at0[c.Name].Sum(v => v.X), at0[c.Name].Sum(v => v.Y), -(c.Name == "G1" ? m.ModelWeight : m.Total(c.Name)) }.Select(v => Math.Round(v, 2)).ToArray();
        res.Base = Feet(m); foreach (var e in p.Elements) res.Shapes[e.Id] = ShapeOf(e); return res;
    }

    /// <summary>Çdo gjë e një elementi që ndikon te analiza: vendi, përmasat, forma dhe betoni i tij.</summary>
    /// <param name="old">Si e shkruanin versionet para <see cref="V2"/>: pa llojin e soletës.</param>
    public static string ShapeOf(Element e, bool old = false)
    {
        static string N(double v) => Math.Round(v).ToString("0", System.Globalization.CultureInfo.InvariantCulture); static string P(P3 q) => $"{N(q.X)},{N(q.Y)},{N(q.Z)}";
        string s = $"{e.Cat} {N(e.B)}x{N(e.H)} {P(e.P1)} {P(e.P2)} {N(e.Angle * 180 / Math.PI)} {e.Material}"; if (e.Outline.Count > 0) s += " " + string.Join(" ", e.Outline.Select(P)); foreach (var h in e.Holes) s += " | " + string.Join(" ", h.Select(P));
        if (e.Path is { Count: > 0 } w) s += " ~ " + string.Join(" ", w.Select(P)); if (e.Profile is { } f) s += $" {f.Kind} " + string.Join(" ", f.Outline.Select(q => $"{N(q.X)},{N(q.Y)}")); foreach (var x in e.Openings) s += $" [{N(x.Offset)} {N(x.Width)} {N(x.Sill)} {N(x.Head)}]"; if (e.Joist is { } j) s += " trav " + JsonSerializer.Serialize(j, VkJson.Options);
        // lloji i soletës ndërron modelin edhe kur kontura dhe trashësia mbeten; kokat dhe themelet i njeh vetë programi, prandaj nuk shkruhen
        if (!old && e.Cat == Cat.Slab && Drawing.PlanSheet.KindOf(e) is var kind && kind is not (Drawing.SlabKind.Solid or Drawing.SlabKind.Other or Drawing.SlabKind.Cap or Drawing.SlabKind.Footing or Drawing.SlabKind.Raft or Drawing.SlabKind.Pit)) s += $" lloji {kind}";
        return s.Length <= 64 ? s : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(s)))[..24];
    }

    /// <summary>Ngarkesat e vizatuara dhe vlerat e rregullave që hyjnë te modeli i analizës.</summary>
    public static string BasisOf(VkProject p, Rules.Urim r) => V2 + Hash(OldBasis(p, r) + JsonSerializer.Serialize(new { r.SpectrumTB, r.SpectrumTC, r.SpectrumTD, r.WaterDepth, r.SoilK0, r.SoilGamma, r.Surcharge, r.SoilSeismic, r.MeshStep, r.AnalyticMerge, r.DefaultSlab, r.JoistRib, r.JoistBlock, r.JoistTopping, r.JoistBrick, r.JoistBrickG, r.JoistDiaphragm, Axis = Math.Round(StructModel.AxisOf(p), 1) }, VkJson.Options));
    /// <summary>Fillimi i <see cref="Basis"/> kur mbulon edhe ujin, dheun, qoshet e spektrit, rrjetën dhe travetat e rregullave.</summary>
    const string V2 = "2:";
    static string Hash(string s) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(s)))[..24];
    static string OldBasis(VkProject p, Rules.Urim r)
    {
        string s = JsonSerializer.Serialize(new { p.Loads, p.Midas, r.Concrete, r.SlabG2, r.SlabQ, r.SlabEdgeG, r.SlabQOther, r.SlabQPool, r.SlabPartition, r.SlabLineFactor, r.RampFinish, r.RampLive, r.StairFinish, r.StairLive, r.MasonryG, r.AeratedG, r.PlasterG, r.DrywallG, r.FacadeG, r.SeismicAg, r.GroundType, r.SpectrumQ, r.ImportanceI, r.SnowS, r.WindVb, r.WindTerrain, r.SoilKs, r.CrackedE }, VkJson.Options);
        // pilotat hyjnë vetëm kur projekti i ka: dërgimet e vjetra pa to mbeten të vlefshme
        if (p.Of(Cat.Foundation).Any(Rules.PileDesign.IsPile)) s += Num.F(r.PileCap(600, r.PileLength) / Math.Max(1, r.PileSettle), "0.###") + "|" + Num.F(r.PileLength);
        return Hash(s);
    }

    /// <summary>
    /// Shenja e gjithë modelit: gjeometria, seksionet, ngarkesat, mbështetjet, spektri dhe kombinimet, me vendin e nyjeve në vend të numrit të tyre. Dy modele
    /// të njëjta kanë të njëjtën shenjë edhe kur elementet kanë ndërruar radhën; çdo ndryshim që arrin te tabelat e MIDAS-it e ndërron.
    /// </summary>
    public static string PrintOf(StructModel m)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture; string R(double v, int n) => (Math.Round(v + 1e-7, n) is var x && x == 0 ? 0 : x).ToString("0.###", inv);       // 1e-7: gjysma e saktë nuk rrumbulloset herë lart, herë poshtë
        var at = new string[m.Nodes.Count + 1]; foreach (var n in m.Nodes) at[n.Id] = $"{R(n.P.X, 0)},{R(n.P.Y, 0)},{R(n.P.Z, 0)}"; string Pts(IEnumerable<int> l) => string.Join(" ", l.Select(n => at[n]).OrderBy(x => x, StringComparer.Ordinal));
        var sec = m.Sections.ToDictionary(x => x.Id, x => $"{x.Round} {R(x.H, 0)}x{R(x.B, 0)}"); var thk = m.Thicknesses.ToDictionary(x => x.Id, x => R(x.T, 1)); var mat = m.Materials.ToDictionary(x => x.Id, x => $"{x.Class} {R(x.E, 0)} {R(x.Gamma, 1)}"); var on = m.PlateLoads.ToLookup(x => x.Plate, x => $"{x.Case} {R(x.P, 2)}");
        var l = new List<string>(m.Bars.Count + m.Plates.Count + m.NodeLoads.Count + 200) { $"E {R(m.Options.Cracked, 3)} T {R(m.TwistT, 3)} A {R(m.Axis, 1)}" };
        foreach (var b in m.Bars) l.Add($"B {sec[b.Sec]} {mat[b.Mat]} {R(b.Angle, 1)} {R(b.Weight, 2)} {at[b.A]} {at[b.B]}"); foreach (var p in m.Plates) l.Add($"P {thk[p.Thk]} {mat[p.Mat]} {Pts(p.N)} {string.Join(" ", on[p.Id].OrderBy(x => x, StringComparer.Ordinal))}");
        foreach (var (k, v) in m.NodeLoads) l.Add($"N {k.Case} {at[k.Node]} {R(v.X, 1)} {R(v.Y, 1)} {R(v.Z, 1)}"); foreach (int n in m.Fixed) l.Add($"F {at[n]}"); foreach (int n in m.Held) l.Add($"H {at[n]}"); foreach (var (n, k) in m.Springs) l.Add($"S {at[n]} {R(k, 0)}"); foreach (var (n, s) in m.Rigids) l.Add($"R {Pts(s.Prepend(n))}");
        foreach (var c in m.Cases) l.Add($"C {c.Name} {c.Type} {R(c.Psi0, 2)} {R(c.Psi2, 2)}"); foreach (var c in m.Combos) l.Add($"K {c.Name} {c.Kind} {string.Join(" ", c.Parts.Select(x => $"{x.Case}*{R(x.F, 3)}"))}"); foreach (var (t, sd) in m.Spectrum) l.Add($"Q {R(t, 3)} {sd.ToString("0.####", inv)}");
        l.Sort(StringComparer.Ordinal); return Hash(string.Join("\n", l));
    }

    /// <summary>Ka gjithçka që duhet për të marrë forcat; dërgimet me versionet e para të programit nuk e kanë.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool CanPull => At.Count > 0 && Cases.Count > 0;

    /// <summary>Dërgimi ka pllaka, por nuk di ku t'u marrë forcat: është bërë me një version të mëparshëm (<see cref="Renew"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool OldWalls => Plates.Count > 0 && !Cutting;
    [System.Text.Json.Serialization.JsonIgnore] public bool OldSlabs => Plates.Count > 0 && !Slabbing;
    /// <summary>Mungon vendi i forcave të mureve ose të arkitrave, i momenteve të soletave ose i reaksioneve të pilotave: provohet <see cref="Renew"/> para se të merren.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool Old => OldWalls || OldSlabs || Plates.Count > 0 && !(Piling && Spanning);

    /// <summary>
    /// Dërgimi i një versioni të mëparshëm nuk i ka prerjet e mureve ose pllakat e soletave. Kur modeli që del sot është pikërisht ai i dërguar (e njëjta shenjë dhe të njëjtët
    /// numra pllakash), ato merren prej tij, që forcat e mureve dhe momentet e soletave të vijnë pa e dërguar dhe analizuar përsëri.
    /// </summary>
    public bool Renew(StructModel now)
    {
        if (!Old || Print.Length == 0 || Nodes != now.Nodes.Count || Elements != now.Bars.Count + now.Plates.Count || Print != PrintOf(now)) return false;
        foreach (var g in now.Plates.GroupBy(b => b.Elem)) if (!Plates.TryGetValue(g.Key, out var l) || !l.SequenceEqual(g.Select(b => b.Id))) return false; Cuts = WallCut.Of(now); Lintels = LintelCut.Of(now); Slabs = SlabPlates.Of(now); Probes = SlabProbe.Of(now); Piles = new(now.PileNodes); Base = Feet(now); Cutting = Slabbing = Piling = Spanning = true; return Cuts.Count + Slabs.Count > 0;
    }

    /// <summary>Nyjet me reaksione: të ngulurat, sustat dhe ato që mbahen vetëm në plan (koka mbi një pilotë). Pa këto të fundit shuma e erës nuk del.</summary>
    static List<int> Feet(StructModel m) => m.Fixed.Concat(m.Springs.Keys).Concat(m.Held).Distinct().Order().ToList();

    /// <summary>Çfarë ndryshoi te projekti pas dërgimit: elementet e ndryshuara ose të reja, sa u fshinë dhe a ndryshuan ngarkesat.</summary>
    public (List<string> Changed, int Gone, bool Loads) Since(VkProject p, Rules.Urim r) => Since(Shapes, Basis, p, r);
    internal static (List<string> Changed, int Gone, bool Loads) Since(Dictionary<string, string> shapes, string basis, VkProject p, Rules.Urim r)
    {
        var ch = new List<string>(); if (shapes.Count == 0) return (ch, 0, false); bool old = !basis.StartsWith(V2, StringComparison.Ordinal); r = r.For(p.Info); var have = new HashSet<string>(); foreach (var e in p.Elements) { have.Add(e.Id); if (!shapes.TryGetValue(e.Id, out var s) || s != ShapeOf(e, old)) ch.Add(e.Id); }
        return (ch, shapes.Keys.Count(k => !have.Contains(k)), basis.Length > 0 && basis != (old ? OldBasis(p, r) : BasisOf(p, r)));
    }

    /// <summary>I njëjti ndryshim me fjalë: "5 elemente ndryshuan", "Ngarkesat ndryshuan"; bosh kur asgjë. Një kolonë me pesë kate numërohet pesë elemente.</summary>
    public static string SinceText(int changed, int gone, bool loads)
    {
        int n = changed + gone; string s = n == 0 ? "" : n == 1 ? "1 element" : $"{n} elemente"; if (loads) return n == 0 ? "Ngarkesat ndryshuan" : s + " dhe ngarkesat ndryshuan"; return n == 0 ? "" : n == 1 ? s + " ndryshoi" : s + " ndryshuan";
    }

    /// <summary>Sd/g i spektrit të dërguar te perioda T; 0 kur spektri nuk dihet.</summary>
    public double Sd(double t)
    {
        if (Spectrum.Count == 0) return 0; int i = Spectrum.FindIndex(x => x[0] >= t); if (i < 0) return Spectrum[^1][1]; if (i == 0) return Spectrum[0][1];
        var (a, b) = (Spectrum[i - 1], Spectrum[i]); return a[1] + (b[1] - a[1]) * (t - a[0]) / (b[0] - a[0]);
    }

    public static MidasMap? Load(string? dir)
    {
        try { return Read(dir is null ? null : Path.Combine(dir, FileName)); } catch (JsonException) { return null; }
    }

    /// <summary>Numrat e elementeve te MIDAS; null = projekti nuk është dërguar. Skedari i prishur jep gabim.</summary>
    public static MidasMap? Read(string? file) => file is null || !System.IO.File.Exists(file) ? null : JsonSerializer.Deserialize<MidasMap>(System.IO.File.ReadAllText(file), VkJson.Options);

    public void Save(string dir) => SafeFile.Write(Path.Combine(dir, FileName), JsonSerializer.Serialize(this, VkJson.Options));
}
