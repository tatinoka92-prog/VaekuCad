using Vk.Core.Analysis;
using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>Hapja për dritaren e saj: muri, vendi, përmasat, sa ka lirë anash dhe lartësia e katit (mm).</summary>
public sealed class OpeningInfo
{
    public PlanEl Wall { get; init; } = new();
    /// <summary>Null = hapje e re.</summary>
    public Opening? Was { get; init; }
    /// <summary>Qendra në plan.</summary>
    public P2 At { get; set; }
    public OpeningSpec Spec { get; set; } = new();
    /// <summary>Lartësia e murit te ky kat, nga dyshemeja.</summary>
    public double H { get; init; }
    public double U => PlanOpenings.Local(Wall.E, At).X;
    public bool New => Was is null;
}

/// <summary>Matja e fundit: pikat, a është sipërfaqe dhe teksti.</summary>
public sealed record MeasureResult(List<P2> Pts, bool Closed, string Text);

/// <summary>Planit i shtohen: hapjet e mureve (vendosja, lëvizja përgjatë murit, përmasat) dhe matja e largësive e sipërfaqeve.</summary>
public sealed partial class PlanEditor
{
    // ================================================================= hapjet e mureve

    /// <summary>Përmasat e hapjes së re (paneli dhe dritarja).</summary>
    public OpeningSpec NewOpening { get; set; } = new();
    /// <summary>Hapja e zgjedhur e një muri: muri, qendra në plan, sa nga dyshemeja nis.</summary>
    public (string Wall, P2 At, double Sill)? SelOpening { get; private set; }
    (string, P2, double)? _movedOpening;
    /// <summary>Vendi i hapjes së re nën mausin: muri dhe qendra.</summary>
    public (string Wall, P2 At)? NewAt { get; private set; }
    /// <summary>Dritarja e hapjes hapet sapo klikohet muri (Urimi); pa të hapja vihet me përmasat e panelit.</summary>
    public bool OpeningAsk { get; set; } = true;
    /// <summary>Kërkohet dritarja për hapjen e re ose të zgjedhur.</summary>
    public event Action<OpeningInfo>? OpeningAsked;
    /// <summary>Largësitë e hapjes nga faqet më të afërta, për pamjen e lëvizjes: vija dhe teksti në cm.</summary>
    public List<(P2 A, P2 B, string Text)> GhostDims { get; } = new();

    /// <summary>Katet ku shkon hapja e këtij muri kur "vlen për të gjitha": "PERDHE ÷ KATI 3".</summary>
    public string OpeningFloors(Element w)
    {
        var l = PlanLevel.Stack(S.Live, w).SelectMany(e => PlanOpenings.Floors(S.Live, e)).Select(f => f.L).DistinctBy(x => x.Elev).OrderBy(x => x.Elev).ToList();
        return l.Count == 0 ? Level.Name : l.Count == 1 ? l[0].Name : $"{l[0].Name} ÷ {l[^1].Name}";
    }

    PlanOp OpeningOp(string kind, string wall, P2 at, string text) => new() { Kind = kind, Ids = Ids(new[] { Lv.Get(wall)! }), Base = R(at), Alone = !All, Level = Level.Name, Text = text };
    PlanOp OpeningMove((string Wall, P2 At, double Sill) o, P2 v)
    {
        var w = Lv.Get(o.Wall)!; double d = PlanOpenings.Local(w.E, o.At + v).X - PlanOpenings.Local(w.E, o.At).X;
        var op = OpeningOp(PlanKinds.OpeningEdit, o.Wall, o.At, $"Hapja në {S.Name(w.E)} → {(d < 0 ? "−" : "+")}{Cm(Math.Abs(d))} cm");
        op.Up0 = o.Sill; op.Dx = v.X; op.Dy = v.Y; return op;
    }

