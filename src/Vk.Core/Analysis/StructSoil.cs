using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>
/// Dheu dhe uji te modeli i ndërtesës: nënpresioni nën radier (UW), shtytja në qetësi mbi muret e bazamentit (EP) dhe shtesa e saj nga tërmeti
/// (EPE, EC8-5 Aneksi E.9). Vlerat vijnë nga rregulli RM-17, i njëjti me të cilin llogaritet hekuri i murit.
/// </summary>
internal sealed partial class StructLoads
{
    void Soil()
    {
        double zg = Walls.Ground(_p);
        if (_r.WaterDepth >= 0)
        {
            double zw = zg - _r.WaterDepth * 1000; _m.Cases.Add(new("UW", "WP", "Nenpresioni i ujit nen radier", 1, 1));
            foreach (var pl in _b.Planes) foreach (var f in pl.Faces.Where(f => !f.Out && f.Slab is not null && _b.OnSoil(f.Slab, pl)))
                {
                    double h = (zw - (f.Slab!.Z - f.Slab.H)) / 1000; if (h <= 0) continue; double a = _plate[f.Plate].Area / 1e6; _m.PlateLoads.Add((f.Plate, "UW", Math.Round(-10 * h, 2))); _m.Uplift += 10 * h * a; _m.RaftArea += a;
                }
        }
        if (_r.SoilK0 <= 0 || _m.Plates.All(x => x.Cat != Cat.Wall) || Walls.Build(_p, _r, pools: false).Stacks.Where(s => s.Kind == WallKind.Basement && s.EarthSide != 0).ToList() is not { Count: > 0 } stacks) return;
        var of = new Dictionary<string, WallStack>(); foreach (var s in stacks) foreach (var st in s.Storeys) foreach (var e in st.Els) of.TryAdd(e.Id, s);
        _m.Cases.Add(new("EP", "EP", _r.WaterDepth >= 0 ? "Shtytja e dheut dhe ujit ne qetesi" : "Shtytja e dheut ne qetesi", 1, 1)); bool eq = _r.SeismicAg > 0 && _r.SoilSeismic; if (eq) _m.Cases.Add(new("EPE", "EP", "Shtesa sizmike e shtytjes (EC8-5 E.9)", 0, 0));
        var load = WallDesign.EarthLoad(zg, _r, 1, 1);
        foreach (var x in _m.Plates.Where(x => x.Cat == Cat.Wall && of.ContainsKey(x.Elem)))
        {
            var s = of[x.Elem]; var c = x.N.Aggregate(new P3(0, 0, 0), (a, n) => a + _m.At(n)); c = new P3(c.X / x.N.Length, c.Y / x.N.Length, c.Z / x.N.Length); if (c.Z >= zg) continue;
            var into = s.Dir(s.Local(c.XY).X).Perp * -s.EarthSide; double kn = x.Area / 1e6 / x.N.Length, p = load(c.Z) * kn, q = eq ? WallDesign.EarthQuake(zg - Math.Min(s.FoundBot, s.Base.Z0), _r) * kn : 0;
            foreach (int n in x.N) { Add("EP", n, new P3(into.X * p, into.Y * p, 0)); if (q > 0) Add("EPE", n, new P3(into.X * q, into.Y * q, 0)); }
        }
    }

    /// <summary>Notimi (EC7 2.4.7.4, UPL): 0.9·G kundër ngritjes së ujit; pa mbështetjen e dheut anash.</summary>
    void Floats()
    {
        if (_m.Uplift <= 0) return; double g = _m.ModelWeight + _m.Cases.Where(c => c.Type == "D" && c.Name != "G1").Sum(c => _m.Total(c.Name)); _m.HeldDown = g;
        if (0.9 * g < _m.Uplift) _m.Issues.Add(new(IssueKind.Ask, $"Uji e ngre ndërtesën: 0.9·G = {0.9 * g:0} kN është më pak se {_m.Uplift:0} kN (EC7 UPL). Duhet radier më i trashë, pilota në tërheqje ose ulje e ujit", Array.Empty<string>()));
    }
}
