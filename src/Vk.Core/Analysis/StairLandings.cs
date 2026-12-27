using Vk.Core.Drawing;

namespace Vk.Core.Analysis;

/// <summary>
/// Sheshpushimi i modeluar si dysheme (Floor) në vend të pjesës së shkallës: soletë e vogël e sheshtë në mes të katit, ku mbaron një krah
/// dhe nis tjetri. Si soletë nuk i takon asnjë plani dhe mbetet pa armim; si pushim armohet me shkallën (<see cref="Rules.StairDesign"/>).
/// </summary>
public static class StairLandings
{
    /// <summary>Kuota larg çdo kati (mm): brenda kësaj soleta e ulur ose e ngritur është e planit të katit (<see cref="PlanSheet.LevelOf"/>).</summary>
    const double OffLevel = 600;
    const double MaxArea = 15e6, MaxT = 300;

    /// <summary>I kthen në pushime; jep sa u kthyen.</summary>
    public static int Normalize(VkProject p, List<string> log)
    {
        // skajet e krahëve: pika, kuota, drejtimi jashtë krahut
        var ends = p.Elements.Where(StairForms.IsFlight).SelectMany(e =>
        {
            var u = (e.P2.XY - e.P1.XY).Unit;
            return new[] { (Flight: e, At: e.P1, Out: u * -1), (Flight: e, At: e.P2, Out: u) };
        }).ToList();
        if (ends.Count == 0) return 0;
        var done = new List<double>();
        foreach (var e in p.Elements.Where(e => e.Cat == Cat.Slab && e.Outline.Count >= 3 && e.Holes.Count == 0 && e.Rebar.Count == 0 && e.Role.Length == 0))
        {
            double z = e.Outline.Max(q => q.Z);
            if (e.B > MaxT || PlanSheet.KindOf(e) != SlabKind.Solid || p.Levels.Any(l => Math.Abs(l.Elev - z) <= OffLevel)) continue;
            var ol = e.Outline.Select(q => q.XY).ToList();
            if (Math.Abs(Geo.Area(ol)) > MaxArea) continue;
            bool Meets(P3 at, P2 o) => Math.Abs(at.Z - z) < 60 && (Geo.Inside(ol, at.XY + o * 150) || Geo.DistToPoly(ol, at.XY + o * 150) <= 120);
            var on = ends.Where(x => Meets(x.At, x.Out)).ToList();
            // një krah arrin dhe një niset: soleta e vogël ku mbaron vetëm një krah mbetet soletë
            if (!on.Any(x => x.At.Z >= Math.Max(x.Flight.P1.Z, x.Flight.P2.Z)) || !on.Any(x => x.At.Z <= Math.Min(x.Flight.P1.Z, x.Flight.P2.Z))) continue;
            var box = Geo.BoundsOf(ol);
            e.Cat = Cat.Stair; e.Steps = 0; e.Mark = on[0].Flight.Mark;
            e.P1 = new P3(box.MinX, box.Center.Y, z); e.P2 = new P3(box.MaxX, box.Center.Y, z);
            done.Add(z);
        }
        if (done.Count > 0) log.Add($"{done.Count} sheshpushime shkalle të modeluara si dysheme (kuotat {string.Join(", ", done.OrderBy(z => z).Select(Num.Level).Distinct())}) u morën si pushime dhe armohen me shkallën.");
        return done.Count;
    }
}