    /// <summary>Gjatë lëvizjes së një hapjeje kursori mbetet mbi boshtin e murit, brenda tij; te hapja e re gjendet muri nën maus.</summary>
    void OnWall()
    {
        NewAt = null;
        if (Tool == PlanTool.Opening)
        {
            var w = Lv.Els.Where(e => e.Cat == Cat.Wall && !e.Below && (Geo.Inside(e.Poly, _raw) || Geo.DistToPoly(e.Poly, _raw) <= 2.5 * _tol)).OrderBy(e => Geo.Inside(e.Poly, _raw) ? 0 : Geo.DistToPoly(e.Poly, _raw)).FirstOrDefault();
            if (w is null) return;
            NewAt = (w.Id, PlanOpenings.At(w.E, Slide(w, PlanOpenings.Local(w.E, _raw).X, NewOpening.Width, null))); Hit = null; TrackLine = null; Cursor = NewAt.Value.At; return;
        }
        if (SelOpening is { } o && Base is not null && Tool == PlanTool.Move && Lv.Get(o.Wall) is { } sw && Lv.OpeningAt(o.At) is { } was)
        {
            var op = was.El.E.Openings[was.Index]; Cursor = PlanOpenings.At(sw.E, Slide(sw, PlanOpenings.Local(sw.E, _raw).X, op.Width, op)); TrackLine = null; Hit = null;
        }
    }

    /// <summary>Qendra e hapjes përgjatë murit: brenda tij, e ngjitur te faqet, te mesi i pjesës së lirë ose me hap 5 cm nga faqja më e afërt.</summary>
    double Slide(PlanEl w, double u, double width, Opening? but)
    {
        double L = PlanOpenings.LenOf(w.E); u = Math.Clamp(u, Math.Min(width / 2, L / 2), Math.Max(L - width / 2, L / 2)); if (!SnapOn) return Math.Round(u, 1);
        var c = PlanOpenings.Clear(PlanOpenings.Obstacles(S.Live, w.E, Level.Elev + 500, but, S.Name), u - width / 2, u + width / 2);
        double mid = u + (c.Right - c.Left) / 2, near = Math.Abs(c.Left) <= Math.Abs(c.Right) ? c.Left : c.Right; bool left = near == c.Left;
        if (c.Left + c.Right > 0 && Math.Abs(mid - u) < _tol) return mid;
        if (Math.Abs(near) < _tol) return u + (left ? -near : near);
        double step = Math.Round(near / 50) * 50; return u + (left ? step - near : near - step);
    }

    /// <summary>Largësia e shkruar (cm) nga faqja më e afërt e murit → qendra e hapjes së re.</summary>
    (string Wall, P2 At)? TypedOpening()
    {
        if (NewAt is not { } n || Lv.Get(n.Wall) is not { } w || !double.TryParse(Typed.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var cm)) return null;
        double u = PlanOpenings.Local(w.E, n.At).X, h = NewOpening.Width / 2;
        var c = PlanOpenings.Clear(PlanOpenings.Obstacles(S.Live, w.E, Level.Elev + 500, null, S.Name), u - h, u + h);
        return (n.Wall, PlanOpenings.At(w.E, Math.Abs(c.Left) <= Math.Abs(c.Right) ? u - c.Left + cm * 10 : u + c.Right - cm * 10));
    }

    void OpeningGhost()
    {
        var at = Typed.Length > 0 ? TypedOpening() ?? NewAt : NewAt;
        if (at is { } n && Lv.Get(n.Wall) is { } w) OpeningShape(w, PlanOpenings.Local(w.E, n.At).X, NewOpening.Width, null);
    }

    /// <summary>Hapja në vendin e ri dhe largësitë e saj në të dy anët.</summary>
    void OpeningShape(PlanEl w, double u, double width, Opening? but)
    {
        double u0 = u - width / 2, u1 = u + width / 2, v = w.E.B / 2 + 250; GhostPoly.AddRange(PlanOpenings.Band(w.E, u0, u1));
        var c = PlanOpenings.Clear(PlanOpenings.Obstacles(S.Live, w.E, Level.Elev + 500, but, S.Name), u0, u1);
        GhostDims.Add((PlanOpenings.At(w.E, u0 - c.Left, v), PlanOpenings.At(w.E, u0, v), Cm(c.Left)));
        GhostDims.Add((PlanOpenings.At(w.E, u1, v), PlanOpenings.At(w.E, u1 + c.Right, v), Cm(c.Right)));
        GhostDims.Add((PlanOpenings.At(w.E, u0, v), PlanOpenings.At(w.E, u1, v), Cm(width)));
    }

