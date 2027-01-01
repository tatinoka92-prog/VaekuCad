using Vk.Core.Drawing;

namespace Vk.Core.Analysis;

/// <summary>
/// Trarët që mbeten pa mbështetje: linja pa asnjë kolonë, mur a tra poshtë, skaji i lirë i gjatë (konsol mbi 2.5 m a mbi 6 herë
/// lartësinë) dhe copa e shkurtër që del jashtë mbështetjes së fundit pa mbajtur gjë. Zakonisht në model trau ka mbetur i shkurtër ose
/// mungon elementi që e mban; konsola e vërtetë mbetet siç është, vetëm konfirmohet.
/// </summary>
public static class BeamEnds
{
    public enum Kind { None, Free, Stub, Short }

    /// <summary>Skaji i lirë: trau i modelit, marka e linjës, niveli, kuota, vendi në plan dhe sa del nga faqja e fundit (te trau pa asnjë mbështetje: gjatësia; mm).</summary>
    public sealed record End(Element El, string Mark, string Level, double Z, Kind Kind, P2 At, double Out);

    const double Long = 2500, Ratio = 6, Stub = 600, MinStub = 150;
    /// <summary>Drita më e vogël e një trau (mm): nën këtë copa midis dy mbështetjeve nuk armohet si tra.</summary>
    public const double MinClear = 300;

    public static List<End> Find(VkProject p)
    {
        var res = new List<End>(); var slabs = p.Of(Cat.Slab).Where(e => e.Outline.Count >= 3).ToList();
        var lines = Beams.Lines(p);
        foreach (var ln in lines.Where(l => !Beams.IsGround(l) && !l.Upside && l.Elements.Count > 0))
        {
            if (ln.Supports.All(s => s.Kind is SupportKind.None or SupportKind.Knee)) { res.Add(new(ln.Elements[0], ln.Mark, ln.Level, ln.Z, Kind.None, ln.A + ln.U * ((ln.S0 + ln.S1) / 2), ln.S1 - ln.S0)); continue; }
            foreach (var s in ln.Spans.Where(s => s.Cantilever))
            {
                bool left = s.Left is null; double o = s.Face1 - s.Face0; var at = ln.A + ln.U * (left ? s.S0 : s.S1);
                if (o > Math.Min(Long, Ratio * s.H)) Put(Kind.Free);
                // copa e shkurtër: asnjë tra, kolonë a soletë përtej saj nuk mbahet prej saj
                else if (o is > MinStub and < Stub && !ln.Carried.Any(c => c.S > s.S0 - 1 && c.S < s.S1 + 1) && !Holds(ln, s, slabs)) Put(Kind.Stub);
                void Put(Kind k) => res.Add(new(s.El, ln.Mark, ln.Level, ln.Z, k, at, o));
            }
        }
        // trarët që nuk hynë në asnjë linjë: pa hapësirë, domethënë pa asnjë mbështetje (përveç atyre brenda një muri a kolone)
        var seen = lines.SelectMany(l => l.Elements).Select(e => e.Id).ToHashSet();
        foreach (var e in p.Of(Cat.Beam).Where(e => !seen.Contains(e.Id) && (e.P2.XY - e.P1.XY).Len > 300))
        {
            var a = e.P1.XY; var b = e.P2.XY; double z = Math.Max(e.P1.Z, e.P2.Z);
            if (new[] { 0.1, 0.5, 0.9 }.All(t => InSolid(p, a + (b - a) * t, z - e.H / 2))) continue;
            if (Clear(p, e) is < MinClear and { } c) { res.Add(new(e, e.Mark, p.Levels.Count > 0 ? p.Levels.MinBy(l => Math.Abs(l.Elev - z))!.Name : Num.Level(z), z, Kind.Short, (a + b) / 2, c)); continue; }
            res.Add(new(e, e.Mark, p.Levels.Count > 0 ? p.Levels.MinBy(l => Math.Abs(l.Elev - z))!.Name : Num.Level(z), z, Kind.None, (a + b) / 2, (b - a).Len));
        }
        return res;
    }

    /// <summary>Drita e traut jashtë kolonave, mureve dhe trarëve ku mbërrin; null kur njëri skaj nuk mbahet nga asgjë.</summary>
    internal static double? Clear(VkProject p, Element e)
    {
        var on = On(p, e, 0); return on.Count > 0 && on[0] && on[^1] ? (e.P2.XY - e.P1.XY).Len * on.Count(x => !x) / on.Count : null;
    }

    /// <summary>Gjatësia e traut jashtë kolonave, mureve dhe trarëve, edhe kur njëri skaj është i lirë.</summary>
    internal static double? Out(VkProject p, Element e) => On(p, e, 0) is { Count: > 0 } on ? (e.P2.XY - e.P1.XY).Len * on.Count(x => !x) / on.Count : null;

