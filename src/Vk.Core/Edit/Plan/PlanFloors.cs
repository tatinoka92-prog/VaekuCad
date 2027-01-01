using Vk.Core.Analysis;
using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>
/// Kopja në kate dhe lartësia e kolonave e mureve. Kopja merr lartësinë e katit ku shkon (Urimi): kolona dhe muri nga ai kat deri te i pari
/// sipër tij, me të njëjtat zbritje poshtë dhe lart; trau dhe soleta në kuotën e katit. Kolona ose muri ngrihet a ulet lart dhe poshtë, dhe
/// ata sipër e poshtë tij ndjekin.
/// </summary>
public static partial class PlanLevels
{
    static Chain Now(VkProject p, string tower) => new(p.LevelsOf(tower), l => l.Elev);

    /// <summary>Kati nga nis elementi dhe (kolona, muri, shkalla) ai ku mbaron; Hi = null kur maja nuk bie te asnjë kat (parapeti).</summary>
    public static (Level? From, Level? Hi) Storey(VkProject p, Element e)
    {
        var x = Place(e, Now(p, p.TowerOf(e)?.Name ?? ""));
        return (x.Own ?? x.Lo, x.Hi == x.Lo ? null : x.Hi);
    }

    /// <summary>Lartësia që merr kopja e një kolone ose muri te një kat; null = mbi të nuk ka kat.</summary>
    public static double? HeightAt(VkProject p, Element e, Level to)
    {
        var (from, hi) = Storey(p, e); if (from is null) return null;
        double h0 = PlanLevel.Top(e) - Math.Min(e.P1.Z, e.P2.Z); if (hi is null) return h0;
        var c = p.LevelsOf(to.Tower.Length > 0 ? to.Tower : p.TowerOf(e)?.Name ?? ""); int n = c.IndexOf(hi) - c.IndexOf(from), i = c.IndexOf(to);
        if (i < 0 || i + 1 >= c.Count) return null;
        return h0 - (hi.Elev - from.Elev) + c[Math.Min(i + Math.Max(1, n), c.Count - 1)].Elev - to.Elev;
    }

