namespace Vk.Core.Rules;

/// <summary>Makina e llogaritjes (mm): baza e rrotave, konsolat, fundi mbi tokë, parakolpët dhe hapësira që mbetet e lirë.</summary>
public sealed record RampCar(double Base, double Front, double Rear, double Clear, double BumperFront, double BumperRear, double Gap)
{
    public static RampCar Of(Urim r) => new(r.RampCarBase, r.RampCarFront, r.RampCarRear, r.RampCarClear, r.RampCarBumperFront, r.RampCarBumperRear, r.RampCarGap);
    public double Length => Rear + Base + Front;
}

/// <summary>
/// Pozicioni më i keq i makinës: rrotat te X1 &lt; X2 (gjatë rampës), Up = hunda drejt skajit të sipërm; Gap = sa mbetet ndërmjet
/// makinës dhe rampës te pika At (negativ = prek).
/// </summary>
public sealed record CarPose(double Gap, double X1, double X2, bool Up, double At);

/// <summary>
/// Profili i sipërfaqes së rampës: vija e thyer (s, z) nga skaji i poshtëm (0, 0) te ai i sipërm (Lh, Dz). Me kalime pjesa e
/// mesit është më e pjerrët dhe skajet kanë gjysmën e saj, që makina të mos prekë me fund te kurrizi dhe me parakolp te lugina.
/// </summary>
public sealed class RampProfile
{
    public RampProfile(IEnumerable<P2> top, bool fromModel = false) { Top = top.ToList(); FromModel = fromModel; }

    public List<P2> Top { get; }
    /// <summary>
    /// Vazhdimi i rrugës para (s &lt; 0) dhe pas rampës (s &gt; Lh), kur aty lidhet një rampë tjetër: thyerjet e profilit të saj në
    /// koordinatat e kësaj. Bosh = rrafsh.
    /// </summary>
    public List<P2> Pre { get; } = new();
    public List<P2> Post { get; } = new();
    /// <summary>Pjerrësia menjëherë para fillimit dhe pas fundit (0 kur nuk vazhdon rampë tjetër).</summary>
    public double Before => Pre.Count > 0 ? (Top[0].Y - Pre[^1].Y) / (Top[0].X - Pre[^1].X) : 0;
    public double After => Post.Count > 0 ? (Post[0].Y - Top[^1].Y) / (Post[0].X - Top[^1].X) : 0;
    /// <summary>Thyerjet e gjithë rrugës: kjo rampë dhe ato të lidhura me të.</summary>
    public IEnumerable<P2> Knees => Pre.Concat(Top).Concat(Post);
    /// <summary>Kalimet janë të modeluara (pika të ndërmjetme në kontur ose disa soleta të pjerrëta njëra pas tjetrës).</summary>
    public bool FromModel { get; }
    public double Lh => Top[^1].X;
    public double Dz => Top[^1].Y;
    public int Count => Top.Count - 1;
    public double Slope(int k) => (Top[k + 1].Y - Top[k].Y) / (Top[k + 1].X - Top[k].X);
    public IEnumerable<(double S0, double S1, double I)> Segs => Enumerable.Range(0, Count).Select(k => (Top[k].X, Top[k + 1].X, Slope(k)));
    public double MaxSlope => Segs.Max(s => s.I);
    public double First => Slope(0);
    public double Last => Slope(Count - 1);
    public bool HasTransitions => Count > 1;
    /// <summary>Ndryshimi më i madh i pjerrësisë te një thyerje; para dhe pas rampës është rrafsh ose rampa tjetër e rrugës.</summary>
    public double MaxKink
    {
        get
        {
            var i = new List<double> { Before }; i.AddRange(Segs.Select(s => s.I)); i.Add(After);
            return Enumerable.Range(1, i.Count - 1).Max(k => Math.Abs(i[k] - i[k - 1]));
        }
    }
    public string Text => string.Join("/", Segs.Select(s => Num.F(s.I * 100, "0.#")));

