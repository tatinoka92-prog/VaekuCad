using System.Collections.Concurrent;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// Projektimet e një modeli, secili i llogaritur një herë dhe vetëm kur duhet: prerja e objektit kërkon hekurin e shumë elementeve të
/// njëjtit objekt, dhe travetat, shkallët ose soletat e tij nuk kanë pse armohen sërish për secilin. Vlen për sa kohë modeli nuk ndryshon.
/// </summary>
public sealed class BarDesigns
{
    readonly Lazy<List<PlanSheet.Floor>> _floors; readonly Lazy<(List<FootingDesign> Pads, List<FootingDesign> Strips)> _foot; readonly Lazy<(List<PileDesign> Piles, List<CapDesign> Caps)> _piles;
    readonly Lazy<List<PitDesign>> _pits; readonly Lazy<List<StairCaseDesign>> _stairs; readonly Lazy<List<RampCase>> _ramps; readonly Lazy<List<PoolCase>> _pools; readonly Lazy<List<JoistFloor>> _joists;
    readonly Lazy<List<CurveDesign>> _curves; readonly Lazy<List<FormDesign>> _forms;
    readonly ConcurrentDictionary<PlanSheet.Floor, Lazy<SlabFloorDesign>> _slabs = new(); readonly ConcurrentDictionary<(CutModel, double, double, double, double), Lazy<List<CutRun>>> _runs = new();

    public VkProject P { get; }
    public Urim R { get; }

    public BarDesigns(VkProject p, Urim r)
    {
        P = p; R = r = r.For(p.Info);
        _floors = new(() => PlanSheet.Floors(p, r)); _foot = new(() => Rules.Footings.Run(p, r)); _piles = new(() => PileDesign.Run(p, r)); _pits = new(() => PitDesign.Run(p, r)); _stairs = new(() => StairDesign.Run(p, r)); _curves = new(() => StairCurve.Run(p, r)); _forms = new(() => StairOther.Run(p, r));
        _ramps = new(() => RampDesign.Run(p, r)); _pools = new(() => PoolDesign.Run(p, r)); _joists = new(() => JoistDesign.Run(p, r, null, _floors.Value));
    }

    public List<PlanSheet.Floor> Floors => _floors.Value;
    public (List<FootingDesign> Pads, List<FootingDesign> Strips) Footings => _foot.Value;
    public (List<PileDesign> Piles, List<CapDesign> Caps) Piles => _piles.Value;
    public List<PitDesign> Pits => _pits.Value;
    public List<StairCaseDesign> Stairs => _stairs.Value;
    /// <summary>Krahët helikoidalë dhe të kthyer.</summary>
    public List<CurveDesign> Curves => _curves.Value;
    /// <summary>Shkallët konsol, sharrë dhe tërthore, me pushimet e tyre.</summary>
    public List<FormDesign> Forms => _forms.Value;
    public List<RampCase> Ramps => _ramps.Value;
    public List<PoolCase> Pools => _pools.Value;
    public List<JoistFloor> Joists => _joists.Value;

    /// <summary>Soletat e kateve të kërkuara, si <see cref="SlabDesign.Run"/>: katet e reja projektohen paralelisht, të tjerat merren gati.</summary>
    public List<SlabFloorDesign> Slabs(Func<PlanSheet.Floor, bool> want)
    {
        var fls = Floors.Where(fl => fl.Slabs.Any(s => SlabDesign.Designable(s.Kind)) && want(fl)).ToList(); var res = new SlabFloorDesign[fls.Count];
        Parallel.For(0, fls.Count, i => res[i] = _slabs.GetOrAdd(fls[i], fl => new(() => SlabDesign.Floor(P, fl, R))).Value);
        return res.Where(fd => fd.Sets.Count > 0).ToList();
    }

    /// <summary>Hekuri i një prerjeje në një dritare; kopje, se çdo fletë i numëron vetë.</summary>
    internal List<CutRun> Runs(CutModel m, Box w) => _runs.GetOrAdd((m, w.MinX, w.MinY, w.MaxX, w.MaxY), _ => new(() => CutBars.Make(this, m, w))).Value.Select(x => x.Copy()).ToList();
}
