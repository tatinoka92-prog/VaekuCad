using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Vk.Core;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Ui;

/// <summary>
/// Themelet si te faqet "Radieri", "Themelet" dhe "Pilotat" të PDF-së: galeria majtas, mënyrat sipër planit, paneli djathtas.
/// Madhësinë e gjen programi nga forca dhe nga toka (<see cref="FoundDraw"/>); këtu ndryshohet vetëm ajo që do përdoruesi.
/// </summary>
public sealed partial class PlanWindow
{
    static readonly (double D, double L)[] MyPiles = { (600, 18000), (800, 22000), (1000, 25000) };
    static readonly (PadSide Side, string Name, string Id)[] PadSides = { (PadSide.Mid, "Në mes", "temMes"), (PadSide.Left, "Majtas", "temMajtas"), (PadSide.Right, "Djathtas", "temDjathtas"), (PadSide.Down, "Poshtë", "temPoshte"), (PadSide.Up, "Lart", "temLart") };

    string FoundRib() => _ed.FoundMode switch { FoundMode.Raft => "radier", FoundMode.Pads or FoundMode.Strips or FoundMode.Ties => "themel", _ => "pilote" };

    /// <summary>Ndez mjetin e themeleve te plani ku mbështeten kolonat, edhe kur i hapuri është një kat sipër.</summary>
    void Found(FoundMode m, Action? also = null)
    {
        if (_ed.NewSlab == SlabKind.Raft) NewKind(SlabKind.Solid); _ed.FoundMode = m; also?.Invoke(); GoFound(PlanTool.Found);
    }

    /// <summary>Radieri me kulme, me dy cepa ose rrethor: mjeti i soletës me trashësinë dhe kuotën e themelit.</summary>
    void RaftBy(SlabForm f) { _ed.NewSlab = SlabKind.Raft; _ed.NewJoist = null; _ed.SlabForm = f; GoFound(PlanTool.Slab); }

    void GoFound(PlanTool t)
    {
        if (_cv.NotesMode) NotesMode(false); if (_seg != "Plani") Segment("Plani");
        var l = _ed.FoundLevel; if (l.Id != _level.Id) { OpenLevel(l, false); Say($"Themelet vizatohen te plani {l.Name} ({Num.Level(l.Elev)})."); }
        _ed.SetTool(t); ToolsRow(); RefreshRight(); Prompt(); _cv.InvalidateVisual(); _cv.Focus();
    }

    // ================================================================= galeria

