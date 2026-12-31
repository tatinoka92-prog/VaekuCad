namespace Vk.Core.Edit;

/// <summary>Vargu: një rresht, rreshta dhe shtylla, ose në rreth.</summary>
public enum ArrayForm { Row, Grid, Ring }

/// <summary>Pasqyrimi sipas një boshti (dy pika, këndi, ose një aks i projektit) dhe vargu i kopjeve.</summary>
public sealed partial class PlanEditor
{
    // ---------------- pasqyro

    /// <summary>Origjinali mbetet dhe dalin kopje; false = elementet kalojnë përtej boshtit.</summary>
    public bool MirrorKeep { get; set; } = true;

    // ---------------- vargu

    public ArrayForm ArrayForm { get; set; } = ArrayForm.Row;
    /// <summary>Sa vende gjithsej, bashkë me origjinalin; te rrjeta: në drejtimin e parë.</summary>
    public int ArrayN { get => _arrayN; set => _arrayN = Math.Clamp(value, 2, 200); }
    int _arrayN = 3;
    /// <summary>Rrjeta: sa rreshta, dhe largësia mes tyre pingul me drejtimin e parë (mm; minus = nga ana tjetër).</summary>
    public int ArrayM { get => _arrayM; set => _arrayM = Math.Clamp(value, 1, 200); }
    int _arrayM = 2;
    public double ArrayRow { get; set; } = 5000;
    /// <summary>Distanca e dhënë është nga i pari te i fundit (jo hapi).</summary>
    public bool ArrayTotal { get; set; }
    /// <summary>Në rreth: këndi nga i pari te i fundit; 360 = rreth i plotë, me hapa të njëjtë.</summary>
    public double ArrayDeg { get; set; } = 360;
    const int MostNew = 3000;

    /// <summary>Mjetet që punojnë mbi elementet e zgjedhura.</summary>
    public static bool Edits(PlanTool t) => t is PlanTool.Select or PlanTool.Move or PlanTool.Copy or PlanTool.Stretch or PlanTool.Rotate or PlanTool.Mirror or PlanTool.Array;
    bool Ring => Tool == PlanTool.Array && ArrayForm == ArrayForm.Ring;

