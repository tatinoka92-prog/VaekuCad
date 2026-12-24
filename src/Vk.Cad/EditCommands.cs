using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: CommandClass(typeof(Vk.Cad.EditCommands))]
[assembly: CommandClass(typeof(Vk.Cad.DrawnBarCommands))]

namespace Vk.Cad;

/// <summary>
/// Redaktori live në AutoCAD: klikimi mbi një element të vizatuar nga pluginu (në plan K-SP ose në fletët K-K, K-B, K-M, K-TH)
/// hap paletën me armimin e tij; "Zbato" i ruan ndryshimet te vk_manual.json dhe rivizaton fletët e asaj kategorie.
/// </summary>
public static class LiveEdit
{
    /// <summary>Hapja automatike e paletës me klikim (VKEDITOLIVE e ndez/fik).</summary>
    public static bool OnClick { get; set; } = true;
    static string? _lastRef;
    static string? _pending;

    public static void Start()
    {
        EditorPalette.OnCommit = Commit;
        EditorPalette.OnReset = Commit;
        foreach (Document d in AcApp.DocumentManager) Hook(d);
        AcApp.DocumentManager.DocumentCreated += (_, e) => { try { Hook(e.Document); } catch (System.Exception ex) { VkLog.Write("REDAKTORI-DOK", ex); } };
    }

    static void Hook(Document d) => d.ImpliedSelectionChanged += OnSelection;

    static void OnSelection(object? sender, EventArgs e)
    {
        try
        {
            if (!OnClick || Session.Project is null || sender is not Document doc) return;
            var res = doc.Editor.SelectImplied();
            if (res.Status != PromptStatus.OK || res.Value is null) return;
            var ids = res.Value.GetObjectIds();
            if (ids.Length != 1) return;
            string? rf = null;
            using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
                if (tr.GetObject(ids[0], OpenMode.ForRead) is Entity ent) rf = CadRenderer.RefOf(ent);
            if (rf is null || rf == _lastRef && EditorPalette.Visible) return;
            // llogaritja pasi AutoCAD-i të ketë mbaruar me zgjedhjen
            _pending = rf;
            AcApp.Idle -= OpenPending;
            AcApp.Idle += OpenPending;
        }
        catch (System.Exception ex) { VkLog.Write("REDAKTORI-KLIKIMI", ex); }
    }

    static void OpenPending(object? sender, EventArgs e)
    {
        AcApp.Idle -= OpenPending;
        var rf = _pending;
        _pending = null;
        if (rf is not null) Open(rf);
    }

    /// <summary>Hap paletën për shenjën; false kur elementi nuk redaktohet.</summary>
    public static bool Open(string rf)
    {
        var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
        try
        {
            if (Session.Project is null) { ed?.WriteMessage("\nArmimi live: ngarko më parë projektin (VKIMPORT / VKMIDAS).\n"); return false; }
            Session.Project.Manual = Session.Manual;
            var s = RebarEditor.Open(Session.Project, Session.Rules, rf);
            if (s is null)
            {
                ed?.WriteMessage($"\nArmimi live: '{rf}' nuk redaktohet këtu (kapitelet, gropa dhe pilotat kanë komandat e tyre).\n");
                return false;
            }
            _lastRef = rf;
            EditorPalette.Show(s);
            return true;
        }
        catch (System.Exception ex)
        {
            VkLog.Write("REDAKTORI-HAPJA", ex, rf);
            ed?.WriteMessage($"\nArmimi live: gabim te '{rf}': {ex.GetBaseException().Message}\n");
            return false;
        }
    }

    /// <summary>Nga Claude (MCP): ruan dhe rivizaton pa rihapur paletën kur ajo është e mbyllur.</summary>
    public static void CommitFromMcp(EditSession s) => Commit(s, EditorPalette.Visible);

    static void Commit(EditSession s) => Commit(s, true);

