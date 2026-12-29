using Vk.Core.Analysis;
using Vk.Core.Checks;

namespace Vk.Core.Rules;

/// <summary>Muri ose trau që e mban krahun (ose pushimin) anash. <see cref="Assumed"/>: nuk është në model, armimi e supozon.</summary>
public sealed record SideHold(string Name, double T, bool Wall, bool Assumed);

/// <summary>Pushimi i një shkalle konsol ose tërthore: skema, momentet dhe rrjeta.</summary>
public sealed class LandingForm
{
    public StairPlate L { get; init; } = new();
    /// <summary>Mesi i skajit nga krahu, drejtimi përtej krahut dhe skajet anësore (w) në boshtet e krahut.</summary>
    public P2 O { get; init; }
    public P2 U { get; init; }
    public bool Low { get; init; }
    public double W0 { get; init; }
    public double W1 { get; init; }
    public string Scheme { get; set; } = "";
    public double Span { get; set; }
    public double M { get; set; }
    /// <summary>Brezi i fshehur te skaji i lirë: gjerësia, momenti i konsolit dhe vendi i mbështetjes (w).</summary>
    public (double Width, double M, double At, int N, double Dia)? Band { get; set; }
    public SideHold? Left { get; set; }
    public SideHold? Right { get; set; }
}

/// <summary>Krahu konsol, sharrë ose tërthor: skema, forcat, shufrat në vendin e tyre dhe kontrollet.</summary>
public sealed class FormDesign
{
    public StairFlight F { get; init; } = new();
    public StairForm Form => F.Form;
    public string Mark => F.Mark;
    public string Level => F.Level;
    public string LevelTo { get; init; } = "";
    public string Concrete { get; init; } = "";
    public double Cover { get; init; }
    /// <summary>Vetëm pushimi i shkallës: te konsoli dhe te tërthorja ai ka skemën e vet dhe është tip më vete.</summary>
    public bool IsLanding { get; init; }
    /// <summary>Krahu i sati është në kat (1, 2…); tipi mund të vlejë për disa.</summary>
    public List<int> Parts { get; } = new();
    public List<string> Levels { get; } = new();
    public List<string> Ids { get; } = new();
    public List<string> Flights { get; } = new();
    public List<StairFlight> All { get; } = new();
    public IReadOnlyList<string> Floors => Levels.Distinct().ToList();
    public int Same { get; set; } = 1;
    public string At { get; set; } = "";
    public string Key { get; set; } = "";
    /// <summary>Mbështetjet anash: majtas dhe djathtas në drejtimin e ngjitjes (null = skaj i lirë).</summary>
    public SideHold? Left { get; set; }
    public SideHold? Right { get; set; }
    public double PFlight { get; set; }
    public double PLanding { get; set; }
    /// <summary>Hapësira e llogaritjes (mm): te konsoli dalja, te tërthorja drita mes mureve, te sharra krahu me pushimet.</summary>
    public double L { get; set; }
    /// <summary>Momentet (kNm/m; te konsoli kNm për shkelës) dhe prerja.</summary>
    public double MSpan { get; set; }
    public double MSup { get; set; }
    public double VEd { get; set; }
    public double VRdc { get; set; }
    public double TEd { get; set; }
    public double D { get; set; }
    public double Sag { get; set; }
    public double SagLimit { get; set; }
    public double Hertz { get; set; }
    public double AsReqB { get; set; }
    public double AsReqT { get; set; }
    public double AsReqD { get; set; }
    /// <summary>Hekuri i vënë: te konsoli NB/NT shufra për shkelës; te format e tjera Ø/hap.</summary>
    public int NB { get; set; }
    public int NT { get; set; }
    public double DiaB { get; set; }
    public double SB { get; set; }
    public double DiaT { get; set; }
    public double ST { get; set; }
    public double DiaD { get; set; }
    public double SD { get; set; }
    public double AsProvB { get; set; }
    public double AsProvT { get; set; }
    public double AsProvD { get; set; }
    /// <summary>Këmba e shufrës konsol në mur dhe pjesa e saj horizontale; te tërthorja krahët e U-së në pllakë.</summary>
    public double Embed { get; set; }
    public double Hook { get; set; }
    public double Leg { get; set; }
    public bool Manual { get; set; }
    public bool MonoLo { get; set; }
    public bool MonoHi { get; set; }
    /// <summary>Tërthorja: shufrat përgjatë ecjes me gjunjët e tyre, si te krahu monolit.</summary>
    public FlightDesign? Line { get; set; }
    public List<CurveSet> Sets { get; } = new();
    public LandingForm? Landing { get; set; }
    /// <summary>Vendet e tipit në model: elementi dhe krahu që jep boshtet e tij.</summary>
    public List<(string Id, StairFlight F)> Places { get; } = new();
    /// <summary>E njëjta pikë te një vend tjetër i tipit (3D: katet e njëjta).</summary>
    public P3 Move(P3 q, StairFlight to) { var v = q.XY - F.From; double s = v.Dot(F.Dir), w = v.Dot(F.Dir.Perp) - (F.W0 + F.W1) / 2 + (to.W0 + to.W1) / 2; var o = to.From + to.Dir * s + to.Dir.Perp * w; return new(o.X, o.Y, q.Z - F.Z0 + to.Z0); }
    /// <summary>Pushimet ku mbështetet krahu, për vizatimin.</summary>
    public IEnumerable<StairPlate> Around => new[] { F.Lower, F.Upper }.Where(x => x.Landing);
    public List<CheckLine> Checks { get; } = new();
    public List<string> Warnings { get; } = new();
    public double TNeed { get; set; }
    public bool Fail => Checks.Any(c => !c.Ok);
    public string Why => string.Join(", ", Checks.Where(c => !c.Ok).Select(c => c.Name.Split(" (")[0]));
    public IEnumerable<PitBar> Bars => Sets.Select(s => s.Bar);
    public double Weight => Bars.Sum(b => b.Weight) * Same;
    public string Part => IsLanding ? "pushimi" : "krahu " + string.Join(", ", Parts.Distinct().OrderBy(x => x));
    public string Title => $"{Mark} {Part} {Level}" + (At.Length > 0 ? $" ({At})" : "");
    /// <summary>Pika e modelit nga vendi përgjatë ecjes s, larg vijës së ecjes w (majtas +) dhe lartësia nga nisja e krahut z.</summary>
    public P3 P(double s, double w, double z) { var q = F.From + F.Dir * s + F.Dir.Perp * w; return new(q.X, q.Y, F.Z0 + z); }
    /// <summary>Ana ku konsolet futen në mur: +1 majtas (faqja W1), −1 djathtas (faqja W0).</summary>
    public int Side => Left is not null ? 1 : -1;
}

/// <summary>
/// Armimi i shkallëve me skemë tjetër nga krahu monolit (docs/SHKALLET_MODELET.md §6, §7, §12):
/// - konsol: çdo shkelës del vetë nga muri; ngarkesa e shpërndarë ose Qk në majë, cila është më e keqe; shufrat sipër me këmbë poshtë në mur,
///   dy shufra poshtë dhe stafa të mbyllura; muri kontrollohet për momentin jashtë planit;
/// - sharrë: pllaka e palosur; momenti si te krahu në vijë, por seksioni është vetë trashësia; çdo shkelës dhe çdo ngritës ka stafa të mbyllura
///   që kryqëzohen te qoshet mbi shufra tërthore; ulja me shkelësit dhe ngritësit bashkë;
/// - tërthore: pllaka punon mes dy mureve (trarëve) anësorë; kryesoret tërthore poshtë, shufra U nga muri me krahët në të dy faqet.
/// Pushimi i shkallëve konsol dhe tërthore ka skemën e vet (mes mureve anësore, ose me brez të fshehur te skaji i lirë).
/// </summary>
public static class StairOther
{
    public static bool Is(StairForm f) => f is StairForm.Konsol or StairForm.Sharre or StairForm.Terthore;

    /// <summary>Forma lexohet: krah i drejtë me shkelës normalë; sharra vetëm kur pllaka është më e hollë se shkelësi.</summary>
    static bool Reads(StairFlight f) => f.N >= 3 && f.G >= 150 && f.B >= 500 && f.R > 50 && (f.Form != StairForm.Sharre || f.T < f.G - 20);

    public static List<StairFlight> Flights(VkProject p, Urim r) => StairDesign.Flights(p, r).Where(f => Is(f.Form) && Reads(f)).ToList();

    /// <summary>
    /// Ku e çon krahu konsol ose tërthor ngarkesën te modeli i analizës: një pikë për çdo shkelës te boshti i murit (traut) që e mban
    /// anash. Krahu pa mur anash nuk del këtu: ngarkesa e tij shkon te dy skajet, si te krahu i zakonshëm.
    /// </summary>
    public static Dictionary<string, List<P3>> Roots(VkProject p, Urim r)
    {
        var o = new Dictionary<string, List<P3>>(); if (!p.Of(Cat.Stair).Any(e => StairForms.Of(e) is StairForm.Konsol or StairForm.Terthore)) return o; var held = new Holds(p);
        foreach (var f in Flights(p, r).Where(f => f.Form != StairForm.Sharre))
        {
            var (left, right) = Sides(f, held); if (f.Form == StairForm.Konsol) (left, right) = One(left, right); var at = new List<P3>();
            foreach (var (h, w) in new[] { (left, f.W1 + (left?.T ?? 0) / 2), (right, f.W0 - (right?.T ?? 0) / 2) }) if (h is not null) for (int i = 0; i < f.N - 1; i++)
                    {
                        var q = f.From + f.Dir * ((i + 0.5) * f.G) + f.Dir.Perp * w; at.Add(new(q.X, q.Y, f.Z0 + (i + 1) * f.R));
                    }
            if (at.Count > 0) o[f.Id] = at;
        }
        return o;
    }

    /// <summary>Muret (trarët) që e prekin krahun përgjatë, majtas dhe djathtas në ngjitje.</summary>
    static (SideHold? Left, SideHold? Right) Sides(StairFlight f, Holds held)
    {
        P2 A(double w) => f.From + f.Dir.Perp * w; var len = f.Dir * f.Lh; return (held.Along(A(f.W1), A(f.W1) + len, f.Z0 + f.R, f.Z1), held.Along(A(f.W0), A(f.W0) + len, f.Z0 + f.R, f.Z1));
    }
    /// <summary>Konsoli futet te një mur i vetëm: kur ka nga të dy anët, te i majti, ose te muri kur ana tjetër është tra.</summary>
    static (SideHold? Left, SideHold? Right) One(SideHold? l, SideHold? r) => l is null || r is null ? (l, r) : r.Wall && !l.Wall ? (null, r) : (l, null);

