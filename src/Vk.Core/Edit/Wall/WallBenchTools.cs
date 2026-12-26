using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Sheet = Vk.Core.Drawing.Drawing;

namespace Vk.Core.Edit;

public sealed partial class WallBench
{
    // ================================================================== mjeti dhe vlerat e vizatimit

    WallTool _tool = WallTool.Select; int _dia = 12, _count = 1, _face; double _step = 150;
    readonly List<(double U, double Z)> _pts = new(); (double U, double Z)? _at; string _snap = ""; int _first = -1, _over = -1; double? _uAt; int _faceAt;
    /// <summary>Çfarë po tërhiqet: "rresht" (numri), "lc", "poshte"/"lart" (zona e stafave), "kulm" (numri) ose "shufra" (e gjithë shufra).</summary>
    (string Kind, int I)? _drag; (double U, double Z) _from; List<(double U, double Z)>? _shape; double _value; bool _moved;

    public WallTool Tool { get => _tool; set { if (Locked.Length > 0 && value != WallTool.Select) { Say(Locked); return; } Cancel(); _tool = value; Message = ""; if (value != WallTool.Select) Unpick(); Changed?.Invoke(); } }
    public int Dia { get => _dia; set { _dia = value; Changed?.Invoke(); } }
    /// <summary>Copat e barabarta të shufrës së re dhe hapi mes tyre (mm).</summary>
    public int Count { get => _count; set { _count = Math.Clamp(value, 1, 60); Changed?.Invoke(); } }
    public double Step { get => _step; set { _step = Math.Clamp(value, 30, 1000); Changed?.Invoke(); } }
    /// <summary>Faqja e shufrës së re: 0 në të dyja.</summary>
    public int Face { get => _face; set { _face = Math.Sign(value); Changed?.Invoke(); } }

    /// <summary>Largësia e rreshtit të zgjedhur nga faqja ku nis koloncina (mm); null = asnjë rresht i lëvizshëm.</summary>
    public double? RowAt => Row >= 0 && Zone is { } z && Locked.Length == 0 && !Fixed(Row) ? Math.Abs(Rows()[Row] - z.End.Face) : null;
    public bool SetRowAt(double mm) { if (RowAt is null) return Say("Zgjidh një rresht që lëviz."); double f = Zone!.End.Face; return MoveRow(Row, f + Math.Sign(Rows()[Row] - f) * mm); }
    /// <summary>Shufra e zgjedhur zhvendoset (shigjetat e tastierës).</summary>
    public bool Shift(double du, double dz) => Selected is { } b && Reshape(Line(b).Select(x => (x.U + du, x.Z + dz)).ToList());

    /// <summary>Lë vizatimin ose tërheqjen e nisur; mjeti mbetet.</summary>
    public void Cancel() { _pts.Clear(); _at = null; _snap = ""; _first = _over = -1; _uAt = null; _drag = null; _shape = null; _moved = false; }
    public bool Drawing => _pts.Count > 0 || _first >= 0 || _drag is not null;
    public bool Dragging => _drag is not null;
    static bool Lines(WallTool t) => t is WallTool.Vert or WallTool.Hor or WallTool.Poly;
    /// <summary>Mjeti përdor Ø, copat dhe faqen e rreshtit të komandës.</summary>
    public static bool Draws(WallTool t) => Lines(t) || t == WallTool.Diag;
    /// <summary>Mjeti punon te koloncina e zmadhuar.</summary>
    public static bool OnZone(WallTool t) => t is WallTool.Loop or WallTool.Tie;

