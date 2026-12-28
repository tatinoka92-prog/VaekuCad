using System.Text.Json.Serialization;
using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>Një pikë e vizatuar te pamja e murit: u nga fillimi i murit (ose nga fundi, brenda), z nga dyshemeja e katit; mm.</summary>
public sealed class HandWallPt
{
    public double U { get; set; }
    /// <summary>U matet nga fundi i murit: pika mbetet te vendi i saj kur muri zgjatet nga ana tjetër.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool End { get; set; }
    public double Z { get; set; }
    public HandWallPt Copy() => (HandWallPt)MemberwiseClone();
}

/// <summary>Shufra (ose rreshti i shufrave të njëjta) që inxhinieri vizaton në pamjen e murit, përveç rrjetës dhe koloncinave.</summary>
public sealed class HandWallBar
{
    public string Id { get; set; } = "";
    public int Dia { get; set; } = 12;
    /// <summary>Faqja: +1, −1; 0 = në të dyja.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Face { get; set; }
    public List<HandWallPt> Pts { get; set; } = new();
    /// <summary>Sa copa të barabarta dhe hapi mes tyre (mm), pingul me shufrën, brenda faqes.</summary>
    public int Count { get; set; } = 1;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Step { get; set; }
    /// <summary>Kthim 90° në trashësinë e murit te fillimi dhe te fundi.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Hook0 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Hook1 { get; set; }
    public HandWallBar Copy() { var c = (HandWallBar)MemberwiseClone(); c.Pts = Pts.Select(q => q.Copy()).ToList(); return c; }
}

/// <summary>Stafë e brendshme e koloncinës: nga rreshti A te rreshti B; A = B është stafë C përmes trashësisë.</summary>
public sealed class HandLink
{
    public double A { get; set; }
    public double B { get; set; }
    [JsonIgnore] public bool Open => Math.Abs(A - B) < 1;
}

/// <summary>
/// Koloncina (elementi me stafa) siç e do inxhinieri: rreshtat e shufrave (një shufër në secilën faqe) dhe stafat e brendshme. Rreshtat
/// maten nga faqja e skajit brenda murit, ose me shenjë nga qendra kur koloncina është në trup; stafa e jashtme i përfshin gjithmonë.
/// </summary>
public sealed class HandBound
{
    public double U { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool End { get; set; }
    /// <summary>+1: skaji ku nis shtylla e murit; −1: ku mbaron; 0: koloncinë në trup.</summary>
    public int In { get; set; }
    /// <summary>null = rreshtat e programit.</summary>
    public List<double>? Rows { get; set; }
    /// <summary>null = stafat e programit (2–3, 4–5 …); bosh = vetëm e jashtmja.</summary>
    public List<HandLink>? Ties { get; set; }
    /// <summary>Koloncina e programit në trup nuk vihet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Gone { get; set; }
    public HandBound Copy() { var c = (HandBound)MemberwiseClone(); c.Rows = Rows?.ToList(); c.Ties = Ties?.Select(t => new HandLink { A = t.A, B = t.B }).ToList(); return c; }
    [JsonIgnore] public bool Empty => Rows is null && Ties is null && !Gone;
}

/// <summary>Shufrat rreth një hapjeje; null = si i vë programi.</summary>
public sealed class HandOpening
{
    /// <summary>Mesi i hapjes dhe parapeti (kuota e poshtme nga dyshemeja e katit).</summary>
    public double U { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool End { get; set; }
    public double Z { get; set; }
    /// <summary>Dritarja: shufra në secilën anë dhe faqe, Ø i tyre dhe Ø i diagonaleve (0 = pa diagonale).</summary>
    public int? N { get; set; }
    public int? Dia { get; set; }
    public int? Diag { get; set; }
    /// <summary>Arkitra mbi derë: shufra poshtë (sipër po aq), Ø i tyre, Ø dhe hapi i stafave.</summary>
    public int? Bars { get; set; }
    public int? BarDia { get; set; }
    public int? Hoop { get; set; }
    public double? Step { get; set; }
    [JsonIgnore] public bool Empty => N is null && Dia is null && Diag is null && Bars is null && BarDia is null && Hoop is null && Step is null;
    public HandOpening Copy() => (HandOpening)MemberwiseClone();
}

/// <summary>Armimi me dorë i një kati të murit; 0 ose null = si e vë programi.</summary>
public sealed class HandWallLevel
{
    /// <summary>Emri i katit (dyshemeja).</summary>
    public string Level { get; set; } = "";
    /// <summary>Vertikalet e trupit: Ø (te bazamenti ato nga brenda), Ø nga dheu dhe hapi (mm).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Dv { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int DvOut { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Sv { get; set; }
    /// <summary>Horizontalet: Ø dhe hapi (mm).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Dh { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Sh { get; set; }
    /// <summary>Vertikalet e koloncinave dhe stafat e tyre: Ø, hapi te skajet e katit dhe në mes, gjatësia e zonës poshtë dhe lart (mm).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int De { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Dst { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double S1 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double S2 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Bot { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Top { get; set; }
    public List<HandBound> Bounds { get; set; } = new();
    public List<HandWallBar> Bars { get; set; } = new();
    public List<HandOpening> Openings { get; set; } = new();

