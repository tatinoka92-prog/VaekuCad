namespace Vk.Core.Rules;

/// <summary>
/// Betoni i shtypur me diagramën parabolë–drejtkëndësh (EC2 3.1.7(1), tab. 3.1). Blloku drejtkëndor jep të njëjtën gjë kur zona e shtypur ka gjerësi të
/// njëjtë; kur ngushtohet drejt fibrës më të shtypur (përkulja pjerrtas, kolona e rrumbullakët, L dhe T) del deri 9% më i fortë nga sa është, prandaj
/// 3.1.7(3) kërkon ulje. Me diagramën nuk duhet asnjë ulje.
/// </summary>
public readonly record struct ConcreteLaw(double Fcd, double Ec2, double Ecu, double N)
{
    public static ConcreteLaw Of(double fck, double fcd)
    {
        if (fck <= 50) return new(fcd, 0.002, 0.0035, 2); double q = (90 - fck) / 100;
        return new(fcd, (2 + 0.085 * Math.Pow(fck - 50, 0.53)) / 1000, (2.6 + 35 * Math.Pow(q, 4)) / 1000, 1.4 + 23.4 * Math.Pow(q, 4));
    }

    /// <summary>Lakimi (1/mm) kur aksi neutral është në thellësinë <paramref name="x"/> nga fibra më e shtypur: εcu te fibra, ose εc2 te pivoti C kur gjithë prerja është e shtypur (fig. 6.1).</summary>
    public double Curvature(double x, double h) => x <= h ? Ecu / x : Ec2 / (x - (1 - Ec2 / Ecu) * h);

    public double Stress(double eps) => eps <= 0 ? 0 : eps >= Ec2 ? Fcd : Fcd * (1 - Pow(1 - eps / Ec2, N));

    static double Pow(double a, double n) => n == 2 ? a * a : Math.Pow(a, n);

    /// <summary>
    /// I shton forcës <paramref name="n"/> (N) dhe momenteve rreth origjinës <paramref name="mx"/>, <paramref name="my"/> (Nmm) betonin e një poligoni:
    /// kundër akrepave shton, sipas akrepave (vrima) zbret. Deformimi rritet sipas <paramref name="u"/> nga zero te <paramref name="tn"/> (p·u) me lakimin
    /// <paramref name="k"/>. Integrali merret në konturin e poligonit (Green), pra është i saktë për çdo formë dhe çdo kënd.
    /// </summary>
    public void Add(IReadOnlyList<P2> poly, P2 u, double tn, double k, ref double n, ref double mx, ref double my)
    {
        var w = u.Perp; double a = k / Ec2, force = 0, along = 0, across = 0; var p = poly[^1]; double y0 = (p.Dot(u) - tn) * a, v0 = p.Dot(w);
        for (int i = 0; i < poly.Count; i++)
        {
            var q = poly[i]; double y1 = (q.Dot(u) - tn) * a, v1 = q.Dot(w);
            if ((y0 > 0 || y1 > 0) && Math.Abs(v1 - v0) > 1e-12)
            {
                // pjesët e brinjës mes aksit neutral (y = 0) dhe fillimit të pjesës së drejtë (y = 1)
                double from = 0; double Cut(double at) => (y0 - at) * (y1 - at) < 0 ? (at - y0) / (y1 - y0) : 2; double c0 = Cut(0), c1 = Cut(1); if (c0 > c1) (c0, c1) = (c1, c0);
                foreach (double to in stackalloc double[] { Math.Min(c0, 1), Math.Min(c1, 1), 1 })
                {
                    if (to - from < 1e-12) continue; double dv = (v1 - v0) * (to - from) / 2, mid = (from + to) / 2, half = (to - from) / 2;
                    for (int g = -1; g <= 1; g++)
                    {
                        double s = mid + g * half * 0.7745966692414834, y = y0 + (y1 - y0) * s; if (y <= 0) continue; double v = v0 + (v1 - v0) * s, c = (g == 0 ? 8 : 5) / 9.0 * dv;
                        // S = ∫σ dt dhe T = ∫σ·(t − tn) dt nga aksi neutral
                        double r = y < 1 ? 1 - y : 0, r1 = r * Pow(r, N), S = y - (1 - r1) / (N + 1), T = y * y / 2 - (1 - r1) / (N + 1) + (1 - r1 * r) / (N + 2);
                        force += c * S; along += c * T; across += c * S * v;
                    }
                    from = to;
                }
            }
            y0 = y1; v0 = v1;
        }
        double f = Fcd * force / a, mt = Fcd * along / (a * a) + f * tn, mv = Fcd * across / a; n += f; mx += mt * u.X + mv * w.X; my += mt * u.Y + mv * w.Y;
    }
}
