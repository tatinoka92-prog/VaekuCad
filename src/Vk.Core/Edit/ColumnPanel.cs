using System.Globalization;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Një kat i kolonës në skedat e panelit (THEMELI, KATI 1 …).</summary>
public sealed record PanelStorey(string Name, string ElementId, string Section, bool Selected);

/// <summary>Një nga format e stafave (ikonat te "Forma"): stafat e asaj forme për shufrat e tanishme.</summary>
public sealed record TieOption(string Key, string Label, IReadOnlyList<IReadOnlyList<P2>> Hoops, bool Selected, bool Auto);

/// <summary>Një zonë e krehrit të stafave të katit: emri, kuotat e stafës së parë dhe të fundit, hapi dhe fusha që e ndryshon.</summary>
public sealed record PanelZone(string Name, double Z0, double Z1, double S, string Field)
{
    /// <summary>Kufijtë e zonës, siç kuotohen te vizatimi dhe te fleta.</summary>
    public double A { get; init; } = Z0;
    public double B { get; init; } = Z1;
    public double Length => B - A;
    public string From => Num.Level(A);
    public string To => Num.Level(B);
}

/// <summary>Një rresht i kontrollit: emri, vlera me kufirin ("2545 ≥ 1980 mm²") dhe nëse kalon.</summary>
public sealed record PanelCheck(string Name, string Value, bool Ok, string Ref, string Fix);

/// <summary>
/// Të dhënat e panelit të kolonës në dritaren e komponentëve (si mockup-i i Urimit): katet, shufrat kryesore me seksionin,
/// stafat me formën, krehri i katit, mbivendosja dhe ankerat, kontrolli live.
/// </summary>
public sealed class ColumnPanelData
{
    public string Mark { get; internal set; } = "";
    public string Axis { get; init; } = "";
    public string Section { get; init; } = "";
    public int Copies { get; init; } = 1;
    public List<string> Axes { get; } = new();
    public List<PanelStorey> Storeys { get; } = new();
    public string Storey { get; init; } = "";
    /// <summary>Katet ngjitur me të njëjtin seksion (THEMELI – KATI 2).</summary>
    public string SameRange { get; init; } = "";
    public List<string> SameLevels { get; } = new();

    // shufrat kryesore
    public bool IsRect { get; init; }
    public double B { get; init; }
    public double H { get; init; }
    public int Dia { get; init; }
    public int Nb { get; init; }
    public int Nh { get; init; }
    public int Count { get; init; }
    public double As { get; init; }
    public double Rho { get; init; }
    public double AsReq { get; init; }
    public string Steel { get; init; } = "";
    public List<int> Dias { get; } = new();
    /// <summary>Seksioni për figurën: kontura, shufrat (qendra, Ø) dhe stafat (kulmet).</summary>
    public IReadOnlyList<P2> Outline { get; init; } = Array.Empty<P2>();
    public List<(P2 At, double Dia)> Bars { get; } = new();
    public List<IReadOnlyList<P2>> Hoops { get; } = new();
    /// <summary>Prerja siç armohet: shufrat me Ø-në e tyre dhe stafat (për vizatimin te "Armimi").</summary>
    public SectionBars? Design { get; set; }
    /// <summary>Shufrat ose stafat e brendshme janë vendosur me dorë te "Armimi".</summary>
    public bool HandBars { get; init; }
    public bool HandTies { get; init; }

    // stafat
    public int StirrupDia { get; init; }
    public string HookText { get; init; } = "";
    public bool AllHeld { get; init; }
    public List<TieOption> Ties { get; } = new();

    // krehri
    public double StoreyH { get; init; }
    public List<PanelZone> Zones { get; } = new();

    // mbivendosja dhe ankerat
    public bool HasLap { get; init; }
    public int LapDia { get; init; }
    public double LapLen { get; init; }
    public int LapAuto { get; init; }
    public List<int> LapOptions { get; } = new();
    public string LapText { get; init; } = "";
    public string Foot { get; init; } = "";
    public string FootText { get; init; } = "";
    public string Top { get; init; } = "";
    public string TopText { get; init; } = "";