    public static FormDesign? Find(IEnumerable<FormDesign> l, string id) => l.FirstOrDefault(c => c.Ids.Contains(id));

    /// <summary>Si quhet krahu te kontrolli dhe te lista: "krahu 1 konsol".</summary>
    public static string Kind(FormDesign c) => c.IsLanding ? c.Part : $"{c.Part} {StairForms.Short(c.Form)}";

    public static Dictionary<string, string> Chosen(FormDesign c) => c.Form switch
    {
        StairForm.Konsol => new() { ["sipër"] = $"{c.NT}Ø{c.DiaT:0}", ["kryesoret"] = $"{c.NB}Ø{c.DiaB:0}", ["shpërndarëse"] = $"Ø{c.DiaD:0}/{Num.Cm5(c.SD)}" },
        StairForm.Sharre => new() { ["kryesoret"] = $"Ø{c.DiaB:0}/{Num.Cm5(c.SB)}", ["shpërndarëse"] = $"Ø{c.DiaD:0}" },
        _ => new() { ["kryesoret"] = $"Ø{c.DiaB:0}/{Num.Cm5(c.SB)}", ["sipër"] = $"Ø{c.DiaT:0}/{Num.Cm5(c.ST)}", ["shpërndarëse"] = $"Ø{c.DiaD:0}/{Num.Cm5(c.SD)}" },
    };

    /// <summary>Përmasat me pak fjalë: "konsol · t=16 · b=120" ose "18 cm · 140×265" për pushimin.</summary>
    public static string Size(FormDesign c) => c.IsLanding ? $"pushimi · t={Num.Cm(c.Landing!.L.T)} · {Num.Cm(c.Landing.L.Depth)}×{Num.Cm(c.Landing.L.Width)}" : $"{StairForms.Short(c.Form)} · t={Num.Cm(c.F.T)} · b={Num.Cm(c.F.B)}";
    /// <summary>Çelësi i fletës së tipit, "SHK7 PERDHE krahu 1+2": pa presje, se presja ndan elementet e një flete të bashkuar.</summary>
    public static string SheetKey(FormDesign c) => $"{c.Mark} {c.Level} {c.Part.Replace(", ", "+")}";
    /// <summary>Qendra e krahut ose e pushimit në plan.</summary>
    public static P2 Center(FormDesign c) => Geo.BoundsOf(c.IsLanding ? c.Landing!.L.Outline : c.F.Outline).Center;

    /// <summary>Hekuri i vënë me një fjali, për tabelën e kontrollit dhe për Claude.</summary>
    public static string Provided(FormDesign c) => c.Form switch
    {
        _ when c.IsLanding => string.Join(", ", c.Bars.Select(b => $"{(b.Spacing > 0 ? $"Ø{b.Dia:0}/{Num.Cm5(b.Spacing)}" : $"{b.Count}Ø{b.Dia:0}")} {b.Name.Replace("pushimi ", "")}")),
        StairForm.Konsol => $"për shkelës: {c.NT}Ø{c.DiaT:0} sipër, {c.NB}Ø{c.DiaB:0} poshtë, StØ{c.DiaD:0}/{Num.Cm5(c.SD)}",
        StairForm.Sharre => $"StØ{c.DiaB:0}/{Num.Cm5(c.SB)} në çdo shkelës dhe ngritës, Ø{c.DiaD:0} te qoshet",
        _ => $"Ø{c.DiaB:0}/{Num.Cm5(c.SB)} tërthore poshtë, UØ{c.DiaT:0}/{Num.Cm5(c.ST)} te muret, Ø{c.DiaD:0}/{Num.Cm5(c.SD)} përgjatë",
    };

    /// <summary>Katet e një tipi nga poshtë lart, për vlerat me dorë të një kati të vetëm.</summary>
    public static List<(string Name, List<string> Flights)> Storeys(VkProject p, IEnumerable<FormDesign> l)
    {
        var all = l.Where(c => !c.IsLanding).SelectMany(c => c.All).GroupBy(f => f.Level).OrderBy(g => g.Min(f => f.Z0)).ToList();
        return all.Select(g => (g.Key, g.OrderBy(f => f.Z0).ThenBy(f => f.Id).Select(f => f.Id).ToList())).ToList();
    }

    public static List<FormDesign> Run(VkProject p, Urim r, List<string>? log = null)
    {
        r = r.For(p.Info); var res = new List<FormDesign>(); var flights = Flights(p, r); if (flights.Count == 0) return res;
        // pushimet që i kanë edhe krahët monolitë ose të lakuar armohen atje
        var taken = StairDesign.Flights(p, r).Where(f => f.Form == StairForm.Monolit).SelectMany(f => new[] { f.Lower, f.Upper }).Concat(StairCurve.Flights(p, r).SelectMany(f => new[] { f.Lower, f.Upper })).Where(x => x.Landing).Select(x => x.Id).ToHashSet();
        var book = new LevelBook(p); var held = new Holds(p);
        foreach (var g in flights.GroupBy(f => (f.Mark, f.Level, Tower: p.TowerAt((f.From + f.To) / 2)?.Name ?? "")).OrderBy(g => g.Key.Mark).ThenBy(g => g.Key.Tower).ThenBy(g => g.Min(f => f.Z0)))
        {
            var mine = g.OrderBy(f => f.Z0).ThenBy(f => f.Id).ToList(); var levels = book.Of(g.Key.Tower); var heights = mine.Select(f => Num.Round(f.Z0, 20)).Distinct().ToList();
            foreach (var f in mine)
            {
                var lands = new[] { f.Lower, f.Upper }.Where(x => x.Landing && taken.Add(x.Id)).ToList(); var cross = f.Form == StairForm.Sharre ? lands : new();
                var rc = r.Of(p, new[] { f.Id }.Concat(lands.Select(x => x.Id))); var man = StairDesign.Hand(p.Manual, f.Mark, new[] { f.Id });
                string to = levels.FirstOrDefault(l => Math.Abs(l.Elev - f.Z1) < 60)?.Name ?? Num.Level(f.Z1);
                var c = Sized(x => Design(p, rc, x, held, cross, man, to), f, "krahu", x => Reads(x));
                c.Ids.Add(f.Id); c.Flights.Add(f.Id); c.All.Add(f); c.Places.Add((f.Id, f)); c.Levels.Add(f.Level); c.Parts.Add(heights.IndexOf(Num.Round(f.Z0, 20)) + 1); foreach (var x in cross) c.Ids.Add(x.Id);
                p.Chosen.TryAdd($"{StairDesign.Kind}:{StairDesign.Key(f.Mark)}", Chosen(c));
                Join(c, rc.Own + $"{f.Mark}|{f.Form}|{f.N}|{Num.K(f.R, 1)}|{Num.K(f.G, 1)}|{Num.K(f.B, 10)}|{f.T}|{Text(c.Left)}|{Text(c.Right)}|{(f.Form == StairForm.Konsol ? "" : Text(f.Lower) + Text(f.Upper))}|");
                if (f.Form == StairForm.Sharre) continue;
                foreach (var ld in lands)
                {
                    var l = Sized(x => Landing(p, rc, f, x.T, ld, held, to), f.At(ld.T), "pushimi", _ => true); l.Ids.Add(ld.Id); l.Levels.Add(f.Level); l.Places.Add((ld.Id, f));
                    Join(l, rc.Own + $"{f.Mark}|pushimi|{f.Form}|{ld.T}|{Num.K(ld.Depth, 10)}|{Num.K(ld.Width, 10)}|{l.Landing!.Scheme}|{Num.K(l.Landing.W0, 10)}|");
                }
            }
        }
        foreach (var g in res.GroupBy(c => c.Mark)) Number(g);
        foreach (var c in res) if (res.Any(x => x != c && x.Mark == c.Mark && x.IsLanding == c.IsLanding && (c.IsLanding || x.Parts.Intersect(c.Parts).Any()) && x.Levels.Intersect(c.Levels).Any())) c.At = GridRef.Label(p, Geo.BoundsOf(c.IsLanding ? c.Landing!.L.Outline : c.F.Outline).Center, 1e9);
        log?.Add($"Shkallët konsol, sharrë dhe tërthore: {flights.Count} krahë, {res.Count} tipe, {res.Sum(c => c.Weight):0} kg hekur" + (res.Any(c => c.Fail) ? $"; NUK KALOJNË: {string.Join(", ", res.Where(c => c.Fail).Select(c => c.Title))}" : "."));
        return res;

        // krahët e njëjtë (gjeometria dhe hekuri) në disa kate ose në të njëjtin kat bashkohen ×n
        void Join(FormDesign c, string key)
        {
            c.Key = key + string.Join(",", c.Bars.Select(b => $"{b.Dia}/{Num.K(b.Spacing, 1)}/{b.Count}/{Num.K(b.Length, 5)}")); if (res.FirstOrDefault(x => x.Key == c.Key) is not { } same) { res.Add(c); return; }
            same.Same++; same.Levels.AddRange(c.Levels); same.Ids.AddRange(c.Ids); same.Flights.AddRange(c.Flights); same.All.AddRange(c.All); same.Parts.AddRange(c.Parts); same.Places.AddRange(c.Places);
        }
        static bool Weak(FormDesign x) => x.Checks.Any(k => !k.Ok && !k.Name.StartsWith("Mbështetja"));
        // kur nuk kalon: trashësia më e vogël (hapi 1 cm) me të cilën kalon
        static FormDesign Sized(Func<StairFlight, FormDesign> make, StairFlight f, string what, Func<StairFlight, bool> ok)
        {
            var c = make(f); if (!Weak(c)) return c;
            for (double t = Math.Ceiling(f.T / 10 + 0.05) * 10; t <= f.T + 200 && c.TNeed == 0; t += 10) { var x = f.At(t); if (!ok(x)) break; if (!Weak(make(x))) c.TNeed = t; }
            if (c.TNeed > 0) for (int j = 0; j < c.Checks.Count; j++) if (!c.Checks[j].Ok && c.Checks[j].Fix.StartsWith("rrit t")) c.Checks[j] = c.Checks[j] with { Fix = $"rrit t në {Num.Cm(c.TNeed)} cm" };
            c.Warnings.Insert(0, $"{what} nuk kalon me t = {Num.Cm(f.T)} cm ({c.Why}): " + (c.TNeed > 0 ? $"duhen t = {Num.Cm(c.TNeed)} cm – rrite te modeli ose shto një mbështetje." : "nuk mjafton as trashësia më e madhe; shkurto krahun, shto një mbështetje ose bëje krah monolit.")); return c;
        }
        static string Text(object? x) => x switch { SideHold h => $"{(h.Wall ? "M" : "T")}{Num.K(h.T, 10)}{(h.Assumed ? "?" : "")}", StairPlate l => $"{(l.Landing ? "L" : l.Ground ? "G" : l.Missing ? "?" : l.Rest.Length > 0 ? "R" : "F")}{l.T}:{Num.K(l.Depth, 10)};", _ => "-" };
    }

