namespace Vk.Core.Library;

/// <summary>
/// Biblioteka e modeleve të stafave dhe hekurave (docs/STAFAT_EUROKODI.md): për çdo model ku përdoret, si vendoset, figura dhe
/// llogaritja hap pas hapi me vlerat që fut përdoruesi.
/// </summary>
public static class LibCatalog
{
    static readonly Lazy<IReadOnlyList<LibEntry>> all = new(() => LibColumns.All().Append(LibOther.Capital()).Concat(LibBeams.All()).Concat(LibWalls.All()).Concat(LibSlabs.All()).Concat(LibBars.All()).Concat(LibOther.Know()).ToList());
    public static IReadOnlyList<LibEntry> All => all.Value;
    public static IEnumerable<string> Groups => All.Select(e => e.Group).Distinct();
    /// <summary>23 llojet e Eurokodit (docs/STAFAT_EUROKODI.md, kolona "#") → modelet e bibliotekës që i tregojnë.</summary>
    public static readonly IReadOnlyDictionary<int, string[]> Eurocode = new Dictionary<int, string[]>
    {
        [1] = new[] { "KS-01", "TR-01" }, [2] = new[] { "KS-02", "KS-04" }, [3] = new[] { "KS-03" }, [4] = new[] { "KS-05", "NJ-01" }, [5] = new[] { "NJ-01" }, [6] = new[] { "KS-06" }, [7] = new[] { "NJ-06" },
        [8] = new[] { "KS-07", "TH-02" }, [9] = new[] { "KS-12" }, [10] = new[] { "KS-13" }, [11] = new[] { "KS-08", "KS-09", "KS-10", "KS-11" }, [12] = new[] { "TR-03" }, [13] = new[] { "NJ-02" }, [14] = new[] { "NJ-03" },
        [15] = new[] { "NJ-04" }, [16] = new[] { "NJ-05" }, [17] = new[] { "NJ-07" }, [18] = new[] { "NY-01" }, [19] = new[] { "MU-01", "MU-02", "MU-03" }, [20] = new[] { "NJ-01", "MU-04" }, [21] = new[] { "MU-06" }, [22] = new[] { "SO-05" }, [23] = new[] { "KS-15" },
    };
    public static LibEntry? Find(string id) => All.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
}