    [JsonIgnore] public bool Runs => S1 > 0 || S2 > 0 || Bot > 0 || Top > 0;
    [JsonIgnore] public bool Empty => Dv == 0 && DvOut == 0 && Sv <= 0 && Dh == 0 && Sh <= 0 && De == 0 && Dst == 0 && !Runs && Bounds.All(b => b.Empty) && Bars.Count == 0 && Openings.All(o => o.Empty);
    public HandWallLevel Copy()
    {
        var c = (HandWallLevel)MemberwiseClone(); c.Bounds = Bounds.Select(b => b.Copy()).ToList(); c.Bars = Bars.Select(b => b.Copy()).ToList(); c.Openings = Openings.Select(o => o.Copy()).ToList(); return c;
    }
}

/// <summary>
/// Muri i armuar me dorë te dritarja "Armimi", kat për kat: rrjeta, koloncinat me stafat e tyre, shufrat rreth hapjeve dhe shufrat e
/// vizatuara. Detajuesi i zbaton mbi vlerat e programit; kontrolli i gjykon.
/// </summary>
public sealed class HandWall
{
    /// <summary><see cref="WallDetailer.Key"/>: elementi i katit më të ulët.</summary>
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public List<HandWallLevel> Levels { get; set; } = new();
    [JsonIgnore] public bool Empty => Levels.All(l => l.Empty);
    public HandWallLevel? Of(string level) => Levels.LastOrDefault(l => l.Level == level);
    public HandWall Copy() => new() { Key = Key, Label = Label, Levels = Levels.Select(l => l.Copy()).ToList() };

    /// <summary>u e murit nga vlera e ruajtur, dhe anasjelltas (nga skaji më i afërt).</summary>
    public static double U(WallStorey st, double u, bool end) => end ? st.U1 - u : st.U0 + u;
    public static (double U, bool End) From(WallStorey st, double u) => u - st.U0 <= st.U1 - u ? (Math.Round(u - st.U0, 1), false) : (Math.Round(st.U1 - u, 1), true);
}

public static partial class WallDetailer
{
    /// <summary>Emri me të cilin ruhen ndryshimet e një kati.</summary>
    public static string LevelKey(WallStorey st) => st.BaseName;

