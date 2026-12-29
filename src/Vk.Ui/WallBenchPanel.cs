using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Paneli djathtas i skedës "Armimi" të murit: verdikti i katit, koloncina e zgjedhur me rreshtat dhe stafat, rrjeta e trupit, hekuri
/// rreth hapjes, shufra e vizatuar, kontrolli live dhe kthimi te armimi i programit.
/// </summary>
sealed class WallBenchPanel : BenchPanel
{
    WallBench? _b; static readonly Color Blue = Color.FromRgb(21, 101, 192);

    /// <param name="fields">Vlerat e programit që nuk vizatohen (NEd te baza) dhe ato të vendosura më parë me dorë.</param>
    public WallBenchPanel(EditorView fields, UIElement reset) : base("Vlerat e programit për gjithë murin", fields, reset) => Note.Text = "Programi e armon murin me këto vlera; ndryshimet te vizatimi hyjnë mbi to.";

    public void Show(WallBench? b)
    {
        if (_b is not null) _b.Changed -= Queue; _b = b; if (b is not null) b.Changed += Queue; Fill();
    }
    protected override string? Lock => _b?.Locked;
    protected override void Build()
    {
        if (_b is not { } b) return; Head($"{b.Mark} · {b.St.BaseName}", $"L={Num.Cm(b.L.Lw)} · t={Num.Cm(b.St.T)} · h={Num.Cm(b.St.Height)}{(b.S.Where.Length > 0 ? " · " + b.S.Where : "")}", b.Check(b.I), b.Steel(b.I).PerM3, b.NoForces ? EditView.NoForcesText : "");
        if (b.Selected is { } bar) BarCard(b, bar); if (b.Hole >= 0 && b.Hole < b.Holes.Count) HoleCard(b, b.Holes[b.Hole]); if (b.Zone is { } z) ZoneCard(b, z); if (b.L.Zones.Count > 0) HoopCard(b); MeshCard(b); Checks(b.Check(b.I).Lines, "Kati nuk ka armim."); Own(b);
    }

    static IEnumerable<int> With(int now, params int[] l) => l.Append(now).Where(d => d > 0).Distinct().OrderBy(d => d);
    UIElement Dias(string id, int now, IEnumerable<int> l, Action<int> set) => Chips(l.Select(d => ($"Ø{d}", $"{id}{d}", d == now, (Action)(() => set(d)))).ToArray());
    static StackPanel Foot(params UIElement[] e) { var p = Line(e); p.Margin = new Thickness(0, 6, 0, 0); return p; }

    // ================================================================= rrjeta

    void MeshCard(WallBench b)
    {
        var c = Card("Rrjeta e trupit", b.HandMesh ? "me dorë" : "", b.Mesh != ' ' ? Blue : null); bool earth = b.Pl.Earth != 0;
        c.Children.Add(Ui.Row(earth ? "Vert. brenda" : "Vertikale", Dias("rrjetaV", b.DiaV(), With(b.DiaV(), 10, 12, 14, 16), d => b.SetMesh(dia: d)), null, LabelW)); if (earth) c.Children.Add(Ui.Row("Vert. nga dheu", Dias("rrjetaD", b.DiaV(true), With(b.DiaV(true), 10, 12, 14, 16, 20), d => b.SetMesh(dia: d, earth: true)), null, LabelW));
        c.Children.Add(Ui.Row("çdo", Line(Num0("rrjetaVHapi", b.StepV, v => b.SetMesh(step: v)), Unit("cm")), null, LabelW)); c.Children.Add(Ui.Row("Horizontale", Dias("rrjetaH", b.DiaH, With(b.DiaH, 8, 10, 12, 14), d => b.SetHor(dia: d)), null, LabelW)); c.Children.Add(Ui.Row("çdo", Line(Num0("rrjetaHHapi", b.StepH, v => b.SetHor(step: v)), Unit("cm")), null, LabelW));
    }

    // ================================================================= koloncina dhe stafat

