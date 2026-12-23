using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace Vk.Core.Rules;

public enum RuleKind { Number, Flag, List, Choice }

/// <summary>
/// Një vlerë e studios që ndryshohet: vetia e <see cref="Urim"/>, si shkruhet (cm, %, Ø …) dhe kufijtë e arsyeshëm. Kufiri i normës nuk
/// është këtu, por te rregulli (<see cref="RuleItem.Bad"/>): vlera jashtë normës pranohet, por del me të kuqe.
/// </summary>
public sealed class RuleField
{
    readonly PropertyInfo _p;
    readonly double _k = 1;                  // njësia e shfaqur × _k = vlera te Urim (cm → 10 mm, % → 0.01)
    readonly (string Text, string? Value)[] _options = Array.Empty<(string, string?)>();

    public string Key { get; }
    public string Label { get; }
    public string Unit { get; }
    public RuleKind Kind { get; }
    /// <summary>Kufijtë në njësinë e shfaqur.</summary>
    public double Min { get; }
    public double Max { get; }
    /// <summary>Zgjedhjet kur <see cref="Kind"/> = Choice (teksti që shihet).</summary>
    public IReadOnlyList<string> Options => _options.Select(o => o.Text).ToList();

    RuleField(string key, string label, string unit, RuleKind kind, double min, double max, double k, (string, string?)[]? options, bool dia = false)
    {
        _p = typeof(Urim).GetProperty(key) ?? throw new ArgumentException($"Urim nuk ka vetinë {key}");
        Key = key; Label = label; Unit = unit; Kind = kind; Min = min; Max = max; _k = k; _options = options ?? _options; IsDia = dia;
    }

    public static RuleField Cm(string key, string label, double min, double max) => new(key, label, "cm", RuleKind.Number, min, max, 10, null);
    public static RuleField Metre(string key, string label, double min, double max) => new(key, label, "m", RuleKind.Number, min, max, 1000, null);
    public static RuleField Pct(string key, string label, double min, double max) => new(key, label, "%", RuleKind.Number, min, max, 0.01, null);
    public static RuleField N(string key, string label, string unit, double min, double max) => new(key, label, unit, RuleKind.Number, min, max, 1, null);
    /// <summary>Një diametër ose lista e diametrave (mm).</summary>
    public static RuleField Dia(string key, string label) => new(key, label, "mm", typeof(Urim).GetProperty(key)?.PropertyType == typeof(int[]) ? RuleKind.List : RuleKind.Number, 6, 40, 1, null, true);
    /// <summary>Lista e hapave (cm).</summary>
    public static RuleField Steps(string key, string label) => new(key, label, "cm", RuleKind.List, 5, 40, 10, null);
    public static RuleField Flag(string key, string label) => new(key, label, "", RuleKind.Flag, 0, 1, 1, null);
    public static RuleField Pick(string key, string label, params (string Text, string? Value)[] options) => new(key, label, "", RuleKind.Choice, 0, 0, 1, options);

    /// <summary>Emri te vk_rregullat.json.</summary>
    public string JsonKey => JsonNamingPolicy.CamelCase.ConvertName(Key);

    /// <summary>Diametër shufre: vetëm ata që ka tregu (6, 8, 10 … 40).</summary>
    public bool IsDia { get; }
    static readonly int[] Bars = { 6, 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32, 36, 40 };

    public object? Get(Urim r) => _p.GetValue(r);
    public void Set(Urim r, object? v) => _p.SetValue(r, v);
    public void Copy(Urim from, Urim to) => _p.SetValue(to, _p.GetValue(from) is int[] a ? a.ToArray() : _p.GetValue(from));

    public bool Same(Urim a, Urim b) => (Get(a), Get(b)) switch
    {
        (int[] x, int[] y) => x.SequenceEqual(y),
        (double x, double y) => Math.Abs(x - y) < 1e-9,
        var (x, y) => Equals(x, y),
    };

