using System.Text.Json.Serialization;
using Vk.Core.Analysis;
using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>Paraqitja e shkallës së re: një krah, dy në vijë, U, L (90°), me kënd çfarëdo, tre krahë rreth vrimës.</summary>
public enum StairShape { One, Line, U, L, Angle, Three }

/// <summary>Forma e sheshpushimit: drejt (cep i mprehtë), i thyer (cepat e prerë), me hark, me kënd (skaji ndjek murin), me dorë (polilinjë).</summary>
public enum LandForm { Straight, Cut, Arc, Skew, Free }

/// <summary>Sheshpushimi para një krahu.</summary>
public sealed class StairLand
{
    public LandForm Form { get; set; }
    /// <summary>Thellësia (mm); 0 = sa gjerësia e krahut.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double D { get; set; }
    /// <summary>I thyer: sa pritet cepi; me hark: rrezja (mm). 0 = vetë (40 % e gjerësisë; rrezja më e madhe që nxë).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double R { get; set; }
    /// <summary>Me kënd: sa gradë kthehet skaji i largët; + = më i thellë te krahu që vjen, − = te krahu që ikën.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Skew { get; set; }
    /// <summary>Largësitë nga cepi i brendshëm përgjatë krahut që vjen dhe atij që ikën (nga modeli); null = nga thellësia.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? A { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? B { get; set; }
    /// <summary>Me dorë: kontura me origjinë mesin e skajit të krahut që vjen, x sipas ngjitjes së tij.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<P2>? Poly { get; set; }
}

/// <summary>Një krah: ngritjet, gjerësia, shkelja dhe kthesa nga krahu para tij.</summary>
public sealed class StairLeg
{
    public int N { get; set; }
    public double W { get; set; } = 1200;
    public double G { get; set; } = 300;
    /// <summary>Kthesa nga krahu para tij (gradë, + = majtas); te krahu i parë 0.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Turn { get; set; }
    /// <summary>Vrima mes dy krahëve kur kthehen mbrapsht (U); në vijë: zhvendosja anash.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Gap { get; set; }
    /// <summary>Sheshpushimi para këtij krahu; null te i pari.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public StairLand? Land { get; set; }
}

/// <summary>Shkalla e një kati si parametra: nga ku nis, drejtimi, krahët dhe sheshpushimet. Prej saj dalin elementet e modelit.</summary>
public sealed class StairSpec
{
    public string Mark { get; set; } = "";
    /// <summary>Mesi i ngritjes së parë, dhe drejtimi i krahut të parë (gradë).</summary>
    public P2 At { get; set; }
    public double Angle { get; set; }
    /// <summary>Trashësia e pllakës së krahut dhe e sheshpushimit.</summary>
    public double T { get; set; } = 180;
    public double TLand { get; set; } = 180;
    public List<StairLeg> Legs { get; set; } = new();
    /// <summary>Soleta ku mbërrin shkalla hapet bashkë me të.</summary>
    public bool Hole { get; set; } = true;

    [JsonIgnore] public int N => Legs.Sum(l => l.N);
    [JsonIgnore] public double W => Legs.Count > 0 ? Legs[0].W : 0;
    [JsonIgnore] public double G => Legs.Count > 0 ? Legs[0].G : 0;

    public StairSpec Copy() => System.Text.Json.JsonSerializer.Deserialize<StairSpec>(System.Text.Json.JsonSerializer.Serialize(this, VkJson.Options), VkJson.Options)!;

    /// <summary>Merr krahët, nisjen dhe trashësitë e një tjetre.</summary>
    public void Take(StairSpec o) { At = o.At; Angle = o.Angle; T = o.T; TLand = o.TLand; Legs.Clear(); Legs.AddRange(o.Legs); }

    /// <summary>"U me pushim", "L", "me kënd 60°", "tre krahë" …</summary>
    [JsonIgnore] public string Shape
    {
        get
        {
            if (Legs.Count <= 1) return "një krah";
            double T(int i) => Math.Abs(StairPlan.Norm(Legs[i].Turn)); static string Deg(double a) => Num.F(a, "0.#") + "°";
            if (Legs.Count == 2) return T(1) switch { < 3 => "në vijë", > 177 => "U", > 87 and < 93 => "L", var a => $"me kënd {Deg(a)}" };
            if (Legs.Skip(1).All(l => Math.Abs(StairPlan.Norm(l.Turn)) < 3)) return $"{Legs.Count} krahë në vijë";
            return Legs.Count == 3 && T(1) is > 87 and < 93 && T(2) is > 87 and < 93 && Math.Sign(Legs[1].Turn) == Math.Sign(Legs[2].Turn) ? "tre krahë" : $"{Legs.Count} krahë ({string.Join(", ", Enumerable.Range(1, Legs.Count - 1).Select(i => Deg(T(i))))})";
        }
    }
}

/// <summary>Një kontroll gjatë vizatimit: "Sheshpushimi ≥ gjerësia · 120 ≥ 120 cm".</summary>
public sealed record StairCheck(string Name, string Value, bool Ok);

/// <summary>
/// Shkalla te plani (Urimi: "shkallën mund ti ndryshoj këndin, sheshpushimin mund ta bëj me kënd, të thyer, me hark"): gjeometria nga
/// parametrat, leximi i shkallës që është në model (edhe nga Revit-i), krahët e një kati si një e tërë, dhe hapja e soletës ku mbërrin.
/// </summary>
public static class StairPlan
{
    public sealed record Leg(P2 From, P2 To, P2 Dir, List<P2> Poly, int N, double W, double G);
    /// <summary>Sheshpushimi pas krahut <paramref name="After"/>: kontura dhe vija e ecjes nëpër të.</summary>
    public sealed record Land(List<P2> Poly, P2 A, P2 B, P2 Pivot, int After);
    public sealed class Layout
    {
        public List<Leg> Legs { get; } = new();
        public List<Land> Lands { get; } = new();
        /// <summary>Gjurma e gjithë shkallës me vrimën mes krahëve: hapja në soletën sipër.</summary>
        public List<P2> Foot { get; set; } = new();
    }

    const double Tol = 60;
    static double Rad(double d) => d * Math.PI / 180;
    /// <summary>Këndi në [−180, 180]; 180 dhe −180 mbeten të ndryshme (U që kthehet majtas ose djathtas).</summary>
    public static double Norm(double a) => Math.IEEERemainder(a, 360);
    static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");

    // ================================================================= gjeometria nga parametrat