    void OpeningClick()
    {
        if (NewAt is not { } n || Lv.Get(n.Wall) is not { } w) { Message = "Hapja: kliko mbi një mur"; Update(); return; }
        if (OpeningAsk && OpeningAsked is { } ask) { ask(InfoOf(w, null, n.At, Copy(NewOpening))); return; }
        AddOpening(n.Wall, n.At, NewOpening); Update();
    }

    static OpeningSpec Copy(OpeningSpec s) => new() { Width = s.Width, Sill = s.Sill, Head = s.Head, Kind = s.Kind };
    double HeightAt(PlanEl w) => PlanOpenings.Floors(S.Live, w.E).FirstOrDefault(f => f.L == Level || f.L.Id == Level.Id) is { L: not null } f ? f.Z1 - Level.Elev : 0;
    OpeningInfo InfoOf(PlanEl w, Opening? was, P2 at, OpeningSpec s) => new() { Wall = w, Was = was, At = at, Spec = s, H = HeightAt(w) };

    /// <summary>Hapja e zgjedhur për panelin dhe dritaren.</summary>
    public OpeningInfo? OpeningOf()
    {
        if (SelOpening is not { } o || Lv.OpeningAt(o.At) is not { } x) return null;
        var op = x.El.E.Openings[x.Index]; double z = PlanOpenings.BaseOf(x.El.E) - Level.Elev;
        return InfoOf(x.El, op, x.At, new OpeningSpec { Width = op.Width, Sill = x.Sill, Head = z + op.Head, Kind = op.Kind });
    }
    /// <summary>Hap dritaren e hapjes së zgjedhur (klik i dyfishtë, butoni).</summary>
    public void AskOpening() { if (OpeningOf() is { } i) OpeningAsked?.Invoke(i); }

    /// <summary>Largësitë e lira anash hapjes për këtë vend dhe gjerësi (mm) dhe nga çfarë maten.</summary>
    public (double Left, string LeftOf, double Right, string RightOf) Clear(OpeningInfo i) =>
        PlanOpenings.Clear(PlanOpenings.Obstacles(S.Live, i.Wall.E, Level.Elev + 500, i.Was, S.Name), i.U - i.Spec.Width / 2, i.U + i.Spec.Width / 2);
    /// <summary>Kolonat, muret dhe hapjet e tjera përgjatë murit, për pamjen e dritares.</summary>
    public List<(double A, double B, string What, Element? E)> Around(OpeningInfo i) => PlanOpenings.Obstacles(S.Live, i.Wall.E, Level.Elev + 500, i.Was, S.Name);
    /// <summary>Pse nuk vihet kështu (null = në rregull) dhe vërejtjet e saj.</summary>
    public (string? Error, List<(string What, string Value, Impact I)> Notes) Verify(OpeningInfo i)
    {
        var notes = new List<(string, string, Impact)>();
        return (PlanOpenings.Why(S.Live, i.Wall.E, Level, Level.Elev + i.H, i.U, i.Spec, i.Was, S.Name, (a, b, c) => notes.Add((a, b, c))), notes);
    }

    /// <summary>Vë një hapje në mur, me qendrën te pika (e projektuar mbi mur).</summary>
    public bool AddOpening(string wall, P2 at, OpeningSpec s)
    {
        if (Lv.Get(wall) is not { Cat: Cat.Wall } w) { Message = "Zgjidh një mur"; return false; }
        var q = PlanOpenings.At(w.E, PlanOpenings.Local(w.E, at).X); var op = OpeningOp(PlanKinds.Opening, wall, q, $"+ hapje {s.Text} në {S.Name(w.E)}"); op.Open = Copy(s);
        return Do(new[] { op });
    }

