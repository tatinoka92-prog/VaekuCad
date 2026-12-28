using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Schedule;

/// <summary>Rreshti i TABELËS SË HEKURIT.</summary>
public sealed record BarRow(int Nr, double Dia, string Shape, BarRole Role, double LengthMm, int PerElement,
                            int Elements, List<P2> Sketch)
{
    /// <summary>Shënim i formës në skicë (p.sh. "kthim 10° te soleta").</summary>
    public string Note { get; init; } = "";
    /// <summary>Kodi i formës BS 8666 (kolona opsionale "Kodi").</summary>
    public string Code { get; init; } = "";
    /// <summary>Gjatësitë e çdo shufre kur nuk janë të njëjta (LengthMm = mesatarja): prerja nga 12 m i merr një nga një.</summary>
    public List<double>? Lengths { get; init; }
    /// <summary>"515–675" (cm) te pozicioni me gjatësi të ndryshueshme; "" kur të gjitha shufrat janë njësoj. LengthMm atëherë është mesatarja, që nuk pritet askund dhe nuk shkruhet në fletë.</summary>
    public string Range => VarNote.Match(Note) is { Success: true } m ? m.Groups[1].Value : "";
    /// <summary>Shënimi pa gjatësitë, kur ato i ka kolona L.</summary>
    public string NoteOnly => Range.Length == 0 ? Note : VarNote.Replace(Note, "").Trim(' ', ',', ';');
    static readonly System.Text.RegularExpressions.Regex VarNote = new(@"L var\. ([\d.]+–[\d.]+)");
    public int Total => PerElement * Elements;
    public double TotalM => Total * LengthMm / 1000.0;
    public double Weight => TotalM * Urim.KgPerM(Dia);
}

/// <summary>Rreshti i TABELËS PËRMBLEDHËSE (sipas diametrit).</summary>
public sealed record SumRow(double Dia, double TotalM, double KgPerM, double Weight);

public sealed class BarSchedule
{
    public List<BarRow> Rows { get; } = new();
    public List<SumRow> Summary { get; } = new();
    public double TotalWeight => Summary.Sum(s => s.Weight);

    public static BarSchedule For(ColumnGroup g)
    {
        var b = new BarSchedule();
        foreach (var p in g.Positions)
            b.Rows.Add(new BarRow(p.Nr, p.Dia, p.Shape, p.Role, p.Length, p.PerElement, g.Count, p.Sketch) { Note = p.Note, Code = p.Code });
        b.Summarize();
        return b;
    }

    public void Summarize()
    {
        Summary.Clear();
        foreach (var grp in Rows.GroupBy(r => r.Dia).OrderBy(x => x.Key))
        {
            double m = grp.Sum(r => r.TotalM);
            Summary.Add(new SumRow(grp.Key, m, Urim.KgPerM(grp.Key), m * Urim.KgPerM(grp.Key)));
        }
    }
}
