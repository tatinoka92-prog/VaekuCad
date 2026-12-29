namespace Vk.Core.Analysis;

/// <summary>
/// Pllakë e përthyer ose e lakuar në hapësirë me elementë të fundmë trekëndësh, për shkallët që nuk punojnë si krah i drejtë. Përkulja: trekëndëshi
/// DKT (Batoz, Bathe, Ho 1980); membrana: trekëndëshi OPT me rrotullim në plan (Felippa 2003), i saktë edhe për përkuljen anësore të krahut helikoidal.
/// Njësitë N dhe mm; momentet Nmm/mm (= kN·m/m · 1000), pozitive kur tërhiqet faqja e poshtme; forcat e membranës N/mm (= kN/m), pozitive në tërheqje.
/// </summary>
public sealed class ShellFe
{
    public List<P3> Nodes { get; } = new();
    public List<(int A, int B, int C, double T)> Tris { get; } = new();
    public double E { get; init; } = 33000;
    public double Nu { get; init; } = 0.2;
    /// <summary>Lëvizjet e bllokuara: nyja · 6 + (0 x, 1 y, 2 z, 3 rrotullimi rreth x, 4 rreth y, 5 rreth z).</summary>
    public HashSet<int> Fixed { get; } = new();
    public void Fix(int node, params int[] dof) { foreach (int d in dof) Fixed.Add(node * 6 + d); }

    /// <summary>Forcat e brendshme në mes të trekëndëshit, në akset e tij lokale (X, Y në plan të pllakës, Z lart).</summary>
    public readonly record struct Force(P3 C, P3 X, P3 Y, P3 Z, double Mx, double My, double Mxy, double Nx, double Ny, double Nxy)
    {
        /// <summary>Të njëjtat forca sipas drejtimit a (projektuar te pllaka) dhe pingul me të.</summary>
        public (double Ma, double Mb, double Mab, double Na, double Nb, double Nab) Along(P3 a)
        {
            double c = Dot(a, X), s = Dot(a, Y), l = Math.Sqrt(c * c + s * s); if (l < 1e-9) (c, s) = (1, 0); else (c, s) = (c / l, s / l);
            (double, double, double) Turn(double x, double y, double t) => (x * c * c + y * s * s + 2 * t * s * c, x * s * s + y * c * c - 2 * t * s * c, (y - x) * s * c + t * (c * c - s * s));
            var (ma, mb, mt) = Turn(Mx, My, Mxy); var (na, nb, nt) = Turn(Nx, Ny, Nxy); return (ma, mb, mt, na, nb, nt);
        }
    }

    public sealed class Answer
    {
        public double[] U { get; init; } = Array.Empty<double>();
        /// <summary>Reaksionet te lëvizjet e bllokuara (0 te të tjerat).</summary>
        public double[] R { get; init; } = Array.Empty<double>();
        public Force[] F { get; init; } = Array.Empty<Force>();
    }

    sealed class Tri { public int[] Dof = Array.Empty<int>(); public P3 X, Y, Z, C; public double[,] K = new double[18, 18]; public double[,] Bb = new double[3, 9]; public double[,] Lm = new double[9, 3]; public double A, T; }

