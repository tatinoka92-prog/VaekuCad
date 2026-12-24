using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.GraphicsInterface;
using Vk.Core.Drawing;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace Vk.Cad;

/// <summary>Stilet VAEKU në vizatim: shtresat, tipet e vijave, stilet e tekstit dhe të kuotave.</summary>
public static class CadStyles
{
    public const string TextStyle = "VK";
    public const string TextStyleBold = "VK-B";
    public const string RegApp = "VAEKU";

    public static void Ensure(Database db, Transaction tr)
    {
        EnsureRegApp(db, tr);
        foreach (var lt in new[] { "CENTER", "HIDDEN", "DASHED" }) EnsureLinetype(db, tr, lt);
        EnsureTextStyle(db, tr, TextStyle, false);
        EnsureTextStyle(db, tr, TextStyleBold, true);
        foreach (var d in Layers.All) EnsureLayer(db, tr, d);
    }

    static void EnsureRegApp(Database db, Transaction tr)
    {
        var rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
        if (rat.Has(RegApp)) return;
        rat.UpgradeOpen();
        var r = new RegAppTableRecord { Name = RegApp };
        rat.Add(r); tr.AddNewlyCreatedDBObject(r, true);
    }

    static void EnsureLinetype(Database db, Transaction tr, string name)
    {
        var lt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
        if (lt.Has(name)) return;
        try { db.LoadLineTypeFile(name, "acadiso.lin"); }
        catch { try { db.LoadLineTypeFile(name, "acad.lin"); } catch { /* mbetet Continuous */ } }
    }

    static void EnsureTextStyle(Database db, Transaction tr, string name, bool bold)
    {
        var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
        if (tst.Has(name)) return;
        tst.UpgradeOpen();
        var ts = new TextStyleTableRecord { Name = name, Font = new FontDescriptor("Arial", bold, false, 0, 0), XScale = 1.0 };
        tst.Add(ts); tr.AddNewlyCreatedDBObject(ts, true);
    }

    static void EnsureLayer(Database db, Transaction tr, Layers.Def d)
    {
        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        LayerTableRecord l;
        if (lt.Has(d.Name)) l = (LayerTableRecord)tr.GetObject(lt[d.Name], OpenMode.ForWrite);
        else
        {
            lt.UpgradeOpen();
            l = new LayerTableRecord { Name = d.Name };
            lt.Add(l); tr.AddNewlyCreatedDBObject(l, true);
        }
        // e zeza → ACI 7 (e bardhë në ekran të errët); të tjerat me ngjyrë të vërtetë (hekuri 133,0,0 si te Union Bank)
        l.Color = d.R == 0 && d.G == 0 && d.B == 0
            ? Color.FromColorIndex(ColorMethod.ByAci, d.Aci)
            : Color.FromRgb(d.R, d.G, d.B);
        l.LineWeight = Lw(d.Lw);
        var ltt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
        if (d.Ltype != "Continuous" && ltt.Has(d.Ltype)) l.LinetypeObjectId = ltt[d.Ltype];
    }

    public static LineWeight Lw(double mm) => mm switch
    {
        <= 0 => LineWeight.LineWeight000,
        <= 0.13 => LineWeight.LineWeight013,
        <= 0.18 => LineWeight.LineWeight018,
        <= 0.25 => LineWeight.LineWeight025,
        <= 0.30 => LineWeight.LineWeight030,
        <= 0.35 => LineWeight.LineWeight035,
        <= 0.50 => LineWeight.LineWeight050,
        <= 0.70 => LineWeight.LineWeight070,
        _ => LineWeight.LineWeight100,
    };

    /// <summary>
    /// Stili i kuotave për shkallën 1:s, vizatim në mm letre: DIMLFAC = s/10 → vlerat në cm,
    /// shigjeta të pjerrëta (si Revit), teksti mbi vijë.
    /// </summary>
    public static ObjectId DimStyle(Database db, Transaction tr, double scale, double textH = 1.8)
    {
        string name = $"VK-1-{scale:0.##}" + (Math.Abs(textH - 1.8) < 0.005 ? "" : $"-H{textH:0.##}");
        var dst = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead);
        if (dst.Has(name)) return dst[name];
        var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
        var r = new DimStyleTableRecord
        {
            Name = name,
            Dimscale = 1.0,
            Dimlfac = scale / 10.0,
            Dimdec = 0,
            Dimrnd = 0,
            Dimtxt = textH,
            Dimasz = 1.0,
            Dimexe = 1.5,
            Dimexo = 0.8,
            Dimgap = 0.6,
            Dimdli = 4.0,
            Dimtad = 1,
            Dimtih = false,
            Dimtoh = false,
            Dimzin = 8,
            Dimtix = false,
            Dimatfit = 3,
            Dimtmove = 1,
            Dimclrd = Color.FromColorIndex(ColorMethod.ByLayer, 256),
            Dimclre = Color.FromColorIndex(ColorMethod.ByLayer, 256),
            Dimclrt = Color.FromColorIndex(ColorMethod.ByLayer, 256),
            Dimlwd = LineWeight.LineWeight013,
            Dimlwe = LineWeight.LineWeight013,
        };
        if (tst.Has(TextStyle)) r.Dimtxsty = tst[TextStyle];
        var arrow = ArrowId(db, tr, "_OBLIQUE");
        if (!arrow.IsNull) { r.Dimblk = arrow; r.Dimsah = false; }
        dst.UpgradeOpen();
        var id = dst.Add(r);
        tr.AddNewlyCreatedDBObject(r, true);
        return id;
    }

    /// <summary>Krijon bllokun e shigjetës (p.sh. _OBLIQUE) nëse mungon.</summary>
    static ObjectId ArrowId(Database db, Transaction tr, string name)
    {
        var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
        if (!bt.Has(name))
        {
            try
            {
                var old = AcApp.GetSystemVariable("DIMBLK") as string;
                AcApp.SetSystemVariable("DIMBLK", name);
                AcApp.SetSystemVariable("DIMBLK", string.IsNullOrEmpty(old) ? "." : old);
            }
            catch { return ObjectId.Null; }
        }
        return bt.Has(name) ? bt[name] : ObjectId.Null;
    }
}