    /// <summary>Çfarë pritet nga përdoruesi (rreshti poshtë pamjes).</summary>
    public string Prompt => Locked.Length > 0 ? Locked : _tool switch
    {
        WallTool.Vert => _pts.Count == 0 ? $"Vertikale {New}: te pamja kliko fillimin; te koloncina e zmadhuar shton një rresht" : $"Kliko fundin ose shkruaj gjatësinë{Snapped}",
        WallTool.Hor => _pts.Count == 0 ? $"Horizontale {New}: kliko fillimin te pamja{Snapped}" : $"Kliko fundin ose shkruaj gjatësinë{Snapped}",
        WallTool.Poly => _pts.Count < 2 ? $"Polilinjë {New}: kliko kulmet me radhë{Snapped}" : $"{_pts.Count} kulme · Enter e mbaron{Snapped}",
        WallTool.Diag => $"Diagonale {New}: kliko pranë qoshes së një hapjeje",
        WallTool.Opening => "Rreth hapjes: kliko hapjen; çdo klik shton një shufër në çdo anë (te dera: një shufër te arkitra)",
        WallTool.Bound => "Koloncinë: kliko te pamja ose te prerja vendin e saj, në trup ose te skaji i lirë",
        WallTool.Loop => _first < 0 ? "Stafë e mbyllur: te koloncina e zmadhuar kliko rreshtin e parë" : "Kliko rreshtin ku mbaron stafa",
        WallTool.Tie => "Stafë C: te koloncina e zmadhuar kliko rreshtin që do mbajë",
        WallTool.Zone => "Zona e stafave: kliko te pamja ku mbaron pjesa e dendur (gjysma e poshtme ose e sipërme)",
        _ => Selected is { } b ? $"{BarText(b)}, {FaceName(b.Face)}: tërhiqe, ndryshoje djathtas ose Delete" : Row >= 0 ? Fixed(Row) ? "Rreshti i skajit mbetet: stafa e jashtme kthehet rreth tij" : "Tërhiqe rreshtin, shkruaj largësinë nga skaji ose Delete" : Link >= 0 ? "Delete e fshin stafën" : Hole >= 0 ? $"{(Holes[Hole].Door ? "Dera" : "Dritarja")} {Holes[Hole].Size}: {Holes[Hole].Text}"
            : Comb >= 0 ? "Shkruaj hapin e zonës te rreshti poshtë; kufijtë blu tërhiqen" : Mesh == 'v' ? "Vertikalet e trupit: ndrysho Ø dhe hapin poshtë ose djathtas" : Mesh == 'h' ? "Horizontalet: ndrysho Ø dhe hapin poshtë ose djathtas" : "Kliko rrjetën, një koloncinë, një hapje ose një shufër; djathtas shihen vlerat e saj",
    };
    string New => $"{(_count * (_face == 0 ? 2 : 1) > 1 ? _count * (_face == 0 ? 2 : 1) : "")}Ø{_dia}";
    string Snapped => _snap.Length > 0 ? " · " + _snap : "";

    // ------------------------------------------------------------------ kapja te pamja