    static double? Num1(string t) => double.TryParse(t.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : null;

    /// <summary>Këndi i boshtit nga pika e parë te kursori (gradë), ose ai i shkruar.</summary>
    double AxisDeg(P2 q) => Typed.Length > 0 && Num1(Typed) is { } t ? t : Base is { } b ? Math.Round(Math.Atan2(q.Y - b.Y, q.X - b.X) * 180 / Math.PI, 6) : 0;

    /// <summary>Drejtimi i boshtit që po vizatohet, për ekranin; null para pikës së dytë.</summary>
    public P2? MirrorLine => Tool == PlanTool.Mirror && Base is { } b && (Typed.Length > 0 || (Cursor - b).Len > 0.5) ? new P2(1, 0).Rot(AxisDeg(Cursor) * Math.PI / 180) : null;

    string AxisText(double deg) { double a = Math.Abs(Math.IEEERemainder(deg, 180)); return a < 0.01 ? "lart–poshtë" : Math.Abs(a - 90) < 0.01 ? "majtas–djathtas" : $"boshti {Num.F(((deg % 180) + 180) % 180, "0.##")}°"; }

    PlanOp MirrorOp(P2 o, double deg, string how = "")
    {
        var ids = WithPits(Ids(Selected));
        return new() { Kind = PlanKinds.Mirror, Ids = ids, New = MirrorKeep ? S.NewIds(ids.Count) : null, Base = new P2(Math.Round(o.X, 3), Math.Round(o.Y, 3)), Angle = deg, Level = Level.Name, Text = $"{NameOf(Selected)} {(MirrorKeep ? "pasqyrë" : "te ana tjetër")} · {(how.Length > 0 ? how : AxisText(deg))}" };
    }

    bool Mirrored(P2 o, double deg, string how = "")
    {
        if (Sel.Count == 0 && SelLines.Count == 0) { Message = "Zgjidh më parë çfarë do pasqyrosh"; Changed?.Invoke(); return false; }
        bool ok = SelLines.Count > 0
            ? MapLines(new Func<P2, P2>[] { p => PlanEdit.Across(p, o, deg) }, MirrorKeep, Sel.Count > 0 ? MirrorOp(o, deg, how) : null, $"{(OneLine is { } l ? l.Name : LineCount(SelLines.Count))} pasqyrë · {(how.Length > 0 ? how : AxisText(deg))}", null, true)
            : Do(new[] { MirrorOp(o, deg, how) });
        if (ok) { Cancel(); Tool = PlanTool.Select; } Changed?.Invoke(); return ok;
    }

    /// <summary>Pasqyron sipas një aksi të drejtë të projektit.</summary>
    public bool MirrorBy(Grid g) => g.C is null && (g.B - g.A).Len > 1 && Mirrored(g.A, Math.Round(Math.Atan2(g.B.Y - g.A.Y, g.B.X - g.A.X) * 180 / Math.PI, 6), $"sipas aksit {g.Name}");

    /// <summary>Pasqyron sipas një boshti me këtë kënd që kalon nga pika (te bishti i Claude-it dhe provat).</summary>
    public bool MirrorAt(P2 o, double deg) => Mirrored(o, deg);

    /// <summary>Boshti vertikal (majtas–djathtas) ose horizontal te pika e parë e klikuar; pa të, te mesi i zgjedhjes kur origjinali hiqet.</summary>
    public bool MirrorAxis(bool leftRight)
    {
        if (Base is { } b) return Mirrored(b, leftRight ? 90 : 0);
        if (MirrorKeep || Sel.Count == 0) { Message = "Kliko një pikë ku kalon boshti"; Changed?.Invoke(); return false; }
        return Mirrored(Geo.BoundsOf(Selected.SelectMany(e => e.Poly)).Center, leftRight ? 90 : 0);
    }

    /// <summary>Vargu me hapin nga pika bazë te <paramref name="q"/>, ose në rreth me qendrën te q; null kur s'ka hap.</summary>
    PlanOp? ArrayOp(P2 q)
    {
        var ids = WithPits(Ids(Selected)); string name = NameOf(Selected); int n = ArrayN;
        if (ArrayForm == ArrayForm.Ring)
        {
            double all = Math.Abs(ArrayDeg) > 360 ? 360 * Math.Sign(ArrayDeg) : ArrayDeg, step = all / (Math.Abs(all) > 359.9 ? n : n - 1); if (Math.Abs(step) < 0.01) return null;
            return new() { Kind = PlanKinds.Copy, Ids = ids, New = S.NewIds(ids.Count * (n - 1)), Base = R(q), Angle = step, Array = new() { N = n }, Level = Level.Name, Text = $"{name} varg në rreth: {n} × {Num.F(step, "0.##")}°" };
        }
        if (Base is not { } b || (q - b).Len < 0.5) return null;
        var v = q - b; if (ArrayTotal) v = v / (n - 1); v = new P2(Math.Round(v.X, 3), Math.Round(v.Y, 3)); int m = ArrayForm == ArrayForm.Grid ? ArrayM : 1; var w = m > 1 ? v.Unit.Perp * ArrayRow : default;
        return new() { Kind = PlanKinds.Copy, Ids = ids, New = S.NewIds(ids.Count * (n * m - 1)), Dx = v.X, Dy = v.Y, Array = new() { N = n, M = m, Dx2 = Math.Round(w.X, 3), Dy2 = Math.Round(w.Y, 3) }, Level = Level.Name, Text = $"{name} varg {n}{(m > 1 ? $" × {m}" : "")} · çdo {Cm(v.Len)}{(m > 1 ? $" / {Cm(Math.Abs(ArrayRow))}" : "")} cm" };
    }

    /// <summary>Sa elemente të reja dalin nga vargu i tanishëm (për çdo element të zgjedhur, në të gjitha katet e tij).</summary>
    public int ArrayCount => Ids(Selected).Count * (ArrayForm == ArrayForm.Grid ? ArrayN * ArrayM - 1 : ArrayN - 1);

    bool Arrayed(P2 q)
    {
        if (Sel.Count == 0 && SelLines.Count == 0) { Message = "Zgjidh më parë çfarë do përsëritet"; return false; }
        if (ArrayCount > MostNew) { Message = $"Vargu do bënte {ArrayCount} elemente: ul numrin"; return false; }
        if (ArrayOp(q) is not { } op) { Message = Ring ? "Këndi është zero" : "Hapi është zero"; return false; }
        bool ok;
        if (SelLines.Count == 0) ok = Do(new[] { op });
        else
        {
            ok = MapLines(Maps(op), true, Sel.Count > 0 ? op : null, $"{(OneLine is { } l ? l.Name : LineCount(SelLines.Count))} varg {ArrayN}{(ArrayForm == ArrayForm.Grid ? $" × {ArrayM}" : "")}");
        }
        if (ok) { Cancel(); Tool = PlanTool.Select; } Changed?.Invoke(); return ok;
    }

    static List<Func<P2, P2>> Maps(PlanOp op) => op.Copies().Select(c => (Func<P2, P2>)(p => c.Deg == 0 ? p + c.V : op.Base!.Value + (p + c.V - op.Base.Value).Rot(c.Deg * Math.PI / 180))).ToList();

    /// <summary>Vargu nga pika bazë me një hap të dhënë (mm), ose në rreth me qendrën <paramref name="center"/>; vlerat e tjera janë ato të mjetit.</summary>
    public bool ArrayBy(P2 v, P2? center = null)
    {
        Cancel(); Tool = PlanTool.Array; if (Selected.FirstOrDefault() is not { } e) { Tool = PlanTool.Select; Message = "Zgjidh më parë çfarë do përsëritet"; return false; }
        var was = ArrayForm; if (center is not null) ArrayForm = ArrayForm.Ring; Base = e.C; bool ok = Arrayed(center ?? e.C + v); ArrayForm = was; if (!ok) { string why = Message; Cancel(); Tool = PlanTool.Select; Message = why; } return ok;
    }

    // ---------------- kolona te kryqëzimet

    /// <summary>Kryqëzimet e akseve të këtij kati që nuk kanë ende kolonë (as mur që kalon aty).</summary>
    public List<(P2 At, double Deg)> FreeCrossings()
    {
        var on = Lv.Els.Where(e => !e.Below && e.Cat is Cat.Column or Cat.Wall && !e.Below).ToList();
        return PlanSnap.Crossings(S.Live.Grids.Where(g => g.Tower.Length == 0 || Level.Tower.Length == 0 || g.Tower == Level.Tower)).Where(q => !on.Any(e => (e.A - q.At).Len < 400 && e.Cat == Cat.Column || Geo.Inside(e.Poly, q.At))).ToList();
    }

    /// <summary>Një kolonë me seksionin e zgjedhur te çdo kryqëzim i lirë i akseve: një rresht i listës, një Ctrl+Z.</summary>
    public int ColumnsAtCrossings()
    {
        Cancel(); if (Tool != PlanTool.Column) Tool = PlanTool.Column;
        // kolona kthehet si rrjeta e vet; këndi te paneli shtohet mbi të
        double turn = ColAngle; var ops = FreeCrossings().Select(c => { ColAngle = turn + c.Deg; var o = AddOp(c.At); ColAngle = turn; return o; }).OfType<PlanOp>().Where(o => o.New is { Count: > 0 }).ToList(); if (ops.Count == 0) { Message = FreeCrossings().Count > 0 && LineNote.Length > 0 ? $"Kolona: {LineNote}" : "Çdo kryqëzim aksesh ka kolonën e vet"; Changed?.Invoke(); return 0; }
        var ids = S.NewIds(ops.Sum(o => o.New!.Count)); int k = 0; foreach (var o in ops) { int c = o.New!.Count; o.New = ids.GetRange(k, c); k += c; o.With = o != ops[0]; }
        ops[0].Text = ops.Count == 1 ? ops[0].Text : $"+ {ops.Count} kolona {ColShapes.TypeOf(ColBox.B, ColRound ? 0 : ColBox.H, ColOutline)[2..].Replace('x', '×')} te kryqëzimet e akseve";
        bool ok = Do(ops); if (ok) Message = ops[0].Text; Update(); return ok ? ops.Count : 0;
    }

    // ---------------- trarë te akset

    /// <summary>
    /// Hapësirat e lira të akseve të drejta: mes dy mbështetjeve të njëpasnjëshme (kolonë ose mur) pa tra e pa mur mes tyre. Hapësirat ngjitur
    /// dalin si një vijë, me numrin e tyre. Brenda kafazit (mur me mur, nën 4 m) dhe mbi 12 m nuk vihet tra vetë.
    /// </summary>
    public List<(P2 A, P2 B, int Spans)> FreeSpans()
    {
        var res = new List<(P2 A, P2 B, int Spans)>(); var hold = Lv.Els.Where(e => e.Cat is Cat.Column or Cat.Wall && e.Poly.Count >= 3).ToList(); var busy = Lv.Els.Where(e => (e.Cat == Cat.Beam && !e.Below || e.Cat == Cat.Wall) && (e.B - e.A).Len > 1).ToList();
        foreach (var g in S.Live.Grids.Where(g => g.C is null && (g.B - g.A).Len > 1 && (g.Tower.Length == 0 || Level.Tower.Length == 0 || g.Tower == Level.Tower)))
        {
            var u = (g.B - g.A).Unit; var at = new List<(double S, bool Wall, double H)>();
            foreach (var e in hold)
                if (e.Cat == Cat.Column) { double s = (e.A - g.A).Dot(u); var q = g.A + u * s; if (Geo.Inside(e.Poly, q) || Geo.DistToPoly(e.Poly, q) < BeamB / 2) at.Add((s, false, e.Poly.Max(v => Math.Abs((v - q).Dot(u))))); }
                else if (Analysis.CurveAxis.Of(e.E) is null && (e.B - e.A).Len is var l and > 1)
                {
                    var d = (e.B - e.A) / l; double cr = u.Cross(d); if (Math.Abs(cr) < 0.17) continue; double s = (e.A - g.A).Cross(d) / cr, t = (e.A - g.A).Cross(u) / cr; if (t > -e.E.B && t < l + e.E.B) at.Add((s, true, e.E.B / 2 / Math.Abs(cr)));
                }
            // kolona dhe muri në të njëjtin vend, a me më pak se 30 cm mes faqeve: një mbështetje
            var on = new List<(double S, bool Wall, double H)>(); foreach (var x in at.OrderBy(x => x.S)) if (on.Count > 0 && (x.S - on[^1].S < 600 || x.S - on[^1].S - x.H - on[^1].H < 300)) { if (on[^1].Wall && !x.Wall) on[^1] = x; } else on.Add(x);
            int n = 0; double from = 0; void End(double to) { if (n > 0) res.Add((g.A + u * from, g.A + u * to, n)); n = 0; }
            for (int i = 0; i + 1 < on.Count; i++)
            {
                double a = on[i].S, b = on[i + 1].S; var mid = g.A + u * ((a + b) / 2);
                bool free = b - a <= 12000 && !(on[i].Wall && on[i + 1].Wall && b - a < 4000)
                            && !busy.Any(e => { var v = (e.B - e.A).Unit; return Math.Abs(v.Cross(u)) < 0.05 && Math.Abs((mid - e.A).Dot(v.Perp)) < (e.E.B + BeamB) / 2 && (mid - e.A).Dot(v) is var t && t > 0 && t < (e.B - e.A).Len; });
                if (!free) { End(a); continue; } if (n++ == 0) from = a; if (i + 2 == on.Count) End(b);
            }
        }
        return res;
    }

    /// <summary>Trarë me seksionin e zgjedhur në çdo hapësirë të lirë të akseve, të ndarë te mbështetjet: një rresht i listës, një Ctrl+Z.</summary>
    public int BeamsOnAxes()
    {
        Cancel(); if (Tool != PlanTool.Beam) Tool = PlanTool.Beam; bool split = Split; Split = true; List<PlanOp> ops; try { ops = FreeSpans().SelectMany(x => LineOps(x.A, x.B)).ToList(); } finally { Split = split; }
        LineNote = ""; var add = ops.Where(o => o.Kind == PlanKinds.AddBeam).ToList(); if (add.Count == 0) { Message = Lv.Els.Count(e => e.Cat is Cat.Column or Cat.Wall) < 2 ? "Trarët shkojnë nga kolona te kolona: vër më parë kolonat te kryqëzimet e akseve" : "Mes kolonave të akseve ka tashmë trarë"; Changed?.Invoke(); return 0; }
        // rreshti i listës mban emrin e të gjithëve: trarët e parët, qoshet pas tyre
        ops = add.Concat(ops.Where(o => o.Kind != PlanKinds.AddBeam)).ToList(); var ids = S.NewIds(add.Sum(o => o.New!.Count)); int k = 0; foreach (var o in add) { int c = o.New!.Count; o.New = ids.GetRange(k, c); k += c; }
        foreach (var o in ops) o.With = o != ops[0]; int floors = Levels().Count(), here = add.Sum(o => o.Z!.Count(z => Math.Abs(z[0] - BeamTop(Level, (o.Poly![0] + o.Poly[^1]) / 2)) < 1));
        string text = $"+ {(here == 1 ? "1 tra" : $"{here} trarë")} {Cm(BeamB)}×{Cm(BeamH)} te akset" + (floors > 1 ? $" · {floors} kate" : ""); foreach (var o in ops) o.Text = text; bool ok = Do(ops); if (ok) Message = ops[0].Text; Update(); return ok ? here : 0;
    }

    /// <summary>Ndryshimi që do bënte klikimi tani; null kur mungon boshti, hapi ose zgjedhja.</summary>
    PlanOp? CopiesOp(P2 q) => Sel.Count == 0 ? null : Tool == PlanTool.Mirror ? Base is { } b && (Typed.Length > 0 ? Num1(Typed) is not null : (q - b).Len > 0.5) ? MirrorOp(b, AxisDeg(q)) : null : ArrayCount > MostNew ? null : ArrayOp(q);

    string CopiesPrompt()
    {
        if (Sel.Count == 0 && SelLines.Count == 0) return "Zgjidh elementin";
        if (Tool == PlanTool.Mirror) return Base is null ? "Boshti i pasqyrimit: kliko pikën e parë, ose zgjidh aksin te paneli" : "Boshti: kliko pikën e dytë, ose shkruaj këndin në gradë → Enter";
        if (Ring) return "Kliko qendrën e rrethit";
        return Base is null ? "Pika bazë: kap një pikë" : ArrayTotal ? "Kliko vendin e të fundit, ose shkruaj largësinë gjithsej në cm → Enter" : "Kliko vendin e të dytit, ose shkruaj hapin në cm → Enter · Tab = këndi";
    }
}
