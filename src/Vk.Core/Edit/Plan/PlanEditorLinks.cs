using Vk.Core.Analysis;

namespace Vk.Core.Edit;

/// <summary>Lidhjet analitike te plani (rreshti 16 i Urimit): shtresa me nyjet, aksin analitik dhe lidhjet e ngurta, edhe gjatë vizatimit.</summary>
public sealed partial class PlanEditor
{
    AnalyticFloor? _links; int _linksAt = -1; Level? _linksLv;

    /// <summary>Shtresa "Lidhjet analitike" është ndezur: llogariten edhe për elementin që po vizatohet ose lëviz.</summary>
    public bool LinksOn { get; set; }

    /// <summary>Modeli analitik i katit të hapur (rillogaritet vetëm kur ndryshon modeli).</summary>
    public AnalyticFloor Links()
    {
        if (_links is null || _linksAt != S.Version || _linksLv != Level) { _links = Analytic.Floor(S.Live, Lv, S.Rules.AnalyticMerge); _linksAt = S.Version; _linksLv = Level; }
        return _links;
    }

    /// <summary>Lidhjet e reja të elementit që po vizatohet ose lëviz (shtresa e ndezur).</summary>
    public List<ALink> GhostLinks { get; } = new();

    /// <summary>Lidhjet pas provës: ato të elementeve që ndryshojnë.</summary>
    void LinksLive(VkProject p, IReadOnlyCollection<string> changed)
    {
        if (!LinksOn || changed.Count == 0) return;
        var set = changed.ToHashSet(); GhostLinks.AddRange(Analytic.Floor(p, PlanLevel.Of(p, Same(p.Levels, Level)), S.Rules.AnalyticMerge).Links.Where(l => set.Contains(l.Elem)));
    }

    /// <summary>Trau, muri ose kolona që po vizatohet: provohet si të ishte klikuar tani.</summary>
    void LinksDraw(P2 q)
    {
        if (!LinksOn || Tool is not (PlanTool.Beam or PlanTool.Wall) || Points.Count == 0 || (q - Points[^1]).Len < 100) return;
        var (p, res) = S.Try(LineOps(Points[^1], q)); if (res.Ok) LinksLive(p, res.Changed);
    }
}
