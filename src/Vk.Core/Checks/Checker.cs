using System.Text;
using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Checks;

public enum Status { Ok, Fail, NoRebar }

/// <summary>Një kontroll: çfarë është vendosur, kufiri, referenca e normës dhe si ndreqet.</summary>
public sealed record CheckLine(string Name, string Ref, string Value, string Limit, bool Ok, string Fix = "")
{
    /// <summary>Kalon me vërejtje: një rekomandim i normës që nuk plotësohet ose forcat që mungojnë. Nuk e bën elementin "nuk kalon", por del portokalli.</summary>
    public bool Warn { get; init; }
    /// <summary>Sa e mbush seksionin, tokën ose pilotën kjo kërkesë (1 = plot); 0 = rreshti mat hekurin ose një rregull, jo përmasat.</summary>
    public double Use { get; init; }
    /// <summary>Emri i shkurtër i <see cref="Use"/> në listën e rezultateve: "M", "shpimi", "ulja l/d", "toka"….</summary>
    public string UseBy { get; init; } = "";
    /// <summary>"✓" kalon, "!" kalon me vërejtje, "✗" nuk kalon.</summary>
    public string Sign => !Ok ? "✗" : Warn ? "!" : "✓";
    /// <summary>"→ ç'duhet bërë" te rreshtat që nuk kalojnë dhe te vërejtjet.</summary>
    public string Hint => (Ok && !Warn) || Fix.Length == 0 ? "" : "→ " + Fix;
    /// <summary>"1539 mm²/m  (≥ 1270 mm²/m)"; pa kllapa bosh kur kontrolli e ka kufirin brenda tekstit.</summary>
    public string Text => Limit.Length > 0 ? $"{Value}  ({Limit})".Trim() : Value;
    /// <summary>Emri me vlerën: "As poshtë u: 1539 mm²/m  (≥ 1270 mm²/m)".</summary>
    public string Line => Text.Length > 0 ? $"{Name}: {Text}" : Name;
    /// <summary>E njëjta me referencën e rregullit: "(kufiri ≥ 40°, EC2 6.5.4)".</summary>
    public string Full
    {
        get
        {
            string q = string.Join(", ", new[] { Limit.Length > 0 ? "kufiri " + Limit : "", Ref }.Where(x => x.Length > 0));
            return (Value.Length > 0 ? $"{Name}: {Value}" : Name) + (q.Length > 0 ? $" ({q})" : "");
        }
    }
}

/// <summary>Rezultati i kontrollit për një element (kolona: për kat).</summary>
public sealed class ElementCheck
{
    public Cat Cat { get; init; }
    public string Mark { get; set; } = "";
    /// <summary>Pozicioni sipas akseve (B/3, A/1–A/2).</summary>
    public string Where { get; init; } = "";
    public string Level { get; init; } = "";
    public string Section { get; init; } = "";
    /// <summary>Hekuri i vendosur, p.sh. "12Ø20 + Ø8/10/15".</summary>
    public string Provided { get; set; } = "";
    public double AsReq { get; set; }
    public double AsProv { get; set; }
    /// <summary>Muri: vertikalet e trupit në secilën faqe (mm²/m), majtas dhe djathtas boshtit të elementit.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public (double P, double M)? AsFace { get; set; }
    /// <summary>Muret: horizontalet në të dy faqet (mm²/m).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public double AsHor { get; set; }
    /// <summary>Trau: ulja e llogaritur dhe ngritja e kallëpit.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public BeamSagResult? Sag { get; set; }
    /// <summary>revit | auto | dorë</summary>
    public string Origin { get; set; } = "";
    public P2 At { get; init; }
    public List<string> Ids { get; } = new();
    public List<CheckLine> Lines { get; } = new();
    public bool HasRebar { get; set; }
    /// <summary>
    /// Shfrytëzimi i seksionit (1 = plot): kërkesa e analizës ndaj më të madhes që mban betoni i kësaj mase, me hekurin më të madh që lejon
    /// kodi. 0 kur nuk ka forca. Mbi 1 seksioni duhet rritur; hekuri i vendosur matet veç te <see cref="BarUse"/>.
    /// </summary>
    public double Use { get; set; }
    /// <summary>Shfrytëzimi i çdo elementi, kur rreshti ka disa (pilotat e një tipi); përndryshe <see cref="Use"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public Dictionary<string, double>? Each { get; set; }
    public double UseOf(string id) => Each is not null && Each.TryGetValue(id, out double u) ? u : Use;
    /// <summary>Çfarë e jep shfrytëzimin e seksionit: "νd", "N + M", "M sipër, I", "V"…</summary>
    public string UseBy { get; set; } = "";
    /// <summary>Kërkesa ndaj hekurit të vendosur (1 = plot); armimi automatik është pothuaj gjithmonë afër 1.</summary>
    public double BarUse { get; set; }
    public string BarUseBy { get; set; } = "";
    /// <summary>Përqindja që tregohet: ajo e seksionit, ose ajo e hekurit kur pikërisht hekuri nuk mjafton.</summary>
    public (double U, string By) Shown => Use <= 1 && BarUse > 1.005 && Status == Status.Fail ? (BarUse, BarUseBy) : (Use, UseBy);
    internal void Uses(double u, string by) { if (u > Use) { Use = u; UseBy = by; } }
    internal void Bars(double u, string by) { if (u > BarUse) { BarUse = u; BarUseBy = by; } }

    public Status Status => !HasRebar ? Status.NoRebar : Lines.All(l => l.Ok) ? Status.Ok : Status.Fail;
    public string Verdict => Status switch { Status.Ok => "KALON", Status.Fail => "NUK KALON", _ => "PA ARMIM" };

    /// <summary>Çfarë duhet: "mungojnë 412 mm² ≈ 2Ø18" ose "mjafton (rezervë 12%)".</summary>
    public string Need
    {
        get
        {
            // seksioni i vogël del i pari: hekuri nuk e zgjidh
            var f = Lines.Where(l => !l.Ok && l.Fix.Length > 0).Select(l => l.Fix).Distinct().OrderBy(x => x.StartsWith("rrit ", StringComparison.Ordinal) ? 0 : 1).ToList();
            if (f.Count > 0) return string.Join("; ", f);
            if (AsReq > 0 && AsProv > 0) return $"mjafton (rezervë {100 * (AsProv / AsReq - 1):0}%)";
            return "mjafton";
        }
    }

    public string CatName => Cat switch
    {
        Cat.Column => "Kolonë", Cat.Beam => "Tra", Cat.Wall => "Mur", Cat.Slab => "Soletë", Cat.Foundation => "Themel", Cat.Stair => "Shkallë", _ => "Element",
    };
}

/// <summary>
/// Kontrolli i armimit për çdo element që kërkon armim (kolona, trarë, mure, soleta, themele),
/// sipas EC2/EC8 dhe kërkesave të MIDAS-it. Punon njësoj për armimin nga Revit, me dorë ose të gjeneruar.
/// </summary>
public static class Checker
{
    /// <summary>Kontrolli; <paramref name="only"/> = vetëm një kategori, <paramref name="ids"/> = vetëm këto elemente (redaktori live).</summary>
    public static List<ElementCheck> Run(VkProject p, Urim r, Cat? only = null, ISet<string>? ids = null)
    {
        r = r.For(p.Info);
        PileDesign.Normalize(p);
        bool Want(Cat c) => only is null || only == c;
        bool footings = Want(Cat.Foundation) && p.Elements.Any(e => Footings.IsPad(e) || Footings.IsStrip(e) || Footings.IsTie(e)) || Want(Cat.Beam) && p.Elements.Any(Footings.IsRib);
        var (pads, strips) = footings ? Footings.Run(p, r) : (new List<FootingDesign>(), new List<FootingDesign>());
        var res = new List<ElementCheck>();
        // kontrolli i plotë: soletat, radieri dhe gropat nga i njëjti projektim i planeve (llogaritja më e rëndë e hapjes)
        List<SlabFloorDesign>? floors = null; List<SlabFloorDesign>? Floors() => only is null && ids is null ? floors ??= SlabChecks.All(p, r) : null;
        if (Want(Cat.Column))
        {
            ColumnAnalysis.EnsureAll(p, r);
            var stacks = Columns.Stacks(p, r);
            if (stacks.Count > 0) Columns.Group(stacks);
            foreach (var s in stacks)
                for (int i = 0; i < s.Storeys.Count; i++)
                    if (ids is null || ids.Contains(s.Storeys[i].Col.Id)) res.Add(Column(p, s, i, r));
        }
        // trarët: për çdo hapësirë të linjës (copat kalojnë nga një element te tjetri); të pjerrëtit si element
        if (Want(Cat.Beam))
        {
            var lines = Beams.Lines(p);
            if (lines.Count > 0) Beams.Group(lines);
            var spans = lines.SelectMany(ln => ln.Spans.Select(sp => (Ln: ln, Sp: sp))).Where(x => ids is null || ids.Contains(x.Sp.El.Id)).ToList();
            var done = new ElementCheck[spans.Count]; p.Results?.Warm();
            if (spans.Count < 8) for (int i = 0; i < done.Length; i++) done[i] = BeamSpan(p, spans[i].Ln, spans[i].Sp, r); else Parallel.For(0, done.Length, i => done[i] = BeamSpan(p, spans[i].Ln, spans[i].Sp, r));
            res.AddRange(done);
            foreach (var b in p.Of(Cat.Beam).Where(b => !lines.Any(l => l.Elements.Contains(b)) && (ids is null || ids.Contains(b.Id)))) res.Add(Beam(p, b, r));
        }
        bool In(Element e) => ids is null || ids.Contains(e.Id);
        static bool AutoPit(Element e) => e.Rebar.Count == 0 && e.Outline.Count >= 3 && e.Cat is Cat.Slab or Cat.Foundation && Drawing.PlanSheet.KindOf(e) == Drawing.SlabKind.Pit;
        // muret dhe fundi i pishinës pa armim nga Revit i armon PoolDesign: një rresht "Pishina P1"
        var poolWalls = p.Elements.Any(e => PoolDesign.IsPoolSlab(e) && e.Rebar.Count == 0) ? PoolDesign.PoolWallIds(p) : new HashSet<string>();
        if (Want(Cat.Wall))
        {
            // elementet e modelit në të njëjtën vijë dhe kat janë një mur: armimi i murit ruhet te elementi i parë
            var carrier = new Dictionary<string, Element>();
            if (p.Of(Cat.Wall).Any(w => In(w) && w.Rebar.Count == 0 && !poolWalls.Contains(w.Id)) && p.Of(Cat.Wall).Any(w => w.Rebar.Count > 0))
                foreach (var st in Walls.Build(p, r, pools: false).Stacks.SelectMany(s => s.Storeys))
                    if (st.Els.FirstOrDefault(x => x.Rebar.Count > 0) is { } src)
                        foreach (var x in st.Els.Where(x => x.Rebar.Count == 0)) carrier.TryAdd(x.Id, src);
            var ends = new WallEndChecks(p, r);
            foreach (var w in p.Of(Cat.Wall).Where(w => In(w) && !(poolWalls.Contains(w.Id) && w.Rebar.Count == 0)))
            {
                var ec = Wall(p, w, r, carrier.GetValueOrDefault(w.Id) ?? w, ends.Columns(w));
                ec.Lines.AddRange(ends.Of(w, ec.AsProv, ec.AsFace, ec.AsHor)); ends.Uses(w, ec);
                res.Add(ec);
            }
        }
        if (Want(Cat.Slab))
        {
            // rampat e projektuara nga pluginu (RampDesign) kontrollohen me rregullat e tyre
            foreach (var e in p.Of(Cat.Slab).Where(e => In(e) && !((RampDesign.IsRamp(e) || PoolDesign.IsPoolSlab(e) || JoistDesign.IsJoistSlab(e)) && e.Rebar.Count == 0) && !SlabChecks.Designed(e) && !AutoPit(e))) res.Add(Panel(p, e, r, false));
            // soletat pa hekur nga Revit-i i armon programi: kontrollohet armimi i projektuar
            res.AddRange(SlabChecks.Run(p, r, e => e.Cat == Cat.Slab, ids, Floors()));
            // soletat me traveta (dhe panelet bosh që plani i quan traveta) i projekton JoistDesign: një rresht për çdo tip brinje
            res.AddRange(Joists(p, r).Where(c => ids is null || c.Ids.Any(ids.Contains)));
            if (p.Elements.Any(e => RampDesign.IsRamp(e) && e.Rebar.Count == 0))
                res.AddRange(Ramps(p, r).Where(c => ids is null || c.Ids.Any(ids.Contains)));
            if (poolWalls.Count > 0 || p.Elements.Any(e => PoolDesign.IsPoolSlab(e) && e.Rebar.Count == 0))
                res.AddRange(Pools(p, r).Where(c => ids is null || c.Ids.Any(ids.Contains)));
        }
        if (Want(Cat.Foundation))
        {
            foreach (var e in p.Of(Cat.Foundation).Where(e => In(e) && !PileDesign.IsPile(e) && !PileDesign.IsCap(e) && !Footings.IsPad(e) && !Footings.IsStrip(e)
                                                             && !SlabChecks.Designed(e) && !AutoPit(e)))
                res.Add(Panel(p, e, r, true));
            res.AddRange(SlabChecks.Run(p, r, e => e.Cat == Cat.Foundation, ids, Floors()));
            if (p.Elements.Any(AutoPit)) res.AddRange(SlabChecks.Pits(p, r, Floors()).Where(c => ids is null || c.Ids.Any(ids.Contains)));
            if (p.Elements.Any(PileDesign.IsPile)) res.AddRange(Piles(p, r).Where(c => ids is null || c.Ids.Any(ids.Contains)));
            res.AddRange(FootingChecks(p, r, pads.Concat(strips)).Where(c => ids is null || c.Ids.Any(ids.Contains)));
        }
        if (Want(Cat.Stair) && p.Elements.Any(e => e.Cat == Cat.Stair))
        {
            res.AddRange(Stairs(p, r).Where(c => ids is null || c.Ids.Any(ids.Contains)));
        }
        foreach (var ec in res.Where(c => c.Cat is Cat.Slab or Cat.Foundation or Cat.Stair)) foreach (var l in ec.Lines.Where(l => l.Use > 0)) ec.Uses(l.Use, l.UseBy);
        return res;
    }

    /// <summary>Rampat: një rresht për çdo rampë, me kontrollet e projektimit (RampDesign).</summary>
    static IEnumerable<ElementCheck> Ramps(VkProject p, Urim r)
    {
        foreach (var rc in RampDesign.Run(p, r))
        {
            if (p.Elements.Any(e => e.Rebar.Count > 0 && rc.Ids.Contains(e.Id))) continue;
            var at = rc.PlanAt(rc.Lh / 2, 0);
            var ec = new ElementCheck
            {
                Cat = Cat.Slab, Mark = $"Rampa {rc.Mark}", Where = GridRef.Label(p, at, 1e9), Level = rc.Level,
                Section = $"h={Num.Cm(rc.H)} i={rc.SlopeText}% B={Num.Cm(rc.B)}", At = at, Origin = rc.Manual ? "dore" : "auto", HasRebar = true,
                Provided = $"Ø{rc.DiaM:0}/{Num.Cm5(rc.SM)} kryesoret, Ø{rc.DiaT:0}/{Num.Cm5(rc.ST)} sipër, Ø{rc.DiaD:0}/{Num.Cm5(rc.SD)}",
                AsReq = rc.AsReq, AsProv = rc.AsProvM,
            };
            ec.Ids.AddRange(rc.Ids);
            ec.Lines.AddRange(rc.Checks);
            yield return ec;
        }
    }

    /// <summary>Pishinat: një rresht për çdo pishinë (fundi + muret), me kontrollet e projektimit (PoolDesign, EN 1992-3).</summary>
    static IEnumerable<ElementCheck> Pools(VkProject p, Urim r)
    {
        // vaska që programi nuk e projekton për ujin (formë L, mungon një mur): rresht i kuq, jo heshtje
        foreach (var e in p.Elements.Where(e => PoolDesign.IsPoolSlab(e) && e.Rebar.Count == 0))
        {
            if (PoolDesign.Why(p, e) is not { Length: > 0 } why) continue;
            var at = Geo.Centroid(e.Outline.Select(q => q.XY).ToList()); var ws = PoolDesign.WallsOf(p, e); double z = e.Outline.Max(q => q.Z);
            var no = new ElementCheck { Cat = Cat.Slab, Mark = $"Pishina {(e.Mark.Length > 0 ? e.Mark : e.Type)}", Where = GridRef.Label(p, at, 1e9), Level = p.Levels.OrderBy(l => Math.Abs(l.Elev - z)).FirstOrDefault()?.Name ?? Num.Level(z),
                Section = $"fundi {Num.Cm(e.B > 0 ? e.B : 300)} cm, {ws.Count} mure", At = at, Origin = "auto", HasRebar = true };
            no.Ids.Add(e.Id); no.Ids.AddRange(ws.Select(w => w.Id));
            no.Lines.Add(new("Pishina e pa projektuar për ujin", "EN 1992-3", why, "vaskë drejtkëndëshe me 4 mure", false, "llogarit muret dhe fundin me presionin e ujit në MIDAS dhe vendos hekurin e tyre në Revit, ose ndaje në vaska drejtkëndëshe"));
            yield return no;
        }
        foreach (var pc in PoolDesign.Run(p, r))
        {
            if (p.Elements.FirstOrDefault(e => e.Id == pc.Id) is { Rebar.Count: > 0 }) continue;
            var at = pc.O;
            var ec = new ElementCheck
            {
                Cat = Cat.Slab, Mark = $"Pishina {pc.Mark}", Where = GridRef.Label(p, at, 1e9), Level = pc.Level,
                Section = $"{pc.Lx / 1000:0.00}×{pc.Ly / 1000:0.00} m H={Num.Cm(pc.H)} hw={pc.TText} hb={Num.Cm(pc.Hb)}", At = at,
                Origin = pc.Manual ? "dore" : "auto", HasRebar = true,
                Provided = $"muri Ø{pc.DiaVW:0}/{Num.Cm5(pc.SVW)} ujë, Ø{pc.DiaVE:0}/{Num.Cm5(pc.SVE)} dhé, Ø{pc.DiaH:0}/{Num.Cm5(pc.SH)} hor.; fundi Ø{pc.DiaBB:0}/{Num.Cm5(pc.SBB)} + Ø{pc.DiaBT:0}/{Num.Cm5(pc.SBT)}",
                AsReq = Math.Max(pc.AsMinWall, Math.Max(pc.AsReqW, pc.AsReqE)), AsProv = Math.Min(pc.Area(pc.DiaH, pc.SH), Math.Min(pc.Area(pc.DiaVW, pc.SVW), pc.Area(pc.DiaVE, pc.SVE))),
            };
            ec.Ids.AddRange(pc.Ids);
            ec.Lines.AddRange(pc.Checks);
            yield return ec;
        }
    }

    /// <summary>Soletat me traveta: një rresht për çdo tip brinje dhe kat (JoistDesign, R-TR2…R-TR13).</summary>
    static IEnumerable<ElementCheck> Joists(VkProject p, Urim r)
    {
        foreach (var jf in JoistDesign.Run(p, r))
            foreach (var t in jf.Types)
            {
                var rep = t.Rep;
                if (t.Panels.All(x => p.Elements.FirstOrDefault(e => e.Id == x.S.Id) is { Rebar.Count: > 0 })) continue;
                var at = rep.C;
                var d0 = rep.Dirs[0];
                var ec = new ElementCheck
                {
                    Cat = Cat.Slab, Mark = $"Traveta {t.Mark}", Where = GridRef.Label(p, at, 1e9), Level = jf.Name,
                    Section = $"h={Num.Cm(rep.H)} ({Num.Cm(rep.Hb)}+{Num.Cm(rep.Top)}), i={rep.I / 10:0.#}, {t.Panels.Count} panel{(t.Panels.Count == 1 ? "" : "e")}",
                    At = at, Origin = rep.Manual ? "dore" : "auto", HasRebar = true,
                    Provided = string.Join("; ", rep.Dirs.Select(d => (rep.Cross ? (d.First ? "X: " : "Y: ") : "") +
                                                                     $"poshtë {d.BotText}, sipër {d.TopText(0)}/{d.TopText(1)}, lidhëse 1Ø{d.TieDia}")) +
                               string.Concat(rep.Zones.Select(z => $"; cepi i lirë {(rep.Cross ? (z.First ? "X " : "Y ") : "")}{Num.Cm(z.Ln)} cm: sipër {z.TopText(1 - z.Tip)}")) + $"; rrjeta Ø{rep.MeshDia}/{Num.Cm5(rep.MeshS)}",
                    AsReq = d0.AsBot, AsProv = d0.AsBotProv,
                };
                ec.Ids.AddRange(t.Panels.Select(x => x.S.Id).Where(x => x.Length > 0).Distinct());
                ec.Lines.AddRange(rep.Checks);
                yield return ec;
            }
    }

    /// <summary>Shkallët: një rresht për çdo krah (prerja a-a, b-b…), me kontrollet e projektimit (StairDesign, StairCurve, StairOther).</summary>
    static IEnumerable<ElementCheck> Stairs(VkProject p, Urim r)
    {
        // format që programi nuk i projekton: rresht i kuq, jo heshtje
        foreach (var (mark, form, fl, why) in StairDesign.Undesigned(p, r))
        {
            var e = fl.MinBy(x => Math.Min(x.P1.Z, x.P2.Z))!; var c = Geo.BoundsOf(e.Outline.Count > 0 ? e.Outline.Select(q => q.XY) : new[] { e.P1.XY, e.P2.XY }).Center; double z = Math.Min(e.P1.Z, e.P2.Z);
            var no = new ElementCheck { Cat = Cat.Stair, Mark = $"{mark} {Vk.Core.Analysis.StairForms.Short(form)}", Where = GridRef.Label(p, c, 1e9), Level = p.Levels.OrderBy(l => Math.Abs(l.Elev - z)).FirstOrDefault()?.Name ?? Num.Level(z),
                Section = $"t={Num.Cm(e.B > 0 ? e.B : 180)}, {fl.Count} krah{(fl.Count == 1 ? "" : "ë")}", At = c, Origin = "auto", HasRebar = true };
            no.Ids.AddRange(fl.Select(x => x.Id));
            no.Lines.Add(new("Shkalla e pa projektuar", "docs/SHKALLET_MODELET.md", Vk.Core.Analysis.StairForms.Name(form), "krah monolit (pllakë e pjerrët)", false, why + " Llogarite veçmas dhe vendos hekurin në Revit."));
            yield return no;
        }
        foreach (var sc in StairDesign.Run(p, r))
            foreach (var fd in sc.Flights)
            {
                var f = fd.F;
                var at = (f.From + f.To) / 2;
                var ec = new ElementCheck
                {
                    Cat = Cat.Stair, Mark = $"{sc.Mark} krahu {fd.Index + 1}", Where = GridRef.Label(p, at, 1e9),
                    Level = sc.Floors.Count > 1 ? $"{sc.Levels[0]}÷{sc.Levels[^1]}" : sc.Level,
                    Section = $"t={Num.Cm(f.T)} {f.N}×{Num.Step(f.R)}/{Num.Step(f.G)}", At = at, Origin = fd.Manual ? "dore" : "auto", HasRebar = true,
                    Provided = $"Ø{fd.DiaB:0}/{Num.Cm5(fd.SB)} poshtë, Ø{fd.DiaT:0}/{Num.Cm5(fd.ST)} sipër, Ø{fd.DiaD:0}/{Num.Cm5(fd.SD)}",
                    AsReq = fd.AsReq, AsProv = fd.AsProvB,
                };
                ec.Ids.AddRange(sc.Ids);
                ec.Lines.AddRange(fd.Checks);
                yield return ec;
            }
        foreach (var c in StairCurve.Run(p, r))
        {
            var f = c.F; var at = f.At(f.Len / 2, 0); bool up = c.Forces.LongT * c.AsProvB > c.Forces.LongB * c.AsProvT;          // faqja me rezervën më të vogël
            var ec = new ElementCheck
            {
                Cat = Cat.Stair, Mark = $"{c.Mark} {StairCurve.Kind(c)}", Where = GridRef.Label(p, at, 1e9), Level = c.Floors.Count > 1 ? $"{c.Levels[0]}÷{c.Levels[^1]}" : c.Level,
                Section = $"t={Num.Cm(f.T)} {f.N}×{Num.Step(f.R)}/{Num.Step(f.G)}", At = at, Origin = c.Manual ? "dore" : "auto", HasRebar = true,
                Provided = $"Ø{c.DiaB:0}/{Num.Cm5(c.SB)} poshtë, Ø{c.DiaT:0}/{Num.Cm5(c.ST)} sipër, StØ{c.DiaD:0}/{Num.Cm5(c.SD)}", AsReq = Math.Max(c.AsMin, up ? c.Forces.LongT : c.Forces.LongB), AsProv = up ? c.AsProvT : c.AsProvB,
            };
            ec.Ids.AddRange(c.Ids); ec.Lines.AddRange(c.Checks); yield return ec;
        }
        foreach (var c in StairOther.Run(p, r))
        {
            var f = c.F; var at = StairOther.Center(c); bool up = c.Form == Vk.Core.Analysis.StairForm.Konsol || c.AsReqT * c.AsProvB > c.AsReqB * c.AsProvT;
            var ec = new ElementCheck
            {
                Cat = Cat.Stair, Mark = $"{c.Mark} {StairOther.Kind(c)}", Where = GridRef.Label(p, at, 1e9), Level = c.Floors.Count > 1 ? $"{c.Levels[0]}÷{c.Levels[^1]}" : c.Level,
                Section = c.IsLanding ? $"t={Num.Cm(c.Landing!.L.T)} {Num.Cm(c.Landing.L.Depth)}×{Num.Cm(c.Landing.L.Width)}" : $"t={Num.Cm(f.T)} {f.N}×{Num.Step(f.R)}/{Num.Step(f.G)}", At = at, Origin = c.Manual ? "dore" : "auto", HasRebar = true,
                Provided = StairOther.Provided(c), AsReq = up ? c.AsReqT : c.AsReqB, AsProv = up ? c.AsProvT : c.AsProvB,
            };
            ec.Ids.AddRange(c.Ids); ec.Lines.AddRange(c.Checks); yield return ec;
        }
    }

