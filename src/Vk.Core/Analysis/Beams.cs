using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>Lloji i mbështetjes; <see cref="Knee"/> = thyerje e trarit në hapësirë pa mbështetje (pjerrësia ose kuota ndryshon).</summary>
public enum SupportKind { Column, Wall, Beam, None, Knee }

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
    /// <summary>Faqet përgjatë linjës; te trau i pjerrët të dy anët e aksit mund të kenë gjatësi të ndryshme (pjerrësi të ndryshme).</summary>
    public double? L0 { get; init; }
    public double? L1 { get; init; }
    public double Lo => L0 ?? S - W / 2;
    public double Hi => L1 ?? S + W / 2;
    /// <summary>Zonat kritike të EC8 vetëm te kolonat dhe muret (nyjet e kornizës), jo te trau mbi tra.</summary>
    public bool Critical => Kind is SupportKind.Column or SupportKind.Wall;
}

/// <summary>Hekuri i nevojshëm (mm²) i një hapësire: sipër/poshtë te I (majtas), M (mesi), J (djathtas) dhe stafat Asw/s (mm²/m).</summary>
public sealed record SpanReq(double TopI, double TopM, double TopJ, double BotI, double BotM, double BotJ, double Shear, bool Known)
{
    public static readonly SpanReq None = new(0, 0, 0, 0, 0, 0, 0, false);
    /// <summary>Forcat e analizës kur dihen (hapi 6); null kur nga burimi vijnë vetëm As dhe Asw/s.</summary>
    public SpanForce? F { get; init; }
    /// <summary>Nga ngarkesat vertikale, jo nga analiza (<see cref="BeamGravity"/>): pa tërmet.</summary>
    public bool Est { get; init; }
    /// <summary>Sa pjesë mbeti nga momenti i vlerësuar i skajit pas rishpërndarjes (EC2 5.5); 1 = i paprekur.</summary>
    public double Ease { get; init; } = 1;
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
    /// <summary>
    /// Maja e hapësirës: z absolute te nyja majtas (S0) dhe djathtas (S1); pozita në plan (mm nga A) e nyjes majtas dhe
    /// pjerrësia (cos, sin). Koordinata s e linjës është gjatësia e shtrirë përgjatë aksit (te trau horizontal = plani).
    /// </summary>
    public double Z0 { get; init; }
    public double Z1 { get; init; }
    public double P0 { get; init; }
    public double Cos { get; init; } = 1;
    public double Sin { get; init; }
    /// <summary>Zhvendosja vertikale e majës në pamjen e shtrirë (≤ 0): trarët në kuotë më të ulët dalin më poshtë.</summary>
    public double Off { get; set; }
    public bool Sloped => Math.Abs(Sin) > 1e-3;
    /// <summary>Pjerrësia në përqind (dz/dx · 100).</summary>
    public double Grade => Cos > 1e-9 ? 100 * Sin / Cos : 0;
    public double TopAt(double s) => Z0 + (s - S0) * Sin;
    /// <summary>Pika (s në plan, z) e pikës s përgjatë aksit, me zr pingul me aksin (zr ≤ 0 poshtë majës).</summary>
    public P2 Plane(double s, double zr) => new(P0 + (s - S0) * Cos - zr * Sin, Z0 + (s - S0) * Sin + zr * Cos);
    /// <summary>Koordinatat lokale (s, zr) të pikës (s në plan, z).</summary>
    public (double S, double Zr) Loc(double sPlan, double z)
    {
        double ds = sPlan - P0, dz = z - Z0;
        return (S0 + ds * Cos + dz * Sin, -ds * Sin + dz * Cos);
    }
    public double L => S1 - S0;
    public double Ln => Face1 - Face0;
    public double Mid => (Face0 + Face1) / 2;
    /// <summary>
    /// Sa larg skajit matet hekuri i tij: 0.1 e dritës, ≤ 50 cm. Te skaji i lirë i një konsoli të shkurtër pas mbulesës, stafës dhe rrumbullakimit 5 cm të gjatësisë,
    /// ku shufra ka nisur me siguri.
    /// </summary>
    public double CutIn(bool left, double cover, double dst)
    {
        double off = Math.Min(0.1 * Ln, 500); return (left ? Left : Right) is null ? Math.Max(off, Math.Min(cover + dst + 70, Ln)) : off;
    }
    public string Label(string mark) => $"{mark}-{I + 1}";
}

/// <summary>
/// Linja e trarit (rigeli): trarët kolinearë në të njëjtin nivel, të bashkuar nëpër mbështetjet e tyre.
/// Koordinata s matet nga A përgjatë U; z është kuota absolute.
/// </summary>
/// <summary>
/// Kolonë ose mur që mbillet mbi tra: fillon në majë të traut, pa kolonë, mur apo themel poshtë.
/// S0..S1 gjatësia që zë përgjatë traut (s e shtrirë), T përmasa tërthor traut, N forca normale nga MIDAS (kN, 0 kur mungon).
/// </summary>
public sealed record Planted(Element E, bool Wall, string Label, double S0, double S1, double T, double N)
{
    public double S => (S0 + S1) / 2;
    public double W => S1 - S0;
    public string Kind => Wall ? "muri" : "kolona";
    /// <summary>"murin", "kolonën".</summary>
    public string KindAcc => Wall ? "murin" : "kolonën";
    /// <summary>"murit", "kolonës".</summary>
    public string KindGen => Wall ? "murit" : "kolonës";
}

public sealed class BeamLine
{
    public string Id { get; set; } = "";
    public string Mark { get; set; } = "";
    /// <summary>Aksi i linjës (p.sh. "A" ose "3"); bosh kur linja nuk bie mbi aks.</summary>
    public string Axis { get; set; } = "";
    public string Level { get; set; } = "";
    /// <summary>Klasa e betonit kur linja ka të vetën, të ndryshme nga ajo e projektit (përndryshe bosh): trarët me klasa të ndryshme nuk janë i njëjti tip.</summary>
    public string Concrete { get; set; } = "";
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
    /// <summary>Skajet që bien brenda një trari të gjerë ngjitur me kolonën ose murin: linja mbaron te kolona (në plan).</summary>
    internal double? Trim0, Trim1;
    public List<BeamSpan> Spans { get; } = new();
    /// <summary>Pozitat ku mbështeten trarë të tjerë mbi këtë (varëset, EC2 9.2.5): s dhe gjerësia e trarit sekondar.</summary>
    public List<(double S, double B, BeamLine Line)> Carried { get; } = new();
    /// <summary>Kolonat dhe muret që mbillen mbi këtë tra (shufrat e pritjes zbresin deri te hekuri poshtë).</summary>
    public List<Planted> Planted { get; } = new();
    /// <summary>Linja e kthyer përmbys (<see cref="Beams.UpsideDown"/>).</summary>
    public bool Upside { get; init; }
    /// <summary>
    /// Armim me dorë te "Armimi": tipi nga vjen linja (<see cref="Rules.BeamHand.Family"/>), që kopja e ndryshuar të quhet T7a dhe markat e
    /// trarëve të tjerë të mos lëvizin. Bosh = pa ndryshime me dorë.
    /// </summary>
    public string Family { get; set; } = "";
    /// <summary>Trarët që armohen njësoj me këtë (<see cref="Rules.BeamTypes"/>), me vetë linjën; null = armohet vetëm për kërkesat e veta.</summary>
    internal List<BeamLine>? Kin { get; set; }
    /// <summary>Modeli nga erdhi linja, për betonin përreth mbështetjeve.</summary>
    internal VkProject? Model { get; init; }
    /// <summary>Betoni rreth çdo mbështetjeje, i gjetur një herë; trarët e një tipi llogariten njëkohësisht dhe e lexojnë te njëri-tjetri.</summary>
    readonly System.Collections.Concurrent.ConcurrentDictionary<BeamSupport, Concrete> around = new();
    /// <summary>
    /// A ka beton te kjo pikë pranë mbështetjes, te të gjithë trarët që armohen njësoj (përndryshe i njëjti tip do të dilte i ndryshëm; <paramref name="alone"/>:
    /// vetëm te kjo linjë)? Pa model: po.
    /// </summary>
    internal bool Solid(BeamSupport x, double s, double v, double z, bool alone = false)
    {
        int i = Supports.IndexOf(x); bool Own(BeamLine k, BeamSupport y)
        {
            if (k.Model is not { } m) return true; double h = k.Spans.Max(q => q.H); var c = k.around.GetOrAdd(y, _ => Analysis.Concrete.Near(m, k.At(y.S, 0, 0).XY, y.W / 2 + k.Spans.Max(q => q.B) + 800, k.Z - h - 2500, k.Z + 100));
            return c.Has(k.At(s, v, 0).XY, z - Z + k.Z);
        }
        return !alone && Kin is { } kin && i >= 0 ? kin.All(k => k == this ? Own(this, x) : i >= k.Supports.Count || Own(k, k.Supports[i])) : Own(this, x);
    }
    /// <summary>Kërkesat e vetë linjës kur te hapësirat është mbështjellësja e tipit.</summary>
    internal Dictionary<BeamSpan, SpanReq> Own { get; } = new();

