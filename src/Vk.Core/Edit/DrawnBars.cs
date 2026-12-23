using Vk.Core.Rules;
using Vk.Core.Schedule;

namespace Vk.Core.Edit;

/// <summary>Forma e një hekuri të vizatuar me dorë: brinjët (mm), kthimet (°), gjatësia e prerjes dhe kodi BS 8666.</summary>
public sealed record DrawnShape(List<P2> Pts, bool Closed, List<double> Segs, List<double> Bends, double Length, string Code)
{
    public string SegText => string.Join("+", Segs.Select(x => Num.Cm(x)));
}

/// <summary>
/// Hekurat që projektuesi i vizaton vetë (polilinjë në pamje/prerje): pluginu i njeh si hekura – nga vizatimi dhe shkalla
/// nxjerr brinjët, kthimet, gjatësinë (e rrumbullakosur në 5 cm), kodin e formës, peshën – dhe i fut në tabelën e hekurit,
/// në panelin e elementit dhe në planin e prerjes nga shufrat 12 m.
/// </summary>
public static class DrawnBars
{
    /// <summary>Polilinja në mm letre → forma në mm reale.</summary>
    public static DrawnShape Analyze(IReadOnlyList<P2> paper, bool closed, double scale, double dia, Urim r)
    {
        var pts = new List<P2>();
        foreach (var q in paper.Select(x => x * scale))
            if (pts.Count == 0 || (q - pts[^1]).Len > 1) pts.Add(q);
        if (closed && pts.Count > 2 && (pts[0] - pts[^1]).Len <= 1) pts.RemoveAt(pts.Count - 1);
        // kulmet në vijë të drejtë hiqen (polilinjat e vizatuara me shumë pika)
        for (int i = pts.Count - 2; i >= 1; i--)
        {
            var u = (pts[i] - pts[i - 1]).Unit; var v = (pts[i + 1] - pts[i]).Unit;
            if (u.Dot(v) > 0.9995) pts.RemoveAt(i);
        }
        int n = pts.Count;
        var segs = new List<double>();
        for (int i = 1; i < n; i++) segs.Add((pts[i] - pts[i - 1]).Len);
        if (closed && n > 2) segs.Add((pts[0] - pts[^1]).Len);
        var bends = new List<double>();
        int m = closed ? n : n - 1;
        for (int i = closed ? 0 : 1; i < m; i++)
        {
            var a = pts[(i - 1 + n) % n]; var b = pts[i]; var c = pts[(i + 1) % n];
            double cs = Math.Clamp((b - a).Unit.Dot((c - b).Unit), -1, 1);
            bends.Add(Math.Acos(cs) * 180 / Math.PI);
        }
        double len = segs.Sum();
        if (closed) len += 2 * r.StirrupHook((int)dia);
        len = Num.Up(len, 50);
        return new DrawnShape(pts, closed, segs, bends, len, Code(pts, closed, bends));
    }

    static string Code(List<P2> pts, bool closed, List<double> bends)
    {
        if (closed) return "51";
        if (bends.Count == 0) return "00";
        bool all90 = bends.All(a => Math.Abs(a - 90) < 3);
        if (bends.Count == 1 && all90) return "11";
        if (bends.Count == 2 && all90)
        {
            var s0 = pts[0] - pts[1]; var s2 = pts[3] - pts[2];
            return s0.Dot(s2) > 0 ? "21" : "99";
        }
        if (bends.Count == 2 && bends.All(a => a < 45))
        {
            var s0 = (pts[1] - pts[0]).Unit; var s2 = (pts[3] - pts[2]).Unit;
            if (s0.Dot(s2) > 0.999) return "26";
        }
        return "99";
    }

    /// <summary>Numri i shufrave nga hapi dhe gjatësia e shpërndarjes (mm).</summary>
    public static int CountFor(double spread, double spacing) => spacing <= 0 ? 1 : (int)Math.Floor(spread / spacing + 1e-6) + 1;

