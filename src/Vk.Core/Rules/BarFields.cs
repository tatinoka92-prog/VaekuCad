namespace Vk.Core.Rules;

/// <summary>
/// Cila fushë e panelit e ndryshon secilën shufër të rampave, pishinave, gropave, pilotave, kokave dhe themeleve (<see cref="PitBar.Part"/>), sipas emrit
/// të saj. Te skeda "Armimi" kliku mbi shufër hap atë fushë; null = shufër që e vë vetë programi.
/// </summary>
public static class BarFields
{
    public static string? Of(string kind, string bar)
    {
        bool S(string s) => bar.StartsWith(s, StringComparison.Ordinal);
        return kind switch
        {
            // e dyta sipër (dytësoret) mbetet e programit: fusha "sipër" jep vetëm kryesoret
            RampDesign.Kind => S("kryesoret poshtë") ? "kryesoret" : S("kryesoret sipër") ? "sipër" : S("shpërndarëse") ? "shpërndarëse" : null,
            PoolDesign.Kind => S("vertikale faqja e ujit") ? "vertikale ujë" : S("vertikale faqja e dheut") ? "vertikale dhé" : S("horizontale") || S("U horizontale") ? "horizontale" : S("fundi poshtë") ? "fundi poshtë" : S("fundi sipër") ? "fundi sipër" : null,
            PitDesign.Kind => S("U-") ? "fundi" : S("sythe") ? "muret" : S("gjatësore") ? "gjatësoret" : null,
            PileDesign.Kind => S("gjatësore") ? "gjatësoret" : S("spirale") ? "spiralja" : null,
            CapDesign.Kind => S("brez ") ? "brezi " + bar[5..] : S("rrjetë") ? "rrjeta" : S("kurorë") ? "kurora" : null,
            Footings.Kind => S("sipër") ? "sipër" : bar is "poshtë u" or "poshtë v" or "tërthore" or "gjatësore" ? bar : null,
            _ => null,
        };
    }

    /// <summary>Shënon shufrat e një elementi me fushat e tyre; kthen fushën e çdo numri pozicioni për etiketat (<see cref="Drawing.Drawing.Parts"/>).</summary>
    public static Dictionary<int, string> Mark(string kind, IEnumerable<PitBar> bars)
    {
        var by = new Dictionary<int, string>(); foreach (var b in bars) if ((b.Part = Of(kind, b.Name)) is { } part) by.TryAdd(b.Nr, part); return by;
    }
}
