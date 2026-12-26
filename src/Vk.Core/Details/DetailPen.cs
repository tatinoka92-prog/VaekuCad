using Vk.Core.Drawing;
using Vk.Core.Library;

namespace Vk.Core.Details;

using Dwg = Vk.Core.Drawing.Drawing;

/// <summary>Ana ku del etiketa e detajit.</summary>
public enum Side { Auto, Left, Right }

/// <summary>
/// Dora që vizaton detajet: koordinata reale në mm, fleta në mm letre (K = 1/shkalla). Betoni, dheu, shtresat dhe hekuri vijnë menjëherë;
/// kuotat dhe etiketat në fund (<see cref="Done"/>), në kolona anash vizatimit, që shkrimet të mos bien mbi hekur ose mbi njëra-tjetrën në asnjë shkallë.
/// </summary>
public sealed class DetailPen
{
    readonly Dwg d = new("detaj"); public double K { get; }
    /// <summary>Del me kuota / me etiketa.</summary>
    public bool Dims { get; init; } = true; public bool Labels { get; init; } = true;
    readonly List<(P2 At, string Text, Side Side)> notes = new(); readonly List<(bool Flat, bool Far, double[] V, string?[]? Text)> chains = new();
    const double H = 1.9, Row = 2.75, Wide = 44;

    public DetailPen(int scale) { K = 1.0 / scale; }
    /// <summary>mm letre → mm reale.</summary>
    public double Mm(double paper) => paper / K;
    public P2 P(double x, double y) => new(x * K, y * K);
    List<P2> M((double X, double Y)[] p) => p.Select(q => P(q.X, q.Y)).ToList();
    List<P2> M(IEnumerable<P2> p) => p.Select(q => q * K).ToList();

    // ================================================================= betoni, dheu, shtresat

    public void Fill(string layer, params (double X, double Y)[] p) => d.Add(new Hatch(M(p), layer));
    /// <summary>Beton i prerë: mbushja dhe kontura e trashë.</summary>
    public void Conc(params (double X, double Y)[] p) { Fill(Layers.ConcreteFill, p); d.Add(new PLine(M(p), true, Layers.Concrete)); }
    public void Box(double x0, double y0, double x1, double y1) => Conc((x0, y0), (x1, y0), (x1, y1), (x0, y1));
    /// <summary>Beton pa konturë: aty ku vazhdon (vija e këputjes) ose bashkohet me tjetrin.</summary>
    public void Cut(params (double X, double Y)[] p) => Fill(Layers.ConcreteFill, p);
    public void CutBox(double x0, double y0, double x1, double y1) => Cut((x0, y0), (x1, y0), (x1, y1), (x0, y1));
    public void Hole(params (double X, double Y)[] p) { d.Add(new Hatch(M(p), Layers.PlanMask)); d.Add(new PLine(M(p), true, Layers.Concrete)); }
    public void Edge(params (double X, double Y)[] p) => d.Add(new PLine(M(p), false, Layers.Concrete));
    public void Thin(params (double X, double Y)[] p) => d.Add(new PLine(M(p), false, Layers.Thin));
    public void Hide(params (double X, double Y)[] p) => d.Add(new PLine(M(p), false, Layers.Hidden));
    public void Axis(double x0, double y0, double x1, double y1) => d.L(P(x0, y0), P(x1, y1), Layers.Grid);
    public void Line(string layer, double w, params (double X, double Y)[] p) => d.Add(new PLine(M(p), false, layer, w));
    public void Ring(double x, double y, double dia, string layer = Layers.Concrete) => d.Add(new Circle(P(x, y), dia / 2 * K, layer));
    public void Disc(double x, double y, double dia, string layer) { var c = P(x, y); double r = dia / 2 * K; d.Add(new Hatch(Enumerable.Range(0, 48).Select(i => c + new P2(r * Math.Cos(i * Math.PI / 24), r * Math.Sin(i * Math.PI / 24))).ToList(), layer)); }