    /// <summary>Etiketa në vizatim: "(101) 4Ø16 L=325" ose "(101) Ø10/20 L=325".</summary>
    public static string Label(DrawnBar b, DrawnShape s) =>
        $"({b.Nr}) " + (b.Spacing > 0 ? $"Ø{b.Dia}/{Num.Cm5(b.Spacing)}" : $"{b.Count}Ø{b.Dia}") + $" L={Num.Cm5(s.Length)}";

    /// <summary>Tabela e hekurit për hekurat e vizatuar (një fletë ose një element).</summary>
    public static BarSchedule Schedule(IEnumerable<DrawnBar> bars, Urim r)
    {
        var s = new BarSchedule();
        foreach (var b in bars.OrderBy(b => b.Nr))
        {
            var sh = Analyze(b.Pts, b.Closed, 1, b.Dia, r);
            var sk = Sketch(sh);
            s.Rows.Add(new BarRow(b.Nr, b.Dia, b.Closed ? "stafe" : "dorë", b.Closed ? BarRole.Stirrup : BarRole.Long, sh.Length,
                                  Math.Max(1, b.Count), Math.Max(1, b.Elements), sk) { Code = sh.Code, Note = b.Note.Length > 0 ? b.Note : "me dorë" });
        }
        s.Summarize();
        return s;
    }

    /// <summary>
    /// Skica për tabelën: stafat si janë (kulmet nga 0,0); shufrat e hapura në profilin e tabelës (w, z) – brinja më e gjatë
    /// shtrihet horizontalisht (z) dhe këmbët dalin lart/poshtë (w), si skicat e shufrave të pluginit.
    /// </summary>
    static List<P2> Sketch(DrawnShape sh) => ProfileSketch(sh.Pts, sh.Closed);

    /// <summary>Skica (w, z) e një forme të vërtetë (mm): brinja më e gjatë horizontalisht, këmbët lart/poshtë.</summary>
    public static List<P2> ProfileSketch(List<P2> pts, bool closed)
    {
        if (closed || pts.Count < 2)
        {
            var o = Box.Empty; foreach (var q in pts) o.Add(q);
            return pts.Select(q => q - o.Min).ToList();
        }
        int li = 1;
        for (int i = 2; i < pts.Count; i++) if ((pts[i] - pts[i - 1]).Len > (pts[li] - pts[li - 1]).Len) li = i;
        var u = (pts[li] - pts[li - 1]).Unit;
        var a = pts[li - 1];
        var loc = pts.Select(q => { var v = q - a; return new P2(v.Dot(u), v.Dot(u.Perp)); }).ToList();
        double z0 = loc.Min(q => q.X);
        // këmbët e shumicës lart (w > 0)
        double sgn = loc.Sum(q => q.Y) < 0 ? -1 : 1;
        return loc.Select(q => new P2(q.Y * sgn, q.X - z0)).ToList();
    }

    /// <summary>Copat për planin e prerjes nga shufrat 12 m.</summary>
    public static IEnumerable<CutPiece> Pieces(IEnumerable<DrawnBar> bars, Urim r) =>
        bars.Select(b => new CutPiece($"({b.Nr}) dorë", b.Dia, Analyze(b.Pts, b.Closed, 1, b.Dia, r).Length, Math.Max(1, b.Count) * Math.Max(1, b.Elements)));

    /// <summary>Pesha (kg) e hekurave të vizatuar.</summary>
    public static double Weight(IEnumerable<DrawnBar> bars, Urim r) =>
        bars.Sum(b => Analyze(b.Pts, b.Closed, 1, b.Dia, r).Length / 1000 * Urim.KgPerM(b.Dia) * Math.Max(1, b.Count) * Math.Max(1, b.Elements));

    /// <summary>Numri i radhës për një hekur të ri (101, 102…).</summary>
    public static int NextNr(ManualFile m, string sheet) =>
        Math.Max(100, m.Drawn.Where(b => b.Sheet == sheet).Select(b => b.Nr).DefaultIfEmpty(100).Max()) + 1;

    /// <summary>Hekurat e një elementi ("kolonë:C12"), pavarësisht shkallës/katit në shenjë.</summary>
    public static IEnumerable<DrawnBar> Of(ManualFile m, string kind, string id) =>
        m.Drawn.Where(b => RebarEditor.Parse(b.Ref) is { } q && q.Kind == kind && q.Id == id);
}