    /// <summary>Pilotat dhe kokat: armimi i projektuar nga pluginu (PileDesign) dhe kontrollet e tij.</summary>
    static IEnumerable<ElementCheck> Piles(VkProject p, Urim r)
    {
        var (piles, caps) = PileDesign.Run(p, r);
        // sa mban secila pilotë më vete: ajo nën radier sipas vendit të saj, ajo nën kokë sipas pilotës më të ngarkuar të kokës
        var capped = new Dictionary<string, double>(); foreach (var cd in caps.Where(c => c.PileCapacity > 0)) foreach (var id in cd.PileIds) capped[id] = cd.PileN / cd.PileCapacity;
        foreach (var pd in piles)
        {
            var at = pd.At.Count > 0 ? pd.At[0] : new P2(0, 0);
            double asP = pd.NHead * Urim.Area(pd.Dia);
            var ec = new ElementCheck
            {
                Cat = Cat.Foundation, Mark = pd.Mark, Where = GridRef.Label(p, at, 1e9), Level = Num.Level(pd.ZHead),
                Section = $"pilotë Ø{Num.Cm(pd.D)} L={Num.F(pd.L / 1000, "0.00")} m", At = at, Origin = "auto", HasRebar = true,
                Provided = $"{pd.NHead}Ø{pd.Dia:0} + spirale Ø{pd.DSp:0}/{Num.Cm5(pd.SCr)}/{Num.Cm5(pd.S)}", AsReq = pd.AsHead, AsProv = asP,
            };
            ec.Ids.AddRange(pd.Ids);
            ec.Each = pd.Ids.Select(id => (Id: id, U: pd.Acts.TryGetValue(id, out var a) ? Math.Max(pd.Allow > 0 ? a.Serve / pd.Allow : 0, a.N / Math.Max(pd.NRd, 1)) : capped.GetValueOrDefault(id))).Where(x => x.U > 0).ToDictionary(x => x.Id, x => x.U);
            ec.Lines.Add(new("Gjatësoret", "EC2 9.8.5 tab. 9.6N", $"{asP:0} mm²", $"≥ {pd.AsHead:0} mm²", asP >= pd.AsHead - 1));
            if (pd.NEd > 0)
                ec.Lines.Add(new("NEd ≤ NRd", "EC2 2.4.2.5", $"{pd.NEd:0} kN", $"≤ {pd.NRd:0} kN", pd.NEd <= pd.NRd, pd.NEd > pd.NRd ? "rrit D" : "") { Use = pd.NEd / Math.Max(pd.NRd, 1), UseBy = "N" });
            if (pd.Serve > 0 && pd.Allow > 0)
                ec.Lines.Add(new("Aftësia e pilotës (shfrytëzim)", "EC7 7.6.2", $"{pd.Serve:0} kN" + (pd.Midas ? "" : " (nga planet)"), $"≤ {pd.Allow:0} kN", pd.Serve <= pd.Allow + 0.5, pd.Serve > pd.Allow + 0.5 ? "shto pilota, zgjati ose ndrysho aftësinë sipas raportit (RP-08)" : "") { Use = pd.Serve / pd.Allow, UseBy = "aftësia e pilotës" });
            if (pd.NEdMin < 0) ec.Lines.Add(new("Tërheqja nga tërmeti", "EC2 9.8.5", $"{-pd.NEdMin:0} kN", $"≤ {pd.NLow * Urim.Area(pd.Dia) * r.Fyd / 1000:0} kN", -pd.NEdMin <= pd.NLow * Urim.Area(pd.Dia) * r.Fyd / 1000 + 0.5, "shto gjatësore (RP-01)"));
            yield return ec;
        }
        foreach (var cd in caps)
        {
            var at = cd.Global(new P2(0, 0));
            var ec = new ElementCheck
            {
                Cat = Cat.Foundation, Mark = cd.Mark, Where = GridRef.Label(p, at, 1e9), Level = Num.Level(cd.ZTop),
                Section = $"kokë {cd.Piles.Count} pilota h={Num.Cm(cd.H)}", At = at, Origin = "auto", HasRebar = true,
                Provided = string.Join(" + ", cd.Bands.GroupBy(b => b.Kind).Select(g => $"{g.Count()}×{g.First().N}Ø{g.First().Dia:0}")
                                              .Append($"rrjetë Ø{cd.MeshDia:0}/{Num.Cm5(cd.MeshS)}")),
            };
            ec.Ids.AddRange(cd.Ids); if (cd.Ids.Any(i => p.Elements.FirstOrDefault(x => x.Id == i) is { } cap && Alone(p, cap))) ec.Lines.Add(NoColumn());
            if (cd.Piles.Count > 1)
                ec.Lines.Add(new("Këndi i shtyllës", "EC2 6.5 (Blévot)", $"{cd.ThetaMin:0}°", $"≥ {r.CapThetaMin:0}°", cd.ThetaMin >= r.CapThetaMin - 0.05, "rrit h"));
            ec.Lines.Add(new("Nyjet", "EC2 6.5.4", Num.Ratio(cd.NodeRatio), "≤ 1.00", cd.NodeRatio <= 1, cd.NodeFix) { Use = cd.NodeRatio, UseBy = "nyjet" });
            if (cd.Piles.Count > 1 && cd.Columns.Count > 0)
                ec.Lines.Add(new("Prerja te faqja e kolonës", "EC2 6.2.2(6)", Num.Ratio(cd.VRatio), "≤ 1.00", cd.VRatio <= 1, "rrit h") { Use = cd.VRatio, UseBy = "V" });
            if (cd.PileCapacity > 0)
                ec.Lines.Add(new("Aftësia e pilotës", "EC7 7.6.2", $"{cd.PileN:0} kN", $"≤ {cd.PileCapacity:0} kN", cd.PileN <= cd.PileCapacity + 0.5, "shto pilota ose zgjati") { Use = cd.PileN / cd.PileCapacity, UseBy = "aftësia e pilotës" });
            // momenti që pilotat nuk e mbajnë (një pilotë ose një rresht i vetëm) thuhet më vete, jo si mungesë hekuri
            var off = cd.Warnings.Where(w => w.Contains("nuk mbahet nga pilotat")).ToList();
            if (off.Count > 0) ec.Lines.Add(new("Momenti mbi pilotat", "EC2 9.8.1(3), EC8 5.8.2", "nuk mbahet", "mbahet", false, string.Join("; ", off)));
            if (cd.Fail && ec.Lines.All(l => l.Ok))
                ec.Lines.Add(new("Brezat / As,min", "EC2 9.8.1", "jo", "po", false, string.Join("; ", cd.Warnings.Except(off))));
            yield return ec;
        }
    }

    /// <summary>Themelet e veçuara dhe shiritat: armimi i projektuar nga pluginu (Footings) dhe kontrollet e tij, një rresht për çdo themel.</summary>
    static IEnumerable<ElementCheck> FootingChecks(VkProject p, Urim r, IEnumerable<FootingDesign> all)
    {
        foreach (var fd in all)
            foreach (var id in fd.Ids)
            {
                var el = p.Elements.FirstOrDefault(x => x.Id == id);
                if (el is null) continue;
                var at = Geo.Centroid(el.Outline.Select(q => q.XY).ToList());
                var ec = new ElementCheck
                {
                    Cat = Cat.Foundation, Mark = fd.Mark, Where = GridRef.Label(p, at, 1e9), Level = Num.Level(fd.ZTop),
                    Section = fd.IsStrip ? $"shirit {Num.Cm(fd.Lv)}x{Num.Cm(fd.H)}" : $"themel {fd.Kind} {Num.Cm(fd.Lu)}x{Num.Cm(fd.Lv)}x{Num.Cm(fd.H)}",
                    At = at, Origin = "auto", HasRebar = true,
                    Provided = fd.IsStrip ? $"Ø{fd.DiaV:0}/{Num.Cm5(fd.SV)} + {fd.LongN}Ø{fd.LongDia:0}"
                             : $"Ø{fd.DiaU:0}/{Num.Cm5(fd.SU)} u, Ø{fd.DiaV:0}/{Num.Cm5(fd.SV)} v" + (fd.TopDia > 0 ? $", sipër Ø{fd.TopDia:0}" : ""),
                };
                ec.Ids.Add(id); if (Alone(p, el)) ec.Lines.Add(NoColumn()); else if (NoPiles(p, el)) ec.Lines.Add(PilesLost());
                ec.AsReq = fd.IsStrip ? fd.AsReqV : Math.Max(fd.AsReqU, fd.AsReqV);
                if (!fd.IsStrip && fd.AsReqU > 0)
                {
                    double pu = Urim.Area(fd.DiaU) * 1000 / fd.SU;
                    ec.Lines.Add(new("As poshtë u", "EC2 9.8.2.1 / 9.3.1.1", $"{pu:0} mm²/m", $"≥ {fd.AsReqU:0} mm²/m", pu >= fd.AsReqU - 1, $"duhen {fd.AsReqU:0} mm²/m"));
                }
                if (fd.AsReqV > 0)
                {
                    double pv = Urim.Area(fd.DiaV) * 1000 / fd.SV;
                    ec.Lines.Add(new(fd.IsStrip ? "As tërthore" : "As poshtë v", "EC2 9.8.2.1 / 9.3.1.1", $"{pv:0} mm²/m", $"≥ {fd.AsReqV:0} mm²/m", pv >= fd.AsReqV - 1, $"duhen {fd.AsReqV:0} mm²/m"));
                }
                ec.Lines.Add(new("Presioni i tokës", "EC7 6.5.2, Aneksi D", $"{fd.SigmaText} kN/m²", $"≤ {fd.SigmaAllow:0} kN/m²", fd.SigmaSls <= fd.SigmaAllow + 0.5, "rrit përmasat") { Use = fd.SigmaSls / Math.Max(fd.SigmaAllow, 1), UseBy = "toka" });
                if (fd.Turn.Length > 0) ec.Lines.Add(new("Përmbysja", "EC7 6.5.4", fd.Turn, "e ≤ B/3 (tërmeti 0.45·B)", false, "rrit përmasat ose lidhe me trarë"));
                string up = fd.Turn.Length > 0 ? "rrit përmasat në plan: themeli përmbyset" : "rrit h";
                ec.Lines.Add(new("Prerja në d nga faqja", "EC2 6.2.2", Num.Ratio(fd.VRatio), "≤ 1.00", fd.VRatio <= 1, up) { Use = fd.VRatio, UseBy = "V" });
                if (!fd.IsStrip)
                {
                    ec.Lines.Add(new("Shpimi", "EC2 6.4.4(2)", Num.Ratio(fd.PunchRatio), "≤ 1.00", fd.PunchRatio <= 1, up) { Use = fd.PunchRatio, UseBy = "shpimi" });
                    ec.Lines.Add(new($"Fitilat Ø{fd.StarterDia:0} në shtypje", "EC2 8.4.4", $"{Num.Cm(fd.StarterAvail)} cm", $"≥ {Num.Cm(fd.StarterLb)} cm",
                                     fd.StarterAvail >= fd.StarterLb - 0.5, "rrit h"));
                    if (fd.AnchorRatio > 0) ec.Lines.Add(new("Ankorimi i shufrave poshtë", "EC2 9.8.2.2", Num.Ratio(fd.AnchorRatio), "≤ 1.00", fd.AnchorRatio <= 1.005, "Ø më i vogël ose më dendur"));
                    if (fd.Slide is { } sl) ec.Lines.Add(new("Rrëshqitja", "EC7 6.5.3, EC8-5 5.4.1.1", $"H = {sl.H:0} kN ({sl.Combo})", $"≤ {sl.Hold:0} kN" + (fd.SlideOver >= 0.5 && fd.Tied ? $" + {fd.SlideOver:0} kN te trarët lidhës" : ""), !fd.Slides, "lidhe me trarë ose rrit përmasat"));
                }
                if (fd.Fail && ec.Lines.All(l => l.Ok))
                    ec.Lines.Add(new("Paralajmërime", "EC2 9.8.2", $"{fd.Warnings.Count}", "0", false, string.Join("; ", fd.Warnings)));
                yield return ec;
            }
    }

    // =============================================================== kolonat

    internal static ElementCheck Column(VkProject p, ColumnStack s, int i, Urim r)
    {
        var st = s.Storeys[i]; r = r.Of(st.Col);
        var sec = st.Sec;
        double cover = p.Info.CoverColumn, ac = sec.Area;
        var ec = new ElementCheck
        {
            Cat = Cat.Column, Mark = s.Mark, Where = s.Where, Level = st.BaseName,
            Section = sec.Label, At = s.At,
        };
        ec.Ids.Add(st.Col.Id);
        double req = st.Col.Req?.AsLong ?? 0;
        ec.AsReq = req;
        double asMin = Math.Max(req, r.RhoMinColumn * ac);

        // copat e zhvendosura (Objekti D) kalojnë katet: kati mund të mos ketë copë që fillon në të
        if (st.Long.Count == 0 && Columns.BarsAt(s, st, Columns.CutZ(st, r)).Count == 0)
        {
            var sug = SectionDesign.Design(sec, req, cover, r);
            ec.Lines.Add(new("Hekuri gjatësor", "EC8 5.4.3.2.2(1)", "mungon", $"As ≥ {asMin:0} mm²", false,
                $"duhet As ≥ {asMin:0} mm² (p.sh. {sug.Count}Ø{sug.Dia})"));
            return ec;
        }
        ec.HasRebar = true;
        ec.Origin = Origin(st.Long.Concat(st.Stirrups));

        double zc = Columns.CutZ(st, r);
        var bars = Columns.BarsAt(s, st, zc);
        if (bars.Count == 0) bars = Columns.BarsAt(s, st, st.Z0 + st.Height / 2);
        double asProv = bars.Sum(b => Urim.Area(b.Dia));
        ec.AsProv = asProv;
        int mainD = bars.Count > 0 ? (int)bars.GroupBy(b => b.Dia).OrderByDescending(g => g.Count()).First().Key : (int)st.Long.Select(x => x.Dia).DefaultIfEmpty(20).First();
        double dMax = bars.Count > 0 ? bars.Max(b => b.Dia) : mainD, dMin = bars.Count > 0 ? bars.Min(b => b.Dia) : mainD;
        ec.Provided = Describe(bars.Select(b => b.Dia)) + StirrupText(st);

        // 1. MIDAS
        // mungesa që qeveris: max(As,nev, ρmin·Ac) − As,vend (një mesazh i vetëm)
        string govern = Deficit(asMin - asProv, mainD);
        var an = ColumnAnalysis.Ensure(st, r, cover);
        if (req > 0)
            ec.Lines.Add(new(an is null ? "As ≥ As,nev (MIDAS)" : "As ≥ As,nev (analiza nga forcat e MIDAS-it)", an is null ? "MIDAS" : "EC2 5.8, 6.1",
                $"{asProv:0} mm²", $"≥ {req:0} mm²", asProv >= req - 1, govern));
        if (an is not null) AnalysisLines(ec, s, st, an, bars.Select(b => (b.At, (double)b.Dia)).ToList(), cover, r);
        // 2. ρ
        double rho = asProv / ac;
        ec.Lines.Add(new("ρ = As / Ac", "EC8 5.4.3.2.2(1)", $"{100 * rho:0.00}%", $"{100 * r.RhoMinColumn:0}% – {100 * r.RhoMaxColumn:0}%",
            rho >= r.RhoMinColumn - 1e-6 && rho <= r.RhoMaxColumn + 1e-6,
            rho < r.RhoMinColumn ? govern : "rrit seksionin e kolonës"));
        // 2a. forca aksiale e normalizuar (MIDAS NEd)
        if (st.Col.Req is { NEd: > 0 } nq)
        {
            double nud = Confinement.Nu(nq.NEd, ac, r), numax = Eurocode.NuMax(r.Class);
            ec.Lines.Add(new($"νd = NEd/(Ac·fcd) (NEd = {nq.NEd:0} kN)", r.Class == Ductility.DCH ? "EC8 5.5.3.2.1(3)P" : "EC8 5.4.3.2.1(3)P",
                $"{nud:0.00}", $"≤ {numax:0.00}", nud <= numax + 1e-3, "rrit seksionin e kolonës ose klasën e betonit"));
        }

        // 3. shufra për faqe / në çdo qoshe / numri në rreth
        if (bars.Count >= 4 && sec.IsRect)
        {
            double umin = bars.Min(b => b.At.X), umax = bars.Max(b => b.At.X), vmin = bars.Min(b => b.At.Y), vmax = bars.Max(b => b.At.Y);
            double tol = dMax / 2 + 5;
            int[] faces =
            {
                bars.Count(b => Math.Abs(b.At.Y - vmin) <= tol), bars.Count(b => Math.Abs(b.At.Y - vmax) <= tol),
                bars.Count(b => Math.Abs(b.At.X - umin) <= tol), bars.Count(b => Math.Abs(b.At.X - umax) <= tol),
            };
            ec.Lines.Add(new("Shufra në çdo faqe", "EC8 5.4.3.2.2(2)P", faces.Min().ToString(), $"≥ {r.MinBarsPerFace}",
                faces.Min() >= r.MinBarsPerFace, "shto një shufër në mes të faqes"));
        }
        else if (sec.Kind is ShapeKind.Circle or ShapeKind.Oval)
            ec.Lines.Add(new("Numri i shufrave (prerje rrethore)", "EC2 9.5.2(4): ≥ 4; praktika ≥ 6", bars.Count.ToString(), "≥ 6",
                bars.Count >= 6, "shto shufra rreth e qark"));
        else if (bars.Count > 0)
        {
            // EC2 9.5.2(4): një shufër në çdo qoshe të poligonit (edhe në qoshet e brendshme të L/T)
            double ain = cover + dst0(st, r) + dMax / 2;
            // kolona e zbrazët: edhe qoshet e unazës rreth vrimës
            var line = sec.Inset(ain).Concat(sec.HoleOffset(ain).SelectMany(h => h)).ToList();
            int miss = line.Count(v => bars.All(b => (b.At - v).Len > dMax + 10));
            ec.Lines.Add(new("Shufër në çdo qoshe", "EC2 9.5.2(4)", miss == 0 ? $"{line.Count} qoshe" : $"{miss} qoshe pa shufër", "0 pa shufër",
                miss == 0, "vendos një shufër në çdo qoshe të prerjes"));
        }
        if (bars.Count >= 4)
        {
            // 4. hapësira e lirë
            double clear = double.MaxValue;
            for (int a = 0; a < bars.Count; a++)
                for (int b = a + 1; b < bars.Count; b++)
                    clear = Math.Min(clear, (bars[a].At - bars[b].At).Len - (bars[a].Dia + bars[b].Dia) / 2);
            double clearMin = Math.Max(dMax, r.MinClearSpacing);
            ec.Lines.Add(new("Hapësira e lirë ndërmjet shufrave", "EC2 8.2", $"{clear:0} mm", $"≥ {clearMin:0} mm", clear >= clearMin - 1,
                "pakëso numrin e shufrave ose përdor Ø më të madh"));
        }

        // 5. mbajtja e shufrave nga stafat (qoshe stafe, kryqëzim stafash ose përgjatë harkut)
        var hoops = HoopsAt(s, st, zc);
        int dst = dst0(st, r);
        if (hoops.Count > 0 && bars.Count > 0)
        {
            var hs = hoops.Select(h => Restraint.FromPolyline(h)).ToList();
            var held = bars.Select(b => Restraint.IsHeld(b.At, b.Dia, hs, dst)).ToList();
            // radha sipas perimetrit të prerjes (edhe për L/T, ku këndi rreth qendrës nuk jep radhën)
            var restrained = bars.Where((b, k) => held[k]).Select(b => b.At).OrderBy(q => sec.PerimeterParam(q)).ToList();
            // kolona e zbrazët: largësitë brenda çdo unaze (e jashtme sipas perimetrit, e brendshme sipas vrimës)
            double gap = Restraint.Gaps(sec, restrained).Select(g => g.Len).DefaultIfEmpty(0).Max();
            double lim = Eurocode.MaxRestrainedDistance(r.Class);
            if (sec.Steel is not null)
                // çelik–beton: lidhëset s'kalojnë nëpër profil; rregulli 200/150 mm i EC8 5.4.3.2.2 s'zbatohet drejtpërdrejt
                ec.Lines.Add(new("Largësia e shufrave të mbajtura (informative)", "EN 1998-1 7.6 (shiko projektuesin)",
                    $"{gap:0} mm", "—", true, ""));
            else
                ec.Lines.Add(new("Largësia e shufrave të mbajtura nga stafat", r.Class == Ductility.DCH ? "EC8 5.5.3.2.2(12)" : "EC8 5.4.3.2.2(11)",
                    $"{gap:0} mm", $"≤ {lim:0} mm", gap <= lim + 5, sec.Hollow ? "shto stafa C përmes murit" : "shto stafë të brendshme rreth shufrave të mesit"));
            double far = 0;
            foreach (var b in bars.Where((b, k) => !held[k]))
                far = Math.Max(far, restrained.Count > 0 ? restrained.Min(q => (q - b.At).Len) : double.MaxValue);
            ec.Lines.Add(new("Shufrat e lira ≤ 150 mm nga një shufër e mbajtur", "EC2 9.5.3(6)", far > 1e6 ? "asnjë e mbajtur" : far > 0 ? $"{far:0} mm" : "të gjitha të mbajtura",
                "≤ 150 mm", far <= 150 + 5, "shto stafë të brendshme"));
        }

        // 5a. çelik–beton (EN 1994-1-1)
        if (sec.Steel is { } stl) CompositeLines(ec, st, sec, stl, asProv, cover, r, bars.Select(b => (b.At, b.Dia)).ToList());

        // 6. stafat
        if (st.Stirrups.Count == 0)
            ec.Lines.Add(new("Stafat", "EC2 9.5.3", "mungojnë", "stafa të mbyllura", false, "vendos stafa të mbyllura"));
        else
            StirrupLines(ec, s, i, st, r, dMin, dMax, dst, cover, bars.Select(b => (b.At, b.Dia)).ToList(),
                         st.JointDepth > 0 && Capacity.Sides(p, s, st).Count > 0);
            CapacityLines(p, ec, s, i, r, bars.Select(b => (b.At, b.Dia)).ToList(), dst, dMax, cover);
            JointLines(p, ec, s, i, r, dst, dMin, dMax, cover);

        // 7. mbivendosja me katin sipër: çdo shufër që fillon mbi soletë ka shoqe (shufër poshtë e kthyer ose ankera)
        if (i < s.Storeys.Count - 1)
        {
            var up = s.Storeys[i + 1]; var rl = r.Of(new[] { st.Col, up.Col });      // mbivendosja: betoni më i dobët i dy kateve
            if (up.Long.Count > 0)
            {
                double zs = up.Z0 + 10;
                var at = Columns.BarsAt(s, st, zs, laps: true).Concat(Columns.BarsAt(s, up, zs, laps: true)).ToList();
                var fresh = at.Where(b => b.Set.Curve.Min(q => q.Z) >= up.Z0 - 1).ToList();      // fillojnë te soleta
                var old = at.Where(b => b.Set.Curve.Min(q => q.Z) < up.Z0 - 1).ToList();         // vijnë nga poshtë
                double dl = Math.Max(dMax, up.Long.Select(x => x.Dia).DefaultIfEmpty(dMax).Max());
                double need = rl.Lap(dl);
                if (fresh.Count == 0)
                    ec.Lines.Add(new($"Mbivendosja mbi {st.TopName}", $"EC2 8.7.3 (α6={r.LapAlpha6:0.0})", "e vazhdueshme", $"≥ {need:0} mm ({need / dl:0}Ø)", true));
                else
                {
                    double ov = double.MaxValue, worst = double.MaxValue; int alone = 0;
                    foreach (var b in fresh)
                    {
                        var mate = old.Where(o => (o.At - b.At).Len <= (o.Dia + b.Dia) / 2 + 30).OrderBy(o => (o.At - b.At).Len).FirstOrDefault();
                        if (mate.Set is null) { alone++; continue; }
                        double o1 = Math.Min(mate.Set.Curve.Max(q => q.Z), b.Set.Curve.Max(q => q.Z)) - up.Z0;
                        double n1 = rl.Lap(Math.Max(mate.Dia, b.Dia));
                        if (o1 - n1 < worst) { worst = o1 - n1; ov = o1; need = n1; dl = Math.Max(mate.Dia, b.Dia); }
                    }
                    if (alone > 0)
                        ec.Lines.Add(new($"Mbivendosja mbi {st.TopName}", "EC2 8.7.2 / 9.5.3", $"{alone} shufra pa shoqe poshtë", "çdo shufër me mbivendosje",
                            false, "vendos ankera (l0 poshtë + l0 sipër) ose kthe shufrat e katit poshtë"));
                    else
                        ec.Lines.Add(new($"Mbivendosja mbi {st.TopName}", $"EC2 8.7.3 (α6={r.LapAlpha6:0.0})", $"{ov:0} mm",
                            $"≥ {need:0} mm ({need / dl:0}Ø)", ov >= need - 10, $"zgjat mbivendosjen në {need:0} mm"));
                }
                CrankLine(ec, s, st, r, hoops, dst);
            }
        }
        // ankerat e këtij kati (reduktim/ndryshim forme): ankorimi poshtë soletës
        var starters = st.Long.Where(x => x.Curve.Min(q => q.Z) < st.Z0 - 1 && i > 0).ToList();
        if (starters.Count > 0)
        {
            double anc = starters.Min(x => LengthBelow(x.Curve, st.Z0));
            double kt = Capacity.TensionAnchorage(st.Col.Req), need = Num.Up(kt * Columns.InJoint(r, s.Storeys[i - 1]).Anchorage(starters.Max(x => x.Dia)), 10);
            ec.Lines.Add(new("Ankorimi i ankerave poshtë soletës" + (kt > 1 ? " (tërheqje: +50%)" : ""), kt > 1 ? "EC2 8.4.4, EC8 5.6.2.1(2)" : "EC2 8.4.4", $"{anc:0} mm", $"≥ {need:0} mm", anc >= need - 10,
                $"zgjat ankerat poshtë (lbd = {need:0} mm)"));
        }
        // 8. ankorimi në themel / në majë
        if (i == 0)
        {
            // vetëm shufrat që fillojnë në themel (copat e zhvendosura të katit fillojnë më lart)
            var inFound = st.Long.Where(x => x.Curve.Min(q => q.Z) < s.FoundTop + 1).DefaultIfEmpty(st.Long.FirstOrDefault()).Where(x => x is not null).ToList();
            double anc = inFound.Count > 0 ? inFound.Min(x => LengthBelow(x!.Curve, s.FoundTop)) : 0;
            double kt = Capacity.TensionAnchorage(st.Col.Req), need = Num.Up(kt * Columns.InBase(r, s, st).Anchorage(dMax), 10); string ten = kt > 1 ? " (tërheqje: +50%)" : "", tref = kt > 1 ? ", EC8 5.6.2.1(2)" : "";
            if (s.OnTransferBeam && s.Foundation is { } tb)
            {
                ec.Lines.Add(new($"Ankorimi në traun transferues {tb.B / 10:0}x{tb.H / 10:0}{ten}", "EC2 8.4.4, EC2 9.2.5" + tref, $"{anc:0} mm", $"≥ {need:0} mm",
                    anc >= need - 10, $"zgjat këmbën në tra ose rrit lartësinë e traut (lbd = {need:0} mm)"));
                // EC8 4.2.3.3: kolona që s'vazhdon deri në themel = parregullsi në lartësi; trau dhe kolonat mbështetëse
                // marrin forcat e kolonës (NEd) me kapacitet; këtu vetëm kontrollohet që trau të jetë më i gjerë se kolona
                double bw = st.Sec.MinDim;
                ec.Lines.Add(new("Kolonë mbi tra transferues: parregullsi në lartësi – trau dhe mbështetjet me kapacitet",
                    "EC8 4.2.3.3, EC8 4.4.2.3", $"bw = {tb.B:0} mm", $"≥ {bw:0} mm (kolona)", tb.B >= bw - 1,
                    "zgjero traun transferues sa kolona ose përdor varëse"));
            }
            else
            {
                // mbi murin e bazamentit: shufrat jashtë trashësisë së murit nuk kanë ku të zbresin
                if (s.WallBelow is { } wb)
                {
                    var n = (wb.P2.XY - wb.P1.XY).Unit.Perp; var all = Columns.BarsAt(s, st, st.Z0 + 10, laps: true); const double cov = 25;
                    int off = all.Count(b => Math.Abs((s.Global(b.At.X, b.At.Y, st.Z0).XY - wb.P1.XY).Dot(n)) + b.Dia / 2.0 > wb.B / 2 - cov + 1);
                    ec.Lines.Add(new($"Kolona nis mbi murin {(wb.Mark.Length > 0 ? wb.Mark + " " : "")}t = {Num.Cm(wb.B)} cm, jo nga themeli", "EC8 4.2.3.3(2), EC2 8.4.1",
                        off > 0 ? $"{off} nga {all.Count} shufra bien jashtë murit" : "shufrat zbresin në mur", "kolona vazhdon deri te themeli", off == 0, "zgjate kolonën poshtë deri te themeli: shufrat nuk ankorohen në mur dhe soleta nuk mjafton"));
                }
                // hekuri nga Revit-i: shufrat e katit nisin te maja e themelit dhe mbivendosen me fitilat e modeluara te themeli
                var dowel = st.Long.Where(x => x.Curve.Min(q => q.Z) < s.FoundTop - 50).ToList();
                var flat = st.Long.Where(x => { double z = x.Curve.Min(q => q.Z); return z >= s.FoundTop - 50 && z < s.FoundTop + 1; }).ToList();
                if (flat.Count > 0)
                {
                    var at = Columns.BarsAt(s, st, s.FoundTop + 10, laps: true); var old = at.Where(b => dowel.Contains(b.Set)).ToList(); var fresh = at.Where(b => flat.Contains(b.Set)).ToList();
                    int alone = 0; double ov = double.MaxValue, l0 = r.Lap(dMax);
                    foreach (var b in fresh)
                    {
                        var mate = old.Where(o => (o.At - b.At).Len <= (o.Dia + b.Dia) / 2 + 30).OrderBy(o => (o.At - b.At).Len).FirstOrDefault();
                        if (mate.Set is null) alone++; else ov = Math.Min(ov, Math.Min(mate.Set.Curve.Max(q => q.Z), b.Set.Curve.Max(q => q.Z)) - s.FoundTop);
                    }
                    if (alone > 0)
                        ec.Lines.Add(new("Fitilat te themeli", "EC2 8.7.2, 9.8", dowel.Count == 0 ? $"mungojnë: {alone} shufra nisin te kuota e themelit" : $"{alone} shufra pa fitil", "çdo shufër me fitil", false,
                            $"vendos fitila L te themeli: {need / 10:0} cm poshtë kuotës dhe {l0 / 10:0} cm sipër saj (në Revit nuk janë modeluar ose janë larg shufrave)"));
                    else
                        ec.Lines.Add(new("Fitilat: mbivendosja mbi themel", $"EC2 8.7.3 (α6={r.LapAlpha6:0.0})", $"{ov:0} mm", $"≥ {l0:0} mm", ov >= l0 - 10, $"zgjat fitilat sipër në {l0:0} mm"));
                }
                if (dowel.Count > 0) anc = dowel.Min(x => LengthBelow(x.Curve, s.FoundTop));
                if (dowel.Count > 0 || flat.Count == 0)
                    ec.Lines.Add(new("Ankorimi në themel" + ten, "EC2 8.4.4" + tref, $"{anc:0} mm", $"≥ {need:0} mm", anc >= need - 10, $"zgjat këmbën në themel (lbd = {need:0} mm)"));
            }
        }
        // shufrat që mbarojnë në nyjen lart (kati i fundit, ose ndalim te reduktimi > 75 mm)
        var ending = s.Storeys.SelectMany(t => t.Long).Distinct()
                      .Where(x => { double top = x.Curve.Max(q => q.Z); return top <= st.Z1 + 1 && top > st.Z1 - st.JointDepth; })
                      .Where(x => x.Origin.Length > 0 || !Columns.LappedAtTop(s, x)).ToList();
        // maja e lirë (asgjë nuk e takon kolonën lart) nuk ka nyje: momenti aty është zero dhe shufrat vetëm mbyllen
        if (ending.Count > 0 && !(st.Free && i == s.Storeys.Count - 1))
        {
            double anc = ending.Min(x => LengthAbove(x.Curve, st.Z1 - st.JointDepth));
            double kt = Capacity.TensionAnchorage(st.Col.Req), need = Num.Up(kt * Columns.InJoint(r, st).Anchorage(dMax), 10);
            ec.Lines.Add(new((i == s.Storeys.Count - 1 ? "Ankorimi në majë (nyja e fundit)" : $"Ankorimi në nyje i shufrave që ndalojnë ({st.TopName})") + (kt > 1 ? " (tërheqje: +50%)" : ""),
                kt > 1 ? "EC2 8.4.4, EC8 5.6.2.1(2)" : "EC2 8.4.4 / EC8 5.6.2.2", $"{anc:0} mm", $"≥ {need:0} mm", anc >= need - 10,
                $"zgjat kthimin në majë (lbd = {need:0} mm)"));
        }
        // kapiteli / pllaka: armimi i kapitelit, shpimi (EC2 6.4.2) dhe roli sizmik (EC8 5.1.1)
        if (st.Capital is { } cap) CapitalLines(ec, st, cap, p.Info, r);
        foreach (var cb in st.Col.Corbels) CorbelLines(ec, s, st, cb, cover, r, dst, dMax);
        // 9. gjatësia e shufrave
        double lmax = st.Long.Select(x => x.BarLength).DefaultIfEmpty(0).Max();
        ec.Lines.Add(new("Gjatësia e shufrës", "shufra në treg 12 m", $"{lmax / 1000:0.00} m", $"≤ {r.StockLength / 1000:0} m",
            lmax <= r.StockLength + 1, "ndaje shufrën me mbivendosje"));
        // 10. prerja (MIDAS Asw/s)
        if (st.Col.Req is { AsShear: > 0 } q && st.Stirrups.Count > 0)
        {
            double sMin = st.Stirrups.Min(x => SpacingOf(x)) / st.CosTheta;
            double legs = Math.Min(Legs(hoops, true), Legs(hoops, false));
            double asw = legs * Urim.Area(dst) / Math.Max(sMin, 1) * 1000;
            ec.Lines.Add(new("Asw/s (MIDAS)", "MIDAS / EC2 6.2.3", $"{asw:0} mm²/m", $"≥ {q.AsShear:0} mm²/m", asw >= q.AsShear - 1,
                "ul hapin e stafave ose rrit Ø"));
        }
        return ec;
    }

