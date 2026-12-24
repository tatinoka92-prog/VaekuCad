using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Sources;

/// <summary>
/// IFC-ja e eksportuar nga Revit-i (IFC2x3 ose IFC4) si plotësim i modelit: elementet njihen nga id-ja e Revit-it (Tag) dhe marrin
/// çfarë mungon te vk_cad.json – dyert dhe dritaret e mureve, boshtin e mureve me hark, klasën e betonit – dhe vendin e trupit:
/// trari ose muri që te Revit-i është zhvendosur nga vija e vendosjes shkon aty ku është trupi, konturi i soletës merret nga trupi kur ndryshon.
/// </summary>
public static partial class RevitIfc
{
    public sealed class Result
    {
        /// <summary>Elementet e IFC-së me id të Revit-it, sa prej tyre gjenden te modeli dhe sa elemente të modelit mungojnë te IFC-ja.</summary>
        public int InIfc, Matched, Missing;
        public int Openings, WallsWithOpenings, Curved, Concrete;
        /// <summary>Trarë dhe mure që u zhvendosën te vendi i trupit; soletat që morën konturin e IFC-së.</summary>
        public int Moved, Outlines;
        /// <summary>Konturet e planeve K-SP përballë prerjeve të IFC-së (vetëm te Complete).</summary>
        public PlanCheck? Plan { get; internal set; }
        /// <summary>Hapje në gjithë lartësinë e murit: prerjet nga kolonat, jo dyer.</summary>
        public int FullHeight;
        public Dictionary<string, int> Classes { get; } = new();
        public List<string> Log { get; } = new();
        public bool Any => Openings + Curved + Concrete + Moved + Outlines > 0;
        public string Text => string.Join("\n", Log);
    }

    static readonly Regex Class = new(@"C\s?\d{2,3}\s?/\s?\d{2,3}");

    /// <summary>Kopja e plotësuar e modelit: lexon vk_cad.json dhe IFC-në, shkruan skedarin e ri.</summary>
    public static Result Complete(string json, string ifc, string output)
    {
        var p = VkJson.Load(json); var r = Apply(p, ifc);
        if (r.Any) VkJson.Save(p, output);
        var plan = Pipeline.Load(r.Any ? output : json, null, new List<string>());
        r.Plan = Compare(plan, ifc, Urim.Default); r.Log.Add(r.Plan.Text);
        return r;
    }

