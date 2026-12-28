using System.Buffers;
using System.Globalization;

namespace System.Runtime.CompilerServices;

/// <summary>
/// Çdo tekst $"…" i këtij projekti i shkruan numrat me pikë (3.20), si te fletët dhe te skedarët, pavarësisht nga gjuha e Windows-it: te AutoCAD-i me
/// gjuhë shqipe i njëjti kontroll dilte "0,85". Kompiluesi e merr këtë tip në vend të atij të sistemit me të njëjtin emër, sepse e gjen brenda projektit;
/// prandaj vlen edhe për rreshtat e rinj, pa u kujtuar askush për kulturën. Nuk vlen për sb.Append($"…"): aty jepet CultureInfo.InvariantCulture.
/// </summary>
[InterpolatedStringHandler]
internal ref struct DefaultInterpolatedStringHandler
{
    char[] _b; int _n;

    public DefaultInterpolatedStringHandler(int literalLength, int formattedCount) { _b = ArrayPool<char>.Shared.Rent(Math.Max(128, literalLength + formattedCount * 12)); _n = 0; }

    void Grow(int more)
    {
        var to = ArrayPool<char>.Shared.Rent(Math.Max(_b.Length * 2, _n + more)); _b.AsSpan(0, _n).CopyTo(to); ArrayPool<char>.Shared.Return(_b); _b = to;
    }

    public void AppendLiteral(string value) => AppendFormatted(value.AsSpan());
    public void AppendFormatted(ReadOnlySpan<char> value) { if (_b.Length - _n < value.Length) Grow(value.Length); value.CopyTo(_b.AsSpan(_n)); _n += value.Length; }
    public void AppendFormatted(string? value) { if (value is not null) AppendFormatted(value.AsSpan()); }
    public void AppendFormatted(string? value, int alignment = 0, string? format = null) { int at = _n; AppendFormatted(value); Align(at, alignment); }
    public void AppendFormatted(object? value, int alignment = 0, string? format = null) => AppendFormatted<object?>(value, alignment, format);

    public void AppendFormatted<T>(T value) => AppendFormatted(value, null);
    public void AppendFormatted<T>(T value, string? format)
    {
        if (value is ISpanFormattable)
        {
            int n; while (!((ISpanFormattable)value).TryFormat(_b.AsSpan(_n), out n, format, CultureInfo.InvariantCulture)) Grow(_b.Length);
            _n += n;
        }
        else AppendFormatted(value is IFormattable f ? f.ToString(format, CultureInfo.InvariantCulture) : value?.ToString());
    }
    public void AppendFormatted<T>(T value, int alignment) => AppendFormatted(value, alignment, null);
    public void AppendFormatted<T>(T value, int alignment, string? format) { int at = _n; AppendFormatted(value, format); Align(at, alignment); }

    void Align(int at, int width)
    {
        bool left = width < 0; int len = _n - at, pad = Math.Abs(width) - len; if (pad <= 0) return;
        if (_b.Length - _n < pad) Grow(pad);
        if (left) _b.AsSpan(_n, pad).Fill(' '); else { _b.AsSpan(at, len).CopyTo(_b.AsSpan(at + pad)); _b.AsSpan(at, pad).Fill(' '); }
        _n += pad;
    }

    public override string ToString() => new(_b, 0, _n);
    public string ToStringAndClear() { var s = new string(_b, 0, _n); ArrayPool<char>.Shared.Return(_b); this = default; return s; }
}
