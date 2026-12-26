using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// Ndryshimi "ngarkesat" i planit (hapi 3): ngarkesa të reja, të ndryshuara dhe të hequra. Çdo ngarkesë vlen për një ose disa kate; ajo
/// ndjek katin e kopjuar, kullën e kopjuar dhe akset e zhvendosura, si elementet.
/// </summary>
public static class PlanLoads
{
    internal static void Apply(VkProject p, PlanOp op, PlanResult res)
    {
        var all = (p.Loads ?? new()).ToList(); var known = p.Levels.Select(l => l.Id).ToHashSet(); int put = 0;
        foreach (var l in op.Loads ?? new())
        {
            var c = l.Copy(); c.Levels = c.Levels.Where(known.Contains).Distinct().ToList(); if (c.Id.Length == 0 || c.Pts.Count == 0) continue;
            int i = all.FindIndex(x => x.Id == c.Id); if (c.Levels.Count == 0) { if (i >= 0) all.RemoveAt(i); continue; }
            if (i >= 0) all[i] = c; else all.Add(c); put++;
        }
        int gone = all.RemoveAll(l => op.Ids.Contains(l.Id));
        if (put == 0 && gone == 0) { res.Error = "ngarkesa nuk gjendet në model"; return; }
        p.Loads = all.Count > 0 ? all : null; res.Changed.Add("");
        res.Effects.Add(new PlanEffect("", "Ngarkesat", op.Text, ""));
    }

    /// <summary>Kati i ri merr ngarkesat e katit që përsërit; ato të kateve që nuk janë më bien.</summary>
    internal static void Follow(VkProject p, IReadOnlyList<(string New, string Like)>? add = null)
    {
        if (p.Loads is null) return;
        var known = p.Levels.Select(l => l.Id).ToHashSet(); var res = new List<LoadItem>();
        foreach (var l in p.Loads)
        {
            var lv = l.Levels.Concat((add ?? Array.Empty<(string, string)>()).Where(a => l.Levels.Contains(a.Like)).Select(a => a.New)).Where(known.Contains).Distinct().ToList(); if (lv.Count == 0) continue;
            if (lv.SequenceEqual(l.Levels)) { res.Add(l); continue; }
            var c = l.Copy(); c.Levels = lv; res.Add(c);
        }
        p.Loads = res.Count > 0 ? res : null;
    }

    internal static void Move(VkProject p, Func<P2, LoadItem, P2> f)
    {
        if (p.Loads is null) return;
        p.Loads = p.Loads.Select(l => { var c = l.Copy(); c.Pts = l.Pts.Select(q => f(q, l)).ToList(); return c; }).ToList();
    }

    /// <summary>Kulla e kopjuar i ka ngarkesat e origjinalit, të zhvendosura me të.</summary>
    internal static void Tower(VkProject p, IReadOnlySet<string> levels, Func<P2, P2> t, string tag)
    {
        if (p.Loads is null) return;
        p.Loads = p.Loads.Concat(p.Loads.Where(l => l.Levels.Any(levels.Contains)).Select(l =>
        {
            var c = l.Copy(); c.Id += tag; c.Levels = l.Levels.Where(levels.Contains).Select(x => x + tag).ToList(); c.Pts = l.Pts.Select(t).ToList(); return c;
        })).ToList();
    }

    // ------------------------------------------------------------------------------------------------ ndryshimet

    static string Kn(double v) => Num.F(v, "0.0#");
    /// <summary>"KATI 1", "KATI 1 → KATI 4", "3 kate".</summary>
    public static string LevelsText(VkProject p, IReadOnlyCollection<string> ids)
    {
        var l = p.Levels.Where(x => ids.Contains(x.Id)).OrderBy(x => x.Elev).ToList(); if (l.Count == 0) return ""; if (l.Count == 1) return l[0].Name;
        var ch = p.LevelsOf(l[0].Tower); int i = ch.FindIndex(x => x.Id == l[0].Id);
        return i >= 0 && l.All(x => x.Tower == l[0].Tower) && i + l.Count <= ch.Count && l.Select((x, k) => ch[i + k].Id == x.Id).All(b => b) ? $"{l[0].Name} → {l[^1].Name}" : $"{l.Count} kate";
    }

