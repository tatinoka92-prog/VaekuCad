using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Betoni i çdo elementi: klasa e materialit të tij te analiza, armimi, kontrolli, fletët dhe volumet; ajo e projektit vetëm kur elementi s'ka të vetën.</summary>
public class ConcreteClassTests
{
    const string Lo = "C25/30", Hi = "C50/60";

    static (List<string> Checks, Dictionary<string, List<string>> Texts, VkProject P) Run(VkProject p, string info, Func<Element, string> own, Urim? rules = null)
    {
        p.Info.Concrete = info; foreach (var e in p.Elements) e.Material = own(e); var r = rules ?? new Urim(); var log = new List<string>(); var opt = new SheetOptions(); Pipeline.Detail(p, r, log);
        var ch = Pipeline.Check(p, r, log).Select(c => $"{c.Cat}|{c.Ids.FirstOrDefault()}|{c.Level}|{c.Provided}|" + string.Join(";", c.Lines.Select(l => $"{l.Name}: {l.Value} / {l.Limit}"))).ToList();
        var d = new Dictionary<string, List<string>>(); foreach (var k in SheetKinds.All.Where(k => k.In(p, opt))) foreach (var s in k.Build(p, r, opt, log)) d[s.Code] = s.Content.Items.OfType<Text>().Select(t => t.S).Concat(s.Notes).OrderBy(x => x, StringComparer.Ordinal).ToList();
        return (ch, d, p);
    }

    public static TheoryData<string> Demos => new() { "build", "walls", "footings", "ground", "joists", "stairs", "piles", "ramp" };
    static VkProject Demo1(string n) => n switch
    {
        "build" => Demo.Build(2), "walls" => Demo.Walls(1), "footings" => Demo.Footings(2), "ground" => Demo.GroundBeams(2), "joists" => Demo.Joists(), "stairs" => Demo.StairTypes(), "piles" => Demo.Piles(2), _ => Demo.RampLoop(),
    };

    /// <summary>Klasa te çdo element = klasa te projekti: i njëjti armim, kontroll dhe fletë. Çdo vend që harron elementin e merr klasën e gabuar dhe del këtu.</summary>
    [Theory, MemberData(nameof(Demos))]
    public void ClassOnEveryElementGivesTheSameProjectAsTheProjectClass(string demo)
    {
        var a = Run(Demo1(demo), Hi, _ => ""); var b = Run(Demo1(demo), Lo, _ => "Beton " + Hi + " armuar");
        Assert.Equal(a.Checks, b.Checks); Assert.Equal(a.Texts.Keys, b.Texts.Keys); foreach (var (k, t) in a.Texts) Assert.True(t.SequenceEqual(b.Texts[k]), $"{k}: {string.Join(" | ", t.Except(b.Texts[k]).Take(5))} <> {string.Join(" | ", b.Texts[k].Except(t).Take(5))}");
    }

    [Fact]
    public void ARuleClassHoldsForTheWholeProject()
    {
        var a = Run(Demo.Build(2), Lo, _ => "", new Urim { Concrete = "C35/45" }); var b = Run(Demo.Build(2), Lo, e => e.Cat == Cat.Beam ? "Beton " + Hi : "C30/37", new Urim { Concrete = "C35/45" });
        Assert.Equal(a.Checks, b.Checks); foreach (var (k, t) in a.Texts) Assert.Equal(t, b.Texts[k]); Assert.Contains(b.Texts.Values.SelectMany(t => t), t => t.Contains("C35/45")); Assert.DoesNotContain(b.Texts.Values.SelectMany(t => t), t => t.Contains(Hi) || t.Contains("C30/37"));
    }

    [Fact]
    public void EachStoreyOfAColumnHasItsOwnClassAndTheLapTheWeaker()
    {
        var p = Demo.Build(3); p.Info.Concrete = Lo; var r0 = new Urim().For(p.Info); var s0 = Columns.Stacks(p, r0)[0]; s0.Storeys[0].Col.Material = Hi; var r = Pipeline.Rules(p, new Urim());
        var s = Columns.Stacks(p, r).First(x => x.Storeys[0].Col.Id == s0.Storeys[0].Col.Id); var (a, b) = (s.Storeys[0], s.Storeys[1]);
        Assert.Equal(50, r.Of(a.Col).Fck); Assert.Equal(25, r.Of(b.Col).Fck); Assert.Equal(25, r.Of(new[] { a.Col, b.Col }).Fck);
        Assert.Equal(25, Columns.InBase(r, s, a).Fck); Assert.Equal(25, Columns.InJoint(r, a).Fck);        // themeli dhe nyja kanë betonin më të dobët
        foreach (var e in a.TopSolid) e.Material = Hi; Assert.Equal(50, Columns.InJoint(r, a).Fck);
    }

