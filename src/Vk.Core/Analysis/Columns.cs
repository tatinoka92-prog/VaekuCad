using System.Globalization;
using System.Text;
using Vk.Core.Rules;

namespace Vk.Core.Analysis;

/// <summary>Një kat i kolonës: elementi, kuotat dhe armimi i tij.</summary>
public sealed class Storey
{
    public Element Col { get; init; } = null!;
    /// <summary>Kuota e poshtme (soleta/themeli) dhe e sipërme (soleta lart), mm.</summary>
    public double Z0 { get; init; }
    public double Z1 { get; init; }
    /// <summary>Klasa e betonit kur kolona ka të vetën, të ndryshme nga ajo e projektit (përndryshe bosh): kolonat me klasa të ndryshme nuk janë i njëjti tip.</summary>
    public string Concrete { get; init; } = "";
    public string BaseName { get; set; } = "";
    public string TopName { get; set; } = "";
    /// <summary>Lartësia e nyjes lart: trau/soleta më e lartë që takon kolonën + pllaka e trashësimit + kapiteli.</summary>
    public double JointDepth { get; set; }
    /// <summary>Vetëm trau/soleta (pa kapitelin), mm.</summary>
    public double SlabDepth { get; set; }
    /// <summary>Trarët dhe soletat e plota që takojnë kolonën në majë (konturet në plan, global): aty mund të vazhdojë kthimi i shufrave përtej faqes së kolonës.</summary>
    public List<Element> TopSolid { get; } = new();
    /// <summary>A ka beton në majë te kjo pikë (global), në kolonë ose te trau/soleta e saj; hapjet e soletës jo.</summary>
    public bool ConcreteAtTop(P2 q) => TopSolid.Any(e => e.Cat == Cat.Beam ? DistToAxis(e, q) <= e.B / 2 : Geo.Inside(e.Outline.Select(x => x.XY).ToList(), q) && !e.Holes.Any(o => Geo.Inside(o.Select(x => x.XY).ToList(), q)));
    static double DistToAxis(Element e, P2 q) { var a = e.P1.XY; var d = e.P2.XY - a; double l = d.Len, t = l < 1 ? 0 : (q - a).Dot(d) / l; return l < 1 || t < 0 || t > l ? double.MaxValue : Math.Abs((q - a).Dot((d * (1 / l)).Perp)); }
    /// <summary>Kuota ku fillon kapiteli (fundi i pjesës së zgjeruar); = Z1 − JointDepth.</summary>
    public double CapitalBottom => Z1 - JointDepth;
    public List<RebarSet> Long { get; } = new();
    /// <summary>Shufrat e katit pa ankerat që nisin nga kati poshtë (ato janë po të njëjtat shufra te mbivendosja).</summary>
    public IEnumerable<RebarSet> Main => Long.Where(x => !x.Id.StartsWith(Col.Id + "-A", StringComparison.Ordinal));
    public List<RebarSet> Stirrups { get; } = new();
    public List<RebarSet> Other { get; } = new();
    /// <summary>Prerja e katit në koordinatat lokale të kolonës (me zhvendosjen ndaj katit të parë).</summary>
    public Section Sec { get; set; } = null!;
    public Capital? Capital => Col.Capital;
    public double B => Sec.B;
    public double H => Sec.H;
    public double Height => Z1 - Z0;
    /// <summary>
    /// Kolona e pjerrët: zhvendosja horizontale e boshtit nga baza te maja e katit (global, mm); 0 kur kati është vertikal.
    /// </summary>
    public P2 Lean { get; init; }
    public bool Inclined => Lean.Len > 0;
    /// <summary>cosθ i boshtit të katit ndaj vertikales (1 për katin vertikal).</summary>
    public double CosTheta => Inclined ? Height / Math.Sqrt(Height * Height + Lean.Dot(Lean)) : 1;
    /// <summary>
    /// Trarët që hyjnë në kolonë mes dy kateve (sheshpushimi i shkallës, gjysmëkati, trau i ulur): fundi dhe maja e traut (mm), krahët e tyre.
    /// Kolona ndahet në pjesë të shkurtra (EC8 5.4.3.2.2(5), 5.9(2)).
    /// </summary>
    public List<(double Bot, double Top, List<(Element Beam, P2 W, double X)> Sides)> Mid { get; } = new();
    /// <summary>
    /// Pjesët e lira të katit mes nyjeve (z poshtë, z lart): për drejtimin d (global) i ndan vetëm trau që hyn sipas d; null → çdo tra.
    /// Pjesa më e shkurtër se gjysma e prerjes i përket nyjes. Pa trarë të ndërmjetëm: [Z0, Z1 − JointDepth].
    /// </summary>
    public List<(double Z0, double Z1)> Clear(P2? d = null)
    {
        var res = new List<(double, double)>(); double z = Z0, top = Z1 - JointDepth, min = 0.5 * Sec.MaxDim;
        foreach (var m in Mid.Where(m => d is not { } v || m.Sides.Any(x => Math.Abs(x.W.Dot(v)) >= Capacity.Near)).OrderBy(m => m.Bot))
        {
            if (m.Bot - z >= min) res.Add((z, m.Bot));
            z = Math.Max(z, m.Top);
        }
        if (top - z >= min) res.Add((z, top));
        if (res.Count == 0) res.Add((Z0, top));
        return res;
    }
    /// <summary>Maja e lirë: asgjë nuk e takon kolonën lart (as tra, soletë, mur, shkallë apo kolonë tjetër) → konsol, l0 = 2·l (EC2 fig. 5.7b).</summary>
    public bool Free { get; set; }
    /// <summary>Ka një pjesë me lcl/hc &lt; 3 → i gjithë kati është zonë kritike (EC8 5.4.3.2.2(5)P).</summary>
    public bool Short => Clear().Any(q => Eurocode.AllCritical(Sec.MaxDim, q.Z1 - q.Z0));
    /// <summary>Këndi i boshtit ndaj vertikales (gradë).</summary>
    public double ThetaDeg => Math.Acos(Math.Clamp(CosTheta, -1, 1)) * 180 / Math.PI;
}

/// <summary>Kolona e plotë në një pozicion plani (të gjithë katet njëri mbi tjetrin).</summary>
public sealed class ColumnStack
{
    /// <summary>Modeli nga vjen kolona (betoni përreth, për këmbët e shufrave).</summary>
    internal VkProject? Model { get; init; }
    public P2 At { get; init; }
    public double Angle { get; init; }
    public List<Storey> Storeys { get; } = new();
    /// <summary>Mbështetja poshtë katit të parë: themeli/radieri, soleta, ose trau transferues (Cat.Beam).</summary>
    public Element? Foundation { get; set; }
    /// <summary>"themel", "soletë" ose "tra transferues".</summary>
    public string SupportKind { get; set; } = "themel";
    public bool OnTransferBeam => SupportKind == "tra transferues";
    /// <summary>Muri i bazamentit ku nis kolona, kur poshtë saj nuk ka themel, tra ose kolonë.</summary>
    public Element? WallBelow { get; set; }
    public double FoundTop { get; set; }
    public double FoundBot { get; set; }
    public string Signature { get; set; } = "";
    /// <summary>Sa herë 90° (sipas akrepave) është e kthyer në plan ndaj kolonës që vizatohet në fletë; 0 = njësoj.</summary>
    public int Turn { get; set; }
    public string Mark { get; set; } = "";
    /// <summary>Kryqëzimi i akseve (B/3) për mesazhet.</summary>
    public string Where { get; set; } = "";