    /// <summary>Muret dhe trarët që prekin një skaj gjatësor.</summary>
    sealed class Holds
    {
        readonly List<Element> _w, _b;
        public Holds(VkProject p) { _w = p.Of(Cat.Wall).Where(e => (e.P2.XY - e.P1.XY).Len > 100).ToList(); _b = p.Of(Cat.Beam).Where(e => (e.P2.XY - e.P1.XY).Len > 100).ToList(); }

        /// <summary>Muri (ose trau) paralel me skajin që e prek atë në të paktën 85 % të gjatësisë, në lartësinë e pllakës.</summary>
        public SideHold? Along(P2 a, P2 b, double z0, double z1)
        {
            var u = (b - a).Unit; const int n = 20; int got = 0; var by = new Dictionary<Element, int>(); bool wall = false;
            for (int i = 0; i <= n; i++)
            {
                double t = 0.02 + 0.96 * i / n, z = z0 + (z1 - z0) * t; var q = a + (b - a) * t;
                var w = _w.FirstOrDefault(e => Near(e, q, u) && Math.Min(e.P1.Z, e.P2.Z) <= z + 100 && Math.Min(e.P1.Z, e.P2.Z) + e.H >= z - 100);
                var e = w ?? _b.FirstOrDefault(e => Near(e, q, u) && Top(e, q) is var t0 && t0 >= z - 600 && t0 <= z + 250); if (e is null) continue;
                got++; by[e] = by.GetValueOrDefault(e) + 1; wall |= w is not null;
            }
            if (got < 0.85 * (n + 1)) return null; var m = by.MaxBy(x => x.Value).Key; return new((m.Cat == Cat.Wall ? "muri " : "tra ") + (m.Mark.Length > 0 ? m.Mark : m.Type), m.B, wall, false);
        }
        static bool Near(Element e, P2 q, P2 u) => Math.Abs((e.P2.XY - e.P1.XY).Unit.Cross(u)) < 0.05 && Geo.DistToSeg(q, e.P1.XY, e.P2.XY) <= e.B / 2 + 60;
        static double Top(Element e, P2 q) { var d = e.P2.XY - e.P1.XY; double t = Math.Clamp((q - e.P1.XY).Dot(d) / Math.Max(1, d.Dot(d)), 0, 1); return e.P1.Z + (e.P2.Z - e.P1.Z) * t; }

        /// <summary>Muri paralel me krahun që mbaron te skaji i pushimit: mbështetje në një pikë (w nga vija e ecjes).</summary>
        public (string Name, double At, double T)? End(P2 o, P2 u, double w0, double w1, double z) => _w.Where(e => Math.Abs((e.P2.XY - e.P1.XY).Unit.Cross(u)) < 0.05 && Math.Min(e.P1.Z, e.P2.Z) <= z - 100 && Math.Min(e.P1.Z, e.P2.Z) + e.H >= z - 400)
            .Select(e => (E: e, W: (e.P1.XY - o).Dot(u.Perp), S0: Math.Min((e.P1.XY - o).Dot(u), (e.P2.XY - o).Dot(u)), S1: Math.Max((e.P1.XY - o).Dot(u), (e.P2.XY - o).Dot(u)))).Where(x => x.W > w0 - 50 && x.W < w1 + 50 && x.S0 < 100 && x.S1 > -300)
            .Select(x => ((string, double, double)?)("muri " + (x.E.Mark.Length > 0 ? x.E.Mark : x.E.Type), x.W, x.E.B)).FirstOrDefault();
    }

    // ==================================================================================================================
    // llogaritja
    // ==================================================================================================================

    static FormDesign Design(VkProject p, Urim r, StairFlight f, Holds held, List<StairPlate> cross, IReadOnlyDictionary<string, string> man, string to)
    {
        var c = new FormDesign { F = f, Cover = p.Info.CoverSlab, LevelTo = to, Concrete = r.Concrete ?? "" };
        double tl = f.Upper.Landing ? f.Upper.T : f.Lower.Landing ? f.Lower.T : f.T; c.PLanding = Load(r, 25 * tl / 1000);
        if (f.Form != StairForm.Sharre) (c.Left, c.Right) = Sides(f, held);
        switch (f.Form) { case StairForm.Konsol: Steps(c, r, man); break; case StairForm.Sharre: Folded(c, r, man, cross); break; default: Across(c, r, man); break; }
        foreach (var x in f.Form == StairForm.Konsol ? Array.Empty<StairPlate>() : new[] { f.Lower, f.Upper }.Where(x => x.Missing).ToArray())
            c.Checks.Add(new("Mbështetja e krahut", "R-SH2", $"asgjë te {Num.Level(x.Z)}", "soletë, pushim, tra ose mur", false, "vizato soletën, pushimin ose traun ku mbështetet krahu; armimi supozon një pllakë që mungon në model"));
        double bl = 2 * f.R + f.G; if (bl is < 590 or > 660) c.Warnings.Add($"2r + g = {Num.Cm(bl)} cm jashtë 60–65 cm (Blondel)"); if (f.R > 177.5) c.Warnings.Add($"r = {f.R / 10:0.0} cm > 17.5 cm");
        return c;
    }

    static double Load(Urim r, double own) => 1.35 * (own + r.StairFinish) + 1.5 * r.StairLive;
    static double AsMin(Urim r, double b, double d) => Math.Max(0.26 * Eurocode.Fctm(r.Fck) / r.Fyk, 0.0013) * b * d;
    static double AsFor(Urim r, double m, double d) => m * 1e6 / (0.9 * d * r.Fyd);
    /// <summary>Prerja që mban betoni vetë (kN), EC2 6.2.2.</summary>
    static double Vrd(Urim r, double b, double d, double As) { double k = Math.Min(2, 1 + Math.Sqrt(200 / d)), rho = Math.Min(0.02, As / (b * d)); return Math.Max(0.12 * k * Math.Pow(100 * rho * r.Fck, 1.0 / 3), 0.035 * Math.Pow(k, 1.5) * Math.Sqrt(r.Fck)) * b * d / 1000; }
    static double Ecm(Urim r) => StructModel.Ecm(r.Concrete ?? "C30/37");

    /// <summary>Kurbatura (1/mm) nën momentin m (kNm) të seksionit b×h: pjesa e plasaritur sipas ζ me β = 0.5 (EC2 7.4.3).</summary>
    internal static double Curvature(double m, double b, double h, double d, double As, double fctm, double e)
    {
        m = Math.Abs(m) * 1e6; if (m < 1) return 0; double ae = 200000 / e, i1 = b * h * h * h / 12, mcr = fctm * b * h * h / 6, k1 = m / (e * i1); if (m <= mcr || As <= 0) return k1;
        double a = ae * As / b, x = -a + Math.Sqrt(a * a + 2 * a * d), i2 = b * x * x * x / 3 + ae * As * (d - x) * (d - x), z = 1 - 0.5 * (mcr / m) * (mcr / m); return z * m / (e * i2) + (1 - z) * k1;
    }

    static double Need(Urim r, double dia, double req, double prov) { double lb = Eurocode.LbRqd(dia, r.Fck, r.Fyk); return Math.Max(lb * Math.Min(1, req / Math.Max(prov, 1)), Math.Max(0.3 * lb, Math.Max(10 * dia, 100))); }

    // ------------------------------------------------------------------------------------------------------------ konsol

