namespace Vk.Core.Drawing;

/// <summary>Formati i fletës. Shiriti i titullit 56 mm djathtas; zona e vizatimit = gjerësia − 75 mm.</summary>
public sealed record SheetFormat(string Name, double W, double H)
{
    public const double Left = 14, Right = 5, Top = 5, Bottom = 5, Strip = 56;
    public bool Vertical => H > W;
    /// <summary>Zona e lirë për vizatime (pa shiritin e titullit), me 4 mm hapësirë brenda kornizës.</summary>
    public Box Area => new(Left + 4, Bottom + 4, W - Right - Strip - 4, H - Top - 4);
    public override string ToString() => Name;
}

public static class Formats
{
    public static readonly SheetFormat A3 = new("A3", 420, 297);
    public static readonly SheetFormat A3V = new("A3 vertikal", 297, 420);
    public static readonly SheetFormat A2H = new("A2 horizontal", 594, 420);
    public static readonly SheetFormat A2 = new("A2", 420, 594);
    public static readonly SheetFormat A1 = new("A1", 841, 594);
    public static readonly SheetFormat A1V = new("A1 vertikal", 594, 841);
    public static readonly SheetFormat A0 = new("A0", 1189, 841);
    public static readonly SheetFormat A0V = new("A0 vertikal", 841, 1189);

    /// <summary>Horizontale: planet (K-SP, K-KP), soletat (K-S), themeli (K-TH), trarët (K-B).</summary>
    public static readonly SheetFormat[] HOR = { A3, A2H, A1, A0 };
    /// <summary>Vertikale: kolonat (K-K), muret (K-M), bërthama e ashensorit.</summary>
    public static readonly SheetFormat[] VER = { A3V, A2, A1V, A0V };
}

/// <summary>Një fletë e gatshme: korniza + shiriti i titullit + përmbajtja.</summary>
/// <summary>Pamja kryesore e një prerjeje në fletë: shkalla dhe cepi poshtë majtas i vizatimit në mm letre të vetë pamjes.</summary>
public sealed record CutPlace(double Sc, P2 Min)
{
    /// <summary>Pika e fletës (mm) në koordinatat e prerjes (vendi përgjatë vijës, kuota), kur blloku "prerja" zë kutinë <paramref name="box"/>.</summary>
    public P2 At(Box box, P2 q) => (q - box.Min + Min) * Sc;
}

