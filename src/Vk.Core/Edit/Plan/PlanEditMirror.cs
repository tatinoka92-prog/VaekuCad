namespace Vk.Core.Edit;

/// <summary>
/// Pasqyrimi sipas një boshti në plan: elementet kalojnë përtej boshtit (origjinali hiqet), ose mbetet origjinali dhe dalin kopje. Kolona
/// L, konsola, këndi i travetave, hapja e murit dhe kthesa e shkallës pasqyrohen bashkë me vendin.
/// </summary>
public static partial class PlanEdit
{
    /// <summary>Pika përtej boshtit që kalon nga <paramref name="o"/> me këndin <paramref name="deg"/> (gradë).</summary>
    public static P2 Across(P2 q, P2 o, double deg)
    {
        // këndet e drejta pa mbetje: kolona e pasqyruar sipas aksit nuk del 0.0001 mm anash
        double t = deg * Math.PI / 180; var u = new P2(Snap(Math.Cos(t)), Snap(Math.Sin(t))); var d = q - o; return o + u * (2 * d.Dot(u)) - d;
        static double Snap(double v) => Math.Abs(v) < 1e-9 ? 0 : v;
    }

    static void Mirror(Ctx x)
    {
        if (x.Op.Base is not { } o) { x.Res.Error = "mungon boshti i pasqyrimit"; return; }
        double g = x.Op.Angle; P2 F(P2 q) => Across(q, o, g);
        if (x.Op.New is null) Carry(x, F, e => Flip(e, F, g), false);
        else Clones(x, i => i < x.Op.Ids.Count ? i : -1, (e, _) => Flip(e, F, g), "përtej boshtit janë tashmë të njëjtat elemente", "asgjë për të pasqyruar");
    }

    /// <summary>Elementi përtej boshtit. <paramref name="f"/> = pasqyrimi i një pike, <paramref name="deg"/> = këndi i boshtit.</summary>
    static void Flip(Element e, Func<P2, P2> f, double deg)
    {
        e.P1 = At(f(e.P1.XY), e.P1.Z); e.P2 = At(f(e.P2.XY), e.P2.Z);
        if (e.Path is { } path) for (int i = 0; i < path.Count; i++) path[i] = At(f(path[i].XY), path[i].Z);
        e.Outline = Back(e.Outline, q => At(f(q.XY), q.Z)); for (int i = 0; i < e.Holes.Count; i++) e.Holes[i] = Back(e.Holes[i], q => At(f(q.XY), q.Z));
        foreach (var t in e.Joist?.Turns ?? new())
        {
            if (t.At is { } q) t.At = f(q);
            if (t.Start is { } s) t.Start = f(s);
            if (t.Angle is { } g) t.Angle = Math.Round(Math.IEEERemainder(2 * deg - g, 180), 3);
        }
        bool swapX = e.Cat != Cat.Column;      // prerja e traut: x anash → ana tjetër; kolona: y kthehet, ose x kur këndi do të kalonte 90°
        if (e.Cat == Cat.Column)
        {
            double a = Math.IEEERemainder(2 * deg * Math.PI / 180 - e.Angle, 2 * Math.PI); swapX = Math.Abs(a) > Math.PI / 2 + 1e-6; if (swapX) a -= Math.Sign(a) * Math.PI;
            e.Angle = Math.Abs(a) < 1e-9 ? 0 : a;
            e.Corbels = e.Corbels.Select(c => Turned(c, swapX)).ToList();
        }
        if (e.Profile is { } pr && (pr.Outline.Count > 0 || pr.Holes.Count > 0 || pr.SteelAngle != 0))
        {
            P2 L(P2 q) => swapX ? new P2(-q.X, q.Y) : new P2(q.X, -q.Y);
            e.Profile = new Profile { Kind = pr.Kind, D = pr.D, Steel = pr.Steel, SteelGrade = pr.SteelGrade, SteelAngle = pr.SteelAngle == 0 ? 0 : -pr.SteelAngle, Outline = Back(pr.Outline, L), Holes = pr.Holes.Select(h => Back(h, L)).ToList() };
        }
    }

    /// <summary>Kontura e pasqyruar me të njëjtin drejtim si e para (kundër orës mbetet kundër orës), nga i njëjti kulm.</summary>
    static List<T> Back<T>(IReadOnlyList<T> p, Func<T, T> f) => Enumerable.Range(0, p.Count).Select(i => f(p[(p.Count - i) % p.Count])).ToList();

    static Corbel Turned(Corbel c, bool swapX)
    {
        if (c.AlongY == swapX) return c;
        var n = c.Copy(); n.Face = (c.Normal.X + c.Normal.Y > 0 ? "-" : "+") + (swapX ? "x" : "y"); return n;
    }

    /// <summary>I njëjti lloj elementi, në të njëjtin vend dhe në të njëjtën kuotë.</summary>
    static bool SamePlace(Element a, Element b)
    {
        if (a.Cat != b.Cat || Math.Abs(Math.Max(a.P1.Z, a.P2.Z) - Math.Max(b.P1.Z, b.P2.Z)) > 5) return false;
        bool Near(P3 p, P3 q) => (p - q).Len < 5;
        if (a.Cat == Cat.Column || a.Cat == Cat.Foundation && a.Outline.Count < 3) return Near(a.P1, b.P1) && Near(a.P2, b.P2);
        if (a.Cat is Cat.Beam or Cat.Wall) return Near(a.P1, b.P1) && Near(a.P2, b.P2) || Near(a.P1, b.P2) && Near(a.P2, b.P1);
        if (a.Outline.Count < 3 || b.Outline.Count < 3) return a.Outline.Count == b.Outline.Count && Near(a.P1, b.P1) && Near(a.P2, b.P2);
        var u = a.Outline.Select(q => q.XY).ToList(); var v = b.Outline.Select(q => q.XY).ToList();
        return Math.Abs(a.Outline.Max(q => q.Z) - b.Outline.Max(q => q.Z)) <= 5 && u.All(q => v.Any(w => (w - q).Len < 5)) && v.All(q => u.Any(w => (w - q).Len < 5));
    }
}
