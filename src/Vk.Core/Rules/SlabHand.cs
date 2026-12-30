using System.Text.Json.Serialization;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;

namespace Vk.Core.Rules;

/// <summary>
/// Rrjeta e një paneli me dorë: pika brenda panelit dhe Ø/hapi për secilën shtresë e drejtim ("Ø10/15"); bosh = si i vë programi.
/// X/Y = drejtimi më afër horizontales/vertikales së planit, si te fletët.
/// </summary>
public sealed class HandSlabPanel
{
    /// <summary>Pikë brenda panelit; null = gjithë soleta.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public P2? At { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string? BotX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string? BotY { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string? TopX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string? TopY { get; set; }
    /// <summary>Këndi i shufrave X të panelit (gradë nga horizontalja); null = sipas aksit që gjen programi.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Ang { get; set; }
    [JsonIgnore] public bool Empty => BotX is null && BotY is null && TopX is null && TopY is null && Ang is null;
    public string? Get(bool top, bool x) => top ? x ? TopX : TopY : x ? BotX : BotY;
    public void Set(bool top, bool x, string? v) { if (top) { if (x) TopX = v; else TopY = v; } else if (x) BotX = v; else BotY = v; }
    public HandSlabPanel Copy() => (HandSlabPanel)MemberwiseClone();
}

/// <summary>Shenja e një grupi shufrash të programit: gjendet përsëri pas çdo rillogaritjeje nga shtresa, roli, drejtimi dhe vendi.</summary>
public sealed class SlabMark
{
    public bool Top { get; set; }
    public string Role { get; set; } = SlabSet.Mesh;
    /// <summary>Drejtimi i shufrave (gradë, −90 … 90).</summary>
    public double Ang { get; set; }
    /// <summary>Qendra e grupit dhe gjatësia mesatare e shufrave (mm).</summary>
    public double X { get; set; }
    public double Y { get; set; }
    public double L { get; set; }
    public SlabMark Copy() => (SlabMark)MemberwiseClone();
}

/// <summary>
/// Grup shufrash të soletës siç e do inxhinieri: shufra e parë nis te (X, Y) dhe shkon sipas Ang; të tjerat përsëriten pingul me hapin S.
/// </summary>
public sealed class HandSlabSet
{
    public string Id { get; set; } = "";
    public bool Top { get; set; }
    public string Role { get; set; } = SlabSet.Extra;
    public int Dia { get; set; } = 12;
    public double S { get; set; } = 200;
    public double X { get; set; }
    public double Y { get; set; }
    /// <summary>Drejtimi (gradë, −90 … 90].</summary>
    public double Ang { get; set; }
    /// <summary>Gjatësia në plan pa këmbët (mm).</summary>
    public double L { get; set; }
    public int Count { get; set; } = 1;
    /// <summary>Këmbët te fillimi dhe te fundi (mm); poshtë kthehen lart, sipër kthehen poshtë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Leg0 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Leg1 { get; set; }
    /// <summary>Gjatësia e prerjes (mm) kur programi e ka rrumbullakosur ndryshe; 0 = nga gjatësia në plan.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Cut { get; set; }
    /// <summary>Kur shufrat ndryshojnë: për secilën [t, a, b] nga fillimi i së parës (pingul, nga, deri), dhe gjatësia e prerjes kur nuk del nga këto; bosh = të njëjta.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<double[]>? Rows { get; set; }
    /// <summary>
    /// Shufra e përkulur në plan (polilinjë): kulmet pas të parit, [përgjatë Ang, pingul me të] në mm nga fillimi i saj; null = e drejtë. Shufrat e
    /// tjera përsëriten pingul me Ang, i zgjedhur që brinjët të mbeten larg njëra-tjetrës.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<double[]>? Path { get; set; }
    /// <summary>Grupi i programit që zëvendësohet; null = grup i ri.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SlabMark? From { get; set; }

