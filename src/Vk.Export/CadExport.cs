using System.Text.RegularExpressions;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Tables;
using ACadSharp.XData;
using ACadSharp.Header;
using ACadSharp.Types.Units;
using CSMath;
using Vk.Core;
using Vk.Core.Drawing;
using ACircle = ACadSharp.Entities.Circle;
using ALine = ACadSharp.Entities.Line;
using AHatch = ACadSharp.Entities.Hatch;
using VCircle = Vk.Core.Drawing.Circle;
using VHatch = Vk.Core.Drawing.Hatch;
using VLine = Vk.Core.Drawing.Line;
using VText = Vk.Core.Drawing.Text;

namespace Vk.Export;

/// <summary>
/// Fletët në DWG dhe DXF (AutoCAD 2018), pa AutoCAD, nga i njëjti model (ACadSharp, MIT).
/// <para>
/// Urimi: elementet në përmasa reale, prerjet në shkallë. Çdo fletë shkon në model space e zmadhuar me shkallën e pamjes
/// kryesore S (plani 1:100 → ×100, pamja e kolonës 1:50 → ×50), në mm: plani/pamja del në përmasa reale, korniza, tabelat
/// dhe shkrimet zmadhohen bashkë me të, prerjet 1:20 dhe detajet 1:25 mbeten në shkallën e tyre ndaj fletës (dalin "në
/// shkallë" kur printohet). Kuotat tregojnë gjithmonë cm e vërteta (DIMLFAC sipas shkallës së pamjes së tyre).
/// </para>
/// <para>
/// Çdo fletë ka edhe layout-in e vet (A3 … A0) me një dritare 1:S mbi të: printimi i layout-it 1:1 del fiks si PDF-ja.
/// Shtresat VK-* me ngjyrat, trashësitë dhe tipet e vijave; tekstet Arial (VK, VK-B); mbushjet SOLID me vrimat; XData
/// "VAEKU" me kodin e fletës dhe shenjën e elementit, që pluginu t'i njohë kur skedari hapet në AutoCAD.
/// </para>
/// </summary>
public static class CadExport
{
    public sealed class Result
    {
        public int Sheets, Entities;
        public List<string> Skipped { get; } = new();
        /// <summary>Shkalla kryesore e çdo flete (kodi → S).</summary>
        public Dictionary<string, double> Scale { get; } = new();
    }

    /// <summary>DWG ose DXF sipas prapashtesës së skedarit.</summary>
    public static Result Write(string path, IEnumerable<PackSheet> sheets, bool layouts = true, ACadVersion version = DefaultVersion)
    {
        var (doc, res) = Build(sheets.ToList(), layouts, version);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        if (Path.GetExtension(path).Equals(".dwg", StringComparison.OrdinalIgnoreCase))
            DwgWriter.Write(path, doc);
        else
            DxfWriter.Write(path, doc, false);
        return res;
    }

