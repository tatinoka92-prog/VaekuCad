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
                if (seen.Add(s.Code + s.Title)) bad.AddRange(Clashes(s.Content).Select(c => $"{s.Code}: {c}"));
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(30)));
    }

    /// <summary>Tekstet horizontale dhe vertikale (të pjerrëtave u mbivendoset kutia, jo shkrimi) dhe tekstet e kuotave.</summary>
    static IEnumerable<string> Clashes(Vk.Core.Drawing.Drawing d)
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

    [Fact]
    public void Radial_axes_keep_one_bubble_at_the_free_end()
    {
        var d = new Vk.Core.Drawing.Drawing();
        var grids = Enumerable.Range(0, 5).Select(i => new Grid { Name = $"{i + 1}", A = new P2(0, 0), B = new P2(20000, 0).Rot(i * 0.3) }).ToList();
        d.GridAxes(grids, q => q * 0.01);
        Assert.Equal(new[] { "1", "2", "3", "4", "5" }, d.Items.OfType<Text>().Select(t => t.S));
    }
}
