using System.Globalization;

namespace Vk.Core.Rules;

/// <summary>Një shufër e prerjes me dorë: vendi si pjesë e gjysmë-bërthamës (−1 … 1 nga qendra) dhe Ø.</summary>
public sealed record HandDot(double U, double V, int Dia) { public P2 F => new(U, V); }

/// <summary>Një stafë e brendshme me dorë: "M" e mbyllur rreth shufrave (me radhë), "C" e hapur mes dy shufrave; kulmet = vendet e shufrave.</summary>
public sealed record HandTie(char Kind, IReadOnlyList<P2> At) { public bool Open => Kind == 'C'; }

/// <summary>
/// Prerja e kolonës e armuar me dorë te "Armimi" (Urimi: "mund te vizatoj hekura mund te shtoj stafa … ne vertikalet"): shufrat një nga
/// një dhe stafat e brendshme të vizatuara rreth tyre. Vendi i shufrës ruhet në pjesë të gjysmë-bërthamës, prandaj shufrat ndjekin
/// seksionin, mbulesën dhe Ø-në kur ato ndryshojnë; stafa tregon shufrat që mban, jo koordinata. Stafa e jashtme mbetet gjithmonë
/// (rregulli i Urimit: stafa të mbyllura; C-ja vetëm si shtesë).
/// Teksti te vk_manual.json: shufrat "20:-1/-1 0/-1 1/-1; 16:-1/0 1/0", stafat "M:-1/-1 0/-1 0/1 -1/1; C:0/-1 0/1", "-" = vetëm e jashtmja.
/// </summary>
public static class ColumnHand
{
    /// <summary>Çelësat e panelit (<see cref="Vk.Core.Edit.EditSession"/>) për prerjen me dorë dhe kufijtë e zonave.</summary>
    public const string KeyBars = "shufrat", KeyTies = "stafat vizatuar", KeyBot = "zona poshtë", KeyTop = "zona lart";
    /// <summary>Vetëm stafa e jashtme (të gjitha të brendshmet u hoqën me dorë).</summary>
    public const string OnlyOuter = "-";
    static readonly HashSet<string> Inner = new() { "brendshme", "rombike", "katror", "katrore", "C", "dore" };
    /// <summary>Stafa që mban konturin e prerjes (ose krahun, vrimën): nuk hiqet dhe nuk vizatohet me dorë.</summary>
    public static bool IsOuter(Hoop h) => !Inner.Contains(h.Kind);

    // ================================================================= teksti