    /// <summary>Pika e kapur: skajet e murit, hapjet, koloncinat, dyshemeja dhe soleta; përndryshe 5 cm të plota. <paramref name="free"/> = 1 cm.</summary>
    (double U, double Z) Snap(double u, double z, double tol, bool free)
    {
        double c = Pl.CoverIn + _dia / 2.0, bu = tol, bz = tol; string su = "", sz = ""; double ru = u, rz = z; void U(double x, string t) { double d = Math.Abs(x - u); if (d < bu) { bu = d; ru = x; su = t; } } void Z(double x, string t) { double d = Math.Abs(x - z); if (d < bz) { bz = d; rz = x; sz = t; } }
        U(L.Ue0 + c, "skaji i murit"); U(L.Ue1 - c, "skaji i murit"); foreach (var h in Holes) { U(h.O.U0 - 40, "buza e hapjes"); U(h.O.U1 + 40, "buza e hapjes"); Z(h.O.Z0 - 40, "nën hapje"); Z(h.O.Z1 + 40, "mbi hapje"); } foreach (var o in L.Zones) foreach (double x in new[] { o.Min, o.Max }) U(x, "buza e koloncinës");
        Z(St.Z0, "dyshemeja"); Z(St.Z1, "kuota e katit"); if (St.SlabDepth > 0) Z(St.Z1 - St.SlabDepth, "poshtë soletës"); if (_i < Pl.Levels.Count - 1) Z(St.Z1 + _r.WallLap(_dia), "mbivendosja te kati sipër"); if (_pts.Count > 0) { U(_pts[0].U, "në vijë me fillimin"); Z(_pts[0].Z, "në vijë me fillimin"); }
        double s = free ? 10 : 50; if (su.Length == 0) ru = St.U0 + Num.Round(u - St.U0, s); if (sz.Length == 0) rz = St.Z0 + Num.Round(z - St.Z0, s); ru = Math.Clamp(ru, L.Ue0 + c, L.Ue1 - c); rz = Math.Clamp(rz, St.Z0 - 1000, St.Z1 + 1000);
        // pas pikës së parë vertikalja mban u-në e saj, horizontalja z-në
        if (_pts.Count > 0 && _tool == WallTool.Vert) { ru = _pts[^1].U; su = ""; } else if (_pts.Count > 0 && _tool == WallTool.Hor) { rz = _pts[^1].Z; sz = ""; } else if (_pts.Count > 0 && _tool == WallTool.Poly && !free) { if (Math.Abs(ru - _pts[^1].U) < 60) ru = _pts[^1].U; if (Math.Abs(rz - _pts[^1].Z) < 60) rz = _pts[^1].Z; }
        _snap = string.Join(", ", new[] { su, sz }.Where(t => t.Length > 0).Distinct()); return (ru, rz);
    }

    // ------------------------------------------------------------------ klikimet te pamja në lartësi

    public bool ClickElevation(P2 q, WallMap m, Sheet view, double tol, bool shift = false)
    {
        Message = ""; double u = m.U(q.X), z = m.Z(q.Y), t = tol / m.K; if (_tool == WallTool.Select || Locked.Length > 0) return PickHit(BeamBench.HitAt(view, q, tol, Bar));
        switch (_tool)
        {
            case WallTool.Opening:
            {
                int i = Holes.ToList().FindIndex(h => u > h.O.U0 - 60 && u < h.O.U1 + 60 && z > h.O.Z0 - 60 && z < h.O.Z1 + 60); if (i < 0) return Say("Kliko brenda një dere ose dritareje."); Unpick(); Hole = i; var h = Holes[i];
                return h.Door ? !h.Lintel ? Say("Mbi këtë derë nuk ka vend për arkitër.") : SetLintel(bars: h.Bars + 1) : SetHole(n: h.N + 1);
            }
            case WallTool.Bound: return AddBound(u);
            case WallTool.Zone: { if (z < St.Z0 || z > St.Z1) return Say("Kliko brenda lartësisë së katit."); bool low = z < St.Z0 + Free / 2; return SetLength(low, low ? z - St.Z0 : St.Z0 + Free - z); }
            case WallTool.Diag: return CornerBar(u, z, Math.Max(400, t)) is { } d ? AddBar(d, _dia, _count, _step, _face) : Say("Kliko pranë një qosheje të hapjes.");
            case WallTool.Loop or WallTool.Tie: return Say("Kjo stafë vizatohet te koloncina e zmadhuar: kliko rreshtat e saj.");
        }
        if (_pts.Count == 0 && (u < L.Ue0 - 100 || u > L.Ue1 + 100 || z < St.Z0 - 900 || z > St.Z1 + 1000)) return Say("Kliko brenda murit."); return AddPoint(Snap(u, z, t, shift));
    }
    bool PickHit(BeamBench.BenchHit h)
    {
        switch (h.Kind)
        {
            case "shufra": Pick("shufra", id: h.Id); return true;
            case "koloncina" or "rresht" or "stafa" or "hapja" or "zona" or "rrjeta": Pick(h.Kind, h.Index); return true;
            case "kati": GoTo(h.Index); return true;
            case "propozim": return Accept();
            default: if (!Picked) return false; Unpick(); Changed?.Invoke(); return true;
        }
    }
    bool AddPoint((double U, double Z) p)
    {
        if (_pts.Count > 0 && Dist(_pts[^1], p) < 50) return Say("Pikat janë shumë afër."); _pts.Add(p); if (_tool == WallTool.Poly || _pts.Count < 2) { Message = ""; Changed?.Invoke(); return true; } return Finish();
    }
    static double Dist((double U, double Z) a, (double U, double Z) b) => Math.Sqrt((a.U - b.U) * (a.U - b.U) + (a.Z - b.Z) * (a.Z - b.Z));
    bool Finish()
    {
        var q = _pts.ToList(); Cancel(); if (_tool == WallTool.Vert && q[0].Z > q[1].Z || _tool == WallTool.Hor && q[0].U > q[1].U) q.Reverse(); return AddBar(q, _dia, _count, _step, _face);
    }
    /// <summary>Gjatësia e shkruar (mm): pika tjetër në drejtimin e miut; te rreshti i zgjedhur largësia nga skaji.</summary>
    public bool TypeLength(double len)
    {
        if (len <= 0 || _pts.Count == 0 || !Lines(_tool)) return false; var a = _pts[^1]; double du = 0, dz = 0; if (_tool == WallTool.Vert) dz = _at is { } v && v.Z < a.Z ? -1 : 1; else if (_tool == WallTool.Hor) du = _at is { } h && h.U < a.U ? -1 : 1; else if (_at is { } p && Dist(a, p) is > 1 and var l) (du, dz) = ((p.U - a.U) / l, (p.Z - a.Z) / l); else du = 1;
        return AddPoint((a.U + du * len, a.Z + dz * len));
    }
    /// <summary>Gjatësia deri te miu (mm), për fushën poshtë; null kur nuk vizatohet.</summary>
    public double? Reaching => _pts.Count > 0 && _at is { } p ? Dist(_pts[^1], p) : null;

