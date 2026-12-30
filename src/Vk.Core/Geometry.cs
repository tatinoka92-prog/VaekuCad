namespace Vk.Core;

/// <summary>Pikë/vektor 2D (në fletë: mm letre; në plan: mm reale).</summary>
public readonly record struct P2(double X, double Y)
{
    public static P2 operator +(P2 a, P2 b) => new(a.X + b.X, a.Y + b.Y);
    public static P2 operator -(P2 a, P2 b) => new(a.X - b.X, a.Y - b.Y);
    public static P2 operator *(P2 a, double k) => new(a.X * k, a.Y * k);
    public static P2 operator *(double k, P2 a) => new(a.X * k, a.Y * k);
    public static P2 operator /(P2 a, double k) => new(a.X / k, a.Y / k);
    public double Len => Math.Sqrt(X * X + Y * Y);
    public P2 Unit => Len < 1e-12 ? new P2(1, 0) : this / Len;
    public P2 Perp => new(-Y, X);
    public double Dot(P2 o) => X * o.X + Y * o.Y;
    public double Cross(P2 o) => X * o.Y - Y * o.X;
    /// <summary>
    /// Drejtimi kanonik i një vije (x &gt; 0, ose y &gt; 0 kur vija është vertikale), me tolerancë 1e-6 (≈ 0.00006°) që
    /// trarët/muret vertikalë me zhurmë eksporti të mos marrin shenja të kundërta.
    /// </summary>
    public P2 Canon => X < -1e-6 || Math.Abs(X) <= 1e-6 && Y < 0 ? new P2(-X, -Y) : this;
    public P2 Rot(double a) => new(X * Math.Cos(a) - Y * Math.Sin(a), X * Math.Sin(a) + Y * Math.Cos(a));
    public override string ToString() => $"({X:0.##}, {Y:0.##})";
}

