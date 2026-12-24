using System.Text.Json.Serialization;

namespace Vk.Core.Drawing;

/// <summary>Ndryshimi me dorë i një etikete ose rreshti kuotash: zhvendosja (mm letre), madhësia (1 = e zakonshme), e fikur.</summary>
public sealed class NoteEdit
{
    public double Dx { get; set; }
    public double Dy { get; set; }
    public double Scale { get; set; } = 1;
    public bool Off { get; set; }
    [JsonIgnore] public bool Empty => Math.Abs(Dx) < 0.05 && Math.Abs(Dy) < 0.05 && Math.Abs(Scale - 1) < 0.005 && !Off;
}

/// <summary>
/// Shënimet e planit të strukturave (dritarja Plani i strukturave): etiketat dhe kuotat lëvizen, zvogëlohen ose fiken për të gjitha
/// (sipas llojit, <see cref="Classes"/>) ose vetëm për njërën (<see cref="Items"/>, çelësi "lloji|id" si te <see cref="Prim.Note"/>).
/// Ruhen te zgjedhjet e fletëve (vk_fletet.json) dhe zbatohen njësoj në ekran, në fletën K-SP, DWG, DXF dhe PDF.
/// </summary>
public sealed class PlanNotes
{
    public const string Column = "kolona", Wall = "mur", Core = "kafaz", Beam = "tra", Slab = "soletë", AxisFace = "aks-faqe", WallDim = "kuota-mur", Span = "drita",
                        Joist = "traveta", Outer = "kuota-jashtë", Axis = "akse", Pile = "pilota", Head = "koka", Stair = "shkallë", Ramp = "rampa", Radial = "harqe";

    /// <summary>Llojet me emrin për përdoruesin; Dim = kuota (jo etiketa).</summary>
    public static readonly (string Key, string Name, bool Dim)[] Classes =
    {
        (Column, "Etiketat e kolonave", false), (Wall, "Etiketat e mureve", false), (Core, "Etiketa e kafazit", false), (Beam, "Etiketat e trarëve", false),
        (Slab, "Rombet e soletave", false), (Stair, "Shënimet e shkallëve", false), (Ramp, "Shënimet e rampës", false), (Pile, "Etiketat e pilotave", false), (Head, "Etiketat e kapitelave", false),
        (AxisFace, "Kuotat aks–faqe te kolonat", true), (WallDim, "Kuotat e mureve dhe kafazit", true), (Span, "Dritat e paneleve", true), (Joist, "Kuotat e travetave", true),
        (Outer, "Kuotat e jashtme", true), (Radial, "Këndet dhe rrezet", true), (Axis, "Kutitë e akseve", false),
    };
    public static string Name(string cls) => Classes.FirstOrDefault(c => c.Key == cls).Name ?? cls;
    public static bool IsDim(string cls) => Classes.FirstOrDefault(c => c.Key == cls).Dim;
    public static string ClassOf(string note) { int i = note.IndexOf('|'); return i < 0 ? note : note[..i]; }

    /// <summary>Madhësia e shkrimit për çdo lloj (1 = si shablloni i VAEKU-t).</summary>
    public Dictionary<string, double> Scale { get; set; } = new();
    /// <summary>Llojet e fikura.</summary>
    public HashSet<string> Off { get; set; } = new();
    public Dictionary<string, NoteEdit> Items { get; set; } = new();

    public static readonly PlanNotes None = new();
    [JsonIgnore] public bool Empty => Off.Count == 0 && Items.Count == 0 && Scale.Values.All(v => Math.Abs(v - 1) < 0.005);

    public double ScaleOf(string cls) => Scale.TryGetValue(cls, out var v) && v is >= 0.4 and <= 2.5 ? v : 1;
    public void SetScale(string cls, double v) { if (Math.Abs(v - 1) < 0.005) Scale.Remove(cls); else Scale[cls] = Math.Clamp(v, 0.4, 2.5); }
    public void SetOff(string cls, bool off) { if (off) Off.Add(cls); else Off.Remove(cls); }

    public void Move(string note, double dx, double dy) => Edit(note, e => { e.Dx = Math.Round(e.Dx + dx, 2); e.Dy = Math.Round(e.Dy + dy, 2); });
    public void Edit(string note, Action<NoteEdit> f)
    {
        if (!Items.TryGetValue(note, out var e)) Items[note] = e = new NoteEdit();
        f(e);
        e.Scale = Math.Clamp(e.Scale, 0.4, 2.5);
        if (e.Empty) Items.Remove(note);
    }

