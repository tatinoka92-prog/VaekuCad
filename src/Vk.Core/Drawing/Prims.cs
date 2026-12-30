namespace Vk.Core.Drawing;

public enum HA { Left, Center, Right }
public enum VA { Bottom, Middle, Top }

/// <summary>Elementet bazë të vizatimit, në mm letre (fleta). Rendererët: AutoCAD dhe SVG.</summary>
public abstract record Prim(string Layer)
{
    /// <summary>
    /// Elementi që përfaqëson (redaktori live): "lloji:id[|kati][@shkalla]", p.sh. "kolonë:C12|PERDHE@20". Rendereri i AutoCAD-it
    /// e shkruan në XData, që klikimi mbi të të hapë armimin e elementit.
    /// </summary>
    public string? Ref { get; init; }
    /// <summary>
    /// Blloku i fletës ku bën pjesë (pamja, prerja1, tabela, nyja N1 …): dritarja e komponentëve e zhvendos me dorë gjithë
    /// bllokun, dhe zhvendosja ruhet te <see cref="SheetOptions.Moves"/>. Null = pjesë e kornizës ose pa bllok.
    /// </summary>
    public string? Blk { get; init; }
    /// <summary>Etiketa ose rreshti i kuotave ku bën pjesë, te plani i strukturave: "lloji|id" (<see cref="PlanNotes"/>).</summary>
    public string? Note { get; init; }
    /// <summary>Pjesë e etiketës që nuk rrotullohet me të: shigjetat e soletës mbajnë drejtimin e punës.</summary>
    public bool Fix { get; init; }
    /// <summary>Vija treguese e etiketës (dhe pika e saj): nuk lëviz me shkrimin, por vihet sërish nga etiketa te elementi.</summary>
    public bool Lead { get; init; }
    /// <summary>Fusha e panelit ("sipër", "kryesoret" …) që e ndryshon këtë hekur: te skeda "Armimi" klikohet shufra dhe hapet fusha e saj.</summary>
    public string? Part { get; init; }
    public abstract Prim Move(P2 d);
    public abstract void Extend(ref Box b);
}

public sealed record Line(P2 A, P2 B, string Layer) : Prim(Layer)
{
    public override Prim Move(P2 d) => this with { A = A + d, B = B + d };
    public override void Extend(ref Box b) { b.Add(A); b.Add(B); }
}

/// <summary>Polilinje; Width &gt; 0 = gjerësi konstante (shufrat në plan).</summary>
public sealed record PLine(IReadOnlyList<P2> Pts, bool Closed, string Layer, double Width = 0) : Prim(Layer)
{
    public override Prim Move(P2 d) => this with { Pts = Pts.Select(p => p + d).ToList() };
    public override void Extend(ref Box b) { foreach (var p in Pts) b.Add(p); }
}

public sealed record Circle(P2 C, double R, string Layer, bool Fill = false) : Prim(Layer)
{
    public override Prim Move(P2 d) => this with { C = C + d };
    public override void Extend(ref Box b) { b.Add(C - new P2(R, R)); b.Add(C + new P2(R, R)); }
}

public sealed record Text(P2 At, double H, string S, string Layer, HA Ha = HA.Left, VA Va = VA.Bottom,
                          double Rot = 0, bool Bold = false) : Prim(Layer)
{
    public override Prim Move(P2 d) => this with { At = At + d };
    /// <summary>Gjerësia e tekstit (Arial, h = lartësia e shkronjës së madhe).</summary>
    public double Width => TextMetrics.Width(S, H, Bold);
    public override void Extend(ref Box b)
    {
        double w = Width, h = H;
        double x0 = Ha switch { HA.Left => 0, HA.Center => -w / 2, _ => -w };
        double y0 = Va switch { VA.Bottom => 0, VA.Middle => -h / 2, _ => -h };
        foreach (var c in new[] { new P2(x0, y0), new P2(x0 + w, y0), new P2(x0, y0 + h), new P2(x0 + w, y0 + h) })
            b.Add(At + c.Rot(Rot));
    }
}

