using Autodesk.Windows;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace Vk.Cad;

/// <summary>
/// Skeda "VAEKU Armimi" në ribbon-in e AutoCAD-it: një ikonë për çdo element që kërkon armim,
/// plus të dhënat, kontrolli dhe prodhimi (prerja 12 m, fletët).
/// </summary>
public static class VkRibbon
{
    const string TabId = "VAEKU_ARMIMI";

    public static void Init()
    {
        if (ComponentManager.Ribbon is not null) SafeBuild();
        else ComponentManager.ItemInitialized += OnInit;
        // ndërrimi i workspace-it e rindërton ribbon-in: shtoje përsëri skedën
        AcApp.SystemVariableChanged += (_, e) =>
        {
            if (e.Name.Equals("WSCURRENT", StringComparison.OrdinalIgnoreCase)) SafeBuild();
        };
    }

    static void OnInit(object? sender, RibbonItemEventArgs e)
    {
        if (ComponentManager.Ribbon is null) return;
        ComponentManager.ItemInitialized -= OnInit;
        SafeBuild();
    }

    /// <summary>Nga eventet e AutoCAD-it: një gabim këtu do ta rrëzonte AutoCAD-in, prandaj kapet dhe shkruhet në VkLog.</summary>
    static void SafeBuild()
    {
        try { Build(); } catch (System.Exception ex) { VkLog.Write("RIBBON", ex); }
    }

