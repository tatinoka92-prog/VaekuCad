using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Edit;
using Vk.Core.Rules;
using Grid = System.Windows.Controls.Grid;

namespace Vk.Ui;

/// <summary>
/// Shiriti i mjeteve si te mockup-et "Moduli Modeli": hapat e punës, ikonat e elementeve në grupe, ikonat e vogla të vijave dhe të
/// ndryshimit; majtas galeria e modeleve të mjetit që është ndezur, sipër planit mënyrat e vizatimit. Çdo buton bën diçka: ç'nuk është
/// ndërtuar ende (pishina …) nuk ka ikonë.
/// </summary>
public sealed partial class PlanWindow
{
    readonly StackPanel _ribbon = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 3, 6, 0), VerticalAlignment = VerticalAlignment.Top };
    readonly StackPanel _steps = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _projectText = Ui.T("", 12, false, Ui.Sub, new Thickness(12, 0, 18, 0));
    readonly Border _modeFrame = new() { BorderBrush = Ui.B(Edge), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel _draw = new() { Orientation = Orientation.Horizontal }; readonly Border _drawFrame = new() { BorderBrush = Ui.B(Edge), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    readonly StackPanel _gallery = new() { Margin = new Thickness(0, 0, 0, 8) };
    /// <summary>Butonat e shiritit me gjendjen e tyre: ndërtohen një herë, pastaj ndryshon vetëm ngjyra.</summary>
    readonly List<(Button B, TextBlock? T, Func<bool> On)> _rib = new();
    /// <summary>"Vija → mur" u nis nga ikona Kafaz: katër mure që mbyllin pusin.</summary>
    bool _core;
    static readonly Color Edge = Color.FromRgb(207, 207, 207), Faint = Color.FromRgb(138, 138, 138);

    // ================================================================= shiriti

    readonly Border _stepsBand = new() { Background = Ui.B(Ui.Paper), BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(0, 0, 0, 1), Height = 42 };
    UIElement StepsBand()
    {
        var d = new DockPanel { Margin = new Thickness(12, 0, 0, 0) }; DockPanel.SetDock(_projectText, Dock.Right); d.Children.Add(_projectText); d.Children.Add(_steps); _stepsBand.Child = d;
        // ekranet e ulëta: vendin e merr plani
        SizeChanged += (_, _) => { _stepsBand.Visibility = ActualHeight < 760 ? Visibility.Collapsed : Visibility.Visible; if (_stage > 0 && _under.IsVisible != ActualHeight >= 820) UnderRow(); };
        return _stepsBand;
    }

    /// <summary>Shiriti në gjithë gjerësinë; kur dritarja është më e ngushtë, zvogëlohet në vend që të pritet.</summary>
    UIElement RibbonBand()
    {
        var k = new ScaleTransform(1, 1); _ribbon.LayoutTransform = k; var host = new Border { Child = _ribbon, Background = Ui.B(Color.FromRgb(252, 252, 251)), BorderBrush = Ui.B(Color.FromRgb(217, 217, 217)), BorderThickness = new Thickness(0, 0, 0, 1), ClipToBounds = true };
        void Fit()
        {
            _ribbon.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double w = _ribbon.DesiredSize.Width / k.ScaleX, room = host.ActualWidth; if (w < 1 || room < 1) return;
            double q = Math.Clamp(Math.Floor(room / w * 50) / 50, 0.6, 1); if (Math.Abs(q - k.ScaleX) > 0.001) k.ScaleX = k.ScaleY = q;
        }
        host.SizeChanged += (_, _) => Fit(); _ribFit = Fit; return host;
    }

    /// <summary>Kur galeria është hapur, katet mbeten poshtë saj; shtresat dhe ndryshimet kthehen me Esc.</summary>
    void LeftMode(bool gallery)
    {
        _galleryBox.Visibility = gallery ? Visibility.Visible : Visibility.Collapsed; foreach (var e in _leftRest) e.Visibility = gallery ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Mjeti i ndezur, si emër ikone; te "Vija" që bëhet element, ikona e atij elementi.</summary>
    string Rib() => _cv.NotesMode ? "shenim" : _ed.Tool switch
    {
        PlanTool.Column => "kolone", PlanTool.Beam => "tra", PlanTool.Wall => _ed.Basement ? "bazament" : "mur", PlanTool.Slab => _ed.NewSlab == SlabKind.Raft ? "radier" : Joisty(_ed.NewSlab) ? "traveta" : "solete", PlanTool.Hole => "hapje", PlanTool.Opening => "dere", PlanTool.Found => FoundRib(),
        PlanTool.Axis => "aks", PlanTool.Load => "ngarkese", PlanTool.Stair => "shkalle", PlanTool.Ramp => "rampe", PlanTool.Pool => "pishine", PlanTool.Text => "shkrim", PlanTool.Dim => "kuote", PlanTool.Dig => "germim", PlanTool.Back => "sfond", PlanTool.Measure or PlanTool.Area => "mat",
        PlanTool.Line => _ed.Into switch { LineTo.Column => "kolone", LineTo.Beam => "tra", LineTo.Wall => _core ? "kafaz" : "mur", LineTo.Basement => "bazament", LineTo.Slab => Joisty(_ed.NewSlab) ? "traveta" : "solete", LineTo.Hole => "hapje", _ => "vija" },
        _ => _ed.OneDig is not null && !OnBase ? "gropa" : "",
    };

    void BuildRibbon()
    {
        _ribbon.Children.Clear(); _rib.Clear();
        Panel Group(string caption, bool small = false, bool last = false)
        {
            Panel p = small ? new WrapPanel { Orientation = Orientation.Vertical, Height = 68, VerticalAlignment = VerticalAlignment.Center } : new StackPanel { Orientation = Orientation.Horizontal, Height = 72 };
            var g = new DockPanel(); var t = Ui.T(caption, 10.5, false, Faint, new Thickness(0, 1, 0, 3)); t.HorizontalAlignment = HorizontalAlignment.Center; DockPanel.SetDock(t, Dock.Bottom); g.Children.Add(t);
            g.Children.Add(new Border { Child = p, Height = 72 });
            _ribbon.Children.Add(new Border { Child = g, BorderBrush = Ui.B(Color.FromRgb(226, 226, 226)), BorderThickness = new Thickness(0, 0, last ? 0 : 1, 0), Padding = new Thickness(6, 0, 6, 0) }); return p;
        }
        Button Add(Panel to, FrameworkElement icon, string? text, string name, string tip, Func<bool> on, Action go, string? id)
        {
            TextBlock? t = null; UIElement body = icon;
            if (text is not null)
            {
                t = new TextBlock { Text = text, FontSize = 11, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
                var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(icon); s.Children.Add(t); body = s;
            }
            var b = new Button { Content = body, Cursor = Cursors.Hand, ToolTip = tip, Focusable = false, Padding = new Thickness(0), BorderThickness = new Thickness(1) };
            if (text is not null) { b.MinWidth = 55; b.Height = 69; b.Margin = new Thickness(0, 1, 1, 0); } else { b.Width = 32; b.Height = 30; b.Margin = new Thickness(2); }
            // emri i plotë për lexuesit e ekranit dhe provat: "+ Tra" vizaton, "Tra" mund të jetë edhe një tekst tjetër
            AutomationProperties.SetName(b, name); if (id is not null) AutomationProperties.SetAutomationId(b, id);
            b.Click += (_, _) => Guard("MJETI", go); to.Children.Add(b); _rib.Add((b, t, on)); return b;
        }
        void Big(Panel to, string icon, string text, string name, string tip, Func<bool> on, Action go, string? id = null) => Add(to, SvgIcons.Of("r-" + icon, 48, 40), text, name, tip, on, go, id);
        void Small(Panel to, string icon, string name, string tip, Func<bool> on, Action go, string? id = null) => Add(to, SvgIcons.Of(icon, 23, 23), null, name, $"{name}\n{tip}", on, go, id);
        bool Is(string k) => Rib() == k; bool ToolIs(PlanTool t) => !_cv.NotesMode && _ed.Tool == t; Func<bool> never = () => false;

        if (OnPo) { PoRibbon(Group, Big, Small); return; }
        var grid = Group("Rrjeta");
        Big(grid, "aks", "Aks", "+ Aks", "Hapësirat e akseve, aks i ri me dy pika, rrjetë e kthyer ose me hark; katet dhe materialet", () => Is("aks"), () => Tool(PlanTool.Axis), "aks");
        Big(grid, "sfond", "Sfondi", "Plani i arkitektit", "DWG ose DXF nën planin tënd: vendoset me një pikë, mausi ngjitet te vijat e tij; nuk del te fletët", () => Is("sfond"), () => { Tool(PlanTool.Back); if (_ed.OneUnder is null) OpenUnder(); }, "sfondi");
        Big(grid, "kat", "Katet", "Katet…", "Numri i kateve, lartësitë dhe emrat; kat i ri, nëntokë, fshirja", never, () => { if (LevelsWindow.Ask(this, _ed)) _cv.Focus(); }, "katet");
        Big(grid, "kulla", "Kullat", "Kullat…", "Disa objekte mbi të njëjtën nëntokë: tip ose variant, vendi, emri dhe katet e secilit", never, () => { TowersWindow.Ask(this, _ed); _cv.Focus(); }, "kullat");

        var el = Group("Elementet");
        Big(el, "kolone", "Kolonë", "+ Kolonë", "Forma dhe përmasat majtas dhe te paneli; ngjitet te kryqëzimi i akseve", () => Is("kolone"), () => Tool(PlanTool.Column));
        Big(el, "tra", "Tra", "+ Tra", "Dy pika, nga kolona e parë te e fundit: ndahet vetë te çdo kolonë dhe mur", () => Is("tra"), () => Tool(PlanTool.Beam));
        Big(el, "mur", "Mur", "+ Mur", "Dy pika; vazhdon nga skaji", () => Is("mur"), () => { _ed.Basement = false; Tool(PlanTool.Wall); });
        Big(el, "kafaz", "Kafaz", "+ Kafaz", "Kafazi i ashensorit: dy cepat e pusit, ose polilinjë; muret bashkohen dhe armohen si kafaz", () => Is("kafaz"), () => { _ed.RectAngle = 0; Into(LineTo.Wall, LineForm.Rect, core: true); });
        Big(el, "solete", "Soletë", "+ Soletë", "Me një klikim brenda fushës mes trarëve, ose kulmet me radhë; edhe drejtkëndësh, rreth ose ballkon", () => Is("solete"), () => { if (Joisty(_ed.NewSlab) || _ed.NewSlab == SlabKind.Raft) NewKind(SlabKind.Solid); SlabTool(); });
        Big(el, "traveta", "Traveta", "+ Traveta", "Soletë me traveta: e kryqëzuar ose në një drejtim, me polisterol ose tullë", () => Is("traveta"), () => { if (!Joisty(_ed.NewSlab)) NewKind(SlabKind.JoistCross); SlabTool(); });
        Big(el, "shkalle", "Shkallë", "+ Shkallë", "Një krah, në vijë, U, L, me kënd ose tre krahë; hapja në soletë krijohet vetë", () => Is("shkalle"), () => Tool(PlanTool.Stair));
        Big(el, "rampe", "Rampë", "+ Rampë", "Kliko ku nis, ku kthen dhe ku mbaron: pjerrësia, kalimet, muret anash dhe hapja në soletë dalin vetë", () => Is("rampe"), Ramp, "rampe");
        Big(el, "pishine", "Pishinë", "+ Pishinë", "Vizato faqen e ujit: fundi, muret dhe hapja në soletë dalin vetë; drejtkëndëshe, rrethore ose me polilinjë", () => Is("pishine"), Pool, "pishine");

        var fd = Group("Themelet dhe gropa");
        Big(fd, "radier", "Radier", "+ Radier", "Pllaka e themelit: kontura del nga muret e bazamentit ose nga kolonat, ose me polilinjë", () => Is("radier"), () => Found(FoundMode.Raft), "radier");
        Big(fd, "themel", "Themel", "+ Themel", "Kliko kolonat: madhësia del nga forca dhe nga toka; shiritat nën mure dhe trarët lidhës", () => Is("themel"), () => Found(FoundRib() == "themel" ? _ed.FoundMode : FoundMode.Pads), "themel");
        Big(fd, "pilote", "Pilotë", "+ Pilotë", "Kliko kolonën: koka me aq pilota sa do forca e saj; shirit nën mur ose rrjetë nën radier", () => Is("pilote"), () => Found(FoundRib() == "pilote" ? _ed.FoundMode : FoundMode.Caps), "pilote");
        Big(fd, "bazament", "Bazament", "+ Mur bazamenti", "Muri kundër dheut: vetëm katet nën tokë, dheu jashtë", () => Is("bazament"), () => { _ed.Basement = true; Tool(PlanTool.Wall); });
        Big(fd, "germim", "Gërmim", "Gërmim", "Gropa dhe mbrojtja e saj: pilota të kafshuara, berlinez, diafragmë, palankola, shpat…; del vetë rreth radierit", () => Is("germim"), () => Tool(PlanTool.Dig));

        var op = Group("Hapjet");
        Big(op, "hapje", "Hapje", "Çarje", "Hapje në soletë: dy cepa ose 80 Tab 60; edhe rreth ose polilinjë", () => Is("hapje"), () => Tool(PlanTool.Hole));
        Big(op, "dere", "Derë", "+ Hapje", "Derë ose dritare në mur: kliko murin; përmasat dhe lartësia nga dyshemeja te dritarja", () => Is("dere"), () => Tool(PlanTool.Opening));

        var ng = Group("Ngarkesat");
        Big(ng, "ngarkese", "Ngarkesë", "+ Ngarkesë", "Përdorimi i çdo fushe (G2 dhe Q), muret ndarëse, vija dhe pika; shumat e katit në kN", () => Is("ngarkese"), () => Tool(PlanTool.Load), "ngarkesat");

        var vz = Group("Vizato", true);
        bool Vij(LineForm f, bool arc = false) => ToolIs(PlanTool.Line) && _ed.Into == LineTo.None && _ed.LineForm == f && (f != LineForm.Poly || _ed.ArcNext == arc);
        Small(vz, "v-vije", "Vija", "Pikë pas pike; ndihmëse mbi plan, ose bëhet kolonë, tra, mur, soletë", () => Vij(LineForm.Line), () => Into(LineTo.None, LineForm.Line));
        Small(vz, "v-poli", "Polilinjë", "Me vija dhe harqe (Tab)", () => Vij(LineForm.Poly), () => Into(LineTo.None, LineForm.Poly));
        Small(vz, "v-hark", "Hark", "Dy skajet, pastaj një pikë e harkut ose rrezja në cm", () => Vij(LineForm.Poly, true), () => Into(LineTo.None, LineForm.Poly, true));
        Small(vz, "v-spline", "Spline", "Lakore e lëmuar nëpër pika", () => Vij(LineForm.Spline), () => Into(LineTo.None, LineForm.Spline));
        Small(vz, "v-katror", "Drejtkëndësh", "Dy cepa, ose përmasat: 60 Tab 40", () => Vij(LineForm.Rect), () => Into(LineTo.None, LineForm.Rect));
        Small(vz, "v-rreth", "Rreth", "Qendra dhe rrezja", () => Vij(LineForm.Circle), () => Into(LineTo.None, LineForm.Circle));

        var ed = Group("Ndrysho", true);
        void NoteOr(Action note, Action el) { if (_cv.NotesMode) note(); else el(); _cv.Focus(); }
        Small(ed, "n-leviz", "Lëviz", "M: pika bazë, pastaj distanca në cm", () => ToolIs(PlanTool.Move), () => Tool(PlanTool.Move));
        Small(ed, "n-kopjo", "Kopjo", "C ose Ctrl+C", () => ToolIs(PlanTool.Copy), () => Tool(PlanTool.Copy));
        Small(ed, "n-rrotullo", "Rrotullo", "R: këndi në gradë", () => ToolIs(PlanTool.Rotate), () => Tool(PlanTool.Rotate));
        Small(ed, "n-pasqyro", "Pasqyro", "P: boshti me dy pika ose një aks i projektit; origjinali mbetet ose hiqet", () => ToolIs(PlanTool.Mirror), () => Tool(PlanTool.Mirror));
        Small(ed, "n-varg", "Varg", "V: kopje me hap të njëjtë, në rresht, rrjetë ose në rreth", () => ToolIs(PlanTool.Array), () => Tool(PlanTool.Array));
        Small(ed, "n-shtrij", "Shtrij", "S: skaji i traut ose murit, kulmi ose brinja e soletës", () => ToolIs(PlanTool.Stretch), () => Tool(PlanTool.Stretch));
        Small(ed, "n-ndaj", "Ndaj traun", "Trau që kalon mbi kolona ndahet te secila: çdo hapësirë lëviz më vete", never, () => { if (_ed.Crossing() is { Count: > 0 }) SplitNow(); else Say("Zgjidh një tra që kalon mbi një kolonë ose mur."); });
        Small(ed, "n-katet", "Te katet", "Kopjo të zgjedhurat në kate të tjera; kolona dhe muri marrin lartësinë e katit", never, () => { var s = _ed.Selected.ToList(); if (s.Count == 0) Say("Zgjidh më parë ç'do kopjosh."); else CopyFloors(s); });
        Small(ed, "n-zbraps", "Zbraps", "Ctrl+Z", never, () => { Undo(); _cv.Focus(); });
        Small(ed, "n-perserit", "Përsërit", "Ctrl+Y", never, () => { Redo(); _cv.Focus(); });
        Small(ed, "n-fshi", "Fshi", "Del", never, () => NoteOr(() => NoteKey(Key.Delete, false), _ed.Delete));
        Small(ed, "n-grupo", "Grupo muret", "Ctrl+G: muret e lidhura që ke zgjedhur armohen dhe dalin në fletë bashkë, me koloncinat dhe hapjet; Ctrl+Shift+G i ndan", () => _ed.PickedWalls()?.Group is not null, () => { if (_ed.PickedWalls()?.Group is not null) UngroupWalls(); else GroupWalls(); _cv.Focus(); }, "grupo");

        var mt = Group("Mat", true);
        Small(mt, "m-mat", "Mat", "Largësia pikë pas pike (Enter e mbaron)", () => ToolIs(PlanTool.Measure), () => Tool(PlanTool.Measure));
        Small(mt, "m-siperfaqe", "Sipërfaqe", "Sipërfaqja dhe perimetri: kulmet me radhë (Enter e mbyll)", () => ToolIs(PlanTool.Area), () => Tool(PlanTool.Area));

        var pk = Group("Zgjidh", true);
        Small(pk, "z-filtri", "Filtri", "Ctrl+A: zgjedh gjithë katin; te paneli mbaj vetëm elementin dhe përmasat që do", never, () => { if (_cv.NotesMode) NotesMode(false); if (_seg != "Plani") Segment("Plani"); _ed.SetTool(PlanTool.Select); SelectAll(); }, "filtri");
        Small(pk, "z-zgjidh", "Zgjidh", "Kliko ose tërhiq një dritare (Esc)", () => ToolIs(PlanTool.Select), () => Tool(PlanTool.Select));

        var tx = Group("Shkruaj", true);
        Small(tx, "v-shkrim", "Shkrim", "Shkrim i lirë kudo në plan; del edhe te fleta, DWG dhe PDF", () => ToolIs(PlanTool.Text) && _ed.TextKind == TextKind.Free, () => Write(TextKind.Free), "shkrim");
        Small(tx, "v-shenim", "Shënim", "Shënim me shigjetë te një element: mbetet i lidhur me të", () => ToolIs(PlanTool.Text) && _ed.TextKind == TextKind.Arrow, () => Write(TextKind.Arrow), "shenimShigjete");
        Small(tx, "v-kuote", "Kuotë", "Kliko elementin dhe vendin: kuota del paralele me të, ose tërthor me Tab; del edhe te fleta, DWG dhe PDF", () => ToolIs(PlanTool.Dim), StartDims, "kuote");

        var nt = Group("Fleta", false, true);
        Big(nt, "shenim", "Shënimet", "Shënimet", "Etiketat dhe kuotat e fletës: zvarriti, rrotullo, ndrysho madhësinë, fiki. Klik përsëri kthehet te elementet", () => _cv.NotesMode, () => NotesMode(!_cv.NotesMode));
    }

    /// <summary>Gjendja e shiritit, hapat dhe mënyrat e vizatimit.</summary>
    void ToolsRow()
    {
        if (_rib.Count == 0) { BuildRibbon(); _ribFit?.Invoke(); } if (_stage > 0 && Draws(_ed.Tool)) Stage(0);     // një mjet vizatimi kthen te hapi 1–3
        foreach (var (b, t, isOn) in _rib)
        {
            bool on = isOn(), big = t is not null;
            b.Background = on ? Ui.B(Ui.RedSoft) : big ? Brushes.Transparent : Brushes.White; b.BorderBrush = Ui.B(on ? Ui.Red : big ? Colors.Transparent : Color.FromRgb(220, 220, 220));
            if (t is not null) { t.Foreground = Ui.B(on ? Ui.Red : Color.FromRgb(51, 51, 51)); t.FontWeight = on ? FontWeights.Bold : FontWeights.Normal; }
        }
        if (_ed.Tool != PlanTool.Axis && _ed.GridPreview is not null) { _ed.GridPreview = null; _newGrid = null; _gridKind = ""; }
        StepsRow(); ModeBar(); FillGallery(); StripRow(); if (_viewFor != ViewFor()) Redraw(_cv.Whole);
    }

    /// <summary>Ikonat që zgjedhin vijën si mjet: ç'bëhet, si vizatohet, dhe a nis me hark.</summary>
    void Into(LineTo to, LineForm form, bool arc = false, bool core = false) { _core = core; _ed.Into = to; _ed.LineForm = form; _ed.ArcNext = arc; Tool(PlanTool.Line); }

    /// <summary>Lloji i soletës së re, me trashësinë e zakonshme kur kalon te travetat dhe anasjelltas.</summary>
    // mënyrën që zgjedh vetë përdoruesi programi nuk e ndryshon më
    bool _slabForm;
    /// <summary>Soleta nis me "Fusha" (një klikim) kur kati ka fusha të mbyllura pa soletë, përndryshe me polilinjë.</summary>
    void SlabTool()
    {
        if (!_slabForm) _ed.SlabForm = _ed.Bays.Any(b => b.Slab.Length == 0) ? SlabForm.Bay : SlabForm.Poly;
        Tool(PlanTool.Slab);
    }

    void NewKind(SlabKind k)
    {
        if (Joisty(k) != Joisty(_ed.NewSlab)) _ed.SlabH = Joisty(k) ? Math.Max(_ed.SlabH, _s.Rules.JoistDepth) : 200;
        _ed.NewSlab = k; _ed.NewJoist = Joisty(k) ? _ed.NewJoist ?? new JoistSpec() : null;
    }

    // ================================================================= hapat e punës

    void StepsRow()
    {
        _steps.Children.Clear(); int now = _stage > 0 ? _stage : _ed.Tool == PlanTool.Load ? 3 : _ed.Tool == PlanTool.Axis ? 1 : 2; string? next = new[] { Components.Columns, Components.Beams, Components.Walls, Components.Slabs }.FirstOrDefault(Shell.Has);
        void Step(int n, string text, string tip, Action? go)
        {
            bool done = n < now, on = n == now; var c = done ? Ui.Green : on ? Ui.Red : Color.FromRgb(119, 119, 119);
            var no = new Border { Width = 21, Height = 21, CornerRadius = new CornerRadius(10.5), BorderThickness = new Thickness(1.5), BorderBrush = Ui.B(done || on ? c : Color.FromRgb(187, 187, 187)), Background = Ui.B(on ? Ui.Red : done ? Ui.GreenSoft : Colors.White) };
            var nt = Ui.T(done ? "✓" : n.ToString(), 11.5, true, on ? Colors.White : c); nt.HorizontalAlignment = HorizontalAlignment.Center; no.Child = nt;
            var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(no); p.Children.Add(Ui.T(text, 13, true, c, new Thickness(7, 0, 0, 0)));
            var b = new Button { Content = p, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(6, 3, 6, 3), Cursor = Cursors.Hand, ToolTip = tip, Focusable = false, IsEnabled = go is not null };
            AutomationProperties.SetName(b, $"Hapi {n} · {text}"); if (go is not null) b.Click += (_, _) => Guard("HAPI", go);
            if (n > 1) _steps.Children.Add(new Border { Width = 26, Height = 1.5, Background = Ui.B(Color.FromRgb(204, 204, 204)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) });
            _steps.Children.Add(b);
        }
        Step(1, "Akset dhe katet", "Hapësirat e akseve, katet, kati tip dhe materialet", () => { LeaveStage(); Tool(PlanTool.Axis); });
        Step(2, "Vizato", "Elementet e strukturës në plan", () => { LeaveStage(); if (_ed.Tool is PlanTool.Axis or PlanTool.Load) Tool(PlanTool.Column); else { ToolsRow(); RefreshRight(); Prompt(); } });
        Step(3, "Ngarkesat", "Përdorimi i fushave, shtresat, muret ndarëse dhe shumat e katit", () => { LeaveStage(); Tool(PlanTool.Load); });
        Step(4, "Lidhjet analitike", "Aksi analitik, lidhjet e ngurta dhe nyjet si shkojnë në analizë", () => Stage(4));
        Step(5, "MIDAS", "Ngarkesat, sizmika dhe dërgimi i modelit te MIDAS për analizë", () => Stage(5));
        Step(6, "Rezultatet, armimi, fletët", "Forcat nga MIDAS, elementet që kalojnë dhe ato që nuk kalojnë; dritaret e armimit dhe planet", next is null ? null : () => Stage(6));
        int under = _s.Live.Levels.Count(l => l.Elev < -300), over = _s.Live.Levels.Count - under; string name = _s.Live.Info.Name;
        _projectText.Text = $"{(string.IsNullOrWhiteSpace(name) || name.StartsWith('[') ? "" : name + " · ")}{(under > 0 ? $"{under} {(under == 1 ? "nëntokë" : "nëntoka")} + " : "")}{over} {(over == 1 ? "kat" : "kate")}";
    }

    // ================================================================= mënyrat e vizatimit (sipër planit)

    void ModeBar()
    {
        // te ngarkesat mënyrat e vizatimit kanë nevojë për vendin e "Normale / Kontrolli"; kontrolli hapet me hapin 5
        bool stage = _stage > 0 && !_cv.NotesMode && _seg != "Fleta" && !OnPo; _modeFrame.Visibility = stage || OnPo || _seg == "Plani" && ViewFor() == "ngarkesat" ? Visibility.Collapsed : Visibility.Visible;
        _draw.Children.Clear(); if (stage) { StageBar(); _drawFrame.Visibility = Visibility.Visible; return; }
        if (OnPo)
        {
            _drawFrame.Visibility = Visibility.Visible; foreach (var (i, t, id) in new[] { (0, "Vetëm plani", "poPlani"), (1, "Plani + prerja", "poBashke"), (2, "Vetëm prerja", "poPrerja") }) { int k = i; var b = Seg(t, i == _poLook, () => Guard("PRERJET", () => { PoLookTo(k); ModeBar(); })); b.Focusable = false; AutomationProperties.SetAutomationId(b, id); _draw.Children.Add(b); }
            return;
        }
        if (_cv.NotesMode || _seg != "Plani") { _drawFrame.Visibility = Visibility.Collapsed; return; }
        void M(string text, string? id, bool on, string tip, Action go)
        {
            var b = Seg(text, on, () => Guard("VIZATIMI", () => { go(); ToolsRow(); RefreshRight(); Prompt(); _cv.InvalidateVisual(); _cv.Focus(); })); b.ToolTip = tip; b.Focusable = false; if (id is not null) AutomationProperties.SetAutomationId(b, id); _draw.Children.Add(b);
        }
        bool line = _ed.Tool == PlanTool.Line; bool L(LineForm f, bool arc = false) => line && _ed.LineForm == f && (f != LineForm.Poly || _ed.ArcNext == arc);
        switch (Rib())
        {
            case "kolone":
                M("Një klik", null, !line, "Kliko vendin", () => Tool(PlanTool.Column)); M("Polilinjë", null, line, "Kulmet e kolonës me radhë, edhe me harqe", () => Into(LineTo.Column, LineForm.Poly)); break;
            case "tra":
                M("Vijë", null, !line, "Dy pika", () => Tool(PlanTool.Beam)); M("Hark", null, L(LineForm.Poly, true), "Dy skajet, pastaj harku", () => Into(LineTo.Beam, LineForm.Poly, true)); M("Polilinjë", null, L(LineForm.Poly), "Trarë njëri pas tjetrit; Tab = hark", () => Into(LineTo.Beam, LineForm.Poly)); break;
            case "mur" or "bazament":
            {
                bool bz = Rib() == "bazament"; var to = bz ? LineTo.Basement : LineTo.Wall;
                M("Vijë", null, !line, "Dy pika; vazhdon nga skaji", () => { _ed.Basement = bz; Tool(PlanTool.Wall); }); M("Hark", null, L(LineForm.Poly, true), "Dy skajet, pastaj harku", () => Into(to, LineForm.Poly, true));
                M("Drejtkëndësh", null, L(LineForm.Rect), "Katër mure nga dy cepa", () => Into(to, LineForm.Rect)); M("Rreth", null, L(LineForm.Circle), "Qendra dhe rrezja", () => Into(to, LineForm.Circle)); break;
            }
            case "kafaz":
                M("Drejtkëndësh", null, L(LineForm.Rect), "Dy cepat e pusit, ose 180 Tab 210", () => Into(LineTo.Wall, LineForm.Rect, false, true)); M("Polilinjë", null, L(LineForm.Poly) || L(LineForm.Poly, true), "Muret me radhë: U, L, dy qeli", () => Into(LineTo.Wall, LineForm.Poly, false, true));
                M("Rreth", null, L(LineForm.Circle), "Qendra dhe rrezja", () => Into(LineTo.Wall, LineForm.Circle, false, true)); break;
            case "radier" or "themel" or "pilote": FoundModes(Rib(), M); break;
            case "rampe": RampModes(M); break;
            case "pishine": PoolModes(M); break;
            case "shkrim":
                M("Shkrim i lirë", null, _ed.TextKind == TextKind.Free, "Kliko vendin dhe shkruaj", () => _ed.TextKind = TextKind.Free); M("Shënim me shigjetë", null, _ed.TextKind == TextKind.Arrow, "Kliko elementin, pastaj vendin e shkrimit", () => _ed.TextKind = TextKind.Arrow); break;
            case "solete" or "traveta":
                foreach (var (f, n, id, tip) in new[] { (SlabForm.Bay, "Fusha", "formaFusha", "Me një klikim brenda fushës mes trarëve dhe mureve: soleta del vetë, me hapjet"), (SlabForm.Floor, "Gjithë kati", "formaKati", "Një soletë për të gjitha fushat; pusi dhe shkalla mbeten hapje"), (SlabForm.Poly, "Polilinjë", "formaPoli", "Kulmet me radhë; Tab = hark, Enter e mbyll"), (SlabForm.Rect, "Drejtkëndësh", "formaDrejt", "Dy cepa, ose 500 Tab 300"), (SlabForm.Circle, "Rreth", "formaRreth", "Qendra dhe rrezja"), (SlabForm.Cantilever, "Ballkon", "formaKonsol", "Konsol nga një skaj: afro mausin te skaji i soletës") })
                    M(n, id, !line && _ed.SlabForm == f, tip, () => { _slabForm = true; _ed.SlabForm = f; if (_ed.Tool != PlanTool.Slab) Tool(PlanTool.Slab); });
                break;
            case "shkalle" when _ed.StairShape is StairShape.One or StairShape.Line or StairShape.U:
                M("Kuti (dy cepa)", "shkKuti", _ed.StairBox, "Dy cepat e vendit të shkallës", () => _ed.StairBox = true); M("Pikë dhe drejtim", "shkPike", !_ed.StairBox, "Ngritja e parë, pastaj drejtimi", () => _ed.StairBox = false); break;
            case "hapje":
                M("Dy cepa", null, !line, "Ose përmasat: 80 Tab 60", () => Tool(PlanTool.Hole)); M("Me kënd", null, L(LineForm.Rect), "Drejtkëndësh i kthyer sipas aksit", () => Into(LineTo.Hole, LineForm.Rect));
                M("Rreth", null, L(LineForm.Circle), "Qendra dhe rrezja", () => Into(LineTo.Hole, LineForm.Circle)); M("Polilinjë", null, L(LineForm.Poly) || L(LineForm.Poly, true), "Kulmet me radhë, edhe me harqe", () => Into(LineTo.Hole, LineForm.Poly)); break;
            case "germim":
                foreach (var (f, n, id, tip) in new[] { (DigForm.Raft, "Nga radieri", "gropaRadier", "Kontura dhe thellësia dalin vetë"), (DigForm.Rect, "Drejtkëndësh", "gropaDrejt", "Dy cepa"), (DigForm.Poly, "Polilinjë", "gropaPoli", "Kulmet me radhë") }) M(n, id, _ed.DigForm == f, tip, () => _ed.DigForm = f);
                break;
            case "ngarkese":
                foreach (var (m, n, id, tip) in LoadModes) M(n, id, _ed.LoadMode == m, tip, () => _ed.LoadMode = m);
                M("Harta e ngarkesës", "ngarkesaHarta", _ed.LoadMap, "Fushat me ngjyrë sipas peshës gjithsej: soleta, shtresat, muret dhe e përkohshmja", () => _ed.LoadMap = !_ed.LoadMap); break;
            case "vija":
                foreach (var (f, n, id) in LineForms) M(Cap(n), id, _ed.LineForm == f, "", () => _ed.LineForm = f);
                break;
            case "mat":
                M("Gjatësi", null, _ed.Tool == PlanTool.Measure, "Pikë pas pike", () => Tool(PlanTool.Measure)); M("Me kulme", null, _ed.Tool == PlanTool.Area, "Sipërfaqja dhe perimetri", () => Tool(PlanTool.Area)); break;
        }
        _drawFrame.Visibility = _draw.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ================================================================= galeria e modeleve (majtas)

    sealed record Model(string Icon, string Name, string? Id, bool On, Action Go, string Tip = "", bool? Fits = null);
    string _galSeen = "", _galKind = "";

    void FillGallery()
    {
        _galKind = Rib();
        if (_stage > 0 && !_cv.NotesMode) { StageLeft(); return; }
        var kind = _cv.NotesMode ? "" : Rib(); var title = ""; var all = new List<Model>(); (string Icon, string Title, string Sub, bool On, Action Go, string Id)? key = null; var sizes = new List<(string Text, bool On, Action Go)>(); string sizesTitle = "SEKSIONET E MIA"; var starts = new List<(string Title, string Sub, bool On, Action Go, string Id)>();
        bool line = _ed.Tool == PlanTool.Line; bool L(LineForm f, bool? arc = null) => line && _ed.LineForm == f && (arc is null || _ed.ArcNext == arc);
        void Set(Action f) { f(); if (_ed.Tool == PlanTool.Column || _ed.Busy) _ed.Move(_ed.Cursor, 0.001); }
        void Add(string icon, string name, string? id, bool on, Action go, string tip = "") => all.Add(new(icon, name, id, on, go, tip));
        void Sz(string text, bool on, Action go) => sizes.Add((text, on, go));
        double flat = FlatDepth();
        switch (kind)
        {
            case "aks" when Host.NewProject is { } make:
            {
                title = "NISJA E PROJEKTIT"; bool blank = NewProject.Is(_s.Source), like = NewProject.From(_s.Source).Length > 0;
                starts.Add(("Bosh", "Shkruaj hapësirat e akseve dhe lartësitë e kateve.", blank && !like, () => { if (blank && _s.Live.Elements.Count == 0 && !_s.Dirty && !like) Say("Projekti është bosh: shkruaj hapësirat te paneli djathtas, ose tërhiq akset."); else make("bosh"); }, "nisjaBosh"));
                if (Host.ReadUnder is not null) starts.Add(("Nga plani i arkitektit", "Hap DWG ose DXF: akset merren prej tij dhe vizaton mbi të.", _ed.Unders.Any(), () => { Tool(PlanTool.Back); OpenUnder(_s.Live.Elements.Count == 0); }, "nisjaSfondi"));
                starts.Add(("Nga Revit", "Merr strukturën që ekziston dhe vazhdo mbi të.", Session.RevitJson is not null && !blank, () => make("revit"), "nisjaRevit"));
                starts.Add(("Si një objekt i mëparshëm", like ? $"Akset, katet dhe rregullat nga {NewProject.From(_s.Source)}." : "Merr rregullat, akset dhe katet nga një .vaeku.", like, () => make("vaeku"), "nisjaVaeku")); break;
            }
            case "radier" or "themel" or "pilote": FoundGallery(kind, ref title, ref sizesTitle, Add, Sz, k => key = k); break;
            case "rampe": RampGallery(ref title, ref sizesTitle, Add, Sz, k => key = k); break;
            case "pishine": PoolGallery(ref title, ref sizesTitle, Add, Sz, k => key = k); break;
            case "ngarkese": LoadGallery(ref title, ref sizesTitle, Add, Sz, k => key = k); break;
            case "kolone":
                title = "MODELET E KOLONAVE";
                foreach (var (f, n) in ColShapes.All) Add("g-kol-" + f, f is ColForm.L or ColForm.T or ColForm.U or ColForm.Plus ? "Në " + n : f == ColForm.Rect ? "Katrore" : Cap(n), "kolona" + f, !line && _ed.ColForm == f, () => { if (line) Tool(PlanTool.Column); Set(() => _ed.ColForm = f); });
                key = ("k-kolone", "Polilinjë → kolonë", "Kulmet me radhë, edhe me\nharqe: çdo formë.", line, () => Into(LineTo.Column, LineForm.Poly), "kolonaPoli");
                foreach (var (b, h, round) in Sections(Cat.Column)) Sz(round ? $"Ø{Cm(b)}" : $"{Cm(b)}×{Cm(h)}", !line && _ed.ColB == b && (round ? _ed.ColRound : _ed.ColForm == ColForm.Rect && _ed.ColH == h), () => { if (line) Tool(PlanTool.Column); Set(() => { _ed.ColForm = round ? ColForm.Round : ColForm.Rect; _ed.ColB = b; if (!round) _ed.ColH = h; }); });
                break;
            case "tra":
            {
                title = "MODELET E TRARËVE"; bool wide = _ed.BeamB > _ed.BeamH; void Beam(Action f) { if (line) Tool(PlanTool.Beam); Set(f); }
                Add("g-tra-drejt", "Drejtkëndësh", "trauDrejt", !line && !wide && !_ed.Upstand, () => Beam(() => { _ed.Upstand = false; if (wide) (_ed.BeamB, _ed.BeamH) = (300, 500); }), "I thellë: maja me soletën");
                Add("g-tra-shesht", "I sheshtë", "trauShesht", !line && wide && !_ed.Upstand, () => Beam(() => { _ed.Upstand = false; _ed.BeamH = flat; if (_ed.BeamB <= flat) _ed.BeamB = 600; }), $"Në trashësinë e soletës: h = {Cm(flat)} cm");
                Add("g-tra-permbys", "I përmbysur", "trauPermbys", !line && _ed.Upstand, () => Beam(() => _ed.Upstand = true), "Fundi me fundin e soletës, maja mbi të");
                Add("g-tra-hark", "Me hark", "trauHark", L(LineForm.Poly, true), () => Into(LineTo.Beam, LineForm.Poly, true), "Dy skajet, pastaj harku; ndahet në copa të drejta");
                Add("g-tra-kornize", "Në kornizë", "trauKornize", L(LineForm.Rect), () => Into(LineTo.Beam, LineForm.Rect), "Katër trarë nga dy cepa");
                Add("g-tra-rreth", "Rrethor", "trauRreth", L(LineForm.Circle), () => Into(LineTo.Beam, LineForm.Circle), "Unazë: qendra dhe rrezja");
                key = ("k-tra", "Vijë → trarë", _ed.Split ? "Një vijë e vetme:\nndahet te mbështetjet." : "Tani një tra i vetëm:\nkliko që të ndahet.", _ed.Split, () => _ed.Split = !_ed.Split, "trauNdaj");
                foreach (var (b, h, _) in Sections(Cat.Beam)) Sz($"{Cm(b)}×{Cm(h)}", _ed.BeamB == b && _ed.BeamH == h, () => Set(() => (_ed.BeamB, _ed.BeamH) = (b, h)));
                break;
            }
            case "mur" or "bazament":
            {
                bool bz = kind == "bazament"; var to = bz ? LineTo.Basement : LineTo.Wall; title = bz ? "MURET E BAZAMENTIT" : "MODELET E MUREVE"; void Straight(Action f) { if (line) { _ed.Basement = bz; Tool(PlanTool.Wall); } Set(f); }
                Add("g-mur-drejt", "I drejtë", "muriDrejt", !line && !_ed.ChainWalls, () => Straight(() => _ed.ChainWalls = false), "Dy pika për çdo mur"); Add("g-mur-poli", "Me radhë", "muriRadhe", !line && _ed.ChainWalls, () => Straight(() => _ed.ChainWalls = true), "Vazhdon nga skaji: L, T, U, me çdo kënd");
                Add("g-mur-hark", "Me hark", "muriHark", L(LineForm.Poly), () => Into(to, LineForm.Poly, true), "Dy skajet, pastaj harku"); Add("g-mur-kater", bz ? "Rreth e rrotull" : "Katër mure", "muriKater", L(LineForm.Rect), () => Into(to, LineForm.Rect), "Dy cepa"); Add("g-mur-rreth", "Rrethor", "muriRreth", L(LineForm.Circle), () => Into(to, LineForm.Circle), "Qendra dhe rrezja");
                key = ("k-mur", "Tab ndërron faqen", $"Tani vizaton {_ed.LocName}.", _ed.Loc != LineLoc.Mid, () => Set(() => _ed.Loc = _ed.Loc switch { LineLoc.Mid => LineLoc.Outer, LineLoc.Outer => LineLoc.Inner, _ => LineLoc.Mid }), "muriFaqja");
                foreach (var (b, _, _) in Sections(Cat.Wall)) Sz($"t={Cm(b)}", Thick(bz) == b, () => { bool was = _ed.Basement; _ed.Basement = bz; Set(() => _ed.WallT = b); if (line) _ed.Basement = was; });
                break;
            }
            case "kafaz":
                title = "MODELET E KAFAZIT"; Add("g-kaf-nje", "Katërkëndësh", "kafazDrejt", L(LineForm.Rect), () => Into(LineTo.Wall, LineForm.Rect, false, true), "Dy cepat e pusit, ose 180 Tab 210 Enter"); Add("g-kaf-u", "Polilinjë: U, L", "kafazPoli", L(LineForm.Poly), () => Into(LineTo.Wall, LineForm.Poly, false, true), "Muret me radhë; Enter e lë të hapur"); Add("g-kaf-rreth", "Rrethor", "kafazRreth", L(LineForm.Circle), () => Into(LineTo.Wall, LineForm.Circle, false, true), "Qendra dhe rrezja");
                key = ("r-dere", "Dera e ashensorit", "Pasi muret u vendosën:\nkliko murin ku hapet.", false, () => { var o = _ed.NewOpening; o.Kind = "derë"; o.Sill = 0; o.Head = 2100; o.Width = 900; Tool(PlanTool.Opening); }, "kafazDera");
                foreach (var (b, _, _) in Sections(Cat.Wall)) Sz($"t={Cm(b)}", Thick(false) == b, () => { bool was = _ed.Basement; _ed.Basement = false; Set(() => _ed.WallT = b); _ed.Basement = was; });
                break;
            case "solete" or "traveta":
            {
                title = kind == "traveta" ? "MODELET E TRAVETAVE" : "MODELET E SOLETAVE"; void Kind(SlabKind k) { NewKind(k); if (line) Tool(PlanTool.Slab); }
                foreach (var (k, n) in SlabModels) if (Joisty(k) == (kind == "traveta")) Add("g-sol-" + k, n, "soleta" + k, _ed.NewSlab == k && _ed.SlabForm != SlabForm.Cantilever, () => { Kind(k); if (_ed.SlabForm == SlabForm.Cantilever) _ed.SlabForm = SlabForm.Poly; }, SlabTypes.Name(k));
                if (kind == "solete") Add("g-sol-ballkon", "Ballkon", "soletaBallkon", _ed.SlabForm == SlabForm.Cantilever, () => { Kind(SlabKind.Solid); _ed.SlabForm = SlabForm.Cantilever; }, "Konsol nga skaji i soletës, edhe me hark");
                key = kind == "traveta" ? ("k-shkalle", "Këndi i travetave", "Zgjidh soletën: sipas aksit,\ntraut ose me gradë.", false, () => Tool(PlanTool.Select), "travetaKendi")
                    : ("k-solete", "Kliko skajin → ballkon", "Kliko skajin e soletës:\ndel konsoli me armimin.", _ed.SlabForm == SlabForm.Cantilever, () => _ed.SlabForm = _ed.SlabForm == SlabForm.Cantilever ? SlabForm.Poly : SlabForm.Cantilever, "soletaKonsol");
                sizesTitle = "TRASHËSITË E MIA"; foreach (var (b, _, _) in Sections(Cat.Slab, kind == "traveta")) Sz($"h={Cm(b)}", _ed.SlabH == b, () => Set(() => _ed.SlabH = b));
                break;
            }
            case "shkalle":
                title = "MODELET E SHKALLËVE"; foreach (var (s, n, id, tip) in StairShapes) Add("g-shk-" + s, s switch { StairShape.One => "Një krah", StairShape.Line => "Me pushim", StairShape.U => "Dy krahë U", StairShape.L => "Në L", StairShape.Angle => "Me kënd", _ => "Tre krahë" }, id, _ed.StairShape == s, () => _ed.StairShape = s, tip);
                key = ("k-shkalle", "Kutia → shkallë", "Dy cepa: ngritjet, shkeljet\ndhe hapja dalin vetë.", _ed.StairBoxNow, () => { if (_ed.StairShape is not (StairShape.One or StairShape.Line or StairShape.U)) _ed.StairShape = StairShape.U; _ed.StairBox = true; }, "shkalleKutia");
                break;
            case "hapje":
                title = "MODELET E HAPJEVE"; Add("g-hap-kater", "Me 4 kënde", "hapjaKater", !line || L(LineForm.Rect), () => Tool(PlanTool.Hole), "Dy cepa, ose 80 Tab 60"); Add("g-hap-rreth", "Rrethore", "hapjaRreth", L(LineForm.Circle), () => Into(LineTo.Hole, LineForm.Circle), "Qendra dhe rrezja"); Add("g-hap-poli", "Polilinjë", "hapjaPoli", L(LineForm.Poly), () => Into(LineTo.Hole, LineForm.Poly), "Kulmet me radhë, edhe me harqe"); break;
            case "dere":
            {
                title = "DYER DHE DRITARE NË MUR"; var o = _ed.NewOpening;
                void Door(string icon, string n, string id, string k, double w, double sill, double h) => Add(icon, n, id, o.Kind == k && Same(o.Width, w) && Same(o.Sill, sill) && Same(o.Height, h), () => { o.Kind = k; o.Width = w; o.Sill = sill; o.Head = sill + h; }, $"{Cm(w)}×{Cm(h)} cm{(sill > 0 ? $", {Cm(sill)} cm nga dyshemeja" : "")}");
                Door("g-der-dere", "Derë", "dera", "derë", 900, 0, 2100); Door("g-der-ashensor", "Derë ashensori", "deraAshensor", "derë", 1000, 0, 2200); Door("g-der-dyflete", "Dy fletë", "deraDy", "derë", 1600, 0, 2100); Door("g-der-garazh", "Derë garazhi", "deraGarazh", "derë", 3000, 0, 2400); Door("g-der-dritare", "Dritare", "dritare", "dritare", 1200, 900, 1200); Door("g-der-brez", "Dritare brez", "dritareBrez", "dritare", 2000, 1500, 600); Door("g-der-tuba", "Kalim tubash", "kalimTuba", "dritare", 400, 2000, 400);
                key = ("k-dere", "Kliko murin në plan", "Largësitë nga faqet dalin\nanash; 40 Enter = 40 cm.", false, () => { }, "deraKliko"); break;
            }
            case "germim" or "gropa":
            {
                title = "MËNYRAT E MBROJTJES SË GROPËS"; var d = _ed.OneDig; bool now = kind == "gropa" && d is not null; var sides = !now ? new() : _ed.SelSides.Count > 0 ? _ed.SelSides.OrderBy(i => i).ToList() : Enumerable.Range(0, d!.P.Count).ToList();
                var why = now ? DigDesign.Suggest(d!, sides.Count == 1 ? sides[0] : sides.MaxBy(i => d!.Sides[i].HasNear ? 1e6 - d.Sides[i].Near : 0)) : null; bool same = now && sides.All(i => d!.Sides[i].Kind == d.Sides[sides[0]].Kind);
                if (!now) Add("g-ger-vete", "Vetë", "gropaVete", _ed.DigNew is null, () => Set(() => _ed.DigNew = null), "Programi e zgjedh për çdo anë: uji, fqinji, thellësia");
                foreach (var (k, n) in DigKinds)
                {
                    var y = why?.FirstOrDefault(x => x.Kind == k); string reason = y?.Why ?? "";
                    all.Add(new("g-ger-" + k, n, "gropa" + k, now ? same && d!.Sides[sides[0]].Kind == k : _ed.DigNew == k, now ? () => { if (!_ed.SetSide(k, null)) Say(_ed.Message); } : () => Set(() => _ed.DigNew = k), reason, reason.Length > 0 ? y!.Value.Ok : null));
                }
                if (now) key = ("k-germim", "Çdo anë ndryshe", "Kliko një anë në plan: merr\nmbrojtjen që zgjedh këtu.", _ed.SelSides.Count > 0, () => { if (d is not null) PickDig(d.Id); }, "gropaAna");
                else key = ("k-germim", "Kontura → gropa", "Gropa del nga radieri;\nti zgjedh mbrojtjen.", _ed.DigForm == DigForm.Raft, () => _ed.DigForm = DigForm.Raft, "gropaKontura");
                break;
            }
            case "vija":
                title = "VIJAT DHE FORMAT"; Add("g-vij-Line", "Vijë", "vijatVije", L(LineForm.Line), () => _ed.LineForm = LineForm.Line); Add("g-vij-Poly", "Polilinjë", "vijatPoli", L(LineForm.Poly, false), () => { _ed.LineForm = LineForm.Poly; _ed.ArcNext = false; }); Add("g-vij-Hark", "Hark", "vijatHark", L(LineForm.Poly, true), () => { _ed.LineForm = LineForm.Poly; _ed.ArcNext = true; });
                Add("g-vij-Spline", "Spline", "vijatSpline", L(LineForm.Spline), () => _ed.LineForm = LineForm.Spline); Add("g-vij-Rect", "Katror", "vijatKatror", L(LineForm.Rect), () => _ed.LineForm = LineForm.Rect); Add("g-vij-Circle", "Rreth", "vijatRreth", L(LineForm.Circle), () => _ed.LineForm = LineForm.Circle);
                key = ("k-vija", "Vijë → element", "Zgjidhe vijën: bëhet kolonë,\ntra, mur ose soletë.", false, () => Tool(PlanTool.Select), "vijaElement"); break;
            case "mat":
                title = "ÇFARË MATET"; Add("g-mat-gjat", "Gjatësia", "matGjatesi", _ed.Tool == PlanTool.Measure, () => Tool(PlanTool.Measure)); Add("g-mat-sip", "Sipërfaqja", "matSiperfaqe", _ed.Tool == PlanTool.Area, () => Tool(PlanTool.Area)); break;
        }
        string seen = $"{kind}|{string.Join(";", starts.Select(x => x.Sub + x.On))}|{key?.Title}{key?.Sub}{key?.On}|{string.Join(";", all.Select(m => $"{m.Name}{m.On}{m.Tip}{m.Fits}"))}|{string.Join(";", sizes.Select(x => x.Text + x.On))}|{_ed.OneDig?.Id}{string.Join(",", _ed.SelSides)}|{_level.Name}|{_ed.GetHashCode()}";
        LeftMode(all.Count + starts.Count > 0); if (seen == _galSeen) return; _galSeen = seen; _gallery.Children.Clear(); if (all.Count + starts.Count == 0) return;

        void Done(string what, Action go) => Guard(what, () => { go(); ToolsRow(); RefreshRight(); Prompt(); _cv.Focus(); });
        TextBlock Head(string t) => Ui.T(t, 12, true, Color.FromRgb(51, 51, 51), new Thickness(16, 13, 8, 8));
        _gallery.Children.Add(Head(title));
        foreach (var (t, sub, on, go, id) in starts)
        {
            var b = new Button { Content = Col(Ui.T(t, 13, true, on ? Ui.Red : Ui.Ink), new TextBlock { Text = sub, FontSize = 11.5, Foreground = Ui.B(Ui.Sub), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) }), HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(11, 8, 8, 9), Margin = new Thickness(12, 0, 12, 8), Cursor = Cursors.Hand, Focusable = false, Background = Ui.B(on ? Ui.RedSoft : Colors.White), BorderBrush = Ui.B(on ? Ui.Red : Color.FromRgb(221, 221, 221)), BorderThickness = new Thickness(1) };
            AutomationProperties.SetName(b, t); AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Guard("NISJA", go); _gallery.Children.Add(b);
        }
        if (all.Count == 0) return;
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(9, 0, 9, 0) };
        foreach (var m in all) g.Children.Add(Tile(m, () => Done("MODELI", m.Go)));
        _gallery.Children.Add(g);
        if (key is { } q)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(SvgIcons.Of(q.Icon, 46, 40)); var tx = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            tx.Children.Add(Ui.T(q.Title, 12.5, true, Ui.Red)); tx.Children.Add(new TextBlock { Text = q.Sub, FontSize = 11.5, Foreground = Ui.B(Ui.Sub), Margin = new Thickness(0, 2, 0, 0) }); row.Children.Add(tx);
            var b = new Button { Content = row, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 8, 6, 8), Margin = new Thickness(12, 7, 12, 0), Cursor = Cursors.Hand, Focusable = false, Background = Ui.B(q.On ? Ui.RedSoft : Colors.White), BorderBrush = Ui.B(q.On ? Ui.Red : Edge), BorderThickness = new Thickness(q.On ? 2 : 1) };
            AutomationProperties.SetName(b, q.Title); AutomationProperties.SetAutomationId(b, q.Id); b.Click += (_, _) => Done("MODELI", q.Go); _gallery.Children.Add(b);
        }
        if (sizes.Count == 0) return;
        _gallery.Children.Add(Head(sizesTitle)); var w = new WrapPanel { Margin = new Thickness(12, 0, 6, 0) };
        foreach (var (t, on, go) in sizes) w.Children.Add(Chip(t, on, () => Done("PËRMASAT", go)));
        _gallery.Children.Add(w);
    }

    static bool Same(double a, double b) => Math.Abs(a - b) < 0.5;

    static readonly (SlabKind Kind, string Name)[] SlabModels =
    {
        (SlabKind.Solid, "Monolite"), (SlabKind.JoistCross, "Të kryqëzuara"), (SlabKind.JoistOne, "Një drejtim"), (SlabKind.Waffle, "Kasetonë"), (SlabKind.Voided, "Me boshllëqe"), (SlabKind.HollowCore, "Me zbrazëti"), (SlabKind.Predalle, "Predala"), (SlabKind.Deck, "Mbi llamarinë"),
    };

    /// <summary>Trashësia më e shpeshtë e soletave të katit: lartësia e traut të sheshtë.</summary>
    double FlatDepth() => _ed.Lv.Els.Where(e => e.Cat == Cat.Slab && !e.Below && e.E.B is >= 150 and <= 500).GroupBy(e => e.E.B).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault(_ed.SlabH);

    (int V, bool Rib, Cat Cat, List<(double B, double H, bool Round)> L)? _sections;
    /// <summary>Seksionet që përdor projekti, më të shpeshtat të parat; plotësohen me të zakonshmet deri në gjashtë.</summary>
    List<(double B, double H, bool Round)> Sections(Cat cat, bool rib = false)
    {
        if (_sections is { } c && c.V == _s.Version && c.Cat == cat && c.Rib == rib) return c.L;
        var l = _s.Live.Elements.Where(e => e.Cat == cat && (cat != Cat.Slab || Joisty(PlanSheet.KindOf(e)) == rib && PlanSheet.KindOf(e) is not (SlabKind.Raft or SlabKind.Ramp or SlabKind.Pool or SlabKind.Pit)) && (e.Profile is null || e.Profile.Kind == ShapeKind.Circle) && e.B >= 80 && Math.Abs(e.B / 5 - Math.Round(e.B / 5)) < 0.01)
            .Select(e => (e.B, H: cat is Cat.Column or Cat.Beam && e.Profile is null ? e.H : 0, Round: e.Profile is not null)).GroupBy(x => x).OrderByDescending(g => g.Count()).Take(6).Select(g => g.Key).ToList();
        (double, double)[] usual = cat switch { Cat.Column => new[] { (400.0, 400.0), (400, 600), (500, 500), (300, 600) }, Cat.Beam => new[] { (300.0, 500.0), (300, 600), (400, 600), (600, 300), (250, 400) }, Cat.Wall => new[] { (200.0, 0.0), (250, 0), (300, 0), (350, 0) }, _ => rib ? new[] { (250.0, 0.0), (300, 0), (350, 0) } : new[] { (150.0, 0.0), (180, 0), (200, 0), (250, 0) } };
        foreach (var (b, h) in usual) if (l.Count < 6 && !l.Contains((b, h, false))) l.Add((b, h, false));
        l = l.OrderBy(x => x.Round).ThenBy(x => x.B).ThenBy(x => x.H).ToList(); _sections = (_s.Version, rib, cat, l); return l;
    }

    /// <summary>Karta e një modeli: figura dhe emri; e zgjedhura me të kuqe. Nën emër, kur ka, pse shkon ose jo me vendin.</summary>
    static Button Tile(Model m, Action go)
    {
        var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(SvgIcons.Of(m.Icon, 46, 40)); if (m.Fits == false) s.Children[0].Opacity = 0.45;
        s.Children.Add(new TextBlock { Text = m.Name, FontSize = 11, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = m.On ? FontWeights.Bold : FontWeights.Normal, Foreground = Ui.B(m.On ? Ui.Red : m.Fits == false ? Ui.Sub : Ui.Ink) });
        if (m.Fits is { } ok) s.Children.Add(new TextBlock { Text = m.Tip, FontSize = 9.5, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Ui.B(ok ? Ui.Green : Ui.Red) });
        var b = new Button { Content = s, HorizontalContentAlignment = HorizontalAlignment.Stretch, Height = m.Fits is null ? 67 : 78, Padding = new Thickness(2, 0, 2, 0), Margin = new Thickness(3, 0, 3, 7), Cursor = Cursors.Hand, Focusable = false, Background = Ui.B(m.On ? Ui.RedSoft : Colors.White), BorderBrush = Ui.B(m.On ? Ui.Red : Color.FromRgb(221, 221, 221)), BorderThickness = new Thickness(m.On ? 2 : 1), ToolTip = m.Tip.Length > 0 ? $"{m.Name}: {m.Tip}" : m.Name };
        AutomationProperties.SetName(b, m.Name); if (m.Id is not null) AutomationProperties.SetAutomationId(b, m.Id); b.Click += (_, _) => go(); return b;
    }

    static Button Chip(string text, bool on, Action go)
    {
        var b = new Button { Content = text, FontSize = 12, Padding = new Thickness(9, 3, 9, 4), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, Focusable = false, Background = on ? Ui.B(Ui.Red) : Brushes.White, Foreground = on ? Brushes.White : Ui.B(Ui.Ink), BorderBrush = Ui.B(on ? Ui.Red : Edge), BorderThickness = new Thickness(1) };
        b.Click += (_, _) => go(); return b;
    }
}
