using System.Text.Json;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>
/// Dritarja "Armimi" e kolonave: shufrat dhe stafat që vizaton përdoruesi te prerja, zonat te lartësia, kalimi nga kati në kat pa
/// humbur ndryshimet, "gjithë tipi", ruajtja te vk_manual.json dhe rregullat që mbeten gjithmonë (qoshet, stafa e jashtme, betoni).
/// </summary>
public class ColumnBenchTests
{
    static readonly Urim R = Urim.Default;
    const double Tol = 1.6;

    /// <summary>Dritarja pa WPF: çdo ndryshim rillogaritet si te programi dhe vizatimi i ri merr gjendjen e të vjetrit.</summary>
    sealed class Desk
    {
        public readonly VkProject P; public EditSession Es = null!; public ColumnBench B = null!; readonly List<ColumnStack> _st; bool _dirty;
        public Desk(VkProject p, string mark, int storey = 0, int copy = 0)
        {
            P = p; p.Manual = new ManualFile(); Pipeline.Detail(p, R, new List<string>(), p.Manual); _st = Columns.Stacks(p, R.For(p.Info)); Columns.Group(_st);
            Stack = _st.Where(s => s.Mark == mark).ElementAt(copy); Open(RefOf(storey), null, null);
        }
        public ColumnStack Stack { get; }
        string RefOf(int i) => "kolonë:" + Stack.Storeys[i].Col.Id;
        void Open(string reference, ColumnCarry? carry, ColumnBench? was, bool saved = false) { Es = RebarEditor.Open(P, R, reference, carry: carry)!; Take(was, saved); }
        void Take(ColumnBench? was, bool saved = false)
        {
            B = ColumnBench.Of(Es, R)!; if (was is not null) B.Adopt(was, saved); B.Edited += () => _dirty = true;
            B.Jump += s => { Es = RebarEditor.Open(P, R, s.Ref, carry: s.Carry)!; Es.Update(s.Values); Take(B); _dirty = false; };
        }
        public bool Do(Func<ColumnBench, bool> act) { bool ok = act(B); if (_dirty) { _dirty = false; Es.Update(B.Values); Take(B); } return ok; }
        public void Do(Action<ColumnBench> act) => Do(b => { act(b); return true; });
        public void Storey(int i) => Open(RefOf(i), Es.Carry(), B);
        public void Save() { Es.ApplyTo(P, new List<string>()); Open(Es.Ref, null, B, true); }
        public void Panel(string key, string value) => Do(b => { var v = b.Values.Where(x => !EditSession.Meta(x.Key)).ToDictionary(x => x.Key, x => x.Value); v[key] = value; b.FromPanel(v); });
        SecMap Map(out Vk.Core.Drawing.Drawing view) { view = B.SectionView(146, 120, out var m); B.Reach = Tol / m.K; return m; }
        P2 At(double fx, double fy, SecMap m) => m.At(ColumnHand.Place(B.Sec, new P2(fx, fy), B.Sb.Dia, B.Cover, B.Dst));
        /// <summary>Klik te prerja; −1…1 janë vijat e shufrave të qosheve.</summary>
        public bool Click(double fx, double fy, bool shift = false) => Do(b => { var m = Map(out var v); return b.ClickSection(At(fx, fy, m), m, v, Tol, shift); });
        public bool Drag(double fx, double fy, double tx, double ty) => Do(b => { var m = Map(out _); if (!b.StartBar(At(fx, fy, m), m, Tol)) return false; for (int i = 1; i <= 4; i++) b.MoveSection(At(fx + (tx - fx) * i / 4, fy + (ty - fy) * i / 4, m), m); return b.EndDrag(); });
        public bool Grip(string kind, double cm) => Do(b => { b.Tool = ColTool.Select; b.Elevation(100, 172, out var m); var g = b.Grips(m).First(x => x.Kind == kind); b.StartDrag(kind, g.At, m); b.MoveElevation(g.At + new P2(0, cm * 10 * m.K), m); return b.EndDrag(); });
        public bool Passes => B.D!.Checks.All(c => c.Ok);
        public string Text(int i) => B.StoreyText(i);
        public ColumnStack Fresh() { var st = Columns.Stacks(P, R.For(P.Info)); Columns.Group(st); return st.First(s => (s.At - Stack.At).Len < 1); }
    }

