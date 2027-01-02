using Vk.Core.Analysis;

namespace Vk.Core.Rules;

/// <summary>
/// Veprimi i këmbës së kolonës mbi themelin në një kombinim (kN, kNm): pjesa e ngarkesave me shenjë dhe ajo e tërmetit pa shenjë (…E).
/// N: shtypja pozitive. Mb &gt; 0 e zhvendos forcën drejt +b. Sb dhe Sh thonë sa rritet momenti për çdo metër nën këmbë: është zgjatja e
/// diagramës së vet kolonës, prandaj shenja del e saktë edhe pa ditur marrëveshjen e shenjave të prerjes.
/// </summary>
/// <param name="Service">Kombinim i shfrytëzimit: vetëm për tokën.</param>
public sealed record FootAct(string Combo, bool Seismic, bool Service, double N, double Mb, double Mh, double Sb, double Sh, double NE = 0, double MbE = 0, double MhE = 0, double SbE = 0, double ShE = 0)
{
    /// <summary>Shenja e Mh dhe Sh është e vërtetuar nga era; përndryshe provohen të dyja.</summary>
    public bool Sure { get; init; }
    public FootAct Swapped() => this with { Mb = Mh, Mh = Mb, Sb = Sh, Sh = Sb, MbE = MhE, MhE = MbE, SbE = ShE, ShE = SbE };
    /// <summary>Pjesa që i takon këtij themeli, kur kolona e qoshes ndahet mes disa prej tyre.</summary>
    public FootAct Part(double k) => k == 1 ? this : this with { N = N * k, Mb = Mb * k, Mh = Mh * k, Sb = Sb * k, Sh = Sh * k, NE = NE * k, MbE = MbE * k, MhE = MhE * k, SbE = SbE * k, ShE = ShE * k };
}

/// <summary>Një trup mbi themel me veprimet e këmbës së tij: kolonë (b sipas <paramref name="Angle"/>) ose copë muri (b përgjatë aksit).</summary>
/// <param name="At">Mesi i tij në plan (mm, koordinata të projektit).</param>
/// <param name="Column">Kolona: për γRd·Ω nga armimi i saj; null te muret, që e kanë gjithmonë themelin e përbashkët.</param>
public sealed record FootBody(P2 At, double Angle, List<FootAct> Acts, Element? Column = null)
{
    /// <summary>Gjatësia e copës së murit (mm) dhe muri i saj.</summary>
    public double Len { get; init; }
    public Element? Wall { get; init; }
    /// <summary>Momenti më i madh jashtë rrafshit të murit (kNm): nuk i jepet themelit, e mbajnë pllaka e dyshemesë ose trarët lidhës.</summary>
    public double Out { get; init; }
}

/// <summary>Një gjendje e plotë e themelit: N dhe momenti te fundi i tij për çdo kolonë (M.X e zhvendos forcën drejt +u, M.Y drejt +v).</summary>
/// <param name="Factor">Sa u rrit pjesa e tërmetit (γRd·Ω, EC8 4.4.2.6); 1 për kombinimet e tjera.</param>
public sealed record FootState(string Combo, bool Seismic, double[] N, P2[] M, double Factor)
{
    public double Sum { get; } = N.Sum();
    /// <summary>Prerja e të gjitha kolonave te këmba (kN), sipas u dhe v: ajo që e shtyn themelin anash.</summary>
    public P2 H { get; init; }
    /// <summary>Momenti i të gjitha kolonave rreth origjinës (kNm), me vendin e tyre në plan (mm).</summary>
    public P2 About(IReadOnlyList<P2> at) { double x = 0, y = 0; for (int i = 0; i < N.Length; i++) { x += N[i] * at[i].X / 1000 + M[i].X; y += N[i] * at[i].Y / 1000 + M[i].Y; } return new(x, y); }
}

/// <summary>Gjendjet e themelit nga veprimet e kolonave të tij: tërmeti me të gjitha shenjat, i rritur sipas projektimit me kapacitet.</summary>
public static class FootStates
{
    /// <summary>γRd·Ω e themelit të përbashkët (EC8 4.4.2.6(8)).</summary>
    public const double Common = 1.4;