    public P2 Ux => ModelFrame.Dir(Angle);
    public P2 Uy => Ux.Perp;
    /// <summary>Ka të paktën një kat të pjerrët (boshti nuk është vertikal).</summary>
    public bool Inclined { get; internal set; }
    /// <summary>
    /// Zhvendosja horizontale e boshtit në kuotën z ndaj At (global). Boshti thyhet te soletat ku ndryshon pjerrësia;
    /// poshtë katit të parë (themeli) dhe sipër katit të fundit vazhdon me pjerrësinë e tyre. 0 për kolonat vertikale.
    /// </summary>
    public P2 Drift(double z)
    {
        var d = new P2(0, 0);
        if (!Inclined) return d;
        for (int i = 0; i < Storeys.Count; i++)
        {
            var st = Storeys[i];
            if (!st.Inclined || st.Height <= 0) continue;
            double t = (z - st.Z0) / st.Height;
            if (i > 0) t = Math.Max(t, 0);
            if (i < Storeys.Count - 1) t = Math.Min(t, 1);
            d += st.Lean * t;
        }
        return d;
    }
    /// <summary>Qendra e boshtit (pika e vendosjes) në kuotën z.</summary>
    public P2 AxisAt(double z) => At + Drift(z);
    /// <summary>Zhvendosja e boshtit në koordinatat lokale (u, v).</summary>
    public P2 DriftLocal(double z) { var d = Drift(z); return new P2(d.Dot(Ux), d.Dot(Uy)); }
    /// <summary>
    /// Koordinatat lokale (u sipas b, v sipas h, z). Te kolona e pjerrët u, v maten nga boshti në kuotën e pikës,
    /// prandaj prerjet, shufrat dhe stafat duken si te kolona vertikale.
    /// </summary>
    public P3 Local(P3 p) { var d = p.XY - At - Drift(p.Z); return new P3(d.Dot(Ux), d.Dot(Uy), p.Z); }
    public P3 Global(double u, double v, double z) { var q = At + Drift(z) + Ux * u + Uy * v; return new P3(q.X, q.Y, z); }
    /// <summary>
    /// Kolona e pjerrët: shton kulmet te soletat ku boshti thyhet, që shufra të ndjekë boshtin (kthim i lehtë te soleta).
    /// Kolona vertikale: e njëjta listë.
    /// </summary>
    public List<P3> Follow(List<P3> pts)
    {
        if (!Inclined || pts.Count < 2) return pts;
        var kinks = new List<double>();
        for (int i = 1; i < Storeys.Count; i++)
        {
            var a = Storeys[i - 1]; var b = Storeys[i];
            var ra = a.Height > 0 ? a.Lean / a.Height : new P2(0, 0);
            var rb = b.Height > 0 ? b.Lean / b.Height : new P2(0, 0);
            if ((ra - rb).Len > 1e-6) kinks.Add(b.Z0);
        }
        if (kinks.Count == 0) return pts;
        var loc = pts.Select(Local).ToList();
        var res = new List<P3> { pts[0] };
        for (int i = 1; i < loc.Count; i++)
        {
            var a = loc[i - 1]; var b = loc[i];
            foreach (var zk in (a.Z < b.Z ? kinks.OrderBy(z => z) : kinks.OrderByDescending(z => z)))
            {
                if ((zk - a.Z) * (zk - b.Z) >= 0 || Math.Abs(zk - a.Z) < 1 || Math.Abs(zk - b.Z) < 1) continue;
                double t = (zk - a.Z) / (b.Z - a.Z);
                res.Add(Global(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, zk));
            }
            res.Add(pts[i]);
        }
        return res;
    }
    public P3 GlobalDir(double u, double v, double z) { var q = Ux * u + Uy * v; return new P3(q.X, q.Y, z); }
    public double Bottom => Math.Min(FoundBot, Storeys[0].Z0);
    public double Top => Storeys[^1].Z1;
    /// <summary>Kontura globale e katit të fundit në majë (për lidhjen e katit tjetër).</summary>
    internal List<P2> TopOutline { get; set; } = new();
    /// <summary>Qendra e majës së katit të fundit (kolona e pjerrët: e zhvendosur nga At).</summary>
    internal P2 TopAt { get; set; }
}

/// <summary>Kolonat identike me të njëjtën markë (një fletë K-K për grup).</summary>
public sealed class ColumnGroup
{
    public string Mark { get; set; } = "";
    public List<ColumnStack> Members { get; } = new();
    public ColumnStack Rep => Members[0];
    public int Count => Members.Count;
    /// <summary>Pozicioni (①, ②…) i çdo bashkësie shufrash të përfaqësuesit.</summary>
    public Dictionary<RebarSet, int> PosOf { get; } = new(ReferenceEqualityComparer.Instance);
    public List<Position> Positions { get; } = new();
}

/// <summary>Një pozicion i tabelës së hekurit.</summary>
public sealed class Position
{
    public int Nr { get; init; }
    public BarRole Role { get; init; }
    public double Dia { get; init; }
    public string Shape { get; init; } = "";
    public double Length { get; init; }
    public int PerElement { get; set; }
    /// <summary>Forma e shufrës për skicën (mm reale, 2D).</summary>
    public List<P2> Sketch { get; init; } = new();
    public RebarSet Sample { get; init; } = null!;
    /// <summary>Shënim i formës për tabelën (p.sh. kolona e pjerrët: "kthim 10° te soleta").</summary>
    public string Note { get; init; } = "";
    /// <summary>Kodi i formës sipas BS 8666 (00, 11, 21, 26, 51, 75, 77, 99).</summary>
    public string Code { get; init; } = "";
}

public static class Columns
{
    const double Tol = 60;

