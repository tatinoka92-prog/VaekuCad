using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>"Kopjo armimin te…": armimi i plotë i një trau vihet te trarë të tjerë me po aq hapësira, me kontrollin para se të ruhet.</summary>
public class BeamCopyTests
{
    static readonly Urim R = new();
    static readonly Lazy<VkProject> Towers = new(() => { var p = Demo.Towers(); Pipeline.Detail(p, R, new List<string>(), new ManualFile()); return p; });
    static VkProject Project() => RebarEditor.Clone(Towers.Value, chosen: true);
    static List<BeamLine> Lines(VkProject p) { var l = Beams.Lines(p); Beams.Group(l); return l; }
    static BeamBench Open(VkProject p, string mark) => BeamBench.Open(p, R, Lines(p).First(l => l.Mark == mark).Spans[0].El.Id)!;
    static List<string> Bars(BeamLine ln) => ln.Rebar.Where(x => x.Role == BarRole.Long).Select(x => $"{x.Dia}x{x.Count}").OrderBy(x => x, StringComparer.Ordinal).ToList();

    [Fact]
    public void Traret_e_listes_kane_po_aq_hapesira_dhe_vete_trau_nuk_eshte_aty()
    {
        var p = Project(); var b = Open(p, "T1"); var (fit, others) = b.Targets(); var lines = Lines(p); Assert.NotEmpty(fit); var keys = fit.SelectMany(t => t.Keys).ToList(); Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.All(keys, k => { var l = lines.First(x => BeamDetailer.Key(x) == k); Assert.Equal(b.Ln.Spans.Count, l.Spans.Count); Assert.DoesNotContain(k, b.Copies); });
        Assert.Equal(lines.Count(l => l.Spans.Count > 0), keys.Count + others + b.Copies.Count); Assert.True(fit.TakeWhile(t => t.SameSection).Count() == fit.Count(t => t.SameSection));
    }

    [Fact]
    public void Kopja_ruhet_te_trau_tjeter_edhe_pa_ndryshime_me_dore_dhe_prova_nuk_prek_modelin()
    {
        var p = Project(); var b = Open(p, "T1"); var before = System.Text.Json.JsonSerializer.Serialize(b.P, VkJson.Options); var t = b.Targets().Fit.First(x => x.SameSection && b.TryOn(x).Status == Status.Ok);
        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(b.P, VkJson.Options)); Assert.False(b.Dirty); Assert.Single(b.Result().Select(h => h.Key).Except(b.Copies).DefaultIfEmpty("asnjë"), "asnjë");
        b.CopyTo(new[] { t }); Assert.True(b.Dirty); Assert.Equal(t.Keys.Count, b.Also.Count); var r = b.Result(); foreach (var k in t.Keys) { var h = r.Single(x => x.Key == k); Assert.NotNull(h.Bars); Assert.Equal(b.Ln.Spans.Count, h.Stirrups.Count); }
        // ruajtja si te programi: trau tjetër merr të njëjtat shufra dhe kalon
        var s = RebarEditor.Open(p, R, $"tra:{b.Key}"); s.SetHand(r); s.ApplyTo(p, new List<string>()); var lines = Lines(p); var want = Bars(lines.First(l => BeamDetailer.Key(l) == b.Key));
        Assert.All(t.Keys, k => { var l = lines.First(x => BeamDetailer.Key(x) == k); Assert.Equal(want, Bars(l)); Assert.True(l.Rebar.Any(BeamHand.Own)); });
        Assert.All(Checker.Run(p, R, Cat.Beam, lines.Where(l => t.Keys.Contains(BeamDetailer.Key(l))).SelectMany(l => l.Spans.Select(x => x.El.Id)).ToHashSet()), c => Assert.NotEqual(Status.Fail, c.Status));
        // vetë trau, pa ndryshime me dorë, mbetet i programit
        Assert.DoesNotContain(p.Manual.Beams, h => h.Key == b.Key);
    }

    [Fact]
    public void Kopjimi_hiqet_para_ruajtjes_dhe_mbahet_kur_dritarja_hapet_perseri()
    {
        var p = Project(); var b = Open(p, "T1"); var fit = b.Targets().Fit; b.CopyTo(fit.Take(2)); int n = fit.Take(2).Sum(t => t.Keys.Count); Assert.Equal(n, b.Also.Count);
        var again = Open(p, "T1"); again.Unsaved(b.Result()); Assert.Equal(b.Also.OrderBy(x => x), again.Also.OrderBy(x => x)); Assert.Equal(b.Result().Select(h => (h.Key, h.Label)).OrderBy(x => x.Key), again.Result().Select(h => (h.Key, h.Label)).OrderBy(x => x.Key));
        b.CopyTo(Array.Empty<BeamTarget>()); Assert.Empty(b.Also); Assert.DoesNotContain(b.Result(), h => !b.Copies.Contains(h.Key)); again.Saved(); Assert.Empty(again.Also);
    }
}
