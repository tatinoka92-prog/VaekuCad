using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>
/// Këndi i travetave (dritarja e planit): automatik sipas trarëve, sipas një aksi, sipas një trau ose skaji, me dy pika ose me gradë, dhe
/// cepi ku nis blloku i parë. Vlen për panelin e klikuar ose për gjithë soletën; ndryshon planin K-SP, llogaritjen, kontrollin dhe K-ST.
/// </summary>
public sealed partial class PlanEditor
{
    /// <summary>Ku u klikua secila soletë e zgjedhur: tregon panelin kur trarët e ndajnë soletën në disa.</summary>
    readonly Dictionary<string, P2> _at = new();
    /// <summary>Këndi vlen për të gjitha panelet e soletës, jo vetëm për atë që u klikua.</summary>
    public bool JoistWhole { get; set; }

    public static bool IsJoistTool(PlanTool t) => t is PlanTool.JoistAxis or PlanTool.JoistEdge or PlanTool.JoistLine or PlanTool.JoistStart;

    /// <summary>Gjendja e travetave të panelit të zgjedhur.</summary>
    /// <param name="Angle">Këndi i brinjëve (gradë nga X, −90 … 90); te të kryqëzuarat ai i drejtimit më afër X-it.</param>
    /// <param name="Panels">Sa panele ka soleta.</param>
    /// <param name="Others">Sa soleta të njëjta ka te katet e tjera.</param>
    public sealed record JoistState(double Angle, bool Manual, P2? Start, int Panels, int Others);

    List<PlanSheet.Panel> JoistPanels(PlanEl e)
    {
        if (Floor is not { } fl || e.Cat != Cat.Slab || !PlanSheet.IsJoist(PlanSheet.KindOf(e.E))) return new();
        // planet e njëjta: panelet janë ato të katit përfaqësues
        string id = fl.Slabs.Any(s => s.Id == e.Id) ? e.Id : fl.Levels.Select(l => PlanLevel.Twin(S.Live, e.E, Level, l)).FirstOrDefault(t => t is not null && fl.Slabs.Any(s => s.Id == t.Id))?.Id ?? "";
        return id.Length == 0 ? new() : PlanSheet.PanelAreas(fl, fl.Supports, only: id).Select(x => x.P).ToList();
    }

    /// <summary>Panelet që ndryshojnë: ai i klikuar, ose të gjitha.</summary>
    List<PlanSheet.Panel> JoistTargets(PlanEl e)
    {
        var l = JoistPanels(e);
        return JoistWhole || l.Count < 2 || !_at.TryGetValue(e.Id, out var q) ? l : new() { l.FirstOrDefault(p => p.Area.Contains(q)) ?? l.MinBy(p => (p.Pole - q).Len)! };
    }

    /// <summary>Pikat që e njohin panelin te ndryshimi: ato të vëna më parë brenda tij, ose poli.</summary>
    static List<P2> Points0(PlanEl e, PlanSheet.Panel p) =>
        e.E.Joist?.Turns?.Select(t => t.At).OfType<P2>().Where(q => p.Area.Near(q, 300)).ToList() is { Count: > 0 } l ? l : new() { R(p.Pole) };

    public static double JoistAngle(PlanSheet.Panel p)
    {
        var u = PlanSheet.JoistDirs(p)[0]; double a = Math.Atan2(u.Y, u.X) * 180 / Math.PI;
        return Math.Round(a > 90.001 ? a - 180 : a <= -89.999 ? a + 180 : a, 2);
    }

    public JoistState? Joists(PlanEl e)
    {
        var all = JoistPanels(e); if (all.Count == 0) return null;
        var p = JoistTargets(e)[0];
        return new JoistState(JoistAngle(p), p.Fix is not null, p.Start, all.Count, Everywhere(e).Count - 1);
    }

    (string Key, List<(P2 A, P2 B)> L) _arrows = ("", new());
    /// <summary>Drejtimet e brinjëve te panelet që ndryshon komanda (shigjetat në plan), në mm.</summary>
    public IReadOnlyList<(P2 A, P2 B)> JoistArrows()
    {
        string key = $"{S.Version}|{JoistWhole}|" + string.Join(",", Selected.Where(e => e.Cat == Cat.Slab).Select(e => _at.TryGetValue(e.Id, out var q) ? $"{e.Id}@{q.X:0};{q.Y:0}" : e.Id));
        if (key == _arrows.Key) return _arrows.L;
        var l = new List<(P2 A, P2 B)>();
        foreach (var e in Selected.Where(e => e.Cat == Cat.Slab))
            foreach (var p in JoistTargets(e))
                foreach (var u in PlanSheet.JoistDirs(p)) { double h = Math.Min(p.R * 0.8, 1500); l.Add((p.Pole - u * h, p.Pole + u * h)); }
        _arrows = (key, l); return l;
    }

