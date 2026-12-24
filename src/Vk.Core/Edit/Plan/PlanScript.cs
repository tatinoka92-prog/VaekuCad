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
public static class PlanScript
{
    static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");
    static string At(P2 q) => $"({Cm(q.X)}; {Cm(q.Y)})";

    /// <summary>Kati me këtë emër; bosh = i pari mbi themelin. Null = nuk ka kat me këtë emër.</summary>
    public static Level? LevelOf(VkProject p, string? name)
    {
        var l = p.Levels.OrderBy(x => x.Elev).ToList();
        if (string.IsNullOrWhiteSpace(name)) return l.Count > 1 ? l[1] : l.FirstOrDefault();
        name = name.Trim();
        return l.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? l.FirstOrDefault(x => x.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
    }

    static string NoLevel(VkProject p, string? name) => $"Kati '{name}' nuk u gjet. Katet: {string.Join(", ", p.Levels.OrderBy(l => l.Elev).Select(l => l.Name))}.";

    /// <summary>Elementet e planit të një kati: id, emri si në plan, përmasat dhe vendi.</summary>
    public static (bool Ok, string Text) List(PlanSession s, string? level)
    {
        if (LevelOf(s.Live, level) is not { } lv) return (false, NoLevel(s.Live, level));
        var pl = PlanLevel.Of(s.Live, lv); var sb = new StringBuilder();
        sb.AppendLine($"{lv.Name} ({Num.F(lv.Elev / 1000, "0.00")} m), {pl.Els.Count} elemente. Koordinatat në cm; id | emri | përmasat | vendi.");
        sb.AppendLine("Katet: " + string.Join(", ", s.Live.Levels.OrderBy(l => l.Elev).Select(l => l.Name)));
        foreach (var g in pl.Els.GroupBy(e => e.Cat).OrderBy(g => g.Key))
            foreach (var e in g.OrderBy(e => s.Name(e.E), NaturalComparer.Instance))
            {
                string size = e.Cat switch { Cat.Column or Cat.Beam => e.E.H > 0 ? $"{Cm(e.E.B)}x{Cm(e.E.H)}" : $"Ø{Cm(e.E.B)}", _ => $"t={Cm(e.E.B)}" };
                var b = Geo.BoundsOf(e.Poly);
                string place = e.Line ? $"{At(e.A)} → {At(e.B)}" : e.Cat == Cat.Column ? At(e.A) : $"{At(b.Min)} … {At(b.Max)}";
                sb.AppendLine($"  {e.Id} | {s.Name(e.E)} | {size} | {place}{(e.Below ? " | mbaron këtu" : "")}");
            }
        return (true, sb.ToString().TrimEnd());
    }

    /// <summary>Ndryshimet e ruajtura, me numrin për undo.</summary>
    public static string Changes(PlanFile f) => f.Ops.Count == 0 ? "Plani nuk ka ndryshime: është siç erdhi nga Revit/MIDAS."
        : $"{f.Ops.Count} ndryshime:\n" + string.Join("\n", f.Ops.Select((o, i) => $"  {i + 1}. [{o.Level}] {o.Text}"));

    /// <summary>
    /// Zbaton hapat te sesioni me radhë; në të parin që nuk zbatohet ndalet dhe asnjë nuk mbetet. Teksti: çdo hap dhe pasojat e tij.
    /// </summary>
    public static (bool Ok, string Text) Run(PlanSession s, JsonArray steps, string? level, bool allStoreys = true)
    {
        if (LevelOf(s.Live, level) is not { } lv) return (false, NoLevel(s.Live, level));
        var ed = new PlanEditor(s, lv) { All = allStoreys };
        var sb = new StringBuilder(); int done = 0;
        (bool, string) Stop(string why)
        {
            for (int k = 0; k < done; k++) s.Undo();
            return (false, $"Hapi {done + 1}: {why}. {(done > 0 ? "Asnjë nga hapat nuk u zbatua." : "Asgjë nuk u zbatua.")}");
        }
        foreach (var node in steps)
        {
            if (node is not JsonObject a) return Stop("nuk është objekt JSON");
            double N(string k) => McpProtocol.Num(a, k, 0) * 10;
            string what = (McpProtocol.Str(a, "do") ?? "").ToLowerInvariant();
            bool ok;
            if (what is "move" or "copy" or "stretch" or "rotate" or "size" or "slab" or "joists" or "delete")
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
                case "stretch": ok = ed.By(new P2(N("dx"), N("dy")), PlanTool.Stretch, McpProtocol.Int(a, "end", 1)); break;
                case "rotate": ok = ed.Turn(McpProtocol.Num(a, "angle", 0), a["x"] is null || a["y"] is null ? null : new P2(N("x"), N("y"))); break;
                case "size":
                    if (N("b") <= 0 && N("h") <= 0) return Stop("mungojnë përmasat b, h (cm)");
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
                case "delete": { int v = s.Version; ed.Delete(); ok = s.Version != v; break; }
                case "add_column":
                    if (N("b") > 0) { ed.ColB = N("b"); ed.ColRound = N("h") <= 0; ed.ColH = N("h") > 0 ? N("h") : ed.ColB; }
                    ed.ColAngle = McpProtocol.Num(a, "angle", 0); ed.Grip = 4;
                    ok = ed.Add(PlanTool.Column, new[] { new P2(N("x"), N("y")) }); break;
                case "add_beam":
                    if (N("b") > 0) ed.BeamB = N("b"); if (N("h") > 0) ed.BeamH = N("h");
                    ok = ed.Add(PlanTool.Beam, new[] { new P2(N("x"), N("y")), new P2(N("x2"), N("y2")) }); break;
                case "add_wall":
                    if (N("b") > 0) ed.WallT = N("b");
                    ok = ed.Add(PlanTool.Wall, new[] { new P2(N("x"), N("y")), new P2(N("x2"), N("y2")) }); break;
                case "opening": ok = ed.Add(PlanTool.Hole, new[] { new P2(N("x"), N("y")), new P2(N("x2"), N("y2")) }); break;
                case "add_slab":
                {
                    var pts = (a["points"] as JsonArray)?.OfType<JsonArray>().Where(q => q.Count >= 2)
                        .Select(q => new P2(McpProtocol.Num(new JsonObject { ["v"] = q[0]?.DeepClone() }, "v", 0) * 10, McpProtocol.Num(new JsonObject { ["v"] = q[1]?.DeepClone() }, "v", 0) * 10)).ToList() ?? new();
                    if (N("h") > 0) ed.SlabH = N("h");
                    ok = ed.Add(PlanTool.Slab, pts); break;
                }
                default: return Stop($"'{what}' nuk njihet (move, copy, stretch, rotate, size, slab, joists, delete, add_column, add_beam, add_wall, add_slab, opening)");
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
