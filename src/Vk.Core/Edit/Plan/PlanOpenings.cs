using System.Text.Json.Serialization;
using Vk.Core.Analysis;
using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>Përmasat e një hapjeje në mur: gjerësia, nga dyshemeja (poshtë), maja, dera ose dritarja. Mm, nga kati.</summary>
public sealed class OpeningSpec
{
    public double Width { get; set; } = 900;
    /// <summary>Sa mbi dysheme nis hapja (dera: 0).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double Sill { get; set; }
    /// <summary>Maja e hapjes mbi dysheme.</summary>
    public double Head { get; set; } = 2100;
    public string Kind { get; set; } = "derë";
    [JsonIgnore] public double Height => Head - Sill;
    public string Text => $"{Num.F(Width / 10, "0.#")}×{Num.F(Height / 10, "0.#")}{(Sill > 0.5 ? $" në {Num.F(Sill / 10, "0.#")} cm nga dyshemeja" : "")}";
}

/// <summary>
/// Hapjet e mureve te plani (Urimi: "hapjet e mureve mund t'i vendos dhe në plan, mund t'u bëj move"): vendosja, zhvendosja përgjatë
/// murit, përmasat dhe fshirja. Vendi ruhet si pikë e planit (qendra e hapjes) dhe lartësitë nga dyshemeja e katit, prandaj një ndryshim
/// vlen njësoj te muri i çdo kati, edhe kur elementi i murit nis më poshtë ose vazhdon në disa kate.
/// </summary>
public static class PlanOpenings
{
    const double Tol = 60;
    /// <summary>Hapja më e vogël që vihet nga plani (mm).</summary>
    public const double Min = 200;

    // ------------------------------------------------------------------------------------------------ gjeometria përgjatë murit

    public static double LenOf(Element w) => CurveAxis.Of(w)?.Len ?? (w.P2.XY - w.P1.XY).Len;
    /// <summary>Vendi i pikës përgjatë boshtit të murit (X, nga P1) dhe anash tij (Y).</summary>
    public static P2 Local(Element w, P2 q)
    {
        if (CurveAxis.Of(w) is { } ax) return ax.Local(q);
        var u = (w.P2.XY - w.P1.XY).Unit; var d = q - w.P1.XY; return new P2(d.Dot(u), d.Dot(u.Perp));
    }
    public static P2 At(Element w, double u, double v = 0)
    {
        if (CurveAxis.Of(w) is { } ax) return ax.At(u, v);
        var d = (w.P2.XY - w.P1.XY).Unit; return w.P1.XY + d * u + d.Perp * v;
    }
    /// <summary>Pjesa e murit nga u0 te u1 në plan.</summary>
    public static List<P2> Band(Element w, double u0, double u1)
    {
        if (CurveAxis.Of(w) is { } ax) return ax.Band(u0, u1, -w.B / 2, w.B / 2);
        return new() { At(w, u0, -w.B / 2), At(w, u1, -w.B / 2), At(w, u1, w.B / 2), At(w, u0, w.B / 2) };
    }
    public static double BaseOf(Element w) => Math.Min(w.P1.Z, w.P2.Z);

    /// <summary>Katet që mbulon muri: dyshemeja e secilit dhe lartësia deri te kati tjetër (ose maja e murit).</summary>
    public static List<(Level L, double Z1)> Floors(VkProject p, Element w)
    {
        var lv = new LevelBook(p).For(w); double z0 = BaseOf(w), z1 = Beams.WallTop(p, w); var res = new List<(Level, double)>();
        for (int i = 0; i < lv.Count; i++)
        {
            double a = lv[i].Elev, b = i + 1 < lv.Count ? lv[i + 1].Elev : double.MaxValue;
            // kati ku muri ka të paktën një metër mbi dysheme
            if (Math.Min(z1, b) - Math.Max(z0, a) > 1000) res.Add((lv[i], Math.Min(z1, b)));
        }
        return res;
    }

