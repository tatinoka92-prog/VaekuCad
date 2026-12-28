using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Skeda "Armimi" e shkallëve: shufra e klikuar, Ø, hapi, gjatësia sipër me maus, vlerat për një kat të vetëm.</summary>
public class StairBenchTests
{
    readonly ITestOutputHelper _o;
    public StairBenchTests(ITestOutputHelper o) => _o = o;
    static readonly Urim R = Urim.Default;

    /// <summary>Shkallë me dy krahë që përsëritet njësoj në disa kate.</summary>
    static (VkProject P, StairCaseDesign Sc) Same()
    {
        var p = Demo.Plans(); var sc = StairDesign.Run(p, R).OrderByDescending(c => c.Storeys.Count).First(); return (p, sc);
    }
    static EditSession Open(VkProject p, string id) => RebarEditor.Open(p, R, $"shkallë:{id}", type: true, bench: true)!;
    static void Go(EditSession s, ref FieldBench b) { s.Update(b.Values); var n = FieldBench.Of(s)!; n.Adopt(b); b = n; }

    [Fact]
    public void Bar_is_picked_on_the_section_and_changes_with_chips_and_arrows()
    {
        var (p, sc) = Same(); var s = Open(p, sc.Flights[0].F.Id); var b = FieldBench.Of(s)!;
        _o.WriteLine(string.Join(" | ", b.View.Fields.Select(f => $"{f.Key}={b.Now(f)}"))); _o.WriteLine($"{b.D.Extents.W:0}x{b.D.Extents.H:0} mm, {b.View.Kg:0} kg");
        foreach (var k in new[] { "kryesoret", "sipër", "shpërndarëse" }) Assert.True(b.Drawn(k), k);
        // çdo krah me hekurin e vet: As që duhet dhe As që ka
        Assert.All(b.Fields.Where(FieldBench.HasDia), f => { Assert.Equal(sc.Flights.Count, f.As.Count); Assert.All(f.As, a => Assert.True(a.Need > 0 && a.Have >= a.Need, $"{a}")); });
        var bar = b.D.Items.OfType<PLine>().First(x => x.Part == "kryesoret"); var mid = (bar.Pts[^2] + bar.Pts[^3]) / 2;
        Assert.Equal("kryesoret", b.HitAt(mid + new P2(0.05, 0.05), 1)); Assert.Null(b.HitAt(new P2(-500, 500), 3));
        b.Pick(b.HitAt(mid, 1)); var f = b.One!; var (d0, s0, _, _) = b.Read(f); int edits = 0; b.Edited += () => edits++;
        b.NextDia(1); Assert.Equal(1, edits); Assert.True(b.Waiting); Assert.True(b.Read(b.One!).D > d0); Go(s, ref b);
        Assert.False(b.Waiting); Assert.Equal("kryesoret", b.Sel); int d1 = b.Read(b.One!).D; Assert.All(StairDesign.Run(s.Current, R).First(c => c.Ids.Contains(sc.Flights[0].F.Id)).Flights, x => Assert.Equal(d1, (int)x.DiaB));
        b.NextStep(-1); Assert.True(b.Read(b.One!).S < s0); Go(s, ref b); Assert.True(b.CanUndo);
        b.Undo(); Assert.Equal((d1, s0), (b.Read(b.One!).D, b.Read(b.One!).S)); b.Undo(); Assert.False(b.AnyHand); Assert.False(b.CanUndo); b.Redo(); Assert.Equal(d1, b.Read(b.One!).D);
        // vlera e njëjtë me programin nuk është "me dorë"
        b.SetDia(b.One!, d0); Assert.False(b.Hand(b.One!));
        Assert.False(b.SetText(b.One!, "abc")); Assert.Contains("nuk kuptohet", b.Message); Assert.True(b.SetText(b.One!, "ø16/12.5")); Assert.Equal((16, 125.0), (b.Read(b.One!).D, b.Read(b.One!).S));
    }

