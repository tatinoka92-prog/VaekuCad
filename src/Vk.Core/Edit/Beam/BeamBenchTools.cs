using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Sheet = Vk.Core.Drawing.Drawing;

namespace Vk.Core.Edit;

public sealed partial class BeamBench
{
    // ================================================================== mjeti dhe vlerat e shufrës që vizatohet

    BenchTool _tool = BenchTool.Select; int _dia = 16, _count = 2, _layer = 1; BarFace? _face;
    readonly List<(double S, double Y)> _pts = new(); (double S, double Y)? _at; string _snap = "";
    readonly List<Dot> _dots = new(); int _card = -1; P2? _secAt;

    public BenchTool Tool { get => _tool; set { Cancel(); _tool = value; Message = ""; Changed?.Invoke(); } }
    /// <summary>Ø, copa, shtresa dhe faqja e shufrës që vizatohet; faqja null = sipas vendit të klikimit.</summary>
    public int DrawDia { get => _dia; set { _dia = value; Changed?.Invoke(); } }
    public int DrawCount { get => _count; set { _count = Math.Clamp(value, 1, 20); Changed?.Invoke(); } }
    public int DrawLayer { get => _layer; set { _layer = Math.Clamp(value, 1, 3); Changed?.Invoke(); } }
    public BarFace? DrawFace { get => _face; set { _face = value; Changed?.Invoke(); } }

    /// <summary>Lë vizatimin e nisur; mjeti mbetet.</summary>
    public void Cancel() { _pts.Clear(); _pins.Clear(); _dots.Clear(); _at = null; _secAt = null; _snap = ""; _drag = null; _card = -1; }
    public bool Drawing => _pts.Count > 0 || _pins.Count > 0 || _dots.Count > 0;
    /// <summary>Prerja ku po zgjidhen shufrat e një stafe (−1 = asnjë).</summary>
    public int DotCard => _dots.Count > 0 ? _card : -1;
    /// <summary>Pika e parë është vënë: gjatësia mund të shkruhet.</summary>
    public bool Typing => _pts.Count > 0 && (Lines(_tool) || _tool is BenchTool.Move or BenchTool.Copy or BenchTool.Stretch);

    static bool OnSection(BenchTool t) => t is BenchTool.Loop or BenchTool.Tie or BenchTool.Rhomb;
    static bool Lines(BenchTool t) => t is BenchTool.Straight or BenchTool.Hook or BenchTool.Crank or BenchTool.U or BenchTool.Poly;

    /// <summary>Çfarë pritet nga përdoruesi (rreshti poshtë pamjes).</summary>
    public string Prompt
    {
        get
        {
            if (Locked.Length > 0) return Locked;
            string bar = $"{_count}Ø{_dia}", l = _at is { } a && _pts.Count > 0 ? $" · L = {Num.Cm(Math.Abs(a.S - _pts[^1].S))} cm" : "";
            return _tool switch
            {
                BenchTool.Dim => DimPrompt,
                BenchTool.Select => Note is { } nt ? $"Kuota {Num.Cm5(LengthOf(nt))} cm: tërhiqe sipër ose poshtë traut; Delete e fshin" : Bar is not null ? "Tërhiq skajet ose mesin e shufrës; Delete e fshin" : "Kliko një shufër, një zonë stafash ose një segment",
                BenchTool.Straight or BenchTool.Hook => _pts.Count == 0 ? $"{bar} {(_tool == BenchTool.Hook ? "me grepa" : "e drejtë")}: kliko pikën e parë (sipër ose poshtë në tra)" : $"Kliko pikën e dytë, ose shkruaj gjatësinë{l}",
                BenchTool.Crank => _pts.Count switch { 0 => $"{bar} e përthyer: kliko fillimin", 1 => $"Kliko vendin ku kthen 45°{l}", _ => $"Kliko fundin{l}" },
                BenchTool.U => _pts.Count == 0 ? $"{bar} në formë U: kliko anën e mbyllur" : $"Kliko fundin e krahëve, ose shkruaj gjatësinë{l}",
                BenchTool.Poly => _pts.Count < 2 ? $"{bar} polilinjë: kliko kulmet" : $"Kulmi tjetër, ose Enter për ta mbaruar{l}",
                BenchTool.Extra => $"{bar} shtesë: kliko pranë mbështetjes (sipër) ose në mes të segmentit (poshtë)",
                BenchTool.Loop => _dots.Count == 0 ? "Stafë e mbyllur: te prerja kliko shufrën e parë" : "Kliko shufrën e dytë",
                BenchTool.Tie => _dots.Count == 0 ? "Stafë C: te prerja kliko shufrën e parë" : "Kliko shufrën e dytë",
                BenchTool.Rhomb => _dots.Count < 3 ? $"Stafë me kënde: te prerja kliko shufrat ({_dots.Count})" : $"{_dots.Count} shufra · Enter e mbyll stafën",
                BenchTool.Zone => "Kliko ku ndahet zona e stafave",
                BenchTool.Move or BenchTool.Copy => Bar is null ? "Kliko shufrën" : _pts.Count == 0 ? "Kliko pikën e kapjes" : $"Kliko vendin e ri{(_at is { } q ? $" · {Num.Cm(Math.Abs(q.S - _pts[0].S))} cm" : "")}",
                BenchTool.Stretch => Bar is null ? "Kliko shufrën pranë skajit që zgjatet" : _pts.Count == 0 ? "Kliko pranë skajit që zgjatet" : $"Kliko fundin e ri{(_at is { } q ? $" · {(Math.Abs(q.S - _pts[0].S) < 1 ? "0" : (_stretchRight == q.S > _pts[0].S ? "+" : "−") + Num.Cm(Math.Abs(q.S - _pts[0].S)))} cm" : "")}",
                BenchTool.Cut => "Kliko shufrën ku pritet (mbivendosja l0 vihet vetë; me Shift pa të)",
                BenchTool.Mirror => "Kliko shufrën që pasqyrohet ndaj mesit të segmentit",
                _ => "",
            };
        }
    }

