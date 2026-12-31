using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Checks;

/// <summary>
/// Kontrolli i soletave, radierit dhe gropave që i armon vetë programi (<see cref="SlabDesign"/>, <see cref="PitDesign"/>): kur
/// elementi nuk ka hekur nga Revit-i, kontrollohet armimi i projektuar – i njëjti që del në fletë dhe te paneli.
/// </summary>
public static class SlabChecks
{
    /// <summary>A e projekton programi këtë soletë/radier (pa hekur nga Revit-i).</summary>
    public static bool Designed(Element e) =>
        e.Rebar.Count == 0 && e.Outline.Count >= 3 && e.Cat is Cat.Slab or Cat.Foundation && e.Role.Length == 0 && SlabDesign.Designable(PlanSheet.KindOf(e))
        && !RampDesign.IsRamp(e) && !PoolDesign.IsPoolSlab(e) && !JoistDesign.IsJoistSlab(e);

    /// <summary>
    /// Elementet që përfaqëson soleta e planit: ajo vetë dhe të njëjtat në katet e tjera të grupit tip (e njëjta qendër dhe
    /// sipërfaqe, e njëjta lartësi nga niveli).
    /// </summary>
    public static List<string> Same(VkProject p, PlanSheet.Floor fl, PlanSheet.SlabEl s)
    {
        var res = new List<string> { s.Id };
        if (fl.Levels.Count < 2) return Edit.PlanTowers.WithTips(p, res);
        var c = Geo.Centroid(s.Outer); double a = Math.Abs(Geo.Area(s.Outer)), dz = s.Z - fl.Levels[0].Elev;
        foreach (var e in p.Elements)
        {
            if (e.Id == s.Id || e.Cat is not (Cat.Slab or Cat.Foundation) || e.Outline.Count < 3) continue;
            double z = e.Outline.Max(q => q.Z);
            if (!fl.Levels.Any(l => Math.Abs(l.Elev + dz - z) <= 60)) continue;
            var poly = e.Outline.Select(q => q.XY).ToList();
            if ((Geo.Centroid(poly) - c).Len <= 60 && Math.Abs(Math.Abs(Geo.Area(poly)) - a) <= 0.01 * a) res.Add(e.Id);
        }
        return Edit.PlanTowers.WithTips(p, res);
    }

    /// <summary>Plani dhe soleta që e përfaqëson elementin (edhe kur elementi është në një kat tjetër të grupit tip).</summary>
    public static (PlanSheet.Floor Floor, PlanSheet.SlabEl Slab)? Find(VkProject p, IEnumerable<PlanSheet.Floor> floors, string id)
    {
        var all = floors as IReadOnlyList<PlanSheet.Floor> ?? floors.ToList();
        foreach (var fl in all) if (fl.Slabs.FirstOrDefault(s => s.Id == id) is { } s) return (fl, s);
        foreach (var fl in all.Where(f => f.Typical)) foreach (var s in fl.Slabs) if (Same(p, fl, s).Contains(id)) return (fl, s);
        return null;
    }

