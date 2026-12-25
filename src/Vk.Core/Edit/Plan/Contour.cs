namespace Vk.Core.Edit;

/// <summary>
/// Kontura e mbyllur me vija dhe harqe, si polilinja e AutoCAD-it: te çdo kulm harku deri te kulmi tjetër, me kufizën tan(θ/4)
/// (+ = kundër orës, 0 = vijë). Modeli i mban harqet si pika të dendura; këtu ato njihen përsëri, prandaj ndryshohen njësoj edhe
/// harqet që vijnë nga Revit-i ose IFC-ja.
/// </summary>
public sealed class Contour
{
    public sealed class Node
    {
        public P2 P { get; set; }
        public double Bulge { get; set; }
        /// <summary>Pikat e brendshme të harkut siç erdhën; vlejnë derisa ndryshon ndonjë skaj ose harku.</summary>
        internal List<P2>? Raw; internal P2 A, B; internal double B0;
    }

    public List<Node> N { get; } = new();
    public int Count => N.Count;
    public P2 this[int i] => N[Mod(i)].P;
    int Mod(int i) => ((i % N.Count) + N.Count) % N.Count;

    /// <summary>Kthesa më e madhe mes dy kordave që ende lexohet si hark, dhe largësia e lejuar nga rrethi (mm).</summary>
    const double MaxTurn = 35 * Math.PI / 180, MinTurn = 0.15 * Math.PI / 180, Tol = 1.5;

    public static Contour Of(IReadOnlyList<P2> poly)
    {
        var c = new Contour(); int n = poly.Count; if (n < 3) { foreach (var q in poly) c.N.Add(new Node { P = q }); return c; }
        P2 At(int i) => poly[((i % n) + n) % n];
        double Turn(int i) { P2 u = At(i) - At(i - 1), v = At(i + 1) - At(i); return Math.Atan2(u.Cross(v), u.Dot(v)); }
        // sa kulme rresht pas i-së qëndrojnë në të njëjtin rreth; 0 = kjo brinjë është vijë
        int Run(int i)
        {
            double t = Turn(i + 1); if (Math.Abs(t) is < MinTurn or > MaxTurn) return 0;
            int len = 2; double sum = Math.Abs(t);
            while (len < n)
            {
                double t2 = Turn(i + len); if (Math.Abs(t2) is < MinTurn or > MaxTurn || Math.Sign(t2) != Math.Sign(t) || sum + Math.Abs(t2) > 5.5 || !Round(i, len + 1)) break;
                sum += Math.Abs(t2); len++;
            }
            return len >= 3 ? len : 0;
        }
        bool Round(int i, int len)
        {
            if (Circle(At(i), At(i + len / 2), At(i + len)) is not { } k) return false;
            for (int j = 1; j < len; j++) if (Math.Abs((At(i + j) - k.C).Len - k.R) > Tol) return false;
            return k.R < 5e5;
        }
        // nisja te një kulm i vërtetë: ku nuk vazhdon asnjë hark
        int start = Enumerable.Range(0, n).FirstOrDefault(i => { double t = Math.Abs(Turn(i)); return t is < MinTurn or > MaxTurn; }, -1);
        if (start < 0) start = Enumerable.Range(0, n).FirstOrDefault(i => Math.Sign(Turn(i)) != Math.Sign(Turn(i + 1)) || !Round(i - 1, 3), 0);
        for (int done = 0; done < n;)
        {
            int i = start + done, len = Math.Min(Run(i), n - done); if (len < 3) { c.N.Add(new Node { P = At(i) }); done++; continue; }
            if (done == 0 && len == n - 0 && n > 5) len = n / 2;   // rrethi i plotë: dy gjysma
            double b = BulgeOf(At(i), At(i + len), At(i + len / 2));
            c.N.Add(new Node { P = At(i), Bulge = b, B0 = b, A = At(i), B = At(i + len), Raw = Enumerable.Range(1, len - 1).Select(j => At(i + j)).ToList() });
            done += len;
        }
        return c;
    }

