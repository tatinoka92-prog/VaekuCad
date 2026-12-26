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
    public PlacedDetail? DetailAt(string block)
    {
        if (!block.StartsWith(PlacedDetail.Block, StringComparison.Ordinal)) return null; var d = Get();
        if (d is null && block.StartsWith(PlacedDetail.Block + PlacedDetail.AutoId(""), StringComparison.OrdinalIgnoreCase)) { Settle(); d = Get(); } return d;      // detaj gërmimi që e vuri programi
        PlacedDetail? Get() => Details.FirstOrDefault(x => x.Name.Equals(block, StringComparison.OrdinalIgnoreCase));
    }
    /// <summary>Detajet e fletës së ndërtuar, në radhën e numrave.</summary>
    public List<PlacedDetail> DetailsIn(Sheet s) => DetailSheet.Reading(s.Content.BlockBoxes(), x => x.Value).Select(x => DetailAt(x.Key)).OfType<PlacedDetail>().ToList();

    public DetailPage NewPage(string title = "DETAJE KONSTRUKTIVE", bool dig = false)
    {
        string pre = dig ? DetailPage.Dig : "D"; int n = dig ? 2 : 1; while (Pages.Any(p => p.Id == $"{pre}{n}")) n++; var pg = new DetailPage { Id = $"{pre}{n}", Title = title }; Pages.Add(pg); return pg;
    }
    /// <summary>Heq faqen me detajet e saj; ajo e gërmimit, që del vetë me gropën, vetëm fiket.</summary>
    public bool DropPage(string id)
    {
        if (id == DetailPage.Dig) { Settle(); if (Pages.FirstOrDefault(p => p.Id == id) is not { Off: false } g) return false; g.Off = true; return true; }
        foreach (var d in Details.Where(d => d.Kind == DetailSheet.Kind && d.Sheet == id).ToList()) RemoveDetail(d); return Pages.RemoveAll(p => p.Id == id) > 0;
    }

    /// <summary>Shton një detaj te një faqe K-D (<paramref name="before"/> = para cilit në radhë); null kur kodi nuk njihet.</summary>
    public PlacedDetail? AddDetail(string detail, string page, PlacedDetail? before = null)
    {
        if (EntryOf(detail) is null) return null; var d = New(detail, DetailSheet.Kind, page); int i = before is null ? -1 : Details.IndexOf(before); if (i < 0) Details.Add(d); else Details.Insert(i, d); return d;
    }
    /// <summary>Numri i një detaji të hequr nuk përdoret prapë gjatë punës: Ctrl+Z e gjen të vetin.</summary>
    int lastDetail;
    PlacedDetail New(string detail, string kind, string sheet)
    {
        lastDetail = Math.Max(lastDetail, Details.Select(d => d.Id.Length > 1 && int.TryParse(d.Id[1..], out int n) ? n : 0).DefaultIfEmpty(0).Max()) + 1; return new() { Id = $"d{lastDetail}", Detail = detail, Kind = kind, Sheet = sheet };
    }

    /// <summary>Detaji që s'ka vend te fleta e elementit kalon te fleta e fundit K-D (ose te një e re), ku vendin e gjen programi. Kthen faqen.</summary>
    public DetailPage ToPage(PlacedDetail d)
    {
        var pg = Pages.LastOrDefault(p => !p.IsDig) ?? NewPage(); Details.Remove(d); Details.Add(d); d.Kind = DetailSheet.Kind; d.Sheet = pg.Id; d.Atoms = null; d.X = d.Y = null; d.On = null; d.Kept = null; return pg;
    }

    /// <summary>
    /// Shton një detaj te një fletë e ndërtuar. <paramref name="at"/> = cepi lart-majtas në mm të fletës: detaji rri pikërisht aty dhe të tjerët e fletës
    /// K-D nuk lëvizin; null = programi gjen vend (dhe e rrit fletën K-D kur duhet).
    /// </summary>
    public PlacedDetail? AddDetail(string detail, Sheet s, P2? at)
    {
        if (EntryOf(detail) is null) return null; string kind = SheetPlace.KindOf(s.Code); bool page = s.Page is not null;
        if (page) { string to = at is not null ? Freeze(s) : PageOf(s); var q = AddDetail(detail, to)!; if (at is { } p) Pin(q, s, p); return q; }
        var d = New(detail, kind, s.Key); d.Atoms = Atoms(kind, s); Details.Add(d); if (at is { } t) Pin(d, s, t); return d;
    }
    static string PageOf(Sheet s) => s.Page ?? s.Key;
    static void Pin(PlacedDetail d, Sheet s, P2 top) { var a = s.Format.Area; d.X = Math.Round(top.X - a.MinX, 1); d.Y = Math.Round(a.MaxY - top.Y, 1); d.On = s.Format.Name; }
    /// <summary>Faqja K-D i ka vendet nga programi: detajet e reja hyjnë në radhë dhe formati rritet vetë.</summary>
    public bool AutoPage(Sheet s) => s.Page is not null && !Details.Any(d => d.Kind == DetailSheet.Kind && d.Sheet == PageOf(s) && d.X is not null);

    /// <summary>Vendet e tanishme të fletës K-D bëhen të përhershme (përdoruesi lëvizi një detaj); vazhdimi i faqes bëhet faqe më vete. Kthen faqen.</summary>
    string Freeze(Sheet s)
    {
        string page = PageOf(s); var mine = DetailsIn(s); var pg = Pages.FirstOrDefault(x => x.Id == page);
        if (pg is not null && s.Key != page)
        {
            var n = NewPage(pg.Title, pg.IsDig); n.Format = pg.Format; Pages.Remove(n); Pages.Insert(Pages.IndexOf(pg) + 1, n); page = n.Id; foreach (var d in mine) d.Sheet = page; s.Key = s.Page = page; s.Owners.Clear(); s.Owners.Add(page);
        }
        var b = s.Content.BlockBoxes(); foreach (var d in mine) if (b.TryGetValue(d.Name, out var x)) { Pin(d, s, new P2(x.MinX, x.MaxY)); d.Kept = d.Scale is null ? ShownScale(s, d) : null; } return page;
    }
    /// <summary>Shkalla e shkruar nën titullin e detajit te fleta e ndërtuar.</summary>
    static int? ShownScale(Sheet s, PlacedDetail d) => s.Content.Items.OfType<Text>().FirstOrDefault(t => d.Name.Equals(t.Blk, StringComparison.OrdinalIgnoreCase) && t.S.StartsWith("SH. 1:", StringComparison.Ordinal)) is { } t && int.TryParse(t.S[6..], out int n) ? n : null;
    /// <summary>Faqen e rreshton sërish programi.</summary>
    public bool Unfreeze(string page) { bool any = false; foreach (var d in Details.Where(d => d.Kind == DetailSheet.Kind && d.Sheet == page)) { any |= d.X is not null; d.X = d.Y = null; d.On = null; d.Kept = null; } return any; }

    /// <summary>Zhvendos një detaj të vendosur (fleta e ndërtuar mbetet si është; blloqet i lëviz <see cref="MoveBuilt"/>).</summary>
    void MoveDetail(PlacedDetail d, Sheet s, double dx, double dy) => MoveDetails(s, new Dictionary<string, P2> { [d.Name] = new(dx, dy) });
    /// <summary>
    /// Zhvendos detajet e zgjedhura (blloku → sa mm). Te një fletë K-D detaji i zënë prej tyre nuk mbulohet: programi i gjen vend tjetër. Kthen ata që
    /// lëvizi programi.
    /// </summary>
    public List<PlacedDetail> MoveDetails(Sheet s, IReadOnlyDictionary<string, P2> moves)
    {
        bool page = s.Page is not null; if (page) Freeze(s); var b = s.Content.BlockBoxes(); var me = new List<Box>(); var mine = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in moves) if (DetailAt(k) is { } d && b.TryGetValue(d.Name, out var x)) { Pin(d, s, new P2(x.MinX + v.X, x.MaxY + v.Y)); if (!page) d.Kept = d.Scale is null ? ShownScale(s, d) : null; me.Add(new Box(x.MinX + v.X, x.MinY + v.Y, x.MaxX + v.X, x.MaxY + v.Y)); mine.Add(d.Name); }
        if (!page) return new(); var rest = DetailsIn(s).Where(d => !mine.Contains(d.Name)).ToList(); var hit = rest.Where(d => me.Any(q => q.Overlaps(b[d.Name], -1))).ToList(); if (hit.Count == 0) return hit;
        // së pari vetëm të zënët, te vendet bosh; kur s'nxënë, të gjithë të tjerët rreth detajit të lëvizur; në fund rritet fleta
        if ((Room(hit) ?? Room(rest)) is not { } at) { foreach (var d in hit) { d.X = d.Y = null; d.On = null; } return hit; }
        var res = new List<PlacedDetail>(); foreach (var (d, q) in at) { var x = b[d.Name]; if ((x.Min - q).Len > 0.3) res.Add(d); Pin(d, s, new P2(q.X, q.Y + x.H)); } return res;

        List<(PlacedDetail D, P2 At)>? Room(List<PlacedDetail> l)
        {
            foreach (var by in new Func<Box, double>[] { x => x.H, x => x.W * x.H, x => x.W, x => x.W + x.H })
            {
                var free = new SheetFit.Free(s.Format.Area); foreach (var q in me.Concat(rest.Except(l).Select(d => b[d.Name]))) free.Take(q.Min, q.W, q.H); var at = new List<(PlacedDetail, P2)>();
                foreach (var d in l.OrderByDescending(d => by(b[d.Name]))) { var x = b[d.Name]; if (free.Find(x.W, x.H) is not { } q) break; free.Take(q, x.W, x.H); at.Add((d, q)); } if (at.Count == l.Count) return at;
            }
            return null;
        }
    }

    // ---------------------------------------------------------------------------------------------------------------- detajet e gërmimit

    /// <summary>
    /// Faqja e detajeve të gërmimit me detajet e saj, siç duhet të jetë tani: ato që i duhen mbrojtjes së gropave, bashkë me çfarë ka ndryshuar, shtuar
    /// ose hequr përdoruesi. Null pa gropa, ose kur e ka fikur.
    /// </summary>
    (DetailPage Page, List<PlacedDetail> Details)? DigPage()
    {
        if (Plan is not { Digs.Count: > 0 }) return null; var pg = Pages.FirstOrDefault(p => p.Id == DetailPage.Dig); if (pg?.Off == true) return null; pg ??= new DetailPage { Id = DetailPage.Dig, Title = DetailSheet.DigTitle };
        var want = DetailSheet.DigDetails(this).Where(x => pg.Skip?.Contains(x, StringComparer.OrdinalIgnoreCase) != true).Distinct().ToList(); var l = Details.Where(d => d.Kind == DetailSheet.Kind && d.Sheet == DetailPage.Dig && (!d.Untouched || want.Contains(d.Detail))).ToList();
        // radha e përdoruesit mbetet; ato që mungojnë hyjnë pas atyre që u vijnë para te mbrojtja
        for (int i = 0; i < want.Count; i++)
        {
            string id = PlacedDetail.AutoId(want[i]); if (l.Any(d => d.Id == id) || Details.Any(d => d.Id == id && !(d.Kind == DetailSheet.Kind && d.Sheet == DetailPage.Dig))) continue;      // te vazhdimi, ose te një fletë tjetër ku e çoi përdoruesi
            var before = want.Take(i).Select(PlacedDetail.AutoId).ToHashSet(); int at = l.FindLastIndex(d => before.Contains(d.Id)); l.Insert(at + 1, new() { Id = id, Detail = want[i], Kind = DetailSheet.Kind, Sheet = DetailPage.Dig });
        }
        return (pg, l);
    }
    /// <summary>Faqet e gërmimit: ajo që del vetë dhe vazhdimet e saj.</summary>
    internal List<(DetailPage Page, List<PlacedDetail> Details)> DigPages()
    {
        var res = new List<(DetailPage, List<PlacedDetail>)>(); if (Plan is not { Digs.Count: > 0 }) return res; if (DigPage() is { } g) res.Add(g);
        foreach (var pg in Pages.Where(x => x.IsDig && x.Id != DetailPage.Dig)) res.Add((pg, Details.Where(d => d.Kind == DetailSheet.Kind && d.Sheet == pg.Id).ToList())); return res;
    }
    /// <summary>Detajet e gërmimit, që deri tani i dinte vetëm ndërtuesi i fletës, hyjnë te zgjedhjet: thirret para se t'i ndryshojë përdoruesi.</summary>
    public void Settle()
    {
        if (DigPage() is not { } g) return; if (!Pages.Contains(g.Page)) Pages.Add(g.Page); int i = Details.FindIndex(d => d.Kind == DetailSheet.Kind && d.Sheet == DetailPage.Dig); if (i < 0) i = Details.Count;
        Details.RemoveAll(d => d.Kind == DetailSheet.Kind && d.Sheet == DetailPage.Dig); Details.InsertRange(Math.Min(i, Details.Count), g.Details);
    }
    /// <summary>
    /// Zgjedhjet siç shkruhen te skedari: faqja e gërmimit që është ende ajo e programit nuk shkruhet, se del vetë nga gropa. Përndryshe një detaj i
    /// prekur dhe i kthyer me Ctrl+Z do ta linte projektin "të paruajtur".
    /// </summary>
    public SheetOptions Stored()
    {
        if (Pages.FirstOrDefault(p => p.Id == DetailPage.Dig) is not { Off: false, Format: null, Skip: null or { Count: 0 }, Title: DetailSheet.DigTitle }) return this;
        bool Mine(PlacedDetail d) => d.Kind == DetailSheet.Kind && d.Sheet == DetailPage.Dig; var now = Details.Where(Mine).ToList(); if (now.Any(d => !d.Untouched)) return this;
        var c = Copy(); c.Pages.RemoveAll(p => p.Id == DetailPage.Dig); c.Details.RemoveAll(Mine);
        return c.DigPage() is { } g && !g.Details.Select(d => d.Id).SequenceEqual(DigPage()!.Value.Details.Select(d => d.Id)) ? this : c;      // radha e përdoruesit mbetet
    }
    /// <summary>Detaji hiqet nga fleta; ai që e vuri programi nuk kthehet më vetë.</summary>
    public void RemoveDetail(PlacedDetail d)
    {
        Details.Remove(d); if (d.Id != PlacedDetail.AutoId(d.Detail)) return; if (Pages.FirstOrDefault(p => p.Id == DetailPage.Dig) is not { } g) Pages.Add(g = new DetailPage { Id = DetailPage.Dig, Title = DetailSheet.DigTitle }); (g.Skip ??= new()).Add(d.Detail);
    }

    // ---------------------------------------------------------------------------------------------------------------- te fletët e elementeve

    List<PlacedDetail> Wanted(Sheet s)
    {
        if (Details.Count == 0) return new(); string kind = SheetPlace.KindOf(s.Code); if (s.Page is not null) return new(); List<string>? atoms = null;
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
        foreach (var f0 in figs.OrderBy(f => f.Placed.X is null ? 1 : 0))
        {
            var f = f0;
            P2? q = f.Placed.X is null ? null : DetailSheet.Spot(f, a);
            if (q is { } t && f.Placed.On != s.Format.Name && full.Any(b => b.Overlaps(new Box(t.X, t.Y, t.X + f.W, t.Y + f.H), -0.5))) q = room.Find(f.W, f.H) ?? q;
            q ??= room.Find(f.W, f.H);
            // fleta është plot: detaji pa shkallë të caktuar zbret vetë deri sa nxë (1:20 → 1:25), jo më shumë se përgjysma
            if (q is null && f.Placed.Scale is null && !f.Entry.Own) foreach (int sc in f.Entry.Scales.Where(x => x > f0.Entry.Scale && x <= f0.Entry.Scale * 2.01)) if (DetailSheet.Figure(f0.Placed, this, src, r, near, sc) is { } t2 && room.Find(t2.W, t2.H) is { } q2) { f = t2; q = q2; break; }
            if (q is null) { lost.Add(f.Title); q = new P2(a.MinX, Math.Min(a.MinY, a.MaxY - f.H)); }
            at.Add((f, q.Value)); Take(new Box(q.Value.X, q.Value.Y, q.Value.X + f.W, q.Value.Y + f.H));
        }
        DetailSheet.Put(s, at); WarnDetails(s, at.Select(x => x.F.Placed)); foreach (var x in lost) s.Warnings.Add($"Detaji '{x}' nuk ka vend në këtë fletë: zvogëlo shkallën, ose zhvendose te një fletë K-D.");
    }
    /// <summary>Çfarë zënë pjesët pa blloqe (planet K-SP, K-GR): grupet e vizatimeve që nuk preken, secili si drejtkëndësh.</summary>
    internal static List<Box> Clusters(IEnumerable<Prim> items, Box a)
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
    internal void WarnDetails(Sheet s, IEnumerable<PlacedDetail> l)
    {
        if (s.Page is null) { Warned(s, l); return; } s.Warnings.RemoveAll(w => w.StartsWith("Detajet ", StringComparison.Ordinal)); var b = s.Content.BlockBoxes(); var o = DetailSheet.Reading(b, x => x.Value).Select(x => l.FirstOrDefault(d => d.Name.Equals(x.Key, StringComparison.OrdinalIgnoreCase))).OfType<PlacedDetail>().ToList();
        for (int i = 0; i < o.Count; i++) for (int j = i + 1; j < o.Count; j++) if (b[o[i].Name].Overlaps(b[o[j].Name], -1)) s.Warnings.Add($"Detajet {i + 1} dhe {j + 1} mbivendosen: lëviz njërin, ose kliko \"Rreshtoji vetë\".");
    }
    void Warned(Sheet s, IEnumerable<PlacedDetail> l) => Warn(s, (MovesFor(s.EditKey)?.Keys ?? Enumerable.Empty<string>()).Concat(l.Where(d => d.X is not null).Select(d => d.Name)).ToList());

    // ---------------------------------------------------------------------------------------------------------------- Ctrl+Z

    /// <summary>Gjendja e detajeve të një lloji fletësh (te K-D bashkë me faqet), për Ctrl+Z.</summary>
    public Edits SnapshotDetails(string kind, IReadOnlyList<string>? mine = null) => new("", null, null) { Kind = kind, Mine = mine, Placed = Details.Where(d => InScope(d, kind, mine)).Select(d => d.Copy()).ToList(), PagesWere = kind == DetailSheet.Kind ? Pages.Select(p => p.Copy()).ToList() : null };
    /// <summary>Te fletët e elementeve Ctrl+Z i kthen vetëm detajet e fletës së hapur; faqet K-D janë një e tërë.</summary>
    static IReadOnlyList<string>? DetailScope(Sheet s) => s.Page is not null ? null : Atoms(SheetPlace.KindOf(s.Code), s).Append(s.Key).ToList();
    /// <summary>Detajet e një faqeje janë të llojit K-D, edhe kur fleta e saj mban kodin K-GR.</summary>
    static string DetailKindOf(Sheet s) => s.Page is not null ? DetailSheet.Kind : SheetPlace.KindOf(s.Code);
    static bool InScope(PlacedDetail d, string kind, IReadOnlyList<string>? mine) => d.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase) && (mine is null || mine.Contains(d.Sheet, StringComparer.OrdinalIgnoreCase) || d.Atoms is { Count: > 0 } a && mine.Contains(a[0], StringComparer.OrdinalIgnoreCase));
    void RestoreDetails(Edits e)
    {
        // detajet që ndërkohë kaluan te një fletë K-D kthehen, dhe faqja e hapur vetëm për to hiqet
        var ids = e.Placed!.Select(d => d.Id).ToHashSet(); var gone = Details.Where(d => ids.Contains(d.Id) && d.Kind != e.Kind).ToList(); Details.RemoveAll(gone.Contains); foreach (var g in gone.Where(g => g.Kind == DetailSheet.Kind && Details.All(d => d.Sheet != g.Sheet || d.Kind != DetailSheet.Kind))) Pages.RemoveAll(p => p.Id == g.Sheet);
        Details.RemoveAll(d => InScope(d, e.Kind, e.Mine)); Details.AddRange(e.Placed!.Select(d => d.Copy())); if (e.PagesWere is { } pg) { Pages.Clear(); Pages.AddRange(pg.Select(p => p.Copy())); }
    }
}