    static void Steps(FormDesign c, Urim r, IReadOnlyDictionary<string, string> man)
    {
        var f = c.F; var ch = c.Checks; double cc = c.Cover, B = f.B, G = f.G, T = f.T;
        if (c.Left is null && c.Right is null) { c.Left = new("muri", 250, true, true); ch.Add(new("Mbështetja e shkelësve", "R-SH22", "asnjë mur anash", "mur përgjatë krahut", false, "vizato murin ku futen shkelësit; armimi supozon mur 25 cm majtas")); }
        else if (c.Left is not null && c.Right is not null) { (c.Left, c.Right) = One(c.Left, c.Right); c.Warnings.Add("krahu ka mur nga të dy anët: shkelësit llogariten konsol nga njëri; me tipin \"tërthore\" dalin më të lehtë"); }
        var wall = (c.Left ?? c.Right)!; double lk = B + Math.Min(T, wall.T) / 2; c.L = lk; double l = lk / 1000, g = 1.35 * (25 * T / 1000 + r.StairFinish) * G / 1000, q = 1.5 * r.StairLive * G / 1000, qk = 1.5 * r.StairPoint;
        c.PFlight = Load(r, 25 * T / 1000); double mq = q * l * l / 2, mp = qk * (l - 0.05); c.MSup = g * l * l / 2 + Math.Max(mq, mp); c.VEd = g * B / 1000 + Math.Max(q * B / 1000, qk); c.TEd = qk * (G / 2 - 25) / 1000;
        double ds = r.StairLinkDia, ss = r.StairLinkSpacing, db = Math.Max(8, r.StairDistDia); int nb = 2; (int N, double D) top = (2, r.StairMinDia);
        if (ManualValues.Mesh(man, "shpërndarëse") is { } hs) { (ds, ss) = (hs.D, hs.S); c.Manual = true; } if (ManualValues.Bars(man, "kryesoret") is { } hb) { (nb, db) = (hb.N, hb.D); c.Manual = true; }
        double Dt(double dia) => T - cc - ds - dia / 2; double clear(int n, double dia) => (G - 2 * cc - 2 * ds - n * dia) / Math.Max(1, n - 1);
        double e = Ecm(r) / (1 + r.BeamCreep), fctm = Eurocode.Fctm(r.Fck), w = (25 * T / 1000 + r.StairFinish + 0.3 * r.StairLive) * G / 1000, lim = 2 * lk / 250;
        double Sag(int n, double dia) => Curvature(w * l * l / 2, G, T, Dt(dia), n * Urim.Area(dia), 0, e) * lk * lk / 4;
        double Req(double dia) => Math.Max(AsFor(r, c.MSup, Dt(dia)), AsMin(r, G, Dt(dia)));
        if (ManualValues.Bars(man, "sipër") is { } ht) { top = (ht.N, ht.D); c.Manual = true; }
        else top = new[] { 2, 3, 4 }.SelectMany(n => new double[] { 10, 12, 14, 16 }.Where(x => x >= r.StairMinDia).Select(x => (N: n, D: x))).Where(x => clear(x.N, x.D) >= 25).OrderBy(x => x.N * Urim.Area(x.D)).ThenBy(x => x.N)
                .Where(x => x.N * Urim.Area(x.D) >= Req(x.D) && Sag(x.N, x.D) <= lim).Select(x => ((int, double)?)x).FirstOrDefault() ?? (3, 16);
        (c.NT, c.DiaT, c.NB, c.DiaB, c.DiaD, c.SD) = (top.N, top.D, nb, db, ds, ss); c.D = Dt(top.D); c.AsProvT = top.N * Urim.Area(top.D); c.AsReqT = AsFor(r, c.MSup, c.D); c.AsProvB = nb * Urim.Area(db); c.AsProvD = Urim.Area(ds) * 1000 / ss; c.VRdc = Vrd(r, G, c.D, c.AsProvT); c.Sag = Sag(top.N, top.D); c.SagLimit = lim;
        // ankorimi: pjesa e drejtë deri te faqja tjetër e murit dhe këmba 90° poshtë
        double cw = 30, need = Need(r, top.D, c.AsReqT, c.AsProvT), room = wall.T - cw - top.D / 2; c.Embed = room; c.Hook = Num.Up(Math.Max(Math.Max(need, 25 * top.D) - room, Math.Max(12 * top.D, 150)), 50);
        c.AsReqB = 0; double tef = Math.Max(G * T / (2 * (G + T)), 2 * (cc + ds + top.D / 2)), ak = Math.Max(1, (G - tef) * (T - tef)), trdc = 2 * 0.7 * fctm / 1.5 * tef * ak / 1e6, use = c.TEd / trdc + c.VEd / c.VRdc;
        // kur betoni vetë nuk mjafton: këmbët e stafës për prerjen dhe përdredhjen bashkë (θ = 45°)
        double legs = use <= 1 ? 0 : (c.TEd * 1e6 / (2 * ak * r.Fyd) + c.VEd * 1000 / (2 * 0.9 * c.D * r.Fyd)) * 1000; c.AsReqD = legs;
        ch.Add(new("Trashësia e shkelësit në rrënjë", "R-SH22", $"{Num.Cm(T)} cm", "≥ 12 cm", T >= 119.5, "rrit t në 12 cm"));
        ch.Add(new($"As sipër për shkelës (MEd = {Num.F(c.MSup, "0.0")} kNm, {(mp > mq ? $"Qk = {Num.F(r.StairPoint, "0.#")} kN në majë" : "ngarkesa e shpërndarë")})", "EC2 6.1", $"{c.NT}Ø{c.DiaT:0} = {c.AsProvT:0} mm²", $"≥ {c.AsReqT:0} mm²", c.AsProvT >= c.AsReqT - 1, $"rrit t ose hekurin: duhen {c.AsReqT:0} mm² për shkelës"));
        ch.Add(new("As,min sipër", "EC2 9.2.1.1", $"{c.AsProvT:0} mm²", $"≥ {AsMin(r, G, c.D):0} mm²", c.AsProvT >= AsMin(r, G, c.D) - 1, "shto shufra sipër"));
        ch.Add(new("Shufrat sipër: hapësira mes tyre", "EC2 8.2(2)", $"{clear(c.NT, c.DiaT):0} mm", $"≥ {Math.Max(25, c.DiaT):0} mm", clear(c.NT, c.DiaT) >= Math.Max(25, c.DiaT) - 0.5, "më pak shufra me Ø më të madhe"));
        ch.Add(new($"Prerja dhe përdredhja (VEd = {Num.F(c.VEd, "0.0")} kN, TEd = {Num.F(c.TEd, "0.00")} kNm)", "EC2 6.3.2(5)", use <= 1 ? Num.F(use, "0.00") : $"StØ{ds:0}/{Num.Cm5(ss)} = {c.AsProvD:0} mm²/m", use <= 1 ? "≤ 1 (betoni vetë)" : $"≥ {legs:0} mm²/m", use <= 1 || c.AsProvD >= legs - 1, "rrit t ose dendëso stafat"));
        ch.Add(new("Hapi i stafave", "R-SH22", $"{ss:0} mm", "≤ 200 mm", ss <= 200.5, "hapi ≤ 20 cm"));
        ch.Add(new("Ulja e majës", "EC2 7.4.1(4), 7.4.3", $"{Num.F(c.Sag, "0.0")} mm", $"≤ {Num.F(lim, "0.0")} mm", c.Sag <= lim + 0.05, "rrit t ose hekurin sipër"));
        ch.Add(new("Ankorimi në mur (drejt + këmba 90°)", "EC2 8.4.4", $"{Num.Cm(room)} + {Num.Cm(c.Hook)} cm", $"≥ {Num.Cm(need)} cm, drejt ≥ {Num.Cm(Math.Max(10 * c.DiaT, 100))} cm", room + c.Hook >= need - 5 && room >= Math.Max(10 * c.DiaT, 100) - 5, "mur më i trashë ose Ø më e vogël"));
        // muri: një shkelës çdo g, momenti jashtë planit; Qk vetëm te një shkelës, shpërndahet edhe te fqinjët
        double mw = (g + q) * l * l / 2 / (G / 1000), mc = g * l * l / 2 / (G / 1000) + mp / ((G + 2 * wall.T) / 1000), md = Math.Max(mw, mc), dw = wall.T - 25 - r.WallThinDia - r.WallBodyDia / 2.0, need1 = AsFor(r, md, dw), have = Urim.Area(r.WallBodyDia) * 1000 / r.WallBodySpacing;
        if (wall.Wall) ch.Add(new($"Muri: momenti nga shkelësit (m = {Num.F(md, "0.0")} kNm/m)", "R-SH22 / EC2 6.1", $"Ø{r.WallBodyDia}/{Num.Cm5(r.WallBodySpacing)} = {have:0} mm²/m", $"≥ {need1:0} mm²/m në faqen e shkallës", have >= need1 - 1, $"vertikalet e murit në faqen e shkallës ≥ {need1:0} mm²/m, ose mur më i trashë"));
        else c.Warnings.Add($"shkelësit dalin nga {wall.Name}: trau merr edhe përdredhje t = {Num.F(mw, "0.0")} kNm/m; te fletët K-B ajo nuk llogaritet – kontrolloje traun veç (EC2 6.3)");
        c.Warnings.Add("shufrat sipër futen në mur para derdhjes së tij (me kuti ose me bashkues): vendi i çdo shkelësi del te plani dhe te prerja");
        StepBars(c, r, wall);
    }

    static void StepBars(FormDesign c, Urim r, SideHold wall)
    {
        var f = c.F; double cc = c.Cover, G = f.G, T = f.T, B = f.B, ds = c.DiaD; int steps = f.N - 1, side = c.Side; double tip = side > 0 ? f.W0 : f.W1; double W(double x) => tip + side * x;
        // shufrat sipër: nga maja te muri dhe këmba poshtë
        double zt = T - cc - ds - c.DiaT / 2, end = B + c.Embed; var path = new List<P2> { new(cc, zt), new(end, zt), new(end, zt - c.Hook) };
        double SAt(int i, int n, double dia) { double a = cc + ds + dia / 2; return n > 1 ? a + (G - 2 * a) * i / (n - 1) : G / 2; }
        var topBar = Bar("sipër në shkelës", "sipër", "L", c.DiaT, 0, c.NT * steps, path, $"{c.NT} për shkelës; këmba në mur"); var set = new CurveSet { Bar = topBar, Top = true };
        // poshtë: drejt, me ≥ 10Ø në mur
        double inWall = Math.Min(wall.T - 30, Math.Max(10 * c.DiaB, 100)), zb = cc + ds + c.DiaB / 2; var low = new List<P2> { new(cc, zb), new(B + inWall, zb) };
        var lowBar = Bar("poshtë në shkelës", "kryesoret", "drejt", c.DiaB, 0, c.NB * steps, low, $"{c.NB} për shkelës"); var set2 = new CurveSet { Bar = lowBar };
        double b = G - 2 * cc, h = T - 2 * cc; int ns = (int)Math.Floor((B - 2 * r.FirstStirrup) / c.SD + 1e-9) + 1; var set3 = new CurveSet { Bar = Loop(r, "stafat e shkelësit", "shpërndarëse", ds, c.SD, ns * steps, b, h, $"{ns} për shkelës"), Closed = true };
        for (int i = 0; i < steps; i++)
        {
            double s0 = i * G, z0 = (i + 1) * f.R - T;
            for (int j = 0; j < c.NT; j++) set.Lines.Add(path.Select(q => c.P(s0 + SAt(j, c.NT, c.DiaT), W(q.X), z0 + q.Y)).ToList());
            for (int j = 0; j < c.NB; j++) set2.Lines.Add(low.Select(q => c.P(s0 + SAt(j, c.NB, c.DiaB), W(q.X), z0 + q.Y)).ToList());
            for (int j = 0; j < ns; j++) { double x = W(B - r.FirstStirrup - j * c.SD), o = cc + ds / 2; set3.Lines.Add(new() { c.P(s0 + o, x, z0 + o), c.P(s0 + G - o, x, z0 + o), c.P(s0 + G - o, x, z0 + T - o), c.P(s0 + o, x, z0 + T - o) }); }
        }
        c.Sets.Add(set); c.Sets.Add(set2); c.Sets.Add(set3);
    }

    // ------------------------------------------------------------------------------------------------------------ sharrë