    // ================================================================== kapja (snap)

    /// <summary>Pika e kapur përgjatë traut: akset, faqet, skajet e shufrave, zonat; përndryshe hapa 5 cm nga pika e fundit ose nga faqja.</summary>
    double Snap(double s, double tol, bool free = false)
    {
        _snap = ""; double from = _pts.Count > 0 ? _pts[^1].S : Sp.Face0; if (free) return s; double best = tol, at = double.NaN;
        void Try(double x, string what) { double d = Math.Abs(s - x); if (d < best) { best = d; at = x; _snap = what; } }
        foreach (var z in Ln.Supports.Where(z => z.Kind != SupportKind.Knee)) { Try(z.S, z.Grid.Length > 0 ? "aksi " + z.Grid : "aksi i mbështetjes"); Try(z.Lo, "faqja"); Try(z.Hi, "faqja"); }
        Try(Sp.Mid, "mesi"); var (lo, hi) = Limits(_dia); Try(lo, "skaji i traut"); Try(hi, "skaji i traut");
        foreach (var b in Bars.Where(b => b.Id != Bar || _tool == BenchTool.Copy)) { Try(b.S0, "skaji i shufrës"); Try(b.S1, "skaji i shufrës"); }
        if (_drag?.Kind != "kufi") foreach (double x in Borders()) Try(x, "kufiri i zonës");
        if (!double.IsNaN(at)) return at; double step = from + Math.Round((s - from) / 50) * 50; return step;
    }
    /// <summary>Faqja nga vendi i klikimit: mbi mes të traut sipër, përndryshe poshtë.</summary>
    BarFace FaceAt(double s, double y, BenchMap m) { if (_face is { } f) return f; var sp = Ln.SpanAt(s); return y > (sp.Off - sp.H / 2) * m.Ky ? BarFace.Top : BarFace.Bottom; }
    BarFace _drawFace = BarFace.Bottom;

    // ================================================================== klikimet te pamja

    public readonly record struct BenchHit(string Kind, string Id, int Index);
    public static BenchHit Parse(string? note)
    {
        if (string.IsNullOrEmpty(note)) return default; var p = note.Split('|'); int.TryParse(p[^1], out int i); return new(p[0], p.Length > 1 ? p[1] : "", i);
    }
    /// <summary>Pjesa e pamjes nën miun: shufrat dhe prerjet para zonave, zonat para segmentit.</summary>
    /// <param name="prefer">Shufra që merret e para kur disa janë njëra mbi tjetrën (e zgjedhura).</param>
    public static BenchHit HitAt(Sheet d, P2 q, double tol, string? prefer = null)
    {
        string? best = null; double at = double.MaxValue;
        foreach (var it in d.Items)
        {
            if (it.Note is not { Length: > 0 } n) continue; int rank = n.StartsWith("pika") || n.StartsWith("rresht") ? 0 : n.StartsWith("prerja") ? 1 : n.StartsWith("shufra") || n.StartsWith("kuote") ? 2 : n.StartsWith("stafa") ? 3 : n.StartsWith("kufi") ? 4 : n.StartsWith("zona") ? 5 : 9;
            double dist = it switch
            {
                PLine l => Enumerable.Range(1, Math.Max(0, l.Pts.Count - 1)).Select(i => Columns.DistToSeg(q, l.Pts[i - 1], l.Pts[i])).Append(l.Closed && l.Pts.Count > 2 ? Columns.DistToSeg(q, l.Pts[^1], l.Pts[0]) : double.MaxValue).Min(),
                Line l => Columns.DistToSeg(q, l.A, l.B),
                Circle c => Math.Max(0, (q - c.C).Len - c.R),
                Text t => TextBoxOf(t).Contains(q) ? 0 : double.MaxValue,
                Hatch h => Geo.Inside(h.Boundary, q) ? 0 : double.MaxValue,
                _ => double.MaxValue,
            };
            if (dist > tol) continue; double score = rank * 100 + dist - (prefer is not null && n == "shufra|" + prefer ? 50 : 0); if (score < at) { at = score; best = n; }
        }
        return Parse(best);
    }
    static Box TextBoxOf(Text t)
    {
        double w = TextMetrics.Width(t.S, t.H, t.Bold), x = t.At.X - (t.Ha == HA.Center ? w / 2 : t.Ha == HA.Right ? w : 0), y = t.At.Y - (t.Va == VA.Middle ? t.H / 2 : t.Va == VA.Top ? t.H : 0);
        return new Box(x, y, x + w, y + t.H).Inflate(0.6);
    }

