using System.Text.Json.Serialization;

namespace Vk.Core.Drawing;

/// <summary>
/// Shkrim i vetë përdoruesit mbi planin e strukturave: i lirë, ose shënim me shigjetë te një pikë a te një element. Ruhet te
/// shënimet e planit (<see cref="PlanNotes.Texts"/>) dhe del njësoj në ekran, në fletën K-SP, DWG, DXF dhe PDF. Vendet në mm plani; shënimi i
/// lidhur me element ndjek elementin kur ai lëviz (<see cref="Q"/> = qendra e elementit kur u vendos shënimi).
/// </summary>
public sealed class PlanText
{
    /// <summary>Lartësia e zakonshme e shkrimit (mm letre).</summary>
    public const double H0 = 2.5;

    public string Id { get; set; } = "";
    /// <summary>Çelësi i katit (<see cref="Vk.Core.Level.Id"/>) ku u shkrua.</summary>
    public string Level { get; set; } = "";
    /// <summary>Del në planet e të gjitha kateve.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool All { get; set; }
    /// <summary>Teksti; rreshtat ndahen me \n.</summary>
    public string Text { get; set; } = "";
    /// <summary>Qendra e bllokut të shkrimit (mm plani).</summary>
    public P2 At { get; set; }
    public double H { get; set; } = H0;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Angle { get; set; }
    /// <summary>Me kornizë; pa kornizë shënimi me shigjetë ka vijë poshtë shkrimit.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Frame { get; set; }
    /// <summary>Ku tregon shigjeta; null = shkrim i lirë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public P2? Tip { get; set; }
    /// <summary>Elementi ku tregon (id).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? El { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public P2? Q { get; set; }
    /// <summary>Vija mbaron me pikë mbi sipërfaqen (soleta), jo me shigjetë te faqja.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Dot { get; set; }

    public PlanText Copy() => (PlanText)MemberwiseClone();
    public bool On(Level l) => All || Level == l.Id || l.Id.StartsWith(Level + "@@", StringComparison.Ordinal);
    [JsonIgnore] public string Key => $"{PlanNotes.Own}|{Id}";
    /// <summary>Teksti në një rresht, për listat dhe mesazhet.</summary>
    [JsonIgnore] public string Short { get { string s = string.Join(" ", Lines()); return s.Length > 28 ? s[..27] + "…" : s; } }

    public List<string> Lines() => Text.Replace("\r", "").Split('\n').Select(x => x.TrimEnd()).ToList();
    /// <summary>Teksti i pastruar: pa rreshta bosh në fillim e në fund.</summary>
    public static string Clean(string s) { var l = s.Replace("\r", "").Replace("\t", " ").Split('\n').Select(x => x.TrimEnd()).ToList(); while (l.Count > 0 && l[0].Length == 0) l.RemoveAt(0); while (l.Count > 0 && l[^1].Length == 0) l.RemoveAt(l.Count - 1); return string.Join("\n", l); }

    /// <summary>Qendra e elementit në plan (mm): prej saj matet sa ka lëvizur.</summary>
    public static P2 Middle(Element e) => Geo.BoundsOf(Edit.PlanEl.Outline(e)).Center;
    /// <summary>Lidh shënimin me elementin; null e zgjidh.</summary>
    public void Tie(Element? e) { El = e?.Id; Q = e is null ? null : Middle(e); }
    /// <summary>Sa ka lëvizur elementi që nga vendosja dhe kontura e tij sot; pa element shënimi rri aty ku u la.</summary>
    /// <summary>Si duket në plan, për pamjen blu gjatë shkrimit dhe zvarritjes.</summary>
    public List<Prim> Ghost(VkProject p, int sc) { var (shift, shape) = Follow(p); return Text.Length == 0 ? new() : Prims(sc, shift: shift, shape: shape); }
    internal (P2 Shift, List<P2>? Shape) Follow(VkProject p)
    {
        if (El is null || Q is not { } q || p.Elements.FirstOrDefault(e => e.Id == El) is not { } el) return (default, null);
        var o = Edit.PlanEl.Outline(el); return o.Count == 0 ? (default, null) : (Geo.BoundsOf(o).Center - q, o);
    }

