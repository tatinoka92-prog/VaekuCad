using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Sheet = Vk.Core.Drawing.Drawing;

namespace Vk.Core.Edit;

/// <summary>Mjeti "Kuotë" i trarëve: dy pika përgjatë traut dhe ana ku del; ndjek shufrat, zonat dhe mbështetjet dhe del njësoj te fleta K-B.</summary>
public sealed partial class BeamBench
{
    /// <summary>Lartësia e një rreshti kuotash (njësi të pamjes).</summary>
    const double RowD = 5.6;
    readonly List<BeamPin> _pins = new(); string? _dim; BeamNotes? _notesAt; int _notesFor = -1;
    BeamNotes NotesAt { get { if (_notesAt is null || _notesFor != Version) { _notesAt = new BeamNotes(Ln, _hand, Cover, _r); _notesFor = Version; } return _notesAt; } }
    public IReadOnlyList<BeamDim> Notes => _hand.Notes;
    /// <summary>Kuota e zgjedhur.</summary>
    public BeamDim? Note => _dim is null ? null : _hand.Notes.FirstOrDefault(n => n.Id == _dim);
    /// <summary>Gjatësia e kuotës, e matur tani (mm); 0 kur shufra ose zona e saj nuk është më.</summary>
    public double LengthOf(BeamDim n) => NotesAt.Measure(n) is { } m ? m.B - m.A : 0;
    public void PickNote(string id) { Bar = null; Zone = null; Loop = null; _dim = id; Message = ""; Changed?.Invoke(); }

    bool OnNote(string what, Func<HandBeam, BeamDim, string?> f, bool live = false)
    {
        string? id = _dim; if (Note is null) { Message = "Zgjidh një kuotë."; Changed?.Invoke(); return false; } return Do(what, h => f(h, h.Notes.First(n => n.Id == id)), live);
    }
    public bool DeleteNote() { bool ok = OnNote("Kuota u fshi", (h, n) => { h.Notes.Remove(n); return null; }); if (ok) _dim = null; return ok; }
    public bool SetNoteSide(bool up, bool live = false) => OnNote(live ? "" : up ? "Kuota sipër" : "Kuota poshtë", (_, n) => { n.Up = up; return null; }, live);

    /// <summary>
    /// Skaji i kuotës: akset, faqet, skajet e shufrave, kufijtë e zonave dhe mesi i hapësirës; përndryshe 5 cm të plota nga pika e parë ose nga
    /// faqja (Shift = 1 cm, pa kapje). Nga disa shufra me të njëjtin skaj merret ajo me rreshtin më afër miut.
    /// </summary>
    BeamPin PinAt(double s, double y, double tol, bool free)
    {
        _snap = ""; BeamPin? best = null; double at = tol; void Try(double x, string what, Func<BeamPin> make, double plus = 0) { double d = Math.Abs(s - x) + plus; if (!free && d < at) { at = d; best = make(); _snap = what; } }
        double NodeS(int n) => n == 0 ? Ln.Spans[0].S0 : Ln.Spans[n - 1].S1; BeamPin From(double x, string? on) { int n = Enumerable.Range(0, Ln.Spans.Count + 1).MinBy(i => Math.Abs(NodeS(i) - x)); return new BeamPin { Node = n, Ds = Math.Round(x - NodeS(n), 1), On = on }; }
        for (int i = 0; i <= Ln.Spans.Count; i++)
        {
            int n = i; var z = BeamNotes.Support(Ln, n); Try(NodeS(n), z is null ? "skaji i traut" : z.Kind == SupportKind.Knee ? "thyerja" : z.Grid.Length > 0 ? "aksi " + z.Grid : "aksi i mbështetjes", () => new BeamPin { Node = n });
            if (z is not { W: > 0 } w) continue; Try(w.Lo, "faqja", () => new BeamPin { Node = n, Ds = Math.Round(w.Lo - NodeS(n), 1), On = $"{BeamPin.Face}|0" }); Try(w.Hi, "faqja", () => new BeamPin { Node = n, Ds = Math.Round(w.Hi - NodeS(n), 1), On = $"{BeamPin.Face}|1" });
        }
        foreach (var b in Bars) foreach (var (x, end) in new[] { (b.S0, 0), (b.S1, 1) }) Try(x, b.Nr.Length > 0 ? $"skaji i shufrës {b.Nr}" : "skaji i shufrës", () => From(x, $"{BeamPin.Bar}|{b.Id}|{b.Data.Part}|{end}"), tol * (0.02 + 0.2 * Math.Min(1, Math.Abs(_rowY.GetValueOrDefault(b.Id, 1e9) - y) / 60)));
        foreach (var sp in Ln.Spans) { var z = Borders(sp.I); for (int i = 1; i + 1 < z.Count; i++) { int k = i; double x = z[k]; Try(x, "kufiri i zonës", () => From(x, $"{BeamPin.Zone}|{sp.I}|{k}"), tol * 0.02); } Try(sp.Mid, "mesi", () => From(sp.Mid, null), tol * 0.1); }
        if (best is not null) return best; double step = free ? 10 : 50, from = _pins.Count > 0 && NotesAt.S(_pins[0]) is { } p ? p : Ln.SpanAt(s).Face0; return From(Math.Clamp(from + Math.Round((s - from) / step) * step, Ln.S0, Ln.S1), null);
    }