    public P3 At(double s, double v, double z) => new(A.X + U.X * s + V.X * v, A.Y + U.Y * s + V.Y * v, z);
    /// <summary>Pika 3D e pikës s (e shtrirë) përgjatë aksit, v anash, zr pingul me aksin nga maja e hapësirës (≤ 0 poshtë).</summary>
    public P3 P(double s, double v, double zr, BeamSpan? sp = null)
    {
        sp ??= SpanAt(s);
        var q = sp.Plane(s, zr);
        return new(A.X + U.X * q.X + V.X * v, A.Y + U.Y * q.X + V.Y * v, q.Y);
    }
    /// <summary>Pika 3D nga koordinatat (s në plan, z) dhe v.</summary>
    public P3 FromPlane(P2 sz, double v) => new(A.X + U.X * sz.X + V.X * v, A.Y + U.Y * sz.X + V.Y * v, sz.Y);
    public double PlanOf(P3 q) => (q.XY - A).Dot(U);
    BeamSpan SpanOfPlan(double s)
    {
        BeamSpan res = Spans[0];
        foreach (var x in Spans) if (s >= x.P0 - 1e-6) res = x;
        return res;
    }
    /// <summary>Koordinatat lokale të pikës: s e shtrirë përgjatë aksit, zr pingul me aksin nga maja e hapësirës ku bie pika.</summary>
    public (double S, double Zr, BeamSpan Sp) Local(P3 q)
    {
        double s = PlanOf(q);
        BeamSpan sp;
        if (Spans.Count == 1 || Flat) sp = SpanOfPlan(s);
        else
        {
            // hapësira ku bie pika: nga e majta, kalohet te tjetra kur pika është përtej rrafshit përgjysmues të nyjes
            // (te trau horizontal rrafshi vertikal te mbështetja; te thyerja përgjysmorja e këndit)
            int i = 0;
            var pt = new P2(s, q.Z);
            while (i + 1 < Spans.Count)
            {
                var l = Spans[i]; var r = Spans[i + 1];
                var jn = l.Plane(l.S1, 0);
                var nb = new P2(l.Cos + r.Cos, l.Sin + r.Sin);
                if ((pt - jn).Dot(nb) >= -1e-6) i++; else break;
            }
            sp = Spans[i];
        }
        var (u, zr) = sp.Loc(s, q.Z);
        return (u, zr, sp);
    }
    public double SOf(P3 q) => Spans.Count == 0 ? PlanOf(q) : Local(q).S;
    public double VOf(P3 q) => (q.XY - A).Dot(V);
    /// <summary>Largësia pingule nga maja e hapësirës (≤ 0 poshtë): për prerjet dhe skicat.</summary>
    public double ZRel(P3 q) => Spans.Count == 0 ? q.Z - Z : Local(q).Zr;
    /// <summary>Kuota në pamjen e shtrirë (relative ndaj majës më të lartë; shkallëzimet duken, pjerrësia drejtohet).</summary>
    public double YOf(P3 q)
    {
        if (Spans.Count == 0) return q.Z - Z;
        var l = Local(q);
        return l.Zr + l.Sp.Off;
    }
    /// <summary>Gjatësia përgjatë aksit e shpërndarjes së stafave (Dist mund të jetë i pjerrët).</summary>
    public double Run(RebarSet x) => x.Count > 1 ? SOf(x.Curve[0] + x.Dist) - SOf(x.Curve[0]) : 0;
    /// <summary>Pozita në plan (mm nga A) e pikës s përgjatë aksit.</summary>
    public double PlanS(double s) => Spans.Count == 0 ? s : SpanAt(s).Plane(s, 0).X;
    /// <summary>Maja (z absolute) te pozita s.</summary>
    public double TopAt(double s) => SpanAt(s).TopAt(s);
    /// <summary>Maja më e lartë e trarëve që takohen te mbështetja (për nyjen me kolonën).</summary>
    public double TopAtSupport(BeamSupport x) =>
        Spans.Where(sp => sp.Left == x || sp.Right == x).Select(sp => sp.TopAt(x.S)).DefaultIfEmpty(Z).Max();
    /// <summary>Trau ka pjerrësi ose kuota të ndryshme (pamje e shtrirë, kuotat te nyjet).</summary>
    public bool Flat => Spans.All(sp => !sp.Sloped && Math.Abs(sp.Z0 - Z) < 1 && Math.Abs(sp.Z1 - Z) < 1);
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

/// <summary>Trarë identikë (gjeometri, akset e mbështetjeve dhe armim) në disa kate ose në disa akse: një vizatim, "n copë".</summary>
public sealed class BeamGroup
{
    public List<BeamLine> Lines { get; } = new();
    public BeamLine Rep => Lines[0];
    public string Mark => Rep.Mark;
    public int Count => Lines.Count;
    public List<Position> Positions { get; } = new();
    /// <summary>Akset e linjave të grupit, në renditje ("2", "3", "4").</summary>
    public List<string> Axes => Lines.Select(l => l.Axis).Where(a => a.Length > 0).Distinct().OrderBy(a => a, NaturalComparer.Instance).ToList();
    /// <summary>Vendi si te linja, me të gjitha akset e grupit: "Akset 2, 3, 4, A–D".</summary>
    public string Where
    {
        get
        {
            var ax = Axes;
            if (ax.Count < 2) return Rep.Where;
            var g = Rep.Supports.Where(x => x.Grid.Length > 0).Select(x => x.Grid).ToList();
            return $"Akset {string.Join(", ", ax)}" + (g.Count >= 2 ? $"; {g[0]}–{g[^1]}" : g.Count == 1 ? $"; {g[0]}" : "");
        }
    }
}

public static class Beams
{
    const double ZTol = 60, OffTol = 80, GapMax = 1000;

    /// <summary>Kuota e majës së murit (si te Walls).</summary>
    internal static double WallTop(VkProject p, Element e)
    {
        double z0 = e.P1.Z; if (e.H > 0) return z0 + e.H;
        var lv = p.LevelsAt((e.P1.XY + e.P2.XY) / 2).Select(l => l.Elev).ToList();
        return p.Levels.FirstOrDefault(l => l.Name == e.TopLevel)?.Elev ?? lv.FirstOrDefault(z => z > z0 + 100, z0 + 3000);
    }

    /// <summary>Konturi i kolonës në plan (koordinata globale) në majë të saj.</summary>
    public static List<P2> ColumnFootprint(Element c)
    {
        var sec = Section.Of(c);
        var pts = sec.Kind == ShapeKind.Circle ? Geo.CirclePts(sec.Center, sec.D / 2, 36) : sec.Outline.ToList();
        return pts.Select(q => q.Rot(c.Angle) + c.P2.XY).ToList();
    }

    internal static List<P2> WallFootprint(Element w)
    {
        var a = w.P1.XY; var b = w.P2.XY; var n = (b - a).Unit.Perp * (w.B / 2);
        return new() { a - n, b - n, b + n, a + n };
    }

    /// <summary>Trau në drejtimin e linjës: T0..T1 në plan, maja Z0 te T0 dhe Z1 te T1, Z = maja më e lartë.</summary>
    sealed record Item(Element E, P2 D, double Off, double T0, double T1, double Z, double Z0, double Z1)
    {
        public double ZAt(double t) => T1 - T0 < 1e-6 ? Z0 : Z0 + (Z1 - Z0) * (t - T0) / (T1 - T0);
        public double Slope => T1 - T0 < 1e-6 ? 0 : (Z1 - Z0) / (T1 - T0);
    }

    static Item ItemOf(Element b)
    {
        var d = (b.P2.XY - b.P1.XY).Unit;
        d = d.Canon;
        double t0 = b.P1.XY.Dot(d), t1 = b.P2.XY.Dot(d);
        bool rev = t0 > t1;
        return new Item(b, d, b.P1.XY.Dot(d.Perp), Math.Min(t0, t1), Math.Max(t0, t1), Math.Max(b.P1.Z, b.P2.Z),
                        rev ? b.P2.Z : b.P1.Z, rev ? b.P1.Z : b.P2.Z);
    }

    /// <summary>Kolona arrin majën zt të trarit nga poshtë (mbështet trarin në atë kuotë, edhe kur vazhdon më lart).</summary>
    static bool ColumnAt(Element c, double zt) => c.P2.Z >= zt - 150 && c.P1.Z <= zt - 150;

    /// <summary>
    /// Kolona mban një tra me majë zt dhe fund zb: arrin majën e tij, ose (trau i përmbysur, që del mbi soletë) mbaron brenda lartësisë së tij.
    /// </summary>
    internal static bool Holds(Element c, double zt, double zb) => ColumnAt(c, zt) || c.P1.Z <= zt - 150 && c.P2.Z < zt && c.P2.Z >= zb + 50;

    /// <summary>Trarët e themelit dhe lidhësit: kolona nis nga maja e tyre (mbi themelin), nuk vjen nga poshtë.</summary>
    static bool Ground(Element b) => Footings.IsTie(b) || Footings.IsRib(b);
    /// <summary>Linja në nivelin e themelit: në tokë, me kolonat vetëm sipër.</summary>
    public static bool IsGround(BeamLine ln) => ln.Elements.Count > 0 && ln.Elements.All(Ground);
    /// <summary>Mbulesa e betonit e linjës: trarët në tokë si themelet (EC2 4.4.1.3(4)).</summary>
    public static double Cover(VkProject p, BeamLine ln) => IsGround(ln) ? p.Info.CoverFoundation : p.Info.CoverBeam;
    /// <summary>Kolona mbi një tra në nivelin e themelit (maja zt, fundi zb).</summary>
    static bool StandsOn(Element c, double zt, double zb) => c.Role.Length == 0 && c.P2.Z > zt + 300 && c.P1.Z <= zt + 150 && c.P1.Z >= zb - 150;

