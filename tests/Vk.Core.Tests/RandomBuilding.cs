using System.Globalization;
using System.Text.Json.Nodes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;

namespace Vk.Core.Tests;

/// <summary>
/// Ndërtesë e rastësishme, e vizatuar me mjetet e programit (PlanScript, PlanEditor) si nga një përdorues: akset, format dhe seksionet e kolonave,
/// trarë ose soletë pa trarë, traveta, kafaz me derë, mure, konsolë, shkallë, bazament dhe një nga katër llojet e themelit. I njëjti numër jep
/// gjithmonë të njëjtën ndërtesë.
/// </summary>
static class RandomBuilding
{
    static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    public sealed class Info { public List<string> Said = new(); public string Text = ""; }

    public static PlanSession Make(int seed, Info inf)
    {
        var q = new Random(seed); double U(double a, double b, double st) => Math.Round((a + q.NextDouble() * (b - a)) / st) * st; T Pick<T>(params T[] a) => a[q.Next(a.Length)]; bool P(double x) => q.NextDouble() < x;
        int nx = q.Next(2, 6), ny = q.Next(1, 5); bool flat = P(0.2), joist = !flat && P(0.2);
        double st = Pick(0.05, 0.25, 0.5); var sx = Enumerable.Range(0, nx).Select(_ => U(3.2, flat ? 7 : 8, st)).ToArray(); var sy = Enumerable.Range(0, ny).Select(_ => U(3.2, flat ? 7 : 7.5, st)).ToArray();
        var spec = new StartSpec { Name = $"PROVA {seed}", X = string.Join(" ", sx.Select(F)), Y = string.Join(" ", sy.Select(F)), Above = q.Next(0, 7), Below = Pick(0, 0, 1, 1, 2), Roof = P(0.8), Ground = U(3000, 4600, 50), Height = U(2720, 3500, 10), Under = U(2800, 3600, 50), Depth = U(800, 1800, 50), Concrete = Pick("C25/30", "C30/37", "C35/45") };
        var r = Urim.Default.Copy(); var s = new PlanSession(NewProject.Create(spec), new PlanFile(), null, r);
        var xs = new List<double> { 0 }; foreach (var d in sx) xs.Add(xs[^1] + d * 100); var ys = new List<double> { 0 }; foreach (var d in sy) ys.Add(ys[^1] + d * 100);
        void Do(string what, string json, string lvl = "PERDHE") { var (ok, t) = PlanScript.Run(s, JsonNode.Parse("[" + json + "]")!.AsArray(), lvl); if (!ok) inf.Said.Add($"{what} {lvl}: {t}"); }
        // forma: drejtkëndësh, L ose me një cep të prerë
        bool ell = nx >= 3 && ny >= 2 && P(0.35); int ex = ell ? q.Next(1, nx) : nx, ey = ell ? q.Next(1, ny) : ny; bool In(int i, int j) => i <= ex || j <= ey; bool Bay(int i, int j) => i < ex || j < ey;
        // kafazi dhe shkalla në dy fusha të ndryshme
        var bays = (from i in Enumerable.Range(0, nx) from j in Enumerable.Range(0, ny) where Bay(i, j) && sx[i] >= 3.2 && sy[j] >= 3.2 select (i, j)).OrderBy(_ => q.Next()).ToList();
        int cb = Pick(30, 35, 40, 50, 60), ch = Pick(cb, cb, cb + 10, cb + 20, cb + 30); int bb = Pick(25, 30, 30, 40), bh = Pick(40, 45, 50, 60); if (P(0.15)) { bb = Pick(60, 70, 80); bh = 30; }
        bool round = P(0.12), turned = P(0.3); string shape = P(0.08) ? "l" : "";
        for (int i = 0; i <= nx; i++) for (int j = 0; j <= ny; j++) if (In(i, j))
        {
            bool swap = turned && (i + j) % 2 == 1; string dims = round ? $"\"b\":{cb}" : shape == "l" && (i == 0 || i == nx) && (j == 0 || j == ny) ? $"\"b\":{cb + 30},\"h\":{cb + 30},\"t\":25,\"shape\":\"l\"" : $"\"b\":{(swap ? ch : cb)},\"h\":{(swap ? cb : ch)}";
            Do("kolona", $"{{\"do\":\"add_column\",{dims},\"x\":{F(xs[i])},\"y\":{F(ys[j])}}}");
        }
        var edge = new HashSet<(int, int)>(from i in Enumerable.Range(0, nx) from j in new[] { 0, ny } where In(i, j) && In(i + 1, j) && P(0.7) select (i, j));
        void Beams(string lvl)
        {
            if (!flat) Do("trarët", $"{{\"do\":\"add_beam\",\"at\":\"axes\",\"b\":{bb},\"h\":{bh}}}", lvl);
            else foreach (var (i, j) in edge) Do("trau", $"{{\"do\":\"add_beam\",\"b\":{bb},\"h\":{bh},\"x\":{F(xs[i])},\"y\":{F(ys[j])},\"x2\":{F(xs[i + 1])},\"y2\":{F(ys[j])}}}", lvl);
        }
        Beams("PERDHE");
        string note = "";
        if (bays.Count > 1 && P(0.7))
        {
            var (i, j) = bays[0]; bays.RemoveAt(0); int t = Pick(20, 25, 30); double w = Math.Min(sx[i] * 100 - 80, U(180, 260, 5)), d = Math.Min(sy[j] * 100 - 80, U(180, 280, 5)); double x0 = P(0.4) ? xs[i] : xs[i] + 40, y0 = P(0.4) ? ys[j] : ys[j] + 40, x1 = x0 + w, y1 = y0 + d;
            string W(double a, double b, double c, double e) => $"{{\"do\":\"add_wall\",\"b\":{t},\"x\":{F(a)},\"y\":{F(b)},\"x2\":{F(c)},\"y2\":{F(e)}}}";
            Do("kafazi", string.Join(",", W(x0, y0, x1, y0), W(x1, y0, x1, y1), W(x1, y1, x0, y1), W(x0, y1, x0, y0)));
            var lv = PlanScript.LevelOf(s.Live, "PERDHE")!; var pl = PlanLevel.Of(s.Live, lv); var door = s.Live.Of(Cat.Wall).Where(e => Math.Abs((e.P1.Y + e.P2.Y) / 2 - y0 * 10) < 5 && Math.Abs(e.P1.Y - e.P2.Y) < 5 && Math.Abs((e.P1.X + e.P2.X) / 2 - (x0 + x1) * 5) < 50).Select(e => e.Id).FirstOrDefault(i => pl.Get(i) is not null);
            if (door is not null) Do("dera", $"{{\"do\":\"add_opening\",\"id\":\"{door}\",\"kind\":\"door\",\"w\":{Pick(90, 100, 110)},\"h\":{Pick(210, 220, 230)},\"x\":{F((x0 + x1) / 2)},\"y\":{F(y0)}}}"); else inf.Said.Add("dera: nuk u gjet muri");
            note += $" kafaz {w}x{d} t{t}";
        }
        if (P(0.5))
        {
            // mur sizmik mes dy kolonave, ndonjëherë me dritare
            int j = Pick(0, ny), i = q.Next(nx); if (In(i, j) && In(i + 1, j)) { Do("muri", $"{{\"do\":\"add_wall\",\"b\":{Pick(20, 25, 30)},\"x\":{F(xs[i])},\"y\":{F(ys[j])},\"x2\":{F(xs[i + 1])},\"y2\":{F(ys[j])}}}"); note += " mur"; }
            int k = Pick(0, nx), m = q.Next(ny); if (P(0.5) && In(k, m) && In(k, m + 1)) { Do("muri", $"{{\"do\":\"add_wall\",\"b\":{Pick(20, 25, 30)},\"x\":{F(xs[k])},\"y\":{F(ys[m])},\"x2\":{F(xs[k])},\"y2\":{F(ys[m + 1])}}}"); note += " murY"; }
        }
        int hs = flat ? Pick(22, 25, 28) : Pick(15, 16, 18, 20); var jk = Pick(SlabKind.JoistCross, SlabKind.JoistOne); int jh = Pick(250, 300); bool whole = P(0.6);
        void Slabs(string lvl)
        {
            var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, lvl)!) { All = true, SlabH = hs * 10 }; if (joist) { ed.NewSlab = jk; ed.SlabH = jh; }
            if (whole) { if (!ed.FillBay(default, true)) inf.Said.Add($"soleta e katit {lvl}: " + ed.Message); }
            else foreach (var (i, j) in (from i in Enumerable.Range(0, nx) from j in Enumerable.Range(0, ny) where Bay(i, j) select (i, j))) if (!new[] { (0.5, 0.5), (0.8, 0.8), (0.2, 0.8), (0.8, 0.2), (0.2, 0.2) }.Any(q => ed.FillBay(new P2((xs[i] + (xs[i + 1] - xs[i]) * q.Item1) * 10, (ys[j] + (ys[j + 1] - ys[j]) * q.Item2) * 10 + 100)))) inf.Said.Add($"soleta {lvl} {i},{j}: " + ed.Message);
        }
        Slabs("PERDHE");
        var more = new List<(string What, string Json, bool Stair)>();
        if (P(0.35)) { int i = q.Next(ell ? ex : nx); var js = $"{{\"do\":\"add_cantilever\",\"x\":{F((xs[i] + xs[i + 1]) / 2)},\"y\":{F(ys[ell ? 0 : Pick(0, ny)])},\"out\":{Pick(100, 120, 150, 180)},\"whole\":{(P(0.5) ? "true" : "false")}}}"; Do("konsola", js); more.Add(("konsola", js, false)); note += " konsolë"; }
        if (bays.Count > 0 && P(0.7) && spec.Above > 0)
        {
            var (i, j) = bays[0]; bays.RemoveAt(0); double w = sx[i] * 100, d = sy[j] * 100; double a = Math.Min(260, w - 60), b = Math.Min(U(440, 560, 10), d - 60); if (b < 430 && w - 60 >= 430) (a, b) = (Math.Min(520, w - 60), Math.Min(260, d - 60));
            var js = $"{{\"do\":\"add_stair\",\"shape\":\"u\",\"x\":{F(xs[i] + 30)},\"y\":{F(ys[j] + 30)},\"x2\":{F(xs[i] + 30 + a)},\"y2\":{F(ys[j] + 30 + b)}}}"; Do("shkalla", js); more.Add(("shkalla", js, true)); note += " shkallë";
        }
        // katet e tjera: "Kopjo në kate", ose të vizatuara më vete (KATI 1 vlen për gjithë katet tip)
        var top = s.Live.Levels.MaxBy(l => l.Elev)!; var low = s.Live.Levels.MinBy(l => l.Elev)!; var other = s.Live.Levels.Where(l => l.Name != "PERDHE" && l.Id != low.Id && l.Tip.Length == 0).OrderBy(l => l.Elev).ToList();
        if (P(0.5))
        {
            var lv = PlanScript.LevelOf(s.Live, "PERDHE")!; var ids = PlanLevel.Of(s.Live, lv).Els.Where(e => e.Cat is Cat.Beam or Cat.Slab).Select(e => e.Id).Distinct().ToList();
            var names = s.Live.Levels.Where(l => l.Name != "PERDHE" && l.Id != low.Id).Select(l => $"\"{l.Name}\""); if (ids.Count > 0 && names.Any()) Do("kopjo", $"{{\"do\":\"copy_to_levels\",\"ids\":[{string.Join(",", ids.Select(x => $"\"{x}\""))}],\"to\":[{string.Join(",", names)}]}}"); note += " kopjuar";
            foreach (var l in other.Where(l => l.Id != top.Id)) foreach (var x in more.Where(x => x.Stair)) Do(x.What, x.Json, l.Name);
        }
        else foreach (var l in other) { Beams(l.Name); Slabs(l.Name); foreach (var x in more.Where(x => !x.Stair || l.Id != top.Id)) Do(x.What, x.Json, l.Name); }
        if (spec.Below > 0 && P(0.8)) { Do("bazamenti", $"{{\"do\":\"add_wall\",\"basement\":true,\"b\":{Pick(25, 30)},\"points\":[{string.Join(",", Ring().Select(c => $"[{F(xs[c.Item1])},{F(ys[c.Item2])}]"))}]}}"); note += " bazament"; }
        IEnumerable<(int, int)> Ring() => ell ? new[] { (0, 0), (nx, 0), (nx, ey), (ex, ey), (ex, ny), (0, ny), (0, 0) } : new[] { (0, 0), (nx, 0), (nx, ny), (0, ny), (0, 0) };
        // themelet
        string fund = "";
        {
            var ed = new PlanEditor(s, PlanScript.LevelOf(s.Live, "PERDHE")!) { All = true }; ed.OpenFound(); ed.SetTool(PlanTool.Found); int kind = q.Next(4); ed.Detailed = PlanSession.Build(s.Live, new PlanFile(), s.Rules, new ManualFile()).P;
            void Put(FoundMode m) { ed.FoundMode = m; int n = ed.FoundAll.Count; if (n == 0) { inf.Said.Add($"{m}: asnjë propozim · {ed.Prompt}"); return; } int v = s.Version; ed.Key("Enter"); if (s.Version == v) inf.Said.Add($"{m}: nuk u vendos · {ed.Message}"); }
            switch (kind)
            {
                case 0: fund = "radier"; Put(FoundMode.Raft); break;
                case 1: fund = "radier+pilota"; Put(FoundMode.Raft); Put(FoundMode.PileGrid); break;
                case 2: fund = "themele"; Put(FoundMode.Pads); if (s.Live.Of(Cat.Wall).Any()) Put(FoundMode.Strips); break;
                default: fund = "koka"; Put(FoundMode.Caps); if (s.Live.Of(Cat.Wall).Any()) Put(FoundMode.WallCaps); break;
            }
        }
        inf.Text = $"#{seed} {nx}x{ny}{(ell ? $" L({ex},{ey})" : "")} [{spec.X}|{spec.Y}] mbi {spec.Above} nën {spec.Below} · K{cb}x{ch}{(round ? " rreth" : "")}{(shape == "l" ? " +L" : "")} T{bb}x{bh}{(flat ? " PA TRARË" : "")}{(joist ? " traveta" : "")} S{hs}{note} · {fund} · {spec.Concrete} · {s.Live.Elements.Count} el";
        return s;
    }
}