    /// <summary>Ndërton kolonat (stack) nga elementet Column të projektit.</summary>
    public static List<ColumnStack> Stacks(VkProject p, Urim r)
    {
        var cols = p.Of(Cat.Column).Where(c => c.P2.Z > c.P1.Z).OrderBy(c => c.P1.Z).ToList();
        var stacks = new List<ColumnStack>();
        foreach (var c in cols)
        {
            var at = c.P1.XY;
            var sec = Section.Of(c);
            // kolona e pjerrët: maja e katit zhvendoset (Revit jep qendrën e bazës dhe të majës)
            var lean = c.P2.XY - at;
            if (lean.Len < 10) lean = new P2(0, 0);
            var top = at + lean;
            var global = sec.Outline.Select(q => top + q.Rot(c.Angle)).ToList();
            // kati sipër i përket kolonës poshtë kur qendra e tij është brenda prerjes poshtë (edhe me reduktim ekscentrik)
            var s = stacks.Where(k => Math.Abs(k.Storeys[^1].Z1 - c.P1.Z) <= Tol
                                      && ((k.At - at).Len <= Tol || (k.TopAt - at).Len <= Tol || Geo.Inside(k.TopOutline, at)))
                          .OrderBy(k => Math.Min((k.At - at).Len, (k.TopAt - at).Len)).FirstOrDefault();
            if (s is null) { s = new ColumnStack { Model = p, At = at, Angle = c.Angle }; stacks.Add(s); }
            s.TopOutline = global;
            s.TopAt = top;
            var st = new Storey
            {
                Col = c, Z0 = c.P1.Z, Z1 = c.P2.Z, Lean = lean, Concrete = ConcreteClass.Own(p.Info, c),
                Sec = sec.Map(q => { var l = s.Local(new P3(at.X + q.Rot(c.Angle).X, at.Y + q.Rot(c.Angle).Y, c.P1.Z)); return new P2(l.X, l.Y); }),
            };
            if (st.Inclined) s.Inclined = true;
            st.BaseName = c.BaseLevel.Length > 0 ? c.BaseLevel : p.LevelAt(st.Z0, at)?.Name ?? Num.Level(st.Z0);
            st.TopName = c.TopLevel.Length > 0 ? c.TopLevel : p.LevelAt(st.Z1, at)?.Name ?? Num.Level(st.Z1);
            foreach (var rb in c.Rebar)
                (rb.Partition is ColumnDetailer.CapitalPartition or ColumnDetailer.CorbelPartition ? st.Other
                    : rb.Role switch { BarRole.Long => st.Long, BarRole.Stirrup => st.Stirrups, _ => st.Other }).Add(rb);
            s.Storeys.Add(st);
        }
        // emri i vendit është edhe çelësi i hekurit me dorë: dy kolona në vende të ndryshme nuk kanë kurrë të njëjtin emër
        foreach (var s in stacks) s.Where = GridRef.Label(p, s.At);
        foreach (var same in stacks.GroupBy(s => s.Where).Where(q => q.Any(s => (s.At - q.First().At).Len > 50)).ToList())
        {
            foreach (var s in same) s.Where = GridRef.Label(p, s.At, exact: true);
            int k = 1;
            foreach (var pos in same.GroupBy(s => s.Where).Where(q => q.Any(s => (s.At - q.First().At).Len > 50)).SelectMany(q => q))
                pos.Where += $" ({k++})";
        }
        foreach (var s in stacks)
        {
            foreach (var st in s.Storeys)
            {
                st.SlabDepth = JointDepth(p, s, st, r);
                st.JointDepth = st.SlabDepth;
                MidBeams(p, s, st);
                if (st.Capital is { } cap)
                    st.JointDepth += (cap.HasDrop ? cap.DropT : 0) + (cap.HasHead ? cap.Depth : 0);
            }
            s.Storeys[^1].Free = FreeTop(p, s);
            var z0 = s.Storeys[0].Z0;
            var f = p.Elements.Where(e => e.Cat is Cat.Foundation or Cat.Slab && e.Outline.Count >= 3
                                           && Math.Abs(e.Outline[0].Z - z0) <= 150 && Inside(e.Outline, s.At))
                              .OrderByDescending(e => e.Cat == Cat.Foundation).FirstOrDefault();
            // kolona mbi trau e themelit (T i përmbysur): fitilat zbresin deri te hekuri poshtë i krahut
            if (Rules.GroundBeams.At(p, s.At, z0) is { Ground: { } gb } rib)
            {
                s.Foundation = p.Elements.FirstOrDefault(e => e.Id == gb.Flange) ?? rib;
                s.SupportKind = "themel";
                s.FoundTop = Math.Max(rib.P1.Z, rib.P2.Z);
                s.FoundBot = s.FoundTop - gb.H;
                continue;
            }
            // kolona që fillon mbi një tra (pa themel poshtë): trau transferues është mbështetja dhe ankorimi
            // (te skaji i traut vetëm kur nuk ka asgjë tjetër: kolona e zhvendosur pranë kolonës poshtë, mbi të njëjtin tra)
            s.WallBelow = f is { Cat: Cat.Foundation } ? null : WallUnder(p, s, z0);
            var tb = f is { Cat: Cat.Foundation } ? null : TransferBeam(p, s, z0) ?? (TransferBeam(p, s, z0, atEnd: true) is { } te && (s.WallBelow is null || Under(te, s, z0) > 0.55) ? te : null);
            if (tb is not null)
            {
                s.Foundation = tb; s.WallBelow = null;
                s.SupportKind = "tra transferues";
                s.FoundTop = Math.Max(tb.P1.Z, tb.P2.Z);
                s.FoundBot = s.FoundTop - tb.H;
                continue;
            }
            s.Foundation = f;
            s.SupportKind = f is { Cat: Cat.Slab } ? "soletë" : "themel";
            s.FoundTop = f?.Outline[0].Z ?? z0;
            // kolona mbi dy themele ngjitur (koka e murit dhe pllaka e kafazit): këmbët mbi rrjetën e më të cekëtit, që asnjë të mos dalë poshtë tij
            double thin = f is { Cat: Cat.Foundation } ? Rules.Footings.Shallowest(p, Beams.ColumnFootprint(s.Storeys[0].Col).Select(q => s.At + (q - s.At) * 0.9), s.FoundTop) : 0;
            s.FoundBot = s.FoundTop - (thin > 0 ? thin : f?.B > 0 ? f.B : r.DefaultFoundation);
        }
        return stacks;
    }

    /// <summary>
    /// Trau nën kolonë: maja e traut në fundin e kolonës (±150 mm), aksi i traut kalon nën qendrën e kolonës
    /// (brenda B/2 + 50) dhe kolona nuk është në skajin e traut (mbështetjet e tij; me <paramref name="atEnd"/> edhe aty). Më i larti fiton.
    /// </summary>
    public static Element? TransferBeam(VkProject p, ColumnStack s, double z0, bool atEnd = false) =>
        p.Of(Cat.Beam).Where(b => b.H > 0 && Math.Abs(Math.Max(b.P1.Z, b.P2.Z) - z0) <= 150
                                  && DistToSeg(s.At, b.P1.XY, b.P2.XY) <= b.B / 2 + 50
                                  && (atEnd || Math.Min((s.At - b.P1.XY).Len, (s.At - b.P2.XY).Len) > Math.Max(s.Storeys[0].B, s.Storeys[0].H)))
                      .OrderByDescending(b => b.H).FirstOrDefault();

