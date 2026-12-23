using Vk.Core.Rules;

namespace Vk.Core.Analysis;

public enum SupportKind { Column, Wall, Beam, None }

/// <summary>Mbështetja e trarit përgjatë linjës: kolonë, mur pingul ose tra më i lartë (mbështetje e tërthortë).</summary>
public sealed class BeamSupport
{
    /// <summary>Pozita e aksit të mbështetjes përgjatë linjës (mm nga fillimi A).</summary>
    public double S { get; init; }
    /// <summary>Gjerësia e mbështetjes përgjatë linjës (mm).</summary>
    public double W { get; init; }
    public SupportKind Kind { get; init; }
    /// <summary>Aksi që kalon nga mbështetja (bosh kur s'ka).</summary>
    public string Grid { get; set; } = "";
    public Element? El { get; init; }
    public double Lo => S - W / 2;
    public double Hi => S + W / 2;
    /// <summary>Zonat kritike të EC8 vetëm te kolonat dhe muret (nyjet e kornizës), jo te trau mbi tra.</summary>
    public bool Critical => Kind is SupportKind.Column or SupportKind.Wall;
}

/// <summary>Hekuri i nevojshëm (mm²) i një hapësire: sipër/poshtë te I (majtas), M (mesi), J (djathtas) dhe stafat Asw/s (mm²/m).</summary>
public sealed record SpanReq(double TopI, double TopM, double TopJ, double BotI, double BotM, double BotJ, double Shear, bool Known)
{
    public static readonly SpanReq None = new(0, 0, 0, 0, 0, 0, 0, false);
}

/// <summary>Një hapësirë e trarit ndërmjet dy mbështetjeve (ose konsoli me skaj të lirë).</summary>
public sealed class BeamSpan
{
    public int I { get; init; }
    /// <summary>Mbështetja majtas / djathtas; null = skaj i lirë (konsol).</summary>
    public BeamSupport? Left { get; init; }
    public BeamSupport? Right { get; init; }
    /// <summary>Kufijtë aks–aks (te skaji i lirë: fundi i trarit).</summary>
    public double S0 { get; init; }
    public double S1 { get; init; }
    /// <summary>Faqet e mbështetjeve (drita e hapësirës).</summary>
    public double Face0 => Left?.Hi ?? S0;
    public double Face1 => Right?.Lo ?? S1;
    public double B { get; init; }
    public double H { get; init; }
    public Element El { get; init; } = null!;
    public SpanReq Req { get; set; } = SpanReq.None;
    public bool Cantilever => Left is null || Right is null;
    public double L => S1 - S0;
    public double Ln => Face1 - Face0;
    public double Mid => (Face0 + Face1) / 2;
    public string Label(string mark) => $"{mark}-{I + 1}";
}

/// <summary>
/// Linja e trarit (rigeli): trarët kolinearë në të njëjtin nivel, të bashkuar nëpër mbështetjet e tyre.
/// Koordinata s matet nga A përgjatë U; z është kuota absolute.
/// </summary>
public sealed class BeamLine
{
    public string Id { get; set; } = "";
    public string Mark { get; set; } = "";
    /// <summary>Aksi i linjës (p.sh. "A" ose "3"); bosh kur linja nuk bie mbi aks.</summary>
    public string Axis { get; set; } = "";
    public string Level { get; set; } = "";
    /// <summary>Kuota e sipërme e trarit.</summary>
    public double Z { get; init; }
    public P2 A { get; init; }
    public P2 U { get; init; }
    public P2 V => U.Perp;
    /// <summary>Skajet e trarit (s): te mbështetja fundore deri te faqja e jashtme e saj, te skaji i lirë fundi i elementit.</summary>
    public double S0 { get; set; }
    public double S1 { get; set; }
    public List<Element> Elements { get; } = new();
    public List<BeamSupport> Supports { get; } = new();
    public List<BeamSpan> Spans { get; } = new();
    /// <summary>Pozitat ku mbështeten trarë të tjerë mbi këtë (varëset, EC2 9.2.5): s dhe gjerësia e trarit sekondar.</summary>
    public List<(double S, double B, BeamLine Line)> Carried { get; } = new();

