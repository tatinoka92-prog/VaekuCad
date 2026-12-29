using System.Text.Json.Serialization;

namespace Vk.Core.Drawing;

/// <summary>Çfarë matet te kuota e përdoruesit: faqet e elementeve, qendrat (akset) ose vetëm gjithsej.</summary>
public enum DimPoints { Faces, Centres, Total }

/// <summary>
/// Kuotë e vetë përdoruesit te plani i strukturave: vendoset duke zgjedhur elementet dhe është gjithmonë paralele me të parin prej tyre
/// (përgjatë ose tërthor). Ruan elementet, jo pikat: kur ata lëvizin ose ndryshojnë përmasa, kuota matet sërish dhe shkon me ta.
/// </summary>
public sealed class PlanDim
{
    public const double H0 = PlanSheet.MinText;
    /// <summary>Aksi si pjesë e kuotës: "aks:" + çelësi i tij (<see cref="PlanNotes.AxisKey(Grid)"/>).</summary>
    public const string AxisPrefix = "aks:";

    public string Id { get; set; } = "";
    /// <summary>Çelësi i katit ku u vendos (<see cref="Vk.Core.Level.Id"/>).</summary>
    public string Level { get; set; } = "";
    /// <summary>Elementet (id) dhe akset; i pari jep drejtimin dhe vendin.</summary>
    public List<string> Els { get; set; } = new();
    /// <summary>Tërthor elementit të parë (gjerësia e traut, trashësia e murit) në vend të përgjatë tij.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Across { get; set; }
    /// <summary>Drejtimi (gradë) kur elementi i parë nuk ka të vetin (soleta: ana e klikuar).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Angle { get; set; }
    /// <summary>Largësia e vijës së kuotës nga qendra e elementit të parë, majtas drejtimit (mm reale).</summary>
    public double Off { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public DimPoints Points { get; set; }
    /// <summary>Lartësia e shkrimit (mm letre).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double H { get; set; }
    /// <summary>Kuota të rreshtit që u fshinë më vete, si te <see cref="NoteEdit.Gone"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<double[]>? Gone { get; set; }

    [JsonIgnore] public double TextH => H > 0 ? H : H0;
    [JsonIgnore] public string Key => $"{PlanNotes.Mine}|{Id}";
    public PlanDim Copy() { var c = (PlanDim)MemberwiseClone(); c.Els = Els.ToList(); c.Gone = Gone?.Select(g => g.ToArray()).ToList(); return c; }
    public bool On(Level l) => Level == l.Id || l.Id.StartsWith(Level + "@@", StringComparison.Ordinal);
}

/// <summary>Kuota e llogaritur sipas gjeometrisë së sotme (mm reale).</summary>
/// <param name="U">Drejtimi që matet.</param>
/// <param name="At">Pikat e matjes sipas <paramref name="U"/>.</param>
/// <param name="Base">Nga ku nisin vijat ndihmëse dhe ku është vija e kuotës, sipas normales (majtas U).</param>
public sealed record DimLine(P2 U, List<double> At, double Base, double Row)
{
    public P2 N => U.Perp;
    public List<P2> Pts => At.Select(v => U * v + N * Base).ToList();
}

public static partial class PlanSheet
{
    /// <summary>Kontura e elementit siç duket në plan (trau nga faqja e kolonës te faqja tjetër); null kur nuk është më.</summary>
    public static List<P2>? Shown(VkProject p, Floor? fl, string id)
    {
        if (fl is not null)
        {
            if (fl.Cuts.FirstOrDefault(c => c.Id == id) is { } c0) return c0.Poly;
            var own = fl.Beams.Where(b => b.Id == id).SelectMany(b => b.Poly).ToList(); if (own.Count > 2) return own;
            if (fl.Slabs.FirstOrDefault(s => s.Id == id) is { } s0) return s0.Outer;
        }
        return p.Elements.FirstOrDefault(e => e.Id == id) is { } el && Edit.PlanEl.Outline(el) is { Count: > 1 } o ? o : null;
    }

    static Grid? GridOf(VkProject p, string el) => el.StartsWith(PlanDim.AxisPrefix, StringComparison.Ordinal) ? p.Grids.FirstOrDefault(g => PlanNotes.AxisKey(g) == el[PlanDim.AxisPrefix.Length..]) : null;

