using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Vk.Core.Drawing;
using Vk.Core.Library;
using Vk.Core.Mcp;
using Vk.Core.Rules;

namespace Vk.Core.Details;

/// <summary>
/// Biblioteka e detajeve me tekst, për Claude: kërkimi, fushat e një detaji me vlerat e projektit, vendosja te një fletë dhe ndryshimi. E njëjta gjë si
/// tërheqja me maus te dritaret; ruajtjen e bën thirrësi kur <c>Changed</c>.
/// </summary>
public static class DetailScript
{
    public sealed record Answer(string Text, bool Ok = true, bool Changed = false);

    static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    { ["column"] = "kolonë", ["beam"] = "tra", ["wall"] = "mur", ["basement"] = "bazament", ["slab"] = "soletë", ["raft"] = "themel", ["foundation"] = "themel", ["pile"] = "pilotë", ["stair"] = "shkallë", ["dig"] = "gropë", ["excavation"] = "gropë" };

    /// <summary>A e ndryshon projektin kjo thirrje (të tjerat vetëm lexojnë).</summary>
    public static bool Edits(JsonObject a) => McpProtocol.Str(a, "add") is not null || McpProtocol.Str(a, "placed") is not null || McpProtocol.Str(a, "delete_sheet") is not null;

    public static Answer Run(VkProject p, Urim r, SheetOptions opt, JsonObject a)
    {
        r = r.For(p.Info);
        if (McpProtocol.Str(a, "add") is { } add) return Add(p, r, opt, a, add);
        if (McpProtocol.Str(a, "placed") is { } id) return Edit(p, r, opt, a, id);
        if (McpProtocol.Str(a, "delete_sheet") is { } gone)
        {
            if (Page(p, r, opt, gone) is not { } pg) return new($"Fleta '{gone}' nuk është fletë detajesh.\n" + Placed(p, r, opt), false);
            opt.DropPage(pg); return new($"{gone}: u hoq me detajet e saj.\n" + Placed(p, r, opt), true, true);
        }
        if (McpProtocol.Str(a, "id") is { } one) return opt.EntryOf(one) is { } e ? new(About(p, r, opt, e, null)) : new($"Detaji '{one}' nuk ekziston.\n" + Listed(DetailCatalog.Search(one)), false);
        if (McpProtocol.Str(a, "search") is { } q)
        {
            var cat = DetailCatalog.Cats.FirstOrDefault(c => DetailCatalog.Plain(c) == DetailCatalog.Plain(q)); var hit = (cat is null ? DetailCatalog.Search(q) : DetailCatalog.Search("", cat)).Concat(opt.Own.Values.Select(o => o.Entry).Where(o => DetailCatalog.Plain(o.Name).Contains(DetailCatalog.Plain(q)))).ToList();
            return hit.Count > 0 ? new($"{hit.Count} detaje. kodi | emri | grupi | shkalla | ku përdoret\n" + Listed(hit)) : new($"Asnjë detaj për '{q}'. Grupet: {string.Join(", ", DetailCatalog.Cats)}.", false);
        }
        return new($"{DetailCatalog.All.Count} detaje: {string.Join(", ", DetailCatalog.Cats.Select(c => $"{c} {DetailCatalog.All.Count(e => e.Cat == c)}"))}." + (opt.Own.Count > 0 ? $" Të miat te ky projekt: {string.Join(", ", opt.Own.Values.Select(o => $"{o.Id} {o.Name}"))}." : "") +
                   "\nFletë gati (add me këtë emër):\n" + string.Join("\n", DetailSheet.Ready.Select(s => $"  {s.Id}: {s.Name} – {s.About}")) + "\n" + Placed(p, r, opt));
    }

    static string Listed(IEnumerable<DetailEntry> l) => string.Join("\n", l.Select(e => $"  {e.Id} | {e.Name} | {e.Cat} | {(e.Own ? "—" : $"1:{e.Scale}")} | {e.About}"));

    // ---------------------------------------------------------------------------------------------------------------- vendosja