    public void Lean(double x0, double y0, double x1, double y1) { Fill(Layers.LeanFill, (x0, y0), (x1, y0), (x1, y1), (x0, y1)); d.Add(new PLine(M(new[] { (x0, y0), (x1, y0), (x1, y1), (x0, y1) }), true, Layers.Thin)); }
    /// <summary>Dheu: ngjyra e tokës me vija të pjerrëta brenda konturës.</summary>
    public void Soil(params (double X, double Y)[] p) { Fill(Layers.DigFill, p); Lines(M(p), 2.4, 45, Layers.Soil); }
    public void SoilBox(double x0, double y0, double x1, double y1) => Soil((x0, y0), (x1, y0), (x1, y1), (x0, y1));
    public void Gravel(params (double X, double Y)[] p)
    {
        var q = M(p); var b = Geo.BoundsOf(q); int row = 0; const double sp = 1.6;
        for (double y = b.MinY + sp / 2; y < b.MaxY - 0.25; y += sp * 0.85, row++) for (double x = b.MinX + sp / 2 + row % 2 * sp / 2; x < b.MaxX - 0.25; x += sp)
            { double r = 0.28 + 0.12 * (((int)(Math.Abs(x) * 7 + Math.Abs(y) * 13)) % 3); var c = new P2(x, y); if (Geo.Inside(q, c) && Geo.DistToPoly(q, c) > r) d.Add(new Circle(c, r, Layers.Gravel)); }
    }
    public void GravelBox(double x0, double y0, double x1, double y1) => Gravel((x0, y0), (x1, y0), (x1, y1), (x0, y1));
    /// <summary>Izolim (XPS, EPS): e verdhë me vija të kryqëzuara.</summary>
    public void Foam(double x0, double y0, double x1, double y1) { var p = new[] { (x0, y0), (x1, y0), (x1, y1), (x0, y1) }; Fill(Layers.InsulationFill, p); Lines(M(p), 1.8, 45, Layers.Insulation); Lines(M(p), 1.8, 135, Layers.Insulation); d.Add(new PLine(M(p), true, Layers.Insulation)); }
    /// <summary>Hidroizolimi: vijë e trashë blu.</summary>
    public void Skin(params (double X, double Y)[] p) => d.Add(new PLine(M(p), false, Layers.Membrane, 0.5));
    /// <summary>Fletë drenazhuese me kupa, përgjatë vijës vertikale x.</summary>
    public void Studs(double x, double y0, double y1, double w = 10) { var l = new List<P2>(); int n = 0; for (double y = y0 * K; y <= y1 * K; y += 0.6, n++) l.Add(new P2((n % 2 == 0 ? x : x - w) * K, y)); if (l.Count > 1) d.Add(new PLine(l, false, Layers.Insulation)); }
    /// <summary>Shiriti ujëndalës (PVC me bulba) mbi fugë.</summary>
    public void Stop(double x, double y, double len = 240, bool vertical = true)
    {
        double a = len / 2, t = Math.Max(5, Mm(0.35)); void R(double x0, double y0, double x1, double y1) => Fill(Layers.Membrane, (x0, y0), (x1, y0), (x1, y1), (x0, y1));
        if (vertical) { R(x - t / 2, y - a, x + t / 2, y + a); foreach (var s in new[] { -a, -a * 0.55, a * 0.55, a }) R(x - 2.2 * t, y + s - t / 2, x + 2.2 * t, y + s + t / 2); }
        else { R(x - a, y - t / 2, x + a, y + t / 2); foreach (var s in new[] { -a, -a * 0.55, a * 0.55, a }) R(x + s - t / 2, y - 2.2 * t, x + s + t / 2, y + 2.2 * t); }
        Ring(x, y, 5 * t, Layers.Membrane);
    }
    /// <summary>Çelik (profil, pllakë, bulon) i prerë.</summary>
    public void Steel(params (double X, double Y)[] p) { Fill(Layers.SteelFill, p); d.Add(new PLine(M(p), true, Layers.Steel)); }
    public void SteelBox(double x0, double y0, double x1, double y1) => Steel((x0, y0), (x1, y0), (x1, y1), (x0, y1));