    /// <summary>Kthen gjithçka te vendet e programit (ose vetëm një lloj).</summary>
    public void Reset(string? cls = null)
    {
        if (cls is null) { Scale.Clear(); Off.Clear(); Items.Clear(); return; }
        Scale.Remove(cls); Off.Remove(cls);
        foreach (var k in Items.Keys.Where(k => ClassOf(k) == cls).ToList()) Items.Remove(k);
    }

    public PlanNotes Clone() => new() { Scale = new(Scale), Off = new(Off), Items = Items.ToDictionary(k => k.Key, k => new NoteEdit { Dx = k.Value.Dx, Dy = k.Value.Dy, Scale = k.Value.Scale, Off = k.Value.Off }) };

    /// <summary>
    /// Zbaton ndryshimet e veçanta te plani i vizatuar. Rreshti i kuotave lëviz vetëm pingul me veten (vija ndihmëse zgjatet); etiketa e
    /// larguar mbi 6 mm merr vijë drejt elementit (<paramref name="anchors"/>).
    /// </summary>
    internal void Apply(Drawing d, IReadOnlyDictionary<string, P2> anchors)
    {
        if (Items.Count == 0) return;
        var groups = new Dictionary<string, List<int>>();
        for (int i = 0; i < d.Items.Count; i++)
            if (d.Items[i].Note is { } n && Items.ContainsKey(n)) (groups.TryGetValue(n, out var l) ? l : groups[n] = new()).Add(i);
        var gone = new HashSet<int>();
        foreach (var (n, ix) in groups)
        {
            var e = Items[n];
            if (e.Off) { gone.UnionWith(ix); continue; }
            if (Math.Abs(e.Scale - 1) > 0.005) ScaleAbout(d.Items, ix, e.Scale);
            var v = new P2(e.Dx, e.Dy);
            if (v.Len < 0.05) continue;
            var dims = ix.Where(i => d.Items[i] is Dim).Select(i => (Dim)d.Items[i]).ToList();
            if (dims.Count > 0)
            {
                var nrm = dims.MaxBy(x => (x.B - x.A).Len)!.N;
                var w = nrm * v.Dot(nrm);
                foreach (var i in ix)
                    d.Items[i] = d.Items[i] is Dim dm ? (Math.Abs(dm.Off) < 1e-9 ? dm.Move(w) : dm with { Off = dm.Off + w.Dot(dm.N) }) : d.Items[i].Move(w);
                continue;
            }
            foreach (var i in ix) d.Items[i] = d.Items[i].Move(v);
            if (v.Len > 6 && anchors.TryGetValue(n, out var a))
            {
                var b = Box.Empty; foreach (var i in ix) d.Items[i].Extend(ref b);
                var q = new P2(Math.Clamp(a.X, b.MinX, b.MaxX), Math.Clamp(a.Y, b.MinY, b.MaxY));
                if ((q - a).Len > 1) { d.Items.Add(new Line(q, a, Layers.Thin) { Note = n }); d.Items.Add(new Circle(a, 0.4, Layers.Thin, true) { Note = n }); }
            }
        }
        if (gone.Count > 0) { int i = 0; d.Items.RemoveAll(_ => gone.Contains(i++)); }
    }

    /// <summary>Zmadhon ose zvogëlon një grup rreth qendrës së tij (kuotat: vetëm shkrimin).</summary>
    internal static void ScaleAbout(List<Prim> items, IReadOnlyList<int> ix, double f)
    {
        var b = Box.Empty; bool any = false;
        foreach (var i in ix) if (items[i] is not Dim) { items[i].Extend(ref b); any = true; }
        var c = any ? b.Center : default;
        P2 S(P2 q) => c + (q - c) * f;
        foreach (var i in ix)
            items[i] = items[i] switch
            {
                Text t => t with { At = S(t.At), H = t.H * f },
                Line l => l with { A = S(l.A), B = S(l.B) },
                PLine p => p with { Pts = p.Pts.Select(S).ToList(), Width = p.Width * f },
                Circle o => o with { C = S(o.C), R = o.R * f },
                Hatch h => h with { Boundary = h.Boundary.Select(S).ToList(), Holes = h.Holes.Select(q => (IReadOnlyList<P2>)q.Select(S).ToList()).ToList() },
                Dim m => m with { TextH = m.TextH * f, Lift = m.Lift * f, Shift = m.Shift == 0 ? 0 : m.Shift + Math.Sign(m.Shift) * TextMetrics.Width(m.Value, m.TextH) * (f - 1) / 2 },
                _ => items[i],
            };
    }
}
