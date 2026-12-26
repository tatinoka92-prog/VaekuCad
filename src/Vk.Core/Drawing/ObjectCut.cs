using System.Text.Json.Serialization;

namespace Vk.Core.Drawing;

/// <summary>
/// Vija e prerjes së objektit (1-1, 2-2 …): vendoset në plan me dy pika, ose me thyerje kur duhet të kalojë nëpër vende të ndryshme.
/// Nga një vijë dalin disa fletë K-PO (<see cref="Pages"/>): të gjitha katet pa armim, një kat me armim … Prerja lexohet gjithmonë nga
/// modeli, prandaj ndryshon vetë kur lëviz një element.
/// </summary>
public sealed class ObjectCut
{
    public const double DepthDefault = 3000;

    public string Id { get; set; } = "";
    /// <summary>Emri që shkruhet në fund të vijës: "1" → prerja 1-1.</summary>
    public string Name { get; set; } = "1";
    /// <summary>Pikat e vijës në plan (mm).</summary>
    public List<P2> P { get; set; } = new();
    /// <summary>Shikon majtas vijës (nga pika e parë te e fundit); true = djathtas.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Flip { get; set; }
    /// <summary>Sa larg pas vijës duken elementet (mm); 0 = deri në fund të objektit.</summary>
    public double Depth { get; set; } = DepthDefault;
    public List<CutPage> Pages { get; set; } = new();

    [JsonIgnore] public string Title => $"{Name}-{Name}";
    [JsonIgnore] public double Length { get { double l = 0; for (int i = 1; i < P.Count; i++) l += (P[i] - P[i - 1]).Len; return l; } }

    public ObjectCut Copy() { var c = (ObjectCut)MemberwiseClone(); c.P = P.ToList(); c.Pages = Pages.Select(x => x.Copy()).ToList(); return c; }
    public CutPage? Page(string id) => Pages.FirstOrDefault(x => x.Id == id);
    public string NextPage() { int i = 1; while (Pages.Any(x => x.Id == $"f{i}")) i++; return $"f{i}"; }

    /// <summary>
    /// Pjesët e vijës që shihen në prerje. Drejtimi i shikimit është gjithmonë majtas pjesës (vija kthehet kur shikon djathtas), që prerja
    /// të lexohet nga e majta në të djathtë. Pjesët pingul me të parën janë vetëm kapërcime (prerja me thyerje) dhe nuk zënë vend.
    /// </summary>
    public List<CutLeg> Legs()
    {
        var res = new List<CutLeg>(); var q = P.ToList(); if (Flip) q.Reverse(); double s = 0; P2? main = null;
        for (int i = 1; i < q.Count; i++)
        {
            var d = q[i] - q[i - 1]; double l = d.Len; if (l < 1) continue; var u = d / l;
            if (main is { } m && Math.Abs(u.Dot(m)) < 0.05) continue;
            main ??= u; res.Add(new CutLeg(q[i - 1], u, s, l)); s += l;
        }
        return res;
    }

    /// <summary>Pse nuk del prerja nga kjo vijë; bosh kur është në rregull.</summary>
    [JsonIgnore]
    public string Error
    {
        get
        {
            var l = Legs(); if (l.Count == 0 || l.Sum(x => x.L) < 500) return "vija është shumë e shkurtër";
            return l.Any(x => x.U.Dot(l[0].U) < -0.05) ? "vija kthehet mbrapsht: prerja nuk lexohet" : "";
        }
    }
}

/// <summary>Një pjesë e drejtë e vijës: nis te A, drejtimi U, vendi i saj në prerje S0 … S0 + L; shikon nga N (majtas).</summary>
public sealed record CutLeg(P2 A, P2 U, double S0, double L)
{
    public P2 N => U.Perp;
    /// <summary>Vendi në prerje (X) dhe largësia pas vijës (Y) e një pike të planit.</summary>
    public P2 Local(P2 q) => new((q - A).Dot(U) + S0, (q - A).Dot(N));
    public P2 Global(double s, double d) => A + U * (s - S0) + N * d;
}

/// <summary>Një fletë e prerjes: cilat kate, me ose pa armim, shkalla dhe çfarë shkruhet.</summary>
public sealed class CutPage
{
    public const string Levels0 = "kuotat", Axes = "akset", Heights = "lartesite", Spans = "hapesirat", Sizes = "permasat", Labels = "etiketat", Earth = "toka", Table = "tabela", Key = "vendi", Behind = "pas";
    public const string BarsSlab = "hekur-soleta", BarsBeam = "hekur-trare", BarsColumn = "hekur-kolona", BarsWall = "hekur-mure", BarsFound = "hekur-themele";