    public P3 At(double s, double v, double z) => new(A.X + U.X * s + V.X * v, A.Y + U.Y * s + V.Y * v, z);
    public double SOf(P3 q) => (q.XY - A).Dot(U);
    public double VOf(P3 q) => (q.XY - A).Dot(V);
    public IEnumerable<RebarSet> Rebar => Elements.SelectMany(e => e.Rebar);
    public double Length => S1 - S0;
    public double Hmax => Spans.Count == 0 ? 0 : Spans.Max(x => x.H);
    /// <summary>Emërtimi i shtrirjes: "A: 1–4" (aksi i linjës dhe akset e mbështetjeve fundore).</summary>
    public string Where
    {
        get
        {
            var g = Supports.Where(x => x.Grid.Length > 0).Select(x => x.Grid).ToList();
            string span = g.Count >= 2 ? $"{g[0]}–{g[^1]}" : g.Count == 1 ? g[0] : "";
            return Axis.Length > 0 ? (span.Length > 0 ? $"Aksi {Axis}, {span}" : $"Aksi {Axis}") : span;
        }
    }
    public BeamSpan SpanAt(double s) => Spans.FirstOrDefault(x => s >= x.S0 - 1 && s <= x.S1 + 1) ?? (s < S0 + Length / 2 ? Spans[0] : Spans[^1]);
}

/// <summary>Trarë identikë (gjeometri dhe armim) në disa kate: një fletë, "n copë".</summary>
public sealed class BeamGroup
{
    public List<BeamLine> Lines { get; } = new();
    public BeamLine Rep => Lines[0];
    public string Mark => Rep.Mark;
    public int Count => Lines.Count;
    public List<Position> Positions { get; } = new();
}

public static class Beams
{
    const double ZTol = 60, OffTol = 80, GapMax = 1000;

    /// <summary>Kuota e majës së murit (si te Walls).</summary>
    static double WallTop(VkProject p, Element e)
    {
        var lv = p.Levels.Select(l => l.Elev).OrderBy(z => z).ToList();
        double z0 = e.P1.Z;
        return e.H > 0 ? z0 + e.H : p.Levels.FirstOrDefault(l => l.Name == e.TopLevel)?.Elev ?? lv.FirstOrDefault(z => z > z0 + 100, z0 + 3000);
    }

    /// <summary>Konturi i kolonës në plan (koordinata globale) në majë të saj.</summary>
    public static List<P2> ColumnFootprint(Element c)
    {
        var sec = Section.Of(c);
        var pts = sec.Kind == ShapeKind.Circle ? Geo.CirclePts(sec.Center, sec.D / 2, 36) : sec.Outline.ToList();
        return pts.Select(q => q.Rot(c.Angle) + c.P2.XY).ToList();
    }

    static List<P2> WallFootprint(Element w)
    {
        var a = w.P1.XY; var b = w.P2.XY; var n = (b - a).Unit.Perp * (w.B / 2);
        return new() { a - n, b - n, b + n, a + n };
    }

    sealed record Item(Element E, P2 D, double Off, double T0, double T1, double Z);

    static Item ItemOf(Element b)
    {
        var d = (b.P2.XY - b.P1.XY).Unit;
        if (d.X < -1e-9 || (Math.Abs(d.X) <= 1e-9 && d.Y < 0)) d = d * -1;
        double t0 = b.P1.XY.Dot(d), t1 = b.P2.XY.Dot(d);
        return new Item(b, d, b.P1.XY.Dot(d.Perp), Math.Min(t0, t1), Math.Max(t0, t1), Math.Max(b.P1.Z, b.P2.Z));
    }