    /// <summary>Klikim te pamja në lartësi. Kthen true kur diçka ndodhi.</summary>
    public bool Click(P2 q, BenchMap m, Sheet view, double tol, bool shift = false)
    {
        double s = m.S(q.X), ts = tol / m.K; var hit = HitAt(view, q, tol, _tool == BenchTool.Select ? null : Bar);
        if (_tool == BenchTool.Select || Locked.Length > 0) return PickHit(hit);
        if (OnSection(_tool)) { Message = "Kjo stafë vizatohet te prerjet poshtë: kliko shufrat e saj."; Changed?.Invoke(); return true; }
        switch (_tool)
        {
            case BenchTool.Extra: if (Ln.SpanAt(s).I != _span) KeepTool(() => Span = Ln.SpanAt(s).I); return AddExtra(s, _count, _dia);
            case BenchTool.Zone: return SplitZone(Snap(s, ts, shift));
            case BenchTool.Dim: return ClickDim(q, m, ts, shift);
            case BenchTool.Cut:
                if (hit.Kind != "shufra") { Message = "Kliko mbi një shufër."; Changed?.Invoke(); return true; }
                return CutAt(hit.Id, Snap(s, ts), !shift);
            case BenchTool.Mirror: if (hit.Kind == "shufra") Bar = hit.Id; return Mirror();
            case BenchTool.Move or BenchTool.Copy or BenchTool.Stretch:
                if (Bar is null) { if (hit.Kind != "shufra") { Message = "Kliko mbi një shufër."; Changed?.Invoke(); return true; } Pick(hit.Id); }
                else if (_pts.Count == 0 && hit.Kind == "shufra" && hit.Id != Bar) Pick(hit.Id);
                if (Selected is not { } b) return false;
                if (_pts.Count == 0)
                {
                    if (_tool == BenchTool.Stretch) { _stretchRight = Math.Abs(s - b.S1) < Math.Abs(s - b.S0); _pts.Add((_stretchRight ? b.S1 : b.S0, q.Y)); }
                    else _pts.Add((Math.Abs(s - b.S0) < ts ? b.S0 : Math.Abs(s - b.S1) < ts ? b.S1 : s, q.Y));
                    Changed?.Invoke(); return true;
                }
                double to = Snap(s, ts, shift), from = _pts[0].S; var tool = _tool; Cancel();
                if (tool == BenchTool.Stretch) return SetRange(_stretchRight ? b.S0 : to, _stretchRight ? to : b.S1) | Say($"skaji te {Where(to)}");
                BarFace? face = b.Face == BarFace.Side ? null : FaceNear(q.Y, m, b.Face);
                return Place((b.S0 + b.S1) / 2 + to - from, face, tool == BenchTool.Copy);
        }
        if (!Lines(_tool)) return false;
        if (_pts.Count == 0) { _drawFace = FaceAt(s, q.Y, m); if (Ln.SpanAt(s).I != _span && s > Ln.S0 && s < Ln.S1 && Math.Abs(s - Sp.Mid) > Sp.L / 2 + 600) KeepTool(() => Span = Ln.SpanAt(s).I); }
        return AddPoint(Snap(s, ts, shift), q.Y / m.Ky);
    }
    bool _stretchRight;
    /// <summary>Zgjedhja e segmentit gjatë vizatimit pa humbur mjetin.</summary>
    void KeepTool(Action go) { var t = _tool; go(); _tool = t; }
    bool Say(string t) { Message = $"{t} · {Verdict(_span)}"; Changed?.Invoke(); return true; }
    string Where(double s) { double a = s - Sp.S0, b = Sp.S1 - s; return a < b ? $"{Num.Cm(Math.Abs(a))} cm nga {SupName(Sp.Left)}" : $"{Num.Cm(Math.Abs(b))} cm nga {SupName(Sp.Right)}"; }
    /// <summary>Faqja kur shufra zhvendoset: ndryshon vetëm kur miu kalon qartë në gjysmën tjetër të traut.</summary>
    BarFace FaceNear(double y, BenchMap m, BarFace was) { double mid = (Sp.Off - Sp.H / 2) * m.Ky; return was == BarFace.Top ? y < mid ? BarFace.Bottom : was : y > mid ? BarFace.Top : was; }