    static Answer Add(VkProject p, Urim r, SheetOptions opt, JsonObject a, string add)
    {
        var ids = new List<string>(); string title = McpProtocol.Str(a, "title") ?? "";
        foreach (var x in add.Split(new[] { ',', ';' }, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (DetailSheet.Ready.FirstOrDefault(s => s.Id.Equals(x, StringComparison.OrdinalIgnoreCase)) is { } set) { ids.AddRange(set.Pick(p, opt)); if (title.Length == 0) title = set.Title; }
            else if (opt.EntryOf(x) is { } e) ids.Add(e.Id); else return new($"Detaji '{x}' nuk ekziston: thirr me search (p.sh. \"nyje\") ose përdor një fletë gati ({string.Join(", ", DetailSheet.Ready.Select(s => s.Id))}).", false);
        }
        if (add.Trim().Equals("germimi", StringComparison.OrdinalIgnoreCase) && opt.Plan is { Digs.Count: > 0 } && (McpProtocol.Str(a, "sheet") ?? "new").Equals("new", StringComparison.OrdinalIgnoreCase))
        {
            DetailSheet.Add(DetailSheet.Ready.First(s => s.Id == "germimi"), p, opt); return new("Detajet e gërmimit dalin vetë me fletët K-GR dhe ndjekin mbrojtjen e gropës.\n" + Placed(p, r, opt), true, true);
        }
        ids = ids.Distinct(StringComparer.OrdinalIgnoreCase).ToList(); if (ids.Count == 0) return new("Asnjë detaj për t'u shtuar.", false);
        string where = McpProtocol.Str(a, "sheet") ?? "new"; var made = new List<PlacedDetail>(); Sheet? on = null;
        if (where.Equals("new", StringComparison.OrdinalIgnoreCase)) { var pg = title.Length > 0 ? opt.NewPage(title.ToUpperInvariant()) : opt.NewPage(); foreach (var i in ids) made.Add(opt.AddDetail(i, pg.Id)!); }
        else
        {
            if (Find(p, r, opt, where, out var why) is not { } s) return new(why, false); on = s; P2? at = a["x"] is not null && a["y"] is not null ? new P2(s.Format.Area.MinX + McpProtocol.Num(a, "x", 0), s.Format.Area.MaxY - McpProtocol.Num(a, "y", 0)) : null;
            foreach (var i in ids) { made.Add(opt.AddDetail(i, s, at)!); at = null; }
        }
        foreach (var d in made) if (Set(p, r, opt, a, d, made.Count > 1) is { } bad) { foreach (var m in made) opt.Details.Remove(m); if (on is null) opt.DropPage(made[0].Sheet); return new(bad + "\nAsgjë nuk u shtua.", false); }
        return new($"U shtua: {string.Join(", ", made.Select(d => $"{d.Id} ({d.Detail})"))}{(on is null ? " te një fletë e re K-D" : $" te {on.Code}")}.\n" + Placed(p, r, opt), true, true);
    }

    static Answer Edit(VkProject p, Urim r, SheetOptions opt, JsonObject a, string id)
    {
        if (opt.Details.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase) || x.Name.Equals(id, StringComparison.OrdinalIgnoreCase)) is not { } d) return new($"Detaji i vendosur '{id}' nuk ekziston.\n" + Placed(p, r, opt), false);
        if (McpProtocol.Bool(a, "delete", false)) { opt.Details.Remove(d); return new($"{d.Id}: u hoq nga fleta.\n" + Placed(p, r, opt), true, true); }
        string was = System.Text.Json.JsonSerializer.Serialize(d, VkJson.Options); var trial = d.Copy(); if (Set(p, r, opt, a, trial, false) is { } bad) return new(bad, false);
        bool changed = System.Text.Json.JsonSerializer.Serialize(trial, VkJson.Options) != was; if (changed) opt.Details[opt.Details.IndexOf(d)] = trial;
        return new((changed ? $"{d.Id}: u ndryshua.\n" : "") + About(p, r, opt, opt.EntryOf(d.Detail)!, trial) + (changed ? "\n" + Placed(p, r, opt) : ""), true, changed);
    }

    /// <summary>Titulli, shkalla, vlerat, elementi nga merren dhe çfarë del. Kthen gabimin.</summary>
    static string? Set(VkProject p, Urim r, SheetOptions opt, JsonObject a, PlacedDetail d, bool many)
    {
        var e = opt.EntryOf(d.Detail)!; if (!many && McpProtocol.Str(a, "title") is { } t) d.Title = t.Equals("auto", StringComparison.OrdinalIgnoreCase) || t == e.Name ? null : t;
        if (a["scale"] is not null) { int sc = McpProtocol.Int(a, "scale", 0); if (sc != 0 && !e.Scales.Contains(sc)) return $"{e.Id}: shkalla mund të jetë {string.Join(", ", e.Scales.Select(x => $"1:{x}"))} (0 = automatike)."; d.Scale = sc == 0 ? null : sc; d.Kept = null; }
        if (a["dimensions"] is not null) d.NoDims = !McpProtocol.Bool(a, "dimensions", true); if (a["labels"] is not null) d.NoLabels = !McpProtocol.Bool(a, "labels", true);
        if (a["from"] is JsonObject from)
        {
            var src = DetailSources.For(p, r, opt);
            foreach (var (k0, v) in from)
            {
                string k = Names.GetValueOrDefault(k0) ?? k0; if (!e.Needs.Contains(k, StringComparer.OrdinalIgnoreCase)) { if (many) continue; return $"{e.Id} nuk merr përmasa nga '{k0}'" + (e.Needs.Count > 0 ? $", por nga: {string.Join(", ", e.Needs)}." : "."); }
                string m = v?.ToString().Trim() ?? "auto"; if (m.Equals("auto", StringComparison.OrdinalIgnoreCase)) { d.From?.Remove(k); if (d.From is { Count: 0 }) d.From = null; continue; }
                if (m.Length > 0 && src.Items(k).All(i => !i.Mark.Equals(m, StringComparison.OrdinalIgnoreCase))) return $"'{m}' nuk është {k} i projektit: {string.Join(", ", src.Items(k).Select(i => i.Mark).Take(40))}.";
                (d.From ??= new(StringComparer.OrdinalIgnoreCase))[k] = m;
            }
        }
        if (a["values"] is JsonObject values)
            foreach (var (k, v) in values)
            {
                if (e.Inputs.FirstOrDefault(i => i.Key.Equals(k, StringComparison.OrdinalIgnoreCase)) is not { } i) { if (many) continue; return $"{e.Id} nuk e ka fushën '{k}'. Fushat: {string.Join(", ", e.Inputs.Select(x => $"{x.Key} ({x.Label})"))}."; }
                string s = v?.ToString().Trim() ?? ""; if (s.Length == 0 || s.Equals("auto", StringComparison.OrdinalIgnoreCase)) { d.Values?.Remove(i.Key); if (d.Values is { Count: 0 }) d.Values = null; continue; }
                if (Read(i, s) is not { } n) return $"{i.Key} = '{s}': duhet {Range(i)}."; (d.Values ??= new(StringComparer.Ordinal))[i.Key] = n;
            }
        return null;
    }

    static double K(LibInput i) => i.Unit == "mm" ? 10 : 1;
    static string Show(LibInput i, double v) => i.Options?.FirstOrDefault(o => Math.Abs(o.Value - v) < 1e-9).Text is { } t ? t : (v / K(i)).ToString("0.###", CultureInfo.InvariantCulture) + (i.Unit == "mm" ? " cm" : i.Unit.Length > 0 ? " " + i.Unit : "");
    static string Range(LibInput i) => i.Options is { } o ? "një nga " + string.Join(", ", o.Select(x => x.Text)) : $"{Show(i, i.Min)} deri {Show(i, i.Max)}";
    static double? Read(LibInput i, string s)
    {
        bool num = double.TryParse(s.TrimStart('Ø', 'ø').Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v);
        if (i.Options is { } o) { foreach (var x in o) if (x.Text.Equals(s, StringComparison.OrdinalIgnoreCase) || num && Math.Abs(x.Value - v) < 1e-9) return x.Value; return null; }
        v *= K(i); return num && v >= i.Min - 1e-9 && v <= i.Max + 1e-9 ? i.Unit == "copë" ? Math.Round(v) : v : null;
    }

    /// <summary>Fushat e detajit me vlerat që do të dalin dhe nga vijnë.</summary>
    static string About(VkProject p, Urim r, SheetOptions opt, DetailEntry e, PlacedDetail? d)
    {
        var src = DetailSources.For(p, r, opt); var at = d ?? new PlacedDetail { Detail = e.Id }; var from = DetailSheet.From(at, e, src, d?.Atoms); var v = DetailSheet.Values(at, e, src, r, d?.Atoms); var sb = new StringBuilder($"{(d is null ? "" : d.Id + " · ")}{e.Id} {e.Name} ({e.Cat})\n"); if (e.About.Length > 0) sb.AppendLine(e.About); if (e.Own) return sb.Append("Vizatim i ruajtur nga përdoruesi: pa fusha.").ToString();
        sb.AppendLine($"Shkalla: {(at.Scale is { } s ? $"1:{s}" : $"automatike (1:{e.Scale})")}; mund të jetë {string.Join(", ", e.Scales.Select(x => $"1:{x}"))}."); foreach (var k in e.Needs) sb.AppendLine($"Përmasat e {k}: {(from.TryGetValue(k, out var m) ? m : "të detajit")}; mund të jenë nga {string.Join(", ", src.Items(k).Select(i => i.Mark).Take(30))}");
        sb.AppendLine("Fushat (gjatësitë në cm):"); foreach (var i in e.Inputs) sb.AppendLine($"  {i.Key} | {i.Label} | {Show(i, v[i.Key])}{(at.Values?.ContainsKey(i.Key) == true ? " (me dorë)" : "")} | {Range(i)}"); return sb.ToString().TrimEnd();
    }

    // ---------------------------------------------------------------------------------------------------------------- fletët

    /// <summary>Fletët K-D dhe detajet te fletët e elementeve, me numrin që kanë te fleta.</summary>
    static string Placed(VkProject p, Urim r, SheetOptions opt)
    {
        var sb = new StringBuilder(); foreach (var s in Paged(p, r, opt))
        {
            int n = 1; sb.AppendLine($"  {s.Code} · {s.Title} · {s.Format.Name} · {s.Scales}: " + string.Join(", ", opt.DetailsIn(s).Select(d => $"{n++} = {d.Id} {Named(opt, d)}"))); foreach (var w in s.Warnings) sb.AppendLine("      ! " + w);
        }
        foreach (var g in opt.Details.Where(d => d.Kind != DetailSheet.Kind).GroupBy(d => (d.Kind, d.Sheet))) sb.AppendLine($"  {g.Key.Kind} · {g.Key.Sheet}: " + string.Join(", ", g.Select(d => $"{d.Id} {Named(opt, d)}")));
        return sb.Length == 0 ? "Ende asnjë detaj te fletët." : "Detajet te fletët:\n" + sb.ToString().TrimEnd();
    }
    static string Named(SheetOptions opt, PlacedDetail d) => $"{d.Detail} {(string.IsNullOrWhiteSpace(d.Title) ? opt.EntryOf(d.Detail)?.Name ?? "" : d.Title)}";

    static string? Page(VkProject p, Urim r, SheetOptions opt, string name)
    {
        if (opt.Pages.FirstOrDefault(x => x.Id.Equals(name, StringComparison.OrdinalIgnoreCase) || x.Title.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } pg) return pg.Id;
        return Paged(p, r, opt).FirstOrDefault(s => s.Code.Equals(name, StringComparison.OrdinalIgnoreCase))?.Page;
    }
    /// <summary>Fletët që mbajnë vetëm detaje: K-D dhe detajet e gërmimit te K-GR.</summary>
    static List<Sheet> Paged(VkProject p, Urim r, SheetOptions opt) => new[] { SheetKinds.Digs, SheetKinds.Details }.Where(k => k.In(p, opt)).SelectMany(k => k.Build(p, r, opt, new())).Where(s => s.Page is not null).ToList();

    /// <summary>Fleta me këtë kod (K-B-03), ose ajo ku del ky element (T3).</summary>
    static Sheet? Find(VkProject p, Urim r, SheetOptions opt, string name, out string why)
    {
        why = ""; var log = new List<string>(); var own = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { name }; var kinds = SheetKinds.All.Where(k => k != SheetKinds.Cutting && k.In(p, opt)).ToList(); bool code = kinds.Any(k => k.Prefixes.Any(x => name.StartsWith(x, StringComparison.OrdinalIgnoreCase)));
        if (code) kinds = kinds.Where(k => k.Prefixes.Any(x => name.StartsWith(x, StringComparison.OrdinalIgnoreCase))).ToList(); var seen = new List<string>();
        foreach (var k in kinds)
        {
            var l = k.Build(p, r, opt, log); var hit = l.FirstOrDefault(s => s.Code.Equals(name, StringComparison.OrdinalIgnoreCase)); if (!code) hit ??= l.FirstOrDefault(s => s.OwnedBy(own)) ?? l.FirstOrDefault(s => s.Title.Equals(name, StringComparison.OrdinalIgnoreCase)); if (hit is not null) return hit; if (code) seen.AddRange(l.Select(s => s.Code));
        }
        why = $"Fleta '{name}' nuk u gjet." + (seen.Count > 0 ? $" Janë: {string.Join(", ", seen)}." : " Jep kodin (K-B-03), markën e elementit (T3), ose \"new\" për një fletë të re K-D."); return null;
    }
}