    /// <summary>Koloncina e katit që i përgjigjet vendit të ruajtur (i njëjti skaj ose e njëjta qendër, brenda 12 cm).</summary>
    internal static WallZone? Find(WallLevel L, HandBound b)
    {
        double u = HandWall.U(L.St, b.U, b.End);
        return L.Zones.Where(z => In(z) == b.In && Math.Abs(z.End.Face - u) <= 120).OrderBy(z => Math.Abs(z.End.Face - u)).FirstOrDefault();
    }
    /// <summary>Ana ku shtrihet koloncina nga skaji i saj; 0 në trup.</summary>
    internal static int In(WallZone z) => z.End.Kind == EndKind.Mid ? 0 : z.End.In;
    /// <summary>u e rreshtit nga vlera e ruajtur: nga faqja e skajit brenda, ose nga qendra.</summary>
    internal static double Row(WallZone z, double x) => z.End.Face + (In(z) is var i && i == 0 ? 1 : i) * x;
    internal static double Rel(WallZone z, double u) => Math.Round((u - z.End.Face) * (In(z) is var i && i == 0 ? 1 : i), 1);

    /// <summary>
    /// Koloncinat e katit sipas dorës: rreshtat, stafat, koloncinat e reja dhe ato të hequra; pastaj vertikalet e trupit vihen përsëri
    /// ndërmjet tyre me hapin e katit.
    /// </summary>
    static void ByHand(WallLevel L, WallPlan pl, Urim r)
    {
        if (L.Hand is not { Bounds.Count: > 0 } h || h.Bounds.All(b => b.Empty)) return;
        var st = L.St; double c = pl.CoverIn, hw = (pl.EndDia(st) + pl.DstOf(L)) / 2.0, least = c + pl.DstOf(L) + (pl.Crank ? pl.HorDia(st) : 0) + pl.EndDia(st) / 2.0;
        foreach (var b in h.Bounds.Where(b => !b.Empty))
        {
            var z = Find(L, b); double u = HandWall.U(st, b.U, b.End);
            if (b.Gone) { if (z is not null && (z.End.Kind == EndKind.Mid || !pl.Seismic)) L.Zones.Remove(z); continue; }
            bool fresh = z is null;
            if (z is null)
            {
                // koloncinë e re: te një skaj që s'e ka, ose në trup brenda një shtylle të murit
                if (b.Rows is not { Count: > 1 }) continue; var q = L.Piers.FirstOrDefault(q => b.In > 0 ? Math.Abs(q.A - u) < 120 : b.In < 0 ? Math.Abs(q.B - u) < 120 : u > q.A && u < q.B); if (q.EA is null) continue;
                var e = b.In > 0 ? q.EA : b.In < 0 ? q.EB : new WallEnd { Kind = EndKind.Mid, Face = u, Far = u, In = +1 }; if (e.Kind == EndKind.Column) continue; z = new WallZone { End = e, HoopA = double.NaN, HoopB = double.NaN, Added = true };
            }
            var was = z.Bars.OrderBy(x => x).ToList(); bool whole = L.Piers.Any(q => z.End.Face > q.A - 1 && z.End.Face < q.B + 1 && z.Lc >= q.B - q.A - 1);
            if (b.Rows is { Count: > 1 } rows)
            {
                var pier = L.Piers.FirstOrDefault(q => z.End.Face > q.A - 1 && z.End.Face < q.B + 1); if (pier.EA is null) continue; double lo = Math.Min(pier.A, was.Count > 0 ? was[0] - least : pier.A) + least, hi = Math.Max(pier.B, was.Count > 0 ? was[^1] + least : pier.B) - least;
                var at = rows.Select(x => Row(z, x)).Select(x => Math.Clamp(x, lo, hi)).ToList();
                // rreshti te faqja e skajit nuk hiqet dhe nuk zhvendoset: stafa e jashtme kthehet rreth tij; te shtyllëza e tërë, të dy
                if (was.Count > 0 && In(z) != 0) { if (In(z) > 0 || whole) { at.RemoveAll(x => x < was[0] + 30); at.Add(was[0]); } if (In(z) < 0 || whole) { at.RemoveAll(x => x > was[^1] - 30); at.Add(was[^1]); } }
                at.Sort(); for (int i = at.Count - 1; i > 0; i--) if (at[i] - at[i - 1] < 30) at.RemoveAt(i); if (at.Count < 2) continue;
                if (fresh && L.Zones.Any(o => o.Bars.Count > 0 && o.Bars.Min() < at[^1] + 60 && o.Bars.Max() > at[0] - 60)) continue;
                z.Bars.Clear(); z.Bars.AddRange(In(z) < 0 ? Enumerable.Reverse(at) : at); z.ByHand = true; bool rev = z.HoopA > z.HoopB;
                double min = was.Count > 0 && Math.Abs(was[0] - at[0]) < 5 ? z.Min : at[0] - hw, max = was.Count > 0 && Math.Abs(was[^1] - at[^1]) < 5 ? z.Max : at[^1] + hw;
                if (fresh && z.End.Kind is EndKind.CornerOther or EndKind.Tee) { double far = z.End.Far + z.End.In * (c + pl.DstOf(L) / 2.0); if (z.End.In > 0) min = far; else max = far; }
                (z.HoopA, z.HoopB) = rev || fresh && In(z) < 0 ? (max, min) : (min, max); double d = pl.EndDia(st) / 2.0;
                if (!whole) z.Lc = In(z) == 0 ? at[^1] - at[0] + 2 * d : In(z) > 0 ? at[^1] + d - z.End.Face : z.End.Face - at[0] + d; if (!whole && z.End.Kind == EndKind.CornerOwn) z.Lc = Math.Max(z.Lc - z.End.OtherT, 0);
                if (fresh) L.Zones.Add(z);
            }
            if (b.Ties is { } ties) { z.Ties = Links(z, ties); z.ByHand = true; }
        }
        L.Zones.Sort((x, y) => x.Min.CompareTo(y.Min)); L.Us.Clear(); foreach (var q in L.Piers) Web(L, pl, q.A, q.B, q.EA, q.EB); L.Us.Sort((x, y) => x.U.CompareTo(y.U));
    }