    bool PickHit(BenchHit hit)
    {
        switch (hit.Kind)
        {
            case "shufra": Message = ""; Pick(hit.Id); return true;
            case "pika": Message = ""; Pick(hit.Id); return true;
            case "kuote": PickNote(hit.Id); return true;
            case "zona": Message = ""; Pick(null, hit.Index); return true;
            case "stafa": Message = ""; int.TryParse(hit.Id, out int z); Pick(null, z, hit.Index); return true;
            case "hapesira": Message = ""; if (hit.Index == _span) Pick(null); else Span = hit.Index; return true;
            default: if (Bar is null && Zone is null && Note is null) return false; Pick(null); return true;
        }
    }

    bool AddPoint(double s, double y)
    {
        if (_pts.Count > 0 && _tool != BenchTool.Poly && Math.Abs(s - _pts[^1].S) < 50) { Message = "Pikat janë shumë afër."; Changed?.Invoke(); return true; }
        _pts.Add((s, y)); int need = _tool switch { BenchTool.Crank => 3, BenchTool.Poly => 99, _ => 2 };
        if (_pts.Count < need) { Message = ""; Changed?.Invoke(); return true; }
        return Finish();
    }

    /// <summary>Gjatësia e shkruar: vendos pikën tjetër në drejtimin e miut (mm).</summary>
    public bool TypeLength(double len)
    {
        if (len <= 0 || _pts.Count == 0) return false; double dir = _at is { } a && a.S < _pts[^1].S ? -1 : 1;
        if (_tool == BenchTool.Stretch && Selected is { } b) { Cancel(); return SetRange(_stretchRight ? b.S0 : b.S1 - len, _stretchRight ? b.S0 + len : b.S1); }
        if (_tool is BenchTool.Move or BenchTool.Copy && Selected is { } c) { bool copy = _tool == BenchTool.Copy; Cancel(); return Place((c.S0 + c.S1) / 2 + dir * len, null, copy); }
        return Lines(_tool) && AddPoint(_pts[^1].S + dir * len, _at?.Y ?? _pts[^1].Y);
    }

    /// <summary>Enter: mbaron polilinjën ose stafën me kënde.</summary>
    public bool Enter() => _tool == BenchTool.Poly && _pts.Count >= 2 || _tool == BenchTool.Rhomb && _dots.Count >= 3 ? Finish() : false;
    /// <summary>Esc: së pari lë vizatimin, pastaj mjetin, pastaj zgjedhjen.</summary>
    public void Escape() { if (Drawing) Cancel(); else if (_tool != BenchTool.Select) _tool = BenchTool.Select; else { Bar = null; Zone = null; Loop = null; _dim = null; } Message = ""; Changed?.Invoke(); }

    bool Finish()
    {
        if (_tool == BenchTool.Rhomb) return FinishLoop();
        var pts = Shape(_pts, out string err); string made = ""; var tool = _tool; var face = _drawFace; if (pts is null) { Cancel(); Message = err; Changed?.Invoke(); return true; }
        Cancel(); if (tool is BenchTool.U && face == BarFace.Side) face = BarFace.Bottom; double l = Num.Up(BeamHand.Len(pts.Select(q => { var (s, zr, sp) = BeamHand.Place(Ln, q); return sp.Plane(s, zr); }).ToList()) - 0.5, 50);
        if (l > _r.MaxBarLength + 1) { Message = $"Shufra del {Num.Cm(l)} cm: më e gjatë se shufra e tregut ({Num.Cm(_r.MaxBarLength)} cm)."; Changed?.Invoke(); return true; }
        bool ok = Do($"+ {_count}Ø{_dia} L={Num.Cm(l)}", h => { made = AddBar(h, pts, _count, _dia, face); return null; }); if (ok) Pick(made); return true;
    }

