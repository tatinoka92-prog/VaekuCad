using System.Text.Json.Serialization;
using Vk.Core.Analysis;
using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>
/// Çfarë ndryshon te një kat (ndryshimi "katet"): vetëm fushat e shkruara, prandaj një eksport i ri nga Revit-i me kuota të tjera nuk
/// mbishkruhet pa nevojë.
/// </summary>
public sealed class LevelEdit
{
    /// <summary>Çelësi i katit (<see cref="Level.Id"/>); te kati i ri: çelësi i tij.</summary>
    public string Key { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool New { get; set; }
    /// <summary>Kati fshihet: soleta dhe trarët e tij, dhe kolonat e muret që ngrihen mbi të.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Gone { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Name { get; set; }
    /// <summary>Kuota e re (mm).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Elev { get; set; }
    /// <summary>Kati i ri e merr strukturën nga ky kat (çelësi); null = kat bosh.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Like { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Tower { get; set; }
    /// <summary>Kati tip që përsërit (çelësi); "" = më vete.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Tip { get; set; }
}

/// <summary>
/// Zbatimi i ndryshimit "katet" mbi modelin: kuotat, lartësitë, emrat, kate të reja dhe të fshira. Elementet ndjekin katin e tyre: soleta
/// dhe trarët zhvendosen me të (edhe ata në −0.15), kolona dhe muri zgjaten ose shkurtohen, shkalla shpërndahet në lartësinë e re.
/// </summary>
public static partial class PlanLevels
{
    /// <summary>Largësia më e vogël mes dy kateve (mm).</summary>
    public const double MinGap = 100;

    /// <summary>Një zinxhir katesh nga poshtë lart (i përbashkëti dhe një kullë), me kuotën e re të secilit.</summary>
    sealed class Chain
    {
        public readonly List<Level> Old; public readonly List<double> To; readonly Dictionary<Level, double> _to;
        public Chain(List<Level> old, Func<Level, double?> kept)
        {
            Old = old; To = new();
            for (int i = 0; i < old.Count; i++)
            {
                // kati i fshirë: ajo që mbaronte te ai shkon te i pari sipër; kur sipër s'ka, zbret ose ngrihet me atë poshtë
                double? z = kept(old[i]);
                for (int k = i + 1; z is null && k < old.Count; k++) z = kept(old[k]);
                for (int k = i - 1; z is null && k >= 0; k--) if (kept(old[k]) is { } low) z = old[i].Elev + low - old[k].Elev;
                To.Add(z ?? old[i].Elev);
            }
            _to = Old.Select((l, i) => (l, i)).ToDictionary(x => x.l, x => To[x.i]);
        }
        public double Shift(Level l) => _to.TryGetValue(l, out var z) ? z - l.Elev : 0;
        public Level? Of(double z) => PlanSheet.LevelOf(z, Old);
        /// <summary>Kuota e re e një pike: pranë një kati zhvendoset me të, në mes të lartësisë shpërndahet.</summary>
        public double Map(double z)
        {
            if (Old.Count == 0) return z;
            if (Of(z) is { } l) return z + Shift(l);
            if (z < Old[0].Elev) return z + Shift(Old[0]);
            if (z > Old[^1].Elev) return z + Shift(Old[^1]);
            int i = Old.FindLastIndex(o => o.Elev <= z);
            return To[i] + (z - Old[i].Elev) * (To[i + 1] - To[i]) / (Old[i + 1].Elev - Old[i].Elev);
        }
        public Level? Next(Level l) { int i = Old.IndexOf(l); return i >= 0 && i + 1 < Old.Count ? Old[i + 1] : null; }
        public Level? Prev(Level l) { int i = Old.IndexOf(l); return i > 0 ? Old[i - 1] : null; }
    }

    static P3 Z(P3 q, double z) => new(q.X, q.Y, z);