    public static Layout Of(StairSpec s)
    {
        var res = new Layout(); var at = s.At; double a = s.Angle; var inner = new List<P2>(); double sum = 0; int side = 0; bool same = true;
        for (int i = 0; i < s.Legs.Count; i++)
        {
            var l = s.Legs[i]; double turn = i == 0 ? 0 : Norm(l.Turn); var d1 = new P2(Math.Cos(Rad(a)), Math.Sin(Rad(a)));
            if (i > 0)
            {
                var prev = s.Legs[i - 1]; var (land, f, ins) = Landing(at, d1, prev.W, l, turn); res.Lands.Add(land with { After = i - 1 }); inner.AddRange(ins);
                at = f; a += turn; sum += turn; d1 = new P2(Math.Cos(Rad(a)), Math.Sin(Rad(a)));
                if (Math.Abs(turn) >= 3) { int g = Math.Sign(turn); if (side == 0) side = g; else if (side != g) same = false; }
            }
            var to = at + d1 * (Math.Max(0, l.N - 1) * l.G); var n = d1.Perp * (l.W / 2);
            res.Legs.Add(new Leg(at, to, d1, new() { at - n, to - n, to + n, at + n }, l.N, l.W, l.G)); at = to;
        }
        if (res.Legs.Count == 0) return res;
        // vrima mes krahëve që kthehen mbrapsht (U, tre krahë) hyn te gjurma
        var parts = res.Legs.Where(l => l.N > 1).Select(l => Region2.Of(l.Poly)).Concat(res.Lands.Select(l => Region2.Of(l.Poly))).ToList();
        if (same && Math.Abs(sum) >= 170 && side != 0)
        {
            Leg f = res.Legs[0], b = res.Legs[^1]; P2 p0 = f.From + f.Dir.Perp * (side * f.W / 2), p1 = b.To + b.Dir.Perp * (side * b.W / 2);
            var fill = new List<P2> { p0 }; fill.AddRange(inner); fill.Add(p1);
            // krahë paralelë me gjatësi të ndryshme: vrima shkon deri te krahu më i gjatë, pa vijë të pjerrët
            if (f.Dir.Dot(b.Dir) < -0.98) { double k = (p1 - p0).Dot(f.Dir); if (k > 1) fill.Add(p1 - f.Dir * k); else if (k < -1) fill.Insert(0, p0 + f.Dir * k); }
            fill = Geo.Clean(fill); if (fill.Count > 2 && !PlanEdit.SelfCuts(fill) && Math.Abs(Geo.Area(fill)) > 1e3) parts.Add(Region2.Of(fill));
        }
        res.Foot = Outer(parts); return res;
    }

    static List<P2> Outer(List<Region2.Set> parts)
    {
        var l = Region2.Union(parts).Where(x => Geo.Area(x) > 1e4).OrderByDescending(x => Geo.Area(x)).FirstOrDefault();
        return l is null ? new() : Geo.Clean(l);
    }

    static P2 Cross(P2 p, P2 u, P2 q, P2 v) { double den = u.Cross(v); return Math.Abs(den) < 1e-9 ? p : p + u * ((q - p).Cross(v) / den); }

    /// <summary>
    /// Sheshpushimi nga skaji i krahut që vjen (mesi t, drejtimi d1, gjerësia w1) te krahu tjetër, dhe nisja e tij. Cepi i brendshëm është
    /// boshti i kthesës; vija e ecjes nëpër sheshpushim mbetet të paktën sa thellësia e tij.
    /// </summary>
    static (Land L, P2 F, List<P2> Inner) Landing(P2 t, P2 d1, double w1, StairLeg leg, double turn)
    {
        var land = leg.Land ?? new StairLand(); double s = turn < 0 ? -1 : 1, a = Math.Abs(turn), w2 = leg.W, D = land.D > 0 ? land.D : Math.Max(w1, w2);
        P2 n1 = d1.Perp * s, d2 = d1.Rot(Rad(turn)), n2 = d2.Perp * s, i1 = t + n1 * (w1 / 2), o1 = t - n1 * (w1 / 2), i2, o2, f, pivot;
        var inner = new List<P2> { i1 }; var outer = new List<P2>();
        if (a < 3) { f = t + d1 * D + d1.Perp * leg.Gap; i2 = f + n2 * (w2 / 2); o2 = f - n2 * (w2 / 2); pivot = t + d1 * (D / 2); }
        else if (a <= 135)
        {
            double k = Math.Tan(Rad(a) / 2), A = land.A ?? Math.Max(0, D / 2 - w1 / 2 * k), B = land.B ?? Math.Max(0, D / 2 - w2 / 2 * k);
            var c = i1 + d1 * A; i2 = c + d2 * B; o2 = i2 - n2 * w2; f = i2 - n2 * (w2 / 2); pivot = c; if (A > 1 && B > 1) inner.Add(c);
            var x = Cross(o1, d1, o2, d2); double t1 = (x - o1).Dot(d1), t2 = (o2 - x).Dot(d2);
            if (t1 <= 1.3 * D + 1 && t2 <= 1.3 * D + 1) outer.Add(x); else { outer.Add(o1 + d1 * D); outer.Add(o2 - d2 * D); }
        }
        else
        {
            double A = land.A ?? 0; i2 = i1 + n1 * Math.Max(0, leg.Gap) + d1 * A; o2 = i2 - n2 * w2; f = i2 - n2 * (w2 / 2); pivot = (i1 + i2) / 2;
            // krahët me gjatësi të ndryshme: shkallëza ndjek krahun më të shkurtër, vrima mbetet e hapur
            if (Math.Abs(A) > 1) inner.Add(A > 0 ? i1 + d1 * A : i2 + d1 * -A);
            outer.Add(o1 + d1 * (D + Math.Max(0, A))); outer.Add(o2 - d2 * (D + Math.Max(0, -A)));
        }
        inner.Add(i2);
        List<P2> poly;
        if (land.Form == LandForm.Free && land.Poly is { Count: > 2 } own) poly = own.Select(q => t + d1 * q.X + d1.Perp * q.Y).ToList();
        else
        {
            if (land.Form == LandForm.Skew && outer.Count > 0 && Math.Abs(land.Skew) > 0.05)
            {
                double tan = Math.Tan(Rad(Math.Clamp(Math.Abs(land.Skew), 0, 60)));
                if (land.Skew > 0) outer[0] += d1 * (tan * ((outer.Count > 1 ? outer[1] : o2) - outer[0]).Len);
                else outer[^1] += d2 * (-tan * ((outer.Count > 1 ? outer[0] : o1) - outer[^1]).Len);
            }
            poly = new() { o1 }; poly.AddRange(outer); poly.Add(o2); poly.Add(i2); for (int i = inner.Count - 2; i >= 0; i--) poly.Add(inner[i]);
            if (land.Form is LandForm.Cut or LandForm.Arc && outer.Count > 0) poly = Corners(poly, outer.Count, land, Math.Min(w1, w2));
        }
        poly = Geo.Clean(poly); if (Geo.Area(poly) < 0) poly.Reverse();
        return (new Land(poly, t, f, pivot, 0), f, inner);
    }

    /// <summary>Cepat e jashtëm (kulmet 1…n) të prerë ose me hark.</summary>
    static List<P2> Corners(List<P2> poly, int n, StairLand land, double w)
    {
        // sa mund të hiqet nga çdo brinjë: brinja mes dy cepave ndahet përgjysmë
        double Room(int i) => Math.Min((poly[i] - poly[i - 1]).Len / (i > 1 ? 2 : 1), (poly[i + 1] - poly[i]).Len / (i < n ? 2 : 1));
        if (land.Form == LandForm.Cut)
        {
            var res = new List<P2> { poly[0] };
            for (int i = 1; i <= n; i++) { double c = Math.Min(land.R > 0 ? land.R : 0.4 * w, Room(i)); res.Add(poly[i] + (poly[i - 1] - poly[i]).Unit * c); res.Add(poly[i] + (poly[i + 1] - poly[i]).Unit * c); }
            res.AddRange(poly.Skip(n + 1)); return res;
        }
        var k = new Contour(); foreach (var q in poly) k.N.Add(new Contour.Node { P = q });
        for (int i = n; i >= 1; i--)
        {
            P2 u = (poly[i] - poly[i - 1]).Unit, v = (poly[i + 1] - poly[i]).Unit; double turn = Math.Abs(Math.Atan2(u.Cross(v), u.Dot(v))); if (turn < 0.05) continue;
            double max = Room(i) / Math.Tan(turn / 2); k.Fillet(i, land.R > 0 ? Math.Min(land.R, max) : max);
        }
        return k.Points();
    }

    // ================================================================= shkalla e re

