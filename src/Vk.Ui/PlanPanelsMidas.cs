using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Hapi 5 "MIDAS": rastet e ngarkesës, sizmika dhe kombinimet majtas, kontrollet para dërgimit djathtas, ecuria poshtë pamjes. Dërgohet
/// vetëm te një dokument bosh i hapur te MIDAS dhe vetëm pasi përdoruesi e pranon; modeli i tij i hapur nuk preket kurrë.
/// </summary>
public sealed partial class PlanWindow
{
    MidasSend.Open? _open; bool _noKey, _looking, _sending, _analyse = true; System.Threading.CancellationTokenSource? _stop; string _savePath = "";
    /// <summary>Ecuria: për çdo hap sa u pranua; <see cref="_sendAt"/> = hapi i tanishëm, bosh = nuk po dërgohet.</summary>
    readonly Dictionary<string, (int Done, int Total)> _sent = new(); string _sendAt = "", _sendText = ""; bool? _sendOk; IReadOnlyList<string> _sendNotes = Array.Empty<string>(); MidasMap? _map;
    static readonly string[] SendSteps = new[] { MidasSend.Check }.Concat(MidasExport.Steps).Append(MidasSend.Save).Append(MidasSend.Analyse).ToArray();

    /// <summary>Modeli i hapur te MIDAS është ai që u dërgua i fundit nga ky projekt.</summary>
    bool Ours => Sent && Unsent() == 0;
    /// <summary>Te MIDAS është hapur dërgimi i fundit, por projekti ka ndryshuar që atëherë.</summary>
    bool Behind => Sent && Unsent() > 0;
    bool Sent => !_sending && _map is { } mp && _open is { State: MidasSource.LinkState.Ok } o && o.Nodes == mp.Nodes && o.Elements == mp.Elements;

    // ================================================================= gjendja e MIDAS-it

    /// <summary>Shikon nëse MIDAS-i është i lidhur dhe dokumenti i tij është bosh; nuk ndryshon asgjë atje.</summary>
    async void LookMidas()
    {
        if (_looking || _sending) return; _looking = true; MapNow(); if (_savePath.Length == 0) _savePath = NewPath(); RefreshRight();
        try
        {
            var res = await System.Threading.Tasks.Task.Run(async () => MidasLink.Find(out _) is { } key ? await MidasSend.LookAsync(key, VkSettings.Load().MidasUrl) : null);
            _noKey = res is null; _open = res;
        }
        catch (Exception ex) { VkLog.Write("PLANI-MIDAS", ex); _noKey = false; _open = new(MidasSource.LinkState.Other, 0, 0, ex.GetBaseException().Message); }
        finally { _looking = false; }
        if (!_closed && _stage == 5) RefreshRight();
    }

