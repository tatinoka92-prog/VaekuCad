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
    public string BaseName { get; set; } = "";
    public string TopName { get; set; } = "";
    /// <summary>Lartësia e nyjes lart: trau/soleta më e lartë që takon kolonën + pllaka e trashësimit + kapiteli.</summary>
    public double JointDepth { get; set; }
    /// <summary>Vetëm trau/soleta (pa kapitelin), mm.</summary>
    public double SlabDepth { get; set; }
    /// <summary>Kuota ku fillon kapiteli (fundi i pjesës së zgjeruar); = Z1 − JointDepth.</summary>
    public double CapitalBottom => Z1 - JointDepth;
    public List<RebarSet> Long { get; } = new();
    public List<RebarSet> Stirrups { get; } = new();
    public List<RebarSet> Other { get; } = new();
    /// <summary>Prerja e katit në koordinatat lokale të kolonës (me zhvendosjen ndaj katit të parë).</summary>
    public Section Sec { get; set; } = null!;
    public Capital? Capital => Col.Capital;
    public double B => Sec.B;
    public double H => Sec.H;
    public double Height => Z1 - Z0;
}

/// <summary>Kolona e plotë në një pozicion plani (të gjithë katet njëri mbi tjetrin).</summary>
public sealed class ColumnStack
{
    public P2 At { get; init; }
    public double Angle { get; init; }
    public List<Storey> Storeys { get; } = new();
    /// <summary>Mbështetja poshtë katit të parë: themeli/radieri, soleta, ose trau transferues (Cat.Beam).</summary>
    public Element? Foundation { get; set; }
    /// <summary>"themel", "soletë" ose "tra transferues".</summary>
    public string SupportKind { get; set; } = "themel";
    public bool OnTransferBeam => SupportKind == "tra transferues";
    public double FoundTop { get; set; }
    public double FoundBot { get; set; }
    public string Signature { get; set; } = "";
    public string Mark { get; set; } = "";
    /// <summary>Kryqëzimi i akseve (B/3) për mesazhet.</summary>
    public string Where { get; set; } = "";

