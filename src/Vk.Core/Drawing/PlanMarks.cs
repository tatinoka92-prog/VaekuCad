using System.Text.RegularExpressions;
using Vk.Core.Analysis;

namespace Vk.Core.Drawing;

/// <summary>
/// Plani TIP dhe markat e trarëve. Plani vizaton katin e parë të grupit; betoni është i njëjtë te të gjithë, por armimi mund të mos jetë: trau T3 i
/// KATIT 3 te KATI 4 mund të quhet T4 në fletët K-B. Pa e thënë te plani, te KATI 4 do të vendosej hekuri i T3.
/// </summary>
public static partial class PlanSheet
{
    static readonly Regex SpanRx = new(@"^(.*)-(\d+)$");
    internal static (string Line, string Span) Split(string label) => SpanRx.Match(label) is { Success: true } m ? (m.Groups[1].Value, m.Groups[2].Value) : (label, "");

    /// <summary>Trarët e katit <paramref name="fl"/> me markën që kanë te një kat tjetër i të njëjtit plan; vetëm ata që quhen ndryshe.</summary>
    internal static List<(BeamEl Beam, string Now)> OtherMarks(Floor fl, IReadOnlyList<BeamEl> upper)
    {
        var res = new List<(BeamEl, string)>();
        foreach (var b in fl.Beams.Where(b => b.Label.Length > 0))
            if (Twin(b, upper) is { Label.Length: > 0 } o && o.Label != b.Label) res.Add((b, o.Label));
        return res;
    }

    /// <summary>I njëjti tra te një kat tjetër i grupit TIP. Mesi i hapësirës lëviz pak kur kolona ngushtohet vetëm te njëri skaj, prandaj lejohet 16 cm.</summary>
    internal static BeamEl? Twin(BeamEl b, IEnumerable<BeamEl> other) =>
        other.Where(o => (o.Mid - b.Mid).Len < 160 && Math.Abs(o.U.X * b.U.Y - o.U.Y * b.U.X) < 0.05).OrderBy(o => Math.Abs(o.Dz - b.Dz)).ThenBy(o => (o.Mid - b.Mid).Len).FirstOrDefault();

    /// <summary>"KATI 4: T3 është T4; KATI 5 ÷ TARACA: T3 te aksi 1, 2 është T2." Bosh kur asnjë tra nuk quhet ndryshe.</summary>
    internal static string MarksByFloor(Floor fl)
    {
        var rows = new List<(Level A, Level B, string Text)>();
        foreach (var (level, beams) in fl.Upper)
        {
            var other = OtherMarks(fl, beams); var now = other.ToDictionary(x => x.Beam, x => x.Now); var says = new List<string>();
            foreach (var g in fl.Beams.Where(b => b.Label.Length > 0).GroupBy(b => Split(b.Label).Line).OrderBy(g => g.Key, NaturalComparer.Instance))
            {
                if (!g.Any(now.ContainsKey)) continue;
                // e gjithë linja me një emër të ri: "T3 është T4"; përndryshe hapësira për hapësirë
                bool lines = g.All(b => !now.TryGetValue(b, out var n) || Split(n).Span == Split(b.Label).Span) && g.GroupBy(b => b.Axis).All(a => a.Select(b => Split(now.GetValueOrDefault(b, b.Label)).Line).Distinct().Count() == 1);
                string Was(BeamEl b) => lines ? g.Key : b.Label; string Now(BeamEl b) { var n = now.GetValueOrDefault(b, b.Label); return lines ? Split(n).Line : n; }
                foreach (var w in g.GroupBy(Was).OrderBy(x => x.Key, NaturalComparer.Instance))
                {
                    var to = w.GroupBy(Now).ToList(); if (to.Count == 1) { says.Add($"{w.Key} është {to[0].Key}"); continue; }
                    foreach (var t in to.Where(t => t.Key != w.Key))
                    {
                        var ax = t.Select(b => b.Axis).Where(a => a.Length > 0).Distinct().OrderBy(a => a, NaturalComparer.Instance).ToList();
                        says.Add(ax.Count > 0 ? $"{w.Key} te aksi {string.Join(", ", ax)} është {t.Key}" : $"{t.Count()} nga {w.Count()} trarët {w.Key} janë {t.Key}");
                    }
                }
            }
            string text = string.Join(", ", says);
            if (rows.Count > 0 && rows[^1].Text == text) rows[^1] = (rows[^1].A, level, text); else rows.Add((level, level, text));
        }
        return string.Join("; ", rows.Where(r => r.Text.Length > 0).Select(r => $"{Edit.PlanTowers.Short(r.A)}{(r.A == r.B ? "" : " ÷ " + Edit.PlanTowers.Short(r.B))}: {r.Text}"));
    }

    /// <summary>Shënimi i markave sipas katit; kur lista nuk nxë te shënimet e fletës, mbetet paralajmërimi se te cilat kate vlejnë markat e planit.</summary>
    static void AddMarks(Sheet sh, IReadOnlyList<Floor> fls)
    {
        foreach (var fl in fls)
        {
            var list = MarksByFloor(fl); if (list.Length == 0) continue; string who = fls.Count > 1 ? $"{fl.Label}: t" : "T";
            var full = $"{who}rarët që te katet e sipërme kanë armim tjetër (fletët K-B): {list}.";
            sh.Notes.Add(TitleBlock.NotesFit(sh.Format, sh.Notes.Append(full).ToList()) ? full
                : $"{who}rarët: markat e planit vlejnë për {Edit.PlanTowers.Short(fl.Levels[0])}; te katet e sipërme disa trarë kanë armim tjetër, sipas katit te titulli i çdo trau në fletët K-B.");
        }
    }
}
