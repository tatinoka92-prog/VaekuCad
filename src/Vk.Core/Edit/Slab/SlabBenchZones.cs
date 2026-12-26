using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// Zonat e radierit dhe të soletës pa trarë te tavolina: kufiri ku ndryshon drejtimi i rrjetës propozohet nga <see cref="SlabZones"/>;
/// këtu zgjidhet, zhvendoset, thyhet, vizatohet i ri ose hiqet. Kufijtë e lëvizur mbahen te <see cref="HandSlab.Cuts"/>.
/// </summary>
public sealed partial class SlabBench
{
    int _cut = -1; List<P2>? _line;
    /// <summary>Kufiri i zgjedhur te plani; −1 = asnjë.</summary>
    public int Cut => _cut >= 0 && _cut < Fd.Cuts.Count ? _cut : -1;
    /// <summary>Soletat që ndahen në zona: radieri dhe ato pa trarë (te të tjerat çdo fushë ka drejtimin e vet).</summary>
    public bool Zonable(PlanSheet.SlabEl s) => s.Kind == SlabKind.Raft || Fd.Panels.Any(p => p.P.S == s && p.Flat);
    public bool CanZone => Zonable(S);
    public List<SlabCut> CutsHere => Fd.Cuts.Where(c => c.Slab == S).ToList();
    /// <summary>Zonat e pllakës së hapur: paneli, sipërfaqja (m²) dhe këndi i rrjetës.</summary>
    public List<(int Panel, double M2, double Ang)> Zones => Fd.Panels.Select((p, i) => (p, i)).Where(x => x.p.P.S == S).Select(x => (x.i, x.p.A.Cells.Count * x.p.A.G * x.p.A.G / 1e6, SlabZones.Quarter(SlabHand.Deg(x.p.W[0])))).ToList();
    /// <summary>Pllaka mban një rrjetë të vetme, me vendim të inxhinierit.</summary>
    public bool OneAngle => HandCuts is { Count: 0 };
    public bool HandZones => HandCuts is not null;
    List<List<P2>>? HandCuts => _hands.FirstOrDefault(h => h.Key == S.Id)?.Cuts;

    /// <summary>Kufijtë e rinj të pllakës; ruhen ashtu si e presin konturën (një vijë mund të presë dy krahë).</summary>
    bool PutCuts(string what, PlanSheet.SlabEl s, List<List<P2>>? cuts, Func<List<HandSlab>, string?>? more = null) => Do(what, next =>
    {
        if (cuts is not null)
        {
            var got = SlabZones.Of(s, Array.Empty<PlanSheet.CutEl>(), Array.Empty<Grid>(), cuts).Cuts; if (got.Count < cuts.Count) return "Kufiri duhet ta presë pllakën nga njëri skaj te tjetri.";
            cuts = got.Select(q => q.Select(v => new P2(Math.Round(v.X, 1), Math.Round(v.Y, 1))).ToList()).ToList();
        }
        For(next, s).Cuts = cuts; return more?.Invoke(next);
    });
    static string Many2(int n) => n == 1 ? "1 zonë" : $"{n} zona";
    List<List<P2>> Lines(PlanSheet.SlabEl s) => Fd.Cuts.Where(c => c.Slab == s).Select(c => c.Pts.ToList()).ToList();
    bool Fitting(string what, PlanSheet.SlabEl s, List<List<P2>>? cuts)
    {
        if (!PutCuts(what, s, cuts)) return false; S = s; Lock(); Message = $"{what} · {Many2(Zones.Count)} · {Verdict()}"; Changed?.Invoke(); return true;
    }