    public P2 Ux => new(Math.Cos(Angle), Math.Sin(Angle));
    public P2 Uy => Ux.Perp;
    /// <summary>Koordinatat lokale (u sipas b, v sipas h, z).</summary>
    public P3 Local(P3 p) { var d = p.XY - At; return new P3(d.Dot(Ux), d.Dot(Uy), p.Z); }
    public P3 Global(double u, double v, double z) { var q = At + Ux * u + Uy * v; return new P3(q.X, q.Y, z); }
    public P3 GlobalDir(double u, double v, double z) { var q = Ux * u + Uy * v; return new P3(q.X, q.Y, z); }
    public double Bottom => Math.Min(FoundBot, Storeys[0].Z0);
    public double Top => Storeys[^1].Z1;
    /// <summary>Kontura globale e katit të fundit (për lidhjen e katit tjetër).</summary>
    internal List<P2> TopOutline { get; set; } = new();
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
            var global = sec.Outline.Select(q => at + q.Rot(c.Angle)).ToList();
            // kati sipër i përket kolonës poshtë kur qendra e tij është brenda prerjes poshtë (edhe me reduktim ekscentrik)
            var s = stacks.Where(k => Math.Abs(k.Storeys[^1].Z1 - c.P1.Z) <= Tol
                                      && ((k.At - at).Len <= Tol || Geo.Inside(k.TopOutline, at)))
                          .OrderBy(k => (k.At - at).Len).FirstOrDefault();
            if (s is null) { s = new ColumnStack { At = at, Angle = c.Angle }; stacks.Add(s); }
            s.TopOutline = global;
            var st = new Storey
            {
                Col = c, Z0 = c.P1.Z, Z1 = c.P2.Z,
                Sec = sec.Map(q => { var l = s.Local(new P3(at.X + q.Rot(c.Angle).X, at.Y + q.Rot(c.Angle).Y, 0)); return new P2(l.X, l.Y); }),
            };
            st.BaseName = c.BaseLevel.Length > 0 ? c.BaseLevel : p.LevelAt(st.Z0)?.Name ?? Num.Level(st.Z0);
            st.TopName = c.TopLevel.Length > 0 ? c.TopLevel : p.LevelAt(st.Z1)?.Name ?? Num.Level(st.Z1);
            foreach (var rb in c.Rebar)
                (rb.Partition == ColumnDetailer.CapitalPartition ? st.Other
                    : rb.Role switch { BarRole.Long => st.Long, BarRole.Stirrup => st.Stirrups, _ => st.Other }).Add(rb);
            s.Storeys.Add(st);
        }
        foreach (var s in stacks)
        {
            s.Where = GridRef.Label(p, s.At);
            foreach (var st in s.Storeys)
            {
                st.SlabDepth = JointDepth(p, s, st, r);
                st.JointDepth = st.SlabDepth;
                if (st.Capital is { } cap)
                    st.JointDepth += (cap.HasDrop ? cap.DropT : 0) + (cap.HasHead ? cap.Depth : 0);
            }
            var z0 = s.Storeys[0].Z0;
            var f = p.Elements.Where(e => e.Cat is Cat.Foundation or Cat.Slab && e.Outline.Count >= 3
                                           && Math.Abs(e.Outline[0].Z - z0) <= 150 && Inside(e.Outline, s.At))
                              .OrderByDescending(e => e.Cat == Cat.Foundation).FirstOrDefault();
            // kolona që fillon mbi një tra (pa themel poshtë): trau transferues është mbështetja dhe ankorimi
            var tb = f is { Cat: Cat.Foundation } ? null : TransferBeam(p, s, z0);
            if (tb is not null)
            {
                s.Foundation = tb;
                s.SupportKind = "tra transferues";
                s.FoundTop = Math.Max(tb.P1.Z, tb.P2.Z);
                s.FoundBot = s.FoundTop - tb.H;
                continue;
            }
            s.Foundation = f;
            s.SupportKind = f is { Cat: Cat.Slab } ? "soletë" : "themel";
            s.FoundTop = f?.Outline[0].Z ?? z0;
            s.FoundBot = s.FoundTop - (f?.B > 0 ? f.B : r.DefaultFoundation);
        }
        return stacks;
    }

    /// <summary>
    /// Trau nën kolonë: maja e traut në fundin e kolonës (±150 mm), aksi i traut kalon nën qendrën e kolonës
    /// (brenda B/2 + 50) dhe kolona nuk është në skajin e traut (mbështetjet e tij). Më i larti fiton.
    /// </summary>
    public static Element? TransferBeam(VkProject p, ColumnStack s, double z0) =>
        p.Of(Cat.Beam).Where(b => b.H > 0 && Math.Abs(Math.Max(b.P1.Z, b.P2.Z) - z0) <= 150
                                  && DistToSeg(s.At, b.P1.XY, b.P2.XY) <= b.B / 2 + 50
                                  && Math.Min((s.At - b.P1.XY).Len, (s.At - b.P2.XY).Len) > Math.Max(s.Storeys[0].B, s.Storeys[0].H))
                      .OrderByDescending(b => b.H).FirstOrDefault();

    /// <summary>Lartësia e nyjes në majë të katit: trau më i lartë ose soleta që takon kolonën.</summary>
    static double JointDepth(VkProject p, ColumnStack s, Storey st, Urim r)
    {
        double d = 0;
        double reach = Math.Max(st.B, st.H) / 2 + 100;
        foreach (var b in p.Of(Cat.Beam))
        {
            if (Math.Abs(Math.Max(b.P1.Z, b.P2.Z) - st.Z1) > 100) continue;
            if (DistToSeg(s.At, b.P1.XY, b.P2.XY) <= reach) d = Math.Max(d, b.H);
        }
        foreach (var sl in p.Of(Cat.Slab))
            if (sl.Outline.Count >= 3 && Math.Abs(sl.Outline[0].Z - st.Z1) <= 100 && Inside(sl.Outline, s.At, reach))
                d = Math.Max(d, sl.B);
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
            foreach (var m in g.Members) m.Mark = mark;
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
                        Length = Num.Up(set.BarLength, 10), Sketch = Sketch(g.Rep, set), Sample = set,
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
            sb.Append(Math.Round((x.Curve[i] - x.Curve[i - 1]).Len / 10)).Append(',');
        sb.Append('|').Append(Math.Round(x.BarLength / 10));
        return sb.ToString();
    }

    /// <summary>Nënshkrimi i kolonës: katet, seksionet dhe armimi në koordinata lokale.</summary>
    public static string Signature(ColumnStack s)
    {
        var sb = new StringBuilder();
        if (s.SupportKind != "themel") sb.Append($"<{s.SupportKind}:{Math.Round(s.FoundTop / 10)}:{Math.Round(s.FoundBot / 10)}>");
        foreach (var st in s.Storeys)
        {
            sb.Append($"[{Math.Round(st.Z0 / 10)}:{Math.Round(st.Z1 / 10)}:{st.Sec.Key}");
            if (st.Capital is { } cap) sb.Append($":cap{cap.Kind}{Math.Round(cap.B)}x{Math.Round(cap.H)}x{Math.Round(cap.Depth)}/{Math.Round(cap.DropB)}x{Math.Round(cap.DropH)}x{Math.Round(cap.DropT)}");
            var sets = st.Long.Concat(st.Stirrups).Concat(st.Other).Select(x =>
            {
                var k = new StringBuilder();
                k.Append(x.Dia).Append('x').Append(x.Count).Append('/').Append(Math.Round(x.Spacing)).Append(':');
                foreach (var p in x.Curve) { var l = s.Local(p); k.Append($"{Math.Round(l.X / 10)},{Math.Round(l.Y / 10)},{Math.Round(l.Z / 10)};"); }
                var d = s.Local(s.At.ToP3() + x.Dist) ; k.Append($"d{Math.Round(d.X / 10)},{Math.Round(d.Y / 10)},{Math.Round(x.Dist.Z / 10)}");
                return k.ToString();
            }).OrderBy(x => x, StringComparer.Ordinal);
            foreach (var k in sets) sb.Append('{').Append(k).Append('}');
            sb.Append(']');
        }
        return sb.ToString();
    }

    static P3 ToP3(this P2 p) => new(p.X, p.Y, 0);

    /// <summary>
    /// Skica e shufrës në 2D (mm reale). Gjatësoret: profili (w, z) në rrafshin e kthesave;
    /// stafat: forma në plan (u, v).
    /// </summary>
    public static List<P2> Sketch(ColumnStack s, RebarSet x)
    {
        var loc = x.Curve.Select(s.Local).ToList();
        if (loc.Count == 0) return new();
        if (x.Role == BarRole.Stirrup) return loc.Select(p => new P2(p.X, p.Y)).ToList();
        var p0 = loc[0];
        // drejtimi kryesor horizontal i shmangies
        P2 dir = new(0, 0);
        foreach (var p in loc) { var d = new P2(p.X - p0.X, p.Y - p0.Y); if (d.Len > dir.Len) dir = d; }
        var u = dir.Len < 1 ? new P2(1, 0) : dir.Unit;
        return loc.Select(p => new P2(new P2(p.X - p0.X, p.Y - p0.Y).Dot(u), p.Z - p0.Z)).ToList();
    }

    /// <summary>Pozitat e shufrave gjatësore në prerjen z (koordinata lokale u,v).</summary>
    public static List<(P2 At, double Dia, RebarSet Set)> BarsAt(ColumnStack s, Storey st, double z)
    {
        var res = new List<(P2, double, RebarSet)>();
        foreach (var set in st.Long)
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
                    res.Add((new P2(q.X, q.Y), set.Dia, set));
                }
                break;
            }
        }
        return res;
    }

    /// <summary>Kuota ku pritet prerja e katit: mbi mbivendosjen, nën kthesën.</summary>
    public static double CutZ(Storey st, Urim r)
    {
        double lap = st.Long.Count > 0 ? r.Lap(st.Long.Max(x => x.Dia)) : 0;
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
        var own = sets.Where(x => Math.Abs(x.Curve.Min(q => q.Z) - st.Z0) < 300 && x.Curve.Max(q => q.Z) > st.Z0 + 1);
        double dbl = ending.Concat(own).Max(x => x.Dia);
        return (Math.Min(ending.Max(x => x.Curve.Max(q => q.Z)), st.Z1), dbl);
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