    /// <summary>Stafat e brendshme të koloncinës (u e dy rreshtave) siç i vë programi: 2–3, 4–5 …; te kthesa numërohen prej saj.</summary>
    internal static List<(double A, double B)> AutoLinks(WallPlan pl, WallZone z)
    {
        var b = z.Bars.OrderBy(x => x).ToList(); int i = 1; if (z.Bend is { } bend) { if (z.End.In < 0) b.Reverse(); if (bend.Owner(pl)) b.RemoveAt(0); i = 0; }
        var res = new List<(double, double)>(); for (; i + 1 <= b.Count - 2; i += 2) res.Add((Math.Min(b[i], b[i + 1]), Math.Max(b[i], b[i + 1]))); return res;
    }
    /// <summary>Koloncina ku EC8 kërkon ngujim (zona kritike me νd > 0.15): shufrat e mbajtura nga stafat ≤ 20 cm (DCH 15).</summary>
    internal static bool Strict(WallLevel L) => L.Confined && L.Nu > WallConfinement.NuFree;
    /// <summary>Katrorët e kryqëzimit brenda koloncinës ku vertikalet i ka (dhe i mban me stafat e tij) muri tjetër.</summary>
    internal static IEnumerable<(double A, double B)> Squares(WallPlan pl, WallZone z)
    {
        if (z.End.Kind == EndKind.Mid && !z.Own) yield return (z.CoreA, z.CoreB);
        foreach (var j in pl.S.Joints.Where(j => j.End < 0))
        {
            double t = j.Other.Base.T / 2, a = j.OtherU - t, b = j.OtherU + t; if (a < z.Min || b > z.Max || z.End.Kind == EndKind.Mid && Math.Abs((z.CoreA + z.CoreB) / 2 - j.OtherU) < 50) continue;
            if (!z.Bars.Any(u => u > a + 1 && u < b - 1)) yield return (a, b);
        }
    }
    /// <summary>
    /// Rreshtat e koloncinës dhe ata që mbahen nga stafat <paramref name="links"/>. Ku muri mbaron te një mur tjetër, stafa e jashtme mbyllet
    /// brenda tij: rreshti ynë i parë nuk është në kënd, kurse shufrat e atij muri pranë faqes mbahen nga stafat e tij dhe numërohen këtu.
    /// </summary>
    internal static (List<double> All, HashSet<double> On) Held(WallPlan pl, WallLevel L, WallZone z, IReadOnlyList<(double A, double B)> links)
    {
        var b = z.Bars.OrderBy(x => x).ToList(); var on = new HashSet<double>(links.SelectMany(t => new[] { t.A, t.B })) { b[0], b[^1] };
        double deep = L.St.T / 2 - Math.Abs(pl.VVert(L.St, 1, true) - L.St.Off);      // sa brenda faqes janë vertikalet, edhe te muri tjetër
        double lo = b[0], hi = b[^1]; if (z.Bend is not null) { if (z.Turn is { } u0 && !b.Any(u => Math.Abs(u - u0) < 1)) Meets(z.End.In > 0 ? lo : hi, u0); b.Sort(); return (b, on); }
        void Meets(double near, double his) { if (!links.Any(t => t.A == near || t.B == near)) on.Remove(near); on.Add(his); b.Add(his); }
        if (L.E0.Kind is EndKind.CornerOther or EndKind.Tee && z.Min < L.Ue0 - 1) Meets(lo, L.Ue0 - deep); if (L.E1.Kind is EndKind.CornerOther or EndKind.Tee && z.Max > L.Ue1 + 1) Meets(hi, L.Ue1 + deep);
        foreach (var (p, q) in Squares(pl, z)) foreach (double x in new[] { p + deep, q - deep }) if (on.Add(x)) b.Add(x);
        b.Sort(); return (b, on);
    }
    /// <summary>Stafat e programit dhe, ku dy shufra të mbajtura mbeten më larg se kufiri, stafa edhe mbi rreshtat mes tyre.</summary>
    internal static List<(double A, double B)> FullLinks(WallPlan pl, WallLevel L, WallZone z, Urim r)
    {
        var l = AutoLinks(pl, z); if (z.Bars.Count < 2) return l; double max = Eurocode.MaxRestrainedDistance(r.Class) + 5; var (b, on) = Held(pl, L, z, l);
        for (int i = 1; i < b.Count - 1; i++)
        {
            if (on.Contains(b[i])) continue; int j = i; while (!on.Contains(b[j])) j++; if (b[j] - b[i - 1] <= max) { i = j; continue; }
            if (j - i > 1) { l.Add((b[i], b[i + 1])); on.Add(b[i + 1]); } else l.Add((b[i], b[i])); on.Add(b[i]);
        }
        l.Sort(); return l;
    }
    /// <summary>EC8 5.4.3.4.2(9) me 5.4.3.2.2(11)b: te koloncinat e ngujuara rreshti që mbetet pa stafë merr një C përmes trashësisë.</summary>
    static void Restrain(WallPlan pl, Urim r)
    {
        foreach (var L in pl.Levels.Where(Strict)) foreach (var z in L.Zones.Where(z => z.Ties is null)) if (FullLinks(pl, L, z, r) is var l && l.Count > AutoLinks(pl, z).Count) { z.Ties = l; z.AutoTies = true; }
    }
    /// <summary>Shufrat e arkitrës lart dhe poshtë: sa kërkon rregulli, por jo më pak se As,min (EC2 9.2.1.1). Arkitra më e lartë se hapja punon si tra i lartë: merret lartësia sa hapja.</summary>
    internal static int LintelCount(double t, double h, double open, int dia, Urim r) => Math.Max(Math.Max(2, r.LintelBars), Math.Min(8, (int)Math.Ceiling(Eurocode.AsMinFlexure(t, Math.Min(h, open) - 50, r.Fck, r.Fyk) / Urim.Area(dia) - 0.02)));
    /// <summary>Sa shufra rreth dritares në secilën anë dhe faqe: gjysma e hekurit të prerë, të paktën 2.</summary>
    internal static int Trims(WallPlan pl, WallLevel L, WallOpening w, int dia) => Math.Max(2, (int)Math.Ceiling(0.5 * L.Us.Count(x => x.U > w.U0 && x.U < w.U1) * Urim.Area(pl.BodyDia(L.St, 1)) / Urim.Area(dia) - 1e-9));
    internal static HandOpening? Own(HandWallLevel? h, WallStorey st, WallOpening o) => h?.Openings.FirstOrDefault(x => Math.Abs(HandWall.U(st, x.U, x.End) - (o.U0 + o.U1) / 2) < 200 && Math.Abs(st.Z0 + x.Z - o.Z0) < 300);