    /// <summary>Sa ngritje për një lartësi kati: rreth 16.5 cm secila, jo mbi 17.5.</summary>
    public static int Risers(double h, double r = 0) { if (r <= 0) r = 165; int n = Math.Max(2, (int)Math.Round(h / r)); while (h / n > 175 && r <= 175) n++; return n; }

    public static List<int> Split(StairShape s, int n) => s switch
    {
        StairShape.One => new() { n },
        StairShape.Three => new() { (int)Math.Round(n / 3.0), n - 2 * (int)Math.Round(n / 3.0), (int)Math.Round(n / 3.0) },
        _ => new() { (n + 1) / 2, n / 2 },
    };

    /// <summary>Parametrat e shkallës së re; <paramref name="turn"/> vlen te "me kënd", <paramref name="right"/> = kthehet djathtas.</summary>
    public static StairSpec New(StairShape shape, P2 at, double angle, int n, double w, double g, double t, StairLand? land = null, double turn = 60, double gap = 100, bool right = false)
    {
        var s = new StairSpec { At = at, Angle = angle, T = t, TLand = t }; double k = shape switch { StairShape.Line => 0, StairShape.U => 180, StairShape.Angle => Math.Abs(turn), _ => 90 } * (right ? -1 : 1); int i = 0;
        foreach (var c in Split(shape, n))
        {
            var l = new StairLeg { N = c, W = w, G = g }; if (i++ > 0) { l.Turn = k; l.Gap = shape is StairShape.U || Math.Abs(k) > 135 ? gap : 0; l.Land = new StairLand { Form = land?.Form ?? LandForm.Straight, D = land?.D ?? 0, R = land?.R ?? 0, Skew = land?.Skew ?? 0 }; }
            s.Legs.Add(l);
        }
        return s;
    }

    /// <summary>
    /// Shkalla brenda kutisë a–b (e kthyer me <paramref name="rot"/> gradë): nis te skaji i shkurtër pranë cepit të parë, sheshpushimi te skaji
    /// tjetër. Gjerësia e krahëve del nga kutia. "" kur u gjet, përndryshe arsyeja.
    /// </summary>
    public static (StairSpec? S, string Why) InBox(StairShape shape, P2 a, P2 b, double rot, int n, double g, double t, StairLand? land, double gap, bool across = false)
    {
        P2 u = new(Math.Cos(Rad(rot)), Math.Sin(Rad(rot))), v = u.Perp, d = b - a; double x = d.Dot(u), y = d.Dot(v); bool ax = (Math.Abs(x) >= Math.Abs(y)) != across;
        double L = Math.Abs(ax ? x : y), B = Math.Abs(ax ? y : x); P2 dir = (ax ? u * Math.Sign(x) : v * Math.Sign(y)), side = (ax ? v * Math.Sign(y) : u * Math.Sign(x)); if (L < 600 || B < 600) return (null, "");
        bool left = dir.Perp.Dot(side) > 0; double w = shape == StairShape.U ? (B - gap) / 2 : B; if (w < 700) return (null, $"kutia është e ngushtë: krahët dalin {Cm(w)} cm");
        if (shape is not (StairShape.One or StairShape.Line or StairShape.U)) shape = StairShape.U;
        var legs = Split(shape, n); double D = shape == StairShape.One ? 0 : land?.D > 0 ? land.D : w, run = shape == StairShape.U ? (legs.Max() - 1) * g : legs.Sum(c => (c - 1) * g), need = run + D;
        if (need > L + 1)
        {
            // pak e shkurtër: shkelja që nxë, kur mbetet shkelje e mirë
            int treads = shape == StairShape.U ? legs.Max() - 1 : legs.Sum(c => c - 1); double fit = Num.Down((L - D) / Math.Max(1, treads), 5);
            return (null, $"kutia është e shkurtër: duhen {Cm(need)} cm (tani {Cm(L)})" + (fit >= 270 && fit >= 0.88 * g ? $", ose shkelje g = {Cm(fit)} cm" : ""));
        }
        var s = New(shape, a + side * (w / 2) + dir * (shape == StairShape.One ? 0 : L - need), Math.Atan2(dir.Y, dir.X) * 180 / Math.PI, n, w, g, t, land, 180, gap, !left);
        foreach (var l in s.Legs) l.W = Math.Round(l.W, 1); return (s, "");
    }

    /// <summary>E njëjta shkallë për një lartësi tjetër kati: mbeten ngritjet kur dalin 15–18 cm, përndryshe ndahen përsëri.</summary>
    public static StairSpec Fit(StairSpec s, double h0, double h)
    {
        var c = Refit(s, h0, h); if (c.N != s.N) SetAnchor(c, Anchor(s)); return c;
    }

    /// <summary>Pika që mbetet në vend nga kati në kat: mbërritja te sheshpushimi (ai rri mbi trarin ose murin e vet), te shkalla pa kthesë nisja.</summary>
    public static P2 Anchor(StairSpec s) => s.At + Run(s);
    public static void SetAnchor(StairSpec s, P2 q) => s.At = q - Run(s);
    static P2 Run(StairSpec s) => s.Legs.Count < 2 || Math.Abs(Norm(s.Legs[1].Turn)) < 3 ? default : new P2(Math.Cos(Rad(s.Angle)), Math.Sin(Rad(s.Angle))) * (Math.Max(0, s.Legs[0].N - 1) * s.Legs[0].G);

    static StairSpec Refit(StairSpec s, double h0, double h)
    {
        var c = s.Copy(); int n = s.N; if (n < 1 || h < 200) return c; double r0 = h0 > 0 ? h0 / n : 165, r = h / n; if (Math.Abs(h - h0) < 1 || r is >= 150 and <= 180) return c;
        int m = Math.Max(c.Legs.Count, Risers(h, r0)); var by = c.Legs.Select(l => Math.Max(1, (int)Math.Round((double)l.N * m / n))).ToList(); by[^1] = Math.Max(1, m - by.Take(by.Count - 1).Sum());
        for (int i = 0; i < by.Count; i++) c.Legs[i].N = by[i]; return c;
    }

    // ================================================================= ndryshimet e shkallës

    /// <summary>Sheshpushimi pas një ndryshimi të krahëve: forma mbetet, kontura me dorë dhe largësitë e modelit rillogariten.</summary>
    static void Loose(StairLand? l) { if (l is null) return; l.A = l.B = null; l.Poly = null; if (l.Form == LandForm.Free) l.Form = LandForm.Straight; }

    /// <summary>Kthesa e krahut i (gradë). Krahu i parë: kthehet ai rreth sheshpushimit, të tjerët mbeten në vend.</summary>
    public static void SetTurn(StairSpec s, int i, double turn)
    {
        if (i <= 0 || i >= s.Legs.Count) return; double was = s.Legs[i].Turn; turn = Math.Round(Norm(turn), 2); if (Math.Abs(turn - was) < 0.01) return;
        s.Legs[i].Turn = turn; Loose(s.Legs[i].Land); if (Math.Abs(turn) < 3 && Math.Abs(was) >= 3 || Math.Abs(turn) > 135 && s.Legs[i].Gap <= 0) s.Legs[i].Gap = Math.Abs(turn) > 135 ? 100 : 0;
        if (i + 1 < s.Legs.Count && s.Legs[i + 1].Land is { Form: LandForm.Free } n) Loose(n);
    }

    public static void SetFirst(StairSpec s, double angle)
    {
        if (s.Legs.Count < 2) { s.Angle = Norm(angle); return; } var was = Of(s).Legs[1]; double d = Norm(angle - s.Angle); if (Math.Abs(d) < 0.01) return;
        s.Angle = Math.Round(Norm(angle), 2); SetTurn(s, 1, s.Legs[1].Turn - d); s.At += was.From - Of(s).Legs[1].From;
    }

