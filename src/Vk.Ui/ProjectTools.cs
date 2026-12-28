using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Mcp;
using Vk.Core.Rules;

namespace Vk.Ui;

/// <summary>
/// Mjetet e Claude-it që punojnë mbi projektin e hapur dhe nuk kanë të bëjnë me AutoCAD-in: të njëjtat te pluginu dhe te VAEKU struct.
/// Thirren nën <see cref="Session.Gate"/>; rifreskimi i dritareve i mbetet thirrësit.
/// </summary>
static class ProjectTools
{
    public static JsonObject NeedProject() => McpProtocol.Text("Asnjë projekt i ngarkuar – thirr load_midas, load_files ose load_demo.", true);

    public static string TakeLog()
    {
        var t = string.Join("\n", Session.Log.Select(l => "  " + l));
        Session.Log.Clear();
        return t.Length == 0 ? "" : "\nMesazhet:\n" + t;
    }

    public static string Totals()
    {
        var c = Session.Checks;
        return $"Kontrolli: {c.Count(x => x.Status == Status.Ok)} kalojnë, {c.Count(x => x.Status == Status.Fail)} nuk kalojnë, {c.Count(x => x.Status == Status.NoRebar)} pa armim.";
    }

    static readonly Dictionary<string, Cat> Cats = new(StringComparer.OrdinalIgnoreCase)
    {
        ["column"] = Cat.Column, ["beam"] = Cat.Beam, ["wall"] = Cat.Wall, ["slab"] = Cat.Slab, ["foundation"] = Cat.Foundation,
        ["columns"] = Cat.Column, ["beams"] = Cat.Beam, ["walls"] = Cat.Wall, ["slabs"] = Cat.Slab, ["foundations"] = Cat.Foundation,
        ["kolona"] = Cat.Column, ["trare"] = Cat.Beam, ["mure"] = Cat.Wall, ["soleta"] = Cat.Slab, ["themele"] = Cat.Foundation,
    };

    public static JsonObject Check(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        Session.Checks = Pipeline.Check(Session.Project, Session.Rules, Session.Log);
        IEnumerable<ElementCheck> list = Session.Checks;
        var cat = McpProtocol.Str(a, "category");
        if (cat is not null && !cat.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            if (!Cats.TryGetValue(cat, out var c)) return McpProtocol.Text($"Kategori e panjohur: {cat}.", true);
            list = list.Where(x => x.Cat == c);
        }
        if (McpProtocol.Str(a, "where") is { } w)
            list = list.Where(x => x.Mark.Equals(w, StringComparison.OrdinalIgnoreCase) || x.Where.Equals(w, StringComparison.OrdinalIgnoreCase));
        var all = list.ToList();
        bool onlyFail = McpProtocol.Bool(a, "only_failing", true), details = McpProtocol.Bool(a, "details", false);
        var sb = new StringBuilder();
        sb.AppendLine($"{all.Count(x => x.Status == Status.Ok)} kalojnë, {all.Count(x => x.Status == Status.Fail)} nuk kalojnë, " +
                      $"{all.Count(x => x.Status == Status.NoRebar)} pa armim (nga {all.Count}).");
        int n = 0;
        foreach (var c in all.Where(x => !onlyFail || x.Status != Status.Ok))
        {
            if (++n > 200 || sb.Length > 60000) { sb.AppendLine("… (më shumë: përdor category/where)"); break; }
            sb.AppendLine($"[{c.Verdict}] {c.CatName} {c.Mark} {c.Where} {c.Level} {c.Section}: {c.Provided} → {c.Need}");
            foreach (var l in c.Lines.Where(l => details || !l.Ok))
                sb.AppendLine($"    {(l.Ok ? "✓" : "✗")} {l.Full}{(l.Ok || l.Fix.Length == 0 ? "" : " → " + l.Fix)}");
        }
        if (Session.OutFolder is { } dir)
        {
            File.WriteAllText(Path.Combine(dir, "kontrolli.txt"), Checker.Report(Session.Checks, Checker.NoForces(Session.Project!, Session.Checks)));
            File.WriteAllText(Path.Combine(dir, "kontrolli.csv"), Checker.Csv(Session.Checks), new UTF8Encoding(true));
            sb.AppendLine($"Raporti: {Path.Combine(dir, "kontrolli.txt")}");
        }
        return McpProtocol.Text(sb.ToString() + TakeLog());
    }

