using System.Text.Json.Serialization;

namespace Vk.Core.Drawing;

/// <summary>Ndryshimi me dorë i një etikete ose rreshti kuotash: zhvendosja (mm letre), këndi, madhësia (1 = e zakonshme), e fikur.</summary>
public sealed class NoteEdit
{
    public double Dx { get; set; }
    public double Dy { get; set; }
    public double Scale { get; set; } = 1;
    public bool Off { get; set; }
    /// <summary>Rrotullimi rreth qendrës së etiketës (gradë, kundër orës), mbi këndin e vet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Angle { get; set; }
    /// <summary>Etiketa nis nga qendra e elementit (soletës, traut …), jo nga vendi i zgjedhur nga programi; ndjek elementin kur ndryshon.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Mid { get; set; }
    /// <summary>
    /// Dx, Dy maten nga qendra e elementit (kolona, muri, trau …), jo nga vendi i programit: etiketa e lëvizur me dorë shkon bashkë me
    /// elementin dhe nuk kërcen kur programi do ta vinte gjetkë.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Tie { get; set; }
    /// <summary>Te rreshti i kuotave: kuotat e fshira një nga një (<see cref="PlanNotes.CutOf"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<double[]>? Gone { get; set; }
    [JsonIgnore] public bool Empty => !Tie && Gone is not { Count: > 0 } && Math.Abs(Dx) < 0.05 && Math.Abs(Dy) < 0.05 && Math.Abs(Scale - 1) < 0.005 && !Off && !Mid && Math.Abs(Angle) < 0.05;
    public NoteEdit Copy() => (NoteEdit)MemberwiseClone();
}

/// <summary>Çfarë di programi për një shënim të vizatuar: vendi i vetë, elementi i tij dhe, te kuotat, sa mund të lëvizë.</summary>
public sealed class NoteInfo
{
    /// <summary>Elementi ku shkon vija e etiketës së larguar; null = pa vijë.</summary>
    public P2? Anchor { get; set; }
    /// <summary>Kontura e elementit (mm letre): vija treguese mbaron te faqja e tij.</summary>
    public IReadOnlyList<IReadOnlyList<P2>>? Shape { get; set; }
    /// <summary>Qendra e elementit: vendi i komandës "Në qendër".</summary>
    public P2? Home { get; set; }
    /// <summary>Drejtimi i elementit, për "sipas elementit".</summary>
    public P2? Dir { get; set; }
    /// <summary>Qendra e etiketës ku e vuri programi, dhe këndi i shkrimit (gradë).</summary>
    public P2 C { get; set; }
    public double Rot { get; set; }
    /// <summary>Rreshti i kuotave: normalja, zhvendosja e zbatuar dhe ajo e lejuar më e afërt (mm letre, sipas normales).</summary>
    public P2? N { get; set; }
    public double W { get; set; }
    public Func<double, double>? Limit { get; set; }
    /// <summary>Kuota e dritës matet sërish në vendin e ri (paneli i pjerrët e ka tjetër).</summary>
    public Func<double, Dim?>? Measure { get; set; }
    /// <summary>Shkrimi i përdoruesit (<see cref="PlanText"/>): shkalla e planit dhe rivizatimi i tij i zhvendosur (mm letre) ose në kënd tjetër.</summary>
    public int Sc { get; set; }
    public Func<P2, double?, List<Prim>>? Redraw { get; set; }
    /// <summary>Maja e shigjetës së shënimit (mm letre).</summary>
    public P2? Tip { get; set; }
}

/// <summary>Rreshtimi i etiketave të zgjedhura me të parën.</summary>
public enum NoteAlign { Left, CenterX, Right, Top, CenterY, Bottom }

/// <summary>
/// Shënimet e planit të strukturave (dritarja Plani i strukturave): etiketat dhe kuotat lëvizen, zvogëlohen ose fiken për të gjitha
/// (sipas llojit, <see cref="Classes"/>) ose vetëm për njërën (<see cref="Items"/>, çelësi "lloji|id" si te <see cref="Prim.Note"/>).
/// Ruhen te zgjedhjet e fletëve (vk_fletet.json) dhe zbatohen njësoj në ekran, në fletën K-SP, DWG, DXF dhe PDF.
/// </summary>
public sealed partial class PlanNotes
{
    public const string Column = "kolona", Wall = "mur", Core = "kafaz", Beam = "tra", Slab = "soletë", AxisFace = "aks-faqe", WallDim = "kuota-mur", Span = "drita",
                        Joist = "traveta", Outer = "kuota-jashtë", Axis = "akse", Pile = "pilota", Head = "koka", Stair = "shkallë", Ramp = "rampa", Radial = "harqe", Title = "titulli", Tower = "kulla", Own = "shkrim", Opening = "hapje";

