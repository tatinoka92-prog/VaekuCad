using System.Text.Json.Serialization;

namespace Vk.Core.Drawing;

/// <summary>
/// Skajet e një aksi të ndryshuara me dorë te plani i strukturave: sa zgjatet (+) ose shkurtohet (−) secili skaj në drejtimin e aksit (mm
/// reale, nga vendi i programit) dhe a ka tregues (kutinë me emrin). Skaji A = poshtë ose majtas, B = lart ose djathtas; te harku fillimi dhe
/// fundi. Struktura dhe hapësirat e akseve nuk ndryshojnë.
/// </summary>
public sealed class AxisEdit
{
    public double A { get; set; }
    public double B { get; set; }
    /// <summary>Treguesi te skaji: true/false me dorë, null = si e vë programi.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? HeadA { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? HeadB { get; set; }
    [JsonIgnore] public bool Empty => Math.Abs(A) < 0.5 && Math.Abs(B) < 0.5 && HeadA is null && HeadB is null;
    public double Of(bool b) => b ? B : A;
    public void Set(bool b, double v) { if (b) B = v; else A = v; }
    public AxisEdit Copy() => (AxisEdit)MemberwiseClone();
}

/// <summary>Aksi siç u vizatua (mm letre): skajet A (poshtë / majtas) dhe B (lart / djathtas), treguesit dhe madhësia e kutisë së emrit.</summary>
/// <param name="C">Qendra, kur aksi është hark (nga A te B kundër orës).</param>
/// <param name="ExtA">Zgjatja me dorë e skajit A (mm reale).</param>
public sealed record AxisMark(string Key, string Name, P2 A, P2 B, P2? C, bool HeadA, bool HeadB, double ExtA, double ExtB, double W, double H, double Pad, int Sc)
{
    /// <summary>Drejtimi nga aksi jashtë te skaji.</summary>
    public P2 Out(bool b)
    {
        if (C is not { } c) return (b ? B - A : A - B).Unit;
        var t = ((b ? B : A) - c).Unit.Perp; return b ? t : t * -1;
    }
    public P2 End(bool b) => b ? B : A;
    public bool Head(bool b) => b ? HeadB : HeadA;
    public double Ext(bool b) => b ? ExtB : ExtA;
    /// <summary>Qendra e kutisë së emrit te skaji.</summary>
    public P2 Bubble(bool b) { var u = Out(b); return End(b) + u * (Math.Abs(u.X) * W / 2 + Math.Abs(u.Y) * H / 2 + Pad); }
    public Box BoxOf(bool b) { var q = Bubble(b); return new Box(q.X - W / 2, q.Y - H / 2, q.X + W / 2, q.Y + H / 2); }
    /// <summary>Si quhet skaji te paneli.</summary>
    public string EndName(bool b) => C is not null ? b ? "Fundi" : "Fillimi" : Math.Abs((B - A).Unit.Y) >= Math.Abs((B - A).Unit.X) ? b ? "Lart" : "Poshtë" : b ? "Djathtas" : "Majtas";
    /// <summary>Largësia e një pike nga vija e aksit (mm letre).</summary>
    public double Dist(P2 q)
    {
        if (C is null) return (PlanSheet.Foot(A, B, q) - q).Len;
        var l = Pts(); return Enumerable.Range(1, l.Count - 1).Min(i => (PlanSheet.Foot(l[i - 1], l[i], q) - q).Len);
    }
    /// <summary>Vija e aksit: dy skajet, ose harku me copa.</summary>
    public List<P2> Pts() => C is { } c ? PlanSheet.ArcPts(new Grid { A = A, B = B, C = c }, 64) : new() { A, B };
    /// <summary>I njëjti drejtim me tjetrin (të dy të drejtë).</summary>
    public bool Parallel(AxisMark o) => C is null && o.C is null && Math.Abs((B - A).Unit.Cross((o.B - o.A).Unit)) < 0.01;

    /// <summary>Aksi me skajin e zhvendosur me <paramref name="by"/> (mm letre, + = jashtë).</summary>
    public AxisMark Pull(bool b, double by)
    {
        var (a, z, ea, eb) = Slide(A, B, C, b ? 0 : by, b ? by : 0); return this with { A = a, B = z, ExtA = ExtA + ea * Sc, ExtB = ExtB + eb * Sc };
    }

