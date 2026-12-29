using System.Globalization;
using System.Text.RegularExpressions;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// Tavolina e skedës "Armimi" për elementet ku hekuri jepet me pak fusha (shkallët, rampat, pishinat, themelet, pilotat, kokat, gropat, travetat): prerja e
/// madhe ku klikohet shufra (<see cref="Prim.Part"/>), Ø dhe hapi ndryshojnë me një klikim ose me shigjeta, gjatësitë tërhiqen me maus
/// (<see cref="EditHandle"/>), zbrapsja. Vlerat janë ato të <see cref="EditSession"/>: pas <see cref="Edited"/> dritarja rillogarit dhe hap një tavolinë
/// të re me përgjigjen, që merr zgjedhjen dhe zbrapsjen nga e para (<see cref="Adopt"/>).
/// </summary>
public sealed class FieldBench
{
    public string Ref { get; private init; } = "";
    public string Kind { get; private init; } = "";
    public EditView View { get; private init; } = new();
    /// <summary>Vlerat e tanishme, si te <see cref="EditSession.Values"/>: fusha që mungon = si e ka programi.</summary>
    public Dictionary<string, string> Values { get; private set; } = new();
    IReadOnlyDictionary<string, string> _auto = new Dictionary<string, string>();
    /// <summary>Elementi i katit që tregon paneli (shkallët): pas ruajtjes zgjidhet rreshti i tij.</summary>
    public string? At { get; private init; }

    public int Version { get; private set; }
    /// <summary>Vlerat ndryshuan dhe vizatimi është ende ai i mëparshmi.</summary>
    public bool Waiting { get; private set; }
    public string Message { get; private set; } = "";
    public string? Sel { get; private set; }
    public string? Hover { get; private set; }
    public event Action? Changed;
    /// <summary>Vlerat duhen rillogaritur.</summary>
    public event Action? Edited;

    public static FieldBench? Of(EditSession s) => !s.Valid ? null : new FieldBench
    {
        Ref = s.Ref, Kind = s.Kind, View = s.View, Values = new(s.Values), _auto = s.Auto, At = s.StoreyFlight,
    };

    void Touch() => Changed?.Invoke();

    // ================================================================== fushat

    /// <summary>Vizatimi i skedës: i shtruar gjerë kur ka, përndryshe ai i panelit.</summary>
    public Drawing.Drawing D => View.Wide ?? View.Preview;
    /// <summary>Një pikë e betonit te vizatimi: etiketat i ndryshojnë kufijtë, por betoni duhet të mbetet në vend pas çdo ndryshimi.</summary>
    public P2 Anchor => D.Items.OfType<PLine>().FirstOrDefault(p => p.Part is null && p.Pts.Count > 3)?.Pts[0] ?? default;
    public IEnumerable<EditField> Fields => View.Fields.Where(f => !EditSession.Meta(f.Key));
    public EditField? Field(string? key) => key is null ? null : Fields.FirstOrDefault(f => f.Key == key);
    public EditField? One => Field(Sel);
    public bool Hand(EditField f) => Values.ContainsKey(f.Key);
    public bool AnyHand => Fields.Any(Hand);
    /// <summary>Vlera e fushës tani, edhe para se të mbarojë llogaritja.</summary>
    public string Now(EditField f) => Values.TryGetValue(f.Key, out var v) ? v : Program(f);
    /// <summary>Ajo që zgjedh programi, sipas fushave të tjera siç janë tani (shpërndarëset ndjekin kryesoret).</summary>
    public string Program(EditField f) => !f.Manual && f.Value.Length > 0 ? f.Value : f.Auto.Length > 0 ? f.Auto : _auto.GetValueOrDefault(f.Key, "");
    /// <summary>Fusha ka shufra që duken te vizatimi.</summary>
    public bool Drawn(string key) => D.Items.Any(p => p.Part == key);

