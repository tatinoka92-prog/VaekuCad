using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Plani, fletët K-SP dhe armimi (K-K, K-B) i quajnë elementet me të njëjtin emër.</summary>
public class PlanMarkTests
{
    static readonly Urim R = Urim.Default;

    static (PlanSession S, VkProject P, Dictionary<string, string> Mark) Built(VkProject src)
    {
        var b = PlanSession.Build(src, new PlanFile(), R, new ManualFile()); var m = new Dictionary<string, string>();
        foreach (var c in b.Checks.Where(c => c.Cat is Cat.Column or Cat.Beam)) foreach (var id in c.Ids) m.TryAdd(id, c.Mark);
        return (new PlanSession(src, new PlanFile(), null, R), b.P, m);
    }
    static List<string> Off((PlanSession S, VkProject P, Dictionary<string, string> Mark) x) =>
        x.S.Live.Elements.Where(e => x.Mark.ContainsKey(e.Id)).Select(e => (N: x.S.Name(e).Split(' ')[0], M: x.Mark[e.Id])).Where(q => q.N != q.M).Select(q => $"{q.N} ≠ {q.M}").ToList();

    [Fact]
    public void The_plan_takes_the_marks_of_the_reinforcement()
    {
        foreach (var src in new[] { Demo.Piles(), Demo.Beams(), Demo.Build() })
        {
            var x = Built(src); Assert.NotEmpty(Off(x));                    // vetëm sipas përmasave emrat dalin të tjerë
            Assert.True(x.S.UseMarks(PlanSession.MarksOf(x.P, R))); Assert.Empty(Off(x));
            Assert.False(x.S.UseMarks(PlanSession.MarksOf(x.P, R)));        // herën e dytë asgjë nuk ndryshon
        }
    }

    [Fact]
    public void Caps_and_pads_take_the_marks_of_their_sheets()
    {
        foreach (var (src, cap) in new[] { (Demo.Piles(), true), (Demo.Footings(), false) })
        {
            var x = Built(src); var m = PlanSession.MarksOf(x.P, R); var ids = x.P.Elements.Where(e => cap ? PileDesign.IsCap(e) : Footings.IsPad(e)).Select(e => e.Id).ToList(); Assert.NotEmpty(ids);
            Assert.All(ids, i => Assert.Equal(x.P.Elements.First(e => e.Id == i).Mark, m[i]));
            // forcat e MIDAS-it e ndajnë ndryshe: numri i fletës shkon te plani, te lista dhe te etiketa
            m[ids[0]] = "KK9"; Assert.True(x.S.UseMarks(m)); Assert.Equal("KK9", x.S.Name(x.S.Live.Elements.First(e => e.Id == ids[0]))); Assert.Contains(x.S.Floors().SelectMany(f => f.Slabs), s => s.Id == ids[0] && s.Mark == "KK9");
        }
    }

    [Fact]
    public void A_wall_has_its_mark_on_every_storey()
    {
        var x = Built(Demo.Walls()); x.S.UseMarks(PlanSession.MarksOf(x.P, R)); var res = Vk.Core.Analysis.Walls.Build(x.P, R, pools: false); int n = 0;
        foreach (var s in res.Stacks.Where(s => s.Storeys.Count > 1)) foreach (var e in s.Els) { Assert.Equal(s.Mark, x.S.Name(x.S.Live.Elements.First(q => q.Id == e.Id))); n++; }
        Assert.True(n > 20, $"{n}"); Assert.Contains(res.Stacks, s => s.Mark.StartsWith("KAFAZI"));
    }

    [Fact]
    public void A_beam_in_one_piece_over_several_spans_keeps_a_mark_for_each_span()
    {
        var x = Built(Demo.Build()); x.S.UseMarks(PlanSession.MarksOf(x.P, R)); var sheet = PlanSheet.Floors(x.P, R.For(x.P.Info)).Where(f => !f.Empty).ToList(); int many = 0;
        foreach (var (a, b) in x.S.Floors().Zip(sheet))
        {
            Assert.Equal(b.Beams.Select(q => q.Label), a.Beams.Select(q => q.Label));                       // plani në ekran = fleta K-SP
            foreach (var g in a.Beams.GroupBy(q => q.Id).Where(g => g.Count() > 1)) { many++; Assert.Equal(g.Count(), g.Select(q => q.Label).Distinct().Count()); }
        }
        Assert.True(many > 0);
    }

