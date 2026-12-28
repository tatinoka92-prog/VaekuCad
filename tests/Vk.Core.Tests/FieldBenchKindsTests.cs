using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Skeda "Armimi" e rampave, pishinave, gropave, pilotave, kokave, themeleve dhe travetave: çdo fushë duket te prerja dhe ndryshon vetëm shufrat e veta.</summary>
public class FieldBenchKindsTests
{
    readonly ITestOutputHelper _o;
    public FieldBenchKindsTests(ITestOutputHelper o) => _o = o;
    static readonly Urim R = Urim.Default;

    static EditSession Open(VkProject p, string kind, string id) => RebarEditor.Open(p, R, $"{kind}:{id}", type: true, bench: true)!;
    static void Go(EditSession s, ref FieldBench b) { s.Update(b.Values); var n = FieldBench.Of(s)!; n.Adopt(b); b = n; }

    /// <summary>Elementet e projektit: lloji, elementi përfaqësues, marka.</summary>
    static List<(string Kind, string Id, string Mark)> All(VkProject p)
    {
        var l = new List<(string, string, string)>();
        l.AddRange(RampDesign.Run(p, R).Select(x => (RampDesign.Kind, x.Ids[0], x.Mark))); l.AddRange(PoolDesign.Run(p, R).Select(x => (PoolDesign.Kind, x.Id, x.Mark))); l.AddRange(PitDesign.Run(p, R).Select(x => (PitDesign.Kind, x.Id, x.Mark)));
        var (piles, caps) = PileDesign.Run(p, R); l.AddRange(piles.Select(x => (PileDesign.Kind, x.Ids[0], x.Mark))); l.AddRange(caps.Select(x => (CapDesign.Kind, x.Ids[0], x.Mark)));
        var (pads, strips) = Footings.Run(p, R); l.AddRange(pads.Concat(strips).Select(x => (Footings.Kind, x.Ids[0], x.Mark))); l.AddRange(JoistDesign.Run(p, R).SelectMany(x => x.Types).Select(t => (JoistDesign.Kind, t.Rep.Key, t.Mark))); return l;
    }

    /// <summary>Shufrat e elementit sipas fushës: emri, Ø, hapi dhe copat.</summary>
    static List<(string? Part, string Name, double D, double S, int N)> Bars(VkProject p, string kind, string id)
    {
        List<PitBar> l = kind switch
        {
            RampDesign.Kind => RampDesign.Run(p, R).First(x => x.Ids.Contains(id)).Bars, PoolDesign.Kind => PoolDesign.Run(p, R).First(x => x.Id == id).Bars, PitDesign.Kind => PitDesign.Run(p, R).First(x => x.Id == id).Bars,
            PileDesign.Kind => PileDesign.Run(p, R).Piles.First(x => x.Ids.Contains(id)).Bars, CapDesign.Kind => PileDesign.Run(p, R).Caps.First(x => x.Ids.Contains(id)).Bars,
            _ => Footings.Run(p, R) is var (a, b) ? a.Concat(b).First(x => x.Ids.Contains(id)).Bars : new(),
        };
        BarFields.Mark(kind, l); return l.Select(b => (b.Part, b.Name, b.Dia, b.Spacing, b.Count)).ToList();
    }

    public static TheoryData<string> Names => new() { "plani", "rampat", "gropa", "pilotat", "themelet", "shiritat", "travetat" };
    static VkProject Demo_(string n) => n switch { "plani" => Demo.Plans(), "rampat" => Demo.RampLoop(), "gropa" => Demo.Walls(2, 2), "pilotat" => Demo.Piles(2), "themelet" => Demo.Footings(2), "shiritat" => Demo.GroundBeams(2), _ => Demo.Joists(true) };

    [Theory, MemberData(nameof(Names))]
    public void Every_field_is_on_the_drawing_and_changes_only_its_own_bars(string demo)
    {
        var p = Demo_(demo); var seen = new HashSet<string>(); int fields = 0;
        foreach (var (kind, id, mark) in All(p))
        {
            var s = Open(p, kind, id); Assert.True(s is { Valid: true }, mark); var b = FieldBench.Of(s)!; Assert.NotNull(s.View.Wide);
            // një element për çdo përbërje fushash mjafton
            if (!seen.Add(kind + string.Join(",", b.Fields.Select(f => f.Key)))) continue;
            Assert.True(kind == JoistDesign.Kind || s.View.Kg > 0, mark);
            foreach (var key in b.Fields.Where(f => FieldBench.HasDia(f) || FieldBench.HasCount(f)).Select(f => f.Key).ToList())
            {
                var f = b.Field(key)!; var was = b.Read(f); bool empty = FieldBench.HasDia(f) && was.D == 0;
                if (!empty) { Assert.True(b.Drawn(key), $"{mark}: {key} nuk duket"); var at = b.Spot(key); Assert.True(at is not null, $"{mark}: {key} nuk klikohet"); Assert.Equal(key, b.HitAt(at!.Value, 1)); }
                var before = kind == JoistDesign.Kind ? null : Bars(p, kind, id);
                if (FieldBench.HasDia(f)) { var l = b.Dias(f); int d = l.FirstOrDefault(x => x > was.D, l.LastOrDefault(x => x < was.D)); Assert.True(d > 0, key); if (empty) b.SetText(f, "Ø12/20"); else b.SetDia(f, d); } else b.SetCount(f, was.N + 2);
                Assert.True(b.Hand(b.Field(key)!), $"{mark}: {key}"); Go(s, ref b); var now = b.Read(b.Field(key)!); Assert.True(b.Drawn(key), $"{mark}: {key} pas ndryshimit"); fields++;
                if (before is not null)
                {
                    var after = Bars(s.Current, kind, id); int want = FieldBench.HasDia(f) ? now.D : 0;
                    if (want > 0) Assert.All(after.Where(x => x.Part == key), x => Assert.True((int)Math.Round(x.D) == want, $"{mark} {key}: {x.Name} Ø{x.D}, priteshin Ø{want}"));
                    // të tjerat: i njëjti diametër (hapin mund ta ndjekë programi: shpërndarëset 20 % e kryesoreve)
                    foreach (var x in after.Where(x => x.Part != key)) if (before.FirstOrDefault(y => y.Name == x.Name && y.Part == x.Part) is { Name: not null } y && Math.Abs(y.D - x.D) > 0.1) _o.WriteLine($"  {mark} {key} Ø{was.D}→Ø{now.D}: edhe {x.Part ?? "–"} '{x.Name}' Ø{y.D}→Ø{x.D}");
                }
                b.Reset(b.Field(key)!); Go(s, ref b); Assert.False(b.AnyHand); Assert.Equal(was, b.Read(b.Field(key)!));
            }
            _o.WriteLine($"{mark} [{kind}] {string.Join(" · ", b.Fields.Select(f => $"{f.Key} {b.Now(f)}"))}");
        }
        Assert.True(fields > 1, $"{demo}: {fields}");
    }

