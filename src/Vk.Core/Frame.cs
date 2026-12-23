namespace Vk.Core;

/// <summary>
/// Sistemi i planit të projektit. Modeli i Revit-it/MIDAS-it mund të jetë i rrotulluar (akset jo horizontale) dhe larg
/// origjinës (koordinata gjeodezike). Pas ngarkimit, projekti rrotullohet që drejtimi kryesor i akseve të dalë horizontal
/// dhe zhvendoset te kryqëzimi i parë i akseve (poshtë majtas); koordinatat rrumbullakosen në 0.001 mm (0.01 mm pas
/// rrotullimit) që "zhurma" numerike e eksportit dhe e rrotullimit të mos ndajë elementet identike. Fletët nuk tregojnë koordinata absolute, ndaj s'humbet asgjë.
/// </summary>
public static class ModelFrame
{
    const double Deg = Math.PI / 180;

    /// <summary>Drejtimi i këndit a; i saktë (0/±1) për shumëfishat e 90°.</summary>
    public static P2 Dir(double a)
    {
        double q = a / (Math.PI / 2), k = Math.Round(q);
        if (Math.Abs(q - k) < 1e-9)
            return ((((int)k % 4) + 4) % 4) switch { 0 => new P2(1, 0), 1 => new P2(0, 1), 2 => new P2(-1, 0), _ => new P2(0, -1) };
        return new P2(Math.Cos(a), Math.Sin(a));
    }

    /// <summary>Këndi në [-45°, 45°).</summary>
    static double Wrap90(double a)
    {
        double q = Math.PI / 2;
        a %= q; if (a < -q / 2) a += q; if (a >= q / 2) a -= q;
        return a;
    }

    /// <summary>Drejtimi kryesor (mod 90°) i akseve të drejta, ose i trarëve dhe mureve kur s'ka akse; me peshë gjatësinë.</summary>
    public static double DominantAngle(VkProject p)
    {
        var dirs = new List<(double A, double W)>();
        foreach (var g in p.Grids.Where(g => g.C is null))
        {
            var d = g.B - g.A;
            if (d.Len > 1) dirs.Add((Wrap90(Math.Atan2(d.Y, d.X)), d.Len));
        }
        if (dirs.Count == 0)
            foreach (var e in p.Elements.Where(e => e.Cat is Cat.Beam or Cat.Wall))
            {
                var d = e.P2.XY - e.P1.XY;
                if (d.Len > 1) dirs.Add((Wrap90(Math.Atan2(d.Y, d.X)), d.Len));
            }
        if (dirs.Count == 0) return 0;
        double best = 0, bestW = -1;
        foreach (var (a, _) in dirs)
        {
            double w = 0, s = 0;
            foreach (var (b, wb) in dirs) { double dd = Wrap90(b - a); if (Math.Abs(dd) < 0.5 * Deg) { w += wb; s += wb * dd; } }
            if (w > bestW + 1e-6) { bestW = w; best = Wrap90(a + s / w); }
        }
        return best;
    }

    /// <summary>
    /// Drejton projektin (shih klasën). Kthen përshkrimin për ditarin, ose null kur s'u desh asgjë.
    /// Thirret një herë, pas bashkimit Revit + MIDAS (pozitat e të dyjave janë në të njëjtin sistem).
    /// </summary>
    public static string? Align(VkProject p)
    {
        if (p.Elements.Count == 0) return null;
        double th = DominantAngle(p);
        bool rot = Math.Abs(th) > 1e-7;
        if (rot) Move(p, -th, new P2(0, 0), snap: false);
        // origjina: aksi vertikal më majtas dhe ai horizontal më poshtë; pa akse të tilla, kulmi poshtë-majtas i elementeve
        var straight = p.Grids.Where(g => g.C is null && (g.B - g.A).Len > 1).Select(g => (g, u: (g.B - g.A).Unit)).ToList();
        var vx = straight.Where(x => Math.Abs(x.u.X) < Math.Sin(0.5 * Deg)).Select(x => (x.g.A.X + x.g.B.X) / 2).ToList();
        var hy = straight.Where(x => Math.Abs(x.u.Y) < Math.Sin(0.5 * Deg)).Select(x => (x.g.A.Y + x.g.B.Y) / 2).ToList();
        var bb = Box.Empty;
        foreach (var e in p.Elements) { bb.Add(e.P1.XY); bb.Add(e.P2.XY); foreach (var q in e.Outline) bb.Add(q.XY); }
        var o = new P2(vx.Count > 0 ? vx.Min() : bb.MinX, hy.Count > 0 ? hy.Min() : bb.MinY);
        bool far = o.Len > 1;
        // pas rrotullimit gjeometria e projektuar në mm rikthehet saktë me 0.01 mm (zhurma e eksportit + këndit < 0.002 mm)
        Move(p, 0, o * -1, snap: true, grid: rot ? 0.01 : 0.001);
        p.Info.FrameRotation = Math.Round(th / Deg, 6);
        p.Info.FrameOrigin = rot ? o.Rot(th) : o;
        if (!rot && o.Len < 1e5) return null;   // pranë origjinës dhe i drejtë: vetëm rrumbullakimi
        var parts = new List<string>();
        if (rot) parts.Add($"u rrotullua {-th / Deg:+0.000;-0.000}° që akset kryesore të dalin horizontale/vertikale");
        if (far) parts.Add($"origjina u vendos te kryqëzimi i akseve ({p.Info.FrameOrigin.X / 1000:0.000}; {p.Info.FrameOrigin.Y / 1000:0.000} m në modelin origjinal)");
        return "Plani: " + string.Join(", ", parts) + ".";
    }

    /// <summary>Rrotullon (rreth origjinës) dhe pastaj zhvendos gjithë gjeometrinë në plan; kuotat mbeten.</summary>
    public static void Move(VkProject p, double a, P2 t, bool snap = false, double grid = 0.001)
    {
        var u = Dir(a);
        double S(double v) { if (!snap) return v; double r = Math.Round(v / grid) * grid; return Math.Round(r, 6) is var z && z == 0 ? 0 : Math.Round(r, 6); }
        P2 R2(P2 q) => new(q.X * u.X - q.Y * u.Y, q.X * u.Y + q.Y * u.X);
        P2 M2(P2 q) { var r = R2(q) + t; return new P2(S(r.X), S(r.Y)); }
        P3 M3(P3 q) { var r = R2(new P2(q.X, q.Y)) + t; return new P3(S(r.X), S(r.Y), S(q.Z)); }
        P3 V3(P3 q) { var r = R2(new P2(q.X, q.Y)); return new P3(S(r.X), S(r.Y), S(q.Z)); }
        foreach (var g in p.Grids) { g.A = M2(g.A); g.B = M2(g.B); if (g.C is { } c) g.C = M2(c); }
        foreach (var e in p.Elements)
        {
            e.P1 = M3(e.P1); e.P2 = M3(e.P2);
            double an = e.Angle + a, k = Math.Round(an / (Math.PI / 2));
            // < 0.0001° nga 0/90/180/270°: kolona ortogonale (zhurma e eksportit dhe e drejtimit)
            e.Angle = Math.Abs(an - k * Math.PI / 2) < 2e-6 ? k * Math.PI / 2 : an;
            e.Outline = e.Outline.Select(M3).ToList();
            e.Holes = e.Holes.Select(h => h.Select(M3).ToList()).ToList();
            if (e.Path is not null) e.Path = e.Path.Select(M3).ToList();
            foreach (var rb in e.Rebar) { rb.Curve = rb.Curve.Select(M3).ToList(); rb.Dist = V3(rb.Dist); }
        }
    }
}