public sealed class Sheet
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    /// <summary>
    /// Çelësi i fletës për zgjedhjet me dorë (zhvendosjet e blloqeve): marka e kolonës (K1) ose e murit (MURI 1, M1);
    /// fletët e tjera (prerjet e kafazit, bazamenti) titulli i tyre.
    /// </summary>
    public string Key { get => key ?? Title; set => key = value; }
    string? key;
    /// <summary>Çelësi i blloqeve të lëvizura ose të fshira me dorë: ai i fletës, i veçantë për çdo format te "Optimizo fletët" (vendosja është tjetër).</summary>
    public string EditKey { get => editKey ?? Key; set => editKey = value; }
    string? editKey;
    /// <summary>Faqja e detajeve (<see cref="Vk.Core.Details.DetailPage.Id"/>) kur fleta mban vetëm detaje të bibliotekës: K-D, dhe detajet e gërmimit te K-GR.</summary>
    public string? Page { get; set; }
    /// <summary>Çelësat e fletëve që u bashkuan në këtë (<see cref="SheetOptions.Atoms"/>); null = një fletë e programit.</summary>
    internal List<string>? Atoms { get; set; }
    /// <summary>Vizatimi i vetëm i fletës së një detaji (radieri, kokat e kolonave) që mund të kalojë te vendi bosh i një flete tjetër të atij kati.</summary>
    internal Drawing? Lone { get; set; }
    /// <summary>Çelësi i formatit dhe shkallës me dorë kur fleta e ka të vetin (prerjet e shkallës në lartësi); null = marka e elementit.</summary>
    public string? OptKey { get; set; }
    /// <summary>
    /// Markat e elementeve që vizatohen në fletë (kolona: K1; kafazi/grupi i mureve: të gjitha muret e tij; bazamenti: BAZAMENTI):
    /// "Design" vetëm për disa elemente vizaton fletët ku bëjnë pjesë.
    /// </summary>
    public List<string> Owners { get; } = new();
    /// <summary>Pamjet dhe prerjet e trarëve që zunë vendin bosh të fletës (jashtë kolonave pamje | prerje | tabela).</summary>
    internal HashSet<string> Tucked { get; } = new();
    /// <summary>Sa e zënë blloqet fushën e fletës (0–1), pa vendndodhjen: fletët e trarëve e përdorin për të zgjedhur formatin.</summary>
    internal double Used { get; set; }
    /// <summary>Fleta i përket njërit prej elementeve të zgjedhur (marka ose çelësi i fletës).</summary>
    public bool OwnedBy(ICollection<string> marks) => marks.Contains(Key) || Owners.Any(marks.Contains);
    /// <summary>Shkallët e fletës ("1:50, 1:25"); e njëjta shkallë shkruhet një herë.</summary>
    public string Scales { get => scales; set => scales = string.Join(", ", value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct()); }
    string scales = "";
    public SheetFormat Format { get; set; } = Formats.A2;
    public Drawing Content { get; set; } = new();
    public List<string> Warnings { get; } = new();
    /// <summary>Rreshtat e pamjes së trarëve në fletë (K-B), në vendet e programit: ku mund të priten dhe me cilin bashkohen (<see cref="BeamRows"/>).</summary>
    public List<BeamRow> Rows { get; } = new();
    /// <summary>Planet e strukturave në fletë (K-SP), në vendet ku bien: me to fleta punohet si plani (etiketat, kuotat, zgjedhja e elementeve).</summary>
    public List<SheetPlan> Plans { get; } = new();
    /// <summary>Legjenda dhe çelësi i kuotave të fletës K-SP, që lëvizen me maus.</summary>
    public List<SheetPart> Parts { get; } = new();
    /// <summary>Prerja e objektit (K-PO): shkalla dhe vendi i pamjes, për ta lexuar me maus kuotën dhe katin; null te fletët e tjera.</summary>
    public CutPlace? Section { get; set; }
    /// <summary>Shënimet teknike: në shiritin e titullit (si te Union Bank), jo në zonën e vizatimit.</summary>
    public List<string> Notes { get; } = new();

    /// <summary>Vizatimi i plotë (në mm letre, origjina poshtë-majtas).</summary>
    public Drawing Build(ProjectInfo info)
    {
        var d = new Drawing(Code);
        TitleBlock.Draw(d, Format, info, Code, Title, Scales, Notes);
        d.Items.AddRange(Content.Items);
        return d;
    }
}

/// <summary>Korniza dhe shiriti i titullit VK (56 mm, OBJEKTI 44 mm).</summary>
public static class TitleBlock
{
    /// <summary>
    /// Titulli me listë të gjatë në kllapa (akset e kolonës) që nuk nxë: lista pritet nga fundi dhe shkruhet sa mbeten
    /// ("A/1, A/2 … +55"); lista e plotë është te vetë vizatimi.
    /// </summary>
    internal static string Shorter(string text, Func<string, bool> room)
    {
        int a = text.LastIndexOf('('), z = text.LastIndexOf(')'); if (a < 0 || z < a) return text;
        var items = text[(a + 1)..z].Split(", "); if (items.Length < 3) return text;
        for (int n = items.Length - 1; n >= 1; n--)
        {
            string t = $"{text[..(a + 1)]}{string.Join(", ", items.Take(n))} … +{items.Length - n}{text[z..]}";
            if (room(t) || n == 1) return t;
        }
        return text;
    }

