using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Një armim për kolonat e njëjta: pas analizës çdo kolonë ka forcat e veta dhe do të merrte markën dhe fletën e vet. Kolonat me të njëjtat kate, seksione dhe
/// nyje armohen bashkë për kërkesën më të madhe të secilit kat, sa kohë hekuri i grupit nuk kalon <see cref="Urim.ColumnAlike"/> mbi shumën e kolonave të
/// armuara një nga një. Kontrolli i secilës mbetet me forcat e veta.
/// </summary>
static class ColumnTypes
{
    /// <summary>Armimi i përbashkët: shufrat e çdo kati, prerjet e projektimit nga të gjitha kolonat e tipit dhe kërkesa e bashkuar.</summary>
    internal sealed record Share(string Sections, SectionBars[] Bars, List<(double V, P2 U)>[] Shear, Requirement?[] Req, HashSet<string> Of)
    {
        /// <summary>Kolona ka ende seksionet për të cilat u bë armimi i përbashkët.</summary>
        public bool Fits(ColumnStack s) => Secs(s) == Sections;
    }

    static string Secs(ColumnStack s) => string.Join("|", s.Storeys.Select(t => $"{Num.K(t.Z0, 10)}:{Num.K(t.Z1, 10)}:{t.Sec.Key}{t.Concrete}"));

    /// <summary>Si doli kolona kur u armua vetë (mbushet nga <see cref="ColumnDetailer"/>).</summary>
    internal sealed record Own(ColumnStack S, SectionBars[] Bars);

    public static int Run(VkProject p, Urim r, List<Own> laid, Func<ColumnStack, SectionBars[], int, List<(double V, P2 U)>> shear, Action<ColumnStack, Share> lay)
    {
        p.ColumnShare.Clear(); if (r.ColumnAlike <= 0 || laid.Count < 2) return 0; int n = 0; double cover = p.Info.CoverColumn;
        var bad = Bad(p, r, laid.Select(o => o.S));
        foreach (var g in laid.Where(o => bad[Key(o.S)] == 0).GroupBy(o => Shape(p, o.S, r)).Where(g => g.Key.Length > 0 && g.Count() > 1))
        {
            var now = Columns.Stacks(p, r).ToDictionary(Key); var sign = g.ToDictionary(o => o, o => Columns.Signature(now[Key(o.S)]));
            var one = g.GroupBy(o => sign[o]).Select(k => (All: k.ToList(), Kg: Kg(k.First().S))).ToList(); if (one.Count < 2) continue;
            Share Join(List<Own> of)
            {
                var a = of[0].S; int m = a.Storeys.Count; var bars = new SectionBars[m];
                for (int i = m - 1; i >= 0; i--)
                {
                    double need = of.Max(o => o.Bars[i].As); var top = of.Where(o => o.Bars[i].As > need - 1).MinBy(o => o.Bars[i].Count)!.Bars[i];
                    bars[i] = i == m - 1 ? top : ColumnDetailer.SameSection(a.Storeys[i], a.Storeys[i + 1]) ? ColumnDetailer.Continue(a.Storeys[i].Sec, bars[i + 1], need, cover, r)
                            : ColumnDetailer.Under(a.Storeys[i], top, bars[i + 1], cover, r);
                }
                var req = Enumerable.Range(0, m).Select(i => Merge(of.Select(o => o.S.Storeys[i].Col.Req))).ToArray();
                return new(Secs(a), bars, Enumerable.Range(0, m).Select(i => of.SelectMany(o => shear(o.S, bars, i)).ToList()).ToArray(), req, of.Select(o => Key(o.S)).ToHashSet());
            }
            (Share Sh, double Kg)? Try(List<Own> of)
            {
                var s = of[0].S; var keep = Keep(p, s); var sh = Join(of); lay(s, sh); double kg = Kg(s); keep();
                return kg * of.Count <= of.Sum(o => Kg(o.S)) * (1 + r.ColumnAlike / 100) + 1e-6 ? (sh, kg) : null;
            }
            var types = new List<(List<Own> Of, Share? Sh)>();
            foreach (var o in one.OrderByDescending(o => o.Kg).ThenByDescending(o => o.All[0].S.Storeys[0].Col.Req?.NEd ?? 0))
                if (types.Count > 0 && Try(types[^1].Of.Concat(o.All).ToList()) is { } t) types[^1] = (types[^1].Of.Concat(o.All).ToList(), t.Sh);
                else types.Add((o.All, null));
            foreach (var (of, sh) in types)
            {
                if (sh is null) continue; var keep = of.Select(o => Keep(p, o.S)).ToList();
                foreach (var o in of) lay(o.S, sh);
                if (Bad(p, r, of.Select(o => o.S)).Values.Any(b => b > 0)) { keep.ForEach(k => k()); continue; }
                foreach (var o in of) p.ColumnShare[Key(o.S)] = sh; n += of.Count;
            }
        }
        return n;
    }