    static void Folded(FormDesign c, Urim r, IReadOnlyDictionary<string, string> man, List<StairPlate> cross)
    {
        var f = c.F; var ch = c.Checks; double cc = c.Cover, T = f.T, fold = 1 + f.R / f.G, ld = f.Lower.Landing ? f.Lower.Depth : 0, ud = f.Upper.Landing ? f.Upper.Depth : 0; c.PFlight = Load(r, 25 * T / 1000 * fold);
        bool Mono(StairPlate x) => x.Landing ? x.SupportFound : !x.Missing && x.Rest.Length == 0; c.MonoLo = Mono(f.Lower); c.MonoHi = Mono(f.Upper); bool mono = c.MonoLo && c.MonoHi;
        double a = f.Lower.Landing ? -ld - T / 2 : T / 2, b = f.Upper.Landing ? f.Lh + ud + T / 2 : f.Lh + T / 2; c.L = b - a; const int n = 200; double h = (b - a) / n;
        // momenti i traut të thjeshtë me dy ngarkesa: te krahu dhe te pushimi
        double[] Moment(double pf, double pl) { var w = new double[n]; double W = 0, S = 0; for (int i = 0; i < n; i++) { double s = a + (i + 0.5) * h; w[i] = (s >= 0 && s <= f.Lh + T ? pf : pl) * h / 1000; W += w[i]; S += w[i] * (s - a) / 1000; } double Rb = S / ((b - a) / 1000), Ra = W - Rb, acc = 0, am = 0; var m = new double[n + 1]; for (int i = 0; i < n; i++) { acc += w[i]; am += w[i] * (i + 0.5) * h / 1000; double x = (i + 1) * h / 1000; m[i + 1] = Ra * x - (acc * x - am); } c.VEd = Math.Max(Ra, Rb); return m; }
        double sl = 25 * T / 1000 * fold + r.StairFinish + 0.3 * r.StairLive, sp = 25 * (f.Upper.Landing ? f.Upper.T : f.Lower.T) / 1000 + r.StairFinish + 0.3 * r.StairLive; var mq = Moment(sl, sp); var mu = Moment(c.PFlight, c.PLanding); double m0 = mu.Max();
        c.MSpan = mono ? 0.8 * m0 : m0; c.MSup = c.MonoLo || c.MonoHi ? m0 * 8 / 12 : 0.25 * c.MSpan;
        double eta = Math.Clamp(r.StairFoldEta, 0.4, 1), sMax = Math.Min(2 * T, 200); var spac = new double[] { 200, 175, 150, 125, 100 }.Where(s => s <= sMax + 1e-6).ToList(); var dias = new double[] { 10, 12, 14, 16 }.Where(x => x >= Math.Min(10, r.StairMinDia)).ToList();
        double Dd(double dia) => T - cc - dia / 2; double Req(double dia) => AsFor(r, Math.Max(c.MSpan, c.MSup), Dd(dia)) / eta; double fctm = Eurocode.Fctm(r.Fck), lim = (b - a) / 250;
        // ulja: kurbatura e shkelësit; edhe ngritësi përkulet me momentin e vendit të tij, prandaj pjesa e krahut shumëzohet me 1 + r/g
        double Sag(double dia, double s, double e) { double y = 0; for (int i = 0; i < n; i++) { double x = (i + 0.5) * h, at = a + x, m = (mq[i] + mq[i + 1]) / 2 - (mono ? 0.2 * mq.Max() : 0); bool step = at >= 0 && at <= f.Lh + T; double t = step ? T : f.Upper.Landing && at > f.Lh ? f.Upper.T : f.Lower.T, k = Curvature(m, 1000, t, t - cc - dia / 2, Urim.Area(dia) * 1000 / s, fctm, e) * Math.Sign(m); y += k * Math.Min(x, b - a - x) / 2 * (step ? fold : 1) * h; } return Math.Max(0, y); }
        double el = Ecm(r) / (1 + r.BeamCreep), db = 10, sb = 150;
        if (ManualValues.Mesh(man, "kryesoret") is { } hm) { (db, sb) = (hm.D, hm.S); c.Manual = true; }
        else
        {
            (db, sb) = StairDesign.Pick(Math.Max(Req(12), AsMin(r, 1000, Dd(12))), dias, spac);
            for (int it = 0; it < 12 && (Urim.Area(db) * 1000 / sb < Req(db) || Sag(db, sb, el) > lim); it++) { double was = Urim.Area(db) * 1000 / sb; if (was >= 2.2 * Req(db)) break; (db, sb) = StairDesign.Pick(was * 1.12, dias, spac); if (Urim.Area(db) * 1000 / sb <= was + 1) break; }
        }
        double dc = Math.Max(r.StairFoldDia, 8); if (ManualValues.Dia(man, "shpërndarëse") is { } hd) { dc = hd; c.Manual = true; }
        (c.DiaB, c.SB, c.DiaT, c.ST, c.DiaD, c.SD) = (db, sb, db, sb, dc, 0); c.D = Dd(db); c.AsProvB = c.AsProvT = Urim.Area(db) * 1000 / sb; c.AsReqB = AsFor(r, c.MSpan, c.D) / eta; c.AsReqT = AsFor(r, c.MSup, c.D) / eta; c.VRdc = Vrd(r, 1000, c.D, c.AsProvB);
        c.Sag = Sag(db, sb, el); c.SagLimit = lim; double quick = Sag(db, sb, Ecm(r)); c.Hertz = quick > 0.01 ? 17.8 / Math.Sqrt(quick) : 0; double pct = c.AsProvB / (10 * T), lbd = Need(r, db, c.AsReqT, c.AsProvT); c.Leg = Num.Up(Math.Max(0.25 * c.L, Math.Max(lbd, 40 * db)), 50);
        c.AsProvD = 4 * Urim.Area(dc); c.AsReqD = 0.2 * c.AsProvB * f.G / 1000;
        ch.Add(new("Trashësia e shkelësit dhe e ngritësit t", "R-SH14", $"{Num.Cm(T)} cm", "≥ 15 cm", T >= 149.5, "rrit t në 15 cm"));
        ch.Add(new($"As poshtë (MEd = {Num.F(c.MSpan, "0.0")} kNm/m, qoshet {Num.F(100 * eta, "0")} %)", "EC2 6.1, R-SH14", $"{c.AsProvB:0} mm²/m", $"≥ {c.AsReqB:0} mm²/m", c.AsProvB >= c.AsReqB - 1, $"rrit t ose hekurin: duhen {c.AsReqB:0} mm²/m"));
        ch.Add(new($"As sipër te mbështetjet (MEd = {Num.F(c.MSup, "0.0")} kNm/m)", "EC2 6.1, 9.3.1.2(2)", $"{c.AsProvT:0} mm²/m", $"≥ {c.AsReqT:0} mm²/m", c.AsProvT >= c.AsReqT - 1, $"rrit t ose hekurin: duhen {c.AsReqT:0} mm²/m"));
        ch.Add(new("As,min në çdo faqe", "EC2 9.3.1.1 / 9.2.1.1", $"{c.AsProvB:0} mm²/m", $"≥ {AsMin(r, 1000, c.D):0} mm²/m", c.AsProvB >= AsMin(r, 1000, c.D) - 1, "dendëso hapin"));
        ch.Add(new("Hekuri te qoshja me stafa të kryqëzuara", "R-SH14, EC2 J.2.3", $"{Num.F(pct, "0.00")} %", "≤ 1 %", pct <= 1.0005, "rrit t: me më shumë hekur qoshja duhet me shufra të pjerrëta"));
        ch.Add(new("Hapi i stafave", "EC2 9.3.1.1(3)", $"{sb:0} mm", $"≤ {sMax:0} mm", sb <= sMax + 0.5, $"hapi ≤ {sMax:0} mm"));
        ch.Add(new("Shufrat tërthore te çdo qoshe", "R-SH14 / EC2 9.3.1.1(2)", $"4Ø{dc:0}", $"≥ Ø{(db > 12 ? 10 : 8)} dhe 20 % e stafave", dc >= (db > 12 ? 10 : 8) && c.AsProvD >= c.AsReqD - 1, "Ø10 te qoshet"));
        ch.Add(new("Prerja VEd ≤ VRd,c", "EC2 6.2.2", $"{Num.F(c.VEd, "0.0")} kN/m", $"≤ {Num.F(c.VRdc, "0.0")} kN/m", c.VEd <= c.VRdc + 0.05, "rrit t"));
        ch.Add(new($"Ulja (ngritësit shtojnë {Num.F(100 * (fold - 1), "0")} %)", "EC2 7.4.1(4), 7.4.3", $"{Num.F(c.Sag, "0.0")} mm", $"≤ L/250 = {Num.F(lim, "0.0")} mm", c.Sag <= lim + 0.05, "rrit t me 1–2 cm ose hekurin"));
        ch.Add(new("Frekuenca f1", "R-SH14", $"{Num.F(c.Hertz, "0.0")} Hz", "≥ 5 Hz", c.Hertz >= 4.95 || c.Hertz == 0, "rrit t: shkalla dridhet kur ecet"));
        foreach (var x in new[] { f.Lower, f.Upper }.Where(x => x.Landing && !x.SupportFound)) c.Warnings.Add($"pushimi në {Num.Level(x.Z)}: pa mbështetje në model te skaji i largët – supozohet tra pushimi 25×40 ose mur");
        FoldBars(c, r, cross);
    }

    static void FoldBars(FormDesign c, Urim r, List<StairPlate> cross)
    {
        var f = c.F; double cc = c.Cover, T = f.T, d = c.DiaB, o = cc + d / 2, G = f.G, R = f.R, zu = f.N * R; int across = (int)Math.Ceiling((f.B - 2 * cc - 2 * d) / c.SB - 1e-6) + 1; double step = (f.B - 2 * cc - 2 * d) / Math.Max(1, across - 1); double W(int i, bool riser) => f.W0 + cc + d / 2 + i * step + (riser ? d : 0);
        void Loops(string name, IEnumerable<(double S0, double S1, double Z0, double Z1)> boxes, bool riser, string note = "")
        {
            // stafat e një madhësie: një pozicion
            foreach (var g in boxes.GroupBy(x => (Num.K(x.S1 - x.S0, 5), Num.K(x.Z1 - x.Z0, 5))))
            {
                var x0 = g.First(); double b = x0.S1 - x0.S0 - 2 * cc, h = x0.Z1 - x0.Z0 - 2 * cc; if (b < 60 || h < 60) continue; var set = new CurveSet { Bar = Loop(r, name, "kryesoret", d, c.SB, across * g.Count(), b, h, note), Closed = true };
                foreach (var x in g) for (int i = 0; i < across; i++) { double w = W(i, riser); set.Lines.Add(new() { c.P(x.S0 + o, w, x.Z0 + o), c.P(x.S1 - o, w, x.Z0 + o), c.P(x.S1 - o, w, x.Z1 - o), c.P(x.S0 + o, w, x.Z1 - o) }); } c.Sets.Add(set);
            }
        }
        Loops("stafat e shkelësit", Enumerable.Range(0, f.N - 1).Select(i => (i * G, (i + 1) * G + T, (i + 1) * R - T, (i + 1) * R)), false, $"{f.N - 1} shkelës");
        // ngritësi i parë zbret në pllakën poshtë: te radieri ≥ lbd, te pushimi ose soleta deri te rrjeta e poshtme
        bool deep = !f.Lower.Landing && (f.Lower.Ground || f.Lower.T > 1.5 * T); double lbd = Math.Max(Num.Up(Eurocode.LbRqd(d, r.Fck, r.Fyk), 50), 300), down = deep ? Math.Min(f.Lower.T - 60, lbd + cc) : f.Lower.T;
        Loops("stafat e ngritësit", Enumerable.Range(1, f.N - 1).Select(i => (i * G, i * G + T, i * R - T, (i + 1) * R)), true, $"{f.N - 1} ngritës"); Loops("stafat e ngritësit të parë", new[] { (0.0, T, -down, R) }, true, deep ? "ankorohet në themel" : "deri te rrjeta e pllakës");
        void End(StairPlate x, bool low)
        {
            if (low && deep) return; double z1 = low ? 0 : zu, z0 = z1 - x.T;
            if (x.Landing) { Loops("stafat e pushimit", new[] { low ? (-x.Depth, T, z0, z1) : (f.Lh, f.Lh + x.Depth, z0, z1) }, false, "në gjerësinë e krahut"); return; }
            // soleta e katit: U me krahët në të dy rrjetat, e mbyllur te ngritësi
            double leg = c.Leg, h = x.T - 2 * cc - d, s0 = low ? T - o : f.Lh + o, dir = low ? -1 : 1; var path = PathU(leg, h); var set = new CurveSet { Bar = Bar(low ? "U te soleta poshtë" : "U te soleta sipër", "kryesoret", "U", d, c.SB, across, path, "krahët në rrjetat e soletës") };
            for (int i = 0; i < across; i++) set.Lines.Add(path.Select(q => c.P(s0 + dir * q.X, W(i, false), z0 + o + q.Y)).ToList()); c.Sets.Add(set);
        }
        End(f.Lower, true); End(f.Upper, false);
        // tërthoret: katër te çdo kryqëzim i stafave, brenda qosheve të tyre
        var at = new List<P2>(); double k = cc + d + c.DiaD / 2;
        void Knot(int riser, double top, double t) { foreach (double s in new[] { riser * G + k, riser * G + T - k }) foreach (double z in new[] { top - k, top - t + k }) at.Add(new(s, z)); }
        for (int i = 0; i < f.N; i++) { if (i > 0) Knot(i, i * R, T); else if (!deep) Knot(0, 0, f.Lower.T); Knot(i, (i + 1) * R, i == f.N - 1 ? f.Upper.T : T); }
        var line = Straight(r, "tërthore te qoshet", "shpërndarëse", c.DiaD, 0, at.Count, f.B - 2 * cc, "4 te çdo kryqëzim"); var st = new CurveSet { Bar = line, Cross = true }; foreach (var q in at) { st.Lines.Add(new() { c.P(q.X, f.W0 + cc, q.Y), c.P(q.X, f.W1 - cc, q.Y) }); st.Marks.Add(q); } c.Sets.Add(st);
        foreach (var ld in cross) CrossLanding(c, r, ld, r.StairDistDia, r.StairDistSpacing, r.StairDistDia, r.StairDistSpacing, cc + d, null, null);
    }

