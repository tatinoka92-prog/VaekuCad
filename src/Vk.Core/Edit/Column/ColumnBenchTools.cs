using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Sheet = Vk.Core.Drawing.Drawing;

namespace Vk.Core.Edit;

public sealed partial class ColumnBench
{
    // ================================================================== mjeti

    ColTool _tool = ColTool.Select; readonly List<int> _picks = new(); P2? _at; int _over = -1; string _snap = ""; double _tol = 40;
    /// <summary>Çfarë po tërhiqet: "shufra" (numri), "poshte"/"lart" (kufiri i zonës së dendur) ose "mbivendosja".</summary>
    (string Kind, int I)? _drag; double _z;

    public ColTool Tool { get => _tool; set { Cancel(); _tool = value; Message = ""; if (value != ColTool.Select) { _sel.Clear(); Loop = null; Zone = null; } Touch(); } }
    /// <summary>Lë vizatimin e nisur; mjeti mbetet.</summary>
    public void Cancel() { _picks.Clear(); _at = null; _over = -1; _snap = ""; _drag = null; }
    /// <summary>Një stafë po vizatohet (janë klikuar shufra).</summary>
    public bool Drawing => _picks.Count > 0 || _drag is not null;

    /// <summary>Çfarë pritet nga përdoruesi (rreshti poshtë pamjes).</summary>
    public string Prompt => Locked.Length > 0 ? Locked : _tool switch
    {
        ColTool.Select => _sel.Count == 1 ? IsCorner(_sel.Min) ? $"Shufra e qoshes Ø{Sb.DiaOf(_sel.Min)}: ndrysho Ø-në poshtë; vendi mbetet" : $"Shufra Ø{Sb.DiaOf(_sel.Min)}: tërhiqe përgjatë faqes, shkruaj largësinë nga qoshja, ndrysho Ø-në ose Delete"
            : _sel.Count > 1 ? $"{_sel.Count} shufra: ndrysho Ø-në poshtë ose Delete" : Loop is { } h && h < Sb.Hoops.Count ? ColumnHand.IsOuter(Sb.Hoops[h]) ? "Stafa e jashtme mbetet gjithmonë" : $"{HoopName(Sb.Hoops[h])}: Delete e fshin" : Zone is not null ? "Shkruaj hapin e zonës te rreshti poshtë" : "Kliko një shufër ose një stafë te prerja; kufijtë blu te lartësia tërhiqen",
        ColTool.Bar => $"Shufër Ø{_dia}: kliko mbi vijën e stafës te prerja{(_at is null ? "" : _snap.Length > 0 ? " · " + _snap : "")}",
        ColTool.Loop => _picks.Count == 0 ? "Stafë e mbyllur: kliko shufrën e parë" : "Kliko shufrën përballë (qoshja tjetër) ose një tjetër në të njëjtën faqe",
        ColTool.Poly => _picks.Count < 3 ? $"Stafë me kënde: kliko shufrat me radhë ({_picks.Count})" : $"{_picks.Count} shufra · kliko të parën ose Enter e mbyll",
        ColTool.Tie => _picks.Count == 0 ? "Stafë C: kliko shufrën e parë" : "Kliko shufrën e dytë",
        ColTool.Zone => "Kliko te lartësia ku mbaron zona e dendur (gjysma e poshtme ose e sipërme)",
        _ => "",
    };

    /// <summary>Largësia e lejuar e kapjes te prerja (mm), sipas zmadhimit.</summary>
    public double Reach { get => _tol; set => _tol = Math.Clamp(value, 8, 80); }

    // ------------------------------------------------------------------ kapja mbi vijën e shufrave