    /// <summary>Kulmet e shufrës së vizatuar (u, z), drejtimi i përsëritjes (0 = përgjatë murit, 2 = në lartësi) dhe ana e tij.</summary>
    internal static (List<(double U, double Z)> Pts, int Axis, int Sign) Line(WallStorey st, HandWallBar b)
    {
        var q = b.Pts.Select(x => (U: HandWall.U(st, x.U, x.End), Z: st.Z0 + x.Z)).ToList(); int k = 1; double L(int i) => Math.Pow(q[i].U - q[i - 1].U, 2) + Math.Pow(q[i].Z - q[i - 1].Z, 2); for (int i = 2; i < q.Count; i++) if (L(i) > L(k)) k = i;
        bool flat = Math.Abs(q[k].U - q[k - 1].U) > 2 * Math.Abs(q[k].Z - q[k - 1].Z); return (q, flat ? 2 : 0, 1);
    }
    /// <summary>Krahu i kthimit 90° brenda trashësisë: deri te faqja tjetër, jo më shumë se 12Ø.</summary>
    internal static double HookLeg(WallPlan pl, WallStorey st, int d, Urim r) => Num.Down(Math.Min(Math.Max(r.WallHook(d), 12 * d), st.T - pl.CoverIn - pl.CoverOut - 2 * pl.HorDia(st) - d), 10);