    [JsonIgnore] public P2 W => new P2(1, 0).Rot(Ang * Math.PI / 180);
    [JsonIgnore] public P2 At { get => new(X, Y); set { X = Math.Round(value.X, 1); Y = Math.Round(value.Y, 1); } }
    [JsonIgnore] public bool Bent => Path is { Count: > 1 };
    /// <summary>Largësia mes shufrave përgjatë shpërndarjes: te polilinja më e madhe se hapi, që brinja më e pjerrët ta ketë hapin S.</summary>
    [JsonIgnore] public double Pitch => Bent ? S / Slant(Path!.Prepend(new[] { 0.0, 0.0 }).Select(q => new P2(q[0], q[1])).ToList(), new P2(0, 1)) : S;
    /// <summary>Sa larg mbeten brinjët kur vija zhvendoset 1 drejt <paramref name="d"/>: më e vogla e tyre, të paktën 0.3.</summary>
    public static double Slant(IReadOnlyList<P2> p, P2 d) { double m = 1; for (int i = 1; i < p.Count; i++) if ((p[i] - p[i - 1]).Len > 1) m = Math.Min(m, Math.Abs(d.Cross((p[i] - p[i - 1]).Unit))); return Math.Max(0.3, m); }
    /// <summary>Kulmet e shufrës që nis <paramref name="t"/> mm nga e para.</summary>
    public List<P2> Verts(double t) { var o = At + W.Perp * t; var l = new List<P2> { o }; if (Path is { } q) l.AddRange(q.Select(x => o + W * x[0] + W.Perp * x[1])); else l.Add(o + W * L); return l; }
    /// <summary>Rreshtat (t, a, b) në kornizën e grupit; te polilinja b = gjatësia e shtrirë.</summary>
    public IEnumerable<(double T, double A, double B, double Cut)> Lines() => Rows is { Count: > 0 } r ? r.Select(q => (q[0], q[1], q[2], q.Length > 3 ? q[3] : 0)) : Enumerable.Range(0, Math.Max(1, Count)).Select(k => (k * Pitch, 0.0, L, Cut));
    [JsonIgnore] public int N => Rows is { Count: > 0 } r ? r.Count : Math.Max(1, Count);
    public HandSlabSet Copy() { var c = (HandSlabSet)MemberwiseClone(); c.Rows = Rows?.Select(q => q.ToArray()).ToList(); c.Path = Path?.Select(q => q.ToArray()).ToList(); c.From = From?.Copy(); return c; }
}

