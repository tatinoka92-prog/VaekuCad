using System.Globalization;
using System.IO.Compression;
using System.Text;
using Vk.Core.Drawing;
using Sketch = Vk.Core.Drawing.Drawing;

namespace Vk.Core.Schedule;

/// <summary>Pamja e një qelize. Ngjyrat RRGGBB; <paramref name="Fmt"/> = formati i numrit i Excel-it.</summary>
public sealed record XStyle(string Fmt = "", bool Bold = false, double Size = 10, string Color = "", string Fill = "", bool Border = false,
                            HA Align = HA.Left, bool Wrap = false, bool Italic = false);

/// <summary>
/// Shkruan një libër Excel (.xlsx) pa asnjë program apo librari tjetër: qeliza, formula me vlerën e llogaritur, gjerësi, bashkime,
/// filtra dhe skica të vizatuara si forma vektoriale.
/// </summary>
public sealed class Xlsx
{
    public string Title { get; init; } = "";
    readonly List<Sheet> _sheets = new();
    readonly List<XStyle> _styles = new() { new XStyle() };
    readonly Dictionary<XStyle, int> _styleNo = new() { [new XStyle()] = 0 };

    public IReadOnlyList<Sheet> Sheets => _sheets;

    int StyleNo(XStyle s)
    {
        if (_styleNo.TryGetValue(s, out int n)) return n;
        _styles.Add(s); return _styleNo[s] = _styles.Count - 1;
    }

    /// <summary>Fletë e re; emri pastrohet nga shenjat që Excel-i nuk i pranon dhe shkurtohet në 31 shkronja.</summary>
    public Sheet Add(string name, params double[] widthsMm)
    {
        name = new string(name.Select(c => "[]:*?/\\".Contains(c) ? ' ' : c).ToArray()).Trim('\'', ' ');
        if (name.Length > 31) name = name[..31];
        string n = name; for (int i = 2; _sheets.Any(s => s.Name.Equals(n, StringComparison.OrdinalIgnoreCase)); i++) n = $"{name[..Math.Min(name.Length, 28)]} {i}";
        var sh = new Sheet(this, n, widthsMm); _sheets.Add(sh); return sh;
    }

    public sealed class Sheet
    {
        readonly Xlsx _x;
        internal readonly double[] Widths;
        internal readonly SortedDictionary<int, SortedDictionary<int, (object? V, string? F, int S)>> Cells = new();
        internal readonly Dictionary<int, double> Heights = new();
        internal readonly List<string> Merges = new();
        internal readonly SortedSet<int> Breaks = new();
        internal readonly List<(int R, int C, Sketch D, Box Cell)> Shapes = new();
        public string Name { get; }
        /// <summary>Rreshtat e parë që nuk lëvizin dhe përsëriten në çdo faqe të printuar.</summary>
        public int Freeze { get; set; }
        /// <summary>"A5:K120": filtri automatik.</summary>
        public string? Filter { get; set; }
        public bool Landscape { get; set; } = true;

        internal Sheet(Xlsx x, string name, double[] widths) { _x = x; Name = name; Widths = widths; }

        public void Set(int r, int c, object? v, XStyle? s = null) => Put(r, c, (v, null, _x.StyleNo(s ?? new XStyle())));
        /// <summary>Formulë (pa "="), me vlerën e llogaritur tashmë, që tabela të lexohet edhe pa rillogaritje.</summary>
        public void Calc(int r, int c, string formula, double value, XStyle? s = null) => Put(r, c, (value, formula, _x.StyleNo(s ?? new XStyle())));
        void Put(int r, int c, (object?, string?, int) cell) { if (!Cells.TryGetValue(r, out var row)) Cells[r] = row = new(); row[c] = cell; }
        public void Row(int r, int c, XStyle s, params object?[] v) { for (int i = 0; i < v.Length; i++) Set(r, c + i, v[i], s); }
        public void Merge(int r1, int c1, int r2, int c2) => Merges.Add($"{A1(r1, c1)}:{A1(r2, c2)}");
        public void Height(int r, double mm) => Heights[r] = mm;
        /// <summary>Faqe e re para rreshtit r kur printohet.</summary>
        public void BreakBefore(int r) => Breaks.Add(r - 1);
        /// <summary>Lartësia e rreshtave që zë një faqe A4 pas zvogëlimit në gjerësi, pa kokën që përsëritet (mm).</summary>
        public double PageRows { get { double w = Widths.Sum(), k = Math.Min(1, ((Landscape ? 297 : 210) - 20.4) / Math.Max(w, 1)); return ((Landscape ? 210 : 297) - 28) / k - Enumerable.Range(1, Freeze).Sum(r => Heights.GetValueOrDefault(r, 5.3)); } }
        /// <summary>Vizatimi (mm brenda <paramref name="cell"/>) si formë vektoriale mbi qelizën r, c.</summary>
        public void Draw(int r, int c, Sketch d, Box cell) => Shapes.Add((r, c, d, cell));
        /// <summary>Emri i fletës për një formulë te një fletë tjetër.</summary>
        public string Ref => "'" + Name.Replace("'", "''") + "'!";
    }

