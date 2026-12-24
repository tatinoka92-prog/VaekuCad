using Vk.Core.Checks;

namespace Vk.Core.Rules;

public enum RampScheme { Transverse, Longitudinal, Ground }
public enum RampEnd { Free, Slab, Thick, Support }

/// <summary>Muri anësor i rampës në koordinatat e rampës: s (gjatë pjerrësisë, nga skaji i poshtëm), w (tërthor, nga aksi).</summary>
public sealed record RampWall(double S0, double S1, double W, double T, string Name, bool Left);

/// <summary>Rampa e projektuar: gjeometria, skema, momentet, hekuri, pozicionet dhe kontrollet.</summary>
public sealed class RampCase
{
    public string Id { get; init; } = "";
    public string Mark { get; init; } = "";
    public string Level { get; init; } = "";
    public double H { get; init; }
    /// <summary>Gjerësia e lirë (ndërmjet faqeve të mureve), mm.</summary>
    public double B { get; init; }
    /// <summary>Gjatësia horizontale dhe ngritja, mm; i = Dz/Lh.</summary>
    public double Lh { get; init; }
    public double Dz { get; init; }
    public double I => Lh > 0 ? Dz / Lh : 0;
    /// <summary>Soletat e modelit që formojnë rampën (një, ose disa njëra pas tjetrës me pjerrësi të ndryshme).</summary>
    public List<string> Ids { get; init; } = new();
    /// <summary>Sipërfaqja me kalimet; faqja e poshtme paralel me të.</summary>
    public RampProfile Prof { get; set; } = null!;
    public List<P2> Bottom => Prof.Offset(H);
    /// <summary>Pjerrësia më e madhe (pjesa e mesit); "10/20/10" kur ka kalime.</summary>
    public double IMax => Prof.MaxSlope;
    public string SlopeText => Prof.HasTransitions ? Prof.Text : Num.F(I * 100, "0.#");
    public CarPose Belly { get; set; } = null!;
    public CarPose Bumper { get; set; } = null!;
    /// <summary>Lartësia e lirë më e vogël mbi rampë (mm) dhe ku; null kur nuk ka gjë sipër.</summary>
    public (double Free, double S, string What)? Head { get; set; }
    public double ZBot { get; init; }
    public double ZTop => ZBot + Dz;
    /// <summary>Plani: pika në aksin e skajit të poshtëm, drejtimi lart pjerrësisë dhe pingul.</summary>
    public P2 Base { get; init; }
    public P2 Up { get; init; }
    public P2 Perp => Up.Perp;
    public List<P2> Outline { get; init; } = new();
    public List<RampWall> Walls { get; } = new();
    public RampScheme Scheme { get; set; }
    public RampEnd EndLo { get; set; }
    public RampEnd EndHi { get; set; }
    public double TLo { get; set; }
    public double THi { get; set; }
    public string LoName { get; set; } = "";
    public string HiName { get; set; } = "";
    /// <summary>Shtrirja e radierit poshtë rampës gjatë aksit (për prerjen), kur skaji i poshtëm është mbi radier.</summary>
    public double RaftS0 { get; set; }
    public double RaftS1 { get; set; }
    public double WallT => Walls.Count > 0 ? Walls.Average(w => w.T) : 0;

    public double CoverTop { get; set; }
    public double CoverBot { get; set; }
    public double L { get; set; }
    public double G { get; set; }
    public double Q { get; set; }
    public double PEd { get; set; }
    public double MSpan { get; set; }
    public double MSup { get; set; }
    public double VEd { get; set; }
    public double VRdc { get; set; }
    public double D { get; set; }
    public double AsReq { get; set; }
    public double AsMin { get; set; }
    public double AsTopReq { get; set; }
    public double SigmaS { get; set; }
    public double SMaxCrack { get; set; }
    /// <summary>Kryesoret poshtë (tërthore te skema tërthore, gjatësore te ajo gjatësore), sipër, shpërndarëset poshtë, dytësoret sipër.</summary>
    public double DiaM { get; set; }
    public double SM { get; set; }
    public double DiaT { get; set; }
    public double ST { get; set; }
    public double DiaD { get; set; }
    public double SD { get; set; }
    public double DiaDT { get; set; }
    public double SDT { get; set; }
    public bool Manual { get; set; }
    /// <summary>Këndi i thyerjeve (°) te skajet me soletë/radier dhe te kalimet.</summary>
    public double KneeLo => Deg(Prof.First);
    public double KneeHi => Deg(Prof.Last);
    public double KneeAt(int k) => Math.Abs(Deg(Prof.Slope(k)) - Deg(Prof.Slope(k - 1)));
    static double Deg(double i) => Math.Atan(i) * 180 / Math.PI;
    /// <summary>Kapëset U te thyerjet: indeksi i pozicionit → s e thyerjes.</summary>
    public Dictionary<int, double> ClipAt { get; } = new();
    public List<PitBar> Bars { get; } = new();
    /// <summary>Pozicionet që vizatohen si vija në prerjen gjatësore (koordinata s, z) dhe në prerjen tërthore (t, z).</summary>
    public HashSet<int> CrossBars { get; } = new();
    /// <summary>Shtrirja e tërthoreve gjatë pjerrësisë (t nga skaji i poshtëm, mm): nuk vihen brenda radierit/soletës së skajeve.</summary>
    public Dictionary<int, (double T0, double T1)> CrossRange { get; } = new();
    public List<CheckLine> Checks { get; } = new();
    public List<string> Warnings { get; } = new();
    public double Weight => Bars.Sum(b => b.Weight);
    public bool Fail => Checks.Any(c => !c.Ok);
    public double AsProvM => Urim.Area(DiaM) * 1000 / SM;
    public double AsProvT => Urim.Area(DiaT) * 1000 / ST;
    public string SchemeName => Scheme switch
    {
        RampScheme.Transverse => "tërthor mbi muret anësore",
        RampScheme.Longitudinal => "gjatësor ndërmjet mbështetjeve të skajeve",
        _ => "mbi tokë",
    };
    public P2 PlanAt(double s, double w) => Base + Up * s + Perp * w;
}

