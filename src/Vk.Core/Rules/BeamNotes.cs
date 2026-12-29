using System.Text.Json.Serialization;
using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Skaji i një kuote të traut: vendi nga nyja (<see cref="Node"/>, <see cref="Ds"/>) dhe, kur kapet te diçka, lidhja me të, që kuota ta
/// ndjekë: skaji i një shufre, kufiri i një zone stafash ose faqja e mbështetjes.
/// </summary>
public sealed class BeamPin
{
    public const string Bar = "shufra", Zone = "zona", Face = "faqja";
    public int Node { get; set; }
    /// <summary>mm nga nyja përgjatë aksit, si ishte kur u vendos.</summary>
    public double Ds { get; set; }
    /// <summary>"shufra|id|pjesa|skaji", "zona|hapësira|kufiri", "faqja|ana"; null = vetëm nyja dhe largësia.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? On { get; set; }
    public BeamPin Copy() => (BeamPin)MemberwiseClone();
}

/// <summary>Kuotë e inxhinierit përgjatë traut, në rreshta të vet sipër ose poshtë shufrave.</summary>
public sealed class BeamDim
{
    public string Id { get; set; } = "";
    public BeamPin A { get; set; } = new();
    public BeamPin B { get; set; } = new();
    /// <summary>Sipër traut; përndryshe poshtë tij.</summary>
    public bool Up { get; set; }
    public BeamDim Copy() { var c = (BeamDim)MemberwiseClone(); c.A = A.Copy(); c.B = B.Copy(); return c; }
}

/// <summary>Vendi i sotëm i kuotave të një trau: i njëjti te dritarja "Armimi" dhe te fleta K-B.</summary>
public sealed class BeamNotes
{
    /// <summary>Sa mund të ketë lëvizur një shufër e programit që të njihet ende si e njëjta (mm).</summary>
    const double Near = 1500;
    readonly BeamLine _ln; readonly HandBeam? _hand; readonly double _cover; readonly Urim _r; List<HandBar>? _bars; readonly Dictionary<int, List<double>> _borders = new();
    public BeamNotes(BeamLine ln, HandBeam? hand, double cover, Urim r) { _ln = ln; _hand = hand; _cover = cover; _r = r; }

    /// <summary>Kuotat që vlejnë për një grup trarësh të njëjtë: ato të traut përfaqësues, përndryshe të kopjes së parë që i ka.</summary>
    public static (BeamNotes At, List<BeamDim> List) Of(VkProject p, BeamGroup g, Urim r)
    {
        var ln = g.Rep; HandBeam? Hand(BeamLine l) { string k = BeamDetailer.Key(l); return p.Manual.Beams.LastOrDefault(b => b.Key == k); }
        var own = Hand(ln); var from = p.Manual.Beams.Any(b => b.Notes.Count > 0) ? g.Lines.Prepend(ln).Select(Hand).FirstOrDefault(h => h is { Notes.Count: > 0 } && BeamHand.Fits(ln, h)) : null;
        return (new BeamNotes(ln, own is not null && BeamHand.Fits(ln, own) ? own : null, Beams.Cover(p, ln), r), from?.Notes ?? new());
    }

    double NodeS(int n) => (n = Math.Clamp(n, 0, _ln.Spans.Count)) == 0 ? _ln.Spans[0].S0 : _ln.Spans[n - 1].S1;
    /// <summary>Mbështetja te nyja; null te skaji i lirë.</summary>
    public static BeamSupport? Support(BeamLine ln, int n) => n <= 0 ? ln.Spans[0].Left : n >= ln.Spans.Count ? ln.Spans[^1].Right : ln.Spans[n - 1].Right ?? ln.Spans[n].Left;
    List<HandBar> Bars => _bars ??= (_hand?.Bars ?? BeamHand.Snapshot(_ln)).Where(b => b.Pts.Count > 1 && b.Count > 0).ToList();
    List<double> Borders(int span) => _borders.TryGetValue(span, out var b) ? b : _borders[span] = BeamHand.Borders(_ln.Spans[span], _hand?.Of(span) ?? BeamHand.SnapStirrups(_ln, _ln.Spans[span], _cover, _r), _r);

    /// <summary>Vendi i skajit përgjatë traut (mm); null kur shufra ose zona e tij nuk është më.</summary>
    public double? S(BeamPin q)
    {
        double at = NodeS(q.Node) + q.Ds; if (q.On is not { Length: > 0 } on) return at; var p = on.Split('|'); int I(int i) => p.Length > i && int.TryParse(p[i], out int v) ? v : 0;
        switch (p[0])
        {
            case BeamPin.Face: return Support(_ln, q.Node) is { W: > 0 } z ? I(1) == 0 ? z.Lo : z.Hi : at;
            case BeamPin.Zone: { int sp = I(1), k = I(2); if (sp < 0 || sp >= _ln.Spans.Count) return null; var b = Borders(sp); return k > 0 && k < b.Count - 1 ? b[k] : null; }
            case BeamPin.Bar:
            {
                string id = p.Length > 1 ? p[1] : "", part = p.Length > 2 ? p[2] : ""; bool right = I(3) == 1; double End(HandBar b) { var m = BeamHand.Main(_ln, b); return right ? m.S1 : m.S0; }
                if (Bars.FirstOrDefault(b => b.Id == id) is { } own && (_hand?.Bars is not null || own.Part == part && Math.Abs(End(own) - at) < Near)) return End(own);
                var l = Bars.Where(b => b.Part == part).Select(End).Where(s => Math.Abs(s - at) < Near).OrderBy(s => Math.Abs(s - at)).ToList(); return l.Count > 0 ? l[0] : null;
            }
        }
        return at;
    }
    /// <summary>Id-ja e shufrës ku kapet skaji; null kur nuk kapet te një shufër.</summary>
    public static string? BarOf(BeamPin q) => q.On?.Split('|') is { Length: > 1 } p && p[0] == BeamPin.Bar ? p[1] : null;

    public (double A, double B)? Measure(BeamDim n) => S(n.A) is { } a && S(n.B) is { } b && Math.Abs(a - b) > 1 ? (Math.Min(a, b), Math.Max(a, b)) : null;

    /// <summary>
    /// Rreshtat e kuotave të një ane, nga trau jashtë: të shkurtrat më afër, dhe ato që takohen skaj më skaj në një rresht (zinxhir).
    /// <paramref name="cut"/> jep pjesën që i takon kësaj pamjeje; null = asnjë.
    /// </summary>
    public List<List<(BeamDim N, double A, double B)>> Rows(IEnumerable<BeamDim> notes, bool up, Func<double, double, (double A, double B)?>? cut = null)
    {
        var rows = new List<List<(BeamDim, double A, double B)>>();
        foreach (var (n, a, b) in notes.Where(n => n.Up == up).Select(n => (n, M: Measure(n))).Where(x => x.M is not null).Select(x => (x.n, M: cut is null ? x.M : cut(x.M!.Value.A, x.M.Value.B))).Where(x => x.M is not null).Select(x => (x.n, x.M!.Value.A, x.M.Value.B)).OrderBy(x => Math.Round(x.B - x.A)).ThenBy(x => x.A).ToList())
        {
            int r = rows.FindIndex(q => q.All(o => o.B <= a + 1 || o.A >= b - 1)); if (r < 0) { r = rows.Count; rows.Add(new()); } rows[r].Add((n, a, b));
        }
        return rows;
    }
}