    // kontrolli
    // seksioni (i ndryshueshëm në plugin, vetëm drejtkëndësh)
    public bool CanResize { get; init; }
    /// <summary>Përmasat e Revit/MIDAS kur seksioni është ndryshuar në plugin; 0 = i pandryshuar.</summary>
    public double SrcB { get; init; }
    public double SrcH { get; init; }
    // këmbët e stafave
    public int LegsB { get; init; }
    public int LegsH { get; init; }
    // analiza nga forcat e MIDAS-it
    public ColumnAnalysisResult? Analysis { get; init; }
    /// <summary>Shfrytëzimi me shufrat e tanishme (−1 = pa analizë) dhe pika qeverisëse.</summary>
    public double Util { get; init; } = -1;
    public DesignPoint? UtilAt { get; init; }

    public Status Verdict { get; init; }
    public string Reserve { get; init; } = "";
    public List<PanelCheck> Checks { get; } = new();
}

public static class ColumnPanel
{
    public static readonly Dictionary<string, string> TieLabels = new()
    {
        ["perimetri"] = "vetëm stafa e jashtme", ["çifte"] = "stafa të brendshme rreth çifteve të shufrave",
        ["romb"] = "stafë rombike nëpër shufrat e mesit", ["rrjetë"] = "stafa të mbivendosura (rrjetë)",
    };
    public static readonly Dictionary<string, string> FootLabels = new() { ["jashtë"] = "me këmbë jashtë", ["brenda"] = "me këmbë brenda", ["drejt"] = "drejt (pa këmbë)" };
    public static readonly Dictionary<string, string> TopLabels = new() { ["brenda"] = "kthim 90° brenda", ["jashtë"] = "kthim 90° jashtë", ["drejt"] = "drejt (pa kthim)" };