    /// <summary>Shufrat tërthore të pushimit (paralel me ngritjet), poshtë dhe sipër, sipas konturës; me mure anash edhe U-të e lidhjes.</summary>
    static void CrossLanding(FormDesign c, Urim r, StairPlate ld, double dB, double sB, double dT, double sT, double inside, SideHold? left, SideHold? right)
    {
        var f = c.F; bool low = f.Lower.Id == ld.Id; double cc = c.Cover, z1 = (low ? 0 : f.N * f.R), z0 = z1 - ld.T, dir = low ? -1 : 1, s0 = low ? 0 : f.Lh; var p = f.Dir.Perp;
        (double A, double B)? Cut(double s) { var q = f.From + f.Dir * s; var x = new List<double>(); for (int j = 0; j < ld.Outline.Count; j++) if (Geo.Intersect(q - p * 1e5, q + p * 1e5, ld.Outline[j], ld.Outline[(j + 1) % ld.Outline.Count], out var y)) x.Add((y - q).Dot(p)); return x.Count < 2 || x.Max() - x.Min() < 300 ? null : (x.Min(), x.Max()); }
        void Row(string name, string part, double dia, double s, double z, bool top)
        {
            int n = (int)Math.Floor((ld.Depth - 2 * cc - dia) / s + 1e-9) + 1; var set = new List<List<P3>>(); var marks = new List<P2>();
            for (int i = 0; i < n; i++) { double at = s0 + dir * (cc + dia / 2 + i * s); if (Cut(at) is not { } e) continue; set.Add(new() { c.P(at, e.A + cc, z), c.P(at, e.B - cc, z) }); marks.Add(new(at, z)); }
            if (set.Count == 0) return; double len = set.Average(l => (l[1] - l[0]).Len); var cs = new CurveSet { Bar = Straight(r, name, part, dia, s, set.Count, len, ld.Skew ? "L mesatare" : ""), Cross = true, Top = top }; cs.Lines.AddRange(set); cs.Marks.AddRange(marks); c.Sets.Add(cs);
        }
        Row("pushimi tërthor poshtë", "shpërndarëse", dB, sB, z0 + inside + dB / 2, false); Row("pushimi tërthor sipër", "shpërndarëse", dT, sT, z1 - inside - dT / 2, true);
        foreach (var (h, plus) in new[] { (left, true), (right, false) })
        {
            if (h is null) continue; double leg = Num.Up(Math.Max(r.Lap((int)dT), 0.25 * ld.Width), 50), emb = h.T - 30, hh = ld.T - 2 * inside - dT; int n = (int)Math.Floor((ld.Depth - 2 * cc - dT) / sT + 1e-9) + 1; var path = PathU(emb + leg, hh); var set = new CurveSet { Bar = Bar("U nga muri te pushimi", "sipër", "U", dT, sT, n, path, "lihen kur derdhet muri"), Cross = true };
            for (int i = 0; i < n; i++) { double at = s0 + dir * (cc + dT / 2 + i * sT); if (Cut(at) is not { } e) continue; double w0 = plus ? e.B + emb : e.A - emb, sg = plus ? -1 : 1; set.Lines.Add(path.Select(q => c.P(at, w0 + sg * q.X, z0 + inside + dT / 2 + q.Y)).ToList()); } c.Sets.Add(set);
        }
    }

    // ------------------------------------------------------------------------------------------------------------ tërthore

    static void Across(FormDesign c, Urim r, IReadOnlyDictionary<string, string> man)
    {
        var f = c.F; var ch = c.Checks; double cc = c.Cover, T = f.T; var miss = new List<string>(); if (c.Left is null) { c.Left = new("muri", 250, true, true); miss.Add("majtas"); } if (c.Right is null) { c.Right = new("muri", 250, true, true); miss.Add("djathtas"); }
        ch.Add(new("Mbështetja në të dy anët", "R-SH22", miss.Count == 0 ? $"{c.Left.Name}, {c.Right.Name}" : "mungon " + string.Join(" dhe ", miss), "mur ose tra përgjatë krahut", miss.Count == 0, "vizato murin ose traun e pjerrët që mungon; me një mur të vetëm shkelësit janë konsol"));
        c.L = f.B + Math.Min(T, c.Left.T) / 2 + Math.Min(T, c.Right.T) / 2; double l = c.L / 1000, own = 25 * (T / 1000 / f.CosA + f.R / 2000); c.PFlight = Load(r, own); c.MSpan = c.PFlight * l * l / 8; c.MSup = 0.25 * c.MSpan; c.VEd = c.PFlight * f.B / 2000;
        double sMax = Math.Min(2 * T, 200), db = 10, sb = 150, dt = Math.Max(8, r.StairTopMinDia), st = 150, dl = r.StairDistDia, sl = r.StairDistSpacing, fctm = Eurocode.Fctm(r.Fck), e = Ecm(r) / (1 + r.BeamCreep), lim = c.L / 250; var spac = new double[] { 200, 175, 150, 125, 100 }.Where(s => s <= sMax + 1e-6).ToList(); var dias = new double[] { 10, 12, 14, 16 };
        double Dd(double dia) => T - cc - dia / 2; double mq = (own + r.StairFinish + 0.3 * r.StairLive) * l * l / 8; double Sag(double dia, double s) => Curvature(mq, 1000, T, Dd(dia), Urim.Area(dia) * 1000 / s, fctm, e) * c.L * c.L * 5 / 48;
        if (ManualValues.Mesh(man, "kryesoret") is { } hb) { (db, sb) = (hb.D, hb.S); c.Manual = true; }
        else { (db, sb) = StairDesign.Pick(Math.Max(AsFor(r, c.MSpan, Dd(10)), AsMin(r, 1000, Dd(10))), dias, spac.Where(s => s <= 150.5 || sMax < 150)); for (int it = 0; it < 8 && Sag(db, sb) > lim; it++) (db, sb) = StairDesign.Pick(Urim.Area(db) * 1000 / sb * 1.15, dias, spac); }
        c.D = Dd(db); c.AsProvB = Urim.Area(db) * 1000 / sb; c.AsReqB = AsFor(r, c.MSpan, c.D);
        // U-të te muret: sipër 25 % e momentit të fushës, poshtë gjysma e hekurit të fushës dhe tërheqja nga prerja (9.3.1.2)
        c.AsReqT = Math.Max(Math.Max(AsFor(r, c.MSup, T - cc - dt / 2), 0.5 * c.AsReqB), c.VEd * 1000 / 0.9 / r.Fyd);
        if (ManualValues.Mesh(man, "sipër") is { } ht) { (dt, st) = (ht.D, ht.S); c.Manual = true; } else (dt, st) = StairDesign.Pick(c.AsReqT, new double[] { 8, 10, 12, 14 }.Where(x => x >= Math.Min(10, r.StairTopMinDia)), new[] { sb });
        c.AsReqD = Math.Max(0.2 * c.AsProvB, Urim.Area(8) * 1000 / 250); if (ManualValues.Mesh(man, "shpërndarëse") is { } hd) { (dl, sl) = (hd.D, hd.S); c.Manual = true; } else (dl, sl) = StairDesign.Pick(c.AsReqD, new double[] { r.StairDistDia, 10, 12 }.Distinct(), new[] { r.StairDistSpacing, 150, 125, 100 }.Where(s => s <= r.StairDistSpacing + 1e-6).Distinct());
        (c.DiaB, c.SB, c.DiaT, c.ST, c.DiaD, c.SD) = (db, sb, dt, st, dl, sl); c.AsProvT = Urim.Area(dt) * 1000 / st; c.AsProvD = Urim.Area(dl) * 1000 / sl; c.VRdc = Vrd(r, 1000, c.D, c.AsProvB); c.Sag = Sag(db, sb); c.SagLimit = lim;
        c.Leg = Num.Up(Math.Max(r.Lap((int)dt), 0.25 * c.L), 50); if (c.Leg > f.B - 2 * cc) c.Leg = Num.Down(f.B - 2 * cc, 50); c.Embed = Math.Min(c.Left.T, c.Right.T) - 30; double need = Need(r, dt, c.AsReqT, c.AsProvT), lap = 1.5 * need, tMin = Math.Max(120, c.L / 25);
        ch.Add(new("Trashësia e pllakës t", "R-SH22: l/25", $"{Num.Cm(T)} cm", $"≥ {Num.Cm(Num.Up(tMin, 10))} cm (l = {Num.F(l, "0.00")} m)", T >= tMin - 0.5, $"rrit t në {Num.Cm(Num.Up(tMin, 10))} cm"));
        ch.Add(new($"As poshtë tërthor (MEd = p·l²/8 = {Num.F(c.MSpan, "0.0")} kNm/m)", "EC2 6.1", $"{c.AsProvB:0} mm²/m", $"≥ {c.AsReqB:0} mm²/m", c.AsProvB >= c.AsReqB - 1, $"rrit t ose hekurin: duhen {c.AsReqB:0} mm²/m"));
        ch.Add(new("As,min poshtë", "EC2 9.3.1.1 / 9.2.1.1", $"{c.AsProvB:0} mm²/m", $"≥ {AsMin(r, 1000, c.D):0} mm²/m", c.AsProvB >= AsMin(r, 1000, c.D) - 1, "dendëso hapin"));
        ch.Add(new("Hapi i kryesoreve", "EC2 9.3.1.1(3)", $"{sb:0} mm", $"≤ {sMax:0} mm", sb <= sMax + 0.5, $"hapi ≤ {sMax:0} mm"));
        ch.Add(new("U-të te muret, në çdo faqe", "EC2 9.3.1.2", $"{c.AsProvT:0} mm²/m", $"≥ {c.AsReqT:0} mm²/m", c.AsProvT >= c.AsReqT - 1, $"duhen {c.AsReqT:0} mm²/m te muret"));
        ch.Add(new("U-të: futja në mur dhe mbivendosja në pllakë", "EC2 8.4.4, 8.7.3", $"{Num.Cm(c.Embed)} / {Num.Cm(c.Leg)} cm", $"≥ {Num.Cm(need)} / {Num.Cm(Math.Max(lap, 0.2 * c.L))} cm", c.Embed + T - 2 * cc >= need - 5 && c.Leg >= Math.Max(lap, 0.2 * c.L) - 5, "Ø më e vogël me hap më të dendur"));
        ch.Add(new("Shpërndarëset përgjatë ecjes ≥ 20 %", "EC2 9.3.1.1(2)", $"{c.AsProvD:0} mm²/m", $"≥ {c.AsReqD:0} mm²/m", c.AsProvD >= c.AsReqD - 1, "dendëso shpërndarëset"));
        ch.Add(new("Prerja VEd ≤ VRd,c", "EC2 6.2.2", $"{Num.F(c.VEd, "0.0")} kN/m", $"≤ {Num.F(c.VRdc, "0.0")} kN/m", c.VEd <= c.VRdc + 0.05, "rrit t"));
        ch.Add(new("Ulja", "EC2 7.4.1(4), 7.4.3", $"{Num.F(c.Sag, "0.0")} mm", $"≤ L/250 = {Num.F(lim, "0.0")} mm", c.Sag <= lim + 0.05, "rrit t me 1–2 cm ose hekurin"));
        foreach (var h in new[] { c.Left, c.Right }.Where(h => !h.Wall)) c.Warnings.Add($"{h.Name} merr nga krahu {Num.F(c.PFlight * f.B / 2000, "0.0")} kN/m në projeksion");
        AcrossBars(c, r);
    }

