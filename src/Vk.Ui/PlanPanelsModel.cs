using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Vk.Core.Sources;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Hapi 4 "Lidhjet analitike": modeli që shkon te MIDAS në 3D dhe në plan, çfarë zgjidhi programi vetë dhe çfarë pret vendimin e
/// përdoruesit, me zgjidhje me një klik. Modeli ndërtohet në sfond dhe rindërtohet pas çdo ndryshimi. Hapi 5 është te PlanPanelsMidas.
/// </summary>
public sealed partial class PlanWindow
{
    /// <summary>0 = vizatimi i zakonshëm, 4 = lidhjet analitike, 5 = MIDAS, 6 = rezultatet.</summary>
    int _stage;
    /// <summary>Pamja e modelit: "Fizik", "Analitik" ose "Të dyja".</summary>
    string _look = "Analitik";
    ModelPart _parts = ModelPart.Model; string _case = "", _issueAt = ""; bool _numbers;
    StructModel? _sm; (PlanSession? S, int V, Urim? R) _smFor; List<MidasCheck> _smChecks = new(); bool _smBusy, _smAgain; string _smError = "";
    /// <summary>Elementet e theksuara nga një rresht i panelit, pa u zgjedhur.</summary>
    readonly HashSet<string> _glow = new(); (P3 At, double Dist)? _lookAt;
    readonly Border _under = new() { Background = Brushes.White, BorderBrush = Ui.B(Color.FromRgb(230, 230, 230)), BorderThickness = new Thickness(0, 1, 0, 0), Visibility = Visibility.Collapsed };

    bool ModelNow => _sm is not null && ReferenceEquals(_smFor.S, _s) && _smFor.V == _s.Version && ReferenceEquals(_smFor.R, _s.Rules);
    static bool Draws(PlanTool t) => !PlanEditor.Edits(t) && t is not (PlanTool.Text or PlanTool.Dim);

    // ================================================================= hyrja, dalja

    /// <summary>Hap hapin 4, 5 ose 6; 0 = kthehet te vizatimi i zakonshëm.</summary>
    void Stage(int n)
    {
        if (n > 0 && Draws(_ed.Tool)) _ed.SetTool(PlanTool.Select);     // para hapit: një mjet vizatimi do ta mbyllte përsëri (ToolsRow)
        bool was = _stage > 0, other = _stage != n; if (_stage == 6 && n != 6) ResultsOff(); if (other) Say(""); _stage = n; _cv.AxesOn = n == 0; _galSeen = "";
        if (n == 0) { if (!was) return; _glow.Clear(); _ed.LinksOn = _ed.NodesOn = false; _cv.Net = null; _cv.Veil = 0.5; _v3.SetMarks(Array.Empty<Rebar3DView.Mark>()); LeftMode(false); LayersRow(); UnderRow(); return; }
        if (_check) CheckMode(false); if (_cv.NotesMode) NotesMode(false); if (other) _ed.Select(Array.Empty<string>()); if (!was) _look = "Analitik";
        ShowLook(); LayersRow(); if (n == 6) { _glow.Clear(); ResultsOn(); _v3.SetMarks(Array.Empty<Rebar3DView.Mark>()); } Segment(was && _seg != "Fleta" && !OnPo ? _seg : "3D"); RefreshRight(); UnderRow(); Prompt(); Struct(); if (n == 5) LookMidas();
    }

    /// <summary>Dalja nga hapat 4–6 te plani, para se të hapet një hap tjetër.</summary>
    void LeaveStage() { if (_check) CheckMode(false); Stage(0); if (_ed.LinksOn) ShowLinks(false); if (_seg != "Plani") Segment("Plani"); }

    /// <summary>Pamja tregon modelin analitik, jo trupat (hapat 4 dhe 5).</summary>
    bool Lines3 => _stage is 4 or 5 && _look != "Fizik";
    void ShowLook() { _ed.LinksOn = Lines3; _ed.NodesOn = Lines3 && _stage == 4; _cv.Veil = _look == "Analitik" ? 0.82 : 0.5; FillNet(); }

    // ================================================================= modeli në sfond