    /// <summary>Sa pjesë e prerjes së kolonës bie mbi traun (0–1): mbi murin e bazamentit trau që vetëm mbaron aty nuk e mban kolonën, ai i gjerë po.</summary>
    static double Under(Element b, ColumnStack s, double z0)
    {
        var foot = s.Storeys[0].Sec.Outline.Select(q => s.Global(q.X, q.Y, z0).XY).ToList(); var d = b.P2.XY - b.P1.XY; if (foot.Count < 3 || d.Len < 1) return 0;
        var n = d.Unit.Perp * (b.B / 2); var c = Rules.Footings.ClipPoly(foot, new[] { b.P1.XY - n, b.P2.XY - n, b.P2.XY + n, b.P1.XY + n });
        return c.Count < 3 ? 0 : Math.Abs(Geo.Area(c)) / Math.Abs(Geo.Area(foot));
    }

    /// <summary>Muri me maje te fundi i kolonës (deri 40 cm më poshtë) që e mban atë: të paktën gjysma e trashësisë bie nën kolonë.</summary>
    static Element? WallUnder(VkProject p, ColumnStack s, double z0)
    {
        var foot = s.Storeys[0].Sec.Outline.Select(q => s.Global(q.X, q.Y, z0).XY).ToList(); if (foot.Count < 3) return null;
        foreach (var w in p.Of(Cat.Wall).Where(w => w.H > 0 && w.B > 0 && w.Path is null && Math.Min(w.P1.Z, w.P2.Z) + w.H is var t && t > z0 - 400 && t < z0 + 150))
        {
            var d = w.P2.XY - w.P1.XY; if (d.Len < 1) continue; var u = d.Unit; var n = u.Perp; var c = (s.At - w.P1.XY).Dot(u); if (c < -100 || c > d.Len + 100) continue;
            var v = foot.Select(q => (q - w.P1.XY).Dot(n)).ToList(); if (Math.Min(v.Max(), w.B / 2) - Math.Max(v.Min(), -w.B / 2) >= w.B / 2) return w;
        }
        return null;
    }

    /// <summary>
    /// Maja e kolonës së fundit është vërtet e lirë: brenda 30 cm nga faqja e saj dhe 60 cm nga kuota e majës s'ka asnjë element tjetër. Me dyshim
    /// (edhe një tra ose soletë pak më lart a më poshtë) kolona quhet e mbajtur, si më parë.
    /// </summary>
    static bool FreeTop(VkProject p, ColumnStack s)
    {
        var st = s.Storeys[^1]; var at = s.AxisAt(st.Z1); double half = Math.Max(st.B, st.H) / 2, reach = half + 300;
        bool Touches(Element e)
        {
            if (e == st.Col || s.Storeys.Any(q => q.Col == e)) return false;
            double lo = Math.Min(e.P1.Z, e.P2.Z), hi = Math.Max(e.P1.Z, e.P2.Z);
            if (e.Cat == Cat.Column) return hi > st.Z1 + 50 && lo < st.Z1 + 600 && Math.Min((e.P1.XY - at).Len, (e.P2.XY - at).Len) <= reach + Math.Max(e.B, e.H) / 2;
            bool plan = false;
            if (e.Outline.Count >= 3) { lo = e.Outline.Min(q => q.Z) - e.B; hi = e.Outline.Max(q => q.Z); plan = Inside(e.Outline, at, reach); }
            else
            {
                if (e.Cat is Cat.Wall) hi += Math.Max(e.H, 0); else lo -= Math.Max(e.H, 0);
                var c = e.Path is { Count: > 1 } ? e.Path.Select(q => q.XY).ToList() : new List<P2> { e.P1.XY, e.P2.XY };
                for (int i = 1; i < c.Count && !plan; i++) plan = DistToSeg(at, c[i - 1], c[i]) <= reach + e.B / 2;
            }
            return plan && lo <= st.Z1 + 600 && hi >= st.Z1 - 600;
        }
        return !p.Elements.Any(Touches);
    }

    /// <summary>Trarët që takojnë kolonën mes kateve (kuota e majës te kolona, ≥ 10 cm larg soletave); të mbivendosurit bashkohen.</summary>
    static void MidBeams(VkProject p, ColumnStack s, Storey st)
    {
        double half = Math.Max(st.B, st.H) / 2; var all = new List<(double Bot, double Top, List<(Element Beam, P2 W, double X)> Sides)>();
        foreach (var b in p.Of(Cat.Beam))
        {
            if (b.H <= 0 || Math.Max(b.P1.Z, b.P2.Z) <= st.Z0 + 100 || Math.Min(b.P1.Z, b.P2.Z) >= st.Z1 - 100) continue;
            var a = b.P1.XY; var v = b.P2.XY - a; if (v.Len < 1) continue;
            double z = b.P1.Z + (b.P2.Z - b.P1.Z) * Math.Clamp((s.At - a).Dot(v) / v.Dot(v), 0, 1);      // maja e traut te kolona (trau i shkallës është i pjerrët)
            if (z <= st.Z0 + 100 || z >= st.Z1 - 100) continue;
            var sides = Capacity.Sides(new[] { b }, s.AxisAt(z), half).ToList(); if (sides.Count > 0) all.Add((z - b.H, z, sides));
        }
        foreach (var m in all.OrderBy(m => m.Bot))
            if (st.Mid.Count > 0 && m.Bot < st.Mid[^1].Top + 1) { var q = st.Mid[^1]; q.Sides.AddRange(m.Sides); st.Mid[^1] = (q.Bot, Math.Max(q.Top, m.Top), q.Sides); }
            else st.Mid.Add(m);
    }

    /// <summary>Rregullat për shufrën që ankorohet te themeli, trau ose muri nën kolonë: betoni më i dobët i kolonës dhe i tyre.</summary>
    public static Urim InBase(Urim r, ColumnStack s, Storey st) => r.Of(new[] { st.Col, s.Foundation ?? s.WallBelow }.OfType<Element>());
    /// <summary>Rregullat për shufrën që ankorohet te nyja në majë të katit: betoni më i dobët i kolonës, trarëve dhe soletës që e formojnë.</summary>
    public static Urim InJoint(Urim r, Storey st) => r.Of(st.TopSolid.Prepend(st.Col));

    /// <summary>Lartësia e nyjes në majë të katit: trau më i lartë ose soleta që takon kolonën.</summary>
    static double JointDepth(VkProject p, ColumnStack s, Storey st, Urim r)
    {
        double d = 0;
        double reach = Math.Max(st.B, st.H) / 2 + 100;
        foreach (var b in p.Of(Cat.Beam))
        {
            if (Math.Abs(Math.Max(b.P1.Z, b.P2.Z) - st.Z1) > 100) continue;
            if (DistToSeg(s.AxisAt(st.Z1), b.P1.XY, b.P2.XY) <= reach) { d = Math.Max(d, b.H); st.TopSolid.Add(b); }
        }
        foreach (var sl in p.Of(Cat.Slab))
            if (sl.Outline.Count >= 3 && Math.Abs(sl.Outline[0].Z - st.Z1) <= 100 && Inside(sl.Outline, s.AxisAt(st.Z1), reach))
            { d = Math.Max(d, sl.B); if (!JoistDesign.IsJoistSlab(sl)) st.TopSolid.Add(sl); }
        return d > 0 ? d : r.DefaultSlab;
    }

