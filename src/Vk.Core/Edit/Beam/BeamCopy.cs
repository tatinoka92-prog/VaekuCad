using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>
/// Një tra tjetër (me kopjet e tij të njëjta) ku mund të vihet armimi i traut të hapur: i njëjti numër hapësirash dhe konsolat në të njëjtin vend.
/// </summary>
public sealed record BeamTarget(IReadOnlyList<string> Keys, string Mark, string Where, string Levels, string Section, double Length, bool Hand)
{
    /// <summary>Seksioni i çdo hapësire është si te trau i hapur.</summary>
    public bool SameSection { get; init; }
}

/// <summary>Si del kontrolli i një trau me armimin e kopjuar: statusi dhe kontrolli i parë që nuk plotësohet.</summary>
public sealed record BeamTry(Status Status, string Why, int Bad);

public sealed partial class BeamBench
{
    /// <summary>
    /// "Kopjo armimin te…": trarët e tjerë që marrin armimin e këtij kur ruhet. Kopja është e plotë (shufrat dhe stafat e të gjitha segmenteve, edhe ato
    /// që i ka zgjedhur programi) dhe pas ruajtjes çdo tra ndryshohet më vete.
    /// </summary>
    public IReadOnlyList<string> Also { get; private set; } = Array.Empty<string>();

    (List<BeamLine> Lines, VkProject P)? _others; readonly Dictionary<string, BeamTry> _tries = new(); int _triesFor = -1;
    /// <summary>Kopja e projektit ku provohen trarët e tjerë: modeli i hapur mbetet siç është.</summary>
    (List<BeamLine> Lines, VkProject P) Rest()
    {
        if (_others is { } o) return o; var p = RebarEditor.Clone(P, chosen: true); var l = Beams.Lines(p); Beams.Group(l); _others = (l, p); return (l, p);
    }

    /// <summary>Trarët ku vihet ky armim, së pari ata me të njëjtin seksion; <c>Others</c> = sa të tjerë nuk e marrin dot (hapësira të tjera, hekur nga Revit).</summary>
    public (List<BeamTarget> Fit, int Others) Targets()
    {
        var (lines, p) = Rest(); var res = new List<BeamTarget>(); int rest = 0; bool Cant(int i) => Ln.Spans[i].Cantilever;
        foreach (var g in lines.Where(l => l.Spans.Count > 0 && !Copies.Contains(BeamDetailer.Key(l))).GroupBy(l => l.Mark.Length > 0 ? l.Mark : BeamDetailer.Key(l)))
        {
            var fit = g.Where(l => l.Spans.Count == Ln.Spans.Count && l.Rebar.All(x => x.Origin == "auto" || BeamHand.Own(x)) && l.Spans.All(s => s.Cantilever == Cant(s.I))).ToList(); rest += g.Count() - fit.Count; if (fit.Count == 0) continue;
            var a = fit[0]; var keys = fit.Select(BeamDetailer.Key).ToList();
            res.Add(new BeamTarget(keys, a.Mark, string.Join("; ", fit.Select(l => l.Where).Distinct().Take(3)) + (fit.Select(l => l.Where).Distinct().Count() > 3 ? "…" : ""), string.Join(", ", fit.Select(l => l.Level).Distinct()),
                string.Join(" / ", a.Spans.Select(s => $"{Num.Cm(s.B)}x{Num.Cm(s.H)}").Distinct()), a.Spans.Sum(s => s.Face1 - s.Face0), p.Manual.Beams.Any(b => !b.Empty && keys.Contains(b.Key)))
            { SameSection = a.Spans.All(s => Math.Abs(s.B - Ln.Spans[s.I].B) < 1 && Math.Abs(s.H - Ln.Spans[s.I].H) < 1) });
        }
        return (res.OrderByDescending(t => t.SameSection).ThenBy(t => t.Mark, NaturalComparer.Instance).ToList(), rest);
    }

    /// <summary>Armimi i traut si duket tani, i plotë: edhe shufrat dhe stafat që nuk janë prekur me dorë.</summary>
    public HandBeam Whole()
    {
        var c = _hand.Copy(); c.Bars ??= _bars.Select(b => b.Copy()).ToList(); foreach (var sp in Ln.Spans) if (c.Of(sp.I) is null) c.Stirrups.Add(BeamHand.SnapStirrups(Ln, sp, Cover, _r)); return c;
    }

    /// <summary>Armimi për traun <paramref name="key"/>; kuotat mbeten ato të tij.</summary>
    HandBeam For(string key, string label) { var c = Whole(); c.Key = key; c.Label = label; c.Notes.Clear(); if (P.Manual.Beams.LastOrDefault(b => b.Key == key) is { } was) c.Notes.AddRange(was.Notes.Select(n => n.Copy())); return c; }

    /// <summary>Kontrolli i traut <paramref name="t"/> me këtë armim (nga kopjet e tij, ajo që del më keq).</summary>
    public BeamTry TryOn(BeamTarget t)
    {
        if (_triesFor != Version) { _tries.Clear(); _triesFor = Version; } if (_tries.TryGetValue(t.Keys[0], out var had)) return had;
        var (lines, p) = Rest(); BeamTry? worst = null;
        foreach (var ln in lines.Where(l => t.Keys.Contains(BeamDetailer.Key(l))))
        {
            var was = ln.Elements.Select(e => (E: e, R: e.Rebar.ToList())).ToList(); BeamTry one;
            try
            {
                BeamHand.Put(p, ln, For(BeamDetailer.Key(ln), ""), _r); var ck = ln.Spans.Select(s => Checker.BeamSpan(p, ln, s, _r)).ToList(); var bad = ck.SelectMany(c => c.Lines).Where(l => !l.Ok).ToList();
                one = new BeamTry(ck.Any(c => c.Status == Status.Fail) ? Status.Fail : ck.Any(c => c.Status == Status.NoRebar) ? Status.NoRebar : Status.Ok, bad.Count > 0 ? $"{bad[0].Name}: {bad[0].Value}{(bad[0].Limit.Length > 0 ? $" ({bad[0].Limit})" : "")}" : "", bad.Count);
            }
            finally { foreach (var (e, r) in was) { e.Rebar.Clear(); e.Rebar.AddRange(r); } }
            if (worst is null || one.Bad > worst.Bad) worst = one;
        }
        return _tries[t.Keys[0]] = worst ?? new BeamTry(Status.NoRebar, "", 0);
    }

    /// <summary>Zgjedh trarët që marrin këtë armim kur ruhet; asnjë = kopjimi hiqet.</summary>
    public void CopyTo(IEnumerable<BeamTarget> to)
    {
        if (Locked.Length > 0) { Message = Locked; Changed?.Invoke(); return; }
        var l = to.ToList(); var marks = string.Join(", ", l.Take(6).Select(t => t.Mark)) + (l.Count > 6 ? "…" : ""); bool had = Also.Count > 0; Also = l.SelectMany(t => t.Keys).Distinct().ToList(); _labels.Clear(); foreach (var t in l) foreach (var k in t.Keys) _labels[k] = $"{t.Mark} · {t.Where} · {t.Levels}";
        if (Also.Count == 0 && !had) return; Dirty = true; Message = Also.Count == 0 ? "Kopjimi te trarët e tjerë u hoq" : $"Armimi i {Mark} kopjohet te {marks} ({Also.Count} {(Also.Count == 1 ? "tra" : "trarë")}) me \"Ruaj ndryshimet\""; Changed?.Invoke();
    }
    readonly Dictionary<string, string> _labels = new();
}
