using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Një zgjidhje me një klik për një gjetje të modelit analitik.</summary>
/// <param name="Main">Ajo që propozon programi; "Prano propozimet" zbaton vetëm këto.</param>
public sealed record PlanFix(string Text, string Tip, bool Main, IReadOnlyList<PlanOp> Ops);

/// <summary>
/// Hapi 4: çfarë mund të bëhet me një gjetje (<see cref="StructIssue"/>). Zgjidhja është ndryshim i zakonshëm i planit: ruhet, zbrapset me
/// Ctrl+Z dhe duket te lista. "Lëre kështu" dhe "Mos e dërgo" ruhen te <see cref="VkProject.Midas"/>.
/// </summary>
public static class PlanFixes
{
    /// <summary>Deri sa larg kërkohet mbështetja e re e një trari që nuk arrin askund (mm).</summary>
    const double Far = 3000;

    internal static void Apply(VkProject p, PlanOp op, PlanResult res)
    {
        if (op.Midas is not { } d) { res.Error = "nuk ka asnjë vendim"; return; }
        List<string> Set(IEnumerable<string> old, IEnumerable<string> add, IEnumerable<string>? off) => old.Concat(add).Distinct().Where(x => off?.Contains(x) != true).ToList(); var now = p.Midas ?? new();
        var off = d.Auto?.ToHashSet(); var put = (d.Nodes ?? new()).Select(m => m.Key).ToHashSet(); var nodes = (now.Nodes ?? new()).Where(m => off?.Contains("*") != true && off?.Contains(m.Key) != true && !put.Contains(m.Key)).Concat(d.Nodes ?? new()).ToList();
        var c = new MidasChoice { Skip = Set(now.Skip, d.Skip, d.Back), Ok = Set(now.Ok, d.Ok, d.Reopen), Nodes = nodes.Count > 0 ? nodes : null }; p.Midas = c.Skip.Count + c.Ok.Count + nodes.Count > 0 ? c : null; res.Changed.Add(""); res.Effects.Add(new PlanEffect("", "Modeli analitik", op.Text, ""));
    }

    static PlanOp Choice(string text, string level, MidasChoice c) => new() { Kind = PlanKinds.Midas, Midas = c, Level = level, Text = text };
    /// <summary>Elementi i lënë jashtë kthehet te modeli i MIDAS-it.</summary>
    public static PlanOp Back(PlanSession s, string id) => Choice($"{NameOf(s, id)}: shkon përsëri te MIDAS", "", new() { Back = new() { id } });
    public static PlanOp Reopen(PlanSession s, StructIssue i) => Choice($"{NameOf(s, i.Elems.FirstOrDefault() ?? "")}: vërejtja u rihap", "", new() { Reopen = new() { i.Key } });

    static string NameOf(PlanSession s, string id) => s.Live.Elements.FirstOrDefault(e => e.Id == id) is { } e ? s.Name(e) : id;

    /// <summary>Kati ku ndodhet gjetja.</summary>
    public static Level? LevelOf(VkProject p, StructIssue i) => i.At is { } q ? p.LevelsAt(q.XY).OrderBy(l => Math.Abs(l.Elev - q.Z)).FirstOrDefault() : null;

    public static List<PlanFix> For(PlanSession s, StructIssue i)
    {
        var res = new List<PlanFix>(); if (i.Kind == IssueKind.Solved || i.Elems.Count == 0) return res; var p = s.Live; var e = p.Elements.FirstOrDefault(x => x.Id == i.Elems[0]); if (e is null) return res;
        string name = s.Name(e), more = i.Elems.Count > 1 ? $" dhe {i.Elems.Count - 1} të tjera" : ""; var lv = LevelOf(p, i); string at = lv?.Name ?? "";
        void Accept(string text, string tip) => res.Add(new(text, tip, false, new[] { Choice($"{name}: {text.ToLowerInvariant()}", at, new() { Ok = new() { i.Key } }) }));
        void Skip() => res.Add(new("Mos e dërgo", "Mbetet te plani dhe te fletët, por nuk shkon te MIDAS; pesha e tij nuk numërohet atje", false, new[] { Choice($"{name}{more}: nuk shkon te MIDAS", at, new() { Skip = i.Elems.ToList() }) }));
        switch (i.Code)
        {
            case IssueCode.BeamEnd when lv is not null:
            {
                if (Reach(p, lv, e, i.End == 1) is { } to) res.Add(new($"Zgjate te {To(to.Host)}", $"{Num.F(to.V.Len / 10, "0.#")} cm deri te aksi i {(to.Host.Cat == Cat.Column ? "kolonës" : to.Host.Cat == Cat.Wall ? "murit" : "traut")}", true,
                    new[] { new PlanOp { Kind = PlanKinds.Stretch, Ids = new() { e.Id }, End = i.End + 1, Dx = Math.Round(to.V.X, 1), Dy = Math.Round(to.V.Y, 1), Alone = true, Level = at, Text = $"{name} skaji → {To(to.Host)}" } }));
                Accept("Lëre konsol", "Skaji mbetet i lirë"); break;
            }
            case IssueCode.ColumnAir: if (Below(s, e) is { } op) res.Add(new("Shto kolonën", $"E njëjta kolonë poshtë, {op.Z!.Count} {(op.Z.Count == 1 ? "kat" : "kate")}", true, new[] { op })); Skip(); break;
            case IssueCode.Loose or IssueCode.Tilts: Skip(); res.Add(new("Fshije", $"{name}{more} hiqet nga projekti", false, new[] { new PlanOp { Kind = PlanKinds.Delete, Ids = i.Elems.ToList(), Level = at, Text = $"− {name}{more}" } })); break;
            default: Accept("Lëre kështu", "Vërejtja pranohet"); if (i.Code is IssueCode.WallAir or IssueCode.NoMesh) Skip(); break;
        }
        return res;
        string To(Element h) => h.Cat == Cat.Column ? s.Name(h) : $"{(h.Cat == Cat.Wall ? "muri" : "trau")} {s.Name(h)}";
    }