    public static void Build()
    {
        var rc = ComponentManager.Ribbon;
        if (rc is null) return;
        var old = rc.FindTab(TabId);
        if (old is not null) rc.Tabs.Remove(old);
        var tab = new RibbonTab { Title = "VAEKU Armimi", Id = TabId };
        rc.Tabs.Add(tab);

        tab.Panels.Add(Panel("Claude", ClaudeLight.Button()));
        tab.Panels.Add(Panel("Programi",
            Big("Vaeku\nStudio", "VKSTUDIO", Icons.Sheet, "Hap Vaeku Studio, programin më vete, me projektin e ngarkuar: dritaret e armimit, eksporti në DWG / DXF / PDF. Fletët vijnë në këtë vizatim me \"Design → AutoCAD\"."),
            Big("Biblioteka", "VKBIBLIOTEKA", Icons.Library, "Biblioteka e stafave dhe hekurave: çdo model me figurën, ku përdoret, si vendoset dhe llogaritjen EC2/EC8 me vlerat që fut vetë; vizatohet si fletë K-BIB."),
            Big("Rregullat\nkonstruktive", "VKRREGULLAT", Icons.Rules, "Rregullat EC2/EC8 dhe të studios për çdo element: vlera, neni dhe cilat elemente nuk i plotësojnë. Vlerat ndryshohen këtu dhe projekti riarmohet; vizatohen si fletë K-RR.")));

        tab.Panels.Add(Panel("Të dhënat",
            Big("Merr nga\nMIDAS", "VKMIDAS", Icons.Midas, "Një klik: merr modelin nga MIDAS Gen NX i hapur (API) dhe e ngarkon."),
            Big("Importo", "VKIMPORT", Icons.Import, "Ngarko vk_cad.json nga Revit dhe/ose tabelat e MIDAS-it nga një dosje."),
            Small("Projekti", "VKINFO", Icons.Info, "Përmbledhja e projektit të ngarkuar."),
            Small("Vetëprova", "VKPROVA", Icons.Check, "Kalon projektin e ngarkuar nëpër armimin, kontrollin dhe të gjitha fletët pa vizatuar; tregon fazën që dështon (raporti te %LOCALAPPDATA%\\VAEKU\\VKPROVA.txt)."),
            Small("Stilet VK", "VKSTIL", Icons.Style, "Shtresat, tekstet dhe kuotat VAEKU.")));

        tab.Panels.Add(Panel("Planet",
            Big("Planet e\nstrukturave", "VKPLAN", Icons.Plan, "Planet e strukturave K-SP në 1:100 si Union Bank K-KP-07: kolonat dhe muret e prera, trarët e fshehur, soletat me rombin dhe dritat, traveta me blloqe, shkallët, rampa, pishina, soletat në kuotë tjetër, akset me kuotat (zinxhiri i parë 2 m larg), planet organike me grade dhe rreze. Të gjitha katet në të njëjtin format dhe pozicion: bien saktë njëri mbi tjetrin."),
            Big("Plani i\npiketimit", "VKPIKETIM", Icons.Survey, "Plani i piketimit K-KP: themeli në 1:100 me akset dhe kuotat aks–faqe; tabelat e largësive nga akset për kolonat, muret, themelet, kokat dhe çdo pilotë (me numër në plan); pikat P për topografin (X/Y KRGJSH-2010 bosh).")));

        tab.Panels.Add(Panel("Elementet",
            Big("Kolonat", "VKKOLONA", Icons.Column, "Dritarja e kolonave: lista me KALON / NUK KALON, fleta K-K live (blloqet lëvizen me dorë), paneli i armimit, fleta dhe shkallët; DESIGN i vizaton në AutoCAD."),
            Big("Trarët", "VKTRA", Icons.Beam, "Armimi dhe fletët e trarëve K-B si Objekti D: copat çdo dy akse shkallë-shkallë me mbivendosjet, shtesat mbi mbështetje, zonat e stafave (EC8), prerjet 1:20, tabelat; kontrolli për çdo hapësirë (MIDAS, EC2/EC8)."),
            Big("Muret", "VKMUR", Icons.Wall, "Dritarja e mureve: kafazi i ashensorit (prerjet + pamjet), çdo mur në fletën e vet, bazamenti fletë tip; fleta K-M live, paneli i armimit, fleta dhe shkallët; DESIGN i vizaton në AutoCAD."),
            Big("Soletat", "VKSOLETE", Icons.Slab, "Armimi i soletave K-S dhe i radierit K-TH mbi bazën e planeve K-SP në 1:100: një fletë për çdo rrjetë (e poshtme/e sipërme) dhe drejtim (X/Y), shufra përfaqësuese me këmbët, vija e shpërndarjes, shtesat sipër mbi mbështetjet, shufrat rreth hapjeve; soleta pa trarë (shiritat, shtesat mbi kolona, shpimi me kunja) dhe soleta transferuese (brezat nën kolonat e transferuara); tabela e hekurit sipër legjendës (EC2 9.3, 9.4, 9.7)."),
            Big("Themelet", "VKTHEMEL", Icons.Foundation, "Kontrolli i rrjetave të themelit/radierit."),
            Big("Shkallët", "VKSHKALLE", Icons.Stair, "Armimi i shkallëve monolite K-SH (si RUBINI K-SH-04): krahët dhe pushimet nga Revit, pllaka e thyer EC2 me ngarkesën në dy nivele, l/d dhe VRd,c; gjunjët konkavë me kryqëzim dhe ≥ lbd, konveksët me shufër të përkulur, 2Ø8 te çdo gju; prerjet e krahëve 1:25 me hekurat e shpalosur, plani 1:50, prerja tërthore 1:20, tabelat. Shkallët e njëjta në disa kate një fletë (×n)."),
            Big("Rampat", "VKRAMPE", Icons.Ramp, "Armimi i rampave të makinave K-RA: pjerrësia nga kuotat e konturit; skema tërthore mbi muret anësore (B ≤ 7 m), gjatësore ndërmjet skajeve ose mbi tokë; Mhap = pEd·l²/10, Mmb = pEd·l²/12, VRd,c, plasaritja wk ≤ 0.3 mm (tab. 7.3N); mbulesa sipër 3.5 + 1 cm vijat; rrjeta e sipërme e plotë ≥ Ø10/20; gjunjët te radieri (drejt ≥ lbd) dhe te soleta (kryqëzim ≥ max(lbd, 40Ø)); skaji i lirë me U + 2Ø12; prerja gjatësore 1:50, plani, prerja tërthore dhe detajet 1:20, tabelat."),
            Big("Pishinat", "VKPISHINE", Icons.Pool, "Armimi i pishinave K-PI (EN 1992-3 klasa 1): fundi PISHINË + 4 muret mbi të; rasti A bosh me dhé (K0·γ + q), rasti B plot pa dhé, faktori 1.35; hekuri në çdo faqe ≥ kc·k·fctm·(h/2)/fyk, hapi ≤ 15 cm; plasaritja nga pengimi i bazës dhe nga përkulja wk ≤ wk1 = 0.225(1 − hD/45h); VRd,c te baza; UPL kur ka ujë nëntokësor; fitilat L te nyja mur–fund, rrjeta e sipërme me këmbë lart, pjerrësime 15×15 me shufra të përkulura, kicker 15 cm me kordon hidrofil, qoshet me U 60Ø, maja me U + 2Ø12; prerjet 1:25, plani 1:50, detajet 1:10, tabelat."),
            Big("Travetat", "VKTRAVETA", Icons.Joist, "Detajet e soletave me traveta K-ST (një fletë për çdo plan ose plan TIP): brinja si tra T me b = i (62.5 cm), njëdrejtimëshe sipas dritës së shkurtër ose e kryqëzuar (ndarja Marcus); M+ = q·l²/8, /11, /16, M− mbi mbështetjet e vazhduara dhe te skajet monolite; Poz. 1 traveta me tralicë (2Ø10 nga prodhuesi), Poz. 2 shtesa poshtë kur duhet, Poz. 3 lidhëse 1Ø12 nëpër çdo mbështetje, Poz. 4 monkonat sipër, Poz. 5 rrjeta Ø6/20 (Ø8/20 sizmike), Poz. 6 brinjët shpërndarëse për l > 4.5 m; brez i plotë ku VEd > VRd,c, l/d × 0.8; prerja tip 1:5, prerjet gjatë brinjëve 1:20, detajet 1:10, tabela e brinjëve dhe plani i tipeve.")));

        tab.Panels.Add(Panel("Kontrolli",
            Big("Kontrollo\ntë gjitha", "VKKONTROLLO", Icons.Check, "Për çdo element: KALON / NUK KALON / PA ARMIM dhe sa hekur mungon."),
            Big("Armimi\nlive", "VKEDITO", Icons.Edit, "Kliko një kolonë, tra, mur, soletë ose themel (në plan ose në fletë): në krah hapet paleta me si është armuar – " +
                "zgjidh Ø, numrin e shufrave, hapat e stafave, rrjetat; kontrollet EC2/EC8/MIDAS dhe prerja ndryshojnë menjëherë. \"Zbato\" i ruan dhe rivizaton fletët."),
            Big("Vizato\nhekur", "VKHEKURVIZ", Icons.DrawBar, "Vizato vetë një hekur me PLINE mbi pamjen/prerjen dhe zgjidhe: pluginu e njeh si hekur – merr shkallën dhe elementin " +
                "nga vizatimi, pyet Ø dhe sasinë (4 ose /20), nxjerr brinjët, gjatësinë (në 5 cm), kodin e formës dhe peshën, e kthen në shufër VK me etiketën " +
                "\"(101) 4Ø16 L=325\" dhe e fut në tabelën e fletës, në paletën e elementit dhe në planin e prerjes."),
            Big("Hekur\nme dorë", "VKHEKUR", Icons.Manual, "Fut vetë hekurin e një kolone (p.sh. 12Ø20, Ø8/10/15); pluginu e kontrollon.")));

        tab.Panels.Add(Panel("Prodhimi",
            Big("Prerja\n12 m", "VKPRERJA", Icons.Cut, "Hekuri i të gjithë projektit dhe plani i prerjes nga shufrat 12 m me firo minimale (K-PR)."),
            Big("Tabelat\nExcel", "VKEXCEL", Icons.Table, "Tabelat e hekurit dhe të betonit të gjithë strukturës në Excel: pozicionet me skica, betoni e kallëpi për çdo element e kat, përmbledhja, prerja 12 m, kontrolli."),
            Big("Lista e\nfletëve", "VKLISTA", Icons.Format, "K-00 kopertina, lista e fletëve të vizatuara dhe specifikimet teknike; një layout për çdo fletë, në rendin e listës."),
            Big("Të dhënat e\nprojektit", "VKPROJEKTI", Icons.Edit, "Tabela e fletës: objekti, investitori, vendndodhja, faza, projektuesi, data. Vendosen një herë për projektin."),
            Big("Formati\ni fletës", "VKFLETA", Icons.Format, "Zgjidh me dorë formatin e fletës (për të gjitha ose për një markë).")));
    }