    /// <summary>"K1, K3" → {K1, K3}; bosh = null (të gjitha).</summary>
    public static HashSet<string>? Marks(JsonObject a)
    {
        var s = (McpProtocol.Str(a, "marks") ?? "").Trim();
        if (s.Length == 0 || s == "*") return null;
        var h = s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return h.Count == 0 ? null : h;
    }

    // ================================================================= fletët

    /// <summary>Zgjedhjet me dorë të formatit dhe shkallëve, një rresht për çdo element ose lloj flete.</summary>
    public static string SheetOptText()
    {
        var o = Session.SheetOpt;
        var keys = o.PerMark.Keys.Concat(o.ViewPerMark.Keys).Concat(o.SectionPerMark.Keys).Concat(o.DetailPerMark.Keys)
                    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(k => k, Vk.Core.Analysis.NaturalComparer.Instance).ToList();
        var sb = new StringBuilder();
        static string Sc(int? x) => x is int a ? $"1:{a}" : "Auto";
        string Line(string k, string? f, int? v, int? s, int? d) => $"  {k}: {f ?? "Auto"}, pamja {Sc(v)}, prerjet {Sc(s)}, detajet {Sc(d)}";
        static int? Get(Dictionary<string, int> m, string k) => m.TryGetValue(k, out var x) ? x : null;
        sb.AppendLine(Line("të gjitha kolonat", o.Format, o.ViewScale, o.SectionScale, o.DetailScale));
        foreach (var k in keys)
            sb.AppendLine(Line(k, o.PerMark.GetValueOrDefault(k), Get(o.ViewPerMark, k), Get(o.SectionPerMark, k), Get(o.DetailPerMark, k)));
        var fit = SheetKinds.All.SelectMany(k => k.Prefixes).Select(x => x.TrimEnd('-')).Where(x => o.FitFor(x) is not null).ToList();
        if (fit.Count > 0) sb.AppendLine("  Optimizo fletët: " + string.Join(", ", fit.Select(x => $"{x} në {o.FitFor(x)}")));
        return sb.ToString().TrimEnd();
    }

    public static JsonObject SetSheet(JsonObject a, string next = "")
    {
        int? S(string k) => a[k] is null ? null : McpProtocol.Int(a, k, 0);
        if (McpProtocol.Str(a, "fit") is { } to)
        {
            var all = SheetKinds.All.SelectMany(k => k.Prefixes).Select(x => x.TrimEnd('-')).ToList(); var mark = (McpProtocol.Str(a, "mark") ?? "").Trim().TrimEnd('-').ToUpperInvariant();
            string? t = to.Trim().ToUpperInvariant() is "AUTO" or "" ? null : to.Trim().ToUpperInvariant();
            if (t is not null && !SheetFit.Targets.Contains(t)) return McpProtocol.Text($"fit duhet Auto, {string.Join(", ", SheetFit.Targets)}.", true);
            if (mark.Length > 0 && !all.Contains(mark)) return McpProtocol.Text($"fit vlen për një lloj flete ({string.Join(", ", all)}) ose bosh = të gjitha.", true);
            Session.SetFit(mark.Length > 0 ? new[] { mark } : all, t);
            return McpProtocol.Text($"U ruajt: {(mark.Length > 0 ? mark : "të gjitha llojet")} në {t ?? "Auto"}.\n" + SheetOptText() + (next.Length > 0 ? "\n" + next : ""));
        }
        if (McpProtocol.Str(a, "bring") is { Length: > 0 } bring) return Bring(a, bring, McpProtocol.Bool(a, "copy", false), next);
        if (McpProtocol.Str(a, "send_back") is { Length: > 0 } back) return SendBack(a, back, next);
        var err = Session.SheetOpt.Set(McpProtocol.Str(a, "mark") ?? "", McpProtocol.Str(a, "format"), S("view_scale"), S("section_scale"), S("detail_scale"));
        if (err is not null) return McpProtocol.Text(err, true);
        Session.SaveSheetOpt();
        return McpProtocol.Text("U ruajt. Zgjedhjet me dorë:\n" + SheetOptText() + (next.Length > 0 ? "\n" + next : ""));
    }