    /// <summary>Grupon kolonat identike dhe cakton markat (K1, K2… ose marka nga Revit).</summary>
    public static List<ColumnGroup> Group(List<ColumnStack> stacks)
    {
        foreach (var s in stacks) s.Signature = Signature(s);
        var groups = stacks.GroupBy(s => s.Signature)
            .Select(g =>
            {
                var cg = new ColumnGroup();
                // radha brenda grupit: lart-poshtë, majtas-djathtas në plan
                cg.Members.AddRange(g.OrderByDescending(s => Math.Round(s.At.Y / 100)).ThenBy(s => s.At.X));
                return cg;
            })
            .OrderBy(g => g.Rep.Storeys.Count > 0 ? -g.Rep.Top : 0)
            .ThenByDescending(g => Math.Round(g.Rep.At.Y / 100)).ThenBy(g => g.Rep.At.X)
            .ToList();

        var used = new HashSet<string>();
        int n = 1;
        foreach (var g in groups)
        {
            var revitMark = g.Members.SelectMany(m => m.Storeys).Select(st => BaseMark(st.Col.Mark))
                                     .Where(m => m.Length > 0).GroupBy(m => m).OrderByDescending(x => x.Count())
                                     .Select(x => x.Key).FirstOrDefault();
            string mark;
            if (revitMark is not null)
            {
                mark = revitMark;
                for (int k = 2; used.Contains(mark); k++) mark = $"{revitMark}.{k}";
            }
            else
            {
                do mark = "K" + n++; while (used.Contains(mark));
            }
            used.Add(mark);
            g.Mark = mark;
            var drawn = g.Count > 1 ? Signature(g.Rep, 0) : "";
            foreach (var m in g.Members) { m.Mark = mark; m.Turn = ReferenceEquals(m, g.Rep) ? 0 : Turns(m).FirstOrDefault(t => Signature(m, t) == drawn); }
            Number(g);
        }
        return groups;
    }

    /// <summary>"K1 PERDHE" → "K1"; komente si "K12 (kati 1)" → "K12".</summary>
    public static string BaseMark(string m)
    {
        m = m.Trim();
        if (m.Length == 0) return "";
        int i = 0;
        while (i < m.Length && !char.IsWhiteSpace(m[i]) && m[i] != '(' && m[i] != ',') i++;
        return m[..i];
    }

    /// <summary>Numëron pozicionet ①…: së pari gjatësoret (kati nga poshtë lart), pastaj stafat, pastaj të tjerat.</summary>
    static void Number(ColumnGroup g)
    {
        var byKey = new Dictionary<string, Position>();
        var st0 = g.Rep.Storeys;
        var order = st0.SelectMany(st => st.Long.OrderByDescending(x => x.Dia).ThenByDescending(x => x.Count))
            .Concat(st0.SelectMany(st => st.Stirrups.OrderByDescending(x => ShapeSize(g.Rep, x))))
            .Concat(st0.SelectMany(st => st.Other));
        {
            foreach (var set in order)
            {
                var key = ShapeKey(g.Rep, set);
                if (!byKey.TryGetValue(key, out var pos))
                {
                    pos = new Position
                    {
                        Nr = byKey.Count + 1, Role = set.Role, Dia = set.Dia, Shape = set.Shape,
                        Length = Num.Up(set.BarLength, 10), Sketch = Sketch(g.Rep, set, trueLength: true), Sample = set,
                        Note = set.Shape == "lak" ? LoopNote(set) : BendNote(g.Rep, set), Code = ShapeCode(set),
                    };
                    byKey[key] = pos;
                    g.Positions.Add(pos);
                }
                pos.PerElement += set.Pieces;
                g.PosOf[set] = pos.Nr;
            }
        }
    }

    static double ShapeSize(ColumnStack s, RebarSet x)
    {
        var b = Box.Empty; foreach (var p in x.Curve) { var l = s.Local(p); b.Add(new P2(l.X, l.Y)); }
        return b.W * b.H;
    }

    /// <summary>Çelësi i formës: roli, Ø dhe gjatësitë e segmenteve (rrumbullakuar 10 mm).</summary>
    public static string ShapeKey(ColumnStack s, RebarSet x)
    {
        var sb = new StringBuilder();
        sb.Append(x.Role).Append('|').Append(x.Dia.ToString(CultureInfo.InvariantCulture)).Append('|');
        for (int i = 1; i < x.Curve.Count; i++)
            sb.Append(Num.K((x.Curve[i] - x.Curve[i - 1]).Len, 10)).Append(',');
        sb.Append('|').Append(Num.K(x.BarLength, 10));
        return sb.ToString();
    }

    /// <summary>
    /// Nënshkrimi i kolonës: katet, seksionet dhe armimi në koordinata lokale. Kolona e njëjtë e rrotulluar në plan (180°, te katrori edhe
    /// 90°) është i njëjti tip: këmbët e shufrave të kthyera nga ana tjetër nuk i japin markë tjetër.
    /// </summary>
    public static string Signature(ColumnStack s) =>
        Turns(s).Select(t => Signature(s, t)).Min(StringComparer.Ordinal)!;

    /// <summary>Rrotullimet (× 90°) që e lënë njësoj betonin dhe stafat e çdo kati.</summary>
    static IEnumerable<int> Turns(ColumnStack s)
    {
        yield return 0;
        if (s.Inclined || s.Storeys.Any(st => st.Capital is not null || st.Col.Corbels.Count > 0 || st.Other.Any())) yield break;
        static string Set(IEnumerable<P2> pts) => string.Join(";", pts.Select(q => $"{Num.K(q.X, 10)},{Num.K(q.Y, 10)}").Distinct().OrderBy(x => x, StringComparer.Ordinal));
        for (int t = 1; t < 4; t++)
            if (s.Storeys.All(st => Same(st.Sec.Outline, t) && st.Sec.Holes.All(h => Same(h, t)) && Ties(st, 0) == Ties(st, t))) yield return t;
        static bool Same(IReadOnlyList<P2> l, int t) => Set(l) == Set(l.Select(q => Turn(q, t)));
        string Ties(Storey st, int t) => string.Join("/", st.Stirrups.Select(x => $"{x.Dia}x{x.Count}:{Math.Round(x.Spacing)}:{Num.K(x.Curve.Min(p => p.Z), 10)}:" + Set(x.Curve.Select(p => Turn(s.Local(p).XY, t)))).OrderBy(x => x, StringComparer.Ordinal));
    }

    static P2 Turn(P2 q, int t) => t switch { 1 => new(-q.Y, q.X), 2 => new(-q.X, -q.Y), 3 => new(q.Y, -q.X), _ => q };

