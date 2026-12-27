using Vk.Core.Edit;

namespace Vk.Core.Report;

/// <summary>
/// Renditja e faqeve nga larg afër për një pamje pa perspektivë. Renditja vetëm sipas largësisë së mesit gabon te faqet e gjata (trau i
/// fshehur del mbi soletë); këtu çdo faqe që kalon përmes rrafshit të një tjetre pritet te ai rrafsh, prandaj radha është gjithmonë e saktë.
/// </summary>
static class PaintOrder
{
    /// <summary>Faqe e sheshtë dhe konvekse që sheh nga syri: kulmet, normalja njësi, shtresa.</summary>
    public sealed record Face(List<P3> Q, P3 N, string Layer)
    {
        public double D { get; } = Solid.Dot(N, Q[0]);
    }

    const double Eps = 0.5;

    /// <summary>
    /// Të gjitha faqet duhet ta kenë normalen nga syri: pas rrafshit të njërës është gjithmonë më larg. Prandaj radha del: pjesët pas
    /// rrafshit, faqet mbi të, pjesët para tij.
    /// </summary>
    public static List<Face> BackToFront(List<Face> faces)
    {
        var res = new List<Face>(); var todo = new Stack<(List<Face> L, bool Done)>(); todo.Push((faces, false));
        while (todo.Count > 0)
        {
            var (l, done) = todo.Pop(); if (done || l.Count < 2) { res.AddRange(l); continue; }
            var s = Pick(l); var back = new List<Face>(); var on = new List<Face>(); var front = new List<Face>();
            foreach (var f in l)
            {
                if (ReferenceEquals(f, s)) { on.Add(f); continue; }
                switch (Side(f, s))
                {
                    case 0: on.Add(f); break;
                    case < 0: back.Add(f); break;
                    case 1: front.Add(f); break;
                    default: var (b, q) = Cut(f, s); if (b is not null) back.Add(b); if (q is not null) front.Add(q); break;
                }
            }
            todo.Push((front, false)); todo.Push((on, true)); todo.Push((back, false));
        }
        return res;
    }

    /// <summary>−1 pas rrafshit të <paramref name="s"/>, 0 mbi të, 1 para tij, 2 kalon përmes tij.</summary>
    static int Side(Face f, Face s)
    {
        bool b = false, a = false; foreach (var q in f.Q) { double d = Solid.Dot(s.N, q) - s.D; if (d < -Eps) b = true; else if (d > Eps) a = true; }
        return a && b ? 2 : a ? 1 : b ? -1 : 0;
    }

    /// <summary>Rrafshi që ndan më mirë: pak faqe të prera dhe dy anë të barabarta. Pak kandidatë, gjithmonë të njëjtët, mbi një pjesë të listës.</summary>
    static Face Pick(List<Face> l)
    {
        const int Tries = 9, Look = 160; Face best = l[0]; double cost = double.MaxValue; int step = Math.Max(1, l.Count / Look);
        for (int t = 0; t < Math.Min(Tries, l.Count); t++)
        {
            var s = l[(int)((long)t * l.Count / Math.Min(Tries, l.Count))]; int a = 0, b = 0, cut = 0;
            for (int i = 0; i < l.Count; i += step) switch (Side(l[i], s)) { case 1: a++; break; case -1: b++; break; case 2: cut++; break; }
            double c = 6.0 * cut + Math.Abs(a - b); if (c < cost) (cost, best) = (c, s);
        }
        return best;
    }

    static (Face? Back, Face? Front) Cut(Face f, Face s)
    {
        var a = new List<P3>(); var b = new List<P3>(); int n = f.Q.Count;
        for (int i = 0; i < n; i++)
        {
            P3 p = f.Q[i], q = f.Q[(i + 1) % n]; double dp = Solid.Dot(s.N, p) - s.D, dq = Solid.Dot(s.N, q) - s.D;
            if (dp >= 0) a.Add(p); if (dp <= 0) b.Add(p); if (dp * dq < 0) { var m = p + (q - p) * (dp / (dp - dq)); a.Add(m); b.Add(m); }
        }
        return (b.Count > 2 ? f with { Q = b } : null, a.Count > 2 ? f with { Q = a } : null);
    }
}