    // stafa e një brinje për çdo bllok (62.5 cm) nuk është 62.5 mm
    (int Dia, double SCrit, double SNormal)? Parse(EditField f, string s) => Kind == JoistDesign.Kind && f.Kind == FieldKind.Stirrups ? ManualSpec.ParseStirrups(s, JoistDesign.StirrupCm) : ManualSpec.ParseStirrups(s);
    /// <summary>Ø, hapi (mm), hapi i dytë (stafat) dhe copat e një vlere; 0 = nuk ka.</summary>
    public (int D, double S, double S2, int N) Read(EditField f)
    {
        string v = Now(f).Replace('ø', 'Ø');
        if (f.Kind is FieldKind.Mesh or FieldKind.Stirrups && Parse(f, v) is { } m) return (m.Dia, m.SCrit, f.Kind == FieldKind.Stirrups && Math.Abs(m.SNormal - m.SCrit) > 0.5 ? m.SNormal : 0, 0);
        if (f.Kind == FieldKind.Bars && ManualSpec.ParseCount(v) is { } c) return (c.Dia, 0, 0, c.N);
        if (f.Kind == FieldKind.Dia && Regex.Match(v, @"^Ø?\s*(\d+)$") is { Success: true } d) return (int.Parse(d.Groups[1].Value, CultureInfo.InvariantCulture), 0, 0, 0);
        if (f.Kind == FieldKind.Count && int.TryParse(v.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) return (0, 0, 0, n);
        return default;
    }
    /// <summary>Vlera me cm e një fushe gjatësie.</summary>
    public double? Cm(EditField f) => f.Kind == FieldKind.Spacing && double.TryParse(Now(f).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double x) ? x : null;

    /// <summary>Gjatësitë janë cm me hap 5; pjerrësia e kalimit të rampës është % me hap 1.</summary>
    public static (string Name, string Unit, double By) Size(EditField f) => f.Key.StartsWith("pjerrësia") ? ("Pjerrësia", "%", 1) : ("Gjatësia", "cm", 5);
    /// <summary>Vlera e fushës me një hap më shumë ose më pak, e rrumbullakët.</summary>
    public void Nudge(EditField f, int by) { if (Cm(f) is not { } cm) return; double h = Size(f).By; SetCm(f, Math.Round(cm / h) * h + h * by); }

    static readonly int[] AllDias = { 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32 };
    static readonly double[] Steps = { 50, 75, 100, 125, 150, 175, 200, 225, 250, 300 };
    /// <summary>Diametrat që pranon fusha.</summary>
    public IReadOnlyList<int> Dias(EditField f)
    {
        var l = f.Options.Select(o => int.TryParse(o.TrimStart('Ø'), out int d) ? d : 0).Where(d => d > 0).ToList(); int now = Read(f).D;
        return (l.Count > 0 ? l : AllDias.ToList()).Append(now).Where(d => d > 0).Distinct().OrderBy(d => d).ToList();
    }
    public static bool HasDia(EditField f) => f.Kind is FieldKind.Mesh or FieldKind.Stirrups or FieldKind.Bars or FieldKind.Dia;
    public static bool HasStep(EditField f) => f.Kind is FieldKind.Mesh or FieldKind.Stirrups;
    public static bool HasCount(EditField f) => f.Kind is FieldKind.Bars or FieldKind.Count;

    static string Text(EditField f, int d, double s, double s2, int n) => f.Kind switch
    {
        FieldKind.Mesh => $"Ø{d}/{Num.Cm5(s)}",
        FieldKind.Stirrups => $"Ø{d}/{Num.Cm5(s)}" + (s2 > 0 ? $"/{Num.Cm5(s2)}" : ""),
        FieldKind.Bars => $"{n}Ø{d}", FieldKind.Dia => $"Ø{d}", FieldKind.Count => n.ToString(CultureInfo.InvariantCulture), _ => "",
    };

    public void SetDia(EditField f, int d) { if (!HasDia(f) || d <= 0) return; var x = Read(f); if (HasStep(f) && x.S <= 0) x.S = 150; if (f.Kind == FieldKind.Bars && x.N <= 0) x.N = 2; Put(f, Text(f, d, x.S, x.S2, x.N)); }
    public void SetStep(EditField f, double mm, bool second = false)
    {
        if (!HasStep(f) || Read(f) is not { D: > 0 } x) return; mm = Math.Clamp(Math.Round(mm / 5) * 5, 50, Kind == JoistDesign.Kind && f.Kind == FieldKind.Stirrups ? 900 : 400);
        // hapi i dytë i stafave (mesi) nuk bie nën të parin (skajet)
        if (second) x.S2 = Math.Max(mm, x.S); else { x.S = mm; if (x.S2 > 0) x.S2 = Math.Max(x.S2, mm); } if (Math.Abs(x.S2 - x.S) < 0.5) x.S2 = 0; Put(f, Text(f, x.D, x.S, x.S2, x.N));
    }
    public void SetCount(EditField f, int n) { if (!HasCount(f) || n < 1) return; var x = Read(f); if (f.Kind == FieldKind.Bars && x.D <= 0) return; Put(f, Text(f, x.D, x.S, x.S2, n)); }
    public void SetCm(EditField f, double cm)
    {
        if (f.Kind != FieldKind.Spacing || !double.IsFinite(cm) || cm < 0) return; if (Grip(f.Key) is { } g) cm = Math.Clamp(cm, g.Min, g.Max); Put(f, Num.F(cm, "0.#"));
    }
    /// <summary>Vlera si e shkruan përdoruesi; e pakuptueshme = nuk ndryshon gjë.</summary>
    public bool SetText(EditField f, string s)
    {
        s = s.Trim(); if (s.Length == 0) { Reset(f); return true; }
        if (f.Kind == FieldKind.Spacing) { if (!double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double cm)) return No(f, s); SetCm(f, cm); return true; }
        if (f.Kind is FieldKind.Mesh or FieldKind.Stirrups && Parse(f, s) is null || f.Kind == FieldKind.Bars && ManualSpec.ParseCount(s) is null) return No(f, s);
        Put(f, s.Replace('ø', 'Ø')); return true;
    }
    bool No(EditField f, string s) { Message = $"\"{s}\" nuk kuptohet{(f.Hint.Length > 0 ? $": {f.Hint}" : "")}."; Touch(); return false; }