    /// <summary>Në plan, kolona ose muri qëndron aty ku është tashmë njëri nga të tjerët (muri: të paktën një e treta e gjatësisë).</summary>
    static bool Covered(Element x, List<Element> on)
    {
        bool In(Element y, P2 q) => y.Cat == Cat.Wall ? Geo.DistToSeg(q, y.P1.XY, y.P2.XY) <= y.B / 2 + 50 : y.Cat == Cat.Column && (y.P1.XY - q).Len <= Math.Max(y.B, y.H) / 2 + 50;
        if (x.Cat != Cat.Wall) return on.Any(y => In(y, x.P1.XY));
        const int N = 12; var a = x.P1.XY; var d = x.P2.XY - a; var walls = on.Where(y => y.Cat == Cat.Wall && Math.Abs((y.P2.XY - y.P1.XY).Unit.Dot(d.Unit)) > 0.9).ToList();
        return Enumerable.Range(0, N).Count(i => walls.Any(y => In(y, a + d * ((i + 0.5) / N)))) * 3 >= N;
    }

    /// <summary>Emri i çdo kati (sipas çelësit) pas ndryshimeve të planit.</summary>
    public static Dictionary<string, string> Names(VkProject source, PlanFile file)
    {
        if (source.Towers is { Count: > 0 } || file.Ops.Any(o => o.Tower is not null))
        {
            // te kullat katet kopjohen dhe riemërtohen me to: i njëjti zbatim mbi një model vetëm me kate
            var q = new VkProject { Levels = source.Levels.ToList(), Towers = source.Towers?.ToList() };
            PlanEdit.ApplyAll(q, new PlanFile { Ops = file.Ops.Where(o => o.Tower is not null || o.Kind == PlanKinds.Levels).ToList() });
            return q.Levels.GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First().Name);
        }
        var n = source.Levels.GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First().Name);
        foreach (var e in file.Ops.Where(o => o.Kind == PlanKinds.Levels).SelectMany(o => o.Levels ?? new()))
            if (e.Gone) n.Remove(e.Key);
            else if (e.New) n[e.Key] = e.Name ?? e.Key;
            else if (e.Name is { } nm && n.ContainsKey(e.Key)) n[e.Key] = nm;
        return n;
    }

    /// <summary>Emri i vjetër → emri i ri, vetëm për katet që quhen ndryshe.</summary>
    public static Dictionary<string, string> Renames(Dictionary<string, string> from, Dictionary<string, string> to)
    {
        var m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, a) in from) if (to.TryGetValue(k, out var b) && a != b) m.TryAdd(a.Trim(), b.Trim());
        return m;
    }

    internal static void Apply(VkProject p, IReadOnlyList<LevelEdit> edits, PlanResult res)
    {
        // kati që programi e shton vetë te soletat pa kat lë vendin për atë që përdoruesi e ka bërë me dorë në të njëjtën kuotë
        p.Levels = p.Levels.Where(l => !SlabLevels.Is(l) || !edits.Any(e => e.New && !e.Gone && e.Elev is { } z && Math.Abs(z - l.Elev) <= 600)).ToList();
        var old = p.Levels.OrderBy(l => l.Elev).ToList(); var by = old.GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First());
        // ndryshimi i një kati që nuk është më në model kalohet; të rejat vijnë gjithmonë
        var ed = edits.Where(e => e.New ? !by.ContainsKey(e.Key) : by.ContainsKey(e.Key)).GroupBy(e => e.Key).ToDictionary(g => g.Key, g => g.Last());
        if (ed.Count == 0) { res.Error = "katet nuk gjenden në model"; return; }
        LevelEdit? E(Level l) => ed.GetValueOrDefault(l.Id);
        var now = new List<(Level L, Level? Was, LevelEdit? Ed)>();
        foreach (var l in old) if (E(l) is not { Gone: true }) now.Add((new Level { Name = E(l)?.Name ?? l.Name, Elev = E(l)?.Elev ?? l.Elev, Key = l.Id, Tower = E(l)?.Tower ?? l.Tower, Tip = E(l)?.Tip ?? l.Tip }, l, E(l)));
        foreach (var e in ed.Values.Where(e => e.New && !e.Gone)) now.Add((new Level { Name = e.Name ?? e.Key, Elev = e.Elev ?? 0, Key = e.Key, Tower = e.Tower ?? "", Tip = e.Tip ?? "" }, null, e));
        now = now.OrderBy(x => x.L.Elev).ToList();
        // kati tip që u fshi: i pari nga ata që e përsërisnin bëhet tipi i të tjerëve
        foreach (var g in now.Select(x => x.L).Where(l => l.Tip.Length > 0 && now.All(x => x.L.Id != l.Tip)).GroupBy(l => l.Tip).ToList()) { var head = g.First(); foreach (var l in g) l.Tip = l == head ? "" : head.Id; }
        if (Refuse(now.Select(x => x.L).ToList(), now.Where(x => x.Was is not null).Select(x => (x.Was!, x.L)).ToList()) is { } why) { res.Error = why; return; }

        var newOf = now.Where(x => x.Was is not null).ToDictionary(x => x.Was!, x => x.L);
        var chains = new Dictionary<string, Chain>();
        Chain ChainOf(string tower) => chains.TryGetValue(tower, out var c) ? c : chains[tower] = new Chain(old.Where(l => l.Tower.Length == 0 || l.Tower == tower).ToList(), l => newOf.TryGetValue(l, out var n) ? n.Elev : null);
        bool Gone(Level? l) => l is not null && !newOf.ContainsKey(l);

        // pamja para ndryshimit: ku qëndron çdo element
        var at = p.Elements.Select(e => Place(e, ChainOf(p.TowerOf(e)?.Name ?? ""))).ToList();

        // ---- katet e fshira
        var drop = new HashSet<Element>(); var cut = new Dictionary<Element, Level>();
        foreach (var (e, c, own, lo, hi) in at)
        {
            if (own is not null) { if (Gone(own) || e.Cat == Cat.Stair && Gone(hi) && c.Next(hi!) is null) drop.Add(e); continue; }
            if (e.Role.Length > 0) { if (Gone(hi)) drop.Add(e); continue; }                       // pilota nën themelin e fshirë
            bool one = lo is not null && (hi is null || c.Next(lo) == hi || hi == lo);            // vetëm një kat i lartë
            // edhe ajo që kalonte disa kate, kur nuk mbetet asnjë prej tyre: fundi dhe maja do binin në të njëjtën kuotë
            // (kolona që nis mes dy kateve, sepse ajo poshtë saj u shkurtua, matet nga fundi i vet)
            bool stands = e.Cat is Cat.Column or Cat.Wall; double zb = Math.Min(e.P1.Z, e.P2.Z), zt = e.Cat == Cat.Wall ? PlanLevel.Top(e) : Math.Max(e.P1.Z, e.P2.Z);
            bool flat = !one && (lo is not null && hi is not null ? Math.Abs(c.Map(hi.Elev) - c.Map(lo.Elev)) < 1 : stands && zt > zb + 1 && Math.Abs(c.Map(zt) - c.Map(zb)) < 1);
            if (Gone(lo) && one || flat) { drop.Add(e); continue; }
            // kolona e shkurtuar nën soletën që hiqet bashkë me gjithçka mbi të (parapeti i ulët mbi soletë mbetet)
            if (stands && lo is not null && hi is null && c.Next(lo) is { } up && zt - lo.Elev > (up.Elev - lo.Elev) / 2 && zt < up.Elev && c.Old.SkipWhile(l => l != up).All(l => Gone(l))) { drop.Add(e); continue; }
            // maja dhe gjithçka mbi të u fshi: mbaron te kati i fundit që mbetet, ose hiqet kur mbi fundin e vet nuk mbetet asnjë
            if (lo is null && !stands || hi is null || !Gone(hi) || c.Old.SkipWhile(l => l != hi).Any(l => !Gone(l))) continue;
            // edhe kur fundi i vet ngrihet te po ai kat, sepse u hoqën njëkohësisht nëntoka dhe katet lart
            double from = lo?.Elev ?? zb;
            if (c.Old.LastOrDefault(l => l.Elev > from + 1 && l.Elev < hi.Elev && !Gone(l)) is { } last && newOf[last].Elev - c.Map(from) > 1) cut[e] = last; else drop.Add(e);
        }

        // ---- katet e reja: struktura e një kati tjetër, dhe kolonat e muret e katit poshtë ndalen te soleta e re
        var add = new List<Element>(); var stop = new Dictionary<Element, Level>();
        foreach (var (n, _, e) in now.Where(x => x.Was is null))
        {
            if (e!.Like is not { } like) continue;
            if (!by.TryGetValue(like, out var src)) { res.Effects.Add(new PlanEffect("", n.Name, "kati model nuk gjendet, mbetet bosh", "", Impact.Warn)); continue; }
            var mine = now.Where(x => x.L.Tower.Length == 0 || n.Tower.Length > 0 && x.L.Tower == n.Tower).ToList();
            int i = mine.FindIndex(x => x.L == n); var lower = i > 0 ? mine[i - 1] : default; var upper = i + 1 < mine.Count ? mine[i + 1] : default;
            var tw = n.Tower.Length > 0 ? n.Tower : src.Tower; var ch = ChainOf(tw); double dz = n.Elev - src.Elev;
            bool Mine((Element E, Chain C, Level? Own, Level? Lo, Level? Hi) x) => tw.Length == 0 || (p.TowerOf(x.E)?.Name ?? "") == tw || src.Tower.Length == 0;
            Element Take(Element s, string tag) { var q = PlanEdit.Fresh(s, $"{s.Id}@{tag}"); add.Add(q); return q; }
            // soleta, trarët: të njëjtat, në kuotën e re
            foreach (var x in at.Where(x => x.Own == src && Mine(x) && x.E.Cat != Cat.Stair && !Under(x.E)))
            {
                var q = Take(x.E, n.Key); Lift(q, z => z + dz); q.BaseLevel = q.BaseLevel == src.Name ? n.Name : q.BaseLevel;
            }
            // kati poshtë (i vjetër) ndalet te soleta e re
            // (edhe ai që mbaronte te një kat që hiqet njëkohësisht: pa këtë do të ngrihej përmes kateve të reja deri te i pari që mbetet)
            Level? Kept(Level? l) => l is null ? null : ch.Old.SkipWhile(o => o != l).FirstOrDefault(o => !Gone(o));
            if (lower.Was is { } lw && upper.L is not null)
                foreach (var x in at.Where(x => (x.Own is null || x.E.Cat == Cat.Stair) && x.E.Role.Length == 0 && x.Lo == lw && x.Hi is not null && (ch.Next(lw) == x.Hi || Gone(x.Hi) && Kept(x.Hi) == Kept(ch.Next(lw))))) stop.TryAdd(x.E, n);
            // kolonat, muret, shkallët: ato që ngrihen mbi katin model, mbi katin e ri. Kati i ri nën modelin e vet (nëntokë e re)
            // përsërit katin që është nën model: muret e bazamentit, jo kolonat e përdhesës
            // mbi katin e fundit të modelit çdo kat i ri sjell atë që e mban (kati poshtë tij), edhe kur janë disa njëri mbi tjetrin
            bool over = !mine.Skip(i + 1).Any(x => x.Was is not null);
            var up = over ? (From: lower.L, To: n) : (From: n, To: upper.L);
            bool under = newOf.TryGetValue(src, out var srcNow) && n.Elev < srcNow.Elev && ch.Prev(src) is not null;
            var foot = mine.Take(i).LastOrDefault(x => x.Was is not null).Was; var last = foot ?? src;
            var stand = under ? new() : at.Where(x => Mine(x) && x.E.Role.Length == 0 && (x.Own is null && x.Lo == src && x.Hi is { } h && h != src && (ch.Next(src) == h || h.Elev <= last.Elev) || x.E.Cat == Cat.Stair && x.Own == src && x.Hi is not null)).ToList();
            Raise(stand, up.From, up.To, over ? "p" : "");
            if (ch.Prev(src) is { } pr)
            {
                // edhe ajo që nis më poshtë dhe kalon një kat bosh para se të mbajë modelin
                var below = at.Where(x => Mine(x) && x.E.Role.Length == 0 && (x.Own is null || x.E.Cat == Cat.Stair) && x.Lo is { } a && x.Hi == src && a.Elev < src.Elev).ToList();
                // nëntokë e re: kolona që kalon përmes saj (nuk ndalet te soleta e re) nuk merr një të dytë
                if (under) Raise(below.Where(x => foot is null || x.Lo!.Elev > foot.Elev || stop.ContainsKey(x.E)).ToList(), n, upper.L, "");
                else
                {
                    // soleta e re mbahet nga e njëjta strukturë si ajo e modelit: edhe nga ajo që te modeli nuk ngrihet më lart (mbi tarracë vazhdon
                    // vetëm koka e shkallës), përveç aty ku diçka qëndron ose kalon tashmë
                    var at0 = lower.Was ?? (lower.Ed?.Like is { } lk && by.TryGetValue(lk, out var ls) ? ls : src);
                    var on = at.Where(x => Mine(x) && x.E.Role.Length == 0 && (x.Own is null || x.E.Cat == Cat.Stair) && x.Lo is { } a && x.Hi is { } b && a.Elev <= at0.Elev && b.Elev > at0.Elev).Concat(over ? stand : new()).Select(x => x.E).ToList();
                    Raise(below.Where(x => x.E.Cat == Cat.Stair ? on.All(y => y.Cat != Cat.Stair) : on.Count == 0 || !(x.E.Cat == Cat.Wall && pr.Elev < -500) && !Covered(x.E, on)).ToList(), lower.L, n, "p");
                }
            }

            void Raise(List<(Element E, Chain C, Level? Own, Level? Lo, Level? Hi)> xs, Level? from, Level? to, string tag)
            {
                if (from is null || to is null) return;
                foreach (var x in xs)
                {
                    Level bot = x.Lo!, top = x.Hi!; double z0 = bot.Elev, z1 = top.Elev, t0 = from.Elev, t1 = to.Elev;
                    double M(double z) => PlanSheet.LevelOf(z, new[] { bot, top }) is { } l ? z + (l == bot ? t0 - z0 : t1 - z1) : t0 + (z - z0) * (t1 - t0) / (z1 - z0);
                    var q = Take(x.E, n.Key + tag); Lift(q, M);
                    q.BaseLevel = from.Name; q.TopLevel = to.Name; Fits(q, x.E, res);
                }
            }
        }

        // ---- elementet ekzistuese ndjekin katin e vet
        var rename = old.Where(l => newOf.ContainsKey(l)).GroupBy(l => l.Name).ToDictionary(g => g.Key, g => newOf[g.First()].Name);
        foreach (var l in old.Where(l => Gone(l)))
            if (ChainOf(l.Tower) is var c && c.Old.SkipWhile(o => o != l).Skip(1).FirstOrDefault(o => !Gone(o)) is { } nx) rename.TryAdd(l.Name, newOf[nx].Name);
        foreach (var x in at.Where(x => !drop.Contains(x.E)))
        {
            var e = x.E; bool moved;
            var was = (e.P1.Z, e.P2.Z, e.H, Oz: e.Outline.Count > 0 ? e.Outline[0].Z : 0, On: e.Outline.Count > 0 ? e.Outline[^1].Z : 0); double rise0 = Rise(e);
            if (x.Own is { } o && e.Cat != Cat.Stair && !(e.Outline.Count > 0 && PlanSheet.KindOf(e) == SlabKind.Ramp)) { double d = x.C.Shift(o); Lift(e, z => z + d); }
            else if (stop.TryGetValue(e, out var st))
            {
                // ndalet te soleta e re; pushimi dhe krahët e shkallës në mes të katit ndahen në të njëjtin raport
                Level lo = x.Lo!, hi = x.Hi!; double b0 = lo.Elev + x.C.Shift(lo), k = (st.Elev - b0) / (hi.Elev - lo.Elev);
                Lift(e, z => x.C.Of(z) is { } l && (l == hi || l == lo) ? l == hi ? z + st.Elev - hi.Elev : x.C.Map(z) : b0 + (z - lo.Elev) * k);
            }
            else if (cut.TryGetValue(e, out var last)) Lift(e, z => z > last.Elev && x.C.Of(z) != last ? last.Elev + x.C.Shift(last) + (x.C.Of(z) == x.Hi ? z - x.Hi!.Elev : 0) : x.C.Map(z));
            else Lift(e, x.C.Map);
            if (rename.TryGetValue(e.BaseLevel, out var bn)) e.BaseLevel = bn;
            if (stop.TryGetValue(e, out var s2)) e.TopLevel = e.TopLevel.Length > 0 ? s2.Name : ""; else if (cut.TryGetValue(e, out var s3)) e.TopLevel = e.TopLevel.Length > 0 ? newOf[s3].Name : ""; else if (rename.TryGetValue(e.TopLevel, out var tn)) e.TopLevel = tn;
            moved = Math.Abs(was.Item1 - e.P1.Z) > 0.5 || Math.Abs(was.Item2 - e.P2.Z) > 0.5 || Math.Abs(was.H - e.H) > 0.5 || e.Outline.Count > 0 && (Math.Abs(was.Oz - e.Outline[0].Z) > 0.5 || Math.Abs(was.On - e.Outline[^1].Z) > 0.5);
            if (!moved) continue;
            res.Changed.Add(e.Id);
            Fits(e, null, res, was.H, rise0);
        }
        foreach (var e in drop) { p.Elements.Remove(e); res.Changed.Add(e.Id); }
        foreach (var e in add.Where(e => p.Elements.All(o => o.Id != e.Id))) { p.Elements.Add(e); res.Changed.Add(e.Id); }
        p.Levels = now.Select(x => x.L).ToList();
        PlanLoads.Follow(p, now.Where(x => x.Was is null && x.Ed?.Like is not null).Select(x => (x.L.Id, x.Ed!.Like!)).ToList());
        Tell(p, old, now, drop, add, res);
    }

    /// <summary>Pse katet nuk pranohen; null = në rregull.</summary>
    public static string? Refuse(IReadOnlyList<Level> levels, IReadOnlyList<(Level Was, Level Now)>? kept = null)
    {
        if (levels.Count == 0) return "projekti duhet të ketë të paktën një kat";
        if (levels.FirstOrDefault(l => string.IsNullOrWhiteSpace(l.Name)) is { } un) return $"kati në {Num.Level(un.Elev)} nuk ka emër";
        if (levels.GroupBy(l => l.Name.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } two) return $"dy kate me të njëjtin emër: {two.Key}";
        foreach (var t in levels.Select(l => l.Tower).Append("").Distinct())
        {
            var ch = levels.Where(l => l.Tower.Length == 0 || l.Tower == t).OrderBy(l => l.Elev).ToList();
            for (int i = 1; i < ch.Count; i++) if (ch[i].Elev - ch[i - 1].Elev < MinGap) return $"{ch[i - 1].Name} dhe {ch[i].Name} janë më afër se {Num.Cm(MinGap)} cm";
        }
        if (kept is not null)
            foreach (var a in kept) foreach (var b in kept)
                if (a.Was.Elev < b.Was.Elev && a.Now.Elev >= b.Now.Elev && (a.Now.Tower == b.Now.Tower || a.Now.Tower.Length == 0 || b.Now.Tower.Length == 0)) return $"{a.Now.Name} do kalonte mbi {b.Now.Name}";
        return null;
    }

    /// <summary>Ajo që është nën nivelin më të ulët dhe nuk kopjohet në një kat tjetër: themeli, gropa, kokat, shiritat.</summary>
    static bool Under(Element e) => e.Cat == Cat.Foundation || e.Role.Length > 0 || PlanSheet.KindOf(e) is SlabKind.Raft or SlabKind.Pit or SlabKind.Cap or SlabKind.Footing;

    /// <summary>Kati i soletës, traut ose shkallës (Own); te kolona dhe muri kati i bazës dhe i majës.</summary>
    static (Element E, Chain C, Level? Own, Level? Lo, Level? Hi) Place(Element e, Chain c)
    {
        switch (e.Cat)
        {
            case Cat.Column: return (e, c, null, c.Of(Math.Min(e.P1.Z, e.P2.Z)), c.Of(Math.Max(e.P1.Z, e.P2.Z)));
            case Cat.Wall:
            {
                double z0 = Math.Min(e.P1.Z, e.P2.Z); var lo = c.Of(z0);
                return (e, c, null, lo, e.H > 0 ? c.Of(PlanLevel.Top(e)) : c.Old.FirstOrDefault(l => l.Name == e.TopLevel) ?? (lo is null ? null : c.Next(lo)));
            }
            case Cat.Beam: return (e, c, c.Of(Math.Max(e.P1.Z, e.P2.Z)), null, null);
            case Cat.Stair:
            {
                double z0 = e.Outline.Select(q => q.Z).Append(e.P1.Z).Append(e.P2.Z).Min(); var lo = c.Old.LastOrDefault(l => l.Elev <= z0 + 60);
                return (e, c, lo, lo, lo is null ? null : c.Next(lo));
            }
            default:
            {
                if (PlanSheet.Owner(e, c.Old) is { } own) return (e, c, own, null, null);
                // soleta në mes të katit (pushimi i shkallës): shkon me katin ku qëndron, si shkalla
                double z = e.Outline.Select(q => q.Z).Append(e.P1.Z).Max(); var lo = Under(e) || PlanSheet.KindOf(e) == SlabKind.Ramp ? null : c.Old.LastOrDefault(l => l.Elev <= z);
                return lo is not null && c.Next(lo) is { } hi ? (e, c, null, lo, hi) : (e, c, null, null, null);
            }
        }
    }

    /// <summary>Kuotat e reja të të gjitha pikave të elementit; muri ruan majën e vet.</summary>
    static void Lift(Element e, Func<double, double> f)
    {
        double top = e.Cat == Cat.Wall && e.H > 0 ? f(PlanLevel.Top(e)) : 0;
        e.P1 = Z(e.P1, f(e.P1.Z)); e.P2 = Z(e.P2, f(e.P2.Z));
        if (e.Cat == Cat.Wall && e.H > 0) e.H = Math.Max(100, top - Math.Max(e.P1.Z, e.P2.Z));
        for (int i = 0; i < e.Outline.Count; i++) e.Outline[i] = Z(e.Outline[i], f(e.Outline[i].Z));
        foreach (var h in e.Holes) for (int i = 0; i < h.Count; i++) h[i] = Z(h[i], f(h[i].Z));
        if (e.Path is { } path) for (int i = 0; i < path.Count; i++) path[i] = Z(path[i], f(path[i].Z));
    }

    static double Rise(Element e) => e.Cat == Cat.Stair && e.Steps > 0 ? Math.Abs(e.P2.Z - e.P1.Z) / e.Steps : 0;

    /// <summary>Shkalla dhe hapjet në lartësinë e re: ngjitja e shkallareve dhe hapja që nuk nxë më.</summary>
    static void Fits(Element e, Element? src, PlanResult res, double h0 = 0, double rise0 = 0)
    {
        if (src is not null) { h0 = src.H; rise0 = Rise(src); }
        double r1 = Rise(e);
        if (rise0 > 0 && Math.Abs(r1 - rise0) > 0.5)
            Once(res, new PlanEffect(e.Id, PlanEdit.DefaultName(e), "ngjitja e shkallareve", $"{Num.F(rise0 / 10, "0.0")} → {Num.F(r1 / 10, "0.0")} cm", r1 is > 185 or < 140 ? Impact.Bad : Impact.Warn));
        if (e.Cat == Cat.Wall && e.H > 0 && e.H < h0 - 0.5 && e.Openings.Any(o => o.Head > e.H - 100))
            Once(res, new PlanEffect(e.Id, PlanEdit.DefaultName(e), "hapja nuk nxë në lartësinë e re të murit", $"{Num.F(e.H / 1000, "0.00")} m", Impact.Bad));
    }

    static void Once(PlanResult res, PlanEffect f) { if (!res.Effects.Any(x => x.Name == f.Name && x.What == f.What && x.Value == f.Value)) res.Effects.Add(f); }

    static void Tell(VkProject p, List<Level> old, List<(Level L, Level? Was, LevelEdit? Ed)> now, HashSet<Element> drop, List<Element> add, PlanResult res)
    {
        void Say(string n, string what, string v, Impact i = Impact.Info) => res.Effects.Insert(res.Effects.Count(f => f.Id.Length == 0), new PlanEffect("", n, what, v, i));
        double Height(IEnumerable<Level> all, Level l) => all.Where(o => o.Elev > l.Elev && (o.Tower == l.Tower || o.Tower.Length == 0 || l.Tower.Length == 0)).Select(o => o.Elev - l.Elev).DefaultIfEmpty(0).Min();
        foreach (var (l, was, e) in now)
        {
            if (was is null) { Say(l.Name, "kat i ri", Num.Level(l.Elev) + (e?.Like is { } k && old.FirstOrDefault(o => o.Id == k) is { } s ? $", si {s.Name}" : ", bosh")); continue; }
            if (was.Name != l.Name) Say(was.Name, "quhet", l.Name);
            double h0 = Height(old, was), h1 = Height(now.Select(x => x.L), l);
            if (h0 > 0 && h1 > 0 && Math.Abs(h0 - h1) > 0.5) Say(l.Name, "lartësia", $"{Num.F(h0 / 1000, "0.00")} → {Num.F(h1 / 1000, "0.00")} m");
            if (was.Tip != l.Tip) Say(l.Name, l.Tip.Length > 0 ? "përsërit" : "kat më vete", now.FirstOrDefault(x => x.L.Id == l.Tip).L?.Name ?? "");
            if (was.Tower != l.Tower) Say(l.Name, "kalon te", l.Tower.Length > 0 ? l.Tower : "të përbashkëtat");
        }
        foreach (var l in old.Where(l => now.All(x => x.Was != l))) Say(l.Name, "fshihet", drop.Count == 0 ? "" : $"{drop.Count(e => e.Cat == Cat.Column)} kolona, {drop.Count(e => e.Cat == Cat.Beam)} trarë, {drop.Count(e => e.Cat == Cat.Wall)} mure, {drop.Count(e => e.Cat == Cat.Slab)} soleta");
        if (add.Count > 0) Say("Elemente të reja", $"{add.Count(e => e.Cat == Cat.Column)} kolona, {add.Count(e => e.Cat == Cat.Beam)} trarë, {add.Count(e => e.Cat == Cat.Wall)} mure, {add.Count(e => e.Cat == Cat.Slab)} soleta", "pa forca nga MIDAS-i", Impact.Warn);
        if (res.Changed.Count > 0 && p.Elements.Any(e => e.Req is not null)) Say("MIDAS", "forcat janë të strukturës së mëparshme", "bëj analizën përsëri", Impact.Warn);
    }
}
