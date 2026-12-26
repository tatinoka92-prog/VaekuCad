using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>Etiketat dhe rreshtat e kuotave të planit të vizatuar, për t'i kapur me maus (mm letre).</summary>
public sealed class PlanNotePick
{
    readonly Dictionary<string, List<Prim>> _of = new();
    readonly Dictionary<string, List<Box>> _hit = new(), _box = new();

    readonly IReadOnlyDictionary<string, NoteInfo> _info;
    readonly PlanNotes _notes;
    public IReadOnlyDictionary<string, NoteInfo> Info => _info;

    /// <param name="info">Vendi i vetë dhe kufijtë e çdo shënimi (<see cref="Drawing.Notes"/>).</param>
    /// <param name="notes">Ndryshimet me të cilat u vizatua plani.</param>
    public PlanNotePick(IEnumerable<Prim> items, IReadOnlyDictionary<string, NoteInfo>? info = null, PlanNotes? notes = null)
    {
        _info = info ?? new Dictionary<string, NoteInfo>(); _notes = notes ?? PlanNotes.None;
        foreach (var p in items)
        {
            if (p.Note is not { } n) continue;
            if (p.Lead) continue;     // vija treguese nuk kapet dhe nuk lëviz me shkrimin
            (_of.TryGetValue(n, out var l) ? l : _of[n] = new()).Add(p);
            // kuota: vija e saj dhe shkrimi (jo vijat ndihmëse, që kalojnë mbi gjithë planin); etiketa: kutia e pjesëve të saj
            var b = Box.Empty;
            if (p is Dim d) { b.Add(d.DA); b.Add(d.DB); b = b.Inflate(Math.Max(d.TextH, 1.2)); (_box.TryGetValue(n, out var bx) ? bx : _box[n] = new()).Add(b); continue; }
            else if (p is Line) continue;
            else p.Extend(ref b);
            (_hit.TryGetValue(n, out var h) ? h : _hit[n] = new()).Add(b);
            (_box.TryGetValue(n, out var hb) ? hb : _box[n] = new()).Add(b);
        }
    }

    public IEnumerable<string> Keys => _of.Keys;
    public IReadOnlyList<Prim> Items(string note) => _of.TryGetValue(note, out var l) ? l : Array.Empty<Prim>();
    public bool Has(string note) => _of.ContainsKey(note);

    /// <summary>Pjesët që tregojnë vendin e shënimit kur rreshtohet: shkrimi me kornizën, ose vija e kuotave; jo vijat ndihmëse.</summary>
    public IEnumerable<Prim> Solid(string note) => Items(note).Where(p => p is not Line).Select(p => p is Dim d ? new Line(d.DA, d.DB, d.Layer) : p);

    /// <summary>Kutia e gjithë shënimit (etiketa) ose e vijës së kuotave.</summary>
    public Box BoxOf(string note)
    {
        var b = Box.Empty;
        if (_box.TryGetValue(note, out var h)) foreach (var x in h) { b.Add(x.Min); b.Add(x.Max); }
        return b;
    }

    /// <summary>Shënimi nën pikën <paramref name="q"/> (letër, mm): kutia më e vogël që e përmban.</summary>
    /// <param name="only">Kapen vetëm shënimet e këtij lloji (<see cref="PlanNotes.Own"/>).</param>
    public string? At(P2 q, double tol = 0.6, string? only = null)
    {
        string? best = null; double ba = double.MaxValue;
        void Try(string n, double area) { if (area < ba) { ba = area; best = n; } }
        foreach (var (n, l) in _of)
        {
            if (only is not null && PlanNotes.ClassOf(n) != only) continue;
            foreach (var b in _hit.TryGetValue(n, out var hb) ? hb : new()) { var i = b.Inflate(tol); if (i.Contains(q)) Try(n, i.W * i.H); }
            // kuota kapet te vija dhe te shkrimi i saj; e pjerrëta ka kuti të madhe bosh, që nuk vlen
            foreach (var d in l.OfType<Dim>())
            {
                var u = (d.DB - d.DA).Unit; double L = (d.DB - d.DA).Len, s = (q - d.DA).Dot(u), h = Math.Max(d.TextH, 1.2) + tol;
                if (s >= -tol && s <= L + tol && Math.Abs((q - d.DA).Dot(u.Perp)) <= h) Try(n, L * 2 * h);
            }
        }
        return best;
    }