    static void CapitalLines(ElementCheck ec, Storey st, Capital cap, ProjectInfo info, Urim r)
    {
        if (cap.HasHead)
        {
            var bars = st.Other.Where(x => x.Partition == ColumnDetailer.CapitalPartition && x.Role != BarRole.Stirrup).ToList();
            var hoops = st.Other.Where(x => x.Partition == ColumnDetailer.CapitalPartition && x.Role == BarRole.Stirrup).ToList();
            ec.Lines.Add(new("Armimi i kapitelit", "praktika / EC2 9.4", bars.Count > 0 ? $"{bars.Count}Ø{Num.F(bars.Max(x => x.Dia))} + {hoops.Count} stafa" : "mungon",
                "shufra të pjerrëta + stafa", bars.Count > 0 && hoops.Count > 0, "vendos shufra të pjerrëta Ø12/20 dhe stafa çdo 15 cm"));
        }
        // EC2 6.4.2(8)–(11): perimetri i kontrollit (informacion; vRd,c llogaritet te soleta K-S)
        double dEff = Math.Max(st.SlabDepth + (cap.HasDrop ? cap.DropT : 0) - info.CoverSlab - 12, 50);
        string where; double u1;
        if (cap.HasHead)
        {
            double lh = (cap.B - st.Sec.MaxDim) / 2;
            bool small = lh < 2 * cap.Depth;
            where = small ? $"lH = {Num.Cm(lh)} < 2hH: 2d nga skaji i kapitelit" : $"lH = {Num.Cm(lh)} ≥ 2hH: brenda kapitelit dhe në soletë";
            u1 = cap.Round ? Math.PI * (cap.B + 4 * dEff) : 2 * (cap.B + (cap.H > 0 ? cap.H : cap.B)) + 4 * Math.PI * dEff;
        }
        else
        {
            where = "2d nga faqja e kolonës";
            u1 = st.Sec.Perimeter + 4 * Math.PI * dEff;
        }
        ec.Lines.Add(new("Shpimi: perimetri i kontrollit u1", "EC2 6.4.2", $"u1 = {u1 / 1000:0.00} m ({where})", "kontrollohet te soleta", true));
        ec.Lines.Add(new("Soletë pa trarë", "EC8 5.1.1(2), 4.2.2", "element sizmik dytësor", "mban ngarkesat vertikale nën zhvendosjet e tërmetit", true));
    }

    /// <summary>
    /// Konsola (EC2 6.5, Aneksi J.3): gjeometria, pjerrësia e shtyllës, lidhja kryesore, nyjet CCT/CCC, lidhëset
    /// (k1/k2) dhe ankorimi në kolonë e në konsol. Llogaritja te <see cref="CorbelDesign"/>.
    /// </summary>
    /// <summary>
    /// Analiza e kolonës nga forcat e MIDAS-it: shfrytëzimi biaksial me shufrat e vendosura (kombinimi qeverisës), hollësia dhe
    /// nëse seksioni mjafton (me propozimin e seksionit kur jo).
    /// </summary>
    static void AnalysisLines(ElementCheck ec, ColumnStack s, Storey st, ColumnAnalysisResult an, List<(P2 At, double Dia)> bars, double cover, Urim r)
    {
        if (ColumnAnalysis.Utilization(st, r, cover, bars) is { } u)
        {
            var g = u.P;
            string at = g is null ? "" : $": {g.Combo}, {(g.End == "I" ? "poshtë" : "lart")}, N = {g.N:0} kN, MEd,b = {g.Mb:0.#} kNm, MEd,h = {g.Mh:0.#} kNm";
            ec.Lines.Add(new("Përkulja biaksiale MEd/MRd" + at, "EC2 5.8.9, 6.1", $"{100 * u.U:0}%", "≤ 100%", u.U <= 1 + 1e-3,
                an.Fits ? "shto hekur (As,nev më lart)" : "rrite seksionin")); ec.Bars(Math.Min(u.U, 9.99), "N + M");
        }
        // seksioni: νd ndaj kufirit dhe hekuri i nevojshëm ndaj ρmax·Ac (2 = nuk mban as me dyfishin e tij)
        ec.Uses(an.Nu / an.NuMax, "νd"); if (an.AsMax > 0) ec.Uses(Math.Min(an.AsStrength / an.AsMax, 2), "N + M");
        string sl = an.SlenderB || an.SlenderH ? " – e hollë: me momentet e rendit të dytë (kurbatura nominale)" : "";
        ec.Lines.Add(new($"Hollësia λ = l0/i, l0 = {an.L0 / 1000:0.00} m{(st.Free ? " (maja e lirë: konsol, l0 = 2·l)" : "")}{sl}", "EC2 5.8.3",
            $"λb = {an.LambdaB:0}, λh = {an.LambdaH:0}", $"λlim = {Math.Min(an.LimB, 999):0} / {Math.Min(an.LimH, 999):0}", true, ""));
        if (!an.Fits)
            ec.Lines.Add(new("Seksioni mjafton për forcat", "EC2 9.5.2(3), EC8 5.4.3.2.1(3)P", an.Why, $"ρ ≤ {100 * r.RhoMaxColumn:0}%, νd ≤ {an.NuMax:0.00}", false,
                an.Suggest.Length > 0 ? $"rrite seksionin, p.sh. {an.Suggest} (forcat janë me ngurtësinë e vjetër: rinis analizën në MIDAS)" : "rrite seksionin"));
        else if (st.Col.SrcB > 0)
            ec.Lines.Add(new($"Seksioni u ndryshua në plugin ({Num.Cm(st.Col.SrcB)}×{Num.Cm(st.Col.SrcH)} → {Num.Cm(st.Col.B)}×{Num.Cm(st.Col.H)})", "MIDAS",
                "forcat nga modeli i vjetër", "rinis analizën", true, "përditëso seksionin në Revit/MIDAS dhe rinis analizën"));
    }

    static void CorbelLines(ElementCheck ec, ColumnStack s, Storey st, Corbel c, double cover, Urim r, int dst, double dbL)
    {
        string tag = ColumnDetailer.CorbelTag(st, c);
        string nm = $"Konsola {c.Face.Trim()} ({Num.Level(c.Top)})";
        var sets = st.Other.Where(x => x.Partition == ColumnDetailer.CorbelPartition && x.Comment.EndsWith(tag)).ToList();
        // lidhja kryesore: laqet (dy krahë) ose, nga Revit-i, shufra të veçuara (një krah)
        var ties = sets.Where(x => x.Role != BarRole.Stirrup).ToList();
        if (ties.Count == 0 || c.Depth <= 0 || c.Length <= 0)
        {
            ec.Lines.Add(new($"{nm}: armimi", "EC2 J.3", "mungon", "lidhje me laqe + lidhëse", false,
                "jep përmasat dhe FEd të konsolës (ose armoje në Revit)"));
            return;
        }
        var links = sets.Where(x => x.Role == BarRole.Stirrup).ToList();
        int dia = (int)ties.Max(x => x.Dia), dl = links.Count > 0 ? (int)links.Max(x => x.Dia) : r.StirrupDia;
        var d = CorbelDesign.Design(c, st.Sec, cover, r, dia, dl, dst, dbL);
        int legs = ties.Sum(x => (x.Shape == "lak" ? 2 : 1) * x.Count);
        double asProv = legs * Urim.Area(dia);
        string hNote = c.HEdDefault ? ", HEd = 0.2·FEd praktikë" : "";

        ec.Lines.Add(new($"{nm}: konsolë e shkurtër ac ≤ z0", "EC2 J.3(1)", $"ac = {d.Ac:0} mm, z0 = {d.Z0:0} mm", "ac ≤ z0",
            d.Ac <= d.Z0 + 1e-6, "ac > z0: trajtoje si tra konsol (EC2 6.1, 6.2) ose rrit hc"));
        ec.Lines.Add(new($"{nm}: pjerrësia e shtyllës tanθ = z0/ac", "EC2 J.3(1)",
            $"{Num.F(d.TanTheta, "0.00")}{(d.TanTheta > 2.5 ? $" → ac,ef = z0/2.5 = {d.AcEff:0} mm" : "")}", "1.0 ≤ tanθ ≤ 2.5",
            d.TanTheta >= 1 - 1e-9, "rrit lartësinë hc ose afro ngarkesën te kolona"));
        ec.Lines.Add(new($"{nm}: lidhja kryesore As ≥ Ftd/fyd, Ftd = FEd·ac/z0 + HEd(1 + aH/z0)", "EC2 6.5.3, J.3 (fig. J.5)",
            $"{asProv:0} mm² ({legs}Ø{dia}{(ties.All(x => x.Shape == "lak") ? $" në {ties.Sum(x => x.Count)} laqe" : "")})", $"≥ {d.AsReq:0} mm² (Ftd = {d.Ftd:0} kN{hNote})",
            asProv >= d.AsReq - 1, $"shto laqe ose rrit Ø (As ≥ {d.AsReq:0} mm²)"));
        ec.Lines.Add(new($"{nm}: nyja nën pllakë (CCT) σ = FEd/(a·b)", "EC2 6.5.4(4)b",
            $"{Num.F(d.SigmaPlate, "0.0")} MPa ({Num.Cm(d.PlateA)}x{Num.Cm(d.PlateB)} cm)", $"≤ k2·ν'·fcd = {Num.F(d.SigmaPlateRd, "0.0")} MPa",
            d.SigmaPlate <= d.SigmaPlateRd + 1e-6, "zmadho pllakën e mbështetjes"));
        ec.Lines.Add(new($"{nm}: nyja e poshtme te faqja e kolonës (CCC)", "EC2 6.5.4(4)a",
            $"{Num.F(d.SigmaNode, "0.0")} MPa (x = {d.X:0} mm)", $"≤ ν'·fcd = {Num.F(d.SigmaNodeRd, "0.0")} MPa",
            d.SigmaNode <= d.SigmaNodeRd + 1e-6, "rrit hc ose gjerësinë bc"));

        // lidhëset: horizontale (plani i gjerë) ose vertikale (plani një vijë)
        bool Vertical(RebarSet x) { var b = Box.Empty; foreach (var q in x.Curve) { var l = s.Local(q); b.Add(new P2(l.X, l.Y)); } return Math.Min(b.W, b.H) < 1; }
        double hor = links.Where(x => !Vertical(x)).Sum(x => x.Count * 2 * Urim.Area(x.Dia));
        double ver = links.Where(Vertical).Sum(x => x.Count * 2 * Urim.Area(x.Dia));
        if (d.Horizontal)
        {
            double need = CorbelDesign.K1 * asProv;
            ec.Lines.Add(new($"{nm}: lidhëse horizontale të mbyllura ΣAs,lnk ≥ k1·As,main (ac ≤ 0.5hc, k1 = {Num.F(CorbelDesign.K1)})", "EC2 J.3(2)",
                $"{hor:0} mm²", $"≥ {need:0} mm²", hor >= need - 1, "shto lidhëse horizontale brenda 2/3·d"));
        }
        else if (d.NeedVertical)
        {
            double need = CorbelDesign.K2 * d.FEd * 1000 / d.Fyd;
            ec.Lines.Add(new($"{nm}: lidhëse vertikale të mbyllura ΣAs,lnk ≥ k2·FEd/fyd (ac > 0.5hc, FEd > VRd,c = {d.VRdc:0} kN, k2 = {Num.F(CorbelDesign.K2)})",
                "EC2 J.3(3), 6.2.2", $"{ver:0} mm²", $"≥ {need:0} mm²", ver >= need - 1, "shto lidhëse vertikale përgjatë daljes"));
        }
        else
            ec.Lines.Add(new($"{nm}: lidhëse vertikale (ac > 0.5hc)", "EC2 J.3(3), 6.2.2(1)", $"FEd = {d.FEd:0} kN",
                $"≤ VRd,c = {d.VRdc:0} kN – s'kërkohen", true));

        // ankorimi në kolonë: nga shufrat vertikale të faqes së afërt deri te skaji (EC2 J.3(4))
        var fr = CorbelDesign.FrameOf(st.Sec, c);
        double uNear = fr.Face - (cover + dst + dbL / 2);
        double prov = double.MaxValue, tipU = double.MinValue;
        bool bent = false;
        foreach (var t in ties)
        {
            var loc = t.Curve.Select(q => s.Local(q)).ToList();
            double U(P3 q) => new P2(q.X, q.Y).Dot(fr.N);
            bent |= loc.Zip(loc.Skip(1)).Any(z => Math.Abs(z.First.Z - z.Second.Z) > 1);
            tipU = Math.Max(tipU, loc.Max(U));
            double acc = 0;
            for (int k = 1; k < loc.Count; k++)
            {
                var a = loc[k - 1]; var b = loc[k];
                double ua = U(a), ub = U(b), len = (b - a).Len;
                if (ub < uNear - 1e-6) { acc += len; continue; }
                acc += ua >= uNear ? 0 : len * (uNear - ua) / Math.Max(ub - ua, 1e-9);
                break;
            }
            prov = Math.Min(prov, acc);
        }
        double lneed = bent ? d.LbdBent : d.LbdStraight;
        ec.Lines.Add(new($"{nm}: ankorimi i lidhjes në kolonë (nga shufrat e faqes së afërt)", "EC2 J.3(4), 8.4.4",
            $"{prov:0} mm{(bent ? " me kthim poshtë" : " drejt")}", $"≥ {lneed:0} mm", prov >= lneed - 10,
            "zgjat krahët deri te faqja e largët dhe ktheji poshtë"));
        // ankorimi në konsol: pllaka mbi pjesën e drejtë të lakut (para kthesës me mandrinë 4Ø/7Ø)
        double plateOut = d.Ac + d.PlateA / 2;
        double straight = tipU - fr.Face - (Eurocode.Mandrel(dia) / 2 + dia / 2.0);
        ec.Lines.Add(new($"{nm}: laku fillon jashtë pllakës (ankorimi në konsol)", "EC2 J.3(4), 8.3",
            $"pllaka deri {plateOut:0} mm nga faqja", $"≤ {straight:0} mm", plateOut <= straight + 1,
            "zgjat konsolën ose afro pllakën te kolona"));
        ec.Lines.Add(new($"{nm}: lartësia në skaj ho ≥ hc/2", "praktikë", $"{d.Ho:0} mm", $"≥ {d.Hc / 2:0} mm", d.Ho >= d.Hc / 2 - 1,
            "trasho skajin e konsolës"));
    }

    static int dst0(Storey st, Urim r) => st.Stirrups.Count > 0 ? (int)st.Stirrups.Max(x => x.Dia) : r.StirrupDia;

    /// <summary>
    /// EC2 9.5.3(5) / ACI 318 10.7.6.4: kthesa me pjerrësi &gt; 1:12 nën soletë → stafat ±150 mm rreth kthesës së poshtme
    /// mbajnë 1.5 × komponentin horizontal të forcës së shufrave. Kthesa brenda nyjes mbahet nga soleta/trau.
    /// </summary>
    static void CrankLine(ElementCheck ec, ColumnStack s, Storey st, Urim r, List<List<P2>> hoops, int dst)
    {
        var bends = new List<(P2 Crank, double Dia, int Count, double Z)>();
        foreach (var x in st.Long)
        {
            var c = x.Curve;
            for (int k = 1; k + 1 < c.Count; k++)
            {
                var a = c[k]; var b = c[k + 1];
                // sipas boshtit të kolonës: shufra e drejtë e një kolone të pjerrët nuk është kthesë
                var la = s.Local(a); var lb = s.Local(b);
                double dz = b.Z - a.Z, dh = new P2(lb.X - la.X, lb.Y - la.Y).Len;
                if (dz <= 1 || dh < 1 || dh / dz <= 1.0 / 12) continue;
                bends.Add((new P2(lb.X - la.X, lb.Y - la.Y), x.Dia, x.Count, a.Z));
                break;
            }
        }
        if (bends.Count == 0) return;
        double zb = bends.Min(b => b.Z);
        double soffit = st.Z1 - st.JointDepth;
        if (zb >= soffit - 1)
        {
            ec.Lines.Add(new("Kthesa e shufrave (forca tërthore)", "EC2 9.5.3(5)", "brenda nyjes", "e mban soleta/trau", true));
            return;
        }
        // pjerrësia reale e çdo kthese → forca me hapin e saj
        double fu = 0, fv = 0;
        {
            double up = 0, un = 0, vp = 0, vn = 0;
            foreach (var b in bends)
            {
                double f = b.Count * Urim.Area(b.Dia) * r.Fyd;
                // pjerrësia nga gjeometria: zhvendosja / lartësia e pjesës së pjerrët
                double rise = r.CrankSlope * b.Crank.Len;
                double cu = b.Crank.X / Math.Max(rise, 1), cv = b.Crank.Y / Math.Max(rise, 1);
                if (cu > 0) up += f * cu; else un -= f * cu;
                if (cv > 0) vp += f * cv; else vn -= f * cv;
            }
            fu = 1.5 * Math.Max(up, un); fv = 1.5 * Math.Max(vp, vn);
        }
        var zs = st.Stirrups.SelectMany(x => Enumerable.Range(0, Math.Max(x.Count, 1)).Select(k => x.Curve.Min(q => q.Z) + x.Offset(k).Z)).ToList();
        int layers = zs.Select(z => Math.Round(z)).Distinct().Count(z => Math.Abs(z - zb) <= 150);
        var hs = hoops.Select(h => Restraint.FromPolyline(h)).ToList();
        double ru = layers * ColumnDesign.Legs(hs, new P2(1, 0), st.Sec) * Urim.Area(dst) * r.Fyd;
        double rv = layers * ColumnDesign.Legs(hs, new P2(0, 1), st.Sec) * Urim.Area(dst) * r.Fyd;
        double ratio = Math.Max(fu / Math.Max(ru, 1), fv / Math.Max(rv, 1));
        ec.Lines.Add(new("Kthesa e shufrave (forca tërthore, ±150 mm)", "EC2 9.5.3(5) / ACI 318 10.7.6.4",
            $"{Math.Max(fu, fv) / 1000:0} kN / {(fu / Math.Max(ru, 1) >= fv / Math.Max(rv, 1) ? ru : rv) / 1000:0} kN", "F ≤ R", ratio <= 1.0 + 1e-6,
            "dendëso stafat rreth kthesës ose shto stafë të brendshme"));
    }

    /// <summary>MRc i katit j (prerja e prerjes tipike) për drejtimin lokal d.</summary>
    static double ColumnMRc(ColumnStack s, int j, P2 d, Urim r, IReadOnlyList<(P2 At, double Dia)>? bars = null)
    {
        var st = s.Storeys[j];
        bars ??= Columns.BarsAt(s, st, Columns.CutZ(st, r)).Select(b => (b.At, b.Dia)).ToList();
        return bars.Count == 0 ? 0 : Capacity.MRcMin(st.Sec, bars, st.Col.Req, d, r.Of(st.Col));
    }

    /// <summary>
    /// Projektimi me kapacitet: ΣMRc ≥ 1.3·ΣMRb në nyjen sipër (EC8 4.4.2.3(4); jo në katin e fundit, 4.4.2.3(6))
    /// dhe prerja VEd = γRd·ΣMRc·min(1, ΣMRb/ΣMRc)/lcl kundrejt VRd (EC8 5.4.2.3 / 5.5.2.2, EC2 6.2.3).
    /// </summary>
    static void CapacityLines(VkProject p, ElementCheck ec, ColumnStack s, int i, Urim r,
                              IReadOnlyList<(P2 At, double Dia)> bars, int dst, double dMax, double cover)
    {
        var st = s.Storeys[i];
        if (bars.Count == 0 || st.Stirrups.Count == 0) return;
        int n = s.Storeys.Count;
        var topBeams = Capacity.JointBeams(p, s, st, r);
        var botBeams = i > 0 ? Capacity.JointBeams(p, s, s.Storeys[i - 1], r) : null;
        var midBeams = Capacity.MidJoints(p, st, r);
        var dirs = Capacity.Dirs(s, midBeams.Select(m => m.Beams).Concat(new[] { topBeams, botBeams }).ToArray());
        // 1. kolonë e fortë – tra i dobët
        if (r.StrongColumn && i < n - 1)
        {
            if (topBeams is null)
                ec.Lines.Add(new($"Kolonë e fortë – tra i dobët (nyja {st.TopName})", "EC8 4.4.2.3(4)", "trarët pa hekur",
                    "kontrollo pas armimit të trarëve", true));
            else if (topBeams.Count > 0)
            {
                double worst = double.MaxValue, wc = 0, wb = 0; string wd = "";
                foreach (var (name, d) in dirs)
                {
                    double mb = Capacity.SumMRb(topBeams, d);
                    if (mb <= 0) continue;
                    var dl = Capacity.ToLocal(s, d);
                    double mc = ColumnMRc(s, i, dl, r, bars) + ColumnMRc(s, i + 1, dl, r);
                    if (mc / mb < worst) { worst = mc / mb; wc = mc; wb = mb; wd = name; }
                }
                if (wb > 0)
                {
                    bool req = topBeams.Any(x => x.FromReq); var sl = topBeams.Where(x => x.Slab is not null && Math.Abs(x.W.Dot(dirs.First(q => q.Name == wd).D)) >= Capacity.Near).MaxBy(x => x.Slab!.As)?.Slab;
                    ec.Lines.Add(new($"Kolonë e fortë – tra i dobët (nyja {st.TopName}, drejtimi {wd}{(req ? ", MRb nga As,nev" : "")}{(sl is null ? "" : $", me hekurin e soletës {sl.As:0} mm² te beff = {sl.Beff / 1000:0.00} m: {sl.From}")})", sl is null ? "EC8 4.4.2.3(4)" : "EC8 4.4.2.3(4), 5.2.3.3(3)",
                        $"ΣMRc = {wc:0} kNm", $"≥ 1.3·ΣMRb = {Capacity.Overstrength * wb:0} kNm", wc >= Capacity.Overstrength * wb - 0.5,
                        // MRc nuk rritet më shpejt se hekuri: kur as ρmax nuk e arrin, vetëm seksioni ndihmon
                        wc * r.RhoMaxColumn / Math.Max(bars.Sum(b => Urim.Area(b.Dia)) / st.Sec.Area, 1e-4) < Capacity.Overstrength * wb ? $"rrit seksionin e kolonës (as ρ = {100 * r.RhoMaxColumn:0}% nuk mjafton) ose ul hekurin e trarëve te mbështetja" : "shto hekur në kolonë (sipër/poshtë nyjes) ose ul hekurin e trarëve te mbështetja"));
                }
            }
        }
        // 2. prerja nga kapaciteti, për çdo pjesë të lirë të kolonës (trau i ndërmjetëm e ndan katin)
        if (st.Height <= st.JointDepth) return;
        double lcr = Eurocode.Lcr(st.Sec.MaxDim, st.Height - st.JointDepth, r.Class), nMin = Capacity.NMin(st.Col.Req);
        var hoops = HoopsAt(s, st, st.Z0 + Math.Min(lcr, st.Height - st.JointDepth) / 2).Select(h => Restraint.FromPolyline(h)).ToList();
        if (hoops.Count == 0) return;
        var zs = st.Stirrups.SelectMany(x => Enumerable.Range(0, Math.Max(x.Count, 1)).Select(k => x.Curve.Min(q => q.Z) + x.Offset(k).Z))
                            .Distinct().OrderBy(z => z).ToList();
        var midHoops = HoopsAt(s, st, (st.Z0 + st.Z1 - st.JointDepth) / 2).Select(h => Restraint.FromPolyline(h)).ToList(); if (midHoops.Count == 0) midHoops = hoops;
        var an = st.Col.Req?.Analysis; string code = r.Class == Ductility.DCH ? "EC8 5.5.2.2, EC2 6.2.3" : "EC8 5.4.2.3, EC2 6.2.3";
        // hapi më i madh në zonat kritike dhe në mes: VEd është i njëjtë në gjithë pjesën; krahët e stafave paralel me d që përshkojnë gjithë prerjen
        (double VRd, double Cot, string Dir, double V, double S, bool Midas, double Lcl)? crit = null, inner = null;
        foreach (var (name, d) in dirs)
        {
            double va = an is null ? 0 : name == "x" ? an.VEdB : name == "y" ? an.VEdH : 0; var u = Capacity.ToLocal(s, d);
            foreach (var (z0, z1, vc) in Capacity.VEdParts(s, i, d, r, j => j == i ? bars : j >= 0 && j < n
                         ? Columns.BarsAt(s, s.Storeys[j], Columns.CutZ(s.Storeys[j], r)).Select(b => (b.At, b.Dia)).ToList() : null, topBeams, botBeams, midBeams))
            {
                double vEd = Math.Max(vc, va), sCrit = 0, sMid = 0; if (vEd <= 0) continue;
                for (int k = 1; k < zs.Count; k++)
                {
                    double m = (zs[k] + zs[k - 1]) / 2, gap = (zs[k] - zs[k - 1]) / st.CosTheta; if (zs[k] < z0 || zs[k - 1] > z1) continue;
                    if (m < z0 + lcr || m > z1 - lcr) sCrit = Math.Max(sCrit, gap); else sMid = Math.Max(sMid, gap);
                }
                void Put(ref (double VRd, double Cot, string Dir, double V, double S, bool Midas, double Lcl)? w, IReadOnlyList<Hoop> hs, double sp)
                {
                    var (vRd, cot) = Capacity.ShearResistance(st.Sec, hs, dst, sp, dMax, nMin, vEd, u, cover, r);
                    if (w is not { } o || vRd / vEd < o.VRd / o.V) w = (vRd, cot, name, vEd, sp, va > vc, z1 - z0);
                }
                if (sCrit > 0) Put(ref crit, hoops, sCrit);
                if (sMid > sCrit + 1) Put(ref inner, midHoops, sMid);
            }
        }
        string Part(double lcl) => st.Mid.Count > 0 ? $", lcl = {lcl / 10:0} cm te trau i ndërmjetëm" : "";
        // kolona e shkurtër mes themelit dhe trarit lidhës shmanget (EC8 5.8.2(1)P): stafat a seksioni nuk e zgjidhin
        string stub = i == 0 && s.SupportKind == "themel" && s.WallBelow is null && st.Clear().Min(q => q.Z1 - q.Z0) is var lc && lc < 3 * st.Sec.MaxDim ? $"kolonë e shkurtër ({lc / 10:0} cm) mes themelit dhe trarit: ule trarin deri te themeli ose ngrije themelin (EC8 5.8.2(1)P)" : "";
        if (crit is { } c)
            ec.Lines.Add(new(c.Midas ? $"Prerja nga analiza VEd (drejtimi {c.Dir}, cotθ = {c.Cot:0.0})"
                    : $"Prerja nga kapaciteti VEd = γRd·ΣMRc/lcl (drejtimi {c.Dir}{Part(c.Lcl)}, γRd = {r.GammaRdShear:0.0}, cotθ = {c.Cot:0.0})", c.Midas ? "EC2 6.2.3" : code,
                $"VRd = {c.VRd:0} kN", $"≥ VEd = {c.V:0} kN", c.VRd >= c.V - 0.5, stub.Length > 0 ? stub : "ul hapin e stafave në zonat kritike, shto stafa të brendshme ose rrit seksionin"));
        if (inner is { } w)
            ec.Lines.Add(new($"Prerja në mes të katit, s = {w.S / 10:0.#} cm (drejtimi {w.Dir}{(w.Midas ? ", VEd nga analiza" : "")}{Part(w.Lcl)}, cotθ = {w.Cot:0.0})", w.Midas ? "EC2 6.2.3" : code,
                $"VRd = {w.VRd:0} kN", $"≥ VEd = {w.V:0} kN", w.VRd >= w.V - 0.5, "ul hapin e stafave në mes të katit"));
    }

