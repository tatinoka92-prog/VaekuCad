using Vk.Core.Rules;
using Xunit;

namespace Vk.Core.Tests;

public class SectionTests
{
    static readonly Urim R = Urim.Default;
    const double Cover = 30;

    static Section L(double b, double h, double t1, double t2) => Section.FromOutline(new[]
        { new P2(0, 0), new P2(b, 0), new P2(b, t1), new P2(t2, t1), new P2(t2, h), new P2(0, h) });

    static Section T(double b, double h, double tf, double tw) => Section.FromOutline(new[]
        { new P2(-b / 2, h - tf), new P2(-tw / 2, h - tf), new P2(-tw / 2, 0), new P2(tw / 2, 0), new P2(tw / 2, h - tf),
          new P2(b / 2, h - tf), new P2(b / 2, h), new P2(-b / 2, h) });

    static Section Cross(double b, double t) => Section.FromOutline(new[]
        { new P2(-t / 2, -b / 2), new P2(t / 2, -b / 2), new P2(t / 2, -t / 2), new P2(b / 2, -t / 2), new P2(b / 2, t / 2), new P2(t / 2, t / 2),
          new P2(t / 2, b / 2), new P2(-t / 2, b / 2), new P2(-t / 2, t / 2), new P2(-b / 2, t / 2), new P2(-b / 2, -t / 2), new P2(-t / 2, -t / 2) });

    static Section Stadium(double l, double w)
    {
        double r = w / 2, a = l / 2 - r;
        var pts = new List<P2>();
        for (int k = 0; k <= 12; k++) { double t = -Math.PI / 2 + Math.PI * k / 12; pts.Add(new P2(a + r * Math.Cos(t), r * Math.Sin(t))); }
        for (int k = 0; k <= 12; k++) { double t = Math.PI / 2 + Math.PI * k / 12; pts.Add(new P2(-a + r * Math.Cos(t), r * Math.Sin(t))); }
        return Section.FromOutline(pts);
    }

    static Section Polygon(int n, double d) => Section.FromOutline(Geo.CirclePts(new P2(0, 0), d / 2, n));

    public static IEnumerable<object[]> Shapes() => new[]
    {
        new object[] { "rect", Section.Rect(400, 600), ShapeKind.Rect, "" },
        new object[] { "circle", Section.FromOutline(Geo.CirclePts(new P2(0, 0), 300, 72)), ShapeKind.Circle, "" },
        new object[] { "circle90", Section.Circle(900), ShapeKind.Circle, "" },
        new object[] { "L", L(800, 800, 300, 300), ShapeKind.Ortho, "L" },
        new object[] { "T", T(1000, 700, 300, 300), ShapeKind.Ortho, "T" },
        new object[] { "+", Cross(900, 300), ShapeKind.Ortho, "+" },
        new object[] { "oval", Stadium(1500, 500), ShapeKind.Oval, "ovale" },
        new object[] { "hex", Polygon(6, 600), ShapeKind.Polygon, "6-këndësh" },
        new object[] { "oct", Polygon(8, 700), ShapeKind.Polygon, "8-këndësh" },
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ShapeIsRecognised(string _, Section s, ShapeKind kind, string name)
    {
        Assert.Equal(kind, s.Kind);
        if (name.Length > 0) Assert.Equal(name, s.Name);
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void DesignMeetsEc8(string what, Section s, ShapeKind _, string __)
    {
        var sb = SectionDesign.Design(s, 0, Cover, R);
        // ρ ≥ 1%
        Assert.True(sb.As >= 0.01 * s.Area - 1, $"{what}: As={sb.As:0} < 1% Ac={0.01 * s.Area:0}");
        // hapësira e lirë ≥ max(Ø, 25)
        for (int i = 0; i < sb.Pos.Count; i++)
            for (int j = i + 1; j < sb.Pos.Count; j++)
                Assert.True((sb.Pos[i] - sb.Pos[j]).Len - sb.Dia >= Math.Max(sb.Dia, 25) - 1, $"{what}: shufrat {i},{j} shumë afër");
        // brenda prerjes me shtresë mbrojtëse
        foreach (var p in sb.Pos)
            Assert.True(s.Contains(p) && Geo.DistToPoly(s.Outline, p) >= Cover + R.StirrupDia + sb.Dia / 2.0 - 1, $"{what}: shufër jashtë mbulesës {p}");
        // çdo shufër e mbajtur nga stafat (rregulli i Urimit: çdo shufër në qoshe stafe)
        var free = sb.Pos.Where(p => !Restraint.IsHeld(p, sb.Dia, sb.Hoops, R.StirrupDia)).ToList();
        Assert.True(free.Count == 0, $"{what}: shufra pa stafë: {string.Join(" ", free)} ({sb})");
        // largësia midis shufrave të njëpasnjëshme në perimetër ≤ 200 mm (DCM)
        var ord = sb.Pos.OrderBy(p => s.PerimeterParam(p)).ToList();
        double gap = 0;
        for (int k = 0; k < ord.Count; k++) gap = Math.Max(gap, (ord[(k + 1) % ord.Count] - ord[k]).Len);
        Assert.True(gap <= 200 + 1, $"{what}: largësia {gap:0} mm");
    }

    [Fact]
    public void LegsOfOrthogonalShapes()
    {
        Assert.Equal(2, L(800, 800, 300, 300).Legs().Count);
        Assert.Equal(2, T(1000, 700, 300, 300).Legs().Count);
        Assert.Equal(2, Cross(900, 300).Legs().Count);
    }

    [Fact]
    public void CircleHoopHasLapAndOmega()
    {
        var s = Section.Circle(600);
        var sb = SectionDesign.Design(s, 0, Cover, R);
        Assert.True(sb.Count >= 6);
        var h = sb.Hoops[0];
        Assert.True(h.Round && h.Lap >= 200);
        // ωwd = 4·Asp/(D0·s)·fyd/fcd
        double d0 = 600 - 2 * Cover - 8, w = 4 * Urim.Area(8) / (d0 * 100) * R.Fyd / R.Fcd;
        Assert.Equal(w, SectionDesign.OmegaWd(s, sb.Hoops, 8, 100, Cover, R), 3);
    }

    [Fact]
    public void LargeRequirementAddsBars()
    {
        var s = L(800, 800, 300, 300);
        var a = SectionDesign.Design(s, 0, Cover, R);
        var b = SectionDesign.Design(s, 2.5 * a.As, Cover, R);
        Assert.True(b.As >= 2.5 * a.As - 1);
    }
}