    /// <summary>Zhvendosja e skajit deri te mbështetja më e afërt përpara tij.</summary>
    static (Element Host, P2 V)? Reach(VkProject p, Level lv, Element beam, bool end)
    {
        if (Analytic.Ahead(p, PlanLevel.Of(p, lv), beam.Id, end, Far) is not { } a) return null; var d = beam.P2.XY - beam.P1.XY; if (d.Len < 1) return null; var u = end ? d.Unit : d.Unit * -1; var q = end ? beam.P2.XY : beam.P1.XY; double l = (a.To - q).Dot(u); return l > 1 ? (a.Host, u * l) : null;
    }

    /// <summary>E njëjta kolonë nga këmba e saj poshtë, kat pas kati, deri te kolona, muri a trau që e mban ose te kati i fundit.</summary>
    static PlanOp? Below(PlanSession s, Element c)
    {
        var p = s.Live; var q = c.P1.XY; var zs = new List<double[]>(); double top = c.P1.Z; var foot = PlanEl.Outline(c);
        foreach (var l in p.LevelsAt(q).Where(l => l.Elev < c.P1.Z - 300).OrderByDescending(l => l.Elev))
        {
            zs.Add(new[] { l.Elev, top }); top = l.Elev;
            if (p.Elements.Any(o => o.Id != c.Id && o.Role.Length == 0 && (o.Cat == Cat.Column && Math.Abs(o.P2.Z - top) < 300 && o.P1.Z < top - 300 || o.Cat == Cat.Wall && Math.Min(o.P1.Z, o.P2.Z) < top - 300 && Beams.WallTop(p, o) > top - 300 || o.Cat == Cat.Beam && Math.Abs(Math.Max(o.P1.Z, o.P2.Z) - top) < 300) && Geo.Inside(PlanEl.Outline(o), q))) break;
        }
        if (zs.Count == 0) return null; bool round = c.Profile is { Kind: ShapeKind.Circle }; var shape = !round && c.Profile is { Outline.Count: > 2 } pr ? pr.Outline.ToList() : null;
        return new PlanOp { Kind = PlanKinds.AddColumn, New = s.NewIds(zs.Count), Z = zs, Poly = new() { q }, B = c.B, H = round ? 0 : c.H, Shape = shape, Angle = Math.Round(c.Angle * 180 / Math.PI, 4), Type = c.Type.Length > 0 ? c.Type : null, Level = p.LevelsAt(q).FirstOrDefault(l => Math.Abs(l.Elev - zs[^1][0]) < 1)?.Name ?? "", Text = $"+ kolonë nën {s.Name(c)}" };
    }

    /// <summary>Zgjidhjet kryesore të gjitha bashkë ("Prano propozimet"): një veprim, një ↶.</summary>
    public static List<PlanOp> Proposed(PlanSession s, IEnumerable<StructIssue> issues)
    {
        var ops = new List<PlanOp>(); var ids = new HashSet<string>();
        foreach (var f in issues.Select(i => For(s, i).FirstOrDefault(x => x.Main)).OfType<PlanFix>()) foreach (var o in f.Ops)
            {
                // id-të e reja zgjidhen për secilën më vete: këtu bëhen të ndryshme
                if (o.New is { } n) { var also = new HashSet<string>(ids); o.New = n.Select(_ => s.File.NextId(s.Live, also)).ToList(); foreach (var x in o.New) ids.Add(x); }
                o.With = ops.Count > 0; ops.Add(o);
            }
        return ops;
    }
}