    [Fact]
    public void ABeamLineTakesTheLowestClassOfItsSpansAndTheAnchorageThatOfTheColumn()
    {
        var p = Demo.Build(2); p.Info.Concrete = Lo; foreach (var e in p.Of(Cat.Beam)) e.Material = Hi; var r = Pipeline.Rules(p, new Urim()); var ln = Beams.Lines(p).First(l => l.Spans.Count > 1 && l.Supports[0].El?.Cat == Cat.Column);
        Assert.Equal(50, r.Of(ln.Elements).Fck); Assert.Equal(25, BeamAnchor.In(r.Of(ln.Elements), ln, ln.Supports[0]).Fck);
        ln.Spans[1].El.Material = "C30/37"; Assert.Equal(30, r.Of(ln.Elements).Fck);
    }

    [Fact]
    public void ColumnsOfDifferentClassAreNotTheSameType()
    {
        List<ColumnGroup> Groups(string? strong) { var p = Demo.Build(2); p.Info.Concrete = Lo; if (strong is not null) foreach (var c in Columns.Stacks(p, new Urim().For(p.Info)).First(s => s.Storeys[0].Col.Id == strong).Storeys) c.Col.Material = Hi; Pipeline.Detail(p, new Urim(), new()); return Columns.Group(Columns.Stacks(p, Pipeline.Rules(p, new Urim()))); }
        var all = Groups(null).First(g => g.Members.Count > 1); string id = all.Members[0].Storeys[0].Col.Id, other = all.Members[1].Storeys[0].Col.Id; var now = Groups(id);
        Assert.Single(now.First(g => g.Members.Any(m => m.Storeys[0].Col.Id == id)).Members); Assert.DoesNotContain(now.First(g => g.Members.Any(m => m.Storeys[0].Col.Id == other)).Members, m => m.Storeys[0].Col.Id == id);
    }

    [Fact]
    public void NotesAndCoverNameEveryClassWithItsElements()
    {
        var (_, t, p) = Run(Demo.Build(2), Lo, e => e.Cat == Cat.Beam ? Hi : ""); var plan = t.Where(x => x.Key.StartsWith("K-SP")).SelectMany(x => x.Value).ToList();
        Assert.Contains(plan, x => x.Contains($"{Lo} te") && x.Contains($"{Hi} te trarët")); Assert.Contains(t.First(x => x.Key.StartsWith("K-B")).Value, x => x.Contains(Hi)); Assert.DoesNotContain(t.Where(x => x.Key.StartsWith("K-K")).SelectMany(x => x.Value), x => x.Contains(Hi));
        Assert.Equal($"{Lo} / {Hi}", ConcreteClass.All(p)); var k = ConcreteClass.Kinds(p.Info, p.Elements); Assert.Equal(new[] { Lo, Hi }, k.Select(x => x.Class)); Assert.Equal("trarët", k[1].What); Assert.True(ConcreteClass.Mixed(p));
    }

    [Fact]
    public void ThePlanNoteNamesTheStrongColumnsWithTheMarksOfThePlan()
    {
        var p = Demo.Build(2); p.Info.Concrete = Lo; var s = Columns.Stacks(p, new Urim().For(p.Info))[0]; foreach (var st in s.Storeys) st.Col.Material = Hi;
        var log = new List<string>(); Pipeline.Detail(p, new Urim(), log); var sh = Pipeline.PlanSheets(p, new Urim(), log); var notes = sh.SelectMany(x => x.Notes).Where(x => x.Contains(Hi)).ToList(); Assert.NotEmpty(notes);
        string mark = Columns.Group(Columns.Stacks(p, Pipeline.Rules(p, new Urim()))).First(g => g.Members.Any(m => m.Storeys[0].Col.Id == s.Storeys[0].Col.Id)).Mark; Assert.All(notes, x => Assert.Contains($"{Hi} te kolonat {mark}", x));
        var k = ConcreteClass.Kinds(p.Info, p.Elements, _ => ""); Assert.Contains(k, x => x.Class == Hi && x.What == $"{s.Storeys.Count} kolona");
    }