    /// <summary>Shufra 45° te qoshja më e afërt e një hapjeje: 2·lbd, të paktën 1 m, 12 cm jashtë qoshes, brenda murit.</summary>
    List<(double U, double Z)>? CornerBar(double u, double z, double reach)
    {
        (double D, double U, double Z, int Su, int Sz)? best = null; foreach (var h in Holes) foreach (var (cu, cz, su, sz) in new[] { (h.O.U0, h.O.Z0, -1, -1), (h.O.U1, h.O.Z0, 1, -1), (h.O.U0, h.O.Z1, -1, 1), (h.O.U1, h.O.Z1, 1, 1) })
        {
            if (sz < 0 && cz - St.Z0 < 200 || sz > 0 && St.Z1 - cz < 200) continue; double d = Dist((cu, cz), (u, z)); if (d < reach && (best is null || d < best.Value.D)) best = (d, cu, cz, su, sz);
        }
        if (best is not { } b) return null; double ld = Num.Up(Math.Max(1000, 2 * _r.Anchorage(_dia)), _r.LengthStep), hu = ld / 2 / Math.Sqrt(2), mu = b.U + b.Su * 85, mz = b.Z + b.Sz * 85, e = Pl.CoverIn + _dia; double lo = L.Ue0 + e, hi = L.Ue1 - e;
        double ta = hu, tb = hu; ta = Math.Min(ta, b.Su > 0 ? mu - lo : hi - mu); tb = Math.Min(tb, b.Su > 0 ? hi - mu : mu - lo); ta = Math.Min(ta, b.Sz > 0 ? St.Z1 - 40 - mz : mz - St.Z0 + 400); tb = Math.Min(tb, b.Sz > 0 ? mz - St.Z0 + 400 : St.Z1 - 40 - mz); if (ta < 100 || tb < 100) return null;
        return new() { (mu - b.Su * ta, mz + b.Sz * ta), (mu + b.Su * tb, mz - b.Sz * tb) };
    }

    // ------------------------------------------------------------------ klikimet te prerja në plan dhe te koloncina e zmadhuar