    public static void SetDepth(StairSpec s, int i, double d) { if (i > 0 && i < s.Legs.Count && s.Legs[i].Land is { } l) { double a = Math.Abs(s.Legs[i].Turn); if (a <= 135) l.A = l.B = null; if (l.Form == LandForm.Free) Loose(l); l.D = Math.Round(d, 1); } }

    public static void SetWidth(StairSpec s, double w)
    {
        foreach (var l in s.Legs) { if (l.Land is { } ld) { if (Math.Abs(l.Turn) <= 135) ld.A = ld.B = null; if (ld.Form == LandForm.Free) Loose(ld); if (ld.D > 0 && Math.Abs(ld.D - l.W) < 1) ld.D = 0; if (ld.D > 0) ld.D = Math.Max(ld.D, w); } l.W = w; }
    }

    /// <summary>Forma e sheshpushimit para krahut i; "me dorë" merr konturën që ka tani.</summary>
    public static void SetForm(StairSpec s, int i, LandForm f, double r = 0, double skew = 0)
    {
        if (i <= 0 || i >= s.Legs.Count) return; var l = s.Legs[i].Land ??= new(); if (f == LandForm.Free) return; l.Poly = null; l.Form = f; l.R = f is LandForm.Cut or LandForm.Arc ? r : 0; l.Skew = f == LandForm.Skew ? (Math.Abs(skew) < 0.1 ? 15 : skew) : 0;
    }

    /// <summary>Ngritjet gjithsej, të ndara te krahët si ishin.</summary>
    public static void SetRisers(StairSpec s, int n)
    {
        int was = s.N; if (n < s.Legs.Count || n == was) return; var by = s.Legs.Select(l => Math.Max(1, (int)Math.Round((double)l.N * n / was))).ToList(); int d = n - by.Sum();
        for (int i = 0; d != 0; i = (i + 1) % by.Count) { if (d > 0) { by[i]++; d--; } else if (by[i] > 1) { by[i]--; d++; } } for (int i = 0; i < by.Count; i++) s.Legs[i].N = by[i];
    }

    /// <summary>E njëjta shkallë në një paraqitje tjetër (U → L …): mbeten nisja, drejtimi, ngritjet, gjerësia dhe shkelja.</summary>
    public static StairSpec Reshape(StairSpec s, StairShape shape, double turn = 60, bool? right = null)
    {
        var l = s.Legs.Skip(1).Select(x => x.Land).FirstOrDefault(x => x is not null); bool r = right ?? s.Legs.Count > 1 && s.Legs[1].Turn < 0; if (l is { Form: LandForm.Free }) l = new() { D = l.D };
        var c = New(shape, s.At, s.Angle, s.N, s.W, s.G, s.T, l is null ? null : new() { Form = l.Form, D = Math.Abs(l.D - s.W) < 1 ? 0 : l.D, R = l.R, Skew = l.Skew }, turn, s.Legs.Skip(1).Select(x => x.Gap).Where(g => g > 0).DefaultIfEmpty(100).First(), r);
        c.Mark = s.Mark; c.TLand = s.TLand; c.Hole = s.Hole; return c;
    }

    /// <summary>Paraqitja që ka shkalla; null kur nuk është një nga të gatshmet.</summary>
    public static StairShape? ShapeOf(StairSpec s) => s.Shape switch { "një krah" => StairShape.One, "në vijë" => StairShape.Line, "U" => StairShape.U, "L" => StairShape.L, "tre krahë" => StairShape.Three, _ => s.Legs.Count == 2 ? StairShape.Angle : null };

    /// <summary>Sa e gjurmës mbulohet nga soletat e kuotës (0…1): shkalla përsëritet te katet ku ka soletë.</summary>
    public static double Covered(VkProject p, double z, List<P2> foot) =>
        foot.Count < 3 ? 0 : p.Of(Cat.Slab).Where(s => s.Outline.Count > 2 && s.Role.Length == 0 && Math.Abs(s.Outline.Max(q => q.Z) - z) <= 200).Sum(s => Common(Ring(s.Outline), foot)) / Math.Abs(Geo.Area(foot));

    /// <summary>Ka tashmë një shkallë në këtë vend mes dy kuotave.</summary>
    public static bool Taken(VkProject p, double z0, double z1, List<P2> foot) =>
        p.Of(Cat.Stair).Any(e => e.Outline.Count > 2 && StairForms.IsFlight(e) && Lo(e) < z1 - 200 && Hi(e) > z0 + 200 && Geo.BoundsOf(Poly(e)).Overlaps(Geo.BoundsOf(foot)) && Common(Poly(e), foot) > 0.2 * Math.Abs(Geo.Area(Poly(e))));

    // ================================================================= shkalla e modelit

    static double Lo(Element e) => Math.Min(e.P1.Z, e.P2.Z);
    static double Hi(Element e) => Math.Max(e.P1.Z, e.P2.Z);
    static (P2 From, P2 To) Way(Element e) => e.P1.Z <= e.P2.Z ? (e.P1.XY, e.P2.XY) : (e.P2.XY, e.P1.XY);
    static List<P2> Poly(Element e) => Geo.Clean(e.Outline.Select(q => q.XY).ToList());

    /// <summary>Gjerësia e krahut, pingul me ngjitjen.</summary>
    public static double WidthOf(Element e) { var (a, b) = Way(e); var n = (b - a).Unit.Perp; var p = Poly(e).Select(q => q.Dot(n)).ToList(); return p.Max() - p.Min(); }

    static bool Touches(Element flight, Element land)
    {
        if (StairForms.Curved(flight)) return false;
        var (a, b) = Way(flight); var o = Poly(land); double z = Lo(land);
        return Math.Abs(Hi(flight) - z) < Tol && Near(o, b) || Math.Abs(Lo(flight) - z) < Tol && Near(o, a);
        static bool Near(List<P2> o, P2 q) => Geo.Inside(o, q) || Geo.DistToPoly(o, q) < 120;
    }

    /// <summary>Krahët dhe sheshpushimet e një kati që lidhen me këtë element, nga poshtë lart. Sheshpushimi në kuotën e një kati i ndan katet.</summary>
    public static List<Element> Group(VkProject p, Element e)
    {
        var all = p.Of(Cat.Stair).Where(x => x.Outline.Count >= 3).ToList(); var lv = p.Levels;
        bool Mid(Element l) => !StairForms.IsFlight(l) && !lv.Any(v => Math.Abs(v.Elev - Lo(l)) < Tol);
        var res = new List<Element> { e }; var todo = new Queue<Element>(new[] { e });
        while (todo.Count > 0)
        {
            var x = todo.Dequeue(); bool fl = StairForms.IsFlight(x); if (!fl && !Mid(x)) continue;
            foreach (var y in all.Where(y => !res.Contains(y) && StairForms.IsFlight(y) != fl && (fl ? Mid(y) && Touches(x, y) : Touches(y, x))).ToList()) { res.Add(y); todo.Enqueue(y); }
        }
        return res.OrderBy(Lo).ThenBy(x => StairForms.IsFlight(x) ? 1 : 0).ToList();
    }

    /// <summary>Të gjitha shkallët e projektit, kat për kat.</summary>
    public static List<List<Element>> Groups(VkProject p, IReadOnlySet<string>? only = null)
    {
        var res = new List<List<Element>>(); var seen = new HashSet<Element>();
        foreach (var e in p.Of(Cat.Stair).Where(e => e.Outline.Count >= 3 && (only is null || only.Contains(e.Id)))) if (!seen.Contains(e)) { var g = Group(p, e); foreach (var x in g) seen.Add(x); res.Add(g); }
        return res;
    }