    void FoundGallery(string kind, ref string title, ref string sizesTitle, Action<string, string, string?, bool, Action, string> add, Action<string, bool, Action> size, Action<(string, string, string, bool, Action, string)> key)
    {
        bool f = _ed.Tool == PlanTool.Found, poly = _ed.Tool == PlanTool.Slab; var m = _ed.FoundMode; var pad = _ed.PadNew; var pile = _ed.PileNew;
        switch (kind)
        {
            case "radier":
                title = "MODELET E RADIERIT";
                add("g-rad-plote", "Nga muret", "radierMuret", f && m == FoundMode.Raft, () => Found(FoundMode.Raft), "Kontura e bazamentit ose e kolonave, me daljen jashtë"); add("g-rad-kend", "Polilinjë", "radierPoli", poly && _ed.SlabForm != SlabForm.Circle, () => RaftBy(SlabForm.Poly), "Kulmet me radhë, edhe me hark");
                add("g-rad-pilota", "Mbi pilota", "radierPilota", false, () => Found(FoundMode.PileGrid), "Rrjetë pilotash nën radierin e vizatuar");
                key(("k-radier", "Nga muret → radier", "Kontura e bazamentit\ndhe dalja jashtë murit.", f && m == FoundMode.Raft, () => Found(FoundMode.Raft), "radierKarta"));
                sizesTitle = "TRASHËSITË E MIA"; foreach (double h in new[] { 600.0, 800, 1000, 1200 }) size($"h={Cm(h)}", _ed.RaftH == h, () => { _ed.RaftH = h; _ed.Move(_ed.Cursor, 0.001); }); break;
            case "themel":
            {
                title = "MODELET E THEMELEVE"; bool side = pad.Side != PadSide.Mid;
                add("g-the-vecuar", "I veçuar", "themelVecuar", f && m == FoundMode.Pads && !side, () => Found(FoundMode.Pads, () => _ed.PadNew = _ed.PadNew with { Side = PadSide.Mid }), "Një për çdo kolonë; madhësia del nga forca");
                add("g-the-perbashket", "I përbashkët", "themelPerbashket", false, () => { if (_ed.FoundPicked.Count > 1) { if (!_ed.FoundJoin()) Say(_ed.Message); } else { Found(FoundMode.Pads); Say("Zgjidh 2 deri 4 kolona me Shift ose me dritare, pastaj shtyp B."); } }, "Dy deri katër kolona afër: zgjidhi me Shift, pastaj B");
                add("g-the-shirit", "Shirit", "themelShirit", f && m == FoundMode.Strips, () => Found(FoundMode.Strips), "Nën muret; nën kafaz del një pllakë e vetme");
                add("g-the-kufiri", "Te kufiri", "themelKufiri", f && m == FoundMode.Pads && side, () => Found(FoundMode.Pads, () => { if (_ed.PadNew.Side == PadSide.Mid) _ed.PadNew = _ed.PadNew with { Side = PadSide.Left }; }), "Faqja e kolonës te kufiri i pronës, me tra balancues");
                add("g-the-lidhes", "Tra lidhës", "themelLidhes", f && m == FoundMode.Ties, () => Found(FoundMode.Ties), "Mes dy themeleve, ose të gjithë ata që mungojnë");
                key(("k-themel", "Kliko kolonat → themele", "Madhësia del nga forca\ndhe nga toka.", f && m == FoundMode.Pads, () => Found(FoundMode.Pads), "themelKarta"));
                sizesTitle = "LARTËSITË E MIA"; foreach (double h in new[] { 0.0, 500, 600, 800 }) size(h == 0 ? "del vetë" : $"h={Cm(h)}", pad.H == h, () => { _ed.PadNew = _ed.PadNew with { H = h }; _ed.Move(_ed.Cursor, 0.001); }); break;
            }
            case "pilote":
                title = "KOKAT DHE PILOTAT"; foreach (int n in new[] { 1, 2, 3, 4, 5, 6 }) add("g-pil-" + n, n == 1 ? "1 pilotë" : $"{n} pilota", "koka" + n, f && m == FoundMode.Caps && pile.Count == n, () => Found(FoundMode.Caps, () => _ed.PileNew = _ed.PileNew with { Count = n }), "Kliko kolonat që e duan");
                add("g-pil-shirit", "Shirit nën mur", "kokaShirit", f && m == FoundMode.WallCaps, () => Found(FoundMode.WallCaps, () => _ed.PileNew = _ed.PileNew with { Count = 0 }), "Pilotat me radhë nën mur"); add("g-pil-radier", "Radier + pilota", "kokaRadier", f && m == FoundMode.PileGrid, () => Found(FoundMode.PileGrid, () => _ed.PileNew = _ed.PileNew with { Count = 0 }), "Rrjetë pilotash nën radierin e vizatuar");
                key(("k-pilote", "Kliko kolonën → kokë", "Numri i pilotave del\nnga forca e saj.", f && m == FoundMode.Caps && pile.Count == 0, () => Found(FoundMode.Caps, () => _ed.PileNew = _ed.PileNew with { Count = 0 }), "pilotaKarta"));
                sizesTitle = "PILOTAT E MIA"; foreach (var (d, l) in MyPiles) size($"Ø{Cm(d)} · {Num.F(l / 1000)} m", pile.D == d && pile.Length == l, () => { _ed.PileNew = _ed.PileNew with { D = d, Length = l }; _ed.Move(_ed.Cursor, 0.001); }); break;
        }
    }