    public static Result Apply(VkProject p, string path)
    {
        var f = Step.Read(path); var r = new Result();
        double mm = f.LengthUnit() * 1000, rad = f.AngleUnit();
        var byId = p.Elements.Where(e => e.Id.Length > 0).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        var items = Items(f);
        if (items.Count == 0) throw new InvalidDataException("IFC-ja nuk ka elemente me id të Revit-it (Tag). Eksportoje nga Revit-i: File → Export → IFC.");
        r.InIfc = items.Count; r.Matched = items.Keys.Count(byId.ContainsKey); r.Missing = byId.Keys.Count(k => !items.ContainsKey(k));
        if (r.Matched == 0) throw new InvalidDataException("Asnjë element i IFC-së nuk ka të njëjtën id me modelin: IFC-ja është e një projekti tjetër.");
        var fit = Fit(f, items, byId, mm);
        r.Log.Add($"IFC: {r.Matched} elemente u njohën nga id-ja e Revit-it" + (r.Missing > 0 ? $", {r.Missing} elemente të modelit nuk janë te IFC-ja" : "") + ".");

        // ---- muret me hark
        foreach (var (tag, it) in items)
        {
            if (!byId.TryGetValue(tag, out var e) || e.Cat != Cat.Wall || e.Path is not null) continue;
            var ax = Axis(f, it.E, mm, rad)?.Select(q => fit.Of(q)).ToList();
            if (ax is not { Count: >= 3 } || CurveAxis.Through(ax.Select(q => q.XY).ToList()) is null) continue;
            // vetëm harku i po këtij muri: skajet afër P1 dhe P2 të modelit (muri i zhvendosur e mban formën e harkut)
            double d0 = (ax[0].XY - e.P1.XY).Len + (ax[^1].XY - e.P2.XY).Len, d1 = (ax[^1].XY - e.P1.XY).Len + (ax[0].XY - e.P2.XY).Len;
            if (d1 < d0) ax.Reverse();
            double c0 = (e.P2.XY - e.P1.XY).Len, c1 = (ax[^1].XY - ax[0].XY).Len;
            if (Math.Abs(c0 - c1) > Math.Max(300, 0.1 * c0)) continue;
            e.Path = ax.Select(q => new P3(Math.Round(q.X, 1), Math.Round(q.Y, 1), e.P1.Z)).ToList(); r.Curved++;
        }

        Place(p, Bodies(f, items, byId, fit, mm), byId, r);

        // ---- hapjet e mureve
        var wallOf = items.ToDictionary(x => x.Value.Ref, x => x.Key); var had = byId.Values.Where(e => e.Openings.Count > 0).ToHashSet();
        foreach (var (_, rel) in f.Of("IFCRELVOIDSELEMENT"))
        {
            if (rel.A.Count < 6 || rel.A[4] is not Step.Ref w || rel.A[5] is not Step.Ref o || !wallOf.TryGetValue(w.Id, out var tag) || !byId.TryGetValue(tag, out var e)) continue;
            if (e.Cat != Cat.Wall || had.Contains(e) || f.Get(o) is not { } oe) continue;
            var pts = Points(f, oe, mm).Select(fit.Of).ToList(); if (pts.Count < 4) continue;
            var ax = CurveAxis.Of(e); P2 a = e.P1.XY, u = (e.P2.XY - a).Unit; double L = ax?.Len ?? (e.P2.XY - a).Len, z = Math.Min(e.P1.Z, e.P2.Z), H = e.H;
            var us = pts.Select(q => ax?.Local(q.XY).X ?? (q.XY - a).Dot(u)).ToList();
            double u0 = Math.Max(0, us.Min()), u1 = Math.Min(L, us.Max()), z0 = Math.Max(0, pts.Min(q => q.Z) - z), z1 = Math.Min(H, pts.Max(q => q.Z) - z);
            if (u1 - u0 < 200 || z1 - z0 < 200) continue;
            if (z0 < 50 && z1 > H - 50) { r.FullHeight++; continue; }
            bool door = z0 < 100;
            var op = new Opening { Offset = Math.Round(u0 / 5) * 5, Width = Math.Round((u1 - u0) / 5) * 5, Sill = door ? 0 : Math.Round(z0 / 5) * 5, Head = Math.Round(z1 / 5) * 5, Kind = door ? "derë" : "dritare" };
            if (e.Openings.Any(x => Math.Abs(x.Offset - op.Offset) < 20 && Math.Abs(x.Sill - op.Sill) < 20 && Math.Abs(x.Head - op.Head) < 20)) continue;
            e.Openings.Add(op); r.Openings++;
        }
        foreach (var e in byId.Values.Where(e => e.Openings.Count > 0 && !had.Contains(e))) { e.Openings.Sort((x, y) => x.Offset.CompareTo(y.Offset)); r.WallsWithOpenings++; }

        // ---- betoni: i elementit, përndryshe i tipit të tij
        var mat = new Dictionary<long, string>();
        foreach (var (_, rel) in f.Of("IFCRELASSOCIATESMATERIAL"))
            if (rel.A.Count > 5 && rel.A[4] is List<object?> objs && rel.A[5] is Step.Ref m && ClassOf(f, m, 0) is { } c)
                foreach (var o in objs.OfType<Step.Ref>()) mat.TryAdd(o.Id, c);
        foreach (var (_, rel) in f.Of("IFCRELDEFINESBYTYPE"))
            if (rel.A.Count > 5 && rel.A[4] is List<object?> objs && rel.A[5] is Step.Ref t && mat.TryGetValue(t.Id, out var c))
                foreach (var o in objs.OfType<Step.Ref>()) mat.TryAdd(o.Id, c);
        foreach (var (tag, it) in items)
        {
            if (!byId.TryGetValue(tag, out var e) || !mat.TryGetValue(it.Ref, out var c)) continue;
            r.Classes[c] = r.Classes.GetValueOrDefault(c) + 1;
            if (!Class.IsMatch(e.Material)) { e.Material = c; r.Concrete++; }
        }

        if (r.Moved > 0) r.Log.Add($"Vendi i trupit: {r.Moved} trarë/mure që te Revit-i janë zhvendosur nga vija e vendosjes.");
        if (r.Outlines > 0) r.Log.Add($"Konturi nga IFC-ja: {r.Outlines} soleta.");
        if (r.Openings > 0) r.Log.Add($"Hapjet: {r.Openings} dyer/dritare te {r.WallsWithOpenings} mure" + (r.FullHeight > 0 ? $" ({r.FullHeight} prerje nga kolonat nuk u morën si dyer)" : "") + ".");
        if (r.Curved > 0) r.Log.Add($"Muret me hark: {r.Curved}.");
        if (r.Concrete > 0) r.Log.Add("Betoni i elementeve: " + string.Join(", ", r.Classes.OrderByDescending(x => x.Value).Select(x => $"{x.Key} te {x.Value}")) + ".");
        if (!r.Any) r.Log.Add("Modeli i ka tashmë të gjitha: nuk u ndryshua asgjë.");
        return r;
    }