    void Lines(IReadOnlyList<P2> poly, double sp, double ang, string layer)
    {
        double a = ang * Math.PI / 180; var u = new P2(Math.Cos(a), Math.Sin(a)); var n = u.Perp; double lo = poly.Min(q => q.Dot(n)), hi = poly.Max(q => q.Dot(n));
        for (double c = Math.Ceiling(lo / sp) * sp + 0.01; c < hi; c += sp)
        {
            var hit = new List<double>();
            for (int i = 0; i < poly.Count; i++) { var p = poly[i]; var q = poly[(i + 1) % poly.Count]; double s = p.Dot(n) - c, t = q.Dot(n) - c; if (s < 0 != t < 0) hit.Add((p + (q - p) * (s / (s - t))).Dot(u)); }
            hit.Sort(); for (int i = 0; i + 1 < hit.Count; i += 2) if (hit[i + 1] - hit[i] > 0.4) d.L(u * hit[i] + n * c, u * hit[i + 1] + n * c, layer);
        }
    }

    /// <summary>Vija e këputjes nga (x0, y0) te (x1, y1).</summary>
    public void Break(double x0, double y0, double x1, double y1)
    {
        var a = P(x0, y0); var b = P(x1, y1); var u = (b - a).Unit; var n = u.Perp; var m = (a + b) / 2;
        d.Add(new PLine(new[] { a - u * 1.2, m - u * 1.2, m - u * 0.5 + n * 1.2, m + u * 0.5 - n * 1.2, m + u * 1.2, b + u * 1.2 }, false, Layers.Thin));
    }
    /// <summary>Fuga e betonimit: vijë e valëzuar nëpër beton.</summary>
    public void Joint(double x0, double y0, double x1, double y1)
    {
        var a = P(x0, y0); var b = P(x1, y1); var u = (b - a).Unit; var n = u.Perp; double l = (b - a).Len; int k = Math.Max(4, (int)(l / 1.1)); var p = new List<P2>();
        for (int i = 0; i <= k; i++) p.Add(a + u * (l * i / k) + n * (i == 0 || i == k ? 0 : i % 2 == 0 ? 0.28 : -0.28)); d.Add(new PLine(p, false, Layers.Dim));
    }

    // ================================================================= hekuri

