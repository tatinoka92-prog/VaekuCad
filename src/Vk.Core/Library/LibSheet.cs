using Vk.Core.Drawing;

namespace Vk.Core.Library;

using Dwg = Vk.Core.Drawing.Drawing;

/// <summary>
/// Fleta e një modeli të bibliotekës (K-BIB): majtas figura dhe poshtë saj ku përdoret e si vendoset; djathtas të dhënat, llogaritja me
/// formulë, numra dhe nen, dhe hekurat. Fleta më e vogël ku hyn.
/// </summary>
public static class LibSheet
{
    const double Right = 122, Gap = 8;

    public static Sheet Make(LibEntry e, LibResult r, LibValues v, string code)
    {
        var s = new Sheet { Code = code, Title = $"BIBLIOTEKA E ARMIMIT\n{e.Name.ToUpperInvariant()}", Key = e.Id, Scales = r.Scale.Length > 0 ? r.Scale : "pa shkallë" };
        s.Owners.Add(e.Id);
        s.Notes.Add($"Modeli {e.Id} ({e.Group}): {e.UseText.ToLowerInvariant()}.");
        if (e.UseNote.Length > 0) s.Notes.Add(e.UseNote);
        s.Notes.Add("Vlerat e rekomanduara të EN 1992-1-1 dhe EN 1998-1 (γc = 1.5, γs = 1.15, αcc = 1.0).");
        s.Notes.Add("Gjatësitë e hekurave rrumbullakosen në 5 cm; te stafat tepria shkon te grepat.");
        if (e.ShapeCode.Length > 0) s.Notes.Add($"Kodi i formës BS 8666: {e.ShapeCode}.");

        var pic = r.Picture.Normalized(); var pe = pic.Extents;
        var calc = CalcPanel(e, r, v, Right);
        double textW = Math.Max(pe.W, 200);
        var text = TextPanel(e, textW);
        double lw = Math.Max(pe.W, textW), lh = pe.H + 8 + text.Extents.H, rh = calc.Extents.H;
        s.Format = Formats.HOR.FirstOrDefault(f => lw + Gap + Right <= f.Area.W && Math.Max(lh, rh) <= f.Area.H) ?? Formats.HOR[^1];
        var a = s.Format.Area;
        s.Content.Blocks = true;
        pic.Name = "figura"; text.Name = "vendosja"; calc.Name = "llogaritja";
        // figura në mes të gjerësisë së lirë, llogaritja ngjitur me shiritin e titullit
        double lx = a.MinX + Math.Max(0, (a.W - Right - Gap - lw) / 2);
        s.Content.Add(pic, new P2(lx + (lw - pe.W) / 2 - pe.MinX, a.MaxY - pe.H - pe.MinY));
        var te = text.Extents;
        s.Content.Add(text, new P2(lx - te.MinX, a.MinY - te.MinY));
        var ce = calc.Extents;
        s.Content.Add(calc, new P2(a.MaxX - Right - ce.MinX, a.MaxY - ce.MaxY));
        return s;
    }

    static double Wrapped(Dwg d, P2 at, string s, double w, double h, string layer = Layers.Text, bool bold = false, string bullet = "")
    {
        double y = at.Y, ind = bullet.Length > 0 ? 3 : 0;
        if (bullet.Length > 0) d.T(new P2(at.X, y), h, bullet, layer, HA.Left, VA.Top);
        foreach (var ln in TitleBlock.Wrap(s, w - ind, h, bold)) { d.T(new P2(at.X + ind, y), h, ln, layer, HA.Left, VA.Top, 0, bold); y -= h * 1.5; }
        return at.Y - y;
    }

    static Dwg TextPanel(LibEntry e, double w)
    {
        var d = new Dwg();
        double cw = (w - 8) / 2;
        foreach (var (i, head, rows) in new[] { (0, "KU PËRDORET", e.Where.AsEnumerable()), (1, "SI VENDOSET", e.Place) })
        {
            double x = i * (cw + 8), y = 0;
            d.T(new P2(x, y), 2.4, head, Layers.Title, HA.Left, VA.Top, 0, true);
            d.L(new P2(x, y - 3.4), new P2(x + cw, y - 3.4), Layers.Thin);
            y -= 5;
            foreach (var s in rows) y -= Wrapped(d, new P2(x, y), s, cw, 1.9, bullet: "–") + 0.6;
        }
        return d;
    }