    void ZoneCard(WallBench b, Vk.Core.Rules.WallZone z)
    {
        var c = Card("Koloncina " + b.ZoneName(z), b.ZoneText(z), b.Row >= 0 || b.Link >= 0 ? Blue : null); int n = b.Rows().Count; var (gap, max) = b.Held();
        c.Children.Add(Ui.Row("Shufrat", Spin("kolonc", n, k => b.SetRows(k), $"{2 * n}Ø{b.DiaE}"), Ui.T($"{n} rreshta", 11.5, false, Ui.Sub, new Thickness(2, 0, 0, 3)), LabelW)); if (z.Lc > 0) c.Children.Add(Ui.Row("Gjatësia lc", Line(Num0("koloncLc", z.Lc, v => b.SetZoneLength(v)), Unit("cm")), null, LabelW));
        if (gap > 0) c.Children.Add(Ui.Row("Të mbajtur", Ui.T(b.Strict ? $"çdo {Num.Cm5(gap)} cm (kufiri {Num.Cm(max)} cm)" : $"çdo {Num.Cm5(gap)} cm", 12, false, !b.Strict ? Ui.Ink : gap <= max + 5 ? Ui.Green : Ui.Red), null, LabelW));
        var f = Foot(); if (b.Row >= 0 && !b.Fixed(b.Row)) f.Children.Add(Btn("Hiq rreshtin", "koloncRreshti", false, () => b.DeleteRow(b.Row), "Del")); if (b.Link >= 0) f.Children.Add(Btn("Hiq stafën", "koloncStafa", false, () => b.DeleteLink(b.Link), "Del")); if (b.CanDelete(z)) f.Children.Add(Btn("Hiq koloncinën", "koloncFshi", false, () => b.DeleteZone())); if (f.Children.Count > 0) c.Children.Add(f);
        if (b.HandZone && !(z.Added && b.CanDelete(z))) c.Children.Add(Link("Kthe koloncinën te ajo e programit", "ktheKoloncinen", () => b.ResetZone()));
    }

    void HoopCard(WallBench b)
    {
        var c = Card("Të gjitha koloncinat e katit", b.HandHoops ? "me dorë" : "", b.Comb >= 0 ? Blue : null); var s = b.Steps; bool one = s.Bot >= b.Free - 60 && s.Top < 1;
        c.Children.Add(Ui.Row("Shufrat", Dias("skajet", b.DiaE, With(b.DiaE, 12, 14, 16, 18, 20), d => b.SetEnd(d)), null, LabelW)); c.Children.Add(Ui.Row("Stafat", Dias("stafatO", b.DiaS, With(b.DiaS, 8, 10, 12), d => b.SetHoop(d)), null, LabelW));
        c.Children.Add(Ui.Row(one ? "Çdo" : "Te skajet", Line(Num0("stafatS1", s.S1, v => b.SetStep(true, v)), Unit(one ? "cm në gjithë katin" : "cm")), null, LabelW)); if (one) return;
        c.Children.Add(Ui.Row("Në mes", Line(Num0("stafatS2", s.S2, v => b.SetStep(false, v)), Unit("cm")), null, LabelW));
        c.Children.Add(Ui.Row("Zona poshtë", Line(Num0("stafatBot", Math.Max(0, s.Bot), v => b.SetLength(true, v)), Unit("lart"), Gap(Num0("stafatTop", Math.Max(0, s.Top), v => b.SetLength(false, v))), Unit("cm")), null, LabelW));
    }
    static FrameworkElement Gap(FrameworkElement e) { e.Margin = new Thickness(6, 0, 0, 0); return e; }

    // ================================================================= hapja

    void HoleCard(WallBench b, WallHole h)
    {
        var c = Card($"{(h.Door ? "Dera" : "Dritarja")} {h.Size}", h.Hand ? "me dorë" : "", Blue);
        if (h.Door && !h.Lintel) { c.Children.Add(Wrap("Mbi këtë derë nuk ka vend për arkitër.", Ui.Sub)); return; }
        void Beam()
        {
            c.Children.Add(Ui.Row("Arkitra", Spin("arkitra", h.Bars, k => b.SetLintel(bars: k), $"{h.Bars}+{h.Bars}"), Ui.T("poshtë + sipër", 11.5, false, Ui.Sub, new Thickness(2, 0, 0, 3)), LabelW)); c.Children.Add(Ui.Row("Shufrat", Dias("arkitraO", h.BarDia, With(h.BarDia, 12, 14, 16, 18, 20), d => b.SetLintel(dia: d)), null, LabelW));
            c.Children.Add(Ui.Row("Stafat", Dias("arkitraS", h.Hoop, With(h.Hoop, 8, 10, 12), d => b.SetLintel(hoop: d)), null, LabelW)); c.Children.Add(Ui.Row("çdo", Line(Num0("arkitraHapi", h.Step, v => b.SetLintel(step: v)), Unit("cm")), null, LabelW));
        }
        if (h.Door) Beam();
        else
        {
            c.Children.Add(Ui.Row("Në çdo anë", Spin("hapja", h.N, k => b.SetHole(n: k)), Ui.T("shufra anash, sipër, poshtë", 11.5, false, Ui.Sub, new Thickness(2, 0, 0, 3)), LabelW)); if (h.N > 0) c.Children.Add(Ui.Row("Diametri", Dias("hapjaO", h.Dia, With(h.Dia, 10, 12, 14, 16, 20), d => b.SetHole(dia: d)), null, LabelW));
            c.Children.Add(Ui.Row("Diagonale", Chips(new[] { 0 }.Concat(With(h.Diag, 10, 12, 14, 16)).Select(d => (d == 0 ? "pa" : $"Ø{d}", $"hapjaD{d}", d == h.Diag, (Action)(() => b.SetHole(diag: d)))).ToArray()), null, LabelW));
            if (h.Beam) Beam(); else if (h.Lintel) c.Children.Add(Link("Vendos arkitër me stafa mbi dritare", "dritaraArkitra", () => b.SetLintel(bars: h.Bars)));
        }
        if (h.Hand) c.Children.Add(Link("Kthe hapjen te hekuri i programit", "ktheHapjen", () => b.ResetHole()));
    }