    /// <summary>Zgjidhja për disa ngarkesa (për çdo nyje 6 përbërës), me një faktorizim të vetëm.</summary>
    public List<Answer> Solve(IReadOnlyList<double[]> loads)
    {
        int nd = Nodes.Count * 6; var tris = Tris.Select(Build).ToList();
        // liritë që nuk i takon asnjë element (nyje pa pllakë) nuk hyjnë te sistemi
        var used = new bool[nd]; foreach (var t in tris) foreach (int d in t.Dof) used[d] = true;
        var no = new int[nd]; int n = 0; for (int i = 0; i < nd; i++) no[i] = used[i] && !Fixed.Contains(i) ? n++ : -1;
        var first = Enumerable.Range(0, n).ToArray(); foreach (var t in tris) { int lo = t.Dof.Where(d => no[d] >= 0).Select(d => no[d]).DefaultIfEmpty(0).Min(); foreach (int d in t.Dof) if (no[d] >= 0) first[no[d]] = Math.Min(first[no[d]], lo); }
        var a = new double[n][]; for (int j = 0; j < n; j++) a[j] = new double[j - first[j] + 1];
        foreach (var t in tris) for (int i = 0; i < 18; i++) { int r = no[t.Dof[i]]; if (r < 0) continue; for (int j = 0; j < 18; j++) { int c = no[t.Dof[j]]; if (c >= r) a[c][r - first[c]] += t.K[i, j]; } }
        // LDLᵀ me kolona të ndryshueshme
        for (int j = 0; j < n; j++)
        {
            var cj = a[j]; int fj = first[j];
            for (int i = fj + 1; i < j; i++) { var ci = a[i]; int fi = first[i]; double s = 0; for (int k = Math.Max(fi, fj); k < i; k++) s += ci[k - fi] * cj[k - fj]; cj[i - fj] -= s; }
            double d = cj[j - fj]; for (int i = fj; i < j; i++) { double x = cj[i - fj], di = a[i][i - first[i]], v = x / di; cj[i - fj] = v; d -= x * v; }
            if (!(d > 0)) throw new InvalidOperationException("Shkalla: skema nuk është e qëndrueshme (mungon një mbështetje).");
            cj[j - fj] = d;
        }
        var res = new List<Answer>();
        foreach (var f in loads)
        {
            var x = new double[n]; for (int i = 0; i < nd; i++) if (no[i] >= 0) x[no[i]] = f[i];
            for (int j = 0; j < n; j++) { double s = 0; var c = a[j]; for (int k = first[j]; k < j; k++) s += c[k - first[j]] * x[k]; x[j] -= s; }
            for (int j = 0; j < n; j++) x[j] /= a[j][j - first[j]];
            for (int j = n - 1; j >= 0; j--) { var c = a[j]; for (int k = first[j]; k < j; k++) x[k] -= c[k - first[j]] * x[j]; }
            var u = new double[nd]; for (int i = 0; i < nd; i++) if (no[i] >= 0) u[i] = x[no[i]];
            var rr = new double[nd]; foreach (var t in tris) for (int i = 0; i < 18; i++) if (Fixed.Contains(t.Dof[i])) { double s = 0; for (int j = 0; j < 18; j++) s += t.K[i, j] * u[t.Dof[j]]; rr[t.Dof[i]] += s; }
            foreach (int d in Fixed) if (d < nd && used[d]) rr[d] -= f[d];
            res.Add(new() { U = u, R = rr, F = tris.Select(t => Inner(t, u)).ToArray() });
        }
        return res;
    }

