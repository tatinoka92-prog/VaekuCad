using System.Text.Json.Serialization;
using Vk.Core.Details;
using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>Detajet e bibliotekës te fletët: faqet K-D, detajet e vendosura dhe ato që ka ruajtur përdoruesi.</summary>
public sealed partial class SheetOptions
{
    public List<PlacedDetail> Details { get; set; } = new();
    public List<DetailPage> Pages { get; set; } = new();
    /// <summary>Detajet e ruajtura nga përdoruesi që përdoren te ky projekt: udhëtojnë me të.</summary>
    public Dictionary<string, OwnDetail> Own { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public DetailEntry? EntryOf(string id) => DetailCatalog.Find(id) ?? Own.GetValueOrDefault(id)?.Entry;
    /// <summary>Detaji i një blloku ("detaj d3"); null për blloqet e tjera të fletës.</summary>
    public PlacedDetail? DetailAt(string block) => block.StartsWith(PlacedDetail.Block, StringComparison.Ordinal) ? Details.FirstOrDefault(d => d.Name.Equals(block, StringComparison.OrdinalIgnoreCase)) : null;
    /// <summary>Detajet e fletës së ndërtuar, në radhën e numrave.</summary>
    public List<PlacedDetail> DetailsIn(Sheet s) => DetailSheet.Reading(s.Content.BlockBoxes(), x => x.Value).Select(x => DetailAt(x.Key)).OfType<PlacedDetail>().ToList();

    public DetailPage NewPage(string title = "DETAJE KONSTRUKTIVE")
    {
        int n = 1; while (Pages.Any(p => p.Id == $"D{n}")) n++; var pg = new DetailPage { Id = $"D{n}", Title = title }; Pages.Add(pg); return pg;
    }
    public bool DropPage(string id) { bool any = Pages.RemoveAll(p => p.Id == id) > 0; Details.RemoveAll(d => d.Kind == DetailSheet.Kind && d.Sheet == id); return any; }

    /// <summary>Shton një detaj te një faqe K-D (<paramref name="before"/> = para cilit në radhë); null kur kodi nuk njihet.</summary>
    public PlacedDetail? AddDetail(string detail, string page, PlacedDetail? before = null)
    {
        if (EntryOf(detail) is null) return null; var d = New(detail, DetailSheet.Kind, page); int i = before is null ? -1 : Details.IndexOf(before); if (i < 0) Details.Add(d); else Details.Insert(i, d); return d;
    }
    PlacedDetail New(string detail, string kind, string sheet) { int n = 1; while (Details.Any(d => d.Id == $"d{n}")) n++; return new() { Id = $"d{n}", Detail = detail, Kind = kind, Sheet = sheet }; }

    /// <summary>
    /// Shton një detaj te një fletë e ndërtuar. <paramref name="at"/> = cepi lart-majtas në mm të fletës; null = programi gjen vend. Te një fletë K-D
    /// që e rreshton vetë programi, detaji hyn në radhë aty ku u lëshua dhe të tjerët zhvendosen.
    /// </summary>
    public PlacedDetail? AddDetail(string detail, Sheet s, P2? at, bool exact = false)
    {
        if (EntryOf(detail) is null) return null; string kind = SheetPlace.KindOf(s.Code);
        if (kind == DetailSheet.Kind)
        {
            string page = PageOf(s); bool auto = AutoPage(s);
            if (at is not { } p) return AddDetail(detail, page);
            if (auto && !exact) return AddDetail(detail, page, DetailSheet.Reading(s.Content.BlockBoxes(), x => x.Value).Where(x => x.Value.MinY < p.Y && (x.Value.MaxY < p.Y - 15 || x.Value.Center.X > p.X)).Select(x => DetailAt(x.Key)).FirstOrDefault(x => x is not null));
            if (auto) page = Freeze(s);
            var q = AddDetail(detail, page)!; Pin(q, s, p); return q;
        }
        var d = New(detail, kind, s.Key); d.Atoms = Atoms(kind, s); Details.Add(d); if (at is { } t) Pin(d, s, t); return d;
    }
    static string PageOf(Sheet s) => s.Owners.Count > 0 ? s.Owners[0] : s.Key;
    static void Pin(PlacedDetail d, Sheet s, P2 top) { var a = s.Format.Area; d.X = Math.Round(top.X - a.MinX, 1); d.Y = Math.Round(a.MaxY - top.Y, 1); d.On = s.Format.Name; }
    /// <summary>Faqja K-D i ka vendet nga programi: detajet e reja hyjnë në radhë dhe formati rritet vetë.</summary>
    public bool AutoPage(Sheet s) => SheetPlace.KindOf(s.Code) == DetailSheet.Kind && !Details.Any(d => d.Kind == DetailSheet.Kind && d.Sheet == PageOf(s) && d.X is not null);

    /// <summary>Vendet e tanishme të fletës K-D bëhen të përhershme (përdoruesi lëvizi një detaj); vazhdimi i faqes bëhet faqe më vete. Kthen faqen.</summary>
    string Freeze(Sheet s)
    {
        string page = PageOf(s); var mine = DetailsIn(s); var pg = Pages.FirstOrDefault(x => x.Id == page);
        if (pg is not null && s.Key != page)
        {
            var n = NewPage(pg.Title); n.Format = pg.Format; Pages.Remove(n); Pages.Insert(Pages.IndexOf(pg) + 1, n); page = n.Id; foreach (var d in mine) d.Sheet = page; s.Key = page; s.Owners.Clear(); s.Owners.Add(page);
        }
        var b = s.Content.BlockBoxes(); foreach (var d in mine) if (b.TryGetValue(d.Name, out var x)) Pin(d, s, new P2(x.MinX, x.MaxY)); return page;
    }
    /// <summary>Faqen e rreshton sërish programi.</summary>
    public bool Unfreeze(string page) { bool any = false; foreach (var d in Details.Where(d => d.Kind == DetailSheet.Kind && d.Sheet == page && d.X is not null)) { d.X = d.Y = null; d.On = null; any = true; } return any; }

    /// <summary>Zhvendos një detaj të vendosur (fleta e ndërtuar mbetet si është; blloqet i lëviz <see cref="MoveBuilt"/>).</summary>
    void MoveDetail(PlacedDetail d, Sheet s, double dx, double dy)
    {
        if (AutoPage(s)) Freeze(s); var b = s.Content.BlockBoxes(); if (b.TryGetValue(d.Name, out var x)) Pin(d, s, new P2(x.MinX + dx, x.MaxY + dy));
    }

    // ---------------------------------------------------------------------------------------------------------------- te fletët e elementeve

    List<PlacedDetail> Wanted(Sheet s)
    {
        if (Details.Count == 0) return new(); string kind = SheetPlace.KindOf(s.Code); if (kind == DetailSheet.Kind) return new(); List<string>? atoms = null;
        bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
        bool Mine(PlacedDetail d)
        {
            if (Same(d.Sheet, s.Key)) return true; if (d.Atoms is not { Count: > 0 } a || Piece(s.Key)) return false; atoms ??= Atoms(kind, s);
            // fletët janë bashkuar ose ndarë ndryshe: detaji shkon me elementin e parë të tij, jo me kopjen e tij te një fletë tjetër
            return atoms.Contains(a[0], StringComparer.OrdinalIgnoreCase) && !(Same(atoms[0], a[0]) is false && GroupsOf(kind).Any(g => g.IsCopy(a[0]) && g.Has(atoms[0])));
        }
        return Details.Where(d => Same(d.Kind, kind) && Mine(d)).ToList();
        static bool Piece(string key) => key.EndsWith(')') && key.LastIndexOf(" (", StringComparison.Ordinal) is > 0 and var i && int.TryParse(key[(i + 2)..^1], out _);
    }

    /// <summary>Zbaton zhvendosjet me dorë dhe vë detajet e bibliotekës që i përkasin fletës.</summary>
    public void Apply(Sheet s, VkProject p, Urim r) { Apply(s); PutDetails(s, p, r); }

    /// <summary>Kur një element del në disa fletë ("Optimizo"), detaji i tij rri vetëm te njëra: ajo ku u vendos, ose e para e elementit.</summary>
    internal void PutDetails(IReadOnlyList<Sheet> l, VkProject p, Urim r)
    {
        if (Details.Count == 0) return; var want = l.Select(Wanted).ToList(); var at = new Dictionary<PlacedDetail, int>();
        for (int pass = 0; pass < 2; pass++) for (int i = 0; i < l.Count; i++) foreach (var d in want[i]) if (pass == 1 || d.Sheet.Equals(l[i].Key, StringComparison.OrdinalIgnoreCase)) at.TryAdd(d, i);
        for (int i = 0; i < l.Count; i++) PutDetails(l[i], p, r, want[i].Where(d => at[d] == i).ToList());
    }
    internal void PutDetails(Sheet s, VkProject p, Urim r, List<PlacedDetail>? mine = null)
    {
        mine ??= Wanted(s); if (mine.Count == 0) return; r = r.For(p.Info); var src = DetailSources.For(p, r, this); var near = s.Owners.Concat(Atoms(SheetPlace.KindOf(s.Code), s)).ToList();
        var figs = mine.Select(d => DetailSheet.Figure(d, this, src, r, near)).OfType<DetailFigure>().ToList(); var a = s.Format.Area; var room = new SheetFit.Free(a); var full = new List<Box>();
        void Take(Box b) { room.Take(b.Min, b.W, b.H); full.Add(b); }
        foreach (var b in s.Content.BlockBoxes().Values) Take(b); foreach (var b in Clusters(s.Content.Items.Where(i => i.Blk is null), a)) Take(b);
        var at = new List<(DetailFigure F, P2 At)>(); var lost = new List<string>();
        foreach (var f in figs.OrderBy(f => f.Placed.X is null ? 1 : 0))
        {
            P2? q = f.Placed.X is null ? null : DetailSheet.Spot(f, a);
            if (q is { } t && f.Placed.On != s.Format.Name && full.Any(b => b.Overlaps(new Box(t.X, t.Y, t.X + f.W, t.Y + f.H), -0.5))) q = room.Find(f.W, f.H) ?? q;
            q ??= room.Find(f.W, f.H); if (q is null) { lost.Add(f.Title); q = new P2(a.MinX, Math.Min(a.MinY, a.MaxY - f.H)); }
            at.Add((f, q.Value)); Take(new Box(q.Value.X, q.Value.Y, q.Value.X + f.W, q.Value.Y + f.H));
        }
        DetailSheet.Put(s, at); WarnDetails(s, at.Select(x => x.F.Placed)); foreach (var x in lost) s.Warnings.Add($"Detaji '{x}' nuk ka vend në këtë fletë: zvogëlo shkallën, ose vendose te një fletë K-D.");
    }
    /// <summary>Çfarë zënë pjesët pa blloqe (planet K-SP, K-GR): grupet e vizatimeve që nuk preken, secili si drejtkëndësh.</summary>
    static List<Box> Clusters(IEnumerable<Prim> items, Box a)
    {
        const double C = 6; int nx = (int)Math.Ceiling(a.W / C) + 2, ny = (int)Math.Ceiling(a.H / C) + 2; var on = new bool[nx, ny]; bool any = false; int X(double x) => Math.Clamp((int)Math.Floor((x - a.MinX) / C) + 1, 0, nx - 1); int Y(double y) => Math.Clamp((int)Math.Floor((y - a.MinY) / C) + 1, 0, ny - 1);
        foreach (var i in items)
        {
            var b = Box.Empty; i.Extend(ref b); if (b.IsEmpty) continue; any = true;
            for (int x = X(b.MinX); x <= X(b.MaxX); x++) for (int y = Y(b.MinY); y <= Y(b.MaxY); y++) on[x, y] = true;
        }
        var res = new List<Box>(); if (!any) return res; var q = new Stack<(int X, int Y)>();
        for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++)
        {
            if (!on[i, j]) continue; int x0 = i, x1 = i, y0 = j, y1 = j; on[i, j] = false; q.Push((i, j));
            while (q.Count > 0)
            {
                var (x, y) = q.Pop(); (x0, x1, y0, y1) = (Math.Min(x0, x), Math.Max(x1, x), Math.Min(y0, y), Math.Max(y1, y));
                for (int u = Math.Max(0, x - 2); u <= Math.Min(nx - 1, x + 2); u++) for (int v = Math.Max(0, y - 2); v <= Math.Min(ny - 1, y + 2); v++) if (on[u, v]) { on[u, v] = false; q.Push((u, v)); }
            }
            res.Add(new Box(a.MinX + (x0 - 1) * C, a.MinY + (y0 - 1) * C, a.MinX + x1 * C, a.MinY + y1 * C));
        }
        return res;
    }
    internal void WarnDetails(Sheet s, IEnumerable<PlacedDetail> l) => Warn(s, (MovesFor(s.EditKey)?.Keys ?? Enumerable.Empty<string>()).Concat(l.Where(d => d.X is not null).Select(d => d.Name)).ToList());

    // ---------------------------------------------------------------------------------------------------------------- Ctrl+Z

    /// <summary>Gjendja e detajeve të një lloji fletësh (te K-D bashkë me faqet), për Ctrl+Z.</summary>
    public Edits SnapshotDetails(string kind) => new("", null, null) { Kind = kind, Placed = Details.Where(d => d.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase)).Select(d => d.Copy()).ToList(), PagesWere = kind == DetailSheet.Kind ? Pages.Select(p => p.Copy()).ToList() : null };
    void RestoreDetails(Edits e)
    {
        Details.RemoveAll(d => d.Kind.Equals(e.Kind, StringComparison.OrdinalIgnoreCase)); Details.AddRange(e.Placed!.Select(d => d.Copy())); if (e.PagesWere is { } pg) { Pages.Clear(); Pages.AddRange(pg.Select(p => p.Copy())); }
    }
}
