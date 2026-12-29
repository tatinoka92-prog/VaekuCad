using System.Text.Json;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Mjetet "Etiketë" dhe "Kuotë" të soletave: vendosja me maus, ndjekja e elementeve, zbrapsja, ruajtja dhe fleta K-S.</summary>
public class SlabNoteTests
{
    const double W = 282, H = 196;
    sealed class Desk
    {
        public readonly VkProject P = Demo.Plans(); public readonly Urim R = Urim.Default; public SlabBench B;
        public Desk()
        {
            P.Manual = new ManualFile(); Pipeline.Detail(P, R, new List<string>(), P.Manual); var fl = PlanSheet.Floors(P, R.For(P.Info)).First(f => f.Label == "KATI 1");
            B = SlabBench.Open(P, R, fl.Slabs.OrderByDescending(s => Math.Abs(Geo.Area(s.Outer))).First().Id)!;
        }
        public double Tol { get { B.Plan(W, H, out var m); return 1.9 / m.K; } }
        public bool Click(P2 q, bool shift = false) { B.Move(q, Tol, shift); return B.Click(q, Tol, shift); }
        public bool Drag(P2 from, P2 to, bool shift = false) { B.Plan(W, H, out var m); double t = 1.9 / m.K, arm = SlabBench.Arm(m); if (!B.StartDrag(from, t, arm)) return false; B.Drag(from + (to - from) / 2, t, shift); B.Drag(to, t, shift); return B.EndDrag(); }
        /// <summary>Një shtesë sipër në drejtimin X, e zgjedhur te shtresa e saj.</summary>
        public SlabSet Bars() { var s = B.Fd.Sets.First(q => q.Role == SlabSet.Extra && q.Layer == SlabLayer.Top && q.DirX && q.Bars.Count > 8 && !q.Var); B.Show(SlabBench.RowOf(s)); return s; }
        public void Save()
        {
            string id = B.S.Id; var es = RebarEditor.Open(P, R, "soletë:" + id, bench: true)!; es.SetSlabs(B.Result()); es.ApplyTo(P, new List<string>());
            P.Manual = JsonSerializer.Deserialize<ManualFile>(JsonSerializer.Serialize(P.Manual, VkJson.Options), VkJson.Options)!; Pipeline.Detail(P, R, new List<string>(), P.Manual); B = SlabBench.Open(P, R, id)!;
        }
        public List<Sheet> Sheets() => Pipeline.SlabSheets(P, R, new List<string>(), 1, 1, null, "K-S").Where(s => s.Title.Contains("KATI 1")).ToList();
        /// <summary>Kuotë nga skaji i majtë te i djathti i shufrës së parë, me vijën <paramref name="up"/> mm mbi grupin.</summary>
        public SlabNote Dim(SlabSet s, double up = 1500)
        {
            var b = s.Bars[^1]; var (l, r) = b.S.X < b.E.X ? (b.S, b.E) : (b.E, b.S); B.Tool = SlabTool.Dim; Assert.True(Click(l), B.Message); Assert.True(Click(r), B.Message); Assert.True(Click(new P2((l.X + r.X) / 2, Math.Max(l.Y, r.Y) + up)), B.Message); return B.Notes.Last(n => !n.Label);
        }
    }
    static double Plan(SlabSet s) => (s.Bars[^1].E - s.Bars[^1].S).Len;
    static SlabDimLine Line(Desk d, SlabNote n) => SlabNotes.Measure(new SlabNotes.On(d.B.P, d.B.Fl, d.B.Fd.Sets), n)!;
    static IEnumerable<Dim> Dims(Desk d) => d.B.Plan(W, H, out _).Items.OfType<Dim>();

    [Fact]
    public void ADimensionIsPlacedWithThreeClicksAndMeasuresTheBar()
    {
        var d = new Desk(); var s = d.Bars(); var n = d.Dim(s); Assert.Equal(Plan(s), Line(d, n).Len, 1.0); Assert.Equal(SlabRow.ExtraTopX, n.Row); Assert.Equal(1500, Line(d, n).Row - s.Bars[^1].S.Y, 60.0);
        var dim = Assert.Single(Dims(d)); Assert.Equal(Num.Cm5(Plan(s)), dim.Value); Assert.Equal(SlabTool.Dim, d.B.Tool);
        // shtresa tjetër nuk e tregon
        d.B.Show(SlabRow.BotX); Assert.Empty(Dims(d)); d.B.Show(SlabRow.ExtraTopX); Assert.Single(Dims(d)); d.B.Undo(); Assert.Empty(d.B.Notes); d.B.Redo(); Assert.Single(d.B.Notes);
    }

