using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Rregulli i Urimit: muri që takon kolonë nuk krijon koloncinë; muret mes tyre (qoshe, L, T, +) po.</summary>
public class WallColumnTests(Xunit.Abstractions.ITestOutputHelper output)
{
    sealed record Ctx(VkProject P, Walls.Result R, Urim U)
    {
        public WallStack this[string mark] => R.Stacks.First(s => s.Mark == mark || s.Storeys.Any(st => st.Els.Any(e => e.Mark == mark)));
        public WallPlan Plan(WallStack s) => WallDetailer.Plan(P, R, s, U);
    }
    static Ctx Run(bool on = true) { var p = Demo.WallColumns(); var r = new Urim { WallColumnEnds = on }; return new(p, WallDetailer.Run(p, r, new List<string>()), r); }
    static readonly Lazy<Ctx> X = new(() => Run());
    static Ctx C => X.Value;

    [Fact]
    public void Wall_between_two_columns_has_no_boundary_element_of_its_own()
    {
        var s = C["M1"];
        foreach (var L in C.Plan(s).Levels)
        {
            Assert.Empty(L.Zones);
            Assert.Equal((EndKind.Column, EndKind.Column), (L.E0.Kind, L.E1.Kind));
            Assert.DoesNotContain(L.St.Bars, b => b.Part == WallPart.Hoop);
        }
    }

    [Fact]
    public void Free_ends_and_corners_without_a_column_keep_theirs()
    {
        // M2: kolona në mes, skajet e lira; M4/M5: qoshe pa kolonë; M3: skaji i lirë dhe dera
        foreach (var L in C.Plan(C["M2"]).Levels) { Assert.Equal(2, L.Zones.Count); Assert.All(L.Zones, z => Assert.DoesNotContain(L.St.Columns, c => z.Max > c.U0 && z.Min < c.U1)); }
        foreach (var m in new[] { "M4", "M5" }) foreach (var L in C.Plan(C[m]).Levels) Assert.Equal(2, L.Zones.Count);
        foreach (var L in C.Plan(C["M3"]).Levels) Assert.NotEmpty(L.Zones);
        // bazamenti: vetëm te qoshja 4/C (pa kolonë) ka koloncinë
        var corner = new P2(18000, 12000); int n = 0;
        foreach (var s in C.R.Of(WallKind.Basement))
            foreach (var L in C.Plan(s).Levels)
                foreach (var z in L.Zones) { n++; Assert.True((s.At((z.Min + z.Max) / 2, L.St.Off) - corner).Len < 1500, s.Mark); }
        Assert.Equal(2, n);
    }

    [Fact]
    public void No_wall_vertical_stands_inside_a_column()
    {
        foreach (var s in C.R.Stacks)
            foreach (var L in C.Plan(s).Levels)
                foreach (var b in L.St.Bars.Where(b => WallPart.IsVertical(b.Part)))
                    for (int i = 0; i < Math.Max(1, b.Count); i++)
                    {
                        double u = s.Local((b.Curve[^1] + b.Offset(i)).XY).X;
                        Assert.DoesNotContain(L.St.Columns, c => u > c.U0 && u < c.U1);
                    }
    }

    [Fact]
    public void Horizontals_reach_the_far_face_of_the_column_and_close_with_a_U()
    {
        var s = C["M1"];
        foreach (var L in C.Plan(s).Levels)
        {
            double lo = L.St.Columns.Min(c => c.U0), hi = L.St.Columns.Max(c => c.U1);
            var us = L.St.Bars.Where(b => b.Part == WallPart.Hor).SelectMany(b => b.Curve).Select(q => s.Local(q.XY).X).ToList();
            Assert.InRange(us.Min() - lo, 20, 80); Assert.InRange(hi - us.Max(), 20, 80);
            var caps = L.St.Bars.Where(b => b.Part == WallPart.EndCap).ToList();
            Assert.Contains(caps, b => b.Curve.Min(q => s.Local(q.XY).X) - lo is > 15 and < 80);
            Assert.Contains(caps, b => hi - b.Curve.Max(q => s.Local(q.XY).X) is > 15 and < 80);
        }
    }

