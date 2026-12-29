using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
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
        Assert.All(Of(d, PlanNotes.Column).OfType<Text>(), t => Assert.Equal(2.5 * 0.7, t.H, 6));
        Assert.All(Of(d, PlanNotes.AxisFace).OfType<Dim>(), t => Assert.Equal(2.5 * 0.75, t.TextH, 6));
        Assert.All(Of(d, PlanNotes.Outer).OfType<Dim>(), t => Assert.Equal(2.5 * 0.8, t.TextH, 6));
        Assert.Contains(Of(d, PlanNotes.Slab).OfType<Text>(), t => Math.Abs(t.H - 2.6 * 0.6) < 1e-6);
        Assert.All(Of(d, PlanNotes.Beam).OfType<Text>(), t => Assert.InRange(t.H, 1.8 - 1e-6, 2.5 + 1e-6));
        var one = new PlanNotes(); var key = Of(View(null), PlanNotes.Beam)[0].Note!; double was = Of(View(null), PlanNotes.Beam).OfType<Text>().First(t => t.Note == key).H; one.Edit(key, e => e.Scale = 0.5);
        Assert.Equal(was / 2, Of(View(one), PlanNotes.Beam).OfType<Text>().First(t => t.Note == key).H, 6);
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

    static PlanNotePick Pick(PlanNotes n, int i = 1) { var d = View(n, i); return new PlanNotePick(d.Items, d.Notes, n); }
    static string Print(IEnumerable<Prim> l) => string.Join("\n", l.Select(x => { var b = Box.Empty; x.Extend(ref b); return $"{x.GetType().Name} {b.MinX:0.00} {b.MinY:0.00} {b.MaxX:0.00} {b.MaxY:0.00} {(x as Text)?.Rot:0.000} {(x as Dim)?.Value}"; }));

    [Fact]
    public void Etiketa_rrotullohet_rreth_qendrës_së_vet()
    {
        var pk = Pick(new PlanNotes());
        foreach (var cls in new[] { PlanNotes.Column, PlanNotes.Beam, PlanNotes.Slab })
        {
            var key = pk.Keys.First(k => PlanNotes.ClassOf(k) == cls); Assert.True(pk.CanTurn(key));
            var (c, rot) = pk.Pose(key); var n = new PlanNotes(); n.Edit(key, e => e.Angle = pk.AngleFor(key, 30));
            var q = Pick(n); var (c2, rot2) = q.Pose(key);
            Assert.Equal(30, rot2, 3); Assert.InRange((c - c2).Len, 0, 0.01);
            // pamja gjatë zvarritjes = ajo që vizatohet pastaj
            Assert.Equal(Print(q.Items(key)), Print(pk.Turned(key, 30).Where(x => !x.Lead)));
            // edhe nga një etiketë tashmë e rrotulluar; kthimi te këndi i vet nuk lë gjurmë
            Assert.Equal(Print(pk.Items(key)), Print(q.Turned(key, rot).Where(x => !x.Lead)));
            n.Edit(key, e => e.Angle = q.AngleFor(key, rot)); Assert.True(n.Empty);
        }
        Assert.False(pk.CanTurn(pk.Keys.First(k => PlanNotes.ClassOf(k) == PlanNotes.Span)));
    }

    [Fact]
    public void Rombi_rrotullohet_por_shigjetat_mbajnë_drejtimin_e_punës()
    {
        var a = View(null); var key = Of(a, PlanNotes.Slab).First(x => x is Line { Fix: true }).Note!;
        var n = new PlanNotes(); n.Edit(key, e => e.Angle = 45); var b = View(n);
        List<P2> Dirs(Vk.Core.Drawing.Drawing d) => d.Items.OfType<Line>().Where(x => x.Note == key && x.Fix).Select(x => (x.B - x.A).Unit).ToList();
        var (d0, d1) = (Dirs(a), Dirs(b)); Assert.NotEmpty(d0); Assert.Equal(d0.Count, d1.Count);
        for (int i = 0; i < d0.Count; i++) Assert.InRange((d0[i] - d1[i]).Len, 0, 1e-6);
        // shigjeta nis te maja e re e rombit, jo brenda tij
        var frame = b.Items.OfType<PLine>().First(x => x.Note == key && x.Closed && !x.Fix).Pts;
        Assert.All(b.Items.OfType<Line>().Where(x => x.Note == key && x.Fix), l => Assert.False(Geo.Inside(frame, l.A + (l.B - l.A).Unit * 0.2)));
    }

    [Fact]
    public void Rombi_vendoset_në_qendër_të_soletës()
    {
        var pk = Pick(new PlanNotes()); var slabs = pk.Keys.Where(k => PlanNotes.ClassOf(k) == PlanNotes.Slab).ToList(); Assert.True(slabs.Count > 2);
        var n = new PlanNotes(); foreach (var k in slabs) n.Move(k, 9, -7);
        Assert.Equal(slabs.Count, n.ToMiddle(slabs.Append(pk.Keys.First(k => PlanNotes.ClassOf(k) == PlanNotes.Span)), pk.Info));
        var d = View(n); var q = new PlanNotePick(d.Items, d.Notes, n);
        Assert.All(slabs, k => Assert.InRange((q.Pose(k).C - q.Info[k].Home!.Value).Len, 0, 0.01));
        Assert.All(slabs, k => Assert.DoesNotContain(q.Items(k), x => x is Circle { Fill: true }));      // pa vijë: etiketa është brenda soletës
        n.ToMiddle(slabs, pk.Info, false); Assert.True(n.Empty);
    }

    [Fact]
    public void Kuotat_i_lirojnë_vendin_rombit_në_qendër()
    {
        int moved = 0, free = 0, hit = 0;
        for (int i = 0; i < F.Count; i++)
        {
            var pk = Pick(new PlanNotes(), i); var slabs = pk.Keys.Where(k => PlanNotes.ClassOf(k) == PlanNotes.Slab).ToList(); if (slabs.Count == 0) continue;
            var n = new PlanNotes(); n.ToMiddle(slabs, pk.Info); var q = Pick(n, i);
            foreach (var k in slabs)
            {
                string pid = k[(PlanNotes.Slab.Length + 1)..]; var f = Geo.BoundsOf(q.Items(k).OfType<PLine>().First(x => x.Closed && !x.Fix).Pts);
                foreach (var key in q.Keys.Where(x => x.StartsWith($"{PlanNotes.Joist}|{pid}|") || x.StartsWith($"{PlanNotes.Span}|{pid}|")))
                {
                    var dims = q.Items(key).OfType<Dim>().ToList(); var u = (dims[0].B - dims[0].A).Unit; if (Math.Abs(u.X * u.Y) > 0.02) continue;
                    if (Math.Abs(q.Info[key].W) > 0.05) moved++;
                    if (dims.Any(m => m.TextBox.Overlaps(f) || new Box(Math.Min(m.DA.X, m.DB.X) - 0.05, Math.Min(m.DA.Y, m.DB.Y) - 0.05, Math.Max(m.DA.X, m.DB.X) + 0.05, Math.Max(m.DA.Y, m.DB.Y) + 0.05).Overlaps(f))) hit++; else free++;
                    // pas zhvendosjes vetë, lëvizja me dorë nis nga vendi ku duket kuota
                    if (Math.Abs(q.Info[key].W) > 0.05)
                    {
                        var m = n.Clone(); m.MoveAll(new[] { key }, q.Info, q.DimNormal(key)!.Value * 1); var d1 = View(m, i).Items.OfType<Dim>().First(x => x.Note == key);
                        Assert.InRange((d1.DA - dims[0].DA).Len, 0, key.StartsWith(PlanNotes.Joist) ? 1.01 : 60);
                    }
                }
            }
        }
        Assert.True(moved > 0, "asnjë kuotë nuk u zhvendos"); Assert.True(hit <= free * 0.05, $"{hit} kuota mbi rombin, {free} të lira, {moved} u zhvendosën");
    }

    [Fact]
    public void Kuota_e_dritës_lëviz_paralel_pa_dalë_nga_paneli()
    {
        for (int i = 0; i < F.Count; i++)
        {
            var pk = Pick(new PlanNotes(), i);
            foreach (var key in pk.Keys.Where(k => PlanNotes.ClassOf(k) == PlanNotes.Span).Take(6))
            {
                var d0 = Assert.IsType<Dim>(Assert.Single(pk.Items(key))); var u = (d0.B - d0.A).Unit;
                foreach (double w in new[] { 6.0, -6, 900, -900 })
                {
                    var n = new PlanNotes(); var want = d0.N * w + u * 40; var go = pk.Allowed(key, want); n.Move(key, go.X, go.Y);
                    Assert.InRange(Math.Abs(go.Dot(u)), 0, 1e-9); Assert.True(go.Len <= Math.Abs(w) + 1e-9);
                    var d1 = View(n, i).Items.OfType<Dim>().Single(x => x.Note == key);
                    Assert.InRange(Math.Abs((d1.B - d1.A).Unit.Cross(u)), 0, 1e-6);
                    // edhe ndryshimi i shkruar me dorë te skedari ndalet te i njëjti vend
                    var far = new PlanNotes(); far.Move(key, want.X, want.Y); var d2 = View(far, i).Items.OfType<Dim>().Single(x => x.Note == key);
                    Assert.InRange((d1.A - d2.A).Len, 0, 0.51); Assert.Equal(d1.Value, d2.Value);
                    // mesi i kuotës mbetet në beton të soletës, jo mbi tra ose jashtë
                    Assert.Contains(F[i].Slabs, s => Geo.Inside(s.Outer, (d1.A + d1.B) / 2 * 100));
                    Assert.Equal(Num.Cm5((d1.B - d1.A).Len * 100), d1.Value);
                }
            }
        }
    }

    [Fact]
    public void Kuotat_pranë_kolonës_dhe_travetave_nuk_largohen_nga_elementi()
    {
        var pk = Pick(new PlanNotes());
        foreach (var cls in new[] { PlanNotes.AxisFace, PlanNotes.WallDim, PlanNotes.Joist })
            foreach (var key in pk.Keys.Where(k => PlanNotes.ClassOf(k) == cls).Take(8))
                foreach (double s in new[] { 1, -1 })
                {
                    var go = pk.Allowed(key, pk.DimNormal(key)!.Value * (s * 500));
                    double span = cls == PlanNotes.Joist ? 120 : 60; Assert.InRange(go.Len, 0, span);
                }
        var outer = pk.Keys.First(k => PlanNotes.ClassOf(k) == PlanNotes.Outer); Assert.Equal(500, pk.Allowed(outer, pk.DimNormal(outer)!.Value * 500).Len, 6);
    }

    [Fact]
    public void Kuota_e_pjerrët_kapet_te_vija_jo_te_kutia()
    {
        var p = Demo.Wing(); var r = Urim.Default.For(p.Info); int n = 0;
        foreach (var fl in PlanSheet.Floors(p, r).Where(f => !f.Empty))
        {
            var d = PlanSheet.View(p, fl, 100, r); var pk = new PlanNotePick(d.Items, d.Notes);
            foreach (var key in pk.Keys)
            {
                var dims = pk.Items(key).OfType<Dim>().ToList(); if (dims.Count == 0) continue;
                var m = dims.MaxBy(x => (x.DB - x.DA).Len)!; var u = (m.DB - m.DA).Unit; double L = (m.DB - m.DA).Len;
                if (Math.Abs(u.X * u.Y) < 0.05 || L < 30) continue;
                n++; var o = pk.Outline(key);
                Assert.Equal(key, new PlanNotePick(pk.Items(key), d.Notes).At((m.DA + m.DB) / 2)); Assert.True(Geo.Inside(o, (m.DA + m.DB) / 2));
                var off = (m.DA + m.DB) / 2 + u.Perp * 8; Assert.Null(new PlanNotePick(pk.Items(key), d.Notes).At(off)); Assert.False(Geo.Inside(o, off));
            }
        }
        Assert.True(n > 5, $"{n} kuota të pjerrëta");
    }

    [Fact]
    public void Etiketat_e_zgjedhura_rreshtohen_me_të_parën()
    {
        var pk = Pick(new PlanNotes()); var l = pk.Keys.Where(k => PlanNotes.ClassOf(k) == PlanNotes.Column).Take(4).ToList(); Assert.True(l.Count >= 3);
        foreach (var how in Enum.GetValues<NoteAlign>())
        {
            var n = new PlanNotes(); n.MoveEach(AlignTools.Side(AlignTools.Units(l, null, false, pk.Solid), how, digits: 2), pk.Info); Assert.False(n.Items.ContainsKey(l[0]));
            double At(string k)
            {
                // kutia e etiketës pa vijën drejt kolonës
                var b = Box.Empty; foreach (var x in View(n).Items.Where(x => x.Note == k && x is PLine or Text && x.Note == k)) x.Extend(ref b);
                return how switch { NoteAlign.Left => b.MinX, NoteAlign.Right => b.MaxX, NoteAlign.CenterX => b.Center.X, NoteAlign.Top => b.MaxY, NoteAlign.Bottom => b.MinY, _ => b.Center.Y };
            }
            var at = l.Select(At).ToList(); Assert.All(at, v => Assert.Equal(at[0], v, 1));
        }
    }

    [Fact]
    public void Këndi_dhe_qendra_ruhen_vetëm_kur_përdoren()
    {
        var n = new PlanNotes(); n.Move("kolona|1", 3, 0); var opt = new SheetOptions { Plan = n };
        string J(SheetOptions o) => System.Text.Json.JsonSerializer.Serialize(o);
        Assert.DoesNotContain("Angle", J(opt)); Assert.DoesNotContain("Mid", J(opt));
        n.Edit("kolona|1", e => { e.Angle = 21.3; e.Mid = true; });
        var q = System.Text.Json.JsonSerializer.Deserialize<SheetOptions>(J(opt))!.Plan!.Items["kolona|1"];
        Assert.Equal((3.0, 21.3, true), (q.Dx, q.Angle, q.Mid)); Assert.Equal(21.3, n.Clone().Items["kolona|1"].Angle);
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
        Assert.Contains(dims, d => Math.Abs(d.TextH - 2.5 * 0.75) < 1e-6);
        using var ms = new MemoryStream(); packs[0].Write(ms); ms.Position = 0;
        var back = SheetPack.Read(ms).Sheets.SelectMany(s => s.Drawing.Items).OfType<Dim>().ToList();
        Assert.Equal(dims.Select(d => d.TextH), back.Select(d => d.TextH));
        var dir = Directory.CreateTempSubdirectory();
        var f = Path.Combine(dir.FullName, "p.dxf"); CadExport.Write(f, packs.SelectMany(x => x.Sheets));
        var dxf = File.ReadAllText(f);
        Assert.Contains("H1.88", dxf);
        dir.Delete(true);
    }

    /// <summary>Etiketa e kolonës, murit dhe traut nuk shkëputet: vija treguese mbaron te faqja e elementit edhe gjatë zvarritjes.</summary>
    [Theory]
    [InlineData(PlanNotes.Column)]
    [InlineData(PlanNotes.Wall)]
    [InlineData(PlanNotes.Beam)]
    [InlineData(PlanNotes.Core)]
    public void Vija_treguese_mbetet_te_elementi(string cls)
    {
        int fl = Enumerable.Range(0, F.Count).First(i => Of(View(null, i), cls).Count > 0); var a = View(null, fl); int n = 0;
        foreach (var key in Of(a, cls).Select(x => x.Note!).Distinct().Take(6))
        {
            var pick = new PlanNotePick(a.Items, a.Notes); var info = a.Notes[key]; Assert.NotNull(info.Shape); double Off(P2 q) => info.Shape!.Min(s => Enumerable.Range(0, s.Count).Min(i => (PlanSheet.Foot(s[i], s[(i + 1) % s.Count], q) - q).Len));
            foreach (var v in new[] { new P2(18, 9), new P2(-25, 14), new P2(4, -30), new P2(60, 34), new P2(-60, -45) })
            {
                var ghost = pick.Moved(key, v); var notes = new PlanNotes(); notes.MoveAll(new[] { key }, a.Notes, v); var g = View(notes, fl).Items.Where(x => x.Note == key).ToList();
                foreach (var l in new[] { ghost, g })
                {
                    var led = l.Where(x => x.Lead).ToList(); if (led.Count == 0) continue; n++; Assert.Equal(2, led.Count);
                    Assert.InRange(Off(led.OfType<Line>().Single().B), 0, 0.01); Assert.InRange(Off(led.OfType<Circle>().Single().C), 0, 0.01);
                }
                Assert.Equal(ghost.Count(x => x.Lead), g.Count(x => x.Lead)); var (c0, c1) = (PlanNotes.Centre(ghost), PlanNotes.Centre(g)); Assert.InRange((c0 - c1).Len, 0, 0.02);
                // mbrapsht te vendi i vet: pa vijë të re
                notes.MoveAll(new[] { key }, a.Notes, v * -1); Assert.InRange((PlanNotes.Centre(View(notes, fl).Items.Where(x => x.Note == key)) - PlanNotes.Centre(a.Items.Where(x => x.Note == key))).Len, 0, 0.03);
            }
        }
        Assert.True(n >= 4, $"{cls}: vetëm {n} vija");
    }

    /// <summary>Kolona lëviz: etiketa e vendosur me dorë shkon bashkë me të, sa herë dhe kudo.</summary>
    [Fact]
    public void Etiketa_e_vendosur_me_dorë_ndjek_kolonën()
    {
        var a = View(null); var col = F[1].Cuts.First(c => c.Column && Of(a, PlanNotes.Column).Any(x => x.Note == $"{PlanNotes.Column}|{c.Id}")); string key = $"{PlanNotes.Column}|{col.Id}"; var notes = new PlanNotes(); notes.MoveAll(new[] { key }, a.Notes, new P2(9, 11));
        P2 Rel(VkProject p, Vk.Core.Drawing.Drawing d) { var e = p.Elements.Single(x => x.Id == col.Id); return PlanNotes.Centre(d.Items.Where(x => x.Note == key)) - e.P1.XY * 0.01; }
        var was = Rel(P, View(notes));
        foreach (var (dx, dy) in new[] { (700.0, 0.0), (-450, 900), (1500, -1200) })
        {
            var p = PlanEdit.GeoClone(P); var res = PlanEdit.Apply(p, new PlanOp { Kind = PlanKinds.Move, Ids = { col.Id }, Dx = dx, Dy = dy }); Assert.True(res.Ok, res.Error);
            var fl = PlanSheet.Floors(p, R).First(f => f.Levels.Any(l => l.Id == F[1].Levels[0].Id)); var d = PlanSheet.View(p, fl, 100, R, null, out _, notes: notes); Assert.InRange((Rel(p, d) - was).Len, 0, 0.05);
        }
        var back = notes.Clone(); Assert.True(back.Items[key].Tie); back.ToMiddle(new[] { key }, a.Notes, false); Assert.True(back.Empty);
    }
}