    /// <summary>Biblioteka e detajeve për Claude: kërkon, vendos te një fletë, ndryshon ose heq (<see cref="Vk.Core.Details.DetailScript"/>).</summary>
    public static JsonObject Details(JsonObject a, string next = "")
    {
        if (Session.Project is not { } p) return NeedProject(); var r = Vk.Core.Details.DetailScript.Run(p, Session.Rules, Session.SheetOpt, a); if (r.Changed) Session.SaveSheetOpt();
        return McpProtocol.Text(r.Text + (r.Changed && next.Length > 0 ? "\n" + next : ""), !r.Ok);
    }

    /// <summary>
    /// "Nga fletë tjetër" për Claude: elementet <paramref name="names"/> (marka, çelësa fletësh ose kode K-B-03, të ndarë me pikëpresje) dalin te fleta e
    /// "mark"; provohet më parë, dhe ruhet vetëm ajo që nxë.
    /// </summary>
    static JsonObject Bring(JsonObject a, string names, bool copy, string next)
    {
        if (Where(a, out var kind, out var cards, out var host) is { } no) return no; var what = new List<string>();
        foreach (var n in Names(names, cards)) { var l = Atoms(n, kind, cards); if (l.Count == 0) return McpProtocol.Text($"'{n}' nuk u gjet te fletët {kind}. Fletët:\n" + Listed(cards), true); what.AddRange(l.Where(x => !host.Contains(x, StringComparer.OrdinalIgnoreCase) && !what.Contains(x, StringComparer.OrdinalIgnoreCase))); }
        if (what.Count == 0) return McpProtocol.Text("Janë tashmë në këtë fletë.", true);
        var t = SheetPlace.Try(kind, Session.Project!, Session.Rules, Session.CopySheetOpt(), host, what, copy, cards); if (!t.Fits) return McpProtocol.Text(t.Say + " Asgjë nuk u ruajt.", true);
        Session.SheetOpt.Join(kind, t.Host, t.In, copy); Session.SaveSheetOpt(); var now = SheetPlace.Cards(kind, Session.Project!, Session.Rules, Session.CopySheetOpt());
        return McpProtocol.Text($"U ruajt ({(copy ? "kopje" : "zhvendosje")}). {t.Say}\nFletët {kind} tani:\n" + Listed(now) + (next.Length > 0 ? "\n" + next : ""));
    }

    static JsonObject SendBack(JsonObject a, string names, string next)
    {
        if (Where(a, out var kind, out var cards, out var host) is { } no) return no; var gone = Names(names, cards).Where(n => Session.SheetOpt.Leave(kind, host, n)).ToList();
        if (gone.Count == 0) return McpProtocol.Text($"Te kjo fletë nuk është sjellë me dorë: {names}.", true); Session.SaveSheetOpt();
        return McpProtocol.Text($"{string.Join(", ", gone)}: u kthye te fleta e vet.\nFletët {kind} tani:\n" + Listed(SheetPlace.Cards(kind, Session.Project!, Session.Rules, Session.CopySheetOpt())) + (next.Length > 0 ? "\n" + next : ""));
    }