    /// <summary>Kuota e sipërfaqes te s; jashtë rampës rampa tjetër e rrugës, ose rrafshi i skajit.</summary>
    public double Z(double s)
    {
        if (s <= 0) return Pre.Count == 0 ? 0 : On(Pre, Top[0], s);
        for (int k = 0; k < Count; k++) if (s <= Top[k + 1].X) return Top[k].Y + Slope(k) * (s - Top[k].X);
        return Post.Count == 0 ? Dz : On(Post, Top[^1], s);
        static double On(List<P2> ln, P2 joint, double s)
        {
            var q = joint.X < ln[0].X ? ln.Prepend(joint).ToList() : ln.Append(joint).ToList();
            if (s <= q[0].X) return q[0].Y;
            for (int k = 1; k < q.Count; k++) if (s <= q[k].X) return q[k - 1].Y + (q[k].Y - q[k - 1].Y) * (s - q[k - 1].X) / (q[k].X - q[k - 1].X);
            return q[^1].Y;
        }
    }

    /// <summary>Vija paralele me sipërfaqen, <paramref name="off"/> pingul poshtë saj (shtresat e hekurit, faqja e poshtme).</summary>
    public List<P2> Offset(double off)
    {
        double C(double i) => Math.Sqrt(1 + i * i);
        var res = new List<P2> { new(0, -off * C(First)) };
        for (int k = 1; k < Count; k++)
        {
            double a = Slope(k - 1), b = Slope(k), x = Math.Abs(b - a) < 1e-9 ? 0 : off * (C(b) - C(a)) / (b - a);
            res.Add(new P2(Top[k].X + x, Top[k].Y + a * x - off * C(a)));
        }
        res.Add(new P2(Lh, Dz - off * C(Last)));
        return res;
    }

    // ---- vija e thyer: pikat sipas kuotës, s-së dhe gjatësisë
    public static double Length(IReadOnlyList<P2> ln) { double s = 0; for (int i = 1; i < ln.Count; i++) s += (ln[i] - ln[i - 1]).Len; return s; }

    /// <summary>Pika ku vija kalon kuotën z (skajet zgjaten drejt), indeksi i segmentit dhe largësia gjatë vijës nga fillimi.</summary>
    public static (P2 Q, int Seg, double T) AtZ(IReadOnlyList<P2> ln, double z) => At(ln, q => q.Y, z);
    public static (P2 Q, int Seg, double T) AtS(IReadOnlyList<P2> ln, double s) => At(ln, q => q.X, s);
    static (P2 Q, int Seg, double T) At(IReadOnlyList<P2> ln, Func<P2, double> f, double v)
    {
        double acc = 0;
        for (int i = 1; i < ln.Count; i++)
        {
            double a = f(ln[i - 1]), b = f(ln[i]);
            if (v <= b || i == ln.Count - 1)
            {
                double u = Math.Abs(b - a) < 1e-9 ? 0 : (v - a) / (b - a);
                return (ln[i - 1] + (ln[i] - ln[i - 1]) * u, i - 1, acc + (ln[i] - ln[i - 1]).Len * u);
            }
            acc += (ln[i] - ln[i - 1]).Len;
        }
        return (ln[0], 0, 0);
    }

    /// <summary>Pika te largësia t gjatë vijës dhe drejtimi i saj.</summary>
    public static (P2 Q, P2 U) Along(IReadOnlyList<P2> ln, double t)
    {
        for (int i = 1; i < ln.Count; i++)
        {
            double l = (ln[i] - ln[i - 1]).Len;
            if (t <= l || i == ln.Count - 1) return (ln[i - 1] + (ln[i] - ln[i - 1]) * (t / Math.Max(l, 1e-9)), (ln[i] - ln[i - 1]).Unit);
            t -= l;
        }
        return (ln[0], new P2(1, 0));
    }

    // ------------------------------------------------------------------------------------------------------------
    // makina
    // ------------------------------------------------------------------------------------------------------------