    /// <summary>Ndryshon hapjen e zgjedhur: përmasat dhe qendra e re (null = pa ndryshim).</summary>
    public bool SetOpening(OpeningSpec? s, P2? at = null)
    {
        if (SelOpening is not { } o || Lv.Get(o.Wall) is not { } w) { Message = "Zgjidh hapjen"; return false; }
        Cancel(); Tool = PlanTool.Select;
        var v = at is { } q ? q - o.At : default; var op = OpeningMove(o, v); if (s is not null) { op.Open = Copy(s); op.Text = $"Hapja në {S.Name(w.E)} → {s.Text}" + (v.Len > 0.5 ? $", {op.Text[(op.Text.IndexOf('→') + 2)..]}" : ""); }
        return Do(new[] { op });
    }

    public bool DeleteOpening()
    {
        if (SelOpening is not { } o || Lv.Get(o.Wall) is not { } w) return false;
        Cancel(); Tool = PlanTool.Select;
        var op = OpeningOp(PlanKinds.OpeningDelete, o.Wall, o.At, $"− hapja në {S.Name(w.E)}"); op.Up0 = o.Sill; return Do(new[] { op });
    }

    /// <summary>Zgjedh hapjen e një muri te kjo pikë (mjeti edit_plan).</summary>
    public bool SelectOpening(P2 at)
    {
        if (Lv.OpeningAt(at) is not { } x) return false;
        Sel.Clear(); SelHole = null; SelOpening = (x.El.Id, x.At, x.Sill); Changed?.Invoke(); return true;
    }

    // ================================================================= matja

    /// <summary>Matja e mbaruar: mbetet në ekran deri te matja tjetër ose Esc.</summary>
    public MeasureResult? Measured { get; private set; }

    void MeasureClick(double tol)
    {
        if (Points.Count == 0) Measured = null;
        if (Points.Count > 2 && (Cursor - Points[0]).Len < tol && Tool == PlanTool.Area) { MeasureEnd(); return; }
        // klikimi i dytë në të njëjtën pikë e mbaron vijën
        if (Points.Count > 1 && (Cursor - Points[^1]).Len < 1) { MeasureEnd(); return; }
        if (Points.Count == 0 || (Cursor - Points[^1]).Len >= 1) Points.Add(Cursor);
    }

    void MeasureEnd()
    {
        bool area = Tool == PlanTool.Area;
        if (Points.Count >= (area ? 3 : 2)) Measured = new MeasureResult(Points.ToList(), area, MeasureOf(Points, area));
        Points.Clear(); GhostPoly.Clear();
    }

    /// <summary>Matja siç është tani: e mbaruara, ose ajo që po bëhet deri te kursori.</summary>
    public string MeasureNow => Tool is PlanTool.Measure or PlanTool.Area && Points.Count > 0 ? MeasureText(Cursor) : Measured?.Text ?? "–";

    string MeasureText(P2 cur) { var l = Points.ToList(); if ((cur - l[^1]).Len >= 1) l.Add(cur); return MeasureOf(l, Tool == PlanTool.Area); }

    /// <summary>"6.40 m = 4.00 + 2.40" ose "24.00 m², perimetri 20.00 m".</summary>
    public static string MeasureOf(IReadOnlyList<P2> p, bool area)
    {
        static string M(double mm) => Num.F(mm / 1000, "0.00");
        var s = Enumerable.Range(1, Math.Max(0, p.Count - 1)).Select(i => (p[i] - p[i - 1]).Len).ToList();
        if (area) return p.Count < 3 ? $"{M(s.Sum())} m" : $"{Num.F(Math.Abs(Geo.Area(p.ToList())) / 1e6, "0.00")} m², perimetri {M(s.Sum() + (p[0] - p[^1]).Len)} m";
        if (s.Count == 1) { var d = p[1] - p[0]; return $"{M(s[0])} m" + (Math.Abs(d.X) > 1 && Math.Abs(d.Y) > 1 ? $" (x {M(Math.Abs(d.X))}, y {M(Math.Abs(d.Y))})" : ""); }
        return $"{M(s.Sum())} m = {string.Join(" + ", s.Select(M))}";
    }

    /// <summary>Mat pikat e dhëna, pa maus.</summary>
    public string Measure(IReadOnlyList<P2> pts, bool area) { Measured = new MeasureResult(pts.ToList(), area, MeasureOf(pts, area)); Changed?.Invoke(); return Measured.Text; }
}