    /// <summary>
    /// A armohet linja si tra i kthyer përmbys? Trau i themelit mban presionin e tokës nga poshtë, me kolonat si mbështetje: momentet janë
    /// pasqyra e një trau kati. Vetëm linjat e drejta me lartësi të njëjtë; të tjerat armohen në vendin e tyre me kërkesat më të mëdha.
    /// </summary>
    public static bool Flips(BeamLine ln) => !ln.Upside && ln.Spans.Count > 0 && ln.Elements.All(Footings.IsRib) && ln.Flat && ln.Spans.All(s => Math.Abs(s.H - ln.Spans[0].H) < 1);

    internal static string FlipPart(string p) => p switch
    {
        BeamPart.BotCont => BeamPart.TopCont, BeamPart.TopCont => BeamPart.BotCont, BeamPart.BotLayer2 => BeamPart.TopLayer2,
        BeamPart.TopLayer2 => BeamPart.BotLayer2, BeamPart.TopExtra => BeamPart.BotExtra, BeamPart.BotExtra => BeamPart.TopExtra,
        BeamPart.BotFit => BeamPart.TopFit, BeamPart.TopFit => BeamPart.BotFit, _ => p,
    };

    static RebarSet FlipBar(RebarSet x, double zm)
    {
        var c = x.Copy();
        c.Curve = x.Curve.Select(q => new P3(q.X, q.Y, 2 * zm - q.Z)).ToList();
        c.Dist = new P3(x.Dist.X, x.Dist.Y, -x.Dist.Z);
        c.Part = FlipPart(x.Part);
        return c;
    }

    /// <summary>Linja e kthyer përmbys rreth mesit të lartësisë: elementet janë kopje me hekurin e pasqyruar, kërkesat sipër ↔ poshtë.</summary>
    public static BeamLine UpsideDown(BeamLine ln)
    {
        double zm = ln.Z - ln.Spans[0].H / 2;
        var map = new Dictionary<Element, Element>(ReferenceEqualityComparer.Instance);
        foreach (var e in ln.Elements)
        {
            var c = e.Shell();
            c.Rebar.AddRange(e.Rebar.Select(x => FlipBar(x, zm)));
            map[e] = c;
        }
        var res = new BeamLine { Id = ln.Id, Mark = ln.Mark, Family = ln.Family, Axis = ln.Axis, Level = ln.Level, Concrete = ln.Concrete, Z = ln.Z, A = ln.A, U = ln.U, S0 = ln.S0, S1 = ln.S1, Upside = true };
        res.Elements.AddRange(ln.Elements.Select(e => map[e]));
        res.Supports.AddRange(ln.Supports);
        foreach (var s in ln.Spans)
        {
            var q = s.Req;
            res.Spans.Add(new BeamSpan
            {
                I = s.I, Left = s.Left, Right = s.Right, S0 = s.S0, S1 = s.S1, B = s.B, H = s.H, El = map.GetValueOrDefault(s.El) ?? s.El,
                Z0 = s.Z0, Z1 = s.Z1, P0 = s.P0, Cos = s.Cos, Sin = s.Sin, Off = s.Off,
                Req = q with { TopI = q.BotI, TopM = q.BotM, TopJ = q.BotJ, BotI = q.TopI, BotM = q.TopM, BotJ = q.TopJ },
            });
        }
        return res;
    }

    /// <summary>Hekuri i linjës së përmbysur (i ri, "auto") kthehet te elementet e linjës së vërtetë.</summary>
    public static void TakeBack(BeamLine ln, BeamLine upside)
    {
        double zm = ln.Z - ln.Spans[0].H / 2;
        for (int i = 0; i < ln.Elements.Count; i++)
        {
            ln.Elements[i].Rebar.RemoveAll(x => x.Origin == "auto");
            ln.Elements[i].Rebar.AddRange(upside.Elements[i].Rebar.Where(x => x.Origin == "auto").Select(x => FlipBar(x, zm)));
        }
    }

    static readonly Dictionary<string, string> Words = new()
    {
        ["sipër"] = "poshtë", ["poshtë"] = "sipër", ["Sipër"] = "Poshtë", ["Poshtë"] = "Sipër", ["sipërm"] = "poshtëm", ["poshtëm"] = "sipërm",
        ["sipërme"] = "poshtme", ["poshtme"] = "sipërme", ["sipërmes"] = "poshtmes", ["poshtmes"] = "sipërmes", ["sipërmja"] = "poshtmja", ["poshtmja"] = "sipërmja",
    };
    /// <summary>Fjalët sipër ↔ poshtë në tekstet që vijnë nga linja e përmbysur.</summary>
    public static string FlipWords(string t) => System.Text.RegularExpressions.Regex.Replace(t, @"\w+", m => Words.GetValueOrDefault(m.Value, m.Value));

    /// <summary>Maja (z) e trarit të zinxhirit pranë pozitës t në plan: elementi që e mbulon, përndryshe më i afërti (zgjatur).</summary>
    static double ChainZ(List<Item> chain, double t)
    {
        var it = chain.OrderBy(x => t < x.T0 ? x.T0 - t : t > x.T1 ? t - x.T1 : 0).First();
        return it.ZAt(Math.Clamp(t, it.T0, it.T1)) + (t < it.T0 ? (t - it.T0) * it.Slope : t > it.T1 ? (t - it.T1) * it.Slope : 0);
    }

    /// <summary>
    /// Linjat e trarëve të projektit, me mbështetjet dhe hapësirat: trarët kolinearë në plan bashkohen kur takohen (ose kolona mbush
    /// boshllëkun) dhe kuotat përputhen. Lejohen trarët e pjerrët, thyerjet (pjerrësi e ndryshme) dhe shkallëzimet: te kolona kur
    /// trarët mbivendosen në lartësi (|Δz| &lt; h), në hapësirë pa mbështetje kur |Δz| ≤ h − 15 cm (shkallëzim "joggle").
    /// </summary>
    public static List<BeamLine> Lines(VkProject p)
    {
        var beams = p.Of(Cat.Beam).Where(b => (b.P2.XY - b.P1.XY).Len > 100 && Math.Abs(b.P2.Z - b.P1.Z) <= 1.8 * (b.P2.XY - b.P1.XY).Len)
                                  .Select(ItemOf).ToList();
        var cols = p.Of(Cat.Column).ToList();
        var res = new List<BeamLine>();
        // grupet kolineare në plan (drejtimi dhe largësia nga origjina)
        var groups = new List<List<Item>>(); var split = Edit.PlanTowers.Splitter(p);
        foreach (var it in beams.OrderBy(x => Math.Round(Math.Atan2(x.D.Y, x.D.X), 3)).ThenBy(x => x.Off))
        {
            var g = groups.FirstOrDefault(q => Math.Abs(q[0].D.Cross(it.D)) < 0.02 && Math.Abs(q[0].Off - it.Off) < OffTol && split(q[0].E) == split(it.E));
            if (g is null) groups.Add(new() { it }); else g.Add(it);
        }
        foreach (var grp in groups)
        {
            // zinxhirët: çdo tra vazhdon zinxhirin e hapur që mbaron pranë fillimit të tij me kuotë që përputhet
            var chains = new List<List<Item>>();
            foreach (var o in grp.OrderBy(x => x.T0).ThenBy(x => x.Z))
            {
                List<Item>? best = null; double bestDz = double.MaxValue;
                foreach (var ch in chains)
                {
                    double end = ch.Max(x => x.T1);
                    var last = ch.OrderBy(x => x.T1).Last();
                    if (Join(p, cols, grp[0], last, end, o) is double dz && dz < bestDz) { best = ch; bestDz = dz; }
                }
                if (best is null) chains.Add(new() { o }); else best.Add(o);
            }
            foreach (var ch in chains) res.Add(Build(p, ch, cols));
        }
        // mbështetjet te trarët (sekondarët mbi primarët) dhe varëset
        foreach (var ln in res) BeamSupports(p, ln, res);
        foreach (var ln in res) Finish(p, ln);
        res.RemoveAll(ln => ln.Spans.Count == 0); // trau i tëri brenda një muri ose kolone: beton i mbështetjes, pa hapësirë
        PlantedOn(p, res);
        int k = 1;
        foreach (var ln in res.OrderBy(x => x.Z).ThenBy(x => x.Axis, NaturalComparer.Instance).ThenBy(x => x.A.X).ThenBy(x => x.A.Y)) ln.Id = $"BL{k++}";
        if (p.Manual.Beams.Count > 0) foreach (var ln in res) ln.Family = p.Chosen.GetValueOrDefault(Rules.BeamDetailer.Kind + ":" + Rules.BeamDetailer.Key(ln))?.GetValueOrDefault(Rules.BeamHand.Family) ?? "";
        return res.OrderBy(x => x.Z).ThenBy(x => x.Id, NaturalComparer.Instance).ToList();
    }