/// <summary>
/// Kuotë e drejtuar (aligned) ndërmjet A dhe B; vija e kuotës zhvendoset me Off (mm letre,
/// pozitive majtas drejtimit A→B). Vlera e shfaqur = gjatësia × Scale, në cm.
/// </summary>
public sealed record Dim(P2 A, P2 B, double Off, double Scale, string Layer, string? Override = null) : Prim(Layer)
{
    /// <summary>Zhvendosja e tekstit përgjatë vijës së kuotës (mm letre) kur teksti nuk hyn ndërmjet shenjave.</summary>
    public double Shift { get; init; }
    /// <summary>Teksti një rresht më lart mbi vijën e kuotës (mm letre): te segmentet fare të shkurtra pranë njëri-tjetrit. Negativ = në anën tjetër të vijës.</summary>
    public double Lift { get; init; }
    /// <summary>Lartësia e shkrimit të kuotës (mm letre).</summary>
    public double TextH { get; init; } = 1.8;
    /// <summary>Mesi i vijës bazë të tekstit.</summary>
    public P2 TextBase => (DA + DB) / 2 + (B - A).Unit * Shift + Up * (0.6 + Lift);
    /// <summary>Kutia që zë teksti i kuotës (teksti i pjerrët: kutia që e përfshin).</summary>
    public Box TextBox
    {
        get
        {
            var u = (B - A).Unit * (TextMetrics.Width(Value, TextH) / 2); var t = TextBase; var h = Up * TextH;
            var b = Box.Empty; b.Add(t - u); b.Add(t + u); b.Add(t - u + h); b.Add(t + u + h);
            return b;
        }
    }
    /// <summary>Vija ndihmëse e tekstit jashtë vendit të tij: anash deri te fundi i tekstit, ose lart nga mesi i segmentit.</summary>
    public (P2 A, P2 B)? Leader
    {
        get
        {
            var u = (B - A).Unit; var m = (DA + DB) / 2;
            if (Lift > 0) return (m, m + u * Shift + Up * (0.6 + Lift - 0.3));
            if (Shift != 0) return (Shift > 0 ? DB : DA, m + u * (Shift + Math.Sign(Shift) * TextMetrics.Width(Value, TextH) / 2));
            return null;
        }
    }
    public override Prim Move(P2 d) => this with { A = A + d, B = B + d };
    public P2 N => (B - A).Unit.Perp;
    public P2 DA => A + N * Off;
    public P2 DB => B + N * Off;
    /// <summary>Përmasa e matur mbaron me gjysmë centimetri (67.5): shkruhet e tillë, që shuma e zinxhirit të dalë sa e tëra (67.5 | 110 | 67.5 = 245).</summary>
    public bool Half => Override is null && (B - A).Len * Scale / 5 is var q && Math.Abs(q - Math.Round(q)) < 0.06 && Math.Round(q) % 2 == 1;
    public string Value => Override ?? (Half ? Num.Cm5((B - A).Len * Scale) : Num.Cm((B - A).Len * Scale));
    public override void Extend(ref Box b)
    {
        b.Add(A); b.Add(B);
        // vijat ndihmëse 1.5 mm pas vijës së kuotës; teksti gjithmonë në anën e lexueshme (jo në anën e N kur B është majtas A-së)
        double ext = Off >= 0 ? 1.5 : -1.5;
        b.Add(DA + N * ext); b.Add(DB + N * ext); b.Add(DA + Up * 3.5); b.Add(DB + Up * 3.5);
        var u = (B - A).Unit; var m = (DA + DB) / 2 + u * Shift; double w = TextMetrics.Width(Value, TextH) / 2;
        b.Add(m + u * w); b.Add(m - u * w);
        if (Lift != 0) { var t = TextBox; b.Add(t.Min); b.Add(t.Max); }
    }
    /// <summary>Drejtimi "lart" i tekstit të kuotës: lexohet nga poshtë ose nga e djathta.</summary>
    public P2 Up
    {
        get
        {
            var u = (B - A).Unit;
            double ang = Math.Atan2(u.Y, u.X);
            return ang > Math.PI / 2 + 1e-6 || ang <= -Math.PI / 2 + 1e-6 ? u.Perp * -1 : u.Perp;
        }
    }
}

/// <summary>Mbushje (SOLID ose model AutoCAD) brenda një konturi të mbyllur.</summary>
public sealed record Hatch(IReadOnlyList<P2> Boundary, string Layer, string Pattern = "SOLID", double PatScale = 1) : Prim(Layer)
{
    /// <summary>Konturat e brendshme (vrimat) që mbushja nuk i mbulon (kolona e zbrazët).</summary>
    public IReadOnlyList<IReadOnlyList<P2>> Holes { get; init; } = Array.Empty<IReadOnlyList<P2>>();
    public override Prim Move(P2 d) => this with
    {
        Boundary = Boundary.Select(p => p + d).ToList(),
        Holes = Holes.Select(h => (IReadOnlyList<P2>)h.Select(p => p + d).ToList()).ToList(),
    };
    public override void Extend(ref Box b) { foreach (var p in Boundary) b.Add(p); }
}

/// <summary>Gjerësitë e shkronjave Arial (njësi 1/1000 em); h = lartësia e shkronjës së madhe = 0.716 em.</summary>
public static class TextMetrics
{
    static readonly Dictionary<char, int> Adv = Build();

    static Dictionary<char, int> Build()
    {
        var d = new Dictionary<char, int>();
        void Set(string chars, int w) { foreach (var c in chars) d[c] = w; }
        Set("0123456789$#_?", 556); Set(" !,.:;/[]\\|·'", 278); Set("()-", 333); Set("+<=>÷±×", 584);
        Set("ABEKPSVXYËË", 667); Set("CDHNRUÇ", 722); Set("FTZ", 611); Set("GOQØ", 778);
        Set("I", 278); Set("J", 500); Set("L", 556); Set("M", 833); Set("W", 944);
        Set("abdeghnopquëø", 556); Set("ckszvxyç", 500); Set("fijlt", 250); Set("r", 333); Set("m", 833); Set("w", 722);
        Set("%", 889); Set("&", 667); Set("*", 389); Set("–", 556); Set("—", 1000); Set("→←", 1000); Set("≥≤", 549); Set("°", 400); Set("²", 333);
        Set("\"", 355);
        return d;
    }

    public static double Width(string s, double h, bool bold = false)
    {
        double em = 0;
        foreach (var c in s) em += Adv.TryGetValue(c, out var w) ? w : 600;
        return em / 1000.0 * h / 0.716 * (bold ? 1.07 : 1.0);
    }
}

/// <summary>Një bllok vizatimi (pamje, tabelë, shënime) me koordinatat e veta.</summary>
public sealed class Drawing
{
    public string Name { get; set; } = "";
    public List<Prim> Items { get; } = new();

    /// <summary>Te plani i strukturave: vendi i vetë i çdo shënimi dhe sa mund të lëvizë.</summary>
    public Dictionary<string, NoteInfo> Notes { get; } = new();
    /// <summary>Te plani i strukturave: akset siç dalin, me skajet dhe treguesit (për t'i zgjatur me maus).</summary>
    public List<AxisMark> Axes { get; } = new();

    public Drawing(string name = "") { Name = name; }

    public Box Extents
    {
        get { var b = Box.Empty; foreach (var p in Items) p.Extend(ref b); return b; }
    }

    /// <summary>Shenja e elementit që u vihet të gjitha vizatimeve që shtohen pa shenjë (shih <see cref="Prim.Ref"/>).</summary>
    public string? Tag { get; set; }
    /// <summary>Fusha e hekurit që vizatohet tani (<see cref="Prim.Part"/>); null = asnjë.</summary>
    public string? Part { get; set; }
    /// <summary>Fusha e çdo numri pozicioni: rrethi me numrin dhe teksti pranë e marrin vetë, edhe kur <see cref="Part"/> nuk është vënë.</summary>
    public IReadOnlyDictionary<int, string>? Parts { get; set; }
    /// <summary>Vizaton me fushën e një shufre (null = ajo që është tani) dhe e kthen si ishte.</summary>
    public void Of(string? part, Action draw) { var was = Part; Part = part ?? was; draw(); Part = was; }
    public string? PartOf(int nr) => Parts is not null && Parts.TryGetValue(nr, out var s) ? s : null;

