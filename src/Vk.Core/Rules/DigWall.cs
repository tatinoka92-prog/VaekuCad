namespace Vk.Core.Rules;

/// <summary>Një mbështetje e murit të gropës: thellësia (m), ngurtësia për metër murit (kN/m/m), forca e parë (kN/m), punon vetëm në një drejtim.</summary>
public sealed record DigProp(double Z, double K, double P0, bool OneWay = true);

/// <summary>
/// Muri i ngulur në dhe, 1 m gjatësi (kN, m; z poshtë nga toka, zhvendosja + drejt gropës). Trau elastik me susta elastike–plastike në të dy
/// anët, i ndjekur fazë pas faze (gërmo, vendos mbështetjen, gërmo më poshtë), siç bëjnë programet e zakonshme të gropave; presionet mbeten
/// mes shtytjes aktive dhe pasive. Ngulitja e nevojshme gjendet veç, me ekuilibër kufi (EC7 9.7.4).
/// </summary>
public sealed class DigWall
{
    public const double Gw = 10;

    public required IReadOnlyList<(double Z0, double Z1, DigSoil S)> Soil { get; init; }
    /// <summary>Gjatësia e murit dhe thellësia e gropës.</summary>
    public required double L { get; init; }
    public required double H { get; init; }
    public required double EI { get; init; }
    /// <summary>Ngarkesa e njëtrajtshme mbi tokë (kN/m²).</summary>
    public double Q { get; init; }
    /// <summary>Fqinji: largësia, gjerësia, thellësia e themelit (m) dhe presioni (kN/m²).</summary>
    public (double A, double B, double D, double P)? Near { get; init; }
    /// <summary>Thellësia e ujit jashtë dhe brenda (m); pafundësi = pa ujë.</summary>
    public double WaterOut { get; init; } = double.PositiveInfinity;
    public double WaterIn { get; init; } = double.PositiveInfinity;
    /// <summary>Nën fundin e gropës: pjesa e gjatësisë ku dheu punon mbi mur (profile dhe pilota të ndara: 3 gjerësi / hapi, deri 1).</summary>
    public double Share { get; init; } = 1;
    public IReadOnlyList<DigProp> Props { get; init; } = Array.Empty<DigProp>();
    /// <summary>Fërkimi mur–dhe si pjesë e φ′ (EC7 9.5.1: k ≤ 2/3 për mure të gatshme, 1 për beton të derdhur).</summary>
    public double Delta { get; init; } = 2.0 / 3;
    /// <summary>Koeficientët e pjesshëm të EC7: M2 = 1.25 për tan φ′ dhe c′, 1.3 për ngarkesat e ndryshueshme.</summary>
    public double Gm { get; init; } = 1;
    public double Gq { get; init; } = 1;

    // ================================================================= dheu

    /// <summary>Shtytja aktive, përbërësja horizontale (Coulomb, mur vertikal, tokë horizontale).</summary>
    public static double Ka(double phi, double delta) { double c = Math.Cos(phi), q = 1 + Math.Sqrt(Math.Sin(phi + delta) * Math.Sin(phi) / Math.Cos(delta)); return c * c / (q * q); }
    /// <summary>Shtytja pasive (Lancellotta 2002, kufiri i poshtëm: më e vogël se Coulomb, që e mbivlerëson).</summary>
    public static double Kp(double phi, double delta)
    {
        double sp = Math.Sin(phi), sd = Math.Sin(Math.Min(delta, phi)), cd = Math.Cos(Math.Min(delta, phi)); if (sp < 1e-6) return 1;
        double t = Math.Asin(Math.Min(1, sd / sp)) + Math.Min(delta, phi);
        return cd * (cd + Math.Sqrt(Math.Max(0, sp * sp - sd * sd))) / (1 - sp) * Math.Exp(t * Math.Tan(phi));
    }

    DigSoil At(double z) { foreach (var l in Soil) if (z < l.Z1 - 1e-9) return l.S; return Soil[^1].S; }
    double Phi(DigSoil s) => Math.Atan(Math.Tan(s.Phi * Math.PI / 180) / Gm);

