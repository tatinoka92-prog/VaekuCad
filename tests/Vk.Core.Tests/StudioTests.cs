using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Mcp;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Vk.Export;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Vaeku Studio: llojet e fletëve, dërgimi te AutoCAD-i (plugin i simuluar) dhe eksporti në skedar.</summary>
public class StudioTests
{
    static List<SheetPack> Packs(SheetKind k, VkProject p, ICollection<string>? only = null, SheetOptions? opt = null) =>
        SheetKinds.Packs(k, p, Urim.Default, opt ?? new SheetOptions(), new ManualFile(), only, new List<string>());

    [Fact]
    public void Every_kind_of_the_full_demo_builds_in_its_own_row_without_overlap()
    {
        var p = Demo.Plans();
        var packs = new List<SheetPack>(); var opt = new SheetOptions();
        // gropa nuk vjen nga modeli: pa të, lloji "Gërmimi" nuk ofrohet
        Assert.False(SheetKinds.Digs.In(p, opt)); Assert.Empty(Packs(SheetKinds.Digs, p, opt: opt));
        var dig = Dig.AroundRaft(p, Urim.Default)!; dig.Id = "g1"; opt.Plan = new PlanNotes(); opt.Plan.Digs.Add(dig.Tidy()); Assert.True(SheetKinds.Digs.In(p, opt));
        foreach (var k in SheetKinds.All)
        {
            var mine = Packs(k, p, opt: opt);
            Assert.True(!k.In(p, opt) || mine.Count > 0, k.Name);
            Assert.All(mine, x => Assert.Empty(x.Errors));
            Assert.All(mine, x => Assert.Contains(x.Prefix, k.Prefixes));
            packs.AddRange(mine);
        }
        // radieri dhe soletat ndajnë rreshtin: asnjë fletë nuk bie mbi një tjetër
        var all = packs.SelectMany(x => x.Sheets).ToList();
        Assert.Equal(all.Count, all.Select(s => s.Code).Distinct().Count());
        for (int i = 0; i < all.Count; i++)
            for (int j = i + 1; j < all.Count; j++)
            {
                var (a, b) = (all[i], all[j]);
                bool apart = a.Origin.X + a.Format.W <= b.Origin.X || b.Origin.X + b.Format.W <= a.Origin.X
                          || a.Origin.Y + a.Format.H <= b.Origin.Y || b.Origin.Y + b.Format.H <= a.Origin.Y;
                Assert.True(apart, $"{a.Code} mbi {b.Code}");
            }
    }

    [Fact]
    public void The_whole_project_goes_in_one_file_of_each_format()
    {
        var p = Demo.Plans();
        var packs = SheetKinds.All.SelectMany(k => Packs(k, p)).ToList();
        int n = packs.Sum(x => x.Sheets.Count);
        var dir = Directory.CreateTempSubdirectory("vkstudio").FullName;
        try
        {
            foreach (var ext in new[] { "dwg", "dxf", "pdf" })
            {
                var r = SheetExport.Write(Path.Combine(dir, "p." + ext), packs, "PROVË");
                Assert.Equal(n, r.Sheets);
                Assert.Empty(r.Notes);
            }
            Assert.Equal(new[] { "p.dwg", "p.dxf", "p.pdf" }, Directory.GetFiles(dir).Select(Path.GetFileName).Order());   // asnjë skedar i përkohshëm
            var doc = ACadSharp.IO.DwgReader.Read(Path.Combine(dir, "p.dwg"));
            foreach (var s in packs.SelectMany(x => x.Sheets)) Assert.Contains(doc.Layouts, l => l.Name == s.Code);
            Assert.Throws<NotSupportedException>(() => SheetExport.Write(Path.Combine(dir, "p.txt"), packs, ""));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Every_character_of_the_sheets_has_a_glyph_in_the_pdf()
    {
        foreach (var p in new[] { Demo.Plans(), Demo.Walls(), Demo.Beams(), Demo.Piles(), Demo.Footings() })
            foreach (var s in SheetKinds.All.SelectMany(k => Packs(k, p)).SelectMany(x => x.Sheets))
                foreach (var t in s.Drawing.Items.OfType<Text>())
                    foreach (var c in PrimCheck.CleanText(t.S))
                        Assert.True(PdfExport.Shows(c), $"{s.Code}: \"{t.S}\" ka '{c}' (U+{(int)c:X4})");
    }

    [Fact]
    public void Kinds_missing_from_the_project_give_nothing()
    {
        var p = Demo.Walls();
        Assert.False(SheetKinds.Pools.Has(p));
        Assert.Empty(Packs(SheetKinds.Pools, p));
    }

    [Fact]
    public void Chosen_columns_reach_autocad_through_the_pipe_and_the_file_is_removed()
    {
        var p = Demo.Build(4);
        var full = Packs(SheetKinds.Columns, p).Single();
        var one = Packs(SheetKinds.Columns, p, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { full.Sheets[^1].Key }).Single();
        Assert.True(one.Partial);
        Assert.Equal(full.Sheets[^1].Origin, Assert.Single(one.Sheets).Origin);   // në të njëjtin vend si te vizatimi i plotë

        SheetPack? got = null; bool layouts = false; string file = "";
        JsonObject Cad(string name, JsonObject a)
        {
            Assert.Equal("draw_pack", name);
            file = McpProtocol.Str(a, "path")!;
            layouts = McpProtocol.Bool(a, "layouts", false);
            got = SheetPack.Load(file);
            return McpProtocol.Text("U vizatuan 1 fletë");
        }
        var pipe = "vkstudio_" + Guid.NewGuid().ToString("N");
        var dir = Directory.CreateTempSubdirectory("vkpack").FullName;
        Assert.False(CadClient.IsUp(pipe, 50));
        Assert.False(CadClient.Draw(new[] { one }, true, pipe, dir).Ok);          // AutoCAD-i i mbyllur: mesazh, jo gabim
        using var cts = new CancellationTokenSource();
        McpPipe.Serve(pipe, m => McpProtocol.Handle(m, Cad, "9"), null, cts.Token);
        for (int i = 0; i < 50 && !CadClient.IsUp(pipe, 200); i++) Thread.Sleep(50);
        var (ok, text) = CadClient.Draw(new[] { one }, true, pipe, dir);
        Assert.True(ok, text);
        Assert.Equal("U vizatuan 1 fletë", text);
        Assert.True(layouts);
        Assert.Equal(one.Sheets[0].Code, got!.Sheets.Single().Code);
        Assert.Equal(one.Sheets[0].Drawing.Items.Count, got.Sheets[0].Drawing.Items.Count);
        Assert.Empty(Directory.GetFiles(dir));
        cts.Cancel();
        Directory.Delete(dir, true);
    }

    [Fact]
    public void A_refusal_from_autocad_is_reported_as_it_is()
    {
        var pack = Packs(SheetKinds.Columns, Demo.Build(3)).Single();
        var pipe = "vkstudio_" + Guid.NewGuid().ToString("N");
        using var cts = new CancellationTokenSource();
        McpPipe.Serve(pipe, m => McpProtocol.Handle(m, (_, _) => McpProtocol.Text("Nuk ka vizatim të hapur në AutoCAD.", true), "9"), null, cts.Token);
        for (int i = 0; i < 50 && !CadClient.IsUp(pipe, 200); i++) Thread.Sleep(50);
        var (ok, text) = CadClient.Draw(new[] { pack }, false, pipe);
        Assert.False(ok);
        Assert.Contains("Nuk ka vizatim", text);
        cts.Cancel();
    }
}
