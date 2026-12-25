using System.Text.RegularExpressions;
using Vk.Core.Analysis;

namespace Vk.Core.Edit;

/// <summary>Një rresht i tabelës së kateve.</summary>
public sealed class LevelRow
{
    public string Key { get; init; } = "";
    public string Name { get; set; } = "";
    /// <summary>Kuota (mm).</summary>
    public double Elev { get; set; }
    public string Tower { get; set; } = "";
    /// <summary>Kat i ri: çelësi i katit që i jep strukturën; null = bosh.</summary>
    public string? Like { get; set; }
    /// <summary>Kati tip që përsërit (çelësi); "" = më vete.</summary>
    public string Tip { get; set; } = "";
    /// <summary>Kati si është në model; null = kat i ri.</summary>
    public Level? Was { get; init; }
    public bool New => Was is null;
}

/// <summary>
/// Tabela e kateve (moduli "Katet"): numri, lartësitë dhe emrat ndryshohen këtu dhe kalojnë te modeli me një veprim të vetëm
/// (<see cref="ToOp"/>). Kuota ±0.00 nuk lëviz: katet mbi tokë ngrihen ose ulen sipër saj, nëntokat poshtë saj.
/// </summary>
public sealed class LevelTable
{
    /// <summary>Nga poshtë lart.</summary>
    public List<LevelRow> Rows { get; private set; } = new();
    readonly HashSet<string> _used = new();
    readonly List<Level> _was;

    LevelTable(List<Level> was) => _was = was;

    public static LevelTable Of(VkProject p, PlanFile? file = null)
    {
        // kullat tip ndjekin origjinalin: katet e tyre nuk ndryshohen më vete
        var typed = (p.Towers ?? new()).Where(x => x.Like.Length > 0).Select(x => x.Name).ToHashSet();
        var t = new LevelTable(p.Levels.Where(l => !typed.Contains(l.Tower)).OrderBy(l => l.Elev).ToList());
        foreach (var l in t._was) t.Rows.Add(new LevelRow { Key = l.Id, Name = l.Name, Elev = l.Elev, Tower = l.Tower, Tip = l.Tip, Was = l });
        t._used.UnionWith(p.Levels.Select(l => l.Id));
        if (file is not null) t._used.UnionWith(file.Ops.Where(o => o.Levels is not null).SelectMany(o => o.Levels!).Select(e => e.Key));
        return t;
    }
    public static LevelTable Of(PlanSession s) => Of(s.Live, s.File);
    /// <summary>Tabela si ishte para ndryshimeve.</summary>
    public LevelTable Before => _before ??= Of(new VkProject { Levels = _was.ToList() });
    LevelTable? _before;

    string NewKey() { for (int i = 1; ; i++) if (_used.Add($"k{i}")) return $"k{i}"; }

    // ------------------------------------------------------------------------------------------------ leximi

    /// <summary>Katet në të njëjtin zinxhir me këtë: të përbashkëtat dhe ato të kullës së tij.</summary>
    IEnumerable<LevelRow> Chain(LevelRow r) => Rows.Where(x => x.Tower.Length == 0 || r.Tower.Length == 0 || x.Tower == r.Tower);
    public LevelRow? Next(LevelRow r) => Chain(r).Where(x => x.Elev > r.Elev).OrderBy(x => x.Elev).FirstOrDefault();
    public LevelRow? Prev(LevelRow r) => Chain(r).Where(x => x.Elev < r.Elev).OrderByDescending(x => x.Elev).FirstOrDefault();
    /// <summary>Lartësia e katit: nga kuota e tij deri te kati tjetër sipër; null = i fundit.</summary>
    public double? Height(LevelRow r) => Next(r) is { } n ? n.Elev - r.Elev : null;
    /// <summary>Lartësia që merr një kat i ri mbi këtë: e tij, ose te kati i fundit ajo e katit poshtë.</summary>
    public double Typical(LevelRow r) => Height(r) ?? (Prev(r) is { } p ? r.Elev - p.Elev : 3000);

