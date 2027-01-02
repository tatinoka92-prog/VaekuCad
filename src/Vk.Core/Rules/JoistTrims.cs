using Vk.Core.Drawing;

namespace Vk.Core.Rules;

/// <summary>Hapjet e vogla (kanalet) te travetat në një drejtim: brinjët tërthore në buzë të hapjes dhe brinjët e dyfishta anash saj.</summary>
public static partial class JoistDesign
{
    public const string HeadRib = "e brinjës tërthore te hapja";

    /// <summary>
    /// Sa më e ngarkuar se brinja përfaqësuese është brinja më e rëndë rreth hapjeve (≥ 1): ajo e prerë (drita e saj më e shkurtër, por me një skaj
    /// te brinja tërthore) dhe ato anash, që mbajnë bashkë edhe brinjët e prera (ngarkesa pikë te brinja tërthore, tra i thjeshtë).
    /// </summary>
    static double TrimMore(JoistPanel pn, JoistDir dr, double q)
    {
        if (pn.Trims.Count == 0 || dr.Zone || dr.Tip >= 0 || pn.Lines.Count == 0 || q <= 0) return 1;
        var ls = pn.Lines[Math.Max(0, pn.Dirs.IndexOf(dr))]; var n = dr.W.Perp; double more = 1, own = 1.35 * 25 * pn.Bw * pn.Hb / 1e6;
        int cont = Enumerable.Range(0, 2).Count(k => dr.Ends[k] == JoistEnd.Cont && !dr.NbTip[k]);
        foreach (var l in ls.Where(l => l.Cut)) more = Math.Max(more, Math.Pow((l.Ln + pn.H) / dr.L, 2) * SpanK(cont) / SpanK(l.Ends.Count(e => e == JoistEnd.Cont)));
        foreach (var g in pn.Trims.SelectMany(t => t.Twins).GroupBy(t => Math.Round(t.Rib)))
        {
            if (ls.FirstOrDefault(l => !l.Twin && !l.Cut && Math.Abs(l.A.Dot(n) - g.Key) < 5) is not { } rib) continue;
            int twins = g.Select(t => Math.Round(t.Twin)).Distinct().Count(); double len = rib.Ln / 1000, w = q + twins * own;
            var loads = pn.Heads.SelectMany(h => Enumerable.Range(0, 2).Where(k => h.Side2[k] is { } s && Math.Abs(s - g.Key) < 5).Select(k => (X: Math.Abs(h.Mid - rib.A.Dot(h.U)) / 1000, P: React(pn, h, q)[k]))).ToList();
            double v0 = w * len / 2 + loads.Sum(x => x.P * (len - x.X) / len), v1 = w * len + loads.Sum(x => x.P) - v0;
            double m = Enumerable.Range(1, 39).Select(i => len * i / 40).Concat(loads.Select(x => x.X)).Max(x => v0 * x - w * x * x / 2 - loads.Where(o => o.X < x).Sum(o => o.P * (x - o.X)));
            double one = dr.Ln / 1000; more = Math.Max(more, Math.Max(m / (q * one * one / 8), Math.Max(v0, v1) / (q * one / 2)) / (1 + twins));
        }
        return more;
    }

    /// <summary>Ngarkesa e brinjës tërthore (kN/m: pesha e saj dhe shtresa mbi të).</summary>
    static double HeadLoad(JoistPanel pn, JoistHead h) => pn.PEd * h.Wd / 1000 + 1.35 * 25 * h.Wd * pn.Hb / 1e6;

    /// <summary>Reaksionet e brinjës tërthore te dy mbështetjet (kN): gjysma e çdo brinje të prerë (q në kN/m për brinjë) dhe ngarkesa e vet.</summary>
    static double[] React(JoistPanel pn, JoistHead h, double q)
    {
        double w = HeadLoad(pn, h) * h.Ln / 2000, b = h.Cut.Sum(c => q * c.Ln / 2000 * (c.V - h.A) / h.Ln), all = h.Cut.Sum(c => q * c.Ln / 2000);
        return new[] { all - b + w, b + w };
    }