    double W(double dia) => Math.Max(0.3, dia * K);
    /// <summary>Shufër kryesore me kthesat e lakuara (mandrina EC2 tab. 8.1N).</summary>
    public void Bar(double dia, params (double X, double Y)[] p) => Draw(dia, p, Layers.Bar);
    public void Link(double dia, params (double X, double Y)[] p) => Draw(dia, p, Layers.Stirrup);
    void Draw(double dia, (double X, double Y)[] p, string layer) => d.Add(new PLine(M(p.Length > 2 ? Fig.Fillet(p.Select(q => new P2(q.X, q.Y)).ToList(), Rad(dia)) : p.Select(q => new P2(q.X, q.Y))), false, layer, W(dia)));
    static double Rad(double dia) => (Rules.Eurocode.Mandrel(dia) + dia) / 2;
    /// <summary>Stafë e mbyllur me grepa 135° (kutia: vija qendrore e shufrës).</summary>
    public void Hoop(double dia, double x0, double y0, double x1, double y1, int turn = 0) => HoopOf(dia, new[] { (x0, y0), (x1, y0), (x1, y1), (x0, y1) }, turn);
    public void HoopOf(double dia, (double X, double Y)[] c, int turn = 0) => d.Add(new PLine(M(Fig.HoopPath(c.Select(q => new P2(q.X, q.Y)).ToList(), Rad(dia), Math.Max(10 * dia, 70), turn)), false, Layers.Stirrup, W(dia)));
    /// <summary>Unazë me mbivendosje dhe dy grepa 135° rreth shufrave.</summary>
    public void Loop(double dia, double x, double y, double r) => HoopOf(dia, Enumerable.Range(0, 72).Select(i => (x + r * Math.Cos((i * 5 + 45) * Math.PI / 180), y + r * Math.Sin((i * 5 + 45) * Math.PI / 180))).ToArray());
    /// <summary>Lidhësja C: këmbë e hapur me grepa 135° në dy skajet (rregulli i Urimit).</summary>
    public void Tie(double dia, double x0, double y0, double x1, double y1)
    {
        var a = new P2(x0, y0); var b = new P2(x1, y1); var u = (b - a).Unit; double r = Rad(dia), t = Math.Max(6 * dia, 50);
        var q = Fig.HookAt(b + u.Perp * r, u, 1, r, t); var w = Fig.HookAt(a + u.Perp * r, u * -1, -1, r, t); w.Reverse(); d.Add(new PLine(M(w.Concat(q)), false, Layers.Stirrup, W(dia)));
    }
    public void Dot(double dia, double x, double y) => d.Add(new Circle(P(x, y), Math.Max(0.3, dia / 2 * K), Layers.BarDot, true));
    /// <summary>n shufra të prera, të shpërndara njësoj nga x0 te x1.</summary>
    public void Dots(double dia, int n, double x0, double y0, double x1, double y1) { for (int i = 0; i < n; i++) { double t = n == 1 ? 0.5 : i / (n - 1.0); Dot(dia, x0 + (x1 - x0) * t, y0 + (y1 - y0) * t); } }
    /// <summary>Shufra të prera çdo <paramref name="step"/> mm nga x0 te x1, në lartësinë y.</summary>
    public void Every(double dia, double step, double x0, double x1, double y) { for (double x = x0; x <= x1 + 1; x += step) Dot(dia, x, y); }
    public void EveryY(double dia, double step, double y0, double y1, double x) { for (double y = y0; y <= y1 + 1; y += step) Dot(dia, x, y); }
    /// <summary>Stafat në pamje: vija vertikale nga x0 te x1, jo më larg se hapi. Kthen vendet.</summary>
    public List<double> Links(double dia, double step, double x0, double x1, double y0, double y1)
    { var l = Steps(step, x0, x1); foreach (var x in l) d.Add(new PLine(new[] { P(x, y0), P(x, y1) }, false, Layers.Stirrup, W(dia))); return l; }
    public List<double> Rungs(double dia, double step, double y0, double y1, double x0, double x1)
    { var l = Steps(step, y0, y1); foreach (var y in l) d.Add(new PLine(new[] { P(x0, y), P(x1, y) }, false, Layers.Stirrup, W(dia))); return l; }
    static List<double> Steps(double step, double a, double b) { int n = Math.Max(1, (int)Math.Ceiling(Math.Abs(b - a) / Math.Max(20, step) - 1e-6)); return Enumerable.Range(0, n + 1).Select(i => a + (b - a) * i / n).ToList(); }

    // ================================================================= kuotat dhe etiketat

