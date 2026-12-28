using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Përdredhja e traut mbi TRd,c (EC2 6.3.2): seksioni punon si kuti me mur tef = max(A/u; 2·largësia e boshtit të shufrës nga faqja). Çdo krah i
/// stafës së jashtme merr TEd/(2·Ak·fywd·cotθ) mbi pjesën e vet të prerjes, hekuri gjatësor TEd·uk·cotθ/(2·Ak·fyd) ndahet përgjysmë sipër e poshtë
/// (hyn te As,nev), dhe betoni: TEd/TRd,max + VEd/VRd,max ≤ 1. Nën TRd,c mjaftojnë stafat më të pakta (6.3.2(5)).
/// </summary>
public static class BeamTorsion
{
    /// <param name="Leg">Asw/s (mm²/m) për një krah të stafës së jashtme.</param>
    /// <param name="Asl">Hekuri gjatësor (mm²) në gjithë perimetrin.</param>
    /// <param name="Step">Hapi më i madh i stafave (mm): min(uk/8; b; h), EC2 9.2.3(3).</param>
    public sealed record Need(double T, double TRdc, double Leg, double Asl, double TRdMax, double Step);

    /// <summary>Null kur përdredhja (kNm) nuk kërkon llogaritje.</summary>
    public static Need? Of(double t, double b, double h, double cover, Urim r)
    {
        if (b <= 0 || h <= 0) return null; double c0 = ForceDesign.TRdc(b, h, r); if (t <= c0) return null;
        double tef = Math.Max(b * h / (2 * (b + h)), 2 * (cover + r.StirrupDia + 10)), ak = (b - tef) * (h - tef), uk = 2 * (b + h - 2 * tef); if (b <= tef + 20 || h <= tef + 20) return new(t, c0, 1e9, 0, 1e-3, 50);
        double fyd = r.Fyk / Eurocode.GammaS, cot = r.BeamCot;
        return new(t, c0, t * 1e9 / (2 * ak * fyd * cot), t * 1e6 * uk * cot / (2 * ak * fyd), 2 * 0.6 * (1 - r.Fck / 250) * r.Fcd * ak * tef / (cot + 1 / cot) / 1e6, Math.Min(uk / 8, Math.Min(b, h)));
    }

    public static Need? Of(BeamSpan s, double cover, Urim r) => s.Req.F is { } f ? Of(f.T, s.B, s.H, cover, r) : null;

    /// <summary>Largësia më e madhe mes shufrave gjatësore në lartësi (mm) te mesi i hapësirës; EC2 9.2.3(4): ≤ 350 mm.</summary>
    public static double SideGap(BeamLine ln, BeamSpan sp, IEnumerable<RebarSet> own)
    {
        var z = own.Where(x => !BeamPart.IsStirrup(x.Part)).Select(x => x.Curve.Select(c => sp.Loc(ln.PlanOf(c), c.Z)).ToList()).Where(q => q.Min(p => p.S) < sp.Mid && q.Max(p => p.S) > sp.Mid)
            .Select(q => { for (int i = 1; i < q.Count; i++) if ((q[i - 1].S - sp.Mid) * (q[i].S - sp.Mid) <= 0 && Math.Abs(q[i].S - q[i - 1].S) > 1) return q[i - 1].Zr + (q[i].Zr - q[i - 1].Zr) * (sp.Mid - q[i - 1].S) / (q[i].S - q[i - 1].S); return q[0].Zr; }).OrderBy(v => v).ToList();
        return z.Count < 2 ? sp.H : Enumerable.Range(1, z.Count - 1).Max(i => z[i] - z[i - 1]);
    }
}