    /// <summary>E njëjta shkallë në katet sipër dhe poshtë (nis në të njëjtin vend, me të njëjtin drejtim dhe po aq krahë), nga poshtë lart.</summary>
    public static List<List<Element>> Stack(VkProject p, Element e)
    {
        var g = Group(p, e); if (Read(g) is not { } s) return new() { g };
        var res = Groups(p).Where(x => x.Contains(e) || Read(x) is { } o && ((o.At - s.At).Len < 150 || (Anchor(o) - Anchor(s)).Len < 150) && Math.Abs(Norm(o.Angle - s.Angle)) < 1 && o.Legs.Count == s.Legs.Count
                                       && o.Legs.Zip(s.Legs).All(z => Math.Abs(Norm(z.First.Turn - z.Second.Turn)) < 1)).OrderBy(x => x.Min(Lo)).ToList();
        return res;
    }

    public static (double Z0, double Z1) Span(IReadOnlyList<Element> g) => (g.Min(Lo), g.Max(Hi));

    /// <summary>Parametrat e shkallës nga elementet e saj (edhe nga Revit-i); null te krahët me hark dhe spiralet.</summary>
    public static StairSpec? Read(IReadOnlyList<Element> g)
    {
        var fl = g.Where(StairForms.IsFlight).OrderBy(Lo).ToList(); if (fl.Count == 0 || fl.Any(StairForms.Curved)) return null;
        var lands = g.Where(e => !StairForms.IsFlight(e)).ToList(); var s = new StairSpec { Mark = fl[0].Mark, T = fl[0].B > 0 ? fl[0].B : 180 }; s.TLand = lands.FirstOrDefault()?.B is > 0 and var tl ? tl : s.T;
        P2 T = default, d1 = default; double w1 = 0;
        for (int i = 0; i < fl.Count; i++)
        {
            var e = fl[i]; var (from, to) = Way(e); double len = (to - from).Len; if (len < 1) return null; var d = (to - from) / len; var pr = Poly(e).Select(q => (q - from).Dot(d.Perp)).ToList();
            double w0 = pr.Min(), w = pr.Max() - w0; from += d.Perp * (w0 + w / 2); to += d.Perp * (w0 + w / 2);
            int n = e.Steps > 0 ? e.Steps : Math.Max(2, (int)Math.Round((Hi(e) - Lo(e)) / 170));
            var l = new StairLeg { N = n, W = Math.Round(w, 1), G = n > 1 ? Math.Round(len / (n - 1), 2) : 280 };
            if (i == 0) { s.At = from; s.Angle = Math.Atan2(d.Y, d.X) * 180 / Math.PI; }
            else
            {
                double turn = Norm(Math.Atan2(d1.Cross(d), d1.Dot(d)) * 180 / Math.PI); if (Math.Abs(turn) > 179.5) turn = 180;
                double side = turn == 180 ? ((from - T).Dot(d1.Perp) >= 0 ? 1 : -1) : turn < 0 ? -1 : 1; if (turn == 180) turn *= side; double a = Math.Abs(turn);
                l.Turn = Math.Abs(turn) < 0.05 ? 0 : Math.Round(turn, 2); P2 n1 = d1.Perp * side, n2 = d.Perp * side, i1 = T + n1 * (w1 / 2), i2 = from + n2 * (w / 2), v = i2 - i1;
                var el = lands.FirstOrDefault(x => Math.Abs(Lo(x) - Lo(e)) < Tol && Touches(e, x) && Touches(fl[i - 1], x)); var o = el is null ? new List<P2>() : Poly(el); var ld = new StairLand(); l.Land = ld;
                double deep = o.Count > 0 ? o.Max(q => (q - T).Dot(d1)) : w1;
                if (a < 3) { ld.D = Math.Round((from - T).Dot(d1), 1); l.Gap = Math.Round((from - T).Dot(d1.Perp), 1); }
                else if (a <= 135)
                {
                    double den = d1.Cross(d), A = v.Cross(d) / den, B = d1.Cross(v) / den, k = Math.Tan(Rad(a) / 2); ld.D = Math.Round(Math.Max(100, Math.Max(2 * (A + w1 / 2 * k), 2 * (B + w / 2 * k))), 1);
                    if (Math.Abs(Math.Max(0, ld.D / 2 - w1 / 2 * k) - A) > 1 || Math.Abs(Math.Max(0, ld.D / 2 - w / 2 * k) - B) > 1) { ld.A = Math.Round(A, 1); ld.B = Math.Round(B, 1); }
                }
                else { l.Gap = Math.Round(v.Dot(n1), 1); double A = v.Dot(d1); if (Math.Abs(A) > 1) ld.A = Math.Round(A, 1); ld.D = Math.Round(Math.Max(100, deep - Math.Max(0, A)), 1); }
                if (o.Count > 2)
                {
                    // thellësia: nga cepi i brendshëm, përndryshe (kthesë e mprehtë) gjerësia ose ajo e çdo brinje të konturës
                    var tries = a < 3 ? new List<double> { ld.D, Math.Max(w1, w) } : new List<double> { Math.Max(w1, w), ld.D }; P2 o1 = T - n1 * (w1 / 2), o2 = from - n2 * (w / 2);
                    for (int k = 0; k < o.Count; k++)
                    {
                        var e1 = o[(k + 1) % o.Count] - o[k]; if (e1.Len < 100) continue; double x1 = d1.Cross(e1), x2 = (d * -1).Cross(e1);
                        if (Math.Abs(x1) > 1) tries.Add(Math.Round((o[k] - o1).Cross(e1) / x1 - Math.Max(0, ld.A ?? 0), 1)); if (Math.Abs(x2) > 1) tries.Add(Math.Round((o[k] - o2).Cross(e1) / x2 - Math.Max(0, -(ld.A ?? 0)), 1));
                    }
                    tries = tries.Where(x => x is >= 100 and < 20000).Distinct().ToList(); double keep = ld.D; bool ok = false;
                    foreach (int pass in new[] { 0, 1, 2 }) foreach (double x in tries) { if (ok) break; if (a < 3 ? pass != 0 : pass == 0 && x < 0.99 * Math.Max(w1, w)) continue; ld.D = x; ok = Shape(ld, l, T, d1, w1, turn, o, pass == 1); }
                    if (!ok) { ld.D = keep; ld.Form = LandForm.Free; ld.Poly = o.Select(q => new P2(Math.Round((q - T).Dot(d1), 1), Math.Round((q - T).Dot(d1.Perp), 1))).ToList(); }
                }
            }
            s.Legs.Add(l); T = to; d1 = d; w1 = w;
        }
        return s;
    }

