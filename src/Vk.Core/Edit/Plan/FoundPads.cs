using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Vendi i kolonës te themeli i vet: në mes, ose me faqen te kufiri i pronës (drejtimet sipas boshteve të kolonës).</summary>
public enum PadSide { Mid, Left, Right, Down, Up }

/// <summary>Çfarë kërkon përdoruesi për themelin; 0 = e gjen programi.</summary>
public sealed record PadSpec(double B = 0, double L = 0, double H = 0, PadSide Side = PadSide.Mid, double TieB = 400, double TieH = 700);

/// <summary>Themeli i gjetur për një kolonë (ose disa afër njëra-tjetrës, ose për një mur): kontura, përmasat dhe kontrolli i tij.</summary>
public sealed class PadPlan
{
    public List<Element> On { get; init; } = new();
    public List<P2> Poly { get; init; } = new();
    /// <summary>Përmasat në boshtet e themelit dhe lartësia (mm). Shiriti: B = gjerësia, L = gjatësia.</summary>
    public double B { get; init; }
    public double L { get; init; }
    public double H { get; init; }
    /// <summary>Forca në shfrytëzim: kN; shiriti kN/m.</summary>
    public double N { get; init; }
    public bool Midas { get; init; }
    public double Sigma { get; init; }
    public double Allow { get; init; }
    public double Punch { get; init; }
    public double Shear { get; init; }
    public bool Ok { get; init; }
    public string Why { get; init; } = "";
    public bool Strip { get; init; }
    /// <summary>Pllakë e përbashkët nën një kafaz (mure që mbyllin një pus): radier i vogël.</summary>
    public bool Core { get; init; }
    /// <summary>Trau balancues i themelit te kufiri.</summary>
    public (P2 A, P2 B)? Strap { get; init; }
    public string Size => Strip ? $"{Num.Cm(B)}×{Num.Cm(H)}" : $"{Num.Cm(B)}×{Num.Cm(L)}×{Num.Cm(H)}";
}

public static partial class FoundDraw
{
    const double PadStep = 100, MinPad = 1000, MaxPadH = 2000, Gap = 100, MaxStrip = 3000, MaxShared = 40e6;

    /// <summary>
    /// Themelet për këto kolona: secila me madhësinë e vet; ato që do të preknin njëra-tjetrën (ose një themel që është tashmë aty) bëhen
    /// një themel i përbashkët (deri 4 kolona). <paramref name="replaced"/>: themelet ekzistuese që zëvendësohen.
    /// </summary>
    public static List<PadPlan> Pads(VkProject p, Urim r, FootLoads n, IReadOnlyList<Element> cols, PadSpec s, double z, out List<string> replaced)
    {
        replaced = Own(p, cols, z).Select(e => e.Id).ToList(); var gone = replaced.ToHashSet(); r = r.For(p.Info); var made = cols.Select(c => Pad(p, r, n, new[] { c }, s, z)).ToList();
        var there = Plates(p).Where(f => !gone.Contains(f.Id) && Footings.IsPad(f) && Math.Abs(f.Outline.Max(q => q.Z) - z) <= 200).Select(f => (F: f, Poly: f.Outline.Select(q => q.XY).ToList())).ToList(); var feet = Feet(p, z);
        // ata që preken bashkohen, derisa të mos preket më asnjë
        for (int guard = 0; guard < 60; guard++)
        {
            bool any = false;
            for (int i = 0; i < made.Count && !any; i++)
            {
                int j = made.FindIndex(i + 1, o => Touch(made[i].Poly, o.Poly) && made[i].On.Count + o.On.Count <= 4); if (j < 0) continue; var on = made[i].On.Concat(made[j].On).Distinct().ToList(); if (on.Count > 4) continue;
                var m = Pad(p, r, n, on, s with { Side = PadSide.Mid, B = 0, L = 0 }, z); if (m.B * m.L > MaxShared) continue; made.RemoveAt(j); made[i] = m; any = true;
            }
            for (int i = 0; i < made.Count && !any; i++)
            {
                int j = there.FindIndex(o => Touch(made[i].Poly, o.Poly)); if (j < 0) continue; var f = there[j]; var on = made[i].On.Concat(feet.Where(c => Geo.Inside(f.Poly, Base(c).XY))).Distinct().ToList(); if (on.Count > 4) continue;
                var m = Pad(p, r, n, on, s with { Side = PadSide.Mid, B = 0, L = 0 }, z); if (m.B * m.L > MaxShared) continue; replaced.Add(f.F.Id); there.RemoveAt(j); made[i] = m; any = true;
            }
            if (!any) break;
        }
        for (int i = 0; i < made.Count; i++)
            if (made.Where((o, j) => j != i && Touch(made[i].Poly, o.Poly)).Any() || there.Any(o => Touch(made[i].Poly, o.Poly)))
                made[i] = With(made[i], false, "themelet mbivendosen: këtu duhet radier ose trarë themeli");
        return made;
    }