    public T Add<T>(T p) where T : Prim
    {
        if (Tag is not null && p.Ref is null) p = (T)((Prim)p with { Ref = Tag });
        if (Part is not null && p.Part is null) p = (T)((Prim)p with { Part = Part });
        Items.Add(p); return p;
    }

    /// <summary>Vizaton me shenjën e dhënë (rikthen shenjën e mëparshme në fund).</summary>
    public void Tagged(string? tag, Action draw)
    {
        var old = Tag; Tag = tag ?? old;
        try { draw(); } finally { Tag = old; }
    }
    public void Add(Drawing other, P2 at)
    {
        string? blk = Blocks ? NextBlock(other.Name) : null;
        foreach (var p in other.Items)
        {
            var q = p.Move(at);
            if (Tag is not null && q.Ref is null) q = q with { Ref = Tag };
            // një nënbllok i shënuar brenda vizatimit (p.sh. skica e stafës brenda rreshtit të prerjes) mbetet bllok më vete
            if (blk is not null) q = q with { Blk = q.Blk ?? blk };
            Items.Add(q);
        }
    }

    /// <summary>
    /// Përmbajtja e fletës: çdo vizatim që shtohet me <see cref="Add(Drawing, P2)"/> bëhet një bllok me emrin e vet
    /// (emrat që përsëriten marrin "#2", "#3" …), që të lëvizet me dorë në dritaren e komponentëve.
    /// </summary>
    public bool Blocks { get; set; }
    readonly Dictionary<string, int> blockCount = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Shton një grup vizatimesh (rresht ose shtyllë) duke i mbajtur blloqet e tij më vete: çdo prerje, plan ose tabelë e grupit
    /// lëvizet veçmas; emrat që përsëriten marrin "#2", "#3" …. Pjesët pa bllok marrin emrin e grupit.
    /// </summary>
    public void AddNested(Drawing other, P2 at)
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? own = null;
        foreach (var p in other.Items)
        {
            var q = p.Move(at);
            if (Tag is not null && q.Ref is null) q = q with { Ref = Tag };
            string blk;
            if (p.Blk is { } b)
            {
                if (!names.TryGetValue(b, out blk!))
                {
                    int h = b.LastIndexOf('#');
                    names[b] = blk = NextBlock(h > 0 && int.TryParse(b[(h + 1)..], out _) ? b[..h] : b);
                }
            }
            else blk = own ??= NextBlock(other.Name);
            Items.Add(q with { Blk = blk });
        }
    }
    string NextBlock(string name)
    {
        name = name.Length > 0 ? name : "blloku";
        int n = blockCount.GetValueOrDefault(name) + 1;
        blockCount[name] = n;
        return n == 1 ? name : $"{name}#{n}";
    }

    /// <summary>Blloqet e vizatimit dhe kufijtë e tyre (për zgjedhjen me mi dhe për Claude-in).</summary>
    public Dictionary<string, Box> BlockBoxes()
    {
        var res = new Dictionary<string, Box>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Items)
        {
            if (p.Blk is null) continue;
            var b = res.TryGetValue(p.Blk, out var x) ? x : Box.Empty;
            p.Extend(ref b);
            res[p.Blk] = b;
        }
        return res;
    }
    public Drawing Moved(P2 d) { var r = new Drawing(Name); foreach (var p in Items) r.Items.Add(p.Move(d)); return r; }
    /// <summary>E zhvendos që këndi i poshtëm-majtas i kufirit të jetë në (0,0).</summary>
    public Drawing Normalized() { var e = Extents; return e.IsEmpty ? this : Moved(new P2(-e.MinX, -e.MinY)); }

    /// <summary>
    /// Shmang mbivendosjen e teksteve: një tekst që pret një tekst të vendosur më parë zhvendoset
    /// (lart, pastaj poshtë; tekstet vertikale anash; tekstet me kënd tërthor drejtimit të tyre) derisa të lirohet. Numrat brenda rrathëve nuk
    /// lëvizen. Tekstet me kënd maten me kutinë e tyre të rrotulluar: me kutinë drejt, dy rreshta të kthyer 70° dukeshin njëri mbi tjetrin.
    /// </summary>
    public int Declutter(double pad = 0.4, int maxSteps = 30)
    {
        int moved = 0;
        var placed = new List<TextBox>();
        var centers = Items.OfType<Circle>().Select(c => c.C).ToList();
        for (int i = 0; i < Items.Count; i++)
        {
            if (Items[i] is not Text t) continue;
            var b = TextBox.Of(t);
            bool fixedT = centers.Any(c => (c - t.At).Len < 0.05) || t.Layer is Layers.Title;
            if (!fixedT && placed.Any(q => q.Overlaps(b, pad)))
            {
                bool vert = Math.Abs(Math.Sin(t.Rot)) > 0.5;
                P2 step = b.Skew ? new P2(0, t.H * 0.6).Rot(t.Rot) : vert ? new P2(t.H * 0.6, 0) : new P2(0, t.H * 0.6);
                for (int k = 1; k <= maxSteps; k++)
                {
                    foreach (var sgn in new[] { 1, -1 })
                    {
                        var nt = t with { At = t.At + step * (sgn * k) };
                        var nb = TextBox.Of(nt);
                        if (placed.Any(q => q.Overlaps(nb, pad))) continue;
                        Items[i] = nt; b = nb; moved++; goto done;
                    }
                }
            }
            done:
            placed.Add(b);
        }
        return moved;
    }

    /// <summary>Kutia e një teksti me drejtimin e vet: qendra, drejtimi i leximit, gjysmë-gjerësia, gjysmë-lartësia dhe kutia drejt.</summary>
    readonly record struct TextBox(P2 C, P2 U, double Hw, double Hh, Box B, bool Skew)
    {
        public static TextBox Of(Text t)
        {
            double w = t.Width, x = t.Ha switch { HA.Left => w / 2, HA.Center => 0, _ => -w / 2 }, y = t.Va switch { VA.Bottom => t.H / 2, VA.Middle => 0, _ => -t.H / 2 };
            var b = Box.Empty; t.Extend(ref b);
            return new(t.At + new P2(x, y).Rot(t.Rot), new P2(1, 0).Rot(t.Rot), w / 2, t.H / 2, b, Math.Abs(Math.Sin(2 * t.Rot)) > 0.02);
        }
        public bool Overlaps(TextBox o, double gap)
        {
            if (!B.Overlaps(o.B, gap)) return false;
            if (!Skew && !o.Skew) return true;
            var me = this; var d = o.C - C;
            // dy drejtkëndësha të rrotulluar ndahen kur ndahen te një nga brinjët e tyre
            return new[] { U, U.Perp, o.U, o.U.Perp }.All(a => Math.Abs(d.Dot(a)) < me.Half(a) + o.Half(a) + gap);
        }
        double Half(P2 a) => Hw * Math.Abs(U.Dot(a)) + Hh * Math.Abs(U.Perp.Dot(a));
    }

    /// <summary>
    /// Ndërpret vijat e holla që kalojnë përmes një teksti, një kuote ose një flluske (vija ndalet para tekstit dhe vazhdon pas tij), që shkrimi të
    /// lexohet pa pasur nevojë për maskë. Vijat që vetëm e prekin tekstin (nënvizimet, fundi i shigjetës) nuk ndryshojnë. Thirret pas <see cref="Declutter"/>.
    /// </summary>
    public int LineGaps(IReadOnlyCollection<string> layers, double pad = 0.5)
    {
        // kutitë në koordinatat e tekstit: (qendra, drejtimi, gjysmë-gjerësia, gjysmë-lartësia); flluskat: rrathët bosh me një numër në qendër
        var boxes = new List<(P2 C, P2 U, double Hw, double Hh)>(); var texts = Items.OfType<Text>().Where(t => t.S.Trim().Length > 0).ToList();
        foreach (var t in texts)
        {
            double w = t.Width, x = t.Ha switch { HA.Left => w / 2, HA.Center => 0, _ => -w / 2 }, y = t.Va switch { VA.Bottom => t.H / 2, VA.Middle => 0, _ => -t.H / 2 };
            boxes.Add((t.At + new P2(x, y).Rot(t.Rot), new P2(1, 0).Rot(t.Rot), w / 2, t.H / 2));
        }
        foreach (var m in Items.OfType<Dim>()) boxes.Add((m.TextBase + m.Up * (m.TextH / 2), (m.B - m.A).Unit, TextMetrics.Width(m.Value, m.TextH) / 2, m.TextH / 2));
        var rings = Items.OfType<Circle>().Where(c => !c.Fill && c.R is > 1 and < 4 && texts.Any(t => (t.At - c.C).Len < 0.05)).ToList();
        int cut = 0; var res = new List<Prim>(Items.Count);
        foreach (var it in Items)
        {
            // vija treguese me thyerje: copat e saj një nga një, vetëm kur njëra prej tyre pret një tekst
            if (it is PLine { Closed: false, Width: 0 } pl && layers.Contains(pl.Layer))
            {
                var parts = new List<Prim>(); int before = cut;
                for (int i = 0; i + 1 < pl.Pts.Count; i++) Cut(new Line(pl.Pts[i], pl.Pts[i + 1], pl.Layer) { Ref = pl.Ref, Blk = pl.Blk, Note = pl.Note }, parts);
                if (cut > before) res.AddRange(parts); else res.Add(pl);
            }
            else if (it is Line l0 && layers.Contains(l0.Layer)) Cut(l0, res);
            else res.Add(it);
        }
        if (cut > 0) { Items.Clear(); Items.AddRange(res); }
        return cut;

        void Cut(Line l, List<Prim> into)
        {
            if ((l.B - l.A).Len < 1e-6) { into.Add(l); return; }
            double len = (l.B - l.A).Len; var gaps = new List<(double A, double B)>();
            foreach (var (c, u, hw, hh) in boxes)
                if (Inside(l, c, u, hw * 0.88, hh * 0.6) is not null && Inside(l, c, u, hw + pad, hh + pad) is { } g) gaps.Add(g);
            foreach (var c in rings)
            {
                var e = (l.B - l.A).Unit; double m = (c.C - l.A).Dot(e), h = ((c.C - l.A) - e * m).Len;
                if (h > c.R * 0.85) continue;
                double q = Math.Sqrt(c.R * c.R - h * h);
                if (m + q > 0.05 && m - q < len - 0.05) gaps.Add(((m - q) / len, (m + q) / len));
            }
            if (gaps.Count == 0) { into.Add(l); return; }
            cut++; double at = 0;
            foreach (var (a, b) in gaps.OrderBy(x => x.A).Append((1.0, 1.0)))
            {
                if ((a - at) * len > 0.3) into.Add(l with { A = l.A + (l.B - l.A) * at, B = l.A + (l.B - l.A) * Math.Min(a, 1) });
                at = Math.Max(at, b);
            }
        }

        // pjesa e vijës (0…1) brenda kutisë së rrotulluar
        static (double A, double B)? Inside(Line l, P2 c, P2 u, double hw, double hh)
        {
            var a = l.A - c; var e = l.B - l.A; double t0 = 0, t1 = 1;
            foreach (var (p, q, h) in new[] { (a.Dot(u), e.Dot(u), hw), (a.Dot(u.Perp), e.Dot(u.Perp), hh) })
            {
                if (Math.Abs(q) < 1e-9) { if (Math.Abs(p) > h) return null; continue; }
                double s0 = (-h - p) / q, s1 = (h - p) / q;
                t0 = Math.Max(t0, Math.Min(s0, s1)); t1 = Math.Min(t1, Math.Max(s0, s1));
            }
            return t1 - t0 > 1e-6 ? (t0, t1) : null;
        }
    }

    /// <summary>Vijat që mund të ndërpriten rreth teksteve: të hollat, akset, kuotat, nivelet dhe shufrat në pamje (vija e hollë).</summary>
    public static readonly string[] GapLayers = { Layers.Thin, Layers.Hidden, Layers.Grid, Layers.Dim, Layers.Level, Layers.BarThin };

    // ---- ndihmës ----
    public Line L(P2 a, P2 b, string layer) => Add(new Line(a, b, layer));
    public PLine Rect(P2 a, P2 b, string layer, double w = 0) =>
        Add(new PLine(new[] { a, new P2(b.X, a.Y), b, new P2(a.X, b.Y) }, true, layer, w));
    /// <summary>Tekst; një tekst bosh (p.sh. fusha "KONTROLLOI" pa emër) nuk shtohet në vizatim.</summary>
    public Text T(P2 at, double h, string s, string layer = Layers.Text, HA ha = HA.Left, VA va = VA.Bottom, double rot = 0, bool bold = false)
    {
        var t = new Text(at, h, s ?? "", layer, ha, va, rot, bold);
        return string.IsNullOrWhiteSpace(t.S) ? t : Add(t);
    }

    /// <summary>Numri i pozicionit në rreth (①).</summary>
    public void Bubble(P2 c, int nr, double r = 2.0, string layer = Layers.Bar)
    {
        // numrat me 3 shifra (hekurat me dorë 101…) më të vegjël, që të rrinë brenda rrethit
        Of(Part ?? PartOf(nr), () => { Add(new Circle(c, r, layer)); Add(new Text(c, nr >= 100 ? r * 0.78 : r * 1.05, nr.ToString(), layer, HA.Center, VA.Middle)); });
    }

    /// <summary>
    /// Etiketa pranë një shufre vertikale: flluska dhe mbi të teksti i rrotulluar. Vihet pasi janë vizatuar vijat: ngrihet (ose ulet)
    /// sa pak të jetë e mundur, ndërmjet lo dhe hi, që asnjë vijë, kuotë ose tekst të mos e presë.
    /// </summary>
    public void LaneTag(double x, double y, double lo, double hi, int nr, double r, double gap, double h, string text)
    {
        double len = gap + TextMetrics.Width(text, h);
        if (hi - lo < len + r) lo = hi - len - r - 3;   // shufra më e shkurtër se etiketa: del poshtë saj, jo mbi grepin lart
        if (y + len > hi - 0.4) y = Math.Max(lo + r, hi - len - 0.4);   // kati i ulët (parapeti): etiketa nuk del mbi majën e shufrës
        // pengesat pranë korsisë së etiketës, si interval kuotash
        var no = new List<(double A, double B)>(); double x0 = x - r - 0.2, x1 = x + r + 0.2;
        void Seg(P2 a, P2 b)
        {
            if (Math.Max(a.X, b.X) < x0 || Math.Min(a.X, b.X) > x1) return;
            double Yat(double q) => Math.Abs(b.X - a.X) < 1e-6 ? a.Y : a.Y + (b.Y - a.Y) * Math.Clamp((q - a.X) / (b.X - a.X), 0, 1);
            double u = Math.Abs(b.X - a.X) < 1e-6 ? Math.Min(a.Y, b.Y) : Math.Min(Yat(x0), Yat(x1)), v = Math.Abs(b.X - a.X) < 1e-6 ? Math.Max(a.Y, b.Y) : Math.Max(Yat(x0), Yat(x1));
            no.Add((u, v));
        }
        void Bx(Box b) { if (b.MaxX > x0 && b.MinX < x1) no.Add((b.MinY, b.MaxY)); }
        foreach (var it in Items)
            switch (it)
            {
                case Line l: Seg(l.A, l.B); break;
                case PLine p: for (int i = 0; i + 1 < p.Pts.Count + (p.Closed ? 1 : 0); i++) Seg(p.Pts[i], p.Pts[(i + 1) % p.Pts.Count]); break;
                case Circle c: Bx(new Box(c.C.X - c.R, c.C.Y - c.R, c.C.X + c.R, c.C.Y + c.R)); break;
                case Text t: { var b = Box.Empty; t.Extend(ref b); Bx(b); break; }
                case Dim m: Seg(m.DA, m.DB); Bx(m.TextBox); break;
            }
        double Hit(double q) => no.Sum(n => Math.Max(0, Math.Min(n.B, q + len) - Math.Max(n.A, q - r) + 0.6));
        double best = y, cost = Hit(y);
        for (double s = 0.5; cost > 0 && (y + s + len <= hi || y - s - r >= lo); s += 0.5)
            foreach (var q in new[] { y + s, y - s })
                if (q + len <= hi && q - r >= lo && Hit(q) is var c && c < cost - 1e-6) { best = q; cost = c; }
        Bubble(new P2(x, best), nr, r);
        Add(new Text(new P2(x, best + gap), h, text, Layers.Text, HA.Left, VA.Middle, Math.PI / 2));
    }

    /// <summary>Shenja e nivelit: trekëndësh + kuota + emri.</summary>
    public void LevelMark(P2 at, string elev, string name, bool left = true)
    {
        double s = 2.2;
        Add(new PLine(new[] { at, at + new P2(-s / 2, s), at + new P2(s / 2, s) }, true, Layers.Text));
        Add(new Hatch(new[] { at, at + new P2(-s / 2, s), at + new P2(0, s) }, Layers.Text));
        double x = left ? -s : s;
        Add(new Text(at + new P2(x, s + 0.6), 2.2, elev, Layers.Text, left ? HA.Right : HA.Left, VA.Bottom));
        if (name.Length > 0 && name != elev) Add(new Text(at + new P2(x, -0.8), 1.8, name, Layers.Text, left ? HA.Right : HA.Left, VA.Top));
    }

    /// <summary>Titulli i pamjes: emri i nënvizuar + shkalla.</summary>
    public void ViewTitle(P2 at, string title, string scale, double h = 3.5)
    {
        var t = Add(new Text(at, h, title, Layers.Title, HA.Left, VA.Bottom, 0, true));
        double w = t.Width;
        L(at + new P2(0, -1.0), at + new P2(w, -1.0), Layers.Title);
        L(at + new P2(0, -1.6), at + new P2(w, -1.6), Layers.Thin);
        if (scale.Length > 0) Add(new Text(at + new P2(w + 3, 0), h * 0.7, scale, Layers.Text));
    }

    /// <summary>
    /// Zinxhir kuotash në të njëjtën vijë. Teksti që nuk hyn ndërmjet shenjave del anash: jashtë skajit të zinxhirit ose te fqinji që e ka
    /// tekstin e vet në vend ("45 | 5 | 30"). Kurrë mbi një segment pa tekst të vetin (do të lexohej si vlera e tij: "25 | 42.5 | 90"
    /// dilte "42.5 | 25 | 90"); atëherë del një rresht më lart mbi segmentin e vet.
    /// </summary>
    public void DimRow(IReadOnlyList<Dim> dims)
    {
        if (dims.Count == 0) return;
        var u = (dims[0].B - dims[0].A).Unit;
        // vendet maten përgjatë zinxhirit (mm letre), në rritje sipas drejtimit të kuotave
        var o = dims.OrderBy(q => ((q.DA + q.DB) / 2).Dot(u)).ToList(); int n = o.Count;
        var len = o.Select(q => (q.B - q.A).Len).ToList(); var tw = o.Select(q => TextMetrics.Width(q.Value, q.TextH)).ToList(); var mid = o.Select(q => ((q.DA + q.DB) / 2).Dot(u)).ToList();
        var place = new (double Shift, int Row)[n];
        var rows = new[] { new List<(double A, double B)>(), new List<(double A, double B)>() };
        // 1 mm mes dy shifrave: më afër "125" dhe "25" lexohen si një numër i vetëm
        bool Free(int i, double shift, int row) => rows[row].All(q => mid[i] + shift + tw[i] / 2 + 1 < q.A || mid[i] + shift - tw[i] / 2 - 1 > q.B);
        void Put(int i, double shift, int row) { rows[row].Add((mid[i] + shift - tw[i] / 2, mid[i] + shift + tw[i] / 2)); place[i] = (shift, row); }
        var narrow = Enumerable.Range(0, n).Where(i => len[i] < tw[i] + 0.8).ToList();
        foreach (var i in Enumerable.Range(0, n).Except(narrow)) Put(i, o[i].Shift, 0);
        foreach (var i in narrow.OrderByDescending(i => len[i]))
        {
            bool nextWide = i + 1 < n && len[i + 1] > tw[i + 1] + tw[i] + 2;
            int dir = i == 0 ? -1 : i == n - 1 ? 1 : nextWide ? 1 : -1;
            double side = len[i] / 2 + tw[i] / 2 + 0.9;
            var tries = new List<(double, int)>();
            foreach (int s in new[] { dir, -dir }) { int j = i + s; if (j < 0 || j >= n || !narrow.Contains(j)) tries.Add((s * side, 0)); }
            if (len[i] >= tw[i] + 0.1) tries.Add((0, 0));      // hyn ndërmjet shenjave, pa hapësirë anash
            tries.Add((0, 1));
            foreach (var q in new[] { 0.7, 1.2, 1.8, 2.5 }) { tries.Add((dir * tw[i] * q, 1)); tries.Add((-dir * tw[i] * q, 1)); }
            var (sh, row) = tries.FirstOrDefault(q => Free(i, q.Item1, q.Item2), (0, 1));
            Put(i, sh, row);
        }
        for (int i = 0; i < n; i++) Add(o[i] with { Shift = place[i].Shift, Lift = place[i].Row == 0 ? 0 : o[i].TextH + 0.7 });
    }

    /// <summary>
    /// Akset e një plani të vogël (vendndodhja) me rrathët në të dy skajet. Ku rrathët bien njëri mbi tjetrin – akset rrezore te
    /// qendra – mbetet rrethi i skajit të lirë; akset shumë të dendura marrin rreth një po, një jo.
    /// </summary>
    public void GridAxes(IEnumerable<Grid> grids, Func<P2, P2> map, double r = 2.6, double gap = 2)
    {
        var ends = new List<(P2 At, string Name, int G)>();
        int i = 0;
        foreach (var g in grids)
        {
            var a = map(g.A); var b = map(g.B); var u = (b - a).Unit;
            L(a - u * gap, b + u * gap, Layers.Grid);
            ends.Add((a - u * (gap + r), g.Name, i)); ends.Add((b + u * (gap + r), g.Name, i)); i++;
        }
        bool Hit(P2 x, P2 y) => (x - y).Len < 2 * r + 0.2;
        var crowd = ends.Select(e => ends.Any(o => o.G != e.G && Hit(o.At, e.At))).ToList();
        var kept = new List<P2>();
        for (int j = 0; j < ends.Count; j++)
        {
            if (crowd[j] && (!crowd[j ^ 1] || kept.Any(q => Hit(q, ends[j].At)))) continue;
            kept.Add(ends[j].At); GridBubble(ends[j].At, ends[j].Name, r);
        }
    }

    /// <summary>Rrethi i aksit me emrin (bubble).</summary>
    public void GridBubble(P2 c, string name, double r = 3.0)
    {
        Add(new Circle(c, r, Layers.GridHead));
        Add(new Text(c, r * 0.95, name, Layers.GridHead, HA.Center, VA.Middle));
    }
}

