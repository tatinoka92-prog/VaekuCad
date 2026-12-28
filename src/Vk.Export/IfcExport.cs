using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Export;

/// <summary>
/// Struktura e godinës në IFC4 (ISO 16739-1): katet, kolonat, trarët, muret me hapjet, soletat, themelet, pilotat dhe shkallët si trupa të
/// shtyrë me seksionin e tyre (jo rrjeta), me tipin, markën, betonin, vëllimin dhe hekurin; akset si IfcGrid. Trupat vijnë nga
/// <see cref="Solids"/>, të njëjtët si te pamja 3D. Id-të IFC dalin nga id-të e elementeve: rieksporti i mban të njëjta.
/// </summary>
public static class IfcExport
{
    public sealed record Result(string Path, int Elements, int Storeys, double Volume);

    public static Result Write(string path, VkProject p, Urim r, string project = "")
    {
        var w = new Writer(p, r, project.Length > 0 ? project : p.Info.Name.Length > 0 ? p.Info.Name : "Struktura");
        var text = w.Build(System.IO.Path.GetFileName(path));
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, text, new UTF8Encoding(false));
        File.Move(tmp, path, true);
        return new Result(path, w.Count, p.Levels.Count, w.Volume / 1e9);
    }

    sealed class Writer
    {
        readonly VkProject _p; readonly Urim _r; readonly string _name;
        readonly StringBuilder _sb = new(); int _n;
        readonly Dictionary<string, int> _mat = new(), _style = new();
        readonly Dictionary<(string Cls, string Name), (int Id, List<int> Of)> _types = new();
        readonly Dictionary<int, List<int>> _matOf = new();
        int _oh, _body, _axis, _foot, _z, _x;
        public int Count; public double Volume;

        /// <summary>Betoni i çdo elementi pa pjesët që i numërojnë fqinjët (mm³), i njëjti si te tabelat Excel.</summary>
        readonly Dictionary<string, double> _net;

        public Writer(VkProject p, Urim r, string name)
        {
            _p = p; _r = r.For(p.Info); _name = name;
            _net = ConcreteTakeoff.Of(p, r).Where(c => c.What != ConcreteTakeoff.Lean).GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Sum(c => c.Volume) * 1e9);
        }

        static string F(double v)
        {
            if (Math.Abs(v) < 1e-9) v = 0;
            var s = Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);
            return s.Contains('.') ? s : s + ".";
        }
        /// <summary>Teksti STEP: ASCII, shkronjat e tjera si \X2\…\X0\.</summary>
        internal static string S(string t)
        {
            var b = new StringBuilder("'"); bool x2 = false;
            foreach (var c in t)
            {
                bool ascii = c is >= ' ' and <= '~';
                if (!ascii && c < ' ') continue;
                if (ascii && x2) { b.Append("\\X0\\"); x2 = false; }
                if (ascii) b.Append(c switch { '\'' => "''", '\\' => "\\\\", _ => c.ToString() });
                else { if (!x2) { b.Append("\\X2\\"); x2 = true; } b.Append(((int)c).ToString("X4")); }
            }
            if (x2) b.Append("\\X0\\");
            return b.Append('\'').ToString();
        }
        static string Opt(string s) => s.Length > 0 ? S(s) : "$";
        static string L(IEnumerable<int> ids) => "(" + string.Join(",", ids.Select(i => "#" + i)) + ")";
        int Add(string s) { _sb.Append('#').Append(++_n).Append('=').Append(s).Append(";\n"); return _n; }

        const string C64 = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_$";
        string Gid(string key)
        {
            var h = MD5.HashData(Encoding.UTF8.GetBytes("VAEKU|" + _name + "|" + key));
            var c = new char[22]; int k = 0;
            void Put(uint v, int n) { for (int i = n - 1; i >= 0; i--) c[k++] = C64[(int)(v >> (6 * i)) & 63]; }
            Put(h[0], 2);
            for (int i = 1; i < 16; i += 3) Put((uint)(h[i] << 16 | h[i + 1] << 8 | h[i + 2]), 4);
            return "'" + new string(c) + "'";
        }

        int Pt(P3 q) => Add($"IFCCARTESIANPOINT(({F(q.X)},{F(q.Y)},{F(q.Z)}))");
        int Pt(P2 q) => Add($"IFCCARTESIANPOINT(({F(q.X)},{F(q.Y)}))");
        int Dir(P3 q) { double l = q.Len; q = q * (1 / l); return Math.Abs(q.Z - 1) < 1e-12 ? _z : Math.Abs(q.X - 1) < 1e-12 ? _x : Add($"IFCDIRECTION(({F9(q.X)},{F9(q.Y)},{F9(q.Z)}))"); }
        static string F9(double v) { if (Math.Abs(v) < 1e-12) v = 0; var s = v.ToString("0.############", CultureInfo.InvariantCulture); return s.Contains('.') ? s : s + "."; }
        int Place(P3 o, P3 axis, P3 rf) => Add($"IFCAXIS2PLACEMENT3D(#{Pt(o)},#{Dir(axis)},#{Dir(rf)})");
        int Poly(IEnumerable<P2> q, bool close) { var ids = q.Select(Pt).ToList(); if (close) ids.Add(ids[0]); return Add($"IFCPOLYLINE({L(ids)})"); }

        /// <summary>Profili: rreth, drejtkëndësh (me përmasa që lexohen në çdo program) ose konturë, me ose pa vrima.</summary>
        int Profile(Solid s, string name)
        {
            string nm = Opt(name);
            if (s.Holes.Count == 0 && s.Round is { } o) return Add($"IFCCIRCLEPROFILEDEF(.AREA.,{nm},#{Add($"IFCAXIS2PLACEMENT2D(#{Pt(o.C)},$)")},{F(o.R)})");
            if (s.Holes.Count == 0 && Rect(s.Outer) is { } q) return Add($"IFCRECTANGLEPROFILEDEF(.AREA.,{nm},#{Add($"IFCAXIS2PLACEMENT2D(#{Pt(q.C)},$)")},{F(q.X)},{F(q.Y)})");
            int c = s.Round is { } z ? Add($"IFCCIRCLE(#{Add($"IFCAXIS2PLACEMENT2D(#{Pt(z.C)},$)")},{F(z.R)})") : Poly(s.Outer, true);
            return s.Holes.Count == 0 ? Add($"IFCARBITRARYCLOSEDPROFILEDEF(.AREA.,{nm},#{c})") : Add($"IFCARBITRARYPROFILEDEFWITHVOIDS(.AREA.,{nm},#{c},{L(s.Holes.Select(h => Poly(h, true)).ToList())})");
        }
        static (P2 C, double X, double Y)? Rect(List<P2> q)
        {
            if (q.Count != 4) return null;
            var b = Geo.BoundsOf(q);
            return q.All(v => (Math.Abs(v.X - b.MinX) < 0.01 || Math.Abs(v.X - b.MaxX) < 0.01) && (Math.Abs(v.Y - b.MinY) < 0.01 || Math.Abs(v.Y - b.MaxY) < 0.01)) && Math.Abs(Math.Abs(Geo.Area(q)) - b.W * b.H) < 1 ? (b.Center, b.W, b.H) : null;
        }

        int Body(Solid s, double z0, string name)
        {
            var n = s.N;
            int pos = Place(new P3(s.O.X, s.O.Y, s.O.Z - z0), n, s.U);
            var d = new P3(Solid.Dot(s.D, s.U), Solid.Dot(s.D, s.V), Solid.Dot(s.D, n));
            return Add($"IFCEXTRUDEDAREASOLID(#{Profile(s, name)},#{pos},#{Dir(d)},{F(s.Depth)})");
        }

        int Style(string key, (double R, double G, double B) c)
        {
            if (_style.TryGetValue(key, out var id)) return id;
            int col = Add($"IFCCOLOURRGB($,{F(c.R)},{F(c.G)},{F(c.B)})");
            int sh = Add($"IFCSURFACESTYLERENDERING(#{col},0.,$,$,$,$,$,$,.NOTDEFINED.)");
            return _style[key] = Add($"IFCSURFACESTYLE({S(key)},.BOTH.,(#{sh}))");
        }

        public string Build(string file)
        {
            string now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture), ver = typeof(IfcExport).Assembly.GetName().Version?.ToString(3) ?? "1.0";
            int org = Add("IFCORGANIZATION($,'VAEKU',$,$,$)"), per = Add("IFCPERSON($,'VAEKU',$,$,$,$,$,$)");
            int pao = Add($"IFCPERSONANDORGANIZATION(#{per},#{org},$)"), app = Add($"IFCAPPLICATION(#{org},{S(ver)},'VAEKU struct','VaekuStudio')");
            _oh = Add($"IFCOWNERHISTORY(#{pao},#{app},$,$,$,$,$,{DateTimeOffset.UtcNow.ToUnixTimeSeconds()})");
            _z = Add("IFCDIRECTION((0.,0.,1.))"); _x = Add("IFCDIRECTION((1.,0.,0.))");
            int org0 = Pt(new P3(0, 0, 0)), wcs = Add($"IFCAXIS2PLACEMENT3D(#{org0},#{_z},#{_x})");
            int ctx = Add($"IFCGEOMETRICREPRESENTATIONCONTEXT($,'Model',3,1.E-05,#{wcs},$)");
            _body = Add($"IFCGEOMETRICREPRESENTATIONSUBCONTEXT('Body','Model',*,*,*,*,#{ctx},$,.MODEL_VIEW.,$)");
            _axis = Add($"IFCGEOMETRICREPRESENTATIONSUBCONTEXT('Axis','Model',*,*,*,*,#{ctx},$,.GRAPH_VIEW.,$)");
            _foot = Add($"IFCGEOMETRICREPRESENTATIONSUBCONTEXT('FootPrint','Model',*,*,*,*,#{ctx},$,.MODEL_VIEW.,$)");
            var units = new[]
            {
                Add("IFCSIUNIT(*,.LENGTHUNIT.,.MILLI.,.METRE.)"), Add("IFCSIUNIT(*,.AREAUNIT.,$,.SQUARE_METRE.)"), Add("IFCSIUNIT(*,.VOLUMEUNIT.,$,.CUBIC_METRE.)"),
                Add("IFCSIUNIT(*,.PLANEANGLEUNIT.,$,.RADIAN.)"), Add("IFCSIUNIT(*,.MASSUNIT.,.KILO.,.GRAM.)"),
            };
            int un = Add($"IFCUNITASSIGNMENT({L(units)})");
            int prj = Add($"IFCPROJECT({Gid("projekti")},#{_oh},{S(_name)},$,$,$,$,(#{ctx}),#{un})");
            int psite = Add($"IFCLOCALPLACEMENT($,#{wcs})");
            int site = Add($"IFCSITE({Gid("terreni")},#{_oh},'Terreni',$,$,#{psite},$,$,.ELEMENT.,$,$,$,$,$)");
            int pb = Add($"IFCLOCALPLACEMENT(#{psite},#{wcs})");
            int bld = Add($"IFCBUILDING({Gid("godina")},#{_oh},{S(_name)},$,$,#{pb},$,$,.ELEMENT.,$,$,$)");
            Add($"IFCRELAGGREGATES({Gid("r1")},#{_oh},$,$,#{prj},(#{site}))");
            Add($"IFCRELAGGREGATES({Gid("r2")},#{_oh},$,$,#{site},(#{bld}))");
            var lv = _p.Levels.OrderBy(l => l.Elev).ToList();
            if (lv.Count == 0) lv.Add(new Level { Name = "KATI 0", Elev = 0 });
            var st = new Dictionary<Level, (int Id, int Pl, List<int> Els)>();
            foreach (var l in lv)
            {
                int pl = Add($"IFCLOCALPLACEMENT(#{pb},#{Add($"IFCAXIS2PLACEMENT3D(#{Pt(new P3(0, 0, l.Elev))},#{_z},#{_x})")})");
                st[l] = (Add($"IFCBUILDINGSTOREY({Gid("kati|" + l.Name + "|" + F(l.Elev))},#{_oh},{S(l.Name)},$,$,#{pl},$,$,.ELEMENT.,{F(l.Elev)})"), pl, new());
            }
            Add($"IFCRELAGGREGATES({Gid("r3")},#{_oh},$,$,#{bld},{L(st.Values.Select(x => x.Id))})");
            Grid(bld, pb);
            foreach (var s in Solids.Of(_p, _r))
            {
                var l = s.Level is { } q && st.ContainsKey(q) ? q : lv[0];
                st[l].Els.Add(Element(s, l.Elev, st[l].Pl));
            }
            foreach (var (l, x) in st) if (x.Els.Count > 0) Add($"IFCRELCONTAINEDINSPATIALSTRUCTURE({Gid("përmban|" + l.Name + "|" + F(l.Elev))},#{_oh},$,$,{L(x.Els)},#{x.Id})");
            foreach (var ((cls, nm), t) in _types) Add($"IFCRELDEFINESBYTYPE({Gid($"tipi|{cls}|{nm}")},#{_oh},$,$,{L(t.Of)},#{t.Id})");
            foreach (var (m, els) in _matOf) Add($"IFCRELASSOCIATESMATERIAL({Gid("materiali|" + _mat.First(k => k.Value == m).Key)},#{_oh},$,$,{L(els)},#{m})");
            return "ISO-10303-21;\nHEADER;\nFILE_DESCRIPTION(('ViewDefinition [DesignTransferView_V1.0]'),'2;1');\n" +
                   $"FILE_NAME({S(file)},'{now}',(''),('VAEKU'),'VAEKU struct {ver}','VAEKU struct','');\nFILE_SCHEMA(('IFC4'));\nENDSEC;\nDATA;\n{_sb}ENDSEC;\nEND-ISO-10303-21;\n";
        }

        void Grid(int bld, int pb)
        {
            List<int> U = new(), V = new(), W = new(); var curves = new List<int>();
            foreach (var g in _p.Grids)
            {
                var pts = g.C is null ? new List<P2> { g.A, g.B } : PlanSheet.ArcPts(g, 32);
                if ((pts[^1] - pts[0]).Len < 1) continue;
                int c = Poly(pts, false); curves.Add(c);
                int ax = Add($"IFCGRIDAXIS({Opt(g.Name)},#{c},.T.)");
                var d = (g.B - g.A).Unit;
                // aksi harkor: V; vertikal: U; horizontal: V; i pjerrët: W
                if (g.C is not null || Math.Abs(d.Y) < 0.02) V.Add(ax); else if (Math.Abs(d.X) < 0.02) U.Add(ax); else W.Add(ax);
            }
            // tufa radiale: akset e pjerrëta janë U
            if (U.Count == 0 || V.Count == 0) { if (U.Count == 0) { U = W; W = new(); } else { V = W; W = new(); } }
            if (U.Count == 0 || V.Count == 0) return;
            int rep = Add($"IFCSHAPEREPRESENTATION(#{_foot},'FootPrint','GeometricCurveSet',(#{Add($"IFCGEOMETRICCURVESET({L(curves)})")}))");
            int o = Pt(new P3(0, 0, 0)), lp = Add($"IFCLOCALPLACEMENT(#{pb},#{Add($"IFCAXIS2PLACEMENT3D(#{o},#{_z},#{_x})")})");
            int id = Add($"IFCGRID({Gid("akset")},#{_oh},'Akset',$,$,#{lp},#{Add($"IFCPRODUCTDEFINITIONSHAPE($,$,(#{rep}))")},{L(U)},{L(V)},{(W.Count > 0 ? L(W) : "$")},$)");
            Add($"IFCRELCONTAINEDINSPATIALSTRUCTURE({Gid("përmban akset")},#{_oh},$,$,(#{id}),#{bld})");
        }

        int Element(ElSolid s, double z0, int storey)
        {
            var e = s.E; var kind = e.Cat is Cat.Slab or Cat.Foundation ? PlanSheet.KindOf(e) : SlabKind.Solid;
            bool flight = e.Cat == Cat.Stair && StairForms.IsFlight(e);
            var (cls, enumv, grp, col) = e.Cat switch
            {
                Cat.Column => ("IFCCOLUMN", "COLUMN", "Kolona", (0.87, 0.62, 0.42)),
                Cat.Beam => ("IFCBEAM", "BEAM", "Trarë", (0.62, 0.72, 0.80)),
                Cat.Wall => ("IFCWALL", "SOLIDWALL", "Mure", (0.80, 0.70, 0.58)),
                Cat.Stair => flight ? ("IFCSTAIRFLIGHT", StairForms.Curved(e) ? "SPIRAL" : StairForms.Winder(e) ? "WINDER" : "STRAIGHT", "Shkallë", (0.76, 0.80, 0.76)) : ("IFCSLAB", "LANDING", "Shkallë", (0.76, 0.80, 0.76)),
                _ when PileDesign.IsPile(e) => ("IFCPILE", "BORED", "Pilota", (0.66, 0.62, 0.58)),
                _ when PileDesign.IsCap(e) => ("IFCFOOTING", "PILE_CAP", "Themele", (0.70, 0.68, 0.64)),
                _ when Footings.IsPad(e) => ("IFCFOOTING", "PAD_FOOTING", "Themele", (0.70, 0.68, 0.64)),
                _ when Footings.IsStrip(e) => ("IFCFOOTING", "STRIP_FOOTING", "Themele", (0.70, 0.68, 0.64)),
                _ when kind is SlabKind.Raft or SlabKind.Pit => ("IFCSLAB", "BASESLAB", "Themele", (0.70, 0.68, 0.64)),
                _ => ("IFCSLAB", "FLOOR", "Soleta", (0.82, 0.84, 0.86)),
            };
            string type = e.Type.Length > 0 ? e.Type : grp, name = e.Mark.Length > 0 ? e.Mark : type;
            var reps = new List<int>();
            if (e.Cat is Cat.Beam or Cat.Column or Cat.Wall && (e.P2 - e.P1).Len > 1)
            {
                P3 Z(P3 q) => new(q.X, q.Y, q.Z - z0);
                int a = e.Cat == Cat.Wall ? Poly(new[] { e.P1.XY, e.P2.XY }, false) : Add($"IFCPOLYLINE((#{Pt(Z(e.P1))},#{Pt(Z(e.P2))}))");
                reps.Add(Add($"IFCSHAPEREPRESENTATION(#{_axis},'Axis','{(e.Cat == Cat.Wall ? "Curve2D" : "Curve3D")}',(#{a}))"));
            }
            var items = s.Parts.Select(x => Body(x, z0, e.Cat is Cat.Column or Cat.Beam ? type : "")).ToList();
            foreach (var i in items) Add($"IFCSTYLEDITEM(#{i},(#{Style(grp, col)}),$)");
            reps.Add(Add($"IFCSHAPEREPRESENTATION(#{_body},'Body','SweptSolid',{L(items)})"));
            int shape = Add($"IFCPRODUCTDEFINITIONSHAPE($,$,{L(reps)})");
            int lp = Add($"IFCLOCALPLACEMENT(#{storey},#{Add($"IFCAXIS2PLACEMENT3D(#{Pt(new P3(0, 0, 0))},#{_z},#{_x})")})");
            string head = $"{cls}({Gid("el|" + e.Id)},#{_oh},{S(name)},$,{S(type)},#{lp},#{shape},{S(e.Id)}";
            double run = flight ? (e.P2 - e.P1).XY.Len : 0;
            string tail = cls switch
            {
                "IFCSTAIRFLIGHT" => $",{Math.Max(1, e.Steps)},{Math.Max(1, e.Steps)},{F(Math.Abs(e.P2.Z - e.P1.Z) / Math.Max(1, e.Steps))},{(run > 1 ? F(run / Math.Max(1, e.Steps)) : "$")},.{enumv}.)",
                "IFCPILE" => $",.{enumv}.,.CAST_IN_PLACE.)",
                _ => $",.{enumv}.)",
            };
            int id = Add(head + tail);
            double net = _net.GetValueOrDefault(e.Id, s.Volume);
            Count++; Volume += net;

            // hapjet e murit
            int k = 0;
            foreach (var (v, o) in s.Voids)
            {
                int vr = Add($"IFCSHAPEREPRESENTATION(#{_body},'Body','SweptSolid',(#{Body(v, z0, "")}))");
                int op = Add($"IFCOPENINGELEMENT({Gid($"hapje|{e.Id}|{k}")},#{_oh},{S(o.Kind.Length > 0 ? o.Kind : "hapje")},$,$,#{lp},#{Add($"IFCPRODUCTDEFINITIONSHAPE($,$,(#{vr}))")},$,.OPENING.)");
                Add($"IFCRELVOIDSELEMENT({Gid($"hap|{e.Id}|{k++}")},#{_oh},$,$,#{id},#{op})");
            }

            // tipi
            if (!_types.TryGetValue((cls + enumv, type), out var t))
                _types[(cls + enumv, type)] = t = (Add($"{cls}TYPE({Gid($"T|{cls}{enumv}|{type}")},#{_oh},{S(type)},$,$,$,$,$,$,.{enumv}.)"), new());
            t.Of.Add(id);

            // materiali
            string mat = e.Material.Length > 0 && System.Text.RegularExpressions.Regex.IsMatch(e.Material, @"C\d+/\d+") ? System.Text.RegularExpressions.Regex.Match(e.Material, @"C\d+/\d+").Value : _p.Info.Concrete;
            if (!_mat.TryGetValue(mat, out var mid)) _mat[mat] = mid = Add($"IFCMATERIAL({S(mat)},$,'concrete')");
            (_matOf.TryGetValue(mid, out var ml) ? ml : _matOf[mid] = new()).Add(id);

            // vetitë dhe vëllimi
            string common = cls switch { "IFCCOLUMN" => "ColumnCommon", "IFCBEAM" => "BeamCommon", "IFCWALL" => "WallCommon", "IFCSTAIRFLIGHT" => "StairFlightCommon", "IFCPILE" => "PileCommon", "IFCFOOTING" => "FootingCommon", _ => "SlabCommon" };
            var props = new List<int> { Prop("Reference", $"IFCIDENTIFIER({S(name)})") };
            if (cls is "IFCCOLUMN" or "IFCBEAM" or "IFCWALL" or "IFCSLAB") props.Add(Prop("LoadBearing", "IFCBOOLEAN(.T.)"));
            Pset(id, e.Id, "Pset_" + common, props);
            var own = new List<int> { Prop("Marka", $"IFCLABEL({S(name)})"), Prop("Betoni", $"IFCLABEL({S(mat)})"), Prop("Çeliku", $"IFCLABEL({S(_p.Info.Steel)})") };
            if (e.B > 0) own.Add(Prop("b (cm)", $"IFCREAL({F(e.B / 10)})"));
            if (e.H > 0) own.Add(Prop("h (cm)", $"IFCREAL({F(e.H / 10)})"));
            double kg = e.Rebar.Sum(x => x.Count * x.Length / 1000 * Urim.KgPerM(x.Dia));
            if (kg > 0.5) { own.Add(Prop("Hekuri (kg)", $"IFCREAL({F(Math.Round(kg, 1))})")); own.Add(Prop("Hekuri (kg/m3)", $"IFCREAL({F(Math.Round(kg / Math.Max(1e-3, net / 1e9), 0))})")); }
            if (e.Joist is { } j) own.Add(Prop("Travetat", $"IFCLABEL({S($"{Num.Cm5(j.Rib)}+{Num.Cm5(j.Block)} cm, {(j.Brick ? "tullë" : "polisterol")}")})"));
            Pset(id, e.Id, "VAEKU", own);
            int q0 = Add($"IFCQUANTITYVOLUME('GrossVolume',$,$,{F9(s.Parts.Sum(x => x.Volume) / 1e9)},$)"), q = Add($"IFCQUANTITYVOLUME('NetVolume',$,$,{F9(net / 1e9)},$)");
            int eq = Add($"IFCELEMENTQUANTITY({Gid("Q|" + e.Id)},#{_oh},'Qto_{(cls switch { "IFCCOLUMN" => "Column", "IFCBEAM" => "Beam", "IFCWALL" => "Wall", "IFCSTAIRFLIGHT" => "StairFlight", "IFCPILE" => "Pile", "IFCFOOTING" => "Footing", _ => "Slab" })}BaseQuantities',$,$,(#{q0},#{q}))");
            Add($"IFCRELDEFINESBYPROPERTIES({Gid("RQ|" + e.Id)},#{_oh},$,$,(#{id}),#{eq})");
            return id;
        }

        int Prop(string n, string v) => Add($"IFCPROPERTYSINGLEVALUE({S(n)},$,{v},$)");
        void Pset(int id, string eid, string n, List<int> props)
        {
            int ps = Add($"IFCPROPERTYSET({Gid($"P|{n}|{eid}")},#{_oh},{S(n)},$,{L(props)})");
            Add($"IFCRELDEFINESBYPROPERTIES({Gid($"RP|{n}|{eid}")},#{_oh},$,$,(#{id}),#{ps})");
        }
    }
}