    /// <summary>Prerja e gjithë murit: "Vertikale" vë një shufër në gjithë katin te faqja e klikuar, "Koloncinë" një koloncinë.</summary>
    public bool ClickPlan(P2 q, WallMap m, Sheet view, double tol)
    {
        Message = ""; double u = m.U(q.X); if (_tool == WallTool.Select || Locked.Length > 0) return PickHit(BeamBench.HitAt(view, q, tol));
        if (_tool == WallTool.Bound) return AddBound(u); if (_tool == WallTool.Opening) return ClickElevation(new P2(q.X, m.Y((St.Z0 + St.Z1) / 2)), m, view, tol); if (_tool != WallTool.Vert) return Say(OnZone(_tool) ? "Kliko te koloncina e zmadhuar." : "Ky mjet punon te pamja sipër.");
        if (!L.Solid(u)) return Say("Këtu është hapje."); int f = q.Y < m.PlanY ? -1 : 1; double e = Pl.CoverIn + _dia / 2.0, x = Math.Clamp(St.U0 + Num.Round(u - St.U0, 50), L.Ue0 + e, L.Ue1 - e); return FullBar(x, f);
    }
    /// <summary>Vertikale shtesë në gjithë katin: nga dyshemeja deri te mbivendosja me katin sipër.</summary>
    bool FullBar(double u, int face) => AddBar(new[] { (u, St.Z0), (u, _i == Pl.Levels.Count - 1 ? St.Z1 - Pl.CoverTop : St.Z1 + Math.Min(1000, _r.WallLap(_dia))) }, _dia, _count, _step, face);

    int RowNear(double u, double tol) { var r = Rows(); if (r.Count == 0) return -1; int k = Enumerable.Range(0, r.Count).OrderBy(i => Math.Abs(r[i] - u)).First(); return Math.Abs(r[k] - u) <= tol ? k : -1; }
    /// <summary>u e rreshtit të ri ose të tërhequr: mesi mes dy rreshtave fqinjë, përndryshe 1 cm të plotë nga skaji.</summary>
    double RowSnap(double u, int but, double tol)
    {
        _snap = ""; var r = Rows(); if (but >= 0) r.RemoveAt(but); for (int i = 1; i < r.Count; i++) if (u > r[i - 1] && u < r[i] && Math.Abs((r[i - 1] + r[i]) / 2 - u) < Math.Min(tol, 25)) { _snap = "mesi mes dy rreshtave"; return (r[i - 1] + r[i]) / 2; } double f = Zone!.End.Face; return f + Num.Round(u - f, 10);
    }
    public bool ClickZone(P2 q, SecMap m, Sheet view, double tol)
    {
        Message = ""; if (Zone is null) return false; var p = m.From(q); double t = Math.Max(tol / m.K, 25); if (_tool == WallTool.Select || Locked.Length > 0) return PickHit(BeamBench.HitAt(view, q, tol));
        switch (_tool)
        {
            case WallTool.Vert: { var r = Rows(); double reach = Math.Max(400, 2 * (r.Count > 1 ? r[^1] - r[0] : 200)); return p.X < r[0] - reach || p.X > r[^1] + reach ? Say("Kliko pranë koloncinës.") : AddRow(RowSnap(p.X, -1, t)); }
            case WallTool.Tie: { int k = RowNear(p.X, Math.Max(t, 60)); return k < 0 ? Say("Kliko mbi një rresht.") : AddLink(k, k); }
            case WallTool.Loop:
            {
                int k = RowNear(p.X, Math.Max(t, 60)); if (k < 0) return Say("Kliko mbi një rresht."); if (_first < 0) { _first = k; Changed?.Invoke(); return true; } if (k == _first) { _first = -1; Changed?.Invoke(); return true; } int a = _first; _first = -1; return AddLink(a, k);
            }
            case WallTool.Bound: return Say("Koloncina e re vihet te pamja ose te prerja e murit."); default: return Say("Ky mjet punon te pamja sipër.");
        }
    }

    // ------------------------------------------------------------------ miu