    [Fact]
    public void An_upper_floor_of_a_typical_plan_shows_its_own_beam_marks()
    {
        var x = Built(Demo.Build()); x.S.UseMarks(PlanSession.MarksOf(x.P, R));
        int other = 0;
        foreach (var (fl, l) in x.S.Floors().Where(f => f.Upper.Count > 0).SelectMany(f => f.Levels.Select(l => (f, l))))
        {
            var own = x.S.FloorOf(l)!; Assert.Equal(fl.Beams.Select(b => b.Id), own.Beams.Select(b => b.Id));      // i njëjti plan, vetëm emrat
            foreach (var (b, low) in own.Beams.Zip(fl.Beams))
            {
                double z0 = x.P.Elements.First(q => q.Id == b.Id).P1.Z, dz = l.Elev - fl.Levels.MinBy(q => Math.Abs(q.Elev - z0))!.Elev;
                var e = x.P.Of(Cat.Beam).First(e => Math.Abs(e.P1.Z - z0 - dz) < 60 && Geo.DistToSeg(b.Mid, e.P1.XY, e.P2.XY) < 300 && Math.Abs((e.P2.XY - e.P1.XY).Unit.Dot(b.U)) > 0.99);
                Assert.Equal(PlanSheet.Split(x.Mark[e.Id]).Line, PlanSheet.Split(b.Label).Line); if (b.Label != low.Label) other++;
            }
        }
        Assert.True(other > 0);
    }

    [Fact]
    public void A_typical_sheet_says_which_beams_change_on_the_upper_floors()
    {
        var x = Built(Demo.Build()); var sheets = Pipeline.PlanSheets(x.P, R, new List<string>());
        var tip = Assert.Single(sheets, s => s.Notes.Any(n => n.Contains("armim tjetër")));
        var note = tip.Notes.Single(n => n.Contains("armim tjetër"));
        Assert.Contains("KATI 4: T3 është T4", note); Assert.Contains("KATI 6 ÷ TARACA: T3 është T2", note); Assert.Contains("T3 te aksi ", note);
        Assert.All(sheets.Where(s => !s.Title.Contains("TIP")), s => Assert.DoesNotContain(s.Notes, n => n.Contains("armim tjetër")));
    }

    [Fact]
    public void Only_a_few_effects_are_written_on_the_plan()
    {
        var l = new List<PlanEffect> { new("s1", "S20", "rillogaritet", "+3.20") { Quiet = true }, new("", "", "gjithë kati", "") };
        for (int i = 0; i < 6; i++) l.Add(new($"t{i}", $"T{i}", "zgjatet", "5.00 → 5.20 m"));
        l.Add(new("k1", "K1", "jashtëqendërsi", "", Impact.Warn)); l.Add(new("k2", "K2", "nuk mbështetet më", "", Impact.Bad));
        var on = PlanEffect.OnPlan(l); Assert.Equal(new[] { "K2", "K1", "T0", "T1", "T2" }, on.Select(x => x.Name));
    }

    [Fact]
    public void A_hand_picked_sheet_goes_back_to_automatic()
    {
        var o = new Vk.Core.Drawing.SheetOptions(); Assert.Null(o.Set("SHK1", "A3V", 50, null)); Assert.Null(o.Set("", "A2", null, null));
        Assert.True(o.Holds("SHK1")); Assert.True(o.Holds("")); Assert.False(o.Holds("K-SH"));
        o.Free("SHK1"); Assert.False(o.Holds("SHK1")); Assert.False(o.For("K-SH", "SHK1").Any); Assert.True(o.Holds(""));
        o.Free(""); Assert.False(o.Holds(""));
    }
}