    /// <summary>Themelet dhe kokat (me pilotat) që mbajnë vetëm këto kolona: zëvendësohen kur aty vihet një themel tjetër.</summary>
    internal static List<Element> Own(VkProject p, IReadOnlyList<Element> cols, double z)
    {
        var feet = Feet(p, z); var res = new List<Element>();
        foreach (var f in Plates(p).Where(f => (Footings.IsPad(f) || PileDesign.IsCap(f)) && Math.Abs(f.Outline.Max(q => q.Z) - z) <= 300))
        {
            var o = f.Outline.Select(q => q.XY).ToList(); var on = feet.Where(c => Geo.Inside(o, Base(c).XY)).ToList(); if (on.Count == 0 || !on.All(cols.Contains)) continue;
            res.Add(f); if (PileDesign.IsCap(f)) res.AddRange(PlanEdit.PilesOf(p, f));
        }
        return res;
    }

    /// <summary>
    /// Themelet e veçuara që nuk kalojnë me forcat e tanishme (pas analizës), të rritura aq sa duhet: gjerësia me hap 10 cm derisa toka mban,
    /// lartësia derisa kalojnë shpimi, prerja, përkulja dhe ankerat. Themelet me të njëjtat përmasa rriten bashkë, që tipi të mbetet një;
    /// asnjë nuk zvogëlohet. Kthen vetëm ato që ndryshojnë, me themelin që zëvendësojnë.
    /// </summary>
    public static List<(Element Old, PadPlan New)> Fit(VkProject p, Urim r, FootLoads n)
    {
        r = r.For(p.Info); var all = Plates(p).Where(Footings.IsPad).ToList(); var res = new List<(Element Old, PadPlan New)>(); double Top(Element f) => f.Outline.Max(q => q.Z);
        var jobs = all.Select(f => { var o = f.Outline.Select(q => q.XY).ToList(); var on = Feet(p, Top(f)).Where(c => Geo.Inside(o, Base(c).XY)).ToList(); return (F: f, Poly: o, On: on, Size: SizeOf(p, on, o)); }).Where(j => j.On.Count is > 0 and <= 4 && j.Size.B > 0).ToList();
        foreach (var g in jobs.GroupBy(j => (B: Math.Round(j.Size.B), L: Math.Round(j.Size.L), H: Math.Round(j.F.B), Many: j.On.Count > 1)))
        {
            if (g.All(j => Now(j.F, j.On))) continue;
            double b = g.Key.B, l = g.Key.L, h = g.Key.H; List<PadPlan> made = new();
            for (int i = 0; i < 60; i++)
            {
                made = g.Select(j => Pad(p, r, n, j.On, new PadSpec(b, l, h, j.Size.Side), Top(j.F))).ToList(); if (g.Zip(made).All(x => x.Second.Ok || x.First.Size.Side != PadSide.Mid && x.Second.Strap is null)) break;
                if (made.Any(m => m.Sigma > m.Allow + 0.5)) { b += PadStep; l += PadStep; } else if (h < MaxPadH) h += PadStep; else break;
            }
            res.AddRange(g.Zip(made, (j, m) => (j.F, m)));
        }
        // ata që tani preken me një fqinj
        var gone = res.Select(x => x.Old).ToHashSet(); var stay = all.Where(f => !gone.Contains(f)).Select(f => f.Outline.Select(q => q.XY).ToList()).ToList();
        for (int i = 0; i < res.Count; i++) if (res.Where((o, j) => j != i && Touch(res[i].New.Poly, o.New.Poly)).Any() || stay.Any(o => Touch(res[i].New.Poly, o))) res[i] = (res[i].Old, With(res[i].New, false, "themelet mbivendosen: këtu duhet themel i përbashkët ose radier"));
        return res;

        // themeli siç është vizatuar, me forcat e tanishme
        bool Now(Element f, List<Element> on)
        {
            var o = f.Outline.Select(q => q.XY).ToList(); var ties = p.Of(Cat.Beam).Where(e => e.Type.Contains("BALANCUES") && Math.Abs(e.P1.Z - Top(f)) <= 300 && (Geo.Inside(o, e.P1.XY) || Geo.Inside(o, e.P2.XY))).ToList();
            var held = on.Concat(Feet(p, Top(f)).Where(c => !on.Contains(c) && ties.Any(t => (t.P1.XY - Base(c).XY).Len < 300 || (t.P2.XY - Base(c).XY).Len < 300))).ToList();
            return Footings.Run(Trial(p, r, n, held, ties.Prepend(f)), r).Pads.FirstOrDefault() is { Fail: false };
        }
    }