    [Fact]
    public void Distribution_bars_follow_the_main_bars_until_set_by_hand()
    {
        var (p, sc) = Same(); var s = Open(p, sc.Flights[0].F.Id); var b = FieldBench.Of(s)!; EditField D() => b.Field("shpërndarëse")!; string d0 = b.Now(D());
        // kryesore më të trasha: programi vetë i afron shpërndarëset (20 %) dhe paneli tregon atë që vizatohet
        b.SetText(b.Field("kryesoret")!, "Ø16/10"); Go(s, ref b); string d1 = b.Now(D()); _o.WriteLine($"{d0} → {d1}"); Assert.NotEqual(d0, d1); Assert.False(b.Hand(D())); Assert.Equal(d1, D().As[0].Text); Assert.True(b.View.Pass);
        // vlera e fillimit tani është zgjedhje e përdoruesit: mbetet dhe kontrolli thotë që nuk mjafton
        b.SetText(D(), d0); Assert.True(b.Hand(D())); Go(s, ref b); Assert.Equal(d0, b.Now(D())); Assert.Equal(d0, D().As[0].Text); Assert.False(b.View.Pass);
        b.Reset(D()); Go(s, ref b); Assert.Equal(d1, b.Now(D())); b.Reset(b.Field("kryesoret")!); Go(s, ref b); Assert.Equal(d0, b.Now(D())); Assert.False(b.AnyHand);
    }

    [Fact]
    public void Top_bar_length_follows_the_mouse_and_too_short_fails_the_check()
    {
        var (p, sc) = Same(); var id = sc.Flights[0].F.Id; var s = Open(p, id); var b = FieldBench.Of(s)!; int i = b.View.Handles.ToList().FindIndex(h => h.Key == StairDesign.KeyReachLo); var g = b.View.Handles[i]; var a0 = b.Anchor;
        double auto = g.Value, l0 = Top(s, id).Length; Assert.Contains(b.D.Items.OfType<PLine>(), x => x.Part == "sipër" && x.Pts.Any(q => (q - g.At).Len < 0.01));
        static PitBar Of(VkProject q, string f) => StairDesign.Run(q, R).First(c => c.Ids.Contains(f)).Flights[0].Bars.First(x => x.Name == "sipër te gjuri i poshtëm"); PitBar Top(EditSession e, string f) => Of(e.Current, f);
        Assert.True(b.StartDrag(g.At + new P2(0.3, 0), 2)); b.DragTo(g.At + g.Dir * 30); Assert.True(b.Drag!.Value.Cm > auto + 40); Assert.Equal(0, b.Drag.Value.Cm % 5, 6); double want = b.Drag.Value.Cm; Assert.True((b.AtNow(i) - g.At).Len > 10); b.EndDrag();
        Go(s, ref b); Assert.Equal(want, b.View.Handles[i].Value, 1); Assert.Equal(StairDesign.KeyReachLo, b.Sel); double cos = StairDesign.Run(s.Current, R).First(c => c.Ids.Contains(id)).Flights[0].F.CosA;
        Assert.InRange(Top(s, id).Length - l0, (want - auto) * 10 / cos - 51, (want - auto) * 10 / cos + 51);
        // pika duket atje ku e la miu kundrejt betonit (shufra pritet në shumëfish të 5 cm: deri 2 mm në letër)
        var off = b.View.Handles[i].At - b.Anchor - (g.At - a0 + g.Dir * ((want - auto) / g.PerMm)); _o.WriteLine($"pika {off.Len:0.00} mm"); Assert.True(off.Len < 2.2, $"{off.Len:0.00}");
        Assert.Contains(b.View.Checks, c => c.Name.Contains("Shtrirja e hekurit sipër") && c.Ok);
        b.SetCm(b.One!, 30); Go(s, ref b); foreach (var x in b.View.Checks) _o.WriteLine($"{x.Ok} {x.Name}: {x.Value} {x.Limit}"); Assert.Contains(b.View.Checks, c => c.Name.Contains("Shtrirja e hekurit sipër") && !c.Ok);
        b.Reset(b.One!); Go(s, ref b); Assert.DoesNotContain(b.View.Checks, c => c.Name.Contains("Shtrirja e hekurit sipër")); Assert.Equal(auto, b.View.Handles[i].Value, 1);
        // tërheqja e lënë përgjysmë nuk ndryshon gjë
        int v = b.Version; Assert.True(b.StartDrag(b.View.Handles[i].At, 2)); b.DragTo(g.At + g.Dir * 20); b.Cancel(); b.EndDrag(); Assert.Equal(v, b.Version);
    }