    public void MoveElevation(P2 q, WallMap m, double tol, bool free = false)
    {
        double u = m.U(q.X), z = m.Z(q.Y), t = tol / m.K; if (_drag is not null) { DragTo(u, z, t, free); return; } _uAt = null; if (_tool == WallTool.Select) { if (_at is not null) { _at = null; Changed?.Invoke(); } return; }
        if (Lines(_tool)) _at = Snap(u, z, t, free); else { _snap = ""; _at = (u, z); } Changed?.Invoke();
    }
    public void MovePlan(P2 q, WallMap m) { if (_drag is { Kind: "lc" }) { DragTo(m.U(q.X), 0, 0, false); return; } if (_tool is not (WallTool.Vert or WallTool.Bound)) return; _at = null; _uAt = m.U(q.X); _faceAt = q.Y < m.PlanY ? -1 : 1; Changed?.Invoke(); }
    public void MoveZone(P2 q, SecMap m, double tol)
    {
        if (Zone is null) return; double u = m.From(q).X, t = Math.Max(tol / m.K, 25); if (_drag is not null) { DragTo(u, 0, t, false); return; } _at = null; int was = _over; double? wu = _uAt; _over = OnZone(_tool) ? RowNear(u, Math.Max(t, 60)) : -1; _uAt = _tool == WallTool.Vert ? RowSnap(u, -1, t) : null; if (was != _over || wu != _uAt) Changed?.Invoke();
    }
    public void Leave() { if (_drag is not null || _at is null && _over < 0 && _uAt is null) return; _at = null; _over = -1; _uAt = null; _snap = ""; Changed?.Invoke(); }

    // ------------------------------------------------------------------ tërheqja

