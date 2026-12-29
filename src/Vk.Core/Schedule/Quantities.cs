using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Schedule;

/// <summary>Hekuri i një elementi (ose tipi): grupi (Kolonat, Muret …), marka dhe tabela e hekurit si në fletën e tij.</summary>
public sealed record QuantityPart(string Group, string Mark, BarSchedule Sched)
{
    /// <summary>Titulli i tabelës në Excel, kur marka është shkurtim ("S +3.40 P" → "Soleta +3.40 (KATI 1), rrjeta e poshtme").</summary>
    public string Title { get; init; } = "";
    /// <summary>Spiralet: priten nga rrotulla, jo nga shufrat 12 m.</summary>
    public Func<BarRow, bool> Coil { get; init; } = r => r.Shape == "spirale";
}

/// <summary>
/// Hekuri i gjithë projektit nga të njëjtët projektues që ushqejnë fletët (K-K, K-M, K-B, K-S, K-TH, K-SH, K-RA, K-PI, K-ST):
/// burimi i planit të prerjes K-PR dhe i tabelës së sasive.
/// </summary>
public static class Quantities
{
    public const string Columns = "Kolonat", Walls = "Muret", Beams = "Trarët", Slabs = "Soletat", Raft = "Themeli",
                        Stairs = "Shkallët", Ramps = "Rampat", Pools = "Pishina", Joists = "Travetat", Hand = "Me dorë";

    /// <summary>Radha e kolonave në tabelën e sasive (nga themeli lart).</summary>
    public static readonly string[] Order = { Raft, Columns, Walls, Beams, Slabs, Joists, Stairs, Ramps, Pools, Hand };

    /// <param name="asSheets">Rreshtat e soletave si në tabelat e fletëve K-S / K-TH (L=var me mesataren), jo të ndarë sipas gjatësisë për prerje.</param>
    public static List<QuantityPart> All(VkProject p, Urim r, List<string>? log = null, bool asSheets = false)
    {
        PileDesign.Normalize(p);
        r = r.For(p.Info);
        var res = new List<QuantityPart>();
        void Add(string group, string mark, BarSchedule s, string title = "") { if (s.Rows.Any(x => x.Total > 0)) res.Add(new QuantityPart(group, mark, s) { Title = title }); }
        // një element që nuk projektohet nuk e ndal planin e të tjerëve: shkruhet në ditar
        void Try(string what, Action go)
        {
            try { go(); }
            catch (Exception ex) { log?.Add($"KUJDES: sasitë pa {what}: {ex.Message}"); }
        }

        Try("kolonat", () =>
        {
            foreach (var g in Analysis.Columns.Group(Analysis.Columns.Stacks(p, r))) Add(Columns, g.Mark, BarSchedule.For(g));
        });
        if (p.Of(Cat.Wall).Any()) Try("muret", () =>
        {
            var w = Analysis.Walls.Build(p, r, pools: false);
            foreach (var a in w.Assemblies.Where(a => a.Kind != WallKind.Basement)) Add(Walls, a.Mark, WallBook.Number(a.Stacks).Schedule());
            var bas = w.Typical.OrderBy(s => s.Mark, NaturalComparer.Instance).ToList();
            if (bas.Count > 0) Add(Walls, "MB", WallBook.Number(bas).Schedule(), "Muret e bazamentit: " + string.Join(", ", bas.Select(s => s.Mark)));
        });
        if (p.Of(Cat.Beam).Any()) Try("trarët", () =>
        {
            foreach (var g in Analysis.Beams.Group(Analysis.Beams.Lines(p)))
            {
                var s = new BarSchedule();
                foreach (var ps in g.Positions) s.Rows.Add(new BarRow(ps.Nr, ps.Dia, ps.Shape, ps.Role, ps.Length, ps.PerElement, g.Count, ps.Sketch));
                s.Summarize();
                Add(Beams, g.Mark, s);
            }
        });
        Try("soletat dhe themeli", () =>
        {
            var designs = SlabDesign.Run(p, r);
            foreach (var fd in designs)
            {
                SlabSheet.Number(fd, SlabSheet.OwnExtras(fd, r));
                foreach (var layer in new[] { SlabLayer.Bottom, SlabLayer.Top }) Add(fd.Raft ? Raft : Slabs, SlabMark(fd, layer),
                    asSheets ? SheetRows(fd, layer) : Floor(fd, layer), SlabTitle(fd, layer));
            }
            foreach (var pit in PitDesign.Run(p, r, null, designs)) Add(Raft, pit.Mark, PileSheet.Schedule(pit.Bars.Select(b => (b, pit.Same))));
        });
        Try("pilotat", () =>
        {
            var (piles, caps) = PileDesign.Run(p, r);
            foreach (var d in piles) Add(Raft, d.Mark, PileSheet.Schedule(d.Bars.Select(b => (b, d.Same))));
            foreach (var d in caps) Add(Raft, d.Mark, PileSheet.Schedule(d.Bars.Select(b => (b, d.Same))));
        });
        Try("themelet", () =>
        {
            var (pads, strips) = Footings.Run(p, r);
            foreach (var d in pads.Concat(strips)) Add(Raft, d.Mark, PileSheet.Schedule(d.Bars.Select(b => (b, d.Same))));
        });
        Try("shkallët", () =>
        {
            foreach (var c in StairDesign.Run(p, r)) Add(Stairs, c.Mark, PileSheet.Schedule(c.Bars.Select(b => (b, c.Same))));
            foreach (var c in StairCurve.Run(p, r)) Add(Stairs, c.Mark, PileSheet.Schedule(c.Bars.Select(b => (b, c.Same))));
            foreach (var c in StairOther.Run(p, r)) Add(Stairs, c.Mark, PileSheet.Schedule(c.Bars.Select(b => (b, c.Same))));
        });
        Try("rampat", () => { foreach (var c in RampDesign.Run(p, r)) Add(Ramps, c.Mark, PileSheet.Schedule(c.Bars.Select(b => (b, 1)))); });
        Try("pishinat", () => { foreach (var c in PoolDesign.Run(p, r)) Add(Pools, c.Mark, PileSheet.Schedule(c.Bars.Select(b => (b, 1)))); });
        Try("travetat", () => { foreach (var j in JoistDesign.Run(p, r)) Add(Joists, "ST " + j.Name, PileSheet.Schedule(j.Bars.Select(b => (b, j.Same)))); });
        if (p.Manual.Drawn.Count > 0) Add(Hand, "HV", Edit.DrawnBars.Schedule(p.Manual.Drawn, r));
        return res;
    }

