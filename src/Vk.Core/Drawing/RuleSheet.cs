using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Fleta K-RR "Rregullat konstruktive": rregullat e librit me vlerat e tanishme, neni dhe a i kontrollon programi, në kolona sipas
/// elementit. Fleta më e vogël horizontale ku hyjnë të gjitha, me shkrimin aq të madh sa ta mbushë.
/// </summary>
public static class RuleSheet
{
    public const string Prefix = "K-RR-";
    const double Gap = 8;

    public static Sheet Make(Urim r, IEnumerable<RuleItem>? items = null)
    {
        var list = (items ?? RuleBook.All).ToList();
        var s = new Sheet { Code = Prefix + "01", Title = "RREGULLAT KONSTRUKTIVE", Key = "RREGULLAT", Scales = "pa shkallë" };
        s.Notes.Add($"Klasa {(r.Class == Ductility.DCH ? "DCH" : "DCM")}, beton {r.Concrete ?? "C30/37"}, çelik {r.Steel ?? "B500C"}.");
        s.Notes.Add("EC2 = EN 1992-1-1, EC8 = EN 1998-1, EC8-5 = EN 1998-5, me vlerat e rekomanduara. Pa nen = praktikë e studios.");
        s.Notes.Add("K = programi e kontrollon te çdo element; Z = programi e zbaton kur armon; D = kontrollohet me dorë.");
        s.Notes.Add("hc, bc = përmasat e kolonës; hw, bw = të traut ose murit; b0 = bërthama deri te mesi i stafës; lcl, ln = drita e lirë; Ø = shufra gjatësore.");
        if (list.Any(x => x.Bad?.Invoke(r) is not null)) s.Notes.Add("Me të kuqe: vlera e studios del jashtë normës.");
        foreach (var f in Formats.HOR)
        {
            var a = f.Area;
            (List<Block> B, List<(int Col, double Y)> Pos, double W)? best = null;
            // shkrimi nga 1.0 deri 1.8 herë; kolonat sa hyjnë me gjerësi të lexueshme
            for (double k = 1.0; k <= 1.8 + 1e-9; k += 0.05)
            {
                int n = Math.Max(1, (int)((a.W + Gap) / (160 * k + Gap)));
                double w = (a.W - (n - 1) * Gap) / n;
                var blocks = Blocks(list, r, w, k);
                double total = blocks.Sum(b => b.H);
                List<(int, double)>? pos = null;
                // kolona sa më të barabarta: lartësia më e vogël me të cilën hyjnë të gjitha
                for (double h = Math.Max(total / n, blocks.Max(b => b.H) + 10); h <= a.H && pos is null; h += 3) pos = Flow(blocks, n, h);
                if (pos is null) break;
                best = (blocks, pos, w);
            }
            if (best is not { } z) continue;
            s.Format = f;
            for (int i = 0; i < z.B.Count; i++) s.Content.Add(z.B[i].D, new P2(a.MinX + z.Pos[i].Col * (z.W + Gap), a.MaxY - z.Pos[i].Y));
            return s;
        }
        throw new InvalidOperationException("Rregullat nuk hyjnë në një fletë A0.");
    }

    /// <summary>Paketa K-RR për AutoCAD, DWG, DXF ose PDF.</summary>
    public static SheetPack Pack(Urim r, ProjectInfo? info = null, IEnumerable<RuleItem>? items = null) =>
        SheetPack.Make(new List<Sheet> { Make(info is null ? r : r.For(info), items) }, Prefix, info ?? new ProjectInfo());

    sealed record Block(Drawing D, double H, bool Head);

    static List<Block> Blocks(List<RuleItem> list, Urim r, double w, double k)
    {
        var res = new List<Block>();
        foreach (var g in list.GroupBy(x => x.Group))
        {
            res.Add(Head(g.Key, w, k));
            foreach (var x in g) res.Add(Row(x, r, w, k));
        }
        return res;
    }

    /// <summary>Kolona dhe lartësia e çdo blloku; titulli i grupit nuk mbetet vetëm në fund të kolonës. Null kur nuk hyjnë.</summary>
    static List<(int Col, double Y)>? Flow(List<Block> b, int n, double h)
    {
        var res = new List<(int, double)>(); int c = 0; double y = 0;
        for (int i = 0; i < b.Count; i++)
        {
            double need = b[i].H + (b[i].Head && i + 1 < b.Count ? b[i + 1].H : 0);
            if (y > 0 && y + need > h) { c++; y = 0; }
            if (c >= n || need > h) return null;
            res.Add((c, y)); y += b[i].H;
        }
        return res;
    }

    static Block Head(string g, double w, double k)
    {
        var d = new Drawing();
        d.T(new P2(0, -3.4 * k), 3.0 * k, g.ToUpperInvariant(), Layers.Title, HA.Left, VA.Top, 0, true);
        d.L(new P2(0, -7.6 * k), new P2(w, -7.6 * k), Layers.Thin);
        return new Block(d, 9 * k, true);
    }

    static Block Row(RuleItem x, Urim r, double w, double k)
    {
        double idW = 13 * k, valW = 52 * k, big = 1.9 * k, small = 1.6 * k;
        var d = new Drawing();
        bool bad = x.Bad?.Invoke(r) is not null;
        double tw = w - idW - valW - 3 * k, y = -1 * k;
        d.T(new P2(0, y), small, x.Id, Layers.Text, HA.Left, VA.Top);
        double Put(double px, double py, string t, double tWidth, double h, string layer, bool bold)
        {
            foreach (var ln in TitleBlock.Wrap(t, tWidth, h, bold)) { d.T(new P2(px, py), h, ln, layer, HA.Left, VA.Top, 0, bold); py -= h * 1.5; }
            return py;
        }
        double yt = Put(idW, y, x.Title, tw, big, Layers.Text, true) - 0.3 * k;
        yt = Put(idW, yt, x.Text, tw, small, Layers.Text, false);
        double vx = w - valW, yv = Put(vx, y, x.Value(r), valW, big, bad ? Layers.Bar : Layers.Text, true) - 0.3 * k;
        string how = x.How switch { RuleHow.Checked => "K", RuleHow.Applied => "Z", _ => "D" };
        yv = Put(vx, yv, (x.Clause.Length > 0 ? x.Clause : "praktikë") + $"  [{how}]", valW, small, Layers.Text, false);
        double hh = -Math.Min(yt, yv) + 0.6 * k;
        d.L(new P2(0, -hh), new P2(w, -hh), Layers.Table);
        return new Block(d, hh + 0.4 * k, false);
    }
}
