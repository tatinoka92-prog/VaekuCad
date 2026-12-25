using System.Text;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

/// <summary>Lista e ndryshimeve të planit, për t'i bërë te MIDAS-i dhe Revit-i: çdo ndryshim me elementet dhe vlerat para dhe pas.</summary>
public static class PlanReport
{
    public static string Csv(PlanSession s)
    {
        var old = s.Source.Elements.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        var now = s.Live.Elements.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        static string Q(string v) => v.Contains(';') || v.Contains('"') ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
        static string N(double mm) => Num.F(Math.Round(mm / 10, 1), "0.#");
        static string Size(Element? e) => e is null ? "" : e.Cat == Cat.Column && Section.Of(e).Kind == ShapeKind.Circle ? $"Ø{N(e.B)}" : e.Cat is Cat.Column or Cat.Beam && e.H > 0 ? $"{N(e.B)}x{N(e.H)}" : N(e.B);
        static string At(Element? e) => e is null ? "" : e.Cat is Cat.Slab or Cat.Foundation or Cat.Stair && e.Outline.Count > 0 ? $"{e.Outline.Count} kulme"
            : e.Cat == Cat.Column ? $"({N(e.P1.X)}, {N(e.P1.Y)})" : $"({N(e.P1.X)}, {N(e.P1.Y)}) - ({N(e.P2.X)}, {N(e.P2.Y)})";
        var b = new StringBuilder("Nr;Ndryshimi;Kati;Elementi (id);Seksioni para (cm);Seksioni pas (cm);Vendi para (cm);Vendi pas (cm)\r\n");
        for (int i = 0; i < s.File.Ops.Count; i++)
        {
            var o = s.File.Ops[i];
            foreach (var id in o.Ids.Where(_ => o.Kind != PlanKinds.Copy && !(o.Kind == PlanKinds.Mirror && o.New is not null)).Concat(o.New ?? new()))
            {
                old.TryGetValue(id, out var a); now.TryGetValue(id, out var c);
                b.Append(string.Join(";", new[] { $"{i + 1}", o.Text, o.Level, id, Size(a), c is null ? "fshirë" : Size(c), At(a), At(c) }.Select(Q))).Append("\r\n");
            }
        }
        return b.ToString();
    }
}
