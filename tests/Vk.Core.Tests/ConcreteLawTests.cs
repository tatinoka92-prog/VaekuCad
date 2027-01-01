using Xunit;
using Vk.Core.Rules;

namespace Vk.Core.Tests;

/// <summary>Betoni i shtypur me diagramën parabolë–drejtkëndësh, i krahasuar me një integrim të pavarur me fije të vogla (EC2 3.1.7(1), fig. 6.1).</summary>
public class ConcreteLawTests
{
    static P2[] Box(double b, double h) => new P2[] { new(-b / 2, -h / 2), new(b / 2, -h / 2), new(b / 2, h / 2), new(-b / 2, h / 2) };
    static readonly P2[] Ell = { new(0, 0), new(800, 0), new(800, 300), new(300, 300), new(300, 900), new(0, 900) };

    static Urim Rules(string cc) { var p = new VkProject(); p.Info.Materials(cc, null); return Urim.Default.Copy().For(p.Info); }

    [Fact]
    public void ARectangleGivesTheTextbookNumbers()
    {
        var law = ConcreteLaw.Of(30, 20); double n = 0, mx = 0, my = 0, b = 300, h = 600; law.Add(Box(b, h), new(0, 1), -h / 2, law.Curvature(h, h), ref n, ref mx, ref my);
        Assert.Equal(17.0 / 21 * 20 * b * h / 1000, n / 1000, 3); Assert.Equal(0, mx / 1e6, 6); Assert.Equal(h / 2 - 99.0 / 238 * h, my / n, 3);
        // e gjithë prerja me εc2: fcd kudo, pa moment
        (n, mx, my) = (0, 0, 0); law.Add(Box(b, h), new P2(1, 2).Unit, h / 2 - 1000 * h, law.Curvature(1000 * h, h), ref n, ref mx, ref my); Assert.Equal(20 * b * h / 1000, n / 1000, 1); Assert.Equal(0, mx / 1e6, 1);
        // vrima, me kahun e kundërt, zbritet
        double n2 = 0, x2 = 0, y2 = 0; law.Add(Box(b, h), new(0, 1), 0, 1e-5, ref n2, ref x2, ref y2); law.Add(Box(b, h).Reverse().ToArray(), new(0, 1), 0, 1e-5, ref n2, ref x2, ref y2); Assert.Equal(0, n2, 3);
    }

    /// <summary>Fije 5 × 5 mm: N dhe M (rreth qendrës c) për aksin neutral në thellësinë x.</summary>
    static (double N, double M) Fibres(P2[] poly, List<(P2 At, double Dia)> bars, P2 u, double x, P2 c, double fcd, double fyd)
    {
        double top = poly.Max(q => q.Dot(u)), h = top - poly.Min(q => q.Dot(u)), k = x <= h ? 0.0035 / x : 0.002 / (x - 3 * h / 7), x0 = poly.Min(q => q.X), x1 = poly.Max(q => q.X), y0 = poly.Min(q => q.Y), y1 = poly.Max(q => q.Y), n = 0, m = 0; const double G = 5; double da = G * G;
        double Sc(double e) => e <= 0 ? 0 : e >= 0.002 ? fcd : fcd * (1 - Math.Pow(1 - e / 0.002, 2));
        for (double a = x0 + G / 2; a < x1; a += G) for (double b = y0 + G / 2; b < y1; b += G) { var q = new P2(a, b); if (!Geo.Inside(poly, q)) continue; double f = Sc(k * (q.Dot(u) - top + x)) * da; n += f; m += f * (q - c).Dot(u); }
        foreach (var w in bars) { double e = k * (w.At.Dot(u) - top + x), f = (Math.Clamp(200000 * e, -fyd, fyd) - Sc(e)) * Math.PI * w.Dia * w.Dia / 4; n += f; m += f * (w.At - c).Dot(u); }
        return (n / 1000, m / 1e6);
    }

