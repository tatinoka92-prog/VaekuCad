using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Tests;

/// <summary>Modele të vogla sintetike të një kati për soletat (mm): trarë, kolona, mure dhe soleta me përmasa të rrumbullakëta, për llogari me dorë.</summary>
public sealed class SlabCase
{
    public VkProject P { get; } = new() { Source = "demo" };
    public Element S = null!;
    int _id = 1;
    public SlabCase(string conc = "C30/37")
    {
        P.Info = new ProjectInfo { Name = "T", Concrete = conc };
        P.Levels.Add(new Level { Name = "THEMELI", Elev = 0 }); P.Levels.Add(new Level { Name = "KATI 1", Elev = 3000 });
        P.Grids.Add(new Grid { Name = "1", A = new P2(0, -2000), B = new P2(0, 9000) }); P.Grids.Add(new Grid { Name = "A", A = new P2(-2000, 0), B = new P2(9000, 0) });
    }
    /// <summary>Dhomë L × B me trarë 30×50 në katër anët dhe kolona 40×40 te qoshet.</summary>
    public static SlabCase Room(double l, double b) => new SlabCase().Beam(0, 0, l, 0).Beam(0, b, l, b).Beam(0, 0, 0, b).Beam(l, 0, l, b).Col(0, 0).Col(l, 0).Col(0, b).Col(l, b);
    static List<P3> Poly(double z, double[] xy) => Enumerable.Range(0, xy.Length / 2).Select(k => new P3(xy[2 * k], xy[2 * k + 1], z)).ToList();
    public SlabCase Add(Element e) { P.Elements.Add(e); return this; }
    public SlabCase Col(double x, double y, double b = 400, double n = 0, bool above = false) => Add(new Element
    {
        Id = $"C{_id++}", Cat = Cat.Column, Type = $"K {b / 10:0}x{b / 10:0}", B = b, H = b, P1 = new P3(x, y, above ? 3000 : 0), P2 = new P3(x, y, above ? 6000 : 3000),
        BaseLevel = above ? "KATI 1" : "THEMELI", TopLevel = above ? "KATI 2" : "KATI 1", Req = n > 0 ? new Requirement { NEd = n, AsLong = 1000, Source = "demo" } : null
    });
    public SlabCase Beam(double x0, double y0, double x1, double y1, double b = 300, double h = 500, double dz = 0) =>
        Add(new Element { Id = $"B{_id++}", Cat = Cat.Beam, Type = $"T {b / 10:0}x{h / 10:0}", B = b, H = h, P1 = new P3(x0, y0, 3000 + dz), P2 = new P3(x1, y1, 3000 + dz) });
    public SlabCase Slab(double h, double dz, params double[] xy) => SlabOf($"Soletë {h / 10:0}", h, dz, xy);
    public SlabCase SlabOf(string type, double h, double dz, params double[] xy) => Add(S = new Element { Id = $"S{_id++}", Cat = Cat.Slab, Type = type, B = h, Outline = Poly(3000 + dz, xy) });
    public SlabCase Hole(params double[] xy) { S.Holes.Add(Poly(S.Outline[0].Z, xy)); return this; }
    /// <summary>Mur poshtë katit (0 → 3 m), ose sipër tij me lartësi <paramref name="up"/>.</summary>
    public SlabCase Wall(double x0, double y0, double x1, double y1, double t = 250, double up = 0) => Add(new Element
    {
        Id = $"W{_id++}", Cat = Cat.Wall, Type = $"MUR {t / 10:0}", B = t, H = up > 0 ? up : 3000, P1 = new P3(x0, y0, up > 0 ? 3000 : 0), P2 = new P3(x1, y1, up > 0 ? 3000 : 0),
        BaseLevel = up > 0 ? "KATI 1" : "THEMELI", TopLevel = up > 0 ? up > 2500 ? "KATI 2" : "" : "KATI 1"
    });
    public SlabCase Storey() { P.Levels.Add(new Level { Name = "KATI 2", Elev = 6000 }); return this; }

    public Urim R => (Rules ?? new Urim()).For(P.Info);
    public Urim? Rules { get; set; }
    public SlabFloorDesign Run() => SlabDesign.Run(P, R).Single(f => f.Fl.Z == 3000);
    public JoistFloor Joists() => JoistDesign.Run(P, R).Single();
    public List<CheckLine> Lines() => Checker.Run(P, R).Where(c => c.Cat == Cat.Slab).SelectMany(c => c.Lines).ToList();
    /// <summary>Paneli që përmban pikën dhe drejtimi i tij përgjatë (x, y).</summary>
    public static (SlabPanelDesign P, int J) At(SlabFloorDesign fd, double x, double y, P2 along)
    {
        var pd = fd.Panels.Single(q => q.A.Contains(new P2(x, y))); return (pd, Math.Abs(pd.W[0].Dot(along)) > 0.9 ? 0 : 1);
    }
}
