using System.Text;
using System.Text.Json.Nodes;
using Vk.Core.Mcp;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Gropa nga Claude: <c>dig</c> (e re ose ndryshim), <c>delete_dig</c>, dhe gropat te lista e planit. Përmasat në cm si kudo.</summary>
public static partial class PlanScript
{
    static DigKind? DigKindOf(string s) { s = s.Trim().Replace("_", "").Replace("-", ""); return Enum.TryParse<DigKind>(s, true, out var k) && Enum.IsDefined(k) ? k : null; }

    /// <summary>Kryen hapin; null = në rregull, përndryshe arsyeja.</summary>
    static string? DigStep(PlanEditor ed, string what, JsonObject a, List<P2> pts, StringBuilder sb)
    {
        string S(JsonObject o, string k) => McpProtocol.Str(o, k) ?? ""; double N(JsonObject o, string k) => McpProtocol.Num(o, k, 0) * 10; string id = S(a, "id");
        if (id.Length > 0 && ed.S.Notes.Digs.All(d => d.Id != id)) return $"gropa '{id}' nuk ekziston ({string.Join(", ", ed.S.Notes.Digs.Select(d => d.Id))})";
        if (id.Length > 0 && ed.Digs.All(d => d.Id != id)) return "gropa duket te nëntokat dhe kati i tokës: jep level të tillë";
        if (what == "delete_dig") { if (id.Length == 0) return "mungon id e gropës"; ed.SelectDig(id); return ed.DeleteDig() ? null : ed.Message; }
        // të gjitha lexohen para se të ndryshojë diçka
        var layers = new List<DigLayer>(); foreach (var n in (a["soil"] as JsonArray)?.OfType<JsonObject>() ?? Array.Empty<JsonObject>())
        {
            string name = S(n, "name"); if (DigSoil.All.All(x => x.Name != name)) return $"dheu '{name}' nuk njihet ({string.Join(", ", DigSoil.All.Select(x => x.Name))})";
            double? V(string k) => n[k] is null ? null : McpProtocol.Num(n, k, 0); layers.Add(new DigLayer { Soil = name, T = N(n, "t") > 0 ? N(n, "t") : 3000, Gamma = V("gamma"), Phi = V("phi"), C = V("c"), E = V("e") is { } e ? e * 1000 : null });
        }
        var sides = new List<(int Side, JsonObject O, DigKind? Kind, DigHold? Hold, bool Free)>(); foreach (var n in (a["sides"] as JsonArray)?.OfType<JsonObject>() ?? Array.Empty<JsonObject>())
        {
            string k = S(n, "kind"), h = S(n, "hold").ToLowerInvariant(); var kind = k is "" or "auto" ? null : DigKindOf(k); if (k is not ("" or "auto") && kind is null) return $"mbrojtja '{k}' nuk njihet ({string.Join(", ", Enum.GetNames<DigKind>()).ToLowerInvariant()})";
            DigHold? hold = null; if (h is not ("" or "auto")) { if (!Enum.TryParse<DigHold>(h, true, out var hh)) return $"hold '{h}' nuk njihet (auto, none, anchors, struts, slabs)"; hold = hh; }
            sides.Add((McpProtocol.Int(n, "side", 0) - 1, n, kind, hold, k == "auto"));
        }
        void Pit(Dig d)
        {
            if (a["ground"] is not null) { double g = N(a, "ground"); d.Bottom += g - d.Ground; d.Ground = g; } if (N(a, "depth") > 0) d.Bottom = d.Ground - N(a, "depth");
            if (a["water"] is JsonValue w) d.Water = w.TryGetValue<bool>(out var off) && !off ? null : d.Ground - N(a, "water"); if (layers.Count > 0) d.Soil = layers.Select(l => l.Copy()).ToList();
        }
        string? why = null; void Sides(Dig d)
        {
            foreach (var x in sides)
            {
                if (x.Side >= d.P.Count) { why = $"gropa ka {d.P.Count} anë, jo {x.Side + 1}"; return; }
                foreach (int i in x.Side >= 0 ? new[] { x.Side } : Enumerable.Range(0, d.P.Count))
                {
                    var s = d.Sides[i]; var o = x.O; if (o["near"] is JsonValue nv) s.Near = nv.TryGetValue<bool>(out var no) && !no ? -1 : N(o, "near"); if (o["floors"] is not null) s.NearFloors = McpProtocol.Int(o, "floors", 3); if (o["near_depth"] is not null) s.NearDepth = N(o, "near_depth"); if (o["load"] is not null) s.Load = McpProtocol.Num(o, "load", 10);
                    if (x.Kind is { } k) { s.Kind = k; s.Held = null; s.Profile = null; s.Plain = 0; s.Auto = true; } if (S(o, "hold").Length > 0) { s.Held = x.Hold; s.Auto = true; } if (x.Free) { s.Kind = DigDesign.Suggest(d, i)[0].Kind; s.Held = null; s.Auto = true; }
                    if (S(o, "profile").Length > 0) s.Profile = S(o, "profile"); if (o["plain"] is not null) s.Plain = McpProtocol.Int(o, "plain", 1);
                    bool own = false; void Own(string key, Action<double> set) { if (N(o, key) > 0) { set(N(o, key)); own = true; } }
                    Own("d", v => s.D = v); Own("step", v => s.Step = v); Own("len", v => s.Len = v); Own("along", v => s.Along = v); if (McpProtocol.Int(o, "rows", 0) is > 0 and var rows) { s.Rows = rows; if (s.Hold == DigHold.None) s.Hold = s.Held ?? DigHold.Anchors; own = true; } if (McpProtocol.Num(o, "ratio", 0) is > 0 and var ra) { s.Ratio = ra; own = true; } if (S(o, "bars").Length > 0) { s.Bars = S(o, "bars"); own = true; }
                    if (own) { s.Auto = false; if (x.Hold is { } fix) s.Hold = fix; }
                }
            }
        }
        if (id.Length == 0)
        {
            ed.DigSpace = N(a, "space"); ed.DigByBase = McpProtocol.Bool(a, "by_base", false); ed.DigNew = null; if (pts.Count is 1 or 2) return "points: të paktën tre kulme (pa points: rreth radierit)";
            if (!ed.AddDig(pts.Count > 0 ? pts : null, d => { Pit(d); d.Tidy(); for (int i = 0; i < d.P.Count; i++) d.Sides[i].Kind = DigDesign.Suggest(d, i)[0].Kind; Sides(d); })) return ed.Message;
        }
        else
        {
            ed.SelectDig(id); string t = "ndryshoi";
            if (!ed.EditDig(d => { if (pts.Count > 2) { d.Reshape(pts); d.FromRaft = false; } Pit(d); if (N(a, "space") > 0 && d.FromRaft && Dig.AroundRaft(ed.S.Live, ed.S.Rules, N(a, "space")) is { } n) { d.Space = N(a, "space"); d.Reshape(n.P); } Sides(d); }, t)) return ed.Message;
        }
        if (why is not null) { ed.S.Undo(); return why; }
        DigText(ed.S, ed.OneDig!, sb); return null;
    }