    public static void Draw(Drawing d, SheetFormat f, ProjectInfo info, string code, string title, string scales,
                            IReadOnlyList<string>? notes = null)
    {
        double W = f.W, H = f.H;
        d.Rect(new P2(0, 0), new P2(W, H), Layers.FrameThin);
        double x0 = SheetFormat.Left, y0 = SheetFormat.Bottom, x1 = W - SheetFormat.Right, y1 = H - SheetFormat.Top;
        d.Rect(new P2(x0, y0), new P2(x1, y1), Layers.Frame);
        double sx0 = x1 - SheetFormat.Strip, sx1 = x1, sw = SheetFormat.Strip, pad = 2.0;
        d.L(new P2(sx0, y0), new P2(sx0, y1), Layers.Frame);

        double y = y1;
        void Row(double h, string label, Action<double, double>? body = null, bool thick = false)
        {
            double top = y; y -= h;
            d.L(new P2(sx0, y), new P2(sx1, y), thick ? Layers.Frame : Layers.FrameThin);
            if (label.Length > 0) d.T(new P2(sx0 + pad, top - pad), 1.6, label, Layers.Text, HA.Left, VA.Top);
            body?.Invoke(top, y);
        }
        void Lines(double top, IEnumerable<string> lines, double h, double startOff = 5.5, bool bold = false, HA ha = HA.Left)
        {
            double yy = top - startOff;
            foreach (var ln in lines)
            {
                var px = ha == HA.Center ? sx0 + sw / 2 : sx0 + pad;
                d.T(new P2(px, yy), h, ln, Layers.Title, ha, VA.Top, 0, bold);
                yy -= h * 1.45;
            }
        }

        // teksti zvogëlohet (deri 1.8 mm) sa të hyjë në kutinë e tij: titulli i gjatë nuk del mbi rreshtin tjetër
        void Fit(double top, double bot, string text, double h, double startOff)
        {
            bool Room(string t) => startOff + (Wrap(t, sw - 2 * pad, h, true).Count - 1) * h * 1.45 + h <= top - bot - 0.8;
            while (h > 1.8 && !Room(text)) h = Math.Round(h - 0.2, 1);
            if (!Room(text)) text = Shorter(text, Room);
            Lines(top, Wrap(text, sw - 2 * pad, h, true), h, startOff, true);
        }

        Row(22, "", (t, b) =>
        {
            d.T(new P2(sx0 + sw / 2, t - 4), 7, "VAEKU", Layers.Title, HA.Center, VA.Top, 0, true);
            d.T(new P2(sx0 + sw / 2, t - 13.5), 1.8, "STUDIO PROJEKTIMI", Layers.Text, HA.Center, VA.Top);
            d.T(new P2(sx0 + sw / 2, t - 16.5), 1.8, "STRUKTURA", Layers.Text, HA.Center, VA.Top);
        }, true);
        Row(14, "INVESTITORI", (t, b) => Lines(t, Wrap(info.Investor, sw - 2 * pad, 2.2), 2.2));
        Row(44, "OBJEKTI", (t, b) => Fit(t, b, info.Object.Length > 0 ? info.Object : info.Name, 3.2, 6.5), true);
        Row(12, "VENDNDODHJA", (t, b) => Lines(t, Wrap(info.Location, sw - 2 * pad, 2.0), 2.0));
        Row(10, "FAZA", (t, b) => Lines(t, new[] { info.Phase }, 2.2));

        // pjesa e poshtme, nga poshtë lart
        double yb = y0;
        void RowUp(double h, string label, Action<double, double>? body = null, bool thick = false)
        {
            double bot = yb; yb += h;
            d.L(new P2(sx0, yb), new P2(sx1, yb), thick ? Layers.Frame : Layers.FrameThin);
            if (label.Length > 0) d.T(new P2(sx0 + pad, yb - pad), 1.6, label, Layers.Text, HA.Left, VA.Top);
            body?.Invoke(yb, bot);
        }
        RowUp(18, "FLETA", (t, b) => d.T(new P2(sx0 + sw / 2, b + 4), 6, code, Layers.Title, HA.Center, VA.Bottom, 0, true), true);
        RowUp(10, "DATA", (t, b) => d.T(new P2(sx0 + pad, b + 2), 2.2, info.Date, Layers.Title));
        RowUp(10, "", (t, b) =>
        {
            d.L(new P2(sx0 + sw * 0.55, b), new P2(sx0 + sw * 0.55, t), Layers.FrameThin);
            d.T(new P2(sx0 + pad, t - pad), 1.6, "SHKALLA", Layers.Text, HA.Left, VA.Top);
            d.T(new P2(sx0 + sw * 0.55 + pad, t - pad), 1.6, "FORMATI", Layers.Text, HA.Left, VA.Top);
            d.T(new P2(sx0 + pad, b + 2), 2.0, scales, Layers.Title);
            d.T(new P2(sx0 + sw * 0.55 + pad, b + 2), 2.0, f.Name.Replace(" vertikal", "V").Replace(" horizontal", "H"), Layers.Title);
        });
        RowUp(24, "PËRMBAJTJA", (t, b) => Fit(t, b, title, 2.8, 6), true);
        RowUp(12, "KONTROLLOI", (t, b) => d.T(new P2(sx0 + pad, b + 2), 2.2, info.Checker, Layers.Title));
        RowUp(18, "PROJEKTUESI", (t, b) =>
        {
            d.T(new P2(sx0 + pad, t - 6.5), 2.2, info.Engineer, Layers.Title);
            d.T(new P2(sx0 + pad, b + 2), 1.6, "(firma, vula)", Layers.Text);
        });
        // hapësira e mbetur: SHËNIMET TEKNIKE (kur ka) ose REVIZIONET
        if (notes is { Count: > 0 } && y - yb > 20)
        {
            double avail = y - yb - 8;
            foreach (var h in new[] { 1.8, 1.6, 1.4, 1.25 })
            {
                // dhëmbëzimi sipas numrit më të gjatë: "10." nuk ngjitet me tekstin
                double ind = Math.Max(3.2, TextMetrics.Width($"{notes.Count}.", h) + 0.8);
                var blocks = notes.Select(n => Wrap(n, sw - 2 * pad - ind, h)).ToList();
                double need = blocks.Sum(b => b.Count * h * 1.45 + 0.8);
                if (need > avail && h > 1.25) continue;
                d.T(new P2(sx0 + pad, y - pad), 1.8, "SHËNIME", Layers.Text, HA.Left, VA.Top, 0, true);
                double yy = y - 7;
                for (int i = 0; i < blocks.Count && yy > yb + 2; i++)
                {
                    d.T(new P2(sx0 + pad, yy), h, $"{i + 1}.", Layers.Text, HA.Left, VA.Top);
                    foreach (var ln in blocks[i])
                    {
                        if (yy - h < yb + 1) break;
                        d.T(new P2(sx0 + pad + ind, yy), h, ln, Layers.Text, HA.Left, VA.Top);
                        yy -= h * 1.45;
                    }
                    yy -= 0.8;
                }
                break;
            }
        }
        else if (y - yb > 15)
        {
            d.T(new P2(sx0 + pad, y - pad), 1.6, "REVIZIONET", Layers.Text, HA.Left, VA.Top);
            for (double yy = y - 8; yy > yb + 5; yy -= 5) d.L(new P2(sx0, yy), new P2(sx1, yy), Layers.Thin);
        }
    }

