using Vk.Core;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;

namespace Vk.Preview;

/// <summary>Provë e redaktorit live: hap paletën për çdo lloj elementi, bën ndryshime me dorë dhe ruan pamjet SVG.</summary>
public static class EditorDemo
{
    public static int Run(string outDir)
    {
        var r = Urim.Default;
        var log = new List<string>();
        void Save(EditView v, string name)
        {
            var (d, h) = PanelMock.Build(v);
            File.WriteAllText(Path.Combine(outDir, name + ".svg"), Svg.Render(d, PanelMock.W, h));
            Console.WriteLine($"{name}: {v.Title} – {v.Verdict} ({v.Checks.Count(c => c.Ok)}/{v.Checks.Count})");
        }

        // kolona: automatiku, pastaj 5x5Ø22 + Ø10/10/15
        var pc = Demo.Build(4);
        Pipeline.Detail(pc, r, log);
        var col = pc.Of(Cat.Column).First(c => c.Rebar.Count > 0);
        var s = RebarEditor.Open(pc, r, $"kolonë:{col.Id}")!;
        Save(s.View, "1_kolona_auto");
        s.Update(new Dictionary<string, string> { ["gjatësor"] = "5x5Ø22", ["stafat"] = "Ø10/10/15" });
        Save(s.View, "2_kolona_me_dore");
        s.Update(new Dictionary<string, string> { ["gjatësor"] = "2x2Ø14" });
        Save(s.View, "3_kolona_pak_hekur");

        // trau: stafat e rralla nuk kalojnë
        var pb = Demo.Beams();
        Pipeline.Detail(pb, r, log);
        var ln = Vk.Core.Analysis.Beams.Lines(pb).First(l => l.Axis == "A" && l.Level == "KATI 1");
        s = RebarEditor.Open(pb, r, $"tra:{ln.Spans[1].El.Id}")!;
        Save(s.View, "4_trau_auto");
        s.Update(new Dictionary<string, string> { ["stafat"] = "Ø8/30/40", ["poshtë 1"] = "2", ["poshtë Ø"] = "Ø14" });
        Save(s.View, "5_trau_nuk_kalon");
        // hekur i vizatuar me dorë (VKHEKURVIZ): shtesë L mbi mbështetje, 1:50 → njihet në panel
        pb.Manual.Drawn.Add(new Vk.Core.Rules.DrawnBar
        {
            Id = "d1", Ref = $"tra:{ln.Spans[1].El.Id}", Sheet = "K-B-01", Dia = 16, Count = 2, Nr = 101, Scale = 50,
            Note = "shtesë sipër te aksi 2", Pts = new List<P2> { new(0, -350), new(0, 0), new(2800, 0) },
        });
        pb.Manual.Drawn.Add(new Vk.Core.Rules.DrawnBar
        {
            Id = "d2", Ref = $"tra:{ln.Spans[1].El.Id}", Sheet = "K-B-01", Dia = 10, Count = 6, Spacing = 100, Nr = 102, Scale = 10, Closed = true,
            Note = "stafë shtesë te vrima", Pts = new List<P2> { new(0, 0), new(240, 0), new(240, 440), new(0, 440) },
        });
        s = RebarEditor.Open(pb, r, $"tra:{ln.Spans[1].El.Id}")!;
        Save(s.View, "9_trau_hekur_me_dore");
        {
            // tabela e hekurave me dorë të fletës (si në AutoCAD)
            var sch = Vk.Core.Edit.DrawnBars.Schedule(pb.Manual.Drawn, r);
            var t = Vk.Core.Drawing.Blocks.BarTable(sch, "HEKURAT E VIZATUAR ME DORË", "copë");
            var sm = Vk.Core.Drawing.Blocks.SummaryTable(sch);
            var d = new Vk.Core.Drawing.Drawing("tabela");
            var bt = t.Extents; var bs = sm.Extents;
            d.Add(t, new P2(5 - bt.MinX, 5 + Math.Max(bt.H, bs.H) - bt.MaxY));
            d.Add(sm, new P2(5 + bt.W + 8 - bs.MinX, 5 + Math.Max(bt.H, bs.H) - bs.MaxY));
            File.WriteAllText(Path.Combine(outDir, "10_tabela_me_dore.svg"), Svg.Render(d, bt.W + bs.W + 18, Math.Max(bt.H, bs.H) + 10));
            Console.WriteLine($"10_tabela_me_dore: {sch.Rows.Count} rreshta, {sch.TotalWeight:0.0} kg");
        }

        // muri
        var pw = Demo.Walls(4);
        Pipeline.Detail(pw, r, log);
        var st = Vk.Core.Analysis.Walls.Build(pw, r.For(pw.Info)).Stacks.First(x => x.Kind != Vk.Core.Analysis.WallKind.Basement && x.Storeys[0].U1 - x.Storeys[0].U0 > 2000);
        s = RebarEditor.Open(pw, r, $"mur:{st.Storeys[0].El.Id}")!;
        s.Update(new Dictionary<string, string> { ["vertikale"] = "Ø14/15" });
        Save(s.View, "6_muri_me_dore");

        // soleta
        var ps = Demo.Plans();
        Pipeline.Detail(ps, r, log);
        var slab = ps.Of(Cat.Slab).First(e => Vk.Core.Drawing.PlanSheet.KindOf(e) == Vk.Core.Drawing.SlabKind.Solid && e.B >= 180);
        s = RebarEditor.Open(ps, r, $"soletë:{slab.Id}")!;
        s.Update(new Dictionary<string, string> { ["poshtë X"] = "Ø12/15" });
        Save(s.View, "7_soleta_me_dore");

        // themeli
        var pf = Demo.Footings();
        Pipeline.Detail(pf, r, log);
        var (pads, _) = Footings.Run(pf, r.For(pf.Info));
        s = RebarEditor.Open(pf, r, $"themel:{pads.First(x => x.Columns.Count == 1 && x.Kind == "i veçuar").Ids[0]}")!;
        Save(s.View, "8_themeli_auto");
        return 0;
    }
}
