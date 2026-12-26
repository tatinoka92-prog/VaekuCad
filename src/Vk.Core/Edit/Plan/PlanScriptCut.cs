using System.Text;
using System.Text.Json.Nodes;
using Vk.Core.Drawing;
using Vk.Core.Mcp;

namespace Vk.Core.Edit;

/// <summary>Prerja e objektit nga Claude: <c>section</c> (e re, ndryshim, fletë e re) dhe <c>delete_section</c>; fletët dalin K-PO.</summary>
public static partial class PlanScript
{
    /// <summary>Kryen hapin; null = në rregull, përndryshe arsyeja.</summary>
    static string? CutStep(PlanEditor ed, string what, JsonObject a, List<P2> pts, StringBuilder sb)
    {
        string S(string k) => (McpProtocol.Str(a, k) ?? "").Trim(); bool Has(string k) => a[k] is not null; string name = S("name").Split('-')[0]; ed.CutsMode = true;
        try
        {
            var had = name.Length > 0 ? ed.AllCuts.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) : null;
            if (what == "delete_section")
            {
                if (had is null) return $"prerja '{name}' nuk ekziston ({string.Join(", ", ed.AllCuts.Select(c => c.Title))})"; string code = S("sheet"); ed.SelectCut(had.Id);
                if (code.Length == 0) return ed.DeleteCut() ? null : ed.Message; return had.Pages.FirstOrDefault(p => ed.CutCode(had, p).Equals(code, StringComparison.OrdinalIgnoreCase)) is { } gone ? ed.DeletePage(had.Id, gone.Id) ? null : ed.Message : $"fleta '{code}' nuk është e prerjes {had.Title}";
            }
            // të gjitha lexohen para se të ndryshojë diçka
            List<string>? levels = null; bool pick = false; if (a["levels"] is JsonArray la)
            {
                pick = true; levels = new(); foreach (var n in la) { var t = n?.ToString() ?? ""; var l = ed.S.Live.Levels.Where(x => x.Name.Equals(t, StringComparison.OrdinalIgnoreCase)).ToList(); if (l.Count == 0) return NoLevel(ed.S.Live, t); levels.AddRange(l.Select(x => x.Id)); } if (levels.Count == 0) levels = null;
            }
            var off = new List<string>(); foreach (var n in (a["off"] as JsonArray)?.Select(x => x?.ToString() ?? "") ?? Array.Empty<string>()) { if (CutPage.Parts.All(p => p.Key != n)) return $"'{n}' nuk njihet te off ({string.Join(", ", CutPage.Parts.Select(p => p.Key))})"; off.Add(n); }
            string? fmt = Has("format") ? S("format") : null; if (fmt is { Length: > 0 } && !fmt.Equals("auto", StringComparison.OrdinalIgnoreCase) && SheetOptions.Parse(fmt) is null) return $"formati '{fmt}' nuk njihet ({string.Join(", ", SheetOptions.Names)})"; if (fmt is not null && SheetOptions.Parse(fmt) is null) fmt = "";
            int scale = McpProtocol.Int(a, "scale", 0); if (scale != 0 && scale is < 10 or > 500) return "scale: 1:10 deri 1:500, ose 0 = vetë"; double depth = McpProtocol.Num(a, "depth", -1) * 10; if (Has("depth") && depth != 0 && depth is < 200) return "depth: të paktën 20 cm, ose 0 = deri në fund";
            var details = new List<CutDetail>(); foreach (var n in (a["details"] as JsonArray)?.OfType<JsonObject>() ?? Array.Empty<JsonObject>()) { double V(string k) => McpProtocol.Num(n, k, 0) * 10; var d = new CutDetail { S0 = V("s0"), S1 = V("s1"), Z0 = V("z0"), Z1 = V("z1"), Scale = McpProtocol.Int(n, "scale", 20) }; if (d.Box.W < 200 || d.Box.H < 200) return "details: s0, s1 (cm përgjatë vijës) dhe z0, z1 (kuota në cm), të paktën 20 × 20 cm"; details.Add(d); }
            void Page(CutPage p) { if (pick) p.Levels = levels?.ToList(); if (Has("bars")) p.Bars = McpProtocol.Bool(a, "bars", false); if (Has("scale")) p.Scale = scale; if (fmt is not null) p.Format = fmt.Length == 0 ? null : fmt; if (Has("off")) p.Off = off.ToHashSet(); if (Has("details")) p.Details = details.Count > 0 ? details.Select(d => d.Copy()).ToList() : null; }
            string look = S("look").ToLowerInvariant(); bool? Turn(ObjectCut c)
            {
                if (look.Length == 0) return null; var l = c.Legs(); if (l.Count == 0) return null; var n = l[0].N; double way = look switch { "north" or "up" => n.Y, "south" or "down" => -n.Y, "east" or "right" => n.X, "west" or "left" => -n.X, _ => 0 }; return Math.Abs(way) < 1e-6 ? null : way < 0;
            }
            if (look.Length > 0 && look is not ("north" or "south" or "east" or "west" or "up" or "down" or "left" or "right")) return $"look '{look}' nuk njihet (north, south, east, west)";
            if (had is null)
            {
                string at = S("along").ToLowerInvariant(); var c = pts.Count >= 2 ? new ObjectCut { P = pts.ToList() } : at is "length" or "width" ? ed.CutProposal(at == "length") : null; if (c is null) return "duhen points [[x,y],[x,y]] në cm, ose along \"length\" / \"width\"";
                if (pts.Count >= 2) { var l = c.Legs(); if (l.Count > 0 && (Math.Abs(l[0].N.Y) >= Math.Abs(l[0].N.X) ? l[0].N.Y < 0 : l[0].N.X > 0)) c.Flip = true; } if (Turn(c) == true) c.Flip = !c.Flip; if (Has("depth")) c.Depth = depth; c.Name = name.Length > 0 ? name : ed.S.Notes.NextCutName();
                var pg = new CutPage(); Page(pg); c.Pages.Add(pg); if (!ed.AddCut(c)) return ed.Message;
            }
            else
            {
                ed.SelectCut(had.Id); string sheet = S("sheet"); if (sheet.Equals("new", StringComparison.OrdinalIgnoreCase)) { if (!ed.AddPage(McpProtocol.Bool(a, "bars", false), levels)) return ed.Message; }
                else if (sheet.Length > 0) { if (had.Pages.FirstOrDefault(p => ed.CutCode(had, p).Equals(sheet, StringComparison.OrdinalIgnoreCase)) is not { } p0) return $"fleta '{sheet}' nuk është e prerjes {had.Title} ({string.Join(", ", had.Pages.Select(p => ed.CutCode(had, p)))})"; ed.SelectCut(had.Id, p0.Id); }
                bool ok = ed.EditCut(c => { if (pts.Count >= 2) c.P = pts.ToList(); if (Turn(c) == true) c.Flip = !c.Flip; if (Has("depth")) c.Depth = depth; Page(c.Page(ed.OnePage!.Id)!); }, "u ndryshua"); if (!ok) return ed.Message;
            }
            CutText(ed, ed.OneCut!, sb); return null;
        }
        finally { ed.LeaveCuts(); }
    }

    static void CutText(PlanEditor ed, ObjectCut c, StringBuilder sb)
    {
        sb.AppendLine($"  {c.Title} | {string.Join(" ", c.P.Select(At))} | {ed.CutText(c)} | shikon {PlanEditor.LookName(c)[2..]}, thellësia {(c.Depth > 0 ? Cm(c.Depth) + " cm" : "deri në fund")}");
        foreach (var p in c.Pages) sb.AppendLine($"      {ed.CutCode(c, p)} | {p.Text(ed.S.Live)}{(p.Scale > 0 ? $" | 1:{p.Scale}" : "")}{(p.Format is { } f ? " | " + f : "")}{(p.Off.Count > 0 ? " | pa " + string.Join(", ", p.Off) : "")}{(p.Details is { } d ? $" | {d.Count} detaje me dorë" : "")}");
    }
}
