using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Trarët dhe kolonat e njëjta me forca pak të ndryshme marrin një armim (RT-25, RK-28).</summary>
public class TypesTests
{
    static Urim Rules(double beams = 10, double columns = 10) => new() { BeamAlike = beams, ColumnAlike = columns };

    /// <summary>Pesë kate të njëjta: i njëjti tra me dy hapësira, me hekur nga analiza që rritet nga kati në kat.</summary>
    static VkProject Tower(double step = 0.08, int floors = 5, double top = 900)
    {
        var p = new VkProject { Source = "test" };
        p.Info = new ProjectInfo { Concrete = "C30/37", Steel = "B500C" };
        for (int i = 0; i <= floors; i++) p.Levels.Add(new Level { Name = i == 0 ? "PERDHE" : $"KATI {i}", Elev = i * 3200 });
        for (int f = 0; f < floors; f++)
        {
            for (int c = 0; c < 3; c++)
                p.Elements.Add(new Element { Id = $"C{c}{f}", Mark = "", Cat = Cat.Column, B = 500, H = 500, P1 = new P3(c * 5000, 0, f * 3200), P2 = new P3(c * 5000, 0, (f + 1) * 3200), Req = new Requirement { NEd = 700, AsLong = 3000 + 450 * c, Source = "test" } });
            double k = 1 + step * f;
            p.Elements.Add(new Element { Id = $"B{f}", Mark = "", Cat = Cat.Beam, B = 300, H = 600, P1 = new P3(0, 0, (f + 1) * 3200), P2 = new P3(10000, 0, (f + 1) * 3200), Req = new Requirement { AsTop = new[] { top * k, 200, top * k }, AsBot = new[] { 450 * k, 700 * k, 450 * k }, AsShear = 0.5 * k, Source = "test" } });
        }
        return p;
    }
    static VkProject Detailed(VkProject p, Urim r) { Pipeline.Detail(p, r, new List<string>()); return p; }
    static List<BeamGroup> Beam(VkProject p) => Beams.Group(Beams.Lines(p));
    static double Kg(VkProject p, Cat c) => p.Of(c).SelectMany(e => e.Rebar).Sum(x => Urim.KgPerM(x.Dia) * x.BarLength / 1000 * Math.Max(1, x.Count));
    static int Bad(VkProject p) => Checker.Run(p, Rules(), Cat.Beam).Count(c => c.Verdict == "NUK KALON");
    static string Bars(Element e) => string.Join(" ", e.Rebar.Select(x => $"{x.Dia}×{x.Count}/{x.BarLength:0}").Order(StringComparer.Ordinal));

    [Fact]
    public void Equal_beams_of_all_floors_get_one_layout_and_every_check_stays_with_its_own_forces()
    {
        var a = Detailed(Tower(), Rules(0)); var b = Detailed(Tower(), Rules()); int own = Beam(a).Count, one = Beam(b).Count;
        Assert.True(own > 1, $"{own}"); Assert.True(one < own, $"{one} nga {own}");
        Assert.InRange(Kg(b, Cat.Beam) / Kg(a, Cat.Beam), 1, 1.1 + 1e-6);
        Assert.True(Bad(b) <= Bad(a), $"{Bad(b)} nga {Bad(a)}: " + string.Join("; ", Checker.Run(b, Rules(), Cat.Beam).SelectMany(c => c.Lines.Where(l => !l.Ok).Select(l => $"{c.Level} {l.Name} {l.Value} {l.Limit}"))));
        // kërkesa e çdo trau mbetet e tija: analiza nuk ndryshon
        Assert.Equal(a.Of(Cat.Beam).Select(e => e.Req!.AsTop![0]), b.Of(Cat.Beam).Select(e => e.Req!.AsTop![0]));
    }

    [Fact]
    public void Very_different_beams_stay_apart()
    {
        var p = Detailed(Tower(0.5, 4, 600), Rules()); Assert.True(Beam(p).Count > 1);
        Assert.InRange(Kg(p, Cat.Beam) / Kg(Detailed(Tower(0.5, 4, 600), Rules(0)), Cat.Beam), 1 - 1e-6, 1.1 + 1e-6);
    }