    /// <summary>"Një kënd i vetëm": pllaka mbetet pa ndarje; përndryshe kthehet propozimi i programit.</summary>
    public bool SetOneAngle(bool on) { _cut = -1; Panel = -1; return Fitting(on ? "Një rrjetë për gjithë pllakën" : "Zonat sipas akseve", S, on ? new() : null); }
    public bool ResetZones() => !HandZones ? Say("Zonat janë ato të programit.") : SetOneAngle(false);
    public bool DeleteCut()
    {
        if (Cut < 0) return Say("Zgjidh një kufi zonash."); var c = Fd.Cuts[Cut]; var rest = Lines(c.Slab); rest.RemoveAt(Fd.Cuts.Where(x => x.Slab == c.Slab).ToList().IndexOf(c)); _cut = -1; Panel = -1; return Fitting("Zonat u bashkuan", c.Slab, rest);
    }
    /// <summary>Largësia (mm) e kufirit të drejtë nga aksi paralel më i afërt, me emrin e aksit; null kur nuk ka aks paralel ose vija është e thyer.</summary>
    public (string Axis, double D)? CutOff => Cut < 0 || Fd.Cuts[Cut].Pts is not { Count: 2 } q ? null : Beside(q[0], (q[1] - q[0]).Unit) is { Name: { Length: > 0 } n } a ? (n, a.D) : null;
    /// <summary>Nga cila anë e aksit bie kufiri: "cm lart", "cm majtas"…</summary>
    public string CutSide { get { if (CutOff is not { } o) return "cm"; var u = (Fd.Cuts[Cut].Pts[1] - Fd.Cuts[Cut].Pts[0]).Unit; return "cm " + (Math.Abs(u.X) >= Math.Abs(u.Y) ? o.D > 0 ? "lart" : "poshtë" : o.D > 0 ? "djathtas" : "majtas"); } }
    public bool SetCutOff(double d)
    {
        if (CutOff is not { } o) return Say("Zgjidh një kufi paralel me një aks."); var c = Fd.Cuts[Cut]; var u = (c.Pts[1] - c.Pts[0]).Unit; var b = Beside(c.Pts[0], u); return Moved(c.Pts.Select(q => q + b.N * (d - o.D)).ToList(), $"Kufiri {Num.Cm(Math.Abs(d))} cm nga aksi {o.Axis}");
    }
    /// <summary>Aksi i drejtë paralel më afër pikës; N = normalja nga aksi (lart ose djathtas), D = largësia me shenjë.</summary>
    (string Name, double D, P2 N) Beside(P2 q, P2 u)
    {
        var n = u.Perp; if (n.Y < -1e-6 || Math.Abs(n.Y) <= 1e-6 && n.X < 0) n *= -1;
        return P.Grids.Where(g => g.C is null && (g.Tower.Length == 0 || Fl.Tower.Length == 0 || g.Tower == Fl.Tower) && Math.Abs((g.B - g.A).Unit.Cross(u)) < 0.003).Select(g => (g.Name, D: (q - g.A).Dot(n), N: n)).OrderBy(x => Math.Abs(x.D)).FirstOrDefault();
    }
    bool Moved(List<P2> pts, string what)
    {
        var c = Fd.Cuts[Cut]; var all = Lines(c.Slab); int k = Fd.Cuts.Where(x => x.Slab == c.Slab).ToList().IndexOf(c); all[k] = pts; var mid = pts[pts.Count / 2] * 0.5 + pts[(pts.Count - 1) / 2] * 0.5; if (!Fitting(what, c.Slab, all)) return false; _cut = CutNear(mid, double.MaxValue); Changed?.Invoke(); return true;
    }

    // ------------------------------------------------------------------ miu

    static double Off(IReadOnlyList<P2> line, P2 q) { double d = double.MaxValue; for (int i = 1; i < line.Count; i++) d = Math.Min(d, Geo.DistToSeg(q, line[i - 1], line[i])); return d; }
    int CutNear(P2 q, double tol) { int k = -1; for (int i = 0; i < Fd.Cuts.Count; i++) { double d = Off(Fd.Cuts[i].Pts, q); if (d <= tol) { tol = d; k = i; } } return k; }
    void PickCut(int i) { _sel.Clear(); Panel = -1; _cut = i; S = Fd.Cuts[i].Slab; Lock(); Message = ""; Version++; Changed?.Invoke(); }
    /// <summary>Kapëset e kufirit të zgjedhur: kulmet dhe meset e pjesëve.</summary>
    List<(string Kind, P2 At)> CutGrips()
    {
        var res = new List<(string, P2)>(); if (Cut < 0) return res; var q = Fd.Cuts[Cut].Pts; for (int i = 0; i < q.Count; i++) res.Add(($"kufi:v{i}", q[i])); for (int i = 1; i < q.Count; i++) if ((q[i] - q[i - 1]).Len > 600) res.Add(($"kufi:s{i}", (q[i] + q[i - 1]) / 2)); return res;
    }
    /// <summary>Tërheqja e kufirit: një kulm shkon te miu; një pjesë zhvendoset paralel, e kapur në 10 cm nga aksi (Shift e thyen vijën aty).</summary>
    void DragCut(string g, P2 q, double tol, bool shift)
    {
        var was = Fd.Cuts[_cut].Pts; var l = was.ToList(); int i = int.Parse(g[6..]); _snap = "";
        if (g[5] == 'v') { l[i] = Snap(q, tol, false); if (i == 0 || i == l.Count - 1) { var near = l[i == 0 ? 1 : ^2]; foreach (var w in Way(near, l[i])) if (Math.Abs((q - near).Cross(w)) < tol * 1.5) { l[i] = near + w * (q - near).Dot(w); _snap = "sipas aksit"; } } }
        else if (shift) l.Insert(i, Snap(q, tol, false));
        else
        {
            var u = (was[i] - was[i - 1]).Unit; var a = Beside(was[i], u); double d; P2 n;
            if (a.Name is { Length: > 0 }) { n = a.N; double to = a.D + (q - _from).Dot(n); var b = Beside(was[i] + n * (to - a.D), u); double off = to - a.D; double nd = Num.Round(b.D, 100); if (Math.Abs(b.D) < tol) nd = 0; d = off + nd - b.D; _snap = nd == 0 ? $"mbi aksin {b.Name}" : $"{Num.Cm(Math.Abs(nd))} cm nga aksi {b.Name}"; }
            else { n = u.Perp; d = Num.Round((q - _from).Dot(n), 100); _snap = $"{Num.Cm(Math.Abs(d))} cm"; }
            l[i - 1] += n * d; l[i] += n * d;
        }
        _line = l; _at = q;
    }
    /// <summary>Drejtimet e akseve dhe të rrjetave pranë pikës.</summary>
    IEnumerable<P2> Way(P2 from, P2 to) => Dirs(from).Concat(Dirs(to)).Concat(P.Grids.Where(g => g.C is null).Select(g => (g.B - g.A).Unit)).DistinctBy(w => Math.Round(SlabHand.Deg(w), 1));
    bool EndCut(List<P2>? line, string what) => line is null || line.Count < 2 ? false : Moved(line, what);

