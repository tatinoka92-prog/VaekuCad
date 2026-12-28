namespace Vk.Core.Drawing;

/// <summary>
/// Hapësira e lirë e një flete: rrjet 1 mm i zënë nga kufijtë e çdo elementi të vizatuar. Gjen vendin e parë ku nxë një
/// bllok, nga djathtas (ngjitur me shiritin e titullit) dhe nga lart poshtë, që detajet të rrinë gjithmonë në të njëjtin
/// vend dhe të mos e zmadhojnë fletën.
/// </summary>
internal sealed class FreeMap
{
    readonly Box area;
    readonly int nx, ny;
    readonly bool[] occ;
    readonly double pad;
    int[]? sat;

    /// <param name="pad">Largësia e lirë nga çdo element i vizatuar (mm).</param>
    public FreeMap(Drawing content, Box area, double pad)
    {
        this.area = area;
        this.pad = pad;
        nx = Math.Max(1, (int)Math.Ceiling(area.W));
        ny = Math.Max(1, (int)Math.Ceiling(area.H));
        occ = new bool[nx * ny];
        foreach (var p in content.Items)
        {
            var b = Box.Empty; p.Extend(ref b);
            if (!b.IsEmpty) Occupy(b);
        }
    }

    public void Occupy(Box b)
    {
        b = b.Inflate(pad);
        int x0 = Math.Max(0, (int)Math.Floor(b.MinX - area.MinX)), x1 = Math.Min(nx - 1, (int)Math.Ceiling(b.MaxX - area.MinX));
        int y0 = Math.Max(0, (int)Math.Floor(b.MinY - area.MinY)), y1 = Math.Min(ny - 1, (int)Math.Ceiling(b.MaxY - area.MinY));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++) occ[y * nx + x] = true;
        sat = null;
    }

    int Sum(int x0, int y0, int x1, int y1)   // [x0, x1) × [y0, y1)
    {
        int w = nx + 1;
        return sat![y1 * w + x1] - sat[y0 * w + x1] - sat[y1 * w + x0] + sat[y0 * w + x0];
    }

    /// <summary>
    /// Këndi i poshtëm-majtas i vendit të parë të lirë w × h brenda <paramref name="within"/> (dhe fushës së vizatimit):
    /// kolonat nga djathtas majtas, në secilën nga lart poshtë. <paramref name="rightAligned"/>: vetëm ngjitur me skajin e
    /// djathtë (një shtyllë e vetme, që blloqet të mos futen nëpër boshllëqet ndërmjet vizatimeve).
    /// </summary>
    public bool Find(double w, double h, Box within, out P2 at, bool rightAligned = false)
    {
        var (wc, hc, xMin, xMax, yMin, yMax) = Range(w, h, within);
        if (rightAligned) xMin = Math.Max(xMin, xMax);
        for (int x = xMax; x >= xMin; x--)
            for (int y = yMax; y >= yMin; y--)
                if (Free(x, y, wc, hc, out at)) return true;
        at = default; return false;
    }

    /// <summary>Si <see cref="Find"/>, në rreshta: nga lart poshtë, në secilin nga e majta në të djathtë (blloqet e një rreshti kanë majën në një vijë).</summary>
    public bool FindRow(double w, double h, Box within, out P2 at)
    {
        var (wc, hc, xMin, xMax, yMin, yMax) = Range(w, h, within);
        for (int y = yMax; y >= yMin; y--)
            for (int x = xMin; x <= xMax; x++)
                if (Free(x, y, wc, hc, out at)) return true;
        at = default; return false;
    }

    bool Free(int x, int y, int w, int h, out P2 at) { at = new P2(area.MinX + x, area.MinY + y); return Sum(x, y, x + w, y + h) == 0; }

    /// <summary>Përmasat e bllokut në rrjet dhe ku mund të bjerë këndi i tij poshtë majtas; përgatit shumat.</summary>
    (int W, int H, int X0, int X1, int Y0, int Y1) Range(double w, double h, Box within)
    {
        if (sat is null)
        {
            int wd = nx + 1;
            sat = new int[(nx + 1) * (ny + 1)];
            for (int y = 0; y < ny; y++)
            {
                int row = 0;
                for (int x = 0; x < nx; x++)
                {
                    row += occ[y * nx + x] ? 1 : 0;
                    sat[(y + 1) * wd + x + 1] = sat[y * wd + x + 1] + row;
                }
            }
        }
        int wc = (int)Math.Ceiling(w), hc = (int)Math.Ceiling(h);
        int xMin = Math.Max(0, (int)Math.Ceiling(within.MinX - area.MinX));
        int xMax = Math.Min(nx, (int)Math.Floor(within.MaxX - area.MinX)) - wc;
        int yMin = Math.Max(0, (int)Math.Ceiling(within.MinY - area.MinY));
        int yMax = Math.Min(ny, (int)Math.Floor(within.MaxY - area.MinY)) - hc;
        return (wc, hc, xMin, xMax, yMin, yMax);
    }
}