    static List<double> CornersOf(IReadOnlyList<P2> l)
    {
        var res = new List<double>(); int n = l.Count; for (int i = 0; i < n; i++) { var u = (l[i] - l[(i + n - 1) % n]).Unit; var v = (l[(i + 1) % n] - l[i]).Unit; if (Math.Abs(Math.Asin(Math.Clamp(u.Cross(v), -1, 1))) * 180 / Math.PI > 30) res.Add(Geo.PerimeterParam(l, l[i])); } return res.OrderBy(t => t).ToList();
    }
    static double Fwd(double from, double to, double tot) => ((to - from) % tot + tot) % tot;
    List<P2> RingOf(P2 p, double dia) => Lines(dia).OrderBy(l => Geo.DistToPoly(l, p)).First();
    /// <summary>Shufrat fqinje të vendit p në të njëjtën vijë: para dhe pas (largësia qendër–qendër).</summary>
    (int Prev, int Next) Around(P2 p, int? but)
    {
        var ring = RingOf(p, Sb.Dia); double tot = Geo.Perimeter(ring), t = Geo.PerimeterParam(ring, p); var on = Enumerable.Range(0, Sb.Count).Where(k => k != but && Geo.DistToPoly(ring, Sb.Pos[k]) < 25).Select(k => (K: k, D: Fwd(t, Geo.PerimeterParam(ring, Sb.Pos[k]), tot))).OrderBy(x => x.D).ToList(); return on.Count == 0 ? (-1, -1) : (on[^1].K, on[0].K);
    }
    /// <summary>Vendi mbi vijën e shufrave: mesi mes dy fqinjëve, përballë një shufre tjetër, mesi i faqes; përndryshe cm të plotë nga qoshja.</summary>
    P2 Snap(P2 q, int dia, int? moving)
    {
        _snap = ""; var ring = RingOf(Section.Nearest(Lines(dia), q), dia); var p = Geo.Closest(ring, q); double best = Math.Min(_tol, 45); P2? at = null;
        void Try(P2 c, string what) { c = Geo.Closest(ring, c); double d = (c - p).Len; if (d < best) { best = d; at = c; _snap = what; } }
        var (a, b) = Around(p, moving); double tot = Geo.Perimeter(ring);
        if (a >= 0 && a != b) { double ta = Geo.PerimeterParam(ring, Geo.Closest(ring, Sb.Pos[a])), tb = Geo.PerimeterParam(ring, Geo.Closest(ring, Sb.Pos[b])); Try(Along(ring, ta + Fwd(ta, tb, tot) / 2), "mesi mes dy shufrave"); }
        if (Sec.Kind != ShapeKind.Circle)
        {
            var c = Sec.Bounds.Center; Try(new P2(c.X, p.Y), "mesi i faqes"); Try(new P2(p.X, c.Y), "mesi i faqes");
            for (int k = 0; k < Sb.Count; k++) { if (k == moving) continue; var o = Sb.Pos[k]; if ((o - p).Len < 60) continue; foreach (var m in new[] { new P2(o.X, p.Y), new P2(p.X, o.Y) }) if (Geo.DistToPoly(ring, m) < 1) Try(m, "përballë shufrës tjetër"); }
        }
        if (at is { } s) return s; var cs = CornersOf(ring); if (cs.Count == 0) return p; double t = Geo.PerimeterParam(ring, p), from = cs.OrderBy(x => Math.Min(Fwd(x, t, tot), Fwd(t, x, tot))).First(), f = Fwd(from, t, tot), r = Fwd(t, from, tot); return Along(ring, f <= r ? from + Math.Round(f / 10) * 10 : from - Math.Round(r / 10) * 10);
    }

    /// <summary>Largësia (mm, qendër–qendër) e shufrës së zgjedhur nga qoshja më parë; null kur nuk ka një të vetme që lëviz.</summary>
    public double? FromCorner { get { if (_tool != ColTool.Select || _sel.Count != 1 || Locked.Length > 0 || IsCorner(_sel.Min)) return null; var (ring, c, t) = Seat(_sel.Min); return c is { } x ? Fwd(x, t, Geo.Perimeter(ring)) : null; } }
    (List<P2> Ring, double? Corner, double T) Seat(int k) { var ring = RingOf(Sb.Pos[k], Sb.DiaOf(k)); double t = Geo.PerimeterParam(ring, Sb.Pos[k]), tot = Geo.Perimeter(ring); var cs = CornersOf(ring); return (ring, cs.Count == 0 ? null : cs.OrderBy(x => Fwd(x, t, tot)).First(), t); }
    /// <summary>Vendos shufrën e zgjedhur në largësinë e shkruar nga qoshja.</summary>
    public bool SetFromCorner(double mm)
    {
        if (FromCorner is null) return false; int k = _sel.Min; var (ring, c, _) = Seat(k); double tot = Geo.Perimeter(ring); var cs = CornersOf(ring); double side = cs.Select(x => Fwd(c!.Value, x, tot)).Where(d => d > 1).DefaultIfEmpty(tot).Min(); if (mm < 20 || mm > side - 20) return Say($"Faqja ka {Num.Cm(side)} cm mes shufrave të qosheve."); var keep = _tol; _tol = 0; try { return MoveTo(k, Along(ring, c!.Value + mm)); } finally { _tol = keep; }
    }