    /// <summary>Përmasat e një themeli drejtkëndësh në boshtet e kolonës së tij, dhe faqja e kolonës që bie te kufiri; B = 0 kur ka formë tjetër.</summary>
    static (double B, double L, PadSide Side) SizeOf(VkProject p, List<Element> on, List<P2> poly)
    {
        if (on.Count == 0) return default; double a = AngleOf(p, on); var c = Base(on[0]).XY; var b = Geo.BoundsOf(poly.Select(q => (q - c).Rot(-a))); double w = b.MaxX - b.MinX, l = b.MaxY - b.MinY;
        if (Math.Abs(Math.Abs(Geo.Area(poly)) - w * l) > 0.01 * w * l) return default; if (on.Count > 1) return (w, l, PadSide.Mid);
        var k = Geo.BoundsOf(Beams.ColumnFootprint(on[0]).Select(q => (q - c).Rot(-a))); bool At(double x, double y) => Math.Abs(x - y) < 30;
        return (w, l, At(b.MinX, k.MinX) ? PadSide.Left : At(b.MaxX, k.MaxX) ? PadSide.Right : At(b.MinY, k.MinY) ? PadSide.Down : At(b.MaxY, k.MaxY) ? PadSide.Up : PadSide.Mid);
    }

    /// <summary>Përmasat e një themeli të veçuar (mm) në boshtet e kolonës së tij; null kur ka formë tjetër ose nuk mban kolonë.</summary>
    public static (double B, double L)? PadSize(VkProject p, Element f) => PadFrame(p, f) is { } q ? (q.Size.B, q.Size.L) : null;

    /// <summary>Qendra dhe këndi i themelit me përmasat e reja: qendra mbetet, dhe te kufiri i pronës mbetet faqja.</summary>
    internal static (P2 At, double Angle)? PadAt(VkProject p, Element f, double b, double l)
    {
        if (PadFrame(p, f) is not { } q) return null; double a = AngleOf(p, q.On); var k = Geo.BoundsOf(q.Poly.Select(v => v.Rot(-a))); double x = (k.MinX + k.MaxX) / 2, y = (k.MinY + k.MaxY) / 2;
        switch (q.Size.Side) { case PadSide.Left: x = k.MinX + b / 2; break; case PadSide.Right: x = k.MaxX - b / 2; break; case PadSide.Down: y = k.MinY + l / 2; break; case PadSide.Up: y = k.MaxY - l / 2; break; }
        return (new P2(x, y).Rot(a), a);
    }

    static (List<Element> On, List<P2> Poly, (double B, double L, PadSide Side) Size)? PadFrame(VkProject p, Element f)
    {
        if (f.Outline.Count < 4 || !Footings.IsPad(f)) return null; var o = f.Outline.Select(q => q.XY).ToList(); var on = Feet(p, f.Outline.Max(q => q.Z)).Where(c => Geo.Inside(o, Base(c).XY)).ToList();
        var s = SizeOf(p, on, o); return s.B > 0 ? (on, o, s) : null;
    }

    static PadPlan With(PadPlan p, bool ok, string why) => new()
    { On = p.On, Poly = p.Poly, B = p.B, L = p.L, H = p.H, N = p.N, Midas = p.Midas, Sigma = p.Sigma, Allow = p.Allow, Punch = p.Punch, Shear = p.Shear, Ok = ok, Why = why, Strip = p.Strip, Core = p.Core, Strap = p.Strap };