    static void DigText(PlanSession s, Dig d, StringBuilder sb)
    {
        var r = DigDesign.Of(s.Live, d, s.Rules.For(s.Live.Info));
        sb.AppendLine($"  {d.Id} | {d.Name} | {Num.F(d.Area / 1e6, "0")} m², {Num.F(d.H / 1000, "0.00")} m e thellë, fundi {Num.Level(d.Bottom)}{(d.Water is { } w ? $", uji {Num.Level(w)}" : "")} | {(r.Ok ? "kalon" : "NUK KALON")} | {string.Join(" / ", d.Soil.Select(l => l.Soil))}");
        foreach (var p in r.Parts) sb.AppendLine($"      ana {p.I + 1} {At(p.A)} → {At(p.B)}: {p.Label}{(p.Side.HasNear ? $", fqinji {Cm(p.Side.Near)} cm larg, {p.Side.NearFloors} kate" : "")}{string.Concat(p.Checks.Where(c => c.Ok != true).Select(c => $"; {(c.Ok == false ? "✗" : "!")} {c.Name} {c.Value} ({c.Limit}){(c.Fix.Length > 0 ? ": " + c.Fix : "")}"))}");
        sb.AppendLine("      " + string.Join(", ", r.Qty.Select(q => $"{q.Name} {Num.F(q.Value, "0")} {q.Unit}")));
    }
}
