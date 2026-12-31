using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Një rresht i kontrollit gjatë vizatimit: vlera, kufiri dhe a kalon. <see cref="Soft"/> = vërejtje, jo gabim (praktikë ose diçka për t'u parë).</summary>
public sealed record DrawCheck(string Name, string Value, string Limit, bool Ok, bool Soft = false, string Why = "");

/// <summary>Lidhja analitike e elementit që po vizatohet, me fjalë; <see cref="Ok"/> = false kur skaji nuk mbahet ose kalon bc/4.</summary>
public sealed record DrawLink(string Text, bool Ok);

/// <summary>
/// Kontrolli gjatë vizatimit (Urimi, faqet e PDF-së "Moduli Modeli": "Kontrolli gjatë vizatimit" dhe "Lidhja analitike"): elementi që po
/// vizatohet provohet sikur të ishte klikuar tani, dhe dalin rregullat që varen vetëm nga gjeometria. Armimi kontrollohet më pas, me forcat.
/// </summary>
public sealed partial class PlanEditor
{
    /// <summary>Pika ku shkon elementi tani: kursori, ose vendi i distancës së shkruar.</summary>
    P2 _to;

    static string Mt(double mm) => Num.F(mm / 1000, "0.00");

    /// <summary>Rreshtat për gjendjen e tanishme; bosh kur ende s'është nisur asgjë.</summary>
    public (List<DrawCheck> Checks, List<DrawLink> Links, string Sum) Drawing()
    {
        var c = new List<DrawCheck>(); var k = new List<DrawLink>(); _sum = "";
        switch (Tool)
        {
            case PlanTool.Beam when Points.Count > 0: BeamNow(Points[^1], _to, c, k); break;
            case PlanTool.Wall when Points.Count > 0: WallNow(Points[^1], _to, c, k); break;
            case PlanTool.Column when GhostPoly.Count > 2: if (AddOp(Cursor) is { } col) ColumnNow(col, c, k); else c.Add(new(char.ToUpper(HasColumn[0]) + HasColumn[1..], "", "", false, false, "Zgjidhe atë për t'i ndryshuar seksionin")); break;
            case PlanTool.Slab when SlabForm == SlabForm.Cantilever: CantNow(c); break;
            case PlanTool.Slab when BayNow: BayChecks(c); break;
            case PlanTool.Slab when NewSlab == SlabKind.Raft: if (Points.Count > 0 && SlabPoly(_to) is { Count: > 2 } rp && !PlanEdit.SelfCuts(rp)) { FoundHot.Clear(); FoundHot.Add(RaftGhost(rp, "polilinja")); FoundNow(c, k); FoundHot.Clear(); } break;
            case PlanTool.Slab when Points.Count > 0: SlabNow(SlabPoly(_to), c); break;
            case PlanTool.Found: FoundNow(c, k); break;
            case PlanTool.Ramp: RampNow(c, k); break;
            case PlanTool.Pool: PoolNow(c, k); break;
            case PlanTool.Hole when Points.Count > 0: var h = Geo.BoundsOf(new[] { Points[0], _to }); HoleNow(new() { h.Min, new(h.MaxX, h.MinY), h.Max, new(h.MinX, h.MaxY) }, c); break;
            case PlanTool.Opening: DoorNow(c); break;
            case PlanTool.Stair when Points.Count > 0 && StairDraft is null && StairNote.Length > 0: c.Add(new("Shkalla nuk futet këtu", "", "", false, false, char.ToUpper(StairNote[0]) + StairNote[1..] + ".")); break;
            case PlanTool.Stair: c.AddRange(StairChecks().Select(x => new DrawCheck(x.Name, x.Value, "", x.Ok))); break;
            case PlanTool.Line when Points.Count > 0 && Into != LineTo.None: LineNow(c, k); break;
        }
        return (c, k, _sum);
    }

    /// <summary>Ajo që po vihet, me një rresht: "3 trarë · 16.40 m · 2.5 m³ beton".</summary>
    string _sum = "";
    static string M3(double mm3) => $"{Num.F(mm3 / 1e9, mm3 < 1e10 ? "0.0" : "0")} m³ beton";

    /// <summary>A ka çfarë të vendoset tani (butoni "Vendos …").</summary>
    public bool CanPlace => _cutsMode ? CutCan : Typed.Length > 0 || Tool switch
    {
        PlanTool.Column => GhostPoly.Count > 2, PlanTool.Opening => NewAt is not null, PlanTool.Slab when SlabForm == SlabForm.Cantilever => CantAt is not null, PlanTool.Slab when BayNow => BayAt.Count > 0, PlanTool.Slab when SlabForm == SlabForm.Poly => Points.Count > 2 || _arcOpen && Points.Count > 1,
        PlanTool.Found => FoundMode == FoundMode.Ties ? Points.Count > 0 || FoundTies.Count > 0 : FoundPicked.Count > 0 || Proposal().All.Count > 0,
        PlanTool.Dig => DigForm == DigForm.Raft || DigForm == DigForm.Rect && Points.Count > 0 || Points.Count > 2, PlanTool.Pool => PoolForm == PoolForm.Poly ? Points.Count > 2 : Points.Count > 0, PlanTool.Line when LineForm is LineForm.Poly or LineForm.Spline => Points.Count > 1, _ => Busy,
    };

    /// <summary>Butoni "Vendos …": njësoj si klikimi ose Enter te vendi ku u la mausi.</summary>
    public void Place()
    {
        if (Typed.Length == 0 && Points.Count > 0 && Tool == PlanTool.Dig && DigForm == DigForm.Rect) { DigPoint(Cursor); Track(); Update(); return; }
        Key("Enter");
    }

    /// <summary>Provon veprimet dhe jep modelin e katit me elementin e ri; null kur nuk shkon (arsyeja del si rresht).</summary>
    (VkProject P, PlanLevel Lv, List<PlanEl> Mine, AnalyticFloor F)? Tried(List<PlanOp> ops, List<DrawCheck> c)
    {
        void Bad(string why) => c.Add(new(char.ToUpper(why[0]) + why[1..], "", "", false));
        if (ops.Count == 0) { if (LineNote.Length > 0) Bad(LineNote); return null; }
        var (p, res) = S.Try(ops); if (!res.Ok) { if (res.Error.Length > 0) Bad(res.Error); return null; } _trial = p;
        var lv = PlanLevel.Of(p, Same(p.Levels, Level)); var ids = ops.SelectMany(o => o.New ?? new()).ToHashSet();
        return (p, lv, lv.Els.Where(e => ids.Contains(e.Id)).ToList(), Analytic.Floor(p, lv, S.Rules.AnalyticMerge));
    }

    static Element? El(VkProject p, string id) => p.Elements.FirstOrDefault(e => e.Id == id);
    /// <summary>Vija që bëhet element: kontrollohet copa që po hiqet, ose kontura e plotë kur bëhet kolonë, soletë ose hapje.</summary>
    void LineNow(List<DrawCheck> c, List<DrawLink> k)
    {
        if (Into is LineTo.Column or LineTo.Slab or LineTo.Hole)
        {
            if (NewLine(_to, true)?.Pts() is not { Count: > 2 } p || PlanEdit.SelfCuts(Geo.Clean(p))) return;
            As(Into, () => { if (Into == LineTo.Slab) SlabNow(p, c); else if (Into == LineTo.Hole) HoleNow(p, c); else { var op = ColumnOp(p, out var why); if (op is not null) ColumnNow(op, c, k); else if (why.Length > 0) c.Add(new(char.ToUpper(why[0]) + why[1..], "", "", false)); } return 0; });
            return;
        }
        if (LineForm == LineForm.Rect) { if (Into == LineTo.Beam) { var q = RectPts(Points[0], _to); if ((_to - Points[0]).Len > 300) As(Into, () => { BeamNow(q[0], q[1], c, k); return 0; }); } else ShaftNow(c); return; }
        if (LineForm is LineForm.Circle or LineForm.Spline || _arcOpen || ArcNext) return;
        P2 a = Points[^1], b = _to; if ((b - a).Len > 100) As(Into, () => { if (Into == LineTo.Beam) BeamNow(a, b, c, k); else WallNow(a, b, c, k); return 0; });
    }

    static double Wide(IReadOnlyList<P2> poly, P2 across) { var w = poly.Select(q => q.Dot(across)).ToList(); return w.Max() - w.Min(); }

    // ================================================================= trau

    void BeamNow(P2 a, P2 b, List<DrawCheck> c, List<DrawLink> k)
    {
        if (Tried(LineOps(a, b), c) is not { } t || t.Mine.Count == 0) return;
        double span = 0, cant = 0, small = double.MaxValue, wide = double.MaxValue, e = -1, eLim = 0; int ends = 0, held = 0; var off = new List<ALink>(); string at = "", who = ""; var over = new List<string>();
        var others = t.Lv.Els.Where(o => o.Cat == Cat.Beam && !o.Below && t.Mine.All(m => m.Id != o.Id) && (o.B - o.A).Len > 1).ToList();
        foreach (var m in t.Mine)
        {
            var bar = t.F.Bars.FirstOrDefault(x => x.Elem == m.Id); var ls = t.F.Links.Where(l => l.Elem == m.Id && l.End < 2).ToList(); var u = (m.B - m.A).Unit;
            ends += 2; held += ls.Count(l => l.Kind is LinkKind.Direct or LinkKind.Rigid); off.AddRange(t.F.Links.Where(l => l.Elem == m.Id));
            if (bar is not null)
            {
                // trau që kryqëzohet dhe është po aq i lartë e mban këtë (rrjetë trarësh): hapësira ndahet edhe aty
                var ts = bar.Pts.Select(q => (q - m.A).Dot(u)).ToList(); double t0 = ts.Min(), t1 = ts.Max();
                foreach (var o in others.Where(o => o.E.H >= BeamH - 1))
                {
                    var v = (o.B - o.A).Unit; double den = u.Cross(v); if (Math.Abs(den) < 0.17) continue; double x = (o.A - m.A).Cross(v) / den, y = (m.A + u * x - o.A).Dot(v), near = o.E.B / 2 / Math.Abs(den) + 250;
                    if (y < -100 || y > (o.B - o.A).Len + 100 || x < t0 + near || x > t1 - near || ts.Any(q => Math.Abs(q - x) < near)) continue; ts.Add(x); over.Add(S.Name(o.E));
                }
                ts.Sort();
                for (int i = 0; i + 1 < ts.Count; i++)
                {
                    double s = ts[i + 1] - ts[i]; bool free = i == 0 && ls.Any(l => l.End == 0 && l.Kind == LinkKind.Free) || i + 2 == ts.Count && ls.Any(l => l.End == 1 && l.Kind == LinkKind.Free);
                    if (free) cant = Math.Max(cant, s); else { span = Math.Max(span, s); small = Math.Min(small, s); }
                }
            }
            foreach (var l in t.F.Links.Where(l => l.Elem == m.Id && l.HostCat == Cat.Column && l.Limit > 0))
            {
                if (El(t.P, l.Host) is not { } col) continue; double bc = Wide(PlanEl.Outline(col, true), u.Perp), lim = Math.Min(bc + BeamH, 2 * bc);
                if (lim < wide) { wide = lim; at = S.Name(col); } if (e < 0 || l.E.Len / l.Limit > e / eLim) { e = l.E.Len; eLim = l.Limit; who = S.Name(col); }
            }
        }
        if (span > 0) { double need = span / 12; c.Add(new($"Lartësia: {Mt(span)} m / 12", Cm(BeamH), $"≥ {Num.F(Math.Ceiling(need / 10 - 0.05), "0")} cm", BeamH >= need - 1, true, "Praktikë për trarë ramash; i sheshtë del më i ulët: uljen e jep kontrolli i armimit (EC2 7.4.2)")); }
        if (cant > 0) c.Add(new($"Konsoli: {Mt(cant)} m / 6", Cm(BeamH), $"≥ {Num.F(Math.Ceiling(cant / 60 - 0.05), "0")} cm", BeamH >= cant / 6 - 1, true, "Praktikë; ulja e konsolit kontrollohet me forcat (EC2 7.4.2, K = 0.4)"));
        if (wide < double.MaxValue) c.Add(new($"Gjerësia te {at}", Cm(BeamB), $"≤ {Cm(wide)} cm", BeamB <= wide + 0.5, false, "min(bc + hw; 2bc), EC8 5.4.1.2.1(3)"));
        if (e >= 0) c.Add(new($"Zhvendosja nga {who}", Cm(e), $"≤ {Cm(eLim)} cm", e <= eLim + 0.5, false, "bc/4, EC8 5.4.1.2.1(2)"));
        c.Add(new("Skajet me mbështetje", $"{held} nga {ends}", "", held > 0 && (held == ends || cant > 0), held > 0, "Skaji i lirë llogaritet si konsol"));
        if (small < 2 * BeamH) c.Add(new("Pjesa më e shkurtër", Cm(small), $"≥ {Cm(2 * BeamH)} cm", false, true, "Trau i shkurtër merr prerje të madhe: 2 × lartësia"));
        Tell(off, k); if (over.Count > 0) k.Add(new($"Kryqëzohet me {string.Join(", ", over.Distinct().Take(4))}{(over.Distinct().Count() > 4 ? " …" : "")}: mbahet edhe aty", true)); double len = t.Mine.Sum(m => (m.B - m.A).Len); _sum = $"{(t.Mine.Count == 1 ? "1 tra" : $"{t.Mine.Count} trarë")} {Cm(BeamB)}×{Cm(BeamH)} · {Mt(len)} m · {M3(len * BeamB * BeamH)}";
    }

    /// <summary>Lidhjet me fjalë: nyjet direkte bashkë, lidhjet e ngurta një nga një, skajet e lira.</summary>
    void Tell(List<ALink> ls, List<DrawLink> k)
    {
        string N(ALink l) => El(S.Live, l.Host) is { } h ? S.Name(h) : "pjesa ngjitur"; string List(IEnumerable<string> s) { var l = s.Distinct().ToList(); return string.Join(", ", l.Take(4)) + (l.Count > 4 ? $" … ({l.Count})" : ""); }
        var ok = ls.Where(l => l.Kind == LinkKind.Direct).ToList(); if (ok.Count > 0) k.Add(new($"Nyje direkt te {List(ok.Select(N))}", true));
        foreach (var l in ls.Where(l => l.Kind == LinkKind.Rigid).GroupBy(l => l.Host).Take(4)) { var x = l.MaxBy(y => y.E.Len)!; k.Add(new($"Lidhje e ngurtë {Cm(x.E.Len)} cm te {N(x)}{(x.Ok ? "" : $", mbi bc/4 = {Cm(x.Limit)}")}", x.Ok)); }
        int free = ls.Count(l => l.Kind == LinkKind.Free); if (free > 0) k.Add(new("Skaji i lirë: konsol, pa mbështetje të rreme", true));
        if (ls.Any(l => l.Kind == LinkKind.Open)) k.Add(new("Asnjë mbështetje: nuk lidhet me asgjë", false));
    }

    // ================================================================= muri dhe kafazi

    void WallNow(P2 a, P2 b, List<DrawCheck> c, List<DrawLink> k)
    {
        var ops = LineOps(a, b); if (Tried(ops, c) is not { } t || t.Mine.Count == 0) return;
        var m = t.Mine[0]; double L = (m.B - m.A).Len, tall = ops[0].Z?.Max(z => z.Length > 1 ? z[1] - z[0] : 0) ?? 0; var ls = t.F.Links.Where(l => l.Elem == m.Id || l.Host == m.Id).ToList(); bool Joined(int end) => ls.Any(l => l.Elem == m.Id && l.End == end);
        bool alone = !Joined(0) && !Joined(1) && ls.Count == 0;
        c.Add(new("Gjatësia / trashësia", Num.F(L / WallT, "0.0"), "> 4", L > 4 * WallT, !alone, alone ? "Nën 4 është kolonë: vizatoje me \"Kolonë\" (EC8 5.1.2)" : "Pjesë e një grupi muresh; vetëm do të ishte kolonë (EC8 5.1.2)"));
        ThickNow(tall, c); if (!Basement && !_closed) { double lc = Math.Max(0.15 * L, 1.5 * WallT); int n = (Joined(0) ? 0 : 1) + (Joined(1) ? 0 : 1); if (n > 0 && L > 4 * WallT) c.Add(new(n == 2 ? "Koloncina në të dy skajet" : "Koloncina në skajin e lirë", Cm(Num.Up(lc, 50)), $"≥ {Cm(lc)} cm", true, false, "max(0.15 lw; 1.5 bw), EC8 5.4.3.4.2(6); shtohet vetë te armimi")); }
        if (_closed) c.Add(new("Kafazi mbyllet", LineNote.Replace("mbyllet kafazi, ", ""), "", true));
        Tell(ls.Where(l => l.Elem == m.Id).ToList(), k); if (ls.Any(l => l.Host == m.Id)) k.Add(new($"{ls.Count(l => l.Host == m.Id)} skaje të tjera kapen te aksi i tij", true));
        if (k.Count == 0) k.Add(new("Aksi në mes të murit; asgjë nuk e takon ende", true));
        var up = ops.SelectMany(o => o.Z ?? new()).Where(z => z.Length > 1).ToList(); _sum = $"Muri {Mt(L)} m · t={Cm(WallT)}{(up.Count > 1 ? $" · {up.Count} kate" : "")} · {M3(L * WallT * up.Sum(z => z[1] - z[0]))}";
    }

    void ThickNow(double tall, List<DrawCheck> c)
    {
        double need = Math.Max(150, tall / 20); c.Add(new($"Trashësia ≥ {Mt(tall)} m / 20", Cm(WallT), $"≥ {Cm(Math.Ceiling(need / 10) * 10)} cm", WallT >= need - 0.5, false, "max(15 cm; hs/20), EC8 5.4.1.2.3(1)"));
        if (Basement) c.Add(new("Muri kundër dheut", Cm(WallT), "≥ 25 cm", WallT >= 250, true, "Praktikë: dy rrjeta, mbulesa 4–5 cm dhe hidroizolimi"));
    }

    /// <summary>Katër mure nga dy cepa: pusi i lirë brenda tyre.</summary>
    void ShaftNow(List<DrawCheck> c)
    {
        var q = RectPts(Points[0], _to); if (q.Count < 4) return; double x = (q[1] - q[0]).Len, y = (q[3] - q[0]).Len, t = Into == LineTo.Basement ? _baseT : _wallT, less = Loc switch { LineLoc.Outer => 2 * t, LineLoc.Inner => 0, _ => t };
        double w = x - less, h = y - less; if (w < 100 || h < 100) return; _sum = $"{Cm(w)}×{Cm(h)} cm brenda · muret t={Cm(t)}";
        c.Add(new("Brenda mureve", $"{Cm(w)}×{Cm(h)}", "cm", true)); if (Into != LineTo.Wall) return;
        double lo = Math.Min(w, h), hi = Math.Max(w, h); c.Add(new("Kabina 110×140 (630 kg) nxë", $"{Cm(lo)}×{Cm(hi)}", "≥ 160×175 cm", lo >= 1600 && hi >= 1750, true, "Pusi i zakonshëm për 8 persona; përmasat e sakta i jep prodhuesi i ashensorit"));
        bool wall = Math.Min(x, y) > 4 * t; c.Add(new("Çdo anë është mur", Num.F(Math.Min(x, y) / t, "0.0"), "> 4", wall, true, "Gjatësia / trashësia, EC8 5.1.2"));
    }

    // ================================================================= kolona

    void ColumnNow(PlanOp? op, List<DrawCheck> c, List<DrawLink> k)
    {
        if (op is null) return; if (op.Z is null or { Count: 0 }) { c.Add(new("Nuk ka kat sipër: shtoje te \"Katet\"", "", "", false)); return; }
        if (Tried(new() { op }, c) is not { } t || t.Mine.FirstOrDefault(m => !m.Below) is not { } m) return;
        bool round = op.H <= 0; double b = round ? op.B : Math.Min(op.B, op.H), h = round ? op.B : Math.Max(op.B, op.H), tall = op.Z.Max(z => z[1] - z[0]), area = Math.Abs(Geo.Area(m.Poly));
        _sum = $"Kolonë {ColShapes.TypeOf(op.B, op.H, op.Shape)[2..].Replace('x', '×')}{(op.Z.Count > 1 ? $" · {op.Z.Count} kate" : "")} · {M3(area * op.Z.Sum(z => z[1] - z[0]))}";
        if (op.Shape is null && !round) c.Add(new("Raporti i brinjëve", Num.F(h / b, "0.0"), "≤ 4", h <= 4 * b + 0.5, false, "Mbi 4 është mur: vizatoje me \"Mur\" (EC2 9.5.1)"));
        c.Add(new($"Brinja më e vogël ≥ {Mt(tall)} m / 20", Cm(b), $"≥ {Cm(Math.Ceiling(Math.Max(200, tall / 20) / 10) * 10)} cm", b >= Math.Max(200, tall / 20) - 0.5, true, "Praktikë; përkulja kontrollohet me forcat (EC2 5.8)"));
        var ls = t.F.Links.Where(l => l.Host == m.Id || l.Elem == m.Id).ToList(); var foot = ls.FirstOrDefault(l => l.Elem == m.Id); var hosts = t.F.Links.Where(l => l.Cat == Cat.Beam && l.HostCat == Cat.Column && (l.Node - m.C).Len < Math.Max(b, 300)).ToList();
        var beams = hosts.Where(l => l.Limit > 0).ToList(); if (beams.Count > 0) { var w = beams.MaxBy(l => l.E.Len / l.Limit)!; c.Add(new($"Zhvendosja e trarëve ({beams.Count})", Cm(w.E.Len), $"≤ {Cm(w.Limit)} cm", w.Ok, false, "bc/4, EC8 5.4.1.2.1(2)")); }
        double axis = S.Live.Grids.Where(g => g.C is null && (g.B - g.A).Len > 1).SelectMany(g => S.Live.Grids.Where(o => o.C is null && (o.B - o.A).Len > 1 && Math.Abs((g.B - g.A).Unit.Cross((o.B - o.A).Unit)) > 0.2).Select(o => Cross(g.A, g.B, o.A, o.B))).Select(q => (q - m.C).Len).DefaultIfEmpty(-1).Min();
        if (axis >= 0) c.Add(new("Nga kryqëzimi i akseve", Cm(axis), "cm", true));
        k.Add(new("Nyja në mes të kolonës, në çdo kat", true)); if (foot is not null && op.New?.Contains(foot.Host) == true) k.Add(new("Vazhdon në katin poshtë, nyje me nyje", true)); else if (foot is not null && foot.Host.Length > 0) k.Add(new(foot.Kind == LinkKind.Rigid ? $"Poshtë: lidhje e ngurtë {Cm(foot.E.Len)} cm te {S.Name(El(t.P, foot.Host)!)}" : $"Poshtë mbështetet te {S.Name(El(t.P, foot.Host)!)}", foot.HostCat is Cat.Column or Cat.Wall));
        var near = hosts.Select(l => El(t.P, l.Elem)).OfType<Element>().Select(S.Name).Distinct().ToList(); if (near.Count > 0) k.Add(new($"Kapen këtu: {string.Join(", ", near.Take(4))}{(near.Count > 4 ? " …" : "")}", true));
    }

    static P2 Cross(P2 a, P2 b, P2 c, P2 d) { var u = b - a; var v = d - c; return a + u * ((c - a).Cross(v) / u.Cross(v)); }

    // ================================================================= soleta dhe hapjet

    void CantNow(List<DrawCheck> c)
    {
        if (CantAt is not { } at) return; double q = CantOut / (SlabH - S.Live.Info.CoverSlab - 5), area = Math.Abs(Geo.Area(at.Poly)); c.Add(new("Dalja / lartësia e punës", Num.F(q, "0.0"), "≤ 10", q <= 10, true, "Mbi 10 rritet trashësia: uljen e konsolit e jep armimi (EC2 7.4.2, K = 0.4)"));
        c.Add(new("Sipërfaqja", Num.F(area / 1e6, "0.0"), "m²", true)); _sum = $"Ballkon {Cm(CantOut)} cm · h={Cm(SlabH)} · {Num.F(area / 1e6, "0.0")} m² · {M3(area * SlabH)}";
    }

    /// <summary>Soleta me një klikim: një fushë kontrollohet si soleta e vizatuar; te gjithë kati tregohet fusha me dritën më të madhe.</summary>
    void BayChecks(List<DrawCheck> c)
    {
        if (BayAt.Count == 0) { if (_bay is { Slab.Length: > 0 }) c.Add(new("Fusha", "e ka soletën", "", true, true)); return; }
        double area = BayAt.Sum(b => Math.Abs(Geo.Area(b.Poly)) - b.Holes.Sum(h => Math.Abs(Geo.Area(h)))); int holes = BayAt.Sum(b => b.Holes.Count);
        if (SlabForm == SlabForm.Floor) { var l = Bays.Where(b => b.Slab.Length == 0 && !b.Shaft).ToList(); c.Add(new("Fushat që mbulohen", $"{l.Count}", "", true)); if (l.OrderByDescending(b => { var x = Geo.BoundsOf(b.Clear); return Math.Min(x.W, x.H); }).FirstOrDefault() is { } big) { var one = new List<DrawCheck>(); SlabNow(big.Poly, one); c.AddRange(one.Where(x => !x.Name.StartsWith("Sipërfaqja")).Select(x => x with { Name = x.Name + " (fusha më e madhe)" })); } c.Add(new("Sipërfaqja gjithsej", $"{Num.F(area / 1e6, "0.0")}", "m²", true)); }
        else { SlabNow(BayAt[0].Poly, c); if (_bay is { Shaft: true }) c.Add(new("Pusi ose vendi i shkallës", "mbyllet", "", true, true, "Kjo fushë është pus ashensori, shkallë, pishinë ose rampë; soleta e mbyll")); }
        if (holes > 0) c.Add(new("Hapjet (pusi, shkalla)", $"{holes}", "", true)); _sum = $"{Num.F(area / 1e6, "0.0")} m² · {M3(area * SlabH)}";
    }

    void SlabNow(List<P2>? p, List<DrawCheck> c)
    {
        double d = SlabH - S.Live.Info.CoverSlab - 5; if (p is not { Count: > 2 }) return; if (PlanEdit.SelfCuts(Geo.Clean(p))) { c.Add(new("Kontura pret vetveten", "", "", false)); return; }
        var bb = Geo.BoundsOf(p); double area = Math.Abs(Geo.Area(p)); int sides = 0, on = 0; var held = Lv.Els.Where(e => e.Cat is Cat.Beam or Cat.Wall && e.Poly.Count > 2).ToList();
        for (int i = 0; i < p.Count; i++)
        {
            P2 a = p[i], b = p[(i + 1) % p.Count]; if ((b - a).Len < 600) continue; sides++;
            if (Enumerable.Range(1, 5).Count(j => { var x = a + (b - a) * (j / 6.0); return held.Any(e => Geo.Inside(e.Poly, x) || Geo.DistToPoly(e.Poly, x) < 60); }) >= 4) on++;
        }
        // drita: mes trarëve dhe mureve që kalojnë brenda konturës, në dy drejtimet nga qendra
        double lx = Clear(new P2(1, 0)), ly = Clear(new P2(0, 1)), l = Math.Min(lx, ly);
        if (!Joisted) c.Add(new($"Ulja: {Mt(l)} m / {Num.F(d / 1000, "0.000")} m", Num.F(l / d, "0.0"), "≤ 40", l / d <= 40, true, "Drita e shkurtër / lartësia e punës; kufiri i saktë del me armimin (EC2 7.4.2)"));
        else c.Add(new($"Lartësia: {Mt(l)} m / 25", Cm(SlabH), $"≥ {Num.F(Math.Ceiling(l / 250 - 0.05), "0")} cm", SlabH >= l / 25 - 1, true, "Praktikë për soletat me traveta; ulja del me armimin (EC2 7.4.2)"));
        if (Joisted)
        {
            double block = NewJoist is { Block: > 0 } j ? j.Block : S.Rules.JoistBlock, top = NewJoist is { Topping: > 0 } j2 ? j2.Topping : S.Rules.JoistTopping, need = Math.Max(50, block / 10);
            c.Add(new("Shtresa ≥ blloku / 10", Cm(top), $"≥ {Cm(need)} cm", top >= need - 0.5, false, "EC2 5.3.1(6): ≥ 5 cm dhe ≥ 1/10 e hapësirës mes travetave"));
        }
        c.Add(new("Skajet mbi trarë ose mure", $"{on} nga {sides}", "", on >= 2, true, "Skaji pa mbështetje llogaritet i lirë")); c.Add(new("Sipërfaqja", Num.F(area / 1e6, "0.0"), "m²", true));
        _sum = $"{(Joisted ? "Traveta" : "Soletë")} h={Cm(SlabH)} · {Cm(bb.W)}×{Cm(bb.H)} · {Num.F(area / 1e6, "0.0")} m²{(Joisted ? "" : $" · {M3(area * SlabH)}")}";

        double Clear(P2 u)
        {
            // hapësira më e madhe mes mbështetjeve, në disa prerje paralele me u
            double best = 0; var n = u.Perp; double v0 = p.Min(q => q.Dot(n)), v1 = p.Max(q => q.Dot(n));
            foreach (double f in new[] { 0.2, 0.35, 0.5, 0.65, 0.8 })
            {
                var o = n * (v0 + (v1 - v0) * f); var ts = new List<double>(); Hit(p); double t0 = ts.DefaultIfEmpty(0).Min(), t1 = ts.DefaultIfEmpty(0).Max(); ts.Clear();
                foreach (var e in held.Where(e => Math.Abs((e.B - e.A).Unit.Dot(u)) < 0.9)) { var was = ts.Count; Hit(e.Poly); if (ts.Count - was >= 2) { double m = (ts[was] + ts[^1]) / 2; ts.RemoveRange(was, ts.Count - was); if (m > t0 - 300 && m < t1 + 300) ts.Add(m); } else ts.RemoveRange(was, ts.Count - was); }
                ts.Add(t0); ts.Add(t1); ts.Sort(); for (int i = 0; i + 1 < ts.Count; i++) best = Math.Max(best, ts[i + 1] - ts[i]);
                void Hit(IReadOnlyList<P2> poly) { for (int i = 0; i < poly.Count; i++) { P2 a = poly[i] - o, b = poly[(i + 1) % poly.Count] - o; double sa = a.Dot(n), sb = b.Dot(n); if (sa > 0 != sb > 0) ts.Add((a + (b - a) * (sa / (sa - sb))).Dot(u)); } }
            }
            return best;
        }
    }

    bool Joisted => NewSlab is SlabKind.JoistCross or SlabKind.JoistOne or SlabKind.Waffle;

    void HoleNow(List<P2> poly, List<DrawCheck> c)
    {
        var b = Geo.BoundsOf(poly); if (b.W < 50 || b.H < 50) return; _sum = $"Hapje {Cm(b.W)}×{Cm(b.H)} cm · {Num.F(Math.Abs(Geo.Area(poly)) / 1e6, "0.00")} m²";
        var on = Lv.Els.Where(e => e.Cat == Cat.Slab && e.Poly.Count > 2 && Geo.Inside(e.Poly, b.Center)).ToList(); c.Add(new("Përmasat", $"{Cm(b.W)}×{Cm(b.H)}", "cm", true));
        c.Add(new("Bie brenda soletës", on.Count > 0 ? string.Join(", ", on.Take(2).Select(e => S.Name(e.E))) : "jo", "", on.Count > 0));
        var cut = Lv.Els.Where(e => e.Cat == Cat.Beam && PlanSheet.ClipConvex(poly, e.Poly) is { Count: > 2 } x && Math.Abs(Geo.Area(x)) > 1e4).ToList(); c.Add(new("Nuk pret trarë", cut.Count == 0 ? "po" : string.Join(", ", cut.Take(3).Select(e => S.Name(e.E))), "", cut.Count == 0));
        var near = Lv.Els.Where(e => e.Cat == Cat.Column).Select(e => (E: e, D: poly.Min(q => Geo.Inside(e.Poly, q) ? 0 : Geo.DistToPoly(e.Poly, q)))).OrderBy(x => x.D).FirstOrDefault(); double d = (on.FirstOrDefault()?.E.B ?? 200) - S.Live.Info.CoverSlab - 5;
        // te soleta me trarë shpimi nuk e kërkon
        if (near.E is not null && !Lv.Els.Any(e => e.Cat == Cat.Beam && Geo.DistToPoly(e.Poly, near.E.C) < 600)) c.Add(new($"Larg {S.Name(near.E.E)} (6d)", Cm(near.D), $"≥ {Cm(6 * d)} cm", near.D >= 6 * d, true, "Afër kolonës hapja ul rezistencën në shpim (EC2 6.4.2(3))"));
    }

    void DoorNow(List<DrawCheck> c)
    {
        if (NewAt is not { } n || Lv.Get(n.Wall) is not { } w || GhostDims.Count < 2) return; double t = w.E.B; double.TryParse(GhostDims[0].Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var l); double.TryParse(GhostDims[1].Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var r); l *= 10; r *= 10;
        void Side(string name, double x) => c.Add(x < 1 ? new(name, "s'ka: hapja nis te faqja", "", true) : new($"{name} / trashësia", Num.F(x / t, "0.0"), "> 4", x > 4 * t, true, "Nën 4 copa e murit punon si kolonë (EC8 5.1.2)"));
        Side("Copa majtas", l); Side("Copa djathtas", r); double z0 = Math.Min(w.E.P1.Z, w.E.P2.Z), top = PlanLevel.Top(w.E), over = top - z0 - NewOpening.Head;
        if (over > 0) c.Add(new("Arkitra sipër", Cm(over), "≥ 40 cm", over >= 400, true, "Lartësia e trarit mbi hapje, bashkë me soletën")); else c.Add(new("Hapja del mbi murin", Cm(NewOpening.Head), $"≤ {Cm(top - z0)} cm", false));
        // hapjet në të njëjtin vend te katet e tjera
        var stack = PlanLevel.Stack(S.Live, w.E); int same = stack.Count(e => e.Openings.Any(o => Math.Abs(PlanOpenings.Local(w.E, PlanOpenings.At(e, o.Offset + o.Width / 2)).X - PlanOpenings.Local(w.E, n.At).X) < 30)), any = stack.Count(e => e.Openings.Count > 0);
        if (stack.Count > 1) c.Add(new("Njëra mbi tjetrën", All ? $"{stack.Count} kate" : any == 0 ? "vetëm ky kat" : $"{same} nga {any}", "", All || same == any, true, "Hapjet e zhvendosura mes kateve prishin rrugën e forcave"));
        _sum = $"{(NewOpening.Kind == "derë" ? "Derë" : "Dritare")} {Cm(NewOpening.Width)}×{Cm(NewOpening.Height)} në {S.Name(w.E)}{(All && stack.Count > 1 ? $" · {stack.Count} kate" : "")}";
    }
}