    /// <summary>Ruan ndryshimet dhe rivizaton fletët e kategorisë që janë vizatuar tashmë.</summary>
    static void Commit(EditSession s, bool reopen)
    {
        var p = Session.Project;
        if (p is null) return;
        var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
        Session.Log.Clear();
        p.Manual = Session.Manual;
        s.Commit(Session.Log);
        if (Session.ManualPath is { } path) Session.Manual.Save(path);
        Pipeline.Detail(p, Session.Rules, Session.Log, Session.Manual);
        string? drawn = null;
        bool Has(string prefix) => Session.SheetAt.Keys.Any(k => k.StartsWith(prefix));
        if (s.Kind == ColumnDetailer.Kind && Has("K-K-"))
        {
            var sheets = Pipeline.ColumnSheets(p, Session.Rules, Session.Log, 1, Session.SheetOpt);
            Commands.DrawSheets(sheets, "K-K-", 0, false);
            drawn = $"{sheets.Count} fletë K-K";
        }
        else if (s.Kind == BeamDetailer.Kind && Has("K-B-"))
        {
            var sheets = Pipeline.BeamSheets(p, Session.Rules, Session.Log, opt: Session.SheetOpt);
            Commands.DrawSheets(sheets, "K-B-", Commands.BeamRowY, false);
            drawn = $"{sheets.Count} fletë K-B";
        }
        else if (s.Kind == WallDetailer.Kind && Has("K-M-"))
        {
            var sheets = Pipeline.WallSheets(p, Session.Rules, Session.Log, 1, Session.SheetOpt);
            Commands.DrawSheets(sheets, "K-M-", Commands.WallRowY, false);
            drawn = $"{sheets.Count} fletë K-M";
        }
        else if ((s.Kind == SlabDesign.Kind || s.Kind == Footings.Kind) && (Has("K-S-") || Has("K-TH-")))
        {
            var sheets = Pipeline.SlabSheets(p, Session.Rules, Session.Log, opt: Session.SheetOpt);
            Commands.DrawSlabSheets(sheets, false);
            drawn = $"{sheets.Count} fletë K-S/K-TH";
        }
        else if (s.Kind == StairDesign.Kind && Has("K-SH-"))
        {
            var sheets = Pipeline.StairSheets(p, Session.Rules, Session.Log, opt: Session.SheetOpt);
            Commands.DrawSheets(sheets, "K-SH-", Commands.StairRowY, false);
            drawn = $"{sheets.Count} fletë K-SH";
        }
        else if (s.Kind == RampDesign.Kind && Has("K-RA-"))
        {
            var sheets = Pipeline.RampSheets(p, Session.Rules, Session.Log, opt: Session.SheetOpt);
            Commands.DrawSheets(sheets, "K-RA-", Commands.RampRowY, false);
            drawn = $"{sheets.Count} fletë K-RA";
        }
        else if (s.Kind == PoolDesign.Kind && Has("K-PI-"))
        {
            var sheets = Pipeline.PoolSheets(p, Session.Rules, Session.Log, opt: Session.SheetOpt);
            Commands.DrawSheets(sheets, "K-PI-", Commands.PoolRowY, false);
            drawn = $"{sheets.Count} fletë K-PI";
        }
        else if (s.Kind == JoistDesign.Kind && Has("K-ST-"))
        {
            var sheets = Pipeline.JoistSheets(p, Session.Rules, Session.Log, opt: Session.SheetOpt);
            Commands.DrawSheets(sheets, "K-ST-", Commands.JoistRowY, false);
            drawn = $"{sheets.Count} fletë K-ST";
        }
        Session.Checks = Pipeline.Check(p, Session.Rules, Session.Log);
        ed?.WriteMessage($"\nArmimi live: {s.View.Title} – {(s.View.HasManual ? "ndryshimet u ruajtën te vk_manual.json" : "u kthye te armimi i pluginit")}" +
                         (drawn is null ? " (fletët e kësaj kategorie nuk janë vizatuar ende)." : $"; u rivizatuan {drawn}."));
        foreach (var l in Session.Log.Where(l => l.Contains("me dorë") || l.Contains("nuk kuptohet")).Take(8)) ed?.WriteMessage("\n  " + l);
        Session.Log.Clear();
        ed?.WriteMessage("\n");
        // paleta rihapet me gjendjen e re të projektit
        if (!reopen) return;
        var again = RebarEditor.Open(p, Session.Rules, s.Ref);
        if (again is not null) EditorPalette.Show(again);
    }
}