    /// <summary>Ndërton modelin analitik të ndërtesës me ndryshimet e tanishme; një herë njëkohësisht, dhe përsëri kur plani ndryshoi ndërkohë.</summary>
    async void Struct()
    {
        if (_stage is 0 or 6 || _closed) return; if (ModelNow) { Modelled(); return; } if (_smBusy) { _smAgain = true; return; }
        _smBusy = true; _jobs++; Busy(); RefreshRight();
        try
        {
            var key = (S: _s, V: _s.Version, R: _s.Rules); var live = _s.Live;
            var res = await System.Threading.Tasks.Task.Run(() => { var m = StructModel.Of(live, key.R); return (M: m, Checks: MidasSend.Before(m), Fit: NodeMoves.Best(live, key.R)); });
            if (_closed) return; _sm = res.M; _smChecks = res.Checks; _fit = res.Fit; _smFor = key; _smError = "";
        }
        catch (Exception ex) { VkLog.Write("PLANI-MODELI", ex); _sm = null; _smFor = (_s, _s.Version, _s.Rules); _smError = ex.GetBaseException().Message; Say("GABIM te modeli analitik: " + _smError); }
        finally { _smBusy = false; _jobs--; Busy(); }
        if (_closed || _stage is 0 or 6) return; bool again = _smAgain; _smAgain = false; if (again && !ModelNow) { Struct(); return; } Guard("MODELI", Modelled);
    }

    /// <summary>Modeli është gati: pamja, numrat dhe panelet.</summary>
    void Modelled() { if (_issueAt.Length > 0 && _sm is { } m && !m.Issues.Any(i => i.Key == _issueAt) && !m.Solved.Any(x => x.Title + x.Text == _issueAt)) { _issueAt = ""; _glow.Clear(); } FillGallery(); RefreshRight(); FillNet(); UnderRow(); if (_seg == "3D") Draw3D(); Prompt(); }

    /// <summary>Rrjeta e pllakave dhe numrat e MIDAS-it te plani i katit të hapur.</summary>
    void FillNet()
    {
        if (!Lines3 || _sm is not { } m || !m.Floors.Any(f => f.Level == _level.Id)) { _cv.Net = null; return; }
        double z = m.Floors.First(f => f.Level == _level.Id).Z; bool On(int n) => Math.Abs(m.At(n).Z - z) < 1; var seen = new HashSet<(int, int)>(); var no = new List<(P2, string, Color)>(); var g = new StreamGeometry(); var at = _ed.Lv.Els.Where(e => !e.Below).Select(e => e.Id).ToHashSet();
        using (var c = g.Open())
            foreach (var p in m.Plates.Where(p => p.Cat == Cat.Slab && p.N.All(On)))
                for (int i = 0; i < p.N.Length; i++) { int a = p.N[i], b = p.N[(i + 1) % p.N.Length]; if (!seen.Add((Math.Min(a, b), Math.Max(a, b)))) continue; var (q, w) = (m.At(a), m.At(b)); c.BeginFigure(new Point(q.X, q.Y), false, false); c.LineTo(new Point(w.X, w.Y), true, false); }
        g.Freeze();
        if (_numbers && _stage == 5) foreach (var b in m.Bars.Where(b => at.Contains(b.Elem) && (b.Cat == Cat.Beam ? On(b.A) && On(b.B) : On(b.B) || On(b.A)))) { var q = b.Cat == Cat.Beam ? (m.At(b.A) + m.At(b.B)) * 0.5 : m.At(On(b.B) ? b.B : b.A); no.Add((q.XY + (b.Cat == Cat.Beam ? new P2(0, 0) : new P2(220, 260)), b.Id.ToString(), b.Cat == Cat.Beam ? Analytic3D.BeamC : Analytic3D.ColC)); }
        _cv.Net = new PlanCanvas.ModelNet(g, no);
    }

