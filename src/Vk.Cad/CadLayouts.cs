using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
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
        var lid = lm.CreateLayout(name);
        // inicializon layout-in (krijon viewport-in e përgjithshëm) para se të shtojmë tonin
        string prev = lm.CurrentLayout;
        lm.CurrentLayout = name;

        using var tr = db.TransactionManager.StartTransaction();
        var lay = (Layout)tr.GetObject(lid, OpenMode.ForWrite);
        try { PageSetup(lay, f); }
        catch (Exception ex) { log.Add($"{name}: faqosja e printimit nuk u vendos ({ex.Message}) – vendose me dorë."); }

        var ps = (BlockTableRecord)tr.GetObject(lay.BlockTableRecordId, OpenMode.ForWrite);
        // fshi viewport-et e krijuara automatikisht (përveç atij të letrës)
        foreach (ObjectId id in ps)
            if (tr.GetObject(id, OpenMode.ForRead) is Viewport v && v.Number != 1) { v.UpgradeOpen(); v.Erase(); }

        var vp = new Viewport
        {
            CenterPoint = new Point3d(f.W / 2, f.H / 2, 0), Width = f.W, Height = f.H, Layer = "0",
        };
        ps.AppendEntity(vp); tr.AddNewlyCreatedDBObject(vp, true);
        vp.ViewDirection = Vector3d.ZAxis;
        vp.ViewTarget = Point3d.Origin;
        vp.ViewCenter = new Point2d(origin.X + f.W / 2, origin.Y + f.H / 2);
        vp.CustomScale = 1.0;
        vp.On = true;
        vp.Locked = true;
        tr.Commit();
        lm.CurrentLayout = prev;
        return name;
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
