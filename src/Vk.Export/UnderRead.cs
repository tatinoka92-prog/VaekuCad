using System.Text.RegularExpressions;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Types.Units;
using CSMath;
using Vk.Core;
using Vk.Core.Edit;

namespace Vk.Export;

/// <summary>
/// Lexon një DWG ose DXF (plani i arkitektit) si sfond: vijat, harqet, polilinjat, lakoret, rrathët, blloqet e hapura deri te vijat e tyre dhe
/// shkrimet. Mbushjet (hatch), figurat dhe hapësira e letrës lihen jashtë: sfondi shërben për të vizatuar mbi të.
/// </summary>
public static class UnderRead
{
    /// <summary>Kufiri i vijave: një DWG me mobilie të hollësishme do ta bënte planin të ngadaltë.</summary>
    public const int MaxPaths = 250_000;

    public static UnderDrawing Read(string path)
    {
        CadDocument doc; bool dwg = path.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase);
        try { doc = dwg ? DwgReader.Read(path) : DxfReader.Read(path); }
        catch (Exception ex) when (ex is not (IOException or UnauthorizedAccessException or OutOfMemoryException))
        {
            throw new InvalidDataException($"{Path.GetFileName(path)} nuk lexohet ({ex.GetBaseException().Message.Split('\n')[0].Trim()}). Hape në AutoCAD dhe ruaje si {(dwg ? "DXF ose DWG 2018" : "DXF 2018")}.", ex);
        }
        return Read(doc, Path.GetFileName(path));
    }

    static double UnitOf(CadDocument doc) => doc.Header.InsUnits switch
    {
        UnitsType.Millimeters => 1, UnitsType.Centimeters => 10, UnitsType.Decimeters => 100, UnitsType.Meters => 1000, UnitsType.Inches => 25.4, UnitsType.Feet => 304.8, _ => 0,
    };

    public static UnderDrawing Read(CadDocument doc, string name)
    {
        var r = new Reader(); foreach (var e in doc.Entities) r.Take(e, Matrix4.Identity, "0", 0);
        var d = new UnderDrawing { Name = name }; if (r.Paths.Count == 0) throw new InvalidDataException($"{name}: nuk u gjet asnjë vijë te model space.");
        var b = Main(r.Paths); double u = UnitOf(doc), size = Math.Max(b.MaxX - b.MinX, b.MaxY - b.MinY);
        // disa programe shkruajnë "mm" ose "inch" edhe kur vizatojnë në metra: njësia e shkruar vlen vetëm kur godina del me madhësi të besueshme
        if (u == 0 || size * u is < 3000 or > 2_000_000) { u = UnderDrawing.GuessUnit(size); d.Guessed = true; }
        d.Unit = u; var o = new P2(Math.Round(b.Center.X), Math.Round(b.Center.Y)); d.Origin = o * u;
        var ix = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); int L(string l) { if (!ix.TryGetValue(l, out int i)) { ix[l] = i = d.Layers.Count; d.Layers.Add(l); } return i; }
        int N(double v) => (int)Math.Clamp(Math.Round(v * u * 10), int.MinValue / 2, int.MaxValue / 2);
        foreach (var (layer, pts, closed) in r.Paths)
        {
            var p = new List<int>(pts.Count * 2);
            foreach (var q in pts) { int x = N(q.X - o.X), y = N(q.Y - o.Y); if (p.Count == 0 || p[^2] != x || p[^1] != y) { p.Add(x); p.Add(y); } }
            if (p.Count >= 4) d.Paths.Add(new UnderPath { L = L(layer), P = p.ToArray(), C = closed && p.Count >= 6 });
        }
        foreach (var (layer, at, h, a, s) in r.Texts) d.Texts.Add(new UnderText { L = L(layer), X = Math.Round((at.X - o.X) * u, 1), Y = Math.Round((at.Y - o.Y) * u, 1), H = Math.Round(h * u, 1), A = Math.Round(a, 2), S = s });
        d.Hidden = doc.Layers.Where(l => !l.IsOn || l.Flags.HasFlag(ACadSharp.Tables.LayerFlags.Frozen)).Select(l => l.Name).Where(ix.ContainsKey).Order().ToList() is { Count: > 0 } off ? off : null;
        return d;
    }

    /// <summary>Kutia e vizatimit pa pikat e humbura larg tij (një vijë e harruar te zeroja nuk e zhvendos mesin).</summary>
    static Box Main(List<(string Layer, List<P2> P, bool Closed)> l)
    {
        double[] X = l.Select(p => p.P[0].X).Order().ToArray(), Y = l.Select(p => p.P[0].Y).Order().ToArray(); int k = X.Length / 50;
        double x0 = X[k], x1 = X[^(k + 1)], y0 = Y[k], y1 = Y[^(k + 1)], m = Math.Max(Math.Max(x1 - x0, y1 - y0), 1e-6); var b = Box.Empty;
        foreach (var p in l.SelectMany(p => p.P)) if (p.X > x0 - m && p.X < x1 + m && p.Y > y0 - m && p.Y < y1 + m) b.Add(p);
        return b;
    }

    sealed class Reader
    {
        public readonly List<(string Layer, List<P2> P, bool Closed)> Paths = new();
        public readonly List<(string Layer, P2 At, double H, double A, string S)> Texts = new();

        void Add(string layer, IEnumerable<XYZ> pts, Matrix4 m, bool closed = false)
        {
            if (Paths.Count >= MaxPaths) throw new InvalidDataException($"Vizatimi ka më shumë se {MaxPaths:N0} vija: ruaj te një skedar i ri vetëm planin e katit (WBLOCK) dhe hape atë.");
            var l = pts.Select(p => m * p).Select(p => new P2(p.X, p.Y)).Where(p => double.IsFinite(p.X) && double.IsFinite(p.Y)).ToList(); if (l.Count > 1) Paths.Add((layer, l, closed));
        }
        static int Steps(double sweep) => Math.Clamp((int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 18)) + 1, 3, 73);

        public void Take(Entity e, Matrix4 m, string byBlock, int depth)
        {
            if (e.IsInvisible || depth > 12) return;
            // shtresa "0" brenda bllokut merr shtresën e bllokut, si te AutoCAD-i
            string layer = depth > 0 && e.Layer?.Name is null or "0" ? byBlock : e.Layer!.Name;
            switch (e)
            {
                case Line l: Add(layer, new[] { l.StartPoint, l.EndPoint }, m); break;
                case Arc a: Add(layer, a.PolygonalVertexes(Steps(a.Sweep)), m); break;
                case Circle c: Add(layer, Round(c), m, true); break;
                case Ellipse el: Add(layer, el.PolygonalVertexes(el.IsFullEllipse ? 48 : Steps(el.EndParameter - el.StartParameter)), m, el.IsFullEllipse); break;
                case Spline s:
                    // spline i vizatuar me pika kalimi ruhet pa pikat e kontrollit
                    if (s.ControlPoints.Count == 0 && s.FitPoints.Count > 1 && !s.UpdateFromFitPoints(20)) { Add(layer, s.FitPoints, m, s.IsClosed); break; }
                    if (s.TryPolygonalVertexes(Math.Clamp(8 * Math.Max(s.ControlPoints.Count, s.FitPoints.Count), 16, 400), out var sp)) Add(layer, sp, m, s.IsClosed); break;
                case MLine ml: Multi(layer, ml, m); break;
                case IPolyline p: Poly(layer, p, e, m); break;
                case ACadSharp.Entities.Solid s: Add(layer, new[] { s.FirstCorner, s.SecondCorner, s.FourthCorner, s.ThirdCorner }, m, true); break;
                case Face3D f: Add(layer, new[] { f.FirstCorner, f.SecondCorner, f.ThirdCorner, f.FourthCorner }, m, true); break;
                case Insert i when i.Block is not null: Block(layer, i, m, depth); break;
                case Dimension { Block: { } b }: foreach (var x in b.Entities) Take(x, m, layer, depth + 1); break;
                case TextEntity t: Text(layer, t.InsertPoint, t.Height, t.Rotation, t.Value, m); break;
                case MText t: Text(layer, t.InsertPoint, t.Height, t.Rotation, string.Join(" ", t.GetPlainTextLines()), m); break;
            }
        }

        static IEnumerable<XYZ> Round(Circle c) { for (int i = 0; i < 48; i++) yield return c.PolarCoordinateRelativeToCenter(i * Math.PI / 24); }

        void Poly(string layer, IPolyline p, Entity e, Matrix4 m)
        {
            var v = p.Vertices.ToList(); if (v.Count < 2) return; var res = new List<XYZ>(); int n = p.IsClosed ? v.Count : v.Count - 1;
            // polilinja e sheshtë është në planin e vet (OCS): normalja −Z e pasqyron x-in
            bool flip = e is LwPolyline or Polyline2D && p.Normal.Z < 0; XYZ At(IVertex x) { var q = x.Location; double z = q.Dimension > 2 ? q[2] : 0; return new XYZ(flip ? -q[0] : q[0], q[1], z); }
            for (int i = 0; i < n; i++)
            {
                XYZ a = At(v[i]), b = At(v[(i + 1) % v.Count]); double bu = flip ? -v[i].Bulge : v[i].Bulge; res.Add(a);
                if (Math.Abs(bu) < 1e-6 || Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < 1e-9) continue;
                double sweep = 4 * Math.Atan(bu), h = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)) / 2, d = h / Math.Tan(sweep / 2);
                var u = new P2(b.X - a.X, b.Y - a.Y).Unit; var c = new P2((a.X + b.X) / 2, (a.Y + b.Y) / 2) + u.Perp * d; var r = new P2(a.X, a.Y) - c; int k = Steps(sweep) - 1;
                for (int j = 1; j < k; j++) { var q = c + r.Rot(sweep * j / k); res.Add(new XYZ(q.X, q.Y, a.Z)); }
            }
            if (!p.IsClosed) res.Add(At(v[^1])); Add(layer, res, m, p.IsClosed);
        }

        /// <summary>Vija shumëfishe (MLINE, muret): çdo element i stilit është një polilinjë; ku është prerë (hapjet, kryqëzimet) ndahet.</summary>
        void Multi(string layer, MLine l, Matrix4 m)
        {
            var v = l.Vertices; if (v.Count < 2) return; bool closed = l.Flags.HasFlag(MLineFlags.Closed); int n = v.Min(x => x.Segments.Count);
            XYZ At(MLine.Vertex x, int k) { double d = x.Segments[k].Parameters.FirstOrDefault(); return new XYZ(x.Position.X + x.Miter.X * d, x.Position.Y + x.Miter.Y * d, x.Position.Z); }
            for (int k = 0; k < n; k++)
            {
                if (!v.Any(x => x.Segments[k].Parameters.Count > 2)) { Add(layer, v.Select(x => At(x, k)), m, closed); continue; }
                var run = new List<XYZ>();
                for (int i = 0; i < (closed ? v.Count : v.Count - 1); i++)
                {
                    XYZ a = At(v[i], k), b = At(v[(i + 1) % v.Count], k); var cut = v[i].Segments[k].Parameters.Skip(1).ToList(); if (cut.Count == 0) cut.Add(0); XYZ On(double t) => new(a.X + v[i].Direction.X * t, a.Y + v[i].Direction.Y * t, a.Z);
                    for (int j = 0; j < cut.Count; j += 2)
                    {
                        if (run.Count == 0 || j > 0 || cut[j] > 1e-9) { Add(layer, run, m); run = new() { On(cut[j]) }; }
                        if (j + 1 < cut.Count) { run.Add(On(cut[j + 1])); Add(layer, run, m); run = new(); } else run.Add(b);
                    }
                }
                Add(layer, run, m);
            }
            // vija që mbyll skajet, kur e ka stili
            if (closed || l.Style is not { } st || n < 2) return; void Cap(MLine.Vertex x) { var q = Enumerable.Range(0, n).OrderBy(k => x.Segments[k].Parameters.FirstOrDefault()).ToList(); Add(layer, new[] { At(x, q[0]), At(x, q[^1]) }, m); }
            if (st.Flags.HasFlag(ACadSharp.Objects.MLineStyleFlags.StartSquareCap) && !l.Flags.HasFlag(MLineFlags.NoStartCaps)) Cap(v[0]); if (st.Flags.HasFlag(ACadSharp.Objects.MLineStyleFlags.EndSquareCap) && !l.Flags.HasFlag(MLineFlags.NoEndCaps)) Cap(v[^1]);
        }

        void Block(string layer, Insert i, Matrix4 m, int depth)
        {
            var t = i.GetTransform().Matrix; var o = i.Block.BlockEntity?.BasePoint ?? XYZ.Zero; var back = Matrix4.CreateTranslation(new XYZ(-o.X, -o.Y, -o.Z));
            for (int r = 0; r < Math.Max(1, (int)i.RowCount); r++)
                for (int c = 0; c < Math.Max(1, (int)i.ColumnCount); c++)
                {
                    var d = new P2(c * i.ColumnSpacing, r * i.RowSpacing).Rot(i.Rotation); var mm = m * Matrix4.CreateTranslation(new XYZ(d.X, d.Y, 0)) * t * back;
                    foreach (var x in i.Block.Entities) if (x is not AttributeDefinition) Take(x, mm, layer, depth + 1);
                }
            foreach (var a in i.Attributes) if (!a.IsInvisible && !a.Flags.HasFlag(AttributeFlags.Hidden)) Text(a.Layer?.Name is { Length: > 0 } and not "0" and var al ? al : layer, a.InsertPoint, a.Height, a.Rotation, a.Value, m);
        }

        void Text(string layer, XYZ at, double h, double rot, string s, Matrix4 m)
        {
            s = Regex.Replace(s ?? "", @"%%[uoUO]", "").Replace("%%d", "°").Replace("%%c", "Ø").Replace("%%p", "±"); s = Regex.Replace(s, @"\s+", " ").Trim(); if (s.Length == 0 || h <= 0) return;
            XYZ a = m * at, b = m * new XYZ(at.X + Math.Cos(rot), at.Y + Math.Sin(rot), at.Z); var u = new P2(b.X - a.X, b.Y - a.Y); if (u.Len < 1e-9) return;
            Texts.Add((layer, new P2(a.X, a.Y), h * u.Len, Math.Atan2(u.Y, u.X) * 180 / Math.PI, s.Length > 200 ? s[..200] : s));
        }
    }
}
