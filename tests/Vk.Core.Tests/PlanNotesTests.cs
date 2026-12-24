using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Vk.Export;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Shënimet e planit: etiketat dhe kuotat lëvizen, zvogëlohen dhe fiken (të gjitha ose vetëm njëra), njësoj në çdo dalje.</summary>
public class PlanNotesTests
{
    static readonly VkProject P = Demo.Plans();
    static readonly Urim R = Urim.Default.For(P.Info);
    static readonly List<PlanSheet.Floor> F = PlanSheet.Floors(P, R);
    static Vk.Core.Drawing.Drawing View(PlanNotes? n, int i = 1) => PlanSheet.View(P, F[i], 100, R, null, out _, notes: n);
    static List<Prim> Of(Vk.Core.Drawing.Drawing d, string cls) => d.Items.Where(x => x.Note is { } n && PlanNotes.ClassOf(n) == cls).ToList();
    static Box Ext(IEnumerable<Prim> l) { var b = Box.Empty; foreach (var x in l) x.Extend(ref b); return b; }

    [Fact]
    public void Çdo_etiketë_dhe_kuotë_e_planit_ka_çelësin_e_vet()
    {
        foreach (var fl in F)
        {
            var d = PlanSheet.View(P, fl, 100, R);
            var free = d.Items.Where(x => x.Note is null && x is Dim).ToList();
            Assert.True(free.Count == 0, $"{fl.Levels[0].Name}: {free.Count} kuota pa çelës");
            // tekstet pa çelës: vetëm kutitë e akseve dhe titulli
            var t = d.Items.OfType<Text>().Where(x => x.Note is null && x.S != "O").Select(x => x.S).Distinct().ToList();
            Assert.All(t, s => Assert.True(s.Length <= 3 || s.Contains("SH. 1") || s.StartsWith("PLANI") || s.StartsWith("(") || s.StartsWith("KATI") || s.StartsWith("R="), s));
        }
    }

    [Fact]
    public void Pa_ndryshime_plani_është_i_njëjtë()
    {
        var a = View(null); var b = View(new PlanNotes());
        Assert.Equal(a.Items.Count, b.Items.Count);
        Assert.Equal(a.Extents, b.Extents);
    }

    [Fact]
    public void Fikja_sipas_llojit_dhe_e_vetme()
    {
        var a = View(null);
        foreach (var (cls, _, _) in PlanNotes.Classes)
        {
            var n = new PlanNotes(); n.SetOff(cls, true);
            Assert.Empty(Of(View(n), cls));
        }
        var key = Of(a, PlanNotes.Column)[0].Note!;
        var one = new PlanNotes(); one.Edit(key, e => e.Off = true);
        var d = View(one);
        Assert.DoesNotContain(d.Items, x => x.Note == key);
        Assert.Equal(Of(a, PlanNotes.Column).Select(x => x.Note).Distinct().Count() - 1, Of(d, PlanNotes.Column).Select(x => x.Note).Distinct().Count());
    }

    [Fact]
    public void Zvogëlimi_i_shkrimit()
    {
        var n = new PlanNotes(); n.SetScale(PlanNotes.Column, 0.7); n.SetScale(PlanNotes.AxisFace, 0.75); n.SetScale(PlanNotes.Outer, 0.8); n.SetScale(PlanNotes.Slab, 0.6);
        var d = View(n);
        Assert.All(Of(d, PlanNotes.Column).OfType<Text>(), t => Assert.Equal(1.26, t.H, 6));
        Assert.All(Of(d, PlanNotes.AxisFace).OfType<Dim>(), t => Assert.Equal(1.35, t.TextH, 6));
        Assert.All(Of(d, PlanNotes.Outer).OfType<Dim>(), t => Assert.Equal(1.44, t.TextH, 6));
        Assert.Contains(Of(d, PlanNotes.Slab).OfType<Text>(), t => Math.Abs(t.H - 2.2 * 0.6) < 1e-6);
        Assert.All(Of(d, PlanNotes.Beam).OfType<Text>(), t => Assert.Equal(1.6, t.H, 6));
        var one = new PlanNotes(); var key = Of(View(null), PlanNotes.Beam)[0].Note!; one.Edit(key, e => e.Scale = 0.5);
        Assert.Equal(0.8, Of(View(one), PlanNotes.Beam).OfType<Text>().First(t => t.Note == key).H, 6);
    }