    bool ClickDim(P2 q, BenchMap m, double ts, bool free)
    {
        if (_pins.Count < 2)
        {
            var pin = PinAt(m.S(q.X), q.Y, ts, free); if (_pins.Count == 1 && Math.Abs(NotesAt.S(pin)!.Value - NotesAt.S(_pins[0])!.Value) < 10) { Message = "Kliko një pikë tjetër."; Changed?.Invoke(); return true; }
            _pins.Add(pin); Message = ""; Changed?.Invoke(); return true;
        }
        var n = new BeamDim { A = _pins[0], B = _pins[1], Up = Above(q, m) }; Cancel();
        return Do($"Kuota {Num.Cm5(LengthOf(n))} cm", h => { n.Id = $"k{h.Notes.Select(x => x.Id.Length > 1 && int.TryParse(x.Id.AsSpan(1), out int v) ? v : 0).DefaultIfEmpty(0).Max() + 1}"; h.Notes.Add(n); return null; });
    }
    /// <summary>Miu mbi mesin e traut.</summary>
    bool Above(P2 q, BenchMap m) { var sp = Ln.SpanAt(m.S(q.X)); return q.Y > (sp.Off - sp.H / 2) * m.Ky; }

    string DimPrompt => (_pins.Count switch { 0 => "Kuotë: kliko pikën e parë", 1 => "Kliko pikën e dytë", _ => "Kliko sipër ose poshtë traut: aty del kuota" }) + (_snap.Length > 0 && _pins.Count < 2 ? " · " + _snap : "");

    // ------------------------------------------------------------------ vizatimi