    [Fact]
    public void One_storey_can_have_its_own_steel()
    {
        var (p, sc) = Same(); Assert.True(sc.Storeys.Count > 1, "demo ka një kat të vetëm të njëjtë"); Assert.Equal(sc.Storeys.Count, sc.StoreyFlights.Count);
        string first = sc.StoreyFlights[0][0], second = sc.StoreyFlights[1][0]; StairCaseDesign At(string f) => StairDesign.Run(p, R).First(c => c.Ids.Contains(f)); double was = sc.Flights[0].DiaB;
        var s = Open(p, first); var b = FieldBench.Of(s)!; var sf = b.ScopeField!; Assert.Equal(sf.Options[0], b.Scope); Assert.Equal(sc.Storeys.Count + 1, sf.Options.Count); _o.WriteLine(string.Join(" | ", sf.Options));
        // vetëm kati i dytë merr Ø16
        b.Scope = sf.Options[2]; Go(s, ref b); Assert.Equal(sf.Options[2], b.Scope); Assert.Equal(second, b.At); b.SetText(b.Field("kryesoret")!, "Ø16/15"); Go(s, ref b);
        s.ApplyTo(p); Assert.Equal(16, At(second).Flights[0].DiaB); Assert.Equal(was, At(first).Flights[0].DiaB); Assert.DoesNotContain(second, At(first).Ids);
        // te lista kati del më vete dhe me dorë; të tjerët jo
        var rows = Components.List(p, R, Components.Stairs); Assert.True(rows.First(x => x.Ids.Contains(second)).Manual); Assert.False(rows.First(x => x.Ids.Contains(first)).Manual);
        // hapet sërish: vlerat e tij dhe "vetëm ky kat"
        var s2 = Open(p, second); var b2 = FieldBench.Of(s2)!; Assert.Equal("Ø16/15", b2.Now(b2.Field("kryesoret")!)); Assert.StartsWith(EditSession.StoreyOne, b2.Scope);
        // të gjitha katet marrin Ø14: kati i dytë i mban të vetat
        var s3 = Open(p, first); s3.Set("kryesoret", "Ø14/15"); s3.ApplyTo(p); Assert.Equal(14, At(first).Flights[0].DiaB); Assert.Equal(16, At(second).Flights[0].DiaB);
        // kati i dytë si programi, edhe pse marka ka vlera
        s2 = Open(p, second); b2 = FieldBench.Of(s2)!; b2.ResetAll(); Go(s2, ref b2); s2.ApplyTo(p); Assert.Equal(was, At(second).Flights[0].DiaB); Assert.Equal(14, At(first).Flights[0].DiaB);
        s2 = Open(p, second); b2 = FieldBench.Of(s2)!; Assert.False(b2.AnyHand); Assert.StartsWith(EditSession.StoreyOne, b2.Scope);
        // "të gjitha katet" nga ky kat: vlerat e tij shkojnë te marka dhe ai i ndjek
        b2.Scope = b2.ScopeField!.Options[0]; b2.SetText(b2.Field("kryesoret")!, "Ø12/10"); s2.Update(b2.Values); s2.ApplyTo(p); Assert.Equal((12.0, 100.0), (At(second).Flights[0].DiaB, At(second).Flights[0].SB)); Assert.Equal((12.0, 100.0), (At(first).Flights[0].DiaB, At(first).Flights[0].SB));
        // skedari i ndryshimeve lexohet sërish njësoj
        var back = RebarEditor.Clone(p, chosen: true); Assert.Equal(StairDesign.Run(p, R).Select(c => c.Key), StairDesign.Run(back, R).Select(c => c.Key));
    }
}