    /// <summary>Një emër i ri çdo herë (data dhe ora): MIDAS nuk mbishkruan asnjë skedar.</summary>
    string NewPath()
    {
        string name = Session.DocFile is { } f ? Path.GetFileNameWithoutExtension(f) : _s.Live.Info.Name; if (string.IsNullOrWhiteSpace(name) || name.StartsWith('[')) name = "Objekti"; var sb = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD)) if (char.IsAsciiLetterOrDigit(c) || c is '-' or '_') sb.Append(c); else if (c == ' ') sb.Append('_');
        string dir = Session.DocFile is { } d ? Path.GetDirectoryName(d)! : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VAEKU", "MIDAS"); return Path.Combine(dir, $"{(sb.Length > 0 ? sb : "Objekti")}_{DateTime.Now:yyyyMMdd_HHmm}.mgbx");
    }

    // ================================================================= majtas

    static string CaseName(StructModel.Case c) => c.Name switch
    {
        "G1" => "Pesha vetjake", "G2" => "Shtresat dhe parapetet", "G3" => "Muret ndarëse dhe vijat", "QW" => "Uji", "S" => "Bora", "WX" => "Era në drejtimin X", "WY" => "Era në drejtimin Y", "TX" => "Përdredhja 5 % për EX", "TY" => "Përdredhja 5 % për EY", "UW" => "Nënpresioni i ujit nën radier", "EP" => "Shtytja e dheut mbi bazamentin", "EPE" => "Shtytja sizmike e dheut",
        _ when c.Type == "L" => $"E përkohshme, kategoria {c.Name[1..]}", _ => c.Desc,
    };

    static string CaseSum(StructModel m, StructModel.Case c)
    {
        if (c.Type == "E") return "në plan"; if (c.Type == "W") { var f = m.NodeLoads.Where(x => x.Key.Case == c.Name).Aggregate(new P2(0, 0), (a, x) => a + new P2(x.Value.X, x.Value.Y)); return Kn0(f.Len); } return Kn0(c.Name == "G1" ? m.ModelWeight : m.Total(c.Name));
    }

    void MidasLeft()
    {
        var r = _s.Rules; _gallery.Children.Add(LeftHead("NGARKESAT · kN gjithsej")); var m = _sm; if (m is null) _gallery.Children.Add(new Border { Child = Hint(_smError.Length > 0 ? _smError : "duke u ndërtuar…"), Margin = new Thickness(16, 0, 12, 8) });
        void Case(string key, string head, string sub, string sum)
        {
            bool on = _case == key && (_parts & ModelPart.Loads) != 0; var name = Ui.T(head, 12.5, true, on ? Ui.Red : Ui.Ink); name.Width = 34; var row = LeftRow(Line(name, Ui.T(sub, 12, false, on ? Ui.Red : Ui.Sub)), Ui.T(sum, 12.5, true), 3); row.Margin = new Thickness(13, 3, 14, 3);
            var b = new Border { Child = row, Background = Ui.B(on ? Ui.RedSoft : Colors.White), BorderBrush = Ui.B(on ? Ui.Red : Colors.White), BorderThickness = new Thickness(3, 0, 0, 0), Cursor = Cursors.Hand, ToolTip = key == "G1" ? "Kliko: shigjetat te 3D. Betoni i kolonave, trarëve, mureve dhe pllakave peshohet vetë nga MIDAS; shigjetat janë travetat dhe shkallët" : "Kliko: shigjetat te 3D" }; AutomationProperties.SetName(b, $"{head} {sub}");
            b.MouseLeftButtonDown += (_, e) => { e.Handled = true; Guard("NGARKESA", () => { if (on) _parts &= ~ModelPart.Loads; else { _case = key; _parts |= ModelPart.Loads; } FillGallery(); ModeBar(); if (_seg != "3D") Segment("3D"); else Draw3D(); }); }; _gallery.Children.Add(b);
        }
        if (m is not null) { foreach (var c in m.Cases) Case(c.Name, c.Name, CaseName(c), CaseSum(m, c)); Case("", "Σ", "Të gjitha vertikalet", Kn0(m.ModelWeight + m.Cases.Where(c => c.Name != "G1" && c.Type is "D" or "L" && c.Name != "G1").Sum(c => m.Total(c.Name)))); }

        void F(string text, UIElement box, string unit, string tip = "") { var l = Ui.T(text, 12.5, false); if (tip.Length > 0) l.ToolTip = tip; _gallery.Children.Add(LeftRow(l, unit.Length > 0 ? Line(box, Ui.T(unit, 12, false, Ui.Sub, new Thickness(5, 0, 0, 0))) : box)); }
        ComboBox Box(string id, string now, string[] all, Action<string> set) { var cb = Ui.Combo(72); cb.Height = 24; cb.Margin = new Thickness(0); cb.ItemsSource = all; cb.SelectedItem = now; AutomationProperties.SetAutomationId(cb, id); cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is string s && s != now) Guard("RREGULLI", () => set(s)); }; return cb; }
        _gallery.Children.Add(LeftHead("SIZMIKA · EC8")); F("Nxitimi agR / g", Dbl("sizmikaAg", r.SeismicAg, v => Rule(x => x.SeismicAg = v), 0, 0.6), "", "Nga harta e rrezikut sizmik e vendit"); F("Rëndësia γI", Dbl("sizmikaRendesia", r.ImportanceI, v => Rule(x => x.ImportanceI = v), 0.8, 1.4), "", "EC8 tab. 4.3: 1.0 banim, 1.2 shkolla e salla, 1.4 spitale");
        F("Toka", Box("sizmikaToka", r.GroundType, new[] { "A", "B", "C", "D", "E" }, s => Rule(x => x.GroundType = s)), "", "EC8 tab. 3.1; S = " + Num.F(r.SoilS)); F("Sjellja q", Dbl("sizmikaQ", r.SpectrumQ, v => Rule(x => x.SpectrumQ = v), 1, 6), r.Class.ToString(), "EC8 5.2.2.2: varet nga sistemi dhe duktiliteti");
        var (tb, tc, td) = r.Corners; F("Periudhat TB", Dbl("sizmikaTB", tb, v => Rule(x => x.SpectrumTB = v), 0, 1), "s", "Nga studimi i sheshit; 0 = nga toka (EC8 tab. 3.2)"); F("TC", Dbl("sizmikaTC", tc, v => Rule(x => x.SpectrumTC = v), 0, 4), "s", "0 = nga toka"); F("TD", Dbl("sizmikaTD", td, v => Rule(x => x.SpectrumTD = v), 0, 10), "s", "0 = nga toka");
        if (m is { Spectrum.Count: > 1 }) _gallery.Children.Add(new Spectrum(m.Spectrum) { Height = 92, Margin = new Thickness(16, 6, 14, 2) });
        _gallery.Children.Add(LeftHead("BORA DHE ERA")); F("Bora mbi çati", Dbl("bora", r.SnowS, v => Rule(x => x.SnowS = v), 0, 10), "kN/m²", "μ·sk; 0 = pa borë"); F("Era vb", Dbl("eraVb", r.WindVb, v => Rule(x => x.WindVb = v), 0, 50), "m/s", "0 = pa erë"); F("Terreni", Box("eraTerreni", r.WindTerrain, new[] { "0", "I", "II", "III", "IV" }, s => Rule(x => x.WindTerrain = s)), "", "EN 1991-1-4 tab. 4.1");
        _gallery.Children.Add(LeftHead("DHEU DHE UJI")); F("Uji nën tokë", Dbl("ujiThellesia", r.WaterDepth, v => Rule(x => x.WaterDepth = v), -1, 20), "m", "Nga toka deri te uji; −1 = pa ujë. Jep ngritjen nën radier (UW)"); F("Shtytja K0", Dbl("dheuK0", r.SoilK0, v => Rule(x => x.SoilK0 = v), 0, 1), "", "Dheu në qetësi mbi muret e bazamentit (EP): 1 − sin φ′"); F("Pesha γ", Dbl("dheuGama", r.SoilGamma, v => Rule(x => x.SoilGamma = v), 14, 24), "kN/m³"); F("Mbingarkesa", Dbl("dheuQ", r.Surcharge, v => Rule(x => x.Surcharge = v), 0, 60), "kN/m²", "Mbi tokën pranë murit");
        if (m is { Uplift: > 0 }) _gallery.Children.Add(new Border { Child = Hint($"Ngritja {Kn0(m.Uplift)} kN kundër 0.9·G = {Kn0(0.9 * m.HeldDown)} kN (EC7 UPL)"), Margin = new Thickness(16, 1, 12, 2) });
        _gallery.Children.Add(new Border { Child = Hint("Vlerat e vendit kontrolloji me aneksin kombëtar."), Margin = new Thickness(16, 3, 12, 0) });
        if (m is null) return; _gallery.Children.Add(LeftHead("KOMBINIMET"));
        void K(string kind, string name, string text) { int n = m.Combos.Count(c => c.Kind == kind); if (n > 0) _gallery.Children.Add(new Border { Child = Col(LeftRowIn(Ui.T(name, 12.5, true), Ui.T($"{n}", 12, false, Ui.Sub)), Hint(text)), Margin = new Thickness(16, 2, 14, 3) }); }
        K("SGJK", "SGJK", "1.35 G + 1.50 Q, me borën, erën, dheun dhe ujin"); K("SGJP", "SGJP", "G + Q · G + ψ2 Q"); K("SIZ", "Sizmike", "G + ψ2 Q ± Ex ± 0.3 Ey, me përdredhjen"); K("MBESHTJELLESE", "Mbështjellëset", "MB-SGJK dhe MB-SIZ: për projektimin"); _gallery.Children.Add(new Border { Height = 8 });
    }
    static DockPanel LeftRowIn(UIElement a, UIElement b) { var d = LeftRow(a, b, 0); d.Margin = new Thickness(0); return d; }

    /// <summary>Spektri i projektimit Sd(T): boshti i kohës deri 4 s, vlera më e madhe e shkruar.</summary>
    sealed class Spectrum(IReadOnlyList<(double T, double Sd)> s) : FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight - 16, top = 14, max = s.Max(x => x.Sd), end = s[^1].T; if (w < 20 || max <= 0) return; Point P((double T, double Sd) q) => new(q.T / end * w, h - q.Sd / max * (h - top));
            var ink = Ui.B(Ui.Sub); var axis = new Pen(Ui.B(Color.FromRgb(200, 200, 200)), 1); dc.DrawLine(axis, new Point(0, h), new Point(w, h)); FormattedText T(string t, Brush b, bool bold = false) => new(t, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), 10.5, b, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            for (int i = 0; i <= 4; i++) { double x = i / end * w; dc.DrawLine(axis, new Point(x, h), new Point(x, h + 3)); var t = T(i == 4 ? "4 s" : i.ToString(), ink); dc.DrawText(t, new Point(Math.Clamp(x - t.Width / 2, 0, w - t.Width), h + 3)); }
            var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(P(s[0]), false, false); c.PolyLineTo(s.Skip(1).Select(P).ToList(), true, true); } g.Freeze(); dc.DrawGeometry(null, new Pen(Ui.B(Blue), 1.8), g);
            var m = T($"Sd max {Num.F(max, "0.000")} g", Ui.B(Blue), true); var at = P(s.First(x => x.Sd == max)); dc.DrawText(m, new Point(Math.Min(at.X + 4, w - m.Width), 0));
        }
    }

    // ================================================================= djathtas

    void MidasStage()
    {
        var (dot, state) = _looking ? (Ui.Orange, "duke u lidhur…") : _noKey ? (Ui.Red, "mungon çelësi") : _open switch { null => (Ui.Grey, ""), { Ready: true } => (Ui.Green, "i lidhur · dokument bosh"), { State: MidasSource.LinkState.Ok } when Ours => (Ui.Green, "i lidhur · modeli yt është hapur"), { State: MidasSource.LinkState.Ok } when Behind => (Ui.Orange, "i lidhur · modeli para ndryshimeve"), { State: MidasSource.LinkState.Ok } => (Ui.Orange, "i lidhur · ka një model të hapur"), _ => (Ui.Red, "nuk është i lidhur") };
        Head("MIDAS", state); Button Small(string text, string id, Action go) { var b = Ui.Flat(text); b.Padding = new Thickness(10, 3, 10, 4); b.Margin = new Thickness(0, 4, 6, 0); b.IsEnabled = !_looking && !_sending; b.Focusable = false; AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Guard("MIDAS", go); return b; }

        if (_sending || _sendOk is not null) SendCard();
        var l = Card("Lidhja"); l.Children.Add(Line(Ui.Dot(dot), Ui.T(state.Length > 0 ? Cap(state) : "Ende pa kontrolluar", 12.5, true, null, new Thickness(7, 0, 0, 0))));
        if (_noKey) l.Children.Add(Hint("Ngjit çelësin MAPI-Key te dritarja \"Lidhjet\". Te MIDAS-i gjendet te Apps → API Settings.")); else if (Ours) l.Children.Add(Hint("Për ta dërguar përsëri pas ndryshimeve, hap te MIDAS një dokument bosh (File → New Project).")); else if (Behind) l.Children.Add(Id(Wrap($"{UnsentText()} pas dërgimit: te MIDAS është ende modeli i vjetër. Hap atje një dokument bosh (File → New Project) dhe dërgoje përsëri.", null, 12), "midasPrapa")); else if (_open is { Ready: false } o) l.Children.Add(Wrap(o.Text, null, 12)); else if (_open is null && !_looking) l.Children.Add(Hint("Hape MIDAS Gen NX, lidhe (Apps → Connect) dhe hap një dokument bosh (File → New Project)."));
        var bs = new WrapPanel(); bs.Children.Add(Small("Kontrollo përsëri", "midasKontrollo", LookMidas)); if (Host.OpenLinks is { } links && _open is not { State: MidasSource.LinkState.Ok }) bs.Children.Add(Small("Lidhjet…", "midasLidhjet", links)); l.Children.Add(bs);

        if (_sm is not { } m) { Card("Modeli").Children.Add(Wrap(_smError.Length > 0 ? "Modeli nuk u ndërtua: " + _smError : "Programi po ndërton modelin…")); return; }
        var ck = Card("Para dërgimit", _smBusy || !ModelNow ? "duke rillogaritur…" : ""); foreach (var c in _smChecks) ck.Children.Add(Marked(c.Ok ? "✓" : c.Stops ? "✕" : "!", c.Ok ? Ui.Green : c.Stops ? Ui.Red : Ui.Orange, Wrap(c.Text, c.Ok ? null : c.Stops ? Ui.Red : null, 12)));
        if (_smChecks.Any(c => !c.Ok)) { var b = Small("Hapi 4: zgjidh lidhjet", "midasHapi4", () => Stage(4)); b.IsEnabled = !_sending; ck.Children.Add(b); }

        var w = Card("Çfarë dërgohet"); void N(string a, string b) => w.Children.Add(LeftRowIn(Ui.T(a, 12.5, false, Ui.Sub, new Thickness(0, 2, 0, 2)), Ui.T(b, 12.5, true)));
        N("Nyje", Kn0(m.Nodes.Count)); N("Elemente shufër (kolona, trarë)", Kn0(m.Bars.Count)); N("Elemente pllakë (mure, soleta)", Kn0(m.Plates.Count)); N("Seksione · trashësi · materiale", $"{m.Sections.Count} · {m.Thicknesses.Count} · {m.Materials.Count}"); N("Raste ngarkese · kombinime", $"{m.Cases.Count} · {m.Combos.Count}");
        if (_s.Live.Midas is { Skip.Count: > 0 } pick) N("Lënë jashtë", $"{pick.Skip.Count}");

        var h = Card("Si dërgohet"); var path = Txt("midasSkedari", _savePath, 0, s => { if (!Path.IsPathFullyQualified(s) || s.IndexOfAny(Path.GetInvalidPathChars()) >= 0) { Say("Shkruaj rrugën e plotë, p.sh. D:\\Projekte\\objekti.mgbx"); return false; } _savePath = s.EndsWith(".mgbx", StringComparison.OrdinalIgnoreCase) ? s : s + ".mgbx"; return true; }, "Skedari i ri i MIDAS-it"); path.IsEnabled = !_sending; path.FontWeight = FontWeights.Normal; path.FontSize = 11.5; path.ToolTip = _savePath; path.Loaded += (_, _) => path.ScrollToHorizontalOffset(99999); h.Children.Add(Ui.T("Ruhet si", 12, false, Ui.Sub, new Thickness(0, 0, 0, 3))); h.Children.Add(path);
        var an = Check("Nis analizën vetë pas dërgimit", "midasAnaliza", _analyse, v => { _analyse = v; Foot(); }); an.IsEnabled = !_sending; h.Children.Add(an);
        h.Children.Add(Hint("Shkruhet vetëm te një dokument bosh: modeli që ke hapur te MIDAS nuk preket. Numrat e elementeve ruhen te projekti, që forcat të gjejnë të njëjtin element."));
        if (_map is { } mp) h.Children.Add(Hint($"Hera e fundit: {mp.When:dd.MM.yyyy HH:mm}, {Kn0(mp.Elements)} elemente{(mp.Analysed ? ", me analizë" : "")}."));
        _right.Children.Add(new Border { Child = Hint("Modeli te MIDAS mbetet i yti: mund ta hapësh e ta kontrollosh aty."), Margin = new Thickness(16, 0, 16, 10) });
    }

    void SendCard()
    {
        var c = Card("Dërgimi", _sending ? $"{Percent()} %" : ""); var (sign, col) = _sending ? ("…", Ui.Orange) : _sendOk == true ? ("✓", Ui.Green) : ("✕", Ui.Red); c.Children.Add(Marked(sign, col, Wrap(_sendText, _sendOk == false ? Ui.Red : null, 12.5))); foreach (var n in _sendNotes) c.Children.Add(Marked("!", Ui.Orange, Wrap(n, null, 12)));
    }

    int Percent() { double all = 0, done = 0; foreach (var s in _sent.Values) { all += s.Total; done += s.Done; } int total = _tables.Sum(t => t.Count) + 1; return (int)Math.Clamp(100 * done / Math.Max(1, Math.Max(all, total)), 0, 100); }
    List<MidasTable> _tables = new();

    // ================================================================= poshtë

    /// <summary>Hapat e dërgimit si rrathë: ✓ i mbaruar, i kuq ai që po punohet.</summary>
    void SendRow()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(8, 4, 8, 6) }; int at = Array.IndexOf(SendSteps, _sendAt);
        for (int i = 0; i < SendSteps.Length; i++)
        {
            string s = SendSteps[i]; bool has = _sent.TryGetValue(s, out var p), done = has && p.Done >= p.Total, on = i == at && !done; var c = done ? Ui.Green : on ? _sendOk == false ? Ui.Red : Ui.Red : Color.FromRgb(187, 187, 187);
            var no = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), BorderBrush = Ui.B(c), BorderThickness = new Thickness(1.6), Background = Ui.B(done ? Ui.GreenSoft : on ? Ui.Red : Colors.White), HorizontalAlignment = HorizontalAlignment.Center }; var t = Ui.T(done ? "✓" : on && _sendOk == false ? "✕" : $"{i + 1}", 12, true, on ? Colors.White : c); t.HorizontalAlignment = HorizontalAlignment.Center; no.Child = t;
            var line = new Grid(); line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); line.ColumnDefinitions.Add(new ColumnDefinition());
            Border Bar(bool show, bool green) => new() { Height = 2, Background = Ui.B(!show ? Colors.Transparent : green ? Ui.Green : Color.FromRgb(214, 214, 214)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0) }; bool before = i > 0 && _sent.TryGetValue(SendSteps[i - 1], out var q) && q.Done >= q.Total;
            var a = Bar(i > 0, before); var b = Bar(i < SendSteps.Length - 1, done); Grid.SetColumn(no, 1); Grid.SetColumn(b, 2); line.Children.Add(a); line.Children.Add(no); line.Children.Add(b);
            var name = new TextBlock { Text = s == MidasSend.Analyse && !_analyse ? s + " (e fikur)" : s, FontSize = 11.5, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(done || on ? Ui.Ink : Ui.Sub), FontWeight = on ? FontWeights.Bold : FontWeights.Normal, Margin = new Thickness(3, 5, 3, 0) };
            var sub = Ui.T(has && p.Total > 1 ? done ? Kn0(p.Total) : $"{Kn0(p.Done)} / {Kn0(p.Total)}" : "", 10.5, false, Ui.Sub); sub.HorizontalAlignment = HorizontalAlignment.Center; var cell = Col(line, name, sub); cell.Margin = new Thickness(0, 8, 0, 2); g.Children.Add(cell);
        }
        var box = Col(Ui.T("Dërgimi", 13, true, null, new Thickness(16, 9, 0, 0)), g); AutomationProperties.SetAutomationId(box, "dergimi"); _under.Child = box;
    }

    /// <summary>Pse nuk mund të dërgohet tani; bosh = gati.</summary>
    string WhyNot() => _sm is null ? _smError.Length > 0 ? "modeli nuk u ndërtua" : "modeli po ndërtohet" : _smBusy || !ModelNow ? "modeli po rillogaritet" : _smChecks.FirstOrDefault(c => !c.Ok && c.Stops) is { } stop ? stop.Text : _looking ? "po kontrollohet MIDAS-i" : _noKey ? "mungon çelësi i MIDAS-it" : _open is not { } o ? "MIDAS-i nuk është kontrolluar" : o.Ready ? "" : o.State == MidasSource.LinkState.Ok ? "te MIDAS është hapur një model: hap një dokument bosh" : "MIDAS-i nuk është i lidhur";

    void MidasFoot(Func<string, string, bool, bool, string, Action, Button> button)
    {
        string why = WhyNot(); _sum.Foreground = Ui.B(_sending ? Ui.Orange : Behind ? Ui.Orange : why.Length > 0 && !Ours ? Ui.Red : Ui.Green); _sum.Text = Ours ? "Modeli është te MIDAS" : Behind ? $"{UnsentText()} pas dërgimit: hap te MIDAS një dokument bosh" : _sending ? $"Po dërgohet · {Percent()} %" : why.Length > 0 ? Cap(why.Length > 74 ? why[..72] + " …" : why) : "Gati për MIDAS";
        if (_sending) { button("Ndale", "midasNdale", false, _stop is { IsCancellationRequested: false }, "Dërgimi ndalet; modeli te MIDAS mbetet i përgjysmuar", () => { _stop?.Cancel(); Foot(); }); return; }
        button("←  Lidhjet", "midasMbrapa", false, true, "Hapi 4", () => Stage(4)); var go = button(_analyse ? "Dërgo dhe analizo  →" : "Dërgo te MIDAS  →", "midasDergo", true, why.Length == 0, why.Length > 0 ? Cap(why) : "Pyet para se të niset", SendMidas); ToolTipService.SetShowOnDisabled(go, true);
        if (Ours) { go.Visibility = Visibility.Collapsed; button("Merr forcat  →", "midasForcat", true, true, "Hapi 6: forcat e kolonave dhe trarëve nga modeli i hapur te MIDAS", () => { Stage(6); PullForces(); }); }
        else if (Behind && (Forces is null || NewerSent)) button("Merr forcat e modelit të vjetër", "midasForcatVjeter", false, true, "Forcat e modelit që është te MIDAS; elementet e ndryshuara mbeten me shenjë deri te dërgimi tjetër", () => { Stage(6); PullForces(); });
    }

    // ================================================================= dërgimi

    void SendMidas() => SaveFirst(SendNow);

    async System.Threading.Tasks.Task SendNow()
    {
        if (_sending) return; for (int i = 0; i < 1200 && !ModelNow && _smError.Length == 0; i++) { if (!_smBusy) Struct(); await System.Threading.Tasks.Task.Delay(100); } if (WhyNot() is { Length: > 0 } why) { Say("Nuk u nis: " + why); return; }
        var m = _sm!; var live = _s.Live; var r = _s.Rules.For(live.Info); string file = File.Exists(_savePath) ? _savePath = NewPath() : _savePath;
        if (MessageBox.Show(this, $"Te dokumenti bosh i hapur te MIDAS shkruhen {Kn0(m.Nodes.Count)} nyje dhe {Kn0(m.Bars.Count + m.Plates.Count)} elemente, dhe modeli ruhet si:\n\n{file}\n\n{(_analyse ? "Pastaj niset analiza. " : "")}Ta nis dërgimin?", "VAEKU – MIDAS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) { Say("Asgjë nuk u dërgua."); return; }
        _sending = true; _sendOk = null; _sent.Clear(); _sendNotes = Array.Empty<string>(); _sendAt = MidasSend.Check; _sendText = "Po përgatiten tabelat…"; _stop = new(); void Show() { if (_closed || _stage != 5) return; UnderRow(); RefreshRight(); } Show();
        try
        {
            var progress = new Progress<MidasProgress>(p => { if (!_sending) return; _sendAt = p.Step; _sent[p.Step] = (p.Done, p.Total); _sendText = p.Step + (p.Total > 1 ? $": {Kn0(p.Done)} nga {Kn0(p.Total)}" : p.Step == MidasSend.Analyse && p.Done == 0 ? ": MIDAS po llogarit; te një objekt i madh zgjat disa minuta" : "") + (p.Note.Length > 0 ? $" ({p.Note})" : ""); Show(); }); var ct = _stop.Token; bool run = _analyse;
            var key = MidasLink.Find(out _) ?? throw new InvalidOperationException("Mungon çelësi i MIDAS-it."); var url = VkSettings.Load().MidasUrl; Directory.CreateDirectory(Path.GetDirectoryName(file)!); _tables = await System.Threading.Tasks.Task.Run(() => MidasExport.Tables(m, r));
            var res = await System.Threading.Tasks.Task.Run(() => MidasSend.RunAsync(key, url, _tables, file, run, progress, null, ct)); _sending = false;
            var map = MidasMap.Of(m, live, DateTime.Now, _s.Rules); map.File = res.File; map.Analysed = res.Analysed; string failed = ""; if (Session.Folder is { } dir) try { map.Save(dir); if (Host.SaveDoc is { } doc) failed = await System.Threading.Tasks.Task.Run(doc) ?? ""; } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { failed = ex.Message; }
            _map = map; _sendOk = true; _sendNotes = failed.Length > 0 ? res.Notes.Append("Numrat e elementeve nuk u ruajtën te projekti: " + failed).ToList() : res.Notes; _sendText = $"Te MIDAS janë {Kn0(res.Nodes)} nyje dhe {Kn0(res.Elements)} elemente{(res.File.Length > 0 ? $", te {Path.GetFileName(res.File)}" : "")}. {(res.Analysed ? "Analiza u krye." : run ? "Analiza nuk u nis." : "Analizën nise te MIDAS (F5).")}";
            foreach (var s in SendSteps) if (_sent.TryGetValue(s, out var p) && s != MidasSend.Analyse && s != MidasSend.Save) _sent[s] = (p.Total, p.Total); _open = null; Say(_sendText);
        }
        catch (Exception ex)
        {
            _sending = false; _sendOk = false; bool halt = ex is OperationCanceledException && _stop?.IsCancellationRequested == true; if (!halt) VkLog.Write("PLANI-MIDAS", ex); bool wrote = _sent.TryGetValue(MidasExport.Props, out var p) && p.Done > 0;
            _sendText = (halt ? "Dërgimi u ndal." : ex.GetBaseException().Message) + (wrote && ex is not MidasSend.RejectedException ? " Modeli te MIDAS mbeti i përgjysmuar: mbylle pa e ruajtur, hap një dokument të ri dhe dërgoje përsëri." : ""); _open = null; Say("Nuk u dërgua: " + _sendText);
        }
        finally { _sending = false; _stop?.Dispose(); _stop = null; _savePath = NewPath(); }
        Show(); LookMidas();
    }
}
