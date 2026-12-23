using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Schedule;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>
/// Redaktori live: shenjat e elementeve në fletë/plane, hapja e panelit nga shenja, ndryshimi i hekurit me rillogaritje
/// (kontrollet dhe prerja ndryshojnë), zbatimi te projekti (vk_manual.json) dhe kthimi te pluginu.
/// </summary>
public class EditorTests(ITestOutputHelper output)
{
    static readonly Urim R = Urim.Default;

    static VkProject Detailed(VkProject p)
    {
        Pipeline.Detail(p, R, new List<string>());
        return p;
    }

    static void Dump(EditView v, ITestOutputHelper o)
    {
        o.WriteLine($"{v.Title} | {v.Where} | {v.Section} | {v.Verdict}");
        foreach (var f in v.Fields) o.WriteLine($"  {f.Group} / {f.Label} [{f.Key}] = {f.Value} (auto {f.Auto}){(f.Manual ? " ME DORË" : "")}");
        foreach (var c in v.Checks) o.WriteLine($"  {(c.Ok ? "✓" : "✗")} {c.Name}: {c.Value} {c.Limit}");
        foreach (var n in v.Notes) o.WriteLine("  ! " + n);
    }

    [Fact]
    public void References_parse_and_plan_and_sheet_items_carry_them()
    {
        Assert.Equal(("kolonë", "C12", "PERDHE", 20), RebarEditor.Parse("kolonë:C12|PERDHE@20"));
        Assert.Equal(("tra", "B7", "", 0), RebarEditor.Parse("tra:B7"));
        Assert.Null(RebarEditor.Parse("pa-shenjë"));

        var p = Detailed(Demo.Plans());
        var info = new ProjectInfo { Object = "PROVË" };
        var refs = Pipeline.PlanSheets(p, R, new List<string>()).SelectMany(sh => sh.Build(info).Items)
                           .Where(x => x.Ref is not null).Select(x => x.Ref!).ToList();
        foreach (var g in refs.GroupBy(x => x[..x.IndexOf(':')])) output.WriteLine($"{g.Key}: {g.Count()}");
        Assert.Contains(refs, x => x.StartsWith("kolonë:"));
        Assert.Contains(refs, x => x.StartsWith("tra:"));
        Assert.Contains(refs, x => x.StartsWith("soletë:"));
        Assert.Contains(refs, x => x.StartsWith("mur:"));
        // çdo shenjë i përket një elementi të projektit
        Assert.Contains(refs, x => x.StartsWith("shkallë:"));
        Assert.All(refs, x => Assert.Contains(p.Elements, e => e.Id == RebarEditor.Parse(x)!.Value.Id));

        var col = Pipeline.ColumnSheets(p, R, new List<string>())[0].Build(info);
        Assert.Contains(col.Items, x => x.Ref is { } s && s.StartsWith("kolonë:") && s.Contains('@'));
        var beam = Pipeline.BeamSheets(p, R, new List<string>())[0].Build(info);
        Assert.Contains(beam.Items, x => x.Ref is { } s && s.StartsWith("tra:"));
    }

    [Fact]
    public void Column_bars_and_stirrups_change_live_then_commit_and_reset()
    {
        var p = Detailed(Demo.Build(4));
        var id = p.Of(Cat.Column).First(c => c.Rebar.Count > 0).Id;
        var s = RebarEditor.Open(p, R, $"kolonë:{id}")!;
        Assert.NotNull(s);
        var v = s.View;
        Dump(v, output);
        var lng = v.Fields.Single(f => f.Key == "gjatësor");
        Assert.Matches(@"^\d+x\d+Ø\d+$", lng.Auto);
        Assert.False(lng.Manual);
        Assert.Contains(v.Preview.Items, x => x is Circle);
        int dots0 = v.Preview.Items.OfType<Circle>().Count(c => c.Fill);

        // më shumë hekur: 5x5Ø22 (16 shufra), stafat Ø10/10/15
        v = s.Set("gjatësor", "5x5Ø22");
        v = s.Set("stafat", "Ø10/10/15");
        Dump(v, output);
        Assert.Equal("5x5Ø22", v.Fields.Single(f => f.Key == "gjatësor").Value);
        Assert.True(v.Fields.Single(f => f.Key == "gjatësor").Manual);
        Assert.Equal("Ø10/10/15", v.Fields.Single(f => f.Key == "stafat").Value);
        Assert.True(v.Preview.Items.OfType<Circle>().Count(c => c.Fill) >= 16);
        Assert.NotEqual(dots0, v.Preview.Items.OfType<Circle>().Count(c => c.Fill));

        // pak hekur: nuk kalon (ρmin, MIDAS)
        v = s.Set("gjatësor", "2x2Ø12");
        Assert.False(v.Pass);
        Assert.Contains(v.Checks, c => !c.Ok);

        // projekti i vërtetë nuk ndryshon pa Zbato
        Assert.Empty(p.Manual.Columns);
        s.Set("gjatësor", "5x5Ø22");
        s.Commit();
        Assert.Single(p.Manual.Columns);
        Assert.Equal("5x5Ø22", p.Manual.Columns[0].Long);
        Assert.Contains(p.Elements.First(e => e.Id == id).Rebar, x => x.Origin == "dore" && x.Dia == 22);

        s.Reset();
        Assert.Empty(p.Manual.Columns);
        Assert.False(s.View.HasManual);
    }