    /// <summary>Stafat e ruajtura te rreshtat e tanishëm (brenda 4.5 cm); ato pa rresht bien.</summary>
    static List<(double A, double B)> Links(WallZone z, List<HandLink> ties)
    {
        var res = new List<(double, double)>(); if (z.Bars.Count == 0) return res; double Near(double x) { double u = Row(z, x); var b = z.Bars.OrderBy(q => Math.Abs(q - u)).First(); return Math.Abs(b - u) <= 45 ? b : double.NaN; }
        foreach (var t in ties) { double a = Near(t.A), b = Near(t.B); if (double.IsNaN(a) || double.IsNaN(b) || a == b && !t.Open) continue; var x = (Math.Min(a, b), Math.Max(a, b)); if (!res.Contains(x)) res.Add(x); } return res;
    }

    /// <summary>Vertikalet e shtyllës a..b: rreshtat e koloncinave dhe trupi ndërmjet tyre me hap të barabartë.</summary>
    static void Web(WallLevel L, WallPlan pl, double a, double b, WallEnd ea, WallEnd eb)
    {
        var st = L.St; double dv = Math.Max(pl.BodyDia(st, 1), pl.BodyDia(st, -1)), sv = pl.VStep(st), lo = a + EndInset(ea, pl, st, dv), hi = b - EndInset(eb, pl, st, dv);
        var zs = L.Zones.Where(z => z.Bars.Count > 0 && (z.Bars.Min() + z.Bars.Max()) / 2 is var m && m > a - 1 && m < b + 1).OrderBy(z => z.Bars.Min()).ToList();
        void Fill(double x0, double x1) { int n = Math.Max(0, (int)Math.Ceiling((x1 - x0) / sv - 1e-9) - 1); for (int i = 1; i <= n; i++) L.Us.Add((x0 + (x1 - x0) * i / (n + 1), null)); }
        if (zs.Count == 0) { if (hi - lo < 80) { L.Us.Add(((a + b) / 2, null)); return; } L.Us.Add((lo, null)); Fill(lo, hi); L.Us.Add((hi, null)); return; }
        double x = lo; if (zs[0].Bars.Min() - lo > 60) L.Us.Add((lo, null)); else x = zs[0].Bars.Min();
        foreach (var z in zs) { Fill(x, z.Bars.Min()); foreach (var u in z.Bars) L.Us.Add((u, z)); x = z.Bars.Max(); }
        if (hi - x > 60) { Fill(x, hi); L.Us.Add((hi, null)); }
    }