    // ================================================================= shufra e vizatuar

    void BarCard(WallBench b, Vk.Core.Rules.HandWallBar x)
    {
        var c = Card("Shufra e vizatuar", b.BarText(x), Blue); c.Children.Add(Ui.Row("Diametri", Dias("murShufraO", x.Dia, With(x.Dia, 8, 10, 12, 14, 16, 18, 20, 25), d => b.SetBarDia(d)), null, LabelW));
        c.Children.Add(Ui.Row("Copa", Spin("murShufra", x.Count, k => b.SetBarCount(k)), null, LabelW)); if (x.Count > 1) c.Children.Add(Ui.Row("çdo", Line(Num0("murShufraHapi", x.Step, v => b.SetBarStep(v)), Unit("cm")), null, LabelW));
        c.Children.Add(Ui.Row("Gjatësia", Line(Num0("murShufraL", b.LengthOf(x), v => b.SetBarLength(v)), Unit("cm, bashkë me kthimet")), null, LabelW));
        foreach (var (name, end, on) in new[] { ("Fillimi", false, x.Hook0), ("Fundi", true, x.Hook1) }) c.Children.Add(Ui.Row(name, Chips(("drejt", $"murSkaji{(end ? 1 : 0)}drejt", !on, () => b.SetBarHook(end, false)), ("90°", $"murSkaji{(end ? 1 : 0)}90", on, () => b.SetBarHook(end, true))), null, LabelW));
        c.Children.Add(Ui.Row("Faqja", Chips(new[] { 0, -1, 1 }.Select(f => (b.FaceName(f).Replace("faqja ", "").Replace("në të dy faqet", "të dyja"), $"murFaqja{f + 1}", x.Face == f, (Action)(() => b.SetBarFace(f)))).ToArray()), null, LabelW));
        c.Children.Add(Foot(Btn("Fshije", "murShufraFshi", false, () => b.DeleteBar(), "Del"), Btn("Zgjidh tjetër", "murShufraLer", false, () => b.Escape(), "Esc")));
    }

    // ================================================================= me dorë

    /// <summary>Çfarë është ndryshuar me dorë dhe kthimi te armimi i programit.</summary>
    void Own(WallBench b)
    {
        bool many = b.WholeWall && b.Pl.Levels.Count > 1; if (!(many ? Enumerable.Range(0, b.Pl.Levels.Count).Any(b.HandAt) : b.HandAt(b.I))) return; var c = Card("Me dorë", "", Color.FromRgb(240, 210, 170));
        var what = new List<string>(); if (b.HandMesh) what.Add("rrjeta"); if (b.HandHoops) what.Add("Ø dhe stafat e koloncinave"); if (b.Hand is { } h) { if (h.Bounds.Count > 0) what.Add($"{h.Bounds.Count} koloncin{(h.Bounds.Count == 1 ? "ë" : "a")}"); if (h.Openings.Count > 0) what.Add("hekuri i hapjeve"); if (h.Bars.Count > 0) what.Add($"{h.Bars.Count} vizatim{(h.Bars.Count == 1 ? "" : "e")} shufrash"); }
        c.Children.Add(Wrap(many ? "Armimin e disa kateve të këtij muri e ke ndryshuar ti." : $"Te ky kat i ke caktuar ti: {string.Join(", ", what)}.", Ui.Sub, 11.5));
        if (b.HandMesh) c.Children.Add(Link("Kthe rrjetën", "ktheRrjeten", () => b.ResetMesh())); if (b.HandHoops) c.Children.Add(Link("Kthe Ø dhe stafat e koloncinave", "ktheStafatMurit", () => b.ResetHoops())); c.Children.Add(Link(many ? "Kthe gjithë murin te armimi i programit" : "Kthe katin te armimi i programit", "ktheKatin", () => b.ResetStorey()));
    }
}