    /// <summary>Pesha e dheut nga thellësia a te z (kN/m²).</summary>
    double Weight(double a, double z)
    {
        double w = 0; foreach (var l in Soil) { double u = Math.Max(a, l.Z0), v = Math.Min(z, l.Z1); if (v > u) w += (v - u) * l.S.Gamma; }
        return w;
    }

    /// <summary>Presioni i ujit në z: rrjedhja rreth fundit të murit e barazon te maja e poshtme.</summary>
    double Water(double z, bool inside, double toe)
    {
        double zo = WaterOut, zi = Math.Max(WaterOut, WaterIn); if (double.IsInfinity(zo)) return 0; double at = inside ? zi : zo; if (z <= at) return 0;
        double lf = Math.Max(0, toe - zo) + Math.Max(0, toe - zi); if (lf < 1e-6) return Gw * (z - at);
        double i = (zi - zo) / lf; return Gw * (z - at) * (1 + (inside ? i : -i));
    }

    /// <summary>Kufijtë e presionit efektiv dhe presioni në qetësi në një anë.</summary>
    (double A, double P, double K0) Limits(double z, double top, double q, double u)
    {
        var s = At(z); double f = Phi(s), c = s.C / Gm, d = f * Delta, sv = Math.Max(0, Weight(top, z) + q - u), ka = Ka(f, d), kp = Kp(f, d);
        double pa = ka * sv - 2 * c * Math.Sqrt(ka); if (c > 0) pa = Math.Max(pa, Math.Min(ka * sv, 5 * (z - top)));   // shtytje minimale 5 kN/m³ (CIRIA C760)
        pa = Math.Max(0, pa); double pp = kp * sv + 2 * c * Math.Sqrt(kp); return (pa, pp, Math.Clamp((1 - Math.Sin(f)) * sv, pa, pp));
    }

    /// <summary>Shtimi horizontal nga ndërtesa fqinje: brez me presion p në thellësinë D (Boussinesq).</summary>
    double NearLoad(double z)
    {
        if (Near is not { } n || z <= n.D + 1e-6) return 0; double y = z - n.D, x1 = Math.Max(0.05, n.A), x2 = x1 + n.B;
        double a1 = Math.Atan(x1 / y), a2 = Math.Atan(x2 / y), b = a2 - a1; return Math.Max(0, n.P * Gq / Math.PI * (b - Math.Sin(b) * Math.Cos(a1 + a2)));
    }

    // ================================================================= fazat

    public sealed class Stage
    {
        public string Name = ""; public double Dug; public int Props;
        public double[] U = Array.Empty<double>(), M = Array.Empty<double>(), V = Array.Empty<double>(), Out = Array.Empty<double>(), In = Array.Empty<double>();
        public double[] R = Array.Empty<double>();
        /// <summary>Pjesa e shtytjes pasive që është mobilizuar brenda gropës.</summary>
        public double Used; public bool Stable = true;
    }
    public double[] Z { get; private set; } = Array.Empty<double>();
    public List<Stage> Stages { get; } = new();
    public bool Stable => Stages.Count > 0 && Stages.All(s => s.Stable);
    public double MaxU => Stages.Count == 0 ? 0 : Stages.Max(s => s.U.Max());
    public double MaxM => Stages.Count == 0 ? 0 : Stages.Max(s => s.M.Max(Math.Abs));
    public double MaxV => Stages.Count == 0 ? 0 : Stages.Max(s => s.V.Max(Math.Abs));
    /// <summary>Forca më e madhe e çdo mbështetjeje (kN/m, horizontale).</summary>
    public double[] MaxR => Enumerable.Range(0, Props.Count).Select(i => Stages.Where(s => s.R.Length > i).Select(s => s.R[i]).DefaultIfEmpty(0).Max()).ToArray();

    /// <summary>Ngurtësia e sustës së dheut (Schmitt 1995): 2.1·Eoed^(4/3) / EI^(1/3), kN/m³.</summary>
    double Spring(DigSoil s) => 2.1 * Math.Pow(s.E, 4.0 / 3) / Math.Cbrt(EI);