/// <summary>
/// Armimi i rampave të makinave (docs/RAMPAT_MODELET.md, R-RA1…R-RA14):
/// - gjeometria nga konturi me kuota (plani i pjerrët): i, Lh, B; muret anësore paralele me pjerrësinë; skajet (radier, soletë, i lirë);
/// - skema: tërthor mbi dy mure anësore (B ≤ 7 m, rasti i bodrumeve), gjatësor ndërmjet mbështetjeve të skajeve, ose mbi tokë;
/// - ngarkesat kat. F: g = 25·h + veshja, q = 2.5 kN/m²; Mhap = pEd·l²/10, Mmb = pEd·l²/12 (monolite), VRd,c; plasaritja wk ≤ 0.3 mm
///   me hapin maksimal të tab. 7.3N; mbulesa sipër 35 + 10 mm (vijat kundër rrëshqitjes), poshtë 30;
/// - rrjeta e sipërme e plotë ≥ Ø10/20; shtrirja e shufrave në mure ≥ 10Ø (poshtë) dhe me këmbë poshtë në mur (sipër);
/// - kalimet: kur i > 10 % skajet marrin gjysmën e pjerrësisë së mesit (RampProfile), makina kalon pa prekur, lartësia e lirë ≥ 2.20 m;
/// - gjunjët: radieri – shufrat futen drejt ≥ lbd; soleta – faqja konkave kryqëzohet ≥ max(lbd, 40Ø), konvekse e përkulur
///   (Δα ≤ 6°: të dyja të përkulura + kapëse); skaji i lirë: U me këmbë ≥ 2h + 2Ø12 (EC2 9.3.1.4); copat ≤ 12 m me mbivendosje.
/// </summary>
public static class RampDesign
{
    public const string Kind = "rampë";

    public static bool IsRamp(Element e) => e.Cat == Cat.Slab && Drawing.PlanSheet.KindOf(e) == Drawing.SlabKind.Ramp && e.Outline.Count >= 3
                                            && e.Outline.Max(q => q.Z) - e.Outline.Min(q => q.Z) > 40;

    /// <summary>
    /// Vetëm gjeometria (pa hekur): plani, 3D dhe IFC marrin të njëjtat kalime si fleta K-RA. Një rampë mund të jetë disa soleta.
    /// </summary>
    public static List<RampCase> Shapes(VkProject p, Urim r)
    {
        r = r.For(p.Info);
        var res = new List<RampCase>(); int n = 0;
        foreach (var g in Groups(p))
        {
            n++;
            if (Geometry(p, r, g, g.Select(e => e.Mark).FirstOrDefault(m => m.Length > 0) ?? $"R{n}") is { } rc) res.Add(rc);
        }
        return res;
    }

    /// <summary>Soletat e pjerrëta që vazhdojnë njëra-tjetrën (i njëjti drejtim, e njëjta gjerësi, skajet puthiten) janë një rampë.</summary>
    static List<List<Element>> Groups(VkProject p)
    {
        var one = p.Elements.Where(IsRamp).Select(e => (E: e, F: Fit(e.Outline))).ToList();
        var res = new List<List<Element>>(); var used = new HashSet<string>();
        foreach (var (e, f) in one)
        {
            if (used.Contains(e.Id)) continue;
            var chain = new List<Element> { e }; used.Add(e.Id);
            if (f is { } f0)
                for (bool more = true; more;)
                {
                    more = false;
                    var all = chain.SelectMany(x => x.Outline).ToList();
                    foreach (var (o, g) in one)
                    {
                        if (used.Contains(o.Id) || g is not { } g0 || g0.Dot(f0) < 0.985) continue;
                        var perp = f0.Perp;
                        double S(P3 q) => q.XY.Dot(f0); double W(P3 q) => q.XY.Dot(perp);
                        if (Math.Abs(all.Min(W) - o.Outline.Min(W)) > 150 || Math.Abs(all.Max(W) - o.Outline.Max(W)) > 150) continue;
                        bool above = Math.Abs(all.Max(S) - o.Outline.Min(S)) < 100 && Math.Abs(all.Max(q => q.Z) - o.Outline.Min(q => q.Z)) < 50;
                        bool below = Math.Abs(all.Min(S) - o.Outline.Max(S)) < 100 && Math.Abs(all.Min(q => q.Z) - o.Outline.Max(q => q.Z)) < 50;
                        if (!above && !below) continue;
                        if (above) chain.Add(o); else chain.Insert(0, o);
                        used.Add(o.Id); more = true; break;
                    }
                }
            res.Add(chain);
        }
        return res;
    }

    /// <summary>Drejtimi lart pjerrësisë (rrafshi z = a + b·x + c·y me katrorët më të vegjël).</summary>
    static P2? Fit(IReadOnlyList<P3> pts)
    {
        double mx = pts.Average(q => q.X), my = pts.Average(q => q.Y), mz = pts.Average(q => q.Z);
        double sxx = 0, sxy = 0, syy = 0, sxz = 0, syz = 0;
        foreach (var q in pts)
        {
            double dx = q.X - mx, dy = q.Y - my, dz = q.Z - mz;
            sxx += dx * dx; sxy += dx * dy; syy += dy * dy; sxz += dx * dz; syz += dy * dz;
        }
        double det = sxx * syy - sxy * sxy;
        if (Math.Abs(det) < 1e-6) return null;
        var g = new P2((sxz * syy - syz * sxy) / det, (syz * sxx - sxz * sxy) / det);
        return g.Len < 1e-4 ? null : g.Unit;
    }

    /// <summary>Profili i modeluar: pikat e konturit (s, z), pa ato që bien në vijë (± 15 mm).</summary>
    static List<P2> Modeled(IEnumerable<P2> sz)
    {
        var pts = sz.GroupBy(q => Math.Round(q.X / 60)).Select(g => new P2(g.Average(q => q.X), g.Average(q => q.Y))).OrderBy(q => q.X).ToList();
        List<P2> Keep(int a, int b)
        {
            double worst = 15; int at = -1;
            for (int i = a + 1; i < b; i++)
            {
                double z = pts[a].Y + (pts[b].Y - pts[a].Y) * (pts[i].X - pts[a].X) / (pts[b].X - pts[a].X), d = Math.Abs(z - pts[i].Y);
                if (d > worst) { worst = d; at = i; }
            }
            if (at < 0) return new() { pts[a], pts[b] };
            var l = Keep(a, at); l.AddRange(Keep(at, b).Skip(1)); return l;
        }
        return Keep(0, pts.Count - 1);
    }

    public static List<RampCase> Run(VkProject p, Urim r, List<string>? log = null)
    {
        r = r.For(p.Info);
        var res = Shapes(p, r);
        foreach (var rc in res)
        {
            Design(p, r, rc);
            p.Chosen[$"{Kind}:{rc.Id}"] = new Dictionary<string, string>
            {
                ["kryesoret"] = $"Ø{rc.DiaM:0}/{Num.Cm5(rc.SM)}", ["sipër"] = $"Ø{rc.DiaT:0}/{Num.Cm5(rc.ST)}",
                ["shpërndarëse"] = $"Ø{rc.DiaD:0}/{Num.Cm5(rc.SD)}",
                ["kalimi poshtë"] = Num.F(rc.Prof.Count > 1 && rc.Prof.First < rc.IMax - 1e-6 ? rc.Prof.Top[1].X / 10 : 0),
                ["kalimi sipër"] = Num.F(rc.Prof.Count > 1 && rc.Prof.Last < rc.IMax - 1e-6 ? (rc.Lh - rc.Prof.Top[^2].X) / 10 : 0),
                ["pjerrësia e kalimit"] = Num.F(Math.Min(rc.Prof.First, rc.Prof.Last) * 100, "0.#"),
            };
        }
        if (res.Count > 0)
            log?.Add($"Rampat: {res.Count} ({string.Join(", ", res.Select(x => $"{x.Mark} i={x.SlopeText}% {x.SchemeName}"))}), {res.Sum(x => x.Weight):0} kg hekur.");
        return res;
    }