    [Theory]
    [InlineData(false, 0), InlineData(false, 35), InlineData(false, 60), InlineData(true, 10), InlineData(true, 50), InlineData(true, 225)]
    public void TheColumnHoldsWhatTheFibresHold(bool ell, double angle)
    {
        var r = Rules("C40/50"); var poly = ell ? Ell : Box(600, 1000); var s = ell ? Section.FromOutline(Ell) : Section.Rect(600, 1000); var u = new P2(Math.Cos(angle * Math.PI / 180), Math.Sin(angle * Math.PI / 180));
        var bars = (ell ? new P2[] { new(50, 50), new(400, 50), new(750, 50), new(750, 250), new(400, 250), new(250, 400), new(250, 850), new(50, 850), new(50, 450) } : new P2[] { new(-250, -450), new(0, -450), new(250, -450), new(250, 0), new(250, 450), new(0, 450), new(-250, 450), new(-250, 0) }).Select(q => (q, 20.0)).ToList();
        foreach (double x in new[] { 200.0, 450, 800, 1300 })
        {
            var (n, m) = Fibres(poly, bars, u, x, s.Center, r.Fcd, r.Fyd); if (m < 1) continue; Assert.InRange(Capacity.MRc(s, bars, n, u, r) / m, 0.99, 1.01);
        }
    }

    /// <summary>Kolona shumë e shtypur që përkulet pjerrtas: blloku drejtkëndor e nxirrte deri 9% më të fortë nga sa është.</summary>
    [Theory]
    [InlineData(false, 30), InlineData(false, 55), InlineData(true, 210), InlineData(true, 225)]
    public void ASkewBentColumnIsNeverStrongerThanItsFibres(bool ell, double angle)
    {
        var r = Rules("C50/60"); var poly = ell ? Ell : Box(600, 1000); var s = ell ? Section.FromOutline(Ell) : Section.Rect(600, 1000); var u = new P2(Math.Cos(angle * Math.PI / 180), Math.Sin(angle * Math.PI / 180));
        var bars = (ell ? new P2[] { new(50, 50), new(750, 50), new(750, 250), new(250, 850), new(50, 850) } : new P2[] { new(-250, -450), new(250, -450), new(250, 450), new(-250, 450) }).Select(q => (q, 20.0)).ToList(); double top = poly.Max(q => q.Dot(u)), h = top - poly.Min(q => q.Dot(u));
        // pika e kufirit me aksin neutral në 0.95h: forca normale e madhe, momenti nga fijet në të dy drejtimet
        var v = u.Perp; double x = 0.95 * h; var (n, mu) = Fibres(poly, bars, u, x, s.Center, r.Fcd, r.Fyd); double mv = Across(poly, bars, u, x, s.Center, r.Fcd, r.Fyd); var mo = u * mu + v * mv;
        Assert.True(n > 0.55 * Math.Abs(Geo.Area(poly)) * r.Fcd / 1000, $"{n:0} kN"); Assert.InRange(ColumnAnalysis.SectionUtil(s, bars, n, mo.X, mo.Y, r), 0.995, 1.12);
    }

    static double Across(P2[] poly, List<(P2 At, double Dia)> bars, P2 u, double x, P2 c, double fcd, double fyd)
    {
        double top = poly.Max(q => q.Dot(u)), h = top - poly.Min(q => q.Dot(u)), k = x <= h ? 0.0035 / x : 0.002 / (x - 3 * h / 7), x0 = poly.Min(q => q.X), x1 = poly.Max(q => q.X), y0 = poly.Min(q => q.Y), y1 = poly.Max(q => q.Y), m = 0; const double G = 5; double da = G * G; var v = u.Perp;
        double Sc(double e) => e <= 0 ? 0 : e >= 0.002 ? fcd : fcd * (1 - Math.Pow(1 - e / 0.002, 2));
        for (double a = x0 + G / 2; a < x1; a += G) for (double b = y0 + G / 2; b < y1; b += G) { var q = new P2(a, b); if (Geo.Inside(poly, q)) m += Sc(k * (q.Dot(u) - top + x)) * da * (q - c).Dot(v); }
        foreach (var w in bars) { double e = k * (w.At.Dot(u) - top + x); m += (Math.Clamp(200000 * e, -fyd, fyd) - Sc(e)) * Math.PI * w.Dia * w.Dia / 4 * (w.At - c).Dot(v); }
        return m / 1e6;
    }
}