    internal static void CopyTo(VkProject p, PlanOp op, PlanResult res, Func<Element, string> name)
    {
        var to = op.To ?? new(); var nw = op.New ?? new(); var gone = new HashSet<Element>(); var add = new List<Element>(); var said = new HashSet<string>();
        void Say(string n, string what, string v, Impact i, string id = "") { if (said.Add(n + what + v)) res.Effects.Add(new PlanEffect(id, n, what, v, i)); }
        for (int i = 0; i < op.Ids.Count; i++)
        {
            if (p.Elements.FirstOrDefault(e => e.Id == op.Ids[i]) is not { } src) { Say("Elementi", "nuk gjendet më në model", op.Ids[i], Impact.Warn); continue; }
            var c = Now(p, p.TowerOf(src)?.Name ?? ""); var at = Place(src, c); var from = at.Own ?? at.Lo; var hi = at.Hi == at.Lo ? null : at.Hi;
            if (from is null || Under(src)) { Say(name(src), "nuk i takon një kati: nuk kopjohet", "", Impact.Warn, src.Id); continue; }
            for (int j = 0; j < to.Count && i * to.Count + j < nw.Count; j++)
            {
                string id = nw[i * to.Count + j]; if (p.Elements.Any(e => e.Id == id)) continue;
                var t = c.Old.FirstOrDefault(l => l.Id == to[j]);
                if (t is null) { Say(p.Levels.FirstOrDefault(l => l.Id == to[j])?.Name ?? to[j], "nuk është kat i këtij objekti", "", Impact.Warn); continue; }
                if (t == from) continue;
                // kolona ose muri që kalon disa kate është tashmë edhe te katet në mes
                bool Within(Level l) => hi is not null && src.Cat != Cat.Stair && l.Elev > from.Elev && l.Elev < hi.Elev;
                if (Within(t)) { Say(t.Name, $"{name(src)} kalon tashmë përmes këtij kati", "", Impact.Info, src.Id); continue; }
                Func<double, double> f = z => z + t.Elev - from.Elev; Level? th = null;
                if (hi is not null)
                {
                    int k = c.Old.IndexOf(t), n = Math.Max(1, c.Old.IndexOf(hi) - c.Old.IndexOf(from));
                    if (k + 1 >= c.Old.Count) { Say(t.Name, "nuk ka kat sipër: kolonat dhe muret nuk ngrihen", "", Impact.Warn); continue; }
                    th = c.Old[Math.Min(k + n, c.Old.Count - 1)];
                    // e larta ndalet aty ku nis kopja tjetër: dy kopje të njëpasnjëshme nuk mbulojnë njëra-tjetrën
                    if (n > 1 && src.Cat != Cat.Stair && c.Old.Where(l => l.Elev > t.Elev && l.Elev < th.Elev && (l == from || to.Contains(l.Id) && !Within(l))).MinBy(l => l.Elev) is { } stopAt) th = stopAt;
                    double z0 = from.Elev, z1 = hi.Elev, t0 = t.Elev, t1 = th.Elev;
                    f = z => PlanSheet.LevelOf(z, new[] { from, hi }) is { } l ? z + (l == from ? t0 - z0 : t1 - z1) : t0 + (z - z0) * (t1 - t0) / (z1 - z0);
                    if (src.Cat != Cat.Stair && Math.Abs(t1 - t0 - z1 + z0) > 0.5) Say(t.Name, "lartësia e katit", $"{Num.F((z1 - z0) / 1000, "0.00")} → {Num.F((t1 - t0) / 1000, "0.00")} m", Impact.Info);
                }
                var q = PlanEdit.Fresh(src, id); q.Mark = src.Cat is Cat.Slab or Cat.Stair ? src.Mark : ""; Lift(q, f);
                if (q.BaseLevel.Length > 0) q.BaseLevel = t.Name; if (q.TopLevel.Length > 0 && th is not null) q.TopLevel = th.Name;
                // themeli nuk zëvendësohet kurrë nga një kopje e katit, as me "zëvendëso"
                if (p.Elements.FirstOrDefault(o => Below(q, o)) is { } fo) { Say(t.Name, $"aty është themeli: {Kind(src)} nuk kopjohet mbi të", name(fo), Impact.Warn); continue; }
                var on = p.Elements.Where(o => !gone.Contains(o) && Over(p, q, o)).ToList();
                if (on.Count > 0 && !op.Over) { Say(t.Name, $"ka tashmë {Kind(src)} në atë vend", name(on[0]), Impact.Warn); continue; }
                // kolona ose muri që zë edhe kate të tjera do të mungonte atje
                if (src.Cat is Cat.Column or Cat.Wall && on.FirstOrDefault(o => Base(o) < Base(q) - 600 || Top(o) > Top(q) + 600) is { } tall) { Say(t.Name, $"{name(tall)} kalon disa kate: nuk zëvendësohet, ndaje më parë", "", Impact.Warn, tall.Id); continue; }
                foreach (var o in on) { gone.Add(o); Say(t.Name, $"zëvendësohet {name(o)}", "", Impact.Info); }
                add.Add(q); Fits(q, src, res);
            }
        }
        if (add.Count == 0) { res.Error = said.Count > 0 ? string.Join("; ", res.Effects.Take(3).Select(e => $"{e.Name}: {e.What} {e.Value}".TrimEnd())) : "asnjë kat ku të kopjohet"; return; }
        foreach (var o in gone) { p.Elements.Remove(o); res.Changed.Add(o.Id); }
        foreach (var q in add) { p.Elements.Add(q); res.Changed.Add(q.Id); }
        int floors = add.Select(q => Storey(p, q).From?.Name).Distinct().Count();
        res.Effects.Insert(0, new PlanEffect("", "Elemente të reja", $"{add.Count} në {floors} {(floors == 1 ? "kat" : "kate")}, pa forca nga MIDAS-i", "armimi minimal", Impact.Warn));
    }

    static double Base(Element e) => Math.Min(e.P1.Z, e.P2.Z);
    static double Top(Element e) => e.Cat == Cat.Wall ? PlanLevel.Top(e) : Math.Max(e.P1.Z, e.P2.Z);

    static string Kind(Element e) => e.Cat switch { Cat.Column => "kolonë", Cat.Beam => "tra", Cat.Wall => "mur", Cat.Slab => "soletë", Cat.Stair => "shkallë", _ => "element" };