    // ------------------------------------------------------------------ kolonat dhe muret mbi tra

    /// <summary>
    /// Trau mbi të cilin mbillet muri a–b (baza në kuotën z0): paralel me murin, maja ±150 mm te z0, aksi brenda B/2 + 50
    /// nga aksi i murit dhe nën të paktën gjysmën e gjatësisë së murit. Më i thelli fiton.
    /// </summary>
    public static Element? CarrierBeam(VkProject p, P2 a, P2 b, double z0)
    {
        var d = b - a; double len = d.Len;
        if (len < 1) return null;
        var u = d * (1 / len);
        var cands = p.Of(Cat.Beam).Where(e => e.H > 0 && Math.Abs(Math.Max(e.P1.Z, e.P2.Z) - z0) <= 150).Where(e =>
        {
            var ed = e.P2.XY - e.P1.XY; double el = ed.Len;
            if (el < 1 || Math.Abs(ed.Cross(u)) / el > 0.05) return false;
            var eu = ed * (1 / el);
            if (Math.Abs((a - e.P1.XY).Dot(eu.Perp)) > e.B / 2 + 50 || Math.Abs((b - e.P1.XY).Dot(eu.Perp)) > e.B / 2 + 50) return false;
            return true;
        }).ToList();
        if (cands.Count == 0) return null;
        double cover = 0;
        foreach (var e in cands)
        {
            double t0 = (e.P1.XY - a).Dot(u), t1 = (e.P2.XY - a).Dot(u);
            cover += Math.Max(0, Math.Min(len, Math.Max(t0, t1)) - Math.Max(0, Math.Min(t0, t1)));
        }
        return cover >= 0.5 * len - 1 ? cands.OrderByDescending(e => e.H).First() : null;
    }

    /// <summary>Kolonat dhe muret që fillojnë mbi trarët e linjave (pa kolonë, mur ose themel poshtë).</summary>
    static void PlantedOn(VkProject p, List<BeamLine> res)
    {
        var cols = p.Of(Cat.Column).ToList(); var walls = p.Of(Cat.Wall).ToList();
        var found = p.Of(Cat.Foundation).Where(f => f.Outline.Count >= 3).ToList();
        bool Footed(P2 q, double z) => found.Any(f => Math.Abs(f.Outline.Max(o => o.Z) - z) <= 200 && Columns.Inside(f.Outline, q));
        bool OnLine(BeamLine ln, P2 q, double z0, out double s)
        {
            s = 0;
            double sp = (q - ln.A).Dot(ln.U), v = (q - ln.A).Dot(ln.V);
            if (ln.Spans.Count == 0 || sp < ln.PlanS(ln.S0) - 1 || sp > ln.PlanS(ln.S1) + 1) return false;
            s = ln.SOf(new P3(q.X, q.Y, z0 - 50));
            var span = ln.SpanAt(s);
            return Math.Abs(v) <= span.B / 2 + 50 && Math.Abs(ln.TopAt(s) - z0) <= 150;
        }
        foreach (var c in cols)
        {
            var bot = c.P1.Z <= c.P2.Z ? c.P1 : c.P2; double z0 = bot.Z; var q = bot.XY;
            if (cols.Any(o => o != c && Math.Abs(Math.Max(o.P1.Z, o.P2.Z) - z0) < 100 && ((o.P1.Z > o.P2.Z ? o.P1 : o.P2).XY - q).Len < 200)) continue;
            if (walls.Any(w => Math.Abs(w.P1.Z + w.H - z0) < 100 && Columns.DistToSeg(q, w.P1.XY, w.P2.XY) <= w.B / 2 + 50)) continue;
            if (Footed(q, z0)) continue;
            foreach (var ln in res)
            {
                if (IsGround(ln) || !OnLine(ln, q, z0, out double s)) continue;
                if (ln.Supports.Any(x => x.Kind is SupportKind.Column or SupportKind.Wall && s > x.Lo - 50 && s < x.Hi + 50)) continue;
                var cu = ModelFrame.Dir(c.Angle);
                double along = Math.Abs(cu.Dot(ln.U)) * c.B + Math.Abs(cu.Perp.Dot(ln.U)) * c.H;
                double across = Math.Abs(cu.Dot(ln.V)) * c.B + Math.Abs(cu.Perp.Dot(ln.V)) * c.H;
                string lab = (c.Mark.Length > 0 ? c.Mark : "K") + $" {c.B / 10:0}x{c.H / 10:0}";
                ln.Planted.Add(new Planted(c, false, lab, s - along / 2, s + along / 2, across, c.Req?.NEd ?? 0));
                break;
            }
        }
        foreach (var w in walls)
        {
            var a = w.P1.XY; var b = w.P2.XY; double z0 = w.P1.Z;
            var mid = (a + b) * 0.5;
            if (walls.Any(o => o != w && Math.Abs(o.P1.Z + o.H - z0) < 100 && Columns.DistToSeg(mid, o.P1.XY, o.P2.XY) <= o.B / 2 + 50)) continue;
            if (Footed(mid, z0) || CarrierBeam(p, a, b, z0) is null) continue;
            foreach (var ln in res)
            {
                if (IsGround(ln) || Math.Abs((b - a).Unit.Cross(ln.U)) > 0.05) continue;
                double va = (a - ln.A).Dot(ln.V), vb = (b - ln.A).Dot(ln.V);
                double sa = (a - ln.A).Dot(ln.U), sb = (b - ln.A).Dot(ln.U);
                double p0 = Math.Max(Math.Min(sa, sb), ln.PlanS(ln.S0)), p1 = Math.Min(Math.Max(sa, sb), ln.PlanS(ln.S1));
                if (p1 - p0 < 300) continue;
                var pm = ln.A + ln.U * ((p0 + p1) / 2) + ln.V * ((va + vb) / 2);
                if (!OnLine(ln, pm, z0, out _)) continue;
                double s0 = ln.SOf(ln.FromPlane(new P2(p0, z0 - 50), 0)), s1 = ln.SOf(ln.FromPlane(new P2(p1, z0 - 50), 0));
                string lab = (w.Mark.Length > 0 ? w.Mark : "M") + $" t={w.B / 10:0}";
                ln.Planted.Add(new Planted(w, true, lab, Math.Min(s0, s1), Math.Max(s0, s1), w.B, w.Req?.NEd ?? 0));
                break;
            }
        }
        foreach (var ln in res) ln.Planted.Sort((x, y) => x.S0.CompareTo(y.S0));
    }

    /// <summary>
    /// A vazhdon trau <paramref name="o"/> zinxhirin që mbaron te <paramref name="end"/> me trarin <paramref name="last"/>?
    /// Kthen |Δz| te bashkimi (për të zgjedhur zinxhirin më të përshtatshëm) ose null.
    /// </summary>
    static double? Join(VkProject p, List<Element> cols, Item g0, Item last, double end, Item o)
    {
        double gap = o.T0 - end;
        if (gap < -50)
        {
            // mbivendosje (copa të të njëjtit tra): vetëm në të njëjtën kuotë
            double tm = (Math.Max(o.T0, last.T0) + Math.Min(o.T1, last.T1)) / 2;
            double dzo = Math.Abs(o.ZAt(tm) - last.ZAt(tm));
            return dzo < ZTol ? dzo : null;
        }
        double jm = (end + o.T0) / 2;
        double zl = last.ZAt(end) + (jm - end) * last.Slope, zr = o.ZAt(o.T0) + (jm - o.T0) * o.Slope;
        double dz = Math.Abs(zl - zr), hl = last.E.H > 0 ? last.E.H : 500, hr = o.E.H > 0 ? o.E.H : 500;
        if (gap <= 50)
        {
            // takohen: thyerje (kuota e njëjtë); te kolona shkallëzim kur mbivendosen në lartësi; pa kolonë shkallëzim brenda lartësisë
            if (dz < ZTol) return dz;
            var pj = g0.D * jm + g0.D.Perp * g0.Off;
            double ztj = Math.Max(zl, zr);
            if (dz < Math.Max(hl, hr) && cols.Any(c => ColumnAt(c, ztj) && Geo.Inside(ColumnFootprint(c), pj))) return dz;
            return dz <= Math.Min(hl, hr) - 150 ? dz : null;
        }
        if (gap > GapMax) return null;
        // boshllëk: bashkohen vetëm kur kolona e mbush dhe trarët mbivendosen në lartësi
        var pm = g0.D * jm + g0.D.Perp * g0.Off;
        double zt = Math.Max(zl, zr);
        bool bridged = cols.Any(c => ColumnAt(c, zt) && Geo.Inside(ColumnFootprint(c), pm));
        if (!bridged) return null;
        return dz < ZTol || dz < Math.Max(hl, hr) ? dz : null;
    }

