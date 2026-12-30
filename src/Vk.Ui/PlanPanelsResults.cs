using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Grid = System.Windows.Controls.Grid;
using Path = System.IO.Path;

namespace Vk.Ui;

/// <summary>
/// Hapi 6 "Rezultatet": forcat kthehen nga MIDAS te të njëjtat elemente, ndërtesa ngjyroset sipas shfrytëzimit, dhe seksioni që nuk
/// mjafton ndryshohet këtu. Pa forca tregohet kontrolli i armimit siç është dhe çfarë mungon për të vazhduar.
/// </summary>
public sealed partial class PlanWindow
{
    /// <summary>Çfarë ngjyroset ose vizatohet: Shfrytëzimi, N, My, Vz, Zhvendosjet.</summary>
    string _show = "Shfrytëzimi";
    /// <summary>Kombinimet e diagramës: "" = të gjitha, SGJK, SIZ; te zhvendosjet boshti X ose Y.</summary>
    string _combo = "", _axis = "X"; bool _allBad, _allNear;
    bool _pulling; bool? _pullOk; string _pullText = ""; System.Threading.CancellationTokenSource? _pullStop; readonly Dictionary<string, (int Done, int Total)> _pulled = new();
    /// <summary>Kontrolli më i keq i çdo elementi; plotësohet bashkë me <see cref="_ck"/>.</summary>
    readonly Dictionary<string, ElementCheck> _worst = new();
    (PlanSession? S, int V, Urim? R, MidasMap? M, (List<string> Changed, int Gone, bool Loads) D) _since;
    /// <summary>Seksioni që provohet te paneli: elementi, përmasat, katet dhe rezultati me forcat e tanishme.</summary>
    (string Id, int V, double B, double H, HashSet<string> Ids)? _try; (string Key, SectionOption O)? _tried; string _tryRun = ""; bool _tryAlike;

    static readonly Color Band1 = Color.FromRgb(127, 184, 143), Band2 = Color.FromRgb(184, 208, 136), Band3 = Color.FromRgb(232, 154, 44), Band4 = Color.FromRgb(200, 36, 36), NoForce = Color.FromRgb(208, 210, 212), Ghost = Color.FromArgb(38, 150, 156, 164);
    static Color BandOf(double u) => u <= 0.6 ? Band1 : u <= 0.9 ? Band2 : u <= 1.0005 ? Band3 : Band4;
    static string Pct(double u) => u >= 9.985 ? "> 999 %" : $"{Math.Round(100 * u):0} %";

    MidasForces? Forces => _s.Live.Results;
    MidasMap? MapNow() => _map = MidasMap.Load(Session.Folder) ?? (Session.Folder is null ? _map : null);

    /// <summary>Ngjyra e një elementi te "Shfrytëzimi"; null = nuk ka kontroll.</summary>
    Color? TintOf(string id)
    {
        if (!_worst.TryGetValue(id, out var c)) return null; if (c.Status == Status.Fail && (c.Each is null || c.UseOf(id) > 1.0005 || c.Shown.U <= 1)) return Band4; if (c.Status == Status.NoRebar) return NoForce; return c.UseOf(id) is > 0 and var u && Forces is not null ? BandOf(Math.Min(u, 1)) : NoForce;
    }

    /// <summary>Themeli që nuk mbulon asgjë (radieri, i veçuari, koka, pilota) ngjyroset i plotë te 3D; soleta dhe shkalla të tejdukshme, që të shihen kolonat dhe trarët.</summary>
    static bool Solid(Element e) => e.Cat == Cat.Foundation;
    /// <summary>Te plani: sipërfaqet me një ngjyrë të lehtë nën vijat e tyre; soleta që nuk është pranë kufirit mbetet e bardhë.</summary>
    static Color Flat(Element e, Color c) => c == NoForce ? default : Color.FromArgb(c == Band4 || c == Band3 ? (byte)60 : e.Cat == Cat.Foundation ? (byte)70 : (byte)0, c.R, c.G, c.B);

    /// <summary>Ndryshimet e projektit pas dërgimit të fundit te MIDAS.</summary>
    (List<string> Changed, int Gone, bool Loads) Since()
    {
        if (_map is not { } m) return (new(), 0, false); if (ReferenceEquals(_since.S, _s) && _since.V == _s.Version && ReferenceEquals(_since.R, _s.Rules) && ReferenceEquals(_since.M, m)) return _since.D;
        var d = m.Since(_s.Live, _s.Rules); _since = (_s, _s.Version, _s.Rules, m, d); return d;
    }
    int Unsent() { var d = Since(); return d.Changed.Count + d.Gone + (d.Loads ? 1 : 0); }
    string UnsentText() { var d = Since(); return MidasMap.SinceText(d.Changed.Count, d.Gone, d.Loads); }
    /// <summary>Modeli u dërgua përsëri pas forcave që ka projekti.</summary>
    bool NewerSent => _map is { } m && Forces is { } f && m.When > f.Sent.AddSeconds(1);

    // ================================================================= hyrja, dalja, rifreskimi

    void ResultsOn() { MapNow(); _tab = "Rezultati"; _cv.SetCheck(null); ResultPlan(); }
    void ResultsOff() { _cv.Result = null; if (_tab == "Rezultati") _tab = "Gjeometria"; }

    /// <summary>Kontrolli ose forcat ndryshuan: pamja, lista, shiriti dhe butonat.</summary>
    string _picked = "";
    /// <summary>Zgjedhja ndryshoi te plani ose te 3D: rreshti majtas dhe vlerat e planit e ndjekin.</summary>
    void ResultsPicked() { string k = string.Join(",", _ed.Sel); if (k == _picked) return; _picked = k; FillGallery(); if (_seg == "Plani") ResultPlan(); }
    void ResultsNew() { if (_stage != 6 || _closed) return; ModeBar(); _galSeen = ""; FillGallery(); UnderRow(); ResultPlan(); if (_seg == "3D") Draw3D(); RefreshRight(); }

    // ================================================================= plani

    static int CompOf(string show) => show switch { "N" => 0, "My" => 4, "Vz" => 2, _ => -1 };

    void ResultPlan()
    {
        if (_stage != 6) { _cv.Result = null; return; } var areas = new List<(IReadOnlyList<P2>, Color)>(); int comp = CompOf(_show); var values = new Dictionary<string, string>(); var along = new Dictionary<string, string[]>();
        if (comp >= 0 && Forces is not null)
        {
            var here = _ed.Lv.Els.Where(e => !e.Below).Select(e => e.Id).ToHashSet(); var all = ForceDesign.Diagrams(_s.Live, comp, _combo).Where(d => here.Contains(d.E.Id)).ToList(); double max = all.Where(d => d.E.Cat == Cat.Beam).Select(d => d.Peak).DefaultIfEmpty(0).Max(), k = max > 0 ? 900 / max : 0;
            foreach (var d in all)
            {
                if (comp == 0) values[d.E.Id] = ValueText(d, comp); if (d.E.Cat != Cat.Beam) continue; along[d.E.Id] = AlongText(d, comp);
                for (int i = 0; i + 1 < d.At.Length; i += 2)
                {
                    var (a, b) = (d.At[i].XY, d.At[i + 1].XY); if ((b - a).Len < 1) continue; var n = (b - a).Unit.Perp * (comp == 4 ? -1 : 1); if (n.Y < -1e-6 || Math.Abs(n.Y) < 1e-6 && n.X < 0) n = n * -1; if (comp == 4) n = n * -1;
                    foreach (var (c, u, v) in new[] { (Result3D.Plus, Math.Max(0, d.Max[i]), Math.Max(0, d.Max[i + 1])), (Result3D.Minus, Math.Min(0, d.Min[i]), Math.Min(0, d.Min[i + 1])) }) if (Math.Abs(u) + Math.Abs(v) > max * 0.002) areas.Add((new[] { a, b, b + n * (v * k), a + n * (u * k) }, c));
                }
            }
        }
        var drift = _show == "Zhvendosjet" ? DriftUses() : null; var ghost = Color.FromArgb(70, 170, 174, 180);
        _cv.Result = new(id => comp >= 0 ? values.ContainsKey(id) || along.ContainsKey(id) ? Color.FromArgb(150, 205, 208, 212) : null : drift is not null ? drift.TryGetValue(id, out double u) ? BandOf(u) : ghost : TintOf(id) is { } c ? _s.Live.Elements.FirstOrDefault(e => e.Id == id) is { Cat: Cat.Slab or Cat.Foundation or Cat.Stair } e ? Flat(e, c) is { A: > 0 } y ? y : null : c : null,
            id => comp >= 0 ? _ed.Sel.Contains(id) || values.Count <= 40 ? values.GetValueOrDefault(id, "") : "" : drift is not null ? drift.TryGetValue(id, out double w) && (w > 0.9 || _ed.Sel.Contains(id)) ? Pct(w) : "" : TagOf(id), areas) { Along = id => along.GetValueOrDefault(id) };
    }