    /// <summary>Zhvendos skajet jashtë (+) ose brenda (−), pa e bërë aksin më të shkurtër se 10 mm në letër; kthen sa u zhvendosën vërtet.</summary>
    internal static (P2 A, P2 B, double Da, double Db) Slide(P2 a, P2 b, P2? c, double da, double db)
    {
        const double Min = 10;
        if (c is not { } o)
        {
            double len = (b - a).Len; if (len + da + db < Min) { if (db < 0 && da < 0) { double f = Math.Max(0, len - Min) / -(da + db); da *= f; db *= f; } else if (db < 0) db = Math.Min(0, Min - len - da); else da = Math.Min(0, Min - len - db); }
            var u = (b - a).Unit; return (a - u * da, b + u * db, da, db);
        }
        double r = (a - o).Len, a0 = Math.Atan2(a.Y - o.Y, a.X - o.X), a1 = Math.Atan2(b.Y - o.Y, b.X - o.X); if (a1 <= a0) a1 += 2 * Math.PI; double sw = (a1 - a0) * r, full = 2 * Math.PI * r;
        if (sw + da + db < Min || sw + da + db > full - Min) return (a, b, 0, 0);
        P2 At(double t) => o + new P2(Math.Cos(t), Math.Sin(t)) * r; return (At(a0 - da / r), At(a1 + db / r), da, db);
    }

    /// <summary>Vija dhe treguesit e aksit, si dalin në plan: hija gjatë zvarritjes.</summary>
    public List<Prim> Prims()
    {
        var d = new Drawing(); if (C is null) d.L(A, B, Layers.PlanGrid); else d.Add(new PLine(Pts(), false, Layers.PlanGrid));
        foreach (bool b in new[] { false, true }) if (Head(b)) Stadium.Draw(d, Bubble(b), Name, H / 2, Layers.Text, 0, true, W);
        return d.Items;
    }
}

/// <summary>Kapja e akseve të planit me maus dhe barazimi i skajeve të tyre.</summary>
public sealed class AxisPick
{
    readonly List<AxisMark> _all;
    public AxisPick(IEnumerable<AxisMark> marks) { _all = marks.ToList(); }
    public IReadOnlyList<AxisMark> All => _all;
    public AxisMark? Get(string key) => _all.FirstOrDefault(m => m.Key == key);

    /// <summary>Aksi nën pikë (mm letre): së pari kutia e emrit, pastaj vija.</summary>
    public AxisMark? At(P2 q, double tol)
    {
        foreach (var m in _all) foreach (bool b in new[] { true, false }) if (m.Head(b) && m.BoxOf(b).Inflate(tol * 0.3).Contains(q)) return m;
        return _all.Select(m => (M: m, D: m.Dist(q))).Where(x => x.D <= tol).OrderBy(x => x.D).Select(x => x.M).FirstOrDefault();
    }

    /// <summary>Skaji i kapur i njërit nga akset <paramref name="keys"/>: pika e fundit të vijës (kutia e emrit zgjedh aksin).</summary>
    public (AxisMark M, bool B)? EndAt(P2 q, double tol, IEnumerable<string> keys)
    {
        var l = keys.Select(Get).OfType<AxisMark>().SelectMany(m => new[] { (M: m, B: false), (M: m, B: true) }).Select(x => (x.M, x.B, D: (x.M.End(x.B) - q).Len)).Where(x => x.D <= tol).OrderBy(x => x.D).ToList();
        return l.Count > 0 ? (l[0].M, l[0].B) : null;
    }

