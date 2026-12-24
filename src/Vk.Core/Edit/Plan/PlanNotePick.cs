using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>Etiketat dhe rreshtat e kuotave të planit të vizatuar, për t'i kapur me maus (mm letre).</summary>
public sealed class PlanNotePick
{
    readonly Dictionary<string, List<Prim>> _of = new();
    readonly Dictionary<string, List<Box>> _hit = new();

    public PlanNotePick(IEnumerable<Prim> items)
    {
        foreach (var p in items)
        {
            if (p.Note is not { } n) continue;
            (_of.TryGetValue(n, out var l) ? l : _of[n] = new()).Add(p);
            // kuota: vija e saj dhe shkrimi (jo vijat ndihmëse, që kalojnë mbi gjithë planin); etiketa: kutia e pjesëve të saj
            var b = Box.Empty;
            if (p is Dim d) { b.Add(d.DA); b.Add(d.DB); b = b.Inflate(Math.Max(d.TextH, 1.2)); }
            else if (p is Line) continue;
            else p.Extend(ref b);
            (_hit.TryGetValue(n, out var h) ? h : _hit[n] = new()).Add(b);
        }
    }

    public IEnumerable<string> Keys => _of.Keys;
    public IReadOnlyList<Prim> Items(string note) => _of.TryGetValue(note, out var l) ? l : Array.Empty<Prim>();
    public bool Has(string note) => _of.ContainsKey(note);

    /// <summary>Kutia e gjithë shënimit (etiketa) ose e vijës së kuotave.</summary>
    public Box BoxOf(string note)
    {
        var b = Box.Empty;
        if (_hit.TryGetValue(note, out var h)) foreach (var x in h) { b.Add(x.Min); b.Add(x.Max); }
        return b;
    }

    /// <summary>Shënimi nën pikën <paramref name="q"/> (letër, mm): kutia më e vogël që e përmban.</summary>
    public string? At(P2 q, double tol = 0.6)
    {
        string? best = null; double ba = double.MaxValue;
        foreach (var (n, l) in _hit)
            foreach (var b in l)
            {
                var i = b.Inflate(tol);
                if (!i.Contains(q)) continue;
                double a = i.W * i.H; if (a < ba) { ba = a; best = n; }
            }
        return best;
    }

    /// <summary>Shënimi i zhvendosur me <paramref name="v"/>, si do të dalë pas lëshimit (kuotat vetëm pingul).</summary>
    public List<Prim> Moved(string note, P2 v)
    {
        var w = DimNormal(note) is { } n ? n * v.Dot(n) : v;
        return Items(note).Select(p => p is Dim d && Math.Abs(d.Off) > 1e-9 ? d with { Off = d.Off + w.Dot(d.N) } : p.Move(w)).ToList();
    }

    /// <summary>Shënimi është rresht kuotash: lëviz vetëm pingul me veten.</summary>
    public P2? DimNormal(string note)
    {
        var d = Items(note).OfType<Dim>().MaxBy(x => (x.B - x.A).Len);
        return d is null ? null : d.N;
    }
}

/// <summary>Shtresat e planit në ekran: fshehja e tyre nuk prek fletën.</summary>
[Flags]
public enum PlanLayers { None = 0, Columns = 1, Beams = 2, Slabs = 4, Notes = 8, All = Columns | Beams | Slabs | Notes }

public static class PlanLayer
{
    public static PlanLayers Of(Prim p)
    {
        if (p.Note is { } n)
            return PlanNotes.IsDim(PlanNotes.ClassOf(n)) ? PlanLayers.Notes : PlanNotes.ClassOf(n) switch
            {
                PlanNotes.Column or PlanNotes.Wall or PlanNotes.Core or PlanNotes.Head => PlanLayers.Columns,
                PlanNotes.Beam => PlanLayers.Beams,
                PlanNotes.Axis => PlanLayers.Notes,
                _ => PlanLayers.Slabs,
            };
        if (p.Ref?.StartsWith("tra:") == true) return PlanLayers.Beams;
        if (p.Layer is Layers.PlanBeam or Layers.PlanBeamEdge) return p.Ref?.StartsWith("mur") == true ? PlanLayers.Columns : PlanLayers.Beams;
        if (p.Layer is Layers.PlanCut or Layers.Concrete) return PlanLayers.Columns;
        if (p.Ref is not null || p.Layer is Layers.PlanEdge or Layers.Thin or Layers.PlanBlock or Layers.PlanPool or Layers.PlanSlab or Layers.PlanSlabOther) return PlanLayers.Slabs;
        return PlanLayers.Notes;
    }
}