    /// <summary>
    /// Nyja tra–kolonë sipër katit i: stafat në nyje si në zonën kritike (EC8 5.4.3.3(1)), të dyfishuara ≤ 150 mm kur
    /// trarët hyjnë nga katër anët (5.4.3.3(2)); DCH: prerja e nyjes (5.5.3.3(2)) dhe Ash (5.5.3.3(4)).
    /// </summary>
    static void JointLines(VkProject p, ElementCheck ec, ColumnStack s, int i, Urim r, int dst, double dMin, double dMax, double cover)
    {
        var st = s.Storeys[i];
        double jd = st.JointDepth;
        if (jd <= 0 || Capacity.Sides(p, s, st).Count == 0) return;              // pa trarë (soletë pa trarë): s'ka nyje trau
        var zs = st.Stirrups.SelectMany(x => Enumerable.Range(0, Math.Max(x.Count, 1)).Select(k => x.Curve.Min(q => q.Z) + x.Offset(k).Z))
                            .Distinct().OrderBy(z => z).ToList();
        double j0 = st.Z1 - jd, gap = 0;
        for (int k = 1; k < zs.Count; k++)
            if (zs[k] > j0 && zs[k - 1] < st.Z1) gap = Math.Max(gap, (zs[k] - zs[k - 1]) / st.CosTheta);   // hapat që prekin nyjen (sipas boshtit)
        if (gap <= 0) return;
        double b0 = st.Sec.MinThickness - 2 * cover - dst;
        double lim = Math.Min(Eurocode.CritSpacing(b0, dMin, r.Class, dst), r.Class == Ductility.DCH ? 125 : 175);
        bool four = r.Class == Ductility.DCM && Capacity.FourSided(p, s, st);
        if (four) lim = Math.Max(lim, Math.Min(2 * lim, 150));
        ec.Lines.Add(new($"Stafat në nyjen {st.TopName} (h = {jd / 10:0} cm{(four ? ", trarë nga 4 anët" : "")})",
            four ? "EC8 5.4.3.3(1)(2)" : r.Class == Ductility.DCH ? "EC8 5.5.3.3" : "EC8 5.4.3.3(1)",
            $"{gap:0} mm", $"≤ {lim:0} mm", gap <= lim + 5, "vazhdo stafat e zonës kritike brenda nyjes"));
        if (r.Class != Ductility.DCH || Capacity.JointBeams(p, s, st, r) is not { Count: > 0 } jb) return;
        // DCH: νd i kolonës sipër nyjes
        double nud = i + 1 < s.Storeys.Count && s.Storeys[i + 1].Col.Req is { NEd: > 0 } qu ? Confinement.Nu(qu.NEd, s.Storeys[i + 1].Sec.Area, r.Of(s.Storeys[i + 1].Col)) : 0;
        var hoops = HoopsAt(s, st, st.Z1 - jd / 2).Select(h => Restraint.FromPolyline(h)).ToList();
        foreach (var (name, dg) in Capacity.Dirs(s, jb))
        {
            if (Capacity.JointSteel(jb, dg) is not { } js) continue;
            var dl = Capacity.ToLocal(s, dg);
            var pts = st.Sec.Outline;
            double hc = pts.Max(q => q.Dot(dl)) - pts.Min(q => q.Dot(dl));
            double bc = pts.Max(q => q.Dot(dl.Perp)) - pts.Min(q => q.Dot(dl.Perp));
            double hjc = hc - 2 * (cover + dst) - dMax;
            var (v, vrd) = Capacity.JointShear(js.As12, js.Interior, nud, bc, hc, js.Bw, hjc, r);
            ec.Lines.Add(new($"Prerja e nyjes {st.TopName} (drejtimi {name}, {(js.Interior ? "e brendshme" : "e jashtme")})", "EC8 5.5.3.3(2), 5.5.2.3",
                $"Vjhd = {v:0} kN", $"≤ {vrd:0} kN", v <= vrd + 0.5, "rrit seksionin e kolonës ose ul hekurin e trarëve"));
            double ash = Capacity.AshNeed(js.As12, js.As2, js.Interior, nud, r);
            double hjw = js.Hb - 2 * (p.Info.CoverBeam + r.StirrupDia + 10);
            int layers = zs.Count(z => z >= st.Z1 - js.Hb && z <= st.Z1);
            double prov = layers * (hoops.Count > 0 ? ColumnDesign.Legs(hoops, dl, st.Sec) : 0) * Urim.Area(dst);
            ec.Lines.Add(new($"Ash në nyjen {st.TopName} (drejtimi {name}, {layers} shtresa në {js.Hb / 10:0} cm)", "EC8 5.5.3.3(4)",
                $"{prov:0} mm²", $"≥ {ash:0} mm²", prov >= ash - 1, "dendëso stafat në nyje"));
        }
    }


    /// <summary>
    /// Kolona çelik–beton e mbështjellë me beton (EN 1994-1-1): mbulimi i profilit, ρs, Npl,Rd (6.30),
    /// δ = Aa·fyd/Npl,Rd dhe NEd ≤ Npl,Rd (kur MIDAS jep NEd).
    /// </summary>
    static void CompositeLines(ElementCheck ec, Storey st, Section sec, EncasedSteel stl, double asProv, double cover, Urim r, IReadOnlyList<(P2 At, double Dia)> bars)
    {
        var b = sec.Bounds; var pb = Geo.BoundsOf(stl.Outline);
        double cy = Math.Min(pb.MinX - b.MinX, b.MaxX - pb.MaxX), cz = Math.Min(pb.MinY - b.MinY, b.MaxY - pb.MaxY);
        double bf = stl.Prof.B, cmin = Math.Max(40, bf / 6);
        double c = Math.Min(cy, cz);
        ec.Lines.Add(new("Mbulimi i betonit mbi profilin", "EN 1994-1-1 6.7.5.1(2)", $"{c:0} mm", $"≥ {cmin:0} mm", c >= cmin - 1,
            "rrit prerjen e betonit rreth profilit"));
        double aa = stl.Area, ac = sec.Area - aa - asProv;
        double rhoS = asProv / (ac + asProv);
        ec.Lines.Add(new("ρs = As / Ac (çelik–beton)", "EN 1994-1-1 6.7.5.2(1), 6.7.3.1(3)", $"{100 * rhoS:0.00}%", "0.3% – 6%",
            rhoS >= 0.003 - 1e-6 && rhoS <= 0.06 + 1e-6, rhoS < 0.003 ? "shto shufra gjatësore" : "pakëso shufrat ose rrit prerjen"));
        string grade = stl.GradeFor(r.ProfileSteel);
        double fyd = stl.FyFor(r.ProfileSteel) / r.GammaM0, fcd = r.Fcd, fsd = r.Fyd;
        double na = aa * fyd / 1000, nplRd = na + 0.85 * ac * fcd / 1000 + asProv * fsd / 1000;
        double delta = na / nplRd;
        ec.Lines.Add(new($"Npl,Rd = Aa·fyd + 0.85·Ac·fcd + As·fsd ({stl.Prof.Name} {grade})", "EN 1994-1-1 (6.30)",
            $"{nplRd:0} kN", "—", true, ""));
        ec.Lines.Add(new("δ = Aa·fyd / Npl,Rd", "EN 1994-1-1 6.7.1(4)", $"{delta:0.00}", "0.2 – 0.9", delta >= 0.2 - 1e-3 && delta <= 0.9 + 1e-3,
            delta < 0.2 ? "kolonë b/a: profili është i vogël" : "kolonë çeliku: profili mban gati gjithçka"));
        if (st.Col.Req is { NEd: > 0 } q)
            ec.Lines.Add(new($"NEd ≤ Npl,Rd (NEd = {q.NEd:0} kN)", "EN 1994-1-1 6.7.3.2", $"{q.NEd:0} kN", $"≤ {nplRd:0} kN", q.NEd <= nplRd + 1,
                "rrit profilin ose prerjen"));
        // përkulja me forcën aksiale: çdo rresht i forcave të analizës
        if (st.Col.Req?.Forces is not { Count: > 0 } fs) return;
        var (mb, mh, top) = CompositeBending.Worst(sec, stl, bars, fs, ColumnAnalysis.BuckleHeight(st, r) * r.ColumnL0Factor, r); double aM = CompositeBending.AlphaM(grade);
        foreach (var (w, dir) in new[] { (mb, "sipas b"), (mh, "sipas h") })
            ec.Lines.Add(new($"MEd ≤ αM·Mpl,N,Rd {dir} (N = {w.N:0} kN, {w.Combo} {w.End}, k = {w.K:0.00})", "EN 1994-1-1 6.7.3.6(1)", $"{w.M:0} kNm", $"≤ {aM:0.0}·{w.MRd:0} = {aM * w.MRd:0} kNm", w.M <= aM * w.MRd + 0.5, "rrit profilin, shufrat ose prerjen"));
        ec.Lines.Add(new($"Përkulja në dy drejtime: Mb/Mpl,b + Mh/Mpl,h ({top.Combo} {top.End})", "EN 1994-1-1 6.7.3.7(2)", $"{top.U:0.00}", "≤ 1", top.U <= 1.0005, "rrit profilin, shufrat ose prerjen")); ec.Uses(Math.Max(Math.Max(mb.M / Math.Max(aM * mb.MRd, 1), mh.M / Math.Max(aM * mh.MRd, 1)), top.U), "M + N");
    }
    /// <param name="joint">nyja tra–kolonë kontrollohet më vete (JointLines): hapat brenda nyjes nuk numërohen te zona kritike</param>
    static void StirrupLines(ElementCheck ec, ColumnStack s, int i, Storey st, Urim r, double dMin, double dMax, int dst, double cover,
                             IReadOnlyList<(P2 At, double Dia)> bars, bool joint = false)
    {
        double dmin = Math.Max(6, dMax / 4);
        if (r.Class == Ductility.DCH) dmin = Math.Max(dmin, 0.4 * dMax);   // EC8 5.5.3.2.2(12)a
        ec.Lines.Add(new("Ø i stafës", r.Class == Ductility.DCH ? "EC2 9.5.3(1), EC8 5.5.3.2.2(12)a" : "EC2 9.5.3(1)", $"Ø{dst}", $"≥ Ø{Math.Ceiling(dmin)}", dst >= dmin - 1e-6, $"përdor stafa Ø{Math.Ceiling(dmin / 2) * 2:0}"));
        if (st.Stirrups.FirstOrDefault(x => x.IsSpiral) is { } spi)
        {
            // spiralja: vazhdimësi nga rrotulla, 1.5 spira të sheshta në skaje (EC2 8.5 / praktikë), ndalohet hapi > EC2 9.5.3
            double turn = spi.Curve.Count > 1 ? spi.CurveLength : 0;
            double lmin = st.Stirrups.Where(x => x.IsSpiral).Sum(x => x.Count) * turn;
            double lall = st.Stirrups.Where(x => x.IsSpiral).Sum(x => x.BarLength);
            ec.Lines.Add(new("Spirale e vazhdueshme me 1.5 spira të sheshta në skaje", "EC8 5.4.3.2.2(8), EC2 8.5, praktikë",
                $"L = {lall / 1000:0.00} m", $"≥ {(lmin + 2 * r.SpiralEndTurns * turn) / 1000:0.00} m",
                lall >= lmin + 2 * r.SpiralEndTurns * turn - 10, "shto spirat e sheshta në skaje"));
        }
        var open = st.Stirrups.Where(x => x.Shape != "C").Where(x => x.Curve.Count < 4 || (x.Curve[0] - x.Curve[^1]).Len > 1).ToList();
        if (open.Count > 0)
            ec.Lines.Add(new("Stafat të mbyllura ose C me grepa 135° (VAEKU)", "rregull VAEKU / EC8 5.6.1", $"{open.Count} të hapura", "0", true));

        var zs = st.Stirrups.SelectMany(x => Enumerable.Range(0, Math.Max(x.Count, 1)).Select(k => Math.Round(x.Curve.Min(q => q.Z) + x.Offset(k).Z)))
                            .Distinct().OrderBy(z => z).ToList();
        double clear = st.Height - st.JointDepth, hc = st.Sec.MaxDim, bmin = st.Sec.MinThickness;
        double lcr = Eurocode.Lcr(hc, clear, r.Class);
        bool all = Eurocode.AllCritical(hc, clear) || st.Short;                     // edhe pjesa e shkurtër te trau i ndërmjetëm
        if (r.Class == Ductility.DCH && i <= 1 && !all) lcr *= 1.5;                 // EC8 5.5.3.2.2(13)P: dy katet e poshtme
        double b0 = bmin - 2 * cover - dst;
        double sc = Eurocode.CritSpacing(b0, dMin, r.Class, dst);
        double scl = Eurocode.NormalSpacing(dMin, bmin);
        // zona e mbivendosjes: nga soleta deri ku mbarojnë shufrat që vijnë nga poshtë (EC8 5.6.3)
        var lz = Columns.LapZone(s, i);
        double lapTop = lz?.Top ?? st.Z0;
        // mbivendosjet e copave të zhvendosura në mes të katit (Objekti D)
        var mids = Columns.MidLaps(s, i);
        bool InLap(double m) => m < lapTop || mids.Any(x => m >= x.Z0 - 1 && m <= x.Z1 + 1);
        double critGap = 0, normGap = 0, critLim = sc, normLim = scl, lapGap = 0;
        // kolona e pjerrët: stafat horizontale, hapi matet sipas boshtit = hapi vertikal / cosθ
        double ct = st.CosTheta, vMax = 0;
        for (int k = 1; k < zs.Count; k++)
        {
            double g = (zs[k] - zs[k - 1]) / ct, m = (zs[k] + zs[k - 1]) / 2;
            if (joint && zs[k - 1] >= st.Z1 - st.JointDepth - 1) continue;      // brenda nyjes: EC8 5.4.3.3 (JointLines)
            vMax = Math.Max(vMax, zs[k] - zs[k - 1]);
            bool crit = all || m < st.Z0 + lcr || m > st.Z1 - st.JointDepth - lcr || st.Mid.Any(b => m > b.Bot - lcr && m < b.Top + lcr);
            double lim = crit ? sc : scl;
            if (InLap(m) && dMax > 14) lim = Math.Min(lim, 0.6 * scl);   // EC2 9.5.3(4) mbivendosja
            if (InLap(m)) lapGap = Math.Max(lapGap, g);
            if (crit) { if (g / lim > critGap / critLim) { critGap = g; critLim = lim; } }
            else if (g / lim > normGap / normLim) { normGap = g; normLim = lim; }
        }
        string cref = r.Class == Ductility.DCH ? "EC8 5.5.3.2.2(12)b" : "EC8 5.4.3.2.2(11)a";
        ec.Lines.Add(new($"Hapi i stafave në zonën kritike (lcr = {lcr:0}{(all ? st.Short && !Eurocode.AllCritical(hc, clear) ? ", gjithë kolona: e shkurtër te trau i ndërmjetëm" : ", gjithë kolona" : "")})", cref,
            $"{critGap:0} mm", $"≤ {critLim:0} mm", critGap <= critLim + 5, $"stafa Ø{dst}/{Num.Down(critLim, 25) / 10:0.#} në zonat kritike"));
        if (!all)
            ec.Lines.Add(new("Hapi i stafave jashtë zonës kritike", "EC2 9.5.3(3)(4)", $"{normGap:0} mm", $"≤ {normLim:0} mm",
                normGap <= normLim + 5, $"stafa Ø{dst}/{Num.Down(normLim, 25) / 10:0.#} në mes"));
        if (st.Inclined)
        {
            bool ok = critGap <= critLim + 5 && (all || normGap <= normLim + 5);
            ec.Lines.Add(new($"Kolona e pjerrët θ = {st.ThetaDeg:0.0}°: hapi sipas boshtit s/cosθ (stafa horizontale)", "EC2 9.5.3, praktikë",
                $"s = {vMax:0} → {vMax / ct:0} mm", "hapat më sipër me s/cosθ", ok, "ul hapin vertikal në s·cosθ"));
        }
        if (lz is { } lzv)
        {
            // EC8 5.6.3(3)c: s ≤ min(h/4; 100) në gjithë mbivendosjen; (4): një degë Ast ≥ s·dbL/50·fyld/fywd
            double hmin = st.Sec.MinDim;
            double lapLim = Math.Min(hmin / 4, 100);
            if (lzv.DbL > 14) lapLim = Math.Min(lapLim, 0.6 * scl);
            double len = lzv.Top - st.Z0;
            ec.Lines.Add(new($"Hapi i stafave në mbivendosje (soleta +{len / 10:0} cm)", "EC8 5.6.3(3)c, EC2 9.5.3(4)",
                $"{lapGap:0} mm", $"≤ {lapLim:0} mm", lapGap <= lapLim + 5, $"stafa Ø{dst}/{Num.Down(lapLim, 25) / 10:0.#} në mbivendosje"));
            double astNeed = lapGap * lzv.DbL / 50;
            ec.Lines.Add(new($"Stafa në mbivendosje: Ast ≥ s·Ø/50 (Ø{lzv.DbL:0})", "EC8 5.6.3(4)", $"{Urim.Area(dst):0} mm²",
                $"≥ {astNeed:0} mm²", Urim.Area(dst) >= astNeed - 0.5, "ul hapin ose përdor stafa Ø10 në mbivendosje"));
        }
        if (mids.Count > 0)
        {
            // copat e zhvendosura: l0 ≥ EC2 8.7.3, hapi i stafave në mbivendosje (EC8 5.6.3(3)c, EC2 9.5.3(4)), Ast (EC8 5.6.3(4))
            double dbl = mids.Max(x => x.DbL);
            double lapLim = Math.Min(st.Sec.MinDim / 4, 100);
            if (dbl > 14) lapLim = Math.Min(lapLim, 0.6 * scl);
            double gmax = 0;
            for (int k = 1; k < zs.Count; k++)
            {
                double m = (zs[k] + zs[k - 1]) / 2;
                if (mids.Any(x => m >= x.Z0 - 1 && m <= x.Z1 + 1)) gmax = Math.Max(gmax, (zs[k] - zs[k - 1]) / ct);
            }
            var shortest = mids.OrderBy(x => x.Z1 - x.Z0 - r.Lap(x.DbL)).First();
            double need = r.Lap(shortest.DbL);
            ec.Lines.Add(new($"Mbivendosja e copave në mes të katit (+{(shortest.Z0 - st.Z0) / 10:0} cm)", $"EC2 8.7.3 (α6={r.LapAlpha6:0.0})",
                $"{shortest.Z1 - shortest.Z0:0} mm", $"≥ {need:0} mm ({need / shortest.DbL:0}Ø)", shortest.Z1 - shortest.Z0 >= need - 10,
                $"zgjat mbivendosjen në {need:0} mm"));
            ec.Lines.Add(new("Hapi i stafave në mbivendosjen e copave", "EC8 5.6.3(3)c, EC2 9.5.3(4)", $"{gmax:0} mm", $"≤ {lapLim:0} mm",
                gmax <= lapLim + 5, $"stafa Ø{dst}/{Num.Down(lapLim, 25) / 10:0.#} në mbivendosje"));
            double astNeed = gmax * dbl / 50;
            ec.Lines.Add(new($"Stafa në mbivendosjen e copave: Ast ≥ s·Ø/50 (Ø{dbl:0})", "EC8 5.6.3(4)", $"{Urim.Area(dst):0} mm²",
                $"≥ {astNeed:0} mm²", Urim.Area(dst) >= astNeed - 0.5, "ul hapin ose përdor stafa Ø10 në mbivendosje"));
        }
        // ωwd: stafat e zonës më të ulët
        double z0 = st.Stirrups.Min(x => x.Curve.Min(q => q.Z));
        var low = st.Stirrups.Where(x => Math.Abs(x.Curve.Min(q => q.Z) - z0) < 5 && (x.Curve.Count >= 4 || x.Shape == "C")).ToList();
        if (low.Count > 0 && (i == 0 || r.Class == Ductility.DCH))
        {
            var hs = low.Select(x => Restraint.FromPolyline(x.Curve.Select(q => s.Local(q)).Select(q => new P2(q.X, q.Y)).ToList())).ToList();
            double sp = SpacingOf(low[0]) / st.CosTheta;   // kolona e pjerrët: sipas boshtit
            double w = SectionDesign.OmegaWd(st.Sec, hs, dst, sp, cover, r);
            double wmin = i == 0 ? ColumnDesign.OmegaMin(r.Class) : 0.08;
            ec.Lines.Add(new("ωwd në zonën kritike", r.Class == Ductility.DCH ? "EC8 5.5.3.2.2(10)" : "EC8 5.4.3.2.2(9)", $"{w:0.000}", $"≥ {wmin:0.00}",
                w >= wmin - 1e-4, "ul hapin e stafave ose shto stafa të brendshme"));
            // kushti i plotë me νd nga MIDAS (jo për çelik–beton: EN 1998-1 7.6, si te ColumnDetailer)
            if (st.Col.Req is { NEd: > 0 } nq && bars.Count > 0 && st.Sec.Steel is null)
            {
                double nud = Confinement.Nu(nq.NEd, st.Sec.Area, r);
                var held = Confinement.Restrained(st.Sec, bars, hs, dst);
                var (an, asf) = Confinement.Alpha(st.Sec, held, sp, cover, dst, low[0].IsSpiral);
                double need = Confinement.Need(st.Sec, nud, cover, dst, r);
                ec.Lines.Add(new($"α·ωwd ≥ 30μφνdεsy,d·bc/b0 − 0.035 (μφ = {r.MuPhi:0.0}, νd = {nud:0.00}, α = {an:0.00}·{asf:0.00})",
                    r.Class == Ductility.DCH ? "EC8 5.5.3.2.2(9)" : "EC8 5.4.3.2.2(8)", $"{an * asf * w:0.000}", $"≥ {Math.Max(need, 0):0.000}",
                    an * asf * w >= need - 1e-4, "ul hapin e stafave, shto stafa të brendshme ose rrit seksionin"));
            }
        }
    }

    // =============================================================== trarët

    static readonly string[] Imj = { "I", "M", "J" };
    static CheckLine TooShort(double gap) => new("Drita e traut", "", $"{gap / 10:0} cm", $"≥ {BeamEnds.MinClear / 10:0} cm", false, "copa kaq e shkurtër nuk armohet si tra: fshije, ose zgjate murin a kolonën deri te trau tjetër");
    static CheckLine NoSupport() => new("Mbështetja e traut", "", "asnjë kolonë, mur ose tra", "", false, "zgjate deri te elementi që e mban, ose fshije");

    static ElementCheck Beam(VkProject p, Element e, Urim r)
    {
        r = r.Of(e); var a = e.P1.XY; var bpt = e.P2.XY;
        var ec = new ElementCheck
        {
            Cat = Cat.Beam, Mark = e.Mark.Length > 0 ? e.Mark : e.Type, Where = $"{GridRef.Label(p, a)} – {GridRef.Label(p, bpt)}",
            Level = p.LevelAt(Math.Max(e.P1.Z, e.P2.Z), (e.P1.XY + e.P2.XY) / 2, 150)?.Name ?? Num.Level(Math.Max(e.P1.Z, e.P2.Z)),
            Section = $"{e.B / 10:0}x{e.H / 10:0}", At = (a + bpt) * 0.5,
        };
        ec.Ids.Add(e.Id);
        double L = (bpt - a).Len;
        if (L < 1) return ec;
        var u = (bpt - a).Unit;
        double cover = p.Info.CoverBeam, d = e.H - cover - r.StirrupDia - 8;
        double fctm = Eurocode.Fctm(r.Fck);
        double asMin = Math.Max(Eurocode.AsMinFlexure(e.B, d, r.Fck, r.Fyk), 0.5 * fctm / r.Fyk * e.B * d);   // EC2 9.2.1.1 / EC8 5.4.3.1.2(5)
        var req = e.Req;
        ec.AsReq = Math.Max(req?.AsTop?.DefaultIfEmpty().Max() ?? 0, req?.AsBot?.DefaultIfEmpty().Max() ?? 0);

        var stirr = e.Rebar.Where(x => x.Shape is "stafe" or "C" or "kapak" or "rreth" or "spirale").ToList();
        var lng = e.Rebar.Except(stirr).Where(x => AlongAxis(x, u) >= 0.5).ToList();
        if (lng.Count == 0)
        {
            if (BeamEnds.Clear(p, e) is < BeamEnds.MinClear and { } gap) { ec.Lines.Add(TooShort(gap)); return ec; }
            if (BeamEnds.Loose(p, e)) { ec.Lines.Add(NoSupport()); return ec; }
            if (BeamEnds.Out(p, e) is < BeamEnds.MinClear and { } bit) { ec.Lines.Add(TooShort(bit)); return ec; }
            double need = Math.Max(asMin, ec.AsReq);
            ec.Lines.Add(new("Hekuri gjatësor", "EC2 9.2.1.1 / MIDAS", "mungon", $"As ≥ {need:0} mm² sipër dhe poshtë", false,
                $"duhet sipër/poshtë As ≥ {need:0} mm² (p.sh. {Bars(need, r.BeamDia)})"));
            return ec;
        }
        ec.HasRebar = true;
        ec.Origin = Origin(e.Rebar);
        double off = Math.Min(0.1 * L, 500);
        double[] xs = { off, L / 2, L - off };
        var top = new double[3]; var bot = new double[3];
        var topD = new List<double>(); var botD = new List<double>();
        for (int j = 0; j < 3; j++)
        {
            var pt = a + u * xs[j];
            double zTop = e.P1.Z + (e.P2.Z - e.P1.Z) * xs[j] / L, zc = zTop - e.H / 2;
            foreach (var x in lng)
                for (int k = 0; k < Math.Max(1, x.Count); k++)
                {
                    var o = x.Offset(k);
                    var z = CrossZ(x.Curve, o, a, u, xs[j]);
                    if (z is null) continue;
                    if (z > zc) { top[j] += Urim.Area(x.Dia); if (j == 1) topD.Add(x.Dia); }
                    else { bot[j] += Urim.Area(x.Dia); if (j == 1) botD.Add(x.Dia); }
                }
        }
        ec.AsProv = Math.Min(top.Min(), bot.Min());
        ec.Provided = $"sipër {Describe(topD)} / poshtë {Describe(botD)}" + BeamStirrupText(stirr, a, u);
        int mainD = (int)lng.GroupBy(x => x.Dia).OrderByDescending(g => g.Count()).First().Key;
        for (int j = 0; j < 3; j++)
        {
            double rt = req?.AsTop is { Length: 3 } t ? t[j] : 0, rb = req?.AsBot is { Length: 3 } bb ? bb[j] : 0;
            if (rt > 0) ec.Lines.Add(new($"As sipër në {Imj[j]} (MIDAS)", "MIDAS", $"{top[j]:0} mm²", $"≥ {rt:0} mm²", top[j] >= rt - 1, $"{Imj[j]} sipër: " + Deficit(rt - top[j], mainD)));
            if (rb > 0) ec.Lines.Add(new($"As poshtë në {Imj[j]} (MIDAS)", "MIDAS", $"{bot[j]:0} mm²", $"≥ {rb:0} mm²", bot[j] >= rb - 1, $"{Imj[j]} poshtë: " + Deficit(rb - bot[j], mainD)));
        }
        double minTop = top.Min(), minBot = bot.Min();
        ec.Lines.Add(new("As,min sipër (gjithë gjatësia)", "EC2 9.2.1.1 / EC8 5.4.3.1.2(5)", $"{minTop:0} mm²", $"≥ {asMin:0} mm²", minTop >= asMin - 1, "sipër: " + Deficit(asMin - minTop, mainD)));
        ec.Lines.Add(new("As,min poshtë (gjithë gjatësia)", "EC2 9.2.1.1 / EC8 5.4.3.1.2(5)", $"{minBot:0} mm²", $"≥ {asMin:0} mm²", minBot >= asMin - 1, "poshtë: " + Deficit(asMin - minBot, mainD)));
        double asMax = 0.04 * e.B * e.H;
        ec.Lines.Add(new("As,max", "EC2 9.2.1.1(3)", $"{Math.Max(top.Max(), bot.Max()):0} mm²", $"≤ {asMax:0} mm²", Math.Max(top.Max(), bot.Max()) <= asMax, "rrit seksionin e trarit"));
        // EC8: në zonat kritike hekuri i shtypur ≥ 0.5 i tërhequri
        for (int j = 0; j < 3; j += 2)
            ec.Lines.Add(new($"As,shtypur ≥ 0.5 As,tërhequr në {Imj[j]}", "EC8 5.4.3.1.2(4)", $"{bot[j]:0} / {top[j]:0}", "≥ 0.5",
                bot[j] >= 0.5 * top[j] - 1, $"{Imj[j]} poshtë: " + Deficit(0.5 * top[j] - bot[j], mainD)));

        if (stirr.Count == 0)
        {
            ec.Lines.Add(new("Stafat", "EC2 9.2.2", "mungojnë", "stafa të mbyllura", false, "vendos stafa të mbyllura"));
            return ec;
        }
        int dst = (int)stirr.Max(x => x.Dia);
        double dbl = MainDia(lng);
        var xsS = stirr.SelectMany(x => Enumerable.Range(0, Math.Max(1, x.Count)).Select(k => Math.Round(Centroid(x.Curve, x.Offset(k)).Sub(a).Dot(u))))
                       .Distinct().OrderBy(v => v).ToList();
        double lcr = r.Class == Ductility.DCH ? 1.5 * e.H : e.H;
        double sc = r.Class == Ductility.DCH ? Math.Min(Math.Min(e.H / 4, 24 * dst), Math.Min(175, 6 * dbl))
                                             : Math.Min(Math.Min(e.H / 4, 24 * dst), Math.Min(225, 8 * dbl));
        double sn = Math.Min(0.75 * d, 300);
        double cg = 0, ng = 0;
        if (xsS.Count > 1)
        {
            double x0 = xsS[0], x1 = xsS[^1];
            for (int k = 1; k < xsS.Count; k++)
            {
                double g = xsS[k] - xsS[k - 1], m = (xsS[k] + xsS[k - 1]) / 2;
                if (m < x0 + lcr || m > x1 - lcr) cg = Math.Max(cg, g); else ng = Math.Max(ng, g);
            }
        }
        ec.Lines.Add(new($"Hapi i stafave në zonën kritike (lcr = {lcr:0})", r.Class == Ductility.DCH ? "EC8 5.5.3.1.3(6)" : "EC8 5.4.3.1.2(6)",
            $"{cg:0} mm", $"≤ {sc:0} mm", cg <= sc + 5, $"stafa Ø{dst}/{Num.Down(sc, 25) / 10:0.#} në skajet e trarit"));
        ec.Lines.Add(new("Hapi i stafave në mes", "EC2 9.2.2(6)", $"{ng:0} mm", $"≤ {sn:0} mm", ng <= sn + 5, $"stafa Ø{dst}/{Num.Down(sn, 25) / 10:0.#} në mes"));
        if (req is { AsShear: > 0 })
        {
            double smin = stirr.Min(x => SpacingOf(x));
            double asw = 2 * Urim.Area(dst) / Math.Max(smin, 1) * 1000;
            ec.Lines.Add(new("Asw/s (MIDAS)", "MIDAS / EC2 6.2.3", $"{asw:0} mm²/m", $"≥ {req.AsShear:0} mm²/m", asw >= req.AsShear - 1, "ul hapin e stafave ose rrit Ø"));
        }
        return ec;
    }