    /// <summary>
    /// Sa zhvendoset skaji kur mausi u tërhoq me <paramref name="v"/> (mm letre): vetëm përgjatë aksit, me hap 5 cm reale; ngjitet te skaji i një
    /// aksi paralel në të njëjtën anë (kthehet ai aks) dhe te vendi i programit.
    /// </summary>
    public (double By, AxisMark? To) Drag(AxisMark m, bool b, P2 v, double snap, IEnumerable<string>? moving = null)
    {
        var u = m.Out(b); double by = v.Dot(u); var skip = (moving ?? Array.Empty<string>()).ToHashSet(); skip.Add(m.Key);
        if (m.C is null)
        {
            var near = _all.Where(o => !skip.Contains(o.Key) && o.Parallel(m)).Select(o => (O: o, By: (o.End(o.Out(b).Dot(u) > 0 ? b : !b) - m.End(b)).Dot(u))).Where(x => Math.Abs(x.By - by) <= snap).OrderBy(x => Math.Abs(x.By - by)).ToList();
            if (near.Count > 0) return (near[0].By, near[0].O);
        }
        double auto = -m.Ext(b) / m.Sc; if (Math.Abs(auto - by) <= snap / 2) return (auto, null);
        return ((Math.Round((m.Ext(b) + by * m.Sc) / 50) * 50 - m.Ext(b)) / m.Sc, null);
    }

    /// <summary>Akset që i ndjekin skajit të tërhequr: të zgjedhurit paralelë me të, secili me skajin e tij në të njëjtën anë.</summary>
    public List<(AxisMark M, bool B)> With(AxisMark m, bool b, IEnumerable<string> sel)
    {
        var u = m.Out(b); var res = new List<(AxisMark, bool)> { (m, b) };
        foreach (var o in sel.Select(Get).OfType<AxisMark>()) if (o.Key != m.Key && o.Parallel(m)) res.Add((o, o.Out(b).Dot(u) > 0 ? b : !b));
        return res;
    }
}

public sealed partial class PlanNotes
{
    /// <summary>Skajet e akseve me dorë, sipas emrit të aksit ("B"; me kullë "B@K1"): njësoj në çdo kat.</summary>
    [JsonIgnore] public Dictionary<string, AxisEdit> Axes { get; private set; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, AxisEdit>? AxisEnds { get => Axes.Count > 0 ? Axes : null; set => Axes = value ?? new(); }

    public static string AxisKey(string name, string tower) => tower.Length > 0 ? $"{name}@{tower}" : name;
    public static string AxisKey(Grid g) => AxisKey(g.Name, g.Tower);

    public void EditAxis(string key, Action<AxisEdit> f)
    {
        if (!Axes.TryGetValue(key, out var e)) Axes[key] = e = new AxisEdit();
        f(e); e.A = Math.Round(e.A); e.B = Math.Round(e.B); if (e.Empty) Axes.Remove(key);
    }

    /// <summary>Zgjat ose shkurton skajet (mm letre, + = jashtë).</summary>
    public void PullAxes(IEnumerable<(AxisMark M, bool B)> ends, double by) { foreach (var (m, b) in ends) { var to = m.Pull(b, by).Ext(b); EditAxis(m.Key, e => e.Set(b, to)); } }

    /// <summary>Skajet dhe treguesit e aksit <paramref name="from"/> te akset e tjera: te ata paralelë skajet dalin në një vijë me të tijat.</summary>
    public int LevelAxes(AxisMark from, IEnumerable<AxisMark> to)
    {
        int n = 0;
        foreach (var m in to)
        {
            if (m.Key == from.Key || !m.Parallel(from)) continue; n++;
            foreach (bool b in new[] { false, true }) { var u = m.Out(b); bool same = from.Out(b).Dot(u) > 0; double by = (from.End(same ? b : !b) - m.End(b)).Dot(u), ext = m.Ext(b) + by * m.Sc; bool hd = from.Head(same ? b : !b); EditAxis(m.Key, e => { e.Set(b, ext); if (b) e.HeadB = hd; else e.HeadA = hd; }); }
        }
        return n;
    }

    /// <summary>Aksi mori emër tjetër: skajet e tij ndjekin emrin e ri.</summary>
    public void RenameAxes(IReadOnlyDictionary<string, string> names)
    {
        if (names.Count == 0 || Axes.Count == 0) return;
        Axes = Axes.GroupBy(kv => names.TryGetValue(kv.Key, out var n) ? n : kv.Key).ToDictionary(g => g.Key, g => g.First().Value);
    }
}