    // ---- elementi ----
    static double Dot(P3 a, P3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    static P3 Cross(P3 a, P3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    static P3 Unit(P3 a) { double l = Math.Sqrt(Dot(a, a)); return new(a.X / l, a.Y / l, a.Z / l); }
    static P3 Sub(P3 a, P3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    double[,] Plane(double f) => new[,] { { f, f * Nu, 0 }, { f * Nu, f, 0 }, { 0, 0, f * (1 - Nu) / 2 } };

    Tri Build((int A, int B, int C, double T) q)
    {
        var (ia, ib, ic, t) = q; var p = new[] { Nodes[ia], Nodes[ib], Nodes[ic] }; var z = Cross(Sub(p[1], p[0]), Sub(p[2], p[0]));
        if (z.Z < 0) { (ib, ic) = (ic, ib); (p[1], p[2]) = (p[2], p[1]); z = new(-z.X, -z.Y, -z.Z); }
        z = Unit(z); var ex = Unit(Sub(p[1], p[0])); var ey = Cross(z, ex); var x = p.Select(v => Dot(Sub(v, p[0]), ex)).ToArray(); var y = p.Select(v => Dot(Sub(v, p[0]), ey)).ToArray();
        double area = ((x[1] - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (y[1] - y[0])) / 2;
        var tri = new Tri { X = ex, Y = ey, Z = z, A = area, T = t, C = new((p[0].X + p[1].X + p[2].X) / 3, (p[0].Y + p[1].Y + p[2].Y) / 3, (p[0].Z + p[1].Z + p[2].Z) / 3), Dof = new[] { ia, ib, ic }.SelectMany(i => Enumerable.Range(i * 6, 6)).ToArray() };
        var kl = new double[18, 18];
        // përkulja: w, θx, θy
        var db = Plane(E * t * t * t / 12 / (1 - Nu * Nu)); var map = new[] { 2, 3, 4, 8, 9, 10, 14, 15, 16 };
        foreach (var (g, h) in new[] { (0.5, 0.0), (0.5, 0.5), (0.0, 0.5) }) Add(kl, map, Bend(x, y, area, g, h), db, area / 3);
        tri.Bb = Bend(x, y, area, 1.0 / 3, 1.0 / 3);
        // membrana: u, v, θz
        var km = Membrane(x, y, area, t, out tri.Lm); var mm = new[] { 0, 1, 5, 6, 7, 11, 12, 13, 17 }; for (int i = 0; i < 9; i++) for (int j = 0; j < 9; j++) kl[mm[i], mm[j]] += km[i, j];
        // K = Tᵀ·k·T, me T bllokdiagonale (ex, ey, ez)
        var r = new[,] { { ex.X, ex.Y, ex.Z }, { ey.X, ey.Y, ey.Z }, { z.X, z.Y, z.Z } }; var w = new double[18, 18];
        for (int i = 0; i < 18; i++) for (int bj = 0; bj < 6; bj++) for (int j = 0; j < 3; j++) { double s = 0; for (int k = 0; k < 3; k++) s += kl[i, bj * 3 + k] * r[k, j]; w[i, bj * 3 + j] = s; }
        for (int bi = 0; bi < 6; bi++) for (int i = 0; i < 3; i++) for (int j = 0; j < 18; j++) { double s = 0; for (int k = 0; k < 3; k++) s += r[k, i] * w[bi * 3 + k, j]; tri.K[bi * 3 + i, j] = s; }
        return tri;
    }

    static void Add(double[,] k, int[] map, double[,] b, double[,] d, double f)
    {
        var db = new double[3, 9]; for (int i = 0; i < 3; i++) for (int j = 0; j < 9; j++) db[i, j] = d[i, 0] * b[0, j] + d[i, 1] * b[1, j] + d[i, 2] * b[2, j];
        for (int i = 0; i < 9; i++) for (int j = 0; j < 9; j++) k[map[i], map[j]] += f * (b[0, i] * db[0, j] + b[1, i] * db[1, j] + b[2, i] * db[2, j]);
    }

    /// <summary>DKT: rrotullimet β = −∇w janë kuadratike; te mesi i brinjës ajo përgjatë saj vjen nga kubiku i w, ajo pingul është mesatarja e skajeve.</summary>
    static double[,] Bend(double[] x, double[] y, double area, double g, double h)
    {
        var bx = new double[6, 9]; var by = new double[6, 9];
        for (int i = 0; i < 3; i++) { bx[i, 3 * i + 2] = 1; by[i, 3 * i + 1] = -1; }
        foreach (var (k, i, j) in new[] { (3, 1, 2), (4, 2, 0), (5, 0, 1) })
        {
            double dx = x[j] - x[i], dy = y[j] - y[i], l = Math.Sqrt(dx * dx + dy * dy), c = dx / l, s = dy / l;
            for (int q = 0; q < 9; q++)
            {
                double bs = (q == 3 * i ? 1.5 / l : q == 3 * j ? -1.5 / l : 0), bn = 0;
                foreach (int e in new[] { i, j }) { bs -= 0.25 * (c * bx[e, q] + s * by[e, q]); bn += 0.5 * (s * bx[e, q] - c * by[e, q]); }
                bx[k, q] = c * bs + s * bn; by[k, q] = s * bs - c * bn;
            }
        }
        double f = 1 - g - h; var dg = new[] { 1 - 4 * f, 4 * g - 1, 0, 4 * h, -4 * h, 4 * (f - g) }; var dh = new[] { 1 - 4 * f, 0, 4 * h - 1, 4 * g, 4 * (f - h), -4 * g };
        double y31 = y[2] - y[0], y12 = y[0] - y[1], x13 = x[0] - x[2], x21 = x[1] - x[0], a2 = 2 * area; var b = new double[3, 9];
        for (int k = 0; k < 6; k++)
        {
            double nx = (y31 * dg[k] + y12 * dh[k]) / a2, ny = (x13 * dg[k] + x21 * dh[k]) / a2;
            for (int q = 0; q < 9; q++) { b[0, q] += nx * bx[k, q]; b[1, q] += ny * by[k, q]; b[2, q] += ny * bx[k, q] + nx * by[k, q]; }
        }
        return b;
    }

    /// <summary>OPT: ngurtësia bazë (αb = 3/2) dhe ajo e lartë (β0 = (1 − 4ν²)/2), Felippa 2003.</summary>
    double[,] Membrane(double[] x, double[] y, double area, double t, out double[,] lm)
    {
        double x12 = x[0] - x[1], x23 = x[1] - x[2], x31 = x[2] - x[0], y12 = y[0] - y[1], y23 = y[1] - y[2], y31 = y[2] - y[0], x21 = -x12, x32 = -x23, x13 = -x31, y21 = -y12, y32 = -y23, y13 = -y31;
        const double ab = 1.5; double hh = t / 2; var e = Plane(E / (1 - Nu * Nu));
        var l = new double[9, 3]
        {
            { y23, 0, x32 }, { 0, x32, y23 }, { ab / 6 * y23 * (y13 - y21), ab / 6 * x32 * (x31 - x12), ab / 3 * (x31 * y13 - x12 * y21) },
            { y31, 0, x13 }, { 0, x13, y31 }, { ab / 6 * y31 * (y21 - y32), ab / 6 * x13 * (x12 - x23), ab / 3 * (x12 * y21 - x23 * y32) },
            { y12, 0, x21 }, { 0, x21, y12 }, { ab / 6 * y12 * (y32 - y13), ab / 6 * x21 * (x23 - x31), ab / 3 * (x23 * y32 - x31 * y13) },
        };
        for (int i = 0; i < 9; i++) for (int j = 0; j < 3; j++) l[i, j] *= hh; lm = l;
        var k = new double[9, 9]; double v = area * t; var le = Mul(l, e); for (int i = 0; i < 9; i++) for (int j = 0; j < 9; j++) k[i, j] = (le[i, 0] * l[j, 0] + le[i, 1] * l[j, 1] + le[i, 2] * l[j, 2]) / v;
        double l21 = x21 * x21 + y21 * y21, l32 = x32 * x32 + y32 * y32, l13 = x13 * x13 + y13 * y13, f4 = 1 / (4 * area * area);
        var te = new[,]
        {
            { f4 * y23 * y13 * l21, f4 * y31 * y21 * l32, f4 * y12 * y32 * l13 }, { f4 * x23 * x13 * l21, f4 * x31 * x21 * l32, f4 * x12 * x32 * l13 },
            { f4 * (y23 * x31 + x32 * y13) * l21, f4 * (y31 * x12 + x13 * y21) * l32, f4 * (y12 * x23 + x21 * y32) * l13 },
        };
        var en = Mul(Turn(te), Mul(e, te)); double[] b = { 0, 1, 2, 1, 0, 1, -1, -1, -1, -2 }; double c = 2 * area / 3;
        double[,] Q(params int[] i) => new[,] { { c * b[i[0]] / l21, c * b[i[1]] / l21, c * b[i[2]] / l21 }, { c * b[i[3]] / l32, c * b[i[4]] / l32, c * b[i[5]] / l32 }, { c * b[i[6]] / l13, c * b[i[7]] / l13, c * b[i[8]] / l13 } };
        double[,] Mean(double[,] p, double[,] q) { var m = new double[3, 3]; for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) m[i, j] = (p[i, j] + q[i, j]) / 2; return m; }
        var q1 = Q(1, 2, 3, 4, 5, 6, 7, 8, 9); var q2 = Q(9, 7, 8, 3, 1, 2, 6, 4, 5); var q3 = Q(5, 6, 4, 8, 9, 7, 2, 3, 1); var kt = new double[3, 3];
        foreach (var q in new[] { Mean(q1, q2), Mean(q2, q3), Mean(q3, q1) }) { var m = Mul(Turn(q), Mul(en, q)); for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) kt[i, j] += m[i, j]; }
        double a4 = 1 / (4 * area); var tu = new double[3, 9]; for (int i = 0; i < 3; i++) { tu[i, 0] = a4 * x32; tu[i, 1] = a4 * y32; tu[i, 3] = a4 * x13; tu[i, 4] = a4 * y13; tu[i, 6] = a4 * x21; tu[i, 7] = a4 * y21; tu[i, 3 * i + 2] += 1; }
        double b0 = Math.Max(0.5 * (1 - 4 * Nu * Nu), 0.01), fh = 0.75 * b0 * area * t; var kh = Mul(Turn(tu), Mul(kt, tu)); for (int i = 0; i < 9; i++) for (int j = 0; j < 9; j++) k[i, j] += fh * kh[i, j];
        return k;
    }

    static double[,] Mul(double[,] a, double[,] b) { int n = a.GetLength(0), m = b.GetLength(1), l = b.GetLength(0); var r = new double[n, m]; for (int i = 0; i < n; i++) for (int k = 0; k < l; k++) { double v = a[i, k]; if (v != 0) for (int j = 0; j < m; j++) r[i, j] += v * b[k, j]; } return r; }
    static double[,] Turn(double[,] a) { int n = a.GetLength(0), m = a.GetLength(1); var r = new double[m, n]; for (int i = 0; i < n; i++) for (int j = 0; j < m; j++) r[j, i] = a[i, j]; return r; }

    Force Inner(Tri t, double[] u)
    {
        var ax = new[] { t.X, t.Y, t.Z }; var ul = new double[18]; for (int b = 0; b < 6; b++) for (int i = 0; i < 3; i++) ul[b * 3 + i] = ax[i].X * u[t.Dof[b * 3]] + ax[i].Y * u[t.Dof[b * 3 + 1]] + ax[i].Z * u[t.Dof[b * 3 + 2]];
        var ub = new[] { ul[2], ul[3], ul[4], ul[8], ul[9], ul[10], ul[14], ul[15], ul[16] }; var um = new[] { ul[0], ul[1], ul[5], ul[6], ul[7], ul[11], ul[12], ul[13], ul[17] };
        var k = new double[3]; var e = new double[3]; for (int i = 0; i < 3; i++) for (int j = 0; j < 9; j++) { k[i] += t.Bb[i, j] * ub[j]; e[i] += t.Lm[j, i] * um[j] / (t.A * t.T); }
        double d = E * t.T * t.T * t.T / 12 / (1 - Nu * Nu), s = E * t.T / (1 - Nu * Nu);
        // β e përkul faqen e sipërme (z > 0) në tërheqje: shenja kthehet që pozitive të jetë faqja e poshtme
        return new(t.C, t.X, t.Y, t.Z, -d * (k[0] + Nu * k[1]), -d * (k[1] + Nu * k[0]), -d * (1 - Nu) / 2 * k[2], s * (e[0] + Nu * e[1]), s * (e[1] + Nu * e[0]), s * (1 - Nu) / 2 * e[2]);
    }
}