    /// <summary>Përqindja te elementi: kur nuk kalon, kur është mbi 90 % ose kur është i zgjedhur; çdo pilotë ka ngarkesën e vet.</summary>
    string TagOf(string id)
    {
        if (!_worst.TryGetValue(id, out var x)) return ""; bool own = x.Each is not null; double u = own ? x.UseOf(id) : x.Shown.U; bool bad = x.Status == Status.Fail && (!own || u > 1.0005 || x.Shown.U <= 1), near = u > 0.9 && (x.Cat != Cat.Slab || own);
        return !bad && !near && !_ed.Sel.Contains(id) ? "" : u > 0 && (u > 1 || !bad) ? Pct(u) : bad ? "✗" : "";
    }

    /// <summary>Vlerat e traut në plan pa njësi: të dyja, ose vetëm më e madhja kur trau është i shkurtër në ekran.</summary>
    static string[] AlongText(ForceDesign.Diagram d, int comp)
    {
        double hi = d.Max.DefaultIfEmpty(0).Max(), lo = d.Min.DefaultIfEmpty(0).Min(); if (comp == 2) return new[] { Kn0(d.Peak) }; string p = hi > 0.5 ? "+" + Kn0(hi) : "", m = lo < -0.5 ? "−" + Kn0(-lo) : "";
        return p.Length > 0 && m.Length > 0 ? new[] { $"{p} / {m}", hi > -lo ? p : m } : new[] { p.Length > 0 ? p : m.Length > 0 ? m : "0" };
    }

    static string ValueText(ForceDesign.Diagram d, int comp)
    {
        double hi = d.Max.DefaultIfEmpty(0).Max(), lo = d.Min.DefaultIfEmpty(0).Min(); string unit = comp == 4 ? "kNm" : "kN"; if (comp == 2) return $"{Kn0(d.Peak)} {unit}";
        if (comp == 0) return hi > 1 ? $"{Kn0(lo)} / +{Kn0(hi)} {unit}" : $"{Kn0(lo)} {unit}"; return $"{(hi > 0.5 ? "+" + Kn0(hi) : "0")} / {(lo < -0.5 ? "−" + Kn0(-lo) : "0")} {unit}";
    }

    Dictionary<string, double> DriftUses()
    {
        var res = new Dictionary<string, double>(); if (Forces is not { } f) return res; var r = _s.Rules; foreach (var e in _s.Live.Of(Cat.Column)) if (f.Members.TryGetValue(e.Id, out var m) && ForceDesign.DriftUse(f, m, r) is > 0 and var u) res[e.Id] = u; return res;
    }

    // ================================================================= 3D

    async void DrawResults()
    {
        int job = ++_job3; _jobs++; Busy();
        try
        {
            int v = _s.Version; var live = _s.Live; var r = _s.Rules.For(live.Info); var have = _solidsFor == v ? _solids : null; var sel = _ed.Sel.ToHashSet(); var here = _ed.Lv.Els.Where(e => !e.Below).Select(e => e.Id).ToHashSet(); string show = _show, combo = _combo, axis = _axis; int comp = CompOf(show); var f = Forces;
            var tint = show == "Shfrytëzimi" ? _worst.Keys.Select(id => (id, C: TintOf(id))).Where(x => x.C is not null).ToDictionary(x => x.id, x => x.C!.Value) : new(); var drift = show == "Zhvendosjet" ? DriftUses() : new(); bool plain = show == "Shfrytëzimi" || f is null;
            Color Paint(Element e)
            {
                bool flat = e.Cat is Cat.Slab or Cat.Foundation or Cat.Stair, on = sel.Contains(e.Id); if (!plain) return on && comp < 0 ? Color.FromArgb(90, 40, 120, 220) : Ghost; var c = tint.TryGetValue(e.Id, out var x) ? x : NoForce;
                return !flat ? c == NoForce && on ? Analytic3D.SelC : c : on ? Color.FromArgb(110, 40, 120, 220) : c == NoForce ? Ghost : Solid(e) ? c : Color.FromArgb(c == Band4 ? (byte)120 : c == Band3 ? (byte)90 : (byte)46, c.R, c.G, c.B);
            }
            var res = await System.Threading.Tasks.Task.Run(() =>
            {
                var so = have ?? Solids.Of(live, r); var fr = Building3D.FrameOf(so.Select(s => s.E)); var m = Building3D.Build(so, _ => true, sel, here, null, Paint); var dia = comp >= 0 && f is not null ? ForceDesign.Diagrams(live, comp, combo) : new(); double scale = 0;
                var over = comp >= 0 ? Result3D.Bands(dia, comp, fr) : show == "Zhvendosjet" && f is not null ? Result3D.Shape(Moves(live, f, axis, drift, out scale), scale, fr) : null; Model3DGroup? g = m?.Group;
                if (m is not null && over is not null) { g = new Model3DGroup(); g.Children.Add(over); g.Children.Add(m.Group); g.Freeze(); }
                return (so, fr, m, g, dia, scale);
            });
            if (_closed) return; _solids = res.so; _solidsFor = v; if (job != _job3 || _stage != 6) return;
            _v3.EmptyText = "Projekti nuk ka ende elemente."; _v3.Parts = res.m?.Parts; _v3.Show(res.g, res.m?.Bounds ?? Rect3D.Empty, res.m?.Bounds ?? Rect3D.Empty); if (_lookAt is { } go) { _lookAt = null; _v3.LookAt(res.fr.P(go.At), go.Dist); }
            _v3.SetMarks(ResultMarks(res.fr, res.dia, comp, drift)); if (_scale != res.scale) { _scale = res.scale; UnderRow(); } Say(show == "Zhvendosjet" && res.scale > 0 ? $"Zhvendosja nga tërmeti sipas {axis}, e zmadhuar {res.scale:0} herë. E majta rrotullon, rrota zmadhon, klik = zgjidh." : "Klik = zgjidh një element dhe shih forcat e tij · e majta rrotullon, rrota zmadhon, e djathta lëviz.");
        }
        catch (Exception ex) { VkLog.Write("PLANI-REZULTATET", ex); Say("GABIM te 3D: " + ex.GetBaseException().Message); }
        finally { _jobs--; Busy(); }
    }
    double _scale;

    static List<Result3D.Moved> Moves(VkProject p, MidasForces f, string axis, Dictionary<string, double> use, out double scale)
    {
        scale = 0; int c = f.Cases.IndexOf("E" + axis), k = axis == "X" ? 0 : 1; var res = new List<Result3D.Moved>(); if (c < 0) return res; double max = 0;
        foreach (var e in p.Of(Cat.Column))
        {
            if (!f.Members.TryGetValue(e.Id, out var m) || m.D is not { } d) continue; P2 At(int end) { double v = f.Q * Math.Abs(d[c][3 * end + k]); max = Math.Max(max, v); return k == 0 ? new(v, 0) : new(0, v); }
            res.Add(new(e.P1, e.P2, At(0), At(1), BandOf(use.GetValueOrDefault(e.Id))));
        }
        if (max < 0.01) { res.Clear(); return res; } double raw = 1800 / max, p10 = Math.Pow(10, Math.Floor(Math.Log10(raw))); scale = raw / p10 >= 5 ? 5 * p10 : raw / p10 >= 2 ? 2 * p10 : p10; return res;
    }