    [Fact]
    public void Beam_top_bottom_and_stirrups_change_live()
    {
        var p = Detailed(Demo.Beams());
        var ln = Analysis.Beams.Lines(p).First(l => l.Axis == "A" && l.Level == "KATI 1");
        var s = RebarEditor.Open(p, R, $"tra:{ln.Spans[1].El.Id}")!;
        var v = s.View;
        Dump(v, output);
        Assert.Contains(v.Fields, f => f.Key == "sipër");
        Assert.Equal(ln.Spans.Count, v.Fields.Count(f => f.Key.StartsWith("poshtë ") && f.Kind == FieldKind.Count));
        Assert.Equal(ln.Spans.Count + 1, v.Fields.Count(f => f.Key.StartsWith("shtesë ") && f.Kind == FieldKind.Count));
        Assert.True(v.Preview.Items.OfType<PLine>().Count() >= 2);

        v = s.Update(new Dictionary<string, string> { ["stafat"] = "Ø10/10/15", ["poshtë 1"] = "5", ["sipër"] = "3Ø18" });
        Dump(v, output);
        Assert.Equal("Ø10/10/15", v.Fields.Single(f => f.Key == "stafat").Value);
        Assert.Equal("3Ø18", v.Fields.Single(f => f.Key == "sipër").Value);
        Assert.Equal("5", v.Fields.Single(f => f.Key == "poshtë 1").Value);

        // stafa shumë të rralla: nuk kalon
        v = s.Set("stafat", "Ø8/30/40");
        Assert.False(v.Pass);

        s.Set("stafat", "Ø10/10/15");
        s.Commit();
        Assert.Contains(p.Manual.Edits, e => e.Kind == BeamDetailer.Kind && e.Values["stafat"] == "Ø10/10/15");
        Assert.Contains(p.Elements.First(e => e.Id == ln.Spans[1].El.Id).Rebar, x => x.Shape == "stafe" && x.Dia == 10);
    }

    [Fact]
    public void Wall_body_and_end_bars_change_live()
    {
        var p = Detailed(Demo.Walls(4));
        var res = Analysis.Walls.Build(p, R.For(p.Info));
        var st = res.Stacks.First(x => x.Kind != Analysis.WallKind.Basement);
        var s = RebarEditor.Open(p, R, $"mur:{st.Storeys[0].El.Id}")!;
        var v = s.View;
        Dump(v, output);
        Assert.Contains(v.Fields, f => f.Key == "vertikale");
        Assert.Contains(v.Fields, f => f.Key == "skajet Ø");
        v = s.Set("vertikale", "Ø14/15");
        v = s.Set("skajet Ø", "Ø20");
        Dump(v, output);
        Assert.Equal("Ø14/15", v.Fields.Single(f => f.Key == "vertikale").Value);
        Assert.Equal("Ø20", v.Fields.Single(f => f.Key == "skajet Ø").Value);
        Assert.Contains(v.Preview.Items.OfType<Text>(), t => t.S.Contains("Ø14/15"));
    }

    [Fact]
    public void Slab_meshes_change_live_and_too_little_steel_fails()
    {
        var p = Detailed(Demo.Plans());
        var slab = p.Of(Cat.Slab).First(e => PlanSheet.KindOf(e) == SlabKind.Solid && e.B >= 180);
        var s = RebarEditor.Open(p, R, $"soletë:{slab.Id}")!;
        var v = s.View;
        Dump(v, output);
        Assert.NotEmpty(v.Checks);
        Assert.True(v.Pass);
        Assert.Matches(@"^Ø\d+/\d+", v.Fields.Single(f => f.Key == "poshtë X").Auto);

        v = s.Set("poshtë X", "Ø8/35");
        Dump(v, output);
        Assert.False(v.Pass);
        Assert.Equal("Ø8/35", v.Fields.Single(f => f.Key == "poshtë X").Value);
        v = s.Set("poshtë X", "Ø14/10");
        Assert.True(v.Checks.Where(c => c.Name.Contains("poshtë X")).All(c => c.Ok));
        Assert.Contains(v.Preview.Items.OfType<Text>(), t => t.S.Contains("Ø14/10"));
    }