    /// <summary>Kalon makinën mbi gjithë rampën, në të dy drejtimet: sa afrohet fundi (ndërmjet rrotave) dhe parakolpët.</summary>
    public (CarPose Belly, CarPose Bumper) Drive(RampCar c)
    {
        var knees = Knees.ToList();
        var belly = new CarPose(c.Clear, 0, c.Base, true, c.Base / 2);
        var bump = new CarPose(Math.Min(c.BumperFront, c.BumperRear), 0, c.Base, true, c.Base);
        foreach (bool up in new[] { true, false })
        {
            double oHi = up ? c.Front : c.Rear, oLo = up ? c.Rear : c.Front, cHi = up ? c.BumperFront : c.BumperRear, cLo = up ? c.BumperRear : c.BumperFront;
            for (double x1 = -c.Length - 500; x1 <= Lh + 500 + c.Length; x1 += 50)
            {
                double x2 = Wheel(x1, c.Base), z1 = Z(x1), m = (Z(x2) - z1) / (x2 - x1), co = Math.Sqrt(1 + m * m);
                double Line(double s) => z1 + m * (s - x1);
                foreach (var v in knees.Where(v => v.X > x1 && v.X < x2))
                {
                    double g = Line(v.X) + c.Clear * co - v.Y;
                    if (g < belly.Gap - 1e-6) belly = new CarPose(g, x1, x2, up, v.X);
                }
                double sHi = x2 + oHi / co, sLo = x1 - oLo / co;
                foreach (double s in knees.Select(v => v.X).Where(v => v > x2 && v < sHi).Append(sHi))
                { double g = Line(s) + cHi * co - Z(s); if (g < bump.Gap - 1e-6) bump = new CarPose(g, x1, x2, up, s); }
                foreach (double s in knees.Select(v => v.X).Where(v => v < x1 && v > sLo).Append(sLo))
                { double g = Line(s) + cLo * co - Z(s); if (g < bump.Gap - 1e-6) bump = new CarPose(g, x1, x2, up, s); }
            }
        }
        return (belly, bump);
    }

    /// <summary>Rrota tjetër: largësia ndërmjet rrotave është e pjerrët mbi rampë.</summary>
    double Wheel(double x1, double wb)
    {
        double x2 = x1 + wb;
        for (int it = 0; it < 4; it++) { double dz = Z(x2) - Z(x1); x2 = x1 + Math.Sqrt(Math.Max(wb * wb - dz * dz, 1)); }
        return x2;
    }

    public bool Fits(RampCar c) { var (a, b) = Drive(c); return a.Gap >= c.Gap - 0.5 && b.Gap >= c.Gap - 0.5; }

    /// <summary>Vija që përshkon çatia: më e larta e vijës së rrotave te çdo s (mbi luginë ajo është më lart se rampa).</summary>
    public Func<double, double> Chord(double wb)
    {
        const double step = 100; int n = (int)(Lh / step) + 2;
        var top = Enumerable.Range(0, n).Select(j => Z(j * step)).ToArray();
        for (double x1 = -wb; x1 <= Lh; x1 += step)
        {
            double x2 = Wheel(x1, wb), z1 = Z(x1), m = (Z(x2) - z1) / (x2 - x1);
            for (int j = Math.Max(0, (int)Math.Ceiling(x1 / step)); j < n && j * step <= x2; j++) top[j] = Math.Max(top[j], z1 + m * (j * step - x1));
        }
        return s => top[Math.Clamp((int)Math.Round(s / step), 0, n - 1)];
    }

    // ------------------------------------------------------------------------------------------------------------
    // zgjedhja e kalimeve
    // ------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Kalimet për një rampë me skaje të dhëna: poshtë <paramref name="l1"/>, sipër <paramref name="l2"/>, me pjerrësi
    /// <paramref name="it"/> (null = gjysma e pjerrësisë së mesit). Skajet nuk lëvizin: mesi bëhet më i pjerrët.
    /// </summary>
    public static RampProfile? With(double lh, double dz, double l1, double l2, double? it)
    {
        if (l1 <= 0 && l2 <= 0) return new RampProfile(new[] { new P2(0, 0), new P2(lh, dz) });
        double mid = lh - l1 - l2;
        if (mid < 500) return null;
        double im = it is { } t ? (dz - t * (l1 + l2)) / mid : dz / (mid + (l1 + l2) / 2), ik = it ?? im / 2;
        if (im <= ik || ik <= 0.005) return null;
        var pts = new List<P2> { new(0, 0) };
        if (l1 > 0) pts.Add(new P2(l1, ik * l1));
        if (l2 > 0) pts.Add(new P2(lh - l2, dz - ik * l2));
        pts.Add(new P2(lh, dz));
        return new RampProfile(pts);
    }