    /// <summary>Mënyrat e vizatimit sipër planit.</summary>
    void FoundModes(string kind, Action<string, string?, bool, string, Action> m)
    {
        bool f = _ed.Tool == PlanTool.Found; var now = _ed.FoundMode;
        switch (kind)
        {
            case "radier":
                m("Nga muret", "menyraMuret", f, "Një klikim: gjithë kontura", () => Found(FoundMode.Raft));
                foreach (var (form, n, id, tip) in new[] { (SlabForm.Poly, "Polilinjë", "formaPoli", "Kulmet me radhë; Tab = hark, Enter e mbyll"), (SlabForm.Rect, "Drejtkëndësh", "formaDrejt", "Dy cepa, ose 2400 Tab 1750"), (SlabForm.Circle, "Rreth", "formaRreth", "Qendra dhe rrezja") }) m(n, id, !f && _ed.SlabForm == form, tip, () => RaftBy(form)); break;
            case "themel":
                m("Nën kolona", "menyraKolona", now == FoundMode.Pads, "Kliko kolonën; Shift ose dritare për disa; Enter: të gjitha", () => Found(FoundMode.Pads)); m("Shirit nën mur", "menyraShirit", now == FoundMode.Strips, "Kliko murin; Enter: të gjithë", () => Found(FoundMode.Strips));
                m("Tra lidhës", "menyraLidhes", now == FoundMode.Ties, "Dy themele; Enter: të gjithë ata që mungojnë", () => Found(FoundMode.Ties)); break;
            case "pilote":
                m("Nën kolona", "menyraKoka", now == FoundMode.Caps, "Kliko kolonën; + dhe − ndryshojnë numrin, R e rrotullon", () => Found(FoundMode.Caps)); m("Shirit nën mur", "menyraKokaMur", now == FoundMode.WallCaps, "Pilotat me radhë nën mur", () => Found(FoundMode.WallCaps));
                m("Nën radier", "menyraRrjete", now == FoundMode.PileGrid, "Rrjetë pilotash nën radierin e vizatuar", () => Found(FoundMode.PileGrid)); break;
        }
    }

    // ================================================================= paneli

    (string, string) FoundHead(string kind) => kind switch
    {
        "radier" => ("Radier i ri", $"h = {Cm(_ed.RaftH)} cm"), "themel" => _ed.FoundMode switch { FoundMode.Strips => ("Themel shirit", "nën mur"), FoundMode.Ties => ("Tra lidhës", "mes themeleve"), _ => ("Themel i ri", _ed.PadNew.Side == PadSide.Mid ? "nën kolonë" : "te kufiri i pronës") },
        _ => _ed.FoundMode switch { FoundMode.WallCaps => ("Shirit mbi pilota", "nën mur"), FoundMode.PileGrid => ("Pilota nën radier", "rrjetë"), _ => ("Kokë me pilota", "nën kolonë") },
    };

    void FoundForm(string kind, Action<Action> set)
    {
        switch (kind)
        {
            case "radier": RaftForm(set); break;
            case "themel" when _ed.FoundMode != FoundMode.Ties: PadForm(set); break;
            case "pilote": PileForm(set); break;
        }
        if (kind == "themel" || _ed.FoundMode == FoundMode.Caps && kind == "pilote") TieForm(set);
        if (kind != "pilote" && !(kind == "themel" && _ed.FoundMode == FoundMode.Ties)) SoilForm();
    }

    void RaftForm(Action<Action> set)
    {
        var c = Card("Pllaka", _s.Rules.For(_s.Live.Info).Concrete ?? "C30/37");
        c.Children.Add(Ui.Row("Trashësia", Line(Num0("radierH", _ed.RaftH, v => set(() => _ed.RaftH = v), 200, 4000), Unit("cm")), null, LabelW));
        if (_ed.Tool == PlanTool.Found) c.Children.Add(Ui.Row("Dalja jashtë", Line(Num0("radierDalja", _ed.RaftOut, v => set(() => _ed.RaftOut = v), 0, 3000), Unit("cm nga muri")), null, LabelW));
        c.Children.Add(Ui.Row("Beton i varfër", Line(Num0("betonVarfer", _s.Rules.DigLean, v => Rule(r => r.DigLean = v), 0, 400), Unit("cm")), null, LabelW));
        if (_ed.Tool == PlanTool.Slab)
        {
            c.Children.Add(Ui.Row("Kuota", Line(Num0("soletaZbr", _ed.SlabDrop, v => set(() => _ed.SlabDrop = v), -3000, 600), Unit("cm nga kati")), null, LabelW));
            if (_ed.SlabForm == SlabForm.Poly) c.Children.Add(Ui.Row("Brinja tjetër", Chips(("Vijë", "brinjaVije", !_ed.ArcNext, () => set(() => _ed.ArcNext = false)), ("Hark", "brinjaHark", _ed.ArcNext, () => set(() => _ed.ArcNext = true))), null, LabelW));
        }
        c.Children.Add(Hint(_ed.Tool == PlanTool.Found ? "Kontura ndjek muret e bazamentit; pa to, trarët dhe kolonat e skajit. Pastaj kulmet lëvizin si te soleta." : _ed.SlabForm switch { SlabForm.Rect => "Dy cepa, ose përmasat: 2400 Tab 1750 Enter.", SlabForm.Circle => "Kliko qendrën, pastaj rrezen me maus ose në cm.", _ => "Kulmet me radhë; Tab kalon te harku, Enter e mbyll." }));
    }

