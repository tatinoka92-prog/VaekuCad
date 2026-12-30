using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Vk.Core;
using Vk.Core.Drawing;

namespace Vk.Cad;

/// <summary>
/// Kthen vizatimin abstrakt të Vk.Core në entitete AutoCAD (model space, mm letre 1:1).
/// Çdo entitet merr XData "VAEKU" me kodin e fletës, që rigjenerimi t'i fshijë e t'i rikrijojë.
/// </summary>
public sealed class CadRenderer
{
    readonly Database _db;
    readonly Transaction _tr;
    readonly BlockTableRecord _space;
    readonly ObjectId _ts, _tsBold;
    readonly Dictionary<(double Scale, double H), ObjectId> _dims = new();

    public CadRenderer(Database db, Transaction tr, BlockTableRecord space)
    {
        _db = db; _tr = tr; _space = space;
        var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
        _ts = tst.Has(CadStyles.TextStyle) ? tst[CadStyles.TextStyle] : db.Textstyle;
        _tsBold = tst.Has(CadStyles.TextStyleBold) ? tst[CadStyles.TextStyleBold] : _ts;
    }

    /// <summary>Elementet që nuk u vizatuan (gjeometri e pavlefshme ose gabim i AutoCAD-it): kodi i fletës dhe arsyeja.</summary>
    public List<string> Skipped { get; } = new();

    public int Draw(Vk.Core.Drawing.Drawing d, P2 origin, string tag)
    {
        int n = 0;
        foreach (var it in d.Items)
        {
            // gjeometria e pavlefshme e rrëzon AutoCAD-in (sidomos mbushjet): anashkalohet dhe shënohet
            if (PrimCheck.Problem(it) is { } why)
            {
                Skip(tag, why, it, null);
                continue;
            }
            Entity? e = null;
            try
            {
                if (DrawOne(it, origin, tag, out e)) n++;
            }
            catch (System.Exception ex)
            {
                Skip(tag, "AutoCAD e refuzoi", it, ex);
                try { if (e is { IsErased: false, ObjectId.IsNull: false }) e.Erase(); } catch { }
            }
        }
        return n;
    }

    void Skip(string tag, string why, Prim it, System.Exception? ex)
    {
        Skipped.Add($"{tag}: {why}");
        if (Skipped.Count <= 30) VkLog.Write("VIZATIMI", ex, $"{tag}: {why} – {PrimCheck.Describe(it)}");
    }