    /// <summary>Kuota e rreshtit më afër pikës: ajo që fshihet më vete.</summary>
    public Dim? DimAt(string note, P2 q) => Items(note).OfType<Dim>().MinBy(d => Vk.Core.Analysis.Columns.DistToSeg(q, d.DA, d.DB));

    /// <summary>Korniza rreth shënimit (letër, mm): te etiketa ose kuota e pjerrët, e pjerrët si ajo.</summary>
    public List<P2> Outline(string note, double pad = 0)
    {
        double a = 0; var l = Items(note).Where(p => !p.Fix).ToList();
        if (l.OfType<Dim>().MaxBy(d => (d.B - d.A).Len) is { } row) a = Math.Atan2((row.DB - row.DA).Y, (row.DB - row.DA).X);
        else if (l.Count > 0) a = Pose(note).Rot * Math.PI / 180;
        Box b;
        if (Math.Abs(Math.Sin(2 * a)) < 0.01) { a = 0; b = BoxOf(note); }
        else
        {
            b = Box.Empty; void Add(P2 q) => b.Add(q.Rot(-a));
            foreach (var p in l)
                if (p is Dim d) foreach (var h in new[] { d.TextH, -d.TextH }) { Add(d.DA + d.N * h); Add(d.DB + d.N * h); }
                else if (p is Text t) { var c = Box.Empty; (t with { At = t.At.Rot(-a), Rot = t.Rot - a }).Extend(ref c); b.Add(c.Min); b.Add(c.Max); }
                else if (p is PLine pl) foreach (var q in pl.Pts) Add(q);
        }
        b = b.Inflate(pad);
        return new[] { b.Min, new P2(b.MaxX, b.MinY), b.Max, new P2(b.MinX, b.MaxY) }.Select(q => q.Rot(a)).ToList();
    }

    /// <summary>Zhvendosja që lejohet: etiketa kudo; rreshti i kuotave vetëm paralel me veten dhe pa dalë nga elementi që mat.</summary>
    public P2 Allowed(string note, P2 v)
    {
        if (DimNormal(note) is not { } n) return v;
        double w = v.Dot(n);
        if (_info.TryGetValue(note, out var i) && i.N is { } n0)
        {
            double s = Math.Sign(n.Dot(n0)), to = i.W + s * w; if (i.Limit is { } lim) to = lim(to);
            w = s * (to - i.W);
        }
        return n * w;
    }

    /// <summary>Shënimi i zhvendosur me <paramref name="v"/>, si do të dalë pas lëshimit.</summary>
    public List<Prim> Moved(string note, P2 v)
    {
        var w = Allowed(note, v); var l = Items(note); if (_info.TryGetValue(note, out var mine) && mine.Redraw is { } again) return again(w, null);
        if (_info.TryGetValue(note, out var i) && i.N is { } n) return PlanNotes.Slide(l, i, w.Dot(n), i.W + w.Dot(n));
        return Led(note, l.Select(p => p is Dim d && Math.Abs(d.Off) > 1e-9 ? d with { Off = d.Off + w.Dot(d.N) } : p.Move(w)).ToList());
    }

    /// <summary>Etiketa në vendin e ri bashkë me vijën treguese deri te elementi i saj.</summary>
    List<Prim> Led(string note, List<Prim> l) { if (_info.TryGetValue(note, out var i) && i.N is null) l.AddRange(PlanNotes.Leader(l, i)); return l; }

    /// <summary>Etiketat rrotullohen, rreshtat e kuotave jo.</summary>
    public bool CanTurn(string note) => Has(note) && DimNormal(note) is null;