    /// <summary>A bie trau ose soleta e një kati (q) mbi trarin lidhës, trarin e themelit ose radierin (o): i njëjti beton do të numërohej dy herë.</summary>
    static bool Below(Element q, Element o)
    {
        if (q.Role.Length > 0) return false;
        if (q.Cat == Cat.Beam) return o.Cat == Cat.Beam && o.Role.Length > 0 && Math.Abs(Math.Max(q.P1.Z, q.P2.Z) - Math.Max(o.P1.Z, o.P2.Z)) < 300 && Along(q, o);
        if (q.Cat != Cat.Slab || o.Cat != Cat.Foundation && !PlanSheet.IsRaft(o) || q.Outline.Count < 3 || o.Outline.Count < 3 || Math.Abs(q.Outline.Max(v => v.Z) - o.Outline.Max(v => v.Z)) > 300) return false;
        var a = q.Outline.Select(v => v.XY).ToList(); return StairPlan.Common(a, o.Outline.Select(v => v.XY).ToList()) > 0.3 * Math.Abs(Geo.Area(a));
    }

    /// <summary>A zë elementi ekzistues o vendin e të riut q.</summary>
    static bool Over(VkProject p, Element q, Element o)
    {
        if (o.Cat != q.Cat || o.Role != q.Role) return false;
        double Lo(Element e) => e.Outline.Select(v => v.Z).Append(Math.Min(e.P1.Z, e.P2.Z)).Min();
        switch (q.Cat)
        {
            case Cat.Column or Cat.Wall:
            {
                double a0 = Lo(q), a1 = PlanLevel.Top(q), b0 = Lo(o), b1 = o.Cat == Cat.Wall ? Beams.WallTop(p, o) : o.P2.Z;
                if (Math.Min(a1, b1) - Math.Max(a0, b0) < 0.3 * Math.Min(a1 - a0, b1 - b0)) return false;
                if (q.Cat == Cat.Wall) return Along(q, o);
                // qendra e kolonës L, T ose + bie jashtë betonit të saj: vlen sa mbulohen
                var u = PlanEl.Outline(q); var v = PlanEl.Outline(o);
                return Geo.Inside(v, q.P1.XY) || Geo.Inside(u, o.P1.XY) || u.Count > 2 && v.Count > 2 && StairPlan.Common(u, v) > 0.3 * Math.Min(Math.Abs(Geo.Area(u)), Math.Abs(Geo.Area(v)));
            }
            case Cat.Beam: return Math.Abs(Math.Max(q.P1.Z, q.P2.Z) - Math.Max(o.P1.Z, o.P2.Z)) < 300 && Along(q, o);
            case Cat.Slab or Cat.Stair:
                // kuota nga konturi: P1 dhe P2 e një solete janë 0 sa herë që ajo është vizatuar këtu
                if (q.Outline.Count < 3 || o.Outline.Count < 3 || Math.Abs(q.Outline.Min(v => v.Z) - o.Outline.Min(v => v.Z)) > 300) return false;
                var a = q.Outline.Select(v => v.XY).ToList(); var b = o.Outline.Select(v => v.XY).ToList();
                return StairPlan.Common(a, b) > 0.3 * Math.Min(Math.Abs(Geo.Area(a)), Math.Abs(Geo.Area(b)));
            default: return false;
        }
    }

    static bool Along(Element q, Element o)
    {
        var a = q.P1.XY; double len = (q.P2.XY - a).Len; if (len < 1) return false; var u = (q.P2.XY - a) / len;
        if (Math.Abs(u.Cross((o.P2.XY - o.P1.XY).Unit)) > 0.05 || Math.Abs(((o.P1.XY + o.P2.XY) / 2 - a).Dot(u.Perp)) > Math.Max(q.B, o.B) / 2) return false;
        double t0 = (o.P1.XY - a).Dot(u), t1 = (o.P2.XY - a).Dot(u); if (t0 > t1) (t0, t1) = (t1, t0);
        return Math.Min(len, t1) - Math.Max(0, t0) > 0.3 * Math.Min(len, t1 - t0);
    }

    // ================================================================================================ lartësia