public sealed class EditCommands
{
    static Editor Ed => AcApp.DocumentManager.MdiActiveDocument.Editor;

    [CommandMethod("VKEDITO", CommandFlags.UsePickSet)]
    public void Edit()
    {
        try
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            ObjectId id = ObjectId.Null;
            var imp = Ed.SelectImplied();
            if (imp.Status == PromptStatus.OK && imp.Value?.Count > 0) id = imp.Value.GetObjectIds()[0];
            if (id.IsNull)
            {
                var po = new PromptEntityOptions("\nKliko elementin (kolonë, tra, mur, soletë ose themel) në plan ose në fletë: ");
                var pr = Ed.GetEntity(po);
                if (pr.Status != PromptStatus.OK) return;
                id = pr.ObjectId;
            }
            string? rf;
            using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
                rf = tr.GetObject(id, OpenMode.ForRead) is Entity e ? CadRenderer.RefOf(e) : null;
            if (rf is null)
            {
                Ed.WriteMessage("\nKy entitet nuk i përket asnjë elementi (rivizato planet/fletët me versionin e ri që të marrin shenjat).\n");
                return;
            }
            LiveEdit.Open(rf);
        }
        catch (System.Exception ex) { VkLog.Write("VKEDITO", ex); Ed.WriteMessage($"\nGABIM në VKEDITO: {ex.GetBaseException().Message}\n"); }
    }

    [CommandMethod("VKEDITOLIVE")]
    public void Toggle()
    {
        LiveEdit.OnClick = !LiveEdit.OnClick;
        Ed.WriteMessage(LiveEdit.OnClick
            ? "\nArmimi live: klikimi mbi një element hap paletën me armimin e tij.\n"
            : "\nArmimi live: i fikur (përdor VKEDITO për ta hapur me dorë).\n");
    }
}

/// <summary>
/// VKHEKURVIZ: projektuesi vizaton vetë një hekur (polilinjë ose vijë) mbi një pamje/prerje të pluginit; komanda e njeh si hekur:
/// shkalla dhe elementi merren nga entiteti i pluginit më afër, pyet Ø dhe sasinë (numër ose hap), nxjerr formën, gjatësinë dhe kodin,
/// e kthen në shufër VK (ngjyra, trashësia), shkruan etiketën "(101) 4Ø16 L=325" dhe tabelën e hekurave me dorë të fletës.
/// </summary>
public sealed class DrawnBarCommands
{
    static Document Doc => AcApp.DocumentManager.MdiActiveDocument;
    static Editor Ed => Doc.Editor;
    static int _lastDia = 16;
    static int _lastScale = 25;

    [CommandMethod("VKHEKURVIZ", CommandFlags.UsePickSet)]
    public void Draw()
    {
        try { DrawCore(); }
        catch (System.Exception ex) { VkLog.Write("VKHEKURVIZ", ex); Ed.WriteMessage($"\nGABIM në VKHEKURVIZ: {ex.GetBaseException().Message}\n"); }
    }