    /// <summary>Llojet me emrin për përdoruesin; Dim = kuota (jo etiketa).</summary>
    public static readonly (string Key, string Name, bool Dim)[] Classes =
    {
        (Column, "Etiketat e kolonave", false), (Wall, "Etiketat e mureve", false), (Core, "Etiketa e kafazit", false), (Beam, "Etiketat e trarëve", false),
        (Slab, "Rombet e soletave", false), (Opening, "Hapjet e soletave (diagonalet, përmasat)", false), (Stair, "Shënimet e shkallëve", false), (Ramp, "Shënimet e rampës", false), (Pile, "Etiketat e pilotave", false), (Head, "Etiketat e kapitelave", false),
        (AxisFace, "Kuotat aks–faqe te kolonat", true), (WallDim, "Kuotat e mureve dhe kafazit", true), (Span, "Dritat e paneleve", true), (Joist, "Kuotat e travetave", true),
        (Outer, "Kuotat e jashtme", true), (Radial, "Këndet dhe rrezet", true), (Axis, "Kutitë e akseve", false), (Tower, "Gjurma dhe emri i kullave", false), (Title, "Titulli i planit", false), (Mine, "Kuotat e mia", true), (Own, "Shkrimet dhe shënimet e mia", false),
    };
    public static string Name(string cls) => Classes.FirstOrDefault(c => c.Key == cls).Name ?? cls;
    public static bool IsDim(string cls) => Classes.FirstOrDefault(c => c.Key == cls).Dim;
    public static string ClassOf(string note) { int i = note.IndexOf('|'); return i < 0 ? note : note[..i]; }

    /// <summary>Madhësia e shkrimit për çdo lloj (1 = si shablloni i VAEKU-t).</summary>
    public Dictionary<string, double> Scale { get; set; } = new();
    /// <summary>Llojet e fikura.</summary>
    public HashSet<string> Off { get; set; } = new();
    public Dictionary<string, NoteEdit> Items { get; set; } = new();

    /// <summary>Vijat ndihmëse (moduli "Vija"): të gjitha katet, me radhën si u vizatuan.</summary>
    public List<Edit.PlanLine> Lines { get; set; } = new();

    /// <summary>Planet e arkitektit në sfond: ku bien vizatimet e lexuara (<see cref="Edit.UnderFile"/>). Vetëm në ekran, kurrë te fletët.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Edit.PlanUnder>? Back { get => Unders.Count > 0 ? Unders : null; set => Unders = value ?? new(); }
    [JsonIgnore] public List<Edit.PlanUnder> Unders { get; private set; } = new();

    /// <summary>Gropat e gërmimit me mbrojtjen e çdo ane (moduli "Gërmimi").</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Rules.Dig>? Pits { get => Digs.Count > 0 ? Digs : null; set => Digs = value ?? new(); }
    [JsonIgnore] public List<Rules.Dig> Digs { get; private set; } = new();

    /// <summary>Grupet e etiketave dhe kuotave (Ctrl+G): zgjidhen, lëvizin dhe rreshtohen si një copë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<List<string>>? Bound { get; set; }
    public void SetBound(List<List<string>> groups) => Bound = groups.Count > 0 ? groups : null;

    public static readonly PlanNotes None = new();
    [JsonIgnore] public bool Empty => Lines.Count == 0 && Unders.Count == 0 && Digs.Count == 0 && Cuts.Count == 0 && Texts.Count == 0 && Dims.Count == 0 && Pages.Count == 0 && Fit is null && Fits is not { Count: > 0 } && Bound is null && Plain;
    /// <summary>Asnjë etiketë ose kuotë e ndryshuar (vijat nuk numërohen).</summary>
    [JsonIgnore] public bool Plain => Off.Count == 0 && Items.Count == 0 && Axes.Count == 0 && Scale.Values.All(v => Math.Abs(v - 1) < 0.005);