    /// <summary>Dy themele me më pak se 10 cm mes tyre.</summary>
    static bool Touch(IReadOnlyList<P2> a, IReadOnlyList<P2> b)
    {
        Box x = Geo.BoundsOf(a), y = Geo.BoundsOf(b); if (x.MaxX + Gap < y.MinX || y.MaxX + Gap < x.MinX || x.MaxY + Gap < y.MinY || y.MaxY + Gap < x.MinY) return false;
        return a.Any(q => Geo.Inside(b, q) || Geo.DistToPoly(b, q) < Gap) || b.Any(q => Geo.Inside(a, q) || Geo.DistToPoly(a, q) < Gap)
            || Enumerable.Range(0, a.Count).Any(i => Enumerable.Range(0, b.Count).Any(j => Geo.Intersect(a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count], out _)));
    }

    /// <summary>Drejtimi i themelit: sipas kolonës; për disa kolona sipas vijës që i lidh.</summary>
    static double AngleOf(VkProject p, IReadOnlyList<Element> on)
    {
        double a = on[0].Angle;
        if (on.Count > 1) { var (x, y) = on.SelectMany(c => on.Select(o => (c, o))).OrderByDescending(q => (Base(q.c).XY - Base(q.o).XY).Len).First(); var u = (Base(y).XY - Base(x).XY).Unit; a = Math.Atan2(u.Y, u.X); }
        else if (Section.Of(on[0]).Kind == ShapeKind.Circle) return Directions(p).OrderBy(d => d).First();
        // pak gradë larg një aksi: ndiqet aksi
        foreach (double d in Directions(p)) foreach (double k in new[] { -Math.PI, 0, Math.PI }) if (Math.Abs(a - d - k) < 0.09) return d;
        return a;
    }

    /// <summary>
    /// Themeli i një ose disa kolonave: kontura me të njëjtën dalje në të katër anët rreth forcës, e rritur çdo 10 cm derisa toka mban, dhe
    /// lartësia derisa kalojnë shpimi, prerja, përkulja dhe ankerat (<see cref="Footings.Run"/>).
    /// </summary>
    public static PadPlan Pad(VkProject p, Urim r, FootLoads loads, IReadOnlyList<Element> on, PadSpec s, double z)
    {
        r = r.For(p.Info); double a = AngleOf(p, on), sum = loads.Sum(on); var c0 = sum > 1 ? on.Aggregate(new P2(0, 0), (q, c) => q + Base(c).XY * loads[c].N) / sum : on.Aggregate(new P2(0, 0), (q, c) => q + Base(c).XY) / on.Count;
        var bb = Geo.BoundsOf(on.SelectMany(c => Beams.ColumnFootprint(c)).Select(q => (q - c0).Rot(-a))); double hx = Math.Max(bb.MaxX, -bb.MinX), hy = Math.Max(bb.MaxY, -bb.MinY);
        bool edge = s.Side != PadSide.Mid && on.Count == 1; double soil = r.SoilWeight * Math.Max(0, r.GroundLevel - z) / 1000;
        // te kufiri: trau balancues shkon te kolona fqinje në anën e brendshme
        var into = s.Side switch { PadSide.Left => new P2(1, 0), PadSide.Right => new P2(-1, 0), PadSide.Down => new P2(0, 1), _ => new P2(0, -1) }; var dir = into.Rot(a);
        var mate = !edge ? null : Feet(p, z).Where(c => c != on[0] && (Base(c).XY - c0).Dot(dir) is > 500 and < 14000 && Math.Abs((Base(c).XY - c0).Dot(dir.Perp)) < 700).OrderBy(c => (Base(c).XY - c0).Dot(dir)).FirstOrDefault();
        var strap = mate is null ? null : new Element { Id = "strap", Cat = Cat.Beam, Type = $"TRA BALANCUES {Num.Cm(s.TieB)}x{Num.Cm(s.TieH)}", B = s.TieB, H = s.TieH, P1 = new P3(c0.X, c0.Y, z), P2 = new P3(Base(mate).X, Base(mate).Y, z) };
        double h = s.H > 0 ? s.H : r.FootMinH, k = Math.Max(150, (MinPad - 2 * Math.Min(hx, hy)) / 2); string type = on.Count > 1 ? "THEMEL I PËRBASHKËT" : "THEMEL I VEÇUAR";
        (double B, double L, List<P2> Poly) Shape()
        {
            double b = s.B > 0 ? s.B : Up(2 * hx + 2 * k, PadStep), l = s.L > 0 ? s.L : Up(2 * hy + 2 * k, PadStep), dx = 0, dy = 0;
            if (edge) { if (into.X != 0) dx = into.X * (b / 2 - hx); else dy = into.Y * (l / 2 - hy); }
            return (b, l, Box(c0, a, b, l, dx, dy));
        }
        // nisja: sipërfaqja që kërkon toka
        double need = sum / Math.Max(20, r.SoilAllow - 25 * h / 1000 - soil) * 1e6; { double m = hx + hy, q = m * m - 4 * hx * hy + need; k = Math.Max(k, (-m + Math.Sqrt(q)) / 2); }
        FootingDesign? fd = null; (double B, double L, List<P2> Poly) sh = Shape();
        for (int i = 0; i < 80; i++)
        {
            sh = Shape(); fd = Try(sh, h); if (fd is null || !fd.Fail) break;
            bool soilBad = fd.SigmaSls > fd.SigmaAllow + 0.5;
            if (soilBad && !(s.B > 0 && s.L > 0)) { double b0 = sh.B, l0 = sh.L; while (Shape() is var x && x.B <= b0 && x.L <= l0) k += 25; continue; }
            if (!soilBad && s.H <= 0 && h < MaxPadH) { h += PadStep; continue; }
            break;
        }
        bool ok = fd is { Fail: false } && (!edge || mate is not null); string why = fd is null ? "themeli nuk u llogarit" : edge && mate is null ? "te kufiri duhet trau balancues, por nuk ka kolonë përballë" : fd.Fail ? Reason(fd) : "";
        return new PadPlan
        {
            On = on.ToList(), Poly = sh.Poly, B = sh.B, L = sh.L, H = h, N = sum, Midas = loads.Midas(on), Sigma = fd?.SigmaSls ?? 0, Allow = r.SoilAllow, Punch = fd?.PunchRatio ?? 0, Shear = fd?.VRatio ?? 0,
            Ok = ok, Why = why, Strap = mate is null ? null : (c0, Base(mate).XY),
        };

        FootingDesign? Try((double B, double L, List<P2> Poly) x, double t)
        {
            var made = new List<Element> { Plate("prova", type, x.Poly, t, z) }; if (strap is not null) made.Add(strap);
            var held = on.ToList(); if (mate is not null) held.Add(mate);
            return Footings.Run(Trial(p, r, loads, held, made), r).Pads.FirstOrDefault();
        }
    }

    static string Reason(FootingDesign f) => f.SigmaSls > f.SigmaAllow + 0.5 ? $"toka nuk mban: {(f.SigmaText.StartsWith('>') ? "" : f.SigmaText + " ")}> {f.SigmaAllow:0} kPa" : f.PunchRatio > 1 ? $"shpimi {f.PunchRatio:0.00} > 1: rrit lartësinë" : f.VRatio > 1 ? $"prerja {f.VRatio:0.00} > 1: rrit lartësinë"
        : f.StarterAvail < f.StarterLb - 0.5 ? $"ankerat e kolonës duan {Num.Cm(f.StarterLb)} cm në beton: rrit lartësinë" : f.Warnings.LastOrDefault() ?? "nuk kalon";

    // ================================================================================================ shiriti nën mur

    /// <summary>
    /// Shirita nën këto mure: gjerësia nga forca për metër, dhe sa kolonat e murit të rrinë mbi të me 10 cm anash; lartësia nga prerja dhe përkulja. Te qosha shiriti i parë shkon deri jashtë dhe
    /// tjetri nis te faqja e tij.
    /// </summary>
    public static List<PadPlan> Strips(VkProject p, Urim r, FootLoads n, IReadOnlyList<Element> walls, PadSpec s, double z)
    {
        r = r.For(p.Info); var res = new List<PadPlan>(); var all = WallFeet(p, z);
        var taken = Plates(p).Where(f => Footings.IsStrip(f) && Math.Abs(f.Outline.Max(q => q.Z) - z) <= 200).Select(f => f.Outline.Select(q => q.XY).ToList()).ToList();
        // muret që mbyllin një pus marrin një pllakë të përbashkët: katër shirita do të mbuloheshin njëri mbi tjetrin
        var cores = Shafts(all); var inCore = new HashSet<Element>();
        foreach (var g in cores.Where(g => g.Any(walls.Contains))) { inCore.UnionWith(g); if (g.All(w => Under(p, (w.P1.XY + w.P2.XY) / 2, z) is null)) { var c = CorePlate(p, r, n, g, s, z); if (Feet(p, z).Any(k => !c.On.Contains(k) && Geo.Inside(c.Poly, Base(k).XY)) || Plates(p).Any(f => Touch(c.Poly, f.Outline.Select(q => q.XY).ToList()))) c = With(c, false, "pllaka e kafazit arrin te një themel tjetër: këtu duhet radier"); res.Add(c); taken.Add(c.Poly); } }
        foreach (var w in walls.Where(w => CurveAxis.Of(w) is null && !inCore.Contains(w)).OrderByDescending(w => w.PlanLength))
        {
            P2 a = w.P1.XY, b = w.P2.XY, u = (b - a).Unit; double len = (b - a).Len; if (len < 300) continue; // kolona e qoshes bie mbi shiritin që e ka nën vete (i pari shkon deri jashtë); gjysma vetëm kur e kanë të dy, si te kontrolli
            var cs = WallCols(p, w, z).Select(x => (x.C, Share: 1.0 / (1 + taken.Count(t => Geo.Inside(t, Base(x.C).XY))))).ToList(); var part = cs.ToDictionary(x => x.C, x => x.Share); double nm = (n[w].N + cs.Sum(x => n[x.C].N * x.Share)) / (len / 1000), h = s.H > 0 ? s.H : Math.Max(400, Math.Min(r.FootMinH, 500)), g = r.SoilWeight * Math.Max(0, r.GroundLevel - z) / 1000;
            double bw = s.B > 0 ? s.B : Math.Min(MaxStrip, Up(Math.Max(Math.Max(w.B + 300, 2 * cs.SelectMany(x => Beams.ColumnFootprint(x.C)).Select(q => Math.Abs((q - a).Dot(u.Perp)) + Gap).DefaultIfEmpty(0).Max()), nm / Math.Max(20, r.SoilAllow - 25 * h / 1000 - g) * 1000), PadStep)); FootingDesign? fd = null; List<P2> poly = new(); double ext = 0;
            for (int i = 0; i < 90; i++)
            {
                poly = Line(bw, ext); fd = Footings.Run(Trial(p, r, n, cs.Select(x => x.C).Prepend(w), new[] { Plate("prova", "THEMEL SHIRIT", poly, h, z) }, e => part.GetValueOrDefault(e, 1)), r).Strips.FirstOrDefault(); if (fd is null || !fd.Fail) break;
                // momenti i murit e përmbys: shiriti zgjatet përtej tij, aq sa e mban lartësia (45°)
                if (fd.Turn.Length > 0) { if (ext < h) ext = h; else if (s.H <= 0 && h < MaxPadH) ext = h += PadStep; else break; continue; }
                if (fd.SigmaSls > fd.SigmaAllow + 0.5) { if (s.B > 0 || bw >= MaxStrip) break; bw += PadStep; } else if (s.H <= 0 && h < MaxPadH) h += PadStep; else break;
            }
            nm = (n[w].N + cs.Where(x => Geo.Inside(poly, Base(x.C).XY)).Sum(x => n[x.C].N * x.Share)) / (len / 1000); var other = all.FirstOrDefault(o => o != w && Geo.Inside(poly, (o.P1.XY + o.P2.XY) / 2)); res.Add(new PadPlan { On = cs.Select(x => x.C).Prepend(w).ToList(), Poly = poly, B = bw, L = len, H = h, N = nm, Midas = n[w].Midas, Sigma = fd?.SigmaSls ?? 0, Allow = r.SoilAllow, Shear = fd?.VRatio ?? 0, Ok = fd is { Fail: false } && other is null, Why = other is not null ? $"shiriti {Num.Cm(bw)} cm zë edhe murin {(other.Mark.Length > 0 ? other.Mark : other.Id)}: bëj një pllakë të përbashkët" : fd is null ? "shiriti nuk u llogarit" : fd.Fail ? (fd.Turn.Length > 0 ? $"përmbyset ({fd.Turn}): këtu duhet radier" : Reason(fd)) + (fd.Turn.Length == 0 && s.B <= 0 && bw >= MaxStrip ? ": këtu duhet radier" : "") : "", Strip = true }); taken.Add(poly);

            List<P2> Line(double width, double end)
            {
                // skaji i lirë del sa dalja anash; te qosha deri te faqja e jashtme e shiritit tjetër, por jo mbi një shirit që është aty
                double over = Math.Max((width - w.B) / 2, end), t0 = -Math.Max(over, Past(p, w, a, u * -1, z, width / 2)), t1 = len + Math.Max(over, Past(p, w, b, u, z, width / 2));
                foreach (var o in taken) { var ts = o.Select(q => (q - a).Dot(u)).ToList(); var vs = o.Select(q => (q - a).Dot(u.Perp)).ToList(); if (vs.Min() > width / 2 - 1 || vs.Max() < -width / 2 + 1) continue; if (ts.Min() < 1 && ts.Max() > t0 && ts.Max() < len / 2) t0 = ts.Max(); if (ts.Max() > len - 1 && ts.Min() < t1 && ts.Min() > len / 2) t1 = ts.Min(); }
                var v = u.Perp * (width / 2); P2 x = a + u * t0, y = a + u * t1; return new() { x - v, y - v, y + v, x + v };
            }
        }
        return res;
    }

    /// <summary>Grupet e mureve rreth një pusi të mbyllur (ashensor, shkallë) deri 40 m²; puset me mur të përbashkët janë një grup.</summary>
    public static List<List<Element>> Shafts(IReadOnlyList<Element> walls)
    {
        var l = walls.Where(w => CurveAxis.Of(w) is null && w.PlanLength > 200).ToList(); var res = new List<List<Element>>(); if (l.Count < 3) return res;
        foreach (var h in Region2.Union(l.Select(w => Region2.Of(Long(w, w.B / 2 + 20)))).Where(h => h.Count >= 3 && Geo.Area(h) is < -0.8e6 and > -40e6))
        {
            var by = l.Where(w => { P2 a = w.P1.XY, u = w.P2.XY - a; return Enumerable.Range(1, 9).Any(i => Geo.DistToPoly(h, a + u * (i / 10.0)) < w.B / 2 + 30); }).ToList(); if (by.Count < 3) continue;
            foreach (var o in res.Where(o => o.Any(by.Contains)).ToList()) { by = by.Union(o).ToList(); res.Remove(o); }
            res.Add(by);
        }
        return res;
    }

    static List<P2> Long(Element w, double over) { P2 u = (w.P2.XY - w.P1.XY).Unit, a = w.P1.XY - u * over, b = w.P2.XY + u * over, v = u.Perp * (w.B / 2); return new() { a - v, b - v, b + v, a + v }; }

    /// <summary>Pllaka nën kafaz: mbështjellësja e mureve e zgjeruar derisa toka mban, e trashë derisa konsoli përtej mureve kalon në prerje.</summary>
    static PadPlan CorePlate(VkProject p, Urim r, FootLoads n, List<Element> g, PadSpec s, double z)
    {
        g = g.Concat(g.SelectMany(w => WallCols(p, w, z)).Select(x => x.C).Distinct()).ToList(); double sum = n.Sum(g), k = 300, h = s.H > 0 ? s.H : 600, soil = r.SoilWeight * Math.Max(0, r.GroundLevel - z) / 1000; var hull = Dig.Hull(g.SelectMany(w => w.Cat == Cat.Wall ? Long(w, w.B / 2) : PlanEl.Outline(w))); if (Geo.Area(hull) < 0) hull.Reverse(); hull = Geo.Clean(hull, 20); List<P2> poly = hull; double sigma = 0, shear = 0;
        for (int i = 0; i < 400; i++)
        {
            poly = Outward(hull, k); double area = Math.Abs(Geo.Area(poly)) / 1e6; sigma = sum / area + 25 * h / 1000 + soil; if (sigma > r.SoilAllow + 0.5 && k < 6000) { k += 50; continue; }
            // prerja te largësia d nga muri, me armimin më të vogël (ρ = 0.2 %)
            double d = h - 70, kk = Math.Min(2, 1 + Math.Sqrt(200 / d)), vRd = Math.Max(0.12 * kk * Math.Pow(100 * 0.002 * r.Fck, 1.0 / 3), 0.035 * Math.Pow(kk, 1.5) * Math.Sqrt(r.Fck)); shear = sum / area * r.SlsFactor / 1000 * Math.Max(0, k - d) / (vRd * d);
            if (shear > 1 && s.H <= 0 && h < MaxPadH) { h += PadStep; continue; } break;
        }
        poly = poly.Select(q => new P2(Math.Round(q.X), Math.Round(q.Y))).ToList(); var a = (g[0].P2.XY - g[0].P1.XY).Unit; var bb = Geo.BoundsOf(poly.Select(q => new P2(q.Dot(a), q.Dot(a.Perp)))); bool ok = sigma <= r.SoilAllow + 0.5 && shear <= 1;
        return new PadPlan { On = g.ToList(), Poly = poly, B = bb.W, L = bb.H, H = h, N = sum, Midas = n.Midas(g), Sigma = sigma, Allow = r.SoilAllow, Shear = shear, Ok = ok, Why = ok ? "" : sigma > r.SoilAllow + 0.5 ? $"toka nuk mban: {sigma:0} > {r.SoilAllow:0} kPa" : $"prerja {shear:0.00} > 1: rrit lartësinë", Core = true };
    }

    // ================================================================================================ trarët lidhës

    /// <summary>Trarët lidhës (EC8 5.8.2) mes themeleve të veçuara ose kokave: ata që nuk janë ende dhe që nuk bien brenda një themeli të përbashkët.</summary>
    public static List<(P2 A, P2 B)> Ties(VkProject p, double z, double width, IEnumerable<IReadOnlyList<P2>>? also = null)
    {
        var found = Plates(p).Where(f => (Footings.IsPad(f) || PileDesign.IsCap(f)) && Math.Abs(f.Outline.Max(q => q.Z) - z) <= 200).Select(f => (IReadOnlyList<P2>)f.Outline.Select(q => q.XY).ToList()).Concat(also ?? Array.Empty<IReadOnlyList<P2>>()).ToList();
        int On(P2 q) => found.FindIndex(o => Geo.Inside(o, q)); var res = new List<(P2, P2)>();
        // nën një kafaz ose radier të vogël nuk kalon tra: pllaka i lidh vetë
        var solid = Plates(p).Where(f => !Footings.IsPad(f) && !PileDesign.IsCap(f) && !Footings.IsStrip(f) && Math.Abs(f.Outline.Max(q => q.Z) - z) <= 300).Select(f => (IReadOnlyList<P2>)f.Outline.Select(q => q.XY).ToList()).ToList(); foreach (var g in Shafts(WallFeet(p, z))) solid.Add(Dig.Hull(g.SelectMany(w => PlanEl.Outline(w))));
        bool Through(P2 a, P2 b) => solid.Any(o => Enumerable.Range(1, 19).Count(i => Geo.Inside(o, a + (b - a) * (i / 20.0))) > 1);
        foreach (var (a, b) in Neighbours(p, z)) { P2 x = Base(a).XY, y = Base(b).XY; int i = On(x), j = On(y); if (i >= 0 && j >= 0 && i != j && !Through(x, y) && !LineDraw.Taken(p, x, y, width, z)) res.Add((x, y)); }
        return res;
    }

    // ================================================================================================ elementet për modelin

    /// <summary>Elementi i themelit të gjetur, me tipin që njohin fletët K-TH.</summary>
    public static Element Make(PadPlan f, string id, double z) => Plate(id, f.Core ? $"Radier {Num.Cm(f.H)}" : f.Strip ? $"THEMEL SHIRIT {Num.Cm(f.B)}x{Num.Cm(f.H)}" : $"{(f.On.Count > 1 ? "THEMEL I PËRBASHKËT" : "THEMEL I VEÇUAR")} {Num.Cm(f.B)}x{Num.Cm(f.L)}x{Num.Cm(f.H)}", f.Poly, f.H, z);

    public static Element Tie(P2 a, P2 b, double w, double h, double z, string id, bool strap = false) => new()
    { Id = id, Cat = Cat.Beam, Type = $"TRA {(strap ? "BALANCUES" : "LIDHËS")} {Num.Cm(w)}x{Num.Cm(h)}", B = w, H = h, P1 = At(a, z), P2 = At(b, z) };
}