    /// <summary>I ndjek fazat: sa gërmohet para çdo mbështetjeje (0.5 m nën të), pastaj deri në fund.</summary>
    public DigWall Run()
    {
        int n = Math.Clamp((int)Math.Ceiling(L / 0.2), 20, 160); double dz = L / n; Z = Enumerable.Range(0, n + 1).Select(i => i * dz).ToArray(); int m = n + 1;
        double Trib(int i) => i == 0 || i == n ? dz / 2 : dz;
        // pika e sustës te skajet: mesi i pjesës së vet
        double Zs(int i) => i == 0 ? dz / 4 : i == n ? L - dz / 4 : Z[i];
        double Sh(int i) => Z[i] > H + 1e-9 ? Share : 1;
        var props = Props.OrderBy(p => p.Z).ToList(); var at = props.Select(p => Math.Clamp((int)Math.Round(p.Z / dz), 0, n)).ToArray();
        double[] po = new double[m], pi = new double[m], uo = new double[m]; double wi0 = WaterOut;
        for (int i = 0; i < m; i++) { var l = Limits(Zs(i), 0, Q * Gq, Hydro(Zs(i))); po[i] = l.K0; pi[i] = l.K0; }
        double Hydro(double z) => z > wi0 ? Gw * (z - wi0) : 0;
        double[] inst = new double[props.Count];
        var steps = new List<(double Dug, int Props, string Name)>(); double dug = 0;
        for (int k = 0; k < props.Count; k++) { double d = Math.Min(H, props[k].Z + 0.5); if (d > dug + 1e-6) { steps.Add((d, k, $"gërmim deri {Num.F(d, "0.0")} m")); dug = d; } steps.Add((dug, k + 1, $"mbështetja {k + 1}")); }
        if (steps.Count == 0 || steps[^1].Dug < H - 1e-6) steps.Add((H, props.Count, $"gërmim deri {Num.F(H, "0.0")} m"));
        foreach (var (d, np, name) in steps)
        {
            double wIn = Math.Max(WaterOut, Math.Min(WaterIn, d + 0.5));   // pompimi ndjek gërmimin
            var self = double.IsInfinity(WaterOut) ? this : Dewatered(wIn);
            var lo = new (double A, double P, double K0)[m]; var li = new (double A, double P, double K0)[m]; var load = new double[m]; var kv = new double[m];
            for (int i = 0; i < m; i++)
            {
                double z = Zs(i), uw = self.Water(z, false, L), ui = z > d ? self.Water(z, true, L) : 0;
                lo[i] = Limits(z, 0, Q * Gq, uw); li[i] = z > d + 1e-9 ? Limits(z, d, 0, ui) : (0, 0, 0);
                load[i] = (uw - ui) * (z > H ? Share : 1) * Trib(i) + NearLoad(z) * (Z[i] > H ? Share : 1) * Trib(i); kv[i] = Spring(At(z));
            }
            for (int k = 0; k < np; k++) if (Stages.Count == 0 || Stages[^1].Props <= k) inst[k] = uo[at[k]];
            var u = uo.ToArray(); double[] th = new double[m]; int[] so = new int[m], si = new int[m]; bool[] slack = new bool[np]; bool done = false; double[] x = new double[2 * m];
            for (int it = 0; it < 80 && !done; it++)
            {
                var a = new Band(2 * m); var f = new double[2 * m];
                for (int e = 0; e < n; e++) a.Beam(2 * e, EI, dz);
                for (int i = 0; i < m; i++)
                {
                    double t = Trib(i) * Sh(i), k = kv[i] * t, po1, pi1;
                    // jashtë: presioni bie kur muri shkon drejt gropës
                    if (so[i] == 0) { a.Add(2 * i, 2 * i, k); po1 = po[i] * t + k * uo[i]; } else { a.Add(2 * i, 2 * i, k * 1e-5); po1 = (so[i] < 0 ? lo[i].A : lo[i].P) * t + k * 1e-5 * uo[i]; }
                    if (li[i].P <= 0) pi1 = 0;
                    else if (si[i] == 0) { a.Add(2 * i, 2 * i, k); pi1 = pi[i] * t - k * uo[i]; } else { a.Add(2 * i, 2 * i, k * 1e-5); pi1 = (si[i] < 0 ? li[i].A : li[i].P) * t - k * 1e-5 * uo[i]; }
                    f[2 * i] += po1 - pi1 + load[i];
                }
                for (int k = 0; k < np; k++) if (!slack[k]) { a.Add(2 * at[k], 2 * at[k], props[k].K); f[2 * at[k]] += props[k].K * inst[k] - props[k].P0; }
                x = a.Solve(f); done = true;
                for (int i = 0; i < m; i++)
                {
                    u[i] = x[2 * i]; double du = u[i] - uo[i], to = po[i] - kv[i] * du, ti = pi[i] + kv[i] * du;
                    int no = to < lo[i].A - 1e-6 ? -1 : to > lo[i].P + 1e-6 ? 1 : 0, ni = li[i].P <= 0 ? 0 : ti < li[i].A - 1e-6 ? -1 : ti > li[i].P + 1e-6 ? 1 : 0;
                    if (no != so[i]) { so[i] = no; done = false; } if (ni != si[i]) { si[i] = ni; done = false; }
                }
                for (int k = 0; k < np; k++) { bool s = props[k].OneWay && props[k].P0 + props[k].K * (u[at[k]] - inst[k]) < 0; if (s != slack[k]) { slack[k] = s; done = false; } }
            }
            var st = new Stage { Name = name, Dug = d, Props = np, U = u, M = new double[m], V = new double[m], Out = new double[m], In = new double[m] };
            double need = 0, have = 0;
            for (int i = 0; i < m; i++)
            {
                double du = u[i] - uo[i]; po[i] = Math.Clamp(po[i] - kv[i] * du, lo[i].A, lo[i].P); pi[i] = li[i].P <= 0 ? 0 : Math.Clamp(pi[i] + kv[i] * du, li[i].A, li[i].P);
                double z = Zs(i); st.Out[i] = po[i] + self.Water(z, false, L) + NearLoad(z); st.In[i] = z > d ? pi[i] + self.Water(z, true, L) : 0; need += pi[i] * Trib(i); have += li[i].P * Trib(i);
            }
            st.Used = have > 1e-6 ? need / have : 1; st.R = Enumerable.Range(0, np).Select(k => slack[k] ? 0 : props[k].P0 + props[k].K * (u[at[k]] - inst[k])).ToArray();
            for (int e = 0; e < n; e++)
            {
                double c = EI / (dz * dz * dz), w1 = x[2 * e], t1 = x[2 * e + 1], w2 = x[2 * e + 2], t2 = x[2 * e + 3];
                double v = c * (12 * w1 + 6 * dz * t1 - 12 * w2 + 6 * dz * t2), m1 = c * (6 * dz * w1 + 4 * dz * dz * t1 - 6 * dz * w2 + 2 * dz * dz * t2), m2 = c * (6 * dz * w1 + 2 * dz * dz * t1 - 6 * dz * w2 + 4 * dz * dz * t2);
                if (Math.Abs(v) > Math.Abs(st.V[e])) st.V[e] = v; if (Math.Abs(v) > Math.Abs(st.V[e + 1])) st.V[e + 1] = v; st.M[e] = -m1; st.M[e + 1] = m2;
            }
            st.Stable = u.Max(Math.Abs) < 0.15 + 0.01 * H && u.All(double.IsFinite); Stages.Add(st); uo = u;
            if (!st.Stable) break;
        }
        return this;
    }

