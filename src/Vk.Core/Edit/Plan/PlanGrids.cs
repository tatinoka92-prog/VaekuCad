using System.Globalization;
using System.Text.RegularExpressions;
using Vk.Core.Analysis;

namespace Vk.Core.Edit;

/// <summary>Hapësirat e akseve si i shkruan inxhinieri: "6.00 6.00 5.00 6.00", "3×5.50", "2x6 5.5"; mbi 50 lexohen si cm (600 = 6.00 m).</summary>
public static class Spans
{
    static readonly Regex Mul = new(@"(\d+)\s*[x×*@]\s*(?=\d)", RegexOptions.IgnoreCase);

    /// <summary>Hapësirat në mm; Error thotë ç'nuk u lexua (null = në rregull).</summary>
    public static (List<double> Mm, string? Error) Parse(string text)
    {
        var res = new List<double>();
        // "6,00" është presje dhjetore; "6, 5" ose "6;5" ndan dy hapësira
        string t = Regex.Replace((text ?? "").Replace(';', ' '), @",(?=\s|$)", " "); t = Mul.Replace(t, "$1×");
        foreach (var w in t.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (w is "m" or "cm") continue;
            var p = w.Split('×'); int n = 1;
            if (p.Length > 2 || p.Length == 2 && (!int.TryParse(p[0], out n) || n is < 1 or > 99)) return (res, $"'{w}' nuk lexohet: shkruaj p.sh. 3×5.50");
            if (!double.TryParse(p[^1].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || !(v > 0)) return (res, $"'{w}' nuk lexohet: shkruaj metra, p.sh. 6.00 6.00 5.00");
            double mm = Math.Round(v >= 50 ? v * 10 : v * 1000, 1);
            if (mm < 300) return (res, $"{w}: hapësira është nën 30 cm"); if (mm > 50000) return (res, $"{w}: hapësira është mbi 50 m");
            for (int i = 0; i < n; i++) res.Add(mm);
        }
        return res.Count == 0 ? (res, "shkruaj të paktën një hapësirë, p.sh. 6.00") : res.Count > 200 ? (res, "mbi 200 hapësira") : (res, null);
    }

    /// <summary>Këndet mes rrezeve të një rrjete me hark, në gradë: "3×20" ose "15 20 15".</summary>
    public static (List<double> Deg, string? Error) Degrees(string text)
    {
        var res = new List<double>();
        foreach (var w in Mul.Replace((text ?? "").Replace(';', ' ').Replace("°", " "), "$1×").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var p = w.Split('×'); int n = 1; if (p.Length > 2 || p.Length == 2 && (!int.TryParse(p[0], out n) || n is < 1 or > 99) || !double.TryParse(p[^1].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || v is < 0.5 or > 180) return (res, $"'{w}' nuk lexohet: shkruaj gradë, p.sh. 3×20");
            for (int i = 0; i < n; i++) res.Add(v);
        }
        return res.Count == 0 ? (res, "shkruaj të paktën një kënd, p.sh. 20") : res.Sum() > 360.01 ? (res, "këndet bëjnë mbi 360°") : (res, null);
    }

    /// <summary>"6.00 6.00 5.00 6.00"; tre ose më shumë të njëjta njëra pas tjetrës: "3×5.50".</summary>
    public static string Text(IReadOnlyList<double> mm)
    {
        var s = new List<string>();
        for (int i = 0; i < mm.Count;)
        {
            int n = 1; while (i + n < mm.Count && Math.Abs(mm[i + n] - mm[i]) < 0.6) n++;
            string v = One(mm[i]); if (n > 2) s.Add($"{n}×{v}"); else s.AddRange(Enumerable.Repeat(v, n)); i += n;
        }
        return string.Join(" ", s);
    }
    static string One(double mm) => Num.F(mm / 1000, Math.Abs(mm / 10 - Math.Round(mm / 10)) < 0.01 ? "0.00" : "0.000");
}

/// <summary>Çfarë ndryshon te një aks: i ri, i fshirë, emri ose vendi.</summary>
public sealed class GridEdit
{
    /// <summary>Emri i tanishëm; te aksi i ri, emri i tij.</summary>
    public string Name { get; set; } = "";
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool New { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool Gone { get; set; }
    /// <summary>Emri i ri.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? To { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public P2? A { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public P2? B { get; set; }
    /// <summary>Qendra e aksit harkor.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public P2? C { get; set; }
    /// <summary>Kulla e aksit; null = e gjithë projektit.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? Tower { get; set; }
}

/// <summary>Akset paralele të një drejtimi, me radhë: "1–5 vertikale".</summary>
public sealed class GridFamily
{
    /// <summary>Drejtimi i vijave dhe ai në të cilin maten hapësirat (majtas → djathtas, poshtë → lart).</summary>
    public P2 U { get; init; }
    public P2 N { get; init; }
    public List<Grid> Axes { get; init; } = new();
    public string Tower { get; init; } = "";
    public double At(Grid g) => ((g.A + g.B) / 2).Dot(N);
    public List<double> Mm => Axes.Zip(Axes.Skip(1), (a, b) => At(b) - At(a)).ToList();
    /// <summary>"1–5".</summary>
    public string Names => Axes.Count == 1 ? Axes[0].Name : $"{Axes[0].Name}–{Axes[^1].Name}";
    /// <summary>"vertikale", "horizontale" ose "e kthyer 21.3°".</summary>
    public string Dir { get { if (Math.Abs(U.X) < 0.002) return "vertikale"; if (Math.Abs(U.Y) < 0.002) return "horizontale"; double a = Math.Atan2(U.Y, U.X) * 180 / Math.PI; if (a > 90) a -= 180; if (a <= -90) a += 180; return $"në {Num.F(a, "0.#")}°"; } }
}

/// <summary>Një rrjetë e re akesh: e drejtë, e kthyer me kënd ose me hark (rreze dhe harqe rreth një qendre).</summary>
public sealed class GridSet
{
    public bool Arc { get; set; }
    /// <summary>Kryqëzimi i parë i akseve; te harku qendra.</summary>
    public P2 O { get; set; }
    /// <summary>Këndi i rrjetës (gradë); te harku këndi i rrezes së parë.</summary>
    public double Angle { get; set; }
    /// <summary>Hapësirat e akseve "1, 2, 3 …" (sipas X të rrjetës); te harku hapësirat mes harqeve (mm).</summary>
    public List<double> X { get; set; } = new();
    /// <summary>Hapësirat e akseve "A, B, C …" (sipas Y të rrjetës); te harku këndet mes rrezeve (gradë).</summary>
    public List<double> Y { get; set; } = new();
    /// <summary>Te harku: rrezja e harkut të parë (mm).</summary>
    public double R { get; set; } = 10000;
    public string FirstX { get; set; } = "1";
    public string FirstY { get; set; } = "A";
}

/// <summary>
/// Akset e projektit që vizatohet nga fillimi (moduli "Modeli", hapi 1): hapësirat e shkruara, aksi i ri me dy pika, zhvendosja, emri dhe
/// fshirja kthehen në një ndryshim të planit (<see cref="PlanKinds.Grids"/>) me ↶ si të tjerët. Kolonat, trarët, muret dhe soletat e
/// ndjekin aksin e tyre kur kërkohet (<see cref="PlanOp.Follow"/>): ato mes dy akseve shtrihen ose shkurtohen.
/// </summary>
public static class PlanGrids
{
    /// <summary>Sa del aksi jashtë aksit të fundit që pret (mm).</summary>
    public const double Out = 2000;
    const double MinGap = 100;

    // ================================================================= leximi

    static P2 Dir(Grid g) { var u = (g.B - g.A).Unit; if (Math.Abs(u.Y) < 1e-6) return new(1, 0); if (Math.Abs(u.X) < 1e-6) return new(0, 1); return u.X < 0 ? u * -1 : u; }

    /// <summary>Grupet e akseve të drejta paralele, me rradhë: vertikalet, horizontalet, pastaj të kthyerat.</summary>
    public static List<GridFamily> Families(VkProject p, string? tower = null)
    {
        var res = new List<GridFamily>();
        foreach (var by in p.Grids.Where(g => g.C is null && (g.B - g.A).Len > 1 && (tower is null || g.Tower == tower)).GroupBy(g => g.Tower))
        {
            var rest = by.ToList();
            while (rest.Count > 0)
            {
                var u = Dir(rest[0]); var same = rest.Where(g => Math.Abs(Dir(g).Cross(u)) < 0.0035).ToList(); rest.RemoveAll(same.Contains);
                // hapësirat maten majtas → djathtas dhe poshtë → lart
                var n = u.Perp; if (n.X < -1e-6 && Math.Abs(n.X) >= Math.Abs(n.Y) || n.Y < 0 && Math.Abs(n.Y) > Math.Abs(n.X)) n = n * -1;
                res.Add(new GridFamily { U = u, N = n, Tower = by.Key, Axes = same.OrderBy(g => ((g.A + g.B) / 2).Dot(n)).ToList() });
            }
        }
        return res.OrderBy(f => f.Dir == "vertikale" ? 0 : f.Dir == "horizontale" ? 1 : 2).ToList();
    }

    /// <summary>Emri pas një tjetri: 1 → 2, A → B, Z → AA, 3' → 4', X2 → X3.</summary>
    public static string Next(string name)
    {
        var m = Regex.Match(name, @"^(.*?)(\d+)(\D*)$"); if (m.Success) return m.Groups[1].Value + (int.Parse(m.Groups[2].Value) + 1) + m.Groups[3].Value;
        m = Regex.Match(name, @"^([A-Z]+|[a-z]+)(.*)$"); if (!m.Success) return name + "1";
        var c = m.Groups[1].Value.ToCharArray(); char z = char.IsUpper(c[0]) ? 'Z' : 'z', a = char.IsUpper(c[0]) ? 'A' : 'a'; int i = c.Length - 1;
        while (i >= 0 && c[i] == z) c[i--] = a; if (i >= 0) c[i]++;
        return (i < 0 ? a.ToString() : "") + new string(c) + m.Groups[2].Value;
    }

    static string Free(string name, ISet<string> used) { int guard = 0; while (!used.Add(name) && guard++ < 2000) name = Next(name); return name; }

    /// <summary>
    /// Emri i lirë për një aks të ri në këtë drejtim: mes 3 dhe 4 "3'", përndryshe pas të fundit të grupit; pa grup i pari i lirë (1… vertikalet,
    /// A… horizontalet).
    /// </summary>
    static string NameFor(GridFamily? f, P2 u, double at, ISet<string> used)
    {
        if (f is null) return Free(Math.Abs(u.Y) > Math.Abs(u.X) ? "1" : "A", used); if (at < f.At(f.Axes[0]) || at > f.At(f.Axes[^1])) return Free(Next(f.Axes[^1].Name), used);
        string n = f.Axes.Last(g => f.At(g) <= at).Name + "'"; while (!used.Add(n)) n += "'"; return n;
    }

    /// <summary>Dy akse paralele që janë përballë njëri-tjetrit; në të njëjtën vijë, por larg (dy krahë të objektit), lejohen.</summary>
    static bool Along(GridFamily f, Grid a, Grid b) { (double, double) S(Grid g) { double x = g.A.Dot(f.U), y = g.B.Dot(f.U); return (Math.Min(x, y), Math.Max(x, y)); } var (a0, a1) = S(a); var (b0, b1) = S(b); return Math.Min(a1, b1) > Math.Max(a0, b0); }

    /// <summary>Aks paralel me <paramref name="g"/>, në largësinë <paramref name="mm"/> pas tij; te harku me rreze më të madhe.</summary>
    public static PlanOp? Beside(VkProject p, Grid g, double mm)
    {
        if (Math.Abs(mm) < MinGap) return null; var used = p.Grids.Where(x => x.Tower == g.Tower).Select(x => x.Name).ToHashSet(); string? t = g.Tower.Length > 0 ? g.Tower : null; GridEdit e;
        if (g.C is { } c) { double r = (g.A - c).Len + mm; if (r < 300) return null; e = new GridEdit { Name = Free(Next(g.Name), used), New = true, A = R(c + (g.A - c).Unit * r), B = R(c + (g.B - c).Unit * r), C = c, Tower = t }; }
        else { if (Families(p, g.Tower).FirstOrDefault(x => x.Axes.Contains(g)) is not { } f) return null; var d = f.N * mm; e = new GridEdit { Name = NameFor(f, f.U, f.At(g) + mm, used), New = true, A = R(g.A + d), B = R(g.B + d), Tower = t }; }
        return Op(p, new() { e }, false, $"+ aksi {e.Name}");
    }

    // ================================================================= ndryshimet

    /// <summary>
    /// Hapësirat e reja të një drejtimi: aksi i parë mbetet, të tjerët zhvendosen; hapësirat më shumë shtojnë akse, më pak heqin të fundit.
    /// Null = asgjë nuk ndryshon.
    /// </summary>
    public static PlanOp? SetSpans(VkProject p, GridFamily f, IReadOnlyList<double> mm, bool follow = true)
    {
        var l = new List<GridEdit>(); var used = p.Grids.Where(g => g.Tower == f.Tower).Select(g => g.Name).ToHashSet(); double at = f.At(f.Axes[0]); var o = f.Axes[0]; string last = f.Axes[^1].Name;
        for (int i = 0; i < Math.Max(mm.Count, f.Axes.Count - 1); i++)
        {
            if (i >= mm.Count) { l.Add(new GridEdit { Name = f.Axes[i + 1].Name, Gone = true, Tower = T(f) }); continue; }
            at += mm[i];
            if (i + 1 < f.Axes.Count) { var g = f.Axes[i + 1]; var d = f.N * (at - f.At(g)); if (d.Len > 0.5) l.Add(new GridEdit { Name = g.Name, A = R(g.A + d), B = R(g.B + d), Tower = T(f) }); }
            else { last = Free(Next(last), used); var d = f.N * (at - f.At(o)); l.Add(new GridEdit { Name = last, New = true, A = R(o.A + d), B = R(o.B + d), Tower = T(f) }); }
        }
        if (l.Count == 0) return null;
        return Op(p, l, follow, $"Akset {f.Names}: {Spans.Text(mm)} m");
    }
    static string? T(GridFamily f) => f.Tower.Length > 0 ? f.Tower : null;
    static P2 R(P2 v) => new(Math.Round(v.X, 1), Math.Round(v.Y, 1));

    /// <summary>Zhvendos një aks pingul me veten (mm sipas <see cref="GridFamily.N"/>).</summary>
    public static PlanOp? Move(VkProject p, Grid g, double by, bool follow = true)
    {
        if (Math.Abs(by) < 0.5) return null;
        if (g.C is { } c)
        {
            // harku: ndryshon rrezja
            double r = (g.A - c).Len + by; if (r < 300) return null;
            return Op(p, new() { new GridEdit { Name = g.Name, A = R(c + (g.A - c).Unit * r), B = R(c + (g.B - c).Unit * r), Tower = g.Tower.Length > 0 ? g.Tower : null } }, false, $"Aksi {g.Name}: R {Num.F(r / 1000, "0.00")} m");
        }
        if (Families(p).FirstOrDefault(x => x.Axes.Contains(g)) is not { } f) return null; var d = f.N * by;
        return Op(p, new() { new GridEdit { Name = g.Name, A = R(g.A + d), B = R(g.B + d), Tower = T(f) } }, follow, $"Aksi {g.Name} {(by < 0 ? "−" : "+")}{Num.F(Math.Abs(by) / 10, "0.#")} cm");
    }

    public static PlanOp? Rename(Grid g, string to)
    {
        to = to.Trim(); if (to.Length == 0 || to == g.Name) return null;
        return new PlanOp { Kind = PlanKinds.Grids, Grids = new() { new GridEdit { Name = g.Name, To = to, Tower = g.Tower.Length > 0 ? g.Tower : null } }, Text = $"Aksi {g.Name} quhet {to}" };
    }

    public static PlanOp Delete(VkProject p, Grid g) => Op(p, new() { new GridEdit { Name = g.Name, Gone = true, Tower = g.Tower.Length > 0 ? g.Tower : null } }, false, $"− aksi {g.Name}");

    /// <summary>
    /// Aks i ri me dy pika. Kur është paralel me një grup, merr emrin tjetër të tij; kur e pret grupi pingul, del 2 m jashtë akseve të fundit.
    /// </summary>
    public static PlanOp? Line(VkProject p, P2 a, P2 b, string? name = null, string tower = "")
    {
        if ((b - a).Len < 500) return null; var fam = Families(p, tower); var g = new Grid { A = a, B = b }; var u = Dir(g); if (u.Dot(b - a) < 0) (a, b) = (b, a);
        var f = fam.FirstOrDefault(x => Math.Abs(x.U.Cross(u)) < 0.0035); var used = p.Grids.Where(x => x.Tower == tower).Select(x => x.Name).ToHashSet();
        if (f is not null) { u = f.U; if (u.Dot(b - a) < 0) (a, b) = (b, a); b = a + u * (b - a).Dot(u); }
        // skajet: jashtë akseve pingul që e presin
        if (fam.FirstOrDefault(x => Math.Abs(x.U.Dot(u)) < 0.0035 && x.Axes.Count > 1) is { } across)
        {
            var ts = across.Axes.Select(x => (x.A - a).Dot(u)).ToList(); double lo = ts.Min() - Out, hi = ts.Max() + Out; if (hi > 0 && lo < (b - a).Dot(u)) { var o = a; a = o + u * lo; b = o + u * hi; }
        }
        string n = name is { Length: > 0 } ? name.Trim() : NameFor(f, u, f is null ? 0 : a.Dot(f.N), used);
        return Op(p, new() { new GridEdit { Name = n, New = true, A = R(a), B = R(b), Tower = tower.Length > 0 ? tower : null } }, false, $"+ aksi {n}");
    }

    /// <summary>Akset e një rrjete të re, me emra që nuk janë përdorur.</summary>
    public static List<Grid> Make(GridSet s, ISet<string>? used = null)
    {
        used ??= new HashSet<string>(); var res = new List<Grid>(); string n = s.FirstX;
        if (s.Arc)
        {
            // harqet (1, 2, 3 …) rreth qendrës dhe rrezet (A, B, C …)
            double r = s.R, a0 = s.Angle, sum = s.Y.Sum(), r1 = s.R + s.X.Sum();
            foreach (var x in new[] { 0.0 }.Concat(s.X)) { r += x; n = Free(n, used); P2 E(double deg) => s.O + new P2(r, 0).Rot(deg * Math.PI / 180); res.Add(new Grid { Name = n, A = R(E(a0)), B = R(E(a0 + sum)), C = s.O }); n = Next(n); }
            n = s.FirstY; double t = a0;
            foreach (var y in new[] { 0.0 }.Concat(s.Y)) { t += y; n = Free(n, used); var u = new P2(1, 0).Rot(t * Math.PI / 180); res.Add(new Grid { Name = n, A = R(s.O + u * Math.Max(0, s.R - Out)), B = R(s.O + u * (r1 + Out)) }); n = Next(n); }
            return res;
        }
        double w = s.X.Sum(), h = s.Y.Sum(), at = 0; P2 Q(double x, double y) => R(s.O + new P2(x, y).Rot(s.Angle * Math.PI / 180));
        foreach (var x in new[] { 0.0 }.Concat(s.X)) { at += x; n = Free(n, used); res.Add(new Grid { Name = n, A = Q(at, -Out), B = Q(at, h + Out) }); n = Next(n); }
        n = s.FirstY; at = 0;
        foreach (var y in new[] { 0.0 }.Concat(s.Y)) { at += y; n = Free(n, used); res.Add(new Grid { Name = n, A = Q(-Out, at), B = Q(w + Out, at) }); n = Next(n); }
        return res;
    }

    /// <summary>Rrjetë e re pranë asaj që ekziston.</summary>
    public static PlanOp Add(VkProject p, GridSet s, string tower = "")
    {
        var l = Make(s, p.Grids.Where(g => g.Tower == tower).Select(g => g.Name).ToHashSet());
        return new PlanOp { Kind = PlanKinds.Grids, Grids = l.Select(g => new GridEdit { Name = g.Name, New = true, A = g.A, B = g.B, C = g.C, Tower = tower.Length > 0 ? tower : null }).ToList(),
                            Text = $"+ rrjetë {(s.Arc ? "me hark" : Math.Abs(s.Angle) > 0.01 ? $"e kthyer {Num.F(s.Angle, "0.#")}°" : "e drejtë")}: {l.Count} akse" };
    }

    /// <summary>Ndryshimi me skajet e akseve pingul të përshtatura: aksi del njësoj jashtë aksit të fundit edhe pasi ai lëviz.</summary>
    static PlanOp Op(VkProject p, List<GridEdit> l, bool follow, string text)
    {
        var op = new PlanOp { Kind = PlanKinds.Grids, Grids = l, Follow = follow, Text = text }; var after = Changed(p, l, out _); if (after is null) return op;
        var was = Families(p); var now = Families(new VkProject { Grids = after });
        foreach (var f in was.Where(f => l.Any(e => f.Axes.Any(g => g.Name == e.Name && f.Tower == (e.Tower ?? "")) || e.New && e.A is { } a && e.B is { } b && f.Tower == (e.Tower ?? "") && Math.Abs((b - a).Unit.Cross(f.U)) < 0.0035)))
        {
            if (f.Axes.Count < 2 || now.FirstOrDefault(x => x.Tower == f.Tower && Math.Abs(x.U.Cross(f.U)) < 0.0035) is not { Axes.Count: > 1 } g) continue;
            double lo0 = f.At(f.Axes[0]), hi0 = f.At(f.Axes[^1]), lo1 = g.At(g.Axes[0]), hi1 = g.At(g.Axes[^1]); if (Math.Abs(lo0 - lo1) < 0.5 && Math.Abs(hi0 - hi1) < 0.5) continue;
            foreach (var c in was.Where(c => c.Tower == f.Tower && Math.Abs(c.U.Dot(f.U)) < 0.0035).SelectMany(c => c.Axes))
            {
                if (l.Any(e => e.Name == c.Name && (e.Tower ?? "") == c.Tower)) continue;
                double a = c.A.Dot(f.N), b = c.B.Dot(f.N); double End(double t) => Math.Abs(t - lo0) < 8000 && t < lo0 + 1 ? t + lo1 - lo0 : Math.Abs(t - hi0) < 8000 && t > hi0 - 1 ? t + hi1 - hi0 : t; double a1 = End(a), b1 = End(b);
                if (Math.Abs(a1 - a) + Math.Abs(b1 - b) > 0.5) op.Grids!.Add(new GridEdit { Name = c.Name, A = R(c.A + f.N * (a1 - a)), B = R(c.B + f.N * (b1 - b)), Tower = c.Tower.Length > 0 ? c.Tower : null });
            }
        }
        return op;
    }

    // ================================================================= zbatimi

    /// <summary>Akset pas ndryshimit (lista e re, akset e vjetra nuk preken); null dhe arsyeja kur nuk pranohet.</summary>
    static List<Grid>? Changed(VkProject p, List<GridEdit> edits, out string why)
    {
        var res = p.Grids.ToList(); why = "";
        foreach (var e in edits)
        {
            string t = e.Tower ?? ""; int i = res.FindIndex(g => g.Name == e.Name && g.Tower == t);
            if (e.New)
            {
                if (i >= 0) { why = $"aksi {e.Name} ekziston"; return null; } if (e.A is not { } a || e.B is not { } b || (b - a).Len < 100 && e.C is null) { why = $"aksi {e.Name} nuk ka gjatësi"; return null; }
                res.Add(new Grid { Name = e.Name, A = a, B = b, C = e.C, Tower = t }); continue;
            }
            if (i < 0) { why = $"aksi {e.Name} nuk gjendet"; return null; }
            if (e.Gone) { res.RemoveAt(i); continue; }
            string n = e.To ?? e.Name; if (n != e.Name && res.Any(g => g.Name == n && g.Tower == t)) { why = $"aksi {n} ekziston: zgjidh një emër tjetër"; return null; }
            res[i] = new Grid { Name = n, A = e.A ?? res[i].A, B = e.B ?? res[i].B, C = e.C ?? res[i].C, Tower = t };
        }
        return res;
    }

    internal static void Apply(VkProject p, PlanOp op, PlanResult res, Func<Element, string> name)
    {
        var edits = op.Grids ?? new(); if (edits.Count == 0) { res.Error = "asnjë aks nuk ndryshon"; return; }
        if (Changed(p, edits, out var why) is not { } next) { res.Error = why; return; }
        foreach (var f in Families(new VkProject { Grids = next }))
            for (int i = 1; i < f.Axes.Count; i++) if (f.At(f.Axes[i]) - f.At(f.Axes[i - 1]) < MinGap && Along(f, f.Axes[i], f.Axes[i - 1]) && edits.Any(e => (e.To ?? e.Name) == f.Axes[i].Name || (e.To ?? e.Name) == f.Axes[i - 1].Name)) { res.Error = $"akset {f.Axes[i - 1].Name} dhe {f.Axes[i].Name} bien në të njëjtin vend"; return; }
        var by = op.Follow ? Shifts(p, edits) : new(); p.Grids = next;
        foreach (var e in edits.Where(e => e.New)) res.Effects.Add(new PlanEffect("", $"Aksi {e.Name}", "i ri", ""));
        foreach (var e in edits.Where(e => e.Gone)) res.Effects.Add(new PlanEffect("", $"Aksi {e.Name}", "hiqet", ""));
        if (by.Count > 0) FollowAxes(p, by, res, name);
    }

    /// <summary>Zhvendosja e çdo aksi të një drejtimi që lëviz (edhe 0 për ata që mbeten), me radhë.</summary>
    static List<(P2 N, List<(double At, double D)> L, string Tower)> Shifts(VkProject p, List<GridEdit> edits)
    {
        var res = new List<(P2, List<(double, double)>, string)>();
        foreach (var f in Families(p))
        {
            var l = f.Axes.Select(g => { var e = edits.FirstOrDefault(e => !e.New && !e.Gone && e.Name == g.Name && (e.Tower ?? "") == g.Tower); double at = f.At(g); return (At: at, D: e is { A: { } a, B: { } b } ? ((a + b) / 2).Dot(f.N) - at : 0, Gone: edits.Any(e => e.Gone && e.Name == g.Name && (e.Tower ?? "") == g.Tower)); }).Where(x => !x.Gone).Select(x => (x.At, x.D)).ToList();
            if (l.Any(x => Math.Abs(x.D) > 0.5)) res.Add((f.N, l, f.Tower));
        }
        return res;
    }

    /// <summary>Sa lëviz një pikë: pranë aksit (deri 60 cm) njësoj me të, mes dy akseve në përpjesëtim, jashtë tyre si i fundit.</summary>
    static double At(List<(double At, double D)> l, double t)
    {
        if (t <= l[0].At) return l[0].D; if (t >= l[^1].At) return l[^1].D;
        int i = 0; while (i + 2 < l.Count && t > l[i + 1].At) i++; var (a, da) = l[i]; var (b, db) = l[i + 1]; double m = Math.Min(600, 0.3 * (b - a));
        return t < a + m ? da : t > b - m ? db : da + (db - da) * (t - a - m) / (b - a - 2 * m);
    }

    static void FollowAxes(VkProject p, List<(P2 N, List<(double At, double D)> L, string Tower)> by, PlanResult res, Func<Element, string> name)
    {
        P2 D(P2 q, string tower) { var v = new P2(0, 0); foreach (var (n, l, t) in by) if (t == tower || t.Length == 0) v += n * At(l, q.Dot(n)); return v; }
        var stair = new Dictionary<Element, P2>();
        foreach (var g in StairPlan.Groups(p)) { var c = Geo.BoundsOf(g.SelectMany(e => e.Outline.Count > 2 ? e.Outline.Select(x => x.XY) : new[] { e.P1.XY, e.P2.XY })).Center; foreach (var e in g) stair[e] = c; }
        PlanLoads.Move(p, (q, _) => q + D(q, p.TowerAt(q)?.Name ?? ""));
        var count = new Dictionary<Cat, int>();
        foreach (var e in p.Elements)
        {
            string tw = p.TowerOf(e)?.Name ?? ""; P3 M(P3 q) { var d = D(q.XY, tw); return new P3(q.X + d.X, q.Y + d.Y, q.Z); }
            void Rigid(P2 at) { var d = D(at, tw); P3 S(P3 q) => new(q.X + d.X, q.Y + d.Y, q.Z); e.P1 = S(e.P1); e.P2 = S(e.P2); e.Outline = e.Outline.Select(S).ToList(); e.Holes = e.Holes.Select(h => h.Select(S).ToList()).ToList(); e.Path = e.Path?.Select(S).ToList(); }
            var b0 = (e.P1, e.P2, e.Outline.Count > 0 ? e.Outline[0] : default, e.Outline.Count > 0 ? e.Outline[^1] : default);
            if (stair.TryGetValue(e, out var c)) Rigid(c);
            else if (e.Cat == Cat.Column) { if ((e.P2.XY - e.P1.XY).Len < 1 || e.Outline.Count > 0) Rigid(e.P1.XY); else { e.P1 = M(e.P1); e.P2 = M(e.P2); } }
            else if (e.Outline.Count > 2)
            {
                e.P1 = M(e.P1); e.P2 = M(e.P2); e.Outline = e.Outline.Select(M).ToList(); e.Path = e.Path?.Select(M).ToList();
                e.Holes = e.Holes.Select(h => { var d = D(Geo.BoundsOf(h.Select(x => x.XY)).Center, tw); return h.Select(q => new P3(q.X + d.X, q.Y + d.Y, q.Z)).ToList(); }).ToList();
            }
            else { e.P1 = M(e.P1); e.P2 = M(e.P2); e.Path = e.Path?.Select(M).ToList(); }
            if (b0 == (e.P1, e.P2, e.Outline.Count > 0 ? e.Outline[0] : default, e.Outline.Count > 0 ? e.Outline[^1] : default)) continue;
            res.Changed.Add(e.Id); count[e.Cat] = count.GetValueOrDefault(e.Cat) + 1;
        }
        foreach (var (k, n) in count) res.Effects.Add(new PlanEffect("", k switch { Cat.Column => "Kolonat", Cat.Beam => "Trarët", Cat.Wall => "Muret", Cat.Slab => "Soletat", Cat.Foundation => "Themelet", Cat.Stair => "Shkallët", _ => "Elemente" }, "ndjekin aksin", $"{n}"));
    }
}