    /// <summary>Lidh katin me katin tip (null = më vete): çka vizatohet te njëri del edhe te tjetri. Ata që përsërisnin këtë kat kalojnë te tipi i ri.</summary>
    public void SetTip(LevelRow r, LevelRow? to)
    {
        string old = r.Tip; r.Tip = "";
        if (to is null || to == r) return; string root = to.Tip.Length > 0 && to.Tip != r.Key ? to.Tip : to.Key; if (Rows.FirstOrDefault(x => x.Key == root) is { } h) h.Tip = "";
        foreach (var x in Rows.Where(x => x.Tip == r.Key)) x.Tip = x.Key == root ? "" : root; r.Tip = root;
    }
    /// <summary>Kati tip të cilin e përsëritin të tjerë.</summary>
    public bool IsTip(LevelRow r) => Rows.Any(x => x.Tip == r.Key);

    /// <summary>Përdhesa: kati me kuotën më afër ±0.00.</summary>
    public LevelRow? Ground => Rows.Where(r => r.Tower.Length == 0 || Rows.All(x => x.Tower.Length > 0)).OrderBy(r => Math.Abs(r.Elev)).FirstOrDefault();
    bool Under(LevelRow r) => Ground is { } g && r.Elev < g.Elev;
    /// <summary>Sa kate ka nën përdhesë (nëntoka).</summary>
    public int Below => Rows.Count(Under);
    /// <summary>Sa kate ka mbi përdhesë; te kullat ato të kullës që shihet (<see cref="Tower"/>).</summary>
    public int Above => Shown.Count(r => Ground is { } g && r.Elev > g.Elev);

    /// <summary>Kulla që shihet dhe numërohet në tabelë; "" = të gjitha.</summary>
    public string Tower { get; set; } = "";
    /// <summary>Kullat që kanë kate të vetat (kullat tip nuk janë këtu: ndjekin origjinalin).</summary>
    public List<string> Towers => _was.Select(l => l.Tower).Concat(Rows.Select(r => r.Tower)).Where(t => t.Length > 0).Distinct().OrderBy(t => t, StringComparer.CurrentCultureIgnoreCase).ToList();
    /// <summary>Rreshtat e kullës që shihet: katet e përbashkëta dhe të vetat.</summary>
    public List<LevelRow> Shown => Tower.Length == 0 ? Rows : Rows.Where(r => r.Tower.Length == 0 || r.Tower == Tower).ToList();