    // ------------------------------------------------------------------ prerja

    /// <summary>Klikim te prerja (pika në njësitë e pamjes).</summary>
    public bool ClickSection(P2 u, SecMap m, Sheet view, double tol, bool shift = false)
    {
        Reach = tol / m.K; var q = m.From(u); Message = "";
        if (_tool == ColTool.Select || Locked.Length > 0)
        {
            var hit = BeamBench.HitAt(view, u, tol); if (hit.Kind == "propozim") return Accept(); Zone = null;
            if (hit.Kind == "pika") { int k = hit.Index; Loop = null; if (!shift) { bool only = _sel.Count == 1 && _sel.Contains(k); _sel.Clear(); if (!only) _sel.Add(k); } else if (!_sel.Remove(k)) _sel.Add(k); Touch(); return true; }
            _sel.Clear(); Loop = hit.Kind == "stafa" ? hit.Index : null; Touch(); return hit.Kind is "stafa";
        }
        if (_tool == ColTool.Zone) return Say("Zona e stafave ndahet te lartësia, majtas prerjes."); if (_tool == ColTool.Bar) { if (Section.Nearest(Lines(_dia), q) is var on && (on - q).Len > Math.Max(120, 3 * _tol)) return Say("Kliko mbi vijën e stafës: shufra rri gjithmonë pas saj."); return AddBar(q); }
        int b = Near(q, Math.Max(_tol, 30)); if (b < 0) return Say("Kliko mbi një shufër.");
        if (_tool == ColTool.Poly && _picks.Count >= 3 && b == _picks[0]) return Enter(); if (_picks.Contains(b)) { _picks.Remove(b); Touch(); return true; } _picks.Add(b);
        if (_picks.Count == 2 && _tool == ColTool.Tie) { var p = _picks.ToList(); _picks.Clear(); return AddTie('C', p); }
        if (_picks.Count == 2 && _tool == ColTool.Loop) { var p = Box4(_picks[0], _picks[1]); _picks.Clear(); return p is null ? Say("Te një qoshe e kësaj stafe nuk ka shufër: shto shufrën ose përdor \"Me kënde\".") : AddTie('M', p); }
        Touch(); return true;
    }
    public void MoveSection(P2 u, SecMap m)
    {
        var q = m.From(u); if (_drag is { Kind: "shufra", I: var k }) { _at = Snap(q, Sb.DiaOf(k), k); Touch(); return; }
        if (_tool == ColTool.Bar) { _at = (Section.Nearest(Lines(_dia), q) - q).Len < Math.Max(120, 3 * _tol) ? Snap(q, _dia, null) : null; Touch(); return; }
        int was = _over; _over = _tool is ColTool.Zone ? -1 : Near(q, Math.Max(_tol, 30)); _at = _picks.Count > 0 ? q : null; if (was != _over || _picks.Count > 0) Touch();
    }
    public void Leave() { if (_drag is not null || _at is null && _over < 0) return; _at = null; _over = -1; Touch(); }
    /// <summary>Enter: mbyll stafën me kënde.</summary>
    public bool Enter()
    {
        if (_tool != ColTool.Poly || _picks.Count == 0) return false; if (_picks.Count < 3) return Say("Stafa me kënde do të paktën tri shufra."); var p = _picks.ToList(); _picks.Clear();
        if (Crossed(p.Select(k => Sb.Pos[k]).ToList())) return Say("Krahët e stafës kryqëzohen: kliko shufrat me radhë, rrotull."); return AddTie('M', p);
    }
    static bool Crossed(List<P2> p)
    {
        int n = p.Count; for (int i = 0; i < n; i++) for (int j = i + 2; j < n; j++) { if (i == 0 && j == n - 1) continue; var a = p[i]; var b = p[(i + 1) % n]; var c = p[j]; var d = p[(j + 1) % n]; if ((b - a).Cross(c - a) * (b - a).Cross(d - a) < 0 && (d - c).Cross(a - c) * (d - c).Cross(b - c) < 0) return true; } return false;
    }
    /// <summary>Esc: lë klikimet e nisura, pastaj mjetin, pastaj zgjedhjen; false kur nuk mbeti gjë për të lënë.</summary>
    public bool Escape()
    {
        if (Drawing) { Cancel(); Touch(); return true; } if (_tool != ColTool.Select) { Tool = ColTool.Select; return true; } if (_sel.Count > 0 || Loop is not null || Zone is not null) { Clear(); return true; } return false;
    }
    /// <summary>Romb rreth shufrave në mes të faqeve.</summary>
    public bool AddRhomb() { if (Locked.Length > 0) return Say(Locked); Cancel(); return Diamond() is { } d ? AddTie('M', d) : Say("Në mes të faqeve nuk ka shufra: shto nga një shufër në çdo faqe."); }