    /// <summary>Etiketë: vija treguese nga (x, y) te kolona e shkrimeve majtas ose djathtas vizatimit.</summary>
    public void Note(double x, double y, string text, Side side = Side.Auto) { if (Labels && text.Length > 0) notes.Add((P(x, y), text, side)); }
    /// <summary>Kuotë te vendi i vet: zhvendosja në mm letre, pozitive majtas drejtimit nga e para te e dyta pikë.</summary>
    public void Dim(double x0, double y0, double x1, double y1, double off, string? text = null) { if (Dims) d.Add(new Dim(P(x0, y0), P(x1, y1), off, 1 / K, Layers.Dim, text ?? Half(Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0))))); }
    /// <summary>Gjysmat e centimetrit (12.5) dalin të shkruara, jo të rrumbullakosura.</summary>
    static string? Half(double mm) => Math.Abs(mm / 10 - Math.Round(mm / 10)) > 0.15 ? Num.F(mm / 10, "0.#") : null;
    /// <summary>Zinxhir kuotash poshtë (ose sipër) gjithë vizatimit; çdo thirrje merr një rresht më jashtë.</summary>
    public void Below(params double[] x) => Chain(true, false, x); public void Above(params double[] x) => Chain(true, true, x);
    public void AtLeft(params double[] y) => Chain(false, false, y); public void AtRight(params double[] y) => Chain(false, true, y);
    void Chain(bool flat, bool far, double[] v) { if (Dims) chains.Add((flat, far, v.Distinct().OrderBy(q => q).ToArray(), null)); }
    /// <summary>Kuota e nivelit (▽ ±0.00) mbi vijën y; shenja nis te x.</summary>
    public void Level(double x, double y, string text)
    {
        if (!Labels) return; var a = P(x, y); d.Add(new PLine(new[] { a, a + new P2(-1.3, 2), a + new P2(1.3, 2) }, true, Layers.Dim)); d.L(a + new P2(-2.2, 0), a + new P2(2.2, 0), Layers.Dim); d.T(a + new P2(2, 0.6), H, text, Layers.Text, HA.Left, VA.Bottom);
    }
    /// <summary>Shkrim brenda vizatimit, vetëm aty ku ka vend të lirë.</summary>
    internal void Raw(Vk.Core.Drawing.Drawing o) => d.Items.AddRange(o.Items);
    public void Say(double x, double y, string s, HA ha = HA.Center, double rot = 0, bool bold = false, double h = H) { if (Labels) d.T(P(x, y), h, s, Layers.Text, ha, VA.Middle, rot * Math.PI / 180, bold); }
    /// <summary>Tabelë me vija: gjerësitë e kolonave në mm letre, cepi lart-majtas te (x, y).</summary>
    public void Table(double x, double y, double[] w, IReadOnlyList<string[]> rows, double rh = 4.6)
    {
        var o = P(x, y); double tw = w.Sum(), th = rows.Count * rh;
        for (int i = 0; i <= rows.Count; i++) d.L(o + new P2(0, -i * rh), o + new P2(tw, -i * rh), i is 0 or 1 || i == rows.Count ? Layers.Table : Layers.Thin);
        double cx = 0; for (int c = 0; c <= w.Length; c++) { d.L(o + new P2(cx, 0), o + new P2(cx, -th), c == 0 || c == w.Length ? Layers.Table : Layers.Thin); if (c < w.Length) { for (int i = 0; i < rows.Count; i++) d.T(o + new P2(cx + w[c] / 2, -i * rh - rh / 2), H, rows[i][c], Layers.Text, HA.Center, VA.Middle, 0, i == 0 || c == 0); cx += w[c]; } }
    }

    /// <summary>Vendos kuotat jashtë vizatimit dhe etiketat në kolona, pa u prekur; kthen vizatimin me cepin poshtë-majtas te zeroja.</summary>
    public Dwg Done()
    {
        var b = d.Extents; if (b.IsEmpty) return d; var rows = new Dictionary<(bool, bool), int>();
        foreach (var (flat, far, v, _) in chains)
        {
            int n = rows.GetValueOrDefault((flat, far)); rows[(flat, far)] = n + 1; double off = 6 + 5 * n, at = flat ? far ? b.MaxY : b.MinY : far ? b.MaxX : b.MinX; var l = new List<Dim>();
            for (int i = 1; i < v.Length; i++)
            {
                P2 Q(double t) => flat ? new P2(t * K, at) : new P2(at, t * K); bool up = flat ? far : !far;   // vija e kuotës gjithmonë jashtë
                l.Add(new Dim(Q(v[i - 1]), Q(v[i]), up ? off : -off, 1 / K, Layers.Dim, Half(v[i] - v[i - 1])));
            }
            d.DimRow(l);
        }
        b = d.Extents; var mid = b.Center.X; var left = new List<(P2 At, List<string> T)>(); var right = new List<(P2 At, List<string> T)>();
        foreach (var (at, text, side) in notes) (side == Side.Left || side == Side.Auto && at.X < mid ? left : right).Add((at, TitleBlock.Wrap(text.Replace("≤ ", "≤\u00a0").Replace("≥ ", "≥\u00a0").Replace(" cm", "\u00a0cm").Replace("= ", "=\u00a0").Replace(" =", "\u00a0="), Wide, H).Select(q => q.Replace('\u00a0', ' ')).ToList()));
        Column(left, b.MinX - 5, -1, b); Column(right, b.MaxX + 5, 1, b);
        // vija treguese nuk kalon mbi numrin e kuotës: kuota vizatohet e fundit, me fushë të bardhë pas numrit
        foreach (var q in d.Items.OfType<Dim>().ToList())
        {
            var t = q.TextBox; t = new Box(t.MinX - 0.3, t.MinY - 0.2, t.MaxX + 0.3, t.MaxY + 0.2); if (!leads.Any(l => Hits(t, l.A, l.B))) continue;
            d.Items.Remove(q); d.Add(new Hatch(new[] { new P2(t.MinX, t.MinY), new P2(t.MaxX, t.MinY), new P2(t.MaxX, t.MaxY), new P2(t.MinX, t.MaxY) }, Layers.PlanMask)); d.Add(q);
        }
        return d.Normalized();
    }

    void Column(List<(P2 At, List<string> T)> l, double x, int dir, Box b)
    {
        if (l.Count == 0) return; const double gap = 1.7; l = l.OrderByDescending(q => q.At.Y).ToList(); double Hi((P2 At, List<string> T) q) => q.T.Count * Row;
        // poshtë-lart: secila te lartësia e vet, të tjerat shtyhen; gjithë kolona mbetet sa më afër vizatimit
        var y = new double[l.Count]; double top = double.MaxValue; for (int i = 0; i < l.Count; i++) { double want = l[i].At.Y + Hi(l[i]) / 2; y[i] = Math.Min(want, top); top = y[i] - Hi(l[i]) - gap; }
        double low = y[^1] - Hi(l[^1]); if (low < b.MinY && y[0] < Math.Max(b.MaxY, l[0].At.Y + Hi(l[0]) / 2) + 1e-6) { double floor = Math.Min(b.MinY, l[^1].At.Y - Hi(l[^1]) / 2), at = floor; for (int i = l.Count - 1; i >= 0; i--) { if (y[i] - Hi(l[i]) < at) y[i] = at + Hi(l[i]); at = y[i] + gap; } }
        // vijat treguese nuk kryqëzohen: kur dy priten, shkrimet ndërrojnë vend
        P2 End(int i) => new(x, y[i] - Row / 2 + 0.05);
        for (int turn = 0; turn < 12; turn++)
        {
            bool any = false;
            for (int i = 0; i + 1 < l.Count; i++) if (Cross(l[i].At, End(i), l[i + 1].At, End(i + 1))) { double t = y[i], h1 = Hi(l[i]), h2 = Hi(l[i + 1]), bot = y[i + 1] - h2; (l[i], l[i + 1]) = (l[i + 1], l[i]); y[i] = t; y[i + 1] = bot + h1; any = true; }
            if (!any) break;
        }
        for (int i = 0; i < l.Count; i++)
        {
            var e = End(i); var a = l[i].At; leads.Add((e, a)); d.Add(new PLine(new[] { e + new P2(dir * 0.8, 0), e, a }, false, Layers.Thin)); var u = (e - a).Unit; d.Add(new PLine(new[] { a + u.Rot(0.32) * 1.5, a, a + u.Rot(-0.32) * 1.5 }, false, Layers.Thin));
            for (int k = 0; k < l[i].T.Count; k++) d.T(new P2(x + dir * 1.6, y[i] - k * Row), H, l[i].T[k], Layers.Text, dir > 0 ? HA.Left : HA.Right, VA.Top);
        }
    }
    readonly List<(P2 A, P2 B)> leads = new();
    static bool Hits(Box t, P2 a, P2 b) { if (t.Contains(a) || t.Contains(b)) return true; var c = new[] { new P2(t.MinX, t.MinY), new P2(t.MaxX, t.MinY), new P2(t.MaxX, t.MaxY), new P2(t.MinX, t.MaxY) }; return Enumerable.Range(0, 4).Any(i => Cross(a, b, c[i], c[(i + 1) % 4])); }
    static bool Cross(P2 a, P2 b, P2 c, P2 e) { static double S(P2 p, P2 q, P2 r) => (q - p).Cross(r - p); return S(a, b, c) * S(a, b, e) < 0 && S(c, e, a) * S(c, e, b) < 0; }
}