    [Fact]
    public void One_beam_laid_again_alone_keeps_the_layout_of_its_type()
    {
        var p = Detailed(Tower(), Rules()); var g = Beam(p).First(x => x.Count > 1); var ln = g.Lines[^1]; var was = ln.Elements.Select(Bars).ToList();
        BeamDetailer.Run(p, Rules(), new List<string>(), ln.Elements.Select(e => e.Id).ToHashSet());
        Assert.Equal(was, ln.Elements.Select(Bars));
    }

    [Fact]
    public void A_copy_changed_by_hand_leaves_the_others_as_they_were()
    {
        var p = Detailed(Tower(), Rules()); var g = Beam(p).First(x => x.Count > 1); string mark = g.Mark; int n = g.Count; var rest = g.Lines.Skip(1).Select(l => Bars(l.Spans[0].El)).ToList(); var ids = g.Lines.Skip(1).Select(l => l.Spans[0].El.Id).ToList();
        var b = BeamBench.Open(p, Rules(), g.Lines[0].Spans[0].El.Id, 0)!; Assert.Equal(n, b.Copies.Count); b.AllCopies = false; Assert.True(b.SetZone(0, step: 60)); p.Manual.Beams.AddRange(b.Result()); Detailed(p, Rules());
        Assert.Equal(rest, ids.Select(i => Bars(p.Elements.Single(e => e.Id == i)))); Assert.Contains(Beam(p), x => x.Count == n - 1);
    }

    /// <summary>Te këmba e katit sipër kalojnë vetëm shufrat e katit poshtë: Ø nuk rritet nga poshtë lart, as ku ndryshon seksioni (40x60 → 40x50).</summary>
    [Theory, InlineData(0), InlineData(10)]
    public void Bars_never_get_thicker_going_up(double alike)
    {
        var p = Detailed(Sources.Demo.Build(), Rules(alike, alike)); var all = Columns.Stacks(p, Rules());
        Assert.All(all, s => Assert.All(Enumerable.Range(1, s.Storeys.Count - 1), i => Assert.True(s.Storeys[i - 1].Long.Max(x => x.Dia) >= s.Storeys[i].Long.Max(x => x.Dia), $"{s.Where} {s.Storeys[i].BaseName}")));
        Assert.Contains(all, s => Enumerable.Range(1, s.Storeys.Count - 1).Any(i => s.Storeys[i - 1].Sec.Key != s.Storeys[i].Sec.Key));
    }

    [Fact]
    public void Equal_columns_get_one_layout()
    {
        var a = Detailed(Tower(), Rules(0, 0)); var b = Detailed(Tower(), Rules(0)); int Types(VkProject p) => Columns.Group(Columns.Stacks(p, Rules())).Count;
        Assert.True(Types(b) < Types(a), $"{Types(b)} nga {Types(a)}"); Assert.InRange(Kg(b, Cat.Column) / Kg(a, Cat.Column), 1 - 1e-6, 1.1 + 1e-6);
        Assert.Equal(Checker.Run(a, Rules(), Cat.Column).Count(c => c.Verdict == "NUK KALON"), Checker.Run(b, Rules(), Cat.Column).Count(c => c.Verdict == "NUK KALON"));
        Assert.Equal(a.Of(Cat.Column).Select(e => e.Req!.AsLong), b.Of(Cat.Column).Select(e => e.Req!.AsLong));
        // e armuar vetëm (redaktori): i njëjti hekur
        var s = Columns.Stacks(b, Rules()).First(x => b.ColumnShare.ContainsKey(x.Storeys[0].Col.Id)); var was = s.Storeys.Select(t => Bars(t.Col)).ToList();
        ColumnDetailer.Run(b, Rules(0), new List<string>(), b.Manual, s.At); Assert.Equal(was, s.Storeys.Select(t => Bars(t.Col)));
    }