    /// <summary>Fshin shufrat ose stafën e zgjedhur (dhe pasqyrat e tyre).</summary>
    public bool DeletePicked()
    {
        if (Locked.Length > 0) return Say(Locked); Message = "";
        if (_sel.Count > 0)
        {
            var gone = _sel.Concat(_sel.SelectMany(Twins)).Where(k => !IsCorner(k)).ToHashSet(); if (gone.Count == 0) return Say("Shufra e qoshes mbetet: stafa e jashtme kthehet rreth saj (EC2 9.5.2(4))."); var left = Enumerable.Range(0, Sb.Count).Where(k => !gone.Contains(k)).ToList();
            var dots = Dots(); if (left.Count < 4) return Say("Kolona ka të paktën 4 shufra."); var map = left.Select((k, i) => (k, i)).ToDictionary(x => x.k, x => x.i); _sel.Clear(); string s = gone.Count == 1 ? "U fshi shufra." : $"U fshinë {gone.Count} shufra (simetrike)."; bool ok = PutBars(left.Select(k => dots[k]).ToList(), k => map.GetValueOrDefault(k, -1)); Message = Message.Length > 0 ? s + " " + Message : s; Touch(); return ok;
        }
        if (Loop is not { } h || h >= Sb.Hoops.Count) return Say("Zgjidh më parë një shufër ose një stafë."); var hp = Sb.Hoops[h]; if (ColumnHand.IsOuter(hp)) return Say("Stafa e jashtme mbetet gjithmonë."); var at = ColumnHand.Held(Sb, hp, Dst); if (at.Count == 0) return false;
        var dot = Dots(); HandTie T(IEnumerable<int> b) => new(hp.Open ? 'C' : 'M', b.Select(k => dot[k].F).ToList()); var all = Ties(); int n = all.RemoveAll(x => SameTie(x, T(at)));
        if (Twice) for (int f = 0; f < 3; f++) { var m = at.Select(k => Near(Fold(f, Sb.Pos[k]), 8)).ToList(); if (m.All(k => k >= 0)) n += all.RemoveAll(x => SameTie(x, T(m))); }
        Loop = null; bool done = PutTies(all); Message = n > 1 ? $"U fshinë {n} stafa (simetrike)." : "U fshi stafa."; Touch(); return done;
    }

    // ------------------------------------------------------------------ lartësia dhe tërheqja

    public bool ClickElevation(P2 u, ColMap m, Sheet view, double tol)
    {
        Message = ""; if (_tool == ColTool.Zone && Locked.Length == 0) { double z = m.Z(u.Y); if (z < St.Z0 || z > St.Z1) return Say("Kliko brenda lartësisë së katit."); return SetBorder(z < (St.Z0 + Soffit) / 2, z); }
        var hit = BeamBench.HitAt(view, u, tol); _sel.Clear(); Loop = null; Zone = null;
        if (hit.Kind == "shufra") foreach (int k in Enumerable.Range(0, Sb.Count).Where(k => Math.Abs(Side(Sb.Pos[k]) - Side(Sb.Pos[Math.Min(hit.Index, Sb.Count - 1)])) < 4)) _sel.Add(k); else if (hit.Kind == "zona") Zone = hit.Index; Touch(); return hit.Kind is "shufra" or "zona";
    }
    double Side(P2 p) => AlongV ? p.Y : p.X;
    public void MoveElevation(P2 u, ColMap m) { if (_drag is { Kind: not "shufra" } || _tool == ColTool.Zone) { _z = Math.Clamp(Math.Round((m.Z(u.Y) - St.Z0) / 50) * 50 + St.Z0, St.Z0, St.Z1); _at = u; Touch(); } }