    void PadForm(Action<Action> set)
    {
        bool strip = _ed.FoundMode == FoundMode.Strips; var p = _ed.PadNew; var c = Card("Themeli", "0 = del vetë");
        c.Children.Add(strip ? Ui.Row("Gjerësia", Line(Num0("themelB", p.B, v => set(() => _ed.PadNew = _ed.PadNew with { B = v }), 0, 12000), Unit("cm")), null, LabelW)
            : Ui.Row("Përmasat", Line(Num0("themelB", p.B, v => set(() => _ed.PadNew = _ed.PadNew with { B = v, L = _ed.PadNew.L > 0 ? _ed.PadNew.L : v }), 0, 12000), Unit("×"), Num0("themelL", p.L, v => set(() => _ed.PadNew = _ed.PadNew with { L = v, B = _ed.PadNew.B > 0 ? _ed.PadNew.B : v }), 0, 12000), Unit("cm")), null, LabelW));
        c.Children.Add(Ui.Row("Lartësia", Line(Num0("themelH", p.H, v => set(() => _ed.PadNew = _ed.PadNew with { H = v }), 0, 4000), Unit("cm")), null, LabelW));
        if (!strip) { c.Children.Add(Ui.T("Vendi i kolonës te themeli", 12.5, false, Ui.Sub, new Thickness(0, 6, 0, 3))); c.Children.Add(Chips(PadSides.Select(x => (x.Name, x.Id, p.Side == x.Side, (Action)(() => set(() => _ed.PadNew = _ed.PadNew with { Side = x.Side })))).ToArray())); }
        c.Children.Add(Hint(strip ? "Shiriti mban murin dhe kolonat brenda tij. Muret që mbyllin një pus marrin një pllakë të përbashkët."
            : p.Side != PadSide.Mid ? "Faqja e kolonës te kufiri: momenti i ekscentricitetit shkon te trau balancues deri te kolona tjetër." : "Përmasat rrumbullakohen në 10 cm; B bashkon kolonat e zgjedhura në një themel."));
    }

    void TieForm(Action<Action> set)
    {
        var p = _ed.PadNew; var t = Card("Trarët lidhës", "EC8 5.8.2"); t.Children.Add(Ui.Row("Seksioni", Line(Num0("lidhesB", p.TieB, v => set(() => _ed.PadNew = _ed.PadNew with { TieB = v }), 200, 1500), Unit("×"), Num0("lidhesH", p.TieH, v => set(() => _ed.PadNew = _ed.PadNew with { TieH = v }), 300, 2500), Unit("cm")), null, LabelW));
        if (_ed.FoundMode != FoundMode.Ties) t.Children.Add(Check("vihen bashkë me themelet", "meLidhes", _ed.WithTies, v => set(() => _ed.WithTies = v))); else t.Children.Add(Hint("Kliko dy themele, ose Enter: të gjithë ata që mungojnë, në dy drejtime."));
    }

    void SoilForm()
    {
        var r = _s.Rules; var c = Card("Toka", "nga raporti gjeologjik");
        c.Children.Add(Ui.Row("Lejohet", Line(Dbl("tokaLejohet", r.SoilAllow, v => Rule(x => x.SoilAllow = v), 50, 1000), Unit("kPa, në shfrytëzim")), null, LabelW));
        c.Children.Add(Ui.Row("Susta", Line(Dbl("tokaSusta", r.SoilKs / 1000, v => Rule(x => x.SoilKs = v * 1000), 2, 200), Unit("MN/m³")), null, LabelW));
    }