    [Fact]
    public void Footing_bottom_mesh_changes_live_and_group_scope_writes_all_members()
    {
        var p = Detailed(Demo.Footings());
        var (pads, _) = Footings.Run(p, R.For(p.Info));
        var fd = pads.First(x => x.Ids.Count > 1);
        var s = RebarEditor.Open(p, R, $"themel:{fd.Ids[0]}")!;
        var v = s.View;
        Dump(v, output);
        Assert.Contains(v.Fields, f => f.Key == RebarEditor.Kinds[0] || f.Key == "poshtë u");
        Assert.True(v.Preview.Items.Count > 20);

        v = s.Set("poshtë u", "Ø10/30");
        Dump(v, output);
        Assert.False(v.Pass);
        v = s.Update(new Dictionary<string, string> { ["poshtë u"] = "Ø16/10", ["poshtë v"] = "Ø16/10", [EditSession.Scope] = v.Fields.Single(f => f.Key == EditSession.Scope).Options[1] });
        s.Commit();
        Assert.Equal(fd.Ids.Count, p.Manual.Edits.Count(e => e.Kind == Footings.Kind));
    }
}

/// <summary>Hekurat e vizatuar me dorë (VKHEKURVIZ): forma, gjatësia në 5 cm, kodi BS 8666, tabela, paleta dhe prerja 12 m.</summary>
public class DrawnBarTests
{
    static readonly Urim R = Urim.Default;

    [Fact]
    public void Shapes_lengths_and_codes_come_from_the_drawing_and_scale()
    {
        // drejt 1:50: 80 mm letre = 4.00 m
        var s0 = DrawnBars.Analyze(new[] { new P2(0, 0), new P2(40, 0), new P2(80, 0) }, false, 50, 16, R);
        Assert.Equal("00", s0.Code);
        Assert.Single(s0.Segs);
        Assert.Equal(4000, s0.Length);
        // L 1:25: 3.12 m + 0.31 m → L = 345 cm (rrumbullakosur lart në 5 cm)
        var sl = DrawnBars.Analyze(new[] { new P2(0, 12.4), new P2(0, 0), new P2(124.8, 0) }, false, 25, 16, R);
        Assert.Equal("11", sl.Code);
        Assert.Equal(3450, sl.Length);
        Assert.Equal(0, sl.Length % 50);
        // U me këmbët nga e njëjta anë
        var su = DrawnBars.Analyze(new[] { new P2(0, 10), new P2(0, 0), new P2(100, 0), new P2(100, 10) }, false, 20, 12, R);
        Assert.Equal("21", su.Code);
        // stafë e mbyllur 30x50 (1:10) me dy grepa 135°
        var st = DrawnBars.Analyze(new[] { new P2(0, 0), new P2(24, 0), new P2(24, 44), new P2(0, 44) }, true, 10, 8, R);
        Assert.Equal("51", st.Code);
        Assert.Equal(4, st.Bends.Count);
        Assert.True(st.Length >= 2 * (240 + 440) + 2 * R.StirrupHook(8) - 1);
    }

    [Fact]
    public void Drawn_bars_go_to_the_schedule_the_editor_and_the_cutting_plan()
    {
        var p = Demo.Beams();
        Pipeline.Detail(p, R, new List<string>());
        var ln = Analysis.Beams.Lines(p).First(l => l.Axis == "A" && l.Level == "KATI 1");
        var id = ln.Spans[1].El.Id;
        var bar = new DrawnBar
        {
            Id = "b1", Ref = $"tra:{id}", Sheet = "K-B-01", Dia = 16, Count = 2, Nr = DrawnBars.NextNr(p.Manual, "K-B-01"), Scale = 50,
            Pts = new List<P2> { new(0, -400), new(0, 0), new(3000, 0) },
        };
        Assert.Equal(101, bar.Nr);
        p.Manual.Drawn.Add(bar);

        var sch = DrawnBars.Schedule(p.Manual.Drawn, R);
        var row = Assert.Single(sch.Rows);
        Assert.Equal(101, row.Nr);
        Assert.Equal(3400, row.LengthMm);
        Assert.Equal("11", row.Code);
        Assert.Equal(2, row.Total);
        Assert.True(sch.TotalWeight > 10);
        var table = Blocks.BarTable(sch, "HEKURAT E VIZATUAR ME DORË", "copë");
        Assert.Contains(table.Items.OfType<Text>(), t => t.S == "101" || t.S.Contains("101"));

        var s = RebarEditor.Open(p, R, $"tra:{id}")!;
        Assert.Contains(s.View.Drawn, l => l.StartsWith("(101) 2Ø16 L=340"));

        var plans = Pipeline.CutPlans(p, R, new List<string>());
        Assert.Contains(plans, c => c.Dia == 16);
        Assert.Equal(102, DrawnBars.NextNr(p.Manual, "K-B-01"));
    }
}