    /// <summary>Kulmet e shufrës nga pikat e klikuara (edhe për pamjen e gjallë).</summary>
    List<HandPt>? Shape(IReadOnlyList<(double S, double Y)> q, out string err)
    {
        err = ""; bool bottom = _drawFace == BarFace.Bottom; double S(int i) => Inside(q[i].S, _dia); double Dz(double s) => _drawFace == BarFace.Side ? Ln.SpanAt(s).H / 2 : Depth(Ln.SpanAt(s), _dia, _layer);
        switch (_tool)
        {
            case BenchTool.Straight or BenchTool.Hook:
            {
                double a = S(0), b = S(1); if (Math.Abs(b - a) < 100) { err = "Shufra është më e shkurtër se 10 cm."; return null; } string end = _tool == BenchTool.Hook && _drawFace != BarFace.Side ? "90°" : "drejt"; return Run(a, b, bottom, Dz((a + b) / 2), end, end, _dia);
            }
            case BenchTool.U:
            {
                double a = S(0), b = S(1); var sp = Ln.SpanAt((a + b) / 2); double dz = Depth(sp, _dia, _layer); if (Math.Abs(b - a) < 100) { err = "Krahët janë më të shkurtër se 10 cm."; return null; }
                return new() { BeamHand.Anchor(sp, b, -dz), BeamHand.Anchor(sp, a, -dz), BeamHand.Anchor(sp, a, -sp.H + dz), BeamHand.Anchor(sp, b, -sp.H + dz) };
            }
            case BenchTool.Crank:
            {
                if (q.Count < 3) { return q.Count == 2 && Math.Abs(S(0) - S(1)) > 100 ? Run(S(0), S(1), bottom, Dz(S(0)), "drejt", "drejt", _dia) : null; }
                double a = S(0), b = S(1), c = S(2); var sp = Ln.SpanAt(b); double dz = Dz(b), rise = sp.H - 2 * dz, dir = Math.Sign(b - a); if ((c - b) * dir < rise + 100) { err = $"Pas kthesës 45° duhen të paktën {Num.Cm(rise + 100)} cm."; return null; }
                double z0 = bottom ? -sp.H + dz : -dz, z1 = bottom ? -dz : -sp.H + dz; return new() { BeamHand.Anchor(sp, a, z0), BeamHand.Anchor(sp, b, z0), BeamHand.Anchor(sp, b + dir * rise, z1), BeamHand.Anchor(sp, c, z1) };
            }
            default:
            {
                var res = new List<HandPt>();
                for (int i = 0; i < q.Count; i++)
                {
                    double s = S(i); var sp = Ln.SpanAt(s); double dz = Depth(sp, _dia, _layer), zr = Math.Clamp(q[i].Y - sp.Off, -sp.H + dz, -dz); if (zr > -dz - 60) zr = -dz; else if (zr < -sp.H + dz + 60) zr = -sp.H + dz;
                    // pjesa pothuajse e drejtë bëhet e drejtë; pothuajse vertikale bëhet vertikale
                    if (res.Count > 0) { var (s0, z0, _) = BeamHand.Place(Ln, res[^1]); if (Math.Abs(zr - z0) < 40) zr = z0; if (Math.Abs(s - s0) < 40) s = s0; if (Math.Abs(s - s0) + Math.Abs(zr - z0) < 30) continue; }
                    res.Add(BeamHand.Anchor(sp, s, zr));
                }
                if (res.Count < 2) { err = "Duhen të paktën dy kulme."; return null; } return res;
            }
        }
    }

    // ================================================================== klikimet te prerja

    /// <summary>Shufra më e afërt e prerjes (njësi pamjeje).</summary>
    public Dot? DotNear(int card, P2 q, double tol)
    {
        Dot? best = null; double at = tol; foreach (var o in DotsAt(_cuts[card])) { double d = (SecAt(o.V, o.Zr) - q).Len; if (d < at) { at = d; best = o; } } return best;
    }
    public bool ClickSection(int card, P2 q, Sheet view, double tol)
    {
        if (card < 0 || card >= _cuts.Length) return false;
        if (!OnSection(_tool) || Locked.Length > 0) return PickHit(HitAt(view, q, tol));
        if (_card >= 0 && _card != card) { _dots.Clear(); }
        _card = card; if (DotNear(card, q, Math.Max(tol * 3, 4)) is not { } o) { Message = "Kliko afër një shufre."; Changed?.Invoke(); return true; }
        if (_dots.Any(d => d.Id == o.Id && d.Index == o.Index && Math.Abs(d.Zr - o.Zr) < 1)) { if (_tool == BenchTool.Rhomb && _dots.Count >= 3) return FinishLoop(); return true; }
        _dots.Add(o); Message = ""; if (_tool != BenchTool.Rhomb && _dots.Count == 2) return FinishLoop(); Changed?.Invoke(); return true;
    }
    public void MoveSection(int card, P2 q) { _card = _dots.Count > 0 ? _card : card; _secAt = q; }

    bool FinishLoop()
    {
        int zi = ZoneAt(_cuts[Math.Max(0, _card)]); var z = Stirrups().Zones[zi]; var loop = LoopOf(_tool, _dots, z.Dia); var tool = _tool; Cancel(); if (loop is null) { Message = "Kjo stafë nuk formohet nga këto shufra."; Changed?.Invoke(); return true; }
        bool ok = AddLoop(_loopAll ? null : zi, loop, tool switch { BenchTool.Tie => "+ stafë C", BenchTool.Loop => "+ stafë e mbyllur", _ => "+ stafë me kënde" }); if (ok) Pick(null, zi, Math.Max(0, Stirrups().Zones[zi].Loops.Count - 1)); return true;
    }

