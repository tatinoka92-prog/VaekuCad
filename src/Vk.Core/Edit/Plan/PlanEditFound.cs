using System.Text.RegularExpressions;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Themelet ndjekin atë që mbajnë: themeli dhe koka me pilotat e saj shkojnë me kolonën, shiriti me murin.</summary>
public static partial class PlanEdit
{
    static readonly Regex LastNum = new(@"\d+(?:[.,]\d+)?(?=\D*$)");

    /// <summary>Pilotat që mban një kokë (ose radier) me këtë konturë dhe kuotë; radieri mban edhe ato nën gropat e tij, me kokën te fundi i tyre.</summary>
    internal static List<Element> PilesOf(VkProject p, Element cap, bool pits = true)
    {
        if (cap.Outline.Count < 3) return new(); var piles = p.Of(Cat.Foundation).Where(PileDesign.IsPile).ToList(); if (piles.Count == 0) return piles; var kind = PlanSheet.KindOf(cap); if (kind == SlabKind.Pit) { var g = PitDesign.BlockOf(cap); return piles.Where(e => g.Holds(e.P2)).ToList(); }
        var o = cap.Outline.Select(q => q.XY).ToList(); double top = cap.Outline.Max(q => q.Z), low = top - Math.Max(cap.B, 300) - 500; var under = kind == SlabKind.Raft ? PitDesign.Blocks(p).Where(g => g.Top < top - 1 && g.Top > top - 6000).ToList() : new();
        return piles.Where(e => Geo.Inside(o, e.P2.XY) && (under.Any(g => g.Holds(e.P2)) ? pits : e.P2.Z <= top + 1 && e.P2.Z >= low)).ToList();
    }

    /// <summary>Gropat dhe kokat e pilotave para një ndryshimi; null kur projekti nuk ka pilota.</summary>
    static (List<PitDesign.Block> Pits, Dictionary<string, P3> Heads)? PitsBefore(VkProject p, PlanOp op)
    {
        var heads = p.Of(Cat.Foundation).Where(PileDesign.IsPile).ToDictionary(e => e.Id, e => e.P2); if (heads.Count == 0 && !(op.Els?.Any(PileDesign.IsPile) ?? false)) return null; return (PitDesign.Blocks(p), heads);
    }

    /// <summary>
    /// Koka e pilotës ndjek fundin e gropës së ashensorit: ulet kur gropa vjen mbi të (ose kur pilota vendoset nën gropë) dhe ngrihet te radieri kur gropa largohet.
    /// Fundi i pilotës mbetet te kuota e vet.
    /// </summary>
    static void PitPiles(Ctx x, List<PitDesign.Block> before, Dictionary<string, P3> heads)
    {
        var p = x.P; var after = PitDesign.Blocks(p); if (before.Count == 0 && after.Count == 0) return; var rafts = p.Elements.Where(e => e.Cat is Cat.Foundation or Cat.Slab && e.Outline.Count >= 3 && PlanSheet.KindOf(e) == SlabKind.Raft).ToList(); int down = 0, up = 0; double zd = 0, zu = 0; Element? first = null;
        foreach (var e in p.Of(Cat.Foundation).Where(PileDesign.IsPile).ToList())
        {
            bool old = heads.TryGetValue(e.Id, out var h0); var was = old ? before.FirstOrDefault(g => g.Over(h0.XY)) : null; var now = after.FirstOrDefault(g => g.Over(e.P2.XY)); if (was is null && now is null) continue;
            if (old && (h0.XY - e.P2.XY).Len < 1 && (was is null ? now is null : was.Same(now))) continue;
            if (rafts.FirstOrDefault(f => Geo.Inside(f.Outline.Select(q => q.XY).ToList(), e.P2.XY)) is not { } raft) continue; double top = raft.Outline.Max(q => q.Z), hr = raft.B > 0 ? raft.B : Urim.Default.DefaultFoundation;
            // koka brenda betonit të radierit, te gropa që e mbante, te gropa e re (e vizatuar aty) ose pak nën radier
            double zh = e.P2.Z, b0 = top - hr, from = zh <= top + 1 && zh >= b0 - 1 ? b0 : was is not null && was.Holds(h0) ? was.Bottom : now is not null && now.Holds(e.P2) ? now.Bottom : zh < b0 && zh >= b0 - 500 ? b0 : double.NaN; if (double.IsNaN(from)) continue; double d = (now?.Bottom ?? top - hr) - from; if (Math.Abs(d) < 1) continue;
            e.P2 = new P3(e.P2.X, e.P2.Y, e.P2.Z + d); if (e.P2.Z - e.P1.Z < 5 * e.B) e.P1 = new P3(e.P1.X, e.P1.Y, e.P1.Z + d); x.Res.Changed.Add(e.Id); first ??= e; if (d < 0) { down++; zd = e.P2.Z; } else { up++; zu = e.P2.Z; }
        }
        if (down > 0) x.Say(first!, "pilotat nën gropë: koka ulet te fundi i saj", $"{down} · {Num.Level(zd)}"); if (up > 0) x.Say(first!, "pilotat pa gropë sipër: koka ngrihet te radieri", $"{up} · {Num.Level(zu)}");
    }