    /// <summary>
    /// Gjendjet për hekurin dhe tokën (Last) dhe ato të shfrytëzimit (Serve); bosh kur ndonjë kolonë nuk i ka momentet nga analiza.
    /// </summary>
    /// <param name="at">Qendra e çdo kolone në koordinatat e themelit (mm).</param>
    /// <param name="depth">Nga këmba e kolonës deri te fundi i themelit (mm): aty prerja bëhet moment.</param>
    /// <param name="over">γRd·Ω e dhënë (radieri: i përbashkët edhe kur shihet një kolonë); null: sipas themelit.</param>
    public static (List<FootState> Last, List<FootState> Serve) Of(IReadOnlyList<Element> cols, IReadOnlyList<P2> at, P2 u, double depth, Urim r, double? over = null)
    {
        if (r.FootMoment == 0 || cols.Count == 0 || cols.Any(c => c.Req?.Feet is not { Count: > 0 })) return (new(), new());
        return Of(cols.Select(c => new FootBody(default, c.Angle, c.Req!.Feet!, c)).ToList(), at, u, depth, r, over);
    }

    /// <summary>E njëjta gjë për kolona dhe mure bashkë; veprimet e tyre duhet të kenë të njëjtën radhë kombinimesh.</summary>
    public static (List<FootState> Last, List<FootState> Serve) Of(IReadOnlyList<FootBody> cols, IReadOnlyList<P2> at, P2 u, double depth, Urim r, double? over = null)
    {
        var last = new List<FootState>(); var serve = new List<FootState>(); if (cols.Count == 0) return (last, serve);
        int n = cols.Count, m = cols.Min(c => c.Acts.Count); double h = depth / 1000; var mid = new P2(at.Average(q => q.X), at.Average(q => q.Y)); var v = u.Perp;
        var ax = cols.Select(c => { var b = new P2(Math.Cos(c.Angle), Math.Sin(c.Angle)); var p = b.Perp; return (Bu: b.Dot(u), Bv: b.Dot(v), Hu: p.Dot(u), Hv: p.Dot(v)); }).ToArray(); var cap = cols.Select(c => c.Column is { } k ? new FootHinge(k, r) : null).ToArray();
        for (int k = 0; k < m; k++)
        {
            var acts = cols.Select(c => c.Acts[k]).ToArray(); var a0 = acts[0]; var to = a0.Service ? serve : last;
            // shenja e momentit sipas h varet nga marrëveshja e MIDAS-it për boshtin z: kur era nuk e tregon, provohen të dyja
            foreach (int t in !acts.All(a => a.Sure) && acts.Any(a => Math.Abs(a.Mh + a.Sh * h) > 0.5) ? new[] { 1, -1 } : new[] { 1 })
            {
                P2 G(int i) { var a = acts[i]; double mb = a.Mb + a.Sb * h, mh = t * (a.Mh + a.Sh * h); return new(mb * ax[i].Bu + mh * ax[i].Hu, mb * ax[i].Bv + mh * ax[i].Hv); }
                P2 Side(int i) { var a = acts[i]; return new(a.Sb * ax[i].Bu + t * a.Sh * ax[i].Hu, a.Sb * ax[i].Bv + t * a.Sh * ax[i].Hv); } var gh = Enumerable.Range(0, n).Select(Side).Aggregate(new P2(0, 0), (x, y) => x + y);
                var gn = acts.Select(a => a.N).ToArray(); var gm = Enumerable.Range(0, n).Select(G).ToArray(); if (!a0.Seismic) { to.Add(new(a0.Combo, false, gn, gm, 1) { H = gh }); continue; }
                var f = acts.Select((a, i) => a.Service || r.SpectrumQ <= 1.5 ? 1 : over ?? (n > 1 ? Common : cap[i]?.Over(a) ?? Common)).ToArray();
                P2 E(int i) { var a = acts[i]; double mb = a.MbE + a.SbE * h, mh = a.MhE + a.ShE * h; return new P2(mb * Math.Abs(ax[i].Bu) + mh * Math.Abs(ax[i].Hu), mb * Math.Abs(ax[i].Bv) + mh * Math.Abs(ax[i].Hv)) * f[i]; }
                var em = Enumerable.Range(0, n).Select(E).ToArray(); var eh = Enumerable.Range(0, n).Select(i => new P2(acts[i].SbE * Math.Abs(ax[i].Bu) + acts[i].ShE * Math.Abs(ax[i].Hu), acts[i].SbE * Math.Abs(ax[i].Bv) + acts[i].ShE * Math.Abs(ax[i].Hv)) * f[i]).Aggregate(new P2(0, 0), (x, y) => x + y);
                foreach (int su in new[] { 1, -1 })
                    foreach (int sv in new[] { 1, -1 })
                        // N e tërmetit: të gjitha njësoj, ose si përmbysje – më shumë te kolonat nga anon momenti
                        for (int way = 0; way < (n > 1 ? 4 : 2); way++)
                        {
                            double Sn(int i) => way switch { 0 => 1, 1 => -1, 2 => su * Math.Sign(Math.Round(at[i].X - mid.X)), _ => sv * Math.Sign(Math.Round(at[i].Y - mid.Y)) };
                            to.Add(new(a0.Combo, true, gn.Select((x, i) => x + Sn(i) * f[i] * acts[i].NE).ToArray(), gm.Select((x, i) => new P2(x.X + su * em[i].X, x.Y + sv * em[i].Y)).ToArray(), f.Max()) { H = new(gh.X + su * eh.X, gh.Y + sv * eh.Y) });
                        }
            }
        }
        return (last, serve);
    }
}