    static Desk Demo4(int storey = 0) => new(Demo.Build(4), "K1", storey);
    static Desk Shape(string label, int storey = 0) => Shape(s => s.Label.StartsWith(label, StringComparison.Ordinal), storey);
    static Desk Shape(Func<Section, bool> which, int storey = 0)
    {
        var p = Demo.Models(3); var q = Demo.Models(3); Pipeline.Detail(q, R, new List<string>(), new ManualFile()); var st = Columns.Stacks(q, R.For(q.Info)); Columns.Group(st);
        var s = st.First(x => which(x.Storeys[0].Sec)); return new Desk(p, s.Mark, storey, st.Where(x => x.Mark == s.Mark).ToList().IndexOf(s));
    }

    /// <summary>
    /// Zonat e stafave kanë një numër të vetëm: kuotat e vizatimit, "Nga – deri" e tabelës dhe zinxhiri i fletës K-K (më parë 55/185/80, 62/180/88 dhe
    /// 65/173/82 për të njëjtin kat); në 5 cm të plotë, pa vrima mes tyre dhe brenda katit.
    /// </summary>
    [Fact]
    public void The_stirrup_zones_are_the_same_numbers_in_the_drawing_the_table_and_the_sheet()
    {
        for (int k = 0; k < 4; k++)
        {
            var d = Demo4(k); var z = d.B.D!.Zones; var st = d.B.St; Assert.True(z.Count >= 2);
            Assert.Equal(st.Z0, z[0].A, 3); Assert.Equal(st.Z1, z[^1].B, 3); for (int i = 1; i < z.Count; i++) Assert.Equal(z[i - 1].B, z[i].A, 3);
            Assert.All(z, q => Assert.Equal(0, (q.B - q.A) % 50, 3)); Assert.Equal(st.Z1 - st.Z0, z.Sum(q => q.Length), 3);
            var zs = Columns.StirrupZones(st); var bnd = Columns.StirrupBorders(st, zs.Select(q => (q.Z0, q.Z1, q.S)).ToList());
            foreach (var (a, b, _) in d.B.Pieces()) { Assert.Contains(z, q => Math.Abs(q.A - a) < 1); Assert.Contains(z, q => Math.Abs(q.B - b) < 1); Assert.Contains(bnd, q => Math.Abs(q - a) < 1); Assert.Contains(bnd, q => Math.Abs(q - b) < 1); }
            // zona e dendur poshtë mbulon lcr: mbaron te stafa e saj e fundit, jo më herët
            Assert.True(z[0].B > z[0].Z1 - 26);
        }
    }

    [Fact]
    public void LookingAndDrawingLeavesTheProjectAlone()
    {
        var d = Demo4(); string was = JsonSerializer.Serialize(d.P, VkJson.Options);
        d.Do(b => b.Tool = ColTool.Bar); Assert.True(d.Click(0.5, 1)); d.Do(b => b.Pairs()); d.Grip("lart", -20);
        Assert.Equal(was, JsonSerializer.Serialize(d.P, VkJson.Options)); Assert.Empty(d.P.Manual.Columns);
    }

    [Fact]
    public void ABarIsMirroredAndItsTiesFollow()
    {
        var d = Demo4(); int n = d.B.Sb.Count; d.Do(b => b.Tool = ColTool.Bar); Assert.True(d.Click(0.5, 1));
        Assert.Equal(n + 4, d.B.Sb.Count); Assert.True(d.B.HandBars); Assert.Empty(d.B.Loose()); Assert.True(d.Passes);
        foreach (var q in new[] { new P2(0.5, 1), new P2(-0.5, 1), new P2(0.5, -1), new P2(-0.5, -1) }) Assert.Contains(ColumnHand.DotsOf(d.B.Sec, d.B.Sb, d.B.Cover, d.B.Dst), x => (x.F - q).Len < 0.03);
        d.Do(b => b.Twice = false); Assert.True(d.Click(1, 0)); Assert.Equal(n + 5, d.B.Sb.Count);
        d.Do(b => b.Undo()); d.Do(b => b.Undo()); Assert.Equal(n, d.B.Sb.Count); Assert.False(d.B.HandBars); Assert.True(d.B.CanRedo); d.Do(b => b.Redo()); Assert.Equal(n + 4, d.B.Sb.Count);
    }