    /// <summary>Kapjet te pamja: kufijtë e zonës së stafave, fundi i koloncinës dhe kulmet e shufrës së zgjedhur.</summary>
    public List<(string Kind, int I, P2 At)> Grips(WallMap m)
    {
        var res = new List<(string, int, P2)>(); if (_tool != WallTool.Select || Locked.Length > 0) return res; if (Selected is { } b) { var q = Line(b); for (int i = 0; i < q.Count; i++) res.Add(("kulm", i, m.At(q[i].U, q[i].Z))); return res; }
        if (Comb >= 0 && Zone is not null) { var s = Steps; double x = m.Right; if (s.Bot > 0 && s.Bot < Free - 60) res.Add(("poshte", 0, new P2(x, m.Y(St.Z0 + s.Bot)))); if (s.Top > 0) res.Add(("lart", 0, new P2(x, m.Y(St.Z0 + Free - s.Top)))); }
        return res;
    }
    public (string Kind, int I)? GripAt(P2 q, WallMap m, double tol) { var g = Grips(m).Where(g => g.Kind is "poshte" or "lart" ? Math.Abs(g.At.Y - q.Y) <= tol && Math.Abs(g.At.X - q.X) <= 3 * tol : (g.At - q).Len <= tol).OrderBy(g => (g.At - q).Len).Select(g => ((string, int)?)(g.Kind, g.I)).FirstOrDefault(); return g; }
    /// <summary>Nis tërheqjen e një kapjeje ose të shufrës së zgjedhur nën miun.</summary>
    public bool StartDrag(P2 q, WallMap m, Sheet view, double tol)
    {
        if (_tool != WallTool.Select || Locked.Length > 0) return false; var g = GripAt(q, m, tol); if (g is null && Bar is { } id && BeamBench.HitAt(view, q, tol, Bar) is { Kind: "shufra" } h && h.Id == id) g = ("shufra", 0); if (g is null) return false;
        _drag = g; _from = (m.U(q.X), m.Z(q.Y)); _moved = false; _shape = Selected is { } b ? Line(b) : null; var s = Steps; _value = g.Value.Kind == "poshte" ? s.Bot : s.Top; return true;
    }
    /// <summary>Nis tërheqjen e fundit të koloncinës te prerja e murit.</summary>
    public (int Zone, P2 At)? LengthGrip(WallMap m) { if (_tool != WallTool.Select || Locked.Length > 0 || Zone is not { } z || z.Bars.Count < 2 || Selected is not null) return null; int d = WallDetailer.In(z); return (Z, new P2(m.X(d < 0 ? z.Min : z.Max), m.PlanY)); }
    public bool StartLength(P2 q, WallMap m, double tol) { if (LengthGrip(m) is not { } g || (g.At - q).Len > tol) return false; _drag = ("lc", 0); _moved = false; _value = Zone!.Lc; _from = (m.U(q.X), 0); return true; }
    public bool StartRow(P2 q, SecMap m, double tol) { if (_tool != WallTool.Select || Locked.Length > 0 || Zone is null) return false; int k = RowNear(m.From(q).X, Math.Max(tol / m.K, DiaE / 2.0)); if (k < 0 || Fixed(k) || Math.Abs(m.From(q).Y) > St.T) return false; _drag = ("rresht", k); _moved = false; _value = Rows()[k]; _from = (m.From(q).X, 0); return true; }
    void DragTo(double u, double z, double tol, bool free)
    {
        if (_drag is not { } g) return; if (!_moved && Math.Abs(u - _from.U) + Math.Abs(z - _from.Z) < Math.Max(5, tol / 3)) return; _moved = true; double r = free ? 10 : 50;
        switch (g.Kind)
        {
            case "rresht": _value = RowSnap(u, g.I, tol); break; case "lc": { double f = Zone!.End.Face; int d = WallDetailer.In(Zone); double len = d < 0 ? f - u : d > 0 ? u - f : 2 * Math.Abs(u - f); _value = Math.Clamp(Num.Round(len, 10), 150, L.PierOf(Zone)); break; }
            case "poshte": _value = Math.Clamp(Num.Round(z - St.Z0, 50), 100, Free - 50); break; case "lart": _value = Math.Clamp(Num.Round(St.Z0 + Free - z, 50), 100, Free - 50); break;
            case "kulm" when Selected is { } b: { var q = Line(b); var to = Snap(u, z, tol, free); if (!free && q.Count == 2) { if (WallDetailer.Line(St, b).Axis == 0 && Math.Abs(q[0].U - q[1].U) < 1) to.U = q[0].U; else if (Math.Abs(q[0].Z - q[1].Z) < 1) to.Z = q[0].Z; } q[g.I] = to; _shape = q; break; }
            case "shufra" when Selected is { } b: { double du = Num.Round(u - _from.U, r), dz = Num.Round(z - _from.Z, r); _shape = Line(b).Select(x => (x.U + du, x.Z + dz)).ToList(); break; }
        }
        Changed?.Invoke();
    }
    /// <summary>Lëshimi i miut: ndryshimi hyn si një hap i zbrapsjes; pa lëvizje mbetet zgjedhja.</summary>
    public bool EndDrag()
    {
        if (_drag is not { } g) return false; bool moved = _moved; double v = _value; var q = _shape; Cancel(); if (!moved) { if (g.Kind == "rresht") Pick("rresht", g.I); else Changed?.Invoke(); return false; } Message = "";
        return g.Kind switch { "rresht" => MoveRow(g.I, v), "lc" => SetZoneLength(v), "poshte" => SetLength(true, v), "lart" => SetLength(false, v), _ => q is not null && Reshape(q, g.Kind == "kulm" ? "Shufra u ndryshua" : "Shufra u zhvendos") };
    }

    // ------------------------------------------------------------------ tastet

    /// <summary>Enter: mbaron polilinjën.</summary>
    public bool Enter() => _tool == WallTool.Poly && _pts.Count >= 2 && Finish();
    /// <summary>Esc: lë vizatimin, pastaj mjetin, pastaj zgjedhjen; false kur nuk mbeti gjë për të lënë.</summary>
    public bool Escape()
    {
        if (Drawing) { Cancel(); Message = ""; Changed?.Invoke(); return true; } if (_tool != WallTool.Select) { Tool = WallTool.Select; return true; } if (Picked) { Unpick(); Message = ""; Changed?.Invoke(); return true; } return false;
    }
}