    DigWall Dewatered(double wIn) => new() { Soil = Soil, L = L, H = H, EI = EI, WaterOut = WaterOut, WaterIn = wIn };

    // ================================================================= ngulitja

    /// <summary>
    /// Ngulitja e nevojshme nën gropë (m) me ekuilibër kufi: konsoli me skemën e thjeshtuar të Blum-it (d = 1.2·d0), muri i mbajtur me
    /// momentet rreth mbështetjes së fundit. Pafundësi = dheu nuk e mban në asnjë gjatësi deri 4 herë thellësinë.
    /// </summary>
    public double Need()
    {
        double? prop = Props.Count > 0 ? Props.Max(p => p.Z) : null; const double dz = 0.05; double max = Math.Max(4 * H, 8);
        for (double d = 0.3; d <= max; d += 0.1)
        {
            double toe = H + d, sum = 0; var self = double.IsInfinity(WaterOut) ? this : Dewatered(Math.Min(WaterIn, H + 0.5));
            // konsoli: rreth fundit (krahu = toe − z); i mbajtur: rreth mbështetjes së fundit (krahu = z − zp), vetëm pjesa poshtë saj
            for (double z = (prop ?? 0) + dz / 2; z < toe; z += dz)
            {
                double uw = self.Water(z, false, toe), sh = z > H ? Share : 1, act = (Limits(z, 0, Q * Gq, uw).A + uw + NearLoad(z)) * sh, pas = 0;
                if (z > H) { double ui = self.Water(z, true, toe); pas = (Limits(z, H, 0, ui).P + ui) * sh; }
                sum += (act - pas) * (prop is { } zp ? z - zp : toe - z) * dz;
            }
            if (sum <= 0) return prop is null ? 1.2 * d : d;
        }
        return double.PositiveInfinity;
    }