    void DrawCore()
    {
        var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LWPOLYLINE,LINE,POLYLINE") });
        var sel = Ed.SelectImplied();
        if (sel.Status != PromptStatus.OK)
        {
            var so = new PromptSelectionOptions { MessageForAdding = "\nZgjidh polilinjat/vijat që janë hekur (vizatoji më parë me PLINE): " };
            sel = Ed.GetSelection(so, filter);
        }
        if (sel.Status != PromptStatus.OK || sel.Value is null) return;
        var ids = sel.Value.GetObjectIds();
        var db = Doc.Database;
        var r = Session.Rules;
        var manual = Session.Manual;
        int made = 0;
        using (Doc.LockDocument())
        using (var tr = db.TransactionManager.StartTransaction())
        {
            CadStyles.Ensure(db, tr);
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
            // vetëm vijat e lira (jo ato që i ka vizatuar pluginu)
            var curves = ids.Select(id => tr.GetObject(id, OpenMode.ForRead) as Curve).OfType<Curve>().Where(c => CadRenderer.SheetOf(c) is null).ToList();
            if (curves.Count == 0) { Ed.WriteMessage("\nAsnjë vijë e lirë (vijat e pluginit nuk ndryshohen këtu).\n"); return; }
            // elementi dhe shkalla: entiteti i pluginit me shenjë më afër vijës së parë
            var (rf, sheet, sc) = Nearest(tr, ms, Points(curves[0]));
            if (sc <= 0)
            {
                var pi = new PromptIntegerOptions($"\nShkalla e pamjes ku vizaton (1:n) <{_lastScale}>: ") { AllowNone = true, LowerLimit = 1, UpperLimit = 500, DefaultValue = _lastScale, UseDefaultValue = true };
                var pr = Ed.GetInteger(pi);
                if (pr.Status is not (PromptStatus.OK or PromptStatus.None)) return;
                sc = pr.Status == PromptStatus.OK ? pr.Value : _lastScale;
            }
            _lastScale = sc;
            if (rf is not null) Ed.WriteMessage($"\nElementi: {rf} · fleta {sheet} · shkalla 1:{sc}");
            var pd = new PromptIntegerOptions($"\nØ e hekurit (mm) <{_lastDia}>: ") { AllowNone = true, LowerLimit = 6, UpperLimit = 40, DefaultValue = _lastDia, UseDefaultValue = true };
            var dr = Ed.GetInteger(pd);
            if (dr.Status is not (PromptStatus.OK or PromptStatus.None)) return;
            int dia = dr.Status == PromptStatus.OK ? dr.Value : _lastDia;
            _lastDia = dia;
            var ps = new PromptStringOptions("\nSasia: numri i shufrave (p.sh. 4) ose hapi në cm (p.sh. /20) <1>: ") { AllowSpaces = false };
            var sr = Ed.GetString(ps);
            if (sr.Status != PromptStatus.OK) return;
            string q = (sr.StringResult ?? "").Trim();
            int count = 1; double spacing = 0;
            if (q.StartsWith("/") && double.TryParse(q[1..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var scm) && scm > 0)
            {
                spacing = scm * 10;
                var dd = Ed.GetDistance(new PromptDistanceOptions("\nGjatësia ku shpërndahen (kliko dy pika në vizatim): "));
                if (dd.Status != PromptStatus.OK) return;
                count = DrawnBars.CountFor(dd.Value * sc, spacing);
            }
            else if (q.Length > 0 && !int.TryParse(q, out count)) { Ed.WriteMessage("\nSasia nuk kuptohet (shembuj: 4 ose /20).\n"); return; }
            var pn = Ed.GetString(new PromptStringOptions("\nShënim (opsional, p.sh. \"shtesë mbi mbështetje\"): ") { AllowSpaces = true });
            string note = pn.Status == PromptStatus.OK ? (pn.StringResult ?? "").Trim() : "";

            var rnd = new CadRenderer(db, tr, ms);
            foreach (var c in curves)
            {
                var pts = Points(c);
                bool closed = c is Polyline pl0 && pl0.Closed || c is Polyline2d p2 && p2.Closed;
                var sh = DrawnBars.Analyze(pts, closed, sc, dia, r);
                if (sh.Pts.Count < 2) continue;
                var bar = new DrawnBar
                {
                    Id = Guid.NewGuid().ToString("N")[..8], Ref = rf is null ? "" : StripScale(rf), Sheet = sheet ?? "", Dia = dia,
                    Count = Math.Max(1, count), Spacing = spacing, Note = note, Pts = pts.Select(p => p * sc).ToList(), Closed = closed,
                    Nr = DrawnBars.NextNr(manual, sheet ?? ""), Scale = sc,
                };
                manual.Drawn.Add(bar);
                // vija e vizatuar zëvendësohet me shufrën VK (e njëjta gjeometri) + etiketa
                var d = new Vk.Core.Drawing.Drawing("hekur me dorë");
                double w = Math.Max(0.35, dia / (double)sc);
                d.Add(new PLine(pts, closed, Layers.Bar, w) { Ref = rf });
                var (at, ang) = LabelAt(pts);
                d.Add(new Text(at, 2.5, DrawnBars.Label(bar, sh), Layers.Text, HA.Center, VA.Bottom, ang) { Ref = rf });
                rnd.Draw(d, new P2(0, 0), $"DORE:{bar.Sheet}:{bar.Id}");
                c.UpgradeOpen();
                c.Erase();
                made++;
                Ed.WriteMessage($"\n  {DrawnBars.Label(bar, sh)}  brinjët {sh.SegText} cm, kodi {sh.Code}");
            }
            if (made > 0) Table(tr, ms, rnd, sheet ?? "", r);
            tr.Commit();
        }
        if (made == 0) return;
        if (Session.ManualPath is { } path) manual.Save(path);
        Ed.WriteMessage($"\nU njohën {made} hekura me dorë; u ruajtën te vk_manual.json dhe hyjnë në tabelën e fletës dhe në planin e prerjes (VKPRERJA).\n");
    }

    [CommandMethod("VKHEKURVIZPASTRO")]
    public void Clean()
    {
        try
        {
            // hekurat që projektuesi i ka fshirë nga vizatimi hiqen edhe nga vk_manual.json
            var db = Doc.Database;
            var alive = new HashSet<string>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                    if (tr.GetObject(id, OpenMode.ForRead) is Polyline pl && CadRenderer.SheetOf(pl) is { } t && t.StartsWith("DORE:") && t.Split(':') is { Length: 3 } k)
                        alive.Add(k[2]);
            }
            int n = Session.Manual.Drawn.RemoveAll(b => !alive.Contains(b.Id));
            if (Session.ManualPath is { } path) Session.Manual.Save(path);
            Ed.WriteMessage($"\nHekurat me dorë: {Session.Manual.Drawn.Count} në vizatim, {n} u hoqën nga lista (ishin fshirë).\n");
        }
        catch (System.Exception ex) { VkLog.Write("VKHEKURVIZPASTRO", ex); Ed.WriteMessage($"\nGABIM: {ex.GetBaseException().Message}\n"); }
    }