    /// <summary>3D te hapat 4 dhe 5: modeli analitik, bashkë me trupat kur është zgjedhur "Të dyja".</summary>
    async void DrawModel()
    {
        int job = ++_job3; if (_sm is not { } m) { _v3.EmptyText = _smError.Length > 0 ? "Modeli analitik nuk u ndërtua: " + _smError : "duke ndërtuar modelin analitik…"; _v3.Parts = null; _v3.SetMarks(Array.Empty<Rebar3DView.Mark>()); _v3.Show(null, Rect3D.Empty, Rect3D.Empty); return; }
        _jobs++; Busy();
        try
        {
            int v = _s.Version; var live = _s.Live; var r = _s.Rules.For(live.Info); var have = _solidsFor == v ? _solids : null; bool both = _look == "Të dyja"; string one = _case; var parts = _stage == 5 ? _parts : _parts & ~ModelPart.Loads; var sel = _ed.Sel.Concat(_glow).ToHashSet(); var here = _ed.Lv.Els.Where(e => !e.Below).Select(e => e.Id).ToHashSet(); double top = CutAt(m) ?? double.MaxValue;
            var res = await System.Threading.Tasks.Task.Run(() => { var so = both ? have ?? Solids.Of(live, r) : have; var fr = Building3D.FrameOf(live.Elements); return (so, fr, m: Analytic3D.Build(m, fr, parts, sel, here, both ? so : null, one, top)); });
            if (_closed) return; if (res.so is not null) { _solids = res.so; _solidsFor = v; } if (job != _job3 || !Lines3) return;
            _v3.Parts = res.m?.Parts; _v3.Show(res.m?.Group, res.m?.Bounds ?? Rect3D.Empty, res.m?.Bounds ?? Rect3D.Empty); Marks(m, res.fr);
        }
        catch (Exception ex) { VkLog.Write("PLANI-3D", ex); Say("GABIM te 3D: " + ex.GetBaseException().Message); }
        finally { _jobs--; Busy(); }
    }

    /// <summary>Gjetjet që presin përdoruesin, si etiketa mbi 3D; klikimi e hap te paneli.</summary>
    void Marks(StructModel m, Building3D.Frame fr)
    {
        if (_lookAt is { } go) { _lookAt = null; _v3.LookAt(fr.P(go.At), go.Dist); }
        _v3.SetMarks(_stage != 4 ? Array.Empty<Rebar3DView.Mark>() : Waiting(m).Where(i => i.At is not null).OrderBy(i => i.Key != _issueAt).Take(8).Select(i => new Rebar3DView.Mark(fr.P(i.At!.Value), $"{NameOf(i.Elems.FirstOrDefault())} · {Short(i)}", i.Kind == IssueKind.Error ? Ui.Red : Ui.Orange, () => Guard("LIDHJA", () => ShowIssue(i)))).ToList());
    }

    static IEnumerable<StructIssue> Waiting(StructModel m) => m.Issues.Where(i => i.Kind == IssueKind.Error).Concat(m.Issues.Where(i => i.Kind == IssueKind.Ask));
    string NameOf(string? id) => id is not null && _s.Live.Elements.FirstOrDefault(e => e.Id == id) is { } e ? _s.Name(e) : id ?? "";
    static string Short(StructIssue i) => i.Code switch
    {
        IssueCode.BeamEnd => i.Text.IndexOf("mbaron ", StringComparison.Ordinal) is > 0 and var k ? i.Text[k..].Split(':')[0] : "nuk lidhet", IssueCode.ColumnAir => "mungon kolona poshtë", IssueCode.WallAir => "asgjë nën mur",
        IssueCode.Loose => "i shkëputur", IssueCode.Tilts => "rrëzohet", IssueCode.NoMesh => "pa rrjetë", IssueCode.BeamSide => "prek murin vetëm anash", IssueCode.ShortWall => "mur shumë i shkurtër", IssueCode.HiddenWall => "vetëm hapje", _ => "shikoje",
    };

    /// <summary>Kuota ku pritet modeli 3D: pak mbi gjetjen e hapur, që katet sipër të mos e mbulojnë.</summary>
    double? CutAt(StructModel m) => _stage == 4 && _issueAt.Length > 0 && Waiting(m).FirstOrDefault(i => i.Key == _issueAt) is { At: { } q } ? q.Z + 900 : null;

