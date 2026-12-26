using System.Text;
using System.Text.Json.Nodes;
using Vk.Core.Analysis;
using Vk.Core.Mcp;

namespace Vk.Core.Edit;

/// <summary>Ngarkesat nga Claude: <c>load</c> (fushë, zonë, mur ndarës, vijë, pikë), <c>delete_load</c> dhe <c>copy_loads</c>.</summary>
public static partial class PlanScript
{
    /// <summary>Kryen hapin; null = në rregull, përndryshe arsyeja.</summary>
    static string? LoadStep(PlanEditor ed, string what, JsonObject a, List<P2> pts)
    {
        string S(string k) => (McpProtocol.Str(a, k) ?? "").Trim(); double? V(string k) => a[k] is null ? null : McpProtocol.Num(a, k, 0);
        LoadScope? on = S("on").ToLowerInvariant() switch { "" or "same" => LoadScope.Same, "this" => LoadScope.Here, "all" => LoadScope.All, _ => null }; if (on is not { } scope) return $"on '{S("on")}' nuk njihet (this, same, all)";
        if (what == "copy_loads") return ed.SpreadLoads() ? null : ed.Message;
        if (what == "delete_load")
        {
            var gone = Loads.On(ed.S.Live, ed.Level.Id).FirstOrDefault(l => l.Id == S("id")); if (gone is null) return $"ngarkesa '{S("id")}' nuk është te {ed.Level.Name} ({LoadIds(ed.S, ed.Level)})";
            return ed.LoadDo(PlanLoads.Remove(ed.S, new[] { gone })) ? null : ed.Message;
        }
        if (ed.LoadsNow is not { Fields.Count: > 0 } plan) return $"{ed.Level.Name} nuk ka soletë";
        if (pts.Count == 0 && a["x"] is not null && a["y"] is not null) pts = new() { new P2(McpProtocol.Num(a, "x", 0) * 10, McpProtocol.Num(a, "y", 0) * 10) };
        double? g = V("g"), q = V("q"); if (g is < 0 or > 5000 || q is < 0 or > 5000) return "g dhe q: 0 deri 5000 (kN/m², kN/m ose kN)";
        string kind = S("kind").ToLowerInvariant(), use = S("use").ToLowerInvariant(), name = S("name"); var levels = ed.LoadLevels(scope);
        string? Use() => use.Length == 0 || use == "rules" || Loads.Uses.Any(u => u.Key == use) ? null : $"use '{use}' nuk njihet ({string.Join(", ", Loads.Uses.Select(u => u.Key))}, ose rules)";
        LoadItem New(string k) => new() { Kind = k, Name = name, G = g, Q = q, Levels = levels, Pts = pts };
        LoadItem it;
        switch (kind)
        {
            case "" or "field":
                if (Use() is { } bad) return bad; var f = pts.Count == 0 ? plan.Fields.ToList() : pts.Select(plan.FieldAt).OfType<LoadField>().Distinct().ToList(); if (f.Count == 0) return "pika nuk është mbi një fushë solete";
                if (use.Length == 0 && g is null && q is null && name.Length == 0) return "mungon use, g ose q";
                // përdorimi i ri sjell Q-në e vet; pa përdorim mbetet ajo që ka fusha
                return ed.LoadDo(PlanLoads.SetFields(ed.S, f, levels, x => use == "rules" ? ("", null, null) : (use.Length > 0 ? use : x.Use.Key, g ?? x.Item?.G, q ?? (use.Length > 0 ? null : x.Item?.Q)), name.Length > 0 ? name : null)) ? null : ed.Message;
            case "zone":
                if (Use() is { } bad2) return bad2; if (pts.Count < 3 || Math.Abs(Geo.Area(pts)) < 1e4) return "zona ka nevojë për points me të paktën tre pika"; it = New(LoadKinds.Zone); it.Use = use.Length > 0 && use != "rules" ? use : "banim"; break;
            case "wall":
                if (pts.Count < 2) return "muri ka nevojë për points me dy pika"; if (use.Length > 0 && Loads.Walls.All(w => w.Key != use)) return $"use '{use}' nuk njihet te muri ({string.Join(", ", Loads.Walls.Select(w => w.Key))})";
                it = New(LoadKinds.Wall); it.Use = Loads.Wall(use).Key; it.T = V("t") is > 0 and var t ? t * 10 : Loads.Wall(use).T; it.H = Math.Max(0, V("h") ?? 0) * 10; it.Open = Math.Clamp((V("open") ?? 0) / 100, 0, 0.9); break;
            case "facade" or "fasada":
                if (use.Length > 0 && Loads.Walls.All(w => w.Key != use)) return $"use '{use}' nuk njihet te muri ({string.Join(", ", Loads.Walls.Select(w => w.Key))})";
                var was = (ed.NewWall, ed.NewWallH, ed.NewWallOpen); if (use.Length > 0) ed.NewWall = use; ed.NewWallH = Math.Max(0, V("h") ?? 0) * 10; ed.NewWallOpen = Math.Clamp((V("open") ?? 0) / 100, 0, 0.9);
                try { return ed.Facade(scope) ? null : ed.Message; } finally { (ed.NewWall, ed.NewWallH, ed.NewWallOpen) = was; }
            case "line": if (pts.Count < 2) return "vija ka nevojë për points me dy pika"; if (g is null && q is null) return "mungon g ose q (kN/m)"; it = New(LoadKinds.Line); break;
            case "point": if (pts.Count != 1) return "ngarkesa në pikë ka nevojë për x, y"; if (g is null && q is null) return "mungon g ose q (kN)"; it = New(LoadKinds.Point); break;
            default: return $"kind '{kind}' nuk njihet (field, zone, wall, facade, line, point)";
        }
        return ed.LoadDo(PlanLoads.Add(ed.S, it)) ? null : ed.Message;
    }

    static string LoadIds(PlanSession s, Level lv) => Loads.On(s.Live, lv.Id).Select(l => l.Id).ToList() is { Count: > 0 } l ? "ngarkesat: " + string.Join(", ", l) : "kati nuk ka ngarkesa të vendosura: vlejnë rregullat";

    /// <summary>Ngarkesat e një kati: ato të rregullave dhe ato të vendosura, me id.</summary>
    static void LoadText(PlanSession s, Level lv, StringBuilder sb)
    {
        var on = Loads.On(s.Live, lv.Id).ToList(); sb.AppendLine($"Ngarkesat: soletat me G2 {Num.F(s.Rules.SlabG2, "0.0#")} dhe Q {Num.F(s.Rules.SlabQ, "0.0#")} kN/m² nga rregullat{(on.Count > 0 ? "; të vendosura (delete_load i heq):" : " (load i ndryshon)")}");
        foreach (var l in on) sb.AppendLine($"  {l.Id} | {l.Kind} | {PlanLoads.Text(s.Live, l, s.Rules, lv)} | {string.Join(" ", l.Pts.Take(8).Select(At))}{(l.Levels.Count > 1 ? $" | {PlanLoads.LevelsText(s.Live, l.Levels)}" : "")}");
    }
}