    /// <summary>"B7" nga rreshti dhe kolona (nga 1).</summary>
    public static string A1(int r, int c) => Col(c) + r.ToString(CultureInfo.InvariantCulture);
    public static string Col(int c) { string s = ""; while (c > 0) { c--; s = (char)('A' + c % 26) + s; c /= 26; } return s; }

    static string N(double v) => Math.Round(v, 10).ToString("0.##########", CultureInfo.InvariantCulture);
    internal static string Esc(string s)
    {
        var b = new StringBuilder(s.Length + 8);
        foreach (char c in s)
            b.Append(c switch { '&' => "&amp;", '<' => "&lt;", '>' => "&gt;", '"' => "&quot;", _ when c < 32 && c is not ('\t' or '\n') => "", '\uFFFE' or '\uFFFF' => "", _ => c.ToString() });
        return b.ToString();
    }

    public void Save(string path)
    {
        // te një skedar i përkohshëm pranë tij: kur diçka dështon, skedari i vjetër mbetet i paprekur
        string tmp = path + ".tmp";
        try { File.WriteAllBytes(tmp, Bytes()); File.Move(tmp, path, true); }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    public byte[] Bytes()
    {
        const string Xml = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n";
        const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main", Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships",
                     Pkg = "http://schemas.openxmlformats.org/package/2006/relationships";
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            void W(string name, string body) { using var s = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false)); s.Write(Xml); s.Write(body); }
            var draws = _sheets.Select((s, i) => (S: s, I: i + 1)).Where(t => t.S.Shapes.Count > 0).ToList();
            W("[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
                "<Override PartName=\"/docProps/core.xml\" ContentType=\"application/vnd.openxmlformats-package.core-properties+xml\"/>" +
                string.Concat(_sheets.Select((_, i) => $"<Override PartName=\"/xl/worksheets/sheet{i + 1}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>")) +
                string.Concat(draws.Select(d => $"<Override PartName=\"/xl/drawings/drawing{d.I}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.drawing+xml\"/>")) + "</Types>");
            W("_rels/.rels", $"<Relationships xmlns=\"{Pkg}\"><Relationship Id=\"rId1\" Type=\"{Rel}/officeDocument\" Target=\"xl/workbook.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties\" Target=\"docProps/core.xml\"/></Relationships>");
            W("docProps/core.xml", "<cp:coreProperties xmlns:cp=\"http://schemas.openxmlformats.org/package/2006/metadata/core-properties\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:dcterms=\"http://purl.org/dc/terms/\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">" +
                $"<dc:title>{Esc(Title)}</dc:title><dc:creator>VAEKU</dc:creator><dcterms:created xsi:type=\"dcterms:W3CDTF\">{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}</dcterms:created></cp:coreProperties>");
            var names = new StringBuilder();
            for (int i = 0; i < _sheets.Count; i++)
            {
                var s = _sheets[i];
                if (s.Filter is { } f) names.Append($"<definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"{i}\" hidden=\"1\">{Esc(s.Ref + Abs(f))}</definedName>");
                if (s.Freeze > 0) names.Append($"<definedName name=\"_xlnm.Print_Titles\" localSheetId=\"{i}\">{Esc($"{s.Ref}$1:${s.Freeze}")}</definedName>");
            }
            W("xl/workbook.xml", $"<workbook xmlns=\"{Main}\" xmlns:r=\"{Rel}\"><bookViews><workbookView activeTab=\"0\"/></bookViews><sheets>" +
                string.Concat(_sheets.Select((s, i) => $"<sheet name=\"{Esc(s.Name)}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>")) + "</sheets>" +
                (names.Length > 0 ? $"<definedNames>{names}</definedNames>" : "") + "<calcPr calcId=\"191029\" fullCalcOnLoad=\"1\"/></workbook>");
            W("xl/_rels/workbook.xml.rels", $"<Relationships xmlns=\"{Pkg}\">" + string.Concat(_sheets.Select((_, i) => $"<Relationship Id=\"rId{i + 1}\" Type=\"{Rel}/worksheet\" Target=\"worksheets/sheet{i + 1}.xml\"/>")) +
                $"<Relationship Id=\"rId{_sheets.Count + 1}\" Type=\"{Rel}/styles\" Target=\"styles.xml\"/></Relationships>");
            W("xl/styles.xml", Styles(Main));
            for (int i = 0; i < _sheets.Count; i++)
            {
                W($"xl/worksheets/sheet{i + 1}.xml", SheetXml(_sheets[i], i == 0, Main, Rel));
                if (_sheets[i].Shapes.Count == 0) continue;
                W($"xl/worksheets/_rels/sheet{i + 1}.xml.rels", $"<Relationships xmlns=\"{Pkg}\"><Relationship Id=\"rId1\" Type=\"{Rel}/drawing\" Target=\"../drawings/drawing{i + 1}.xml\"/></Relationships>");
                W($"xl/drawings/drawing{i + 1}.xml", Shapes(_sheets[i]));
            }
        }
        return ms.ToArray();
    }

    static string Abs(string range) => string.Join(":", range.Split(':').Select(a => { int k = a.TakeWhile(char.IsLetter).Count(); return $"${a[..k]}${a[k..]}"; }));

    string Styles(string main)
    {
        // formatet, shkronjat, mbushjet dhe kornizat pa përsëritje
        var fmts = _styles.Select(s => s.Fmt).Where(f => f.Length > 0).Distinct().ToList();
        var fonts = _styles.Select(s => (s.Bold, s.Italic, s.Size, s.Color)).Distinct().ToList();
        var fills = _styles.Select(s => s.Fill).Where(f => f.Length > 0).Distinct().ToList();
        var b = new StringBuilder($"<styleSheet xmlns=\"{main}\">");
        if (fmts.Count > 0) b.Append($"<numFmts count=\"{fmts.Count}\">").Append(string.Concat(fmts.Select((f, i) => $"<numFmt numFmtId=\"{164 + i}\" formatCode=\"{Esc(f)}\"/>"))).Append("</numFmts>");
        b.Append($"<fonts count=\"{fonts.Count}\">").Append(string.Concat(fonts.Select(f => "<font>" + (f.Bold ? "<b/>" : "") + (f.Italic ? "<i/>" : "") + $"<sz val=\"{N(f.Size)}\"/>" + (f.Color.Length > 0 ? $"<color rgb=\"FF{f.Color}\"/>" : "") + "<name val=\"Arial\"/><family val=\"2\"/></font>"))).Append("</fonts>");
        b.Append($"<fills count=\"{fills.Count + 2}\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>")
         .Append(string.Concat(fills.Select(f => $"<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF{f}\"/><bgColor indexed=\"64\"/></patternFill></fill>"))).Append("</fills>");
        string Edge(string e) => $"<{e} style=\"thin\"><color rgb=\"FFBFBFBF\"/></{e}>";
        b.Append("<borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border><border>" + Edge("left") + Edge("right") + Edge("top") + Edge("bottom") + "<diagonal/></border></borders>");
        b.Append("<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>").Append($"<cellXfs count=\"{_styles.Count}\">");
        foreach (var s in _styles)
            b.Append($"<xf numFmtId=\"{(s.Fmt.Length > 0 ? 164 + fmts.IndexOf(s.Fmt) : 0)}\" fontId=\"{fonts.IndexOf((s.Bold, s.Italic, s.Size, s.Color))}\" fillId=\"{(s.Fill.Length > 0 ? 2 + fills.IndexOf(s.Fill) : 0)}\" borderId=\"{(s.Border ? 1 : 0)}\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\">" +
                     $"<alignment horizontal=\"{(s.Align switch { HA.Center => "center", HA.Right => "right", _ => "left" })}\" vertical=\"center\"{(s.Border && s.Align != HA.Center ? " indent=\"1\"" : "")}{(s.Wrap ? " wrapText=\"1\"" : "")}/></xf>");
        return b.Append("</cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>").ToString();
    }

    static string SheetXml(Sheet s, bool first, string main, string rel)
    {
        var b = new StringBuilder($"<worksheet xmlns=\"{main}\" xmlns:r=\"{rel}\"><sheetPr><pageSetUpPr fitToPage=\"1\"/></sheetPr>");
        b.Append($"<sheetViews><sheetView showGridLines=\"0\"{(first ? " tabSelected=\"1\"" : "")} workbookViewId=\"0\">");
        if (s.Freeze > 0) b.Append($"<pane ySplit=\"{s.Freeze}\" topLeftCell=\"A{s.Freeze + 1}\" activePane=\"bottomLeft\" state=\"frozen\"/><selection pane=\"bottomLeft\" activeCell=\"A{s.Freeze + 1}\" sqref=\"A{s.Freeze + 1}\"/>");
        b.Append("</sheetView></sheetViews><sheetFormatPr defaultRowHeight=\"15\"/>");
        // gjerësia në "shkronja" të Arial/Calibri: (px − 5) / 7
        if (s.Widths.Length > 0) b.Append("<cols>").Append(string.Concat(s.Widths.Select((w, i) => $"<col min=\"{i + 1}\" max=\"{i + 1}\" width=\"{N((w * 96 / 25.4) / 7)}\" customWidth=\"1\"/>"))).Append("</cols>");
        b.Append("<sheetData>");
        foreach (var r in s.Cells.Keys.Union(s.Heights.Keys).OrderBy(x => x))
        {
            b.Append($"<row r=\"{r}\"").Append(s.Heights.TryGetValue(r, out double h) ? $" ht=\"{N(h * 72 / 25.4)}\" customHeight=\"1\"" : "").Append('>');
            if (s.Cells.TryGetValue(r, out var row))
                foreach (var (c, (v, f, st)) in row)
                {
                    string a = $"<c r=\"{A1(r, c)}\" s=\"{st}\"";
                    b.Append(v switch
                    {
                        null => a + "/>",
                        string t => a + $" t=\"inlineStr\"><is><t xml:space=\"preserve\">{Esc(t)}</t></is></c>",
                        _ when double.IsFinite(Convert.ToDouble(v, CultureInfo.InvariantCulture)) => a + ">" + (f is null ? "" : $"<f>{Esc(f)}</f>") + $"<v>{N(Convert.ToDouble(v, CultureInfo.InvariantCulture))}</v></c>",
                        _ => a + "/>",
                    });
                }
            b.Append("</row>");
        }
        b.Append("</sheetData>");
        if (s.Filter is { } flt) b.Append($"<autoFilter ref=\"{flt}\"/>");
        if (s.Merges.Count > 0) b.Append($"<mergeCells count=\"{s.Merges.Count}\">").Append(string.Concat(s.Merges.Select(m => $"<mergeCell ref=\"{m}\"/>"))).Append("</mergeCells>");
        b.Append("<pageMargins left=\"0.4\" right=\"0.4\" top=\"0.5\" bottom=\"0.6\" header=\"0.3\" footer=\"0.3\"/>");
        b.Append($"<pageSetup paperSize=\"9\" orientation=\"{(s.Landscape ? "landscape" : "portrait")}\" fitToWidth=\"1\" fitToHeight=\"0\"/><headerFooter><oddFooter>&amp;L&amp;8VAEKU&amp;C&amp;8&amp;A&amp;R&amp;8&amp;P / &amp;N</oddFooter></headerFooter>");
        if (s.Breaks.Count > 0) b.Append($"<rowBreaks count=\"{s.Breaks.Count}\" manualBreakCount=\"{s.Breaks.Count}\">").Append(string.Concat(s.Breaks.Select(r => $"<brk id=\"{r}\" max=\"16383\" man=\"1\"/>"))).Append("</rowBreaks>");
        if (s.Shapes.Count > 0) b.Append("<drawing r:id=\"rId1\"/>");
        return b.Append("</worksheet>").ToString();
    }

    /// <summary>Skicat: vijat e një skice në një formë të vetme, tekstet në kuti pa kornizë.</summary>
    static string Shapes(Sheet s)
    {
        const string A = "http://schemas.openxmlformats.org/drawingml/2006/main", X = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        var b = new StringBuilder($"<xdr:wsDr xmlns:xdr=\"{X}\" xmlns:a=\"{A}\">");
        int id = 1;
        static long E(double mm) => (long)Math.Round(mm * 36000);
        foreach (var (r, c, d, cell) in s.Shapes)
        {
            double rowH = s.Heights.GetValueOrDefault(r, 5.3), colW = c <= s.Widths.Length ? s.Widths[c - 1] : 20;
            double k = Math.Min((colW - 1) / cell.W, (rowH - 1) / cell.H);
            double ox = (colW - cell.W * k) / 2, oy = (rowH - cell.H * k) / 2;
            P2 Q(P2 p) => new(ox + (p.X - cell.MinX) * k, oy + (cell.MaxY - p.Y) * k);
            string Anchor(double x, double y, double w, double h) =>
                $"<xdr:oneCellAnchor><xdr:from><xdr:col>{c - 1}</xdr:col><xdr:colOff>{E(Math.Max(0, x))}</xdr:colOff><xdr:row>{r - 1}</xdr:row><xdr:rowOff>{E(Math.Max(0, y))}</xdr:rowOff></xdr:from><xdr:ext cx=\"{E(w)}\" cy=\"{E(h)}\"/>";
            string Head(string name, bool text) => $"<xdr:sp macro=\"\" textlink=\"\"><xdr:nvSpPr><xdr:cNvPr id=\"{++id}\" name=\"{name} {id}\"/><xdr:cNvSpPr{(text ? " txBox=\"1\"" : "")}/></xdr:nvSpPr><xdr:spPr>";
            var lines = new List<(List<P2> P, bool Closed)>();
            foreach (var it in d.Items)
                if (it is PLine pl && pl.Pts.Count > 1) lines.Add((pl.Pts.Select(Q).ToList(), pl.Closed));
                else if (it is Line ln) lines.Add((new() { Q(ln.A), Q(ln.B) }, false));
                else if (it is Circle ci) lines.Add((Geo.CirclePts(ci.C, ci.R, 24).Select(Q).ToList(), true));
            if (lines.Count > 0)
            {
                double x0 = lines.Min(l => l.P.Min(p => p.X)), y0 = lines.Min(l => l.P.Min(p => p.Y)), w = Math.Max(0.1, lines.Max(l => l.P.Max(p => p.X)) - x0), h = Math.Max(0.1, lines.Max(l => l.P.Max(p => p.Y)) - y0);
                b.Append(Anchor(x0, y0, w, h)).Append(Head("Skica", false)).Append($"<a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{E(w)}\" cy=\"{E(h)}\"/></a:xfrm><a:custGeom><a:avLst/><a:gdLst/><a:ahLst/><a:cxnLst/><a:rect l=\"0\" t=\"0\" r=\"r\" b=\"b\"/><a:pathLst><a:path w=\"{E(w)}\" h=\"{E(h)}\" fill=\"none\">");
                foreach (var (p, closed) in lines)
                {
                    for (int i = 0; i < p.Count; i++) { string t = i == 0 ? "moveTo" : "lnTo"; b.Append($"<a:{t}><a:pt x=\"{E(p[i].X - x0)}\" y=\"{E(p[i].Y - y0)}\"/></a:{t}>"); }
                    if (closed) b.Append("<a:close/>");
                }
                b.Append("</a:path></a:pathLst></a:custGeom><a:noFill/><a:ln w=\"15875\"><a:solidFill><a:srgbClr val=\"8B0000\"/></a:solidFill><a:round/></a:ln></xdr:spPr></xdr:sp><xdr:clientData/></xdr:oneCellAnchor>");
            }
            foreach (var t in d.Items.OfType<Text>())
            {
                // lartësia e shkronjës së madhe → madhësia e shkrimit (Arial: 0.716)
                double pt = Math.Max(5, Math.Round(t.H * k / 0.716 * 72 / 25.4 * 2) / 2), w = t.Width * k + 1.5, h = pt * 25.4 / 72 * 1.25; var p = Q(t.At);
                double x = t.Ha switch { HA.Left => p.X, HA.Center => p.X - w / 2, _ => p.X - w }, cap = t.H * k;
                // kutia e tekstit është më e lartë se shkronja: mesi i shkronjës mbetet te mesi i kutisë
                double mid = t.Va switch { VA.Bottom => p.Y - cap / 2, VA.Middle => p.Y, _ => p.Y + cap / 2 };
                b.Append(Anchor(x, mid - h / 2, w, h)).Append(Head("Përmasa", true)).Append($"<a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{E(w)}\" cy=\"{E(h)}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:noFill/><a:ln><a:noFill/></a:ln></xdr:spPr>" +
                    $"<xdr:txBody><a:bodyPr wrap=\"none\" lIns=\"0\" tIns=\"0\" rIns=\"0\" bIns=\"0\" anchor=\"ctr\"/><a:lstStyle/><a:p><a:pPr algn=\"{(t.Ha switch { HA.Left => "l", HA.Center => "ctr", _ => "r" })}\"/><a:r><a:rPr lang=\"sq-AL\" sz=\"{(int)(pt * 100)}\"{(t.Bold ? " b=\"1\"" : "")}><a:solidFill><a:srgbClr val=\"000000\"/></a:solidFill><a:latin typeface=\"Arial\"/></a:rPr><a:t>{Esc(t.S)}</a:t></a:r></a:p></xdr:txBody></xdr:sp><xdr:clientData/></xdr:oneCellAnchor>");
            }
        }
        return b.Append("</xdr:wsDr>").ToString();
    }
}