    /// <summary>Me thellësinë që ka <paramref name="ld"/>: cila formë jep konturën e sheshpushimit të modelit; false kur asnjëra.</summary>
    static bool Shape(StairLand ld, StairLeg leg, P2 t, P2 d1, double w1, double turn, List<P2> o, bool all)
    {
        bool Fits(LandForm f, double r = 0, double skew = 0) { ld.Form = f; ld.R = Math.Round(r, 1); ld.Skew = Math.Round(skew, 1); if (Same(Landing(t, d1, w1, leg, turn).L.Poly, o, 20)) return true; ld.Form = LandForm.Straight; ld.R = ld.Skew = 0; return false; }
        if (!all) return Fits(LandForm.Straight);
        var ideal = Landing(t, d1, w1, leg, turn).L.Poly;
        // cepat që mungojnë te modeli: sa larg tyre nis kontura e vërtetë
        var gone = ideal.Where(q => o.Min(x => (x - q).Len) > 25).Select(q => o.Min(x => (x - q).Len)).ToList();
        if (gone.Count > 0 && gone.All(x => Math.Abs(x - gone[0]) < 25) && Fits(LandForm.Cut, gone[0])) return true;
        if (Fits(LandForm.Arc)) return true; foreach (var r in Enumerable.Range(0, o.Count).Where(k => (o[(k + 1) % o.Count] - o[k]).Len < 400 && (o[(k + 2) % o.Count] - o[(k + 1) % o.Count]).Len < 400).Select(k => Contour.Circle(o[k], o[(k + 1) % o.Count], o[(k + 2) % o.Count])?.R ?? 0).Where(r => r is > 50 and < 20000).Select(r => Math.Round(r / 10) * 10).Distinct().Take(6)) if (Fits(LandForm.Arc, r)) return true;
        // skaji i pjerrët: sa zgjatet njëra faqe anësore përtej cepit të drejtë
        double s = turn < 0 ? -1 : 1; P2 d2 = d1.Rot(Rad(turn)), o1 = t - d1.Perp * (s * w1 / 2), f = Landing(t, d1, w1, leg, turn).F, o2 = f - d2.Perp * (s * leg.W / 2);
        P2 Far(List<P2> l, P2 a, P2 u) => l.Where(q => Math.Abs((q - a).Cross(u)) < 5).Append(a).MaxBy(q => (q - a).Dot(u)); P2 a0 = Far(ideal, o1, d1), b0 = Far(ideal, o2, d2 * -1); double L = (a0 - b0).Len;
        double more1 = (Far(o, o1, d1) - a0).Dot(d1), more2 = (Far(o, o2, d2 * -1) - b0).Dot(d2 * -1); double l1 = L > 5 ? L : (o2 - a0).Len, l2 = L > 5 ? L : (o1 - b0).Len;
        return more1 > 5 && Fits(LandForm.Skew, 0, Math.Atan(more1 / l1) * 180 / Math.PI) || more2 > 5 && Fits(LandForm.Skew, 0, -Math.Atan(more2 / l2) * 180 / Math.PI);
    }

    /// <summary>E njëjta shkallë: krahët dhe sheshpushimet bien mbi njëri-tjetrin.</summary>
    public static bool Alike(StairSpec a, StairSpec b)
    {
        Layout x = Of(a), y = Of(b); return x.Legs.Count == y.Legs.Count && x.Legs.Zip(y.Legs).All(z => z.First.N == z.Second.N && (z.First.From - z.Second.From).Len < 5 && (z.First.To - z.Second.To).Len < 5) && x.Lands.Zip(y.Lands).All(z => Same(z.First.Poly, z.Second.Poly, 5));
    }

    static bool Same(List<P2> a, List<P2> b, double tol) => a.Count > 2 && b.Count > 2 && Math.Abs(Math.Abs(Geo.Area(a)) - Math.Abs(Geo.Area(b))) < 0.02 * Math.Abs(Geo.Area(b)) && a.All(q => Geo.DistToPoly(b, q) < tol) && b.All(q => Geo.DistToPoly(a, q) < tol);

    // ================================================================= zbatimi te modeli

    /// <summary>
    /// Vendos shkallën e re (Kind "+shkallë") ose ndryshon atë që është (Kind "shkalla"): elementet e vjetra mbajnë id-të e tyre, që hekuri
    /// me dorë dhe forcat të mos humbin; krahët dhe sheshpushimet e tepërta hiqen.
    /// </summary>
    internal static void Apply(VkProject p, PlanOp op, PlanResult res, Func<Element, string> name)
    {
        if (op.Stair is not { Legs.Count: > 0 } s || op.Z is not { Count: > 0 } zs || zs[0].Length < 2) { res.Error = "mungojnë të dhënat e shkallës"; return; }
        if (s.Legs.Any(l => l.N < 1 || l.W < 500 || l.G < 100) || s.N < 2) { res.Error = "shkalla: krahu ka nevojë për të paktën një ngritje, gjerësi 50 cm dhe shkelje 10 cm"; return; }
        double z0 = zs[0][0], z1 = zs[0][1]; if (z1 - z0 < 300) { res.Error = "shkalla: lartësia e katit është nën 30 cm"; return; }
        var old = op.Kind == PlanKinds.Stair ? op.Ids.Select(id => p.Elements.FirstOrDefault(e => e.Id == id)).OfType<Element>().OrderBy(Lo).ToList() : new();
        if (op.Kind == PlanKinds.Stair && old.Count == 0) { res.Error = "shkalla nuk gjendet në model"; return; }
        var flights = new Queue<Element>(old.Where(StairForms.IsFlight)); var lands = new Queue<Element>(old.Where(e => !StairForms.IsFlight(e))); var ids = new Queue<string>((op.New ?? new()).Where(i => p.Elements.All(e => e.Id != i)));
        var l = Of(s); double r = (z1 - z0) / s.N, z = z0; Element? like = old.FirstOrDefault();
        for (int i = 0; i < l.Legs.Count; i++)
        {
            var g = l.Legs[i]; if (i > 0) { var ld = l.Lands[i - 1]; if (Take(lands, s.TLand) is not { } e) return; e.Steps = 0; e.P1 = At(ld.A, z); e.P2 = At(ld.B, z); e.Outline = ld.Poly.Select(q => At(q, z)).ToList(); Level(e, z, z); }
            double zt = i == l.Legs.Count - 1 ? z1 : z + g.N * r; if (Take(flights, s.T) is not { } f) return; double za = z;
            f.Steps = g.N; f.P1 = At(g.From, z); f.P2 = At(g.To, zt); f.Outline = g.Poly.Select(q => At(q, za)).ToList(); Level(f, z, zt); z = zt;
        }
        foreach (var e in flights.Concat(lands)) { p.Elements.Remove(e); res.Changed.Add(e.Id); }
        return;

        static P3 At(P2 q, double z) => new(Math.Round(q.X, 2), Math.Round(q.Y, 2), Math.Round(z, 2));
        void Level(Element e, double a, double b) { e.BaseLevel = p.LevelAt(a, e.P1.XY)?.Name ?? ""; e.TopLevel = p.LevelAt(b, e.P2.XY)?.Name ?? ""; }
        Element? Take(Queue<Element> q, double t)
        {
            if (!q.TryDequeue(out var e))
            {
                if (!ids.TryDequeue(out var id)) { res.Error = "shkalla: mungojnë id-të e elementeve të reja"; return null; }
                e = new Element { Id = id, Cat = Cat.Stair, Type = like?.Type ?? $"Shkallë monolite {Cm(t)}", Material = like?.Material ?? "" }; p.Elements.Add(e); if (like is null) res.Effects.AddIfNew(new PlanEffect(id, s.Mark, $"shkallë {s.Shape}, {s.N} ngritje", $"{Num.F(r / 10, "0.0")} / {Cm(s.G)} cm"));
            }
            if (Math.Abs(e.B - t) > 0.5) { if (e.B > 0) e.Type = System.Text.RegularExpressions.Regex.Replace(e.Type, $@"(?<![\d.,]){Cm(e.B)}(?![\d.,])", Cm(t)); e.B = t; }
            if (s.Mark.Length > 0) e.Mark = s.Mark; e.Path = null; e.Rebar.Clear(); res.Changed.Add(e.Id); return e;
        }
    }

    static void AddIfNew(this List<PlanEffect> l, PlanEffect e) { if (!l.Any(x => x.Name == e.Name && x.What == e.What && x.Value == e.Value)) l.Add(e); }