    [Theory]
    [InlineData("Beton C 35/45 – trarë", "C35/45")]
    [InlineData("Concrete, Cast-in-Place - c30/37", "C30/37")]
    [InlineData("Concrete, Cast-in-Place gray", null)]
    [InlineData("", null)]
    public void TheClassIsReadFromTheMaterialName(string name, string? cls) => Assert.Equal(cls, ConcreteClass.In(name));

    [Fact]
    public void SettingTheClassKeepsTheMaterialName()
    {
        var e = new Element { Material = "Beton C30/37 armuar" }; ConcreteClass.Set(e, "C35/45"); Assert.Equal("Beton C35/45 armuar", e.Material); e.Material = "Beton"; ConcreteClass.Set(e, "C35/45"); Assert.Equal("C35/45", e.Material);
    }

    [Fact]
    public void ThePlanChangesTheClassOfChosenElementsAndTheProjectClassLeavesThemAlone()
    {
        var p = Demo.Build(2); p.Info.Concrete = "C30/37"; foreach (var c in p.Of(Cat.Column)) c.Material = "Beton C30/37"; var s = new PlanSession(p, new PlanFile(), null, new Urim()); var beam = p.Of(Cat.Beam).First();
        Assert.True(s.Do(new[] { new PlanOp { Kind = PlanKinds.Materials, Ids = new() { beam.Id }, Concrete = "C35/45" } }).Ok); Assert.Equal("C35/45", ConcreteClass.Of(s.Live.Info, s.Live.Elements.First(e => e.Id == beam.Id)));
        Assert.All(s.Live.Of(Cat.Beam).Where(b => b.Id != beam.Id), b => Assert.Equal("C30/37", ConcreteClass.Of(s.Live.Info, b)));
        var res = s.Do(new[] { new PlanOp { Kind = PlanKinds.Materials, Concrete = "C40/50" } }); Assert.True(res.Ok); Assert.Contains(res.Effects, e => e.Name == "Betoni i vet");
        Assert.Equal("C35/45", ConcreteClass.Of(s.Live.Info, s.Live.Elements.First(e => e.Id == beam.Id))); Assert.All(s.Live.Elements.Where(e => e.Id != beam.Id), e => Assert.Equal("C40/50", ConcreteClass.Of(s.Live.Info, e)));
        Assert.False(s.Do(new[] { new PlanOp { Kind = PlanKinds.Materials, Ids = new() { beam.Id }, Concrete = "B500" } }).Ok); Assert.Equal("", p.Elements.First(e => e.Id == beam.Id).Material);       // burimi nuk preket
    }

    [Fact]
    public void TheAnalysisModelAndItsPrintFollowTheElement()
    {
        var p = Demo.Build(2); p.Info.Concrete = Lo; var r = Pipeline.Rules(p, new Urim()); var m0 = StructModel.Of(p, r); string a = MidasMap.PrintOf(m0); Assert.Equal(new[] { Lo }, m0.Materials.Select(x => x.Class).Distinct());
        p.Of(Cat.Beam).First().Material = Hi; var m1 = StructModel.Of(p, r); Assert.Equal(new[] { Lo, Hi }, m1.Materials.Select(x => x.Class).Distinct().OrderBy(Eurocode.Fck)); Assert.NotEqual(a, MidasMap.PrintOf(m1));
        var one = Pipeline.Rules(p, new Urim { Concrete = "C35/45" }); Assert.Equal(new[] { "C35/45" }, StructModel.Of(p, one).Materials.Select(x => x.Class).Distinct());
    }

    [Fact]
    public void TheConcreteTakeoffSplitsByClass()
    {
        var p = Demo.Build(2); p.Info.Concrete = Lo; var rows0 = ConcreteTakeoff.Of(p, new Urim()); foreach (var e in p.Of(Cat.Beam)) e.Material = Hi; var rows = ConcreteTakeoff.Of(p, new Urim());
        Assert.Contains(rows, x => x.Class == Hi); Assert.Equal(rows0.Sum(x => x.Volume), rows.Sum(x => x.Volume), 3); Assert.DoesNotContain(rows0, x => x.Class == Hi);
    }

    [Fact]
    public void TheRuleBookNamesTheElementsWithAWeakClass()
    {
        var p = Demo.Walls(1); p.Info.Concrete = "C30/37"; var it = RuleBook.All.First(i => i.Id == "RG-02"); var r = Pipeline.Rules(p, new Urim()); Assert.Empty(it.Model!(p, r).Fails);
        foreach (var e in p.Of(Cat.Slab)) e.Material = "C12/15"; var f = Assert.Single(it.Model!(p, r).Fails); Assert.Contains("C12/15 te soletat", f.Why);
    }
}