    /// <summary>Fleta e "mark" (markë, çelës ose kod): lloji, të gjitha fletët e tij dhe elementet që mban.</summary>
    static JsonObject? Where(JsonObject a, out string kind, out List<SheetCard> cards, out List<string> host)
    {
        kind = ""; cards = new(); host = new(); if (Session.Project is not { } p) return NeedProject(); string mark = (McpProtocol.Str(a, "mark") ?? "").Trim(); if (mark.Length == 0) return McpProtocol.Text("Jep \"mark\": elementi ose fleta ku do të sillet (T14 ose K-B-10).", true);
        kind = System.Text.RegularExpressions.Regex.IsMatch(mark, @"^K-[A-Za-z]+-\d+$") ? SheetPlace.KindOf(mark).ToUpperInvariant() : Item(mark)?.Item.SheetType ?? ""; if (kind.Length == 0) return McpProtocol.Text($"'{mark}' nuk u gjet.", true);
        if (!SheetOptions.CanGroup(kind)) return McpProtocol.Text("Planet kanë faqen e vet dhe nuk marrin elemente nga fletë të tjera.", true);
        cards = SheetPlace.Cards(kind, p, Session.Rules, Session.CopySheetOpt()); string k = kind; var at = Atoms(mark, k, cards); if (cards.FirstOrDefault(c => at.Count > 0 && c.Atoms.Contains(at[0], StringComparer.OrdinalIgnoreCase)) is not { } card) return McpProtocol.Text($"'{mark}' nuk ka fletë {kind}. Fletët:\n" + Listed(cards), true);
        host = card.Atoms.ToList(); return null;
    }
    static List<string> Atoms(string name, string kind, List<SheetCard> cards)
    {
        bool Eq(string x) => x.Equals(name, StringComparison.OrdinalIgnoreCase); if (cards.FirstOrDefault(c => Eq(c.Code)) is { } byCode) return byCode.Atoms.ToList();
        var own = cards.SelectMany(c => c.Atoms).FirstOrDefault(Eq); return own is not null ? new() { own } : kind is "K-B" or "K-K" ? new() : cards.Where(c => c.Owners.Any(Eq)).SelectMany(c => c.Atoms).Distinct().ToList();
    }
    /// <summary>Emrat ndahen me pikëpresje; me presje vetëm kur nuk janë një titull fletë që e ka vetë.</summary>
    static List<string> Names(string s, List<SheetCard> cards) => s.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).SelectMany(x => cards.Any(c => c.Atoms.Contains(x, StringComparer.OrdinalIgnoreCase)) ? new[] { x } : x.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)).ToList();
    static string Listed(List<SheetCard> cards) => string.Join("\n", cards.Select(c => $"  {c.Code} · {c.Format.Name} · {string.Join(", ", c.Atoms)} · e mbushur {c.Fill * 100:0}%"));

    /// <summary>Elementi me këtë markë (ose fletë) te cilado dritare; <paramref name="only"/> = vetëm te ajo.</summary>
    public static (ComponentItem Item, string Kind)? Item(string mark, string? only = null)
    {
        if (Session.Project is not { } p) return null;
        foreach (var k in only is null ? Components.Kinds : new[] { only })
            if (ComponentKinds.Get(k).Has(p) && Components.List(p, Session.Rules, k, Session.Checks) is var l
                && (l.FirstOrDefault(i => i.Mark.Equals(mark, StringComparison.OrdinalIgnoreCase)) ?? l.FirstOrDefault(i => i.SheetKey.Equals(mark, StringComparison.OrdinalIgnoreCase))) is { } item)
                return (item, k);
        return null;
    }

    /// <summary>Fleta e elementit, siç del te dritarja e tij.</summary>
    public static Sheet? SheetOf(ComponentItem item, string kind, List<string> log)
    {
        var sheets = Components.Sheets(Session.Project!, Session.Rules, kind, item.ElementId, Session.SheetOpt, log);
        return sheets.FirstOrDefault(s => s.Key.Equals(item.SheetKey, StringComparison.OrdinalIgnoreCase)) ?? sheets.FirstOrDefault();
    }

    /// <summary>
    /// Zhvendos me dorë një bllok të fletës së një elementi (si tërheqja në dritare). Pa "block": kthen blloqet e fletës me pozicionet e
    /// tyre. reset=true i kthen të gjitha në vendet e programit.
    /// </summary>
    public static JsonObject MoveBlock(JsonObject a)
    {
        if (Session.Project is null) return NeedProject();
        string mark = (McpProtocol.Str(a, "mark") ?? "").Trim();
        if (mark.Length == 0) return McpProtocol.Text("Jep markën e elementit (K1, MURI 1, M1, BAZAMENTI).", true);
        if (Item(mark) is not { } hit)
            return McpProtocol.Text($"Elementi '{mark}' nuk u gjet te asnjë dritare (kolonat, trarët, muret, kafazi, bazamenti, soletat, themeli, shkallët, rampa, pishina).", true);
        var log = new List<string>();
        if (SheetOf(hit.Item, hit.Kind, log) is not { } sh) return McpProtocol.Text($"{mark}: pa fletë. " + string.Join(" ", log), true);
        string Blocks(Sheet s) => string.Join("\n", s.Content.BlockBoxes().OrderByDescending(b => b.Value.MaxY).ThenBy(b => b.Value.MinX)
            .Select(b => $"  {b.Key,-16} x {b.Value.MinX:0.#}–{b.Value.MaxX:0.#}  y {b.Value.MinY:0.#}–{b.Value.MaxY:0.#} mm"));
        if (McpProtocol.Bool(a, "reset", false))
        {
            Session.SheetOpt.ClearMoves(sh);
            Session.SaveSheetOpt();
            return McpProtocol.Text($"{sh.Key}: blloqet u kthyen në vendet e programit (edhe ato të fshira).");
        }
        string block = (McpProtocol.Str(a, "block") ?? "").Trim();
        if (block.Length == 0 || !sh.Content.BlockBoxes().ContainsKey(block))
            return McpProtocol.Text($"Fleta {sh.Key} ({sh.Format.Name}, fusha {sh.Format.Area.MinX:0}–{sh.Format.Area.MaxX:0} × {sh.Format.Area.MinY:0}–{sh.Format.Area.MaxY:0} mm). " +
                                    (block.Length > 0 ? $"Blloku '{block}' nuk ekziston. " : "") + "Blloqet:\n" + Blocks(sh), block.Length > 0);
        if (McpProtocol.Bool(a, "delete", false))
        {
            Session.SheetOpt.HideBuilt(sh, block);
            Session.SaveSheetOpt();
            return McpProtocol.Text($"{sh.Key}: '{block}' u fshi nga fleta (ruhet në vk_fletet.json; reset=true e kthen).\nBlloqet tani:\n" + Blocks(SheetOf(hit.Item, hit.Kind, log) ?? sh));
        }
        double dx = McpProtocol.Num(a, "dx", 0), dy = McpProtocol.Num(a, "dy", 0);
        Session.SheetOpt.MoveBuilt(sh, block, dx, dy);
        Session.SaveSheetOpt();
        var after = SheetOf(hit.Item, hit.Kind, log) ?? sh;
        return McpProtocol.Text($"{sh.Key}: '{block}' u zhvendos {dx:0.#} / {dy:0.#} mm (ruhet në vk_fletet.json; vlen edhe te vizatimi dhe eksporti).\n" +
                                (after.Warnings.Count > 0 ? "Paralajmërime:\n" + string.Join("\n", after.Warnings.Select(w => "  " + w)) + "\n" : "") +
                                "Blloqet tani:\n" + Blocks(after));
    }

    // ================================================================= hekuri me dorë

    /// <summary>
    /// Hekuri me dorë për një kolonë (marka ose aksi; kati ose *): ruhet te vk_manual.json, projekti riarmohet
    /// dhe rikontrollohet. Kthen kontrollet e kolonave të prekura, ose gabimin kur teksti nuk kuptohet.
    /// </summary>
    public static (List<ElementCheck> Hit, string? Error) ApplyManual(string target, string level, string lng, string stir)
    {
        var p = Session.Project!;
        var r = Session.Rules.For(p.Info);
        target = target.Trim().ToUpperInvariant();
        level = string.IsNullOrWhiteSpace(level) ? "*" : level.Trim();
        var groups = Columns.Group(Columns.Stacks(p, r));
        var spec = new ManualSpec { Target = target, Level = level, Long = lng.Trim(), Stirrups = stir.Trim() };
        var grp = groups.FirstOrDefault(g => g.Mark.Equals(target, StringComparison.OrdinalIgnoreCase));
        if (grp is not null) spec.Locations = grp.Members.Select(m => m.Where).ToList();
        if (spec.Long.Length > 0 && ManualSpec.ParseLong(spec.Long, 400, 400) is null) return (new(), $"'{spec.Long}' nuk kuptohet. Shembuj: 12Ø20, 12d20, 4x3d20.");
        if (spec.Stirrups.Length > 0 && ManualSpec.ParseStirrups(spec.Stirrups) is null) return (new(), $"'{spec.Stirrups}' nuk kuptohet. Shembuj: 8/10/15, Ø8/10.");

        Session.Manual.Columns.RemoveAll(c => c.Target.Equals(spec.Target, StringComparison.OrdinalIgnoreCase) && c.Level.Equals(spec.Level, StringComparison.OrdinalIgnoreCase));
        if (spec.Long.Length > 0 || spec.Stirrups.Length > 0) Session.Manual.Columns.Add(spec);
        if (Session.ManualPath is not null) Session.Manual.Save(Session.ManualPath);

        Session.Log.Clear();
        Pipeline.Detail(p, Session.Rules, Session.Log, Session.Manual);
        Session.Checks = Pipeline.Check(p, Session.Rules, Session.Log);
        var hit = Session.Checks.Where(c => c.Cat == Cat.Column && (c.Where.Equals(target, StringComparison.OrdinalIgnoreCase)
                     || spec.Locations.Contains(c.Where)) && (level == "*" || c.Level.Equals(level, StringComparison.OrdinalIgnoreCase))).ToList();
        return (hit, null);
    }

    public static JsonObject SetColumnRebar(JsonObject a, string next = "")
    {
        if (Session.Project is null) return NeedProject();
        var target = McpProtocol.Str(a, "target");
        if (target is null) return McpProtocol.Text("Jep target: marka (K1) ose aksi (B/3).", true);
        var (hit, error) = ApplyManual(target, McpProtocol.Str(a, "level") ?? "*", McpProtocol.Str(a, "longitudinal") ?? "", McpProtocol.Str(a, "stirrups") ?? "");
        if (error is not null) return McpProtocol.Text(error, true);
        if (hit.Count == 0) return McpProtocol.Text($"Asnjë kolonë nuk u gjet për '{target}'. Përdor markën nga fleta (K1) ose aksin (B/3).", true);
        var sb = new StringBuilder();
        foreach (var c in hit)
        {
            sb.AppendLine($"[{c.Verdict}] {c.Where} {c.Level}: {c.Provided} → {c.Need}");
            foreach (var l in c.Lines.Where(l => !l.Ok)) sb.AppendLine($"    ✗ {l.Full}");
        }
        sb.AppendLine($"U ruajt {Session.SavedTo("vk_manual.json")}." + (next.Length > 0 ? " " + next : ""));
        return McpProtocol.Text(sb + TakeLog());
    }

    /// <summary>Redaktori i armimit të një elementi. <paramref name="commit"/> e ruan dhe rifreskon pamjet e programit që e mban.</summary>
    public static JsonObject EditRebar(JsonObject a, Action<EditSession> commit)
    {
        if (Session.Project is null) return NeedProject();
        var rf = McpProtocol.Str(a, "element");
        if (rf is null) return McpProtocol.Text("Jep element: kolonë:id, tra:id, mur:id, soletë:id ose themel:id.", true);
        Session.Project.Manual = Session.Manual;
        var s = RebarEditor.Open(Session.Project, Session.Rules, rf);
        if (s is null) return McpProtocol.Text($"'{rf}' nuk u gjet ose nuk redaktohet (llojet: kolonë, tra, mur, soletë, themel, shkallë, rampë, pishinë, traveta).", true);
        bool reset = McpProtocol.Bool(a, "reset", false);
        if (reset) s.Reset();
        var unknown = new List<string>();
        if (a["values"] is JsonObject vals)
        {
            var d = s.Values.ToDictionary(x => x.Key, x => x.Value);
            foreach (var kv in vals)
            {
                if (s.View.Fields.All(f => f.Key != kv.Key)) unknown.Add(kv.Key);
                d[kv.Key] = kv.Value?.ToString() ?? "";
            }
            if (unknown.Count > 0) return McpProtocol.Text($"Fusha e panjohur: {string.Join(", ", unknown)}. Fushat: {string.Join(", ", s.View.Fields.Select(f => f.Key))}.", true);
            s.Update(d);
        }
        bool apply = McpProtocol.Bool(a, "apply", false) || reset;
        if (apply) { commit(s); s = RebarEditor.Open(Session.Project, Session.Rules, rf) ?? s; }
        var v = s.View;
        var sb = new StringBuilder();
        sb.AppendLine($"{v.Title} · {v.Where} · {v.Section} → {v.Verdict} ({v.Checks.Count(c => c.Ok)}/{v.Checks.Count})");
        foreach (var f in v.Fields)
            sb.AppendLine($"  {f.Key} = {(f.Value.Length > 0 ? f.Value : "—")}{(f.Manual ? "  (me dorë; programi: " + f.Auto + ")" : "")}" +
                          (f.Options.Count > 0 && f.Kind == FieldKind.Choice ? "  [" + string.Join(" | ", f.Options) + "]" : ""));
        foreach (var c in v.Checks.Where(c => !c.Ok)) sb.AppendLine($"  ✗ {c.Full} → {c.Fix}");
        foreach (var n in v.Notes) sb.AppendLine("  ! " + n);
        foreach (var dbar in v.Drawn) sb.AppendLine("  ✎ " + dbar);
        sb.AppendLine(apply ? "U ruajt dhe pamjet u rifreskuan." : "Vetëm provë: thirr me apply=true për ta ruajtur.");
        return McpProtocol.Text(sb + TakeLog());
    }

    /// <summary>Ruan redaktorin e hapur mbi projektin e gjallë: vk_manual.json, armimi dhe kontrolli (pa AutoCAD).</summary>
    public static void Commit(EditSession s)
    {
        var p = Session.Project!;
        Session.Log.Clear();
        s.Commit(Session.Log);
        if (Session.ManualPath is { } path) Session.Manual.Save(path);
        Session.Checks = Pipeline.Check(p, Session.Rules, Session.Log);
    }

    // ================================================================= sasitë

    /// <summary>Hekuri sipas grupit dhe diametrit, betoni e kallëpi, dhe prerja nga shufrat 12 m. Shifrat janë ato të tabelave në Excel.</summary>
    public static JsonObject Quantities()
    {
        if (Session.Project is not { } p) return NeedProject();
        var log = new List<string>(); var sb = new StringBuilder();
        var parts = Vk.Core.Schedule.Quantities.All(p, Session.Rules, log, asSheets: true);
        var conc = Vk.Core.Schedule.ConcreteTakeoff.Of(p, Session.Rules);
        bool Main(Vk.Core.Schedule.ConcreteItem c) => c.What != Vk.Core.Schedule.ConcreteTakeoff.Lean;
        sb.AppendLine("Grupi: hekuri (kg) | betoni (m³) | kallëpi (m²) | kg/m³");
        foreach (var g in Vk.Core.Schedule.Quantities.Order)
        {
            double kg = parts.Where(q => q.Group == g).Sum(q => q.Sched.TotalWeight), v = conc.Where(c => c.Group == g && Main(c)).Sum(c => c.Volume), f = conc.Where(c => c.Group == g).Sum(c => c.Formwork);
            if (kg <= 0 && v <= 0) continue;
            sb.AppendLine(Num.Inv, $"  {g}: {kg:0} | {v:0.00} | {f:0.0} | {(v > 0 ? kg / v : 0):0}");
        }
        sb.AppendLine(Num.Inv, $"  GJITHSEJ: {parts.Sum(q => q.Sched.TotalWeight):0} | {conc.Where(Main).Sum(c => c.Volume):0.00} | {conc.Sum(c => c.Formwork):0.0}");
        if (conc.Where(c => !Main(c)).Sum(c => c.Volume) is > 0 and var lean) sb.AppendLine(Num.Inv, $"  Beton i varfër nën themele: {lean:0.00} m³");
        sb.AppendLine("Hekuri sipas diametrit:");
        foreach (var d in parts.SelectMany(q => q.Sched.Rows).Where(b => b.Total > 0).GroupBy(b => b.Dia).OrderBy(g => g.Key))
            sb.AppendLine($"  Ø{d.Key:0}: {d.Sum(b => b.TotalM):0} m, {d.Sum(b => b.Weight):0} kg");
        try
        {
            var plans = Vk.Core.Schedule.Cutting.Optimize(Vk.Core.Schedule.Quantities.Pieces(Vk.Core.Schedule.Quantities.All(p, Session.Rules)), Session.Rules.For(p.Info).StockLength);
            sb.AppendLine("Prerja nga shufrat 12 m (firo pas përdorimit të copave ≥ 1 m):");
            foreach (var c in plans.Where(c => c.Bars > 0)) sb.AppendLine(Num.Inv, $"  Ø{c.Dia:0}: {c.Bars} shufra, firo {c.ScrapPct(1000):0.0}%");
        }
        catch (Exception ex) { log.Add("KUJDES: plani i prerjes nuk doli: " + ex.Message); }
        foreach (var l in log) sb.AppendLine(l);
        return McpProtocol.Text(sb.ToString().TrimEnd());
    }

    // ================================================================= projekti, rregullat

    public static JsonObject SetProject(JsonObject a)
    {
        if (Session.Project is not { } p) return NeedProject();
        var f = JsonSerializer.Deserialize<ProjectFile>(JsonSerializer.Serialize(Session.Info, VkJson.Options), VkJson.Options) ?? new();
        int n = 0;
        foreach (var (name, _, _, set, _) in ProjectFile.Fields)
            if (a[name] is JsonValue v) { var s = v.ToString().Trim(); set(f, s.Length == 0 ? null : s); n++; }
        if (n > 0) Session.SaveInfo(f);
        return McpProtocol.Text(string.Join("\n", ProjectFile.Fields.Select(x => $"{x.Label}: {x.Model(p.Info)}")) + $"\nBetoni: {p.Info.Concrete}; çeliku: {p.Info.Steel}");
    }

    static JsonObject RulesJson() => (JsonObject)JsonNode.Parse(JsonSerializer.Serialize(Session.Rules, VkJson.Options))!;

    public static JsonObject GetRules(JsonObject a)
    {
        var all = RulesJson();
        if (McpProtocol.Str(a, "search") is { } s)
            foreach (var k in all.Select(x => x.Key).Where(k => !k.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList()) all.Remove(k);
        return McpProtocol.Text(all.ToJsonString(VkJson.Options));
    }

    /// <summary>Rregullat me ndryshimet e dhëna, ose gabimi (çelës i panjohur, vlerë që nuk lexohet). Asgjë nuk zbatohet këtu.</summary>
    public static (Urim? Rules, string Error) Patched(JsonObject a)
    {
        if (a["rules"] is not JsonObject patch || patch.Count == 0) return (null, "Jep rules si objekt JSON, p.sh. {\"class\":\"DCH\"}.");
        var cur = RulesJson();
        foreach (var kv in patch)
        {
            // "LapFactor" dhe "lapFactor" janë e njëjta fushë
            if (cur.Select(x => x.Key).FirstOrDefault(k => k.Equals(kv.Key, StringComparison.OrdinalIgnoreCase)) is not { } key)
            {
                var near = cur.Select(x => x.Key).Where(k => k.Contains(kv.Key, StringComparison.OrdinalIgnoreCase) || kv.Key.Contains(k, StringComparison.OrdinalIgnoreCase)).Take(6).ToList();
                return (null, $"Rregull i panjohur: {kv.Key}.{(near.Count > 0 ? " Të ngjashëm: " + string.Join(", ", near) + "." : "")} Emrat i jep get_rules.");
            }
            cur[key] = kv.Value?.DeepClone();
        }
        try { return (JsonSerializer.Deserialize<Urim>(cur.ToJsonString(), VkJson.Options) ?? throw new JsonException("bosh"), ""); }
        catch (JsonException ex) { return (null, $"Vlera nuk lexohet: {ex.Message}"); }
    }

    public static JsonObject SetRules(JsonObject a)
    {
        var (rules, err) = Patched(a);
        if (rules is null) return McpProtocol.Text(err, true);
        if (Session.Project is null) { Session.Rules = rules; return McpProtocol.Text("Rregullat u ndryshuan vetëm në këtë sesion (asnjë projekt i hapur)."); }
        Session.ApplyRules(rules);
        return McpProtocol.Text($"Rregullat u ruajtën {Session.SavedTo(Session.RulesPath ?? "")}" +
                                " dhe projekti u riarmua e u rikontrollua.\n" + Totals() + TakeLog());
    }

    public static JsonObject ReadLog(JsonObject a)
    {
        int n = Math.Clamp(McpProtocol.Int(a, "lines", 80), 1, 2000);
        if (!File.Exists(VkLog.Path)) return McpProtocol.Text("Log-u është bosh.");
        string[] lines;
        using (var fs = new FileStream(VkLog.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var sr = new StreamReader(fs)) lines = sr.ReadToEnd().Split('\n');
        return McpProtocol.Text(string.Join("\n", lines.TakeLast(n)));
    }
}