    /// <summary>
    /// Fundi i gropës nga uji (EC7 10.3): pesha e zhytur e dheut mbi fundin e murit ndaj presionit të tepërt të rrjedhjes. Pafundësi = pa rrjedhje.
    /// </summary>
    public double Heave()
    {
        double zi = Math.Max(WaterOut, Math.Min(WaterIn, H + 0.5)); if (double.IsInfinity(WaterOut) || WaterOut >= zi - 0.01 || L <= H) return double.PositiveInfinity;
        var self = Dewatered(zi); double excess = self.Water(L, true, L) - Gw * Math.Max(0, L - zi), w = Weight(H, L) - Gw * Math.Max(0, L - zi);
        return excess < 0.01 ? double.PositiveInfinity : w / excess;
    }

    // ================================================================= sistemi me brez

    /// <summary>Matrica simetrike me brez (tra me 2 shkallë lirie për nyje), LDLᵀ.</summary>
    sealed class Band
    {
        const int W = 4; readonly double[,] _a; readonly int _n;
        public Band(int n) { _n = n; _a = new double[n, W]; }
        public void Add(int i, int j, double v) { if (i <= j) _a[i, j - i] += v; }
        public void Beam(int i, double ei, double l)
        {
            double c = ei / (l * l * l); Add(i, i, 12 * c); Add(i, i + 1, 6 * l * c); Add(i, i + 2, -12 * c); Add(i, i + 3, 6 * l * c); Add(i + 1, i + 1, 4 * l * l * c); Add(i + 1, i + 2, -6 * l * c);
            Add(i + 1, i + 3, 2 * l * l * c); Add(i + 2, i + 2, 12 * c); Add(i + 2, i + 3, -6 * l * c); Add(i + 3, i + 3, 4 * l * l * c);
        }
        public double[] Solve(double[] f)
        {
            var a = _a; var x = (double[])f.Clone();
            for (int i = 0; i < _n; i++)
            {
                double d = a[i, 0]; if (Math.Abs(d) < 1e-12) d = 1e-12;
                for (int j = 1; j < W && i + j < _n; j++)
                {
                    double q = a[i, j] / d; if (q == 0) continue;
                    for (int k = j; k < W && i + k < _n; k++) a[i + j, k - j] -= q * a[i, k];
                    x[i + j] -= q * x[i];
                }
            }
            for (int i = _n - 1; i >= 0; i--) { double s = x[i]; for (int j = 1; j < W && i + j < _n; j++) s -= a[i, j] * x[i + j]; x[i] = s / (Math.Abs(a[i, 0]) < 1e-12 ? 1e-12 : a[i, 0]); }
            return x;
        }
    }
}