    /// <summary>
    /// Ngre ose ul kolonat dhe muret: Up0 = zhvendosja e fundit, Up1 = e majës (mm, plus = lart). Te kolona me disa kate fundi është i katit më të
    /// ulët dhe maja i atij më të lartë; kolona ose muri që vazhdon sipër a poshtë ndjek, që të mos mbetet boshllëk.
    /// </summary>
    internal static void Height(VkProject p, PlanOp op, PlanResult res, List<Element> set, Func<Element, string> name)
    {
        set = set.Where(e => e.Cat is Cat.Column or Cat.Wall).ToList();
        if (set.Count == 0) { res.Error = "lartësia ndryshohet te kolonat dhe te muret"; return; }
        if (Math.Abs(op.Up0) < 0.5 && Math.Abs(op.Up1) < 0.5) { res.Error = "lartësia mbetet e njëjtë"; return; }
        void Say(Element e, string what, string v, Impact i = Impact.Info) { string n = name(e); if (!res.Effects.Any(f => f.Name == n && f.What == what && f.Value == v)) res.Effects.Add(new PlanEffect(e.Id, n, what, v, i)); }
        double Base(Element e) => Math.Min(e.P1.Z, e.P2.Z);
        double TopOf(Element e) => e.Cat == Cat.Wall ? Beams.WallTop(p, e) : e.P2.Z;
        // trarët që mban çdo kolonë ose mur para ndryshimit
        var ends = p.Of(Cat.Beam).SelectMany(b => new[] { (B: b, Q: b.P1), (B: b, Q: b.P2) }).ToList();
        bool Holds(Element e, (Element B, P3 Q) x) => (e.Cat == Cat.Column ? Beams.Holds(e, x.Q.Z, x.Q.Z - x.B.H) : TopOf(e) >= x.Q.Z - 150 && Base(e) <= x.Q.Z - 150)
                                                      && (Geo.Inside(PlanEl.Outline(e), x.Q.XY) || Geo.DistToPoly(PlanEl.Outline(e), x.Q.XY) < 60);
        var done = new HashSet<Element>(); var touched = new Dictionary<Element, double>(); var low = new List<(Element E, double D)>(); var high = new List<(Element E, double D)>();
        foreach (var e in set)
        {
            if (!done.Add(e)) continue;
            var st = PlanLevel.Stack(p, e); var mine = st.Where(set.Contains).ToList(); foreach (var m in mine) done.Add(m);
            if (Math.Abs(op.Up0) > 0.5) { low.Add((mine[0], op.Up0)); if (!op.Alone && st.IndexOf(mine[0]) is > 0 and var i) high.Add((st[i - 1], op.Up0)); }
            if (Math.Abs(op.Up1) > 0.5) { high.Add((mine[^1], op.Up1)); if (!op.Alone && st.IndexOf(mine[^1]) is var k && k + 1 < st.Count) low.Add((st[k + 1], op.Up1)); }
        }
        var all = low.Concat(high).Select(x => x.E).Distinct().ToList(); foreach (var e in all) touched[e] = TopOf(e) - Base(e);
        var held = all.ToDictionary(e => e, e => ends.Where(x => Holds(e, x)).ToList());
        foreach (var e in all.Where(e => e.Cat == Cat.Wall && e.H <= 0)) { e.H = touched[e]; e.TopLevel = ""; }
        foreach (var (e, d) in low)
        {
            e.P1 = Z(e.P1, e.P1.Z + d);
            if (e.Cat != Cat.Wall) continue;
            // muri: maja dhe dyert mbeten në vendin e tyre
            e.P2 = Z(e.P2, e.P2.Z + d); e.H -= d; e.Openings = e.Openings.Select(o => new Opening { Offset = o.Offset, Width = o.Width, Sill = Math.Max(0, o.Sill - d), Head = o.Head - d, Kind = o.Kind }).ToList();
        }
        foreach (var (e, d) in high) if (e.Cat == Cat.Wall) e.H += d; else e.P2 = Z(e.P2, e.P2.Z + d);
        foreach (var e in all)
        {
            double h = e.Cat == Cat.Wall ? e.H : e.P2.Z - e.P1.Z;
            if (h < 200) { res.Error = $"{name(e)} do mbetej {Num.F(Math.Max(0, h) / 10, "0.#")} cm e lartë"; return; }
            res.Changed.Add(e.Id);
            if (Math.Abs(h - touched[e]) > 0.5) Say(e, (set.Contains(e) ? "lartësia" : "ndjek, lartësia") + (Storey(p, e).From is { } fl ? " te " + fl.Name : ""), $"{Num.F(touched[e] / 1000, "0.00")} → {Num.F(h / 1000, "0.00")} m");
            if (e.Cat == Cat.Wall) Fits(e, null, res, touched[e]);
            foreach (var x in held[e].Where(x => !Holds(e, x) && !p.Elements.Any(o => o != e && o.Cat is Cat.Column or Cat.Wall && o.Role.Length == 0 && Holds(o, x)))) Say(x.B, $"mbetet pa mbështetjen {name(e)}", "", Impact.Bad);
        }
    }
}
