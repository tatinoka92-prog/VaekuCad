using System.Text;
using System.Text.Json.Nodes;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Mcp;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// Plani i strukturave me numra, për Claude-in dhe ChatGPT-në: lista e elementeve të një kati me id dhe koordinata, dhe një listë
/// ndryshimesh (mjeti edit_plan). Kalon nga i njëjti redaktor si miu, prandaj trarët, soletat dhe katet TIP ndjekin njësoj. Gjatësitë në cm.
/// </summary>
public static partial class PlanScript
{
    static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");
    static string At(P2 q) => $"({Cm(q.X)}; {Cm(q.Y)})";

    /// <summary>Kati me këtë emër; bosh = i pari mbi themelin. Null = nuk ka kat me këtë emër.</summary>
    public static Level? LevelOf(VkProject p, string? name)
    {
        var l = p.Levels.OrderBy(x => x.Elev).ToList();
        if (string.IsNullOrWhiteSpace(name)) return l.Count > 1 ? l[1] : l.FirstOrDefault();
        name = name.Trim();
        return l.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? l.FirstOrDefault(x => x.Key.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? l.FirstOrDefault(x => x.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
    }

    static string NoLevel(VkProject p, string? name) => $"Kati '{name}' nuk u gjet. Katet: {string.Join(", ", p.Levels.OrderBy(l => l.Elev).Select(l => l.Name))}.";

    /// <summary>Elementet e planit të një kati: id, emri si në plan, përmasat dhe vendi.</summary>
    public static (bool Ok, string Text) List(PlanSession s, string? level)
    {
        if (LevelOf(s.Live, level) is not { } lv) return (false, NoLevel(s.Live, level));
        var pl = PlanLevel.Of(s.Live, lv); var sb = new StringBuilder();
        sb.AppendLine($"{lv.Name} ({Num.F(lv.Elev / 1000, "0.00")} m), {pl.Els.Count} elemente. Koordinatat në cm; id | emri | përmasat | vendi.");
        sb.AppendLine("Katet: " + Storeys(s.Levels()));
        if (s.Live.Towers is { Count: > 0 }) sb.AppendLine("Kullat: " + Towers(s));
        foreach (var g in pl.Els.GroupBy(e => e.Cat).OrderBy(g => g.Key))
            foreach (var e in g.OrderBy(e => s.Name(e.E), NaturalComparer.Instance))
            {
                string size = e.Cat switch { Cat.Column or Cat.Beam => e.E.H > 0 ? $"{Cm(e.E.B)}x{Cm(e.E.H)}" : $"Ø{Cm(e.E.B)}", _ => $"t={Cm(e.E.B)}" };
                var b = Geo.BoundsOf(e.Poly);
                string place = e.Line ? $"{At(e.A)} → {At(e.B)}" : e.Cat == Cat.Column ? At(e.A) : $"{At(b.Min)} … {At(b.Max)}";
                sb.AppendLine($"  {e.Id} | {s.Name(e.E)} | {size} | {place}{(e.Below ? " | mbaron këtu" : "")}");
                if (e.Cat == Cat.Wall && !e.Below) foreach (var o in e.E.Openings.Where(o => pl.OnFloor(e, o)))
                    sb.AppendLine($"      hapje {o.Kind} {Cm(o.Width)}x{Cm(o.Head - o.Sill)}, {Cm(Math.Max(0, PlanOpenings.BaseOf(e.E) + o.Sill - lv.Elev))} nga dyshemeja, qendra {At(PlanOpenings.At(e.E, o.Offset + o.Width / 2))}");
            }
        var stairs = StairPlan.Groups(s.Live, pl.Els.Where(e => e.Cat == Cat.Stair).Select(e => e.Id).ToHashSet());
        if (stairs.Count > 0) sb.AppendLine("Shkallët (set_stair merr id-në e çdo pjese):");
        foreach (var g in stairs)
        {
            var (z0, z1) = StairPlan.Span(g); var c = StairPlan.Read(g); string ids = string.Join(", ", g.Select(e => e.Id));
            sb.AppendLine(c is null ? $"  {g[0].Mark} | {ids} | krahë të lakuar (ndryshohen te Revit-i)"
                : $"  {g[0].Mark} | {ids} | {c.Shape}, {string.Join("+", c.Legs.Select(l => l.N))} ngritje {Num.F((z1 - z0) / Math.Max(1, c.N) / 10, "0.0")}/{Cm(c.G)}, krahu {Cm(c.W)}, t={Cm(c.T)} | nis te {At(c.At)}, drejtimi {Num.F(c.Angle, "0.#")}°" +
                  string.Concat(c.Legs.Skip(1).Select((l, i) => $" | kthesa {Num.F(l.Turn, "0.#")}°, sheshpushimi {l.Land!.Form switch { LandForm.Cut => "i thyer", LandForm.Arc => "me hark", LandForm.Skew => $"me kënd {Num.F(l.Land.Skew, "0.#")}°", LandForm.Free => "me dorë", _ => "i drejtë" }}")));
        }
        var an = Vk.Core.Analysis.Analytic.Floor(s.Live, pl, s.Rules.AnalyticMerge); sb.AppendLine($"Lidhjet analitike: {Vk.Core.Analysis.Analytic.Sum(an)}");
        string Who(string id) => s.Live.Elements.FirstOrDefault(e => e.Id == id) is { } e ? $"{s.Name(e)} [{id}]" : id;
        foreach (var l in an.Links.Where(l => l.Kind != Vk.Core.Analysis.LinkKind.Direct).OrderBy(l => l.Ok).Take(60))
            sb.AppendLine($"  {Who(l.Elem)}{(l.Host.Length > 0 ? $" te {Who(l.Host)} | e = {Cm(l.E.Len)} cm, {Vk.Core.Analysis.Analytic.Name(l.Kind)}{(l.Ok ? "" : $", mbi bc/4 = {Cm(l.Limit)} cm (EC8 5.4.1.2.1)")}" : $" | {Vk.Core.Analysis.Analytic.Name(l.Kind)} te {At(l.Axis)}")}");
        foreach (var g in s.Live.WallGroups ?? new()) if (g.Walls.Where(id => pl.Get(id) is not null).ToList() is { Count: > 0 } here) sb.AppendLine($"Grupi i mureve {g.Name} (ungroup_walls e ndan): {string.Join(", ", here.Select(Who))}");
        LoadText(s, lv, sb);
        var digs = new PlanEditor(s, lv).Digs.ToList(); if (digs.Count > 0) sb.AppendLine("Gërmimi (dig me id e ndryshon, delete_dig e heq; fletët K-GR):"); foreach (var d in digs) DigText(s, d, sb);
        if (s.Notes.Cuts.Count > 0) { sb.AppendLine("Prerjet e objektit (section me name e ndryshon, delete_section e heq; fletët K-PO):"); var ce = new PlanEditor(s, lv); foreach (var c in s.Notes.Cuts) CutText(ce, c, sb); }
        var lines = s.Notes.Lines.Where(l => l.On(lv)).ToList();
        if (lines.Count > 0) sb.AppendLine("Vijat ndihmëse (convert_line i kthen në element):");
        foreach (var l in lines) sb.AppendLine($"  {l.Id} | {l.Text()}{(l.All ? " | në çdo kat" : "")}{(l.Print ? " | te fleta" : "")} | {string.Join(" ", l.P.Take(12).Select(At))}{(l.P.Count > 12 ? " …" : "")}");
        var texts = s.Notes.Texts.Where(t => t.On(lv)).ToList(); if (texts.Count > 0) sb.AppendLine("Shkrimet dhe shënimet e përdoruesit (delete_text i heq):");
        foreach (var t in texts) sb.AppendLine($"  {t.Id} | \"{t.Text.Replace("\n", " / ")}\" | {At(t.At)}{(t.Tip is { } tp ? $" | shigjeta te {(t.El is { } el ? Who(el) : At(tp))}" : "")}{(t.All ? " | në çdo kat" : "")}");
        var dims = s.Notes.Dims.Where(t => t.On(lv)).ToList(); if (dims.Count > 0) sb.AppendLine("Kuotat e përdoruesit (delete_dim i heq):");
        foreach (var t in dims) sb.AppendLine($"  {t.Id} | {(PlanSheet.Measure(s.Live, s.FloorOf(lv), t) is { } ml ? PlanEditor.DimText(ml) : "elementet nuk janë më")} | {string.Join(", ", t.Els.Select(e => e.StartsWith(PlanDim.AxisPrefix, StringComparison.Ordinal) ? "aksi " + e[PlanDim.AxisPrefix.Length..] : Who(e)))}");
        if (s.FloorOf(lv) is { } own && !s.Notes.PageOf(own).Auto) sb.AppendLine($"{(s.Notes.OwnPage(own) ? "Fleta e këtij kati" : "Fletët K-SP")} (sheet e ndryshon): {s.Notes.PageOf(own).Text()}");
        return (true, sb.ToString().TrimEnd());
    }

    static StairShape? ShapeAs(string s) => s.Trim().ToLowerInvariant() switch { "" or "u" => StairShape.U, "one" or "single" => StairShape.One, "line" or "straight" => StairShape.Line, "l" => StairShape.L, "angle" => StairShape.Angle, "three" => StairShape.Three, _ => null };

    /// <summary>Sheshpushimi nga hapi: landing (straight, skew, cut, arc), depth, radius (prerja ose harku), skew në gradë.</summary>
    static string? Land(JsonObject a, Func<string, double> n, StairLand l)
    {
        string f = (McpProtocol.Str(a, "landing") ?? "").Trim().ToLowerInvariant();
        LandForm? form = f switch { "" => a["skew"] is not null ? LandForm.Skew : l.Form, "straight" => LandForm.Straight, "skew" or "angle" => LandForm.Skew, "cut" or "broken" => LandForm.Cut, "arc" => LandForm.Arc, _ => null };
        if (form is null) return $"landing '{f}' nuk njihet (straight, skew, cut, arc)"; l.Form = form.Value; if (a["depth"] is not null) l.D = n("depth");
        l.R = l.Form is LandForm.Cut or LandForm.Arc ? a["radius"] is not null ? n("radius") : l.R : 0; l.Skew = l.Form == LandForm.Skew ? McpProtocol.Num(a, "skew", l.Skew == 0 ? 15 : l.Skew) : 0; return null;
    }

    /// <summary>Vija nga hapi add_line: forma, pikat [x, y, R] (R = pjesa deri te tjetra është hark, + jashtë/majtas …), qendra dhe rrezja.</summary>
    static (PlanLine? L, string Why) Drawn(JsonObject a, Func<string, double> n)
    {
        string f = (McpProtocol.Str(a, "form") ?? "").Trim().ToLowerInvariant(); var pts = (a["points"] as JsonArray)?.OfType<JsonArray>().Where(q => q.Count >= 2).ToList() ?? new();
        double V(JsonArray q, int i) => q.Count > i ? McpProtocol.Num(new JsonObject { ["v"] = q[i]?.DeepClone() }, "v", 0) * 10 : 0;
        LineForm? form = f switch { "" => n("radius") > 0 ? LineForm.Circle : pts.Count > 2 ? LineForm.Poly : pts.Count == 0 && a["x2"] is not null || pts.Count == 2 ? LineForm.Line : null, "line" => LineForm.Line, "polyline" or "poly" => LineForm.Poly,
            "spline" => LineForm.Spline, "rect" or "rectangle" or "square" => LineForm.Rect, "circle" => LineForm.Circle, _ => null };
        if (form is null) return (null, f.Length == 0 ? "mungon form (line, polyline, spline, rect, circle) ose points" : $"forma '{f}' nuk njihet (line, polyline, spline, rect, circle)");
        var l = new PlanLine { Form = form.Value, Dash = McpProtocol.Bool(a, "dash", false), Print = McpProtocol.Bool(a, "print", false), All = McpProtocol.Bool(a, "all", false), P = pts.Select(q => new P2(V(q, 0), V(q, 1))).ToList() };
        P2 p1 = new(n("x"), n("y")), p2 = new(n("x2"), n("y2"));
        switch (form)
        {
            case LineForm.Circle: if (l.P.Count == 0) l.P.Add(p1); l.P.RemoveRange(1, l.P.Count - 1); l.R = n("radius"); break;
            case LineForm.Line: if (l.P.Count < 2) l.P = new() { p1, p2 }; if (l.P.Count > 2) l.Form = LineForm.Poly; break;
            case LineForm.Rect:
            {
                // dy cepa, ose cepi x, y me b × h dhe këndin
                l.Closed = true; if (l.P.Count == 4) break; double g = McpProtocol.Num(a, "angle", 0) * Math.PI / 180; if (l.P.Count == 2) (p1, p2) = (l.P[0], l.P[1]);
                P2 d = n("b") > 0 ? new P2(n("b"), n("h") > 0 ? n("h") : n("b")) : (p2 - p1).Rot(-g); if (Math.Min(Math.Abs(d.X), Math.Abs(d.Y)) < 10) return (null, "drejtkëndëshi ka nevojë për dy cepa (x, y, x2, y2) ose x, y, b, h");
                l.P = new[] { new P2(0, 0), new P2(d.X, 0), d, new P2(0, d.Y) }.Select(q => p1 + q.Rot(g)).ToList(); break;
            }
            default:
                l.Closed = McpProtocol.Bool(a, "closed", false) && l.P.Count > 2;
                if (form == LineForm.Poly && pts.Any(q => V(q, 2) != 0))
                {
                    // + = harku del në të djathtë të drejtimit (jashtë, kur kontura shkon kundër orës)
                    double side = l.Closed && Geo.Area(l.P) < 0 ? -1 : 1; l.Bulge = new();
                    for (int i = 0; i < l.P.Count; i++)
                    {
                        double r = V(pts[i], 2); bool last = i == l.P.Count - 1 && !l.Closed; double k = r == 0 || last ? 0 : Contour.BulgeOf((l.P[(i + 1) % l.P.Count] - l.P[i]).Len, r * side);
                        if (r != 0 && !last && k == 0) return (null, $"rrezja {Num.F(Math.Abs(r) / 10, "0.#")} cm është më e vogël se gjysma e pjesës {i + 1}"); l.Bulge.Add(k);
                    }
                }
                break;
        }
        return l.Error.Length > 0 ? (null, l.Error) : (l, "");
    }

    static LineTo? ToOf(string s) => s.Trim().ToLowerInvariant() switch
    { "" or "line" => LineTo.None, "column" => LineTo.Column, "beam" => LineTo.Beam, "wall" => LineTo.Wall, "basement" or "basement_wall" => LineTo.Basement, "slab" => LineTo.Slab, "opening" or "hole" => LineTo.Hole, _ => null };

    /// <summary>"PERDHE 0.00 h=300, KATI 1 +3.00 h=300, TARRACA +6.00": kuota dhe lartësia e çdo kati.</summary>
    public static string Storeys(LevelTable t) => string.Join(", ", t.Rows.Select(r => $"{r.Name} {Num.Level(r.Elev)}{(t.Height(r) is { } h ? $" h={Cm(h)}" : "")}{(r.Tower.Length > 0 ? $" [{r.Tower}]" : "")}"));

    /// <summary>"KULLA A (5 kate, +3.00 deri +15.00), KULLA C (tip i KULLA A, …)".</summary>
    public static string Towers(PlanSession s) => s.Live.Towers is not { Count: > 0 } l ? "projekti është një objekt i vetëm" : string.Join(", ", l.Select(t =>
        $"{t.Name} ({(t.Like.Length > 0 ? $"tip i {t.Like}, " : s.TowerOp(t.Name) is { Tower: { } w } ? $"variant i {w.From}, " : "")}{PlanTowers.Range(s.Live, t.Name)}, qendra {At(Geo.BoundsOf(t.Zone).Center)})"));

    /// <summary>Hapat e kullave: gjetja, kopja (tip ose variant), zhvendosja, emri, lidhja, fshirja. Null = u zbatua; ndryshe arsyeja.</summary>
    static string? Towers(PlanEditor ed, string what, JsonObject a, Func<string, double> n)
    {
        var s = ed.S; var l = s.Live.Towers ?? new(); string list = l.Count > 0 ? "kullat: " + string.Join(", ", l.Select(t => t.Name)) : "projekti nuk ka ende kulla: nise me towers";
        string? Name(string key) => (McpProtocol.Str(a, key) ?? "").Trim() is { Length: > 0 } q ? (l.FirstOrDefault(t => t.Name.Equals(q, StringComparison.OrdinalIgnoreCase)) ?? l.FirstOrDefault(t => t.Name.Contains(q, StringComparison.OrdinalIgnoreCase)))?.Name : null;
        string? Go(Func<PlanResult> f, string text) => ed.Towers(f, text) is { Ok: false } r ? r.Error : null;
        bool Tip() => !(McpProtocol.Str(a, "type") ?? "tip").Trim().StartsWith("var", StringComparison.OrdinalIgnoreCase);
        if (what == "towers")
        {
            if (l.Count > 0) return "projekti është ndarë tashmë; " + list;
            Level? g = McpProtocol.Str(a, "ground") is { Length: > 0 } gs ? LevelOf(s.Live, gs) : null; if (g is null && a["ground"] is not null) return NoLevel(s.Live, McpProtocol.Str(a, "ground"));
            var z = PlanTowers.Propose(s.Live, g); if (z.Count == 0) return "mbi këtë kat nuk ka strukturë";
            return Go(() => s.Do(PlanTowers.Split(s.Live, z, g)), $"U gjetën {z.Count} kulla: {string.Join(", ", z.Select(t => t.Name))}");
        }
        if (Name(what == "tower_add" ? "from" : "name") is not { } t) return $"kulla '{McpProtocol.Str(a, what == "tower_add" ? "from" : "name")}' nuk u gjet; {list}";
        var v = new P2(n("dx"), n("dy")); double deg = McpProtocol.Num(a, "angle", 0);
        switch (what)
        {
            case "tower_add":
                string nm = McpProtocol.Str(a, "name")?.Trim() is { Length: > 0 } w ? w : PlanTowers.FreeName(s.Live);
                if (a["dx"] is null && a["dy"] is null) v = PlanTowers.Spot(s.Live, t);
                return Go(() => s.Do(PlanTowers.Copy(s, t, nm, v, deg, Tip())), $"+{nm} si {t} ({(Tip() ? "tip" : "variant")})");
            case "tower_move": return v.Len < 0.05 && deg == 0 ? "mungon dx, dy ose angle" : Go(() => s.MoveTower(t, v, deg), $"{t} u zhvendos");
            case "tower_rename": return McpProtocol.Str(a, "rename")?.Trim() is { Length: > 0 } to ? Go(() => s.RenameTower(t, to), $"{t} quhet {to}") : "mungon rename";
            case "tower_link": return Go(() => s.Link(t, Tip()), Tip() ? $"{t} ndjek origjinalin" : $"{t} ndryshohet më vete");
            default: return Go(() => s.DeleteTower(t), $"{t} u fshi");
        }
    }

    /// <summary>Hapat e kateve: numri, kat i ri, fshirja, lartësia, kuota dhe emri. Null = u ndryshua tabela; ndryshe arsyeja.</summary>
    static string? Levels(LevelTable t, string what, JsonObject a, Func<string, double> n)
    {
        LevelRow? Row(string key)
        {
            string s = (McpProtocol.Str(a, key) ?? "").Trim(); if (s.Length == 0) return null;
            return t.Rows.FirstOrDefault(r => r.Name.Equals(s, StringComparison.OrdinalIgnoreCase)) ?? t.Rows.FirstOrDefault(r => r.Name.Contains(s, StringComparison.OrdinalIgnoreCase));
        }
        if (t.Towers is { Count: > 0 } tws) t.Tower = McpProtocol.Str(a, "tower") is { Length: > 0 } tq ? tws.FirstOrDefault(x => x.Contains(tq.Trim(), StringComparison.OrdinalIgnoreCase)) ?? tws[0] : tws[0];
        double? h = n("h") > 0 ? n("h") : null; string? name = McpProtocol.Str(a, "name"); string list = "katet: " + string.Join(", ", t.Rows.Select(r => r.Name));
        switch (what)
        {
            case "levels":
                if (a["above"] is null && a["below"] is null) return "mungon above ose below (numri i kateve mbi dhe nën përdhesë)";
                string? word = t.Pattern();
                t.SetCount(McpProtocol.Int(a, "above", t.Above), McpProtocol.Int(a, "below", t.Below), h);
                if (McpProtocol.Bool(a, "names", word is not null)) t.AutoName(under: word ?? "KATI");
                return null;
            case "level_add":
            {
                bool under = a["below"] is not null; if ((under ? Row("below") : Row("above")) is not { } r) return $"mungon above ose below (emri i një kati); {list}";
                int c = Math.Clamp(McpProtocol.Int(a, "count", 1), 1, 100); bool empty = McpProtocol.Bool(a, "empty", false);
                for (int i = 0; i < c; i++) r = under ? t.AddBelow(r, h, c == 1 ? name : null, empty) : t.AddAbove(r, h, c == 1 ? name : null, empty);
                return null;
            }
            case "level_delete": return Row("name") is { } d ? t.Remove(d, McpProtocol.Bool(a, "close", true)) : $"kati '{name}' nuk u gjet; {list}";
            case "level_set":
            {
                if (Row("name") is not { } r) return $"kati '{name}' nuk u gjet; {list}";
                if (h is { } hh) { if (t.Next(r) is null) return $"{r.Name} është kati i fundit: nuk ka lartësi, ndryshoji kuotën (elev)"; t.SetHeight(r, hh); }
                if (a["elev"] is not null) t.SetElev(r, n("elev"));
                if (McpProtocol.Str(a, "rename") is { Length: > 0 } nn) r.Name = nn.Trim();
                return null;
            }
            default: t.AutoName(McpProtocol.Str(a, "word") ?? "KATI", McpProtocol.Str(a, "ground") ?? "PERDHE", McpProtocol.Str(a, "under") ?? "KATI", McpProtocol.Bool(a, "keep_roof", true)); return null;
        }
    }

    /// <summary>Ndryshimet e ruajtura, me numrin për undo.</summary>
    public static string Changes(PlanFile f) => f.Ops.Count == 0 ? "Plani nuk ka ndryshime: është siç erdhi nga Revit/MIDAS."
        : $"{f.Steps().Count} ndryshime:\n" + string.Join("\n", f.Steps().Select(o => $"  {o.Index + 1}. [{o.Level}] {o.Text}"));

    /// <summary>
    /// Zbaton hapat te sesioni me radhë; në të parin që nuk zbatohet ndalet dhe asnjë nuk mbetet. Teksti: çdo hap dhe pasojat e tij.
    /// </summary>
    public static (bool Ok, string Text) Run(PlanSession s, JsonArray steps, string? level, bool allStoreys = true)
    {
        if (LevelOf(s.Live, level) is not { } lv) return (false, NoLevel(s.Live, level));
        var ed = new PlanEditor(s, lv) { All = allStoreys };
        var sb = new StringBuilder(); int done = 0, extra = 0;      // extra: hapat me disa vija bëjnë më shumë se një ndryshim
        (bool, string) Stop(string why)
        {
            for (int k = 0; k < done + extra; k++) s.Undo();
            return (false, $"Hapi {done + 1}: {why}. {(done > 0 ? "Asnjë nga hapat nuk u zbatua." : "Asgjë nuk u zbatua.")}");
        }
        foreach (var node in steps)
        {
            if (node is not JsonObject a) return Stop("nuk është objekt JSON");
            double N(string k) => McpProtocol.Num(a, k, 0) * 10;
            string S(string k) => McpProtocol.Str(a, k) ?? "";
            List<P2> Pts() => (a["points"] as JsonArray)?.OfType<JsonArray>().Where(q => q.Count >= 2)
                .Select(q => new P2(McpProtocol.Num(new JsonObject { ["v"] = q[0]?.DeepClone() }, "v", 0) * 10, McpProtocol.Num(new JsonObject { ["v"] = q[1]?.DeepClone() }, "v", 0) * 10)).ToList() ?? new();
            // trau dhe muri: nga cila vijë (line), largësia nga ajo (offset), i përmbysur (upstand), a ndahet te mbështetjet (split)
            string? LineOf()
            {
                LineLoc? l = S("line").ToLowerInvariant() switch { "" or "mid" or "center" => LineLoc.Mid, "outer" => LineLoc.Outer, "inner" => LineLoc.Inner, _ => null };
                if (l is null) return $"vija '{a["line"]}' nuk njihet (mid, outer, inner)";
                ed.Loc = l.Value; ed.LocOff = N("offset"); ed.Upstand = McpProtocol.Bool(a, "upstand", false); ed.Split = McpProtocol.Bool(a, "split", true); return null;
            }
            bool Lines(PlanTool t)
            {
                var q = Pts(); if (q.Count < 2) q = new() { new P2(N("x"), N("y")), new P2(N("x2"), N("y2")) };
                // unaza e bazamentit ku një anë ka tashmë mur: vendosen anët e tjera
                int put = 0, had = 0; string last = "";
                for (int i = 1; i < q.Count; i++)
                {
                    if (ed.Add(t, new[] { q[i - 1], q[i] })) { put++; last = ed.Message; continue; }
                    if (t == PlanTool.Wall && q.Count > 2 && ed.Message.Contains(PlanEditor.HasWall)) { had++; continue; }
                    extra += put; return false;
                }
                if (put == 0) return false; if (had > 0) ed.Message = $"{last} · {had} {(had == 1 ? "anë kishte" : "anë kishin")} tashmë mur"; extra += put - 1; return true;
            }
            // përmasat e elementit që del nga një vijë; te trau dhe muri edhe vija e vendosjes
            string? Dims(LineTo t)
            {
                if (t is LineTo.Column or LineTo.Hole) return null;
                if (t == LineTo.Slab) { if (N("hw") > 0) ed.SlabH = N("hw"); ed.SlabDrop = N("drop"); return null; }
                if (t == LineTo.Beam) { if (N("bw") > 0) ed.BeamB = N("bw"); if (N("hw") > 0) ed.BeamH = N("hw"); } else { ed.Basement = t == LineTo.Basement; if (N("bw") > 0) ed.WallT = N("bw"); }
                return LineOf();
            }
            string what = (McpProtocol.Str(a, "do") ?? "").ToLowerInvariant();
            bool ok;
            if (what is "move" or "copy" or "mirror" or "array" or "stretch" or "rotate" or "size" or "slab" or "joists" or "delete" or "copy_to_levels" or "height" or "split" or "group_walls" or "ungroup_walls")
            {
                var ids = (a["ids"] as JsonArray)?.Select(x => x?.ToString() ?? "").Where(x => x.Length > 0).ToList() ?? new();
                if (McpProtocol.Str(a, "id") is { } one) ids.Add(one);
                if (ids.Count == 0) return Stop("mungon ids (id-të nga list_elements kind=plan)");
                var miss = ids.Where(i => ed.Lv.Get(i) is null).ToList();
                if (miss.Count > 0) return Stop($"nuk janë në planin {lv.Name}: {string.Join(", ", miss)}");
                ed.Select(ids);
            }
            switch (what)
            {
                case "move": ed.Follow = McpProtocol.Bool(a, "follow", true); ok = ed.By(new P2(N("dx"), N("dy")), PlanTool.Move); break;
                case "copy": ok = ed.By(new P2(N("dx"), N("dy")), PlanTool.Copy); break;
                case "mirror":
                {
                    ed.MirrorKeep = McpProtocol.Bool(a, "keep", true); string ax = S("axis").Trim();
                    if (ax.Length > 0)
                    {
                        if (s.Live.Grids.FirstOrDefault(g => g.C is null && string.Equals(g.Name, ax, StringComparison.OrdinalIgnoreCase)) is not { } g0) return Stop($"aksi i drejtë '{ax}' nuk gjendet"); ok = ed.MirrorBy(g0);
                    }
                    else if (a["x"] is null || a["y"] is null) return Stop("mungon boshti: axis (emri i aksit) ose x, y (cm) dhe angle (gradë; 90 = vertikal)");
                    else ok = ed.MirrorAt(new P2(N("x"), N("y")), McpProtocol.Num(a, "angle", 90));
                    break;
                }
                case "array":
                {
                    bool ring = a["x"] is not null && a["y"] is not null; int m = McpProtocol.Int(a, "m", 1); ed.ArrayN = McpProtocol.Int(a, "n", 0); ed.ArrayTotal = false;
                    if (ed.ArrayN < 1 || ed.ArrayN * Math.Max(1, m) < 2) return Stop("mungon n: sa copë gjithsej, bashkë me origjinalin");
                    ed.ArrayForm = ring ? ArrayForm.Ring : m > 1 ? ArrayForm.Grid : ArrayForm.Row; ed.ArrayM = Math.Max(1, m); if (m > 1) ed.ArrayRow = N("row"); ed.ArrayDeg = McpProtocol.Num(a, "angle", 360);
                    if (!ring && ed.ArrayN > 1 && new P2(N("dx"), N("dy")).Len < 1) return Stop("mungon hapi dx, dy (cm)"); if (m > 1 && Math.Abs(ed.ArrayRow) < 1) return Stop("mungon row: hapi mes rreshtave (cm)");
                    ok = ring ? ed.ArrayBy(default, new P2(N("x"), N("y"))) : ed.ArrayBy(new P2(N("dx"), N("dy"))); break;
                }
                case "stretch": ok = ed.By(new P2(N("dx"), N("dy")), PlanTool.Stretch, McpProtocol.Int(a, "end", 1)); break;
                case "rotate": ok = ed.Turn(McpProtocol.Num(a, "angle", 0), a["x"] is null || a["y"] is null ? null : new P2(N("x"), N("y"))); break;
                case "size":
                    if (N("b") <= 0 && N("h") <= 0 && N("l") <= 0) return Stop("mungojnë përmasat b, h (cm)");
                    if (ed.PadSize is not null && (N("l") > 0 || N("h") > 0)) { ok = N("b") <= 0 && N("l") <= 0 || ed.SizePads(N("b"), N("l")); if (ok && N("h") > 0) ok = ed.Resize(N("h"), 0); break; }
                    ed.Grip = 4; ok = ed.Resize(N("b"), N("h")); break;
                case "slab":
                {
                    SlabKind? k = (McpProtocol.Str(a, "type") ?? "").ToLowerInvariant() switch
                    {
                        "" => ed.Selected.FirstOrDefault(e => e.Cat == Cat.Slab) is { } e0 ? PlanSheet.KindOf(e0.E) : SlabKind.Solid,
                        "solid" or "flat" or "monolite" => SlabKind.Solid, "joists" or "joist" or "traveta" => SlabKind.JoistOne, "cross" or "traveta të kryqëzuara" => SlabKind.JoistCross,
                        "waffle" => SlabKind.Waffle, "voided" => SlabKind.Voided, "hollow" => SlabKind.HollowCore, "predalle" => SlabKind.Predalle, "deck" => SlabKind.Deck, _ => null,
                    };
                    if (k is null) return Stop($"lloji i soletës '{a["type"]}' nuk njihet (solid, joists, cross, waffle, voided, hollow, predalle, deck)");
                    if (ed.Selected.All(e => e.Cat != Cat.Slab)) return Stop("elementet nuk janë soleta");
                    ok = ed.SetSlab(k.Value, N("h") > 0 ? N("h") : ed.Selected.First(e => e.Cat == Cat.Slab).E.B, null); break;
                }
                case "joists":
                {
                    ok = true; var any = false; ed.JoistWhole = a["x"] is null || a["y"] is null;
                    if (!ed.JoistWhole) ed.PanelAt(new P2(N("x"), N("y")));
                    if (a["angle"] is { } g)
                    {
                        any = true; string t = g.ToString().Trim();
                        double? deg = t.Length == 0 || t.StartsWith("auto", StringComparison.OrdinalIgnoreCase) ? null : McpProtocol.Num(a, "angle", double.NaN);
                        if (deg is { } dg && double.IsNaN(dg)) return Stop($"këndi '{t}' nuk lexohet (gradë ose auto)");
                        ok = ed.SetJoistAngle(deg);
                    }
                    if (ok && a["start"] is { } st0)
                    {
                        any = true;
                        if (st0 is JsonArray { Count: >= 2 } sa) ok = ed.SetJoistStart(new P2(McpProtocol.Num(new JsonObject { ["v"] = sa[0]?.DeepClone() }, "v", 0) * 10, McpProtocol.Num(new JsonObject { ["v"] = sa[1]?.DeepClone() }, "v", 0) * 10));
                        else ok = ed.SetJoistStart(null);
                    }
                    if (ok && McpProtocol.Bool(a, "all_floors", false)) { any = true; ok = ed.JoistsToAllFloors(); }
                    if (!any) return Stop("mungon angle (gradë ose auto), start ([x, y] ose center) ose all_floors");
                    break;
                }
                case "copy_to_levels":
                {
                    var all = ed.CopyTargets().Where(t => !t.Here).Select(t => t.L).ToList(); var to = new List<Level>();
                    var names = (a["to"] as JsonArray)?.Select(x => x?.ToString() ?? "").ToList() ?? (S("to").Length > 0 ? new() { S("to") } : new());
                    foreach (var n in names)
                        if (n is "all" or "*") to.AddRange(all);
                        else if (n is "above") to.AddRange(all.Where(l => l.Elev > lv.Elev)); else if (n is "below") to.AddRange(all.Where(l => l.Elev < lv.Elev));
                        else if (all.FirstOrDefault(l => string.Equals(l.Name, n.Trim(), StringComparison.OrdinalIgnoreCase)) is { } one1) to.Add(one1);
                        else return Stop($"kati '{n}' nuk është ndër ata ku mund të kopjohet: {string.Join(", ", all.Select(l => l.Name))}");
                    if (to.Count == 0) return Stop("mungon to (emrat e kateve, all, above ose below)");
                    ok = ed.CopyTo(to.Distinct().ToList(), McpProtocol.Bool(a, "replace", false)); break;
                }
                case "height":
                {
                    double? V(string k) => a[k] is null ? null : N(k);
                    if (V("base") is null && V("top") is null && V("h") is null) return Stop("mungon base, top (cm nga kati, + lart) ose h (cm)");
                    ok = ed.SetHeight(V("base"), V("top"), V("h")); break;
                }
                case "delete": { int v = s.Version; ed.Delete(); ok = s.Version != v; break; }
                case "split": ok = ed.SplitBeams(); break;
                case "group_walls": ok = ed.GroupWalls() && (S("name").Trim() is not { Length: > 0 } gn || ed.PickedWalls()?.Group is not { } made || made.Name == gn || ed.RenameGroup(made.Name, gn)); break;
                case "ungroup_walls": ok = ed.UngroupWalls(McpProtocol.Bool(a, "only", false)); break;
                case "add_column":
                    if (N("b") > 0) { ed.ColB = N("b"); ed.ColRound = N("h") <= 0; ed.ColH = N("h") > 0 ? N("h") : ed.ColB; }
                    ed.ColForm = S("shape").Trim().ToLowerInvariant() switch { "" => ed.ColRound ? ColForm.Round : ColForm.Rect, "rect" => ColForm.Rect, "round" or "circle" => ColForm.Round, "l" => ColForm.L, "t" => ColForm.T, "plus" or "+" or "cross" => ColForm.Plus,
                        "u" => ColForm.U, "oval" => ColForm.Oval, "hex" => ColForm.Hex, "oct" => ColForm.Oct, _ => (ColForm)(-1) };
                    if ((int)ed.ColForm < 0) return Stop($"forma '{a["shape"]}' nuk njihet (rect, round, l, t, plus, u, oval, hex, oct)");
                    if (N("t") > 0) ed.ColT = N("t"); ed.ColMirror = McpProtocol.Bool(a, "mirror", false);
                    if (ed.ColForm is not (ColForm.Rect or ColForm.Round) && ed.ColOutline is null) return Stop($"përmasat nuk japin formën {ColShapes.Name(ed.ColForm)}: krahu t = {Cm(ed.ColT)} cm duhet më i vogël se b dhe h");
                    ed.ColAngle = McpProtocol.Num(a, "angle", 0); ed.NewOff0 = N("base"); ed.NewOff1 = N("top");
                    switch (S("point").ToLowerInvariant())
                    {
                        case "" or "center" or "mid": ed.Grip = 4; break;
                        case "sw": ed.Grip = 0; break; case "se": ed.Grip = 2; break; case "ne": ed.Grip = 8; break; case "nw": ed.Grip = 6; break;
                        default: return Stop($"pika '{a["point"]}' nuk njihet (center, sw, se, ne, nw)");
                    }
                    if (S("at").Equals("axes", StringComparison.OrdinalIgnoreCase)) { ok = ed.ColumnsAtCrossings() > 0; break; }
                    ok = ed.Add(PlanTool.Column, new[] { new P2(N("x"), N("y")) }); break;
                case "add_beam":
                    if (N("b") > 0) ed.BeamB = N("b"); if (N("h") > 0) ed.BeamH = N("h");
                    if (LineOf() is { } bad) return Stop(bad);
                    if (S("at").Equals("axes", StringComparison.OrdinalIgnoreCase)) { ok = ed.BeamsOnAxes() > 0; break; }
                    ok = Lines(PlanTool.Beam); break;
                case "add_wall":
                    ed.Basement = McpProtocol.Bool(a, "basement", false);
                    if (N("b") > 0) ed.WallT = N("b");
                    if (LineOf() is { } wrong) return Stop(wrong);
                    ed.NewOff0 = N("base"); ed.NewOff1 = N("top");
                    ok = Lines(PlanTool.Wall); break;
                case "add_stair":
                {
                    // kuti (x, y, x2, y2) ose nisja e ngjitjes me drejtimin (x, y, angle)
                    if (ShapeAs(S("shape")) is not { } sh) return Stop($"shape '{a["shape"]}' nuk njihet (one, line, u, l, angle, three)");
                    if (a["x"] is null || a["y"] is null) return Stop("mungon x, y");
                    bool box = a["x2"] is not null; if (box && sh is not (StairShape.One or StairShape.Line or StairShape.U)) return Stop("kutia vlen për one, line dhe u; për të tjerat jep x, y dhe angle");
                    (ed.StairLand.Form, ed.StairLand.D, ed.StairLand.R, ed.StairLand.Skew) = (LandForm.Straight, 0, 0, 0); if (Land(a, N, ed.StairLand) is { } bad4) return Stop(bad4);
                    ed.StairW = N("width") > 0 ? N("width") : 1200; ed.StairG = N("tread") > 0 ? N("tread") : 300; ed.StairT = N("t"); ed.StairGap = a["gap"] is null ? 100 : N("gap");
                    ed.StairN = McpProtocol.Int(a, "risers", 0); ed.StairHole = McpProtocol.Bool(a, "opening", true); ed.StairRot = box ? McpProtocol.Num(a, "angle", 0) : 0; ed.StairTurn = Math.Abs(McpProtocol.Num(a, "turn", 60)); ed.StairRight = McpProtocol.Bool(a, "right", McpProtocol.Num(a, "turn", 1) < 0);
                    P2 p0 = new(N("x"), N("y")); double an = McpProtocol.Num(a, "angle", 0) * Math.PI / 180; ok = ed.AddStair(sh, p0, box ? new P2(N("x2"), N("y2")) : p0 + new P2(1000 * Math.Cos(an), 1000 * Math.Sin(an)), box);
                    break;
                }
                case "add_ramp":
                {
                    RampForm? f = S("shape").ToLowerInvariant() switch { "line" => RampForm.Line, "" or "corner" => RampForm.Corner, "turn" => RampForm.Turn, "spiral" => RampForm.Spiral, "poly" => RampForm.Poly, _ => null };
                    if (f is null) return Stop($"shape '{a["shape"]}' nuk njihet (line, corner, turn, spiral, poly)");
                    RampSides? sd = S("walls").ToLowerInvariant() switch { "" or "both" => RampSides.Both, "outer" => RampSides.Outer, "none" => RampSides.None, _ => null }; if (sd is null) return Stop($"walls '{a["walls"]}' nuk njihet (both, outer, none)");
                    RampLine? rl = S("line").ToLowerInvariant() switch { "" or "mid" or "center" => RampLine.Mid, "left" => RampLine.Left, "right" => RampLine.Right, _ => null }; if (rl is null) return Stop($"line '{a["line"]}' nuk njihet (mid, left, right)");
                    var pts = Pts(); int need = f is RampForm.Line or RampForm.Spiral ? 2 : 3; if (pts.Count < need) return Stop($"points: duhen të paktën {need} pika për shape '{(S("shape").Length > 0 ? S("shape") : "corner")}'");
                    var df = new RampSpec(); double Or(string k, double d) => N(k) > 0 ? N(k) : d;
                    ok = ed.AddRamp(f.Value, pts, new RampSpec(Or("width", df.W), Or("t", df.T), Or("radius", df.R), sd.Value, Or("wall", df.WallT), McpProtocol.Bool(a, "opening", true)), McpProtocol.Num(a, "sweep", 360), S("from"), S("to"), rl.Value);
                    break;
                }
                case "add_pool" or "set_pool":
                {
                    bool set = what == "set_pool"; PoolForm? f = S("shape").ToLowerInvariant() switch { "" or "rect" => PoolForm.Rect, "circle" => PoolForm.Circle, "poly" => PoolForm.Poly, _ => null };
                    if (f is null) return Stop($"shape '{a["shape"]}' nuk njihet (rect, circle, poly)");
                    PoolFace? fc = S("face").ToLowerInvariant() switch { "" or "water" => PoolFace.Water, "outer" => PoolFace.Outer, _ => null }; if (fc is null) return Stop($"face '{a["face"]}' nuk njihet (water, outer)");
                    PoolSpec Spec(PoolSpec c)
                    {
                        if (N("depth") > 0) c = c.To(N("depth")); if (N("wall") > 0) c = c with { WallT = N("wall") }; if (N("t") > 0) c = c with { T = N("t") }; if (a["out"] is not null) c = c with { Out = Math.Max(0, N("out")) };
                        if (a["drop"] is not null) c = c with { Drop = N("drop") }; return c with { Cut = McpProtocol.Bool(a, "opening", c.Cut) };
                    }
                    if (set)
                    {
                        if (ed.S.Live.Elements.FirstOrDefault(x => x.Id == S("id")) is not { } pe || !Rules.PoolDesign.IsPoolSlab(pe)) return Stop($"'{S("id")}' nuk është fundi i një pishine në {lv.Name}"); if (!ed.SelectPool(S("id"))) return Stop("pishina nuk ka muret e saj në këtë plan");
                        ok = ed.EditPool(Spec, N("lx") > 0 && N("ly") > 0 ? (N("lx"), N("ly")) : null, N("radius") > 0 ? N("radius") : null); break;
                    }
                    var pts = Pts(); if (pts.Count < (f == PoolForm.Poly ? 3 : 2)) return Stop(f == PoolForm.Poly ? "points: duhen të paktën 3 pika për shape 'poly'" : "points: duhen 2 pika (rect: dy cepat; circle: qendra dhe një pikë në rreth)");
                    ok = ed.AddPool(f.Value, pts, Spec(new PoolSpec()), fc.Value, McpProtocol.Num(a, "angle", 0), (a["bulge"] as JsonArray)?.Select(x => McpProtocol.Num(new JsonObject { ["v"] = x?.DeepClone() }, "v", 0)).ToList()); break;
                }
                case "add_pit" or "set_pit":
                {
                    PitSpec Pit(PitSpec c) => new(N("depth") > 0 ? N("depth") : c.Depth, N("t") > 0 ? N("t") : c.H, N("wall") > 0 ? N("wall") : c.Wall);
                    if (what == "add_pit")
                    {
                        var pts = Pts(); if (pts.Count is not (1 or 2)) return Stop("points: një pikë brenda kafazit të ashensorit, ose dy cepat e dritës së gropës"); ok = ed.AddPit(pts, Pit(new PitSpec()), McpProtocol.Num(a, "angle", 0)); break;
                    }
                    ed.Select(new[] { S("id") }); if (ed.PitSel is null) return Stop($"'{S("id")}' nuk është gropë ashensori në {lv.Name}"); ok = ed.EditPit(Pit, N("lx") > 0 && N("ly") > 0 ? (N("lx"), N("ly")) : null, McpProtocol.Bool(a, "refit", false)); break;
                }
                case "set_stair":
                {
                    if (!ed.SelectStair(S("id"))) return Stop($"'{S("id")}' nuk është shkallë në {lv.Name}"); if (ed.Stair is not { Spec: { } now }) return Stop("shkalla ka krahë të lakuar: ndryshohet te Revit-i");
                    int k = McpProtocol.Int(a, "flight", 1); if (a["turn"] is not null || a["landing"] is not null || a["depth"] is not null || a["radius"] is not null || a["skew"] is not null) if (a["shape"] is null && (k < 1 || k >= now.Legs.Count)) return Stop($"flight {k}: shkalla ka {now.Legs.Count - 1} kthesa");
                    StairShape? to2 = null; if (a["shape"] is not null && (to2 = ShapeAs(S("shape"))) is null) return Stop($"shape '{a["shape"]}' nuk njihet (one, line, u, l, angle, three)");
                    string? why = null; var by = (a["steps"] as JsonArray)?.Select(x => McpProtocol.Int(new JsonObject { ["v"] = x?.DeepClone() }, "v", 0)).ToList();
                    ok = ed.SetStair(c =>
                    {
                        if (to2 is { } z) c.Take(StairPlan.Reshape(c, z, Math.Abs(McpProtocol.Num(a, "turn", 60)), a["right"] is null ? null : McpProtocol.Bool(a, "right", false)));
                        if (a["angle"] is not null) { if (McpProtocol.Bool(a, "keep_landing", false)) StairPlan.SetFirst(c, McpProtocol.Num(a, "angle", 0)); else c.Angle = StairPlan.Norm(McpProtocol.Num(a, "angle", 0)); }
                        if (a["turn"] is not null && k < c.Legs.Count) { double v = McpProtocol.Num(a, "turn", 0); if (v > 0 && c.Legs[k].Turn < 0 && a["right"] is null) v = -v; if (a["right"] is not null) v = Math.Abs(v) * (McpProtocol.Bool(a, "right", false) ? -1 : 1); StairPlan.SetTurn(c, k, v); }
                        if (N("width") > 0) StairPlan.SetWidth(c, N("width")); if (N("tread") > 0) foreach (var l in c.Legs) l.G = N("tread"); if (N("t") > 0) c.T = c.TLand = N("t"); if (a["gap"] is not null && k < c.Legs.Count) c.Legs[k].Gap = N("gap");
                        if (by is { Count: > 0 }) { if (by.Count != c.Legs.Count || by.Any(x => x < 1)) why = $"steps: duhen {c.Legs.Count} numra"; else for (int i = 0; i < by.Count; i++) c.Legs[i].N = by[i]; } else if (McpProtocol.Int(a, "risers", 0) is > 1 and var n) StairPlan.SetRisers(c, n);
                        if (k < c.Legs.Count) { var l = c.Legs[k].Land ??= new(); if (N("depth") > 0) StairPlan.SetDepth(c, k, N("depth")); if (a["landing"] is not null || a["radius"] is not null || a["skew"] is not null) { var t = new StairLand { Form = l.Form, R = l.R, Skew = l.Skew }; why ??= Land(a, N, t); if (why is null) StairPlan.SetForm(c, k, t.Form, t.R, t.Skew); } }
                    }, "me numra");
                    if (why is not null) { if (ok) { s.Undo(); } return Stop(why); }
                    break;
                }
                case "add_line":
                {
                    // vija ndihmëse, ose drejt e në element (into): kolona me polilinjë, traret përgjatë një vije, muret me hark
                    if (ToOf(S("into")) is not { } into) return Stop($"into '{a["into"]}' nuk njihet (column, beam, wall, basement, slab, opening)");
                    var (l, bad1) = Drawn(a, N); if (l is null) return Stop(bad1); l.Level = lv.Id;
                    if (into == LineTo.None) { if (!ed.AddLine(l)) return Stop(ed.Message); done++; sb.AppendLine($"{done}. {ed.Message} [{l.Id}]"); continue; }
                    if (into is LineTo.Column or LineTo.Slab or LineTo.Hole && l.Form is LineForm.Poly or LineForm.Spline) l.Closed = l.P.Count > 2;
                    if (Dims(into) is { } bad2) return Stop(bad2); ok = ed.ConvertLines(new[] { l }, into, false, false); break;
                }
                case "add_text":
                {
                    // shkrim i lirë, ose shënim me shigjetë te një element (id) ose te pika (to)
                    var t = new PlanText { Text = S("text"), At = new P2(N("x"), N("y")), H = Math.Clamp(McpProtocol.Num(a, "size", PlanText.H0), 1, 10), Angle = McpProtocol.Num(a, "angle", 0), Frame = McpProtocol.Bool(a, "frame", false), All = McpProtocol.Bool(a, "all", false), Level = lv.Id };
                    if (a["to"] is JsonArray { Count: > 1 } to) t.Tip = new P2(McpProtocol.Num(new JsonObject { ["v"] = to[0]?.DeepClone() }, "v", 0) * 10, McpProtocol.Num(new JsonObject { ["v"] = to[1]?.DeepClone() }, "v", 0) * 10);
                    if (S("id") is { Length: > 0 } tid) { if (ed.Lv.Get(tid) is not { } te) return Stop($"elementi '{tid}' nuk është te ky plan"); t.Tip ??= PlanText.Middle(te.E); t.Tie(te.E); t.Dot = te.Plate; }
                    if (!ed.AddText(t.Hang(t.At, PlanEditor.TextScale))) return Stop(ed.Message); done++; sb.AppendLine($"{done}. {ed.Message} [{t.Id}]"); continue;
                }
                case "delete_text":
                {
                    string id = S("id"); if (s.Notes.TextOf($"{PlanNotes.Own}|{id}") is not { } t) return Stop($"shkrimi '{id}' nuk ekziston"); ed.SetText(t.Key, ""); done++; sb.AppendLine($"{done}. {ed.Message}"); continue;
                }
                case "add_dim":
                {
                    // kuota e përdoruesit: elementet (ids) dhe akset (axes) që maten, paralele me të parin
                    var els = (a["ids"] as JsonArray)?.Select(x => x?.ToString() ?? "").Where(x => x.Length > 0).ToList() ?? new(); if (McpProtocol.Str(a, "id") is { } one3) els.Insert(0, one3);
                    if (els.Where(i => ed.Lv.Get(i) is null).ToList() is { Count: > 0 } no3) return Stop($"nuk janë në planin {lv.Name}: {string.Join(", ", no3)}");
                    foreach (var name in (a["axes"] as JsonArray)?.Select(x => x?.ToString() ?? "").Where(x => x.Length > 0) ?? Array.Empty<string>()) { if (s.Live.Grids.FirstOrDefault(g => g.Name == name && (g.Tower.Length == 0 || lv.Tower.Length == 0 || g.Tower == lv.Tower)) is not { } g3) return Stop($"aksi '{name}' nuk ekziston"); els.Add(PlanDim.AxisPrefix + PlanNotes.AxisKey(g3)); }
                    if (els.Count == 0) return Stop("mungon ids ose axes"); if (S("points") is not ("" or "faces" or "centres" or "centers" or "total")) return Stop("points: faces, centres ose total");
                    var dm = new PlanDim { Level = lv.Id, Els = els, Across = McpProtocol.Bool(a, "across", false), Angle = McpProtocol.Num(a, "angle", 0), Points = S("points") switch { "centres" or "centers" => DimPoints.Centres, "total" => DimPoints.Total, _ => DimPoints.Faces }, Off = a["off"] is null ? 800 : N("off") };
                    if (N("size") is > 0 and var sz) dm.H = Math.Clamp(sz / 10, 1, 5); if (!ed.AddDim(dm)) return Stop(ed.Message); done++; sb.AppendLine($"{done}. {ed.Message} [{dm.Id}]"); continue;
                }
                case "delete_dim":
                {
                    string id = S("id"); if (s.Notes.DimOf($"{PlanNotes.Mine}|{id}") is not { } dm) return Stop($"kuota '{id}' nuk ekziston"); ed.EditDims(n => n.Edit(dm.Key, e => e.Off = true), $"− kuotë {id}"); done++; sb.AppendLine($"{done}. {ed.Message}"); continue;
                }
                case "sheet":
                {
                    // fleta K-SP: shkalla, formati, pjesa që duket (crop në cm), çfarë del; own = vetëm ky kat
                    if (ed.Floor is not { } sf) return Stop($"{lv.Name} nuk ka plan strukturash"); if (S("format") is { Length: > 0 } fm && fm != "auto" && !PlanPage.Formats_.Any(x => x.Key.Equals(fm, StringComparison.OrdinalIgnoreCase))) return Stop("format: auto, A3, A2, A1 ose A0");
                    Box? cut = null; if (a["crop"] is JsonArray { Count: 4 } cr) { var v = cr.Select(x => McpProtocol.Num(new JsonObject { ["v"] = x?.DeepClone() }, "v", 0) * 10).ToList(); cut = new Box(Math.Min(v[0], v[2]), Math.Min(v[1], v[3]), Math.Max(v[0], v[2]), Math.Max(v[1], v[3])); if (cut.Value.W < 1000 || cut.Value.H < 1000) return Stop("crop: së paku 100 × 100 cm"); }
                    int scale = McpProtocol.Int(a, "scale", -1); if (scale > 0 && scale is < 20 or > 500) return Stop("scale: 20 … 500 (0 = automatike)");
                    s.EditNotes(n =>
                    {
                        if (a["own"] is not null) n.SplitPage(sf, McpProtocol.Bool(a, "own", false)); if (McpProtocol.Bool(a, "auto", false)) n.AutoPage(sf);
                        n.EditPage(sf, g =>
                        {
                            if (scale >= 0) g.Scale = scale; if (S("format").Length > 0) g.Format = S("format") == "auto" ? null : S("format").ToUpperInvariant(); if (cut is not null) g.Window = cut; else if (a.ContainsKey("crop")) g.Window = null;
                            if (a["one"] is not null) g.One = McpProtocol.Bool(a, "one", false); if (a["legend"] is not null) g.NoLegend = !McpProtocol.Bool(a, "legend", true); if (a["key"] is not null) g.NoKey = !McpProtocol.Bool(a, "key", true); if (a["frame"] is not null) g.NoFrame = !McpProtocol.Bool(a, "frame", true);
                        });
                    });
                    done++; sb.AppendLine($"{done}. {(s.Notes.OwnPage(sf) ? $"Fleta e {sf.Label}" : "Fletët K-SP")}: {s.Notes.PageOf(sf).Text()}"); continue;
                }
                case "dig" or "delete_dig":
                {
                    var txt = new StringBuilder(); if (DigStep(ed, what, a, Pts(), txt) is { } bad4) return Stop(bad4);
                    done++; sb.AppendLine($"{done}. {ed.Message}"); sb.Append(txt); continue;
                }
                case "load" or "delete_load" or "copy_loads":
                    if (LoadStep(ed, what, a, Pts()) is { } bad6) return Stop(bad6);
                    done++; sb.AppendLine($"{done}. {ed.Message}"); continue;
                case "section" or "delete_section":
                {
                    var txt = new StringBuilder(); if (CutStep(ed, what, a, Pts(), txt) is { } bad5) return Stop(bad5);
                    done++; sb.AppendLine($"{done}. {ed.Message}"); sb.Append(txt); continue;
                }
                case "convert_line" or "delete_line":
                {
                    var ids = (a["ids"] as JsonArray)?.Select(x => x?.ToString() ?? "").Where(x => x.Length > 0).ToList() ?? new(); if (McpProtocol.Str(a, "id") is { } one2) ids.Add(one2);
                    var miss = ids.Where(i => !ed.Lines.Any(l => l.Id == i)).ToList(); if (ids.Count == 0 || miss.Count > 0) return Stop(ids.Count == 0 ? "mungon id i vijës (nga list_elements kind=plan)" : $"nuk janë vija të planit {lv.Name}: {string.Join(", ", miss)}");
                    ed.SelectLines(ids);
                    if (what == "delete_line") { ed.Delete(); done++; sb.AppendLine($"{done}. {ed.Message}"); continue; }
                    var to = ToOf(S("to")) ?? LineTo.None; if (to == LineTo.None) return Stop("mungon to (column, beam, wall, basement, slab, opening)");
                    if (Dims(to) is { } bad3) return Stop(bad3); ok = ed.ConvertSelected(to, McpProtocol.Bool(a, "keep", false)); break;
                }
                case "add_opening" or "edit_opening" or "delete_opening":
                {
                    // hapja e murit: muri me id, vendi me pikë (x, y) ose largësia nga skaji 1 (from); ndryshimi dhe fshirja: pika brenda saj
                    var o = new OpeningSpec(); P2 at = new(N("x"), N("y")); bool sp = a["w"] is not null || a["h"] is not null || a["sill"] is not null || a["kind"] is not null;
                    if (what != "add_opening")
                    {
                        if (!ed.SelectOpening(at)) return Stop($"te pika {At(at)} nuk ka hapje muri në {lv.Name}");
                        if (what == "delete_opening") { ok = ed.DeleteOpening(); break; }
                        o = ed.OpeningOf()!.Spec;
                    }
                    double hh = N("h") > 0 ? N("h") : o.Height; if (N("w") > 0) o.Width = N("w"); if (a["sill"] is not null) o.Sill = N("sill"); else if (what == "add_opening" && S("kind").StartsWith("win", StringComparison.OrdinalIgnoreCase)) o.Sill = 900;
                    o.Head = o.Sill + hh; if (S("kind").Length > 0 || what == "add_opening") o.Kind = S("kind").ToLowerInvariant() switch { "window" or "dritare" => "dritare", "door" or "derë" => "derë", _ => o.Sill > 1 ? "dritare" : "derë" };
                    if (what == "edit_opening") { ok = ed.SetOpening(sp ? o : null, at + new P2(N("dx"), N("dy"))); break; }
                    if (ed.Lv.Get(S("id")) is not { Cat: Cat.Wall } w) return Stop($"'{S("id")}' nuk është mur në {lv.Name}");
                    if (a["from"] is not null) at = PlanOpenings.At(w.E, N("from") + o.Width / 2); else if (a["x"] is null || a["y"] is null) return Stop("mungon vendi: x, y ose from (cm nga skaji i parë i murit)");
                    ok = ed.AddOpening(w.Id, at, o); break;
                }
                case "measure":
                {
                    var q = Pts(); bool area = McpProtocol.Bool(a, "area", false); if (q.Count < (area ? 3 : 2)) return Stop("mungojnë points");
                    done++; extra--; sb.AppendLine($"{done}. Matja: {ed.Measure(q, area)}"); continue;
                }
                case "opening": ok = ed.Add(PlanTool.Hole, new[] { new P2(N("x"), N("y")), new P2(N("x2"), N("y2")) }); break;
                case "fill_slab":
                {
                    if (N("h") > 0) ed.SlabH = N("h"); double drop1 = ed.SlabDrop; ed.SlabDrop = N("drop");
                    try
                    {
                        if (McpProtocol.Bool(a, "whole", false)) { ok = ed.FillBay(default, true); break; }
                        var at = Pts(); if (at.Count == 0) { if (a["x"] is null || a["y"] is null) return Stop("mungon x, y (një pikë brenda fushës), points ose whole"); at.Add(new P2(N("x"), N("y"))); }
                        ok = true; foreach (var q in at) if (!ed.FillBay(q)) { ok = false; break; }
                        break;
                    }
                    finally { ed.SlabDrop = drop1; }
                }
                case "add_slab":
                {
                    if (N("h") > 0) ed.SlabH = N("h"); double drop0 = ed.SlabDrop; ed.SlabDrop = N("drop");
                    try
                    {
                        // pika [x, y, R]: brinja prej saj te pika tjetër është hark me rreze R (cm; + jashtë, − brenda)
                        var c = new Contour(); foreach (var q in Pts()) c.N.Add(new Contour.Node { P = q });
                        if (S("shape") == "circle") { double cr = N("radius"); if (cr < 100) return Stop("mungon radius (cm)"); var o = new P2(N("x"), N("y")); c.N.Clear(); foreach (int k in new[] { -1, 1 }) c.N.Add(new Contour.Node { P = o + new P2(k * cr, 0), Bulge = 1 }); }
                        else if (c.Count == 0 && a["x2"] is not null) { var b = Geo.BoundsOf(new[] { new P2(N("x"), N("y")), new P2(N("x2"), N("y2")) }); foreach (var q in new[] { b.Min, new P2(b.MaxX, b.MinY), b.Max, new P2(b.MinX, b.MaxY) }) c.N.Add(new Contour.Node { P = q }); }
                        else if (c.Count > 2)
                        {
                            double side = Geo.Area(c.N.Select(q => q.P).ToList()) > 0 ? 1 : -1; int i = 0;
                            foreach (var q in ((JsonArray)a["points"]!).OfType<JsonArray>().Where(q => q.Count >= 2))
                            {
                                double ar = q.Count > 2 ? McpProtocol.Num(new JsonObject { ["v"] = q[2]?.DeepClone() }, "v", 0) * 10 : 0;
                                if (ar != 0 && (c.N[i].Bulge = Contour.BulgeOf(c.Chord(i), ar * side)) == 0) return Stop($"rrezja {Num.F(Math.Abs(ar) / 10, "0.#")} cm është më e vogël se gjysma e brinjës {i + 1}");
                                i++;
                            }
                        }
                        if (N("corner_radius") > 0) c.FilletAll(N("corner_radius"));
                        ok = ed.Add(PlanTool.Slab, c.Points()); break;
                    }
                    finally { ed.SlabDrop = drop0; }
                }
                case "add_cantilever":
                    if (N("h") > 0) ed.SlabH = N("h");
                    ok = ed.AddCantilever(new P2(N("x"), N("y")), N("out") > 0 ? N("out") : 1500, McpProtocol.Bool(a, "whole", true), N("drop")); break;
                case "contour":
                {
                    string? t = S("op") switch { "arc" => ContourOps.Arc, "line" => ContourOps.Line, "corner" => ContourOps.Corner, "insert" => ContourOps.Insert, "remove" => ContourOps.Remove, _ => null };
                    if (t is null) return Stop($"op '{S("op")}' nuk njihet (arc, line, corner, insert, remove)");
                    if (ed.Lv.Get(S("id")) is not { Plate: true } sl) return Stop("mungon id i një solete të këtij plani");
                    if (t is ContourOps.Arc or ContourOps.Corner && N("radius") == 0) return Stop("mungon radius (cm)");
                    ok = ed.Reshape(sl, t, new P2(N("x"), N("y")), new P2(N("dx"), N("dy")), N("radius"), McpProtocol.Bool(a, "major", false)); break;
                }
                case "levels" or "level_add" or "level_delete" or "level_set" or "level_names":
                {
                    var t = s.Levels(); if (Levels(t, what, a, N) is { } why) return Stop(why);
                    if (t.Error is { } err) return Stop(err);
                    ok = ed.SetLevels(t); if (ok) lv = ed.Level;
                    break;
                }
                case "towers" or "tower_add" or "tower_move" or "tower_rename" or "tower_link" or "tower_delete":
                    if (Towers(ed, what, a, N) is { } no) return Stop(no);
                    ok = true; lv = ed.Level; break;
                default: return Stop($"'{what}' nuk njihet (move, copy, mirror, array, copy_to_levels, group_walls, ungroup_walls, stretch, rotate, size, height, slab, joists, delete, add_column, add_beam, add_wall, add_slab, fill_slab, add_line, convert_line, delete_line, add_text, delete_text, add_dim, delete_dim, sheet, dig, delete_dig, section, delete_section, opening, add_opening, edit_opening, delete_opening, add_stair, set_stair, add_ramp, add_pit, set_pit, add_pool, set_pool, measure, levels, level_add, level_delete, level_set, level_names, towers, tower_add, tower_move, tower_rename, tower_link, tower_delete)");
            }
            if (!ok) return Stop(ed.Message.Length > 0 ? ed.Message : "nuk u zbatua");
            done++;
            sb.AppendLine($"{done}. {ed.Message}");
            if (ed.Last is { } r)
                foreach (var e in r.Effects.OrderByDescending(e => e.Impact).Take(40))
                    sb.AppendLine($"     {(e.Impact == Impact.Bad ? "✗" : e.Impact == Impact.Warn ? "!" : "·")} {e.Name} {e.What} {e.Value}".TrimEnd());
        }
        return (true, sb.ToString().TrimEnd());
    }

    /// <summary>Çfarë ndryshon te kontrolli: elementet që kalonin dhe nuk kalojnë më, dhe e kundërta.</summary>
    public static string Compare(IReadOnlyList<ElementCheck> before, IReadOnlyList<ElementCheck> after)
    {
        static Dictionary<string, ElementCheck> Map(IReadOnlyList<ElementCheck> l) => l.GroupBy(c => $"{c.Cat}|{(c.Ids.Count > 0 ? c.Ids[0] : c.Mark)}|{c.Level}|{c.Where}").ToDictionary(g => g.Key, g => g.First());
        var a = Map(before); var b = Map(after);
        var bad = b.Where(x => x.Value.Status != Status.Ok && (!a.TryGetValue(x.Key, out var o) || o.Status == Status.Ok)).Select(x => x.Value).ToList();
        var good = b.Where(x => x.Value.Status == Status.Ok && a.TryGetValue(x.Key, out var o) && o.Status != Status.Ok).Select(x => x.Value).ToList();
        var sb = new StringBuilder($"Kontrolli pas ndryshimit: {after.Count(c => c.Status == Status.Ok)} kalojnë, {after.Count(c => c.Status == Status.Fail)} nuk kalojnë, {after.Count(c => c.Status == Status.NoRebar)} pa armim " +
                                   $"(para: {before.Count(c => c.Status == Status.Ok)}, {before.Count(c => c.Status == Status.Fail)}, {before.Count(c => c.Status == Status.NoRebar)}).");
        void L(string head, List<ElementCheck> l)
        {
            if (l.Count == 0) return;
            sb.Append($"\n{head} ({l.Count}):");
            foreach (var c in l.Take(25)) sb.Append($"\n  {c.CatName} {c.Mark} {c.Where} {c.Level} {c.Section}{(c.Status == Status.Ok ? "" : ": " + string.Join("; ", c.Lines.Where(x => !x.Ok).Take(2).Select(x => x.Full)))}");
            if (l.Count > 25) sb.Append("\n  …");
        }
        L("Nuk kalojnë më", bad); L("Kalojnë tani", good);
        return sb.ToString();
    }
}