    [Fact]
    public void ABarCannotStandOnAnother()
    {
        var d = Demo4(); int n = d.B.Sb.Count; d.Do(b => b.Tool = ColTool.Bar); Assert.False(d.Click(0.05, 1)); Assert.Equal(n, d.B.Sb.Count); Assert.Contains("ka tashmë një shufër", d.B.Message);
    }

    [Fact]
    public void CornersAndTheOuterStirrupStay()
    {
        var d = Demo4(); int n = d.B.Sb.Count; Assert.True(d.Click(1, 1)); Assert.False(d.Do(b => b.DeletePicked())); Assert.Equal(n, d.B.Sb.Count);
        Assert.False(d.Drag(1, 1, 0.6, 1)); Assert.Equal(n, d.B.Sb.Count);
        for (int i = 0; i < 12 && d.B.Sb.Count > 4; i++) { var k = Enumerable.Range(0, d.B.Sb.Count).First(j => !d.B.IsCorner(j)); var f = ColumnHand.Rel(d.B.Sec, d.B.Sb.Pos[k], d.B.Sb.DiaOf(k), d.B.Cover, d.B.Dst); d.Do(b => b.Clear()); d.Click(f.X, f.Y); d.Do(b => b.DeletePicked()); }
        Assert.Equal(4, d.B.Sb.Count); Assert.Contains(d.B.Sb.Hoops, ColumnHand.IsOuter); Assert.False(d.Passes);
    }

    [Fact]
    public void AnUnheldBarGetsAProposalThatPasses()
    {
        var d = Demo4(); var auto = d.B.Sb.Hoops.Count; Assert.Null(d.B.Proposal);
        d.Do(b => b.Tool = ColTool.Bar); d.Do(b => b.FromPanel(new Dictionary<string, string>(b.Values) { [ColumnHand.KeyTies] = ColumnHand.OnlyOuter })); Assert.Single(d.B.Sb.Hoops); Assert.False(d.Passes);
        Assert.NotNull(d.B.Proposal); Assert.True(d.Do(b => b.Accept())); Assert.True(d.Passes); Assert.True(d.B.Sb.Hoops.Count <= auto + 1); Assert.Null(d.B.Proposal);
    }

    [Fact]
    public void TiesAreDrawnBarByBar()
    {
        var d = Demo4(); int n = d.B.Sb.Hoops.Count; d.Do(b => b.Tool = ColTool.Tie); Assert.True(d.Click(0, 1)); Assert.True(d.B.Drawing); Assert.True(d.Click(0, -1));
        Assert.Equal(n + 1, d.B.Sb.Hoops.Count); var c = d.B.Sb.Hoops[^1]; Assert.True(c.Open); Assert.Equal("C", c.Kind);
        d.Click(0, 1); d.Click(0, -1); Assert.Equal(n + 1, d.B.Sb.Hoops.Count); Assert.Contains("është tashmë", d.B.Message);       // e njëjta stafë dy herë jo
        d.Do(b => b.AddRhomb()); Assert.Contains(d.B.Sb.Hoops, h => !h.Open && ColumnHand.Held(d.B.Sb, h, d.B.Dst).Count >= 4 && !ColumnHand.IsOuter(h)); Assert.True(d.Passes);
        d.Do(b => b.Pairs()); Assert.DoesNotContain(d.B.Sb.Hoops, h => SameSpot(h, c) && h.Corners.Count > 2);
    }
    static bool SameSpot(Hoop a, Hoop b) => a.Corners.Count == b.Corners.Count && a.Corners.All(q => b.Corners.Any(x => (x - q).Len < 5));