    /// <summary>Brinja tërthore: tra i thjeshtë mes brinjëve të dyfishta; 2 shufra poshtë, 2Ø12 sipër, stafa të mbyllura (EC2 6.1, 6.2.3 me cotθ = 1).</summary>
    static void Heads(VkProject p, Urim r, JoistPanel pn, JoistDir dr, double q)
    {
        foreach (var h in pn.Heads)
        {
            var v = React(pn, h, q); double w = HeadLoad(pn, h), l = h.Ln / 1000; h.V = v.Max();
            h.M = Enumerable.Range(1, 19).Select(i => l * i / 20).Concat(h.Cut.Select(c => (c.V - h.A) / 1000)).Max(x => v[0] * x - w * x * x / 2 - h.Cut.Where(c => (c.V - h.A) / 1000 < x).Sum(c => q * c.Ln / 2000 * (x - (c.V - h.A) / 1000)));
            h.StDia = dr.StDia > 0 ? dr.StDia : 8;
            for (int it = 0; it < 2; it++)
            {
                double d = pn.H - p.Info.CoverSlab - h.StDia - h.Dia / 2.0; h.As = Math.Max(h.M * 1e6 / (0.9 * d * r.Fyd), Math.Max(0.26 * Eurocode.Fctm(r.Fck) / r.Fyk, 0.0013) * h.Wd * d);
                h.Dia = CastDias.Where(x => x >= 12).FirstOrDefault(x => 2 * Urim.Area(x) >= h.As - 1e-6, CastDias[^1]);
                double z = 0.9 * d, max = h.Wd * z * 0.6 * (1 - r.Fck / 250) * (r.Fck / 1.5) / 2 / 1000; double Vs(double s) => Math.Min(max, 2 * Urim.Area(h.StDia) / s * z * r.Fyd / 1000);
                var steps = CastSteps.Where(s => s <= Math.Min(0.75 * d, r.JoistStirrupSpacing)).DefaultIfEmpty(CastSteps[^1]).ToList();
                h.StS = steps.FirstOrDefault(s => Vs(s) >= h.V, steps[^1]); h.VRd = Vs(h.StS);
            }
        }
    }

    /// <summary>Shufra e brinjës tërthore nga faqja e mbështetjes së parë: me këmbë në të dy skajet (lart ato poshtë, poshtë ato sipër).</summary>
    internal static List<P2> HeadBar(JoistPanel pn, JoistHead h, double c = 25)
    {
        double leg = pn.H - 2 * c - 10, a = 30 - Math.Min(h.T[0], 250), b = h.Ln + Math.Min(h.T[1], 250) - 30;
        return new() { new(a, leg), new(a, 0), new(b, 0), new(b, leg) };
    }
    internal static int HeadStirrups(JoistHead h) => (int)Math.Floor((h.Ln - 100) / h.StS) + 1;
    /// <summary>Stafa e brinjës tërthore: e njëjta si te brinja shpërndarëse kur kati e ka atë.</summary>
    internal static string HeadStirrup(JoistFloor jf, JoistHead h) => jf.Panels.Any(x => !x.R.JoistPrecast && Math.Abs(x.R.JoistDistWidth - h.Wd) < 1 && x.Dirs.Any(d => d.DistRibs > 0 && d.StDia == h.StDia)) ? Dist : HeadRib;
    static string HeadKey(int dia, double len, string side) => $"te hapja|{dia}|{len:0}|{side}";
    static double HeadLen(JoistPanel pn, JoistHead h) => Num.Up(PathLen(HeadBar(pn, h)), 50);
    /// <summary>Numrat e shufrave poshtë dhe sipër të brinjës tërthore në tabelë.</summary>
    internal static (int Bot, int Top) HeadNr(JoistFloor jf, JoistPanel pn, JoistHead h)
    {
        int Nr(int d, string s) => jf.Bars.FirstOrDefault(b => b.Key == HeadKey(d, HeadLen(pn, h), s))?.Nr ?? 0;
        return h.Dia == 12 ? (Nr(12, ""), Nr(12, "")) : (Nr(h.Dia, "poshtë"), Nr(12, "sipër"));
    }
}