    [Fact]
    public void Etiketa_lëviz_me_vijë_drejt_elementit()
    {
        var a = View(null); var key = Of(a, PlanNotes.Column)[0].Note!;
        var b0 = Ext(a.Items.Where(x => x.Note == key));
        var n = new PlanNotes(); n.Move(key, 10, 4); n.Move(key, 5, -1);
        var g = View(n).Items.Where(x => x.Note == key).ToList();
        var t0 = a.Items.OfType<Text>().First(x => x.Note == key); var t1 = g.OfType<Text>().First();
        Assert.Equal(t0.At.X + 15, t1.At.X, 6); Assert.Equal(t0.At.Y + 3, t1.At.Y, 6);
        Assert.Contains(g, x => x is Circle { Fill: true });          // pika te kolona
        n.Move(key, -15, -3); Assert.True(n.Empty);
    }

    [Fact]
    public void Rreshti_i_kuotave_lëviz_vetëm_pingul_me_veten()
    {
        var a = View(null); var row = Of(a, PlanNotes.Outer).OfType<Dim>().Where(x => x.Note!.EndsWith("|poshtë|akset")).ToList();
        Assert.True(row.Count >= 2);
        var n = new PlanNotes(); n.Move(row[0].Note!, 7, -12);
        var r2 = View(n).Items.OfType<Dim>().Where(x => x.Note == row[0].Note).ToList();
        Assert.Equal(row.Count, r2.Count);
        for (int i = 0; i < row.Count; i++)
        {
            Assert.Equal(row[i].A, r2[i].A); Assert.Equal(row[i].Value, r2[i].Value);
            Assert.Equal(row[i].DA.Y - 12, r2[i].DA.Y, 6); Assert.Equal(row[i].DA.X, r2[i].DA.X, 6);
        }
    }

    [Fact]
    public void Ruhen_te_zgjedhjet_e_fletës_dhe_dalin_në_fletë_dhe_eksport()
    {
        var o = new SheetOptions { Plan = new PlanNotes() };
        o.Plan.SetScale(PlanNotes.Outer, 0.75); o.Plan.SetOff(PlanNotes.AxisFace, true);
        var json = System.Text.Json.JsonSerializer.Serialize(o); var q = System.Text.Json.JsonSerializer.Deserialize<SheetOptions>(json)!;
        Assert.Contains(PlanNotes.AxisFace, q.Plan!.Off); Assert.Equal(0.75, q.Plan.ScaleOf(PlanNotes.Outer));
        Assert.DoesNotContain("\"Plan\"", System.Text.Json.JsonSerializer.Serialize(new SheetOptions()));
        var packs = SheetKinds.Packs(SheetKinds.Plans, Demo.Plans(), Urim.Default, q, new ManualFile(), null, new List<string>());
        var dims = packs[0].Sheets.SelectMany(s => s.Drawing.Items).OfType<Dim>().ToList();
        Assert.Contains(dims, d => Math.Abs(d.TextH - 1.35) < 1e-6);
        using var ms = new MemoryStream(); packs[0].Write(ms); ms.Position = 0;
        var back = SheetPack.Read(ms).Sheets.SelectMany(s => s.Drawing.Items).OfType<Dim>().ToList();
        Assert.Equal(dims.Select(d => d.TextH), back.Select(d => d.TextH));
        var dir = Directory.CreateTempSubdirectory();
        var f = Path.Combine(dir.FullName, "p.dxf"); CadExport.Write(f, packs.SelectMany(x => x.Sheets));
        var dxf = File.ReadAllText(f);
        Assert.Contains("H1.35", dxf);
        dir.Delete(true);
    }
}