    /// <summary>Drejtimi i vetë elementit (përgjatë); null te soleta dhe elementet pa drejtim.</summary>
    public static P2? AxisOf(VkProject p, string el)
    {
        if (GridOf(p, el) is { } g) return g.C is null ? (g.B - g.A).Unit.Perp.Canon : null;      // te aksi matet pingul me të
        if (p.Elements.FirstOrDefault(e => e.Id == el) is not { } e) return null;
        if (e.Cat is Cat.Beam or Cat.Wall && (e.P2.XY - e.P1.XY).Len > 1) return (e.P2.XY - e.P1.XY).Unit.Canon;
        return e.Cat == Cat.Column ? new P2(1, 0).Rot(e.Angle).Canon : null;
    }

    /// <summary>
    /// Trau përgjatë vetes: dritat e hapësirave të tij (faqe–faqe) ose, me <paramref name="centres"/>, qendrat e mbështetjeve. Bosh kur
    /// elementi nuk është tra i vizatuar në këtë drejtim.
    /// </summary>
    static List<double> SpanPts(Floor? fl, string id, P2 u, bool centres)
    {
        var res = new List<double>(); if (fl is null) return res;
        var sp = fl.Beams.Where(b => b.Id == id && Math.Abs(b.U.Dot(u)) > 0.999 && b.Ln > 1).Select(b => (A: b.Mid.Dot(u) - b.Ln / 2, B: b.Mid.Dot(u) + b.Ln / 2, b.Mid)).OrderBy(s => s.A).ToList(); if (sp.Count == 0) return res;
        if (!centres) { foreach (var s in sp) { res.Add(s.A); res.Add(s.B); } return res; }
        // skaji: qendra e kolonës ose e murit ku mbështetet; konsoli mbaron te skaji i vet
        double End(double at, int dir, P2 mid) { var q = mid + u * (at + dir * 60 - mid.Dot(u)); return fl.Cuts.FirstOrDefault(c => !c.Below && Geo.Inside(c.Poly, q)) is { } c0 && (c0.Column || Geo.BoundsOf(c0.Poly.Select(p => new P2(p.Dot(u), p.Dot(u.Perp)))).W < 800) ? Geo.BoundsOf(c0.Poly.Select(p => new P2(p.Dot(u), 0))).Center.X : at; }
        res.Add(End(sp[0].A, -1, sp[0].Mid)); for (int i = 1; i < sp.Count; i++) res.Add((sp[i - 1].B + sp[i].A) / 2); res.Add(End(sp[^1].B, 1, sp[^1].Mid)); return res;
    }

    /// <summary>Kuota sipas elementeve të sotme; null kur nuk ka më çfarë të matet.</summary>
    public static DimLine? Measure(VkProject p, Floor? fl, PlanDim m)
    {
        if (m.Els.Count == 0) return null; var first = m.Els[0]; var ax = AxisOf(p, first); var u = ax ?? new P2(1, 0).Rot(m.Angle * Math.PI / 180); if (m.Across && GridOf(p, first) is null) u = u.Perp;
        u = u.Canon; var n = u.Perp; var at = new List<double>(); double lo = double.MaxValue, hi = double.MinValue; P2? c0 = null;
        foreach (var el in m.Els)
        {
            if (GridOf(p, el) is { } g)
            {
                if (g.C is not null || Math.Abs((g.B - g.A).Unit.Dot(u)) > 0.02) continue; at.Add(g.A.Dot(u));
                if (el == first) c0 = (g.A + g.B) / 2; continue;
            }
            if (Shown(p, fl, el) is not { } o) { if (el == first) return null; continue; }
            double a = o.Min(q => q.Dot(u)), b = o.Max(q => q.Dot(u)); lo = Math.Min(lo, o.Min(q => q.Dot(n))); hi = Math.Max(hi, o.Max(q => q.Dot(n)));
            if (el == first) c0 = Geo.BoundsOf(o).Center;
            if (m.Points != DimPoints.Total && SpanPts(fl, el, u, m.Points == DimPoints.Centres) is { Count: > 1 } sp) { at.AddRange(sp); continue; }
            // qendra: aksi i vetë elementit (kolona, trau, muri), jo mesi i konturës së prerë
            if (m.Points == DimPoints.Centres) at.Add(p.Elements.FirstOrDefault(e => e.Id == el) is { } x && (x.Cat == Cat.Column || x.Cat is Cat.Beam or Cat.Wall && Math.Abs((x.P2.XY - x.P1.XY).Unit.Dot(u)) < 0.05) ? x.P1.XY.Dot(u) : (a + b) / 2); else { at.Add(a); at.Add(b); }
        }
        at = Merge(at, 5); if (at.Count < 2 || c0 is not { } c) return null; if (m.Points == DimPoints.Total) at = new() { at[0], at[^1] };
        double row = c.Dot(n) + m.Off; if (lo > hi) lo = hi = row;     // vetëm akse: vija e kuotës është mbi vetë ato
        return new DimLine(u, at, row > hi ? hi : row < lo ? lo : row, row);
    }