    /// <summary>Stafa rreth shufrave të klikuara; te faqet e traut ndjek stafën e jashtme.</summary>
    HandLoop? LoopOf(BenchTool tool, IReadOnlyList<Dot> d, int dia)
    {
        var outer = BeamHand.Outer(Sp, Cover, dia); double w = outer.Pts[1].X, zb = outer.Pts[0].Y, zt = outer.Pts[2].Y; double E(Dot o) => (o.Dia + dia) / 2.0; double X(double v) => Math.Clamp(v, -w, w);
        // shtresa e parë rri te cepi i stafës: vija e saj del te mbulesa
        double Up(Dot o, bool top) => top ? (o.Zr + E(o) > zt - 12 ? zt : o.Zr + E(o)) : o.Zr - E(o) < zb + 12 ? zb : o.Zr - E(o);
        if (tool == BenchTool.Loop)
        {
            if (d.Count < 2) return null; var l = d.MinBy(o => o.V); var r = d.MaxBy(o => o.V); var t = d.MaxBy(o => o.Zr); var b = d.MinBy(o => o.Zr); double x0 = X(l.V - E(l)), x1 = X(r.V + E(r)), y0 = Up(b, false), y1 = Up(t, true);
            // dy shufra në të njëjtin rresht: stafa merr gjithë lartësinë
            if (t.Zr - b.Zr < 60) (y0, y1) = (zb, zt); return x1 - x0 < 30 || y1 - y0 < 30 ? null : BeamHand.Rect(x0, x1, y0, y1);
        }
        if (tool == BenchTool.Tie)
        {
            if (d.Count < 2) return null; var a = d[0]; var b = d[1]; if (a.Zr > b.Zr + 1 || Math.Abs(a.Zr - b.Zr) <= 1 && a.V > b.V) (a, b) = (b, a);
            P2 pa = new(a.V, a.Zr), pb = new(b.V, b.Zr), dir = pb - pa; if (dir.Len < 60) return null; var u = dir.Unit; var n = u.Perp;
            // grepat kthehen nga brenda e traut, që të mos dalin te mbulesa
            if (((pa + pb) * 0.5).Dot(n) - new P2(0, -Sp.H / 2).Dot(n) > 1) { (a, b, pa, pb) = (b, a, pb, pa); u *= -1; n *= -1; }
            P2 p0 = pa - (u + n) * E(a), p1 = pb + (u - n) * E(b); P2 In(P2 q, Dot o) => new(X(q.X), Math.Abs(u.Y) > 0.7 ? Up(o, o.Zr > -Sp.H / 2) : Math.Clamp(q.Y, zb, zt)); return new HandLoop { Kind = HandLoop.Tie, Pts = { In(p0, a), In(p1, b) } };
        }
        // me kënde: mbështjellja e shufrave, e zgjeruar sa rrezja e shufrës dhe stafës
        var hull = Hull(d.Select(o => new P2(o.V, o.Zr)).ToList()); if (hull.Count < 3) return null; var off = Geo.Offset(hull, d.Max(E)); if (off.Count < 3) return null; return new HandLoop { Kind = HandLoop.Poly, Pts = off.Select(q => new P2(X(q.X), Math.Clamp(q.Y, zb, zt))).ToList() };
    }
    static List<P2> Hull(List<P2> p)
    {
        p = p.Distinct().OrderBy(q => q.X).ThenBy(q => q.Y).ToList(); if (p.Count < 3) return p; var h = new List<P2>();
        foreach (int pass in new[] { 0, 1 })
        {
            int start = h.Count; foreach (var q in pass == 0 ? p : Enumerable.Reverse(p)) { while (h.Count - start >= 2 && (h[^1] - h[^2]).Cross(q - h[^2]) <= 1e-6) h.RemoveAt(h.Count - 1); h.Add(q); } h.RemoveAt(h.Count - 1);
        }
        return h;
    }

    // ================================================================== tërheqja me mi

    BenchGrip? _drag; HandBeam? _before; double _dragS0, _dragS1, _dragFrom;
    public bool Dragging => _drag is not null;
    /// <summary>Kapja nën miun (te pamja).</summary>
    public BenchGrip? GripAt(P2 q, BenchMap m, double tol) { BenchGrip? best = null; double at = tol * 1.6; foreach (var g in Grips(m)) { double d = g.Kind == "kufi" ? Math.Abs(g.At.X - q.X) + (Math.Abs(g.At.Y - q.Y) < 6 ? 0 : 99) : (g.At - q).Len; if (d < at) { at = d; best = g; } } return best; }

