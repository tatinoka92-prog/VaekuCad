namespace Vk.Core.Rules;

/// <summary>
/// Shtesat ndërmjet shufrave të rrjetës: një ose dy për çdo hap, por vetëm aq sa nxënë. Hapësira e lirë ndërmjet shufrave është
/// ≥ max(Ø; dg + 5 mm) (EC2 8.2(2)); përndryshe betoni nuk kalon dhe shufra nuk vendoset dot. Kur diametrat e zakonshëm nuk mjaftojnë
/// ose nuk nxënë, provohen më të trashët (Ø22/10 te bërthamat dhe gropat).
/// </summary>
public static class SlabExtras
{
    static double Limit(double mesh, double d, double clear) => Math.Max(Math.Max(d, mesh), clear) - 0.5;

    /// <summary>Dy shtesa për hap: në çerekët (të baraslarguara mes tyre) kur nxënë, përndryshe në të tretat (rrjeta dhe shtesat të baraslarguara).</summary>
    static bool Quarters(double sp, double mesh, double d, double clear) => sp / 4 - (mesh + d) / 2 >= Limit(mesh, d, clear);

    /// <summary>Dy shtesa për hap vihen në të tretat, sepse te çerekët nuk nxënë.</summary>
    public static bool Thirds(double sp, double mesh, double d, double clear) => !Quarters(sp, mesh, d, clear);

    /// <summary>A nxënë kaq shtesa Ø d ndërmjet dy shufrave Ø mesh në hapin sp.</summary>
    public static bool Fits(int per, double sp, double mesh, double d, double clear) => Clear(per, sp, mesh, d) >= Limit(mesh, d, clear);

    /// <summary>Hapësira e lirë më e vogël (mm) me vendosjen më të mirë.</summary>
    public static double Clear(int per, double sp, double mesh, double d) => per <= 0 ? sp - mesh : per == 1 ? sp / 2 - (mesh + d) / 2 : Math.Min(sp / (per + 1) - (mesh + d) / 2, sp / (per + 1) - d);

    /// <summary>Largësia (mm) e shtesës q nga shufra e rrjetës para saj.</summary>
    public static double At(int per, int q, double sp, double mesh, double d, double clear)
        => per == 1 ? sp / 2 : Quarters(sp, mesh, d, clear) ? sp * (q == 0 ? 0.25 : 0.75) : sp * (q == 0 ? 1 / 3.0 : 2 / 3.0);

    /// <summary>
    /// Nga diametrat e përdorur (me peshën e secilit) ata <paramref name="n"/> që e rrisin më pak hekurin kur çdo shtesë merr të parin që është ≥ i saji.
    /// Më i madhi mbetet gjithmonë.
    /// </summary>
    public static double[] Few(IReadOnlyList<(double D, double Kg)> used, int n)
    {
        var all = used.OrderBy(x => x.D).ToList(); if (all.Count <= n || n < 1) return all.Select(x => x.D).ToArray(); var best = new[] { all[^1].D }; double low = double.MaxValue;
        void Next(int from, List<double> have)
        {
            if (have.Count == n - 1)
            {
                var set = have.Append(all[^1].D).ToArray(); double kg = all.Sum(x => { double d = set.First(q => q >= x.D); return x.Kg * d * d / (x.D * x.D); }); if (kg < low - 1e-6) (low, best) = (kg, set); return;
            }
            for (int i = from; i < all.Count - 1; i++) Next(i + 1, have.Append(all[i].D).ToList());
        }
        Next(0, new()); return best;
    }

    /// <summary>
    /// Shtesa më e lehtë që jep <paramref name="extra"/> mm²/m dhe nxë: më parë diametrat e zakonshëm, pastaj më të trashët. Kur asnjë nuk mjafton,
    /// ajo me më shumë hekur ndër ato që nxënë: kontrolli tregon sa mungon.
    /// </summary>
    public static (double D, int Per) Choose(double extra, double sp, double mesh, IReadOnlyList<double> dias, IEnumerable<int> thick, double h, double clear)
    {
        double top = dias.Max(); var more = thick.Select(x => (double)x).Where(x => x > top && x <= h / 10).OrderBy(x => x).ToList(); (double D, int Per) best = (dias[^1], 1); double most = 0;
        foreach (var set in new[] { dias, more })
            foreach (int per in new[] { 1, 2 })
                foreach (double d in set)
                {
                    if (!Fits(per, sp, mesh, d, clear)) continue; double a = Urim.Area(d) * 1000 * per / sp; if (a >= extra) return (d, per); if (a > most) (most, best) = (a, (d, per));
                }
        return best;
    }
}
