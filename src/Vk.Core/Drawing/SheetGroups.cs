namespace Vk.Core.Drawing;

/// <summary>
/// "Nga fletë tjetër" (Urimi: "nje tra tjeter ta kopjoj nga fleta tjeter dhe e fus aty"): elementet që dalin bashkë në një fletë. I pari është
/// ai i fletës; të tjerët u zhvendosën aty, ose u kopjuan (<see cref="Copies"/>: dalin edhe te fleta e vet).
/// </summary>
public sealed class SheetGroup
{
    /// <summary>Lloji i fletës: "K-B", "K-M" …</summary>
    public string Kind { get; set; } = "";
    /// <summary>Te trarët dhe kolonat marka ("T11"), te të tjerat çelësi i fletës (<see cref="Sheet.Key"/>).</summary>
    public List<string> Keys { get; set; } = new();
    public List<string> Copies { get; set; } = new();
    public bool Has(string key) => Keys.Contains(key, StringComparer.OrdinalIgnoreCase);
    public bool IsCopy(string key) => Copies.Contains(key, StringComparer.OrdinalIgnoreCase);
    internal void Drop(string key) { Keys.RemoveAll(k => k.Equals(key, StringComparison.OrdinalIgnoreCase)); Copies.RemoveAll(k => k.Equals(key, StringComparison.OrdinalIgnoreCase)); }
}

public sealed partial class SheetOptions
{
    /// <summary>Elementet që Urimi i ka vendosur bashkë në një fletë.</summary>
    public List<SheetGroup> Groups { get; set; } = new();

    public IEnumerable<SheetGroup> GroupsOf(string kind) => Groups.Where(g => g.Keys.Count > 1 && g.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase));
    /// <summary>Fletët e llojit kalojnë te <see cref="SheetFit"/>: kanë format të zgjedhur ose elemente të vendosura bashkë me dorë.</summary>
    public bool Arranged(string kind) => !Raw && (FitFor(kind) is not null || GroupsOf(kind).Any());
    /// <summary>Ndërtimi i fletëve si i vendos programi, i thirrur nga <see cref="SheetFit"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore] internal bool Raw { get; set; }
    /// <summary>Lloji ka fletë elementesh që mund të dalin bashkë (jo planet, që kanë faqen e vet).</summary>
    public static bool CanGroup(string kind) => kind is not ("K-SP" or "K-KP" or "K-GR" or "K-PO" or "K-PR");

    /// <summary>
    /// Me çfarë emrash njihet fleta te grupet: te trarët dhe kolonat markat e saj, te të tjerat çelësi pa numrin e copës ("M1 (2)" → "M1"); fleta e
    /// bashkuar i ka të gjithë.
    /// </summary>
    public static List<string> Atoms(string kind, Sheet s)
    {
        if (kind is "K-B" or "K-K") return s.Owners.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (s.Atoms is { } a) return a;
        string key = s.Key; if (key.EndsWith(')') && key.LastIndexOf(" (", StringComparison.Ordinal) is > 0 and var i && int.TryParse(key[(i + 2)..^1], out _)) key = key[..i];
        return s.Owners.Count > 1 && key == string.Join(", ", s.Owners) ? s.Owners.ToList() : new List<string> { key };   // "TH4, TH5"; titulli i soletës ka edhe ai presje
    }

    /// <summary>
    /// Elementi <paramref name="what"/> del te fleta ku janë <paramref name="host"/>: zhvendoset, ose kopjohet. Ata që janë tashmë aty mbeten aty.
    /// Kthen arsyen kur nuk bëhet.
    /// </summary>
    public string? Join(string kind, IReadOnlyList<string> host, IReadOnlyList<string> what, bool copy)
    {
        if (!CanGroup(kind)) return "Planet kanë faqen e vet: shkalla dhe planet për fletë zgjidhen te Plani → Fleta.";
        var add = what.Where(w => !host.Contains(w, StringComparer.OrdinalIgnoreCase)).ToList(); if (host.Count == 0 || add.Count == 0) return $"{string.Join(", ", what)} është në këtë fletë.";
        var g = GroupsOf(kind).FirstOrDefault(x => host.Any(h => x.Has(h) && !x.IsCopy(h)));
        if (g is null) Groups.Add(g = new SheetGroup { Kind = kind });
        foreach (var h in host) if (!g.Has(h)) { Free(h); g.Keys.Add(h); }
        foreach (var w in add) { if (!copy) Free(w); g.Drop(w); g.Keys.Add(w); if (copy) g.Copies.Add(w); }
        Tidy(); return null;
        // një element ka një fletë të vetën: ku ishte më parë, hiqet (kopjet mbeten)
        void Free(string k) { foreach (var x in GroupsOf(kind).Where(x => x.Has(k) && !x.IsCopy(k)).ToList()) x.Drop(k); }
    }

    /// <summary>E kthen elementin te fleta e vet (ose heq kopjen); false kur nuk ishte vendosur me dorë.</summary>
    public bool Leave(string kind, IReadOnlyList<string> host, string what)
    {
        var g = GroupsOf(kind).FirstOrDefault(x => x.Has(what) && host.Any(h => !h.Equals(what, StringComparison.OrdinalIgnoreCase) && x.Has(h))); if (g is null) return false;
        g.Drop(what); Tidy(); return true;
    }

    /// <summary>Elementi u vendos me dorë te kjo fletë; kopja veç.</summary>
    public (bool Placed, bool Copy) Placed(string kind, string key) => GroupsOf(kind).FirstOrDefault(g => g.Has(key) && !g.Keys[0].Equals(key, StringComparison.OrdinalIgnoreCase)) is { } g ? (true, g.IsCopy(key)) : (false, false);

    /// <summary>Kopje e plotë e zgjedhjeve (si te vk_fletet.json), për prova dhe për punën në sfond.</summary>
    public SheetOptions Copy() => System.Text.Json.JsonSerializer.Deserialize<SheetOptions>(System.Text.Json.JsonSerializer.Serialize(this, VkJson.Options), VkJson.Options) ?? new();

    /// <summary>Gjendja e grupeve të llojit para një zhvendosjeje, për Ctrl+Z.</summary>
    public Edits SnapshotGroups(string kind) => new("", null, null) { Kind = kind, Groups = CopyOf(GroupsOf(kind)) };
    static List<SheetGroup> CopyOf(IEnumerable<SheetGroup> l) => l.Select(g => new SheetGroup { Kind = g.Kind, Keys = g.Keys.ToList(), Copies = g.Copies.ToList() }).ToList();
    void RestoreGroups(Edits e) { Groups.RemoveAll(g => g.Kind.Equals(e.Kind, StringComparison.OrdinalIgnoreCase)); Groups.AddRange(CopyOf(e.Groups!)); }

    void Tidy()
    {
        foreach (var g in Groups) g.Keys = g.Keys.OrderBy(k => g.IsCopy(k) ? 1 : 0).ToList();   // i pari ka vendin në radhë: jo kopje
        Groups.RemoveAll(g => g.Keys.Count < 2 || g.IsCopy(g.Keys[0]));
    }
}