    /// <summary>Stafat e katit me zonat e dhëna me dorë: S1 poshtë (Bot) dhe lart (Top), S2 në mes; vlerat që mungojnë janë të programit.</summary>
    static List<(double Z0, int N, double S)> Runs(WallStorey st, HandWallLevel h, List<(double Z0, int N, double S)> auto)
    {
        var (s1, s2, bot, top) = Zones(st, h, auto); double a = st.Z0 + 50, b = st.Z1 - 50, slab = st.Z1 - st.SlabDepth; var res = new List<(double, int, double)>(); if (b < a + 1) return auto;
        double last = a; if (bot > 50) { int n = (int)Math.Floor((Math.Min(st.Z0 + bot, b) - a) / s1 + 1e-9) + 1; res.Add((a, n, s1)); last = a + (n - 1) * s1; if (b - last < 1) return res; }
        int m = top > 50 ? Math.Max(0, (int)Math.Floor((b - Math.Max(slab - top, last + s1 / 2)) / s1 + 1e-9)) : 0; double ft = b - m * s1; int k = Math.Max(0, (int)Math.Ceiling((ft - last) / s2 - 1e-9) - 1);
        if (bot <= 50) res.Add((a, k + 1, s2)); else if (k > 0) res.Add((last + s2, k, s2)); res.Add((ft, m + 1, m > 0 ? s1 : s2)); return res;
    }

    /// <summary>Hapi te skajet e katit dhe në mes, me gjatësinë e zonës së dendur poshtë dhe lart (nga soleta), siç i vë programi ose dora.</summary>
    internal static (double S1, double S2, double Bot, double Top) Zones(WallStorey st, HandWallLevel? h, List<(double Z0, int N, double S)> auto)
    {
        double lo = auto.Count > 0 ? auto.Min(x => x.S) : 100, hi = auto.Count > 0 ? auto.Max(x => x.S) : 200, free = st.Z1 - st.SlabDepth - st.Z0, bot = 0, top = 0;
        if (auto.Count > 0 && hi - lo < 1) bot = free;      // një hap në gjithë katin
        else if (auto.Count > 0)
        {
            double z = st.Z0; foreach (var x in auto) { if (x.S > lo + 1) break; z = x.Z0 + (x.N - 1) * x.S; } if (auto[0].S < lo + 1) bot = Num.Round(Math.Min(z - st.Z0, free), 50);
            if (auto[^1].S < lo + 1 && auto.Count > 1) top = Num.Round(Math.Clamp(st.Z1 - st.SlabDepth - auto[^1].Z0, 0, free), 50);
        }
        if (h is null) return (lo, hi, bot, top);
        if (h.S1 > 0) lo = h.S1; if (h.S2 > 0) hi = h.S2; if (h.Bot > 0) { if (top <= 0) top = Math.Min(h.Bot, Math.Max(0, free - h.Bot)); bot = Math.Min(h.Bot, free); } if (h.Top > 0) top = Math.Min(h.Top, free); if (bot + top > free) { if (h.Top > 0 && h.Bot <= 0) bot = Math.Max(0, free - top); else top = Math.Max(0, free - bot); } return (lo, hi, bot, top);
    }
}