    // ================================================================= përmasat (mm letre)

    const double Step = 1.6;     // hapi i rreshtave ndaj lartësisë
    double W(double h) => Math.Max(h, Lines().Max(s => TextMetrics.Width(s, h)));
    double Tall(double h) => h + (Lines().Count - 1) * Step * h;
    /// <summary>Hapësira nga shkrimi te korniza ose te vija poshtë tij.</summary>
    static double Gap(double h) => 0.45 * h;

    /// <summary>Shkrimi është djathtas shigjetës (rreshtat nisin majtas).</summary>
    bool RightOf(P2 at, P2? tip) => tip is not { } t || (at - t).Rot(-Angle * Math.PI / 180).X >= 0;

    [JsonIgnore] public bool ToRight => RightOf(At, Tip);
    public (P2 By, bool Tied) Shift(VkProject p) { var (s, o) = Follow(p); return (s, o is not null); }

    /// <summary>
    /// Pika e kapjes gjatë shkrimit (mm plani): te shkrimi i lirë fillimi i rreshtit të parë, te shënimi skaji ku nis shigjeta. Mbetet në vend
    /// kur teksti zgjatet.
    /// </summary>
    public P2 Hook(int sc)
    {
        double g = Gap(H), w = W(H) / 2, t = Tall(H) / 2; bool right = RightOf(At, Tip); double x = right ? -w : w;
        var v = Frame ? new P2(x + (right ? -g : g), 0) : Tip is null ? new P2(x, t - H / 2) : new P2(x, -t - g); return At + v.Rot(Angle * Math.PI / 180) * sc;
    }

    /// <summary>Vendos bllokun që pika e kapjes të bjerë te <paramref name="hook"/>.</summary>
    public PlanText Hang(P2 hook, int sc) { At = hook; for (int i = 0; i < 2; i++) At += hook - Hook(sc); At = new P2(Math.Round(At.X, 1), Math.Round(At.Y, 1)); return this; }

    // ================================================================= vizatimi

    /// <summary>
    /// Shkrimi, korniza dhe shigjeta në mm letre. <paramref name="by"/> = zhvendosja gjatë zvarritjes (mm letre), <paramref name="shift"/> = sa ka
    /// lëvizur elementi (mm plani), <paramref name="shape"/> = kontura e elementit (mm plani): shigjeta mbaron te faqja e tij.
    /// </summary>
    internal List<Prim> Prims(int sc, double scale = 1, P2 by = default, double? deg = null, P2 shift = default, IReadOnlyList<P2>? shape = null)
    {
        double k = 1.0 / sc, h = H * scale, a = (deg ?? Angle) * Math.PI / 180, w = W(h) / 2, t = Tall(h) / 2, g = Gap(h); var c = (At + shift) * k + by; P2? tip = Tip is { } tp ? (tp + shift) * k : null;
        bool right = tip is not { } t1 || (c - t1).Rot(-a).X >= 0; P2 T(double x, double y) => c + new P2(x, y).Rot(a); string key = Key; var res = new List<Prim>(); var l = Lines();
        for (int i = 0; i < l.Count; i++) if (l[i].Length > 0) res.Add(new Text(T(right ? -w : w, t - h / 2 - i * Step * h), h, l[i], Layers.Text, right ? HA.Left : HA.Right, VA.Middle, a));
        List<P2> from;
        if (Frame) { var box = new List<P2> { T(-w - g, -t - g), T(w + g, -t - g), T(w + g, t + g), T(-w - g, t + g) }; res.Add(new PLine(box, true, Layers.Text)); from = new() { T(-w - g, 0), T(w + g, 0), T(0, -t - g), T(0, t + g) }; }
        else if (tip is null) return Named();
        else { res.Add(new Line(T(-w, -t - g), T(w, -t - g), Layers.Text)); from = new() { T(-w, -t - g), T(w, -t - g) }; }
        // vija treguese: nga skaji më i afërt te pika; te kolona, muri dhe trau mbaron te faqja
        if (tip is not { } to || Math.Abs((to - c).Rot(-a).X) <= w + g && Math.Abs((to - c).Rot(-a).Y) <= t + g) return Named();
        var s = from.MinBy(q => (q - to).Len); var end = to;
        if (shape is { Count: > 2 } && !Dot)
        {
            var poly = shape.Select(q => q * k).ToList(); var u0 = (to - s).Unit; if (Geo.Inside(poly, s)) return Named();
            if (PlanSheet.RayAll(poly, s, u0).Select(q => (q - s).Dot(u0)).Where(x => x > 1e-6 && x <= (to - s).Len + 1e-6).OrderBy(x => x).Cast<double?>().FirstOrDefault() is { } hit) end = s + u0 * hit;
        }
        if ((end - s).Len < 1) return Named(); var u = (end - s).Unit;
        if (Dot) { res.Add(new Line(s, end, Layers.Text) { Lead = true }); res.Add(new Circle(end, 0.5, Layers.Text) { Fill = true, Lead = true }); return Named(); }
        double al = Math.Min(2.2, (end - s).Len * 0.8); var n = u.Perp * (al * 0.24);
        res.Add(new Line(s, end - u * (al * 0.8), Layers.Text) { Lead = true }); res.Add(new Hatch(new List<P2> { end, end - u * al + n, end - u * al - n }, Layers.Text) { Lead = true }); return Named();
        List<Prim> Named() => res.Select(p => p with { Note = key }).ToList();
    }
}