    static string? ClassOf(Step f, Step.Ref at, int depth)
    {
        if (depth > 5 || f.Get(at) is not { } e || !e.Type.StartsWith("IFCMATERIAL")) return null;
        foreach (var x in Flat(e.A))
        {
            if (x is string s && Class.Match(s) is { Success: true } m) return m.Value.Replace(" ", "");
            if (x is Step.Ref n && ClassOf(f, n, depth + 1) is { } c) return c;
        }
        return null;
    }
    static IEnumerable<object?> Flat(IEnumerable<object?> a) => a.SelectMany(x => x is List<object?> l ? Flat(l) : new[] { x });

    // ================================================================= vendi

    /// <summary>Kthimi nga koordinatat e IFC-së te ato të modelit (origjina e projektit, e përbashkët ose e brendshme).</summary>
    readonly record struct Frame(P2 From, P2 To, double Rot, double Dz)
    {
        public P3 Of(P3 q) { var a = To + (q.XY - From).Rot(Rot); return new P3(a.X, a.Y, q.Z + Dz); }
    }

    /// <summary>Kolonat (mesi i trupit) në të dy modelet japin zhvendosjen dhe kthimin; pa to, boshtet e mureve; kur përputhen, asnjë.</summary>
    static Frame Fit(Step f, Dictionary<string, (long Ref, Step.Ent E)> items, Dictionary<string, Element> byId, double mm)
    {
        var pr = new List<(P3 I, P3 M)>();
        foreach (var (tag, it) in items)
            if (byId.TryGetValue(tag, out var e) && e.Cat == Cat.Column && Points(f, it.E, mm) is { Count: >= 4 } q)
                pr.Add((new P3((q.Min(x => x.X) + q.Max(x => x.X)) / 2, (q.Min(x => x.Y) + q.Max(x => x.Y)) / 2, q.Min(x => x.Z)), new P3(e.P1.X, e.P1.Y, Math.Min(e.P1.Z, e.P2.Z))));
        if (pr.Count < 3)
        {
            pr.Clear();
            foreach (var (tag, it) in items)
                if (byId.TryGetValue(tag, out var e) && e.Cat == Cat.Wall && Axis(f, it.E, mm, f.AngleUnit()) is { Count: >= 2 } q) { pr.Add((q[0], e.P1)); pr.Add((q[^1], e.P2)); }
        }
        var none = new Frame(new(0, 0), new(0, 0), 0, 0);
        if (pr.Count < 3) return none;
        double Mid(IEnumerable<double> v) { var s = v.OrderBy(x => x).ToList(); return s[s.Count / 2]; }
        if (Mid(pr.Select(x => (x.I.XY - x.M.XY).Len)) < 20 && Math.Abs(Mid(pr.Select(x => x.I.Z - x.M.Z))) < 20) return none;
        // një element i zhvendosur vetëm te njëri model nuk e lëviz vendin e të tjerëve: numërohen ata që pajtohen
        if (pr.Count >= 4 && Agree(pr) is { } same) pr = same;
        P2 ci = new(pr.Average(x => x.I.X), pr.Average(x => x.I.Y)), cm = new(pr.Average(x => x.M.X), pr.Average(x => x.M.Y));
        double dot = pr.Sum(x => (x.I.XY - ci).Dot(x.M.XY - cm)), cr = pr.Sum(x => (x.I.XY - ci).Cross(x.M.XY - cm)), rot = Math.Atan2(cr, dot);
        var fr = new Frame(ci, cm, Math.Abs(rot) < 1e-5 ? 0 : rot, Mid(pr.Select(x => x.M.Z - x.I.Z)));
        double err = Mid(pr.Select(x => (fr.Of(x.I).XY - x.M.XY).Len));
        if (err > 100) throw new InvalidDataException($"Vendet e kolonave te IFC-ja nuk përputhen me modelin (ndryshim {err / 1000:0.00} m): IFC-ja është e një versioni tjetër të projektit.");
        return fr;
    }