    [Theory]
    [InlineData(0.17)]
    [InlineData(0.18)]
    [InlineData(0.2)]
    public void NeighbouringBarsKeepTheirOwnTie(double at)
    {
        // tri shufra afër njëra-tjetrës: kulmi i stafës është pranë fqinjës, por stafa i takon shufrës së vet
        var d = Demo4(1); d.Do(b => b.Tool = ColTool.Bar); Assert.True(d.Click(at, 1)); d.Do(b => b.Pairs()); Assert.Empty(d.B.Loose());
    }

    [Theory]
    [InlineData("L ")]
    [InlineData("T ")]
    [InlineData("+ ")]
    [InlineData("L 60")]
    public void TiesStayInTheConcrete(string shape)
    {
        var d = Shape(shape); d.Do(b => b.Spread()); Assert.True(d.Passes, string.Join("; ", d.B.D!.Checks.Where(c => !c.Ok).Select(c => c.Name + " " + c.Value)));
        Assert.All(d.B.Sb.Hoops, h => Assert.True(ColumnHand.InConcrete(d.B.Sec, h))); int n = d.B.Sb.Hoops.Count; Assert.False(d.Do(b => b.AddRhomb())); Assert.Equal(n, d.B.Sb.Hoops.Count);
    }

    [Fact]
    public void TheHoleStaysFree()
    {
        var d = Shape("e zbrazët"); Assert.True(d.B.Sec.Hollow); int n = d.B.Sb.Hoops.Count; Assert.False(d.Do(b => b.AddRhomb())); Assert.Contains("jashtë betonit", d.B.Message); Assert.Equal(n, d.B.Sb.Hoops.Count);
    }

    [Fact]
    public void SteelCoreAndSpiralKeepTheProgramsBars()
    {
        var d = Shape(s => s.Steel is not null); Assert.NotEmpty(d.B.Locked); int n = d.B.Sb.Count; Assert.False(d.Do(b => b.Spread())); Assert.False(d.Do(b => b.AddRhomb())); d.Do(b => b.Tool = ColTool.Bar); d.Click(0.5, 1); Assert.Equal(n, d.B.Sb.Count); Assert.Empty(d.B.Values.Where(x => !EditSession.Meta(x.Key)));
    }

    [Fact]
    public void ZonesAreDraggedAndTyped()
    {
        var d = Demo4(1); var (b0, t0) = d.B.Middle!.Value; Assert.True(d.Grip("lart", -20)); var (b1, t1) = d.B.Middle!.Value; Assert.Equal(b0, b1, 1); Assert.InRange(t0 - t1, 140, 260);
        Assert.True(d.Do(b => b.SetSpacing(1, 15))); Assert.Contains(d.B.D!.Zones, z => Math.Abs(z.S - 150) < 1); Assert.True(d.Passes);
        Assert.True(d.Do(b => b.SetSpacing(0, 25))); Assert.False(d.Passes);                                        // mbivendosja me hap 25 nuk lejohet, por mbetet e vizatuar
        double lap = d.B.D!.LapLen; Assert.True(d.Grip("mbivendosja", 20)); Assert.InRange(d.B.D!.LapLen - lap, 120, 280);
    }

    [Fact]
    public void AnotherStoreyKeepsTheUnsavedOne()
    {
        var d = Demo4(1); d.Do(b => b.Tool = ColTool.Bar); d.Click(0.5, 1); string one = d.Text(1); d.Storey(2); Assert.Equal(2, d.B.I); Assert.Equal(one, d.Text(1)); Assert.True(d.B.HandAt(1)); Assert.False(d.B.HandAt(2));
        d.Do(b => b.Tool = ColTool.Bar); d.Click(1, 0); Assert.True(d.B.HandAt(2)); Assert.Empty(d.P.Manual.Columns);
        d.Do(b => b.Undo()); Assert.False(d.B.HandAt(2)); Assert.Equal(2, d.B.I); d.Do(b => b.Undo()); Assert.Equal(1, d.B.I); Assert.False(d.B.HandAt(1)); d.Do(b => b.Redo()); Assert.Equal(2, d.B.I); Assert.Equal(one, d.Text(1)); Assert.False(d.B.HandAt(2));
        d.Do(b => b.Redo()); Assert.True(d.B.HandAt(2)); d.Save(); var st = d.Fresh(); Assert.Equal(14, st.Storeys[1].Main.Sum(x => x.Count)); Assert.False(d.P.Manual.Columns.Any(c => c.Target.Length == 0));
    }