/// <summary>Armimi me dorë i një solete te dritarja "Armimi": rrjetat e paneleve, grupet e reja ose të ndryshuara dhe ato që u hoqën.</summary>
public sealed class HandSlab
{
    /// <summary>Id e elementit të soletës; te kati tip vlen për të gjitha soletat e njëjta.</summary>
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public List<HandSlabPanel> Panels { get; set; } = new();
    public List<HandSlabSet> Sets { get; set; } = new();
    public List<SlabMark> Gone { get; set; } = new();
    /// <summary>Vijat që ndajnë pllakën në zona me kënd të vetin; bosh = një kënd i vetëm për gjithë pllakën; null = si i vë programi.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<List<P2>>? Cuts { get; set; }
    /// <summary>Etiketat dhe kuotat e inxhinierit (<see cref="SlabNote"/>): nuk janë armim.</summary>
    [JsonIgnore] public List<SlabNote> Notes { get; private set; } = new();
    [JsonPropertyName("notes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<SlabNote>? NotesOrNull { get => Notes.Count > 0 ? Notes : null; set => Notes = value ?? new(); }
    /// <summary>Soleta armohet si e vë programi (shënimet nuk numërohen).</summary>
    [JsonIgnore] public bool Empty => Panels.All(q => q.Empty) && Sets.Count == 0 && Gone.Count == 0 && Cuts is null;
    /// <summary>Nuk ka asgjë për t'u ruajtur: as armim me dorë, as shënime.</summary>
    [JsonIgnore] public bool Blank => Empty && Notes.Count == 0;
    public HandSlab Copy() => new() { Notes = Notes.Select(q => q.Copy()).ToList(), Key = Key, Label = Label, Panels = Panels.Select(q => q.Copy()).ToList(), Sets = Sets.Select(q => q.Copy()).ToList(), Gone = Gone.Select(q => q.Copy()).ToList(), Cuts = Cuts?.Select(q => q.ToList()).ToList() };
}

/// <summary>
/// Sa hekur duhet dhe sa vë programi te një vend i soletës (mm²/m), me pikat ku matet: hapësira (poshtë), mbështetja e vazhduar ose e
/// konsolit (sipër), kolona e soletës pa trarë dhe e radierit. Ndryshimet me dorë krahasohen me programin pikërisht te këto pika.
/// </summary>
public sealed class SlabNeed
{
    /// <summary>"hapësira", "mbështetja", "konsoli", "kolona" ose "muri".</summary>
    public string Kind { get; init; } = "";
    public int Panel { get; init; }
    /// <summary>Drejtimi i panelit (0, 1) dhe i shufrave që duhen.</summary>
    public int J { get; init; }
    public P2 W { get; init; }
    public SlabLayer Layer { get; init; }
    public double Need { get; init; }
    public double Prov { get; init; }
    public List<P2> Pts { get; init; } = new();
    /// <summary>Gjysma e brezit ku mesatarizohet hekuri (mm).</summary>
    public double Half { get; init; } = 500;
    /// <summary>Mbështetja: sa duhet të kalojë shufra nga faqja në secilën anë (mm); 0 = nuk kërkohet.</summary>
    public double Reach { get; init; }
    /// <summary>Gjerësia e mbështetjes nga faqja te faqja (mm) dhe drejtimi nga faqja për nga paneli.</summary>
    public double Wide { get; init; }
    public P2 In { get; init; }
    /// <summary>Kolona e shpimit që varet nga ky hekur.</summary>
    public PlanSheet.CutEl? Col { get; init; }
    public string Name { get; init; } = "";
    /// <summary>Plasaritja: momenti pothuajse i përhershëm (kNm/m), wk i lejuar, lartësia e seksionit dhe ajo efektive, Ø i barazvlershëm i hekurit që është aty (mm); Mq = 0: nuk kontrollohet.</summary>
    public double Mq { get; init; }
    public double WkMax { get; init; }
    public double H { get; init; }
    public double D { get; init; }
    public double Dia { get; private set; }
    public double DiaAuto { init => Dia = value; }
    /// <summary>Me ndryshimet me dorë: hekuri që është aty tani (mm²/m) dhe ku është më i vogël.</summary>
    public double Now { get => _now ?? Prov; private set => _now = value; }
    double? _now;
    public P2 Worst { get; private set; }
    /// <summary>Sa kalon shtesa nga faqja (mm), aty ku kalon më pak; si e vë programi kur nuk është prekur.</summary>
    public double Out { get => _out ?? Reach; private set => _out = value; }
    double? _out;
    public bool Ok => Now >= Need - 1;
    public SlabNeed With(double now, P2 worst, double reach, double dia = 0) { var c = (SlabNeed)MemberwiseClone(); c.Now = now; c.Worst = worst; c.Out = reach; if (dia > 0) c.Dia = dia; return c; }
}

/// <summary>Zbatimi i armimit me dorë mbi projektimin e katit dhe matja e hekurit që është në të vërtetë te çdo vend.</summary>
public static class SlabHand
{
    /// <summary>
    /// Armimi me dorë i soletave të këtij kati, me soletën e planit ku hyn (kati tip: soleta e njëjtë e katit tjetër). Me <paramref name="notes"/>
    /// hyjnë edhe ato që kanë vetëm etiketa ose kuota.
    /// </summary>
    public static List<(HandSlab Hand, PlanSheet.SlabEl Slab)> Of(VkProject p, PlanSheet.Floor fl, bool notes = false)
    {
        var res = new List<(HandSlab, PlanSheet.SlabEl)>(); if (p.Manual.Slabs.Count == 0) return res; var by = fl.Slabs.Where(s => s.Id.Length > 0).GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var h in p.Manual.Slabs.Where(h => notes ? !h.Blank : !h.Empty))
        {
            if (by.TryGetValue(h.Key, out var s)) res.Add((h, s));
            else if (fl.Copies > 1 && fl.Slabs.FirstOrDefault(x => x.Id.Length > 0 && SlabChecks.Same(p, fl, x).Contains(h.Key)) is { } t && res.All(x => x.Item2 != t)) res.Add((h, t));
        }
        return res;
    }

    public static double Deg(P2 w) { var c = w.Canon; double a = Math.Atan2(c.Y, c.X) * 180 / Math.PI; return a <= -90 + 1e-9 ? 90 : Math.Abs(a) < 1e-9 ? 0 : a; }
    static double Turn(double a, double b) { double d = Math.Abs(a - b) % 180; return Math.Min(d, 180 - d); }

    public static SlabMark Mark(SlabSet s)
    {
        var c = Mid(s); return new SlabMark { Top = s.Layer == SlabLayer.Top, Role = s.Role, Ang = Math.Round(Deg(s.W), 2), X = Math.Round(c.X), Y = Math.Round(c.Y), L = Math.Round(s.Bars.Average(b => (b.E - b.S).Len)) };
    }
    public static P2 Mid(SlabSet s) { if (s.Bent) return s.Bars[s.Count / 2].Mid; double x = 0, y = 0; foreach (var b in s.Bars) { x += (b.S.X + b.E.X) / 2; y += (b.S.Y + b.E.Y) / 2; } return new P2(x / s.Count, y / s.Count); }

    /// <summary>Grupi i programit që i përgjigjet shenjës: i njëjti rol dhe drejtim, qendra më e afërt (deri 60 cm) dhe gjatësia e ngjashme.</summary>
    public static SlabSet? Find(IEnumerable<SlabSet> sets, SlabMark m, ISet<SlabSet>? used = null)
    {
        SlabSet? best = null; double at = 1200;
        foreach (var s in sets)
        {
            if ((s.Layer == SlabLayer.Top) != m.Top || s.Role != m.Role || used?.Contains(s) == true || Turn(Deg(s.W), m.Ang) > 2) continue; double d = (Mid(s) - new P2(m.X, m.Y)).Len; if (d > 600) continue;
            double score = d + Math.Abs(s.Bars.Average(b => (b.E - b.S).Len) - m.L); if (score < at) { at = score; best = s; }
        }
        return best;
    }

    /// <summary>Grupi me dorë nga ai i programit, pa asnjë ndryshim në vend.</summary>
    public static HandSlabSet Take(SlabSet s, string id)
    {
        var w = s.W.Canon; var n = w.Perp; var bars = s.Bars.Select(b => (T: b.S.Dot(n), A: Math.Min(b.S.Dot(w), b.E.Dot(w)), B: Math.Max(b.S.Dot(w), b.E.Dot(w)), b.Length)).OrderBy(b => b.T).ToList(); var f = bars[0];
        double leg = Math.Abs(s.LegS) + Math.Abs(s.LegE); double Cut(double a, double b, double l) => Math.Abs(Round(b - a, leg) - l) > 1 ? l : 0;
        bool same = bars.All(b => Math.Abs(b.A - f.A) < 1 && Math.Abs(b.B - f.B) < 1 && Math.Abs(b.Length - f.Length) < 1) && bars.Select((b, i) => Math.Abs(b.T - f.T - i * s.S) < 1).All(x => x);
        bool flip = (s.Bars[0].E - s.Bars[0].S).Dot(w) < 0; double l0 = Math.Abs(s.LegS), l1 = Math.Abs(s.LegE);
        return new HandSlabSet
        {
            Id = id, Top = s.Layer == SlabLayer.Top, Role = s.Role, Dia = (int)s.Dia, S = s.S, At = n * f.T + w * f.A, Ang = Deg(s.W), L = Math.Round(f.B - f.A, 1), Count = s.Count, Leg0 = flip ? l1 : l0, Leg1 = flip ? l0 : l1, Cut = Cut(f.A, f.B, f.Length),
            Rows = same ? null : bars.Select(b => new[] { Math.Round(b.T - f.T, 1), Math.Round(b.A - f.A, 1), Math.Round(b.B - f.A, 1), Cut(b.A, b.B, b.Length) }).Select(q => q[3] > 0 ? q : q[..3]).ToList(), From = Mark(s),
        };
    }

    /// <summary>Gjatësia e prerjes nga ajo në plan dhe këmbët: shumëfish i 5 cm, lart.</summary>
    public static double Round(double plan, double legs) => Num.Up(plan + legs - 0.5, 50);

    /// <summary>Shufrat e grupit me dorë; gjatësia e prerjes rrumbullakoset lart në 5 cm.</summary>
    public static SlabSet Make(HandSlabSet h, int panel = -1)
    {
        var w = h.W.Canon; bool back = w.Dot(h.W) < 0; var n0 = h.W.Perp; int sg = h.Top ? -1 : 1; var set = new SlabSet { Layer = h.Top ? SlabLayer.Top : SlabLayer.Bottom, Role = h.Role, W = w, Dia = h.Dia, S = h.S, Panel = panel, Hand = h.Id };
        var bars = new List<SlabBar>();
        if (h.Bent)
        {
            var v0 = h.Verts(0); var (la, lb) = new SlabBar(0, v0[0], v0[^1], 0, 0, 0) { Via = v0.GetRange(1, v0.Count - 2) }.Long; var u = (lb - la).Unit.Canon; double len = h.Cut > 0 ? h.Cut : Round(SlabBar.Len(v0), 0);
            var bent = new SlabSet { Layer = set.Layer, Role = h.Role, W = u, Dia = h.Dia, S = h.S, Panel = panel, Hand = h.Id };
            foreach (var (t, _, _, _) in h.Lines()) { var v = h.Verts(t); bars.Add(new SlabBar(v[0].Dot(u.Perp), v[0], v[^1], 0, 0, len, SlabEnd.Cont, SlabEnd.Cont) { Via = v.GetRange(1, v.Count - 2) }); }
            bent.Bars.AddRange(bars.OrderBy(b => b.T)); return bent;
        }
        foreach (var (t, a, b, cut) in h.Lines())
        {
            var o = h.At + n0 * t; var p0 = o + h.W * a; var p1 = o + h.W * b; double l0 = h.Leg0 > 0 ? h.Leg0 * sg : 0, l1 = h.Leg1 > 0 ? h.Leg1 * sg : 0; if (back) { (p0, p1) = (p1, p0); (l0, l1) = (l1, l0); }
            bars.Add(new SlabBar(p0.Dot(w.Perp), p0, p1, l0, l1, cut > 0 ? cut : Round((p1 - p0).Len, h.Leg0 + h.Leg1), h.Leg0 > 0 ? SlabEnd.Free : SlabEnd.Cont, h.Leg1 > 0 ? SlabEnd.Free : SlabEnd.Cont));
        }
        set.Bars.AddRange(bars.OrderBy(b => b.T)); return set;
    }

    /// <summary>
    /// Kati me armimin me dorë: grupet e programit që u ndryshuan ose u hoqën bien, hyjnë ato të inxhinierit, dhe nevojat e shpimi maten
    /// me hekurin që mbetet. Projektimi i programit nuk preket.
    /// </summary>
    public static SlabFloorDesign Apply(SlabFloorDesign auto, IReadOnlyList<HandSlab> hands, Urim r)
    {
        var groups = hands.Where(h => h.Sets.Count > 0 || h.Gone.Count > 0).ToList(); if (groups.Count == 0) return auto;
        var fd = new SlabFloorDesign { Fl = auto.Fl, Concrete = auto.Concrete, Fck = auto.Fck, Fcd = auto.Fcd, Fyd = auto.Fyd, MinClear = auto.MinClear, Auto = auto, Q = auto.Q, Chair = auto.Chair }; fd.Panels.AddRange(auto.Panels); fd.Warnings.AddRange(auto.Warnings); fd.Notes.AddRange(auto.Notes); fd.Own.AddRange(auto.Own); fd.Cuts.AddRange(auto.Cuts);
        var used = new HashSet<SlabSet>(); foreach (var m in groups.SelectMany(h => h.Gone.Concat(h.Sets.Where(s => s.From is not null).Select(s => s.From!)))) if (Find(auto.Sets, m, used) is { } hit) used.Add(hit);
        fd.Sets.AddRange(auto.Sets.Where(s => !used.Contains(s))); foreach (var h in groups) foreach (var s in h.Sets.Where(s => s.N > 0 && s.L > 0 || s.Rows is { Count: > 0 })) fd.Sets.Add(Make(s, PanelOf(auto, h, s)));
        var was = new SlabCover(auto, r); var now = new SlabCover(fd, r); var ratio = new Dictionary<(PlanSheet.CutEl, int, SlabLayer), double>();
        foreach (var n in auto.Needs)
        {
            double low = double.MaxValue, k = 1, away = n.Reach; var at = n.Pts.Count > 0 ? n.Pts[0] : default;
            // në mes të panelit programi llogarit vetëm rrjetën: bishti i një shtese që kalon aty nuk është pjesë e saj
            bool mesh = n.Kind == "hapësira" && n.Panel >= 0 && n.Panel < auto.Panels.Count && (n.Layer == SlabLayer.Top ? auto.Panels[n.Panel].Top : auto.Panels[n.Panel].Bot)[n.J] is var (d, s) && s > 0 && Math.Abs(Urim.Area(d) * 1000 / s - n.Prov) < 1;
            foreach (var q in n.Pts)
            {
                // ku matja e programit del më e vogël se ajo që ka vendosur (skajet, ankorimi) krahasohet në përpjesëtim
                double a0 = was.At(q, n.W, n.Layer, n.Half, mesh), a1 = now.At(q, n.W, n.Layer, n.Half), v = a0 >= n.Prov ? a1 : a0 > 1 ? n.Prov * a1 / a0 : a1; if (v < low) { low = v; at = q; }
                if (a0 > 1) k = Math.Min(k == 1 ? double.MaxValue : k, a1 / a0);
                if (n.Reach > 0) { double e0 = Math.Min(n.Reach, was.Out(q, n)), e1 = now.Out(q, n); if (e1 < e0 - 25) away = Math.Min(away, e1); }
            }
            if (n.Pts.Count == 0) low = n.Prov; fd.Needs.Add(n.With(low, at, away, n.Mq > 0 && n.Pts.Count > 0 && Math.Abs(low - n.Prov) > 1 ? now.Dia(at, n.W, n.Layer, n.Half) : 0)); if (n.Col is { } c) ratio[(c, n.J, n.Layer)] = k;
        }
        foreach (var z in auto.Punch)
        {
            var layer = z.Under || z.Raft ? SlabLayer.Bottom : SlabLayer.Top; double rx = ratio.GetValueOrDefault((z.Col, 0, layer), 1), ry = ratio.GetValueOrDefault((z.Col, 1, layer), 1);
            if (z.Pile) { double K(P2 w) => was.At(z.Col.C, w, SlabLayer.Top, z.D, true) is > 1 and var a0 ? now.At(z.Col.C, w, SlabLayer.Top, z.D) / a0 : 1; (rx, ry) = (K(z.Axis), K(z.Axis.Perp)); }
            fd.Punch.Add(Math.Abs(rx - 1) < 0.005 && Math.Abs(ry - 1) < 0.005 ? z : z.WithRho(Math.Sqrt(rx * ry), r));
        }
        return fd;
    }

    /// <summary>A mbetet shufra brenda betonit të katit: soletat, trarët, muret dhe kolonat, jashtë hapjeve.</summary>
    public static bool Within(PlanSheet.Floor fl, SlabBar b, IReadOnlyList<IReadOnlyList<P2>>? supports = null)
    {
        supports ??= fl.Supports; if (b.Bent) { var p = b.Pts; for (int i = 1; i < p.Count; i++) if (!Within(fl, new SlabBar(0, p[i - 1], p[i], 0, 0, 0), supports)) return false; return true; }
        double len = (b.E - b.S).Len; int n = Math.Max(2, (int)Math.Ceiling(len / 150));
        for (int i = 0; i <= n; i++)
        {
            var q = b.S + (b.E - b.S) * (Math.Clamp((double)i / n, 5 / Math.Max(10, len), 1 - 5 / Math.Max(10, len)));
            if (fl.Slabs.Any(s => Geo.Inside(s.Outer, q) && !s.Holes.Any(h => Geo.Inside(h, q)))) continue;
            if (supports.Any(s => Geo.Inside(s, q) || Geo.DistToPoly(s, q) < 12) || fl.Slabs.Any(s => Geo.DistToPoly(s.Outer, q) < 12)) continue; return false;
        }
        return true;
    }

    /// <summary>Paneli ku bie mesi i grupit; −1 kur asnjë.</summary>
    static int PanelOf(SlabFloorDesign fd, HandSlab h, HandSlabSet s)
    {
        var l = s.Lines().ToList(); var m = l[l.Count / 2]; var q = s.Bent ? SlabBar.Along(s.Verts(m.T), s.L / 2) : s.At + s.W.Perp * m.T + s.W * ((m.A + m.B) / 2); int i = fd.Panels.FindIndex(x => x.A.Contains(q)); return i >= 0 ? i : fd.Panels.FindIndex(x => x.P.S.Id == h.Key);
    }
}

/// <summary>Hekuri që është në të vërtetë te një pikë e soletës, nga shufrat e vendosura (mm²/m në drejtimin e kërkuar).</summary>
public sealed class SlabCover
{
    readonly SlabFloorDesign _fd; readonly Urim _r; readonly Dictionary<double, double> _anc = new();
    readonly List<(SlabSet S, Box B)>[] _by;
    public SlabCover(SlabFloorDesign fd, Urim r)
    {
        _fd = fd; _r = r.With(fd.Concrete); _by = new[] { SlabLayer.Bottom, SlabLayer.Top }.Select(l => fd.Sets.Where(s => s.Layer == l && s.Count > 0).SelectMany(s => s.Pieces()).Select(s =>
        {
            var b = Box.Empty; foreach (var x in s.Bars) { b.Add(x.S); b.Add(x.E); } return (s, b.Inflate(s.S));
        }).ToList()).ToArray();
    }
    double Anchor(double dia) => _anc.TryGetValue(dia, out double v) ? v : _anc[dia] = Math.Max(100, Eurocode.Anchorage(dia, _r.Fck, _r.Fyk, bent: false));