    /// <summary>Çiftet që i shpjegon i njëjti vend (brenda 2 cm) kur janë më shumë se gjysma e të gjithëve; përndryshe null.</summary>
    static List<(P3 I, P3 M)>? Agree(List<(P3 I, P3 M)> pr)
    {
        List<(P3 I, P3 M)>? best = null; int n = pr.Count, step = Math.Max(1, n / 12);
        for (int i = 0; i < n; i += step)
        {
            // dyshja: elementi dhe më i largëti prej tij; te modelet e vogla provohen të gjitha
            var with = n <= 12 ? Enumerable.Range(0, n).Where(j => j != i) : new[] { Enumerable.Range(0, n).MaxBy(j => (pr[j].I.XY - pr[i].I.XY).Len), (i + n / 2) % n }.Where(j => j != i);
            foreach (int j in with)
            {
                P2 u = pr[j].I.XY - pr[i].I.XY, v = pr[j].M.XY - pr[i].M.XY; if (u.Len < 500 || Math.Abs(u.Len - v.Len) > 20) continue;
                var fr = new Frame(pr[i].I.XY, pr[i].M.XY, Math.Atan2(u.Cross(v), u.Dot(v)), 0); var ok = pr.Where(x => (fr.Of(x.I).XY - x.M.XY).Len < 20).ToList();
                if (ok.Count > (best?.Count ?? 0)) best = ok;
            }
        }
        return best is { Count: >= 3 } b && b.Count * 2 > n ? b : null;
    }

    // ================================================================= gjeometria

    /// <summary>Boshti i murit (paraqitja "Axis") në koordinatat e IFC-së, mm.</summary>
    static List<P3>? Axis(Step f, Step.Ent wall, double mm, double rad)
    {
        if (wall.A[6] is not Step.Ref sh || f.Get(sh) is not { } ps || ps.A.LastOrDefault() is not List<object?> reps) return null;
        var pl = f.Placement(wall.A[5] as Step.Ref);
        foreach (var rr in reps.OfType<Step.Ref>())
            if (f.Get(rr) is { } rep && rep.A.Count > 3 && rep.A[1] is "Axis" && rep.A[3] is List<object?> its)
            {
                var res = its.OfType<Step.Ref>().SelectMany(c => Curve(f, c, rad)).Select(q => pl.Of(q) * mm).ToList();
                return res.Count >= 2 ? res : null;
            }
        return null;
    }

