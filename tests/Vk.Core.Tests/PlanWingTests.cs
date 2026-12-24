using System.Text.RegularExpressions;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Xunit;

namespace Vk.Core.Tests;

/// <summary>Planet K-SP me dy rrjeta aksesh (krahu i kthyer 21.3°): zinxhirët paralelë me drejtimin që matin, një etiketë për çdo gjë.</summary>
public class PlanWingTests
{
    static readonly Lazy<(VkProject P, List<Sheet> S)> Wing = new(() =>
    {
        var p = Demo.Wing(); var r = new Urim(); Pipeline.Detail(p, r, new());
        return (p, Pipeline.PlanSheets(p, r, new()));
    });
    static readonly double Ang = -21.3 * Math.PI / 180;

    static double Mod90(double a) { a %= Math.PI / 2; if (a < 0) a += Math.PI / 2; return a; }
    static bool Near(double a, double b) { double d = Math.Abs(Mod90(a) - Mod90(b)); return Math.Min(d, Math.PI / 2 - d) < 0.002; }
    static double Dir(Dim d) => Math.Atan2(d.B.Y - d.A.Y, d.B.X - d.A.X);

    [Fact]
    public void The_two_grids_are_two_families()
    {
        var f = PlanAxes.Families(Wing.Value.P.Grids);
        Assert.Equal(2, f.Count);
        Assert.Equal(new[] { "3", "4", "5", "B", "C", "D", "E" }, f.Single(x => x.Ortho).Across.Concat(f.Single(x => x.Ortho).Along).Select(x => x.G.Name).OrderBy(x => x, StringComparer.Ordinal));
        var w = f.Single(x => !x.Ortho);
        Assert.True(Near(Math.Atan2(w.U.Y, w.U.X), Ang));
        Assert.Equal(6, w.Across.Count + w.Along.Count);
        Assert.True(PlanAxes.Needed(f)); Assert.False(PlanAxes.Needed(PlanAxes.Families(Demo.Plans().Grids)));
    }

    [Fact]
    public void Axis_distances_are_real_lengths_parallel_to_their_grid()
    {
        foreach (var s in Wing.Value.S)
        {
            var dims = s.Content.Items.OfType<Dim>().ToList();
            // akset çdo 7.40 m: tri hapësira te secila rrjetë, me gjatësinë reale (jo projeksionin 689 / 269)
            var span = dims.Where(d => d.Value == "740").ToList();
            Assert.True(span.Count(d => Near(Dir(d), 0)) >= 3, s.Code); Assert.True(span.Count(d => Near(Dir(d), Ang)) >= 3, s.Code);
            Assert.DoesNotContain(dims, d => d.Value is "689.5" or "689" or "690" or "269" or "268.5");
        }
    }

    [Fact]
    public void Every_axis_has_its_bubble_and_no_two_bubbles_touch()
    {
        var names = Wing.Value.P.Grids.Select(g => g.Name).ToHashSet();
        foreach (var s in Wing.Value.S)
        {
            var b = s.Content.Items.OfType<Text>().Where(t => t.Bold && names.Contains(t.S)).ToList();
            foreach (var n in names) Assert.InRange(b.Count(t => t.S == n), 1, 2);
            for (int i = 0; i < b.Count; i++) for (int j = i + 1; j < b.Count; j++) Assert.True((b[i].At - b[j].At).Len > 8, $"{s.Code}: rrathët {b[i].S} dhe {b[j].S}");
        }
    }

    [Fact]
    public void Texts_stay_apart_also_when_they_are_turned()
    {
        var bad = Wing.Value.S.SelectMany(s => Clashes(s.Content).Select(c => $"{s.Code}: {c}")).ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    [Fact]
    public void Skew_columns_show_axis_to_face_once_and_joists_get_one_chain_each_way()
    {
        var up = Wing.Value.S.Single(s => s.Title.Contains("KATI 1"));
        var dims = up.Content.Items.OfType<Dim>().ToList(); var texts = up.Content.Items.OfType<Text>().Select(t => t.S).ToList();
        // gjysmat e kolonës 80x50 sipas rrjetës së kthyer
        Assert.True(texts.Concat(dims.Where(d => Near(Dir(d), Ang)).Select(d => d.Value)).Count(v => v is "40" or "25" or "40|40" or "25|25") >= 16);
        // zinxhiri i travetave: një herë për drejtim në panel (panelet drejtkëndore 740 × 680 dhe 740 × 660)
        var chain = texts.Concat(dims.Select(d => d.Value)).Where(v => Regex.IsMatch(v, @"^\d+×50\+\d+×12\.5=")).ToList();
        int panels = Wing.Value.P.Elements.Count(e => e.Cat == Cat.Slab && Math.Abs(e.Outline[0].Z - 3200) < 1);
        Assert.InRange(chain.Count, 8, 2 * panels);
        // çdo kolonë ka një etiketë; kafazi një emër të vetëm
        Assert.Equal(19, texts.Count(v => Regex.IsMatch(v, @"^K\d+ 80x50")));
        Assert.Single(texts, v => v.StartsWith("KAFAZI") || v.StartsWith("ASH-A1"));
    }

    /// <summary>Tekstet dhe kuotat si drejtkëndësha të kthyer (boshti ndarës), me 0.35 mm lejim.</summary>
    static IEnumerable<string> Clashes(Vk.Core.Drawing.Drawing d)
    {
        var q = new List<(string S, P2 C, P2 U, double W, double H)>();
        foreach (var it in d.Items)
            if (it is Text t && t.S.Trim().Length > 0)
            {
                var u = new P2(1, 0).Rot(t.Rot);
                double dx = t.Ha == HA.Left ? t.Width / 2 : t.Ha == HA.Right ? -t.Width / 2 : 0, dy = t.Va == VA.Bottom ? t.H / 2 : t.Va == VA.Top ? -t.H / 2 : 0;
                q.Add((t.S, t.At + u * dx + u.Perp * dy, u, t.Width, t.H));
            }
            else if (it is Dim m) q.Add((m.Value, m.TextBase + m.Up * (m.TextH / 2), (m.B - m.A).Unit, TextMetrics.Width(m.Value, m.TextH), m.TextH));
        for (int i = 0; i < q.Count; i++)
            for (int j = i + 1; j < q.Count; j++)
            {
                var (a, b) = (q[i], q[j]);
                bool apart = new[] { a.U, a.U.Perp, b.U, b.U.Perp }.Any(x =>
                    Math.Abs((a.C - b.C).Dot(x)) > (Math.Abs(a.U.Dot(x)) * a.W + Math.Abs(a.U.Perp.Dot(x)) * a.H + Math.Abs(b.U.Dot(x)) * b.W + Math.Abs(b.U.Perp.Dot(x)) * b.H) / 2 - 0.35);
                if (!apart) yield return $"'{a.S}' mbi '{b.S}' te ({a.C.X:0}, {a.C.Y:0})";
            }
    }
}