    /// <summary>Ø më i madh ose më i vogël me shigjeta.</summary>
    public void NextDia(int by) { if (One is not { } f || !HasDia(f)) return; var l = Dias(f).ToList(); int i = l.IndexOf(Read(f).D); if (i < 0) return; SetDia(f, l[Math.Clamp(i + by, 0, l.Count - 1)]); }
    /// <summary>Hapi tjetër i zakonshëm (ose 5 cm te një gjatësi, 1 copë te një numër).</summary>
    public void NextStep(int by)
    {
        if (One is not { } f) return; if (Cm(f) is not null) { Nudge(f, by); return; } var x = Read(f); if (!HasStep(f)) { if (HasCount(f)) SetCount(f, x.N + by); return; }
        SetStep(f, by > 0 ? Steps.FirstOrDefault(s => s > x.S + 0.5, x.S) : Steps.LastOrDefault(s => s < x.S - 0.5, x.S));
    }

    public void Reset(EditField f) { if (!Hand(f)) { Touch(); return; } var v = new Dictionary<string, string>(Values); v.Remove(f.Key); Message = $"{f.Label}: si e ka programi."; Commit(v); }
    /// <summary>Të gjitha fushat si i ka programi; "Vlen për" mbetet.</summary>
    public void ResetAll() { if (!AnyHand) { Touch(); return; } Message = "Armimi u kthye te ai i programit."; Commit(Values.Where(x => EditSession.Meta(x.Key)).ToDictionary(x => x.Key, x => x.Value)); }

    void Put(EditField f, string s)
    {
        var v = new Dictionary<string, string>(Values); if (EditSession.Led(Kind, f.Key, v, _auto) ? !Hand(f) && s == Program(f) : s == (f.Auto.Length > 0 ? f.Auto : _auto.GetValueOrDefault(f.Key, ""))) v.Remove(f.Key); else v[f.Key] = s;
        Sel = f.Key; Message = ""; Commit(v);
    }

    // ================================================================== për çfarë vlen

    public EditField? ScopeField => View.Fields.FirstOrDefault(f => f.Key == EditSession.Scope && f.Options.Count > 1);
    public string Scope
    {
        get => Values.TryGetValue(EditSession.Scope, out var s) ? s : ScopeField?.Options[0] ?? "";
        set { if (ScopeField is not { } f || value == Scope || !f.Options.Contains(value)) return; var v = new Dictionary<string, string>(Values); if (value == f.Options[0] && !Values.ContainsKey(EditSession.Scope)) return; v[EditSession.Scope] = value; Message = ""; Commit(v); }
    }

