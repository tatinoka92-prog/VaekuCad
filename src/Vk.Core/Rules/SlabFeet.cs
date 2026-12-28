using Vk.Core.Drawing;

namespace Vk.Core.Rules;

/// <summary>
/// Kolonat dhe muret që nisen mbi soletë (<see cref="PlanSheet.CutEl.OnSlab"/>, <see cref="PlanSheet.WallRest"/>) si ngarkesa të soletës: momentet dhe prerja
/// që shtojnë në një brez 1 m. Çdo pikë ngarkese N në largësitë a, b nga mbështetjet jep N·a·b/l në gjerësinë bm = b0 + 1.5·a·b/l (konsoli: b0 + 1.5·a);
/// vija e ngarkesës pingul me hekurin mblidhet pa u zvogëluar, ajo paralele shpërndahet në bm.
/// </summary>
public static class SlabFeet
{
    /// <summary>Pikë ngarkese: vendi, N (kN, llogaritëse) dhe gjerësia ku shtypet, me 45° deri në mes të soletës (mm).</summary>
    public readonly record struct Foot(P2 At, double N, double B0, bool Wall = false);
    /// <summary>Pika në drejtimin e hekurit: largësitë nga dy mbështetjet (mm, 0 → pa mbështetje në atë anë), vendi tërthor, N dhe b0.</summary>
    public readonly record struct Spot(double A, double B, bool SA, bool SB, double T, double N, double B0);
    /// <summary>Sa shtohet në 1 m: momenti i hapësirës, momentet te dy mbështetjet (kNm/m) dhe prerja më e madhe (kN/m).</summary>
    public readonly record struct Effect(double Span, double SupA, double SupB, double V);

    /// <summary>N llogaritëse e kolonës mbi soletë (MIDAS, përndryshe zbritja e ngarkesave të planeve) dhe kN/m e murit mbi të.</summary>
    public static (Func<PlanSheet.CutEl, double> Column, Func<PlanSheet.WallRest, double> Line) Loads(VkProject p, PlanSheet.Floor fl, Urim r)
    {
        double Down(string id) => SlabDesign.Early(p, fl, r).GetValueOrDefault(id);
        double Len(string id) => p.Elements.FirstOrDefault(e => e.Id == id) is { } e ? (e.P2.XY - e.P1.XY).Len : 0;
        return (c => c.N > 0 ? c.N : Down(c.Id) is > 1 and var n ? n : 1500, w => Line(w, Down, Len));
    }

    /// <summary>kN/m llogaritëse e murit mbi soletë: pesha e vet (25·t·h) ose, kur mban kate të tjera, N e zbritjes së ngarkesave / gjatësia.</summary>
    public static double Line(PlanSheet.WallRest w, Func<string, double> takedown, Func<string, double> length)
    {
        double own = 1.35 * 25 * w.T / 1000 * w.H / 1000, len = w.Ids.Sum(length) / 1000; if (w.H < Bearing || len <= 0) return own;
        return Math.Max(own, w.Ids.Sum(takedown) / len);
    }
    /// <summary>Muri më i ulët se kaq (mm) është parapet: vetëm pesha e vet.</summary>
    public const double Bearing = 1800;

    /// <summary>Ngarkesat mbi një soletë me trashësi <paramref name="h"/>; kolona ndahet në 5 × 5 pika.</summary>
    public static List<Foot> Of(IEnumerable<PlanSheet.CutEl> cuts, double h, Func<PlanSheet.CutEl, double> column, Func<PlanSheet.WallRest, double> line)
    {
        var res = new List<Foot>();
        foreach (var c in cuts)
            if (c.Rest is { } w)
            {
                double q = line(w); foreach (var run in w.On) { double ds = run.Count > 1 ? (run[1] - run[0]).Len : 100; res.AddRange(run.Select(x => new Foot(x, q * ds / 1000, w.T + h, true))); }
            }
            else if (c.OnSlab && c.Column)
            {
                var bb = Geo.BoundsOf(c.Poly); var pts = new List<P2>();
                for (int i = 0; i < 5; i++) for (int j = 0; j < 5; j++) if (new P2(bb.MinX + bb.W * (i + 0.5) / 5, bb.MinY + bb.H * (j + 0.5) / 5) is var q && Geo.Inside(c.Poly, q)) pts.Add(q);
                if (pts.Count == 0) pts.Add(c.C); double n = column(c); res.AddRange(pts.Select(q => new Foot(q, n / pts.Count, h + Math.Min(bb.W, bb.H) / 5)));
            }
        return res;
    }

    /// <param name="contA">Vazhdim te mbështetja A (B): momenti i saj si te trau i inkastruar, hapësira 0.8 ose 0.65 e asaj të lirë.</param>
    /// <param name="t0">Kufijtë tërthorë të fushës: gjerësia bm nuk del jashtë tyre.</param>
    public static Effect Along(IReadOnlyList<Spot> spots, double h, bool contA, bool contB, double t0, double t1)
    {
        const double g = 100; const int S = 9; int n = Math.Max(1, (int)Math.Ceiling((t1 - t0) / g));
        var ma = new double[n]; var mb = new double[n]; var va = new double[n]; var vb = new double[n];
        void Add(double[] to, double lo, double hi, double q)
        {
            lo = Math.Max(lo, t0); hi = Math.Min(hi, t1);
            for (int i = Math.Max(0, (int)((lo - t0) / g)); i < n && t0 + i * g < hi; i++) { double w = Math.Min(hi, t0 + (i + 1) * g) - Math.Max(lo, t0 + i * g); if (w > 0) to[i] += q * w / Math.Min(g, t1 - t0 - i * g); }
        }
        void Put(double[] to, double t, double width, double value)
        {
            // gjerësia që del jashtë fushës kthehet brenda saj: buza e lirë merr më shumë, vija e plotë mbetet e njëtrajtshme
            double lo = t - width / 2, hi = t + width / 2, q = value / (width / 1000);
            Add(to, lo, hi, q); if (lo < t0) Add(to, t0, 2 * t0 - lo, q); if (hi > t1) Add(to, 2 * t1 - hi, t1, q);
        }
        var row = new double[S][]; for (int k = 0; k < S; k++) row[k] = new double[n];
        foreach (var s in spots)
        {
            if (s.SA && s.SB)
            {
                double l = (s.A + s.B + h) / 1000, a = (s.A + h / 2) / 1000, b = l - a, bm = s.B0 + 1500 * a * b / l; if (l < 0.1) continue;
                for (int k = 0; k < S; k++) { double x = l * (k + 1) / (S + 1); Put(row[k], s.T, bm, s.N * (x <= a ? b * x : a * (l - x)) / l); }
                if (contA) Put(ma, s.T, bm, contB ? s.N * a * b * b / (l * l) : s.N * a * b * (l + b) / (2 * l * l));
                if (contB) Put(mb, s.T, bm, contA ? s.N * a * a * b / (l * l) : s.N * a * b * (l + a) / (2 * l * l));
                Put(va, s.T, s.B0 + s.A, s.N * b / l); Put(vb, s.T, s.B0 + s.B, s.N * a / l);
            }
            else if (s.SA || s.SB)
            {
                double a = s.SA ? s.A : s.B; Put(s.SA ? ma : mb, s.T, s.B0 + 1.5 * a, s.N * (a + h / 2) / 1000); Put(s.SA ? va : vb, s.T, s.B0 + a, s.N);
            }
        }
        double kc = contA && contB ? 0.65 : contA || contB ? 0.8 : 1;
        return new(kc * row.Max(x => x.Max()), ma.Max(), mb.Max(), Math.Max(va.Max(), vb.Max()));
    }
}