    /// <summary>Kapjet e pamjes në lartësi: kufijtë e zonës së rrallë dhe fundi i mbivendosjes.</summary>
    public List<(string Kind, P2 At)> Grips(ColMap m)
    {
        var res = new List<(string, P2)>(); if (_tool != ColTool.Select || Locked.Length > 0) return res; double x = m.X(Side(Sec.Bounds.Center)); if (Middle is { } q) { res.Add(("poshte", new P2(x + Off(m, q.Bot), m.Y(q.Bot)))); res.Add(("lart", new P2(x + Off(m, q.Top), m.Y(q.Top)))); }
        if (D is { HasLap: true, LapLen: > 0 } d) res.Add(("mbivendosja", new P2(m.X(SideMin) + Leftmost(m) - LapDx, m.Y(St.Z0 + d.LapLen)))); return res;
    }
    double SideMin => AlongV ? Sec.Bounds.MinY : Sec.Bounds.MinX;
    double SideMax => AlongV ? Sec.Bounds.MaxY : Sec.Bounds.MaxX;
    /// <summary>Kuotat që duken te pamja: kati me pak nga kati poshtë (ose themeli) dhe sipër.</summary>
    (double Bot, double Top) Range => (St.Z0 - (I == 0 ? Math.Clamp(S.FoundTop - S.FoundBot + 150, 450, 1000) : Math.Clamp(S.Storeys[I - 1].SlabDepth + 250, 400, 1000)), St.Z1 + (I == S.Storeys.Count - 1 ? 200 : 450));
    /// <summary>Kolona e pjerrët: zhvendosja e boshtit te z, nga mesi i katit (mm).</summary>
    double Lean(double z) { var d = S.DriftLocal(z) - S.DriftLocal((St.Z0 + St.Z1) / 2); return AlongV ? d.Y : d.X; }
    double Off(ColMap m, double z) => Lean(z) * m.K;
    double Leftmost(ColMap m) => Math.Min(Off(m, Range.Bot), Off(m, Range.Top));
    public string? GripAt(P2 u, ColMap m, double tol) => Grips(m).Where(g => (g.At - u).Len <= tol).OrderBy(g => (g.At - u).Len).Select(g => g.Kind).FirstOrDefault();
    /// <summary>Nis tërheqjen e një kufiri ("poshte", "lart", "mbivendosja").</summary>
    public bool StartDrag(string kind, P2 u, ColMap m) { if (Locked.Length > 0) return false; _drag = (kind, 0); MoveElevation(u, m); return true; }
    /// <summary>Nis tërheqjen e shufrës nën miun; false kur aty nuk ka shufër që lëviz.</summary>
    public bool StartBar(P2 u, SecMap m, double tol)
    {
        if (_tool != ColTool.Select || Locked.Length > 0) return false; Reach = tol / m.K; int k = Near(m.From(u), Math.Max(_tol, Sb.MaxDia / 2.0)); if (k < 0 || IsCorner(k)) return false; _drag = ("shufra", k); _at = null; return true;
    }
    /// <summary>Lëshimi i miut: ndryshimi bëhet; pa lëvizje mbetet zgjedhja.</summary>
    public bool EndDrag()
    {
        if (_drag is not { } g) return false; bool moved = _at is not null; var at = _at; double z = _z; _drag = null; _at = null; _over = -1; if (!moved) { Touch(); return false; } Message = "";
        if (g.Kind == "shufra") { _sel.Clear(); _sel.Add(g.I); return MoveTo(g.I, at!.Value); } return g.Kind == "mbivendosja" ? SetLap(z - St.Z0) : SetBorder(g.Kind == "poshte", z);
    }
}