    public bool StartDrag(P2 q, BenchMap m, Sheet view, double tol)
    {
        if (_tool != BenchTool.Select || Locked.Length > 0) return false; var g = GripAt(q, m, tol); if (g is null && HitAt(view, q, tol) is { Kind: "prerja" } c) g = new("prerja", c.Index, q); if (g is null && HitAt(view, q, tol) is { Kind: "kuote" } k) { if (_dim != k.Id) PickNote(k.Id); g = new("kuote", 0, q); } if (g is null) return false;
        _drag = g; _before = _hand; _dragFrom = m.S(q.X); if (Selected is { } b) (_dragS0, _dragS1) = (b.S0, b.S1); return true;
    }
    /// <summary>Gjatë tërheqjes armimi dhe kontrolli rillogariten menjëherë; lëshimi hyn te zbrapsja si një ndryshim i vetëm.</summary>
    public void DragTo(P2 q, BenchMap m, double tol, bool free = false)
    {
        if (_drag is not { } g) return; double s = m.S(q.X), ts = tol / m.K;
        switch (g.Kind)
        {
            case "prerja": MoveCut(g.I, s); return;
            case "kuote": if (Note is { } nt && Above(q, m) is var up && up != nt.Up) SetNoteSide(up, live: true); return;
            case "kufi": MoveBorder(g.I, Snap(s, ts, free), live: true); return;
            case "skaji": { double to = DragSnap(s, g.I == 0 ? _dragS1 : _dragS0, ts, free); Edit("", (_, b) => Reshape(b, g.I == 0 ? Math.Min(to, _dragS1 - 100) : _dragS0, g.I == 0 ? _dragS1 : Math.Max(to, _dragS0 + 100)), live: true); return; }
            case "mesi": { double d = Math.Round((s - _dragFrom) / 50) * 50; if (free) d = s - _dragFrom; double now = Selected?.S0 ?? _dragS0; var (lo, hi) = Limits(Selected?.Data.Dia ?? _dia); d = Math.Clamp(d, lo - _dragS0, hi - _dragS1); Edit("", (_, b) => Slide(b, _dragS0 + d - now), live: true); return; }
        }
    }
    /// <summary>Skaji i shufrës: kapjet e zakonshme, përndryshe gjatësi e plotë 5 cm.</summary>
    double DragSnap(double s, double other, double tol, bool free) { double at = Snap(s, tol, free); if (_snap.Length > 0 || free) return at; return other + Math.Round((s - other) / 50) * 50; }
    /// <summary>Esc gjatë tërheqjes: armimi kthehet si ishte.</summary>
    public void CancelDrag() { if (_drag is null) return; _drag = null; _snap = ""; if (_before is { } h && !ReferenceEquals(h, _hand)) { _hand = h; Put(); } _before = null; Message = ""; Changed?.Invoke(); }
    /// <summary>Delete: shufra, stafa ose zona e zgjedhur.</summary>
    public bool DeletePicked() => Note is not null ? DeleteNote() : Bar is not null ? Delete() : Zone is { } z ? Loop is { } l ? RemoveLoop(z, l) : RemoveZone(z) : false;
    public void EndDrag()
    {
        if (_drag is null) return; var g = _drag.Value; _drag = null; _snap = "";
        if (g.Kind != "prerja" && _before is not null && !ReferenceEquals(_before, _hand)) { _undo.Add(_before); _redo.Clear(); string t = g.Kind == "kuote" ? $"Kuota {(Note?.Up == true ? "sipër" : "poshtë")}" : Selected is { } b && g.Kind != "kufi" ? $"{b.Text} L={Num.Cm(b.Length)}" : "Zonat e stafave " + string.Join(" + ", Stirrups().Zones.Select((_, k) => Num.Cm(Math.Round(ZoneLen(k))))); Message = $"{t} · {Verdict(_span)}"; } _before = null; Changed?.Invoke();
    }

    /// <summary>Miu mbi pamje pa u tërhequr: pika e kapur për pamjen e gjallë.</summary>
    public void Move(P2 q, BenchMap m, double tol, bool free = false)
    {
        if (_tool == BenchTool.Select) { _at = null; return; } double s = m.S(q.X); if (_tool == BenchTool.Dim) { var pin = PinAt(s, q.Y, tol / m.K, free); _at = (NotesAt.S(pin) ?? s, q.Y / m.Ky); return; } _at = (Snap(s, tol / m.K, free), q.Y / m.Ky); if (_pts.Count == 0 && Lines(_tool)) _drawFace = FaceAt(s, q.Y, m);
    }
    public void Leave() { _at = null; _secAt = null; _snap = ""; }

    // ================================================================== pamja e gjallë