    /// <summary>Dritarja tregon hekurin e projektit: elementi i hapur nuk armohet vetëm me forcat e veta, ndryshe nga fletët.</summary>
    [Fact]
    public void An_open_element_has_the_bars_of_the_project()
    {
        var p = Detailed(Tower(), Rules()); Assert.NotEmpty(p.ColumnShare); Assert.NotEmpty(p.BeamKin);
        foreach (var e in p.Elements)
        {
            var s = RebarEditor.Open(p, Rules(), (e.Cat == Cat.Beam ? "tra:" : "kolonë:") + e.Id, type: true); if (s is null) continue;
            Assert.Equal(p.Elements.Select(Bars), s.Current.Elements.Select(Bars));
        }
    }

    /// <summary>Kërkesat që nuk ruhen te skedari (momentet përgjatë traut, veprimet mbi themelin) kalojnë te kopja e projektit.</summary>
    [Fact]
    public void A_copy_keeps_the_demands_that_are_not_saved()
    {
        var p = Sources.Demo.SunkenYard(); Detailed(p, Rules()); var b = p.Of(Cat.Beam).First(e => e.Gravity is not null); var c = p.Of(Cat.Column).First(e => e.Cat == Cat.Column);
        c.Req = new Requirement { NEd = 500, Feet = new() { new("U1", false, false, 500, 1, 2, 3, 4) }, Heads = new() { new("U1", false, false, 480, 4, 3, 2, 1) } };
        var k = RebarEditor.Clone(p); Element At(Element e) => k.Elements.Single(x => x.Id == e.Id && x.Cat == e.Cat);
        Assert.NotNull(At(b).Gravity); Assert.Equal(c.Req.Feet, At(c).Req!.Feet); Assert.Equal(c.Req.Heads, At(c).Req!.Heads); Assert.NotSame(c.Req, At(c).Req);
        Assert.Equal(480, c.Req.Clone(true).Heads!.Single().N); Assert.Equal(3, c.Req.Clone(true).Heads!.Single().Mb);
        BeamDetailer.Run(k, Rules(), new List<string>()); Assert.Equal(p.Of(Cat.Beam).Select(Bars), k.Of(Cat.Beam).Select(Bars));
    }

    /// <summary>Ndryshimi i një kati e lë pjesën tjetër të kolonës me armimin e tipit; "gjithë tipi" nxjerr te të gjitha kolonat të njëjtin armim.</summary>
    [Theory, InlineData("stafat", "Ø10/7.5/10"), InlineData("gjatësor", "16Ø25")]
    public void A_change_by_hand_goes_on_top_of_the_layout_of_the_type(string key, string value)
    {
        var p = Detailed(Tower(), Rules(0)); var g = Columns.Group(Columns.Stacks(p, Rules())).First(x => x.Count > 1); int top = g.Rep.Storeys.Count - 1, types = Columns.Group(Columns.Stacks(p, Rules())).Count;
        EditSession Open(bool all) { var s = RebarEditor.Open(p, Rules(0), "kolonë:" + g.Rep.Storeys[0].Col.Id, type: true)!; var ty = s.View.Fields.First(f => f.Key == EditSession.TypeKey); s.Update(new Dictionary<string, string> { [key] = value, [EditSession.TypeKey] = ty.Options[all ? 1 : 0], [EditSession.Scope] = EditSession.ColOne }); return s; }
        var one = RebarEditor.Clone(p, chosen: true); Open(false).ApplyTo(one); var ids = g.Rep.Storeys.Skip(2).Select(t => t.Col.Id).ToHashSet();
        Assert.NotEqual(Bars(p.Elements.Single(e => e.Id == g.Rep.Storeys[0].Col.Id)), Bars(one.Elements.Single(e => e.Id == g.Rep.Storeys[0].Col.Id)));
        Assert.Equal(p.Elements.Where(e => ids.Contains(e.Id)).Select(Bars), one.Elements.Where(e => ids.Contains(e.Id)).Select(Bars));
        var all = RebarEditor.Clone(p, chosen: true); Open(true).ApplyTo(all); Assert.Equal(types, Columns.Group(Columns.Stacks(all, Rules())).Count);
        // projekti i hapur sërish nxjerr të njëjtat shufra
        foreach (var x in new[] { one, all }) { var again = RebarEditor.Clone(x); Pipeline.Detail(again, Rules(0), new List<string>(), x.Manual.Clone()); Assert.Equal(x.Of(Cat.Column).Select(Bars), again.Of(Cat.Column).Select(Bars)); }
    }
}