    /// <summary>Kontura si pika: harku i paprekur mban pikat e veta, harku i ndryshuar ndahet në korda me shigjetë rreth 2 mm.</summary>
    public List<P2> Points()
    {
        var res = new List<P2>();
        for (int i = 0; i < N.Count; i++)
        {
            var a = N[i]; var b = this[i + 1]; res.Add(a.P); if (a.Bulge == 0) continue;
            res.AddRange(a.Raw is { } raw && a.Bulge == a.B0 && (a.A - a.P).Len < 0.01 && (a.B - b).Len < 0.01 ? raw : Arc(a.P, b, a.Bulge));
        }
        return res;
    }

    // ================================================================= harku

    /// <summary>Pikat e brendshme të harkut a→b.</summary>
    public static List<P2> Arc(P2 a, P2 b, double bulge)
    {
        var res = new List<P2>(); double c = (b - a).Len; if (Math.Abs(bulge) < 1e-6 || c < 1) return res;
        double th = 4 * Math.Atan(bulge), r = RadiusOf(c, bulge); var o = CenterOf(a, b, bulge);
        double step = Math.Clamp(2 * Math.Acos(Math.Clamp(1 - 2 / r, -1, 1)), Math.PI / 180, 10 * Math.PI / 180);
        int n = Math.Max(4, (int)Math.Ceiling(Math.Abs(th) / step));
        for (int i = 1; i < n; i++) { var q = o + (a - o).Rot(th * i / n); res.Add(new P2(Math.Round(q.X, 1), Math.Round(q.Y, 1))); }
        return res;
    }

    public static double RadiusOf(double chord, double bulge) => chord * (1 + bulge * bulge) / (4 * Math.Abs(bulge));
    public static P2 CenterOf(P2 a, P2 b, double bulge) => (a + b) / 2 + (b - a).Perp * ((1 - bulge * bulge) / (4 * bulge));

    /// <summary>Harku a→b që kalon nga pika m.</summary>
    public static double BulgeOf(P2 a, P2 b, P2 m)
    {
        double t = Math.PI - Math.Abs(Math.Atan2((a - m).Cross(b - m), (a - m).Dot(b - m)));
        return Math.Tan(t / 2) * ((b - a).Cross(m - a) > 0 ? -1 : 1);
    }

    /// <summary>Harku me rreze r mbi kordën c (me shenjën e r); 0 kur rrezja është më e vogël se gjysma e kordës. "big" = më i madh se gjysmërrethi.</summary>
    public static double BulgeOf(double chord, double r, bool big = false)
    {
        double a = Math.Abs(r), h = chord / 2; if (a < h - 0.5 || chord < 1) return 0; double s = a - Math.Sqrt(Math.Max(0, a * a - h * h));
        return (big ? h / s : s / h) * Math.Sign(r);
    }

    public static (P2 C, double R)? Circle(P2 a, P2 b, P2 c)
    {
        P2 u = b - a, v = c - a; double d = 2 * u.Cross(v); if (Math.Abs(d) < 1e-3) return null;
        var o = new P2((v.Y * u.Dot(u) - u.Y * v.Dot(v)) / d, (u.X * v.Dot(v) - v.X * u.Dot(u)) / d); return (a + o, o.Len);
    }

    public double Chord(int i) => (this[i + 1] - this[i]).Len;
    public double Radius(int i) => N[Mod(i)].Bulge == 0 ? 0 : RadiusOf(Chord(i), N[Mod(i)].Bulge);
    /// <summary>Mesi i brinjës, mbi hark kur ajo është hark.</summary>
    public P2 Mid(int i) { P2 a = this[i], b = this[i + 1]; return (a + b) / 2 - (b - a).Perp * (N[Mod(i)].Bulge / 2); }

    // ================================================================= gjetja dhe ndryshimet

    public int NodeAt(P2 q, double tol = 100) { int i = Enumerable.Range(0, N.Count).MinBy(k => (N[k].P - q).Len); return (N[i].P - q).Len <= tol ? i : -1; }