    /// <summary>Linjat e trarëve horizontalë të projektit, me mbështetjet dhe hapësirat.</summary>
    public static List<BeamLine> Lines(VkProject p)
    {
        var beams = p.Of(Cat.Beam).Where(b => Math.Abs(b.P1.Z - b.P2.Z) < 50 && (b.P2.XY - b.P1.XY).Len > 100).Select(ItemOf).ToList();
        var cols = p.Of(Cat.Column).ToList();
        var used = new HashSet<Element>();
        var res = new List<BeamLine>();
        foreach (var it in beams.OrderBy(x => x.Z).ThenBy(x => Math.Round(Math.Atan2(x.D.Y, x.D.X), 3)).ThenBy(x => x.Off).ThenBy(x => x.T0))
        {
            if (used.Contains(it.E)) continue;
            var col = beams.Where(o => !used.Contains(o.E) && Math.Abs(o.Z - it.Z) < ZTol && Math.Abs(o.D.Cross(it.D)) < 0.02 && Math.Abs(o.Off - it.Off) < OffTol)
                           .OrderBy(o => o.T0).ToList();
            var chain = new List<Item>();
            double end = double.MinValue;
            void Flush()
            {
                if (chain.Count == 0) return;
                res.Add(Build(p, chain, cols));
                foreach (var c in chain) used.Add(c.E);
                chain = new List<Item>();
            }
            foreach (var o in col)
            {
                if (chain.Count > 0 && o.T0 > end + 50)
                {
                    // boshllëk: bashkohen vetëm kur kolona e mbush boshllëkun
                    double gm = (end + o.T0) / 2;
                    var pm = it.D * gm + it.D.Perp * it.Off;
                    bool bridged = o.T0 - end <= GapMax && cols.Any(c => Math.Abs(c.P2.Z - it.Z) <= 150 && Geo.Inside(ColumnFootprint(c), pm));
                    if (!bridged) Flush();
                }
                chain.Add(o);
                end = Math.Max(chain.Count == 1 ? o.T1 : end, o.T1);
            }
            Flush();
        }
        // mbështetjet te trarët (sekondarët mbi primarët) dhe varëset
        foreach (var ln in res) BeamSupports(p, ln, res);
        foreach (var ln in res) Finish(p, ln);
        int k = 1;
        foreach (var ln in res.OrderBy(x => x.Z).ThenBy(x => x.Axis, NaturalComparer.Instance)) ln.Id = $"BL{k++}";
        return res.OrderBy(x => x.Z).ThenBy(x => x.Id, NaturalComparer.Instance).ToList();
    }

    static BeamLine Build(VkProject p, List<Item> chain, List<Element> cols)
    {
        var d = chain[0].D; double off = chain.Average(x => x.Off);
        double t0 = chain.Min(x => x.T0), t1 = chain.Max(x => x.T1);
        var a = d * t0 + d.Perp * off;
        var ln = new BeamLine { Z = chain.Max(x => x.Z), A = a, U = d, S0 = 0, S1 = t1 - t0 };
        ln.Elements.AddRange(chain.Select(x => x.E));
        double bmax = chain.Max(x => x.E.B);
        // kolonat poshtë trarit
        foreach (var c in cols)
        {
            if (Math.Abs(c.P2.Z - ln.Z) > 150) continue;
            AddSupport(ln, ColumnFootprint(c), SupportKind.Column, c, bmax);
        }
        // muret pingule (jo ato përgjatë trarit)
        foreach (var w in p.Of(Cat.Wall))
        {
            if (Math.Abs(WallTop(p, w) - ln.Z) > 150) continue;
            var wd = (w.P2.XY - w.P1.XY).Unit;
            if (Math.Abs(wd.Dot(d)) > 0.5) continue;
            AddSupport(ln, WallFootprint(w), SupportKind.Wall, w, bmax);
        }
        // aksi i linjës
        foreach (var g in p.Grids)
        {
            var gd = (g.B - g.A); if (gd.Len < 1) continue;
            if (Math.Abs(gd.Unit.Cross(d)) > 0.02) continue;
            if (Math.Abs((a - g.A).Dot(gd.Unit.Perp)) <= 300) { ln.Axis = g.Name; break; }
        }
        ln.Level = p.LevelAt(ln.Z, 150)?.Name ?? Num.Level(ln.Z);
        return ln;
    }

    static void AddSupport(BeamLine ln, List<P2> poly, SupportKind kind, Element el, double bw)
    {
        var sv = poly.Select(q => (S: (q - ln.A).Dot(ln.U), V: (q - ln.A).Dot(ln.V))).ToList();
        if (sv.Min(x => x.V) > bw / 2 - 1 || sv.Max(x => x.V) < -bw / 2 + 1) return;
        double s0 = sv.Min(x => x.S), s1 = sv.Max(x => x.S);
        if (s1 < ln.S0 - 100 || s0 > ln.S1 + 100) return;
        if (ln.Supports.Any(x => x.Lo < s1 - 1 && x.Hi > s0 + 1)) return;   // e mbuluar nga një tjetër
        ln.Supports.Add(new BeamSupport { S = (s0 + s1) / 2, W = s1 - s0, Kind = kind, El = el });
    }