    // ------------------------------------------------------------------------------------------------------------
    // gjeometria
    // ------------------------------------------------------------------------------------------------------------

    static RampCase? Geometry(VkProject p, Urim r, List<Element> parts, string mark)
    {
        var e = parts[0]; var own = parts.Select(x => x.Id).ToHashSet();
        var pts = parts.SelectMany(x => x.Outline).ToList();
        if (Fit(pts) is not { } up) return null;
        var perp = up.Perp;
        var ol = Geo.Clean(e.Outline.Select(q => q.XY).ToList());
        double s0 = pts.Min(q => q.XY.Dot(up)), s1 = pts.Max(q => q.XY.Dot(up));
        double w0 = pts.Min(q => q.XY.Dot(perp)), w1 = pts.Max(q => q.XY.Dot(perp));
        if (parts.Count > 1) ol = new List<P2> { up * s0 + perp * w0, up * s1 + perp * w0, up * s1 + perp * w1, up * s0 + perp * w1 };
        var bas = up * s0 + perp * ((w0 + w1) / 2);
        double zb = pts.Min(q => q.Z), zt = pts.Max(q => q.Z);
        double h = e.B > 0 ? e.B : 250;
        var lv = p.Levels.OrderBy(l => Math.Abs(l.Elev - zt)).FirstOrDefault();
        var rc = new RampCase
        {
            Id = e.Id, Ids = parts.Select(x => x.Id).ToList(), Mark = mark, Level = lv?.Name ?? Num.Level(zt), H = h, B = w1 - w0, Lh = s1 - s0, Dz = zt - zb, ZBot = zb,
            Base = bas, Up = up, Outline = ol,
        };
        // profili: ai i modeluar kur ka thyerje, përndryshe kalimet e zgjedhura (ose me dorë)
        var mod = Modeled(pts.Select(q => new P2(q.XY.Dot(up) - s0, q.Z - zb)));
        if (mod.Count > 2)
        {
            mod[0] = new P2(0, 0); mod[^1] = new P2(rc.Lh, rc.Dz);
            rc.Prof = new RampProfile(mod, true);
        }
        else
        {
            rc.Prof = RampProfile.Choose(r, rc.Lh, rc.Dz);
            var man = p.Manual.Get(Kind, rc.Id);
            double? ml = ManualValues.Num(man, "kalimi poshtë") * 10, mh = ManualValues.Num(man, "kalimi sipër") * 10, mi = ManualValues.Num(man, "pjerrësia e kalimit") / 100;
            if (ml is not null || mh is not null || mi is not null)
            {
                bool lo = rc.Prof.Count > 1 && rc.Prof.First < rc.Prof.MaxSlope - 1e-6, hi = rc.Prof.Count > 1 && rc.Prof.Last < rc.Prof.MaxSlope - 1e-6;
                double l1 = ml ?? (lo ? rc.Prof.Top[1].X : 0), l2 = mh ?? (hi ? rc.Lh - rc.Prof.Top[^2].X : 0);
                if (RampProfile.With(rc.Lh, rc.Dz, l1, l2, l1 + l2 > 0 ? mi : null) is { } pr) { rc.Prof = pr; rc.Manual = true; }
                else rc.Warnings.Add($"kalimet me dorë ({Num.Cm(l1)} + {Num.Cm(l2)} cm{(mi is { } x ? $", {Num.F(x * 100, "0.#")} %" : "")}) nuk futen në rampën {Num.Cm(rc.Lh)} cm: mbetën ato të programit");
            }
        }
        (rc.Belly, rc.Bumper) = rc.Prof.Drive(RampCar.Of(r));
        rc.Head = Headroom(p, r, rc, own);
        // muret anësore: paralel me pjerrësinë, me faqen te skaji i rampës
        foreach (var w in p.Of(Cat.Wall))
        {
            var wd = (w.P2.XY - w.P1.XY);
            if (wd.Len < 100 || Math.Abs(wd.Unit.Dot(up)) < 0.95) continue;
            double wz0 = Math.Min(w.P1.Z, w.P2.Z), wz1 = wz0 + w.H;
            if (wz1 < zb + 50 || wz0 > zt - 50) continue;
            double ww = (w.P1.XY - bas).Dot(perp), t = w.B > 0 ? w.B : 250;
            bool left = Math.Abs(ww - (-rc.B / 2 - t / 2)) < t / 2 + 120, right = Math.Abs(ww - (rc.B / 2 + t / 2)) < t / 2 + 120;
            if (!left && !right) continue;
            double a0 = (w.P1.XY - bas).Dot(up), a1 = (w.P2.XY - bas).Dot(up);
            double ws0 = Math.Max(0, Math.Min(a0, a1)), ws1 = Math.Min(rc.Lh, Math.Max(a0, a1));
            if (ws1 - ws0 < 500) continue;
            rc.Walls.Add(new RampWall(ws0, ws1, ww, t, w.Mark.Length > 0 ? w.Mark : w.Type, left));
        }
        double Cover(bool left) => Union(rc.Walls.Where(x => x.Left == left).Select(x => (x.S0, x.S1)).ToList());
        bool both = Cover(true) >= 0.8 * rc.Lh && Cover(false) >= 0.8 * rc.Lh;
        // skajet
        (RampEnd K, double T, string Name) End(bool hi)
        {
            var probe = rc.PlanAt(hi ? rc.Lh + 300 : -300, 0);
            double z = hi ? zt : zb;
            foreach (var f in p.Of(Cat.Foundation).Where(f => f.Outline.Count >= 3))
            {
                double fz = f.Outline.Max(q => q.Z);
                if (Math.Abs(fz - z) < 150 && Geo.Inside(f.Outline.Select(q => q.XY).ToList(), probe))
                    return (RampEnd.Thick, f.B > 0 ? f.B : r.DefaultFoundation, "radieri");
            }
            foreach (var sl in p.Of(Cat.Slab).Where(x => !own.Contains(x.Id) && x.Outline.Count >= 3))
            {
                double sz = sl.Outline.Average(q => q.Z);
                if (Math.Abs(sz - z) < 150 && Geo.Inside(sl.Outline.Select(q => q.XY).ToList(), probe))
                    return (sl.B > 1.5 * h ? RampEnd.Thick : RampEnd.Slab, sl.B > 0 ? sl.B : r.DefaultSlab, "soleta");
            }
            var edge0 = rc.PlanAt(hi ? rc.Lh : 0, 0);
            foreach (var x in p.Of(Cat.Beam).Concat(p.Of(Cat.Wall)))
            {
                var xd = (x.P2.XY - x.P1.XY);
                if (xd.Len < 100 || Math.Abs(xd.Unit.Dot(perp)) < 0.9) continue;
                double xz = x.Cat == Cat.Beam ? Math.Max(x.P1.Z, x.P2.Z) : Math.Min(x.P1.Z, x.P2.Z) + x.H;
                if (Math.Abs(xz - z) > 300 && !(x.Cat == Cat.Wall && Math.Min(x.P1.Z, x.P2.Z) < z && Math.Min(x.P1.Z, x.P2.Z) + x.H > z)) continue;
                if (Geo.DistToSeg(edge0, x.P1.XY, x.P2.XY) > x.B / 2 + 200) continue;
                return (RampEnd.Support, x.H > 0 && x.Cat == Cat.Beam ? x.H : h, (x.Cat == Cat.Beam ? "trau " : "muri ") + (x.Mark.Length > 0 ? x.Mark : x.Type));
            }
            return (RampEnd.Free, h, "skaj i lirë");
        }
        (rc.EndLo, rc.TLo, rc.LoName) = End(false);
        (rc.EndHi, rc.THi, rc.HiName) = End(true);
        if (rc.EndLo == RampEnd.Thick)
        {
            // shtrirja e radierit poshtë rampës gjatë aksit
            var fnd = p.Of(Cat.Foundation).Where(f => f.Outline.Count >= 3 && Math.Abs(f.Outline.Max(q => q.Z) - zb) < 150).ToList();
            bool In(double s) => fnd.Any(f => Geo.Inside(f.Outline.Select(q => q.XY).ToList(), rc.PlanAt(s, 0)));
            double a = -100; while (a > -20000 && In(a - 100)) a -= 100;
            double bb = -100; while (bb < rc.Lh && In(bb + 100)) bb += 100;
            rc.RaftS0 = a; rc.RaftS1 = Math.Max(0, bb);
        }
        rc.Scheme = both && rc.B <= 7000 ? RampScheme.Transverse
                  : rc.EndLo != RampEnd.Free && rc.EndHi != RampEnd.Free ? RampScheme.Longitudinal
                  : RampScheme.Ground;
        return rc;
    }