    /// <summary>
    /// Sa kalon shtesa më e gjatë nga faqja e mbështetjes, në anën më të shkurtër (mm); 0 = nuk ka shtesë aty. Copat e bashkuara me
    /// mbivendosje të plotë l0 (EC2 8.7.3) punojnë si një shufër.
    /// </summary>
    public double Out(P2 q, SlabNeed n)
    {
        double best = 0; var side = n.W.Perp; var reach = new Box(q.X, q.Y, q.X, q.Y).Inflate(n.Half + n.Wide + n.Reach + 50); var all = new List<(double A, double B, double Dia)>();
        foreach (var (s, box) in _by[(int)n.Layer])
        {
            if (s.Role == SlabSet.Mesh || Math.Abs(s.W.Dot(n.W)) < 0.9 || !box.Overlaps(reach, 0)) continue;
            foreach (var b in s.Bars)
            {
                double a0 = (b.S - q).Dot(n.In), a1 = (b.E - q).Dot(n.In); if (Math.Abs((b.S - q).Dot(side)) > n.Half + s.S) continue; all.Add((Math.Min(a0, a1), Math.Max(a0, a1), s.Dia));
            }
        }
        foreach (var x in all)
        {
            if (x.A > 0 || x.B <= 0) continue; double a = x.A, b = x.B;
            for (bool more = true; more;) { more = false; foreach (var o in all) { double lap = _r.Lap((int)Math.Min(o.Dia, x.Dia)) - 5; if (o.B > b + 1 && o.A <= b - lap) { b = o.B; more = true; } if (o.A < a - 1 && o.B >= a + lap) { a = o.A; more = true; } } }
            best = Math.Max(best, Math.Min(b, -a - n.Wide));
        }
        return best;
    }