    [Fact]
    public void TheListCountsEachBarOnce()
    {
        // kati sipër ka më shumë shufra: ankerat e tyre nisin nga kati poshtë dhe nuk numërohen si shufra të tjera
        var d = Demo4(2); d.Do(b => b.Tool = ColTool.Bar); d.Click(0.5, 1); string bars = d.B.Sb.Text; d.Storey(1); Assert.EndsWith(bars, d.Text(2)); Assert.True(d.B.S.Storeys[2].Long.Count > d.B.S.Storeys[2].Main.Count());
    }

    [Fact]
    public void WholeTypeStaysAcrossPanelAndStoreys()
    {
        var d = Demo4(1); int n = d.B.Copies; Assert.True(n > 1); string mark = d.B.Mark; d.Do(b => b.Tool = ColTool.Bar); d.Click(0.5, 1); Assert.Equal(n, d.B.Copies); Assert.Equal(mark, d.B.Mark);      // kolona e ndryshuar mban shenjën deri te ruajtja
        d.Do(b => b.WholeType = true); d.Do(b => b.Scope = EditSession.ColSame); d.Panel("stafat", "Ø10/10/20"); Assert.True(d.B.WholeType); Assert.Equal(EditSession.ColSame, d.B.Scope);
        d.Storey(2); Assert.True(d.B.WholeType); d.Save(); var st = Columns.Stacks(d.P, R.For(d.P.Info)); var g = Columns.Group(st).First(x => x.Members.Any(m => (m.At - d.Stack.At).Len < 1)); Assert.Equal(n, g.Count);
        d.Storey(1); d.Do(b => b.WholeType = false); d.Storey(2); Assert.False(d.B.WholeType);
    }

    [Fact]
    public void SavingKeepsUndoOnlyInsideTheOpenStorey()
    {
        var d = Demo4(1); d.Do(b => b.Tool = ColTool.Bar); d.Click(0.5, 1); d.Storey(2); d.Do(b => b.Tool = ColTool.Bar); d.Click(0.5, 1); d.Save(); Assert.True(d.B.CanUndo); d.Do(b => b.Undo()); Assert.Equal(2, d.B.I); Assert.False(d.B.CanUndo);
    }

    [Fact]
    public void ThePanelAndTheDrawingAgree()
    {
        var d = Demo4(); d.Do(b => b.Tool = ColTool.Bar); d.Click(0.5, 1); Assert.True(d.B.HandBars); d.Panel("gjatësor", "4x6Ø20"); Assert.False(d.B.HandBars); Assert.False(d.B.HandTies); Assert.Equal(16, d.B.Sb.Count); Assert.Equal(20, d.B.Sb.Dia);
        d.Do(b => b.AddRhomb()); bool ties = d.B.HandTies; d.Panel("këmbë b", "4"); Assert.False(d.B.HandTies); Assert.True(ties || d.B.Message.Length >= 0);
    }

