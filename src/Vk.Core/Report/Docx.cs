using System.Globalization;
using System.IO.Compression;
using System.Text;
using Vk.Core.Drawing;
using Vk.Core.Schedule;

namespace Vk.Core.Report;

/// <summary>
/// Raporti si dokument Word (.docx), pa Word dhe pa biblioteka: titujt janë stile të vërteta (përmbajtja dhe navigimi punojnë), tabelat përsërisin
/// kokën te çdo faqe dhe rreshti nuk ndahet mes dy faqeve. Figurat i pikturon <paramref name="png"/>.
/// </summary>
public static class Docx
{
    const double TextW = 170;                                 // A4 me 20 mm anash
    const string Red = "B3261E", Ink = "1B1B1B", Sub = "5C5C5C", Grid = "D9D6CF", Head = "F3F1EC";

    /// <param name="png">Figura (elementet, fusha, gjerësia në piksel) si PNG; null kur nuk mund të pikturohet: mbetet titulli i saj.</param>
    public static void Save(ReportDoc d, string path, Func<IReadOnlyList<Prim>, Box, int, byte[]?> png)
    {
        string tmp = path + ".tmp"; try { File.WriteAllBytes(tmp, Bytes(d, png)); File.Move(tmp, path, true); } finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    public static byte[] Bytes(ReportDoc d, Func<IReadOnlyList<Prim>, Box, int, byte[]?> png)
    {
        const string Xml = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n", W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main", R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships",
                     Pkg = "http://schemas.openxmlformats.org/package/2006/relationships", Ns = $"xmlns:w=\"{W}\" xmlns:r=\"{R}\" xmlns:wp=\"http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:pic=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"";
        var pics = new List<byte[]>(); var b = new StringBuilder(); int fig = 0, tab = 0;
        string Pic(Figure f, double max, double high = 225)
        {
            double w = Math.Min(f.WidthMm, max), k = f.Area.H / Math.Max(1e-6, f.Area.W); if (w * k > high) w = high / k; if (png(f.Items, f.Area, (int)Math.Clamp(w / 25.4 * 230, 400, 2600)) is not { Length: > 0 } img) return "";
            pics.Add(img); int n = pics.Count; long cx = (long)(w * 36000), cy = (long)(w * k * 36000);
            return $"<w:r><w:drawing><wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\"><wp:extent cx=\"{cx}\" cy=\"{cy}\"/><wp:docPr id=\"{n}\" name=\"Figura {n}\" descr=\"{Xlsx.Esc(Plain(f.Caption))}\"/><a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic><pic:nvPicPr><pic:cNvPr id=\"{n}\" name=\"figura{n}.png\"/><pic:cNvPicPr/></pic:nvPicPr><pic:blipFill><a:blip r:embed=\"pic{n}\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill><pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{cx}\" cy=\"{cy}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr></pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r>";
        }

        // ---- kopertina
        b.Append(Par("Kopertina0", Run("VAEKU", $"<w:b/><w:color w:val=\"{Red}\"/><w:sz w:val=\"40\"/>"))).Append(Par("Kopertina1", Runs(d.Title))); if (d.Subtitle.Length > 0) b.Append(Par("Kopertina2", Runs(d.Subtitle)));
        if (d.Front is { } fr && Pic(fr, 160, 118) is { Length: > 0 } px) b.Append($"<w:p><w:pPr><w:spacing w:before=\"240\" w:after=\"240\"/><w:jc w:val=\"center\"/></w:pPr>{px}</w:p>");
        b.Append(FactsTable(d.Cover));
        // ---- përmbajtja: fushë e vërtetë, Word i vë numrat e faqeve kur hapet
        b.Append("<w:p><w:pPr><w:pStyle w:val=\"PermbajtjaTitull\"/><w:pageBreakBefore/></w:pPr><w:r><w:t>Përmbajtja</w:t></w:r></w:p>"); var toc = d.Chapters.Select((c, i) => (c, i)).ToList();
        for (int i = 0; i < toc.Count; i++)
        {
            var (c, k) = toc[i]; string start = i == 0 ? "<w:r><w:fldChar w:fldCharType=\"begin\"/></w:r><w:r><w:instrText xml:space=\"preserve\"> TOC \\o \"1-2\" \\h \\z \\u </w:instrText></w:r><w:r><w:fldChar w:fldCharType=\"separate\"/></w:r>" : "", end = i == toc.Count - 1 ? "<w:r><w:fldChar w:fldCharType=\"end\"/></w:r>" : "";
            b.Append($"<w:p><w:pPr><w:pStyle w:val=\"TOC1\"/></w:pPr>{start}<w:hyperlink w:anchor=\"kap{k}\"><w:r><w:t xml:space=\"preserve\">{Xlsx.Esc($"{c.No}   {c.Title}")}</w:t></w:r><w:r><w:tab/></w:r><w:r><w:fldChar w:fldCharType=\"begin\"/></w:r><w:r><w:instrText xml:space=\"preserve\"> PAGEREF kap{k} \\h </w:instrText></w:r><w:r><w:fldChar w:fldCharType=\"separate\"/></w:r><w:r><w:t> </w:t></w:r><w:r><w:fldChar w:fldCharType=\"end\"/></w:r></w:hyperlink>{end}</w:p>");
        }
        // ---- kapitujt
        foreach (var (c, k) in toc)
        {
            b.Append($"<w:p><w:pPr><w:pStyle w:val=\"Heading1\"/>{(c.NewPage ? "<w:pageBreakBefore/><w:spacing w:before=\"0\"/>" : "")}</w:pPr><w:bookmarkStart w:id=\"{k}\" w:name=\"kap{k}\"/><w:r><w:t xml:space=\"preserve\">{Xlsx.Esc($"{c.No}   {c.Title}")}</w:t></w:r><w:bookmarkEnd w:id=\"{k}\"/></w:p>");
            foreach (var x in c.Blocks)
                switch (x)
                {
                    case Para p: b.Append(Par(p.Small ? "Shenim" : null, Runs(p.Text))); break;
                    case Report.Head h: b.Append(Par($"Heading{Math.Clamp(h.Level, 2, 3)}", Runs(h.Text))); break;
                    case Facts f: b.Append(FactsTable(f.Rows)); break;
                    case Table t: if (t.Caption.Length > 0) b.Append(Par("Titulli", Runs($"**Tabela {++tab}.** {t.Caption}"))); b.Append(TableXml(t)); break;
                    case Figure f: var im = Pic(f, TextW); if (im.Length > 0) b.Append($"<w:p><w:pPr><w:keepNext/><w:spacing w:before=\"120\" w:after=\"60\"/><w:jc w:val=\"center\"/></w:pPr>{im}</w:p>"); b.Append(Par("TitulliFigura", Runs($"**Figura {++fig}.** {f.Caption}"))); break;
                    case Verdict v: b.Append(Box(v.Text, v.Ok ? "2E7D32" : Red, v.Ok ? "F1F7F1" : "FBEFEE")); break;
                    case Todo t: b.Append(Box("**Për t'u plotësuar:** " + t.Text, "B26A00", "FFF6DF")); break;
                    case PageBreak: b.Append("<w:p><w:r><w:br w:type=\"page\"/></w:r></w:p>"); break;
                }
        }
        string body = b.ToString(), foot = Xlsx.Esc(Plain(d.Subtitle.Length > 0 ? d.Subtitle : d.Title));
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            void Put(string name, string xml) { using var s = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false)); s.Write(Xml); s.Write(xml); }
            const string Ct = "application/vnd.openxmlformats-officedocument.wordprocessingml.";
            Put("[Content_Types].xml", $"<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Default Extension=\"png\" ContentType=\"image/png\"/><Override PartName=\"/word/document.xml\" ContentType=\"{Ct}document.main+xml\"/><Override PartName=\"/word/styles.xml\" ContentType=\"{Ct}styles+xml\"/><Override PartName=\"/word/settings.xml\" ContentType=\"{Ct}settings+xml\"/><Override PartName=\"/word/footer1.xml\" ContentType=\"{Ct}footer+xml\"/><Override PartName=\"/docProps/core.xml\" ContentType=\"application/vnd.openxmlformats-package.core-properties+xml\"/></Types>");
            Put("_rels/.rels", $"<Relationships xmlns=\"{Pkg}\"><Relationship Id=\"rId1\" Type=\"{R}/officeDocument\" Target=\"word/document.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties\" Target=\"docProps/core.xml\"/></Relationships>");
            Put("docProps/core.xml", $"<cp:coreProperties xmlns:cp=\"http://schemas.openxmlformats.org/package/2006/metadata/core-properties\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:dcterms=\"http://purl.org/dc/terms/\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"><dc:title>{Xlsx.Esc(Plain(d.Title))}</dc:title><dc:creator>VAEKU</dc:creator><dcterms:created xsi:type=\"dcterms:W3CDTF\">{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}</dcterms:created></cp:coreProperties>");
            Put("word/_rels/document.xml.rels", $"<Relationships xmlns=\"{Pkg}\"><Relationship Id=\"rId1\" Type=\"{R}/styles\" Target=\"styles.xml\"/><Relationship Id=\"rId2\" Type=\"{R}/settings\" Target=\"settings.xml\"/><Relationship Id=\"rId3\" Type=\"{R}/footer\" Target=\"footer1.xml\"/>" + string.Concat(pics.Select((_, i) => $"<Relationship Id=\"pic{i + 1}\" Type=\"{R}/image\" Target=\"media/figura{i + 1}.png\"/>")) + "</Relationships>");
            Put("word/settings.xml", $"<w:settings xmlns:w=\"{W}\"><w:updateFields w:val=\"true\"/><w:compat><w:compatSetting w:name=\"compatibilityMode\" w:uri=\"http://schemas.microsoft.com/office/word\" w:val=\"15\"/></w:compat></w:settings>");
            Put("word/footer1.xml", $"<w:ftr {Ns}><w:p><w:pPr><w:pBdr><w:top w:val=\"single\" w:sz=\"4\" w:space=\"6\" w:color=\"{Grid}\"/></w:pBdr><w:tabs><w:tab w:val=\"right\" w:pos=\"{Tw(TextW)}\"/></w:tabs><w:spacing w:after=\"0\"/></w:pPr><w:r><w:rPr><w:color w:val=\"{Sub}\"/><w:sz w:val=\"17\"/></w:rPr><w:t xml:space=\"preserve\">VAEKU · {foot}</w:t></w:r><w:r><w:rPr><w:color w:val=\"{Sub}\"/><w:sz w:val=\"17\"/></w:rPr><w:tab/><w:fldChar w:fldCharType=\"begin\"/></w:r><w:r><w:instrText xml:space=\"preserve\"> PAGE </w:instrText></w:r><w:r><w:fldChar w:fldCharType=\"separate\"/></w:r><w:r><w:rPr><w:color w:val=\"{Sub}\"/><w:sz w:val=\"17\"/></w:rPr><w:t>1</w:t></w:r><w:r><w:fldChar w:fldCharType=\"end\"/></w:r></w:p></w:ftr>");
            Put("word/styles.xml", Styles(W));
            Put("word/document.xml", $"<w:document {Ns}><w:body>{body}<w:sectPr><w:footerReference w:type=\"default\" r:id=\"rId3\"/><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1134\" w:right=\"1134\" w:bottom=\"1134\" w:left=\"1134\" w:header=\"567\" w:footer=\"567\" w:gutter=\"0\"/><w:titlePg/></w:sectPr></w:body></w:document>");
            for (int i = 0; i < pics.Count; i++) { using var s = zip.CreateEntry($"word/media/figura{i + 1}.png", CompressionLevel.NoCompression).Open(); s.Write(pics[i]); }
        }
        return ms.ToArray();
    }

    static int Tw(double mm) => (int)Math.Round(mm / 25.4 * 1440);

    // ================================================================= paragrafët

    static string Par(string? style, string runs, string more = "") => $"<w:p><w:pPr>{(style is null ? "" : $"<w:pStyle w:val=\"{style}\"/>")}{more}</w:pPr>{runs}</w:p>";
    static string Run(string s, string props = "") => $"<w:r>{(props.Length > 0 ? $"<w:rPr>{props}</w:rPr>" : "")}<w:t xml:space=\"preserve\">{Xlsx.Esc(s)}</w:t></w:r>";

    /// <summary>Copat e një teksti: të trasha, poshtë ose lart.</summary>
    public static IEnumerable<(string S, bool Bold, int Shift)> Parts(string t)
    {
        bool bold = false; var cur = new StringBuilder(); var res = new List<(string, bool, int)>(); void Cut(int shift = 0) { if (cur.Length > 0) res.Add((cur.ToString(), bold, shift)); cur.Clear(); }
        for (int i = 0; i < t.Length; i++)
        {
            if (t[i] == '*' && i + 1 < t.Length && t[i + 1] == '*') { Cut(); bold = !bold; i++; continue; }
            if (t[i] is '_' or '^' && i + 1 < t.Length && t[i + 1] == '{' && t.IndexOf('}', i) is > 0 and var e) { Cut(); cur.Append(t, i + 2, e - i - 2); Cut(t[i] == '_' ? -1 : 1); i = e; continue; }
            cur.Append(t[i]);
        }
        Cut(); return res;
    }
    public static string Plain(string t) => string.Concat(Parts(t).Select(p => p.S));

    static string Runs(string t, string props = "") => string.Concat(Parts(t).Select(p => Run(p.S, (p.Bold ? "<w:b/>" : "") + props + (p.Shift == 0 ? "" : $"<w:vertAlign w:val=\"{(p.Shift < 0 ? "subscript" : "superscript")}\"/>"))));

    static string Box(string t, string color, string fill) => $"<w:p><w:pPr><w:keepLines/><w:pBdr><w:left w:val=\"single\" w:sz=\"24\" w:space=\"8\" w:color=\"{color}\"/></w:pBdr><w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"{fill}\"/><w:spacing w:before=\"140\" w:after=\"140\"/><w:ind w:left=\"200\"/></w:pPr>{Runs(t)}</w:p>";

    // ================================================================= tabelat

    static string FactsTable(IReadOnlyList<(string Name, string Value)> rows)
    {
        if (rows.Count == 0) return ""; int a = Tw(62), v = Tw(TextW) - a;
        return $"<w:tbl><w:tblPr><w:tblW w:w=\"{a + v}\" w:type=\"dxa\"/><w:tblLayout w:type=\"fixed\"/>{Margins}</w:tblPr><w:tblGrid><w:gridCol w:w=\"{a}\"/><w:gridCol w:w=\"{v}\"/></w:tblGrid>" + string.Concat(rows.Select(r =>
            $"<w:tr><w:trPr><w:cantSplit/></w:trPr>{Cell(a, "l", Runs(r.Name, $"<w:color w:val=\"{Sub}\"/>"), Line)}{Cell(v, "l", r.Value.Length > 0 ? Runs(r.Value) : Run("plotësohet", "<w:color w:val=\"B26A00\"/>"), Line, r.Value.Length > 0 ? null : "FFF6DF")}</w:tr>")) + "</w:tbl>" + Gap;
    }

    const string Margins = "<w:tblCellMar><w:top w:w=\"45\" w:type=\"dxa\"/><w:left w:w=\"80\" w:type=\"dxa\"/><w:bottom w:w=\"45\" w:type=\"dxa\"/><w:right w:w=\"80\" w:type=\"dxa\"/></w:tblCellMar>", Gap = "<w:p><w:pPr><w:spacing w:after=\"60\"/></w:pPr></w:p>";
    const string Line = $"<w:bottom w:val=\"single\" w:sz=\"4\" w:space=\"0\" w:color=\"{Grid}\"/>", Strong = $"<w:bottom w:val=\"single\" w:sz=\"8\" w:space=\"0\" w:color=\"{Ink}\"/>";

    static string Cell(int w, string align, string runs, string border, string? fill = null, bool keep = false) => $"<w:tc><w:tcPr><w:tcW w:w=\"{w}\" w:type=\"dxa\"/><w:tcBorders>{border}</w:tcBorders>{(fill is null ? "" : $"<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"{fill}\"/>")}<w:vAlign w:val=\"center\"/></w:tcPr><w:p><w:pPr><w:pStyle w:val=\"Qeliza\"/>{(keep ? "<w:keepNext/>" : "")}<w:jc w:val=\"{(align == "r" ? "right" : align == "c" ? "center" : "left")}\"/></w:pPr>{runs}</w:p></w:tc>";

    static string TableXml(Table t)
    {
        double sum = t.Widths.Sum(); var w = t.Widths.Select(x => Tw(TextW * x / sum)).ToArray(); string Al(int i) => i < t.Aligns.Length ? t.Aligns[i].ToString() : "l"; var b = new StringBuilder($"<w:tbl><w:tblPr><w:tblW w:w=\"{w.Sum()}\" w:type=\"dxa\"/><w:tblLayout w:type=\"fixed\"/>{Margins}</w:tblPr><w:tblGrid>{string.Concat(w.Select(x => $"<w:gridCol w:w=\"{x}\"/>"))}</w:tblGrid>");
        b.Append("<w:tr><w:trPr><w:cantSplit/><w:tblHeader/></w:trPr>").Append(string.Concat(t.Heads.Select((h, i) => Cell(w[i], Al(i), Runs(h, "<w:b/>"), Strong, Head, true)))).Append("</w:tr>");
        for (int j = 0; j < t.Rows.Count; j++)
        {
            bool bold = t.Strong?.Contains(j) == true; b.Append("<w:tr><w:trPr><w:cantSplit/></w:trPr>");
            for (int i = 0; i < w.Length; i++) { string s = i < t.Rows[j].Count ? t.Rows[j][i] : "", c = s.StartsWith('✓') ? "<w:color w:val=\"2E7D32\"/>" : s.StartsWith('✗') ? $"<w:color w:val=\"{Red}\"/>" : ""; b.Append(Cell(w[i], Al(i), s.Length == 0 ? "" : Runs(s, (bold ? "<w:b/>" : "") + c), Line, bold ? "FAF9F6" : null, j < 2)); }
            b.Append("</w:tr>");
        }
        return b.Append("</w:tbl>").Append(Gap).ToString();
    }

    static string Styles(string ns)
    {
        string S(string id, string name, string ppr, string rpr, string based = "Normal", string next = "") => $"<w:style w:type=\"paragraph\" w:styleId=\"{id}\"><w:name w:val=\"{name}\"/>{(based.Length > 0 ? $"<w:basedOn w:val=\"{based}\"/>" : "")}{(next.Length > 0 ? $"<w:next w:val=\"{next}\"/>" : "")}<w:qFormat/><w:pPr>{ppr}</w:pPr><w:rPr>{rpr}</w:rPr></w:style>";
        return $"<w:styles xmlns:w=\"{ns}\"><w:docDefaults><w:rPrDefault><w:rPr><w:rFonts w:ascii=\"Calibri\" w:hAnsi=\"Calibri\" w:cs=\"Calibri\" w:eastAsia=\"Calibri\"/><w:color w:val=\"{Ink}\"/><w:sz w:val=\"21\"/><w:szCs w:val=\"21\"/><w:lang w:val=\"sq-AL\"/></w:rPr></w:rPrDefault><w:pPrDefault><w:pPr><w:spacing w:after=\"110\" w:line=\"264\" w:lineRule=\"auto\"/></w:pPr></w:pPrDefault></w:docDefaults>" +
            "<w:style w:type=\"paragraph\" w:default=\"1\" w:styleId=\"Normal\"><w:name w:val=\"Normal\"/><w:qFormat/></w:style>" +
            S("Heading1", "heading 1", "<w:keepNext/><w:spacing w:before=\"560\" w:after=\"200\"/><w:outlineLvl w:val=\"0\"/>", $"<w:b/><w:color w:val=\"{Red}\"/><w:sz w:val=\"36\"/>", next: "Normal") + S("Heading2", "heading 2", "<w:keepNext/><w:spacing w:before=\"300\" w:after=\"110\"/><w:outlineLvl w:val=\"1\"/>", "<w:b/><w:sz w:val=\"26\"/>", next: "Normal") + S("Heading3", "heading 3", "<w:keepNext/><w:spacing w:before=\"220\" w:after=\"80\"/><w:outlineLvl w:val=\"2\"/>", "<w:b/><w:sz w:val=\"22\"/>", next: "Normal") +
            S("Kopertina0", "Kopertina firma", "<w:spacing w:before=\"900\" w:after=\"500\"/>", "") + S("Kopertina1", "Kopertina titulli", "<w:spacing w:after=\"80\"/>", "<w:b/><w:sz w:val=\"52\"/>") + S("Kopertina2", "Kopertina objekti", "<w:spacing w:after=\"300\"/>", $"<w:color w:val=\"{Sub}\"/><w:sz w:val=\"30\"/>") + S("PermbajtjaTitull", "Permbajtja titulli", "<w:spacing w:after=\"200\"/>", $"<w:b/><w:color w:val=\"{Red}\"/><w:sz w:val=\"36\"/>") +
            S("TOC1", "toc 1", $"<w:tabs><w:tab w:val=\"right\" w:leader=\"dot\" w:pos=\"{Tw(TextW)}\"/></w:tabs><w:spacing w:before=\"70\" w:after=\"40\"/>", "") + S("TOC2", "toc 2", $"<w:tabs><w:tab w:val=\"right\" w:leader=\"dot\" w:pos=\"{Tw(TextW)}\"/></w:tabs><w:spacing w:after=\"20\"/><w:ind w:left=\"400\"/>", $"<w:color w:val=\"{Sub}\"/><w:sz w:val=\"19\"/>") +
            S("Titulli", "Titulli i tabeles", "<w:keepNext/><w:spacing w:before=\"200\" w:after=\"80\"/>", "<w:sz w:val=\"20\"/>") + S("TitulliFigura", "Titulli i figures", "<w:spacing w:after=\"200\"/><w:jc w:val=\"center\"/>", $"<w:color w:val=\"{Sub}\"/><w:sz w:val=\"19\"/>") + S("Shenim", "Shenim", "", $"<w:color w:val=\"{Sub}\"/><w:sz w:val=\"18\"/>") + S("Qeliza", "Qeliza e tabeles", "<w:spacing w:after=\"0\" w:line=\"240\" w:lineRule=\"auto\"/>", "<w:sz w:val=\"18\"/>") + "</w:styles>";
    }
}