    List<Rebar3DView.Mark> ResultMarks(Building3D.Frame fr, List<ForceDesign.Diagram> dia, int comp, Dictionary<string, double> drift)
    {
        var res = new List<Rebar3DView.Mark>(); var by = _s.Live.Elements.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First()); P3 Mid(Element e) => e.Outline.Count > 0 && Geo.Centroid(e.Outline.Select(q => q.XY).ToList()) is var g ? new P3(g.X, g.Y, e.Outline[0].Z) : ForceDesign.PointAt(e, (e.Cat == Cat.Column ? e.P2.Z - e.P1.Z : (e.P2 - e.P1).XY.Len) / 2);
        void Put(string id, P3 at, string text, Color c) => res.Add(new(fr.P(at), text, c, () => Guard("REZULTATET", () => ShowResult(id))));
        if (Forces is null || _show == "Shfrytëzimi")
        {
            if (Forces is null) return res; var bad = _ed.Sel.Count > 0 ? new() : Bad().Where(c => c.Shown.U > 1).Take(5).ToList(); foreach (var id in _ed.Sel.Take(3)) if (_worst.TryGetValue(id, out var c) && !bad.Contains(c)) bad.Add(c);
            foreach (var c in bad)
            {
                // te një grup (pilotat e një marke) shenja del te elementi i zgjedhur, përndryshe te më i ngarkuari, me përqindjen e vet
                if (c.Ids.OrderByDescending(_ed.Sel.Contains).ThenByDescending(i => c.Each is null ? 0 : c.UseOf(i)).Select(i => by.GetValueOrDefault(i)).FirstOrDefault(e => e is not null) is not { } e) continue;
                double u = c.Each is null ? c.Shown.U : c.UseOf(e.Id); bool fail = c.Status == Status.Fail && (c.Each is null || u > 1.0005 || c.Shown.U <= 1);
                Put(e.Id, Mid(e), $"{_s.Name(e)}{(u > 0 && (u > 1 || !fail) ? " · " + Pct(u) : "")}{(fail ? " · nuk kalon" : "")}", fail ? Band4 : u > 0.9 ? Ui.Orange : Ui.Green);
            }
        }
        else if (comp >= 0)
        {
            // pa zgjedhje: vlerat më të mëdha të gjithë ndërtesës, një për element
            var l = dia.Where(d => _ed.Sel.Contains(d.E.Id)).ToList(); if (l.Count == 0) l = dia.OrderByDescending(d => d.Peak).Take(3).ToList();
            foreach (var d in l.Take(4)) { int i = Enumerable.Range(0, d.At.Length).MaxBy(i => Math.Max(Math.Abs(d.Max[i]), Math.Abs(d.Min[i]))); Put(d.E.Id, d.At[i], $"{_s.Name(d.E)} · {ValueText(d, comp)}", Blue); }
        }
        else foreach (var (id, u) in drift.OrderByDescending(x => _ed.Sel.Contains(x.Key)).ThenByDescending(x => x.Value).Take(Math.Max(1, _ed.Sel.Count)).ToList()) if (by.TryGetValue(id, out var e)) Put(id, e.P2, $"{_s.Name(e)} · {Pct(u)} e kufirit", u > 1 ? Band4 : u > 0.9 ? Ui.Orange : Ui.Green);
        return res;
    }

    void ShowResult(string id) { if (_seg == "Plani") GoTo(id); else Pick3D(id, false); _galSeen = ""; FillGallery(); ResultPlan(); }

    // ================================================================= majtas

    List<ElementCheck> Bad() => _built is not { } b ? new() : b.Checks.Where(c => c.Status == Status.Fail).OrderByDescending(c => c.Shown.U > 1 ? c.Shown.U : 0).ThenBy(c => c.Cat).ThenBy(c => c.Mark, StringComparer.Ordinal).ToList();
    List<ElementCheck> Near() => _built is not { } b ? new() : b.Checks.Where(c => c.Status == Status.Ok && c.Use > 0.9).OrderByDescending(c => c.Use).ToList();

    void ResultsLeft()
    {
        var f = Forces; if (_built is null) { _gallery.Children.Add(new Border { Child = Hint("duke armuar dhe kontrolluar…"), Margin = new Thickness(16, 12, 12, 8) }); return; }
        var name = _s.Live.Elements.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First()); var drifts = f is null ? new() : ForceDesign.Drifts(_s.Live, _s.Rules);
        string Lev(Element e) => e.BaseLevel.Length > 0 && e.TopLevel.Length > 0 && e.BaseLevel != e.TopLevel && e.Cat is Cat.Column or Cat.Wall ? $"{e.BaseLevel} → {e.TopLevel}" : e.BaseLevel;
        void Rows(List<ElementCheck> l, int first, bool all, Action more, bool bad)
        {
            foreach (var c in all ? l.Take(400) : l.Take(first))
            {
                var e = c.Ids.OrderByDescending(i => c.Each is null ? 0 : c.UseOf(i)).Select(i => name.GetValueOrDefault(i)).FirstOrDefault(x => x is not null); string id = e?.Id ?? c.Ids.FirstOrDefault() ?? ""; bool on = c.Ids.Any(_ed.Sel.Contains); var no = c.Lines.FirstOrDefault(x => !x.Ok); string lev = e is null ? c.Level : Lev(e) is { Length: > 0 } s ? s : c.Level;
                // arsyeja shkruhet kur nuk është vetë shfrytëzimi
                var (use, by) = c.Shown; string why = bad ? use > 1 ? by : no is null ? "" : Named(no) : by; var a = Line(Ui.Dot(bad ? Band4 : Ui.Orange), Ui.T(e is null ? c.Mark : _s.Name(e), 12.5, true, on ? Ui.Red : Ui.Ink, new Thickness(7, 0, 0, 0))); var sub = Ui.T(lev + (why.Length > 0 ? (lev.Length > 0 ? " · " : "") + why : ""), 11, false, Ui.Sub, new Thickness(16, 0, 0, 0)); sub.TextTrimming = TextTrimming.CharacterEllipsis; sub.ToolTip = sub.Text;
                var right = Ui.T(use > 0 && (!bad || use > 1) ? Pct(use) : "✗", 12.5, true, bad ? Band4 : Ui.Sub); right.VerticalAlignment = VerticalAlignment.Top; var row = LeftRow(Col(a, sub), right, 3); row.Margin = new Thickness(11, 3, 14, 4);
                var b = new Border { Child = row, Background = Ui.B(on ? Ui.RedSoft : Colors.White), BorderBrush = Ui.B(on ? Ui.Red : Colors.White), BorderThickness = new Thickness(3, 0, 0, 0), Cursor = Cursors.Hand }; AutomationProperties.SetName(b, $"{(e is null ? c.Mark : _s.Name(e))} {right.Text}"); if (id.Length > 0) b.MouseLeftButtonDown += (_, x) => { x.Handled = true; Guard("REZULTATET", () => ShowResult(id)); }; _gallery.Children.Add(b);
            }
            if (l.Count <= first) return; var t = Ui.T(all ? "vetëm të parët" : $"edhe {l.Count - first}", 12, false, Blue, new Thickness(30, 3, 0, 6)); t.Cursor = Cursors.Hand; t.MouseLeftButtonDown += (_, x) => { x.Handled = true; Guard("REZULTATET", () => { more(); _galSeen = ""; FillGallery(); }); }; _gallery.Children.Add(t);
        }
        var bad = Bad(); _gallery.Children.Add(LeftHead(bad.Count > 0 ? $"NUK KALOJNË · {bad.Count}" : "NUK KALOJNË")); if (bad.Count == 0) _gallery.Children.Add(new Border { Child = Line(Ui.T("✓", 13, true, Ui.Green), Ui.T("asnjë element", 12.5, false, Ui.Sub, new Thickness(7, 0, 0, 0))), Margin = new Thickness(16, 0, 12, 4) }); Rows(bad, 9, _allBad, () => _allBad = !_allBad, true);
        if (f is null) { _gallery.Children.Add(new Border { Child = Hint("Pa forcat e MIDAS-it kontrollohen vetëm rregullat e armimit (sasitë minimale, hapat, gjatësitë). Shfrytëzimi del pasi merren forcat."), Margin = new Thickness(16, 6, 12, 8) }); return; }
        var near = Near(); if (near.Count > 0) { _gallery.Children.Add(LeftHead($"NË KUFI (90–100 %) · {near.Count}")); Rows(near, 5, _allNear, () => _allNear = !_allNear, false); }

        _gallery.Children.Add(LeftHead("NDËRTESA")); void N(string a, string v, string tip, bool? ok = null) { var l = Ui.T(a, 12.5, false); l.ToolTip = tip; var row = Line(Ui.T(v, 12.5, true, ok == false ? Ui.Red : null), Ui.T(ok is not { } y ? "" : y ? " ✓" : " ✗", 12.5, true, ok == true ? Ui.Green : Ui.Red)); _gallery.Children.Add(LeftRow(l, row)); }
        var ms = f.Modes; N("T1 · T2 · T3", ms.Count == 0 ? "–" : string.Join(" · ", ms.Take(3).Select(x => x.T.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))) + " s", "Periodat e lëkundjes nga MIDAS");
        var w = drifts.MaxBy(d => d.Ratio); N("Zhvendosja e katit", w is null ? "–" : (100 * w.Ratio).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " %", w is null ? "Zhvendosjet nuk u morën" : $"dr·ν/h te {w.Level}; kufiri {100 * w.Limit:0.0#} % (EC8 4.4.3.2)", w?.Ok);
        double mx = ms.Sum(x => x.MassX), my = ms.Sum(x => x.MassY); N("Masa modale X, Y", mx + my < 1 ? "–" : $"{mx:0} · {my:0} %", "EC8 4.3.3.3.1(3): të paktën 90 % në çdo drejtim", mx + my < 1 ? null : Math.Min(mx, my) >= 89.95);
        if (f.TwistX != 1 || f.TwistY != 1) N("Përdredhja 5 %", $"× {Num.F(f.TwistX, "0.00")} · × {Num.F(f.TwistY, "0.00")}", "Përdredhja rastësore TX · TY (EC8 4.3.3.3.3). Te MIDAS shkoi me periodën e përafërt 0.05·H^0.75, sepse e vërteta dihet vetëm pas analizës;\nkëtu forcat e saj janë kthyer te perioda që dha MIDAS. Kombinimet brenda MIDAS-it mbeten me vlerën e parë.");
        if (f.Balance.Count > 0) N("Reaksionet", $"{Kn0(Held(f, true))} kN", HeldTip(f), f.Balance.All(b => b.Ok)); _gallery.Children.Add(new Border { Height = 10 });
    }

    /// <summary>Ngarkesa vertikale (pesha, shtresat, përdorimi, bora): e dërguara nga programi ose ajo që mbajnë mbështetjet te MIDAS.</summary>
    static double Held(MidasForces f, bool midas) => f.Balance.Sum(b => midas ? b.Got[2] : -b.Load[2]);
    static string HeldTip(MidasForces f)
    {
        static string V(double[] v, int s) => string.Join(" / ", v.Select(x => Math.Round(s * x, 1) is var y && y == 0 ? "0" : y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)));
        return "Shuma e reaksioneve te MIDAS ndaj ngarkesës që dërgoi programi, X / Y / Z në kN\n" + string.Join("\n", f.Balance.Select(b => $"{(b.Ok ? "✓" : "✗")} {b.Case}: MIDAS {V(b.Got, 1)} · programi {V(b.Load, -1)}"));
    }

    // ================================================================= sipër dhe nën pamjen

    void ResultsBar()
    {
        void M(string text, string id, bool on, string tip, Action go, bool can = true) { var b = Seg(text, on, () => Guard("REZULTATET", () => { go(); ModeBar(); UnderRow(); ResultPlan(); if (_seg == "3D") Draw3D(); else Say(PlanHint()); })); b.ToolTip = tip; b.IsEnabled = can; b.Focusable = false; AutomationProperties.SetAutomationId(b, id); _draw.Children.Add(b); }
        bool f = Forces is not null; if (!f) _show = "Shfrytëzimi"; string need = f ? "" : " (duhen forcat nga MIDAS)";
        foreach (var (k, id, tip) in new[] { ("Shfrytëzimi", "rezShfrytezimi", "Sa përdoret çdo element"), ("N", "rezN", "Forca normale e kolonave"), ("My", "rezMy", "Momenti përkulës, i vizatuar te ana e tërhequr"), ("Vz", "rezVz", "Forca prerëse"), ("Zhvendosjet", "rezZhvendosjet", "Lëvizja e kolonave nga tërmeti dhe kufiri i katit") }) M(k, id, _show == k, tip + need, () => _show = k, f || k == "Shfrytëzimi");
        if (!f || _show == "Shfrytëzimi") return; _draw.Children.Add(new Border { Width = 1, Background = Ui.B(Ui.Line), Margin = new Thickness(6, 3, 6, 3) });
        if (_show == "Zhvendosjet") foreach (var a in new[] { "X", "Y" }) M(a, "rezDrejtimi" + a, _axis == a, $"Tërmeti sipas {a}", () => _axis = a);
        else foreach (var (k, t, tip) in new[] { ("", "Mbështjellësja", "Më e madhja dhe më e vogla e gjithë kombinimeve"), ("SGJK", "SGJK", "Pa tërmet"), ("SIZ", "Sizmike", "Vetëm kombinimet me tërmet") }) M(t, "rezKombinimi" + k, _combo == k, tip, () => _combo = k);
    }

    string PlanHint() => _show switch { "Shfrytëzimi" => "Klik = zgjidh një element dhe shih forcat e tij · klik dyfish hap armimin.", "N" => "Forca normale e kolonave të këtij kati.", "My" => "Momenti i trarëve, i vizatuar te ana e tërhequr.", "Vz" => "Forca prerëse e trarëve.", _ => $"Zhvendosja nga tërmeti sipas {_axis}, ndaj kufirit të katit." };

    /// <summary>Legjenda e ngjyrave dhe sa elemente kalojnë.</summary>
    void LegendRow()
    {
        var d = new DockPanel { Margin = new Thickness(16, 7, 16, 8) }; var l = new StackPanel { Orientation = Orientation.Horizontal }; void S(Color c, string t) { l.Children.Add(new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(3), Background = Ui.B(c), VerticalAlignment = VerticalAlignment.Center }); l.Children.Add(Ui.T(t, 12, false, null, new Thickness(6, 0, 16, 0))); }
        string right = ""; Color rc = Ui.Ink; int comp = CompOf(_show);
        if (Forces is null) { S(Band4, "nuk kalon"); S(NoForce, "kalon armimi; pa forca nga analiza"); }
        else if (comp >= 0) { S(Result3D.Minus, comp == 0 ? "shtypje" : comp == 4 ? "tërheqje sipër (−)" : "negative"); S(Result3D.Plus, comp == 0 ? "tërheqje" : comp == 4 ? "tërheqje poshtë (+)" : "pozitive"); l.Children.Add(Ui.T(comp == 4 ? "vlerat në kNm" : "vlerat në kN", 12, false, Ui.Sub)); }
        else { S(Band1, "deri 60 %"); S(Band2, "60–90 %"); S(Band3, "90–100 %"); S(Band4, _show == "Zhvendosjet" ? "mbi kufirin" : "nuk kalon"); if (_show == "Shfrytëzimi") S(NoForce, "pa forca"); else if (_seg == "3D" && _scale > 0) l.Children.Add(Ui.T($"lëvizja e zmadhuar {_scale:0}×", 12, false, Ui.Sub)); }
        if (_built is { } b && comp < 0 && _show == "Shfrytëzimi") { int bad = b.Checks.Count(c => c.Status == Status.Fail), none = b.Checks.Count(c => c.Status == Status.NoRebar); right = $"{Kn0(b.Checks.Count - bad - none)} kalojnë · {bad} nuk {(bad == 1 ? "kalon" : "kalojnë")}{(none > 0 ? $" · {none} pa armim" : "")}"; rc = bad > 0 ? Ui.Red : Ui.Green; }
        var t = Id(Ui.T(right, 12.5, true, rc), "rezNumrat"); DockPanel.SetDock(t, Dock.Right); d.Children.Add(t); d.Children.Add(l); _under.Child = d;
    }

    // ================================================================= djathtas, pa zgjedhje

    void ResultsStage()
    {
        var f = Forces; var m = _map; int n = Unsent(); Head("Rezultatet", _pulling ? "duke u marrë…" : f is null ? "pa forca" : n > 0 || NewerSent ? "të analizës së mëparshme" : "nga analiza e fundit");
        var c = Card("Forcat nga MIDAS", _pulling ? $"{PullPercent()} %" : "");
        if (_pulling || _pullOk is not null) { var (sign, col) = _pulling ? ("…", Ui.Orange) : _pullOk == true ? ("✓", Ui.Green) : ("✕", Ui.Red); c.Children.Add(Marked(sign, col, Id(Wrap(_pullText, _pullOk == false ? Ui.Red : null, 12.5), "rezGjendja"))); }
        if (f is not null)
        {
            int nc = _s.Live.Of(Cat.Column).Count(e => f.Members.ContainsKey(e.Id)), nb = _s.Live.Of(Cat.Beam).Count(e => f.Members.ContainsKey(e.Id)); if (_pullOk != true) c.Children.Add(Wrap($"Marrë më {f.When:dd.MM.yyyy HH:mm}, nga modeli i dërguar më {f.Sent:dd.MM.yyyy HH:mm}.", null, 12));
            var has = Wrap($"{nc} kolona · {nb} trarë{(f.Walls.Count > 0 ? $" · {_s.Live.Of(Cat.Wall).Count(e => f.Walls.ContainsKey(e.Id))} mure" : "")}{(f.Slabs.Count > 0 ? $" · {f.Slabs.Count} {(f.Slabs.Count == 1 ? "soletë" : "soleta")}" : "")}", null, 12.5); has.FontWeight = FontWeights.SemiBold; c.Children.Add(Ui.Row("Kanë forca", has, null, 92));
            if (f.Balance.Count > 0) { bool ok = f.Balance.All(b => b.Ok); var w = Line(Ui.T($"{Kn0(Held(f, true))} kN nga {Kn0(Held(f, false))} kN", 12.5, true, ok ? null : Ui.Red), Ui.T(ok ? " ✓" : " ✗", 12.5, true, ok ? Ui.Green : Ui.Red)); c.Children.Add(Ui.Row("Reaksionet", new Border { Child = Id(w, "rezReaksionet"), Background = Brushes.Transparent, ToolTip = HeldTip(f) }, null, 92)); }
            foreach (var t in f.Notes) c.Children.Add(Marked("!", Ui.Orange, Wrap(t, null, 12)));
        }
        else if (!_pulling && _pullOk is null) c.Children.Add(Wrap(m is null ? "Projekti nuk është dërguar ende te MIDAS. Dërgoje te hapi 5, dhe pas analizës forcat kthehen këtu te të njëjtat elemente." : $"Modeli u dërgua më {m.When:dd.MM.yyyy HH:mm}{(m.File.Length > 0 ? $" ({Path.GetFileName(m.File.Replace('\\', '/'))})" : "")}. {(!m.CanPull ? "Ishte një version i vjetër i programit: dërgoje përsëri te hapi 5, që forcat të gjejnë elementet e tyre." : m.Analysed ? "Analiza u krye: merri forcat." : "Bëje analizën te MIDAS (F5), pastaj merri forcat.")}", null, 12.5));
        if (NewerSent) c.Children.Add(Marked("!", Ui.Orange, Wrap($"Modeli u dërgua përsëri më {m!.When:dd.MM.yyyy HH:mm}: merri forcat e reja.", null, 12)));
        var bs = new WrapPanel(); void B(string text, string id, Action go, bool on = true) { var b = Ui.Flat(text); b.Padding = new Thickness(10, 3, 10, 4); b.Margin = new Thickness(0, 6, 6, 0); b.IsEnabled = on; b.Focusable = false; b.Click += (_, _) => Guard("REZULTATET", go); bs.Children.Add(Id(b, id)); }
        if (_pulling) B("Ndale", "rezNdale", () => _pullStop?.Cancel()); else { if (m is { CanPull: true }) B(f is null ? "Merr forcat" : "Merr forcat përsëri", "rezMerr", PullForces); B(m is null ? "Hapi 5: dërgo modelin" : "Dërgo përsëri…", "rezDergo", () => Stage(5)); if (f is not null) B("Hiqi", "rezHiqi", DropForces); } c.Children.Add(bs);

        if (f is not null && n > 0)
        {
            var d = Since(); var x = Card("Pas analizës ndryshuan", n.ToString()); foreach (var id in d.Changed.Take(6)) { var t = Ui.T(NameOf(id), 12.5, true, Blue); t.Cursor = Cursors.Hand; t.MouseLeftButtonDown += (_, e) => { e.Handled = true; Guard("REZULTATET", () => ShowResult(id)); }; x.Children.Add(t); }
            if (d.Changed.Count > 6) x.Children.Add(Ui.T($"edhe {d.Changed.Count - 6} elemente", 12, false, Ui.Sub)); if (d.Gone > 0) x.Children.Add(Ui.T($"{d.Gone} {(d.Gone == 1 ? "element i fshirë" : "elemente të fshira")}", 12, false, Ui.Sub)); if (d.Loads) x.Children.Add(Wrap("Ngarkesat, sizmika ose betoni", null, 12));
            x.Children.Add(Hint("Forcat janë ende të modelit që u analizua. Pas ndryshimeve dërgoje përsëri te një dokument bosh i MIDAS-it dhe merri forcat e reja."));
        }
        if (f is not null && ForceDesign.Drifts(_s.Live, _s.Rules) is { Count: > 0 } dr)
        {
            var x = Card("Zhvendosja e kateve", $"kufiri {(100 * dr[0].Limit).ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture)} %"); foreach (var q in dr) x.Children.Add(LeftRowIn(Ui.T(q.Level, 12, false, Ui.Sub, new Thickness(0, 1, 0, 1)), Line(Ui.T($"{q.Dr:0} mm · {(100 * q.Ratio).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} %", 12.5, true, q.Ok ? null : Ui.Red), Ui.T(q.Ok ? " ✓" : " ✗", 12.5, true, q.Ok ? Ui.Green : Ui.Red))));
            if (ForceDesign.DriftAdvice(dr) is { } fix) x.Children.Add(Id(Wrap(fix + " Shenja \"Qendrat CM · CR\" te plani jep driftin e ri ndërsa vizaton, para se ta dërgosh.", null, 12.5), "rezDrifti"));
            x.Children.Add(Hint("dr nga tërmeti i projektimit; përqindja është dr·ν/h (EC8 4.4.3.2)."));
        }
        if (f is not null && Fresh && _ed.PadsToFit is { Count: > 0 } pads)
        {
            var x = Card("Themelet me forcat e reja", $"{pads.Count} nuk {(pads.Count == 1 ? "kalon" : "kalojnë")}"); PadRows(x, pads);
            var b = Ui.Flat(pads.Count == 1 ? "Përshtate" : "Përshtati të gjitha", primary: true); b.Padding = new Thickness(11, 4, 11, 5); b.Margin = new Thickness(0, 6, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Left; b.Focusable = false; b.IsEnabled = pads.All(q => q.New.Ok); b.Click += (_, _) => Guard("THEMELET", () => { if (!_ed.FitPads()) Say(_ed.Message); }); x.Children.Add(Id(b, "rezThemelet"));
            x.Children.Add(Hint("U vizatuan para analizës. Rriten vetëm aq sa duhet; ato me të njëjtat përmasa mbeten një tip."));
        }
        if (f is not null) Card("Nga vijnë forcat").Children.Add(Hint("Nga MIDAS marrin forca kolonat dhe trarët; themelet e veçuara dhe kokat e pilotave marrin forcat e kolonës së tyre. " + (f.Walls.Count > 0 ? $"Muret{(f.Lintels.Count > 0 ? " dhe arkitrat mbi hapjet" : "")} kontrollohen me N, M dhe V të çdo kati. " : "Muret armohen me llogaritjet e programit dhe sasitë minimale. ") + (f.Slabs.Count > 0 ? "Soletat, travetat e kryqëzuara dhe radieri marrin momentet e çdo pllake (rregulli RS-18). Travetat në një drejtim, shkallët dhe rampat" : "Soletat, radieri, shkallët dhe rampat") + " armohen me llogaritjen e programit."));
        RebarCard();
    }

    int PullPercent() { double done = 0; foreach (var s in MidasForces.Steps) if (_pulled.TryGetValue(s, out var p) && p.Total > 0) done += (s == MidasForces.Forces ? 60.0 : s == MidasForces.WallsStep ? 16.0 : 6.0) * p.Done / p.Total; return (int)Math.Clamp(done, 0, 100); }

    // ================================================================= djathtas, një element

    /// <summary>Emri i kontrollit kur nuk kalon.</summary>
    static string Named(CheckLine l) => l.Name == "Seksioni mjafton për forcat" ? "Seksioni nuk mjafton" : l.Name;
    static string Imj(double[] v) => string.Join(" · ", v.Select(x => $"{x:0}"));

    void ResultTab(PlanEl e, bool one)
    {
        if (!one) { Card("Rezultati").Children.Add(Wrap("Zgjidh një element.", Ui.Sub)); return; }
        var f = Forces; var ck = _worst.GetValueOrDefault(e.Id); var now = _built?.P.Elements.FirstOrDefault(x => x.Id == e.Id); bool has = f?.Members.ContainsKey(e.Id) == true;
        var c = Card("Nga MIDAS", !Fresh ? "duke rillogaritur…" : ""); void N(string a, string v, Color? col = null, string tip = "") { var l = Ui.T(a, 12.5, false, Ui.Sub, new Thickness(0, 2, 0, 2)); if (tip.Length > 0) l.ToolTip = tip; c.Children.Add(LeftRowIn(l, Ui.T(v, 12.5, true, col))); }
        var over = e.Cat == Cat.Foundation && f is not null && e.E.Outline.Count >= 3 ? FoundDraw.Feet(_s.Live, e.E.Outline.Max(q => q.Z)).Where(x => Geo.Inside(e.E.Outline.Select(q => q.XY).ToList(), FoundDraw.Foot(x))).ToList() : new(); var foot = over.Count > 0 && _ed.FootN.Midas(over) ? _ed.FootN : null;
        if (foot is not null) { string of = over.Count == 1 ? "e kolonës" : $"e {over.Count} kolonave"; N($"N {of}, G + Q", $"{Kn0(foot.Sum(over))} kN", null, "Për presionin e tokës"); N($"NEd {of}", $"{Kn0(over.Sum(x => foot[x].Uls))} kN", null, "Kombinimi më i madh, për betonin dhe hekurin; momentet e këmbës hyjnë te kontrolli i themelit"); }
        else if (!has) c.Children.Add(Hint(e.Cat is Cat.Column or Cat.Beam ? f is null ? "Forcat e këtij elementi dalin pasi modeli analizohet te MIDAS dhe forcat merren këtu." : "Ky element nuk ishte te modeli i analizuar: dërgoje përsëri." : e.Cat == Cat.Wall ? f is null ? "Forcat e murit dalin pasi modeli analizohet te MIDAS dhe forcat merren këtu." : f.Walls.ContainsKey(e.Id) ? "N, M dhe V të çdo prerjeje janë marrë; vlerat më të këqija janë te kontrolli." : "Ky mur nuk ka forca nga analiza e fundit: dërgoje përsëri." : PlateNote(e, f)));
        else if (e.Cat == Cat.Column && now?.Req is { Analysis: { } an } rq)
        {
            N("NEd, shtypja më e madhe", $"{Kn0(an.NMax)} kN"); if (rq.Forces.Any(x => x.Seismic)) N("NEd me tërmetin", $"{Kn0(an.NEd)} kN", null, "Shtypja më e madhe te kombinimet sizmike");
            N("My · Mz, më të mëdhatë", $"{rq.Forces.Max(x => Math.Abs(x.Mb)):0} · {rq.Forces.Max(x => Math.Abs(x.Mh)):0} kNm"); N("Prerja VEd", $"{an.VEdB:0} · {an.VEdH:0} kN"); N("νd = NEd / (Ac·fcd)", $"{Num.F(an.Nu, "0.00")} {(an.Nu <= an.NuMax ? "≤" : ">")} {Num.F(an.NuMax, "0.00")}", an.Nu > an.NuMax ? Ui.Red : null, "EC8 5.4.3.2.1(3)");
        }
        else if (now?.Req?.Beam is { } b)
        {
            N("MEd poshtë, në hapësirë", $"{Math.Max(0, b.MMax.DefaultIfEmpty(0).Max()):0} kNm"); N("MEd sipër, te mbështetjet", $"{Math.Max(0, -b.MMin.DefaultIfEmpty(0).Min()):0} kNm", null, "Te aksi i mbështetjes; hekuri llogaritet te faqja e saj"); N("VEd", $"{b.V.DefaultIfEmpty(0).Max():0} kN"); N("TEd", $"{b.T.DefaultIfEmpty(0).Max():0} kNm");
            if (now.Req.AsTop.Length == 3) { N("As sipër  I · M · J", Imj(now.Req.AsTop) + " mm²"); N("As poshtë  I · M · J", Imj(now.Req.AsBot) + " mm²"); }
        }
        if (ck is not null) { bool bad = ck.Status == Status.Fail; double use = ck.UseOf(e.Id); if (use > 0) N($"{(ck.Cat is Cat.Column or Cat.Beam or Cat.Wall ? "Seksioni" : "Shfrytëzimi")} · {ck.UseBy}", Pct(use), bad && use > 1 ? Ui.Red : use > 0.9 ? Ui.Orange : Ui.Green, ck.Cat is not (Cat.Column or Cat.Beam or Cat.Wall) ? "Kontrolli më i ngarkuar i këtij elementi" : "Kërkesa ndaj më të madhes që mban ky seksion me hekurin më të madh të lejuar"); if (ck.BarUse > 0) N($"Hekuri i vendosur · {ck.BarUseBy}", Pct(ck.BarUse), ck.BarUse > 1.005 ? Ui.Red : null, "Kërkesa ndaj hekurit që ka elementi tani; armimi automatik del afër 100 %"); if (bad && ck.Lines.FirstOrDefault(l => !l.Ok) is { } no) c.Children.Add(Marked("✕", Ui.Red, Wrap($"{Named(no)}: {no.Value} {(no.Limit.Length > 0 ? $"({no.Limit})" : "")}", Ui.Red, 12))); if (ck.Provided.Length > 0) c.Children.Add(Hint(ck.Provided)); }
        if (Since().Changed.Contains(e.Id) && has) c.Children.Add(Marked("!", Ui.Orange, Wrap("Elementi ndryshoi pas analizës: forcat janë ende të atij të vjetrit.", null, 12)));

        if (e.Cat is Cat.Column or Cat.Beam && (e.E.Profile is null || e.E.Profile.Kind == ShapeKind.Circle)) TryCard(e, ck);
        // muri, soleta, radieri dhe shkalla: vetëm trashësia, me të njëjtat prova si te skeda "Kontrolli"
        else if (ck is not null && (e.Cat == Cat.Wall || SectionSuggest.Plate(e.E))) SuggestCard(e, ck.Status == Status.Ok);
        if (e.Cat == Cat.Foundation && Fresh && _ed.PadsToFit.FirstOrDefault(x => x.Old.Id == e.Id) is { New: { } to } fit)
        {
            var same = _ed.PadsToFit.Where(x => x.Old.Type == fit.Old.Type && x.New.Size == to.Size).ToList(); var k = Card("Ndryshoje këtu"); PadRows(k, same);
            k.Children.Add(Ui.Row("Presioni", Ui.T($"{to.Sigma:0} ≤ {to.Allow:0} kPa", 12.5, true, to.Sigma <= to.Allow + 0.5 ? Ui.Green : Ui.Red), null, LabelW)); if (to.Punch > 0) k.Children.Add(Ui.Row("Shpimi", Ui.T($"{Num.F(to.Punch, "0.00")} ≤ 1.00", 12.5, true, to.Punch <= 1 ? Ui.Green : Ui.Red), null, LabelW));
            var b = Ui.Flat(same.Count == 1 ? $"Vendos {to.Size}" : $"Vendos {to.Size} te {same.Count} themelet", primary: true); b.Padding = new Thickness(11, 4, 11, 5); b.Margin = new Thickness(0, 6, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Left; b.Focusable = false; b.IsEnabled = same.All(q => q.New.Ok); b.Click += (_, _) => Guard("THEMELET", () => { if (!_ed.FitPads(new[] { e.Id })) Say(_ed.Message); }); k.Children.Add(Id(b, "rezThemeli"));
        }
        var p = Card("Pastaj"); int i = 0; foreach (var t in new[] { "Dërgo modelin përsëri te një dokument bosh i MIDAS-it.", "Merri forcat e reja: kthehen te të njëjtat elemente.", "Armimi, fletët dhe sasitë e ndjekin modelin vetë." }) p.Children.Add(Marked((++i).ToString(), Ui.Sub, Wrap(t, null, 12)));
        if (RebarKind(e) is { } kind) { var b = Ui.Flat($"Hap te {Label(kind)} (armimi)"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 6, 0, 0); b.Click += (_, _) => Guard("HAP", () => OpenRebar(e)); p.Children.Add(Id(b, "rezArmimi")); }
    }

    /// <summary>Nga vijnë forcat e një sipërfaqeje, shkalle ose pilote; pilota nën radier jep edhe ngarkesën e saj.</summary>
    string PlateNote(PlanEl e, MidasForces? f)
    {
        if (e.Cat == Cat.Stair) return "Shkalla armohet me llogaritjen e programit, nga pesha dhe ngarkesat e saj.";
        if (PileDesign.IsPile(_built?.P.Elements.FirstOrDefault(x => x.Id == e.Id) ?? e.E))
            return _built is { } b && b.P.Results is { } q && q.Piles.ContainsKey(e.Id) && PileDemand.Of(b.P, _s.Rules).TryGetValue(e.Id, out var a) ? $"Reaksioni nga MIDAS: {Kn0(a.Serve)} kN në shfrytëzim, NEd {Kn0(a.N)} kN{(a.Min < 0 ? $", tërheqje {Kn0(-a.Min)} kN" : "")}." : "Ngarkesa e pilotës vjen nga koka ose nga pllaka mbi të.";
        if (f is not null && f.Slabs.ContainsKey(e.Id)) return "Momentet e kësaj pllake janë marrë nga MIDAS (rregulli RS-18); vlerat më të këqija janë te kontrolli.";
        return e.Cat == Cat.Foundation ? "Themeli merr forcat e kolonave dhe mureve mbi të." : f is null ? "Pa analizë, soleta armohet me llogaritjen e programit." : "Kjo soletë nuk ka momente nga analiza e fundit: armohet me llogaritjen e programit.";
    }

    /// <summary>Një rresht për çdo tip themeli: "TH1 · 6 themele   390×390×80 → 400×400×90", dhe pse kur nuk ka zgjidhje.</summary>
    void PadRows(Panel to, IEnumerable<(Element Old, PadPlan New)> l)
    {
        foreach (var g in l.GroupBy(x => (x.Old.Type, x.New.Size)))
        {
            var (old, now) = g.First(); string was = LastSize.Match(old.Type).Value.Replace('x', '×'); int n = g.Count(); var t = Ui.T($"{_s.Name(old)}{(n > 1 ? $" · {n} themele" : "")}", 12.5, false, Blue, new Thickness(0, 2, 0, 0)); t.Cursor = Cursors.Hand; string id = old.Id; t.MouseLeftButtonDown += (_, a) => { a.Handled = true; Guard("THEMELET", () => ShowResult(id)); };
            to.Children.Add(t); to.Children.Add(Line(Ui.T(was, 12.5, false, Ui.Sub), Ui.T("  →  ", 12.5, false, Ui.Sub), Ui.T(now.Size, 12.5, true), Ui.T(g.All(x => x.New.Ok) ? " ✓" : " ✗", 12.5, true, g.All(x => x.New.Ok) ? Ui.Green : Ui.Red)));
            foreach (var why in g.Where(x => !x.New.Ok).Select(x => x.New.Why).Distinct().Take(2)) to.Children.Add(Wrap(char.ToUpper(why[0]) + why[1..], Ui.Red, 12));
        }
    }

    static readonly System.Text.RegularExpressions.Regex LastSize = new(@"\d+(?:[x×]\d+)+$");

    // ================================================================= "Ndryshoje këtu"

    void TryCard(PlanEl e, ElementCheck? ck)
    {
        var c = Card("Ndryshoje këtu"); bool round = e.E.Profile is not null; var stack = _ed.Group(e);
        if (_try is not { } q || q.Id != e.Id || q.V != _s.Version) { if (_try?.Id != e.Id) _tryAlike = false; _try = q = (e.Id, _s.Version, e.E.B, round ? 0 : e.E.H, stack.Select(x => x.Id).ToHashSet()); _tried = null; }
        void Set(double b, double h) { if (_try is { } w) _try = (w.Id, w.V, b, h, w.Ids); Guard("SEKSIONI", RefreshRight); }
        var box = round ? Line(Num0("provoB", q.B, v => Set(v, 0), 150, 3000), Unit("cm")) : Line(Num0("provoB", q.B, v => Set(v, q.H), 150, 3000), Ui.T("×", 13, false, Ui.Sub, new Thickness(5, 0, 5, 0)), Num0("provoH", q.H, v => Set(q.B, v), 150, 3000), Unit("cm")); c.Children.Add(Ui.Row(round ? "Diametri" : "Seksioni", box, null, LabelW));
        if (stack.Count > 1)
        {
            var w = new WrapPanel(); foreach (var x in stack.OrderBy(x => Math.Min(x.P1.Z, x.P2.Z))) { string id = x.Id; string t = x.BaseLevel.Length > 0 ? x.BaseLevel : Num.Level(Math.Min(x.P1.Z, x.P2.Z)); w.Children.Add(Id(Chip(t, q.Ids.Contains(id), () => Guard("SEKSIONI", () => { if (!q.Ids.Remove(id)) q.Ids.Add(id); if (q.Ids.Count == 0) q.Ids.Add(id); _tried = null; RefreshRight(); })), "provoKati" + w.Children.Count)); }
            c.Children.Add(Ui.T("Te katet", 12.5, false, Ui.Sub, new Thickness(0, 6, 0, 2))); c.Children.Add(w);
        }
        // elementet e tjera të së njëjtës markë dhe mase: ndryshojnë bashkë, që tipi të mbetet një
        string mark = _s.Name(e.E).Split(' ')[0]; var (others, parts) = PlanLevel.Alike(_s.Live, e.E, stack.Where(x => q.Ids.Contains(x.Id)).ToList(), x => _s.Name(x).Split(' ')[0]); var alike = parts.Select(x => x.Id).ToList();
        if (alike.Count > 0) c.Children.Add(Check($"Edhe {others} {(e.Cat == Cat.Column ? others == 1 ? "kolona tjetër" : "kolonat e tjera" : others == 1 ? "trau tjetër" : "trarët e tjerë")} {mark} të së njëjtës masë", "provoGjitha", _tryAlike, v => { _tryAlike = v; }));
        bool same = Math.Abs(q.B - e.E.B) < 1 && (round || Math.Abs(q.H - e.E.H) < 1); var side = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        string key = $"{q.Id}|{q.V}|{q.B:0}x{q.H:0}|{string.Join(",", q.Ids.OrderBy(x => x, StringComparer.Ordinal))}"; bool can = _built is not null && Fresh;
        if (same) side.Children.Add(Wrap($"Tani: {(ck is { Use: > 0 } ? $"shfrytëzimi {Pct(ck.Shown.U)}{(ck.Status == Status.Fail ? ", nuk kalon" : "")}" : ck is null ? "pa kontroll" : ck.Status == Status.Fail ? "nuk kalon" : "kalon")}. Shkruaj një seksion tjetër, ose lëre programin ta gjejë.", null, 12));
        else if (_tried is { } t && t.Key == key)
        {
            var o = t.O; if (Forces is not null) side.Children.Add(Ui.T("Me forcat e tanishme:", 11.5, false, Ui.Sub)); if (o.NuMax > 0) side.Children.Add(Ui.T($"νd = {Num.F(o.Nu, "0.00")} {(o.Nu <= o.NuMax ? "≤" : ">")} {Num.F(o.NuMax, "0.00")}", 12.5, true, o.Nu <= o.NuMax ? Ui.Green : Ui.Red)); if (o.Use > 0) side.Children.Add(Ui.T($"shfrytëzimi {Pct(o.Use)}", 12.5, true, o.Ok ? o.Use > 0.9 ? Ui.Orange : Ui.Green : Ui.Red));
            side.Children.Add(Ui.T(o.Ok ? "kalon" : o.Status == Status.NoRebar ? "pa armim" : "nuk kalon", 12.5, true, Ui.Of(o.Status))); if (o.Provided.Length > 0) side.Children.Add(Hint(o.Provided)); if (o.Why.Length > 0) side.Children.Add(Wrap(o.Why, Ui.Red, 11.5)); if (Forces is not null) side.Children.Add(Hint("Pas analizës së re ndryshojnë pak."));
        }
        else { side.Children.Add(Hint(can ? "duke provuar…" : "pret kontrollin e modelit…")); if (can) TrySection(e, key, q.B, q.H, q.Ids.ToList()); }
        var d = new DockPanel { Margin = new Thickness(0, 6, 0, 4) }; var pic = new SectionSketch(e.E.B, e.E.H, q.B, q.H, round, e.Cat == Cat.Beam, same ? ck?.Provided ?? "" : _tried is { } tt && tt.Key == key ? tt.O.Provided : "") { Width = 122, Height = 122 }; DockPanel.SetDock(pic, Dock.Left); d.Children.Add(pic); d.Children.Add(side); c.Children.Add(d);
        var bs = new WrapPanel(); void B(string text, string id, bool on, bool red, Action go) { var b = Ui.Flat(text, primary: red); b.Padding = new Thickness(11, 4, 11, 5); b.Margin = new Thickness(0, 4, 6, 0); b.IsEnabled = on; b.Focusable = false; b.Click += (_, _) => Guard("SEKSIONI", go); bs.Children.Add(Id(b, id)); }
        B(round ? $"Vendos Ø{Cm(q.B)}" : $"Vendos {Cm(q.B)}×{Cm(q.H)}", "provoVendos", !same, !same, () =>
        {
            string size = round ? $"Ø{Cm(q.B)}" : $"{Cm(q.B)}×{Cm(q.H)}"; if (!_ed.Apply(new[] { new PlanOp { Kind = PlanKinds.Section, Ids = q.Ids.Concat(_tryAlike ? alike : new()).ToList(), B = q.B, H = q.H, Anchor = _ed.Grip, Level = _level.Name, Text = $"{_s.Name(e.E)} → {size}" } })) Say(_ed.Message);
        });
        B("Gjeje vetë", "provoGjej", can && _tryRun.Length == 0, false, () => FindSection(e, q.Ids.ToList())); c.Children.Add(bs);
    }

    async void TrySection(PlanEl e, string key, double b, double h, List<string> ids)
    {
        if (_tryRun == key || _built is null) return; _tryRun = key; _jobs++; Busy(); SectionOption? o = null;
        try { var p = _built.Value.P; var r = _s.Rules; var man = _s.ManualFor(_s.File); o = await System.Threading.Tasks.Task.Run(() => { lock (Session.Gate) return p.Elements.FirstOrDefault(x => x.Id == e.Id) is { } el ? SectionSuggest.Try(p, r, man, el, ids, b, h) : null; }); }
        catch (Exception ex) { VkLog.Write("PLANI-SEKSIONI", ex); Say("GABIM te prova e seksionit: " + ex.GetBaseException().Message); }
        finally { _jobs--; if (_tryRun == key) _tryRun = ""; Busy(); }
        if (_closed || o is null) return; _tried = (key, o); if (_stage == 6 && _tab == "Rezultati" && _ed.One?.Id == e.Id) RefreshRight();
    }

    /// <summary>Seksioni më i vogël që kalon me forcat e tanishme, me hap 5 cm.</summary>
    async void FindSection(PlanEl e, List<string> ids)
    {
        if (_built is null || _tryRun.Length > 0) return; int v = _s.Version; _tryRun = "gjej"; _jobs++; Busy(); Say("duke provuar seksione…"); List<SectionOption> l = new();
        try { var p = _built.Value.P; var r = _s.Rules; var man = _s.ManualFor(_s.File); l = await System.Threading.Tasks.Task.Run(() => { lock (Session.Gate) return p.Elements.FirstOrDefault(x => x.Id == e.Id) is { } el ? SectionSuggest.For(p, r, man, el, ids) : new(); }); }
        catch (Exception ex) { VkLog.Write("PLANI-SEKSIONI", ex); Say("GABIM te propozimi: " + ex.GetBaseException().Message); return; }
        finally { _jobs--; _tryRun = ""; Busy(); }
        if (_closed || v != _s.Version || _stage != 6) return; var ok = l.Skip(1).FirstOrDefault(o => o.Ok); if (ok is null) { Say(l.Count > 0 && l[0].Ok ? "Seksioni i tanishëm kalon." : "Asnjë seksion i provuar nuk kalon: duhet zgjidhje tjetër (më shumë kolona, mur, klasë më e lartë betoni)."); RefreshRight(); return; }
        _try = (e.Id, v, ok.B, e.E.Profile is not null ? 0 : ok.H, ids.ToHashSet()); Say($"{_s.Name(e.E)}: {(e.E.Profile is not null ? $"Ø{Cm(ok.B)}" : $"{Cm(ok.B)}×{Cm(ok.H)}")} kalon me forcat e tanishme."); RefreshRight();
    }

    /// <summary>Seksioni i ri (i mbushur) mbi të vjetrin (me vija), me përmasat.</summary>
    sealed class SectionSketch(double b0, double h0, double b, double h, bool round, bool beam, string bars) : FrameworkElement
    {
        /// <summary>Numri i shufrave nga teksti i armimit: "20Ø25 + Ø8/15", "sipër 4Ø16 / poshtë 3Ø16".</summary>
        static List<int> Counts(string s) => System.Text.RegularExpressions.Regex.Matches(s, @"(\d+)Ø\d").Select(m => int.Parse(m.Groups[1].Value)).ToList();
        /// <summary>Pikat e n shufrave rreth drejtkëndëshit: katër qoshet, pastaj brinjët sipas gjatësisë.</summary>
        static IEnumerable<Point> Around(Rect g, int n)
        {
            int m = Math.Max(0, n - 4) / 2, nx = (int)Math.Round(m * g.Width / Math.Max(1, g.Width + g.Height)), ny = m - nx; foreach (var y in new[] { g.Top, g.Bottom }) for (int i = 0; i <= nx + 1; i++) yield return new(g.X + g.Width * i / (nx + 1), y); foreach (var x in new[] { g.Left, g.Right }) for (int i = 1; i <= ny; i++) yield return new(x, g.Y + g.Height * i / (ny + 1));
        }
        protected override void OnRender(DrawingContext dc)
        {
            double hh = round ? b : h, h00 = round ? b0 : h0, k = Math.Min(ActualWidth - 34, ActualHeight - 24) / Math.Max(1, Math.Max(Math.Max(b, b0), Math.Max(hh, h00))), cx = (ActualWidth - 26) / 2 + 2, cy = (ActualHeight - 18) / 2 + 2; Rect R(double x, double y) => new(cx - x * k / 2, cy - y * k / 2, x * k, y * k);
            var line = new Pen(Ui.B(Color.FromRgb(90, 90, 90)), 1.2); var fill = Ui.B(Color.FromRgb(236, 236, 234)); var red = new Pen(Ui.B(Ui.Red), 1.3); var old = new Pen(Ui.B(Ui.Red), 1) { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) }; var now = R(b, hh); double c = Math.Max(3, 35 * k), d = Math.Clamp(9 * k, 1.6, 3.4);
            if (round) { double r = now.Width / 2; dc.DrawEllipse(fill, line, new Point(cx, cy), r, r); dc.DrawEllipse(null, red, new Point(cx, cy), r - c, r - c); int n = Counts(bars) is { Count: > 0 } l ? Math.Clamp(l[0], 4, 40) : 0; for (int i = 0; i < n; i++) dc.DrawEllipse(Ui.B(Ui.Ink), null, new Point(cx + (r - c - d) * Math.Cos(2 * i * Math.PI / n), cy + (r - c - d) * Math.Sin(2 * i * Math.PI / n)), d, d); }
            else
            {
                dc.DrawRectangle(fill, line, now); var s = now; s.Inflate(-c, -c); if (s.Width > 4 && s.Height > 4) dc.DrawRoundedRectangle(null, red, s, 3, 3); var g = s; if (g.Width > 4 * d && g.Height > 4 * d) g.Inflate(-d - 0.6, -d - 0.6);
                var l = Counts(bars); if (!beam && l.Count > 0) foreach (var p in Around(g, l[0])) dc.DrawEllipse(Ui.B(Ui.Ink), null, p, d, d);
                if (beam && bars.IndexOf(" / ", StringComparison.Ordinal) is > 0 and var cut) for (int k2 = 0; k2 < 2; k2++) { var part = k2 == 0 ? bars[..cut] : bars[cut..]; int n = Math.Clamp(Counts(part.Split(" + Ø")[0]).Sum(), 2, 16), one = Math.Min(n, 8); for (int i = 0; i < n; i++) { int row = i / one, inRow = row == 0 ? one : n - one; double y = k2 == 0 ? g.Top + row * 2.6 * d : g.Bottom - row * 2.6 * d; dc.DrawEllipse(Ui.B(Ui.Ink), null, new Point(inRow == 1 ? g.X : g.X + g.Width * (i % one) / (inRow - 1), y), d, d); } }
            }
            if (Math.Abs(b - b0) > 1 || Math.Abs(hh - h00) > 1) { if (round) dc.DrawEllipse(null, old, new Point(cx, cy), b0 * k / 2, b0 * k / 2); else dc.DrawRectangle(null, old, R(b0, h0)); }
            FormattedText T(string t) => new(t, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 11.5, Ui.B(Ui.Ink), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            var tb = T((round ? "Ø" : "") + Num.Cm(b)); dc.DrawText(tb, new Point(cx - tb.Width / 2, ActualHeight - 16)); if (!round) { var th = T(Num.Cm(h)); dc.DrawText(th, new Point(ActualWidth - 22, cy - th.Height / 2)); }
        }
    }

    // ================================================================= poshtë

    void ResultsFoot(Func<string, string, bool, bool, string, Action, Button> button)
    {
        var f = Forces; var m = _map; int n = Unsent(); bool sel = _ed.One is not null;
        (_sum.Text, var c) = _pulling ? ($"Po merren forcat · {PullPercent()} %", Ui.Orange) : f is null ? (m is null ? "Modeli nuk është dërguar te MIDAS" : "Forcat nuk janë marrë ende", Ui.Orange) : NewerSent ? ("Te MIDAS ka një model më të ri", Ui.Orange) : n > 0 ? ($"{UnsentText()} pas analizës së fundit", Ui.Orange) : ("Forcat janë të këtij modeli", Ui.Green); _sum.Foreground = Ui.B(c);
        if (_pulling) { button("Ndale", "rezNdalePoshte", false, _pullStop is { IsCancellationRequested: false }, "Projekti mbetet me forcat që ka", () => { _pullStop?.Cancel(); Foot(); }); return; }
        if (sel && _ed.One is { } e && RebarKind(e) is { } kind) button($"Hap te {Label(kind)}", "rezHapArmimin", false, true, "Dritarja e armimit të elementit", () => OpenRebar(e));
        bool pull = m is { CanPull: true } && (f is null || NewerSent), send = !pull && (m is not { CanPull: true } || n > 0);
        button("Krijo planet K-SP", "rezPlanet", !pull && !send, true, "DWG, DXF ose PDF; te AutoCAD vizatohen drejt", MakePlans);
        if (pull) button("Merr forcat nga MIDAS", "rezMerrPoshte", true, true, "Modeli i dërguar duhet të jetë i hapur te MIDAS dhe i analizuar; vetëm lexohet", PullForces);
        else if (send) button(m is null ? "Dërgo te MIDAS  →" : "Dërgo përsëri te MIDAS  →", "rezDergoPoshte", true, true, "Hapi 5: modeli i plotë shkon te një dokument bosh", () => Stage(5));
    }

    void MakePlans()
    {
        if (Host.ExportSheets is { } ex && Host.Standalone) SaveFirst(async () => Say(await ex(this, Components.Plan, null))); else if (Host.Design is { } d) SaveFirst(async () => Say(await d(Components.Plan, null, false))); else Segment("Fleta");
    }

    // ================================================================= marrja e forcave

    void PullForces() => SaveFirst(PullNow);

    async System.Threading.Tasks.Task PullNow()
    {
        if (_pulling || _sending) return; if (MapNow() is not { } map) { Say("Modeli nuk është dërguar ende te MIDAS: hapi 5."); return; }
        _pulling = true; _pullOk = null; _pulled.Clear(); _pullText = "Po kërkohet modeli te MIDAS…"; _pullStop = new(); var src = Session.Source; var (live, rules) = (_s.Live, _s.Rules); void Show() { if (_closed || _stage != 6) return; RefreshRight(); } Show();
        try
        {
            var ct = _pullStop.Token; var progress = new Progress<MidasProgress>(p => { if (!_pulling) return; _pulled[p.Step] = (p.Done, p.Total); _pullText = p.Step + (p.Total > 1 ? $": {Kn0(p.Done)} nga {Kn0(p.Total)}" : "") + (p.Note.Length > 0 ? $" ({p.Note})" : ""); Show(); });
            var f = await System.Threading.Tasks.Task.Run(async () => { if (map.Old) map.Renew(Vk.Core.Analysis.StructModel.Of(live, rules)); return await MidasForces.PullAsync(MidasLink.Find(out _) ?? throw new InvalidOperationException("Mungon çelësi i MIDAS-it: ngjite te dritarja \"Lidhjet\"."), VkSettings.Load().MidasUrl, map, progress, null, ct); });
            _pullText = "Kolonat dhe trarët po armohen nga forcat e reja…"; Show();
            await System.Threading.Tasks.Task.Run(() => Session.SetForces(f, src)); string failed = ""; if (Host.SaveDoc is { } doc) try { failed = await System.Threading.Tasks.Task.Run(doc) ?? ""; } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { failed = ex.Message; }
            _pullOk = true; _pullText = $"Forcat e {f.Members.Count} elementeve u morën dhe projekti u armua prej tyre.{(failed.Length > 0 ? " Skedari i projektit nuk u ruajt: " + failed : "")}"; Say(_pullText); ComponentWindow.RefreshAll();
        }
        catch (Exception ex) { bool halt = ex is OperationCanceledException && _pullStop?.IsCancellationRequested == true; if (!halt) VkLog.Write("PLANI-FORCAT", ex); _pullOk = false; _pullText = halt ? "U ndal: projekti nuk ndryshoi." : ex.GetBaseException().Message; Say("Forcat nuk u morën: " + _pullText); }
        finally { _pulling = false; _pullStop?.Dispose(); _pullStop = null; }
        Show();
    }

    void DropForces()
    {
        bool yes; _asking = true; try { yes = MessageBox.Show(this, "Të hiqen forcat e MIDAS-it nga projekti? Kolonat dhe trarët do të armohen përsëri pa to; te MIDAS nuk ndryshon asgjë.", "VAEKU", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes; } finally { _asking = false; } if (!yes) return;
        SaveFirst(async () => { await System.Threading.Tasks.Task.Run(() => Session.SetForces(null)); if (Host.SaveDoc is { } doc) await System.Threading.Tasks.Task.Run(doc); _pullOk = null; _pullText = ""; ComponentWindow.RefreshAll(); Say("Forcat u hoqën."); });
    }
}