    /// <summary>Trarët tërthor: skaji i linjës mbi tra (sekondar mbi primar) ose tra më i lartë në mes.</summary>
    static void BeamSupports(VkProject p, BeamLine ln, List<BeamLine> all)
    {
        foreach (var o in all)
        {
            if (o == ln || Math.Abs(o.Z - ln.Z) > ZTol || Math.Abs(o.U.Dot(ln.U)) > 0.5) continue;
            // pika e prerjes së dy akseve
            double den = ln.U.Cross(o.U);
            if (Math.Abs(den) < 1e-6) continue;
            double s = (o.A - ln.A).Cross(o.U) / den, t = (o.A - ln.A).Cross(ln.U) / den;
            double ob = o.Elements.Max(x => x.B);
            if (t < o.S0 - ob || t > o.S1 + ob) continue;
            if (s < ln.S0 - ob || s > ln.S1 + ob) continue;
            if (ln.Supports.Any(x => s >= x.Lo - 50 && s <= x.Hi + 50)) continue;   // te kolona
            double wsup = ob / Math.Max(Math.Abs(den), 0.5);
            double h = ln.Elements.Max(x => x.H), oh = o.Elements.Max(x => x.H);
            bool atEnd = s <= ln.S0 + wsup / 2 + 300 || s >= ln.S1 - wsup / 2 - 300;
            if (!atEnd && oh < h + 50) continue;
            var oe = o.Elements.OrderBy(x => ((x.P1.XY + x.P2.XY) * 0.5 - (o.A + o.U * t)).Len).First();
            ln.Supports.Add(new BeamSupport { S = s, W = wsup, Kind = SupportKind.Beam, El = oe });
            o.Carried.Add((t, ln.Elements.Max(x => x.B), ln));
        }
    }

    static void Finish(VkProject p, BeamLine ln)
    {
        ln.Supports.Sort((x, y) => x.S.CompareTo(y.S));
        foreach (var sp in ln.Supports)
        {
            // aksi tërthor që kalon nga mbështetja
            foreach (var g in p.Grids)
            {
                var gd = g.B - g.A; if (gd.Len < 1) continue;
                double den = ln.U.Cross(gd.Unit);
                if (Math.Abs(den) < 0.3) continue;
                double s = (g.A - ln.A).Cross(gd.Unit) / den;
                if (Math.Abs(s - sp.S) <= Math.Max(300, sp.W / 2)) { sp.Grid = g.Name; break; }
            }
        }
        // skajet: te mbështetja fundore trau shkon deri te faqja e jashtme e saj
        if (ln.Supports.Count > 0)
        {
            var f = ln.Supports[0]; var l = ln.Supports[^1];
            if (ln.S0 >= f.Lo - 150) ln.S0 = Math.Min(ln.S0, f.Lo);
            if (ln.S1 <= l.Hi + 150) ln.S1 = Math.Max(ln.S1, l.Hi);
        }
        else
        {
            // pa mbështetje të njohura: skajet si mbështetje pa gjerësi
            ln.Supports.Add(new BeamSupport { S = ln.S0, W = 0, Kind = SupportKind.None });
            ln.Supports.Add(new BeamSupport { S = ln.S1, W = 0, Kind = SupportKind.None });
        }
        var sup = ln.Supports;
        int i = 0;
        BeamSpan Span(BeamSupport? a, BeamSupport? b, double s0, double s1)
        {
            double mid = (s0 + s1) / 2;
            var el = ln.Elements.OrderBy(e => Dist(ln, e, mid)).First();
            return new BeamSpan { I = i++, Left = a, Right = b, S0 = s0, S1 = s1, B = el.B, H = el.H, El = el };
        }
        if (sup[0].Lo > ln.S0 + 100) ln.Spans.Add(Span(null, sup[0], ln.S0, sup[0].S));
        for (int k = 1; k < sup.Count; k++) ln.Spans.Add(Span(sup[k - 1], sup[k], sup[k - 1].S, sup[k].S));
        if (sup[^1].Hi < ln.S1 - 100) ln.Spans.Add(Span(sup[^1], null, sup[^1].S, ln.S1));
        foreach (var sp in ln.Spans) sp.Req = ReqOf(ln, sp);
        // marka nga Revit: "T1-2" → "T1"
        var marks = ln.Elements.Select(e => e.Mark.Split('-')[0].Trim()).Where(m => m.Length > 0).Distinct().ToList();
        if (marks.Count == 1) ln.Mark = marks[0];
    }