/// <summary>Nyja plastike te këmba e kolonës: sa më shumë se analiza mund t'i japë ajo themelit (EC8 4.4.2.6(4)–(7)).</summary>
public sealed class FootHinge
{
    readonly Section _s; readonly List<(P2 At, double Dia)> _bars; readonly Urim _r; readonly Dictionary<(double, bool), double> _seen = new();

    public FootHinge(Element c, Urim r)
    {
        _s = Section.Of(c); _r = r.Of(c); double have = c.Rebar.Where(x => x.Shape is not ("stafe" or "C" or "kapak" or "rreth" or "spirale" or "tjeter")).Sum(x => Urim.Area(x.Dia) * Math.Max(1, x.Count));
        double area = Math.Max(have > 0 ? have : 1.1 * (c.Req?.AsLong ?? 0), 0.01 * _s.Area); _bars = Ring(_s, area, 55);
    }

    /// <summary>γRd·Ω me të cilën shumëzohet pjesa e tërmetit: Ω = MRd/MEd më i vogli i dy drejtimeve, jo mbi q.</summary>
    public double Over(FootAct a)
    {
        double q = Math.Max(1, _r.SpectrumQ), n = Math.Max(a.N + a.NE, 0), low = Math.Max(a.N - a.NE, 0), best = q;
        foreach (bool b in new[] { true, false }) { double e = b ? a.MbE : a.MhE, g = Math.Abs(b ? a.Mb : a.Mh); if (e + g < 1) continue; best = Math.Min(best, Math.Max(Rd(n, b), Rd(low, b)) / (e + g)); }
        return Math.Clamp((q <= 3 ? 1.0 : 1.2) * best, 1, q);
    }

    double Rd(double n, bool alongB)
    {
        n = Math.Round(n / 10) * 10; if (_seen.TryGetValue((n, alongB), out double m)) return m; return _seen[(n, alongB)] = Capacity.MRc(_s, _bars, n, alongB ? new P2(1, 0) : new P2(0, 1), _r);
    }

    /// <summary>Hekuri i kolonës i shpërndarë njëtrajtësisht pranë faqes: mjafton për MRd, pa pasur nevojë për vendin e çdo shufre.</summary>
    internal static List<(P2 At, double Dia)> Ring(Section s, double area, double deep)
    {
        var o = s.Outline; double len = 0; for (int i = 0; i < o.Count; i++) len += (o[(i + 1) % o.Count] - o[i]).Len; const int N = 24; double dia = Math.Sqrt(4 * area / N / Math.PI); var c = s.Center; var res = new List<(P2, double)>(); double step = len / N, next = step / 2, run = 0;
        for (int i = 0; i < o.Count; i++)
        {
            P2 a = o[i], e = o[(i + 1) % o.Count] - a; double l = e.Len; if (l < 1e-6) continue; var d = e / l; var inn = d.Perp; var probe = a + e / 2 + inn * 5; if (!Geo.Inside(o, probe)) inn *= -1;
            while (next < run + l && res.Count < N) { double x = Math.Clamp(next - run, Math.Min(deep, l / 2), Math.Max(l - deep, l / 2)); res.Add((a + d * x + inn * Math.Min(deep, Reach(s, c, a + d * x, inn)), dia)); next += step; } run += l;
        }
        return res;
    }
    static double Reach(Section s, P2 c, P2 at, P2 inn) => Math.Max(20, Math.Abs((c - at).Dot(inn)));
}
