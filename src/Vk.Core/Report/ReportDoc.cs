using Vk.Core.Drawing;

namespace Vk.Core.Report;

/// <summary>Një pjesë e raportit. Teksti pranon **të trashë**, N_{Ed} (poshtë) dhe m^{2} (lart).</summary>
public abstract record Block;
public sealed record Para(string Text, bool Small = false) : Block;
public sealed record Head(int Level, string Text) : Block;
/// <summary>Të dhëna emër – vlerë; vlera bosh del si vend për t'u plotësuar.</summary>
public sealed record Facts(IReadOnlyList<(string Name, string Value)> Rows) : Block;
/// <param name="Widths">Gjerësitë në pjesë të barabarta me shumën e tyre.</param>
/// <param name="Aligns">Një shkronjë për kolonë: l, c ose r.</param>
/// <param name="Strong">Rreshtat e trashë (shumat).</param>
public sealed record Table(string Caption, IReadOnlyList<string> Heads, IReadOnlyList<double> Widths, string Aligns, IReadOnlyList<IReadOnlyList<string>> Rows, IReadOnlyCollection<int>? Strong = null) : Block;
/// <summary>Figurë nga i njëjti vizatim si fletët (mm letre); <paramref name="WidthMm"/> = gjerësia te faqja.</summary>
public sealed record Figure(IReadOnlyList<Prim> Items, Box Area, double WidthMm, string Caption) : Block;
/// <summary>Përfundimi i një kontrolli: kalon ose jo.</summary>
public sealed record Verdict(bool Ok, string Text) : Block;
/// <summary>Çfarë mungon dhe kush e jep: del me ngjyrë, që të mos harrohet para dorëzimit.</summary>
public sealed record Todo(string Text) : Block;
public sealed record PageBreak : Block;

public sealed class Chapter
{
    /// <summary>"1" … "15", "A" … "D".</summary>
    public string No { get; init; } = "";
    public string Title { get; init; } = "";
    /// <summary>Nis në faqe të re; të tjerët vazhdojnë, që faqet të mbushen.</summary>
    public bool NewPage { get; init; }
    public List<Block> Blocks { get; } = new();
    /// <summary>Çfarë mungon te kapitulli: analiza ose të dhënat që i di vetëm projektuesi.</summary>
    public IEnumerable<string> Missing => Blocks.OfType<Todo>().Select(t => t.Text);

    public Chapter Add(Block? b) { if (b is not (null or Table { Rows.Count: 0 })) Blocks.Add(b); return this; }
    public Chapter P(string text) => Add(new Para(text));
    public Chapter H(string text, int level = 2) => Add(new Head(level, text));
}

/// <summary>Raporti teknik i ndërtuar nga projekti: i pavarur nga formati (Word, dritarja e programit).</summary>
public sealed class ReportDoc
{
    public string Title { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public List<(string Name, string Value)> Cover { get; } = new();
    public List<Chapter> Chapters { get; } = new();
    public Figure? Front { get; set; }
}