    // ------------------------------------------------------------------ mjeti "Zonë"

    /// <summary>Pika e radhës e kufirit që vizatohet: kapet te kontura; përndryshe sipas akseve nga pika e parë.</summary>
    P2 CutPoint(P2 q, double tol, bool free)
    {
        if (_pts.Count > 0 && !free && (q - _pts[^1]).Len > 1)
        {
            // paralel me një aks: edhe te kontura mbetet vija e drejtë, deri aty ku e pret
            var o = _pts[^1]; var v = (q - o).Unit;
            if (Way(o, q).Select(w => w.Dot(v) < 0 ? w * -1 : w).Where(w => Math.Abs(v.Cross(w)) < Math.Sin(6 * Math.PI / 180)).OrderBy(w => Math.Abs(v.Cross(w))).Select(w => (P2?)w).FirstOrDefault() is { } u)
            {
                double len = (q - o).Dot(u); var rim = Fl.Slabs.Where(Zonable).SelectMany(s => PlanSheet.RayAll(s.Outer, o + u, u)).Where(h => Math.Abs((h - o).Dot(u) - len) < Math.Max(tol * 2, 500) && (h - o).Len > 300).OrderBy(h => Math.Abs((h - o).Dot(u) - len)).Select(h => (P2?)h).FirstOrDefault();
                _snap = rim is null ? "sipas aksit" : "sipas aksit, te skaji"; return rim ?? o + u * Num.Round(len, 50);
            }
        }
        return Snap(q, tol, free);
    }
    PlanSheet.SlabEl? ZoneSlab(P2 q) => Fl.Slabs.Where(Zonable).Where(s => Geo.Inside(s.Outer, q) || Geo.DistToPoly(s.Outer, q) < 3000).OrderBy(s => Geo.Inside(s.Outer, q) ? 0 : 1).ThenBy(s => s == S ? 0 : 1).FirstOrDefault();
    bool ClickCut(P2 q, double tol, bool shift)
    {
        var p = CutPoint(q, tol, shift); if (_pts.Count > 0 && (p - _pts[^1]).Len < 300) return false;
        if (_pts.Count > 0 && ZoneSlab((_pts[0] + p) / 2) is null) return Say("Vetëm radieri dhe soletat pa trarë ndahen në zona."); _pts.Add(p); _snap = "";
        // vija doli te skaji ose jashtë pllakës: mbaroi
        if (_pts.Count >= 2 && ZoneSlab((_pts[0] + _pts[1]) / 2) is { } s && (!Geo.Inside(s.Outer, p) || Geo.DistToPoly(s.Outer, p) < 60)) return FinishCut(); Changed?.Invoke(); return true;
    }
    bool FinishCut()
    {
        if (_pts.Count < 2 || ZoneSlab((_pts[0] + _pts[1]) / 2) is not { } s) return false; var line = _pts.ToList(); var all = Lines(s); all.Add(line); Cancel(); if (!Fitting("Kufiri i ri", s, all)) return false; _tool = SlabTool.Select; _cut = CutNear((line[0] + line[1]) / 2, double.MaxValue); Changed?.Invoke(); return true;
    }
}