    static string StripScale(string rf) { int i = rf.LastIndexOf('@'); return i > 0 ? rf[..i] : rf; }

    static List<P2> Points(Curve c)
    {
        var res = new List<P2>();
        switch (c)
        {
            case Autodesk.AutoCAD.DatabaseServices.Line l:
                res.Add(new P2(l.StartPoint.X, l.StartPoint.Y)); res.Add(new P2(l.EndPoint.X, l.EndPoint.Y)); break;
            case Polyline pl:
                for (int i = 0; i < pl.NumberOfVertices; i++) { var p = pl.GetPoint2dAt(i); res.Add(new P2(p.X, p.Y)); }
                break;
            case Polyline2d p2:
                foreach (ObjectId vid in p2)
                    if (vid.GetObject(OpenMode.ForRead) is Vertex2d v) res.Add(new P2(v.Position.X, v.Position.Y));
                break;
        }
        return res;
    }

    /// <summary>Etiketa te mesi i brinjës më të gjatë, mbi të, e lexueshme (këndi −90°…90°).</summary>
    static (P2 At, double Ang) LabelAt(List<P2> pts)
    {
        int best = 0; double bl = -1;
        for (int i = 1; i < pts.Count; i++) { double l = (pts[i] - pts[i - 1]).Len; if (l > bl) { bl = l; best = i; } }
        var a = pts[best - 1]; var b = pts[best];
        var u = (b - a).Unit;
        if (u.X < -1e-9 || Math.Abs(u.X) <= 1e-9 && u.Y < 0) u = u * -1;
        double ang = Math.Atan2(u.Y, u.X);
        return ((a + b) / 2 + u.Perp * 1.2, ang);
    }