    /// <summary>Një shkallë e një kati me gjurmën e saj, para dhe pas ndryshimit.</summary>
    internal sealed record Shaft(string Key, double Z, List<P2> Foot, string Mark, string Id)
    {
        /// <summary>Për kë hapet soleta: "shkallën", "rampën" ose "pishinën".</summary>
        public string For { get; init; } = "shkallën"; public string Of => For switch { "rampën" => "rampës", "pishinën" => "pishinës", _ => "shkallës" }; public string From => For switch { "rampën" => "rampa", "pishinën" => "pishina", _ => "shkalla" };
    }

    /// <summary>Shkallët që kanë njërin nga elementet <paramref name="ids"/>.</summary>
    internal static List<Shaft> Shafts(VkProject p, IEnumerable<string> ids) => Groups(p, ids.ToHashSet()).Where(g => g.Any(StairForms.IsFlight)).Select(g =>
        new Shaft(string.Join(",", g.Select(e => e.Id).OrderBy(x => x, StringComparer.Ordinal)), Span(g).Z1, Read(g) is { } s ? Of(s).Foot : Outer(g.Select(e => Region2.Of(Poly(e))).ToList()), g[0].Mark, g[0].Id)).Where(x => x.Foot.Count > 2).ToList();

    /// <summary>
    /// Hapjet e soletave ndjekin shkallën: ajo e vendit të vjetër mbyllet, e reja hapet. Hapja e arkitektit që e mban tashmë shkallën mbetet.
    /// </summary>
    internal static void Holes(VkProject p, List<Shaft> was, List<Shaft> now, PlanResult res, Func<Element, string> name)
    {
        bool Twin(Shaft a, Shaft b) => Math.Abs(a.Z - b.Z) < Tol && Same(a.Foot, b.Foot, 5);
        var gone = was.Where(a => !now.Any(b => Twin(a, b))).ToList(); var come = now.Where(b => !was.Any(a => Twin(a, b))).ToList();
        foreach (var a in gone)
            foreach (var s in Slabs(a.Z))
            {
                if (s.Holes.Count == 0) continue; var cut = Region2.And(new[] { Region2.Of(Ring(s.Outline)) }, new[] { Region2.Of(a.Foot) }).Where(x => Geo.Area(x) > 5e4).ToList(); if (cut.Count == 0) continue;
                int n = s.Holes.RemoveAll(h => h.Count > 2 && cut.Any(c => Same(Ring(h), Geo.Clean(c), 25))); if (n > 0) { res.Changed.Add(s.Id); if (come.Count == 0) Say(s, $"hapja e {a.Of} mbyllet", ""); }
                else if (come.Count == 0 && s.Holes.Any(h => h.Count > 2 && Common(Ring(h), a.Foot) > 0.5 * Math.Abs(Geo.Area(a.Foot)))) Say(s, $"hapja mbetet, ka përmasa të tjera nga {a.From}", "");
            }
        foreach (var b in come)
            foreach (var s in Slabs(b.Z))
            {
                if (!Geo.BoundsOf(Ring(s.Outline)).Overlaps(Geo.BoundsOf(b.Foot))) continue; var body = Region2.Of(Ring(s.Outline)); double all = Math.Abs(Geo.Area(Ring(s.Outline)));
                foreach (var c in Region2.And(new[] { body }, new[] { Region2.Of(b.Foot) }).Where(x => Geo.Area(x) > 5e4).Select(x => Geo.Clean(x)).ToList())
                {
                    var hit = s.Holes.Where(h => h.Count > 2 && Common(Ring(h), c) > 1e4).ToList(); double open = hit.Sum(h => Common(Ring(h), c)), area = Math.Abs(Geo.Area(c));
                    if (open > 0.97 * area) continue;                                                                // hapja është tashmë aty
                    if (area > 0.95 * all) { Say(s, $"mbulohet e gjitha nga {b.From}", $"fshije soletën ose lëviz {b.For}", Impact.Bad); continue; }
                    var ring = hit.Count == 0 ? c : Outer(hit.Select(h => Region2.Of(Ring(h))).Append(Region2.Of(c)).ToList()); if (ring.Count < 3) continue;
                    foreach (var h in hit) s.Holes.Remove(h); double z = s.Outline.Max(q => q.Z); s.Holes.Add(ring.Select(q => new P3(Math.Round(q.X, 2), Math.Round(q.Y, 2), z)).ToList()); res.Changed.Add(s.Id);
                    var bb = Geo.BoundsOf(ring); Say(s, hit.Count > 0 ? $"hapja zgjerohet për {b.For}" : $"hapet për {b.For}", $"{Cm(bb.W)}×{Cm(bb.H)} cm");
                    foreach (var beam in p.Of(Cat.Beam).Where(e => Math.Abs(e.P1.Z - z) <= 650)) { int k = 0; for (int i = 1; i < 20; i++) if (Geo.Inside(ring, beam.P1.XY + (beam.P2.XY - beam.P1.XY) * (i / 20.0)) && Geo.DistToPoly(ring, beam.P1.XY + (beam.P2.XY - beam.P1.XY) * (i / 20.0)) > beam.B / 2) k++; if (k > 0) Say(beam, $"kalon mbi {b.For}", "", Impact.Bad); }
                }
            }
        List<Element> Slabs(double z) => p.Of(Cat.Slab).Where(s => s.Outline.Count > 2 && s.Role.Length == 0 && PlanSheet.KindOf(s) != SlabKind.Ramp && Math.Abs(s.Outline.Max(q => q.Z) - z) <= 200).ToList();
        void Say(Element e, string what, string value, Impact i = Impact.Info) => res.Effects.AddIfNew(new PlanEffect(e.Id, name(e), what, value, i));
    }

    /// <summary>Hapjet e soletave që janë pikërisht ato të <paramref name="l"/>.</summary>
    internal static HashSet<List<P3>> HolesOf(VkProject p, List<Shaft> l)
    {
        var res = new HashSet<List<P3>>(ReferenceEqualityComparer.Instance);
        foreach (var a in l)
            foreach (var s in p.Of(Cat.Slab).Where(s => s.Holes.Count > 0 && s.Outline.Count > 2 && s.Role.Length == 0 && Math.Abs(s.Outline.Max(q => q.Z) - a.Z) <= 200))
            {
                var cut = Region2.And(new[] { Region2.Of(Ring(s.Outline)) }, new[] { Region2.Of(a.Foot) }).Where(x => Geo.Area(x) > 5e4).Select(x => Geo.Clean(x)).ToList();
                foreach (var h in s.Holes.Where(h => h.Count > 2 && cut.Any(c => Same(Ring(h), c, 25)))) res.Add(h);
            }
        return res;
    }

    static List<P2> Ring(List<P3> l) => l.Select(q => q.XY).ToList();
    internal static double Common(List<P2> a, List<P2> b) => !Geo.BoundsOf(a).Overlaps(Geo.BoundsOf(b)) ? 0 : Region2.Area(Region2.And(new[] { Region2.Of(a) }, new[] { Region2.Of(b) }));

    /// <summary>Marka e shkallës së re: ajo e shkallës që ngrihet në të njëjtin vend, përndryshe numri i radhës (SHK1, SHK2 …).</summary>
    public static string NextMark(VkProject p, List<P2> foot)
    {
        var same = p.Of(Cat.Stair).Where(e => e.Mark.Length > 0 && e.Outline.Count > 2).FirstOrDefault(e => Common(Poly(e), foot) > 0.3 * Math.Abs(Geo.Area(Poly(e)))); if (same is not null) return same.Mark;
        var used = StairTowers.Marks(p).Values.ToHashSet(); int i = 1; while (used.Contains($"SHK{i}")) i++; return $"SHK{i}";
    }

