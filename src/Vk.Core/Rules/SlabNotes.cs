using System.Text.Json.Serialization;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Core.Rules;

/// <summary>
/// Skaji i një kuote në planin e armimit dhe me çfarë është i lidhur: aksi, trau, muri, kolona, soleta ose një grup shufrash. Kur ai lëviz ose
/// ndryshon përmasa, kuota matet sërish.
/// </summary>
public sealed class SlabPin
{
    public const string Bars = "hekur:";
    public double X { get; set; }
    public double Y { get; set; }
    /// <summary>"aks:" + çelësi i aksit, "hekur:" + id e grupit me dorë, ose id e elementit; null = pikë e lirë (ose grup i programit, <see cref="Of"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Ref { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SlabMark? Of { get; set; }
    /// <summary>Vendi brenda elementit sipas drejtimit të kuotës (0 = njëra faqe, 1 = tjetra) dhe tërthor tij.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double F { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double G { get; set; }
    /// <summary>Soleta: qoshja e saj (përndryshe skaji më i afërt).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool V { get; set; }
    [JsonIgnore] public P2 At { get => new(X, Y); set { X = Math.Round(value.X, 1); Y = Math.Round(value.Y, 1); } }
    [JsonIgnore] public bool OnBars => Of is not null || Ref?.StartsWith(Bars, StringComparison.Ordinal) == true;
    public SlabPin Copy() { var c = (SlabPin)MemberwiseClone(); c.Of = Of?.Copy(); return c; }
}

/// <summary>
/// Shënim i inxhinierit te armimi i soletës: etiketa e një grupi shufrash në vendin që zgjedh ai, ose një kuotë. Nuk është armim: soleta
/// mbetet "si e vë programi" edhe kur ka shënime.
/// </summary>
public sealed class SlabNote
{
    public string Id { get; set; } = "";
    /// <summary>Shtresa ku u vendos kuota: del te pamja dhe te fleta e asaj shtrese.</summary>
    public SlabRow Row { get; set; }
    /// <summary>Etiketa: grupi me dorë (id) ose ai i programit (shenja) dhe largësia e rrethit nga qendra e tij (mm).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Set { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SlabMark? Of { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double X { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Y { get; set; }
    /// <summary>Kuota: dy skajet, drejtimi që matet (gradë) dhe largësia e vijës nga skaji i parë, majtas drejtimit (mm).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SlabPin? A { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SlabPin? B { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Ang { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Off { get; set; }

    [JsonIgnore] public bool Label => A is null;
    [JsonIgnore] public P2 Away { get => new(X, Y); set { X = Math.Round(value.X); Y = Math.Round(value.Y); } }
    [JsonIgnore] public P2 U => new P2(1, 0).Rot(Ang * Math.PI / 180);
    [JsonIgnore] public string Key => SlabNotes.Tag + Id;
    public SlabNote Copy() { var c = (SlabNote)MemberwiseClone(); c.Of = Of?.Copy(); c.A = A?.Copy(); c.B = B?.Copy(); return c; }
}

/// <summary>Kuota e matur sipas gjendjes së sotme (mm): drejtimi, dy pikat dhe vendi i vijës sipas normales.</summary>
public sealed record SlabDimLine(P2 U, P2 A, P2 B, double Row)
{
    public P2 N => U.Perp;
    public double Len => (B - A).Dot(U);
    public P2 Da => U * A.Dot(U) + N * Row;
    public P2 Db => U * B.Dot(U) + N * Row;
}

/// <summary>Matja dhe vizatimi i shënimeve të soletës, njësoj te dritarja "Armimi" dhe te fleta K-S.</summary>
public static class SlabNotes
{
    public const string Tag = "shenim|";
    /// <summary>Kati ku maten: projekti (akset, elementet), plani dhe grupet e shufrave që janë tani.</summary>
    public sealed record On(VkProject P, PlanSheet.Floor Fl, IReadOnlyList<SlabSet> Sets);

    public static List<SlabNote> Of(VkProject p, PlanSheet.Floor fl) => SlabHand.Of(p, fl, notes: true).SelectMany(h => h.Hand.Notes).ToList();

    public static SlabSet? SetOf(On c, string? id, SlabMark? m) => (id is { Length: > 0 } ? c.Sets.FirstOrDefault(s => s.Hand == id) : null) ?? (m is null ? null : SlabHand.Find(c.Sets, m));
    static SlabSet? SetOf(On c, SlabPin q) => SetOf(c, q.Ref?.StartsWith(SlabPin.Bars, StringComparison.Ordinal) == true ? q.Ref[SlabPin.Bars.Length..] : null, q.Of);