    /// <summary>
    /// Përdorimi dhe vlerat e disa fushave te katet <paramref name="levels"/>. Ngarkesa e mëparshme e së njëjtës fushë te ato kate
    /// zëvendësohet; te katet e tjera mbetet si ishte. <paramref name="use"/> bosh = kthehet te rregullat.
    /// </summary>
    public static PlanOp? SetFields(PlanSession s, IReadOnlyList<LoadField> fields, IReadOnlyList<string> levels, string use, double? g, double? q, string? name = null) => SetFields(s, fields, levels, _ => (use, g, q), name);

    public static PlanOp? SetFields(PlanSession s, IReadOnlyList<LoadField> fields, IReadOnlyList<string> levels, Func<LoadField, (string Use, double? G, double? Q)> set, string? name = null)
    {
        var op = new PlanOp { Kind = PlanKinds.Loads, Loads = new(), New = new() }; var ids = new Queue<string>(s.NewIds(fields.Count)); var p = s.Live;
        foreach (var f in fields)
        {
            LoadItem? keep = null; var (use, g, q) = set(f);
            foreach (var l in (p.Loads ?? new()).Where(l => l.Kind == LoadKinds.Field && l.Pts.Count > 0 && f.Area.Near(l.Pts[0], 150) && l.Levels.Any(levels.Contains)))
            {
                var rest = l.Levels.Except(levels).ToList();
                if (rest.Count > 0) { var c = l.Copy(); c.Levels = rest; op.Loads.Add(c); } else if (keep is null && use.Length > 0) keep = l; else op.Ids.Add(l.Id);
            }
            if (use.Length == 0) continue;
            var it = keep?.Copy() ?? new LoadItem { Id = ids.Dequeue(), Kind = LoadKinds.Field, Pts = new() { new P2(Math.Round(f.At.X), Math.Round(f.At.Y)) }, Name = f.Item?.Name ?? "" };
            if (keep is null) op.New.Add(it.Id); it.Levels = levels.ToList(); it.Use = use; it.G = g; it.Q = q; it.Name = name ?? it.Name; op.Loads.Add(it);
        }
        if (op.Loads.Count == 0 && op.Ids.Count == 0) return null;
        // një vlerë shkruhet vetëm kur është e njëjtë te të gjitha
        var v = fields.Select(set).ToList(); T? One<T>(IEnumerable<T> l) { var d = l.Distinct().Take(2).ToList(); return d.Count == 1 ? d[0] : default; }
        string what = fields.Count == 1 ? $"Fusha {fields[0].Where}" : $"{fields.Count} fusha", key = One(v.Select(x => x.Use)) ?? ""; var parts = new List<string>();
        if (key.Length > 0) parts.Add(Loads.Use(key).Short); if (One(v.Select(x => x.G)) is { } gg) parts.Add($"G2 {Kn(gg)}"); if (One(v.Select(x => (double?)(x.Q ?? (x.Use.Length > 0 ? Loads.Use(x.Use).Of(s.Rules) : null)))) is { } qq) parts.Add($"Q {Kn(qq)}");
        op.Text = v.All(x => x.Use.Length == 0) ? $"{what}: ngarkesa e rregullave" : $"{what}: {string.Join(", ", parts)} kN/m²";
        if (levels.Count > 1) op.Text += $" · {LevelsText(p, levels)}";
        if (op.New.Count == 0) op.New = null; return op;
    }

    /// <summary>Vijë, mur ndarës, pikë ose zonë e re.</summary>
    public static PlanOp Add(PlanSession s, LoadItem l)
    {
        var c = l.Copy(); c.Id = s.NewIds(1)[0]; c.Pts = c.Pts.Select(q => new P2(Math.Round(q.X, 1), Math.Round(q.Y, 1))).ToList();
        return new PlanOp { Kind = PlanKinds.Loads, Loads = new() { c }, New = new() { c.Id }, Text = "+ " + Text(s.Live, c, s.Rules) };
    }