    /// <summary>
    /// dbL për hapin kritik të stafave (EC8 5.4.3.1.2(6)): shufra më e hollë kryesore, sipër ose poshtë, e njëjta që merr edhe projektimi
    /// (BeamDetailer). Hekuri anësor në mes të lartësisë nuk është shufër e shtypur dhe nuk e përcakton hapin.
    /// </summary>
    static double MainDia(IEnumerable<RebarSet> lng) { var l = lng.ToList(); var m = l.Where(x => x.Part != BeamPart.Side).ToList(); return (m.Count > 0 ? m : l).Min(x => x.Dia); }

    /// <summary>
    /// Kontrolli i një hapësire të linjës së trarit: As sipër/poshtë te I, M, J (faqja + min(0.1·ln; 50 cm)) kundrejt MIDAS-it,
    /// As,min/As,max, EC8 (hekuri i shtypur, 2Ø14 te DCH), mbivendosjet, copat ≤ 12 m dhe stafat sipas zonave.
    /// </summary>
    internal static ElementCheck BeamSpan(VkProject p, BeamLine ln, BeamSpan sp, Urim r)
    {
        r = r.Of(ln.Elements);
        if (Beams.Flips(ln))
        {
            // trau i themelit punon si tra i kthyer përmbys: kontrollohet i pasqyruar, me fjalët sipër ↔ poshtë të kthyera
            var up = Beams.UpsideDown(ln);
            var uc = BeamSpan(p, up, up.Spans[sp.I], r);
            for (int i = 0; i < uc.Lines.Count; i++)
            {
                var l = uc.Lines[i];
                uc.Lines[i] = l with { Name = Beams.FlipWords(l.Name), Value = Beams.FlipWords(l.Value), Limit = Beams.FlipWords(l.Limit), Fix = Beams.FlipWords(l.Fix) };
            }
            uc.Provided = Beams.FlipWords(uc.Provided);
            if (sp.El.Ground?.Spans.ElementAtOrDefault(sp.I) is { } g)
            {
                uc.Lines.Add(new("Shtypja e betonit nga prerja", "EC2 6.2.3(3)", $"VEd = {g.VEd:0} kN", $"≤ VRd,max = {g.VRdMax:0} kN", g.VEd <= g.VRdMax, "rrit gjerësinë ose lartësinë e brinjës"));
                uc.Lines.Add(new("Momenti mbi tokë elastike", "EC2 6.1", $"μ = {g.Mu:0.000} (M poshtë {g.MBot:0}, sipër {g.MTop:0} kNm)", "≤ 0.295", g.Mu <= 0.295, "rrit lartësinë e brinjës"));
            }
            return uc;
        }
        var mid = ln.A + ln.U * sp.Mid;
        // te thyerja / hapi pa mbështetje: akset e mbështetjeve fqinje dhe pjesa ("2–3 (1)")
        string GridOf(BeamSupport? x, int dir)
        {
            if (x is null) return "";
            if (x.Kind != SupportKind.Knee) return SupportName(p, ln, x);
            var q = dir < 0 ? ln.Supports.LastOrDefault(z => z.S < x.S - 1 && z.Kind != SupportKind.Knee) : ln.Supports.FirstOrDefault(z => z.S > x.S + 1 && z.Kind != SupportKind.Knee);
            return q is null ? "" : SupportName(p, ln, q);
        }
        string g0 = GridOf(sp.Left, -1), g1 = GridOf(sp.Right, +1);
        string where = ln.Axis.Length > 0 ? $"{ln.Axis}: " : "";
        // "konsol" vetëm kur njëra anë s'ka mbështetje; mbështetja pa aks merr aksin më të afërt me largësinë ("5+0.55")
        where += sp.Left is not null && sp.Right is not null ? $"{g0}–{g1}" : sp.Left is not null ? $"{g0} – konsol" : sp.Right is not null ? $"konsol – {g1}" : GridRef.Label(p, mid);
        if (sp.Left is { Kind: SupportKind.Knee } || sp.Right is { Kind: SupportKind.Knee })
        {
            int k0 = sp.I; while (k0 > 0 && ln.Spans[k0].Left is { Kind: SupportKind.Knee }) k0--;
            where += $" ({sp.I - k0 + 1})";
        }
        string mark = ln.Mark.Length > 0 ? sp.Label(ln.Mark) : sp.El.Mark.Length > 0 ? sp.El.Mark : sp.El.Type;
        var ec = new ElementCheck
        {
            Cat = Cat.Beam, Mark = mark, Where = where, Level = ln.Level, Section = $"{sp.B / 10:0}x{sp.H / 10:0}" + (sp.Cantilever ? " konsol" : ""), At = mid,
        };
        ec.Ids.Add(sp.El.Id);
        var a = ln.A; var u = ln.U;
        double cover = Beams.Cover(p, ln), d = sp.H - cover - r.StirrupDia - 8;
        double fctm = Eurocode.Fctm(r.Fck);
        double asMin = Math.Max(Eurocode.AsMinFlexure(sp.B, d, r.Fck, r.Fyk), 0.5 * fctm / r.Fyk * sp.B * d);   // EC2 9.2.1.1 / EC8 5.4.3.1.2(5)
        var q = sp.Req;
        ec.AsReq = q.Known ? Math.Max(Math.Max(q.TopI, Math.Max(q.TopM, q.TopJ)), Math.Max(q.BotI, Math.Max(q.BotM, q.BotJ))) : 0;
        var all = ln.Rebar.ToList();
        var stirr = all.Where(x => x.Shape is "stafe" or "C" or "kapak" or "rreth" or "spirale").ToList();
        var lng = all.Except(stirr).Where(x => AlongAxis(x, u) >= 0.5).ToList();
        // trau që nuk e mban asgjë nuk kalon, sado hekur të ketë
        bool loose = ln.Supports.All(s => s.Kind is SupportKind.None or SupportKind.Knee) && BeamEnds.Loose(p, sp.El); if (loose) ec.Lines.Add(NoSupport());
        if (lng.Count == 0)
        {
            if (loose) return ec;
            if (sp.Left is not null && sp.Right is not null && sp.Face1 - sp.Face0 < BeamEnds.MinClear) { ec.Lines.Add(TooShort(Math.Max(0, sp.Face1 - sp.Face0))); return ec; }
            double need = Math.Max(asMin, ec.AsReq);
            ec.Lines.Add(new("Hekuri gjatësor", "EC2 9.2.1.1 / MIDAS", "mungon", $"As ≥ {need:0} mm² sipër dhe poshtë", false,
                $"duhet sipër/poshtë As ≥ {need:0} mm² (p.sh. {Bars(need, r.BeamDia)})"));
            return ec;
        }
        ec.HasRebar = true;
        ec.Origin = Origin(all);
        double[] xs = { sp.Face0 + sp.CutIn(true, cover, r.StirrupDia), sp.Mid, sp.Face1 - sp.CutIn(false, cover, r.StirrupDia) };
        if (sp.Cantilever) xs[1] = sp.Left is null ? Math.Max(xs[0], xs[1]) : Math.Min(xs[1], xs[2]);
        // te trau i pjerrët prerja vertikale në planin e pikës; mesi dhe fundi i trarit në atë vend
        double hv = sp.H / sp.Cos;
        // te nyja e ndarë (hap, thyerje konkave) shufrat e pjesës fqinje kryqëzohen dhe ankorohen këtu: nuk numërohen në këtë hapësirë
        var own = lng.Where(x => !Foreign(ln, sp, x, cover)).ToList();
        var top = new double[3]; var bot = new double[3];
        var topD = new List<double>(); var botD = new List<double>();
        for (int j = 0; j < 3; j++)
        {
            // hekuri anësor nuk hyn në As të përkuljes; copat që mbivendosen numërohen një herë
            double zt0 = sp.TopAt(xs[j]);
            var (t, b, td, bd) = AsAcross(own.Where(x => x.Part != BeamPart.Side), a, u, sp.Plane(xs[j], 0).X, zt0 - hv / 2, zt0 - hv - 1);
            top[j] = t; bot[j] = b;
            // konsoli majtas e ka rrënjën te skaji J: atje janë shufrat e sipërme
            if (j == (sp.Left is null && sp.Right is not null ? 2 : 0)) topD.AddRange(td);
            if (j == 1) botD.AddRange(bd);
        }
        ec.AsProv = Math.Min(top.Min(), bot.Min());
        if (q.Known)
        {
            // pika më e ngarkuar: raporti më i madh kërkesë / i vendosur
            double best = -1;
            foreach (var (req, prov) in new[] { (q.TopI, top[0]), (q.TopM, top[1]), (q.TopJ, top[2]), (q.BotI, bot[0]), (q.BotM, bot[1]), (q.BotJ, bot[2]) })
                if (req > 0 && req / Math.Max(prov, 1) > best) { best = req / Math.Max(prov, 1); ec.AsReq = req; ec.AsProv = prov; }
            for (int j = 0; j < 3; j++) 
            {
                double nt = new[] { q.TopI, q.TopM, q.TopJ }[j], nb = new[] { q.BotI, q.BotM, q.BotJ }[j]; ec.Bars(nt / Math.Max(top[j], 1), $"M sipër, {Imj[j]}"); ec.Bars(nb / Math.Max(bot[j], 1), $"M poshtë, {Imj[j]}");
                // seksioni: hekuri me x/d = 0.45; te zona kritike ρmax e EC8 me gjysmën e tij poshtë (më shumë kërkon hekur të shtypur)
                double bd = sp.B * (sp.H - cover - r.StirrupDia - 8), lim = 0.36 * r.Fcd / (r.Fyk / Eurocode.GammaS) * bd, crit = 2 * Eurocode.RhoMax(0, r.Fck, r.Fyk, r.MuPhi) * bd; bool cr = j != 1 && (j == 0 ? sp.Left : sp.Right) is { Critical: true };
                ec.Uses(nt / Math.Max(cr ? Math.Min(lim, crit) : lim, 1), $"M sipër, {Imj[j]}"); ec.Uses(nb / Math.Max(lim, 1), $"M poshtë, {Imj[j]}");
            }
        }
        var spSt = stirr.Where(x => { double s = ln.SOf(Centroid(x.Curve, x.Offset(0))); return s >= sp.S0 - 1 && s <= sp.S1 + 1; }).ToList();
        ec.Provided = $"sipër {Describe(topD)} / poshtë {Describe(botD)}" + BeamStirrupText(spSt, a, u);
        int mainD = (int)lng.GroupBy(x => x.Dia).OrderByDescending(g => g.Count()).First().Key;
        string[] imj = sp.Left is null ? new[] { "skaji", "M", "rrënja" } : sp.Right is null ? new[] { "rrënja", "M", "skaji" } : Imj;
        double[] rt = { q.TopI, q.TopM, q.TopJ }, rb = { q.BotI, q.BotM, q.BotJ }; string by0 = q.Est ? "vlerësim" : "MIDAS";
        if (q.Known)
            for (int j = 0; j < 3; j++)
            {
                if (rt[j] > 0) ec.Lines.Add(new($"As sipër në {imj[j]} ({by0})", q.Est ? "EC2 6.1" : "MIDAS", $"{top[j]:0} mm²", $"≥ {rt[j]:0} mm²", top[j] >= rt[j] - 1, $"{imj[j]} sipër: " + Deficit(rt[j] - top[j], mainD)));
                if (rb[j] > 0) ec.Lines.Add(new($"As poshtë në {imj[j]} ({by0})", q.Est ? "EC2 6.1" : "MIDAS", $"{bot[j]:0} mm²", $"≥ {rb[j]:0} mm²", bot[j] >= rb[j] - 1, $"{imj[j]} poshtë: " + Deficit(rb[j] - bot[j], mainD)));
            }
        if (q.Est) ec.Lines.Add(new("Forcat e traut", "EN 1990 6.4.3.2", "vlerësim nga ngarkesat vertikale" + (q.Ease < 0.995 ? $"; momenti i skajit × {q.Ease:0.00}, pjesa tjetër te mesi (EC2 5.5)" : ""), "pa tërmet", true, "merr forcat nga MIDAS") { Warn = true });
        else if (!q.Known) ec.Lines.Add(new("Forcat e traut", "MIDAS", "mungojnë: vetëm hekuri më i pakët", "As,nev I/M/J", true, "merr forcat nga MIDAS ose vendos ngarkesat") { Warn = true });
        // konsoli: skaji i lirë s'ka moment – minimumi i sipërm kërkohet te rrënja dhe mesi
        int[] jj = sp.Cantilever ? (sp.Left is null ? new[] { 1, 2 } : new[] { 0, 1 }) : new[] { 0, 1, 2 };
        double minTop = jj.Min(j => top[j]), minBot = jj.Min(j => bot[j]);
        // shufrat me dorë: çdo vend i dritës, jo vetëm tri prerjet, se një shufër e shkurtuar mund të lërë bosh diku midis tyre
        bool hand = lng.Any(BeamHand.Own); var along = hand || q.F is not null && lng.All(x => x.Origin == "auto") ? BeamCurve.Of(ln, sp, own, cover, r) : new();
        if (hand && along.Count > 0 && !sp.Cantilever) { minTop = Math.Min(minTop, along.Min(x => x.FullTop)); minBot = Math.Min(minBot, along.Min(x => x.FullBot)); }
        ec.Lines.Add(new("As,min sipër (gjithë gjatësia)", "EC2 9.2.1.1 / EC8 5.4.3.1.2(5)", $"{minTop:0} mm²", $"≥ {asMin:0} mm²", minTop >= asMin - 1, "sipër: " + Deficit(asMin - minTop, mainD)));
        ec.Lines.Add(new("As,min poshtë (gjithë gjatësia)", "EC2 9.2.1.1 / EC8 5.4.3.1.2(5)", $"{minBot:0} mm²", $"≥ {asMin:0} mm²", minBot >= asMin - 1, "poshtë: " + Deficit(asMin - minBot, mainD)));
        if (along.Count > 0 && q.Known)
        {
            // EC2 9.2.1.3: diagrama e zhvendosur e As mbulohet nga shufrat që janë ankoruar aty
            var bad = along.SelectMany(x => new[] { (x.S, Top: true, Req: x.ReqTop, Prov: x.Top), (x.S, Top: false, Req: x.ReqBot, Prov: x.Bot) }).Where(x => x.Req > 0).OrderByDescending(x => x.Req / Math.Max(x.Prov, 1)).FirstOrDefault();
            string At(double s) => s < sp.Mid ? $"{(s - sp.Face0) / 1000:0.00} m nga faqja majtas" : $"{(sp.Face1 - s) / 1000:0.00} m nga faqja djathtas"; string face = bad.Top ? "sipër" : "poshtë";
            ec.Lines.Add(new("Shufrat mbulojnë momentin në çdo vend", "EC2 9.2.1.3", bad.Req > 0 ? $"{face}, {At(bad.S)}: {bad.Prov:0} mm²" : "e mbuluar", bad.Req > 0 ? $"≥ {bad.Req:0} mm²" : "", bad.Req <= bad.Prov * 1.02 + 1, $"zgjat shufrën {face} ose shto As = {Math.Max(0, bad.Req - bad.Prov):0} mm² aty"));
            if (bad.Req > 0) ec.Bars(bad.Req / Math.Max(bad.Prov * 1.02, 1), $"M {face} përgjatë traut");
        }
        // EC2 7.4: ulja nga kurbatura me hekurin e vendosur; mbi kufirin kallëpi ngrihet
        if (BeamSag.Of(p, ln, sp, own, cover, r) is { } sag)
        {
            ec.Sag = sag; string span = $"{(sag.Tip ? "konsoli" : "drita")} {Num.F(sag.L / 1000, "0.0")} m";
            ec.Lines.Add(new($"Ulja e traut nën G + ψ2·Q, {span}", "EC2 7.4.1(4), 7.4.3", sag.Camber > 0 ? $"{sag.Mm:0} mm − {sag.Camber:0} mm ngritje e kallëpit = {sag.Net:0} mm" : $"{sag.Mm:0} mm", $"≤ {sag.Limit:0} mm (L/{Num.F(r.BeamSagLimit)}{(sag.Tip ? ", L = 2 × dalja" : "")})", sag.Ok,
                r.BeamCamber ? $"tra më i lartë ose më shumë hekur {(sag.Tip ? "sipër te rrënja" : "poshtë")}: ngritja e kallëpit nuk kalon kufirin e uljes" : $"ngri kallëpin {Num.Up(Math.Max(0, sag.Mm - sag.Limit), 5):0} mm (RT-24), tra më i lartë ose më shumë hekur"));
            if (sag.AfterLimit > 0) ec.Lines.Add(new("Ulja pas ndërtimit të mureve ndarëse", "EC2 7.4.1(5)", $"{sag.After:0} mm", $"≤ {sag.AfterLimit:0} mm (L/{Num.F(r.BeamSagWalls)}{(sag.Tip ? ", L = 2 × dalja" : "")})", sag.WallsOk || !r.BeamSagStrict, $"mure të lehta me fugë te trau, tra më i lartë ose më shumë hekur {(sag.Tip ? "sipër te rrënja" : "poshtë")}; ngritja e kallëpit nuk ndihmon") { Warn = !sag.WallsOk });
        }
        // EC2 7.3.4: plasaritja nën ngarkesat pothuajse të përhershme, te çdo vend me shufrat që janë aty
        if (r.BeamCrack > 0 && BeamSag.Moment(ln, sp, sp.Face0, sp.Face1) is { } mq)
        {
            var rr = r.Of(ln.Elements); var w = (along.Count > 0 ? along : BeamCurve.Of(ln, sp, own, cover, r)).Select(x => { double m = mq(x.S); bool up = m < 0; double a = up ? x.Top : x.Bot, d = up ? x.DiaTop : x.DiaBot; return (x.S, M: m, Up: up, As: a, Dia: d, Wk: Crack.Beam(Math.Abs(m), sp.B, sp.H, a, d, cover, rr)); }).MaxBy(x => x.Wk);
            if (w.Wk > 0)
            {
                string face = w.Up ? "sipër" : "poshtë"; double need = Crack.BeamSteel(Math.Abs(w.M), sp.B, sp.H, w.Dia > 0 ? w.Dia : mainD, cover, rr, r.BeamCrack); bool holds = w.Wk <= r.BeamCrack + 5e-3;
                ec.Lines.Add(new("Plasaritja e traut", "EC2 7.3.4", $"{face}, {(w.S < sp.Mid ? $"{(w.S - sp.Face0) / 1000:0.00} m nga faqja majtas" : $"{(sp.Face1 - w.S) / 1000:0.00} m nga faqja djathtas")}: {(double.IsFinite(w.Wk) ? $"wk = {Num.F(w.Wk, "0.00")} mm" : "asnjë shufër nuk arrin aty")} (M = {Math.Abs(w.M):0} kNm)", $"≤ {Num.F(r.BeamCrack, "0.0#")} mm", holds, $"{face}: " + Deficit(Math.Max(0, need - w.As), mainD) + ", ose Ø më të vogël"));
                if (!holds) ec.Bars(need / Math.Max(w.As, 1), $"plasaritja {face}");
            }
        }
        double two14 = 2 * Urim.Area(14), mn = Math.Min(minTop, minBot);
        // EC8 5.5.3.1.3(5)P b vetëm te DCH; te DCM kur Urimi e kërkon (beamMin2d14)
        if (r.Class == Ductility.DCH || r.BeamMin2d14)
            ec.Lines.Add(new("Të paktën 2Ø14 sipër e poshtë", r.Class == Ductility.DCH ? "EC8 5.5.3.1.3(5)P b" : "praktikë (EC8 DCH 5.5.3.1.3(5)P b)", $"{mn:0} mm²", $"≥ {two14:0} mm²", mn >= two14 - 1, "shto montazh 2Ø14"));
        // EC2 8.2(2): hapësira e lirë ndërmjet shufrave të një shtrese; dy copa që mbivendosen krah njëra-tjetrës numërohen një
        var (gap, gapMin) = xs.Select(x => ClearGap(ln, lng, x, r)).OrderBy(g => g.Gap - g.Min).First();
        if (gap < double.MaxValue)
            ec.Lines.Add(new("Hapësira e lirë ndërmjet shufrave", "EC2 8.2(2)", $"{Math.Max(0, gap):0} mm", $"≥ {gapMin:0} mm", gap >= gapMin - 1, "më pak shufra në shtresë (shtresë e dytë), Ø më i madh ose tra më i gjerë"));
        double asMax = 0.04 * sp.B * sp.H, mx = Math.Max(top.Max(), bot.Max());
        ec.Lines.Add(new("As,max", "EC2 9.2.1.1(3)", $"{mx:0} mm²", $"≤ {asMax:0} mm²", mx <= asMax, "rrit seksionin e trarit"));
        // EC8: në zonat kritike hekuri i shtypur ≥ 0.5 i tërhequri
        for (int j = 0; j < 3; j += 2)
        {
            var sup = j == 0 ? sp.Left : sp.Right;
            if (sup is null || !sup.Critical) continue;
            ec.Lines.Add(new($"As,shtypur ≥ 0.5 As,tërhequr në {imj[j]}", "EC8 5.4.3.1.2(4)", $"{bot[j]:0} / {top[j]:0}", "≥ 0.5",
                bot[j] >= 0.5 * top[j] - 1, $"{imj[j]} poshtë: " + Deficit(0.5 * top[j] - bot[j], mainD)));
            // ρ' = hekuri poshtë: sa më shumë hekur i shtypur, aq më shumë lejohet sipër
            double bd = sp.B * (sp.H - cover - r.StirrupDia - 8), rho = top[j] / bd, rhoM = Eurocode.RhoMax(bot[j] / bd, r.Fck, r.Fyk, r.MuPhi);
            // hekuri i shtypur që mungon: kur nuk nxë në dy shtresa poshtë, ndihmon vetëm seksioni
            double more = (rho - rhoM) * bd; bool roomy = (bot[j] + more) / Urim.Area(mainD) <= 2 * Rules.BeamDetailer.MaxPerLayer(sp.B, cover, r.StirrupDia, mainD, r.MinClearSpacing);
            ec.Lines.Add(new($"ρ sipër ≤ ρmax në {imj[j]}", "EC8 5.4.3.1.2(4)b", $"{100 * rho:0.00}%", $"≤ {100 * rhoM:0.00}%", rho <= rhoM + 5e-5, roomy ? $"{imj[j]} poshtë: " + Deficit(more, mainD) + ", ose rrit seksionin" : $"rrit seksionin e traut: {imj[j]} poshtë do të duheshin edhe {Math.Ceiling(more / Urim.Area(mainD)):0}Ø{mainD}, që nuk nxënë në dy shtresa"));
        }
        // EC2 8.4.4: shufrat sipër që mbarojnë në mbështetje (skaji i linjës, nyja e ndarë)
        foreach (var g in BeamAnchor.Top(ln, sp, own, cover, r).GroupBy(x => x.Left))
        {
            var w = g.MinBy(x => x.Have / x.Need)!;
            ec.Lines.Add(new($"Ankorimi te skaji {imj[g.Key ? 0 : 2]} sipër (Ø{w.Bar.Dia:0}, σsd = {100 * w.Use:0}% fyd, α1 = {w.Alpha1:0.0}; horizontalja × 0.7 + këmba)", r.Class == Ductility.DCH ? "EC2 8.4.4, EC8 5.6.1(3)P" : "EC2 8.4.2, 8.4.4",
                $"{w.Have:0} mm", $"≥ {w.Need:0} mm", w.Ok, $"zgjat këmbën {Num.Up(Math.Max(0, w.Need - w.Have), 50) / 10:0} cm poshtë, përdor Ø më të vogël ose mbështetje më të gjerë"));
        }
        // EC2 9.2.1.4(2), 9.2.1.5: shufrat poshtë që mbarojnë te mbështetja mbajnë forcën e prerjes te faqja dhe, te nyja e tërmetit, gjysmën e hekurit sipër
        foreach (var g in BeamAnchor.Bottom(ln, sp, own, cover, r).GroupBy(x => x.Left))
        {
            var w = g.MinBy(x => x.Have / x.Need)!;
            ec.Lines.Add(new($"Ankorimi poshtë te skaji {imj[g.Key ? 0 : 2]} (Ø{w.Bar.Dia:0}, σsd = {100 * w.Use:0}% fyd, α1 = {w.Alpha1:0.0}; horizontalja + këmba)", r.Class == Ductility.DCH ? "EC2 9.2.1.4, EC8 5.6.1(3)P" : "EC2 9.2.1.4, 8.4.4",
                $"{w.Have:0} mm", $"≥ {w.Need:0} mm", w.Ok, "përdor Ø më të vogël, më shumë shufra poshtë ose mbështetje më të gjerë"));
        }
        // EC8 5.6.2.2(2): Ø i shufrave që kalojnë nëpër nyjen me kolonën. Trarët e themelit llogariten me kapacitetin e kolonave (4.4.2.6) dhe nuk
        // plastifikohen: për ta vlejnë rregullat e EC2 (5.8.1(2)P)
        for (int j = 0; j < 3 && !Rules.BeamDetailer.OnSoil(ln); j += 2)
        {
            var sup = j == 0 ? sp.Left : sp.Right;
            if (sup is null || sup.Kind != SupportKind.Column) continue;
            bool interior = ln.Spans.Count(o => o.Left == sup || o.Right == sup) >= 2;
            double dd = sp.H - cover - r.StirrupDia - 8;
            double rc = bot[j] / (sp.B * dd);
            double rmax = Eurocode.RhoMax(rc, r.Fck, r.Fyk, r.MuPhi);
            // ρ' i anës së shtypur: poshtë kur sipër tërhiqet (momenti negativ te nyja)
            double nud = Beams.NuJoint(p, sup, ln.TopAtSupport(sup), r);
            double dmax = Eurocode.JointBarMax(sup.W, BeamAnchor.In(r, ln, sup).Fck, r.Fyk, r.Class == Ductility.DCH, interior, rc / rmax, nud);
            double dPass = lng.Where(x => x.Part != BeamPart.Side && x.Curve.Min(c => ln.SOf(c)) < sup.S + sup.W / 2 - 1 && x.Curve.Max(c => ln.SOf(c)) > sup.S - sup.W / 2 + 1)
                              .Select(x => x.Dia).DefaultIfEmpty(0).Max();
            if (dPass <= 0) continue;
            // pa forca nga analiza νd merret 0; kur Ø kalon me N nga G, mbetet vërejtje derisa të vijnë forcat
            string nuBy = "";
            if (dPass > dmax + 0.05 && Beams.NuDead(p, sup, ln.TopAtSupport(sup), r) is { } nug)
            {
                double dg = Eurocode.JointBarMax(sup.W, BeamAnchor.In(r, ln, sup).Fck, r.Fyk, r.Class == Ductility.DCH, interior, rc / rmax, nug); if (dPass > dg + 0.05) { (nud, dmax, nuBy) = (nug, dg, " nga G"); goto put; }
                ec.Lines.Add(new($"Ø nëpër nyjen {(sup.Grid.Length > 0 ? sup.Grid : SupportName(p, ln, sup) is { Length: > 0 } an ? an : $"te {imj[j]}")} (hc = {sup.W / 10:0} cm, νd = {nug:0.00} nga G)", "EC8 5.6.2.2(2)", $"Ø{dPass:0}", $"≤ Ø{dg:0.0}",
                    true, "vlerësim me ngarkesën e përhershme; konfirmohet me forcat e MIDAS-it") { Warn = true });
                continue;
            }
            put:
            ec.Lines.Add(new($"Ø nëpër nyjen {(sup.Grid.Length > 0 ? sup.Grid : SupportName(p, ln, sup) is { Length: > 0 } atName ? atName : $"te {imj[j]}")} (hc = {sup.W / 10:0} cm, νd = {nud:0.00}{nuBy})", "EC8 5.6.2.2(2)", $"Ø{dPass:0}", $"≤ Ø{dmax:0.0}",
                dPass <= dmax + 0.05, $"Ø{new[] { 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32, 40 }.LastOrDefault(d => d <= dmax + 0.05, 8)} ose më i vogël, ose kolonë më e thellë / beton më i fortë"));
        }
        // mbivendosjet e copave që takohen në këtë hapësirë (ose mbi mbështetjen e majtë)
        double lapMin = double.MaxValue, lapNeed = 0; bool lapOk = true; int laps = 0;
        var splits = ln.Supports.Where(x => Rules.BeamDetailer.NodeOf(ln, x, cover, -1) == 2 && x.Kind != SupportKind.None
                                            || Rules.BeamDetailer.NodeOf(ln, x, cover, +1) == 2).Where(x => ln.Spans.Any(q => q.Left == x) && ln.Spans.Any(q => q.Right == x))
                               .Select(x => x.S).ToList();
        foreach (var grp in lng.Where(x => x.Part.Length > 0).GroupBy(x => (x.Part, Top: BarDepth(ln, x) > -sp.H / 2)))
        {
            // pjesa kryesore e copës (pa kthimet): kuota në pamjen e shtrirë (hapi duket) dhe largësia nga maja
            var pcs = grp.Select(x => (A: x.Curve.Min(c => ln.SOf(c)), B: x.Curve.Max(c => ln.SOf(c)), x.Dia, Z: BarY(ln, x), D: BarDepth(ln, x)))
                         .Distinct().OrderBy(x => x.A).ToList();
            for (int i = 1; i < pcs.Count; i++)
            {
                double ov = pcs[i - 1].B - pcs[i].A;
                if (ov <= 0) continue;
                // te ndryshimi i lartësisë copat futen në mbështetje në kuota të ndryshme: ankorim, jo mbivendosje
                if (Math.Abs(pcs[i].Z - pcs[i - 1].Z) > 2 * pcs[i].Dia + 10) continue;
                // kryqëzim te nyja e ndarë (thyerje konkave, hap): ankorim lbd, jo mbivendosje
                if (splits.Any(q => q > pcs[i].A + 1 && q < pcs[i - 1].B - 1)) continue;
                double cm = (pcs[i - 1].B + pcs[i].A) / 2;
                if (cm < sp.S0 - (sp.Left?.W ?? 0) / 2 || cm >= sp.S1 - (sp.Right?.W ?? 0) / 2) continue;
                if (grp.Key.Part is not (BeamPart.BotCont or BeamPart.BotLayer2 or BeamPart.TopCont or BeamPart.TopLayer2 or BeamPart.Side) && !BeamPart.IsFit(grp.Key.Part)) continue;
                // EC2 8.4.2(2): ngjitje e dobët sipër; te shufrat anësore vetëm më afër se 30 cm nga faqja e sipërme
                bool poor = grp.Key.Part == BeamPart.Side ? pcs[i].D > -300 : grp.Key.Top;
                double need = r.BeamLap(Math.Max(pcs[i].Dia, pcs[i - 1].Dia), poor, sp.H);
                laps++; lapMin = Math.Min(lapMin, ov); lapNeed = Math.Max(lapNeed, need);
                if (ov < need - 5) lapOk = false;
            }
        }
        if (laps > 0)
            ec.Lines.Add(new("Mbivendosja e copave", "EC2 8.7.3 (α6 = 1.5)", $"{lapMin / 10:0} cm", $"≥ {lapNeed / 10:0} cm", lapOk, "zgjat mbivendosjen"));
        double lmax = lng.Max(x => x.BarLength);
        ec.Lines.Add(new("Gjatësia e copave", "praktikë (shufra 12 m)", $"{lmax / 1000:0.00} m", $"≤ {r.MaxBarLength / 1000:0.00} m", lmax <= r.MaxBarLength + 1, "ndaje copën"));

        if (spSt.Count == 0)
        {
            double clr = sp.Face1 - sp.Face0;
            if (clr < 40)
                ec.Lines.Add(new($"Stafat: drita {clr / 10:0} cm – pa vend për stafë, e mbajnë stafat e nyjes", "EC2 9.2.2, praktikë", "brenda nyjes", "drita < 4 cm", true));
            else ec.Lines.Add(new("Stafat", "EC2 9.2.2", "mungojnë", "stafa të mbyllura", false, "vendos stafa të mbyllura"));
            return ec;
        }
        // stafat me dorë: Ø, forma dhe këmbët mund të ndryshojnë nga zona në zonë
        bool drawn = spSt.Any(BeamHand.Own);
        int dst = (int)(drawn ? spSt.Min(x => x.Dia) : spSt.Max(x => x.Dia));
        double dbl = MainDia(lng);
        var xsS = spSt.Where(x => x.Part != BeamPart.Hanger)
                      .SelectMany(x => Enumerable.Range(0, Math.Max(1, x.Count)).Select(k => Math.Round(ln.SOf(Centroid(x.Curve, x.Offset(k))))))
                      .Distinct().OrderBy(v => v).ToList();
        bool dch = r.Class == Ductility.DCH;
        double lcr = dch ? 1.5 * sp.H : sp.H;
        double sc = dch ? Math.Min(Math.Min(sp.H / 4, 24 * dst), Math.Min(175, 6 * dbl)) : Math.Min(Math.Min(sp.H / 4, 24 * dst), Math.Min(225, 8 * dbl));
        double sn = Math.Min(0.75 * d, 300);
        double cg = 0, ng = 0, eg = 0, first = 0, fed = Math.Clamp(r.BeamDenseFraction, 0, 0.45) * sp.Ln;       // eg: hapi te skajet mbi tra, ku nuk ka zonë kritike por prerja është më e madhja
        if (xsS.Count > 0) first = Math.Max(xsS[0] - sp.Face0, sp.Face1 - xsS[^1]);
        for (int k = 1; k < xsS.Count; k++)
        {
            double g = xsS[k] - xsS[k - 1], m = (xsS[k] + xsS[k - 1]) / 2;
            bool crit = (sp.Left?.Critical == true && m < sp.Face0 + lcr) || (sp.Right?.Critical == true && m > sp.Face1 - lcr);
            if (crit) cg = Math.Max(cg, g); else ng = Math.Max(ng, g);
            if (sp.Left is { Critical: false } && m < sp.Face0 + fed || sp.Right is { Critical: false } && m > sp.Face1 - fed) eg = Math.Max(eg, g);
        }
        if (sp.Left?.Critical == true || sp.Right?.Critical == true)
            ec.Lines.Add(new($"Hapi i stafave në zonën kritike (lcr = {lcr / 10:0} cm)", dch ? "EC8 5.5.3.1.3(6)" : "EC8 5.4.3.1.2(6)",
                $"{cg:0} mm", $"≤ {sc:0} mm", cg <= sc + 5, $"stafa Ø{dst}/{Num.Down(sc, 25) / 10:0.#} në skajet e trarit"));
        ec.Lines.Add(new("Hapi i stafave në mes", "EC2 9.2.2(6)", $"{ng:0} mm", $"≤ {sn:0} mm", ng <= sn + 5, $"stafa Ø{dst}/{Num.Down(sn, 25) / 10:0.#} në mes"));
        ec.Lines.Add(new("Stafa e parë nga faqja", "EC8 5.4.3.1.2(6)", $"{first:0} mm", "≤ 50 mm",
            first <= 55 || xsS.Count == 1 && sp.Face1 - sp.Face0 <= 150, "stafa e parë 5 cm nga faqja e kolonës"));       // drita ≤ 15 cm: një stafë në mes, dy do të ishin ngjitur
        // EC2 9.2.2(8): degët e stafave në gjerësi ≤ 0.75d ≤ 600 mm
        var legV = drawn ? new List<double>() : spSt.Where(x => x.Part == BeamPart.Stirrup && x.Curve.Count >= 4)
                       .SelectMany(x => { var vs = x.Curve.Select(c => ln.VOf(c)).ToList(); return new[] { Math.Round(vs.Min() / 5) * 5, Math.Round(vs.Max() / 5) * 5 }; })
                       .Distinct().OrderBy(v => v).ToList();
        if (legV.Count >= 2)
        {
            double tg = Enumerable.Range(1, legV.Count - 1).Max(k => legV[k] - legV[k - 1]), tLim = Math.Min(0.75 * d, 600);
            ec.Lines.Add(new($"Largësia tërthore e degëve të stafave ({legV.Count} degë)", "EC2 9.2.2(8)", $"{tg:0} mm", $"≤ {tLim:0} mm", tg <= tLim + 5,
                "shto stafë të brendshme (më shumë degë)"));
        }
        if (r.BeamCornerBars) CornerBars(ec, ln, sp, spSt, lng, r);
        // EC2 9.2.2(5): stafat më të pakta, te vendi me më pak këmbë dhe hapin më të madh
        // stafat e një vendi grupohen me largësi, jo me rrumbullakim: te trarët me kënd 1234.96 dhe 1235.04 janë i njëjti vend
        if (drawn) Drawn(ec, ln, sp, q, spSt, lcr, cover, d, new[] { top[0], bot[0], top[2], bot[2] }, r);
        var perPlace = new List<int>(); double lastS = double.MinValue;
        foreach (double v in spSt.Where(x => x.Part == BeamPart.Stirrup).SelectMany(x => Enumerable.Range(0, Math.Max(1, x.Count)).Select(k => ln.SOf(Centroid(x.Curve, x.Offset(k))))).OrderBy(v => v))
        { if (perPlace.Count > 0 && v - lastS < 15) perPlace[^1] += 2; else perPlace.Add(2); lastS = v; }
        if (!drawn && perPlace.Count > 1 && Math.Max(cg, ng) > 0)
        {
            double rw = perPlace.Min() * Urim.Area(dst) / (Math.Max(cg, ng) * sp.B), rmin = Eurocode.RhoWMin(r.Fck, r.Fyk);
            ec.Lines.Add(new("ρw = Asw/(s·bw)", "EC2 9.2.2(5)", $"{100 * rw:0.000}%", $"≥ {100 * rmin:0.000}%", rw >= rmin - 1e-6, "ul hapin e stafave në mes ose shto këmbë"));
        }
        if (!drawn && q is { Known: true, Shear: > 0 })
        {
            int legs = perPlace.Count > 0 ? perPlace.GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key : 2;
            // një stafë e vetme në një hapësirë fare të shkurtër mban gjithë gjatësinë e saj (hapi mes stafave nuk ekziston)
            double smax = Math.Max(cg, ng) > 0 ? Math.Max(cg, ng) : xsS.Count > 0 ? Math.Max(sp.Ln, 50) : 1e9;
            double asw = legs * Urim.Area(dst) / Math.Max(smax, 1) * 1000;
            if (q.F is { } sf)
            {
                // zonat veç: skajet me hapin e dendur, mesi me hapin e vet; prerja është më e madhja e analizës dhe e kapacitetit
                var cap = ForceDesign.Capacity(sp, top[0], bot[0], top[2], bot[2], cover, r); double sEnd = Math.Max(cg, eg) > 0 ? Math.Max(cg, eg) : smax, sMid = ng > 0 ? ng : sEnd, per = legs * Urim.Area(dst) * 1000, vEnd = Math.Max(Math.Max(sf.VI, sf.VJ), Math.Max(cap[0], cap[2])), vMid = Math.Max(sf.VM, cap[1]);
                double rEnd = ForceDesign.VRds(per / sEnd, sp.H, cover, r), rMid = ForceDesign.VRds(per / sMid, sp.H, cover, r), rMax = ForceDesign.VRdMax(sp.B, sp.H, cover, r); string by = Math.Max(cap[0], cap[2]) > Math.Max(sf.VI, sf.VJ) ? $"nga kapaciteti, γRd = {r.GammaRdBeam:0.0}" : q.Est ? "nga ngarkesat" : "nga analiza";
                ec.Lines.Add(new($"Prerja te skajet VEd ≤ VRd,s ({by})", "EC2 6.2.3(3), EC8 5.4.2.2", $"{vEnd:0} kN", $"≤ {rEnd:0} kN", vEnd <= rEnd * 1.005, "stafa më të dendura, Ø më i madh ose më shumë këmbë")); ec.Bars(vEnd / Math.Max(rEnd, 1), "V te skajet");
                ec.Lines.Add(new("Prerja në mes VEd ≤ VRd,s", "EC2 6.2.3(3)", $"{vMid:0} kN", $"≤ {rMid:0} kN", vMid <= rMid * 1.005, "ul hapin e stafave në mes")); ec.Bars(vMid / Math.Max(rMid, 1), "V në mes");
                double v = Math.Max(vEnd, vMid); ec.Lines.Add(new("Shtypja e betonit nga prerja VEd ≤ VRd,max", "EC2 6.2.3(3)", $"{v:0} kN", $"≤ {rMax:0} kN", v <= rMax, "rrit gjerësinë ose lartësinë e traut")); ec.Uses(v / Math.Max(rMax, 1), "V");
                if (BeamTorsion.Of(sp, cover, r) is { } tor) Torsion(ec, tor, vEnd, per / sEnd, vMid, per / sMid, legs, smax, rMax, BeamTorsion.SideGap(ln, sp, own), sp, cover, r);
            }
            else { ec.Lines.Add(new("Asw/s (MIDAS)", "MIDAS / EC2 6.2.3", $"{asw:0} mm²/m", $"≥ {q.Shear:0} mm²/m", asw >= q.Shear - 1, "ul hapin e stafave ose rrit Ø")); ec.Bars(q.Shear / Math.Max(asw, 1), "V"); }
        }
        if (!drawn && q.F is null && perPlace.Count > 0) CapacityShear(ec, sp, perPlace.GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key * Urim.Area(dst) / Math.Max(Math.Max(cg, ng), 1) * 1000, new[] { top[0], bot[0], top[2], bot[2] }, cover, r);
        Planted(ec, ln, sp, r, all, xsS, sc, dst, d);
        if (ec.Use > 1 && ec.Status == Status.Ok) ec.Use = 1;       // mban me hekur të shtypur
        return ec;
    }

    /// <summary>
    /// Përdredhja mbi TRd,c bashkë me prerjen (EC2 6.3.2, 9.2.3): stafat te skajet dhe në mes, betoni i shtypur, hapi dhe shufrat në faqet anësore.
    /// Hekuri gjatësor Asl është brenda As,nev sipër dhe poshtë, përgjysmë secila.
    /// </summary>
    static void Torsion(ElementCheck ec, BeamTorsion.Need t, double vEnd, double aEnd, double vMid, double aMid, int legs, double step, double vMax, double side, BeamSpan sp, double cover, Urim r)
    {
        double nEnd = ForceDesign.Asw(vEnd, sp.H, cover, r) + legs * t.Leg, nMid = ForceDesign.Asw(vMid, sp.H, cover, r) + legs * t.Leg, use = t.T / t.TRdMax + Math.Max(vEnd, vMid) / Math.Max(vMax, 1); string from = $"TEd = {t.T:0.#} > TRd,c = {t.TRdc:0.#} kNm";
        ec.Lines.Add(new($"Përdredhja + prerja te skajet, stafat ({from})", "EC2 6.3.2(2), 6.2.3(3)", $"{aEnd:0} mm²/m", $"≥ {nEnd:0} mm²/m", aEnd >= nEnd * 0.995, "stafa më të dendura, Ø më i madh ose trau më i gjerë")); ec.Bars(nEnd / Math.Max(aEnd, 1), "V + T te skajet");
        ec.Lines.Add(new("Përdredhja + prerja në mes, stafat", "EC2 6.3.2(2), 6.2.3(3)", $"{aMid:0} mm²/m", $"≥ {nMid:0} mm²/m", aMid >= nMid * 0.995, "ul hapin e stafave në mes")); ec.Bars(nMid / Math.Max(aMid, 1), "V + T në mes");
        ec.Lines.Add(new($"Përdredhja, betoni: TEd/TRd,max + VEd/VRd,max (TRd,max = {t.TRdMax:0} kNm)", "EC2 6.3.2(4)", $"{use:0.00}", "≤ 1", use <= 1, "rrit gjerësinë ose lartësinë e traut")); ec.Uses(use, "T + V");
        ec.Lines.Add(new($"Përdredhja: hapi i stafave dhe shufrat anash (Asl = {t.Asl:0} mm², përgjysmë te As sipër e poshtë)", "EC2 9.2.3(3), (4)", $"stafa {step:0} mm, shufrat {side:0} mm", $"≤ {t.Step:0} mm, ≤ 350 mm", step <= t.Step + 5 && side <= 355, side > 355 ? "shto shufra në faqet anësore" : "ul hapin e stafave"));
    }

    /// <summary>
    /// Trau pa forca nga analiza: prerja nga kapaciteti (EC8 5.4.2.2) me hekurin e vendosur kundrejt stafave dhe betonit. Pjesa e ngarkesave nuk dihet
    /// dhe rreshti e thotë, që gjelbërimi të mos lexohet si kontroll i plotë.
    /// </summary>
    static void CapacityShear(ElementCheck ec, BeamSpan sp, double asw, double[] ends, double cover, Urim r)
    {
        double v = ForceDesign.Capacity(sp, ends[0], ends[1], ends[2], ends[3], cover, r).Max(); if (v <= 0) return;
        double vs = ForceDesign.VRds(asw, sp.H, cover, r), vm = ForceDesign.VRdMax(sp.B, sp.H, cover, r);
        ec.Lines.Add(new($"Prerja nga kapaciteti γRd·ΣMRb/lcl (lcl = {sp.Ln / 1000:0.00} m; pa prerjen e ngarkesave: forcat mungojnë)", "EC8 5.4.2.2, 5.5.2.1", $"{v:0} kN", $"≤ {Math.Min(vs, vm):0} kN", v <= Math.Min(vs, vm) * 1.005, v > vm ? "rrit gjerësinë ose lartësinë e traut (VRd,max)" : "stafa më të dendura, Ø më i madh ose më shumë këmbë")); ec.Bars(v / Math.Max(vs, 1), "V nga kapaciteti");
    }

    /// <summary>
    /// Stafat me dorë të hapësirës: çdo vend ka stafat e veta (Ø, forma, këmbët), prandaj Asw/s matet vend pas vendi – këmbët që kalojnë
    /// mesin e lartësisë, të pjerrëtat me sin α (EC2 6.2.3(4)) – dhe zona kërkon stafë të mbyllur (EC8 5.4.3.1.2(6)).
    /// </summary>
    static void Drawn(ElementCheck ec, BeamLine ln, BeamSpan sp, SpanReq q, List<RebarSet> st, double lcr, double cover, double d, double[] ends, Urim r)
    {
        var at = new List<(double S, double A, bool Closed, List<double> V)>();
        foreach (var x in st.Where(x => x.Part == BeamPart.Stirrup))
        {
            var sec = x.Curve.Select(c => new P2(ln.VOf(c), ln.ZRel(c))).ToList(); if (sec.Count > 3 && (sec[0] - sec[^1]).Len < 1) sec.RemoveAt(sec.Count - 1);
            var legs = BeamHand.Legs(sec, sp.H); double a = legs.Sum(l => l.K) * Urim.Area(x.Dia); double s0 = ln.SOf(x.Curve[0]);
            for (int k = 0; k < Math.Max(1, x.Count); k++) at.Add((ln.SOf(x.Curve[0] + x.Offset(k)), a, sec.Count > 2, legs.Select(l => l.V).ToList()));
        }
        var pl = new List<(double S, double A, bool Closed, List<double> V)>();
        foreach (var x in at.OrderBy(x => x.S))
            if (pl.Count > 0 && x.S - pl[^1].S < 15) pl[^1] = (pl[^1].S, pl[^1].A + x.A, pl[^1].Closed || x.Closed, pl[^1].V.Concat(x.V).ToList()); else pl.Add(x);
        if (pl.Count == 0) return;
        int open = pl.Count(x => !x.Closed);
        ec.Lines.Add(new("Stafë e mbyllur në çdo vend", "EC8 5.4.3.1.2(6), EC2 9.2.2(3)", open == 0 ? $"{pl.Count} vende" : $"{open} vende pa stafë të mbyllur", "të gjitha", open == 0, "vendos stafën e jashtme të mbyllur; C-të dhe rombi vetëm si shtesë"));
        // EC2 9.2.2(8): vendi me hapësirën më të madhe mes këmbëve
        double Gap(List<double> v) { var o = v.Append(-sp.B / 2 + cover).Append(sp.B / 2 - cover).OrderBy(x => x).ToList(); return Enumerable.Range(1, o.Count - 1).Max(k => o[k] - o[k - 1]); }
        double tg = pl.Max(x => Gap(x.V)), tLim = Math.Min(0.75 * d, 600); int few = pl.Min(x => x.V.Count);
        ec.Lines.Add(new($"Largësia tërthore e degëve të stafave ({few} degë)", "EC2 9.2.2(8)", $"{tg:0} mm", $"≤ {tLim:0} mm", tg <= tLim + 5, "shto stafë të brendshme (më shumë degë)"));
        // Asw/s e çdo hapi: vendi më i dobët i dy skajeve të tij
        double dense = Math.Clamp(r.BeamDenseFraction, 0, 0.45) * sp.Ln, end = double.MaxValue, mid = double.MaxValue;
        void Put(double s, double v) { if (sp.Left is not null && s < sp.Face0 + dense || sp.Right is not null && s > sp.Face1 - dense) end = Math.Min(end, v); else mid = Math.Min(mid, v); }
        for (int k = 1; k < pl.Count; k++) { double g = Math.Max(pl[k].S - pl[k - 1].S, 1); Put((pl[k].S + pl[k - 1].S) / 2, Math.Min(pl[k].A, pl[k - 1].A) / g * 1000); }
        if (pl.Count == 1) mid = pl[0].A / Math.Max(sp.Ln, 1) * 1000;
        double all = Math.Min(end, mid); if (end == double.MaxValue) end = all; if (mid == double.MaxValue) mid = all;
        double rw = all / 1000 / sp.B, rmin = Eurocode.RhoWMin(r.Fck, r.Fyk);
        ec.Lines.Add(new("ρw = Asw/(s·bw)", "EC2 9.2.2(5)", $"{100 * rw:0.000}%", $"≥ {100 * rmin:0.000}%", rw >= rmin - 1e-6, "ul hapin e stafave në mes ose shto këmbë"));
        if (q.F is null) CapacityShear(ec, sp, all, ends, cover, r);
        if (q is not { Known: true, Shear: > 0 }) return;
        if (q.F is { } sf)
        {
            var cap = ForceDesign.Capacity(sp, ends[0], ends[1], ends[2], ends[3], cover, r); double vEnd = Math.Max(Math.Max(sf.VI, sf.VJ), Math.Max(cap[0], cap[2])), vMid = Math.Max(sf.VM, cap[1]);
            double rEnd = ForceDesign.VRds(end, sp.H, cover, r), rMid = ForceDesign.VRds(mid, sp.H, cover, r), rMax = ForceDesign.VRdMax(sp.B, sp.H, cover, r); string by = Math.Max(cap[0], cap[2]) > Math.Max(sf.VI, sf.VJ) ? $"nga kapaciteti, γRd = {r.GammaRdBeam:0.0}" : q.Est ? "nga ngarkesat" : "nga analiza";
            ec.Lines.Add(new($"Prerja te skajet VEd ≤ VRd,s ({by})", "EC2 6.2.3(3), EC8 5.4.2.2", $"{vEnd:0} kN", $"≤ {rEnd:0} kN", vEnd <= rEnd * 1.005, "stafa më të dendura, Ø më i madh ose më shumë këmbë")); ec.Bars(vEnd / Math.Max(rEnd, 1), "V te skajet");
            ec.Lines.Add(new("Prerja në mes VEd ≤ VRd,s", "EC2 6.2.3(3)", $"{vMid:0} kN", $"≤ {rMid:0} kN", vMid <= rMid * 1.005, "ul hapin e stafave në mes")); ec.Bars(vMid / Math.Max(rMid, 1), "V në mes");
            double v = Math.Max(vEnd, vMid); ec.Lines.Add(new("Shtypja e betonit nga prerja VEd ≤ VRd,max", "EC2 6.2.3(3)", $"{v:0} kN", $"≤ {rMax:0} kN", v <= rMax, "rrit gjerësinë ose lartësinë e traut")); ec.Uses(v / Math.Max(rMax, 1), "V");
            if (BeamTorsion.Of(sp, cover, r) is { } tor) Torsion(ec, tor, vEnd, end, vMid, mid, few, pl.Count > 1 ? Enumerable.Range(1, pl.Count - 1).Max(k => pl[k].S - pl[k - 1].S) : sp.Ln, rMax, BeamTorsion.SideGap(ln, sp, ln.Rebar.Where(x => !BeamPart.IsStirrup(x.Part) && !Foreign(ln, sp, x, cover))), sp, cover, r);
        }
        else { ec.Lines.Add(new("Asw/s (MIDAS)", "MIDAS / EC2 6.2.3", $"{all:0} mm²/m", $"≥ {q.Shear:0} mm²/m", all >= q.Shear - 1, "ul hapin e stafave ose rrit Ø")); ec.Bars(q.Shear / Math.Max(all, 1), "V"); }
    }

    /// <summary>
    /// EC2 8.5(1): brenda çdo këndi dhe grepi të stafës ka një shufër gjatësore. Shikohen stafa e parë, e mesit dhe e fundit e çdo bashkësie;
    /// copa që mbivendoset krah fqinjes ose mbi të e ka shufrën deri një Ø më larg këndit.
    /// </summary>
    static void CornerBars(ElementCheck ec, BeamLine ln, BeamSpan sp, List<RebarSet> st, List<RebarSet> lng, Urim r)
    {
        int all = 0, bare = 0; var where = new SortedSet<string>();
        foreach (var x in st.Where(x => x.Part == BeamPart.Stirrup && x.Shape is not ("rreth" or "spirale") && x.Curve.Count is >= 2 and <= 9))
            foreach (int k in new[] { 0, (Math.Max(1, x.Count) - 1) / 2, Math.Max(1, x.Count) - 1 }.Distinct())
            {
                double s = ln.SOf(Centroid(x.Curve, x.Offset(k))); var bars = BarsIn(ln, lng, s);
                foreach (var q in x.Curve.Select(c => c + x.Offset(k)).Select(c => new P2(ln.VOf(c), ln.ZRel(c))).Aggregate(new List<P2>(), (l, c) => { if (l.All(o => (o - c).Len > 3)) l.Add(c); return l; }))
                {
                    all++; if (bars.Any(b => (new P2(b.V, b.Z) - q).Len <= 0.71 * (b.D + x.Dia) + Math.Max(b.D, 20) + 5)) continue;
                    bare++; where.Add(q.Y > -sp.H / 2 ? "sipër" : "poshtë");
                }
            }
        if (all > 0)
            ec.Lines.Add(new("Një shufër në çdo kënd të stafës", "EC2 8.5(1)", bare == 0 ? "po" : $"mungon te {bare} nga {all} kënde, {string.Join(" dhe ", where.Reverse())}", "", bare == 0,
                $"shto shufra montimi Ø{Math.Max(12, r.BeamFitDia)} te këndet e stafave të brendshme, ose zhvendos këmbët te shufrat"));
    }

    /// <summary>Shufrat që kalojnë prerjen s, në koordinatat e prerjes; stafa e skajit të lirë rri deri 3 cm para kthesës së shufrës.</summary>
    internal static List<(double V, double Z, double D)> BarsIn(BeamLine ln, List<RebarSet> lng, double s)
    {
        var res = new List<(double V, double Z, double D)>();
        foreach (var x in lng)
            for (int i = 0; i < Math.Max(1, x.Count); i++)
                for (int j = 0; j + 1 < x.Curve.Count; j++)
                {
                    var a = x.Curve[j] + x.Offset(i); var b = x.Curve[j + 1] + x.Offset(i); double sa = ln.SOf(a), sb = ln.SOf(b);
                    if (Math.Abs(sb - sa) < 1 || s < Math.Min(sa, sb) - 30 || s > Math.Max(sa, sb) + 30) continue;
                    var q = a + (b - a) * Math.Clamp((s - sa) / (sb - sa), 0, 1); res.Add((ln.VOf(q), ln.ZRel(q), x.Dia)); break;
                }
        return res;
    }

    /// <summary>Hapësira e lirë më e vogël ndërmjet shufrave gjatësore të së njëjtës shtresë në prerjen s (pa hekurin anësor), dhe kufiri i saj.</summary>
    internal static (double Gap, double Min) ClearGap(BeamLine ln, List<RebarSet> lng, double s, Urim r)
    {
        var at = new List<(double V, double Z, double D, int Set)>();
        for (int k = 0; k < lng.Count; k++)
        {
            var x = lng[k]; if (x.Part == BeamPart.Side) continue;
            for (int i = 0; i < Math.Max(1, x.Count); i++)
                for (int j = 0; j + 1 < x.Curve.Count; j++)
                {
                    var a = x.Curve[j] + x.Offset(i); var b = x.Curve[j + 1] + x.Offset(i); double sa = ln.SOf(a), sb = ln.SOf(b);
                    if (Math.Abs(sb - sa) < 1 || s < Math.Min(sa, sb) || s > Math.Max(sa, sb)) continue;
                    var q = a + (b - a) * ((s - sa) / (sb - sa)); at.Add((ln.VOf(q), ln.ZRel(q), x.Dia, k)); break;
                }
        }
        double gap = double.MaxValue, min = r.MinClearSpacing;
        foreach (var layer in at.OrderBy(q => q.Z).Aggregate(new List<List<(double V, double Z, double D, int Set)>>(), (acc, q) => { if (acc.Count > 0 && q.Z - acc[^1][^1].Z < 12) acc[^1].Add(q); else acc.Add(new() { q }); return acc; }))
        {
            var keep = new List<(double V, double Z, double D, int Set)>();
            foreach (var q in layer.OrderBy(q => q.V)) if (!keep.Any(o => o.Set != q.Set && Math.Abs(o.V - q.V) <= (o.D + q.D) / 2 + 3)) keep.Add(q);
            for (int i = 1; i < keep.Count; i++)
            {
                double g = keep[i].V - keep[i - 1].V - (keep[i].D + keep[i - 1].D) / 2, m = Math.Max(Math.Max(keep[i].D, keep[i - 1].D), r.MinClearSpacing);
                if (g - m < gap - min) { gap = g; min = m; }
            }
        }
        return (gap, min);
    }

    /// <summary>
    /// Kolona / muri që mbillet mbi hapësirë: stafa të dendura nën të (±2h, EC8 5.4.3.1.2(2)), pa mbivendosje të shufrave kryesore nën të,
    /// trau më i gjerë se elementi, prerja nga NEd kur MIDAS s'jep Asw, dhe shënimi i parregullsisë (EC8 4.2.3.3).
    /// </summary>
    static void Planted(ElementCheck ec, BeamLine ln, BeamSpan sp, Urim r, List<RebarSet> all, List<double> xsS, double sc, int dst, double d)
    {
        foreach (var pz in ln.Planted.Where(z => z.S > sp.Face0 && z.S < sp.Face1))
        {
            string who = $"{pz.Kind} {pz.Label}";
            double reach = Eurocode.PlantedReach(sp.H), a0 = Math.Max(pz.S0 - reach, sp.Face0), b0 = Math.Min(pz.S1 + reach, sp.Face1);
            var inz = xsS.Where(x => x >= a0 - sc - 1 && x <= b0 + sc + 1).ToList();
            double gk = inz.Count < 2 ? b0 - a0 : Enumerable.Range(1, inz.Count - 1).Max(k => inz[k] - inz[k - 1]);
            ec.Lines.Add(new($"Stafa të dendura nën {who} (gjatësia e tij + 2h nga secila anë)", "EC8 5.4.3.1.2(2), EC2 9.2.2", $"{gk:0} mm", $"≤ {sc:0} mm",
                gk <= sc + 5, $"stafa Ø{dst}/{Num.Down(sc, 25) / 10:0.#} nën {pz.KindAcc} dhe {reach / 10:0} cm nga secila anë"));
            // skajet e copave kryesore nën elementin (jashtë zonave të mbështetjeve); muri i gjatë: vetëm poshtë
            bool AtSupport(double x) => ln.Supports.Any(z => z.Kind != SupportKind.Knee && x > z.Lo - 2 * sp.H && x < z.Hi + 2 * sp.H);
            // fundi i traut (konsola me mur në skaj): shufra mbaron ose kthehet aty, nuk mbivendoset
            bool AtEnd(double x) => x < ln.Spans[0].S0 + 150 || x > ln.Spans[^1].S1 - 150;
            int ends = all.Where(x => x.Part is BeamPart.BotCont or BeamPart.BotLayer2 || (!pz.Wall && x.Part is BeamPart.TopCont or BeamPart.TopLayer2))
                          .SelectMany(x => new[] { ln.SOf(x.Curve[0]), ln.SOf(x.Curve[^1]) })
                          .Count(x => x > pz.S0 - 50 && x < pz.S1 + 50 && !AtSupport(x) && !AtEnd(x));
            ec.Lines.Add(new($"Pa mbivendosje të shufrave kryesore nën {who}", "EC2 8.7.2(2), praktika", ends == 0 ? "asnjë" : $"{ends} skaje", "asnjë",
                ends == 0, $"zhvendos mbivendosjen jashtë {pz.KindGen}"));
            ec.Lines.Add(new($"Gjerësia e traut nën {who}", "EC8 4.2.3.3, praktika", $"bw = {sp.B:0} mm", $"≥ {pz.T:0} mm", sp.B >= pz.T - 1,
                $"zgjero traun sa {pz.Kind} ose vendos {pz.KindAcc} brenda traut"));
            if (!pz.Wall)
            {
                // EC8 5.4.1.2.5(2)P: pa jashtëqendërsi dhe të paktën dy mbështetje të drejtpërdrejta (toleranca 2 cm e modelit)
                double ex = Math.Abs(ln.VOf(pz.E.P1.Z <= pz.E.P2.Z ? pz.E.P1 : pz.E.P2));
                ec.Lines.Add(new($"Aksi i kolonës {pz.Label} mbi aksin e traut", "EC8 5.4.1.2.5(2)P a", $"e = {ex:0} mm", "0 (± 20 mm)", ex <= 20, "zhvendos kolonën ose traun që akset të bien mbi njëri-tjetrin"));
                int direct = ln.Supports.Count(x => x.Kind is SupportKind.Column or SupportKind.Wall);
                ec.Lines.Add(new($"Mbështetje të drejtpërdrejta të traut nën {who}", "EC8 5.4.1.2.5(2)P b", $"{direct}", "≥ 2 kolona ose mure", direct >= 2, "trau që mban kolonë mbështetet vetë mbi kolona ose mure, jo mbi trarë"));
            }
            if (!(sp.Req is { Known: true, Shear: > 0 }) && pz.N > 0)
            {
                // degët: lakët (bashkësitë) që kalojnë mesin e elementit
                int loops = all.Count(x => x.Part == BeamPart.Stirrup && ln.SOf(Centroid(x.Curve, x.Offset(0))) is var c0
                                           && Math.Min(c0, c0 + ln.Run(x)) <= pz.S + 1 && Math.Max(c0, c0 + ln.Run(x)) >= pz.S - 1);
                int legs = 2 * Math.Max(1, loops);
                double v = PlantedShear(sp, pz), need = v * 1000 / (0.9 * d * r.Fyk / 1.15);
                double asw = legs * Urim.Area(dst) / Math.Max(gk, 1) * 1000;
                ec.Lines.Add(new($"Asw/s nga NEd = {pz.N:0} kN {(pz.Wall ? "i" : "e")} {pz.KindGen} (VEd = {v:0} kN, cotθ = 1)", "EC2 6.2.3", $"{asw:0} mm²/m", $"≥ {need * 1000:0} mm²/m",
                    asw >= need * 1000 - 1, "dendëso stafat nën element ose shto degë"));
            }
            ec.Lines.Add(new(pz.Wall ? "Muri mbi tra: vetëm mur që nuk mban tërmetin; muri sizmik nuk mbështetet mbi tra ose soletë"
                                     : "Kolona mbi tra: parregullsi në lartësi – trau dhe mbështetjet marrin NEd me kapacitet",
                pz.Wall ? "EC8 5.4.1.2.5(1)P, EC8 4.2.3.3" : "EC8 4.2.3.3, EC8 4.4.2.3", "shënim", "projekti", true, ""));
        }
    }

    /// <summary>
    /// Emri i mbështetjes së trarit: aksi tërthor kur mbështetja rri mbi të (≤ 10 cm nga qendra, ose aksi është i saj dhe
    /// asnjë mbështetje tjetër s'është më afër atij aksi); përndryshe aksi më i afërt + largësia në m: "5+0.55", "B−1.20".
    /// </summary>
    internal static string SupportName(VkProject p, BeamLine ln, BeamSupport x)
    {
        string best = ""; double bestS = double.MaxValue, off = 0;
        foreach (var g in p.Grids)
        {
            var gd = g.B - g.A; if (gd.Len < 1) continue;
            double den = ln.U.Cross(gd.Unit);
            if (Math.Abs(den) < 0.3) continue;
            double s = (g.A - ln.A).Cross(gd.Unit) / den;
            if (Math.Abs(s - x.S) < Math.Abs(bestS)) { bestS = s - x.S; best = g.Name; off = x.S - s; }
        }
        if (best.Length == 0) return x.Grid;
        bool own = Math.Abs(off) <= 100 || (x.Grid == best && !ln.Supports.Any(z => z != x && z.Kind != SupportKind.Knee && z.Grid == best && Math.Abs(z.S - (x.S - off)) < Math.Abs(off)));
        if (own) return best;
        if (Math.Abs(off) > 3000) return x.Grid;
        return $"{best}{(off > 0 ? "+" : "−")}{Math.Abs(off) / 1000:0.00}";
    }

    /// <summary>VEd në hapësirë nga ngarkesa e përqendruar NEd (tra i thjeshtë): pjesa më e madhe e reaksioneve.</summary>
    internal static double PlantedShear(BeamSpan sp, Planted pz)
    {
        double L = Math.Max(sp.Ln, 1), a = Math.Clamp(pz.S - sp.Face0, 0, L);
        return pz.N * Math.Max(a, L - a) / L;
    }

    // =============================================================== muret

    /// <summary>Kontrolli i një kati të murit mbi strukturën e lexuar një herë (dritarja "Armimi").</summary>
    internal static List<ElementCheck> WallStorey(VkProject p, WallStorey st, Urim r, Walls.Result res)
    {
        r = r.For(p.Info); var ends = new WallEndChecks(p, r, res); var src = st.Els.FirstOrDefault(x => x.Rebar.Count > 0);
        return st.Els.Select(w => { var ec = Wall(p, w, r, w.Rebar.Count > 0 ? w : src ?? w, ends.Columns(w)); ec.Lines.AddRange(ends.Of(w, ec.AsProv, ec.AsFace, ec.AsHor)); ends.Uses(w, ec); return ec; }).ToList();
    }

    static ElementCheck Wall(VkProject p, Element e, Urim r, Element src, List<(P2 A, P2 B)> cols)
    {
        r = r.Of(e); var a = e.P1.XY; var b = e.P2.XY;
        var ec = new ElementCheck
        {
            Cat = Cat.Wall, Mark = e.Mark.Length > 0 ? e.Mark : e.Type, Where = $"{GridRef.Label(p, a)} – {GridRef.Label(p, b)}",
            Level = e.BaseLevel.Length > 0 ? e.BaseLevel : p.LevelAt(e.P1.Z, e.P1.XY, 150)?.Name ?? Num.Level(e.P1.Z),
            Section = $"t={e.B / 10:0}", At = (a + b) * 0.5,
        };
        ec.Ids.Add(e.Id);
        double t = e.B;
        double vmin = 0.002 * t * 1000, hminAbs = 0.001 * t * 1000;
        // vetëm rrjeta (vertikalet dhe horizontalet e trupit); arkitrat, kapëset, L-të dhe shufrat e hapjeve jo
        var mesh = src.Rebar.Where(x => x.Part.Length > 0 ? WallPart.IsMesh(x.Part) : x.Shape is not ("stafe" or "C" or "kapak" or "rreth" or "spirale")).ToList();
        // vertikalet në grupe kalojnë katet: merren të gjitha copat e murit që presin mesin e katit
        string? tag = src.Rebar.Select(x => x.Partition).FirstOrDefault(x => x.StartsWith(WallDetailer.Tag));
        var hz = src.Rebar.Where(x => WallPart.IsHor(x.Part)).ToList();
        List<RebarSet>? cut = null;
        if (tag is not null && hz.Count > 0)
        {
            double z0 = hz.Min(x => x.Curve.Min(q => q.Z)), z1 = hz.Max(x => x.Curve.Max(q => q.Z) + x.Dist.Z), zm = (z0 + z1) / 2;
            mesh.RemoveAll(x => WallPart.IsVertical(x.Part));
            cut = p.Of(Cat.Wall).SelectMany(o => o.Rebar)
                .Where(x => x.Partition == tag && WallPart.IsVertical(x.Part) && x.Curve.Min(q => q.Z) < zm && x.Curve.Max(q => q.Z) > zm).ToList();
            mesh.AddRange(cut);
        }
        var n0 = (b - a).Unit.Perp; var axis = CurveAxis.Of(e);
        // vendi në mur: u përgjatë boshtit (edhe me hark), v nga faqja
        P2 Local(P2 q) => axis?.Local(q) ?? new P2((q - a).Dot((b - a).Unit), (q - a).Dot(n0));
        var grp = Meshes(mesh.Where(x => x.Part != WallPart.HorHoop), x =>
        {
            var dir = MainDir(x.Curve);
            string kind = Math.Abs(dir.Z) > 0.7 ? "V" : "H";
            // faqja: mesi i segmentit më të gjatë (U-ja e horizontaleve fillon nga faqja tjetër)
            int i = Enumerable.Range(1, x.Curve.Count - 1).OrderByDescending(j => (x.Curve[j] - x.Curve[j - 1]).Len).First();
            var mid = ((x.Curve[i] + x.Curve[i - 1]) * 0.5).XY;
            string side = Local(mid).Y >= 0 ? "+" : "-";
            return kind + side;
        });
        // stafa e mbyllur e horizontaleve (stili VAEKU) jep një shufër në secilën faqe
        foreach (var kv in Meshes(mesh.Where(x => x.Part == WallPart.HorHoop), _ => "H"))
            foreach (var k in new[] { "H+", "H-" })
                if (!grp.TryGetValue(k, out var cur) || kv.Value.As < cur.As) grp[k] = kv.Value;
        // muret e armuara nga programi: As dhe hapi i vërtetë i trupit nga pozitat e shufrave që presin mesin e katit
        var holes = src.Openings.Count > 0 ? src.Openings : e.Openings; bool stubs = false;
        if (cut is { Count: > 0 })
        {
            // shtyllëzat pranë dyerve (≤ 4·t, pa vertikale trupi) janë kolona: As mbi gjatësinë e plotë, stafat në vend të horizontaleve
            var doors = holes.Where(o => o.Sill < 50).ToList(); double solid = doors.Count > 0 ? e.PlanLength - doors.Sum(o => o.Width) : 0, zb = Math.Min(e.P1.Z, e.P2.Z);
            stubs = doors.Count > 0 && !cut.Any(x => x.Part == WallPart.Vert) && !hz.Any(x => x.Curve.Min(q => q.Z) < zb + doors.Min(o => o.Head) - 100);
            foreach (var f in new[] { "+", "-" })
                if (WebMesh(cut, Local, f == "+" ? 1 : -1, holes.Count > 0, solid, cols.Select(c => (Local(c.A).X, Local(c.B).X)).Select(c => (Math.Min(c.Item1, c.Item2), Math.Max(c.Item1, c.Item2))).ToList()) is { } wm) grp["V" + f] = wm;
        }
        if (grp.Count == 0)
        {
            // cep muri që bie brenda një tjetri: rrjeta s'ka ku të hyjë, duhet ndrequr modeli dhe jo hekuri
            if (FreeWall(p, e) is { } fw && fw.Free < 2 * t)
            {
                ec.Lines.Add(new("Gjatësia e lirë e murit", "", $"{fw.Free / 10:0} cm", $"≥ {2 * t / 10:0} cm", false,
                    $"muri bie brenda një muri tjetër (MUR {fw.Other.B / 10:0}) dhe jashtë tij mbetet pak: zgjate, ose fshije nëse është pjesë e qoshes"));
                return ec;
            }
            ec.Lines.Add(new("Rrjeta vertikale + horizontale", "EC2 9.6.2 / 9.6.3", "mungon", $"Asv ≥ {vmin:0} mm²/m", false,
                $"duhet në çdo faqe ≥ {Mesh(vmin / 2, Math.Min(3 * t, 400))} vertikal dhe {Mesh(Math.Max(hminAbs, 0.25 * vmin) / 2, 400)} horizontal"));
            return ec;
        }
        ec.HasRebar = true;
        ec.Origin = Origin(src.Rebar);
        double asv = grp.Where(g => g.Key[0] == 'V').Sum(g => g.Value.As), ash = grp.Where(g => g.Key[0] == 'H').Sum(g => g.Value.As);
        double sv = grp.Where(g => g.Key[0] == 'V').Select(g => g.Value.S).DefaultIfEmpty(0).Max();
        double sh = grp.Where(g => g.Key[0] == 'H').Select(g => g.Value.S).DefaultIfEmpty(0).Max();
        ec.AsProv = asv; ec.AsHor = ash; if (grp.Any(g => g.Key[0] == 'V')) ec.AsFace = (grp.TryGetValue("V+", out var vp) ? vp.As : 0, grp.TryGetValue("V-", out var vm) ? vm.As : 0);
        ec.Provided = string.Join(" | ", grp.OrderBy(g => g.Key).Select(g => $"{(g.Key[0] == 'V' ? "vert" : "hor")}{g.Key[1]} {g.Value.Text}"));
        int faces = grp.Keys.Count(k => k[0] == 'V');
        ec.Lines.Add(new("Rrjetë në të dy faqet", "EC2 9.6.2 / praktika", faces.ToString(), "2", faces >= 2 || t < 160, "vendos rrjetën edhe në faqen tjetër"));
        // muri i hollë me mbulesë të madhe (nga dheu): mes shufrave të brendshme të dy rrjetave duhet të kalojë betoni
        var inner = mesh.Where(x => x.Part != WallPart.HorHoop && x.Curve.Count > 1).Select(x =>
        {
            int i = Enumerable.Range(1, x.Curve.Count - 1).OrderByDescending(j => (x.Curve[j] - x.Curve[j - 1]).Len).First(); return (V: (Local(x.Curve[i].XY).Y + Local(x.Curve[i - 1].XY).Y) / 2, D: (double)x.Dia);
        }).ToList();
        if (inner.Any(q => q.V > 0) && inner.Any(q => q.V < 0))
        {
            double gap = inner.Where(q => q.V > 0).Min(q => q.V - q.D / 2) - inner.Where(q => q.V < 0).Max(q => q.V + q.D / 2), min = Math.Max(r.MinClearSpacing, inner.Max(q => q.D));
            if (gap < min - 1) ec.Lines.Add(new("Vendi mes dy rrjetave", "EC2 8.2(2)", $"{Math.Max(0, gap):0} mm", $"≥ {min:0} mm", false, $"muri {t / 10:0} cm është i hollë për dy rrjeta me këtë mbulesë: duhet ≥ {Num.Up(t + min - gap, 50) / 10:0} cm"));
        }
        ec.Lines.Add(new("ρv vertikal", "EC2 9.6.2(1)", $"{100 * asv / (t * 1000):0.00}%", "0.20% – 4%", asv >= vmin - 1 && asv <= 0.04 * t * 1000,
            asv > 0.04 * t * 1000 ? "hekuri vertikal kalon 4% të seksionit: zmadho trashësinë e murit" : $"vertikal: duhen {vmin:0} mm²/m (p.sh. {Mesh(vmin / 2, Math.Min(3 * t, 400))} në çdo faqe)"));
        // DCH: të dyja rrjetat ≤ min(250, 25Ø)
        double dw = mesh.Select(x => x.Dia).DefaultIfEmpty(10).Min(); bool hs = r.Class == Ductility.DCH;
        double lv = hs ? WallDesign.BodyMax(t, r.Class, dw) : Math.Min(3 * t, 400), lh = hs ? Math.Min(250, 25 * dw) : 400;
        if (stubs)
        {
            double dl = cut!.Where(x => WallPart.IsVertical(x.Part)).Select(x => x.Dia).DefaultIfEmpty(16).Min(), lim = Math.Min(Math.Min(20 * dl, t), 400);
            // hapi më i madh ndërmjet stafave të së njëjtës shtyllëz
            double gap = src.Rebar.Where(x => x.Part == WallPart.Hoop).GroupBy(x => (Math.Round(x.Curve.Min(q => q.X) / 20), Math.Round(x.Curve.Min(q => q.Y) / 20), Math.Round(x.Curve.Max(q => q.X) / 20)))
                .Select(g => g.SelectMany(x => Enumerable.Range(0, Math.Max(1, x.Count)).Select(k => x.Curve[0].Z + x.Offset(k).Z)).OrderBy(z => z).ToList())
                .Where(z => z.Count > 1).Select(z => z.Zip(z.Skip(1), (u, v) => v - u).Max()).DefaultIfEmpty(0).Max();
            ec.Lines.Add(new("Shtyllëzat pranë derës (≤ 4t, si kolonë): stafat e mbyllura", "EC2 9.6.1(1), 9.5.3(3)", gap > 0 ? $"{gap:0} mm" : "mungojnë", $"≤ {lim:0} mm", gap > 0 && gap <= lim + 5, "dendëso stafat e shtyllëzave"));
        }
        else
        {
            ec.Lines.Add(new("Hapi vertikal", hs ? "EC8 5.5.3.4.5(15)" : "EC2 9.6.2(3)", $"{sv:0} mm", $"≤ {lv:0} mm", sv <= lv + 5, "ul hapin vertikal"));
            double hneed = Math.Max(0.25 * asv, hs ? vmin : hminAbs);      // DCH: ρh ≥ 0.2 %, si vertikalet
            // pjesët e murit që janë krejt koloncina: edhe krahët e stafave në të dyja faqet janë hekur horizontal
            if (cut is { Count: > 0 } && !cut.Any(x => x.Part == WallPart.Vert || x.Part == WallPart.Starter && x.Group == 3) && src.Rebar.Where(x => x.Part == WallPart.Hoop && x.Count > 1 && x.Spacing > 0).ToList() is { Count: > 0 } legs)
                ash += legs.Min(x => 2 * Urim.Area(x.Dia) * 1000 / x.Spacing);
            ec.Lines.Add(new("Asw horizontal", hs ? "EC8 5.5.3.4.5(13)" : "EC2 9.6.3(1)", $"{ash:0} mm²/m", $"≥ {hneed:0} mm²/m", ash >= hneed - 1,
                $"horizontal: duhen {hneed:0} mm²/m (p.sh. {Mesh(hneed / 2, 400)} në çdo faqe)"));
            ec.Lines.Add(new("Hapi horizontal", hs ? "EC8 5.5.3.4.5(15)" : "EC2 9.6.3(2)", $"{sh:0} mm", $"≤ {lh:0} mm", sh <= lh + 5, "ul hapin horizontal"));
        }
        // muri që mbillet mbi tra: ankerat zbresin në tra deri te hekuri poshtë (lbd brenda stafave të traut)
        double zw = Math.Min(e.P1.Z, e.P2.Z); var mw = (a + b) * 0.5;
        bool below = p.Of(Cat.Wall).Any(o => o != e && Math.Abs(Math.Min(o.P1.Z, o.P2.Z) + o.H - zw) < 100 && Columns.DistToSeg(mw, o.P1.XY, o.P2.XY) <= o.B / 2 + 50)
                     || p.Of(Cat.Foundation).Any(f => f.Outline.Count >= 3 && Math.Abs(f.Outline.Max(q => q.Z) - zw) <= 200 && Columns.Inside(f.Outline, mw));
        if (!below && Beams.CarrierBeam(p, a, b, zw) is { } cb)
        {
            double top = Math.Max(cb.P1.Z, cb.P2.Z);
            var an = e.Rebar.Where(x => x.Part == WallPart.Starter).ToList();
            double dA = an.Select(x => x.Dia).DefaultIfEmpty(12).Max(), need = r.Of(new[] { e, cb }).Anchorage(dA);
            double anc = an.Count > 0 ? an.Min(x => LengthBelow(x.Curve, top)) : 0;
            ec.Lines.Add(new($"Ankerat në traun {(cb.Mark.Length > 0 ? cb.Mark + " " : "")}{cb.B / 10:0}x{cb.H / 10:0} (muri mbi tra)", "EC2 8.4.4, EC2 9.2.5",
                $"{anc:0} mm", $"≥ {need:0} mm", anc >= need - 10, $"zgjat ankerat deri te hekuri poshtë i traut ose rrit lartësinë e traut (lbd = {need:0} mm)"));
        }
        return ec;
    }

    // =============================================================== soletat dhe themelet

    /// <summary>Themeli mbi të cilin nuk qëndron asnjë kolonë a mur (kolona u fshi ose u zhvendos).</summary>
    static bool Alone(VkProject p, Element e)
    {
        if (e.Outline.Count < 3) return false; var face = e.Outline.Select(q => q.XY).ToList(); double top = e.Outline.Max(q => q.Z);
        return !p.Elements.Any(o => o.Cat is Cat.Column or Cat.Wall && o.Role.Length == 0 && Math.Abs(Math.Min(o.P1.Z, o.P2.Z) - top) <= 600
            && Enumerable.Range(0, o.Cat == Cat.Wall ? 11 : 1).Any(i => { var q = o.P1.XY + (o.P2.XY - o.P1.XY) * (i / 10.0); return Geo.Inside(face, q) || Geo.DistToPoly(face, q) <= o.B / 2; }));
    }

    /// <summary>Sa gjatësi muri mbetet jashtë mureve të tjerë të të njëjtit kat, dhe cili e mbulon më shumë; null kur nuk e mbulon asnjë.</summary>
    static (double Free, Element Other)? FreeWall(VkProject p, Element e)
    {
        P2 a = e.P1.XY, b = e.P2.XY; double len = (b - a).Len, z0 = Math.Min(e.P1.Z, e.P2.Z), z1 = z0 + e.H; if (len < 1) return null;
        var n = (b - a).Unit.Perp; const int N = 40, M = 5; int free = 0; var by = new Dictionary<Element, int>();
        var near = p.Of(Cat.Wall).Where(o => o != e && Math.Min(z1, Math.Min(o.P1.Z, o.P2.Z) + o.H) - Math.Max(z0, Math.Min(o.P1.Z, o.P2.Z)) > 0.3 * e.H).ToList();
        for (int i = 0; i < N; i++)
            for (int k = 0; k < M; k++)
            {
                var q = a + (b - a) * ((i + 0.5) / N) + n * (e.B * ((k + 0.5) / M - 0.5));
                if (near.FirstOrDefault(o => Columns.DistToSeg(q, o.P1.XY, o.P2.XY) < o.B / 2) is { } o1) by[o1] = by.GetValueOrDefault(o1) + 1; else free++;
            }
        return by.Count == 0 ? null : (len * free / (N * M), by.MaxBy(x => x.Value).Key);
    }

    /// <summary>Koka që nuk ka më asnjë pilotë poshtë, në një projekt me pilota (u zhvendos ose pilota u fshi).</summary>
    static bool NoPiles(VkProject p, Element e) => !PileDesign.IsCap(e) && CapName.IsMatch(e.Type) && p.Elements.Any(PileDesign.IsPile);
    static readonly System.Text.RegularExpressions.Regex CapName = new(@"KOK[EË]\b|PILE\s*CAP", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static CheckLine PilesLost() => new("Pilotat nën kokë", "", "mungojnë", "", false, "ktheje kokën mbi pilotat e saj, vër pilota nën të ose fshije (pa pilota llogaritet si themel mbi tokë)");

    static CheckLine NoColumn() => new("Kolona ose muri mbi themelin", "", "mungon", "", false, "vër kolonën mbi të ose fshije themelin");

    internal static ElementCheck Panel(VkProject p, Element e, Urim r, bool foundation)
    {
        r = r.Of(e); double zt = e.Outline.Count > 0 ? e.Outline[0].Z : e.P1.Z;
        var box = Box.Empty; foreach (var q in e.Outline) box.Add(q.XY);
        var at = e.Outline.Count > 0 ? new P2((box.MinX + box.MaxX) / 2, (box.MinY + box.MaxY) / 2) : e.P1.XY;
        var ec = new ElementCheck
        {
            Cat = foundation ? Cat.Foundation : Cat.Slab, Mark = e.Mark.Length > 0 ? e.Mark : e.Type,
            Where = GridRef.Label(p, at, 1e9), Level = p.LevelAt(zt, at, 700)?.Name ?? Num.Level(zt),
            Section = (foundation && Drawing.PlanSheet.KindOf(e) == Drawing.SlabKind.Pit ? "gropë ashensori " : "") + $"h={e.B / 10:0}", At = at,
        };
        ec.Ids.Add(e.Id);
        double h = e.B > 0 ? e.B : (foundation ? r.DefaultFoundation : r.DefaultSlab);
        double cover = foundation ? p.Info.CoverFoundation : p.Info.CoverSlab;
        double d = h - cover - 12;
        double asMin = Eurocode.AsMinFlexure(1000, d, r.Fck, r.Fyk);
        double sMain = Math.Min(3 * h, 400), sSec = Math.Min(3.5 * h, 450);
        // vetëm rrjeta (vertikalet dhe horizontalet e trupit); arkitrat, kapëset, L-të dhe shufrat e hapjeve jo
        var grp = Meshes(e.Rebar.Where(x => x.Part.Length > 0 ? WallPart.IsMesh(x.Part) : x.Shape is not ("stafe" or "C" or "kapak" or "rreth" or "spirale")), x =>
        {
            var dir = MainDir(x.Curve);
            string dd = Math.Abs(dir.X) >= Math.Abs(dir.Y) ? "X" : "Y";
            string layer = x.Curve.Average(q => q.Z) > zt - h / 2 ? "sipër" : "poshtë";
            return layer + " " + dd;
        });
        if (grp.Count == 0)
        {
            if (!foundation && Vk.Core.Edit.SlabTypes.NotDesigned(Drawing.PlanSheet.KindOf(e)) is { } why)
            {
                ec.Lines.Add(new("Armimi i kësaj solete", "", "nuk llogaritet nga programi", "", false, why)); return ec;
            }
            // themeli i mbetur vetëm: kolona u fshi ose u zhvendos
            if (foundation && Alone(p, e)) { ec.Lines.Add(NoColumn()); return ec; }
            // koka pa pilotat e saj: nuk njihet si kokë dhe nuk armohet
            if (foundation && NoPiles(p, e)) { ec.Lines.Add(PilesLost()); return ec; }
            ec.Lines.Add(new("Rrjeta e poshtme X/Y" + (foundation ? " dhe e sipërme" : ""), "EC2 9.3.1.1", "mungon", $"As ≥ {asMin:0} mm²/m", false,
                $"duhet rrjetë ≥ {Mesh(asMin, sMain)} në X dhe Y{(foundation ? ", poshtë dhe sipër" : " poshtë")}"));
            return ec;
        }
        ec.HasRebar = true;
        ec.Origin = Origin(e.Rebar);
        ec.Provided = string.Join(" | ", grp.OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Value.Text}"));
        var need = foundation ? new[] { "poshtë X", "poshtë Y", "sipër X", "sipër Y" } : new[] { "poshtë X", "poshtë Y" };
        var reqB = e.Req?.AsBot; var reqT = e.Req?.AsTop;
        foreach (var k in need)
        {
            grp.TryGetValue(k, out var m);
            double asP = m?.As ?? 0;
            double asR = asMin;
            int ix = k.EndsWith("X") ? 0 : 1;
            if (k.StartsWith("poshtë") && reqB is { Length: >= 2 }) asR = Math.Max(asR, reqB[ix]);
            if (k.StartsWith("sipër") && reqT is { Length: >= 2 }) asR = Math.Max(asR, reqT[ix]);
            ec.Lines.Add(new($"As {k}", "EC2 9.3.1.1" + (asR > asMin ? " / MIDAS" : ""), $"{asP:0} mm²/m", $"≥ {asR:0} mm²/m", asP >= asR - 1,
                $"{k}: duhen {asR:0} mm²/m (p.sh. {Mesh(asR, sMain)})"));
        }
        foreach (var g in grp)
        {
            bool main = g.Key.EndsWith(grp.Where(x => x.Key.StartsWith(g.Key[..g.Key.IndexOf(' ')])).OrderByDescending(x => x.Value.As).First().Key[^1..]);
            double lim = main ? sMain : sSec;
            ec.Lines.Add(new($"Hapi {g.Key}", "EC2 9.3.1.1(3)", $"{g.Value.S:0} mm", $"≤ {lim:0} mm", g.Value.S <= lim + 5, $"{g.Key}: ul hapin në ≤ {lim:0} mm"));
        }
        return ec;
    }

    // =============================================================== ndihmëse

    sealed record MeshInfo(double As, double S, string Text);

    /// <summary>Rrjetat sipas grupit (drejtimi/faqja): merret bashkësia më e dobët e çdo grupi (As/m minimal).</summary>
    /// <summary>
    /// Rrjeta vertikale e një faqeje nga pozitat e shufrave në prerjen e mesit të katit: As/m e trupit (shufrat jashtë elementeve
    /// skajore me gjerësinë që u takon) dhe hapi më i madh. Boshllëku mbi 60 cm në mur me hapje është dera, jo hapi.
    /// </summary>
    /// <param name="solid">Gjatësia pa dyert (0 = pa dyer): kur s'ka asnjë vertikale trupi, As shpërndahet mbi të.</param>
    /// <param name="cols">Kolonat që muri takon (shtrirja përgjatë murit): aty hekurin e ka kolona, hapi matet deri te faqja e saj.</param>
    static MeshInfo? WebMesh(IEnumerable<RebarSet> cut, Func<P2, P2> local, int face, bool openings, double solid, List<(double A, double B)> cols)
    {
        var at = new SortedDictionary<long, (double Dia, bool Web)>();
        foreach (var x in cut)
            for (int k = 0; k < Math.Max(1, x.Count); k++)
            {
                int i = Enumerable.Range(1, x.Curve.Count - 1).OrderByDescending(j => (x.Curve[j] - x.Curve[j - 1]).Len).First();
                var q = local(x.CurveAt(k)[i].XY);
                if ((q.Y >= 0 ? 1 : -1) != face) continue;
                bool web = x.Part == WallPart.Vert || x.Part == WallPart.Starter && x.Group == 3;
                long key = (long)Math.Round(q.X);
                at[key] = at.TryGetValue(key, out var o) ? (Math.Max(o.Dia, x.Dia), o.Web && web) : (x.Dia, web);
            }
        var l = at.ToList();
        if (l.Count < 2) return null;
        bool body = l.Any(x => x.Value.Web);
        if (!body) l = l.Select(x => KeyValuePair.Create(x.Key, (x.Value.Dia, true))).ToList();
        // nga shufra i te fqinja j; kur ndërmjet është një kolonë, shufra mbulon murin deri te faqja e saj (dyfishi i largësisë)
        double Gap(int i, int j)
        {
            double a = Math.Min(l[i].Key, l[j].Key), b = Math.Max(l[i].Key, l[j].Key), g = b - a;
            var mid = cols.Where(c => c.A > a - 1 && c.B < b + 1).ToList();
            if (mid.Count > 0) return 2 * (j > i ? mid.Min(c => c.A) - a : b - mid.Max(c => c.B));
            return openings && g > 600 ? 0 : g;
        }
        double asSum = 0, w = 0, s = 0;
        for (int i = 0; i < l.Count; i++)
        {
            if (!l[i].Value.Web) continue;
            double g0 = i > 0 ? Gap(i, i - 1) : 0, g1 = i + 1 < l.Count ? Gap(i, i + 1) : 0;
            asSum += Urim.Area(l[i].Value.Dia); w += (g0 + g1) / 2; s = Math.Max(s, Math.Max(g0, g1));
        }
        if (w <= 0) return null;
        double dia = l.Where(x => x.Value.Web).Max(x => x.Value.Dia);
        if (!body && solid > 0) return new MeshInfo(asSum * 1000 / solid, s, $"{l.Count}Ø{dia:0}");
        return new MeshInfo(asSum * 1000 / w, s, $"Ø{dia:0}/{s / 10:0.#}");
    }

    static Dictionary<string, MeshInfo> Meshes(IEnumerable<RebarSet> sets, Func<RebarSet, string> key)
    {
        var res = new Dictionary<string, MeshInfo>();
        foreach (var x in sets)
        {
            if (x.Curve.Count < 2) continue;
            double s = SpacingOf(x);
            if (s <= 0) continue;
            double asm = Urim.Area(x.Dia) * 1000 / s;
            var k = key(x);
            var mi = new MeshInfo(asm, s, $"Ø{x.Dia:0}/{s / 10:0.#}");
            if (!res.TryGetValue(k, out var cur) || asm < cur.As) res[k] = mi;
        }
        return res;
    }

    /// <summary>
    /// As sipër/poshtë që kalon prerjen x të trarit. Copat vazhduese të së njëjtës pjesë (PV, SV) që mbivendosen në prerje
    /// numërohen një herë (merret copa më e madhe): në mbivendosje forca kalon nga njëra te tjetra, nuk mblidhet. Bashkësitë e së njëjtës
    /// copë (e njëjta shtrirje) mblidhen, edhe kur te muri i pjerrët a te kolona e rrumbullakët secila mbaron pak më tutje se tjetra.
    /// </summary>
    public static (double Top, double Bot, List<double> TopD, List<double> BotD) AsAcross(IEnumerable<RebarSet> lng, P2 a, P2 u, double x, double zc, double zMin = double.MinValue)
    {
        var parts = new List<(string Part, double From, double To, double Top, double Bot)>();
        double top = 0, bot = 0;
        var topD = new List<double>(); var botD = new List<double>();
        foreach (var z in lng)
        {
            double at = 0, ab = 0; var dt = new List<double>(); var db = new List<double>();
            for (int k = 0; k < Math.Max(1, z.Count); k++)
            {
                var cz = CrossZ(z.Curve, z.Offset(k), a, u, x);
                if (cz is null || cz < zMin) continue;
                if (cz > zc) { at += Urim.Area(z.Dia); dt.Add(z.Dia); } else { ab += Urim.Area(z.Dia); db.Add(z.Dia); }
            }
            if (z.Part is BeamPart.BotCont or BeamPart.BotLayer2 or BeamPart.TopCont or BeamPart.TopLayer2 || BeamPart.IsFit(z.Part))
            {
                double f = z.Curve.Min(q => (q.XY - a).Dot(u)), t = z.Curve.Max(q => (q.XY - a).Dot(u));
                int i = parts.FindIndex(o => o.Part == z.Part && BeamCurve.Together(o.From, o.To, f, t));
                if (i < 0) parts.Add((z.Part, f, t, at, ab)); else parts[i] = parts[i] with { Top = parts[i].Top + at, Bot = parts[i].Bot + ab };
            }
            else { top += at; bot += ab; }
            topD.AddRange(dt); botD.AddRange(db);
        }
        foreach (var g in parts.GroupBy(o => o.Part)) { top += g.Max(o => o.Top); bot += g.Max(o => o.Bot); }
        return (top, bot, topD, botD);
    }

    static double SpacingOf(RebarSet x) =>
        x.Spacing > 0 ? x.Spacing : x.Count > 1 ? x.Dist.Len / (x.Count - 1) : 0;

    static P3 MainDir(List<P3> c)
    {
        P3 best = new(1, 0, 0); double bl = 0;
        for (int i = 1; i < c.Count; i++)
        {
            var d = c[i] - c[i - 1]; double l = d.Len;
            if (l > bl) { bl = l; best = d * (1 / l); }
        }
        return best;
    }

    /// <summary>Largësia nga maja e trarit (pingul me aksin, ≤ 0) e segmentit më të gjatë të shufrës.</summary>
    internal static double BarDepth(BeamLine ln, RebarSet x)
    {
        var c = x.Curve;
        if (c.Count < 2) return ln.ZRel(c[0]);
        int best = 1;
        for (int i = 2; i < c.Count; i++) if ((c[i] - c[i - 1]).Len > (c[best] - c[best - 1]).Len) best = i;
        return Math.Round(ln.ZRel((c[best] + c[best - 1]) * 0.5), 1);
    }

    /// <summary>Kuota në pamjen e shtrirë e segmentit më të gjatë të shufrës (shkallëzimet e trarit duken).</summary>
    internal static double BarY(BeamLine ln, RebarSet x)
    {
        var c = x.Curve;
        if (c.Count < 2) return ln.YOf(c[0]);
        int best = 1;
        for (int i = 2; i < c.Count; i++) if ((c[i] - c[i - 1]).Len > (c[best] - c[best - 1]).Len) best = i;
        return Math.Round(ln.YOf((c[best] + c[best - 1]) * 0.5), 1);
    }

    /// <summary>
    /// Shufra e pjesës fqinje që kalon nyjen e ndarë të hapësirës (hap, thyerje konkave) dhe ankorohet brenda saj: pjesa e saj në
    /// këtë anë të nyjes është më e shkurtër se në anën tjetër.
    /// </summary>
    /// <summary>As e vendosur te dy skajet e hapësirës (sipër/poshtë I, sipër/poshtë J), aty ku e lexon kontrolli: me të llogaritet prerja nga kapaciteti.</summary>
    internal static (double TopI, double BotI, double TopJ, double BotJ) EndSteel(BeamLine ln, BeamSpan sp, double cover)
    {
        var own = ln.Rebar.Where(x => x.Shape is not ("stafe" or "C" or "kapak" or "rreth" or "spirale") && x.Part != BeamPart.Side && AlongAxis(x, ln.U) >= 0.5 && !Foreign(ln, sp, x, cover)).ToList(); double off = Math.Min(0.1 * sp.Ln, 500), hv = sp.H / sp.Cos;
        (double T, double B) At(double s) { double z = sp.TopAt(s); var x = AsAcross(own, ln.A, ln.U, sp.Plane(s, 0).X, z - hv / 2, z - hv - 1); return (x.Top, x.Bot); }
        var (i, j) = (At(sp.Face0 + off), At(sp.Face1 - off)); return (i.T, i.B, j.T, j.B);
    }
    internal static bool Foreign(BeamLine ln, BeamSpan sp, RebarSet x, double cover)
    {
        if (ln.Flat && ln.Spans.All(q => Math.Abs(q.H - sp.H) < 20)) return false;
        int face = BarDepth(ln, x) > -sp.H / 2 ? -1 : +1;
        if (x.Part is not BeamPart.Side)
        {
            // shufra e faqes: e kësaj hapësire vetëm kur brenda saj rri te faqja (sipër/poshtë) e hapësirës;
            // shufrat e pjesës fqinje (hap, konsol në kuotë tjetër, kryqëzim te thyerja) që hyjnë brenda kafazit nuk numërohen
            var loc = x.Curve.Select(q => sp.Loc(ln.PlanOf(q), q.Z)).ToList();
            bool top = BeamPart.IsTop(x.Part);
            double band = cover + 10 + 1.5 * x.Dia + 60;
            // shufra që është kryesisht në këtë hapësirë mund të jetë edhe në shtresën e tretë (tra balancues me shumë hekur)
            double In(BeamSpan q) => Math.Min(q.S1, x.Curve.Max(ln.SOf)) - Math.Max(q.S0, x.Curve.Min(ln.SOf));
            if (ln.Spans.All(q => q == sp || In(q) <= In(sp))) band += x.Dia + Math.Max(x.Dia, 25);
            double lo = Math.Max(sp.S0, loc.Min(q => q.S)), hi = Math.Min(sp.S1, loc.Max(q => q.S));
            if (hi - lo > 50)
            {
                int n = 0, at = 0;
                for (double t = lo + 12.5; t < hi; t += 25)
                {
                    double best = double.MaxValue;
                    for (int i = 1; i < loc.Count; i++)
                    {
                        var (s0, z0) = loc[i - 1]; var (s1, z1) = loc[i];
                        if (Math.Abs(s1 - s0) < 1 || t < Math.Min(s0, s1) || t > Math.Max(s0, s1)) continue;
                        double z = z0 + (z1 - z0) * (t - s0) / (s1 - s0);
                        best = Math.Min(best, top ? Math.Max(0, -z - band) : Math.Max(0, z + sp.H - band));
                    }
                    if (best == double.MaxValue) continue;
                    n++; if (best < 1) at++;
                }
                if (n > 0) return at < 0.5 * n;
            }
        }
        double a = x.Curve.Min(c => ln.SOf(c)), b = x.Curve.Max(c => ln.SOf(c));
        foreach (var (n, side) in new[] { (sp.Left, -1), (sp.Right, +1) })
        {
            if (n is null || n.S <= a + 1 || n.S >= b - 1) continue;
            if (Rules.BeamDetailer.NodeOf(ln, n, cover, face) != 2) continue;
            double inside = side < 0 ? b - n.S : n.S - a, outside = side < 0 ? n.S - a : b - n.S;
            if (inside < outside) return true;
        }
        return false;
    }

    internal static double AlongAxisOf(RebarSet x, P2 u) => AlongAxis(x, u);
    internal static double? CrossZOf(List<P3> c, P3 o, P2 a, P2 u, double x) => CrossZ(c, o, a, u, x);

    static double AlongAxis(RebarSet x, P2 u)
    {
        double tot = x.CurveLength; if (tot < 1) return 0;
        double s = 0, on = 0, off = 0;
        for (int i = 1; i < x.Curve.Count; i++)
        {
            var d = x.Curve[i] - x.Curve[i - 1]; double l = Math.Abs(d.XY.Dot(u)); s += l;
            if (l >= 0.7 * d.Len) on = Math.Max(on, l); else off = Math.Max(off, d.Len);
        }
        // shufra e shkurtër me dy këmbë (konsola 60–70 cm): këmbët bashkë janë më të gjata se pjesa përgjatë, por ajo mbetet gjatësore
        return on > off ? Math.Max(0.5, s / tot) : s / tot;
    }

    /// <summary>Kuota z ku shufra (e zhvendosur me o) pret rrafshin pingul me aksin në largësinë x.</summary>
    static double? CrossZ(List<P3> c, P3 o, P2 a, P2 u, double x)
    {
        for (int i = 1; i < c.Count; i++)
        {
            var p0 = c[i - 1] + o; var p1 = c[i] + o;
            double t0 = (p0.XY - a).Dot(u) - x, t1 = (p1.XY - a).Dot(u) - x;
            if (t0 * t1 > 0 || Math.Abs(t1 - t0) < 1e-6) continue;
            double t = t0 / (t0 - t1);
            return p0.Z + (p1.Z - p0.Z) * t;
        }
        return null;
    }

    static P3 Centroid(List<P3> c, P3 o)
    {
        double x = 0, y = 0, z = 0; int n = c.Count > 1 && (c[0] - c[^1]).Len < 1 ? c.Count - 1 : c.Count;
        for (int i = 0; i < n; i++) { x += c[i].X; y += c[i].Y; z += c[i].Z; }
        return new P3(x / n + o.X, y / n + o.Y, z / n + o.Z);
    }

    static P2 Sub(this P3 p, P2 a) => new(p.X - a.X, p.Y - a.Y);

    static double LengthBelow(List<P3> c, double z) => Clip(c, z, below: true);
    static double LengthAbove(List<P3> c, double z) => Clip(c, z, below: false);

    static double Clip(List<P3> c, double z, bool below)
    {
        double s = 0;
        for (int i = 1; i < c.Count; i++)
        {
            var p0 = c[i - 1]; var p1 = c[i];
            double l = (p1 - p0).Len;
            if (l < 1e-9) continue;
            double a0 = below ? z - p0.Z : p0.Z - z, a1 = below ? z - p1.Z : p1.Z - z;   // > 0 → brenda
            if (a0 >= 0 && a1 >= 0) s += l;
            else if (a0 > 0 || a1 > 0) s += l * Math.Max(a0, a1) / Math.Abs(a1 - a0);
        }
        return s;
    }

    static double Perim(List<P3> c) { double s = 0; for (int i = 1; i < c.Count; i++) s += (c[i] - c[i - 1]).Len; return s; }

    static double Area2(List<P2> pts)
    {
        double a = 0; for (int i = 0; i < pts.Count; i++) { var p = pts[i]; var q = pts[(i + 1) % pts.Count]; a += p.X * q.Y - q.X * p.Y; }
        return Math.Abs(a) / 2;
    }

    /// <summary>Stafat që përfshijnë kuotën z (në koordinata lokale u, v).</summary>
    static List<List<P2>> HoopsAt(ColumnStack s, Storey st, double z)
    {
        var sets = st.Stirrups.Where(x => x.Curve.Count >= 4 || x.Shape == "C").ToList();
        // stafat e zonës ku bie prerja; ndërmjet dy zonave (ose kur stafa e brendshme është një Ø më lart) merret zona më e afërt
        double Off(RebarSet x) { double z0 = x.Curve.Min(q => q.Z); return Math.Max(0, Math.Max(z0 - z, z - z0 - x.Dist.Z)); }
        double near = sets.Select(Off).DefaultIfEmpty(0).Min();
        var inZ = sets.Where(x => Off(x) <= near + 1 || near <= 1 && Off(x) <= 3 * x.Dia || near > 1 && Off(x) <= near + 3 * x.Dia).ToList();
        return inZ.Select(x => x.Curve.Select(q => s.Local(q)).Select(q => new P2(q.X, q.Y)).ToList()).ToList();
    }

    /// <summary>Numri i krahëve të stafave paralel me v (forV) ose me u.</summary>
    static double Legs(List<List<P2>> hoops, bool forV)
    {
        double n = 0;
        foreach (var h in hoops)
            for (int i = 1; i < h.Count; i++)
            {
                var d = h[i] - h[i - 1]; if (d.Len < 1) continue;
                n += Math.Abs(forV ? d.Y : d.X) / d.Len;
            }
        return n;   // stafa drejtkëndëshe: 2 krahë në çdo drejtim
    }

    static string Origin(IEnumerable<RebarSet> sets)
    {
        var o = sets.Select(x => x.Origin).ToList();
        if (o.Any(x => x == "dore")) return "dorë";
        if (o.Count > 0 && o.All(x => x == "auto")) return "auto";
        return "revit";
    }

    /// <summary>"mungojnë 412 mm² ≈ 2Ø18".</summary>
    public static string Deficit(double need, int d)
    {
        if (need <= 0) return "";
        int n = (int)Math.Ceiling(need / Urim.Area(d) - 1e-9);
        return $"mungojnë {need:0} mm² ≈ {n}Ø{d}";
    }

    static string Describe(IEnumerable<double> dias)
    {
        var g = dias.GroupBy(x => x).OrderByDescending(x => x.Key).Select(x => $"{x.Count()}Ø{x.Key:0}").ToList();
        return g.Count == 0 ? "—" : string.Join(" + ", g);
    }

    static string StirrupText(Storey st)
    {
        var zs = Columns.StirrupZones(st);
        if (zs.Count == 0) return "";
        var d = zs.Max(z => z.Dia);
        var sp = zs.Select(z => z.S).Distinct().OrderBy(x => x).Select(x => $"{x / 10:0.#}");
        return $" + Ø{d:0}/{string.Join("/", sp)}";
    }

    static string BeamStirrupText(List<RebarSet> st, P2 a, P2 u)
    {
        st = st.Where(x => x.Part != BeamPart.Hanger).ToList();
        if (st.Count == 0) return "";
        // hapi nominal i zonës (Ø8/20) nga komenti i pluginit "z{hapësira}:{zona}:{hapi}"
        static double Nominal(RebarSet x) => x.Comment.StartsWith("z") && x.Comment.Split(':') is { Length: 3 } c && double.TryParse(c[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : SpacingOf(x);
        var sp = st.Select(Nominal).Where(x => x > 0).Distinct().OrderBy(x => x).Select(x => $"{x / 10:0.#}");
        return $", Ø{st.Max(x => x.Dia):0}/{string.Join("/", sp)}";
    }

    static string Bars(double need, int[] dias)
    {
        foreach (var d in dias)
        {
            int n = Math.Max(2, (int)Math.Ceiling(need / Urim.Area(d) - 1e-9));
            if (n <= 5) return $"{n}Ø{d}";
        }
        int dm = dias.Max();
        return $"{Math.Max(2, (int)Math.Ceiling(need / Urim.Area(dm)))}Ø{dm}";
    }

    /// <summary>Rrjeta më e thjeshtë Ø/hap (cm) që jep As/m ≥ need me hap ≤ sMax.</summary>
    public static string Mesh(double need, double sMax)
    {
        foreach (var d in new[] { 8, 10, 12, 14, 16, 18, 20 })
            for (double s = Num.Down(Math.Min(sMax, 250), 25); s >= 100; s -= 25)
                if (Urim.Area(d) * 1000 / s >= need - 1) return $"Ø{d}/{s / 10:0.#}";
        return $"Ø20/10";
    }

    // =============================================================== raporti

    /// <summary>Sa elemente nuk kanë forca nga analiza dhe me çfarë u kontrolluan: "kalon" pa forca nuk do të thotë se mban ngarkesën.</summary>
    public static string NoForces(VkProject p, List<ElementCheck> list)
    {
        bool Has(ElementCheck e, string t) => e.Lines.Any(l => l.Name == "Forcat e traut" && l.Value.StartsWith(t));
        int est = list.Count(e => Has(e, "vlerësim")), min = list.Count(e => Has(e, "mungojnë")), col = p.Of(Cat.Column).Count(e => !PileDesign.IsPile(e) && e.Req is not { NEd: > 0 }), wall = p.Of(Cat.Wall).Count(e => !WallStrength.Known(p, e));
        var t = new List<string>(); if (est > 0) t.Add($"{est} trarë me vlerësim nga ngarkesat vertikale (pa tërmet)"); if (min > 0) t.Add($"{min} trarë vetëm me hekurin minimal"); if (col > 0) t.Add($"{col} pjesë kolonash vetëm me minimumet dhe zbritjen e ngarkesave");
        if (wall > 0) t.Add($"{wall} pjesë muresh pa përkuljen dhe prerjen e tërmetit (minimumet, ngujimi dhe νd nga ngarkesat)");
        int slab = p.Elements.Count(e => e.Cat is Cat.Slab or Cat.Foundation && SlabChecks.Designed(e) && p.Results?.Slabs.ContainsKey(e.Id) != true); if (slab > 0) t.Add($"{slab} soleta dhe radierë me llogaritjen e programit nga ngarkesat vertikale (pa tërmet)");
        return t.Count == 0 ? "" : "Pa forca nga analiza: " + string.Join(", ", t) + ". Kontrolli i tyre është i përkohshëm derisa të vijnë forcat e MIDAS-it.";
    }

    public static string Report(List<ElementCheck> list, string note = "")
    {
        var sb = new StringBuilder();
        sb.AppendLine("KONTROLLI I ARMIMIT (EC2 / EC8 / MIDAS)"); if (note.Length > 0) sb.AppendLine(note);
        sb.AppendLine($"Gjithsej {list.Count}: {list.Count(x => x.Status == Status.Ok)} kalojnë, {list.Count(x => x.Status == Status.Fail)} nuk kalojnë, {list.Count(x => x.Status == Status.NoRebar)} pa armim.");
        foreach (var g in list.GroupBy(x => x.CatName))
        {
            sb.AppendLine().AppendLine($"== {g.Key.ToUpperInvariant()} ==");
            foreach (var e in g)
            {
                sb.AppendLine($"[{e.Verdict}] {e.Mark} {e.Where} {e.Level} {e.Section}  {e.Provided}  ({e.Origin})");
                sb.AppendLine($"    → {e.Need}");
                foreach (var l in e.Lines.Where(l => !l.Ok))
                    sb.AppendLine($"    ✗ {l.Full}");
                foreach (var l in e.Lines.Where(l => l.Ok && l.Warn && !l.Name.StartsWith("Forcat", StringComparison.Ordinal)))
                    sb.AppendLine($"    ! {l.Full} {l.Hint}");
            }
        }
        return sb.ToString();
    }

    public static string Csv(List<ElementCheck> list)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Elementi;Marka;Akset;Kati;Seksioni;Vendosur;As,nev;As,vend;Statusi;Duhet;Burimi");
        foreach (var e in list)
            sb.AppendLine(string.Join(";", e.CatName, e.Mark, e.Where, e.Level, e.Section, e.Provided, $"{e.AsReq:0}", $"{e.AsProv:0}", e.Verdict, e.Need, e.Origin));
        return sb.ToString();
    }
}
