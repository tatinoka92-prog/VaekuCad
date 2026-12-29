namespace Vk.Core.Drawing;

/// <summary>Prerja e pamjes së planit ("crop"): mbetet vetëm pjesa brenda kutisë, me akset, kuotat e tyre dhe titullin rreth saj.</summary>
public static partial class PlanSheet
{
    /// <summary>Vendi ku futen vijat e akseve të prera, mbi mbushjet dhe nën elementet, si te plani i plotë.</summary>
    const string GridMark = "§akse";
    /// <summary>Zinxhiri i akseve nga skaji i pamjes së prerë dhe kutitë e akseve nga zinxhiri (mm letre).</summary>
    const double CropChain = 7, CropRing = 4.5;

    /// <param name="b">Kutia në mm letre (koordinatat e planit).</param>
    /// <param name="axes">Akset e planit të plotë.</param>
    static Drawing Cut(Drawing d, Box b, IReadOnlyList<AxisMark> axes, PlanNotes notes, string lev, string? title, int sc, bool frame)
    {
        var o = new Drawing(d.Name); Box Of(Prim x) { var e = Box.Empty; x.Extend(ref e); return e; } bool In(Box e) => e.MinX >= b.MinX - 0.05 && e.MaxX <= b.MaxX + 0.05 && e.MinY >= b.MinY - 0.05 && e.MaxY <= b.MaxY + 0.05;
        // etiketa mbetet e tëra ose hiqet e tëra: sipas qendrës së saj
        var keep = d.Items.Where(x => x.Note is { } n && !PlanNotes.IsDim(PlanNotes.ClassOf(n))).GroupBy(x => x.Note!).ToDictionary(g => g.Key, g => { var l = g.Where(x => !x.Fix && !x.Lead).ToList(); return l.Count > 0 && b.Contains(PlanNotes.Centre(l)); });
        // etiketat që dalin pak jashtë kutisë: zinxhirët dhe kutitë e akseve u lënë vend
        var over = d.Items.Where(x => x.Note is { } n && keep.GetValueOrDefault(n) && !x.Fix).Select(Of).Where(e => !In(e)).ToList();
        var (lines, around, note) = CutAxes(b, over, axes, notes, lev, title, sc);
        foreach (var x in d.Items)
        {
            if (x.Layer == GridMark) { o.Items.AddRange(lines); continue; }
            if (x.Note is { } n)
            {
                if (keep.TryGetValue(n, out bool on)) { if (on && (!x.Fix || Of(x).Overlaps(b))) o.Items.Add(x); }
                else if (x is Dim q ? b.Inflate(0.05).Contains(q.DA) && b.Inflate(0.05).Contains(q.DB) : In(Of(x))) o.Items.Add(x);
                continue;
            }
            o.Items.AddRange(CutPrim(x, b));
        }
        if (frame) o.Rect(b.Min, b.Max, Layers.Thin);
        o.Items.AddRange(around);
        var left = o.Items.Where(x => x.Note is not null).Select(x => x.Note!).ToHashSet();
        foreach (var (key, info) in d.Notes) if (left.Contains(key)) o.Notes[key] = info;
        foreach (var (key, info) in note) o.Notes[key] = info;
        return o;
    }