    /// <summary>Disa ngarkesa të reja si një veprim i vetëm; bosh kur nuk ka asnjë.</summary>
    public static PlanOp? AddAll(PlanSession s, IReadOnlyList<LoadItem> l, string text)
    {
        if (l.Count == 0) return null; var ids = s.NewIds(l.Count); var c = l.Select((x, i) => { var y = x.Copy(); y.Id = ids[i]; y.Pts = y.Pts.Select(q => new P2(Math.Round(q.X, 1), Math.Round(q.Y, 1))).ToList(); return y; }).ToList();
        return new PlanOp { Kind = PlanKinds.Loads, Loads = c, New = ids.ToList(), Text = text };
    }

    public static PlanOp Edit(PlanSession s, IReadOnlyList<LoadItem> l) => new() { Kind = PlanKinds.Loads, Loads = l.Select(x => x.Copy()).ToList(), Text = l.Count == 1 ? Text(s.Live, l[0], s.Rules) : $"{l.Count} ngarkesa ndryshojnë" };

    public static PlanOp Remove(PlanSession s, IReadOnlyList<LoadItem> l) => new() { Kind = PlanKinds.Loads, Ids = l.Select(x => x.Id).ToList(), Text = l.Count == 1 ? "− " + Text(s.Live, l[0], s.Rules) : $"− {l.Count} ngarkesa" };

    /// <summary>Të gjitha ngarkesat e një kati vlejnë edhe te <paramref name="to"/> (tasti K); ato që ishin aty zëvendësohen.</summary>
    public static PlanOp? Spread(PlanSession s, string from, IReadOnlyList<string> to)
    {
        var p = s.Live; var dst = to.Where(t => t != from).ToHashSet(); var on = Loads.On(p, from).ToList(); if (on.Count == 0 || dst.Count == 0) return null;
        var op = new PlanOp { Kind = PlanKinds.Loads, Loads = new() };
        foreach (var l in p.Loads!)
        {
            bool mine = on.Contains(l); var lv = l.Levels.Except(mine ? Array.Empty<string>() : dst).ToList(); if (mine) lv = lv.Union(dst).ToList();
            if (lv.Count == 0) op.Ids.Add(l.Id); else if (!lv.SequenceEqual(l.Levels)) { var c = l.Copy(); c.Levels = p.Levels.Where(x => lv.Contains(x.Id)).OrderBy(x => x.Elev).Select(x => x.Id).ToList(); op.Loads.Add(c); }
        }
        if (op.Loads.Count == 0 && op.Ids.Count == 0) return null;
        op.Text = $"ngarkesat e {p.Levels.First(l => l.Id == from).Name} edhe te {(dst.Count == 1 ? p.Levels.First(l => dst.Contains(l.Id)).Name : $"{dst.Count} kate të tjera")}"; return op;
    }

    /// <summary>"mur 12 cm: 4.4 kN/m", "bojler 5 kN", "vijë 3.0 kN/m".</summary>
    public static string Text(VkProject p, LoadItem l, Urim r, Level? at = null)
    {
        var lv = at ?? p.Levels.FirstOrDefault(x => l.Levels.Contains(x.Id)) ?? new Level(); double g = Loads.G(p, lv, l, r); string v(double? q) => q is { } x && x > 0 ? $" + Q {Kn(x)}" : "";
        return l.Kind switch
        {
            LoadKinds.Wall => $"{(l.Name.Length > 0 ? l.Name : Loads.Wall(l.Use) is var w && w.Key is "kartongips" or "xham" ? w.Name.ToLowerInvariant() : $"mur {Num.Cm(l.T > 0 ? l.T : Loads.Wall(l.Use).T)} cm")}: {Kn(g)}{v(l.Q)} kN/m",
            LoadKinds.Line => $"{(l.Name.Length > 0 ? l.Name : "vijë")}: {Kn(g)}{v(l.Q)} kN/m",
            LoadKinds.Point => $"{(l.Name.Length > 0 ? l.Name : "pikë")}: {Kn(g)}{v(l.Q)} kN",
            _ => $"{(l.Name.Length > 0 ? l.Name : l.Kind == LoadKinds.Zone ? "zonë" : "fushë")}: {(l.G is { } a ? $"G2 {Kn(a)}, " : "")}Q {Kn(l.Q ?? Loads.Use(l.Use).Of(r))} kN/m²",
        };
    }
}