    static void AcrossBars(FormDesign c, Urim r)
    {
        var f = c.F; double cc = c.Cover, T = f.T, reach = Math.Max(Num.Up(Eurocode.LbRqd(8, r.Fck, r.Fyk), 50), 500);
        // përgjatë ecjes: shufrat me gjunjët e tyre, si te krahu monolit, brenda kryesoreve tërthore
        var fd = new FlightDesign { F = f, Cover = cc + Math.Max(c.DiaB, c.DiaT), L = f.B, DiaB = c.DiaD, SB = c.SD, DiaT = c.DiaD, ST = c.SD, DiaD = 8, SD = 200, SDT = 250, D = c.D, ReachLo = Math.Min(reach, f.Lh), ReachHi = Math.Min(reach, f.Lh), Lbd = Math.Max(Num.Up(Eurocode.LbRqd(c.DiaD, r.Fck, r.Fyk), 50), 40 * c.DiaD) }; StairDesign.BarsOf(fd, r); c.Line = fd;
        var p1 = fd.Bars[0].Path; var a = p1[^3]; var b = p1[^2]; var u = (b - a).Unit; var nn = u.Perp; double len = (b - a).Len; int n = (int)Math.Floor(len / c.SB + 1e-9) + 1; double back = c.DiaD / 2 + c.DiaB / 2; P2 Row(int i, double s) => a + u * (i * s);
        var main = new CurveSet { Bar = Straight(r, "tërthore poshtë", "kryesoret", c.DiaB, c.SB, n, f.B - 2 * cc, "nga muri në mur"), Cross = true }; for (int i = 0; i < n; i++) { var q = Row(i, c.SB) - nn * back; main.Lines.Add(new() { c.P(q.X, f.W0 + cc, q.Y), c.P(q.X, f.W1 - cc, q.Y) }); main.Marks.Add(q); } c.Sets.Add(main);
        int m = (int)Math.Floor((len - c.DiaB) / c.ST + 1e-9) + 1; double hh = T - 2 * cc - c.DiaT;
        foreach (var g in new[] { (H: c.Left!, Plus: true), (H: c.Right!, Plus: false) }.GroupBy(x => Num.K(x.H.T, 10)))
        {
            double emb = g.First().H.T - 30; var path = PathU(emb + c.Leg, hh); var set = new CurveSet { Bar = Bar("U nga muri", "sipër", "U", c.DiaT, c.ST, m * g.Count(), path, "lihen kur derdhet muri"), Cross = true, Top = true };
            // pranë kryesores, jo mbi të: një Ø më tutje përgjatë pjerrësisë
            foreach (var (h, plus) in g) for (int i = 0; i < m; i++) { var q = Row(i, c.ST) + u * c.DiaB - nn * (c.DiaD / 2 + c.DiaT / 2); double w0 = plus ? f.W1 + emb : f.W0 - emb, sg = plus ? -1 : 1; set.Lines.Add(path.Select(x => { var z = q + nn * x.Y; return c.P(z.X, w0 + sg * x.X, z.Y); }).ToList()); if (plus) { set.Marks.Add(q); set.Marks.Add(q + nn * hh); } } c.Sets.Add(set);
        }
        foreach (var x in fd.Bars.Where(x => x.Path.Count > 1 && !x.Name.StartsWith("shp") && !x.Name.StartsWith("shtesë")))
        {
            bool top = x.Name.StartsWith("sipër"); var bar = new PitBar { Name = x.Name.StartsWith("kryesoret") ? "përgjatë ecjes poshtë" : x.Name, Part = "shpërndarëse", Shape = x.Shape, Role = x.Role, Dia = x.Dia, Spacing = x.Spacing, Count = x.Count, Length = x.Length, Path = x.Path, Text = x.Text, Note = x.Note, Sketch = x.Sketch };
            var set = new CurveSet { Bar = bar, Top = top }; double mid = (f.W0 + f.W1) / 2; for (int i = 0; i < x.Count; i++) { double w = mid + (i - (x.Count - 1) / 2.0) * x.Spacing; set.Lines.Add(x.Path.Select(q => c.P(q.X, w, q.Y)).ToList()); } c.Sets.Add(set);
        }
        // mbajtëset sipër U-ve: përgjatë gjithë krahut, te secili mur
        int hold = (int)Math.Ceiling(c.Leg / 250 - 1e-6) + 1; double top0 = T - cc - c.DiaT - 4; var qa = a - nn * back + nn * (top0 - cc - c.DiaB / 2); var ca = qa; var cb = qa + u * len; var hp = new List<P2> { new(0, 0), new(len, 0) }; var hs = new CurveSet { Bar = Straight(r, "mbajtëse të U-ve sipër", "shpërndarëse", 8, 250, 2 * hold, len, "te çdo mur"), Top = true };
        foreach (int sd in new[] { 1, -1 }) for (int i = 0; i < hold; i++) { double off = Math.Min(i * 250, c.Leg - 25), w = sd > 0 ? f.W1 - 30 - off : f.W0 + 30 + off; hs.Lines.Add(new() { c.P(ca.X, w, ca.Y), c.P(cb.X, w, cb.Y) }); } c.Sets.Add(hs);
    }

    // ------------------------------------------------------------------------------------------------------------ pushimi

    static FormDesign Landing(VkProject p, Urim r, StairFlight flight, double thick, StairPlate plate, Holds held, string to)
    {
        var ld = Math.Abs(plate.T - thick) < 0.5 ? plate : plate.At(thick); var c = new FormDesign { F = flight, IsLanding = true, Cover = p.Info.CoverSlab, LevelTo = to, Concrete = r.Concrete ?? "", PLanding = Load(r, 25 * ld.T / 1000) }; Landing(c, r, ld, held); return c;
    }

