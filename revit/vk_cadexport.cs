// vk_cadexport.cs – moduli i Revit-it (për vk_loader) që eksporton modelin dhe armimin 3D
// në vk_cad.json (skema "vk-cad/1") për pluginun VAEKU të AutoCAD-it.
//
// Thirrja (revit_send_code_to_revit, modules ["vk_loader"]):
//   var c = VkLoad.Check("vk_cadexport"); if (!c.StartsWith("OK")) return c;
//   return VkLoad.Run(new[]{"vk_cadexport"}, "VkCad.Export", app, D + "\\cad\\vk_cad.json") + "";
// Me dokument në vend të UIApplication: "VkCad.ExportDoc", doc, rruga.
//
// Vetëm RevitAPI/RevitAPIUI dhe BCL: JSON-i shkruhet me dorë, pa varësi të tjera.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;

public static class VkCad
{
    const double FT = 304.8;   // këmbë → mm

    public static string Export(UIApplication app, string path) => ExportDoc(app.ActiveUIDocument.Document, path);

    public static string ExportDoc(Document doc, string path)
    {
        var w = new JW();
        int nCol = 0, nBeam = 0, nWall = 0, nSlab = 0, nRebar = 0, nStair = 0;
        var hosts = new Dictionary<long, List<Rebar>>();
        foreach (Rebar rb in new FilteredElementCollector(doc).OfClass(typeof(Rebar)))
        {
            long h = rb.GetHostId().Value;
            if (!hosts.TryGetValue(h, out var l)) hosts[h] = l = new List<Rebar>();
            l.Add(rb);
        }

        w.Obj();
        w.Str("schema", "vk-cad/1");
        w.Str("source", "revit");
        Info(doc, w);

        w.Arr("levels");
        foreach (var lv in new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.Elevation))
        { w.Obj(); w.Str("name", lv.Name); w.Num("elev", lv.Elevation * FT); w.End(); }
        w.EndArr();

        w.Arr("grids");
        foreach (var g in new FilteredElementCollector(doc).OfClass(typeof(Grid)).Cast<Grid>())
        {
            if (g.Curve is Line ln) { w.Obj(); w.Str("name", g.Name); w.P2("a", ln.GetEndPoint(0)); w.P2("b", ln.GetEndPoint(1)); w.End(); }
            else if (g.Curve is global::Autodesk.Revit.DB.Arc arc)
            {
                // aksi harkor: qendra "c", harku nga "a" te "b" kundër orës (Revit e jep sipas normales)
                var a = arc.GetEndPoint(0); var b = arc.GetEndPoint(1);
                if (arc.Normal.Z < 0) { var t = a; a = b; b = t; }
                w.Obj(); w.Str("name", g.Name); w.P2("a", a); w.P2("b", b); w.P2("c", arc.Center); w.End();
            }
        }
        w.EndArr();