    [Fact]
    public void NotesAreNotHandReinforcement()
    {
        var d = new Desk(); string was = string.Join("|", d.B.Fd.Sets.Select(s => s.Key)); d.Dim(d.Bars()); Assert.False(d.B.HandSlabNow); Assert.True(d.B.Dirty); Assert.Equal("", d.B.HandText); Assert.Equal(was, string.Join("|", d.B.Fd.Sets.Select(s => s.Key)));
        var h = Assert.Single(d.B.Result(), x => x.Notes.Count > 0); Assert.True(h.Empty); Assert.False(h.Blank); d.Save(); Assert.Single(d.B.Notes); Assert.False(d.B.HandSlabNow); Assert.Empty(d.P.Manual.Orphans(d.P, d.R)); Assert.Empty(SlabHand.Of(d.P, d.B.Fl)); Assert.Single(SlabHand.Of(d.P, d.B.Fl, notes: true));
    }

    [Fact]
    public void ADimensionFollowsTheGroupWhenItIsStretchedAndMoved()
    {
        var d = new Desk(); var s = d.Bars(); var n = d.Dim(s); double len = Line(d, n).Len, row = Line(d, n).Row; d.B.Tool = SlabTool.Select; d.B.Pick(d.B.IdOf(d.B.Fd.Sets.First(q => ReferenceEquals(q, s) || q.Key == s.Key && (SlabHand.Mid(q) - SlabHand.Mid(s)).Len < 1)));
        Assert.True(d.B.SetLength(len + 400)); n = d.B.Notes.Single(); Assert.Equal(len + 400, Line(d, n).Len, 1.0); Assert.True(d.B.Shift(new P2(0, 300))); n = d.B.Notes.Single(); Assert.Equal(row + 300, Line(d, n).Row, 1.0);
        // edhe pas ruajtjes; dhe kur grupi kthehet te ai i programit, kuota mbetet me të
        d.Save(); n = d.B.Notes.Single(); Assert.Equal(len + 400, Line(d, n).Len, 1.0); d.B.Pick(d.B.IdOf(d.B.Fd.Sets.Single(q => q.Hand.Length > 0))); Assert.True(d.B.ResetPicked()); Assert.Equal(len, Line(d, d.B.Notes.Single()).Len, 1.0);
    }

    [Fact]
    public void TwoAxesGiveTheGridSpacingAndOverlappingRowsBecomeAChain()
    {
        var d = new Desk(); d.Bars(); var g = d.P.Grids.Where(x => x.C is null && Math.Abs((x.B - x.A).Unit.X) < 0.01).OrderBy(x => x.A.X).ToList(); double y = Geo.BoundsOf(d.B.S.Outer).MaxY - 1730; Assert.True(g.Count > 2);
        P2 At(int i) => new(g[i].A.X, y); d.B.FitFloor(); foreach (var (a, b) in new[] { (0, 1), (1, 2) }) { d.B.Tool = SlabTool.Dim; Assert.True(d.Click(At(a)), d.B.Message); Assert.Contains($"aksi {g[a].Name}", Snap(d, At(a))); Assert.True(d.Click(At(b)), d.B.Message); Assert.True(d.Click(new P2((At(a).X + At(b).X) / 2, y + 900 + a * 60)), d.B.Message); }
        var l = d.B.Notes.Select(n => Line(d, n)).ToList(); Assert.Equal(g[1].A.X - g[0].A.X, l[0].Len, 1.0); Assert.Equal(g[2].A.X - g[1].A.X, l[1].Len, 1.0); Assert.Equal(l[0].Row, l[1].Row, 0.5);
        static string Snap(Desk d, P2 q) { d.B.Tool = SlabTool.Dim; d.B.Move(q, d.Tol, false); string t = d.B.Prompt; Assert.True(d.B.Click(q, d.Tol)); return t; }
    }

    [Fact]
    public void ShiftMeasuresStraightBetweenThePoints()
    {
        var d = new Desk(); var c = d.B.Fd.Panels.First(q => q.P.S == d.B.S).P.Rect!.Value.Center; c = new P2(Num.Round(c.X, 10), Num.Round(c.Y, 10)); d.B.Tool = SlabTool.Dim; d.B.Show(SlabRow.ExtraTopX); double t = 20;
        foreach (var q in new[] { c, c + new P2(300, 400), c + new P2(500, 0) }) { d.B.Move(q, t, true); Assert.True(d.B.Click(q, t, true), d.B.Message); } Assert.Equal(500, Line(d, d.B.Notes.Single()).Len, 1.0);
        // pa Shift, me miun sipër: matet përgjatë rrjetës; anash: tërthor saj
        d.B.Undo(); foreach (var (q, len) in new[] { (new P2(150, 1500), 300.0), (new P2(1800, 200), 400.0) }) { d.B.Tool = SlabTool.Dim; Assert.True(d.B.Click(c, t, true)); Assert.True(d.B.Click(c + new P2(300, 400), t, true)); Assert.True(d.B.Click(c + q, t)); Assert.Equal(len, Line(d, d.B.Notes.Last()).Len, 1.0); }
    }