    /// <summary>Etiketa: grupi i saj dhe qendra e rrethit në plan; null kur grupi nuk është më.</summary>
    public static (SlabSet Set, P2 At)? LabelOf(On c, SlabNote n) => n.Label && SetOf(c, n.Set, n.Of) is { } s ? (s, SlabHand.Mid(s) + n.Away) : null;

    /// <summary>Kufijtë e elementit ose të grupit në kornizën (u, normalja).</summary>
    static (double A0, double A1, double T0, double T1)? Span(IEnumerable<P2> pts, P2 u)
    {
        double a0 = double.MaxValue, a1 = double.MinValue, t0 = double.MaxValue, t1 = double.MinValue; var n = u.Perp; foreach (var q in pts) { double a = q.Dot(u), t = q.Dot(n); a0 = Math.Min(a0, a); a1 = Math.Max(a1, a); t0 = Math.Min(t0, t); t1 = Math.Max(t1, t); }
        return a0 > a1 ? null : (a0, a1, t0, t1);
    }

    /// <summary>Pika e sotme e skajit; null kur ajo me të cilën ishte lidhur nuk është më.</summary>
    public static P2? Point(On c, SlabPin q, P2 u)
    {
        var at = q.At; var n = u.Perp; if (q.OnBars) return SetOf(c, q) is { } s && Span(s.Bars.SelectMany(b => b.Pts), u) is { } b ? u * (b.A0 + q.F * (b.A1 - b.A0)) + n * (b.T0 + q.G * (b.T1 - b.T0)) : null;
        if (q.Ref is not { Length: > 0 } id) return at;
        if (id.StartsWith(PlanDim.AxisPrefix, StringComparison.Ordinal))
        {
            if (c.P.Grids.FirstOrDefault(x => PlanNotes.AxisKey(x) == id[PlanDim.AxisPrefix.Length..]) is not { C: null } g) return null; var d = (g.B - g.A).Unit; double x = d.Dot(n); return Math.Abs(x) < 0.02 ? g.A + d * (at - g.A).Dot(d) : g.A + d * ((at - g.A).Dot(n) / x);
        }
        if (c.Fl.Slabs.FirstOrDefault(x => x.Id == id) is { } sl)
        {
            var all = sl.Holes.Prepend(sl.Outer).ToList(); var hit = q.V ? all.SelectMany(x => x).MinBy(v => (v - at).Len) : all.Select(x => Geo.Closest(x, at)).MinBy(v => (v - at).Len); return (hit - at).Len > 3000 ? null : hit;
        }
        return PlanSheet.Shown(c.P, c.Fl, id) is { } o && Span(o, u) is { } w ? u * (w.A0 + q.F * (w.A1 - w.A0)) + n * Math.Clamp(at.Dot(n), w.T0, w.T1) : null;
    }

    /// <summary>Ruan vendin e skajit brenda elementit të vet për kuotën që matet sipas <paramref name="u"/>.</summary>
    public static void Fix(On c, SlabPin q, P2 u)
    {
        q.F = q.G = 0; var pts = q.OnBars ? SetOf(c, q)?.Bars.SelectMany(b => b.Pts) : q.Ref is { Length: > 0 } id && !id.StartsWith(PlanDim.AxisPrefix, StringComparison.Ordinal) && c.Fl.Slabs.All(s => s.Id != id) ? PlanSheet.Shown(c.P, c.Fl, id) : null; if (pts is null || Span(pts, u) is not { } b) return;
        q.F = Part(q.At.Dot(u), b.A0, b.A1); q.G = q.OnBars ? Part(q.At.Dot(u.Perp), b.T0, b.T1) : 0;
        static double Part(double x, double a, double b) { double f = b - a < 1 ? 0 : (x - a) / (b - a); foreach (double w in new[] { 0, 0.5, 1 }) if (Math.Abs(f - w) * (b - a) < 1.5) return w; return Math.Round(f, 5); }
    }

    public static SlabDimLine? Measure(On c, SlabNote m)
    {
        if (m.A is not { } a || m.B is not { } b) return null; var u = m.U; if (Point(c, a, u) is not { } p || Point(c, b, u) is not { } q) return null; double row = p.Dot(u.Perp) + m.Off; if (Math.Abs((q - p).Dot(u)) < 5) return null;
        return (q - p).Dot(u) > 0 ? new SlabDimLine(u, p, q, row) : new SlabDimLine(u, q, p, row);
    }

