using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>
/// Brezat bosh në plan: buza e një solete që nuk prek asnjë element (tra, mur, kolonë, soletë), ndërsa përballë saj, brenda
/// 12÷60 cm, fillon elementi tjetër. Zakonisht në model mungon trau midis dy paneleve, dhe soleta mbetet pa mbështetje.
/// Buzët e lira (përballë bosh) dhe fugat nën 12 cm nuk janë gabim.
/// </summary>
public static class PlanGaps
{
    const double Min = 120, Max = 600, Step = 200, MinRun = 1000;

    /// <summary>Brezi bosh: nga A te B përgjatë buzës së soletës, gjerësia, kuota dhe soleta.</summary>
    public sealed record Gap(Element Slab, P2 A, P2 B, double Width, double Z)
    {
        public double Length => (B - A).Len;
        public P2 Mid => (A + B) * 0.5;
    }

    sealed record Foot(string Id, List<P2> Poly, Box Bb);

    public static List<Gap> Find(VkProject p)
    {
        var res = new List<Gap>();
        var slabs = p.Of(Cat.Slab).Where(e => e.Outline.Count >= 3 && PlanSheet.KindOf(e) is not (SlabKind.Ramp or SlabKind.Pit or SlabKind.Pool)).ToList();
        foreach (var lv in slabs.GroupBy(e => Math.Round(e.Outline.Max(q => q.Z) / 100)))
        {
            double z = lv.Max(e => e.Outline.Max(q => q.Z));
            var feet = Feet(p, z);
            foreach (var s in lv)
            {
                var o = Geo.Clean(s.Outline.Select(q => q.XY).ToList());
                if (o.Count < 3) continue;
                double sg = Geo.Area(o) >= 0 ? 1 : -1;      // normalja nga jashtë
                for (int i = 0; i < o.Count; i++)
                {
                    var a = o[i]; var b = o[(i + 1) % o.Count]; double len = (b - a).Len;
                    if (len < MinRun) continue;
                    var u = (b - a) * (1 / len); var n = new P2(u.Y, -u.X) * sg;
                    var bb = Box.Empty; foreach (var q in new[] { a, b, a + n * Max, b + n * Max }) bb.Add(q);
                    var near = feet.Where(f => f.Id != s.Id && f.Bb.MinX <= bb.MaxX && f.Bb.MaxX >= bb.MinX && f.Bb.MinY <= bb.MaxY && f.Bb.MaxY >= bb.MinY).ToList();
                    if (near.Count == 0) continue;
                    // gjerësia bosh përpara buzës në çdo pikë (0 = e mbështetur ose e lirë)
                    double At(double t)
                    {
                        for (double d = 30; d <= Max + 1; d += 30)
                            if (near.Any(f => Geo.Inside(f.Poly, a + u * t + n * d))) return d <= Min ? 0 : d;
                        return 0;
                    }
                    int k = Math.Max(1, (int)(len / Step)); double run = -1, wd = 0;
                    for (int j = 0; j <= k + 1; j++)
                    {
                        double t = (j + 0.5) * len / (k + 1), w = j <= k ? At(t) : 0;
                        if (w > 0) { if (run < 0) { run = t; wd = w; } wd = Math.Min(wd, w); continue; }
                        double end = j <= k ? t - len / (k + 1) : len - 0.5 * len / (k + 1);
                        if (run >= 0 && end - run >= MinRun - Step) Add(new Gap(s, a + u * run, a + u * end, wd, z));
                        run = -1;
                    }
                }
            }
        }
        return res;

        // i njëjti brez shihet nga të dyja soletat: mbahet më i gjati
        void Add(Gap g)
        {
            int i = res.FindIndex(x => Math.Abs(x.Z - g.Z) < 100 && (x.Mid - g.Mid).Len < Max + Math.Abs(x.Length - g.Length) / 2 + 50
                                       && Math.Abs((x.B - x.A).Cross(g.B - g.A)) < 0.05 * x.Length * g.Length);
            if (i < 0) res.Add(g); else if (g.Length > res[i].Length) res[i] = g;
        }
    }

    /// <summary>Gjurmët në plan të elementeve që mund ta mbështesin ose ta mbushin brezin në këtë kuotë.</summary>
    static List<Foot> Feet(VkProject p, double z)
    {
        var res = new List<Foot>();
        void Put(Element e, List<P2> o) { if (o.Count >= 3) res.Add(new Foot(e.Id, o, Geo.BoundsOf(o))); }
        static List<P2> Strip(P2 a, P2 b, double w, double ext)
        {
            double l = (b - a).Len; if (l < 1) return new();
            var u = (b - a) * (1 / l); var n = u.Perp * (w / 2); a -= u * ext; b += u * ext;
            return new() { a - n, b - n, b + n, a + n };
        }
        foreach (var e in p.Elements)
            switch (e.Cat)
            {
                case Cat.Slab or Cat.Foundation when e.Outline.Count >= 3 && Math.Abs(e.Outline.Max(q => q.Z) - z) <= 700:
                    Put(e, e.Outline.Select(q => q.XY).ToList()); break;
                case Cat.Stair when e.Outline.Count >= 3: Put(e, e.Outline.Select(q => q.XY).ToList()); break;
                case Cat.Beam when Math.Min(e.P1.Z, e.P2.Z) - e.H - 50 <= z && Math.Max(e.P1.Z, e.P2.Z) + 700 >= z:
                    Put(e, Strip(e.P1.XY, e.P2.XY, e.B, 0)); break;
                case Cat.Wall when Math.Min(e.P1.Z, e.P2.Z) - 300 <= z && Math.Min(e.P1.Z, e.P2.Z) + e.H + 300 >= z:
                    Put(e, CurveAxis.Of(e) is { } ax ? ax.Band(0, ax.Len, -e.B / 2, e.B / 2) : Strip(e.P1.XY, e.P2.XY, e.B, e.B / 2)); break;
                case Cat.Column when Math.Min(e.P1.Z, e.P2.Z) - 300 <= z && Math.Max(e.P1.Z, e.P2.Z) + 300 >= z:
                    double h = Math.Max(e.B, e.H) / 2; var c = e.P1.XY;
                    Put(e, new() { c + new P2(-h, -h), c + new P2(h, -h), c + new P2(h, h), c + new P2(-h, h) }); break;
            }
        return res;
    }

    /// <summary>Paralajmërimet për listën e mesazheve, një për çdo brez (kuota, vendi, gjerësia, gjatësia).</summary>
    public static List<string> Warnings(VkProject p) => Find(p).GroupBy(g => (Math.Round(g.Mid.X / 100), Math.Round(g.Mid.Y / 100), Math.Round(g.Width / 10)))
        .Select(g =>
        {
            var f = g.OrderBy(x => x.Z).First(); var zs = g.Select(x => Num.Level(x.Z)).Distinct().ToList();
            return $"KUJDES: panel i hapur te {GridRef.Label(p, f.Mid, 1e9)} ({(zs.Count == 1 ? "kuota " : "kuotat ")}{string.Join(", ", zs)}): " +
                   $"{Num.Cm(f.Width)} cm pa asnjë element në {Num.F(f.Length / 1000, "0.00")} m përgjatë soletës {(f.Slab.Mark.Length > 0 ? f.Slab.Mark : f.Slab.Type)} – mungon një tra ose mbështetje.";
        }).ToList();
}