    static RibbonPanel Panel(string title, params RibbonItem[] items)
    {
        var src = new RibbonPanelSource { Title = title };
        RibbonRowPanel? stack = null;
        foreach (var i in items)
        {
            if (i.Size == RibbonItemSize.Large) { stack = null; src.Items.Add(i); continue; }
            // butonat e vegjël: tre në një kolonë
            if (stack is null || stack.Items.Count >= 5) { stack = new RibbonRowPanel(); src.Items.Add(stack); }
            if (stack.Items.Count > 0) stack.Items.Add(new RibbonRowBreak());
            stack.Items.Add(i);
        }
        return new RibbonPanel { Source = src };
    }

    static RibbonButton Big(string text, string cmd, string icon, string tip) => Button(text, cmd, icon, tip, true);
    static RibbonButton Small(string text, string cmd, string icon, string tip) => Button(text, cmd, icon, tip, false);

    static RibbonButton Button(string text, string cmd, string icon, string tip, bool large) => new()
    {
        Id = "VK_" + cmd,
        Text = text,
        ShowText = true,
        ShowImage = true,
        Size = large ? RibbonItemSize.Large : RibbonItemSize.Standard,
        Orientation = large ? System.Windows.Controls.Orientation.Vertical : System.Windows.Controls.Orientation.Horizontal,
        LargeImage = Icons.Get(icon, 32),
        Image = Icons.Get(icon, 16),
        CommandParameter = cmd,
        CommandHandler = Handler.Instance,
        ToolTip = new RibbonToolTip { Title = text.Replace('\n', ' '), Content = tip, Command = cmd },
    };

    /// <summary>Handler-i i përbashkët i butonave (jep komandën te AutoCAD-i).</summary>
    public static System.Windows.Input.ICommand Commands => Handler.Instance;

    sealed class Handler : System.Windows.Input.ICommand
    {
        public static readonly Handler Instance = new();
#pragma warning disable CS0067
        public event EventHandler? CanExecuteChanged;
#pragma warning restore CS0067
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter)
        {
            try { Run(parameter); } catch (System.Exception ex) { VkLog.Write("RIBBON-BUTON", ex); }
        }

        static void Run(object? parameter)
        {
            var cmd = parameter switch
            {
                RibbonCommandItem b => b.CommandParameter as string,
                string s => s,
                _ => null,
            };
            if (string.IsNullOrEmpty(cmd)) return;
            // Esc Esc për të anuluar komandën aktive, pastaj komanda
            AcApp.DocumentManager.MdiActiveDocument?.SendStringToExecute("\x03\x03" + cmd + " ", true, false, true);
        }
    }
}