    static BeamLine Build(VkProject p, List<Item> chain, List<Element> cols)
    {
        chain = chain.OrderBy(x => x.T0).ToList();
        var d = chain[0].D; double off = chain.Average(x => x.Off);
        double t0 = chain.Min(x => x.T0), t1 = chain.Max(x => x.T1);
        var a = d * t0 + d.Perp * off;
        var ln = new BeamLine { Model = p, Z = chain.Max(x => x.Z), A = a, U = d, S0 = 0, S1 = t1 - t0 };
        ln.Elements.AddRange(chain.Select(x => x.E)); ln.Concrete = Rules.ConcreteClass.Own(p.Info, ln.Elements);
        double bmax = chain.Max(x => x.E.B);
        double ZAt(double s) => ChainZ(chain, s + t0);
        bool ground = chain.All(x => Ground(x.E));
        // kolonat poshtë trarit (maja e kolonës arrin majën e trarit në atë vend)
        foreach (var c in cols)
        {
            double sc = (c.P2.XY - a).Dot(d);
            if (sc < ln.S0 - 1500 || sc > ln.S1 + 1500) continue;
            double zt = Math.Max(ZAt(sc - 250), ZAt(sc + 250));
            double hb = chain.Max(x => x.E.Ground?.H ?? x.E.H);
            if (ground ? !StandsOn(c, zt, zt - hb) : !Holds(c, zt, zt - hb)) continue;
            AddSupport(ln, ColumnFootprint(c), SupportKind.Column, c, bmax);
        }
        // muret pingule (jo ato përgjatë trarit)
        foreach (var w in p.Of(Cat.Wall))
        {
            var wd = (w.P2.XY - w.P1.XY).Unit; var w0 = w.P1.XY; List<P2>? strip = null;
            if (CurveAxis.Of(w) is { } ax)
            {
                // muri me hark: vendi ku e pret boshti i trarëve dhe drejtimi i tij aty
                int k = Enumerable.Range(0, ax.Pts.Count - 1).FirstOrDefault(i => (ax.Pts[i] - a).Dot(d.Perp) * (ax.Pts[i + 1] - a).Dot(d.Perp) <= 0, -1);
                if (k < 0) continue;
                w0 = ax.Pts[k]; wd = (ax.Pts[k + 1] - w0).Unit;
                double uw = ax.Local(w0).X; strip = ax.Band(Math.Max(0, uw - 600), Math.Min(ax.Len, uw + 600), -w.B / 2, w.B / 2);
            }
            if (Math.Abs(wd.Dot(d)) > 0.5) continue;
            double den = d.Cross(wd);
            if (Math.Abs(den) < 1e-6) continue;
            double sw = (w0 - a).Cross(wd) / den;
            double zt = Math.Max(ZAt(sw - 250), ZAt(sw + 250));
            if (ground ? w.P1.Z > zt + 150 || w.P1.Z < zt - 1500 : WallTop(p, w) < zt - 150 || w.P1.Z > zt - 150) continue;
            AddSupport(ln, strip ?? WallFootprint(w), SupportKind.Wall, w, bmax);
        }
        // muret e pjerrëta ndaj traut (nën 60°) që e presin boshtin, dhe muri në drejtimin e traut, te balli i të cilit trau mbaron
        foreach (var w in p.Of(Cat.Wall))
        {
            if (w.Path is not null) continue;
            var wd = (w.P2.XY - w.P1.XY).Unit; double wl = (w.P2.XY - w.P1.XY).Len, cr = d.Cross(wd);
            if (Math.Abs(wd.Dot(d)) <= 0.5 || wl < 1) continue;
            double t0w = (w.P1.XY - a).Dot(d), t1w = (w.P2.XY - a).Dot(d), lo, hi;
            if (Math.Abs(cr) > 0.17)
            {
                double sw = (w.P1.XY - a).Cross(wd) / cr, tw = (w.P1.XY - a).Cross(d) / cr, hw = Math.Min(500, w.B / 2 / Math.Abs(cr));
                if (tw < -w.B / 2 || tw > wl + w.B / 2) continue;
                lo = sw - hw; hi = sw + hw;
                if (lo > ln.S1 + 100 || hi < ln.S0 - 100) continue;
            }
            else
            {
                // boshti i traut brenda trashësisë së murit; ose balli i murit brenda gjerësisë së traut (mur 25 rrafsh me faqen e një trau 70: 22.5 cm larg
                // boshtit); ose trau e prek murin anash (faqe me faqe) dhe hyn përbri tij të paktën 5 cm: betonohen bashkë, jo konsol që mbaron te muri
                double side = Math.Min(Math.Abs((w.P1.XY - a).Dot(d.Perp)), Math.Abs((w.P2.XY - a).Dot(d.Perp))); lo = Math.Min(t0w, t1w); hi = Math.Max(t0w, t1w);
                if (side > w.B / 2 + 50 && (w.B + bmax) / 2 - side < Math.Min(w.B, bmax) / 2 && (side > (w.B + bmax) / 2 + 20 || Math.Min(hi, ln.S1) - Math.Max(lo, ln.S0) < 50)) continue;
                bool at0 = lo < ln.S0 + 100 && hi > ln.S0 - 100, at1 = hi > ln.S1 - 100 && lo < ln.S1 + 100;
                // muri përgjatë traut (jo vetëm te skaji) nuk është mbështetje e vetme
                if (at0 == at1 || Math.Min(hi, ln.S1) - Math.Max(lo, ln.S0) > 0.4 * (ln.S1 - ln.S0)) continue;
                if (at0) { lo = Math.Max(lo, ln.S0 - InWall); hi = Math.Max(hi, ln.S0); } else { hi = Math.Min(hi, ln.S1 + InWall); lo = Math.Min(lo, ln.S1); }
            }
            double zt = Math.Max(ZAt(lo), ZAt(hi));
            if (ground ? w.P1.Z > zt + 150 || w.P1.Z < zt - 1500 : WallTop(p, w) < zt - 150 || w.P1.Z > zt - 150) continue;
            if (ln.Supports.Any(x => x.Lo < hi + 300 && x.Hi > lo - 300)) continue;
            ln.Supports.Add(new BeamSupport { S = (lo + hi) / 2, W = hi - lo, Kind = SupportKind.Wall, El = w });
        }
        // thyerjet pa mbështetje: trarët që takohen me pjerrësi ose kuotë tjetër
        for (int i = 1; i < chain.Count; i++)
        {
            var l = chain[i - 1]; var r = chain[i];
            if (r.T0 - l.T1 > 50 || r.T0 < l.T1 - 50) continue;
            double sj = (l.T1 + r.T0) / 2 - t0;
            double dzj = Math.Abs(l.ZAt(l.T1) - r.ZAt(r.T0)), da = Math.Abs(Math.Atan(r.Slope) - Math.Atan(l.Slope));
            if (dzj < 20 && da < 1.5 * Math.PI / 180) continue;
            if (ln.Supports.Any(x => x.Lo < sj + 1 && x.Hi > sj - 1)) continue;
            ln.Supports.Add(new BeamSupport { S = sj, W = 0, Kind = SupportKind.Knee });
        }
        // aksi i linjës
        foreach (var g in p.Grids)
        {
            var gd = (g.B - g.A); if (gd.Len < 1) continue;
            if (Math.Abs(gd.Unit.Cross(d)) > 0.02) continue;
            if (Math.Abs((a - g.A).Dot(gd.Unit.Perp)) <= 300) { ln.Axis = g.Name; break; }
        }
        ln.Level = p.LevelAt(ln.Z, a + d * (ln.Length / 2), 150)?.Name ?? p.LevelAt(chain.Min(x => Math.Min(x.Z0, x.Z1)), a + d * (ln.Length / 2), 150)?.Name ?? Num.Level(ln.Z);
        return ln;
    }

    /// <summary>Sa hyn trau në murin e të njëjtit drejtim (mm): thellësia e mbështetjes te balli i tij.</summary>
    const double InWall = 300;
    /// <summary>Kolona dhe muri më afër se kaq (mm) janë një mbështetje.</summary>
    const double Touch = 100;

    static void AddSupport(BeamLine ln, List<P2> poly, SupportKind kind, Element el, double bw)
    {
        var sv = poly.Select(q => (S: (q - ln.A).Dot(ln.U), V: (q - ln.A).Dot(ln.V))).ToList();
        if (sv.Min(x => x.V) > bw / 2 - 1 || sv.Max(x => x.V) < -bw / 2 + 1) return;
        // vetëm pjesa e mbështetjes nën traun: muri i pjerrët ndaj tij nuk është më i gjerë se ajo që zë gjerësia e traut
        double s0 = double.MaxValue, s1 = double.MinValue, hb = bw / 2;
        for (int i = 0; i < sv.Count; i++)
        {
            var a = sv[i]; var b = sv[(i + 1) % sv.Count];
            double lo = 0, hi = 1, dv = b.V - a.V;
            if (Math.Abs(dv) < 1e-9) { if (Math.Abs(a.V) > hb) continue; }
            else
            {
                double ta = (-hb - a.V) / dv, tb = (hb - a.V) / dv;
                lo = Math.Max(lo, Math.Min(ta, tb)); hi = Math.Min(hi, Math.Max(ta, tb));
                if (lo > hi) continue;
            }
            foreach (double t in new[] { lo, hi }) { double s = a.S + (b.S - a.S) * t; s0 = Math.Min(s0, s); s1 = Math.Max(s1, s); }
        }
        if (s0 > s1) return;
        if (s1 < ln.S0 - 100 || s0 > ln.S1 + 100) return;
        if (ln.Supports.Any(x => x.Lo < s1 - 1 && x.Hi > s0 + 1)) return;   // e mbuluar nga një tjetër
        // muri ngjitur me kolonën (ose me një mur tjetër): një mbështetje e vetme, jo hapësirë me dritë zero
        if (ln.Supports.FindIndex(x => x.Critical && (s0 - x.Hi is >= -1 and < Touch || x.Lo - s1 is >= -1 and < Touch)) is var k and >= 0)
        {
            var x = ln.Supports[k]; double lo = Math.Min(s0, x.Lo), hi = Math.Max(s1, x.Hi);
            ln.Supports[k] = new BeamSupport { S = x.S, W = hi - lo, Kind = x.Kind, El = x.El, Grid = x.Grid, L0 = lo, L1 = hi };
            return;
        }
        ln.Supports.Add(new BeamSupport { S = (s0 + s1) / 2, W = s1 - s0, Kind = kind, El = el });
    }