public sealed partial class PlanNotes
{
    /// <summary>Shkrimet dhe shënimet e përdoruesit.</summary>
    [JsonIgnore] public List<PlanText> Texts { get; private set; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<PlanText>? MyTexts { get => Texts.Count > 0 ? Texts : null; set => Texts = value ?? new(); }

    public string NextText() { int i = 1; while (Texts.Any(t => t.Id == $"s{i}")) i++; return $"s{i}"; }
    /// <summary>Shkrimi i përdoruesit me çelësin "shkrim|s1"; null = shënim i programit.</summary>
    public PlanText? TextOf(string note) => ClassOf(note) == Own ? Texts.FirstOrDefault(t => t.Key == note) : null;

    /// <summary>Zbaton një ndryshim të përgjithshëm (madhësia, këndi, fikja) mbi shkrimin e përdoruesit.</summary>
    void EditText(PlanText t, Action<NoteEdit> f)
    {
        var x = new NoteEdit { Angle = t.Angle, Scale = t.H / PlanText.H0 }; f(x); if (x.Off) { Texts.Remove(t); return; }
        t.Angle = Math.Round(x.Angle, 2); double h = Math.Round(Math.Clamp(x.Scale, 0.4, 4) * PlanText.H0, 2); if (Math.Abs(h - t.H) > 0.01) t.H = h;
    }

    /// <summary>Vizaton shkrimet e katit; shënimi ndjek elementin e vet, dhe mbetet ku ishte kur elementi nuk është më.</summary>
    internal void DrawTexts(Drawing d, VkProject p, IReadOnlyList<Level> levels, int sc)
    {
        if (Texts.Count == 0 || Off.Contains(Own)) return; double f = ScaleOf(Own);
        foreach (var t in Texts.Where(t => t.Text.Length > 0 && levels.Any(t.On)))
        {
            var (shift, shape) = t.Follow(p); d.Items.AddRange(t.Prims(sc, f, shift: shift, shape: shape));
            d.Notes[t.Key] = new NoteInfo { C = (t.At + shift) * (1.0 / sc), Sc = sc, Tip = t.Tip is { } tp ? (tp + shift) * (1.0 / sc) : null, Redraw = (by, deg) => t.Prims(sc, f, by, deg, shift, shape), Dir = shape is { Count: > 2 } && t.El is { } id && p.Elements.FirstOrDefault(e => e.Id == id) is { } e && (e.P2 - e.P1).Len > 1 ? (e.P2.XY - e.P1.XY).Unit : null };
        }
    }
}