    public double ScaleOf(string cls) => Scale.TryGetValue(cls, out var v) && v is >= 0.4 and <= 2.5 ? v : 1;
    public void SetScale(string cls, double v) { if (Math.Abs(v - 1) < 0.005) Scale.Remove(cls); else Scale[cls] = Math.Clamp(v, 0.4, 2.5); }
    public void SetOff(string cls, bool off) { if (off) Off.Add(cls); else Off.Remove(cls); }

    public void Move(string note, double dx, double dy) => Edit(note, e => { e.Dx = Math.Round(e.Dx + dx, 2); e.Dy = Math.Round(e.Dy + dy, 2); });
    public void Edit(string note, Action<NoteEdit> f)
    {
        if (ClassOf(note) == Own) { if (TextOf(note) is { } mine) EditText(mine, f); return; }
        if (ClassOf(note) == Mine) { if (DimOf(note) is { } own) EditDim(own, f); return; }
        if (!Items.TryGetValue(note, out var e)) Items[note] = e = new NoteEdit();
        f(e);
        e.Scale = Math.Clamp(e.Scale, 0.4, 2.5);
        if (e.Empty) Items.Remove(note);
    }

    /// <summary>Kthen shënimet te vendet e programit (ose vetëm një lloj); vijat mbeten.</summary>
    public void Reset(string? cls = null)
    {
        if (cls is null) { Scale.Clear(); Off.Clear(); Items.Clear(); Axes.Clear(); return; }
        if (cls == Axis) Axes.Clear(); Scale.Remove(cls); Off.Remove(cls);
        foreach (var k in Items.Keys.Where(k => ClassOf(k) == cls).ToList()) Items.Remove(k);
    }

    /// <summary>Kati mori emër tjetër: shënimet e tij ("kuota-mur|KATI 1|M2|v") ndjekin emrin e ri.</summary>
    public void RenameLevels(IReadOnlyDictionary<string, string> names)
    {
        if (names.Count == 0) return;
        Pages = Pages.GroupBy(kv => names.TryGetValue(kv.Key, out var pn) ? pn : kv.Key).ToDictionary(g => g.Key, g => g.First().Value);
        foreach (var x in Dims) if (names.TryGetValue(x.Level, out var dn)) x.Level = dn;
        foreach (var pg in Cuts.SelectMany(c => c.Pages)) if (pg.Levels is { } lv) pg.Levels = lv.Select(k => names.TryGetValue(k, out var cn) ? cn : k).ToList();
        Items = Items.GroupBy(kv => New(kv.Key)).ToDictionary(g => g.Key, g => g.First().Value);
        Bound = Bound?.Select(g => g.Select(New).Distinct().ToList()).ToList();
        string New(string key)
        {
            int i = key.IndexOf('|'); if (i < 0) return key;
            string id = key[(i + 1)..]; int j = id.IndexOfAny(new[] { '|', '@' }); string lev = j < 0 ? id : id[..j];
            return names.TryGetValue(lev, out var n) ? key[..(i + 1)] + n + (j < 0 ? "" : id[j..]) : key;
        }
    }

    public PlanNotes Clone() => new() { Bound = Bound?.Select(g => g.ToList()).ToList(), Fit = Fit, Fits = Fits is null ? null : new(Fits), Scale = new(Scale), Off = new(Off), Items = Items.ToDictionary(k => k.Key, k => k.Value.Copy()), Axes = Axes.ToDictionary(k => k.Key, k => k.Value.Copy()), Texts = Texts.Select(t => t.Copy()).ToList(), Dims = Dims.Select(t => t.Copy()).ToList(), Lines = Lines.Select(l => l.Copy()).ToList(), Back = Unders.Select(u => u.Copy()).ToList(), Pits = Digs.Select(g => g.Copy()).ToList(), ObjectCuts = Cuts.Select(c => c.Copy()).ToList(), Pages = Pages.ToDictionary(k => k.Key, k => k.Value.Copy()) };

    /// <summary>Id e lirë për një vijë të re: "v1", "v2" …</summary>
    public string NextDig() { int i = 1; while (Digs.Any(d => d.Id == $"g{i}")) i++; return $"g{i}"; }
    public string NextLine() { int i = 1; while (Lines.Any(l => l.Id == $"v{i}")) i++; return $"v{i}"; }

