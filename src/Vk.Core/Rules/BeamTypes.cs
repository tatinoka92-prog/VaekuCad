using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Një armim për trarët e njëjtë: pas analizës çdo kat ka forcat e veta dhe trau i njëjtë do të dilte ndryshe në çdo kat (një markë dhe një fletë për secilin).
/// Trarët me të njëjtën gjeometri dhe të njëjtat akse mbështetjeje armohen bashkë për mbështjellësen e kërkesave të tyre, sa kohë hekuri i grupit nuk kalon
/// <see cref="Urim.BeamAlike"/> mbi shumën e trarëve të armuar një nga një. Kontrolli i secilit mbetet me forcat e veta.
/// </summary>
static class BeamTypes
{
    /// <summary>Trarët që u armuan njësoj pa grupim: hekuri i njërit (kg), shufra kryesore më e hollë dhe kuota.</summary>
    sealed record Own(List<BeamLine> Lines, double Kg, int Thin, double Z);

    /// <summary>Kthen sa trarë morën armimin e përbashkët. <paramref name="lay"/> armon linjën dhe kthen peshën e kontrolleve që nuk kalojnë.</summary>
    public static int Run(VkProject p, List<BeamLine> laid, Dictionary<BeamLine, int> bad, Urim r, Func<BeamLine, int> lay)
    {
        p.BeamKin.Clear(); if (r.BeamAlike <= 0) return 0;
        // jashtë grupimit: trau me vlera ose hekur me dorë, ai që nuk kalon (duhet ndryshuar seksioni), ai që mban kolonë ose mur dhe trarët e themelit
        var free = laid.Where(l => bad.GetValueOrDefault(l) == 0 && l.Planted.Count == 0 && !Beams.Flips(l) && p.Manual.Get(BeamDetailer.Kind, BeamDetailer.Key(l)).Count == 0 && l.Rebar.All(x => x.Origin == "auto"));
        // grupet nuk kanë trarë të përbashkët: llogariten njëkohësisht, tipat regjistrohen pastaj me radhë
        var groups = free.GroupBy(Shape).Where(g => g.Count() > 1).Select(g => g.ToList()).ToList(); var kin = new List<(string Key, List<string> Ids)>[groups.Count];
        Parallel.For(0, groups.Count, i => kin[i] = Group(groups[i]));
        foreach (var (key, ids) in kin.SelectMany(k => k)) p.BeamKin[key] = ids;
        return kin.Sum(k => k.Count);

        List<(string, List<string>)> Group(List<BeamLine> g)
        {
            var done = new List<(string, List<string>)>();
            var one = g.GroupBy(Beams.Key).Select(k => new Own(k.ToList(), Kg(k.First()), Thin(k.First()), k.Max(l => l.Z))).ToList(); if (one.Count < 2) return done;
            var memo = new Dictionary<string, double?>();
            // kg për tra me armimin e përbashkët; null = nuk kalon, i hollon shufrat (nyja më e ngushtë) ose shton më shumë hekur se sa lejohet
            double? Try(List<Own> of)
            {
                var lines = of.SelectMany(o => o.Lines).ToList(); double most = of.Sum(o => o.Kg * o.Lines.Count) * (1 + r.BeamAlike / 100) + 1e-6;
                // armimi i përbashkët nuk del më i lehtë se ai i trarit më të ngarkuar: kur as ky nuk lejohet, nuk provohet fare
                if (of.Max(o => o.Kg) * 0.98 * lines.Count > most) return null;
                string id = string.Join(' ', lines.Select(BeamDetailer.Key).Order()); if (memo.TryGetValue(id, out var was)) return was;
                var ln = lines[0]; var keep = Keep(p, ln); Join(ln, lines); int b = lay(ln), thin = Thin(ln); double kg = Kg(ln); keep();
                return memo[id] = b == 0 && thin >= of.Max(o => o.Thin) && kg * lines.Count <= most ? kg : null;
            }
            // dy renditje: sipas hekurit dhe sipas katit; mbetet ajo me më pak tipa, pastaj me më pak hekur
            (List<List<Own>> Types, double Kg) Split(IEnumerable<Own> order)
            {
                var res = new List<List<Own>>(); double sum = 0; double last = 0;
                foreach (var o in order)
                {
                    if (res.Count > 0 && Try(res[^1].Append(o).ToList()) is { } kg) { sum += kg * (res[^1].Sum(x => x.Lines.Count) + o.Lines.Count) - last; last = kg * (res[^1].Sum(x => x.Lines.Count) + o.Lines.Count); res[^1].Add(o); continue; }
                    res.Add(new() { o }); last = o.Kg * o.Lines.Count; sum += last;
                }
                return (res, sum);
            }
            var best = new[] { Split(one.OrderByDescending(o => o.Kg).ThenByDescending(o => o.Z)), Split(one.OrderByDescending(o => o.Z).ThenByDescending(o => o.Kg)) }.OrderBy(x => x.Types.Count).ThenBy(x => Math.Round(x.Kg)).First();
            foreach (var t in best.Types.Where(t => t.Count > 1))
            {
                var lines = t.SelectMany(o => o.Lines).ToList(); var ids = lines.Select(BeamDetailer.Key).ToList();
                foreach (var ln in lines) { var keep = Keep(p, ln); Join(ln, lines); if (lay(ln) > 0) { keep(); continue; } done.Add((BeamDetailer.Key(ln), ids)); }
            }
            return done;
        }
    }