    // ================================================================== zbrapsja

    readonly List<Dictionary<string, string>> _undo = new(), _redo = new();
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public void Undo() => Step(_undo, _redo, "U kthye ndryshimi i fundit.");
    public void Redo() => Step(_redo, _undo, "U bë sërish.");
    void Step(List<Dictionary<string, string>> from, List<Dictionary<string, string>> to, string say)
    {
        Cancel(); if (from.Count == 0) return; var s = from[^1]; from.RemoveAt(from.Count - 1); to.Add(Values); Values = new(s); Message = say; Fresh(); Edited?.Invoke();
    }
    void Commit(Dictionary<string, string> v)
    {
        if (v.Count == Values.Count && v.All(kv => Values.TryGetValue(kv.Key, out var x) && x == kv.Value)) { Touch(); return; }
        _undo.Add(Values); if (_undo.Count > 200) _undo.RemoveAt(0); _redo.Clear(); Values = v; Fresh(); Edited?.Invoke();
    }
    void Fresh() { Version++; Waiting = true; Touch(); }

    /// <summary>I njëjti element pas rillogaritjes: zbrapsja dhe zgjedhja mbeten.</summary>
    public void Adopt(FieldBench was)
    {
        if (was.Ref != Ref) return; _undo.AddRange(was._undo); _redo.AddRange(was._redo); Version = was.Version + 1; if (Field(was.Sel) is not null) Sel = was.Sel;
    }

    // ================================================================== zgjedhja dhe tërheqja

    public void Pick(string? key) { Sel = Field(key)?.Key; Message = ""; Touch(); }

    /// <summary>Fusha e shufrës më të afërt me pikën (mm letre).</summary>
    public string? HitAt(P2 q, double tol)
    {
        string? hit = null; double best = tol;
        foreach (var p in D.Items)
        {
            if (p.Part is not { } part || Field(part) is null) continue;
            double d = Away(p, q); if (d < best - 1e-9) { best = d; hit = part; }
        }
        return hit;
    }
    static double Away(Prim p, P2 q) => p switch
    {
        Line l => Geo.DistToSeg(q, l.A, l.B),
        PLine { Pts.Count: > 1 } w => Enumerable.Range(1, w.Pts.Count - 1).Min(i => Geo.DistToSeg(q, w.Pts[i - 1], w.Pts[i])),
        // spiralja është vetëm vija e rrethit: shufrat brenda saj zgjidhen vetë; flluska e numrit zgjidhet edhe në mes
        Circle c => Ring(c) ? Math.Abs((q - c.C).Len - c.R) : Math.Max(0, (q - c.C).Len - c.R),
        Text t => Inside(t, q) ? 0 : double.MaxValue,
        _ => double.MaxValue,
    };
    /// <summary>Rreth hekuri (spirale), jo shufër e prerë dhe jo flluska e numrit.</summary>
    public static bool Ring(Circle c) => !c.Fill && c.R > 3.5;
    /// <summary>Vendi mbi shufrat e fushës ku klikimi e zgjedh pikërisht atë, sa më larg shufrave të tjera (null = nuk duket te vizatimi).</summary>
    public P2? Spot(string key)
    {
        const double clear = 3; P2? spot = null; double best = -1; var others = D.Items.Where(p => p.Part is { } o && o != key && Field(o) is not null).ToList();
        static IEnumerable<P2> Along(P2 a, P2 b) => new[] { 0.5, 0.3, 0.7, 0.15, 0.85 }.Select(t => a + (b - a) * t);
        foreach (var p in D.Items.Where(p => p.Part == key && p is PLine { Pts.Count: > 1 } or Line or Circle).Take(24))
        {
            var at = p switch { PLine w => Enumerable.Range(1, w.Pts.Count - 1).Reverse().Take(8).SelectMany(i => Along(w.Pts[i - 1], w.Pts[i])), Line l => Along(l.A, l.B), Circle { Fill: true } c => new[] { c.C }, Circle c when Ring(c) => Enumerable.Range(0, 8).Select(i => 2.5 + i * Math.PI / 4).Select(a => c.C + new P2(Math.Cos(a), Math.Sin(a)) * c.R), _ => Enumerable.Empty<P2>() };
            foreach (var q in at)
            {
                double d = others.Count == 0 ? clear : others.Min(o => Away(o, q)); if (d <= best || HitAt(q, 1) != key) continue;
                spot = q; best = d; if (best >= clear) return spot;
            }
        }
        return spot;
    }
    static bool Inside(Text t, P2 q)
    {
        var u = new P2(Math.Cos(t.Rot), Math.Sin(t.Rot)); var c = q - t.At; double x = c.Dot(u), y = c.Dot(u.Perp), x0 = t.Ha == HA.Left ? 0 : t.Ha == HA.Center ? -t.Width / 2 : -t.Width, y0 = t.Va == VA.Bottom ? 0 : t.Va == VA.Middle ? -t.H / 2 : -t.H; return x >= x0 && x <= x0 + t.Width && y >= y0 - 0.5 && y <= y0 + t.H + 0.5;
    }
    /// <summary>Miu mbi vizatim: ndizet shufra që do të zgjidhej.</summary>
    public void Move(P2 q, double tol) { var h = GripAt(q, tol) is { } g ? View.Handles[g].Key : HitAt(q, tol); if (h == Hover) return; Hover = h; Touch(); }
    public void Leave() { if (Hover is null) return; Hover = null; Touch(); }