    /// <summary>A nxënë shënimet në shiritin e titullit të formatit (me shkronjë ≥ 1.25 mm)?</summary>
    public static bool NotesFit(SheetFormat f, IReadOnlyList<string> notes)
    {
        double free = f.H - SheetFormat.Top - SheetFormat.Bottom - (22 + 14 + 44 + 12 + 10) - (18 + 10 + 10 + 24 + 12 + 18) - 8;
        double need = notes.Sum(n => Wrap(n, SheetFormat.Strip - 4 - 3.2, 1.25).Count * 1.25 * 1.45 + 0.8);
        return need <= free;
    }

    /// <summary>Ndan tekstin në rreshta që zënë ≤ width (gjerësitë e Arial).</summary>
    public static List<string> Wrap(string s, double width, double h, bool bold = false)
    {
        var res = new List<string>();
        if (string.IsNullOrWhiteSpace(s)) return res;
        foreach (var para in s.Split('\n'))
        {
            var line = "";
            foreach (var w0 in para.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                // emrat e bashkuar me "+" (MP-A+MP-1+…) më të gjatë se rreshti priten te "+"
                var w = w0;
                while (w.Contains('+') && TextMetrics.Width(w, h, bold) > width)
                {
                    int cut = -1;
                    for (int i = w.IndexOf('+'); i >= 0 && i < w.Length - 1; i = w.IndexOf('+', i + 1)) if (cut < 0 || TextMetrics.Width(w[..(i + 1)], h, bold) <= width) cut = i; else break;
                    if (cut < 0) break;
                    if (line.Length > 0) res.Add(line);
                    res.Add(w[..(cut + 1)]); line = ""; w = w[(cut + 1)..];
                }
                if (w.Length == 0) continue;
                if (line.Length == 0) line = w;
                else if (TextMetrics.Width(line + " " + w, h, bold) <= width) line += " " + w;
                else { res.Add(line); line = w; }
            }
            if (line.Length > 0) res.Add(line);
        }
        return res;
    }
}