    bool DrawOne(Prim it, P2 origin, string tag, out Entity? e)
    {
        e = it is Vk.Core.Drawing.Hatch ? new Autodesk.AutoCAD.DatabaseServices.Hatch() : Make(it, origin);
        if (e is null) return false;
        if (it is Vk.Core.Drawing.Hatch) e.SetDatabaseDefaults(_db);   // te teksti do ndryshonte stilin
        e.Layer = it.Layer;
        if (it.Layer is Layers.Grid or Layers.PlanGrid) e.LinetypeScale = 0.25;
        if (it.Layer is Layers.Hidden or Layers.SteelHidden or Layers.PlanBeamEdge or Layers.PlanAssumed or Layers.PlanBlock) e.LinetypeScale = 0.3;
        if (it.Layer == Layers.Level) e.LinetypeScale = 0.25;
        _space.AppendEntity(e);
        _tr.AddNewlyCreatedDBObject(e, true);
        if (e is Autodesk.AutoCAD.DatabaseServices.Hatch h && it is Vk.Core.Drawing.Hatch vh)
        {
            // radha e rekomanduar: pas shtimit në bazë → modeli → konturi → llogaritja
            h.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
            h.Associative = false;
            // konturi i pastruar (pa pika të përsëritura); PrimCheck e ka kontrolluar që është i vlefshëm
            var loop = PrimCheck.Loop(vh.Boundary)!;
            var pts = new Point2dCollection();
            var bul = new DoubleCollection();
            foreach (var p in loop) { pts.Add(Q(p, origin)); bul.Add(0); }
            pts.Add(Q(loop[0], origin)); bul.Add(0);
            h.AppendLoop(HatchLoopTypes.External | HatchLoopTypes.Polyline, pts, bul);
            // vrimat (kolona e zbrazët): konturë e brendshme, mbushja s'i mbulon; vrimat e degjeneruara lihen jashtë
            foreach (var hole in vh.Holes)
            {
                if (PrimCheck.Loop(hole) is not { } hl) { Skip(tag, "vrimë e degjeneruar në mbushje", it, null); continue; }
                var hp = new Point2dCollection();
                var hb = new DoubleCollection();
                foreach (var p in hl) { hp.Add(Q(p, origin)); hb.Add(0); }
                hp.Add(Q(hl[0], origin)); hb.Add(0);
                h.AppendLoop(HatchLoopTypes.Default | HatchLoopTypes.Polyline, hp, hb);
            }
            h.EvaluateHatch(true);
        }
        // kodi i fletës; shenja e elementit (redaktori live) si vlerë e dytë kur ka
        e.XData = it.Ref is { Length: > 0 } rf
            ? new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, CadStyles.RegApp),
                               new TypedValue((int)DxfCode.ExtendedDataAsciiString, tag),
                               new TypedValue((int)DxfCode.ExtendedDataAsciiString, rf.Length > 250 ? rf[..250] : rf))
            : new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, CadStyles.RegApp),
                               new TypedValue((int)DxfCode.ExtendedDataAsciiString, tag));
        if (e is DBText t && (t.HorizontalMode != TextHorizontalMode.TextLeft || t.VerticalMode != TextVerticalMode.TextBase))
            t.AdjustAlignment(_db);
        return true;
    }

    static Point3d P(P2 p, P2 o) => new(p.X + o.X, p.Y + o.Y, 0);
    static Point2d Q(P2 p, P2 o) => new(p.X + o.X, p.Y + o.Y);

    Entity? Make(Prim it, P2 o)
    {
        switch (it)
        {
            case Vk.Core.Drawing.Line l:
                return new Autodesk.AutoCAD.DatabaseServices.Line(P(l.A, o), P(l.B, o));

            case PLine pl:
            {
                if (pl.Pts.Count < 2) return null;
                var p = new Polyline();
                for (int i = 0; i < pl.Pts.Count; i++) p.AddVertexAt(i, Q(pl.Pts[i], o), 0, pl.Width, pl.Width);
                p.Closed = pl.Closed;
                return p;
            }

            case Vk.Core.Drawing.Circle c when c.Fill:
            {
                // disk i mbushur = "donut" me gjerësi = rrezja
                var p = new Polyline();
                p.AddVertexAt(0, Q(c.C + new P2(-c.R / 2, 0), o), 1, c.R, c.R);
                p.AddVertexAt(1, Q(c.C + new P2(c.R / 2, 0), o), 1, c.R, c.R);
                p.Closed = true;
                return p;
            }

            case Vk.Core.Drawing.Circle c:
                return new Autodesk.AutoCAD.DatabaseServices.Circle(P(c.C, o), Vector3d.ZAxis, c.R);

            case Text t:
            {
                var x = new DBText
                {
                    TextString = PrimCheck.CleanText(t.S), Height = t.H, Rotation = t.Rot,
                    TextStyleId = t.Bold ? _tsBold : _ts, Position = P(t.At, o),
                };
                x.HorizontalMode = t.Ha switch { HA.Left => TextHorizontalMode.TextLeft, HA.Center => TextHorizontalMode.TextCenter, _ => TextHorizontalMode.TextRight };
                x.VerticalMode = t.Va switch { VA.Bottom => TextVerticalMode.TextBase, VA.Middle => TextVerticalMode.TextVerticalMid, _ => TextVerticalMode.TextTop };
                if (x.HorizontalMode != TextHorizontalMode.TextLeft || x.VerticalMode != TextVerticalMode.TextBase)
                    x.AlignmentPoint = P(t.At, o);
                return x;
            }

            case Dim dm:
            {
                if (!_dims.TryGetValue((dm.Scale, dm.TextH), out var ds)) _dims[(dm.Scale, dm.TextH)] = ds = CadStyles.DimStyle(_db, _tr, dm.Scale, dm.TextH);
                var mid = (dm.DA + dm.DB) / 2;
                var ad = new AlignedDimension(P(dm.A, o), P(dm.B, o), P(mid, o), dm.Override ?? "", ds);
                if (dm.Half) ad.Dimdec = 1;      // 67.5, jo 68: zinxhiri mblidhet sa e tëra
                // teksti jashtë shenjave (kuotat e vogla aks–faqe në plan)
                if (dm.Shift != 0 || dm.Lift != 0)
                    try { ad.TextPosition = P(dm.TextBase + dm.Up * (dm.TextH / 2), o); } catch { }
                return ad;
            }

        }
        return null;
    }

    /// <summary>Shenja e elementit (p.sh. "kolonë:C12@20") e shkruar te entiteti; null kur s'ka.</summary>
    public static string? RefOf(Entity e)
    {
        using var xd = e.GetXDataForApplication(CadStyles.RegApp);
        if (xd is null) return null;
        var v = xd.AsArray();
        return v.Length > 2 && v[2].Value is string r && r.Contains(':') ? r : null;
    }

    /// <summary>Kodi i fletës (vlera e parë e XData) ose null.</summary>
    public static string? SheetOf(Entity e)
    {
        using var xd = e.GetXDataForApplication(CadStyles.RegApp);
        if (xd is null) return null;
        var v = xd.AsArray();
        return v.Length > 1 && v[1].Value is string t ? t : null;
    }

    /// <summary>Fshin entitetet e VAEKU në hapësirë, kodi i të cilave fillon me prefiksin.</summary>
    /// <summary>Fshin vetëm fletët me këto kode (vizatimi i disa fletëve: të tjerat mbeten ku janë).</summary>
    public static int EraseCodes(Transaction tr, BlockTableRecord space, ISet<string> codes)
    {
        int n = 0;
        foreach (ObjectId id in space)
        {
            var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
            var xd = e?.GetXDataForApplication(CadStyles.RegApp);
            if (xd is null) continue;
            var vals = xd.AsArray();
            if (vals.Length > 1 && vals[1].Value is string tag && codes.Contains(tag))
            {
                e!.UpgradeOpen(); e.Erase(); n++;
            }
        }
        return n;
    }

    public static int Erase(Transaction tr, BlockTableRecord space, string prefix)
    {
        int n = 0;
        foreach (ObjectId id in space)
        {
            var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
            var xd = e?.GetXDataForApplication(CadStyles.RegApp);
            if (xd is null) continue;
            var vals = xd.AsArray();
            if (vals.Length > 1 && vals[1].Value is string tag && tag.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                e!.UpgradeOpen(); e.Erase(); n++;
            }
        }
        return n;
    }
}