    /// <summary>Qendra e etiketës siç është tani (rreth saj rrotullohet) dhe këndi i shkrimit (gradë, −90 … 90).</summary>
    public (P2 C, double Rot) Pose(string note)
    {
        var l = Items(note);
        if (l.Count == 0) return default;
        double r = (l.OfType<Text>().FirstOrDefault()?.Rot ?? 0) * 180 / Math.PI;
        return (_info.TryGetValue(note, out var i) && i.Redraw is not null ? i.C : PlanNotes.Centre(l), Upright(r));
    }

    /// <summary>I njëjti drejtim, i lexueshëm nga poshtë ose nga e djathta: −90 &lt; këndi ≤ 90.</summary>
    public static double Upright(double deg) { deg %= 180; return deg > 90 + 1e-6 ? deg - 180 : deg <= -90 + 1e-6 ? deg + 180 : deg; }

    /// <summary>Rrotullimi (<see cref="NoteEdit.Angle"/>) me të cilin shkrimi del në këndin <paramref name="deg"/>.</summary>
    public double AngleFor(string note, double deg) => Math.Round(deg - (_info.TryGetValue(note, out var i) ? i.Rot : 0), 2);

    /// <summary>Etiketa e rrotulluar që shkrimi të dalë në këndin <paramref name="deg"/>, si do të dalë pas lëshimit.</summary>
    public List<Prim> Turned(string note, double deg)
    {
        if (_info.TryGetValue(note, out var mine) && mine.Redraw is { } again) return again(default, deg);
        double now = _notes.Items.TryGetValue(note, out var e) ? e.Angle : 0;
        return Led(note, PlanNotes.Turn(Items(note), Pose(note).C, AngleFor(note, deg) - now));
    }

    /// <summary>Shënimet që preken nga dritarja e zgjedhjes (mm letre); <paramref name="crossing"/> = edhe ata pjesërisht brenda.</summary>
    public List<string> InWindow(Box w, bool crossing) => Keys.Where(n => BoxOf(n) is var b && (w.Contains(b.Min) && w.Contains(b.Max) || crossing && b.Overlaps(w))).ToList();

    /// <summary>Shënimi është rresht kuotash: lëviz vetëm pingul me veten.</summary>
    public P2? DimNormal(string note)
    {
        var d = Items(note).OfType<Dim>().MaxBy(x => (x.B - x.A).Len);
        return d is null ? null : d.N;
    }
}

/// <summary>Shtresat e planit në ekran: fshehja e tyre nuk prek fletën.</summary>
[Flags]
public enum PlanLayers { None = 0, Columns = 1, Beams = 2, Slabs = 4, Notes = 8, Lines = 16, All = Columns | Beams | Slabs | Notes | Lines }

public static class PlanLayer
{
    public static PlanLayers Of(Prim p)
    {
        if (p.Note is { } n)
            return PlanNotes.IsDim(PlanNotes.ClassOf(n)) ? PlanLayers.Notes : PlanNotes.ClassOf(n) switch
            {
                PlanNotes.Column or PlanNotes.Wall or PlanNotes.Core or PlanNotes.Head => PlanLayers.Columns,
                PlanNotes.Beam => PlanLayers.Beams,
                PlanNotes.Axis or PlanNotes.Own => PlanLayers.Notes,
                _ => PlanLayers.Slabs,
            };
        if (p.Layer is Layers.PlanLine or Layers.PlanLineDash) return PlanLayers.Lines;
        if (p.Ref?.StartsWith("tra:") == true) return PlanLayers.Beams;
        if (p.Layer is Layers.PlanBeam or Layers.PlanBeamEdge) return p.Ref?.StartsWith("mur") == true ? PlanLayers.Columns : PlanLayers.Beams;
        if (p.Layer is Layers.PlanCut or Layers.Concrete) return PlanLayers.Columns;
        if (p.Ref is not null || p.Layer is Layers.PlanEdge or Layers.Thin or Layers.PlanBlock or Layers.PlanPool or Layers.PlanSlab or Layers.PlanSlabOther) return PlanLayers.Slabs;
        return PlanLayers.Notes;
    }
}