/// <summary>Shtresat e VAEKU (pamja si në RUBINI: hekuri i kuq, betoni gri).</summary>
public static class Layers
{
    public const string Frame = "VK-KORNIZA";
    public const string FrameThin = "VK-KORNIZA-HOLLE";
    public const string Title = "VK-TITUJ";
    public const string Text = "VK-TEKST";
    public const string Concrete = "VK-BETON";
    public const string ConcreteFill = "VK-BETON-MBUSHJE";
    public const string Bar = "VK-HEKUR";
    public const string Stirrup = "VK-STAFA";
    public const string BarThin = "VK-HEKUR-HOLLE";
    public const string Grid = "VK-AKSE";
    /// <summary>Rrethi dhe emri i aksit: vijë e plotë (vija e aksit është vijë-pikë).</summary>
    public const string GridHead = "VK-AKSE-RRATHE";
    public const string Dim = "VK-KUOTA";
    public const string Level = "VK-NIVELE";
    public const string Table = "VK-TABELA";
    public const string Thin = "VK-HOLLE";
    public const string Hidden = "VK-FSHEHUR";
    public const string Highlight = "VK-THEKSIM";
    /// <summary>Shufrat gjatësore në prerje: pika të zeza (si te Union Bank).</summary>
    public const string BarDot = "VK-HEKUR-PRERJE";
    /// <summary>Profili i çelikut në kolonat çelik–beton: kontura dhe mbushja gri.</summary>
    public const string Steel = "VK-PROFIL-CELIK";
    public const string SteelFill = "VK-PROFIL-CELIK-MBUSHJE";
    public const string SteelHidden = "VK-PROFIL-CELIK-FSHEHUR";
    /// <summary>Detajet e bazamentit: hidroizolimi, izolimi termik, dheu, zhavorri, betoni i varfër.</summary>
    public const string Membrane = "VK-HIDROIZOLIM";
    public const string Insulation = "VK-IZOLIM";
    public const string InsulationFill = "VK-IZOLIM-MBUSHJE";
    public const string Soil = "VK-DHE";
    public const string Gravel = "VK-ZHAVORR";
    public const string LeanFill = "VK-BETON-VARFER";
    /// <summary>Gërmimi: dheu i mbushur te prerja dhe shpatet, vija e ujit.</summary>
    public const string DigFill = "VK-GERMIM-DHE", Water = "VK-UJE";
    /// <summary>
    /// Plani i strukturave (K-SP), ngjyrat e matura nga Union Bank K-KP-07: soleta bezhë, trarët nën soletë gri me
    /// vijë të ndërprerë, elementet e prera (kolona, mure) portokalli, akset vijë-pikë e zezë.
    /// </summary>
    public const string PlanSlab = "VK-PLAN-SOLETE";
    public const string PlanSlabOther = "VK-PLAN-SOLETE-KUOTE";
    public const string PlanBeam = "VK-PLAN-TRARE";
    public const string PlanBeamEdge = "VK-PLAN-TRARE-FSHEHUR";
    public const string PlanCut = "VK-PLAN-PRERE";
    public const string PlanEdge = "VK-PLAN-KONTUR";
    public const string PlanGrid = "VK-PLAN-AKSE";
    public const string PlanBlock = "VK-PLAN-BLLOQE";
    /// <summary>Sfondi i bardhë i kutive të etiketave dhe i rombit të soletës.</summary>
    public const string PlanMask = "VK-PLAN-MASKE";
    /// <summary>Fundi i pishinës (blu e çelët).</summary>
    public const string PlanPool = "VK-PLAN-PISHINE";
    /// <summary>Gjurma dhe emri i kullave te katet e përbashkëta (blu).</summary>
    public const string PlanTower = "VK-PLAN-KULLA";
    /// <summary>Vijat e vizatuara me dorë te plani (moduli "Vija") që dalin edhe te fleta.</summary>
    /// <summary>Elementi që programi e supozon (nuk është në model): me të kuqe, që të konfirmohet.</summary>
    public const string PlanAssumed = "VK-PLAN-SUPOZUAR";
    public const string PlanLine = "VK-PLAN-VIJA";
    public const string PlanLineDash = "VK-PLAN-VIJA-NDERPRERE";

