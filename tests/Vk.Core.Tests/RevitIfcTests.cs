using System.Globalization;
using System.Text;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>IFC-ja e Revit-it plotëson modelin (dyert, harqet, betonin) dhe shtyllëzat pranë dyerve armohen si kolonë.</summary>
public class RevitIfcTests
{
    /// <summary>Një IFC i vogël: kolona, një mur me derë, dritare dhe prerje në gjithë lartësinë, një mur me hark. Gjatësitë në njësinë u (mm për njësi).</summary>
    internal sealed class Ifc
    {
        readonly StringBuilder t = new(); int n = 100; readonly double u, rot; readonly P2 at;
        public Ifc(double unit = 1, double rot = 0, P2 at = default) { u = unit; this.rot = rot; this.at = at; }
        public static string F(double v) => v.ToString("0.0########", CultureInfo.InvariantCulture);
        public int Add(string s) { t.Append('#').Append(++n).Append('=').Append(s).Append(";\n"); return n; }
        public double U => u;
        public string P(double x, double y, double z) => $"IFCCARTESIANPOINT(({F(x / u)},{F(y / u)},{F(z / u)}))";
        public int Place(P2 o, double z, P2 dir, int? up = null)
        {
            if (up is null) { o = o.Rot(rot) + at; dir = dir.Rot(rot); }
            int p = Add(P(o.X, o.Y, z)), k = Add("IFCDIRECTION((0.,0.,1.))"), x = Add($"IFCDIRECTION(({F(dir.X)},{F(dir.Y)},0.))"), a = Add($"IFCAXIS2PLACEMENT3D(#{p},#{k},#{x})");
            return Add($"IFCLOCALPLACEMENT({(up is { } q ? "#" + q : "$")},#{a})");
        }
        public int Box(double cx, double cy, double bx, double by, double h, double z0 = 0)
        {
            int c = Add($"IFCCARTESIANPOINT(({F(cx / u)},{F(cy / u)}))"), a2 = Add($"IFCAXIS2PLACEMENT2D(#{c},$)"), pr = Add($"IFCRECTANGLEPROFILEDEF(.AREA.,$,#{a2},{F(bx / u)},{F(by / u)})");
            int o = Add(P(0, 0, z0)), a3 = Add($"IFCAXIS2PLACEMENT3D(#{o},$,$)"), d = Add("IFCDIRECTION((0.,0.,1.))"), s = Add($"IFCEXTRUDEDAREASOLID(#{pr},#{a3},#{d},{F(h / u)})");
            return Add($"IFCSHAPEREPRESENTATION($,'Body','SweptSolid',(#{s}))");
        }
        public int Shape(params int[] reps) => Add($"IFCPRODUCTDEFINITIONSHAPE($,$,({string.Join(",", reps.Select(r => "#" + r))}))");
        public int Arc(double r, double a0, double a1)
        {
            int c = Add("IFCCARTESIANPOINT((0.,0.))"), a = Add($"IFCAXIS2PLACEMENT2D(#{c},$)"), ci = Add($"IFCCIRCLE(#{a},{F(r / u)})");
            int tr = Add($"IFCTRIMMEDCURVE(#{ci},(IFCPARAMETERVALUE({F(a0)})),(IFCPARAMETERVALUE({F(a1)})),.T.,.PARAMETER.)");
            return Add($"IFCSHAPEREPRESENTATION($,'Axis','Curve2D',(#{tr}))");
        }
        public int Item(string type, int pl, int sh, string tag, string tail = "") => Add($"{type}('g',#1,'Muri; ''provë'' {tag}',$,'t',#{pl},#{sh},'{tag}'{tail})");
        public void Void(int wall, int op) => Add($"IFCRELVOIDSELEMENT('g',#1,$,$,#{wall},#{op})");
        public void Material(string name, params int[] of) { int m = Add($"IFCMATERIAL('{name}')"); Add($"IFCRELASSOCIATESMATERIAL('g',#1,$,$,({string.Join(",", of.Select(r => "#" + r))}),#{m})"); }
        public string Save()
        {
            string unit = u == 1 ? "#2=IFCSIUNIT(*,.LENGTHUNIT.,.MILLI.,.METRE.);" : u == 1000 ? "#2=IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.);"
                : "#6=IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.);\n#7=IFCMEASUREWITHUNIT(IFCLENGTHMEASURE(0.3048),#6);\n#2=IFCCONVERSIONBASEDUNIT(#9,.LENGTHUNIT.,'FOOT',#7);";
            var f = Path.Combine(Path.GetTempPath(), $"vk_{Guid.NewGuid():N}.ifc");
            File.WriteAllText(f, "ISO-10303-21;\nHEADER;\nFILE_SCHEMA(('IFC2X3'));\nENDSEC;\nDATA;\n#1=IFCOWNERHISTORY($);\n" + unit +
                "\n#3=IFCSIUNIT(*,.PLANEANGLEUNIT.,$,.RADIAN.);\n#4=IFCMEASUREWITHUNIT(IFCPLANEANGLEMEASURE(0.0174532925199433),#3);\n#5=IFCCONVERSIONBASEDUNIT(#9,.PLANEANGLEUNIT.,'DEGREE',#4);\n#8=IFCUNITASSIGNMENT((#2,#5));\n" + t + "ENDSEC;\nEND-ISO-10303-21;\n");
            return f;
        }
    }

    static Element Wall(string id, P2 a, P2 b, double z = 0, double t = 250, double h = 3000) =>
        new() { Id = id, Cat = Cat.Wall, Mark = "M" + id, Type = "MUR 25", B = t, H = h, P1 = new P3(a.X, a.Y, z), P2 = new P3(b.X, b.Y, z) };

    static VkProject Model()
    {
        var p = new VkProject(); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 }); p.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        foreach (var (id, x, y) in new[] { ("11", 0.0, 9000.0), ("12", 6000, 9000), ("13", 6000, 14000), ("14", -2000, 13000) })
            p.Elements.Add(new Element { Id = id, Cat = Cat.Column, Mark = "K" + id, Type = "K 40x40", B = 400, H = 400, P1 = new P3(x, y, 0), P2 = new P3(x, y, 3000) });
        p.Elements.Add(Wall("21", new(0, 0), new(6000, 0)));
        p.Elements.Add(Wall("22", new P2(20000 + 5000, 0), new P2(20000, 5000)));    // skajet e një çerek rrethi R = 5 m me qendër (20, 0)
        p.Elements.Add(Wall("99", new(0, -5000), new(3000, -5000)));                  // vetëm te modeli
        return p;
    }

    static string Sample(Ifc f)
    {
        var cols = new List<int>();
        foreach (var (id, x, y) in new[] { ("11", 0.0, 9000.0), ("12", 6000, 9000), ("13", 6000, 14000), ("14", -2000, 13000) })
            cols.Add(f.Item("IFCCOLUMN", f.Place(new P2(x, y), 0, new P2(1, 0)), f.Shape(f.Box(0, 0, 400, 400, 3000)), id));
        int wp = f.Place(new P2(0, 0), 0, new P2(1, 0)), w = f.Item("IFCWALLSTANDARDCASE", wp, f.Shape(f.Box(3000, 0, 6000, 250, 3000)), "21");
        int Op(double x0, double x1, double z0, double z1) => f.Item("IFCOPENINGELEMENT", f.Place(new P2(x0, 0), z0, new P2(1, 0), wp), f.Shape(f.Box((x1 - x0) / 2, 0, x1 - x0, 400, z1 - z0)), "21");
        f.Void(w, Op(1000, 2250, 0, 2300)); f.Void(w, Op(3000, 4200, 900, 2100)); f.Void(w, Op(5000, 5400, -100, 3100)); f.Void(w, Op(4500, 4600, 900, 1000));
        int arc = f.Item("IFCWALLSTANDARDCASE", f.Place(new P2(20000, 0), 0, new P2(1, 0)), f.Shape(f.Arc(5000, 0, 90), f.Box(0, 0, 100, 100, 3000)), "22");
        f.Material("Concrete - C35/45", cols.ToArray()); f.Material("Beton C30/37", w, arc);
        return f.Save();
    }

    static VkProject Filled(Ifc f, out RevitIfc.Result r)
    {
        var p = Model(); var path = Sample(f);
        try { r = RevitIfc.Apply(p, path); } finally { File.Delete(path); }
        return p;
    }

    static void Good(VkProject p, RevitIfc.Result r)
    {
        Assert.Equal((6, 6, 1), (r.InIfc, r.Matched, r.Missing));
        var w = p.Elements.Single(e => e.Id == "21");
        Assert.Collection(w.Openings,
            o => { Assert.Equal("derë", o.Kind); Assert.Equal((1000, 1250, 0, 2300), (o.Offset, o.Width, o.Sill, o.Head)); },
            o => { Assert.Equal("dritare", o.Kind); Assert.Equal((3000, 1200, 900, 2100), (o.Offset, o.Width, o.Sill, o.Head)); });
        Assert.Equal(1, r.FullHeight);                                  // prerja nga kolona nuk është derë, vrima 10 cm nuk merret
        var ax = CurveAxis.Of(p.Elements.Single(e => e.Id == "22"))!; Assert.InRange(ax.R!.Value, 4995, 5005); Assert.InRange((ax.At(0) - new P2(25000, 0)).Len, 0, 1);
        Assert.InRange((ax.Center! - new P2(20000, 0)).Len, 0, 10);
        Assert.Equal("C35/45", p.Elements.Single(e => e.Id == "12").Material); Assert.Equal("C30/37", w.Material); Assert.Equal("", p.Elements.Single(e => e.Id == "99").Material);
    }

    [Fact]
    public void Doors_arcs_and_concrete_come_from_the_ifc_by_revit_id() { var p = Filled(new Ifc(), out var r); Good(p, r); }

    [Theory, InlineData(1000), InlineData(304.8)]
    public void Metres_and_feet_give_the_same_model(double unit) { var p = Filled(new Ifc(unit), out var r); Good(p, r); }

    [Fact]
    public void An_ifc_with_shared_coordinates_is_turned_back_to_the_model() { var p = Filled(new Ifc(1, 0.6, new P2(431_250_000, 4_570_000_000)), out var r); Good(p, r); }

    [Fact]
    public void What_the_model_has_stays_and_a_second_reading_changes_nothing()
    {
        var path = Sample(new Ifc()); var p = Model(); p.Elements.Single(e => e.Id == "21").Openings.Add(new Opening { Offset = 500, Width = 900, Head = 2100 }); p.Elements.Single(e => e.Id == "11").Material = "C40/50";
        try
        {
            RevitIfc.Apply(p, path); Assert.Equal(500, Assert.Single(p.Elements.Single(e => e.Id == "21").Openings).Offset); Assert.Equal("C40/50", p.Elements.Single(e => e.Id == "11").Material);
            Assert.False(RevitIfc.Apply(p, path).Any);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Another_project_or_no_ifc_at_all_is_said_plainly()
    {
        var path = Sample(new Ifc()); var other = Model(); foreach (var e in other.Elements) e.Id = "7" + e.Id;
        var moved = Model(); foreach (var (e, i) in moved.Elements.Where(e => e.Cat == Cat.Column).Select((e, i) => (e, i))) { e.P1 = new P3(i * i * 3000, i * 700, 0); e.P2 = e.P1 + new P3(0, 0, 3000); }
        var txt = Path.Combine(Path.GetTempPath(), $"vk_{Guid.NewGuid():N}.ifc"); File.WriteAllText(txt, "asgjë");
        try
        {
            Assert.Contains("projekti tjetër", Assert.Throws<InvalidDataException>(() => RevitIfc.Apply(other, path)).Message);
            Assert.Contains("versioni tjetër", Assert.Throws<InvalidDataException>(() => RevitIfc.Apply(moved, path)).Message);
            Assert.Contains("nuk është skedar IFC", Assert.Throws<InvalidDataException>(() => RevitIfc.Apply(Model(), txt)).Message);
        }
        finally { File.Delete(path); File.Delete(txt); }
    }

    /// <summary>Kafaz 1.9 × 2.2 m: muri me derën 1.25 m ka vetëm dy shtyllëza ≤ 4t në anët e saj.</summary>
    static VkProject Core()
    {
        var p = new VkProject(); for (int i = 0; i <= 5; i++) p.Levels.Add(new Level { Name = "KATI " + i, Elev = i * 3000 });
        for (int i = 0; i < 5; i++)
        {
            double z = i * 3000; P2 a = new(0, 0), b = new(1900, 0), c = new(1900, 2200), d = new(0, 2200);
            foreach (var (k, q, w) in new[] { ("A", a, b), ("B", b, c), ("C", c, d), ("D", d, a) })
            {
                var e = Wall($"{k}{i}", q, w, z); if (k == "A") e.Openings.Add(new Opening { Offset = 325, Width = 1250, Sill = 0, Head = 2300 });
                p.Elements.Add(e);
            }
        }
        return p;
    }

    [Fact]
    public void The_stubs_beside_a_lift_door_are_made_like_columns()
    {
        var p = Core(); var r = new Urim(); Pipeline.Detail(p, r, new());
        foreach (var e in p.Elements.Where(e => e.Id[0] == 'A'))
        {
            double z = e.P1.Z;
            Assert.DoesNotContain(e.Rebar.Where(b => WallPart.IsHor(b.Part)), b => b.Curve[0].Z < z + 2200);      // asnjë copë horizontale 20–30 cm
            Assert.Contains(e.Rebar, b => b.Part == WallPart.Hoop && b.Curve[0].Z < z + 1000);
            foreach (var h in e.Rebar.Where(b => b.Part == WallPart.Hoop))
                foreach (var q in h.Curve) Assert.True(q.X > -125 && q.X < 2025 && !(q.X > 326 && q.X < 1574), $"{e.Id} {q}");      // stafa brenda betonit, jo te dera
        }
        var ck = Checker.Run(p, r).Where(c => c.Cat == Cat.Wall && c.Ids.Any(i => i[0] == 'A')).ToList(); Assert.Equal(5, ck.Count);
        Assert.All(ck, c => { Assert.Contains(c.Lines, l => l.Name.StartsWith("Shtyllëzat pranë derës") && l.Ok); Assert.DoesNotContain(c.Lines, l => l.Name == "Asw horizontal"); });
    }

    [Theory, InlineData(90), InlineData(60), InlineData(120), InlineData(159)]
    public void The_corner_bars_of_a_basement_wall_stay_in_the_concrete_at_any_angle(double deg)
    {
        double a = deg * Math.PI / 180, t = 250; var p = new VkProject(); p.Levels.Add(new Level { Name = "BODRUM", Elev = -3000 }); p.Levels.Add(new Level { Name = "PERDHE", Elev = 0 });
        var x = Wall("1", new(6000, 0), new(0, 0), -3000, t); var y = Wall("2", new(0, 0), new P2(6000, 0).Rot(a), -3000, t); x.Type = y.Type = "MUR BAZAMENTI 25"; x.Role = y.Role = "basement";
        p.Elements.AddRange(new[] { x, y }); Pipeline.Detail(p, new Urim(), new());
        var corner = p.Elements.SelectMany(e => e.Rebar).Where(b => b.Part == WallPart.Corner).ToList(); Assert.NotEmpty(corner);
        double Dist(P2 q, P2 o, P2 u) { double s = Math.Max(0, (q - o).Dot(u)); return (q - o - u * s).Len; }
        P2 u1 = new(1, 0), u2 = new P2(1, 0).Rot(a);
        // brenda shiritit të njërit mur (me majën e qoshes)
        foreach (var q in corner.SelectMany(b => b.Curve).Select(c => c.XY))
            Assert.True(Math.Min(Math.Abs(q.Cross(u1)), Math.Abs(q.Cross(u2))) < t / 2 && Math.Min(Dist(q, default, u1), Dist(q, default, u2)) < t / 2 / Math.Sin(a / 2) + 1, $"{deg}°: {q}");
    }
}