    /// <summary>
    /// Ndërton panelin nga projekti i armuar <paramref name="p"/> (kopja me ndryshimet e panelit) për katin <paramref name="id"/>.
    /// </summary>
    public static ColumnPanelData? Build(VkProject p, Urim r, string id, ManualSpec? spec, IReadOnlyList<ElementCheck> checks)
    {
        r = r.For(p.Info);
        var stacks = Columns.Stacks(p, r);
        var s = stacks.FirstOrDefault(x => x.Storeys.Any(t => t.Col.Id == id));
        if (s is null) return null;
        var g = Columns.Group(stacks).FirstOrDefault(x => x.Members.Contains(s));
        int idx = s.Storeys.FindIndex(t => t.Col.Id == id);
        var st = s.Storeys[idx]; r = r.Of(st.Col);
        double cover = p.Info.CoverColumn;
        string axis = s.Where;
        string chosen = p.Chosen.GetValueOrDefault(ColumnDetailer.Kind + ":" + id)?.GetValueOrDefault("gjatësor") ?? "";

        // rregullat e katit me opsionet me dorë (si ColumnDetailer)
        var zones = Columns.StirrupZones(st).OrderBy(z => z.Z0).ToList();
        int dst = zones.Count > 0 ? (int)zones.Max(z => z.Dia) : r.StirrupDia;
        var rr = dst == r.StirrupDia ? r : r.WithStirrup(dst);
        if (spec is { Ties.Length: > 0 } or { LegsB: > 0 } or { LegsH: > 0 })
        {
            rr = rr.Copy();
            if (spec.Ties.Length > 0) rr.ColumnTies = spec.Ties;
            if (spec.LegsB > 0) rr.ColumnLegsB = spec.LegsB;
            if (spec.LegsH > 0) rr.ColumnLegsH = spec.LegsH;
        }
        string dots = p.Chosen.GetValueOrDefault(ColumnDetailer.Kind + ":" + id)?.GetValueOrDefault(ColumnHand.KeyBars) ?? "", ties = spec?.Hoops ?? "";
        var sb = dots.Length > 0 && st.Sec.Steel is null ? ColumnHand.Apply(st.Sec, SectionDesign.Design(st.Sec, 0, cover, rr), dots, "", cover, rr)
               : chosen.Length > 0 ? ColumnDetailer.FromSpec(st.Sec, chosen, cover, rr) : null;
        if (sb is not null && ties.Length > 0) sb = ColumnHand.Apply(st.Sec, sb, "", ties, cover, rr);
        var grid = sb?.Grid;
        int dia = sb?.Dia ?? (int)(st.Long.FirstOrDefault()?.Dia ?? 0);
        int count = sb?.Pos.Count ?? st.Main.Sum(x => x.Count);
        double area = sb?.As ?? count * Urim.Area(dia);

        // katet ngjitur me të njëjtin seksion
        int lo = idx, hi = idx;
        while (lo > 0 && ColumnDetailer.SameSection(s.Storeys[lo - 1], st)) lo--;
        while (hi < s.Storeys.Count - 1 && ColumnDetailer.SameSection(s.Storeys[hi + 1], st)) hi++;

        // mbivendosja mbi soletën poshtë këtij kati: shufrat e katit poshtë hyjnë në këtë kat
        bool hasLap = idx > 0;
        int dLap = hasLap ? Math.Max(dia, (int)(s.Storeys[idx - 1].Long.FirstOrDefault()?.Dia ?? dia)) : dia;
        double lapAutoLen = hasLap ? r.Of(new[] { s.Storeys[idx - 1].Col, st.Col }).Lap(dLap) : 0;
        int lapAuto = dLap > 0 ? (int)Math.Round(lapAutoLen / dLap) : 0;
        var lz = hasLap ? Columns.LapZone(s, idx) : null;
        double lapLen = lz is { } l ? l.Top - st.Z0 : lapAutoLen;
        int lapDia = spec is { LapDia: > 0 } ? spec.LapDia : lapAuto;

        string foot = s.Storeys.Select(t => p.Manual.For(Columns.BaseMark(t.Col.Mark), axis, t.BaseName)).FirstOrDefault(x => x is { Foot.Length: > 0 })?.Foot ?? r.ColumnFoot;
        string top = s.Storeys.Select(t => p.Manual.For(Columns.BaseMark(t.Col.Mark), axis, t.BaseName)).LastOrDefault(x => x is { Top.Length: > 0 })?.Top ?? r.ColumnTop;
        double footLen = foot == "drejt" ? 0 : r.Foot(dia);

        var mine = checks.Where(c => c.Cat == Cat.Column && c.Ids.Contains(id)).SelectMany(c => c.Lines).ToList();
        var an = ColumnAnalysis.Ensure(st, r, cover);
        var util = an is not null && sb is not null ? ColumnAnalysis.Utilization(st, r, cover, sb.Bars.ToList()) : null;
        var res = new ColumnPanelData
        {
            Mark = g?.Mark ?? s.Mark, Axis = axis, Section = Sec(st.Sec), Copies = g?.Count ?? 1, Storey = st.BaseName,
            SameRange = lo == hi ? st.BaseName : $"{s.Storeys[lo].BaseName} – {s.Storeys[hi].BaseName}",
            IsRect = st.Sec.IsRect && grid is not null, B = st.Sec.B, H = st.Sec.H, Dia = dia,
            Nb = grid?.Nx ?? 0, Nh = grid?.Ny ?? 0, Count = count, As = area, Rho = st.Sec.Area > 0 ? area / st.Sec.Area : 0,
            AsReq = st.Col.Req?.AsLong ?? 0, Steel = p.Info.Steel ?? "B500C", Outline = st.Sec.Outline,
            StirrupDia = dst, HookText = $"grepa 135° ({Num.F(r.StirrupHookFactor, "0")}Ø)",
            AllHeld = mine.Where(x => x.Name.Contains("mbajtur")).All(x => x.Ok),
            StoreyH = st.Height, HandBars = dots.Length > 0, HandTies = ties.Length > 0,
            HasLap = hasLap, LapDia = lapDia, LapAuto = lapAuto, LapLen = lapLen,
            LapText = hasLap ? $"= {Num.Cm(spec is { LapDia: > 0 } ? Num.Up(lapDia * dLap, 10) : lapLen)} cm, me kthesë 1:{Num.F(r.CrankSlope, "0")}" : "kati i parë: shufrat nisin nga themeli",
            Foot = foot, Top = top,
            FootText = idx == 0 || s.Storeys.Count == 1
                ? (foot == "drejt" ? $"lbd ≥ {Num.Cm(r.Anchorage(dia))} cm brenda themelit" : $"këmba {Num.Cm(footLen)} cm, lbd ≥ {Num.Cm(r.Anchorage(dia))} cm")
                : $"vlen te kati i parë ({s.Storeys[0].BaseName})",
            TopText = idx == s.Storeys.Count - 1 ? (top == "drejt" ? "pa kthim në soletën e fundit" : "në soletën e fundit") : $"vlen te kati i fundit ({s.Storeys[^1].BaseName})",
            CanResize = st.Sec.IsRect && st.Col.Profile is null, SrcB = st.Col.SrcB, SrcH = st.Col.SrcH,
            LegsB = sb is null ? 0 : ColumnDesign.LegPlaces(sb.Hoops, new P2(0, 1)), LegsH = sb is null ? 0 : ColumnDesign.LegPlaces(sb.Hoops, new P2(1, 0)),
            Analysis = an, Util = util?.U ?? -1, UtilAt = util?.P,
            Verdict = mine.Count == 0 ? Status.NoRebar : mine.All(x => x.Ok) ? Status.Ok : Status.Fail,
            Reserve = Reserve(mine),
        };
        if (g is not null) res.Axes.AddRange(g.Members.Select(m => m.Where));
        foreach (var t in s.Storeys) res.Storeys.Add(new PanelStorey(t.BaseName, t.Col.Id, Sec(t.Sec), t == st));
        for (int k = lo; k <= hi; k++) res.SameLevels.Add(s.Storeys[k].BaseName);
        res.Dias.AddRange(r.ColumnDia.Concat(r.ColumnDiaExtra).Append(dia).Where(x => x > 0).Distinct().OrderBy(x => x));
        if (sb is not null)
        {
            res.Bars.AddRange(sb.Bars);
            res.Hoops.AddRange(sb.Hoops.Select(h => h.Corners)); res.Design = sb;
        }
        // format e stafave: ikona për secilën me shufrat e tanishme; e zgjedhura = me dorë, ose ajo që përputhet me pluginin
        if (grid is not null && st.Sec.IsRect)
        {
            var autoHoops = SectionDesign.FromGrid(st.Sec, grid, cover, Tie(r, r.ColumnTies)).Hoops;
            foreach (var f in ManualSpec.TieForms)
            {
                if (f == "romb" && !(grid.Nx % 2 == 1 && grid.Ny % 2 == 1)) continue;
                var hs = SectionDesign.FromGrid(st.Sec, grid, cover, Tie(r, f)).Hoops;
                bool same = Same(hs, autoHoops);
                res.Ties.Add(new TieOption(f, TieLabels[f], hs.Select(h => h.Corners).ToList(),
                                           ties.Length == 0 && (spec is { Ties.Length: > 0 } ? spec.Ties == f : same), same));
            }
            // dy forma me të njëjtat stafa: mbahet vetëm e para
            var dedup = res.Ties.GroupBy(t => Sig(t.Hoops)).Select(x => x.OrderByDescending(t => t.Selected).First()).ToList();
            res.Ties.RemoveAll(t => !dedup.Contains(t));
        }
        // krehri: zonat e stafave të katit me emrat e tyre (ColumnDetailer)
        foreach (var x in st.Stirrups.Where(x => x.Curve.Count > 0).OrderBy(x => x.Curve.Min(q => q.Z)))
        {
            double z0 = x.Curve.Min(q => q.Z), z1 = z0 + x.Dist.Z;
            if (res.Zones.Any(q => Math.Abs(q.Z0 - z0) < 10 && Math.Abs(q.Z1 - z1) < 10)) continue;
            double sp = x.Spacing > 0 ? x.Spacing : x.Count > 1 ? x.Dist.Z / (x.Count - 1) : 0;
            var (name, field) = x.Zone switch
            {
                "mbivendosja" => ("Mbivendosja mbi soletë", "hapi mbivendosje"),
                "kritike poshtë" => ("Kritike poshtë (lcr)", "stafat:kritike"),
                "kritike" => ("Kritike (gjithë kati)", "stafat:kritike"),
                "mesi" => ("Mesi", "stafat:mesi"),
                "mbivendosja në mes" => ("Mbivendosja në mes", "stafat:kritike"),
                "kritike lart" => (st.JointDepth > 0 && st.Stirrups.Any(y => y.Zone == "nyja") ? "Kritike lart" : "Kritike lart + nyja", "hapi lart"),
                "nyja" => ("Nyja", "hapi lart"),
                _ => ("Zona", "stafat:kritike"),
            };
            res.Zones.Add(new PanelZone(name, z0, z1, sp, field));
        }
        var bnd = Columns.StirrupBorders(st, res.Zones.Select(q => (q.Z0, q.Z1, q.S)).ToList(), j => res.Zones[j].Name == "Nyja");
        for (int j = 0; j < res.Zones.Count; j++) res.Zones[j] = res.Zones[j] with { A = bnd[j], B = bnd[j + 1] };
        foreach (var c in mine) res.Checks.Add(new PanelCheck(c.Name, $"{c.Value} {c.Limit}".Trim(), c.Ok, c.Ref, c.Fix));
        return res;
    }