    /// <summary>Ajo që po vizatohet: shufra me vijë blu, gjatësia dhe kapja.</summary>
    public Sheet Overlay(BenchMap m)
    {
        var d = new Sheet("gjallë");
        foreach (var g in Grips(m)) { double a = g.Kind == "kufi" ? 0.9 : 1.1; d.Add(new Hatch(new[] { new P2(g.At.X - a, g.At.Y - a), new P2(g.At.X + a, g.At.Y - a), new P2(g.At.X + a, g.At.Y + a), new P2(g.At.X - a, g.At.Y + a) }, g.Kind == "kufi" ? Layers.Live : Layers.White)); d.Add(new PLine(new[] { new P2(g.At.X - a, g.At.Y - a), new P2(g.At.X + a, g.At.Y - a), new P2(g.At.X + a, g.At.Y + a), new P2(g.At.X - a, g.At.Y + a) }, true, Layers.Live)); }
        if (_drag is { Kind: "skaji" or "mesi" } && Selected is { } sel) Tag(d, new P2(Math.Clamp((m.X(sel.S0) + m.X(sel.S1)) / 2, 12, m.W - 12), (Sp.Off - Sp.H / 2) * m.Ky), $"L = {Num.Cm(sel.Length)}");
        if (_tool == BenchTool.Dim && _pins.Count > 0) { if (_at is { } p) DrawPins(d, m, new P2(m.X(p.S), p.Y * m.Ky)); return d; }
        if (_at is not { } at) return d; double x = m.X(at.S), yb = (Sp.Off - Sp.H) * m.Ky, yt = Sp.Off * m.Ky; if (x < 0 || x > m.W) return d;
        if (_snap.Length > 0) { d.Add(new Line(new P2(x, yb - 4), new P2(x, yt + 4), Layers.LiveDash)); d.Add(new Text(new P2(x + 1, yt + 5.0), Ts, _snap, Layers.Live, HA.Left, VA.Bottom)); }
        if (_tool == BenchTool.Zone) { d.Add(new Line(new P2(x, yb), new P2(x, yt), Layers.Live)); Tag(d, new P2(x, yb - 3.4), $"{Num.Cm(Math.Abs(at.S - Sp.Face0))} | {Num.Cm(Math.Abs(Sp.Face1 - at.S))}"); return d; }
        if (_tool == BenchTool.Extra) return d;
        if (_tool is BenchTool.Move or BenchTool.Copy or BenchTool.Stretch)
        {
            if (_pts.Count == 0 || Selected is not { } b || !_rowY.TryGetValue(b.Id, out double y)) return d; double s0 = b.S0, s1 = b.S1; if (_tool == BenchTool.Stretch) { if (_stretchRight) s1 = at.S; else s0 = at.S; } else { s0 += at.S - _pts[0].S; s1 += at.S - _pts[0].S; }
            d.Add(new PLine(new[] { new P2(Math.Clamp(m.X(s0), 0, m.W), y), new P2(Math.Clamp(m.X(s1), 0, m.W), y) }, false, Layers.LiveDash, 0.6)); Tag(d, new P2(Math.Clamp((m.X(s0) + m.X(s1)) / 2, 12, m.W - 12), (yt + yb) / 2), $"L = {Num.Cm(Math.Abs(s1 - s0))}"); return d;
        }
        if (!Lines(_tool)) return d;
        if (_pts.Count == 0) { var sp = Ln.SpanAt(at.S); double dz = _drawFace == BarFace.Side ? sp.H / 2 : Depth(sp, _dia, _layer); d.Add(new Circle(new P2(x, m.Y(sp, _drawFace == BarFace.Bottom ? -sp.H + dz : -dz)), 0.9, Layers.Live, true)); return d; }
        var q = Shape(_pts.Append(at).ToList(), out _); if (q is null) return d;
        var line = BeamHand.Path(Ln, new HandBar { Pts = q }).Select(p => new P2(Math.Clamp(m.X(p.S), 0, m.W), p.Y * m.Ky)).ToList(); d.Add(new PLine(line, false, Layers.Live, 0.9)); foreach (var p in new[] { line[0], line[^1] }) d.Add(new Circle(p, 0.7, Layers.Live, true));
        Tag(d, new P2(Math.Clamp((line.Min(p => p.X) + line.Max(p => p.X)) / 2, 12, m.W - 12), (yt + yb) / 2), $"L = {Num.Cm(Num.Up(BeamHand.Len(q.Select(p => { var (s, zr, sp) = BeamHand.Place(Ln, p); return sp.Plane(s, zr); }).ToList()) - 0.5, 50))}"); return d;
    }
    static void Tag(Sheet d, P2 c, string t)
    {
        double w = TextMetrics.Width(t, Ts, true) / 2 + 1.2; d.Add(new Hatch(new[] { new P2(c.X - w, c.Y - 2.1), new P2(c.X + w, c.Y - 2.1), new P2(c.X + w, c.Y + 2.1), new P2(c.X - w, c.Y + 2.1) }, Layers.Live)); d.Add(new Text(c, Ts, t, Layers.White, HA.Center, VA.Middle, 0, true));
    }
    /// <summary>Te prerja: shufrat e klikuara dhe stafa që do të dalë.</summary>
    public Sheet SectionOverlay(int card)
    {
        var d = new Sheet("gjallë"); if (!OnSection(_tool)) return d; var list = card == _card ? _dots.ToList() : new List<Dot>(); foreach (var o in list) d.Add(new Circle(SecAt(o.V, o.Zr), 1.8, Layers.Live));
        if (_secAt is { } q && (_card == card || _card < 0) && DotNear(card, q, 5) is { } near) { d.Add(new Circle(SecAt(near.V, near.Zr), 2.2, Layers.Live)); if (!list.Any(o => o.Id == near.Id && o.Index == near.Index)) list.Add(near); }
        if (list.Count < (_tool == BenchTool.Rhomb ? 3 : 2)) return d; int zi = ZoneAt(_cuts[card]); var z = Stirrups().Zones[zi]; if (LoopOf(_tool, list, z.Dia) is not { } l) return d; double k = SecScale(Sp); var p = l.Pts.Select(v => SecAt(v.X, v.Y)).ToList();
        d.Add(p.Count == 2 ? new PLine(Hoop.TiePath(p[0], p[1], (10 + z.Dia / 2.0) * k, 2.4), false, Layers.LiveDash, 0.5) : new PLine(p, true, Layers.LiveDash, 0.5)); return d;
    }
}