    /// <summary>Hapja e murit te ky kat me qendrën te pika dhe fillimin në këtë lartësi nga dyshemeja (null = çdo lartësi); −1 = nuk ka.</summary>
    public static int Find(Element w, Level l, double top, P2 at, double? sill = null)
    {
        double u = Local(w, at).X, z0 = BaseOf(w); int best = -1; double d = Tol;
        for (int i = 0; i < w.Openings.Count; i++)
        {
            var o = w.Openings[i]; double a = z0 + o.Sill, b = z0 + o.Head;
            if (Math.Min(b, top) - Math.Max(a, l.Elev) < Math.Min(100, (b - a) / 2)) continue;      // hapja e një kati tjetër
            if (sill is { } s && Math.Abs(a - l.Elev - s) > Tol && !(s < 1 && a - l.Elev < 1)) continue;
            double e = Math.Abs(o.Offset + o.Width / 2 - u); if (e < d) { d = e; best = i; }
        }
        return best;
    }

    /// <summary>Çfarë zë muri anash një vendi: skajet, faqet e mureve që e takojnë, kolonat, hapjet e tjera (u0…u1 dhe emri).</summary>
    public static List<(double A, double B, string What, Element? E)> Obstacles(VkProject p, Element w, double z, Opening? but, Func<Element, string> name)
    {
        double L = LenOf(w), z0 = BaseOf(w); var res = new List<(double, double, string, Element?)> { (double.MinValue, 0, "skaji i murit", null), (L, double.MaxValue, "skaji i murit", null) };
        foreach (var e in p.Elements.Where(e => e != w && e.Role.Length == 0 && e.Cat is Cat.Column or Cat.Wall))
        {
            double a = e.Cat == Cat.Wall ? BaseOf(e) : e.P1.Z, b = e.Cat == Cat.Wall ? Beams.WallTop(p, e) : e.P2.Z;
            if (z < a - 50 || z > b + 50) continue;
            var q = PlanEl.Outline(e).Select(v => Local(w, v)).ToList(); double u0 = q.Min(v => v.X), u1 = q.Max(v => v.X), v0 = q.Min(v => v.Y), v1 = q.Max(v => v.Y);
            if (u1 < -1 || u0 > L + 1 || v1 < -w.B / 2 - 20 || v0 > w.B / 2 + 20) continue;
            // muri i pjerrët ose me hark: vetëm pjesa e tij brenda trashësisë së këtij muri
            if (e.Cat == Cat.Wall)
            {
                var o = PlanEl.Outline(e); var c = new List<double>(); int n = o.Count;
                for (int i = 0; i < n; i++)
                {
                    P2 s = Local(w, o[i]), t = Local(w, o[(i + 1) % n]); if (Math.Abs(s.Y) <= w.B / 2 + 20) c.Add(s.X);
                    foreach (double h in new[] { -w.B / 2, w.B / 2 }) if ((s.Y - h) * (t.Y - h) < 0) c.Add(s.X + (t.X - s.X) * (h - s.Y) / (t.Y - s.Y));
                }
                if (c.Count == 0) continue; u0 = c.Min(); u1 = c.Max();
                if (u1 - u0 > 0.6 * Math.Min(L, LenOf(e)) && u1 - u0 > 3 * w.B) continue;       // i njëjti aks (vazhdimi i murit), jo një bashkim
            }
            res.Add((u0, u1, name(e), e));
        }
        foreach (var o in w.Openings.Where(o => o != but && z0 + o.Sill < z + 2500 && z0 + o.Head > z)) res.Add((o.Offset, o.Offset + o.Width, "hapja tjetër", null));
        return res;
    }

    /// <summary>Largësia nga hapja u0…u1 te pengesa e parë majtas dhe djathtas (mm) dhe emri i saj.</summary>
    public static (double Left, string LeftOf, double Right, string RightOf) Clear(IEnumerable<(double A, double B, string What, Element? E)> obs, double u0, double u1)
    {
        var l = obs.Where(o => (o.A + o.B) / 2 <= (u0 + u1) / 2).OrderByDescending(o => o.B).First(); var r = obs.Where(o => (o.A + o.B) / 2 > (u0 + u1) / 2).OrderBy(o => o.A).First();
        return (u0 - l.B, l.What, r.A - u1, r.What);
    }