    /// <summary>Pjesa e një vije, mbushjeje ose rrethi brenda kutisë; shkrimi mbetet kur qendra e tij është brenda.</summary>
    static IEnumerable<Prim> CutPrim(Prim x, Box b)
    {
        var e = Box.Empty; x.Extend(ref e); if (e.IsEmpty || e.MinX > b.MaxX || e.MaxX < b.MinX || e.MinY > b.MaxY || e.MaxY < b.MinY) yield break;
        if (e.MinX >= b.MinX && e.MaxX <= b.MaxX && e.MinY >= b.MinY && e.MaxY <= b.MaxY) { yield return x; yield break; }
        var box = new[] { b.Min, new P2(b.MaxX, b.MinY), b.Max, new P2(b.MinX, b.MaxY) };
        switch (x)
        {
            case Line l: foreach (var r in Clip(new[] { l.A, l.B }, b)) yield return l with { A = r[0], B = r[^1] }; break;
            case PLine l: foreach (var r in Clip(l.Closed && l.Pts.Count > 2 ? l.Pts.Append(l.Pts[0]).ToList() : l.Pts, b)) yield return l with { Pts = r, Closed = false }; break;
            case Circle c:
                var ring = Enumerable.Range(0, 48).Select(i => c.C + new P2(Math.Cos(i * Math.PI / 24), Math.Sin(i * Math.PI / 24)) * c.R).ToList();
                if (c.Fill && ClipConvex(ring, box) is { Count: > 2 } f) yield return new Hatch(f, c.Layer) { Ref = c.Ref };
                foreach (var r in Clip(ring.Append(ring[0]).ToList(), b)) yield return new PLine(r, false, c.Layer) { Ref = c.Ref };
                break;
            case Hatch h:
                if (ClipConvex(h.Boundary, box) is { Count: > 2 } bd && Math.Abs(Geo.Area(bd)) > 1e-3) yield return h with { Boundary = bd, Holes = h.Holes.Select(q => (IReadOnlyList<P2>)ClipConvex(q, box)).Where(q => q.Count > 2).ToList() };
                break;
            case Dim q: if (b.Contains(q.DA) && b.Contains(q.DB)) yield return q; break;
            default: if (b.Contains(e.Center)) yield return x; break;
        }
    }