    /// <summary>Marka e shkurtër e rrjetës në etiketat e prerjes: "S +3.40 P" (poshtë) ose "S" (sipër); radieri "RAD P/S".</summary>
    static string SlabMark(SlabFloorDesign fd, SlabLayer layer) => (fd.Raft ? "RAD" : "S " + Num.Level(fd.Fl.Z)) + (layer == SlabLayer.Bottom ? " P" : " S");

    static string SlabTitle(SlabFloorDesign fd, SlabLayer layer)
    {
        var lv = fd.Fl.Levels;
        string where = lv.Count > 1 ? $"në kuotat {Num.Level(lv[0].Elev)} ÷ {Num.Level(lv[^1].Elev)} ({lv[0].Name} ÷ {lv[^1].Name}, {lv.Count} kate)" : lv.Count == 1 ? $"në kuotën {Num.Level(fd.Fl.Z)} ({lv[0].Name})" : $"në kuotën {Num.Level(fd.Fl.Z)}";
        return $"{(fd.Raft ? "Radieri" : "Soleta")} {where}: rrjeta e {(layer == SlabLayer.Bottom ? "poshtme" : "sipërme")}";
    }

    /// <summary>Rreshtat pikërisht si në tabelën e fletës (skica, L mesatare te L=var).</summary>
    static BarSchedule SheetRows(SlabFloorDesign fd, SlabLayer layer)
    {
        int el = fd.Fl.Copies;
        var s = SlabDesign.Schedule(fd.Sets.Where(x => x.Layer == layer), el);
        if (layer == SlabLayer.Top && fd.Chair is { } ch) s.Rows.Add(new BarRow(ch.Nr, ch.Dia, "kalorës", BarRole.Long, ch.Length, ch.Count, el, ch.Sketch) { Note = "kalorës" });
        s.Summarize();
        return s;
    }

    /// <summary>
    /// Shufrat e një plani soletash: gjatësitë e vërteta, edhe te pozicionet me gjatësi të ndryshueshme (në tabelën e fletës ato
    /// kanë mesataren, që për prerjen nuk vlen).
    /// </summary>
    static BarSchedule Floor(SlabFloorDesign fd, SlabLayer layer)
    {
        int el = fd.Fl.Copies;
        var s = new BarSchedule();
        foreach (var g in fd.Sets.Where(x => x.Layer == layer).GroupBy(x => x.Nr).OrderBy(g => g.Key))
            foreach (var l in g.SelectMany(x => x.Bars.Select(b => (x.Dia, x.Shape, L: Math.Ceiling(b.Length / 50 - 1e-6) * 50))).GroupBy(b => (b.Dia, b.L, b.Shape)))
                s.Rows.Add(new BarRow(g.Key, l.Key.Dia, l.Key.Shape, BarRole.Long, l.Key.L, l.Count(), el, new()));
        if (layer == SlabLayer.Top && fd.Chair is { } ch) s.Rows.Add(new BarRow(ch.Nr, ch.Dia, "kalorës", BarRole.Long, ch.Length, ch.Count, el, new()));
        s.Summarize();
        return s;
    }

    /// <summary>Copat për prerje: çdo rresht i tabelave, me etiketën "K1-3".</summary>
    public static List<CutPiece> Pieces(IEnumerable<QuantityPart> parts) =>
        parts.SelectMany(q => q.Sched.Rows.Where(x => x.Total > 0).SelectMany(x => x.Lengths is { Count: > 0 } ls
            ? ls.GroupBy(l => l).Select(g => new CutPiece($"{q.Mark}-{x.Nr}", x.Dia, g.Key, g.Count() * x.Elements, q.Coil(x)))
            : new[] { new CutPiece($"{q.Mark}-{x.Nr}", x.Dia, x.LengthMm, x.Total, q.Coil(x)) })).ToList();
}