    static List<P3> Curve(Step f, Step.Ref at, double rad)
    {
        var res = new List<P3>(); if (f.Get(at) is not { } c) return res;
        switch (c.Type)
        {
            case "IFCPOLYLINE": foreach (var q in ((List<object?>)c.A[0]!).OfType<Step.Ref>()) res.Add(f.Pt(q)); break;
            case "IFCINDEXEDPOLYCURVE":
                if (c.A[0] is Step.Ref l && f.Get(l) is { } list && list.A[0] is List<object?> co)
                    foreach (var q in co.OfType<List<object?>>()) res.Add(new P3(Step.D(q[0]), Step.D(q[1]), q.Count > 2 ? Step.D(q[2]) : 0));
                break;
            case "IFCCOMPOSITECURVE":
                foreach (var s in ((List<object?>)c.A[0]!).OfType<Step.Ref>())
                    if (f.Get(s) is { } seg && seg.A.Count > 2 && seg.A[2] is Step.Ref par)
                    {
                        var q = Curve(f, par, rad); if (seg.A[1] is Step.Enum { V: "F" }) q.Reverse();
                        if (res.Count > 0 && q.Count > 0 && (q[0] - res[^1]).Len < 1e-3) q.RemoveAt(0);
                        res.AddRange(q);
                    }
                break;
            case "IFCTRIMMEDCURVE" when c.A[0] is Step.Ref b && f.Get(b) is { Type: "IFCCIRCLE" or "IFCELLIPSE" } ci:
            {
                var pos = f.Axis2(ci.A[0] as Step.Ref); double rx = Step.D(ci.A[1]), ry = ci.Type == "IFCELLIPSE" ? Step.D(ci.A[2]) : rx;
                double? T(object? v)
                {
                    foreach (var x in v as List<object?> ?? new())
                    {
                        if (x is Step.Typed { Type: "IFCPARAMETERVALUE" } t) return Step.D(t.A[0]) * rad;
                        if (x is Step.Ref pr) { var q = pos.Inv(f.Pt(pr)); return Math.Atan2(q.Y / ry, q.X / rx); }
                    }
                    return null;
                }
                if (T(c.A[1]) is not { } t0 || T(c.A[2]) is not { } t1) break;
                bool same = c.A[3] is not Step.Enum { V: "F" };
                double sw = same ? t1 - t0 : t0 - t1; sw -= 2 * Math.PI * Math.Floor(sw / (2 * Math.PI)); if (sw < 1e-9) sw = 2 * Math.PI;
                int n = Math.Max(4, (int)Math.Ceiling(sw / (Math.PI / 36)));
                for (int i = 0; i <= n; i++) { double t = t0 + (same ? 1 : -1) * sw * i / n; res.Add(pos.Of(new P3(rx * Math.Cos(t), ry * Math.Sin(t), 0))); }
                break;
            }
            case "IFCTRIMMEDCURVE":     // vijë e drejtë me dy pika
                foreach (var v in new[] { c.A[1], c.A[2] }) if ((v as List<object?>)?.OfType<Step.Ref>().FirstOrDefault() is { } q) res.Add(f.Pt(q));
                break;
        }
        return res;
    }

