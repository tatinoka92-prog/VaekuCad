using System.Globalization;
using System.Text.RegularExpressions;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;
using Xunit;
using Xunit.Abstractions;

namespace Vk.Core.Tests;

/// <summary>Disa ndërtesa të rastësishme nga vizatimi deri te fletët: asnjë gabim, çdo element me hekur, asnjë shkrim mbi tjetrin, hekuri i fletëve = sasitë.</summary>
public class RandomBuildingTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(7)]    // traveta të kryqëzuara, shkalla me trarin e supozuar pranë rombit
    [InlineData(15)]   // radier, shkallë, dy mure
    [InlineData(42)]   // soletë pa trarë me kolona të rrumbullakëta, themele të veçuara, kafaz
    [InlineData(45)]   // traveta, bazament dy kate
    [InlineData(83)]   // koka mbi pilota, bazament, trarë të shkurtër pranë kafazit
    [InlineData(84)]   // radier, një kat, trarë 60 × 30
    public void FromTheDrawingToTheSheets(int seed)
    {
        var inf = new RandomBuilding.Info(); var s = RandomBuilding.Make(seed, inf); output.WriteLine(inf.Text); Assert.Empty(SamePlace.Warnings(s.Live));
        var file = Path.Combine(Path.GetTempPath(), $"vk_rast_{Guid.NewGuid():N}.json"); VkProject p; try { VkJson.Save(s.Live, file); p = Pipeline.Load(file, null, new List<string>()); } finally { File.Delete(file); }
        var r = s.Rules; Assert.DoesNotContain(StructModel.Of(p, r).Issues, i => i.Kind == IssueKind.Error);
        var bad = new List<string>(); var sum = new SortedDictionary<string, double>();
        var stages = SelfTest.Run(p, r, new List<string>(), (sh, d) => { bad.AddRange(Overlaps(sh, d)); foreach (var (kind, kg) in Totals(sh, d)) sum[kind] = sum.GetValueOrDefault(kind) + kg; });
        Assert.All(stages, x => Assert.True(x.Ok, $"{x.Stage}: {x.Error}")); Assert.True(bad.Count == 0, string.Join("\n", bad));
        foreach (var e in p.Elements) foreach (var b in e.Rebar) Assert.True(double.IsFinite(b.BarLength) && b.BarLength > 0 && b.BarLength <= r.MaxBarLength + 1 && b.Count > 0, $"{e.Mark} Ø{b.Dia} L={b.BarLength} n={b.Count}");
        Assert.DoesNotContain(Checker.Run(p, r), c => c.Status == Status.NoRebar);
        // TOTALI i tabelave në fletë = sasitë e hekurit
        double sheets = sum.Values.Sum(), book = Quantities.All(p, r, null, asSheets: true).Sum(q => q.Sched.TotalWeight); output.WriteLine($"fletët {sheets:0.0} kg, sasitë {book:0.0} kg · {string.Join(" ", sum.Select(x => $"{x.Key} {x.Value:0}"))}");
        Assert.True(sheets > 500 && Math.Abs(sheets - book) <= 0.001 * book + 1, $"{sheets:0.0} ≠ {book:0.0}");
    }

    /// <summary>Edhe me rregulla të ndryshuara te dritarja "Rregullat" asnjë shkrim nuk bie mbi tjetrin.</summary>
    [Theory]
    [InlineData(5, "K-B")]     // shufër montimi më e shkurtër se etiketa e saj, me këmbë lart
    [InlineData(89, "K-M")]    // grupet e zhvendosura: dy pozicione të një grupi ecin përbri në të njëjtin kat
    [InlineData(246, "K-M")]   // muri fqinj nën kafaz: skicat e stafave anash tij, jo mbi beton
    public void TheSheetsStayReadableWithOtherRules(int seed, string codes)
    {
        var inf = new RandomBuilding.Info(); var s = RandomBuilding.Make(seed, inf); output.WriteLine(inf.Text); var r = s.Rules.Copy();
        if (codes == "K-B") { r.MaxBarLength = 8500; r.ColumnSway = true; r.MinClearSpacing = 29; s.Live.Info.Materials("C45/55", null); } else { r.WallVertStagger = true; s.Live.Info.Materials("C40/50", null); }
        var bad = new List<string>(); int seen = 0; SelfTest.Run(s.Live, r, new List<string>(), (sh, d) => { if (sh.Code.StartsWith(codes)) { seen++; bad.AddRange(Overlaps(sh, d)); } });
        Assert.True(seen > 1); Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    /// <summary>I njëjti numër jep të njëjtën ndërtesë: një gabim i gjetur përsëritet.</summary>
    [Fact]
    public void TheSameSeedGivesTheSameBuilding()
    {
        static string Key(int seed) => string.Join("\n", RandomBuilding.Make(seed, new()).Live.Elements.Select(e => $"{e.Cat} {e.Type} {e.P1} {e.P2} {e.B:0} {e.H:0}")); Assert.Equal(Key(84), Key(84));
    }

    static IEnumerable<string> Overlaps(Sheet s, Drawing.Drawing d)
    {
        var a = s.Format.Area; var e = s.Content.Extents; if (!(e.MinX >= a.MinX - 0.8 && e.MaxX <= a.MaxX + 0.8 && e.MinY >= a.MinY - 0.8 && e.MaxY <= a.MaxY + 0.8)) yield return $"{s.Code}: jashtë fletës";
        var t = d.Items.OfType<Text>().Where(x => x.S.Trim().Length > 0 && x.Rot % (Math.PI / 2) < 1e-6).Select(x => { var q = Box.Empty; x.Extend(ref q); return (x.S, Q: q.Inflate(-0.25)); }).OrderBy(x => x.Q.MinX).ToList();
        for (int i = 0; i < t.Count; i++) for (int j = i + 1; j < t.Count && t[j].Q.MinX < t[i].Q.MaxX; j++) if (t[i].Q.Overlaps(t[j].Q, 0)) yield return $"{s.Code}: '{t[i].S}' × '{t[j].S}'";
        foreach (var x in t) if (x.S.Contains("NaN") || x.S.Contains("Infinity") || x.S.Contains('∞')) yield return $"{s.Code}: '{x.S}'";
    }

    static IEnumerable<(string Kind, double Kg)> Totals(Sheet s, Drawing.Drawing d)
    {
        var ts = d.Items.OfType<Text>().ToList();
        foreach (var t in ts.Where(t => t.S == "TOTALI"))
            if (ts.Where(q => Math.Abs(q.At.Y - t.At.Y) < 0.5 && q.At.X > t.At.X && q.At.X < t.At.X + 70 && q.S.EndsWith(" kg")).OrderBy(q => q.At.X).FirstOrDefault() is { } v)
                yield return (Regex.Replace(s.Code, @"-?\d.*$", ""), double.Parse(v.S[..^3].Replace(" ", "").Replace("\u00a0", ""), CultureInfo.InvariantCulture));
    }
}