    void PileForm(Action<Action> set)
    {
        var p = _ed.PileNew; var r = _s.Rules; bool caps = _ed.FoundMode == FoundMode.Caps, grid = _ed.FoundMode == FoundMode.PileGrid; var c = Card("Pilota", "e shpuar");
        c.Children.Add(Ui.Row("Diametri", Line(Num0("pilotaD", p.D, v => set(() => _ed.PileNew = _ed.PileNew with { D = v }), 300, 2500), Unit("cm")), null, LabelW));
        c.Children.Add(Ui.Row("Gjatësia", Line(Dbl("pilotaL", p.Length / 1000, v => set(() => _ed.PileNew = _ed.PileNew with { Length = v * 1000 }), 3, 80), Unit("m")), null, LabelW));
        // aftësia ruhet te rregulli për pilotën Ø60 me gjatësinë e zakonshme; të tjerat shkallëzohen sipas sipërfaqes anësore
        c.Children.Add(Ui.Row("Aftësia", Line(Dbl("pilotaAftesia", p.Capacity, v => Rule(x => x.PileCapacity = Math.Clamp(v * x.PileCapacity / Math.Max(1, p.Capacity), 50, 20000)), 50, 50000), Unit("kN · nga raporti")), null, LabelW));
        var k = Card(grid ? "Rrjeta" : "Koka", "0 = del vetë");
        if (!grid)
        {
            Button Step(string t, string id, int by) { var b = Ui.Flat(t); b.Width = 28; b.Padding = new Thickness(0, 1, 0, 2); b.Focusable = false; System.Windows.Automation.AutomationProperties.SetAutomationId(b, id); b.Click += (_, _) => Guard("PILOTAT", () => { set(() => { if (caps) _ed.PileStep(by); else _ed.PileNew = _ed.PileNew with { Count = Math.Max(0, _ed.PileNew.Count + by) }; }); _cv.Focus(); }); return b; }
            var n = Txt("kokaNr", p.Count == 0 ? "vetë" : p.Count.ToString(), 58, s => { int v = 0; if (!s.Trim().StartsWith("v", StringComparison.OrdinalIgnoreCase) && (!int.TryParse(s.Trim(), out v) || v < 0 || v > 60 || caps && v > 0 && !FoundDraw.CapCounts.Contains(v))) { Say(caps ? $"Pilotat e një koke: {string.Join(", ", FoundDraw.CapCounts)}, ose \"vetë\"" : "Shkruaj numrin e pilotave, ose \"vetë\""); return false; } set(() => _ed.PileNew = _ed.PileNew with { Count = v }); return true; });
            k.Children.Add(Ui.Row("Pilotat", Line(Step("−", "kokaMinus", -1), n, Step("+", "kokaPlus", 1)), null, LabelW)); k.Children.Add(Ui.Row("Lartësia", Line(Num0("kokaH", p.H, v => set(() => _ed.PileNew = _ed.PileNew with { H = v }), 0, 4000), Unit("cm")), null, LabelW));
        }
        k.Children.Add(Ui.Row("Largësia", Line(Num0("kokaLarg", p.Spacing, v => set(() => _ed.PileNew = _ed.PileNew with { Spacing = v }), 0, 8000), Unit($"cm · vetë = {Num.F(r.PileSpacing)}Ø")), null, LabelW));
        k.Children.Add(Hint(grid ? "Pilotat mbajnë gjithë forcën e radierit; toka nën të nuk llogaritet. R e rrotullon rrjetën." : caps ? "Numri del nga forca me peshën e kokës. + dhe − e ndryshojnë, R e rrotullon kokën." : "Pilotat vihen nën skajet e murit dhe me hap të barabartë mes tyre."));
    }

    string FoundGo(string kind) => kind == "radier" ? "Vendos radierin" : _ed.FoundMode switch { FoundMode.Ties => "Vendos trarët lidhës", FoundMode.Strips => "Vendos shiritat", FoundMode.PileGrid => "Vendos pilotat", FoundMode.WallCaps => "Vendos shiritat", FoundMode.Caps => _ed.FoundPicked.Count == 1 ? "Vendos kokën" : "Vendos kokat", _ => _ed.FoundPicked.Count == 1 ? "Vendos themelin" : "Vendos themelet" };
}