    static void Landing(FormDesign c, Urim r, StairPlate ld, Holds held)
    {
        var f = c.F; bool low = f.Lower.Id == ld.Id; var o = low ? f.From : f.To; var pr = f.Dir.Perp; double w0 = ld.Outline.Min(q => (q - o).Dot(pr)), w1 = ld.Outline.Max(q => (q - o).Dot(pr)), D = ld.Depth, W = w1 - w0, cc = c.Cover, T = ld.T, z = ld.Z; var u = low ? f.Dir * -1 : f.Dir;
        var lf = new LandingForm { L = ld, O = o, U = u, Low = low, W0 = w0, W1 = w1 }; lf.Left = held.Along(o + pr * w1, o + pr * w1 + u * D, z, z); lf.Right = held.Along(o + pr * w0, o + pr * w0 + u * D, z, z); c.Landing = lf;
        double pd = Load(r, 25 * T / 1000), ps = 25 * T / 1000 + r.StairFinish + 0.3 * r.StairLive, fctm = Eurocode.Fctm(r.Fck), e = Ecm(r) / (1 + r.BeamCreep), dd = T - cc - 6; string where = "Pushimi"; var ch = c.Checks; double dist = r.StairDistDia, sd = r.StairDistSpacing;
        (double D, double S) Mesh(double m, bool main) => StairDesign.Pick(Math.Max(AsFor(r, m, dd), main ? AsMin(r, 1000, dd) : 0), new double[] { Math.Max(8, dist), 10, 12, 14, 16 }.Distinct(), new double[] { 200, 150, 125, 100 }.Where(s => s <= Math.Max(sd, 100) + 1e-6)) is var x ? (x.D, x.S) : default;
        void Bend(string name, double m, double l, double k, double ms, double dia, double s, double lim)
        {
            double have = Urim.Area(dia) * 1000 / s, need = AsFor(r, m, T - cc - dia / 2), sag = Curvature(ms, 1000, T, T - cc - dia / 2, have, fctm, e) * l * l * k;
            ch.Add(new($"{where}: {name} (MEd = {Num.F(m, "0.0")} kNm/m)", "EC2 6.1", $"Ø{dia:0}/{Num.Cm5(s)} = {have:0} mm²/m", $"≥ {need:0} mm²/m", have >= need - 1, "rrit t të pushimit")); ch.Add(new($"{where}: ulja", "EC2 7.4.1(4)", $"{Num.F(sag, "0.0")} mm", $"≤ {Num.F(lim, "0.0")} mm", sag <= lim + 0.05, "rrit t të pushimit"));
        }
        var end = f.Form == StairForm.Konsol ? held.End(o, u, w0, w1, z) : null; bool far = ld.SupportFound || ld.Supposed is not null; double Lm(double l) => l / 1000;
        if (lf.Left is not null && lf.Right is not null)
        {
            // mes dy mureve anësore, tërthor
            lf.Scheme = $"tërthor, {lf.Left.Name} – {lf.Right.Name}"; double l = W + Math.Min(T, lf.Left.T) / 2 + Math.Min(T, lf.Right.T) / 2; lf.Span = l; lf.M = pd * Lm(l) * Lm(l) / 8; var b = Mesh(lf.M, true); var t = Mesh(Math.Max(0.25 * lf.M, 0.5 * lf.M), false);
            Bend("tërthor poshtë", lf.M, l, 5.0 / 48, ps * Lm(l) * Lm(l) / 8, b.D, b.S, l / 250); CrossLanding(c, r, ld, b.D, b.S, t.D, t.S, cc, lf.Left, lf.Right); if (f.Form == StairForm.Konsol) Long(b.D, dist, sd, dist, sd); return;
        }
        if (far && (end is not null || lf.Left is not null || lf.Right is not null))
        {
            // shirita përgjatë, nga mbështetja e largët te brezi i fshehur i skajit të lirë; brezi del konsol nga muri (metoda e shiritave)
            var hold = lf.Left ?? lf.Right; double at = end?.At ?? (lf.Left is not null ? w1 : w0), arm = Math.Max(w1 - at, at - w0), l = D + T / 2; lf.Scheme = $"përgjatë, {(ld.SupportFound ? ld.Support : "tra 25×40 (i supozuar)")} – brezi mbi {end?.Name ?? hold!.Name}"; lf.Span = l; lf.M = pd * Lm(l) * Lm(l) / 8;
            var b = Mesh(lf.M, true); Bend("përgjatë poshtë", lf.M, l, 5.0 / 48, ps * Lm(l) * Lm(l) / 8, b.D, b.S, l / 250);
            double bw = Math.Clamp(D / 2, 400, 800), q = pd * Lm(l) / 2, mb = q * Lm(arm) * Lm(arm) / 2, vb = q * Lm(arm), need = AsFor(r, mb, dd - 2); var pick = new[] { 3, 4, 5, 6 }.SelectMany(n => new double[] { 12, 14, 16 }.Select(x => (N: n, D: x))).OrderBy(x => x.N * Urim.Area(x.D)).ThenBy(x => x.N).Where(x => x.N * Urim.Area(x.D) >= Math.Max(need, AsMin(r, bw, dd))).Select(x => ((int, double)?)x).FirstOrDefault() ?? (6, 16); lf.Band = (bw, mb, at, pick.Item1, pick.Item2);
            double have = pick.Item1 * Urim.Area(pick.Item2), sag = Curvature(ps * Lm(l) / 2 * Lm(arm) * Lm(arm) / 2, bw, T, dd - 2, have, fctm, e) * arm * arm / 4, vr = Vrd(r, bw, dd, have);
            ch.Add(new($"{where}: brezi te skaji i lirë (MEd = {Num.F(mb, "0.0")} kNm)", "EC2 6.1, 5.6.1", $"{pick.Item1}Ø{pick.Item2:0} = {have:0} mm²", $"≥ {need:0} mm²", have >= need - 1, "rrit t të pushimit ose vazhdo murin nën pushim")); ch.Add(new($"{where}: prerja e brezit te muri", "EC2 6.2.2", $"{Num.F(vb, "0.0")} kN", $"≤ {Num.F(vr, "0.0")} kN", vb <= vr + 0.05, "rrit t të pushimit")); ch.Add(new($"{where}: ulja e cepit", "EC2 7.4.1(4)", $"{Num.F(sag, "0.0")} mm", $"≤ {Num.F(2 * arm / 250, "0.0")} mm", sag <= 2 * arm / 250 + 0.05, "rrit t të pushimit"));
            CrossLanding(c, r, ld, dist, sd, dist, sd, cc + b.D, lf.Left, lf.Right); Long(b.D, b.D, b.S, dist, sd); Band(bw, pick.Item1, pick.Item2); return;
        }
        if (ld.SupportFound && ld.Support.StartsWith("muri"))
        {
            lf.Scheme = $"konsol nga {ld.Support}"; double l = D + T / 2; lf.Span = l; lf.M = pd * Lm(l) * Lm(l) / 2; var t = Mesh(lf.M, true); Bend("përgjatë sipër", lf.M, l, 0.25, ps * Lm(l) * Lm(l) / 2, t.D, t.S, 2 * l / 250);
            CrossLanding(c, r, ld, dist, sd, dist, sd, cc + t.D, null, null); Long(t.D, dist, sd, t.D, t.S); return;
        }
        lf.Scheme = "pa mbështetje"; ch.Add(new("Mbështetja e pushimit", "R-SH22", "pushim i lirë", "mure anash, ose mur te skaji i largët", false, "vizato murin ose traun që e mban pushimin")); CrossLanding(c, r, ld, dist, sd, dist, sd, cc, null, null); Long(dist, dist, sd, dist, sd);

        // përgjatë: poshtë dhe sipër në një shufër U, e mbyllur te skaji i lirë nga krahu
        void Long(double outer, double dB, double sB, double dT, double sT)
        {
            foreach (bool top in new[] { false, true })
            {
                double dia = top ? dT : dB, s = top ? sT : sB, zz = top ? z - cc - dia / 2 : z - T + cc + dia / 2, turn = T - 2 * cc - dia; int n = (int)Math.Floor((W - 2 * cc - dia) / s + 1e-9) + 1; var path = new List<P2> { new(D - cc, 0), new(cc + dia / 2, 0), new(cc + dia / 2, top ? -turn : turn) }; if (top) path = path.Select(q => q with { Y = q.Y + turn }).ToList();
                var set = new CurveSet { Bar = Bar(top ? "pushimi përgjatë sipër" : "pushimi përgjatë poshtë", "shpërndarëse", "L", dia, s, 0, path, "këmba te skaji i lirë"), Top = top }; double off = (W - (n - 1) * s) / 2, zl = z - T + cc + dia / 2;
                for (int i = 0; i < n; i++) { double w = w0 + off + i * s + (top ? dia : 0); var hit = Geo.Ray(ld.Outline, o + pr * w + u * 5, u); double dp = hit is { } x ? (x - o).Dot(u) : D; if (dp < 300) continue; set.Lines.Add(path.Select((q, j) => { var g = o + pr * w + u * (j == 0 ? dp - cc : q.X); return new P3(g.X, g.Y, zl + q.Y); }).ToList()); }
                set.Bar.Count = set.Lines.Count; if (set.Bar.Count > 0) c.Sets.Add(set);
            }
        }
        void Band(double bw, int n, double dia)
        {
            var set = new CurveSet { Bar = Straight(r, "brezi te skaji i lirë", "sipër", dia, 0, n, W - 2 * cc, "sipër, mbi murin"), Cross = true, Top = true }; for (int i = 0; i < n; i++) { double s = cc + 10 + dia / 2 + (bw - 2 * cc - dia) * i / Math.Max(1, n - 1); var a = o + u * s + pr * (w0 + cc); var b = o + u * s + pr * (w1 - cc); double zz = z - cc - 8 - dia / 2; set.Lines.Add(new() { new(a.X, a.Y, zz), new(b.X, b.Y, zz) }); set.Marks.Add(new((low ? 0 : f.Lh) + (low ? -s : s), zz - f.Z0)); } c.Sets.Add(set);
        }
    }

    // ------------------------------------------------------------------------------------------------------------ shufrat

    static PitBar Bar(string name, string part, string shape, double dia, double spacing, int count, List<P2> path, string note = "") => new()
    {
        Name = name, Part = part, Shape = shape, Role = BarRole.Long, Dia = dia, Spacing = spacing, Count = count, Length = Num.Up(Enumerable.Range(1, path.Count - 1).Sum(i => (path[i] - path[i - 1]).Len), 50), Path = path, Text = StairDesign.SegText(path), Note = note, Sketch = Edit.DrawnBars.ProfileSketch(path, false),
    };
    /// <summary>Shufra U me krahë të barabartë, me gjatësi të plotë në 5 cm.</summary>
    static List<P2> PathU(double leg, double h) { leg = (Num.Up(2 * leg + h - 5, 50) - h) / 2; return new() { new(leg, 0), new(0, 0), new(0, h), new(leg, h) }; }
    static PitBar Straight(Urim r, string name, string part, double dia, double spacing, int count, double len, string note = "") => Bar(name, part, "drejt", dia, spacing, count, new List<P2> { new(0, 0), new(Num.Up(len - 25, 50), 0) }, note);
    /// <summary>Stafa e mbyllur b×h (përmasat jashtë–jashtë), grepat 135°.</summary>
    static PitBar Loop(Urim r, string name, string part, double dia, double spacing, int count, double b, double h, string note = "")
    {
        var o = new List<P2> { new(0, 0), new(b, 0), new(b, h), new(0, h) }; return new() { Name = name, Part = part, Shape = "stafe", Role = BarRole.Stirrup, Dia = dia, Spacing = spacing, Count = count, Length = JoistDesign.StirrupLen(r, b, h, (int)dia), Path = o, Sketch = JoistDesign.StirrupAxis(b, h, dia), Text = $"{Num.Cm5(b)}×{Num.Cm5(h)}", Note = note };
    }

    /// <summary>Numrat vazhdojnë nëpër të gjithë krahët e një shkalle; e njëjta shufër ka një numër të vetëm.</summary>
    static void Number(IEnumerable<FormDesign> l)
    {
        int nr = 1; var seen = new Dictionary<string, int>();
        foreach (var c in l) foreach (var b in c.Bars) { string k = $"{b.Dia}|{b.Shape}|{b.Role}|{Num.K(b.Length)}|{string.Join(";", b.Sketch.Select(q => $"{Num.K(q.X, 5)},{Num.K(q.Y, 5)}"))}"; if (!seen.TryGetValue(k, out int n)) seen[k] = n = nr++; b.Nr = n; }
    }
}
