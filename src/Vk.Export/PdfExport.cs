using System.Globalization;
using System.IO.Compression;
using System.Text;
using Vk.Core;
using Vk.Core.Drawing;

namespace Vk.Export;

/// <summary>
/// Fletët në PDF vektorial, një faqe për fletë në madhësinë e vërtetë (A3 … A0, 1:1 në mm), gati për printim:
/// ngjyrat dhe trashësitë e shtresave VK-*, vijat e ndërprera, mbushjet me vrimat, kuotat me shenjat e pjerrëta,
/// tekstet në Helvetica (= Arial në gjerësi, ashtu si i mat pluginu). Nuk ka varësi të jashtme.
/// </summary>
public static class PdfExport
{
    const double Pt = 72.0 / 25.4;   // mm → pikë PDF

    public static int Write(string path, IEnumerable<PackSheet> sheets, string title = "VAEKU")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var f = File.Create(path);
        return Write(f, sheets, title);
    }

    public static int Write(Stream output, IEnumerable<PackSheet> sheets, string title = "VAEKU")
    {
        var w = new PdfWriter(output);
        var list = sheets.ToList();
        // objektet: 1 katalogu, 2 faqet, 3–7 shkronjat, 8–9 trekëndëshat, 10 info, pastaj faqja + përmbajtja për çdo fletë
        int pagesId = 2, fontId = 3, info = 10;
        var pageIds = list.Select((_, i) => 11 + i * 2).ToList();
        w.Obj(1, "<< /Type /Catalog /Pages 2 0 R >>");
        w.Obj(pagesId, $"<< /Type /Pages /Kids [{string.Join(" ", pageIds.Select(i => $"{i} 0 R"))}] /Count {list.Count} >>");
        w.Obj(fontId, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        w.Obj(fontId + 1, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        w.Obj(fontId + 2, "<< /Type /Font /Subtype /Type1 /BaseFont /Symbol >>");
        w.Obj(fontId + 3, "<< /Type /Font /Subtype /Type1 /BaseFont /ZapfDingbats >>");
        // ◄ ► nuk janë në asnjë shkronjë bazë: një shkronjë e vogël Type3 me dy trekëndësha
        w.Obj(fontId + 4, "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 720 720] /FontMatrix [0.001 0 0 0.001 0 0] /FirstChar 60 /LastChar 62 " +
                          "/Widths [720 0 720] /Resources << >> /Encoding << /Type /Encoding /Differences [60 /majtas 61 /.notdef 62 /djathtas] >> " +
                          "/CharProcs << /majtas 8 0 R /djathtas 9 0 R >> >>");
        w.Stream(8, Encoding.Latin1.GetBytes("720 0 0 0 720 720 d1 60 350 m 660 660 l 660 40 l h f"), "");
        w.Stream(9, Encoding.Latin1.GetBytes("720 0 0 0 720 720 d1 660 350 m 60 660 l 60 40 l h f"), "");
        w.Obj(info, $"<< /Title {PdfWriter.Str(title)} /Producer (Vaeku Studio) /CreationDate (D:{DateTime.Now:yyyyMMddHHmmss}) >>");
        for (int i = 0; i < list.Count; i++)
        {
            var s = list[i];
            double pw = s.Format.W * Pt, ph = s.Format.H * Pt;
            var content = Deflate(Page(s.Drawing));
            w.Obj(pageIds[i], $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {F(pw)} {F(ph)}] " +
                              $"/Resources << /Font << /F1 {fontId} 0 R /F2 {fontId + 1} 0 R /F3 {fontId + 2} 0 R /F4 {fontId + 3} 0 R /F5 {fontId + 4} 0 R >> >> " +
                              $"/Contents {pageIds[i] + 1} 0 R >>");
            w.Stream(pageIds[i] + 1, content, "/Filter /FlateDecode");
        }
        w.End(1, info);
        return list.Count;
    }

    static byte[] Deflate(string s)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, true))
        {
            var b = Encoding.Latin1.GetBytes(s);
            z.Write(b, 0, b.Length);
        }
        return ms.ToArray();
    }

    static string F(double v) => Math.Round(v, 3).ToString("0.###", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------------ faqja

    /// <summary>Përmbajtja e faqes në mm (cm = Pt): mbushjet, pastaj vijat dhe maskat në radhë, në fund tekstet (si te SVG).</summary>
    static string Page(Drawing d)
    {
        var g = new Gfx();
        g.Raw($"{F(Pt)} 0 0 {F(Pt)} 0 0 cm 1 J 1 j");
        foreach (var h in d.Items.OfType<Hatch>().Where(x => x.Layer != Layers.PlanMask)) g.Fill(h);
        foreach (var it in d.Items)
        {
            if (PrimCheck.Problem(it) is not null) continue;
            switch (it)
            {
                case Line l: g.Stroke(l.Layer, 0); g.Path(new[] { l.A, l.B }, false); g.Raw("S"); break;
                case PLine pl: g.Stroke(pl.Layer, pl.Width); g.Path(pl.Pts, pl.Closed); g.Raw(pl.Closed ? "s" : "S"); break;
                case Circle c when c.Fill: g.FillColor(c.Layer); g.Circle(c.C, c.R); g.Raw("f"); break;
                case Circle c: g.Stroke(c.Layer, 0); g.Circle(c.C, c.R); g.Raw("S"); break;
                case Dim dm: g.Dim(dm); break;
                case Hatch hm when hm.Layer == Layers.PlanMask: g.Fill(hm, white: true); break;
            }
        }
        foreach (var t in d.Items.OfType<Text>())
            if (PrimCheck.Problem(t) is null) g.Text(t, Layers.Get(t.Layer));
        return g.ToString();
    }

    sealed class Gfx
    {
        readonly StringBuilder _sb = new(1 << 16);
        string? _stroke, _fill, _dash;
        double _lw = -1;

        public void Raw(string s) => _sb.Append(s).Append('\n');
        public override string ToString() => _sb.ToString();

        static string Rgb(Layers.Def d) => $"{F(d.R / 255.0)} {F(d.G / 255.0)} {F(d.B / 255.0)}";

        public void Stroke(string layer, double width)
        {
            var d = Layers.Get(layer);
            var c = Rgb(d);
            if (c != _stroke) { Raw(c + " RG"); _stroke = c; }
            double lw = width > 0 ? width : Math.Max(0.1, d.Lw);
            if (Math.Abs(lw - _lw) > 1e-6) { Raw(F(lw) + " w"); _lw = lw; }
            // vijat e ndërprera në mm letre, si te pamja SVG e pluginit
            var dash = d.Ltype switch
            {
                "CENTER" => "[8 1.5 1.5 1.5] 0 d",
                "HIDDEN" => "[2 1] 0 d",
                "DASHED" => "[3 1.5] 0 d",
                _ => "[] 0 d",
            };
            if (dash != _dash) { Raw(dash); _dash = dash; }
        }

        void Black(double lw)
        {
            if (_stroke != "0 0 0") { Raw("0 0 0 RG"); _stroke = "0 0 0"; }
            if (Math.Abs(lw - _lw) > 1e-6) { Raw(F(lw) + " w"); _lw = lw; }
            if (_dash != "[] 0 d") { Raw("[] 0 d"); _dash = "[] 0 d"; }
        }

        public void FillColor(string layer) => FillRgb(Rgb(Layers.Get(layer)));
        void FillRgb(string c) { if (c != _fill) { Raw(c + " rg"); _fill = c; } }

        public void Path(IReadOnlyList<P2> pts, bool closed)
        {
            for (int i = 0; i < pts.Count; i++) Raw($"{F(pts[i].X)} {F(pts[i].Y)} {(i == 0 ? "m" : "l")}");
            if (closed) Raw("h");
        }

        public void Circle(P2 c, double r)
        {
            const double k = 0.5522847498;
            double x = c.X, y = c.Y, q = r * k;
            Raw($"{F(x + r)} {F(y)} m");
            Raw($"{F(x + r)} {F(y + q)} {F(x + q)} {F(y + r)} {F(x)} {F(y + r)} c");
            Raw($"{F(x - q)} {F(y + r)} {F(x - r)} {F(y + q)} {F(x - r)} {F(y)} c");
            Raw($"{F(x - r)} {F(y - q)} {F(x - q)} {F(y - r)} {F(x)} {F(y - r)} c");
            Raw($"{F(x + q)} {F(y - r)} {F(x + r)} {F(y - q)} {F(x + r)} {F(y)} c");
            Raw("h");
        }

        public void Fill(Hatch h, bool white = false)
        {
            if (PrimCheck.Loop(h.Boundary) is not { } loop) return;
            if (white) FillRgb("1 1 1"); else FillColor(h.Layer);
            Path(loop, true);
            foreach (var hole in h.Holes) if (PrimCheck.Loop(hole) is { } hl) Path(hl, true);
            Raw(h.Holes.Count > 0 ? "f*" : "f");
        }

        /// <summary>Kuota si te pamja SVG: vijat ndihmëse, vija e kuotës, shenjat e pjerrëta 0.35, teksti 1.8 mbi vijë.</summary>
        public void Dim(Dim d)
        {
            var n = d.N; var u = (d.B - d.A).Unit;
            double ext = d.Off >= 0 ? 1.5 : -1.5;
            Black(0.13);
            void L(P2 a, P2 b) { Raw($"{F(a.X)} {F(a.Y)} m {F(b.X)} {F(b.Y)} l S"); }
            L(d.A + n * Math.Sign(d.Off) * 0.8, d.DA + n * ext);
            L(d.B + n * Math.Sign(d.Off) * 0.8, d.DB + n * ext);
            L(d.DA - u * 1.2, d.DB + u * 1.2);
            var m = (d.DA + d.DB) / 2;
            if (d.Shift != 0)
            {
                m += u * d.Shift;
                var end = d.Shift > 0 ? d.DB : d.DA;
                L(end, m + u * Math.Sign(d.Shift) * TextMetrics.Width(d.Value, d.TextH) / 2);
            }
            Black(0.35);
            var tick = (u + n).Unit * 1.0;
            L(d.DA - tick, d.DA + tick);
            L(d.DB - tick, d.DB + tick);
            double ang = Math.Atan2(u.Y, u.X);
            if (ang > Math.PI / 2 + 1e-6 || ang <= -Math.PI / 2 + 1e-6) ang += Math.PI;
            var up = new P2(-Math.Sin(ang), Math.Cos(ang));
            Text(new Text(m + up * 0.6, d.TextH, d.Value, Layers.Dim, HA.Center, VA.Bottom, ang), Layers.Get(Layers.Dim));
        }

        public void Text(Text t, Layers.Def layer)
        {
            double w = t.Width;
            double dx = t.Ha switch { HA.Left => 0, HA.Center => -w / 2, _ => -w };
            double dy = t.Va switch { VA.Bottom => 0, VA.Middle => -t.H / 2, _ => -t.H };
            var p = t.At + new P2(dx, dy).Rot(t.Rot);
            double cs = Math.Cos(t.Rot), sn = Math.Sin(t.Rot), size = t.H / 0.716;
            FillRgb(Rgb(layer));
            var runs = Runs(PrimCheck.CleanText(t.S), t.Bold);
            Raw($"BT {F(cs)} {F(sn)} {F(-sn)} {F(cs)} {F(p.X)} {F(p.Y)} Tm");
            foreach (var (font, bytes) in runs) Raw($"/{font} {F(size)} Tf {PdfWriter.Bytes(bytes)} Tj");
            Raw("ET");
        }

        /// <summary>
        /// Teksti në copa sipas shkronjës: Helvetica (WinAnsi: ë, ç, Ø, ×, ÷, °, ², ·, –) dhe Symbol për ≥ ≤ ≈ e shkronjat greke
        /// (νd, ωwd, ρ, φ, Σ …), ZapfDingbats për ✓ ✗, trekëndëshat ◄ ►. Çfarë s'ka në asnjërën bëhet "?" (<see cref="Shows"/>).
        /// </summary>
        static List<(string Font, byte[] Bytes)> Runs(string s, bool bold)
        {
            var res = new List<(string, List<byte>)>();
            string main = bold ? "F2" : "F1";
            foreach (var ch in s)
            {
                string font; byte b;
                if (WinAnsi(ch) is { } wa) { font = main; b = wa; }
                else if (SymbolCode(ch) is { } sy) { font = "F3"; b = sy; }
                else if (Marks.TryGetValue(ch, out var mk)) (font, b) = mk;
                else { font = main; b = (byte)'?'; }
                if (res.Count == 0 || res[^1].Item1 != font) res.Add((font, new List<byte>()));
                res[^1].Item2.Add(b);
            }
            return res.Select(r => (r.Item1, r.Item2.ToArray())).ToList();
        }
    }

    static readonly Dictionary<char, byte> Win8x = new()
    {
        ['€'] = 0x80, ['‚'] = 0x82, ['ƒ'] = 0x83, ['„'] = 0x84, ['…'] = 0x85, ['†'] = 0x86, ['‡'] = 0x87, ['ˆ'] = 0x88, ['‰'] = 0x89,
        ['Š'] = 0x8A, ['‹'] = 0x8B, ['Œ'] = 0x8C, ['Ž'] = 0x8E, ['‘'] = 0x91, ['’'] = 0x92, ['“'] = 0x93, ['”'] = 0x94, ['•'] = 0x95,
        ['–'] = 0x96, ['—'] = 0x97, ['˜'] = 0x98, ['™'] = 0x99, ['š'] = 0x9A, ['›'] = 0x9B, ['œ'] = 0x9C, ['ž'] = 0x9E, ['Ÿ'] = 0x9F,
    };

    static byte? WinAnsi(char c)
    {
        if (c >= 0x20 && c < 0x7F) return (byte)c;
        if (c >= 0xA0 && c <= 0xFF) return (byte)c;
        return Win8x.TryGetValue(c, out var b) ? b : null;
    }

    static readonly Dictionary<char, byte> Sym = new()
    {
        ['≥'] = 0xB3, ['≤'] = 0xA3, ['≈'] = 0xBB, ['≠'] = 0xB9, ['∞'] = 0xA5, ['√'] = 0xD6, ['∑'] = 0xE5, ['→'] = 0xAE, ['←'] = 0xAC,
        ['↑'] = 0xAD, ['↔'] = 0xAB, ['↓'] = 0xAF, ['⇒'] = 0xDE, ['∅'] = 0xC6, ['⌀'] = 0xC6, ['′'] = 0xA2, ['″'] = 0xB2, ['∆'] = 0x44, ['−'] = 0x2D,
        ['α'] = 0x61, ['β'] = 0x62, ['γ'] = 0x67, ['δ'] = 0x64, ['ε'] = 0x65, ['ζ'] = 0x7A, ['η'] = 0x68, ['θ'] = 0x71, ['κ'] = 0x6B,
        ['λ'] = 0x6C, ['μ'] = 0x6D, ['ν'] = 0x6E, ['ξ'] = 0x78, ['π'] = 0x70, ['ρ'] = 0x72, ['σ'] = 0x73, ['τ'] = 0x74, ['φ'] = 0x66,
        ['χ'] = 0x63, ['ψ'] = 0x79, ['ω'] = 0x77, ['Γ'] = 0x47, ['Δ'] = 0x44, ['Θ'] = 0x51, ['Λ'] = 0x4C, ['Π'] = 0x50, ['Σ'] = 0x53,
        ['Φ'] = 0x46, ['Ψ'] = 0x59, ['Ω'] = 0x57,
    };

    static readonly Dictionary<char, (string Font, byte Code)> Marks = new()
    {
        ['✓'] = ("F4", 0x33), ['✔'] = ("F4", 0x34), ['✗'] = ("F4", 0x37), ['✘'] = ("F4", 0x38), ['●'] = ("F4", 0x6C), ['■'] = ("F4", 0x6E),
        ['▲'] = ("F4", 0x73), ['▼'] = ("F4", 0x74), ['◆'] = ("F4", 0x75), ['◄'] = ("F5", 60), ['◀'] = ("F5", 60), ['►'] = ("F5", 62), ['▶'] = ("F5", 62),
    };

    /// <summary>A ka PDF-ja një shkronjë për këtë shenjë (përndryshe del "?").</summary>
    public static bool Shows(char c) => WinAnsi(c) is not null || SymbolCode(c) is not null || Marks.ContainsKey(c);

    static byte? SymbolCode(char c) => Sym.TryGetValue(c, out var b) ? b : null;

    // ------------------------------------------------------------------ skedari PDF

    sealed class PdfWriter
    {
        readonly Stream _s;
        readonly SortedDictionary<int, long> _xref = new();
        long _pos;

        public PdfWriter(Stream s)
        {
            _s = s;
            Put("%PDF-1.4\n");
            PutBytes(new byte[] { (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n' });
        }

        void Put(string t) => PutBytes(Encoding.Latin1.GetBytes(t));
        void PutBytes(byte[] b) { _s.Write(b, 0, b.Length); _pos += b.Length; }

        public void Obj(int id, string body)
        {
            _xref[id] = _pos;
            Put($"{id} 0 obj\n{body}\nendobj\n");
        }

        public void Stream(int id, byte[] data, string dict)
        {
            _xref[id] = _pos;
            Put($"{id} 0 obj\n<< /Length {data.Length} {dict} >>\nstream\n");
            PutBytes(data);
            Put("\nendstream\nendobj\n");
        }

        public void End(int root, int info)
        {
            long x = _pos;
            int size = _xref.Keys.Max() + 1;
            var sb = new StringBuilder();
            sb.Append($"xref\n0 {size}\n0000000000 65535 f \n");
            for (int i = 1; i < size; i++)
                sb.Append(_xref.TryGetValue(i, out var p) ? $"{p:D10} 00000 n \n" : "0000000000 65535 f \n");
            sb.Append($"trailer\n<< /Size {size} /Root {root} 0 R /Info {info} 0 R >>\nstartxref\n{x}\n%%EOF\n");
            Put(sb.ToString());
        }

        /// <summary>Varg PDF (tekst me WinAnsi), me ( ) \ të shmangura.</summary>
        public static string Str(string s) => Bytes(s.Select(c => WinAnsi(c) ?? (byte)'?').ToArray());

        public static string Bytes(byte[] b)
        {
            var sb = new StringBuilder("(");
            foreach (var x in b)
            {
                if (x is (byte)'(' or (byte)')' or (byte)'\\') sb.Append('\\').Append((char)x);
                else if (x < 0x20 || x > 0x7E) sb.Append('\\').Append(Convert.ToString(x, 8).PadLeft(3, '0'));
                else sb.Append((char)x);
            }
            return sb.Append(')').ToString();
        }
    }
}