    static string Signature(ColumnStack s, int turn)
    {
        P3 Loc(P3 p) { var l = s.Local(p); var q = Turn(l.XY, turn); return new P3(q.X, q.Y, l.Z); }
        var sb = new StringBuilder();
        if (s.SupportKind != "themel") sb.Append($"<{s.SupportKind}:{Num.K(s.FoundTop, 10)}:{Num.K(s.FoundBot, 10)}>");
        foreach (var st in s.Storeys)
        {
            sb.Append($"[{Num.K(st.Z0, 10)}:{Num.K(st.Z1, 10)}:{st.Sec.Key}{st.Concrete}");
            if (st.Capital is { } cap) sb.Append($":cap{cap.Kind}{Math.Round(cap.B)}x{Math.Round(cap.H)}x{Math.Round(cap.Depth)}/{Math.Round(cap.DropB)}x{Math.Round(cap.DropH)}x{Math.Round(cap.DropT)}");
            foreach (var cb in st.Col.Corbels)
                sb.Append($":kons{cb.Face}{Num.K(cb.Top, 10)}/{Math.Round(cb.Width)}x{Math.Round(cb.Depth)}x{Math.Round(cb.Ho)}x{Math.Round(cb.Length)}/{Math.Round(cb.LoadAt)}/{cb.FEd:0}/{cb.HEdEff:0}");
            // stafat lexohen siç janë (rrotullimi i lë njësoj); shufrat gjatësore një nga një, sipas rrotullimit
            var bars = st.Long.SelectMany(x => Enumerable.Range(0, Math.Max(1, x.Count)).Select(i => $"{x.Dia}:" + string.Join(";", x.Curve
                .Select(p => Loc(p + x.Dist * (x.Count > 1 ? i / (x.Count - 1.0) : 0))).Select(l => $"{Num.K(l.X, 10)},{Num.K(l.Y, 10)},{Num.K(l.Z, 10)}"))));
            var sets = st.Stirrups.Concat(st.Other).Select(x =>
            {
                var k = new StringBuilder();
                k.Append(x.Dia).Append('x').Append(x.Count).Append('/').Append(Math.Round(x.Spacing)).Append(':');
                foreach (var p in x.Curve) { var l = s.Local(p); k.Append($"{Num.K(l.X, 10)},{Num.K(l.Y, 10)},{Num.K(l.Z, 10)};"); }
                var d = s.Local(s.At.ToP3() + x.Dist); k.Append($"d{Num.K(d.X, 10)},{Num.K(d.Y, 10)},{Num.K(x.Dist.Z, 10)}");
                return k.ToString();
            }).Concat(bars).OrderBy(x => x, StringComparer.Ordinal);
            foreach (var k in sets) sb.Append('{').Append(k).Append('}');
            sb.Append(']');
        }
        return sb.ToString();
    }

    static P3 ToP3(this P2 p) => new(p.X, p.Y, 0);

    /// <summary>
    /// Skica e shufrës në 2D (mm reale). Gjatësoret: profili (w, z) në rrafshin e kthesave;
    /// stafat: forma në plan (u, v). Kolona e pjerrët: profili në koordinatat e boshtit (duket si te kolona vertikale);
    /// me <paramref name="trueLength"/> çdo brinjë merr gjatësinë e vërtetë 3D (tabela: shuma = L).
    /// </summary>
    public static List<P2> Sketch(ColumnStack s, RebarSet x, bool trueLength = false)
    {
        var loc = x.Curve.Select(s.Local).ToList();
        if (loc.Count == 0) return new();
        // laku i konsolës: forma në plan (krahët poshtë bien në të njëjtën pikë; shënohen te tabela)
        if (x.Shape == "lak")
        {
            var pl = new List<P2>();
            foreach (var p in loc) { var q = new P2(p.X, p.Y); if (pl.Count == 0 || (pl[^1] - q).Len > 0.5) pl.Add(q); }
            return pl;
        }
        if (x.Role == BarRole.Stirrup)
        {
            var bx = Box.Empty; foreach (var p in loc) bx.Add(new P2(p.X, p.Y));
            // lidhëse vertikale (konsola): forma në rrafshin e saj (gjerësia, z)
            if (Math.Min(bx.W, bx.H) < 1 && loc.Max(p => p.Z) - loc.Min(p => p.Z) > 1)
                return loc.Select(p => new P2(bx.W >= bx.H ? p.X : p.Y, p.Z)).ToList();
            return loc.Select(p => new P2(p.X, p.Y)).ToList();
        }
        var p0 = loc[0];
        // drejtimi kryesor horizontal i shmangies
        P2 dir = new(0, 0);
        foreach (var p in loc) { var d = new P2(p.X - p0.X, p.Y - p0.Y); if (d.Len > dir.Len) dir = d; }
        var u = dir.Len < 1 ? new P2(1, 0) : dir.Unit;
        var res = loc.Select(p => new P2(new P2(p.X - p0.X, p.Y - p0.Y).Dot(u), p.Z - p0.Z)).ToList();
        if (!trueLength) return res;
        var tr = new List<P2> { res[0] };
        if (!s.Inclined)
        {
            // këmba poshtë dhe kthimi sipër në drejtime të ndryshme (kolona mbi tra): skica i shpalos me gjatësinë e vërtetë, jo me hijen e tyre
            for (int i = 1; i < loc.Count; i++) { double h = new P2(loc[i].X - loc[i - 1].X, loc[i].Y - loc[i - 1].Y).Len; tr.Add(tr[^1] + new P2(res[i].X < res[i - 1].X - 0.5 ? -h : h, loc[i].Z - loc[i - 1].Z)); }
            return tr;
        }
        for (int i = 1; i < res.Count; i++)
        {
            var seg = res[i] - res[i - 1];
            double l3 = (x.Curve[i] - x.Curve[i - 1]).Len;
            tr.Add(tr[^1] + (seg.Len < 1e-9 ? seg : seg.Unit * l3));
        }
        return tr;
    }

    /// <summary>
    /// Kolona e pjerrët: këndi i kthimit të shufrës te soleta ku boshti ndryshon pjerrësi (ndërmjet dy brinjëve të gjata,
    /// jo kthesa 1:6 e mbivendosjes). Bosh kur shufra s'ka kthim të tillë.
    /// </summary>
    static string BendNote(ColumnStack s, RebarSet x)
    {
        if (!s.Inclined || x.Role != BarRole.Long || x.Curve.Count < 3) return "";
        // brinjët e gjata, kryesisht vertikale (pa këmbët/kthimet dhe pa kthesën e shkurtër ndërmjet tyre)
        var segs = new List<P3>();
        for (int i = 1; i < x.Curve.Count; i++)
        {
            var v = x.Curve[i] - x.Curve[i - 1];
            if (v.Len >= 400 && Math.Abs(v.Z) > 0.7 * v.Len) segs.Add(v);
        }
        double best = 0;
        for (int i = 1; i < segs.Count; i++)
        {
            var a = segs[i - 1]; var b = segs[i];
            double c = Math.Clamp(a.Dot(b) / (a.Len * b.Len), -1, 1);
            best = Math.Max(best, Math.Acos(c) * 180 / Math.PI);
        }
        return best >= 1 ? $"kthim {best:0}° te soleta" : "";
    }