    /// <summary>
    /// Profili i rampës së modeluar me një pjerrësi. Deri në <see cref="Urim.RampKink"/> dhe kur makina kalon, mbetet siç është;
    /// përndryshe merr kalimet (3 m; kur mesi del mbi pjerrësinë maksimale, më të shkurtra: poshtë deri 2.5 m, sipër deri 1.5 m).
    /// Skaji ku vazhdon një rampë tjetër (<paramref name="low"/>/<paramref name="high"/> = false) nuk merr kalim.
    /// </summary>
    public static RampProfile Choose(Urim r, double lh, double dz, bool low = true, bool high = true)
    {
        var one = With(lh, dz, 0, 0, null)!;
        if (!low && !high) return one;
        var car = RampCar.Of(r);
        if (!r.RampTransitions || one.First * 100 <= r.RampKink + 0.05 && one.Fits(car)) return one;
        RampProfile? last = null;
        double lo = Math.Min(2500, r.RampTransLow), hi = Math.Min(1500, r.RampTransHigh);
        for (int k = 0; k <= 6; k++)
        {
            double u = k / 6.0, l1 = Math.Round((r.RampTransLow + (lo - r.RampTransLow) * u) / 50) * 50, l2 = Math.Round((r.RampTransHigh + (hi - r.RampTransHigh) * u) / 50) * 50;
            if (!low) l1 = 0; if (!high) l2 = 0;
            if (With(lh, dz, l1, l2, null) is not { } pr) continue;
            if (!pr.Fits(car)) continue;
            if (pr.MaxSlope * 100 <= r.RampMaxSlope + 0.05) return pr;
            last = pr;
        }
        return last ?? one;
    }

    /// <summary>
    /// Rampa e drejtë e lidhur me rampa të tjera, kur modeli e ka me një pjerrësi: kalimi duhet vetëm te skaji ku pjerrësia ndryshon më
    /// shumë se <see cref="Urim.RampKink"/> ose ku makina prek. Te kalimi vihet mesatarja e dy pjerrësive fqinje (i0/i1 = pjerrësia para
    /// dhe pas rampës, 0 te skaji i lirë). Kur kalimet e kalojnë kufirin e pjerrësisë dhe makina kalon edhe pa to, rampa mbetet me një pjerrësi.
    /// </summary>
    public static RampProfile Between(Urim r, double lh, double dz, double i0, double i1, Action<RampProfile> road)
    {
        RampProfile Of(double l1, double l2)
        {
            double m = (dz - l1 * i0 / 2 - l2 * i1 / 2) / (lh - l1 / 2 - l2 / 2);
            var top = new List<P2> { new(0, 0) }; if (l1 > 0) top.Add(new P2(l1, l1 * (i0 + m) / 2)); if (l2 > 0) top.Add(new P2(lh - l2, dz - l2 * (m + i1) / 2)); top.Add(new P2(lh, dz));
            var pr = new RampProfile(top); road(pr); return pr;
        }
        var car = RampCar.Of(r); var one = Of(0, 0); double i = dz / lh, k = r.RampKink / 100 + 0.0005;
        if (!r.RampTransitions || one.MaxKink <= k && one.Fits(car)) return one;
        bool car0 = !one.Fits(car); RampProfile? best = null;
        for (int n = 0; n <= 4 && best is null; n++)
        {
            double u = n / 4.0, a = Math.Round((r.RampTransLow - 1000 * u) / 50) * 50, b = Math.Round((r.RampTransHigh - 1000 * u) / 50) * 50;
            bool lo = Math.Abs(i - i0) > k || car0, hi = Math.Abs(i - i1) > k || car0;
            foreach (var (x, y) in new[] { (lo ? a : 0, 0.0), (0.0, hi ? b : 0), (lo ? a : 0, hi ? b : 0) })
            {
                if (x + y == 0 || x + y > lh - 1000 || Of(x, y) is not { } pr) continue;
                if (pr.Segs.All(s => s.I > 0) && pr.MaxKink <= k && pr.Fits(car) && pr.MaxSlope * 100 <= r.RampMaxSlope + 0.05) { best = pr; break; }
            }
        }
        return best ?? (car0 ? Choose(r, lh, dz, i0 == 0, i1 == 0) : one);
    }

    /// <summary>Gjatësia që duhet për pjerrësinë maksimale me kalimet e plota.</summary>
    public static double Needed(Urim r, double dz) => dz / (r.RampMaxSlope / 100) + (r.RampTransitions ? (r.RampTransLow + r.RampTransHigh) / 2 : 0);
}