    /// <summary>Fshirja: koka i merr pilotat me vete; themeli që mbetet pa kolonën ose murin e vet tregohet, nuk fshihet vetë.</summary>
    static void FoundLeft(Ctx x, HashSet<Element> set)
    {
        var p = x.P; foreach (var f in x.Set.Where(f => f.Cat == Cat.Foundation && f.Outline.Count >= 3 && PlanSheet.KindOf(f) != SlabKind.Pit).ToList()) foreach (var q in PilesOf(p, f)) if (set.Add(q)) x.Set.Add(q);
        foreach (var f in p.Of(Cat.Foundation).Where(f => !set.Contains(f) && f.Outline.Count >= 3 && (Footings.IsPad(f) || PileDesign.IsCap(f) || Footings.IsStrip(f))))
        {
            var o = f.Outline.Select(q => q.XY).ToList(); double top = f.Outline.Max(q => q.Z); bool On(Element e) => e.Role.Length == 0 && e.Cat is Cat.Column or Cat.Wall && Math.Abs(Math.Min(e.P1.Z, e.P2.Z) - top) <= 200 && Geo.Inside(o, e.Cat == Cat.Wall ? (e.P1.XY + e.P2.XY) / 2 : (e.P1.Z <= e.P2.Z ? e.P1 : e.P2).XY);
            if (x.Set.FirstOrDefault(On) is { } gone && !p.Elements.Any(e => !set.Contains(e) && On(e))) x.Say(f, $"mbetet pa {(gone.Cat == Cat.Wall ? "murin" : "kolonën")} {x.Name(gone)}", "", Impact.Bad);
        }
    }

    /// <summary>
    /// Themelet nën kolonat dhe muret që u zhvendosën ose u rrotulluan. <paramref name="was"/>: pozita e vjetër (fillimi dhe fundi) e çdo elementi
    /// të zgjedhur; <paramref name="place"/>: vendi i ri i një pike që i takon atij elementi.
    /// </summary>
    static void FoundFollow(Ctx x, Dictionary<Element, (P2 A, P2 B)> was, HashSet<Element> set, Func<Element, P2, P2> place, bool rigid)
    {
        var p = x.P; var plates = p.Of(Cat.Foundation).Where(f => !set.Contains(f) && f.Outline.Count >= 3 && (Footings.IsPad(f) || PileDesign.IsCap(f) || Footings.IsStrip(f))).ToList(); if (plates.Count == 0) return;
        double Low(Element e) => Math.Min(e.P1.Z, e.P2.Z);
        foreach (var f in plates)
        {
            var o = f.Outline.Select(q => q.XY).ToList(); double top = f.Outline.Max(q => q.Z); bool On(Element e, P2 q) => Math.Abs(Low(e) - top) <= 200 && Geo.Inside(o, q);
            var cols = was.Where(w => w.Key.Cat == Cat.Column && On(w.Key, w.Value.A)).Select(w => w.Key).ToList(); var walls = was.Where(w => w.Key.Cat == Cat.Wall && On(w.Key, (w.Value.A + w.Value.B) / 2)).Select(w => w.Key).ToList();
            var by = cols.Count > 0 ? cols[0] : walls.FirstOrDefault(); if (by is null) continue;
            var stay = p.Elements.Where(e => !set.Contains(e) && e.Role.Length == 0 && (e.Cat == Cat.Column && On(e, e.P1.XY) || cols.Count == 0 && e.Cat == Cat.Wall && On(e, (e.P1.XY + e.P2.XY) / 2))).ToList();
            var v = place(by, was[by].A) - was[by].A; bool same = cols.Concat(walls).All(e => (place(e, was[e].A) - was[e].A - v).Len < 1 && (place(e, was[e].B) - was[e].B - v).Len < 1);
            if (stay.Count > 0) { x.Say(f, $"nuk e ndjek {x.Name(by)}, sepse mban edhe {x.Name(stay[0])}", "", Impact.Bad); continue; }
            var piles = PileDesign.IsCap(f) ? PilesOf(p, f).Where(e => !set.Contains(e)).ToList() : new();
            // rrotullimi: gjithë themeli si trup; muri i zgjatur nga një skaj: secili skaj i shiritit me skajin e murit
            Func<P2, P2> to = q => place(by, q);
            if (!rigid && cols.Count == 0 && !same && walls.Count == 1) { var (a, b) = was[by]; var u = (b - a).Unit; double len = (b - a).Len; to = q => (q - a).Dot(u) < len / 2 ? place(by, a) + (q - a) : place(by, b) + (q - b); }
            for (int i = 0; i < f.Outline.Count; i++) f.Outline[i] = At(to(f.Outline[i].XY), f.Outline[i].Z);
            foreach (var h in f.Holes) for (int i = 0; i < h.Count; i++) h[i] = At(to(h[i].XY), h[i].Z);
            foreach (var e in piles) { e.P1 = At(to(e.P1.XY), e.P1.Z); e.P2 = At(to(e.P2.XY), e.P2.Z); x.Res.Changed.Add(e.Id); }
            x.Res.Changed.Add(f.Id); x.Say(f, $"ndjek {x.Name(by)}", piles.Count > 0 ? $"me {piles.Count} pilota" : "");
        }
    }

    /// <summary>Lartësia e re e themelit: numri i fundit i tipit është lartësia, dhe pilotat nën të zbresin me fundin e tij.</summary>
    static void Thicken(Ctx x, Element f, double was)
    {
        double d = f.B - was; if (Math.Abs(d) < 0.5 || f.Cat != Cat.Foundation || f.Outline.Count < 3) return;
        if (LastNum.Match(f.Type) is { Success: true } m && m.Value == Cm(was)) f.Type = f.Type[..m.Index] + Cm(f.B) + f.Type[(m.Index + m.Length)..];
        double b = f.B; f.B = Math.Max(was, b); var piles = PlanSheet.KindOf(f) == SlabKind.Pit ? new() : PilesOf(x.P, f, false); f.B = b;
        foreach (var e in piles) { e.P1 = new P3(e.P1.X, e.P1.Y, e.P1.Z - d); e.P2 = new P3(e.P2.X, e.P2.Y, e.P2.Z - d); x.Res.Changed.Add(e.Id); }
        if (piles.Count > 0) x.Say(f, "pilotat zbresin me fundin", $"{Cm(d)} cm");
    }
}
