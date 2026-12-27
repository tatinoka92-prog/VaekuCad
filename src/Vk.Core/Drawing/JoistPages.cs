using Vk.Core.Rules;

namespace Vk.Core.Drawing;

/// <summary>
/// Kati me shumë tipe travetash (dy kulla, akse të parregullta): kur gjithçka nuk nxë në një fletë deri A1, ndahet në disa fletë A1
/// të mbushura. E para ka detajet tip, prerjet e para, TABELËN E BRINJËVE dhe poshtë djathtas PLANIN E TIPEVE; të tjerat prerjet
/// gjatë brinjës me radhë, tri në rresht; e fundit TABELËN E HEKURIT.
/// </summary>
public static partial class JoistSheet
{
    static List<Sheet> Pages(VkProject p, Urim r, JoistFloor jf, SheetPick pk, Func<string> next)
    {
        var f = pk.Format ?? Formats.A1; string code = "";
        var one = PileSheet.Pack(new List<JoistFloor> { jf }, (part, k) => Content(p, r, part[0], k), () => code = next(), _ => pk)[0].Sheet;
        if (Paper(one.Format) <= Paper(f) && !one.Warnings.Any(w => w.Contains("nuk nxë") || w.Contains("nuk e nxë"))) return new() { one };

        int sr = pk.View ?? 20, sd = pk.Section ?? 10; var a = f.Area;
        // tri prerje në rresht: ndërprerja afrohet sa duhet
        var rest = new Queue<Drawing>(Ribs(p, r, jf, sr, (a.W - 4 * Gap) / 3)); var top = Head(p, r, jf, sr, sd, loose: true);
        bool Fits(IEnumerable<Drawing> items) => PileSheet.Shelf(f, items.ToList()) is not null;
        var key = KeyPlan(p, r, jf, true); int nr = jf.Types.Sum(t => t.Rep.Dirs.Count + t.Rep.Zones.Count);
        var foot = Split(nr, i => TypeTable(jf, i.Skip, i.Take), 60, a.W - key.Extents.W - 2 * Gap, a.H * 0.6).Append(key).ToList();
        var sch = PileSheet.Schedule(jf.Bars.Select(b => (b, jf.Same))); string tt = $"TABELA E HEKURIT – {jf.Name}"; var sum = Blocks.SummaryTable(sch);
        var bars = Split(sch.Rows.Count, i => Blocks.BarTable(sch, i.Skip == 0 ? tt : tt + " (vazhdim)", "kat", i.Skip, i.Take), 14, a.W, a.H - 2 * Gap).Append(sum).ToList();

        var pages = new List<List<Drawing>>(); bool now = Fits(top.Concat(foot)) || top.Count == 0 && Fits(foot);
        while (rest.Count > 0 || top.Count > 0)
        {
            var end = now && pages.Count == 0 ? foot : new List<Drawing>(); var page = new List<Drawing>(top); top = new();
            while (rest.Count > 0 && Fits(page.Append(rest.Peek()).Concat(end))) page.Add(rest.Dequeue());
            if (page.Count == 0) page.Add(rest.Dequeue());      // një prerje më e gjerë se fleta: del me paralajmërim
            page.AddRange(end); pages.Add(page);
        }
        // tabelat bashkë te fleta e fundit ose në fletën e vet; një nga një vetëm kur nuk nxënë as aty
        void Tail(List<Drawing> set)
        {
            if (Fits(pages[^1].Concat(set))) { pages[^1].AddRange(set); return; }
            if (Fits(set)) { pages.Add(new(set)); return; }
            foreach (var t in set) { if (!Fits(pages[^1].Append(t))) pages.Add(new()); pages[^1].Add(t); }
        }
        if (!now) Tail(foot);
        Tail(bars);

        var codes = pages.Select((_, i) => i == 0 ? code : next()).ToList(); string plan = codes[pages.FindIndex(x => x.Contains(key))];
        var res = new List<Sheet>(); var notes = Notes(p, r, jf);
        for (int i = 0; i < pages.Count; i++)
        {
            var ff = f; var d = PileSheet.Shelf(f, pages[i]);
            // fleta e fundit merr formatin më të vogël që e mban
            if (i == pages.Count - 1 && pk.Format is null && TitleBlock.NotesFit(Formats.A2H, notes) && PileSheet.Shelf(Formats.A2H, pages[i]) is { } small) { ff = Formats.A2H; d = small; }
            var sh = new Sheet
            {
                Code = codes[i], Format = ff, Content = d ?? PileSheet.Shelf(f, pages[i], force: true)!, Scales = Scales(jf, sr, sd, true),
                Title = Title(jf) + $" ({i + 1}/{pages.Count})", Key = i == 0 ? Owner(jf) : $"{Owner(jf)} · fleta {i + 1}",
            };
            if (d is null) sh.Warnings.Add($"{ff.Name}: nuk nxë.");
            sh.Owners.Add(Owner(jf)); sh.Notes.AddRange(notes);
            if (codes[i] != plan) sh.Notes.Add($"Tabela e brinjëve dhe plani i tipeve: fleta {plan}.");
            if (i == 0) sh.Warnings.AddRange(Warnings(jf));
            res.Add(sh);
        }
        return res;
    }

    /// <summary>Tabela e gjatë në copa të barabarta krah njëra-tjetrës: rreth <paramref name="want"/> rreshta secila, sa lejon gjerësia dhe lartësia.</summary>
    static List<Drawing> Split(int rows, Func<(int Skip, int Take), Drawing> table, int want, double wide, double high)
    {
        if (rows <= 1) return new() { table((0, int.MaxValue)) };
        var one = table((0, 1)).Extents; double row = Math.Max(1, table((0, 2)).Extents.H - one.H);
        int side = Math.Max(1, (int)((wide - PileSheet.Gap) / (one.W + PileSheet.Gap))), max = Math.Max(2, 1 + (int)((high - one.H) / row));
        int n = Math.Max(Math.Min(side, (int)Math.Ceiling(rows / (double)want)), (int)Math.Ceiling(rows / (double)max)), each = (int)Math.Ceiling(rows / (double)n);
        return Enumerable.Range(0, n).Where(i => i * each < rows).Select(i => table((i * each, each))).ToList();
    }

    static double Paper(SheetFormat f) => f.W * f.H;
}