    /// <summary>
    /// Rreshtat e kontrollit të një solete: As dhe hapi në çdo shtresë e drejtim (paneli më i ngarkuar) dhe shpimi te kolona më
    /// e rrezikuar.
    /// </summary>
    public static List<CheckLine> Lines(SlabFloorDesign fd, string id, double thickness)
    {
        var res = new List<CheckLine>();
        var pans = fd.Panels.Where(x => x.P.S.Id == id).ToList();
        if (pans.Count == 0 && fd.Fl.Slabs.FirstOrDefault(s => s.Id == id) is { } bare && Rim(fd.Fl, bare) is { } rim) { res.Add(rim); return res; }
        double h = pans.Count > 0 ? pans[0].H : thickness;
        string many = pans.Count > 1 ? $", më i ngarkuari nga {pans.Count} {(pans.Any(q => q.Flat || q.P.S.Kind == Drawing.SlabKind.Raft) ? "zona" : "panele")}" : "";
        foreach (var lay in new[] { "poshtë", "sipër" })
            foreach (var ax in new[] { "X", "Y" })
            {
                var rows = new List<(double Prov, double Req, double S, double Lim)>();
                foreach (var pd in pans)
                    for (int j = 0; j < 2; j++)
                    {
                        if ((Math.Abs(pd.W[j].X) >= Math.Abs(pd.W[j].Y) ? "X" : "Y") != ax) continue;
                        bool bot = lay == "poshtë";
                        if (!bot && pd.Top[j].D <= 0) continue;
                        bool main = pd.AsBot[j] >= pd.AsBot[1 - j]; double prov = bot ? pd.ProvBot(j) : pd.ProvTop(j);
                        // grupet me dorë: sa hekur ka mbetur në të vërtetë te fusha
                        if (fd.Auto is not null) { int pi = fd.Panels.IndexOf(pd); foreach (var n in fd.Needs) if (n.Kind == "hapësira" && n.Panel == pi && n.J == j && n.Layer == (bot ? SlabLayer.Bottom : SlabLayer.Top)) prov = n.Now; }
                        rows.Add((prov, bot ? pd.AsBot[j] : pd.AsTop[j], bot ? pd.Bot[j].S : pd.Top[j].S,
                                  main ? Math.Min(3 * h, 400) : Math.Min(3.5 * h, 450)));
                    }
                if (rows.Count == 0) continue;
                var w = rows.OrderBy(x => x.Req <= 0 ? double.MaxValue : x.Prov / x.Req).First();
                res.Add(new($"As {lay} {ax}{many}", "EC2 9.3.1.1 / 6.1", $"{w.Prov:0} mm²/m", $"≥ {w.Req:0} mm²/m", w.Prov >= w.Req - 1,
                            $"{lay} {ax}: duhen {w.Req:0} mm²/m"));
                var ws = rows.OrderByDescending(x => x.S - x.Lim).First();
                res.Add(new($"Hapi {lay} {ax}", "EC2 9.3.1.1(3)", $"{ws.S:0} mm", $"≤ {ws.Lim:0} mm", ws.S <= ws.Lim + 5, $"ul hapin në ≤ {ws.Lim:0} mm"));
            }
        // sipër mbi trarët, muret dhe te konsolat; pa trarë: te kolonat
        var mine = fd.Needs.Where(n => n.Panel >= 0 && n.Panel < fd.Panels.Count && fd.Panels[n.Panel].P.S.Id == id && n.Need > 1).ToList();
        foreach (var (kinds, layer, name) in new[] { (new[] { "mbështetja", "konsoli" }, SlabLayer.Top, "As mbi mbështetje"), (new[] { "kolona" }, SlabLayer.Top, "As sipër te "), (new[] { "kolona" }, SlabLayer.Bottom, "As poshtë te "), (new[] { "muri" }, SlabLayer.Top, "As mbi murin "), (new[] { "muri" }, SlabLayer.Bottom, "As nën murin ") })
        {
            var of = mine.Where(n => n.Layer == layer && kinds.Contains(n.Kind)).ToList(); if (of.Count == 0) continue; var n0 = of.MinBy(n => n.Now / n.Need)!; string axis = Math.Abs(n0.W.X) >= Math.Abs(n0.W.Y) ? "X" : "Y";
            res.Add(new($"{name}{n0.Name} {axis}".Replace("  ", " "), n0.Col is null ? "EC2 6.1, 9.3.1.2" : "EC2 6.1, 9.4.1", $"{n0.Now:0} mm²/m", $"≥ {n0.Need:0} mm²/m", n0.Ok, $"shto {Math.Max(0, n0.Need - n0.Now):0} mm²/m {(layer == SlabLayer.Top ? "sipër" : "poshtë")}"));
        }
        // shtesat mes shufrave të rrjetës: a kalon betoni (EC2 8.2(2))
        if (fd.Tight.Where(x => x.Panel >= 0 && x.Panel < fd.Panels.Count && fd.Panels[x.Panel].P.S.Id == id).ToList() is { Count: > 0 } gaps)
        {
            var (g, m, free, lim) = gaps.Select(x => (x.Set, x.Mesh, x.Free, x.Lim)).MinBy(x => x.Free / x.Lim);
            res.Add(new($"Shtesat: hapësira e lirë {(g.Layer == SlabLayer.Top ? "sipër" : "poshtë")} {(g.DirX ? "X" : "Y")}", "EC2 8.2(2)", $"{free:0} mm (Ø{g.Dia:0}/{Num.Cm5(g.S)} mes Ø{m.D:0}/{Num.Cm5(m.S)})", $"≥ {lim:0} mm", free >= lim - 0.5, "më pak shtesa me Ø më të trashë, ose rrit trashësinë"));
        }
        // plasaritja (EC2 7.3.4) me hekurin që është aty
        if (fd.Needs.Where(n => n.Mq > 1 && n.WkMax > 0 && n.Panel >= 0 && n.Panel < fd.Panels.Count && fd.Panels[n.Panel].P.S.Id == id).Select(n => (N: n, Wk: Rules.Crack.Width(n.Mq, n.H, n.D, new[] { (n.Dia, n.Now) }, fd.Fck))).ToList() is { Count: > 0 } cracks)
        {
            var (n0, wk) = cracks.MaxBy(x => x.Wk); double lim = n0.WkMax; string face = n0.Layer == SlabLayer.Top ? "sipër" : "poshtë";
            res.Add(new($"Plasaritja {face} {(n0.Kind == "hapësira" ? "te rrjeta" : n0.Name.Length > 0 ? "te " + n0.Name : "mbi mbështetje")}", "EC2 7.3.4", $"wk = {(double.IsFinite(wk) ? Num.F(wk, "0.00") : "∞")} mm (M = {n0.Mq:0} kNm/m)", $"≤ {Num.F(lim, "0.0#")} mm", wk <= lim + 5e-3, $"shto hekur {face} ose përdor Ø më të vogël"));
        }
        // përkulja: momenti që kërkon As ndaj atij që mban betoni me hekur në një shtresë (x = 0.45d, EC2 5.5(4))
        if (res.Count > 0 && fd.Fcd > 0 && mine.Where(n => n.D > 0).Select(n => (N: n, U: Bending(n.Need, n.D, fd.Fcd, fd.Fyd))).Where(x => x.U > 0).OrderByDescending(x => x.U).FirstOrDefault() is { U: > 0 } bend)
        {
            if (bend.U <= 1.0005) res[0] = res[0] with { Use = bend.U, UseBy = "M" };
            else res.Add(new($"Përkulja {(bend.N.Layer == SlabLayer.Top ? "sipër" : "poshtë")}: betoni i shtypur{(bend.N.Name.Length > 0 ? " te " + bend.N.Name : "")}", "EC2 5.5(4), 6.1", $"MEd / MRd = {(bend.U < 9 ? Num.F(bend.U, "0.00") : "> 2")}", "≤ 1.00 (x ≤ 0.45d)", false, "rrit trashësinë") { Use = bend.U, UseBy = "M" });
        }
        if (mine.Where(n => n.Reach > 0).ToList() is { Count: > 0 } far)
        {
            var n0 = far.MinBy(n => n.Out / n.Reach)!; res.Add(new("Zgjatja e shtesave", "EC2 9.2.1.3, 8.4", $"{Num.Cm(n0.Out)} cm", $"≥ {Num.Cm(n0.Reach)} cm nga faqja", n0.Out >= n0.Reach - 25, $"zgjat shtesën sipër deri {Num.Cm(n0.Reach)} cm nga faqja"));
        }
        if (fd.Auto is not null && fd.Fl.Slabs.FirstOrDefault(s => s.Id == id) is { } own)
        {
            var hand = fd.Sets.Where(s => s.Hand.Length > 0 && s.Panel >= 0 && s.Panel < fd.Panels.Count && fd.Panels[s.Panel].P.S == own).ToList(); var sup = fd.Fl.Supports; int all = hand.Sum(s => s.Count), gone = hand.Sum(s => s.Bars.Count(b => !SlabHand.Within(fd.Fl, b, sup)));
            if (all > 0) res.Add(new("Shufrat brenda betonit", "EC2 4.4.1", gone == 0 ? $"{all} me dorë" : $"{gone} nga {all} dalin jashtë", "në soletë, trarë dhe mure", gone == 0, "shkurto ose zhvendos shufrat që dalin në hapje ose jashtë soletës"));
            if (hand.Count > 0 && hand.MaxBy(s => s.S) is { } wideSet) { double lim = Math.Min(3.5 * h, 450); res.Add(new("Hapi me dorë", "EC2 9.3.1.1(3)", $"{wideSet.S:0} mm", $"≤ {lim:0} mm", wideSet.S <= lim + 5, $"ul hapin në ≤ {lim:0} mm")); }
        }
        // toka nën radier: presioni në shfrytëzim te skaji më i ngarkuar
        if (pans.Where(x => x.SoilSls > 0).MaxBy(x => x.SoilSls) is { } so)
            res.Add(new("Presioni i tokës (shfrytëzim)", "EC7 6.5.2, 6.6.2", $"{so.SoilSls:0} kN/m²" + (so.SoilE.Len > 50 ? $" (e = {Num.Cm(so.SoilE.Len)} cm)" : ""), $"≤ {so.SoilAllow:0} kN/m²", so.SoilSls <= so.SoilAllow + 0.5, "zgjero radierin, vendos pilota ose ndrysho σ e lejuar sipas studimit gjeologjik (RB-01)") { Use = so.SoilSls / Math.Max(so.SoilAllow, 1), UseBy = "toka" });
        res.AddRange(fd.Own.Where(x => x.S.Id == id).Select(x => x.Line));
        // shpimi: kolonat brenda kësaj solete
        var slab = fd.Fl.Slabs.FirstOrDefault(s => s.Id == id);
        var zs = fd.Punch.Where(z => slab is null || Geo.Inside(slab.Outer, z.Col.C) || Geo.DistToPoly(slab.Outer, z.Col.C) < 500).ToList();
        if (zs.Count > 0)
        {
            var u0 = zs.OrderByDescending(z => z.VEd0 / z.VRdMax).First();
            res.Add(new(u0.Wall || u0.Pile ? $"Shpimi te {u0.Name}, faqja" : $"Shpimi te faqja e {u0.Col.Mark}", "EC2 6.4.5(3)", $"{Num.F(u0.VEd0)} MPa", $"≤ {Num.F(u0.VRdMax)} MPa", u0.VEd0 <= u0.VRdMax, "rrit trashësinë, kolonën ose shto kapitel") { Use = u0.VEd0 / Math.Max(u0.VRdMax, 1e-3), UseBy = "shpimi te faqja" });
            var u1 = zs.OrderByDescending(z => z.VEd1 / z.VRdc).First();
            bool studs = u1.Need && u1.Studs > 0;
            res.Add(new($"Shpimi në u1 te {u1.Name}" + (studs ? $", me {u1.Label}" : ""), "EC2 6.4.4" + (studs ? " / 6.4.5" : ""), $"{Num.F(u1.VEd1)} MPa",
                        studs && !u1.Raft ? $"≤ {Num.F(u1.KMax, "0.0#")}·vRd,c = {Num.F(u1.KMax * u1.VRdc)} MPa me kunja" : $"≤ {Num.F(u1.VRdc)} MPa", !u1.Need || studs && !u1.Over, u1.Over ? "rrit trashësinë, kolonën ose shto kapitel (kmax, 6.4.5(1))" : "shto kunja, hekur ose trashësi") { Use = u1.VEd1 / Math.Max(studs && !u1.Raft ? u1.KMax * u1.VRdc : u1.VRdc, 1e-3), UseBy = "shpimi" });
        }
        return res;
    }

    /// <summary>MEd/MRd,lim për 1 m soletë: As e nevojshme (mm²/m) me lartësinë efektive d (mm), fcd dhe fyd (MPa).</summary>
    internal static double Bending(double asReq, double d, double fcd, double fyd)
    {
        double f = asReq * fyd, x = f / (0.8 * 1000 * fcd), lim = 0.8 * 0.45 * d; if (x * 0.8 >= d) return 9; double m = f * (d - 0.4 * x); return m / (1000 * lim * fcd * (d - lim / 2));
    }

    /// <summary>Kontrollet e shkruara nga projektimi si tekst ("✗", "NUK KALON", "rrit h" = nuk kalon).</summary>
    public static IEnumerable<CheckLine> FromText(IEnumerable<string> checks, string clause)
    {
        foreach (var c in checks)
        {
            int i = c.IndexOf(':');
            string name = i is > 0 and < 60 ? c[..i] : "Kontrolli", rest = i is > 0 and < 60 ? c[(i + 1)..].Trim() : c;
            bool ok = !(c.Contains('✗') || c.Contains("NUK KALON") || c.Contains("rrit h") || c.Contains(" < As,min"));
            yield return new(name, clause, rest, "", ok, ok ? "" : rest);
        }
    }

    /// <summary>Soleta nga e cila shkalla ose kafazi ka lënë vetëm një buzë nën 30 cm pranë trarëve: nuk ka panel për të armuar; null kur ka.</summary>
    static CheckLine? Rim(PlanSheet.Floor fl, PlanSheet.SlabEl s) => s.Kind != SlabKind.Solid || PlanSheet.ClearWidth(fl, fl.Supports, s) is var w && w >= 300 ? null
        : s.Holes.Count > 0 ? new("Buza rreth hapjes", "EC2 9.3.1.4", "vetëm buzë", "nën 30 cm: derdhet me traun, pa rrjetë më vete", true)
        : new("Gjerësia jashtë trarëve", "EC2 9.3.1.4", w < 1 ? "0 cm" : $"nën {w / 10 + 10:0} cm", "≥ 30 cm që të ketë rrjetën e vet", false, w < 1 ? "soleta është e tëra mbi trarët: fshije" : "zgjeroje, ose fshije dhe zgjero traun");

    /// <summary>Kontrolli i soletave dhe radierit që armon programi; <paramref name="ids"/> = vetëm planet me këto elemente.</summary>
    /// <param name="designs">Projektimet e gatshme të të gjitha planeve (<see cref="All"/>); null = llogariten këtu.</param>
    internal static IEnumerable<ElementCheck> Run(VkProject p, Urim r, Func<Element, bool> want, ISet<string>? ids, IReadOnlyList<SlabFloorDesign>? designs = null)
    {
        var mine = p.Elements.Where(e => want(e) && Designed(e)).ToDictionary(e => e.Id);
        if (mine.Count == 0) yield break;
        var done = new HashSet<string>(); List<PlanSheet.Floor>? floors = null;
        bool Has(PlanSheet.Floor fl) => fl.Slabs.Any(s => Same(p, fl, s).Any(x => mine.ContainsKey(x) && (ids is null || ids.Contains(x))));
        foreach (var fd in designs?.Where(d => Has(d.Fl)) ?? SlabDesign.Run(p, r, want: Has))
            foreach (var s in fd.Fl.Slabs)
            {
                var same = Same(p, fd.Fl, s).Where(mine.ContainsKey).ToList();
                if (same.Count == 0 || ids is not null && !same.Any(ids.Contains)) continue;
                var lines = Lines(fd, s.Id, s.H);
                if (lines.Count == 0) continue;
                var e = mine[same[0]];
                var ch = p.Chosen.GetValueOrDefault(SlabDesign.Kind + ":" + s.Id);
                var ec = new ElementCheck
                {
                    Cat = e.Cat, Mark = e.Mark.Length > 0 ? e.Mark : e.Type, Where = GridRef.Label(p, Geo.BoundsOf(s.Outer).Center, 1e9),
                    Level = SlabSheet.FloorName(fd.Fl), Section = $"h={Num.Cm(s.H)}", At = Geo.BoundsOf(s.Outer).Center, HasRebar = true, Origin = "auto",
                    Provided = ch is null ? "" : string.Join(" | ", ch.Select(x => $"{x.Key} {x.Value}")),
                };
                foreach (var id in same) { ec.Ids.Add(id); done.Add(id); }
                ec.Lines.AddRange(lines);
                yield return ec;
            }
        // soleta që plani nuk e projektoi dot (pa panel të mbyllur): mbetet pa armim. Kur prej saj ka mbetur vetëm buza rreth shkallës, nuk ka ç'armohet.
        foreach (var e in mine.Values.Where(e => !done.Contains(e.Id) && (ids is null || ids.Contains(e.Id))))
        {
            var ec = Checker.Panel(p, e, r, e.Cat == Cat.Foundation);
            if (ec.Status == Status.NoRebar && e.Cat == Cat.Slab
                && (floors ??= PlanSheet.Floors(p, r)).SelectMany(fl => fl.Slabs.Where(s => Same(p, fl, s).Contains(e.Id)).Select(s => Rim(fl, s))).FirstOrDefault(l => l is not null) is { } l)
            {
                ec.HasRebar = l.Ok; ec.Lines.Clear(); ec.Lines.Add(l);
            }
            yield return ec;
        }
    }

    /// <summary>Projektimet për kontrollin e plotë, një herë për soletat, radierin dhe gropat: planet me soleta që armon programi dhe plani më i ulët.</summary>
    internal static List<SlabFloorDesign> All(VkProject p, Urim r)
    {
        var mine = p.Elements.Where(Designed).Select(e => e.Id).ToHashSet();
        return SlabDesign.Run(p, r, want: fl => fl.Lowest || fl.Slabs.Any(s => Same(p, fl, s).Any(mine.Contains)));
    }

    /// <summary>Gropat e ashensorit që armon programi: një rresht për çdo tip G1, G2….</summary>
    internal static IEnumerable<ElementCheck> Pits(VkProject p, Urim r, IReadOnlyList<SlabFloorDesign>? designs = null)
    {
        foreach (var pd in PitDesign.Run(p, r, null, designs?.Where(d => d.Fl.Lowest).ToList()))
        {
            var at = pd.Center;
            var ec = new ElementCheck
            {
                Cat = Cat.Foundation, Mark = $"Gropa {pd.Mark}", Where = GridRef.Label(p, at, 1e9), Level = Num.Level(pd.Zf),
                Section = $"gropë ashensori, fundi {Num.Cm(pd.Tf)}, muret {Num.Cm(pd.Tw)}", At = at, HasRebar = true, Origin = "auto",
                Provided = $"U Ø{pd.DU:0}/{Num.Cm5(pd.SU)} | sythe Ø{pd.DL:0}/{Num.Cm5(pd.SL)} | gjatësore Ø{pd.DH:0}/{Num.Cm5(pd.SH)}",
            };
            ec.Ids.AddRange(pd.Ids);
            ec.Lines.AddRange(FromText(pd.Checks, "EC2 6.1, 9.6.3"));
            yield return ec;
        }
    }
}