    /// <summary>
    /// Zbaton ndryshimet e veçanta te plani i vizatuar. Rreshti i kuotave lëviz vetëm pingul me veten, brenda elementit që mat; etiketa e
    /// lëvizur mbetet e lidhur me elementin: kur largohet nga faqja e tij merr vijë treguese (<see cref="Leader"/>).
    /// </summary>
    internal void Apply(Drawing d, int sc)
    {
        Measure(d);
        if (Items.Count == 0) return;
        foreach (var (n, e) in Items) if (e.Gone is { Count: > 0 } gone0) d.Items.RemoveAll(x => x is Dim q && x.Note == n && IsCut(q, sc, gone0));
        var groups = new Dictionary<string, List<int>>();
        for (int i = 0; i < d.Items.Count; i++)
            if (d.Items[i].Note is { } n && Items.ContainsKey(n)) (groups.TryGetValue(n, out var l) ? l : groups[n] = new()).Add(i);
        MakeRoom(d);
        var gone = new HashSet<int>();
        foreach (var (n, ix) in groups)
        {
            var e = Items[n];
            if (e.Off) { gone.UnionWith(ix); continue; }
            if (Math.Abs(e.Scale - 1) > 0.005) ScaleAbout(d.Items, ix.Where(i => !d.Items[i].Lead).ToList(), e.Scale);
            var info = d.Notes[n]; var v = new P2(e.Dx, e.Dy);
            if (info.N is { } nrm)
            {
                if (v.Len < 0.05) continue;      // edhe kuota e zhvendosur vetë (MakeRoom) mbetet aty
                info.W = info.Limit is { } lim ? lim(v.Dot(nrm)) : v.Dot(nrm);
                if (Math.Abs(info.W) < 0.05) { info.W = 0; continue; }
                var moved = Slide(ix.Select(i => d.Items[i]).ToList(), info, info.W, info.W);
                for (int k = 0; k < ix.Count; k++) d.Items[ix[k]] = moved[k];
                continue;
            }
            if (e.Tie && info.Anchor is { } tie) v += tie - info.C; else if (e.Mid && info.Home is { } home) v += home - info.C;
            if (Math.Abs(e.Angle) > 0.05)
            {
                var turned = Turn(ix.Select(i => d.Items[i]).ToList(), info.C, e.Angle);
                for (int k = 0; k < ix.Count; k++) d.Items[ix[k]] = turned[k];
            }
            bool same = v.Len < 0.05 && Math.Abs(e.Angle) <= 0.05 && Math.Abs(e.Scale - 1) <= 0.005; if (same) continue;
            foreach (var i in ix) if (d.Items[i].Lead) gone.Add(i); else d.Items[i] = d.Items[i].Move(v);
            d.Items.AddRange(Leader(ix.Where(i => !gone.Contains(i)).Select(i => d.Items[i]).ToList(), info));
        }
        if (gone.Count > 0) { int i = 0; d.Items.RemoveAll(_ => gone.Contains(i++)); }
    }

    /// <summary>
    /// Vija treguese nga buza e etiketës te faqja më e afërt e elementit të saj; asgjë kur etiketa është mbi të ose ngjitur me të
    /// (deri 2.2 mm). E njëjtë gjatë zvarritjes, në fletë dhe në DWG.
    /// </summary>
    internal static List<Prim> Leader(IReadOnlyList<Prim> own, NoteInfo info)
    {
        var res = new List<Prim>(); var shape = info.Shape ?? (info.Anchor is { } a ? new[] { new[] { a } } : null); var l = own.Where(p => !p.Lead && !p.Fix).ToList(); if (shape is null || l.Count == 0) return res;
        var frame = FrameOf(l); if (frame.Count < 3) return res; var c = Centre(l);
        if (shape.Any(s => s.Count > 2 && (Geo.Inside(s, c) || frame.Any(q => Geo.Inside(s, q)) || s.Any(q => Geo.Inside(frame, q))))) return res;
        P2 On(IReadOnlyList<P2> s, P2 q) => s.Count == 1 ? s[0] : Enumerable.Range(0, s.Count).Select(i => PlanSheet.Foot(s[i], s[(i + 1) % s.Count], q)).MinBy(x => (x - q).Len);
        // ngjitur me elementin: largësia më e vogël mes kornizës dhe konturës
        double gap = shape.Min(s => Math.Min(frame.Min(q => (On(s, q) - q).Len), s.Min(q => (On(frame, q) - q).Len))); if (gap <= 2.2) return res;
        var near = shape.Select(s => On(s, c)).MinBy(q => (q - c).Len); var u = (near - c).Unit; double edge = PlanSheet.RayAll(frame, c, u).Select(q => (q - c).Dot(u)).DefaultIfEmpty(0).Max(); if ((near - c).Len - edge < 1) return res;
        string? note = l[0].Note; res.Add(new Line(c + u * edge, near, Layers.Thin) { Note = note, Lead = true }); res.Add(new Circle(near, 0.35, Layers.Text) { Fill = true, Note = note, Lead = true }); return res;
    }