    /// <summary>Hap katin e gjetjes, e thekson dhe e sjell në mes të pamjes.</summary>
    void ShowIssue(StructIssue i)
    {
        if (_issueAt == i.Key) { _issueAt = ""; _glow.Clear(); if (_seg == "3D") Draw3D(); RefreshRight(); Prompt(); return; }     // klikimi i dytë: përsëri gjithë modeli
        _issueAt = i.Key; _glow.Clear(); foreach (var id in i.Elems) _glow.Add(id); if (i.At is { } q) _lookAt = (q, 11);
        if (PlanFixes.LevelOf(_s.Live, i) is { } l && !(_ed.Floor?.Has(l) ?? false) && l.Id != _level.Id) OpenLevel(l, false); else if (_seg == "3D") Draw3D();
        if (_seg == "Plani" && i.At is { } at) { _lookAt = null; _cv.FitModel(new Box(at.X, at.Y, at.X, at.Y)); } RefreshRight(); Prompt();
    }

    void Fix(PlanFix f) => Guard("ZGJIDHJA", () => { if (_ed.Apply(f.Ops)) { _issueAt = ""; _glow.Clear(); } else Say(_ed.Message); });

    // ================================================================= majtas

    static readonly (ModelPart Part, string Name, string Sub, Color Color)[] PartRows =
    {
        (ModelPart.Columns, "Kolonat", "vija në qendër", Analytic3D.ColC), (ModelPart.Beams, "Trarët", "vija e llogaritjes", Analytic3D.BeamC), (ModelPart.Rigid, "Lidhje të ngurta", "zhvendosjet", Analytic3D.RigidC),
        (ModelPart.Walls, "Muret", "pllaka me rrjetë", Analytic3D.WallC), (ModelPart.Slabs, "Soletat", "pllaka me rrjetë", Analytic3D.SlabC), (ModelPart.Nodes, "Nyjet", "ku lidhen elementet", Analytic3D.NodeC), (ModelPart.Supports, "Mbështetjet", "themeli, toka", Analytic3D.SupC),
    };

    TextBlock LeftHead(string t) => Ui.T(t, 12, true, Color.FromRgb(51, 51, 51), new Thickness(16, 13, 8, 6));
    /// <summary>Rresht i panelit të majtë: teksti majtas, vlera ose fusha djathtas.</summary>
    static DockPanel LeftRow(UIElement left, UIElement right, double top = 2)
    {
        var d = new DockPanel { Margin = new Thickness(16, top, 14, top) }; DockPanel.SetDock(right, Dock.Right); d.Children.Add(right); d.Children.Add(left); return d;
    }