    List<Element> Everywhere(PlanEl e) => S.Live.Levels.Select(l => PlanLevel.Twin(S.Live, e.E, Level, l)).OfType<Element>().Distinct().ToList();

    bool DoJoists(string what, double angle, P2? start, string text, bool everywhere = false)
    {
        var ops = new List<PlanOp>(); int n = 0;
        foreach (var e in Selected)
        {
            var t = JoistTargets(e); if (t.Count == 0) continue;
            n += t.Count;
            ops.Add(new PlanOp
            {
                Kind = PlanKinds.Joists, Ids = everywhere ? Everywhere(e).Select(x => x.Id).ToList() : Ids(new[] { e }), Type = what, Angle = angle, Base = start,
                Poly = t.SelectMany(p => Points0(e, p)).ToList(), Level = Level.Name, Text = $"Travetat e {S.Name(e.E)}: {text}",
            });
        }
        if (n == 0) { Message = "Nuk u zbatua: zgjidh një soletë me traveta"; Changed?.Invoke(); return false; }
        return Do(ops);
    }

    /// <summary>Paneli që ndryshon te secila soletë e zgjedhur: ai ku bie pika.</summary>
    public void PanelAt(P2 q) { foreach (var id in Sel) _at[id] = q; }

    static string Deg(double a) => Num.F(Math.Round(a, 2), "0.##") + "°";
    /// <summary>Këndi me dorë (gradë nga X, kundër orës); null = automatik, sipas trarëve.</summary>
    public bool SetJoistAngle(double? deg, string by = "")
    {
        if (deg is not { } a) return DoJoists(JoistOps.Auto, 0, null, "këndi automatik");
        if (Math.Abs(a) > 360) { Message = "Nuk u zbatua: këndi është jashtë ±360°"; return false; }
        a = Math.Round(Math.IEEERemainder(a, 180), 2);
        return DoJoists(JoistOps.Angle, a, null, $"këndi {Deg(a)}{(by.Length > 0 ? " " + by : "")}");
    }

    /// <summary>Cepi ku nis blloku i parë; null = blloqet të qendërzuara te paneli.</summary>
    public bool SetJoistStart(P2? at) => at is { } q ? DoJoists(JoistOps.Start, 0, R(q), $"blloqet nisin te {Cm(q.X)}; {Cm(q.Y)} cm") : DoJoists(JoistOps.Centre, 0, null, "blloqet të qendërzuara");

    /// <summary>Këndi dhe nisja e këtij paneli shkojnë te panelet e njëjta në të gjitha katet.</summary>
    public bool JoistsToAllFloors()
    {
        if (Selected.FirstOrDefault(e => Joists(e) is not null) is not { } e || Joists(e) is not { } st) { Message = "Nuk u zbatua: zgjidh një soletë me traveta"; return false; }
        var pts = JoistTargets(e).SelectMany(p => Points0(e, p)).ToList(); var ids = Everywhere(e).Select(x => x.Id).ToList();
        PlanOp Op(string what, double a, P2? b) => new() { Kind = PlanKinds.Joists, Ids = ids, Type = what, Angle = a, Base = b, Poly = pts, Level = Level.Name, Text = $"Travetat e {S.Name(e.E)}: {(what is JoistOps.Start or JoistOps.Centre ? "blloku i parë" : st.Manual ? Deg(st.Angle) : "këndi automatik")} te {ids.Count} kate" };
        // këndi si është vënë, jo ai i lexuar (te të kryqëzuarat drejtimi i parë mund të jetë pinguli i tij)
        double? deg = e.E.Joist?.Turns?.LastOrDefault(t => t.At is not { } q || pts.Contains(q))?.Angle;
        var ops = new List<PlanOp> { deg is { } a ? Op(JoistOps.Angle, a, null) : Op(JoistOps.Auto, 0, null) };
        // nisja shkon vetëm kur është vënë diku; përndryshe blloqet janë të qendërzuara kudo
        if (st.Start is { } b) ops.Add(Op(JoistOps.Start, 0, b));
        else if (S.Live.Elements.Any(x => ids.Contains(x.Id) && x.Joist?.Turns?.Any(t => t.Start is not null) == true)) ops.Add(Op(JoistOps.Centre, 0, null));
        return Do(ops);
    }