    /// <summary>Shkalla e pamjes kryesore: e para "1:N" te shkallët e fletës; pa të, kuota më e shpeshtë; pa kuota 1.</summary>
    public static double MainScale(PackSheet s)
    {
        var m = Regex.Match(s.Scales ?? "", @"1\s*:\s*(\d+(?:[.,]\d+)?)");
        if (m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Float,
                                         System.Globalization.CultureInfo.InvariantCulture, out var v) && v > 0) return v;
        var dims = s.Drawing.Items.OfType<Dim>().Where(d => d.Scale > 0).GroupBy(d => d.Scale).OrderByDescending(g => g.Count()).FirstOrDefault();
        return dims?.Key ?? 1;
    }

    /// <summary>AutoCAD 2018 (e hap AutoCAD 2018 … 2026).</summary>
    public const ACadVersion DefaultVersion = ACadVersion.AC1032;

    static (CadDocument, Result) Build(List<PackSheet> sheets, bool layouts, ACadVersion version)
    {
        var doc = new CadDocument(version);
        doc.Header.InsUnits = UnitsType.Millimeters;
        doc.Header.MeasurementUnits = MeasurementUnits.Metric;
        doc.Header.LineTypeScale = 1;
        doc.Header.ShowModelSpace = true;
        var ctx = new Ctx(doc);
        var res = new Result();
        // vendet në model space: çdo lloj fletësh (prefiksi) në rreshtin e vet, fletët njëra pas tjetrës (në mm reale)
        var rows = sheets.GroupBy(s => Prefix(s.Code)).OrderBy(g => SheetRows.Of(g.Key)).ToList();
        double y = 0;
        foreach (var row in rows)
        {
            double x = 0, h = 0;
            foreach (var s in row.OrderBy(s => s.Origin.X))
            {
                double S = MainScale(s);
                res.Scale[s.Code] = S;
                var o = new XYZ(x, y, 0);
                ctx.Sheet(s, o, S, res);
                if (layouts) ctx.Layout(s, o, S);
                res.Sheets++;
                x += (s.Format.W + SheetRows.Gap) * S;
                h = Math.Max(h, s.Format.H * S);
            }
            y += h + 2 * SheetRows.Gap * 100;
        }
        return (doc, res);
    }

    static string Prefix(string code)
    {
        int i = code.LastIndexOf('-');
        return i > 0 ? code[..(i + 1)] : code;
    }

    sealed class Ctx
    {
        readonly CadDocument _doc;
        readonly Dictionary<string, Layer> _layers = new();
        readonly Dictionary<(double S, double D, double H), DimensionStyle> _dims = new();
        readonly TextStyle _ts, _tsBold;
        readonly AppId _app = new("VAEKU");
        readonly Dictionary<string, LineType> _lt = new();
        int _dimBlocks;

        public Ctx(CadDocument doc)
        {
            _doc = doc;
            // tipet e vijave si te acadiso.lin (pluginu i ngarkon nga aty)
            _lt["CENTER"] = Lt("CENTER", "Center ____ _ ____ _ ____", 31.75, -6.35, 6.35, -6.35);
            _lt["HIDDEN"] = Lt("HIDDEN", "Hidden __ __ __ __", 6.35, -3.175);
            _lt["DASHED"] = Lt("DASHED", "Dashed __ __ __ __", 12.7, -6.35);
            _ts = new TextStyle("VK") { Filename = "arial.ttf", TrueType = FontFlags.Regular, Width = 1 };
            _tsBold = new TextStyle("VK-B") { Filename = "arialbd.ttf", TrueType = FontFlags.Bold, Width = 1 };
            doc.TextStyles.Add(_ts);
            doc.TextStyles.Add(_tsBold);
            doc.AppIds.Add(_app);
            foreach (var d in Layers.All) LayerOf(d.Name);
            var vp = new Layer("VK-DRITARET") { Color = new Color(8), PlotFlag = false };
            doc.Layers.Add(vp);
            _layers[vp.Name] = vp;
        }

        LineType Lt(string name, string desc, params double[] seg)
        {
            var lt = new LineType(name) { Description = desc };
            foreach (var v in seg) lt.AddSegment(new LineType.Segment { Length = v });
            _doc.LineTypes.Add(lt);
            return lt;
        }

        Layer LayerOf(string name)
        {
            if (_layers.TryGetValue(name, out var l)) return l;
            var d = Layers.Get(name);
            l = new Layer(name)
            {
                // e zeza → ACI 7 (e bardhë në ekran të errët), si te pluginu; të tjerat me ngjyrë të vërtetë
                Color = d.R == 0 && d.G == 0 && d.B == 0 ? new Color(d.Aci) : new Color(d.R, d.G, d.B),
                LineWeight = Lw(d.Lw),
                LineType = _lt.TryGetValue(d.Ltype, out var lt) ? lt : _doc.LineTypes["Continuous"],
            };
            _doc.Layers.Add(l);
            _layers[name] = l;
            return l;
        }

        static LineWeightType Lw(double mm) => mm switch
        {
            <= 0 => LineWeightType.W0,
            <= 0.13 => LineWeightType.W13,
            <= 0.18 => LineWeightType.W18,
            <= 0.25 => LineWeightType.W25,
            <= 0.30 => LineWeightType.W30,
            <= 0.35 => LineWeightType.W35,
            <= 0.50 => LineWeightType.W50,
            <= 0.70 => LineWeightType.W70,
            _ => LineWeightType.W100,
        };

        /// <summary>
        /// Stili i kuotave për fletën 1:S dhe pamjen 1:D (si CadStyles.DimStyle te pluginu): DIMSCALE = S (madhësitë e letrës),
        /// DIMLFAC = D / (10·S) → vlera në cm e vërtetë edhe kur prerja 1:20 është zmadhuar në fletën 1:50; shenja të pjerrëta.
        /// </summary>
        DimensionStyle DimStyle(double S, double D, double H = 1.8)
        {
            if (_dims.TryGetValue((S, D, H), out var ds)) return ds;
            string name = (S == D ? $"VK-1-{N(D)}" : $"VK-1-{N(D)} NE 1-{N(S)}") + (Math.Abs(H - 1.8) < 0.005 ? "" : $" H{N(Math.Round(H, 2))}");
            ds = new DimensionStyle(name)
            {
                ScaleFactor = S,
                LinearScaleFactor = D / (10.0 * S),
                DecimalPlaces = 0,
                Rounding = 0,
                TextHeight = H,
                ArrowSize = 1.0,
                TickSize = 1.0,
                ExtensionLineExtension = 1.5,
                ExtensionLineOffset = 0.8,
                DimensionLineGap = 0.6,
                DimensionLineIncrement = 4.0,
                TextVerticalAlignment = DimensionTextVerticalAlignment.Above,
                TextInsideHorizontal = false,
                TextOutsideHorizontal = false,
                ZeroHandling = ZeroHandling.SuppressDecimalTrailingZeroes,
                Style = _ts,
                DimensionLineColor = Color.ByLayer,
                ExtensionLineColor = Color.ByLayer,
                TextColor = Color.ByLayer,
                DimensionLineWeight = LineWeightType.W13,
                ExtensionLineWeight = LineWeightType.W13,
            };
            _doc.DimensionStyles.Add(ds);
            _dims[(S, D, H)] = ds;
            return ds;
        }

        static string N(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ fleta

        public void Sheet(PackSheet s, XYZ o, double S, Result res)
        {
            XYZ T(P2 p) => new(o.X + p.X * S, o.Y + p.Y * S, 0);
            var ms = _doc.ModelSpace;
            foreach (var it in s.Drawing.Items)
            {
                if (PrimCheck.Problem(it) is { } why) { Skip(res, s.Code, why, it); continue; }
                try
                {
                    var e = Make(it, T, S, s.Code);
                    if (e is null) continue;
                    ms.Entities.Add(e);
                    res.Entities++;
                }
                catch (Exception ex) { Skip(res, s.Code, ex.GetBaseException().Message, it); }
            }
        }

        static void Skip(Result r, string code, string why, Prim it)
        {
            if (r.Skipped.Count < 50) r.Skipped.Add($"{code}: {why} – {PrimCheck.Describe(it)}");
        }

        Entity? Make(Prim it, Func<P2, XYZ> T, double S, string code)
        {
            Entity? e = it switch
            {
                VLine l => new ALine(T(l.A), T(l.B)),
                PLine pl => Poly(pl.Pts.Select(T), pl.Closed, pl.Width * S),
                VCircle c when c.Fill => Disk(T(c.C), c.R * S),
                VCircle c => new ACircle { Center = T(c.C), Radius = c.R * S },
                VText t => Txt(t, T, S),
                Dim d => Dimension(d, T, S),
                VHatch h => Fill(h, T),
                _ => null,
            };
            if (e is null) return null;
            e.Layer = LayerOf(it.Layer);
            // tipet e vijave si te CadRenderer, zmadhuar me shkallën e fletës (vlerat e acadiso.lin janë për letrën 1:1)
            double lts = it.Layer is Layers.Grid or Layers.PlanGrid or Layers.Level ? 0.25
                       : it.Layer is Layers.Hidden or Layers.SteelHidden or Layers.PlanBeamEdge or Layers.PlanBlock ? 0.3 : 1;
            e.LineTypeScale = lts * S;
            var rec = new List<ExtendedDataRecord> { new ExtendedDataString(code) };
            if (it.Ref is { Length: > 0 } rf) rec.Add(new ExtendedDataString(rf.Length > 250 ? rf[..250] : rf));
            e.ExtendedData.Add(_app, new ExtendedData(rec));
            return e;
        }

        static LwPolyline? Poly(IEnumerable<XYZ> pts, bool closed, double width)
        {
            var v = pts.Select(p => new LwPolyline.Vertex(new XY(p.X, p.Y)) { StartWidth = width, EndWidth = width }).ToList();
            if (v.Count < 2) return null;
            return new LwPolyline(v) { IsClosed = closed, ConstantWidth = width };
        }

        static LwPolyline Disk(XYZ c, double r)
        {
            // disk i mbushur = "donut" me gjerësi = rrezja (si te pluginu)
            var a = new LwPolyline.Vertex(new XY(c.X - r / 2, c.Y)) { Bulge = 1, StartWidth = r, EndWidth = r };
            var b = new LwPolyline.Vertex(new XY(c.X + r / 2, c.Y)) { Bulge = 1, StartWidth = r, EndWidth = r };
            return new LwPolyline(new[] { a, b }) { IsClosed = true, ConstantWidth = r };
        }

        TextEntity Txt(VText t, Func<P2, XYZ> T, double S)
        {
            var p = T(t.At);
            var x = new TextEntity
            {
                Value = PrimCheck.CleanText(t.S),
                Height = t.H * S,
                Rotation = t.Rot,
                Style = t.Bold ? _tsBold : _ts,
                InsertPoint = p,
                AlignmentPoint = p,
                HorizontalAlignment = t.Ha switch { HA.Left => TextHorizontalAlignment.Left, HA.Center => TextHorizontalAlignment.Center, _ => TextHorizontalAlignment.Right },
                VerticalAlignment = t.Va switch { VA.Bottom => TextVerticalAlignmentType.Baseline, VA.Middle => TextVerticalAlignmentType.Middle, _ => TextVerticalAlignmentType.Top },
            };
            if (t.Ha != HA.Left || t.Va != VA.Bottom)
            {
                // pika e parë = fillimi i tekstit (si e llogarit AutoCAD-i), që edhe lexuesit pa rillogaritje ta vendosin mirë
                double w = t.Width;
                double dx = t.Ha switch { HA.Left => 0, HA.Center => -w / 2, _ => -w };
                double dy = t.Va switch { VA.Bottom => 0, VA.Middle => -t.H / 2, _ => -t.H };
                x.InsertPoint = T(t.At + new P2(dx, dy).Rot(t.Rot));
            }
            return x;
        }

        /// <summary>
        /// Kuotë e vërtetë (AutoCAD-i e mat dhe e rivizaton kur e ndryshon), me bllokun e gatshëm njësoj si PDF-ja:
        /// vijat ndihmëse, vija e kuotës, shenjat e pjerrëta dhe teksti mbi vijë.
        /// </summary>
        DimensionAligned Dimension(Dim d, Func<P2, XYZ> T, double S)
        {
            var ds = DimStyle(S, d.Scale, d.TextH);
            var dim = new DimensionAligned(T(d.A), T(d.B))
            {
                Style = ds,
                DefinitionPoint = T(d.DB),
                Offset = d.Off * S,
            };
            var m = (d.DA + d.DB) / 2;
            var u = (d.B - d.A).Unit;
            if (d.Shift != 0) m += u * d.Shift;
            double ang = Math.Atan2(u.Y, u.X);
            if (ang > Math.PI / 2 + 1e-6 || ang <= -Math.PI / 2 + 1e-6) ang += Math.PI;
            var up = new P2(-Math.Sin(ang), Math.Cos(ang));
            dim.TextMiddlePoint = T(m + up * (0.6 + d.TextH / 2));
            if (d.Shift != 0) dim.IsTextUserDefinedLocation = true;
            if (d.Override is { Length: > 0 } ov) dim.Text = ov;
            dim.Block = DimBlock(d, T, S, ang, m + up * 0.6);
            return dim;
        }

        BlockRecord DimBlock(Dim d, Func<P2, XYZ> T, double S, double ang, P2 textAt)
        {
            var b = new BlockRecord($"*D{++_dimBlocks}") { IsAnonymous = true };
            _doc.BlockRecords.Add(b);
            var n = d.N; var u = (d.B - d.A).Unit;
            double ext = d.Off >= 0 ? 1.5 : -1.5;
            void L(P2 a, P2 c, LineWeightType w)
            {
                b.Entities.Add(new ALine(T(a), T(c)) { Layer = _doc.Layers["0"], Color = Color.ByBlock, LineWeight = w });
            }
            L(d.A + n * Math.Sign(d.Off) * 0.8, d.DA + n * ext, LineWeightType.ByBlock);
            L(d.B + n * Math.Sign(d.Off) * 0.8, d.DB + n * ext, LineWeightType.ByBlock);
            L(d.DA - u * 1.2, d.DB + u * 1.2, LineWeightType.ByBlock);
            var m = (d.DA + d.DB) / 2;
            if (d.Shift != 0)
            {
                m += u * d.Shift;
                var end = d.Shift > 0 ? d.DB : d.DA;
                L(end, m + u * Math.Sign(d.Shift) * TextMetrics.Width(d.Value, d.TextH) / 2, LineWeightType.ByBlock);
            }
            var tick = (u + n).Unit * 1.0;
            L(d.DA - tick, d.DA + tick, LineWeightType.W35);
            L(d.DB - tick, d.DB + tick, LineWeightType.W35);
            var tp = T(textAt);
            b.Entities.Add(new TextEntity
            {
                Value = d.Value, Height = d.TextH * S, Rotation = ang, Style = _ts, Layer = _doc.Layers["0"], Color = Color.ByBlock,
                HorizontalAlignment = TextHorizontalAlignment.Center, VerticalAlignment = TextVerticalAlignmentType.Baseline,
                AlignmentPoint = tp,
                InsertPoint = T(textAt + new P2(-TextMetrics.Width(d.Value, d.TextH) / 2, 0).Rot(ang)),
            });
            return b;
        }

        static AHatch? Fill(VHatch h, Func<P2, XYZ> T)
        {
            var loop = PrimCheck.Loop(h.Boundary);
            if (loop is null) return null;
            var hatch = new AHatch { IsSolid = true, Pattern = HatchPattern.Solid, IsAssociative = false };
            AHatch.BoundaryPath Path(IEnumerable<P2> pts, bool outer)
            {
                var bp = new AHatch.BoundaryPath { Flags = BoundaryPathFlags.Polyline | (outer ? BoundaryPathFlags.External : BoundaryPathFlags.Default) };
                bp.Edges.Add(new AHatch.BoundaryPath.Polyline(pts.Select(p => { var q = T(p); return new XYZ(q.X, q.Y, 0); }), true));
                return bp;
            }
            hatch.Paths.Add(Path(loop, true));
            foreach (var hole in h.Holes)
                if (PrimCheck.Loop(hole) is { } hl) hatch.Paths.Add(Path(hl, false));
            return hatch;
        }

        // ------------------------------------------------------------------ layout-i

        /// <summary>Layout-i i fletës: letra A3 … A0, një dritare 1:S mbi fletën në model space; printohet 1:1.</summary>
        public void Layout(PackSheet s, XYZ o, double S)
        {
            var name = s.Code.Length > 0 ? s.Code : $"FLETA {_doc.Layouts.Count()}";
            var lay = new Layout(name)
            {
                PaperSize = PaperName(s.Format),
                PaperWidth = s.Format.W,
                PaperHeight = s.Format.H,
                PaperRotation = PlotRotation.NoRotation,
                UnprintableMargin = new PaperMargin(0, 0, 0, 0),
                PaperUnits = PlotPaperUnits.Millimeters,
                PlotType = PlotType.LayoutInformation,
                SystemPrinterName = "DWG To PDF.pc3",
                StyleSheet = "",
                NumeratorScale = 1,
                DenominatorScale = 1,
                Flags = PlotFlags.PrintLineweights | PlotFlags.UseStandardScale | PlotFlags.DrawViewportsFirst,
                MinLimits = new XY(0, 0),
                MaxLimits = new XY(s.Format.W, s.Format.H),
                TabOrder = _doc.Layouts.Count(),
            };
            _doc.Layouts.Add(lay);
            var vp = new Viewport
            {
                Center = new XYZ(s.Format.W / 2, s.Format.H / 2, 0),
                Width = s.Format.W,
                Height = s.Format.H,
                ViewCenter = new XY(o.X + s.Format.W * S / 2, o.Y + s.Format.H * S / 2),
                ViewHeight = s.Format.H * S,
                ViewTarget = XYZ.Zero,
                ViewDirection = XYZ.AxisZ,
                Layer = _layers["VK-DRITARET"],
                Status = ViewportStatusFlags.ViewportZoomLocking | ViewportStatusFlags.CurrentlyAlwaysEnabled,
            };
            // dritarja e vetë letrës (e para, që krijon layout-i) mbulon fletën
            foreach (var pv in lay.AssociatedBlock.Entities.OfType<Viewport>().Take(1))
            {
                pv.Center = new XYZ(s.Format.W / 2, s.Format.H / 2, 0);
                pv.Width = s.Format.W * 1.05;
                pv.Height = s.Format.H * 1.05;
                pv.ViewCenter = new XY(s.Format.W / 2, s.Format.H / 2);
                pv.ViewHeight = s.Format.H * 1.05;
            }
            lay.AssociatedBlock.Entities.Add(vp);
        }

        static string PaperName(SheetFormat f)
        {
            // si te "DWG To PDF.pc3": ISO_full_bleed_A2_(420.00_x_594.00_MM) për A2 vertikale, (594.00_x_420.00_MM) horizontale
            double a = Math.Max(f.W, f.H);
            string iso = a switch { > 1100 => "A0", > 800 => "A1", > 550 => "A2", > 400 => "A3", _ => "A4" };
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return $"ISO_full_bleed_{iso}_({f.W.ToString("0.00", inv)}_x_{f.H.ToString("0.00", inv)}_MM)";
        }
    }
}