    public int EdgeAt(P2 q, double tol = 100)
    {
        int best = -1; double d0 = tol;
        for (int i = 0; i < N.Count; i++)
        {
            var l = new List<P2> { this[i] }; if (N[i].Bulge != 0) l.AddRange(N[i].Raw ?? Arc(this[i], this[i + 1], N[i].Bulge)); l.Add(this[i + 1]);
            for (int k = 1; k < l.Count; k++) { double d = Geo.DistToSeg(q, l[k - 1], l[k]); if (d < d0) { d0 = d; best = i; } }
        }
        return best;
    }

    /// <summary>Hark me rreze r te kulmi mes dy vijave të drejta; "" kur u bë, përndryshe arsyeja.</summary>
    public string Fillet(int i, double r)
    {
        i = Mod(i); var p = N[Mod(i - 1)]; var v = N[i]; if (p.Bulge != 0 || v.Bulge != 0) return "kulmi ka tashmë një hark pranë: ndrysho rrezen e tij";
        P2 a = p.P - v.P, b = this[i + 1] - v.P; double turn = Math.Atan2((v.P - p.P).Cross(b), (v.P - p.P).Dot(b)); if (Math.Abs(turn) < 0.02) return "kulmi është pothuajse i drejtë";
        double t = r * Math.Tan(Math.Abs(turn) / 2), max = Math.Min(a.Len, b.Len);
        if (t > max + 0.5) return $"rrezja më e madhe këtu është {Num.F(Math.Floor(max / Math.Tan(Math.Abs(turn) / 2) / 10), "0")} cm";
        P2 q0 = v.P + a.Unit * t, q1 = v.P + b.Unit * t; double bulge = Math.Tan(turn / 4);
        bool all0 = a.Len - t < 1, all1 = b.Len - t < 1;
        if (all0) p.Bulge = bulge; else N[i] = new Node { P = q0, Bulge = bulge };
        if (all0) { if (all1) N.RemoveAt(i); else N[i] = new Node { P = q1 }; } else if (!all1) N.Insert(i + 1, new Node { P = q1 });
        return "";
    }

    /// <summary>Rrezja më e madhe që nxë kulmi (mm).</summary>
    public double MaxFillet(int i)
    {
        i = Mod(i); if (N[Mod(i - 1)].Bulge != 0 || N[i].Bulge != 0) return 0; P2 a = this[i - 1] - this[i], b = this[i + 1] - this[i];
        double turn = Math.PI - Math.Abs(Math.Atan2(a.Cross(b), a.Dot(b))); return turn < 0.02 ? 0 : Math.Min(a.Len, b.Len) / Math.Tan(turn / 2);
    }

    /// <summary>I njëjti hark te të gjitha kulmet që e nxënë.</summary>
    public Contour FilletAll(double r)
    {
        // brinja ndahet përgjysmë mes dy kulmeve të saj; nga fundi, që numrat e kulmeve të mbetur të mos ndryshojnë
        var use = Enumerable.Range(0, N.Count).Select(i => N[i].Bulge != 0 || N[Mod(i - 1)].Bulge != 0 || MaxFillet(i) is not (> 0 and var m) ? 0 : Math.Min(r, m / 2)).ToList();
        for (int i = use.Count - 1; i >= 0; i--) if (use[i] >= 10) Fillet(i, use[i]);
        return this;
    }

    /// <summary>Kulm i ri mes dy kulmeve; brinja (edhe harku) bëhet dy vija.</summary>
    public void Insert(int i, P2 q) { N[Mod(i)].Bulge = 0; N.Insert(Mod(i) + 1, new Node { P = q }); }
    /// <summary>Heq kulmin; brinja para tij shkon drejt te kulmi tjetër.</summary>
    public void Remove(int i) { i = Mod(i); N[Mod(i - 1)].Bulge = 0; N.RemoveAt(i); }
}