    /// <summary>Emri, ngjyra ACI, RGB, trashësia (mm), tipi i vijës.</summary>
    public sealed record Def(string Name, short Aci, byte R, byte G, byte B, double Lw, string Ltype);

    public static readonly Def[] All =
    {
        new(Frame,        7,   0,   0,   0, 0.50, "Continuous"),
        new(FrameThin,    7,   0,   0,   0, 0.18, "Continuous"),
        new(Title,        7,   0,   0,   0, 0.35, "Continuous"),
        new(Text,         7,   0,   0,   0, 0.18, "Continuous"),
        new(Concrete,     7,   0,   0,   0, 0.50, "Continuous"),
        new(ConcreteFill, 254, 240, 238, 235, 0.00, "Continuous"),
        new(Bar,          14, 133,  0,   0, 0.50, "Continuous"),
        new(Stirrup,      14, 133,  0,   0, 0.30, "Continuous"),
        new(BarThin,      14, 133,  0,   0, 0.18, "Continuous"),
        new(Grid,         8, 110, 110, 110, 0.18, "CENTER"),
        new(GridHead,     8, 110, 110, 110, 0.18, "Continuous"),
        new(Dim,          7,   0,   0,   0, 0.18, "Continuous"),
        new(Level,        7,   0,   0,   0, 0.18, "DASHED"),
        new(Table,        7,   0,   0,   0, 0.25, "Continuous"),
        new(Thin,         7,   0,   0,   0, 0.13, "Continuous"),
        new(Hidden,       8, 110, 110, 110, 0.18, "HIDDEN"),
        new(Highlight,    30, 226, 154, 105, 0.35, "Continuous"),
        new(BarDot,       7,   0,   0,   0, 0.18, "Continuous"),
        new(Steel,        250, 51,  51,  51, 0.35, "Continuous"),
        new(SteelFill,    253, 173, 173, 173, 0.00, "Continuous"),
        new(SteelHidden,  250, 51,  51,  51, 0.25, "HIDDEN"),
        new(Membrane,     5,   0,   0, 255, 0.50, "Continuous"),
        new(Insulation,   7,   0,   0,   0, 0.13, "Continuous"),
        new(InsulationFill, 51, 255, 245, 200, 0.00, "Continuous"),
        new(Soil,         34, 140, 100,  60, 0.13, "Continuous"),
        new(Gravel,       8, 110, 110, 110, 0.13, "Continuous"),
        new(LeanFill,     252, 215, 215, 215, 0.00, "Continuous"),
        new(DigFill,      254, 233, 222, 200, 0.00, "Continuous"),
        new(Water,        5,  21, 101, 192, 0.25, "HIDDEN"),
        new(PlanSlab,     254, 243, 237, 226, 0.00, "Continuous"),
        new(PlanSlabOther, 254, 240, 238, 235, 0.00, "Continuous"),
        new(PlanBeam,     254, 220, 217, 208, 0.00, "Continuous"),
        new(PlanBeamEdge, 7,   0,   0,   0, 0.18, "HIDDEN"),
        new(PlanCut,      30, 226, 154, 105, 0.00, "Continuous"),
        new(PlanAssumed,  1, 200,   0,   0, 0.35, "HIDDEN"),
        new(PlanLine,     7,   0,   0,   0, 0.25, "Continuous"),
        new(PlanLineDash, 7,   0,   0,   0, 0.25, "HIDDEN"),
        new(PlanEdge,     7,   0,   0,   0, 0.25, "Continuous"),
        new(PlanGrid,     7,   0,   0,   0, 0.18, "CENTER"),
        new(PlanBlock,    8, 110, 110, 110, 0.13, "HIDDEN"),
        new(PlanMask,     7, 255, 255, 255, 0.00, "Continuous"),
        new(PlanPool,     4, 207, 226, 238, 0.00, "Continuous"),
        new(PlanTower,    5,  21, 101, 192, 0.35, "CENTER"),
    };

