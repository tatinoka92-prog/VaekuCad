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
    /// <summary>Spektri i dërguar (perioda, Sd/g) dhe perioda e përafërt e forcave të përdredhjes rastësore (<see cref="StructModel.TwistT"/>).</summary>
    public List<double[]> Spectrum { get; set; } = new();
    public double TwistT { get; set; }
    /// <summary>Forma e çdo elementi kur u dërgua (<see cref="ShapeOf"/>): prej saj dihet çfarë ndryshoi pas analizës.</summary>
    public Dictionary<string, string> Shapes { get; set; } = new();
    /// <summary>Ngarkesat, sizmika dhe betoni me të cilat u bë analiza (<see cref="BasisOf"/>).</summary>
    public string Basis { get; set; } = "";
    /// <summary>Faktori i sjelljes q dhe rëndësia γI e spektrit të dërguar.</summary>
    public double Q { get; set; } = 1;
    public double GammaI { get; set; } = 1;

    public static MidasMap Of(StructModel m, VkProject p, DateTime when, Rules.Urim? rules = null)
    {
        var r = (rules ?? Rules.Urim.Default).For(p.Info); var res = new MidasMap { When = when, Nodes = m.Nodes.Count, Elements = m.Bars.Count + m.Plates.Count, Q = Math.Max(1, r.SpectrumQ), GammaI = r.ImportanceI, Basis = BasisOf(p, r), TwistT = Math.Round(m.TwistT, 4), Spectrum = m.Spectrum.Select(x => new[] { x.T, x.Sd }).ToList() }; var el = p.Elements.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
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
        foreach (var g in m.Plates.GroupBy(b => b.Elem)) res.Plates[g.Key] = g.Select(b => b.Id).ToList();
        foreach (var c in m.Combos) { res.Combos[c.Name] = c.Kind; if (c.Kind != "MBESHTJELLESE") res.Factors[c.Name] = c.Parts.GroupBy(x => x.Case).ToDictionary(x => x.Key, x => x.Sum(y => y.F)); }
        foreach (var c in m.Cases) res.Cases[c.Name] = c.Type; if (m.Spectrum.Count > 0) res.Cases["EX"] = res.Cases["EY"] = "RS";
        var at0 = m.NodeLoads.ToLookup(x => x.Key.Case, x => x.Value); foreach (var c in m.Cases) res.Sums[c.Name] = new[] { at0[c.Name].Sum(v => v.X), at0[c.Name].Sum(v => v.Y), -(c.Name == "G1" ? m.ModelWeight : m.Total(c.Name)) }.Select(v => Math.Round(v, 2)).ToArray();
        res.Base = m.Fixed.Concat(m.Springs.Keys).Distinct().Order().ToList(); foreach (var e in p.Elements) res.Shapes[e.Id] = ShapeOf(e); return res;
    }

    /// <summary>Çdo gjë e një elementi që ndikon te analiza: vendi, përmasat, forma dhe betoni i tij.</summary>
    public static string ShapeOf(Element e)
    {
        static string N(double v) => Math.Round(v).ToString("0", System.Globalization.CultureInfo.InvariantCulture); static string P(P3 q) => $"{N(q.X)},{N(q.Y)},{N(q.Z)}";
        string s = $"{e.Cat} {N(e.B)}x{N(e.H)} {P(e.P1)} {P(e.P2)} {N(e.Angle * 180 / Math.PI)} {e.Material}"; if (e.Outline.Count > 0) s += " " + string.Join(" ", e.Outline.Select(P)); foreach (var h in e.Holes) s += " | " + string.Join(" ", h.Select(P));
        if (e.Path is { Count: > 0 } w) s += " ~ " + string.Join(" ", w.Select(P)); if (e.Profile is { } f) s += $" {f.Kind} " + string.Join(" ", f.Outline.Select(q => $"{N(q.X)},{N(q.Y)}")); foreach (var x in e.Openings) s += $" [{N(x.Offset)} {N(x.Width)} {N(x.Sill)} {N(x.Head)}]"; if (e.Joist is { } j) s += " trav " + JsonSerializer.Serialize(j, VkJson.Options);
        return s.Length <= 64 ? s : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(s)))[..24];
    }

    /// <summary>Ngarkesat e vizatuara dhe vlerat e rregullave që hyjnë te modeli i analizës.</summary>
    public static string BasisOf(VkProject p, Rules.Urim r)
    {
        string s = JsonSerializer.Serialize(new { p.Loads, p.Midas, r.Concrete, r.SlabG2, r.SlabQ, r.SlabEdgeG, r.SlabQOther, r.SlabQPool, r.SlabPartition, r.SlabLineFactor, r.RampFinish, r.RampLive, r.StairFinish, r.StairLive, r.MasonryG, r.AeratedG, r.PlasterG, r.DrywallG, r.FacadeG, r.SeismicAg, r.GroundType, r.SpectrumQ, r.ImportanceI, r.SnowS, r.WindVb, r.WindTerrain, r.SoilKs, r.CrackedE }, VkJson.Options);
        // pilotat hyjnë vetëm kur projekti i ka: dërgimet e vjetra pa to mbeten të vlefshme
        if (p.Of(Cat.Foundation).Any(Rules.PileDesign.IsPile)) s += Num.F(r.PileCap(600, r.PileLength) / Math.Max(1, r.PileSettle), "0.###") + "|" + Num.F(r.PileLength);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(s)))[..24];
    }

    /// <summary>Ka gjithçka që duhet për të marrë forcat; dërgimet me versionet e para të programit nuk e kanë.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool CanPull => At.Count > 0 && Cases.Count > 0;

    /// <summary>Çfarë ndryshoi te projekti pas dërgimit: elementet e ndryshuara ose të reja, sa u fshinë dhe a ndryshuan ngarkesat.</summary>
    public (List<string> Changed, int Gone, bool Loads) Since(VkProject p, Rules.Urim r)
    {
        var ch = new List<string>(); if (Shapes.Count == 0) return (ch, 0, false); var have = new HashSet<string>(); foreach (var e in p.Elements) { have.Add(e.Id); if (!Shapes.TryGetValue(e.Id, out var s) || s != ShapeOf(e)) ch.Add(e.Id); }
        return (ch, Shapes.Keys.Count(k => !have.Contains(k)), Basis.Length > 0 && Basis != BasisOf(p, r.For(p.Info)));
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