    /// <summary>Korniza e etiketës: ajo e vizatuar (elipsi, rombi) ose kutia e shkrimit, e kthyer si ai.</summary>
    static List<P2> FrameOf(IReadOnlyList<Prim> l)
    {
        if (l.OfType<PLine>().FirstOrDefault(p => p.Closed) is { } f) return f.Pts.ToList();
        if (l.OfType<Text>().ToList() is not { Count: > 0 } ts) return new(); double a = ts[0].Rot; var b = Box.Empty;
        foreach (var t in ts) (t with { At = t.At.Rot(-a), Rot = t.Rot - a }).Extend(ref b);
        b = b.Inflate(0.4); return new[] { b.Min, new P2(b.MaxX, b.MinY), b.Max, new P2(b.MinX, b.MaxY) }.Select(q => q.Rot(a)).ToList();
    }

    /// <summary>
    /// Rombi i vendosur në qendër të soletës mund të bjerë mbi kuotat e panelit të vet: ato kuota (kur nuk janë lëvizur me dorë) i lirojnë
    /// vendin, paralel dhe brenda panelit, në anën ku bien më pak mbi shkrimet e tjera.
    /// </summary>
    void MakeRoom(Drawing d)
    {
        foreach (var (note, e) in Items.Where(x => x.Value is { Mid: true, Off: false } && ClassOf(x.Key) == Slab).ToList())
        {
            if (!d.Notes.TryGetValue(note, out var info) || info.Home is not { } home) continue;
            string pid = note[(Slab.Length + 1)..]; var own = d.Items.Where(x => x.Note == note && !x.Fix && x is not Line).ToList();
            var move = home + new P2(e.Dx, e.Dy) - info.C; var pts = new List<P2>();
            foreach (var x in Turn(own, info.C, e.Angle))
                if (x is PLine l) pts.AddRange(l.Pts.Select(q => q + move));
                else if (x is Text) { var b = Box.Empty; x.Extend(ref b); if (own.OfType<PLine>().FirstOrDefault() is { } f && b.MaxY < Geo.BoundsOf(f.Pts).MinY + 0.1) foreach (var q in new[] { b.Min, b.Max, new P2(b.MinX, b.MaxY), new P2(b.MaxX, b.MinY) }) pts.Add(q + move); }
            if (pts.Count == 0) continue;
            foreach (var key in d.Notes.Keys.Where(k => k.StartsWith($"{Joist}|{pid}|") || k.StartsWith($"{Span}|{pid}|")).ToList())
            {
                if (d.Notes[key].N is not { } n || Items.TryGetValue(key, out var me) && new P2(me.Dx, me.Dy).Len >= 0.05) continue;
                var ix = Enumerable.Range(0, d.Items.Count).Where(i => d.Items[i].Note == key).ToList(); var row = ix.Select(i => d.Items[i]).ToList(); var dims = row.OfType<Dim>().ToList();
                if (dims.Count == 0) continue;
                static IEnumerable<P2> Of(Dim x) { var t = x.TextBox; return new[] { x.DA, x.DB, t.Min, t.Max, new P2(t.MinX, t.MaxY), new P2(t.MaxX, t.MinY) }; }
                double lo = dims.Min(x => Of(x).Min(q => q.Dot(n))), hi = dims.Max(x => Of(x).Max(q => q.Dot(n))), a = pts.Min(q => q.Dot(n)) - 0.8, b1 = pts.Max(q => q.Dot(n)) + 0.8;
                var u = n.Perp; double s0 = dims.Min(x => Math.Min(x.DA.Dot(u), x.DB.Dot(u))), s1 = dims.Max(x => Math.Max(x.DA.Dot(u), x.DB.Dot(u)));
                if (lo >= b1 || hi <= a || pts.Max(q => q.Dot(u)) <= s0 || pts.Min(q => q.Dot(u)) >= s1) continue;
                var other = d.Items.Where(x => x.Note != key && x.Note != note && x is Text or Dim && x.Note != key && x.Note != note).Select(x => x is Dim m ? m.TextBox : BoxOf(x)).ToList();
                var best = new[] { b1 - lo, a - hi }.Where(w => d.Notes[key].Limit is not { } lim || Math.Abs(lim(w) - w) < 0.05)
                    .Select(w => (W: w, New: Slide(row, d.Notes[key], w, w))).OrderBy(x => x.New.OfType<Dim>().Count(m => other.Any(o => o.Overlaps(m.TextBox)))).ThenBy(x => Math.Abs(x.W)).FirstOrDefault();
                if (best.New is null) continue;
                for (int i = 0; i < ix.Count && i < best.New.Count; i++) d.Items[ix[i]] = best.New[i];
                d.Notes[key].W = best.W;
            }
        }
        static Box BoxOf(Prim p) { var b = Box.Empty; p.Extend(ref b); return b; }
    }