    /// <summary>
    /// As për metër në drejtimin <paramref name="w"/> te pika: çdo shufër që kalon vijën pingul me w mbulon hapin e vet; shufra e pjerrët
    /// vlen cos²θ, afër fundit vetëm pjesa e ankoruar. Rrjetat e dy paneleve mbi të njëjtën mbështetje nuk mblidhen: merret më e madhja.
    /// </summary>
    public double At(P2 q, P2 w, SlabLayer layer, double half = 500, bool meshOnly = false) => Both(q, w, layer, half, meshOnly).As;
    /// <summary>Ø i barazvlershëm i shufrave që kalojnë aty (7.12); 0 kur nuk ka.</summary>
    public double Dia(P2 q, P2 w, SlabLayer layer, double half) => Both(q, w, layer, half, false) is { As: > 0 } x ? x.As / x.PerDia : 0;
    (double As, double PerDia) Both(P2 q, P2 w, SlabLayer layer, double half, bool meshOnly)
    {
        var n = w.Perp; double sum = 0, per = 0; var mesh = new Dictionary<int, (double As, double PerDia)>(); var reach = new Box(q.X, q.Y, q.X, q.Y).Inflate(half + 50);
        foreach (var (s, box) in _by[(int)layer])
        {
            double cos = Math.Abs(s.W.Dot(w)); if (cos < 0.2 || meshOnly && s.Role != SlabSet.Mesh || !box.Overlaps(reach, 0)) continue; double lb = Anchor(s.Dia), sp = s.S / cos, got = 0;
            foreach (var b in s.Bars)
            {
                double a0 = (b.S - q).Dot(w), a1 = (b.E - q).Dot(w); if (a0 > 0 == a1 > 0) continue; double f = a0 / (a0 - a1), off = (b.S - q).Dot(n) * (1 - f) + (b.E - q).Dot(n) * f, over = Math.Min(off + sp / 2, half) - Math.Max(off - sp / 2, -half); if (over <= 0) continue;
                double len = (b.E - b.S).Len, anc = Math.Min(Math.Min(len * f + 1.4 * Math.Abs(b.LegS), len * (1 - f) + 1.4 * Math.Abs(b.LegE)) / lb, 1); got += over * anc;
            }
            if (got <= 0) continue; double v = Urim.Area(s.Dia) / s.S * cos * cos * got / (2 * half) * 1000; if (s.Role == SlabSet.Mesh) { var o = mesh.GetValueOrDefault(s.Panel); mesh[s.Panel] = (o.As + v, o.PerDia + v / s.Dia); } else { sum += v; per += v / s.Dia; }
        }
        var m = mesh.Count > 0 ? mesh.Values.MaxBy(x => x.As) : default; return (sum + m.As, per + m.PerDia);
    }
}