    /// <summary>
    /// Akset rreth pamjes së prerë: vijat brenda kutisë, kutitë e emrave jashtë saj (ku aksi e pret skajin; përndryshe te fundi i vet),
    /// zinxhiri i largësive sipër dhe majtas, titulli mbi to. Shënimet me dorë (fikja, madhësia, zhvendosja) vlejnë edhe këtu.
    /// </summary>
    static (List<Prim> Lines, List<Prim> Around, Dictionary<string, NoteInfo> Notes) CutAxes(Box b, List<Box> over, IReadOnlyList<AxisMark> axes, PlanNotes notes, string lev, string? title, int sc)
    {
        var lines = new List<Prim>(); var d = new Drawing(); double Z(string cls) => notes.ScaleOf(cls); bool On(string cls) => !notes.Off.Contains(cls);
        var ends = new List<(AxisMark M, P2 At, P2 Out, int Side, bool Head)>();     // ana: 0 brenda, 1 lart, 2 poshtë, 3 majtas, 4 djathtas
        int SideOf(P2 q) => Math.Abs(q.Y - b.MaxY) < 1e-6 ? 1 : Math.Abs(q.Y - b.MinY) < 1e-6 ? 2 : Math.Abs(q.X - b.MinX) < 1e-6 ? 3 : Math.Abs(q.X - b.MaxX) < 1e-6 ? 4 : 0;
        foreach (var m in axes)
        {
            var runs = Clip(m.Pts(), b).Where(r => Enumerable.Range(1, r.Count - 1).Sum(i => (r[i] - r[i - 1]).Len) > 2).ToList(); if (runs.Count == 0) continue;
            foreach (var r in runs) lines.Add(m.C is null ? new Line(r[0], r[^1], Layers.PlanGrid) : new PLine(r, false, Layers.PlanGrid));
            var (f, l) = (runs[0], runs[^1]); ends.Add((m, f[0], (f[0] - f[1]).Unit, SideOf(f[0]), m.HeadA)); ends.Add((m, l[^1], (l[^1] - l[^2]).Unit, SideOf(l[^1]), m.HeadB));
        }
        bool Straight(AxisMark m, bool vert) => m.C is null && (vert ? Math.Abs(m.A.X - m.B.X) : Math.Abs(m.A.Y - m.B.Y)) < 0.02;
        // zinxhiri: sipër dhe majtas; kur atje mbarojnë më pak se dy akse, në anën tjetër
        var chain = new Dictionary<int, double>();
        double Out(int side) => over.Select(q => side switch { 1 => q.MaxY - b.MaxY, 2 => b.MinY - q.MinY, 3 => b.MinX - q.MinX, _ => q.MaxX - b.MaxX }).DefaultIfEmpty(0).Max();
        void Row(bool horiz, int first, int second)
        {
            if (!On(PlanNotes.Outer)) return;
            List<double> At(int side) => ends.Where(e => e.Side == side && Straight(e.M, horiz)).Select(e => horiz ? e.At.X : e.At.Y).OrderBy(v => v).ToList();
            int side = At(first).Count > 1 ? first : second; var v = Merge(At(side), 0.05); if (v.Count < 2) return;
            double edge = side switch { 1 => b.MaxY, 2 => b.MinY, 3 => b.MinX, _ => b.MaxX }, sgn = side is 1 or 3 ? 1 : -1; int n0 = d.Items.Count; string key = $"{PlanNotes.Outer}|{lev}|prerja|{(horiz ? "akset lart" : "akset majtas")}";
            double off = Math.Max(CropChain, Out(side) + 3); Chain(d, v.Select(q => horiz ? new P2(q, edge) : new P2(edge, q)).ToList(), sgn * off, sc, horiz, MinText * Z(PlanNotes.Outer)); chain[side] = off;
            for (int i = n0; i < d.Items.Count; i++) d.Items[i] = d.Items[i] with { Note = key };
        }
        Row(true, 1, 2); Row(false, 3, 4);
        double bt = 2.6 * Z(PlanNotes.Axis), bh = Stadium.Height(bt); var busy = d.Items.OfType<Dim>().Select(q => q.TextBox).Concat(over).ToList();
        foreach (var e in ends.OrderBy(e => Straight(e.M, true) || Straight(e.M, false) ? 0 : 1).ThenBy(e => e.Side).ThenBy(e => e.At.X + e.At.Y))
        {
            double bw = Math.Max(Stadium.Width(e.M.Name, bt, true), bh * 1.6), half = Math.Abs(e.Out.X) * bw / 2 + Math.Abs(e.Out.Y) * bh / 2;
            bool head = e.Head && On(PlanNotes.Axis); bool row = chain.TryGetValue(e.Side, out double off); if (!head && !row) continue;
            Box At(double s) { var c = e.At + e.Out * (s + half); return new Box(c.X - bw / 2, c.Y - bh / 2, c.X + bw / 2, c.Y + bh / 2); }
            double t = e.Side == 0 ? 0.5 : row ? off + CropRing : 4;
            if (head) for (int i = 0; i < 60 && (e.Side > 0 && At(t).Overlaps(b, 1) || busy.Any(q => q.Overlaps(At(t), 0.4))); i++) t += 1;
            var to = e.At + e.Out * (head ? t : off + 2); if (e.Side > 0) d.L(e.At, to, Layers.PlanGrid); if (!head) continue;
            busy.Add(At(t)); Stadium.Draw(d, At(t).Center, e.M.Name, bt, Layers.Text, 0, true, bw);
        }
        if (title is not null && On(PlanNotes.Title))
        {
            var x = d.Extents; x.Add(b); int n0 = d.Items.Count; var at = new P2(b.Center.X, x.MaxY + 5); string key = $"{PlanNotes.Title}|{lev}|prerja"; TitleCentered(d, at, title, $"SH. 1:{sc}");
            for (int i = n0; i < d.Items.Count; i++) d.Items[i] = d.Items[i] with { Note = key };
            if (Math.Abs(Z(PlanNotes.Title) - 1) > 0.005) PlanNotes.ScaleAbout(d.Items, Enumerable.Range(n0, d.Items.Count - n0).ToList(), Z(PlanNotes.Title));
            d.Notes[key] = new NoteInfo { Home = at + new P2(0, 4.2) };
        }
        notes.Apply(d, sc); return (lines, d.Items, d.Notes);
    }
}