    void StageLeft()
    {
        LeftMode(true); string seen = _stage == 6 ? $"rez|{_builtFor}|{_s.Version}|{_built?.Checks.GetHashCode()}|{string.Join(",", _ed.Sel)}|{_allBad}|{_allNear}" : $"hapi{_stage}|{_smFor.V}|{_sm?.GetHashCode()}|{_smBusy}|{_smError}|{_parts}|{_case}|{_s.Rules.GetHashCode()}|{_s.GetHashCode()}"; if (seen == _galSeen) return; _galSeen = seen; _gallery.Children.Clear();
        if (_stage == 6) { ResultsLeft(); return; } if (_stage == 5) { MidasLeft(); return; }
        _gallery.Children.Add(LeftHead("ÇFARË SHFAQET"));
        foreach (var (part, name, sub, col) in PartRows)
        {
            var c = new CheckBox { IsChecked = (_parts & part) != 0, Focusable = false, VerticalContentAlignment = VerticalAlignment.Center, Content = Line(new Border { Width = 18, Height = 4, CornerRadius = new CornerRadius(2), Background = Ui.B(col), Margin = new Thickness(2, 1, 8, 0) }, Ui.T(name, 12.5, false)) };
            AutomationProperties.SetAutomationId(c, "modeli" + part); AutomationProperties.SetName(c, name); c.Click += (_, _) => Guard("MODELI", () => { _parts ^= part; if (_seg == "3D") Draw3D(); }); _gallery.Children.Add(LeftRow(c, Ui.T(sub, 11, false, Ui.Sub)));
        }
        _gallery.Children.Add(LeftHead("RREGULLAT E LIDHJES")); var r = _s.Rules;
        void F(string text, UIElement box, string unit, string tip) { var l = Ui.T(text, 12.5, false); l.ToolTip = tip; _gallery.Children.Add(LeftRow(l, Line(box, Ui.T(unit, 12, false, Ui.Sub, new Thickness(5, 0, 0, 0))))); }
        F("Bashko nyjet deri në", Num0("lidhjaBashko", r.AnalyticMerge, v => Rule(x => x.AnalyticMerge = v), 0, 200), "cm", "Deri kaq larg aksi çohet te nyja e kolonës; mbi këtë vihet lidhje e ngurtë"); F("Pyet mua deri në", Num0("lidhjaPyet", r.AnalyticAsk, v => Rule(x => x.AnalyticAsk = v), 0, 1500), "cm", "Skaji i traut deri kaq larg nga një mbështetje kërkon vendimin tënd");
        F("Rrjeta e pllakave", Num0("lidhjaRrjeta", r.MeshStep, v => Rule(x => x.MeshStep = v), 250, 1500), "cm", "Hapi i rrjetës së soletave dhe mureve"); F("Ngurtësia e plasaritur", Dbl("lidhjaPlasaritja", r.CrackedE, v => Rule(x => x.CrackedE = v), 0.2, 1), "E", "EC8 4.3.1(7): gjysma e ngurtësisë së paplasaritur");
        _gallery.Children.Add(LeftHead("MODELI ANALITIK")); if (_sm is not { } m) { _gallery.Children.Add(new Border { Child = Hint(_smError.Length > 0 ? _smError : "duke u ndërtuar…"), Margin = new Thickness(16, 0, 12, 8) }); return; }
        void N(string text, string v) => _gallery.Children.Add(LeftRow(Ui.T(text, 12.5, false), Ui.T(v, 12.5, true)));
        N("Kolona", Kn0(m.Count(Cat.Column))); N("Trarë", Kn0(m.Count(Cat.Beam))); N("Mure", Kn0(m.Count(Cat.Wall))); N("Soleta", Kn0(m.Count(Cat.Slab))); N("Lidhje të ngurta", Kn0(m.Rigids.Sum(x => x.Slaves.Count)));
        N("Mbështetje poshtë", string.Join(" + ", new[] { m.Springs.Count > m.Piles ? "themeli mbi tokë" : "", m.Piles > 0 ? $"{m.Piles} pilota" : "", m.Fixed.Count > 0 || m.Springs.Count == 0 ? $"{m.Fixed.Count} nyje" : "" }.Where(x => x.Length > 0))); _gallery.Children.Add(new Border { Height = 8 });
    }

    // ================================================================= djathtas, hapi 4

    static Border Counter(string n, string text, Color c)
    {
        var a = Ui.T(n, 21, true, c); var b = Ui.T(text, 11.5, false, Ui.Sub); a.HorizontalAlignment = b.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border { Child = Col(a, b), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(4, 6, 4, 8), Margin = new Thickness(3, 0, 3, 0) };
    }

