using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using Vk.Core;
using Vk.Core.Drawing;

namespace Vk.Cad;

/// <summary>Një layout për çdo fletë: viewport 1:1 mbi kornizën në model space, gati për printim.</summary>
public static class CadLayouts
{
    public const string Device = "DWG To PDF.pc3";

    public static string Create(Database db, SheetFormat f, string name, P2 origin, List<string> log)
    {
        var lm = LayoutManager.Current;
        using (var tr0 = db.TransactionManager.StartTransaction())
        {
            var dict = (DBDictionary)tr0.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
            if (dict.Contains(name)) { tr0.Commit(); lm.DeleteLayout(name); }
            else tr0.Commit();
        }
        // AutoCAD-i e krijon vetë viewport-in e layout-it të ri (të ndezur) kur LAYOUTCREATEVIEWPORT = 1;
        // ne vetëm e ripërdorim. Ndezja me kod e një viewport-i (Viewport.On) e rrëzonte AutoCAD-in.
        object? lcv = null;
        try { lcv = AcApp.GetSystemVariable("LAYOUTCREATEVIEWPORT"); AcApp.SetSystemVariable("LAYOUTCREATEVIEWPORT", (short)1); }
        catch { lcv = null; }
        string prev = lm.CurrentLayout;
        try
        {
            var lid = lm.CreateLayout(name);
            lm.CurrentLayout = name;                       // e inicializon: viewport-i i letrës + viewport-i i parë

            using var tr = db.TransactionManager.StartTransaction();
            var lay = (Layout)tr.GetObject(lid, OpenMode.ForWrite);
            try { PageSetup(lay, f); }
            catch (Exception ex) { log.Add($"{name}: faqosja e printimit nuk u vendos ({ex.Message}) – vendose me dorë."); }

            var vps = lay.GetViewports();
            if (vps.Count == 0) { lay.Initialize(); vps = lay.GetViewports(); }
            if (vps.Count == 0)
            {
                log.Add($"{name}: AutoCAD-i nuk e krijoi viewport-in e letrës; layout-i mbeti bosh (shto një me MVIEW).");
                tr.Commit();
                return name;
            }
            // vps[0] = viewport-i i letrës: nuk preket kurrë. Ripërdor të parin nga të tjerët, fshi të tepërt.
            Viewport? vp = null;
            for (int i = 1; i < vps.Count; i++)
            {
                if (tr.GetObject(vps[i], OpenMode.ForWrite) is not Viewport v) continue;
                if (vp is null) vp = v; else v.Erase();
            }
            if (vp is null)
            {
                // rasti i rrallë: s'ka viewport të parë. Krijohet dhe ndizet pasi është në letër (si në shembujt e Autodesk-ut)
                var ps = (BlockTableRecord)tr.GetObject(lay.BlockTableRecordId, OpenMode.ForWrite);
                vp = new Viewport();
                ps.AppendEntity(vp); tr.AddNewlyCreatedDBObject(vp, true);
                vp.On = true;
            }
            vp.Locked = false;
            vp.CenterPoint = new Point3d(f.W / 2, f.H / 2, 0);
            vp.Width = f.W;
            vp.Height = f.H;
            vp.Layer = "0";
            vp.ViewDirection = Vector3d.ZAxis;
            vp.ViewTarget = Point3d.Origin;
            vp.TwistAngle = 0;
            vp.ViewCenter = new Point2d(origin.X + f.W / 2, origin.Y + f.H / 2);
            vp.CustomScale = 1.0;
            vp.Locked = true;
            tr.Commit();
            return name;
        }
        finally
        {
            try { lm.CurrentLayout = prev; } catch { }
            if (lcv is not null) try { AcApp.SetSystemVariable("LAYOUTCREATEVIEWPORT", lcv); } catch { }
        }
    }

    /// <summary>Skedat e layout-eve në rendin e dhënë (kështu i rendit edhe PUBLISH).</summary>
    public static void Arrange(Database db, IReadOnlyList<string> names, List<string> log)
    {
        try
        {
            using var tr = db.TransactionManager.StartTransaction();
            var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
            var others = new List<Layout>();
            foreach (DBDictionaryEntry e in dict)
                if (tr.GetObject(e.Value, OpenMode.ForRead) is Layout { ModelType: false } l && !names.Contains(l.LayoutName)) others.Add(l);
            int tab = 1;
            foreach (var n in names)
                if (dict.Contains(n) && tr.GetObject(dict.GetAt(n), OpenMode.ForWrite) is Layout l) l.TabOrder = tab++;
            foreach (var l in others.OrderBy(l => l.TabOrder)) { l.UpgradeOpen(); l.TabOrder = tab++; }
            tr.Commit();
        }
        catch (Exception ex) { log.Add($"rendi i layout-eve nuk u vendos ({ex.Message})."); }
    }

    /// <summary>PDF, letër ISO e plotë sipas formatit, mm, shkalla 1:1.</summary>
    static void PageSetup(Layout lay, SheetFormat f)
    {
        var v = PlotSettingsValidator.Current;
        var s = new PlotSettings(lay.ModelType);
        s.CopyFrom(lay);
        v.SetPlotConfigurationName(s, Device, null);
        v.RefreshLists(s);
        var media = v.GetCanonicalMediaNameList(s).Cast<string>().ToList();
        double a = Math.Min(f.W, f.H), b = Math.Max(f.W, f.H);
        string want = $"{a:0.00}_x_{b:0.00}_MM";
        var m = media.FirstOrDefault(x => x.Contains("full_bleed", StringComparison.OrdinalIgnoreCase) && x.Contains(want))
                ?? media.FirstOrDefault(x => x.Contains(want));
        if (m is null) throw new InvalidOperationException($"letra {want} mungon te {Device}");
        v.SetCanonicalMediaName(s, m);
        v.SetPlotPaperUnits(s, PlotPaperUnit.Millimeters);
        v.SetPlotType(s, Autodesk.AutoCAD.DatabaseServices.PlotType.Layout);
        v.SetUseStandardScale(s, true);
        v.SetStdScaleType(s, StdScaleType.StdScale1To1);
        v.SetPlotRotation(s, f.W > f.H ? PlotRotation.Degrees090 : PlotRotation.Degrees000);
        v.SetPlotOrigin(s, new Point2d(0, 0));
        lay.CopyFrom(s);
    }
}