    /// <summary>
    /// Kodi i formës sipas BS 8666 (për kolonën opsionale "Kodi" të tabelës): 00 drejt, 11 L me një kthim 90°,
    /// 21 U (dy kthime 90° nga e njëjta anë), 26 shufër me kthesë (crank), 51 stafë e mbyllur, 75 rreth me mbivendosje,
    /// 77 spirale; çdo formë tjetër (edhe stafa e hapur C) 99.
    /// </summary>
    /// <summary>Laku i konsolës: krahët që kthehen poshtë në faqen e largët të kolonës (shënim në tabelë).</summary>
    static string LoopNote(RebarSet x)
    {
        var c = x.Curve;
        double down = c.Count >= 2 ? Math.Abs(c[1].Z - c[0].Z) : 0;
        return down > 1 ? $"krahët ↓ {Num.Cm5(down)} cm në faqen e largët" : "lak horizontal (plan)";
    }

    public static string ShapeCode(RebarSet x)
    {
        switch (x.Shape)
        {
            case "lak": return x.Curve.Count > 4 ? "99" : "21";
            case "stafe": return "51";
            case "C": return "99";
            case "rreth": return "75";
            case "spirale": return "77";
            case "kapitel": return "99";
        }
        // gjatësoret: numëro kthimet (brinjët që s'janë në vijë)
        var c = x.Curve;
        var segs = new List<P3>();
        for (int i = 1; i < c.Count; i++) if ((c[i] - c[i - 1]).Len > 1) segs.Add(c[i] - c[i - 1]);
        var bends = new List<double>();
        for (int i = 1; i < segs.Count; i++)
        {
            double cs = Math.Clamp(segs[i - 1].Dot(segs[i]) / (segs[i - 1].Len * segs[i].Len), -1, 1);
            double ang = Math.Acos(cs) * 180 / Math.PI;
            if (ang >= 1) bends.Add(ang);
        }
        if (bends.Count == 0) return "00";
        bool all90 = bends.All(a => Math.Abs(a - 90) < 3);
        if (bends.Count == 1 && all90) return "11";
        if (bends.Count == 2 && all90 && segs.Count == 3)
        {
            // U: krahët e skajeve nga e njëjta anë e brinjës së mesit
            var m = segs[1]; var a0 = segs[0] * -1; var a2 = segs[2];
            var mu = m * (1 / m.Len);
            var pa = a0 - mu * a0.Dot(mu); var pb = a2 - mu * a2.Dot(mu);
            return pa.Dot(pb) > 0 ? "21" : "99";
        }
        // kthesa: dy kthime të vegjël të kundërt, brinjët e skajeve paralele
        if (bends.Count == 2 && bends.All(a => a < 45) && segs.Count == 3)
        {
            double cs = segs[0].Dot(segs[2]) / (segs[0].Len * segs[2].Len);
            if (cs > 0.999) return "26";
        }
        return "99";
    }

    /// <summary>Pozitat e shufrave gjatësore në prerjen z (koordinata lokale u,v).</summary>
    /// <remarks>Te mbivendosja (fitili dhe shufra e kolonës krah për krah) numërohet vetëm shufra që vazhdon lart; <paramref name="laps"/> = të dyja.</remarks>
    public static List<(P2 At, double Dia, RebarSet Set)> BarsAt(ColumnStack s, Storey st, double z, bool laps = false)
    {
        var res = new List<(P2 At, double Dia, RebarSet Set)>();
        // copat e zhvendosura (Objekti D) kalojnë katet: merren të gjitha copat e kolonës që presin z; në mbivendosje
        // dy copat në të njëjtën vijë numërohen një herë
        bool staggered = s.Storeys.Any(t => t.Long.Any(x => x.Group > 0));
        var sets = staggered ? s.Storeys.SelectMany(t => t.Long).Distinct().ToList() : st.Long;
        foreach (var set in sets)
        {
            var c = set.Curve;
            for (int i = 1; i < c.Count; i++)
            {
                double za = c[i - 1].Z, zb = c[i].Z;
                if ((z - za) * (z - zb) > 0 || Math.Abs(zb - za) < 1e-6) continue;
                double t = (z - za) / (zb - za);
                var p = c[i - 1] + (c[i] - c[i - 1]) * t;
                for (int k = 0; k < set.Count; k++)
                {
                    var q = s.Local(p + set.Offset(k));
                    var at = new P2(q.X, q.Y);
                    if (staggered && res.Any(x => (x.At - at).Len < 3)) continue;
                    res.Add((at, set.Dia, set));
                }
                break;
            }
        }
        if (!laps) res.RemoveAll(a => res.Any(b => LapsInto(a.Set, b.Set) && (a.At - b.At).Len <= (a.Dia + b.Dia) / 2 + 10));
        return res;
    }

    /// <summary>Shufra a mbaron brenda gjatësisë së b-së, që nis më lart se a dhe vazhdon sipër saj.</summary>
    static bool LapsInto(RebarSet a, RebarSet b)
    {
        if (ReferenceEquals(a, b)) return false;
        double a0 = a.Curve.Min(q => q.Z), a1 = a.Curve.Max(q => q.Z), b0 = b.Curve.Min(q => q.Z), b1 = b.Curve.Max(q => q.Z);
        return b1 > a1 + 100 && b0 > a0 + 100 && b0 < a1 - 100;
    }

    /// <summary>Të gjitha shufrat e bashkësisë mbivendosen te maja me shufra që vazhdojnë lart: nuk është ndalim në nyje.</summary>
    public static bool LappedAtTop(ColumnStack s, RebarSet x)
    {
        double z = x.Curve.Max(q => q.Z) - 20; var up = s.Storeys.SelectMany(t => t.Long).Distinct().Where(y => LapsInto(x, y)).ToList(); if (up.Count == 0) return false;
        var at = s.Storeys.SelectMany(t => BarsAt(s, t, z, laps: true)).ToList();
        var mine = at.Where(b => ReferenceEquals(b.Set, x)).ToList();
        return mine.Count > 0 && mine.All(m => at.Any(b => up.Contains(b.Set) && (b.At - m.At).Len <= (b.Dia + m.Dia) / 2 + 30));
    }

    /// <summary>Kuota ku pritet prerja e katit: mbi mbivendosjen, nën kthesën.</summary>
    public static double CutZ(Storey st, Urim r)
    {
        double lap = st.Long.Count > 0 ? r.Of(st.Col).Lap(st.Long.Max(x => x.Dia)) : 0;
        double z = st.Z0 + st.Height * 0.5;
        z = Math.Max(z, st.Z0 + lap + 100);
        return Math.Min(z, st.Z1 - st.JointDepth - 300);
    }