    static Dwg CalcPanel(LibEntry e, LibResult r, LibValues v, double w)
    {
        var d = new Dwg();
        double y = 0; const double h = 1.8;
        d.T(new P2(0, y), 3.2, $"{e.Id}  {e.Name}", Layers.Title, HA.Left, VA.Top, 0, true);
        y -= 5.6;
        string verdict = r.Ok switch { true => "TË GJITHA KONTROLLET KALOJNË", false => "KA KONTROLLE QË NUK KALOJNË", _ => "" };
        d.T(new P2(0, y), 2.1, e.UseText, e.Use == LibUse.KnowOnly ? Layers.Bar : Layers.Title, HA.Left, VA.Top, 0, true);
        if (verdict.Length > 0) d.T(new P2(w, y), 2.1, verdict, r.Ok == true ? Layers.Text : Layers.Bar, HA.Right, VA.Top, 0, true);
        y -= 4.6;
        // të dhënat: dy kolona
        d.L(new P2(0, y), new P2(w, y), Layers.Table); y -= 1.2;
        int half = (e.Inputs.Count + 1) / 2; double cw = w / 2;
        for (int i = 0; i < e.Inputs.Count; i++)
        {
            var inp = e.Inputs[i]; double x = i < half ? 0 : cw + 2, yy = y - i % half * 3.1;
            d.T(new P2(x, yy), h, inp.Label, Layers.Text, HA.Left, VA.Top);
            d.T(new P2(x + cw - 3, yy), h, ValueText(inp, v[inp.Key]), Layers.Text, HA.Right, VA.Top, 0, true);
        }
        y -= half * 3.1 + 0.6;
        d.L(new P2(0, y), new P2(w, y), Layers.Table); y -= 1.5;
        foreach (var l in r.Lines)
        {
            if (l.Kind == LineKind.Head) { y -= 1.2; d.T(new P2(0, y), 2.1, l.Text.ToUpperInvariant(), Layers.Title, HA.Left, VA.Top, 0, true); y -= 3.6; continue; }
            if (l.Kind == LineKind.Note) { y -= Wrapped(d, new P2(0, y), l.Text, w, h) + 0.4; continue; }
            d.T(new P2(0, y), h, l.Text, Layers.Text, HA.Left, VA.Top);
            d.T(new P2(w, y), h, l.Result, l.Ok == false ? Layers.Bar : Layers.Text, HA.Right, VA.Top, 0, true);
            y -= 2.7;
            string f = FormulaText(l);
            string right = l.Clause + (l.Ok is bool ok ? (l.Clause.Length > 0 ? "  " : "") + (ok ? "KALON" : "NUK KALON") : "");
            double rw = right.Length > 0 ? TextMetrics.Width(right, 1.5) + 2 : 0;
            if (right.Length > 0) d.T(new P2(w, y), 1.5, right, l.Ok == false ? Layers.Bar : Layers.Text, HA.Right, VA.Top);
            double used = f.Length > 0 ? Wrapped(d, new P2(2, y), f, w - 2 - rw, 1.5) : 0;
            y -= Math.Max(used, right.Length > 0 ? 2.25 : 0) + 0.7;
        }
        if (r.Bars.Count > 0)
        {
            y -= 2;
            d.T(new P2(0, y), 2.1, "HEKURAT PËR " + r.Per.ToUpperInvariant(), Layers.Title, HA.Left, VA.Top, 0, true); y -= 3.8;
            double[] x = { 0, 10, 58, 74, 92, w };
            string[] hd = { "Nr", "Emri", "Ø", "n", "L (cm)", "P (kg)" };
            void Row(string[] c, bool b)
            {
                for (int i = 0; i < 6; i++) d.T(new P2(i < 2 ? x[i] : i == 5 ? w : x[i] + 10, y), h, c[i], Layers.Text, i < 2 ? HA.Left : HA.Right, VA.Top, 0, b);
                y -= 3.0;
            }
            Row(hd, true); d.L(new P2(0, y + 0.5), new P2(w, y + 0.5), Layers.Thin);
            foreach (var b in r.Bars) Row(new[] { b.Nr.ToString(), b.Name, Num.F(b.Dia), b.Count.ToString(), Num.Cm(b.Length), Num.F(b.Kg, "0.0") }, false);
            d.L(new P2(0, y + 0.5), new P2(w, y + 0.5), Layers.Thin);
            Row(new[] { "", "Gjithsej", "", "", "", Num.F(r.Bars.Sum(b => b.Kg), "0.0") }, true);
        }
        return d;
    }