    /// <summary>Lartësia e lirë nga vija e rrotave te faqja e poshtme e soletave dhe trarëve mbi rampë.</summary>
    static (double Free, double S, string What)? Headroom(VkProject p, Urim r, RampCase rc, HashSet<string> own)
    {
        var chord = rc.Prof.Chord(r.RampCarBase);
        var over = new List<(double Z, Func<P2, bool> In, string What)>();
        foreach (var x in p.Elements.Where(x => !own.Contains(x.Id)))
        {
            if (x.Cat is Cat.Slab or Cat.Foundation && x.Outline.Count >= 3)
            {
                var o = x.Outline.Select(q => q.XY).ToList(); var hs = x.Holes.Where(h => h.Count >= 3).Select(h => h.Select(q => q.XY).ToList()).ToList();
                over.Add((x.Outline.Min(q => q.Z) - (x.B > 0 ? x.B : r.DefaultSlab), q => Geo.Inside(o, q) && !hs.Any(h => Geo.Inside(h, q)), "soletës" + (x.Mark.Length > 0 ? " " + x.Mark : "")));
            }
            else if (x.Cat == Cat.Beam && (x.P2.XY - x.P1.XY).Len > 100)
                over.Add((Math.Min(x.P1.Z, x.P2.Z) - x.H, q => Geo.DistToSeg(q, x.P1.XY, x.P2.XY) < x.B / 2, "traut" + (x.Mark.Length > 0 ? " " + x.Mark : "")));
        }
        (double Free, double S, string What)? res = null;
        for (double t = 50; t < rc.Lh; t += 100)
        {
            double z = rc.ZBot + chord(t);
            foreach (double w in new[] { -rc.B / 2 + 150, 0, rc.B / 2 - 150 })
            {
                var q = rc.PlanAt(t, w);
                foreach (var o in over.Where(o => o.Z > z + 500 && o.Z < z + 6000))
                    if ((res is null || o.Z - z < res.Value.Free) && o.In(q)) res = (o.Z - z, t, o.What);
            }
        }
        return res;
    }

    static double Union(List<(double A, double B)> iv)
    {
        double sum = 0, cur0 = double.NaN, cur1 = double.NaN;
        foreach (var (a, b) in iv.OrderBy(x => x.A))
        {
            if (double.IsNaN(cur0) || a > cur1) { if (!double.IsNaN(cur0)) sum += cur1 - cur0; cur0 = a; cur1 = b; }
            else cur1 = Math.Max(cur1, b);
        }
        if (!double.IsNaN(cur0)) sum += cur1 - cur0;
        return sum;
    }

    // ------------------------------------------------------------------------------------------------------------
    // projektimi
    // ------------------------------------------------------------------------------------------------------------

    static (int D, double S) Pick(double asReq, IEnumerable<double> dias, IEnumerable<double> spacings)
    {
        var sp = spacings.OrderByDescending(x => x).ToList();
        foreach (bool dense in new[] { false, true })
            foreach (var d in dias)
                foreach (var s in sp.Where(x => dense || x >= 125 || sp.All(y => y < 125)))
                    if (Urim.Area(d) * 1000 / s >= asReq - 1e-6) return ((int)d, s);
        return ((int)dias.Last(), sp.Min());
    }

    /// <summary>Hapi maksimal sipas EC2 tab. 7.3N (σs në N/mm², wk në mm).</summary>
    public static double CrackSpacing(double sigma, double wk)
    {
        double[] sg = { 160, 200, 240, 280, 320, 360 };
        double[] w4 = { 300, 300, 250, 200, 150, 100 }, w3 = { 300, 250, 200, 150, 100, 50 }, w2 = { 200, 150, 100, 50, 0, 0 };
        var col = wk >= 0.4 ? w4 : wk >= 0.3 ? w3 : w2;
        if (sigma <= sg[0]) return col[0];
        for (int i = 1; i < sg.Length; i++)
            if (sigma <= sg[i]) return col[i - 1] + (col[i] - col[i - 1]) * (sigma - sg[i - 1]) / (sg[i] - sg[i - 1]);
        return col[^1];
    }