    /// <summary>A është ende ajo me të cilën lidhet shënimi.</summary>
    public static bool Alive(On c, SlabNote n) => n.Label ? LabelOf(c, n) is not null : Measure(c, n) is not null;

    /// <summary>
    /// Kuotat në njësitë e vizatimit (<paramref name="map"/>, <paramref name="k"/> njësi për mm): ato në një rresht bëhen zinxhir, që shifrat e
    /// ngushta të dalin anash; skaji larg rreshtit merr vijën e vet ndihmëse.
    /// </summary>
    public static void Draw(Drawing.Drawing d, IReadOnlyList<(SlabNote N, SlabDimLine L)> all, Func<P2, P2> map, double k, double h, Func<SlabNote, string> layer)
    {
        var left = all.ToList(); while (left.Count > 0)
        {
            var (_, f) = left[0]; var row = left.Where(x => Math.Abs(x.L.U.Dot(f.U)) > 0.99999 && Math.Abs(x.L.Da.Dot(f.N) - f.Row) < 1 && layer(x.N) == layer(left[0].N)).ToList(); left.RemoveAll(row.Contains); var dims = new List<Dim>();
            foreach (var (n, l0) in row)
            {
                // i njëjti drejtim për gjithë rreshtin
                var l = l0.U.Dot(f.U) > 0 ? l0 : new SlabDimLine(f.U, l0.B, l0.A, f.Row); string ink = layer(n); double a = l.A.Dot(l.N), b = l.B.Dot(l.N), at = a >= l.Row && b >= l.Row ? Math.Min(a, b) : a <= l.Row && b <= l.Row ? Math.Max(a, b) : l.Row;
                P2 On(P2 p) => l.U * p.Dot(l.U) + l.N * at; foreach (var p in new[] { l.A, l.B }) if ((p - On(p)).Len * k > 0.3) d.Add(new Line(map(p), map(On(p)), ink) { Note = n.Key });
                dims.Add(new Dim(map(On(l.A)), map(On(l.B)), (l.Row - at) * k, 1 / k, ink, Num.Cm5(l.Len)) { TextH = h, Note = n.Key });
            }
            d.DimRow(dims);
        }
    }

    /// <summary>
    /// Etiketa me rrethin te <paramref name="c"/>, e shkruar përgjatë shufrës <paramref name="bar"/> (të dyja në njësitë e vizatimit): kur bie përpara
    /// fillimit të shufrës, shkrimi shkon majtas rrethit, që të mos bjerë mbi të; vija treguese nis nga pika më e afërt, kur etiketa nuk është ngjitur.
    /// </summary>
    public static (P2 U, bool Flip, P2? From) LabelShape(SlabSet s, IReadOnlyList<P2> bar, P2 c, double r)
    {
        var u = s.W; P2 near = bar[0]; for (int i = 1; i < bar.Count; i++) { var a = bar[i - 1]; var v = bar[i] - a; double l = v.Dot(v); var p = l < 1e-9 ? a : a + v * Math.Clamp((c - a).Dot(v) / l, 0, 1); if ((p - c).Len < (near - c).Len) near = p; }
        return (u, (c - near).Dot(u) < -r, (near - c).Len > r + 0.8 ? near : null);
    }

    /// <summary>Lidhjet me grupin e programit <paramref name="was"/> kalojnë te grupi me dorë që e zëvendëson.</summary>
    public static void Link(IEnumerable<HandSlab> all, SlabMark was, string id)
    {
        bool Is(SlabMark? m) => m is not null && m.Top == was.Top && m.Role == was.Role && Math.Abs(m.Ang - was.Ang) < 0.5 && Math.Abs(m.X - was.X) < 5 && Math.Abs(m.Y - was.Y) < 5;
        foreach (var n in all.SelectMany(h => h.Notes)) { if (n.Label && Is(n.Of)) n.Set = id; foreach (var q in new[] { n.A, n.B }) if (q is not null && Is(q.Of)) q.Ref = SlabPin.Bars + id; }
    }
    /// <summary>Grupet me dorë morën id të reja (hapja e tavolinës): shënimet i ndjekin.</summary>
    public static void Rename(SlabNote n, Func<string, string?> to)
    {
        if (n.Set is { } s) n.Set = to(s); foreach (var q in new[] { n.A, n.B }) if (q?.Ref is { } r && r.StartsWith(SlabPin.Bars, StringComparison.Ordinal)) q.Ref = to(r[SlabPin.Bars.Length..]) is { } id ? SlabPin.Bars + id : null;
    }
}