    /// <summary>Vendi dhe këndi i çdo shënimi, siç i vuri programi.</summary>
    static void Measure(Drawing d)
    {
        foreach (var g in d.Items.Where(p => p.Note is not null).GroupBy(p => p.Note!))
        {
            if (!d.Notes.TryGetValue(g.Key, out var info)) d.Notes[g.Key] = info = new NoteInfo();
            if (g.OfType<Dim>().MaxBy(x => (x.B - x.A).Len) is { } dm) { info.N = dm.N; continue; }
            info.C = Centre(g); info.Rot = (g.OfType<Text>().FirstOrDefault()?.Rot ?? 0) * 180 / Math.PI;
        }
    }

    /// <summary>Qendra e etiketës: pa shigjetat dhe pa vijat; rombi me kuotë poshtë rrotullohet rreth rombit.</summary>
    internal static P2 Centre(IEnumerable<Prim> items)
    {
        var l = items.Where(p => !p.Fix && !p.Lead).ToList();
        if (l.OfType<PLine>().FirstOrDefault(p => p.Closed) is { } frame) return Geo.BoundsOf(frame.Pts).Center;
        var b = Box.Empty; foreach (var p in l.Where(p => p is not Line).DefaultIfEmpty(l[0])) p.Extend(ref b);
        return b.Center;
    }

    /// <summary>
    /// Rreshti i kuotave i zhvendosur me <paramref name="w"/> mm letre sipas normales; <paramref name="total"/> = largësia nga vendi
    /// i vetë (drita matet sërish atje).
    /// </summary>
    internal static List<Prim> Slide(IReadOnlyList<Prim> items, NoteInfo info, double w, double total)
    {
        if (info.Measure is { } m && items.Count == 1 && items[0] is Dim one && m(total) is { } again) return new() { again with { Note = one.Note, TextH = one.TextH, Blk = one.Blk, Ref = one.Ref } };
        var v = info.N!.Value * w;
        return items.Select(p => p is Dim dm && Math.Abs(dm.Off) > 1e-9 ? dm with { Off = dm.Off + v.Dot(dm.N) } : p.Move(v)).ToList();
    }

    /// <summary>Etiketa e rrotulluar rreth qendrës së vet; shigjetat e soletës mbeten në drejtimin e punës dhe nisin nga maja e re e rombit.</summary>
    internal static List<Prim> Turn(IReadOnlyList<Prim> items, P2 c, double deg)
    {
        double a = deg * Math.PI / 180; P2 T(P2 q) => c + (q - c).Rot(a);
        var frame = items.OfType<PLine>().FirstOrDefault(p => p.Closed && !p.Fix)?.Pts; var after = frame?.Select(T).ToList();
        double Reach(IReadOnlyList<P2> poly, P2 u) => PlanSheet.RayAll(poly, c, u).Select(q => (q - c).Dot(u)).DefaultIfEmpty(0).Max();
        P2 Out(Prim p)
        {
            if (frame is null || after is null) return default;
            var b = Box.Empty; p.Extend(ref b); if ((b.Center - c).Len < 0.1) return default;
            var u = (b.Center - c).Unit; return u * (Reach(after, u) - Reach(frame, u));
        }
        return items.Select(p => p.Fix ? p.Move(Out(p)) : p switch
        {
            Text t => t with { At = T(t.At), Rot = t.Rot + a },
            Line l => l with { A = T(l.A), B = T(l.B) },
            PLine l => l with { Pts = l.Pts.Select(T).ToList() },
            Circle o => o with { C = T(o.C) },
            Hatch h => h with { Boundary = h.Boundary.Select(T).ToList(), Holes = h.Holes.Select(q => (IReadOnlyList<P2>)q.Select(T).ToList()).ToList() },
            _ => p,
        }).ToList();
    }