    /// <summary>Largësia e elementit nga pozita s e linjës (0 kur s bie brenda tij).</summary>
    static double Dist(BeamLine ln, Element e, double s)
    {
        double a = ln.SOf(e.P1), b = ln.SOf(e.P2);
        if (a > b) (a, b) = (b, a);
        return s < a ? a - s : s > b ? s - b : 0;
    }

    /// <summary>
    /// As,nev i hapësirës nga I/M/J i elementeve të MIDAS-it/Revit-it. Elementi që mbulon gjithë hapësirën
    /// (ose më shumë se një hapësirë) i jep I/M/J drejtpërdrejt; kur hapësira ka disa elemente merret mbështjellësja.
    /// </summary>
    static SpanReq ReqOf(BeamLine ln, BeamSpan sp)
    {
        var els = ln.Elements.Where(e => e.Req is { AsTop.Length: 3, AsBot.Length: 3 }).Select(e =>
        {
            double a = ln.SOf(e.P1), b = ln.SOf(e.P2);
            bool rev = a > b;
            return (E: e, A: Math.Min(a, b), B: Math.Max(a, b), Rev: rev);
        }).Where(x => x.B > sp.S0 + 50 && x.A < sp.S1 - 50).ToList();
        if (els.Count == 0) return SpanReq.None;
        var whole = els.FirstOrDefault(x => x.A <= sp.S0 + 300 && x.B >= sp.S1 - 300);
        if (whole.E is not null)
        {
            var q = whole.E.Req!;
            int i0 = whole.Rev ? 2 : 0, i2 = whole.Rev ? 0 : 2;
            return new SpanReq(q.AsTop[i0], q.AsTop[1], q.AsTop[i2], q.AsBot[i0], q.AsBot[1], q.AsBot[i2], q.AsShear, true);
        }
        double tI = 0, tM = 0, tJ = 0, bI = 0, bM = 0, bJ = 0, v = 0;
        double q1 = sp.S0 + sp.L / 4, q3 = sp.S1 - sp.L / 4;
        foreach (var x in els)
        {
            var q = x.E.Req!;
            var pts = new[] { (S: x.Rev ? x.B : x.A, i: 0), (S: (x.A + x.B) / 2, i: 1), (S: x.Rev ? x.A : x.B, i: 2) };
            foreach (var (s, i) in pts)
            {
                if (s < q1) { tI = Math.Max(tI, q.AsTop[i]); bI = Math.Max(bI, q.AsBot[i]); }
                else if (s > q3) { tJ = Math.Max(tJ, q.AsTop[i]); bJ = Math.Max(bJ, q.AsBot[i]); }
                else { tM = Math.Max(tM, q.AsTop[i]); bM = Math.Max(bM, q.AsBot[i]); }
            }
            v = Math.Max(v, q.AsShear);
        }
        return new SpanReq(tI, tM, tJ, bI, bM, bJ, v, true);
    }

    /// <summary>Linja ku bën pjesë trau (për kontrollet dhe kapacitetin te nyjet).</summary>
    public static BeamLine? LineOf(IEnumerable<BeamLine> lines, Element e) => lines.FirstOrDefault(l => l.Elements.Contains(e));

    /// <summary>Hekuri i gjithë linjës ku bën pjesë trau (copat kalojnë nga një element te tjetri).</summary>
    public static List<RebarSet> LineRebar(VkProject p, Element e)
    {
        var a = ItemOf(e);
        return p.Of(Cat.Beam).Where(o => o == e || (Math.Abs(ItemOf(o).Z - a.Z) < ZTol && Math.Abs(ItemOf(o).D.Cross(a.D)) < 0.02
                                                    && Math.Abs(ItemOf(o).Off - a.Off) < OffTol))
                             .SelectMany(o => o.Rebar).ToList();
    }

    /// <summary>
    /// νd i kolonës te nyja e mbështetjes (EC8 5.6.2.2: me vlerën më të vogël në situatën sizmike): kolona sipër nyjes, ose
    /// ajo poshtë kur sipër nuk ka; NEdMin nga MIDAS, përndryshe 0 (në anën e sigurisë).
    /// </summary>
    public static double NuJoint(VkProject p, BeamSupport s, double z, Rules.Urim r)
    {
        if (s.Kind != SupportKind.Column || s.El is null) return 0;
        var at = s.El.P2.XY;
        var above = p.Of(Cat.Column).FirstOrDefault(c => (c.P1.XY - at).Len < 100 && Math.Abs(c.P1.Z - z) < 400 && c.P2.Z > z + 100);
        var col = above ?? s.El;
        if (col.Req is not { NEdMin: > 0 } q) return 0;
        double area = Section.Of(col).Area;
        return area > 0 ? Rules.Confinement.Nu(q.NEdMin, area, r) : 0;
    }