    /// <summary>Çfarë mund të fiket; Bars = vetëm te prerja me armim.</summary>
    public static readonly (string Key, string Name, bool Bars)[] Parts =
    {
        (Levels0, "Kuotat", false), (Axes, "Akset", false), (Heights, "Lartësitë e kateve", false), (Spans, "Hapësirat", false), (Sizes, "Përmasat", false), (Labels, "Etiketat", false),
        (Earth, "Toka", false), (Behind, "Pas vijës", false), (Key, "Vendi i prerjes", false),
        (BarsSlab, "soletës", true), (BarsBeam, "trarëve", true), (BarsColumn, "kolonave", true), (BarsWall, "mureve", true), (BarsFound, "themelit", true), (Table, "Tabela e hekurit", true),
    };

    public string Id { get; set; } = "f1";
    /// <summary>Katet (<see cref="Level.Id"/>); null = të gjitha. Kati = soleta e tij dhe elementet që e mbajnë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Levels { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Bars { get; set; }
    /// <summary>Shkalla e prerjes; 0 = vetë (gjithë objekti 1:100, një kat 1:50).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Scale { get; set; }
    /// <summary>Formati i fletës; bosh = më i vogli që e nxë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string? Format { get; set; }
    /// <summary>Pjesët e fikura (<see cref="Parts"/>).</summary>
    public HashSet<string> Off { get; set; } = new();
    /// <summary>Detajet e zmadhuara; null = programi vë vetë një te nyja kryesore (vetëm me armim).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<CutDetail>? Details { get; set; }

    /// <summary>Blloqet e fletës të zhvendosura me maus (mm letre), për formatin <see cref="MovedOn"/>; në format tjetër vendosja del vetë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, double[]>? Moves { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? MovedOn { get; set; }

    public bool On(string part) => !Off.Contains(part);
    /// <summary>Zhvendos një bllok të fletës; zhvendosjet mblidhen, dhe hiqen kur formati u bë tjetër.</summary>
    public void Move(string block, P2 v, string format)
    {
        if (MovedOn != format) Moves = null; Moves ??= new(StringComparer.OrdinalIgnoreCase); var was = Moves.TryGetValue(block, out var o) && o.Length == 2 ? o : new double[2]; double x = Math.Round(was[0] + v.X, 1), y = Math.Round(was[1] + v.Y, 1);
        if (Math.Abs(x) < 0.05 && Math.Abs(y) < 0.05) Moves.Remove(block); else Moves[block] = new[] { x, y }; if (Moves.Count == 0) Moves = null; MovedOn = Moves is null ? null : format;
    }
    public void Set(string part, bool on) { if (on) Off.Remove(part); else Off.Add(part); }
    [JsonIgnore] public bool Whole => Levels is null;
    public CutPage Copy() { var c = (CutPage)MemberwiseClone(); c.Levels = Levels?.ToList(); c.Off = new(Off); c.Moves = Moves?.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray(), StringComparer.OrdinalIgnoreCase); c.Details = Details?.Select(d => d.Copy()).ToList(); return c; }

    /// <summary>"të gjitha katet · pa armim", "KATI 1 · me armim".</summary>
    public string Text(VkProject p)
    {
        string k = Levels is null ? "të gjitha katet" : Levels.Count == 0 ? "asnjë kat" : string.Join(", ", p.Levels.Where(l => Levels.Contains(l.Id)).OrderBy(l => l.Elev).Select(l => l.Name));
        return $"{k} · {(Bars ? "me armim" : "pa armim")}";
    }
}

/// <summary>Një detaj i prerjes: kutia në koordinatat e prerjes (vendi përgjatë vijës dhe kuota, mm) dhe shkalla e vet.</summary>
public sealed class CutDetail
{
    public double S0 { get; set; }
    public double Z0 { get; set; }
    public double S1 { get; set; }
    public double Z1 { get; set; }
    public int Scale { get; set; } = 20;
    [JsonIgnore] public Box Box => new(Math.Min(S0, S1), Math.Min(Z0, Z1), Math.Max(S0, S1), Math.Max(Z0, Z1));
    public CutDetail Copy() => (CutDetail)MemberwiseClone();
}

public sealed partial class PlanNotes
{
    /// <summary>Prerjet e objektit (mënyra "Prerjet"), me radhën si u vizatuan.</summary>
    [JsonIgnore] public List<ObjectCut> Cuts { get; private set; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<ObjectCut>? ObjectCuts { get => Cuts.Count > 0 ? Cuts : null; set => Cuts = value ?? new(); }
    public string NextCut() { int i = 1; while (Cuts.Any(c => c.Id == $"p{i}")) i++; return $"p{i}"; }
    /// <summary>Numri i parë i lirë për emrin e prerjes: 1, 2, 3 …</summary>
    public string NextCutName() { int i = 1; while (Cuts.Any(c => c.Name == i.ToString())) i++; return i.ToString(); }
}