    /// <summary>Shtresat që duken vetëm në ekran (tavolina "Armimi"): nuk dalin te fleta, DWG-ja dhe PDF-ja.</summary>
    public const string Live = "EKRAN-ZGJEDHUR", LiveFill = "EKRAN-ZGJEDHUR-MBUSHJE", LiveDash = "EKRAN-ZGJEDHUR-NDERPRERE", Good = "EKRAN-KALON", Bad = "EKRAN-NUK-KALON", Soft = "EKRAN-GRI",
        Spot = "EKRAN-SEGMENTI", Conc = "EKRAN-BETON", ConcEdge = "EKRAN-BETON-VIJE", Cut = "EKRAN-KOLONE", Rebar = "EKRAN-HEKUR", Hoops = "EKRAN-STAFA", SoftText = "EKRAN-TEKST-GRI", White = "EKRAN-BARDHE", Beam = "EKRAN-TRA";
    /// <summary>Grafikët e raportit teknik: X e kuqe, Y blu, rrjeta e zbehtë; faqet e pamjes 3D nga më e çelëta te më e errëta.</summary>
    public const string RepX = "RAPORT-X", RepY = "RAPORT-Y", RepGrid = "RAPORT-RRJETE", RepAxis = "RAPORT-BOSHT", RepLimit = "RAPORT-KUFI", RepEdge = "RAPORT-BRINJE", RepTop = "RAPORT-FAQE-1", RepSide = "RAPORT-FAQE-2", RepDark = "RAPORT-FAQE-3", RepUse = "RAPORT-PERDORIMI-";
    public static readonly Def[] Screen =
    {
        new(Live,     5,  21, 101, 192, 0.35, "Continuous"), new(LiveFill, 5, 217, 230, 246, 0.00, "Continuous"), new(LiveDash, 5, 21, 101, 192, 0.18, "DASHED"),
        new(Good,     3,  46, 139,  75, 0.35, "Continuous"), new(Bad,      1, 198,  40,  40, 0.35, "Continuous"), new(Soft,     8, 176, 174, 170, 0.18, "Continuous"),
        new(Spot,     1, 253, 236, 236, 0.00, "Continuous"), new(Conc,   254, 240, 238, 233, 0.00, "Continuous"), new(ConcEdge, 7, 30,  30,  30, 0.35, "Continuous"),
        new(Cut,    253, 214, 209, 200, 0.00, "Continuous"), new(Rebar,   14, 176,  32,  32, 0.50, "Continuous"), new(Hoops,   14, 205,  92,  92, 0.18, "Continuous"),
        new(RepX, 1, 179, 38, 30, 0.50, "Continuous"), new(RepY, 5, 21, 101, 192, 0.50, "Continuous"), new(RepGrid, 254, 226, 224, 218, 0.13, "Continuous"), new(RepAxis, 8, 90, 90, 90, 0.18, "Continuous"), new(RepLimit, 7, 60, 60, 60, 0.25, "HIDDEN"),
        new(RepEdge, 8, 96, 92, 86, 0.13, "Continuous"), new(RepTop, 254, 243, 240, 233, 0, "Continuous"), new(RepSide, 253, 221, 215, 203, 0, "Continuous"), new(RepDark, 252, 196, 188, 173, 0, "Continuous"),
        new(RepUse + "1", 254, 243, 233, 205, 0, "Continuous"), new(RepUse + "2", 254, 210, 226, 243, 0, "Continuous"), new(RepUse + "3", 254, 217, 234, 211, 0, "Continuous"), new(RepUse + "4", 254, 246, 216, 200, 0, "Continuous"), new(RepUse + "5", 254, 226, 217, 238, 0, "Continuous"), new(RepUse + "6", 254, 228, 228, 228, 0, "Continuous"),
        new(SoftText, 8, 110, 110, 110, 0.18, "Continuous"), new(White,    7, 255, 255, 255, 0.00, "Continuous"), new(Beam,   254, 227, 223, 214, 0.00, "Continuous"),
    };

    public static Def Get(string name) => All.FirstOrDefault(d => d.Name == name) ?? Screen.FirstOrDefault(d => d.Name == name) ?? All[3];
}