    /// <summary>Maja (z) e linjës në pozitën s të planit (para Finish): nga elementi më i afërt.</summary>
    static double PlanTop(BeamLine ln, double s)
    {
        var e = ln.Elements.OrderBy(x => PlanDist(ln, x, s)).First();
        double a = ln.PlanOf(e.P1), b = ln.PlanOf(e.P2);
        return Math.Abs(b - a) < 1e-6 ? Math.Max(e.P1.Z, e.P2.Z) : e.P1.Z + (e.P2.Z - e.P1.Z) * (s - a) / (b - a);
    }

    static double PlanDist(BeamLine ln, Element e, double s)
    {
        double a = ln.PlanOf(e.P1), b = ln.PlanOf(e.P2);
        if (a > b) (a, b) = (b, a);
        return s < a ? a - s : s > b ? s - b : 0;
    }

    /// <summary>
    /// Trarët tërthor: skaji i linjës mbi tra (sekondar mbi primar) ose tra më i lartë në mes. Trau sekondar mund të jetë më poshtë
    /// se primari, sa kohë bie brenda lartësisë së tij.
    /// </summary>
    static void BeamSupports(VkProject p, BeamLine ln, List<BeamLine> all)
    {
        // më i gjeri i pari: trau i ngushtë brenda gjerësisë së një tjetri nuk është mbështetje më vete
        foreach (var o in all.OrderByDescending(x => x.Elements.Max(e => e.B)))
        {
            if (o == ln || Math.Abs(o.U.Dot(ln.U)) > 0.5) continue;
            // pika e prerjes së dy akseve
            double den = ln.U.Cross(o.U);
            if (Math.Abs(den) < 1e-6) continue;
            double s = (o.A - ln.A).Cross(o.U) / den, t = (o.A - ln.A).Cross(ln.U) / den;
            double ob = o.Elements.Max(x => x.B);
            if (t < o.S0 - ob || t > o.S1 + ob) continue;
            if (s < ln.S0 - ob || s > ln.S1 + ob) continue;
            double h = ln.Elements.Max(x => x.H), oh = o.Elements.Max(x => x.H);
            double zl = PlanTop(ln, s), zo = PlanTop(o, t);
            if (zl > zo + ZTol || zl - h < zo - oh - ZTol) continue;
            if (ln.Supports.Any(x => s >= x.Lo - 50 && s <= x.Hi + 50)) continue;   // te kolona
            double wsup = ob / Math.Max(Math.Abs(den), 0.5);
            bool atEnd = s <= ln.S0 + wsup / 2 + 300 || s >= ln.S1 - wsup / 2 - 300;
            if (!atEnd && oh < h + 50 && !(oh >= h - 50 && ByPost(ln, o, s, t, wsup))) continue;
            // trau i gjerë që bie mbi kolonën ose murin (ose deri 20 cm pranë): mban kolona, midis tyre nuk ka hapësirë
            double lo = s - wsup / 2, hi = s + wsup / 2;
            if (ln.Supports.FirstOrDefault(x => x.Critical && lo < x.Hi + 200 && hi > x.Lo - 200) is { } post)
            {
                if (s < post.S && ln.S0 > lo - 50 && !ln.Supports.Any(x => x.S < post.S)) ln.Trim0 = post.Lo;
                if (s > post.S && ln.S1 < hi + 50 && !ln.Supports.Any(x => x.S > post.S)) ln.Trim1 = post.Hi;
                continue;
            }
            if (ln.Supports.Any(x => x.Kind == SupportKind.Beam && lo < x.Hi - 1 && hi > x.Lo + 1)) continue;
            var oe = o.Elements.OrderBy(x => ((x.P1.XY + x.P2.XY) * 0.5 - (o.A + o.U * t)).Len).First();
            ln.Supports.RemoveAll(x => x.Kind == SupportKind.Knee && Math.Abs(x.S - s) <= wsup / 2 + 50);
            ln.Supports.Add(new BeamSupport { S = s, W = wsup, Kind = SupportKind.Beam, El = oe });
            o.Carried.Add((t, ln.Elements.Max(x => x.B), ln));
        }
    }

    /// <summary>
    /// Trau kalon anash kolonës ose murit (deri <see cref="NearPost"/> larg) dhe takon aty trarin tërthor që mbështetet mbi të: reaksioni
    /// shkon drejt e te kolona, prandaj vendi është mbështetje e tërthortë, jo mes i hapësirës. Vetëm larg mbështetjeve të veta të traut.
    /// </summary>
    static bool ByPost(BeamLine ln, BeamLine o, double s, double t, double wsup)
    {
        double hb = ln.Elements.Max(x => x.B) / 2;
        return o.Supports.Any(x => x.Critical && Math.Max(x.Lo - (t + hb), t - hb - x.Hi) <= NearPost)
               && ln.Supports.All(x => !x.Critical || Math.Max(x.Lo - (s + wsup / 2), s - wsup / 2 - x.Hi) >= OwnSpan);
    }
    const double NearPost = 300, OwnSpan = 1000;