    static string N(double x) => Math.Round(x, 4).ToString("0.####", CultureInfo.InvariantCulture) is "-0" ? "0" : Math.Round(x, 4).ToString("0.####", CultureInfo.InvariantCulture);
    static string Pt(P2 p) => $"{N(p.X)}/{N(p.Y)}";
    static P2? Pt(string s)
    {
        var k = s.Split('/');
        return k.Length == 2 && double.TryParse(k[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && double.TryParse(k[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
               && Math.Abs(x) <= 1.5 && Math.Abs(y) <= 1.5 ? new P2(x, y) : null;
    }

    public static string Write(IEnumerable<HandDot> dots) =>
        string.Join("; ", dots.GroupBy(d => d.Dia).OrderByDescending(g => g.Key).Select(g => $"{g.Key}:{string.Join(" ", g.Select(d => Pt(d.F)))}"));

    public static string Write(IEnumerable<HandTie> ties)
    {
        var t = string.Join("; ", ties.Select(x => $"{x.Kind}:{string.Join(" ", x.At.Select(Pt))}"));
        return t.Length == 0 ? OnlyOuter : t;
    }

    /// <summary>null kur teksti nuk kuptohet ose ka më pak se 4 shufra.</summary>
    public static List<HandDot>? Dots(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var res = new List<HandDot>();
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int i = part.IndexOf(':'); if (i < 0 || !int.TryParse(part[..i], out var d) || d is < 6 or > 50) return null;
            foreach (var s in part[(i + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries)) { if (Pt(s) is not { } p) return null; res.Add(new HandDot(p.X, p.Y, d)); }
        }
        return res.Count >= 4 ? res : null;
    }

    /// <summary>null = stafat i zgjedh programi; listë bosh = vetëm stafa e jashtme.</summary>
    public static List<HandTie>? Ties(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var res = new List<HandTie>(); if (text.Trim() == OnlyOuter) return res;
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.Length < 3 || part[1] != ':' || part[0] is not ('M' or 'C')) return null;
            var at = part[2..].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Pt).ToList();
            if (at.Any(p => p is null) || (part[0] == 'C' ? at.Count != 2 : at.Count < 3)) return null;
            res.Add(new HandTie(part[0], at.Select(p => p!.Value).ToList()));
        }
        return res;
    }

    // ================================================================= vendi

    static (P2 C, double X, double Y, List<List<P2>> Lines) Frame(Section s, double cover, int dst, double dia)
    {
        var lines = s.BarLines(cover + dst + dia / 2); var b = Geo.BoundsOf(lines[0]);
        return (b.Center, Math.Max(b.W / 2, 1), Math.Max(b.H / 2, 1), lines);
    }

    /// <summary>Vendi i shufrës në prerje (mm), i kapur te vija e shufrave: faqja e brendshme e stafës.</summary>
    public static P2 Place(Section s, P2 f, double dia, double cover, int dst)
    {
        var (c, x, y, lines) = Frame(s, cover, dst, dia); var p = c + new P2(f.X * x, f.Y * y); return Section.Nearest(lines, p);
    }

    /// <summary>Vendi si pjesë e gjysmë-bërthamës.</summary>
    public static P2 Rel(Section s, P2 at, double dia, double cover, int dst) { var (c, x, y, _) = Frame(s, cover, dst, dia); return new P2((at.X - c.X) / x, (at.Y - c.Y) / y); }

    /// <summary>Shufrat e tanishme të prerjes, si pikë e nisjes për ndryshimin me dorë.</summary>
    public static List<HandDot> DotsOf(Section s, SectionBars b, double cover, int dst) =>
        b.Pos.Select((p, k) => { var f = Rel(s, p, b.DiaOf(k), cover, dst); return new HandDot(Math.Round(f.X, 4), Math.Round(f.Y, 4), b.DiaOf(k)); }).ToList();

    /// <summary>Stafat e brendshme të tanishme si listë shufrash; stafa që nuk kap asnjë shufër lihet jashtë.</summary>
    public static List<HandTie> TiesOf(Section s, SectionBars b, double cover, int dst)
    {
        var dots = DotsOf(s, b, cover, dst);
        return b.Hoops.Select(h => Held(b, h, dst) is { Count: > 0 } at ? new HandTie(h.Open ? 'C' : 'M', at.Select(k => dots[k].F).ToList()) : null).OfType<HandTie>().ToList();
    }
    /// <summary>Shufrat (numrat te <see cref="SectionBars.Pos"/>) që mban stafa e brendshme, me radhën e saj; bosh = stafa e jashtme ose pa shufra.</summary>
    public static List<int> Held(SectionBars b, Hoop h, int dst)
    {
        var at = new List<int>(); if (IsOuter(h) || h.Round) return at; var c = h.Corners; int n = c.Count; double w0 = (b.Dia + dst) / 2.0;
        // qendra e shufrës brenda kulmit: me shufra afër njëra-tjetrës kulmi vetë mund të jetë më pranë fqinjës
        P2 Inside(int i)
        {
            if (h.Open) { var d = (c[^1] - c[0]).Unit; return c[i] + (i == 0 ? d : d * -1) * h.Bend + d.Perp * h.Bend; }
            var u = (c[i] - c[(i + n - 1) % n]).Unit; var v = (c[(i + 1) % n] - c[i]).Unit; double t = Math.Abs(u.Cross(v)); return t < 0.35 ? c[i] : c[i] + (v - u) * (w0 / t);
        }
        for (int i0 = 0; i0 < n; i0++)
        {
            var q = Inside(i0);
            int k = Enumerable.Range(0, b.Count).OrderBy(i => (b.Pos[i] - q).Len).First();
            if ((b.Pos[k] - q).Len <= (b.DiaOf(k) + dst) / 2.0 * Math.Sqrt(2) + 20 && !at.Contains(k)) at.Add(k);
        }
        return (h.Open ? at.Count == 2 : at.Count >= 3) ? at : new List<int>();
    }

    // ================================================================= stafat

    /// <summary>
    /// Stafa e mbyllur rreth shufrave (me radhën e klikimeve): çdo krah kalon nga jashtë shufrave me w; kulmi nuk del jashtë stafës së
    /// jashtme. Kur shufrat janë katër qoshet e një drejtkëndëshi, del drejtkëndësh i pastër.
    /// </summary>
    public static Hoop Closed(IReadOnlyList<(P2 At, double Dia)> bars, int dst, Section s, double cover)
    {
        var p = bars.Select(b => b.At).ToList(); if (Signed(p) < 0) { p.Reverse(); bars = bars.Reverse().ToList(); }
        var line = s.BarLines(cover + dst / 2.0); int n = p.Count; var res = new List<P2>();
        double W(int i) => (bars[(i + n) % n].Dia + dst) / 2;
        for (int i = 0; i < n; i++)
        {
            var a = p[(i - 1 + n) % n]; var b = p[i]; var c = p[(i + 1) % n]; var u = (b - a).Unit; var v = (c - b).Unit; double w = W(i);
            // krahët zhvendosen nga jashtë (brendësia majtas); kulmi = prerja e tyre, jo më larg se 1.6·w nga shufra
            var na = new P2(u.Y, -u.X); var nb = new P2(v.Y, -v.X); var m = na + nb; P2 q;
            if (m.Len < 1e-6) q = b + na * w; else { double k = w / Math.Max(m.Unit.Dot(na), 0.2); q = b + m.Unit * Math.Min(k, 1.6 * w); }
            if (!Section.Within(line, q)) q = Section.Nearest(line, q);
            res.Add(q);
        }
        return new Hoop("dore", res);
    }
    static double Signed(IReadOnlyList<P2> p) { double a = 0; for (int i = 0; i < p.Count; i++) a += p[i].Cross(p[(i + 1) % p.Count]); return a / 2; }

    /// <summary>Stafa e vizatuar rreth shufrave <paramref name="bars"/>.</summary>
    public static Hoop Build(HandTie t, IReadOnlyList<(P2 At, double Dia)> bars, int dst, Section s, double cover) =>
        t.Open ? Hoop.Tie(bars[0].At, bars[1].At, (Math.Max(bars[0].Dia, bars[1].Dia) + dst) / 2) with { Kind = "C" } : Closed(bars, dst, s, cover);

    /// <summary>Stafa kalon vetëm nëpër beton: jo jashtë prerjes (qoshet e brendshme të L, T, +) dhe jo nëpër boshllëk.</summary>
    public static bool InConcrete(Section s, Hoop h)
    {
        var c = h.Corners; int m = h.Open ? c.Count - 1 : c.Count;
        for (int i = 0; i < m; i++) if (!Clear(s, c[i], c[(i + 1) % c.Count])) return false;
        return true;
    }
    static bool Clear(Section s, P2 a, P2 b)
    {
        int n = Math.Max(2, (int)((b - a).Len / 20));
        for (int j = 0; j <= n; j++) { var q = a + (b - a) * (j / (double)n); if (!Geo.Inside(s.Outline, q) || s.Holes.Any(o => Geo.Inside(o, q))) return false; }
        return true;
    }

    // ================================================================= prerja

    /// <summary>
    /// Zbaton shufrat dhe stafat me dorë mbi armimin e programit <paramref name="b"/>. Stafa që nuk e gjen më shufrën e saj (p.sh. pas
    /// ndryshimit të numrit të shufrave) hiqet dhe shënohet te <paramref name="log"/>.
    /// </summary>
    public static SectionBars Apply(Section s, SectionBars b, string dots, string ties, double cover, Urim r, Action<string>? log = null)
    {
        if (s.Steel is not null || dots.Length == 0 && ties.Length == 0) return b;
        int dst = r.StirrupDia; var res = b;
        if (dots.Length > 0)
        {
            if (Dots(dots) is { } hd)
            {
                var pos = new List<P2>(); var dia = new List<int>();
                foreach (var d in hd) { var q = Place(s, d.F, d.Dia, cover, dst); if (pos.Any(x => (x - q).Len < 1)) continue; pos.Add(q); dia.Add(d.Dia); }
                int main = dia.GroupBy(x => x).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First().Key;
                res = new SectionBars(main, pos, b.Hoops) { Each = dia.All(x => x == main) ? null : dia, Hand = true };
                if (ties.Length == 0) res = res with { Hoops = Auto(s, res, cover, r) };
            }
            else log?.Invoke($"shufrat me dorë '{dots}' nuk kuptohen – u përdorën rregullat");
        }
        if (ties.Length > 0)
        {
            if (Ties(ties) is { } ht)
            {
                var hoops = res.Hoops.Where(IsOuter).ToList(); var (_, fx, fy, _) = Frame(s, cover, dst, res.Dia); int lost = 0;
                foreach (var t in ht)
                {
                    var got = new List<int>();
                    foreach (var f in t.At)
                    {
                        var q = Place(s, f, res.Dia, cover, dst); int k = Enumerable.Range(0, res.Count).OrderBy(i => (res.Pos[i] - q).Len).First();
                        if ((res.Pos[k] - q).Len <= Math.Max(30, 0.2 * Math.Min(fx, fy)) && !got.Contains(k)) got.Add(k);
                    }
                    if (got.Count != t.At.Count) { lost++; continue; }
                    hoops.Add(Build(t, got.Select(k => (res.Pos[k], (double)res.DiaOf(k))).ToList(), dst, s, cover));
                }
                if (lost > 0) log?.Invoke(lost == 1 ? "një stafë me dorë u hoq, sepse shufra e saj nuk është më" : $"{lost} stafa me dorë u hoqën, sepse shufrat e tyre nuk janë më");
                res = res with { Hoops = hoops };
            }
            else log?.Invoke($"stafat me dorë '{ties}' nuk kuptohen – u përdorën rregullat");
        }
        return res;
    }

    /// <summary>
    /// Stafat e brendshme që propozon programi për shufra të vendosura lirisht: çdo shufër që nuk mbahet lidhet me shoqen përballë (dy
    /// shufra fqinje me shoqe → stafë e mbyllur, njëra vetëm → C).
    /// </summary>
    public static List<Hoop> Auto(Section s, SectionBars b, double cover, Urim r)
    {
        int dst = r.StirrupDia; var hoops = b.Hoops.Where(IsOuter).ToList(); var bars = b.Pos.Select((p, k) => (At: p, Dia: (double)b.DiaOf(k))).ToList();
        bool Held(int k) => Restraint.IsHeld(bars[k].At, bars[k].Dia, hoops, dst);
        // shoqja përballë: shufra tjetër në drejtimin nga brenda, me zhvendosje anësore të vogël
        int Mate(int k)
        {
            var n = s.InwardNormal(bars[k].At, new P2(0, 1)); int best = -1; double len = double.MaxValue;
            for (int j = 0; j < bars.Count; j++) { if (j == k) continue; var v = bars[j].At - bars[k].At; double a = v.Dot(n), off = Math.Abs(v.Cross(n)); if (a > 60 && off <= Math.Max(40, 0.12 * a) && a + 3 * off < len && Clear(s, bars[k].At, bars[j].At)) { len = a + 3 * off; best = j; } }
            return best;
        }
        var order = Enumerable.Range(0, bars.Count).OrderBy(k => s.PerimeterParam(bars[k].At)).ToList();
        void Pair(int k, int k2) { var h = Closed(new[] { bars[k], bars[k2], bars[Mate(k2)], bars[Mate(k)] }, dst, s, cover); if (InConcrete(s, h)) hoops.Add(h); else { One(k); One(k2); } }
        void One(int k) { int m = Mate(k); hoops.Add(Hoop.Tie(bars[k].At, bars[m].At, (Math.Max(bars[k].Dia, bars[m].Dia) + dst) / 2)); }
        for (int i = 0; i < order.Count; i++)
        {
            // shufrat e lira radhazi në të njëjtën faqe lidhen simetrikisht: çifte nga skajet, në mes një çift ose një C
            var run = new List<int>();
            for (int j = i; j < order.Count; j++)
            {
                int k = order[j], m = Held(k) ? -1 : Mate(k); if (m < 0 || run.Contains(m) || run.Any(x => Mate(x) == m) || run.Count > 0 && s.InwardNormal(bars[run[0]].At).Dot(s.InwardNormal(bars[k].At)) < 0.95) break; run.Add(k);
            }
            if (run.Count == 0) continue; i += run.Count - 1;
            while (run.Count > 3) { Pair(run[0], run[1]); Pair(run[^2], run[^1]); run = run.Skip(2).Take(run.Count - 4).ToList(); }
            if (run.Count >= 2) Pair(run[0], run[^1]); if (run.Count is 1 or 3) One(run[run.Count / 2]);
        }
        return hoops;
    }
}