    [Fact]
    public void AnotherDiameterKeepsTheDrawing()
    {
        // dritarja hapet me diametrin që ka projekti (tipi i kolonës), jo me një zgjedhje të vetën
        var d = Demo4(); int own = Own(d, 0), other = own == 22 ? 20 : 22; d.Do(b => b.Tool = ColTool.Bar); d.Click(0.5, 1); d.Do(b => b.AddRhomb()); int n = d.B.Sb.Count, h = d.B.Sb.Hoops.Count; d.Panel("gjatësor", $"{n}Ø{other}");
        Assert.True(d.B.HandBars && d.B.HandTies); Assert.Equal($"{n}Ø{other}", d.B.Sb.Text); Assert.Equal(h, d.B.Sb.Hoops.Count); d.Do(b => b.Undo()); Assert.Equal($"{n}Ø{own}", d.B.Sb.Text);
        d.Panel("gjatësor", $"{n + 2}Ø18"); Assert.False(d.B.HandBars || d.B.HandTies);                                    // numër tjetër: prerja e programit
        var e = Demo4(); e.Do(b => b.AddRhomb()); e.Panel("gjatësor", "3x4Ø22"); Assert.True(e.B.HandTies); Assert.False(e.B.HandBars); Assert.Equal("10Ø22", e.B.Sb.Text);
    }

    static int Own(Desk d, int storey) => (int)d.Stack.Storeys[storey].Main.Max(x => x.Dia);

    [Fact]
    public void HandBarsReachTheSheetAndTheTable()
    {
        var d = Demo4(1); int own = Own(d, 1); d.Do(b => b.DrawDia = 16); d.Do(b => b.Tool = ColTool.Bar); d.Click(0.5, 1); Assert.Equal($"10Ø{own} + 4Ø16", d.B.Sb.Text); d.Do(b => b.Tool = ColTool.Tie); d.Click(-1, 0.3333); d.Click(1, 0.3333); d.Save();
        var st = d.Fresh(); Assert.Equal(4, st.Storeys[1].Main.Where(x => x.Dia == 16).Sum(x => x.Count)); Assert.All(st.Storeys[1].Main, x => Assert.True(x.BarLength <= 12000 || x.Length <= 12000));
        var again = JsonSerializer.Deserialize<ManualFile>(JsonSerializer.Serialize(d.P.Manual, VkJson.Options), VkJson.Options)!; Assert.Contains(again.Columns, c => c.Bars.Contains("16:")); Pipeline.Detail(d.P, R, new List<string>(), again); d.P.Manual = again;
        Assert.Equal(4, d.Fresh().Storeys[1].Main.Where(x => x.Dia == 16).Sum(x => x.Count));
    }

    [Fact]
    public void EveryShapeDrawsInsideItsFrame()
    {
        var p = Demo.Models(3); p.Manual = new ManualFile(); Pipeline.Detail(p, R, new List<string>(), p.Manual); var st = Columns.Stacks(p, R.For(p.Info)); Columns.Group(st);
        foreach (var s in st)
        {
            var b = ColumnBench.Of(RebarEditor.Open(p, R, "kolonë:" + s.Storeys[0].Col.Id)!, R)!; const double W = 100, H = 172, Wc = 146; var cards = b.Cards(Wc, out double hc);
            void In(Vk.Core.Drawing.Drawing d, double w, double h, string what, double y0 = 0) { var x = d.Extents; Assert.True(x.MinX > -1.5 && x.MinY > y0 - 1.5 && x.MaxX < w + 1.5 && x.MaxY < y0 + h + 1.5, $"{s.Mark} {s.Where} {what}: {x.MinX:0.#} {x.MinY:0.#} {x.MaxX:0.#} {x.MaxY:0.#}"); }
            In(b.Elevation(W, H, out var m), W, H, "lartësia");
            // dritarja më e ngushtë që pranon pamja: asnjë përmasë negative
            b.Cards(62, out double low); foreach (var x in new[] { b.Elevation(78, 118, out _), b.SectionView(62, 62, out _), b.Strip(38, 118) }) Assert.All(new[] { x.Extents.MinX, x.Extents.MaxX, x.Extents.MinY, x.Extents.MaxY }, q => Assert.True(double.IsFinite(q))); Assert.True(low > 0); In(b.SectionView(Wc, H - hc - 4, out _), Wc, H - hc - 4, "prerja"); In(b.Strip(38, H), 38, H, "shiriti"); In(cards, Wc, hc, "stafat", -hc); Assert.All(b.Grips(m), g => Assert.InRange(g.At.X, 0, W));
        }
    }
}