    // ---- kapja e aksit, traut ose skajit

    /// <summary>Vija që jep këndin te kursori: aksi më i afërt, ose trau, muri a skaji i soletës.</summary>
    (P2 A, P2 B, string Name)? JoistGuide(P2 q)
    {
        double tol = Math.Max(_tol * 3, 300);
        var l = new List<(P2 A, P2 B, string Name, double D)>();
        void Add(P2 a, P2 b, string name, double less = 0) { if ((b - a).Len > 100) l.Add((a, b, name, Math.Max(0, Geo.DistToSeg(q, a, b) - less))); }
        if (Tool == PlanTool.JoistAxis)
        {
            foreach (var g in S.Live.Grids)
                if (g.C is { } c)
                {
                    // aksi harkor: tangjentja te pika më e afërt
                    var u = (q - c).Unit; var at = c + u * (g.A - c).Len;
                    if (Math.Abs((q - c).Len - (g.A - c).Len) < tol) Add(at - u.Perp * 1500, at + u.Perp * 1500, "sipas aksit " + g.Name);
                }
                else Add(g.A, g.B, "sipas aksit " + g.Name);
        }
        else
        {
            foreach (var e in Lv.Els)
            {
                if (e.Line && !Geo.Inside(e.Poly, q) && Geo.DistToPoly(e.Poly, q) > tol) continue;
                if (e.Line) Add(e.A, e.B, (e.Cat == Cat.Beam ? "sipas traut " : "sipas murit ") + S.Name(e.E), Math.Max(e.E.B / 2, 1) + 100);   // te faqja e traut kapet trau, jo skaji i soletës
                else if (e.Cat == Cat.Slab) foreach (var o in e.Holes.Prepend(e.Poly)) for (int i = 0; i < o.Count; i++) Add(o[i], o[(i + 1) % o.Count], "sipas skajit të soletës");
            }
        }
        var best = l.Where(x => x.D <= tol).OrderBy(x => x.D).ThenBy(x => x.Name.Contains("skajit") ? 1 : 0).FirstOrDefault();
        return best.Name is null ? null : (best.A, best.B, best.Name);
    }

    static double AngleOf(P2 a, P2 b) => Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;

    /// <summary>Klikimi i mjeteve të travetave; false = mjeti është tjetër.</summary>
    bool JoistClick()
    {
        if (!IsJoistTool(Tool)) return false;
        bool ok;
        switch (Tool)
        {
            case PlanTool.JoistStart: ok = SetJoistStart(Cursor); break;
            case PlanTool.JoistLine:
                if (Points.Count == 0) { Points.Add(Cursor); return true; }
                if ((Cursor - Points[0]).Len < 50) { Message = "Pika e dytë: më larg nga e para"; return true; }
                ok = SetJoistAngle(AngleOf(Points[0], Cursor), "me dy pika"); break;
            default:
                if (JoistGuide(_raw) is not { } g) { Message = Tool == PlanTool.JoistAxis ? "Aty nuk ka aks: kliko mbi një aks" : "Aty nuk ka tra, mur ose skaj: kliko mbi një prej tyre"; return true; }
                ok = SetJoistAngle(AngleOf(g.A, g.B), g.Name); break;
        }
        if (ok) { Cancel(); Tool = PlanTool.Select; }
        return true;
    }

    /// <summary>Pamja e provës: vija që u kap dhe drejtimi i ri i brinjëve te panelet e zgjedhura.</summary>
    void JoistGhost()
    {
        if (Tool is PlanTool.JoistAxis or PlanTool.JoistEdge) { if (JoistGuide(_raw) is { } g) { GhostPoly.Add(g.A); GhostPoly.Add(g.B); GhostOpen = true; } }
        else if (Tool == PlanTool.JoistLine && Points.Count > 0) { GhostPoly.Add(Points[0]); GhostPoly.Add(Cursor); GhostOpen = true; }
    }
}

/// <summary>Çfarë ndryshon te travetat (<see cref="PlanOp.Type"/> i ndryshimit "travetat").</summary>
public static class JoistOps
{
    public const string Auto = "automatik", Angle = "këndi", Start = "nisja", Centre = "qendër";
}