    /// <summary>Tipet me disa copë: pilota, koka, themeli, paneli i travetave.</summary>
    [Theory, InlineData("pilotat", PileDesign.Kind, "gjatësoret"), InlineData("pilotat", CapDesign.Kind, "brezi anë"), InlineData("themelet", Footings.Kind, "poshtë u"), InlineData("travetat", JoistDesign.Kind, "poshtë")]
    public void A_change_goes_to_the_whole_type_or_to_one_element_only(string demo, string kind, string key)
    {
        var p = Demo_(demo); List<string> Type(string id) => kind switch
        {
            JoistDesign.Kind => JoistDesign.Run(p, R).SelectMany(x => x.Types).First(t => t.Panels.Any(q => q.Key == id)).Panels.Select(q => q.Key).ToList(),
            Footings.Kind => Footings.Run(p, R).Pads.First(x => x.Ids.Contains(id)).Ids, PileDesign.Kind => PileDesign.Run(p, R).Piles.First(x => x.Ids.Contains(id)).Ids, _ => PileDesign.Run(p, R).Caps.First(x => x.Ids.Contains(id)).Ids,
        };
        var it = All(p).Where(x => x.Kind == kind && FieldBench.Of(Open(p, kind, x.Id))!.Field(key) is not null).MaxBy(x => Type(x.Id).Count); int n = Type(it.Id).Count; if (n < 2) { _o.WriteLine($"{demo}: asnjë tip me dy copë"); Assert.Equal(JoistDesign.Kind, kind); return; }
        int D(string id) { var b = FieldBench.Of(Open(p, kind, id))!; return b.Read(b.Field(key)!).D; }
        void Set(string id, int by, bool only, string scope)
        {
            var s = Open(p, kind, id); var b = FieldBench.Of(s)!; var sf = b.ScopeField; Assert.NotNull(sf); Assert.Equal(2, sf!.Options.Count); Assert.Equal(EditSession.GroupOne, sf.Options[1]); Assert.Contains($"({n} ", sf.Options[0]); Assert.Equal(scope.Length > 0 ? scope : sf.Options[0], b.Scope); _o.WriteLine($"{b.View.Title}: {b.Scope}");
            b.Scope = only ? sf.Options[1] : sf.Options[0]; Go(s, ref b); Assert.Equal(only ? sf.Options[1] : sf.Options[0], b.Scope); int d = b.Read(b.Field(key)!).D; b.SetDia(b.Field(key)!, by > 0 ? b.Dias(b.Field(key)!).First(x => x > d) : b.Dias(b.Field(key)!).Last(x => x < d)); Go(s, ref b); Assert.Equal(only ? sf.Options[1] : sf.Options[0], b.Scope); s.ApplyTo(p);
        }
        string a = it.Id, z = Type(a).First(x => x != a); int d0 = D(a);
        // vetëm njëri: del tip më vete dhe hapet sërish si "vetëm ky element"; i dyti e njeh ende tipin e vet
        Set(a, 1, true, ""); int d1 = D(a); Assert.True(d1 > d0); Assert.Equal(d0, D(z)); Assert.Single(Type(a)); Assert.Equal(n - 1, Type(z).Count);
        // i gjithë tipi, nga elementi i ndarë: të gjithë bëhen sërish njësoj
        Set(a, 1, false, EditSession.GroupOne); int d2 = D(a); Assert.True(d2 > d1); Assert.Equal(d2, D(z)); Assert.Equal(n, Type(a).Count);
        // tani tipi ka vlera të përbashkëta: hapet te "i gjithë tipi"
        Set(z, -1, false, ""); Assert.Equal(d1, D(a)); Assert.Equal(d1, D(z)); Assert.Equal(n, Type(z).Count);
        // si programi për të gjithë
        var r = Open(p, kind, a); var rb = FieldBench.Of(r)!; rb.ResetAll(); Go(r, ref rb); r.ApplyTo(p); Assert.Equal(d0, D(a)); Assert.Equal(d0, D(z)); Assert.Equal(n, Type(a).Count);
    }
}