    /// <summary>Entiteti i pluginit me shenjë më afër: (shenja, fleta, shkalla) ose (null, fleta?, 0).</summary>
    static (string? Ref, string? Sheet, int Scale) Nearest(Transaction tr, BlockTableRecord ms, List<P2> pts)
    {
        var mid = pts.Count > 0 ? pts.Aggregate(new P2(0, 0), (s, p) => s + p) / pts.Count : new P2(0, 0);
        string? sheet = Session.SheetAt.FirstOrDefault(x => mid.X >= x.Value.O.X && mid.X <= x.Value.O.X + x.Value.F.W && mid.Y >= x.Value.O.Y && mid.Y <= x.Value.O.Y + x.Value.F.H).Key;
        string? best = null; double bd = double.MaxValue;
        foreach (ObjectId id in ms)
        {
            if (tr.GetObject(id, OpenMode.ForRead) is not Entity e) continue;
            var rf = CadRenderer.RefOf(e);
            if (rf is null || !rf.Contains('@')) continue;
            if (sheet is not null && CadRenderer.SheetOf(e) != sheet) continue;
            Extents3d ex;
            try { ex = e.GeometricExtents; } catch { continue; }
            double dx = Math.Max(0, Math.Max(ex.MinPoint.X - mid.X, mid.X - ex.MaxPoint.X));
            double dy = Math.Max(0, Math.Max(ex.MinPoint.Y - mid.Y, mid.Y - ex.MaxPoint.Y));
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist < bd) { bd = dist; best = rf; if (dist == 0 && sheet is null) sheet = CadRenderer.SheetOf(e); }
        }
        if (best is null || bd > 40) return (null, sheet, 0);
        int sc = RebarEditor.Parse(best)?.Scale ?? 0;
        return (best, sheet ?? "", sc);
    }

    /// <summary>Tabela e hekurave me dorë të fletës: poshtë fletës (ose pranë hekurit kur fleta s'njihet).</summary>
    static void Table(Transaction tr, BlockTableRecord ms, CadRenderer rnd, string sheet, Urim r)
    {
        string tag = $"DORE-TAB:{sheet}";
        CadRenderer.Erase(tr, ms, tag);
        var bars = Session.Manual.Drawn.Where(b => b.Sheet == sheet).ToList();
        if (bars.Count == 0) return;
        var sched = DrawnBars.Schedule(bars, r);
        var t = Blocks.BarTable(sched, "HEKURAT E VIZATUAR ME DORË", "copë");
        var s = Blocks.SummaryTable(sched);
        var d = new Vk.Core.Drawing.Drawing("tabela");
        var bt = t.Extents; var bs = s.Extents;
        d.Add(t, new P2(-bt.MinX, -bt.MaxY));
        d.Add(s, new P2(bt.W + 8 - bs.MinX, -bs.MaxY));
        P2 o = Session.SheetAt.TryGetValue(sheet, out var at) ? new P2(at.O.X, at.O.Y - 15) : new P2(0, -15);
        rnd.Draw(d, o, tag);
    }
}