    static void Finish(VkProject p, BeamLine ln)
    {
        ln.Supports.Sort((x, y) => x.S.CompareTo(y.S));
        if (ln.Trim0 is { } t0) ln.S0 = Math.Max(ln.S0, t0);
        if (ln.Trim1 is { } t1) ln.S1 = Math.Min(ln.S1, t1);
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
        if (ln.Supports.Any(x => x.Kind != SupportKind.Knee))
        {
            var f = ln.Supports.First(x => x.Kind != SupportKind.Knee); var l = ln.Supports.Last(x => x.Kind != SupportKind.Knee);
            if (ln.S0 >= f.Lo - 150) ln.S0 = Math.Min(ln.S0, f.Lo);
            if (ln.S1 <= l.Hi + 150) ln.S1 = Math.Max(ln.S1, l.Hi);
        }
        else
        {
            // pa mbështetje të njohura: skajet si mbështetje pa gjerësi
            ln.Supports.Insert(0, new BeamSupport { S = ln.S0, W = 0, Kind = SupportKind.None });
            ln.Supports.Add(new BeamSupport { S = ln.S1, W = 0, Kind = SupportKind.None });
        }
        var sup = ln.Supports.ToList();
        // ---- hapësirat në plan: (majtas, djathtas, s0, s1), elementi dhe maja te nyjet
        var defs = new List<(BeamSupport? A, BeamSupport? B, double S0, double S1)>();
        if (sup[0].Lo > ln.S0 + 100) defs.Add((null, sup[0], ln.S0, sup[0].S));
        for (int k2 = 1; k2 < sup.Count; k2++) defs.Add((sup[k2 - 1], sup[k2], sup[k2 - 1].S, sup[k2].S));
        if (sup[^1].Hi < ln.S1 - 100) defs.Add((sup[^1], null, sup[^1].S, ln.S1));
        if (defs.Count == 0) return;
        var els = defs.Select(x => ln.Elements.OrderBy(e => PlanDist(ln, e, (x.S0 + x.S1) / 2)).First()).ToList();
        double ElZ(Element e, double s)
        {
            double a = ln.PlanOf(e.P1), b = ln.PlanOf(e.P2);
            return Math.Abs(b - a) < 1e-6 ? Math.Max(e.P1.Z, e.P2.Z) : e.P1.Z + (e.P2.Z - e.P1.Z) * (s - a) / (b - a);
        }
        var za = defs.Select((x, i) => ElZ(els[i], x.S0)).ToArray();
        var zb = defs.Select((x, i) => ElZ(els[i], x.S1)).ToArray();
        // trau horizontal: maja e njëjtë në të dy skajet (pa zhurmën e eksportit)
        for (int i = 0; i < defs.Count; i++)
            if (Math.Abs(za[i] - zb[i]) < 2) { double zm = Math.Max(za[i], zb[i]); za[i] = zb[i] = zm; }
        // nyjet e vazhduara (thyerje ose drejt): një kuotë e vetme te aksi; çdo ndryshim tjetër është shkallëzim
        for (int i = 1; i < defs.Count; i++)
            if (Math.Abs(zb[i - 1] - za[i]) < 2)
            {
                double zm = Math.Max(zb[i - 1], za[i]);
                bool fl = Math.Abs(za[i - 1] - zb[i - 1]) < 1e-9, fr = Math.Abs(za[i] - zb[i]) < 1e-9;
                zb[i - 1] = zm; za[i] = zm;
                if (fl) za[i - 1] = zm;
                if (fr) zb[i] = zm;
            }
        // ---- koordinata e shtrirë: s0 i nyjes së parë mbetet si në plan, pastaj gjatësia përgjatë aksit
        int n = defs.Count;
        var cos = new double[n]; var sin = new double[n]; var u0 = new double[n]; var u1 = new double[n];
        for (int i = 0; i < n; i++)
        {
            double ds = defs[i].S1 - defs[i].S0, dz = zb[i] - za[i], L = Math.Sqrt(ds * ds + dz * dz);
            cos[i] = L > 1e-6 ? ds / L : 1; sin[i] = L > 1e-6 ? dz / L : 0;
            if (Math.Abs(sin[i]) < 1e-9) { cos[i] = 1; sin[i] = 0; }
            u0[i] = i == 0 ? defs[0].S0 : u1[i - 1];
            u1[i] = u0[i] + (cos[i] == 1 ? ds : L);
        }
        double Uof(double sPlan)
        {
            int i = 0;
            for (int j = 0; j < n; j++) if (sPlan >= defs[j].S0 - 1e-6) i = j;
            return u0[i] + (sPlan - defs[i].S0) / cos[i];
        }
        // mbështetjet në koordinatën e shtrirë
        var map = new Dictionary<BeamSupport, BeamSupport>();
        foreach (var x in sup)
        {
            int il = defs.FindIndex(q => q.B == x), ir = defs.FindIndex(q => q.A == x);
            if (il < 0) il = ir; if (ir < 0) ir = il;
            double su = il >= 0 ? (defs[il].B == x ? u1[il] : u0[il]) : Uof(x.S);
            double lo = su - (x.S - x.Lo) / (il >= 0 ? cos[il] : 1), hi = su + (x.Hi - x.S) / (ir >= 0 ? cos[ir] : 1);
            bool sym = Math.Abs((su - lo) - (hi - su)) < 0.01;
            map[x] = new BeamSupport { S = su, W = hi - lo, Kind = x.Kind, El = x.El, Grid = x.Grid, L0 = sym ? null : lo, L1 = sym ? null : hi };
        }
        double plan0 = ln.S0, plan1 = ln.S1;
        ln.S0 = Uof(plan0); ln.S1 = Uof(plan1);
        ln.Supports.Clear();
        ln.Supports.AddRange(sup.Select(x => map[x]));
        for (int c2 = 0; c2 < ln.Carried.Count; c2++) ln.Carried[c2] = (Uof(ln.Carried[c2].S), ln.Carried[c2].B, ln.Carried[c2].Line);
        for (int i = 0; i < n; i++)
        {
            var el = els[i];
            ln.Spans.Add(new BeamSpan
            {
                I = i, Left = defs[i].A is { } A0 ? map[A0] : null, Right = defs[i].B is { } B0 ? map[B0] : null,
                S0 = u0[i], S1 = u1[i], B = el.B, H = el.Ground?.H ?? el.H, El = el, Z0 = za[i], Z1 = zb[i], P0 = defs[i].S0, Cos = cos[i], Sin = sin[i],
            });
        }
        // pamja e shtrirë: maja e vazhduar te thyerjet, kërcim te shkallëzimet; më e larta = 0
        double offv = 0;
        for (int i = 0; i < n; i++)
        {
            if (i > 0) offv += za[i] - zb[i - 1];
            ln.Spans[i].Off = offv;
        }
        double mx = ln.Spans.Max(x => x.Off);
        if (ln.Spans.All(x => !x.Sloped)) foreach (var x in ln.Spans) x.Off = x.Z0 - ln.Z;
        else foreach (var x in ln.Spans) x.Off -= mx;
        foreach (var x in ln.Spans) x.Req = ReqOf(ln, x);
        // marka nga Revit: "T1-2" → "T1"
        var marks = ln.Elements.Select(e => e.Mark.Split('-')[0].Trim()).Where(m => m.Length > 0).Distinct().ToList();
        if (marks.Count == 1) ln.Mark = marks[0];
    }

    /// <summary>
    /// As,nev i hapësirës nga I/M/J i elementeve të MIDAS-it/Revit-it. Elementi që mbulon gjithë hapësirën
    /// (ose më shumë se një hapësirë) i jep I/M/J drejtpërdrejt; kur hapësira ka disa elemente merret mbështjellësja.
    /// </summary>
    static SpanReq ReqOf(BeamLine ln, BeamSpan sp)
    {
        var q = ForceDesign.Span(ln, sp) ?? ReqOfElements(ln, sp); if (!q.Known && ForceDesign.Span(ln, sp, true) is { } est) q = est;
        if (sp.El.Ground?.Spans.FirstOrDefault(x => Math.Abs(x.S0 - sp.S0) < 5 && Math.Abs(x.S1 - sp.S1) < 5) is not { } g) return q;
        // trau i themelit: llogaritja mbi tokë elastike dhe, kur ka, As i MIDAS-it – më i madhi
        var a = g.Req;
        return !q.Known ? a : new SpanReq(Math.Max(a.TopI, q.TopI), Math.Max(a.TopM, q.TopM), Math.Max(a.TopJ, q.TopJ), Math.Max(a.BotI, q.BotI),
                                          Math.Max(a.BotM, q.BotM), Math.Max(a.BotJ, q.BotJ), Math.Max(a.Shear, q.Shear), true);
    }

    static SpanReq ReqOfElements(BeamLine ln, BeamSpan sp)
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
        if (JointColumn(p, s, z) is not { Req: { NEdMin: > 0 } q } col) return 0;
        double area = Section.Of(col).Area;
        return area > 0 ? Rules.Confinement.Nu(q.NEdMin, area, r.Of(col)) : 0;
    }

    /// <summary>Kolona që ngjesh nyjen: ajo sipër saj, ose ajo poshtë kur sipër nuk ka.</summary>
    static Element? JointColumn(VkProject p, BeamSupport s, double z)
    {
        if (s.Kind != SupportKind.Column || s.El is null) return null; var at = s.El.P2.XY;
        return p.Of(Cat.Column).FirstOrDefault(c => (c.P1.XY - at).Len < 100 && Math.Abs(c.P1.Z - z) < 400 && c.P2.Z > z + 100) ?? s.El;
    }

    /// <summary>νd te nyja nga ngarkesa e përhershme G, kur kolona nuk ka ende forca nga analiza; null kur ato janë, ose kur N nuk dihet. Vetëm për vërejtje: tërmeti e ul te kolonat e skajit.</summary>
    public static double? NuDead(VkProject p, BeamSupport s, double z, Rules.Urim r)
    {
        if (JointColumn(p, s, z) is not { } col || col.Req is { NEdMin: > 0 } || p.Results is { Members.Count: > 0 }) return null;
        Dictionary<string, double> n; lock (DeadLock) n = p.DeadN ??= Takedown.Of(p, r, 0);
        double area = Section.Of(col).Area; return area > 0 && n.TryGetValue(col.Id, out double v) && v > 0 ? Rules.Confinement.Nu(v, area, r.Of(col)) : null;
    }
    static readonly object DeadLock = new();

    // ================================================================== grupet dhe pozicionet