    /// <summary>Rreshtat e kuotave jashtë shufrave të nxjerra; kthen sa vend zunë.</summary>
    double DrawDims(Sheet d, BenchMap m, double y0, int dir, double w)
    {
        var rows = NotesAt.Rows(_hand.Notes, dir > 0, (a, b) => b > _s0 && a < _s1 ? (a, b) : null); var texts = d.Items.OfType<Text>().Select(TextBoxOf).Concat(d.Items.OfType<Circle>().Where(c => !c.Fill && c.R > 1.5).Select(c => new Box(c.C.X - c.R, c.C.Y - c.R, c.C.X + c.R, c.C.Y + c.R))).ToList(); var axes = Ln.Supports.Where(z => z.Kind != SupportKind.Knee).Select(z => m.X(z.S)).ToList();
        for (int i = 0; i < rows.Count; i++)
            foreach (var (n, a, b) in rows[i])
            {
                double y = y0 + dir * i * RowD; string lay = n.Id == _dim ? Layers.Live : Layers.Dim, key = $"kuote|{n.Id}"; foreach (var (pin, s) in new[] { (n.A, NotesAt.S(n.A)!.Value), (n.B, NotesAt.S(n.B)!.Value) })
                {
                    double x = m.X(s); if (x < 0 || x > w) continue; double from = BeamNotes.BarOf(pin) is { } id && _rowY.TryGetValue(id, out double r) && Math.Sign(r) == dir ? r : Math.Sign(dir) * (dir > 0 ? Ln.SpanAt(s).Off * m.Ky + 2 : -((Ln.SpanAt(s).Off - Ln.SpanAt(s).H) * m.Ky - 2));
                    foreach (var (p, q) in Gaps(x, from, y, texts)) d.Add(new Line(new P2(x, p), new P2(x, q), n.Id == _dim ? Layers.Live : Layers.Soft));
                }
                DimLine(d, m, a, b, y, lay, key, w, axes);
            }
        return rows.Count * RowD;
    }
    /// <summary>Vija e hollë nga <paramref name="y0"/> te <paramref name="y1"/>, e ndërprerë te shkrimet.</summary>
    internal static List<(double, double)> Gaps(double x, double y0, double y1, IEnumerable<Box> texts)
    {
        double lo = Math.Min(y0, y1), hi = Math.Max(y0, y1); var res = new List<(double, double)>(); foreach (var b in texts.Where(b => b.MinX < x + 0.3 && b.MaxX > x - 0.3 && b.MaxY > lo && b.MinY < hi).OrderBy(b => b.MinY)) { if (b.MinY > lo + 0.3) res.Add((lo, b.MinY)); lo = Math.Max(lo, b.MaxY); } if (hi > lo + 0.3) res.Add((lo, hi)); return res;
    }
    /// <summary>Sa zhvendoset anash një shkrim me gjerësi <paramref name="tw"/> te mesi i x0–x1, që asnjë aks të mos e presë; 0 kur nuk ka vend.</summary>
    internal static double Aside(double x0, double x1, double tw, IEnumerable<double> axes)
    {
        double c = (x0 + x1) / 2, r = tw / 2 + 0.7; var l = axes.ToList(); if (l.All(x => Math.Abs(x - c) >= r)) return 0; return l.SelectMany(x => new[] { x - r - 0.01, x + r + 0.01 }).Where(q => q - tw / 2 > x0 + 0.5 && q + tw / 2 < x1 - 0.5 && l.All(x => Math.Abs(x - q) >= r)).Select(q => q - c).OrderBy(Math.Abs).FirstOrDefault();
    }
    static void DimLine(Sheet d, BenchMap m, double a, double b, double y, string lay, string? key, double w, IEnumerable<double>? axes = null)
    {
        double x0 = Math.Max(0, m.X(a)), x1 = Math.Min(w, m.X(b)); d.Add(new Line(new P2(x0, y), new P2(x1, y), lay) { Note = key }); foreach (double x in new[] { m.X(a), m.X(b) }) if (x >= 0 && x <= w) { d.Add(new Line(new P2(x, y - 1), new P2(x, y + 1), lay)); d.Add(new Line(new P2(x - 0.7, y - 0.7), new P2(x + 0.7, y + 0.7), lay)); }
        string t = Num.Cm5(b - a); double tw = TextMetrics.Width(t, Ts, lay == Layers.Live), c = tw < x1 - x0 ? (x0 + x1) / 2 + (axes is null ? 0 : Aside(x0, x1, tw, axes)) : x1 + tw / 2 + 1; d.Add(new Text(new P2(c, y + 0.7), Ts, t, lay == Layers.Live ? lay : Layers.Text, HA.Center, VA.Bottom, 0, lay == Layers.Live) { Note = key });
    }

    /// <summary>Kuota që po vendoset.</summary>
    void DrawPins(Sheet d, BenchMap m, P2 at)
    {
        double yb = (Sp.Off - Sp.H) * m.Ky, yt = Sp.Off * m.Ky; void V(double s) { double x = m.X(s); if (x >= 0 && x <= m.W) d.Add(new Line(new P2(x, Math.Min(yb - 4, at.Y)), new P2(x, Math.Max(yt + 4, at.Y)), Layers.LiveDash)); }
        var l = _pins.Select(q => NotesAt.S(q)).Where(s => s is not null).Select(s => s!.Value).ToList(); if (l.Count < 2) l.Add(m.S(at.X)); foreach (double s in l.Distinct()) V(s); if (l.Count > 1 && Math.Abs(l[1] - l[0]) > 1) DimLine(d, m, Math.Min(l[0], l[1]), Math.Max(l[0], l[1]), at.Y, Layers.Live, null, m.W);
    }
}
