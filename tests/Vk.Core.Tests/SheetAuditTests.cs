using System.Text.RegularExpressions;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Auditi i fletëve (28.12): shkrime dhe tabela që lexohen njësoj kudo.</summary>
public class SheetAuditTests
{
    [Fact]
    public void Cover_is_printed_the_same_in_every_note()
    {
        var p = Demo.Build(); p.Info.CoverSlab = 25;
        var r = new Urim(); Pipeline.Detail(p, r, new());
        var notes = Pipeline.PlanSheets(p, r, new()).Concat(Pipeline.SlabSheets(p, r, new())).SelectMany(s => s.Notes).Where(t => t.Contains("soleta", StringComparison.OrdinalIgnoreCase) && t.Contains("Shtresa", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.NotEmpty(notes);
        Assert.All(notes, t => Assert.Contains("2.5 cm", t));                 // jo "3 cm" te njëra fletë dhe "2.5 cm" te tjetra
    }

    [Fact]
    public void Scales_of_a_sheet_are_listed_once()
    {
        var s = new Sheet { Scales = "1:50, 1:25,1:50 , 1:25" };
        Assert.Equal("1:50, 1:25", s.Scales);
    }

    [Fact]
    public void Level_mark_does_not_repeat_the_elevation_as_the_name()
    {
        var d = new Vk.Core.Drawing.Drawing(); d.LevelMark(new P2(0, 0), "+2.72", "+2.72"); d.LevelMark(new P2(0, 20), "+5.44", "KATI 2");
        Assert.Equal(new[] { "+2.72", "+5.44", "KATI 2" }, d.Items.OfType<Text>().Select(t => t.S));
    }

    [Fact]
    public void Same_bar_of_a_stair_has_one_position_in_all_flights()
    {
        var p = Demo.StairTypes(); var r = new Urim(); Pipeline.Detail(p, r, new()); int shared = 0;
        foreach (var c in StairDesign.Run(p, r))
        {
            var bars = c.Flights.SelectMany(f => f.Bars).ToList();
            foreach (var g in bars.Where(b => b.Runs is null).GroupBy(b => (b.Dia, b.Shape, b.Role, L: Math.Round(b.Length), Sk: string.Join(";", b.Sketch.Select(q => $"{q.X:0},{q.Y:0}")))))
            {
                Assert.True(g.Select(b => b.Nr).Distinct().Count() == 1, $"{c.Mark}: pozicionet {string.Join(", ", g.Select(b => b.Nr).Distinct())} janë e njëjta shufër"); if (g.Count() > 1) shared++;
            }
            var rows = PileSheet.Schedule(bars.Select(b => (b, 1))).Rows;
            Assert.Equal(rows.Count, rows.Select(x => x.Nr).Distinct().Count()); Assert.Equal(bars.Sum(b => b.Count), rows.Sum(x => x.PerElement));
        }
        Assert.True(shared > 0);
    }

    [Fact]
    public void Bars_of_varying_length_show_the_range_and_never_the_average()
    {
        var v = new BarRow(3, 12, "drejt", BarRole.Long, 5950, 12, 1, new List<P2>()) { Note = "L var. 515–675, te harku" };
        Assert.Equal("515–675", v.Range); Assert.Equal("te harku", v.NoteOnly);
        var one = new BarRow(4, 12, "drejt", BarRole.Long, 5950, 12, 1, new List<P2>()) { Note = "te harku" };
        Assert.Equal("", one.Range); Assert.Equal("te harku", one.NoteOnly);
    }

    [Fact]
    public void Wall_sections_are_numbered_from_top_left_to_bottom_right()
    {
        var p = Demo.Raft(); var r = new Urim(); Pipeline.Detail(p, r, new()); int seen = 0;
        foreach (var s in Pipeline.WallSheets(p, r, new()).Where(x => x.Code.StartsWith("K-M-")))
        {
            var t = s.Content.Items.OfType<Text>().Select(x => (M: Regex.Match(x.S, @"^PRERJA (\d+)-\1$"), x.At)).Where(x => x.M.Success).Select(x => (N: int.Parse(x.M.Groups[1].Value), x.At)).OrderBy(x => x.N).ToList();
            // në të njëjtën kolonë numrat zbresin, në të njëjtin rresht shkojnë djathtas
            for (int i = 0; i < t.Count; i++)
                for (int j = i + 1; j < t.Count; j++)
                {
                    if (Math.Abs(t[i].At.X - t[j].At.X) < 5) { Assert.True(t[i].At.Y > t[j].At.Y - 1, $"{s.Code}: {t[i].N} nën {t[j].N}"); seen++; }
                    if (Math.Abs(t[i].At.Y - t[j].At.Y) < 5) { Assert.True(t[i].At.X < t[j].At.X + 1, $"{s.Code}: {t[i].N} djathtas {t[j].N}"); seen++; }
                }
        }
        Assert.True(seen > 0);
    }

    [Theory]
    [InlineData("Build")]
    [InlineData("PlansOrganic")]
    [InlineData("RampLoop")]
    public void Outer_dimension_values_stay_off_the_grid_lines(string demo)
    {
        var p = demo switch { "Build" => Demo.Build(), "RampLoop" => Demo.RampLoop(), _ => Demo.PlansOrganic() }; var r = new Urim(); Pipeline.Detail(p, r, new()); int n = 0;
        foreach (var s in Pipeline.PlanSheets(p, r, new()))
        {
            var grid = s.Content.Items.OfType<Line>().Where(l => l.Layer == Layers.Grid && (l.B - l.A).Len > 40).ToList();
            foreach (var d in s.Content.Items.OfType<Dim>().Where(d => (d.DB - d.DA).Len > 60))
            {
                var c = d.TextBox.Center; n++;
                Assert.False(grid.Any(l => { var u = (l.B - l.A).Unit; double t = (c - l.A).Dot(u); return t > 0 && t < (l.B - l.A).Len && Math.Abs((c - l.A).Cross(u)) < 0.4; }), $"{s.Code}: kuota {d.Value} te ({c.X:0}, {c.Y:0}) bie mbi një aks");
            }
        }
        Assert.True(n > 0);
    }

    /// <summary>Skica në tabelën e hekurit: brinjët mblidhen sa L. Kolona mbi tra e kishte këmbën dhe kthimin me hijen e tyre (19.5 + 270.5 + 26 për L = 335).</summary>
    [Theory]
    [InlineData("PlantedOnBeams")]
    [InlineData("Build")]
    [InlineData("Beams")]
    [InlineData("Footings")]
    [InlineData("StairTypes")]
    public void Sketch_segments_add_up_to_the_length(string demo)
    {
        var p = demo switch { "PlantedOnBeams" => Demo.PlantedOnBeams(), "Beams" => Demo.Beams(), "Footings" => Demo.Footings(), "StairTypes" => Demo.StairTypes(), _ => Demo.Build() };
        var r = new Urim(); Pipeline.Detail(p, r, new()); int n = 0;
        foreach (var q in Quantities.All(p, r, null, true)) foreach (var b in q.Sched.Rows)
        {
            if (b.Sketch.Count < 2 || b.Role == BarRole.Stirrup) continue; double s = 0; n++;
            for (int i = 1; i < b.Sketch.Count; i++) s += (b.Sketch[i] - b.Sketch[i - 1]).Len;
            Assert.True(Math.Abs(s - b.LengthMm) <= 60, $"{q.Mark} poz. {b.Nr}: skica {s / 10:0.#} cm, L = {b.LengthMm / 10:0.#} cm");
        }
        Assert.True(n > 20);
    }
}