    /// <summary>Pikat e trupit të hapjes (ekstrudim, Brep ose bllok) në koordinatat e IFC-së, mm.</summary>
    static List<P3> Points(Step f, Step.Ent e, double mm)
    {
        var res = new List<P3>();
        if (e.A[6] is not Step.Ref sh || f.Get(sh) is not { } ps || ps.A.LastOrDefault() is not List<object?> reps) return res;
        var pl = f.Placement(e.A[5] as Step.Ref);
        foreach (var rr in reps.OfType<Step.Ref>())
            if (f.Get(rr) is { } rep && rep.A.Count > 3 && ((rep.A[1] as string) is "Body" or null) && rep.A[3] is List<object?> its)
                foreach (var it in its.OfType<Step.Ref>()) Body(it, Trans.One, 0);
        return res.Select(q => pl.Of(q) * mm).ToList();

        void Body(Step.Ref at, Trans tr, int depth)
        {
            if (depth > 8 || f.Get(at) is not { } b) return;
            switch (b.Type)
            {
                case "IFCEXTRUDEDAREASOLID":
                {
                    var pos = f.Axis2(b.A[1] as Step.Ref); var dir = f.Dir(b.A[2] as Step.Ref) ?? new P3(0, 0, 1); double h = Step.D(b.A[3]);
                    foreach (var q in Profile(b.A[0] as Step.Ref)) { res.Add(tr.Of(pos.Of(q))); res.Add(tr.Of(pos.Of(q + dir * h))); }
                    break;
                }
                case "IFCMAPPEDITEM":
                    if (b.A[0] is Step.Ref m && f.Get(m) is { } map && map.A[1] is Step.Ref mr && f.Get(mr) is { } rep && rep.A[3] is List<object?> its)
                    {
                        var t = f.Operator(b.A[1] as Step.Ref); var o = f.Axis2(map.A[0] as Step.Ref);
                        foreach (var it in its.OfType<Step.Ref>()) Body(it, tr.Then(t).Then(o.Back), depth + 1);
                    }
                    break;
                case "IFCBOOLEANCLIPPINGRESULT" or "IFCBOOLEANRESULT": if (b.A[1] is Step.Ref first) Body(first, tr, depth + 1); break;
                default:     // Brep dhe rrjeta: të gjitha pikat e arritshme
                    var seen = new HashSet<long>(); var go = new Stack<Step.Ref>(); go.Push(at);
                    while (go.Count > 0)
                    {
                        var x = go.Pop(); if (!seen.Add(x.Id) || f.Get(x) is not { } xe) continue;
                        if (xe.Type == "IFCCARTESIANPOINT") { res.Add(tr.Of(f.Pt(x))); continue; }
                        if (xe.Type == "IFCCARTESIANPOINTLIST3D") { foreach (var q in ((List<object?>)xe.A[0]!).OfType<List<object?>>()) res.Add(tr.Of(new P3(Step.D(q[0]), Step.D(q[1]), Step.D(q[2])))); continue; }
                        if (xe.Type.StartsWith("IFCAXIS2") || xe.Type.StartsWith("IFCPLANE")) continue;
                        foreach (var y in Flat(xe.A).OfType<Step.Ref>()) go.Push(y);
                    }
                    break;
            }
        }
        List<P3> Profile(Step.Ref? at)
        {
            var r = new List<P3>(); if (at is null || f.Get(at) is not { } q) return r;
            if (q.Type.Contains("RECTANGLE"))
            {
                var pos = f.Axis2(q.A[2] as Step.Ref); double x = Step.D(q.A[3]) / 2, y = Step.D(q.A[4]) / 2;
                foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) r.Add(pos.Of(new P3(sx * x, sy * y, 0)));
            }
            else if (q.Type == "IFCCIRCLEPROFILEDEF")
            {
                var pos = f.Axis2(q.A[2] as Step.Ref); double d = Step.D(q.A[3]);
                foreach (var (sx, sy) in new[] { (-1, 0), (1, 0), (0, 1), (0, -1) }) r.Add(pos.Of(new P3(sx * d, sy * d, 0)));
            }
            else if (q.A.Count > 2 && q.A[2] is Step.Ref cv) r.AddRange(Curve(f, cv, f.AngleUnit()));
            return r;
        }
    }

    /// <summary>Kthim dhe zhvendosje në hapësirë (kolonat X, Y, Z dhe origjina).</summary>
    readonly record struct Trans(P3 X, P3 Y, P3 Z, P3 O)
    {
        public static readonly Trans One = new(new(1, 0, 0), new(0, 1, 0), new(0, 0, 1), new(0, 0, 0));
        P3 Turn(P3 q) => X * q.X + Y * q.Y + Z * q.Z;
        public P3 Of(P3 q) => Turn(q) + O;
        static double Dot(P3 a, P3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public P3 Inv(P3 q) { var d = q - O; return new P3(Dot(d, X), Dot(d, Y), Dot(d, Z)); }
        public Trans Then(Trans t) => new(Turn(t.X), Turn(t.Y), Turn(t.Z), Of(t.O));
        /// <summary>E kundërta (vetëm për boshte njësi).</summary>
        public Trans Back => new(new(X.X, Y.X, Z.X), new(X.Y, Y.Y, Z.Y), new(X.Z, Y.Z, Z.Z), new P3(-Dot(O, X), -Dot(O, Y), -Dot(O, Z)));
    }

    // ================================================================= STEP

    /// <summary>Lexues i vogël i skedarit STEP (ISO 10303-21): rreshtat "#12=IFCWALL(…);" lexohen kur duhen.</summary>
    sealed class Step
    {
        public sealed record Ref(long Id);
        public sealed record Enum(string V);
        public sealed record Typed(string Type, List<object?> A);
        public sealed record Ent(string Type, List<object?> A);

        readonly string _t;
        readonly Dictionary<long, (int At, string Type)> _at = new();
        readonly Dictionary<long, Ent> _read = new();
        readonly Dictionary<long, Trans> _pl = new();
        Step(string t) => _t = t;

        public static Step Read(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("Nuk gjendet IFC-ja: " + path);
            var t = File.ReadAllText(path, Encoding.Latin1);
            if (!t.AsSpan(0, Math.Min(200, t.Length)).Contains("ISO-10303-21", StringComparison.Ordinal)) throw new InvalidDataException($"{Path.GetFileName(path)} nuk është skedar IFC (STEP).");
            var s = new Step(t); int i = t.IndexOf("DATA;", StringComparison.Ordinal); i = i < 0 ? 0 : i + 5;
            while (i < t.Length)
            {
                char c = t[i];
                if (c == '/' && i + 1 < t.Length && t[i + 1] == '*') { i = t.IndexOf("*/", i + 2, StringComparison.Ordinal); if (i < 0) break; i += 2; continue; }
                if (c != '#') { if (c == 'E' && string.CompareOrdinal(t, i, "ENDSEC", 0, 6) == 0) break; i++; continue; }
                int j = i + 1; long id = 0; while (j < t.Length && char.IsAsciiDigit(t[j])) id = id * 10 + (t[j++] - '0');
                while (j < t.Length && (t[j] == '=' || char.IsWhiteSpace(t[j]))) j++;
                int k = j; while (k < t.Length && (char.IsAsciiLetterOrDigit(t[k]) || t[k] == '_')) k++;
                var type = string.Intern(t[j..k].ToUpperInvariant());
                while (k < t.Length && t[k] != '(') k++;
                if (k >= t.Length) break;
                s._at[id] = (k, type);
                // fundi i rreshtit: ';' jashtë thonjëzave
                bool q = false; for (; k < t.Length; k++) { if (t[k] == '\'') q = !q; else if (t[k] == ';' && !q) break; }
                i = k + 1;
            }
            return s;
        }

        public IEnumerable<(long Id, Ent E)> All => _at.Where(x => Product(x.Value.Type)).Select(x => (x.Key, Get(new Ref(x.Key))!));
        static bool Product(string t) => t is "IFCWALL" or "IFCWALLSTANDARDCASE" or "IFCWALLELEMENTEDCASE" or "IFCCOLUMN" or "IFCCOLUMNSTANDARDCASE" or "IFCBEAM" or "IFCBEAMSTANDARDCASE"
            or "IFCSLAB" or "IFCSLABSTANDARDCASE" or "IFCSLABELEMENTEDCASE" or "IFCFOOTING" or "IFCPILE" or "IFCSTAIR" or "IFCSTAIRFLIGHT" or "IFCRAMP" or "IFCRAMPFLIGHT" or "IFCMEMBER" or "IFCPLATE" or "IFCROOF" or "IFCBUILDINGELEMENTPROXY";
        public IEnumerable<(long Id, Ent E)> Of(string type) => _at.Where(x => x.Value.Type == type).Select(x => (x.Key, Get(new Ref(x.Key))!));

        public Ent? Get(Ref? r)
        {
            if (r is null || !_at.TryGetValue(r.Id, out var at)) return null;
            if (_read.TryGetValue(r.Id, out var e)) return e;
            int i = at.At; return _read[r.Id] = new Ent(at.Type, List(ref i));
        }

        List<object?> List(ref int i)
        {
            var res = new List<object?>(); i++;     // '('
            while (i < _t.Length)
            {
                char c = _t[i];
                if (c == ')') { i++; return res; }
                if (c == ',' || char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '(') { res.Add(List(ref i)); continue; }
                if (c == '#') { i++; long id = 0; while (char.IsAsciiDigit(_t[i])) id = id * 10 + (_t[i++] - '0'); res.Add(new Ref(id)); continue; }
                if (c is '$' or '*') { i++; res.Add(null); continue; }
                if (c == '\'')
                {
                    var sb = new StringBuilder(); i++;
                    while (i < _t.Length) { if (_t[i] == '\'') { if (i + 1 < _t.Length && _t[i + 1] == '\'') { sb.Append('\''); i += 2; continue; } i++; break; } sb.Append(_t[i++]); }
                    res.Add(sb.ToString()); continue;
                }
                if (c == '.' && i + 1 < _t.Length && char.IsLetter(_t[i + 1])) { int e = _t.IndexOf('.', i + 1); res.Add(new Enum(_t[(i + 1)..e])); i = e + 1; continue; }
                if (char.IsLetter(c)) { int k = i; while (char.IsAsciiLetterOrDigit(_t[k]) || _t[k] == '_') k++; var ty = _t[i..k].ToUpperInvariant(); while (_t[k] != '(') k++; i = k; res.Add(new Typed(ty, List(ref i))); continue; }
                int n = i; while (n < _t.Length && _t[n] is not (',' or ')') && !char.IsWhiteSpace(_t[n])) n++;
                res.Add(double.TryParse(_t.AsSpan(i, n - i), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null); i = Math.Max(n, i + 1);
            }
            return res;
        }

        public static double D(object? x) => x switch { double d => d, Typed { A: [double d] } => d, _ => 0 };
        public P3 Pt(Ref? r) => Get(r) is { Type: "IFCCARTESIANPOINT" } e && e.A[0] is List<object?> c ? new P3(D(c.ElementAtOrDefault(0)), D(c.ElementAtOrDefault(1)), D(c.ElementAtOrDefault(2))) : new P3(0, 0, 0);
        public P3? Dir(Ref? r) => Get(r) is { Type: "IFCDIRECTION" } e && e.A[0] is List<object?> c ? Unit(new P3(D(c.ElementAtOrDefault(0)), D(c.ElementAtOrDefault(1)), D(c.ElementAtOrDefault(2)))) : null;
        static P3 Unit(P3 v) => v.Len > 1e-12 ? v * (1 / v.Len) : v;
        static P3 Cross(P3 a, P3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        public Trans Axis2(Ref? r)
        {
            if (Get(r) is not { } e) return Trans.One;
            var o = Pt(e.A[0] as Ref);
            if (e.Type == "IFCAXIS2PLACEMENT2D") { var x2 = Dir(e.A.ElementAtOrDefault(1) as Ref) ?? new P3(1, 0, 0); return new Trans(x2, new P3(-x2.Y, x2.X, 0), new P3(0, 0, 1), o); }
            P3 z = Dir(e.A.ElementAtOrDefault(1) as Ref) ?? new P3(0, 0, 1), x = Dir(e.A.ElementAtOrDefault(2) as Ref) ?? (Math.Abs(z.X) < 0.9 ? new P3(1, 0, 0) : new P3(0, 1, 0));
            x = Unit(x - z * (x.X * z.X + x.Y * z.Y + x.Z * z.Z));
            return new Trans(x, Cross(z, x), z, o);
        }
        public Trans Operator(Ref? r)
        {
            if (Get(r) is not { } e || e.A.Count < 3) return Trans.One;
            P3 x = Dir(e.A[0] as Ref) ?? new P3(1, 0, 0), y = Dir(e.A[1] as Ref) ?? new P3(0, 1, 0), z = Dir(e.A.ElementAtOrDefault(4) as Ref) ?? Cross(x, y);
            double k = e.A.ElementAtOrDefault(3) is double d && d > 0 ? d : 1; return new Trans(x * k, y * k, z * k, Pt(e.A[2] as Ref));
        }
        public Trans Placement(Ref? r)
        {
            if (Get(r) is not { Type: "IFCLOCALPLACEMENT" } e) return Trans.One;
            if (_pl.TryGetValue(r!.Id, out var t)) return t;
            var own = Axis2(e.A[1] as Ref); return _pl[r.Id] = e.A[0] is Ref up ? Placement(up).Then(own) : own;
        }

        /// <summary>Metra për një njësi gjatësie të skedarit.</summary>
        public double LengthUnit() => Unit("LENGTHUNIT") ?? 1;
        double? _ang; public double AngleUnit() => _ang ??= Unit("PLANEANGLEUNIT") ?? 1;
        double? Unit(string kind)
        {
            var used = Of("IFCUNITASSIGNMENT").SelectMany(x => Flat(x.E.A)).OfType<Ref>().ToList();
            foreach (var u in used)
            {
                if (Get(u) is not { } e || !e.A.OfType<Enum>().Any(x => x.V == kind)) continue;
                if (e.Type == "IFCSIUNIT") return (e.A[2] as Enum)?.V switch { "MILLI" => 1e-3, "CENTI" => 1e-2, "DECI" => 0.1, "KILO" => 1e3, _ => 1 };
                if (e.Type == "IFCCONVERSIONBASEDUNIT" && Get(e.A[3] as Ref) is { } m) return D(m.A[0]) * ((Get(m.A[1] as Ref)?.A.ElementAtOrDefault(2) as Enum)?.V is "MILLI" ? 1e-3 : 1);
            }
            return null;
        }
    }
}