    /// <summary>
    /// Vendos etiketat në qendër të elementit të tyre (soleta: qendra e panelit) ose i kthen te vendi i programit. Rreshtat e kuotave nuk
    /// preken. Kthen sa etiketa u vendosën.
    /// </summary>
    public int ToMiddle(IEnumerable<string> notes, IReadOnlyDictionary<string, NoteInfo> info, bool on = true)
    {
        int n = 0;
        foreach (var k in notes.Where(k => info.TryGetValue(k, out var i) && i.Home is not null && i.N is null).ToList()) { Edit(k, e => { e.Mid = on; e.Tie = false; e.Dx = e.Dy = 0; }); n++; }
        return n;
    }

    /// <summary>
    /// Zhvendos disa shënime bashkë: etiketat me <paramref name="v"/>, rreshtat e kuotave vetëm sipas normales së tyre dhe deri te kufiri i
    /// elementit (i matur nga vendi i vetë, pra edhe kur plani ende po vizatohet). Kthen sa lëvizën dhe sa u ndalën te kufiri.
    /// </summary>
    public (int Moved, int Stopped) MoveAll(IEnumerable<string> notes, IReadOnlyDictionary<string, NoteInfo> info, P2 v)
    {
        int m = 0, s = 0;
        foreach (var k in notes.ToList())
        {
            if (DimOf(k) is { } dm) { if (info.TryGetValue(k, out var di) && di.N is { } dn) { dm.Off = Math.Round(dm.Off + v.Dot(dn) * (di.Sc > 0 ? di.Sc : 100), 1); m++; } continue; }
            if (TextOf(k) is { } mine) { var g = v * (info.TryGetValue(k, out var ti) && ti.Sc > 0 ? ti.Sc : 100); mine.At = new P2(Math.Round(mine.At.X + g.X, 1), Math.Round(mine.At.Y + g.Y, 1)); m++; continue; }
            if (!info.TryGetValue(k, out var i) || i.N is not { } n)
            {
                if (i?.Anchor is { } a)
                    Edit(k, x =>
                    {
                        // vendi i sotëm, i matur nga elementi
                        var at = new P2(x.Dx, x.Dy) + (x.Tie ? default : (x.Mid && i.Home is { } h ? h : i.C) - a) + v; (x.Tie, x.Mid, x.Dx, x.Dy) = (true, false, Math.Round(at.X, 2), Math.Round(at.Y, 2));
                    });
                else Move(k, v.X, v.Y);
                m++; continue;
            }
            double now = Items.TryGetValue(k, out var e) && new P2(e.Dx, e.Dy).Len >= 0.05 ? new P2(e.Dx, e.Dy).Dot(n) : i.W, want = now + v.Dot(n), to = i.Limit is { } lim ? lim(want) : want;
            if (Math.Abs(to - want) > 0.05) s++;
            if (Math.Abs(to - now) < 0.05) continue;
            Edit(k, x => { x.Dx = Math.Round(n.X * to, 2); x.Dy = Math.Round(n.Y * to, 2); }); m++;
        }
        return (m, s);
    }

    /// <summary>Zhvendos çdo shënim me sa i takon (<see cref="AlignTools"/>). Rreshti i kuotave lëviz vetëm sipas normales së tij.</summary>
    public (int Moved, int Stopped) MoveEach(IReadOnlyDictionary<string, P2> by, IReadOnlyDictionary<string, NoteInfo> info)
    {
        int m = 0, s = 0; foreach (var g in by.GroupBy(kv => kv.Value)) { var (a, b) = MoveAll(g.Select(kv => kv.Key), info, g.Key); m += a; s += b; } return (m, s);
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
