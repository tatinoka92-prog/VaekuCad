using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Rregulli i Urimit: në asnjë fletë tekstet dhe kuotat nuk bien njëra mbi tjetrën.</summary>
public class SheetClashTests
{
    public static IEnumerable<object[]> Demos() => typeof(Demo).GetMethods()
        .Where(m => m.IsStatic && m.ReturnType == typeof(VkProject)).OrderBy(m => m.Name).Select(m => new object[] { m.Name });

    [Theory]
    [MemberData(nameof(Demos))]
    public void No_sheet_has_overlapping_texts(string demo)
    {
        var m = typeof(Demo).GetMethod(demo)!;
        var p = (VkProject)m.Invoke(null, m.GetParameters().Select(x => x.DefaultValue).ToArray())!;
        var r = new Urim();
        Pipeline.Detail(p, r, new());
        var bad = new List<string>(); var seen = new HashSet<string>();
        foreach (var g in new[] { SheetKinds.Plans, SheetKinds.SettingOut, SheetKinds.Cutting }.Concat(ComponentKinds.All.SelectMany(k => k.Sheets)))
            foreach (var s in g.Build(p, r, SheetOptions.Auto, new()))
                if (seen.Add(s.Code + s.Title)) bad.AddRange(Clashes(s.Content).Concat(Misread(s.Content)).Select(c => $"{s.Code}: {c}"));
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(30)));
    }

    /// <summary>
    /// Kuota që lexohet gabim: teksti i një segmenti qëndron në vijë te një segment tjetër, teksti i të cilit është diku tjetër
    /// ("25 | 42.5 | 90" që dilte "42.5 | 25 | 90").
    /// </summary>
    internal static IEnumerable<string> Misread(Vk.Core.Drawing.Drawing d)
    {
        var all = d.Items.OfType<Dim>().ToList();
        foreach (var a in all.Where(q => q.Shift != 0 && q.Lift == 0))
        {
            var u = (a.B - a.A).Unit; var at = (a.DA + a.DB) / 2 + u * a.Shift;
            foreach (var b in all.Where(q => !ReferenceEquals(q, a) && (q.Lift != 0 || Math.Abs(q.Shift) > (q.DB - q.DA).Len / 2)))   // teksti i tij doli jashtë segmentit
            {
                var w = b.DB - b.DA; double l = w.Len, s = (at - b.DA).Dot(w.Unit);
                if (Math.Abs(w.Unit.Cross(u)) < 0.01 && Math.Abs((at - b.DA).Cross(w.Unit)) < 0.05 && s > 0.02 && s < l - 0.02) yield return $"kuota {a.Value} lexohet si vlera e segmentit {b.Value} te ({at.X:0}, {at.Y:0})";
            }
        }
    }

    /// <summary>Tekstet horizontale dhe vertikale (të pjerrëtave u mbivendoset kutia, jo shkrimi) dhe tekstet e kuotave.</summary>
    internal static IEnumerable<string> Clashes(Vk.Core.Drawing.Drawing d)
    {
        static bool Square(double a) { var q = Math.Abs(a) % (Math.PI / 2); return q < 0.02 || q > Math.PI / 2 - 0.02; }
        var t = d.Items.OfType<Text>().Where(x => Square(x.Rot)).Select(x => { var b = Box.Empty; x.Extend(ref b); return (x.S, B: b); })
            .Concat(d.Items.OfType<Dim>().Where(x => Square(Math.Atan2((x.B - x.A).Y, (x.B - x.A).X))).Select(x => (S: "kuota " + x.Value, B: x.TextBox))).ToList();
        for (int i = 0; i < t.Count; i++)
            for (int j = i + 1; j < t.Count; j++)
                if (t[i].B.Inflate(-0.225).Overlaps(t[j].B.Inflate(-0.225), 0))
                    yield return $"'{t[i].S}' mbi '{t[j].S}' te ({t[i].B.Center.X:0}, {t[i].B.Center.Y:0})";
    }

    /// <summary>Soleta e plotë e kthyer në traveta te dritarja e planit: zinxhirët e travetave nuk bien mbi etiketat.</summary>
    [Theory, InlineData(SlabKind.JoistCross), InlineData(SlabKind.JoistOne)]
    public void A_slab_changed_to_joists_keeps_the_texts_apart(SlabKind kind)
    {
        var p = Demo.Plans(); var r = new Urim();
        foreach (var g in p.Elements.Where(e => e.Cat == Cat.Slab && PlanSheet.KindOf(e) == SlabKind.Solid).GroupBy(e => Math.Round(e.Outline[0].Z)).ToList())
        {
            var e = g.OrderByDescending(x => Math.Abs(Geo.Area(x.Outline.Select(q => q.XY).ToList()))).First();
            Assert.True(PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Slab, Ids = { e.Id }, Type = SlabTypes.TypeOf(kind, 300), B = 300 }).Ok);
        }
        Pipeline.Detail(p, r, new());
        var bad = SheetKinds.Plans.Build(p, r, SheetOptions.Auto, new()).SelectMany(s => Clashes(s.Content).Select(c => $"{s.Code}: {c}")).ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    [Fact]
    public void Narrow_dimensions_next_to_each_other_do_not_share_the_same_place()
    {
        var d = new Vk.Core.Drawing.Drawing();
        double x = 0; var row = new List<Dim>();
        foreach (var l in new[] { 4.5, 0.5, 3, 0.5, 56 }) { row.Add(new Dim(new P2(x, 0), new P2(x + l, 0), 6, 100, Layers.Dim)); x += l; }
        d.DimRow(row);
        var dims = d.Items.Cast<Dim>().ToList();
        Assert.Equal(new[] { "45", "5", "30", "5", "560" }, dims.Select(q => q.Value));
        Assert.Contains(dims, q => q.Lift > 0);
        Assert.Empty(Clashes(d));
        // paketa e fletëve e ruan ngritjen e tekstit
        var pack = new SheetPack(); pack.Sheets.Add(new PackSheet { Drawing = d });
        using var ms = new MemoryStream(); pack.Write(ms); ms.Position = 0;
        Assert.Equal(dims.Select(q => q.Lift), SheetPack.Read(ms).Sheets[0].Drawing.Items.Cast<Dim>().Select(q => q.Lift));
    }

    [Theory]
    [InlineData("2.5 4.25 9 4.25 2.5")]
    [InlineData("2.5 2.5 2.5 47")]
    [InlineData("47 2.5 1.2 2.5")]
    public void A_shifted_dimension_is_never_read_as_the_value_of_its_neighbour(string lengths)
    {
        var len = lengths.Split(' ').Select(q => double.Parse(q, System.Globalization.CultureInfo.InvariantCulture));
        var d = new Vk.Core.Drawing.Drawing(); double x = 0; var row = new List<Dim>();
        foreach (var l in len) { row.Add(new Dim(new P2(x, 0), new P2(x + l, 0), 3, 100, Layers.Dim)); x += l; }
        d.DimRow(row);
        Assert.Empty(Misread(d)); Assert.Empty(Clashes(d));
        // te rreshti i vijës tekstet mbajnë rendin e segmenteve
        var line = d.Items.Cast<Dim>().Where(q => q.Lift == 0).Select(q => ((q.DA + q.DB) / 2).X + q.Shift).ToList();
        Assert.Equal(line.OrderBy(q => q), line);
    }

    /// <summary>Skaji i radierit: 125 | 25 | 50 dilte "12525" – mes dy shifrave në të njëjtën vijë duhet të paktën 1 mm.</summary>
    [Theory]
    [InlineData("34.5 5 12.5 2.5 5")]
    [InlineData("5 2.5 12.5 5 34.5")]
    [InlineData("12.5 2.5 12.5")]
    public void Neighbour_numbers_do_not_read_as_one(string lengths)
    {
        var d = new Vk.Core.Drawing.Drawing(); double x = 0; var row = new List<Dim>();
        foreach (var l in lengths.Split(' ').Select(q => double.Parse(q, System.Globalization.CultureInfo.InvariantCulture))) { row.Add(new Dim(new P2(x, 0), new P2(x + l, 0), 6, 100, Layers.Dim)); x += l; }
        d.DimRow(row);
        foreach (var g in d.Items.Cast<Dim>().GroupBy(q => q.Lift > 0))
        {
            var t = g.Select(q => (X: ((q.DA + q.DB) / 2).X + q.Shift, W: TextMetrics.Width(q.Value, q.TextH), q.Value)).OrderBy(q => q.X).ToList();
            for (int i = 1; i < t.Count; i++) Assert.True(t[i].X - t[i].W / 2 - (t[i - 1].X + t[i - 1].W / 2) >= 0.99, $"{t[i - 1].Value} | {t[i].Value}");
        }
    }

    [Fact]
    public void The_slab_mark_and_the_dimensions_stay_clear_next_to_a_lift_core()
    {
        var p = Demo.TwoBuildings(); var r = new Urim(); var s = new PlanSession(p, new PlanFile(), null, r);
        var (ok, text) = PlanScript.Run(s, System.Text.Json.Nodes.JsonNode.Parse("""[{"do":"add_wall","b":25,"points":[[650,630],[850,630],[850,850],[650,850],[650,630]]}]""")!.AsArray(), "PERDHE");
        Assert.True(ok, text);
        // dera 90 cm te muri 220 cm: segmentet 25 | 40 | 90 | 40 | 25 janë më të ngushta se teksti
        var wall = PlanLevel.Of(s.Live, s.Live.Levels.First(l => l.Name == "PERDHE")).Els.First(e => e.Cat == Cat.Wall && (e.C - new P2(7500, 6300)).Len < 100);
        (ok, text) = PlanScript.Run(s, System.Text.Json.Nodes.JsonNode.Parse($$"""[{"do":"add_opening","id":"{{wall.Id}}","x":750,"y":630,"w":90,"h":210}]""")!.AsArray(), "PERDHE");
        Assert.True(ok, text);
        var b = PlanSession.Build(p, s.File, r, null); int marks = 0, halves = 0;
        foreach (var sh in Pipeline.PlanSheets(b.P, r, new()))
        {
            Assert.Empty(Clashes(sh.Content)); Assert.Empty(Misread(sh.Content));
            // boshllëku i kafazit te fleta: hapja e soletës me përmasat 175 × 195 cm
            var shafts = sh.Content.Items.OfType<Hatch>().Where(h => h.Layer == Layers.PlanSlab).SelectMany(h => h.Holes).Select(h => Geo.BoundsOf(h)).Where(o => Math.Abs(o.W - 17.5) < 3 && Math.Abs(o.H - 19.5) < 3).ToList();
            foreach (var m in sh.Content.Items.OfType<Hatch>().Where(h => h.Layer == Layers.PlanMask && h.Boundary.Count == 4 && Math.Abs((h.Boundary[0] - h.Boundary[2]).Y) < 0.01 && Math.Abs((h.Boundary[1] - h.Boundary[3]).X) < 0.01))
            { marks++; var c = (h0: m.Boundary[0], h2: m.Boundary[2]); Assert.DoesNotContain(shafts, o => o.Contains((c.h0 + c.h2) / 2)); }
            halves += sh.Content.Items.OfType<Dim>().Count(q => q.Value == "42.5");
        }
        Assert.True(marks > 20); Assert.True(halves >= 2);
    }

    [Fact]
    public void Radial_axes_keep_one_bubble_at_the_free_end()
    {
        var d = new Vk.Core.Drawing.Drawing();
        var grids = Enumerable.Range(0, 5).Select(i => new Grid { Name = $"{i + 1}", A = new P2(0, 0), B = new P2(20000, 0).Rot(i * 0.3) }).ToList();
        d.GridAxes(grids, q => q * 0.01);
        Assert.Equal(new[] { "1", "2", "3", "4", "5" }, d.Items.OfType<Text>().Select(t => t.S));
    }
}