    /// <summary>Trau nuk prek asnjë kolonë, mur ose tra (me 5 cm tolerancë).</summary>
    internal static bool Loose(VkProject p, Element e) => On(p, e, 50) is { Count: > 0 } on && !on.Contains(true);

    /// <summary>Përgjatë traut: ku ndodhet brenda një kolone, muri a trau tjetër.</summary>
    static List<bool> On(VkProject p, Element e, double tol)
    {
        P2 a = e.P1.XY, b = e.P2.XY; double len = (b - a).Len, z = Math.Max(e.P1.Z, e.P2.Z); if (len < 1) return new();
        var u = (b - a).Unit; const int N = 80;
        var near = p.Of(Cat.Beam).Where(o => o != e && Math.Abs(Math.Max(o.P1.Z, o.P2.Z) - z) < 300 && (o.P2.XY - o.P1.XY).Len > 1 && Math.Abs((o.P2.XY - o.P1.XY).Unit.Dot(u)) < 0.9).ToList();
        bool Held(P2 q) => near.Any(o => Geo.DistToSeg(q, o.P1.XY, o.P2.XY) <= o.B / 2 + tol) || p.Elements.Any(o => o.Cat == Cat.Wall
            ? o.P1.Z - 300 <= z && z <= o.P1.Z + o.H + 300 && Geo.DistToSeg(q, o.P1.XY, o.P2.XY) <= o.B / 2 + tol
            : o.Cat == Cat.Column && Math.Min(o.P1.Z, o.P2.Z) - 300 <= z && z <= Math.Max(o.P1.Z, o.P2.Z) + 300 && (o.P1.XY - q).Len <= Math.Min(o.B, o.H > 0 ? o.H : o.B) / 2 + tol);
        return Enumerable.Range(0, N).Select(i => Held(a + (b - a) * ((i + 0.5) / N))).ToList();
    }

    static bool InSolid(VkProject p, P2 q, double z) => p.Elements.Any(e => e.Cat is Cat.Wall or Cat.Column && (e.Cat == Cat.Wall
        ? e.P1.Z - 300 <= z && z <= e.P1.Z + e.H + 300 && Geo.DistToSeg(q, e.P1.XY, e.P2.XY) <= e.B / 2 + 50
        : Math.Min(e.P1.Z, e.P2.Z) - 300 <= z && z <= Math.Max(e.P1.Z, e.P2.Z) + 300 && (e.P1.XY - q).Len <= Math.Max(e.B, e.H) / 2 + 50));

    /// <summary>Në mes të copës, në të paktën njërën anë, ka soletë në kuotën e saj: ajo mban buzën e soletës.</summary>
    static bool Holds(BeamLine ln, BeamSpan s, List<Element> slabs)
    {
        var m = ln.A + ln.U * ((s.Face0 + s.Face1) / 2); double z = ln.Z;
        return new[] { 1, -1 }.Any(d => slabs.Any(e => Math.Abs(e.Outline.Max(q => q.Z) - z) < 700 && Geo.Inside(e.Outline.Select(q => q.XY).ToList(), m + ln.V * (d * (s.B / 2 + 200)))));
    }

    /// <summary>Mesazhet, një për çdo vend në plan: katet me të njëjtin tra bashkohen.</summary>
    public static List<string> Warnings(VkProject p) => Find(p).GroupBy(e => (e.Kind, Math.Round(e.At.X / 200), Math.Round(e.At.Y / 200), Math.Round(e.Out / 100))).Select(g =>
    {
        var e = g.OrderBy(x => x.Z).First(); var zs = g.Select(x => x.Level).Distinct().ToList();
        string name = $"trau {(e.Mark.Length > 0 ? e.Mark + " " : "")}{Num.Cm(e.El.B)}x{Num.Cm(e.El.H)} te {GridRef.Label(p, e.At, 1e9)} ({string.Join(", ", zs)})";
        return Pipeline.Warn + e.Kind switch
        {
            Kind.None => $"{name}: tra pa mbështetje – asnjë kolonë, mur ose tra nuk e mban në {Num.F(e.Out / 1000, "0.00")} m.",
            Kind.Short => $"{name}: drita midis mbështetjeve është vetëm {Num.F(e.Out / 10, "0")} cm, nuk armohet si tra. Fshije, ose zgjate murin a kolonën deri te trau tjetër.",
            Kind.Free => $"{name}: skaji mbetet {Num.F(e.Out / 1000, "0.00")} m pa mbështetje. Kur nuk është konsol, zgjate deri te elementi që e mban ose shto kolonë a tra.",
            _ => $"{name}: del {Num.Cm(e.Out)} cm jashtë mbështetjes së fundit dhe nuk mban gjë. Shkurtoje deri te mbështetja.",
        };
    }).ToList();
}