    /// <summary>Armimi i një linje të vetme (redaktori): merr përsëri mbështjellësen e tipit të vet.</summary>
    public static void Again(VkProject p, BeamLine ln, List<BeamLine> all)
    {
        if (!p.BeamKin.TryGetValue(BeamDetailer.Key(ln), out var ids)) return; var set = ids.ToHashSet(); var lines = all.Where(l => set.Contains(BeamDetailer.Key(l)) && Shape(l) == Shape(ln)).ToList(); if (lines.Count > 1) Join(ln, lines);
    }

    static double Kg(BeamLine ln) => ln.Rebar.Sum(x => Urim.KgPerM(x.Dia) * x.BarLength / 1000 * Math.Max(1, x.Count));

    static int Thin(BeamLine ln) => (int)ln.Rebar.Where(x => x.Part is BeamPart.TopCont or BeamPart.BotCont or BeamPart.TopExtra).Select(x => x.Dia).DefaultIfEmpty(0).Min();

    /// <summary>Gjeometria me atë që e ndan tipin: trarët që mbështeten mbi të dhe nga vijnë kërkesat (forca, As, vlerësim).</summary>
    static string Shape(BeamLine l) => Beams.ShapeKey(l) + "|" + string.Join(";", l.Carried.Select(c => $"{Num.K(c.S, 10)}:{Num.K(c.B, 10)}").Order(StringComparer.Ordinal))
                                       + "|" + string.Join(";", l.Spans.Select(s => $"{s.Req.Known}{s.Req.Est}{s.Req.F is null}{s.El.Ground is null}"));

    /// <summary>Kërkesat e linjës bëhen mbështjellësja e trarëve të tipit.</summary>
    static void Join(BeamLine ln, List<BeamLine> lines)
    {
        ln.Kin = lines;
        for (int i = 0; i < ln.Spans.Count; i++)
        {
            var q = lines.Select(l => l.Own.TryGetValue(l.Spans[i], out var o) ? o : l.Spans[i].Req).ToList(); ln.Own.TryAdd(ln.Spans[i], ln.Spans[i].Req); if (!q[0].Known) continue;
            double M(Func<SpanReq, double> of) => q.Max(of); double V(Func<SpanForce, double> of) => q.Max(x => of(x.F!));
            ln.Spans[i].Req = new SpanReq(M(x => x.TopI), M(x => x.TopM), M(x => x.TopJ), M(x => x.BotI), M(x => x.BotM), M(x => x.BotJ), M(x => x.Shear), true)
            {
                Est = q[0].Est,
                F = q[0].F is null ? null : new SpanForce(V(f => f.VI), V(f => f.VM), V(f => f.VJ), V(f => f.GI), V(f => f.GM), V(f => f.GJ), V(f => f.MTop), V(f => f.MBot), V(f => f.T), q.Any(x => x.F!.Quake)),
            };
        }
    }

    /// <summary>Ruan armimin dhe kërkesat e linjës; thirrja i kthen.</summary>
    static Action Keep(VkProject p, BeamLine ln)
    {
        var bars = ln.Elements.Select(e => (e, L: e.Rebar.ToList())).ToList(); var req = ln.Spans.Select(s => s.Req).ToList(); var kin = ln.Kin; string key = BeamDetailer.Kind + ":" + BeamDetailer.Key(ln); var ch = p.Chosen.GetValueOrDefault(key);
        return () =>
        {
            foreach (var (e, l) in bars) { e.Rebar.Clear(); e.Rebar.AddRange(l); } for (int i = 0; i < req.Count; i++) ln.Spans[i].Req = req[i]; ln.Kin = kin; if (ch is not null) p.Chosen[key] = ch;
        };
    }
}