    /// <summary>Pse nuk vihet kjo hapje te muri (null = në rregull) dhe vërejtjet: arkitra e ulët, copat e ngushta anash.</summary>
    public static string? Why(VkProject p, Element w, Level l, double top, double u, OpeningSpec s, Opening? but, Func<Element, string> name, Action<string, string, Impact>? say = null)
    {
        static string Cm(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");
        double L = LenOf(w), H = top - l.Elev, u0 = u - s.Width / 2, u1 = u + s.Width / 2, z0 = BaseOf(w);
        if (s.Width < Min || s.Height < Min) return $"hapja {Cm(s.Width)}×{Cm(s.Height)} cm është më e vogël se {Cm(Min)} cm";
        if (s.Sill < -0.5) return "hapja nis nën dysheme";
        if (s.Width > L + 0.5) return $"hapja {Cm(s.Width)} cm është më e gjerë se muri ({Cm(L)} cm)";
        if (u0 < -0.5) return $"hapja del {Cm(-u0)} cm jashtë murit";
        if (u1 > L + 0.5) return $"hapja del {Cm(u1 - L)} cm jashtë murit";
        if (s.Head > H + 0.5) return $"maja e hapjes ({Cm(s.Head)} cm) kalon mbi murin e katit ({Cm(H)} cm)";
        foreach (var o in w.Openings.Where(o => o != but))
            if (Math.Min(u1, o.Offset + o.Width) - Math.Max(u0, o.Offset) > 1 && Math.Min(l.Elev + s.Head, z0 + o.Head) - Math.Max(l.Elev + s.Sill, z0 + o.Sill) > 1) return "këtu ka tashmë një hapje";
        var obs = Obstacles(p, w, l.Elev + 500, but, name);
        foreach (var o in obs.Where(o => o.E is not null))
            if (Math.Min(u1, o.B) - Math.Max(u0, o.A) is > 1 and var d) return $"hapja bie {Cm(d)} cm mbi {(o.E!.Cat == Cat.Column ? "kolonën" : "bashkimin me murin")} {o.What}";
        if (say is null) return null;
        double lintel = H - s.Head;
        if (lintel <= 1) say("pa arkitra: hapja shkon deri lart", "", Impact.Warn); else if (lintel < 200) say("arkitra mbi hapje është e ulët", $"{Cm(lintel)} cm", Impact.Warn);
        var c = Clear(obs, u0, u1);
        foreach (var (gap, of) in new[] { (c.Left, c.LeftOf), (c.Right, c.RightOf) })
            // pranë një muri ose kolone copa është pjesë e qoshes; në skaj të lirë ose mes dy hapjeve punon si kolonë
            if (gap > 1 && gap <= 4 * w.B && of is "skaji i murit" or "hapja tjetër" && gap > 1) say($"copa deri te {of} punon si kolonë (gjatësia ≤ 4 × trashësia, EC2 9.6.1)", $"{Cm(gap)} cm", gap < 200 ? Impact.Bad : Impact.Warn);
        return null;
    }

    // ------------------------------------------------------------------------------------------------ zbatimi

    /// <summary>"+hapje", "hapja" (vendi dhe përmasat) dhe "−hapje" te muret e veprimit.</summary>
    internal static void Apply(VkProject p, PlanOp op, PlanResult res, List<Element> set, Func<Element, string> name)
    {
        if (op.Base is not { } at) { res.Error = "mungon vendi i hapjes"; return; }
        string? why = null; int n = 0;
        void Say(Element e, string what, string v, Impact i = Impact.Info) { string nm = name(e); if (!res.Effects.Any(f => f.Name == nm && f.What == what && f.Value == v)) res.Effects.Add(new PlanEffect(e.Id, nm, what, v, i)); }
        foreach (var w in set.Where(e => e.Cat == Cat.Wall))
            foreach (var (l, top) in Floors(p, w).Where(f => !op.Alone || f.L.Name == op.Level || f.L.Id == op.Level))
            {
                double z0 = BaseOf(w); double? sill = op.Kind == PlanKinds.Opening ? null : op.Up0;
                int i = Find(w, l, top, at, sill);
                if (op.Kind != PlanKinds.Opening && i < 0) continue;       // ky kat nuk e ka këtë hapje
                var old = i >= 0 && op.Kind != PlanKinds.Opening ? w.Openings[i] : null;
                if (op.Kind == PlanKinds.OpeningDelete) { w.Openings = w.Openings.Where(o => o != old).ToList(); n++; res.Changed.Add(w.Id); Say(w, "hapja mbyllet", $"{Num.F(old!.Width / 10, "0.#")} cm"); continue; }
                var s = op.Open ?? new OpeningSpec { Width = old!.Width, Sill = Math.Max(0, z0 + old.Sill - l.Elev), Head = z0 + old.Head - l.Elev, Kind = old.Kind };
                double u = old is null ? Local(w, at).X : Local(w, At(w, old.Offset + old.Width / 2) + op.V).X;
                var notes = new List<(string, string, Impact)>();
                if (Why(p, w, l, top, u, s, old, name, (a, b, c) => notes.Add((a, b, c))) is { } bad) { why ??= bad; Say(w, $"te {l.Name} nuk ndryshon: {bad}", "", Impact.Warn); continue; }
                var o1 = new Opening { Offset = Math.Round(u - s.Width / 2, 1), Width = s.Width, Sill = Math.Max(0, Math.Round(l.Elev + s.Sill - z0, 1)), Head = Math.Round(l.Elev + s.Head - z0, 1), Kind = s.Kind };
                // listë e re: kopja e lehtë e modelit (pamja gjatë lëvizjes) e ndan listën me origjinalin
                w.Openings = w.Openings.Where(o => o != old).Append(o1).OrderBy(o => o.Offset).ToList(); n++; res.Changed.Add(w.Id);
                if (old is null) Say(w, "hapje e re", s.Text);
                else if (Math.Abs(old.Width - o1.Width) + Math.Abs(old.Head - o1.Head) + Math.Abs(old.Sill - o1.Sill) > 0.5) Say(w, "hapja", $"{Num.F(old.Width / 10, "0.#")}×{Num.F((old.Head - old.Sill) / 10, "0.#")} → {s.Text}");
                else Say(w, "hapja zhvendoset", $"{Num.F(Math.Abs(o1.Offset - old.Offset) / 10, "0.#")} cm");
                foreach (var (a, b, c) in notes) Say(w, a, b, c);
                if (w.Req is not null) Say(w, "forcat e MIDAS-it janë të murit para ndryshimit", "bëj analizën përsëri", Impact.Warn);
            }
        if (n > 0) return;
        res.Error = why ?? (op.Kind == PlanKinds.Opening ? "muri nuk e mbulon këtë kat" : "hapja nuk gjendet më"); res.Effects.Clear();
    }

    /// <summary>Hapjet mbeten në vendin e tyre kur muri zgjatet ose shkurtohet nga skaji P1 (largësia e tyre matet prej tij).</summary>
    internal static void Keep(VkProject p, IReadOnlyDictionary<Element, (P2 A, P2 B)> before, PlanResult res, Func<Element, string> name)
    {
        foreach (var (w, (a, b)) in before)
        {
            if (!res.Changed.Contains(w.Id) || !p.Elements.Contains(w)) continue;
            double d = (w.P2.XY - w.P1.XY).Len - (b - a).Len;
            if ((w.P1.XY - a).Len > 0.5 && (w.P2.XY - b).Len < 0.5 && Math.Abs(d) > 0.5)
                w.Openings = w.Openings.Select(o => new Opening { Offset = Math.Round(o.Offset + d, 1), Width = o.Width, Sill = o.Sill, Head = o.Head, Kind = o.Kind }).ToList();
            double L = LenOf(w);
            if (Math.Abs(d) > 0.5 && w.Openings.Any(o => o.Offset < -1 || o.Offset + o.Width > L + 1) && !res.Effects.Any(f => f.Id == w.Id && f.Impact == Impact.Bad))
                res.Effects.Add(new PlanEffect(w.Id, name(w), "hapja del jashtë murit të shkurtuar", "", Impact.Bad));
        }
    }
}
