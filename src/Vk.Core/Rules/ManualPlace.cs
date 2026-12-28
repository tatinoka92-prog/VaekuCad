using System.Text.Json;
using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>Kolona të cilës i përket një emër boshti te <see cref="ManualSpec"/>: elementet e saj kat për kat dhe vendi në plan (mm).</summary>
public sealed class ColumnPlace
{
    /// <summary>Emri te <see cref="ManualSpec.Target"/> ose <see cref="ManualSpec.Locations"/> ("B/3").</summary>
    public string Label { get; set; } = "";
    public List<string> Ids { get; set; } = new();
    public double X { get; set; }
    public double Y { get; set; }
}

/// <summary>
/// Hekuri me dorë ndjek elementin, jo emrin e tij: "B/3" ndryshon kur riemërtohen akset, kur shtohet një aks ose kur kolona lëviz, dhe pas dy akseve të
/// ndërruara "B/3" është një kolonë tjetër. Çdo emër mban elementet e kolonës (<see cref="Stamp"/>), dhe para çdo armimi merr emrin e tanishëm të
/// saj (<see cref="Follow"/>). Skedarët e vjetër, pa elemente, lexohen si më parë: sipas emrit.
/// </summary>
public sealed partial class ManualFile
{
    /// <summary>Shtesa e emrit kur kolona nuk është më në model: ndryshimi mbetet te skedari (një zbrapsje e kthen), por nuk shkon te një kolonë tjetër.</summary>
    const string Lost = " (pa kolonë)";
    static bool Eq(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
    static IEnumerable<string> Who(ManualSpec c) => c.Locations.Prepend(c.Target).Where(l => l.Length > 0 && l != "*").Distinct(StringComparer.OrdinalIgnoreCase);
    static ColumnPlace Place(string label, ColumnStack s, IEnumerable<string>? ids = null) => new() { Label = label, Ids = (ids ?? s.Storeys.Select(t => t.Col.Id)).ToList(), X = Math.Round(s.At.X), Y = Math.Round(s.At.Y) };

    /// <summary>
    /// Shënon kolonat e emrave që nuk i kanë ende, sipas projektit ku u shkruan (ose u lexuan) ata emra. Vetëm shton: asnjë emër nuk ndryshon.
    /// </summary>
    public void Stamp(VkProject p, Urim r)
    {
        if (!Loose) return;
        var by = Analysis.Columns.Stacks(p, r).GroupBy(s => s.Where, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        foreach (var c in Columns)
        {
            var add = Who(c).Where(l => c.Places?.Any(x => Eq(x.Label, l)) != true && by.ContainsKey(l.Trim())).Select(l => Place(l, by[l.Trim()][0], by[l.Trim()].SelectMany(s => s.Storeys.Select(t => t.Col.Id)))).ToList();
            if (add.Count > 0) c.Places = (c.Places ?? new()).Concat(add).ToList();      // listë e re: skedarin mund ta lexojë ndërkohë një fill tjetër
        }
    }

    /// <summary>Ka emra që nuk janë shënuar ende (skedar i vjetër, ose emër që nuk është bosht: marka, "*").</summary>
    internal bool Loose => Columns.Any(c => Who(c).Any(l => c.Places?.Any(x => Eq(x.Label, l)) != true));

    /// <summary>I njëjti hekur me emrat që kanë tani kolonat e tij te <paramref name="p"/>; vetë ky skedar kur asnjë emër nuk ndryshon.</summary>
    public ManualFile Follow(VkProject p, Urim r)
    {
        if (!Columns.Any(c => c.Places is { Count: > 0 })) return this;
        var stacks = Analysis.Columns.Stacks(p, r); var of = new Dictionary<string, ColumnStack>(); foreach (var s in stacks) foreach (var t in s.Storeys) of.TryAdd(t.Col.Id, s);
        bool any = false; var res = new List<ManualSpec>(Columns.Count);
        foreach (var c in Columns)
        {
            if (c.Places is not { Count: > 0 } had) { res.Add(c); continue; }
            var names = new List<string>(); var places = new List<ColumnPlace>(); bool star = c.Target == "*";
            foreach (var l in Who(c))
            {
                void Add(string name, ColumnPlace? at) { if (!names.Contains(name, StringComparer.OrdinalIgnoreCase)) names.Add(name); if (at is null) return; int i = places.FindIndex(x => Eq(x.Label, at.Label)); if (i < 0) places.Add(at); else places[i] = new() { Label = places[i].Label, Ids = places[i].Ids.Union(at.Ids).ToList(), X = places[i].X, Y = places[i].Y }; }
                if (had.FirstOrDefault(x => Eq(x.Label, l)) is not { } pl) { Add(l, null); continue; }
                // sipas elementeve; kolona që u ndërpre (një kat i saj u zhvendos) ka dy emra. Kur elementet janë të gjitha të reja: ajo që qëndron te i njëjti vend
                var now = pl.Ids.Where(of.ContainsKey).GroupBy(i => of[i]).OrderByDescending(g => g.Count()).Select(g => (S: g.Key, Ids: g.ToList())).ToList();
                if (now.Count == 0 && stacks.Where(s => (s.At - new P2(pl.X, pl.Y)).Len <= 300).MinBy(s => (s.At - new P2(pl.X, pl.Y)).Len) is { } near) now.Add((near, near.Storeys.Select(t => t.Col.Id).ToList()));
                if (now.Count == 0) { string gone = l.EndsWith(Lost, StringComparison.Ordinal) ? l : l + Lost; Add(gone, new() { Label = gone, Ids = pl.Ids, X = pl.X, Y = pl.Y }); }
                foreach (var (s, ids) in now) Add(s.Where, Eq(s.Where, l) && ids.Count == pl.Ids.Count ? pl : Place(s.Where, s, now.Count == 1 ? pl.Ids : ids));
            }
            var was = Who(c).ToList();
            if (names.SequenceEqual(was, StringComparer.OrdinalIgnoreCase)) { res.Add(c); continue; }
            var k = JsonSerializer.Deserialize<ManualSpec>(JsonSerializer.Serialize(c, VkJson.Options), VkJson.Options)!; any = true;
            if (star) k.Locations = names; else { k.Target = names.Count > 0 ? names[0] : c.Target; k.Locations = names.Skip(1).ToList(); }
            k.Places = places; res.Add(k);
        }
        if (!any) return this;
        var m = Clone(); m.Columns = res; return m;
    }

    /// <summary>Hekuri me dorë që nuk gjeti vend te modeli (elementi u fshi, kati u hoq, trau ka hapësira të tjera): një rresht për secilin.</summary>
    public List<string> Orphans(VkProject p, Urim r)
    {
        var res = new List<string>(); var levels = p.Levels.Select(l => l.Name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase); var ids = p.Elements.Select(e => e.Id).ToHashSet();
        bool Level(string l) => l is "" or "*" || levels.Contains(l.Trim()) || p.Levels.Any(x => Eq(Sources.LevelNames.Bare(l), x.Name));
        if (Columns.Count > 0)
        {
            var stacks = Analysis.Columns.Stacks(p, r); var names = stacks.Select(s => s.Where).Concat(stacks.SelectMany(s => s.Storeys).Select(t => Analysis.Columns.BaseMark(t.Col.Mark))).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // një rresht për çdo emër, me katet e tij
            foreach (var g in Columns.SelectMany(c => (c.Locations.Count > 0 && !names.Contains(c.Target.Trim()) && !c.Target.Contains('/') ? c.Locations.Distinct() : Who(c)).Select(l => (L: l, C: c))).Where(x => !names.Contains(x.L.Trim())).GroupBy(x => x.L))
                res.Add($"hekuri me dorë për {(g.Key.EndsWith(Lost, StringComparison.Ordinal) ? g.Key[..^Lost.Length] : g.Key)}{(g.All(x => x.C.Level is "" or "*") ? "" : $" ({string.Join(", ", g.Select(x => x.C.Level).Distinct())})")} nuk gjeti kolonë");
            foreach (var c in Columns.Where(c => !Level(c.Level))) res.Add($"hekuri me dorë i kolonës {string.Join(", ", Who(c).DefaultIfEmpty("*"))} është për katin {c.Level}, që nuk është më në model");
        }
        static string Name(string label, string key) => label.Length > 0 ? label : key;
        foreach (var w in Walls.Where(w => !w.Empty))
            if (!ids.Contains(w.Key)) res.Add($"hekuri me dorë i murit {Name(w.Label, w.Key)} nuk gjeti murin");
            else foreach (var l in w.Levels.Where(l => !l.Empty && !Level(l.Level))) res.Add($"hekuri me dorë i murit {Name(w.Label, w.Key)} është për katin {l.Level}, që nuk është më në model");
        foreach (var s in Slabs.Where(s => !s.Empty && !ids.Contains(s.Key))) res.Add($"hekuri me dorë i soletës {Name(s.Label, s.Key)} nuk gjeti soletën");
        if (Beams.Any(b => !b.Empty))
        {
            var lines = Analysis.Beams.Lines(p).GroupBy(BeamDetailer.Key).ToDictionary(g => g.Key, g => g.First());
            foreach (var b in Beams.Where(b => !b.Empty))
                if (!lines.TryGetValue(b.Key, out var ln)) res.Add($"hekuri me dorë i traut {Name(b.Label, b.Key)} nuk gjeti traun");
                else if (!BeamHand.Fits(ln, b)) res.Add($"hekuri me dorë i traut {Name(b.Label, b.Key)} nuk vlen më: trau kishte {b.Spans} hapësira, tani ka {ln.Spans.Count}");
        }
        return res.Distinct().ToList();
    }
}