    /// <summary>"formula = numrat"; kur njëra pjesë ka tashmë "=", "≤" ose "≥", me pikëpresje.</summary>
    public static string FormulaText(LibLine l)
    {
        if (l.Numbers.Length == 0) return l.Formula;
        if (l.Formula.Length == 0) return l.Numbers;
        bool one = l.Formula.IndexOfAny("≤≥".ToCharArray()) < 0 && l.Numbers.IndexOf('=') < 0 && !char.IsLetter(l.Numbers[0]);
        return one ? $"{l.Formula} = {l.Numbers}" : $"{l.Formula};  {l.Numbers}";
    }

    /// <summary>Vlera e një fushe si në fletë: "Ø20", "C30/37", "40 cm", "1500 kN".</summary>
    public static string ValueText(LibInput i, double v)
    {
        if (i.Options is { } o) return o.OrderBy(q => Math.Abs(q.Value - v)).First().Text;
        if (v == 0 && i.Tip.StartsWith("0 =")) return "automatik";
        return i.Unit switch { "mm" => $"{Num.F(v / 10, "0.#")} cm", "copë" => Num.F(v, "0"), _ => $"{Num.F(v)} {i.Unit}".Trim() };
    }

    /// <summary>Kodi i fletës: numri i modelit në katalog, që një model të ketë gjithmonë të njëjtin kod.</summary>
    public static string Code(LibEntry e)
    {
        for (int i = 0; i < LibCatalog.All.Count; i++) if (ReferenceEquals(LibCatalog.All[i], e)) return $"{Prefix}{i + 1:00}";
        return Prefix + "00";
    }

    public const string Prefix = "K-BIB-";

    /// <summary>
    /// Vendi i fletës në model space: çdo grup në rreshtin e vet, çdo model gjithmonë në të njëjtin vend, që një model i dërguar më
    /// vonë të mos bjerë mbi të tjerët. Fletët A3 dhe A2 hyjnë në vend; ato më të mëdha (vetëm me vlera të mëdha) kanë rreshtin e tyre
    /// mbi të gjithë grupet.
    /// </summary>
    public static P2 Place(LibEntry e, SheetFormat f)
    {
        var groups = LibCatalog.Groups.ToList();
        int row = groups.IndexOf(e.Group), col = 0, nr = 0;
        foreach (var o in LibCatalog.All) { if (ReferenceEquals(o, e)) break; nr++; if (o.Group == e.Group) col++; }
        return f.W < SlotW && f.H < SlotH ? new P2(col * SlotW, SheetRows.Library + row * SlotH)
                                          : new P2(nr * (Formats.A0.W + SheetRows.Gap), SheetRows.Library + groups.Count * SlotH);
    }
    public const double SlotW = 650, SlotH = 480;

    /// <summary>Fleta e një modeli me vlerat e dhëna (ato që mungojnë: të parazgjedhurat).</summary>
    public static Sheet Of(LibEntry e, IReadOnlyDictionary<string, double>? given = null) => Make(e, e.Build(given), new LibValues(e, given), Code(e));

    /// <summary>Paketa K-BIB për AutoCAD, DWG, DXF ose PDF. <paramref name="given"/>: vlerat e futura, sipas Id-së së modelit.</summary>
    public static SheetPack Pack(IEnumerable<LibEntry> entries, IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>>? given = null, ProjectInfo? info = null, Action<string, Exception>? failed = null)
    {
        var list = new List<Sheet>(); var errors = new List<string>(); int n = 0;
        foreach (var e in entries)
        {
            n++;
            try { list.Add(Of(e, given is not null && given.TryGetValue(e.Id, out var g) ? g : null)); }
            catch (Exception ex) { failed?.Invoke(e.Id, ex); errors.Add($"modeli {e.Id} ({e.Name}) nuk u ndërtua: {ex.GetBaseException().Message}"); }
        }
        var p = SheetPack.Make(list, Prefix, info ?? new ProjectInfo(), failed: failed);
        p.Partial = n < LibCatalog.All.Count;
        foreach (var s in p.Sheets) if (LibCatalog.Find(s.Key) is { } e) s.Origin = Place(e, s.Format);
        p.Errors.AddRange(errors);
        return p;
    }
}
