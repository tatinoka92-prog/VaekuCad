using Vk.Core.Drawing;

namespace Vk.Core.Library;

using Dwg = Vk.Core.Drawing.Drawing;

/// <summary>
/// Figura e vogël e modelit për listën: pjesa kryesore e vizatimit (prerja ose forma e parë), pa tekste dhe pa kuota, që stafa të
/// shihet edhe në 60 piksel.
/// </summary>
public static class LibThumb
{
    const double Gap = 2.5;   // mm letre: vijat më afër se kaq janë e njëjta figurë

    public static Dwg Of(LibEntry e) => Of(e.Build());

    public static Dwg Of(LibResult r)
    {
        var parts = new List<(Box B, List<Prim> L)>();
        foreach (var p in r.Picture.Items)
        {
            if (p is Text or Dim || p.Layer is Layers.Dim or Layers.Thin or Layers.Title) continue;
            var b = Box.Empty; p.Extend(ref b);
            var l = new List<Prim> { p };
            // bashkon të gjitha pjesët që prek
            for (int i = parts.Count - 1; i >= 0; i--)
                if (parts[i].B.MinX <= b.MaxX + Gap && parts[i].B.MaxX >= b.MinX - Gap && parts[i].B.MinY <= b.MaxY + Gap && parts[i].B.MaxY >= b.MinY - Gap)
                {
                    var q = parts[i];
                    b = new Box(Math.Min(b.MinX, q.B.MinX), Math.Min(b.MinY, q.B.MinY), Math.Max(b.MaxX, q.B.MaxX), Math.Max(b.MaxY, q.B.MaxY));
                    l.InsertRange(0, q.L);
                    parts.RemoveAt(i);
                    i = parts.Count;   // kutia u rrit: shiko sërish nga fillimi
                }
            parts.Add((b, l));
        }
        var d = new Dwg("figura e vogël");
        if (parts.Count == 0) return d;
        // figura që nuk është as shirit i gjatë as thërrime: më e madhja sipas brinjës së shkurtër, deri te 3 herë më e gjatë
        double Score((Box B, List<Prim> L) q) => Math.Min(Math.Min(q.B.W, q.B.H), Math.Max(q.B.W, q.B.H) / 1.6) / Math.Max(1, Math.Max(q.B.W, q.B.H) / (3 * Math.Max(1, Math.Min(q.B.W, q.B.H))))
            * (q.L.Any(p => p is Circle { Fill: true }) ? 1.6 : 1);   // prerja (ka pikat e shufrave) para pamjes në lartësi
        var best = parts.OrderByDescending(Score).First();
        // renditja e vizatimit ruhet: betoni poshtë, hekurat sipër
        var keep = best.L.ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var p in r.Picture.Items) if (keep.Contains(p)) d.Items.Add(p);
        return d;
    }
}