    static void Design(VkProject p, Urim r, RampCase rc)
    {
        double fck = r.Fck, fyk = r.Fyk, fyd = r.Fyd, fctm = Eurocode.Fctm(fck);
        var man = p.Manual.Get(Kind, rc.Id);
        rc.CoverTop = r.RampCoverTop + r.RampGroove; rc.CoverBot = r.RampCoverBottom;
        double h = rc.H;
        rc.G = 25 * h / 1000 + r.RampFinish; rc.Q = r.RampLive;
        rc.PEd = 1.35 * rc.G + 1.5 * rc.Q;
        bool tr = rc.Scheme == RampScheme.Transverse;
        switch (rc.Scheme)
        {
            case RampScheme.Transverse:
                rc.L = rc.B + Math.Min(h, rc.WallT);
                rc.MSpan = rc.PEd * Math.Pow(rc.L / 1000, 2) / 10; rc.MSup = rc.PEd * Math.Pow(rc.L / 1000, 2) / 12;
                rc.VEd = 0.6 * rc.PEd * rc.L / 1000;
                break;
            case RampScheme.Longitudinal:
                rc.L = rc.Lh + h;
                bool mono = rc.EndLo != RampEnd.Support && rc.EndHi != RampEnd.Support;
                rc.MSpan = rc.PEd * Math.Pow(rc.L / 1000, 2) / (mono ? 10 : 8);
                rc.MSup = mono ? rc.PEd * Math.Pow(rc.L / 1000, 2) / 12 : 0.25 * rc.MSpan;
                rc.VEd = (mono ? 0.6 : 0.5) * rc.PEd * rc.L / 1000;
                break;
            default:
                rc.L = 0; rc.MSpan = 0; rc.MSup = 0; rc.VEd = 0;
                break;
        }
        double sMax = Math.Min(Math.Min(2 * h, 250), r.RampMaxSpacing);
        var spac = new double[] { 200, 175, 150, 125, 100 }.Where(s => s <= sMax + 1e-6).ToList();
        var dias = new double[] { 10, 12, 14, 16, 20 }.Where(d => d >= (rc.Scheme == RampScheme.Ground ? 10 : r.RampMinDia)).ToList();
        double dGuess = h - rc.CoverBot - 7;
        rc.AsMin = Math.Max(0.26 * fctm / fyk, 0.0013) * 1000 * dGuess;
        double asReq = rc.MSpan * 1e6 / (0.9 * dGuess * fyd);
        var (dm, sm) = Pick(Math.Max(asReq, rc.AsMin), dias, spac);
        double psi = (rc.G + 0.6 * rc.Q) / Math.Max(rc.PEd, 1e-6);
        for (int it = 0; it < 10 && rc.Scheme != RampScheme.Ground; it++)
        {
            double dd = h - rc.CoverBot - dm / 2, ar = rc.MSpan * 1e6 / (0.9 * dd * fyd), ap = Urim.Area(dm) * 1000 / sm;
            double sig = fyd * psi * ar / ap;
            if (sm <= CrackSpacing(sig, r.RampWk) + 1e-6) break;
            (dm, sm) = Pick(ap * 1.15, dias, spac);
        }
        if (ManualValues.Mesh(man, "kryesoret") is { } mk) { dm = mk.D; sm = mk.S; rc.Manual = true; }
        rc.DiaM = dm; rc.SM = sm;
        rc.D = h - rc.CoverBot - dm / 2;
        rc.AsReq = rc.MSpan * 1e6 / (0.9 * rc.D * fyd);
        rc.AsMin = Math.Max(0.26 * fctm / fyk, 0.0013) * 1000 * rc.D;
        rc.SigmaS = fyd * psi * rc.AsReq / rc.AsProvM;
        rc.SMaxCrack = CrackSpacing(rc.SigmaS, r.RampWk);
        // sipër: rrjeta e plotë ≥ Ø10/20 dhe Mmb
        double dT = h - rc.CoverTop - 6;
        rc.AsTopReq = Math.Max(rc.MSup * 1e6 / (0.9 * dT * fyd), r.RampTopMesh ? Urim.Area(10) * 1000 / 200 : 0.2 * rc.AsReq);
        var (dt, st) = Pick(rc.AsTopReq, new double[] { 10, 12, 14, 16 }, spac);
        if (ManualValues.Mesh(man, "sipër") is { } mt) { dt = mt.D; st = mt.S; rc.Manual = true; }
        rc.DiaT = dt; rc.ST = st;
        // shpërndarëset poshtë ≥ max(20 %, Ø10/20); dytësoret sipër Ø10/20
        var (dd0, sd0) = Pick(Math.Max(0.2 * rc.AsProvM, Urim.Area(10) * 1000 / 200), new double[] { 10, 12 }, spac);
        if (ManualValues.Mesh(man, "shpërndarëse") is { } md) { dd0 = md.D; sd0 = md.S; rc.Manual = true; }
        rc.DiaD = dd0; rc.SD = sd0;
        rc.DiaDT = 10; rc.SDT = Math.Min(200, sMax);
        if (rc.Scheme == RampScheme.Ground) { rc.DiaT = Math.Max(rc.DiaT, 10); }
        // prerja
        double k = Math.Min(2, 1 + Math.Sqrt(200 / rc.D)), rhoL = Math.Min(0.02, rc.AsProvM / (1000 * rc.D));
        double vrd = Math.Max(0.18 / 1.5 * k * Math.Pow(100 * rhoL * fck, 1.0 / 3), 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(fck));
        rc.VRdc = vrd * rc.D;

        Bars(rc, r);

        // kontrollet
        var ch = rc.Checks;
        double hMin = rc.Scheme == RampScheme.Ground ? 150 : Math.Max(rc.L / 30, 200);
        ch.Add(new("Trashësia h", rc.Scheme == RampScheme.Ground ? "R-RA4 (mbi tokë)" : "R-RA4: max(l/30, 20 cm)", $"{Num.Cm(h)} cm",
                   $"≥ {Num.Cm(Num.Up(hMin, 10))} cm", h >= hMin - 0.5, $"rrit h në {Num.Cm(Num.Up(hMin, 10))} cm"));
        if (rc.Scheme != RampScheme.Ground)
            ch.Add(new($"As kryesoret (MEd = {rc.MSpan:0.0} kNm/m)", "EC2 6.1", $"{rc.AsProvM:0} mm²/m", $"≥ {rc.AsReq:0} mm²/m",
                       rc.AsProvM >= rc.AsReq - 1, $"Ø{rc.DiaM:0}/{Num.Cm5(rc.SM)} nuk mjafton"));
        ch.Add(new("As,min", "EC2 9.3.1.1", $"{rc.AsProvM:0} mm²/m", $"≥ {rc.AsMin:0} mm²/m", rc.AsProvM >= rc.AsMin - 1, "dendëso hapin"));
        ch.Add(new("Hapi i kryesoreve", "EC2 9.3.1.1(3) / R-RA6", $"{rc.SM:0} mm", $"≤ {sMax:0} mm", rc.SM <= sMax + 0.5, $"hapi ≤ {sMax:0} mm"));
        double dp = Urim.Area(rc.DiaD) * 1000 / rc.SD;
        ch.Add(new("Shpërndarëset ≥ 20 % dhe ≥ Ø10/20", "EC2 9.3.1.1(2) / R-RA6", $"{dp:0} mm²/m", $"≥ {Math.Max(0.2 * rc.AsProvM, 392.7):0} mm²/m",
                   dp >= Math.Max(0.2 * rc.AsProvM, 392.7) - 1, "Ø10/20"));
        ch.Add(new($"As sipër (Mmb = {rc.MSup:0.0} kNm/m, rrjetë e plotë)", "R-RA6 / EC2 9.3.1.2", $"{rc.AsProvT:0} mm²/m", $"≥ {rc.AsTopReq:0} mm²/m",
                   rc.AsProvT >= rc.AsTopReq - 1, $"duhen {rc.AsTopReq:0} mm²/m sipër"));
        if (rc.Scheme != RampScheme.Ground)
        {
            ch.Add(new($"Plasaritja wk ≤ {r.RampWk:0.0} mm (σs = {rc.SigmaS:0} N/mm²)", "EC2 7.3.3 tab. 7.3N", $"s = {rc.SM:0} mm", $"≤ {rc.SMaxCrack:0} mm",
                       rc.SM <= rc.SMaxCrack + 0.5, "dendëso hapin ose rrit Ø"));
            ch.Add(new("Prerja VEd ≤ VRd,c", "EC2 6.2.2", $"{rc.VEd:0.0} kN/m", $"≤ {rc.VRdc:0.0} kN/m", rc.VEd <= rc.VRdc + 0.05, "rrit h"));
        }
        double slope = rc.IMax * 100, need = RampProfile.Needed(r, rc.Dz);
        var car = RampCar.Of(r);
        ch.Add(new("Pjerrësia i", "R-RA1 (DM 1986 / GaVO)", $"{rc.SlopeText} %", $"≤ {Num.F(r.RampMaxSlope)} %", slope <= r.RampMaxSlope + 0.05,
                   $"zgjat rampën nga {Num.Cm(rc.Lh)} në {Num.Cm(Num.Up(need, 100))} cm (me kalimet)"));
        double kink = rc.Prof.MaxKink * 100;
        ch.Add(new("Kalimet e pjerrësisë", "R-RA2 (gjysma e pjerrësisë)", $"thyerja {Num.F(kink, "0.#")} %", $"≤ {Num.F(Math.Max(r.RampKink, slope / 2), "0.#")} %",
                   kink <= Math.Max(r.RampKink, slope / 2) + 0.05, "vendos kalime me gjysmën e pjerrësisë, 3 m në çdo skaj"));
        ch.Add(new($"Makina te kurrizi (baza {Num.F(car.Base / 1000, "0.00")} m, fundi {Num.Cm(car.Clear)} cm)", "R-RA2; AS/NZS 2890.1 (12 cm)", $"mbeten {Num.F(rc.Belly.Gap / 10, "0.0")} cm",
                   $"≥ {Num.Cm(car.Gap)} cm", rc.Belly.Gap >= car.Gap - 0.5, "makina prek me fund: zgjat kalimin e sipërm"));
        ch.Add(new("Makina te lugina (parakolpët)", "R-RA2", $"mbeten {Num.F(rc.Bumper.Gap / 10, "0.0")} cm", $"≥ {Num.Cm(car.Gap)} cm", rc.Bumper.Gap >= car.Gap - 0.5,
                   "makina prek me parakolp: zgjat kalimin e poshtëm"));
        if (rc.Head is { } hd)
            ch.Add(new("Lartësia e lirë mbi rampë", "R-RA3", $"{Num.F(hd.Free / 1000, "0.00")} m nën faqen e {hd.What}", $"≥ {Num.F(r.RampHeadroom / 1000, "0.00")} m", hd.Free >= r.RampHeadroom - 5,
                       "ul rampën ose hap soletën mbi të"));
        else ch.Add(new("Lartësia e lirë mbi rampë", "R-RA3", "e hapur sipër", $"≥ {Num.F(r.RampHeadroom / 1000, "0.00")} m", true, ""));
        if (slope > 15 && slope <= r.RampMaxSlope + 0.05) rc.Warnings.Add($"i = {Num.F(slope, "0.#")} % > 15 %: e pranueshme vetëm për garazh privat (≤ 20 %)");
        if (rc.Prof.HasTransitions && !rc.Prof.FromModel)
            rc.Warnings.Add($"modeli e ka rampën me një pjerrësi ({Num.F(rc.I * 100, "0.#")} %): fleta, plani dhe 3D e japin me kalime {rc.SlopeText} % ({string.Join("/", rc.Prof.Segs.Select(x => Num.Cm(x.S1 - x.S0)))} cm), skajet në të njëjtat kuota");
        if (slope > 10 && rc.EndHi != RampEnd.Slab)
            rc.Warnings.Add("para rrugës lihet shesh me ≤ 5 % për ≥ 3 m, jashtë rampës (GaVO)");
        if (rc.Scheme == RampScheme.Ground) rc.Warnings.Add("rampë mbi tokë: nënshtresë çakëlli 15–30 cm e ngjeshur, beton i varfër 10 cm; nyje të prera çdo min(25h, 6 m)");
    }

    // ------------------------------------------------------------------------------------------------------------
    // shufrat
    // ------------------------------------------------------------------------------------------------------------

    /// <summary>Vija e një shtrese gjatë rampës në prerjen gjatësore: largësia pingul nga faqja e sipërme.</summary>
    internal static List<P2> Layer(RampCase rc, double offTop) => rc.Prof.Offset(offTop);

    static double Len(List<P2> pts) { double s = 0; for (int i = 1; i < pts.Count; i++) s += (pts[i] - pts[i - 1]).Len; return s; }

    static List<P2> Sub(List<P2> pts, double a, double b)
    {
        var res = new List<P2>(); double acc = 0;
        for (int i = 1; i < pts.Count; i++)
        {
            var p0 = pts[i - 1]; var p1 = pts[i]; double l = (p1 - p0).Len;
            double t0 = Math.Max(a, acc), t1 = Math.Min(b, acc + l);
            if (t1 > t0 + 1e-6)
            {
                var q0 = p0 + (p1 - p0) * ((t0 - acc) / l); var q1 = p0 + (p1 - p0) * ((t1 - acc) / l);
                if (res.Count == 0 || (res[^1] - q0).Len > 0.5) res.Add(q0);
                res.Add(q1);
            }
            acc += l;
        }
        return res;
    }

    /// <summary>Pjesët e shufrës në cm: ato të gjata (≥ 50 cm) në shumëfisha të 5 cm, që të japin bashkë gjatësinë e prerjes.</summary>
    static List<double> Segs(List<P2> pts, double len)
    {
        var l = Enumerable.Range(1, pts.Count - 1).Select(i => (pts[i] - pts[i - 1]).Len).ToList();
        if (l.Count(x => x >= 500) >= 2 && l.All(x => x >= 500))
        {
            l = l.Select(x => Math.Round(x / 50) * 50).ToList();
            l[l.IndexOf(l.Max())] += len - l.Sum();
        }
        return l;
    }

    /// <summary>E njëjta formë me gjatësitë <paramref name="segs"/> (skica e tabelës).</summary>
    static List<P2> Fitted(List<P2> pts, List<double> segs)
    {
        var res = new List<P2> { pts[0] };
        for (int i = 1; i < pts.Count; i++) res.Add(res[^1] + (pts[i] - pts[i - 1]).Unit * segs[i - 1]);
        return res;
    }

    static PitBar Bar(string name, double dia, double spacing, int count, List<P2> path, string note = "")
    {
        double len = Num.Up(Len(path), 50);
        var segs = Segs(path, len);
        return new PitBar
        {
            Name = name, Shape = path.Count > 2 ? "e përkulur" : "drejt", Role = BarRole.Long, Dia = dia, Spacing = spacing, Count = count, Length = len,
            Path = path, Text = string.Join("+", segs.Select(x => Num.Cm(x))), Note = note, Sketch = Edit.DrawnBars.ProfileSketch(Fitted(path, segs), false),
        };
    }

    /// <summary>Copa ≤ 12 m me mbivendosje; <paramref name="at"/> = pika e parë e bashkimit (pjesë e gjatësisë).</summary>
    static List<List<P2>> Pieces(List<P2> path, double lap, double max, double at)
    {
        double L = Len(path);
        if (L <= max) return new() { path };
        int n = (int)Math.Ceiling((L - lap) / (max - lap - 100));
        var res = new List<List<P2>>();
        if (n == 2)
        {
            double cut = Math.Clamp(at * L, L - max + lap / 2 + 50, max - lap / 2 - 50);
            res.Add(Sub(path, 0, cut + lap / 2)); res.Add(Sub(path, cut - lap / 2, L));
            return res;
        }
        double lp = (L + (n - 1) * lap) / n;
        for (int i = 0; i < n; i++) res.Add(Sub(path, i * (lp - lap), Math.Min(L, i * (lp - lap) + lp)));
        return res;
    }

    static void Bars(RampCase rc, Urim r)
    {
        bool tr = rc.Scheme == RampScheme.Transverse;
        double h = rc.H, ct = rc.CoverTop, cb = rc.CoverBot, cEnd = 30;
        // shtresat: kryesoret jashtë
        double dLongB = tr ? rc.DiaD : rc.DiaM, sLongB = tr ? rc.SD : rc.SM;
        double dLongT = tr ? rc.DiaDT : rc.DiaT, sLongT = tr ? rc.SDT : rc.ST;
        double dTrB = tr ? rc.DiaM : rc.DiaD, sTrB = tr ? rc.SM : rc.SD;
        double dTrT = tr ? rc.DiaT : rc.DiaDT, sTrT = tr ? rc.ST : rc.SDT;
        double offTrB = tr ? cb + dTrB / 2 : cb + dLongB + dTrB / 2;          // nga faqja e poshtme
        double offLongB = tr ? cb + dTrB + dLongB / 2 : cb + dLongB / 2;
        double offTrT = tr ? ct + dTrT / 2 : ct + dLongT + dTrT / 2;          // nga faqja e sipërme
        double offLongT = tr ? ct + dTrT + dLongT / 2 : ct + dLongT / 2;
        double Lbd(double d) => Math.Max(Num.Up(Eurocode.LbRqd(d, r.Fck, r.Fyk), 50), 40 * d);
        double lapB = Num.Up(r.Lap(dLongB), 50), lapT = Num.Up(r.Lap(dLongT), 50);
        var top = Layer(rc, offLongT);
        var bot = Layer(rc, h - offLongB);

        // ---- gjatësoret: nga skaji i poshtëm te i sipërmi
        // kthen një ose disa shufra: te thyerja me Δα > 6° shtresa në anën e brendshme kryqëzohet, përndryshe ndjek thyerjen
        List<List<P2>> LongPaths(bool isTop)
        {
            var ln = isTop ? top : bot; double off = isTop ? offLongT : offLongB, dia = isTop ? dLongT : dLongB, lbd = Lbd(dia), ext0 = Math.Max(lbd, 40 * dia);
            P2 U(int k) => (ln[k + 1] - ln[k]).Unit;
            var path = new List<P2>(); int from;
            // skaji i poshtëm (luginë: faqja e sipërme konkave)
            switch (rc.EndLo)
            {
                case RampEnd.Thick:
                {
                    var (enter, k, _) = RampProfile.AtZ(ln, 0);            // ku hyn në radier
                    path.Add(enter - U(k) * lbd); from = k + 1;
                    break;
                }
                case RampEnd.Slab:
                {
                    double zl = isTop ? -off : -rc.TLo + off;
                    var (x, k, _) = RampProfile.AtZ(ln, zl); from = k + 1;
                    if (isTop && rc.KneeLo > 6)
                    {
                        // kryqëzim: drejt përtej pikës ≥ max(lbd, 40Ø), jo nën mbulesën e poshtme
                        var e = x - U(k) * ext0;
                        double zMin = -rc.TLo + cb + 10;
                        if (e.Y < zMin) e = x + U(k) * ((zMin - x.Y) / U(k).Y);
                        path.Add(e);
                    }
                    else { path.Add(new P2(x.X - lbd, zl)); path.Add(x); }
                    break;
                }
                default:
                    path.Add(RampProfile.AtS(ln, cEnd).Q); from = 1;
                    break;
            }
            // skaji i sipërm (kurriz: faqja e poshtme konkave)
            var tail = new List<P2>(); int to;
            switch (rc.EndHi)
            {
                case RampEnd.Slab:
                case RampEnd.Thick:
                {
                    double zl = isTop ? rc.Dz - off : rc.Dz - rc.THi + off;
                    var (x, k, _) = RampProfile.AtZ(ln, zl); to = k;
                    if (!isTop && rc.KneeHi > 6)
                    {
                        var e = x + U(k) * ext0;
                        double zMax = rc.Dz - ct - 10;
                        if (e.Y > zMax) e = x + U(k) * ((zMax - x.Y) / U(k).Y);
                        tail.Add(e);
                    }
                    else { tail.Add(x); tail.Add(new P2(x.X + lbd, zl)); }
                    break;
                }
                default:
                    tail.Add(RampProfile.AtS(ln, rc.Lh - cEnd).Q); to = ln.Count - 2;
                    break;
            }
            // thyerjet e kalimeve
            var res = new List<List<P2>>();
            for (int k = from; k <= to; k++)
            {
                bool concave = isTop == rc.Prof.Slope(k) > rc.Prof.Slope(k - 1);
                if (concave && rc.KneeAt(k) > 6) { path.Add(ln[k] + U(k - 1) * ext0); res.Add(path); path = new List<P2> { ln[k] - U(k) * ext0 }; }
                else path.Add(ln[k]);
            }
            path.AddRange(tail); res.Add(path);
            return res;
        }
        int nLongB = (int)Math.Floor((rc.B - 2 * cEnd - dLongB) / sLongB + 1e-9) + 1;
        int nLongT = (int)Math.Floor((rc.B - 2 * cEnd - dLongT) / sLongT + 1e-9) + 1;
        string roleB = tr ? "shpërndarëse poshtë (gjatë pjerrësisë)" : "kryesoret poshtë (gjatë pjerrësisë)";
        string roleT = tr ? "sipër gjatë pjerrësisë" : "kryesoret sipër (gjatë pjerrësisë)";
        foreach (bool isTop in new[] { false, true })
            foreach (var path in LongPaths(isTop))
            {
                double lap = isTop ? lapT : lapB;
                var pcs = Pieces(path, lap, r.MaxBarLength, isTop ? 0.58 : 0.42);
                foreach (var pc in pcs)
                    rc.Bars.Add(Bar(isTop ? roleT : roleB, isTop ? dLongT : dLongB, isTop ? sLongT : sLongB, isTop ? nLongT : nLongB, pc, pcs.Count > 1 ? $"mbivendosje {Num.Cm(lap)}" : ""));
            }

        // ---- tërthoret: prerja tërthore (t nga faqja e majtë e murit, z nga faqja e poshtme e pllakës)
        // shtrirja gjatë pjerrësisë: nga ku shtresa del mbi radierin/soletën e poshtme deri te skaji i sipërm
        (double T0, double T1) Range(double offTop)
        {
            var ln = Layer(rc, offTop);
            double t0 = cEnd, t1 = RampProfile.Length(ln) - cEnd;
            if (rc.EndLo is RampEnd.Thick or RampEnd.Slab) t0 = Math.Max(t0, Num.Up(RampProfile.AtZ(ln, 40).T, 10));
            return (t0, t1);
        }
        int nTrR((double T0, double T1) rg, double s) => (int)Math.Floor((rg.T1 - rg.T0) / s + 1e-9) + 1;
        var rB = Range(h - offTrB); var rT = Range(offTrT);
        bool wl = rc.Walls.Any(w => w.Left), wr = rc.Walls.Any(w => !w.Left);
        double tL = wl ? rc.Walls.Where(w => w.Left).Max(w => w.T) : 0, tR = wr ? rc.Walls.Where(w => !w.Left).Max(w => w.T) : 0;
        double eL = wl ? Math.Max(10 * dTrB, tL - 30 - 25) : -cEnd, eR = wr ? Math.Max(10 * dTrB, tR - 30 - 25) : -cEnd;
        var trB = new List<P2> { new(-eL, offTrB), new(rc.B + eR, offTrB) };
        rc.CrossBars.Add(rc.Bars.Count); rc.CrossRange[rc.Bars.Count] = rB;
        rc.Bars.Add(Bar(tr ? "kryesoret poshtë (tërthore)" : "shpërndarëse poshtë (tërthore)", dTrB, sTrB, nTrR(rB, sTrB), trB));
        double lbdT = Lbd(dTrT);
        double eLt = wl ? Math.Max(10 * dTrT, tL - 30 - 25) : -cEnd, eRt = wr ? Math.Max(10 * dTrT, tR - 30 - 25) : -cEnd;
        double legL = wl ? Math.Max(Num.Up(lbdT - eLt, 50), 150) : h - ct - cb - dTrT;
        double legR = wr ? Math.Max(Num.Up(lbdT - eRt, 50), 150) : h - ct - cb - dTrT;
        double zt = h - offTrT;
        var trT = new List<P2> { new(-eLt, zt - legL), new(-eLt, zt), new(rc.B + eRt, zt), new(rc.B + eRt, zt - legR) };
        rc.CrossBars.Add(rc.Bars.Count); rc.CrossRange[rc.Bars.Count] = rT;
        rc.Bars.Add(Bar(tr ? "kryesoret sipër (tërthore, me këmbë në mur)" : "sipër tërthore", dTrT, sTrT, nTrR(rT, sTrT), trT));

        // ---- skajet e lira: U me këmbë ≥ 2h dhe 2Ø12 gjatë skajit (EC2 9.3.1.4)
        foreach (bool hi in new[] { false, true })
        {
            if ((hi ? rc.EndHi : rc.EndLo) != RampEnd.Free) continue;
            // U pingul me pllakën, rreth gjatësoreve, me këmbët gjatë pjerrësisë
            double leg = Num.Up(Math.Max(2 * h, 400), 50), dU = 10;
            double aOff = ct + dLongT + dU / 2 + 1, bOff = h - cb - dLongB - dU / 2 - 1, depth = bOff - aOff;
            var lnU = Layer(rc, aOff);
            var uE = hi ? (lnU[^1] - lnU[^2]).Unit : (lnU[1] - lnU[0]).Unit;
            double s = hi ? rc.Lh - cEnd - depth * uE.Y : cEnd;
            var a = RampProfile.AtS(lnU, s).Q; var b = a - uE.Perp * depth;
            var u = uE * (hi ? -1 : 1);
            var path = new List<P2> { a + u * leg, a, b, b + u * leg };
            rc.Bars.Add(Bar($"U skaji i lirë {(hi ? "sipër" : "poshtë")}", dU, sLongB, nLongB, path, "EC2 9.3.1.4"));
            var edge = new List<P2> { new(-eL, 0), new(rc.B + eR, 0) };
            rc.CrossBars.Add(rc.Bars.Count);
            rc.Bars.Add(Bar($"2Ø12 skaji i lirë {(hi ? "sipër" : "poshtë")}", 12, 0, 2, edge, "brenda U"));
        }
        // thyerjet me Δα ≤ 6° (shufrat e ndjekin): kapëse U Ø8/20, dy rreshta rreth thyerjes
        void Clip(string where, double at)
        {
            var path = new List<P2> { new(0, h - ct), new(0, cb), new(150, cb), new(150, h - ct) };
            rc.ClipAt[rc.Bars.Count] = at;
            rc.Bars.Add(Bar($"kapëse U te {where}", 8, 200, 2 * nLongB, path, "Δα ≤ 6°"));
        }
        if (rc.EndLo == RampEnd.Slab && rc.KneeLo <= 6) Clip("gjuri poshtë", 0);
        for (int k = 1; k < rc.Prof.Count; k++)
            if (rc.KneeAt(k) <= 6) Clip(rc.Prof.Slope(k) > rc.Prof.Slope(k - 1) ? "kalimi poshtë" : "kalimi sipër", rc.Prof.Top[k].X);
        if (rc.EndHi == RampEnd.Slab && rc.KneeHi <= 6) Clip("gjuri sipër", rc.Lh);
        int nr = 1;
        foreach (var b in rc.Bars) b.Nr = nr++;
    }
}