    static Urim Tie(Urim r, string f) { var c = r.Copy(); c.ColumnTies = f; return c; }

    static string Sig(IEnumerable<IReadOnlyList<P2>> hs) =>
        string.Join("|", hs.Select(h => string.Join(";", h.Select(q => $"{Num.K(q.X, 1)},{Num.K(q.Y, 1)}"))).OrderBy(x => x));

    static bool Same(IReadOnlyList<Hoop> a, IReadOnlyList<Hoop> b) => Sig(a.Select(h => h.Corners)) == Sig(b.Select(h => h.Corners));

    /// <summary>"40x60" → "40×60" (cm).</summary>
    public static string Sec(Section s) => s.Label.Replace("x", "×");

    /// <summary>Rezerva më e vogël ndër kontrollet me numra ("29% (As)"); bosh kur nuk ka.</summary>
    public static string Reserve(IEnumerable<CheckLine> lines)
    {
        double best = double.MaxValue; string who = "";
        foreach (var l in lines.Where(x => x.Ok))
        {
            if (First(l.Value) is not { } v || First(l.Limit) is not { } lim || lim <= 0) continue;
            string t = l.Limit.TrimStart();
            double res = t.StartsWith("≥") ? (v - lim) / lim : t.StartsWith("≤") ? (lim - v) / lim : double.NaN;
            if (double.IsNaN(res) || res < 0) continue;
            if (res < best) { best = res; who = Short(l.Name); }
        }
        return who.Length == 0 ? "" : $"{Math.Round(100 * best):0}% ({who})";
    }

    static string Short(string name)
    {
        var n = name.Trim();
        int cut = n.IndexOfAny(new[] { ' ', '=', '≥', '≤', '(' });
        return cut > 0 ? n[..cut] : n;
    }

    static double? First(string s)
    {
        int i = 0;
        while (i < s.Length && !(char.IsDigit(s[i]) || s[i] == '-' && i + 1 < s.Length && char.IsDigit(s[i + 1]))) i++;
        int j = i;
        while (j < s.Length && (char.IsDigit(s[j]) || s[j] == '.' || s[j] == ',' || s[j] == '-' && j == i)) j++;
        return j > i && double.TryParse(s[i..j].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
    }
}