    static string F(double v) => Math.Round(v, 4).ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>Vlera siç shkruhet në kuti ("17.5", "18, 20, 22", "DCM"), pa njësi.</summary>
    public string Text(Urim r) => Get(r) switch
    {
        bool b => b ? "po" : "jo",
        int[] a => string.Join(", ", a.Select(v => F(v / _k))),
        int i => Kind == RuleKind.Choice ? Shown(i.ToString(CultureInfo.InvariantCulture)) : F(i / _k),
        double d => Kind == RuleKind.Choice ? Shown(F(d)) : F(d / _k),
        null => Shown(null),
        var o => Shown(o.ToString()),
    };

    string Shown(string? v)
    {
        foreach (var (t, x) in _options) if (string.Equals(x, v, StringComparison.OrdinalIgnoreCase)) return t;
        return v ?? "";
    }

    /// <summary>Vlera me njësi, për fletën dhe përmbledhjet: "17.5 cm", "Ø18/20/22", "po".</summary>
    public string Full(Urim r) => Kind switch
    {
        RuleKind.List when IsDia => "Ø" + string.Join("/", (int[])Get(r)!),
        RuleKind.List => string.Join(" / ", ((int[])Get(r)!).Select(v => F(v / _k))) + " " + Unit,
        RuleKind.Number when IsDia => "Ø" + Text(r),
        RuleKind.Number => $"{Text(r)} {Unit}".Trim(),
        _ => Text(r),
    };

    /// <summary>Lexon tekstin e përdoruesit te <paramref name="to"/>; kthen gabimin, ose null kur vlera u vendos.</summary>
    public string? Read(string text, Urim to)
    {
        text = text.Trim();
        switch (Kind)
        {
            case RuleKind.Flag:
                if (text is not ("po" or "jo")) return "po ose jo";
                Set(to, text == "po"); return null;
            case RuleKind.Choice:
                foreach (var (t, x) in _options)
                {
                    if (t != text) continue;
                    var type = Nullable.GetUnderlyingType(_p.PropertyType) ?? _p.PropertyType;
                    Set(to, x is null ? null : type.IsEnum ? Enum.Parse(type, x) : Convert.ChangeType(x, type, CultureInfo.InvariantCulture));
                    return null;
                }
                return "zgjidh nga lista";
            case RuleKind.List:
            {
                var list = new List<int>();
                // ndarja me presje, pikëpresje, "/" ose hapësirë: "18, 20, 22"; pika është presja dhjetore ("12.5")
                foreach (var w in text.Split(new[] { ',', ';', '/', ' ', 'Ø' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!double.TryParse(w, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return $"\"{w}\" nuk është numër";
                    if (Wrong(v) is { } e) return e;
                    list.Add((int)Math.Round(v * _k));
                }
                if (list.Count == 0) return "të paktën një vlerë";
                var a = list.Distinct().OrderBy(v => v).ToArray();
                // hapat e rrjetave mbahen nga më i madhi (20, 15, 12.5, 10), si te Urim
                if (!IsDia) Array.Reverse(a);
                Set(to, a); return null;
            }
            default:
            {
                if (!double.TryParse(text.Replace(',', '.').TrimStart('Ø'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || !double.IsFinite(v)) return "shkruaj një numër";
                if (Wrong(v) is { } e) return e;
                if (_p.PropertyType == typeof(int))
                {
                    if (Math.Abs(v * _k - Math.Round(v * _k)) > 1e-9) return "numër i plotë";
                    Set(to, (int)Math.Round(v * _k));
                }
                else Set(to, Math.Round(v * _k, 9));
                return null;
            }
        }
    }

    string? Wrong(double v) =>
        v < Min - 1e-9 || v > Max + 1e-9 ? $"{F(Min)} – {F(Max)} {Unit}".Trim()
        : IsDia && !Bars.Any(b => Math.Abs(b - v) < 1e-9) ? "Ø " + string.Join(" ", Bars.Where(b => b >= Min && b <= Max)) : null;

    public override string ToString() => $"{Key} ({Label})";
}