    /// <summary>Çelësi i kolonës: elementi i katit më të ulët.</summary>
    internal static string Key(ColumnStack s) => s.Storeys[0].Col.Id;

    static double Kg(ColumnStack s) => s.Storeys.SelectMany(t => t.Col.Rebar).Sum(x => Urim.KgPerM(x.Dia) * x.BarLength / 1000 * Math.Max(1, x.Count));

    /// <summary>Kontrollet që nuk kalojnë te çdo kolonë, me hekurin që ka tani.</summary>
    static Dictionary<string, int> Bad(VkProject p, Urim r, IEnumerable<ColumnStack> of)
    {
        var keys = of.Select(Key).ToHashSet();
        return Columns.Stacks(p, r).Where(s => keys.Contains(Key(s))).ToDictionary(Key, s => Enumerable.Range(0, s.Storeys.Count).Sum(i => Checks.Checker.Column(p, s, i, r).Lines.Count(l => !l.Ok)));
    }

    /// <summary>Gjeometria që duhet të jetë e njëjtë; bosh = kolona nuk grupohet (kapitel, konsol, e pjerrët, trarë në mes të lartësisë, spirale, çelik).</summary>
    static string Shape(VkProject p, ColumnStack s, Urim r)
    {
        if (s.Inclined || s.Storeys.Any(t => t.Capital is not null || t.Col.Corbels.Count > 0 || t.Mid.Count > 0 || t.Sec.Steel is not null || ColumnDetailer.IsSpiral(t, r))) return "";
        return $"{s.SupportKind}:{Num.K(s.FoundTop, 10)}:{Num.K(s.FoundBot, 10)}|" + string.Join("|", s.Storeys.Select(t => $"{Num.K(t.Z0, 10)}:{Num.K(t.Z1, 10)}:{Num.K(t.JointDepth, 10)}:{Num.K(t.SlabDepth, 10)}:{t.Sec.Key}{t.Concrete}:{Capacity.FourSided(p, s, t)}:{t.Col.Req is null}"));
    }

    static Requirement? Merge(IEnumerable<Requirement?> of)
    {
        var l = of.OfType<Requirement>().ToList(); if (l.Count == 0) return null; var f = l.SelectMany(q => q.Forces ?? new()).ToList();
        return new() { AsLong = l.Max(q => q.AsLong), AsShear = l.Max(q => q.AsShear), NEd = l.Max(q => q.NEd), NEdMin = l.Min(q => q.NEdMin != 0 ? q.NEdMin : q.NEd), NSls = l.Max(q => q.NSls), Source = l[0].Source, Forces = f.Count > 0 ? f : null };
    }

    /// <summary>Ruan armimin e kolonës; thirrja e kthen.</summary>
    static Action Keep(VkProject p, ColumnStack s)
    {
        var l = s.Storeys.Select(t => (t.Col, Bars: t.Col.Rebar.ToList(), Ch: p.Chosen.GetValueOrDefault(ColumnDetailer.Kind + ":" + t.Col.Id))).ToList();
        return () => { foreach (var (c, b, ch) in l) { c.Rebar.Clear(); c.Rebar.AddRange(b); if (ch is not null) p.Chosen[ColumnDetailer.Kind + ":" + c.Id] = ch; } };
    }
}