    /// <summary>Kuota e vizatuar në mm letre.</summary>
    public static List<Prim> DimPrims(DimLine l, PlanDim m, int sc, double scale = 1)
    {
        var d = new Drawing(); double k = 1.0 / sc; Chain(d, l.Pts.Select(q => q * k).ToList(), (l.Row - l.Base) * k, sc, null, m.TextH * scale); return d.Items.Select(x => x with { Note = m.Key }).ToList();
    }
}

public sealed partial class PlanNotes
{
    public const string Mine = "kuotë";
    /// <summary>Kuotat e vendosura nga përdoruesi.</summary>
    [JsonIgnore] public List<PlanDim> Dims { get; private set; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<PlanDim>? MyDims { get => Dims.Count > 0 ? Dims : null; set => Dims = value ?? new(); }

    public string NextDim() { int i = 1; while (Dims.Any(t => t.Id == $"k{i}")) i++; return $"k{i}"; }
    /// <summary>Kuota e përdoruesit me çelësin "kuotë|k1"; null = e programit.</summary>
    public PlanDim? DimOf(string note) => ClassOf(note) == Mine ? Dims.FirstOrDefault(t => t.Key == note) : null;

    void EditDim(PlanDim m, Action<NoteEdit> f)
    {
        var x = new NoteEdit { Scale = m.TextH / PlanDim.H0 }; f(x); if (x.Off) { Dims.Remove(m); return; }
        double h = Math.Round(Math.Clamp(x.Scale, 0.4, 3) * PlanDim.H0, 2); if (Math.Abs(h - m.TextH) > 0.01) m.H = Math.Abs(h - PlanDim.H0) < 0.01 ? 0 : h;
    }

    internal void DrawDims(Drawing d, VkProject p, PlanSheet.Floor fl, int sc)
    {
        if (Dims.Count == 0 || Off.Contains(Mine)) return; double f = ScaleOf(Mine);
        List<Prim> Again(PlanDim m, double by) { var c = m.Copy(); c.Off += by; return PlanSheet.Measure(p, fl, c) is { } l ? PlanSheet.DimPrims(l, c, sc, f) : new(); }
        foreach (var m in Dims.Where(m => fl.Levels.Any(m.On)))
        {
            if (PlanSheet.Measure(p, fl, m) is not { } l) continue; d.Items.AddRange(PlanSheet.DimPrims(l, m, sc, f).Where(x => x is not Dim q || m.Gone is null || !IsCut(q, sc, m.Gone))); d.Notes[m.Key] = new NoteInfo { N = l.N, Sc = sc, Redraw = (by, _) => Again(m, by.Dot(l.N) * sc) };
        }
    }

    /// <summary>
    /// Një kuotë e vetme e fshirë nga një rresht i programit: vendi i saj (mesi, mm reale) dhe drejtimi (gradë). Rreshti mbetet, dhe kur
    /// struktura ndryshon pak fshihet po ajo pjesë.
    /// </summary>
    public static double[] CutOf(Dim q, int sc) { var c = (q.A + q.B) / 2 * sc; var u = (q.B - q.A).Unit.Canon; return new[] { Math.Round(c.X, 1), Math.Round(c.Y, 1), Math.Round(Math.Atan2(u.Y, u.X) * 180 / Math.PI, 1) }; }

    static bool IsCut(Dim q, int sc, List<double[]> gone)
    {
        var u = (q.B - q.A).Unit; double half = (q.B - q.A).Len / 2; var m = (q.A + q.B) / 2;
        return gone.Any(g => g.Length == 3 && Math.Abs(new P2(1, 0).Rot(g[2] * Math.PI / 180).Cross(u)) < 0.02 && Math.Abs((new P2(g[0], g[1]) * (1.0 / sc) - m).Dot(u)) < half * 0.6 && Math.Abs((new P2(g[0], g[1]) * (1.0 / sc) - m).Dot(u.Perp)) < 15);
    }

    /// <summary>Fshin vetëm njërën kuotë të rreshtit; kur ishte e fundit, fiket gjithë rreshti.</summary>
    public void DropDim(string note, Dim q, int sc, int left)
    {
        if (left < 1) { Edit(note, e => e.Off = true); return; }
        if (DimOf(note) is { } m) { m.Gone = (m.Gone ?? new()).Append(CutOf(q, sc)).ToList(); return; }
        Edit(note, e => e.Gone = (e.Gone ?? new()).Append(CutOf(q, sc)).ToList());
    }
}
