using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Library;

/// <summary>A e përdor VAEKU këtë model: po, vetëm me kushte, ose vetëm për njohje (rregulli "vetëm stafa të mbyllura").</summary>
public enum LibUse { Yes, Conditional, KnowOnly }

/// <summary>Një vlerë që e fut përdoruesi (mm, kN, copë …); me <see cref="Options"/> zgjidhet nga lista.</summary>
public sealed record LibInput(string Key, string Label, string Unit, double Value, double Min, double Max, double Step = 10)
{
    public IReadOnlyList<(string Text, double Value)>? Options { get; init; }
    public string Tip { get; init; } = "";
}

/// <summary>Vlerat e futura (çelësi → vlera), të kufizuara te min/max i fushës.</summary>
public sealed class LibValues
{
    readonly Dictionary<string, double> v = new(StringComparer.Ordinal);
    public LibValues(LibEntry e, IReadOnlyDictionary<string, double>? given = null)
    {
        foreach (var i in e.Inputs)
        {
            double x = given is not null && given.TryGetValue(i.Key, out var g) && double.IsFinite(g) ? g : i.Value;
            if (i.Options is { Count: > 0 } o) x = o.OrderBy(q => Math.Abs(q.Value - x)).First().Value;
            v[i.Key] = Math.Clamp(x, i.Min, i.Max);
        }
    }
    public double this[string key] => v[key];
    public int Int(string key) => (int)Math.Round(v[key]);
    public bool Has(string key) => v.ContainsKey(key);
}

public enum LineKind { Head, Calc, Check, Note }

/// <summary>
/// Një rresht i llogaritjes: çfarë, formula, numrat e zëvendësuar, rezultati dhe neni. Ok = kalon / nuk kalon (null: pa kontroll).
/// </summary>
public sealed record LibLine(LineKind Kind, string Text, string Formula = "", string Numbers = "", string Result = "", string Clause = "", bool? Ok = null);

/// <summary>Një hekur i modelit: copët dhe gjatësia për sasinë e shkruar te <see cref="Per"/>.</summary>
public sealed record LibBar(int Nr, string Name, double Dia, double Length, int Count, string Shape)
{
    public double Kg => Count * Length / 1000 * Urim.KgPerM(Dia);
}

/// <summary>Rezultati i një modeli për vlerat e dhëna: figura (mm letre), llogaritja dhe hekurat.</summary>
public sealed class LibResult
{
    public Vk.Core.Drawing.Drawing Picture { get; } = new("figura");
    public List<LibLine> Lines { get; } = new();
    public List<LibBar> Bars { get; } = new();
    /// <summary>Sasia e tabelës së hekurit: "1 kat", "1 m" …</summary>
    public string Per { get; set; } = "";
    /// <summary>Shkalla e figurës, p.sh. "1:10, 1:50".</summary>
    public string Scale { get; set; } = "";

    /// <summary>Kalon kur asnjë kontroll nuk dështon; null kur nuk ka kontrolle.</summary>
    public bool? Ok => Lines.Any(l => l.Ok == false) ? false : Lines.Any(l => l.Ok == true) ? true : null;

    public void Head(string s) => Lines.Add(new(LineKind.Head, s));
    public void Note(string s) => Lines.Add(new(LineKind.Note, s));
    public void Calc(string text, string formula, string numbers, string result, string clause = "") =>
        Lines.Add(new(LineKind.Calc, text, formula, numbers, result, clause));
    public bool Check(string text, string formula, string numbers, string result, bool ok, string clause = "")
    {
        Lines.Add(new(LineKind.Check, text, formula, numbers, result, clause, ok));
        return ok;
    }
}

/// <summary>Një model i bibliotekës.</summary>
public sealed class LibEntry
{
    public required string Id { get; init; }
    public required string Group { get; init; }
    public required string Name { get; init; }
    public LibUse Use { get; init; } = LibUse.Yes;
    /// <summary>Pse vetëm me kushte / pse nuk përdoret dhe me çfarë zëvendësohet.</summary>
    public string UseNote { get; init; } = "";
    /// <summary>Kodi i formës BS 8666 (bosh kur nuk ka ose nuk është i verifikuar).</summary>
    public string ShapeCode { get; init; } = "";
    public string[] Where { get; init; } = Array.Empty<string>();
    public string[] Place { get; init; } = Array.Empty<string>();
    public required IReadOnlyList<LibInput> Inputs { get; init; }
    public required Action<LibValues, LibResult> Make { get; init; }

    public LibResult Build(IReadOnlyDictionary<string, double>? given = null)
    {
        var r = new LibResult();
        Make(new LibValues(this, given), r);
        return r;
    }
    public string UseText => Use switch { LibUse.Yes => "PËRDORET", LibUse.Conditional => "ME KUSHTE", _ => "VETËM PËR NJOHJE" };
}