/// <summary>Pikë/vektor 3D në mm reale (koordinatat e modelit).</summary>
public readonly record struct P3(double X, double Y, double Z)
{
    public static P3 operator +(P3 a, P3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static P3 operator -(P3 a, P3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static P3 operator *(P3 a, double k) => new(a.X * k, a.Y * k, a.Z * k);
    public double Len => Math.Sqrt(X * X + Y * Y + Z * Z);
    public P2 XY => new(X, Y);
    public double Dot(P3 o) => X * o.X + Y * o.Y + Z * o.Z;
    public override string ToString() => $"({X:0.#}, {Y:0.#}, {Z:0.#})";
}

/// <summary>Kufiri drejtkëndor (bounding box).</summary>
public struct Box
{
    public double MinX, MinY, MaxX, MaxY;
    public static Box Empty => new() { MinX = double.MaxValue, MinY = double.MaxValue, MaxX = double.MinValue, MaxY = double.MinValue };
    public Box(double x0, double y0, double x1, double y1) { MinX = x0; MinY = y0; MaxX = x1; MaxY = y1; }
    public readonly bool IsEmpty => MinX > MaxX;
    public readonly double W => IsEmpty ? 0 : MaxX - MinX;
    public readonly double H => IsEmpty ? 0 : MaxY - MinY;
    public readonly P2 Min => new(MinX, MinY);
    public readonly P2 Max => new(MaxX, MaxY);
    public readonly P2 Center => new((MinX + MaxX) / 2, (MinY + MaxY) / 2);
    public void Add(P2 p)
    {
        if (p.X < MinX) MinX = p.X; if (p.Y < MinY) MinY = p.Y;
        if (p.X > MaxX) MaxX = p.X; if (p.Y > MaxY) MaxY = p.Y;
    }
    public void Add(Box b) { if (b.IsEmpty) return; Add(b.Min); Add(b.Max); }
    public readonly Box Inflate(double d) => new(MinX - d, MinY - d, MaxX + d, MaxY + d);
    public readonly bool Contains(P2 p) => p.X >= MinX && p.X <= MaxX && p.Y >= MinY && p.Y <= MaxY;
    public readonly bool Overlaps(Box o, double gap = 0) =>
        !(o.MinX >= MaxX + gap || o.MaxX <= MinX - gap || o.MinY >= MaxY + gap || o.MaxY <= MinY - gap);
}

public static class Num
{
    /// <summary>Për sb.Append(Num.Inv, $"…"): tekstet e tjera $"…" i shkruajnë vetë numrat me pikë (InvariantText.cs).</summary>
    public static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
    /// <summary>
    /// Çelësi për krahasimin e elementeve identikë: vlera afrohet më parë në 0.5 mm (heq zhurmën e eksportit 0.1 mm dhe të
    /// rrotullimit), pastaj në njësinë e dhënë; pa "-0".
    /// </summary>
    public static double K(double v, double unit = 10)
    {
        double r = Math.Round(Math.Round(v * 2, MidpointRounding.AwayFromZero) / 2 / unit, MidpointRounding.AwayFromZero);
        return r == 0 ? 0 : r;
    }
    /// <summary>Rrumbullakim lart në shumëfish të <paramref name="step"/>.</summary>
    public static double Up(double v, double step) => Math.Ceiling(v / step - 1e-9) * step;
    public static double Down(double v, double step) => Math.Floor(v / step + 1e-9) * step;
    /// <summary>Shumëfishi më i afërt i <paramref name="step"/>; pa "-0", që shkruhet ndryshe nga "0" dhe i ndan elementet e njëjtë.</summary>
    public static double Round(double v, double step) { double r = Math.Round(v / step) * step; return r == 0 ? 0 : r; }
    public static string Cm(double mm) => Math.Round(mm / 10.0).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>Gjatësia e brinjës së skicës në cm, rrumbullakuar në 5 mm (342 → "34", 347 → "34.5").</summary>
    public static string Cm5(double mm) => (Math.Round(mm / 5.0) * 0.5).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>Ngritja dhe shkelësi në cm me një shifër pas presjes (166.7 → "16.7", 170 → "17"): 9×16.7 = 150, jo 9×16.5.</summary>
    public static string Step(double mm) => (Math.Round(mm) / 10).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>Kuota e nivelit në m me shenjë: +3.20, -0.15, ±0.00.</summary>
    public static string Level(double mm)
    {
        var m = Math.Round(mm / 1000.0, 2);
        if (Math.Abs(m) < 0.005) return "±0.00";
        return (m > 0 ? "+" : "") + m.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    }
    /// <summary>"1–4, 6, 9–10" nga numrat e renditur.</summary>
    public static string Runs(IEnumerable<int> l)
    {
        var s = l.Distinct().OrderBy(x => x).ToList(); var res = new List<string>();
        for (int i = 0; i < s.Count;) { int j = i; while (j + 1 < s.Count && s[j + 1] == s[j] + 1) j++; res.Add(j == i ? $"{s[i]}" : j == i + 1 ? $"{s[i]}, {s[j]}" : $"{s[i]}–{s[j]}"); i = j + 1; }
        return string.Join(", ", res);
    }
    /// <summary>Raporti kundrejt 1.00: kur e kalon me pak del me tre shifra ("1.003"), jo "1.00 > 1.00".</summary>
    public static string Ratio(double v) => v > 1 && v < 1.005 ? F(Math.Ceiling(v * 1000 - 1e-6) / 1000, "0.000") : F(v, "0.00");
    public static string F(double v, string fmt = "0.##") => v.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// Izolimi i gabimeve për çdo element: një element me të dhëna të çuditshme kalohet me një shënim në log,
/// pjesa tjetër e projektit vazhdon (në provën reale në AutoCAD një model i plotë nuk duhet të ndalet nga një tra).
/// </summary>
public static class Guard
{
    public static bool Try(List<string>? log, string what, Action body)
    {
        try { body(); return true; }
        catch (Exception ex)
        {
            log?.Add($"GABIM te {what}: {ex.GetType().Name}: {ex.Message} – elementi u kalua, vazhdon me të tjerët.");
            return false;
        }
    }
}