    /// <summary>
    /// Çelësi i gjeometrisë dhe i armimit (relativ ndaj A, U dhe Z): linjat me të njëjtin çelës janë identike, edhe në akse të ndryshme.
    /// Akset e mbështetjeve janë pjesë e çelësit (rrathët e pamjes vlejnë për të gjitha), po ashtu marka e dhënë nga modeli.
    /// </summary>
    public static string Key(BeamLine ln)
    {
        string R(double v) => Num.K(v, 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var sb = new System.Text.StringBuilder(ShapeKey(ln));
        foreach (var x in ln.Rebar.OrderBy(x => x.Part).ThenBy(x => ln.SOf(x.Curve[0])).ThenBy(x => x.Curve[0].Z))
            sb.Append($"{x.Part}{x.Dia}x{x.Count}:{string.Join(",", x.Curve.Select(q => $"{R(ln.SOf(q))}/{R(ln.VOf(q))}/{R(q.Z - ln.Z)}"))};");
        return sb.ToString();
    }

    /// <summary>Pjesa e gjeometrisë te <see cref="Key"/>: vendi ose akset, mbështetjet, seksionet dhe kolonat mbi tra.</summary>
    internal static string ShapeKey(BeamLine ln)
    {
        string R(double v) => Num.K(v, 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var sb = new System.Text.StringBuilder();
        // pa aks: vendi i saktë mbetet në çelës (vetëm katet bashkohen)
        string at = ln.Axis.Length > 0 && ln.Supports.Any(s => s.Grid.Length > 0) ? "" : $"{R(ln.A.X)},{R(ln.A.Y)},{Num.K(ln.U.X * 1000, 1)},{Num.K(ln.U.Y * 1000, 1)}";
        sb.Append($"{ln.Mark}{ln.Concrete}|{at}|{R(ln.S0)},{R(ln.S1)}|");
        foreach (var s in ln.Supports) sb.Append($"{s.Kind}:{s.Grid}:{R(s.S)}:{R(s.W)};");
        foreach (var s in ln.Spans) sb.Append($"{R(s.B)}x{R(s.H)}@{R(s.Off)};");
        foreach (var z in ln.Planted) sb.Append($"{z.Label}:{R(z.S0)}:{R(z.S1)};");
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
        // tipi: kopjet e ndryshuara me dorë numërohen me tipin e tyre
        bool hand = lines.Any(l => l.Family.Length > 0);
        var types = groups.GroupBy(g => !hand ? "" + groups.IndexOf(g) : g.Rep.Family.Length > 0 ? g.Rep.Family : Rules.BeamHand.Hash(Key(g.Rep)))
                          .Select(t => (All: t.OrderBy(g => g.Rep.Family.Length > 0 ? 1 : 0).ToList(), Rep: t.SelectMany(g => g.Lines).OrderByDescending(l => l.Z).First()));
        // renditja: sipas aksit (shkronjat, pastaj numrat), pastaj kuota
        var order = types.OrderBy(g => g.Rep.Axis.Length > 0 && char.IsDigit(g.Rep.Axis[0]) ? 1 : 0)
                         .ThenBy(g => g.Rep.Axis, NaturalComparer.Instance).ThenBy(g => g.Rep.A.X).ThenBy(g => g.Rep.A.Y)
                         .ThenByDescending(g => g.Rep.Z).ToList();
        groups = order.SelectMany(t => t.All).ToList();
        var next = new Dictionary<string, int>();
        var taken = new HashSet<string>(groups.Select(g => g.Rep.Mark).Where(m => m.Length > 0));
        foreach (var t in order)
        {
            string mark = t.Rep.Mark;
            if (mark.Length == 0 || order.Count(o => o.Rep.Mark == mark) > 1)
            {
                // trarët e themelit: TT1…; lidhësit: TL1, TL2…; të tjerët T1, T2…
                string pre = t.Rep.Elements.Any(Footings.IsRib) ? "TT" : t.Rep.Elements.Any(Footings.IsTie) ? "TL" : "T";
                int n = next.GetValueOrDefault(pre, 1);
                while (taken.Contains($"{pre}{n}")) n++;
                mark = $"{pre}{n++}";
                next[pre] = n;
                taken.Add(mark);
            }
            // variantet me dorë të tipit: T7, T7a, T7b …
            for (int i = 0; i < t.All.Count; i++)
            {
                string m = i == 0 ? mark : mark + (char)('a' + Math.Min(i - 1, 25)); if (i > 0) while (taken.Contains(m)) m += "'";
                if (i > 0) taken.Add(m);
                foreach (var l in t.All[i].Lines) l.Mark = m;
                Positions(t.All[i]);
            }
        }
        return groups;
    }

    /// <summary>Linjat ende pa armim (sapo të vizatuara): marka të përkohshme T1, T2… me të njëjtën renditje si <see cref="Group"/>, që në plan të kenë emër.</summary>
    public static void NameBare(List<BeamLine> lines)
    {
        var taken = new HashSet<string>(lines.Select(l => l.Mark)); int n = 1;
        foreach (var g in lines.Where(l => l.Mark.Length == 0).GroupBy(Key).Select(g => (Rep: g.OrderByDescending(l => l.Z).First(), All: g.ToList()))
                               .OrderBy(g => g.Rep.Axis.Length > 0 && char.IsDigit(g.Rep.Axis[0]) ? 1 : 0).ThenBy(g => g.Rep.Axis, NaturalComparer.Instance)
                               .ThenBy(g => g.Rep.A.X).ThenBy(g => g.Rep.A.Y).ThenByDescending(g => g.Rep.Z))
        {
            string pre = g.Rep.Elements.Any(Footings.IsRib) ? "TT" : g.Rep.Elements.Any(Footings.IsTie) ? "TL" : "T";
            while (!taken.Add($"{pre}{n}")) n++;
            foreach (var l in g.All) l.Mark = $"{pre}{n}";
        }
    }

    static readonly string[] PartOrder = { BeamPart.BotCont, BeamPart.BotLayer2, BeamPart.TopCont, BeamPart.TopLayer2, BeamPart.TopExtra, BeamPart.BotExtra, BeamPart.BotFit, BeamPart.TopFit, BeamPart.Side, BeamPart.Stirrup, BeamPart.Hanger };

    /// <summary>Pozicionet e grupit: copat e njëjta (Ø, forma, gjatësia) marrin të njëjtin numër; numri shkruhet te Mark i çdo bashkësie.</summary>
    internal static void Number(BeamLine ln) { var g = new BeamGroup(); g.Lines.Add(ln); Positions(g); }

    static void Positions(BeamGroup g)
    {
        var rep = g.Rep;
        var sets = Ordered(rep);
        var keyNr = new Dictionary<string, int>();
        int nr = 1;
        foreach (var x in sets)
        {
            var sk = Sketch(rep, x);
            bool tie = BeamPart.IsStirrup(x.Part);
            string key = $"{(tie ? "S" : "L")}|{x.Dia}|{x.Shape}|{Math.Round(x.BarLength / 10)}|{(tie ? TieForm(sk) : string.Join(";", sk.Select(q => $"{Num.K(q.X, 5)},{Num.K(q.Y, 5)}")))}";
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

    /// <summary>
    /// Forma e stafës pa vendin e saj në prerje dhe pa anën nga e cila nis: dy stafat e brendshme të njëjta të një trau të gjerë
    /// janë një pozicion me dy copë për çdo hap, jo dy pozicione.
    /// </summary>
    static string TieForm(List<P2> sk)
    {
        if (sk.Count == 0) return "";
        double x0 = sk.Min(q => q.X), x1 = sk.Max(q => q.X), y0 = sk.Min(q => q.Y);
        string Of(Func<P2, double> u) => string.Join(";", sk.Select(q => (U: Num.K(u(q), 5), V: Num.K(q.Y - y0, 5))).Distinct().OrderBy(q => q.U).ThenBy(q => q.V).Select(q => $"{q.U},{q.V}"));
        string a = Of(q => q.X - x0), b = Of(q => x1 - q.X);
        return string.CompareOrdinal(a, b) <= 0 ? a : b;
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
            return x.Curve.Select(q => new P2(ln.VOf(q), ln.ZRel(q))).ToList();
        // forma e vërtetë në rrafshin vertikal të trarit, e rrotulluar që segmenti më i gjatë të jetë horizontal
        var raw = x.Curve.Select(q => new P2(ln.PlanOf(q), q.Z)).ToList();
        int li = Enumerable.Range(1, Math.Max(1, raw.Count - 1)).Where(i => i < raw.Count)
                           .OrderByDescending(i => (raw[i] - raw[i - 1]).Len).DefaultIfEmpty(0).First();
        double th = 0;
        if (li > 0)
        {
            var dv = raw[li] - raw[li - 1];
            if (dv.X < 0) dv = dv * -1;
            if (Math.Abs(dv.Y) > 1e-6 * dv.Len) th = Math.Atan2(dv.Y, dv.X);
        }
        double cs = Math.Cos(-th), sn = Math.Sin(-th);
        var pts = raw.Select(q => (S: q.X * cs - q.Y * sn, Z: q.X * sn + q.Y * cs)).ToList();
        double s0 = pts.Min(q => q.S);
        double zh = pts[li].Z;
        return pts.Select(q => new P2(Math.Round(q.Z - zh, 3), Math.Round(q.S - s0, 3))).ToList();
    }
}

/// <summary>Pjesët e armimit të trarit (RebarSet.Part).</summary>
public static class BeamPart
{
    /// <summary>Poshtë, vazhdues (copat çdo dy akse, mbivendosje mbi mbështetje).</summary>
    public const string BotCont = "PV";
    /// <summary>Poshtë, shtresa e dytë: kur shufrat nuk nxënë në një shtresë (EC2 8.2).</summary>
    public const string BotLayer2 = "P2";
    /// <summary>Sipër, vazhdues (copat me mbivendosje në mes të hapësirës).</summary>
    public const string TopCont = "SV";
    /// <summary>Sipër, vazhdues, shtresa e dytë: kur shufrat nuk nxënë në një shtresë (EC2 8.2).</summary>
    public const string TopLayer2 = "S2";
    /// <summary>Shtesë sipër mbi mbështetje.</summary>
    public const string TopExtra = "SS";
    /// <summary>Shtesë poshtë në hapësirë.</summary>
    public const string BotExtra = "PS";
    /// <summary>Montim poshtë: shufra e hollë te këndi i stafës së brendshme, ku nuk ka shufër kryesore (EC2 8.5(1)).</summary>
    public const string BotFit = "MP";
    /// <summary>Montim sipër.</summary>
    public const string TopFit = "MS";
    /// <summary>Hekur anësor (h ≥ 60 cm).</summary>
    public const string Side = "AN";
    /// <summary>Stafat.</summary>
    public const string Stirrup = "ST";
    /// <summary>Stafat varëse (EC2 9.2.5) ku mbështetet trau sekondar.</summary>
    public const string Hanger = "VA";

    public static bool IsStirrup(string p) => p is Stirrup or Hanger;
    public static bool IsTop(string p) => p is TopCont or TopLayer2 or TopExtra or TopFit;
    public static bool IsBottom(string p) => p is BotCont or BotLayer2 or BotExtra or BotFit;
    /// <summary>Montim: vazhdues si kryesoret, por i hollë.</summary>
    public static bool IsFit(string p) => p is BotFit or TopFit;
}
