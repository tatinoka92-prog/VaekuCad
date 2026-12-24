using Vk.Core;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Ifc = Vk.Core.Tests.RevitIfcTests.Ifc;

namespace Vk.Core.Tests;

/// <summary>Vendi dhe konturi i elementeve nga trupi i IFC-së, dhe kontrolli i planeve K-SP me të.</summary>
public class RevitIfcShapeTests
{
    static readonly (string Id, double X, double Y)[] Cols = { ("11", 0, 9000), ("12", 6000, 9000), ("13", 6000, 14000), ("14", 0, 14000) };
    static readonly P2[] Edge = { new(0, 9000), new(6000, 9000), new(6000, 14000), new(1000, 14000), new(0, 12000) };
    static readonly P2[] Hole = { new(2000, 10000), new(3000, 10000), new(3000, 11500), new(2000, 11500) };
    static readonly P2[] Rect = { new(0, 9000), new(6000, 9000), new(6000, 14000), new(0, 14000) };
    static List<P3> At(IEnumerable<P2> l, double z = 3000) => l.Select(q => new P3(q.X, q.Y, z)).ToList();
    static string F(double v) => Ifc.F(v);

    static VkProject Model(IEnumerable<P2> slab, params Element[] more)
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        foreach (var (id, x, y) in Cols) p.Elements.Add(new Element { Id = id, Cat = Cat.Column, Mark = "K" + id, Type = "K 40x40", B = 400, H = 400, P1 = new P3(x, y, 0), P2 = new P3(x, y, 3000) });
        p.Elements.Add(new Element { Id = "41", Cat = Cat.Slab, Type = "S20", B = 200, Outline = At(slab) }); p.Elements.AddRange(more);
        return p;
    }
    static Element Beam(string id, P2 a, P2 b, double w = 300, double h = 600) => new() { Id = id, Cat = Cat.Beam, Type = "T", B = w, H = h, P1 = new P3(a.X, a.Y, 3000), P2 = new P3(b.X, b.Y, 3000) };

    static int Loop(Ifc f, IEnumerable<P2> l)
    {
        var q = l.Append(l.First()).Select(x => f.Add($"IFCCARTESIANPOINT(({F(x.X / f.U)},{F(x.Y / f.U)}))")).ToList(); return f.Add($"IFCPOLYLINE(({string.Join(",", q.Select(i => "#" + i))}))");
    }
    static int Extrude(Ifc f, IEnumerable<P2> outer, IEnumerable<P2>? inner, double z0, double h)
    {
        int o = Loop(f, outer), pr = inner is null ? f.Add($"IFCARBITRARYCLOSEDPROFILEDEF(.AREA.,$,#{o})") : f.Add($"IFCARBITRARYPROFILEDEFWITHVOIDS(.AREA.,$,#{o},(#{Loop(f, inner)}))");
        int at = f.Add($"IFCAXIS2PLACEMENT3D(#{f.Add(f.P(0, 0, z0))},$,$)"); return f.Add($"IFCEXTRUDEDAREASOLID(#{pr},#{at},#{f.Add("IFCDIRECTION((0.,0.,1.))")},{F(h / f.U)})");
    }
    static int Body(Ifc f, int solid) => f.Shape(f.Add($"IFCSHAPEREPRESENTATION($,'Body','x',(#{solid}))"));

    /// <summary>E njëjta soletë me qoshen e prerë dhe një vrimë, si e shkruan Revit-i në raste të ndryshme.</summary>
    static void Slab(Ifc f, string how)
    {
        var zero = f.Place(new P2(0, 0), 0, new P2(1, 0)); bool opening = how is "hapje" or "prerje" or "shumëkëndësh"; int s;
        int Plane(P3 o, P3 n, P3 x) => f.Add($"IFCPLANE(#{f.Add($"IFCAXIS2PLACEMENT3D(#{f.Add(f.P(o.X, o.Y, o.Z))},#{Dir(n)},#{Dir(x)})")})"); int Dir(P3 d) => f.Add($"IFCDIRECTION(({F(d.X)},{F(d.Y)},{F(d.Z)}))");
        switch (how)
        {
            case "ekstrudim": s = Extrude(f, Edge, Hole, 2800, 200); break;
            case "hapje": s = Extrude(f, Edge, null, 2800, 200); break;
            case "prerje":      // normalja del nga materiali i gjysmëhapësirës: drejt soletës
                s = f.Add($"IFCBOOLEANCLIPPINGRESULT(.DIFFERENCE.,#{Extrude(f, Rect, null, 2800, 200)},#{f.Add($"IFCHALFSPACESOLID(#{Plane(new P3(0, 12000, 0), new P3(2, -1, 0), new P3(0, 0, 1))},.T.)")})"); break;
            case "shumëkëndësh":
            {
                int edge = Loop(f, new P2[] { new(-500, 11000), new(1000, 14000), new(1000, 15000), new(-500, 15000) }), at = f.Add($"IFCAXIS2PLACEMENT3D(#{f.Add(f.P(0, 0, 0))},$,$)");
                s = f.Add($"IFCBOOLEANCLIPPINGRESULT(.DIFFERENCE.,#{Extrude(f, Rect, null, 2800, 200)},#{f.Add($"IFCPOLYGONALBOUNDEDHALFSPACE(#{Plane(new P3(0, 0, 2000), new P3(0, 0, -1), new P3(1, 0, 0))},.T.,#{at},#{edge})")})"); break;
            }
            case "kopje":       // familja me origjinën e vet, e kthyer 90° dhe e zhvendosur te vendi
            {
                var o = new P2(6000, 9000); IEnumerable<P2> Own(P2[] l) => l.Select(q => (q - o).Rot(-Math.PI / 2));
                int rep = f.Add($"IFCSHAPEREPRESENTATION($,'Body','x',(#{Extrude(f, Own(Edge), Own(Hole), 0, 200)}))"), map = f.Add($"IFCREPRESENTATIONMAP(#{f.Add($"IFCAXIS2PLACEMENT3D(#{f.Add(f.P(0, 0, 0))},$,$)")},#{rep})");
                int op = f.Add($"IFCCARTESIANTRANSFORMATIONOPERATOR3D(#{Dir(new P3(0, 1, 0))},#{Dir(new P3(-1, 0, 0))},#{f.Add(f.P(o.X, o.Y, 2800))},1.,#{Dir(new P3(0, 0, 1))})"); s = f.Add($"IFCMAPPEDITEM(#{map},#{op})"); break;
            }
            default:
            {
                int Poly(IEnumerable<P3> l) => f.Add($"IFCPOLYLOOP(({string.Join(",", l.Select(q => "#" + f.Add(f.P(q.X, q.Y, q.Z))))}))"); var faces = new List<int>();
                foreach (double z in new[] { 2800.0, 3000 }) faces.Add(f.Add($"IFCFACE((#{f.Add($"IFCFACEOUTERBOUND(#{Poly(At(Edge, z))},.T.)")},#{f.Add($"IFCFACEBOUND(#{Poly(At(Hole, z))},.T.)")}))"));
                foreach (var l in new[] { Edge, Hole })
                    for (int i = 0; i < l.Length; i++) { var (a, b) = (l[i], l[(i + 1) % l.Length]); faces.Add(f.Add($"IFCFACE((#{f.Add($"IFCFACEOUTERBOUND(#{Poly(new[] { new P3(a.X, a.Y, 2800), new P3(b.X, b.Y, 2800), new P3(b.X, b.Y, 3000), new P3(a.X, a.Y, 3000) })},.T.)")}))")); }
                s = f.Add($"IFCFACETEDBREP(#{f.Add($"IFCCLOSEDSHELL(({string.Join(",", faces.Select(i => "#" + i))}))")})"); break;
            }
        }
        int slab = f.Item("IFCSLAB", zero, Body(f, s), "41"); if (opening) f.Void(slab, f.Item("IFCOPENINGELEMENT", zero, Body(f, Extrude(f, Hole, null, 2700, 400)), "41"));
    }
    static void Columns(Ifc f) { foreach (var (id, x, y) in Cols) f.Item("IFCCOLUMN", f.Place(new P2(x, y), 0, new P2(1, 0)), f.Shape(f.Box(0, 0, 400, 400, 3000)), id); }
    static T With<T>(Ifc f, Func<string, T> body) { var path = f.Save(); try { return body(path); } finally { File.Delete(path); } }

    [Theory, InlineData("ekstrudim"), InlineData("hapje"), InlineData("prerje"), InlineData("shumëkëndësh"), InlineData("kopje"), InlineData("brep")]
    public void The_slab_takes_its_outline_from_any_kind_of_ifc_body(string how)
    {
        foreach (var f in new[] { new Ifc(), new Ifc(304.8), new Ifc(1, 0.6, new P2(431_250_000, 4_570_000_000)) })
        {
            Columns(f); Slab(f, how);
            var (first, again, right, p) = With(f, path =>
            {
                var m = Model(Rect); var a = RevitIfc.Apply(m, path); var b = RevitIfc.Apply(m, path); var ok = Model(Edge); ok.Elements.Single(e => e.Id == "41").Holes.Add(At(Hole)); return (a, b, RevitIfc.Apply(ok, path), m);
            });
            var s = p.Elements.Single(e => e.Id == "41"); Assert.Equal((1, 0, 0), (first.Outlines, again.Outlines, right.Outlines));
            Assert.Equal(5, s.Outline.Count); Assert.All(Edge, q => Assert.Contains(s.Outline, x => (x.XY - q).Len < 2)); Assert.All(s.Outline, x => Assert.Equal(3000, x.Z, 0.5));
            Assert.All(Hole, q => Assert.Contains(Assert.Single(s.Holes), x => (x.XY - q).Len < 2));
        }
    }

    [Fact]
    public void What_revit_gives_to_beams_and_columns_stays_in_the_slab()
    {
        // trari në skaj e pret soletën te Revit-i; konturi i modelit është i plotë dhe mbetet
        var f = new Ifc(); Columns(f); f.Item("IFCBEAM", f.Place(new P2(0, 9150), 2400, new P2(1, 0)), f.Shape(f.Box(3000, 0, 6000, 300, 600)), "31");
        f.Item("IFCSLAB", f.Place(new P2(0, 0), 0, new P2(1, 0)), Body(f, Extrude(f, new P2[] { new(0, 9300), new(6000, 9300), new(6000, 14000), new(0, 14000) }, null, 2800, 200)), "41");
        var p = Model(Rect, Beam("31", new(0, 9150), new(6000, 9150)));
        var r = With(f, path => RevitIfc.Apply(p, path)); Assert.Equal((0, 0), (r.Outlines, r.Moved)); Assert.Equal(4, p.Elements.Single(e => e.Id == "41").Outline.Count);
    }

    [Fact]
    public void A_beam_beside_its_placement_line_goes_where_its_body_is()
    {
        var f = new Ifc(); Columns(f);
        f.Item("IFCBEAM", f.Place(new P2(0, 9150), 2350, new P2(1, 0)), f.Shape(f.Box(3000, 0, 5600, 300, 600)), "31");         // 15 cm anash, 5 cm poshtë
        f.Item("IFCBEAM", f.Place(new P2(0, 14050), 2400, new P2(1, 0)), f.Shape(f.Box(3000, 0, 5600, 200, 600)), "32");        // e prerë përgjatë: 20 nga 30 cm
        var p = Model(Rect, Beam("31", new(0, 9000), new(6000, 9000)), Beam("32", new(0, 14000), new(6000, 14000)));
        var (r, again) = With(f, path => (RevitIfc.Apply(p, path), RevitIfc.Apply(p, path))); Assert.Equal((1, 0), (r.Moved, again.Moved)); Assert.Contains("Vendi i trupit: 1", r.Text);
        Assert.Equal((new P3(0, 9150, 2950), new P3(6000, 9150, 2950)), (p.Elements.Single(e => e.Id == "31").P1, p.Elements.Single(e => e.Id == "31").P2)); Assert.Equal(14000, p.Elements.Single(e => e.Id == "32").P1.Y);
    }

    [Fact]
    public void The_plan_check_is_silent_when_the_plan_is_right_and_names_what_is_not()
    {
        var f = new Ifc(1, 0.6, new P2(431_250_000, 4_570_000_000)); Columns(f); Slab(f, "ekstrudim");
        f.Item("IFCBEAM", f.Place(new P2(0, 9000), 2400, new P2(1, 0)), f.Shape(f.Box(3000, 0, 5600, 300, 600)), "31");
        VkProject Right() { var p = Model(Edge, Beam("31", new(0, 9000), new(6000, 9000))); p.Elements.Single(e => e.Id == "41").Holes.Add(At(Hole)); return p; }
        With(f, path =>
        {
            var c = RevitIfc.Compare(Right(), path, Urim.Default); Assert.Empty(c.Diffs.Where(d => !d.End)); Assert.Empty(c.Undrawn); Assert.Equal(0, c.Unread); Assert.Contains("të gjitha njësoj", c.Text);
            var p = Right(); var k = p.Elements.Single(e => e.Id == "13"); k.P1 += new P3(0, 500, 0); k.P2 += new P3(0, 500, 0); p.Elements.Single(e => e.Id == "41").Holes.Clear();
            c = RevitIfc.Compare(p, path, Urim.Default); var bad = c.Diffs.Where(d => !d.End).ToList();
            Assert.Contains(bad, d => d.Cat == Cat.Column && d.Extra && Math.Abs(d.Area - 0.16) < 0.005 && (d.At - new P2(6000, 14500)).Len < 60); Assert.Contains(bad, d => d.Cat == Cat.Column && !d.Extra && (d.At - new P2(6000, 14000)).Len < 60);
            Assert.Contains(bad, d => d.Cat == Cat.Slab && d.Extra && d.Id == "41" && Math.Abs(d.Area - 1.5) < 0.01); Assert.DoesNotContain("të gjitha njësoj", c.Text);
            return 0;
        });
    }

    [Fact]
    public void Filling_the_file_ends_with_the_check_of_the_plans()
    {
        var f = new Ifc(); Columns(f); Slab(f, "brep"); string json = Path.Combine(Path.GetTempPath(), $"vk_{Guid.NewGuid():N}.json"), next = json + ".2";
        try
        {
            VkJson.Save(Model(Rect), json); var r = With(f, path => RevitIfc.Complete(json, path, next));
            Assert.Equal(1, r.Outlines); Assert.NotNull(r.Plan); Assert.Contains("Kontrolli i planeve me IFC-në", r.Text); Assert.Equal(5, VkJson.Load(next).Elements.Single(e => e.Id == "41").Outline.Count);
        }
        finally { File.Delete(json); if (File.Exists(next)) File.Delete(next); }
    }
}