    // ================================================================= kontrolli gjatë vizatimit

    /// <summary>Hapi, gjerësia, sheshpushimi, lartësia e lirë dhe përplasjet me kolonat e muret, për shkallën ndërmjet dy kuotave.</summary>
    public static List<StairCheck> Checks(VkProject p, StairSpec s, double z0, double z1, Func<Element, string> name)
    {
        var res = new List<StairCheck>(); if (s.N < 1) return res; var l = Of(s); double r = (z1 - z0) / s.N, g = s.G, step = 2 * r + g, w = s.Legs.Min(x => x.W);
        res.Add(new("2 × lartësia + shkelja", $"{Num.F(step / 10, "0.0")} · 60–65 cm", step is >= 595 and <= 655)); res.Add(new("Lartësia e ngritjes", $"{Num.F(r / 10, "0.0")} ≤ 17.5 cm", r <= 175.5));
        res.Add(new("Gjerësia e krahut", $"{Cm(w)} ≥ 120 cm", w >= 1199)); int most = s.Legs.Max(x => x.N); res.Add(new("Ngritje pa pushim", $"{most} ≤ 18", most <= 18));
        for (int i = 0; i < l.Lands.Count; i++) { double d = Depth(l, i), need = Math.Min(s.Legs[i].W, s.Legs[i + 1].W); res.Add(new(l.Lands.Count > 1 ? $"Sheshpushimi {i + 1} ≥ krahu" : "Sheshpushimi ≥ krahu", $"{Cm(d)} ≥ {Cm(need)} cm", d >= need - 5)); }
        double tv = s.T * Math.Sqrt(r * r + g * g) / g, head = z1 - z0 - tv; string under = "";
        if (Low(p, l, z0, z1, r) is { } low && low.Head < head) { head = Math.Max(0, low.Head); under = $" ({name(low.Beam)})"; }
        res.Add(new("Lartësia e lirë", $"{Num.F(head / 1000, "0.00")} ≥ 2.10 m{under}", head >= 2099));
        var hit = new List<string>(); foreach (var e in p.Elements.Where(e => e.Cat is Cat.Column or Cat.Wall && e.Role.Length == 0)) { double a = e.Cat == Cat.Wall ? Math.Min(e.P1.Z, e.P2.Z) : e.P1.Z, b = PlanLevel.Top(e); if (b < z0 + 100 || a > z1 - 100) continue; var o = PlanEl.Outline(e); if (Geo.BoundsOf(o).Overlaps(Geo.BoundsOf(l.Foot)) && Common(o, l.Foot) > 2e4 && !hit.Contains(name(e))) hit.Add(name(e)); }
        res.Add(new("Nuk përplaset", hit.Count == 0 ? "e lirë" : string.Join(", ", hit.Take(3)) + (hit.Count > 3 ? " …" : ""), hit.Count == 0)); return res;
    }

    /// <summary>Trari më i ulët mbi krahët dhe sheshpushimet: lartësia nga këmbëza deri te fundi i tij. Trarët nën këmbëz (mbështetjet) nuk numërohen.</summary>
    static (Element Beam, double Head)? Low(VkProject p, Layout l, double z0, double z1, double r)
    {
        var box = Geo.BoundsOf(l.Foot.Count > 2 ? l.Foot : l.Legs.SelectMany(x => x.Poly)); (Element Beam, double Head)? best = null; List<(P2 At, double Z)>? walk = null;
        foreach (var e in p.Of(Cat.Beam))
        {
            double top = Math.Max(e.P1.Z, e.P2.Z), low = Math.Min(e.P1.Z, e.P2.Z) - e.H; if (top < z0 + 300 || low > z1 + 100) continue; var o = PlanEl.Outline(e); if (o.Count < 3 || !Geo.BoundsOf(o).Overlaps(box)) continue;
            if (walk is null)
            {
                walk = new(); int n = 0; double[] across = { -0.45, -0.2, 0, 0.2, 0.45 };
                for (int i = 0; i < l.Legs.Count; i++)
                {
                    var f = l.Legs[i]; for (int k = 0; k < f.N - 1; k++) foreach (var a in across) walk.Add((f.From + f.Dir * (f.G * (k + 0.5)) + f.Dir.Perp * (a * f.W), z0 + r * (n + k + 1))); n += f.N; if (i >= l.Lands.Count) continue;
                    var ld = l.Lands[i].Poly; var b = Geo.BoundsOf(ld); for (int x = 0; x < 12; x++) for (int y = 0; y < 12; y++) { var q = new P2(b.MinX + b.W * (x + 0.5) / 12, b.MinY + b.H * (y + 0.5) / 12); if (Geo.Inside(ld, q)) walk.Add((q, z0 + r * n)); }
                }
            }
            foreach (var (q, z) in walk) if (top > z + 50 && Geo.Inside(o, q) && low - z is var h && (best is null || h < best.Value.Head)) best = (e, h);
        }
        return best;
    }

    /// <summary>Thellësia e sheshpushimit përgjatë ngjitjes: te mesi dhe te çereku i krahut që vjen dhe i atij që ikën, më e vogla, ose gjerësia e lirë rreth cepit të brendshëm. Kur krahët kthehen nën 135° matet vija e ecjes.</summary>
    static double Depth(Layout l, int i)
    {
        var ld = l.Lands[i]; Leg a = l.Legs[i], b = l.Legs[i + 1]; double turn = Math.Abs(Math.Atan2(a.Dir.Cross(b.Dir), a.Dir.Dot(b.Dir)));
        if (turn < 0.05) return (ld.B - ld.A).Dot(a.Dir);
        if (turn < 2.36) { var x = Cross(ld.A, a.Dir, ld.B, b.Dir); return (x - ld.A).Dot(a.Dir) + (ld.B - x).Dot(b.Dir); }
        double Ray(P2 o, P2 d) => PlanSheet.RayAll(ld.Poly, o + d * 1, d).Select(q => (q - o).Dot(d)).Where(t => t > 5).DefaultIfEmpty(0).Min();
        // te skaji me hark ose i thyer: sa larg cepit të brendshëm (rreth të cilit kthehet ecja) është skaji i jashtëm
        P2 inA = ld.A + a.Dir.Perp * (Math.Sign((ld.B - ld.A).Dot(a.Dir.Perp)) * a.W / 2), inB = ld.B + b.Dir.Perp * (Math.Sign((ld.A - ld.B).Dot(b.Dir.Perp)) * b.W / 2);
        bool Side(P2 q, P2 o, P2 d) => Math.Abs((q - o).Dot(d)) < 20; double Turn(P2 q) => ld.Poly.Select((s, k) => (S: s, E: ld.Poly[(k + 1) % ld.Poly.Count]))
            .Where(e => !(Side(e.S, ld.A, a.Dir) && Side(e.E, ld.A, a.Dir)) && !(Side(e.S, ld.B, b.Dir) && Side(e.E, ld.B, b.Dir)) && Geo.DistToSeg(inA, e.S, e.E) > 5 && Geo.DistToSeg(inB, e.S, e.E) > 5).Select(e => Geo.DistToSeg(q, e.S, e.E)).DefaultIfEmpty(0).Min();
        return Math.Max(Math.Min(Turn(inA), Turn(inB)), new[] { -0.25, 0, 0.25 }.SelectMany(k => new[] { Ray(ld.A + a.Dir.Perp * (k * a.W), a.Dir), Ray(ld.B + b.Dir.Perp * (k * b.W), b.Dir * -1) }).Min());
    }
}