    static readonly Regex Roof = new(@"TARR|ÇATI|KULM|MBULES|KAFAZ|ASHENS|DHOM|ROOF", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    /// <summary>Tarraca, çatia dhe dhoma e ashensorit: katet e reja futen poshtë tyre.</summary>
    public static bool IsRoof(string name) => Roof.IsMatch(name);

    // ------------------------------------------------------------------------------------------------ ndryshimet

    void Shift(Func<LevelRow, bool> which, double d) { foreach (var r in Rows.Where(which).ToList()) r.Elev += d; Sort(); }
    void Sort() => Rows = Rows.OrderBy(r => r.Elev).ToList();
    bool Same(LevelRow a, LevelRow b) => a.Tower.Length == 0 || b.Tower.Length == 0 || a.Tower == b.Tower;

    /// <summary>Lartësia e re e katit: mbi tokë ngrihen katet sipër, nën tokë zbret ky dhe ata poshtë.</summary>
    public void SetHeight(LevelRow r, double h)
    {
        if (Next(r) is not { } n) return;
        double d = h - (n.Elev - r.Elev); if (Math.Abs(d) < 0.01) return;
        if (Under(r)) { double z = r.Elev; Shift(x => x.Elev <= z && Same(x, r), -d); }
        else { double z = r.Elev; Shift(x => x.Elev > z && Same(x, r), d); }
    }

    /// <summary>Kuota e re vetëm e këtij kati: të tjerët nuk lëvizin.</summary>
    public void SetElev(LevelRow r, double z) { r.Elev = z; Sort(); }

    /// <summary>Kat i ri mbi këtë, me të njëjtën strukturë dhe lartësi; katet sipër ngrihen.</summary>
    public LevelRow AddAbove(LevelRow r, double? height = null, string? name = null, bool empty = false)
    {
        if (Under(r)) return AddBelow(Next(r)!, height, name, empty);
        double h = height ?? Typical(r), z = r.Elev; var last = Next(r) is null;
        Shift(x => x.Elev > z && Same(x, r), h);
        // sipër katit të fundit lartësia matet nga ai; në mes kati i ri qëndron aty ku ishte kati tjetër
        double at = last ? z + h : z + (Height(r)!.Value - h);
        return Put(at, r, name, empty);
    }

    /// <summary>Kat i ri nën këtë (nëntokë): përdhesa mbetet në kuotën e saj, katet poshtë zbresin.</summary>
    public LevelRow AddBelow(LevelRow r, double? height = null, string? name = null, bool empty = false)
    {
        if (!Under(r) && r != Ground && Prev(r) is { } p) return AddAbove(p, height, name, empty);
        double z = r.Elev; var low = Prev(r); double h = height ?? (low is not null ? z - low.Elev : Typical(r));
        if (low is null)
        {
            // niveli më i ulët mban themelin: ai zbret, kati i ri zë vendin e tij
            r.Elev = z - h; var nx = Rows.Where(x => x != r && Same(x, r)).OrderBy(x => x.Elev).FirstOrDefault();
            var n = Put(z, nx ?? r, name ?? r.Name, empty, false); r.Name = Basement(r); Depths(); return n;
        }
        Shift(x => x.Elev < z && Same(x, r), -h);
        var b = Put(z - h, r, name, empty); if (name is null) Depths();
        return b;
    }

    LevelRow Put(double z, LevelRow like, string? name, bool empty, bool free = true)
    {
        // struktura vjen nga kati i modelit; kati i ri mbi një kat të ri e merr nga i njëjti
        var n = new LevelRow { Key = NewKey(), Elev = z, Tower = like.Tower, Like = empty ? null : like.New ? like.Like : like.Key };
        // kati i ri pranë një kati tip është edhe ai i tillë
        n.Tip = empty ? "" : like.Tip.Length > 0 ? like.Tip : Rows.Any(x => x.Tip == like.Key) ? like.Key : "";
        n.Name = name is not null ? free ? Free(name, n) : name : Suggest(n, like); Rows.Add(n); Sort(); return n;
    }

    /// <summary>Fshin katin dhe afron të tjerët: mbi tokë ulen katet sipër, nën tokë ngrihen ata poshtë. Themeli mbetet te niveli më i ulët.</summary>
    public string? Remove(LevelRow r, bool close = true)
    {
        if (Rows.Count(x => Same(x, r)) <= 1) return "projekti duhet të ketë të paktën një kat";
        var low = Prev(r);
        if (low is null)
        {
            var up = Next(r)!; r.Name = up.Name;
            if (close) r.Elev = up.Elev;
            Rows.Remove(up); Sort(); return null;
        }
        bool under = Under(r); double z = r.Elev, h = under ? z - low.Elev : Height(r) ?? 0;
        Rows.Remove(r);
        if (close && h > 0) { if (under) Shift(x => x.Elev < z && Same(x, r), h); else Shift(x => x.Elev > z && Same(x, r), -h); }
        return null;
    }

    /// <summary>Numri i kateve mbi përdhesë dhe i nëntokave: shtohen ose hiqen katet tip (tarraca mbetet sipër, themeli poshtë).</summary>
    public void SetCount(int above, int below, double? height = null, string? tower = null)
    {
        tower ??= Tower;
        above = Math.Clamp(above, 0, 200); below = Math.Clamp(below, 0, 20);
        bool Mine(LevelRow r) => tower.Length == 0 || r.Tower == tower || r.Tower.Length == 0;
        List<LevelRow> Up() => Ground is { } g ? Rows.Where(r => r.Elev > g.Elev && Mine(r)).ToList() : new();
        for (int guard = 0; guard < 220 && Up() is var up && up.Count != above; guard++)
        {
            var top = up.LastOrDefault(r => !IsRoof(r.Name));
            if (up.Count < above) AddAbove(top ?? (up.Count > 0 && Prev(up[0]) is { } p ? p : Ground!), height);
            else if (Remove(top ?? up[^1]) is not null) break;
        }
        while (Below < below) { if (Below == 0) AddBelow(Ground!, height); else AddBelow(Next(Rows[0])!, height); }
        while (Below > below) if (Remove(Rows[0]) is not null) break;
    }

    // ------------------------------------------------------------------------------------------------ emrat

    static string BasementName(int n, string word = "KATI") => $"{word} -{n}";

    /// <summary>Numri i parë i lirë i nëntokave, me fjalën që përdor projekti: KATI -3, NËNTOKA -3.</summary>
    string Basement(LevelRow me)
    {
        string word = Rows.Select(r => Regex.Match(r.Name, @"^(.*\S)\s+-\d+$")).FirstOrDefault(m => m.Success)?.Groups[1].Value ?? "KATI";
        for (int i = 1; ; i++) if (Rows.All(x => x == me || !x.Name.Trim().Equals(BasementName(i, word), StringComparison.OrdinalIgnoreCase))) return BasementName(i, word);
    }

    /// <summary>Nëntokat me numër rinumërohen sipas thellësisë: −1 nën përdhesë, pastaj −2 …; emrat e tjerë nuk preken.</summary>
    void Depths()
    {
        int i = 0;
        foreach (var r in Rows.Where(Under).OrderByDescending(r => r.Elev))
            if (Regex.Match(r.Name, @"^(.*\S)\s+-\d+$") is { Success: true } m) r.Name = BasementName(++i, m.Groups[1].Value);
    }

    /// <summary>Emri i një kati të ri pas "KATI 4": KATI 5, ose i pari i lirë sipër tij; te emrat pa numër "KAT I RI".</summary>
    string Suggest(LevelRow n, LevelRow like)
    {
        if (Ground is { } g && n.Elev < g.Elev) return Basement(n);
        var m = Regex.Match(like.Name, @"^(.*\S)\s+(\d+)$"); if (!m.Success) return Free(like == Ground ? "KATI 1" : "KAT I RI", n);
        for (int i = int.Parse(m.Groups[2].Value) + 1; ; i++) if (Rows.All(x => !x.Name.Trim().Equals($"{m.Groups[1].Value} {i}", StringComparison.OrdinalIgnoreCase))) return $"{m.Groups[1].Value} {i}";
    }

    string Free(string name, LevelRow me)
    {
        bool Taken(string s) => Rows.Any(x => x != me && x.Name.Trim().Equals(s.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!Taken(name)) return name;
        for (int i = 2; ; i++) if (!Taken($"{name} ({i})")) return $"{name} ({i})";
    }

    /// <summary>
    /// Emrat me radhë: KATI -2, KATI -1, PERDHE, KATI 1 …, TARRACA. Tarraca dhe dhoma e ashensorit e mbajnë emrin; te kullat emri i kullës
    /// del para (KULLA A · KATI 1) që çdo kat të ketë emrin e vet.
    /// </summary>
    public void AutoName(string word = "KATI", string ground = "PERDHE", string under = "KATI", bool roof = true)
    {
        foreach (var (r, n) in Auto(word, ground, under, roof)) r.Name = n;
    }

    /// <summary>
    /// Fjala e nëntokave ("KATI" ose "NËNTOKA") kur emrat janë tashmë me radhë; null = emra të vetët (MEZANIN, KATI I NDËRMJETËM), që
    /// nuk preken vetvetiu kur shtohet ose fshihet një kat.
    /// </summary>
    public string? Pattern() => new[] { "KATI", "NËNTOKA" }.FirstOrDefault(u => Auto("KATI", "PERDHE", u, true).All(x => x.Key.Name.Trim().Equals(x.Value, StringComparison.OrdinalIgnoreCase)));

    Dictionary<LevelRow, string> Auto(string word, string ground, string under, bool roof)
    {
        var res = new Dictionary<LevelRow, string>(); if (Ground is not { } g) return res;
        foreach (var t in Rows.Select(r => r.Tower).Distinct().ToList())
        {
            string pre = t.Length > 0 ? t + " · " : ""; var l = Rows.Where(r => r.Tower == t).ToList();
            int i = t.Length > 0 ? Rows.Count(r => r.Tower.Length == 0 && r.Elev > g.Elev) : 0, b = 0;
            foreach (var r in l.Where(r => r == g)) res[r] = pre + ground;
            foreach (var r in l.Where(r => r != g && r.Elev > g.Elev)) if (!(roof && IsRoof(r.Name))) res[r] = pre + $"{word} {++i}";
            foreach (var r in l.Where(r => r.Elev < g.Elev).OrderByDescending(r => r.Elev)) res[r] = pre + BasementName(++b, under);
        }
        return res;
    }

    // ------------------------------------------------------------------------------------------------ kalimi te modeli

    /// <summary>Pse tabela nuk pranohet; null = në rregull.</summary>
    public string? Error => PlanLevels.Refuse(Rows.Select(Lv).ToList(), Rows.Where(r => r.Was is not null).Select(r => (r.Was!, Lv(r))).ToList());
    static Level Lv(LevelRow r) => new() { Name = r.Name, Elev = r.Elev, Tower = r.Tower, Key = r.Key };

    public List<LevelEdit> Edits()
    {
        var l = new List<LevelEdit>();
        foreach (var r in Rows)
        {
            if (r.Was is not { } w) { l.Add(new LevelEdit { Key = r.Key, New = true, Name = r.Name.Trim(), Elev = Math.Round(r.Elev, 1), Like = r.Like, Tower = r.Tower.Length > 0 ? r.Tower : null, Tip = r.Tip.Length > 0 ? r.Tip : null }); continue; }
            var e = new LevelEdit { Key = r.Key };
            if (r.Name.Trim() != w.Name) e.Name = r.Name.Trim();
            if (Math.Abs(r.Elev - w.Elev) > 0.5) e.Elev = Math.Round(r.Elev, 1);
            if (r.Tower != w.Tower) e.Tower = r.Tower;
            if (r.Tip != w.Tip) e.Tip = r.Tip;
            if (e.Name is not null || e.Elev is not null || e.Tower is not null || e.Tip is not null) l.Add(e);
        }
        l.AddRange(_was.Where(w => Rows.All(r => r.Was != w)).Select(w => new LevelEdit { Key = w.Id, Gone = true }));
        return l;
    }

    /// <summary>Ndryshimi për modelin; null = asgjë nuk ka ndryshuar.</summary>
    public PlanOp? ToOp() => Edits() is { Count: > 0 } e ? new PlanOp { Kind = PlanKinds.Levels, Levels = e, Text = Text() } : null;

    /// <summary>"+KATI 5 · KATI 1 ÷ KATI 2: 3.23 → 3.50 m · KATI 2 quhet MEZANIN" për listën e ndryshimeve.</summary>
    public string Text()
    {
        var s = new List<string>();
        if (Rows.Where(r => r.New).Select(r => r.Name).ToList() is { Count: > 0 } add) s.Add("+" + (add.Count > 3 ? $"{add.Count} kate" : string.Join(", ", add)));
        if (_was.Where(w => Rows.All(r => r.Was != w)).Select(w => w.Name).ToList() is { Count: > 0 } del) s.Add("−" + (del.Count > 3 ? $"{del.Count} kate" : string.Join(", ", del)));
        var old = Before;
        var h = Rows.Where(r => r.Was is not null).Select(r => (r, a: old.Height(old.Rows.First(o => o.Was == r.Was)), b: Height(r))).Where(x => x.a is not null && x.b is not null && Math.Abs(x.a.Value - x.b.Value) > 0.5).ToList();
        s.AddRange(h.Count > 3 ? new[] { $"lartësia te {h.Count} kate" } : h.Select(x => $"{x.r.Name}{(Next(x.r) is { } up ? " ÷ " + up.Name : "")}: {M(x.a!.Value)} → {M(x.b!.Value)} m"));
        var nm = Rows.Where(r => r.Was is { } w && w.Name != r.Name.Trim()).ToList();
        s.AddRange(nm.Count > 2 ? new[] { $"emra të rinj te {nm.Count} kate" } : nm.Select(r => $"{r.Was!.Name} quhet {r.Name.Trim()}"));
        if (Rows.Where(r => r.Was is { } w && w.Tip != r.Tip).ToList() is { Count: > 0 } tp) s.Add(tp.Count > 2 ? $"kati tip te {tp.Count} kate" : string.Join(", ", tp.Select(r => r.Tip.Length > 0 ? $"{r.Name} = {Rows.FirstOrDefault(x => x.Key == r.Tip)?.Name}" : $"{r.Name} më vete")));
        if (s.Count == 0) s.Add("kuotat e kateve");
        return "Katet: " + string.Join(" · ", s);
        static string M(double mm) => Num.F(mm / 1000, "0.00");
    }
}