        w.Arr("elements");
        // kapitelet / pllakat e trashësimit si elemente më vete (emri i tipit ose i familjes: KAPITEL, CAPITAL, DROP, TRASHESIM…)
        var caps = CapitalParts(doc);
        int nCap = 0, nProf = 0, nDoor = 0, nSlope = 0;
        // kolonat
        foreach (FamilyInstance fi in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralColumns).WhereElementIsNotElementType())
        {
            if (IsCapital(doc, fi)) continue;
            if (!(fi.Location is LocationPoint lp)) continue;
            var bb = fi.get_BoundingBox(null);
            if (bb == null) continue;
            double z0 = LevelZ(doc, fi, BuiltInParameter.FAMILY_BASE_LEVEL_PARAM, BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM, bb.Min.Z);
            double z1 = LevelZ(doc, fi, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM, BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM, bb.Max.Z);
            var (b, h) = Size(fi);
            w.Obj();
            Common(doc, fi, w, "Column");
            w.Num("b", b); w.Num("h", h);
            w.P3("p1", new XYZ(lp.Point.X, lp.Point.Y, z0));
            w.P3("p2", new XYZ(lp.Point.X, lp.Point.Y, z1));
            w.Num("angle", lp.Rotation, "0.############");
            w.Str("baseLevel", LevelName(doc, fi, BuiltInParameter.FAMILY_BASE_LEVEL_PARAM));
            w.Str("topLevel", LevelName(doc, fi, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM));
            // prerja merret nga gjeometria para bashkimeve: muri ose trau i bashkuar nuk e pret kolonën
            var solid = OwnSolid(fi, lp.Point) ?? MainSolid(fi);
            if (ProfileOf(solid, lp.Point, lp.Rotation, (z0 + z1) / 2, b, h, w)) nProf++;
            if (CapitalOf(fi, solid, lp.Point, lp.Rotation, z1 * FT, caps, w)) nCap++;
            nRebar += Bars(doc, fi.Id.Value, hosts, w);
            w.End(); nCol++;
        }
        // trarët: aksi = mesi i faqes së sipërme të trupit (vija e vendndodhjes, kur trari nuk është i zhvendosur nga ajo)
        foreach (FamilyInstance fi in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralFraming).WhereElementIsNotElementType())
        {
            if (!(fi.Location is LocationCurve lc)) continue;
            var (b, h) = Size(fi);
            w.Obj();
            Common(doc, fi, w, "Beam");
            w.Num("b", b); w.Num("h", h);
            var off = BeamOffset(fi, lc.Curve, b, h);
            w.P3("p1", lc.Curve.GetEndPoint(0) + off); w.P3("p2", lc.Curve.GetEndPoint(1) + off);
            nRebar += Bars(doc, fi.Id.Value, hosts, w);
            w.End(); nBeam++;
        }
        // muret
        foreach (Wall wl in new FilteredElementCollector(doc).OfClass(typeof(Wall)))
        {
            if (!(wl.Location is LocationCurve lc)) continue;
            var bb = wl.get_BoundingBox(null);
            if (bb == null) continue;
            w.Obj();
            Common(doc, wl, w, "Wall");
            w.Num("b", wl.Width * FT); w.Num("h", (bb.Max.Z - bb.Min.Z) * FT);
            var a = lc.Curve.GetEndPoint(0); var e = lc.Curve.GetEndPoint(1);
            w.P3("p1", new XYZ(a.X, a.Y, bb.Min.Z)); w.P3("p2", new XYZ(e.X, e.Y, bb.Min.Z));
            // muri me hark: boshti i copëzuar nga p1 te p2
            if (!(lc.Curve is Line))
            {
                w.Arr("path");
                foreach (var q in lc.Curve.Tessellate()) w.P3v(new XYZ(q.X, q.Y, bb.Min.Z));
                w.EndArr();
            }
            nDoor += Openings(doc, wl, lc.Curve, bb, w);
            nRebar += Bars(doc, wl.Id.Value, hosts, w);
            w.End(); nWall++;
        }
        // soletat dhe radieri (konturi nga skica, jo nga gjeometria e bashkuar)
        foreach (Floor fl in new FilteredElementCollector(doc).OfClass(typeof(Floor)))
        {
            if (IsCapital(doc, fl)) continue;   // pllakat e trashësimit shkojnë te kolona ("capital")
            var bb = fl.get_BoundingBox(null);
            if (bb == null) continue;
            bool found = fl.Category != null && fl.Category.Id.Value == (long)BuiltInCategory.OST_StructuralFoundation;
            w.Obj();
            Common(doc, fl, w, found ? "Foundation" : "Slab");
            double t = fl.get_Parameter(BuiltInParameter.FLOOR_ATTR_THICKNESS_PARAM)?.AsDouble() ?? (bb.Max.Z - bb.Min.Z);
            w.Num("b", t * FT);
            // soleta e pjerrët (rampa): çdo pikë e konturit me kuotën e vet, dhe pikat ku thyhet pjerrësia
            var slope = SlopedTop(fl);
            var loop = Outline(doc, fl);
            if (slope.Count > 0) { loop = WithKnees(loop, slope); nSlope++; }
            w.Arr("outline");
            foreach (var p in loop) w.P3v(new XYZ(p.X, p.Y, slope.Count > 0 ? TopZ(slope, p) : bb.Max.Z));
            w.EndArr();
            // hapjet e soletës (shahti, shkallët, vrimat): konturat e tjera të skicës
            var holes = Holes(doc, fl);
            if (holes.Count > 0)
            {
                w.Arr("holes");
                foreach (var h in holes) { w.ArrV(); foreach (var p in h) w.P3v(new XYZ(p.X, p.Y, bb.Max.Z)); w.EndArr(); }
                w.EndArr();
            }
            nRebar += Bars(doc, fl.Id.Value, hosts, w);
            w.End(); nSlab++;
        }
        // themelet si familje: koka mbi pilota, themele të veçuara (konturi nga faqja e sipërme) dhe pilotat
        // (familje "Pile/Pilotë" ose cilindrat vertikalë brenda familjes së kokës, p.sh. "Pile Cap-3 Pile")
        foreach (FamilyInstance fi in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralFoundation).WhereElementIsNotElementType())
        {
            if (IsCapital(doc, fi)) continue;
            var bb = fi.get_BoundingBox(null);
            if (bb == null) continue;
            double bx = (bb.Max.X - bb.Min.X) * FT, by = (bb.Max.Y - bb.Min.Y) * FT, hz = (bb.Max.Z - bb.Min.Z) * FT;
            var piles = Cylinders(fi);
            bool pile = PileName.IsMatch(Names(doc, fi)) && Math.Max(bx, by) < 2500 || piles.Count == 1 && piles[0].Len * FT >= 0.9 * hz;
            if (pile)
            {
                var c = piles.Count == 1 ? piles[0] : new Cyl { C = (bb.Min + bb.Max) / 2, D = Math.Min(bx, by), Top = bb.Max.Z, Bot = bb.Min.Z };
                w.Obj();
                Common(doc, fi, w, "Foundation");
                WritePile(w, c);
                nRebar += Bars(doc, fi.Id.Value, hosts, w);
                w.End(); nSlab++;
                continue;
            }
            var (loop, zTop, zBot) = TopLoop(fi, bb);
            w.Obj();
            Common(doc, fi, w, "Foundation");
            w.Num("b", (zTop - zBot) * FT);
            w.Arr("outline");
            foreach (var p in loop) w.P3v(new XYZ(p.X, p.Y, zTop));
            w.EndArr();
            nRebar += Bars(doc, fi.Id.Value, hosts, w);
            w.End(); nSlab++;
            // pilotat e familjes së kokës: elemente më vete nën kokë
            int k = 0;
            foreach (var c in piles.Where(q => q.Top <= zBot + 500 / FT && q.Len * FT > 2000))
            {
                w.Obj();
                w.Str("id", fi.Id.Value.ToString(CultureInfo.InvariantCulture) + "-P" + (++k).ToString(CultureInfo.InvariantCulture));
                w.Str("cat", "Foundation");
                w.Str("mark", "");
                w.Str("type", $"PILOTA D{Math.Round(c.D * FT / 10):0}");
                WritePile(w, c);
                w.End(); nSlab++;
            }
        }
        // themelet shirit nën mure (WallFoundation, "Bearing Footing"): konturi nga faqja e sipërme; tipi merr "WallFoundation"
        // përpara emrit që VaekuCad ta njohë si shirit edhe kur emri i tipit ka "Footing"
        foreach (WallFoundation wf in new FilteredElementCollector(doc).OfClass(typeof(WallFoundation)).Cast<WallFoundation>())
        {
            var bb = wf.get_BoundingBox(null);
            if (bb == null) continue;
            var (loop, zTop, zBot) = TopLoop(wf, bb);
            if (loop.Count < 3) continue;
            w.Obj();
            w.Str("id", wf.Id.Value.ToString(CultureInfo.InvariantCulture));
            w.Str("cat", "Foundation");
            w.Str("mark", wf.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString() ?? "");
            w.Str("type", "WallFoundation " + (doc.GetElement(wf.GetTypeId())?.Name ?? ""));
            w.Num("b", (zTop - zBot) * FT);
            w.Arr("outline");
            foreach (var p in loop) w.P3v(new XYZ(p.X, p.Y, zTop));
            w.EndArr();
            nRebar += Bars(doc, wf.Id.Value, hosts, w);
            w.End(); nSlab++;
        }
        // shkallët: çdo krah dhe çdo pushim si element "Stair": rruga e ecjes p1 (poshtë) → p2 (lart), numri i ngjitjeve,
        // gjurma në plan dhe trashësia; pushimi ka steps = 0 dhe p1, p2 në kuotën e tij
        foreach (Stairs st in new FilteredElementCollector(doc).OfClass(typeof(Stairs)).Cast<Stairs>())
        {
            double zb = st.BaseElevation;
            string mark = st.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString() ?? "";
            string type = doc.GetElement(st.GetTypeId())?.Name ?? "";
            foreach (var rid in st.GetStairsRuns())
            {
                if (!(doc.GetElement(rid) is StairsRun run)) continue;
                var path0 = run.GetStairsPath().ToList();
                if (path0.Count == 0) continue;
                double z0 = zb + run.BaseElevation, z1 = zb + run.TopElevation;
                var a = path0[0].GetEndPoint(0); var b = path0[path0.Count - 1].GetEndPoint(1);
                double t = (doc.GetElement(run.GetTypeId()) as StairsRunType)?.StructuralDepth ?? 0;
                w.Obj();
                w.Str("id", rid.Value.ToString(CultureInfo.InvariantCulture)); w.Str("cat", "Stair"); w.Str("mark", mark); w.Str("type", type);
                w.Num("b", t * FT); w.Num("steps", run.ActualRisersNumber, "0");
                w.P3("p1", new XYZ(a.X, a.Y, z0)); w.P3("p2", new XYZ(b.X, b.Y, z1));
                w.Arr("outline");
                foreach (var p in LoopPts(run.GetFootprintBoundary())) w.P3v(new XYZ(p.X, p.Y, z0));
                w.EndArr();
                // krahu i lakuar (helikoidal/spirale) ose me kthesë (L me shkelës të kthyer): vija e ecjes e copëzuar, z rritet
                // njëtrajtësisht me gjatësinë; vija fillim–fund do ta nxirrte shkelësin më të ngushtë
                if (path0.Any(cv => !(cv is Line)) || Turns(path0))
                {
                    var pts = new List<XYZ>();
                    foreach (var cv in path0)
                        foreach (var q in cv.Tessellate())
                            if (pts.Count == 0 || pts[pts.Count - 1].DistanceTo(q) > 1e-6) pts.Add(q);
                    double tot = 0; for (int i = 1; i < pts.Count; i++) tot += pts[i].DistanceTo(pts[i - 1]);
                    double acc = 0;
                    w.Arr("path");
                    for (int i = 0; i < pts.Count; i++)
                    {
                        if (i > 0) acc += pts[i].DistanceTo(pts[i - 1]);
                        w.P3v(new XYZ(pts[i].X, pts[i].Y, z0 + (tot > 0 ? (z1 - z0) * acc / tot : 0)));
                    }
                    w.EndArr();
                }
                w.End(); nStair++;
            }
            foreach (var lid in st.GetStairsLandings())
            {
                if (!(doc.GetElement(lid) is StairsLanding ld)) continue;
                double z = zb + ld.BaseElevation;
                var fp = LoopPts(ld.GetFootprintBoundary());
                if (fp.Count < 3) continue;
                double x0 = fp.Min(p => p.X), x1 = fp.Max(p => p.X), ym = fp.Average(p => p.Y);
                w.Obj();
                w.Str("id", lid.Value.ToString(CultureInfo.InvariantCulture)); w.Str("cat", "Stair"); w.Str("mark", mark); w.Str("type", type);
                w.Num("b", ld.Thickness * FT); w.Num("steps", 0, "0");
                w.P3("p1", new XYZ(x0, ym, z)); w.P3("p2", new XYZ(x1, ym, z));
                w.Arr("outline");
                foreach (var p in fp) w.P3v(new XYZ(p.X, p.Y, z));
                w.EndArr();
                w.End(); nStair++;
            }
        }
        w.EndArr();
        w.End();

        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, w.ToString(), new UTF8Encoding(false));
        return $"OK vk_cad.json: {nCol} kolona ({nProf} me profil jo-drejtkëndësh, {nCap} me kapitel), {nBeam} trarë, {nWall} mure ({nDoor} hapje), {nSlab} soleta/themele ({nSlope} të pjerrëta), {nStair} krahë/pushime shkallësh, {nRebar} bashkësi shufrash → {path}";
    }

    static void Info(Document doc, JW w)
    {
        var pi = doc.ProjectInformation;
        w.Key("info"); w.Obj();
        w.Str("name", pi?.Name ?? doc.Title);
        w.Str("doc", doc.Title);   // emri i skedarit .rvt: dosja e projektit te VAEKU struct
        w.Str("object", pi?.BuildingName ?? "");
        w.Str("location", pi?.Address ?? "");
        w.Str("investor", pi?.ClientName ?? "");
        w.Str("engineer", pi?.Author ?? "");
        w.Str("date", pi?.IssueDate ?? "");
        // klasa e betonit e projektit: më e shpeshta te kolonat, trarët dhe muret (jo emri i parë i listës së materialeve, që
        // mund të jetë betoni i varfër C12/15); çdo element ka edhe klasën e vet ("material")
        var conc = new[] { BuiltInCategory.OST_StructuralColumns, BuiltInCategory.OST_StructuralFraming, BuiltInCategory.OST_Walls, BuiltInCategory.OST_Floors }
            .SelectMany(c => new FilteredElementCollector(doc).OfCategory(c).WhereElementIsNotElementType()).Select(e => ConcreteOf(doc, e)).Where(c => c.Length > 0)
            .GroupBy(c => c).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
        if (conc != null) w.Str("concrete", conc);
        w.End();
    }

    static void Common(Document doc, Element e, JW w, string cat)
    {
        w.Str("id", e.Id.Value.ToString(CultureInfo.InvariantCulture));
        w.Str("cat", cat);
        w.Str("mark", e.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString() ?? "");
        var t = doc.GetElement(e.GetTypeId());
        w.Str("type", t?.Name ?? "");
        var c = ConcreteOf(doc, e);
        if (c.Length > 0) w.Str("material", c);
    }

    static readonly System.Text.RegularExpressions.Regex Class = new System.Text.RegularExpressions.Regex(@"C\s?(\d{2,3})\s?/\s?(\d{2,3})");

    /// <summary>Klasa e betonit të elementit ("C35/45") nga materiali strukturor, shtresa mbajtëse e tipit ose materialet e gjeometrisë.</summary>
    static string ConcreteOf(Document doc, Element e)
    {
        string Of(ElementId id)
        {
            if (id == null || id == ElementId.InvalidElementId || !(doc.GetElement(id) is Material m)) return "";
            var x = Class.Match(m.Name ?? "");
            return x.Success ? $"C{x.Groups[1].Value}/{x.Groups[2].Value}" : "";
        }
        try
        {
            string c = e is FamilyInstance fi ? Of(fi.StructuralMaterialId) : "";
            if (c.Length > 0) return c;
            if (doc.GetElement(e.GetTypeId()) is HostObjAttributes ht && ht.GetCompoundStructure() is CompoundStructure cs)
            {
                int k = cs.StructuralMaterialIndex;
                if (k >= 0 && k < cs.LayerCount && (c = Of(cs.GetMaterialId(k))).Length > 0) return c;
                foreach (var ly in cs.GetLayers().OrderByDescending(l => l.Width)) if ((c = Of(ly.MaterialId)).Length > 0) return c;
            }
            foreach (var id in e.GetMaterialIds(false)) if ((c = Of(id)).Length > 0) return c;
        }
        catch (Exception) { }
        return "";
    }

    static (double b, double h) Size(FamilyInstance fi)
    {
        double P(Element e, params string[] names)
        {
            foreach (var n in names)
            {
                var p = e?.LookupParameter(n);
                if (p != null && p.StorageType == StorageType.Double && p.AsDouble() > 0) return p.AsDouble() * FT;
            }
            return 0;
        }
        var sym = fi.Symbol;
        double b = P(fi, "b", "Width") ; if (b <= 0) b = P(sym, "b", "Width", "B");
        double h = P(fi, "h", "Depth", "Height"); if (h <= 0) h = P(sym, "h", "Depth", "Height", "H");
        double d = P(fi, "d", "Diameter"); if (d <= 0) d = P(sym, "d", "Diameter", "D");
        if (b <= 0 && h <= 0 && d > 0) b = h = d;
        return (b, h);
    }

    static double LevelZ(Document doc, Element e, BuiltInParameter lvl, BuiltInParameter off, double fallback)
    {
        var lp = e.get_Parameter(lvl);
        if (lp == null || lp.AsElementId() == ElementId.InvalidElementId) return fallback;
        var l = doc.GetElement(lp.AsElementId()) as Level;
        if (l == null) return fallback;
        return l.Elevation + (e.get_Parameter(off)?.AsDouble() ?? 0);
    }

    static string LevelName(Document doc, Element e, BuiltInParameter lvl)
    {
        var lp = e.get_Parameter(lvl);
        return lp == null ? "" : (doc.GetElement(lp.AsElementId()) as Level)?.Name ?? "";
    }

    /// <summary>Kulmet e një CurveLoop (harqet të copëzuara), pa pikën e fundit të përsëritur.</summary>
    static List<XYZ> LoopPts(CurveLoop loop)
    {
        var pts = new List<XYZ>();
        if (loop == null) return pts;
        foreach (Curve c in loop)
        {
            var tp = c.Tessellate();
            for (int i = 0; i < tp.Count - 1; i++)
                if (pts.Count == 0 || pts[pts.Count - 1].DistanceTo(tp[i]) > 1e-4) pts.Add(tp[i]);
        }
        return pts;
    }

    /// <summary>Vija e ecjes ndryshon drejtim (krahë në L me shkelës të kthyer).</summary>
    static bool Turns(List<Curve> path)
    {
        XYZ d0 = null;
        foreach (var cv in path)
        {
            var d = cv.GetEndPoint(1) - cv.GetEndPoint(0);
            if (d.GetLength() < 1e-3) continue;
            d = d.Normalize();
            if (d0 != null && d0.DotProduct(d) < 0.995) return true;
            d0 = d;
        }
        return false;
    }

    // ---------------- hapjet e murit ----------------

    /// <summary>
    /// "openings" e murit: dyert, dritaret, hapjet dhe vrimat e skicës. Largësia matet gjatë boshtit nga p1 (te harku sipas lakimit),
    /// lartësitë nga baza e murit.
    /// </summary>
    static int Openings(Document doc, Wall wl, Curve axis, BoundingBoxXYZ bb, JW w)
    {
        double len = axis.Length * FT, zb = bb.Min.Z, hw = (bb.Max.Z - bb.Min.Z) * FT;
        var res = new List<(double U0, double U1, double Z0, double Z1)>();
        double U(XYZ p)
        {
            var o = axis.GetEndPoint(0);
            var r = axis.Project(new XYZ(p.X, p.Y, o.Z));
            if (r == null) return 0;
            double t = r.Parameter - axis.GetEndParameter(0);
            return (axis is global::Autodesk.Revit.DB.Arc a ? t * a.Radius : t) * FT;
        }
        void Add(double u0, double u1, double z0, double z1)
        {
            u0 = Math.Max(0, u0); u1 = Math.Min(len, u1); z0 = Math.Max(0, z0); z1 = Math.Min(hw, z1);
            if (u1 - u0 < 200 || z1 - z0 < 200 || z0 < 50 && z1 > hw - 50) return;   // hapja në gjithë lartësinë nuk është derë
            if (res.Any(q => Math.Abs(q.U0 - u0) < 20 && Math.Abs(q.Z0 - z0) < 20 && Math.Abs(q.Z1 - z1) < 20)) return;
            res.Add((u0, u1, z0, z1));
        }
        void Box(IEnumerable<XYZ> pts)
        {
            var l = pts.ToList();
            if (l.Count < 2) return;
            var us = l.Select(U).ToList();
            Add(us.Min(), us.Max(), (l.Min(p => p.Z) - zb) * FT, (l.Max(p => p.Z) - zb) * FT);
        }
        foreach (var id in wl.FindInserts(true, false, false, true))
        {
            try
            {
                var e = doc.GetElement(id);
                if (e is Opening op) { Box(op.IsRectBoundary ? op.BoundaryRect : op.BoundaryCurves.Cast<Curve>().SelectMany(c => c.Tessellate())); continue; }
                if (!(e is FamilyInstance fi) || !(fi.Location is LocationPoint lp)) continue;
                double P(params BuiltInParameter[] ps)
                {
                    foreach (var p in ps)
                        foreach (var x in new Element[] { fi, fi.Symbol })
                            if (x?.get_Parameter(p) is Parameter q && q.StorageType == StorageType.Double && q.AsDouble() > 0) return q.AsDouble() * FT;
                    return 0;
                }
                double b = P(BuiltInParameter.FAMILY_ROUGH_WIDTH_PARAM, BuiltInParameter.DOOR_WIDTH, BuiltInParameter.WINDOW_WIDTH, BuiltInParameter.FAMILY_WIDTH_PARAM);
                double h = P(BuiltInParameter.FAMILY_ROUGH_HEIGHT_PARAM, BuiltInParameter.DOOR_HEIGHT, BuiltInParameter.WINDOW_HEIGHT, BuiltInParameter.FAMILY_HEIGHT_PARAM);
                if (b <= 0 || h <= 0) continue;
                double sill = fi.get_Parameter(BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM)?.AsDouble() ?? 0;
                double z0 = ((doc.GetElement(fi.LevelId) as Level)?.Elevation + sill ?? lp.Point.Z) - zb, u = U(lp.Point);
                Add(u - b / 2, u + b / 2, z0 * FT, z0 * FT + h);
            }
            catch (Exception) { /* futja pa gjeometri: kaloje */ }
        }
        // muri me profil të redaktuar: vrimat e skicës
        if (doc.GetElement(wl.SketchId) is Sketch sk && sk.Profile.Size > 1)
        {
            var loops = sk.Profile.Cast<CurveArray>().Select(ca => ca.Cast<Curve>().SelectMany(c => c.Tessellate()).ToList()).Where(l => l.Count > 3)
                .OrderByDescending(l => { var us = l.Select(U).ToList(); return (us.Max() - us.Min()) * (l.Max(p => p.Z) - l.Min(p => p.Z)); });
            foreach (var l in loops.Skip(1)) Box(l);
        }
        if (res.Count == 0) return 0;
        double R5(double v) => Math.Round(v / 5) * 5;
        w.Arr("openings");
        foreach (var q in res.OrderBy(q => q.U0))
        {
            bool door = q.Z0 < 100;
            w.Obj(); w.Num("offset", R5(q.U0)); w.Num("width", R5(q.U1 - q.U0)); w.Num("sill", door ? 0 : R5(q.Z0)); w.Num("head", R5(q.Z1)); w.Str("kind", door ? "derë" : "dritare"); w.End();
        }
        w.EndArr();
        return res.Count;
    }

    // ---------------- soletat e pjerrëta ----------------

    /// <summary>Trekëndëshat e faqes së sipërme kur soleta është e pjerrët (≥ 1 cm ndryshim kuote); bosh kur është e rrafshët.</summary>
    static List<XYZ[]> SlopedTop(Floor fl)
    {
        var res = new List<XYZ[]>();
        try
        {
            foreach (var rf in HostObjectUtils.GetTopFaces(fl))
            {
                if (!(fl.GetGeometryObjectFromReference(rf) is Face f)) continue;
                var m = f.Triangulate();
                for (int i = 0; i < m.NumTriangles; i++) { var t = m.get_Triangle(i); res.Add(new[] { t.get_Vertex(0), t.get_Vertex(1), t.get_Vertex(2) }); }
            }
        }
        catch (Exception) { return new List<XYZ[]>(); }
        if (res.Count == 0) return res;
        double z0 = res.Min(t => t.Min(p => p.Z)), z1 = res.Max(t => t.Max(p => p.Z));
        if ((z1 - z0) * FT < 10) res.Clear();
        return res;
    }

    /// <summary>Kuota e faqes së sipërme te pika (në plan): nga trekëndëshi që e përmban, ose nga ai më i afërti kur pika bie te buza.</summary>
    static double TopZ(List<XYZ[]> tris, XYZ p)
    {
        double best = double.MaxValue, z = 0;
        foreach (var t in tris)
        {
            double x1 = t[1].X - t[0].X, y1 = t[1].Y - t[0].Y, x2 = t[2].X - t[0].X, y2 = t[2].Y - t[0].Y, det = x1 * y2 - x2 * y1;
            if (Math.Abs(det) < 1e-9) continue;
            double px = p.X - t[0].X, py = p.Y - t[0].Y, u = (px * y2 - x2 * py) / det, v = (x1 * py - px * y1) / det;
            double cu = Math.Max(0, Math.Min(1, u)), cv = Math.Max(0, Math.Min(1 - cu, v));   // pika më e afërt brenda trekëndëshit
            double qx = cu * x1 + cv * x2 - px, qy = cu * y1 + cv * y2 - py, d = qx * qx + qy * qy;
            if (d >= best) continue;
            best = d; z = t[0].Z + cu * (t[1].Z - t[0].Z) + cv * (t[2].Z - t[0].Z);
        }
        return z;
    }

    /// <summary>Konturi me pikat ku thyhet pjerrësia mbi brinjët e tij (kalimet e rampës), që skica nuk i ka.</summary>
    static List<XYZ> WithKnees(List<XYZ> loop, List<XYZ[]> tris)
    {
        var res = new List<XYZ>(); var top = tris.SelectMany(t => t).ToList();
        for (int i = 0; i < loop.Count; i++)
        {
            XYZ a = loop[i], b = loop[(i + 1) % loop.Count], d = new XYZ(b.X - a.X, b.Y - a.Y, 0);
            double l = d.GetLength();
            res.Add(a);
            if (l * FT < 100) continue;
            d = d / l;
            var on = top.Select(q => (S: (q.X - a.X) * d.X + (q.Y - a.Y) * d.Y, W: Math.Abs((q.Y - a.Y) * d.X - (q.X - a.X) * d.Y), Q: q))
                        .Where(q => q.W * FT < 5 && q.S * FT > 50 && (l - q.S) * FT > 50).OrderBy(q => q.S).ToList();
            double za = TopZ(tris, a), zb = TopZ(tris, b), last = 0;
            foreach (var q in on)
            {
                if ((q.S - last) * FT < 50 || Math.Abs(q.Q.Z - (za + (zb - za) * q.S / l)) * FT < 3) continue;   // në vijë me skajet: nuk është thyerje
                res.Add(new XYZ(a.X + d.X * q.S, a.Y + d.Y * q.S, 0)); last = q.S;
            }
        }
        return res;
    }

    /// <summary>Sipërfaqja e konturit në plan: i jashtmi është ai me sipërfaqen më të madhe (një hapje me shumë kthesa mund të ketë perimetër më të gjatë).</summary>
    static double AreaXY(List<XYZ> p)
    {
        double a = 0;
        for (int i = 0; i < p.Count; i++) { var q = p[(i + 1) % p.Count]; a += p[i].X * q.Y - q.X * p[i].Y; }
        return Math.Abs(a) / 2;
    }

    /// <summary>Konturat e brendshme të skicës (hapjet), pa konturin më të madh.</summary>
    static List<List<XYZ>> Holes(Document doc, Floor fl)
    {
        var res = new List<List<XYZ>>();
        if (!(doc.GetElement(fl.SketchId) is Sketch sk) || sk.Profile.Size < 2) return res;
        var loops = new List<(double L, List<XYZ> P)>();
        foreach (CurveArray ca in sk.Profile)
        {
            var pts = new List<XYZ>();
            foreach (Curve c in ca)
            {
                var tp = c.Tessellate();
                for (int i = 0; i < tp.Count - 1; i++) pts.Add(tp[i]);
            }
            if (pts.Count >= 3) loops.Add((AreaXY(pts), pts));
        }
        foreach (var x in loops.OrderByDescending(q => q.L).Skip(1)) res.Add(x.P);
        return res;
    }

    static List<XYZ> Outline(Document doc, Floor fl)
    {
        var res = new List<XYZ>();
        if (doc.GetElement(fl.SketchId) is Sketch sk && sk.Profile.Size > 0)
        {
            // konturi më i madh (jashtëm)
            double best = 0;
            foreach (CurveArray ca in sk.Profile)
            {
                var pts = new List<XYZ>();
                foreach (Curve c in ca)
                {
                    var tp = c.Tessellate();
                    for (int i = 0; i < tp.Count - 1; i++) pts.Add(tp[i]);   // pika e fundit = fillimi i tjetrës
                }
                double a = AreaXY(pts);
                if (a > best) { best = a; res = pts; }
            }
        }
        if (res.Count < 3)
        {
            var bb = fl.get_BoundingBox(null);
            res.Add(new XYZ(bb.Min.X, bb.Min.Y, 0)); res.Add(new XYZ(bb.Max.X, bb.Min.Y, 0));
            res.Add(new XYZ(bb.Max.X, bb.Max.Y, 0)); res.Add(new XYZ(bb.Min.X, bb.Max.Y, 0));
        }
        return res;
    }

    // ---------------- profili dhe kapiteli i kolonës ----------------

    static readonly System.Text.RegularExpressions.Regex CapName =
        new System.Text.RegularExpressions.Regex(@"KAPITE|CAPITE|CAPITAL|DROP|TRASH|PLLAK[EË]\s*TRASH", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static readonly System.Text.RegularExpressions.Regex DropName =
        new System.Text.RegularExpressions.Regex(@"DROP|TRASH|PLLAK", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static readonly System.Text.RegularExpressions.Regex RoundName =
        new System.Text.RegularExpressions.Regex(@"RRETH|ROUND|CIRC|KON|CON", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    static string Names(Document doc, Element e)
    {
        var t = doc.GetElement(e.GetTypeId()) as ElementType;
        return (t?.FamilyName ?? "") + " " + (t?.Name ?? "") + " " + (e.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.AsString() ?? "");
    }

    static bool IsCapital(Document doc, Element e) => CapName.IsMatch(Names(doc, e));

    static readonly System.Text.RegularExpressions.Regex PileName =
        new(@"PILOT|\bPILE\b|\bPILES\b|\bPAL[IO]\b|MIKROPILOT|MICROPIL", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    sealed class Cyl { public XYZ C; public double D, Top, Bot; public double Len => Top - Bot; }

    /// <summary>Cilindrat vertikalë të gjeometrisë (pilotat): qendra, diametri dhe kuotat (në këmbë).</summary>
    static List<Cyl> Cylinders(Element e)
    {
        var res = new List<Cyl>();
        void Walk(GeometryElement ge)
        {
            if (ge == null) return;
            foreach (var o in ge)
            {
                if (o is Solid so && so.Volume > 1e-6)
                    foreach (Face f in so.Faces)
                    {
                        if (!(f is CylindricalFace cf) || Math.Abs(cf.Axis.Z) < 0.99) continue;
                        double r = cf.get_Radius(0).GetLength();
                        double top = double.MinValue, bot = double.MaxValue;
                        foreach (EdgeArray ea in f.EdgeLoops)
                            foreach (Edge ed in ea)
                                foreach (var p in ed.Tessellate()) { top = Math.Max(top, p.Z); bot = Math.Min(bot, p.Z); }
                        var c = new XYZ(cf.Origin.X, cf.Origin.Y, 0);
                        var hit = res.FirstOrDefault(q => q.C.DistanceTo(c) < 50 / FT);
                        if (hit == null) res.Add(new Cyl { C = c, D = 2 * r, Top = top, Bot = bot });
                        else { hit.Top = Math.Max(hit.Top, top); hit.Bot = Math.Min(hit.Bot, bot); }
                    }
                else if (o is GeometryInstance gi) Walk(gi.GetInstanceGeometry());
            }
        }
        try { Walk(e.get_Geometry(new Options { DetailLevel = ViewDetailLevel.Fine })); } catch (Exception) { }
        return res;
    }

    static void WritePile(JW w, Cyl c)
    {
        w.Num("b", c.D * FT); w.Num("h", c.D * FT);
        w.P3("p1", new XYZ(c.C.X, c.C.Y, c.Bot)); w.P3("p2", new XYZ(c.C.X, c.C.Y, c.Top));
    }

    /// <summary>
    /// Konturi i themelit-familje: laku i jashtëm i faqes horizontale më të lartë (koka, themeli), kuota e saj
    /// dhe kuota e faqes së poshtme më të madhe; kutia kur gjeometria nuk lexohet.
    /// </summary>
    static (List<XYZ> Loop, double ZTop, double ZBot) TopLoop(Element e, BoundingBoxXYZ bb)
    {
        PlanarFace top = null, bot = null;
        void Walk(GeometryElement ge)
        {
            if (ge == null) return;
            foreach (var o in ge)
            {
                if (o is Solid so && so.Volume > 1e-6)
                    foreach (Face f in so.Faces)
                    {
                        if (!(f is PlanarFace pf)) continue;
                        if (pf.FaceNormal.Z > 0.99 && (top == null || pf.Origin.Z > top.Origin.Z + 1e-3 || Math.Abs(pf.Origin.Z - top.Origin.Z) < 1e-3 && pf.Area > top.Area)) top = pf;
                        if (pf.FaceNormal.Z < -0.99 && (bot == null || pf.Area > bot.Area)) bot = pf;
                    }
                else if (o is GeometryInstance gi) Walk(gi.GetInstanceGeometry());
            }
        }
        try { Walk(e.get_Geometry(new Options { DetailLevel = ViewDetailLevel.Fine })); } catch (Exception) { }
        var loop = new List<XYZ>();
        if (top != null)
        {
            double best = 0;
            foreach (EdgeArray ea in top.EdgeLoops)
            {
                var pts = new List<XYZ>();
                foreach (Edge ed in ea)
                {
                    var tp = ed.Tessellate();
                    for (int i = 0; i < tp.Count - 1; i++) pts.Add(tp[i]);
                }
                double a = AreaXY(pts);
                if (a > best) { best = a; loop = pts; }
            }
        }
        if (loop.Count < 3)
        {
            loop.Clear();
            loop.Add(new XYZ(bb.Min.X, bb.Min.Y, 0)); loop.Add(new XYZ(bb.Max.X, bb.Min.Y, 0));
            loop.Add(new XYZ(bb.Max.X, bb.Max.Y, 0)); loop.Add(new XYZ(bb.Min.X, bb.Max.Y, 0));
        }
        double zt = top?.Origin.Z ?? bb.Max.Z, zb = bot?.Origin.Z ?? bb.Min.Z;
        return (loop, zt, zb);
    }

    sealed class CapPart { public BoundingBoxXYZ Bb; public bool Drop, Round; public string Name; public Solid Solid; }

    static List<CapPart> CapitalParts(Document doc)
    {
        var res = new List<CapPart>();
        var cats = new List<BuiltInCategory> { BuiltInCategory.OST_StructuralColumns, BuiltInCategory.OST_GenericModel, BuiltInCategory.OST_Floors, BuiltInCategory.OST_StructuralFoundation };
        foreach (var e in new FilteredElementCollector(doc).WherePasses(new ElementMulticategoryFilter(cats)).WhereElementIsNotElementType())
        {
            var nm = Names(doc, e);
            if (!CapName.IsMatch(nm)) continue;
            var bb = e.get_BoundingBox(null);
            if (bb == null) continue;
            res.Add(new CapPart { Bb = bb, Drop = DropName.IsMatch(nm) && !nm.ToUpperInvariant().Contains("KAPITE"), Round = RoundName.IsMatch(nm), Name = nm.Trim(), Solid = MainSolid(e) });
        }
        return res;
    }

    /// <summary>Solidi më i madh i elementit, në koordinata globale.</summary>
    static Solid MainSolid(Element e)
    {
        Solid best = null;
        void Walk(GeometryElement ge)
        {
            if (ge == null) return;
            foreach (var o in ge)
            {
                if (o is Solid so && so.Volume > 1e-6 && (best == null || so.Volume > best.Volume)) best = so;
                else if (o is GeometryInstance gi) Walk(gi.GetInstanceGeometry());
            }
        }
        try { Walk(e.get_Geometry(new Options { DetailLevel = ViewDetailLevel.Fine })); } catch (Exception) { }
        return best;
    }

    /// <summary>
    /// Solidi i kolonës para bashkimeve dhe prerjeve nga elementet e tjera, në koordinata globale (GetOriginalGeometry e jep te
    /// koordinatat e familjes); null kur nuk lexohet ose nuk bie te kolona.
    /// </summary>
    static Solid OwnSolid(FamilyInstance fi, XYZ at)
    {
        try
        {
            var ge = fi.GetOriginalGeometry(new Options { DetailLevel = ViewDetailLevel.Fine });
            foreach (var g in new[] { ge?.GetTransformed(fi.GetTransform()), ge })
            {
                if (g == null) continue;
                var so = g.OfType<Solid>().Concat(g.OfType<GeometryInstance>().SelectMany(x => x.GetInstanceGeometry().OfType<Solid>())).Where(x => x.Volume > 1e-6).OrderByDescending(x => x.Volume).FirstOrDefault();
                if (so == null) continue;
                var c = so.ComputeCentroid();
                if (Math.Abs(c.X - at.X) < 5 && Math.Abs(c.Y - at.Y) < 5) return so;
            }
        }
        catch (Exception) { }
        return null;
    }

    /// <summary>
    /// Sa është zhvendosur trupi i trarit nga vija e vendndodhjes (y/z justification dhe offset): nga vija te mesi i faqes së sipërme.
    /// Zero kur trupi nuk lexohet ose nuk i ka përmasat e tipit.
    /// </summary>
    static XYZ BeamOffset(FamilyInstance fi, Curve axis, double b, double h)
    {
        try
        {
            XYZ p = axis.GetEndPoint(0), q = axis.GetEndPoint(1); var d = new XYZ(q.X - p.X, q.Y - p.Y, 0);
            if (!(axis is Line) || d.GetLength() < 0.3) return XYZ.Zero;
            var so = OwnSolid(fi, (p + q) / 2) ?? MainSolid(fi); if (so == null) return XYZ.Zero;
            var side = XYZ.BasisZ.CrossProduct(d.Normalize());
            var pts = so.Edges.Cast<Edge>().SelectMany(e => e.Tessellate()).ToList(); if (pts.Count == 0) return XYZ.Zero;
            double s0 = pts.Min(x => (x - p).DotProduct(side)), s1 = pts.Max(x => (x - p).DotProduct(side)), mid = (s0 + s1) / 2;
            var off = XYZ.Zero;
            if (Math.Abs((s1 - s0) * FT - b) < 5 && Math.Abs(mid) * FT > 5) off += side * mid;
            double z0 = pts.Min(x => x.Z), z1 = pts.Max(x => x.Z), dz = z1 - p.Z;
            if (Math.Abs(p.Z - q.Z) * FT < 1 && Math.Abs((z1 - z0) * FT - h) < 5 && Math.Abs(dz) * FT > 5) off += XYZ.BasisZ * dz;
            return off;
        }
        catch (Exception) { return XYZ.Zero; }
    }

    /// <summary>Prerja horizontale e solidit në kuotën z: kontura e jashtme (pikat globale) ose null.</summary>
    static List<Curve> SectionAt(Solid so, double z)
    {
        if (so == null) return null;
        try
        {
            var up = BooleanOperationsUtils.CutWithHalfSpace(so, Plane.CreateByNormalAndOrigin(XYZ.BasisZ, new XYZ(0, 0, z)));
            if (up == null) return null;
            foreach (Face f in up.Faces)
            {
                if (!(f is PlanarFace pf) || pf.FaceNormal.Z > -0.99 || Math.Abs(pf.Origin.Z - z) > 1e-3) continue;
                List<Curve> best = null; double bestA = 0;
                foreach (var loop in pf.GetEdgesAsCurveLoops())
                {
                    var cs = loop.ToList();
                    var pts = cs.SelectMany(c => c.Tessellate()).ToList();
                    double a = 0;
                    for (int i = 0; i < pts.Count; i++) { var p = pts[i]; var q = pts[(i + 1) % pts.Count]; a += p.X * q.Y - q.X * p.Y; }
                    if (Math.Abs(a) > bestA) { bestA = Math.Abs(a); best = cs; }
                }
                if (best != null) return best;
            }
        }
        catch (Exception) { }
        return null;
    }

    static (double U, double V) Local(XYZ p, XYZ o, double rot)
    {
        double dx = (p.X - o.X) * FT, dy = (p.Y - o.Y) * FT, c = Math.Cos(rot), s = Math.Sin(rot);
        return (dx * c + dy * s, -dx * s + dy * c);
    }

    /// <summary>
    /// "profile" i kolonës nga prerja në mes të lartësisë (lokale u, v në mm). Drejtkëndëshi b × h i qendërzuar
    /// nuk shkruhet (vlen parazgjedhja). Rrethi → {"kind":"Circle","d":D}; çdo formë tjetër → konturë.
    /// </summary>
    static bool ProfileOf(Solid so, XYZ o, double rot, double zMid, double b, double h, JW w)
    {
        var cs = SectionAt(so, zMid);   // zMid në këmbë (njësitë e brendshme)
        if (cs == null || cs.Count == 0) return false;
        if (cs.All(c => c is global::Autodesk.Revit.DB.Arc) && cs.Cast<global::Autodesk.Revit.DB.Arc>().All(a => a.Center.DistanceTo(((global::Autodesk.Revit.DB.Arc)cs[0]).Center) < 1e-3 && Math.Abs(a.Radius - ((global::Autodesk.Revit.DB.Arc)cs[0]).Radius) < 1e-3))
        {
            var a0 = (global::Autodesk.Revit.DB.Arc)cs[0];
            var (cu, cv) = Local(a0.Center, o, rot);
            if (Math.Abs(cu) > 1 || Math.Abs(cv) > 1) return WriteOutline(cs, o, rot, w);   // rreth jashtë qendre: si konturë
            w.Key("profile"); w.Obj(); w.Str("kind", "Circle"); w.Num("d", 2 * a0.Radius * FT); w.End();
            return true;
        }
        if (cs.Count == 4 && cs.All(c => c is Line))
        {
            var uv = cs.Select(c => Local(c.GetEndPoint(0), o, rot)).ToList();
            double u0 = uv.Min(q => q.U), u1 = uv.Max(q => q.U), v0 = uv.Min(q => q.V), v1 = uv.Max(q => q.V);
            bool axis = uv.All(q => (Math.Abs(q.U - u0) < 1 || Math.Abs(q.U - u1) < 1) && (Math.Abs(q.V - v0) < 1 || Math.Abs(q.V - v1) < 1));
            if (axis && Math.Abs(u1 - u0 - b) < 2 && Math.Abs(v1 - v0 - h) < 2 && Math.Abs(u0 + u1) < 2 && Math.Abs(v0 + v1) < 2) return false;
        }
        return WriteOutline(cs, o, rot, w);
    }

    static bool WriteOutline(List<Curve> cs, XYZ o, double rot, JW w)
    {
        w.Key("profile"); w.Obj(); w.Str("kind", "Polygon");
        w.Arr("outline");
        foreach (var c in cs)
        {
            var tp = c is Line ? new List<XYZ> { c.GetEndPoint(0) } : c.Tessellate().Take(c.Tessellate().Count - 1).ToList();
            foreach (var p in tp) { var (u, v) = Local(p, o, rot); w.P2v(u, v); }
        }
        w.EndArr(); w.End();
        return true;
    }

    /// <summary>
    /// "capital" i kolonës: (1) pjesët KAPITEL/DROP që mbulojnë qendrën e kolonës dhe mbarojnë afër majës së saj,
    /// (2) koka e zgjeruar brenda vetë familjes së kolonës (solidi më i gjerë se prerja në mes).
    /// </summary>
    static bool CapitalOf(FamilyInstance fi, Solid so, XYZ o, double rot, double z1, List<CapPart> caps, JW w)   // z1 në mm
    {
        double hb = 0, hh = 0, depth = 0, db = 0, dh = 0, dt = 0; bool round = false; var src = new List<string>();
        (double B, double H) Ext(BoundingBoxXYZ bb)
        {
            var cn = new[] { bb.Min, new XYZ(bb.Max.X, bb.Min.Y, 0), bb.Max, new XYZ(bb.Min.X, bb.Max.Y, 0) }.Select(p => Local(p, o, rot)).ToList();
            return (cn.Max(q => q.U) - cn.Min(q => q.U), cn.Max(q => q.V) - cn.Min(q => q.V));
        }
        foreach (var cp in caps)
        {
            var bb = cp.Bb;
            if (o.X < bb.Min.X || o.X > bb.Max.X || o.Y < bb.Min.Y || o.Y > bb.Max.Y) continue;
            double top = bb.Max.Z * FT, bot = bb.Min.Z * FT;
            if (top > z1 + 50 || top < z1 - 2500) continue;
            var (eb, eh) = Ext(bb);
            if (cp.Drop) { db = eb; dh = eh; dt = top - bot; }
            else { hb = eb; hh = eh; depth = top - bot; round |= cp.Round; }
            src.Add(cp.Name);
        }
        // koka brenda familjes: pikat e solidit jashtë prerjes në mes
        if (depth <= 0 && so != null)
        {
            var mid = SectionAt(so, (so.GetBoundingBox().Transform.OfPoint(so.GetBoundingBox().Min).Z + so.GetBoundingBox().Transform.OfPoint(so.GetBoundingBox().Max).Z) / 2);
            if (mid != null)
            {
                var sh = mid.SelectMany(c => c.Tessellate()).Select(p => Local(p, o, rot)).ToList();
                double su0 = sh.Min(q => q.U), su1 = sh.Max(q => q.U), sv0 = sh.Min(q => q.V), sv1 = sh.Max(q => q.V);
                var outside = new List<(double U, double V, double Z)>();
                foreach (Edge e in so.Edges)
                    foreach (var p in e.Tessellate())
                    {
                        var (u, v) = Local(p, o, rot);
                        if (u < su0 - 20 || u > su1 + 20 || v < sv0 - 20 || v > sv1 + 20) outside.Add((u, v, p.Z * FT));
                    }
                if (outside.Count > 0)
                {
                    double zt = outside.Max(q => q.Z), zb = outside.Min(q => q.Z);
                    hb = outside.Max(q => q.U) - outside.Min(q => q.U); hh = outside.Max(q => q.V) - outside.Min(q => q.V);
                    depth = zt - zb; round = mid.All(c => c is global::Autodesk.Revit.DB.Arc);
                    src.Add("koka e familjes (kontrollo)");
                }
            }
        }
        if (depth <= 0 && dt <= 0) return false;
        w.Key("capital"); w.Obj();
        w.Str("kind", depth > 0 && dt > 0 ? "kapitel+pllake" : depth > 0 ? "kapitel" : "pllake");
        if (depth > 0) { w.Num("b", hb); w.Num("h", hh); w.Num("depth", depth); w.Key("round"); w.Raw(round ? "true" : "false"); }
        if (dt > 0) { w.Num("dropB", db); w.Num("dropH", dh); w.Num("dropT", dt); }
        w.Str("source", "revit: " + string.Join(" + ", src));
        w.End();
        return true;
    }

    /// <summary>Bashkësitë e shufrave të elementit: vija qendrore e shufrës së parë + shpërndarja.</summary>
    static int Bars(Document doc, long host, Dictionary<long, List<Rebar>> hosts, JW w)
    {
        w.Arr("rebar");
        int n = 0;
        if (hosts.TryGetValue(host, out var list))
            foreach (var rb in list)
            {
                try
                {
                    int npos = rb.NumberOfBarPositions;
                    int first = !rb.IncludeFirstBar && npos > 1 ? 1 : 0;
                    int last = npos - 1; if (!rb.IncludeLastBar && last > first) last--;
                    var c0 = rb.GetCenterlineCurves(false, false, true, MultiplanarOption.IncludeOnlyPlanarCurves, first);
                    if (c0.Count == 0) continue;
                    var pts = Poly(c0);
                    XYZ dist = XYZ.Zero;
                    if (rb.IsRebarShapeDriven())
                    {
                        // te bashkësitë me formë GetCenterlineCurves jep të njëjtat vija për çdo indeks: vendin e shufrës e jep transformimi
                        var acc = rb.GetShapeDrivenAccessor(); var t0 = acc.GetBarPositionTransform(first); var p0 = pts[0];
                        if (last > first) dist = acc.GetBarPositionTransform(last).OfPoint(p0) - t0.OfPoint(p0);
                        pts = pts.Select(q => t0.OfPoint(q)).ToList();
                    }
                    else if (last > first)
                    {
                        var cl = rb.GetCenterlineCurves(false, false, true, MultiplanarOption.IncludeOnlyPlanarCurves, last);
                        if (cl.Count > 0) dist = cl[0].GetEndPoint(0) - c0[0].GetEndPoint(0);
                    }
                    var bt = doc.GetElement(rb.GetTypeId()) as RebarBarType;
                    var shape = doc.GetElement(rb.GetShapeId()) as RebarShape;
                    bool stirrup = shape != null && shape.RebarStyle == RebarStyle.StirrupTie;
                    int q = rb.Quantity;
                    w.Obj();
                    w.Str("id", rb.Id.Value.ToString(CultureInfo.InvariantCulture));
                    w.Num("dia", (bt?.BarNominalDiameter ?? 0) * FT, "0.#");
                    w.Num("count", q, "0");
                    w.Num("spacing", rb.LayoutRule == RebarLayoutRule.Single ? 0 : rb.MaxSpacing * FT);
                    w.Str("shape", stirrup ? "stafe" : c0.Count == 1 ? "drejt" : "tjeter");
                    w.Num("length", q > 0 ? rb.TotalLength / q * FT : 0);
                    w.Arr("curve"); foreach (var p in pts) w.P3v(p); w.EndArr();
                    w.P3("dist", dist);
                    w.Str("comment", rb.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.AsString() ?? "");
                    w.Str("partition", rb.get_Parameter(BuiltInParameter.NUMBER_PARTITION_PARAM)?.AsString() ?? "");
                    w.Str("mark", rb.get_Parameter(BuiltInParameter.REBAR_NUMBER)?.AsString() ?? "");
                    w.End();
                    n++;
                }
                catch (Exception) { /* shufra me gjeometri të pavlefshme: kaloje */ }
            }
        w.EndArr();
        return n;
    }

    /// <summary>Kulmet e poliliniesë nga vijat qendrore (pa rrezet e përkuljes).</summary>
    static List<XYZ> Poly(IList<Curve> cs)
    {
        var pts = new List<XYZ>();
        foreach (var c in cs)
        {
            var tp = c is Line ? new List<XYZ> { c.GetEndPoint(0), c.GetEndPoint(1) } : c.Tessellate().ToList();
            foreach (var p in tp)
                if (pts.Count == 0 || pts[pts.Count - 1].DistanceTo(p) > 1e-4) pts.Add(p);
        }
        return pts;
    }

    /// <summary>Shkrues JSON minimal (pa varësi), mm me një decimal.</summary>
    sealed class JW
    {
        readonly StringBuilder sb = new StringBuilder();
        readonly Stack<int> cnt = new Stack<int>();   // numri i anëtarëve në kontejnerin aktual
        bool afterKey;
        void Item()
        {
            if (afterKey) { afterKey = false; return; }
            if (cnt.Count == 0) return;
            if (cnt.Peek() > 0) sb.Append(',');
            cnt.Push(cnt.Pop() + 1);
        }
        public void Key(string k) { Item(); sb.Append('"').Append(Esc(k)).Append("\":"); afterKey = true; }
        public void Obj() { Item(); sb.Append('{'); cnt.Push(0); }
        public void End() { sb.Append('}'); cnt.Pop(); }
        public void Arr(string k) { Key(k); Item(); sb.Append('['); cnt.Push(0); }
        public void EndArr() { sb.Append(']'); cnt.Pop(); }
        /// <summary>Varg pa çelës (brenda një vargu tjetër).</summary>
        public void ArrV() { Item(); sb.Append('['); cnt.Push(0); }
        public void Str(string k, string v) { Key(k); Item(); sb.Append('"').Append(Esc(v ?? "")).Append('"'); }
        public void Num(string k, double v, string fmt = "0.#") { Key(k); Item(); sb.Append(v.ToString(fmt, CultureInfo.InvariantCulture)); }
        public void P2(string k, XYZ p) { Key(k); Item(); sb.Append('[').Append(F(p.X * FT)).Append(',').Append(F(p.Y * FT)).Append(']'); }
        public void P3(string k, XYZ p) { Key(k); P3v(p); }
        public void P2v(double x, double y) { Item(); sb.Append('[').Append(F(x)).Append(',').Append(F(y)).Append(']'); }
        public void Raw(string v) { Item(); sb.Append(v); }
        public void P3v(XYZ p) { Item(); sb.Append('[').Append(F(p.X * FT)).Append(',').Append(F(p.Y * FT)).Append(',').Append(F(p.Z * FT)).Append(']'); }
        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);   // 0.001 mm: modeli i rrotulluar drejtohet pa zhurmë
        static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "").Replace("\t", " ");
        public override string ToString() => sb.ToString();
    }
}