    /// <summary>Zonat e stafave të katit: (z0, z1, hapi, Ø, numri).</summary>
    /// <summary>
    /// Zona e mbivendosjes në fund të katit i (EC8 5.6.3): nga soleta deri ku mbarojnë brenda katit shufrat që vijnë
    /// nga poshtë (edhe ankerat). DbL = Ø më i madh i shufrave që mbivendosen. Null te kati i parë (këmbë në themel)
    /// ose kur s'ka shufra që mbarojnë në kat. Punon edhe gjatë armimit (lexon hekurin e elementeve, jo vetëm Long).
    /// </summary>
    public static (double Top, double DbL)? LapZone(ColumnStack s, int i)
    {
        if (i <= 0 || i >= s.Storeys.Count) return null;
        var st = s.Storeys[i];
        var sets = s.Storeys.SelectMany(t => t.Col.Rebar.Concat(t.Long)).Distinct()
                    .Where(x => x.Role == BarRole.Long && x.Partition != ColumnDetailer.CapitalPartition && x.Curve.Count > 1).ToList();
        var ending = sets.Where(x => x.Curve.Min(q => q.Z) < st.Z0 - 1 && x.Curve.Max(q => q.Z) > st.Z0 + 1 && x.Curve.Max(q => q.Z) < st.Z1 - 1).ToList();
        if (ending.Count == 0) return null;
        var own = sets.Where(x => Math.Abs(x.Curve.Min(q => q.Z) - st.Z0) < 300 && x.Curve.Max(q => q.Z) > st.Z0 + 1).ToList();
        // copat e zhvendosura (Objekti D) që vazhdojnë drejt nëpër soletë nuk bëjnë mbivendosje mbi të: mbivendosja e tyre
        // është në mes të katit (MidLaps). Mbivendosje mbi soletë ka vetëm kur aty fillojnë shufra (kthesë, reduktim).
        if (own.Count == 0 && ending.All(x => x.Group > 0)) return null;
        double dbl = ending.Concat(own).Max(x => x.Dia);
        return (Math.Min(ending.Max(x => x.Curve.Max(q => q.Z)), st.Z1), dbl);
    }

    /// <summary>
    /// Mbivendosjet e copave të zhvendosura (Objekti D) brenda katit i, jo mbi soletë: dy copa në të njëjtën vijë që
    /// mbivendosen. (Z0, Z1) = zona e mbivendosjes, DbL = Ø më i madh. Punon edhe gjatë armimit (lexon hekurin e elementeve).
    /// </summary>
    public static List<(double Z0, double Z1, double DbL)> MidLaps(ColumnStack s, int i)
    {
        var res = new List<(double Z0, double Z1, double DbL)>();
        if (i < 0 || i >= s.Storeys.Count) return res;
        var st = s.Storeys[i];
        var runs = new List<(P2 Xy, double Lo, double Hi, double D)>();
        foreach (var x in s.Storeys.SelectMany(t => t.Col.Rebar.Concat(t.Long)).Distinct().Where(x => x.Group > 0 && x.Role == BarRole.Long))
            for (int k = 0; k < x.Count; k++)
            {
                var loc = x.Curve.Select(q => s.Local(q + x.Offset(k))).ToList();
                // pjesa vertikale më e gjatë e copës
                double best = 0; (P2, double, double) seg = default;
                for (int m = 1; m < loc.Count; m++)
                {
                    var a = loc[m - 1]; var b = loc[m];
                    if (new P2(b.X - a.X, b.Y - a.Y).Len > 1 || b.Z - a.Z <= best) continue;
                    best = b.Z - a.Z; seg = (new P2(a.X, a.Y), a.Z, b.Z);
                }
                if (best > 0) runs.Add((seg.Item1, seg.Item2, seg.Item3, x.Dia));
            }
        foreach (var a in runs)
            foreach (var b in runs)
            {
                if ((a.Xy - b.Xy).Len > 3 || b.Lo <= a.Lo + 1 || b.Lo >= a.Hi - 1) continue;
                if (b.Lo < st.Z0 + 1 || b.Lo > st.Z1 - 1) continue;
                double z0 = b.Lo, z1 = Math.Min(a.Hi, b.Hi), d = Math.Max(a.D, b.D);
                int j = res.FindIndex(x => z0 <= x.Z1 + 1 && z1 >= x.Z0 - 1);
                if (j >= 0) res[j] = (Math.Min(res[j].Z0, z0), Math.Max(res[j].Z1, z1), Math.Max(res[j].DbL, d));
                else res.Add((z0, z1, d));
            }
        return res.OrderBy(x => x.Z0).ToList();
    }

    public static List<(double Z0, double Z1, double S, double Dia, int N)> StirrupZones(Storey st)
    {
        var zones = new List<(double, double, double, double, int)>();
        foreach (var x in st.Stirrups.OrderBy(x => x.Curve.Count > 0 ? x.Curve.Min(p => p.Z) : 0))
        {
            if (x.Curve.Count == 0) continue;
            double z0 = x.Curve.Min(p => p.Z), z1 = z0 + x.Dist.Z;
            double sp = x.Spacing > 0 ? x.Spacing : (x.Count > 1 ? x.Dist.Z / (x.Count - 1) : 0);
            if (zones.Any(q => Math.Abs(q.Item1 - z0) < 10 && Math.Abs(q.Item2 - z1) < 10)) continue;
            zones.Add((z0, z1, sp, x.Dia, x.Count));
        }
        return zones;
    }

    /// <summary>
    /// Kufijtë e zonave të stafave të katit (një më shumë se zonat), të njëjtë te fleta, te dritarja e armimit dhe te tabela e saj: zona e dendur
    /// mbaron te stafa e saj e fundit, sipër nis te e para, në 5 cm të plotë; <paramref name="joint"/> = zona j është nyja dhe nis te faqja e poshtme e traut.
    /// </summary>
    public static List<double> StirrupBorders(Storey st, IReadOnlyList<(double Z0, double Z1, double S)> zones, Func<int, bool>? joint = null)
    {
        var b = new List<double> { st.Z0 };
        for (int j = 1; j < zones.Count; j++)
        {
            var (a, c) = (zones[j - 1], zones[j]); double z = a.S < c.S - 1 ? a.Z1 : a.S > c.S + 1 ? c.Z0 : (a.Z1 + c.Z0) / 2;
            double at = joint?.Invoke(j) == true ? st.Z1 - st.JointDepth : st.Z0 + Num.Round(z - st.Z0, 50);
            b.Add(at > b[^1] + 1 && at < st.Z1 - 1 ? at : st.Z0 + Num.Round(z - st.Z0, 10));
        }
        b.Add(st.Z1); return b;
    }

    public static bool Inside(List<P3> poly, P2 p, double grow = 0)
    {
        bool c = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            var a = poly[i]; var b = poly[j];
            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) c = !c;
        }
        if (c || grow <= 0) return c;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            if (DistToSeg(p, poly[j].XY, poly[i].XY) <= grow) return true;
        return false;
    }

    public static double DistToSeg(P2 p, P2 a, P2 b)
    {
        var ab = b - a; double l2 = ab.Dot(ab);
        if (l2 < 1e-9) return (p - a).Len;
        double t = Math.Clamp((p - a).Dot(ab) / l2, 0, 1);
        return (p - (a + ab * t)).Len;
    }
}