    [Fact]
    public void TheLineIsDraggedAndDeleteRemovesTheDimension()
    {
        var d = new Desk(); var s = d.Bars(); var l = Line(d, d.Dim(s)); d.B.Tool = SlabTool.Select; var at = (l.Da + l.Db) / 2; Assert.True(d.Drag(at, at + new P2(200, 500))); var m = Line(d, d.B.Notes.Single()); Assert.Equal(l.Row + 500, m.Row, 30.0); Assert.Equal(l.Len, m.Len, 1.0);
        Assert.NotNull(d.B.Note); Assert.Contains("Kuota", d.B.Prompt); Assert.True(d.B.DeletePicked()); Assert.Empty(d.B.Notes); d.B.Undo(); Assert.Single(d.B.Notes); at = (m.Da + m.Db) / 2; Assert.True(d.Click(at)); Assert.NotNull(d.B.Note); Assert.True(d.B.Escape()); Assert.Null(d.B.Note);
    }

    [Fact]
    public void ALabelStaysWhereItWasPutAndTheSheetUsesThatPlace()
    {
        var d = new Desk(); var s = d.Bars(); var to = SlabHand.Mid(s) + new P2(700, 1650); d.B.Tool = SlabTool.Label; Assert.False(d.Click(new P2(-50000, -50000))); Assert.True(d.Click(s.Bars[s.Count / 2].Mid), d.B.Message); Assert.Contains("ku del etiketa", d.B.Prompt); Assert.True(d.Click(to), d.B.Message);
        P2 Circle() { var pl = d.B.Plan(W, H, out var m); return pl.Items.OfType<Circle>().Where(c => !c.Fill).Select(c => m.From(c.C)).MinBy(c => (c - to).Len); } Assert.True((Circle() - to).Len < 60);
        // një etiketë për grup: vendosja e dytë zëvendëson të parën
        Assert.True(d.Click(d.B.Fd.Sets.First(q => q.Key == s.Key && (SlabHand.Mid(q) - SlabHand.Mid(s)).Len < 1).Bars[1].Mid)); Assert.True(d.Click(to = to + new P2(500, 0))); Assert.Single(d.B.Notes); Assert.True((Circle() - to).Len < 60);
        d.Save(); Assert.True((Circle() - to).Len < 60);
        int nr = 0; bool hit = false; foreach (var x in d.Sheets()) foreach (var c in x.Content.Items.OfType<Circle>()) { nr++; hit |= x.Content.Items.OfType<Line>().Any(q => q.Layer == Layers.BarThin && ((q.B - c.C).Len - c.R) is > -0.05 and < 0.05); } Assert.True(nr > 0 && hit);
    }

    [Fact]
    public void ALabelOfTheProgramGroupFollowsItWhenTheGroupBecomesHandMade()
    {
        var d = new Desk(); var s = d.Bars(); var mid = SlabHand.Mid(s); d.B.Tool = SlabTool.Label; Assert.True(d.Click(s.Bars[s.Count / 2].Mid)); Assert.True(d.Click(mid + new P2(0, 1500))); var n = d.B.Notes.Single(); Assert.Null(n.Set); Assert.NotNull(n.Of);
        d.B.Tool = SlabTool.Select; d.B.Pick(d.B.IdOf(d.B.Fd.Sets.First(q => q.Role == s.Role && q.Layer == s.Layer && (SlabHand.Mid(q) - mid).Len < 1))); Assert.True(d.B.Shift(new P2(1000, 0))); n = d.B.Notes.Single(); Assert.NotNull(n.Set); d.B.PickNote(n.Id); Assert.Equal(mid.X + 1000, SlabHand.Mid(d.B.NoteSet!).X, 1.0);
        // kur grupi hiqet, etiketa nuk ruhet më
        d.B.Pick(n.Set!); Assert.True(d.B.DeletePicked()); Assert.DoesNotContain(d.B.Result(), h => h.Notes.Any(q => q.Set == n.Set && SlabNotes.Alive(new SlabNotes.On(d.B.P, d.B.Fl, d.B.Fd.Sets), q)));
    }

    [Fact]
    public void TheSheetShowsTheDimensionOnItsOwnLayer()
    {
        var d = new Desk(); int Count(string t) => d.Sheets().Sum(x => x.Content.Items.OfType<Dim>().Count(q => q.Value == t)); var s = d.Bars(); var c = d.B.Fd.Panels.First(q => q.P.S == d.B.S).P.Rect!.Value.Center; c = new P2(Num.Round(c.X, 10), Num.Round(c.Y, 10)); int was = Count("123");
        d.B.Tool = SlabTool.Dim; foreach (var q in new[] { c, c + new P2(1230, 0), c + new P2(600, 700) }) Assert.True(d.B.Click(q, 20, true), d.B.Message); Assert.Equal(1230, Line(d, d.B.Notes.Single()).Len, 1.0); d.Save(); Assert.Equal(was + 1, Count("123"));
    }
}