    // ================================================================== grupet dhe pozicionet

    /// <summary>Çelësi i gjeometrisë dhe i armimit (relativ ndaj A dhe Z): linjat me të njëjtin çelës janë identike.</summary>
    public static string Key(BeamLine ln)
    {
        string R(double v) => Math.Round(v / 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var sb = new System.Text.StringBuilder();
        sb.Append($"{R(ln.A.X)},{R(ln.A.Y)},{Math.Round(ln.U.X, 3)},{Math.Round(ln.U.Y, 3)},{R(ln.S0)},{R(ln.S1)}|");
        foreach (var s in ln.Supports) sb.Append($"{s.Kind}:{R(s.S)}:{R(s.W)};");
        foreach (var s in ln.Spans) sb.Append($"{R(s.B)}x{R(s.H)};");
        foreach (var x in ln.Rebar.OrderBy(x => x.Part).ThenBy(x => ln.SOf(x.Curve[0])).ThenBy(x => x.Curve[0].Z))
            sb.Append($"{x.Part}{x.Dia}x{x.Count}:{string.Join(",", x.Curve.Select(q => $"{R(ln.SOf(q))}/{R(ln.VOf(q))}/{R(q.Z - ln.Z)}"))};");
        return sb.ToString();
    }

    /// <summary>Grupon linjat identike (në kate të ndryshme) dhe u jep markat T1, T2…; pozicionet numërohen për grupin.</summary>
    public static List<BeamGroup> Group(List<BeamLine> lines)
    {
        var groups = new List<BeamGroup>();
        foreach (var g in lines.Where(l => l.Rebar.Any()).GroupBy(Key))
        {
            var bg = new BeamGroup();
            bg.Lines.AddRange(g.OrderByDescending(l => l.Z));
            groups.Add(bg);
        }
        // renditja: sipas aksit (shkronjat, pastaj numrat), pastaj kuota
        groups = groups.OrderBy(g => g.Rep.Axis.Length > 0 && char.IsDigit(g.Rep.Axis[0]) ? 1 : 0)
                       .ThenBy(g => g.Rep.Axis, NaturalComparer.Instance).ThenBy(g => g.Rep.A.X).ThenBy(g => g.Rep.A.Y)
                       .ThenByDescending(g => g.Rep.Z).ToList();
        var next = new Dictionary<string, int>();
        var taken = new HashSet<string>(groups.Select(g => g.Rep.Mark).Where(m => m.Length > 0));
        foreach (var g in groups)
        {
            string mark = g.Rep.Mark;
            if (mark.Length == 0 || groups.Count(o => o.Rep.Mark == mark) > 1)
            {
                // trarët lidhës të themelit: TL1, TL2…; të tjerët T1, T2…
                string pre = g.Rep.Elements.Any(Footings.IsTie) ? "TL" : "T";
                int n = next.GetValueOrDefault(pre, 1);
                while (taken.Contains($"{pre}{n}")) n++;
                mark = $"{pre}{n++}";
                next[pre] = n;
                taken.Add(mark);
            }
            foreach (var l in g.Lines) l.Mark = mark;
            Positions(g);
        }
        return groups;
    }

    static readonly string[] PartOrder = { BeamPart.BotCont, BeamPart.TopCont, BeamPart.TopExtra, BeamPart.BotExtra, BeamPart.Side, BeamPart.Stirrup, BeamPart.Hanger };

    /// <summary>Pozicionet e grupit: copat e njëjta (Ø, forma, gjatësia) marrin të njëjtin numër; numri shkruhet te Mark i çdo bashkësie.</summary>
    static void Positions(BeamGroup g)
    {
        var rep = g.Rep;
        var sets = Ordered(rep);
        var keyNr = new Dictionary<string, int>();
        int nr = 1;
        foreach (var x in sets)
        {
            var sk = Sketch(rep, x);
            string key = $"{(BeamPart.IsStirrup(x.Part) ? "S" : "L")}|{x.Dia}|{x.Shape}|{Math.Round(x.BarLength / 10)}|{string.Join(";", sk.Select(q => $"{Math.Round(q.X / 5)},{Math.Round(q.Y / 5)}"))}";
            if (!keyNr.TryGetValue(key, out int k))
            {
                k = nr++;
                keyNr[key] = k;
                g.Positions.Add(new Position
                {
                    Nr = k, Role = BeamPart.IsStirrup(x.Part) ? BarRole.Stirrup : BarRole.Long, Dia = x.Dia, Shape = x.Shape,
                    Length = x.BarLength, PerElement = 0, Sketch = sk, Sample = x, Code = ShapeCode(x.Shape),
                });
            }
            g.Positions.First(q => q.Nr == k).PerElement += x.Count;
            x.Mark = k.ToString();
        }
        // linjat e tjera të grupit: e njëjta renditje
        foreach (var l in g.Lines.Skip(1))
        {
            var o = Ordered(l);
            for (int i = 0; i < Math.Min(o.Count, sets.Count); i++) o[i].Mark = sets[i].Mark;
        }
    }

    static string ShapeCode(string shape) => shape switch { "drejt" => "00", "L" => "11", "U" => "21", "stafe" => "51", _ => "99" };

    /// <summary>Bashkësitë e linjës në renditjen e pozicioneve: poshtë, sipër, shtesat, anësoret, stafat; brenda pjesës nga e majta.</summary>
    public static List<RebarSet> Ordered(BeamLine ln) =>
        ln.Rebar.OrderBy(x => Array.IndexOf(PartOrder, x.Part) is int i && i >= 0 ? i : 99)
                .ThenBy(x => Math.Round(x.Curve.Min(q => ln.SOf(q)) / 10)).ThenByDescending(x => Math.Round(x.Curve.Average(q => q.Z)))
                .ThenBy(x => x.Dia).ToList();

    /// <summary>
    /// Skica 2D e shufrës. Gjatësoret si te kolonat dhe muret (tabela i vizaton me boshtin përgjatë horizontal):
    /// X = z ndaj pjesës horizontale më të gjatë (këmbët poshtë negative, lart pozitive), Y = s përgjatë trarit nga skaji.
    /// Stafat në prerje (v, z).
    /// </summary>
    public static List<P2> Sketch(BeamLine ln, RebarSet x)
    {
        if (BeamPart.IsStirrup(x.Part))
            return x.Curve.Select(q => new P2(ln.VOf(q), q.Z - ln.Z)).ToList();
        var pts = x.Curve.Select(q => (S: ln.SOf(q), Z: q.Z - ln.Z)).ToList();
        double s0 = pts.Min(q => q.S);
        int li = Enumerable.Range(1, Math.Max(1, pts.Count - 1)).Where(i => i < pts.Count)
                           .OrderByDescending(i => Math.Abs(pts[i].S - pts[i - 1].S)).DefaultIfEmpty(0).First();
        double zh = pts[li].Z;
        return pts.Select(q => new P2(q.Z - zh, q.S - s0)).ToList();
    }
}

/// <summary>Pjesët e armimit të trarit (RebarSet.Part).</summary>
public static class BeamPart
{
    /// <summary>Poshtë, vazhdues (copat çdo dy akse, mbivendosje mbi mbështetje).</summary>
    public const string BotCont = "PV";
    /// <summary>Sipër, vazhdues (copat me mbivendosje në mes të hapësirës).</summary>
    public const string TopCont = "SV";
    /// <summary>Shtesë sipër mbi mbështetje.</summary>
    public const string TopExtra = "SS";
    /// <summary>Shtesë poshtë në hapësirë.</summary>
    public const string BotExtra = "PS";
    /// <summary>Hekur anësor (h ≥ 60 cm).</summary>
    public const string Side = "AN";
    /// <summary>Stafat.</summary>
    public const string Stirrup = "ST";
    /// <summary>Stafat varëse (EC2 9.2.5) ku mbështetet trau sekondar.</summary>
    public const string Hanger = "VA";

    public static bool IsStirrup(string p) => p is Stirrup or Hanger;
    public static bool IsTop(string p) => p is TopCont or TopExtra;
    public static bool IsBottom(string p) => p is BotCont or BotExtra;
}