    static Grid Marked(string sign, Color c, params UIElement[] body)
    {
        var g = new Grid { Margin = new Thickness(0, 4, 0, 5) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) }); g.ColumnDefinitions.Add(new ColumnDefinition()); var s = Ui.T(sign, 14, true, c); s.VerticalAlignment = VerticalAlignment.Top; g.Children.Add(s); var b = Col(body); Grid.SetColumn(b, 1); g.Children.Add(b); return g;
    }

    void LinksStage()
    {
        bool stale = !ModelNow; Head("Lidhjet", _smBusy || stale && _smError.Length == 0 ? _sm is null ? "duke ndërtuar modelin…" : "duke rillogaritur…" : "kontrolluar vetë");
        if (_sm is not { } m) { var w = Card("Modeli analitik"); w.Children.Add(Wrap(_smError.Length > 0 ? "Modeli nuk u ndërtua: " + _smError : "Programi po lidh kolonat, trarët, muret dhe soletat në nyje dhe po i ndan pllakat në rrjetë. Te një objekt i madh zgjat disa sekonda.")); LinksFloor(); return; }
        var todo = Waiting(m).ToList(); int err = todo.Count(i => i.Kind == IssueKind.Error); var cn = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(9, 0, 9, 10) };
        cn.Children.Add(Counter(Kn0(m.Solved.Sum(x => x.Count)), "të zgjidhura", Ui.Green)); cn.Children.Add(Counter((todo.Count - err).ToString(), "për ty", todo.Count > err ? Ui.Orange : Ui.Sub)); cn.Children.Add(Counter(err.ToString(), err == 1 ? "gabim" : "gabime", err > 0 ? Ui.Red : Ui.Sub)); _right.Children.Add(cn);

        var c = Card("Për ty", todo.Count == 0 ? "asgjë" : ""); if (todo.Count == 0) c.Children.Add(Marked("✓", Ui.Green, Wrap("Çdo element lidhet: modeli është gati për MIDAS.")));
        foreach (var i in todo.Take(25))
        {
            var t = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Cursor = Cursors.Hand, ToolTip = i.Key == _issueAt ? "Kliko: përsëri gjithë modeli" : "Kliko: shfaqet në pamje" }; t.Inlines.Add(new System.Windows.Documents.Run(string.Join(", ", i.Elems.Take(3).Select(NameOf)) + (i.Elems.Count > 3 ? " …" : "")) { FontWeight = FontWeights.Bold }); if (PlanFixes.LevelOf(_s.Live, i) is { } lv) t.Inlines.Add(new System.Windows.Documents.Run("  " + lv.Name) { Foreground = Ui.B(Ui.Sub), FontSize = 11 });
            t.MouseLeftButtonDown += (_, e) => { e.Handled = true; Guard("LIDHJA", () => ShowIssue(i)); }; AutomationProperties.SetName(t, NameOf(i.Elems.FirstOrDefault())); var fixes = new WrapPanel { Margin = new Thickness(0, 3, 0, 0), IsEnabled = !stale };
            foreach (var f in PlanFixes.For(_s, i)) { var b = Ui.Flat(f.Text, primary: f.Main); b.Padding = new Thickness(10, 3, 10, 4); b.Margin = new Thickness(0, 0, 6, 4); b.ToolTip = f.Tip; b.Focusable = false; b.Click += (_, _) => Fix(f); fixes.Children.Add(b); }
            var row = Marked(i.Kind == IssueKind.Error ? "✕" : "?", i.Kind == IssueKind.Error ? Ui.Red : Ui.Orange, t, Wrap(i.Text, Ui.Sub, 11.5), fixes); c.Children.Add(i.Key == _issueAt ? new Border { Child = row, Background = Ui.B(Ui.RedSoft), CornerRadius = new CornerRadius(4), Margin = new Thickness(-6, 0, -6, 0), Padding = new Thickness(6, 0, 6, 0) } : row);
        }
        if (todo.Count > 25) c.Children.Add(Ui.T($"… edhe {todo.Count - 25}", 11, false, Ui.Sub));

        NodesFloor();
        var ok = Card("Zgjidhur vetë", $"{m.Solved.Count} lloje"); foreach (var x in m.Solved)
        {
            bool on = _glow.Count > 0 && _issueAt == x.Title + x.Text; var t = Ui.T($"{x.Title} · {x.Count}", 12.5, true, on ? Ui.Red : Ui.Ink); t.Cursor = Cursors.Hand; t.ToolTip = "Kliko: theksohen në 3D";
            t.MouseLeftButtonDown += (_, e) => { e.Handled = true; Guard("LIDHJA", () => { _glow.Clear(); _issueAt = ""; if (!on) { foreach (var id in x.Elems) _glow.Add(id); _issueAt = x.Title + x.Text; } if (_seg == "3D") Draw3D(); RefreshRight(); }); }; ok.Children.Add(Marked("✓", Ui.Green, t, Wrap(x.Text, Ui.Sub, 11.5)));
        }
        foreach (var i in m.Issues.Where(i => i.Accepted)) ok.Children.Add(Marked("✓", Ui.Green, Ui.T(NameOf(i.Elems.FirstOrDefault()), 12.5, true), Wrap(i.Text + " (e pranove kështu)", Ui.Sub, 11.5), Undoing("Rihape", PlanFixes.Reopen(_s, i))));

        if (_s.Live.Midas is { Skip.Count: > 0 } pick)
        {
            var o = Card("Lënë jashtë", $"{pick.Skip.Count}"); o.Children.Add(Hint("Mbeten te plani dhe te fletët, por nuk shkojnë te MIDAS.")); foreach (var id in pick.Skip.Take(25)) o.Children.Add(Marked("–", Ui.Sub, Ui.T(NameOf(id), 12.5, true), Undoing("Ktheje", PlanFixes.Back(_s, id))));
        }
        LinksFloor(); _right.Children.Add(new Border { Child = Hint("Kur lëviz një kolonë në plan, lidhjet e saj ndryshojnë menjëherë."), Margin = new Thickness(16, 0, 16, 10) });
    }

    TextBlock Undoing(string text, PlanOp op)
    {
        var t = Ui.T(text, 11.5, false, Blue); t.Cursor = Cursors.Hand; t.HorizontalAlignment = HorizontalAlignment.Left; t.TextDecorations = TextDecorations.Underline; t.MouseLeftButtonDown += (_, e) => { e.Handled = true; Guard("ZGJIDHJA", () => { if (!_ed.Apply(new[] { op })) Say(_ed.Message); }); }; return t;
    }

    /// <summary>Hapi 6: dritaret ku elementet armohen dhe dalin fletët.</summary>
    void RebarCard()
    {
        var c = Card("Armimi dhe fletët", "nga të njëjtat elemente"); var w = new WrapPanel(); int n = 0;
        foreach (var k in Components.Kinds) if (k != Components.Plan && Shell.Has(k)) { w.Children.Add(Id(Chip(Components.Title(k), false, () => Guard("HAP", () => Shell.Open(k))), "armimi_" + k)); n++; }
        c.Children.Add(n > 0 ? w : Hint("Projekti nuk ka ende elemente për t'u armuar.")); if (n > 0) c.Children.Add(Hint("Klik dyfish mbi një element në plan e hap drejt te dritarja e tij."));
    }

    // ================================================================= poshtë pamjes

    static readonly (string Icon, string Title, string Text, Func<StructModel, int> Count)[] Details =
    {
        ("d-skaji", "Trau jashtë aksit të kolonës", "Lidhje e ngurtë nga aksi i traut te nyja: përdredhja llogaritet", m => m.Rigids.Sum(x => x.Slaves.Count)),
        ("d-muri", "Trau te muri", "Nyje e përbashkët me rrjetën e murit", m => Sum(m, "Trarët te muret")),
        ("d-mbjellur", "Kolona mbi tra (e mbjellur)", "Trau ndahet vetë në nyjen e saj", m => Sum(m, "Kolonat mbi tra")),
        ("d-shkalla", "Shkalla dhe rampa", "Shkojnë si ngarkesë te mbështetjet e tyre", m => m.AsLoad.Count),
    };
    static int Sum(StructModel m, string title) => m.Solved.Where(x => x.Title == title).Sum(x => x.Count);

    void UnderRow()
    {
        bool on = _stage > 0 && _seg != "Fleta" && !OnPo && !_cv.NotesMode && (_stage == 6 || ActualHeight >= 820); _under.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (!on) return; if (_stage == 6) { LegendRow(); return; } if (_stage == 5) { SendRow(); return; }
        var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
        foreach (var (icon, title, text, count) in Details)
        {
            int n = _sm is { } m ? count(m) : 0; var pic = SvgIcons.Of(icon, 150, 84); pic.Opacity = _sm is null || n > 0 ? 1 : 0.4; var t = Ui.T(title, 12.5, true); t.TextTrimming = TextTrimming.CharacterEllipsis; var s = Wrap(text, Ui.Sub, 11);
            g.Children.Add(new Border { Child = Col(t, new Border { Child = pic, Margin = new Thickness(0, 5, 0, 3), HorizontalAlignment = HorizontalAlignment.Left }, Ui.T(_sm is null ? "" : n == 0 ? "asnjë këtu" : $"{n} te ky model", 11.5, true, n > 0 ? Ui.Green : Ui.Grey), s), Padding = new Thickness(13, 8, 8, 8), BorderBrush = Ui.B(Color.FromRgb(236, 236, 236)), BorderThickness = new Thickness(0, 0, 1, 0), ClipToBounds = true });
        }
        _under.Child = g;
    }

    // ================================================================= shiriti sipër dhe poshtë

    /// <summary>"Fizik | Analitik | Të dyja"; te hapi 5 edhe çfarë tregohet mbi model.</summary>
    void StageBar()
    {
        if (_stage == 6) { ResultsBar(); return; }
        void M(string text, string id, bool on, string tip, Action go) { var b = Seg(text, on, () => Guard("PAMJA", () => { go(); ModeBar(); if (_seg == "3D") Draw3D(); _cv.InvalidateVisual(); })); b.ToolTip = tip; b.Focusable = false; AutomationProperties.SetAutomationId(b, id); if (_draw.Children.Count > 3) b.Margin = new Thickness(b.Margin.Left, b.Margin.Top, 3, b.Margin.Bottom); _draw.Children.Add(b); }
        foreach (var (k, id, tip) in new[] { ("Fizik", "pamjaFizik", "Elementet siç i vizatove"), ("Analitik", "pamjaAnalitik", "Vijat, pllakat dhe nyjet si shkojnë te MIDAS"), ("Të dyja", "pamjaDyja", "Modeli analitik brenda trupave") }) M(k, id, _look == k, tip, () => { _look = k; ShowLook(); });
        if (_stage != 5) return; _draw.Children.Add(new Border { Width = 1, Background = Ui.B(Ui.Line), Margin = new Thickness(6, 3, 6, 3) });
        if (_seg == "3D") { M("Ngarkesat", "pamjaNgarkesat", (_parts & ModelPart.Loads) != 0, "Shigjetat e rastit të zgjedhur majtas", () => _parts ^= ModelPart.Loads); M("Mbështetjet", "pamjaMbeshtetjet", (_parts & ModelPart.Supports) != 0, "Themeli dhe toka", () => _parts ^= ModelPart.Supports); }
        else M("Numrat", "pamjaNumrat", _numbers, "Numrat e shufrave siç dalin te MIDAS", () => { _numbers = !_numbers; FillNet(); });
    }

    /// <summary>Butonat poshtë te hapat 4, 5 dhe 6.</summary>
    void StageFoot()
    {
        Button B(string text, string id, bool primary, bool on, string tip, Action go) { var b = Ui.Flat(text, primary: primary); b.Padding = new Thickness(16, 7, 16, 8); b.Margin = new Thickness(8, 0, 0, 0); b.FontWeight = FontWeights.SemiBold; b.IsEnabled = on; b.ToolTip = tip; b.Focusable = false; AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Guard("HAPI", go); _act.Children.Add(b); return b; }
        _source.Visibility = Visibility.Collapsed; _sum.Visibility = _act.Visibility = Visibility.Visible; _out.Visibility = _design.Visibility = Visibility.Collapsed; if (_fileButtons is not null) _fileButtons.Visibility = Visibility.Visible;
        if (_stage == 6) { ResultsFoot(B); return; } if (_stage == 5) { MidasFoot(B); return; }
        var fixes = ModelNow ? PlanFixes.Proposed(_s, _sm!.Issues) : new(); int n = fixes.Count, bad = _sm?.Issues.Count(i => i.Kind == IssueKind.Error) ?? 0, ask = _sm?.Issues.Count(i => i.Kind == IssueKind.Ask) ?? 0; _sum.Text = _sm is null ? "" : bad + ask == 0 ? "Asnjë element i shkëputur" : $"{(bad > 0 ? $"{bad} {(bad == 1 ? "gabim" : "gabime")}" : "")}{(bad > 0 && ask > 0 ? " · " : "")}{(ask > 0 ? $"{ask} për ty" : "")}"; _sum.Foreground = Ui.B(bad > 0 ? Ui.Red : ask > 0 ? Ui.Orange : Ui.Green);
        if (n > 0) B(n == 1 ? "Prano propozimin" : $"Prano propozimet ({n})", "pranoPropozimet", false, true, "Zbaton zgjidhjet e kuqe të panelit; Ctrl+Z i kthen të gjitha", () => { if (!_ed.Apply(PlanFixes.Proposed(_s, _sm!.Issues))) Say(_ed.Message); });
        B("Vazhdo: MIDAS  →", "vazhdoMidas", true, true, "Ngarkesat, sizmika dhe dërgimi", () => Stage(5));
    }
}