    public EditHandle? Grip(string key) => View.Handles.FirstOrDefault(h => h.Key == key);
    public int? GripAt(P2 q, double tol)
    {
        if (Waiting) return null; int at = -1; double best = tol; for (int i = 0; i < View.Handles.Count; i++) if ((View.Handles[i].At - q).Len is var d && d < best) { best = d; at = i; } return at < 0 ? null : at;
    }
    /// <summary>Pika që po tërhiqet dhe vlera e saj tani (cm).</summary>
    public (int I, double Cm)? Drag { get; private set; }
    public bool StartDrag(P2 q, double tol) { if (GripAt(q, tol) is not { } i) return false; var h = View.Handles[i]; Sel = h.Key; Drag = (i, h.Value); Touch(); return true; }
    /// <summary>Gjatësia ndjek miun me hap 5 cm; <paramref name="free"/> = 1 cm.</summary>
    public void DragTo(P2 q, bool free = false)
    {
        if (Drag is not { } d) return; var h = View.Handles[d.I]; double step = free ? 1 : 5, v = Math.Clamp(Math.Round((h.Value + (q - h.At).Dot(h.Dir) * h.PerMm) / step) * step, h.Min, h.Max); if (Math.Abs(v - d.Cm) < 0.01) return; Drag = (d.I, v); Touch();
    }
    /// <summary>Ku është pika tani gjatë tërheqjes.</summary>
    public P2 AtNow(int i) { var h = View.Handles[i]; return Drag is { } d && d.I == i ? h.At + h.Dir * ((d.Cm - h.Value) / h.PerMm) : h.At; }
    public void EndDrag()
    {
        if (Drag is not { } d) return; Drag = null; var h = View.Handles[d.I]; if (Math.Abs(d.Cm - h.Value) < 0.01 || Field(h.Key) is not { } f) { Touch(); return; } SetCm(f, d.Cm);
    }
    public void Cancel() { if (Drag is null) return; Drag = null; Touch(); }

    /// <summary>Udhëzimi për rreshtin poshtë vizatimit.</summary>
    public string Prompt()
    {
        if (Drag is { } d) return $"{View.Handles[d.I].Name}: {Num.F(d.Cm, "0.#")} cm (Shift = 1 cm)";
        if (One is { } f) return HasStep(f) ? $"{f.Label} · ↑↓ Ø · ←→ hapi · Delete = si programi" : HasDia(f) ? $"{f.Label} · ↑↓ Ø · ←→ copat · Delete = si programi" : Cm(f) is not null ? $"{f.Label} · tërhiq pikën ose ←→ 5 cm · Delete = si programi" : $"{f.Label} · Delete = si programi";
        return View.Handles.Count > 0 ? "Kliko një shufër për ta ndryshuar, ose tërhiq pikën blu për gjatësinë." : "Kliko një shufër për ta ndryshuar.";
    }
}