    [Fact]
    public void Turned_off_the_ends_get_their_boundary_elements_again()
    {
        var x = Run(false);
        Assert.All(x.R.Stacks.SelectMany(s => s.Storeys), st => Assert.Empty(st.Columns));
        foreach (var L in x.Plan(x["M1"]).Levels.Where(L => L.St.Z0 >= 0)) Assert.NotEmpty(L.Zones);
    }

    [Fact]
    public void Every_wall_passes_and_the_column_is_checked_as_the_boundary()
    {
        var p = Demo.WallColumns(); var r = new Urim(); var log = new List<string>();
        Pipeline.Detail(p, r, log); var all = Pipeline.Check(p, r, log).Where(c => c.Cat == Cat.Wall).ToList();
        Assert.Empty(all.Where(c => c.Status == Status.Fail).Select(c => $"{c.Mark} {string.Join("; ", c.Lines.Where(l => !l.Ok).Select(l => l.Name + " " + l.Value))}"));
        var m1 = all.First(c => c.Mark == "M1");
        Assert.Contains(m1.Lines, l => l.Name == "Kolona si skaj i murit" && l.Ok);
        Assert.DoesNotContain(m1.Lines, l => l.Name.StartsWith("Ngujimi i skajeve"));
        Assert.DoesNotContain(all.First(c => c.Mark == "M4").Lines, l => l.Name == "Kolona si skaj i murit");
    }

    [Fact]
    public void Sheets_show_the_columns_and_the_basement_corner_with_a_column()
    {
        var p = Demo.WallColumns(); var log = new List<string>(); var r = new Urim(); Pipeline.Detail(p, r, log);
        var sheets = Pipeline.WallSheets(p, r, log).ToList();
        string All(Sheet s) => string.Join("|", s.Content.Items.OfType<Text>().Select(t => t.S));
        var b = sheets.First(s => s.Title.StartsWith("MURET E BAZAMENTIT")); var tx = All(b);
        Assert.Contains("QOSHJA ME KOLONË", tx); Assert.Contains("MURI TE KOLONA", tx); Assert.Contains("DETAJI I QOSHES", tx);
        Assert.Contains(b.Notes, n => n.Contains("Ku muri takon kolonë"));
        Assert.Contains("K7", All(sheets.First(s => s.Title.StartsWith("M2"))));
        foreach (var s in sheets) PitTests.NoOverlaps(s, output);
    }

    /// <summary>
    /// Muri i bazamentit 30 cm që nga kolona e qoshes arrin te muri 25 cm i kafazit vetëm me 20 cm të lirë: nuk ka vend për hekurat e vet, prandaj mbetet pjesë
    /// e murit të kafazit. Kur copa është e gjatë, të dy trashësitë janë mure më vete.
    /// </summary>
    [Theory]
    [InlineData(400, 1), InlineData(1500, 2)]
    public void AStubBetweenAColumnAndACoreWallBelongsToTheWall(double len, int walls)
    {
        Element W(string id, double x0, double x1, double t) => new() { Id = id, Cat = Cat.Wall, Mark = id, Type = $"MUR {t / 10:0}", B = t, H = 3600, P1 = new(x0, 0, 0), P2 = new(x1, 0, 0), BaseLevel = "THEMELI", TopLevel = "PERDHE" };
        var p = new VkProject { Levels = { new Level { Name = "THEMELI", Elev = 0 }, new Level { Name = "PERDHE", Elev = 3600 } }, Elements = { new Element { Id = "K", Cat = Cat.Column, Mark = "K1", B = 400, H = 400, P1 = new(0, 0, 0), P2 = new(0, 0, 3600) }, W("A", 0, len, 300), W("B", len, 5000, 250) } };
        var r = new Urim(); var res = WallDetailer.Run(p, r, new List<string>()); Assert.Equal(walls, res.Stacks.Count);
        Assert.All(p.Of(Cat.Wall), e => Assert.Contains(res.Stacks, s => s.Storeys.Any(st => st.Els.Any(x => x.Id == e.Id) && st.Bars.Any(b => WallPart.IsVertical(b.Part)))));
        Assert.DoesNotContain(Checker.Run(p, r), c => c.Cat == Cat.Wall && c.Status == Status.NoRebar);
    }
}
